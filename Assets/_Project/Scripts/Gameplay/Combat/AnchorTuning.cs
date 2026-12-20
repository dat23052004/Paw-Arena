using UnityEngine;

namespace PawArena.Gameplay.Combat
{
    [CreateAssetMenu(menuName = "Paw Arena/Combat/Anchor", fileName = "Anchor")]
    public sealed class AnchorTuning : PoseAbilityTuning
    {
        public override CatCombatAbility Ability => CatCombatAbility.Anchor;
        [Min(.01f)] public float EffectSeconds = 2.4f;
        public override float Duration => EffectSeconds;

        [Header("Brace")]
        [Min(0)] public float KnockbackScale = 0.35f;
        [Min(0)] public float SpeedScale = 0.55f;
        [Min(0)] public float AirGrace = 0.08f;

        [Header("Pose (seconds and degrees)")]
        [Min(.001f)] public float BlendIn = 0.24f;
        public float Knee = 36f;
        public float WalkKnee = 13f;
        public float Shoulder = 27f;
        public float Elbow = 73f;
        public float Spread = 16f;
        public float Lean = 7f;
        public float WalkThreshold = 0.15f;
        [Range(0, 1)] public float WalkLegWeight = 0.18f;
    }
}
