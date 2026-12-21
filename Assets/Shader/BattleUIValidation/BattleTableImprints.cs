using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace Miscalculation.BattleUI.Validation
{
    // 战斗桌面“玩家印记 / 敌人印记”：6 个“完整印记”节点（每方 3 个装配槽）按真实印记数据刷新。
    // 本程序集不能直接引用 ImprintDataMgr / IAssembleCard，由 FightCardView 通过 BindImprints 注入每个槽位的展示状态。
    public sealed partial class BattleTable
    {
        public struct ImprintSlotView
        {
            public bool equipped;   // 该装配槽是否已装备印记（基础效果或触发效果任一 id > 0）
            public bool advanced;   // 是否已进阶（advancedEffectId > 0）：展开态，否则合拢态
            public int progress;    // 触发进度（点亮进度点数 0..3）

            public ImprintSlotView(bool equipped, bool advanced, int progress)
            {
                this.equipped = equipped;
                this.advanced = advanced;
                this.progress = Mathf.Clamp(progress, 0, 3);
            }
        }

        sealed class ImprintWidget
        {
            public RectTransform root;
            public Vector2 homePosition, homeSize;
            public float closedY;
            public bool rootActive;
            public GameObject[] originals;
            public bool[] originalActive;
            public List<GameObject> clones = new List<GameObject>();
            public GameObject[] openVisuals;
            public Image closedMark;
            public Image[] dots = new Image[3];
            public bool dotsOriginal;
            public Sprite[] dotOriginalSprite = new Sprite[3];
            public Color[] dotOriginalColor = new Color[3];
        }

        // 0..2 = 玩家 3 个装配槽，3..5 = 敌方 3 个装配槽（与 prefab 中 six “完整印记” 节点顺序一致）。
        Func<int, ImprintSlotView> imprintSource;
        ImprintWidget[] imprintWidgets;
        bool imprintLayoutReady;
        Vector2 imprintOpenSize = new Vector2(153f, 219f);
        Vector2 imprintClosedSize = new Vector2(153f, 154f);
        float imprintOpenYOffset = -4.5f;
        Sprite imprintDotLit01, imprintDotLit02, imprintDotLit03, imprintDotDim02, imprintDotDim03;
        static readonly Color ImprintDotDimTint = new Color(.45f, .45f, .45f, .8f);

        /// <summary>绑定印记数据源：index 0..2 玩家槽位、3..5 敌方槽位。</summary>
        public void BindImprints(Func<int, ImprintSlotView> source)
        {
            imprintSource = source;
            RefreshImprints();
        }

        /// <summary>按 BindImprints 注入的数据刷新玩家/敌人印记显示（参考样张模式不覆盖）。</summary>
        public void RefreshImprints()
        {
            if (imprintSource == null || comparison || !imprintLayoutReady) return;
            for (int i = 0; i < 6; i++)
            {
                ImprintSlotView view;
                try { view = imprintSource(i); }
                catch (Exception e)
                {
                    Debug.LogWarning("[BattleTable] imprint source failed: " + e.Message);
                    view = default;
                }
                ApplyImprintWidget(i, view);
            }
        }

        // 每个“完整印记”节点在 prefab 里只画了其中一种外观（部分画了展开态、部分画了合拢态）。
        // 这里在运行时给每个节点补齐两种外观的缺失图层（展开态 9 层 / 合拢 mark_closed / 3 个进度点），
        // 初始全部保持 prefab 原样（参考样张模式原封不动），实战模式再按真实数据切换。
        void InitializeImprintWidgets()
        {
            if (imprintLayoutReady) return;
            imprintWidgets = new ImprintWidget[6];
            if (closedImprints == null || imprintAdvanced == null || closedImprints.Length < 6 || imprintAdvanced.Length < 6)
            {
                imprintLayoutReady = true;
                return;
            }

            var roots = new RectTransform[6];
            for (int i = 0; i < 6; i++)
            {
                Image closed = closedImprints[i];
                RectTransform advanced = imprintAdvanced[i];
                roots[i] = closed ? closed.rectTransform.parent as RectTransform
                    : advanced ? advanced.parent as RectTransform : null;
            }

            // 模板：展开态取自第一个原始展开节点（index 0），合拢态 / 进度点取自原始合拢节点（index 1，其点为全点亮切图）。
            int openTemplateIndex = -1;
            for (int i = 0; i < 6; i++)
                if (roots[i] && imprintAdvanced[i]) { openTemplateIndex = i; break; }
            var openTemplateChildren = new List<GameObject>();
            if (openTemplateIndex >= 0)
            {
                var root = roots[openTemplateIndex];
                for (int c = 0; c < root.childCount; c++) openTemplateChildren.Add(root.GetChild(c).gameObject);
                imprintOpenSize = root.sizeDelta;
            }

            Image closedTemplate = null;
            for (int i = 0; i < 6; i++)
            {
                if (closedImprints[i] && roots[i] && roots[i].sizeDelta.y <= imprintClosedSize.y + .5f)
                {
                    closedTemplate = closedImprints[i];
                    imprintClosedSize = roots[i].sizeDelta;
                    break;
                }
            }
            if (!closedTemplate)
                for (int i = 0; i < 6; i++) if (closedImprints[i]) { closedTemplate = closedImprints[i]; break; }

            Image[] dotTemplate = new Image[3];
            bool hasP1Dots = false;
            if (progress != null && progress.Length >= 6 && progress[0] && progress[1] && progress[2])
            {
                dotTemplate[0] = progress[0]; dotTemplate[1] = progress[1]; dotTemplate[2] = progress[2];
                hasP1Dots = true;
                imprintDotLit01 = progress[0].sprite;
                imprintDotLit02 = progress[1].sprite;
                imprintDotLit03 = progress[2].sprite;
            }
            if (progress != null && progress.Length >= 6 && progress[4] && progress[5])
            {
                imprintDotDim02 = progress[4].sprite;
                imprintDotDim03 = progress[5].sprite;
            }
            if (!imprintDotDim02) imprintDotDim02 = imprintDotLit02;
            if (!imprintDotDim03) imprintDotDim03 = imprintDotLit03;
            if (!imprintDotLit01) imprintDotLit01 = imprintDotDim02;
            if (!imprintDotLit02) imprintDotLit02 = imprintDotLit01;
            if (!imprintDotLit03) imprintDotLit03 = imprintDotLit01;

            // 合拢态基准行高：每方取一个原始合拢节点的 y；展开态相对合拢态上移 4.5px（见 prefab 原始展开位）。
            float playerClosedY = -907f, enemyClosedY = -211f;
            for (int i = 0; i < 6; i++)
            {
                if (!roots[i] || imprintAdvanced[i]) continue; // 原始合拢节点：imprintAdvanced 为空
                if (i < 3) playerClosedY = roots[i].anchoredPosition.y;
                else enemyClosedY = roots[i].anchoredPosition.y;
            }
            if (openTemplateIndex >= 0)
                imprintOpenYOffset = roots[openTemplateIndex].anchoredPosition.y -
                    (openTemplateIndex < 3 ? playerClosedY : enemyClosedY);

            for (int i = 0; i < 6; i++)
            {
                var w = new ImprintWidget();
                imprintWidgets[i] = w;
                var root = roots[i];
                if (!root) continue;
                w.root = root;
                w.homePosition = root.anchoredPosition;
                w.homeSize = root.sizeDelta;
                w.rootActive = root.gameObject.activeSelf;
                w.closedY = i < 3 ? playerClosedY : enemyClosedY;

                int count = root.childCount;
                w.originals = new GameObject[count];
                w.originalActive = new bool[count];
                for (int c = 0; c < count; c++)
                {
                    var child = root.GetChild(c).gameObject;
                    w.originals[c] = child;
                    w.originalActive[c] = child.activeSelf;
                }

                // 合拢外观：原始节点或克隆补齐（克隆在参考样张中隐藏）。
                if (closedImprints[i]) w.closedMark = closedImprints[i];
                else if (closedTemplate)
                {
                    var clone = CloneImprintChild(closedTemplate.gameObject, root);
                    clone.name = "mark_closed (imprint)";
                    clone.SetActive(false);
                    w.clones.Add(clone);
                    w.closedMark = clone.GetComponent<Image>();
                }

                // 展开外观：原始展开节点的全部子节点，或克隆模板的 9 层。
                if (imprintAdvanced[i]) w.openVisuals = w.originals;
                else if (openTemplateChildren.Count > 0)
                {
                    var visuals = new List<GameObject>(openTemplateChildren.Count);
                    foreach (var template in openTemplateChildren)
                    {
                        var clone = CloneImprintChild(template, root);
                        clone.name = template.name + " (imprint)";
                        clone.SetActive(false);
                        w.clones.Add(clone);
                        visuals.Add(clone);
                    }
                    w.openVisuals = visuals.ToArray();
                }
                else w.openVisuals = new GameObject[0];

                // 进度点：既有节点（玩家 2、3 槽）或克隆补齐。
                Image[] existing = ExistingDots(i);
                if (existing != null)
                {
                    w.dotsOriginal = true;
                    for (int k = 0; k < 3; k++)
                    {
                        w.dots[k] = existing[k];
                        w.dotOriginalSprite[k] = existing[k].sprite;
                        w.dotOriginalColor[k] = existing[k].color;
                    }
                }
                else if (hasP1Dots)
                {
                    for (int k = 0; k < 3; k++)
                    {
                        var clone = CloneImprintChild(dotTemplate[k].gameObject, root);
                        clone.name = dotTemplate[k].gameObject.name + " (imprint)";
                        clone.SetActive(false);
                        w.clones.Add(clone);
                        w.dots[k] = clone.GetComponent<Image>();
                    }
                }
            }
            imprintLayoutReady = true;
        }

        static Image[] DotsForWidget(int index, Image[] progress)
        {
            if (index == 1) return new[] { progress[0], progress[1], progress[2] };
            if (index == 2) return new[] { progress[3], progress[4], progress[5] };
            return null;
        }

        Image[] ExistingDots(int index) => progress != null && progress.Length >= 6 ? DotsForWidget(index, progress) : null;

        static GameObject CloneImprintChild(GameObject template, RectTransform parent)
        {
            var clone = Instantiate(template, parent, false);
            var src = template.GetComponent<RectTransform>();
            var dst = clone.GetComponent<RectTransform>();
            if (src && dst)
            {
                dst.anchorMin = src.anchorMin;
                dst.anchorMax = src.anchorMax;
                dst.pivot = src.pivot;
                dst.sizeDelta = src.sizeDelta;
                dst.anchoredPosition = src.anchoredPosition;
                dst.localRotation = src.localRotation;
                dst.localScale = src.localScale;
            }
            return clone;
        }

        // 参考样张模式：恢复 prefab 原始 6 个“完整印记”的样子（含隐藏运行时克隆的图层）。
        void RestoreImprintReference()
        {
            if (!imprintLayoutReady || imprintWidgets == null) return;
            for (int i = 0; i < 6; i++)
            {
                var w = imprintWidgets[i];
                if (w == null || !w.root) continue;
                w.root.gameObject.SetActive(w.rootActive);
                w.root.anchoredPosition = w.homePosition;
                w.root.sizeDelta = w.homeSize;
                for (int c = 0; c < w.originals.Length; c++)
                    if (w.originals[c]) w.originals[c].SetActive(w.originalActive[c]);
                for (int c = 0; c < w.clones.Count; c++)
                    if (w.clones[c]) w.clones[c].SetActive(false);
                if (w.dotsOriginal)
                {
                    for (int k = 0; k < 3; k++)
                    {
                        if (!w.dots[k]) continue;
                        w.dots[k].sprite = w.dotOriginalSprite[k];
                        w.dots[k].color = w.dotOriginalColor[k];
                    }
                }
            }
        }

        void ApplyImprintWidget(int index, ImprintSlotView view)
        {
            if (imprintWidgets == null || index < 0 || index >= imprintWidgets.Length) return;
            var w = imprintWidgets[index];
            if (w == null || !w.root) return;

            if (!view.equipped)
            {
                if (w.root.gameObject.activeSelf) w.root.gameObject.SetActive(false);
                return;
            }

            w.root.gameObject.SetActive(true);
            w.root.anchoredPosition = new Vector2(w.homePosition.x, w.closedY + (view.advanced ? imprintOpenYOffset : 0f));
            w.root.sizeDelta = view.advanced ? imprintOpenSize : imprintClosedSize;

            for (int c = 0; c < w.openVisuals.Length; c++)
                if (w.openVisuals[c]) w.openVisuals[c].SetActive(view.advanced);
            if (w.closedMark) w.closedMark.gameObject.SetActive(!view.advanced);

            // 未进阶（合拢）时显示触发进度点：仅玩家侧显示（敌方只展示合拢/进阶外观）。
            bool showDots = !view.advanced && index < 3;
            for (int k = 0; k < 3; k++)
            {
                var dot = w.dots[k];
                if (!dot) continue;
                if (!showDots)
                {
                    if (dot.gameObject.activeSelf) dot.gameObject.SetActive(false);
                    continue;
                }
                dot.gameObject.SetActive(true);
                bool lit = k < view.progress;
                switch (k)
                {
                    case 0:
                        dot.sprite = imprintDotLit01;
                        dot.color = lit ? Color.white : ImprintDotDimTint;
                        break;
                    case 1:
                        dot.sprite = lit ? imprintDotLit02 : imprintDotDim02;
                        dot.color = Color.white;
                        break;
                    default:
                        dot.sprite = lit ? imprintDotLit03 : imprintDotDim03;
                        dot.color = Color.white;
                        break;
                }
            }
        }
    }
}
