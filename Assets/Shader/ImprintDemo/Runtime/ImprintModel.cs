using System;
using System.Collections.Generic;
using UnityEngine;
namespace Miscalculation.Imprint
{
    [Serializable] public sealed class ImprintPart {public string id;public int configId;public int type,quality,icon,order;public int slot=-1;}
    public sealed class ImprintInventory
    {
        public readonly List<ImprintPart> Parts=new List<ImprintPart>();
        public readonly bool[] Unlocked={true,false,false};
        public int TypeFilter=-1,QualityFilter=-1,Page;public const int PageSize=12;
        public event Action Changed;
        public bool Matches(ImprintPart p)=>p.slot<0&&(TypeFilter<0||p.type==TypeFilter)&&(QualityFilter<0||p.quality==QualityFilter);
        public int Count{get{int n=0;foreach(var p in Parts)if(Matches(p))n++;return n;}}
        public int PageCount=>Math.Max(1,(Count+11)/12);
        public ImprintPart At(int slot,int type){foreach(var p in Parts)if(p.slot==slot&&p.type==type)return p;return null;}
        public ImprintPart BagAt(int index){int n=0;foreach(var p in Parts)if(Matches(p)){if(n++==Page*12+index)return p;}return null;}
        public int VisibleIndex(ImprintPart p){for(int i=0;i<12;i++)if(BagAt(i)==p)return i;return -1;}
        public bool Equip(ImprintPart part,int slot,out ImprintPart replaced)
        {replaced=null;if(part==null||!Parts.Contains(part)||part.slot>=0||slot<0||slot>=3||!Unlocked[slot])return false;replaced=At(slot,part.type);if(replaced!=null)replaced.slot=-1;part.slot=slot;Normalize();Changed?.Invoke();return true;}
        public bool Unequip(ImprintPart p){if(p==null||!Parts.Contains(p)||p.slot<0)return false;p.slot=-1;Normalize();Changed?.Invoke();return true;}
        public void Filter(bool type){if(type)TypeFilter=TypeFilter==1?-1:TypeFilter+1;else QualityFilter=QualityFilter<0?4:QualityFilter-1;Page=0;Normalize();Changed?.Invoke();}
        // order is the deterministic demo tie-breaker; replace with ascending numeric configuration ID on business integration.
        static int CompareBagOrder(ImprintPart a,ImprintPart b){int c=b.quality.CompareTo(a.quality);if(c!=0)return c;c=a.type.CompareTo(b.type);return c!=0?c:a.order.CompareTo(b.order);}
        public void Normalize(){Parts.Sort(CompareBagOrder);Page=Math.Max(0,Math.Min(Page,PageCount-1));}
        public void Validate(){var ids=new HashSet<string>();var occupied=new bool[6];foreach(var p in Parts){if(string.IsNullOrEmpty(p.id)||!ids.Add(p.id)||p.type<0||p.type>1||p.quality<0||p.quality>4||p.slot>2||p.slot< -1)throw new InvalidOperationException("零件实例不合法");if(p.slot>=0){int k=p.slot*2+p.type;if(!Unlocked[p.slot]||occupied[k])throw new InvalidOperationException("占位不合法");occupied[k]=true;}}}
    }
}
