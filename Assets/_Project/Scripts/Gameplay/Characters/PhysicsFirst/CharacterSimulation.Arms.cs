using System;
using Phase = PawArena.Gameplay.Characters.PhysicsFirst.ArmActionState.Phase;
using System.Collections.Generic;
using PawArena.Gameplay.Combat;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace PawArena.Gameplay.Characters.PhysicsFirst
{
    public sealed partial class CharacterSimulation
    {
        [SerializeField] private ArmActionProfile _armProfile;
        private readonly ArmActionState[] _arms = new ArmActionState[2];
        private readonly bool[] _grabHeld = new bool[2], _rearmGrip = new bool[2];
        private readonly Vector3[] _punchAim = new Vector3[2];
        private readonly float[] _punchFromGuard = new float[2];
        private int _pendingPunch = -1, _lastPunchSide;
        private readonly Vector3[] _approachVelocity = new Vector3[2];
        private readonly Vector3[] _handTargets = new Vector3[2];
        private Vector3 _previousCarryOrigin;
        private float _grabYaw;
        private readonly Vector3[] _previousShoulder = new Vector3[2];
        private const int ContactsPerHand = 16;
        private readonly HandContact[,] _handContacts = new HandContact[2, ContactsPerHand];
        private readonly int[] _handContactCounts = new int[2];
        private readonly ulong[] _handContactTicks = new ulong[2];
        private readonly Grip[] _grips = { new(), new() };
        private readonly List<CharacterSimulation> _incomingGripHolders = new();
        private readonly Collider[] _reachCandidates = new Collider[64];
        private CatCombatant _combatant;
        private CatPlayerCombat _combat;
        private bool _liftHeld;

        internal void BindCombat(CatCombatant actor, CatPlayerCombat combat)
        {
            _combatant = actor;
            _combat = combat;
            if (combat == null) { return; }
            // Only the live actor's structural joints need a positional safety margin
            // when a limb is trapped by moving geometry. Leave grips and joint angles free.
            if (_motionProfile != null && _motionProfile.StructuralAbortDistance > 0)
            {
                foreach (var joint in _joints)
                {
                    joint.projectionDistance = _motionProfile.StructuralAbortDistance * .4f;
                    joint.projectionAngle = 180f;
                    joint.projectionMode = JointProjectionMode.PositionAndRotation;
                }
            }
            for (int i = 0; i < _bodies.Length; i++)
            {
                bool canPounce = i == 1 || i == _motionAnatomy.Hand[0] || i == _motionAnatomy.Hand[1];
                _bodies[i].gameObject.AddComponent<RigImpactContact>().Bind(actor, combat, canPounce);
            }
        }

        private float _comboRemaining, _guard;
        private float PunchTravel => Mathf.Clamp01(_motion.DesiredSpeed / _motionProfile.MaxSpeed);
        private int _swingSequence;
        internal bool PunchActive => _pendingPunch >= 0 || _arms[0]?.Punching == true || _arms[1]?.Punching == true;
        internal float PunchProgress => _arms[_lastPunchSide]?.PunchProgress ?? 0;
        internal bool IsLifting => _combatant != null && (_grips[0].Actor != null || _grips[1].Actor != null)
            ? HasGrip(0) && HasGrip(1) && _grips[0].Actor == _grips[1].Actor &&
              _grips[0].Joint.connectedBody == _grips[0].Body && _grips[1].Joint.connectedBody == _grips[1].Body &&
              _arms[0].State == Phase.Lift && _arms[1].State == Phase.Lift
            : ActiveGripCount > 0 && (_arms[0]?.State == Phase.Lift || _arms[1]?.State == Phase.Lift);

        internal void DropGrips()
        {
            ClearSurface();
            _liftHeld = false;
            for (var side = 0; side < 2; side++)
            {
                SetGrabIntent(side, false);
                CloseGrip(side, "Released");
            }
        }

        private uint _nextGrip;
        public event Action<int, uint, int> PunchHit;
        public event Action<int, uint, string> GripClosed;
        public int AcceptedPunchHits { get; private set; }
        public uint ContactBufferOverflows { get; private set; }
        public float HeldMass { get; private set; }
        public int ActiveGripCount => (_grips[0].Joint != null ? 1 : 0) + (_grips[1].Joint != null ? 1 : 0);
        public string LiftStatus { get; private set; } = "No grip";
        public ArmActionState Arm(int side) => _arms[side];
        internal Vector3 PawPosition(int side) => _bodies[_motionAnatomy.Hand[side]].position;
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
            ClearSurface();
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
                _grabHeld[side] = _rearmGrip[side] = false;
                for (var i = 0; i < ContactsPerHand; i++) { _handContacts[side, i] = default; }
                _handContactCounts[side] = 0;
                if (_motionAnatomy != null) { _handTargets[side] = _bodies[_motionAnatomy.Hand[side]].position; }
            }
            _liftHeld = false;
            _pendingPunch = -1;
            _comboRemaining = _guard = _grabYaw = 0;
            _swingSequence = 0;
            LiftStatus = "No grip";
            HeldMass = 0;
        }
        private bool CanStartPunch => _interruption.CanAct && !_motion.HasFallen &&
            (_combatant == null || _combatant.Phase is CatCombatPhase.Free or CatCombatPhase.Punch or
                CatCombatPhase.Grab or CatCombatPhase.Holding or CatCombatPhase.Lifting or CatCombatPhase.Carrying);

        internal bool RequestComboPunch()
        {
            var side = _comboRemaining > 0 ? 1 - _lastPunchSide : 0;
            return RequestPunch(HasGrip(side) ? 1 - side : side);
        }

        public bool RequestPunch(int side)
        {
            if (side is < 0 or > 1 || _arms[side] == null || !MotionActive || !isActiveAndEnabled || _pendingPunch >= 0 ||
                !CanStartPunch || HasGrip(side) ||
                (!_arms[side].CanPunch && _arms[side].State != Phase.GrabReach)) { return false; }
            // Only overlap the returning arm with the next windup. Both strikes keep their full travel.
            var other = _arms[1 - side];
            if (other.Punching && (other.State != Phase.PunchRecovery || other.Progress < _armProfile.ComboHandoff))
            { return false; }
            _pendingPunch = side;
            return true;
        }
        public void SetGrabIntent(int side, bool held)
        { if (side >= 0 && side < 2) { _grabHeld[side] = held; if (!held) { _rearmGrip[side] = false; } } }
        public void SetLiftIntent(bool held) { _liftHeld = held; }
        public readonly struct PunchImpact
        {
            public readonly int Side;
            public readonly uint Strike;
            public readonly Vector3 Point, Normal;
            public readonly float ClosingSpeed, HandSpeed, Impulse, EffectiveMass;
            public PunchImpact(int side, uint strike, ContactPoint contact, float closing, float speed, float impulse, float mass)
            {
                Side = side; Strike = strike; Point = contact.point; Normal = contact.normal;
                ClosingSpeed = closing; HandSpeed = speed; Impulse = impulse; EffectiveMass = mass;
            }
        }
        public event Action<PunchImpact> PunchContact;

        // Point effective mass of a free body along the contact normal. The solver handles
        // joint coupling. This estimate gates impacts and never adds another impulse.
        private static float InverseMassAt(Rigidbody body, Vector3 point, Vector3 normal)
        {
            if (body == null || body.isKinematic) { return 0; }
            var r = Vector3.Cross(point - body.worldCenterOfMass, normal);
            var q = Quaternion.Inverse(body.rotation * body.inertiaTensorRotation) * r;
            var inertia = body.inertiaTensor;
            return 1 / body.mass + q.x * q.x / Mathf.Max(1e-6f, inertia.x) +
                q.y * q.y / Mathf.Max(1e-6f, inertia.y) + q.z * q.z / Mathf.Max(1e-6f, inertia.z);
        }

        internal void RecordHandContact(int side, Collision collision, CharacterSimulation actor, PhysicalGrabbable prop)
        {
            if (side < 0 || side > 1 || _arms[side] == null || actor == this) { return; }
            if (_combatant != null && actor != null && _combatant.IsTeammate(actor._combatant)) { return; }
            var body = collision.rigidbody;
            var collider = collision.collider;
            var contact = collision.GetContact(0);
            var point = contact.point;
            var speed = 0f;
            var arm = _arms[side];
            if (arm.HitWindow)
            {
                var hand = _bodies[_motionAnatomy.Hand[side]];
                var alongNormal = Vector3.Dot(_approachVelocity[side], -contact.normal);
                var closing = Mathf.Max(0, Vector3.Dot(collision.relativeVelocity, contact.normal));
                var impulse = Mathf.Abs(Vector3.Dot(collision.impulse, contact.normal));
                var mass = 1 / Mathf.Max(1e-6f, InverseMassAt(hand, point, contact.normal) + InverseMassAt(body, point, contact.normal));
                PunchContact?.Invoke(new PunchImpact(side, arm.StrikeId, contact, closing, alongNormal, impulse, mass));
                if (alongNormal > 0 && impulse > .001f)
                {
                    // A movable opponent can give way as the elbow extends.
                    // Still yield to walls, props and unavailable rigs.
                    if (actor == null || actor._combatant == null || actor.PhysicsFaulted || actor._combatant.Motor.Suspended)
                    { arm.YieldToContact(); }
                    if (mass * closing >= .015f) { speed = Mathf.Min(closing, alongNormal); }
                }
            }
            if (body == null || (actor == null && prop == null && !body.TryGetComponent<ICombatImpactReceiver>(out _))) { return; }
            if (collider == null ||
                !float.IsFinite(speed) || !CharacterRigProfile.Finite(point)) { return; }
            if (_handContactTicks[side] != PhysicsTick) { _handContactCounts[side] = 0; _handContactTicks[side] = PhysicsTick; }
            var index = _handContactCounts[side];
            for (var i = 0; i < _handContactCounts[side]; i++)
            { if (_handContacts[side, i].Collider == collider) { index = i; speed = Mathf.Max(speed, _handContacts[side, i].Speed); break; } }
            if (index == ContactsPerHand) { ContactBufferOverflows++; return; }
            if (index == _handContactCounts[side]) { _handContactCounts[side]++; }
            _handContacts[side, index] = new HandContact { Body = body, Collider = collider, Point = point, Speed = speed,
                Actor = actor, Prop = prop, Generation = actor != null ? actor.Generation : prop != null ? prop.Generation : 0,
                Tick = PhysicsTick, Strike = _arms[side].StrikeId, DuringStrike = arm.HitWindow };
        }
        private bool ContactIsCurrent(HandContact contact) => contact.Body != null && contact.Collider != null &&
            contact.Collider.enabled && contact.Body.gameObject.activeInHierarchy && PhysicsTick - contact.Tick <= 1 &&
            (contact.Actor != null ? contact.Actor.isActiveAndEnabled && !contact.Actor.PhysicsFaulted && contact.Actor.Generation == contact.Generation :
                contact.Prop != null ? contact.Prop.isActiveAndEnabled && contact.Prop.Generation == contact.Generation :
                contact.Body.TryGetComponent<ICombatImpactReceiver>(out _));
        private void StepArms(float dt, bool active)
        {
            if (_armProfile == null || _arms[0] == null) { return; }
            var available = active && CanStartPunch;
            if (!available)
            {
                _comboRemaining = 0;
                _pendingPunch = -1;
                _arms[0].CancelPunch();
                _arms[1].CancelPunch();
            }
            if (!PunchActive) { _comboRemaining = Mathf.Max(0, _comboRemaining - dt); }
            if (_comboRemaining <= 0) { _swingSequence = 0; }
            // Ease the off hand into guard while leaving grips under their own controller.
            _guard = available ? Mathf.MoveTowards(_guard, PunchActive ? 1 : 0, dt / .14f) : 0;
            // Resolve broken links before either arm plans its pose or starts lifting.
            for (var side = 0; side < 2; side++) { ValidateGrip(side, active, dt); }
            var sameObject = HasGrip(0) && HasGrip(1) && SameGripTarget(_grips[0], _grips[1]);
            var carryTravel = Vector3.ProjectOnPlane(_bodies[0].position - _previousCarryOrigin, Vector3.up);
            _previousCarryOrigin = _bodies[0].position;
            var raiseEmpty = _liftHeld && available && ActiveGripCount == 0;
            var grabSurface = available && _combatant != null && _armProfile.CharacterReachAssist &&
                ((_grabHeld[0] && !HasGrip(0)) || (_grabHeld[1] && !HasGrip(1))) ? FindGrabSurface() : null;
            // Present the far shoulder to an off-centre target without steering the feet.
            var yaw = 0f;
            if (grabSurface != null)
            {
                var delta = Vector3.ProjectOnPlane(grabSurface.bounds.center - _bodies[0].position, Vector3.up);
                yaw = Mathf.Clamp(Vector3.SignedAngle(_motion.Heading, delta, Vector3.up), -24, 24);
            }
            _grabYaw = Mathf.MoveTowards(_grabYaw, yaw, dt * 120);
            var allowLift = _liftHeld && (ActiveGripCount == 1 || sameObject);
            LiftStatus = ActiveGripCount == 0 ? "No grip" : allowLift ? "Lift requested" : "Hold / drag";
            if (_armProfile.RequireCentralCharacterLift && (_grips[0].Actor != null || _grips[1].Actor != null))
            {
                var suitable = sameObject && CentralGrip(_grips[0]) && CentralGrip(_grips[1]);
                if (!suitable) { allowLift = false; LiftStatus = "Drag grip - lift needs two central grips"; }
            }
            for (var side = 0; side < 2; side++)
            {
                var grip = _grips[side]; var hand = _bodies[_motionAnatomy.Hand[side]];
                var candidate = -1;
                for (var i = 0; i < _handContactCounts[side]; i++)
                {
                    var contact = _handContacts[side, i];
                    if (!ContactIsCurrent(contact)) { continue; }
                    // Props and standalone arm probes still support independent hands.
                    var independent = contact.Actor == null ? _combatant == null && contact.Prop != null :
                        _combatant == null && (!_armProfile.RequireCentralCharacterLift || !_liftHeld || CentralBody(contact.Body));
                    if (independent && (candidate < 0 || contact.Collider.GetInstanceID() < _handContacts[side, candidate].Collider.GetInstanceID())) { candidate = i; }
                    var actorId = contact.Actor != null ? contact.Actor.GetInstanceID() : contact.Prop != null ? contact.Prop.GetInstanceID() : contact.Body.GetInstanceID();
                    // A contact made during windup must not become a hit after the next state transition.
                    if (available && contact.DuringStrike && _arms[side].TryHit(actorId, contact.Strike, contact.Speed))
                    {
                        AcceptedPunchHits++;
                        PunchHit?.Invoke(side, contact.Strike, actorId);
                        _combat?.OnPunchContact(contact.Body, contact.Point);
                    }
                }
                var punch = _pendingPunch == side;
                _approachVelocity[side] = hand.linearVelocity - _bodies[1].linearVelocity;
                if (punch) { _pendingPunch = -1; }
                // HandTargetSpeed limits reach relative to the moving shoulder. At a sprint
                // the shoulder itself can travel faster than the hand's entire reach budget.
                var shoulder = _bodies[_motionAnatomy.UpperArm[side]].position;
                if (!HasGrip(side))
                {
                    if (_arms[side].Strength <= 0) { _handTargets[side] = hand.position; }
                    else { _handTargets[side] += shoulder - _previousShoulder[side]; }
                }
                else if (grip.Actor != null && sameObject && allowLift)
                {
                    // Limit lifting speed relative to the carrier. Otherwise walking faster
                    // than LiftTargetSpeed pulls the hands behind the hips and breaks a grip.
                    _handTargets[side] += carryTravel;
                }
                _previousShoulder[side] = shoulder;
                var reach = (_grabHeld[side] || raiseEmpty) && !punch && (!_arms[side].Punching || _arms[side].State == Phase.PunchRecovery);
                var previousStrike = _arms[side].StrikeId;
                _arms[side].Tick(active, punch, reach, HasGrip(side), allowLift, dt, _swingSequence);
                if (_arms[side].StrikeId != previousStrike)
                {
                    _lastPunchSide = side;
                    _swingSequence++;
                    // At running speed a shorter windup keeps the arm from pulling the support foot off the floor.
                    _punchFromGuard[side] = Mathf.Max(.32f * PunchTravel,
                        Mathf.InverseLerp(.1f, .44f, Vector3.Dot(hand.position - shoulder, _motion.Heading)));
                }
                // Only an accepted strike advances the chain. Start counting idle time
                // after recovery, using the simulation clock even during manual stepping.
                if (_arms[side].Punching)
                {
                    _comboRemaining = _armProfile.ComboResetSeconds;
                }
                if (candidate >= 0 && active && CanAcquireGrip(side) && Touching(side, _handContacts[side, candidate]))
                { AcquireGrip(side, _handContacts[side, candidate]); }
            }
            if (available && _combatant != null && CanAcquireGrip(0) && CanAcquireGrip(1))
            { TryGrabCharacter(); }
            if (active)
            {
                for (var side = 0; side < 2; side++)
                { PlanArm(side, dt, allowLift && HasGrip(side), sameObject, grabSurface); }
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
        private void ValidateGrip(int side, bool active, float dt)
        {
            var grip = _grips[side];
            if (grip.Id == 0) { return; }
            var invalid = grip.Body == null || !grip.Body.gameObject.activeInHierarchy || grip.Body.isKinematic ||
                grip.Joint == null || grip.Joint.connectedBody != grip.Body ||
                (grip.Actor != null ? !grip.Actor.isActiveAndEnabled || grip.Actor.Generation != grip.Generation :
                grip.Prop == null || !grip.Prop.isActiveAndEnabled || grip.Prop.Generation != grip.Generation);
            if (invalid || !active || !_grabHeld[side])
            {
                if (invalid || !active) { _rearmGrip[side] = true; }
                CloseGrip(side, invalid ? "InvalidOrBroken" : !active ? "Disabled" : "Released");
                return;
            }
            var separation = GripSeparation(side);
            grip.SeparationTime = separation > _armProfile.GripSeparation ? grip.SeparationTime + dt : 0;
            // A two-hand reversal can load one wrist for a stride while the other
            // still supports the target. Broken joints and gross gaps always release immediately.
            var paired = grip.Actor != null && HasGrip(1 - side) && _grips[1 - side].Actor == grip.Actor;
            var breakDelay = paired ? _armProfile.GripBreakSeconds * 4 : _armProfile.GripBreakSeconds;
            if (separation > Mathf.Max(.2f, _armProfile.GripSeparation * 3) || grip.SeparationTime >= breakDelay)
            { _rearmGrip[side] = true; CloseGrip(side, "SeparationBreak"); }
        }
        private bool CanAcquireGrip(int side) =>
            !HasGrip(side) && _arms[side].CanAcquire && !_rearmGrip[side] && _grabHeld[side];
        private bool Touching(int side, HandContact contact) =>
            ContactIsCurrent(contact) && !contact.Body.isKinematic &&
            Vector3.Distance(_colliders[_motionAnatomy.Hand[side]].ClosestPoint(contact.Point), contact.Point) <= .025f &&
            Vector3.Distance(contact.Collider.ClosestPoint(contact.Point), contact.Point) <= .025f;
        private void TryGrabCharacter()
        {
            // An early touch remains a reach. Only two simultaneous, distinct contacts
            // on the same actor can create joints and publish the combat link.
            for (var i = 0; i < _handContactCounts[0]; i++)
            {
                var left = _handContacts[0, i];
                if (left.Actor == null || !Touching(0, left) || !CanReachGrip(left.Actor, left.Body) ||
                    !_combatant.CanGrip(left.Actor._combatant)) { continue; }
                for (var j = 0; j < _handContactCounts[1]; j++)
                {
                    var right = _handContacts[1, j];
                    if (right.Actor != left.Actor || right.Tick != left.Tick || !Touching(1, right) ||
                        !CanReachGrip(right.Actor, right.Body) || Vector3.Distance(left.Point, right.Point) < .08f) { continue; }
                    AcquireGrip(0, left);
                    AcquireGrip(1, right);
                    _combatant.OnGripAttached(left.Actor._combatant);
                    return;
                }
            }
        }
        private void AcquireGrip(int side, HandContact contact)
        {
            var index = _motionAnatomy.Hand[side]; var hand = _bodies[index];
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
            if (grip.Actor != null && !grip.Actor._incomingGripHolders.Contains(this))
            {
                grip.Actor._incomingGripHolders.Add(this);
            }
        }
        private void CloseGrip(int side, string reason)
        {
            var id = _grips[side].Id;
            if (id == 0) { return; }
            var actor = _grips[side].Actor;
            var other = 1 - side;
            var paired = _combatant != null && actor != null && _grips[other].Actor == actor;
            var otherId = _grips[other].Id;
            RemoveGrip(side);
            if (paired) { RemoveGrip(other); }
            if (actor != null && _grips[other].Actor != actor)
            {
                actor._incomingGripHolders.Remove(this);
                _combatant?.OnGripDetached(actor._combatant);
            }
            GripClosed?.Invoke(side, id, reason);
            if (paired) { GripClosed?.Invoke(other, otherId, reason); }
        }
        private void RemoveGrip(int side)
        {
            var grip = _grips[side]; if (grip.Id == 0) { return; }
            if (grip.Joint != null)
            {
                // Make inert immediately, even if Destroy is deferred until end of render frame.
                grip.Joint.xDrive = grip.Joint.yDrive = grip.Joint.zDrive = default;
                grip.Joint.enableCollision = true; grip.Joint.connectedBody = null;
                if (Application.isPlaying) { Destroy(grip.Joint); } else { DestroyImmediate(grip.Joint); }
            }
            grip.Joint = null; grip.Body = null; grip.Actor = null; grip.Prop = null; grip.Id = 0;
        }
        private static bool SameGripTarget(Grip a, Grip b) => a.Actor != null && b.Actor != null ? a.Actor == b.Actor : a.Body == b.Body;
        // Approach the upper torso of a standing opponent. Snagging the hips on
        // the upward swing can lever the two chests together before the lift.
        private static bool CanReachGrip(CharacterSimulation actor, Rigidbody body) =>
            body.name == "UpperTorso" || (actor.Motion.HasFallen && body.name == "Pelvis");

        private static bool CentralGrip(Grip grip) => CentralBody(grip.Body);
        private static bool CentralBody(Rigidbody body) => body != null &&
            (body.name == "Pelvis" || body.name == "UpperTorso");
        // Choose one torso from the middle of the stance. Each hand then aims at its
        // own patch. Only the collision path can create a joint or change ownership.
        private Collider FindGrabSurface()
        {
            var origin = (_bodies[_motionAnatomy.UpperArm[0]].position + _bodies[_motionAnatomy.UpperArm[1]].position) * .5f;
            var forward = _motion.Heading;
            var count = gameObject.scene.GetPhysicsScene().OverlapSphere(origin, _armProfile.ReachMetres + .2f,
                _reachCandidates, ~0, QueryTriggerInteraction.Ignore);
            var best = float.PositiveInfinity;
            Collider selected = null;
            for (var i = 0; i < count; i++)
            {
                var candidate = _reachCandidates[i];
                var body = candidate.attachedRigidbody;
                if (body == null || body.isKinematic) { continue; }
                var actor = body.GetComponentInParent<CharacterSimulation>();
                if (actor == null || actor == this || !actor.isActiveAndEnabled || actor.PhysicsFaulted ||
                    !CanReachGrip(actor, body) || !_combatant.CanGrip(actor._combatant)) { continue; }
                var delta = candidate.bounds.center - origin;
                var depth = Vector3.Dot(delta, forward);
                var lateral = Vector3.Dot(delta, Vector3.Cross(Vector3.up, forward));
                if (depth < .1f || Mathf.Abs(lateral) > .58f) { continue; }
                var score = delta.sqrMagnitude + 2 * lateral * lateral;
                if (score >= best) { continue; }
                selected = candidate;
                best = score;
            }
            return selected;
        }
        private Vector3 CharacterLiftTarget(int side)
        {
            // Move both wrists around one shoulder-relative centre. Preserve the
            // spacing of the actual contacts as the opponent turns or struggles.
            var left = _grips[0];
            var right = _grips[1];
            var shoulders = (_bodies[_motionAnatomy.UpperArm[0]].position + _bodies[_motionAnatomy.UpperArm[1]].position) * .5f;
            var span = left.Body.rotation * left.Joint.connectedAnchor - right.Body.rotation * right.Joint.connectedAnchor
                - _bodies[_motionAnatomy.Hand[0]].rotation * left.Joint.anchor + _bodies[_motionAnatomy.Hand[1]].rotation * right.Joint.anchor;
            if (left.Body != right.Body) { span += left.Body.position - right.Body.position; }
            var centre = shoulders + GripFacing() * Vector3.forward * _armProfile.CharacterLiftForward
                + Vector3.up * _armProfile.CharacterLiftHeight;
            return centre + span * (side == 0 ? .5f : -.5f);
        }

        private void PlanArm(int side, float dt, bool lift, bool coordinated, Collider grabSurface)
        {
            var arm = _arms[side];
            if (arm.Strength <= 0) { return; }
            var upper = _motionAnatomy.UpperArm[side]; var lower = _motionAnatomy.LowerArm[side]; var hand = _motionAnatomy.Hand[side];
            var torso = _bodies[1]; var shoulder = _bodies[upper].position;
            var forward = torso.rotation * Vector3.forward; var down = torso.rotation * Vector3.down;
            var outward = torso.rotation * (side == 0 ? Vector3.left : Vector3.right);
            var reach = _armProfile.ReachMetres;
            var a = _profile.Bodies[lower].Position - _profile.Bodies[upper].Position;
            var b = _profile.Bodies[hand].Position - _profile.Bodies[lower].Position;
            var characterLift = lift && coordinated && _combatant != null && _grips[side].Actor != null;
            var emptyLift = false;
            var target = shoulder + forward * reach + down * .12f + outward * .025f;
            if (_armProfile.CharacterReachAssist && !HasGrip(side) &&
                arm.State == Phase.GrabReach)
            {
                if (_combatant != null)
                {
                    if (_vaultTime > 0)
                    {
                        target = shoulder + forward * .12f + down * .32f + outward * .14f;
                    }
                    else if (_alignToWall && _wall[side].Valid && (HasSurfaceGrip || !grabSurface))
                    {
                        target = _wall[side].Point - _wallForward * .055f - _bodies[hand].rotation * _profile.Bodies[hand].Center;
                    }
                    else if (_grabHeld[side] && grabSurface != null)
                    {
                        var bounds = grabSurface.bounds;
                        var facing = Quaternion.AngleAxis(_grabYaw, Vector3.up) * _motion.Heading;
                        var right = Vector3.Cross(Vector3.up, facing);
                        // Fold the elbows in at very close range so the paws clear the
                        // opponent's hanging arms on the way to the chest.
                        var clearance = Vector3.Dot(bounds.center - shoulder, facing);
                        var width = _armProfile.GripHalfWidth * Mathf.Lerp(.3f, 1, Mathf.InverseLerp(.65f, .8f, clearance));
                        var aim = bounds.center + right * (side == 0 ? -width : width);
                        aim.y = Mathf.Clamp(shoulder.y - .12f, bounds.min.y + .05f, bounds.max.y - .05f);
                        var ray = new Ray(aim - facing, facing);
                        var surface = grabSurface.Raycast(ray, out var hit, 1.5f) ? hit.point : grabSurface.ClosestPoint(ray.origin);
                        // Rest the near paw on the surface while the other catches up.
                        // Driving both fists through the chest pushes it out of reach.
                        var distance = Vector3.Distance(shoulder, surface);
                        var pressing = _colliders[hand].bounds.center;
                        var gap = Vector3.Distance(pressing, grabSurface.ClosestPoint(pressing));
                        reach = Mathf.Min(reach + .08f, distance + Mathf.Lerp(-.075f, .06f, Mathf.InverseLerp(.10f, .20f, gap)));
                        target = shoulder + (surface - shoulder).normalized * reach - _bodies[hand].rotation * _profile.Bodies[hand].Center;
                    }
                    else
                    {
                        emptyLift = _liftHeld && ActiveGripCount == 0;
                        if (emptyLift) { reach = a.magnitude + b.magnitude; }
                        var elevation = (emptyLift ? _armProfile.FreeLiftDegrees : -5f) * Mathf.Deg2Rad;
                        target = shoulder + (forward * Mathf.Cos(elevation) - down * Mathf.Sin(elevation)) * reach +
                            outward * _armProfile.OpenHandSpread;
                    }
                }
                else if (TryCharacterReach(shoulder, forward, shoulder + forward * reach + down * .12f,
                    false, out var surface))
                {
                    target = surface - _bodies[hand].rotation * _profile.Bodies[hand].Center;
                    if (_bodies[hand].position.y < surface.y - .15f)
                    { target = shoulder + forward * .12f + down * .15f + outward * .025f; }
                }
            }
            if (characterLift)
            {
                target = CharacterLiftTarget(side);
            }
            else if (_armProfile.CharacterReachAssist && HasGrip(side))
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
                if (lift)
                {
                    // Leave room for both chests even if the catch was made at point blank.
                    offset.z = _grips[side].Actor != null ? Mathf.Clamp(offset.z, .49f, .55f) : Mathf.Min(offset.z, .55f);
                }
                target = _bodies[0].position + GripFacing() * offset + separation - _bodies[hand].rotation * _grips[side].Joint.anchor;
                if (_armProfile.FollowUnliftedLoad && !lift && _grips[side].Actor != null)
                {
                    // A collapsed target may settle down while being dragged. Holding its original
                    // standing height would demand an implicit lift before the player requests one.
                    var contact = _grips[side].Body.position + _grips[side].Body.rotation * _grips[side].Joint.connectedAnchor;
                    target.y = Mathf.Min(target.y, contact.y - (_bodies[hand].rotation * _grips[side].Joint.anchor).y);
                }
            }
            else if (coordinated && HasGrip(0) && HasGrip(1) && SameGripTarget(_grips[0], _grips[1]))
            {
                var leftPoint = _grips[0].Body.position + _grips[0].Body.rotation * _grips[0].Joint.connectedAnchor;
                var rightPoint = _grips[1].Body.position + _grips[1].Body.rotation * _grips[1].Joint.connectedAnchor;
                var separation = (side == 0 ? leftPoint : rightPoint) - (leftPoint + rightPoint) * .5f;
                var shoulders = (_bodies[_motionAnatomy.UpperArm[0]].position + _bodies[_motionAnatomy.UpperArm[1]].position) * .5f;
                target = shoulders + forward * reach + down * .12f + separation - _bodies[hand].rotation * _grips[side].Joint.anchor;
            }
            if (lift && !characterLift)
            {
                target += Vector3.up * (_armProfile.LiftHeightMetres / (_armProfile.CharacterReachAssist ? 1 : Mathf.Max(1, HeldMass / 6)));
            }
            var pole = down + outward * .5f;
            var fullReach = false;
            if (arm.Punching)
            {
                var phase = arm.State;
                var u = arm.Progress;
                // Set the line before driving the fist. Chest yaw moves the shoulder
                // forward without steering the wrist sideways through the strike.
                var facing = _motion.Heading;
                var close = 0f;
                if (phase is Phase.PunchWindup or Phase.PunchLoading)
                {
                    // Converge from the shoulder in the facing frame, independent of chest rotation.
                    var straight = (facing + Vector3.down * (.12f - .14f * arm.SwingHeight)).normalized;
                    var yaw = (side == 0 ? 1 : -1) * _armProfile.PunchInwardDegrees;
                    var aim = Quaternion.AngleAxis(yaw, Vector3.up) * straight;
                    if (_armProfile.CharacterReachAssist &&
                        TryCharacterReach(shoulder, facing, shoulder + aim * reach, true, out var surface))
                    {
                        var offset = surface - shoulder;
                        // Leave room to accelerate before contact at close range.
                        close = Mathf.InverseLerp(.65f, .36f, Vector3.Dot(offset, facing));
                        // Aim assist replaces the free punch angle so the two angles never add up.
                        aim = Vector3.RotateTowards(straight, offset.normalized,
                            _armProfile.PunchAimDegrees * Mathf.Deg2Rad, 0);
                    }
                    _punchAim[side] = aim;
                }

                // A low starting hand has farther to travel. Bring it onto the strike line
                // earlier so the elbow extends towards the target instead of scooping upwards.
                var fromGuard = _punchFromGuard[side];
                var load = phase == Phase.PunchWindup ? 0 : phase == Phase.PunchLoading ?
                    Mathf.SmoothStep(0, 1, u / Mathf.Lerp(.48f, .64f, fromGuard)) : 1;
                var extension = phase == Phase.PunchStrike ? Mathf.SmoothStep(0, 1, u / .33f) :
                    phase is Phase.PunchFollowThrough or Phase.PunchRecovery ? 1 : 0;
                var recovery = Mathf.SmoothStep(0, 1, arm.Retraction / .75f);
                fullReach = !arm.Blocked && extension >= 1 && recovery <= 0;
                var ready = Vector3.Slerp(facing + down * .66f, _punchAim[side], load);
                ready = Vector3.Slerp(ready, down + facing * .15f, close * .88f);
                // Pull the elbow behind the wrist before the forearm rises onto the strike line.
                var draw = phase == Phase.PunchWindup ? Mathf.SmoothStep(1 - PunchTravel, 1, u / .55f) :
                    phase == Phase.PunchLoading ? Mathf.SmoothStep(1, 0, u / Mathf.Lerp(.3f, .53f, fromGuard)) : 0;
                // When the fist is already up, fold it back towards the chest without dropping it to the hip.
                var guardDirection = facing + down * Mathf.Lerp(1.85f, .85f, PunchTravel);
                var chamber = Vector3.Slerp(down - facing * .36f + outward * .12f, guardDirection, fromGuard);
                ready = Vector3.Slerp(ready, chamber, draw);
                var direction = Vector3.Slerp(ready, facing + down * .62f, recovery);
                pole = down + outward * _armProfile.PunchElbowOut - facing * (1.4f * draw * (1 - fromGuard));
                var bendDegrees = Mathf.Lerp(90, Mathf.Min(110, _armProfile.PunchWindupBend + 5 * arm.LoadVariation), load);
                bendDegrees = Mathf.Lerp(bendDegrees, Mathf.Lerp(58, 110, fromGuard), draw);
                bendDegrees = Mathf.Lerp(bendDegrees, _armProfile.PunchExtensionBend, extension);
                var flex = Mathf.Lerp(bendDegrees, _armProfile.PunchRecoveryBend, recovery) * Mathf.Deg2Rad;
                var radius = Mathf.Sqrt(a.sqrMagnitude + b.sqrMagnitude + 2 * a.magnitude * b.magnitude * Mathf.Cos(flex));
                target = shoulder + direction.normalized * radius;
                if (arm.Blocked && phase != Phase.PunchRecovery) { target = _bodies[hand].position; }
            }
            var targetSpeed = characterLift ? _armProfile.CharacterLiftSpeed : lift ? _armProfile.LiftTargetSpeed :
                arm.Punching ? _armProfile.PunchTargetSpeed * (arm.State == Phase.PunchWindup ? .63f : 1) : _armProfile.HandTargetSpeed;
            if (lift && coordinated && _grips[side].Actor != null)
            {
                var depth = (_grips[0].HoldOffset.z + _grips[1].HoldOffset.z) * .5f;
                targetSpeed *= Mathf.Lerp(.7f, 1, Mathf.InverseLerp(.42f, .55f, depth));
            }
            _handTargets[side] = Vector3.MoveTowards(_handTargets[side], target, targetSpeed * dt);
            var bend = JointTargetMath.SolveBend(shoulder, _handTargets[side], pole, a.magnitude, b.magnitude, out var endpoint);
            var upperRotation = Quaternion.FromToRotation(torso.rotation * a, bend - shoulder) * torso.rotation;
            // Align bend normal with the authored hinge; avoids IK plane twist producing locked-axis error.
            var expectedAxis = upperRotation * _profile.Bodies[lower].Axis;
            var actualAxis = Vector3.Cross(bend - shoulder, endpoint - bend).normalized;
            if (actualAxis.sqrMagnitude > .1f)
            { upperRotation = Quaternion.AngleAxis(Vector3.SignedAngle(expectedAxis, actualAxis, (bend - shoulder).normalized), (bend - shoulder).normalized) * upperRotation; }
            var lowerRotation = Quaternion.FromToRotation(upperRotation * b, endpoint - bend) * upperRotation;
            ResolveArmTarget(upper, Quaternion.Inverse(torso.rotation) * upperRotation, arm.Strength);
            // The IK solver retains a small bend to define the pole. Once the wrist target
            // arrives, drive the hinge itself to the configured angle without stretching the arm.
            var extendedLift = (characterLift || emptyLift) && (_handTargets[side] - shoulder).magnitude >= a.magnitude + b.magnitude - .008f;
            if (extendedLift || (fullReach && _handTargets[side] == target))
            {
                var angle = extendedLift ? 3f : _armProfile.PunchExtensionBend;
                ResolveArmTarget(lower, Quaternion.AngleAxis(angle, _profile.Bodies[lower].Axis),
                    arm.Strength, Mathf.Min(3, angle));
            }
            else { ResolveArmTarget(lower, Quaternion.Inverse(upperRotation) * lowerRotation, arm.Strength); }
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
                if (!punch && _armProfile.RequireCentralCharacterLift && _liftHeld && !CentralBody(body)) { continue; }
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
        private ProceduralMotion.PostureRequest ArmPostureRequest()
        {
            var request = new ProceduralMotion.PostureRequest { Guard = CanStartPunch ? _guard : 0 };
            if (_combatant != null && _combatant.Holder != null)
            {
                // React through the torso muscles while the two physical anchors stay connected.
                var effort = _combatant.StruggleLean;
                request.PunchYaw = 12 * effort;
                request.PunchRoll = -8 * effort;
                return request;
            }
            if (!CanStartPunch) { return request; }
            if (!PunchActive && Mathf.Abs(_grabYaw) > .01f)
            {
                request.PunchYaw = _grabYaw;
                request.PunchLean = Mathf.Abs(_grabYaw) * .5f;
                request.Guard = Mathf.Max(request.Guard, Mathf.Clamp01(Mathf.Abs(_grabYaw) / 14));
            }
            if (ActiveGripCount > 0)
            { request.PitchDegrees = -Mathf.Clamp01(HeldMass / 12) * (_arms[0]?.State == ArmActionState.Phase.Lift || _arms[1]?.State == ArmActionState.Phase.Lift ? 4 : 2); }
            var arm = _arms[_lastPunchSide];
            if (arm?.Punching == true)
            {
                var travel = PunchTravel;
                var twist = arm.PunchTwist * (1 + .12f * arm.LoadVariation);
                var previous = _arms[1 - _lastPunchSide];
                // The recovering shoulder is already turning the new fist back. Crossfade the
                // two poses instead of summing their torques or returning to neutral.
                var handoff = previous.Punching && arm.State == Phase.PunchWindup ? Mathf.SmoothStep(0, 1, arm.Progress) : 1;
                var prior = previous.PunchTwist * (1 + .12f * previous.LoadVariation);
                var scale = 1 - .3f * travel;
                var turn = Mathf.Lerp(-prior, twist, handoff) * scale * (_lastPunchSide == 0 ? 1 : -1);
                request.PunchYaw = turn * _armProfile.PunchTorsoYaw;
                request.HipYaw = turn * _armProfile.PunchHipYaw;
                request.PunchRoll = -turn * (2.4f + Mathf.Lerp(previous.SwingHeight, arm.SwingHeight, handoff));
                var reach = Mathf.Max(arm.ReachWeight, previous.ReachWeight);
                request.PunchLean = reach * _armProfile.PunchLeanDegrees * Mathf.Lerp(1, .45f, travel);
            }
            return request;
        }
        private void ApplyArmMuscles()
        {
            if (_armProfile == null || _armProfile.HandMuscleForceCap <= 0) { return; }
            for (var side = 0; side < 2; side++)
            {
                if (_arms[side] == null) { continue; }
                var strength = _arms[side].Strength;
                // Damp relative oscillation without imposing a pose on the idle arm.
                var settling = _arms[side].Punching || _arms[side].State == Phase.Relaxed ? .5f * _guard : 0;
                var carry = Mathf.Max(settling, Mathf.Clamp01(_motion.LateralTurnSupport)) * (1 - strength);
                if (strength <= 0 && carry <= 0) { continue; }
                var hand = _bodies[_motionAnatomy.Hand[side]]; var torso = _bodies[1];
                var lifting = _armProfile.RequireCentralCharacterLift ? _arms[side].State == ArmActionState.Phase.Lift : _liftHeld;
                var cap = _armProfile.HandMuscleForceCap * (HasGrip(side) && !lifting ? .6f : 1);
                // During extension, damp relative to the moving target instead of braking the fist.
                // Restore full damping before lockout and immediately on contact.
                var relativeVelocity = hand.linearVelocity - torso.linearVelocity;
                var arm = _arms[side];
                if (arm.State == Phase.PunchStrike && !arm.Blocked)
                {
                    var drive = Mathf.SmoothStep(0, 1, arm.Progress / .18f) *
                        Mathf.SmoothStep(1, 0, (arm.Progress - .32f) / .36f);
                    relativeVelocity -= _punchAim[side] * (_armProfile.PunchTargetSpeed * .5f * drive);
                }
                var force = Vector3.ClampMagnitude((_handTargets[side] - hand.position) * _armProfile.HandMuscleStiffness -
                    relativeVelocity * _armProfile.HandMuscleDamping,
                    cap) * (strength * _activation);
                if (arm.Punching)
                {
                    force *= arm.Blocked ? .08f : arm.State == Phase.PunchStrike ? 1 : arm.State == Phase.PunchFollowThrough ? .15f : .42f;
                }
                if (carry > 0)
                {
                    // Dampen hand motion relative to the rotating torso during the weight transfer.
                    // With no position spring the paw can settle wherever the stride takes it.
                    var slip = hand.linearVelocity - torso.GetPointVelocity(hand.worldCenterOfMass);
                    force -= Vector3.ClampMagnitude(slip * _armProfile.HandMuscleDamping, cap) * (carry * _activation);
                }
                hand.AddForce(force, ForceMode.Force);
                // Internal actuator: its equal opposite reaction loads the holder's torso and legs.
                torso.AddForceAtPosition(-force, hand.worldCenterOfMass, ForceMode.Force);
            }
        }
        private void ResolveArmTarget(int index, Quaternion target, float strength, float margin = 3)
        {
            var spec = _profile.Bodies[index];
            target = Quaternion.Slerp(_motion.DesiredRelative[index], target, strength);
            _motion.DesiredRelative[index] = JointTargetMath.Clamp(target, Quaternion.identity, _jointFrames[index - 1], spec.Limits, spec.Hinge, margin, out _motion.TargetClamped[index]);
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
                var arm = _arms[side];
                var t = arm.Strength;
                if (!hand && arm.State == Phase.Relaxed && _combat != null && _combat.IsCasting)
                {
                    // Move the paws during the wind-up instead of letting the relaxed springs catch up after contact.
                    if (_combatant.Settings.Ability(_combat.CastingAbility) is PoseAbilityTuning pose)
                    {
                        float fade = Mathf.InverseLerp(pose.ArmFadeStart, 1, _combat.ActionNormalizedTime);
                        t = Mathf.Max(t, pose.ArmDrive * Mathf.SmoothStep(1, 0, fade));
                    }
                }
                if (!hand && arm.State == Phase.Relaxed && _combatant != null &&
                    _combatant.Cosmetics is CatCosmetics social && social.Emote != null)
                { t = Mathf.Max(t, social.GestureDrive); }
                if (lower && arm.State == Phase.Lift && _grips[side].Actor != null)
                {
                    action = new ExperimentalMotionProfile.Muscle(action.Stiffness * 1.65f, action.Damping * 1.25f, action.TorqueCap * 1.4f);
                }
                if (arm.State == Phase.Relaxed && !hand && _guard > 0)
                {
                    // Help the trailing arm rise from rest, then let its momentum carry the next windup.
                    var support = _swingSequence == 1 ? .2f : .1f;
                    t = Mathf.Max(t, support * _guard * (1 - PunchTravel));
                }
                if (arm.Punching)
                {
                    Vector3 Scale(ArmActionProfile.PunchDrive d) => upper ? d.Shoulder : d.Elbow;
                    var u = Mathf.SmoothStep(0, 1, arm.Progress * (arm.State == Phase.PunchStrike ? 5 : 3));
                    var scale = arm.State switch
                    {
                        Phase.PunchWindup => Scale(_armProfile.WindupDrive),
                        Phase.PunchLoading => Vector3.Lerp(Scale(_armProfile.WindupDrive), Scale(_armProfile.LoadingDrive), u),
                        Phase.PunchStrike => Vector3.Lerp(Scale(_armProfile.LoadingDrive), Scale(_armProfile.StrikeDrive), u),
                        Phase.PunchFollowThrough => Vector3.Lerp(Scale(_armProfile.StrikeDrive), Scale(_armProfile.FollowDrive), u),
                        _ => Vector3.Lerp(Scale(_armProfile.FollowDrive), Scale(_armProfile.RecoveryDrive),
                            Mathf.SmoothStep(0, 1, arm.Retraction * 3))
                    };
                    if (arm.Blocked) { scale = new Vector3(.14f, .52f, .22f); }
                    if (hand) { scale *= .65f; }
                    action = new ExperimentalMotionProfile.Muscle(action.Stiffness * scale.x, action.Damping * scale.y, action.TorqueCap * scale.z);
                }
                return new ExperimentalMotionProfile.Muscle(Mathf.Lerp(relaxed.Stiffness, action.Stiffness, t), Mathf.Lerp(relaxed.Damping, action.Damping, t), Mathf.Lerp(relaxed.TorqueCap, action.TorqueCap, t));
            }
            return relaxed;
        }
#if UNITY_EDITOR
        public void SetArmAuthoring(ArmActionProfile profile) { _armProfile = profile; }
#endif
    }
}
