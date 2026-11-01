using System;
using UnityEngine;
using UnityEngine.UI;
namespace Miscalculation.Imprint
{
    /// <summary>Animates existing page graphics; does not change inventory, filter, or page index.
    /// Keep the lower stacked paper active. Bind only backside to an overlay above filters.
    /// The turning front and all part graphics stay in their original hierarchy.</summary>
    public sealed class ImprintPageTurnMotion:MonoBehaviour
    {
        public ImprintMotionContext context;public ImprintGraphic front,back;public ImprintGraphic[] content=Array.Empty<ImprintGraphic>();public RectTransform backsideOverlay;
        public const int MaxContentGraphics=64;
        public event Action Completed,Cancelled;public bool Playing{get;private set;}
        float age;Transform oldParent;int oldIndex;Vector2 oldPosition;bool pendingRestore;
        public void Play()
        {
            if(!context||!context.art||!front||!back||content==null||content.Length>MaxContentGraphics)return;Cancel();RestoreParent();
            front.Set(context.art.Get("21x_mark__paper01"),Vector4.zero);back.Set(context.art.Get("21x_mark__paper01"),Vector4.zero);
            front.isPaper=back.isPaper=true;front.frontsideOnly=true;back.backsideOnly=true;
            // Register every existing visual in the front paper's coordinate space.
            // Do not assume the demo's 808x980 size or that all children share one parent.
            Vector2 size=front.rectTransform.rect.size;if(size.x<=0||size.y<=0||!ImprintMath.Finite(size.x)||!ImprintMath.Finite(size.y))return;
            front.pageSize=back.pageSize=size;front.pageOffset=back.pageOffset=Vector2.zero;
            foreach(var g in content)if(g){var r=g.rectTransform.rect;Vector3 top=front.rectTransform.InverseTransformPoint(g.rectTransform.TransformPoint(new Vector3(r.xMin,r.yMax,0)));g.pageOffset=new Vector2(top.x-front.rectTransform.rect.xMin,front.rectTransform.rect.yMax-top.y);g.pageSize=size;}
            oldParent=back.transform.parent;oldIndex=back.transform.GetSiblingIndex();oldPosition=back.rectTransform.anchoredPosition;
            if(backsideOverlay)back.transform.SetParent(backsideOverlay,true);back.gameObject.SetActive(true);age=0;Playing=true;Render(0);
        }
        void Update(){if(pendingRestore&&!CanvasUpdateRegistry.IsRebuildingGraphics()&&!CanvasUpdateRegistry.IsRebuildingLayout())RestoreParent();if(!Playing||!context||context.paused)return;age+=Mathf.Clamp(Time.unscaledDeltaTime,0,.05f);float t=age/(context.Parameters.reducedMotion?.16f:context.Parameters.turnDuration);Render(Mathf.Clamp01(t));if(t>=1){Playing=false;ResetMesh();RestoreParent();Completed?.Invoke();}}
        void Render(float t){bool reduced=context.Parameters.reducedMotion;Apply(front,t,reduced);Apply(back,t,reduced);foreach(var g in content)if(g)Apply(g,t,reduced);}
        void Apply(ImprintGraphic g,float t,bool reduced){g.turn=reduced?-1:t;g.curlRadius=context.Parameters.curlRadius;g.columns=g.isPaper?12:2;g.rows=g.isPaper?10:2;if(reduced)g.canvasRenderer.SetAlpha(1-t);g.SetVerticesDirty();}
        void ResetMesh(){if(front)Reset(front);if(back){Reset(back);back.gameObject.SetActive(false);}foreach(var g in content)if(g)Reset(g);}
        // During scene/panel destruction the CanvasRenderer can already be gone
        // while its Graphic still compares non-null. Do not touch that native handle.
        void Reset(ImprintGraphic g){g.turn=-1;g.columns=g.rows=1;if(g.canvasRenderer)g.canvasRenderer.SetAlpha(1);g.SetVerticesDirty();}
        void RestoreParent(){if(!oldParent){pendingRestore=false;return;}if(CanvasUpdateRegistry.IsRebuildingGraphics()||CanvasUpdateRegistry.IsRebuildingLayout()){pendingRestore=true;return;}back.transform.SetParent(oldParent,false);back.transform.SetSiblingIndex(oldIndex);back.rectTransform.anchoredPosition=oldPosition;oldParent=null;pendingRestore=false;}
        public void Cancel(){bool was=Playing;Playing=false;ResetMesh();if(oldParent)pendingRestore=true;if(was)Cancelled?.Invoke();}
        void OnDisable(){bool was=Playing;Playing=false;ResetMesh();if(oldParent)pendingRestore=true;if(was)Cancelled?.Invoke();}
    }
}
