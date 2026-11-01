using UnityEngine;
using UnityEngine.UI;
namespace Miscalculation.Imprint
{
    // Fixed mesh budgets. All paper and part layers share this deformation in page coordinates.
    // Graphic's lazy renderer lookup can return Unity's editor-only "fake null".
    // Requiring the native renderer up front keeps dynamically created graphics
    // identical in Editor Play Mode and Player; geometry and materials are unchanged.
    [RequireComponent(typeof(CanvasRenderer))]
    public sealed class ImprintGraphic:MaskableGraphic
    {
        public Sprite sprite;public Texture cornerAtlas;public Vector4 effect;public int columns=1,rows=1;public float turn=-1,curlRadius=.24f,corner;
        public float artAngle;public bool compactCorner,windCorner;
        public float windLift,windAngle=6,windScale=.09f;
        public Vector2 pageOffset,pageSize=new Vector2(808,980);public bool isPaper,isCorner,backsideOnly,frontsideOnly;
        public int CornerFrame=>Mathf.Clamp(Mathf.RoundToInt(Mathf.Clamp01(corner)*8),0,8);
        public static Rect CornerUV(int n){n=Mathf.Clamp(n,0,8);return new Rect((n%3*256+10)/768f,1-(n/3*256+20+215)/768f,236/768f,215/768f);}
        public override Texture mainTexture=>isCorner&&cornerAtlas&&!windCorner?cornerAtlas:(sprite?sprite.texture:Texture2D.whiteTexture);
        public void Set(Sprite s,Vector4 fx){sprite=s;effect=fx;SetAllDirty();}
        public static Vector2 Curl(Vector2 p,Vector2 size,float t,float radius,out float face)
        {
            face=1;if(t<0)return p;float u=p.x/size.x,v=p.y/size.y;float s=(u+v)*.5f,d=(u-v)*.5f;
            float fold=Mathf.Lerp(1.18f,-.3f,Mathf.Clamp01(t));float delta=s-fold;
            if(delta>0){float theta=Mathf.Min(Mathf.PI,delta/radius*Mathf.PI);face=Mathf.Cos(theta);float curved=delta<radius?fold+Mathf.Sin(theta)*radius/Mathf.PI:fold-(delta-radius);s=curved;}
            return new Vector2((s+d)*size.x,(s-d)*size.y);
        }
        void PopulateCorner(VertexHelper vh)
        {
            // Wind uses only CornerSmall, transformed as one rigid, uniformly
            // scaled sheet about its crease root. UV and aspect ratio never change.
            // The hover handoff still uses its stationary native canvas.
            Rect r=rectTransform.rect;float phase=Mathf.Clamp01(corner);
            if(!ImprintMath.Finite(r.xMin)||!ImprintMath.Finite(r.yMin)||!ImprintMath.Finite(r.width)||!ImprintMath.Finite(r.height)||!ImprintMath.Finite(phase))return;
            float lift=Mathf.Clamp(windLift,0,.55f),scale=1+lift*windScale,angle=lift*windAngle*Mathf.Deg2Rad;
            if(!ImprintMath.Finite(scale)||!ImprintMath.Finite(angle)||scale<=0)return;
            float cs=Mathf.Cos(angle),sn=Mathf.Sin(angle);Vector2 pivot=new Vector2(r.xMin+120,r.yMax-192);
            Rect uv=cornerAtlas&&!windCorner?CornerUV(CornerFrame):new Rect(0,0,1,1);
            for(int y=0;y<2;y++)for(int x=0;x<2;x++){
                Vector2 p=new Vector2(r.xMin+x*r.width,r.yMin+y*r.height),d=(p-pivot)*scale;
                var vertex=UIVertex.simpleVert;vertex.position=pivot+new Vector2(d.x*cs-d.y*sn,d.x*sn+d.y*cs);
                if(!ImprintMath.Finite(vertex.position.x)||!ImprintMath.Finite(vertex.position.y)){vh.Clear();return;}
                vertex.color=color;vertex.uv0=new Vector2(uv.x+x*uv.width,uv.y+y*uv.height);vertex.uv1=Vector4.zero;vertex.uv2=new Vector2(1,0);vh.AddVert(vertex);
            }
            vh.AddTriangle(0,1,2);vh.AddTriangle(1,3,2);
        }
        protected override void OnPopulateMesh(VertexHelper vh)
        {
            vh.Clear();if(!sprite)return;if(isCorner){PopulateCorner(vh);return;}int nx=Mathf.Clamp(columns,1,16),ny=Mathf.Clamp(rows,1,12);Rect r=rectTransform.rect;
            // These authored layers share a padded canvas. Using textureRect would stretch
            // trimmed tight-sprite bounds independently and misalign frames and artwork.
            Rect uv=sprite.rect;uv.x/=sprite.texture.width;uv.y/=sprite.texture.height;uv.width/=sprite.texture.width;uv.height/=sprite.texture.height;
            for(int y=0;y<=ny;y++)for(int x=0;x<=nx;x++){
                float u=x/(float)nx,v=y/(float)ny;Vector2 p=new Vector2(r.xMin+r.width*u,r.yMin+r.height*v);float face=1;
                if(artAngle!=0){Vector3 rotated=Quaternion.Euler(0,0,artAngle)*(p-r.center);p=r.center+new Vector2(rotated.x,rotated.y);}
                if(turn>=0){Vector2 q=new Vector2(pageOffset.x+p.x-r.xMin,pageOffset.y+r.yMax-p.y);q=Curl(q,pageSize,turn,curlRadius,out face);p=new Vector2(r.xMin+q.x-pageOffset.x,r.yMax-(q.y-pageOffset.y));}

                if(!ImprintMath.Finite(p.x)||!ImprintMath.Finite(p.y)){vh.Clear();return;}
                var vertex=UIVertex.simpleVert;vertex.position=p;vertex.uv0=new Vector2(uv.x+u*uv.width,uv.y+v*uv.height);vertex.uv1=backsideOnly?new Vector4(effect.x,effect.y,effect.z,2):frontsideOnly?new Vector4(effect.x,effect.y,effect.z,1):effect;vertex.uv2=new Vector2(face,0);
                // Preserve the authored paper colour on both faces; only part artwork disappears on the back.
                Color c=color;if(turn>=0&&!isPaper&&!isCorner)c.a*=Mathf.SmoothStep(0,1,face*5);
                vertex.color=c;vh.AddVert(vertex);
            }
            for(int y=0;y<ny;y++)for(int x=0;x<nx;x++){int k=y*(nx+1)+x;vh.AddTriangle(k,k+nx+1,k+1);vh.AddTriangle(k+1,k+nx+1,k+nx+2);}
        }
    }
}
