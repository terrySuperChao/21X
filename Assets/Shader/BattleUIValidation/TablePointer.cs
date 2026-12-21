using UnityEngine;
using UnityEngine.EventSystems;

namespace Miscalculation.BattleUI.Validation
{
    public sealed class TablePointer : MonoBehaviour, IPointerEnterHandler, IPointerExitHandler,
        IPointerDownHandler, IPointerUpHandler, ISelectHandler, IDeselectHandler
    {
        public bool Hover { get; private set; }
        public bool Down { get; private set; }
        public bool Selected { get; private set; }
        public void OnPointerEnter(PointerEventData data) => Hover = true;
        public void OnPointerExit(PointerEventData data) { Hover = Down = false; }
        public void OnPointerDown(PointerEventData data) { if (data.button == PointerEventData.InputButton.Left) Down = true; }
        public void OnPointerUp(PointerEventData data) => Down = false;
        public void OnSelect(BaseEventData data) => Selected = !(data is PointerEventData);
        public void OnDeselect(BaseEventData data) => Selected = Down = false;
        void OnDisable() => Hover = Down = Selected = false;
    }
}
