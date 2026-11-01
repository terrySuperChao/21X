using System;
using System.Runtime.InteropServices;
namespace Miscalculation.Imprint.Debugging
{
    /// <summary>可替换文件选择器。Editor 由独立 Editor 程序集注入；Windows Player 使用系统文件对话框。</summary>
    public static class ImprintFileDialog
    {
        public static Func<bool,string,string,string> Override;
        public static string Choose(bool save,string directory,string filename)
        {
            if(Override!=null)return Override(save,directory,filename);
            #if UNITY_STANDALONE_WIN && !UNITY_EDITOR
            const int capacity=4096;
            // StringBuilder is invalid as a marshalled structure field. Own a UTF-16
            // buffer explicitly and release it on success, cancellation and errors.
            IntPtr buffer=Marshal.AllocHGlobal(capacity*2);
            try{
                for(int i=0;i<capacity;i++)Marshal.WriteInt16(buffer,i*2,0);
                filename=filename??"";if(filename.Length>=capacity)throw new ArgumentException("文件名过长。");
                for(int i=0;i<filename.Length;i++)Marshal.WriteInt16(buffer,i*2,(short)filename[i]);
                var ofn=new OpenFileName {size=Marshal.SizeOf(typeof(OpenFileName)),owner=GetActiveWindow(),filter="JSON 参数\0*.json\0\0",filterIndex=1,file=buffer,maxFile=capacity,initialDir=directory,title=save?"导出印记参数":"导入印记参数",defaultExt="json",flags=0x00080000|0x00800000|0x00000008|0x00000800|(save?0x00000002:0x00001000)};
                bool result=save?GetSaveFileName(ref ofn):GetOpenFileName(ref ofn);
                if(result)return Marshal.PtrToStringUni(buffer);int error=CommDlgExtendedError();if(error!=0)throw new InvalidOperationException("文件对话框错误：0x"+error.ToString("X"));return null;
            }finally{Marshal.FreeHGlobal(buffer);}
            #else
            throw new PlatformNotSupportedException("请为此平台注入 ImprintFileDialog.Override，或调用代码的 ReadFile/WriteFile 接口。");
            #endif
        }
        [StructLayout(LayoutKind.Sequential,CharSet=CharSet.Unicode)]
        struct OpenFileName
        {
            public int size;public IntPtr owner,instance;public string filter;public IntPtr customFilter;public int maxCustomFilter,filterIndex;public IntPtr file;public int maxFile;public IntPtr fileTitle;public int maxFileTitle;public string initialDir,title;public int flags;public short fileOffset,fileExtension;public string defaultExt;public IntPtr custData,hook,templateName,pvReserved;public int dwReserved,flagsEx;
        }
        [DllImport("comdlg32.dll",EntryPoint="GetOpenFileNameW",CharSet=CharSet.Unicode,ExactSpelling=true)] [return:MarshalAs(UnmanagedType.Bool)] static extern bool GetOpenFileName(ref OpenFileName data);
        [DllImport("comdlg32.dll",EntryPoint="GetSaveFileNameW",CharSet=CharSet.Unicode,ExactSpelling=true)] [return:MarshalAs(UnmanagedType.Bool)] static extern bool GetSaveFileName(ref OpenFileName data);
        [DllImport("comdlg32.dll")]static extern int CommDlgExtendedError();
        [DllImport("user32.dll")]static extern IntPtr GetActiveWindow();
    }
}
