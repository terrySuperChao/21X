using System;
using System.IO;
using System.Linq;
using Miscalculation.BattleUI;
using Miscalculation.BattleUI.Validation;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

public sealed class BattleTextureImport : AssetPostprocessor
{
    void OnPreprocessTexture()
    {
        if (!assetPath.StartsWith("Assets/BattleUIValidation/Resources/Battle/")) return;
        var texture = (TextureImporter)assetImporter;
        texture.textureType = TextureImporterType.Default;
        texture.npotScale = TextureImporterNPOTScale.None;
        texture.textureCompression = TextureImporterCompression.Uncompressed;
        texture.mipmapEnabled = false;
        texture.alphaIsTransparency = true;
        texture.wrapMode = TextureWrapMode.Clamp;
        texture.maxTextureSize = 2048;
    }
}

public static class BattleSceneBuilder
{
    const string Base = "Assets/BattleUIValidation";
    public const string Scene = Base + "/BattleTable.unity";
    const string Table = Base + "/Prefabs/BattleTable.prefab";
    const string Panel = Base + "/Prefabs/BattleParameterPanel.prefab";

    [Serializable]
    sealed class LayoutReport
    {
        public int rectTransforms, images, textLabels, buttons, inputFields, sliders, ignitionFrames, flameFrames;
        public bool scenePrefab, nestedPanel, noMissingScripts, inspectorActions, inputConfigured;
    }

    [MenuItem("失算/战斗界面验证/检查示例 Prefab 引用")]
    public static void ValidateLayout()
    {
        var tablePrefab = AssetDatabase.LoadAssetAtPath<GameObject>(Table);
        Require(tablePrefab, "找不到战斗界面 Prefab");
        var panelPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(Panel);
        Require(panelPrefab, "找不到参数面板 Prefab");
        var root = tablePrefab.GetComponent<BattleTable>();
        Require(root && root.defaults && root.font && root.GetComponent<Canvas>().pixelPerfect, "缺少场景参数、字体或 Canvas");
        Require(root.HasLayout(out string issue),issue);
        var console = root.GetComponent<BattlePanel>().PanelRoot;
        var all = root.GetComponentsInChildren<Transform>(true);
        var report = new LayoutReport {
            rectTransforms = all.Count(node => node is RectTransform),
            images = root.GetComponentsInChildren<Image>(true).Length,
            textLabels = root.GetComponentsInChildren<TMP_Text>(true).Length,
            buttons = root.GetComponentsInChildren<Button>(true).Length,
            inputFields = root.GetComponentsInChildren<TMP_InputField>(true).Length,
            sliders = root.GetComponentsInChildren<Slider>(true).Length,
            ignitionFrames = root.Lighter.naturalIgnition.Length,
            flameFrames = root.Lighter.naturalFlame.Length,
            nestedPanel = PrefabUtility.GetCorrespondingObjectFromSource(console.gameObject) == panelPrefab,
            noMissingScripts = all.All(node => GameObjectUtility.GetMonoBehavioursWithMissingScriptCount(node.gameObject)==0),
            inspectorActions = HasAction(root.HitButton,root,nameof(BattleTable.OnHit)) &&
                HasAction(root.StopButton,root,nameof(BattleTable.OnStop)) &&
                HasAction(root.CancelButton,root,nameof(BattleTable.CancelConfirmation)) &&
                HasAction(root.AcceptButton,root,nameof(BattleTable.ConfirmHit))
        };
        Require(report.nestedPanel && report.noMissingScripts && report.inspectorActions, "Prefab、脚本或 Inspector 监听引用不完整");
        Require(root.Lighter.hingeFrames.Length==9 && root.Lighter.hingeFrames.All(frame=>frame) &&
            root.Lighter.naturalIgnition.All(frame=>frame) && root.Lighter.naturalFlame.All(frame=>frame), "火机序列帧引用不完整");
        Require(report.ignitionFrames==8 && report.flameFrames==64 && root.Lighter.naturalFlameLightPose.Length==64, "火机序列帧数量不匹配");
        Require(report.inputFields==BattleParameter.All.Length+1 && report.sliders==BattleParameter.All.Length, "控制台参数行数量不匹配");

        var scene = AssetDatabase.LoadAssetAtPath<SceneAsset>(Scene);
        Require(scene, "找不到战斗演示场景");
        // Diagnostics in batch mode can reopen the scene without changing any asset.
        if (Application.isBatchMode) EditorSceneManager.OpenScene(Scene);
        var instance = UnityEngine.Object.FindObjectOfType<BattleTable>();
        report.scenePrefab = instance && PrefabUtility.GetCorrespondingObjectFromSource(instance.gameObject)==tablePrefab;
        var input = UnityEngine.Object.FindObjectOfType<EventSystem>();
        report.inputConfigured = input && input.GetComponent<StandaloneInputModule>();
        Require(report.scenePrefab && report.inputConfigured, "请打开战斗演示场景，检查其中的 Prefab 实例和 EventSystem");
        string json=JsonUtility.ToJson(report,true);
        Debug.Log(json);
        var args=Environment.GetCommandLineArgs();
        int output=Array.IndexOf(args,"-battlePrefabReport");
        if (output>=0) File.WriteAllText(args[output+1],json);
    }

    static bool HasAction(Button button,BattleTable owner,string method)
    {
        for (int index=0; index<button.onClick.GetPersistentEventCount(); index++)
            if (button.onClick.GetPersistentTarget(index)==owner && button.onClick.GetPersistentMethodName(index)==method)
                return true;
        return false;
    }

    static void Require(bool valid,string issue)
    {
        if (!valid) throw new InvalidOperationException(issue);
    }

    public static void BuildWindows()
    {
        ValidateLayout();
        string output = Path.GetFullPath("../Build/BattleTable.exe");
        Directory.CreateDirectory(Path.GetDirectoryName(output));
        var report = BuildPipeline.BuildPlayer(new[]{Scene},output,BuildTarget.StandaloneWindows64,BuildOptions.None);
        Require(report.summary.result==UnityEditor.Build.Reporting.BuildResult.Succeeded,"战斗验证版构建失败");
    }
}
