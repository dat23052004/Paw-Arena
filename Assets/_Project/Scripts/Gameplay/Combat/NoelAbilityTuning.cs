using UnityEngine;

namespace PawArena.Gameplay.Combat
{
    [CreateAssetMenu(menuName = "Paw Arena/Combat/Noel cast")]
    public sealed class NoelAbilityTuning : SharkAttackTuning
    {
        public CatCombatAbility Skill;
        public override CatCombatAbility Ability => Skill;

        [Header("Cast prop")]
        public Mesh Prop;
        public Material Finish;
        [Min(0)] public float PropScale = 1;

        [Header("Frost Breath")]
        [Range(1, 89)] public float HalfAngle = 32;
        [Min(0)] public float ChillSeconds = 1.8f;
        [Range(0, 1)] public float ChillSpeed = .42f;
    }
}
