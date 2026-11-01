using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.EventSystems;
using TMPro;
using Miscalculation.Motion.Common;
namespace Miscalculation.Imprint
{
    public sealed class ImprintController:MonoBehaviour,IImprintParameterReceiver
    {
        public ImprintArt art;public ImprintSettings defaults;public TMP_FontAsset font;public Sprite[] demoSprites;public RectTransform root;public Canvas canvas;
        public ImprintParameters Current{get;private set;}public ImprintInventory Inventory{get;private set;}
        public Material RuntimeMaterial{get;private set;}public bool Paused,CornerHovered;public bool Busy=>dragSource!=null||snapAge>=0||turnAge>=0;
        public event Action ParametersChanged,ReturnRequested,DetailsRequested;public event Action<ImprintPart> Equipped;public event Action<ImprintPart,int> Unequipped;
        public readonly ImprintView[] EquippedViews=new ImprintView[6];
        readonly ImprintView[][] bagViews={new ImprintView[12],new ImprintView[12]};readonly ImprintGraphic[] papers=new ImprintGraphic[2],paperBacks=new ImprintGraphic[2];readonly RectTransform[] pages=new RectTransform[2];
        readonly Image[] slotBase=new Image[3],lockImages=new Image[3];readonly ImprintGraphic[] flows=new ImprintGraphic[3];
        readonly Vector2[] centers={new Vector2(325,375),new Vector2(610,755),new Vector2(895,435)};
        readonly int[] counts=new int[3];readonly float[] nextFlow={1,3,5};readonly float[] flowStart={-1000,-1000,-1000};
        ImprintGraphic background,corner;ImprintContactBurst contactBurst;int contactQuality;Image typeIcon,qualityIcon;TextMeshProUGUI pageText,message;Button nextButton;
        RectTransform overlay,pageHome,turnLayer;bool deferredCancel;ImprintView dragProxy,returnProxy,dragSource,snapTarget,returnTarget,picked;
        Vector2 dragOffset,snapFrom,snapTo,returnFrom,returnTo,snapSize,returnSize;bool previousCornerHover,cornerWindPose;float cornerHoverAge,cornerFrom,windRecoverFrom,windRecoverAge=1,cornerBlendAmplitude=1;float time,lastTouch,cornerValue,turnAge=-1,snapAge=-1,returnAge=-1,messageAge;int activePage;bool initialized,queuedPage,snapSuccess;
        FullScreenBlackTransition black;int ignoreClickFrame=-1;bool contacted;
        public float EffectTime=>time;public int ActivePage=>Inventory!=null?Inventory.Page:0;public int MaxEffectQuads=>512;
        public void Bind(ImprintInventory inventory){if(initialized)throw new InvalidOperationException("控制器已绑定");Inventory=inventory;Initialize();}
        // 业务侧用真实印记配置替换列表的数据源（原演示 fixture）。未初始化时先注入再构建，已初始化时原地替换后刷新。
        // slot>=0 表示已装备，和背包零件放在同一个 Parts 列表里（同槽同类型只能有一条），重复 id 只保留第一条以避免 Validate 抛异常。
        public void SetParts(IList<ImprintPart> parts,bool[] unlocked=null)
        {
            if(parts==null)return;if(Inventory==null)Inventory=new ImprintInventory();
            Inventory.Parts.Clear();var ids=new HashSet<string>();var occupied=new bool[6];
            for(int i=0;i<parts.Count;i++){
                var part=parts[i];if(part==null)continue;
                if(string.IsNullOrEmpty(part.id))part.id="part-"+i;if(!ids.Add(part.id))continue;
                part.type=Mathf.Clamp(part.type,0,1);part.quality=Mathf.Clamp(part.quality,0,4);
                if(part.slot<-1||part.slot>2)part.slot=-1;
                if(part.slot>=0){int k=part.slot*2+part.type;if(occupied[k])part.slot=-1;else occupied[k]=true;}
                Inventory.Parts.Add(part);
            }
            if(unlocked!=null)for(int i=0;i<3&&i<unlocked.Length;i++)Inventory.Unlocked[i]=unlocked[i];
            foreach(var part in Inventory.Parts)if(part.slot>=0)Inventory.Unlocked[part.slot]=true;
            Inventory.TypeFilter=Inventory.QualityFilter=-1;Inventory.Page=0;Inventory.Normalize();
            if(!initialized){Initialize();return;}
            CancelMotion();activePage=0;pages[0].gameObject.SetActive(true);pages[1].gameObject.SetActive(false);Refresh();
        }
        public void Initialize()
        {
            if(initialized)return;if(!art||!root||Inventory==null)return;
            Inventory.Validate();Current=(defaults?defaults.parameters:new ImprintParameters()).Clone();Current.Validate();
            RuntimeMaterial=new Material(art.effectMaterial){name="Imprint runtime"};RuntimeMaterial.SetTexture("_Arrival",art.flowArrival);
            BindCanvas();
            Build();initialized=true;Apply(Current);Refresh();PlayEntrance();
        }
        // 画布来自 SampleScene 的 Main Camera/Canvas：优先用 Inspector 上指定的 canvas，
        // 其次沿父级向上找，再按 "Main Camera/Canvas" 路径兜底，最后取任意激活的 Canvas。
        // ImprintGraphic 把层参数写进 uv1、正反面写进 uv2，画布不开这两个通道时这些数据会被丢掉。
        public Canvas BindCanvas()
        {
            if(!canvas&&root)canvas=root.GetComponentInParent<Canvas>();
            if(!canvas){var found=GameObject.Find("Main Camera/Canvas");if(found)canvas=found.GetComponent<Canvas>();}
            if(!canvas)canvas=FindObjectOfType<Canvas>();
            if(!canvas){Debug.LogWarning("Imprint: 未找到 Canvas，uv1/uv2 顶点数据不会上传");return null;}
            canvas.additionalShaderChannels|=AdditionalCanvasShaderChannels.TexCoord1|AdditionalCanvasShaderChannels.TexCoord2|AdditionalCanvasShaderChannels.TexCoord3;
            return canvas;
        }
        public void Apply(ImprintParameters p){p.Validate();Current=p.Clone();if(RuntimeMaterial){Set("_PurplePeriod",p.purplePeriod);Set("_PurpleStrength",p.purpleStrength);Set("_OrangeBreathPeriod",p.orangeBreathPeriod);Set("_OrangeBreathStrength",p.orangeBreathStrength);Set("_OrangePeriod",p.orangePeriod);Set("_OrangeDuration",p.orangeDuration);Set("_OrangeStrength",p.orangeStrength);Set("_FullInterval",p.fullInterval);Set("_HalfInterval",p.halfInterval);Set("_FlowDuration",p.flowDuration);Set("_FlowStrength",p.flowStrength);Set("_HalfStrength",p.halfStrength);Set("_FlowWidth",p.flowWidth);Set("_Reduced",p.reducedMotion?1:0);Set("_QualityEnabled",p.qualityEnabled?1:0);Set("_FlowEnabled",p.flowEnabled?1:0);}ParametersChanged?.Invoke();}
        void Set(string k,float v)=>RuntimeMaterial.SetFloat(k,v);
        public Sprite GetSprite(string name){var found=art.Get(name);if(found)return found;foreach(var sprite in demoSprites)if(sprite&&sprite.name==name)return sprite;return null;}
        Sprite S(string name)=>GetSprite(name);
        Button Button(string name,float x,float y,float w,float h,Action action,out RectTransform visual,bool pressFeedback=true)
        {
            var r=ImprintUI.Rect(name,root,x,y,w,h);var hit=r.gameObject.AddComponent<Image>();hit.color=Color.clear;var b=r.gameObject.AddComponent<Button>();b.targetGraphic=hit;b.transition=Selectable.Transition.None;
            var hover=ImprintUI.Rect("Hover Visual",r,0,0,w,h);hover.pivot=new Vector2(.5f,.5f);hover.anchoredPosition=new Vector2(w/2,-h/2);
            visual=ImprintUI.Rect("Press Visual",hover,0,0,w,h);visual.pivot=new Vector2(.5f,.5f);visual.anchoredPosition=new Vector2(w/2,-h/2);
            ButtonPressMotion press=null;if(pressFeedback){press=r.gameObject.AddComponent<ButtonPressMotion>();press.visualRoot=visual;press.Configure(new CommonMotionProfile());}b.onClick.AddListener(()=>{Touch();if(press)press.PlayC();action();});return b;
        }
        void Build()
        {
            ImprintUI.Image("Black",root,0,0,1920,1080,null,Color.black);
            ImprintUI.Image("Background",root,0,0,1920,1080,S("21x_mark__bg"),Color.white);
            background=ImprintUI.Graphic("Background Light",root,0,0,1920,1080,S("BackgroundLight"),RuntimeMaterial);background.effect=new Vector4(6,0,0,0);
            for(int s=0;s<3;s++){
                var c=centers[s];slotBase[s]=ImprintUI.Image("Slot "+s,root,c.x-294,c.y-294,588,588,S("21x_mark__combination_A01"),Color.white);
                flows[s]=ImprintUI.Graphic("Flow "+s,root,c.x-294,c.y-294,588,588,null,RuntimeMaterial);
                for(int t=0;t<2;t++){var v=NewView("Equipped "+s+" "+t,root,c.x-8-(t==0?133.5f:135.5f),c.y+(t==0?-219.5f:-60.5f),t==0?267:271,t==0?297:281);v.slot=s;v.type=t;EquippedViews[s*2+t]=v;}
                lockImages[s]=ImprintUI.Image("Lock "+s,root,c.x-64,c.y-92,128,140,S("21x_mark_icon_lock"),Color.white);
            }
            pageHome=ImprintUI.Rect("Page Home",root,0,0,1920,1080);
            for(int p=0;p<2;p++){
                pages[p]=ImprintUI.Rect("Page "+p,pageHome,1063,33,808,980);papers[p]=ImprintUI.Graphic("Paper",pages[p],0,0,808,980,S("21x_mark__paper01"),RuntimeMaterial);papers[p].isPaper=true;papers[p].frontsideOnly=true;papers[p].columns=1;papers[p].rows=1;
                for(int i=0;i<12;i++){var pos=BagPosition(i);var v=NewView("Bag "+p+" "+i,pages[p],pos.x,pos.y,168,187);v.baseAngle=-BagAngle[i];v.backpack=true;v.index=i;bagViews[p][i]=v;foreach(var g in v.layers){g.columns=1;g.rows=1;g.pageOffset=pos;}}
            }
            for(int p=0;p<2;p++){paperBacks[p]=ImprintUI.Graphic("Curl Back",pages[p],0,0,808,980,S("21x_mark__paper01"),RuntimeMaterial);paperBacks[p].isPaper=true;paperBacks[p].backsideOnly=true;paperBacks[p].gameObject.SetActive(false);}
            Button("Type Filter",1228,19,110,110,()=>Filter(true),out var tv);ImprintUI.Image("Tab",tv,0,0,110,110,S("21x_mark__toggle__shape_"),Color.white);typeIcon=ImprintUI.Image("Type",tv,0,0,110,110,S("21x_mark__toggle__shape__icon03"),Color.white);AddHover(tv.parent.parent.gameObject,(RectTransform)tv.parent);
            Button("Quality Filter",1340,24,110,110,()=>Filter(false),out var qv);ImprintUI.Image("Tab",qv,0,0,110,110,S("21x_mark__toggle__color_"),Color.white);qualityIcon=ImprintUI.Image("Quality",qv,0,0,110,110,S("21x_mark__toggle__color__all"),Color.white);AddHover(qv.parent.parent.gameObject,(RectTransform)qv.parent);
            turnLayer=ImprintUI.Rect("Turning Page Layer",root,0,0,1920,1080);
            nextButton=Button("Next Page",1620,785,132,130,NextPage,out var nv,false);corner=ImprintUI.Graphic("Continuous Corner",nv,-102,-79,236,215,S("CornerSmall"),RuntimeMaterial);corner.isCorner=true;corner.effect=new Vector4(8,0,0,0);corner.columns=4;corner.rows=34;corner.cornerAtlas=art.cornerHoverAtlas;var ch=AddHover(nv.parent.parent.gameObject,(RectTransform)nv.parent);ch.corner=true;
            pageText=ImprintUI.Text("",root,1460,928,270,42,font,20);message=ImprintUI.Text("",root,66,990,1730,44,font,23);
            overlay=ImprintUI.Rect("Transient Visuals",root,0,0,1920,1080);dragProxy=NewView("Drag Proxy",overlay,0,0,188,209,true);returnProxy=NewView("Return Proxy",overlay,0,0,188,209,true);dragProxy.gameObject.SetActive(false);returnProxy.gameObject.SetActive(false);
            var burstRoot=ImprintUI.Rect("Contact Star",overlay,0,0,1920,1080);contactBurst=burstRoot.gameObject.AddComponent<ImprintContactBurst>();contactBurst.Initialize(art,RuntimeMaterial);
            var bi=ImprintUI.Image("Common Black Transition",root,0,0,1920,1080,null,Color.black);black=bi.gameObject.AddComponent<FullScreenBlackTransition>();black.blackOverlay=bi;
        }
        ImprintHover AddHover(GameObject go,RectTransform v){var h=go.AddComponent<ImprintHover>();h.owner=this;h.visual=v;return h;}
        ImprintView NewView(string name,Transform parent,float x,float y,float w,float h,bool proxy=false){var r=ImprintUI.Rect(name,parent,x,y,w,h);var v=r.gameObject.AddComponent<ImprintView>();v.Init(this,w,h,proxy);return v;}
        static readonly Vector2[] BagCenters={new Vector2(1290,210),new Vector2(1474,229),new Vector2(1649,236),new Vector2(1278,395),new Vector2(1457,412),new Vector2(1627,426),new Vector2(1256,584),new Vector2(1439,601),new Vector2(1642,619),new Vector2(1247,764),new Vector2(1430,777),new Vector2(1621,787)};
        static readonly float[] BagAngle={16,-6,6,0,9.4f,13,13,0,-1,9,8.8f,-12.8f};
        static Vector2 BagPosition(int i)=>BagCenters[i]-new Vector2(1063+84,33+93.5f);
        public void Refresh()
        {
            if(!initialized)return;Inventory.Normalize();
            for(int s=0;s<3;s++){
                int count=(Inventory.At(s,0)!=null?1:0)+(Inventory.At(s,1)!=null?1:0);bool open=Inventory.Unlocked[s];counts[s]=count;
                string letter=((char)('A'+s)).ToString();string state=count==2?"02":"01";
                slotBase[s].rectTransform.sizeDelta=new Vector2(588,588);slotBase[s].rectTransform.anchoredPosition=new Vector2(centers[s].x-294,-centers[s].y+294);
                slotBase[s].sprite=S(!open?"21x_mark__combination__lock":"21x_mark__combination_"+letter+state);
                lockImages[s].gameObject.SetActive(!open);
                var g=flows[s];g.gameObject.SetActive(open&&count>0);
                g.Set(S("21x_mark__combination__"+letter+state+"_light"+(count==2?"07":"03")),new Vector4(1,s,count==2?1:0,0));
                for(int t=0;t<2;t++){var v=EquippedViews[s*2+t];v.gameObject.SetActive(open);v.Show(Inventory.At(s,t),t);}
            }
            var paperSprite=S(Inventory.PageCount>1?"21x_mark__paper":"21x_mark__paper01");for(int p=0;p<2;p++){papers[p].Set(paperSprite,Vector4.zero);paperBacks[p].Set(paperSprite,Vector4.zero);}
            FillPage(activePage);pages[activePage].gameObject.SetActive(true);pages[1-activePage].gameObject.SetActive(false);
            int tp=Inventory.TypeFilter;typeIcon.sprite=S("21x_mark__toggle__shape__icon0"+(tp<0?3:tp+1));string[] q={"wihght","green","blue","purpo","orange"};qualityIcon.sprite=S("21x_mark__toggle__color__"+(Inventory.QualityFilter<0?"all":q[Inventory.QualityFilter]));
            pageText.text=(Inventory.Page+1)+" / "+Inventory.PageCount+"    "+Inventory.Count+" 件";nextButton.interactable=Inventory.PageCount>1&&turnAge<0;nextButton.gameObject.SetActive(Inventory.PageCount>1);corner.gameObject.SetActive(Inventory.PageCount>1);            corner.compactCorner=turnAge>=0;corner.columns=4;corner.rows=corner.compactCorner?17:34;corner.SetVerticesDirty();if(Inventory.PageCount<=1){CornerHovered=false;cornerValue=0;corner.corner=0;corner.SetVerticesDirty();}
            // 外部刷新不应打断进行中的拖拽/吸附反馈，否则吸附途中目标格会提前显形。
            if(dragSource&&dragSource.Part!=null)dragSource.group.alpha=.15f;
            if(snapTarget&&snapAge>=0)snapTarget.group.alpha=0;
        }
        void FillPage(int p){for(int i=0;i<12;i++){var part=Inventory.BagAt(i);var v=bagViews[p][i];v.gameObject.SetActive(part!=null);v.Show(part);}}
        public void Touch(){lastTouch=time;}
        public void Tell(string text){message.text=text;messageAge=3;}
        public void Filter(bool type){if(Busy)return;CompleteReturn();Inventory.Filter(type);Refresh();Tell(Inventory.Count==0?"没有符合筛选的零件":"已更新筛选，回到第 1 页");}
        public void NextPage()
        {
            Touch();if(Inventory.PageCount<=1||dragSource||snapAge>=0)return;if(turnAge>=0){queuedPage=true;return;}CompleteReturn();picked=null;
            int old=activePage;Inventory.Page=(Inventory.Page+1)%Inventory.PageCount;int next=1-old;FillPage(next);papers[old].Set(S("21x_mark__paper01"),Vector4.zero);paperBacks[old].Set(S("21x_mark__paper01"),Vector4.zero);
            // Only the original single-paper sprite turns. The coloured button stays outside the page hierarchy.
            // The exposed lower page is the complete authored stack, including its own folded corner.
            nextButton.interactable=false;corner.compactCorner=true;corner.rows=17;corner.SetVerticesDirty();papers[next].Set(S("21x_mark__paper"),Vector4.zero);pages[next].gameObject.SetActive(true);pages[old].SetAsLastSibling();LiftBack(old);turnAge=0;DeformPage(old,0);
            pageText.text=(Inventory.Page+1)+" / "+Inventory.PageCount+"    "+Inventory.Count+" 件";
        }
        void LiftBack(int p){paperBacks[p].rectTransform.SetParent(turnLayer,false);paperBacks[p].rectTransform.anchoredPosition=pages[p].anchoredPosition;}
        void RestoreBack(int p){if(paperBacks[p].transform.parent!=pages[p]){paperBacks[p].rectTransform.SetParent(pages[p],false);paperBacks[p].rectTransform.anchoredPosition=Vector2.zero;}}
        void DeformPage(int p,float t){papers[p].columns=t>=0?12:1;papers[p].rows=t>=0?10:1;paperBacks[p].gameObject.SetActive(t>=0);paperBacks[p].columns=12;paperBacks[p].rows=10;paperBacks[p].turn=t;paperBacks[p].curlRadius=Current.curlRadius;paperBacks[p].SetVerticesDirty();papers[p].turn=t;papers[p].curlRadius=Current.curlRadius;papers[p].SetVerticesDirty();foreach(var v in bagViews[p])foreach(var g in v.layers){g.columns=t>=0?2:1;g.rows=t>=0?2:1;g.turn=t;g.curlRadius=Current.curlRadius;g.SetVerticesDirty();}}
        // Overlay 画布传 null；Screen Space - Camera 必须传画布相机，否则屏幕点换算不成设计坐标。
        public Camera UICamera
        {
            get
            {
                if(!canvas)BindCanvas();
                if(!canvas||canvas.renderMode==RenderMode.ScreenSpaceOverlay)return null;
                return canvas.worldCamera?canvas.worldCamera:Camera.main;
            }
        }
        Vector2 Design(Vector2 screen){RectTransformUtility.ScreenPointToLocalPointInRectangle(root,screen,UICamera,out var p);return new Vector2(p.x,-p.y);}
        Vector2 Location(ImprintView view){Vector3 p=root.InverseTransformPoint(view.transform.position);return new Vector2(p.x,-p.y);}
        void Position(ImprintView v,Vector2 p){((RectTransform)v.transform).anchoredPosition=new Vector2(p.x,-p.y);}
        public void BeginDrag(ImprintView source,Vector2 screen)
        {
            if(Busy||source.Part==null)return;CompleteReturn();Touch();picked=null;dragSource=source;ignoreClickFrame=Time.frameCount;
            dragProxy.Resize(((RectTransform)source.transform).rect.size);dragProxy.Show(source.Part);dragProxy.gameObject.SetActive(true);var p=Location(source);Position(dragProxy,p);dragOffset=p-Design(screen);source.group.alpha=.15f;overlay.SetAsLastSibling();
            Tell(source.backpack?"拖至左侧对应形状松手装备":"拖回右侧背包松手拆卸");
        }
        public void Drag(Vector2 screen){if(!dragSource)return;Position(dragProxy,Design(screen)+dragOffset);}
        public void EndDrag(Vector2 screen)
        {
            if(!dragSource)return;ignoreClickFrame=Time.frameCount;var source=dragSource;dragSource=null;var p=Design(screen);bool handled=false;
            if(source.backpack){for(int i=0;i<6;i++){var target=EquippedViews[i];if(target.gameObject.activeInHierarchy&&target.type==source.Part.type&&RectTransformUtility.RectangleContainsScreenPoint((RectTransform)target.transform,screen,UICamera)){CommitEquip(source.Part,target,new Vector2(dragProxy.transform.localPosition.x,-dragProxy.transform.localPosition.y));handled=true;break;}}}
            else if(p.x>=1110&&p.x<=1810&&p.y>=86&&p.y<=935){var part=source.Part;var from=new Vector2(dragProxy.transform.localPosition.x,-dragProxy.transform.localPosition.y);if(Release(part)){StartReturn(part,from);handled=true;}}
            if(!handled){snapSuccess=false;snapSize=((RectTransform)dragProxy.transform).rect.size;Refresh();snapFrom=new Vector2(dragProxy.transform.localPosition.x,-dragProxy.transform.localPosition.y);snapTo=Location(source);snapTarget=source;snapAge=0;source.group.alpha=0;Tell(source.backpack?"未装备：请放入已解锁的同类位置":"请先放回右侧背包，再装备到其他印记");}
            if(snapAge<0)dragProxy.gameObject.SetActive(false);
        }
        public bool CommitEquip(ImprintPart part,ImprintView target,Vector2 from)
        {
            if(!Inventory.Equip(part,target.slot,out var old))return false;var oldPos=Location(target);Refresh();snapSuccess=true;snapSize=((RectTransform)dragProxy.transform).rect.size;snapTarget=target;contacted=false;contactBurst.Stop();snapTarget.group.alpha=0;snapFrom=from;snapTo=Location(target);snapAge=0;dragProxy.Show(part);dragProxy.gameObject.SetActive(true);Position(dragProxy,from);
            contactQuality=part.quality;if(old!=null)StartReturn(old,oldPos);Tell(old==null?"已装备，立即生效":"已替换，原零件返回背包");Equipped?.Invoke(part);Touch();return true;
        }
        void StartReturn(ImprintPart part,Vector2 from){CompleteReturn();returnProxy.Show(part);returnProxy.gameObject.SetActive(true);returnFrom=from;returnSize=new Vector2(267,297);returnProxy.Resize(returnSize);int i=Inventory.VisibleIndex(part);returnTarget=i>=0?bagViews[activePage][i]:null;returnTo=returnTarget?Location(returnTarget):new Vector2(1550,760);if(returnTarget)returnTarget.group.alpha=0;else Tell("零件已返回背包（当前筛选或页面不可见）");returnAge=0;Position(returnProxy,from);}
        // 统一拆卸入口：拖回背包、Delete 键、以及业务侧清理槽位都走这里，抛出 Unequipped 让业务侧回写配置。
        public bool Release(ImprintPart part)
        {
            if(part==null||part.slot<0||Inventory==null)return false;int slot=part.slot;
            if(!Inventory.Unequip(part))return false;Refresh();Unequipped?.Invoke(part,slot);return true;
        }
        void CompleteReturn(){if(returnTarget)returnTarget.group.alpha=1;returnTarget=null;returnAge=-1;if(returnProxy)returnProxy.gameObject.SetActive(false);}
        public void PickOrDrop(ImprintView view)
        {
            if(Time.frameCount<=ignoreClickFrame)return;if(Busy)return;if(picked==null){if(view.Part==null)return;picked=view;Tell(view.backpack?"已选中：点击左侧同类位置装备；Esc 取消":"已选中：按 Delete 拆卸；Esc 取消");return;}
            if(picked.backpack&&!view.backpack&&view.type==picked.Part.type){CommitEquip(picked.Part,view,Location(picked));picked=null;}else{picked=view.Part!=null?view:null;Tell("已更新选择");}
        }
        void TriggerFlow(int slot)
        {
            if(!Current.flowEnabled||Current.reducedMotion||slot<0||slot>=3||counts[slot]==0)return;
            flowStart[slot]=time;nextFlow[slot]=time+(counts[slot]==2?Current.fullInterval:Current.halfInterval);WriteFlowProgress();
        }
        void WriteFlowProgress(){RuntimeMaterial.SetVector("_FlowProgress",new Vector4((time-flowStart[0])/Current.flowDuration,(time-flowStart[1])/Current.flowDuration,(time-flowStart[2])/Current.flowDuration,0));}
        public void CancelMotion(){if(!initialized)return;dragSource=null;picked=null;snapAge=-1;turnAge=-1;queuedPage=false;CompleteReturn();dragProxy.gameObject.SetActive(false);contactBurst.Stop();for(int p=0;p<2;p++){DeformPage(p,-1);RestoreBack(p);papers[p].color=Color.white;if(pages[p].parent!=pageHome)pages[p].SetParent(pageHome,false);}Refresh();}
        public void PlayEntrance(){CancelMotion();black.Configure(new FullScreenTransitionSettings(),Current.reducedMotion);black.PlayEntrance();}
        public void PlayExit(){CancelMotion();black.Configure(new FullScreenTransitionSettings(),Current.reducedMotion);black.PlayExit();}
        public void ResetPlayback(){CancelMotion();time=0;lastTouch=0;for(int s=0;s<3;s++){flowStart[s]=-1000;nextFlow[s]=1+s*2;}cornerHoverAge=0;previousCornerHover=false;Paused=false;PlayEntrance();}
        public void SetBackground(bool on){var p=Current.Clone();p.backgroundEnabled=on;Apply(p);}
        void Update()
        {
            if(!initialized)return;if(deferredCancel){deferredCancel=false;CancelMotion();}float dt=Paused?0:Mathf.Min(.05f,Time.unscaledDeltaTime);time+=dt;RuntimeMaterial.SetFloat("_MotionTime",time);
            // Sampled-alpha multiplier avoids Color32 clipping and keeps the breath visible near full opacity.
            Set("_BackgroundIntensity",Current.backgroundEnabled?Current.backgroundOpacity*(1-(Current.reducedMotion?0:Current.backgroundAmplitude*(.5f-.5f*Mathf.Cos(time*6.283185f/Current.backgroundPeriod)))):0);
            if(Current.flowEnabled&&!Current.reducedMotion)for(int s=0;s<3;s++)if(counts[s]>0&&time>=nextFlow[s])TriggerFlow(s);
            WriteFlowProgress();
            for(int p=0;p<2;p++)foreach(var v in bagViews[p])v.UpdateHover(dt);
            if(messageAge>0){messageAge-=dt;if(messageAge<=0)message.text="";}
            if(turnAge>=0){turnAge+=dt;float duration=Current.reducedMotion?.16f:Current.turnDuration;float t=turnAge/duration;if(Current.reducedMotion){papers[activePage].color=new Color(1,1,1,1-t);foreach(var v in bagViews[activePage])v.group.alpha=1-t;}else DeformPage(activePage,t);if(t>=1){DeformPage(activePage,-1);papers[activePage].color=Color.white;RestoreBack(activePage);pages[activePage].gameObject.SetActive(false);activePage=1-activePage;turnAge=-1;Refresh();if(queuedPage){queuedPage=false;NextPage();}}}
            if(snapAge>=0){
                snapAge+=dt;float contactTime=Current.snapDuration*.3f;float move=Mathf.Clamp01(snapAge/contactTime);
                dragProxy.Resize(Vector2.Lerp(snapSize,((RectTransform)snapTarget.transform).rect.size,ImprintMath.Ease(move)));Position(dragProxy,Vector2.Lerp(snapFrom,snapTo,move*move));
                if(snapSuccess&&move>=1&&!contacted){contacted=true;TriggerFlow(snapTarget.slot);var point=new Vector2(snapTo.x+((RectTransform)snapTarget.transform).rect.width/2,-snapTo.y-((RectTransform)snapTarget.transform).rect.height/2);contactBurst.Play(snapTarget.type,contactQuality,point,Current);}
                float age=snapAge-contactTime;float recovery=Mathf.Clamp01((age-Current.contactHold)/Mathf.Max(.05f,Current.snapDuration-contactTime));
                float compression=snapSuccess&&age>=0?Current.contactCompression*(1-ImprintMath.Ease(recovery)):0;
                float rebound=snapSuccess&&age>Current.contactHold?Current.snapScale*Mathf.Sin(recovery*Mathf.PI)*Mathf.Exp(-recovery*2):0;
                dragProxy.visual.localScale=new Vector3(1+compression*.55f+rebound,1-compression+rebound,1);
                if(snapAge>=Current.snapDuration+(snapSuccess?Current.contactHold:0)){if(snapTarget)snapTarget.group.alpha=1;snapTarget=null;snapAge=-1;dragProxy.gameObject.SetActive(false);}
            }
            // The four-layer tail outlives snap completion and is reused at the next contact.
            contactBurst.Tick(dt,Current);
            if(returnAge>=0){returnAge+=dt;float t=Mathf.Clamp01(returnAge/Current.returnDuration);Vector2 p=Vector2.Lerp(returnFrom,returnTo,ImprintMath.Ease(t));p.y-=Mathf.Sin(t*Mathf.PI)*65;Position(returnProxy,p);returnProxy.Resize(Vector2.Lerp(returnSize,new Vector2(168,187),t));returnProxy.group.alpha=returnTarget?1:1-t*.9f;if(t>=1)CompleteReturn();}
            if(!Paused){
            float targetCorner=0;bool driving=false;
            if(CornerHovered!=previousCornerHover){
                if(CornerHovered&&cornerWindPose){windRecoverFrom=cornerValue;windRecoverAge=0;cornerValue=0;cornerWindPose=false;}
                cornerHoverAge=0;cornerFrom=cornerValue;Touch();
            }previousCornerHover=CornerHovered;
            if(Current.cornerEnabled&&!Current.reducedMotion&&Inventory.PageCount>1&&(turnAge>=0||!Busy)){
                if(CornerHovered){
                    driving=true;cornerWindPose=false;cornerBlendAmplitude=Current.cornerAmount;cornerHoverAge+=dt;
                    targetCorner=Mathf.Lerp(cornerFrom,Current.cornerAmount,Mathf.SmoothStep(0,1,cornerHoverAge/Current.cornerEnter));
                }else{
                    if(cornerValue>0&&!cornerWindPose){driving=true;cornerHoverAge+=dt;targetCorner=Mathf.Lerp(cornerFrom,0,Mathf.SmoothStep(0,1,cornerHoverAge/(Current.cornerEnter*1.2f)));}
                    float age=time-lastTouch;
                    if(!driving&&age>Current.cornerWindInterval){float t=(age-Current.cornerWindInterval)/Current.cornerWindDuration;
                        if(t<1){driving=true;cornerWindPose=true;cornerBlendAmplitude=Current.cornerWindAmount;targetCorner=Current.cornerWindAmount*(t<.33f?Mathf.SmoothStep(0,1,t/.33f):1-Mathf.SmoothStep(0,1,(t-.33f)/.67f));}
                        else lastTouch=time;}
                }
            }
            float next=driving?targetCorner:Mathf.MoveTowards(cornerValue,0,dt/Current.cornerEnter);
            bool wind=cornerWindPose&&next>0&&!CornerHovered;
            if(corner.windCorner!=wind){corner.windCorner=wind;corner.SetMaterialDirty();corner.SetVerticesDirty();}
            float recoverDuration=Mathf.Min(.12f,Current.cornerEnter*.25f);windRecoverAge+=dt;
            float residual=windRecoverFrom*(1-Mathf.SmoothStep(0,1,windRecoverAge/recoverDuration));
            float lift=wind?next:residual,pose=wind?0:next;
            if(next!=cornerValue||corner.windLift!=lift||corner.corner!=pose||corner.windAngle!=Current.cornerWindAngle||corner.windScale!=Current.cornerWindScale){
                cornerValue=next;corner.corner=pose;corner.windLift=lift;corner.windAngle=Current.cornerWindAngle;corner.windScale=Current.cornerWindScale;corner.SetVerticesDirty();
            }

            }
            #if ENABLE_LEGACY_INPUT_MANAGER
            bool typing=EventSystem.current&&EventSystem.current.currentSelectedGameObject&&EventSystem.current.currentSelectedGameObject.GetComponent<TMP_InputField>();
            if(!typing&&Input.GetKeyDown(KeyCode.Escape)){CancelMotion();Tell("已取消当前操作");}
            if(!typing&&Input.GetKeyDown(KeyCode.Delete)&&picked&&!picked.backpack){var part=picked.Part;var from=Location(picked);picked=null;if(Release(part))StartReturn(part,from);}
            #endif
        }
        // Parent activation callbacks prohibit reparenting. Finish cancellation on the next active Update.
        void OnDisable(){if(initialized)deferredCancel=true;}
        void OnDestroy(){if(RuntimeMaterial)Destroy(RuntimeMaterial);}
    }
}
