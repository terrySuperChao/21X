using UnityEngine;
using System.Collections.Generic;
namespace Miscalculation.Imprint
{
    public sealed class ImprintArt:ScriptableObject
    {
        public Sprite[] sprites;public Material effectMaterial;public Texture2D flowArrival,cornerHoverAtlas;public string contentHash="imprint-art-20261028-nine-cel";
        Dictionary<string,Sprite> lookup;
        public Sprite Get(string name){if(lookup==null){lookup=new Dictionary<string,Sprite>();if(sprites!=null)foreach(var s in sprites)if(s)lookup[s.name]=s;}return lookup.TryGetValue(name,out var result)?result:null;}
        public Sprite Frame(int type,int quality){string[] q={"white","green","blue","purple","orange"};return Get(type==0?(quality==0?"21x_mark_stamp_up_white":"21x_mark_stamp_upC_"+q[quality]):"21x_mark_stamp_downC_"+q[quality]);}
        public static Color Quality(int q){switch(q){case 1:return new Color(.45f,.95f,.52f);case 2:return new Color(.35f,.74f,1);case 3:return new Color(.81f,.45f,1);case 4:return new Color(1,.72f,.32f);default:return new Color(.94f,.96f,1);}}
    }
}
