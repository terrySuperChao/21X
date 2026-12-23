using System;
using System.IO;
using Miscalculation.HallMotion;
using Miscalculation.HallMotion.Editor;
using UnityEditor;
using UnityEngine;

public static class HallMotionPresetImporter
{
    private const string MenuPath = "Tools/Hall Motion/Import Preset JSON...";
    private const string PresetDirectory = "Assets/Shader/HallMotion/Presets";
    private const string ImportedPresetPath = PresetDirectory + "/hall-motion-custom.json";
    private const string SettingsDirectory = "Assets/Shader/HallMotion/Settings/";

    [MenuItem(MenuPath)]
    private static void ImportPreset()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode)
        {
            EditorUtility.DisplayDialog("Hall Motion", "请先退出 Play Mode，再导入参数。", "确定");
            return;
        }

        string sourcePath = EditorUtility.OpenFilePanel("选择 Hall Motion JSON", string.Empty, "json");
        if (string.IsNullOrEmpty(sourcePath)) return;

        try
        {
            string json = File.ReadAllText(sourcePath);
            // 两个导入入口共用版本、算法、字段及有限值校验，以及四份资产的撤销操作。
            var result = HallMotionWebJsonImporter.ImportJson(
                json,
                LoadRequired<HallMotionSettings>(SettingsDirectory + "HallMotionSettings.asset"),
                LoadRequired<HallRainSettings>(SettingsDirectory + "HallRainSettings.asset"),
                LoadRequired<MenuScribbleSettings>(SettingsDirectory + "MenuScribbleSettings.asset"),
                LoadRequired<MenuInteractionSettings>(SettingsDirectory + "MenuInteractionSettings.asset"));
            if (!result.Success)
            {
                EditorUtility.DisplayDialog("Hall Motion 导入失败", result.Message, "确定");
                return;
            }

            SavePresetCopy(sourcePath);
            EditorUtility.DisplayDialog("Hall Motion 导入完成", result.Message + $"\n预设副本 {ImportedPresetPath}", "确定");
            Debug.Log($"Hall Motion preset imported from '{sourcePath}'. {result.Message}");
        }
        catch (Exception exception)
        {
            Debug.LogException(exception);
            EditorUtility.DisplayDialog("Hall Motion 导入失败", exception.Message, "确定");
        }
    }

    [MenuItem(MenuPath, true)]
    private static bool ValidateImportPreset()
    {
        return !EditorApplication.isPlayingOrWillChangePlaymode;
    }

    private static T LoadRequired<T>(string assetPath) where T : UnityEngine.Object
    {
        T asset = AssetDatabase.LoadAssetAtPath<T>(assetPath);
        if (asset == null)
        {
            throw new FileNotFoundException($"找不到配置资产：{assetPath}");
        }
        return asset;
    }

    private static void SavePresetCopy(string sourcePath)
    {
        string targetAbsolutePath = Path.GetFullPath(ImportedPresetPath);
        string sourceAbsolutePath = Path.GetFullPath(sourcePath);
        Directory.CreateDirectory(Path.GetDirectoryName(targetAbsolutePath));
        if (!string.Equals(sourceAbsolutePath, targetAbsolutePath, StringComparison.OrdinalIgnoreCase))
        {
            File.Copy(sourceAbsolutePath, targetAbsolutePath, true);
        }
        AssetDatabase.ImportAsset(ImportedPresetPath, ImportAssetOptions.ForceUpdate);
    }
}
