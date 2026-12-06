using UnityEngine;
using UnityEngine.InputSystem;

namespace PawArena.Gameplay.Characters.PhysicsFirst
{
    /// <summary>Sandbox input/HUD only. Requests actions; never writes a physical body.</summary>
    public sealed class ExperimentalMotionControls : MonoBehaviour
    {
        [SerializeField] private CharacterSimulation _simulation;
        [SerializeField] private Camera _camera;
        [SerializeField] private SkinnedMeshRenderer _skin;
        [SerializeField] private Renderer[] _physicalPreviews;
        private Vector3 _spawn;
        private Quaternion _rotation;
        private bool _debug = true, _showColliders;
        private void Start() { _spawn = _simulation.transform.position; _rotation = _simulation.transform.rotation; }
        private void Update()
        {
            var keyboard = Keyboard.current;
            if (keyboard == null || _simulation == null) { return; }
            _simulation.SetMoveIntent(new Vector2((keyboard.dKey.isPressed ? 1 : 0) - (keyboard.aKey.isPressed ? 1 : 0),
                (keyboard.wKey.isPressed ? 1 : 0) - (keyboard.sKey.isPressed ? 1 : 0)));
            if (keyboard.spaceKey.wasPressedThisFrame) { _simulation.RequestJump(); }
            var mouse = Mouse.current;
            if (mouse != null && mouse.leftButton.wasPressedThisFrame) { _simulation.RequestPunch(0); }
            if (mouse != null && mouse.rightButton.wasPressedThisFrame) { _simulation.RequestPunch(1); }
            _simulation.SetGrabIntent(0, keyboard.qKey.isPressed); _simulation.SetGrabIntent(1, keyboard.eKey.isPressed);
            _simulation.SetLiftIntent(keyboard.leftShiftKey.isPressed);
            if (keyboard.rKey.wasPressedThisFrame) { _simulation.ResetPhysicalState(_spawn, _rotation); }
            if (keyboard.pKey.wasPressedThisFrame) { _simulation.SetMotionActive(!_simulation.MotionActive); }
            if (keyboard.iKey.wasPressedThisFrame) { _simulation.RequestImpulse(1, new Vector3(0, 1, 3)); }
            if (keyboard.kKey.wasPressedThisFrame) { _simulation.RequestKnockout(); }
            if (keyboard.tKey.wasPressedThisFrame) { _simulation.RequestStun(.5f); }
            if (keyboard.f1Key.wasPressedThisFrame) { _debug = !_debug; }
            if (keyboard.f2Key.wasPressedThisFrame)
            {
                _showColliders = !_showColliders;
                foreach (var preview in _physicalPreviews) { if (preview != null) { preview.enabled = _showColliders; } }
                if (_skin != null) { _skin.enabled = !_showColliders; }
            }
        }
        private void OnDisable()
        {
            if (_simulation == null) { return; }
            _simulation.SetMoveIntent(Vector2.zero); _simulation.SetGrabIntent(0, false); _simulation.SetGrabIntent(1, false); _simulation.SetLiftIntent(false);
        }
        private void LateUpdate()
        {
            if (_camera == null || _simulation == null) { return; }
            var target = _simulation.GetPresentedBodyPose(0).position + Vector3.up * .4f;
            _camera.transform.position = Vector3.Lerp(_camera.transform.position, target + new Vector3(3.6f, 2.6f, -5), 1 - Mathf.Exp(-6 * Time.deltaTime));
            _camera.transform.LookAt(target);
        }
        private void OnGUI()
        {
            if (!_debug || _simulation == null || _simulation.Motion == null) { return; }
            var motion = _simulation.Motion;
            GUI.Box(new Rect(12, 12, 700, 220), "R06 ACTION EXPERIMENT — NOT ACCEPTED / P02 UNRESOLVED");
            GUI.Label(new Rect(24, 38, 680, 195),
                "WASD: move | Space: jump | R: reset | P: passive/active | I: push\nF1: HUD | F2: mesh/colliders | Mouse L/R: punch | Q/E hold: grab | Shift: lift\n" +
                $"State: {motion.State} / {_simulation.BodyCondition} | T: stun | K: knockout | Speed: {motion.CenterVelocity.magnitude:F2} m/s\n" +
                $"Muscle: {_simulation.MuscleActivation:F2} | Tracking: {_simulation.MaximumTrackingError:F1} deg | Anchor: {_simulation.AnchorError * 1000:F1} mm\n" +
                $"Estimated saturation: {_simulation.EstimatedSaturatedMuscles}/14 | Jump: {motion.AcceptedJumps} accepted / {motion.RejectedJumps} rejected\n" +
                $"Arms: {_simulation.Arm(0)?.State} / {_simulation.Arm(1)?.State} | Grips: {_simulation.ActiveGripCount} | Contact hits: {_simulation.AcceptedPunchHits}\n" +
                "72 source drivers + physical actions: implemented candidate, acceptance pending.\nNo production migration. Falling is allowed; R is a manual lifecycle reset.");
        }
#if UNITY_EDITOR
        public void Bind(CharacterSimulation simulation, Camera camera, SkinnedMeshRenderer skin, Renderer[] previews)
        { _simulation = simulation; _camera = camera; _skin = skin; _physicalPreviews = previews; }
#endif
    }
}
