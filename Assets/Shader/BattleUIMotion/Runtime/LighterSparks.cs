using UnityEngine;
using UnityEngine.UI;

namespace Miscalculation.BattleUI
{
    /// <summary>Short ignition burst. The authored spark fragments share one atlas and UI mesh.</summary>
    [RequireComponent(typeof(CanvasRenderer))]
    public sealed class LighterSparks : MaskableGraphic
    {
        static readonly Vector2[] Launch = {
            new Vector2(-.24f,.62f), new Vector2(-.73f,.28f), new Vector2(.30f,.54f),
            new Vector2(-.39f,.70f), new Vector2(.17f,.88f), new Vector2(-.82f,.06f),
            new Vector2(.76f,.38f), new Vector2(-.93f,.32f), new Vector2(.38f,.84f),
            new Vector2(-.59f,.57f), new Vector2(.14f,.98f), new Vector2(-.45f,.23f),
            new Vector2(.53f,.34f), new Vector2(-.71f,.43f), new Vector2(.64f,.64f)
        };
        const float Gravity = .27f;
        public const int MaxFragments = 15;
        public Texture2D atlas;
        public override Texture mainTexture => atlas ? atlas : base.mainTexture;
        public int VisibleFragments { get; private set; }
        public float FurthestFragment { get; private set; }
        float age, duration, spread, strength;

        public void Play(float seconds,float spreadPx,float intensity)
        {
            Clear();
            if (intensity<=0) return;
            age=0;
            duration=Mathf.Clamp(seconds,.12f,BattlePreset.MaxSparkTimeMs*.001f);
            spread=Mathf.Clamp(spreadPx,20,BattlePreset.MaxSparkSpreadPx);
            strength=Mathf.Clamp(intensity,0,BattlePreset.MaxSparkStrength);
            enabled=true;
            SetVerticesDirty();
        }

        public void Clear()
        {
            duration=0;
            VisibleFragments=0;
            FurthestFragment=0;
            enabled=false;
        }

        internal void Advance(float seconds)
        {
            if (!enabled) return;
            age+=seconds;
            if (age>=duration) Clear();
            else SetVerticesDirty();
        }

        protected override void OnPopulateMesh(VertexHelper mesh)
        {
            mesh.Clear();
            VisibleFragments=0;
            FurthestFragment=0;
            if (duration<=0 || !atlas) return;
            for (int index=0; index<Launch.Length; ++index)
            {
                float progress=age/(duration*(.73f+.27f*index/(Launch.Length-1)));
                if (progress>=1) continue;
                Vector2 velocity=Launch[index];
                float remaining=1-progress;
                float travel=1-remaining*remaining;
                Vector2 center=(velocity*travel+Vector2.down*(Gravity*progress*progress))*spread;
                Vector2 tangent=(velocity*(2*remaining)+Vector2.down*(2*Gravity*progress)).normalized;
                float size=(.8f+.24f*strength)*(.57f+.43f*remaining);
                Vector2 length=tangent*((8.0f+index%4*2.5f)*size);
                Vector2 width=new Vector2(-tangent.y,tangent.x)*(3.4f+index%3*.9f)*size;
                float fadeStart=.23f+.06f*strength;
                float visible=Mathf.Clamp01(strength*(.82f+.04f*(index%4)))*
                    (1-Mathf.SmoothStep(0,1,Mathf.InverseLerp(fadeStart,1,progress)));
                Color32 ink=new Color(1,1,1,visible);
                float left=(index%3)/3f, right=left+1f/3;
                int first=mesh.currentVertCount;
                mesh.AddVert(center-length-width,ink,new Vector2(left,0));
                mesh.AddVert(center-length+width,ink,new Vector2(left,1));
                mesh.AddVert(center+length+width,ink,new Vector2(right,1));
                mesh.AddVert(center+length-width,ink,new Vector2(right,0));
                mesh.AddTriangle(first,first+1,first+2);
                mesh.AddTriangle(first,first+2,first+3);
                if (visible>.25f) FurthestFragment=Mathf.Max(FurthestFragment,center.magnitude);
                ++VisibleFragments;
            }
        }
    }
}
