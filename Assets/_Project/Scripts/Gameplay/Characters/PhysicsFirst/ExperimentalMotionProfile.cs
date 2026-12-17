using System;
using UnityEngine;

namespace PawArena.Gameplay.Characters.PhysicsFirst
{
    /// <summary>Provisional SI-unit tuning for the explicitly unaccepted motion sandbox. Shared data is immutable at runtime.</summary>
    [CreateAssetMenu(menuName = "Paw Arena/R06/Experimental Motion Profile")]
    public sealed class ExperimentalMotionProfile : ScriptableObject
    {
        [Serializable]
        public struct Muscle
        {
            [field: SerializeField] public float Stiffness { get; private set; }
            [field: SerializeField] public float Damping { get; private set; }
            [field: SerializeField] public float TorqueCap { get; private set; }
            public Muscle(float stiffness, float damping, float torqueCap)
            { Stiffness = stiffness; Damping = damping; TorqueCap = torqueCap; }
        }

        [SerializeField] private string _version = "EXPERIMENTAL-motion06-loaded-posture-NOT-ACCEPTED";
        [SerializeField] private Muscle _torso = new(400, 16, 35);
        [SerializeField] private Muscle _head = new(80, 4, 10);
        [SerializeField] private Muscle _hip = new(720, 16, 60);
        [SerializeField] private Muscle _knee = new(480, 10, 40);
        [SerializeField] private Muscle _ankle = new(400, 10, 35);
        [Tooltip("Fraction of shin pitch and roll speed offset by the ankle drive while grounded. Zero leaves relative damping unchanged.")]
        [SerializeField, Range(0, 1)] private float _ankleShinCompensation;
        [SerializeField] private Muscle _relaxedArm = new(1.5f, .3f, 3);
        [SerializeField, Min(.01f)] private float _activationSeconds = .6f;
        [SerializeField, Min(.01f)] private float _targetRadiansPerSecond = 5;
        [Tooltip("Full input speed in m/s before combat and load modifiers.")]
        [SerializeField, Min(0)] private float _maxSpeed = .8f;
        [Tooltip("Velocity error response time in seconds. Continuous gait ramps the target with Move Acceleration first.")]
        [SerializeField, Min(.01f)] private float _responseSeconds = .55f;
        [Tooltip("Maximum total horizontal force on the ground, in newtons. This also limits acceleration.")]
        [SerializeField, Min(0)] private float _motorForce = 45;
        [Tooltip("Share of the planar drive split by body mass. The remainder acts at the pelvis. Total force is unchanged.")]
        [SerializeField, Range(0, 1)] private float _distributedDrive;
        [SerializeField, Min(0)] private float _motorIntegralGain;
        [SerializeField, Min(0)] private float _supportCenterStiffness = 120;
        [SerializeField, Min(0)] private float _airForce = 5;
        [SerializeField, Range(0, 1)] private float _airBalanceFraction = .05f;
        [Tooltip("Fraction of the grounded leg spring, damping and torque budget retained in flight.")]
        [SerializeField, Range(0, 1)] private float _airLegStrength = .4f;
        [Tooltip("Fraction of the grounded heading torque retained in flight.")]
        [SerializeField, Range(0, 1)] private float _airYawBalanceFraction = .1f;
        [Tooltip("Keep the calibrated standing leg shape and level soles during flight instead of switching to the legacy tuck pose.")]
        [SerializeField] private bool _useStableAirPose;
        [Tooltip("Maximum requested heading change in flight, radians per second.")]
        [SerializeField, Min(0)] private float _airTurnRadiansPerSecond = 2;
        [SerializeField, Min(0)] private float _structuralAbortDistance;
        [SerializeField, Min(0)] private float _uprightStiffness = 180;
        [SerializeField, Min(0)] private float _uprightDamping = 25;
        [SerializeField, Min(0)] private float _uprightTorque = 70;
        [SerializeField, Min(0)] private float _turnTorque = 15;
        [SerializeField, Min(0)] private float _headingStiffness = 25;
        [SerializeField, Min(0)] private float _headingDamping = 6;
        [Tooltip("Maximum requested heading change on the ground, radians per second.")]
        [SerializeField, Min(.01f)] private float _groundTurnRadiansPerSecond = 2;
        [SerializeField, Min(.01f)] private float _cadence = 2.2f;
        [Tooltip("Cycles per second for sideways travel in camera-relative continuous gait. Zero uses the normal cadence.")]
        [SerializeField, Min(0)] private float _strafeCadence;
        [SerializeField, Min(0)] private float _stepLength = .18f;
        [SerializeField, Min(0)] private float _footClearance = .07f;
        [Header("Continuous locomotion")]
        [Tooltip("Smooth input velocity independently of body turning, retain gait through brief contact gaps, and soften foot touchdown.")]
        [SerializeField] private bool _useContinuousGait;
        [SerializeField, Range(0, .08f)] private float _supportGraceSeconds = .05f;
        [Tooltip("Acceleration and release braking in m/s². Reverse Acceleration overrides this for backward travel.")]
        [SerializeField, Min(.01f)] private float _moveAcceleration = 6;
        [Tooltip("Fraction of each continuous gait cycle spent swinging one foot. Smaller values make a quicker step with longer planted support.")]
        [SerializeField, Range(.25f, .5f)] private float _swingPhaseFraction = .4f;
        [Tooltip("Move the peak of swing clearance earlier, leaving more time to lower the paw.")]
        [SerializeField, Range(0, .4f)] private float _earlyFootLift;
        [Tooltip("Additional swing clearance in metres when gathering the feet during lateral travel. Also applies during jump preparation.")]
        [SerializeField, Range(0, .06f)] private float _lateralGatherLift;
        [Tooltip("Base swing height retained at a slow walk. Blends to full height at running speed.")]
        [SerializeField, Range(.4f, 1)] private float _slowWalkLiftFraction = 1;
        [Tooltip("Fraction of a mid-step velocity change applied to the landing point. Fades out as the paw touches down.")]
        [SerializeField, Range(0, 1)] private float _swingSteering;
        [Tooltip("Shorten the reach behind the hip when backpedalling. Blends out towards sideways travel.")]
        [SerializeField, Range(0, .4f)] private float _backwardReachReduction;
        [Tooltip("After flight, start a full step with the trailing foot instead of resuming a partial swing.")]
        [SerializeField] private bool _restartStrideOnLanding;
        [Tooltip("Relaxed shoulder swing in degrees per metre of separation between the moving feet.")]
        [SerializeField, Range(0, 90)] private float _armFollowStride;
        [Tooltip("Maximum outward shoulder swing in degrees when changing travel direction.")]
        [SerializeField, Range(0, 20)] private float _turnArmSwing;
        [Tooltip("Fraction of the next foot's predicted reach removed while changing direction.")]
        [SerializeField, Range(0, .4f)] private float _turnStepShortening;
        [Tooltip("Extra roll support and relaxed-arm damping during grounded changes in lateral travel.")]
        [SerializeField, Range(0, 4)] private float _turnSupport;
        [Header("Standing pose (optional; physical joint targets only)")]
        [SerializeField] private bool _useStandingPose;
        [Tooltip("Geometric knee bend at rest, in degrees. Existing joint limits still apply.")]
        [SerializeField, Range(5, 30)] private float _standingKneeDegrees = 10;
        [Tooltip("Slow alternating knee flexion while resting, in degrees. Zero keeps a fixed stance.")]
        [SerializeField, Range(0, 6)] private float _restWeightShiftDegrees;
        [Tooltip("Metres subtracted from the reference standing height during locomotion, or when Standing Pose is off.")]
        [SerializeField, Min(0)] private float _stanceHeightReduction = .015f;
        [Tooltip("Keep each sole level through the measured shin during locomotion as well as standing.")]
        [SerializeField] private bool _levelMovingSoles;
        [Header("Jump preparation")]
        [Tooltip("Supported crouch before launch; zero preserves immediate legacy jumps.")]
        [SerializeField, Range(0, .5f)] private float _jumpCrouchSeconds;
        [SerializeField, Range(5, 85)] private float _jumpCrouchKneeDegrees = 55;
        [Tooltip("Horizontal braking response during preparation; zero uses the normal movement response. Force remains capped by Motor Force.")]
        [SerializeField, Min(0)] private float _jumpBrakingResponseSeconds;
        [Tooltip("Keep requested movement during crouch and landing. Continuous gait can keep stepping while compressing for a running jump.")]
        [SerializeField] private bool _preserveJumpMovement;
        [Tooltip("Shallower compression at full running speed; standing jumps retain Jump Crouch Knee Degrees.")]
        [SerializeField, Range(5, 85)] private float _runningJumpCrouchKneeDegrees = 40;
        [Tooltip("Predict landing foot placement from planar velocity when Preserve Jump Movement is enabled.")]
        [SerializeField, Range(0, .1f)] private float _airFootLeadSeconds = .04f;
        [SerializeField, Range(5, 60)] private float _movingAirKneeDegrees = 25;
        [Tooltip("Fraction of ascent spent extending the knees before tucking. Zero uses the normal airborne pose immediately.")]
        [SerializeField, Range(0, .5f)] private float _jumpExtensionFraction;
        [Tooltip("Extra knee bend near the apex of an intentional jump. Fades before landing.")]
        [SerializeField, Range(0, 35)] private float _jumpTuckDegrees;
        [Tooltip("Blend locomotion back in after landing. Zero preserves immediate legacy gait resumption.")]
        [SerializeField, Range(0, .5f)] private float _landingGaitSeconds;
        [SerializeField, Min(0)] private float _takeoffSpeed = 2.6f;
        [SerializeField, Min(0)] private float _jumpImpulseCap = 36;
        [SerializeField, Range(10, 85)] private float _fallAngle = 60;
        [Tooltip("Enable recovery on solid ground. Players press Jump to stand. Bots recover automatically.")]
        [SerializeField] private bool _autoStand;
        [Tooltip("Seconds per smoothing pass for visible leg poses across motion states. Zero follows the interpolated rigidbodies directly.")]
        [SerializeField, Range(0, .04f)] private float _legSmoothingSeconds;
        [Tooltip("Time constant for physical leg targets through stride and posture changes.")]
        [SerializeField, Range(0, .04f)] private float _strideDriveSeconds;
        [Tooltip("Additional knee damping blended in at full running speed.")]
        [SerializeField, Range(0, 80)] private float _runningKneeDamping;
        [Tooltip("Blend the nominal paw tracks from the splayed bind pose toward the hip centres.")]
        [SerializeField, Range(0, 1)] private float _legAlignment;
        [Tooltip("Acceleration into a backpedal in m/s². Zero uses Move Acceleration.")]
        [SerializeField, Min(0)] private float _reverseAcceleration;
        [Tooltip("Ground acceleration in m/s² when steering across or against existing travel. Zero keeps the normal acceleration.")]
        [SerializeField, Min(0)] private float _directionChangeAcceleration;
        [Tooltip("Extra clearance while moving sideways with narrower paw tracks.")]
        [SerializeField, Range(0, .05f)] private float _strafeLift;
        [Tooltip("Integral gain against fore/aft drift on a sidestep, in addition to Motor Integral Gain.")]
        [SerializeField, Min(0)] private float _strafeDriftGain;
        [Tooltip("Maximum backward torso lean in degrees at full speed.")]
        [SerializeField, Range(0, 3)] private float _backpedalLean = 3;
        [Header("Optional finite swing-leg muscle for playable recovery")]
        [SerializeField, Min(0)] private float _swingFootStiffness;
        [SerializeField, Min(0)] private float _swingFootDamping;
        [SerializeField, Min(0)] private float _swingFootForceCap;
        [Tooltip("Track the swing trajectory velocity as well as its position. Zero retains COM-relative damping.")]
        [SerializeField, Range(0, 1)] private float _swingFootVelocityTracking;
        [Header("World-referenced torso and head targets")]
        [SerializeField] private bool _worldPosture;
        public bool WorldPosture => _worldPosture;
        [Tooltip("Pelvis lean toward travel at full speed, in degrees. Heading remains camera-relative.")]
        [SerializeField, Range(0, 5)] private float _travelLean;
        [Tooltip("Shoulder turn into a strafe in degrees, independent of the player's aim.")]
        [SerializeField, Range(0, 20)] private float _strafeTorsoYaw;
        [Tooltip("Time in seconds for the hips and shoulders to follow a change of travel.")]
        [SerializeField, Range(.02f, .25f)] private float _postureResponse = .09f;
        public float TravelLean => _travelLean;
        public float StrafeTorsoYaw => _strafeTorsoYaw;
        public float PostureResponse => _postureResponse;
        [Tooltip("Use the supporting knee to absorb vertical motion relative to the floor, in seconds.")]
        [SerializeField, Range(0, .1f)] private float _stanceDampingSeconds;
        public float StanceDampingSeconds => _stanceDampingSeconds;
        [SerializeField, Min(0)] private float _actionTorsoTorqueCap;
        [SerializeField, Min(0)] private float _passiveJointDamping;
        [SerializeField, Min(0)] private float _passiveJointTorqueCap;
        public float ActionTorsoTorqueCap => _actionTorsoTorqueCap;
        public float PassiveJointDamping => _passiveJointDamping;
        public float PassiveJointTorqueCap => _passiveJointTorqueCap;
        public float SwingFootStiffness => _swingFootStiffness;
        public float SwingFootDamping => _swingFootDamping;
        public float SwingFootForceCap => _swingFootForceCap;
        public float SwingFootVelocityTracking => _swingFootVelocityTracking;
        public string Version => _version;
        public float ActivationSeconds => _activationSeconds;
        public float TargetRadiansPerSecond => _targetRadiansPerSecond;
        public float MaxSpeed => _maxSpeed;
        public float ResponseSeconds => _responseSeconds;
        public float MotorForce => _motorForce;
        public float DistributedDrive => _distributedDrive;
        public float MotorIntegralGain => _motorIntegralGain;
        public float SupportCenterStiffness => _supportCenterStiffness;
        public float AirForce => _airForce;
        public float AirBalanceFraction => _airBalanceFraction;
        public float AirLegStrength => _airLegStrength;
        public float AirYawBalanceFraction => _airYawBalanceFraction;
        public bool UseStableAirPose => _useStableAirPose;
        public float AirTurnRadiansPerSecond => _airTurnRadiansPerSecond;
        public float StructuralAbortDistance => _structuralAbortDistance;
        public float UprightStiffness => _uprightStiffness;
        public float UprightDamping => _uprightDamping;
        public float UprightTorque => _uprightTorque;
        public float TurnTorque => _turnTorque;
        public float HeadingStiffness => _headingStiffness;
        public float HeadingDamping => _headingDamping;
        public float GroundTurnRadiansPerSecond => _groundTurnRadiansPerSecond;
        public float Cadence => _cadence;
        public float GetTravelCadence(float lateralFraction) =>
            _strafeCadence > 0 ? Mathf.Lerp(_cadence, _strafeCadence, lateralFraction) : _cadence;
        public float StepLength => _stepLength;
        public float FootClearance => _footClearance;
        public bool UseContinuousGait => _useContinuousGait;
        public float SupportGraceSeconds => _supportGraceSeconds;
        public float MoveAcceleration => _moveAcceleration;
        public float SwingPhaseFraction => _useContinuousGait ? _swingPhaseFraction : .4f;
        public float EarlyFootLift => _earlyFootLift;
        public float LateralGatherLift => _lateralGatherLift;
        public float SlowWalkLiftFraction => _slowWalkLiftFraction;
        public float SwingSteering => _swingSteering;
        public float BackwardReachReduction => _backwardReachReduction;
        public bool RestartStrideOnLanding => _restartStrideOnLanding;
        public float ArmFollowStride => _armFollowStride;
        public float TurnArmSwing => _turnArmSwing;
        public float TurnStepShortening => _turnStepShortening;
        public float TurnSupport => _turnSupport;
        public bool UseStandingPose => _useStandingPose;
        public float StandingKneeDegrees => _standingKneeDegrees;
        public float RestWeightShiftDegrees => _restWeightShiftDegrees;
        public float StanceHeightReduction => _stanceHeightReduction;
        public bool LevelMovingSoles => _levelMovingSoles;
        public float JumpCrouchSeconds => _jumpCrouchSeconds;
        public float JumpCrouchKneeDegrees => _jumpCrouchKneeDegrees;
        public float JumpBrakingResponseSeconds => _jumpBrakingResponseSeconds;
        public bool PreserveJumpMovement => _preserveJumpMovement;
        public float RunningJumpCrouchKneeDegrees => _runningJumpCrouchKneeDegrees;
        public float AirFootLeadSeconds => _airFootLeadSeconds;
        public float MovingAirKneeDegrees => _movingAirKneeDegrees;
        public float JumpExtensionFraction => _jumpExtensionFraction;
        public float JumpTuckDegrees => _jumpTuckDegrees;
        public float LandingGaitSeconds => _landingGaitSeconds;
        public float TakeoffSpeed => _takeoffSpeed;
        public float JumpImpulseCap => _jumpImpulseCap;
        public float FallAngle => _fallAngle;
        public bool AutoStand => _autoStand;
        public float LegSmoothingSeconds => _legSmoothingSeconds;
        public float StrideDriveSeconds => _strideDriveSeconds;
        public float AnkleShinCompensation => _ankleShinCompensation;
        public float RunningKneeDamping => _runningKneeDamping;
        public float LegAlignment => _legAlignment;
        public float ReverseAcceleration => _reverseAcceleration;
        public float DirectionChangeAcceleration => _directionChangeAcceleration;
        public float StrafeLift => _strafeLift;
        public float StrafeDriftGain => _strafeDriftGain;
        public float BackpedalLean => _backpedalLean;

        public Muscle ForBody(string id)
        {
            if (id == "UpperTorso") { return _torso; }
            if (id == "Head") { return _head; }
            if (id.EndsWith("UpperLeg", StringComparison.Ordinal)) { return _hip; }
            if (id.EndsWith("LowerLeg", StringComparison.Ordinal)) { return _knee; }
            if (id.EndsWith("Foot", StringComparison.Ordinal)) { return _ankle; }
            if (id.EndsWith("Arm", StringComparison.Ordinal) || id.EndsWith("Hand", StringComparison.Ordinal)) { return _relaxedArm; }
            throw new ArgumentException("Unknown driven body: " + id);
        }

        public void Validate()
        {
            foreach (var m in new[] { _torso, _head, _hip, _knee, _ankle, _relaxedArm })
            {
                if (!float.IsFinite(m.Stiffness + m.Damping + m.TorqueCap) || m.Stiffness < 0 || m.Damping < 0 || m.TorqueCap <= 0)
                { throw new InvalidOperationException("Invalid finite muscle budget."); }
            }
            var values = new[] { _activationSeconds, _targetRadiansPerSecond, _maxSpeed, _responseSeconds, _motorForce,
                _airForce, _uprightStiffness, _uprightDamping, _uprightTorque, _turnTorque, _cadence, _strafeCadence, _stepLength,
                _footClearance, _takeoffSpeed, _jumpImpulseCap, _fallAngle, _supportCenterStiffness,
                _swingFootStiffness, _swingFootDamping, _swingFootForceCap, _motorIntegralGain, _airBalanceFraction, _structuralAbortDistance,
                _actionTorsoTorqueCap, _passiveJointDamping, _passiveJointTorqueCap, _standingKneeDegrees, _stanceHeightReduction,
                _airLegStrength, _airYawBalanceFraction, _airTurnRadiansPerSecond, _jumpCrouchSeconds, _jumpCrouchKneeDegrees,
                _groundTurnRadiansPerSecond, _headingStiffness, _headingDamping, _jumpBrakingResponseSeconds, _landingGaitSeconds, _swingFootVelocityTracking, _supportGraceSeconds, _moveAcceleration };
            foreach (var value in values)
            { if (!float.IsFinite(value) || value < 0) { throw new InvalidOperationException("Invalid motion tuning."); } }
            if (_activationSeconds <= 0 || _targetRadiansPerSecond <= 0 || _responseSeconds <= 0 || _cadence <= 0 || _groundTurnRadiansPerSecond <= 0)
            { throw new InvalidOperationException("Motion time constants must be positive."); }
            if (!float.IsFinite(_distributedDrive) || _distributedDrive < 0 || _distributedDrive > 1)
            { throw new InvalidOperationException("Distributed drive must be between 0 and 1."); }
            if (_airBalanceFraction > 1) { throw new InvalidOperationException("Air balance cannot exceed the grounded torque budget."); }
            if (_airLegStrength > 1 || _airYawBalanceFraction > 1)
            { throw new InvalidOperationException("Air muscle and heading fractions must be between zero and one."); }
            if (_standingKneeDegrees < 5 || _standingKneeDegrees > 30)
            { throw new InvalidOperationException("Standing knee bend must be between 5 and 30 degrees."); }
            if (!float.IsFinite(_restWeightShiftDegrees) || _restWeightShiftDegrees < 0 || _restWeightShiftDegrees > 6)
            { throw new InvalidOperationException("Resting knee shift must be between 0 and 6 degrees."); }
            if (_jumpCrouchSeconds > .5f || _jumpCrouchKneeDegrees < 5 || _jumpCrouchKneeDegrees > 85)
            { throw new InvalidOperationException("Invalid jump preparation duration or knee bend."); }
            if (_landingGaitSeconds > .5f) { throw new InvalidOperationException("Landing gait blend must not exceed half a second."); }
            if (_swingFootVelocityTracking > 1) { throw new InvalidOperationException("Swing velocity tracking must be between zero and one."); }
            if (_supportGraceSeconds > .08f) { throw new InvalidOperationException("Support grace must not exceed 80 milliseconds."); }
            if (!float.IsFinite(_airFootLeadSeconds) || _airFootLeadSeconds < 0 || _airFootLeadSeconds > .1f ||
                !float.IsFinite(_jumpExtensionFraction) || _jumpExtensionFraction < 0 || _jumpExtensionFraction > .5f ||
                !float.IsFinite(_jumpTuckDegrees) || _jumpTuckDegrees < 0 || _jumpTuckDegrees > 35 ||
                !float.IsFinite(_movingAirKneeDegrees) || _movingAirKneeDegrees < 5 || _movingAirKneeDegrees > 60)
            { throw new InvalidOperationException("Invalid moving-jump landing pose."); }
            if (!float.IsFinite(_runningJumpCrouchKneeDegrees) || _runningJumpCrouchKneeDegrees < 5 || _runningJumpCrouchKneeDegrees > 85)
            { throw new InvalidOperationException("Invalid running-jump compression."); }
            if (_moveAcceleration <= 0) { throw new InvalidOperationException("Move acceleration must be positive."); }
            if (!float.IsFinite(_travelLean) || _travelLean < 0 || _travelLean > 5 ||
                !float.IsFinite(_strafeTorsoYaw) || _strafeTorsoYaw < 0 || _strafeTorsoYaw > 20 ||
                !float.IsFinite(_postureResponse) || _postureResponse < .02f || _postureResponse > .25f ||
                !float.IsFinite(_stanceDampingSeconds) || _stanceDampingSeconds < 0 || _stanceDampingSeconds > .1f)
            { throw new InvalidOperationException("Invalid travel posture settings."); }
            if (!float.IsFinite(_slowWalkLiftFraction) || _slowWalkLiftFraction < .4f || _slowWalkLiftFraction > 1 ||
                !float.IsFinite(_turnArmSwing) || _turnArmSwing < 0 || _turnArmSwing > 20 ||
                !float.IsFinite(_turnStepShortening) || _turnStepShortening < 0 || _turnStepShortening > .4f ||
                !float.IsFinite(_turnSupport) || _turnSupport < 0 || _turnSupport > 4 ||
                !float.IsFinite(_legSmoothingSeconds) || _legSmoothingSeconds < 0 || _legSmoothingSeconds > .04f ||
                !float.IsFinite(_strideDriveSeconds) || _strideDriveSeconds < 0 || _strideDriveSeconds > .04f ||
                !float.IsFinite(_ankleShinCompensation) || _ankleShinCompensation < 0 || _ankleShinCompensation > 1 ||
                !float.IsFinite(_legAlignment) || _legAlignment < 0 || _legAlignment > 1 ||
                !float.IsFinite(_strafeDriftGain) || _strafeDriftGain < 0 ||
                !float.IsFinite(_strafeLift) || _strafeLift < 0 || _strafeLift > .05f ||
                !float.IsFinite(_backpedalLean) || _backpedalLean < 0 || _backpedalLean > 3 ||
                !float.IsFinite(_reverseAcceleration) || _reverseAcceleration < 0 ||
                !float.IsFinite(_directionChangeAcceleration) || _directionChangeAcceleration < 0 ||
                !float.IsFinite(_runningKneeDamping) || _runningKneeDamping < 0 || _runningKneeDamping > 80 ||
                !float.IsFinite(_lateralGatherLift) || _lateralGatherLift < 0 || _lateralGatherLift > .06f ||
                !float.IsFinite(_backwardReachReduction) || _backwardReachReduction < 0 || _backwardReachReduction > .4f ||
                !float.IsFinite(_swingSteering) || _swingSteering < 0 || _swingSteering > 1 ||
                !float.IsFinite(_earlyFootLift) || _earlyFootLift < 0 || _earlyFootLift > .4f ||
                !float.IsFinite(_armFollowStride) || _armFollowStride < 0 || _armFollowStride > 90)
            { throw new InvalidOperationException("Invalid foot lift timing or relaxed shoulder swing."); }
            if (!float.IsFinite(_swingPhaseFraction) || _swingPhaseFraction < .25f || _swingPhaseFraction > .5f)
            { throw new InvalidOperationException("Swing phase fraction must be between 0.25 and 0.5."); }
            if (_jumpCrouchSeconds > 0 && (!_useStandingPose || _jumpCrouchKneeDegrees < _standingKneeDegrees))
            { throw new InvalidOperationException("Jump preparation requires standing pose and a deeper knee bend."); }
        }
    }
}
