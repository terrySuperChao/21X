using Miscalculation.Motion.Card;
using UnityEngine;
using UnityEngine.EventSystems;

namespace Miscalculation.BattleUI.Validation
{
    public sealed partial class BattleTable
    {
        internal const float CardReturnSeconds = .22f;
        [SerializeField] RectTransform cardDragLayer;
        CardView draggedCard;
        int dragPointer, cardVisualSibling;
        Vector2 grabOffset;
        Vector3 cardHomePosition, cardHomeScale, cardReturnStart;
        Quaternion cardHomeRotation;
        float cardReturnAge;
        bool cardReturning;

        internal void BeginCardDrag(CardView card, PointerEventData pointer)
        {
            if (draggedCard || pointer.button != PointerEventData.InputButton.Left ||
                !InsideGame(pointer.position, pointer.pressEventCamera) ||
                !RectTransformUtility.ScreenPointToLocalPointInRectangle(cardDragLayer,
                    pointer.pressPosition, pointer.pressEventCamera, out var press))
                return;

            RectTransform visual = card.impactVisual;
            draggedCard = card;
            dragPointer = pointer.pointerId;
            cardVisualSibling = visual.GetSiblingIndex();
            cardHomePosition = visual.localPosition;
            cardHomeRotation = visual.localRotation;
            cardHomeScale = visual.localScale;
            // Raise only the visible card. Its slot and transparent input area stay put.
            visual.SetParent(cardDragLayer, true);
            grabOffset = (Vector2)visual.localPosition - press;
            MoveDraggedCard(card, pointer);
        }

        internal void MoveDraggedCard(CardView card, PointerEventData pointer)
        {
            if (draggedCard != card || dragPointer != pointer.pointerId || cardReturning) return;
            if (!InsideGame(pointer.position, pointer.pressEventCamera))
            {
                StartCardReturn();
                return;
            }
            if (RectTransformUtility.ScreenPointToLocalPointInRectangle(cardDragLayer,
                pointer.position, pointer.pressEventCamera, out var local))
                card.impactVisual.anchoredPosition = local + grabOffset;
        }

        // 正式桌面使用相机画布，边界检查和拖动坐标换算共用按下时的事件相机。
        bool InsideGame(Vector2 point, Camera eventCamera) =>
            point.x >= 0 && point.x < Screen.width && point.y >= 0 && point.y < Screen.height &&
            RectTransformUtility.RectangleContainsScreenPoint(surface, point, eventCamera);

        internal void EndCardDrag(CardView card, PointerEventData pointer)
        {
            if (draggedCard == card && dragPointer == pointer.pointerId) StartCardReturn();
        }

        void StartCardReturn()
        {
            if (!draggedCard || cardReturning) return;
            cardReturning = true;
            cardReturnAge = 0;
            cardReturnStart = draggedCard.impactVisual.localPosition;
        }

        void UpdateCardReturn(float dt)
        {
            if (!cardReturning || !draggedCard) return;
            cardReturnAge += dt;
            if (cardReturnAge >= CardReturnSeconds)
            {
                RestoreDraggedCard();
                return;
            }
            float remaining = 1 - cardReturnAge / CardReturnSeconds;
            Vector3 home = cardDragLayer.InverseTransformPoint(draggedCard.motionRoot.TransformPoint(cardHomePosition));
            draggedCard.impactVisual.localPosition = Vector3.Lerp(cardReturnStart, home, 1 - remaining * remaining * remaining);
        }

        internal void CancelCardDrag(CardView card)
        {
            if (draggedCard == card) RestoreDraggedCard();
        }

        void RestoreDraggedCard()
        {
            if (draggedCard)
            {
                RectTransform visual = draggedCard.impactVisual;
                visual.SetParent(draggedCard.motionRoot, false);
                visual.SetSiblingIndex(cardVisualSibling);
                visual.localPosition = cardHomePosition;
                visual.localRotation = cardHomeRotation;
                visual.localScale = cardHomeScale;
            }
            draggedCard = null;
            cardReturning = false;
        }

        void OnApplicationFocus(bool focused)
        {
            if (!focused) StartCardReturn();
        }

        void OnDisable() => RestoreDraggedCard();
    }
}
