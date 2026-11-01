using System;
using System.Collections.Generic;
using System.Globalization;
using System.Reflection;
using System.Text;
using System.Text.RegularExpressions;
namespace Miscalculation.Imprint
{
    /// <summary>Bounded, strict JSON validation before JsonUtility can silently accept
    /// missing fields, duplicate keys or malformed suffixes. Used only when importing.</summary>
    public static class ImprintJson
    {
        static readonly HashSet<string> OptionalLegacy=new HashSet<string>{"cornerHandoff","starOutlineStrength","starShortStrength","starLongStrength","starSparkStrength","starSparkDelay","cornerWindAngle","cornerWindScale"};
        public static void ValidatePreset(string json)
        {
            if(json==null||json.Length>1048576)throw new FormatException("JSON为空或超过1MiB");
            var reader=new Reader(json);var root=reader.Value(0) as Dictionary<string,object>;reader.End();
            if(root==null||!root.TryGetValue("schema",out var schema)||!(schema is double)||((double)schema)!=1)throw new FormatException("Schema缺失或不支持");
            if(!root.TryGetValue("version",out var v)||!(v is string)||!Version.TryParse((string)v,out var version)||version.Major!=1||version.Minor!=0||version.Build<0||version.CompareTo(Version.Parse(ImprintSettings.Version))>0)throw new FormatException("动效版本缺失或不支持");
            if(!root.TryGetValue("algorithm",out var algorithm)||!(algorithm is string))throw new FormatException("算法版本缺失");
            if(!root.TryGetValue("parameters",out var value)||!(value is Dictionary<string,object>))throw new FormatException("缺少parameters对象");
            var p=(Dictionary<string,object>)value;
            foreach(var field in typeof(ImprintParameters).GetFields(BindingFlags.Public|BindingFlags.Instance)){
                if(!p.TryGetValue(field.Name,out var item)){if(OptionalLegacy.Contains(field.Name)&&((string)algorithm)!="imprint-nine-cel-hover-9")continue;throw new FormatException("缺少参数："+field.Name);}
                if(field.FieldType==typeof(bool)&&!(item is bool))throw new FormatException("布尔参数类型错误："+field.Name);
                if(field.FieldType==typeof(float)&&(!(item is double)||double.IsNaN((double)item)||double.IsInfinity((double)item)||Math.Abs((double)item)>float.MaxValue))throw new FormatException("数值参数类型错误："+field.Name);
            }
            foreach(var key in p.Keys)if(typeof(ImprintParameters).GetField(key)==null&&!(key=="cornerHandoff"&&((string)algorithm)!="imprint-nine-cel-hover-9"))throw new FormatException("未知参数："+key);
        }
        sealed class Reader
        {
            readonly string s;int n;public Reader(string text){s=text;}
            void Space(){while(n<s.Length&&char.IsWhiteSpace(s[n]))n++;}
            char Take(){if(n>=s.Length)throw new FormatException("JSON意外结束");return s[n++];}
            public void End(){Space();if(n!=s.Length)throw new FormatException("JSON末尾有多余内容");}
            public object Value(int depth)
            {
                if(depth>16)throw new FormatException("JSON嵌套过深");Space();if(n>=s.Length)throw new FormatException("缺少JSON值");char c=s[n];
                if(c=='{'){n++;var dict=new Dictionary<string,object>();Space();if(n<s.Length&&s[n]=='}'){n++;return dict;}while(true){Space();if(Take()!='"')throw new FormatException("对象键必须是字符串");string key=String();Space();if(Take()!=':')throw new FormatException("缺少冒号");if(dict.ContainsKey(key))throw new FormatException("重复字段："+key);dict.Add(key,Value(depth+1));Space();char next=Take();if(next=='}')return dict;if(next!=',')throw new FormatException("对象分隔符错误");}}
                if(c=='"'){n++;return String();}
                foreach(var word in new[]{"true","false","null"})if(n+word.Length<=s.Length&&string.CompareOrdinal(s,n,word,0,word.Length)==0){n+=word.Length;return word=="null"?null:(object)(word=="true");}
                int start=n;while(n<s.Length&&"0123456789.eE+-".IndexOf(s[n])>=0)n++;string token=s.Substring(start,n-start);
                if(!Regex.IsMatch(token,@"^-?(0|[1-9][0-9]*)(\.[0-9]+)?([eE][+-]?[0-9]+)?$")||!double.TryParse(token,NumberStyles.Float,CultureInfo.InvariantCulture,out double number)||double.IsNaN(number)||double.IsInfinity(number))throw new FormatException("非法JSON数值");return number;
            }
            string String()
            {
                var b=new StringBuilder();while(true){char c=Take();if(c=='"')return b.ToString();if(c<32)throw new FormatException("字符串含控制字符");if(c!='\\'){b.Append(c);continue;}char e=Take();switch(e){case '"':case '\\':case '/':b.Append(e);break;case 'b':b.Append('\b');break;case 'f':b.Append('\f');break;case 'n':b.Append('\n');break;case 'r':b.Append('\r');break;case 't':b.Append('\t');break;case 'u':if(n+4>s.Length||!ushort.TryParse(s.Substring(n,4),NumberStyles.HexNumber,CultureInfo.InvariantCulture,out ushort code))throw new FormatException("Unicode转义错误");b.Append((char)code);n+=4;break;default:throw new FormatException("字符串转义错误");}}
            }
        }
    }
}
