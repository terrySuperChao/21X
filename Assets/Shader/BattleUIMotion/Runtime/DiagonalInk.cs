using UnityEngine;
using UnityEngine.UI;

namespace Miscalculation.BattleUI
{
    [RequireComponent(typeof(CanvasRenderer))]
    public sealed class DiagonalInk : MaskableGraphic
    {
        public Texture ink;
        public bool fromRight;
        readonly Vector2[] corners = { Vector2.zero, Vector2.up, Vector2.one, Vector2.right };
        readonly Vector2[] clipped = new Vector2[6];
        [SerializeField, Range(0,1)] float fill;
        public override Texture mainTexture => ink ? ink : base.mainTexture;

        public void SetInk(Texture texture)
        {
            if (ink == texture) return;
            ink = texture;
            SetMaterialDirty();
        }

        public float Fill
        {
            get => fill;
            set
            {
                if (float.IsNaN(value) || float.IsInfinity(value)) return;
                value = Mathf.Clamp01(value);
                if (fill == value) return;
                fill = value;
                SetVerticesDirty();
            }
        }

        // 可选的等距分位表，只改变裁切位置。Fill 仍是供数值同步及过渡动画使用的原始比例。
        float[] coverageCurve;

        public void SetCoverageCurve(float[] cuts)
        {
            if (coverageCurve == cuts) return;
            coverageCurve = cuts;
            SetVerticesDirty();
        }

        float CutPosition()
        {
            if (coverageCurve == null || coverageCurve.Length < 2 || fill <= 0f || fill >= 1f) return fill;
            float position = fill * (coverageCurve.Length - 1);
            int index = Mathf.Min((int)position, coverageCurve.Length - 2);
            return Mathf.Lerp(coverageCurve[index], coverageCurve[index + 1], position - index);
        }

        float Axis(Vector2 point) => .5f * (point.y + (fromRight ? 1 - point.x : point.x));

        protected override void OnPopulateMesh(VertexHelper helper)
        {
            helper.Clear();
            if (fill <= 0) return;
            float cut = CutPosition();
            int count = 0;
            for (int index = 0; index < 4; ++index)
            {
                Vector2 start = corners[index], end = corners[(index + 1) % 4];
                float a = Axis(start), b = Axis(end);
                if (a <= cut) clipped[count++] = start;
                if ((a < cut && b > cut) || (a > cut && b < cut))
                    clipped[count++] = Vector2.LerpUnclamped(start, end, (cut - a) / (b - a));
            }
            Rect rect = GetPixelAdjustedRect();
            for (int index = 0; index < count; ++index)
            {
                Vector2 uv = clipped[index];
                helper.AddVert(new Vector3(rect.xMin + uv.x * rect.width, rect.yMin + uv.y * rect.height, 0), color, uv);
            }
            for (int index = 1; index + 1 < count; ++index) helper.AddTriangle(0, index, index + 1);
        }
    }
}
