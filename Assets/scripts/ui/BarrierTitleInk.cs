using System;
using Miscalculation.CharacterLobby;
using UnityEngine;
using UnityEngine.UI;

// 每个公共牌标题只维护一条时间轴。牌面、输入与发牌流程不等待此组件。
[DisallowMultipleComponent]
public sealed class BarrierTitleInk : MonoBehaviour
{
    [Serializable]
    public sealed class Settings
    {
        [InspectorName("总时长（毫秒）"), Range(120, 500), Tooltip("首次发牌、重发、预组合及恢复标题共用，含花色先行时间。")]
        public int durationMs = 200;
        [InspectorName("文字起笔延迟（毫秒）"), Range(0, 80), Tooltip("从第一枚花色开始落墨到文字开始刷出的间隔。")]
        public int textDelayMs = 40;
        [InspectorName("花色落墨时长（毫秒）"), Range(30, 150), Tooltip("单枚花色或加号从落墨到完整显示所用的时间。")]
        public int stampMs = 80;
        [InspectorName("图标间隔（毫秒）"), Range(0, 50), Tooltip("双花色时，公共牌花色、加号、手牌花色依次落墨的间隔。")]
        public int stampGapMs = 25;
        [InspectorName("干墨笔触"), Range(0, 1), Tooltip("控制刷头起伏、短暂露纸及笔丝强度。最终字形不受影响。")]
        public float grain = .72f;
        [InspectorName("随机变化幅度"), Range(0, 1), Tooltip("只改变笔触纹理的取样位置。设为零时每次保持相同。")]
        public float variation = .8f;
    }

    static readonly int Progress = Shader.PropertyToID("_TitleProgress");
    static readonly int Brush = Shader.PropertyToID("_TitleBrush");
    static readonly int Noise = Shader.PropertyToID("_NoiseTex");
    static readonly int Lamp = Shader.PropertyToID("_Lamp");
    static readonly int DesignRect = Shader.PropertyToID("_DesignRect");

    Graphic[] parts;
    Material lightSource, ink;
    LobbyController table;
    Settings settings;
    int seedOrigin;
    double startedAt;
    float duration, textDelay, stamp, gap;
    internal bool Playing { get; private set; }
    internal int PlayCount { get; private set; }
    internal float ElapsedMs { get; private set; }
    internal Material ActiveMaterial => Playing ? ink : null;

    bool Reduced => !table || table.Current == null || table.Current.reducedMotion ||
        table.Common == null || table.Common.reducedMotion;

    internal void Bind(BarrierView owner, int index, Settings config)
    {
        enabled = false;
        if (parts != null || !owner.inkLight || !owner.inkLight.target || !owner.interactionNoise) return;
        settings = config;
        table = owner.controller;
        seedOrigin = (Guid.NewGuid().GetHashCode() & 4095) + index * 17;
        lightSource = owner.inkLight.target.material;
        if (!lightSource || !lightSource.HasProperty(Progress)) return;

        var single = transform.Find("modeTitle");
        var dual = transform.Find("matchImage");
        parts = new Graphic[]
        {
            single.Find("modeTitle").GetComponent<Text>(),
            single.Find("modeImage").GetComponent<Image>(),
            dual.Find("matchImageA").GetComponent<Image>(),
            dual.Find("modeTitle").GetComponent<Text>(),
            dual.Find("matchImageB").GetComponent<Image>()
        };
        ink = new Material(lightSource) { name = "关卡标题落墨 " + (index + 1) };
        ink.EnableKeyword("LOBBY_TITLE_INK");
        ink.SetTexture(Noise, owner.interactionNoise);
        for (int i = 0; i < parts.Length; i++)
        {
            var modifier = parts[i].gameObject.AddComponent<BarrierTitleInkGraphic>();
            modifier.Bind(this, i < 2 ? i : i - 1);
        }
    }

    internal void Reveal()
    {
        if (!ink || !lightSource || settings == null || !gameObject.activeInHierarchy || Reduced)
        {
            Finish();
            return;
        }

        duration = Mathf.Clamp(settings.durationMs, 120, 500);
        textDelay = Mathf.Clamp(settings.textDelayMs, 0, 80);
        gap = Mathf.Clamp(settings.stampGapMs, 0f, Mathf.Min(50f, (duration - 30f) * .5f));
        stamp = Mathf.Clamp(settings.stampMs, 30f, Mathf.Min(150f, duration - gap * 2));
        float grain = Bounded(settings.grain);
        float variation = Bounded(settings.variation);
        // 局部序列只驱动落墨纹理，既不改变牌位，也不取用玩法随机数。
        PlayCount++;
        float seed = seedOrigin + PlayCount % 4093;
        ink.SetFloat("_LampStrength", lightSource.GetFloat("_LampStrength"));
        ink.SetFloat("_FarBrightness", lightSource.GetFloat("_FarBrightness"));
        ink.SetFloat("_OffBrightness", lightSource.GetFloat("_OffBrightness"));
        ink.SetFloat("_MoonStrength", lightSource.GetFloat("_MoonStrength"));
        ink.SetVector(Brush, new Vector4(Mathf.Repeat(seed * .618034f, 1f) * variation,
            Mathf.Repeat(seed * .414214f, 1f) * variation, grain, 0f));
        ink.SetVector(Progress, Vector4.zero);
        startedAt = Time.unscaledTimeAsDouble;
        ElapsedMs = 0;
        SyncLight();
        if (Playing) return; // 改配时立即从头刷出最新内容，旧进度直接丢弃。
        Playing = true;
        enabled = true;
        RefreshMaterials();
    }

    static float Bounded(float value) => float.IsNaN(value) ? 0 : Mathf.Clamp01(value);

    void LateUpdate()
    {
        ElapsedMs = (float)((Time.unscaledTimeAsDouble - startedAt) * 1000.0);
        if (!lightSource || Reduced || ElapsedMs >= duration)
        {
            Finish();
            return;
        }
        SyncLight();
        float t = Mathf.Clamp01((ElapsedMs - textDelay) / (duration - textDelay));
        ink.SetVector(Progress, new Vector4(t * (1.35f - .35f * t), Mathf.Clamp01(ElapsedMs / stamp),
            Mathf.Clamp01((ElapsedMs - gap) / stamp), Mathf.Clamp01((ElapsedMs - gap * 2f) / stamp)));
    }

    void SyncLight()
    {
        // 灯光动画可能与落墨同时播放。沿用本桌光场，绝不向整桌的共享材质写进度。
        ink.SetFloat(Lamp, lightSource.GetFloat(Lamp));
        ink.SetVector(DesignRect, lightSource.GetVector(DesignRect));
    }

    void RefreshMaterials()
    {
        foreach (var part in parts)
            if (part && part.isActiveAndEnabled) part.SetMaterialDirty();
    }

    internal void Finish()
    {
        if (!Playing) return;
        Playing = false;
        ElapsedMs = duration;
        enabled = false;
        RefreshMaterials();
    }

    void OnDisable() => Finish();
    void OnDestroy() { if (ink) Destroy(ink); }
}
