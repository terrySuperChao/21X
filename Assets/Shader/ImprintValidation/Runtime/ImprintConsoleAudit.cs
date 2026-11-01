using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;
using Miscalculation.Imprint.Debugging;
namespace Miscalculation.Imprint.Validation
{
    public sealed partial class ImprintAudit
    {
        Button ConsoleButton(string name)=>console.transform.Find("Imprint Parameter Console/"+name).GetComponent<Button>();
        void ClickConsole(Button button)
        {
            Canvas.ForceUpdateCanvases();var rect=(RectTransform)button.transform;
            var data=new PointerEventData(EventSystem.current){position=RectTransformUtility.WorldToScreenPoint(null,rect.TransformPoint(rect.rect.center)),button=PointerEventData.InputButton.Left};
            var hits=new List<RaycastResult>();EventSystem.current.RaycastAll(data,hits);
            Check(hits.Count>0&&hits[0].gameObject==button.gameObject,"console raycast reaches "+button.name+" (actual "+(hits.Count>0?hits[0].gameObject.name:"none")+")");
            ExecuteEvents.Execute(button.gameObject,data,ExecuteEvents.pointerDownHandler);ExecuteEvents.Execute(button.gameObject,data,ExecuteEvents.pointerUpHandler);ExecuteEvents.Execute(button.gameObject,data,ExecuteEvents.pointerClickHandler);
        }
        Button ModalButton(string name)=>console.transform.Find("Imprint Parameter Console/Confirm/Dialog/"+name).GetComponent<Button>();
        IEnumerator ConsoleFileChecks()
        {
            var original=controller.Current.Clone();var priorOverride=ImprintFileDialog.Override;console.SetVisible(true);yield return null;
            string output=Path.Combine(dir,"控制台 往返.json"),input=Path.Combine(dir,"导入 测试.json");
            try{
                ImprintFileDialog.Override=(save,folder,file)=>output;ClickConsole(ConsoleButton("导出 JSON"));
                Check(File.Exists(output)&&!console.Dirty&&console.LastFile==output,"export footer button writes unicode JSON file");
                var changed=original.Clone();changed.flowWidth=.23f;controller.Apply(changed);string before=File.ReadAllText(output);
                ClickConsole(ConsoleButton("保存当前文件"));yield return null;ClickConsole(ModalButton("取消"));Check(File.ReadAllText(output)==before,"save cancellation keeps file unchanged");
                ClickConsole(ConsoleButton("保存当前文件"));yield return null;ClickConsole(ModalButton("确认"));Check(ImprintPreset.ReadFile(output,controller.art).parameters.flowWidth==.23f&&!console.Dirty,"save confirmation persists current values");
                var incoming=original.Clone();incoming.flowWidth=.29f;ImprintPreset.WriteFile(input,ImprintPreset.Create(incoming,controller.art,"导入预设").ToJson());
                ImprintFileDialog.Override=(save,folder,file)=>input;ClickConsole(ConsoleButton("导入 JSON"));Check(controller.Current.flowWidth==.29f&&console.LastFile==input,"import footer button applies selected JSON");
                ClickConsole(ConsoleButton("撤销导入"));Check(controller.Current.flowWidth==.23f&&console.LastFile==output&&console.Dirty,"undo restores values and previous file target");
                ClickConsole(ConsoleButton("恢复默认"));yield return null;ClickConsole(ModalButton("取消"));Check(controller.Current.flowWidth==.23f,"default cancellation preserves values");
                ClickConsole(ConsoleButton("恢复默认"));yield return null;ClickConsole(ModalButton("确认"));Check(controller.Current.flowWidth==controller.defaults.parameters.flowWidth,"default confirmation restores factory values");
                string bad=Path.Combine(dir,"损坏预设.json");File.WriteAllText(bad,"not JSON");string state=JsonUtility.ToJson(controller.Current);ImprintFileDialog.Override=(save,folder,file)=>bad;ClickConsole(ConsoleButton("导入 JSON"));
                Check(JsonUtility.ToJson(controller.Current)==state&&console.LastStatus.StartsWith("导入失败"),"invalid file reports failure without mutating parameters");
                ImprintFileDialog.Override=null;
                #if UNITY_STANDALONE_WIN && !UNITY_EDITOR
                var reports=new List<NativeDialogResult>();
                foreach(bool save in new[]{true,false}){
                    using(var probe=new OwnedDialogCancelProbe(save?"导出印记参数":"导入印记参数")){
                        ClickConsole(ConsoleButton(save?"导出 JSON":"导入 JSON"));
                        Check(probe.Opened&&probe.CancelSent&&console.LastStatus.StartsWith("已取消"),"actual native "+(save?"save":"open")+" window opens and cancels");
                        reports.Add(new NativeDialogResult{title=probe.Title,opened=probe.Opened,cancelled=probe.CancelSent});
                    }
                }
                File.WriteAllText(Path.Combine(dir,"native-dialog-checks.json"),JsonUtility.ToJson(new NativeDialogResults{dialogs=reports.ToArray()},true));
                #endif
                yield return Capture("40-console-file-controls");
            }finally{ImprintFileDialog.Override=priorOverride;controller.Apply(original);console.SetVisible(false);}
        }
        [Serializable]sealed class NativeDialogResult{public string title;public bool opened,cancelled;}
        [Serializable]sealed class NativeDialogResults{public NativeDialogResult[] dialogs;}
    }
    // Validation-only watcher: never reads or closes another process's windows.
    // It proves the production Win32 bridge opened a real dialog, then cancels it.
    sealed class OwnedDialogCancelProbe:IDisposable
    {
        readonly int processId;readonly string expected;readonly Thread worker;volatile bool stop;
        public volatile bool Opened,CancelSent;public string Title;
        public OwnedDialogCancelProbe(string title){processId=System.Diagnostics.Process.GetCurrentProcess().Id;expected=title;worker=new Thread(Watch){IsBackground=true};worker.Start();}
        void Watch(){var until=DateTime.UtcNow.AddSeconds(8);while(!stop&&DateTime.UtcNow<until){EnumWindows(Inspect,IntPtr.Zero);if(CancelSent)return;Thread.Sleep(20);}}
        bool Inspect(IntPtr window,IntPtr ignored)
        {
            GetWindowThreadProcessId(window,out int pid);if(pid!=processId)return true;
            var cls=new StringBuilder(128);GetClassName(window,cls,cls.Capacity);if(cls.ToString()!="#32770")return true;
            var title=new StringBuilder(256);GetWindowText(window,title,title.Capacity);if(title.ToString()!=expected)return true;
            Title=title.ToString();Opened=true;Thread.Sleep(300);CancelSent=PostMessage(window,0x0010,IntPtr.Zero,IntPtr.Zero);return false;
        }
        public void Dispose(){stop=true;worker.Join(500);}
        delegate bool WindowCallback(IntPtr hwnd,IntPtr data);
        [DllImport("user32.dll")]static extern bool EnumWindows(WindowCallback callback,IntPtr data);
        [DllImport("user32.dll")]static extern uint GetWindowThreadProcessId(IntPtr hwnd,out int pid);
        [DllImport("user32.dll",CharSet=CharSet.Unicode)]static extern int GetWindowText(IntPtr hwnd,StringBuilder text,int max);
        [DllImport("user32.dll",CharSet=CharSet.Unicode)]static extern int GetClassName(IntPtr hwnd,StringBuilder text,int max);
        [DllImport("user32.dll")]static extern bool PostMessage(IntPtr hwnd,uint message,IntPtr wParam,IntPtr lParam);
    }
}
