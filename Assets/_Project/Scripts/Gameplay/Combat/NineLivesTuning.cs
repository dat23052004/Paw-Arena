using UnityEngine;

namespace PawArena.Gameplay.Combat
{
    [CreateAssetMenu(menuName = "Paw Arena/Combat/NineLives", fileName = "NineLives")]
    public sealed class NineLivesTuning : PoseAbilityTuning
    {
        public override CatCombatAbility Ability => CatCombatAbility.NineLives;

        [Header("KO recovery")]
        [Tooltip("Ignored during cooldown-free lobby tests. A respawn does not restore this charge.")]
        public bool OncePerRound = true;
        [Min(.01f)] public float Health = 50f;
        [Min(0)] public float ImmunitySeconds = 0.6f;

        [Header("Pose (seconds and degrees)")]
        [Min(.001f)] public float BlendIn = 0.24f;
        public float Lean = 18f;
        public float Shoulder = 58f;
        public float Spread = 30f;
        public float Elbow = 24f;
        public float Knee = 48f;
    }
}
