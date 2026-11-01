using UnityEngine;
using UnityEngine.UI;
using UnityEngine.EventSystems;
using TMPro;
namespace Miscalculation.Imprint
{
    public static class ImprintUI
    {
        public static RectTransform Rect(string name,Transform parent,float x,float y,float w,float h){var r=new GameObject(name,typeof(RectTransform)).GetComponent<RectTransform>();r.SetParent(parent,false);r.anchorMin=r.anchorMax=r.pivot=new Vector2(0,1);r.anchoredPosition=new Vector2(x,-y);r.sizeDelta=new Vector2(w,h);return r;}
        public static Image Image(string name,Transform p,float x,float y,float w,float h,Sprite s,Color c){var r=Rect(name,p,x,y,w,h);var i=r.gameObject.AddComponent<Image>();i.sprite=s;i.color=c;i.raycastTarget=false;return i;}
        public static ImprintGraphic Graphic(string name,Transform p,float x,float y,float w,float h,Sprite s,Material material){var r=Rect(name,p,x,y,w,h);var g=r.gameObject.AddComponent<ImprintGraphic>();g.sprite=s;g.material=material;g.raycastTarget=false;return g;}
        public static TextMeshProUGUI Text(string text,Transform p,float x,float y,float w,float h,TMP_FontAsset font,float size=24){var r=Rect(text,p,x,y,w,h);var t=r.gameObject.AddComponent<TextMeshProUGUI>();t.text=text;t.font=font;t.fontSize=size;t.color=new Color(.9f,.91f,.93f);t.raycastTarget=false;t.enableWordWrapping=false;return t;}
    }
    public sealed class ImprintView:MonoBehaviour,IBeginDragHandler,IDragHandler,IEndDragHandler,IPointerEnterHandler,IPointerExitHandler,IPointerClickHandler,ISelectHandler,ISubmitHandler
    {
        public ImprintController owner;public ImprintPart Part;public RectTransform visual;public ImprintGraphic[] layers;public CanvasGroup group;public int index=-1,slot=-1,type;public bool backpack,proxy;public float baseAngle;float hoverAge=100;
        public void Init(ImprintController c,float w,float h,bool isProxy=false)
        {
            owner=c;proxy=isProxy;var hit=gameObject.AddComponent<Image>();hit.color=Color.clear;hit.raycastTarget=!proxy;
            if(!proxy){var button=gameObject.AddComponent<Button>();button.targetGraphic=hit;button.transition=Selectable.Transition.None;}
            visual=ImprintUI.Rect("Visual",transform,0,0,w,h);visual.pivot=new Vector2(.5f,.5f);visual.anchoredPosition=new Vector2(w/2,-h/2);group=visual.gameObject.AddComponent<CanvasGroup>();group.blocksRaycasts=false;
            layers=new ImprintGraphic[3];for(int i=0;i<3;i++)layers[i]=ImprintUI.Graphic("Layer"+i,visual,0,0,w,h,null,c.RuntimeMaterial);
        }
        public void Show(ImprintPart p,int emptyType=0)
        {
            Part=p;type=p!=null?p.type:emptyType;string stem=type==0?"21x_mark_stamp_up":"21x_mark_stamp_down";
            layers[0].Set(owner.GetSprite(stem+(p==null?"_empty":"_box")),Vector4.zero);
            layers[1].Set(p!=null?owner.GetSprite(stem+"_icon0"+(p.icon+1)):null,Vector4.zero);
            layers[2].Set(p!=null?owner.art.Frame(p.type,p.quality):null,new Vector4(p!=null&&p.quality>=3?p.quality+1:0,p!=null?p.order*.37f:0,0,0));
            group.alpha=1;visual.localScale=Vector3.one;visual.localRotation=Quaternion.identity;foreach(var layer in layers){layer.artAngle=baseAngle;layer.SetVerticesDirty();}hoverAge=100;
            Resize(((RectTransform)transform).rect.size);
        }
        public void Resize(Vector2 size){var r=(RectTransform)transform;r.sizeDelta=size;visual.sizeDelta=size;visual.anchoredPosition=new Vector2(size.x/2,-size.y/2);float height=size.x*(type==0?297f/267:281f/271);foreach(var g in layers)g.rectTransform.sizeDelta=new Vector2(size.x,height);}
        public void UpdateHover(float dt){if(proxy||!backpack||Part==null||owner.Current.reducedMotion||hoverAge>owner.Current.hoverDuration)return;hoverAge+=dt;float t=Mathf.Clamp01(hoverAge/owner.Current.hoverDuration);visual.localRotation=Quaternion.Euler(0,0,-owner.Current.hoverAngle*Mathf.Sin(t*Mathf.PI*2)*(1-t));}
        public void OnPointerEnter(PointerEventData e){if(backpack&&Part!=null&&!owner.Busy)hoverAge=0;owner.Touch();}
        public void OnPointerExit(PointerEventData e){}
        public void OnBeginDrag(PointerEventData e){owner.BeginDrag(this,e.position);}
        public void OnDrag(PointerEventData e){owner.Drag(e.position);}
        public void OnEndDrag(PointerEventData e){owner.EndDrag(e.position);}
        public void OnPointerClick(PointerEventData e){if(e.button==PointerEventData.InputButton.Left)owner.PickOrDrop(this);}
        public void OnSelect(BaseEventData e){}
        public void OnSubmit(BaseEventData e){owner.PickOrDrop(this);}
    }
    public sealed class ImprintHover:MonoBehaviour,IPointerEnterHandler,IPointerExitHandler
    {
        public ImprintController owner;public RectTransform visual;public bool corner;bool inside;float value;
        public void OnPointerEnter(PointerEventData e){inside=true;owner.Touch();if(corner)owner.CornerHovered=true;}
        public void OnPointerExit(PointerEventData e){inside=false;if(corner)owner.CornerHovered=false;}
        void Update(){if(!visual||corner)return;value=Mathf.MoveTowards(value,inside?1:0,Time.unscaledDeltaTime/ .12f);visual.localScale=Vector3.one*Mathf.Lerp(1,owner.Current.filterHoverScale,value);visual.localRotation=Quaternion.Euler(0,0,3*value);}
        void OnDisable(){inside=false;value=0;if(visual){visual.localScale=Vector3.one;visual.localRotation=Quaternion.identity;}if(corner&&owner)owner.CornerHovered=false;}
    }
}
