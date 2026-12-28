using UnityEngine;
using UnityEngine.Pool;
using UnityEngine.UI;

/// <summary>放在描边和紫影之后，只把一份原字形印在最底层，避免把前面的效果也染成青色。</summary>
[DisallowMultipleComponent, RequireComponent(typeof(Text))]
public sealed class LobbyStartCyan : Shadow
{
    public override void ModifyMesh(VertexHelper vh)
    {
        if (!IsActive() || vh.currentVertCount == 0 || !(graphic is Text label)) return;

        // uGUI 的 Outline 和 Shadow 都把原字形留在末尾。按本次 Text 实际生成的四边形
        // 换算三角顶点数，换行、缺字和禁用前面的特效都不改变取法。
        int count = label.cachedTextGenerator.verts.Count / 4 * 6;
        if (count == 0 || count > vh.currentIndexCount || vh.currentIndexCount + count >= 65000) return;

        using (ListPool<UIVertex>.Get(out var source))
        using (ListPool<UIVertex>.Get(out var output))
        {
            vh.GetUIVertexStream(source);
            output.Capacity = Mathf.Max(output.Capacity, source.Count + count);
            Vector3 offset = effectDistance;
            Color32 ink = effectColor;
            for (int i = source.Count - count; i < source.Count; ++i)
            {
                UIVertex vertex = source[i];
                vertex.position += offset;
                Color32 tint = ink;
                if (useGraphicAlpha) tint.a = (byte)(ink.a * vertex.color.a / 255);
                vertex.color = tint;
                output.Add(vertex);
            }
            output.AddRange(source);
            vh.Clear();
            vh.AddUIVertexTriangleStream(output);
        }
    }
}
