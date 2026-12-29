using System;
using UnityEngine;

namespace Miscalculation.BattleUI.Validation
{
    public enum BattleCardSuit { Clubs, Diamonds, Hearts, Spades }

    [CreateAssetMenu(menuName = "失算/战斗牌面素材")]
    public sealed class BattleCardArt : ScriptableObject
    {
        [Serializable]
        public struct RankArt
        {
            public Sprite digit, monochrome, colored;
        }

        [Serializable]
        public struct SuitArt
        {
            public Sprite monochrome, colored, numberBacking, portraitBacking;
            public Color32 rankColor;
        }

        [Tooltip("按点数从 2 到 A 排列。J/Q/K/A 对应 11/12/13/14。")]
        public RankArt[] ranks = new RankArt[13];
        [Tooltip("按梅花、方片、红桃、黑桃排列。")]
        public SuitArt[] suits = new SuitArt[4];
        public Sprite[] papers = new Sprite[6];
        public Sprite[] backs = new Sprite[3];
        public Sprite hover;

        public bool IsComplete => ranks.Length == 13 && suits.Length == 4 && papers.Length == 6 &&
            backs.Length == 3 && hover && Array.TrueForAll(papers, sprite => sprite) &&
            Array.TrueForAll(backs, sprite => sprite) &&
            Array.TrueForAll(ranks, rank => rank.digit && rank.monochrome && rank.colored) &&
            Array.TrueForAll(suits, suit => suit.monochrome && suit.colored && suit.numberBacking && suit.portraitBacking);
    }
}
