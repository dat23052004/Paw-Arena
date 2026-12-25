using PawArena.Gameplay.Combat;
using UnityEngine;
using UnityEngine.SceneManagement;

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
        private readonly Vector3[] _footNormals = { Vector3.up, Vector3.up };
        internal CatCosmetics SocialPresentation => _combatant != null ? _combatant.Cosmetics : null;
        private readonly Vector3[] _footContactPoint = new Vector3[2];
        private readonly Vector3[] _footContactVelocity = new Vector3[2];
        private readonly bool[] _hasFootContact = new bool[2];
        private readonly RaycastHit[] _recoveryHits = new RaycastHit[16];
        private float _speedScale = 1, _traction = 1;
        private bool _travelControlled = true;
        internal void SetTravelModifiers(float speed, float traction, bool controlled)
        { _speedScale = speed; _traction = traction; _travelControlled = controlled; }

        internal void ApplyVelocityChange(Vector3 delta)
        {
            if (!CharacterRigProfile.Finite(delta)) { return; }
            foreach (var body in _bodies) { body.linearVelocity += delta; }
            _motion.YieldToImpact();
        }

        private Vector2 _moveIntent;
        private Vector3 _facingIntent;
        private bool _motionActive, _jumpPending;
        private float _activation, _runDampingBlend;
        private double _jumpIssuedAt;
        internal float MaxSpeed => _motionProfile.MaxSpeed;
        internal Rigidbody Pelvis => _bodies[0];
        internal void SetCombatKnockout(bool value)
        {
            if (value) { RequestKnockout(); }
            else if (!PhysicsFaulted) { _interruption.Reset(); }
        }

        public ProceduralMotion Motion => _motion;
        internal float LegSmoothingSeconds => _motionProfile != null ? _motionProfile.LegSmoothingSeconds : 0;
        internal bool IsLegBody(int index) => _motionAnatomy.IsLeg[index];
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
            SetTravelModifiers(1, 1, true);
            _motionActive = _startMotionActive;
            ConsumedJumpEdges = ExpiredJumpEdges = 0;
            for (var i = 0; i < 14; i++) { _slewedTargets[i] = Quaternion.identity; }
        }

        private void ClearExperimentalMotion()
        {
            ClearArms();
            _moveIntent = Vector2.zero; _jumpPending = false; _jumpIssuedAt = _activation = 0;
            _runDampingBlend = 0;
            _facingIntent = Vector3.zero;
            _motionActive = false;
            for (var i = 0; i < 2; i++) { _hasFootContact[i] = false; _footContactTick[i] = 0; }
        }

        /// <summary>Input intent only. Physics writes remain within this coordinator's fixed step.</summary>
        public void SetMoveIntent(Vector2 movement)
        {
            if (float.IsFinite(movement.x) && float.IsFinite(movement.y)) { _moveIntent = Vector2.ClampMagnitude(movement, 1); }
        }

        /// <summary>Requests planar facing independently of travel. Zero restores movement-led facing.</summary>
        public void SetFacingIntent(Vector3 forward)
        {
            if (!CharacterRigProfile.Finite(forward)) { return; }
            _facingIntent = Vector3.ProjectOnPlane(forward, Vector3.up).normalized;
        }

        /// <summary>Single bounded pending edge, consumed at most once; held key input must not call this repeatedly.</summary>
        public bool RequestJump()
        {
            if (!MotionActive || !isActiveAndEnabled || _jumpPending) { return false; }
            _jumpPending = true; _jumpIssuedAt = Time.realtimeSinceStartupAsDouble; return true;
        }

        internal void CancelTakeoff()
        {
            _jumpPending = false;
            _motion?.CancelTakeoff();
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
            _footNormals[side] = normal;
            _footContactPoint[side] = point; _footContactVelocity[side] = velocity;
        }

        internal bool TryGetFootContact(int side, out Vector3 point)
        {
            point = _footContactPoint[side];
            return _hasFootContact[side] && PhysicsTick - _footContactTick[side] <= 1;
        }

        // Combat needs fresh contact, even when locomotion still allows a short
        // grace period after stepping off a ledge.
        internal bool TryGetFootContact(out Vector3 point)
        {
            point = Vector3.zero;
            var count = 0;
            for (var side = 0; side < 2; side++)
            {
                if (!_hasFootContact[side] || PhysicsTick - _footContactTick[side] > 1) { continue; }
                point += _footContactPoint[side];
                count++;
            }
            if (count == 2) { point *= .5f; }
            return count > 0;
        }

        /// <summary>Value-only access to Unity's interpolated transform pose for presentation.</summary>
        public Pose GetPresentedBodyPose(int index) => new(_bodies[index].transform.position, _bodies[index].transform.rotation);
        public Pose GetPhysicalBodyPose(int index) => new(_bodies[index].position, _bodies[index].rotation);

        // A prone character can rest on its chest or back with neither paw on the ground.
        internal bool HasRecoveryFloor()
        {
            if (_incomingGripHolders.Count > 0) { return false; }
            var scene = gameObject.scene.GetPhysicsScene();
            var origin = _bodies[0].worldCenterOfMass + Vector3.up * .1f;
            var count = scene.Raycast(origin, Vector3.down, _recoveryHits, .85f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
            for (var i = 0; i < count; i++)
            {
                var hit = _recoveryHits[i];
                if (hit.normal.y >= .65f && (hit.rigidbody == null || hit.rigidbody.isKinematic) &&
                    !hit.collider.transform.IsChildOf(transform)) { return true; }
            }
            return false;
        }

        private void StepExperimentalMotion(float dt)
        {
            if (_motion == null) { return; }
            CaptureMotionBodies();
            _interruption.Tick(dt);
            int supportMask = 0;
            var supportCount = 0; var supportVelocity = Vector3.zero; var supportCenter = Vector3.zero; var groundY = 0f;
            for (var side = 0; side < 2; side++)
            {
                if (!_hasFootContact[side] || PhysicsTick - _footContactTick[side] > 2) { continue; }
                supportMask |= 1 << side;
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
            // Only a two-hand link gives the carrier the loaded gait. Props retain mass-based drag.
            var bodyActive = _motionActive && _interruption.CanAct;
            var carrying = _combatant != null && _combatant.Held != null && ActiveGripCount == 2;
            var paceScale = carrying ? _combatant.Settings.CarrySpeedScale : 1 / (1 + HeldMass / 12);
            var facing = ActiveGripCount == 0 ? _facingIntent : Vector3.zero;
            if (carrying && _facingIntent.sqrMagnitude > .01f)
            {
                // Limit rotation of the two loaded shoulders on abrupt camera turns.
                var turnStep = (IsLifting ? 1.9f : 2.3f) * Mathf.Rad2Deg * dt;
                var turn = Vector3.SignedAngle(_motion.Heading, _facingIntent, Vector3.up);
                facing = Quaternion.AngleAxis(Mathf.Clamp(turn, -turnStep, turnStep), Vector3.up) * _motion.Heading;
            }
            StepSurface(dt, bodyActive && !_motion.HasFallen, jump);
            if (_alignToWall) { facing = _wallForward; }
            if (_vaultTime > 0) { jump = false; _motion.CancelTakeoff(); }
            _motion.Tick(_motionBodies, _moveIntent * paceScale, jump, supportCount > 0, supportVelocity, groundY, dt, bodyActive, supportCenter,
                ActiveGripCount == 0, ArmPostureRequest(), facing,
                bodyActive && _motionProfile.AutoStand && _motion.HasFallen && HasRecoveryFloor(), _speedScale, _traction, _travelControlled,
                _combat != null && _combat.Reviving);
            var actuate = bodyActive && _motion.State != ProceduralMotion.MotionState.Falling;
            var cosmetics = SocialPresentation;
            if (cosmetics != null)
            {
                cosmetics.Tick(dt, jump || !bodyActive || _liftHeld || _grabHeld[0] || _grabHeld[1],
                    actuate && _motion.Grounded ? supportMask : 0, _footContactPoint[0], _footContactPoint[1], _bodies[2].position,
                    _footNormals[0], _footNormals[1]);
            }
            if (actuate && !_motion.HasFallen)
            {
                if (cosmetics != null && cosmetics.Emote != null) { ApplyGesture(cosmetics); }
                else { ApplyAbilityPose(); }
            }
            StepArms(dt, actuate && _motion.State != ProceduralMotion.MotionState.GettingUp);
            _activation = actuate ? Mathf.MoveTowards(_activation, 1, dt / _motionProfile.ActivationSeconds) : 0;
            MaximumTrackingError = 0; EstimatedSaturatedMuscles = 0;
            // The same leg drives follow the entire motion, including the short push-off.
            var pace = _motion.DesiredSpeed / Mathf.Max(.01f, _motionProfile.MaxSpeed);
            var running = _motion.State == ProceduralMotion.MotionState.Run
                ? Mathf.SmoothStep(0, 1, Mathf.InverseLerp(.8f, 1, pace)) : 0;
            if (running > 0 && _facingIntent == Vector3.zero && _moveIntent.sqrMagnitude > .001f)
            {
                // Keep the support foot responsive when the torso has to turn into travel.
                var heading = _bodies[0].rotation * Vector3.forward;
                var alignment = Vector2.Dot(new Vector2(heading.x, heading.z), _moveIntent.normalized);
                running *= Mathf.SmoothStep(0, 1, Mathf.InverseLerp(.8f, .97f, alignment));
            }
            var response = _motionProfile.StrideDriveSeconds;
            if (!_motionProfile.UseContinuousGait) { response *= running; }
            _runDampingBlend = Mathf.MoveTowards(_runDampingBlend, running, dt / .06f);
            var strideBlend = response > 0 ? 1 - Mathf.Exp(-dt / response) : 1;
            for (var i = 0; i < 14; i++)
            {
                var joint = _joints[i]; var bodyIndex = i + 1; var spec = _profile.Bodies[bodyIndex];
                var actual = Quaternion.Inverse(_bodies[spec.Parent].rotation) * _bodies[bodyIndex].rotation;
                if (!JointTargetMath.Finite(actual)) { _activation = 0; _motionActive = false; }
                var target = _motion.DesiredRelative[bodyIndex];
                if (strideBlend < 1 && _motionAnatomy.IsLeg[bodyIndex])
                {
                    target = Quaternion.Slerp(_slewedTargets[i], target, strideBlend);
                }
                _slewedTargets[i] = Quaternion.RotateTowards(_slewedTargets[i], target, _motionProfile.TargetRadiansPerSecond * Mathf.Rad2Deg * dt);
                joint.targetRotation = JointTargetMath.ToTarget(_jointFrames[i], Quaternion.identity, _slewedTargets[i]);
                var targetVelocity = Vector3.zero;
                if (actuate && _motion.Grounded && _motionProfile.AnkleShinCompensation > 0 &&
                    (bodyIndex == _motionAnatomy.Foot[0] || bodyIndex == _motionAnatomy.Foot[1]))
                {
                    // Relative damping pulls the sole along with a rotating shin. Offset
                    // part of that rate in the child joint frame while leaving yaw free.
                    var shinRate = Vector3.ProjectOnPlane(_bodies[spec.Parent].angularVelocity, Vector3.up);
                    var jointWorld = _bodies[bodyIndex].rotation * _jointFrames[i];
                    // Ease the correction out while braking and loading a jump, then
                    // restore it along the same contact ramp as the stepping muscles.
                    var weight = Mathf.SmoothStep(0, 1, pace) * _motion.SwingMuscleStrength;
                    targetVelocity = Quaternion.Inverse(jointWorld) * Vector3.ClampMagnitude(shinRate, 12f) *
                        (_motionProfile.AnkleShinCompensation * weight);
                }
                joint.targetAngularVelocity = targetVelocity;
                var muscle = ArmMuscle(bodyIndex, _muscles[bodyIndex]);
                if (bodyIndex == 1 && _motionProfile.WorldPosture && _motionProfile.ActionTorsoTorqueCap > muscle.TorqueCap)
                {
                    var demand = Mathf.Max(_arms[0]?.Strength ?? 0, _arms[1]?.Strength ?? 0);
                    muscle = new ExperimentalMotionProfile.Muscle(muscle.Stiffness, muscle.Damping,
                        Mathf.Lerp(muscle.TorqueCap, _motionProfile.ActionTorsoTorqueCap, demand));
                }
                var strength = _activation * (_motionAnatomy.IsLeg[bodyIndex] && !_motion.Grounded ? _motionProfile.AirLegStrength : 1);
                var drive = new JointDrive { positionSpring = muscle.Stiffness * strength, positionDamper = muscle.Damping * strength,
                    maximumForce = muscle.TorqueCap * strength, useAcceleration = false };
                if (bodyIndex == _motionAnatomy.Knee[0] || bodyIndex == _motionAnatomy.Knee[1])
                {
                    drive.positionDamper += _motionProfile.RunningKneeDamping * _runDampingBlend * strength;
                }
                if (_motionActive && !actuate && !PhysicsFaulted && _motionProfile.PassiveJointDamping > 0)
                {
                    // Optional KO/fall resistance while this controller is enabled: zero spring
                    // and zero target velocity. Manual passive, reset and faults have zero drives.
                    // It dissipates relative rotation, never attracts a pose or supports weight.
                    drive = new JointDrive { positionSpring = 0, positionDamper = _motionProfile.PassiveJointDamping,
                        maximumForce = _motionProfile.PassiveJointTorqueCap, useAcceleration = false };
                }
                joint.angularYZDrive = default;
                if (spec.Hinge) { joint.rotationDriveMode = RotationDriveMode.XYAndZ; joint.angularXDrive = drive; joint.slerpDrive = default; }
                else { joint.rotationDriveMode = RotationDriveMode.Slerp; joint.slerpDrive = drive; joint.angularXDrive = default; }
                var error = Quaternion.Angle(actual, _slewedTargets[i]);
                MaximumTrackingError = Mathf.Max(MaximumTrackingError, error);
                var estimate = muscle.Stiffness * error * Mathf.Deg2Rad + muscle.Damping * (_bodies[bodyIndex].angularVelocity - _bodies[spec.Parent].angularVelocity).magnitude;
                if (strength > 0 && estimate > muscle.TorqueCap) { EstimatedSaturatedMuscles++; }
            }
            if (!actuate || !_motionActive) { return; }
            var planarDrive = _vaultTime > 0 ? Vector3.zero : _motion.MotorForce * _activation;
            if (carrying && _motion.Grounded && _travelControlled)
            { planarDrive *= _combatant.Settings.CarryDriveScale; }
            var shared = _motionProfile.DistributedDrive;
            if (shared < 1) { _bodies[0].AddForce(planarDrive * (1 - shared), ForceMode.Force); }
            if (shared > 0)
            {
                // Split the same planar force by mass. Accelerating the entire chain
                // avoids pulling the limbs and head through the pelvis on a reversal.
                for (var i = 0; i < _bodies.Length; i++)
                {
                    _bodies[i].AddForce(planarDrive * (shared * _profile.Bodies[i].Mass / 12f), ForceMode.Force);
                }
            }
            var balance = _motion.BalanceTorque * (_activation * (1 + Mathf.Clamp01(HeldMass / 12)));
            // Let the grip rotate the captive without fighting its previous heading. Keep pitch and roll support.
            if (_combatant != null && _combatant.Holder != null) { balance.y = 0; }
            else if (carrying)
            {
                // Ease steering against ground drag. With a raised load keep yaw damping
                // consistent and limit the commanded turn rate above instead.
                balance.y *= _combatant.Settings.CarryDriveScale;
                if (!IsLifting)
                {
                    var stretch = Mathf.Max(GripSeparation(0), GripSeparation(1)) / _armProfile.GripSeparation;
                    balance.y *= Mathf.SmoothStep(1, .15f, Mathf.InverseLerp(.35f, .85f, stretch));
                }
                var torsoYaw = balance.y * .18f;
                _bodies[1].AddTorque(Vector3.up * torsoYaw, ForceMode.Force);
                balance.y -= torsoYaw;
            }
            if (_motionProfile.UseContinuousGait && _motion.State != ProceduralMotion.MotionState.GettingUp)
            {
                // During rapid load transfers the light pelvis alone can saturate. Let the
                // upper torso share pitch/roll correction independently of steering.
                var tilt = Vector3.Angle(_bodies[0].rotation * Vector3.up, Vector3.up);
                var share = Mathf.SmoothStep(0, .2f, Mathf.InverseLerp(3f, 10f, tilt));
                if (carrying && IsLifting)
                {
                    // Apply part of the same balance torque as a force couple. A high
                    // load can saturate the small pelvis when braking or landing.
                    var lever = _bodies[1].worldCenterOfMass - _bodies[0].worldCenterOfMass;
                    var couple = Vector3.ClampMagnitude(Vector3.Cross(balance, lever) / Mathf.Max(.04f, lever.sqrMagnitude), 300f);
                    _bodies[1].AddForce(couple, ForceMode.Force);
                    _bodies[0].AddForce(-couple, ForceMode.Force);
                    balance -= Vector3.Cross(lever, couple);
                }
                var torsoTorque = Vector3.ProjectOnPlane(balance, Vector3.up) * share;
                _bodies[1].AddTorque(torsoTorque + _motion.GuardTorque * _activation, ForceMode.Force);
                balance -= torsoTorque;
            }
            _bodies[0].AddTorque(balance, ForceMode.Force);
            ApplyArmMuscles();
            if (_motionProfile.SwingFootForceCap > 0)
            {
                for (var side = 0; side < 2; side++)
                {
                    if (!_motion.IsFootSwing(side)) { continue; }
                    var foot = _bodies[_motionAnatomy.Foot[side]];
                    var error = _motion.FootTargets[side] - foot.position;
                    var targetVelocity = Vector3.Lerp(_motion.CenterVelocity, _motion.FootTargetVelocities[side], _motionProfile.SwingFootVelocityTracking);
                    var force = Vector3.ClampMagnitude(error * _motionProfile.SwingFootStiffness -
                        (foot.linearVelocity - targetVelocity) * _motionProfile.SwingFootDamping,
                        _motionProfile.SwingFootForceCap) * (_activation * _motion.SwingMuscleStrength);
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
