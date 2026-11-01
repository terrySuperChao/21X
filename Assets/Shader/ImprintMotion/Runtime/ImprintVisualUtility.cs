using UnityEngine;
namespace Miscalculation.Imprint
{
    // Creates only non-interactive visual children. Never creates a Canvas or Button.
    internal static class ImprintVisualUtility
    {
        internal static ImprintGraphic Graphic(string name,Transform parent,float x,float y,float w,float h,Sprite sprite,Material material)
        {
            var r=new GameObject(name,typeof(RectTransform)).GetComponent<RectTransform>();r.SetParent(parent,false);
            r.anchorMin=r.anchorMax=r.pivot=new Vector2(0,1);r.anchoredPosition=new Vector2(x,-y);r.sizeDelta=new Vector2(w,h);
            var g=r.gameObject.AddComponent<ImprintGraphic>();g.sprite=sprite;g.material=material;g.raycastTarget=false;return g;
        }
    }
    public interface IImprintParameterReceiver { void Apply(ImprintParameters parameters); }
}
