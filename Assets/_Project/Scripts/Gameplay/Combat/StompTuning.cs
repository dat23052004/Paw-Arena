using UnityEngine;

namespace PawArena.Gameplay.Combat
{
    [CreateAssetMenu(menuName = "Paw Arena/Combat/Stomp", fileName = "Stomp")]
    public sealed class StompTuning : PoseAbilityTuning
    {
        public override CatCombatAbility Ability => CatCombatAbility.Stomp;
        public override float ActionSeconds => Mathf.Max(CastSeconds, ImpactTime);

        [Header("Ground hit")]
        [Min(0)] public float RaiseCheck = 0.12f;
        [Min(0)] public float ImpactTime = 0.36f;
        [Min(.01f)] public float Range = 2.6f;
        [Min(0)] public float Damage = 8f;
        [Tooltip("Horizontal velocity change in m/s.")]
        [Min(0)] public float Power = 5f;
        [Min(0)] public float Lift = 1.6f;
        [Min(0)] public float GroundOffset = 0.08f;
        [Min(0)] public float BotDistance = 2.5f;

        [Header("Pose (seconds and degrees)")]
        [Min(.001f)] public float BlendIn = 0.15f;
        [Min(.001f)] public float RaiseTime = 0.24f;
        [Min(0)] public float DropStart = 0.31f;
        [Min(.001f)] public float DropTime = 0.115f;
        public float Lean = 12f;
        public float RaiseLean = -11f;
        public float Roll = 7f;
        public float Spread = 27f;
        public float RaiseSpread = 40f;
        public float Elbow = 20f;
        public float Shoulder = 10f;
        public float Knee = 24f;
        public float RaiseKnee = -12f;
        public float HipLift = 53f;
        public float KneeLift = 66f;
        public float FootLift = 13f;
    }
}
