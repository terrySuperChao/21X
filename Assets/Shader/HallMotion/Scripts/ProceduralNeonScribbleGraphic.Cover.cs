using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace Miscalculation.HallMotion
{
    // 沿用菜单的输入和确认时序。新移入时读取参数，整次按下和收束复用同一组笔迹。
    public sealed partial class ProceduralNeonScribbleGraphic
    {
        private const float CoverMargin = 480f;
        private const int CoverStrokeLimit = 9;
        private const int CoverPointLimit = 100;
        private const float ReferenceDurationMs = 240f;
        private CoverSamples[] coverSamples;
        private int strokeCount;
        private float glowAlpha, outlinePixels, featherPixels;

        // 每个按钮首次使用时分配，后续移入复用。累计弧长使小圈和长扫笔的画速不依赖控制点密度。
        private sealed class CoverSamples
        {
            public float delayMs, durationMs, width;
            public Color color;
            public bool cyan;
            public readonly List<Vector2> points = new List<Vector2>(CoverPointLimit);
            public readonly float[] length = new float[CoverPointLimit];
            public readonly float[] radius = new float[CoverPointLimit];
            public readonly Vector2[] normal = new Vector2[CoverPointLimit];

            public bool Finite(int i)
            {
                return HallMotionRuntimeGuards.IsFinite(length[i]) && HallMotionRuntimeGuards.IsFinite(radius[i])
                    && HallMotionRuntimeGuards.IsFinite(normal[i]);
            }
        }

        // 以封面「继续」的字面中心为原点，把稿件坐标转换到按钮自身空间，避免重复叠加 10° 倾角。
        // 整笔先做同一组变形，再沿弧长铺网格。移动控制柄而非逐点加噪声，保持回环流畅。
        private struct BrushPose
        {
            public float stretch, rise, shear, bend, offset, reach, weight, drag, lowerLimit;

            public Vector2 Local(float x, float y)
            {
                float dx = x - 226f, dy = 486.5f - y;
                float u = 0.98480775f * dx + 0.17364818f * dy;
                float v = 0.98480775f * dy - 0.17364818f * dx;
                float t = u / 230f;
                float along = u * stretch + reach * t * t + drag * v;
                float across = v * rise + shear * t + bend * t * t + offset;
                // 字背区域给相邻菜单留出净空；左右伸出的弧线仍可充分舒展。
                float safe = across < 0f ? lowerLimit : 46f;
                safe += Mathf.Max(0f, Mathf.Abs(along) - 100f) * 0.23f;
                float over = Mathf.Abs(across) - safe;
                if (over > 0f) across = Mathf.Sign(across) * (safe + over / (1f + over * 0.25f));
                return new Vector2(along, across);
            }
        }

        private void GenerateCover(uint seed, float textWidth)
        {
            animationDurationSeconds = settings.durationMs * 0.001f;
            float timeScale = settings.durationMs / ReferenceDurationMs;
            glowAlpha = settings.glowPercent / 100f;
            outlinePixels = settings.outlinePixels;
            featherPixels = settings.featherPixels;
            float variation = settings.variation;
            if (variation == 0f) seed = 0;
            if (coverSamples == null) coverSamples = new CoverSamples[CoverStrokeLimit];
            // Seed 0 是可重现的封面原稿。正式交互只产生非零种子，不消耗玩法随机序列。
            XorShift32 rng = new XorShift32(seed ^ 0x7f4a7c15u);
            rng.Next();
            rng.Next();
            float Sample() => seed == 0 ? 0f : (float)rng.Next() * 2f - 1f;
            float J(float range) => Sample() * range * variation;
            float stretch = Mathf.Clamp(1f + (textWidth - 120f) / 425f, 0.82f, 3f);
            // 长文本中心向右移动，倾斜后的左下方离下一行更近。
            float longLabel = Mathf.InverseLerp(120f, 216f, textWidth);
            float lowerLimit = Mathf.Lerp(46f, 35f, longLabel);
            float lean = J(6f);
            float density = J(0.10f);
            float lift = J(3f);
            float hook = J(1f);
            float loop = J(1f);
            float sweep = J(1f);
            // 保留原来的两次抽样顺序和默认概率，造型幅度不改变笔数分布。
            bool skipViolet = Sample() > 0.58f;
            bool extraCyan = Sample() > 0.28f;
            if (seed != 0 && settings.strokeCountMode != MenuScribbleSettings.CountMode.Random)
            {
                skipViolet = settings.strokeCountMode == MenuScribbleSettings.CountMode.Seven;
                extraCyan = settings.strokeCountMode == MenuScribbleSettings.CountMode.Nine;
            }

            CoverSamples line = null;
            BrushPose pose = default;
            Vector2 previous = default;
            float previousWidth = 0f;
            // 长弧伸出字面很远，只用文字周围的笔迹估算重心，在左右边缘平滑减权。
            float halfText = textWidth * 0.5f;
            float ink = 0f, inkMoment = 0f;
            void Begin(bool cyan, float start, float end, float x, float y, float diameter)
            {
                int i = strokeCount++;
                line = coverSamples[i] ?? (coverSamples[i] = new CoverSamples());
                line.points.Clear();
                line.color = cyan ? settings.cyanInk : settings.violetInk;
                line.cyan = cyan;
                line.delayMs = start * timeScale;
                line.durationMs = (end - start) * timeScale;
                pose = new BrushPose {
                    stretch = stretch * (1f + J(0.10f)), rise = 1f + density + J(0.095f),
                    shear = lean + J(6f), bend = J(7f), offset = lift + J(5f),
                    reach = J(15f), weight = (1f + J(0.14f)) * settings.widthMultiplier, drag = J(0.38f), lowerLimit = lowerLimit
                };
                line.width = diameter * pose.weight;
                previous = pose.Local(x,y);
                previousWidth = diameter;
                line.points.Add(previous);
                line.radius[0] = line.width * 0.5f;
                line.length[0] = 0f;
            }

            // 每段 8～16 个采样点。短而急的弯使用更密的采样，沿笔势平滑改变笔压。
            void Curve(float ax, float ay, float bx, float by, float x, float y, float diameter, int steps = 12)
            {
                SampleCurve(pose.Local(ax,ay), pose.Local(bx,by), pose.Local(x,y), diameter, steps);
            }

            void SampleCurve(Vector2 a, Vector2 b, Vector2 end, float diameter, int steps, float bias = 0f)
            {
                var points = line.points;
                for (int n = 1; n <= steps && points.Count < CoverPointLimit; n++)
                {
                    // 细回环把现有采样点集中到转弯处，起止点和弧长驱动的笔速不变。
                    float u = (float)n / steps;
                    float t = u + bias * u * (1f - u), s = 1f - t;
                    Vector2 p = previous * (s*s*s) + a * (3f*s*s*t) + b * (3f*s*t*t) + end * (t*t*t);
                    int k = points.Count;
                    Vector2 delta = p - points[k-1];
                    float distance = delta.magnitude;
                    if (distance < 0.001f) continue;
                    Vector2 normal = new Vector2(-delta.y,delta.x) / distance;
                    line.normal[k] = normal;
                    line.normal[k-1] = k > 1 ? (line.normal[k-1] + normal).normalized : normal;
                    line.length[k] = line.length[k-1] + distance;
                    line.radius[k] = Mathf.Lerp(previousWidth, diameter, t*t*(3f-2f*t)) * pose.weight * 0.5f;
                    if (seed != 0)
                    {
                        Vector2 mid = (points[k-1] + p) * 0.5f;
                        float weight = Mathf.Clamp01((halfText + 24f - Mathf.Abs(mid.x)) / 24f);
                        float area = weight * distance * (line.radius[k-1] + line.radius[k]);
                        ink += area;
                        inkMoment += mid.y * area;
                    }
                    points.Add(p);
                }
                previous = end;
                previousWidth = diameter;
            }

            // 先扫两条不等长的入画弧。下方紫线藏入字背，青线在右上回绕。
            Begin(false, 0, 68, -55, 503 + sweep * 19, 7);
            Curve(-3, 524, 70, 521, 121, 504, 9);
            Curve(150, 496, 181, 485, 213, 476, 8, 8);
            Curve(248, 460, 288, 452, 333, 446, 3);
            Begin(true, 4, 108, -54, 485 + sweep * 32, 7.5f);
            Curve(12, 514, 105, 484 + sweep * 18, 222, 460, 8);
            Curve(300, 439, 361 + hook*22, 422 + sweep*12, 379 + hook*22, 429 + sweep*11, 6);
            Curve(397 + hook*22, 436 + sweep*9, 375, 461, 345, 471, 8);
            Curve(303, 486, 212, 508, 155, 520, 1);

            // 青色扁环反向穿过文字，中段加压。回笔紧贴而不复制去笔轨迹。
            Begin(true, 32, 139, 104 + J(26), 454 + J(12), 5.5f);
            Curve(149, 493, 224, 472, 282, 457, 8);
            Curve(320, 447, 347 + hook*13, 442, 360 + hook*16, 445, 8);
            Curve(378 + hook*16, 449, 327, 454, 290, 466, 9);
            Curve(221, 488, 155, 504, 124 + sweep*26, 511, 6);
            Curve(116 + sweep*26, 513, 118 + sweep*26, 515, 124 + sweep*26, 516, 5, 8);
            Curve(151, 522, 206, 523, 224, 516, 1.2f);
            if (!skipViolet)
            {
                Begin(false, 70, 145, 169, 525, 1);
                Curve(256, 497, 334, 489, 376, 471, 5.5f);
                Curve(399, 460, 385, 449, 359, 452, 3);
                Curve(314, 454, 242, 478, 219, 482, 0.4f);
            }
            // 较小的回勾在大圈内部。下笔和挑回各有独立的笔压。
            Begin(true, 86, 169, 137, 537, 1);
            Curve(235, 510, 366, 484, 384, 463, 7);
            Curve(403, 439, 359, 445, 269, 474, 7);
            Curve(221, 490, 299, 507, 343 + hook*15, 502, 4.5f);
            Curve(372 + hook*15, 500, 349, 489, 330, 496, 2.5f);

            // 紫色外圈的大小、拐点和尾长联动，保持右上角的留白。
            Begin(false, 57, 193, -55, 522 + J(22), 5);
            Curve(39, 540, 173, 488, 278, 449, 7.5f);
            Curve(349, 423, 410 + loop*31, 405 - loop*15, 440 + loop*30, 409 - loop*14, 6.5f);
            Curve(469 + loop*30, 414 - loop*12, 448 + loop*18, 447 + sweep*15, 397 + loop*10, 468 + sweep*8, 7, 16);
            Curve(357, 486 + sweep*5, 268, 517, 187, 524, 5.5f);
            Curve(162, 527, 151, 523, 205, 506, 0.5f, 8);

            Begin(false, 117, 207, 414 + J(24), 425 + J(12), 5);
            Curve(401, 446, 315, 470, 227, 495, 7.5f);
            Curve(172, 511, 137, 520, 105, 530, 5);
            Curve(84, 536, 70, 539, 50 + J(36), 545 + J(10), 0.3f, 8);
            if (extraCyan)
            {
                Begin(true, 134, 211, 176, 488, 1);
                // 回环缩短时，固定的控制柄会越过转折点，形成多余的折返。
                // 先应用随机形变和边界约束，再在转折点两侧放置等长、共线的控制柄。
                Vector2 approach = pose.Local(227, 450);
                Vector2 turn = pose.Local(328 + hook * 39, 447);
                Vector2 departure = pose.Local(219, 506);
                Vector2 tangent = (departure - approach) * 0.375f;
                SampleCurve(approach, turn - tangent, turn, 4f, 12, 0.8f);
                SampleCurve(turn + tangent, departure, pose.Local(153, 500), 0.4f, 12, -0.8f);
            }
            // 最后一笔沿字底探出，提笔后逐渐收尖。
            float tip = J(38f);
            Begin(true, 159, 240, 260, 514, 0.6f);
            Curve(209, 521, 120 + tip, 542, 93 + tip, 548, 5.5f);
            Curve(90 + tip, 548.6f, 90 + tip, 551.1f, 93 + tip, 550.8f, 5.7f, 12);
            Curve(124 + tip, 548, 173, 541, 222, 533, 5.6f);
            Curve(289, 522, 359, 507, 408 + J(40), 497 + J(8), 0.25f);

            // 固定封面原稿不动。随机笔迹只在生成时整组平移一次，不改笔势、弧长和法线。
            // 字面与黑影遮住部分上弧，短标题下方的收笔露出更多，额外补偿 1 个设计像素。
            if (seed == 0 || ink <= 0f) return;
            float target = Mathf.Lerp(3.5f, 2.5f, longLabel);
            float shift = Mathf.Clamp(target - inkMoment / ink, -5f, 10f);
            for (int i = 0; i < strokeCount; i++)
            {
                var points = coverSamples[i].points;
                for (int j = 0; j < points.Count; j++)
                    points[j] += Vector2.up * shift;
            }
        }

        private void BreatheCover()
        {
            // 定稿后仅调颜色，保留 CanvasRenderer 正在做的淡入淡出，不再逐帧重建网格。
            float phase = (Time.unscaledTime - settledAt) / Mathf.Max(0.1f, interactionSettings.glowBreathPeriodSeconds);
            float wave = 0.5f - 0.5f * Mathf.Cos(phase * 2f * Mathf.PI);
            TintCover(1f - 0.045f * Mathf.Clamp01(interactionSettings.glowBreathAmount) * wave);
        }

        private void TintCover(float value)
        {
            Color tint = canvasRenderer.GetColor();
            if (Mathf.Approximately(tint.r, value)) return;
            canvasRenderer.SetColor(new Color(value, value, value, tint.a));
        }

        // 两遍共用一次 uGUI 提交。悬停先淡光再线芯，按住先反色边再线芯。
        // 顶点上界 9 笔 × 2 层 × (100 个截面 × 4 + 两端各 27) = 8172。
        private void DrawCover(VertexHelper helper, float elapsedMs, float collapse)
        {
            if (collapse >= 0.999f || !HallMotionRuntimeGuards.IsFinite(elapsedMs)) return;
            pressedPixel = ScreenPixelInLocalUnits();
            for (int layer = 0; layer < 2; layer++)
            {
                for (int i = 0; i < strokeCount; i++)
                {
                    var path = coverSamples[i];
                    float t = Mathf.Clamp01((elapsedMs - path.delayMs) / path.durationMs);
                    if (t <= 0f || path.points.Count < 2) continue;
                    // 略微加速后甩出，末尾减速，但不在每一个贝塞尔接点停笔。
                    float progress = Mathf.Lerp(t, SmoothStep01(t), 0.38f);
                    DrawCoverLayer(helper, path, progress, 1f - collapse, layer == 0);
                }
            }
        }

        // 彩色细线保留窄亮芯，每侧用一个屏幕像素过渡，避免三角形羽化把线芯摊薄。
        // 补偿量随笔压降低而增加，线宽趋零时透明度仍然归零，不截断尖端。
        private static void FilterFineInk(float pixel, ref float radius, ref float feather, ref Color ink)
        {
            const float coreRadius = 0.9f;
            const float blendEnd = 1.5f;
            if (radius >= blendEnd * pixel) return;
            float width = radius / pixel;
            float blend = SmoothStep01((width - coreRadius) / (blendEnd - coreRadius));
            feather = Mathf.Lerp(0.5f * pixel, feather, blend);
            if (width >= coreRadius) return;

            float pressure = width / coreRadius;
            float lift = 1f - pressure;
            ink.a *= pressure * (1f + 0.6f * lift * lift);
            radius = coreRadius * pixel;
        }

        private void DrawCoverLayer(VertexHelper helper, CoverSamples path, float progress, float scale, bool under)
        {
            int last = path.points.Count - 1;
            float limit = path.length[last] * progress;
            float pixel = pressedPixel;
            bool glow = under && !monochrome;
            Color color = ResolveStrokeColor(path);
            if (glow) color.a = glowAlpha;
            else if (under) color = ResolveStrokeOutlineColor(color);
            float border = under && monochrome ? outlinePixels * pixel : 0f;
            float baseFeather = pixel * (glow ? 4.5f : monochrome ? featherPixels : 0.63f);
            bool filterInk = !under && !monochrome;
            UIVertex v = UIVertex.simpleVert;
            for (int j = 0; j <= last; j++)
            {
                Vector2 pos = path.points[j];
                Vector2 normal = path.normal[j];
                float radius = path.radius[j];
                bool tip = path.length[j] >= limit || j == last;
                if (tip && j > 0 && path.length[j] > limit)
                {
                    float f = Mathf.InverseLerp(path.length[j-1], path.length[j], limit);
                    pos = Vector2.Lerp(path.points[j-1], pos, f);
                    normal = Vector2.Lerp(path.normal[j-1], normal, f).normalized;
                    radius = Mathf.Lerp(path.radius[j-1], radius, f);
                }
                if (!HallMotionRuntimeGuards.IsFinite(pos) || !HallMotionRuntimeGuards.IsFinite(normal)
                    || !HallMotionRuntimeGuards.IsFinite(radius)) return;
                pos *= scale;
                radius = radius * scale + border;
                float feather = baseFeather;
                Color sectionColor = color;
                if (filterInk) FilterFineInk(pixel, ref radius, ref feather, ref sectionColor);
                float outer = radius + feather;
                float inner = glow ? radius : Mathf.Max(0f, radius - feather);
                Color ink = glow ? color : PressedCoverage(sectionColor, radius, feather);
                // 只收弱极细段的光晕，粗笔仍使用面板中的完整辉光强度。
                if (glow && radius < pixel)
                    ink.a *= 0.5f + 0.5f * SmoothStep01(radius / pixel);
                Color clear = ClearAlpha(color);
                int start = helper.currentVertCount;
                AddCoverageVertex(helper, ref v, pos, normal, outer, clear, 0f, 0f);
                AddCoverageVertex(helper, ref v, pos, normal, inner, ink, 0f, 0.333f);
                AddCoverageVertex(helper, ref v, pos, normal, -inner, ink, 0f, 0.667f);
                AddCoverageVertex(helper, ref v, pos, normal, -outer, clear, 0f, 1f);
                if (j > 0)
                {
                    for (int k = start; k < start + 3; k++)
                    {
                        helper.AddTriangle(k-4, k, k-3);
                        helper.AddTriangle(k, k+1, k-3);
                    }
                }
                if (!tip) continue;
                if (!glow)
                {
                    // 圆帽仅用于真实起点及活动笔尖。曲线内部没有分段封口。
                    Vector2 n = path.normal[0];
                    float startRadius = path.radius[0] * scale + border;
                    if (filterInk) FilterFineInk(pixel, ref startRadius, ref baseFeather, ref color);
                    AddPressedArc(helper, path.points[0] * scale, Mathf.Atan2(n.y,n.x), Mathf.PI,
                        startRadius, startRadius, color, baseFeather);
                    AddPressedArc(helper, pos, Mathf.Atan2(-normal.y,-normal.x), Mathf.PI, radius, radius, sectionColor, feather);
                }
                break;
            }
        }
    }
}
