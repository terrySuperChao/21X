using UnityEngine;
using UnityEngine.UI;

namespace Miscalculation.BattleUI.Validation
{
    public static class TableUI
    {
        public static Color Alpha(Color color, float alpha) { color.a = Mathf.Clamp01(alpha); return color; }
        public static void SetAlpha(Graphic graphic, float alpha)
        {
            Color color = Alpha(graphic.color, alpha);
            if (graphic.color != color) graphic.color = color;
        }

        public static float Approach(float value, float target, float duration)
            => Mathf.MoveTowards(value, target, Time.unscaledDeltaTime * 1000 / Mathf.Max(1, duration));
    }
}
