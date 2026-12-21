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

        float Axis(Vector2 point) => .5f * (point.y + (fromRight ? 1 - point.x : point.x));

        protected override void OnPopulateMesh(VertexHelper helper)
        {
            helper.Clear();
            if (fill <= 0) return;
            int count = 0;
            for (int index = 0; index < 4; ++index)
            {
                Vector2 start = corners[index], end = corners[(index + 1) % 4];
                float a = Axis(start), b = Axis(end);
                if (a <= fill) clipped[count++] = start;
                if ((a < fill && b > fill) || (a > fill && b < fill))
                    clipped[count++] = Vector2.LerpUnclamped(start, end, (fill - a) / (b - a));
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
