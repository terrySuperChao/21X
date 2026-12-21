using System;
using TMPro;
using UnityEngine;

namespace Miscalculation.BattleUI.Validation
{
    [Serializable]
    sealed class HudLabel
    {
        [SerializeField] RectTransform root;
        [SerializeField] TextMeshProUGUI text;
        [SerializeField] Vector2 target;
        public RectTransform Root => root;
        public TextMeshProUGUI Text => text;
        public const int StatFontSize = 30;
        const float StatDisplayScale = .84f;
        [SerializeField] bool fixedTypography;
        [SerializeField] Vector2 baseScale;

        Vector2 positionOffset;
        Vector2 scaleMultiplier = Vector2.one;

        // A manually authored TMP offset/scale remains relative to the visual ink center.
        public void CapturePose()
        {
            Text.ForceMeshUpdate(true);
            if (!TryInkBounds(out var ink)) return;
            var rect = Text.rectTransform;
            Vector2 expected = ScaleFor(ink);
            Vector2 scale = rect.localScale;
            if (expected.x > 0 && expected.y > 0)
                scaleMultiplier = new Vector2(scale.x / expected.x,scale.y / expected.y);
            positionOffset = rect.anchoredPosition + Vector2.Scale(ink.center,scale);
            if (positionOffset.sqrMagnitude < 1e-8f) positionOffset = Vector2.zero;
        }

        Vector2 ScaleFor(Rect bounds) => fixedTypography ? Vector2.one * StatDisplayScale :
            new Vector2(Mathf.Min(baseScale.x,target.x * 1.14f / bounds.width),baseScale.y);

        public void Set(string value)
        {
            Text.text = value;
            Text.ForceMeshUpdate(true);
            if (!TryInkBounds(out var bounds)) return;
            if (!fixedTypography && baseScale == Vector2.zero)
                baseScale = new Vector2(target.x/bounds.width,target.y/bounds.height);
            var scale = Vector2.Scale(ScaleFor(bounds),scaleMultiplier);
            var rect = Text.rectTransform;
            rect.localScale = new Vector3(scale.x,scale.y,1);
            rect.anchoredPosition = positionOffset - Vector2.Scale(bounds.center,scale);
        }

        public bool TryInkBounds(out Rect bounds)
        {
            Vector2 minimum = new Vector2(float.PositiveInfinity,float.PositiveInfinity);
            Vector2 maximum = new Vector2(float.NegativeInfinity,float.NegativeInfinity);
            for (int index=0; index<Text.textInfo.characterCount; index++)
            {
                var glyph = Text.textInfo.characterInfo[index];
                if (!TryGlyphInkBounds(glyph,out var glyphBounds)) continue;
                minimum = Vector2.Min(minimum,glyphBounds.min);
                maximum = Vector2.Max(maximum,glyphBounds.max);
            }
            bounds = Rect.MinMaxRect(minimum.x,minimum.y,maximum.x,maximum.y);
            return minimum.x<maximum.x && minimum.y<maximum.y;
        }

        internal static bool TryGlyphInkBounds(TMP_CharacterInfo glyph,out Rect bounds)
        {
            bounds = default;
            if (!glyph.isVisible || glyph.textElement?.glyph == null) return false;
            var metrics = glyph.textElement.glyph.metrics;
            Vector2 first = glyph.bottomLeft, last = glyph.topRight;
            Vector2 padding = Vector2.Max(Vector2.zero,
                (last-first-new Vector2(metrics.width,metrics.height)*glyph.scale)*.5f);
            first += padding;
            last -= padding;
            bounds = Rect.MinMaxRect(first.x,first.y,last.x,last.y);
            return bounds.width>0 && bounds.height>0;
        }

        public bool InkMatchesAnchor()
        {
            Text.ForceMeshUpdate(true);
            if (!TryInkBounds(out var ink)) return false;
            var rect=Text.rectTransform;
            Vector2 scale=rect.localScale;
            Vector2 centered=Vector2.Scale(ink.center,scale)+rect.anchoredPosition;
            Vector2 size=Vector2.Scale(ink.size,scale);
            return centered.sqrMagnitude<.01f && (fixedTypography ?
                Text.fontSize==StatFontSize && scale==Vector2.one*StatDisplayScale : (size-target).sqrMagnitude<.01f);
        }
    }
}
