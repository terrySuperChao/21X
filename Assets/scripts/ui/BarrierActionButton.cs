using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

/// <summary>关卡桌面的次数按钮。只显示页面传来的次数，不发请求或修改存档。</summary>
[DisallowMultipleComponent, RequireComponent(typeof(Button), typeof(Image))]
public sealed class BarrierActionButton : MonoBehaviour, IPointerEnterHandler, IPointerExitHandler
{
    public Text label;
    public LobbyDifficultyShadow hoverShadow;
    public Image neonLine;
    public Image ring;
    public Text number;
    public Outline numberOutline;

    private Button button;
    private BarrierView page;
    private bool inside;

    private void Awake()
    {
        button = GetComponent<Button>();
        page = GetComponentInParent<BarrierView>();
    }

    public void SetCount(int remaining)
    {
        bool available = remaining > 0;
        number.text = Mathf.Max(0, remaining).ToString();
        button.interactable = available;
        ring.color = available ? Color.white : DisabledInk;
        number.color = available ? new Color32(69, 5, 10, 255) : DisabledInk;
        numberOutline.enabled = available;
        RefreshAppearance();
    }

    private static readonly Color DisabledInk = new Color(0, 0, 0, .5f);

    private void RefreshAppearance()
    {
        bool available = button.interactable;
        bool hover = inside && button.IsInteractable() && !page.InputLocked;
        // 黑线保留原点击区域。搜证的霓虹线比黑线大 5×1 px，用独立原图显示。
        button.image.color = hover ? Color.clear : available ? Color.white : new Color(1, 1, 1, .5f);
        neonLine.enabled = hover;
        label.color = hover ? Color.white : available ? Color.black : DisabledInk;
        hoverShadow.enabled = hover;
    }

    public void OnPointerEnter(PointerEventData eventData)
    {
        inside = true;
        RefreshAppearance();
    }

    public void OnPointerExit(PointerEventData eventData)
    {
        inside = false;
        RefreshAppearance();
    }

    private void OnDisable()
    {
        if (!inside) return;
        inside = false;
        RefreshAppearance();
    }
}
