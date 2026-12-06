using System;
using UnityEngine;

namespace PawArena.Gameplay.Characters.PhysicsFirst
{
    /// <summary>Provisional SI-unit action/grip budgets, separate from per-instance state.</summary>
    [CreateAssetMenu(menuName = "Paw Arena/R06/Arm Action Profile")]
    public sealed class ArmActionProfile : ScriptableObject
    {
        [field: SerializeField] public string Version { get; private set; } = "experimental-arms-grip-02-NOT-ACCEPTED";
        [field: SerializeField, Min(.01f)] public float WindupSeconds { get; private set; } = .12f;
        [field: SerializeField, Min(.01f)] public float StrikeSeconds { get; private set; } = .18f;
        [field: SerializeField, Min(.01f)] public float RecoverySeconds { get; private set; } = .25f;
        [field: SerializeField, Min(.01f)] public float StrengthRampSeconds { get; private set; } = .12f;
        [field: SerializeField, Min(.01f)] public float ReachMetres { get; private set; } = .62f;
        [field: SerializeField, Min(0)] public float LiftHeightMetres { get; private set; } = .32f;
        [field: SerializeField, Min(.01f)] public float HandTargetSpeed { get; private set; } = 3.5f;
        [field: SerializeField, Min(.01f)] public float LiftTargetSpeed { get; private set; } = .4f;
        [field: SerializeField] public ExperimentalMotionProfile.Muscle Shoulder { get; private set; } = new(240, 10, 25);
        [field: SerializeField] public ExperimentalMotionProfile.Muscle Elbow { get; private set; } = new(180, 6, 18);
        [field: SerializeField] public ExperimentalMotionProfile.Muscle Wrist { get; private set; } = new(32, 2, 4);
        [field: SerializeField, Min(1)] public float GripSpring { get; private set; } = 1200;
        [field: SerializeField, Min(0)] public float GripDamping { get; private set; } = 45;
        [field: SerializeField, Min(1)] public float GripForceCap { get; private set; } = 90;
        [field: SerializeField, Min(1)] public float GripBreakForce { get; private set; } = 140;
        [field: SerializeField, Min(1)] public float GripBreakTorque { get; private set; } = 15;
        [field: SerializeField, Min(.001f)] public float GripSeparation { get; private set; } = .06f;
        [field: SerializeField, Min(.01f)] public float GripBreakSeconds { get; private set; } = .12f;
        [field: SerializeField, Min(0)] public float MinimumHitSpeed { get; private set; } = .35f;
        [field: SerializeField] public bool CharacterReachAssist { get; private set; }
        [field: SerializeField, Min(0)] public float HandMuscleStiffness { get; private set; }
        [field: SerializeField, Min(0)] public float HandMuscleDamping { get; private set; }
        [field: SerializeField, Min(0)] public float HandMuscleForceCap { get; private set; }
        public void Validate()
        {
            foreach (var v in new[] { WindupSeconds, StrikeSeconds, RecoverySeconds, StrengthRampSeconds, ReachMetres,
                HandTargetSpeed, LiftTargetSpeed, GripSpring, GripForceCap, GripBreakForce, GripBreakTorque, GripSeparation, GripBreakSeconds })
            { if (!float.IsFinite(v) || v <= 0) { throw new InvalidOperationException("Invalid positive action budget."); } }
            foreach (var v in new[] { LiftHeightMetres, GripDamping, MinimumHitSpeed, HandMuscleStiffness, HandMuscleDamping, HandMuscleForceCap })
            { if (!float.IsFinite(v) || v < 0) { throw new InvalidOperationException("Invalid nonnegative action budget."); } }
            foreach (var muscle in new[] { Shoulder, Elbow, Wrist })
            { if (!float.IsFinite(muscle.Stiffness + muscle.Damping + muscle.TorqueCap) || muscle.Stiffness < 0 || muscle.Damping < 0 || muscle.TorqueCap <= 0) { throw new InvalidOperationException("Invalid action muscle."); } }
        }
    }
}
