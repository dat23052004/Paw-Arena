using PawArena.Gameplay.Cameras;
using PawArena.Gameplay.Combat;
using PawArena.Gameplay.Player;
using UnityEngine;

namespace PawArena.Gameplay.Characters.PhysicsFirst
{
    /// <summary>Connects the match actor and its trigger to a single independently simulated Playable rig.</summary>
    [DisallowMultipleComponent, RequireComponent(typeof(CatLocomotion))]
    public sealed class PlayableActor : MonoBehaviour, IPhysicalActor, ICameraFollowAnchor
    {
        [SerializeField] private CharacterSimulation _simulation;
        private Rigidbody _actor;
        private bool _started, _suspended;
        private uint _lastJump;
        private Vector3 _previousAnchor, _currentAnchor;
        private bool _hasAnchor;
        public Vector3 CameraFollowPosition => !_hasAnchor ? transform.position :
            Vector3.Lerp(_previousAnchor, _currentAnchor, (float)((Time.timeAsDouble - Time.fixedTimeAsDouble) / Time.fixedDeltaTime));
        public CharacterSimulation Simulation => _simulation;
        public bool HasSurfaceGrip => _simulation.HasSurfaceGrip;
        public bool Grounded => _simulation.Motion != null && _simulation.Motion.Grounded;
        public uint AcceptedJumps => _simulation.Motion?.AcceptedJumps ?? 0;
        public int AcceptedPunchHits => _simulation.AcceptedPunchHits;
        public int ActiveGripCount => _simulation.ActiveGripCount;
        // R19 bind pose puts the sole 25.66 mm above the origin. Leave 3 mm at spawn.
        private const float SpawnOffset = .022658413f;
        private Vector3 Origin => _actor.position - Vector3.up * SpawnOffset;

        private void Start() => Initialize();

        public void Initialize()
        {
            if (_started) { return; }
            _actor = GetComponent<Rigidbody>();
            _simulation.OwnerBody = _actor;
            _simulation.BindCombat(GetComponent<CatCombatant>(), GetComponent<CatPlayerCombat>());
            _simulation.Motion.RequireJumpToStand = TryGetComponent<CatPlayerController>(out _);
            _started = true;
            ResetPose();
        }

        private void OnEnable()
        {
            if (!_started) { return; }
            _simulation.gameObject.SetActive(true);
            ResetPose();
        }

        private void OnDisable()
        {
            if (_started && _simulation != null) { _simulation.gameObject.SetActive(false); }
        }

        public void Suspend(bool value)
        {
            _suspended = value;
            ResetPose();
        }

        public void ResetPose()
        {
            if (!_started || !isActiveAndEnabled) { return; }
            // The nested rig belongs to this actor for its entire lifetime. During travel
            // only the trigger Rigidbody follows the pelvis. Never translate the parent Transform.
            _simulation.transform.SetLocalPositionAndRotation(Vector3.down * SpawnOffset, Quaternion.identity);
            _simulation.enabled = true;
            _simulation.ResetPhysicalState(Origin, _actor.rotation);
            _hasAnchor = false;
            if (_suspended) { _simulation.enabled = false; }
            _lastJump = _simulation.Motion.AcceptedJumps;
        }

        public bool Step(Vector3 movement, Vector3 facing, bool jump, float speed, float traction, bool controlled)
        {
            if (!_started || _suspended || !_simulation.isActiveAndEnabled) { return false; }
            var pelvis = _simulation.GetPhysicalBodyPose(0);
            var forward = Vector3.ProjectOnPlane(pelvis.rotation * Vector3.forward, Vector3.up);
            if (forward.sqrMagnitude > .1f && !_simulation.Motion.HasFallen)
            { _actor.rotation = Quaternion.LookRotation(forward); }
            _actor.position = pelvis.position - _actor.rotation * _simulation.Profile.Bodies[0].Position + Vector3.up * SpawnOffset;
            _actor.linearVelocity = _simulation.Motion.CenterVelocity;
            UpdateCameraAnchor();
            _simulation.SetTravelModifiers(speed, traction, controlled);
            _simulation.SetMoveIntent(new Vector2(movement.x, movement.z));
            _simulation.SetFacingIntent(facing);
            if (jump) { _simulation.RequestJump(); }
            var accepted = _simulation.Motion.AcceptedJumps;
            if (_lastJump == accepted) { return false; }
            _lastJump = accepted;
            return true;
        }

        private void UpdateCameraAnchor()
        {
            // Track the whole rig horizontally. Let the support plane absorb step bob
            // while the gameplay trigger and contacts continue to follow the pelvis.
            if (!_hasAnchor)
            {
                _previousAnchor = _currentAnchor = _actor.position;
                _hasAnchor = true;
                return;
            }
            var motion = _simulation.Motion;
            _previousAnchor = _currentAnchor;
            _currentAnchor = motion.CenterOfMass;
            var height = _actor.position.y;
            if (motion.Grounded && !motion.HasFallen && motion.State != ProceduralMotion.MotionState.Passive)
            {
                height = Mathf.MoveTowards(height, motion.SupportHeight, .14f);
            }
            var largeStep = Mathf.Abs(height - _previousAnchor.y) > .15f;
            var response = largeStep ? .025f : .055f;
            // Filter the brief vertical recoil of a grounded punch without delaying jumps or steps.
            if (PunchActive && motion.Grounded && !motion.HasFallen && !largeStep &&
                motion.State is ProceduralMotion.MotionState.Run or ProceduralMotion.MotionState.Idle)
            { response = .095f; }
            _currentAnchor.y = Mathf.Lerp(_previousAnchor.y, height, 1 - Mathf.Exp(-Time.fixedDeltaTime / response));
        }

        public bool TryGetFootContact(out Vector3 point) => _simulation.TryGetFootContact(out point);
        public void CancelTakeoff() => _simulation?.CancelTakeoff();
        public bool HasRecoveryFloor => _started && _simulation.HasRecoveryFloor();
        public bool Fallen => _simulation.Motion == null || _simulation.Motion.HasFallen;
        public bool TryGetFootContact(int side, out Vector3 point) => _simulation.TryGetFootContact(side, out point);
        public float MaxSpeed => _simulation.MaxSpeed;
        public Rigidbody Pelvis => _simulation.Pelvis;
        public Vector3 PawPosition(int side) => _simulation.PawPosition(side);
        public void ApplyVelocityChange(Vector3 delta)
        {
            if (_started && !_suspended && _simulation.isActiveAndEnabled) { _simulation.ApplyVelocityChange(delta); }
        }

        public void SetKnockedOut(bool value) => _simulation.SetCombatKnockout(value);
        public bool PunchActive => _simulation.PunchActive;
        public float PunchProgress => _simulation.PunchProgress;
        public bool Lifting => _simulation.IsLifting;
        public void DropGrips() => _simulation.DropGrips();

        public bool TryPunch() => _started && !_suspended && _simulation.RequestComboPunch();

        public bool TryPunch(int side) => _started && !_suspended && _simulation.RequestPunch(side);

        public void SetStance(bool grab, bool lift)
        {
            _simulation.SetGrabIntent(0, grab);
            _simulation.SetGrabIntent(1, grab);
            _simulation.SetLiftIntent(lift);
        }
    }
}
