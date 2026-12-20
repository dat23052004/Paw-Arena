using UnityEngine;

namespace PawArena.Gameplay.Combat
{
    [CreateAssetMenu(menuName = "Paw Arena/Combat/SharkAttack", fileName = "SharkAttack")]
    public class SharkAttackTuning : PoseAbilityTuning
    {
        public override CatCombatAbility Ability => CatCombatAbility.SharkAttack;
        public override float ActionSeconds => Mathf.Max(CastSeconds, ReleaseTime);

        [Header("Projectile")]
        [Min(0)] public float ReleaseTime = 0.5f;
        [Min(.01f)] public float Range = 8f;
        [Min(.01f)] public float Speed = 12f;
        [Min(.01f)] public float Radius = 0.32f;
        public float LaunchHeight = 0.04f;
        [Tooltip("Horizontal velocity change in m/s.")]
        [Min(0)] public float Power = 7.5f;
        [Min(0)] public float Lift = 1.2f;
        [Min(0)] public float Damage = 12f;

        [Header("Pose (seconds and degrees)")]
        [Min(.001f)] public float BlendIn = 0.22f;
        [Min(.001f)] public float ThrustTime = 0.19f;
        public float Lean = 18f;
        public float Shoulder = -30f;
        public float Reach = 93f;
        public float Spread = 28f;
        public float Elbow = 81f;
        public float ReachElbow = 9f;
        public float Knee = 33f;
        public float Twist = 22f;

        [Header("Projectile appearance")]
        [Tooltip("Optional visual mesh facing local +Z. Radius controls the collision sweep.")]
        public Mesh ProjectileMesh;
        public Color ProjectileColor = new(0.1f, 0.57f, 0.92f, 1f);
        public Vector3 ProjectileScale = new(1f, 1.1f, 2.4f);
    }
}
