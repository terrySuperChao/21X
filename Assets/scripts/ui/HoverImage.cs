using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;
public class HoverImage : MonoBehaviour, IPointerEnterHandler, IPointerExitHandler, IPointerMoveHandler
{
    private Texture _normalTexture;
    private bool nativePair;
    private bool hovering;
    private Vector2 normalPosition, hoverPosition;
    private RawImage hoverLayer;
    public bool IsHovering => hovering;
    public event System.Action NativeHoverEntered;
    public Texture hoverTexture;
    public RawImage rawImage;
   
    public void OnPointerEnter(PointerEventData eventData)
    {
        if (this.rawImage == null) {
            this.rawImage = this.gameObject.GetComponent<RawImage>();
        }
         
        if (this.rawImage == null) {
            return;
        }

        if (this._normalTexture == null) {
            this._normalTexture = this.rawImage.texture;
        }

        if (this.hoverTexture != null) {
            if (nativePair && !hovering) NativeHoverEntered?.Invoke();
            hovering = true;
            Show(hoverTexture, hoverPosition);
        }
    }

    public void OnPointerMove(PointerEventData eventData)
    {
        
    }

    public void OnPointerExit(PointerEventData eventData)
    {
        if (this.rawImage == null){
            return;
        }

        if (this._normalTexture != null){
            hovering = false;
            Show(_normalTexture, normalPosition);
        }
    }

    // 两张图的透明留边不同。仅调整子图，保持按钮及文字的布局不变。
    public void SetNativePair(Texture normal, Texture hover, Vector2 normalOffset, Vector2 hoverOffset, RawImage separateHover = null)
    {
        nativePair = true;
        hoverLayer = separateHover;
        _normalTexture = normal;
        hoverTexture = hover;
        normalPosition = normalOffset;
        hoverPosition = hoverOffset;
        Show(hovering ? hover : normal, hovering ? hoverPosition : normalPosition);
    }

    private void Show(Texture texture, Vector2 position)
    {
        // 大厅的悬停图单独位于窗影上方，移出时原图沿用当前台灯光照。
        if (hoverLayer)
        {
            hoverLayer.enabled = hovering;
            rawImage.enabled = !hovering;
        }
        var image = hoverLayer && hovering ? hoverLayer : rawImage;
        image.texture = texture;
        if (!nativePair) return;
        image.SetNativeSize();
        image.rectTransform.anchoredPosition = position;
    }

    private void OnDisable()
    {
        if (!nativePair || !hovering || !rawImage) return;
        hovering = false;
        Show(_normalTexture, normalPosition);
    }

    public void updateHover(Texture hoverTexture) {
        this.hoverTexture = hoverTexture;
        this._normalTexture = this.rawImage.texture;
    }
}