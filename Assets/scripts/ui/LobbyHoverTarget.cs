using Miscalculation.Motion.Common;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

/// <summary>复用原按钮的射线范围，只向大厅的共享画层传递悬停状态。</summary>
[DisallowMultipleComponent, RequireComponent(typeof(Button))]
public sealed class LobbyHoverTarget : MonoBehaviour, IPointerEnterHandler, IPointerExitHandler
{
    public enum Kind { PaperClip, Difficulty, Lamp }

    public LobbyHoverInk ink;
    public Kind kind;
    public RectTransform paper;
    public Text selectedLabel;
    public float clipOffsetY;
    public SelectionDoodleGraphic ring;

    Button button;
    bool waitForExit;

    void OnEnable()
    {
        button = GetComponent<Button>();
        button.onClick.AddListener(Clicked);
    }

    void OnDisable()
    {
        if (button) button.onClick.RemoveListener(Clicked);
        waitForExit = false;
        if (ink) ink.Hide(this, true);
    }

    public void OnPointerEnter(PointerEventData data)
    {
        if (waitForExit || !ink) return;
        // 已选角色原本就不可重复点击。只读选中签，禁用签及普通签仍走原有表现。
        if (kind == Kind.PaperClip && (!selectedLabel || !selectedLabel.isActiveAndEnabled)) return;
        ink.Show(this);
    }

    public void OnPointerExit(PointerEventData data)
    {
        waitForExit = false;
        if (ink) ink.Hide(this, false);
    }

    void Clicked()
    {
        // onClick 成立才收笔。鼠标停在开关上不跟着灯光改色，也不启动第二次悬停。
        waitForExit = true;
        if (ink) ink.Hide(this, true);
    }
}
