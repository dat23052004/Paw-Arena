using UnityEngine;

namespace PawArena.Gameplay.Combat
{
    [CreateAssetMenu(menuName = "Paw Arena/Combat/Hairball", fileName = "Hairball")]
    public sealed class HairballTuning : PoseAbilityTuning
    {
        public override CatCombatAbility Ability => CatCombatAbility.Hairball;
        [Min(.01f)] public float EffectSeconds = 4f;
        public override float Duration => EffectSeconds;
        public override float ActionSeconds => Mathf.Max(CastSeconds, ReleaseTime);

        [Header("Lob")]
        [Min(0)] public float ReleaseTime = 0.39f;
        [Min(.01f)] public float Range = 4f;
        [Min(.01f)] public float FlightTime = 0.52f;
        [Min(.01f)] public float Radius = 0.16f;
        public float LaunchHeight = 0.53f;
        [Min(0)] public float GravityScale = 1f;

        [Header("Ground zone")]
        [Min(.01f)] public float ZoneRadius = 1.1f;
        [Min(0)] public float SlowSeconds = 0.7f;
        [Min(0)] public float SpeedScale = 0.7f;
        [Min(.01f)] public float ZoneThickness = 0.08f;
        public Color ZoneColor = new(0.35f, 0.8f, 0.25f, 1f);

        [Header("Pose (seconds and degrees)")]
        [Min(.001f)] public float BlendIn = 0.09f;
        public float Lean = 24f;
        public float HeadBob = 16f;
        public float Shoulder = 18f;
        public float Spread = 32f;
        public float Elbow = 45f;
        public float Knee = 25f;

        [Header("Projectile appearance")]
        [Tooltip("Optional visual mesh facing local +Z. Radius controls the collision sweep.")]
        public Mesh ProjectileMesh;
        public Color ProjectileColor = new(0.71f, 0.86f, 0.25f, 1f);
        public Vector3 ProjectileScale = new(1f, 1f, 1f);
    }
}
