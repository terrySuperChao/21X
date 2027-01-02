using UnityEngine;
using UnityEngine.UI;

// 字库 UV 可能旋转、分散在图集各处。按整行实际顶点计算局部坐标，随标题一起倾斜。
// 只在原 Graphic 重新生成网格时执行，不在播放过程中逐帧重建网格。
[DisallowMultipleComponent]
public sealed class BarrierTitleInkGraphic : BaseMeshEffect, IMaterialModifier
{
    BarrierTitleInk owner;
    int part;

    internal void Bind(BarrierTitleInk title, int index)
    {
        owner = title;
        part = index;
    }

    public Material GetModifiedMaterial(Material baseMaterial)
    {
        var active = owner ? owner.ActiveMaterial : null;
        return active ? active : baseMaterial;
    }

    public override void ModifyMesh(VertexHelper helper)
    {
        int count = helper.currentVertCount;
        if (!IsActive() || !owner || count == 0) return;
        UIVertex vertex = default;
        helper.PopulateUIVertex(ref vertex, 0);
        Vector2 lo = vertex.position, hi = lo;
        for (int i = 1; i < count; i++)
        {
            helper.PopulateUIVertex(ref vertex, i);
            lo = Vector2.Min(lo, vertex.position);
            hi = Vector2.Max(hi, vertex.position);
        }
        Vector2 size = hi - lo;
        if (!(size.x > .001f && size.y > .001f) || float.IsInfinity(size.x) || float.IsInfinity(size.y)) return;
        for (int i = 0; i < count; i++)
        {
            helper.PopulateUIVertex(ref vertex, i);
            // uv0.xy 始终保留原图集坐标。四个区间依次为文字、首枚花色、加号、末枚花色。
            vertex.uv0.z = (vertex.position.x - lo.x) / size.x;
            vertex.uv0.w = (vertex.position.y - lo.y) / size.y + part * 2;
            helper.SetUIVertex(vertex, i);
        }
    }
}
