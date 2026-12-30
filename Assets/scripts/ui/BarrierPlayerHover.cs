using Miscalculation.HallMotion;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

/// <summary>关卡角色资料。固定的透明区域接收悬停，白纸及其子节点只参与显示。</summary>
[DisallowMultipleComponent, RequireComponent(typeof(Image))]
public sealed class BarrierPlayerHover : MonoBehaviour, IPointerEnterHandler, IPointerExitHandler, ICanvasRaycastFilter
{
    [SerializeField] RectTransform leftPaper;
    [SerializeField] RectTransform rightPaper;
    [SerializeField] RectTransform middleCard;
    [SerializeField] RectTransform portrait;
    [SerializeField] HallMotionSettings motion;

    // 三张纸在同一父级、锚点均为中心。展开时沿用战斗玩家侧的相对中心坐标。
    [SerializeField, InspectorName("左纸相对中卡")] Vector2 leftOffset = new Vector2(-125f, -15.5f);
    [SerializeField, InspectorName("右纸相对中卡")] Vector2 rightOffset = new Vector2(120.25f, -12.875f);
    [SerializeField, InspectorName("展开时间（秒）"), Range(.05f, .5f)] float openTime = .18f;
    [SerializeField, InspectorName("收回时间（秒）"), Range(.05f, .5f)] float closeTime = .14f;

    BarrierView page;
    RectTransform panel;
    PointerEventData pointer;
    Vector2 leftHome, rightHome;
    float progress;

    void OnEnable()
    {
        page = GetComponentInParent<BarrierView>();
        panel = transform.parent as RectTransform;
        if (!page || !panel || !leftPaper || !rightPaper || !middleCard || !portrait)
        {
            Debug.LogError("关卡角色悬停缺少页面或纸卡引用。", this);
            enabled = false;
            return;
        }
        leftHome = leftPaper.anchoredPosition;
        rightHome = rightPaper.anchoredPosition;
    }

    // 初次移入只认收拢的面板及上方人物。展开后两侧延伸部分也能停留。
    // 边界由固定节点确定，不随纸卡逐帧移动，避免鼠标停在纸边时反复开合。
    public bool IsRaycastLocationValid(Vector2 screenPoint, Camera eventCamera)
    {
        if (!isActiveAndEnabled || !page || page.InputLocked) return false;
        if (!RectTransformUtility.ScreenPointToLocalPointInRectangle(panel, screenPoint, eventCamera, out var point))
            return false;
        if (point.y > panel.rect.yMax)
            return RectTransformUtility.RectangleContainsScreenPoint(portrait, screenPoint, eventCamera);
        return pointer != null || progress > 0f || panel.rect.Contains(point);
    }

    public void OnPointerEnter(PointerEventData data) => pointer = data;
    public void OnPointerExit(PointerEventData data) => pointer = null;

    void LateUpdate()
    {
        if (pointer == null && progress == 0f) return;
        bool open = pointer != null && !pointer.dragging && !page.InputLocked;
        float goal = open ? 1f : 0f;
        if (progress == goal) return;

        float duration = open ? openTime : closeTime;
        progress = (motion && motion.reducedMotion) || !(duration > 0f)
            ? goal
            : Mathf.MoveTowards(progress, goal, Time.unscaledDeltaTime / Mathf.Min(duration, .5f));
        float t = Mathf.SmoothStep(0f, 1f, progress);
        Vector2 center = middleCard.anchoredPosition;
        leftPaper.anchoredPosition = Vector2.Lerp(leftHome, center + leftOffset, t);
        rightPaper.anchoredPosition = Vector2.Lerp(rightHome, center + rightOffset, t);
    }

    void OnDisable()
    {
        pointer = null;
        if (progress == 0f) return;
        progress = 0f;
        if (leftPaper) leftPaper.anchoredPosition = leftHome;
        if (rightPaper) rightPaper.anchoredPosition = rightHome;
    }
}
