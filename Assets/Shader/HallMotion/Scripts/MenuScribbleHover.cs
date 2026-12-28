using System;
using System.Collections;
using TMPro;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace Miscalculation.HallMotion
{
    /// <summary>
    /// 可直接加在现有 uGUI Button 上的主菜单视觉状态适配器。
    ///
    /// 业务层仍然使用原 Button.onClick、Button.interactable 和 Navigation；本组件只负责：
    /// 1. 将鼠标悬停、键盘/手柄选择统一为同一套 Hover/Focus 反馈；
    /// 2. 驱动文字放大/固定投影、霓虹划线、黑白按下态和确认收束；
    /// 3. 用整段 TMP 渲染边界计算命中宽度和特效宽度，不读取具体字符，因此可复用于多语言。
    ///
    /// 接入时必须让 InteractionVisualRoot 成为 Button 的子级视觉根节点，绝不能指向
    /// Button 自身，否则按压缩放会改变真实射线命中框，造成边缘反复 Enter/Exit。
    /// </summary>
    [DisallowMultipleComponent]
    [RequireComponent(typeof(Button))]
    public sealed class MenuScribbleHover : MonoBehaviour,
        IPointerEnterHandler,
        IPointerExitHandler,
        IPointerDownHandler,
        IPointerUpHandler,
        IPointerClickHandler,
        ISelectHandler,
        IDeselectHandler,
        ISubmitHandler
    {
        // CoDesign 封面 1920×1080。黑影导出为 -2px 0 0 3px，青紫两层按原图取样。
        // 按钮的霓虹笔迹仍使用动效预设中的颜色。
        private static readonly Color32 HighlightCyan = new Color32(68, 242, 255, 255);
        private static readonly Color32 HighlightMagenta = new Color32(201, 45, 226, 255);
        private static readonly Vector2 CyanOffset = new Vector2(-10f, 1f);
        private static readonly Vector2 ShadowOffset = new Vector2(-2f, 0f);
        private const float ShadowSpreadPixels = 3f;

        [Header("State")]
        [Tooltip("现有业务 Button。留空时自动读取同物体上的 Button；不会替换或清空原有 onClick。")]
        [SerializeField] private Button button;
        [Tooltip("Standard 为普通按钮；Highlighted 为长期高亮类型，会保留青紫错位底光并偶发提示。它不是当前选中态。")]
        [SerializeField] private MenuButtonVariant variant = MenuButtonVariant.Standard;
        [Tooltip("悬停、按压、确认、命中留白与高亮提示的共享参数资产。所有主菜单按钮建议共用同一份。")]
        [SerializeField] private MenuInteractionSettings interactionSettings;
        [Tooltip("进入界面时立即画出霓虹线。只用于网页中类似“继续”的预先展示按钮；一般按钮保持关闭。")]
        [SerializeField] private bool drawOnStart;
        [Tooltip("减少动态效果：划线与过渡立即完成，并停止长期高亮的偶发提示。可由设置菜单调用 SetReducedMotion。")]
        [SerializeField] private bool reducedMotion;
        [Tooltip("每个按钮的随机盐值。相同帧创建多个按钮时用于避免得到相同的随机线；不影响业务逻辑。")]
        [SerializeField] private int seedSalt = 1997;

        [Header("Fixed hitbox")]
        [Tooltip("按常态 TMP 实际文字宽度 + 左右 hitPaddingX 自动设置 Button 宽度。父 LayoutGroup 若强制拉伸宽度，请关闭此项并由项目自行提供固定命中框。")]
        [SerializeField] private bool autoSizeHitboxToText = true;

        [Header("Visual references")]
        [Tooltip("按钮现有的 TextMeshProUGUI 文本。文字内容、字体和语言可以在运行时更换。")]
        [SerializeField] private TMP_Text label;
        [Tooltip("只负责悬停时放大文字的根节点。建议是 Label 外单独包的一层，不要与 InteractionVisualRoot 使用同一个 RectTransform。")]
        [SerializeField] private RectTransform labelVisualRoot;
        [Tooltip("负责按下/确认时整体缩放的独立子级视觉根节点。它应包含 Scribble 与 LabelVisualRoot，且绝不能是 Button 自己的 RectTransform。")]
        [SerializeField] private RectTransform interactionVisualRoot;
        [Tooltip("放在文字后方的 ProceduralNeonScribbleGraphic。该 Graphic 必须关闭 Raycast Target。")]
        [SerializeField] private ProceduralNeonScribbleGraphic scribble;
        [Tooltip("历史版本的禁用删除线引用。v1.0.11 起永久隐藏，仅为旧 Prefab 反序列化兼容保留。")]
        [SerializeField] private ProceduralDisabledSlashGraphic disabledSlash;
        [Tooltip("禁用时覆盖文字的美术切图。保持原图倾角，不参与射线检测。")]
        [SerializeField] private Image disabledStrike;

        [Header("Highlighted text echoes")]
        [Tooltip("Highlighted 类型缺少青紫文字回声时自动创建。正式 Prefab 也可手工创建后绑定下方两个字段。")]
        [SerializeField] private bool autoCreateHighlightEchoes = true;
        [Tooltip("Highlighted 常态的青色错位文字回声；可留空自动创建，不参与射线和布局。")]
        [SerializeField] private TMP_Text cyanEcho;
        [Tooltip("Highlighted 常态的紫色错位文字回声；可留空自动创建，不参与射线和布局。")]
        [SerializeField] private TMP_Text magentaEcho;
        [Tooltip("正文后方的黑色投影；可留空自动创建。它只复制整段 TMP，不读取字符或扩大命中框。")]
        [SerializeField] private TMP_Text shadowEcho;

        [Header("Events")]
        [Tooltip("每次真正生成一条新霓虹路径时触发，适合播放悬停短音；重复 Select/PointerEnter 不会重复触发。")]
        [SerializeField] private UnityEvent onScribbleDrawn;
        [Tooltip("确认反馈开始时触发，适合播放确认音或轻量逻辑。若回调会隐藏菜单/切场景，请改接 On Confirm Visual Completed。")]
        [SerializeField] private UnityEvent onConfirmed;
        [Tooltip("黑白线条收束和文字回弹完成后触发。需要完整看到确认动画的场景切换/面板跳转应接这里，并从 Button.onClick 移除同一条立即跳转回调。")]
        [SerializeField] private UnityEvent onConfirmVisualCompleted;

        private static MenuScribbleHover current;
        private System.Random random;
        private Vector3 labelBaseScale;
        private Vector3 visualBaseScale;
        private Vector2 labelVisualBasePosition;
        private Vector2 visualBasePosition;
        private Color labelBaseColor;
        private Color strikeBaseColor;
        private float labelBaseOutlineWidth;
        private Color32 labelBaseOutlineColor;
        private Material labelBaseSharedMaterial;
        private Material shadowMaterial;
        private Material magentaMaterial;
        private float hoverDilation;
        private int baseMaterialFontInstanceId;
        private float hoverVisualProgress;
        private float highlightPromptProgress;
        private bool warnedUnsupportedShadowMaterial;
        private bool pointerInside;
        private bool focused;
        private bool selectedByPointer;
        private bool confirming;
        private int? pressedPointerId;
        private bool previousInteractable;
        private float lastConfirmTime = -10f;
        private Coroutine hoverRoutine;
        private Coroutine pressRoutine;
        private Coroutine confirmRoutine;
        private Coroutine highlightRoutine;
        private Coroutine layoutRefreshRoutine;
        private bool hasStarted;
        private bool layoutRefreshRequested;
        private bool regeneratePathOnLayoutRefresh;
        private bool synchronizingTextAndLayout;
        private bool activateAfterInitialLayout;
        private bool warnedInvalidLabelLayout;
        private bool warnedInvalidTransformScale;
        private LayoutSignature lastLayoutSignature;
        private bool hasLayoutSignature;

        private struct LayoutSignature : IEquatable<LayoutSignature>
        {
            public string text;
            public int fontInstanceId;
            public float fontSize;
            public FontStyles fontStyle;
            public FontWeight fontWeight;
            public TextAlignmentOptions alignment;
            public float characterSpacing;
            public float wordSpacing;
            public float lineSpacing;
            public float paragraphSpacing;
            public TextOverflowModes overflowMode;
            public bool richText;
            public bool enableAutoSizing;
            public bool enableWordWrapping;
            public Vector4 margin;
            public Vector2 rectSize;

            public bool Equals(LayoutSignature other)
            {
                return string.Equals(text, other.text, StringComparison.Ordinal)
                    && fontInstanceId == other.fontInstanceId
                    && Approximately(fontSize, other.fontSize)
                    && fontStyle == other.fontStyle
                    && fontWeight == other.fontWeight
                    && alignment == other.alignment
                    && Approximately(characterSpacing, other.characterSpacing)
                    && Approximately(wordSpacing, other.wordSpacing)
                    && Approximately(lineSpacing, other.lineSpacing)
                    && Approximately(paragraphSpacing, other.paragraphSpacing)
                    && overflowMode == other.overflowMode
                    && richText == other.richText
                    && enableAutoSizing == other.enableAutoSizing
                    && enableWordWrapping == other.enableWordWrapping
                    && Approximately(margin, other.margin)
                    && Approximately(rectSize, other.rectSize);
            }

            private static bool Approximately(float a, float b)
            {
                return Mathf.Abs(a - b) <= 0.001f;
            }

            private static bool Approximately(Vector2 a, Vector2 b)
            {
                return Approximately(a.x, b.x) && Approximately(a.y, b.y);
            }

            private static bool Approximately(Vector4 a, Vector4 b)
            {
                return Approximately(a.x, b.x)
                    && Approximately(a.y, b.y)
                    && Approximately(a.z, b.z)
                    && Approximately(a.w, b.w);
            }
        }

        /// <summary>确认收束动画当前是否正在播放，可供项目输入门或页面状态机查询。</summary>
        public bool IsConfirming => confirming;

        /// <summary>当前确认视觉时长；项目若不用完成事件，也可用它作为页面跳转的最短延迟。</summary>
        public float ConfirmVisualDurationSeconds => Settings.confirmDurationSeconds;

        /// <summary>只读接入信息，供示例场景、校验器和项目侧诊断使用。</summary>
        public Button TargetButton => button;
        public TMP_Text Label => label;
        public RectTransform LabelVisualRoot => labelVisualRoot;
        public RectTransform InteractionVisualRoot => interactionVisualRoot;
        public ProceduralNeonScribbleGraphic Scribble => scribble;
        public TMP_Text HoverShadow => shadowEcho;
        // Legacy read-only access lets old diagnostics confirm the object is inactive.
        public ProceduralDisabledSlashGraphic DisabledSlash => disabledSlash;
        public bool AutoSizesHitboxToText => autoSizeHitboxToText;

        private MenuInteractionSettings Settings
        {
            get
            {
                if (interactionSettings == null)
                {
                    interactionSettings = ScriptableObject.CreateInstance<MenuInteractionSettings>();
                    interactionSettings.hideFlags = HideFlags.DontSave;
                }
                return interactionSettings;
            }
        }

        private void Awake()
        {
            // 这些自动查找只用于降低批量接入成本；正式 Prefab 仍建议显式绑定，避免层级改动后找错对象。
            if (button == null) button = GetComponent<Button>();
            if (label == null) label = GetComponentInChildren<TMP_Text>(true);
            if (labelVisualRoot == null && label != null) labelVisualRoot = label.rectTransform;
            if (interactionVisualRoot == null && label != null)
            {
                RectTransform labelParent = label.rectTransform.parent as RectTransform;
                interactionVisualRoot = labelParent != null && labelParent != transform ? labelParent : null;
            }
            if (interactionVisualRoot == transform)
            {
                interactionVisualRoot = null;
                Debug.LogWarning("InteractionVisualRoot must be a child of the Button so hover visuals cannot change its raycast hitbox.", this);
            }
            EnsureFixedHitTarget();

            random = new System.Random(unchecked(Environment.TickCount * 397) ^ seedSalt ^ GetInstanceID());
            if (disabledStrike != null) strikeBaseColor = disabledStrike.color;
            labelBaseScale = labelVisualRoot != null ? labelVisualRoot.localScale : Vector3.one;
            visualBaseScale = interactionVisualRoot != null ? interactionVisualRoot.localScale : Vector3.one;
            labelVisualBasePosition = labelVisualRoot != null ? labelVisualRoot.anchoredPosition : Vector2.zero;
            visualBasePosition = interactionVisualRoot != null ? interactionVisualRoot.anchoredPosition : Vector2.zero;
            if (label != null)
            {
                labelBaseColor = label.color;
                labelBaseOutlineWidth = label.outlineWidth;
                labelBaseOutlineColor = label.outlineColor;
                labelBaseSharedMaterial = label.fontSharedMaterial;
                baseMaterialFontInstanceId = label.font != null ? label.font.GetInstanceID() : 0;
            }

            EnsureTextShadow();

            if (variant == MenuButtonVariant.Highlighted && autoCreateHighlightEchoes)
            {
                EnsureHighlightEchoes();
            }
            SyncEchoAppearance();

            // v1.0.11 removes the disabled strike. Existing scenes may still deserialize the
            // historical object; deactivate it instead of destroying user-authored hierarchy.
            if (disabledSlash != null)
            {
                disabledSlash.SetDisabledVisible(false);
                disabledSlash.gameObject.SetActive(false);
            }

            previousInteractable = button == null || button.interactable;
            ApplyInteractable(previousInteractable);
            TMPro_EventManager.TEXT_CHANGED_EVENT.Add(OnTextChanged);
            lastLayoutSignature = CaptureLayoutSignature();
            hasLayoutSignature = label != null;
        }

        private void Start()
        {
            hasStarted = true;
            StartHighlightPromptLoopIfNeeded();
            activateAfterInitialLayout = drawOnStart && previousInteractable;
            RequestLayoutRefresh(true);
        }

        private void Update()
        {
            bool interactable = button == null || button.interactable;
            if (interactable != previousInteractable)
            {
                previousInteractable = interactable;
                ApplyInteractable(interactable);
            }
        }

        private void OnDestroy()
        {
            TMPro_EventManager.TEXT_CHANGED_EVENT.Remove(OnTextChanged);
            ReleaseShadowMaterials();
        }

        private void OnDisable()
        {
            if (current == this) current = null;
            pressedPointerId = null;
            StopAllCoroutines();
            hoverRoutine = null;
            pressRoutine = null;
            confirmRoutine = null;
            highlightRoutine = null;
            layoutRefreshRoutine = null;
            layoutRefreshRequested = false;
            regeneratePathOnLayoutRefresh = false;
            synchronizingTextAndLayout = false;
            activateAfterInitialLayout = false;
            pointerInside = false;
            focused = false;
            selectedByPointer = false;
            confirming = false;
            RestoreBaseVisuals();
            scribble?.Hide(0f);
        }

        private void OnEnable()
        {
            // Start 只会执行一次；菜单面板关闭后重新打开时，需要重新恢复长期高亮提示循环。
            if (!hasStarted) return;
            previousInteractable = button == null || button.interactable;
            ApplyInteractable(previousInteractable);
            RequestLayoutRefresh(true);
            StartHighlightPromptLoopIfNeeded();
        }

        /// <summary>只切换常驻提示，不触发选中、划线或点击。</summary>
        public void SetHighlighted(bool highlighted)
        {
            var next = highlighted ? MenuButtonVariant.Highlighted : MenuButtonVariant.Standard;
            if (variant == next) return;
            variant = next;
            if (highlighted && autoCreateHighlightEchoes)
            {
                EnsureHighlightEchoes();
                SyncEchoAppearance();
            }
            if (highlightRoutine != null) StopCoroutine(highlightRoutine);
            highlightRoutine = null;
            highlightPromptProgress = 0f;
            SetEchoesVisible(highlighted && previousInteractable);
            ApplyEchoAndShadowPositions();
            if (hasStarted) StartHighlightPromptLoopIfNeeded();
        }

        // 收笔完成事件负责跳转。在此之前，跨行悬停和重复提交不能打断当前按钮。
        private bool PendingNavigation => confirming && onConfirmVisualCompleted != null
            && onConfirmVisualCompleted.GetPersistentEventCount() > 0;

        private bool CanBeginInteraction => isActiveAndEnabled && previousInteractable && !confirming
            && button != null && button.isActiveAndEnabled && button.IsInteractable()
            && (current == null || !current.PendingNavigation);

        private void OnApplicationFocus(bool focusedWindow)
        {
            if (!focusedWindow && pressedPointerId.HasValue)
            {
                pressedPointerId = null;
                if (!confirming) ForceInactiveImmediately();
            }
        }

        public void OnPointerEnter(PointerEventData eventData)
        {
            if (!CanBeginInteraction) return;
            pointerInside = true;
            if (EventSystem.current != null && EventSystem.current.currentSelectedGameObject != gameObject)
            {
                selectedByPointer = true;
                EventSystem.current.SetSelectedGameObject(gameObject, eventData);
            }
            else
            {
                Activate();
            }
        }

        public void OnPointerExit(PointerEventData eventData)
        {
            pointerInside = false;
            // uGUI 也会向禁用按钮派发移出事件。普通回位动画会把置灰文字恢复为全亮。
            if (!isActiveAndEnabled || !previousInteractable) return;
            if (!confirming) AnimatePress(false);
            if (selectedByPointer && EventSystem.current != null && EventSystem.current.currentSelectedGameObject == gameObject)
            {
                selectedByPointer = false;
                EventSystem.current.SetSelectedGameObject(null, eventData);
                focused = false;
            }
            if (!focused && !confirming)
            {
                Deactivate();
            }
        }

        public void OnSelect(BaseEventData eventData)
        {
            if (!CanBeginInteraction) return;
            focused = true;
            Activate();
        }

        public void OnDeselect(BaseEventData eventData)
        {
            pressedPointerId = null;
            focused = false;
            selectedByPointer = false;
            if (isActiveAndEnabled && previousInteractable && !pointerInside && !confirming)
            {
                Deactivate();
            }
        }

        public void OnPointerDown(PointerEventData eventData)
        {
            if (eventData.button != PointerEventData.InputButton.Left) return;
            pressedPointerId = null;
            if (!CanBeginInteraction) return;
            pressedPointerId = eventData.pointerId;
            if (current != this) Activate();
            Press();
        }

        public void OnPointerUp(PointerEventData eventData)
        {
            if (!isActiveAndEnabled || !previousInteractable || confirming || eventData.button != PointerEventData.InputButton.Left) return;
            AnimatePress(false);
            StartCoroutine(RestorePaletteIfClickDidNotArrive());
        }

        public void OnPointerClick(PointerEventData eventData)
        {
            // uGUI 在同帧先发 Up 再发 Click。只消费本按钮接受过、期间未失焦的按下。
            if (eventData.button != PointerEventData.InputButton.Left || pressedPointerId != eventData.pointerId) return;
            pressedPointerId = null;
            if (current == this && CanBeginInteraction)
            {
                Confirm();
            }
        }

        public void OnSubmit(BaseEventData eventData)
        {
            if (CanBeginInteraction)
            {
                StartCoroutine(SubmitSequence());
            }
        }

        public void SetReducedMotion(bool value)
        {
            reducedMotion = value;
        }

        /// <summary>
        /// 文字、字体、字号、本地化语言或布局在运行时变化后调用。
        /// TMP 文本变化事件也会自动刷新，但项目若同帧替换字体和布局，建议在布局完成后的下一帧显式调用一次。
        /// </summary>
        public void RefreshVisualState()
        {
            RequestLayoutRefresh(true);
        }

        public void Activate()
        {
            if (!isActiveAndEnabled || !previousInteractable || scribble == null)
            {
                return;
            }

            // 全菜单同一时间只保留一个可见 Scribble，避免多个按钮同时发光和叠加透明过绘。
            if (current != null && current != this)
            {
                current.ForceInactive();
            }

            if (current == this && scribble.HasVisiblePath)
            {
                AnimateHover(true);
                return;
            }

            current = this;
            uint seed = ((uint)random.Next(1, int.MaxValue) << 1) ^ (uint)random.Next(1, int.MaxValue);
            scribble.BeginDraw(seed, reducedMotion);
            AnimateHover(true);
            onScribbleDrawn?.Invoke();
        }

        private void EnsureFixedHitTarget()
        {
            if (button == null) return;
            // 射线只落在 Button 根节点的 Graphic。霓虹、文字、墨点、删除线都不能扩大命中区域。
            Graphic fixedTarget = GetComponent<Graphic>();
            if (fixedTarget == null)
            {
                Image transparentHitImage = gameObject.AddComponent<Image>();
                transparentHitImage.color = Color.clear;
                fixedTarget = transparentHitImage;
            }
            fixedTarget.raycastTarget = true;
            button.targetGraphic = fixedTarget;
            if (label != null && label != fixedTarget)
            {
                label.raycastTarget = false;
            }
        }

        private void RequestLayoutRefresh(bool regenerateCurrentPath)
        {
            layoutRefreshRequested = true;
            regeneratePathOnLayoutRefresh |= regenerateCurrentPath;
            if (!isActiveAndEnabled || layoutRefreshRoutine != null)
            {
                return;
            }

            layoutRefreshRoutine = StartCoroutine(DeferredLayoutRefresh());
        }

        private IEnumerator DeferredLayoutRefresh()
        {
            // TMP 的 TEXT_CHANGED_EVENT 可能在 Canvas rebuild 调用栈内触发。至少推迟一帧，
            // 并等待布局/图形重建结束后再 ForceMeshUpdate 或 SetVerticesDirty。
            yield return null;
            while (CanvasUpdateRegistry.IsRebuildingLayout() || CanvasUpdateRegistry.IsRebuildingGraphics())
            {
                yield return null;
            }

            bool regenerateCurrentPath = regeneratePathOnLayoutRefresh;
            layoutRefreshRequested = false;
            regeneratePathOnLayoutRefresh = false;
            layoutRefreshRoutine = null;
            SynchronizeTextAndLayout(regenerateCurrentPath);

            if (activateAfterInitialLayout)
            {
                activateAfterInitialLayout = false;
                if (previousInteractable)
                {
                    Activate();
                }
            }

            // 刷新期间若外部又改变了真实布局属性，继续安排下一帧；同帧重复事件仍只执行一次。
            if (layoutRefreshRequested && isActiveAndEnabled && layoutRefreshRoutine == null)
            {
                layoutRefreshRoutine = StartCoroutine(DeferredLayoutRefresh());
            }
        }

        private void SynchronizeTextAndLayout(bool regenerateCurrentPath)
        {
            if (synchronizingTextAndLayout)
            {
                return;
            }

            synchronizingTextAndLayout = true;
            try
            {
                EnsureTextShadow();
                SyncEchoAppearance();
                ApplyFixedHitboxSize();
                scribble?.RefreshLayoutImmediately(regenerateCurrentPath);
                previousInteractable = button == null || button.interactable;
                ApplyInteractable(previousInteractable);
                lastLayoutSignature = CaptureLayoutSignature();
                hasLayoutSignature = label != null;
            }
            finally
            {
                synchronizingTextAndLayout = false;
            }
        }

        private LayoutSignature CaptureLayoutSignature()
        {
            if (label == null)
            {
                return default;
            }

            return new LayoutSignature
            {
                text = label.text,
                fontInstanceId = label.font != null ? label.font.GetInstanceID() : 0,
                fontSize = label.fontSize,
                fontStyle = label.fontStyle,
                fontWeight = label.fontWeight,
                alignment = label.alignment,
                characterSpacing = label.characterSpacing,
                wordSpacing = label.wordSpacing,
                lineSpacing = label.lineSpacing,
                paragraphSpacing = label.paragraphSpacing,
                overflowMode = label.overflowMode,
                richText = label.richText,
                enableAutoSizing = label.enableAutoSizing,
                enableWordWrapping = label.enableWordWrapping,
                margin = label.margin,
                rectSize = label.rectTransform.rect.size
            };
        }

        private void ApplyFixedHitboxSize()
        {
            if (!autoSizeHitboxToText || label == null) return;
            RectTransform buttonRect = transform as RectTransform;
            if (buttonRect == null) return;

            // 空文本通常发生在业务本地化尚未赋值的初始化窗口。此时保留 Prefab 已创作的
            // Button 尺寸，不能把真实命中框缩成 1px + padding。
            if (string.IsNullOrEmpty(label.text))
            {
                if (!warnedInvalidLabelLayout)
                {
                    warnedInvalidLabelLayout = true;
                    Debug.LogWarning("Menu label is empty. The authored Button hitbox is preserved until valid text is assigned.", this);
                }
                return;
            }

            if (!HallMotionRuntimeGuards.HasUsableScale(buttonRect)
                || !HallMotionRuntimeGuards.HasUsableScale(label.rectTransform))
            {
                if (!warnedInvalidTransformScale)
                {
                    warnedInvalidTransformScale = true;
                    Debug.LogError("Menu Button or TMP hierarchy has zero/non-finite scale. Layout refresh was skipped; restore Canvas and visual roots to a valid scale (normally 1,1,1).", this);
                }
                return;
            }

            label.ForceMeshUpdate();
            // 读取常态文字的整体渲染边界，而不是悬停放大后的视觉根；这样 Hover 不会改变命中框。
            Bounds textBounds = label.textBounds;
            if (!HallMotionRuntimeGuards.IsFinite(textBounds) || textBounds.size.x <= 0.01f)
            {
                if (!warnedInvalidLabelLayout)
                {
                    warnedInvalidLabelLayout = true;
                    Debug.LogWarning("TMP produced empty or non-finite text bounds. The authored Button hitbox is preserved.", this);
                }
                return;
            }

            Vector3 textCenterBefore = label.rectTransform.TransformPoint(textBounds.center);
            float desiredWidth = Mathf.Max(1f, textBounds.size.x + Settings.hitPaddingX * 2f);
            if (!HallMotionRuntimeGuards.IsFinite(textCenterBefore) || !HallMotionRuntimeGuards.IsFinite(desiredWidth))
            {
                if (!warnedInvalidLabelLayout)
                {
                    warnedInvalidLabelLayout = true;
                    Debug.LogWarning("Menu text layout produced non-finite coordinates. The authored Button hitbox is preserved.", this);
                }
                return;
            }

            warnedInvalidLabelLayout = false;
            warnedInvalidTransformScale = false;
            LayoutElement layoutElement = GetComponent<LayoutElement>();
            if (layoutElement != null && !layoutElement.ignoreLayout)
            {
                layoutElement.minWidth = desiredWidth;
                layoutElement.preferredWidth = desiredWidth;
                layoutElement.flexibleWidth = 0f;
            }
            buttonRect.SetSizeWithCurrentAnchors(RectTransform.Axis.Horizontal, desiredWidth);
            label.ForceMeshUpdate();
            Bounds boundsAfter = label.textBounds;
            if (HallMotionRuntimeGuards.IsFinite(boundsAfter))
            {
                Vector3 textCenterAfter = label.rectTransform.TransformPoint(boundsAfter.center);
                if (HallMotionRuntimeGuards.IsFinite(textCenterAfter))
                {
                    buttonRect.position += textCenterBefore - textCenterAfter;
                }
            }
        }

        private void Press()
        {
            scribble?.SetMonochrome(true);
            AnimatePress(true);
        }

        private void Confirm()
        {
            if (!previousInteractable || Time.unscaledTime - lastConfirmTime < 0.08f)
            {
                return;
            }

            lastConfirmTime = Time.unscaledTime;
            if (pressRoutine != null) StopCoroutine(pressRoutine);
            pressRoutine = null;
            if (confirmRoutine != null) StopCoroutine(confirmRoutine);
            confirmRoutine = StartCoroutine(ConfirmSequence());
            onConfirmed?.Invoke();
        }

        private void Deactivate()
        {
            if (current == this) current = null;
            AnimateHover(false);
            scribble?.SetMonochrome(false);
            scribble?.Hide(reducedMotion ? 0f : Settings.hoverExitSeconds);
        }

        private void ForceInactive()
        {
            pressedPointerId = null;
            confirming = false;
            if (confirmRoutine != null) StopCoroutine(confirmRoutine);
            AnimatePress(false);
            AnimateHover(false);
            scribble?.SetMonochrome(false);
            scribble?.Hide(reducedMotion ? 0f : Settings.hoverExitSeconds);
        }

        private void ForceInactiveImmediately()
        {
            pressedPointerId = null;
            // Disabling a Button is a state change, not a hover-exit animation. A running hover
            // tween would otherwise write the normal label colour back after ApplyInteractable
            // dims it, and could leave stale pressed/confirm visuals behind the disabled slash.
            if (current == this) current = null;
            confirming = false;
            if (hoverRoutine != null) StopCoroutine(hoverRoutine);
            if (pressRoutine != null) StopCoroutine(pressRoutine);
            if (confirmRoutine != null) StopCoroutine(confirmRoutine);
            hoverRoutine = null;
            pressRoutine = null;
            confirmRoutine = null;
            scribble?.SetMonochrome(false);
            scribble?.Hide(0f);
            RestoreBaseVisuals();
        }

        private void AnimateHover(bool active)
        {
            if (hoverRoutine != null) StopCoroutine(hoverRoutine);
            hoverRoutine = StartCoroutine(HoverTween(active));
        }

        private IEnumerator HoverTween(bool active)
        {
            float duration = reducedMotion ? 0f : (active ? Settings.hoverEnterSeconds : Settings.hoverExitSeconds);
            Vector3 fromScale = labelVisualRoot != null ? labelVisualRoot.localScale : labelBaseScale;
            Vector3 toScale = labelBaseScale * (active ? Settings.hoverTextScale : 1f);
            Vector2 fromVisualPosition = interactionVisualRoot != null ? interactionVisualRoot.anchoredPosition : visualBasePosition;
            Vector2 toVisualPosition = visualBasePosition + (active ? new Vector2(18f, 0f) : Vector2.zero);
            // 菜单倾角由 Prefab 的视觉层固定，悬停只改变位移、大小和颜色。
            Color fromColor = label != null ? label.color : labelBaseColor;
            Color toColor = active ? Color.white : labelBaseColor;
            float fromHoverProgress = hoverVisualProgress;
            float toHoverProgress = active ? 1f : 0f;
            float elapsed = 0f;
            do
            {
                float t = duration <= 0f ? 1f : Mathf.Clamp01(elapsed / duration);
                float eased = 1f - Mathf.Pow(1f - t, 3f);
                ApplyLabelScale(Vector3.LerpUnclamped(fromScale, toScale, eased));
                hoverVisualProgress = Mathf.LerpUnclamped(fromHoverProgress, toHoverProgress, eased);
                if (interactionVisualRoot != null)
                {
                    interactionVisualRoot.anchoredPosition = Vector2.LerpUnclamped(fromVisualPosition, toVisualPosition, eased);
                }
                if (label != null)
                {
                    label.color = Color.LerpUnclamped(fromColor, toColor, eased);
                }
                ApplyEchoAndShadowPositions();
                elapsed += Time.unscaledDeltaTime;
                yield return null;
            }
            while (elapsed < duration);
            ApplyLabelScale(toScale);
            hoverVisualProgress = toHoverProgress;
            if (interactionVisualRoot != null)
            {
                interactionVisualRoot.anchoredPosition = toVisualPosition;
            }
            if (label != null)
            {
                label.color = toColor;
            }
            ApplyEchoAndShadowPositions();
            hoverRoutine = null;
        }

        private void AnimatePress(bool active)
        {
            if (interactionVisualRoot == null) return;
            if (pressRoutine != null) StopCoroutine(pressRoutine);
            pressRoutine = StartCoroutine(PressTween(active));
        }

        private IEnumerator PressTween(bool active)
        {
            float duration = reducedMotion ? 0f : (active ? 0.055f : 0.09f);
            Vector3 from = interactionVisualRoot.localScale;
            Vector3 to = visualBaseScale * (active ? Settings.pressScale : 1f);
            float elapsed = 0f;
            do
            {
                float t = duration <= 0f ? 1f : Mathf.Clamp01(elapsed / duration);
                float eased = 1f - Mathf.Pow(1f - t, 3f);
                interactionVisualRoot.localScale = Vector3.LerpUnclamped(from, to, eased);
                elapsed += Time.unscaledDeltaTime;
                yield return null;
            }
            while (elapsed < duration);
            interactionVisualRoot.localScale = to;
            pressRoutine = null;
        }

        private IEnumerator ConfirmSequence()
        {
            confirming = true;
            scribble?.SetCollapseProgress(0f);
            float duration = reducedMotion ? 0f : Settings.confirmDurationSeconds;
            float elapsed = 0f;
            while (elapsed < duration || duration <= 0f)
            {
                float t = duration <= 0f ? 1f : Mathf.Clamp01(elapsed / duration);
                float pop = t < 0.48f
                    ? Mathf.Lerp(Settings.pressScale, 1.035f, t / 0.48f)
                    : Mathf.Lerp(1.035f, 1f, (t - 0.48f) / 0.52f);
                if (interactionVisualRoot != null)
                {
                    interactionVisualRoot.localScale = visualBaseScale * pop;
                }
                float collapse = 1f - Mathf.Pow(1f - t, 2.4f);
                scribble?.SetCollapseProgress(collapse);
                if (duration <= 0f) break;
                elapsed += Time.unscaledDeltaTime;
                yield return null;
            }

            if (interactionVisualRoot != null) interactionVisualRoot.localScale = visualBaseScale;
            scribble?.ClearCollapse();
            confirming = false;
            if (!pointerInside && !focused)
            {
                Deactivate();
            }
            confirmRoutine = null;
            onConfirmVisualCompleted?.Invoke();
        }

        private IEnumerator SubmitSequence()
        {
            pressedPointerId = null;
            Activate();
            Press();
            confirming = true;
            if (!reducedMotion) yield return new WaitForSecondsRealtime(0.055f);
            if (!confirming || current != this) yield break;
            confirming = false;
            if (CanBeginInteraction) Confirm();
            else ForceInactiveImmediately();
        }

        private IEnumerator RestorePaletteIfClickDidNotArrive()
        {
            float releaseTime = Time.unscaledTime;
            yield return null;
            if (!confirming && lastConfirmTime < releaseTime)
            {
                scribble?.SetMonochrome(false);
            }
        }

        private void ApplyInteractable(bool interactable)
        {
            if (!interactable)
            {
                pointerInside = false;
                focused = false;
                selectedByPointer = false;
                ForceInactiveImmediately();
            }

            // 每次都从原色计算，避免重复刷新或重新打开菜单时叠乘透明度。
            float intensity = interactable ? 1f : 0.28f;
            Color tint = new Color(1f, 1f, 1f, intensity);
            if (disabledStrike != null)
            {
                // 划线在文字上方，直接着灰并保留切图的透明度，避免交叉处叠白。
                disabledStrike.color = strikeBaseColor * new Color(intensity, intensity, intensity, 1f);
                disabledStrike.enabled = !interactable;
            }
            if (disabledSlash != null)
            {
                disabledSlash.SetDisabledVisible(false);
                if (disabledSlash.gameObject.activeSelf) disabledSlash.gameObject.SetActive(false);
            }
            if (label != null)
            {
                label.color = labelBaseColor * tint;
            }
            if (shadowEcho != null)
            {
                shadowEcho.color = Color.black * tint;
            }
            SetEchoesVisible(interactable && variant == MenuButtonVariant.Highlighted);
            ApplyEchoAndShadowPositions();
        }

        private IEnumerator HighlightPromptLoop()
        {
            while (true)
            {
                float delay = Mathf.Lerp(Settings.highlightPromptMinSeconds, Settings.highlightPromptMaxSeconds, (float)random.NextDouble());
                yield return new WaitForSecondsRealtime(delay);
                if (!previousInteractable || pointerInside || focused || confirming || reducedMotion)
                {
                    continue;
                }

                float duration = Settings.highlightPromptDurationSeconds;
                float elapsed = 0f;
                while (elapsed < duration)
                {
                    if (pointerInside || focused || confirming)
                    {
                        break;
                    }
                    float t = Mathf.Clamp01(elapsed / duration);
                    float pulse = Mathf.Sin(t * Mathf.PI);
                    highlightPromptProgress = pulse;
                    ApplyEchoAndShadowPositions();
                    elapsed += Time.unscaledDeltaTime;
                    yield return null;
                }
                highlightPromptProgress = 0f;
                ApplyEchoAndShadowPositions();
            }
        }

        private void StartHighlightPromptLoopIfNeeded()
        {
            if (variant != MenuButtonVariant.Highlighted || highlightRoutine != null || !isActiveAndEnabled)
            {
                return;
            }
            highlightRoutine = StartCoroutine(HighlightPromptLoop());
        }

        private void RestoreBaseVisuals()
        {
            if (labelVisualRoot != null) labelVisualRoot.localScale = labelBaseScale;
            if (interactionVisualRoot != null)
            {
                interactionVisualRoot.localScale = visualBaseScale;
                interactionVisualRoot.anchoredPosition = visualBasePosition;
            }
            hoverVisualProgress = 0f;
            highlightPromptProgress = 0f;
            if (label != null)
            {
                label.color = labelBaseColor;
                label.outlineWidth = labelBaseOutlineWidth;
                label.outlineColor = labelBaseOutlineColor;
            }
            ApplyEchoAndShadowPositions();
        }

        private void RefreshBaseFontMaterial()
        {
            if (label == null) return;
            int currentFontId = label.font != null ? label.font.GetInstanceID() : 0;
            if (labelBaseSharedMaterial != null && baseMaterialFontInstanceId == currentFontId
                && labelBaseSharedMaterial == label.fontSharedMaterial)
            {
                return;
            }
            ReleaseShadowMaterials();
            labelBaseSharedMaterial = label.fontSharedMaterial != null
                ? label.fontSharedMaterial
                : label.font != null ? label.font.material : null;
            baseMaterialFontInstanceId = currentFontId;
        }

        private void ReleaseShadowMaterials()
        {
            if (shadowMaterial != null) Destroy(shadowMaterial);
            if (magentaMaterial != null) Destroy(magentaMaterial);
            shadowMaterial = magentaMaterial = null;
        }

        // 同色实心扩边用 TMP 自带的 FaceDilate，不动正文或共享字体材质。
        // SDF 的有效距离为 (GradientScale - 1) 个图集像素，再按字号和悬停缩放换算。
        private float ShadowDilation(float textScale)
        {
            if (label.font == null || labelBaseSharedMaterial == null) return 0f;
            if (!labelBaseSharedMaterial.HasProperty(ShaderUtilities.ID_FaceDilate)
                || !labelBaseSharedMaterial.HasProperty(ShaderUtilities.ID_GradientScale))
            {
                if (!warnedUnsupportedShadowMaterial)
                {
                    warnedUnsupportedShadowMaterial = true;
                    Debug.LogWarning("Menu shadow spread requires a TMP distance field font.", this);
                }
                return 0f;
            }
            var face = label.font.faceInfo;
            float range = labelBaseSharedMaterial.GetFloat(ShaderUtilities.ID_GradientScale) - 1f;
            float pixels = range * label.fontSize * face.scale * textScale / Mathf.Max(1f, face.pointSize);
            return pixels > 0f ? Mathf.Clamp01(ShadowSpreadPixels / pixels) : 0f;
        }

        private void PrepareShadow(TMP_Text echo, ref Material material, float dilation)
        {
            if (echo == null || dilation <= 0f) return;
            if (material == null)
            {
                material = new Material(labelBaseSharedMaterial) { hideFlags = HideFlags.DontSave };
            }
            material.SetFloat(ShaderUtilities.ID_FaceDilate, dilation);
            echo.fontSharedMaterial = material;
            // 按最大外扩预留网格，悬停补间仅写材质参数，避免逐帧重算 TMP 布局。
            echo.UpdateMeshPadding();
            echo.SetVerticesDirty();
        }

        private void EnsureTextShadow()
        {
            if (label == null) return;
            if (shadowEcho == null)
            {
                shadowEcho = CreateEcho("MenuTextShadow", Color.black);
            }
            if (shadowEcho != null)
            {
                shadowEcho.transform.SetSiblingIndex(0);
            }
        }

        private void EnsureHighlightEchoes()
        {
            if (label == null) return;
            if (cyanEcho == null) cyanEcho = CreateEcho("HighlightEcho_Cyan", HighlightCyan);
            if (magentaEcho == null) magentaEcho = CreateEcho("HighlightEcho_Magenta", HighlightMagenta);
        }

        private TMP_Text CreateEcho(string objectName, Color echoColor)
        {
            GameObject echoObject = new GameObject(objectName, typeof(RectTransform), typeof(CanvasRenderer), typeof(TextMeshProUGUI), typeof(LayoutElement));
            echoObject.transform.SetParent(label.transform.parent, false);
            echoObject.transform.SetSiblingIndex(Mathf.Max(0, label.transform.GetSiblingIndex()));
            LayoutElement layout = echoObject.GetComponent<LayoutElement>();
            layout.ignoreLayout = true;
            TextMeshProUGUI echo = echoObject.GetComponent<TextMeshProUGUI>();
            echo.raycastTarget = false;
            echo.color = echoColor;
            return echo;
        }

        private void SyncEchoAppearance()
        {
            if (label == null) return;
            RefreshBaseFontMaterial();
            CopyLabelToEcho(shadowEcho, Color.black, shadowMaterial);
            CopyLabelToEcho(cyanEcho, HighlightCyan);
            CopyLabelToEcho(magentaEcho, HighlightMagenta, magentaMaterial);
            hoverDilation = ShadowDilation(Settings.hoverTextScale);
            PrepareShadow(shadowEcho, ref shadowMaterial, hoverDilation);
            if (magentaEcho != null) PrepareShadow(magentaEcho, ref magentaMaterial, ShadowDilation(1f));
        }

        private void CopyLabelToEcho(TMP_Text echo, Color echoColor, Material material = null)
        {
            if (echo == null) return;
            echo.text = label.text;
            echo.font = label.font;
            echo.fontSharedMaterial = material != null ? material : labelBaseSharedMaterial;
            echo.enableWordWrapping = label.enableWordWrapping;
            echo.margin = label.margin;
            echo.fontSize = label.fontSize;
            echo.fontStyle = label.fontStyle;
            echo.fontWeight = label.fontWeight;
            echo.alignment = label.alignment;
            echo.characterSpacing = label.characterSpacing;
            echo.wordSpacing = label.wordSpacing;
            echo.lineSpacing = label.lineSpacing;
            echo.paragraphSpacing = label.paragraphSpacing;
            echo.overflowMode = label.overflowMode;
            echo.richText = label.richText;
            // 黑影透明度始终随禁用状态，切换高亮或刷新排版不能覆盖它。
            if (echo != shadowEcho) echo.color = echoColor;
            RectTransform source = label.rectTransform;
            RectTransform target = echo.rectTransform;
            target.anchorMin = source.anchorMin;
            target.anchorMax = source.anchorMax;
            target.pivot = source.pivot;
            target.sizeDelta = source.sizeDelta;
            target.anchoredPosition = source.anchoredPosition;
            target.localRotation = source.localRotation;
            target.localScale = source.localScale;
        }

        private void ApplyLabelScale(Vector3 scale)
        {
            if (labelVisualRoot != null) labelVisualRoot.localScale = scale;
            if (shadowEcho != null && (labelVisualRoot == null || !shadowEcho.transform.IsChildOf(labelVisualRoot)))
            {
                shadowEcho.rectTransform.localScale = scale;
            }
            if (cyanEcho != null && (labelVisualRoot == null || !cyanEcho.transform.IsChildOf(labelVisualRoot)))
            {
                cyanEcho.rectTransform.localScale = scale;
            }
            if (magentaEcho != null && (labelVisualRoot == null || !magentaEcho.transform.IsChildOf(labelVisualRoot)))
            {
                magentaEcho.rectTransform.localScale = scale;
            }
        }

        private void ApplyEchoAndShadowPositions()
        {
            if (label == null) return;
            Vector2 basePosition = labelVisualRoot == label.rectTransform
                ? labelVisualBasePosition
                : label.rectTransform.anchoredPosition;
            // 让投影沿画布水平方向偏移，抵消固定倾角和悬停放大。按下时仍与整组一起缩放。
            Quaternion toLocal = Quaternion.Inverse(label.rectTransform.parent.rotation) * transform.rotation;
            float scale = labelVisualRoot != null && labelVisualRoot != label.rectTransform
                ? Mathf.Lerp(1f, Settings.hoverTextScale, hoverVisualProgress) : 1f;
            Vector2 localShadow = (Vector2)(toLocal * ShadowOffset) / scale;
            bool highlighted = variant == MenuButtonVariant.Highlighted && previousInteractable;
            if (highlighted)
            {
                float prompt = Settings.highlightPromptOffset * highlightPromptProgress;
                float alpha = 1f - hoverVisualProgress;
                if (cyanEcho != null)
                {
                    Vector2 cyan = CyanOffset + Vector2.left * prompt;
                    cyanEcho.rectTransform.anchoredPosition = basePosition + (Vector2)(toLocal * cyan) / scale;
                    cyanEcho.canvasRenderer.SetAlpha(alpha);
                }
                if (magentaEcho != null)
                {
                    Vector2 magenta = ShadowOffset + Vector2.right * prompt;
                    magentaEcho.rectTransform.anchoredPosition = basePosition + (Vector2)(toLocal * magenta) / scale;
                    magentaEcho.canvasRenderer.SetAlpha(alpha);
                }
            }
            if (shadowEcho != null)
            {
                Vector2 idle = highlighted ? localShadow : new Vector2(2f, -3f);
                shadowEcho.rectTransform.anchoredPosition = basePosition + Vector2.Lerp(idle, localShadow, hoverVisualProgress);
                shadowEcho.canvasRenderer.SetAlpha(highlighted ? hoverVisualProgress : 1f);
                if (shadowMaterial != null)
                    shadowMaterial.SetFloat(ShaderUtilities.ID_FaceDilate, hoverDilation * hoverVisualProgress);
            }
            if (labelVisualRoot != null)
            {
                labelVisualRoot.anchoredPosition = labelVisualBasePosition + new Vector2(highlightPromptProgress, 0f);
            }
        }

        private void SetEchoesVisible(bool value)
        {
            if (cyanEcho != null) cyanEcho.gameObject.SetActive(value);
            if (magentaEcho != null) magentaEcho.gameObject.SetActive(value);
        }

        private void OnTextChanged(UnityEngine.Object changed)
        {
            if (changed != label || synchronizingTextAndLayout)
            {
                return;
            }

            // TMP 会把颜色、材质和描边变化也上报为 TEXT_CHANGED_EVENT。悬停描边每帧
            // 变化时绝不能重算 Button 命中框；只有真实布局签名变化才请求下一帧刷新。
            LayoutSignature signature = CaptureLayoutSignature();
            if (!hasLayoutSignature || !signature.Equals(lastLayoutSignature))
            {
                RequestLayoutRefresh(true);
            }
        }
    }
}
