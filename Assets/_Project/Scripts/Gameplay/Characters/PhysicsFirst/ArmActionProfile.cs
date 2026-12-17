using System;
using UnityEngine;

namespace PawArena.Gameplay.Characters.PhysicsFirst
{
    /// <summary>Provisional SI-unit action/grip budgets, separate from per-instance state.</summary>
    [CreateAssetMenu(menuName = "Paw Arena/R06/Arm Action Profile")]
    public sealed class ArmActionProfile : ScriptableObject
    {
        [field: SerializeField] public string Version { get; private set; } = "experimental-arms-grip-02-NOT-ACCEPTED";
        [field: SerializeField, Min(.01f)] public float WindupSeconds { get; private set; } = .07f;
        [field: SerializeField, Min(.01f)] public float LoadingSeconds { get; private set; } = .13f;
        [field: SerializeField, Min(.01f)] public float FollowThroughSeconds { get; private set; } = .06f;
        [field: SerializeField, Min(.01f)] public float StrikeSeconds { get; private set; } = .11f;
        [field: SerializeField, Min(.01f)] public float RecoverySeconds { get; private set; } = .18f;
        [field: SerializeField, Min(.01f)] public float ComboResetSeconds { get; private set; } = .8f;
        [field: SerializeField, Range(0, 1), Tooltip("Fraction of recovery before the opposite hand may begin its windup.")]
        public float ComboHandoff { get; private set; } = .3f;
        [field: SerializeField, Min(.01f)] public float PunchTargetSpeed { get; private set; } = 6.5f;
        [field: SerializeField, Range(0, 20)] public float PunchTorsoYaw { get; private set; } = 9;
        [field: SerializeField, Range(0, 24), Tooltip("Forward chest pitch at full reach in degrees. Reduced while running.")]
        public float PunchLeanDegrees { get; private set; } = 6;
        [field: SerializeField, Range(0, .45f), Tooltip("Fraction of recovery spent reaching through an unblocked strike, without extending the hit window.")]
        public float PunchReachHold { get; private set; }
        [field: SerializeField, Range(0, 6)] public float PunchHipYaw { get; private set; } = 3;
        // Elbow flexion in degrees, measured from a straight arm.
        [field: SerializeField, Range(60, 110)] public float PunchWindupBend { get; private set; } = 98;
        [field: SerializeField, Range(1, 30)] public float PunchExtensionBend { get; private set; } = 12;
        [field: SerializeField, Range(35, 100)] public float PunchRecoveryBend { get; private set; } = 74;
        [field: SerializeField, Range(0, 23), Tooltip("Inward angle of each straight punch from the facing direction, in degrees.")]
        public float PunchInwardDegrees { get; private set; }
        [field: SerializeField, Range(0, 30), Tooltip("Maximum angle from facing when aiming at a nearby opponent.")]
        public float PunchAimDegrees { get; private set; } = 23;
        [field: SerializeField, Range(0, 1), Tooltip("Variation in elbow preparation and target height across consecutive punches.")]
        public float SwingVariation { get; private set; } = .85f;
        [field: SerializeField, Range(0, .45f), Tooltip("Fraction of recovery time added or removed between successive swings.")]
        public float RhythmVariation { get; private set; } = .36f;
        [field: SerializeField, Range(0, .5f), Tooltip("Outward bias of the elbow below the fist.")]
        public float PunchElbowOut { get; private set; } = .18f;
        // Components scale stiffness, damping and torque cap independently from the action muscle.
        [field: SerializeField] public PunchDrive WindupDrive { get; private set; } = new(new(.68f, .75f, .74f), new(.58f, .72f, .62f));
        [field: SerializeField] public PunchDrive LoadingDrive { get; private set; } = new(new(.8f, .88f, .8f), new(.78f, .88f, .8f));
        [field: SerializeField] public PunchDrive StrikeDrive { get; private set; } = new(new(1.3f, .78f, 1.35f), new(1, .74f, 1.1f));
        [field: SerializeField] public PunchDrive FollowDrive { get; private set; } = new(new(.34f, .64f, .38f), new(.35f, .62f, .35f));
        [field: SerializeField] public PunchDrive RecoveryDrive { get; private set; } = new(new(.26f, .58f, .3f), new(.25f, .55f, .3f));

        [Serializable]
        public struct PunchDrive
        {
            [Tooltip("Spring, damping and torque multipliers")] public Vector3 Shoulder, Elbow;
            public PunchDrive(Vector3 shoulder, Vector3 elbow) { Shoulder = shoulder; Elbow = elbow; }
            public void Validate()
            {
                Check(Shoulder);
                Check(Elbow);
                static void Check(Vector3 v)
                {
                    if (!CharacterRigProfile.Finite(v) || v.x is <= 0 or > 2 || v.y is <= 0 or > 2 || v.z is <= 0 or > 2)
                    { throw new InvalidOperationException("Punch drive scales must be finite and in (0,2]."); }
                }
            }
        }
        [field: SerializeField, Min(.01f)] public float StrengthRampSeconds { get; private set; } = .12f;
        [field: SerializeField, Min(.01f)] public float ReachMetres { get; private set; } = .62f;
        [field: SerializeField, Range(0, .35f), Tooltip("Outward reach per free hand from its shoulder, in metres.")]
        public float OpenHandSpread { get; private set; } = .18f;
        [field: SerializeField, Range(0, .25f), Tooltip("Distance from torso centre to each intended contact, in metres.")]
        public float GripHalfWidth { get; private set; } = .14f;
        [field: SerializeField, Range(0, 80), Tooltip("Elevation above horizontal when lifting with empty hands.")]
        public float FreeLiftDegrees { get; private set; } = 62;
        [field: SerializeField, Min(0), Tooltip("Wrist target above the shoulder line when carrying another character, in metres.")]
        public float CharacterLiftHeight { get; private set; } = .65f;
        [field: SerializeField, Min(0), Tooltip("Clearance in front of the shoulders for a two-hand carry, in metres.")]
        public float CharacterLiftForward { get; private set; } = .54f;
        [field: SerializeField, Min(.01f), Tooltip("Maximum wrist speed relative to the carrier, in metres per second.")]
        public float CharacterLiftSpeed { get; private set; } = 1.5f;
        [field: SerializeField, Min(0), Tooltip("Height added to the original grip when lifting a prop, in metres.")]
        public float LiftHeightMetres { get; private set; } = .32f;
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
        [field: SerializeField] public bool FollowUnliftedLoad { get; private set; }
        [field: SerializeField] public bool RequireCentralCharacterLift { get; private set; }
        [field: SerializeField, Min(0)] public float HandMuscleStiffness { get; private set; }
        [field: SerializeField, Min(0)] public float HandMuscleDamping { get; private set; }
        [field: SerializeField, Min(0)] public float HandMuscleForceCap { get; private set; }
        public void Validate()
        {
            foreach (var v in new[] { WindupSeconds, LoadingSeconds, StrikeSeconds, FollowThroughSeconds, RecoverySeconds, StrengthRampSeconds, ReachMetres,
                ComboResetSeconds, PunchTargetSpeed, HandTargetSpeed, LiftTargetSpeed, GripSpring, GripForceCap, GripBreakForce, GripBreakTorque, GripSeparation, GripBreakSeconds })
            { if (!float.IsFinite(v) || v <= 0) { throw new InvalidOperationException("Invalid positive action budget."); } }
            if (!float.IsFinite(CharacterLiftHeight + CharacterLiftForward + CharacterLiftSpeed) ||
                CharacterLiftHeight < 0 || CharacterLiftForward < 0 || CharacterLiftSpeed <= 0)
            { throw new InvalidOperationException("Invalid character lift target or speed."); }
            if (!float.IsFinite(OpenHandSpread + GripHalfWidth + FreeLiftDegrees) ||
                OpenHandSpread is < 0 or > .35f || GripHalfWidth is < 0 or > .25f || FreeLiftDegrees is < 0 or > 80)
            { throw new InvalidOperationException("Invalid grab spacing or free lift angle."); }
            if (!float.IsFinite(ComboHandoff) || ComboHandoff is < 0 or > 1)
            { throw new InvalidOperationException("Combo handoff must be a fraction of recovery."); }
            if (!float.IsFinite(PunchReachHold) || PunchReachHold is < 0 or > .45f)
            { throw new InvalidOperationException("Punch reach hold exceeds its range."); }
            if (PunchTorsoYaw > 20 || PunchHipYaw > 6 || !float.IsFinite(PunchLeanDegrees) || PunchLeanDegrees is < 0 or > 24)
            { throw new InvalidOperationException("Punch rotation exceeds its range."); }
            if (!float.IsFinite(PunchWindupBend + PunchExtensionBend + PunchRecoveryBend + PunchAimDegrees + PunchInwardDegrees) ||
                PunchWindupBend is < 60 or > 110 || PunchExtensionBend is < 1 or > 30 || PunchRecoveryBend is < 35 or > 100 ||
                PunchAimDegrees is < 0 or > 30 || PunchInwardDegrees is < 0 or > 23)
            { throw new InvalidOperationException("Punch bend or aim exceeds its range."); }
            foreach (var v in new[] { PunchTorsoYaw, PunchHipYaw, LiftHeightMetres, GripDamping, MinimumHitSpeed, HandMuscleStiffness, HandMuscleDamping, HandMuscleForceCap })
            { if (!float.IsFinite(v) || v < 0) { throw new InvalidOperationException("Invalid nonnegative action budget."); } }
            if (!float.IsFinite(SwingVariation + RhythmVariation + PunchElbowOut) || SwingVariation is < 0 or > 1 ||
                RhythmVariation is < 0 or > .45f || PunchElbowOut is < 0 or > .5f)
            { throw new InvalidOperationException("Invalid punch variation or elbow bias."); }
            WindupDrive.Validate(); LoadingDrive.Validate(); StrikeDrive.Validate(); FollowDrive.Validate(); RecoveryDrive.Validate();
            foreach (var muscle in new[] { Shoulder, Elbow, Wrist })
            { if (!float.IsFinite(muscle.Stiffness + muscle.Damping + muscle.TorqueCap) || muscle.Stiffness < 0 || muscle.Damping < 0 || muscle.TorqueCap <= 0) { throw new InvalidOperationException("Invalid action muscle."); } }
        }
    }
}
