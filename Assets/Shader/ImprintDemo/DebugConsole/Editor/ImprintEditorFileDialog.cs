using UnityEditor;
namespace Miscalculation.Imprint.Debugging
{
    [InitializeOnLoad]
    public static class ImprintEditorFileDialog
    {
        static ImprintEditorFileDialog(){ImprintFileDialog.Override=(save,dir,file)=>save?EditorUtility.SaveFilePanel("导出印记参数",dir,file,"json"):EditorUtility.OpenFilePanel("导入印记参数",dir,"json");}
    }
}
