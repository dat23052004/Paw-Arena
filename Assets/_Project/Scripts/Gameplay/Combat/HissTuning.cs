using UnityEngine;

namespace PawArena.Gameplay.Combat
{
    [CreateAssetMenu(menuName = "Paw Arena/Combat/Hiss", fileName = "Hiss")]
    public sealed class HissTuning : PoseAbilityTuning
    {
        public override CatCombatAbility Ability => CatCombatAbility.Hiss;
        public override float ActionSeconds => Mathf.Max(CastSeconds, ReleaseTime);

        [Header("Release")]
        [Min(0)] public float ReleaseTime = 0.2f;
        [Min(0)] public float GraceSeconds = 0.85f;
        [Min(0)] public float StunSeconds = 0.24f;
        [Tooltip("Horizontal velocity change in m/s.")]
        [Min(0)] public float Power = 4.5f;
        [Min(0)] public float Lift = 0.65f;

        [Header("Pose (seconds and degrees)")]
        [Min(.001f)] public float BlendIn = 0.12f;
        [Min(0)] public float BurstStart = 0.107f;
        [Min(.001f)] public float BurstTime = 0.1f;
        public float Lean = 15f;
        public float BurstLean = -22f;
        public float Shoulder = 32f;
        public float BurstShoulder = 26f;
        public float Spread = 7f;
        public float BurstSpread = 52f;
        public float Elbow = 93f;
        public float BurstElbow = -76f;
        public float Knee = 54f;
        public float BurstKnee = -29f;
    }
}
