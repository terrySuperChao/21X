using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;
namespace Miscalculation.Imprint
{
    /// <summary>One mild inventory-only sway. Attach on hit root and bind its visual child.</summary>
    public sealed class ImprintPartHoverMotion:MonoBehaviour,IPointerEnterHandler,IPointerExitHandler,ISelectHandler,IDeselectHandler
    {
        public ImprintMotionContext context;public RectTransform visual;public Selectable hitRoot;public bool inventoryPart=true,allowHover=true;
        float age=100;Quaternion basis=Quaternion.identity;RectTransform captured;
        void Capture(){if(captured!=visual&&visual&&visual!=transform){captured=visual;basis=visual.localRotation;}}
        public void Play(){Capture();if(visual&&visual!=transform&&inventoryPart&&allowHover&&(!hitRoot||hitRoot.IsInteractable()))age=0;}
        public void OnPointerEnter(PointerEventData e){Play();}public void OnSelect(BaseEventData e){Play();}
        public void OnPointerExit(PointerEventData e){}public void OnDeselect(BaseEventData e){}
        void Update(){Capture();if(!context||!visual||visual==transform||context.paused)return;var p=context.Parameters;if(!allowHover||p.reducedMotion){Restore();return;}if(age>p.hoverDuration)return;age+=Mathf.Clamp(Time.unscaledDeltaTime,0,.05f);float t=Mathf.Clamp01(age/p.hoverDuration);visual.localRotation=basis*Quaternion.Euler(0,0,-p.hoverAngle*Mathf.Sin(t*Mathf.PI*2)*(1-t));}
        void Restore(){age=100;if(captured)captured.localRotation=basis;}
        void OnDisable(){Restore();}
    }
}
