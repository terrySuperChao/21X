using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;
using Miscalculation.Motion.Common;
namespace Miscalculation.Imprint
{
    /// <summary>Hover/focus drives Hover Visual only. Bind ButtonPressMotion on a separate
    /// Press Visual and call PlayPress from the existing button action. Never replaces onClick.</summary>
    public sealed class ImprintFilterMotion:MonoBehaviour,IPointerEnterHandler,IPointerExitHandler,ISelectHandler,IDeselectHandler
    {
        public ImprintMotionContext context;public RectTransform hoverVisual;public ButtonPressMotion pressMotion;public Selectable hitRoot;
        bool inside;float value;Vector3 scale;Quaternion rotation;RectTransform captured;
        void Capture(){if(hoverVisual&&hoverVisual!=transform&&captured!=hoverVisual){captured=hoverVisual;scale=hoverVisual.localScale;rotation=hoverVisual.localRotation;}}
        public void PlayPress(){if(pressMotion&&pressMotion.visualRoot&&pressMotion.visualRoot!=transform&&(!hitRoot||pressMotion.visualRoot!=hitRoot.transform)&&(!hitRoot||hitRoot.IsInteractable()))pressMotion.PlayC();}
        public void OnPointerEnter(PointerEventData e){inside=true;}public void OnPointerExit(PointerEventData e){inside=false;}
        public void OnSelect(BaseEventData e){inside=true;}public void OnDeselect(BaseEventData e){inside=false;}
        void Update(){Capture();if(!context||!hoverVisual||hoverVisual==transform||context.paused)return;float target=inside&&(!hitRoot||hitRoot.IsInteractable())&&!context.Parameters.reducedMotion?1:0;value=Mathf.MoveTowards(value,target,Mathf.Clamp(Time.unscaledDeltaTime,0,.05f)/.12f);hoverVisual.localScale=scale*Mathf.Lerp(1,context.Parameters.filterHoverScale,value);hoverVisual.localRotation=rotation*Quaternion.Euler(0,0,3*value);}
        void OnDisable(){inside=false;value=0;if(captured){captured.localScale=scale;captured.localRotation=rotation;}}
    }
}
