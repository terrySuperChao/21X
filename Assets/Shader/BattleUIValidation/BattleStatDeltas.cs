using System;
using UnityEngine;
using UnityEngine.UI;

namespace Miscalculation.BattleUI.Validation
{
    public enum BattleStat { Attack, Armor, Health, Momentum }

    public sealed partial class BattleTable
    {
        [SerializeField] StatDeltaGraphic[] statDeltas = new StatDeltaGraphic[8];
        [SerializeField] TextAsset statGlyphData, statGlyphMetrics;
        [SerializeField] Shader statGlyphShader;
        Material statDeltaMaterial;
        Texture2D statDeltaAtlas;

        void InitStatDeltas()
        {
            if (!statGlyphData || !statGlyphMetrics || !statGlyphShader)
            {
                Debug.LogError("战斗飘字缺少字形、排版或着色器资源",this);
                return;
            }
            var layout = JsonUtility.FromJson<StatDeltaGraphic.Layout>(statGlyphMetrics.text);
            statDeltaAtlas = new Texture2D(2,2,TextureFormat.RGBA32,false) {
                name="Battle stat glyphs", wrapMode=TextureWrapMode.Clamp, filterMode=FilterMode.Bilinear
            };
            if (!statDeltaAtlas.LoadImage(statGlyphData.bytes,true) || layout?.glyphs?.Length!=12 ||
                layout.tile<=0 || statDeltaAtlas.width!=layout.tile*12 || statDeltaAtlas.height!=layout.tile*2)
            {
                Debug.LogError("战斗飘字图集与排版尺寸不一致",this);
                return;
            }
            statDeltaMaterial = new Material(statGlyphShader) { name = "Battle stat delta" };
            foreach (var label in statDeltas) label.Bind(statDeltaAtlas,layout,statDeltaMaterial);
        }

        /// <summary>Show an attribute's signed, applied change after the battle rules resolve it.</summary>
        public void ShowStatDelta(bool playerSide,BattleStat stat,int delta)
        {
            if (delta==0 || (uint)stat>=4) return;
            bool damage=stat==BattleStat.Health && delta<0;
            statDeltas[(playerSide?0:4)+(int)stat]?.Play(delta,damage,Preset);
        }

        internal void PreviewStatDeltas()
        {
            ShowStatDelta(true,BattleStat.Attack,20);
            ShowStatDelta(true,BattleStat.Armor,30);
            ShowStatDelta(true,BattleStat.Health,12);
            ShowStatDelta(true,BattleStat.Momentum,-50);
        }

        internal void PreviewHealthDamage() => ShowStatDelta(true,BattleStat.Health,-10);

        void UpdateStatDeltas(float dt)
        {
            foreach (var label in statDeltas) if (label) label.Advance(dt);
        }

        void ClearStatDeltas()
        {
            foreach (var label in statDeltas) if (label) label.enabled=false;
        }


    }
}
