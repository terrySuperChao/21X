using UnityEngine;
namespace Miscalculation.Imprint
{
    /// <summary>One slot per component; shared context supports slots A/B/C.
    /// SetState changes only the merged highlight. The existing scar/base stays owned by UI.</summary>
    public sealed class ImprintSlotFlowMotion:MonoBehaviour
    {
        public ImprintMotionContext context;public ImprintGraphic highlight;[Range(0,2)]public int slot;
        int count;float elapsed=1000,next;
        public void SetState(int equippedCount)
        {
            count=Mathf.Clamp(equippedCount,0,2);slot=Mathf.Clamp(slot,0,2);if(!context||!context.art||!highlight)return;
            if(!context.Bind(highlight))return;highlight.enabled=count>0;
            string state=count==2?"02":"01";highlight.Set(context.art.Get("21x_mark__combination__"+(char)('A'+slot)+state+"_light"+(count==2?"07":"03")),new Vector4(1,slot,count==2?1:0,0));
            elapsed=1000;next=context.TimeSeconds+1+slot*2;Write();
        }
        /// <summary>Call in the same contact callback as the star burst; restarts only this slot.</summary>
        public void Replay(){if(!context||count==0)return;elapsed=0;next=context.TimeSeconds+(count==2?context.Parameters.fullInterval:context.Parameters.halfInterval);Write();}
        void Update(){if(!context||context.paused)return;var p=context.Parameters;if(count>0&&p.flowEnabled&&!p.reducedMotion&&context.TimeSeconds>=next)Replay();elapsed+=Mathf.Clamp(Time.unscaledDeltaTime,0,.05f);Write();}
        void Write(){if(context)context.SetFlowProgress(Mathf.Clamp(slot,0,2),elapsed/context.Parameters.flowDuration);}
        void OnDisable(){elapsed=1000;Write();}
    }
}
