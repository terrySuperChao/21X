using System;
using System.IO;
using System.Reflection;
using UnityEngine;
namespace Miscalculation.Imprint
{
    [Serializable] public sealed class ImprintParameters
    {
        public bool backgroundEnabled=true,qualityEnabled=true,flowEnabled=true,cornerEnabled=true,reducedMotion=false;
        public float backgroundPeriod=6.0f,backgroundAmplitude=0.9f,backgroundOpacity=1.0f;
        public float purplePeriod=3.0f,purpleStrength=0.21f,orangePeriod=6.0f,orangeDuration=1.5f,orangeStrength=0.3f,orangeBreathPeriod=3.0f,orangeBreathStrength=0.3f;
        public float fullInterval=6.0f,halfInterval=9.0f,flowDuration=0.5f,flowStrength=1.0f,halfStrength=0.3f,flowWidth=0.18f;
        public float snapDuration=0.32f,snapScale=0.055f,contactHold=0.035f,contactCompression=0.065f,starDuration=0.52f,starBurstTime=0.06f,starOvershoot=1.1f,starScale=1.2f,starOpacity=1.0f,returnDuration=0.28f;
        public float starOutlineStrength=1.5f,starShortStrength=0.5f,starLongStrength=0.5f,starSparkStrength=1.0f,starSparkDelay=0.21f;
        public float hoverAngle=3.0f,hoverDuration=0.3f,filterHoverScale=1.05f;
        public float turnDuration=0.6f,curlRadius=0.24f,cornerEnter=0.12f,cornerAmount=1.0f,cornerWindInterval=9.0f,cornerWindDuration=1.0f,cornerWindAmount=0.45f;
        public float cornerWindAngle=9.0f,cornerWindScale=0.06f;
        public ImprintParameters Clone()=>(ImprintParameters)MemberwiseClone();
        public void Validate(){foreach(var s in ImprintParameterSpec.All){float v=s.Get(this);if(!ImprintMath.Finite(v)||v<s.Min||v>s.Max)throw new ArgumentException(s.Label+"超出范围");}}
    }
    public sealed class ImprintParameterSpec
    {
        public string Key,Label,Description,Unit;public float Min,Max,Step;FieldInfo field;
        ImprintParameterSpec(string k,string l,float a,float b,float step,string unit,string tip){Key=k;Label=l;Min=a;Max=b;Step=step;Unit=unit;Description=tip;field=typeof(ImprintParameters).GetField(k);}
        public float Get(ImprintParameters p)=>(float)field.GetValue(p); public void Set(ImprintParameters p,float v)=>field.SetValue(p,v);
        static ImprintParameterSpec S(string k,string l,float a,float b,float step,string u,string d)=>new ImprintParameterSpec(k,l,a,b,step,u,d);
        public static readonly ImprintParameterSpec[] All={
            S("backgroundOpacity","背景 / 光束亮度",0,1.3f,.01f,"倍","静态光效原图的整体透明度倍率。"),
            S("backgroundPeriod","背景 / 呼吸周期",4,24,.1f,"秒","光束缓慢明暗一次的时间，不改变方向和位置。"),
            S("backgroundAmplitude","背景 / 呼吸幅度",0,.95f,.01f,"倍","从峰值亮度向下呼吸；0 静止，0.95 时谷值接近熄灭，避免亮部截断。"),
            S("purplePeriod","品质 / 紫色周期",2,12,.1f,"秒","左右区域共用同一节奏，局部边缘错相呼吸。"),
            S("purpleStrength","品质 / 紫色强度",0,.3f,.01f,"倍","仅增加品质边缘光，不改变图案和黑边。"),
            S("orangeBreathPeriod","品质 / 橙色呼吸周期",2,12,.1f,"秒","橙色也具有持续基础呼吸，独立于短时流光。"),
            S("orangeBreathStrength","品质 / 橙色呼吸强度",0,.3f,.01f,"倍","与紫色相同的局部边缘呼吸，流光叠加于其上。"),
            S("orangePeriod","品质 / 橙色间隔",3,14,.1f,"秒","两次橙色局部流光起点之间的时间。"),
            S("orangeDuration","品质 / 橙色流光",.6f,2.5f,.05f,"秒","一段短光沿外框移动的时间。"),
            S("orangeStrength","品质 / 橙色强度",0,.4f,.01f,"倍","背包和已装备零件使用完全相同的强度。"),
            S("fullInterval","装备位 / 满装间隔",3,16,.1f,"秒","两件时从中心向外缘传播；各位独立计时，镶嵌时重播。"),
            S("halfInterval","装备位 / 半装间隔",5,24,.1f,"秒","一件时降低频率，不与满装同频。"),
            S("flowDuration","装备位 / 扩散时长",.5f,2,.05f,"秒","从内侧亮纹扩散到外缘的用时；同半径区域同步亮起。"),
            S("flowStrength","装备位 / 满装亮度",0,1,.01f,"倍","现有亮纹之上的额外短时高亮。"),
            S("halfStrength","装备位 / 半装倍率",.1f,.65f,.01f,"倍","相对满装的强度倍率。"),
            S("flowWidth","装备位 / 亮纹宽度",.05f,.35f,.01f,"比例","控制扩散高亮带的持续宽度。"),
            S("snapDuration","镶嵌 / 吸附总时长",.18f,.6f,.01f,"秒","前段加速接近，接触后轻微回弹，逻辑立即生效。"),
            S("snapScale","镶嵌 / 接触回弹",0,.1f,.001f,"比例","只变形视觉子节点，命中框固定。"),
            S("contactHold","镶嵌 / 接触短停",0,.08f,.005f,"秒","仅零件视觉在接触处压住后回弹，不阻塞输入或数据提交。"),
            S("contactCompression","镶嵌 / 接触压缩",0,.12f,.005f,"比例","触点瞬间纵向压缩并横向略撑开，增强重量。"),
            S("starDuration","镶嵌 / 星光时长",.25f,.9f,.01f,"秒","四层总时长；先轮廓与短射线冲击，再由长射线、星点收尾。"),
            S("starBurstTime","镶嵌 / 星光爆开用时",.025f,.12f,.005f,"秒","从收紧到最大超冲的时间；越短越利落。有效值不超过总时长的18%，保证退场完整。"),
            S("starOvershoot","镶嵌 / 星光超冲尺寸",1.1f,1.8f,.05f,"倍","爆开峰值相对星光基础尺寸，随后短促回收再外散。"),
            S("starScale","镶嵌 / 星光尺寸",.4f,1.6f,.01f,"倍","相对原始星光尺寸。"),
            S("starOpacity","镶嵌 / 星光亮度",0,1,.01f,"倍","五品质直接使用对应原色星光切图，只调透明度。"),
            S("starOutlineStrength","镶嵌 / 轮廓亮边",0,1.5f,.01f,"倍","03图：接触立即亮起，短促超冲后回收熄灭。"),
            S("starShortStrength","镶嵌 / 短射线强度",0,1.5f,.01f,"倍","02图：紧跟接触向外顶开，形成密集的第一拍冲击。"),
            S("starLongStrength","镶嵌 / 长射线强度",0,1.5f,.01f,"倍","01图：稍晚冲出，快速超冲、轻回收，再低亮外散。"),
            S("starSparkStrength","镶嵌 / 星点余辉",0,1.5f,.01f,"倍","04图：延迟出现，缓慢外散后退场；单张切图，无新增粒子。"),
            S("starSparkDelay","镶嵌 / 星点延迟",.05f,.4f,.01f,"比例","星点相对总时长的延后比例，避免四层同时亮灭。"),
            S("returnDuration","返包 / 飞回时间",.16f,.65f,.01f,"秒","飞到可见目标格，隐藏目标则飞到统一收纳点。"),
            S("hoverAngle","悬停 / 零件摆角",0,5,.1f,"度","背包零件进入时摆一次，装备零件不摆。"),
            S("hoverDuration","悬停 / 零件摆时长",.15f,.65f,.01f,"秒","轻摆归位后停止，避免长时间干扰阅读。"),
            S("filterHoverScale","筛选 / 图标悬停",1,1.1f,.01f,"倍","只改变图标层，按钮命中区域不变。"),
            S("turnDuration","翻页 / 整页时长",.32f,.85f,.01f,"秒","纸张与零件共同弯折，末页同方向回首页。"),
            S("curlRadius","翻页 / 弯折半径",.12f,.4f,.01f,"比例","控制翻页折带曲率；固定网格，无实时截图纹理。"),
            S("cornerEnter","翻角 / 展开用时",.12f,1.2f,.01f,"秒","移入展开后保持不动，移开才回落；此值决定展开用时，回落用时为其1.2倍。"),
            S("cornerAmount","翻角 / 悬停幅度",.4f,1.2f,.01f,"倍","九帧序列的完成程度；1显示完整大翻角，不缩放或拉伸图片。大于1仍保持原大图。"),
            S("cornerWindInterval","翻角 / 风动间隔",8,24,.1f,"秒","非交互状态等待后轻动一次。交互重置计时。"),
            S("cornerWindAngle","翻角 / 风动转角系数",0,12,.1f,"度","实际峰值转角为此值乘风动幅度；默认9×0.45=4.05度，绕折根轻抬。"),
            S("cornerWindScale","翻角 / 风动等比放大系数",0,.16f,.005f,"倍","横纵使用同一倍率；默认峰值1+0.06×0.45=1.027，不单独拉长任何方向。"),
            S("cornerWindDuration","翻角 / 风动时长",.5f,1.6f,.01f,"秒","抬起较快，回落较慢。"),
            S("cornerWindAmount","翻角 / 风动幅度",.15f,.55f,.01f,"倍","仅控制小图的轻掀强度；实际转角=幅度×转角系数，等比缩放=1+幅度×放大系数。横纵比例始终相同。"),
};
    }
    public static class ImprintMath {public static bool Finite(float v)=>!float.IsNaN(v)&&!float.IsInfinity(v);public static float Ease(float t){t=Mathf.Clamp01(t);return 1-(1-t)*(1-t)*(1-t);}}
    [CreateAssetMenu(menuName="Miscalculation/Imprint/Motion Settings")] public sealed class ImprintSettings:ScriptableObject {public const string Version="1.0.15";public ImprintParameters parameters=new ImprintParameters();}
    [Serializable] public sealed class ImprintPreset
    {
        public int schema=1;public string version=ImprintSettings.Version,algorithm="imprint-nine-cel-hover-9",presetName,contentHash,importNote="";public ImprintParameters parameters;
        public static ImprintPreset Create(ImprintParameters p,ImprintArt art,string name)=>new ImprintPreset{parameters=p.Clone(),contentHash=art?art.contentHash:"",presetName=name};
        public string ToJson(){parameters.Validate();return JsonUtility.ToJson(this,true);}
        /// <summary>Import is a transaction: the caller receives a validated copy or an exception.</summary>
        public static ImprintPreset Parse(string json,ImprintArt art)
        {
            ImprintJson.ValidatePreset(json);var p=JsonUtility.FromJson<ImprintPreset>(json);
            string[] supported={"imprint-nine-cel-hover-9","imprint-geodesic-curl-2","imprint-radial-curl-3","imprint-layered-contact-4","imprint-three-pose-native-5","imprint-native-pose-handoff-6","imprint-native-wind-handoff-7","imprint-small-similarity-wind-8"};
            if(Array.IndexOf(supported,p.algorithm)<0||p.parameters==null)throw new FormatException("不支持的预设算法");
            if(!json.Contains("\"starOutlineStrength\"")){p.parameters.starOutlineStrength=1.5f;p.parameters.starShortStrength=.5f;p.parameters.starLongStrength=.5f;p.parameters.starSparkStrength=1;p.parameters.starSparkDelay=.21f;}
            if(!json.Contains("\"cornerWindAngle\""))p.parameters.cornerWindAngle=9;
            if(!json.Contains("\"cornerWindScale\""))p.parameters.cornerWindScale=.06f;
            p.parameters.Validate();p.importNote="";
            if(p.algorithm!="imprint-nine-cel-hover-9")p.importNote="旧版预设已兼容：悬停使用九帧，旧接替柔和度已废弃；风动只用小图等比轻掀，缺失的新参数补默认，请复核观感。";
            if(art&&p.contentHash!=art.contentHash)p.importNote+="素材版本不同，请复核观感。";
            return p;
        }
        public static ImprintPreset ReadFile(string path,ImprintArt art)=>Parse(File.ReadAllText(path),art);
        public static void WriteFile(string path,string json){string full=Path.GetFullPath(path);Directory.CreateDirectory(Path.GetDirectoryName(full));string temp=full+".tmp";File.WriteAllText(temp,json);if(File.Exists(full))File.Replace(temp,full,null);else File.Move(temp,full);}
    }
}
