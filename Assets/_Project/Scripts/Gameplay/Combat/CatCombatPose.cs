using PawArena.Gameplay.Characters;
using UnityEngine;

namespace PawArena.Gameplay.Combat
{
    /// <summary>Procedural combat arms layered after authored animation for flexible two-handed attacks.</summary>
    [DisallowMultipleComponent, DefaultExecutionOrder(140)]
    public sealed class CatCombatPose : MonoBehaviour
    {
        private const float ElbowOutDistance = .2f;
        private const float ElbowDropDistance = .06f;
        private const float ContactOvershoot = 1.04f;

        [SerializeField] private CatCombatant _actor;
        [SerializeField] private CatPlayerCombat _playerCombat;
        [SerializeField] private Animator _animator;
        [SerializeField, Range(0, 1)] private float _strength = .9f;

        private Transform _spine;
        private Transform _leftUpperArm;
        private Transform _leftLowerArm;
        private Transform _leftHand;
        private Transform _rightUpperArm;
        private Transform _rightLowerArm;
        private Transform _rightHand;
        private bool _ready;
        private bool _authoredGrab;

        private void Awake() => Initialize();
        private void LateUpdate() => Present();

        /// <summary>Caches the cat rig bones once.</summary>
        public void Initialize()
        {
            if (_ready || _actor == null || _animator == null) { return; }
            _spine = CatRigBones.Find(_animator, HumanBodyBones.Spine);
            _leftUpperArm = CatRigBones.Find(_animator, HumanBodyBones.LeftUpperArm);
            _leftLowerArm = CatRigBones.Find(_animator, HumanBodyBones.LeftLowerArm);
            _leftHand = CatRigBones.Find(_animator, HumanBodyBones.LeftHand);
            _rightUpperArm = CatRigBones.Find(_animator, HumanBodyBones.RightUpperArm);
            _rightLowerArm = CatRigBones.Find(_animator, HumanBodyBones.RightLowerArm);
            _rightHand = CatRigBones.Find(_animator, HumanBodyBones.RightHand);
            _authoredGrab = _animator.HasState(0, Animator.StringToHash("Base Layer.Cat_Grab"));
            _ready = _spine != null && _leftUpperArm != null && _leftLowerArm != null && _leftHand != null &&
                _rightUpperArm != null && _rightLowerArm != null && _rightHand != null;
        }

        private void Present()
        {
            Initialize();
            if (!_ready || _strength <= 0) { return; }
            switch (_actor.Phase)
            {
                case CatCombatPhase.Punch:
                    PresentPunch();
                    break;
                case CatCombatPhase.Grab:
                case CatCombatPhase.Holding:
                case CatCombatPhase.Lifting:
                case CatCombatPhase.Carrying:
                case CatCombatPhase.Throwing:
                    if (!_authoredGrab) { PresentGrab(); }
                    break;
                case CatCombatPhase.HitStun:
                    RotateWorld(_spine, new Vector3(-12, 0, 14) * _strength);
                    break;
                case CatCombatPhase.KnockedOut:
                    RotateWorld(_spine, new Vector3(-65, 0, 18) * _strength);
                    break;
            }
        }

        private void PresentPunch()
        {
            var progress = _playerCombat == null ? .5f : _playerCombat.ActionNormalizedTime;
            var contact = _playerCombat == null ? .35f : _playerCombat.PunchContactNormalized;
            var extension = EvaluatePunchExtension(progress, contact);
            var useLeft = _playerCombat == null || _playerCombat.PunchUsesLeftArm;
            var side = useLeft ? -1f : 1f;
            var punchPoint = _playerCombat == null
                ? transform.position + transform.forward * 1.45f + Vector3.up * .92f
                : _playerCombat.PunchAimPoint;

            var punchUpper = useLeft ? _leftUpperArm : _rightUpperArm;
            var punchLower = useLeft ? _leftLowerArm : _rightLowerArm;
            var punchHand = useLeft ? _leftHand : _rightHand;

            var shoulderToTarget = punchPoint - punchUpper.position;
            var targetDirection = shoulderToTarget.sqrMagnitude > .000001f
                ? shoulderToTarget.normalized
                : transform.forward;
            var elbowPoint = punchUpper.position + targetDirection * shoulderToTarget.magnitude * .48f +
                transform.right * side * ElbowOutDistance * Mathf.Lerp(1, .45f, extension) +
                Vector3.down * ElbowDropDistance;

            // The shoulder follows an elbow guide while the forearm follows the target. This keeps
            // a soft bend through contact instead of locking both arm bones into one straight line.
            Aim(punchUpper, punchLower, elbowPoint, extension * _strength, 96);
            Aim(punchLower, punchHand, punchPoint, Mathf.Min(1, extension) * _strength, 122);

            var followThrough = Mathf.Sin(progress * Mathf.PI);
            RotateWorld(_spine,
                new Vector3(followThrough * 3, side * extension * 12, -side * followThrough * 3) * _strength);
            RotateWorld(punchHand,
                new Vector3(-extension * 11, side * followThrough * 10, side * extension * 4) * _strength);
        }

        private void PresentGrab()
        {
            var target = _actor.Held;
            var point = target == null ? transform.position + transform.forward * 1.1f + Vector3.up :
                target.transform.position + Vector3.up * .9f;
            Aim(_leftUpperArm, _leftLowerArm, point + transform.right * -.18f, _strength, 75);
            Aim(_leftLowerArm, _leftHand, point + transform.right * -.18f, _strength, 95);
            Aim(_rightUpperArm, _rightLowerArm, point + transform.right * .18f, _strength, 75);
            Aim(_rightLowerArm, _rightHand, point + transform.right * .18f, _strength, 95);
        }

        private static void Aim(Transform bone, Transform child, Vector3 point, float weight, float limit)
        {
            var axis = child.position - bone.position;
            var direction = point - bone.position;
            if (axis.sqrMagnitude < .000001f || direction.sqrMagnitude < .000001f) { return; }
            var offset = Quaternion.RotateTowards(Quaternion.identity, Quaternion.FromToRotation(axis, direction), limit);
            bone.rotation = Quaternion.Slerp(Quaternion.identity, offset, weight) * bone.rotation;
        }

        private static float EvaluatePunchExtension(float progress, float contact)
        {
            if (progress <= contact)
            {
                var windup = Mathf.Clamp01(progress / Mathf.Max(.01f, contact));
                var eased = 1 - Mathf.Pow(1 - windup, 3);
                return eased * ContactOvershoot;
            }

            var recovery = Mathf.Clamp01((progress - contact) / Mathf.Max(.01f, 1 - contact));
            var easedRecovery = recovery * recovery * (3 - 2 * recovery);
            return ContactOvershoot * (1 - easedRecovery);
        }

        private void RotateWorld(Transform bone, Vector3 angles)
        {
            var basis = transform.rotation;
            bone.rotation = basis * Quaternion.Euler(angles) * Quaternion.Inverse(basis) * bone.rotation;
        }
    }
}
