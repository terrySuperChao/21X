using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using Unity.Profiling;
using UnityEngine;
using UnityEngine.EventSystems;
using Miscalculation.Imprint.Debugging;
namespace Miscalculation.Imprint.Validation
{
    public sealed partial class ImprintAudit:MonoBehaviour
    {
        public ImprintController controller;public ImprintConsole console;int errors;string dir;readonly List<string> passed=new List<string>();
        void Awake(){Application.logMessageReceived+=Log;}
        void OnDestroy(){Application.logMessageReceived-=Log;}
        void Log(string a,string b,LogType type){if(type==LogType.Error||type==LogType.Exception||type==LogType.Assert)errors++;}
        void Check(bool value,string name){if(!value)throw new Exception("Audit failed: "+name);passed.Add(name);}
        IEnumerator Start()
        {
            var args=Environment.GetCommandLineArgs();int i=Array.IndexOf(args,"-imprintAudit");if(i<0||i+1>=args.Length)yield break;dir=Path.GetFullPath(args[i+1]);Directory.CreateDirectory(dir);yield return null;console.SetVisible(false);
            if(Array.IndexOf(args,"-imprintConsoleOnly")>=0){yield return ConsoleFileChecks();File.WriteAllText(Path.Combine(dir,"complete.json"),"{\"errors\":"+errors+",\"passed\":"+passed.Count+"}");Application.Quit(errors==0?0:2);yield break;}
            Logic();yield return new WaitForSecondsRealtime(1.5f);yield return SlotAlignmentChecks();yield return RevisionChecks();yield return RadialFlowEvidence();yield return PaperRevisionChecks();yield return PointerChecks();yield return ConsoleFileChecks();yield return NativeColourChecks();yield return Capture("01-full-screen");
            console.SetVisible(true);yield return null;yield return Capture("02-console");console.SetVisible(false);
            controller.NextPage();yield return new WaitForSecondsRealtime(.1f);yield return Capture("03a-page-start");yield return new WaitForSecondsRealtime(.1f);yield return Capture("03-mid-page");yield return new WaitForSecondsRealtime(.1f);yield return Capture("03b-page-end");yield return new WaitForSecondsRealtime(.5f);
            controller.NextPage();controller.NextPage();controller.NextPage();yield return new WaitForSecondsRealtime(controller.Current.turnDuration*2+.25f);Check(!controller.Busy,"rapid paging settles");
            var p=controller.Inventory.BagAt(0);var target=controller.EquippedViews[p.type];Check(controller.CommitEquip(p,target,new Vector2(1250,200)),"equip commit");yield return new WaitForSecondsRealtime(.11f);yield return Capture("04-contact");yield return new WaitForSecondsRealtime(.09f);yield return Capture("04b-star");yield return new WaitForSecondsRealtime(.6f);controller.Inventory.Validate();Check(p.slot==0,"equip persists");
            var old=controller.Current.Clone();var bad=old.Clone();bad.flowWidth=float.NaN;bool refused=false;try{controller.Apply(bad);}catch(ArgumentException){refused=true;}Check(refused&&controller.Current.flowWidth==old.flowWidth,"invalid parameter transaction");
            string unknown=ImprintPreset.Create(controller.Current,controller.art,"test").ToJson().Replace("\"schema\": 1","\"schema\": 99");bool unknownRejected=false;try{ImprintPreset.Parse(unknown,controller.art);}catch(FormatException){unknownRejected=true;}Check(unknownRejected,"unknown schema rejected");
            string preset=Path.Combine(dir,"roundtrip.json");Check(console.TryExport(preset)&&console.TryImport(preset),"JSON export import");
            var reduced=old.Clone();reduced.reducedMotion=true;controller.Apply(reduced);controller.NextPage();yield return new WaitForSecondsRealtime(.3f);Check(!controller.Busy,"reduced motion page");controller.Apply(old);
            for(int n=0;n<3;n++){controller.gameObject.SetActive(false);yield return null;controller.gameObject.SetActive(true);yield return null;}Check(!controller.Busy,"disable enable cleanup");
            File.WriteAllText(Path.Combine(dir,"behavior.json"),JsonUtility.ToJson(new Behavior{passed=passed.ToArray(),errors=errors},true));
            var beforeWindPerf=controller.Current.Clone();var windPerf=beforeWindPerf.Clone();windPerf.cornerWindInterval=8;controller.Apply(windPerf);controller.Touch();yield return Measure("wind",false);controller.Apply(beforeWindPerf);controller.Touch();
            yield return Measure("idle",false);yield return Measure("interactive",true);
            foreach(var perfPart in controller.Inventory.Parts)perfPart.slot=-1;for(int slot=0;slot<3;slot++){controller.Inventory.Unlocked[slot]=true;for(int type=0;type<2;type++)foreach(var perfPart in controller.Inventory.Parts)if(perfPart.slot<0&&perfPart.type==type){perfPart.slot=slot;break;}}controller.Refresh();
            yield return Measure("three-full",true);yield return Measure("contact-paging",true);yield return Capture("06-final");
            File.WriteAllText(Path.Combine(dir,"complete.json"),"{\"errors\":"+errors+",\"passed\":"+passed.Count+"}");Application.Quit(errors==0?0:2);
        }

        IEnumerator SlotAlignmentChecks()
        {
            controller.CancelMotion();controller.Paused=true;var saved=new Dictionary<ImprintPart,int>();foreach(var p in controller.Inventory.Parts)saved[p]=p.slot;
            var unlocked=(bool[])controller.Inventory.Unlocked.Clone();
            for(int slot=0;slot<3;slot++){
                controller.Inventory.Unlocked[slot]=true;
                for(int count=0;count<=2;count++){
                    foreach(var p in controller.Inventory.Parts)p.slot=-1;
                    for(int type=0;type<count;type++)foreach(var p in controller.Inventory.Parts)if(p.type==type){p.slot=slot;break;}
                    controller.Refresh();string letter=((char)('A'+slot)).ToString(),state=count==2?"02":"01";
                    var plate=controller.root.Find("Slot "+slot).GetComponent<UnityEngine.UI.Image>();var flow=controller.root.Find("Flow "+slot).GetComponent<ImprintGraphic>();
                    Check(plate.sprite.name=="21x_mark__combination_"+letter+state,"slot "+letter+" count "+count+" correct plate");
                    Check(flow.gameObject.activeSelf==(count>0),"slot "+letter+" count "+count+" single merged highlight visibility");
                    Check(flow.rectTransform.rect==plate.rectTransform.rect&&flow.rectTransform.anchoredPosition==plate.rectTransform.anchoredPosition,"slot "+letter+" count "+count+" same full canvas registration");
                    if(count>0)Check(flow.sprite.name=="21x_mark__combination__"+letter+state+"_light"+(count==2?"07":"03"),"slot "+letter+state+" correct merged highlight");
                    yield return Capture("22-slot-"+letter+"-"+count);
                }
                foreach(var p in controller.Inventory.Parts)p.slot=-1;controller.Inventory.Unlocked[slot]=false;controller.Refresh();
                Check(controller.root.Find("Slot "+slot).GetComponent<UnityEngine.UI.Image>().sprite.name=="21x_mark__combination__lock","slot "+letterName(slot)+" shared locked plate");
            }
            foreach(var item in saved)item.Key.slot=item.Value;for(int slot=0;slot<3;slot++)controller.Inventory.Unlocked[slot]=unlocked[slot];controller.Refresh();controller.Paused=false;
            Check(controller.art.flowArrival.width==1764&&controller.art.flowArrival.height==1176,"six independent arrival maps packed in 3 by 2 atlas");
            var model=ImprintBootstrap.Fixture();var all=new List<ImprintPart>();for(int page=0;page<model.PageCount;page++){model.Page=page;for(int i=0;i<12;i++){var part=model.BagAt(i);if(part!=null)all.Add(part);}}
            bool sorted=true;for(int i=1;i<all.Count;i++){var a=all[i-1];var b=all[i];sorted&=a.quality>b.quality||(a.quality==b.quality&&(a.type<b.type||(a.type==b.type&&a.order<=b.order)));}Check(sorted&&all.Count==24,"quality descending then trigger before base then demo order across pages");
            File.WriteAllText(Path.Combine(dir,"bag-order.json"),JsonUtility.ToJson(new BagOrder{parts=all.ToArray()},true));
            yield return FlowContactChecks();
        }
        string letterName(int slot)=>((char)('A'+slot)).ToString();
        IEnumerator FlowContactChecks()
        {
            var pending=(float[])typeof(ImprintController).GetField("nextFlow",System.Reflection.BindingFlags.NonPublic|System.Reflection.BindingFlags.Instance).GetValue(controller);
            for(int i=0;i<3;i++)pending[i]=float.PositiveInfinity;
            typeof(ImprintController).GetMethod("TriggerFlow",System.Reflection.BindingFlags.NonPublic|System.Reflection.BindingFlags.Instance).Invoke(controller,new object[]{0});
            yield return new WaitForSecondsRealtime(.12f);ImprintPart part=null;foreach(var p in controller.Inventory.Parts)if(p.slot<0&&p.type==1){part=p;break;}
            controller.CommitEquip(part,controller.EquippedViews[3],new Vector2(1250,200));
            var star=controller.root.Find("Transient Visuals/Contact Star");float until=Time.realtimeSinceStartup+1;
            while(!star.gameObject.activeSelf&&Time.realtimeSinceStartup<until)yield return null;
            var progress=controller.RuntimeMaterial.GetVector("_FlowProgress");Check(star.gameObject.activeSelf&&progress.y<.1f,"contact star and target slot flow restart in same frame");Check(progress.x>.1f,"contact does not restart another slot flow");
            controller.Paused=true;yield return Capture("24-contact-flow-start");controller.Paused=false;
            float previous=progress.y;bool repeated=false;until=Time.realtimeSinceStartup+controller.Current.fullInterval+1;
            while(Time.realtimeSinceStartup<until){yield return null;float current=controller.RuntimeMaterial.GetVector("_FlowProgress").y;if(previous>1.15f&&current<.1f){repeated=true;break;}previous=current;}
            Check(repeated,"contact-triggered flow resumes full-slot interval loop");for(int i=0;i<3;i++)pending[i]=controller.EffectTime+1+i;controller.CancelMotion();var fixture=ImprintBootstrap.Fixture();controller.Inventory.Parts.Clear();controller.Inventory.Parts.AddRange(fixture.Parts);controller.Refresh();
        }
        [Serializable]sealed class BagOrder{public ImprintPart[] parts;}
        IEnumerator RevisionChecks()
        {
            var original=controller.Current.Clone();
            foreach(string name in new[]{"Type Filter","Quality Filter"}){
                var root=controller.root.Find(name);var button=root.GetComponent<UnityEngine.UI.Button>();var press=root.GetComponent<Miscalculation.Motion.Common.ButtonPressMotion>();
                var hitBefore=((RectTransform)root).rect;var data=new PointerEventData(EventSystem.current);
                ExecuteEvents.Execute(root.gameObject,data,ExecuteEvents.pointerEnterHandler);
                for(int n=0;n<2;n++){button.onClick.Invoke();yield return new WaitForSecondsRealtime(.065f);Check(press.visualRoot.localScale.y<.99f,name+" press "+(n+1));Check(((RectTransform)root).rect==hitBefore,name+" fixed hit rect");yield return new WaitForSecondsRealtime(.4f);}
                ExecuteEvents.Execute(root.gameObject,data,ExecuteEvents.pointerExitHandler);
            }
            controller.Inventory.TypeFilter=controller.Inventory.QualityFilter=-1;controller.Refresh();
            Check(controller.root.Find("Page Home").GetSiblingIndex()<controller.root.Find("Type Filter").GetSiblingIndex()&&controller.root.Find("Page Home").GetSiblingIndex()<controller.root.Find("Quality Filter").GetSiblingIndex(),"static paper stays below both filter buttons");
            Check(!controller.root.Find("Paper Backing"),"no stacked paper backgrounds");
            foreach(var g in controller.GetComponentsInChildren<ImprintGraphic>())if(g.name=="Paper")Check(g.sprite.name=="21x_mark__paper","multi page uses paper");
            controller.Filter(false);Check(controller.Inventory.QualityFilter==4,"first quality filter orange");
            foreach(var g in controller.GetComponentsInChildren<ImprintGraphic>())if(g.name=="Paper")Check(g.sprite.name=="21x_mark__paper01","single page uses paper01");
            controller.Inventory.QualityFilter=-1;controller.Refresh();
            bool hasUnlock=false;foreach(var component in controller.GetComponentsInChildren<MonoBehaviour>(true))if(component&&component.GetType().Name=="MemoryImageEffect")hasUnlock=true;Check(!hasUnlock,"unlock animation removed");
            var breath=original.Clone();breath.backgroundPeriod=4;breath.backgroundAmplitude=.95f;controller.Apply(breath);
            float low=10,high=-1;bool capturedLow=false,capturedHigh=false;float until=Time.realtimeSinceStartup+4.3f;
            while(Time.realtimeSinceStartup<until){yield return null;float value=controller.RuntimeMaterial.GetFloat("_BackgroundIntensity");low=Mathf.Min(low,value);high=Mathf.Max(high,value);
                if(value<.06f&&!capturedLow){capturedLow=true;yield return Capture("07-background-trough");}
                if(value>.94f&&!capturedHigh){capturedHigh=true;yield return Capture("08-background-peak");}}
            Check(high-low>.85f&&capturedLow&&capturedHigh,"background max amplitude spans visible range");controller.Apply(original);
            Check(controller.RuntimeMaterial.GetFloat("_OrangeBreathStrength")>0,"orange base breath configured");
            controller.Paused=true;controller.RuntimeMaterial.SetFloat("_MotionTime",2.1f);yield return Capture("09-orange-phase-a");controller.RuntimeMaterial.SetFloat("_MotionTime",4.6f);yield return Capture("10-orange-phase-b");controller.Paused=false;
            var contact=original.Clone();contact.snapDuration=.18f;contact.starDuration=.6f;controller.Apply(contact);
            var part=controller.Inventory.BagAt(0);controller.CommitEquip(part,controller.EquippedViews[part.type],new Vector2(1250,200));yield return new WaitForSecondsRealtime(.3f);
            var star=controller.root.Find("Transient Visuals/Contact Star");Check(!controller.Busy&&star.gameObject.activeSelf,"star survives completed snap");yield return Capture("11-star-tail");yield return new WaitForSecondsRealtime(.5f);
            Check(!star.gameObject.activeSelf,"star ends independently");controller.Apply(original);controller.CancelMotion();yield return ContactEvidence();
            var fixture=ImprintBootstrap.Fixture();controller.Inventory.Parts.Clear();controller.Inventory.Parts.AddRange(fixture.Parts);controller.Inventory.TypeFilter=controller.Inventory.QualityFilter=-1;controller.Inventory.Page=0;controller.Refresh();
        }

        IEnumerator RadialFlowEvidence()
        {
            controller.Paused=true;var starts=(float[])typeof(ImprintController).GetField("flowStart",System.Reflection.BindingFlags.NonPublic|System.Reflection.BindingFlags.Instance).GetValue(controller);var saved=(float[])starts.Clone();
            foreach(float phase in new[]{.05f,.35f,.65f,.95f}){starts[0]=controller.EffectTime-phase*controller.Current.flowDuration;yield return Capture("28-radial-"+Mathf.RoundToInt(phase*100));}
            for(int i=0;i<3;i++)starts[i]=saved[i];controller.Paused=false;
        }
        IEnumerator ContactEvidence()
        {
            var burst=controller.root.Find("Transient Visuals/Contact Star").GetComponent<ImprintContactBurst>();
            for(int type=0;type<2;type++){
                ImprintPart part=null;foreach(var candidate in controller.Inventory.Parts)if(candidate.slot<0&&candidate.type==type){part=candidate;break;}
                controller.CommitEquip(part,controller.EquippedViews[type],new Vector2(1250,200));float deadline=Time.realtimeSinceStartup+1;while(!burst.Playing&&Time.realtimeSinceStartup<deadline)yield return null;
                Check(burst.Playing&&burst.PartType==type&&burst.Layer(2).isActiveAndEnabled,"type "+type+" contact rim starts at contact");
                for(int layer=0;layer<4;layer++)Check(burst.Layer(layer).sprite.name==ImprintContactBurst.SourceName(type,part.quality,layer),"type "+type+" selects authored layer "+layer);
                var samples=new List<ContactSample>();float[] marks={.015f,.04f,.075f,.13f,.24f,.4f};int capture=0;float peak=0,recoil=10;bool sparksDelayed=false,tailOnly=false;
                while(burst.Playing){
                    var longRay=burst.Layer(0);float elapsed=burst.Age;
                    if(elapsed<=controller.Current.starBurstTime*2.5f)peak=Mathf.Max(peak,longRay.rectTransform.localScale.x);if(elapsed>.17f&&elapsed<.25f)recoil=Mathf.Min(recoil,longRay.rectTransform.localScale.x);
                    if(elapsed<.04f&&!burst.Layer(3).isActiveAndEnabled)sparksDelayed=true;
                    if(elapsed>.36f&&burst.Layer(3).isActiveAndEnabled&&!burst.Layer(2).isActiveAndEnabled)tailOnly=true;
                    var scales=new float[4];var alphas=new float[4];for(int i=0;i<4;i++){scales[i]=burst.Layer(i).rectTransform.localScale.x;alphas[i]=burst.Layer(i).isActiveAndEnabled?burst.Layer(i).color.a:0;}
                    samples.Add(new ContactSample{seconds=elapsed,scales=scales,alphas=alphas});
                    if(capture<marks.Length&&elapsed>=marks[capture]){controller.Paused=true;yield return Capture("35-burst-type-"+type+"-"+capture);controller.Paused=false;capture++;}
                    yield return null;
                }
                Check(peak>controller.Current.starOvershoot*controller.Current.starScale*.96f&&recoil<peak,"type "+type+" rays overshoot then recoil");Check(sparksDelayed&&tailOnly,"type "+type+" delayed sparks outlive contact rim");Check(!burst.gameObject.activeSelf,"type "+type+" all layers end cleanly");
                File.WriteAllText(Path.Combine(dir,"contact-curve-type-"+type+".json"),JsonUtility.ToJson(new ContactSeries{samples=samples.ToArray()},true));
            }
            var old=controller.Current.Clone();var reduced=old.Clone();reduced.reducedMotion=true;controller.Apply(reduced);burst.Play(0,4,Vector2.zero,reduced);Check(!burst.Playing&&!burst.gameObject.activeSelf,"reduced motion suppresses all four contact layers");controller.Apply(old);yield return BurstBoundaryChecks();
        }
        IEnumerator BurstBoundaryChecks()
        {
            controller.CancelMotion();controller.Paused=true;var burst=controller.root.Find("Transient Visuals/Contact Star").GetComponent<ImprintContactBurst>();var random=new System.Random(109);
            for(int n=0;n<1024;n++){
                var p=controller.Current.Clone();p.starDuration=n%2==0?.25f:.9f;p.starBurstTime=n%4<2?.025f:.12f;p.starOvershoot=n%8<4?1.1f:1.8f;p.starScale=n%16<8?.4f:1.6f;p.starSparkDelay=n%32<16?.05f:.4f;
                burst.Play(n%2,n%5,new Vector2(320,-300),p);burst.Tick((float)random.NextDouble()*p.starDuration,p);burst.Tick(0,p);
                for(int layer=0;layer<4;layer++){var g=burst.Layer(layer);var scale=g.rectTransform.localScale;CheckFinite(scale.x);CheckFinite(scale.y);if(g.color.a<0||g.color.a>1||g.raycastTarget)throw new Exception("Invalid contact layer state");}
                burst.Tick(p.starDuration,p);burst.Tick(0,p);if(burst.Playing)throw new Exception("Contact tail leaked beyond duration");
            }
            Check(true,"1024 deterministic contact parameter extremes finite, raycast safe, and bounded lifetime");burst.Stop();controller.Paused=false;yield return null;
        }
        static void CheckFinite(float value){if(!ImprintMath.Finite(value))throw new Exception("Nonfinite burst transform");}
        // Diagnostic framebuffer reads are bounded and run outside all performance windows.
        IEnumerator PaperRevisionChecks()
        {
            controller.CancelMotion();controller.Inventory.TypeFilter=controller.Inventory.QualityFilter=-1;controller.Inventory.Page=0;controller.Refresh();controller.Paused=true;
            var button=controller.root.Find("Next Page");var corner=button.GetComponentInChildren<ImprintGraphic>();corner.corner=0;controller.RuntimeMaterial.SetFloat("_CornerMix",0);corner.SetVerticesDirty();
            yield return new WaitForEndOfFrame();var shown=ScreenCapture.CaptureScreenshotAsTexture();corner.enabled=false;yield return new WaitForEndOfFrame();var hidden=ScreenCapture.CaptureScreenshotAsTexture();
            float visible=PixelDifference(shown,hidden,new RectInt(1640,825,100,90));Check(visible>.8f,"corner produces visible framebuffer pixels after Canvas batching");corner.enabled=true;Destroy(shown);Destroy(hidden);
            // Remove fixture items only for a direct comparison of the authored paper face.
            var views=controller.GetComponentsInChildren<ImprintView>();foreach(var v in views)if(v.backpack)v.group.alpha=0;
            var paper=controller.root.GetComponentsInChildren<ImprintGraphic>();RectTransform paperRect=null;foreach(var g in paper)if(g.name=="Paper")paperRect=g.rectTransform;var multiCorners=new Vector3[4];paperRect.GetWorldCorners(multiCorners);
            yield return Capture("17-multi-paper-alignment");yield return new WaitForEndOfFrame();var multi=ScreenCapture.CaptureScreenshotAsTexture();
            controller.Inventory.QualityFilter=4;controller.Refresh();foreach(var v in controller.GetComponentsInChildren<ImprintView>())if(v.backpack)v.group.alpha=0;
            yield return Capture("18-single-paper-alignment");yield return new WaitForEndOfFrame();var single=ScreenCapture.CaptureScreenshotAsTexture();float alignment=PixelDifference(multi,single,new RectInt(1250,180,450,580));
            var singleCorners=new Vector3[4];paperRect.GetWorldCorners(singleCorners);bool registered=true;for(int k=0;k<4;k++)registered&=(multiCorners[k]-singleCorners[k]).sqrMagnitude<.0001f;Check(registered,"single and multi authored canvases share exact world registration");Destroy(multi);Destroy(single);
            controller.Inventory.QualityFilter=-1;controller.Refresh();yield return Capture("19-turn-before");yield return new WaitForEndOfFrame();var before=ScreenCapture.CaptureScreenshotAsTexture();
            var beforeBounds=new Dictionary<ImprintGraphic,Bounds>();foreach(var g in controller.GetComponentsInChildren<ImprintGraphic>())if(g.isActiveAndEnabled&&g.sprite)beforeBounds[g]=GraphicWorldBounds(g);
            controller.NextPage();
            foreach(var g in controller.GetComponentsInChildren<ImprintGraphic>())if(g.isPaper&&g.turn>=0){if(g.backsideOnly)Check(g.transform.parent==controller.root.Find("Turning Page Layer"),"only reverse face is above filter buttons");else Check(g.transform.parent.parent==controller.root.Find("Page Home")&&g.frontsideOnly,"front face remains below filter buttons");}
            yield return Capture("20-turn-zero");yield return new WaitForEndOfFrame();var start=ScreenCapture.CaptureScreenshotAsTexture();float jump=PixelDifference(before,start,new RectInt(1120,140,665,765));float filters=PixelDifference(before,start,new RectInt(1228,19,222,115));Check(filters<.1f,"click zero frame leaves both filter buttons visibly unchanged");
            bool noJump=true;foreach(var entry in beforeBounds)if(entry.Key.turn>=0){var after=GraphicWorldBounds(entry.Key);noJump&=(after.center-entry.Value.center).sqrMagnitude<.01f&&(after.size-entry.Value.size).sqrMagnitude<.01f;}Check(noJump,"turn zero preserves actual paper and item mesh world bounds");Check(corner.gameObject.activeInHierarchy&&corner.turn<0&&corner.compactCorner,"visible corner is independent from turning paper");Destroy(before);Destroy(start);
            foreach(var g in controller.GetComponentsInChildren<ImprintGraphic>())if(g.name=="Paper"&&g.turn<0)Check(g.sprite.name=="21x_mark__paper"&&g.effect==Vector4.zero,"exposed lower page retains original full stack and corner");
            typeof(ImprintController).GetField("turnAge",System.Reflection.BindingFlags.Instance|System.Reflection.BindingFlags.NonPublic).SetValue(controller,controller.Current.turnDuration*.65f);
            yield return null;yield return null;yield return Capture("21-turn-authored-colour");bool white=true;foreach(var g in controller.GetComponentsInChildren<ImprintGraphic>())if(g.isPaper&&g.turn>=0){var mesh=g.canvasRenderer.GetMesh();foreach(var c in mesh.colors32)if(c.r!=255||c.g!=255||c.b!=255)white=false;}
            Check(white,"turning paper front and back have no colour tint");
            File.WriteAllText(Path.Combine(dir,"paper-pixel-checks.json"),"{\"cornerVisibleMeanDelta\":"+visible.ToString(System.Globalization.CultureInfo.InvariantCulture)+",\"singleMultiMeanDelta\":"+alignment.ToString(System.Globalization.CultureInfo.InvariantCulture)+",\"turnZeroMeanDelta\":"+jump.ToString(System.Globalization.CultureInfo.InvariantCulture)+"}");
            controller.CancelMotion();controller.Paused=false;controller.Inventory.Page=0;controller.Refresh();
        }
        static Bounds GraphicWorldBounds(ImprintGraphic graphic)
        {
            var vertices=graphic.canvasRenderer.GetMesh().vertices;var result=new Bounds(graphic.transform.TransformPoint(vertices[0]),Vector3.zero);
            for(int k=1;k<vertices.Length;k++)result.Encapsulate(graphic.transform.TransformPoint(vertices[k]));return result;
        }
        static float PixelDifference(Texture2D a,Texture2D b,RectInt area)
        {
            var x=a.GetPixels32();var y=b.GetPixels32();long sum=0;for(int row=area.yMin;row<area.yMax;row++)for(int col=area.xMin;col<area.xMax;col++){int i=(a.height-1-row)*a.width+col;sum+=Math.Abs(x[i].r-y[i].r)+Math.Abs(x[i].g-y[i].g)+Math.Abs(x[i].b-y[i].b);}return sum/(float)(area.width*area.height*3);
        }
        [Serializable]sealed class ContactSample{public float seconds;public float[] scales,alphas;}
        [Serializable]sealed class ContactSeries{public ContactSample[] samples;}
        Vector2 ScreenPoint(ImprintView view)=>RectTransformUtility.WorldToScreenPoint(null,((RectTransform)view.transform).TransformPoint(((RectTransform)view.transform).rect.center));
        ImprintView VisibleBag(int type){foreach(var v in controller.GetComponentsInChildren<ImprintView>())if(v.backpack&&v.Part!=null&&v.Part.type==type)return v;return null;}
        void DragEvents(ImprintView view,Vector2 destination)
        {
            var data=new PointerEventData(EventSystem.current){position=ScreenPoint(view),button=PointerEventData.InputButton.Left};
            ExecuteEvents.Execute(view.gameObject,data,ExecuteEvents.beginDragHandler);data.position=destination;ExecuteEvents.Execute(view.gameObject,data,ExecuteEvents.dragHandler);ExecuteEvents.Execute(view.gameObject,data,ExecuteEvents.endDragHandler);
        }
        IEnumerator PointerChecks()
        {
            var source=VisibleBag(0);var part=source.Part;var hits=new List<RaycastResult>();var data=new PointerEventData(EventSystem.current){position=ScreenPoint(source)};EventSystem.current.RaycastAll(data,hits);Check(hits.Count>0&&hits[0].gameObject==source.gameObject,"visual layers do not steal raycast");
            var before=((RectTransform)source.transform).rect;ExecuteEvents.Execute(source.gameObject,data,ExecuteEvents.pointerEnterHandler);yield return new WaitForSecondsRealtime(.15f);Check(before==((RectTransform)source.transform).rect,"hover keeps hit rect fixed");
            DragEvents(source,ScreenPoint(controller.EquippedViews[0]));Check(part.slot==0,"pointer replace commits on release");yield return new WaitForSecondsRealtime(.6f);
            var equipped=controller.EquippedViews[0];DragEvents(equipped,ScreenPoint(controller.EquippedViews[2]));Check(part.slot==0,"pointer left to left returns to source");yield return new WaitForSecondsRealtime(.6f);
            var bagPoint=RectTransformUtility.WorldToScreenPoint(null,controller.root.TransformPoint(new Vector3(1500,-500,0)));DragEvents(equipped,bagPoint);Check(part.slot<0,"pointer unequip to backpack");yield return new WaitForSecondsRealtime(.5f);
            source=VisibleBag(1);part=source.Part;DragEvents(source,ScreenPoint(controller.EquippedViews[3]));Check(part.slot==1,"pointer equips matching empty half");yield return new WaitForSecondsRealtime(.5f);
            source=VisibleBag(0);part=source.Part;DragEvents(source,ScreenPoint(controller.EquippedViews[4]));Check(part.slot<0,"pointer rejects locked slot");yield return new WaitForSecondsRealtime(.5f);
            controller.CancelMotion();var fixture=ImprintBootstrap.Fixture();controller.Inventory.Parts.Clear();controller.Inventory.Parts.AddRange(fixture.Parts);controller.Inventory.Page=0;controller.Refresh();yield return null;
        }
        void Logic()
        {
            var m=ImprintBootstrap.Fixture();Check(m.Count==24&&m.PageCount==2,"two pages fixture");var p=m.BagAt(0);Check(m.Equip(p,0,out var replaced)&&replaced!=null,"atomic replace");Check(p.slot==0&&replaced.slot<0,"unique ownership");Check(!m.Equip(p,1,out _),"left to left rejected");Check(m.Unequip(p),"unequip");m.Validate();Check(!m.Equip(p,2,out _),"locked target rejected");m.Filter(true);Check(m.Page==0&&m.TypeFilter==0,"type filter cycle reset");m.Filter(false);for(int k=0;k<m.Count;k++){var item=m.BagAt(k);if(item!=null)Check(item.type==0&&item.quality==4,"filters intersection");}
            int[] expected={3,2,1,0,-1,4};foreach(int q in expected){m.Filter(false);Check(m.QualityFilter==q,"quality filter descending cycle "+q);}
            var random=new System.Random(1024);for(int n=0;n<1024;n++){float t=(float)random.NextDouble(),r=.12f+(float)random.NextDouble()*.28f;Vector2 a=ImprintGraphic.Curl(new Vector2((float)random.NextDouble()*808,(float)random.NextDouble()*980),new Vector2(808,980),t,r,out float face);if(!ImprintMath.Finite(a.x)||!ImprintMath.Finite(a.y)||!ImprintMath.Finite(face))throw new Exception("Nonfinite curl");}Check(true,"1024 seeded curl samples finite");
        }
        IEnumerator Capture(string name){yield return null;yield return new WaitForEndOfFrame();ScreenCapture.CaptureScreenshot(Path.Combine(dir,name+".png"));yield return null;yield return null;}
        IEnumerator Measure(string name,bool interactive)
        {
            console.gameObject.SetActive(false);for(int k=0;k<90;k++)yield return null;
            const int count=600;var graphics=controller.GetComponentsInChildren<ImprintGraphic>(true);var windGraphic=controller.root.Find("Next Page").GetComponentInChildren<ImprintGraphic>();int actualMax=0,windFrames=0;var times=new double[count];long gcMax=0,gcSum=0,drawMax=0,batchMax=0,passMax=0;
            var gc=ProfilerRecorder.StartNew(ProfilerCategory.Memory,"GC Allocated In Frame",1);var draw=ProfilerRecorder.StartNew(ProfilerCategory.Render,"Draw Calls Count",1);var batch=ProfilerRecorder.StartNew(ProfilerCategory.Render,"Batches Count",1);var pass=ProfilerRecorder.StartNew(ProfilerCategory.Render,"SetPass Calls Count",1);
            double last=Time.realtimeSinceStartupAsDouble;
            for(int k=0;k<count;k++){if(name=="contact-paging"&&k%90==65&&!controller.Busy){ImprintPart candidate=null;foreach(var part in controller.Inventory.Parts)if(part.slot<0){candidate=part;break;}if(candidate!=null)controller.CommitEquip(candidate,controller.EquippedViews[candidate.type],new Vector2(1250,200));}if(interactive&&k%90==0)controller.NextPage();yield return null;double now=Time.realtimeSinceStartupAsDouble;int quads=0;foreach(var graphic in graphics)if(graphic.isActiveAndEnabled&&graphic.sprite)quads+=graphic.isCorner?1:graphic.columns*graphic.rows;actualMax=Math.Max(actualMax,quads);if(windGraphic.windCorner)windFrames++;times[k]=(now-last)*1000;last=now;gcMax=Math.Max(gcMax,gc.LastValue);gcSum+=gc.LastValue;drawMax=Math.Max(drawMax,draw.LastValue);batchMax=Math.Max(batchMax,batch.LastValue);passMax=Math.Max(passMax,pass.LastValue);}
            bool valid=gc.Valid&&draw.Valid&&batch.Valid&&pass.Valid;gc.Dispose();draw.Dispose();batch.Dispose();pass.Dispose();double sum=0;foreach(double t in times)sum+=t;Array.Sort(times);
            Check(actualMax<=controller.MaxEffectQuads,name+" stays inside hard mesh cap");if(name=="wind")Check(windFrames>=10,"wind performance window contains an actual native-image gust");var result=new Metrics{scenario=name,version=ImprintSettings.Version,device=SystemInfo.graphicsDeviceName,width=Screen.width,height=Screen.height,frames=count,averageMs=sum/count,p95Ms=times[569],p99Ms=times[593],maxMs=times[599],fps=1000/(sum/count),gcMaxBytes=gcMax,gcTotalBytes=gcSum,drawMax=drawMax,batchesMax=batchMax,setPassMax=passMax,countersAvailable=valid,errors=errors,effectQuadCap=512,particles=0,renderTextures=0,actualEffectQuadMax=actualMax,windFrames=windFrames};File.WriteAllText(Path.Combine(dir,name+"-performance.json"),JsonUtility.ToJson(result,true));console.gameObject.SetActive(true);console.SetVisible(false);
        }
        [Serializable]sealed class Behavior{public string[] passed;public int errors;}
        [Serializable]sealed class Metrics{public string scenario,version,device;public int width,height,frames,errors,effectQuadCap,particles,renderTextures,actualEffectQuadMax,windFrames;public double averageMs,p95Ms,p99Ms,maxMs,fps;public long gcMaxBytes,gcTotalBytes,drawMax,batchesMax,setPassMax;public bool countersAvailable;}
    }
}
