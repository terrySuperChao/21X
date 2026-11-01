using UnityEngine;
namespace Miscalculation.Imprint
{
    /// <summary>Can decorate either inventory or equipped parts with identical intensity.
    /// White/green/blue remain static. No inventory model is needed.</summary>
    public sealed class ImprintQualityMotion:MonoBehaviour
    {
        public ImprintMotionContext context;public ImprintGraphic border;
        public void SetQuality(int type,int quality,float phaseOffset=0)
        {
            if(!context||!context.art||!border)return;type=Mathf.Clamp(type,0,1);quality=Mathf.Clamp(quality,0,4);
            if(!ImprintMath.Finite(phaseOffset))phaseOffset=0;if(!context.Bind(border))return;
            border.Set(context.art.Frame(type,quality),new Vector4(quality>=3?quality+1:0,phaseOffset,0,0));
        }
    }
}
