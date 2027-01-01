using Miscalculation.CharacterLobby;
using Miscalculation.Motion.Common;
using Miscalculation.Motion.LevelSelect;
using UnityEngine;
using UnityEngine.UI;

// 只驱动关卡手牌的表现。牌心命中、配对请求和存档由 BarrierView 决定。
public sealed class BarrierHandMotion : MonoBehaviour
{
    enum Phase { Idle, Drag, Snap, Return }
    Phase phase;
    RectTransform root, face;
    BarrierPoker card;
    LobbyController table;
    LevelSelectMotionProfile settings;
    LevelCardDropTarget target;
    Vector2 home, start, end;
    float homeAngle, startAngle, endAngle, startScale, elapsed, previousX, lastMove;
    bool attached, colored, rebuilding, held;
    float delay = -1f;
    ImageRebuildTransition transition;
    uint seed;

    bool Reduced => table.Current.reducedMotion || table.Common == null || table.Common.reducedMotion;

    public void Bind(BarrierPoker poker, LobbyController controller, LevelSelectMotionProfile profile,
        Texture2D noise, uint stableSeed)
    {
        card = poker;
        table = controller;
        settings = profile;
        root = card.card.motionRoot;
        face = card.interactionVisual;
        seed = stableSeed;
        if (!transition && table.Common != null && noise)
        {
            // 每张手牌两张可复用的过渡层。不能把显隐参数写入全桌共享的油墨材质，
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

    // 只在自由静止时捕获本次发牌的真实落位。快速重抓、改配、撤回都沿用它。
    void RememberHome()
    {
        if (attached || phase != Phase.Idle) return;
        home = root.anchoredPosition;
        homeAngle = Mathf.DeltaAngle(0, root.localEulerAngles.z);
    }

    public void Press()
    {
        RememberHome();
        if (attached) CancelPulse();
        held = true;
        phase = Phase.Idle;
        previousX = root.anchoredPosition.x;
        lastMove = Time.unscaledTime;
        root.SetAsLastSibling();
        card.setSelected(true);
        ShowInk(colored);
    }

    public void Drag()
    {
        if (phase != Phase.Drag)
        {
            phase = Phase.Drag;
            root.localRotation = Quaternion.identity;
            face.localScale = Vector3.one * (Reduced ? 1f : settings.dragScale);
            enabled = true;
        }
        float now = Time.unscaledTime;
        float dt = Mathf.Max(1f / 240f, now - lastMove);
        float x = root.anchoredPosition.x;
        float speed = (x - previousX) / dt;
        float angle = Reduced ? 0f : -Mathf.Clamp(speed / settings.dragTiltFullSpeedPxPerSec, -1f, 1f) * settings.dragTiltMaxDeg;
        Tilt(angle, 16f, dt);
        lastMove = now;
        previousX = x;
    }

    void Tilt(float angle, float rate, float dt)
    {
        float z = Mathf.LerpAngle(face.localEulerAngles.z, angle, 1f - Mathf.Exp(-rate * dt));
        face.localRotation = Quaternion.Euler(0f, 0f, z);
    }

    public void Attach(LevelCardDropTarget hit, bool instant, Vector2 offset, float angle)
    {
        if (instant) RememberHome();
        CancelPulse();
        target = hit;
        attached = true;
        // 以公共牌的实际中心为起点，在桌面坐标系排列，不叠加公共牌的随机角度。
        Vector2 center = root.parent.InverseTransformPoint(hit.transform.position);
        card.setSelected(true);
        ShowInk(colored);
        Move(Phase.Snap, center + new Vector2(24f, -14f) + offset, angle, instant);
    }

    public void Return()
    {
        card.setSelected(false);
        ShowInk(colored);
        // 原位轻点不能打断刚才撤回的碎片重建，也不应启动回位弧线。
        if (!attached && held && phase == Phase.Idle && root.anchoredPosition == home)
        {
            held = false;
            return;
        }
        CancelPulse();
        attached = false;
        if (colored) QueueArtwork();
        Move(Phase.Return, home, homeAngle, false);
    }

    void CancelPulse()
    {
        if (target) target.ResetFeedbackImmediate();
        target = null;
        delay = -1f;
    }

    void Move(Phase next, Vector2 position, float rotation, bool instant)
    {
        held = false;
        start = root.anchoredPosition;
        startAngle = root.localEulerAngles.z + face.localEulerAngles.z;
        startScale = face.localScale.x;
        end = position;
        endAngle = rotation;
        phase = next;
        elapsed = 0f;
        if (instant || Reduced)
        {
            Settle(false);
            return;
        }
        enabled = true;
    }

    void Update()
    {
        float dt = Mathf.Clamp(Time.unscaledDeltaTime, 0, .05f);
        if (phase == Phase.Drag)
        {
            if (Time.unscaledTime - lastMove >= .06f) Tilt(0f, 12f, dt);
            return;
        }
        if (delay >= 0f)
        {
            delay -= dt;
            if (delay <= 0f) BeginArtwork();
        }
        if (phase == Phase.Idle)
        {
            enabled = delay >= 0f;
            return;
        }

        bool returning = phase == Phase.Return;
        float duration = returning ? settings.returnDurationMs : settings.snapDurationMs;
        elapsed += dt;
        float t = Mathf.Clamp01(elapsed * 1000f / duration);
        if (t >= 1f || Reduced)
        {
            Settle(!Reduced);
            return;
        }
        float e = 1f - Mathf.Pow(1f - t, 3f);
        Vector2 pos = Vector2.Lerp(start, end, e);
        if (returning) pos.y += Mathf.Sin(t * Mathf.PI) * settings.returnArcPx;
        root.anchoredPosition = pos;
        float delta = LevelCardDraggable.InterpolateReleaseTilt(startAngle - endAngle, e);
        face.localRotation = Quaternion.Euler(0f, 0f, endAngle + delta - root.localEulerAngles.z);
        face.localScale = Vector3.one * Mathf.Lerp(startScale, 1f, e);
    }

    void Settle(bool animate)
    {
        root.anchoredPosition = end;
        root.localRotation = Quaternion.Euler(0f, 0f, endAngle);
        face.localScale = Vector3.one;
        face.localRotation = Quaternion.identity;
        phase = Phase.Idle;
        if (!animate)
        {
            delay = -1f;
            StopArtwork();
            ShowInk(attached);
        }
        else if (attached && target)
        {
            target.PlayConfirmPulse(face, settings.validPulseScale, settings.validPulseDurationMs);
            if (!colored) QueueArtwork();
        }
        enabled = delay >= 0f;
    }

    void QueueArtwork()
    {
        delay = settings.rebuildDelayMs * .001f;
        enabled = true;
    }

    void BeginArtwork()
    {
        delay = -1f;
        if (attached == colored) return;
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
            rebuilding = transition.Rebuild(attached ? mono : color, attached ? color : mono, seed);
            if (rebuilding) { colored = attached; return; }
        }
        ShowInk(attached);
    }

    void ReverseArtwork()
    {
        var source = transition.sourceEffect;
        var next = transition.targetEffect;
        float outgoing = source.Visibility, incoming = next.Visibility;
        bool returningToSource = incoming <= 0f && transition.sourceLayer.sprite ==
            (attached ? card.colorArt.sprite : card.monoArt.sprite);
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
            var to = attached ? card.colorArt.sprite : card.monoArt.sprite;
            rebuilding = transition.Rebuild(from, to, seed);
            source.SetVisibilityImmediate(visibility);
            source.PlayTo(false, seconds * .45f * visibility);
        }
        ShowInk(attached);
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

    public void ResetForDeal()
    {
        CancelPulse();
        StopArtwork();
        held = false;
        phase = Phase.Idle;
        attached = false;
        face.localRotation = Quaternion.identity;
        face.localScale = Vector3.one;
        ShowInk(false);
        enabled = false;
    }

    // 页面在拖动或重建期间隐藏时，收回表现层，不能留下半张牌或悬停缩放。
    public void SettleForHide()
    {
        if (!root || !face) return;
        if (!attached && (held || phase == Phase.Return || phase == Phase.Drag))
        {
            end = home;
            endAngle = homeAngle;
        }
        if (phase != Phase.Idle || held) Settle(false);
        held = false;
        CancelPulse();
        StopArtwork();
        card.setSelected(attached);
        ShowInk(attached);
    }

    void OnDestroy()
    {
        if (transition) transition.Completed -= FinishArtwork;
        if (target) target.ResetFeedbackImmediate();
    }
}
