using UnityEngine;

namespace Miscalculation.BattleUI
{
    [CreateAssetMenu(menuName = "失算/战斗界面动效参数", fileName = "BattleUISettings")]
    public sealed class BattlePresetAsset : ScriptableObject
    {
        public BattlePreset values = BattlePreset.CreateFactory();
    }
}
