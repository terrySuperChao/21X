using System;
using System.IO;
using UnityEditor;
using UnityEngine;

namespace Miscalculation.BattleUI
{
    [CustomEditor(typeof(BattlePresetAsset))]
    public sealed class BattlePresetEditor : Editor
    {
        /// <summary>Apply a validated preset to one project-owned asset, with Unity Undo support.</summary>
        public static bool TryImport(string json, BattlePresetAsset asset, out string error)
        {
            if (!asset)
            {
                error = "请选择需要写入的战斗动效参数资产。";
                return false;
            }
            if (!BattlePreset.TryRead(json, out var values, out error)) return false;

            Undo.RecordObject(asset, "导入战斗界面动效参数");
            asset.values = values;
            EditorUtility.SetDirty(asset);
            return true;
        }

        public override void OnInspectorGUI()
        {
            DrawDefaultInspector();
            var asset = (BattlePresetAsset)target;
            using (new EditorGUILayout.HorizontalScope())
            {
                if (GUILayout.Button("导入 JSON"))
                {
                    string path = EditorUtility.OpenFilePanel("导入战斗界面动效参数", "", "json");
                    if (!string.IsNullOrEmpty(path))
                    {
                        try
                        {
                            if (!TryImport(File.ReadAllText(path), asset, out var error))
                                EditorUtility.DisplayDialog("导入未完成", error, "确定");
                        }
                        catch (Exception error) { EditorUtility.DisplayDialog("导入未完成", error.Message, "确定"); }
                    }
                }
                if (GUILayout.Button("导出 JSON"))
                {
                    string path = EditorUtility.SaveFilePanel("导出战斗界面动效参数", "", asset.name, "json");
                    if (!string.IsNullOrEmpty(path)) File.WriteAllText(path, JsonUtility.FromJson<BattlePreset>(JsonUtility.ToJson(asset.values)).Write());
                }
                if (GUILayout.Button("恢复默认") && EditorUtility.DisplayDialog("恢复默认", "重置此参数资产？", "恢复", "取消"))
                {
                    Undo.RecordObject(asset, "恢复战斗界面动效默认参数");
                    asset.values = BattlePreset.CreateFactory();
                    EditorUtility.SetDirty(asset);
                }
            }
        }
    }
}
