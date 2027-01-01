using System;
using System.Collections;
using System.Collections.Generic;
using Miscalculation.CharacterLobby;
using Miscalculation.BattleUI;
using Miscalculation.Motion.Card;
using Miscalculation.Motion.LevelSelect;
using Miscalculation.Motion.DebugConsole;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

public class BarrierView : MonoBehaviour, IBaseView
{
    public GameObject searchBtn;
    public GameObject refreshNpcPokerBtn;
    public GameObject refreshPlayerPokerBtn;
    public GameObject refreshNpcPokerNum;
    public GameObject refreshPlayerPokerNum;
    public GameObject title;
    public GameObject desc;
    public Texture2D interactionNoise;
    public GameObject levelPublic;
    public GameObject levelHand;
    public GameObject console;
    public GameObject modeContainer;

    public LobbyController controller;
    public Graphic[] arrivingProps;
    public LobbySceneItem inkLight;
    public LobbySceneItem paperLight;
    public Graphic[] litGraphics;
    public DiagonalInk healthInk;
    public DiagonalInk magicInk;
    public Text chapterProgress;
    public RectTransform progressTrack;
    public Image[] chapterNodes;
    public RectTransform currentNode;
    public Sprite completedNode;
    public Sprite[] dotVariants;
    public void init()
    {
        GameMessage.Instance.clearCacheMessage();
        if (!controller) return;
        // UIMgr 先完成新页初始化再卸载旧页，按来源区分开局和其他入场。
        var source = transform.parent ? transform.parent.Find(nameof(LobbyView)) : null;
        var lobby = source ? source.GetComponent<LobbyView>() : null;
        if (lobby && lobby.OpeningBarrier && lobby.controller)
        {
            controller.Initialize(lobby.controller);
            BarrierTableChange.Play(lobby, this);
        }
        else controller.Initialize();

        // 在首次绘制之前绑定整张桌面的光照，避免关灯开局先亮一帧。
        if (!inkLight || !paperLight || controller.Current == null) return;
        controller.RegisterSceneItem(inkLight);
        controller.RegisterSceneItem(paperLight);
        paperLight.target.material.EnableKeyword("LOBBY_CARD_PAPER");
        foreach (var graphic in litGraphics) graphic.material = inkLight.target.material;
    }

    public void beforeShow()
    {

    }

    public void refresh()
    {

    }

    public void afterShow()
    {
        this.searchBtn.SetActive(true);
        // 搜证暂时只演示本页的一次使用，重新进入页面时恢复，不接入局内数据。
        this.searchBtn.GetComponent<BarrierActionButton>().SetCount(1);
        this.modeContainer.SetActive(false);

        this.initSequenCards();
        this.setCardDraggable();
        this.showChapterInfo();
        RefreshPlayerInk(null);
        this.showRefreshNpcPokerNum();
        this.showRefreshPlayerPokerNum();

        BarrierState state = BarrierDataMgr.Instance.getState();
        // 从存档直接进关卡和从主菜单点继续都走这里。首发与过关补牌仍走原分支。
        bool openingSave = !tableVisited &&
            (state == BarrierState.dragPoker || state == BarrierState.matchPoker);
        tableVisited = true;
        Debug.Log("BarrierState ===" + state);

        switch (state)
        {
            case BarrierState.startPoker:
                GameReqMgr.Instance.requestNewBarrier();
                GameMessage.Instance.setHandleMessageComplete();
                this.hideDealCards(this.levelDealPublic);
                this.hideDealCards(this.levelDealHand);
                this.bindOptionalConsole();
                break;
            case BarrierState.fillPoker:
                GameReqMgr.Instance.requestFillPoker();
                GameMessage.Instance.setHandleMessageComplete();
                break;
        }
        this.initDealCards(this.levelDealPublic, BarrierDealType.npc);
        this.initDealCards(this.levelDealHand, BarrierDealType.player);

        if (state == BarrierState.startPoker) {
            RememberRow(levelDealPublic);
            RememberRow(levelDealHand);
        } else {
            if (openingSave)
            {
                // 每次启动只为画面取一次新种子，不推进玩法随机数，也不触发发牌请求。
                string seed = Guid.NewGuid().ToString("N");
                RememberRow(levelDealPublic, seed + ":public");
                RememberRow(levelDealHand, seed + ":hand",
                    state == BarrierState.matchPoker ? BarrierDataMgr.Instance.getMatchPointB() : 0);
            }
            this.setCardPosition(this.levelDealPublic);
            this.setCardPosition(this.levelDealHand);
            this.setModePokerSuit();
            // 续局要先绑定真实的牌和目标位，再恢复桌面的叠牌与确认框。
            if (state == BarrierState.matchPoker) this.bindMatchLevelDealHand();
        }
    }


    //---- 发牌演示：Optional Console 的指令 → root/Design 1920x1080/LevelDeal 里的 CardDealSequence ----
    private GlobalMotionDebugConsole consoleCtrl;
    private Miscalculation.Motion.Card.CardDealSequence levelDealPublic;
    private Miscalculation.Motion.Card.CardDealSequence levelDealHand;
    private Coroutine levelDealRoutine;
    private Coroutine refreshDealRoutine;
 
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

        this.setModePokerSuit();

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
            var content = gameObject.GetComponent<BarrierPoker>();
            // 重发时保留已配对卡的绑定和过渡层，避免在重建中间闪回完整彩图。
            if (ReferenceEquals(content.getPoker(), poker) && poker != null && poker.getValue() != 0) continue;
            if (content.TryGetComponent<BarrierHandMotion>(out var hand)) hand.ResetForDeal();
            content.loadPokerRes(poker);
            if (inkLight && paperLight) content.BindLight(inkLight.target.material, paperLight.target.material);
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

    // 关卡页会在返回主菜单时销毁。只记本次运行的两排牌，绝不把抓取、吸附或飞行中的姿态当作落位。
    // 存相对标准牌位的偏移而非屏幕坐标，窗口尺寸改变后也能按当前 Canvas 还原。
    private struct Landing
    {
        public IPoker poker;
        public int value, chapter, level;
        public Vector2 offset;
        public float angle;
        public bool scatterPair;
    }

    private static bool tableVisited;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetVisit() => tableVisited = false;

    private static readonly Landing[] publicLandings = new Landing[3];
    private static readonly Landing[] handLandings = new Landing[3];

    private Landing[] Landings(CardDealSequence row) => row == levelDealPublic ? publicLandings : handLandings;

    private void RememberRow(CardDealSequence row, string seed = null, int pairedValue = 0)
    {
        var poses = Landings(row);
        Array.Clear(poses, 0, poses.Length);
        if (!row || row.stage == null || !row.stage.coordinateRoot) return;
        // 不传恢复种子时与 CardDealSequence.Play 的首发种子完全一致。
        string prefix = seed ?? row.stage.coordinateRoot.name;
        for (int i = 0; i < row.cards.Length && i < poses.Length; i++)
        {
            RememberLanding(row, i, prefix + ":" + i);
            poses[i].scatterPair = pairedValue != 0 && poses[i].value == pairedValue;
        }
    }

    private void RememberLanding(CardDealSequence row, int index, string seed)
    {
        var poses = Landings(row);
        if (index >= poses.Length || !row.player) return;
        var poker = row.cards[index].GetComponent<BarrierPoker>().getPoker();
        if (poker == null || poker.getValue() == 0) return;

        // 在发牌前取同一次 LevelDeal 的最终散落量。即使发牌途中离场，也不会记下半空中的位置。
        var drift = CardMotionPlayer.SampleLandingDrift(seed);
        var land = row.player.Profile.land;
        var data = BarrierDataMgr.Instance;
        poses[index] = new Landing {
            poker = poker, value = poker.getValue(), chapter = data.getChapterId(), level = data.getBarrierId(),
            offset = new Vector2(drift.x * land.scatterXPx, -drift.y * land.scatterYPx),
            angle = -drift.z * land.rotationJitterDeg
        };
    }

    private void setCardPosition(Miscalculation.Motion.Card.CardDealSequence sequence) {
        if (sequence == null || sequence.cards == null)
        {
            return;
        }

        var poses = Landings(sequence);
        var data = BarrierDataMgr.Instance;
        for (int i = 0; i < sequence.cards.Length; i++)
        {
            var card = sequence.cards[i].GetComponent<BarrierPoker>();
            var root = sequence.cards[i].motionRoot;
            var slot = sequence.stage.targetSlots[i];
            card.gameObject.SetActive(true);
            root.SetPositionAndRotation(slot.position, slot.rotation);
            // 先还原每张牌各自的落位，再恢复配对。撤回时手牌才能回到当时的原位。
            var pose = i < poses.Length ? poses[i] : default;
            if (pose.poker != null && ReferenceEquals(pose.poker, card.getPoker())
                && pose.value == pose.poker.getValue() && pose.chapter == data.getChapterId()
                && pose.level == data.getBarrierId())
            {
                root.anchoredPosition += pose.offset;
                root.localRotation = Quaternion.Euler(0f, 0f, pose.angle);
            }
            card.setFace();
        }
    }

    private void setCardDraggable()
    {
        var settings = console.GetComponent<GlobalMotionDebugConsole>().levelInteraction;
        settings.Validate();
        foreach (var card in levelDealPublic.cards)
        {
            if (!card.TryGetComponent<LevelCardDropTarget>(out var target))
                target = card.gameObject.AddComponent<LevelCardDropTarget>();
            target.feedbackVisual = card.GetComponent<BarrierPoker>().interactionVisual;
        }
        for (int i = 0; i < levelDealHand.cards.Length; i++)
        {
            var hand = levelDealHand.cards[i].GetComponent<BarrierPoker>();
            addDealCardDrag(hand, settings, (uint)(170 + i));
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

            GameObject modeTitle = mode.transform.Find("modeTitle/modeTitle").gameObject;
            ImageUnit.loadModeTitle(modeTitle, poker);

            GameObject matchImageA = mode.transform.Find("matchImage/matchImageA").gameObject;
            ImageUnit.loadSmallSuitImage(matchImageA, poker); 
        }
        this.modeContainer.SetActive(true);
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

    private BarrierHandMotion grabbedHand;
    private BarrierHandMotion pairedHand;
    private BarrierPoker pairedPublic;
    private int pairedColumn;

    private void bindMatchLevelDealHand()
    {
        var data = BarrierDataMgr.Instance;
        var npc = getDealCard(levelDealPublic, data.getMatchPointA());
        var hand = getDealCard(levelDealHand, data.getMatchPointB());
        if (npc && hand) SetPair(hand.GetComponent<BarrierHandMotion>(), npc.GetComponent<BarrierPoker>(), true);
    }

    private void SetPair(BarrierHandMotion hand, BarrierPoker npc, bool restoring)
    {
        // 换牌真正命中后再清掉旧列。替换同一列时不闪灭标题和确认按钮。
        if (pairedPublic && pairedPublic != npc) HidePair();
        if (pairedHand && pairedHand != hand) pairedHand.Return();
        pairedHand = hand;
        pairedPublic = npc;
        pairedColumn = Array.IndexOf(levelDealPublic.cards, npc.card);
        // 仅重启时已存在的配对沿用该手牌自己的散落量。玩家重新配对后按原来的 0° 吸附。
        var poker = hand.GetComponent<BarrierPoker>();
        int index = Array.IndexOf(levelDealHand.cards, poker.card);
        var pose = default(Landing);
        if (index >= 0 && index < handLandings.Length)
        {
            if (!restoring) handLandings[index].scatterPair = false;
            var cached = handLandings[index];
            if (cached.scatterPair && ReferenceEquals(cached.poker, poker.getPoker()))
                pose = cached;
        }
        hand.Attach(npc.GetComponent<LevelCardDropTarget>(), restoring, pose.offset, pose.angle);
        ShowPair();
    }

    private void HidePair()
    {
        pairedPublic.setSelected(false);
        setModeContentState(modeContainer.transform.GetChild(pairedColumn).gameObject, false);
    }

    private void ShowPair()
    {
        if (!pairedHand || !pairedPublic) return;
        pairedPublic.setSelected(true);
        var mode = modeContainer.transform.GetChild(pairedColumn).gameObject;
        setModeContentState(mode, true);
        setModeContentSuit(mode, pairedHand.GetComponent<BarrierPoker>().getPoker());
    }

    private bool CanDrag => !InputLocked && levelDealRoutine == null && refreshDealRoutine == null;

    private void addDealCardDrag(BarrierPoker poker, LevelSelectMotionProfile settings, uint seed)
    {
        var card = poker.gameObject;
        var drag = card.GetComponent<DraggableUI>();
        if (!drag) drag = card.AddComponent<DraggableUI>();
        var motion = card.GetComponent<BarrierHandMotion>();
        if (!motion) motion = card.AddComponent<BarrierHandMotion>();
        motion.Bind(poker, controller, settings, interactionNoise, seed);
        drag.dragMoved = motion.Drag;
        drag.setDownCallBack(_ => {
            if (!CanDrag || grabbedHand) return false;
            grabbedHand = motion;
            // 只有抓起配对中的上层牌才暂时收起提示，其余牌拖空时不触碰原配对。
            if (motion == pairedHand && pairedPublic) HidePair();
            motion.Press();
            return true;
        });

        drag.setUpCallBack(_ => {
            grabbedHand = null;
            if (!CanDrag)
            {
                if (motion == pairedHand) SetPair(motion, pairedPublic, true);
                else motion.Return();
                return true;
            }
            // 点击上层手牌直接撤回。只有实际拖动才尝试按原牌心判定换列或换牌。
            if (drag.HasDragged)
            {
                foreach (var npc in levelDealPublic.cards)
                {
                    var point = npc.motionRoot.InverseTransformPoint(card.transform.position);
                    var half = npc.motionRoot.rect.size * .5f;
                    var scale = npc.motionRoot.localScale;
                    if (Mathf.Abs(point.x) >= half.x * scale.x || Mathf.Abs(point.y) >= half.y * scale.y) continue;

                    var target = npc.GetComponent<BarrierPoker>();
                    var release = card.transform.position;
                    GameReqMgr.Instance.requestMatchPoker(target.getPoker().getValue(), poker.getPoker().getValue(),
                        (int)release.x, (int)release.y);
                    SetPair(motion, target, false);
                    return true;
                }
            }
            if (pairedHand == motion)
            {
                GameReqMgr.Instance.requestUnMatchPoker();
                pairedHand = null;
                pairedPublic = null;
            }
            motion.Return();
            return true;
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
        ShowChapterProgress(chapter.childTotal, BarrierDataMgr.Instance.getBarrierId());
    }

    // 只读本章实际进度。未记录历史花色时，用统一的黑桃小牌作完成标记。
    private void ShowChapterProgress(int total, int current)
    {
        if (!chapterProgress || !progressTrack || !currentNode || chapterNodes == null ||
            dotVariants == null || dotVariants.Length == 0 || total < 1) return;
        chapterProgress.text = $"进度：{current}/{total}";
        int visible = Mathf.Min(chapterNodes.Length, total);
        // 同一节点会在小牌和小点之间复用。小牌随轨道倾斜，小点和当前关红圈保持正向。
        var upright = Quaternion.Inverse(progressTrack.localRotation);
        currentNode.localRotation = upright;
        currentNode.gameObject.SetActive(current > 0 && current <= visible);
        for (int i = 0; i < chapterNodes.Length; i++)
        {
            Image node = chapterNodes[i];
            node.gameObject.SetActive(i < visible);
            if (i >= visible) continue;
            bool completed = i + 1 < current;
            node.sprite = completed ? completedNode : dotVariants[i % dotVariants.Length];
            node.rectTransform.localRotation = completed ? Quaternion.identity : upright;
            node.SetNativeSize();
            var position = new Vector2(visible == 1 ? 0 : progressTrack.rect.width * (i / (visible - 1f) - .5f), 0);
            node.rectTransform.anchoredPosition = position;
            if (i + 1 == current) currentNode.anchoredPosition = position;
        }
    }

    private void showRefreshNpcPokerNum() {
        int number = BarrierDataMgr.Instance.getRefreshNpcPokerNum();
        this.refreshNpcPokerBtn.GetComponent<BarrierActionButton>().SetCount(number);
    }

    private void showRefreshPlayerPokerNum()
    {
        int number = BarrierDataMgr.Instance.getRefreshPlayerPokerNum();
        this.refreshPlayerPokerBtn.GetComponent<BarrierActionButton>().SetCount(number);
    }

    // 请求先结算并存档，退出消息由 Main 定时派发。排队期间也要挡住连点和键盘提交。
    private bool waitingForExit;
    private string exitTarget;
    internal bool InputLocked => !isActiveAndEnabled || waitingForExit || exitTarget != null
        || (controller && controller.Transitioning);

    // 关卡只显示战斗纸卡上的当前填色。数值和消息完成回调仍由原 PlayerInfo 负责。
    private void RefreshPlayerInk(object[] _)
    {
        var player = PlayerDataMgr.Instance;
        float maxHP = player.getMaxHP();
        float maxMagic = player.getMaxMagic();
        SetPlayerInk(maxHP > 0 ? player.getHP() / maxHP : 0f,
                     maxMagic > 0 ? player.getMagic() / maxMagic : 0f);
    }

    // DiagonalInk 的 Fill 是沿矩形对角线的裁切位置。斜线透明边和中卡遮挡会让两端提前空或满。
    // 仅关卡换算可见墨量。按两张纸卡的空、满画面差值沿各自裁切方向累计，每 2.5% 反查一次。
    // 若更换笔迹或调整中卡遮挡，需重新标定这两条曲线。战斗沿用原有裁切。
    private static readonly float[] HealthInkCuts =
    {
        0.25579f, 0.35444f, 0.37576f, 0.39606f, 0.41262f, 0.42792f, 0.44491f, 0.45879f,
        0.46945f, 0.47899f, 0.48822f, 0.49754f, 0.50739f, 0.51698f, 0.52541f, 0.53321f,
        0.54148f, 0.54995f, 0.55991f, 0.57299f, 0.58523f, 0.59774f, 0.60876f, 0.61993f,
        0.63134f, 0.64149f, 0.65030f, 0.65919f, 0.66809f, 0.67701f, 0.68616f, 0.69631f,
        0.70641f, 0.71600f, 0.72884f, 0.74074f, 0.75151f, 0.76310f, 0.77668f, 0.79239f,
        0.81428f,
    };

    private static readonly float[] MagicInkCuts =
    {
        0.10150f, 0.15955f, 0.19452f, 0.25330f, 0.30487f, 0.35955f, 0.37987f, 0.40115f,
        0.42471f, 0.44002f, 0.45409f, 0.46815f, 0.48924f, 0.50309f, 0.51258f, 0.52127f,
        0.53065f, 0.53924f, 0.54862f, 0.56112f, 0.58299f, 0.59483f, 0.60643f, 0.62752f,
        0.64002f, 0.65096f, 0.66112f, 0.67049f, 0.68014f, 0.69080f, 0.70018f, 0.70877f,
        0.71735f, 0.72909f, 0.74784f, 0.76190f, 0.77518f, 0.79362f, 0.81346f, 0.83789f,
        0.87095f,
    };

    private static float InkCut(float ratio, float[] cuts)
    {
        if (float.IsNaN(ratio) || ratio <= 0f) return 0f;
        if (ratio >= 1f) return 1f;
        float position = ratio * (cuts.Length - 1);
        int index = Mathf.FloorToInt(position);
        return Mathf.Lerp(cuts[index], cuts[index + 1], position - index);
    }

    private void SetPlayerInk(float healthRatio, float magicRatio)
    {
        if (healthInk) healthInk.Fill = InkCut(healthRatio, HealthInkCuts);
        if (magicInk) magicInk.Fill = InkCut(magicRatio, MagicInkCuts);
    }

    private void OnEnable()
    {
        EventDispatcher.Instance.on(GameConst.UPDATE_PLAYER_INFO, RefreshPlayerInk);
        EventDispatcher.Instance.on(GameConst.BARRIERVIEW_EXIT, exitPageHandle);
    }

    private void OnDisable()
    {
        EventDispatcher.Instance.off(GameConst.UPDATE_PLAYER_INFO, RefreshPlayerInk);
        EventDispatcher.Instance.off(GameConst.BARRIERVIEW_EXIT, exitPageHandle);
        if (controller) controller.ExitCompleted -= completeExit;
        grabbedHand = null;
        if (levelDealHand)
        {
            foreach (var item in levelDealHand.cards)
                if (item && item.TryGetComponent<BarrierHandMotion>(out var motion)) motion.SettleForHide();
            ShowPair();
        }
        waitingForExit = false;
        exitTarget = null;
    }

    private void lockExitInput()
    {
        waitingForExit = true;
        if (controller && controller.transitionCover) controller.transitionCover.raycastTarget = true;
        var events = EventSystem.current;
        if (events && !events.alreadySelecting) events.SetSelectedGameObject(null);
    }

    public void exitPageHandle(params System.Object[] obj)
    {
        playExitTo(Enum.GetName(typeof(PageIndex), GameDataMgr.Instance.getPageIndex()));
    }

    internal void playExitTo(string pageName)
    {
        if (!isActiveAndEnabled || exitTarget != null) return;
        if (string.IsNullOrEmpty(pageName) || pageName == nameof(BarrierView))
        {
            releaseExitInput();
            return;
        }
        if (!waitingForExit) lockExitInput();
        exitTarget = pageName;
        if (!controller || !controller.isActiveAndEnabled || controller.Current == null || !controller.transitionCover)
        {
            completeExit();
            return;
        }
        controller.ExitCompleted += completeExit;
        controller.PlayExit();
    }

    private void completeExit()
    {
        if (controller) controller.ExitCompleted -= completeExit;
        if (!isActiveAndEnabled || exitTarget == null) return;
        // UIMgr 同步将新页面挂到同级。配置缺失时会直接返回，Prefab 缺失时 Instantiate 会抛错。
        var layer = transform.parent;
        string target = exitTarget;
        try
        {
            UIMgr.Instance.showView(target);
            if (layer && layer.Find(target)) return;
            Debug.LogWarning("[Barrier] 目标页面未打开：" + target, this);
        }
        catch (ArgumentException ex) when (layer && !layer.Find(target))
        {
            Debug.LogWarning("[Barrier] 无法实例化目标页面 " + target + "：" + ex.Message, this);
        }
        releaseExitInput();
    }

    private void releaseExitInput()
    {
        waitingForExit = false;
        exitTarget = null;
        if (!controller || !controller.transitionCover) return;
        controller.transitionCover.raycastTarget = false;
        if (controller.BlackAlpha > 0f) controller.PlayEntrance();
    }

    public void onDealPokerClick()
    {
        if (InputLocked) return;
        GameReqMgr.Instance.requestDealPoker();
        GameMessage.Instance.setHandleMessageComplete();
    }

    //新发的牌从牌堆（stage.sourceAnchor）飞到目标槽位，已匹配保留的牌不动。
    private List<Miscalculation.Motion.Card.CardDealRequest> collectRefreshDealRequests(
        Miscalculation.Motion.Card.CardDealSequence sequence,
        BarrierDealType type,
        List<IPoker> oldPokers)
    {
        List<Miscalculation.Motion.Card.CardDealRequest> requests =
            new List<Miscalculation.Motion.Card.CardDealRequest>();
        if (sequence == null || sequence.cards == null) {
            return requests;
        }

        List<IPoker> pokers = BarrierDataMgr.Instance.getPokers(type);
        int count = Mathf.Min(sequence.cards.Length, pokers.Count);
        for (int i = 0; i < count; i++)
        {
            IPoker poker = pokers[i];
            IPoker oldPoker = oldPokers != null && i < oldPokers.Count ? oldPokers[i] : null;
            //重发只替换未匹配的牌：引用没变的槽位保留在桌面上，不重新发牌。
            if (oldPoker != null && ReferenceEquals(oldPoker, poker) && poker.getValue() != 0) {
                continue;
            }

            //先隐藏旧牌面，避免从牌堆起飞前露出上一轮的牌。
            sequence.cards[i].gameObject.SetActive(false);
            // 沿用 PlaySubset 的默认种子。新页面里的实例编号不同，必须用本次重发的编号。
            var card = sequence.cards[i];
            string seed = sequence.stage.coordinateRoot.name + ":slot:" + i + ":card:" + card.GetInstanceID();
            RememberLanding(sequence, i, seed);
            requests.Add(new CardDealRequest(card, i, seed));
        }
        return requests;
    }

    private IEnumerator playRefreshDeal(
        Miscalculation.Motion.Card.CardDealSequence sequence,
        List<Miscalculation.Motion.Card.CardDealRequest> requests,
        Action onComplete)
    {
        Canvas.ForceUpdateCanvases();
        yield return null;
        yield return sequence.PlaySubset(requests);
        this.refreshDealRoutine = null;
        if (onComplete != null) {
            onComplete();
        }
    }

    private void refreshPokerType(BarrierDealType type, Miscalculation.Motion.Card.CardDealSequence sequence) {
        int remain = type == BarrierDealType.npc
            ? BarrierDataMgr.Instance.getRefreshNpcPokerNum()
            : BarrierDataMgr.Instance.getRefreshPlayerPokerNum();
        if (remain <= 0 || sequence == null) {
            return;
        }
        //上一轮发牌动画没结束前不重复触发，避免同一张牌被两条动画同时控制。
        if (this.levelDealRoutine != null || this.refreshDealRoutine != null) {
            return;
        }

        //记录重发前的牌引用，重发后引用变化的槽位才是真正从牌堆补到的新牌。
        List<IPoker> oldPokers = new List<IPoker>(BarrierDataMgr.Instance.getPokers(type));

        GameReqMgr.Instance.requestRefreshPoker(type);
        GameMessage.Instance.setHandleMessageComplete();

        //重新读取重发后的牌数据并刷新界面（重发只替换未匹配的牌，已匹配的牌保留）
        this.initDealCards(sequence, type);

        //loadPokerRes 会重置选中态，已匹配的牌需要恢复选中框并留在原位。
        if (BarrierDataMgr.Instance.getState() == BarrierState.matchPoker)
        {
            int matchPoint = type == BarrierDealType.npc
                ? BarrierDataMgr.Instance.getMatchPointA()
                : BarrierDataMgr.Instance.getMatchPointB();
            GameObject matchedPoker = this.getDealCard(sequence, matchPoint);
            if (matchedPoker != null && !matchedPoker.GetComponent<BarrierPoker>().selected.enabled) {
                this.setPokerSelected(matchedPoker, true);
            }
        }

        if (type == BarrierDealType.npc) {
            this.showRefreshNpcPokerNum();
        } else {
            this.showRefreshPlayerPokerNum();
        }

        //动画配置缺失时退回到直接摆牌，避免新牌被隐藏后永远不显示。
        if (sequence.player == null || sequence.stage == null) {
            this.setCardPosition(sequence);
            if (type == BarrierDealType.npc) {
                this.setModePokerSuit();
            }
            return;
        }

        List<Miscalculation.Motion.Card.CardDealRequest> requests =
            this.collectRefreshDealRequests(sequence, type, oldPokers);
        if (requests.Count == 0) {
            if (type == BarrierDealType.npc) {
                this.setModePokerSuit();
            }
            return;
        }

        this.refreshDealRoutine = this.StartCoroutine(this.playRefreshDeal(sequence, requests, () => {
            //公共牌落位后再刷新花色与标题，避免提前把新牌的信息显示出来。
            if (type == BarrierDealType.npc) {
                this.setModePokerSuit();
            }
        }));
    }

    public void onRefreshNpcPokerClick()
    {
        if (InputLocked) return;
        this.refreshPokerType(BarrierDealType.npc, this.levelDealPublic);
    }

    public void onRefreshPlayerPokerClick()
    {
        if (InputLocked) return;
        this.refreshPokerType(BarrierDealType.player, this.levelDealHand);
    }


    public void onCardClick()
    {
    }

    public void onSureClick(int index)
    {
        if (InputLocked) return;
        int queued = GameMessage.Instance.getMsgCount();
        GameReqMgr.Instance.requestSurePoker();
        // 未完成配对时原请求直接返回，没有退出消息，不可锁住关卡。
        if (GameMessage.Instance.getMsgCount() > queued) lockExitInput();
        GameMessage.Instance.setHandleMessageComplete();
    }

    public void onSearchClick()
    {
        if (InputLocked || !searchBtn.GetComponent<Button>().IsInteractable()) return;
        searchBtn.GetComponent<BarrierActionButton>().SetCount(0);
    }

    public void onPlayerImprintClick() {
        if (InputLocked) return;
        GameReqMgr.Instance.requestImprint(1);
        lockExitInput();
        GameMessage.Instance.setHandleMessageComplete();
    }

    public void onNpcImprintClick() {
        if (InputLocked) return;
        GameReqMgr.Instance.requestImprint(0);
        lockExitInput();
        GameMessage.Instance.setHandleMessageComplete();
    }

    public void onPopClick()
    {
        if (InputLocked) return;
        UIMgr.Instance.showView("PopView");
    }

    public void onSwitchLight()
    {
        if (InputLocked) return;
        bool lampOn = this.controller.Current.lampOn;
        this.controller.SetLamp(!lampOn);
    }
}
