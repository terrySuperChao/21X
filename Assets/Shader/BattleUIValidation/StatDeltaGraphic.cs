using System;
using UnityEngine;
using UnityEngine.UI;

namespace Miscalculation.BattleUI.Validation
{
    [RequireComponent(typeof(CanvasRenderer))]
    sealed class StatDeltaGraphic : MaskableGraphic
    {
        internal static readonly Color32 Positive = new Color32(67,179,99,255);
        internal static readonly Color32 Negative = new Color32(193,64,64,255);
        const int MaxGlyphs=11;

        [Serializable] internal sealed class Layout { public int tile,margin; public Glyph[] glyphs; }
        [Serializable] internal sealed class Glyph { public int left,top,width,height; public float advance; }

        readonly int[] indices=new int[MaxGlyphs];
        readonly Vector2[] positions=new Vector2[MaxGlyphs];
        Texture2D atlas;
        Layout layout;
        Vector2 origin, inkSize;
        Color32 inkColor;
        int count;
        float age,motion,hold,rise,peak;
        bool damage;

        public override Texture mainTexture => atlas ? atlas : base.mainTexture;
        internal Vector2 InkCenter => rectTransform.anchoredPosition +
            new Vector2(inkSize.x,-inkSize.y)*(.5f*rectTransform.localScale.x);

        internal void Bind(Texture2D texture,Layout metrics,Material shared)
        {
            atlas=texture;
            layout=metrics;
            material=shared;
            origin=rectTransform.anchoredPosition;
            raycastTarget=false;
            maskable=false;
            enabled=false;
        }

        internal void Play(int delta,bool healthLoss,BattlePreset preset)
        {
            damage=healthLoss;
            motion=(damage?preset.damageTextDuration:preset.statTextDuration)*.001f;
            hold=(damage?preset.damageTextHold:preset.statTextHold)*.001f;
            rise=preset.statTextRise;
            peak=preset.damageTextScale;
            age=0;
            inkColor=delta>0?Positive:Negative;
            BuildDigits(delta);
            enabled=true;
            ApplyPose();
            SetVerticesDirty();
        }

        void BuildDigits(int delta)
        {
            long digits=Math.Abs((long)delta);
            count=1;
            indices[0]=delta>0?0:1;
            do
            {
                indices[count++]=2+(int)(digits%10);
                digits/=10;
            } while (digits!=0);
            Array.Reverse(indices,1,count-1);

            Vector2 min=new Vector2(float.PositiveInfinity,float.PositiveInfinity);
            Vector2 max=new Vector2(float.NegativeInfinity,float.NegativeInfinity);
            float pen=0;
            for (int index=0;index<count;++index)
            {
                var glyph=layout.glyphs[indices[index]];
                Vector2 start=new Vector2(pen+glyph.left,glyph.top);
                positions[index]=start;
                min=Vector2.Min(min,start);
                max=Vector2.Max(max,start+new Vector2(glyph.width,glyph.height));
                pen+=glyph.advance;
            }
            for (int index=0;index<count;++index) positions[index]-=min;
            inkSize=max-min;
        }

        internal void Advance(float dt)
        {
            if (!enabled) return;
            age+=dt;
            if (age>=motion+hold)
            {
                enabled=false;
                return;
            }
            ApplyPose();
        }

        void ApplyPose()
        {
            float scale, offset, alpha;
            if (damage)
            {
                float impactEnd=motion*.30f;
                scale=Mathf.SmoothStep(peak,1,Mathf.InverseLerp(motion*.055f,impactEnd,age));
                offset=0;
                alpha=1-Mathf.SmoothStep(0,1,Mathf.InverseLerp(impactEnd+hold,motion+hold,age));
            }
            else
            {
                float entryTime=motion*(.17f/.69f);
                float approach=1-Mathf.Clamp01(age/entryTime);
                float entry=1-approach*approach*approach;
                float exit=Mathf.InverseLerp(entryTime+hold,motion+hold,age);
                float rest=1-exit;
                scale=Mathf.Lerp(.64f,1,entry);
                offset=-16*(1-entry)+rise*(1-rest*rest*rest);
                alpha=Mathf.Lerp(.65f,1,entry)*(1-Mathf.SmoothStep(0,1,exit));
            }
            canvasRenderer.SetAlpha(alpha);
            rectTransform.localScale=Vector3.one*scale;
            rectTransform.anchoredPosition=origin+new Vector2(inkSize.x*.5f*(1-scale),offset-inkSize.y*.5f*(1-scale));
        }

        protected override void OnPopulateMesh(VertexHelper mesh)
        {
            mesh.Clear();
            if (count==0 || !atlas) return;
            // Render all outlines first so a neighboring glyph cannot cover the colored ink.
            for (int row=1;row>=0;--row)
            for (int index=0;index<count;++index)
            {
                int glyphIndex=indices[index];
                Glyph glyph=layout.glyphs[glyphIndex];
                Vector2 start=positions[index]-Vector2.one*layout.margin;
                Vector2 size=new Vector2(glyph.width+2*layout.margin,glyph.height+2*layout.margin);
                Vector2 uvStart=new Vector2(glyphIndex*layout.tile,row*layout.tile);
                Color32 tint=row==1?new Color32(0,0,0,255):inkColor;
                int first=mesh.currentVertCount;
                AddVertex(mesh,start,uvStart,tint);
                AddVertex(mesh,start+Vector2.up*size.y,uvStart+Vector2.up*size.y,tint);
                AddVertex(mesh,start+size,uvStart+size,tint);
                AddVertex(mesh,start+Vector2.right*size.x,uvStart+Vector2.right*size.x,tint);
                mesh.AddTriangle(first,first+1,first+2);
                mesh.AddTriangle(first+2,first+3,first);
            }
        }

        void AddVertex(VertexHelper mesh,Vector2 point,Vector2 uv,Color32 tint)
        {
            var vertex=UIVertex.simpleVert;
            vertex.position=new Vector3(point.x,-point.y);
            vertex.color=tint;
            vertex.uv0=new Vector2(uv.x/atlas.width,1-uv.y/atlas.height);
            mesh.AddVert(vertex);
        }
    }
}
