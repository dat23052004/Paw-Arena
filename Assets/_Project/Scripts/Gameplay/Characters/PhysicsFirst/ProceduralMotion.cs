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
        public enum MotionState { Idle, Run, Airborne, Landing, Falling, Passive }
        private readonly CharacterRigProfile _rig;
        private readonly ExperimentalMotionProfile _tuning;
        private readonly MotionAnatomy _anatomy;
        private readonly Quaternion[] _frames = new Quaternion[15];
        private readonly Vector3[] _stance = new Vector3[2];
        private readonly Vector3[] _swingStart = new Vector3[2];
        private readonly Vector3[] _swingEnd = new Vector3[2];
        private readonly bool[] _wasSwing = new bool[2];
        private readonly Vector3[] _footOffsets = new Vector3[2];
        private readonly float[] _footGroundOffset = new float[2];
        private Vector3 _heading = Vector3.forward;
        private Vector3 _motorIntegral;
        private float _phase, _speed, _cooldown, _airTime, _landingTime, _impactYield;
        private bool _wasGrounded, _falling;
        public readonly Quaternion[] DesiredRelative = new Quaternion[15];
        public readonly Vector3[] FootTargets = new Vector3[2];
        public readonly bool[] TargetClamped = new bool[15];
        public MotionState State { get; private set; }
        public Vector3 MotorForce { get; private set; }
        public Vector3 BalanceTorque { get; private set; }
        public Vector3 CenterOfMass { get; private set; }
        public Vector3 CenterVelocity { get; private set; }
        public float LaunchImpulse { get; private set; }
        public float GaitPhase => _phase;
        public float DesiredSpeed => _speed;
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
            _motorIntegral = Vector3.zero;
            _falling = _wasGrounded = Grounded = false;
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
            }
            State = MotionState.Idle;
        }

        public void YieldToImpact() { _impactYield = .25f; }

        public void Tick(MotionBodyState[] bodies, Vector2 movement, bool jumpEdge, bool supported,
            Vector3 supportVelocity, float groundY, float deltaTime, bool active, Vector3 supportCenter = default, bool faceMovement = true)
        {
            MotorForce = BalanceTorque = Vector3.zero; LaunchImpulse = 0;
            CenterOfMass = CenterVelocity = Vector3.zero;
            for (var i = 0; i < 15; i++)
            {
                CenterOfMass += bodies[i].CenterOfMass * (_rig.Bodies[i].Mass / 12);
                CenterVelocity += bodies[i].Velocity * (_rig.Bodies[i].Mass / 12);
            }
            _cooldown = Mathf.Max(0, _cooldown - deltaTime);
            _impactYield = Mathf.Max(0, _impactYield - deltaTime);
            Grounded = supported && !(State == MotionState.Airborne && CenterVelocity.y > .5f);
            if (!active) { _motorIntegral = Vector3.zero; State = MotionState.Passive; return; }
            var tilt = Vector3.Angle(bodies[0].Rotation * Vector3.up, Vector3.up);
            if (tilt > _tuning.FallAngle) { _falling = true; }
            if (_falling)
            {
                State = MotionState.Falling;
                _motorIntegral = Vector3.zero;
                if (jumpEdge) { RejectedJumps++; }
                return;
            }
            if (Grounded && !_wasGrounded && _airTime > .12f)
            {
                _landingTime = .2f;
                for (var side = 0; side < 2; side++)
                { _stance[side] = bodies[_anatomy.Foot[side]].Position; _wasSwing[side] = false; }
            }
            _airTime = Grounded ? 0 : _airTime + deltaTime;
            _landingTime = Mathf.Max(0, _landingTime - deltaTime);
            _wasGrounded = Grounded;
            var input = Vector2.ClampMagnitude(movement, 1);
            var move = new Vector3(input.x, 0, input.y);
            _speed = Mathf.MoveTowards(_speed, input.magnitude * _tuning.MaxSpeed, deltaTime * _tuning.MaxSpeed / _tuning.ResponseSeconds);
            if (faceMovement && move.sqrMagnitude > .001f)
            { _heading = Vector3.RotateTowards(_heading, move.normalized, 2 * deltaTime, 0).normalized; }
            var facing = Quaternion.LookRotation(_heading, Vector3.up);
            State = !Grounded ? MotionState.Airborne : _landingTime > 0 ? MotionState.Landing : _speed > .05f ? MotionState.Run : MotionState.Idle;

            if (jumpEdge)
            {
                if (Grounded && _cooldown <= 0)
                {
                    LaunchImpulse = Mathf.Clamp(12 * (_tuning.TakeoffSpeed - Mathf.Max(0, CenterVelocity.y)), 0, _tuning.JumpImpulseCap);
                    if (LaunchImpulse > 0) { AcceptedJumps++; _cooldown = .45f; Grounded = false; State = MotionState.Airborne; }
                    else { RejectedJumps++; }
                }
                else { RejectedJumps++; }
            }

            var relativeVelocity = Vector3.ProjectOnPlane(CenterVelocity - supportVelocity, Vector3.up);
            var desiredVelocity = (faceMovement ? _heading : move.normalized) * _speed;
            var travel = desiredVelocity.sqrMagnitude > .001f ? desiredVelocity.normalized : _heading;
            var forceCap = Grounded ? _tuning.MotorForce : _tuning.AirForce;
            if (_impactYield > 0) { forceCap *= .15f; }
            var velocityError = desiredVelocity - relativeVelocity;
            var planarForce = 12 * velocityError / _tuning.ResponseSeconds;
            if (Grounded && input.sqrMagnitude > .001f && _impactYield <= 0)
            {
                // Integral compensation removes steady contact drag without increasing the force cap.
                // Conditional integration prevents accumulation while pushing against an obstacle.
                var proposed = Vector3.ClampMagnitude(_motorIntegral + velocityError * (_tuning.MotorIntegralGain * deltaTime), forceCap);
                if ((planarForce + proposed).magnitude <= forceCap || Vector3.Dot(velocityError, _motorIntegral) < 0)
                { _motorIntegral = proposed; }
            }
            else { _motorIntegral = Vector3.zero; }
            planarForce += _motorIntegral;
            // Finite horizontal assistance only: center COM above real support when stopping/idle.
            // No vertical support force, position teleport, or hidden kinematic anchor.
            if (Grounded && _speed < .1f)
            { planarForce += Vector3.ProjectOnPlane(supportCenter - CenterOfMass, Vector3.up) * _tuning.SupportCenterStiffness; }
            MotorForce = Vector3.ClampMagnitude(planarForce, forceCap);
            var up = bodies[0].Rotation * Vector3.up;
            var upright = Vector3.Cross(up, Vector3.up) * _tuning.UprightStiffness - Vector3.ProjectOnPlane(bodies[0].AngularVelocity, Vector3.up) * _tuning.UprightDamping;
            var actualForward = Vector3.ProjectOnPlane(bodies[0].Rotation * Vector3.forward, Vector3.up).normalized;
            var headingError = Vector3.SignedAngle(actualForward, _heading, Vector3.up) * Mathf.Deg2Rad;
            var yaw = Mathf.Clamp(headingError * 25 - bodies[0].AngularVelocity.y * 6, -_tuning.TurnTorque, _tuning.TurnTorque);
            BalanceTorque = Vector3.ClampMagnitude(upright, _tuning.UprightTorque) * (Grounded ? 1 : _tuning.AirBalanceFraction) + Vector3.up * yaw * (Grounded ? 1 : .1f);

            for (var i = 1; i < 15; i++) { DesiredRelative[i] = Quaternion.identity; }
            // Rest attraction only. Arm swing is produced by gravity/inertia, never a gait sine wave.
            for (var side = 0; side < 2; side++)
            {
                var upper = _anatomy.UpperArm[side]; var lower = _anatomy.LowerArm[side];
                var bindDirection = (_rig.Bodies[lower].Position - _rig.Bodies[upper].Position).normalized;
                DesiredRelative[upper] = Quaternion.FromToRotation(bindDirection, new Vector3(side == 0 ? -.15f : .15f, -1, .05f).normalized);
                DesiredRelative[lower] = Quaternion.AngleAxis(10, _rig.Bodies[lower].Axis);
            }
            // Idle drift must not start an unrequested locomotion cycle. Reactive recovery steps are a separate unmet feature.
            var gaitAmount = Mathf.Clamp01(_speed / Mathf.Max(.01f, _tuning.MaxSpeed));
            if (Grounded && (gaitAmount > .04f || _wasSwing[0] || _wasSwing[1]))
            { _phase = Mathf.Repeat(_phase + deltaTime * _tuning.Cadence * Mathf.Lerp(.5f, 1, gaitAmount), 1); }
            for (var side = 0; side < 2; side++)
            {
                var hip = _anatomy.Hip[side]; var knee = _anatomy.Knee[side]; var foot = _anatomy.Foot[side];
                if (!Grounded)
                {
                    DesiredRelative[hip] = Quaternion.AngleAxis(-12, Vector3.right);
                    DesiredRelative[knee] = Quaternion.AngleAxis(24, _rig.Bodies[knee].Axis);
                    continue;
                }
                var phase = Mathf.Repeat(_phase + side * .5f, 1);
                var swing = phase >= .6f && (gaitAmount > .04f || _wasSwing[side]);
                if (swing && !_wasSwing[side])
                {
                    _swingStart[side] = bodies[foot].Position;
                    _swingEnd[side] = bodies[0].Position + facing * _footOffsets[side] + travel * _tuning.StepLength * gaitAmount;
                    if (_tuning.SwingFootForceCap > 0)
                    { _swingEnd[side] += Vector3.ProjectOnPlane(CenterVelocity, Vector3.up) * (.4f / _tuning.Cadence); }
                    _swingEnd[side].y = groundY + _footGroundOffset[side];
                }
                if (swing)
                {
                    var t = (phase - .6f) / .4f;
                    var smooth = t * t * (3 - 2 * t);
                    FootTargets[side] = Vector3.Lerp(_swingStart[side], _swingEnd[side], smooth) + Vector3.up * (Mathf.Sin(t * Mathf.PI) * _tuning.FootClearance);
                }
                else
                {
                    if (_wasSwing[side]) { _stance[side] = bodies[foot].Position; }
                    _stance[side] += supportVelocity * deltaTime;
                    if (_tuning.SwingFootForceCap > 0) { _stance[side].y = groundY + _footGroundOffset[side]; }
                    FootTargets[side] = _stance[side];
                }
                _wasSwing[side] = swing;
                var a = bodies[hip].Position;
                // A virtual planning origin maintains standing leg extension under load.
                // This is NOT a physical position write or root lift; finite joint torques must achieve it.
                // Swing is an actual-hip reach problem. Using the higher virtual standing origin
                // here commands extension into the floor instead of lifting the unloaded foot.
                if (!swing)
                { a.y = groundY + _footGroundOffset[side] + (_rig.Bodies[hip].Position.y - _rig.Bodies[foot].Position.y) - .015f; }
                var upperBind = _rig.Bodies[knee].Position - _rig.Bodies[hip].Position;
                var lowerBind = _rig.Bodies[foot].Position - _rig.Bodies[knee].Position;
                var bend = JointTargetMath.SolveBend(a, FootTargets[side], facing * Vector3.forward, upperBind.magnitude, lowerBind.magnitude, out var target);
                var upperRotation = Quaternion.FromToRotation(facing * upperBind, bend - a) * facing;
                var lowerRotation = Quaternion.FromToRotation(facing * lowerBind, target - bend) * facing;
                DesiredRelative[hip] = Quaternion.Inverse(bodies[0].Rotation) * upperRotation;
                DesiredRelative[knee] = Quaternion.Inverse(upperRotation) * lowerRotation;
                DesiredRelative[foot] = Quaternion.Inverse(lowerRotation) * facing;
            }
            for (var i = 1; i < 15; i++)
            {
                var body = _rig.Bodies[i];
                DesiredRelative[i] = JointTargetMath.Clamp(DesiredRelative[i], Quaternion.identity, _frames[i], body.Limits, body.Hinge, 3, out TargetClamped[i]);
            }
        }
    }
}
