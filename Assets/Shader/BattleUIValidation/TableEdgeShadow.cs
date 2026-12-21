using UnityEngine;
using UnityEngine.UI;

namespace Miscalculation.BattleUI.Validation
{
    // Cubic outlines fit the three accepted crops. Points use top-down design pixels.
    [RequireComponent(typeof(CanvasRenderer))]
    internal sealed class TableEdgeShadow : MaskableGraphic
    {
        static readonly Vector2[][] Outlines = {
            new[] {
                new Vector2(-436,-680),
                new Vector2(-110,-680),new Vector2(110,-680),new Vector2(299,-680),
                new Vector2(299,-380),new Vector2(302,-41),new Vector2(304,115),
                new Vector2(324,247),new Vector2(282,317),new Vector2(210,358),
                new Vector2(132,430),new Vector2(49,451),new Vector2(-74,447),
                new Vector2(-158,447),new Vector2(-214,447),new Vector2(-436,447),
                new Vector2(-436,170),new Vector2(-436,-130),new Vector2(-436,-680),
            },
            new[] {
                new Vector2(-330,-680),
                new Vector2(-110,-680),new Vector2(100,-680),new Vector2(290,-680),
                new Vector2(295,-385),new Vector2(283,42),new Vector2(287,171),
                new Vector2(291,238),new Vector2(249,277),new Vector2(225,321),
                new Vector2(205,355),new Vector2(184,373),new Vector2(143,375),
                new Vector2(44,380),new Vector2(-176,383),new Vector2(-330,383),
                new Vector2(-330,160),new Vector2(-330,-130),new Vector2(-330,-680),
            },
            new[] {
                new Vector2(-330,-680),
                new Vector2(-110,-680),new Vector2(75,-680),new Vector2(229,-680),
                new Vector2(229,-380),new Vector2(213,-2),new Vector2(233,49),
                new Vector2(246,82),new Vector2(288,105),new Vector2(295,162),
                new Vector2(302,211),new Vector2(280,286),new Vector2(278,320),
                new Vector2(273,370),new Vector2(208,396),new Vector2(131,416),
                new Vector2(36,438),new Vector2(-187,431),new Vector2(-330,431),
                new Vector2(-330,165),new Vector2(-330,-130),new Vector2(-330,-680),
            }
        };

        static readonly float[] Feather = { -46,-22,0,22,46 };
        static readonly byte[] Coverage = { 255,207,128,48,0 };
        const int StepsPerCurve = 8;
        const int MaxOutlinePoints = 7*StepsPerCurve;
        internal const int ShapeCount = 3;
        internal const int MaxVertices = MaxOutlinePoints*5+1;
        readonly Vector2[] outline = new Vector2[MaxOutlinePoints];
        readonly Vector2[] normals = new Vector2[MaxOutlinePoints];
        int outlineCount;

        // Called once before the next pass. Per-frame movement and opacity use
        // the RectTransform and CanvasRenderer without rebuilding this mesh.
        internal void SetShape(int variant,float width,float height,float lean)
        {
            var curve=Outlines[variant];
            outlineCount=0;
            for (int start=0; start+3<curve.Length; start+=3)
            {
                for (int step=0; step<StepsPerCurve; ++step)
                {
                    float t=step/(float)StepsPerCurve;
                    Vector2 a=Vector2.Lerp(curve[start],curve[start+1],t);
                    Vector2 b=Vector2.Lerp(curve[start+1],curve[start+2],t);
                    Vector2 c=Vector2.Lerp(curve[start+2],curve[start+3],t);
                    Vector2 point=Vector2.Lerp(Vector2.Lerp(a,b,t),Vector2.Lerp(b,c,t),t);
                    outline[outlineCount++]=new Vector2(point.x*width+point.y*lean,point.y*height);
                }
            }
            for (int i=0; i<outlineCount; ++i)
            {
                Vector2 p=outline[i];
                Vector2 before=Outward(p-outline[(i+outlineCount-1)%outlineCount]);
                Vector2 after=Outward(outline[(i+1)%outlineCount]-p);
                Vector2 bisector=(before+after).normalized;
                normals[i]=bisector/Mathf.Max(.72f,Vector2.Dot(bisector,after));
            }
            SetVerticesDirty();
        }

        static Vector2 Outward(Vector2 edge) => new Vector2(edge.y,-edge.x).normalized;

        protected override void OnPopulateMesh(VertexHelper mesh)
        {
            mesh.Clear();
            if (outlineCount<3) return;
            mesh.AddVert(new Vector3(-70,0),new Color32(0,0,0,255),Vector2.zero);
            for (int ring=0; ring<Feather.Length; ++ring)
            {
                var tint=new Color32(0,0,0,Coverage[ring]);
                for (int i=0; i<outlineCount; ++i)
                {
                    Vector2 p=outline[i]+normals[i]*Feather[ring];
                    mesh.AddVert(new Vector3(p.x,-p.y),tint,Vector2.zero);
                }
            }
            for (int i=0; i<outlineCount; ++i)
            {
                int next=(i+1)%outlineCount;
                mesh.AddTriangle(0,1+i,1+next);
                for (int ring=0; ring<Feather.Length-1; ++ring)
                {
                    int inner=1+ring*outlineCount;
                    int outer=inner+outlineCount;
                    mesh.AddTriangle(inner+i,outer+i,outer+next);
                    mesh.AddTriangle(inner+i,outer+next,inner+next);
                }
            }
        }
    }
}
