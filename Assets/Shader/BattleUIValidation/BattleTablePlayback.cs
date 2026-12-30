using System;
using System.Collections;
using System.Collections.Generic;
using Miscalculation.Motion.Card;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Miscalculation.BattleUI.Validation
{
    public sealed partial class BattleTable
    {
        bool resourceFlip;
        // 敌方（庄家）演示状态：复刻 FightPokerMgr 的 isNpcStopPoker 判定与自动行动。
        // 与玩家侧的 dealing/dealt 完全独立，避免影响验证脚本对玩家要牌时序的断言。
        int npcPoints, npcDealt;
        bool playerStopped, settled;
        Coroutine npcTurnRoutine;
        const int NpcCardValue = 5;
        // 复刻 FightCardView.gameSettleHandle：停用按钮 → 等 0.5s → 翻牌(FLIPPOKER) → 等 0.5s。
        const float SettleDelay = .5f;
        // 敌方行统一行高（横向中心与玩家共用 rowCenterX，见 LayoutOpponent）。
        float opponentRowY;

        // ==== 敌方真实手牌数据源（由 FightCardView 注入 IPoker 列表，本程序集无法直接引用 IPoker）====
        // 注入后：张数 / 每张是否背面(isBack) / 发一张 / 结算全部翻正 / 开局清空 / 当前点数
        // 全部以 IPoker 数据为准；未注入时沿用内置演示逻辑（独立场景与 BattleProbe）。
        Func<int> opponentCountSource;
        Func<int, bool> opponentIsBackSource;
        Func<OpponentCard> opponentDealHandler;
        Action opponentFlipAllHandler, opponentResetHandler;
        Func<int> opponentPointsSource;
        int opponentBoundCount = -1;

        // 外部流程驱动（FightCardView 真实对局）：要牌/停牌按钮转交给游戏流程（onDealPokerClick/onStopPokerClick），
        // 牌面与点数由流程事件（DEALPOKER/TOTALPOKERPOINT/GAMESETTLE…）驱动；未绑定时仍走内置演示逻辑。
        bool externalDriver;
        Action externalHitHandler, externalStopHandler;
        Func<int> playerCountSource;
        int playerBoundCount = -1;
        // 外部发牌动画串行队列：DEALPOKER 消息按 0.6s 节流，但动画时长可能更长，
        // 逐张排队保证落点与牌位顺序严格对应，结算清台时一并清空。
        readonly Queue<Func<IEnumerator>> dealQueue = new Queue<Func<IEnumerator>>();
        bool dealSequenceRunning;
        // 外部流程发牌消息序号：twoHandPoker 会把 4 条 DEALPOKER 一次性入队后再由消息泵逐条消费，
        // 此时数据层手牌已是最终张数，不能用 count-1 当槽位，否则每条消息都播同一张牌。
        int externalPlayerDealIndex, externalOpponentDealIndex;
        // 真实牌面数据源：FightCardView 注入 IPoker.getValue()（index -> 花色*100+点数），
        // 本程序集不引用 Assembly-CSharp 的 IPoker。牌面与点数同源，避免桌面显示固定样张牌面
        // （如 num_c_2 + num_d_10 = 12）却按真实手牌显示 16 点。
        Func<int, int> playerCardValueSource, opponentCardValueSource;
        readonly Dictionary<string, Sprite> faceSpriteCache = new Dictionary<string, Sprite>();
        // 右上角“详情”按钮（prefab 里只有 RectTransform + TMP 文字，没有可点击组件）：
        // 运行时补透明点击层 + Button，点击后通过外部注入的回调弹 PopView。
        Action detailsClickHandler;
        Button detailsButton;

        public struct OpponentCard
        {
            public bool valid;
            public bool isBack;
            public OpponentCard(bool isBack) { this.isBack = isBack; valid = true; }
        }

        public bool OpponentBound => opponentCountSource != null && opponentIsBackSource != null;
        public bool NpcTurnPending => npcTurnRoutine != null;
        public bool Settled => settled;

        public void BindOpponent(Func<int> count, Func<int, bool> isBack, Func<OpponentCard> deal,
            Action flipAll, Action reset, Func<int> points = null)
        {
            opponentCountSource = count;
            opponentIsBackSource = isBack;
            opponentDealHandler = deal;
            opponentFlipAllHandler = flipAll;
            opponentResetHandler = reset;
            opponentPointsSource = points;
            opponentBoundCount = -1;
            if (!comparison) RefreshOpponent();
        }

        public void UnbindOpponent()
        {
            opponentCountSource = null;
            opponentIsBackSource = null;
            opponentDealHandler = null;
            opponentFlipAllHandler = null;
            opponentResetHandler = null;
            opponentPointsSource = null;
            opponentBoundCount = -1;
        }

        // ==== 真实牌面（与点数同源）====
        // 外部流程注入双方手牌的 IPoker.getValue()：桌面牌面按真实花色/点数渲染，
        // 不再显示 prefab 的固定样张（num_c_2 + num_d_10）而与实际点数不符。
        public void BindCardFaces(Func<int, int> playerValue, Func<int, int> opponentValue)
        {
            playerCardValueSource = playerValue;
            opponentCardValueSource = opponentValue;
            if (!comparison)
            {
                RefreshPlayer();
                RefreshOpponent();
            }
        }

        static readonly string[] SuitCodes = { "", "d", "h", "s", "c" };

        static string RankCode(int rank)
        {
            switch (rank)
            {
                case 11: return "j";
                case 12: return "q";
                case 13: return "k";
                case 14: return "a";
                default: return rank.ToString();
            }
        }

        void SetFaceSprite(Image image, string path)
        {
            if (image == null) return;
            Sprite sprite;
            if (!faceSpriteCache.TryGetValue(path, out sprite))
            {
                sprite = Resources.Load<Sprite>(path);
                if (sprite != null) faceSpriteCache[path] = sprite;
            }
            if (sprite != null && image.sprite != sprite) image.sprite = sprite;
        }

        void ApplyCardFaceValue(CardSlot slot, int value)
        {
            if (slot == null || slot.artwork == null || comparison || value <= 0) return;
            int suitCode = value / 100;
            int rank = value % 100;
            if (suitCode < 1 || suitCode > 4 || rank < 2 || rank > 14) return;
            string suit = SuitCodes[suitCode];
            string rankCode = RankCode(rank);
            var face = slot.artwork;
            if (slot.sampleSprites == null)
            {
                slot.sampleSprites = new Sprite[] {
                    face.rank != null ? face.rank.sprite : null,
                    face.suit != null ? face.suit.sprite : null,
                    face.illustration != null ? face.illustration.sprite : null,
                    face.coloredRank != null ? face.coloredRank.sprite : null,
                    face.coloredSuit != null ? face.coloredSuit.sprite : null,
                    face.coloredIllustration != null ? face.coloredIllustration.sprite : null,
                    face.portraitBacking != null ? face.portraitBacking.sprite : null
                };
            }
            string num = "UI/pokers/21x_card_num_" + suit + "_" + rankCode;
            SetFaceSprite(face.rank, num);
            SetFaceSprite(face.coloredRank, num);
            SetFaceSprite(face.suit, "UI/pokers/21x_card_suit_" + suit + "_01");
            SetFaceSprite(face.coloredSuit, "UI/pokers/21x_card_suit_" + suit + "_02");
            string iconPrefix = rank > 10 ? "UI/pokers/21x_card_icon_" : "UI/pokers/21x_card_icon_worker_";
            SetFaceSprite(face.illustration, iconPrefix + rankCode + "_01");
            SetFaceSprite(face.coloredIllustration, iconPrefix + rankCode + "_02");
            SetFaceSprite(face.portraitBacking, "UI/pokers/21x_card_icon_" + suit + "_01");
        }

        void RestoreSampleFace(CardSlot slot)
        {
            if (slot == null || slot.artwork == null || slot.sampleSprites == null) return;
            var face = slot.artwork;
            var original = slot.sampleSprites;
            if (face.rank != null) face.rank.sprite = original[0];
            if (face.suit != null) face.suit.sprite = original[1];
            if (face.illustration != null) face.illustration.sprite = original[2];
            if (face.coloredRank != null) face.coloredRank.sprite = original[3];
            if (face.coloredSuit != null) face.coloredSuit.sprite = original[4];
            if (face.coloredIllustration != null) face.coloredIllustration.sprite = original[5];
            if (face.portraitBacking != null) face.portraitBacking.sprite = original[6];
        }

        // 按真实敌方手牌刷新：slot i 对应 IPoker 列表第 i 张（左→右），正反面由 isBack() 决定。
        public void RefreshOpponent()
        {
            if (comparison || !OpponentBound) return;
            int count = Mathf.Clamp(opponentCountSource(), 0, opponent.Length);
            if (count != opponentBoundCount)
            {
                LayoutOpponent(count);
                opponentBoundCount = count;
            }
            for (int i = 0; i < opponent.Length; i++)
            {
                var slot = opponent[i];
                if (!slot.card) continue;
                if (i >= count)
                {
                    if (slot.card.gameObject.activeSelf) slot.card.gameObject.SetActive(false);
                    continue;
                }
                // 每次刷新都把牌位对齐到目标槽位：动画被中断时牌可能停在牌堆/半路，仅靠 inactive→active 修正不够。
                if (slot.target) slot.card.motionRoot.anchoredPosition = slot.target.localPosition;
                ApplyOpponentFace(slot, opponentIsBackSource(i), i);
            }
        }

        void ApplyOpponentFace(CardSlot slot, bool isBack, int index = -1)
        {
            if (!slot.card.gameObject.activeSelf) slot.card.gameObject.SetActive(true);
            if (opponentCardValueSource != null && index >= 0)
                ApplyCardFaceValue(slot, opponentCardValueSource(index));
            slot.current = slot.artwork;
            if (isBack) { slot.card.ShowBack(); slot.front.SetActive(false); }
            else { slot.card.ShowFace(); slot.front.SetActive(true); }
        }

        bool TryDealOpponentCard(out OpponentCard card)
        {
            card = default;
            if (opponentDealHandler == null) return false;
            card = opponentDealHandler();
            return card.valid;
        }

        // 按相邻牌位的实际间距，计算牌组排布基准（中线取六个牌位的几何中心）。
        void MeasureRowLayout()
        {
            if (player == null || player.Length < 2 || !player[0].target || !player[player.Length - 1].target) return;
            cardStep = Mathf.Abs(player[1].target.anchoredPosition.x - player[0].target.anchoredPosition.x);
            if (cardStep < 1f) cardStep = 148f;
            rowCenterX = (player[0].target.anchoredPosition.x + player[player.Length - 1].target.anchoredPosition.x) * .5f;
            if (opponent != null && opponent.Length > 0 && opponent[0] != null && opponent[0].target)
            {
                float sumY = 0f; int validSlots = 0;
                foreach (var slot in opponent)
                {
                    if (slot == null || !slot.target) continue;
                    sumY += slot.homeAnchored.y;
                    validSlots++;
                }
                opponentRowY = validSlots > 0 ? sumY / validSlots : opponent[0].homeAnchored.y;
            }
        }

        // 把当前亮出的 count 张牌围绕中线对称排布，使牌组中心与桌面中心对齐。
        void LayoutHand(CardSlot[] slots, int count)
        {
            if (slots == null || cardStep < 1f || count < 1) return;
            float start = rowCenterX - (count - 1) * cardStep * .5f;
            for (int i = 0; i < slots.Length; i++)
            {
                var slot = slots[i];
                if (!slot.target) continue;
                if (i < count)
                {
                    slot.target.anchoredPosition = new Vector2(start + i * cardStep, slot.target.anchoredPosition.y);
                    if (slot.card && slot.card.gameObject.activeSelf)
                        slot.card.motionRoot.anchoredPosition = slot.target.localPosition;
                }
                else
                    slot.target.anchoredPosition = slot.homeAnchored;
            }
        }

        // 敌方牌从左往右排列，并围绕与玩家相同的中线(rowCenterX)居中，使牌组中心与玩家牌组一致。
        void LayoutOpponent(int count)
        {
            if (opponent == null || cardStep < 1f || count < 1) return;
            float start = rowCenterX - (count - 1) * cardStep * .5f;
            for (int i = 0; i < opponent.Length; i++)
            {
                var slot = opponent[i];
                if (!slot.target) continue;
                if (i < count)
                {
                    slot.target.anchoredPosition = new Vector2(start + i * cardStep, opponentRowY);
                    if (slot.card && slot.card.gameObject.activeSelf)
                        slot.card.motionRoot.anchoredPosition = slot.target.localPosition;
                }
                else
                    slot.target.anchoredPosition = slot.homeAnchored;
            }
        }

        void RestoreRow(CardSlot[] slots)
        {
            if (slots == null) return;
            foreach (var slot in slots)
                if (slot.target) slot.target.anchoredPosition = slot.homeAnchored;
        }

        void ResetDealQueue()
        {
            dealQueue.Clear();
            dealSequenceRunning = false;
        }

        void EnqueueDeal(Func<IEnumerator> routine)
        {
            dealQueue.Enqueue(routine);
            if (!dealSequenceRunning) StartCoroutine(DrainDealQueue());
        }

        // 外部流程发牌序号复位：续局时按当前真实手牌数起算，新局清台时为 0。
        void ResetExternalDealIndices()
        {
            externalPlayerDealIndex = playerCountSource != null
                ? Mathf.Clamp(playerCountSource(), 0, player.Length) : 0;
            externalOpponentDealIndex = OpponentBound
                ? Mathf.Clamp(opponentCountSource(), 0, opponent.Length) : 0;
        }

        IEnumerator DrainDealQueue()
        {
            dealSequenceRunning = true;
            while (dealQueue.Count > 0)
                yield return StartCoroutine(dealQueue.Dequeue()());
            dealSequenceRunning = false;
            // 外部真实流程：整批发牌动画播完后按真实手牌同步牌位（张数/正反面/可见性），
            // 与重启进入时的 RefreshPlayer/RefreshOpponent 一致，避免动画后桌面无牌。
            // 只在对应一侧的消息序号已追平真实手牌时同步，避免消息间隔大于动画时长时提前显示未发牌。
            if (externalDriver && !comparison && !settled)
            {
                if (playerCountSource == null || externalPlayerDealIndex >= playerCountSource()) RefreshPlayer();
                if (!OpponentBound || externalOpponentDealIndex >= opponentCountSource()) RefreshOpponent();
            }
        }

        public void SetPreview(bool showReference)
        {
            RestoreDraggedCard();
            ClearStatDeltas();
            StopAllCoroutines();
            ResetDealQueue();
            comparison = showReference;
            confirm.gameObject.SetActive(false);
            playerActive = true;
            ApplyResourcePalette();
            sideBlend = 1;
            dealing = confirmed = false;
            dealt = 0;
            npcPoints = 13; npcDealt = 0; playerStopped = false; settled = false; npcTurnRoutine = null;
            bool boundOpponent = !showReference && OpponentBound;
            // 参考样张保留 prefab 原始牌位；实战模式我方居中、敌方绑定真实手牌时由 RefreshOpponent 按 isBack 摆放。
            if (showReference)
            {
                foreach (var slot in player) RestoreSampleFace(slot);
                foreach (var slot in opponent) RestoreSampleFace(slot);
                RestoreRow(player); RestoreRow(opponent);
            }
            else { LayoutHand(player, 2); if (!boundOpponent) LayoutOpponent(2); }
            for (int index = 0; index < 6; index++)
            {
                var ownCard = player[index];
                // 实战与参考样张统一使用同一套牌面：liveArtwork 仅前 4 个牌位有绑定，
                // 与 artwork（其余牌位 / 敌方）混用会在桌面出现两种不同风格的牌。
                ResetSlot(ownCard, ownCard.artwork, true, showReference || index < 2);
                var opposingCard = opponent[index];
                if (boundOpponent) ResetSlot(opposingCard, opposingCard.artwork, false, false);
                else ResetSlot(opposingCard, opposingCard.artwork, showReference || index == 0, showReference || index < 2);
            }
            foreach (var draw in showcaseDraws) ResetSlot(draw, draw.artwork, true, false);
            if (boundOpponent)
            {
                if (externalDriver)
                {
                    // 外部真实流程：手牌已由 FightCardView/FightPokerMgr 发好，界面只按真实数据刷新（不改数据）。
                    opponentBoundCount = -1;
                    playerBoundCount = -1;
                    RefreshOpponent();
                    RefreshPlayer();
                }
                else
                {
                    if (opponentResetHandler != null) opponentResetHandler();
                    bool dealtOk = true;
                    for (int index = 0; index < 2; index++)
                    {
                        if (!TryDealOpponentCard(out _)) { dealtOk = false; break; }
                    }
                    if (dealtOk)
                    {
                        opponentBoundCount = -1;
                        RefreshOpponent();
                    }
                    else
                    {
                        // 数据层不可用（未初始化牌堆等）：退回内置演示牌面，避免敌方空白。
                        UnbindOpponent();
                        boundOpponent = false;
                        for (int index = 0; index < 2; index++)
                        {
                            var slot = opponent[index];
                            ResetSlot(slot, slot.artwork, index == 0, true);
                        }
                        LayoutOpponent(2);
                    }
                }
            }
            SetPoints(13, false);
            // 参考样张恢复 prefab 原始印记外观；实战模式按 ImprintDataMgr（FightCardView 注入）刷新玩家/敌人印记。
            if (showReference) RestoreImprintReference(); else RefreshImprints();
            ResetExternalDealIndices();
        }

        void ResetSlot(CardSlot slot,CardFace face,bool revealed,bool visible)
        {
            var rect = slot.card.motionRoot;
            rect.anchoredPosition = slot.target.localPosition;
            slot.target.localRotation = comparison ? slot.referenceRotation : Quaternion.identity;
            rect.localRotation = slot.target.localRotation;
            rect.localScale = slot.card.impactVisual.localScale = Vector3.one;
            slot.card.impactVisual.anchoredPosition = slot.visualOffset;
            if (slot.Face != face) slot.front.SetActive(false);
            slot.current = face;
            if (revealed) slot.card.ShowFace(); else slot.card.ShowBack();
            slot.halo.target.gameObject.SetActive(true);
            slot.card.gameObject.SetActive(visible);
            slot.front.SetActive(revealed);
            slot.halo.glow.enabled = false;
        }

        public void OnHit()
        {
            if (externalDriver)
            {
                // 外部流程：按钮只负责发起“要牌”请求（FightCardView.onDealPokerClick → FightFlowState.dealPoker）。
                if (!dealing) externalHitHandler?.Invoke();
                return;
            }
            if (settled || dealing || npcTurnRoutine != null || points > 21) return;
            if (!playerActive || dealt >= 2) return;
            if (points == 21 && !confirmed)
            {
                confirm.SetAsLastSibling();
                confirm.gameObject.SetActive(true);
                return;
            }
            dealing = true;
            // 发牌前按即将亮出的张数重新居中，动画落点(target.position)自然落到新牌位。
            if (!comparison) LayoutHand(player, 3 + dealt);
            CardSlot slot = comparison ? showcaseDraws[dealt] : player[2 + dealt];
            int slotIndex = comparison ? player.Length + dealt : 2 + dealt;
            int next = dealt == 0 ? 21 : 26;
            StartCoroutine(DealOne(slot,slotIndex,next));
        }

        public void ConfirmHit()
        {
            if (!confirm.gameObject.activeSelf) return;
            confirm.gameObject.SetActive(false);
            confirmed = true;
            OnHit();
            confirmed = false;
        }

        public void OnStop()
        {
            if (externalDriver)
            {
                // 外部流程：停牌 → FightCardView.onStopPokerClick → stopDealPoker → 敌方回合 → fightSettle。
                if (!dealing && !settled) externalStopHandler?.Invoke();
                return;
            }
            if (settled || dealing || npcTurnRoutine != null || points > 21) return;
            playerActive = !playerActive;
            ApplyResourcePalette();
            if (!comparison)
            {
                // 实战模式：玩家停牌(state=end)后轮到敌方（复刻 stopDealPoker → turnPlayer 的交替回合）。
                playerStopped = !playerActive;
                if (playerStopped) StartNpcTurn();
            }
        }

        IEnumerator DealOne(CardSlot slot, int slotIndex,int next)
        {
            yield return PlayCard(slot,slotIndex);
            dealt++;
            SetPoints(next, true);
            dealing = false;
            // 实战模式：玩家每要一张牌后轮到敌方行动（复刻 totalPokerPoint → turnPlayer → waitOperator）。
            if (!comparison) StartNpcTurn();
        }

        // ===== 敌方（NPC/庄家）逻辑：复刻 FightPokerMgr 的原有判定与行动 =====

        // 复刻 FightPokerMgr.isNpcStopPoker()：
        // 玩家爆牌(death) → 停；玩家已停牌(end) → 敌方点数大于玩家才停；否则敌方点数 >=17 就停。
        bool IsNpcStop()
        {
            if (points > 21) return true;
            int npcPoint = OpponentBound && opponentPointsSource != null ? opponentPointsSource() : npcPoints;
            if (playerStopped) return npcPoint > points;
            return npcPoint >= 17;
        }

        void StartNpcTurn()
        {
            if (comparison) return;
            if (npcTurnRoutine != null) StopCoroutine(npcTurnRoutine);
            npcTurnRoutine = StartCoroutine(NpcTurn());
        }

        IEnumerator NpcTurn()
        {
            // 敌方回合开始：行动方切到敌方（牌面/资源按 sideBlend 换色），按钮锁住，玩家能看出轮到敌方。
            playerActive = false;
            ApplyResourcePalette();
            hit.button.interactable = stop.button.interactable = false;
            int dealtAtStart = npcDealt;
            // 复刻 waitOperatorHandle：NPC 回合先等待片刻再 requestNpcOperator（沿用预设 npcThinkMs）。
            yield return new WaitForSecondsRealtime(Preset.deal.sequence.npcThinkMs * .001f);
            while (!IsNpcStop())
            {
                if (npcDealt >= opponent.Length - 2) break;
                int index = 2 + npcDealt;
                if (OpponentBound && TryDealOpponentCard(out var dealtCard))
                {
                    // 真实 IPoker 数据：先发到敌方手牌，再按该牌的 isBack() 决定正面/背面。
                    LayoutOpponent(3 + npcDealt);
                    opponentBoundCount = 3 + npcDealt;
                    yield return PlayOpponentCard(opponent[index], index, dealtCard.isBack);
                    npcDealt++;
                }
                else
                {
                    // 未绑定或数据层临时失败：退回内置演示牌，保证敌方回合一定有可见动作。
                    LayoutOpponent(3 + npcDealt);
                    yield return PlayNpcCard(opponent[index], index);
                    npcDealt++;
                    npcPoints += NpcCardValue;
                }
                yield return new WaitForSecondsRealtime(Preset.deal.sequence.dealGapMs * .001f);
            }
            // 敌方点数已达标、一张都没要（停牌）：再保持一小段敌方高亮，避免玩家感知不到敌方回合。
            if (npcDealt == dealtAtStart)
                yield return new WaitForSecondsRealtime(Preset.deal.sequence.npcThinkMs * .001f);
            // 复刻 FightPokerMgr.turnPlayer：玩家已停牌(end)或爆牌(death) → 无下一行动方 → fightSettle。
            // 结算才翻牌（FightCardView.gameSettleHandle → GAMESETTLE → FLIPPOKER）；
            // 玩家还能行动时回合还给玩家，敌方牌保持暗牌。
            if (playerStopped || points > 21)
            {
                yield return Settle();
            }
            else
            {
                playerActive = true;
                ApplyResourcePalette();
                hit.button.interactable = stop.button.interactable = points <= 21;
            }
            npcTurnRoutine = null;
        }

        // 结算（复刻 FightCardView.gameSettleHandle）：停用按钮 → 等 0.5s → 翻亮敌方牌 → 等 0.5s。
        IEnumerator Settle()
        {
            settled = true;
            hit.button.interactable = stop.button.interactable = false;
            yield return new WaitForSecondsRealtime(SettleDelay);
            // 绑定真实数据时：把敌方 IPoker 全部 setBack(false)，再按 isBack() 刷新牌面。
            if (OpponentBound && opponentFlipAllHandler != null)
            {
                opponentFlipAllHandler();
                RefreshOpponent();
            }
            else RevealOpponent();
            yield return new WaitForSecondsRealtime(SettleDelay);
        }

        // 按真实 IPoker.isBack() 播放敌方发牌：isBack 为 true 保持暗牌，否则落定后翻正。
        IEnumerator PlayOpponentCard(CardSlot slot, int slotIndex, bool isBack)
        {
            ApplyOpponentFace(slot, true, slotIndex);
            slot.halo.target.gameObject.SetActive(false);
            slot.card.motionRoot.localScale = Vector3.one;
            slot.card.impactVisual.localScale = Vector3.one;
            yield return dealer.Play(slot, slotIndex, false, !isBack);
            slot.card.motionRoot.localScale = Vector3.one;
            slot.card.impactVisual.localScale = Vector3.one;
            ApplyOpponentFace(slot, isBack, slotIndex);
            slot.halo.target.gameObject.SetActive(true);
        }

        // 敌方从上方牌堆发一张暗牌（playerSide=false；face=false 保持暗牌）。
        IEnumerator PlayNpcCard(CardSlot slot, int slotIndex)
        {
            slot.card.ShowBack();
            slot.front.SetActive(false);
            slot.halo.target.gameObject.SetActive(false);
            slot.card.gameObject.SetActive(true);
            yield return dealer.Play(slot, slotIndex, false, false);
            slot.card.motionRoot.localScale = Vector3.one;
            slot.card.impactVisual.localScale = Vector3.one;
            slot.halo.target.gameObject.SetActive(true);
        }

        void RevealOpponent()
        {
            for (int i = 0; i < opponent.Length; i++)
            {
                var slot = opponent[i];
                if (slot.card == null || !slot.card.gameObject.activeSelf) continue;
                slot.card.ShowFace();
                slot.front.SetActive(true);
            }
        }

        internal void PreviewDealSequence()
        {
            SetPreview(false);
            dealing = true;
            player[0].card.gameObject.SetActive(false);
            player[1].card.gameObject.SetActive(false);
            StartCoroutine(DealSample());
        }

        internal bool SampleCardVisible(int index) => player[index].card.gameObject.activeSelf;

        internal float ShowcaseDrawRotation(int index) => showcaseDraws[index].card.motionRoot.localEulerAngles.z;

        internal bool PreviewAnglesMatch()
        {
            return System.Array.TrueForAll(player, SlotAngleMatches) &&
                System.Array.TrueForAll(opponent, SlotAngleMatches) &&
                System.Array.TrueForAll(showcaseDraws, SlotAngleMatches);
        }

        bool SlotAngleMatches(CardSlot slot)
        {
            Quaternion expected = comparison ? slot.referenceRotation : Quaternion.identity;
            return Quaternion.Angle(slot.target.localRotation, expected) < .01f &&
                Quaternion.Angle(slot.card.motionRoot.localRotation, expected) < .01f;
        }

        IEnumerator DealSample()
        {
            yield return PlayCard(player[0],0);
            yield return new WaitForSecondsRealtime(Preset.deal.sequence.dealGapMs*.001f);
            yield return PlayCard(player[1],1);
            dealing = false;
        }

        IEnumerator PlayCard(CardSlot slot,int slotIndex)
        {
            if (playerCardValueSource != null) ApplyCardFaceValue(slot, playerCardValueSource(slotIndex));
            slot.card.ShowBack();
            slot.front.SetActive(false);
            slot.halo.target.gameObject.SetActive(false);
            slot.card.gameObject.SetActive(true);
            yield return dealer.Play(slot,slotIndex,true,true);
            slot.card.motionRoot.localScale = Vector3.one;
            slot.card.impactVisual.localScale = Vector3.one;
            slot.halo.target.gameObject.SetActive(true);
        }

        public void PreviewResources() => PreviewResourceMeters(true);

        internal void PreviewResourceMeters(bool showDeltas)
        {
            resourceFlip = !resourceFlip;
            WriteResource(0,resourceFlip?46:90,showDeltas);
            WriteResource(1,resourceFlip?37:0,showDeltas);
            WriteResource(2,resourceFlip?55:90,showDeltas);
            WriteResource(3,resourceFlip?26:0,showDeltas);
        }

        internal void PreviewResourceFractions(float life,float mana)
        {
            for (int index=0; index<resource.Length; ++index)
            {
                float fraction = index%2==0 ? life : mana;
                WriteResource(index,Mathf.RoundToInt(fraction*resource[index].maximum));
            }
        }

        public void PreviewCircle()
        {
            doodle.Play();
        }

        public bool ShowingConfirm => confirm.gameObject.activeSelf;
        public void PreviewPoint(int value) { if (!dealing) SetPoints(value,true); }

        void ApplyResourcePalette()
        {
            for (int index=0; index<resource.Length; ++index)
            {
                var stat = resource[index];
                stat.ink.SetInk((index<2)==playerActive ? stat.colorInk : stat.greyInk);
            }
        }

        void WriteResource(int index,int value,bool showDelta=false)
        {
            InkValue stat = resource[index];
            value = Mathf.Clamp(value,0,stat.maximum);
            int difference=value-Mathf.RoundToInt(stat.target*stat.maximum);
            stat.label.Set(value + "/" + stat.maximum);
            stat.target = value / (float)stat.maximum;
            stat.start = stat.ink.Fill;
            stat.age = 0;
            if (showDelta) ShowStatDelta(index<2,index%2==0?BattleStat.Health:BattleStat.Momentum,difference);
        }

        void SetPoints(int value,bool animate)
        {
            points = value;
            pointText.Set(value.ToString());
            pointText.Text.color = value > 21 ? Red : value == 21 ? Gold : Ink;
            if (value > 21) pointGlow.Show(22,BustGlow);
            else if (value == 21) pointGlow.Show(18,GoldGlow);
            else pointGlow.Hide();
            book.sprite = notebook[value==21?1:0];
            pointAge = animate ? 0 : Preset.point;
            goldAge = animate ? 0 : Preset.underline;
            goldLine.enabled = value == 21;
            // 外部流程由 TURNPLAYER 事件统一开关按钮（敌方回合/停牌结算都锁住），点数刷新不擅自恢复可点。
            if (!externalDriver) hit.button.interactable = stop.button.interactable = value <= 21;
        }

        internal bool PointFeedbackMatches(int value)
        {
            if (points!=value) return false;
            if (value>21) return pointText.Text.color==(Color)new Color32(201,0,3,255) && pointGlow.Matches(22,BustGlow);
            if (value==21) return pointText.Text.color==(Color)new Color32(255,191,67,255) && pointGlow.Matches(18,GoldGlow);
            return !pointGlow.IsVisible;
        }

        void Update()
        {
            if (Input.GetKeyDown(KeyCode.F2)) SetPreview(!comparison);
            if (Input.GetKeyDown(KeyCode.F3))
            {
                SuppressHoverForReview(!suppressHover);
                FreezeAmbient(suppressHover);
            }
            float dt = Time.unscaledDeltaTime;
            UpdateCardReturn(dt);
            UpdateStatDeltas(dt);
            AdvanceAmbient(dt);
            sideBlend = TableUI.Approach(sideBlend,playerActive?1:0,Preset.cardColor);
            UpdateStatIconColors();
            for (int index=0; index<6; ++index)
            {
                TintSlot(player[index],sideBlend);
                TintSlot(opponent[index],1-sideBlend);
            }
            foreach (var slot in showcaseDraws) TintSlot(slot, sideBlend);
            UpdateHalos();
            UpdateButton(hit);
            UpdateButton(stop);
            UpdatePoints(dt);
            foreach (var current in resource)
            {
                if (current.ink.Fill == current.target) continue;
                current.age += dt * 1000;
                current.ink.Fill = current.age >= Preset.resource ? current.target :
                    Mathf.Lerp(current.start,current.target,Mathf.SmoothStep(0,1,current.age/Preset.resource));
            }
        }

        void UpdatePoints(float dt)
        {
            if (pointAge < Preset.point)
            {
                pointAge += dt * 1000;
                float t = Mathf.Clamp01(pointAge/Preset.point);
                pointText.Root.localScale = pointRestScale * (1 + .08f * Mathf.Sin(t*Mathf.PI) * (1-t));
            }
            else if (pointText.Root.localScale != pointRestScale) pointText.Root.localScale = pointRestScale;
            if (!goldLine.enabled || goldAge > Preset.underline) return;
            goldAge += dt * 1000;
            goldMask.padding = new Vector4(0,0,goldMask.rectTransform.rect.width*(1-Mathf.Clamp01(goldAge/Preset.underline)),0);
        }

        void UpdateHalos()
        {
            Halo winner = null;
            if (!suppressHover && !draggedCard)
                foreach (var item in halos)
                    if (item.target.isActiveAndEnabled && item.target.Hover) { winner = item; break; }
            foreach (var item in halos)
            {
                if (item == winner)
                {
                    if (!item.glow.enabled) { item.glow.enabled = true; TableUI.SetAlpha(item.glow,0); }
                    TableUI.SetAlpha(item.glow,TableUI.Approach(item.glow.color.a,1,Preset.hover));
                }
                else if (item.glow.enabled) item.glow.enabled = false;
            }
        }

        void UpdateButton(ButtonSkin skin)
        {
            bool enabled = skin.button.interactable;
            bool down = enabled && skin.pointer.Down;
            skin.grey.enabled = !enabled || down;
            float target = !suppressHover && enabled && !down && (skin.pointer.Hover || skin.pointer.Selected) ? 1 : 0;
            float hoverAlpha = skin.grey.enabled ? 0 : TableUI.Approach(skin.hover.color.a,target,Preset.hover);
            skin.normal.enabled = !skin.grey.enabled && hoverAlpha < 1;
            skin.hover.enabled = hoverAlpha > 0;
            TableUI.SetAlpha(skin.hover,hoverAlpha);
            Color ink = skin.grey.enabled ? PressedInk : Color.Lerp(skin.normalInk,Color.white,hoverAlpha);
            if (skin.label.color != ink) skin.label.color = ink;
            float scale = Mathf.MoveTowards(skin.pressure,down ? .97f : 1f,
                Time.unscaledDeltaTime*30f / (down ? Preset.press : Preset.release));
            if (!Mathf.Approximately(skin.pressure,scale))
            {
                skin.pressure = scale;
                skin.visual.localScale = skin.restScale * scale;
            }
        }

        // ===== 外部驱动：由 FightCardView 真实对局流程（FightPokerMgr）驱动界面 =====

        /// <summary>绑定外部流程：要牌/停牌按钮转交 FightCardView（onDealPokerClick / onStopPokerClick）。</summary>
        public void BindExternalFlow(Action onHit, Action onStop)
        {
            externalDriver = onHit != null || onStop != null;
            externalHitHandler = onHit;
            externalStopHandler = onStop;
        }

        public void UnbindExternalFlow()
        {
            externalDriver = false;
            externalHitHandler = null;
            externalStopHandler = null;
        }

        /// <summary>绑定“详情”按钮点击回调（由 FightCardView 注入：弹出 PopView）。</summary>
        public void BindDetails(Action onClick)
        {
            detailsClickHandler = onClick;
        }

        /// <summary>绑定玩家真实手牌张数（FightDataMgr 的 player 牌列表），用于按真实张数刷新明牌。</summary>
        public void BindPlayer(Func<int> count)
        {
            playerCountSource = count;
            playerBoundCount = -1;
            if (!comparison) RefreshPlayer();
        }

        /// <summary>按真实玩家手牌刷新：第 i 张落在第 i 个牌位，玩家牌恒为正面；牌组居中。</summary>
        public void RefreshPlayer()
        {
            if (comparison || playerCountSource == null) return;
            int count = Mathf.Clamp(playerCountSource(), 0, player.Length);
            playerBoundCount = count;
            if (count > 0) LayoutHand(player, count);
            for (int i = 0; i < player.Length; i++)
            {
                var slot = player[i];
                if (!slot.card) continue;
                if (i >= count)
                {
                    if (slot.card.gameObject.activeSelf) slot.card.gameObject.SetActive(false);
                    continue;
                }
                slot.card.motionRoot.anchoredPosition = slot.target.localPosition;
                if (!slot.card.gameObject.activeSelf) slot.card.gameObject.SetActive(true);
                if (playerCardValueSource != null) ApplyCardFaceValue(slot, playerCardValueSource(i));
                // 保留 ResetSlot 给该牌位选好的牌面（liveArtwork / artwork），只负责翻到正面。
                if (slot.current == null) slot.current = slot.artwork;
                slot.card.ShowFace();
                slot.front.SetActive(true);
                slot.halo.target.gameObject.SetActive(true);
            }
        }

        /// <summary>重置到初始发牌状态：双方各亮出初始手牌。</summary>
        public void DriveReset()
        {
            // SetPreview(false) 已摆好初始手牌：玩家两张明牌、对方一明一暗，点数回到初始值。
            SetPreview(false);
            dealt = 0;
            playerActive = true;
        }

        /// <summary>外部流程复位：按真实手牌展示初始两张牌、显示真实点数、锁定按钮（等待 TURNPLAYER 解锁）。</summary>
        public void DriveReset(bool playerTurn, int playerPoints)
        {
            SetPreview(false);
            dealt = 0;
            playerActive = playerTurn;
            ApplyResourcePalette();
            RefreshPlayer();
            RefreshImprints();
            SetPoints(Mathf.Max(0, playerPoints), false);
            DriveSetButtons(false);
        }

        /// <summary>外部流程：切换行动方高亮（true=玩家，false=敌方）。</summary>
        public void DriveSetTurn(bool playerTurn)
        {
            playerActive = playerTurn;
            ApplyResourcePalette();
        }

        /// <summary>外部流程：统一点数刷新（与当前显示相同则不重复动画）。</summary>
        public void DriveSetPoints(int value)
        {
            if (points == value) return;
            SetPoints(value, true);
        }

        /// <summary>外部流程：统一开关要牌/停牌按钮。</summary>
        public void DriveSetButtons(bool able)
        {
            hit.button.interactable = stop.button.interactable = able;
        }

        /// <summary>外部流程：新一局清台（GAMECLEAR 后真实手牌已清空，界面隐藏全部牌、点数归零）。</summary>
        public void DriveRoundClear()
        {
            // 停掉上一局尚未播完的发牌动画，避免与新一局的发牌叠加造成乱发牌。
            StopAllCoroutines();
            ResetDealQueue();
            settled = dealing = confirmed = false;
            dealt = 0;
            playerStopped = false;
            npcDealt = 0;
            npcTurnRoutine = null;
            opponentBoundCount = -1;
            playerBoundCount = -1;
            playerActive = true;
            ResetExternalDealIndices();
            ApplyResourcePalette();
            DriveSetButtons(false);
            RefreshOpponent();
            RefreshPlayer();
            RefreshImprints();
            SetPoints(0, false);
        }

        /// <summary>外部流程：进入结算（锁按钮，之后由 FightCardView.gameSettleHandle 翻牌并提示）。</summary>
        public void DriveMarkSettled()
        {
            settled = true;
            dealing = false;
            DriveSetButtons(false);
        }

        /// <summary>外部流程：玩家真实发牌（DEALPOKER）。按消息序号落到对应牌位并更新点数。</summary>
        public void DrivePlayerCard(int point)
        {
            if (comparison || playerCountSource == null) return;
            int count = Mathf.Clamp(playerCountSource(), 1, player.Length);
            int index = Mathf.Min(externalPlayerDealIndex, count - 1);
            externalPlayerDealIndex = index + 1;
            LayoutHand(player, count);
            EnqueueDeal(() => DealExternalPlayerCard(player[index], index, point));
        }

        IEnumerator DealExternalPlayerCard(CardSlot slot, int slotIndex, int point)
        {
            dealing = true;
            yield return PlayCard(slot, slotIndex);
            dealt++;
            if (points != point) SetPoints(point, true);
            dealing = false;
            // 等流程的 TURNPLAYER 事件决定按钮开关；发牌期间保持锁定。
            DriveSetButtons(false);
        }

        /// <summary>外部流程：敌方真实发牌（DEALPOKER）。按消息序号落到对应牌位，按该牌 isBack() 播放发牌动画。</summary>
        public void DriveOpponentDeal()
        {
            if (comparison || !OpponentBound) return;
            int count = Mathf.Clamp(opponentCountSource(), 1, opponent.Length);
            int index = Mathf.Min(externalOpponentDealIndex, count - 1);
            externalOpponentDealIndex = index + 1;
            bool isBack = opponentIsBackSource(index);
            LayoutOpponent(count);
            opponentBoundCount = count;
            EnqueueDeal(() => PlayOpponentCard(opponent[index], index, isBack));
        }

        // ==== 双方四属性展示（攻击 / 防御 / 血量 / 魔法值）====
        // BattleTable 只提供 UI 元素与写入入口；真实数值由 FightCardView 从 IUser 读取并格式化后传入，
        // 避免让纯展示层依赖 PlayerAsset / IUser（不同程序集）。
        public enum BattleAttribute { Attack, Defense, Health, Magic }

        public struct BattleAttributeTexts
        {
            public TextMeshProUGUI attack;
            public TextMeshProUGUI defense;
            public TextMeshProUGUI health;
            public TextMeshProUGUI magic;
        }

        static readonly string[] StatParentNames = {
            "lower_attack", "lower_ward", "lower_hp", "lower_mp",
            "upper_attack", "upper_ward", "upper_hp", "upper_mp"
        };
        readonly HudLabel[] statLabels = new HudLabel[8];

        // 按节点名定位 placedLabels 中的四个属性文本，顺序变动时也不会错位；
        // 找不到时回退到 prefab 原有顺序 8..15。
        void BindStatLabels()
        {
            for (int i = 0; i < StatParentNames.Length; i++)
            {
                HudLabel found = null;
                if (placedLabels != null)
                {
                    for (int j = 0; j < placedLabels.Length; j++)
                    {
                        var candidate = placedLabels[j];
                        if (candidate?.Text == null || candidate.Text.transform.parent == null) continue;
                        if (candidate.Text.transform.parent.name == StatParentNames[i])
                        {
                            found = candidate;
                            break;
                        }
                    }
                }
                if (found == null && placedLabels != null && 8 + i < placedLabels.Length)
                    found = placedLabels[8 + i];
                statLabels[i] = found;
            }
        }

        static int StatIndex(bool playerSide, BattleAttribute attribute)
            => (playerSide ? 0 : 4) + (int)attribute;

        /// <summary>获取指定一侧四属性的 TMP 文本元素（playerSide=true 玩家，false 敌方）。</summary>
        public BattleAttributeTexts GetAttributeTexts(bool playerSide)
        {
            int offset = playerSide ? 0 : 4;
            return new BattleAttributeTexts {
                attack = statLabels[offset + 0]?.Text,
                defense = statLabels[offset + 1]?.Text,
                health = statLabels[offset + 2]?.Text,
                magic = statLabels[offset + 3]?.Text
            };
        }

        /// <summary>写入属性文本（通过 HudLabel.Set 保持墨迹居中锚点与统一字号）。</summary>
        public void SetAttributeText(bool playerSide, BattleAttribute attribute, string value)
        {
            int index = StatIndex(playerSide, attribute);
            HudLabel label = index >= 0 && index < statLabels.Length ? statLabels[index] : null;
            if (label != null) label.Set(value ?? string.Empty);
        }

        /// <summary>同步血量 / 魔法值的墨条填充比例（0..1）；攻击 / 防御没有墨条，忽略。</summary>
        public void SetAttributeFill(bool playerSide, BattleAttribute attribute, float fraction, bool animate = true)
        {
            if (attribute != BattleAttribute.Health && attribute != BattleAttribute.Magic) return;
            int index = (playerSide ? 0 : 2) + (attribute == BattleAttribute.Magic ? 1 : 0);
            if (index < 0 || index >= resource.Length) return;
            InkValue entry = resource[index];
            float target = Mathf.Clamp01(fraction);
            if (animate)
            {
                entry.start = entry.ink.Fill;
                entry.target = target;
                entry.age = 0f;
            }
            else
            {
                entry.ink.Fill = target;
                entry.start = entry.target = target;
                entry.age = Preset != null ? Preset.resource : 0f;
            }
        }

        // ==== 金币 / 钻石展示 ====
        // 与四属性相同：BattleTable 只提供 UI 元素与写入入口；真实数值由 FightCardView 从 PlayerDataMgr 读取。
        public struct CurrencyTexts
        {
            public TextMeshProUGUI money;
            public TextMeshProUGUI diamond;
        }

        static readonly string[] CurrencyParentNames = { "coin_value", "item_value" };
        readonly HudLabel[] currencyLabels = new HudLabel[2];

        void BindCurrencyLabels()
        {
            for (int i = 0; i < CurrencyParentNames.Length; i++)
            {
                HudLabel found = null;
                if (placedLabels != null)
                {
                    for (int j = 0; j < placedLabels.Length; j++)
                    {
                        var candidate = placedLabels[j];
                        if (candidate?.Text == null || candidate.Text.transform.parent == null) continue;
                        if (candidate.Text.transform.parent.name == CurrencyParentNames[i])
                        {
                            found = candidate;
                            break;
                        }
                    }
                }
                if (found == null && placedLabels != null && 16 + i < placedLabels.Length)
                    found = placedLabels[16 + i];
                currencyLabels[i] = found;
            }
        }

        /// <summary>暴露金币 / 钻石 TMP 文本元素（coin_value/Text、item_value/Text）。</summary>
        public CurrencyTexts GetCurrencyTexts()
        {
            return new CurrencyTexts {
                money = currencyLabels[0]?.Text,
                diamond = currencyLabels[1]?.Text
            };
        }

        /// <summary>写入金币 / 钻石文本（通过 HudLabel.Set 保持墨迹居中锚点与统一字号）。</summary>
        public void SetCurrencyTexts(int money, int diamond)
        {
            if (currencyLabels[0] != null) currencyLabels[0].Set(money.ToString());
            if (currencyLabels[1] != null) currencyLabels[1].Set(diamond.ToString());
        }

        sealed class CardMotionSequenceAdapter
        {
            public readonly CardMotionPlayer Player;
            readonly CardMotionStage lower, upper;

            public CardMotionSequenceAdapter(CardMotionPlayer player,RectTransform root,RectTransform lowerDeck,
                RectTransform upperDeck, CardSlot[] lowerSlots, CardSlot[] upperSlots, CardSlot[] showcaseSlots, CardMotionProfile profile)
            {
                Player = player;
                Player.Profile = profile;
                var targets = new RectTransform[lowerSlots.Length + showcaseSlots.Length];
                for (int index = 0; index < lowerSlots.Length; index++) targets[index] = lowerSlots[index].target;
                for (int index = 0; index < showcaseSlots.Length; index++) targets[lowerSlots.Length + index] = showcaseSlots[index].target;
                lower = new CardMotionStage {coordinateRoot=root,sourceAnchor=lowerDeck,targetSlots=targets};
                upper = new CardMotionStage {coordinateRoot=root,sourceAnchor=upperDeck,targetSlots=System.Array.ConvertAll(upperSlots,slot=>slot.target)};
            }

            public IEnumerator Play(CardSlot slot,int index,bool playerSide,bool face)
            {
                if (!(playerSide?lower:upper).TryResolve(index,out var start,out var target)) yield break;
                yield return Player.PlayDealRoutine(slot.card.motionRoot,start,target,playerSide,face,
                    () => { slot.card.ShowFace(); slot.front.SetActive(true); },
                    slot.target.localEulerAngles.z,"battle-ui:slot:"+index,null,slot.card.impactVisual);
            }
        }
    }
}
