using UnityEngine;
using UnityEngine.InputSystem;

namespace PawArena.Gameplay.Characters.PhysicsFirst
{
    /// <summary>Prototype input, camera and HUD. All physics changes are requests to the existing coordinator.</summary>
    public sealed class PlayablePrototypeControls : MonoBehaviour
    {
        [SerializeField] private CharacterSimulation _player, _target;
        [SerializeField] private Camera _camera;
        private Vector3 _playerSpawn, _targetSpawn;
        private Quaternion _playerRotation, _targetRotation;
        private Renderer[] _previews;
        private SkinnedMeshRenderer[] _skins;
        private bool _diagnostics = true, _primitives, _resistance;
        public CharacterSimulation Player => _player;
        public CharacterSimulation Target => _target;
        private void Start()
        {
            _playerSpawn = _player.transform.position; _targetSpawn = _target.transform.position;
            _playerRotation = _player.transform.rotation; _targetRotation = _target.transform.rotation;
            _previews = new Renderer[30];
            var a = _player.GetComponentsInChildren<MeshRenderer>(); var b = _target.GetComponentsInChildren<MeshRenderer>();
            for (var i = 0; i < Mathf.Min(15, a.Length); i++) { _previews[i] = a[i]; }
            for (var i = 0; i < Mathf.Min(15, b.Length); i++) { _previews[15 + i] = b[i]; }
            _skins = new[] { _player.GetComponentInChildren<SkinnedMeshRenderer>(), _target.GetComponentInChildren<SkinnedMeshRenderer>() };
        }
        private void Update()
        {
            var k = Keyboard.current; if (k == null || _player == null) { return; }
            _player.SetMoveIntent(new Vector2((k.dKey.isPressed ? 1 : 0) - (k.aKey.isPressed ? 1 : 0), (k.wKey.isPressed ? 1 : 0) - (k.sKey.isPressed ? 1 : 0)));
            if (k.spaceKey.wasPressedThisFrame) { _player.RequestJump(); }
            var mouse = Mouse.current;
            if (mouse?.leftButton.wasPressedThisFrame == true) { _player.RequestPunch(0); }
            if (mouse?.rightButton.wasPressedThisFrame == true) { _player.RequestPunch(1); }
            _player.SetGrabIntent(0, k.qKey.isPressed); _player.SetGrabIntent(1, k.eKey.isPressed); _player.SetLiftIntent(k.leftShiftKey.isPressed);
            if (k.rKey.wasPressedThisFrame) { ResetBoth(); }
            if (k.pKey.wasPressedThisFrame) { _player.SetMotionActive(!_player.MotionActive); }
            if (k.iKey.wasPressedThisFrame) { _player.RequestImpulse(1, new Vector3(0, 0, 3)); }
            if (k.f1Key.wasPressedThisFrame) { _diagnostics = !_diagnostics; }
            if (k.f2Key.wasPressedThisFrame) { TogglePresentation(); }
            if (k.f3Key.wasPressedThisFrame) { _target.ResetPhysicalState(_targetSpawn, _targetRotation); }
            if (k.f4Key.wasPressedThisFrame) { _target.RequestStun(3); }
            if (k.f5Key.wasPressedThisFrame) { _target.RequestKnockout(); }
            if (k.f6Key.wasPressedThisFrame) { _resistance = !_resistance; }
            var away = _target.PelvisPosition - _player.PelvisPosition;
            _target.SetMoveIntent(_resistance ? new Vector2(away.x, away.z).normalized : Vector2.zero);
        }
        public void ResetBoth()
        {
            _resistance = false;
            _player.ResetPhysicalState(_playerSpawn, _playerRotation); _target.ResetPhysicalState(_targetSpawn, _targetRotation);
        }
        private void TogglePresentation()
        {
            _primitives = !_primitives;
            foreach (var preview in _previews) { if (preview != null) { preview.enabled = _primitives; } }
            foreach (var skin in _skins) { if (skin != null) { skin.enabled = !_primitives; } }
        }
        private void OnDisable()
        {
            if (_player == null) { return; }
            _player.SetMoveIntent(Vector2.zero); _player.SetGrabIntent(0, false); _player.SetGrabIntent(1, false); _player.SetLiftIntent(false);
            if (_target != null) { _target.SetMoveIntent(Vector2.zero); }
        }
        private void LateUpdate()
        {
            if (_camera == null || _player == null) { return; }
            var target = _player.GetPresentedBodyPose(0).position + Vector3.up * .35f;
            _camera.transform.position = Vector3.Lerp(_camera.transform.position, target + new Vector3(3.6f, 2.4f, -5), 1 - Mathf.Exp(-5 * Time.deltaTime));
            _camera.transform.LookAt(target);
        }
        private void OnGUI()
        {
            GUI.Label(new Rect(16, Screen.height - 48, 900, 40), "WASD Move | Space Jump | Mouse L/R Punch | Hold Q/E Grab | Shift Lift | R Reset | F1 Help");
            if (!_diagnostics || _player == null || _player.Motion == null) { return; }
            if (_player.PhysicsFaulted || _target.PhysicsFaulted)
            { GUI.Box(new Rect(12, 198, 610, 40), "PHYSICS FAULT: interaction released; press R to reset. Drag/lift not accepted."); }
            GUI.Box(new Rect(12, 12, 610, 180), "R06 PLAYABLE CANDIDATE — ENGINEERING VALIDATION PENDING");
            GUI.Label(new Rect(24, 40, 590, 150),
                $"Player: {_player.Motion.State} | Speed: {Vector3.ProjectOnPlane(_player.Motion.CenterVelocity, Vector3.up).magnitude:F2} m/s\n" +
                $"Arms: {_player.Arm(0)?.State} / {_player.Arm(1)?.State} | Grips: {_player.ActiveGripCount} | Punch hits: {_player.AcceptedPunchHits}\n" +
                $"Target: {_target.BodyCondition} | Resistance: {_resistance}\n" +
                $"Anchor: {_player.AnchorError * 1000:F1} mm | Tracking: {_player.MaximumTrackingError:F1} deg\n" +
                "F2 Mesh/physics | F3 Target reset/active | F4 Stun target | F5 Knockout target\nF6 Target resistance | P Passive/active player | I Push player");
        }
#if UNITY_EDITOR
        public void Bind(CharacterSimulation player, CharacterSimulation target, Camera camera)
        { _player = player; _target = target; _camera = camera; }
#endif
    }
}
