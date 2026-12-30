using Miscalculation.CharacterLobby;
using Miscalculation.Motion.Common;
using UnityEngine;
using UnityEngine.UI;

// 只负责从大厅开局时的桌面物件。沿用 Common 的显隐和场景受光材质，不保留大厅页面。
internal static class BarrierTableChange
{
    public static void Play(LobbyView lobby, BarrierView barrier)
    {
        LobbyController table = barrier.controller;
        if (table.Current == null || table.Common == null || table.Common.reducedMotion || table.Current.reducedMotion ||
            !lobby.commonMotion || !lobby.commonMotion.toolEffect || !lobby.commonMotion.chipEffect ||
            barrier.arrivingProps == null || barrier.arrivingProps.Length == 0 || !barrier.arrivingProps[0]) return;
        var incoming = barrier.arrivingProps;
        var source = lobby.commonMotion.toolEffect;
        Transform layer = incoming[0].transform.parent;
        uint seed = source.seed;
        // 复制当前显示的三张图。原始交互组件、材质和回调由原页面自行释放。
        var oldPile = lobby.controller.designRoot.Find("Scene Items - Lit/Static Prop - Card Pile");
        if (oldPile) Retire(oldPile.GetComponent<RawImage>(), null);
        Retire(source.target as RawImage, source);
        Retire(lobby.commonMotion.chipEffect.target as RawImage, lobby.commonMotion.chipEffect);

        foreach (var graphic in incoming)
        {
            if (!graphic) continue;
            var effect = Bind(graphic, ++seed);
            if (!effect) continue;
            effect.SetVisibleImmediate(false);
            if (!effect.PlayAppear()) effect.SetVisibleImmediate(true);
            else effect.Completed += FinishArrival;
        }

        MemoryImageEffect Bind(Graphic target, uint itemSeed)
        {
            var light = target.GetComponent<LobbySceneItem>();
            if (!light) return null;
            table.RegisterSceneItem(light);
            var material = target.material;
            var effect = target.gameObject.AddComponent<MemoryImageEffect>();
            effect.target = target;
            effect.noiseTexture = source.noiseTexture;
            effect.seed = itemSeed;
            effect.BindRuntimeMaterial(material);
            material.EnableKeyword("LOBBY_ITEM_MEMORY");
            effect.ApplySettings(table.Common.itemMemory);
            return effect;
        }

        void Retire(RawImage image, MemoryImageEffect active)
        {
            if (!image || !image.isActiveAndEnabled || (active && active.Visibility <= 0)) return;
            var copy = LobbyController.NewRect<RawImage>(image.name + " (离场)", layer);
            copy.texture = image.texture;
            copy.uvRect = image.uvRect;
            copy.color = image.color;
            var rect = copy.rectTransform;
            rect.anchorMin = rect.anchorMax = new Vector2(.5f,.5f);
            rect.pivot = image.rectTransform.pivot;
            rect.sizeDelta = image.rectTransform.rect.size;
            rect.localPosition = lobby.controller.designRoot.InverseTransformPoint(image.transform.position);
            rect.localRotation = image.rectTransform.localRotation;
            var light = copy.gameObject.AddComponent<LobbySceneItem>();
            light.target = copy;
            light.controller = table;
            var effect = Bind(copy, active ? active.seed : ++seed);
            effect.SetVisibilityImmediate(active ? active.Visibility : 1f);
            if (effect.PlayDisappear()) effect.Completed += FinishDeparture;
            else Object.Destroy(copy.gameObject);
        }
    }

    static void FinishDeparture(MemoryImageEffect effect, bool visible)
    {
        effect.Completed -= FinishDeparture;
        Object.Destroy(effect.gameObject);
    }

    static void FinishArrival(MemoryImageEffect effect, bool visible)
    {
        effect.Completed -= FinishArrival;
        effect.target.material.DisableKeyword("LOBBY_ITEM_MEMORY");
        Object.Destroy(effect);
    }
}
