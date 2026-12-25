using UnityEngine;

namespace PawArena.Gameplay.Characters.PhysicsFirst
{
    /// <summary>Read-only value snapshot. Motion planning never receives writable physics components.</summary>
    public struct MotionBodyState
    {
        public Vector3 Position, Velocity, AngularVelocity, CenterOfMass;
        public Quaternion Rotation;
    }

    /// <summary>Allocation-free target/force planner for the explicitly experimental standing/run/jump sandbox.</summary>
    public sealed class ProceduralMotion
    {
        public struct PostureRequest
        {
            public float PitchDegrees, YawDegrees;
            public float PunchYaw, PunchRoll, PunchLean, HipYaw, Guard;
        }
        public enum MotionState { Idle, Run, Airborne, Landing, Falling, Passive, JumpPreparation, GettingUp }
        private readonly CharacterRigProfile _rig;
        private readonly ExperimentalMotionProfile _tuning;
        private readonly MotionAnatomy _anatomy;
        private readonly Quaternion[] _frames = new Quaternion[15];
        private readonly Vector3[] _stance = new Vector3[2];
        private readonly Vector3[] _swingStart = new Vector3[2];
        private readonly Vector3[] _swingEnd = new Vector3[2];
        private readonly Vector3[] _lastSwingVelocity = new Vector3[2];
        private readonly float[] _swingWindow = new float[2];
        private readonly Quaternion[] _fromHip = new Quaternion[2], _fromKnee = new Quaternion[2];
        private float _transitionAge, _transitionDuration, _restPhase;
        private Vector3 _jumpStagger;
        private readonly bool[] _wasSwing = new bool[2];
        private readonly Vector3[] _footOffsets = new Vector3[2];
        private readonly float[] _footGroundOffset = new float[2];
        private Vector3 _heading = Vector3.forward;
        internal Vector3 Heading => _heading;
        private Vector3 _motorIntegral, _restCompensation;
        private Vector3 _guardDrift, _previousGuardCenter;
        private bool _guardPlanted;
        private Vector3 _turnDemand;
        private Vector3 _requestedVelocity, _lastSupportVelocity, _lastSupportCenter;
        private float _supportLossTime, _lastGroundY;
        private float _phase, _speed, _cooldown, _airTime, _landingTime, _impactYield;
        private bool _wasGrounded, _falling;
        private float _downTime;
        private bool _standRequested;
        internal bool RequireJumpToStand { get; set; }
        public bool HasFallen => _falling;
        private Vector2 _postureAngles;
        private Vector3 _travelPosture;
        private Vector2 _strideSwing;
        private bool _jumpPreparing;
        private float _jumpPreparationTime, _jumpCompression, _launchSpeed;
        private float _preparationKneeDegrees;
        private float _landingGaitTime;
        private float _stancePace, _strafeLiftBlend, _redirect;
        private readonly float[] _jumpHipHeight = new float[2];
        public readonly Quaternion[] DesiredRelative = new Quaternion[15];
        public readonly Vector3[] FootTargets = new Vector3[2];
        public readonly Vector3[] FootTargetVelocities = new Vector3[2];
        public readonly bool[] TargetClamped = new bool[15];
        public MotionState State { get; private set; }
        public Vector3 MotorForce { get; private set; }
        public Vector3 BalanceTorque { get; private set; }
        public Vector3 GuardTorque { get; private set; }
        public Vector3 CenterOfMass { get; private set; }
        public Vector3 CenterVelocity { get; private set; }
        public float SupportHeight => _lastGroundY;
        public float LaunchImpulse { get; private set; }
        public float GaitPhase => _phase;
        public float DesiredSpeed => _speed;
        public float LateralTurnSupport { get; private set; }
        /// <summary>Finite swing-force ramp after ground contact, shared with the foot trajectory.</summary>
        public float SwingMuscleStrength { get; private set; } = 1;
        public uint AcceptedJumps { get; private set; }
        public uint RejectedJumps { get; private set; }
        public bool Grounded { get; private set; }
        public bool IsFootSwing(int side) => _wasSwing[side] && Grounded;

        public ProceduralMotion(CharacterRigProfile rig, ExperimentalMotionProfile tuning)
        {
            _rig = rig; _tuning = tuning; _anatomy = new MotionAnatomy(rig);
            tuning.Validate();
            for (var i = 1; i < 15; i++) { _frames[i] = JointTargetMath.Frame(rig.Bodies[i].Axis, rig.Bodies[i].SecondaryAxis); }
            for (var side = 0; side < 2; side++) { _footOffsets[side] = rig.Bodies[_anatomy.Foot[side]].Position - rig.Bodies[0].Position; }
        }

        public void Reset(MotionBodyState[] bodies)
        {
            _phase = _speed = _cooldown = _airTime = _landingTime = _impactYield = 0;
            _motorIntegral = _restCompensation = Vector3.zero;
            _guardPlanted = false;
            _turnDemand = Vector3.zero;
            LateralTurnSupport = 0;
            _requestedVelocity = _lastSupportVelocity = _lastSupportCenter = Vector3.zero;
            _supportLossTime = _lastGroundY = 0;
            _postureAngles = Vector2.zero;
            _travelPosture = Vector3.zero;
            _strideSwing = Vector2.zero;
            _jumpPreparing = false; _jumpPreparationTime = _jumpCompression = _launchSpeed = 0;
            _preparationKneeDegrees = _tuning.JumpCrouchKneeDegrees;
            _landingGaitTime = 0;
            _stancePace = _strafeLiftBlend = _redirect = 0;
            _transitionAge = _transitionDuration = _restPhase = 0;
            _jumpStagger = Vector3.zero;
            SwingMuscleStrength = 1;
            _falling = _wasGrounded = Grounded = false;
            _standRequested = false;
            _downTime = 0;
            AcceptedJumps = RejectedJumps = 0;
            _heading = Vector3.ProjectOnPlane(bodies[0].Rotation * Vector3.forward, Vector3.up).normalized;
            if (_heading.sqrMagnitude < .1f) { _heading = Vector3.forward; }
            for (var i = 0; i < 15; i++) { DesiredRelative[i] = Quaternion.identity; TargetClamped[i] = false; }
            for (var side = 0; side < 2; side++)
            {
                _stance[side] = FootTargets[side] = bodies[_anatomy.Foot[side]].Position;
                var foot = _rig.Bodies[_anatomy.Foot[side]];
                // Contact height of the original box sole, not the bone's global bind height.
                var half = foot.Size * .5f;
                _footGroundOffset[side] = -foot.Center.y + Mathf.Abs((foot.ColliderRotation * Vector3.right).y) * half.x +
                    Mathf.Abs((foot.ColliderRotation * Vector3.up).y) * half.y + Mathf.Abs((foot.ColliderRotation * Vector3.forward).y) * half.z;
                _wasSwing[side] = false;
                _swingWindow[side] = 1;
                FootTargetVelocities[side] = Vector3.zero;
            }
            State = MotionState.Idle;
        }

        internal void CancelTakeoff()
        {
            _jumpPreparing = false;
            _jumpPreparationTime = _jumpCompression = 0;
        }

        public void YieldToImpact() { _impactYield = .25f; }

        public void Tick(MotionBodyState[] bodies, Vector2 movement, bool jumpEdge, bool supported,
            Vector3 supportVelocity, float groundY, float deltaTime, bool active, Vector3 supportCenter = default, bool faceMovement = true,
            PostureRequest posture = default, Vector3 facingIntent = default, bool recoveryFloor = false,
            float speedScale = 1, float traction = 1, bool travelControlled = true, bool reviving = false)
        {
            MotorForce = BalanceTorque = GuardTorque = Vector3.zero; LaunchImpulse = 0;
            var previousState = State;
            var wasPlanted = _guardPlanted;
            _guardPlanted = false;
            if (previousState != MotionState.Run && previousState != MotionState.Landing) { _redirect = 0; }
            if (previousState != MotionState.Idle) { _restCompensation = Vector3.zero; }
            var previousTurnSupport = LateralTurnSupport;
            LateralTurnSupport = 0;
            CenterOfMass = CenterVelocity = Vector3.zero;
            for (var i = 0; i < 15; i++)
            {
                CenterOfMass += bodies[i].CenterOfMass * (_rig.Bodies[i].Mass / 12);
                CenterVelocity += bodies[i].Velocity * (_rig.Bodies[i].Mass / 12);
            }
            _cooldown = Mathf.Max(0, _cooldown - deltaTime);
            _impactYield = Mathf.Max(0, _impactYield - deltaTime);
            if (supported)
            {
                _supportLossTime = 0; _lastGroundY = groundY;
                _lastSupportVelocity = supportVelocity; _lastSupportCenter = supportCenter;
            }
            else
            {
                _supportLossTime += deltaTime;
                // Contact chatter must not replace a walking leg goal with the flight pose.
                // A real launch or sustained loss of support still enters flight immediately/after the short grace.
                if (_tuning.UseContinuousGait && _wasGrounded && State != MotionState.Airborne &&
                    _supportLossTime <= _tuning.SupportGraceSeconds && CenterVelocity.y < .8f)
                { supported = true; groundY = _lastGroundY; supportVelocity = _lastSupportVelocity; supportCenter = _lastSupportCenter; }
            }
            Grounded = supported && !(State == MotionState.Airborne && CenterVelocity.y > .5f);
            if (Grounded || !active || _falling) { _launchSpeed = 0; }
            if (!travelControlled)
            {
                CancelTakeoff();
                jumpEdge = false;
                _motorIntegral = _requestedVelocity = Vector3.zero;
            }
            if (!active) { _standRequested = false; _downTime = 0; _jumpPreparing = false; _jumpCompression = 0; _motorIntegral = _requestedVelocity = Vector3.zero; _travelPosture = Vector3.zero; _strideSwing = Vector2.zero; State = MotionState.Passive; return; }
            var tilt = Vector3.Angle(bodies[0].Rotation * Vector3.up, Vector3.up);
            if (tilt > _tuning.FallAngle) { _falling = true; }
            if (_falling)
            {
                State = MotionState.Falling;
                _travelPosture = Vector3.zero;
                _strideSwing = Vector2.zero;
                _jumpPreparing = false; _jumpCompression = 0;
                _motorIntegral = _requestedVelocity = Vector3.zero;
                // Consume this edge as a get-up request, never as a takeoff.
                if ((reviving || jumpEdge && travelControlled) && recoveryFloor) { _standRequested = true; }
                else if (jumpEdge) { RejectedJumps++; }
                if (!travelControlled && !reviving) { _standRequested = false; }
                if (_tuning.AutoStand)
                {
                    RecoverStance(bodies, recoveryFloor, tilt, deltaTime);
                }
                return;
            }
            var resumeStride = _tuning.UseContinuousGait && !_tuning.RestartStrideOnLanding;
            var touchedDown = Grounded && !_wasGrounded && _airTime > 0;
            if (touchedDown && (resumeStride || _airTime > .12f))
            {
                _landingTime = .2f;
                _landingGaitTime = _tuning.LandingGaitSeconds;
                for (var side = 0; side < 2; side++)
                {
                    _stance[side] = FootTargets[side] = bodies[_anatomy.Foot[side]].Position;
                    _wasSwing[side] = false;
                }
                if (_tuning.RestartStrideOnLanding && _tuning.UseContinuousGait && _requestedVelocity.sqrMagnitude > .01f)
                {
                    // Subtract the rig's stance width so a strafe doesn't always select the same foot.
                    var stagger = _stance[1] - _stance[0] - bodies[0].Rotation * (_footOffsets[1] - _footOffsets[0]);
                    var lead = Vector3.Dot(stagger, _requestedVelocity.normalized);
                    var leftStepsFirst = Mathf.Abs(lead) > .015f ? lead > 0 : _phase >= .5f;
                    _phase = leftStepsFirst ? .5f : 0f;
                }
            }
            _airTime = Grounded ? 0 : _airTime + deltaTime;
            _landingTime = Mathf.Max(0, _landingTime - deltaTime);
            _landingGaitTime = Mathf.Max(0, _landingGaitTime - deltaTime);
            var landingGait = _tuning.LandingGaitSeconds > 0 && Grounded ?
                Mathf.SmoothStep(0, 1, 1 - _landingGaitTime / _tuning.LandingGaitSeconds) : 1;
            SwingMuscleStrength = landingGait;
            _wasGrounded = Grounded;
            var input = Vector2.ClampMagnitude(movement, 1);
            var move = new Vector3(input.x, 0, input.y);
            var requestedFacing = Vector3.ProjectOnPlane(facingIntent, Vector3.up);
            var hasFacingIntent = requestedFacing.sqrMagnitude > .001f;
            var faceTravel = faceMovement && !hasFacingIntent;
            var strafe = hasFacingIntent ? Mathf.Abs(Vector3.Dot(move, Vector3.Cross(Vector3.up, requestedFacing.normalized))) : 0;
            var measuredForward = Vector3.ProjectOnPlane(bodies[0].Rotation * Vector3.forward, Vector3.up).normalized;
            // When facing is independent of travel, the limbs absorb the change of
            // bearing while the torso keeps its heading. Ease the load over part of a stride.
            var turnTarget = Vector3.zero;
            if (hasFacingIntent && Grounded && !_jumpPreparing && move.sqrMagnitude > .001f && _requestedVelocity.sqrMagnitude > .001f &&
                (_tuning.TurnArmSwing > 0 || _tuning.TurnStepShortening > 0 || _tuning.TurnSupport > 0))
            {
                var previous = _requestedVelocity.normalized;
                var next = move.normalized;
                var corner = Mathf.Clamp01(1 - Vector3.Dot(previous, next));
                var speedFraction = Mathf.Clamp01(_requestedVelocity.magnitude / Mathf.Max(.01f, _tuning.MaxSpeed));
                turnTarget = (next - previous) * (.5f * corner * speedFraction * input.magnitude);
            }
            var turnRate = turnTarget.sqrMagnitude > _turnDemand.sqrMagnitude ? 24f : 9f;
            _turnDemand = Vector3.Lerp(_turnDemand, turnTarget, 1 - Mathf.Exp(-turnRate * deltaTime));
            if (_turnDemand.sqrMagnitude < .000001f) { _turnDemand = Vector3.zero; }
            var turnPace = _tuning.UseContinuousGait && faceTravel && move.sqrMagnitude > .001f ?
                Mathf.Lerp(.35f, 1, Mathf.Max(0, Vector3.Dot(measuredForward, move.normalized))) : 1;
            var acceleration = _tuning.MoveAcceleration;
            if (hasFacingIntent && _tuning.ReverseAcceleration > 0)
            {
                // Give the loaded foot time to clear before the hips accelerate backwards.
                var reverse = Mathf.Clamp01(-Vector3.Dot(move, requestedFacing.normalized));
                acceleration = Mathf.SmoothStep(acceleration, _tuning.ReverseAcceleration, reverse);
            }
            // Keep the steering response through zero speed. Starting, releasing the
            // controls and ordinary backpedalling still use their own acceleration.
            if (resumeStride && hasFacingIntent && Grounded && travelControlled && !_jumpPreparing &&
                _impactYield <= 0 && input.sqrMagnitude > .001f && _tuning.DirectionChangeAcceleration > 0)
            {
                var alignment = Vector3.Dot(_requestedVelocity.normalized, move.normalized);
                var turn = Mathf.SmoothStep(0, 1, Mathf.InverseLerp(.8f, 0, alignment));
                var approach = Mathf.Clamp01(_requestedVelocity.magnitude / Mathf.Max(.01f, _tuning.MaxSpeed * .35f));
                // Let the supporting foot take the landing load before accelerating
                // across it. Ordinary steering is still available on touchdown.
                _redirect = Mathf.Max(turn * approach * landingGait, _redirect - deltaTime * _tuning.Cadence * 1.5f);
                acceleration = Mathf.Lerp(acceleration, Mathf.Max(acceleration, _tuning.DirectionChangeAcceleration), _redirect);
            }
            else { _redirect = 0; }
            _requestedVelocity = Vector3.MoveTowards(_requestedVelocity, move * (_tuning.MaxSpeed * turnPace * speedScale),
                deltaTime * traction * (_tuning.UseContinuousGait ? acceleration : _tuning.MaxSpeed / _tuning.ResponseSeconds));
            _speed = Mathf.MoveTowards(_speed, input.magnitude * _tuning.MaxSpeed, deltaTime * _tuning.MaxSpeed / _tuning.ResponseSeconds);
            if (_tuning.UseContinuousGait) { _speed = _requestedVelocity.magnitude; }
            if (!_jumpPreparing && (hasFacingIntent || (faceTravel && move.sqrMagnitude > .001f)))
            {
                var headingGoal = hasFacingIntent ? requestedFacing.normalized : move.normalized;
                _heading = Vector3.RotateTowards(_heading, headingGoal, (Grounded ? _tuning.GroundTurnRadiansPerSecond : _tuning.AirTurnRadiansPerSecond) * deltaTime, 0).normalized;
            }
            var keepStepping = _tuning.UseContinuousGait && input.sqrMagnitude > .001f;
            State = !Grounded ? MotionState.Airborne : _landingTime > 0 ? MotionState.Landing :
                (_speed > .05f || keepStepping) ? MotionState.Run : MotionState.Idle;

            if (jumpEdge)
            {
                if (Grounded && _cooldown <= 0 && !_jumpPreparing)
                {
                    if (_tuning.JumpCrouchSeconds > 0)
                    {
                        _jumpPreparing = true; _jumpPreparationTime = 0;
                        _preparationKneeDegrees = _tuning.PreserveJumpMovement ? Mathf.Lerp(_tuning.JumpCrouchKneeDegrees,
                            Mathf.Max(_tuning.StandingKneeDegrees, _tuning.RunningJumpCrouchKneeDegrees),
                            Mathf.Clamp01(_speed / Mathf.Max(.01f, _tuning.MaxSpeed))) : _tuning.JumpCrouchKneeDegrees;
                        _motorIntegral = Vector3.zero;
                        var launchHeading = Vector3.ProjectOnPlane(bodies[0].Rotation * Vector3.forward, Vector3.up);
                        if (launchHeading.sqrMagnitude > .1f) { _heading = launchHeading.normalized; }
                        // Keep the leading foot ahead without mistaking stance width for a step.
                        var separation = bodies[_anatomy.Foot[1]].Position - bodies[_anatomy.Foot[0]].Position;
                        var local = Quaternion.Inverse(Quaternion.LookRotation(_heading)) * separation;
                        var track = Mathf.Lerp(_footOffsets[1].x - _footOffsets[0].x,
                            _rig.Bodies[_anatomy.Hip[1]].Position.x - _rig.Bodies[_anatomy.Hip[0]].Position.x, _tuning.LegAlignment);
                        _jumpStagger = resumeStride && _tuning.PreserveJumpMovement
                            ? new Vector3(Mathf.Clamp((local.x - track) * .3f, -.035f, .035f), 0, Mathf.Clamp(local.z * .35f, -.065f, .065f))
                                * Mathf.Clamp01(_speed / Mathf.Max(.01f, _tuning.MaxSpeed))
                            : Vector3.zero;
                        for (var side = 0; side < 2; side++)
                        {
                            // A running jump inherits the current step. Restarting halfway through
                            // a swing would ask the paw to cover the same distance in fewer ticks.
                            if (!_tuning.UseContinuousGait || !_tuning.PreserveJumpMovement)
                            {
                                _stance[side] = bodies[_anatomy.Foot[side]].Position;
                                _wasSwing[side] = false;
                            }
                            _jumpHipHeight[side] = bodies[_anatomy.Hip[side]].Position.y;
                        }
                    }
                    else { LaunchJump(); }
                }
                else { RejectedJumps++; }
            }
            _jumpCompression = 0;
            if (_jumpPreparing)
            {
                if (!Grounded) { _jumpPreparing = false; RejectedJumps++; }
                else
                {
                    _jumpPreparationTime += deltaTime;
                    if (_jumpPreparationTime >= _tuning.JumpCrouchSeconds) { _jumpPreparing = false; LaunchJump(); }
                    else
                    {
                        // Leave the final 30% for the finite joint drives to reach the crouch before launch.
                        _jumpCompression = Mathf.SmoothStep(0, 1, _jumpPreparationTime / (_tuning.JumpCrouchSeconds * .7f));
                        State = MotionState.JumpPreparation;
                    }
                }
            }

            var facing = Quaternion.LookRotation(_heading, Vector3.up);
            var relativeVelocity = Vector3.ProjectOnPlane(CenterVelocity - supportVelocity, Vector3.up);
            var brakeForJump = _jumpPreparing && !_tuning.PreserveJumpMovement;
            var movementBlend = _tuning.PreserveJumpMovement ? 1 : landingGait;
            var desiredVelocity = brakeForJump ? Vector3.zero : (faceTravel ? _heading : move.normalized) * (_speed * movementBlend);
            if (_tuning.UseContinuousGait && !brakeForJump) { desiredVelocity = _requestedVelocity * movementBlend; }
            var travel = desiredVelocity.sqrMagnitude > .001f ? desiredVelocity.normalized : keepStepping ? move.normalized : _heading;
            var forceCap = Grounded ? _tuning.MotorForce : _tuning.AirForce;
            if (_impactYield > 0) { forceCap *= .15f; }
            var velocityError = desiredVelocity - relativeVelocity;
            var response = brakeForJump && _tuning.JumpBrakingResponseSeconds > 0 ?
                Mathf.Max(.01f, _tuning.JumpBrakingResponseSeconds) : _tuning.ResponseSeconds;
            var planarForce = 12 * velocityError / response;
            if (Grounded && !_jumpPreparing && input.sqrMagnitude > .001f && _impactYield <= 0)
            {
                // Integral compensation removes steady contact drag without increasing the force cap.
                // Conditional integration prevents accumulation while pushing against an obstacle.
                var compensation = velocityError * (_tuning.MotorIntegralGain * deltaTime);
                if (strafe > 0 && _tuning.StrafeDriftGain > 0)
                {
                    // Correct sideways tracking without amplifying the commanded travel component.
                    var drift = Vector3.ProjectOnPlane(velocityError, travel);
                    compensation += drift * (_tuning.StrafeDriftGain * strafe * deltaTime);
                }
                var proposed = Vector3.ClampMagnitude(_motorIntegral + compensation, forceCap);
                if ((planarForce + proposed).magnitude <= forceCap || Vector3.Dot(velocityError, _motorIntegral) < 0)
                { _motorIntegral = proposed; }
            }
            else { _motorIntegral = Vector3.zero; }
            planarForce += _motorIntegral;
            // Finite horizontal assistance only: center COM above real support when stopping/idle.
            // No vertical support force, position teleport, or hidden kinematic anchor.
            if (Grounded && _speed < .1f)
            { planarForce += Vector3.ProjectOnPlane(supportCenter - CenterOfMass, Vector3.up) * _tuning.SupportCenterStiffness; }
            // Cancel slow creep from alternating leg loads relative to the supporting floor.
            // A shove, a step or a new command must immediately release this small correction.
            var resting = resumeStride && travelControlled && State == MotionState.Idle && _speed < .01f &&
                !_wasSwing[0] && !_wasSwing[1] && _impactYield <= 0;
            // Retain the last support sample across a brief unloading of both feet.
            // Never apply a correction in flight, on jump input or after an external shove.
            var keepGuard = wasPlanted && _airTime < .05f && posture.Guard > 0 && _speed < .01f &&
                travelControlled && _impactYield <= 0 && !_jumpPreparing && input.sqrMagnitude < .001f && !jumpEdge;
            if (keepGuard && !Grounded)
            { _guardPlanted = true; }
            // A brief loss of contact also sets Landing on touchdown. Keep the same
            // floor reference through this phase until the stationary stance resumes.
            var guardLanding = keepGuard && State == MotionState.Landing;
            if ((resting || guardLanding) && Grounded && posture.Guard > 0 && velocityError.sqrMagnitude < 2.25f)
            {
                // During punches the instantaneous velocity oscillates too quickly for
                // the idle integrator. Measure net slip relative to the floor instead.
                _guardDrift = wasPlanted ? _guardDrift + Vector3.ProjectOnPlane(
                    CenterOfMass - _previousGuardCenter - supportVelocity * deltaTime, Vector3.up) : Vector3.zero;
                _guardPlanted = _guardDrift.sqrMagnitude < .01f;
                _previousGuardCenter = CenterOfMass;
                _restCompensation = Vector3.zero;
                if (_guardPlanted)
                {
                    planarForce -= Vector3.ClampMagnitude(_guardDrift * (16 * _tuning.MotorIntegralGain),
                        forceCap * .28f) * posture.Guard;
                }
            }
            else if (resting && velocityError.sqrMagnitude < .04f)
            {
                _restCompensation = Vector3.ClampMagnitude(_restCompensation +
                    velocityError * (2 * _tuning.MotorIntegralGain * deltaTime), forceCap * .05f);
                planarForce += _restCompensation;
            }
            else { _restCompensation = Vector3.zero; }
            MotorForce = travelControlled ? Vector3.ClampMagnitude(planarForce, forceCap) : Vector3.zero;
            var up = bodies[0].Rotation * Vector3.up;
            // Follow the motor's ramp, not the velocity spikes of individual contacts.
            // The pelvis banks into travel without steering the player's facing.
            var followTravel = _tuning.WorldPosture && _tuning.UseContinuousGait &&
                (_tuning.TravelLean > 0 || _tuning.StrafeTorsoYaw > 0);
            var postureGoal = followTravel && travelControlled && _impactYield <= 0
                ? Vector3.ClampMagnitude(desiredVelocity / _tuning.MaxSpeed, 1) : Vector3.zero;
            _travelPosture = Vector3.Lerp(_travelPosture, postureGoal, 1 - Mathf.Exp(-deltaTime / _tuning.PostureResponse));
            var along = Vector3.Dot(_travelPosture, _heading);
            var across = Vector3.Dot(_travelPosture, facing * Vector3.right);
            var lean = _travelPosture - _heading * (Mathf.Min(0, along) * .7f);
            var balanceUp = (Vector3.up + lean * (_tuning.TravelLean * Mathf.Deg2Rad)).normalized;
            var upright = Vector3.ProjectOnPlane(Vector3.Cross(up, balanceUp), Vector3.up) * _tuning.UprightStiffness - Vector3.ProjectOnPlane(bodies[0].AngularVelocity, Vector3.up) * _tuning.UprightDamping;
            var actualForward = Vector3.ProjectOnPlane(bodies[0].Rotation * Vector3.forward, Vector3.up).normalized;
            if (_tuning.TurnSupport > 0 && Grounded && !_jumpPreparing && LaunchImpulse == 0 && _landingTime <= 0 && hasFacingIntent)
            {
                // Resist lateral roll around the forward axis while weight transfers between paws.
                // The torque cap below still applies and the normal pitch and yaw drives stay independent.
                var lateral = Vector3.Cross(Vector3.up, requestedFacing.normalized);
                var load = Mathf.Abs(Vector3.Dot(_turnDemand, lateral)) * _tuning.TurnSupport;
                // The hands and torso settle over a step even after the requested velocity crosses zero.
                var release = deltaTime * _tuning.Cadence * _tuning.TurnSupport;
                LateralTurnSupport = Mathf.Max(load, previousTurnSupport - release);
                upright += actualForward * (Vector3.Dot(upright, actualForward) * LateralTurnSupport);
            }
            // Only the balance drive receives the hip turn. Keep the travel frame and aim independent.
            var headingError = (Vector3.SignedAngle(actualForward, _heading, Vector3.up) + posture.HipYaw) * Mathf.Deg2Rad;
            var yawCap = _tuning.TurnTorque + 120 * posture.Guard;
            var yaw = Mathf.Clamp(headingError * (_tuning.HeadingStiffness + 1200 * posture.Guard) -
                bodies[0].AngularVelocity.y * (_tuning.HeadingDamping + 35 * posture.Guard), -yawCap, yawCap);
            BalanceTorque = Vector3.ClampMagnitude(upright, _tuning.UprightTorque) * (Grounded ? 1 : _tuning.AirBalanceFraction) + Vector3.up * yaw * (Grounded ? 1 : _tuning.AirYawBalanceFraction);

            // An interrupted transition starts at the last blended goal, never at the bind pose.
            if (resumeStride && (State != previousState || touchedDown))
            {
                _transitionAge = 0;
                _transitionDuration = touchedDown ? _tuning.LandingGaitSeconds * .55f :
                    State == MotionState.Airborne ? .02f :
                    State == MotionState.JumpPreparation ? Mathf.Min(.05f, _tuning.JumpCrouchSeconds * .4f) :
                    State == MotionState.Idle ? .12f : .055f;
                for (var side = 0; side < 2; side++)
                {
                    _fromHip[side] = DesiredRelative[_anatomy.Hip[side]];
                    _fromKnee[side] = DesiredRelative[_anatomy.Knee[side]];
                }
            }
            _transitionAge += deltaTime;
            var legBlend = resumeStride && _transitionAge < _transitionDuration
                ? Mathf.SmoothStep(0, 1, _transitionAge / _transitionDuration) : 1;
            for (var i = 1; i < 15; i++)
            { if (!_anatomy.IsLeg[i]) { DesiredRelative[i] = Quaternion.identity; } }
            if (_tuning.WorldPosture)
            {
                // A relative identity target inherits all parent lean. The posture planner alone
                // composes world goals, then converts them through the actual physical parent.
                // Existing joint limits, slew and torque budgets still govern the result.
                var runLean = followTravel ? along * 3 : Grounded ? Vector3.Dot(desiredVelocity, _heading) / Mathf.Max(.01f, _tuning.MaxSpeed) * 3 : 0;
                if (runLean < 0) { runLean *= _tuning.BackpedalLean / 3f; }
                var requested = new Vector2(Mathf.Clamp(runLean + posture.PitchDegrees, -6, 6), Mathf.Clamp(posture.YawDegrees, -4, 4));
                _postureAngles = Vector2.MoveTowards(_postureAngles, requested, 20 * deltaTime);
                // Lean down the player's facing line. Pitching around the already rotated
                // chest sweeps the fist across the center as the striking shoulder turns.
                var torsoWorld = facing * Quaternion.AngleAxis(posture.PunchLean, Vector3.right) *
                    Quaternion.Euler(_postureAngles.x,
                    _postureAngles.y + across * _tuning.StrafeTorsoYaw + posture.PunchYaw, posture.PunchRoll - across * _tuning.TravelLean);
                var headWorld = facing * Quaternion.Euler(0, _postureAngles.y * .25f, 0);
                if (posture.Guard > 0)
                {
                    // Absorb the arm's reaction at the chest instead of passing the entire
                    // twist down through the pelvis and the supporting leg.
                    var chest = bodies[1];
                    var chestForward = Vector3.ProjectOnPlane(chest.Rotation * Vector3.forward, Vector3.up);
                    var goal = Vector3.ProjectOnPlane(torsoWorld * Vector3.forward, Vector3.up);
                    var twist = Vector3.SignedAngle(chestForward, goal, Vector3.up) * Mathf.Deg2Rad;
                    var turn = Mathf.Clamp(twist * 1200 - chest.AngularVelocity.y * 50, -200, 200);
                    var tiltError = Vector3.Cross(chest.Rotation * Vector3.up, torsoWorld * Vector3.up);
                    var tiltRate = Vector3.ProjectOnPlane(chest.AngularVelocity, Vector3.up);
                    GuardTorque = (Vector3.up * turn + Vector3.ClampMagnitude(tiltError * 1600 - tiltRate * 64, 180)) * posture.Guard;
                }
                DesiredRelative[1] = Quaternion.Inverse(bodies[0].Rotation) * torsoWorld;
                DesiredRelative[2] = Quaternion.Inverse(bodies[1].Rotation) * headWorld;
            }
            // Couple the resting shoulders to the measured stride so a foot that slips or stops
            // cannot leave an independent arm animation running ahead of the legs.
            if (!Grounded || _jumpPreparing || LaunchImpulse > 0 || _landingTime > 0)
            {
                _turnDemand = Vector3.zero;
            }
            // Follow the physical apex, independently of the delay before the next jump.
            // A falling actor that never launched has no tuck.
            var ascent = _launchSpeed > 0 && (LaunchImpulse > 0 || CenterVelocity.y > 0);
            var extension = ascent ? _tuning.JumpExtensionFraction : 0f;
            var tuck = _launchSpeed > 0 && LaunchImpulse == 0
                ? Mathf.SmoothStep(0, 1, Mathf.InverseLerp(extension, 1, 1 - Mathf.Abs(CenterVelocity.y) / _launchSpeed)) : 0;
            var pushOff = extension > 0 ? 1 - tuck : 0;
            // Fade the stride force as both knees take the load. The joint drives stay active.
            var kneeLoad = _tuning.UseContinuousGait && _tuning.PreserveJumpMovement ? _jumpCompression : 0;
            SwingMuscleStrength *= 1 - kneeLoad;
            var shoulderPitch = 0f;
            var shoulderRoll = 0f;
            if (Grounded && !_jumpPreparing && _tuning.ArmFollowStride > 0)
            {
                var footSeparation = bodies[_anatomy.Foot[1]].Position - bodies[_anatomy.Foot[0]].Position;
                var stride = Vector3.Dot(footSeparation, measuredForward) - (_footOffsets[1].z - _footOffsets[0].z);
                shoulderPitch = Mathf.Clamp(stride * _tuning.ArmFollowStride, -28f, 28f) *
                    Mathf.Clamp01(_speed / Mathf.Max(.01f, _tuning.MaxSpeed)) * landingGait;
                if (followTravel)
                {
                    // Remove stance width before measuring the lateral phase of the feet.
                    var width = Mathf.Lerp(_footOffsets[1].x - _footOffsets[0].x,
                        _rig.Bodies[_anatomy.Hip[1]].Position.x - _rig.Bodies[_anatomy.Hip[0]].Position.x, _tuning.LegAlignment);
                    var spread = Vector3.Dot(footSeparation, Vector3.Cross(Vector3.up, measuredForward)) - width;
                    shoulderRoll = Mathf.Clamp(spread * _tuning.ArmFollowStride, -16, 16) * Mathf.Abs(across) * landingGait;
                }
            }
            if (followTravel)
            {
                _strideSwing = Vector2.Lerp(_strideSwing, new Vector2(shoulderPitch, shoulderRoll), 1 - Mathf.Exp(-deltaTime / .04f));
                shoulderPitch = _strideSwing.x;
                shoulderRoll = _strideSwing.y;
            }
            // A lower running guard leaves room for the natural counter-swing of the supporting leg.
            var guardPitch = Mathf.Lerp(38, 32, _speed / _tuning.MaxSpeed) * posture.Guard;
            for (var side = 0; side < 2; side++)
            {
                var upper = _anatomy.UpperArm[side]; var lower = _anatomy.LowerArm[side];
                var bindDirection = (_rig.Bodies[lower].Position - _rig.Bodies[upper].Position).normalized;
                DesiredRelative[upper] = Quaternion.FromToRotation(bindDirection, new Vector3(side == 0 ? -.15f : .15f, -1, .05f).normalized);
                var swingPitch = side == 0 ? -shoulderPitch : shoulderPitch;
                var jumpSwing = _tuning.UseStableAirPose ? 12 * _jumpCompression - 19 * pushOff - 12 * tuck : 0;
                DesiredRelative[upper] = Quaternion.AngleAxis(swingPitch + jumpSwing, Vector3.right) * DesiredRelative[upper];
                if (followTravel)
                {
                    var roll = (side == 0 ? shoulderRoll : -shoulderRoll) + across * _tuning.TravelLean;
                    var outward = side == 0 ? roll < 0 : roll > 0;
                    DesiredRelative[upper] = Quaternion.AngleAxis(roll * (outward ? 1 : .35f), Vector3.forward) * DesiredRelative[upper];
                }
                if (_tuning.TurnArmSwing > 0 && _turnDemand != Vector3.zero)
                {
                    // Let the arms trail the change in travel. Open the outside shoulder
                    // more than the inside one, keeping the latter clear of the chest.
                    var lateralTurn = Vector3.Dot(_turnDemand, Vector3.Cross(Vector3.up, measuredForward));
                    var lag = -lateralTurn * _tuning.TurnArmSwing;
                    var outside = side == 0 ? lag < 0 : lag > 0;
                    DesiredRelative[upper] = Quaternion.AngleAxis(lag * (outside ? 1 : .25f), Vector3.forward) * DesiredRelative[upper];
                }
                var elbowBend = 10 + Mathf.Max(0, -swingPitch - jumpSwing) * .55f;
                // Keep the free forearm ready for the next windup without locking its shoulder.
                DesiredRelative[upper] = Quaternion.AngleAxis(-guardPitch, Vector3.right) * DesiredRelative[upper];
                elbowBend = Mathf.Lerp(elbowBend, 82, posture.Guard);
                DesiredRelative[lower] = Quaternion.AngleAxis(elbowBend, _rig.Bodies[lower].Axis);
            }
            // Idle drift must not start an unrequested locomotion cycle. Reactive recovery steps are a separate unmet feature.
            var gaitAmount = brakeForJump ? 0 : Mathf.Clamp01(_speed / Mathf.Max(.01f, _tuning.MaxSpeed)) * (resumeStride ? 1 : landingGait);
            // Place and bend the legs in the physical pelvis frame, not a future heading the body has yet to reach.
            var legFacing = _tuning.UseContinuousGait && actualForward.sqrMagnitude > .1f ? Quaternion.LookRotation(actualForward, Vector3.up) : facing;
            // Measure travel against the player's heading. Pelvis sway must not modulate the stride clock.
            var lateralFraction = hasFacingIntent && _tuning.UseContinuousGait ?
                Mathf.Abs(Vector3.Dot(travel, Vector3.Cross(Vector3.up, requestedFacing.normalized))) : 0f;
            var cadence = _tuning.GetTravelCadence(lateralFraction);
            // A direction key can change mid-arc. Spread the extra side clearance
            // over half a swing so it cannot jump several centimetres in one tick.
            _strafeLiftBlend = resumeStride
                ? Mathf.MoveTowards(_strafeLiftBlend, strafe, 2 * deltaTime * cadence / _tuning.SwingPhaseFraction)
                : strafe;
            // During a reversal the body crosses zero speed with a loaded stance leg.
            // Let that leg retain its moving posture instead of immediately extending into the idle pose.
            var settleRate = keepStepping ? .25f : 1f;
            _stancePace = _tuning.UseContinuousGait && !brakeForJump ?
                Mathf.Max(gaitAmount, _stancePace - deltaTime * cadence * settleRate) : gaitAmount;
            // Transfer weight between planted legs without running the step clock at rest.
            _restPhase = Mathf.Repeat(_restPhase + deltaTime * (2 * Mathf.PI / 3.6f), 2 * Mathf.PI);
            var shift = _tuning.RestWeightShiftDegrees * Mathf.Sin(_restPhase) * (1 - _stancePace);
            var stepping = gaitAmount > .04f || (keepStepping && !brakeForJump);
            // Retain the loaded leg's rhythm through a reversal, using the same
            // clock for swing steering and the phase advance.
            var stepRate = cadence * Mathf.Lerp(.5f, 1, Mathf.Lerp(gaitAmount, _stancePace, _redirect));
            var advance = deltaTime * stepRate;
            if (Grounded && (stepping || _wasSwing[0] || _wasSwing[1]))
            { _phase = Mathf.Repeat(_phase + advance, 1); }
            for (var side = 0; side < 2; side++)
            {
                var hip = _anatomy.Hip[side]; var knee = _anatomy.Knee[side]; var foot = _anatomy.Foot[side];
                var bindSpread = _rig.Bodies[foot].Position.x - _rig.Bodies[hip].Position.x;
                var inset = bindSpread * _tuning.LegAlignment;
                var stagger = side == 0 ? -_jumpStagger : _jumpStagger;
                FootTargetVelocities[side] = Vector3.zero;
                if (!Grounded)
                {
                    if (_tuning.UseStableAirPose)
                    {
                        // Retain the calibrated leg shape through takeoff and approach the floor
                        // with level soles. Only joint goals change; gravity and launch are unchanged.
                        var upper = _rig.Bodies[knee].Position - _rig.Bodies[hip].Position;
                        var lower = _rig.Bodies[foot].Position - _rig.Bodies[knee].Position;
                        var origin = Vector3.right * (inset - bindSpread);
                        var airFacing = Quaternion.LookRotation(actualForward.sqrMagnitude > .1f ? actualForward : _heading, Vector3.up);
                        var airKnee = _tuning.PreserveJumpMovement ? _tuning.MovingAirKneeDegrees : _tuning.StandingKneeDegrees;
                        airKnee = Mathf.Lerp(Mathf.Min(60f, airKnee + _tuning.JumpTuckDegrees * tuck),
                            _tuning.StandingKneeDegrees, pushOff);
                        var reachSquared = upper.sqrMagnitude + lower.sqrMagnitude +
                            2 * upper.magnitude * lower.magnitude * Mathf.Cos(airKnee * Mathf.Deg2Rad);
                        var landingLead = _tuning.PreserveJumpMovement ? Quaternion.Inverse(airFacing) *
                            Vector3.ClampMagnitude(Vector3.ProjectOnPlane(CenterVelocity, Vector3.up), _tuning.MaxSpeed) * _tuning.AirFootLeadSeconds : Vector3.zero;
                        // Leading with both feet during extension kicks the pelvis backwards.
                        // Reach toward the next contact only once the knees have tucked.
                        if (_launchSpeed > 0 && _tuning.JumpExtensionFraction > 0)
                        { landingLead *= ascent ? 0 : 1 - tuck; }
                        if (_launchSpeed > 0) { landingLead += stagger; }
                        // Include horizontal lead in the reach budget or forward travel straightens the knee.
                        origin.y = Mathf.Sqrt(Mathf.Max(.0001f, reachSquared - (landingLead - origin).sqrMagnitude));
                        var airBend = JointTargetMath.SolveBend(origin, landingLead, Vector3.forward, upper.magnitude, lower.magnitude, out var end);
                        var upperGoal = Quaternion.FromToRotation(upper, airBend - origin);
                        var lowerGoal = Quaternion.FromToRotation(lower, end - airBend);
                        DesiredRelative[hip] = Quaternion.Inverse(bodies[0].Rotation) * airFacing * upperGoal;
                        DesiredRelative[knee] = Quaternion.Inverse(upperGoal) * lowerGoal;
                        DesiredRelative[foot] = Quaternion.Inverse(bodies[knee].Rotation) * airFacing *
                            Quaternion.AngleAxis(10 * pushOff, Vector3.right);
                    }
                    else
                    {
                        DesiredRelative[hip] = Quaternion.AngleAxis(-12, Vector3.right);
                        DesiredRelative[knee] = Quaternion.AngleAxis(24, _rig.Bodies[knee].Axis);
                        DesiredRelative[foot] = Quaternion.Inverse(bodies[knee].Rotation) * legFacing;
                    }
                    continue;
                }
                var phase = Mathf.Repeat(_phase + side * .5f, 1);
                var swingFraction = _tuning.SwingPhaseFraction;
                var swingStartPhase = 1 - swingFraction;
                var swing = phase >= swingStartPhase && (stepping || _wasSwing[side]);
                var previousTarget = _wasSwing[side] ? FootTargets[side] : bodies[foot].Position;
                if (swing && !_wasSwing[side])
                {
                    // Rebase a partial arc on the measured paw and its remaining time.
                    _swingWindow[side] = resumeStride ? Mathf.Clamp((1 - phase + advance) / swingFraction, .001f, 1) : 1;
                    _swingStart[side] = bodies[foot].Position;
                    _lastSwingVelocity[side] = desiredVelocity;
                    _swingEnd[side] = bodies[0].Position + legFacing * (_footOffsets[side] - Vector3.right * inset) + travel * _tuning.StepLength * gaitAmount;
                    if (_tuning.SwingFootForceCap > 0)
                    {
                        // Instantaneous COM speed oscillates with the support leg. Sampling it at
                        // toe-off feeds that oscillation into alternating long/short touchdown goals.
                        var prediction = _tuning.UseContinuousGait ? desiredVelocity + Vector3.ProjectOnPlane(supportVelocity, Vector3.up) : Vector3.ProjectOnPlane(CenterVelocity, Vector3.up);
                        if (_tuning.UseContinuousGait && _tuning.TurnStepShortening > 0)
                        {
                            prediction -= desiredVelocity * (_tuning.TurnStepShortening * _turnDemand.magnitude);
                        }
                        _swingEnd[side] += prediction * (swingFraction / cadence);
                        if (_tuning.BackwardReachReduction > 0 && _tuning.UseContinuousGait)
                        {
                            // Reduce only the rearward part of the planned stride. Keep the
                            // lateral stance width and the motion of the support surface intact.
                            var forward = legFacing * Vector3.forward;
                            var swingSeconds = swingFraction / cadence;
                            var strideOffset = desiredVelocity * swingSeconds + travel * (_tuning.StepLength * gaitAmount);
                            var rearwardReach = Mathf.Max(0, -Vector3.Dot(strideOffset, forward));
                            _swingEnd[side] += forward * (rearwardReach * _tuning.BackwardReachReduction);
                        }
                    }
                    _swingEnd[side].y = groundY + _footGroundOffset[side];
                }
                if (swing)
                {
                    var t = (phase - swingStartPhase) / swingFraction;
                    if (_tuning.SwingSteering > 0)
                    {
                        var remainingSeconds = (1 - t) * swingFraction / stepRate;
                        // Update the remaining reach through braking, including the zero-speed crossing.
                        var previous = _lastSwingVelocity[side];
                        var turnDelta = _tuning.UseContinuousGait ? desiredVelocity - previous :
                            (desiredVelocity.normalized - previous.normalized) * Mathf.Min(previous.magnitude, desiredVelocity.magnitude);
                        _swingEnd[side] += turnDelta * (remainingSeconds * _tuning.SwingSteering);
                        _lastSwingVelocity[side] = desiredVelocity;
                    }
                    var window = _swingWindow[side];
                    t = Mathf.Clamp01(1 - (1 - t) / window);
                    var smooth = t * t * (3 - 2 * t);
                    var liftTime = t + _tuning.EarlyFootLift * t * (1 - t);
                    var lift = Mathf.Sin(liftTime * Mathf.PI);
                    if (_tuning.UseContinuousGait) { lift *= lift; }
                    // The trailing paw travels inward on a sidestep. Give it toe clearance
                    // as it gathers, blending continuously with direction and speed.
                    var lateral = Vector3.Dot(legFacing * Vector3.right, desiredVelocity) / Mathf.Max(.01f, _tuning.MaxSpeed);
                    var gather = Mathf.SmoothStep(0, 1, Mathf.InverseLerp(.15f, 1, side == 0 ? lateral : -lateral));
                    // A full-speed start needs its normal clearance immediately. On release,
                    // keep the current swing high enough to finish as the body slows down.
                    var pace = Mathf.Max(input.magnitude, Mathf.Clamp01(_speed / Mathf.Max(.01f, _tuning.MaxSpeed)));
                    // Shorten the vertical arc as the stride reverses. Keep enough
                    // clearance for the toe to pass through without dragging.
                    var walkLift = Mathf.SmoothStep(_tuning.SlowWalkLiftFraction, 1, Mathf.Lerp(pace, gaitAmount, _redirect));
                    var clearance = (_tuning.FootClearance + _tuning.StrafeLift * _strafeLiftBlend) * walkLift + _tuning.LateralGatherLift * gather;
                    FootTargets[side] = Vector3.Lerp(_swingStart[side], _swingEnd[side], smooth * window) +
                        Vector3.up * (lift * clearance * landingGait * window);
                    FootTargetVelocities[side] = (FootTargets[side] - previousTarget) / Mathf.Max(.001f, deltaTime);
                }
                else
                {
                    if (_wasSwing[side]) { _stance[side] = bodies[foot].Position; }
                    _stance[side] += supportVelocity * deltaTime;
                    if (_tuning.UseContinuousGait)
                    {
                        // Contact/friction owns the planted foot. Do not fight a stale virtual anchor
                        // after the physical sole has pivoted or shifted under the turning body.
                        _stance[side].x = bodies[foot].Position.x; _stance[side].z = bodies[foot].Position.z;
                    }
                    if (_tuning.SwingFootForceCap > 0) { _stance[side].y = groundY + _footGroundOffset[side]; }
                    FootTargets[side] = _stance[side];
                }
                _wasSwing[side] = swing;
                var a = bodies[hip].Position;
                var upperBind = _rig.Bodies[knee].Position - _rig.Bodies[hip].Position;
                var lowerBind = _rig.Bodies[foot].Position - _rig.Bodies[knee].Position;
                // A virtual planning origin maintains standing leg extension under load.
                // This is NOT a physical position write or root lift; finite joint torques must achieve it.
                // Swing is an actual-hip reach problem. Using the higher virtual standing origin
                // here commands extension into the floor instead of lifting the unloaded foot.
                if (_jumpPreparing && !swing)
                {
                    // Both legs share the same lowering distance from their physical starting hips.
                    // Independent equal-knee standing goals are incompatible with staggered running feet.
                    var lengthsSquared = upperBind.sqrMagnitude + lowerBind.sqrMagnitude;
                    var crossLength = 2 * upperBind.magnitude * lowerBind.magnitude;
                    var standingReach = Mathf.Sqrt(lengthsSquared + crossLength * Mathf.Cos(_tuning.StandingKneeDegrees * Mathf.Deg2Rad));
                    var crouchedReach = Mathf.Sqrt(lengthsSquared + crossLength * Mathf.Cos(_preparationKneeDegrees * Mathf.Deg2Rad));
                    a.y = _jumpHipHeight[side] - (standingReach - crouchedReach) * _jumpCompression;
                }
                else if (!swing)
                {
                    a.y = groundY + _footGroundOffset[side] + (_rig.Bodies[hip].Position.y - _rig.Bodies[foot].Position.y) - _tuning.StanceHeightReduction;
                    if (_tuning.UseStandingPose)
                    {
                        // Stand above the sole instead of teaching the target to follow a drifting hip.
                        // The knee angle supplies finite extension; locomotion retains actual-hip IK.
                        // This changes a virtual planning origin only, never a physical body position.
                        var upperLength = upperBind.magnitude; var lowerLength = lowerBind.magnitude;
                        var restBend = Mathf.Clamp(_tuning.StandingKneeDegrees + (side == 0 ? shift : -shift), 5, 30);
                        var reachSquared = upperLength * upperLength + lowerLength * lowerLength +
                            2 * upperLength * lowerLength * Mathf.Cos(restBend * Mathf.Deg2Rad);
                        var movingWeight = Mathf.SmoothStep(0, 1, _stancePace);
                        // Use the same nominal track at rest and at toe-off to avoid a
                        // lateral kick as the first loaded knee begins to bend.
                        var standingOrigin = FootTargets[side] + legFacing * Vector3.right *
                            (inset - bindSpread);
                        a.x = Mathf.Lerp(standingOrigin.x, a.x, movingWeight);
                        a.z = Mathf.Lerp(standingOrigin.z, a.z, movingWeight);
                        var planarOffset = Vector3.ProjectOnPlane(a - FootTargets[side], Vector3.up);
                        var heightSquared = reachSquared - planarOffset.sqrMagnitude;
                        if (heightSquared > 0)
                        {
                            var standingHeight = FootTargets[side].y + Mathf.Sqrt(heightSquared);
                            a.y = Mathf.Lerp(standingHeight, a.y, movingWeight);
                        }
                        if (followTravel && movingWeight > 0 && _impactYield <= 0)
                        {
                            // Account for the lower hip on the inside of a bank. Let the loaded
                            // knee absorb bounce relative to the platform through its joint drive.
                            var hipOffset = legFacing * (_rig.Bodies[hip].Position - _rig.Bodies[0].Position);
                            var bankHeight = -Vector3.Dot(Vector3.ProjectOnPlane(hipOffset, Vector3.up), balanceUp);
                            var verticalSpeed = CenterVelocity.y - supportVelocity.y;
                            var damping = verticalSpeed * _tuning.StanceDampingSeconds * Mathf.Abs(across);
                            damping = Mathf.Clamp(damping + verticalSpeed * .06f * posture.Guard, -.018f, .018f);
                            a.y += (bankHeight - damping) * movingWeight * landingGait;
                        }
                    }
                }
                var bend = JointTargetMath.SolveBend(a, FootTargets[side], legFacing * Vector3.forward, upperBind.magnitude, lowerBind.magnitude, out var target);
                var upperRotation = Quaternion.FromToRotation(legFacing * upperBind, bend - a) * legFacing;
                var lowerRotation = Quaternion.FromToRotation(legFacing * lowerBind, target - bend) * legFacing;
                if (_tuning.UseContinuousGait)
                {
                    var kneeSpec = _rig.Bodies[knee];
                    if (kneeLoad > 0)
                    {
                        // As the stride unloads, gather both knees under the hips. Leaving the
                        // trailing leg at its full stride angle twists the pelvis on push-off.
                        var loadedReach = upperBind + Quaternion.AngleAxis(_preparationKneeDegrees, kneeSpec.Axis) * lowerBind;
                        var planarOffset = legFacing * (Vector3.right * (inset - bindSpread) - stagger);
                        var height = Mathf.Sqrt(Mathf.Max(0, loadedReach.sqrMagnitude - planarOffset.sqrMagnitude));
                        a = Vector3.Lerp(a, FootTargets[side] + planarOffset + Vector3.up * height, kneeLoad);
                    }
                    upperRotation = JointTargetMath.SolveHingedLeg(a, FootTargets[side], legFacing, upperBind, lowerBind,
                        kneeSpec.Axis, kneeSpec.Limits.x + 3, kneeSpec.Limits.y - 3, out var kneeRotation, out var reachable);
                    lowerRotation = upperRotation * kneeRotation;
                    if (swing)
                    {
                        FootTargets[side] = reachable;
                        FootTargetVelocities[side] = (reachable - previousTarget) / Mathf.Max(.001f, deltaTime);
                    }
                }
                DesiredRelative[hip] = Quaternion.Inverse(bodies[0].Rotation) * upperRotation;
                DesiredRelative[knee] = Quaternion.Inverse(upperRotation) * lowerRotation;
                DesiredRelative[foot] = Quaternion.Inverse(lowerRotation) * legFacing;
                if (_tuning.UseStandingPose && !swing)
                {
                    // A planted sole follows a world-level goal through its measured parent.
                    // Planned shin rotation is not the physical shin rotation under load.
                    DesiredRelative[foot] = Quaternion.Slerp(Quaternion.Inverse(bodies[knee].Rotation) * legFacing,
                        DesiredRelative[foot], Mathf.SmoothStep(0, 1, gaitAmount));
                }
                if (_tuning.LevelMovingSoles)
                { DesiredRelative[foot] = Quaternion.Inverse(bodies[knee].Rotation) * legFacing; }
            }
            if (legBlend < 1)
            {
                for (var side = 0; side < 2; side++)
                {
                    var hip = _anatomy.Hip[side]; var knee = _anatomy.Knee[side];
                    DesiredRelative[hip] = Quaternion.Slerp(_fromHip[side], DesiredRelative[hip], legBlend);
                    DesiredRelative[knee] = Quaternion.Slerp(_fromKnee[side], DesiredRelative[knee], legBlend);
                }
            }
            for (var i = 1; i < 15; i++)
            {
                var body = _rig.Bodies[i];
                DesiredRelative[i] = JointTargetMath.Clamp(DesiredRelative[i], Quaternion.identity, _frames[i], body.Limits, body.Hinge, 3, out TargetClamped[i]);
            }
        }

        private void RecoverStance(MotionBodyState[] bodies, bool recoveryFloor, float tilt, float deltaTime)
        {
            _requestedVelocity = _turnDemand = Vector3.zero;
            _speed = _stancePace = 0;
            _wasSwing[0] = _wasSwing[1] = false;
            _downTime = recoveryFloor && _impactYield <= 0 ? _downTime + deltaTime : 0;
            if (_downTime < .4f || (RequireJumpToStand && !_standRequested)) { return; }

            State = MotionState.GettingUp;
            var pelvis = bodies[0];
            var up = pelvis.Rotation * Vector3.up;
            var axis = Vector3.Cross(up, Vector3.up);
            if (axis.sqrMagnitude < .0001f) { axis = pelvis.Rotation * Vector3.right; }
            // Align the ragdoll through finite joint drives and pelvis torque. Ground
            // reaction at the legs supplies the rise as the skeleton straightens.
            for (var i = 1; i < DesiredRelative.Length; i++) { DesiredRelative[i] = Quaternion.identity; }
            if (_tuning.UseContinuousGait)
            {
                // Regain support on flexed legs. The first live stride inherits this bend.
                for (var side = 0; side < 2; side++)
                {
                    var knee = _anatomy.Knee[side];
                    var flex = _tuning.MovingAirKneeDegrees;
                    DesiredRelative[_anatomy.Hip[side]] = Quaternion.AngleAxis(-flex * .5f, Vector3.right);
                    DesiredRelative[knee] = Quaternion.AngleAxis(flex, _rig.Bodies[knee].Axis);
                    DesiredRelative[_anatomy.Foot[side]] = Quaternion.AngleAxis(-flex * .5f, Vector3.right);
                }
            }
            var targetRate = axis.normalized * Mathf.Min(3f, tilt * Mathf.Deg2Rad * 8);
            // Ease the recovery torque near upright. A full-strength correction can
            // alternate every physics step and prevent the angular speed from settling.
            var gain = Mathf.SmoothStep(32f, 65f, Mathf.Clamp01(tilt / 12f));
            BalanceTorque = Vector3.ClampMagnitude((targetRate - pelvis.AngularVelocity) * gain,
                Mathf.Min(135f, _tuning.UprightTorque));
            if (!Grounded || tilt > 12 || pelvis.AngularVelocity.sqrMagnitude > 4) { return; }

            _falling = false;
            _standRequested = false;
            _downTime = _airTime = 0;
            _heading = Vector3.ProjectOnPlane(pelvis.Rotation * Vector3.forward, Vector3.up).normalized;
            _landingTime = .2f;
            _landingGaitTime = _tuning.LandingGaitSeconds;
            _wasGrounded = true;
            for (var side = 0; side < 2; side++)
            {
                _stance[side] = FootTargets[side] = bodies[_anatomy.Foot[side]].Position;
                FootTargetVelocities[side] = Vector3.zero;
            }
        }

        private const float JumpCooldown = .45f;

        private void LaunchJump()
        {
            // The crouch may still be moving down. Spend the same capped impulse budget
            // on reaching takeoff speed regardless of which paw was loaded.
            LaunchImpulse = Mathf.Clamp(12 * (_tuning.TakeoffSpeed - CenterVelocity.y), 0, _tuning.JumpImpulseCap);
            if (LaunchImpulse > 0)
            {
                _launchSpeed = Mathf.Max(0, CenterVelocity.y + LaunchImpulse / 12);
                AcceptedJumps++; _cooldown = JumpCooldown; Grounded = false; State = MotionState.Airborne;
            }
            else { RejectedJumps++; }
        }
    }
}
