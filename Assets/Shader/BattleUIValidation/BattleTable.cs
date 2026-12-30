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
        [SerializeField] BattleCardArt cardArt;
        [SerializeField] Image[] deckBacks;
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
            public BattleCardFace artwork, liveArtwork;
            public Halo halo;
            [NonSerialized] public Quaternion referenceRotation;
            [NonSerialized] public Vector2 visualOffset;
            [NonSerialized] public Vector2 homeAnchored;
            [NonSerialized] public BattleCardFace current;
            [NonSerialized] public float tint;
            [NonSerialized] public int referenceRank;
            [NonSerialized] public BattleCardSuit referenceSuit;
            public BattleCardFace Face => current ? current : artwork;
            public GameObject front => Face.gameObject;

            public void CaptureHome()
            {
                referenceRotation = target.localRotation;
                visualOffset = card.impactVisual.anchoredPosition;
                homeAnchored = target ? target.anchoredPosition : Vector2.zero;
            }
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
            else if (!cardArt || !cardArt.IsComplete || deckBacks == null || deckBacks.Length == 0 ||
                !Array.TrueForAll(deckBacks, image => image))
                issue = "战斗 Prefab 缺少扑克牌小图素材或牌堆引用。";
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
            slot.card.faceImage && slot.card.backImage && slot.artwork && slot.artwork.HasLayers &&
            (!slot.liveArtwork || slot.liveArtwork.HasLayers) && slot.halo != null && slot.halo.target && slot.halo.glow;

        // 四张侧纸的斜线边缘透明，且会被中卡、图标和数字遮挡。
        // 按 resource 顺序，每 2.5% 可见墨量记录一次沿对角线的裁切位置。
        // 彩色与灰色的反查位置取均值，避免切换行动方时裁切边界跳动。换图或移动遮挡层时复核。
        static readonly float[][] ResourceInkCuts =
        {
            new float[] // 玩家生命
            {
                0.25178f, 0.29815f, 0.33485f, 0.36034f, 0.37445f, 0.38770f, 0.40145f, 0.41326f,
                0.42483f, 0.43760f, 0.45011f, 0.46072f, 0.47011f, 0.47932f, 0.48833f, 0.49782f,
                0.50740f, 0.51680f, 0.52546f, 0.53361f, 0.54159f, 0.55039f, 0.56088f, 0.57222f,
                0.58270f, 0.59354f, 0.60454f, 0.61499f, 0.62584f, 0.63743f, 0.64823f, 0.66003f,
                0.67219f, 0.68372f, 0.69680f, 0.71091f, 0.72848f, 0.74542f, 0.76227f, 0.78318f,
                0.81192f,
            },
            new float[] // 玩家法力
            {
                0.14753f, 0.21399f, 0.25896f, 0.29065f, 0.32512f, 0.35645f, 0.37372f, 0.39098f,
                0.40686f, 0.42250f, 0.43710f, 0.44936f, 0.46013f, 0.47096f, 0.48320f, 0.49759f,
                0.50796f, 0.51696f, 0.52577f, 0.53439f, 0.54251f, 0.55072f, 0.55960f, 0.57008f,
                0.58291f, 0.59315f, 0.60340f, 0.61688f, 0.63358f, 0.64681f, 0.66004f, 0.67118f,
                0.68419f, 0.69790f, 0.71034f, 0.72448f, 0.74984f, 0.76957f, 0.79487f, 0.82433f,
                0.86779f,
            },
            new float[] // 敌方生命
            {
                0.25273f, 0.29599f, 0.33083f, 0.35908f, 0.37353f, 0.38692f, 0.40016f, 0.41285f,
                0.42436f, 0.43601f, 0.44837f, 0.45903f, 0.46858f, 0.47769f, 0.48683f, 0.49613f,
                0.50618f, 0.51589f, 0.52488f, 0.53302f, 0.54129f, 0.54982f, 0.56003f, 0.57176f,
                0.58214f, 0.59273f, 0.60389f, 0.61405f, 0.62491f, 0.63655f, 0.64741f, 0.65910f,
                0.67138f, 0.68287f, 0.69593f, 0.71041f, 0.72798f, 0.74527f, 0.76230f, 0.78321f,
                0.81168f,
            },
            new float[] // 敌方法力
            {
                0.16268f, 0.23049f, 0.27144f, 0.30555f, 0.33834f, 0.36406f, 0.38143f, 0.39779f,
                0.41314f, 0.42701f, 0.44068f, 0.45321f, 0.46447f, 0.47554f, 0.48881f, 0.50157f,
                0.51154f, 0.52059f, 0.52887f, 0.53700f, 0.54563f, 0.55452f, 0.56414f, 0.57578f,
                0.58720f, 0.59685f, 0.60699f, 0.62115f, 0.63648f, 0.64989f, 0.66220f, 0.67322f,
                0.68636f, 0.69981f, 0.71249f, 0.72826f, 0.75284f, 0.77175f, 0.79688f, 0.82521f,
                0.86817f,
            },
        };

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
            for (int i = 0; i < resource.Length; ++i)
            {
                var entry = resource[i];
                entry.ink.SetCoverageCurve(ResourceInkCuts[i]);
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
            BindCurrencyLabels();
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
