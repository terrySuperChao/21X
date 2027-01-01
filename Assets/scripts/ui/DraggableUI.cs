using System;
using UnityEngine;
using UnityEngine.EventSystems;
public class DraggableUI : MonoBehaviour,IDragHandler, IPointerDownHandler, IPointerUpHandler
{
    public Action dragMoved;
    public bool HasDragged { get; private set; }
    private bool pressed;
    private int pointerId;
    private Vector3 _offset;
    private Vector3 _initPos;
    private bool _hasInitPos;
    private Func<GameObject,bool> _downCallBack;
    private Func<GameObject, bool> _upCallBack;
    private RectTransform _rectTransform;

    private RectTransform rectTransform
    {
        get
        {
            if (this._rectTransform == null) {
                this._rectTransform = this.transform as RectTransform;
            }
            return this._rectTransform;
        }
    }

    public void initPos(Vector3 initPos)
    {
        this._initPos = initPos;
        this._hasInitPos = true;
    }

    public void resetInitPos()
    {
        if (!this._hasInitPos || this.rectTransform == null) {
            return;
        }
        this.rectTransform.position = this._initPos;
    }

    public void OnPointerDown(PointerEventData eventData)
    {
        if (pressed || eventData.button != PointerEventData.InputButton.Left || this.rectTransform == null) {
            return;
        }
        
        if (RectTransformUtility.ScreenPointToWorldPointInRectangle(this.rectTransform, eventData.position, eventData.pressEventCamera, out Vector3 mousePos)) {
            this._offset = this.rectTransform.position - mousePos;
        }
        else {
            this._offset = Vector3.zero;
        }

        pointerId = eventData.pointerId;
        HasDragged = false;
        pressed = _downCallBack == null || _downCallBack(gameObject);
    }

    public void OnDrag(PointerEventData eventData)
    {
        if (!pressed || eventData.pointerId != pointerId || this.rectTransform == null) {
            return;
        }
        
        //按下的往往是卡牌里的子节点（Face/logo/rank…），它们才是射线命中的目标。
        //以前只允许 pointerPressRaycast.gameObject == gameObject，子节点一律不通过，
        //拖拽只有按下那一下生效，随后就被拦掉，表现出来就是“位移很小”。
        if (!this.isSelfOrChild(eventData.pointerPressRaycast.gameObject)
            && !this.isSelfOrChild(eventData.pointerPress)) {
            return;
        }

        if (RectTransformUtility.ScreenPointToWorldPointInRectangle(this.rectTransform, eventData.position, eventData.pressEventCamera, out Vector3 mousePos)) {
            this.rectTransform.position = mousePos + this._offset;
            HasDragged = true;
            dragMoved?.Invoke();
        }
    }

    private void OnDisable() => pressed = false;

    public void OnPointerUp(PointerEventData eventData)
    {
        if (!pressed || eventData.pointerId != pointerId || eventData.button != PointerEventData.InputButton.Left) return;
        pressed = false;
        if (this._upCallBack != null)
        {
            if (!this._upCallBack(this.gameObject)){
                this.resetInitPos();
            }
        }
        else {
            this.resetInitPos();
        }
    }

    public void setDownCallBack(Func<GameObject,bool> callBack)
    {
        this._downCallBack = callBack;
    }

    public void setUpCallBack(Func<GameObject,bool> callBack) {
        this._upCallBack = callBack;
    }

    

    //命中的对象自己或它的任一父节点是挂了这个组件的节点，就算“按在我身上”。
    private bool isSelfOrChild(GameObject target)
    {
        if (target == null) {
            return true;
        }

        Transform current = target.transform;
        while (current != null) {
            if (current == this.transform) {
                return true;
            }
            current = current.parent;
        }
        return false;
    }
}
