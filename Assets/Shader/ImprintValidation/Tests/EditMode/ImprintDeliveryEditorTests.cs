using System;
using System.Linq;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using UnityEngine.UI;
using Miscalculation.Imprint;
using Miscalculation.Imprint.Editor;
namespace Miscalculation.Imprint.Validation.Tests
{
    public class ImprintDeliveryEditorTests
    {
        ImprintSettings settings;ImprintArt art;
        [SetUp]public void Setup(){settings=ScriptableObject.CreateInstance<ImprintSettings>();art=AssetDatabase.LoadAssetAtPath<ImprintArt>("Assets/ImprintMotion/Settings/ImprintArt.asset");}
        [TearDown]public void Cleanup(){UnityEngine.Object.DestroyImmediate(settings);}
        string Json()=>ImprintPreset.Create(settings.parameters,art,"测试").ToJson();
        [Test]public void DynamicGraphicHasNativeRendererBeforeFirstCanvasAccess()
        {
            var go=new GameObject("editor dynamic graphic",typeof(RectTransform));
            try { go.AddComponent<ImprintGraphic>();Assert.IsTrue(go.GetComponent<CanvasRenderer>(),"CanvasRenderer must exist before Graphic's lazy accessor runs"); }
            finally {UnityEngine.Object.DestroyImmediate(go);}
        }
        [Test]public void FullJsonRoundTrip(){var p=ImprintPreset.Parse(Json(),art);Assert.AreEqual(ImprintSettings.Version,p.version);Assert.AreEqual(settings.parameters.starSparkDelay,p.parameters.starSparkDelay);}
        [TestCase("missing")][TestCase("duplicate")][TestCase("trailing")][TestCase("schema")][TestCase("version")][TestCase("algorithm")][TestCase("type")][TestCase("nan")][TestCase("range")]
        public void InvalidJsonNeverMutatesSettings(string kind)
        {
            string json=Json();switch(kind){case "missing":json=json.Replace("\"backgroundEnabled\": true,","");break;case "duplicate":json=json.Replace("\"schema\": 1,","\"schema\": 1, \"schema\": 1,");break;case "trailing":json+=" garbage";break;case "schema":json=json.Replace("\"schema\": 1","\"schema\": 999");break;case "version":json=json.Replace("\"version\": \"1.0.15\"","\"version\": \"9.0.0\"");break;case "algorithm":json=json.Replace("imprint-nine-cel-hover-9","unknown");break;case "type":json=json.Replace("\"backgroundEnabled\": true","\"backgroundEnabled\": 1");break;case "nan":json=System.Text.RegularExpressions.Regex.Replace(json,@"""cornerEnter""\s*:\s*[-.0-9Ee+]+","\"cornerEnter\": NaN");break;case "range":json=System.Text.RegularExpressions.Regex.Replace(json,@"""cornerEnter""\s*:\s*[-.0-9Ee+]+","\"cornerEnter\": -1");break;}
            var original=settings.parameters;Assert.IsFalse(ImprintJsonImporter.ImportJson(json,settings,art,out _,false,false,false),kind);Assert.AreSame(original,settings.parameters);
        }
        [Test]public void ImportAndUndoRestoreWholeProfile(){var changed=settings.parameters.Clone();changed.backgroundOpacity=.37f;changed.cornerEnter=.83f;Assert.IsTrue(ImprintJsonImporter.ImportJson(ImprintPreset.Create(changed,art,"new").ToJson(),settings,art,out _,true,false,false));Assert.AreEqual(.83f,settings.parameters.cornerEnter);Undo.FlushUndoRecordObjects();Undo.PerformUndo();Assert.AreEqual(.12f,settings.parameters.cornerEnter);}
        [Test]public void LegacyProfileUpgradesWithNotice(){string json=Json().Replace("imprint-nine-cel-hover-9","imprint-small-similarity-wind-8").Replace("\"version\": \"1.0.15\"","\"version\": \"1.0.13\"");Assert.IsNotEmpty(ImprintPreset.Parse(json,art).importNote);}
        [Test]public void WritableGuardProtectsBundledDefaults(){Assert.IsFalse(ImprintJsonImporter.ImportJson(Json(),AssetDatabase.LoadAssetAtPath<ImprintSettings>("Assets/ImprintMotion/Settings/ImprintDefaults.asset"),art,out _));}
        [Test]public void ConsecutivePersistentImportsHaveSeparateUndoSteps(){string path="Assets/ImprintValidation/Tests/Editor_ImportUndo_tmp.asset";Assert.IsFalse(System.IO.File.Exists(path));var owned=ScriptableObject.CreateInstance<ImprintSettings>();AssetDatabase.CreateAsset(owned,path);try{var first=owned.parameters.Clone();first.backgroundOpacity=.61f;var second=owned.parameters.Clone();second.backgroundOpacity=.32f;Assert.IsTrue(ImprintJsonImporter.ImportJson(ImprintPreset.Create(first,art,"first").ToJson(),owned,art,out _,true,true,false));Assert.IsTrue(ImprintJsonImporter.ImportJson(ImprintPreset.Create(second,art,"second").ToJson(),owned,art,out _,true,true,false));Undo.FlushUndoRecordObjects();Undo.PerformUndo();Assert.AreEqual(.61f,owned.parameters.backgroundOpacity);}finally{Undo.ClearUndo(owned);AssetDatabase.DeleteAsset(path);}}
        [Test]public void CoreDoesNotReferenceDemo(){Assert.IsFalse(typeof(ImprintGraphic).Assembly.GetReferencedAssemblies().Any(a=>a.Name.Contains("Demo")||a.Name.Contains("DebugConsole")||a.Name.Contains("Validation")));}
        [Test]public void EditorBindingDoesNotCloneOrMutateSharedMaterial(){var before=EditorJsonUtility.ToJson(art.effectMaterial);var go=new GameObject("editor binding");var c=go.AddComponent<ImprintMotionContext>();c.art=art;c.Apply(new ImprintParameters());Assert.AreSame(art.effectMaterial,c.Material);Assert.AreEqual(before,EditorJsonUtility.ToJson(art.effectMaterial));UnityEngine.Object.DestroyImmediate(go);}
        [Test]public void NativeAtlasAndFixedQuadForAllNineFrames()
        {
            Assert.AreEqual(768,art.cornerHoverAtlas.width);Assert.AreEqual(768,art.cornerHoverAtlas.height);
            var go=new GameObject("visual",typeof(RectTransform));var graphic=go.AddComponent<ImprintGraphic>();graphic.sprite=art.Get("CornerSmall");graphic.cornerAtlas=art.cornerHoverAtlas;graphic.isCorner=true;graphic.raycastTarget=false;graphic.rectTransform.sizeDelta=new Vector2(236,215);
            var method=typeof(ImprintGraphic).GetMethod("OnPopulateMesh",System.Reflection.BindingFlags.Instance|System.Reflection.BindingFlags.NonPublic|System.Reflection.BindingFlags.DeclaredOnly);Vector3[] baseline=null;
            for(int i=0;i<9;i++){graphic.corner=i/8f;using(var vh=new VertexHelper()){method.Invoke(graphic,new object[]{vh});var mesh=new Mesh();vh.FillMesh(mesh);Assert.AreEqual(4,mesh.vertexCount);if(baseline==null)baseline=mesh.vertices;else CollectionAssert.AreEqual(baseline,mesh.vertices);Assert.AreEqual(i,graphic.CornerFrame);UnityEngine.Object.DestroyImmediate(mesh);}}
            UnityEngine.Object.DestroyImmediate(go);
        }
        [Test]public void CurlVerticesFiniteFor1024DeterministicConfigurations(){var random=new System.Random(42);for(int n=0;n<1024;n++){Vector2 size=new Vector2(100+(float)random.NextDouble()*1900,100+(float)random.NextDouble()*980);Vector2 p=Vector2.Scale(size,new Vector2((float)random.NextDouble(),(float)random.NextDouble()));var q=ImprintGraphic.Curl(p,size,(float)random.NextDouble(),.12f+(float)random.NextDouble()*.28f,out float face);Assert.IsTrue(ImprintMath.Finite(q.x)&&ImprintMath.Finite(q.y)&&ImprintMath.Finite(face));}}
        [Test]public void ParameterBoundariesValidate(){foreach(var spec in ImprintParameterSpec.All){var p=new ImprintParameters();spec.Set(p,spec.Min);p.Validate();spec.Set(p,spec.Max);p.Validate();spec.Set(p,float.NaN);Assert.Throws<ArgumentException>(()=>p.Validate());}}
    }
}
