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

    readonly Vector2[] zigzag = new Vector2[6];
    readonly Vector2[] underline = new Vector2[4];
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
        if (next.kind == Kind.Difficulty && !selected) PrepareUnderline();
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
            float duration = target.kind == Kind.PaperClip ? .36f : .12f;
            progress = motion.reducedMotion ? 1 : Mathf.Clamp01(elapsed / duration);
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

    void PrepareUnderline()
    {
        // 横坐标为文字框宽度的比例，纵坐标为距底边的像素数。入区时一次取样。
        float half = Range(.40f, .45f);
        float x = Range(-.028f, .028f);
        float y = Range(.1f, 1.5f);
        float slope = Range(-1.3f, 1.3f);
        float bow = Range(-1.15f, 1.65f);
        underline[0] = new Vector2(x - half, y - slope);
        underline[1] = new Vector2(x - Range(.10f,.20f), y + bow - .33f * slope);
        underline[2] = new Vector2(x + Range(.10f,.20f), y + bow + .33f * slope + Range(-.65f,.65f));
        underline[3] = new Vector2(x + half, y + slope);
    }

    protected override void OnPopulateMesh(VertexHelper vh)
    {
        vh.Clear();
        if (!target) return;
        switch (target.kind)
        {
            case Kind.Lamp: DrawLamp(vh); break;
            case Kind.PaperClip: LobbyClipGlint.Draw(vh, rectTransform, target, lit, progress, opacity); break;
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

    void DrawDifficulty(VertexHelper vh)
    {
        var ring = target.ring;
        Color red = lit ? new Color32(153, 23, 20, 255) : new Color32(215, 84, 74, 255);
        if (selected)
        {
            if (!ring.TryGetArrowHead(out var a, out var tip, out var b)) return;
            // 沿用原来的箭头转角。两翼提亮为朱红，尖端带一小段暖高光。
            var left = Local(ring.rectTransform, a);
            var apex = Local(ring.rectTransform, tip);
            var right = Local(ring.rectTransform, b);
            Color edge = lit ? new Color32(246,54,36,255) : new Color32(247,87,70,255);
            Color core = new Color32(255,174,108,255);
            edge.a = core.a = progress;
            Stroke(vh, left, apex, 3.85f, edge);
            Stroke(vh, apex, right, 3.85f, edge);
            Stroke(vh, Vector2.Lerp(left, apex, .56f), apex, 1.85f, core);
            Stroke(vh, apex, Vector2.Lerp(right, apex, .56f), 1.85f, core);
            return;
        }

        var label = ring.fitTarget;
        var rect = label.rect;
        red.a = .88f;
        Vector2 start = new Vector2(rect.center.x, rect.yMin);
        for (int i = 0; i < underline.Length - 1; ++i)
        {
            float t = Mathf.Clamp01(progress * 3 - i);
            if (t <= 0) break;
            var p = underline[i];
            var q = Vector2.Lerp(p, underline[i+1], t);
            Stroke(vh, Local(label, start + new Vector2(p.x * rect.width, p.y)),
                Local(label, start + new Vector2(q.x * rect.width, q.y)), 2.65f - .3f * i, red);
        }
    }

    // 每段 8 个条带顶点，两端用小半圆连接。边缘 1 px 羽化，无贴图、无逐帧临时数组。
    static void Stroke(VertexHelper vh, Vector2 a, Vector2 b, float width, Color ink)
    {
        Vector2 delta = b - a;
        if (!(a.sqrMagnitude < 1e10f && b.sqrMagnitude < 1e10f && delta.sqrMagnitude >= .001f)) return;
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
