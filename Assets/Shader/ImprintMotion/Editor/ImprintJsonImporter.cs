using System;
using System.IO;
using UnityEditor;
using UnityEngine;
namespace Miscalculation.Imprint.Editor
{
    /// <summary>Validate fully before writing; only writes the selected project-owned Settings.
    /// Unity Undo restores the entire parameter object. Business references remain untouched.</summary>
    public static class ImprintJsonImporter
    {
        public static bool ImportJson(string json,ImprintSettings target,ImprintArt art,out string message,bool recordUndo=true,bool saveAssets=true,bool refreshScenes=true)
        {
            message="";if(EditorApplication.isPlayingOrWillChangePlaymode){message="请先停止Play Mode";return false;}
            if(!target){message="请选择项目自有Settings";return false;}
            string path=AssetDatabase.GetAssetPath(target);
            if(saveAssets&&(!path.StartsWith("Assets/",StringComparison.Ordinal)||path.StartsWith("Assets/ImprintMotion/Settings/",StringComparison.Ordinal)||!AssetDatabase.IsOpenForEdit(target))){message="目标须为Assets下可写的项目自有Settings副本，不可覆盖安装包默认值";return false;}
            ImprintPreset parsed;try{parsed=ImprintPreset.Parse(json,art);}catch(Exception e){message="导入未生效："+e.Message;return false;}
            var previous=target.parameters;int group=-1;
            try{
                if(recordUndo){Undo.IncrementCurrentGroup();group=Undo.GetCurrentGroup();Undo.SetCurrentGroupName("导入印记动效JSON");Undo.RegisterCompleteObjectUndo(target,"导入印记动效JSON");}
                target.parameters=parsed.parameters.Clone();EditorUtility.SetDirty(target);if(saveAssets)AssetDatabase.SaveAssetIfDirty(target);
                if(recordUndo){Undo.CollapseUndoOperations(group);Undo.IncrementCurrentGroup();}
            }catch(Exception e){target.parameters=previous;if(group>=0)Undo.RevertAllDownToGroup(group);message="导入回退："+e.Message;return false;}
            if(refreshScenes)Refresh(target);
            message="完整导入成功，支持Unity Undo。"+parsed.importNote;return true;
        }
        public static void Refresh(ImprintSettings settings)
        {
            foreach(var context in Resources.FindObjectsOfTypeAll<ImprintMotionContext>())if(context&&context.gameObject.scene.IsValid()&&context.settings==settings)context.Apply(settings.parameters);
            SceneView.RepaintAll();
        }
    }
    public sealed class ImprintJsonImportWindow:EditorWindow
    {
        ImprintSettings target;ImprintArt art;string status="先创建项目自有Settings，再导入控制台导出的完整JSON。";
        [MenuItem("Tools/Miscalculation/Imprint/一键导入 JSON")]
        public static void Open(){GetWindow<ImprintJsonImportWindow>("印记 JSON 导入");}
        void OnEnable(){Undo.undoRedoPerformed+=OnUndo;}
        void OnDisable(){Undo.undoRedoPerformed-=OnUndo;}
        void OnUndo(){if(target)ImprintJsonImporter.Refresh(target);Repaint();}
        void OnGUI()
        {
            EditorGUILayout.LabelField("印记动效 v"+ImprintSettings.Version,EditorStyles.boldLabel);
            target=(ImprintSettings)EditorGUILayout.ObjectField("目标 Settings",target,typeof(ImprintSettings),false);art=(ImprintArt)EditorGUILayout.ObjectField("素材目录（可选）",art,typeof(ImprintArt),false);
            if(GUILayout.Button("创建项目自有 Settings")){string path=EditorUtility.SaveFilePanelInProject("保存参数副本","ImprintMotionSettings","asset","选择项目目录");if(!string.IsNullOrEmpty(path)){var created=CreateInstance<ImprintSettings>();if(target)created.parameters=target.parameters.Clone();AssetDatabase.CreateAsset(created,path);AssetDatabase.SaveAssets();target=created;}}
            using(new EditorGUI.DisabledScope(!target||EditorApplication.isPlayingOrWillChangePlaymode)){
                if(GUILayout.Button("选择 JSON 并一键导入")){string path=EditorUtility.OpenFilePanel("导入印记动效JSON","","json");if(!string.IsNullOrEmpty(path)){try{ImprintJsonImporter.ImportJson(File.ReadAllText(path),target,art,out status);}catch(Exception e){status="导入未生效："+e.Message;}}}
                if(GUILayout.Button("导出目标 Settings JSON")){string path=EditorUtility.SaveFilePanel("导出印记参数","","印记动效参数.json","json");if(!string.IsNullOrEmpty(path))try{ImprintPreset.WriteFile(path,ImprintPreset.Create(target.parameters,art,"Editor导出").ToJson());status="已导出完整JSON";}catch(Exception e){status=e.Message;}}
            }
            if(GUILayout.Button("撤销上一次导入（Unity Undo）")){Undo.PerformUndo();if(target)ImprintJsonImporter.Refresh(target);status="已请求Unity Undo";}
            EditorGUILayout.HelpBox(status,MessageType.Info);
        }
    }
}
