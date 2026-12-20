using UnityEngine;

namespace PawArena.Gameplay.Combat
{
    [CreateAssetMenu(menuName = "Paw Arena/Combat/Dash", fileName = "Dash")]
    public sealed class DashTuning : TravelAbilityTuning
    {
        public override CatCombatAbility Ability => CatCombatAbility.Dash;

        [Header("Pose (seconds and degrees)")]
        [Min(.001f)] public float BlendIn = 0.065f;
        [Min(0)] public float DriveStart = 0.05f;
        [Min(.001f)] public float DriveTime = 0.08f;
        public float Lean = 10f;
        public float LoadRoll = 7f;
        public float DriveRoll = -11f;
        public float Shoulder = -24f;
        public float Spread = 19f;
        public float Elbow = 24f;
        public float Knee = 38f;
        public float DriveKnee = 15f;
    }
}
