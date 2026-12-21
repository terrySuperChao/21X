using Miscalculation.Motion.Card;
using UnityEngine;
using UnityEngine.EventSystems;

namespace Miscalculation.BattleUI.Validation
{
    sealed class BattleCardDragInput : MonoBehaviour, IBeginDragHandler, IDragHandler, IEndDragHandler
    {
        [SerializeField] BattleTable table;
        [SerializeField] CardView card;

        internal void Bind(BattleTable owner, CardView view)
        {
            table = owner;
            card = view;
        }

        public void OnBeginDrag(PointerEventData pointer) => table.BeginCardDrag(card, pointer);
        public void OnDrag(PointerEventData pointer) => table.MoveDraggedCard(card, pointer);
        public void OnEndDrag(PointerEventData pointer) => table.EndCardDrag(card, pointer);
        void OnDisable() { if (table) table.CancelCardDrag(card); }
    }
}
