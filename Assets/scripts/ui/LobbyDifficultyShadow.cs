using UnityEngine;
using UnityEngine.UI;

/// <summary>大厅选中难度的近实心外投影。和原文字共用网格及材质，切换难度才需更新。</summary>
[RequireComponent(typeof(Text))]
public sealed class LobbyDifficultyShadow : Shadow
{
    // 设计稿的模糊半径 3 px、扩展 98%，沿圆周铺开投影，避免四角描边的缺口。
    private const int Samples = 12;
    private const float Radius = 3f * .98f;

    public override void ModifyMesh(VertexHelper vh)
    {
        if (!IsActive() || vh.currentVertCount == 0) return;

        var vertices = UnityEngine.Pool.ListPool<UIVertex>.Get();
        try
        {
            vh.GetUIVertexStream(vertices);
            int count = vertices.Count;
            // 每个采样只复制原字形，保留最后一份原色文字。过长的替代文本回落到普通投影。
            int steps = count * (Samples + 2) < 65000 ? Samples : 0;
            vertices.Capacity = Mathf.Max(vertices.Capacity, count * (steps + 2));
            Vector2 offset = effectDistance;
            var scale = transform.localScale;
            float sx = Mathf.Max(.01f, Mathf.Abs(scale.x));
            float sy = Mathf.Max(.01f, Mathf.Abs(scale.y));
            for (int i = 0; i <= steps; ++i)
            {
                Vector2 delta = offset;
                if (i < steps)
                {
                    float a = i * (2f * Mathf.PI / Samples);
                    delta += Radius * new Vector2(Mathf.Cos(a), Mathf.Sin(a));
                }
                ApplyShadowZeroAlloc(vertices, effectColor, i * count, (i + 1) * count, delta.x / sx, delta.y / sy);
            }
            vh.Clear();
            vh.AddUIVertexTriangleStream(vertices);
        }
        finally
        {
            UnityEngine.Pool.ListPool<UIVertex>.Release(vertices);
        }
    }
}
