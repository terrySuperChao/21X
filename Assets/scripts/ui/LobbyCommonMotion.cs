using Miscalculation.CharacterLobby;
using Miscalculation.Motion.Common;
using UnityEngine;
using UnityEngine.UI;

/// <summary>只切换大厅物件的外观。选择和开局请求始终由 LobbyView 处理。</summary>
[DisallowMultipleComponent]
public sealed class LobbyCommonMotion : MonoBehaviour
{
    public MemoryImageEffect chipEffect;
    public MemoryImageEffect toolEffect;
    [Tooltip("放在窗影上方、开始文字下方的悬停筹码")]
    public RawImage hoverChip;

    LobbyView view;
    HoverImage hover;
    int difficulty = -1;
    bool chipRetiring, toolRetiring;

    public void Initialize(LobbyView lobby)
    {
        if (view) return;
        view = lobby;
        hover = view.startButton.GetComponent<HoverImage>();
        var profile = view.controller.Common;
        if (profile == null) return;

        ApplyCircles(view.difficultySelections, profile.difficultySelection);
        Prepare(chipEffect, profile.itemMemory);
        Prepare(toolEffect, profile.itemMemory);
        chipEffect.Completed += OnChipChanged;
        toolEffect.Completed += OnToolsChanged;
        hover.NativeHoverEntered += FinishChips;
    }

    public static void ApplyCircles(SelectionDoodleGraphic[] circles, SelectionMotionSettings s)
    {
        ColorUtility.TryParseHtmlString(s.color, out var color);
        color.a = 1;
        foreach (var circle in circles)
        {
            if (!circle) continue;
            circle.duration = s.durationMs * .001f;
            circle.padding = new Vector2(s.paddingX, s.paddingY);
            circle.strokeWidth = s.strokeWidth;
            circle.edgeFeather = s.edgeFeather;
            circle.taperLength = s.taperLength;
            circle.showArrow = true;
            circle.color = color;
            circle.canvasRenderer.SetColor(Color.white);
            circle.SetVerticesDirty();
        }
    }

    void Prepare(MemoryImageEffect effect, MemoryTransitionSettings settings)
    {
        // 早于 Start 引用时，先由现有光照组件创建材质。只为这两个物件开启显隐采样。
        var item = effect.target.GetComponent<LobbySceneItem>();
        view.controller.RegisterSceneItem(item);
        var material = effect.target.material;
        effect.BindRuntimeMaterial(material);
        material.EnableKeyword("LOBBY_ITEM_MEMORY");
        effect.ApplySettings(settings);
        effect.SetVisibleImmediate(true);
    }

    public void SelectDifficulty(int index)
    {
        if (difficulty == index) return;
        bool initial = difficulty < 0;
        difficulty = index;
        if (initial || hover.IsHovering || view.controller.Common == null)
        {
            FinishChips();
            return;
        }
        // 剥落期间只更新目标，已凝聚一部分时则从当前可见度反向播放。
        if (chipRetiring) return;
        chipRetiring = true;
        if (!chipEffect.PlayDisappear()) FinishChips();
    }

    void BindChips()
    {
        var layout = view.chipLayouts[difficulty];
        hover.SetNativePair(view.startNormalTextures[difficulty], view.startHoverTextures[difficulty],
            layout.normalOffset, layout.hoverOffset, hoverChip);
    }

    void FinishChips()
    {
        if (difficulty < 0) return;
        chipRetiring = false;
        chipEffect.SetVisibleImmediate(true);
        BindChips();
    }

    void OnChipChanged(MemoryImageEffect effect, bool visible)
    {
        if (visible || !chipRetiring) return;
        chipRetiring = false;
        BindChips();
        if (!effect.PlayAppear()) effect.SetVisibleImmediate(true);
    }

    // 每次切换角色均演出一次，暂时沿用同一张工具图。
    public void SwitchTools()
    {
        if (toolRetiring || view.controller.Common == null) return;
        toolRetiring = true;
        if (!toolEffect.PlayDisappear()) FinishTools();
    }

    void OnToolsChanged(MemoryImageEffect effect, bool visible)
    {
        if (visible || !toolRetiring) return;
        toolRetiring = false;
        if (!effect.PlayAppear()) FinishTools();
    }

    void FinishTools()
    {
        toolRetiring = false;
        toolEffect.SetVisibleImmediate(true);
    }

    void OnDisable()
    {
        if (!view) return;
        FinishChips();
        FinishTools();
    }

    void OnDestroy()
    {
        if (hover) hover.NativeHoverEntered -= FinishChips;
        if (chipEffect) chipEffect.Completed -= OnChipChanged;
        if (toolEffect) toolEffect.Completed -= OnToolsChanged;
    }
}
