using Miscalculation.CharacterLobby;
using Miscalculation.HallMotion;
using UnityEngine;
using UnityEngine.UI;
using Kind = LobbyHoverTarget.Kind;

/// <summary>大厅同一时刻只显示一处悬停笔迹。开关两态都复用桌面光场，不参与射线检测。</summary>
[DisallowMultipleComponent, RequireComponent(typeof(CanvasRenderer))]
public sealed class LobbyHoverInk : MaskableGraphic
{
    public LobbyController lobby;
    public MenuScribbleSettings palette;
    public HallMotionSettings motion;

    [Tooltip("只借用静态桌面物件的光场材质。不要绑定带显隐动画的筹码或工具。")]
    public LobbySceneItem lightingSource;

    const int Legs = 3;
    const float GlintDuration = .36f;
    readonly Vector2[] zigzag = new Vector2[2 * (Legs + 1)];
    readonly Vector2[] underline = new Vector2[4];
    readonly Pen[] strokes = new Pen[2 * Legs];
    bool cyanFirst;
    System.Random random;
    LobbyHoverTarget target;
    bool lit, fading, selected;
    float start, progress, opacity, sweepInterval;

    protected override void Awake()
    {
        base.Awake();
        raycastTarget = false;
        random = new System.Random(unchecked(System.Environment.TickCount * 397) ^ GetInstanceID());
    }

    protected override void OnDisable()
    {
        material = null;
        target = null;
        base.OnDisable();
    }

    internal void Show(LobbyHoverTarget next)
    {
        if (!isActiveAndEnabled || !lobby || lobby.Current == null || lobby.Transitioning) return;
        target = next;
        selected = next.ring && next.ring.IsSelected;
        lit = lobby.Current.lampOn;
        // 光场在 Shader 内按笔迹本身的屏幕坐标取样。只读共享材质，保持原有主纹理。
        material = next.kind == Kind.Lamp && lightingSource && lightingSource.target
            ? lightingSource.target.material : null;
        if (next.kind == Kind.Lamp) PrepareZigzag();
        if (next.kind == Kind.Difficulty && !selected) PrepareUnderline();
        start = Time.unscaledTime;
        if (next.kind == Kind.PaperClip) sweepInterval = Range(3, 6);
        progress = motion.reducedMotion ? 1f : 0f;
        opacity = 1;
        fading = false;
        SetVerticesDirty();
    }

    internal void Hide(LobbyHoverTarget owner, bool immediate)
    {
        if (owner != target) return;
        if (immediate || owner.kind != Kind.PaperClip || progress >= 1 || motion.reducedMotion)
        {
            target = null;
            material = null;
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
        else if (target.kind == Kind.PaperClip)
        {
            // 从本次起笔算到下次起笔，间歇期清空网格，不重复重建或补播。
            if (motion.reducedMotion)
            {
                if (progress >= 1) return;
                progress = 1;
            }
            else if (elapsed >= sweepInterval)
            {
                start = Time.unscaledTime;
                sweepInterval = Range(3, 6);
                progress = 0;
            }
            else
            {
                if (progress >= 1) return;
                progress = Mathf.Clamp01(elapsed / GlintDuration);
            }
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
        // 两笔各自起落、各自折返。让中间区域交叠，转角始终只用这一笔的颜色。
        cyanFirst = random.Next(2) == 0;
        float tilt = Range(.05f, .21f);
        float side = random.Next(2) == 0 ? -1 : 1;
        for (int stroke = 0; stroke < 2; ++stroke)
        {
            if (stroke == 1 && random.Next(2) == 0) side = -side;
            float slope = tilt + Range(-.08f, .08f);
            float top = stroke == 0 ? 15 : 5;
            float drift = Range(-2, 2);
            int offset = stroke * (Legs + 1);
            for (int i = 0; i <= Legs; ++i)
            {
                float reach = i == 0 ? Range(11, 18) : i == Legs ? Range(20, 26) : Range(16, 23);
                float x = side * reach;
                float y = top - 6.7f * i + Range(-2.8f, 2.8f) + slope * x;
                zigzag[offset + i] = new Vector2(x + drift, y);
                side = -side;
            }
        }

        // 每次入区决定哪一两笔略带手腕偏转，悬停途中不重新取样。
        int first = random.Next(strokes.Length);
        int second = random.Next(3) == 0 ? (first + 3) % strokes.Length : -1;
        for (int i = 0; i < strokes.Length; ++i)
        {
            bool uneven = i == first || i == second;
            float sign = random.Next(2) == 0 ? 1 : -1;
            strokes[i] = new Pen {
                bend = uneven ? sign * Range(1.1f, 2.2f) : Range(-.35f, .35f),
                wobble = uneven ? -sign * Range(.52f, 1.18f) : Range(-.22f, .22f),
                width = Range(3.05f, 4.3f)
            };
        }
    }

    void PrepareUnderline()
    {
        // 横坐标为文字框宽度的比例，纵坐标为距底边的像素数。入区时一次取样。
        float half = Range(.375f, .47f);
        float x = Range(-.03f, .03f);
        float y = Range(-.65f, 1.6f);
        float slope = Range(-2.2f, 2.2f);
        float bow = Range(-1.85f, 2.1f);
        underline[0] = new Vector2(x - half, y - slope);
        underline[1] = new Vector2(x - Range(.10f,.20f), y + bow - .33f * slope);
        float bend = Mathf.Clamp(y + bow + .33f * slope + Range(-.9f,.9f), -3.6f, 4.1f);
        underline[2] = new Vector2(x + Range(.10f,.20f), bend);
        underline[3] = new Vector2(x + half, y + slope);
    }

    protected override void OnPopulateMesh(VertexHelper vh)
    {
        vh.Clear();
        if (!target) return;
        switch (target.kind)
        {
            case Kind.Lamp: DrawLamp(vh); break;
            case Kind.PaperClip:
                if (progress < 1) LobbyClipGlint.Draw(vh, rectTransform, target, lit, progress, opacity);
                break;
            case Kind.Difficulty: DrawDifficulty(vh); break;
        }
    }

    Vector2 Local(RectTransform rect, Vector2 p) => rectTransform.InverseTransformPoint(rect.TransformPoint(p));

    void DrawLamp(VertexHelper vh)
    {
        var button = (RectTransform)target.transform;
        // 开关中心在命中框中心右侧 9 px，所有点都在原命中区域内。
        Vector2 center = Local(button, button.rect.center + new Vector2(9, 0));
        if (!(center.sqrMagnitude < 1e10f)) return;
        for (int stroke = 0; stroke < 2; ++stroke)
        {
            bool cyan = (stroke == 0) == cyanFirst;
            Color tint = !lit ? Color.white : cyan ? palette.cyanInk : palette.violetInk;
            for (int i = 0; i < Legs; ++i)
            {
                float end = Mathf.Clamp01(progress * Legs - i);
                if (end <= 0) break;
                DrawBrush(vh, center, stroke * Legs + i, end, tint);
            }
        }
    }

    struct Pen
    {
        public float bend, wobble, width;
    }

    // 在折返处压笔，最后一段沿行笔方向逐渐提锋。笔芯与抗锯齿边共用采样截面。
    void DrawBrush(VertexHelper vh, Vector2 center, int index, float end, Color tint)
    {
        const int slices = 16;
        int leg = index % Legs;
        bool last = leg == Legs - 1;
        var pen = strokes[index];
        int point = index + index / Legs;
        Vector2 a = center + zigzag[point];
        Vector2 delta = zigzag[point + 1] - zigzag[point];
        Vector2 normal = new Vector2(-delta.y, delta.x).normalized;
        for (int j = 0; j <= slices; ++j)
        {
            float t = Mathf.Min((float)j / slices, end);
            float wave = Mathf.Sin(Mathf.PI * t);
            float offset = wave * (pen.bend + pen.wobble * Mathf.Sin(3 * Mathf.PI * t));
            var p = a + delta * t + normal * offset;
            float width = Mathf.Lerp(3.9f, pen.width, wave) + .19f * Mathf.Sin(4 * Mathf.PI * t);
            if (leg == 0) width *= .13f + .87f * Mathf.SmoothStep(0, 1, t * 4);
            if (last)
            {
                // 末笔较晚提起，收至约 1.3 px 后用短圆端结束，避免留下过长的尖刺。
                float lift = Mathf.SmoothStep(0, 1, Mathf.InverseLerp(.54f, 1, t));
                width = Mathf.Lerp(width, 1.3f, lift);
                p += normal * (lift * lift * pen.wobble);
            }
            // 极细处只收覆盖率，整笔只在末端补一次圆头。
            float r = Mathf.Max(.055f, (width - .9f) * .5f);
            Color core = tint;
            core.a = Mathf.Clamp01(width * 1.28f);
            Color clear = tint;
            clear.a = 0;
            int first = vh.currentVertCount;
            vh.AddVert(p - normal * (r + .9f), clear, Vector2.zero);
            vh.AddVert(p - normal * r, core, Vector2.zero);
            vh.AddVert(p + normal * r, core, Vector2.zero);
            vh.AddVert(p + normal * (r + .9f), clear, Vector2.zero);
            if (j > 0)
            {
                for (int v = first; v < first+3; ++v)
                {
                    vh.AddTriangle(v-4, v-3, v);
                    vh.AddTriangle(v, v-3, v+1);
                }
            }
            if (last && t >= 1) RoundTurn(vh, p, tint, .2f);
            if (t >= end) break;
        }
        if (end >= 1 && !last) RoundTurn(vh, a + delta, tint);
    }

    static void RoundTurn(VertexHelper vh, Vector2 p, Color tint, float radius = 1.5f)
    {
        int first = vh.currentVertCount;
        var clear = tint;
        clear.a = 0;
        vh.AddVert(p, tint, Vector2.zero);
        for (int i = 0; i <= 10; ++i)
        {
            float angle = i * (2 * Mathf.PI / 10);
            var normal = new Vector2(Mathf.Cos(angle), Mathf.Sin(angle));
            int v = vh.currentVertCount;
            vh.AddVert(p + normal * radius, tint, Vector2.zero);
            vh.AddVert(p + normal * (radius + .9f), clear, Vector2.zero);
            if (i == 0) continue;
            vh.AddTriangle(first, v - 2, v);
            vh.AddTriangle(v - 2, v - 1, v);
            vh.AddTriangle(v, v - 1, v + 1);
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
