using System.Collections;
using TMPro;
using UnityEngine;
using UnityEngine.Serialization;
using UnityEngine.UI;

namespace Miscalculation.HallMotion
{
    /// <summary>
    /// 主菜单手绘霓虹网格。
    ///
    /// 将它放在按钮文字后方，并把 Text Target 绑定到该按钮的 TMP_Text。组件只读取整段
    /// 文字的渲染边界来决定效果矩形，不读取字符、字形轮廓、字体名称或语言，因此中文、
    /// 英文和后续本地化可共用同一个组件与 Settings。
    ///
    /// 线芯、辉光和黑白反差描边都合并进同一个 uGUI Graphic
    /// 网格；不要为这些层创建额外 GameObject/Material。Graphic 永远关闭 Raycast Target，
    /// 鼠标命中只由父级 Button 的固定 Graphic 决定。
    /// </summary>
    [RequireComponent(typeof(CanvasRenderer))]
    public sealed partial class ProceduralNeonScribbleGraphic : MaskableGraphic
    {
        [Tooltip("手绘造型、笔数、颜色和描边参数。所有菜单按钮建议共用同一份资产。")]
        [SerializeField] private MenuScribbleSettings settings;
        [Tooltip("读取 hoverTextScale 和辉光呼吸参数；应与父级 MenuScribbleHover 使用同一份资产。")]
        [SerializeField] private MenuInteractionSettings interactionSettings;
        [Tooltip("首选的整段文字边界来源。绑定当前按钮 TMP_Text 后可自动适配本地化和字体变化。")]
        [SerializeField] private TMP_Text textTarget;
        [FormerlySerializedAs("horizontalAnchorTarget")]
        [Tooltip("未绑定 TMP_Text 时的兼容回退，只能读取 RectTransform 矩形，无法得到精确字形渲染宽度。正式菜单应优先使用 Text Target。")]
        [SerializeField] private RectTransform textBoundsFallback;
        [Tooltip("只在非运行状态显示固定 Seed 预览，方便 Prefab 排版；不影响运行时随机路径。")]
        [SerializeField] private bool previewInEditor;
        [Tooltip("编辑器预览路径的固定随机种子。运行时由 MenuScribbleHover 在每次真正进入按钮时传入新 Seed。")]
        [SerializeField] private uint editorPreviewSeed = 19972018;

        private float animationStart;
        private bool animating;
        private bool instant;
        private bool visible;
        private bool monochrome;
        private float pressedPixel;
        private float currentWidth;
        private float currentHeight;
        private float settledAt;
        private float animationDurationSeconds;
        private uint currentSeed;
        private float collapseProgress = -1f;
        private float coverCollapseMs;
        private float DrawElapsedMs => validationElapsedMilliseconds >= 0f
            ? validationElapsedMilliseconds
            : instant ? animationDurationSeconds * 1000f + 1f : (Time.unscaledTime - animationStart) * 1000f;
        private Coroutine layoutRefreshRoutine;
        private Coroutine visibilityRoutine;
        private bool queuedRegeneratePath;
        private bool refreshingLayout;
        private bool warnedInvalidLayout;
        private float validationElapsedMilliseconds = -1f;
        private Vector3 authoredLocalScale = Vector3.one;

        /// <summary>当前路径配置资产，仅供接入检查或工具读取。</summary>
        public MenuScribbleSettings Settings => settings;

        /// <summary>当前交互配置资产，仅供接入检查或工具读取。</summary>
        public MenuInteractionSettings InteractionSettings => interactionSettings;

        /// <summary>当前精确文字目标，供接入校验器只读检查。</summary>
        public TMP_Text TextTarget => textTarget;

        /// <summary>仅在无法使用 TMP 时的显式矩形回退，正式菜单不建议依赖。</summary>
        public RectTransform TextBoundsFallback => textBoundsFallback;

        /// <summary>是否已有一条可复用的可见路径；按下态据此避免首次点击重新随机。</summary>
        public bool HasVisiblePath => visible && strokeCount > 0;

        /// <summary>当前自适应特效区域，供自动化回归与接入诊断读取。</summary>
        public Vector2 CurrentRegionSize => new Vector2(currentWidth, currentHeight);

        /// <summary>当前缓存的笔数，最多 9 笔。</summary>
        public int CurrentStrokeCount => strokeCount;

        /// <summary>最近一次 Canvas 重建生成的总顶点数，供性能与可见像素回归读取。</summary>
        public int LastPopulatedVertexCount { get; private set; }

        /// <summary>
        /// 固定程序化效果的取样毫秒，用于 同一随机种子、同一时间点的视觉验收。
        /// 传入负值恢复正常 Unscaled Time；该值不参与存档或正式交互。
        /// </summary>
        public void SetValidationElapsedMilliseconds(float value)
        {
            validationElapsedMilliseconds = HallMotionRuntimeGuards.IsFinite(value) ? value : -1f;
            if (visible) SetVerticesDirty();
        }

        /// <summary>
        /// 检查当前缓存的手绘路径是否全部为有限值。正式渲染前仍会逐顶点检查；该方法用于
        /// 以大量随机 Seed 做自动化回归，避免将某个极端随机结果带进 Player。
        /// </summary>
        public bool HasFiniteGeneratedGeometry()
        {
            for (int strokeIndex = 0; strokeIndex < strokeCount; strokeIndex++)
            {
                CoverSamples stroke = coverSamples[strokeIndex];
                if (stroke == null
                    || stroke.points == null
                    || stroke.points.Count < 2
                    || !HallMotionRuntimeGuards.IsFinite(stroke.width)
                    || !HallMotionRuntimeGuards.IsFinite(stroke.delayMs)
                    || !HallMotionRuntimeGuards.IsFinite(stroke.durationMs))
                {
                    return false;
                }
                for (int pointIndex = 0; pointIndex < stroke.points.Count; pointIndex++)
                {
                    if (!HallMotionRuntimeGuards.IsFinite(stroke.points[pointIndex]) ||
                        !stroke.Finite(pointIndex))
                    {
                        return false;
                    }
                }
            }

            return true;
        }

        protected override void Awake()
        {
            base.Awake();
            raycastTarget = false;
            color = Color.white;
            authoredLocalScale = rectTransform.localScale;
            canvasRenderer.SetAlpha(0f);
            canvasRenderer.cull = true;
        }

        protected override void OnEnable()
        {
            base.OnEnable();
            if (Application.isPlaying)
            {
                RefreshLayout(false);
            }
            else
            {
                RefreshLayoutImmediately(false);
            }
            if (previewInEditor && !Application.isPlaying && settings != null)
            {
                Generate(editorPreviewSeed);
                instant = true;
                canvasRenderer.SetAlpha(1f);
                SetVerticesDirty();
            }
        }

        protected override void OnDisable()
        {
            if (layoutRefreshRoutine != null)
            {
                StopCoroutine(layoutRefreshRoutine);
                layoutRefreshRoutine = null;
            }
            if (visibilityRoutine != null)
            {
                StopCoroutine(visibilityRoutine);
                visibilityRoutine = null;
            }
            rectTransform.localScale = authoredLocalScale;
            canvasRenderer.SetAlpha(0f);
            canvasRenderer.cull = true;
            base.OnDisable();
        }

        /// <summary>由 Prefab 构建器或项目接入代码绑定当前业务按钮的 TMP Label。</summary>
        public void BindText(TMP_Text target)
        {
            textTarget = target;
            textBoundsFallback = target != null ? target.rectTransform : null;
            RefreshLayout(true);
        }

        private void LateUpdate()
        {
            // 按下缩放由父级协程驱动。只在像素比例变化时重建，按稳后复用网格。
            if (monochrome && visible && !Mathf.Approximately(pressedPixel, ScreenPixelInLocalUnits()))
                SetVerticesDirty();
        }

        private void Update()
        {
            if (settings == null || !visible)
            {
                return;
            }

            if (animating)
            {
                SetVerticesDirty();
                if (instant || Time.unscaledTime - animationStart >= animationDurationSeconds)
                {
                    animating = false;
                    settledAt = Time.unscaledTime;
                    SetVerticesDirty();
                }
            }
            else if (!monochrome && interactionSettings != null && interactionSettings.glowBreathAmount > 0f)
            {
                BreatheCover();
            }
        }

        /// <summary>
        /// 根据给定 Seed 生成并开始绘制一条新路径。只有真正进入新的按钮状态时调用；
        /// 按下和确认必须复用当前路径，不能再次调用本方法。
        /// </summary>
        public void BeginDraw(uint seed, bool drawInstantly = false)
        {
            if (settings == null)
            {
                Debug.LogWarning("Menu scribble settings are missing.", this);
                return;
            }

            if (!TryApplyRegionSize(false))
            {
                visible = false;
                canvasRenderer.cull = true;
                return;
            }
            Generate(seed);
            instant = drawInstantly;
            monochrome = false;
            collapseProgress = -1f;
            visible = true;
            animationStart = Time.unscaledTime;
            animating = true;
            canvasRenderer.cull = false;
            StartVisibilityTransition(true, drawInstantly ? 0f : ResolveVisibilityDuration());
            SetVerticesDirty();
        }

        /// <summary>停止动画并在指定秒数内淡出；duration 为 0 时用于菜单面板关闭后的立即清理。</summary>
        public void Hide(float duration = 0.12f)
        {
            animating = false;
            monochrome = false;
            collapseProgress = -1f;
            StartVisibilityTransition(false, Mathf.Max(0f, duration));
        }

        private float ResolveVisibilityDuration()
        {
            return interactionSettings != null ? interactionSettings.hoverExitSeconds : 0.15f;
        }

        /// <summary>
        /// 手绘版由笔尖自行展开，淡入淡出可以中断，不改变按钮的命中区域。
        /// </summary>
        private void StartVisibilityTransition(bool show, float duration)
        {
            if (visibilityRoutine != null)
            {
                StopCoroutine(visibilityRoutine);
                visibilityRoutine = null;
            }

            canvasRenderer.cull = false;
            if (duration <= 0f || !isActiveAndEnabled)
            {
                ApplyVisibility(show ? 1f : 0f);
                visible = show;
                canvasRenderer.cull = !show;
                return;
            }

            visibilityRoutine = StartCoroutine(VisibilityTween(show, duration));
        }

        private IEnumerator VisibilityTween(bool show, float duration)
        {
            float from = Mathf.Clamp01(canvasRenderer.GetAlpha());
            float to = show ? 1f : 0f;
            float elapsed = 0f;
            while (elapsed < duration)
            {
                float t = Mathf.Clamp01(elapsed / duration);
                float eased = 1f - Mathf.Pow(1f - t, 3f);
                ApplyVisibility(Mathf.LerpUnclamped(from, to, eased));
                elapsed += Time.unscaledDeltaTime;
                yield return null;
            }

            ApplyVisibility(to);
            visible = show;
            canvasRenderer.cull = !show;
            visibilityRoutine = null;
        }

        private void ApplyVisibility(float amount)
        {
            float value = Mathf.Clamp01(amount);
            canvasRenderer.SetAlpha(value);
            rectTransform.localScale = authoredLocalScale;
        }

        /// <summary>
        /// 原地切换黑白按下态。只改变当前网格配色和反差描边，绝不重新 Generate，
        /// 因而路径、种子、线宽和颜色分工都保持不变。
        /// </summary>
        public void SetMonochrome(bool value)
        {
            if (strokeCount == 0)
            {
                return;
            }

            TintCover(1f);
            monochrome = value;
            collapseProgress = -1f;
            visible = true;
            canvasRenderer.cull = false;
            SetVerticesDirty();
        }

        /// <summary>
        /// 将所有路径顶点按统一进度收束到整个效果矩形的同一个中心点。
        /// value 范围 0..1；确认反馈期间会强制使用黑白配色。
        /// </summary>
        public void SetCollapseProgress(float value)
        {
            if (strokeCount == 0) return;
            // 快速点按只收回已经写出的部分，避免收束中又冒出新笔。
            if (collapseProgress < 0f) coverCollapseMs = DrawElapsedMs;
            TintCover(1f);
            collapseProgress = Mathf.Clamp01(value);
            monochrome = true;
            visible = true;
            animating = false;
            canvasRenderer.cull = false;
            SetVerticesDirty();
        }

        /// <summary>确认反馈结束后清除收束覆盖值，并恢复彩色完成态。</summary>
        public void ClearCollapse()
        {
            collapseProgress = -1f;
            monochrome = false;
            if (visible) SetVerticesDirty();
        }

        /// <summary>
        /// 重新读取 TMP 整体渲染边界。文字/字体/语言变化后调用；仅当尺寸真的变化超过 0.5px 时，
        /// 才使用原 Seed 重算当前路径，不会引入新的随机结果。
        /// </summary>
        public void RefreshLayout(bool regenerateCurrentPath = true)
        {
            queuedRegeneratePath |= regenerateCurrentPath;
            if (!Application.isPlaying)
            {
                bool regenerate = queuedRegeneratePath;
                queuedRegeneratePath = false;
                RefreshLayoutImmediately(regenerate);
                return;
            }

            if (!isActiveAndEnabled || layoutRefreshRoutine != null)
            {
                return;
            }

            layoutRefreshRoutine = StartCoroutine(DeferredRefreshLayout());
        }

        private IEnumerator DeferredRefreshLayout()
        {
            yield return null;
            while (CanvasUpdateRegistry.IsRebuildingLayout() || CanvasUpdateRegistry.IsRebuildingGraphics())
            {
                yield return null;
            }

            bool regenerate = queuedRegeneratePath;
            queuedRegeneratePath = false;
            layoutRefreshRoutine = null;
            RefreshLayoutImmediately(regenerate);
        }

        /// <summary>
        /// 只允许由 MenuScribbleHover 的下一帧合并刷新或本组件自己的延迟队列调用。
        /// </summary>
        internal bool RefreshLayoutImmediately(bool regenerateCurrentPath = true)
        {
            if (refreshingLayout)
            {
                return false;
            }

            if (CanvasUpdateRegistry.IsRebuildingLayout() || CanvasUpdateRegistry.IsRebuildingGraphics())
            {
                if (Application.isPlaying)
                {
                    RefreshLayout(regenerateCurrentPath);
                }
                return false;
            }

            refreshingLayout = true;
            try
            {
                float previousWidth = currentWidth;
                float previousHeight = currentHeight;
                if (!TryApplyRegionSize(true))
                {
                    return false;
                }
                if (regenerateCurrentPath && strokeCount > 0 &&
                    (Mathf.Abs(previousWidth - currentWidth) > 0.5f || Mathf.Abs(previousHeight - currentHeight) > 0.5f))
                {
                    Generate(currentSeed);
                    SetVerticesDirty();
                }
                if (visible)
                {
                    canvasRenderer.cull = false;
                }
                warnedInvalidLayout = false;
                return true;
            }
            finally
            {
                refreshingLayout = false;
            }
        }

        /// <summary>
        /// 根据悬停目标文字宽高、左右固定延伸、最小区域和上下留白更新自身 RectTransform。
        /// 此方法只改特效 Graphic，不会改父 Button 的真实命中框。
        /// </summary>
        public void ApplyRegionSize()
        {
            TryApplyRegionSize(false);
        }

        private bool TryApplyRegionSize(bool forceTextMeshUpdate)
        {
            if (settings == null)
            {
                return HideForInvalidLayout("Menu scribble settings are missing; the effect was hidden.");
            }

            if (!ResolveAdaptiveRegion(forceTextMeshUpdate, out currentWidth, out currentHeight, out Vector3 centerInParent))
            {
                return false;
            }
            rectTransform.SetSizeWithCurrentAnchors(RectTransform.Axis.Horizontal, currentWidth);
            rectTransform.SetSizeWithCurrentAnchors(RectTransform.Axis.Vertical, currentHeight);
            RectTransform parentRect = rectTransform.parent as RectTransform;
            if (parentRect != null)
            {
                rectTransform.position = parentRect.TransformPoint(centerInParent);
            }
            warnedInvalidLayout = false;
            return true;
        }

        private bool ResolveAdaptiveRegion(bool forceTextMeshUpdate, out float width, out float height, out Vector3 centerInParent)
        {
            RectTransform parentRect = rectTransform.parent as RectTransform;
            if (parentRect == null || !HallMotionRuntimeGuards.HasUsableScale(parentRect))
            {
                width = 0f;
                height = 0f;
                centerInParent = Vector3.zero;
                return HideForInvalidLayout("Menu scribble parent has zero/non-finite scale. Restore its Canvas/visual hierarchy to a valid scale (normally 1,1,1).");
            }

            float textWidth;
            float textHeight;
            Vector3 centerWorld;
            if (textTarget != null)
            {
                if (string.IsNullOrEmpty(textTarget.text)
                    || !HallMotionRuntimeGuards.HasUsableScale(textTarget.rectTransform))
                {
                    width = 0f;
                    height = 0f;
                    centerInParent = Vector3.zero;
                    return HideForInvalidLayout("Menu scribble Text Target is empty or has invalid scale; the effect was hidden while the authored Button remains usable.");
                }
                if (forceTextMeshUpdate)
                {
                    textTarget.ForceMeshUpdate();
                }
                Bounds bounds = textTarget.textBounds;
                if (!HallMotionRuntimeGuards.IsFinite(bounds)
                    || bounds.size.x <= 0.01f
                    || bounds.size.y <= 0.01f)
                {
                    width = 0f;
                    height = 0f;
                    centerInParent = Vector3.zero;
                    return HideForInvalidLayout("Menu scribble Text Target produced empty/non-finite bounds; the effect was hidden.");
                }
                textWidth = bounds.size.x;
                textHeight = bounds.size.y;
                centerWorld = textTarget.rectTransform.TransformPoint(bounds.center);
            }
            else if (textBoundsFallback != null)
            {
                if (!HallMotionRuntimeGuards.HasUsableScale(textBoundsFallback)
                    || !HallMotionRuntimeGuards.IsFinite(textBoundsFallback.rect.width)
                    || !HallMotionRuntimeGuards.IsFinite(textBoundsFallback.rect.height)
                    || textBoundsFallback.rect.width <= 0.01f
                    || textBoundsFallback.rect.height <= 0.01f)
                {
                    width = 0f;
                    height = 0f;
                    centerInParent = Vector3.zero;
                    return HideForInvalidLayout("Menu scribble fallback RectTransform is empty or has invalid scale; the effect was hidden.");
                }
                textWidth = textBoundsFallback.rect.width;
                textHeight = textBoundsFallback.rect.height;
                centerWorld = textBoundsFallback.TransformPoint(textBoundsFallback.rect.center);
            }
            else
            {
                width = 0f;
                height = 0f;
                centerInParent = Vector3.zero;
                return HideForInvalidLayout("Menu scribble requires Text Target or Text Bounds Fallback; the effect was hidden.");
            }

            // 用悬停目标尺寸计算特效范围，保证文字放大后仍被同样长度的左右笔触包住。
            float hoverScale = interactionSettings != null ? interactionSettings.hoverTextScale : 1.12f;
            float contentWidth = textWidth * hoverScale;
            float contentHeight = textHeight * hoverScale;
            // 为朝屏幕外延伸的长弧留白。
            width = Mathf.Max(1f, contentWidth) + CoverMargin;
            height = Mathf.Max(156f, contentHeight);
            if (!HallMotionRuntimeGuards.IsFinite(width)
                || !HallMotionRuntimeGuards.IsFinite(height)
                || !HallMotionRuntimeGuards.IsFinite(centerWorld)
                || width <= 0.01f
                || height <= 0.01f)
            {
                centerInParent = Vector3.zero;
                return HideForInvalidLayout("Menu scribble calculated non-finite geometry; the effect was hidden.");
            }
            centerInParent = parentRect.InverseTransformPoint(centerWorld);
            return HallMotionRuntimeGuards.IsFinite(centerInParent)
                || HideForInvalidLayout("Menu scribble offset produced NaN/Infinity; the effect was hidden.");
        }

        private bool HideForInvalidLayout(string message)
        {
            currentWidth = 0f;
            currentHeight = 0f;
            canvasRenderer.cull = true;
            if (!warnedInvalidLayout)
            {
                warnedInvalidLayout = true;
                Debug.LogWarning(message, this);
            }
            return false;
        }

        protected override void OnPopulateMesh(VertexHelper vertexHelper)
        {
            vertexHelper.Clear();
            LastPopulatedVertexCount = 0;
            if (settings == null
                || strokeCount == 0
                || !HallMotionRuntimeGuards.IsFinite(currentWidth)
                || !HallMotionRuntimeGuards.IsFinite(currentHeight)
                || currentWidth <= 0f
                || currentHeight <= 0f)
            {
                return;
            }

            float elapsedMs = collapseProgress >= 0f ? coverCollapseMs : DrawElapsedMs;
            float collapse = collapseProgress >= 0f ? collapseProgress : 0f;
            DrawCover(vertexHelper, elapsedMs, collapse);
            LastPopulatedVertexCount = vertexHelper.currentVertCount;
        }

        private void Generate(uint seed)
        {
            strokeCount = 0;
            TintCover(1f);
            currentSeed = seed;
            if (!HallMotionRuntimeGuards.IsFinite(currentWidth)
                || !HallMotionRuntimeGuards.IsFinite(currentHeight)
                || currentWidth <= 0f
                || currentHeight <= 0f)
            {
                return;
            }
            GenerateCover(seed, Mathf.Max(1f, currentWidth) - CoverMargin);
        }

        private Color ResolveStrokeColor(CoverSamples stroke)
        {
            if (!monochrome) return stroke.color;
            return stroke.cyan
                ? new Color32(5, 4, 7, 255)
                : new Color32(244, 240, 234, 255);
        }

        private static Color ResolveStrokeOutlineColor(Color coreColor)
        {
            return coreColor.grayscale < 0.5f
                ? new Color32(244, 240, 234, 245)
                : new Color32(5, 4, 7, 245);
        }

        private static float SmoothStep01(float value)
        {
            float clamped = Mathf.Clamp01(value);
            return clamped * clamped * (3f - 2f * clamped);
        }

        private static Color PressedCoverage(Color color, float radius, float feather)
        {
            // 收拢时两侧过渡可能相遇。按三角形面积修正峰值，避免细笔画反而变粗。
            if (radius < feather) color.a *= 2f * radius / (radius + feather);
            return color;
        }

        private void AddPressedArc(VertexHelper helper, Vector2 center, float start, float sweep,
            float fromRadius, float toRadius, Color color, float feather)
        {
            if (!HallMotionRuntimeGuards.IsFinite(center) || !HallMotionRuntimeGuards.IsFinite(start)
                || !HallMotionRuntimeGuards.IsFinite(sweep) || Mathf.Abs(sweep) < 0.0001f
                || !HallMotionRuntimeGuards.IsFinite(fromRadius) || !HallMotionRuntimeGuards.IsFinite(toRadius)) return;

            // 每层固定 27 个顶点。线芯和描边使用相同的角采样。
            const int steps = 12;
            UIVertex vertex = UIVertex.simpleVert;
            int origin = helper.currentVertCount;
            Color centerColor = PressedCoverage(color, (fromRadius + toRadius) * 0.5f, feather);
            AddCoverageVertex(helper, ref vertex, center, Vector2.zero, 0f, centerColor, 0f, 0.5f);
            for (int i = 0; i <= steps; i++)
            {
                float t = i / (float)steps;
                float angle = start + sweep * t;
                Vector2 normal = new Vector2(Mathf.Cos(angle), Mathf.Sin(angle));
                float radius = Mathf.Lerp(fromRadius, toRadius, t);
                Color innerColor = PressedCoverage(color, radius, feather);
                AddCoverageVertex(helper, ref vertex, center, normal, Mathf.Max(0f, radius - feather), innerColor, t, 0.5f);
                AddCoverageVertex(helper, ref vertex, center, normal, radius + feather, ClearAlpha(color), t, 1f);
                if (i == 0) continue;
                int prev = origin + 1 + (i - 1) * 2;
                helper.AddTriangle(origin, prev, prev + 2);
                helper.AddTriangle(prev, prev + 1, prev + 2);
                helper.AddTriangle(prev + 2, prev + 1, prev + 3);
            }
        }

        private float ScreenPixelInLocalUnits()
        {
            float canvasScale = canvas != null ? Mathf.Abs(canvas.scaleFactor) : 1f;
            float scaleInsideCanvas = 1f;
            if (canvas != null)
            {
                // Canvas root world scale is an implementation detail in Screen Space Camera
                // mode and must not be counted as UI pixel scaling. Convert one local Y unit to
                // Canvas space so only authored parent/press scaling remains. Scribble paths are
                // predominantly horizontal, therefore their AA feather lies on this Y axis.
                Vector3 canvasSpaceUnit = canvas.transform.InverseTransformVector(rectTransform.TransformVector(Vector3.up));
                if (HallMotionRuntimeGuards.IsFinite(canvasSpaceUnit))
                {
                    scaleInsideCanvas = Mathf.Max(0.0001f, canvasSpaceUnit.magnitude);
                }
            }
            float pixelsPerLocalUnit = Mathf.Max(0.0001f, canvasScale * scaleInsideCanvas);
            return 1f / pixelsPerLocalUnit;
        }

        private static void AddCoverageVertex(
            VertexHelper helper,
            ref UIVertex vertex,
            Vector2 point,
            Vector2 normal,
            float offset,
            Color color,
            float along,
            float across)
        {
            vertex.position = point + normal * offset;
            vertex.color = color;
            vertex.uv0 = new Vector4(along, across, 1f, 0f);
            helper.AddVert(vertex);
        }

        private static Color ClearAlpha(Color color)
        {
            color.a = 0f;
            return color;
        }

        private struct XorShift32
        {
            private uint value;

            public XorShift32(uint seed)
            {
                value = seed == 0 ? 0x6d2b79f5u : seed;
            }

            public double Next()
            {
                uint x = value;
                x ^= x << 13;
                x ^= x >> 17;
                x ^= x << 5;
                value = x;
                return value / 4294967296.0;
            }
        }

    }
}
