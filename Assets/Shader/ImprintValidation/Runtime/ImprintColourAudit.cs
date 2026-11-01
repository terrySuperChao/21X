using System;
using System.Collections;
using System.IO;
using UnityEngine;
namespace Miscalculation.Imprint.Validation
{
    public sealed partial class ImprintAudit
    {
        [Serializable]sealed class NativePixel{public int x,y,r,g,b,a;}
        [Serializable]sealed class NativeColour{public string name;public int quality,kind,layer,width,height;public NativePixel[] pixels;}
        [Serializable]sealed class NativeColours{public NativeColour[] entries;}
        [Serializable]sealed class NativeColourReport{public int assets,pixels,maxChannelError255;}
        IEnumerator NativeColourChecks()
        {
            var reference=JsonUtility.FromJson<NativeColours>(Resources.Load<TextAsset>("ImprintNativeColourSamples").text);
            var burst=controller.root.Find("Transient Visuals/Contact Star").GetComponent<ImprintContactBurst>();controller.Paused=true;
            for(int q=0;q<5;q++)for(int type=0;type<2;type++){
                burst.Play(type,q,new Vector2(317,type==0?-304:-455),controller.Current);
                for(int layer=0;layer<4;layer++){
                    var expected=Array.Find(reference.entries,e=>e.quality==q&&e.kind==type&&e.layer==layer);var graphic=burst.Layer(layer);
                    Check(graphic.sprite&&graphic.sprite.name==expected.name&&graphic.rectTransform.rect.size==new Vector2(expected.width,expected.height),"native colour sprite "+q+" type "+type+" layer "+layer);
                }
                burst.Tick(.08f,controller.Current);burst.Tick(0,controller.Current);yield return Capture("41-native-burst-"+q+"-"+type);burst.Stop();
            }
            // Bounded diagnostic framebuffer reads, excluded from performance windows.
            // Draw actual production material with white vertices against black at native size.
            var diagnostic=ImprintUI.Rect("Native RGB diagnostic",controller.root,0,0,1920,1080);
            ImprintUI.Image("Black reference",diagnostic,600,80,820,430,null,Color.black);
            var up=ImprintUI.Graphic("Trigger source",diagnostic,620,100,400,392,null,controller.RuntimeMaterial);
            var down=ImprintUI.Graphic("Base source",diagnostic,1100,100,284,304,null,controller.RuntimeMaterial);
            int maxError=0,pixelCount=0;
            for(int q=0;q<5;q++){
                int layer=q%4;var a=Array.Find(reference.entries,e=>e.quality==q&&e.kind==0&&e.layer==layer);var b=Array.Find(reference.entries,e=>e.quality==q&&e.kind==1&&e.layer==layer);
                up.Set(controller.art.Get(a.name),new Vector4(7,0,0,0));down.Set(controller.art.Get(b.name),new Vector4(7,0,0,0));
                yield return Capture("42-native-RGB-"+q);yield return new WaitForEndOfFrame();var screenshot=ScreenCapture.CaptureScreenshotAsTexture();var pixels=screenshot.GetPixels32();
                foreach(var entry in new[]{a,b})foreach(var sample in entry.pixels){
                    int x=(entry.kind==0?620:1100)+sample.x,y=100+sample.y;var actual=pixels[(screenshot.height-1-y)*screenshot.width+x];
                    maxError=Math.Max(maxError,Math.Abs(actual.r-Mathf.RoundToInt(sample.r*sample.a/255f)));maxError=Math.Max(maxError,Math.Abs(actual.g-Mathf.RoundToInt(sample.g*sample.a/255f)));maxError=Math.Max(maxError,Math.Abs(actual.b-Mathf.RoundToInt(sample.b*sample.a/255f)));pixelCount++;
                }
                Destroy(screenshot);
            }
            Check(maxError<=2&&pixelCount==60,"production shader preserves original source RGB with alpha, five qualities and both types");
            File.WriteAllText(Path.Combine(dir,"native-colour-pixels.json"),JsonUtility.ToJson(new NativeColourReport{assets=40,pixels=pixelCount,maxChannelError255=maxError},true));
            Destroy(diagnostic.gameObject);burst.Stop();controller.Paused=false;yield return null;
        }
    }
}
