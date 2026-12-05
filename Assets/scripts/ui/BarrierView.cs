using System;
using System.Collections;
using System.Collections.Generic;
using Miscalculation.CharacterLobby;
using Miscalculation.Motion.Card;
using Miscalculation.Motion.DebugConsole;
using Unity.VisualScripting;
using UnityEngine;
using UnityEngine.UI;

public class BarrierView : MonoBehaviour, IBaseView
{
    public GameObject sureBtn;
    public GameObject searchBtn;
    public GameObject refreshNpcPokerBtn;
    public GameObject refreshPlayerPokerBtn;
    public GameObject refreshNpcPokerNum;
    public GameObject refreshPlayerPokerNum;
    public GameObject title;
    public GameObject desc;
    public GameObject levelPublic;
    public GameObject levelHand;
    public GameObject console;
    public GameObject modeContainer;

    public GameObject windowShadow;
    public LobbyController controller;
    public void init()
    {
        GameMessage.Instance.clearCacheMessage();
    }

    public void beforeShow()
    {

    }

    public void refresh()
    {

    }

    public void afterShow()
    {
        this.sureBtn.SetActive(false);
        this.searchBtn.SetActive(false);
        this.sureBtn.GetComponent<Button>().interactable = false;
        this.searchBtn.GetComponent<Button>().interactable = false;

        this.initSequenCards();
        this.setCardDraggable();
        this.setModePokerSuit();
        this.showChapterInfo();
        this.showRefreshNpcPokerNum();
        this.showRefreshPlayerPokerNum();
        
        BarrierState state = BarrierDataMgr.Instance.getState();
        Debug.Log("BarrierState ===" + state);

        if (state != BarrierState.startPoker)
        {
            this.setCardPosition(this.levelDealPublic);
            this.setCardPosition(this.levelDealHand);
        }

        switch (state) {
            case BarrierState.startPoker:
                GameReqMgr.Instance.requestNewBarrier();
                GameMessage.Instance.setHandleMessageComplete();
                this.bindOptionalConsole();
                break;
            case BarrierState.dragPoker:
                break;
            case BarrierState.matchPoker:
                this.bindMatchLevelDealHand();
                break;
            case BarrierState.dealPoker:
                break;
            case BarrierState.stopPoker:
                this.sureBtn.SetActive(true);
                this.sureBtn.GetComponent<Button>().interactable = true;
                break;
            case BarrierState.fillPoker:
                GameReqMgr.Instance.requestFillPoker();
                GameMessage.Instance.setHandleMessageComplete();
                break;
        }

        
    }


    //---- 发牌演示：Optional Console 的指令 → root/Design 1920x1080/LevelDeal 里的 CardDealSequence ----
    private GlobalMotionDebugConsole consoleCtrl;
    private Miscalculation.Motion.Card.CardDealSequence levelDealPublic;
    private Miscalculation.Motion.Card.CardDealSequence levelDealHand;
    private Coroutine levelDealRoutine;
 
    //订阅控制台的 CommandRequested
    public void bindOptionalConsole()
    {
        this.consoleCtrl = this.console.GetComponent<GlobalMotionDebugConsole>();
        this.consoleCtrl.CommandRequested -= this.onMotionCommand;
        this.consoleCtrl.CommandRequested += this.onMotionCommand;
        this.consoleCtrl.Request(GlobalMotionCommand.DealLevel);
    }

    private void onMotionCommand(GlobalMotionCommand command)
    {
        switch (command) {
            case GlobalMotionCommand.DealLevel:
                this.startLevelDeal();
                break;
            case GlobalMotionCommand.ResetCurrent:
                this.resetLevelDeal();
                break;
        }
    }

    private void startLevelDeal()
    {
        if (this.levelDealPublic == null && this.levelDealHand == null) {
            return;
        }

        if (this.levelDealRoutine != null) {
            this.StopCoroutine(this.levelDealRoutine);
            this.levelDealRoutine = null;
        }

        this.levelDealRoutine = this.StartCoroutine(this.playLevelDeal());
    }

    //先发 3 张公共牌，再发 3 张手牌（各自按 Stage 配置的 sourceAnchor → targetSlots 飞）。
    private IEnumerator playLevelDeal()
    {
        Canvas.ForceUpdateCanvases();
        yield return null;

        if (this.levelDealPublic != null) {
            yield return this.levelDealPublic.Play();
        }

        if (this.levelDealHand != null) {
            yield return this.levelDealHand.Play();
        }
        this.levelDealRoutine = null;
    }

    //“重置牌位”指令：收回演示牌，回到初始隐藏状态。
    private void resetLevelDeal()
    {
        if (this.levelDealRoutine != null) {
            this.StopCoroutine(this.levelDealRoutine);
            this.levelDealRoutine = null;
        }

        this.hideDealCards(this.levelDealPublic);
        this.hideDealCards(this.levelDealHand);
    }

    private void hideDealCards(Miscalculation.Motion.Card.CardDealSequence sequence)
    {
        if (sequence == null || sequence.cards == null) {
            return;
        }

        for (int i = 0; i < sequence.cards.Length; i++) {
            if (sequence.cards[i] == null) {
                continue;
            }
            sequence.cards[i].gameObject.SetActive(false);
        }
    }

    private void initSequenCards() {
        this.levelDealPublic = this.levelPublic.GetComponent<Miscalculation.Motion.Card.CardDealSequence>();
        this.levelDealHand = this.levelHand.GetComponent<Miscalculation.Motion.Card.CardDealSequence>();
        this.initDealCards(this.levelDealPublic, BarrierDealType.npc);
        this.initDealCards(this.levelDealHand, BarrierDealType.player);
    }

    private void initDealCards(Miscalculation.Motion.Card.CardDealSequence sequence, BarrierDealType type) {
        if (sequence == null || sequence.cards == null){
            return;
        }

        List<IPoker> pokers = BarrierDataMgr.Instance.getPokers(type);
        for (int i = 0; i < sequence.cards.Length; i++)
        {
            if (i >= pokers.Count) {
                break;
            }
            IPoker poker = pokers[i];
            GameObject gameObject = sequence.cards[i].gameObject;
            gameObject.GetComponent<BarrierPoker>().loadPokerRes(poker);
            gameObject.GetComponent<BarrierPoker>().setLobbySceneItem(controller);
        }
    }

    private GameObject getDealCard(Miscalculation.Motion.Card.CardDealSequence sequence,int value)
    {
        if (sequence == null || sequence.cards == null)
        {
            return null;
        }

        for (int i = 0; i < sequence.cards.Length; i++)
        {
            if (this.getPokerValue(sequence.cards[i].gameObject) == value) {
                return sequence.cards[i].gameObject;
            }
        }

        return null;
    }

    private void setCardPosition(Miscalculation.Motion.Card.CardDealSequence sequence) {
        if (sequence == null || sequence.cards == null)
        {
            return;
        }

        for (int i = 0; i < sequence.cards.Length; i++)
        {
            sequence.cards[i].gameObject.GetComponent<RectTransform>().position = sequence.stage.targetSlots[i].position;
            sequence.cards[i].gameObject.GetComponent<BarrierPoker>().setFace();
        }
    }

    private void setCardDraggable()
    {
        for (int i = 0; i < this.levelDealHand.cards.Length; i++)
        {
            Vector3 initPos = this.levelDealHand.stage.targetSlots[i].position;
            this.addDealCardDrag(this.levelDealHand.cards[i].gameObject, initPos);
        }
    }

    private void setModePokerSuit()
    {
        List<IPoker> pokers = BarrierDataMgr.Instance.getPokers(BarrierDealType.npc);
        for (int i = 0; i < this.levelDealPublic.cards.Length; i++)
        {
            if (i >= pokers.Count)
            {
                break;
            }
            IPoker poker = pokers[i];

            GameObject mode = this.modeContainer.transform.GetChild(i).gameObject;

            GameObject modeImage = mode.transform.Find("modeTitle/modeImage").gameObject;
            ImageUnit.loadSmallSuitImage(modeImage, poker);

            GameObject matchImageA = mode.transform.Find("matchImage/matchImageA").gameObject;
            ImageUnit.loadSmallSuitImage(matchImageA, poker); 
        }
    }

    private void setModeContentSuit(GameObject mode,IPoker poker) {
        GameObject matchImageB = mode.transform.Find("matchImage/matchImageB").gameObject;
        ImageUnit.loadSmallSuitImage(matchImageB, poker);
    }

    private void setModeContentState(GameObject mode,bool state) {
        GameObject modeTitle = mode.transform.Find("modeTitle/modeImage").gameObject;
        modeTitle.SetActive(!state);

        GameObject matchImageB = mode.transform.Find("matchImage/matchImageB").gameObject;
        matchImageB.transform.parent.gameObject.SetActive(state);

        GameObject okBtn = mode.transform.Find("okBtn").gameObject;
        okBtn.SetActive(state);
    }

    private void resetLevelDealHandState(GameObject gameObject) {
        for (int j = 0; j < this.levelDealHand.cards.Length; j++)
        {
            GameObject handGameObject = this.levelDealHand.cards[j].gameObject;
            if (handGameObject != gameObject)
            {
                handGameObject.transform.eulerAngles = new Vector3(0, 0, 0);
                handGameObject.GetComponent<DraggableUI>().resetInitPos();
                handGameObject.GetComponent<BarrierPoker>().setSelected(false);
            }
        }
    }

    private void bindMatchLevelDealHand() {
        GameObject npcPoker = this.getDealCard(this.levelDealPublic, BarrierDataMgr.Instance.getMatchPointA());
        GameObject playerPoker = this.getDealCard(this.levelDealHand, BarrierDataMgr.Instance.getMatchPointB());
        this.setMatchLevelDealHand(playerPoker, npcPoker);
    }

    private void setMatchLevelDealHand(GameObject playerPoker, GameObject npcPoker)
    {
        if (playerPoker == null || npcPoker == null)
        {
            return;
        }

        //保持手牌原来的 z，写 0 会把牌拉离画布平面（ScreenSpaceCamera 下尤其明显）
        playerPoker.transform.eulerAngles = new Vector3(0, 0, -8);
        playerPoker.transform.position = new Vector3(npcPoker.transform.position.x + 0.32f,
                                                    npcPoker.transform.position.y,
                                                    playerPoker.transform.position.z);

        //先选中再走业务逻辑，中途即使抛异常，选中态也不会丢
        this.setPokerSelected(npcPoker, true);
        this.setPokerSelected(playerPoker, true);
       
        int index = 0;
        CardView[] cards = this.levelDealPublic.cards;
        for (int i = 0; i < cards.Length; i++)
        {
            if (cards[i].gameObject == npcPoker) {
                index = i;
                break;
            }
        }

        GameObject modeGameObject = this.modeContainer.transform.GetChild(index).gameObject;
        this.setModeContentState(modeGameObject, true);
        this.setModeContentSuit(modeGameObject, npcPoker.GetComponent<BarrierPoker>().getPoker());
        this.resetLevelDealHandState(playerPoker);
    }

    private void addDealCardDrag(GameObject card, Vector3 initPos)
    {
        if (card == null) {
            return;
        }

        DraggableUI drag = card.GetComponent<DraggableUI>();
        if (drag == null) {
            drag = card.AddComponent<DraggableUI>();
        }
        drag.initPos(initPos);
        //演示牌没有对局的匹配流程：按下选中，松手必弹回原位并取消选中。
        drag.setDownCallBack((GameObject gameObject) => {
            CardView[] cards = this.levelDealPublic.cards;
            for (int i = 0; i < cards.Length; i++)
            {
                this.setPokerSelected(cards[i].gameObject, false);
            }

            for (int i = 0; i < 3; i++)
            {
                this.setModeContentState(this.modeContainer.transform.GetChild(i).gameObject,false);
            }
            this.setPokerSelected(gameObject, true);
            gameObject.transform.eulerAngles = new Vector3(0, 0, 0);
            return true;
        });

        drag.setUpCallBack((GameObject gameObject) => {
            CardView[] cards = this.levelDealPublic.cards;
            for (int i = 0; i < cards.Length; i++)
            {
                GameObject npcPoker = cards[i].gameObject;
                Vector3 pointLocal1 = npcPoker.transform.InverseTransformPoint(gameObject.transform.position);
                Vector3 pointLocal2 = npcPoker.transform.InverseTransformPoint(npcPoker.transform.position);
                float scaleX = npcPoker.GetComponent<RectTransform>().localScale.x;
                float scaleY = npcPoker.GetComponent<RectTransform>().localScale.y;
                float pokerWidth = npcPoker.GetComponent<RectTransform>().rect.width;
                float pokerHeight = npcPoker.GetComponent<RectTransform>().rect.height;
                if (pointLocal2.x - pokerWidth * scaleX / 2 < pointLocal1.x &&
                    pointLocal2.x + pokerWidth * scaleX / 2 > pointLocal1.x &&
                    pointLocal2.y - pokerHeight * scaleY / 2 < pointLocal1.y &&
                    pointLocal2.y + pokerHeight * scaleY / 2 > pointLocal1.y)
                {
                    int matchPointA = this.getPokerValue(npcPoker);
                    int matchPointB = this.getPokerValue(gameObject);
                    int pokerPosX = (int)gameObject.transform.position.x;
                    int pokerPosY = (int)gameObject.transform.position.y;
                    GameReqMgr.Instance.requestMatchPoker(matchPointA, matchPointB, pokerPosX, pokerPosY);

                    this.setMatchLevelDealHand(gameObject, npcPoker);
                    return true;
                }
            }

            if (BarrierDataMgr.Instance.getMatchPointB() == this.getPokerValue(gameObject)){
                GameReqMgr.Instance.requestUnMatchPoker();
            }

            //没匹配上，牌会弹回原位：取消选中
            this.setPokerSelected(gameObject, false);
            return false;
        });
        
    }

    //playerPokers 的牌是 Poker 组件，演示牌/新版牌是 BarrierPoker，统一在这里取牌值，避免GetComponent<BarrierPoker>()在旧牌上空引用。
    private int getPokerValue(GameObject pokerGameObject)
    {
        if (pokerGameObject == null) {
            return 0;
        }

        BarrierPoker barrierPoker = pokerGameObject.GetComponent<BarrierPoker>();
        if (barrierPoker != null && barrierPoker.getPoker() != null) {
            return barrierPoker.getPoker().getValue();
        }
        return 0;
    }

    //选中框：BarrierPoker 走 setSelected，Poker 直接开关 selected 子节点。
    private void setPokerSelected(GameObject pokerGameObject, bool value)
    {
        if (pokerGameObject == null) {
            return;
        }

        BarrierPoker barrierPoker = pokerGameObject.GetComponent<BarrierPoker>();
        if (barrierPoker != null) {
            barrierPoker.setSelected(value);
            return;
        }
    }

    private void showChapterInfo() {
        Chapter chapter = GameStaticConfigMgr.Instance.getChapterConfig().getChapter(BarrierDataMgr.Instance.getChapterId());
        if (chapter == null) return;

        this.title.GetComponent<Text>().text = chapter.title;
        this.desc.GetComponent<Text>().text = chapter.bossDesc;
    }

    private void showRefreshNpcPokerNum() {
        int number = BarrierDataMgr.Instance.getRefreshNpcPokerNum();
        this.refreshNpcPokerNum.GetComponent<Text>().text = number.ToString();
        this.refreshNpcPokerBtn.GetComponent<Button>().interactable = number > 0;
    }

    private void showRefreshPlayerPokerNum()
    {
        int number = BarrierDataMgr.Instance.getRefreshPlayerPokerNum();
        this.refreshPlayerPokerNum.GetComponent<Text>().text = number.ToString();
        this.refreshPlayerPokerBtn.GetComponent<Button>().interactable = number > 0;
    }

    // Start is called before the first frame update
    void Start()
    {
        EventDispatcher.Instance.on(GameConst.BARRIERVIEW_EXIT, this.exitPageHandle);
    }

    private void OnDestroy(){
        EventDispatcher.Instance.on(GameConst.BARRIERVIEW_EXIT, this.exitPageHandle);
    }

    // Update is called once per frame
    void Update()
    {
       
    }

    public void exitPageHandle(params System.Object[] obj)
    {
        string pageName = Enum.GetName(typeof(PageIndex), GameDataMgr.Instance.getPageIndex());
        UIMgr.Instance.showView(pageName);
    }
        

    public void onDealPokerClick()
    {
        GameReqMgr.Instance.requestDealPoker();
        GameMessage.Instance.setHandleMessageComplete();
    }

    private void refreshPokerType(BarrierDealType type, GameObject parent,int value) {
        for (int i = parent.transform.childCount - 1; i > -1; i--){
            GameObject child = parent.transform.GetChild(i).gameObject;
            Poker poker = child.GetComponent<Poker>();
            if (poker != null && poker.getPoker().getValue() != value)
            {
                Destroy(child);
            }
        }
        GameReqMgr.Instance.requestRefreshPoker(type);
        GameMessage.Instance.setHandleMessageComplete();
    }
    public void onRefreshNpcPokerClick()
    {
        this.showRefreshNpcPokerNum();
    }

    public void onRefreshPlayerPokerClick()
    {
        this.showRefreshPlayerPokerNum();
    }


    public void onCardClick()
    {
    }

    public void onSureClick(int index)
    {
        GameReqMgr.Instance.requestSurePoker();
        GameMessage.Instance.setHandleMessageComplete();
    }

    public void onSearchClick()
    {

    }

    public void onPlayerImprintClick() {
        GameReqMgr.Instance.requestImprint(1);
        GameMessage.Instance.setHandleMessageComplete();
    }

    public void onNpcImprintClick() {
        GameReqMgr.Instance.requestImprint(0);
        GameMessage.Instance.setHandleMessageComplete();
    }

    public void onPopClick()
    {
        UIMgr.Instance.showView("PopView");
    }

    public void onSwitchLight()
    {
        bool lampOn = this.controller.Current.lampOn;
        this.windowShadow.SetActive(lampOn);
        this.controller.SetLamp(!lampOn);
    }
}
