using System;
using System.IO;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;
using UnityEditor;
using UnityEngine;
using Miscalculation.Imprint;
public static class ImprintDeliveryPackager
{
    public static readonly string[] CommonFiles={"CommonMotionProfile.cs","MotionMath.cs","ButtonPressMotion.cs","FullScreenBlackTransition.cs","Miscalculation.Motion.Common.asmdef"};
    public static void Export()
    {
        string output=Path.GetFullPath("../UnityArtifacts/Delivery/v1.0.15");Directory.CreateDirectory(output);
        var paths=AssetDatabase.FindAssets("",new[]{"Assets/ImprintMotion"}).Select(AssetDatabase.GUIDToAssetPath).Where(p=>!AssetDatabase.IsValidFolder(p)).ToList();
        foreach(string file in CommonFiles)paths.Add("Assets/MiscalculationMotion/Common/Runtime/"+file);
        var allowed=new HashSet<string>(paths);
        foreach(string path in AssetDatabase.GetDependencies(paths.ToArray(),true))if(path.StartsWith("Assets/",StringComparison.Ordinal)&&!allowed.Contains(path))throw new Exception("Unexpected package dependency: "+path);
        if(paths.Any(p=>p.Contains("Demo")||p.Contains("Validation")||p.EndsWith(".unity")||p.Contains("CornerMiddle")||p.Contains("CornerLarge")||p.Contains("CornerFoldMask")))throw new Exception("Demo or retired art leaked into core export");
        string package=Path.Combine(output,"ImprintMotion_Core_v1.0.15.unitypackage");AssetDatabase.ExportPackage(paths.ToArray(),package,ExportPackageOptions.Default);
        File.WriteAllLines(Path.Combine(output,"PACKAGE_ASSETS.txt"),paths.OrderBy(p=>p));
        RefreshDemoDependencies();
        var settings=AssetDatabase.LoadAssetAtPath<ImprintSettings>("Assets/ImprintMotion/Settings/ImprintDefaults.asset");var art=AssetDatabase.LoadAssetAtPath<ImprintArt>("Assets/ImprintMotion/Settings/ImprintArt.asset");
        File.WriteAllText(Path.Combine(output,"印记动效_标准参数_v1.0.15.json"),ImprintPreset.Create(settings.parameters,art,"标准参数").ToJson());
        Debug.Log("[Imprint delivery] Exported "+paths.Count+" functional assets; no Demo/Samples/scene/font/project settings");
    }
    public static void RefreshDemoDependencies()
    {
        string output=Path.GetFullPath("../UnityArtifacts/Delivery/v1.0.15");Directory.CreateDirectory(output);
        var demoRoots=AssetDatabase.FindAssets("",new[]{"Assets/ImprintValidation/Fonts","Assets/ImprintValidation/Scenes"}).Select(AssetDatabase.GUIDToAssetPath).Where(p=>!AssetDatabase.IsValidFolder(p)).ToList();
        demoRoots.Add("Assets/ImprintValidation/Rendering/GlobalMotionURP.asset");demoRoots.Add("Assets/ImprintValidation/Rendering/GlobalMotionRenderer2D.asset");
        if(File.Exists("Assets/TextMesh Pro/Resources/TMP Settings.asset"))demoRoots.Add("Assets/TextMesh Pro/Resources/TMP Settings.asset");
        // Unity's serialized dependency graph does not reliably include textual #include files.
        // A shader may resolve in the development Library yet fail when the pruned demo is imported.
        var demoDependencies=new HashSet<string>(AssetDatabase.GetDependencies(demoRoots.ToArray(),true).Where(p=>!AssetDatabase.IsValidFolder(p)));
        IncludeShaderSources(demoDependencies);
        File.WriteAllLines(Path.Combine(output,"DEMO_DEPENDENCIES.txt"),demoDependencies.OrderBy(p=>p));
        Debug.Log("[Imprint delivery] Demo source closure includes textual shader dependencies");
    }
    public static void IncludeShaderSources(HashSet<string> dependencies)
    {
        // Package/builtin source closure belongs to the pinned Unity packages. Do not copy
        // platform-conditional package includes (console SDKs, etc.) into the demo Assets.
        var pending=new Queue<string>(dependencies.Where(p=>p.StartsWith("Assets/")&&(p.EndsWith(".shader")||p.EndsWith(".cginc")||p.EndsWith(".hlsl"))));
        string builtin=Path.Combine(EditorApplication.applicationContentsPath,"CGIncludes");
        var pattern=new Regex("^\\s*#\\s*include(?:_with_pragmas)?\\s*[\"<]([^\">]+)[\">]",RegexOptions.Multiline);
        while(pending.Count>0){
            string path=pending.Dequeue();if(!File.Exists(path))continue;
            foreach(Match include in pattern.Matches(File.ReadAllText(path))){
                string name=include.Groups[1].Value;
                if(name.StartsWith("Packages/",StringComparison.Ordinal))continue;
                string relative=Path.GetFullPath(Path.Combine(Path.GetDirectoryName(path),name));
                string project=Path.GetFullPath(".")+Path.DirectorySeparatorChar;
                string candidate=relative.StartsWith(project,StringComparison.OrdinalIgnoreCase)?relative.Substring(project.Length).Replace('\\','/'):null;
                string resolved=File.Exists(name)?name.Replace('\\','/'):candidate!=null&&File.Exists(candidate)?candidate:null;
                if(resolved!=null){if(dependencies.Add(resolved))pending.Enqueue(resolved);}
                else if(!File.Exists(Path.Combine(builtin,name)))throw new Exception("Unresolved shader include: "+path+" -> "+name);
            }
        }
    }
}
