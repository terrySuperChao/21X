using UnityEngine;
using UnityEngine.UI;

namespace Miscalculation.BattleUI.Validation
{
    /// <summary>Card layers use the shared prefab's geometry in both palettes.</summary>
    public sealed class BattleCardFace : MonoBehaviour
    {
        [SerializeField] Image rank, suit, illustration, coloredSuit, coloredIllustration, suitBacking;
        [SerializeField] Color rankColor = Color.black;

        public bool HasLayers => rank && suit && illustration && coloredSuit && coloredIllustration && suitBacking &&
            rank.sprite && suit.sprite && illustration.sprite && coloredSuit.sprite && coloredIllustration.sprite && suitBacking.sprite;

        // Call when binding a new logical card, including when authoring preview examples in the Editor.
        // The rank and suit change the artwork only. RectTransforms remain authored on the prefab.
        public void Bind(BattleCardArt art, int value, BattleCardSuit cardSuit)
        {
            var rankArt = art.ranks[value - 2];
            var suitArt = art.suits[(int)cardSuit];
            rank.sprite = rankArt.digit;
            suit.sprite = suitArt.monochrome;
            coloredSuit.sprite = suitArt.colored;
            illustration.sprite = rankArt.monochrome;
            coloredIllustration.sprite = rankArt.colored;
            suitBacking.sprite = value <= 10 ? suitArt.numberBacking : suitArt.portraitBacking;
            rankColor = suitArt.rankColor;
        }

        // 仅在实战首次覆盖参考牌时读取。F2 恢复预制体中的牌值，不缓存整套图层。
        internal void ReadBinding(BattleCardArt art, out int value, out BattleCardSuit cardSuit)
        {
            value = 0;
            cardSuit = default;
            for (int i = 0; i < art.ranks.Length; ++i)
                if (rank.sprite == art.ranks[i].digit) { value = i + 2; break; }
            for (int i = 0; i < art.suits.Length; ++i)
                if (suit.sprite == art.suits[i].monochrome) { cardSuit = (BattleCardSuit)i; return; }
            value = 0;
        }

        public void ApplyPalette(float active)
        {
            var digitColor = Color.Lerp(Color.black, rankColor, active);
            if (rank.color != digitColor) rank.color = digitColor;
            TableUI.SetAlpha(illustration, 1 - active);
            TableUI.SetAlpha(coloredIllustration, active);
            bool sharedSuit = suit.sprite == coloredSuit.sprite;
            TableUI.SetAlpha(suit, sharedSuit ? 1 : 1 - active);
            TableUI.SetAlpha(coloredSuit, sharedSuit ? 0 : active);
        }

        internal bool HasAlignedLayers()
        {
            var corners = new Vector2(20, 28);
            var paper = new Vector2(164, 232);
            return rank.rectTransform.sizeDelta == corners && suit.rectTransform.sizeDelta == corners &&
                SameGeometry(suit, coloredSuit) && SameGeometry(illustration, coloredIllustration) &&
                SameGeometry(illustration, suitBacking) && illustration.rectTransform.sizeDelta == paper &&
                suitBacking.transform.GetSiblingIndex() < illustration.transform.GetSiblingIndex() &&
                illustration.transform.GetSiblingIndex() < rank.transform.GetSiblingIndex() &&
                rank.rectTransform.anchoredPosition.y > suit.rectTransform.anchoredPosition.y;
        }

        static bool SameGeometry(Image first, Image second)
        {
            return first.rectTransform.anchoredPosition == second.rectTransform.anchoredPosition &&
                first.rectTransform.sizeDelta == second.rectTransform.sizeDelta;
        }

        internal bool Matches(BattleCardArt art, int value, BattleCardSuit cardSuit, bool active)
        {
            var rankArt = art.ranks[value - 2];
            var suitArt = art.suits[(int)cardSuit];
            bool sharedSuit = suitArt.monochrome == suitArt.colored;
            return rank.sprite == rankArt.digit && suit.sprite == suitArt.monochrome &&
                coloredSuit.sprite == suitArt.colored && illustration.sprite == rankArt.monochrome &&
                coloredIllustration.sprite == rankArt.colored &&
                suitBacking.sprite == (value <= 10 ? suitArt.numberBacking : suitArt.portraitBacking) &&
                suitBacking.color == Color.white &&
                rank.color == (active ? (Color)suitArt.rankColor : Color.black) &&
                illustration.color.a == (active ? 0 : 1) && coloredIllustration.color.a == (active ? 1 : 0) &&
                suit.color.a == (active && !sharedSuit ? 0 : 1) &&
                coloredSuit.color.a == (active && !sharedSuit ? 1 : 0);
        }
    }
}
