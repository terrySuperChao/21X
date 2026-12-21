using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using Miscalculation.Motion.Card;
using Unity.Profiling;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace Miscalculation.BattleUI.Validation
{
    public sealed class BattleProbe : MonoBehaviour
    {
        [Serializable]
        sealed class Result
        {
            public string branchBaseline = "d02a6cd", version = BattlePreset.Version;
            public int width, height, passed, failed, frames, errors;
            public double meanMs, p95Ms, p99Ms, maxMs, fps;
            public double pointGlowUpdateMs;
            public float showcaseDealRotationTravelDeg;
            public float naturalWarmAlphaSpan, warmHorizontalTravelPx, warmVerticalTravelPx;
            public long maxGcBytes, maxDraws, maxBatches, maxSetPass;
            public int maxHighlight = 1, maxFireSprites = 1, maxWarmLightSprites = 1, maxAmbientSpritesAdded = 1, maxSparkFragments = LighterSparks.MaxFragments;
            public int glassSprites;
            public Vector2 iceInitial;
            public Vector2[] iceStopPositions = new Vector2[BattleTable.IceStopCount];
            public float iceProofTravel, iceSlideSeconds, iceBrakingSeconds;
            public float iceFloatSeconds, iceFirstLift, iceSecondLift;
            public int iceInPlaceEvents, iceSlideOnlyEvents, iceSlideThenFloatEvents;
            public int maxShadowVertices = TableEdgeShadow.MaxVertices;
            public int maxDraggedCardVisuals = 1;
            public int maxStatDeltaLabels = 8;
            public string[] checks;
        }
        readonly Result report = new Result();
        readonly List<string> checks = new List<string>();
        readonly List<RaycastResult> hits = new List<RaycastResult>(16);
        BattleTable table;
        string output;

        IEnumerator Start()
        {
            if (!Environment.CommandLine.Contains("-battleProbe")) yield break;
            table = GetComponent<BattleTable>();
            output = Path.GetFullPath(Path.Combine(Application.dataPath,"../../Validation"));
            Directory.CreateDirectory(output);
            Application.logMessageReceived += OnLog;
            // The probe dispatches its own pointer events. The physical cursor must not win hover at the same time.
            var physicalInput=EventSystem.current.GetComponent<StandaloneInputModule>();
            if (physicalInput) physicalInput.enabled=false;
            table.SuppressHoverForReview(true);
            table.FreezeAmbient(true);
            Screen.SetResolution(1920,1080,FullScreenMode.Windowed);
            for (int index=0;index<90;++index) yield return null;
            report.width=Screen.width;
            report.height=Screen.height;
            Check("1920x1080",report.width==1920 && report.height==1080);
            string factoryStartup = table.Preset.Write();
            Check("启动预设、场景出厂资产和代码出厂参数逐项相同",
                factoryStartup==table.Factory().Write() && factoryStartup==BattlePreset.CreateFactory().Write());
            File.WriteAllText(Path.Combine(output,"v150-factory-startup.json"),factoryStartup);

            var factoryPanel = GetComponent<BattlePanel>();
            var changed = table.Factory();
            changed.damageTextScale = 6;
            changed.deal.flight.durationMs = 500;
            table.UsePreset(changed);
            factoryPanel.SetVisible(true);
            yield return null;
            bool resetHit = Click(1500,1026);
            string reset = table.Preset.Write();
            Check("控制台恢复默认按钮重置顶层和发牌子预设",resetHit && reset==factoryStartup && table.CircleParametersApplied);
            File.WriteAllText(Path.Combine(output,"v150-factory-reset.json"),reset);
            factoryPanel.SetVisible(false);
            yield return null;
            var audio = table.GetComponent<AudioSource>();
            var clips = Resources.LoadAll<AudioClip>("Battle");
            Check("仅打入三段火机音效", clips.Length==3 &&
                Array.Exists(clips, clip=>clip.name=="sfx_open" && clip.length>0) &&
                Array.Exists(clips, clip=>clip.name=="sfx_close" && clip.length>0) &&
                Array.Exists(clips, clip=>clip.name=="sfx_strike_real" && clip.length>0));
            Check("重发红圈默认七项参数已经绑定",table.CircleParametersApplied);
            Check("属性主数值统一 30 号及等比缩放，其他文字保持参考锚点",table.HudAnchorsMatch());
            Check("开场主属性按行动方配色，双方增减益保持红绿",table.StatIconColorsFollowTurn());
            Check("开场血量与气势进度取对应原切图并位于图标和数字下方",
                table.ResourcePresentationMatches(.9f,0f));
            Check("点数标题下方显示独立划线切图",table.NotebookDividerVisible());
            Check("三个印记零件按切图原比例，未进阶合拢且进度点居中",table.ImprintGeometryMatchesState());
            Check("未进阶印记整枚以50%不透明度显示",table.ImprintRestingOpacityMatches());
            Check("常态要牌与停牌文字使用效果图颜色",
                table.ButtonPresentationMatches(true,new Color32(83,181,195,255),false) &&
                table.ButtonPresentationMatches(false,new Color32(208,207,207,255),false));
            var glass=table.Glass;
            report.glassSprites=glass.childCount;
            Check("四张酒杯切图按 PS 层级拼接，沿用原场景位置",
                glass.anchoredPosition==new Vector2(210,-275) && glass.sizeDelta==new Vector2(262,298) &&
                glass.childCount==4 && glass.GetChild(0).name=="bg_glass03" &&
                glass.GetChild(1).name=="bg_glass02" && glass.GetChild(2).name=="bg_glass_ice01" &&
                glass.GetChild(3).name=="bg_glass01");
            var iceTransform=(RectTransform)glass.GetChild(2);
            var iceCanvas=iceTransform.GetComponent<Canvas>();
            var iceImage=iceTransform.GetComponent<Image>();
            Check("冰块子画布使用亚像素移动，主画布保持像素对齐",
                iceCanvas.overridePixelPerfect && !iceCanvas.pixelPerfect &&
                iceCanvas.rootCanvas.pixelPerfect && !iceCanvas.overrideSorting &&
                iceImage.GetPixelAdjustedRect()==iceTransform.rect && !iceImage.raycastTarget);
            Check("冰块初始对齐效果图的位置",
                iceTransform.anchoredPosition==new Vector2(262*180f/260,-298*101f/300) &&
                table.IceStop==-1 && table.IceAngle==0);
            report.iceInitial=table.IceCenterOnTable;
            Capture("table-cutout-review");
            yield return new WaitForEndOfFrame();
            yield return null;
            Capture("table-comparison");
            yield return new WaitForEndOfFrame();
            yield return null;
            Check("首屏牌位及内容均为统一牌尺寸",table.AllVisibleCardsCanonical());
            Check("牌面点数花色有间隔，图案居中，人头牌使用对应花色底",table.ShowcaseCardFaceGeometry());
            Check("双方 K 帽沿和 A 瞳孔在彩色与黑白切图间同位置同比例",table.SpecialCardArtworkAligned());
            Check("常态点数不显示外发光",table.PointFeedbackMatches(13));
            table.PreviewHealthDamage();
            StatDeltaGraphic defaultDamage = Array.Find(GetComponentsInChildren<StatDeltaGraphic>(true),label=>label.enabled);
            Check("新版出厂预设实际播放三倍扣血爆点",defaultDamage && defaultDamage.rectTransform.localScale.x==3f &&
                table.Preset.statTextHold==300 && table.Preset.damageTextHold==300);
            table.SetPreview(true);
            // The historical phase-by-phase regression uses its original test preset.
            var legacyStats = table.Factory();
            var legacyDefaults = new BattlePreset();
            legacyStats.statTextDuration = legacyDefaults.statTextDuration;
            legacyStats.statTextHold = legacyDefaults.statTextHold;
            legacyStats.damageTextDuration = legacyDefaults.damageTextDuration;
            legacyStats.damageTextHold = legacyDefaults.damageTextHold;
            legacyStats.damageTextScale = legacyDefaults.damageTextScale;
            factoryPanel.ImportText(legacyStats.Write(),false);
            yield return ValidateStatDeltas();
            factoryPanel.ImportText(table.Factory().Write(),false);
            yield return ValidateCardDrag();
            table.SuppressHoverForReview(false);
            var cardEvent = PointerAt(1176,659);
            EventSystem.current.RaycastAll(cardEvent,hits);
            var heartHit = hits.Count>0 ? hits[0].gameObject : null;
            if (heartHit) ExecuteEvents.Execute(heartHit,cardEvent,ExecuteEvents.pointerEnterHandler);
            yield return new WaitForSecondsRealtime(.21f);
            Check("真实命中红桃牌后发光层位于角标下，牌尺寸固定",table.HeartCardHoverClearsCorner());
            yield return CaptureAndWait("heart-card-hover");
            if (heartHit) ExecuteEvents.Execute(heartHit,cardEvent,ExecuteEvents.pointerExitHandler);
            var beforeHitHover=table.ButtonSnapshot(true);
            var beforeStopHover=table.ButtonSnapshot(false);
            table.SuppressHoverForReview(false);
            Hover(table.HitButton,true);
            Hover(table.StopButton,true);
            yield return new WaitForSecondsRealtime(.25f);
            var afterHitHover=table.ButtonSnapshot(true);
            var afterStopHover=table.ButtonSnapshot(false);
            Check("两个按钮悬停显示完整原切图，文字位置和按钮命中框稳定",
                beforeHitHover.SameLayout(afterHitHover) && beforeStopHover.SameLayout(afterStopHover) &&
                afterHitHover.hoverArt.name == "BTN__Hit__hover_" && afterStopHover.hoverArt.name == "BTN_stop__hover_" &&
                !afterHitHover.normalVisible && !afterStopHover.normalVisible &&
                afterHitHover.hoverAlpha == 1 && afterStopHover.hoverAlpha == 1 &&
                table.ButtonPresentationMatches(true,Color.white,false) &&
                table.ButtonPresentationMatches(false,Color.white,false));
            yield return CaptureAndWait("button-hover");
            var hitPress = PointerAt(1565,980);
            var stopPress = PointerAt(1575,880);
            var greyInk = new Color32(173,173,173,255);
            ExecuteEvents.Execute(table.HitButton.gameObject,hitPress,ExecuteEvents.pointerDownHandler);
            yield return new WaitForSecondsRealtime(.15f);
            bool hitPressed = table.ButtonPresentationMatches(true,greyInk,true);
            yield return CaptureAndWait("button-pressed-hit");
            ExecuteEvents.Execute(table.HitButton.gameObject,hitPress,ExecuteEvents.pointerUpHandler);
            ExecuteEvents.Execute(table.StopButton.gameObject,stopPress,ExecuteEvents.pointerDownHandler);
            yield return new WaitForSecondsRealtime(.15f);
            Check("要牌和停牌按下两种原切图完整切换并使用灰色文字",
                hitPressed && table.ButtonPresentationMatches(false,greyInk,true));
            yield return CaptureAndWait("button-pressed-stop");
            ExecuteEvents.Execute(table.StopButton.gameObject,stopPress,ExecuteEvents.pointerUpHandler);
            Hover(table.HitButton,false);
            Hover(table.StopButton,false);
            table.SuppressHoverForReview(true);
            yield return new WaitForSecondsRealtime(.16f);
            Check("移开按钮恢复正常原切图",table.ButtonSnapshot(true).normalVisible && table.ButtonSnapshot(false).normalVisible);
            Check("停牌命中", Click(1575,880));
            yield return null;
            Check("停牌不播放音效", !audio.isPlaying);
            yield return new WaitForSecondsRealtime(.28f);
            Check("停牌只换行动方，仍是开场构图", table.IsComparison && !table.IsPlayerActive && table.Points==13);
            Check("敌方行动后主属性换色，双方增减益保持红绿",table.StatIconColorsFollowTurn());
            Check("停牌只换手绘进度切图，血量与气势比例不变",table.ResourcePresentationMatches(.9f,0f));
            Check("鼠标点击不残留键盘焦点高亮", !table.StopButton.GetComponent<TablePointer>().Selected);
            yield return CaptureAndWait("stability-stop");
            Click(1575,880);
            yield return new WaitForSecondsRealtime(.28f);
            Check("再切回行动方，不重置布局", table.IsComparison && table.IsPlayerActive && table.Points==13);
            Check("切回玩家后双方图标恢复对应彩色与灰色",table.StatIconColorsFollowTurn());
            yield return CaptureAndWait("stability-stop-return");

            float settle = table.Preset.resource*.001f+.1f;
            table.PreviewResourceFractions(0f,0f);
            yield return new WaitForSecondsRealtime(settle);
            Check("双方资源归零时笔迹填充为零",table.ResourcePresentationMatches(0f,0f));
            yield return CaptureAndWait("resource-zero");
            table.PreviewResourceFractions(.5f,.5f);
            yield return new WaitForSecondsRealtime(settle);
            Check("双方血量与气势恰好填充一半",table.ResourcePresentationMatches(.5f,.5f));
            yield return CaptureAndWait("resource-half-player");
            Click(1575,880);
            yield return new WaitForSecondsRealtime(.28f);
            Check("半量时切换行动方，两种进度切图互换且比例保持一半",
                !table.IsPlayerActive && table.ResourcePresentationMatches(.5f,.5f) && table.StatIconColorsFollowTurn());
            yield return CaptureAndWait("resource-half-opponent");
            table.PreviewResourceFractions(1f,1f);
            yield return new WaitForSecondsRealtime(settle);
            Check("双方满量时手绘进度完整显示",table.ResourcePresentationMatches(1f,1f));
            yield return CaptureAndWait("resource-full");
            table.SetPreview(true);
            table.PreviewResourceFractions(.9f,0f);
            yield return new WaitForSecondsRealtime(settle);

            var panel=GetComponent<BattlePanel>();
            panel.SetVisible(true);
            yield return null;
            Check("调参面板已移除点火预览按钮",!Array.Exists(GetComponentsInChildren<Button>(true), button=>button.gameObject.name=="点火预览"));
            Check("调参面板发牌标签命中", Click(1544,204));
            yield return null;
            var drive=panel.GetComponentInChildren<ScrollRect>(true);
            if (!drive)
                drive=GetComponentInChildren<ScrollRect>(true);
            Check("发牌页有完整可滚动的 20 项",drive && drive.content.childCount==80 &&
                drive.content.rect.height>drive.viewport.rect.height);
            Check("飞行翻牌开关可从面板设置",Click(1530,357) && table.Preset.deal.flip.mode=="duringFlight");
            Check("飞行翻牌开关可还原",Click(1530,357) && table.Preset.deal.flip.mode=="afterLand");
            yield return CaptureAndWait("deal-parameters");
            drive.verticalNormalizedPosition=0;
            yield return CaptureAndWait("deal-parameters-end");
            panel.SetVisible(false);
            yield return null;
            yield return CaptureAndWait("stability-panel");
            panel.SetVisible(true);
            yield return null;
            Check("从面板切换双牌样例", Click(1656,147));
            panel.SetVisible(false);
            yield return null;
            Check("双牌界面牌尺寸一致", !table.IsComparison && table.AllVisibleCardsCanonical());
            Check("双牌样例双方全部牌位及其开场牌都用 0° 基础角度",table.PreviewAnglesMatch());
            yield return CaptureAndWait("stability-two-card");
            float originalGap=table.Preset.deal.sequence.dealGapMs;
            table.Preset.deal.sequence.dealGapMs=600;
            table.PreviewDealSequence();
            yield return new WaitForSecondsRealtime(1.15f);
            Check("双牌连发应用间隔，第二张仍在等待",table.Busy && table.SampleCardVisible(0) && !table.SampleCardVisible(1));
            yield return new WaitForSecondsRealtime(1.55f);
            Check("双牌连发结束，两张牌保持原尺寸",!table.Busy && table.SampleCardVisible(1) && table.AllVisibleCardsCanonical());
            table.Preset.deal.sequence.dealGapMs=originalGap;
            table.SetPreview(true);
            yield return null;
            Check("切回构图样张时恢复原牌位倾角",table.IsComparison && table.PreviewAnglesMatch());
            Check("构图内要牌命中", Click(1565,980));
            float muteDeadline=Time.realtimeSinceStartup+1.6f;
            bool silentDeal=true;
            while (Time.realtimeSinceStartup < muteDeadline)
            {
                yield return null;
                silentDeal &= !audio.isPlaying;
            }
            Check("要牌、发牌、落桌及点数更新均无音效", silentDeal);
            Check("构图内要牌后仍是同一桌，仅新增一张和更新点数",
                table.IsComparison && table.ShowcaseDrawCount==1 && table.Points==21 && !table.Busy && table.HitButton.interactable);
            Check("首张补牌尺寸与牌列一致", table.AllVisibleCardsCanonical());
            var drawCardPointer=PointerAt(1470,650);
            var drawCardInput=CardDragTarget(drawCardPointer);
            Check("构图样张中已落位的补牌也能拖动",drawCardInput &&
                ExecuteEvents.Execute(drawCardInput,drawCardPointer,ExecuteEvents.beginDragHandler));
            if (drawCardInput)
                ExecuteEvents.Execute(drawCardInput,drawCardPointer,ExecuteEvents.endDragHandler);
            yield return new WaitForSecondsRealtime(BattleTable.CardReturnSeconds+.04f);
            Check("21 点墨迹和金色划线之间有可见间距",table.Point21UnderlineClear());
            Check("21 点字色与 18 px、60% 橙色外发光符合标注",table.PointFeedbackMatches(21));
            yield return CaptureAndWait("stability-hit");
            Click(1565,980);
            Check("构图内21点继续要牌进入确认",table.ShowingConfirm && table.IsComparison);
            yield return null;
            Click(1090,559);
            float previousDealRotation=table.ShowcaseDrawRotation(1);
            float dealDeadline=Time.realtimeSinceStartup+1.6f;
            int dealSamples=0;
            while (Time.realtimeSinceStartup<dealDeadline)
            {
                yield return null;
                float rotation=table.ShowcaseDrawRotation(1);
                report.showcaseDealRotationTravelDeg+=Mathf.Abs(Mathf.DeltaAngle(previousDealRotation,rotation));
                previousDealRotation=rotation;
                if (table.Busy) dealSamples++;
            }
            Check("负倾角牌位的实机补牌保留小幅旋转，无整圈绕转",
                dealSamples>=12 && report.showcaseDealRotationTravelDeg>1 && report.showcaseDealRotationTravelDeg<90);
            Check("跨 0 度的 1024 组等价角度使用同一飞行和落地计划",WrappedDealAnglesMatch());
            Check("构图内爆牌也不切场景",table.Points==26 && table.IsComparison && table.ShowcaseDrawCount==2 && !table.HitButton.interactable);
            Check("爆牌后抬头分隔线仍显示",table.NotebookDividerVisible());
            Check("第二张补牌未缩小",table.AllVisibleCardsCanonical());
            Check("爆牌红字与 22 px、70% 白色外发光符合标注",table.PointFeedbackMatches(26));
            yield return CaptureAndWait("stability-bust");
            table.PreviewResourceMeters(false);
            yield return new WaitForSecondsRealtime(.4f);
            yield return CaptureAndWait("stability-stats");
            Check("数值变化后印记外观仍固定",table.ImprintGeometryMatchesState() && table.ImprintRestingOpacityMatches());
            panel.SetVisible(true);
            yield return null;
            Check("顶部重发画圈直接播放并保留面板",Click(1780,148) && panel.Visible && table.CircleIsPlaying);
            Check("画圈标签可从面板打开",Click(1784,205));
            yield return null;
            Check("画圈页播放后面板仍可调参",Click(1500,850) && panel.Visible && table.CircleIsPlaying);
            panel.SetVisible(false);
            table.PreviewCircle();
            yield return new WaitForSecondsRealtime(.25f);
            yield return CaptureAndWait("stability-circle");
            yield return new WaitForSecondsRealtime(.6f);
            yield return CaptureAndWait("stability-circle-settled");
            Check("1024 个种子的掠影路径均在两条箭头之间，覆盖长短端附近",ShadowSamplesStayBetweenArrows());
            float shadowSeconds=table.Preset.shadowDuration*.001f;
            table.PreviewTableShadow();
            int firstShadow=table.ShadowVariant;
            Vector2 firstRoute=table.ShadowEntry;
            yield return new WaitForSecondsRealtime(shadowSeconds*.27f);
            Vector2 entry=table.ShadowPosition;
            yield return CaptureAndWait("ambient-shadow-entry");
            yield return new WaitForSecondsRealtime(shadowSeconds*.20f);
            Check("掠影采用预设深度且不超过约25%投影不透明度，冰块仍独立静止",
                table.ShadowVisible && Mathf.Abs(table.ShadowOpacity-table.Preset.shadowStrength*.27f)<.01f &&
                table.ShadowOpacity<.25f && !table.IceMoving);
            yield return CaptureAndWait("ambient-shadow");
            yield return new WaitForSecondsRealtime(shadowSeconds*.32f);
            Vector2 exit=table.ShadowPosition;
            Vector2 travel=exit-entry;
            float slope=(187-firstRoute.x)/(firstRoute.y-69);
            Check("掠影保持同一条路线向右上移动",travel.x>0 && travel.y>150 &&
                table.ShadowEntry==firstRoute && Mathf.Abs(travel.x/travel.y-slope)<.001f);
            yield return CaptureAndWait("ambient-shadow-exit");
            yield return CaptureAndWait("ambient-shadow-variant-"+firstShadow);
            Check("同一次经过保持轮廓稳定",table.ShadowVariant==firstShadow);
            yield return new WaitForSecondsRealtime(shadowSeconds*.27f);
            Check("掠影经过后恢复桌面",!table.ShadowVisible);
            int seenShadows=1<<firstShadow;
            for (int pass=1; pass<TableEdgeShadow.ShapeCount; ++pass)
            {
                table.FreezeAmbient(true);
                table.PreviewTableShadow();
                table.AdvanceAmbient(shadowSeconds*.80f);
                int variant=table.ShadowVariant;
                seenShadows|=1<<variant;
                yield return CaptureAndWait("ambient-shadow-variant-"+variant);
            }
            Check("连续三次预览覆盖三种局部轮廓",seenShadows==(1<<TableEdgeShadow.ShapeCount)-1);
            int previousShape=table.ShadowVariant;
            Vector2 previousRoute=table.ShadowEntry;
            table.FreezeAmbient(true);
            table.FreezeAmbient(false);
            table.AdvanceAmbient(5.02f);
            Check("自动经过会更换轮廓，跨轮相邻两次不重复",
                table.ShadowVisible && table.ShadowVariant!=previousShape);
            Check("自动经过也会重新抽取路线",table.ShadowEntry!=previousRoute);
            bool sawLong=false, sawShort=false;
            for (int pass=0;pass<64 && !(sawLong && sawShort);++pass)
            {
                table.PreviewTableShadow();
                if (!sawLong && table.ShadowEntry.x>151.5f)
                {
                    table.AdvanceAmbient(shadowSeconds*.38f);
                    yield return CaptureAndWait("ambient-shadow-route-long");
                    sawLong=true;
                }
                if (!sawShort && table.ShadowEntry.x<27.5f)
                {
                    table.AdvanceAmbient(shadowSeconds*.38f);
                    yield return CaptureAndWait("ambient-shadow-route-short");
                    sawShort=true;
                }
            }
            Check("实机连续预览可触发接近两条边界的路线",sawLong && sawShort);
            table.FreezeAmbient(true);
            float shadowDefault=table.Preset.shadowStrength;
            table.Preset.shadowStrength=BattlePreset.MaxShadowStrength;
            table.PreviewTableShadow();
            table.AdvanceAmbient(shadowSeconds*.50f);
            Check("掠影深度拉满仍保持柔和，投影不超过25%不透明度",
                table.ShadowOpacity>.22f && table.ShadowOpacity<.25f);
            yield return CaptureAndWait("ambient-shadow-max");
            table.Preset.shadowStrength=shadowDefault;
            table.FreezeAmbient(true);
            bool validStops=true;
            int stopMask=0;
            for (int seed=0;seed<1024;++seed)
            {
                var random=new System.Random(seed);
                int stop=-1;
                for (int move=0;move<8;++move)
                {
                    int chosen=BattleTable.PickIceStop(random,stop);
                    validStops &= chosen!=stop && chosen>=0 && chosen<BattleTable.IceStopCount;
                    stopMask |= 1<<chosen;
                    stop=chosen;
                }
            }
            Check("随机停点覆盖五处且连续触发不重复",validStops && stopMask==(1<<BattleTable.IceStopCount)-1);
            bool firstSlide=PreviewNextIceSlide();
            float iceDuration=table.Preset.iceDuration*.001f;
            float iceTripEnd=iceDuration+BattleTable.IceFloatSeconds+.01f;
            report.iceSlideSeconds=iceDuration;
            report.iceBrakingSeconds=iceDuration*(1-BattleTable.IcePeakSpeedFraction);
            report.iceFloatSeconds=BattleTable.IceFloatSeconds;
            table.AdvanceAmbient(iceDuration*.45f);
            Check("酒杯内冰块滑向抽到的停点",firstSlide && table.IceSliding && table.IceOffset.magnitude>.5f);
            yield return CaptureAndWait("ambient-ice");
            // Sample explicit phases in one frame, independently of the capture latency.
            table.FreezeAmbient(true);
            bool sampledSlide=PreviewNextIceSlide();
            int firstStop=table.IceStop;
            table.AdvanceAmbient(iceDuration*.08f);
            Vector2 startup=table.IceOffset;
            table.AdvanceAmbient(iceDuration*.08f);
            float accelerationStep=(table.IceOffset-startup).magnitude;
            table.AdvanceAmbient(iceDuration*.16f);
            Vector2 middle=table.IceOffset;
            table.AdvanceAmbient(iceDuration*.08f);
            float middleStep=(table.IceOffset-middle).magnitude;
            table.AdvanceAmbient(iceDuration*.10f);
            Vector2 braking=table.IceOffset;
            table.AdvanceAmbient(iceDuration*.08f);
            float brakingStep=(table.IceOffset-braking).magnitude;
            Check("滑行步长从小到大，接近停点时逐渐缩短",
                sampledSlide && startup.magnitude>0 && startup.magnitude<accelerationStep &&
                accelerationStep<middleStep && brakingStep<middleStep);
            table.PreviewGlassIce();
            Check("滑行途中重复预览不会打断当前一程",table.IceStop==firstStop);
            Vector2 previous=table.IceOffset;
            float previousStep=brakingStep;
            bool continuouslySlowing=true;
            for (int sample=0;sample<5;++sample)
            {
                table.AdvanceAmbient(iceDuration*.08f);
                Vector2 next=table.IceOffset;
                float step=(next-previous).magnitude;
                continuouslySlowing &= table.IceMoving && step>0 && step<previousStep &&
                    next.sqrMagnitude>previous.sqrMagnitude;
                previous=next;
                previousStep=step;
            }
            Check("减速阶段超过两秒，至末段仍在连续靠近停点",
                report.iceBrakingSeconds>2 && continuouslySlowing);
            table.AdvanceAmbient(iceDuration*.02f);
            Vector2 arrived=table.IceOffset;
            float arrivedAngle=table.IceAngle;
            Check("到达停点时只完成余下的微小滑行",
                arrived.sqrMagnitude>previous.sqrMagnitude && (arrived-previous).magnitude<previousStep);
            table.AdvanceAmbient(BattleTable.IceFloatSeconds+.01f);
            Vector2 firstPosition=table.IceOffset;
            float firstAngle=table.IceAngle;
            Check("冰块停在新位置，同一组四层始终有效",
                !table.IceMoving && firstPosition==arrived && firstAngle==arrivedAngle && firstPosition.magnitude>1 &&
                glass.childCount==4 && glass.GetChild(2).gameObject.activeInHierarchy);
            yield return CaptureAndWait("ambient-ice-settled");
            table.AdvanceAmbient(.47f);
            Check("等待下一程时冰块保持当前位置与角度",
                !table.IceMoving && table.IceOffset==firstPosition && table.IceAngle==firstAngle);
            yield return CaptureAndWait("ambient-ice-hold");
            bool nextSlide=PreviewNextIceSlide();
            Check("下一程从停点起步并换一个目标",
                nextSlide && table.IceStop!=firstStop && table.IceOffset==firstPosition && table.IceAngle==firstAngle);
            table.AdvanceAmbient(iceTripEnd);
            Check("第二程停在另一处杯内位置",
                !table.IceMoving && (table.IceOffset-firstPosition).magnitude>1);
            // Let the independent tabletop shadow finish before comparing ice-only pixels.
            if (table.ShadowVisible) table.AdvanceAmbient(shadowSeconds+.01f);
            yield return CaptureAndWait("ambient-ice-second");
            table.FreezeAmbient(true);
            yield return CaptureAndWait("ambient-settled");
            float previousTravel=table.Preset.iceTravel;
            table.Preset.iceTravel=report.iceProofTravel=9;
            int seenStops=0, allStops=(1<<BattleTable.IceStopCount)-1;
            for (int attempt=0;attempt<32 && seenStops!=allStops;++attempt)
            {
                table.FreezeAmbient(true);
                table.PreviewGlassIce();
                if (!table.IceSliding) continue;
                int stop=table.IceStop;
                if ((seenStops&(1<<stop))!=0) continue;
                table.AdvanceAmbient(iceTripEnd);
                if (table.IceMoving) continue;
                report.iceStopPositions[stop]=table.IceCenterOnTable;
                seenStops|=1<<stop;
                yield return CaptureAndWait("ice-stop-"+(stop+1));
            }
            Check("最大活动范围下的五个停点均已停稳并截图",seenStops==allStops);
            table.Preset.iceTravel=previousTravel;
            ValidateIceEvents(iceDuration);
            table.FreezeAmbient(true);
            table.SetPreview(true);
            table.SuppressHoverForReview(false);
            yield return CaptureAndWait("lighter-closed");
            Check("机身命中", Click(1811,1018));
            bool sawAllHingeFrames = true;
            var hingeFrames = table.Lighter.hingeFrames;
            float hingeStep = table.Preset.open*.001f/(hingeFrames.Length-1);
            for (int frame=1; frame<hingeFrames.Length-1; ++frame)
            {
                table.Lighter.Advance(hingeStep);
                sawAllHingeFrames &= table.Lighter.shell.sprite==hingeFrames[frame];
            }
            table.Lighter.Advance(hingeStep*1.1f);
            yield return null;
            Check("开盖播放音效", audio.isPlaying);
            Check("火机开盖按序显示七张铰链中间帧",sawAllHingeFrames);
            Check("开盖不点火", table.Lighter.State==LighterState.Open && !table.Lighter.glow.enabled);
            // Hold each imported sprite for a capture after verifying the time-based animation.
            for (int frame=1; frame<hingeFrames.Length-1; ++frame)
            {
                table.Lighter.shell.sprite = hingeFrames[frame];
                yield return CaptureAndWait("lighter-hinge-" + frame);
            }
            table.Lighter.shell.sprite = table.Lighter.open;
            yield return CaptureAndWait("lighter-open");
            yield return new WaitForSecondsRealtime(.25f);
            Click(1811,1018);
            bool heardClose=false;
            float closeDeadline=Time.realtimeSinceStartup+.32f;
            while (Time.realtimeSinceStartup < closeDeadline)
            {
                yield return null;
                heardClose |= audio.isPlaying;
            }
            Check("合盖播放音效", heardClose);
            Check("开盖后点机身直接合盖",table.Lighter.State==LighterState.Closed);
            Click(1811,1018);
            yield return new WaitForSecondsRealtime(.30f);
            Check("齿轮使用独立热区", Click(1768,961));
            yield return new WaitForEndOfFrame();
            Check("打火播放音效", audio.isPlaying);
            Check("擦火时有有界的原画飞散碎片",table.Lighter.sparkBurst.VisibleFragments==LighterSparks.MaxFragments);
            yield return CaptureAndWait("lighter-strike");
            yield return new WaitForSecondsRealtime(.085f);
            Check("火苗升起时剩余火星仍在衰减",table.Lighter.State==LighterState.Burning && table.Lighter.sparkBurst.enabled);
            Check("火星亮着飞离点火口",table.Lighter.sparkBurst.FurthestFragment>table.Preset.sparkSpread*.38f);
            yield return CaptureAndWait("lighter-spark-tail");
            yield return new WaitForSecondsRealtime(.35f);
            Check("点齿轮按流程点燃",table.Lighter.State==LighterState.Burning && table.Lighter.glow.enabled);
            Check("飞散火星消失，火焰继续燃烧",!table.Lighter.sparkBurst.enabled && table.Lighter.sparkBurst.VisibleFragments==0);
            Click(1811,1018);
            yield return new WaitForSecondsRealtime(.38f);
            Click(1811,1018);
            yield return new WaitForSecondsRealtime(.30f);
            float sparkDuration=table.Preset.sparkFlight, sparkSpread=table.Preset.sparkSpread, sparkStrength=table.Preset.sparkStrength;
            table.Preset.sparkFlight=BattlePreset.MaxSparkTimeMs;
            table.Preset.sparkSpread=BattlePreset.MaxSparkSpreadPx;
            table.Preset.sparkStrength=BattlePreset.MaxSparkStrength;
            Click(1801,909);
            yield return new WaitForSecondsRealtime(.25f);
            Check("点火口点燃",table.Lighter.State==LighterState.Burning && table.Lighter.glow.enabled);
            Check("拉满时长和幅度，亮火星在 250 ms 时飞出超过 110 px",table.Lighter.sparkBurst.FurthestFragment>110);
            yield return CaptureAndWait("lighter-sparks-max");
            table.Preset.sparkFlight=sparkDuration;
            table.Preset.sparkSpread=sparkSpread;
            table.Preset.sparkStrength=sparkStrength;
            var lighter=table.Lighter;
            var natural=lighter.naturalFlame;
            var glow=lighter.glow;
            Check("点燃后直接播放 64 帧火焰，只显示一层火苗",
                lighter.naturalEmission.enabled && !lighter.emission.enabled && !lighter.naturalEmission.raycastTarget &&
                natural!=null && natural.Length==64 && Array.TrueForAll(natural,sprite=>sprite && sprite.texture==natural[0].texture) &&
                lighter.naturalFlameLightPose.Length==64);
            panel.SetVisible(true);
            yield return null;
            bool fireTabHit=Click(1658,205);
            yield return null;
            var firePage=Array.Find(panel.GetComponentsInChildren<RectTransform>(),rect=>rect.name=="火机" && rect.Find("火机参数列表"));
            Check("火机页只展示实际生效的参数，已移除方案切换",
                fireTabHit && firePage && firePage.GetComponentsInChildren<UnityEngine.UI.Button>().Length==0 &&
                Array.Exists(firePage.GetComponentsInChildren<TMPro.TMP_InputField>(),input=>input.name=="循环速度 input"));
            yield return CaptureAndWait("flame-choice-panel");
            panel.SetVisible(false);
            yield return null;

            float rate=table.Preset.flameFps;
            table.Preset.flameFps=0;
            lighter.Advance(.1f);
            Vector2 firstWarm=glow.rectTransform.anchoredPosition;
            Vector2 warmSize=glow.rectTransform.rect.size;
            Vector2 wick=lighter.naturalEmission.rectTransform.anchoredPosition;
            float firstAlpha=glow.color.a;
            lighter.Advance(.2f);
            Check("静态档固定火焰与暖光",lighter.naturalEmission.sprite==natural[0] &&
                firstWarm==glow.rectTransform.anchoredPosition && firstAlpha==glow.color.a);
            yield return CaptureAndWait("table-burning");
            table.Preset.flameFps=rate;
            float frameTime=1/(rate*2);
            lighter.Advance(frameTime*.25f);
            bool allFrames=true, fixedShape=true, synchronized=true;
            Vector2 minWarm=firstWarm,maxWarm=firstWarm;
            float naturalMin=firstAlpha,naturalMax=firstAlpha;
            var poses=lighter.naturalFlameLightPose;
            for (int index=1;index<=natural.Length;++index)
            {
                lighter.Advance(frameTime);
                int frame=index%natural.Length;
                Vector2 position=glow.rectTransform.anchoredPosition;
                Vector2 pose=Vector2.Lerp(poses[frame],poses[(frame+1)%natural.Length],.25f)-poses[0];
                allFrames&=lighter.naturalEmission.sprite==natural[frame];
                synchronized&=(position-firstWarm-new Vector2(pose.x,pose.y*12)).sqrMagnitude<.001f;
                fixedShape&=glow.rectTransform.rect.size==warmSize && glow.rectTransform.localScale==Vector3.one &&
                    lighter.naturalEmission.rectTransform.anchoredPosition==wick;
                minWarm=Vector2.Min(minWarm,position);
                maxWarm=Vector2.Max(maxWarm,position);
                naturalMin=Mathf.Min(naturalMin,glow.color.a);
                naturalMax=Mathf.Max(naturalMax,glow.color.a);
            }
            Check("64 张稳燃帧顺播并从末帧循环回首帧",allFrames);
            Check("暖光按同一帧相位轻移，暖光尺寸及火根保持固定",synchronized && fixedShape);
            report.warmHorizontalTravelPx=maxWarm.x-minWarm.x;
            report.warmVerticalTravelPx=maxWarm.y-minWarm.y;
            Check("暖光只在原照亮区域附近小幅移动",report.warmHorizontalTravelPx>5 &&
                report.warmHorizontalTravelPx<=12.01f && report.warmVerticalTravelPx<3f);
            report.naturalWarmAlphaSpan=naturalMax-naturalMin;
            Check("暖光随火势轻微明暗，稳燃波动小于 3%",report.naturalWarmAlphaSpan>.001f &&
                report.naturalWarmAlphaSpan<.03f);
            lighter.Advance(frameTime*8);
            yield return CaptureAndWait("table-burning-natural");
            lighter.Advance(frameTime*18);
            yield return CaptureAndWait("table-burning-natural-later");

            table.PreviewResourceMeters(false);
            table.PreviewPoint(26);

            var sampledDrag=PointerAt(600,670);
            var sampledDragTarget=CardDragTarget(sampledDrag);
            if (sampledDragTarget)
                ExecuteEvents.Execute(sampledDragTarget,sampledDrag,ExecuteEvents.beginDragHandler);
            Check("性能采样覆盖实际拖牌",
                sampledDragTarget && sampledDragTarget.transform.parent.Find("Card visual")==null);
            var times=new float[480];
            using (var gc=ProfilerRecorder.StartNew(ProfilerCategory.Memory,"GC Allocated In Frame"))
            using (var draws=ProfilerRecorder.StartNew(ProfilerCategory.Render,"Draw Calls Count"))
            using (var batches=ProfilerRecorder.StartNew(ProfilerCategory.Render,"Batches Count"))
            using (var setPass=ProfilerRecorder.StartNew(ProfilerCategory.Render,"SetPass Calls Count"))
            {
                for(int index=0;index<60;++index) yield return null;
                table.Preset.shadowStrength=BattlePreset.MaxShadowStrength;
                table.PreviewTableShadow();
                PreviewNextIceSlide();
                table.Lighter.sparkBurst.Play(BattlePreset.MaxSparkTimeMs*.001f,
                    BattlePreset.MaxSparkSpreadPx,BattlePreset.MaxSparkStrength);
                for(int index=0;index<times.Length;++index)
                {
                    if (index%38==0)
                    {
                        table.PreviewStatDeltas();
                        for (int stat=0;stat<4;++stat)
                            table.ShowStatDelta(false,(BattleStat)stat,-10-stat);
                    }
                    if (sampledDragTarget)
                    {
                        sampledDrag.position=new Vector2(850+140*Mathf.Sin(index*.026f),530);
                        ExecuteEvents.Execute(sampledDragTarget,sampledDrag,ExecuteEvents.dragHandler);
                    }
                    yield return null;
                    times[index]=Time.unscaledDeltaTime*1000;
                    report.maxGcBytes=Math.Max(report.maxGcBytes,gc.LastValue);
                    report.maxDraws=Math.Max(report.maxDraws,draws.LastValue);
                    report.maxBatches=Math.Max(report.maxBatches,batches.LastValue);
                    report.maxSetPass=Math.Max(report.maxSetPass,setPass.LastValue);
                }
            }
            if (sampledDragTarget)
                ExecuteEvents.Execute(sampledDragTarget,sampledDrag,ExecuteEvents.endDragHandler);
            Array.Sort(times);
            double total=0;
            foreach(float duration in times) total+=duration;
            report.frames=times.Length;
            report.meanMs=total/times.Length;
            report.fps=1000/report.meanMs;
            report.p95Ms=times[(int)(times.Length*.95)-1];
            report.p99Ms=times[(int)(times.Length*.99)-1];
            report.maxMs=times[times.Length-1];
            Check("目标帧率附近且没有持续帧时抖动",report.fps>=58 && report.p99Ms<=22);
            table.Preset.shadowStrength=shadowDefault;
            table.FreezeAmbient(true);
            Click(1897,840);
            yield return new WaitForSecondsRealtime(.38f);
            Check("方案2燃烧中点盖子熄火，火焰和余光消失",lighter.State==LighterState.Closed &&
                !lighter.glow.enabled && !lighter.naturalEmission.enabled && !lighter.emission.enabled);
            var ignition=lighter.naturalIgnition;
            Check("方案2的 8 张起苗帧与稳燃共享一张图集",ignition!=null && ignition.Length==8 &&
                Array.TrueForAll(ignition,sprite=>sprite && sprite.texture==natural[0].texture));
            lighter.ClickBody();
            lighter.Advance((table.Preset.open+10)*.001f);
            lighter.ClickBurner();
            lighter.Advance((table.Preset.spark+10)*.001f);
            Check("点燃后由独立起苗的第一帧开始",lighter.State==LighterState.Burning &&
                lighter.naturalEmission.sprite==ignition[0] &&
                lighter.naturalEmission.rectTransform.localScale==Vector3.one);
            lighter.Advance(table.Preset.flameRise*.00055f);
            Check("起苗途中逐帧长高且显示比例固定",lighter.naturalEmission.sprite==ignition[4] &&
                lighter.naturalEmission.rectTransform.localScale==Vector3.one);
            lighter.Advance(table.Preset.flameRise*.00046f);
            Check("起苗只播一次并衔接稳燃首帧",lighter.naturalEmission.sprite==natural[0]);
            lighter.ClickBody();
            lighter.Advance((Mathf.Max(table.Preset.close,table.Preset.warmFall)+50)*.001f);
            table.SetPreview(false);

            var deal = table.Preset.deal;
            float savedStart = deal.flight.startRotationDeg;
            float savedSpin = deal.flight.spinDeg;
            float savedJitter = deal.land.rotationJitterDeg;
            deal.flight.startRotationDeg = deal.flight.spinDeg = deal.land.rotationJitterDeg = 0f;
            Click(1565,980);
            yield return new WaitForSecondsRealtime(1.6f);
            // 实战模式玩家要牌后轮到敌方（FightPokerMgr 回合制）：等敌方回合结束再断言牌面落定。
            float npcTurnGuard = 0f;
            while (table.NpcTurnPending && npcTurnGuard < 4f) { npcTurnGuard += Time.unscaledDeltaTime; yield return null; }
            yield return null;
            Check("三项角度清零时黑桃 8 落稳为 0°",table.Points==21 && table.PreviewAnglesMatch());
            Check("通用要牌完成后点数为21",table.Points==21 && !table.Busy && table.HitButton.interactable && table.StopButton.interactable);
            yield return new WaitForSecondsRealtime(table.Preset.underline*.001f+.10f);
            yield return CaptureAndWait("point-21");
            Click(1565,980);
            Check("21点击要牌仍进确认",table.ShowingConfirm);
            yield return null;
            Check("确认按钮命中",Click(1090,559));
            yield return new WaitForSecondsRealtime(1.6f);
            Check("爆牌禁用要牌和停牌",table.Points==26 && !table.HitButton.interactable && !table.StopButton.interactable);
            Check("三项角度清零时梅花 5 落稳为 0°",table.Points==26 && table.PreviewAnglesMatch());
            deal.flight.startRotationDeg = savedStart;
            deal.flight.spinDeg = savedSpin;
            deal.land.rotationJitterDeg = savedJitter;
            Check("爆牌禁用态与按下态使用同一切图及文字灰色",
                table.ButtonPresentationMatches(true,greyInk,true) &&
                table.ButtonPresentationMatches(false,greyInk,true));
            table.PreviewResourceMeters(false);
            yield return new WaitForSecondsRealtime(.4f);
            yield return CaptureAndWait("point-bust");
            table.SuppressHoverForReview(true);
            long glowStart = System.Diagnostics.Stopwatch.GetTimestamp();
            table.PreviewPoint(50);
            report.pointGlowUpdateMs = (System.Diagnostics.Stopwatch.GetTimestamp()-glowStart)*1000.0/
                System.Diagnostics.Stopwatch.Frequency;
            yield return new WaitForSecondsRealtime(.28f);
            yield return CaptureAndWait("point-bust-reference-value");

            panel.SetVisible(true);
            string json=table.Preset.Write();
            string legacyJson=new BattlePreset().Write();
            string oldVolume=json.Replace(BattlePreset.Version,"1.0.46").Insert(1,"\n  \"volume\": 0,");
            Check("旧 JSON 可导入，其音量不再写出",BattlePreset.TryRead(oldVolume,out var oldVolumePreset,out _) &&
                oldVolumePreset.Write()==json && !json.Contains("\"volume\""));
            Check("v1.0.45 的已保存参数保留旧数值",BattlePreset.TryRead(
                legacyJson.Replace(BattlePreset.Version,"1.0.45"),out var savedPreset,out _) &&
                savedPreset.Write()==legacyJson);
            var previousFactory = table.Factory();
            previousFactory.deal.flight.durationMs = 360;
            string previousFactoryJson = previousFactory.Write();
            Check("1.0.47 中已保存的 360 ms 飞行时长仍可导入",BattlePreset.TryRead(
                previousFactoryJson.Replace(BattlePreset.Version,"1.0.47"),out var savedFlightPreset,out _) &&
                savedFlightPreset.Write()==previousFactoryJson);
            Check("v1.0.48 出厂预设可无损导入",BattlePreset.TryRead(
                json.Replace(BattlePreset.Version,"1.0.48"),out var v148Preset,out _) && v148Preset.Write()==json);
            Check("v1.0.49 预设可无损导入",BattlePreset.TryRead(
                json.Replace(BattlePreset.Version,"1.0.49"),out var v149Preset,out _) && v149Preset.Write()==json);
            Check("JSON 往返一致",BattlePreset.TryRead(json,out var parsed,out _) && parsed.Write()==json);
            Check("1.0.44 预设可无损导入",BattlePreset.TryRead(
                json.Replace(BattlePreset.Version,"1.0.44"),out var oldPreviewPreset,out _) &&
                oldPreviewPreset.Write()==json);
            Check("1.0.43 预设保留发牌与翻面设置",BattlePreset.TryRead(
                json.Replace(BattlePreset.Version,"1.0.43"),out var oldDealPreset,out _) &&
                oldDealPreset.Write()==json);
            Check("1.0.31 预设仍可导入且冰块参数一致",BattlePreset.TryRead(
                json.Replace(BattlePreset.Version,"1.0.31"),out var lastPreset,out _) &&
                lastPreset.iceDuration==table.Preset.iceDuration && lastPreset.iceTravel==table.Preset.iceTravel);
            Check("1.0.32 已保存的 2400 ms 时长可以原值导入",BattlePreset.TryRead(
                json.Replace(BattlePreset.Version,"1.0.32").Replace("\"iceDuration\": 3200","\"iceDuration\": 2400"),
                out var previousIcePreset,out _) && previousIcePreset.iceDuration==2400);
            Check("1.0.33 的滑行时长可直接沿用",BattlePreset.TryRead(
                json.Replace(BattlePreset.Version,"1.0.33"),out var brakingPreset,out _) &&
                brakingPreset.iceDuration==table.Preset.iceDuration);
            Check("1.0.34 的冰块参数可以原值导入",BattlePreset.TryRead(
                json.Replace(BattlePreset.Version,"1.0.34"),out var floatPreset,out _) &&
                floatPreset.iceDuration==table.Preset.iceDuration && floatPreset.iceTravel==table.Preset.iceTravel);
            Check("1.0.35 战斗预设兼容",BattlePreset.TryRead(
                json.Replace(BattlePreset.Version,"1.0.35"),out var lastBattlePreset,out _) &&
                lastBattlePreset.iceDuration==table.Preset.iceDuration && lastBattlePreset.iceTravel==table.Preset.iceTravel);
            string beforeStatPresets=System.Text.RegularExpressions.Regex.Replace(
                json.Replace(BattlePreset.Version,"1.0.36"),@"(?m)^\s*""(?:statText|damageText)[^""]+""[^\r\n]*,\r?\n","");
            Check("旧预设补齐飘字时长、距离和扣血倍率",
                BattlePreset.TryRead(beforeStatPresets,out var oldStatPreset,out _) &&
                oldStatPreset.statTextDuration==297 && oldStatPreset.statTextHold==133 && oldStatPreset.statTextRise==30 &&
                oldStatPreset.damageTextDuration==336 && oldStatPreset.damageTextHold==84 && oldStatPreset.damageTextScale==2f);
            string previousTimings=System.Text.RegularExpressions.Regex.Replace(
                legacyJson.Replace(BattlePreset.Version,"1.0.38").Replace("\"statTextDuration\": 297","\"statTextDuration\": 500")
                    .Replace("\"damageTextDuration\": 336","\"damageTextDuration\": 520"),
                @"(?m)^\s*""(?:statTextHold|damageTextHold)""[^\r\n]*,\r?\n","");
            Check("1.0.38 的总时长拆开后保留原始节奏",BattlePreset.TryRead(previousTimings,out var lastStatPreset,out _) &&
                lastStatPreset.statTextDuration==345 && lastStatPreset.statTextHold==155 &&
                lastStatPreset.damageTextDuration==416 && lastStatPreset.damageTextHold==104);
            Check("1.0.39 可保留已有的停留与字号设定",BattlePreset.TryRead(
                legacyJson.Replace(BattlePreset.Version,"1.0.39").Replace("\"damageTextScale\": 2","\"damageTextScale\": 1.35"),
                out var previousHoldPreset,out _) && previousHoldPreset.statTextHold==133 &&
                previousHoldPreset.damageTextHold==84 && previousHoldPreset.damageTextScale==1.35f);
            string previousFlame=json.Replace(BattlePreset.Version,"1.0.42")
                .Replace("\"flameFps\": 12,", "\"flameFps\": 9,\n    \"flameStyle\": 1,");
            Check("旧预设保留播放速度，方案1的旧字段自动忽略",
                BattlePreset.TryRead(previousFlame,out var originalFlame,out _) &&
                originalFlame.flameFps==9 && !originalFlame.Write().Contains("flameStyle"));
            Check("新预设支持 6 倍，超出上限的导入会限制到 6 倍",
                BattlePreset.TryRead(json.Replace("\"damageTextScale\": 3","\"damageTextScale\": 12"),
                    out var maxScale,out _) && maxScale.damageTextScale==6 &&
                maxScale.Write().Contains("\"damageTextScale\": 6"));
            string legacy=legacyJson.Replace(BattlePreset.Version,"1.0.11");
            Check("保留旧发牌精确值并读入上一版调参",BattlePreset.TryRead(legacy,out var legacyPreset,out _) &&
                legacyPreset.deal.draw.anticipationMs==72 && legacyPreset.deal.sequence.dealGapMs==112);
            string beforeAmbient=System.Text.RegularExpressions.Regex.Replace(json.Replace(BattlePreset.Version,"1.0.12"),
                "(?m)^\\s*\"(?:shadow|ice|sparkFlight|sparkSpread|sparkStrength|circle)[^\"]*\"[^\\r\\n]*,\\r?\\n","");
            Check("旧版预设导入自动补上环境、外飞火星与画圈默认值",
                BattlePreset.TryRead(beforeAmbient,out var beforeAmbientPreset,out _) && beforeAmbientPreset.iceTravel==7 &&
                beforeAmbientPreset.sparkStrength==1.25f && beforeAmbientPreset.circleWidth==2.5f);
            parsed.warm=.457f;
            parsed.circleColor="#7A0B12";
            parsed.circleDuration=930;
            parsed.circleWidth=3.6f;
            parsed.circleFeather=1.4f;
            parsed.circleTaper=25;
            parsed.circlePadX=0;
            parsed.circlePadY=0;
            Check("导入按字段精度取值",panel.ImportText(parsed.Write()) && Mathf.Approximately(table.Preset.warm,.46f));
            Check("重发画圈颜色及笔触导入即生效",table.CircleParametersApplied && table.Preset.circleColor=="#7A0B12");
            Check("横向和纵向留白可导入、应用并导出零",table.Preset.circlePadX==0 && table.Preset.circlePadY==0 &&
                BattlePreset.TryRead(table.Preset.Write(),out var zeroPadding,out _) && zeroPadding.circlePadX==0 && zeroPadding.circlePadY==0);
            Check("坏版本与无效 JSON 不覆盖参数",!panel.ImportText(json.Replace(BattlePreset.Algorithm,"unknown")) &&
                !panel.ImportText("{}") && Mathf.Approximately(table.Preset.warm,.46f));
            panel.UndoImport();
            Check("撤销导入恢复整个预设和画圈外观",table.Preset.Write()==json && table.CircleParametersApplied);
            Capture("parameter-panel");
            yield return new WaitForSecondsRealtime(.35f);
            if (Environment.CommandLine.Contains("-battleIceReview"))
            {
                panel.SetVisible(false);
                yield return CaptureIceReview();
            }
            report.checks=checks.ToArray();
            File.WriteAllText(Path.Combine(output,"player-report.json"),JsonUtility.ToJson(report,true));
            Application.logMessageReceived-=OnLog;
            Application.Quit(report.failed+report.errors>0?1:0);
        }

        static bool WrappedDealAnglesMatch()
        {
            for (int index=0; index<1024; index++)
            {
                float takeoff = -37.2f + 74.4f * (index % 32) / 31;
                float target = -12f + 24f * (index / 32) / 31;
                float spin = (index & 1) == 0 ? -90f : 90f;
                var signed = CardMotionPlayer.ComputeImpactRotation(takeoff,target,2.8f,spin,1,.8f,365,220);
                var wrapped = CardMotionPlayer.ComputeImpactRotation(takeoff,Mathf.Repeat(target,360),2.8f,spin,1,.8f,365,220);
                if (Mathf.Abs(wrapped.impactRotation - signed.impactRotation) > .001f ||
                    Mathf.Abs(wrapped.terminalAngularDelta - signed.terminalAngularDelta) > .001f ||
                    Mathf.Abs(wrapped.angularLandingSlope - signed.angularLandingSlope) > .001f ||
                    Mathf.Abs(wrapped.impactRotation - takeoff) > 60f)
                    return false;
            }
            return true;
        }

        void OnLog(string message,string stack,LogType type)
        {
            if (type==LogType.Error || type==LogType.Exception || type==LogType.Assert) report.errors++;
        }

        void Check(string name,bool ok)
        {
            checks.Add((ok?"PASS ":"FAIL ")+name);
            if (ok) report.passed++; else report.failed++;
        }

        void Capture(string name) => ScreenCapture.CaptureScreenshot(Path.Combine(output,name+".png"));

        static void Hover(Button button,bool entering)
        {
            var eventData=new PointerEventData(EventSystem.current);
            if (entering) ExecuteEvents.Execute(button.gameObject,eventData,ExecuteEvents.pointerEnterHandler);
            else ExecuteEvents.Execute(button.gameObject,eventData,ExecuteEvents.pointerExitHandler);
        }

        IEnumerator CaptureAndWait(string name)
        {
            Capture(name);
            yield return new WaitForEndOfFrame();
            yield return null;
        }

        GameObject CardDragTarget(PointerEventData pointer)
        {
            hits.Clear();
            EventSystem.current.RaycastAll(pointer,hits);
            return hits.Count==0 ? null : ExecuteEvents.GetEventHandler<IDragHandler>(hits[0].gameObject);
        }

        IEnumerator ValidateStatDeltas()
        {
            var labels=GetComponentsInChildren<StatDeltaGraphic>(true);
            Check("双方属性各保留四个非交互飘字位",labels.Length==8 &&
                Array.TrueForAll(labels,label=>!label.enabled && !label.raycastTarget));
            if (labels.Length!=8) yield break;
            // Step the phases independently of screenshot and frame timing.
            table.enabled=false;
            float normalDuration=(table.Preset.statTextDuration+table.Preset.statTextHold)*.001f;
            float damageDuration=(table.Preset.damageTextDuration+table.Preset.damageTextHold)*.001f;
            table.ShowStatDelta(true,BattleStat.Attack,0);
            Check("数值无变化时隐藏飘字",!labels[0].enabled);
            table.PreviewStatDeltas();
            Vector2 launchCenter=labels[0].InkCenter;
            Check("普通飘字从停留点下方以小字号出现",labels[0].rectTransform.localScale.x==.64f &&
                labels[0].rectTransform.anchoredPosition.y<-938);
            foreach (var label in labels) label.Advance(normalDuration*.05f);
            Check("普通飘字入场时同步上升和变大",labels[0].InkCenter.y>launchCenter.y &&
                labels[0].rectTransform.localScale.x>.64f && labels[0].rectTransform.localScale.x<1);
            yield return CaptureAndWait("stat-delta-normal-entry");
            foreach (var label in labels) label.Advance(normalDuration*.24f);
            Check("普通飘字浮到参考图的四个停留点",labels[0].rectTransform.anchoredPosition==new Vector2(764,-922) &&
                labels[1].rectTransform.anchoredPosition==new Vector2(1122,-914) &&
                labels[2].rectTransform.anchoredPosition==new Vector2(780,-987) &&
                labels[3].rectTransform.anchoredPosition==new Vector2(1119,-983));
            Check("普通飘字浮入后在原位停一拍",
                labels[0].enabled && labels[0].rectTransform.anchoredPosition.y==-922 &&
                labels[0].canvasRenderer.GetAlpha()==1 && labels[2].rectTransform.localScale==Vector3.one);
            yield return CaptureAndWait("stat-delta-normal");
            foreach (var label in labels) label.Advance(normalDuration*.42f);
            float exitAlpha=labels[0].canvasRenderer.GetAlpha();
            Check("普通飘字停顿后迅速上掠、整条淡出",
                labels[0].enabled && labels[0].rectTransform.anchoredPosition.y>-903 &&
                exitAlpha>.15f && exitAlpha<.75f && Mathf.Approximately(exitAlpha,labels[3].canvasRenderer.GetAlpha()));
            Vector2 exitPosition=labels[0].rectTransform.anchoredPosition;
            yield return CaptureAndWait("stat-delta-normal-exit");
            foreach (var label in labels) label.Advance(normalDuration*.30f);
            table.PreviewHealthDamage();
            Vector2 damageCenter=labels[2].InkCenter;
            Check("扣血首帧以两倍字号炸开",labels[2].enabled && table.Preset.damageTextScale==2f &&
                Mathf.Approximately(labels[2].rectTransform.localScale.x,table.Preset.damageTextScale) &&
                labels[2].canvasRenderer.GetAlpha()==1 && !labels[0].enabled && !labels[1].enabled && !labels[3].enabled);
            yield return CaptureAndWait("stat-delta-damage-start");
            labels[2].Advance(.10f);
            Check("100 ms 后扣血字号已接近原字号",
                labels[2].rectTransform.localScale.x<1.01f &&
                (labels[2].InkCenter-damageCenter).sqrMagnitude<.001f);
            yield return CaptureAndWait("v141-damage-100ms");
            labels[2].Advance(damageDuration*.33f-.10f);
            Check("扣血炸开后缩回原字号并停留在原地",labels[2].enabled &&
                labels[2].rectTransform.localScale==Vector3.one && labels[2].canvasRenderer.GetAlpha()==1 &&
                (labels[2].InkCenter-damageCenter).sqrMagnitude<.001f);
            yield return CaptureAndWait("stat-delta-damage");
            labels[2].Advance(damageDuration*.42f);
            float damageFadeAlpha=labels[2].canvasRenderer.GetAlpha();
            Check("扣血渐隐期间中心没有上移",
                labels[2].enabled && labels[2].rectTransform.localScale==Vector3.one && damageFadeAlpha<.6f &&
                (labels[2].InkCenter-damageCenter).sqrMagnitude<.001f);
            yield return CaptureAndWait("stat-delta-damage-fade");
            labels[2].Advance(damageDuration*.26f);
            Check("两类飘字均能完全收净",Array.TrueForAll(labels,label=>!label.enabled));
            yield return CaptureAndWait("stat-delta-settled");
            var numericPanel=GetComponent<BattlePanel>();
            numericPanel.SetVisible(true);
            yield return null;
            bool numericTab=Click(1597,205);
            yield return null;
            var fields=numericPanel.GetComponentsInChildren<TMPro.TMP_InputField>();
            var normalHold=Array.Find(fields,field=>field.name=="普通停留 (ms) input");
            var damageHold=Array.Find(fields,field=>field.name=="扣血停留 (ms) input");
            Check("数值页可直接查看两个独立停留时间",numericTab && normalHold && damageHold &&
                normalHold.text=="133" && damageHold.text=="84");
            yield return CaptureAndWait("v141-stat-holds-panel");
            var damageScale=Array.Find(fields,field=>field.name=="扣血放大 (倍) input");
            numericPanel.SetVisible(false);
            if (damageScale) damageScale.onEndEdit.Invoke("6");
            table.PreviewHealthDamage();
            Check("控制台输入 6 后以六倍字号在同一位置炸开",
                damageScale && table.Preset.damageTextScale==6 && labels[2].rectTransform.localScale==Vector3.one*6 &&
                (labels[2].InkCenter-damageCenter).sqrMagnitude<.001f);
            yield return CaptureAndWait("v143-stat-damage-max");
            if (damageScale) damageScale.onEndEdit.Invoke("2");
            if (normalHold && damageHold)
            {
                normalHold.onEndEdit.Invoke("400");
                table.ShowStatDelta(true,BattleStat.Attack,20);
                table.PreviewHealthDamage();
                labels[0].Advance(normalDuration*.71f);
                Check("拉长普通停留，扣血仍按原节奏炸开",
                    labels[0].rectTransform.anchoredPosition.y==-922 &&
                    Mathf.Approximately(labels[2].rectTransform.localScale.x,table.Preset.damageTextScale));
                labels[0].Advance(.267f);
                Check("普通停留只推迟上掠淡出的开始时间",
                    (labels[0].rectTransform.anchoredPosition-exitPosition).sqrMagnitude<.01f &&
                    Mathf.Abs(labels[0].canvasRenderer.GetAlpha()-exitAlpha)<.01f);
                normalHold.onEndEdit.Invoke("133");
                damageHold.onEndEdit.Invoke("350");
                table.PreviewHealthDamage();
                Check("增加扣血停留仍然从第一帧炸开",
                    Mathf.Approximately(labels[2].rectTransform.localScale.x,table.Preset.damageTextScale));
                labels[2].Advance(damageDuration*.75f);
                Check("拉长扣血停留后缩回原字号保持更久",labels[2].rectTransform.localScale==Vector3.one &&
                    labels[2].canvasRenderer.GetAlpha()==1 &&
                    table.Preset.statTextHold==133 && table.Preset.damageTextHold==350);
                labels[2].Advance(.266f);
                Check("扣血停留只推迟原地渐隐的开始时间",
                    Mathf.Abs(labels[2].canvasRenderer.GetAlpha()-damageFadeAlpha)<.01f);
                normalHold.onEndEdit.Invoke("0");
                damageHold.onEndEdit.Invoke("0");
                table.ShowStatDelta(true,BattleStat.Attack,20);
                table.PreviewHealthDamage();
                labels[0].Advance(.13f);
                labels[2].Advance(.14f);
                Check("零停留合法，入场后直接接动作",labels[0].rectTransform.anchoredPosition.y>-922 &&
                    labels[2].canvasRenderer.GetAlpha()<1 && table.Preset.statTextHold==0 && table.Preset.damageTextHold==0);
                normalHold.onEndEdit.Invoke("133");
                damageHold.onEndEdit.Invoke("84");
            }
            for (int index=0;index<4;++index)
            {
                table.ShowStatDelta(true,(BattleStat)index,int.MaxValue);
                table.ShowStatDelta(false,(BattleStat)index,int.MinValue);
            }
            yield return null;
            Check("双方同时增减时限制为八条，正负多位数可安全复用",Array.TrueForAll(labels,label=>label.enabled));
            table.SetPreview(true);
            Check("切换或重置战斗样例立即释放飘字位",Array.TrueForAll(labels,label=>!label.enabled));
            table.enabled=true;
        }

        IEnumerator ValidateCardDrag()
        {
            var ownCards=new HashSet<GameObject>();
            bool enemyStaysPut=true;
            for (int index=0;index<6;++index)
            {
                var hit=CardDragTarget(PointerAt(600+145*index,675));
                if (hit) ownCards.Add(hit);
                enemyStaysPut &= !CardDragTarget(PointerAt(600+145*index,405));
            }
            Check("我方六张落位牌均有拖动命中，敌方牌保持桌面交互",
                ownCards.Count==6 && enemyStaysPut && !CardDragTarget(PointerAt(260,700)));

            var down=PointerAt(586,643);
            GameObject target=CardDragTarget(down);
            Check("我方牌抓取区域可射线命中",target);
            if (!target) yield break;
            var slot=(RectTransform)target.transform.parent;
            var visual=(RectTransform)slot.Find("Card visual");
            int originalLayer=visual.GetSiblingIndex(), slotLayer=slot.GetSiblingIndex();
            Vector3 originalPosition=visual.position;
            Quaternion originalRotation=visual.rotation;
            Vector2 hitPosition=((RectTransform)target.transform).anchoredPosition;
            down.button=PointerEventData.InputButton.Right;
            ExecuteEvents.Execute(target,down,ExecuteEvents.beginDragHandler);
            Check("右键保持牌位",visual.parent==slot);
            down.button=PointerEventData.InputButton.Left;
            down.position=PointerAt(946,512).position;
            ExecuteEvents.Execute(target,down,ExecuteEvents.beginDragHandler);
            ExecuteEvents.Execute(target,down,ExecuteEvents.dragHandler);
            Vector2 moved=RectTransformUtility.WorldToScreenPoint(null,visual.position) -
                RectTransformUtility.WorldToScreenPoint(null,originalPosition);
            Check("拖动保持按下偏移，牌面提到独立前景层且透明命中框留在原位",
                visual.parent!=slot && (moved-(down.position-down.pressPosition)).sqrMagnitude<.05f &&
                slot.GetSiblingIndex()==slotLayer && ((RectTransform)target.transform).anchoredPosition==hitPosition);
            yield return CaptureAndWait("card-drag-held");
            ExecuteEvents.Execute(target,down,ExecuteEvents.endDragHandler);
            Check("松手立即开始归位动效",visual.parent!=slot);
            yield return new WaitForSecondsRealtime(BattleTable.CardReturnSeconds+.05f);
            Check("松手后位置、角度、图层和业务点数复原",
                visual.parent==slot && visual.GetSiblingIndex()==originalLayer && visual.position==originalPosition &&
                visual.rotation==originalRotation && table.Points==13 && table.ShowcaseDrawCount==0);
            yield return CaptureAndWait("card-drag-released");

            down.position=PointerAt(940,512).position;
            ExecuteEvents.Execute(target,down,ExecuteEvents.beginDragHandler);
            down.position=new Vector2(Screen.width+1,down.position.y);
            ExecuteEvents.Execute(target,down,ExecuteEvents.dragHandler);
            Vector3 returningFrom=visual.position;
            down.position=PointerAt(1400,750).position;
            ExecuteEvents.Execute(target,down,ExecuteEvents.dragHandler);
            Check("鼠标出界时开始归位，按住移回也不会重新拖起",visual.parent!=slot && visual.position==returningFrom);
            yield return new WaitForSecondsRealtime(BattleTable.CardReturnSeconds+.05f);
            Check("出界时无需松手即可精确归位",visual.parent==slot && visual.position==originalPosition);
            yield return CaptureAndWait("card-drag-exited");

            ExecuteEvents.Execute(target,down,ExecuteEvents.beginDragHandler);
            table.SetPreview(false);
            Check("拖动中切换桌面样例安全归位",visual.parent==slot && visual.position==originalPosition);
            table.SetPreview(true);
        }

        bool PreviewNextIceSlide()
        {
            for (int attempt=0;attempt<32;++attempt)
            {
                table.PreviewGlassIce();
                if (table.IceSliding) return true;
                table.AdvanceAmbient(BattleTable.IceFloatSeconds+.01f);
            }
            return false;
        }

        void ValidateIceEvents(float slideDuration)
        {
            const int samples=2048;
            bool standalonePositions=true, arrivalsStayStill=true, floatsMatch=true;
            for (int sample=0;sample<samples;++sample)
            {
                table.FreezeAmbient(true);
                table.FreezeAmbient(false);
                table.AdvanceAmbient(2.8f);
                if (table.IceSliding)
                {
                    table.AdvanceAmbient(slideDuration);
                    if (!table.IceFloating)
                    {
                        ++report.iceSlideOnlyEvents;
                        Vector2 settled=table.IceOffset;
                        float angle=table.IceAngle;
                        table.AdvanceAmbient(BattleTable.IceFloatSeconds);
                        arrivalsStayStill &= !table.IceMoving && table.IceOffset==settled && table.IceAngle==angle;
                        continue;
                    }
                    ++report.iceSlideThenFloatEvents;
                }
                else
                {
                    ++report.iceInPlaceEvents;
                    standalonePositions &= table.IceFloating && table.IceStop==-1 && table.IceOffset==Vector2.zero;
                }
                int stop=table.IceStop;
                Vector2 resting=table.IceOffset;
                float restingAngle=table.IceAngle;
                table.AdvanceAmbient(BattleTable.IceFirstFloatSeconds*.5f);
                Vector2 firstLift=table.IceOffset;
                float firstLiftAngle=table.IceAngle;
                table.AdvanceAmbient(BattleTable.IceFirstFloatSeconds*.5f);
                Vector2 betweenLifts=table.IceOffset;
                table.AdvanceAmbient(BattleTable.IceSecondFloatSeconds*.5f);
                Vector2 secondLift=table.IceOffset;
                report.iceFirstLift=firstLift.y-resting.y;
                report.iceSecondLift=secondLift.y-resting.y;
                floatsMatch &= table.IceFloating && betweenLifts==resting &&
                    firstLift.x==resting.x && secondLift.x==resting.x &&
                    firstLiftAngle==restingAngle && table.IceAngle==restingAngle &&
                    Mathf.Abs(report.iceFirstLift-.72f)<.01f && Mathf.Abs(report.iceSecondLift-.24f)<.01f;
                table.AdvanceAmbient(BattleTable.IceSecondFloatSeconds*.5f+.01f);
                floatsMatch &= !table.IceMoving && table.IceStop==stop &&
                    table.IceOffset==resting && table.IceAngle==restingAngle;
            }
            int slides=report.iceSlideOnlyEvents+report.iceSlideThenFloatEvents;
            Check("自动触发约 70% 滑动、30% 原地浮动，原地浮动保留当前停点",
                standalonePositions && Mathf.Abs((float)slides/samples-.70f)<.04f);
            Check("滑动到点后约 30% 另行浮动，其余到点就停稳",
                arrivalsStayStill && slides>0 && Mathf.Abs((float)report.iceSlideThenFloatEvents/slides-.30f)<.04f);
            Check("原地和到点浮动都用 1.13 秒的两次竖直起伏，之后回到停点",
                floatsMatch && Mathf.Abs(report.iceFloatSeconds-1.13f)<.001f);
        }

        IEnumerator CaptureIceReview()
        {
            const int fps=30, width=156, height=153;
            const float step=1f/fps;
            string folder=Path.Combine(output,"v"+BattlePreset.Version.Replace(".","")+"-ice-frames");
            Directory.CreateDirectory(folder);
            var texture=new Texture2D(width,height,TextureFormat.RGB24,false);
            var crop=new Rect(180,Screen.height-307,width,height);
            table.enabled=false;
            table.FreezeAmbient(true);
            for (int attempt=0;attempt<32 && !table.IceFloating;++attempt)
            {
                table.FreezeAmbient(true);
                table.PreviewGlassIce();
            }
            Check("随机预览可捕捉到原地浮动",table.IceFloating && table.IceStop==-1);
            int frames=Mathf.CeilToInt((BattleTable.IceFloatSeconds+.32f)*fps);
            for (int frame=0;frame<frames;++frame)
            {
                yield return new WaitForEndOfFrame();
                texture.ReadPixels(crop,0,0,false);
                File.WriteAllBytes(Path.Combine(folder,frame.ToString("D3")+".png"),texture.EncodeToPNG());
                table.AdvanceAmbient(step);
                yield return null;
            }
            Destroy(texture);
        }

        static bool ShadowSamplesStayBetweenArrows()
        {
            float min=1, max=0;
            Vector2 top=new Vector2(4,-6);
            for (int seed=0;seed<1024;++seed)
            {
                Vector2 entry=BattleTable.SampleShadowEntry(new System.Random(seed));
                float blend=(167-entry.x)/155;
                if (!(blend>=0 && blend<=1 && Mathf.Abs(entry.y-Mathf.Lerp(778,416,blend))<.001f))
                    return false;
                Vector2 start=BattleTable.ShadowPositionAt(entry,0);
                Vector2 middle=BattleTable.ShadowPositionAt(entry,.5f);
                if (!(start.x<middle.x && middle.x<top.x && start.y<middle.y && middle.y<top.y) ||
                    (middle-Vector2.Lerp(start,top,.5f)).sqrMagnitude>.000001f ||
                    BattleTable.ShadowPositionAt(entry,1)!=top)
                    return false;
                min=Mathf.Min(min,blend);
                max=Mathf.Max(max,blend);
            }
            return min<.01f && max>.99f;
        }

        bool Click(float left,float top)
        {
            var pointer = PointerAt(left,top);
            hits.Clear();
            EventSystem.current.RaycastAll(pointer,hits);
            if (hits.Count==0) return false;
            var button=hits[0].gameObject.GetComponentInParent<Button>();
            if (!button) return false;
            ExecuteEvents.Execute(button.gameObject,pointer,ExecuteEvents.pointerDownHandler);
            ExecuteEvents.Execute(button.gameObject,pointer,ExecuteEvents.pointerUpHandler);
            return ExecuteEvents.Execute(button.gameObject,pointer,ExecuteEvents.pointerClickHandler);
        }

        static PointerEventData PointerAt(float left,float top)
        {
            var position=new Vector2(left*Screen.width/1920,Screen.height-top*Screen.height/1080);
            return new PointerEventData(EventSystem.current) {
                position=position, pressPosition=position, pointerId=-1, button=PointerEventData.InputButton.Left
            };
        }
    }
}
