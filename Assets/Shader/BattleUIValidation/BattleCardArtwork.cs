using System;
using UnityEngine;
using UnityEngine.UI;

namespace Miscalculation.BattleUI.Validation
{
    public sealed partial class BattleTable
    {
        // 仅在开局分配。独立的美术随机源不消耗发牌随机数，刷新、换边和翻面沿用原图。
        readonly System.Random cardRoundSeeds = new System.Random();
        bool cardArtReady;

        void StartCardArtRound()
        {
            ApplyCardArtRound(cardRoundSeeds.Next());
            cardArtReady = true;
        }

        void ApplyCardArtRound(int seed)
        {
            var random = new System.Random(seed);
            var deckBack = cardArt.backs[random.Next(cardArt.backs.Length)];
            foreach (var back in deckBacks) back.sprite = deckBack;
            AssignCardArt(player, deckBack, random);
            AssignCardArt(opponent, deckBack, random);
            AssignCardArt(showcaseDraws, deckBack, random);
        }

        void AssignCardArt(CardSlot[] slots, Sprite deckBack, System.Random random)
        {
            foreach (var slot in slots)
            {
                slot.card.backImage.sprite = deckBack;
                slot.card.faceImage.sprite = cardArt.papers[random.Next(cardArt.papers.Length)];
            }
        }

        static void TintSlot(CardSlot slot, float tint)
        {
            // 暗牌也记住当前行动色，翻面发生在 Update 之后时仍能在第一帧正确上色。
            slot.tint = tint;
            if (!slot.card.gameObject.activeSelf) return;
            bool face = !slot.card.backImage.enabled;
            if (slot.front.activeSelf != face) slot.front.SetActive(face);
            if (!face) return;
            slot.Face.ApplyPalette(tint);
            // Red encodes saturation for the shared paper material. Alpha remains the UI opacity.
            var paper = slot.card.faceImage;
            var saturation = new Color(tint, 1, 1, paper.color.a);
            if (paper.color != saturation) paper.color = saturation;
        }

        static void ShowCardFront(CardSlot slot)
        {
            slot.card.ShowFace();
            TintSlot(slot, slot.tint);
        }

        static bool IsCardCanonical(CardSlot slot)
        {
            var root = slot.card.motionRoot;
            var visual = slot.card.impactVisual;
            var size = new Vector2(CardWidth, CardHeight);
            var artSize = new Vector2(164, 232);
            return root.sizeDelta == size && visual.sizeDelta == size && root.localScale == Vector3.one &&
                visual.localScale == Vector3.one && slot.card.faceImage.rectTransform.sizeDelta == artSize &&
                slot.card.backImage.rectTransform.sizeDelta == artSize;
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
            return Array.TrueForAll(player, Aligned) && Array.TrueForAll(opponent, Aligned) &&
                Array.TrueForAll(showcaseDraws, Aligned);
        }

        static bool Aligned(CardSlot slot) => slot.artwork.HasAlignedLayers() &&
            (!slot.liveArtwork || slot.liveArtwork.HasAlignedLayers());

        internal bool HeartCardHoverClearsCorner()
        {
            var slot = player[4];
            return slot.halo.glow.enabled && slot.halo.glow.color.a>=.99f &&
                slot.halo.glow.rectTransform.GetSiblingIndex() < slot.front.transform.GetSiblingIndex() &&
                !slot.halo.glow.raycastTarget && AllVisibleCardsCanonical();
        }

        internal bool SpecialCardArtworkAligned()
        {
            return player[4].Face.Matches(cardArt, 13, BattleCardSuit.Hearts, playerActive) &&
                opponent[4].Face.Matches(cardArt, 13, BattleCardSuit.Hearts, !playerActive) &&
                player[5].Face.Matches(cardArt, 14, BattleCardSuit.Spades, playerActive) &&
                opponent[5].Face.Matches(cardArt, 14, BattleCardSuit.Spades, !playerActive);
        }
    }
}
