using UnityEngine;
namespace Miscalculation.Imprint
{
    /// <summary>One pooled four-layer burst per target slot; call Play at actual visual contact.
    /// Coordinates are local to this RectTransform (normal Unity Y-up coordinates).</summary>
    public sealed class ImprintContactMotion:MonoBehaviour
    {
        public ImprintMotionContext context;ImprintContactBurst burst;
        public bool Playing=>burst&&burst.Playing;
        public void Play(int partType,int quality,Vector2 localCentre)
        {
            if(!context||!context.art||!context.Material||!ImprintMath.Finite(localCentre.x)||!ImprintMath.Finite(localCentre.y))return;
            if(!burst){var r=new GameObject("Pooled contact burst",typeof(RectTransform)).GetComponent<RectTransform>();r.SetParent(transform,false);r.anchorMin=r.anchorMax=r.pivot=Vector2.zero;r.anchoredPosition=Vector2.zero;burst=r.gameObject.AddComponent<ImprintContactBurst>();burst.Initialize(context.art,context.Material);}
            burst.Play(partType,quality,localCentre,context.Parameters);
        }
        void Update(){if(context&&burst&&!context.paused)burst.Tick(Mathf.Clamp(Time.unscaledDeltaTime,0,.05f),context.Parameters);}
        public void Stop(){if(burst)burst.Stop();}
        void OnDisable(){Stop();}
    }
}
