using System;
using System.Collections.Generic;
using Miscalculation.Motion.Card;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Miscalculation.BattleUI.Validation
{
    //[RequireComponent(typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster))]
    public sealed partial class BattleTable : MonoBehaviour
    {
        public TMP_FontAsset font;
        public BattlePresetAsset defaults;
        public BattlePreset Preset { get; private set; }
        [SerializeField] BattleLighter lighter;
        public BattleLighter Lighter => lighter;
        public int Points => points;
        public bool Busy => dealing;
        public Button HitButton => hit.button;
        public Button StopButton => stop.button;
        public bool IsComparison => comparison;
        public bool IsPlayerActive => playerActive;
        public int ShowcaseDrawCount => comparison ? dealt : 0;
        [SerializeField] RectTransform surface, cards, confirm;
        [SerializeField] RectTransform playerDeck, opponentDeck;
        [SerializeField] Button cancelConfirm, acceptConfirm;
        [SerializeField] CardMotionPlayer cardPlayer;
        bool suppressHover;
        CardMotionSequenceAdapter dealer;
        [SerializeField] ButtonSkin hit, stop;
        [SerializeField] BattlePanel panel;
        [SerializeField] HudLabel[] placedLabels;
        [SerializeField] CardSlot[] player = new CardSlot[6], opponent = new CardSlot[6];
        [SerializeField] CardSlot[] showcaseDraws = new CardSlot[2];
        [SerializeField] List<Halo> halos = new List<Halo>(14);
        [SerializeField] InkValue[] resource = new InkValue[4];
        [SerializeField] Sprite[] notebook = new Sprite[2];
        [SerializeField] Image[] closedImprints = new Image[6];
        [SerializeField] Image[] progress = new Image[6];
        [SerializeField] Image book, goldLine;
        [SerializeField] HudLabel pointText;
        [SerializeField] PointGlow pointGlow;
        [SerializeField] Image notebookDivider;
        const float LighterVolume = .65f;
        [SerializeField] AudioSource lighterAudio;
        [SerializeField] AudioClip lighterOpen, lighterClose, lighterStrike;
        [SerializeField] RectMask2D goldMask;
        float pointAge, goldAge, sideBlend = 1;
        Vector3 pointRestScale;
        int points, dealt;
        // 牌组居中：牌间距取相邻牌位的实际间距，中线取六个牌位的几何中心。
        float cardStep;
        float rowCenterX;
        bool comparison, playerActive = true, dealing, confirmed;
        static readonly Color Ink = Color.black;
        static readonly Color Gold = new Color32(255,191,67,255);
        static readonly Color Red = new Color32(201,0,3,255);
        static readonly Color GoldGlow = new Color(178/255f,67/255f,0,.60f);
        static readonly Color BustGlow = new Color(1,1,1,.70f);

        static readonly Color PressedInk = new Color32(173,173,173,255);
        public const float CardWidth = 148f;
        public const float CardHeight = 217f;
        [Serializable]
        sealed class Halo { public TablePointer target; public Image glow; }
        [Serializable]
        sealed class CardSlot
        {
            public RectTransform target;
            public CardView card;
            public CardFace artwork, liveArtwork;
            public Halo halo;
            [NonSerialized] public Quaternion referenceRotation;
            [NonSerialized] public Vector2 visualOffset;
            [NonSerialized] public Vector2 homeAnchored;
            [NonSerialized] public CardFace current;
            public CardFace Face => current ?? artwork;
            public GameObject front => Face.root;

            public void CaptureHome()
            {
                referenceRotation = target.localRotation;
                visualOffset = card.impactVisual.anchoredPosition;
                homeAnchored = target ? target.anchoredPosition : Vector2.zero;
            }
        }
        [Serializable]
        sealed class CardFace
        {
            public GameObject root;
            public Image rank, suit, illustration, coloredRank, coloredSuit, coloredIllustration, portraitBacking;
            public bool layerColoredInk;
        }

        [Serializable]
        sealed class ButtonSkin
        {
            public Button button;
            public TablePointer pointer;
            public Image normal, hover, grey;
            public RectTransform visual;
            public TextMeshProUGUI label;
            public Color normalInk;
            [NonSerialized] public Vector3 restScale;
            [NonSerialized] public float pressure;

            public void CaptureHome()
            {
                restScale = visual.localScale;
                pressure = 1;
            }
        }
        [Serializable]
        sealed class InkValue
        {
            public DiagonalInk ink;
            public HudLabel label;
            public Texture colorInk, greyInk;
            [NonSerialized] public float start, target, age;
            public int initialValue, maximum;
        }

        // The example takes its layout directly from the prefab. Awake binds only behavior.
        void Awake()
        {
            EnsureCanvasInput();
            BindDetailsButton();
            if (!HasLayout(out string issue))
            {
                Debug.LogError(issue,this);
                enabled = false;
                return;
            }
            Application.targetFrameRate = 60;
            InitializeLayout();
            if (panel) panel.Initialize(this);
        }

        // 根 Canvas 的 RequireComponent 被注释掉了，prefab 里也没有 Raycaster/Scaler。
        // 作为嵌套 Canvas 挂进 FightCardView 时，缺 Raycaster 会导致本 Canvas 下所有按钮
        // 收不到射线点击（要牌 / 停牌点不动）；ScreenSpaceCamera 又没绑相机会让坐标换算错位。
        void EnsureCanvasInput()
        {
            var canvas = GetComponent<Canvas>();
            if (!canvas) return;
            if (!GetComponent<GraphicRaycaster>()) gameObject.AddComponent<GraphicRaycaster>();
            if (!GetComponent<CanvasScaler>())
            {
                var scaler = gameObject.AddComponent<CanvasScaler>();
                scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
                scaler.referenceResolution = new Vector2(1920, 1080);
                scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.MatchWidthOrHeight;
                scaler.matchWidthOrHeight = .5f;
            }
            if (canvas.renderMode == RenderMode.ScreenSpaceCamera && !canvas.worldCamera)
                canvas.worldCamera = Camera.main;
        }

        public bool HasLayout(out string issue)
        {

            if (!surface || !cards || !confirm || !cancelConfirm || !acceptConfirm ||
                !playerDeck || !opponentDeck || !cardPlayer || hit?.button == null || stop?.button == null)
                issue = "战斗 Prefab 缺少桌面、牌位或按钮引用。";
            else if (!lighter || !lighterAudio || !lighterOpen || !lighterClose || !lighterStrike ||
                !book || !notebookDivider || !goldMask || !goldLine || !pointGlow || pointText?.Text == null ||
                !doodle || !tabletopShadow || !glass || !ice || !cardDragLayer)
                issue = "战斗 Prefab 缺少火机、点数本、环境或动效层引用。";
            else if (player.Length != 6 || opponent.Length != 6 || showcaseDraws.Length != 2 ||
                !Array.TrueForAll(player, SlotBound) || !Array.TrueForAll(opponent, SlotBound) ||
                !Array.TrueForAll(showcaseDraws, SlotBound) || resource.Length != 4 ||
                !Array.TrueForAll(resource, entry => entry != null && entry.ink && entry.label?.Text && entry.maximum > 0) ||
                notebook.Length != 2 || !Array.TrueForAll(notebook, sprite => sprite) ||
                !Array.TrueForAll(statDeltas, graphic => graphic))
                issue = "战斗 Prefab 缺少双方手牌、资源条或飘字槽。";
            else
                issue = null;
            return issue == null;
        }

        static bool SlotBound(CardSlot slot) => slot != null && slot.target && slot.card &&
            slot.artwork != null && slot.artwork.root && slot.halo != null && slot.halo.target && slot.halo.glow;

        void InitializeLayout()
        {
            Preset = Factory();
            Preset.Normalize();
            hit.CaptureHome();
            stop.CaptureHome();
            pointRestScale = pointText.Root.localScale;
            pointText.CapturePose();
            foreach (var slot in player) slot.CaptureHome();
            foreach (var slot in opponent) slot.CaptureHome();
            foreach (var slot in showcaseDraws) slot.CaptureHome();
            MeasureRowLayout();
            foreach (var entry in resource)
            {
                entry.label.CapturePose();
                entry.ink.Fill = entry.initialValue / (float)entry.maximum;
                entry.start = entry.target = entry.ink.Fill;
            }
            iceOrigin = ice.anchoredPosition;
            iceRestAngle = Mathf.DeltaAngle(0, ice.localEulerAngles.z);
            shadowOrigin = tabletopShadow.rectTransform.anchoredPosition;
            dealer = new CardMotionSequenceAdapter(cardPlayer, cards, playerDeck, opponentDeck,
                player, opponent, showcaseDraws, Preset.deal);
            pointGlow.Bind(pointText);
            InitStatDeltas();
            lighter.Preset = Preset;
            lighter.Cue += PlayLighterSound;
            ApplyCirclePreset();
            InitializeImprintWidgets();
            BindStatLabels();
            SetPreview(true);
        }

        public void SuppressHoverForReview(bool suppressed) => suppressHover = suppressed;

        public bool HudAnchorsMatch() => Array.TrueForAll(placedLabels, label => label.InkMatchesAnchor());
        public bool NotebookDividerVisible() => notebookDivider && notebookDivider.enabled &&
            notebookDivider.sprite && notebookDivider.sprite.name == "notebook_line";
        internal bool Point21UnderlineClear()
        {
            if (points != 21 || !goldLine.enabled || !pointText.TryInkBounds(out var bounds)) return false;
            // The visible stroke starts 16 px inside the 52 px cutout canvas.
            var underline = goldLine.rectTransform;
            var stroke = underline.TransformPoint(new Vector3(0,underline.rect.height*(.5f-16f/52),0));
            var label = pointText.Text.rectTransform;
            var bottom = label.TransformPoint(new Vector3(bounds.center.x,bounds.yMin,0));
            var root = pointText.Root;
            return root.InverseTransformPoint(bottom).y-root.InverseTransformPoint(stroke).y >= 4f;
        }

        public Button CancelButton => cancelConfirm;
        public Button AcceptButton => acceptConfirm;

        // prefab 右上角的“详情”（节点名 details，其下只有一张 TMP 文字，既无 RaycastTarget 也无 Button）。
        // 运行时补透明 Image + Button，并让文字本身参与射线（文字渲染尺寸大于父级 63x33 框），点击后回调外部弹 PopView。
        void BindDetailsButton()
        {
            Transform target = null;
            foreach (var t in GetComponentsInChildren<Transform>(true))
            {
                if (t != null && string.Equals(t.name, "details", StringComparison.OrdinalIgnoreCase))
                {
                    target = t;
                    break;
                }
            }
            if (target == null)
            {
                foreach (var label in GetComponentsInChildren<TMP_Text>(true))
                {
                    if (label == null || string.IsNullOrEmpty(label.text)) continue;
                    string trimmed = label.text.Trim();
                    if (trimmed == "详情" || trimmed == "详细") { target = label.transform; break; }
                }
            }
            if (target == null) return;

            var image = target.GetComponent<Image>();
            if (!image)
            {
                image = target.gameObject.AddComponent<Image>();
                image.color = new Color(1f, 1f, 1f, 0f);
            }
            image.raycastTarget = true;
            foreach (var graphic in target.GetComponentsInChildren<Graphic>(true))
            {
                if (graphic != null) graphic.raycastTarget = true;
            }

            detailsButton = target.GetComponent<Button>();
            if (!detailsButton) detailsButton = target.gameObject.AddComponent<Button>();
            detailsButton.transition = Selectable.Transition.None;
            detailsButton.targetGraphic = image;
            detailsButton.onClick.RemoveListener(OnDetailsButtonClick);
            detailsButton.onClick.AddListener(OnDetailsButtonClick);
        }

        void OnDetailsButtonClick()
        {
            detailsClickHandler?.Invoke();
        }

        void OnDestroy()
        {
            if (detailsButton) detailsButton.onClick.RemoveListener(OnDetailsButtonClick);
            if (lighter) lighter.Cue -= PlayLighterSound;
            if (statDeltaMaterial) Destroy(statDeltaMaterial);
            if (statDeltaAtlas) Destroy(statDeltaAtlas);
        }

        public void UsePreset(BattlePreset value)
        {
            value.Normalize();
            Preset = value;
            Lighter.Preset = value;
            dealer.Player.Profile = value.deal;
            ApplyCirclePreset();
        }

        public BattlePreset Factory() => defaults
            ? JsonUtility.FromJson<BattlePreset>(JsonUtility.ToJson(defaults.values))
            : BattlePreset.CreateFactory();

        void PlayLighterSound(LighterCue cue)
        {
            AudioClip clip;
            switch (cue)
            {
                case LighterCue.Open: clip = lighterOpen; break;
                case LighterCue.Close: clip = lighterClose; break;
                case LighterCue.Strike: clip = lighterStrike; break;
                default: return; // The strike recording already includes ignition.
            }
            if (clip) lighterAudio.PlayOneShot(clip, LighterVolume);
        }
    }
}
