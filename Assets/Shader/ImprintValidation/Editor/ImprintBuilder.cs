using System.IO;
using System.Collections.Generic;
using Miscalculation.Imprint;
using Miscalculation.Imprint.Debugging;
using Miscalculation.Imprint.Validation;
using TMPro;
using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.EventSystems;
public static class ImprintBuilder
{
    const string Base="Assets/ImprintMotion/";const string Scene="Assets/ImprintValidation/Scenes/Imprint.unity";
    public static void Build()
    {
        Prepare();var result=BuildPipeline.BuildPlayer(new BuildPlayerOptions{scenes=new[]{Scene},locationPathName=Path.GetFullPath("../UnityArtifacts/Builds/v"+ImprintSettings.Version+"/ImprintValidation.exe"),target=BuildTarget.StandaloneWindows64,options=BuildOptions.Development});
        if(result.summary.result!=BuildResult.Succeeded||ShaderUtil.ShaderHasError(Shader.Find("Miscalculation/Imprint/UI")))throw new System.Exception("Build failed or imprint shader has compile errors: "+result.summary.result);
        File.WriteAllText(Path.GetFullPath("../UnityArtifacts/current-player.json"),"{\"version\":\""+ImprintSettings.Version+"\",\"relativePath\":\"Builds/v"+ImprintSettings.Version+"/ImprintValidation.exe\"}");
    }
    [MenuItem("Tools/Miscalculation/Imprint/Prepare scene")]
    public static void Prepare()
    {
        foreach(string path in Directory.GetFiles(Base+"Art","*.png")){var imp=AssetImporter.GetAtPath(path) as TextureImporter;if(!imp)continue;imp.textureType=TextureImporterType.Sprite;imp.spriteImportMode=SpriteImportMode.Single;imp.spritePixelsPerUnit=100;imp.mipmapEnabled=false;imp.alphaIsTransparency=true;imp.isReadable=false;imp.textureCompression=TextureImporterCompression.Uncompressed;imp.maxTextureSize=2048;imp.wrapMode=TextureWrapMode.Clamp;imp.SaveAndReimport();}
        string sequencePath=Base+"Art/CornerHover9.png";
        var sequence=AssetImporter.GetAtPath(sequencePath) as TextureImporter;if(sequence){sequence.textureType=TextureImporterType.Default;sequence.mipmapEnabled=false;sequence.alphaIsTransparency=true;sequence.isReadable=false;sequence.textureCompression=TextureImporterCompression.Uncompressed;sequence.maxTextureSize=2048;sequence.npotScale=TextureImporterNPOTScale.None;sequence.wrapMode=TextureWrapMode.Clamp;sequence.filterMode=FilterMode.Bilinear;sequence.SaveAndReimport();}
        foreach(string path in Directory.GetFiles("Assets/ImprintDemo/Art","*.png")){var imp=AssetImporter.GetAtPath(path) as TextureImporter;if(!imp)continue;imp.textureType=TextureImporterType.Sprite;imp.spriteImportMode=SpriteImportMode.Single;imp.mipmapEnabled=false;imp.alphaIsTransparency=true;imp.textureCompression=TextureImporterCompression.Uncompressed;imp.SaveAndReimport();}
        var flow=AssetImporter.GetAtPath(Base+"Art/FlowArrival.png") as TextureImporter;flow.textureType=TextureImporterType.Default;flow.sRGBTexture=false;flow.alphaIsTransparency=false;flow.SaveAndReimport();
        Directory.CreateDirectory(Base+"Settings");Directory.CreateDirectory("Assets/ImprintValidation/Scenes");AssetDatabase.Refresh();
        var art=AssetDatabase.LoadAssetAtPath<ImprintArt>(Base+"Settings/ImprintArt.asset");if(!art){art=ScriptableObject.CreateInstance<ImprintArt>();AssetDatabase.CreateAsset(art,Base+"Settings/ImprintArt.asset");}
        var list=new List<Sprite>();foreach(var path in Directory.GetFiles(Base+"Art","*.png")){var s=AssetDatabase.LoadAssetAtPath<Sprite>(path);if(s)list.Add(s);}art.sprites=list.ToArray();art.contentHash="imprint-art-20261028-nine-cel";art.cornerHoverAtlas=AssetDatabase.LoadAssetAtPath<Texture2D>(Base+"Art/CornerHover9.png");art.flowArrival=AssetDatabase.LoadAssetAtPath<Texture2D>(Base+"Art/FlowArrival.png");
        string matPath=Base+"Settings/ImprintUI.mat";var mat=AssetDatabase.LoadAssetAtPath<Material>(matPath);if(!mat){mat=new Material(Shader.Find("Miscalculation/Imprint/UI"));AssetDatabase.CreateAsset(mat,matPath);}else{var clean=new Material(Shader.Find("Miscalculation/Imprint/UI"));EditorUtility.CopySerialized(clean,mat);Object.DestroyImmediate(clean);}art.effectMaterial=mat;EditorUtility.SetDirty(mat);
        EditorUtility.SetDirty(art);
        var settings=AssetDatabase.LoadAssetAtPath<ImprintSettings>(Base+"Settings/ImprintDefaults.asset");if(!settings){settings=ScriptableObject.CreateInstance<ImprintSettings>();AssetDatabase.CreateAsset(settings,Base+"Settings/ImprintDefaults.asset");}
        string approved=Path.GetFullPath("../presets/approved-20261028/Imprint_20261027_220113.json");settings.parameters=File.Exists(approved)?ImprintPreset.Parse(File.ReadAllText(approved),art).parameters:new ImprintParameters();EditorUtility.SetDirty(settings);
        var scene=EditorSceneManager.NewScene(NewSceneSetup.EmptyScene,NewSceneMode.Single);
        var cam=new GameObject("Camera",typeof(Camera)).GetComponent<Camera>();cam.clearFlags=CameraClearFlags.SolidColor;cam.backgroundColor=Color.black;cam.orthographic=true;cam.transform.position=new Vector3(0,0,-10);
        new GameObject("EventSystem",typeof(EventSystem),typeof(StandaloneInputModule));
        var font=AssetDatabase.LoadAssetAtPath<TMP_FontAsset>("Assets/ImprintValidation/Fonts/GlobalMotionChinese.asset");
        var canvas=Canvas("Game Canvas",0);var root=ImprintUI.Rect("Design 1920x1080",canvas.transform,0,0,1920,1080);
        var controller=root.gameObject.AddComponent<ImprintController>();controller.root=root;controller.art=art;controller.defaults=settings;controller.font=font;var demoSprites=new List<Sprite>();foreach(var path in Directory.GetFiles("Assets/ImprintDemo/Art","*.png")){var sprite=AssetDatabase.LoadAssetAtPath<Sprite>(path);if(sprite)demoSprites.Add(sprite);}controller.demoSprites=demoSprites.ToArray();
        var boot=new GameObject("Validation fixture").AddComponent<ImprintBootstrap>();boot.controller=controller;
        var dc=Canvas("Optional Debug Console",100);var cr=ImprintUI.Rect("Console",dc.transform,0,0,1920,1080);var console=cr.gameObject.AddComponent<ImprintConsole>();console.controller=controller;console.font=font;console.restoreLastSavedPreset=false;
        var audit=boot.gameObject.AddComponent<ImprintAudit>();audit.controller=controller;audit.console=console;var input=boot.gameObject.AddComponent<ImprintInputEvidence>();input.controller=controller;
        PlayerSettings.companyName="Miscalculation";PlayerSettings.productName="Imprint Motion Validation";PlayerSettings.defaultScreenWidth=1920;PlayerSettings.defaultScreenHeight=1080;PlayerSettings.fullScreenMode=FullScreenMode.Windowed;PlayerSettings.resizableWindow=true;
        EditorSceneManager.SaveScene(scene,Scene);EditorBuildSettings.scenes=new[]{new EditorBuildSettingsScene(Scene,true)};AssetDatabase.SaveAssets();Debug.Log("[Imprint] Prepared v1.0.15 default nine-cel");
    }
    static Canvas Canvas(string name,int order){var c=new GameObject(name,typeof(Canvas),typeof(CanvasScaler),typeof(GraphicRaycaster)).GetComponent<Canvas>();c.renderMode=RenderMode.ScreenSpaceOverlay;c.sortingOrder=order;var s=c.GetComponent<CanvasScaler>();s.uiScaleMode=CanvasScaler.ScaleMode.ScaleWithScreenSize;s.referenceResolution=new Vector2(1920,1080);s.matchWidthOrHeight=.5f;return c;}
}
