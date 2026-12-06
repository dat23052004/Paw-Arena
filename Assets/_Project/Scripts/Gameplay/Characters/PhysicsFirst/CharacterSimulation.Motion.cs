using UnityEngine;

namespace PawArena.Gameplay.Characters.PhysicsFirst
{
    public sealed partial class CharacterSimulation
    {
        [Header("Explicitly experimental motion — not P02/P03 acceptance")]
        [SerializeField] private ExperimentalMotionProfile _motionProfile;
        [SerializeField] private bool _startMotionActive;
        private ProceduralMotion _motion;
        private readonly BodyInterruptionState _interruption = new();
        private MotionAnatomy _motionAnatomy;
        private readonly ExperimentalMotionProfile.Muscle[] _muscles = new ExperimentalMotionProfile.Muscle[15];
        private readonly MotionBodyState[] _motionBodies = new MotionBodyState[15];
        private readonly Quaternion[] _jointFrames = new Quaternion[14];
        private readonly Quaternion[] _slewedTargets = new Quaternion[14];
        private readonly ulong[] _footContactTick = new ulong[2];
        private readonly Vector3[] _footContactPoint = new Vector3[2];
        private readonly Vector3[] _footContactVelocity = new Vector3[2];
        private readonly bool[] _hasFootContact = new bool[2];
        private Vector2 _moveIntent;
        private bool _motionActive, _jumpPending;
        private float _activation;
        private double _jumpIssuedAt;
        public ProceduralMotion Motion => _motion;
        public BodyInterruptionState.Phase BodyCondition => _interruption.State;
        public void RequestStun(float seconds) { if (isActiveAndEnabled) { _interruption.RequestStun(seconds); } }
        public void RequestKnockout() { if (isActiveAndEnabled) { _interruption.RequestKnockout(); } }
        public bool MotionActive => _motion != null && _motionActive;
        public float MuscleActivation => _activation;
        public float MaximumTrackingError { get; private set; }
        public int EstimatedSaturatedMuscles { get; private set; }
        public uint ConsumedJumpEdges { get; private set; }
        public uint ExpiredJumpEdges { get; private set; }

        private void InitializeExperimentalMotion()
        {
            if (_motionProfile == null) { return; }
            _motion = new ProceduralMotion(_profile, _motionProfile);
            _motionAnatomy = new MotionAnatomy(_profile);
            for (var i = 1; i < 15; i++) { _muscles[i] = _motionProfile.ForBody(_profile.Bodies[i].Id); }
            for (var i = 0; i < 14; i++)
            { _jointFrames[i] = JointTargetMath.Frame(_joints[i].axis, _joints[i].secondaryAxis); }
            InitializeArms();
        }

        private void CaptureMotionBodies()
        {
            for (var i = 0; i < 15; i++)
            {
                var body = _bodies[i];
                _motionBodies[i] = new MotionBodyState { Position = body.position, Rotation = body.rotation,
                    Velocity = body.linearVelocity, AngularVelocity = body.angularVelocity, CenterOfMass = body.worldCenterOfMass };
            }
        }

        private void ResetExperimentalMotion()
        {
            if (_motion == null) { return; }
            ClearExperimentalMotion(); CaptureMotionBodies(); _motion.Reset(_motionBodies);
            _interruption.Reset();
            _motionActive = _startMotionActive;
            ConsumedJumpEdges = ExpiredJumpEdges = 0;
            for (var i = 0; i < 14; i++) { _slewedTargets[i] = Quaternion.identity; }
        }

        private void ClearExperimentalMotion()
        {
            ClearArms();
            _moveIntent = Vector2.zero; _jumpPending = false; _jumpIssuedAt = _activation = 0;
            _motionActive = false;
            for (var i = 0; i < 2; i++) { _hasFootContact[i] = false; _footContactTick[i] = 0; }
        }

        /// <summary>Input intent only. Physics writes remain within this coordinator's fixed step.</summary>
        public void SetMoveIntent(Vector2 movement)
        {
            if (float.IsFinite(movement.x) && float.IsFinite(movement.y)) { _moveIntent = Vector2.ClampMagnitude(movement, 1); }
        }

        /// <summary>Single bounded pending edge, consumed at most once; held key input must not call this repeatedly.</summary>
        public bool RequestJump()
        {
            if (!MotionActive || !isActiveAndEnabled || _jumpPending) { return false; }
            _jumpPending = true; _jumpIssuedAt = Time.realtimeSinceStartupAsDouble; return true;
        }

        public void SetMotionActive(bool active)
        {
            _motionActive = active && _motion != null && !PhysicsFaulted;
            _jumpPending = false;
            if (!active) { _activation = 0; }
        }

        /// <summary>Data-only callback from actual foot collisions, stamped with the simulation that produced it.</summary>
        public void RecordFootSupport(int side, Vector3 point, Vector3 normal, Vector3 velocity)
        {
            if (_motion == null || side < 0 || side > 1 || Vector3.Dot(normal, Vector3.up) < .65f ||
                !CharacterRigProfile.Finite(point) || !CharacterRigProfile.Finite(velocity)) { return; }
            _footContactTick[side] = PhysicsTick; _hasFootContact[side] = true;
            _footContactPoint[side] = point; _footContactVelocity[side] = velocity;
        }

        /// <summary>Value-only access to Unity's interpolated transform pose for presentation.</summary>
        public Pose GetPresentedBodyPose(int index) => new(_bodies[index].transform.position, _bodies[index].transform.rotation);
        public Pose GetPhysicalBodyPose(int index) => new(_bodies[index].position, _bodies[index].rotation);

        private void StepExperimentalMotion(float dt)
        {
            if (_motion == null) { return; }
            CaptureMotionBodies();
            _interruption.Tick(dt);
            var supportCount = 0; var supportVelocity = Vector3.zero; var supportCenter = Vector3.zero; var groundY = 0f;
            for (var side = 0; side < 2; side++)
            {
                if (!_hasFootContact[side] || PhysicsTick - _footContactTick[side] > 2) { continue; }
                supportCount++; supportVelocity += _footContactVelocity[side]; groundY += _footContactPoint[side].y;
                supportCenter += _footContactPoint[side];
            }
            if (supportCount > 0) { supportVelocity /= supportCount; groundY /= supportCount; supportCenter /= supportCount; }
            var jump = _jumpPending;
            if (jump)
            {
                if (Time.realtimeSinceStartupAsDouble - _jumpIssuedAt > .15) { jump = false; ExpiredJumpEdges++; }
                else { ConsumedJumpEdges++; }
                _jumpPending = false;
            }
            // External load reduces requested pace; it does not rewrite velocity or guarantee successful lifting.
            var bodyActive = _motionActive && _interruption.CanAct;
            _motion.Tick(_motionBodies, _moveIntent / (1 + HeldMass / 12), jump, supportCount > 0, supportVelocity, groundY, dt, bodyActive, supportCenter,
                ActiveGripCount == 0);
            var actuate = bodyActive && _motion.State != ProceduralMotion.MotionState.Falling;
            StepArms(dt, actuate);
            _activation = actuate ? Mathf.MoveTowards(_activation, 1, dt / _motionProfile.ActivationSeconds) : 0;
            MaximumTrackingError = 0; EstimatedSaturatedMuscles = 0;
            for (var i = 0; i < 14; i++)
            {
                var joint = _joints[i]; var bodyIndex = i + 1; var spec = _profile.Bodies[bodyIndex];
                var actual = Quaternion.Inverse(_bodies[spec.Parent].rotation) * _bodies[bodyIndex].rotation;
                if (!JointTargetMath.Finite(actual)) { _activation = 0; _motionActive = false; }
                _slewedTargets[i] = Quaternion.RotateTowards(_slewedTargets[i], _motion.DesiredRelative[bodyIndex], _motionProfile.TargetRadiansPerSecond * Mathf.Rad2Deg * dt);
                joint.targetRotation = JointTargetMath.ToTarget(_jointFrames[i], Quaternion.identity, _slewedTargets[i]);
                joint.targetAngularVelocity = Vector3.zero;
                var muscle = ArmMuscle(bodyIndex, _muscles[bodyIndex]);
                var strength = _activation * (_motionAnatomy.IsLeg[bodyIndex] && !_motion.Grounded ? .4f : 1);
                var drive = new JointDrive { positionSpring = muscle.Stiffness * strength, positionDamper = muscle.Damping * strength,
                    maximumForce = muscle.TorqueCap * strength, useAcceleration = false };
                joint.angularYZDrive = default;
                if (spec.Hinge) { joint.rotationDriveMode = RotationDriveMode.XYAndZ; joint.angularXDrive = drive; joint.slerpDrive = default; }
                else { joint.rotationDriveMode = RotationDriveMode.Slerp; joint.slerpDrive = drive; joint.angularXDrive = default; }
                var error = Quaternion.Angle(actual, _slewedTargets[i]);
                MaximumTrackingError = Mathf.Max(MaximumTrackingError, error);
                var estimate = muscle.Stiffness * error * Mathf.Deg2Rad + muscle.Damping * (_bodies[bodyIndex].angularVelocity - _bodies[spec.Parent].angularVelocity).magnitude;
                if (strength > 0 && estimate > muscle.TorqueCap) { EstimatedSaturatedMuscles++; }
            }
            if (!actuate || !_motionActive) { return; }
            _bodies[0].AddForce(_motion.MotorForce * _activation, ForceMode.Force);
            _bodies[0].AddTorque(_motion.BalanceTorque * (_activation * (1 + Mathf.Clamp01(HeldMass / 12))), ForceMode.Force);
            ApplyArmMuscles();
            if (_motionProfile.SwingFootForceCap > 0)
            {
                for (var side = 0; side < 2; side++)
                {
                    if (!_motion.IsFootSwing(side)) { continue; }
                    var foot = _bodies[_motionAnatomy.Foot[side]];
                    var error = _motion.FootTargets[side] - foot.position;
                    var force = Vector3.ClampMagnitude(error * _motionProfile.SwingFootStiffness -
                        (foot.linearVelocity - _motion.CenterVelocity) * _motionProfile.SwingFootDamping,
                        _motionProfile.SwingFootForceCap) * _activation;
                    // A finite internal muscle pair. Equal opposite reaction at the same point preserves
                    // total force and torque; this cannot hold the whole character up in free flight.
                    foot.AddForce(force, ForceMode.Force);
                    _bodies[0].AddForceAtPosition(-force, foot.worldCenterOfMass, ForceMode.Force);
                }
            }
            if (_motion.LaunchImpulse > 0)
            {
                // One total launch budget, distributed by real mass. No duplicate motor/leg impulse.
                for (var i = 0; i < 15; i++)
                { _bodies[i].AddForce(Vector3.up * (_motion.LaunchImpulse * _profile.Bodies[i].Mass / 12), ForceMode.Impulse); }
            }
        }
#if UNITY_EDITOR
        public void SetExperimentalMotionAuthoring(ExperimentalMotionProfile profile, bool startActive)
        { _motionProfile = profile; _startMotionActive = startActive; }
#endif
    }
}
