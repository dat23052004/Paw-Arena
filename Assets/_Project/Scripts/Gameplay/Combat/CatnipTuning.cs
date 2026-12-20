using UnityEngine;

namespace PawArena.Gameplay.Combat
{
    [CreateAssetMenu(menuName = "Paw Arena/Combat/Catnip", fileName = "Catnip")]
    public sealed class CatnipTuning : CatAbilityTuning
    {
        public override CatCombatAbility Ability => CatCombatAbility.Catnip;
        [Min(.01f)] public float EffectSeconds = 3f;
        public override float Duration => EffectSeconds;

        [Header("Movement")]
        [Min(0)] public float SpeedBonus = 0.2f;
        [Min(.01f)] public float RampSeconds = 0.25f;

        [Header("Running pose (degrees)")]
        public float Lean = 4f;
        public float BreathLean = -6f;
        public float Head = -3f;
        public float Shoulder = 12f;
    }
}
