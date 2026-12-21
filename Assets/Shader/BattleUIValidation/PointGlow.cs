using System;
using UnityEngine;
using UnityEngine.UI;

namespace Miscalculation.BattleUI.Validation
{
    // One small alpha texture is rebuilt only when the score changes.
    sealed class PointGlow : MonoBehaviour
    {
        const int Width = 128, Height = 96, MaskSize = 64;
        const float DiagonalStep = 1.41421356f;
        readonly float[] distance = new float[Width*Height];
        readonly Color32[] pixels = new Color32[Width*Height];
        byte[] masks;
        HudLabel score;
        [SerializeField] RawImage image;
        [SerializeField] TextAsset digitMasks;
        Texture2D texture;
        int radius;

        public void Bind(HudLabel label)
        {
            score = label;
            masks = digitMasks.bytes;
            texture = new Texture2D(Width,Height,TextureFormat.RGBA32,false) {
                name = "Point glow", wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear
            };
            image.texture = texture;
        }

        public void Hide() => image.enabled = false;

        public void Show(int pixelRadius,Color color)
        {
            radius = pixelRadius;
            var text = score.Text;
            if (masks.Length!=10*MaskSize*MaskSize || text.textInfo.characterCount==0)
            {
                Hide();
                return;
            }
            Array.Fill(distance,float.PositiveInfinity);
            var scale = (Vector2)text.rectTransform.localScale;
            var origin = text.rectTransform.anchoredPosition+new Vector2(Width*.5f,Height*.5f);
            for (int i=0; i<text.textInfo.characterCount; ++i)
            {
                var glyph = text.textInfo.characterInfo[i];
                int digit = glyph.character-'0';
                if (digit>=0 && digit<=9 && HudLabel.TryGlyphInkBounds(glyph,out var bounds))
                    Rasterize(digit,Vector2.Scale(bounds.min,scale)+origin,Vector2.Scale(bounds.max,scale)+origin);
            }
            MeasureDistanceToInk();
            bool bust = radius == 22;
            for (int i=0; i<pixels.Length; ++i)
            {
                float falloff = Mathf.Clamp01(distance[i]/radius);
                float remaining = 1-falloff;
                // Feather by distance from the glyph edge so thin strokes get the same halo.
                float alpha = remaining*remaining*(1+falloff);
                alpha *= bust ? .64f*remaining : .58f;
                pixels[i] = new Color32(255,255,255,(byte)Mathf.RoundToInt(alpha*255));
            }
            texture.SetPixels32(pixels);
            texture.Apply(false);
            image.color = color;
            image.enabled = true;
        }

        void Rasterize(int digit,Vector2 minimum,Vector2 maximum)
        {
            if (!(minimum.x<maximum.x && minimum.y<maximum.y) ||
                float.IsInfinity(minimum.x) || float.IsInfinity(minimum.y) ||
                float.IsInfinity(maximum.x) || float.IsInfinity(maximum.y)) return;
            int left = Mathf.Max(0,Mathf.CeilToInt(minimum.x-.5f));
            int bottom = Mathf.Max(0,Mathf.CeilToInt(minimum.y-.5f));
            int right = Mathf.Min(Width,Mathf.CeilToInt(maximum.x-.5f));
            int top = Mathf.Min(Height,Mathf.CeilToInt(maximum.y-.5f));
            int digitStart = digit*MaskSize*MaskSize;
            for (int y=bottom; y<top; ++y)
            {
                int sourceY = MaskSize-1-Mathf.Clamp((int)((y+.5f-minimum.y)*MaskSize/(maximum.y-minimum.y)),0,MaskSize-1);
                for (int x=left; x<right; ++x)
                {
                    int sourceX = Mathf.Clamp((int)((x+.5f-minimum.x)*MaskSize/(maximum.x-minimum.x)),0,MaskSize-1);
                    int point = y*Width+x;
                    float coverage = masks[digitStart+sourceY*MaskSize+sourceX]/255f;
                    if (coverage >= .45f)
                        distance[point] = Mathf.Min(distance[point],.9f*(1-coverage));
                }
            }
        }

        void MeasureDistanceToInk()
        {
            for (int y=1; y<Height-1; ++y)
            {
                for (int x=1; x<Width-1; ++x)
                {
                    int i = y*Width+x;
                    float axis = Mathf.Min(distance[i-1],distance[i-Width])+1;
                    float diagonal = Mathf.Min(distance[i-Width-1],distance[i-Width+1])+DiagonalStep;
                    distance[i] = Mathf.Min(distance[i],Mathf.Min(axis,diagonal));
                }
            }
            for (int y=Height-2; y>0; --y)
            {
                for (int x=Width-2; x>0; --x)
                {
                    int i = y*Width+x;
                    float axis = Mathf.Min(distance[i+1],distance[i+Width])+1;
                    float diagonal = Mathf.Min(distance[i+Width-1],distance[i+Width+1])+DiagonalStep;
                    distance[i] = Mathf.Min(distance[i],Mathf.Min(axis,diagonal));
                }
            }
        }

        internal bool Matches(int expectedRadius,Color expectedColor) => image.enabled && radius==expectedRadius &&
            image.color==expectedColor && image.rectTransform.GetSiblingIndex()<score.Text.rectTransform.GetSiblingIndex();

        internal bool IsVisible => image.enabled;

        void OnDestroy() { if (texture) Destroy(texture); }
    }
}
