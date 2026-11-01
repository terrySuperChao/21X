using UnityEngine;
namespace Miscalculation.Imprint
{
    /// <summary>Bind the existing full-screen light overlay, not its background or hit root.</summary>
    public sealed class ImprintBackgroundMotion:MonoBehaviour
    {
        public ImprintMotionContext context;public ImprintGraphic lightOverlay;
        void Start(){RefreshBinding();}
        public void RefreshBinding(){if(!context||!lightOverlay||!context.Bind(lightOverlay))return;lightOverlay.effect=new Vector4(6,0,0,0);lightOverlay.SetVerticesDirty();}
    }
}
