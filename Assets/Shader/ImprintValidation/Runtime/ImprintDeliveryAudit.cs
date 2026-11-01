using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using Unity.Profiling;
using UnityEngine;
using UnityEngine.UI;
using Miscalculation.Imprint.Debugging;
namespace Miscalculation.Imprint.Validation
{
    /// <summary>Validation host only. Never exported in the functional package.</summary>
    public sealed class ImprintDeliveryAudit:MonoBehaviour
    {
        string output,keys;int errors;readonly List<string> passed=new List<string>();ImprintController controller;
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]static void Install(){var a=Environment.GetCommandLineArgs();int n=Array.IndexOf(a,"-imprintDeliveryAudit");if(n<0||n+1>=a.Length)return;var go=new GameObject("Delivery audit").AddComponent<ImprintDeliveryAudit>();go.output=a[n+1];int k=Array.IndexOf(a,"-imprintKeys");if(k>=0&&k+1<a.Length)go.keys=a[k+1];}
        void Awake(){Application.logMessageReceived+=Log;}void OnDestroy(){Application.logMessageReceived-=Log;}
        void Log(string a,string b,LogType t){if(t==LogType.Error||t==LogType.Exception||t==LogType.Assert)errors++;}
        void Check(bool ok,string message){if(!ok)throw new Exception("Delivery audit: "+message);passed.Add(message);}
        IEnumerator Start()
        {
            Directory.CreateDirectory(output);yield return new WaitForSecondsRealtime(1.7f);controller=FindObjectOfType<ImprintController>();FindObjectOfType<ImprintConsole>().SetVisible(false);controller.Paused=true;
            // Pixel comparisons can pass vacuously when a hidden/minimized Player renders black.
            // One readback outside the measured window verifies that the paper is actually drawn.
            yield return new WaitForEndOfFrame();var preflight=ScreenCapture.CaptureScreenshotAsTexture();var preflightPixels=preflight.GetPixels32();int visiblePixels=0,paperPixels=0;
            for(int y=0;y<preflight.height;y++)for(int x=0;x<preflight.width;x++){var px=preflightPixels[y*preflight.width+x];if(px.r+px.g+px.b>30)visiblePixels++;if(x>1100&&x<1750&&y>150&&y<950&&px.r>130&&px.g>130&&px.b>130)paperPixels++;}
            Destroy(preflight);Check(visiblePixels>100000,"actual frame is rendered, not black");Check(paperPixels>10000,"backpack paper is actually visible");
            var corner=controller.root.Find("Next Page").GetComponentInChildren<ImprintGraphic>();
            Check(corner.cornerAtlas&&corner.cornerAtlas.width==768&&corner.enabled,"DEFAULT entry has nine-cel atlas with no preview flag");Check(!corner.raycastTarget,"corner visual does not intercept input");
            Vector3[] vertices=null;
            for(int i=0;i<9;i++){
                corner.corner=i/8f;corner.windLift=0;corner.windCorner=false;corner.SetAllDirty();Canvas.ForceUpdateCanvases();var mesh=corner.canvasRenderer.GetMesh();Check(mesh.vertexCount==4&&mesh.triangles.Length==6,"native cel "+i+" one quad");
                if(vertices==null)vertices=mesh.vertices;else for(int n=0;n<4;n++)Check((vertices[n]-mesh.vertices[n]).sqrMagnitude<.000001f,"native cel "+i+" fixed vertex "+n);
                Check(corner.CornerFrame==i,"native cel "+i+" index");yield return Capture("corner-"+i);
            }
            float[] keyDifferences=new float[3];string[] names={"翻页-小.png","翻页-中.png","翻页-大.png"};
            for(int i=0;i<3;i++){
                corner.corner=i*.5f;corner.SetAllDirty();yield return null;yield return new WaitForEndOfFrame();var native=ScreenCapture.CaptureScreenshotAsTexture();
                var source=new Texture2D(2,2,TextureFormat.RGBA32,false);source.LoadImage(File.ReadAllBytes(Path.Combine(keys,names[i])));var sprite=Sprite.Create(source,new Rect(0,0,236,215),Vector2.zero);
                var saved=corner.sprite;corner.isCorner=false;corner.sprite=sprite;corner.columns=corner.rows=1;corner.SetAllDirty();yield return null;yield return new WaitForEndOfFrame();var reference=ScreenCapture.CaptureScreenshotAsTexture();
                var a=native.GetPixels32();var b=reference.GetPixels32();double sum=0;int count=0;for(int y=159;y<374;y++)for(int x=1518;x<1754;x++){int n=y*1920+x;sum+=Math.Abs(a[n].r-b[n].r)+Math.Abs(a[n].g-b[n].g)+Math.Abs(a[n].b-b[n].b);count+=3;}
                keyDifferences[i]=(float)(sum/count);Check(keyDifferences[i]<.1f,"original key "+i+" GPU pixels unchanged");corner.isCorner=true;corner.sprite=saved;corner.SetAllDirty();Destroy(native);Destroy(reference);Destroy(sprite);Destroy(source);
            }
            controller.Paused=false;controller.CornerHovered=true;yield return new WaitForSecondsRealtime(.7f);Check(corner.CornerFrame==8,"hover reaches large and holds");controller.NextPage();yield return new WaitForSecondsRealtime(.12f);Check(corner.CornerFrame==8,"large remains visible DURING page turn");yield return new WaitForSecondsRealtime(.6f);Check(corner.CornerFrame==8,"large remains after page turn");controller.CornerHovered=false;yield return new WaitForSecondsRealtime(.7f);Check(corner.CornerFrame==0,"exit returns small");
            yield return Capture("default-screen");
            var parameters=controller.Current.Clone();var stress=parameters.Clone();stress.cornerWindInterval=8;controller.Apply(stress);
            for(int i=0;i<90;i++){corner.corner=(i%17<9?i%17:16-i%17)/8f;corner.SetVerticesDirty();yield return null;}
            var graphics=controller.root.GetComponentsInChildren<ImprintGraphic>(true);const int total=600;double[] times=new double[total];long gcMax=0,drawMax=0,batchesMax=0,setPassMax=0;int quadsMax=0;
            var gc=ProfilerRecorder.StartNew(ProfilerCategory.Memory,"GC Allocated In Frame",1);var draws=ProfilerRecorder.StartNew(ProfilerCategory.Render,"Draw Calls Count",1);var batches=ProfilerRecorder.StartNew(ProfilerCategory.Render,"Batches Count",1);var passes=ProfilerRecorder.StartNew(ProfilerCategory.Render,"SetPass Calls Count",1);double last=Time.realtimeSinceStartupAsDouble;
            for(int n=0;n<total;n++){
                if(n%60==0)controller.CornerHovered=!controller.CornerHovered;
                if(n%150==0)controller.NextPage();
                if(n%120==40){var part=controller.Inventory.BagAt(0);if(part!=null)controller.CommitEquip(part,controller.EquippedViews[part.type],new Vector2(1250,200));}
                yield return null;double now=Time.realtimeSinceStartupAsDouble;times[n]=(now-last)*1000;last=now;gcMax=Math.Max(gcMax,gc.LastValue);drawMax=Math.Max(drawMax,draws.LastValue);batchesMax=Math.Max(batchesMax,batches.LastValue);setPassMax=Math.Max(setPassMax,passes.LastValue);
                int q=0;foreach(var g in graphics)if(g.isActiveAndEnabled&&g.sprite)q+=g.isCorner?1:Mathf.Clamp(g.columns,1,16)*Mathf.Clamp(g.rows,1,12);quadsMax=Math.Max(quadsMax,q);
            }
            bool counters=gc.Valid&&draws.Valid&&batches.Valid&&passes.Valid;gc.Dispose();draws.Dispose();batches.Dispose();passes.Dispose();double sumTime=0;foreach(double t in times)sumTime+=t;Array.Sort(times);
            Check(counters&&drawMax>0&&batchesMax>0,"performance sampled actual GPU draws");
            Check(quadsMax<=512,"screen quad hard budget 512");Check(errors==0,"no prohibited Player errors");
            File.WriteAllText(Path.Combine(output,"delivery-player.json"),JsonUtility.ToJson(new Report{version=ImprintSettings.Version,device=SystemInfo.graphicsDeviceName,width=Screen.width,height=Screen.height,frames=total,averageMs=sumTime/total,p95Ms=times[569],p99Ms=times[593],maxMs=times[599],fps=1000/(sumTime/total),gcMaxBytes=gcMax,drawMax=drawMax,batchesMax=batchesMax,setPassMax=setPassMax,quadMax=quadsMax,quadLimit=512,cornerQuads=1,contactQuadsPerBurst=4,particles=0,renderTextures=0,countersAvailable=counters,keyMeanDelta255=keyDifferences,errors=errors,passed=passed.ToArray()},true));
            File.WriteAllText(Path.Combine(output,"delivery-complete.json"),"{\"errors\":"+errors+",\"passed\":"+passed.Count+"}");Application.Quit(errors==0?0:2);
        }
        IEnumerator Capture(string name){yield return null;yield return new WaitForEndOfFrame();ScreenCapture.CaptureScreenshot(Path.Combine(output,name+".png"));yield return null;}
        [Serializable]sealed class Report{public string version,device;public int width,height,frames,quadMax,quadLimit,cornerQuads,contactQuadsPerBurst,particles,renderTextures,errors;public double averageMs,p95Ms,p99Ms,maxMs,fps;public long gcMaxBytes,drawMax,batchesMax,setPassMax;public bool countersAvailable;public float[] keyMeanDelta255;public string[] passed;}
    }
}
