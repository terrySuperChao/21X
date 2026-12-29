using System;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.UI;

namespace Miscalculation.Motion.Common
{
    [DisallowMultipleComponent]
    public sealed class MemoryImageEffect : MonoBehaviour
    {
        public const int MaxSimultaneousAnimations = 24;
        public Graphic target;
        public Material materialTemplate;
        public Texture2D noiseTexture;
        public uint seed = 1;
        public bool startVisible = true;
        public UnityEvent appeared = new UnityEvent();
        public UnityEvent disappeared = new UnityEvent();

        public float Visibility { get; private set; }
        public bool IsAnimating { get; private set; }
        public static int ActiveAnimationCount => activeCount;
        public event Action<MemoryImageEffect, bool> Completed;

        Material runtimeMaterial;
        MemoryTransitionSettings settings = new MemoryTransitionSettings();
        float from, to, elapsed, duration;
        bool counted, borrowedMaterial, visibilityInitialized;
        static int activeCount;
        static readonly int VisibilityId = Shader.PropertyToID("_Visibility");
        static readonly int NoiseId = Shader.PropertyToID("_NoiseTex");
        static readonly int SeedId = Shader.PropertyToID("_SeedOffset");
        static readonly int ScaleId = Shader.PropertyToID("_FragmentScale");
        static readonly int SoftId = Shader.PropertyToID("_FragmentSoftness");
        static readonly int IrregularityId = Shader.PropertyToID("_FragmentIrregularity");
        static readonly int FringeId = Shader.PropertyToID("_FringeStrength");

        void Awake() { if (!target) target = GetComponent<Graphic>(); }
        void Start()
        {
            // 预制体可能在 Start 前已完成初始化，首次启用时不能重置正在播放的显隐。
            if (visibilityInitialized) return;
            Initialize();
            SetVisibleImmediate(startVisible);
        }

        // 已经有独立运行时材质的场景物件可共用它。调用方负责材质的生命周期。
        public void BindRuntimeMaterial(Material instance)
        {
            if (!instance || !target || target.material != instance || !instance.HasProperty(VisibilityId))
                throw new ArgumentException("显隐材质未绑定到目标或缺少 _Visibility");
            if (runtimeMaterial && runtimeMaterial != instance)
                throw new InvalidOperationException("请在显隐组件初始化前绑定运行时材质");
            runtimeMaterial = instance;
            borrowedMaterial = true;
        }
        void OnDestroy() { ReleaseSlot(); if (runtimeMaterial && !borrowedMaterial) Destroy(runtimeMaterial); }
        void OnDisable() { ReleaseSlot(); IsAnimating = false; }

        public void Initialize()
        {
            if (!target) target = GetComponent<Graphic>();
            if (!target || runtimeMaterial) return;
            Material source = materialTemplate;
            if (!source)
            {
                Shader shader = Shader.Find("Miscalculation/Motion/MemoryReveal");
                if (shader) source = new Material(shader);
            }
            if (!source) { Debug.LogError("[MemoryImageEffect] Missing shader/material.", this); return; }
            runtimeMaterial = new Material(source) { name = source.name + " (" + name + ")" };
            if (!materialTemplate) Destroy(source);
            target.material = runtimeMaterial;
            ApplySettings(settings);
        }

        public void ApplySettings(MemoryTransitionSettings value)
        {
            settings = value ?? new MemoryTransitionSettings(); settings.Validate(); Initialize();
            if (!runtimeMaterial) return;
            if (noiseTexture) runtimeMaterial.SetTexture(NoiseId, noiseTexture);
            runtimeMaterial.SetVector(SeedId, SeedVector(seed));
            runtimeMaterial.SetFloat(ScaleId, settings.fragmentScale);
            runtimeMaterial.SetFloat(SoftId, settings.fragmentSoftness);
            runtimeMaterial.SetFloat(IrregularityId, settings.fragmentIrregularity);
            runtimeMaterial.SetFloat(FringeId, settings.fringeStrength);
        }

        public void SetVisibleImmediate(bool visible) => SetVisibilityImmediate(visible ? 1f : 0f);

        // 换页时保留正在显隐的物件当前进度，避免残图先闪回整张。
        public void SetVisibilityImmediate(float value)
        {
            visibilityInitialized = true;
            ReleaseSlot(); IsAnimating = false; Visibility = Mathf.Clamp01(value);
            if (target) target.enabled = Visibility > 0; ApplyVisibility(); enabled = false;
        }

        public bool PlayAppear() => PlayTo(true, settings.appearDurationMs * .001f);
        public bool PlayDisappear() => PlayTo(false, settings.disappearDurationMs * .001f);
        public bool PlayTo(bool visible, float seconds)
        {
            Initialize(); if (!runtimeMaterial || !target) return false;
            if (!visibilityInitialized) SetVisibleImmediate(startVisible);
            float destination = visible ? 1 : 0;
            if (!IsAnimating && Mathf.Abs(Visibility - destination) < .0001f) return false;
            if (!IsAnimating && activeCount >= MaxSimultaneousAnimations) { SetVisibleImmediate(visible); return false; }
            if (visible) target.enabled = true;
            if (!IsAnimating) { activeCount++; counted = true; }
            from = Visibility; to = destination; elapsed = 0; duration = Mathf.Max(.05f, seconds); IsAnimating = true; enabled = true; return true;
        }

        void Update()
        {
            if (!IsAnimating) { enabled = false; return; }
            float dt = Time.unscaledDeltaTime; if (!MotionMath.Finite(dt) || dt < 0) dt = 0;
            elapsed += Mathf.Min(dt, .05f); float t = Mathf.Clamp01(elapsed / duration);
            float smooth = t * t * (3 - 2 * t);
            float shaped = to > from ? Mathf.Lerp(smooth, 1 - Mathf.Pow(1 - t, 2.15f), .28f) : Mathf.Lerp(smooth, t * t, .22f);
            Visibility = Mathf.Lerp(from, to, shaped); ApplyVisibility();
            if (t < 1) return;
            bool shown = to > .5f; Visibility = shown ? 1 : 0; ApplyVisibility();
            IsAnimating = false; ReleaseSlot(); target.enabled = shown; enabled = false;
            if (shown) appeared.Invoke(); else disappeared.Invoke(); Completed?.Invoke(this, shown);
        }

        void ApplyVisibility() { if (runtimeMaterial) runtimeMaterial.SetFloat(VisibilityId, Mathf.Clamp01(Visibility)); }
        void ReleaseSlot() { if (!counted) return; counted = false; activeCount = Mathf.Max(0, activeCount - 1); }
        static Vector4 SeedVector(uint value)
        {
            if (value == 0) value = 1;
            return new Vector4(MotionMath.SeededUnit(value + ":a"), MotionMath.SeededUnit(value + ":b"), MotionMath.SeededUnit(value + ":c"), MotionMath.SeededUnit(value + ":d"));
        }
    }
}
