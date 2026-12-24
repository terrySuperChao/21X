using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;
public class HoverImage : MonoBehaviour, IPointerEnterHandler, IPointerExitHandler, IPointerMoveHandler
{
    private Texture _normalTexture;
    private bool nativePair;
    private bool hovering;
    private Vector2 normalPosition, hoverPosition;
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
    public void SetNativePair(Texture normal, Texture hover, Vector2 normalOffset, Vector2 hoverOffset)
    {
        nativePair = true;
        _normalTexture = normal;
        hoverTexture = hover;
        normalPosition = normalOffset;
        hoverPosition = hoverOffset;
        Show(hovering ? hover : normal, hovering ? hoverPosition : normalPosition);
    }

    private void Show(Texture texture, Vector2 position)
    {
        rawImage.texture = texture;
        if (!nativePair) return;
        rawImage.SetNativeSize();
        rawImage.rectTransform.anchoredPosition = position;
    }

    public void updateHover(Texture hoverTexture) {
        this.hoverTexture = hoverTexture;
        this._normalTexture = this.rawImage.texture;
    }
}