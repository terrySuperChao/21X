using UnityEngine;
using UnityEngine.UI;

namespace Miscalculation.BattleUI.Validation
{
    public sealed partial class BattleTable
    {
        static readonly Color CardInk = new Color(.055f,.047f,.05f);

        static void TintSlot(CardSlot slot, float tint)
        {
            if (!slot.card.gameObject.activeSelf) return;
            bool face = !slot.card.backImage.enabled;
            if (slot.front.activeSelf != face) slot.front.SetActive(face);
            if (!face) return;
            TableUI.SetAlpha(slot.Face.illustration,slot.Face.layerColoredInk ? 1 : 1-tint);
            TableUI.SetAlpha(slot.Face.coloredIllustration,tint);
            var ink = TableUI.Alpha(CardInk,1-tint);
            if (slot.Face.rank.color != ink) slot.Face.rank.color = ink;
            if (slot.Face.suit.color != ink) slot.Face.suit.color = ink;
            TableUI.SetAlpha(slot.Face.coloredRank,tint);
            TableUI.SetAlpha(slot.Face.coloredSuit,tint);
        }

        static bool IsCardCanonical(CardSlot slot)
        {
            var root = slot.card.motionRoot;
            var visual = slot.card.impactVisual;
            var size = new Vector2(CardWidth, CardHeight);
            return root.sizeDelta == size && visual.sizeDelta == size && root.localScale == Vector3.one &&
                visual.localScale == Vector3.one && slot.card.faceImage.rectTransform.sizeDelta == size &&
                slot.card.backImage.rectTransform.sizeDelta == size;
        }

        public bool AllVisibleCardsCanonical()
        {
            foreach (var slot in player) if (slot.card.gameObject.activeSelf && !IsCardCanonical(slot)) return false;
            foreach (var slot in opponent) if (slot.card.gameObject.activeSelf && !IsCardCanonical(slot)) return false;
            foreach (var slot in showcaseDraws) if (slot.card.gameObject.activeSelf && !IsCardCanonical(slot)) return false;
            return true;
        }

        internal struct ButtonVisualSnapshot
        {
            public Sprite art, hoverArt;
            public TMPro.TMP_FontAsset font;
            public Vector3 labelPosition;
            public Vector3 visualScale;
            public Rect bounds;
            public float fontSize, hoverAlpha;
            public bool normalVisible;

            public bool SameLayout(ButtonVisualSnapshot other) =>
                art == other.art && font == other.font && labelPosition == other.labelPosition &&
                visualScale == other.visualScale && bounds == other.bounds && fontSize == other.fontSize;
        }

        internal ButtonVisualSnapshot ButtonSnapshot(bool primary)
        {
            var skin = primary ? hit : stop;
            return new ButtonVisualSnapshot {
                art=skin.normal.sprite, font=skin.label.font, labelPosition=skin.label.rectTransform.position,
                visualScale=skin.visual.localScale, bounds=skin.visual.rect, fontSize=skin.label.fontSize,
                hoverArt=skin.hover.sprite, hoverAlpha=skin.hover.color.a, normalVisible=skin.normal.enabled
            };
        }

        internal bool ButtonPresentationMatches(bool primary, Color ink, bool grey)
        {
            var skin = primary ? hit : stop;
            return skin.label.color == ink && skin.grey.enabled == grey &&
                (!grey || (!skin.normal.enabled && !skin.hover.enabled && skin.grey.sprite &&
                    skin.grey.sprite.name == (primary ? "BTN__Hit_press" : "BTN_stop__press")));
        }

        internal bool ShowcaseCardFaceGeometry()
        {
            foreach (var slot in player)
            {
                var rank = slot.Face.rank.rectTransform;
                var suit = slot.Face.suit.rectTransform;
                float gap = rank.anchoredPosition.y - rank.rect.height*.5f -
                    (suit.anchoredPosition.y + suit.rect.height*.5f);
                if (gap < 2.9f || Mathf.Abs(slot.Face.coloredIllustration.rectTransform.anchoredPosition.x-CardWidth*.5f) > 1)
                    return false;
                if (!slot.Face.portraitBacking.enabled) continue;
                string source = slot.Face.suit.sprite.name.Split('_')[1];
                var backing = slot.Face.portraitBacking.rectTransform;
                if (slot.Face.portraitBacking.sprite.name != "icon_"+source+"_01" ||
                    backing.anchoredPosition.x-backing.rect.width*.5f -
                    (suit.anchoredPosition.x+suit.rect.width*.5f) < 2f) return false;
            }
            return true;
        }

        internal bool HeartCardHoverClearsCorner()
        {
            var slot = player[4];
            return slot.halo.glow.enabled && slot.halo.glow.color.a>=.99f &&
                slot.halo.glow.rectTransform.GetSiblingIndex() < slot.front.transform.GetSiblingIndex() &&
                !slot.halo.glow.raycastTarget && AllVisibleCardsCanonical();
        }

        internal bool SpecialCardArtworkAligned()
        {
            return ArtworkAnchorMatches(player[4].Face,new Vector2(151,188),new Vector2(150,184)) &&
                ArtworkAnchorMatches(opponent[4].Face,new Vector2(151,188),new Vector2(150,184)) &&
                ArtworkAnchorMatches(player[5].Face,new Vector2(170,79),new Vector2(183,192)) &&
                ArtworkAnchorMatches(opponent[5].Face,new Vector2(170,79),new Vector2(183,192));
        }

        static bool ArtworkAnchorMatches(CardFace slot,Vector2 monoAnchor,Vector2 activeAnchor)
        {
            float monoScale = slot.illustration.rectTransform.rect.width/slot.illustration.sprite.rect.width;
            float activeScale = slot.coloredIllustration.rectTransform.rect.width/slot.coloredIllustration.sprite.rect.width;
            return Mathf.Approximately(monoScale,activeScale) &&
                (ArtworkAnchor(slot.illustration,monoAnchor)-ArtworkAnchor(slot.coloredIllustration,activeAnchor)).sqrMagnitude < .01f;
        }

        static Vector2 ArtworkAnchor(Image image,Vector2 sourcePosition)
        {
            var rect = image.rectTransform;
            Vector2 texture = image.sprite.rect.size;
            return rect.anchoredPosition+Vector2.Scale(rect.rect.size,
                new Vector2(sourcePosition.x/texture.x-.5f,.5f-sourcePosition.y/texture.y));
        }
    }
}
