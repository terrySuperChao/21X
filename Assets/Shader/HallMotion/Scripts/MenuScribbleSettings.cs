using UnityEngine;

namespace Miscalculation.HallMotion
{
    /// <summary>主界面七个按钮共用的手绘笔迹。旧版动效 JSON 不写入这份资产。</summary>
    [CreateAssetMenu(fileName = "MenuScribbleSettings", menuName = "失算/主界面/霓虹划线")]
    public sealed class MenuScribbleSettings : ScriptableObject
    {
        public enum CountMode
        {
            [InspectorName("随机（7～9 笔）")] Random,
            [InspectorName("固定 7 笔")] Seven,
            [InspectorName("固定 8 笔")] Eight,
            [InspectorName("固定 9 笔")] Nine
        }

        [ColorUsage(false)] public Color cyanInk = new Color32(59, 255, 250, 255);
        [ColorUsage(false)] public Color violetInk = new Color32(198, 47, 219, 255);
        [Range(0.5f, 2f)] public float widthMultiplier = 1f;
        [Range(0f, 30f)] public float glowPercent = 6.8f;
        [Range(0f, 2f)] public float variation = 1f;
        public CountMode strokeCountMode;
        [Range(60, 1000)] public int durationMs = 240;
        [Range(0.5f, 4f)] public float outlinePixels = 2f;
        [Range(0.25f, 1.5f)] public float featherPixels = 0.9f;

        // Inspector 和异常的序列化输入都经过同一组约束。
        private void OnValidate() => ClampValues();
        private void OnEnable() => ClampValues();

        private void ClampValues()
        {
            cyanInk = Opaque(cyanInk, new Color32(59, 255, 250, 255));
            violetInk = Opaque(violetInk, new Color32(198, 47, 219, 255));
            widthMultiplier = Limit(widthMultiplier, 0.5f, 2f, 1f);
            glowPercent = Limit(glowPercent, 0f, 30f, 6.8f);
            variation = Limit(variation, 0f, 2f, 1f);
            if ((uint)strokeCountMode > (uint)CountMode.Nine) strokeCountMode = CountMode.Random;
            durationMs = Mathf.Clamp(durationMs, 60, 1000);
            outlinePixels = Limit(outlinePixels, 0.5f, 4f, 2f);
            featherPixels = Limit(featherPixels, 0.25f, 1.5f, 0.9f);
        }

        private static Color Opaque(Color color, Color fallback)
        {
            if (!HallMotionRuntimeGuards.IsFinite((Vector4)color)) return fallback;
            return new Color(Mathf.Clamp01(color.r), Mathf.Clamp01(color.g), Mathf.Clamp01(color.b), 1f);
        }

        private static float Limit(float value, float min, float max, float fallback)
            => HallMotionRuntimeGuards.IsFinite(value) ? Mathf.Clamp(value, min, max) : fallback;
    }
}
