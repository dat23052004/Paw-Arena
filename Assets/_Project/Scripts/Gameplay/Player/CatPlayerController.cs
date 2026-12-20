using System;
using PawArena.Core.Control;
using PawArena.Gameplay.Cameras;
using PawArena.Gameplay.Characters;
using PawArena.Gameplay.Combat;
using UnityEngine;
using UnityEngine.InputSystem;

namespace PawArena.Gameplay.Player
{
    /// <summary>Human-only input. Bot prefabs never carry this component.</summary>
    [DisallowMultipleComponent, DefaultExecutionOrder(100)]
    public sealed class CatPlayerController : MonoBehaviour
    {
        [SerializeField] private CatLocomotion _motor;
        [SerializeField] private CatPlayerCombat _combat;
        [SerializeField] private CatPlayerControlMode _controlMode = CatPlayerControlMode.Lobby;
        private Camera _camera;
        private ICameraHeadingProvider _cameraHeading;
        private Vector3 _home;
        private Quaternion _homeRotation;
        private bool _focused = true;
        private bool _inputEnabled = true;
        public CatPlayerControlMode ControlMode => _controlMode;
        /// <summary>Current input gate, preserved while operating map equipment.</summary>
        public bool InputEnabled => _inputEnabled;
        public event Action TestControlModeToggleRequested;
        public event Action EmoteWheelRequested;
        public event Action FavoriteEmoteRequested;
#if UNITY_EDITOR || DEVELOPMENT_BUILD
        public event Action PreviewEffectRequested;
#endif
        private void Awake()
        {
            var playerLayer = LayerMask.NameToLayer("Player");
            var botLayer = LayerMask.NameToLayer("Bot");
            if (playerLayer >= 0)
            {
                SetActorLayerRecursively(transform, playerLayer, playerLayer, botLayer);
            }
        }
        private void Start()
        { BindCamera(_camera == null ? Camera.main : _camera, _cameraHeading); _combat ??= GetComponent<CatPlayerCombat>(); SetHome(transform.position, transform.rotation); }
        private void OnDisable() { _motor?.ClearInput(); _combat?.ClearInput(); }
        private void OnApplicationFocus(bool focused) { _focused = focused; if (!focused) { _motor.ClearInput(); _combat?.ClearInput(); } }
        private void Update()
        {
            if (_focused && _inputEnabled && Keyboard.current?.gKey.wasPressedThisFrame == true)
            { EmoteWheelRequested?.Invoke(); }
            if (!_inputEnabled || GameplayInputGate.IsUiBlocked)
            {
                _motor.ClearInput();
                _combat?.ClearInput();
                return;
            }

            var keys = Keyboard.current;
            if (!_focused || keys == null) { _motor.ClearInput(); _combat?.ClearInput(); return; }
            if (keys.backspaceKey.wasPressedThisFrame) { ResetPlayer(); return; }
            if (keys.vKey.wasPressedThisFrame) { FavoriteEmoteRequested?.Invoke(); }
#if UNITY_EDITOR || DEVELOPMENT_BUILD
            if (_controlMode == CatPlayerControlMode.Lobby && keys.bKey.wasPressedThisFrame)
            { PreviewEffectRequested?.Invoke(); }
#endif
            if (keys.lKey.wasPressedThisFrame) { RequestTestControlModeToggle(); }
            // Facing is evaluated before combat movement locks so combat cannot reset turn inertia every frame.
            var forward = _camera == null ? transform.forward : Vector3.ProjectOnPlane(_camera.transform.forward, Vector3.up).normalized;
            if (_combat != null)
            {
                if (_combat.IsHeld)
                {
                    _motor.ClearInput();
                    _combat.SetAttackHeld(false);
                    _combat.SetGrabHeld(false);
                    _combat.SetLiftHeld(false);
                    ReadAbilityInput(keys);
                    var horizontal = (keys.dKey.wasPressedThisFrame ? 1 : 0) - (keys.aKey.wasPressedThisFrame ? 1 : 0);
                    var vertical = (keys.wKey.wasPressedThisFrame ? 1 : 0) - (keys.sKey.wasPressedThisFrame ? 1 : 0);
                    if (horizontal != 0 || vertical != 0) { _combat.Struggle(new Vector2Int(horizontal, vertical)); }
                    return;
                }
                var mouse = Mouse.current;
                if (mouse?.leftButton.wasPressedThisFrame == true &&
                    (_controlMode != CatPlayerControlMode.Lobby ||
                     UnityEngine.EventSystems.EventSystem.current?.IsPointerOverGameObject() != true))
                {
                    _combat.RequestAttack(repeatWhileHeld: true);
                }
                // A primary-action map interaction can take input ownership synchronously (Rocket seat).
                if (!_inputEnabled) { return; }
                if (mouse?.leftButton.isPressed != true) { _combat.SetAttackHeld(false); }
                _combat.SetGrabHeld(mouse?.rightButton.isPressed == true);
                _combat.SetLiftHeld(keys.leftShiftKey.isPressed);
                if (keys.leftShiftKey.wasPressedThisFrame) { _combat.RequestLift(); }
                ReadAbilityInput(keys);
                if (_combat.CanTurn) { SubmitFacing(forward); }
                if (!_combat.CanMove)
                {
                    if (_combat.CanTurn) { _motor.ClearMovementInput(); }
                    else { _motor.ClearInput(); }
                    return;
                }
            }
            else { SubmitFacing(forward); }
            var x = (keys.dKey.isPressed ? 1 : 0) - (keys.aKey.isPressed ? 1 : 0);
            var y = (keys.wKey.isPressed ? 1 : 0) - (keys.sKey.isPressed ? 1 : 0);
            var movement = CameraRelativeInput(new Vector2(x, y), forward);
            _motor.Submit(new Vector3(movement.x, 0, movement.y), keys.spaceKey.wasPressedThisFrame);
        }
        private void ReadAbilityInput(Keyboard keys)
        {
            if (keys.qKey.wasPressedThisFrame) { _combat.RequestAbility(); }
            if (keys.zKey.wasPressedThisFrame) { _combat.CycleAbility(-1); }
            if (keys.xKey.wasPressedThisFrame) { _combat.CycleAbility(1); }
        }

        public static Vector2 CameraRelativeInput(Vector2 input, Vector3 cameraForward)
        {
            var forward = Vector3.ProjectOnPlane(cameraForward, Vector3.up);
            forward = forward.sqrMagnitude > .001f ? forward.normalized : Vector3.forward;
            var right = Vector3.Cross(Vector3.up, forward);
            var world = (right * input.x + forward * input.y);
            return Vector2.ClampMagnitude(new Vector2(world.x, world.z), 1);
        }

        public void BindCamera(Camera camera, ICameraHeadingProvider cameraHeading = null)
        {
            _camera = camera;
            _cameraHeading = cameraHeading;
        }
        /// <summary>Switches between RMB Lobby orbit and continuous Party Match mouse-look.</summary>
        public void SetControlMode(CatPlayerControlMode mode)
        {
            if (_controlMode == mode) { return; }
            _controlMode = mode;
            _motor.ClearInput();
        }

        /// <summary>Enables or disables local device input without disabling presentation components.</summary>
        public void SetInputEnabled(bool enabled)
        {
            _inputEnabled = enabled;
            if (!enabled)
            {
                _motor.ClearInput();
                _combat?.ClearInput();
            }
        }
        private void RequestTestControlModeToggle()
        {
            if (TestControlModeToggleRequested != null)
            {
                TestControlModeToggleRequested.Invoke();
                return;
            }

            SetControlMode(_controlMode == CatPlayerControlMode.Lobby
                ? CatPlayerControlMode.PartyMatch
                : CatPlayerControlMode.Lobby);
        }
        public void SetHome(Vector3 position, Quaternion rotation) { _home = position; _homeRotation = rotation; }
        public void ResetPlayer()
        {
            var combatant = GetComponent<CatCombatant>();
            if (combatant != null) { combatant.SetSpawn(_home, _homeRotation); combatant.Respawn(); }
            else { _motor.Warp(_home, _homeRotation); }
            _cameraHeading?.AlignBehindTarget();
        }
        private void SubmitFacing(Vector3 fallbackForward)
        {
            if (_cameraHeading != null) { _motor.SubmitFacing(_cameraHeading.PlanarForward); }
            else { _motor.SubmitFacing(fallbackForward); }
        }
        private static void SetActorLayerRecursively(
            Transform node,
            int targetLayer,
            int playerLayer,
            int botLayer)
        {
            var currentLayer = node.gameObject.layer;
            if (currentLayer == 0 || currentLayer == playerLayer || currentLayer == botLayer)
            {
                node.gameObject.layer = targetLayer;
            }
            for (var i = 0; i < node.childCount; i++)
            {
                SetActorLayerRecursively(node.GetChild(i), targetLayer, playerLayer, botLayer);
            }
        }
    }
}
