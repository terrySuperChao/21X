using UnityEngine;
namespace Miscalculation.CharacterLobby
{
    [CreateAssetMenu(menuName = "Miscalculation/Character Lobby/Art")]
    public sealed class LobbyArt : ScriptableObject
    {
        public Texture2D lampOff, lampOn, lampOffWindowShadow, lightField, rainOcclusionMask;
        public Texture2D[] smokeAtlases = new Texture2D[4];
        public int smokeColumns=6,smokeRows=3,smokeFrameWidth=256,smokeFrameHeight=512;
        public float smokeFramesPerSecond=12;
        public Vector2 smokeDisplaySize=new Vector2(256,512);
        [Tooltip("每帧左上原点的像素锚点；离线生成，运行时不扫描。")]
        public Vector2[] anchors = new Vector2[72];
        public string assetVersion = "lobby-window-shadow-v2-lightfield-v1-rain-occlusion-v1-smoke-r3-72";
        public string contentHash, sourceHash;
        public Material backgroundMaterial, screenMaterial, particleMaterial, sceneItemMaterial;
        public int FrameCount => anchors == null ? 0 : anchors.Length;
        public bool IsValid
        {
            get
            {
                if(!lampOff || !lampOn || !lampOffWindowShadow || !lightField || !rainOcclusionMask || smokeAtlases == null || smokeAtlases.Length == 0 || smokeAtlases.Length>6 || anchors == null || anchors.Length == 0 || anchors.Length>96 || !backgroundMaterial || !screenMaterial || !particleMaterial || !sceneItemMaterial)return false;
                if(smokeColumns<1||smokeColumns>8||smokeRows<1||smokeRows>4||smokeFrameWidth<2||smokeFrameHeight<2||!LobbyMath.Finite(smokeFramesPerSecond)||smokeFramesPerSecond<=0||smokeFramesPerSecond>30)return false;
                if(anchors.Length>smokeAtlases.Length*smokeColumns*smokeRows)return false;
                foreach(Texture2D atlas in smokeAtlases)if(!atlas||atlas.width!=smokeColumns*smokeFrameWidth||atlas.height!=smokeRows*smokeFrameHeight)return false;
                foreach(Vector2 a in anchors)if(!LobbyMath.Finite(a.x)||!LobbyMath.Finite(a.y)||a.x<0||a.y<0||a.x>=smokeFrameWidth||a.y>=smokeFrameHeight)return false;
                return true;
            }
        }
    }
}
