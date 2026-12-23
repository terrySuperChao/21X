using UnityEditor;
using UnityEngine;

namespace Miscalculation.HallMotion.Editor
{
    /// <summary>通过序列化属性编辑，沿用 Unity 的撤销和保存机制。</summary>
    [CustomEditor(typeof(MenuScribbleSettings))]
    public sealed class MenuScribbleSettingsEditor : UnityEditor.Editor
    {
        public override void OnInspectorGUI()
        {
            serializedObject.Update();
            EditorGUILayout.LabelField("主界面 · 手绘霓虹划线", EditorStyles.boldLabel);
            EditorGUILayout.HelpBox("主菜单共用。运行时移出按钮再移入即可预览。导入旧版动效配置不会覆盖这里的参数。", MessageType.Info);

            Group("笔迹外观");
            Field(nameof(MenuScribbleSettings.cyanInk), "青色笔迹颜色", "长弧、内圈和收笔的颜色。按下时使用黑芯白边。");
            Field(nameof(MenuScribbleSettings.violetInk), "紫色笔迹颜色", "外圈和交叉线的颜色。按下时使用白芯黑边。");
            Field(nameof(MenuScribbleSettings.widthMultiplier), "笔迹粗细倍率", "整体缩放线芯粗细，保留每笔的轻重变化。1 为原稿粗细，不改变描边宽度。");
            Field(nameof(MenuScribbleSettings.glowPercent), "辉光强度（%）", "彩色笔迹外围的柔光不透明度。0 关闭辉光，默认 6.8%。");

            Group("随机变化");
            var variation = Field(nameof(MenuScribbleSettings.variation), "随机变化幅度", "改变弧度、回环、交叉位置、尾长和笔压。0 固定封面构图，1 为当前效果，2 为最大变化。");
            if (variation.floatValue <= 0f)
                EditorGUILayout.HelpBox("变化幅度为 0，固定使用封面原稿的 8 笔。调高后恢复原笔数设置。", MessageType.None);
            else
                Field(nameof(MenuScribbleSettings.strokeCountMode), "笔迹数量", "保留七笔主线，通过两笔辅助线调节疏密。固定笔数后造型仍可随机变化。");

            Group("绘制动效");
            Field(nameof(MenuScribbleSettings.durationMs), "绘制时间（毫秒）", "从起笔到收笔的总时间。默认 240 毫秒，按比例调整每笔的起止时间。");

            Group("按下效果");
            Field(nameof(MenuScribbleSettings.outlinePixels), "描边宽度（像素）", "黑白描边的单侧屏幕宽度，默认 2 像素，不跟随线芯粗细和按压缩放。");
            Field(nameof(MenuScribbleSettings.featherPixels), "抗锯齿过渡半宽（像素）", "由边缘向内外分别过渡的距离。默认各 0.9 像素，调高更柔和。");
            serializedObject.ApplyModifiedProperties();
        }

        private static void Group(string title)
        {
            EditorGUILayout.Space();
            EditorGUILayout.LabelField(title, EditorStyles.boldLabel);
        }

        private SerializedProperty Field(string name, string label, string tip)
        {
            var property = serializedObject.FindProperty(name);
            EditorGUILayout.PropertyField(property, new GUIContent(label, tip));
            return property;
        }
    }
}
