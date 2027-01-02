using Miscalculation.CharacterLobby;
using Miscalculation.Motion.Common;
using Miscalculation.Motion.LevelSelect;
using UnityEngine;
using UnityEngine.UI;

// 公共牌和手牌共用同一套中央图案重建。描边、角标和移动由各自的交互状态控制。
[DisallowMultipleComponent]
public sealed class BarrierCardArtwork : MonoBehaviour
{
    BarrierPoker card;
    LobbyController table;
    LevelSelectMotionProfile settings;
    ImageRebuildTransition transition;
    uint seed;
    bool colored, desired, rebuilding;
    float delay;

    bool Reduced => table.Current.reducedMotion || table.Common == null || table.Common.reducedMotion;

    public void Bind(BarrierPoker poker, LobbyController controller, LevelSelectMotionProfile profile,
        Texture2D noise, uint stableSeed)
    {
        card = poker;
        table = controller;
        settings = profile;
        seed = stableSeed;
        if (!transition && table.Common != null && noise)
        {
            // 每张牌两张可复用的过渡层。不能把显隐参数写入全桌共享的油墨材质，
            // 也不能让重建组件覆盖 BattleCardFace 正在使用的原始图案和点数。
            transition = gameObject.AddComponent<ImageRebuildTransition>();
            transition.sourceEffect = CreateLayer("离场", noise);
            transition.targetEffect = CreateLayer("入场", noise);
            transition.sourceLayer = (Image)transition.sourceEffect.target;
            transition.targetLayer = (Image)transition.targetEffect.target;
            transition.Configure(table.Common.cardArtworkMemory);
            transition.Completed += FinishArtwork;
        }
        enabled = false;
    }

    MemoryImageEffect CreateLayer(string suffix, Texture2D noise)
    {
        var layer = Instantiate(card.colorArt, card.colorArt.transform.parent, false);
        layer.name = "关卡中央图案 " + suffix;
        layer.transform.SetSiblingIndex(card.colorArt.transform.GetSiblingIndex() + 1);
        layer.raycastTarget = false;
        layer.color = Color.white;
        var light = layer.gameObject.AddComponent<LobbySceneItem>();
        light.target = layer;
        light.controller = table;
        table.RegisterSceneItem(light);
        var effect = layer.gameObject.AddComponent<MemoryImageEffect>();
        effect.target = layer;
        effect.noiseTexture = noise;
        effect.BindRuntimeMaterial(layer.material);
        layer.material.EnableKeyword("LOBBY_ITEM_MEMORY");
        effect.SetVisibleImmediate(false);
        return effect;
    }

    public void SetImmediate(bool useColor)
    {
        enabled = false;
        desired = useColor;
        StopArtwork();
        card.SetPalette(useColor);
        ShowInk(useColor);
    }

    // 单独更新角标和纸底。吸附完成之前中央图案仍显示原来的状态。
    public void SetCorners(bool useColor)
    {
        card.SetPalette(useColor);
        ShowInk(colored);
    }

    public void Rebuild(bool toColor)
    {
        desired = toColor;
        SetCorners(toColor);
        delay = settings.rebuildDelayMs * .001f;
        if (Reduced || !transition) SetImmediate(toColor);
        else if (delay <= 0f || desired == colored) BeginArtwork();
        else enabled = true;
    }

    void Update()
    {
        delay -= Mathf.Clamp(Time.unscaledDeltaTime, 0f, .05f);
        if (delay <= 0f) BeginArtwork();
    }

    void BeginArtwork()
    {
        enabled = false;
        if (desired == colored) return;
        if (transition && !Reduced)
        {
            // 操作快于重建时，从当前碎片可见度转向，不闪出一帧完整的牌画。
            if (rebuilding)
            {
                ReverseArtwork();
                return;
            }
            Sprite mono = card.monoArt.sprite, color = card.colorArt.sprite;
            card.monoArt.enabled = card.colorArt.enabled = false;
            rebuilding = transition.Rebuild(desired ? mono : color, desired ? color : mono, seed);
            if (rebuilding) { colored = desired; return; }
        }
        ShowInk(desired);
    }

    void ReverseArtwork()
    {
        var source = transition.sourceEffect;
        var next = transition.targetEffect;
        float outgoing = source.Visibility, incoming = next.Visibility;
        bool returningToSource = incoming <= 0f && transition.sourceLayer.sprite ==
            (desired ? card.colorArt.sprite : card.monoArt.sprite);
        StopArtwork();

        card.monoArt.enabled = card.colorArt.enabled = false;
        float seconds = table.Common.cardArtworkMemory.rebuildDurationMs * .001f;
        if (returningToSource)
        {
            source.SetVisibilityImmediate(outgoing);
            source.Completed += RestoreFinished;
            rebuilding = source.PlayTo(true, seconds * .55f * (1f - outgoing));
            if (!rebuilding)
            {
                source.Completed -= RestoreFinished;
                source.SetVisibleImmediate(false);
                card.monoArt.enabled = card.colorArt.enabled = true;
            }
        }
        else
        {
            var from = incoming > 0f ? transition.targetLayer.sprite : transition.sourceLayer.sprite;
            float visibility = Mathf.Max(.0002f, incoming > 0f ? incoming : outgoing);
            var to = desired ? card.colorArt.sprite : card.monoArt.sprite;
            rebuilding = transition.Rebuild(from, to, seed);
            source.SetVisibilityImmediate(visibility);
            source.PlayTo(false, seconds * .45f * visibility);
        }
        ShowInk(desired);
    }

    void RestoreFinished(MemoryImageEffect _, bool visible) => FinishArtwork();

    void FinishArtwork()
    {
        StopArtwork();
        ShowInk(colored);
    }

    void StopArtwork()
    {
        if (!rebuilding) return;
        rebuilding = false;
        transition.sourceEffect.Completed -= RestoreFinished;
        transition.SetImmediate(null);
        transition.sourceEffect.SetVisibleImmediate(false);
        card.monoArt.enabled = card.colorArt.enabled = true;
    }

    void ShowInk(bool useColor)
    {
        colored = useColor;
        card.monoArt.color = useColor ? Transparent : Color.white;
        card.colorArt.color = useColor ? Color.white : Transparent;
    }

    static readonly Color Transparent = new Color(1f, 1f, 1f, 0f);

    void OnDestroy()
    {
        if (transition) transition.Completed -= FinishArtwork;
    }
}
