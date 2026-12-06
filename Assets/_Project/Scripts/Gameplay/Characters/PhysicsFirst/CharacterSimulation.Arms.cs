using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace PawArena.Gameplay.Characters.PhysicsFirst
{
    public sealed partial class CharacterSimulation
    {
        [SerializeField] private ArmActionProfile _armProfile;
        private readonly ArmActionState[] _arms = new ArmActionState[2];
        private readonly bool[] _grabHeld = new bool[2], _punchPending = new bool[2], _rearmGrip = new bool[2];
        private readonly double[] _punchTime = new double[2];
        private readonly Vector3[] _handTargets = new Vector3[2];
        private const int ContactsPerHand = 16;
        private readonly HandContact[,] _handContacts = new HandContact[2, ContactsPerHand];
        private readonly int[] _handContactCounts = new int[2];
        private readonly ulong[] _handContactTicks = new ulong[2];
        private readonly Grip[] _grips = { new(), new() };
        private readonly List<CharacterSimulation> _incomingGripHolders = new();
        private readonly Collider[] _reachCandidates = new Collider[64];
        private bool _liftHeld;
        private uint _nextGrip;
        public event Action<int, uint, int> PunchHit;
        public event Action<int, uint, string> GripClosed;
        public int AcceptedPunchHits { get; private set; }
        public uint ContactBufferOverflows { get; private set; }
        public float HeldMass { get; private set; }
        public int ActiveGripCount => (_grips[0].Joint != null ? 1 : 0) + (_grips[1].Joint != null ? 1 : 0);
        public ArmActionState Arm(int side) => _arms[side];
        public Vector3 HandTarget(int side) => _handTargets[side];
        public bool HasGrip(int side) => _grips[side].Joint != null;
        public string GripBodyName(int side) => HasGrip(side) ? _grips[side].Body.name : string.Empty;
        public float GripSeparation(int side)
        {
            var grip = _grips[side];
            if (grip.Joint == null || grip.Body == null) { return 0; }
            var hand = _bodies[_motionAnatomy.Hand[side]];
            return Vector3.Distance(hand.position + hand.rotation * grip.Joint.anchor,
                grip.Body.position + grip.Body.rotation * grip.Joint.connectedAnchor);
        }
        private struct HandContact
        {
            public Rigidbody Body; public Collider Collider; public Vector3 Point; public float Speed;
            public CharacterSimulation Actor; public PhysicalGrabbable Prop; public uint Generation, Strike;
            public ulong Tick; public bool DuringStrike;
        }
        private sealed class Grip
        {
            public ConfigurableJoint Joint; public Rigidbody Body; public CharacterSimulation Actor;
            public PhysicalGrabbable Prop; public uint Generation, Id; public float SeparationTime;
            public Vector3 HoldOffset;
        }
        private void InitializeArms()
        {
            if (_armProfile == null || _motion == null) { return; }
            _armProfile.Validate();
            for (var side = 0; side < 2; side++) { _arms[side] = new ArmActionState(_armProfile); }
        }
        private void ClearArms()
        {
            // Reset/despawn must release other actors' joints before moving any target body.
            while (_incomingGripHolders.Count > 0)
            {
                var holder = _incomingGripHolders[_incomingGripHolders.Count - 1];
                _incomingGripHolders.RemoveAt(_incomingGripHolders.Count - 1);
                if (holder == null) { continue; }
                for (var side = 0; side < 2; side++)
                { if (holder._grips[side].Actor == this) { holder.CloseGrip(side, "TargetLifecycle"); } }
            }
            for (var side = 0; side < 2; side++)
            {
                CloseGrip(side, "Lifecycle"); _arms[side]?.Reset();
                _grabHeld[side] = _punchPending[side] = _rearmGrip[side] = false;
                for (var i = 0; i < ContactsPerHand; i++) { _handContacts[side, i] = default; }
                _handContactCounts[side] = 0;
                if (_motionAnatomy != null) { _handTargets[side] = _bodies[_motionAnatomy.Hand[side]].position; }
            }
            _liftHeld = false;
            HeldMass = 0;
        }
        public bool RequestPunch(int side)
        {
            if (side < 0 || side > 1 || _arms[side] == null || !MotionActive || !isActiveAndEnabled || _punchPending[side]) { return false; }
            _punchPending[side] = true; _punchTime[side] = Time.realtimeSinceStartupAsDouble; return true;
        }
        public void SetGrabIntent(int side, bool held)
        { if (side >= 0 && side < 2) { _grabHeld[side] = held; if (!held) { _rearmGrip[side] = false; } } }
        public void SetLiftIntent(bool held) { _liftHeld = held; }
        public void RecordHandContact(int side, Rigidbody body, Collider collider, Vector3 point, float speed,
            CharacterSimulation actor, PhysicalGrabbable prop)
        {
            if (side < 0 || side > 1 || _arms[side] == null || actor == this || body == null || collider == null ||
                !float.IsFinite(speed) || !CharacterRigProfile.Finite(point)) { return; }
            if (_handContactTicks[side] != PhysicsTick) { _handContactCounts[side] = 0; _handContactTicks[side] = PhysicsTick; }
            var index = _handContactCounts[side];
            for (var i = 0; i < _handContactCounts[side]; i++)
            { if (_handContacts[side, i].Collider == collider) { index = i; speed = Mathf.Max(speed, _handContacts[side, i].Speed); break; } }
            if (index == ContactsPerHand) { ContactBufferOverflows++; return; }
            if (index == _handContactCounts[side]) { _handContactCounts[side]++; }
            _handContacts[side, index] = new HandContact { Body = body, Collider = collider, Point = point, Speed = speed,
                Actor = actor, Prop = prop, Generation = actor != null ? actor.Generation : prop != null ? prop.Generation : 0,
                Tick = PhysicsTick, Strike = _arms[side].StrikeId, DuringStrike = _arms[side].State == ArmActionState.Phase.PunchStrike };
        }
        private bool ContactIsCurrent(HandContact contact) => contact.Body != null && contact.Collider != null &&
            contact.Collider.enabled && contact.Body.gameObject.activeInHierarchy && PhysicsTick - contact.Tick <= 1 &&
            (contact.Actor != null ? contact.Actor.isActiveAndEnabled && !contact.Actor.PhysicsFaulted && contact.Actor.Generation == contact.Generation :
                contact.Prop != null && contact.Prop.isActiveAndEnabled && contact.Prop.Generation == contact.Generation);
        private void StepArms(float dt, bool active)
        {
            if (_armProfile == null || _arms[0] == null) { return; }
            var sameObject = HasGrip(0) && HasGrip(1) && SameGripTarget(_grips[0], _grips[1]);
            var allowLift = _liftHeld && (ActiveGripCount == 1 || sameObject);
            for (var side = 0; side < 2; side++)
            {
                var grip = _grips[side]; var hand = _bodies[_motionAnatomy.Hand[side]];
                if (grip.Id != 0)
                {
                    var invalid = grip.Body == null || !grip.Body.gameObject.activeInHierarchy || grip.Body.isKinematic ||
                        grip.Joint == null || (grip.Actor != null ? !grip.Actor.isActiveAndEnabled || grip.Actor.Generation != grip.Generation :
                        grip.Prop == null || !grip.Prop.isActiveAndEnabled || grip.Prop.Generation != grip.Generation);
                    if (invalid || !active || !_grabHeld[side])
                    { if (invalid || !active) { _rearmGrip[side] = true; } CloseGrip(side, invalid ? "InvalidOrBroken" : !active ? "Disabled" : "Released"); }
                    else
                    {
                        var separation = Vector3.Distance(hand.position + hand.rotation * grip.Joint.anchor,
                            grip.Body.position + grip.Body.rotation * grip.Joint.connectedAnchor);
                        grip.SeparationTime = separation > _armProfile.GripSeparation ? grip.SeparationTime + dt : 0;
                        if (separation > Mathf.Max(.2f, _armProfile.GripSeparation * 3) || grip.SeparationTime >= _armProfile.GripBreakSeconds)
                        { _rearmGrip[side] = true; CloseGrip(side, "SeparationBreak"); }
                    }
                }
                var candidate = -1;
                for (var i = 0; i < _handContactCounts[side]; i++)
                {
                    var contact = _handContacts[side, i];
                    if (!ContactIsCurrent(contact)) { continue; }
                    if (candidate < 0 || contact.Collider.GetInstanceID() < _handContacts[side, candidate].Collider.GetInstanceID()) { candidate = i; }
                    var actorId = contact.Actor != null ? contact.Actor.GetInstanceID() : contact.Prop != null ? contact.Prop.GetInstanceID() : contact.Body.GetInstanceID();
                    // A contact made during windup must not become a hit after the next state transition.
                    if (active && contact.DuringStrike && _arms[side].TryHit(actorId, contact.Strike, contact.Speed))
                    { AcceptedPunchHits++; PunchHit?.Invoke(side, contact.Strike, actorId); }
                }
                var punch = _punchPending[side] && Time.realtimeSinceStartupAsDouble - _punchTime[side] <= .15;
                _punchPending[side] = false;
                // An idle arm has travelled with the character. Seed its next trajectory from
                // the actual hand, never from a stale world-space spawn or previous action target.
                if (_arms[side].Strength <= 0 && !HasGrip(side)) { _handTargets[side] = hand.position; }
                _arms[side].Tick(active, punch, _grabHeld[side], HasGrip(side), allowLift, dt);
                if (candidate >= 0 && active && _arms[side].CanAcquire && !_rearmGrip[side] && _grabHeld[side]) { AcquireGrip(side, _handContacts[side, candidate]); }
                if (!active) { continue; }
                PlanArm(side, dt, allowLift && HasGrip(side), sameObject);
            }
            HeldMass = 0;
            for (var side = 0; side < 2; side++)
            {
                var grip = _grips[side];
                if (!HasGrip(side) || grip.Body == null) { continue; }
                var shared = HasGrip(1 - side) && SameGripTarget(_grips[1 - side], grip);
                if (!shared || side == 0) { HeldMass += grip.Actor != null ? 12 : grip.Body.mass; }
                // Shared object gets one total linear effort budget, not twice the one-hand budget.
                var factor = shared ? .5f : 1;
                var drive = new JointDrive { positionSpring = _armProfile.GripSpring * factor, positionDamper = _armProfile.GripDamping * factor,
                    maximumForce = _armProfile.GripForceCap * factor, useAcceleration = false };
                grip.Joint.xDrive = grip.Joint.yDrive = grip.Joint.zDrive = drive;
            }
        }
        private void AcquireGrip(int side, HandContact contact)
        {
            if (HasGrip(side) || contact.Body == null || contact.Body.isKinematic || !contact.Body.gameObject.activeInHierarchy ||
                (contact.Actor != null ? !contact.Actor.isActiveAndEnabled || contact.Actor.PhysicsFaulted || contact.Actor.Generation != contact.Generation :
                contact.Prop == null || !contact.Prop.isActiveAndEnabled || contact.Prop.Generation != contact.Generation)) { return; }
            var index = _motionAnatomy.Hand[side]; var hand = _bodies[index];
            if (Vector3.Distance(_colliders[index].ClosestPoint(contact.Point), contact.Point) > .025f ||
                Vector3.Distance(contact.Collider.ClosestPoint(contact.Point), contact.Point) > .025f) { return; }
            var joint = hand.gameObject.AddComponent<ConfigurableJoint>();
            joint.autoConfigureConnectedAnchor = false; joint.connectedBody = contact.Body;
            joint.anchor = Quaternion.Inverse(hand.rotation) * (contact.Point - hand.position);
            joint.connectedAnchor = Quaternion.Inverse(contact.Body.rotation) * (contact.Point - contact.Body.position);
            joint.xMotion = joint.yMotion = joint.zMotion = ConfigurableJointMotion.Free;
            joint.angularXMotion = joint.angularYMotion = joint.angularZMotion = ConfigurableJointMotion.Free;
            var drive = new JointDrive { positionSpring = _armProfile.GripSpring, positionDamper = _armProfile.GripDamping,
                maximumForce = _armProfile.GripForceCap, useAcceleration = false };
            joint.xDrive = joint.yDrive = joint.zDrive = drive;
            // No angular orientation demand: a soft ball-grip avoids conflicting two-hand orientation loops.
            joint.breakForce = _armProfile.GripBreakForce; joint.breakTorque = _armProfile.GripBreakTorque;
            joint.projectionMode = JointProjectionMode.None; joint.enableCollision = false;
            // Two physical hands close a loop through two articulated bodies. Keep preprocessing
            // off on these optional playable grip edges; structural joints retain their authored setting.
            if (_armProfile.CharacterReachAssist) { joint.enablePreprocessing = false; }
            // Unity owns connected-pair collision exclusion while this joint exists; no global IgnoreCollision state.
            var grip = _grips[side]; grip.Joint = joint; grip.Body = contact.Body; grip.Actor = contact.Actor;
            grip.Prop = contact.Prop; grip.Generation = contact.Generation; grip.Id = ++_nextGrip; grip.SeparationTime = 0;
            grip.HoldOffset = Quaternion.Inverse(GripFacing()) * (contact.Point - _bodies[0].position);
            if (grip.Actor != null && !grip.Actor._incomingGripHolders.Contains(this)) { grip.Actor._incomingGripHolders.Add(this); }
        }
        private void CloseGrip(int side, string reason)
        {
            var grip = _grips[side]; if (grip.Id == 0) { return; }
            var actor = grip.Actor;
            var id = grip.Id;
            if (grip.Joint != null)
            {
                // Make inert immediately, even if Destroy is deferred until end of render frame.
                grip.Joint.xDrive = grip.Joint.yDrive = grip.Joint.zDrive = default;
                grip.Joint.enableCollision = true; grip.Joint.connectedBody = null;
                if (Application.isPlaying) { Destroy(grip.Joint); } else { DestroyImmediate(grip.Joint); }
            }
            grip.Joint = null; grip.Body = null; grip.Actor = null; grip.Prop = null; grip.Id = 0;
            if (actor != null && _grips[1 - side].Actor != actor) { actor._incomingGripHolders.Remove(this); }
            GripClosed?.Invoke(side, id, reason);
        }
        private static bool SameGripTarget(Grip a, Grip b) => a.Actor != null && b.Actor != null ? a.Actor == b.Actor : a.Body == b.Body;
        private void PlanArm(int side, float dt, bool lift, bool coordinated)
        {
            var arm = _arms[side];
            if (arm.Strength <= 0) { return; }
            var upper = _motionAnatomy.UpperArm[side]; var lower = _motionAnatomy.LowerArm[side]; var hand = _motionAnatomy.Hand[side];
            var torso = _bodies[1]; var shoulder = _bodies[upper].position;
            var forward = torso.rotation * Vector3.forward; var down = torso.rotation * Vector3.down;
            var outward = torso.rotation * (side == 0 ? Vector3.left : Vector3.right);
            var reach = _armProfile.ReachMetres;
            if (arm.State == ArmActionState.Phase.PunchWindup) { reach = .2f; }
            if (arm.State == ArmActionState.Phase.PunchStrike) { reach = Mathf.Lerp(.2f, _armProfile.ReachMetres + .1f, Mathf.Clamp01(arm.Progress / .65f)); }
            var target = shoulder + forward * reach + down * .12f + outward * .025f;
            if (_armProfile.CharacterReachAssist && !HasGrip(side) &&
                (arm.State == ArmActionState.Phase.GrabReach || arm.State == ArmActionState.Phase.PunchWindup || arm.State == ArmActionState.Phase.PunchStrike))
            {
                if (TryCharacterReach(shoulder, forward, shoulder + forward * _armProfile.ReachMetres + down * .12f,
                    arm.State != ArmActionState.Phase.GrabReach, out var surface))
                {
                    var handCenter = _bodies[hand].rotation * _profile.Bodies[hand].Center;
                    target = arm.State == ArmActionState.Phase.GrabReach ? surface - handCenter :
                        shoulder + (surface - shoulder).normalized * reach - handCenter;
                    if (arm.State == ArmActionState.Phase.GrabReach && _bodies[hand].position.y < surface.y - .15f)
                    { target = shoulder + forward * .12f + down * .15f + outward * .025f; }
                }
            }
            if (_armProfile.CharacterReachAssist && HasGrip(side))
            {
                // Keep the acquired grasp in the holder's frame; grabbing a low body must not
                // silently become a lift. Only the explicit lift modifier raises this target.
                var offset = _grips[side].HoldOffset;
                var separation = Vector3.zero;
                if (coordinated && HasGrip(0) && HasGrip(1) && SameGripTarget(_grips[0], _grips[1]))
                {
                    offset = (_grips[0].HoldOffset + _grips[1].HoldOffset) * .5f;
                    var leftPoint = _grips[0].Body.position + _grips[0].Body.rotation * _grips[0].Joint.connectedAnchor;
                    var rightPoint = _grips[1].Body.position + _grips[1].Body.rotation * _grips[1].Joint.connectedAnchor;
                    separation = (side == 0 ? leftPoint : rightPoint) - (leftPoint + rightPoint) * .5f;
                }
                // Preserve contact distance during drag; pulling both torsos together traps passive limbs.
                if (lift) { offset.z = Mathf.Min(offset.z, .55f); }
                target = _bodies[0].position + GripFacing() * offset + separation - _bodies[hand].rotation * _grips[side].Joint.anchor;
            }
            else if (coordinated && HasGrip(0) && HasGrip(1) && SameGripTarget(_grips[0], _grips[1]))
            {
                var leftPoint = _grips[0].Body.position + _grips[0].Body.rotation * _grips[0].Joint.connectedAnchor;
                var rightPoint = _grips[1].Body.position + _grips[1].Body.rotation * _grips[1].Joint.connectedAnchor;
                var separation = (side == 0 ? leftPoint : rightPoint) - (leftPoint + rightPoint) * .5f;
                var shoulders = (_bodies[_motionAnatomy.UpperArm[0]].position + _bodies[_motionAnatomy.UpperArm[1]].position) * .5f;
                target = shoulders + forward * reach + down * .12f + separation - _bodies[hand].rotation * _grips[side].Joint.anchor;
            }
            if (lift) { target += Vector3.up * (_armProfile.LiftHeightMetres / (_armProfile.CharacterReachAssist ? 1 : Mathf.Max(1, HeldMass / 6))); }
            _handTargets[side] = Vector3.MoveTowards(_handTargets[side], target, (lift ? _armProfile.LiftTargetSpeed : _armProfile.HandTargetSpeed) * dt);
            var a = _profile.Bodies[lower].Position - _profile.Bodies[upper].Position;
            var b = _profile.Bodies[hand].Position - _profile.Bodies[lower].Position;
            var bend = JointTargetMath.SolveBend(shoulder, _handTargets[side], down + outward * .5f, a.magnitude, b.magnitude, out var endpoint);
            var upperRotation = Quaternion.FromToRotation(torso.rotation * a, bend - shoulder) * torso.rotation;
            // Align bend normal with the authored hinge; avoids IK plane twist producing locked-axis error.
            var expectedAxis = upperRotation * _profile.Bodies[lower].Axis;
            var actualAxis = Vector3.Cross(bend - shoulder, endpoint - bend).normalized;
            if (actualAxis.sqrMagnitude > .1f)
            { upperRotation = Quaternion.AngleAxis(Vector3.SignedAngle(expectedAxis, actualAxis, (bend - shoulder).normalized), (bend - shoulder).normalized) * upperRotation; }
            var lowerRotation = Quaternion.FromToRotation(upperRotation * b, endpoint - bend) * upperRotation;
            ResolveArmTarget(upper, Quaternion.Inverse(torso.rotation) * upperRotation, arm.Strength);
            ResolveArmTarget(lower, Quaternion.Inverse(upperRotation) * lowerRotation, arm.Strength);
            ResolveArmTarget(hand, Quaternion.identity, arm.Strength);
        }
        private bool TryCharacterReach(Vector3 shoulder, Vector3 forward, Vector3 nominal, bool punch, out Vector3 point)
        {
            point = nominal; var best = float.PositiveInfinity;
            var count = gameObject.scene.GetPhysicsScene().OverlapSphere(shoulder, _armProfile.ReachMetres + .6f,
                _reachCandidates, ~0, QueryTriggerInteraction.Ignore);
            for (var i = 0; i < count; i++)
            {
                var candidate = _reachCandidates[i]; var body = candidate.attachedRigidbody;
                if (body == null || body.isKinematic) { continue; }
                var actor = body.GetComponentInParent<CharacterSimulation>();
                if (actor == null || actor == this || !actor.isActiveAndEnabled || actor.PhysicsFaulted) { continue; }
                if (punch && body.name != "UpperTorso" && body.name != "Head") { continue; }
                var surface = candidate.ClosestPoint(nominal);
                if (punch)
                {
                    var aim = candidate.bounds.center;
                    aim.y = Mathf.Clamp(nominal.y, candidate.bounds.min.y + .05f, candidate.bounds.max.y - .05f);
                    surface = candidate.ClosestPoint(aim - forward);
                }
                var offset = surface - shoulder;
                if (offset.magnitude > _armProfile.ReachMetres + (punch ? .6f : .2f) || Vector3.Dot(offset, forward) < .05f) { continue; }
                var score = (surface - nominal).sqrMagnitude + (body.name == "UpperTorso" || body.name == "Pelvis" ? 0 : .1f);
                if (score >= best) { continue; }
                best = score; point = surface;
            }
            // This is a read-only aim target. Only a later real hand collision can acquire a grip or score a hit.
            return float.IsFinite(best);
        }
        private Quaternion GripFacing()
        {
            var forward = Vector3.ProjectOnPlane(_bodies[0].rotation * Vector3.forward, Vector3.up);
            return forward.sqrMagnitude > .001f ? Quaternion.LookRotation(forward, Vector3.up) : Quaternion.identity;
        }
        private void ApplyArmMuscles()
        {
            if (_armProfile == null || _armProfile.HandMuscleForceCap <= 0) { return; }
            for (var side = 0; side < 2; side++)
            {
                if (_arms[side] == null || _arms[side].Strength <= 0) { continue; }
                var hand = _bodies[_motionAnatomy.Hand[side]]; var torso = _bodies[1];
                var cap = _armProfile.HandMuscleForceCap * (HasGrip(side) && !_liftHeld ? .6f : 1);
                var force = Vector3.ClampMagnitude((_handTargets[side] - hand.position) * _armProfile.HandMuscleStiffness -
                    (hand.linearVelocity - torso.linearVelocity) * _armProfile.HandMuscleDamping,
                    cap) * (_arms[side].Strength * _activation);
                hand.AddForce(force, ForceMode.Force);
                // Internal actuator: its equal opposite reaction loads the holder's torso and legs.
                torso.AddForceAtPosition(-force, hand.worldCenterOfMass, ForceMode.Force);
            }
        }
        private void ResolveArmTarget(int index, Quaternion target, float strength)
        {
            var spec = _profile.Bodies[index];
            target = Quaternion.Slerp(_motion.DesiredRelative[index], target, strength);
            _motion.DesiredRelative[index] = JointTargetMath.Clamp(target, Quaternion.identity, _jointFrames[index - 1], spec.Limits, spec.Hinge, 3, out _motion.TargetClamped[index]);
        }
        private ExperimentalMotionProfile.Muscle ArmMuscle(int body, ExperimentalMotionProfile.Muscle relaxed)
        {
            if (_armProfile == null) { return relaxed; }
            for (var side = 0; side < 2; side++)
            {
                if (_arms[side] == null) { continue; }
                var upper = body == _motionAnatomy.UpperArm[side]; var lower = body == _motionAnatomy.LowerArm[side]; var hand = body == _motionAnatomy.Hand[side];
                if (!upper && !lower && !hand) { continue; }
                var action = upper ? _armProfile.Shoulder : lower ? _armProfile.Elbow : _armProfile.Wrist;
                var t = _arms[side].Strength;
                return new ExperimentalMotionProfile.Muscle(Mathf.Lerp(relaxed.Stiffness, action.Stiffness, t), Mathf.Lerp(relaxed.Damping, action.Damping, t), Mathf.Lerp(relaxed.TorqueCap, action.TorqueCap, t));
            }
            return relaxed;
        }
#if UNITY_EDITOR
        public void SetArmAuthoring(ArmActionProfile profile) { _armProfile = profile; }
#endif
    }
}
