using Miscalculation.BattleUI.Validation;
using Miscalculation.Motion.Card;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.EventSystems;

public class BarrierPoker : MonoBehaviour, IPointerEnterHandler, IPointerExitHandler
{
    public BattleCardArt art;
    public BattleCardFace artwork;
    public CardView card;
    public Image selected;
    // 交互只变换牌面子层。发牌、牌心判定及透明命中区继续使用原牌根。
    public RectTransform interactionVisual;
    public Image monoArt, colorArt;
    public Image[] inkLayers;
    IPoker _poker;
    internal BarrierCardArtwork Ink { get; private set; }
    internal BarrierView HandTable { get; set; }

    internal void BindArtwork(BarrierView owner, Miscalculation.Motion.LevelSelect.LevelSelectMotionProfile settings, uint seed)
    {
        if (!Ink) Ink = gameObject.AddComponent<BarrierCardArtwork>();
        Ink.Bind(this, owner.controller, settings, owner.interactionNoise, seed);
    }

    // 公共牌不注册 HandTable，只有拖牌命中才会亮框。
    public void OnPointerEnter(PointerEventData _) { if (HandTable) HandTable.HoverHand(this, true); }
    public void OnPointerExit(PointerEventData _) { if (HandTable) HandTable.HoverHand(this, false); }

    public void loadPokerRes(IPoker poker)
    {
        _poker = poker;
        setSelected(false);
        int rank = poker == null ? 0 : poker.getRank();
        if (rank < 2 || rank > 14)
        {
            card.ShowBack();
            return;
        }
        BattleCardSuit suit;
        switch (poker.getSuit())
        {
            case PokerSuit.club: suit = BattleCardSuit.Clubs; break;
            case PokerSuit.diamond: suit = BattleCardSuit.Diamonds; break;
            case PokerSuit.heart: suit = BattleCardSuit.Hearts; break;
            case PokerSuit.spade: suit = BattleCardSuit.Spades; break;
            default: card.ShowBack(); return;
        }
        artwork.Bind(art, rank, suit);
        if (Ink) Ink.SetImmediate(false);
        else SetPalette(false);
    }

    public IPoker getPoker() => _poker;

    // 描边独立于配色，保留原有的选中框入口。
    public void setSelected(bool active) => selected.enabled = active;

    internal void SetPalette(bool active)
    {
        artwork.ApplyPalette(active ? 1 : 0);
        card.faceImage.color = new Color(active ? 1 : 0, 1, 1, 1);
    }

    public void setFace()
    {
        if (_poker != null && _poker.getValue() != 0) card.ShowFace();
        else card.ShowBack();
    }

    // 同一桌面的所有牌共用油墨和纸底两份受光材质，避免逐层创建材质。
    public void BindLight(Material ink, Material paper)
    {
        foreach (var graphic in inkLayers) graphic.material = ink;
        card.backImage.material = selected.material = ink;
        card.faceImage.material = paper;
    }
}
