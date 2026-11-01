using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;
namespace Miscalculation.Imprint
{
    /// <summary>Attach on the existing fixed Button hit root; bind a separate visual child.
    /// Caller supplies page availability and Touch on other UI interactions. No onClick binding.</summary>
    public sealed class ImprintCornerMotion:MonoBehaviour,IPointerEnterHandler,IPointerExitHandler,ISelectHandler,IDeselectHandler
    {
        public ImprintMotionContext context;public ImprintGraphic visual;public Selectable hitRoot;
        public bool multiPage=true,allowWind=true;bool hovered,previous,windPose;float from,value,hoverAge,idle,recoverFrom,recoverAge=1;
        public int Frame=>visual?visual.CornerFrame:0;
        public void RefreshBinding(){if(!context||!context.art||!visual||visual.transform==transform||!context.Bind(visual))return;visual.sprite=context.art.Get("CornerSmall");visual.cornerAtlas=context.art.cornerHoverAtlas;visual.isCorner=true;visual.SetAllDirty();}
        void Start(){RefreshBinding();}
        public void SetHovered(bool on){hovered=on;Touch();}
        public void SetPageCount(int count){multiPage=count>1;if(visual)visual.enabled=multiPage;if(!multiPage){hovered=false;ResetPose();}}
        public void Touch(){idle=0;}
        public void OnPointerEnter(PointerEventData e){SetHovered(true);}
        public void OnPointerExit(PointerEventData e){SetHovered(false);}
        public void OnSelect(BaseEventData e){SetHovered(true);}
        public void OnDeselect(BaseEventData e){SetHovered(false);}
        void Update()
        {
            if(!context||!visual||visual.transform==transform||context.paused)return;var p=context.Parameters;float dt=Mathf.Clamp(Time.unscaledDeltaTime,0,.05f);idle+=dt;
            // The Button may be temporarily non-interactable while turning a page.
            // Keep the held corner visible; page count/parent visibility control availability.
            bool active=multiPage&&p.cornerEnabled&&!p.reducedMotion;
            if(!active){ResetPose();return;}
            if(hovered!=previous){if(hovered&&windPose){recoverFrom=value;recoverAge=0;value=0;windPose=false;}from=value;hoverAge=0;idle=0;}previous=hovered;
            hoverAge+=dt;float next=0;bool driving=false;
            if(hovered){driving=true;windPose=false;next=Mathf.Lerp(from,p.cornerAmount,Mathf.SmoothStep(0,1,hoverAge/p.cornerEnter));}
            else{
                if(value>0&&!windPose){driving=true;next=Mathf.Lerp(from,0,Mathf.SmoothStep(0,1,hoverAge/(p.cornerEnter*1.2f)));}
                if(!driving&&allowWind&&idle>p.cornerWindInterval){float t=(idle-p.cornerWindInterval)/p.cornerWindDuration;if(t<1){driving=true;windPose=true;next=p.cornerWindAmount*(t<.33f?Mathf.SmoothStep(0,1,t/.33f):1-Mathf.SmoothStep(0,1,(t-.33f)/.67f));}else idle=0;}
            }
            if(!driving)next=Mathf.MoveTowards(value,0,dt/p.cornerEnter);
            bool wind=windPose&&next>0&&!hovered;recoverAge+=dt;
            float residual=recoverFrom*(1-Mathf.SmoothStep(0,1,recoverAge/Mathf.Min(.12f,p.cornerEnter*.25f)));
            float lift=wind?next:residual,phase=wind?0:next;
            if(visual.windCorner!=wind){visual.windCorner=wind;visual.SetMaterialDirty();}
            if(value!=next||visual.corner!=phase||visual.windLift!=lift||visual.windAngle!=p.cornerWindAngle||visual.windScale!=p.cornerWindScale){value=next;visual.corner=phase;visual.windLift=lift;visual.windAngle=p.cornerWindAngle;visual.windScale=p.cornerWindScale;visual.SetVerticesDirty();}
        }
        void ResetPose(){value=from=0;hoverAge=0;previous=false;windPose=false;recoverFrom=0;if(visual){visual.corner=visual.windLift=0;visual.windCorner=false;visual.SetAllDirty();}}
        void OnDisable(){hovered=false;idle=0;ResetPose();}
    }
}
