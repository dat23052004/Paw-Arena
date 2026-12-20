using UnityEngine;

namespace PawArena.Gameplay.Combat
{
    [CreateAssetMenu(menuName = "Paw Arena/Combat/Pounce", fileName = "Pounce")]
    public sealed class PounceTuning : TravelAbilityTuning
    {
        public override CatCombatAbility Ability => CatCombatAbility.Pounce;

        [Header("Launch")]
        [Min(0)] public float GravityScale = 0.56f;
        [Min(0)] public float BotMinDistance = 1.25f;

        [Header("Contact")]
        [Min(0)] public float Damage = 12f;
        [Min(0)] public float PunchMultiplier = 1.5f;
        [Min(0)] public float Lift = 1.1f;
        [Min(.01f)] public float MinImpactSpeed = 0.35f;

        [Header("Pose (seconds and degrees)")]
        [Min(.001f)] public float BlendIn = 0.16f;
        [Min(0)] public float LaunchStart = 0.123f;
        [Min(.001f)] public float LaunchTime = 0.115f;
        [Min(0)] public float LandStart = 0.52f;
        [Min(.001f)] public float LandTime = 0.19f;
        public float Lean = 16f;
        public float LandLean = -10f;
        public float Spread = 10f;
        public float LandSpread = 19f;
        public float Shoulder = 24f;
        public float Reach = 91f;
        public float LandShoulder = -75f;
        public float Elbow = 88f;
        public float ReachElbow = 8f;
        public float LandElbow = 29f;
        public float Knee = 62f;
        public float LaunchKnee = 14f;
        public float LandKnee = 28f;
    }
}
