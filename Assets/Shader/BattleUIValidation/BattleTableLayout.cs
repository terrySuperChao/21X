using Miscalculation.Motion.Common;
using UnityEngine;
using UnityEngine.UI;

namespace Miscalculation.BattleUI.Validation
{
    public sealed partial class BattleTable
    {
        [SerializeField] SelectionDoodleGraphic doodle;
        [SerializeField] RectTransform[] imprintAdvanced = new RectTransform[6];
        [SerializeField] RectTransform[] imprintForeground = new RectTransform[6];
        [SerializeField] RectTransform[] imprintBase = new RectTransform[6];
        const float ImprintScale = .36f;
        static readonly Color StatGrey = new Color32(69,69,69,255);
        static readonly Color DebuffColor = new Color32(169,25,72,255);
        static readonly Color BuffColor = new Color32(15,133,49,255);
        static readonly Color[] StatColors = {
            Color.black, new Color32(179,128,18,255),
            new Color32(142,19,21,255), new Color32(18,48,115,255)
        };
        const int StatIconsPerSide = 16;
        [SerializeField] Image[] statIcons = new Image[2 * StatIconsPerSide];
        float appliedStatsBlend = -1;
        static bool IsAdvancedImprint(int index) => index == 0 || index == 5;
        internal void ApplyCirclePreset()
        {
            doodle.SetDuration(Preset.circleDuration*.001f);
            doodle.strokeWidth=Preset.circleWidth;
            doodle.edgeFeather=Preset.circleFeather;
            doodle.taperLength=Preset.circleTaper;
            doodle.padding=new Vector2(Preset.circlePadX,Preset.circlePadY);
            if (ColorUtility.TryParseHtmlString(Preset.circleColor,out Color color))
                doodle.color=color;
            doodle.SetVerticesDirty();
        }

        internal bool CircleParametersApplied => Mathf.Approximately(doodle.duration,Preset.circleDuration*.001f) &&
            doodle.strokeWidth==Preset.circleWidth && doodle.edgeFeather==Preset.circleFeather &&
            doodle.taperLength==Preset.circleTaper && doodle.padding==new Vector2(Preset.circlePadX,Preset.circlePadY) &&
            ColorUtility.ToHtmlStringRGB(doodle.color)==Preset.circleColor.Substring(1) && !doodle.showArrow;
        internal bool CircleIsPlaying => doodle.IsPlaying;

        void UpdateStatIconColors()
        {
            if (sideBlend == appliedStatsBlend) return;
            appliedStatsBlend = sideBlend;
            for (int owner=0; owner<statIcons.Length / StatIconsPerSide; ++owner)
            {
                float tint = owner == 0 ? sideBlend : 1-sideBlend;
                for (int index=0; index<StatColors.Length; ++index)
                    statIcons[owner * StatIconsPerSide + (index)].color = Color.Lerp(StatGrey,StatColors[index],tint);
            }
        }

        internal bool StatIconColorsFollowTurn()
        {
            for (int owner=0; owner<statIcons.Length / StatIconsPerSide; ++owner)
            {
                bool active = (owner==0)==playerActive;
                for (int index=0; index<StatIconsPerSide; ++index)
                {
                    Color expected = index<StatColors.Length ? (active ? StatColors[index] : StatGrey) :
                        (index<10 ? DebuffColor : BuffColor);
                    if (statIcons[owner * StatIconsPerSide + (index)].color != expected) return false;
                }
            }
            return true;
        }

        internal bool ResourcePresentationMatches(float lifeFill,float manaFill)
        {
            for (int index=0; index<resource.Length; ++index)
            {
                var stat = resource[index];
                bool life = index%2==0;
                float fill = life ? lifeFill : manaFill;
                bool active = (index<2)==playerActive;
                var rect = stat.ink.rectTransform;
                var icon = statIcons[index / 2 * StatIconsPerSide + (life ? 2 : 3)].rectTransform;
                if (stat.ink.Fill!=fill || stat.ink.fromRight!=life || stat.ink.raycastTarget ||
                    stat.ink.mainTexture!=(active?stat.colorInk:stat.greyInk) ||
                    stat.label.Text.text!=Mathf.RoundToInt(fill*stat.maximum)+"/"+stat.maximum ||
                    rect.parent!=icon.parent || rect.parent!=stat.label.Root.parent ||
                    rect.GetSiblingIndex()>=icon.GetSiblingIndex() ||
                    rect.GetSiblingIndex()>=stat.label.Root.GetSiblingIndex()) return false;
            }
            return true;
        }

        public bool ImprintGeometryMatchesState()
        {
            for (int index=0;index<imprintAdvanced.Length;++index)
            {
                var eye = imprintAdvanced[index];
                var trigger = imprintForeground[index];
                var basis = imprintBase[index];
                if (IsAdvancedImprint(index))
                {
                    if (closedImprints[index] || !eye || !HasNativeImprintRatio(eye) ||
                        !HasNativeImprintRatio(trigger) || !HasNativeImprintRatio(basis) ||
                        eye.GetSiblingIndex() >= trigger.GetSiblingIndex() ||
                        eye.GetSiblingIndex() >= basis.GetSiblingIndex() ||
                        eye.anchoredPosition.x != 78.5f ||
                        Mathf.Abs(-eye.anchoredPosition.y-eye.rect.height*.5f-16.5f)>.01f) return false;
                }
                else
                {
                    var closed = closedImprints[index];
                    if (eye || trigger || basis || !closed || closed.sprite.name != "mark_closed" ||
                        closed.rectTransform.rect.size != new Vector2(212,212)) return false;
                }
            }
            for (int index=0;index<progress.Length;index+=3)
            {
                float left = progress[index].rectTransform.anchoredPosition.x - 13;
                float right = progress[index+2].rectTransform.anchoredPosition.x + 11;
                if (Mathf.Abs((left+right)*.5f-76.5f) > 1) return false;
            }
            return true;
        }

        internal bool ImprintRestingOpacityMatches()
        {
            foreach (var closed in closedImprints)
                if (closed && closed.color.a != .5f) return false;
            return true;
        }

        static bool HasNativeImprintRatio(RectTransform part)
        {
            var sprite = part.GetComponent<Image>().sprite;
            return (part.rect.size - sprite.rect.size*ImprintScale).sqrMagnitude < .01f;
        }

        public void CancelConfirmation() => confirm.gameObject.SetActive(false);
    }
}
