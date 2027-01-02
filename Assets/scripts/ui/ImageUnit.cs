using UnityEngine;

public class ImageUnit
{
    public static void loadSuitImage(GameObject suit,IPoker poker, bool isColorful = false) {
        if (suit == null || poker == null){
            return;
        }
        
        string suitName = getSuitPath(poker, isColorful);
        string path = $"UI/pokers/{suitName}";
        loadImage(suit, path);
    }

    public static void loadRankImage(GameObject rank, IPoker poker, bool isColorful = false) {
        string resName = getResPath(poker, isColorful);
        string rankName = getRankPath(poker);
        string path = $"UI/pokers/{resName + rankName}";
        loadImage(rank, path);
    }

    public static void loadLogoImage(GameObject logo,IPoker poker,bool isColorful=false) {
        if (logo == null || poker == null) {
            return;
        }

        string resName = getLogoPath(poker, isColorful || poker.getRank() > 10);
        string path = $"UI/pokers/{resName}";
        loadImage(logo,path);
    }

    public static void loadCareerImage(GameObject career, IPoker poker, bool isColorful = false)
    {
        if (career == null || poker == null)
        {
            return;
        }

        string resName = getCareerPath(poker, isColorful);
        string path = $"UI/pokers/{resName}";
        loadImage(career, path);
    }

    public static void loadBackImage(GameObject back) {
        string path = $"UI/pokers/21x_card_back_01";
        loadImage(back, path);
    }

    private static void loadImage(GameObject gameObject,string path) {
        Texture2D myTexture = Resources.Load<Texture2D>(path);
        if (myTexture != null)
        {
            gameObject.GetComponent<RectTransform>().sizeDelta = new Vector2(myTexture.width, myTexture.height);
            gameObject.GetComponent<UnityEngine.UI.Image>().sprite = Sprite.Create(myTexture, new Rect(0.0f, 0.0f, myTexture.width, myTexture.height), new Vector2(0.5f, 0.5f));
        }
    }

    private static string getLogoPath(IPoker poker, bool isColorful)
    {
        string str = "";
        switch (poker.getSuit())
        {
            case PokerSuit.diamond:
                str = isColorful ? "21x_card_icon_d_01" : "21x_card_icon_d_02";
                break;
            case PokerSuit.heart:
                str = isColorful ? "21x_card_icon_h_01" : "21x_card_icon_h_02";
                break;
            case PokerSuit.spade:
                str = isColorful ? "21x_card_icon_s_01" : "21x_card_icon_s_02";
                break;
            case PokerSuit.club:
                str = isColorful ? "21x_card_icon_c_01" : "21x_card_icon_c_02";
                break;
        }
        return str;
    }

    private static string getResPath(IPoker poker,bool isColorful) {
        string str = "";
        switch (poker.getSuit())
        {
            case PokerSuit.diamond:
                str = isColorful ? "21x_card_num_d" : "21x_card_num_s";
                break;
            case PokerSuit.heart:
                str = isColorful ? "21x_card_num_h" : "21x_card_num_s";
                break;
            case PokerSuit.spade:
                str = isColorful ? "21x_card_num_s" : "21x_card_num_s";
                break;
            case PokerSuit.club:
                str = isColorful ? "21x_card_num_c" : "21x_card_num_s";
                break;
        }
        return str;
    }

    private static string getRankPath(IPoker poker) {
        string str = "";
        switch (poker.getRank())
        {
            case 11:
                str = "_j";
                break;
            case 12:
                str = "_q";
                break;
            case 13:
                str = "_k";
                break;
            case 14:
                str = "_a";
                break;
            default:
                str = "_" + poker.getRank();
                break;
        }
        return str;
    }

    private static string getSuitPath(IPoker poker,bool isColorful) {
        string str = "";
        switch (poker.getSuit())
        {
            case PokerSuit.diamond:
                str = isColorful ? "21x_card_suit_d_02" : "21x_card_suit_d_01";
                break;
            case PokerSuit.heart:
                str = isColorful ? "21x_card_suit_h_02" : "21x_card_suit_h_01";
                break;
            case PokerSuit.spade:
                str = isColorful ? "21x_card_suit_s_01" : "21x_card_suit_s_01";
                break;
            case PokerSuit.club:
                str = isColorful ? "21x_card_suit_c_02" : "21x_card_suit_c_01";
                break;
        }
        return str;
    }

    private static string getCareerPath(IPoker poker, bool isColorful)
    {
        string str = "";
        string path = getRankPath(poker);
        int rank = poker.getRank();
        if (rank > 10)
        {
            str = isColorful ? $"21x_card_icon{path}_02" : $"21x_card_icon{path}_01";
        }
        else {
            str = isColorful ? $"21x_card_icon_worker{path}_02" : $"21x_card_icon_worker{path}_01";
        }
        return str;
    }

    public static void loadSmallSuitImage(GameObject suit, IPoker poker)
    {
        if (suit == null || poker == null)
        {
            return;
        }

        string suitName = getSmallSuitPath(poker);
        string path = $"UI/game/{suitName}";
        loadImage(suit, path);
    }

    private static string getSmallSuitPath(IPoker poker)
    {
        string str = "";
        switch (poker.getSuit())
        {
            case PokerSuit.diamond:
                str = "21x_level_icon_10";
                break;
            case PokerSuit.heart:
                str = "21x_level_icon_08";
                break;
            case PokerSuit.spade:
                str = "21x_level_icon_09";
                break;
            case PokerSuit.club:
                str = "21x_level_icon_07";
                break;
        }
        return str;
    }

    // 每行对应一种公共牌花色。列依次为未组合、黑桃、红桃、梅花、方块。花色顺序与枚举数值不同。
    private static readonly string[,] ModeTitles =
    {
        { "牌局", "棘手牌局", "休闲对局", "悬赏挑战", "混乱对战" },
        { "休整", "激进疗法", "深度休憩", "额外津贴", "命运补给" },
        { "黑市", "武力折扣", "血色交易", "黄金商行", "黑市竞拍" },
        { "奇遇", "暴力搜掠", "亡命探秘", "付费情报", "星光轶闻" }
    };

    private static int TitleSuitIndex(PokerSuit suit)
    {
        switch (suit)
        {
            case PokerSuit.spade:   return 0;
            case PokerSuit.heart:   return 1;
            case PokerSuit.club:    return 2;
            case PokerSuit.diamond: return 3;
            default:                return -1;
        }
    }

    public static string GetModeTitle(PokerSuit publicSuit, PokerSuit? handSuit = null)
    {
        int row = TitleSuitIndex(publicSuit);
        if (row < 0) return string.Empty;
        int column = handSuit.HasValue ? TitleSuitIndex(handSuit.Value) + 1 : 0;
        return ModeTitles[row, column];
    }

    public static void loadModeTitle(GameObject title, IPoker poker, IPoker hand = null)
    {
        if (!title) return;
        var label = title.GetComponent<UnityEngine.UI.Text>();
        string text = poker == null ? string.Empty : GetModeTitle(poker.getSuit(), hand?.getSuit());
        if (label.text != text) label.text = text;
    }
}
