using UnityEngine;
namespace Miscalculation.Imprint
{
    // A single reusable burst, four authored layers. No particles or runtime object creation.
    public sealed class ImprintContactBurst:MonoBehaviour
    {
        readonly ImprintGraphic[] layers=new ImprintGraphic[4];
        ImprintArt art;float age=-1;Vector2 centre;
        static readonly string[,] SourceStems={
            {"white0","green0","blue0","purple0","yellow0"},
            {"white_d...","green_d...","blue_down0","purple_...","yellow_..."}
        };
        static readonly string[,,] SourceNames=BuildNames();
        static string[,,] BuildNames(){var result=new string[2,5,4];for(int t=0;t<2;t++)for(int q=0;q<5;q++)for(int layer=0;layer<4;layer++)result[t,q,layer]="21x_mark__combination_0_light_"+SourceStems[t,q]+(layer+1);return result;}
        public static string SourceName(int type,int rarity,int layer)=>SourceNames[type,rarity,layer];
        public bool Playing=>age>=0;
        public float Age=>age;
        public int PartType{get;private set;}
        public ImprintGraphic Layer(int index)=>layers[index];
        public void Initialize(ImprintArt source,Material material)
        {
            if(art) return;art=source;string[] names={"Long Rays","Short Rays","Outline","Sparks"};
            for(int i=0;i<4;i++){
                layers[i]=ImprintVisualUtility.Graphic(names[i],transform,0,0,400,392,null,material);
                layers[i].rectTransform.pivot=new Vector2(.5f,.5f);layers[i].effect=new Vector4(7,0,0,0);
            }
            Stop();
        }
        public void Play(int type,int rarity,Vector2 point,ImprintParameters p)
        {
            if(!art||p==null||type<0||type>1||rarity<0||rarity>4)return;Stop();if(p.reducedMotion)return;PartType=type;age=0;
            // Register the authored rim's padded canvas against the part frame's visible centre.
            // All four layers retain the same origin; never crop each layer to its own bounds.
            Vector2 frameOffset=type==0?new Vector2(3.5f,-3.5f):new Vector2(3.5f,-2);
            Vector2 rimOffset=type==0?new Vector2(8,-19.5f):new Vector2(-1.5f,-.5f);
            centre=point+frameOffset-rimOffset*p.starScale;
            for(int i=0;i<4;i++){
                string name=SourceName(type,rarity,i);
                var sprite=art.Get(name);layers[i].Set(sprite,new Vector4(7,0,0,0));
                layers[i].rectTransform.sizeDelta=sprite?sprite.rect.size:Vector2.zero;
                layers[i].rectTransform.anchoredPosition=centre;
            }
            gameObject.SetActive(true);Render(p);
        }
        public void Stop(){age=-1;gameObject.SetActive(false);}
        public void Tick(float dt,ImprintParameters p)
        {
            if(age<0)return;if(p.reducedMotion||age>=p.starDuration){Stop();return;}
            Render(p);age+=dt;
        }
        static float Out(float t){t=Mathf.Clamp01(t);return 1-Mathf.Pow(1-t,4);}
        static float Smooth(float t)=>Mathf.SmoothStep(0,1,t);
        void SetLayer(int i,float scale,float alpha,float strength,ImprintParameters p)
        {
            var g=layers[i];bool visible=alpha>.0001f&&strength>0;g.gameObject.SetActive(visible);if(!visible)return;
            g.rectTransform.anchoredPosition=centre;g.rectTransform.localScale=Vector3.one*(scale*p.starScale);
            g.color=new Color(1,1,1,Mathf.Clamp01(alpha*p.starOpacity*strength));
        }
        void Render(ImprintParameters p)
        {
            float life=p.starDuration,hit=Mathf.Min(p.starBurstTime,life*.18f);
            // 03: contact rim anchors the impact; brief overshoot, then a clean decay.
            float outline=age< hit?Mathf.Lerp(.96f,1.04f,Out(age/hit)):Mathf.Lerp(1.04f,1.01f,Smooth((age-hit)/(hit*1.6f)));
            float outlineAlpha=(.48f+.52f*Out(age/(hit*.45f)))*(1-Smooth((age-hit*.9f)/(life*.38f)));
            SetLayer(2,outline,outlineAlpha,p.starOutlineStrength,p);
            // 02: the dense short spokes lead the outward impulse, then recoil slightly.
            float shortAge=age-hit*.14f,shortScale=shortAge<hit?Mathf.Lerp(.68f,1.19f,Out(shortAge/hit)):Mathf.Lerp(1.19f,1.08f,Smooth((shortAge-hit)/(hit*1.9f)));
            float shortAlpha=shortAge<0?0:Out(shortAge/(hit*.28f))*Mathf.Pow(1-Mathf.Clamp01((shortAge-hit*.55f)/(life*.49f)),1.35f);
            SetLayer(1,shortScale,shortAlpha,p.starShortStrength,p);
            // 01: the longer streaks arrive just after the short spokes and coast outward.
            float longAge=age-hit*.36f,longScale;
            if(longAge<hit)longScale=Mathf.Lerp(.48f,p.starOvershoot,Out(longAge/hit));
            else if(longAge<hit*2.1f)longScale=Mathf.Lerp(p.starOvershoot,p.starOvershoot*.89f,Smooth((longAge-hit)/(hit*1.1f)));
            else longScale=Mathf.Lerp(p.starOvershoot*.89f,p.starOvershoot*1.08f,Smooth((longAge-hit*2.1f)/Mathf.Max(.01f,life-hit*2.46f)));
            float longAlpha=longAge<0?0:Out(longAge/(hit*.33f))*Mathf.Pow(1-Mathf.Clamp01((longAge-hit*.7f)/(life*.61f)),1.55f);
            SetLayer(0,longScale,longAlpha,p.starLongStrength,p);
            // 04: baked stars are one bounded sheet; delayed release makes a quieter tail.
            float sparkAge=age-life*p.starSparkDelay,sparkLife=life*(1-p.starSparkDelay);
            float sparkAlpha=sparkAge<0?0:Out(sparkAge/Mathf.Max(.01f,hit*.8f))*Mathf.Pow(1-Mathf.Clamp01(sparkAge/sparkLife),1.4f);
            SetLayer(3,Mathf.Lerp(.86f,1.22f,Out(sparkAge/Mathf.Max(.01f,sparkLife))),sparkAlpha,p.starSparkStrength,p);
        }
    }
}
