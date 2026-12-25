using System;
using UnityEngine;

namespace PawArena.Gameplay.Characters
{
    /// <summary>Map contacts on individual limbs belong to the same match actor.</summary>
    public interface IActorRig
    {
        Rigidbody OwnerBody { get; }
    }

    public interface IPhysicalActor
    {
        bool Grounded { get; }
        bool HasSurfaceGrip { get; }
        uint AcceptedJumps { get; }
        int AcceptedPunchHits { get; }
        int ActiveGripCount { get; }
        bool TryGetFootContact(out Vector3 point);
        bool TryGetFootContact(int side, out Vector3 point);
        bool Fallen { get; }
        void CancelTakeoff();
        bool HasRecoveryFloor { get; }
        bool Step(Vector3 movement, Vector3 facing, bool jump, float speed, float traction, bool controlled);
        void ResetPose();
        void Suspend(bool value);
        float MaxSpeed { get; }
        Rigidbody Pelvis { get; }
        Vector3 PawPosition(int side);
        void ApplyVelocityChange(Vector3 delta);
        void SetKnockedOut(bool value);
        bool TryPunch();
        bool TryPunch(int side);
        bool PunchActive { get; }
        float PunchProgress { get; }
        bool Lifting { get; }
        void DropGrips();
        void SetStance(bool grab, bool lift);
    }

    /// <summary>Match input and lifecycle adapter. Only the physical rig simulates movement.</summary>
    [DisallowMultipleComponent]
    [RequireComponent(typeof(Rigidbody), typeof(CapsuleCollider))]
    public sealed class CatLocomotion : MonoBehaviour
    {
        private Rigidbody _body;
        public IPhysicalActor PhysicalActor { get; private set; }
        private Vector3 _move, _facing;
        private bool _initialized;
        private bool _jump;
        private float _landingBuffer;
        private bool _combatControl = true;
        private bool _mapControl = true;
        private float _speedMultiplier = 1;
        private UnityEngine.Object _surfaceOwner;
        private float _surfaceAcceleration = 1, _surfaceBraking = 1, _surfaceExpiresAt;
        public Vector3 MoveIntent => _move;
        public Vector3 Aim => _facing.sqrMagnitude > .01f ? _facing : transform.forward;
        public float RunSpeed => PhysicalActor?.MaxSpeed ?? 0;
        public Rigidbody Body => _body;
        public static Rigidbody ResolveActorBody(Rigidbody contact)
        {
            if (contact == null) { return null; }
            var rig = contact.GetComponentInParent<IActorRig>();
            return rig?.OwnerBody != null ? rig.OwnerBody : contact;
        }
        public bool Grounded { get; private set; }
        public bool Suspended { get; private set; }
        public bool MovementControlEnabled => _mapControl && _combatControl;
        public float PlanarSpeed => _body == null ? 0 : new Vector2(_body.linearVelocity.x, _body.linearVelocity.z).magnitude;
        public float SpeedMultiplier => _speedMultiplier;
        public event Action Jumped;
        public event Action Warped;

        private void Awake() => Initialize();
        private void FixedUpdate() => Step(Time.fixedDeltaTime);
        private void OnDisable()
        {
            ClearInput();
            ClearSurfaceTraction(_surfaceOwner);
        }

        /// <summary>Idempotent setup also available to isolated simulation tests.</summary>
        public void Initialize()
        {
            if (_initialized) { return; }
            PhysicalActor = GetComponent<IPhysicalActor>();
            if (PhysicalActor == null)
            {
                Debug.LogError("A match actor requires a Playable rig.", this);
                enabled = false;
                return;
            }
            _body = GetComponent<Rigidbody>();
            _body.constraints = RigidbodyConstraints.FreezeRotation;
            _body.interpolation = RigidbodyInterpolation.Interpolate;
            // Characters are not fast enough to justify the most expensive sweep mode every physics step.
            // Speculative CCD still protects short bursts and remains valid while the body is kinematic.
            _body.collisionDetectionMode = CollisionDetectionMode.ContinuousSpeculative;
            _initialized = true;
        }

        /// <summary>World-space run intent; jump edges survive until a physics step.</summary>
        public void Submit(Vector3 direction, bool jump)
        {
            if (Suspended || !enabled || !MovementControlEnabled) { return; }
            direction.y = 0; _move = Vector3.ClampMagnitude(direction, 1);
            _jump |= jump;
        }
        /// <summary>Optional independent facing intent. Bots without it continue facing their movement.</summary>
        public void SubmitFacing(Vector3 direction)
        {
            if (Suspended || !enabled || !MovementControlEnabled) { return; }
            direction.y = 0; _facing = direction.sqrMagnitude > .001f ? direction.normalized : Vector3.zero;
        }

        public void ClearInput()
        {
            _facing = Vector3.zero;
            ClearMovementInput();
        }

        /// <summary>Stops translation without discarding the camera-facing target or angular momentum.</summary>
        public void ClearMovementInput()
        {
            _move = Vector3.zero;
            _jump = false;
            _landingBuffer = 0;
            PhysicalActor?.CancelTakeoff();
        }

        /// <summary>Applies a temporary combat movement modifier without mutating the shared settings asset.</summary>
        public void SetSpeedMultiplier(float multiplier)
        {
            _speedMultiplier = float.IsFinite(multiplier) ? Mathf.Clamp(multiplier, .1f, 2) : 1;
        }

        /// <summary>Refreshes a short-lived ground grip modifier without changing shared movement settings.</summary>
        public void RefreshSurfaceTraction(UnityEngine.Object source, float acceleration, float braking)
        {
            if (source == null) { return; }
            _surfaceOwner = source;
            _surfaceAcceleration = Mathf.Clamp(acceleration, .1f, 1);
            _surfaceBraking = Mathf.Clamp(braking, .1f, 1);
            _surfaceExpiresAt = Time.time + .1f;
        }

        /// <summary>Removes only the modifier owned by this surface.</summary>
        public void ClearSurfaceTraction(UnityEngine.Object source)
        {
            if (_surfaceOwner != source) { return; }
            _surfaceOwner = null;
            _surfaceAcceleration = _surfaceBraking = 1;
            _surfaceExpiresAt = 0;
        }

        /// <summary>Temporarily lets combat own planar velocity while physics and gravity remain active.</summary>
        public void SetMovementControl(bool enabled)
        {
            _combatControl = enabled;
            if (!enabled) { ClearInput(); }
        }

        // Leaving water must not unlock a held/stunned actor, or vice versa.
        public void SetMapControl(bool enabled)
        {
            _mapControl = enabled;
            if (!enabled) { ClearInput(); }
        }

        /// <summary>Launches from a map spring, clearing buffered jumps so they cannot replace its velocity.</summary>
        public bool TryBounce(float height)
        {
            Initialize();
            if (!_initialized || Suspended || _body.isKinematic || !float.IsFinite(height) || height <= 0) { return false; }
            var speed = Mathf.Sqrt(2 * Mathf.Abs(Physics.gravity.y) * height);
            PhysicalActor.ApplyVelocityChange(Vector3.up * (speed - _body.linearVelocity.y));
            _jump = false;
            _landingBuffer = 0;
            PhysicalActor.CancelTakeoff();
            Grounded = false;
            Jumped?.Invoke();
            return true;
        }

        /// <summary>Pause the rig for match transitions or vehicle seating.</summary>
        public void SetSuspended(bool suspended)
        {
            Initialize(); if (!_initialized || Suspended == suspended) { return; }
            ClearInput();
            if (!_body.isKinematic) { _body.linearVelocity = _body.angularVelocity = Vector3.zero; }
            _body.isKinematic = suspended; Suspended = suspended;
            PhysicalActor?.Suspend(suspended);
        }

        /// <summary>Move this existing actor to a spawn point; future map cycles can reuse the same instance.</summary>
        public void Warp(Vector3 position, Quaternion rotation)
        {
            Initialize(); if (!_initialized) { return; }
            ClearInput(); Grounded = false;
            ClearSurfaceTraction(_surfaceOwner);
            _body.position = position; _body.rotation = rotation;
            transform.SetPositionAndRotation(position, rotation);
            if (!_body.isKinematic) { _body.linearVelocity = _body.angularVelocity = Vector3.zero; }
            PhysicalActor?.ResetPose();
            Warped?.Invoke();
        }

        /// <summary>Explicit physics step, independent of input and scene-wide managers.</summary>
        public void Step(float delta)
        {
            Initialize(); if (!_initialized || Suspended || delta <= 0 || !float.IsFinite(delta)) { return; }
            var traction = _surfaceOwner != null && Time.time < _surfaceExpiresAt
                ? (_move.sqrMagnitude > .001f ? _surfaceAcceleration : _surfaceBraking) : 1f;
            // Buffer a single late press on descent. A prone actor consumes Space only for recovery.
            bool jump = _jump;
            if (!MovementControlEnabled || PhysicalActor.Fallen || PhysicalActor.HasSurfaceGrip) { _landingBuffer = 0; }
            else if (!PhysicalActor.Grounded && _body.linearVelocity.y < -.4f && jump)
            {
                _landingBuffer = .12f;
                jump = false;
            }
            else if (_landingBuffer > 0 && PhysicalActor.Grounded)
            {
                jump = true;
                _landingBuffer = 0;
            }
            _landingBuffer = Mathf.Max(0, _landingBuffer - delta);
            var jumped = PhysicalActor.Step(MovementControlEnabled ? _move : Vector3.zero, _facing,
                MovementControlEnabled && jump, _speedMultiplier, traction, MovementControlEnabled);
            _jump = false;
            Grounded = PhysicalActor.Grounded;
            if (jumped) { Jumped?.Invoke(); }
        }
    }
}
