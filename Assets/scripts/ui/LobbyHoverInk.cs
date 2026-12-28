using Miscalculation.CharacterLobby;
using Miscalculation.HallMotion;
using UnityEngine;
using UnityEngine.UI;
using Kind = LobbyHoverTarget.Kind;

/// <summary>大厅同一时刻只显示一处悬停笔迹。使用 UI 默认材质，不参与射线检测。</summary>
[DisallowMultipleComponent, RequireComponent(typeof(CanvasRenderer))]
public sealed class LobbyHoverInk : MaskableGraphic
{
    public LobbyController lobby;
    public MenuScribbleSettings palette;
    public HallMotionSettings motion;

    // 153×174 选中签原图中回形针的外沿，坐标自左上角起。
    static readonly Vector2[] Clip = {
        new Vector2(19.5f,95.5f), new Vector2(26,101.5f), new Vector2(34,107.5f),
        new Vector2(40.5f,111.5f), new Vector2(49.5f,117.5f), new Vector2(57,122.5f),
        new Vector2(64,127.5f), new Vector2(69,129.5f), new Vector2(73,129.5f),
        new Vector2(77,127.5f), new Vector2(80,124.5f)
    };
    readonly Vector2[] zigzag = new Vector2[6];
    System.Random random;
    LobbyHoverTarget target;
    bool lit, fading, selected;
    float start, progress, opacity;

    protected override void Awake()
    {
        base.Awake();
        raycastTarget = false;
        random = new System.Random(unchecked(System.Environment.TickCount * 397) ^ GetInstanceID());
    }

    protected override void OnDisable()
    {
        target = null;
        base.OnDisable();
    }

    internal void Show(LobbyHoverTarget next)
    {
        if (!isActiveAndEnabled || !lobby || lobby.Current == null || lobby.Transitioning) return;
        target = next;
        selected = next.ring && next.ring.IsSelected;
        lit = lobby.Current.lampOn;
        if (next.kind == Kind.Lamp) PrepareZigzag();
        start = Time.unscaledTime;
        progress = motion.reducedMotion ? 1f : 0f;
        opacity = 1;
        fading = false;
        SetVerticesDirty();
    }

    internal void Hide(LobbyHoverTarget owner, bool immediate)
    {
        if (owner != target) return;
        if (immediate || owner.kind != Kind.PaperClip || motion.reducedMotion)
        {
            target = null;
            SetVerticesDirty();
            return;
        }
        fading = true;
        start = Time.unscaledTime;
    }

    void LateUpdate()
    {
        if (!target) return;
        if (lobby.Transitioning || UIMgr.Instance.HasAlert ||
            (target.kind == Kind.PaperClip && !target.selectedLabel.isActiveAndEnabled) ||
            (target.ring && target.ring.IsSelected != selected))
        {
            Hide(target, true);
            return;
        }

        float elapsed = Time.unscaledTime - start;
        if (fading)
        {
            opacity = Mathf.Clamp01(1 - elapsed / .08f);
            if (opacity <= 0) target = null;
        }
        else
        {
            if (selected && target.ring.IsPlaying) return;
            if (progress >= 1) return;
            progress = motion.reducedMotion ? 1 : Mathf.Clamp01(elapsed / .12f);
        }
        SetVerticesDirty();
    }

    float Range(float min, float max) => Mathf.Lerp(min, max, (float)random.NextDouble());

    void PrepareZigzag()
    {
        // 顶部和底部收短，中央两笔铺满。只在入区时抽取，来回折返保持清楚的间隔。
        float slope = Range(.19f, .34f);
        float step = Range(4.6f, 5.8f);
        float side = random.Next(2) == 0 ? -1 : 1;
        for (int i = 0; i < zigzag.Length; ++i)
        {
            float x = side * (i == 0 || i == 5 ? Range(10, 16) : Range(18, 23));
            zigzag[i] = new Vector2(x, (2.5f - i) * step + slope * x + Range(-.8f, .8f));
            side = -side;
        }
    }

    protected override void OnPopulateMesh(VertexHelper vh)
    {
        vh.Clear();
        if (!target) return;
        switch (target.kind)
        {
            case Kind.Lamp: DrawLamp(vh); break;
            case Kind.PaperClip: DrawClip(vh); break;
            case Kind.Difficulty: DrawDifficulty(vh); break;
        }
    }

    Vector2 Local(RectTransform rect, Vector2 p) => rectTransform.InverseTransformPoint(rect.TransformPoint(p));

    void DrawLamp(VertexHelper vh)
    {
        var button = (RectTransform)target.transform;
        // 底图上的开关中心位于原 100×100 点击框中心右侧 9 px。
        Vector2 center = Local(button, button.rect.center + new Vector2(9, 0));
        for (int layer = lit ? 0 : 1; layer <= 1; ++layer)
        {
            var tint = !lit ? Color.white : layer == 0 ? palette.cyanInk : palette.violetInk;
            Vector2 origin = center + (layer == 0 ? new Vector2(-1.3f, -1.65f) : Vector2.zero);
            for (int i = 0; i < zigzag.Length - 1; ++i)
            {
                float t = Mathf.Clamp01(progress * (zigzag.Length - 1) - i);
                if (t <= 0) break;
                Vector2 a = origin + zigzag[i];
                Vector2 b = origin + Vector2.Lerp(zigzag[i], zigzag[i + 1], t);
                float width = layer == 0 ? 2.3f : (i == 0 || i == 4 ? 3.1f : 3.8f);
                Stroke(vh, a, b, width, tint);
            }
        }
    }

    void DrawClip(VertexHelper vh)
    {
        var paper = target.paper;
        var corner = new Vector2(paper.rect.xMin, paper.rect.yMax + target.clipOffsetY);
        Color metal = lit ? new Color32(255, 243, 196, 255) : new Color32(183, 252, 255, 255);
        // 一道窄反光顺着黑色金属边缘扫过，停留时只保留细亮边。
        for (int i = 0; i < Clip.Length - 1; ++i)
        {
            Vector2 a = corner + new Vector2(Clip[i].x, -Clip[i].y);
            Vector2 b = corner + new Vector2(Clip[i+1].x, -Clip[i+1].y);
            float shine = Mathf.Clamp01(1 - Mathf.Abs(i - (progress * 13 - 1.5f)) * .55f);
            metal.a = opacity * (.38f + .62f * shine);
            Stroke(vh, Local(paper, a), Local(paper, b), 1.15f + shine, metal);
        }
    }

    void DrawDifficulty(VertexHelper vh)
    {
        var ring = target.ring;
        Color red = lit ? new Color32(153, 23, 20, 255) : new Color32(215, 84, 74, 255);
        if (selected)
        {
            if (!ring.TryGetArrowHead(out var a, out var tip, out var b)) return;
            red.a = .86f * progress;
            var apex = Local(ring.rectTransform, tip);
            Stroke(vh, Local(ring.rectTransform, a), apex, 2.4f, red);
            Stroke(vh, apex, Local(ring.rectTransform, b), 2.4f, red);
            return;
        }

        var label = ring.fitTarget;
        float half = label.rect.width * .43f;
        var left = new Vector2(label.rect.center.x - half, label.rect.yMin + 1);
        var mid = left + new Vector2(half, 1.3f);
        var right = left + new Vector2(2 * half, -.5f);
        red.a = .88f;
        Stroke(vh, Local(label, left), Local(label, Vector2.Lerp(left, mid, progress * 2)), 2.6f, red);
        if (progress > .5f)
            Stroke(vh, Local(label, mid), Local(label, Vector2.Lerp(mid, right, progress * 2 - 1)), 2.1f, red);
    }

    // 每段 8 个条带顶点，两端用小半圆连接。边缘 1 px 羽化，无贴图、无逐帧临时数组。
    static void Stroke(VertexHelper vh, Vector2 a, Vector2 b, float width, Color ink)
    {
        Vector2 delta = b - a;
        if (delta.sqrMagnitude < .001f) return;
        Vector2 dir = delta.normalized;
        Vector2 normal = new Vector2(-dir.y, dir.x);
        float r = .5f * (width - 1);
        var clear = ink;
        clear.a = 0;
        int first = vh.currentVertCount;
        for (int i = 0; i < 4; ++i)
        {
            float distance = i == 0 ? -r - 1 : i == 1 ? -r : i == 2 ? r : r + 1;
            Color tint = i == 0 || i == 3 ? clear : ink;
            vh.AddVert(a + normal * distance, tint, Vector2.zero);
            vh.AddVert(b + normal * distance, tint, Vector2.zero);
            if (i == 0) continue;
            int v = first + i * 2;
            vh.AddTriangle(v - 2, v, v - 1);
            vh.AddTriangle(v, v + 1, v - 1);
        }

        for (int side = 0; side < 2; ++side)
        {
            Vector2 origin = side == 0 ? a : b;
            Vector2 axis = side == 0 ? -dir : dir;
            int center = vh.currentVertCount;
            vh.AddVert(origin, ink, Vector2.zero);
            for (int i = 0; i <= 4; ++i)
            {
                float angle = i * (Mathf.PI / 4);
                Vector2 unit = axis * Mathf.Sin(angle) + normal * Mathf.Cos(angle);
                int v = vh.currentVertCount;
                vh.AddVert(origin + r * unit, ink, Vector2.zero);
                vh.AddVert(origin + (r + 1) * unit, clear, Vector2.zero);
                if (i == 0) continue;
                vh.AddTriangle(center, v - 2, v);
                vh.AddTriangle(v - 2, v - 1, v);
                vh.AddTriangle(v, v - 1, v + 1);
            }
        }
    }
}
