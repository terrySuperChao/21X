using UnityEngine;
using UnityEngine.UI;

/// <summary>沿选中签原图的回形针绘制一条连续金属高光。仅初始化一次路径，按弧长移动亮区。</summary>
internal static class LobbyClipGlint
{
    // 原图左上为原点，z 表示可用的线芯半宽。最左弯与内侧针尖比长边窄。
    static readonly Vector3[] Guide = {
        new Vector3(26,77.5f,1.1f), new Vector3(20,79.3f,1.1f), new Vector3(17.5f,80.5f,.9f),
        new Vector3(15.7f,82.5f,.8f), new Vector3(14.6f,87.5f,.74f), new Vector3(16,91.5f,.86f),
        new Vector3(19.5f,95.5f,1.2f), new Vector3(26,101.5f,1.35f), new Vector3(34,107.5f,1.4f),
        new Vector3(40.5f,111.5f,1.45f), new Vector3(49.5f,117.5f,1.45f), new Vector3(57,122.5f,1.4f),
        new Vector3(64,127.5f,1.35f), new Vector3(69,129.5f,1.32f), new Vector3(73,129.5f,1.34f),
        new Vector3(77,127.5f,1.4f), new Vector3(80,124.5f,1.38f), new Vector3(81.5f,120.5f,1.35f),
        new Vector3(81.1f,116.5f,1.32f), new Vector3(79.5f,111.5f,1.27f), new Vector3(76,108.5f,1.3f),
        new Vector3(71.5f,105.5f,1.4f), new Vector3(62.5f,99.5f,1.4f), new Vector3(53.5f,94.5f,1.4f),
        new Vector3(48.5f,91.5f,1.3f), new Vector3(45,88.5f,1.1f), new Vector3(42.8f,87.5f,.76f)
    };

    struct Sample
    {
        public Vector2 point, normal;
        public float distance, radius;
    }

    const int Steps = 4;
    const int Bands = 9;
    static readonly Sample[] Path = BuildPath();

    static Sample[] BuildPath()
    {
        var path = new Sample[(Guide.Length - 1) * Steps + 1];
        for (int i = 0; i < path.Length; ++i)
        {
            int j = Mathf.Min(i / Steps, Guide.Length - 2);
            float t = (float)i / Steps - j;
            var a = Guide[Mathf.Max(0, j - 1)];
            var b = Guide[j];
            var c = Guide[j + 1];
            var d = Guide[Mathf.Min(Guide.Length - 1, j + 2)];
            Vector3 p = b + .5f * t * ((c - a) + t * (2*a - 5*b + 4*c - d + t * (-a + 3*b - 3*c + d)));
            path[i].point = new Vector2(p.x, -p.y);
            path[i].radius = p.z;
            if (i > 0) path[i].distance = path[i-1].distance + Vector2.Distance(path[i].point, path[i-1].point);
        }
        for (int i = 0; i < path.Length; ++i)
        {
            var tangent = path[Mathf.Min(i+1, path.Length-1)].point - path[Mathf.Max(i-1, 0)].point;
            path[i].normal = new Vector2(-tangent.y, tangent.x).normalized;
        }
        return path;
    }

    public static void Draw(VertexHelper vh, RectTransform surface, LobbyHoverTarget target,
        bool lit, float progress, float opacity)
    {
        var paper = target.paper;
        Vector2 corner = new Vector2(paper.rect.xMin, paper.rect.yMax + target.clipOffsetY);
        var matrix = surface.worldToLocalMatrix * paper.localToWorldMatrix;
        float length = Path[Path.Length-1].distance;
        float center = Mathf.Lerp(-15, length + 28, progress);
        // 亮点绕过下弯后，针身逐渐回到切图原色，停留只在内侧针尖保留一小段反光。
        float settle = Mathf.SmoothStep(0, 1, Mathf.InverseLerp(.68f, .94f, progress));
        Color rim = lit ? new Color32(255,199,108,255) : new Color32(110,218,255,255);
        Color silver = lit ? new Color32(255,249,219,255) : new Color32(202,243,255,255);
        for (int i = 0; i < Path.Length; ++i)
        {
            var s = Path[i];
            float delta = s.distance - center;
            float flare = 1 - Mathf.SmoothStep(0, 1, Mathf.Abs(delta) / 27);
            float specular = 1 - Mathf.SmoothStep(0, 1, Mathf.Abs(delta) / 11);
            float tip = settle * (1 - Mathf.SmoothStep(0, 1, Mathf.InverseLerp(3, 9, length - s.distance)));
            flare = Mathf.Max(flare, tip);
            specular = Mathf.Max(specular, tip);
            float sheen = .5f + .5f * Mathf.Cos(s.distance * .128f + 1.3f);
            float baseAlpha = (.43f + .34f * sheen) * (1 - settle);
            float alpha = opacity * Mathf.Clamp01(Mathf.Min(s.distance, length - s.distance) / .85f);
            float core = Mathf.Lerp(baseAlpha, 1, flare) * alpha;
            float glow = (.16f * flare + .28f * specular) * alpha;
            float r = s.radius * (.72f + .28f * flare);
            Vector2 p = matrix.MultiplyPoint3x4(corner + s.point);
            Vector2 n = matrix.MultiplyVector(s.normal);
            if (!(p.sqrMagnitude < 1e10f && n.sqrMagnitude > 0 && n.sqrMagnitude < 1e6f))
            {
                vh.Clear();
                return;
            }
            Color highlight = Color.Lerp(silver, Color.white, specular);
            int first = vh.currentVertCount;
            Add(vh, p - n * (r+3), rim, 0);
            Add(vh, p - n * (r+.85f), rim, glow);
            Add(vh, p - n * r, rim, .52f * core);
            Add(vh, p - n * (.55f*r), highlight, core);
            Add(vh, p, highlight, core);
            Add(vh, p + n * (.55f*r), silver, (.52f + .48f * flare) * core);
            Add(vh, p + n * r, rim, (.12f + .58f * flare) * core);
            Add(vh, p + n * (r+.85f), rim, glow);
            Add(vh, p + n * (r+3), rim, 0);
            if (i == 0) continue;
            for (int v = first; v < first + Bands - 1; ++v)
            {
                vh.AddTriangle(v-Bands, v-Bands+1, v);
                vh.AddTriangle(v, v-Bands+1, v+1);
            }
        }
    }

    static void Add(VertexHelper vh, Vector2 point, Color color, float alpha)
    {
        color.a = alpha;
        vh.AddVert(point, color, Vector2.zero);
    }
}
