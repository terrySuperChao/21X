using UnityEngine;
using Miscalculation.Imprint;
namespace Miscalculation.Imprint.Validation
{
    public sealed class ImprintBootstrap:MonoBehaviour
    {
        public ImprintController controller;
        void Awake(){Application.targetFrameRate=60;QualitySettings.vSyncCount=0;Application.runInBackground=true;controller.Bind(Fixture());}
        public static ImprintInventory Fixture()
        {
            var m=new ImprintInventory();m.Unlocked[1]=true;
            int[] types={0,1,0,0,0,1,1,1,0,0,0,1};int[] qualities={4,0,3,2,1,0,0,0,0,0,0,0};int[] icons={0,0,0,0,0,0,0,1,1,0,0,0};
            m.Parts.Add(new ImprintPart{id="preview-equipped-up",type=0,quality=2,icon=0,order=0,slot=0});
            m.Parts.Add(new ImprintPart{id="preview-equipped-down",type=1,quality=3,icon=0,order=1,slot=0});
            m.Parts.Add(new ImprintPart{id="preview-equipped-half",type=0,quality=4,icon=0,order=2,slot=1});
            for(int i=0;i<24;i++)m.Parts.Add(new ImprintPart{id="preview-bag-"+i,type=i<12?types[i]:i%2,quality=i<12?qualities[i]:i%5,icon=i<12?icons[i]:(i/2)%2,order=i+3,slot=-1});m.Normalize();return m;
        }
    }
}
