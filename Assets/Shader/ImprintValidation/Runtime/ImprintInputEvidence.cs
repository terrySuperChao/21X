using System;
using System.IO;
using UnityEngine;
namespace Miscalculation.Imprint.Validation
{
    // Optional validation instrumentation. Never included in the reusable motion module.
    public sealed class ImprintInputEvidence:MonoBehaviour
    {
        public ImprintController controller;int clicks;
        void Update()
        {
            if(Input.GetMouseButtonDown(0))clicks++;
            if(!Input.GetKeyDown(KeyCode.F9))return;
            string folder=Path.GetFullPath(Path.Combine(Application.dataPath,"../../../Validation/physical-input"));Directory.CreateDirectory(folder);
            string id=DateTime.Now.ToString("HHmmssfff");var m=controller.Inventory;
            var result=new Record{mousePresses=clicks,page=m.Page,typeFilter=m.TypeFilter,qualityFilter=m.QualityFilter,parts=m.Parts.ToArray(),parameters=controller.Current.Clone()};
            File.WriteAllText(Path.Combine(folder,id+".json"),JsonUtility.ToJson(result,true));ScreenCapture.CaptureScreenshot(Path.Combine(folder,id+".png"));
        }
        [Serializable]sealed class Record{public int mousePresses,page,typeFilter,qualityFilter;public ImprintPart[] parts;public ImprintParameters parameters;}
    }
}
