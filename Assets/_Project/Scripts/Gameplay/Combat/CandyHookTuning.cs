using UnityEngine;

namespace PawArena.Gameplay.Combat
{
    [CreateAssetMenu(menuName = "Paw Arena/Combat/Candy Hook", fileName = "CandyHook")]
    public sealed class CandyHookTuning : SharkAttackTuning
    {
        public override CatCombatAbility Ability => CatCombatAbility.CandyHook;
    }
}
