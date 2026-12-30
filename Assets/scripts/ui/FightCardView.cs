using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using BattleAttr = Miscalculation.BattleUI.Validation.BattleTable.BattleAttribute;

public class FightCardView : MonoBehaviour
{
    public Button stopPokerBtn;
    public Button dealPokerBtn;

    public GameObject cardPrefab;

    public GameObject userAsset;
    public GameObject npcAsset;

    public GameObject effectImage;
    public GameObject attackImage;

    public Transform rootTransform;
    public Duel21.FeelLab.CardMotionFeel cardMotionFeel;

    // 展示界面：嵌套在 prefab root 下的 BattleTable，游戏逻辑通过它驱动发牌/停牌/点数
    public Miscalculation.BattleUI.Validation.BattleTable battleTable;
    private Miscalculation.BattleUI.Validation.BattleTable Table {
        get {
            if (!battleTable) {
                battleTable = GetComponentInChildren<Miscalculation.BattleUI.Validation.BattleTable>(true);
            }
            return battleTable;
        }
    }

    // 敌方手牌真实数据：FightDataMgr 中 npc 的 IPoker 列表，牌面正反完全由 IPoker.isBack() 决定。
    private IUser npcUser;
    private List<IPoker> npcHand;
    // 玩家手牌真实数据：FightDataMgr 中 player 的 IPoker 列表，界面点数/牌位随真实发牌刷新。
    private IUser playerUser;
    private List<IPoker> playerHand;

    // BattleTable 四属性（攻击/防御/血量/魔法值）的数据缓存：数值变化时才写 UI。
    // NaN 初始保证进入对局第一次必定刷新一次。
    private struct AttributeSnapshot
    {
        public float attack, defense, blood, maxBlood, magic, maxMagic;
        public AttributeSnapshot(bool invalid)
        {
            attack = defense = blood = maxBlood = magic = maxMagic = float.NaN;
        }
    }
    private AttributeSnapshot playerAttributeCache = new AttributeSnapshot(true);
    private AttributeSnapshot npcAttributeCache = new AttributeSnapshot(true);
    private Miscalculation.BattleUI.Validation.BattleTable.BattleAttributeTexts playerAttributeTexts;
    private Miscalculation.BattleUI.Validation.BattleTable.BattleAttributeTexts npcAttributeTexts;
    private float attributeCheckTimer;

    // 金币 / 钻石 UI 元素与数值缓存：来自 PlayerDataMgr，数值变化时才写入 BattleTable。
    private Miscalculation.BattleUI.Validation.BattleTable.CurrencyTexts currencyTexts;
    private int moneyCache = -1, diamondCache = -1;

    // Start is called before the first frame update
    void Start()
    {
        EventDispatcher.Instance.on(GameConst.DEALCARD, this.dealCard);
        EventDispatcher.Instance.on(GameConst.CANDIDACYCARD, this.candidacyCard);
        EventDispatcher.Instance.on(GameConst.OKSELECTCARD, this.okSelectCard);
        EventDispatcher.Instance.on(GameConst.CANCELSELECTCARD, this.cancelSelectCard);
        EventDispatcher.Instance.on(GameConst.DEALPOKER, this.dealPoker);
        EventDispatcher.Instance.on(GameConst.TURNPLAYER, this.turnPlayer);
        EventDispatcher.Instance.on(GameConst.STOPDEALPOKER, this.stopDealPoker);
        EventDispatcher.Instance.on(GameConst.WAITOPERATOR, this.waitOperator);
        EventDispatcher.Instance.on(GameConst.TOTALPOKERPOINT, this.totalPokerPoint);
        EventDispatcher.Instance.on(GameConst.FIGHTFLOWSTATE, this.fightFlowState);
        EventDispatcher.Instance.on(GameConst.SHUFFLEPOKER, this.shufflePoker);
        EventDispatcher.Instance.on(GameConst.GAMESETTLE, this.gameSettle);
        EventDispatcher.Instance.on(GameConst.GAMEOVER, this.gameOver);
        EventDispatcher.Instance.on(GameConst.ADDPOKERVALUE, this.addPokerValue);
        EventDispatcher.Instance.on(GameConst.ADDCARDVALUE, this.addCardValue);
        EventDispatcher.Instance.on(GameConst.COMMONATTACK, this.commonAttack);
        EventDispatcher.Instance.on(GameConst.FLYFONT, this.flyFont);
        EventDispatcher.Instance.on(GameConst.REFACTORING, this.refactoring);
        EventDispatcher.Instance.on(GameConst.REHANDPOKER, this.reHandPoker);
        EventDispatcher.Instance.on(GameConst.CLEARHANDPOKER, this.clearHandPoker);
        EventDispatcher.Instance.on(GameConst.GAMECLEAR, this.gameClear);
        EventDispatcher.Instance.on(GameConst.SHOWTIPS, this.onShowTips);
        EventDispatcher.Instance.on(GameConst.EXIT_PAGE, this.exitPageHandle);
        EventDispatcher.Instance.on(GameConst.CANDIDACYPART, this.candidacyPart);
        EventDispatcher.Instance.on(GameConst.ADDBUFFTYPE, this.addBuffType);
        EventDispatcher.Instance.on(GameConst.REMOVEBUFFTYPE, this.removeBuffType);

        FightPokerMgr.Instance.init();

        // 只做 BattleTable 与真实数据的展示层绑定（按钮转交真实流程、牌面按 IPoker.isBack()、
        // 印记/四属性来自数据层），不在这里干预流程状态；
        // 开局、要牌、停牌、结算全部按 initFlow 的 FightPokerMgr.runFlow() 消息逻辑自驱。
        this.bindBattleTable();

        Invoke("initFlow", 0.1f);
        //Invoke("delayMessageComplete", 0.5f);
    }

    private void OnDestroy()
    {
        EventDispatcher.Instance.off(GameConst.DEALCARD, this.dealCard);
        EventDispatcher.Instance.off(GameConst.CANDIDACYCARD, this.candidacyCard);
        EventDispatcher.Instance.off(GameConst.OKSELECTCARD, this.okSelectCard);
        EventDispatcher.Instance.off(GameConst.CANCELSELECTCARD, this.cancelSelectCard);
        EventDispatcher.Instance.off(GameConst.DEALPOKER, this.dealPoker);
        EventDispatcher.Instance.off(GameConst.TURNPLAYER, this.turnPlayer);
        EventDispatcher.Instance.off(GameConst.STOPDEALPOKER, this.stopDealPoker);
        EventDispatcher.Instance.off(GameConst.WAITOPERATOR, this.waitOperator);
        EventDispatcher.Instance.off(GameConst.TOTALPOKERPOINT, this.totalPokerPoint);
        EventDispatcher.Instance.off(GameConst.FIGHTFLOWSTATE, this.fightFlowState);
        EventDispatcher.Instance.off(GameConst.SHUFFLEPOKER, this.shufflePoker);
        EventDispatcher.Instance.off(GameConst.GAMESETTLE, this.gameSettle);
        EventDispatcher.Instance.off(GameConst.GAMEOVER, this.gameOver);
        EventDispatcher.Instance.off(GameConst.ADDPOKERVALUE, this.addPokerValue);
        EventDispatcher.Instance.off(GameConst.ADDCARDVALUE, this.addCardValue);
        EventDispatcher.Instance.off(GameConst.COMMONATTACK, this.commonAttack);
        EventDispatcher.Instance.off(GameConst.FLYFONT, this.flyFont);
        EventDispatcher.Instance.off(GameConst.REFACTORING, this.refactoring);
        EventDispatcher.Instance.off(GameConst.REHANDPOKER, this.reHandPoker);
        EventDispatcher.Instance.off(GameConst.CLEARHANDPOKER, this.clearHandPoker);
        EventDispatcher.Instance.off(GameConst.GAMECLEAR, this.gameClear);
        EventDispatcher.Instance.off(GameConst.SHOWTIPS, this.onShowTips);
        EventDispatcher.Instance.off(GameConst.EXIT_PAGE, this.exitPageHandle);
        EventDispatcher.Instance.off(GameConst.CANDIDACYPART, this.candidacyPart);
        EventDispatcher.Instance.off(GameConst.ADDBUFFTYPE, this.addBuffType);
        EventDispatcher.Instance.off(GameConst.REMOVEBUFFTYPE, this.removeBuffType);
    }
    public void exitPageHandle(params System.Object[] obj)
    {
        string pageName = Enum.GetName(typeof(PageIndex), GameDataMgr.Instance.getPageIndex());
        UIMgr.Instance.showView(pageName);
    }

    // Update is called once per frame
    void Update()
    {
        // 战斗属性由真实 IUser 驱动、金币/钻石由 PlayerDataMgr 驱动：低频脏检查，数值变化才写 UI。
        attributeCheckTimer += Time.deltaTime;
        if (attributeCheckTimer >= 0.1f)
        {
            attributeCheckTimer = 0f;
            this.refreshUserAttributes();
            this.refreshCurrency();
        }
    }

    // 按存档 FightFlowState 启动消息流程（原项目入口）；激活消息泵让后续消息逐条消费。
    private void initFlow() {
        // 新进入界面先清掉上一局可能残留的消息（尤其 GAMECLEAR / FIGHTFLOWSTATE），
        // 避免残留消息在发牌动画途中触发清台，导致看到动画但桌面无牌。
        GameMessage.Instance.clearCacheMessage();
        FightPokerMgr.Instance.runFlow();
        GameMessage.Instance.setHandleMessageComplete();
    }

    private void fightFlowState(params System.Object[] obj) {
        FightFlowState state = (FightFlowState)obj[0];
        GameReqMgr.Instance.requestSaveFightFlowState(state);
        Invoke("delayMessageComplete", 0.0f);
    }

    // ------》》》》 1发卡牌
    public void dealCard(params System.Object[] obj)
    {
        Invoke("delayMessageComplete", 0.5f);
    }

    // ------》》》》 1.1 选择卡牌
    public void candidacyCard(params System.Object[] obj)
    {
        UIMgr.Instance.showTips("SelectPartView", obj[0]);
    }

    public void okSelectCard(params System.Object[] obj)
    {
        StartCoroutine(okSelectCardHandle(obj));
    }

    private IEnumerator okSelectCardHandle(params System.Object[] obj)
    {
        ISelectPartPara para = (ISelectPartPara)obj[0];
        IAssembleCard card = para.getAssembleCard();

        GameObject cardObject = Instantiate(this.cardPrefab, this.rootTransform);
        cardObject.GetComponent<CardPart>().loadPartImage(para.getPart());
        cardObject.transform.position = para.getPosition();

        PlayerAsset asset = this.userAsset.GetComponent<PlayerAsset>();
        iTween.MoveTo(cardObject, asset.getCardPosition(card), 0.5f);
        iTween.ScaleTo(cardObject, new Vector3(0.7f, 0.7f, 0.7f), 0.5f);
        yield return new WaitForSeconds(0.6f);
        Destroy(cardObject);

        Invoke("delayMessageComplete", 0.1f);
    }

    public void cancelSelectCard(params System.Object[] obj)
    {
        GameMessage.Instance.setHandleMessageComplete();
    }


    // ------》》》》 2发扑克牌
    // 真实流程事件：DEALPOKER 到达时把新牌同步到 BattleTable 界面（玩家落牌位并更新点数；敌方按 isBack() 播发牌动画）。
    private void dealPoker(params System.Object[] obj)
    {
        if (this.Table != null && obj != null && obj.Length > 0 && obj[0] is IDealPokerPara para &&
            para.getUser() != null)
        {
            if (para.getUser().isNpc()) this.Table.DriveOpponentDeal();
            else this.Table.DrivePlayerCard(para.getPoint());
        }
        Invoke("delayMessageComplete", 0.6f);
    }

    // 仅做展示层绑定与清台，不启动/改写流程状态；流程由 initFlow 的消息逻辑驱动。
    private void bindBattleTable()
    {
        List<IUser> players = FightPokerMgr.Instance.getPlayers();
        this.npcUser = players != null ? players.Find(user => user != null && user.isNpc()) : null;
        this.playerUser = players != null ? players.Find(user => user != null && !user.isNpc()) : null;
        this.npcHand = this.npcUser != null ? FightPokerMgr.Instance.getUserHandPoker(this.npcUser) : null;
        this.playerHand = this.playerUser != null ? FightPokerMgr.Instance.getUserHandPoker(this.playerUser) : null;

        if (this.Table != null)
        {
            // 敌方手牌：张数/正反(isBack)完全来自真实 IPoker 列表，第 i 张对应第 i 个牌位（左→右）。
            if (this.npcHand != null)
            {
                this.Table.BindOpponent(
                    () => this.npcHand.Count,
                    index => index >= 0 && index < this.npcHand.Count && this.npcHand[index] != null && this.npcHand[index].isBack(),
                    this.dealNpcPoker,
                    this.flipNpcPokers,
                    this.resetNpcHand,
                    () => this.npcUser != null ? FightPokerMgr.Instance.getUserHandPokerPoint(this.npcUser, false) : 0);
            }
            if (this.playerHand != null)
            {
                this.Table.BindPlayer(() => this.playerHand.Count);
            }
            // 桌面牌面也来自真实手牌（与点数同源）：避免显示预制体固定样张 10+2 却按真实手牌算 16 点。
            this.Table.BindCardFaces(
                index => this.playerHand != null && index >= 0 && index < this.playerHand.Count && this.playerHand[index] != null
                    ? this.playerHand[index].getValue() : 0,
                index => this.npcHand != null && index >= 0 && index < this.npcHand.Count && this.npcHand[index] != null
                    ? this.npcHand[index].getValue() : 0);
            // 界面按钮转交真实流程：要牌 → onDealPokerClick，停牌 → onStopPokerClick。
            this.Table.BindExternalFlow(this.onDealPokerClick, this.onStopPokerClick);
            // 右上角“详情”点击 → 弹出 PopView。
            this.Table.BindDetails(this.onPopClick);
            // 玩家印记 / 敌人印记：数据来源 ImprintDataMgr（每方 3 张装配卡）。
            this.Table.BindImprints(this.getImprintSlot);
            // 获取 BattleTable 中双方四属性（攻击/防御/血量/魔法值）的 UI 元素。
            this.playerAttributeTexts = this.Table.GetAttributeTexts(true);
            this.npcAttributeTexts = this.Table.GetAttributeTexts(false);
            // 获取金币 / 钻石 UI 元素（coin_value/Text、item_value/Text）。
            this.currencyTexts = this.Table.GetCurrencyTexts();
        }

        this.refreshUserAttributes();
        this.refreshCurrency();
        // 切到实战展示并清台（不写 FightDataMgr / FlowState）；点数按真实玩家手牌初始化，
        // 兼容存档停在 waitOperator 等中间状态的续局，随后由 initFlow 的 runFlow() 消息泵继续驱动。
        int playerPoint = this.playerUser != null
            ? FightPokerMgr.Instance.getUserHandPokerPoint(this.playerUser, false) : 0;
        if (this.Table != null) this.Table.DriveReset(true, playerPoint);
    }

    // ------》》》》 战斗桌面人物属性（攻击、防御、血量、魔法值）====
    // 数据来自 IUser（与 PlayerAsset 同源），UI 元素来自 BattleTable；不把 PlayerAsset 挂到 BattleTable 上。
    private void refreshUserAttributes()
    {
        var table = this.Table;
        if (table == null) return;
        this.refreshSideAttributes(table, true, this.playerUser, ref this.playerAttributeCache);
        this.refreshSideAttributes(table, false, this.npcUser, ref this.npcAttributeCache);
    }

    private void refreshSideAttributes(Miscalculation.BattleUI.Validation.BattleTable table,
        bool playerSide, IUser user, ref AttributeSnapshot cache)
    {
        if (user == null) return;
        var texts = playerSide ? this.playerAttributeTexts : this.npcAttributeTexts;
        if (texts.attack == null || texts.defense == null || texts.health == null || texts.magic == null) return;
        float attack = user.getAttack();
        float defense = user.getDefense();
        float blood = user.getBlood();
        float maxBlood = user.getMaxBlood();
        float magic = user.getMagic();
        float maxMagic = user.getMaxMagic();
        if (Mathf.Approximately(attack, cache.attack) && Mathf.Approximately(defense, cache.defense) &&
            Mathf.Approximately(blood, cache.blood) && Mathf.Approximately(maxBlood, cache.maxBlood) &&
            Mathf.Approximately(magic, cache.magic) && Mathf.Approximately(maxMagic, cache.maxMagic))
        {
            return;
        }
        cache = new AttributeSnapshot {
            attack = attack, defense = defense, blood = blood, maxBlood = maxBlood,
            magic = magic, maxMagic = maxMagic
        };

        table.SetAttributeText(playerSide, BattleAttr.Attack, attack.ToString());
        table.SetAttributeText(playerSide, BattleAttr.Defense, defense + getTemporaryArmor(user));
        table.SetAttributeText(playerSide, BattleAttr.Health, blood + "/" + maxBlood);
        table.SetAttributeText(playerSide, BattleAttr.Magic, magic + "/" + maxMagic);
        table.SetAttributeFill(playerSide, BattleAttr.Health, maxBlood > 0 ? blood / maxBlood : 0f);
        table.SetAttributeFill(playerSide, BattleAttr.Magic, maxMagic > 0 ? magic / maxMagic : 0f);
    }

    // 与 PlayerAsset.getTemporaryArmor 保持一致的临时护甲文案。
    private string getTemporaryArmor(IUser user)
    {
        try {
            float armor = GameEffectMgr.Instance.getBaseEffectValue(user, BaseEffectType.temporaryArmor);
            return armor > 0 ? "<color=green>(+" + armor + ")</color>" : "";
        } catch (Exception e) {
            Debug.LogWarning("[FightCardView] read temporary armor failed: " + e.Message);
            return "";
        }
    }

    // 战斗桌面金币 / 钻石：来自 PlayerDataMgr（与 PlayerInfo 同源），写入 BattleTable 的 coin_value / item_value。
    private void refreshCurrency()
    {
        var table = this.Table;
        if (table == null || this.currencyTexts.money == null || this.currencyTexts.diamond == null) return;
        int money, diamond;
        try {
            money = PlayerDataMgr.Instance.getMoney();
            diamond = PlayerDataMgr.Instance.getDiamond();
        } catch (Exception e) {
            Debug.LogWarning("[FightCardView] read PlayerDataMgr currency failed: " + e.Message);
            return;
        }
        if (money == this.moneyCache && diamond == this.diamondCache) return;
        this.moneyCache = money;
        this.diamondCache = diamond;
        table.SetCurrencyTexts(money, diamond);
    }

    // 战斗桌面“玩家印记/敌人印记”展示数据：ImprintDataMgr 中双方各 3 张装配卡。
    // index 0..2 = 玩家 3 个槽位，3..5 = 敌方 3 个槽位。
    private Miscalculation.BattleUI.Validation.BattleTable.ImprintSlotView getImprintSlot(int index)
    {
        try
        {
            bool npcSide = index >= 3;
            int slot = npcSide ? index - 3 : index;
            List<IAssembleCard> cards = npcSide
                ? ImprintDataMgr.Instance.getNpcAssembleCard()
                : ImprintDataMgr.Instance.getPlayerAssembleCard();
            if (cards == null || slot < 0 || slot >= cards.Count || cards[slot] == null) return default;

            IAssembleCard card = cards[slot];
            IPart baseEffect = card.getBaseEffect();
            IPart trigger = card.getTrigger();
            IPart advanced = card.getAdvancedEffect();
            bool equipped = (baseEffect != null && baseEffect.getId() > 0) || (trigger != null && trigger.getId() > 0);
            bool advancedOn = advanced != null && advanced.getId() > 0;
            int progress = Mathf.Clamp(card.getTriggerNumber(), 0, 3);
            return new Miscalculation.BattleUI.Validation.BattleTable.ImprintSlotView(equipped, advancedOn, progress);
        }
        catch (Exception e)
        {
            Debug.LogWarning("[FightCardView] read imprint slot failed: " + e.Message);
            return default;
        }
    }

    private IPoker dealRealCard(FightDealType type)
    {
        try {
            if (FightDataMgr.Instance.getRemainCards() <= 0) FightDataMgr.Instance.shuffle();
            return FightDataMgr.Instance.dealPoker(type, -1);
        } catch (Exception e) {
            Debug.LogWarning("[FightCardView] deal poker failed: " + e.Message);
            return null;
        }
    }

    private void resetNpcHand()
    {
        if (this.npcHand == null) return;
        this.npcHand.Clear();
        try {
            // 新一局：IsFilp 归零，首张发给敌方的牌 isBack() 才会为 true（暗牌）。
            FightDataMgr.Instance.setIsFilp(FightDealType.npc, 0);
        } catch (Exception e) {
            Debug.LogWarning("[FightCardView] reset npc IsFilp failed: " + e.Message);
        }
    }

    private Miscalculation.BattleUI.Validation.BattleTable.OpponentCard dealNpcPoker()
    {
        IPoker poker = this.dealRealCard(FightDealType.npc);
        if (poker == null) return default;
        return new Miscalculation.BattleUI.Validation.BattleTable.OpponentCard(poker.isBack());
    }

    private void flipNpcPokers()
    {
        if (this.npcHand == null) return;
        for (int i = 0; i < this.npcHand.Count; i++) {
            if (this.npcHand[i] != null) this.npcHand[i].setBack(false);
        }
    }

    // ------》》》》 3轮到操作者
    private void turnPlayer(params System.Object[] obj)
    {
        IUser user = obj != null && obj.Length > 0 ? obj[0] as IUser : null;
        bool isNpc = user != null && user.isNpc();
        // 行动方：玩家高亮我方并允许操作；敌方回合置灰双方资源区并锁住要牌/停牌按钮。
        if (this.Table != null) this.Table.DriveSetTurn(!isNpc);
        this.setBtnInteractable(!isNpc);
        Invoke("delayMessageComplete", 0.1f);
    }

    // ------》》》》 4 等待操作
    private void waitOperator(params System.Object[] obj) {
        StartCoroutine(waitOperatorHandle(obj));
    }

    private IEnumerator waitOperatorHandle(params System.Object[] obj)
    {
        IUser user = obj != null && obj.Length > 0 ? obj[0] as IUser : null;
        if (user == null)
        {
            GameMessage.Instance.setHandleMessageComplete();
            yield break;
        }
        if (user.isNpc())
        {
            yield return new WaitForSeconds(RandomMgr.Instance.getRangeInt(1, 3));
            GameReqMgr.Instance.requestNpcOperator(user);
        }
        else
        {
            yield return new WaitForSeconds(0.1f);
            this.setBtnInteractable(true);
        }
        GameMessage.Instance.setHandleMessageComplete();
    }

    // ------》》》》 5 停牌
    // 停牌由 BattleTable 的"停牌"按钮转交 onStopPokerClick 驱动，这里只推进消息泵（FIGHTFLOWSTATE 会接着跑 turnPlayer / fightSettle）。
    private void stopDealPoker(params System.Object[] obj)
    {
        GameMessage.Instance.setHandleMessageComplete();
    }


    // ------》》》》 6 统计点数
    // 结算点数用真实手牌计算：玩家点数同步到界面点数本（敌方点数由 isNpcStopPoker 使用真实手牌）。
    private void totalPokerPoint(params System.Object[] obj)
    {
        if (this.Table != null && obj != null && obj.Length > 0 && obj[0] is ITotalHandPokerPointPara para &&
            para.getUser() != null && !para.getUser().isNpc())
        {
            this.Table.DriveSetPoints(para.getPoint());
        }
        GameMessage.Instance.setHandleMessageComplete();
    }

    public void addPokerValue(params System.Object[] obj)
    {
        Invoke("delayMessageComplete", 0.6f);
    }

    public void addCardValue(params System.Object[] obj)
    {
        Invoke("delayMessageComplete", 0.6f);
    }

    public void flyFont(params System.Object[] obj)
    {
        Invoke("delayMessageComplete", 0.6f);
    }

    private void gameSettle(params System.Object[] obj)
    {
        StartCoroutine(gameSettleHandle(obj));
    }

    private IEnumerator gameSettleHandle(params System.Object[] obj)
    {
        setBtnInteractable(false);
        if (this.Table != null) this.Table.DriveMarkSettled();
        yield return new WaitForSeconds(0.5f);

        EventDispatcher.Instance.emit(GameConst.FLIPPOKER);
        this.flipNpcPokers();
        if (this.Table != null) this.Table.RefreshOpponent();
        yield return new WaitForSeconds(0.5f);

        if (this.npcAsset != null) {
            PlayerAsset npcAssetView = this.npcAsset.GetComponent<PlayerAsset>();
            if (npcAssetView != null) npcAssetView.showUserState();
        }

        yield return new WaitForSeconds(0.3f);

        IUser user = (IUser)obj[0];
        string tipsText = user == null ? "本回合平局" : (user.isNpc() ? "本回合NPC获胜" : "本回合玩家获胜");
        UIMgr.Instance.showTips("TipsView", tipsText);

        Invoke("delayMessageComplete", 1.2f);
    }

    private void gameOver(params System.Object[] obj)
    {
        GameReqMgr.Instance.requestGameOver();
        GameMessage.Instance.setHandleMessageComplete();
    }

    public void onDealPokerClick() {
        this.setBtnInteractable(false);
        EventDispatcher.Instance.emit(GameConst.HIDE_REFACTORING);
        GameReqMgr.Instance.requestSaveFightFlowState(FightFlowState.dealPoker);
    }

    public void onStopPokerClick() {
        this.setBtnInteractable(false);
        EventDispatcher.Instance.emit(GameConst.HIDE_REFACTORING);
        GameReqMgr.Instance.requestSaveFightFlowState(FightFlowState.stopDealPoker);
    }

    private void setBtnInteractable(bool able) {
        if (stopPokerBtn != null) stopPokerBtn.interactable = able;
        if (dealPokerBtn != null) dealPokerBtn.interactable = able;
        if (this.Table != null) this.Table.DriveSetButtons(able);
    }

    private void shufflePoker(params System.Object[] obj) {
        Invoke("delayMessageComplete", 0.1f);
    }

    public void commonAttack(params System.Object[] obj)
    {
        StartCoroutine(commonAttackHandle(obj));
    }

    private IEnumerator commonAttackHandle(params System.Object[] obj)
    {
        // 伤害表现依赖 userAsset/npcAsset/attackImage/effectImage，缺引用时只推进消息泵，避免攻击结算卡死流程。
        if (this.npcAsset == null || this.userAsset == null || this.attackImage == null || this.effectImage == null)
        {
            Invoke("delayMessageComplete", 0.6f);
            yield break;
        }
        IUICommonPara para = (IUICommonPara)obj[0];
        Vector3 npcPositon = this.npcAsset.GetComponent<PlayerAsset>().getHeadPosition();
        Vector3 userPositon = this.userAsset.GetComponent<PlayerAsset>().getHeadPosition();
        if (para.getUser().isNpc())
        {
            this.attackImage.transform.position = npcPositon;
            this.effectImage.transform.position = userPositon;
            iTween.MoveTo(this.attackImage, userPositon, 1.0f);
        }
        else
        {
            this.attackImage.transform.position = userPositon;
            this.effectImage.transform.position = npcPositon;
            iTween.MoveTo(this.attackImage, npcPositon, 1.0f);
        }

        this.attackImage.SetActive(true);
        yield return new WaitForSeconds(1.1f);
        this.attackImage.SetActive(false);
        this.effectImage.SetActive(true);
        this.effectImage.transform.Find("effectText").GetComponent<Text>().text = "-" + para.getValue();
        yield return new WaitForSeconds(0.5f);
        effectImage.SetActive(false);
        
        GameMessage.Instance.setHandleMessageComplete();
    }

    public void refactoring(params System.Object[] obj)
    {
        IRefactoringPara para = (IRefactoringPara)obj[0];
        if (para.getUser().isNpc()){
            FightPokerMgr.Instance.reDealHandPoker(para.getUser());
        }else {
            EventDispatcher.Instance.emit(GameConst.RUN_REFACTORING, para);
        }
        GameMessage.Instance.setHandleMessageComplete();
    }

    public void reHandPoker(params System.Object[] obj) {
        IReHandPokerPara para = (IReHandPokerPara)obj[0];
        FightPokerMgr.Instance.reDealHandPoker(para.getUser(), para.getSuit());
    }
    
    public void clearHandPoker(params System.Object[] obj)
    {
        GameMessage.Instance.setHandleMessageComplete();
    }

    public void gameClear(params System.Object[] obj)
    {
        FightPokerMgr.Instance.clear();
        if (this.Table != null) this.Table.DriveRoundClear();
        Invoke("delayMessageComplete", 1.6f);
    }

    private void onShowTips(params System.Object[] obj)
    {
        UIMgr.Instance.showTips("TipsView", obj[0]);
    }

    private void delayMessageComplete() {
        GameMessage.Instance.setHandleMessageComplete();
    }
    public void onPopClick()
    {
        UIMgr.Instance.showView("PopView");
    }

    public void candidacyPart(params System.Object[] obj)
    {
        ICandidacyPartPara para = (ICandidacyPartPara)obj[0];
        UIMgr.Instance.showTips("SelectPartView", obj[0]);
    }
    public void addBuffType(params System.Object[] obj)
    {
        Invoke("delayMessageComplete", 0.5f);
    }

    public void removeBuffType(params System.Object[] obj)
    {
        Invoke("delayMessageComplete", 0.5f);
    }
}
