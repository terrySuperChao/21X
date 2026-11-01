using System.Collections.Generic;
using UnityEditor;
using UnityEngine;
namespace Miscalculation.Imprint.Editor
{
    public static class ImprintBindingValidator
    {
        public static string[] Validate(ImprintMotionContext context)
        {
            var errors=new List<string>();if(!context){errors.Add("缺少Context");return errors.ToArray();}
            if(!context.art||!context.art.effectMaterial)errors.Add("Context缺少素材目录或材质");
            if(!context.settings)errors.Add("请绑定项目自有Settings");else try{context.settings.parameters.Validate();}catch(System.Exception e){errors.Add(e.Message);}
            foreach(var corner in context.GetComponentsInChildren<ImprintCornerMotion>(true)){
                if(!corner.visual)errors.Add("翻角缺少独立视觉子节点");else{
                    if(corner.visual.transform==corner.transform)errors.Add("翻角视觉不能使用按钮命中根");
                    if(corner.visual.raycastTarget)errors.Add("翻角视觉必须关闭raycastTarget");
                }
                if(!context.art||!context.art.cornerHoverAtlas||context.art.cornerHoverAtlas.width!=768||context.art.cornerHoverAtlas.height!=768)errors.Add("翻角须绑定768×768九帧图集");
            }
            foreach(var flow in context.GetComponentsInChildren<ImprintSlotFlowMotion>(true))if(!flow.highlight)errors.Add("装备位缺少独立高亮Graphic");
            foreach(var hover in context.GetComponentsInChildren<ImprintPartHoverMotion>(true))if(!hover.visual||hover.visual==hover.transform)errors.Add("零件悬停须绑定独立视觉子节点");
            foreach(var filter in context.GetComponentsInChildren<ImprintFilterMotion>(true))if(!filter.hoverVisual||filter.hoverVisual==filter.transform)errors.Add("筛选悬停须绑定独立视觉子节点");
            return errors.ToArray();
        }
        [MenuItem("Tools/Miscalculation/Imprint/校验所选 UI 绑定")]
        static void ValidateSelected(){var selected=Selection.activeGameObject;var context=selected?selected.GetComponentInParent<ImprintMotionContext>():null;var errors=Validate(context);EditorUtility.DisplayDialog("印记动效绑定检查",errors.Length==0?"绑定检查通过；请继续在实际场景验证输入、层级与性能。":string.Join("\n",errors),"确定");}
    }
}
