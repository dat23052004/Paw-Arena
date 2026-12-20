using UnityEngine;

namespace PawArena.Gameplay.Combat
{
    [CreateAssetMenu(menuName = "Paw Arena/Combat/FluffUp", fileName = "FluffUp")]
    public sealed class FluffUpTuning : PoseAbilityTuning
    {
        public override CatCombatAbility Ability => CatCombatAbility.FluffUp;
        [Min(.01f)] public float EffectSeconds = 3f;
        public override float Duration => EffectSeconds;

        [Header("Next punch")]
        [Min(0)] public float PunchMultiplier = 1.45f;

        [Header("Pose (seconds and degrees)")]
        [Min(.001f)] public float BlendIn = 0.35f;
        public float Lean = -10f;
        public float Shoulder = 28f;
        public float Spread = 60f;
        public float Elbow = 68f;
        public float Knee = 20f;
    }
}
