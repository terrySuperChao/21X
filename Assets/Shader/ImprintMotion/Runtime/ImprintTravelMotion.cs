using System;
using UnityEngine;
namespace Miscalculation.Imprint
{
    /// <summary>Moves only a caller-owned visual proxy in its parent's local coordinates.
    /// Data commits remain the caller's responsibility. Contact and Completed each fire once.
    /// Subscribe Contact to ContactMotion.Play + SlotFlowMotion.Replay.</summary>
    public sealed class ImprintTravelMotion:MonoBehaviour
    {
        public ImprintMotionContext context;public RectTransform visual;
        public event Action Contact,Completed,Cancelled;public bool Playing{get;private set;}
        bool equip;int generation;float age;Vector2 start,end,startSize,endSize;Vector3 basis=Vector3.one;
        public void PlayEquip(Vector2 from,Vector2 to,Vector2 fromSize,Vector2 toSize){Play(true,from,to,fromSize,toSize);}
        public void PlayReturn(Vector2 from,Vector2 to,Vector2 fromSize,Vector2 toSize){Play(false,from,to,fromSize,toSize);}
        bool contacted;
        void Play(bool attaching,Vector2 from,Vector2 to,Vector2 fromSize,Vector2 toSize)
        {
            if(!context||!visual||visual.GetComponent<UnityEngine.UI.Selectable>()||!Valid(from)||!Valid(to)||!Valid(fromSize)||!Valid(toSize)||fromSize.x<=0||fromSize.y<=0||toSize.x<=0||toSize.y<=0)return;
            Cancel();generation++;equip=attaching;age=0;contacted=false;start=from;end=to;startSize=fromSize;endSize=toSize;basis=visual.localScale;Playing=true;visual.anchoredPosition=start;visual.sizeDelta=startSize;
        }
        static bool Valid(Vector2 v)=>ImprintMath.Finite(v.x)&&ImprintMath.Finite(v.y);
        void Update()
        {
            if(!Playing||!context||!visual||context.paused)return;var p=context.Parameters;age+=Mathf.Clamp(Time.unscaledDeltaTime,0,.05f);
            if(equip){float hit=p.snapDuration*.3f,move=Mathf.Clamp01(age/hit);visual.anchoredPosition=Vector2.Lerp(start,end,move*move);visual.sizeDelta=Vector2.Lerp(startSize,endSize,ImprintMath.Ease(move));
                if(move>=1&&!contacted){contacted=true;int stamp=generation;Contact?.Invoke();if(!Playing||generation!=stamp)return;}
                float a=age-hit,t=Mathf.Clamp01((a-p.contactHold)/Mathf.Max(.05f,p.snapDuration-hit));float compression=a>=0&&!p.reducedMotion?p.contactCompression*(1-ImprintMath.Ease(t)):0;
                float rebound=a>p.contactHold&&!p.reducedMotion?p.snapScale*Mathf.Sin(t*Mathf.PI)*Mathf.Exp(-t*2):0;visual.localScale=Vector3.Scale(basis,new Vector3(1+compression*.55f+rebound,1-compression+rebound,1));
                if(age>=p.snapDuration+p.contactHold)Finish();
            }else{float t=Mathf.Clamp01(age/p.returnDuration);Vector2 at=Vector2.Lerp(start,end,ImprintMath.Ease(t));if(!p.reducedMotion)at.y+=Mathf.Sin(t*Mathf.PI)*65;visual.anchoredPosition=at;visual.sizeDelta=Vector2.Lerp(startSize,endSize,t);if(t>=1)Finish();}
        }
        void Finish(){Playing=false;visual.anchoredPosition=end;visual.sizeDelta=endSize;visual.localScale=basis;Completed?.Invoke();}
        public void Cancel(){if(!Playing)return;Playing=false;if(visual)visual.localScale=basis;Cancelled?.Invoke();}
        void OnDisable(){Cancel();}
    }
}
