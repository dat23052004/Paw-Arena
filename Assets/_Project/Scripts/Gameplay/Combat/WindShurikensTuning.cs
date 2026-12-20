using UnityEngine;

namespace PawArena.Gameplay.Combat
{
    [CreateAssetMenu(menuName = "Paw Arena/Combat/WindShurikens", fileName = "WindShurikens")]
    public sealed class WindShurikensTuning : PoseAbilityTuning
    {
        public override CatCombatAbility Ability => CatCombatAbility.WindShurikens;
        public override float ActionSeconds => Mathf.Max(CastSeconds, ReleaseTime + VolleyGap);

        [Header("Projectile")]
        [Min(0)] public float ReleaseTime = 0.3f;
        [Min(0)] public float VolleyGap = 0.35f;
        [Range(1, 12)] public int Blades = 5;
        [Range(0, 180)] public float FanDegrees = 42f;
        public float SecondOffset = 5.25f;
        [Min(.01f)] public float Range = 6f;
        [Min(.01f)] public float Speed = 14f;
        [Min(.01f)] public float Radius = 0.135f;
        public float LaunchHeight = 0.22f;
        [Tooltip("Horizontal velocity change in m/s.")]
        [Min(0)] public float Power = 4.5f;
        [Min(0)] public float Lift = 1.2f;
        [Min(0)] public float Damage = 4f;

        [Header("Pose (seconds and degrees)")]
        [Min(.001f)] public float BlendIn = 0.15f;
        [Min(.001f)] public float SweepTime = 0.24f;
        public float Lean = 11f;
        public float Shoulder = 58f;
        public float Spread = 55f;
        public float Elbow = 30f;
        public float Knee = 20f;
        public float Twist = 32f;

        [Header("Projectile appearance")]
        [Tooltip("Optional visual mesh facing local +Z. Radius controls the collision sweep.")]
        public Mesh ProjectileMesh;
        public float SpinDegreesPerSecond = 960f;
        public Color ProjectileColor = new(0.19f, 1f, 0.89f, 1f);
        public Vector3 ProjectileScale = new(1.65f, 0.28f, 1.65f);
    }
}
