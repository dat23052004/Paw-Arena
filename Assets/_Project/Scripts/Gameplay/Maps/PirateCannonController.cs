using System.Collections.Generic;
using PawArena.Core.Control;
using PawArena.Gameplay.Combat;
using PawArena.Gameplay.Match;
using PawArena.Gameplay.Player;
using PawArena.Gameplay.Cameras;
using UnityEngine;
using UnityEngine.InputSystem;

namespace PawArena.Gameplay.Maps
{
    /// <summary>Local cannon interaction; UI consumes presentation state without living inside the map scene.</summary>
    [DisallowMultipleComponent, RequireComponent(typeof(ArenaMapRuntime))]
    public sealed class PirateCannonController : MonoBehaviour
    {
        [Header("Interaction")]
        [SerializeField, Min(.5f)] private float _interactionRange = 2.5f;
        [SerializeField, Range(.1f, 2)] private float _mouseSensitivityMultiplier = .65f;
        [SerializeField] private float _startingElevation = 12;
        [SerializeField, Min(.5f)] private float _cameraDistance = 2.4f;
        [SerializeField, Min(0)] private float _cameraHeight = 2.4f;
        [SerializeField, Range(0, 90)] private float _yawLimit = 55f;
        [SerializeField] private Vector2 _elevationLimits = new Vector2(-10, 50);
        [Header("Cannonball")]
        [SerializeField, Min(.1f)] private float _cooldownSeconds = 3f;
        [SerializeField, Min(1)] private float _muzzleSpeed = 20f;
        [SerializeField, Min(1)] private float _damage = 100f;
        [SerializeField, Min(0)] private float _knockback = 12f;
        [SerializeField, Min(.01f)] private float _ballRadius = .16f;
        [SerializeField] private Material _ballMaterial;
        [SerializeField] private Material _trajectoryMaterial;
        private readonly List<PirateCannon> _cannons = new List<PirateCannon>(4);
        private readonly PirateCannonball[] _balls = new PirateCannonball[12];
        private readonly Vector3[] _trajectoryPoints = new Vector3[64];
        private readonly RaycastHit[] _previewHits = new RaycastHit[32];
        private ArenaMapRuntime _map;
        private LocalMatchActor _localActor;
        private CatPlayerController _input;
        private CinemachineCameraDirector _cameraDirector;
        private bool _previousInput;
        private bool _hasControl;
        private PirateCannon _nearby, _controlled;
        private LineRenderer _trajectory;
        /// <summary>Shows the E interaction prompt only to an active, nearby player.</summary>
        public bool CanInteract => _nearby != null && _controlled == null;
        public Transform InteractionMount => CanInteract ? _nearby.ViewMount : null;
        /// <summary>Whether local input currently aims a cannon.</summary>
        public bool IsControlling => _controlled != null;
        /// <summary>Remaining reload time for the gun being aimed or approached.</summary>
        public float Cooldown => _controlled ? _controlled.Cooldown : _nearby ? _nearby.Cooldown : 0;
        public float ReloadDuration => _cooldownSeconds;

        private void Awake()
        {
            _map = GetComponent<ArenaMapRuntime>();
            foreach (var node in _map.Geometry.GetComponentsInChildren<Transform>())
            {
                if (!node.name.Contains("_Cannon_") || node.GetComponent<MeshFilter>() != null) { continue; }
                var cannon = node.gameObject.AddComponent<PirateCannon>();
                if (cannon.Initialize()) { _cannons.Add(cannon); }
            }
            for (var i = 0; i < _balls.Length; i++)
            {
                var ball = GameObject.CreatePrimitive(PrimitiveType.Sphere);
                ball.name = "PooledCannonball_" + i;
                ball.transform.SetParent(transform, false);
                ball.transform.localScale = Vector3.one * (_ballRadius * 2);
                var collider = ball.GetComponent<Collider>();
                collider.enabled = false;
                Destroy(collider);
                ball.GetComponent<Renderer>().sharedMaterial = _ballMaterial;
                _balls[i] = ball.AddComponent<PirateCannonball>();
                ball.SetActive(false);
            }
            var preview = new GameObject("AimTrajectory");
            preview.transform.SetParent(transform, false);
            _trajectory = preview.AddComponent<LineRenderer>();
            _trajectory.sharedMaterial = _trajectoryMaterial;
            _trajectory.generateLightingData = true;
            _trajectory.startWidth = _trajectory.endWidth = .045f;
            _trajectory.useWorldSpace = true;
            _trajectory.enabled = false;
        }
        private void OnEnable()
        {
            _map.RoundStarted += Begin;
            _map.RoundEnded += Stop;
            _map.ParticipantLeaving += ReleaseParticipant;
        }
        private void OnDisable()
        {
            _map.RoundStarted -= Begin;
            _map.RoundEnded -= Stop;
            _map.ParticipantLeaving -= ReleaseParticipant;
            Stop();
        }
        private void Begin()
        {
            _cameraDirector = FindAnyObjectByType<CinemachineCameraDirector>();
            for (var i = 0; i < _map.Actors.Count; i++)
            {
                if (_map.Actors[i].PlayerId != _map.LocalPlayerId) { continue; }
                _localActor = _map.Actors[i];
                _input = _localActor.Instance.GetComponent<CatPlayerController>();
                if (_localActor.Combatant != null) { _localActor.Combatant.HitReceived += OnHit; }
                break;
            }
        }
        private void Update()
        {
            if (_hasControl && _controlled == null) { ExitControl(); }
            _nearby = null;
            if (GameplayInputGate.IsUiBlocked)
            {
                return;
            }

            if (!_map.HasRoundStarted || _localActor == null || _localActor.IsEliminated || _input == null ||
                _localActor.Combatant == null || !_localActor.Combatant.CanAct || !Application.isFocused)
            {
                ExitControl();
                return;
            }
            var keys = Keyboard.current;
            if (keys == null) { ExitControl(); return; }
            if (_controlled != null)
            {
                if (Vector3.Distance(_localActor.Transform.position, _controlled.InteractionPosition) > _interactionRange * 1.4f ||
                    keys.eKey.wasPressedThisFrame || keys.escapeKey.wasPressedThisFrame)
                {
                    ExitControl();
                    return;
                }
                if (_cameraDirector != null)
                {
                    _controlled.AimAlong(_cameraDirector.EquipmentAimDirection, _yawLimit, _elevationLimits, float.MaxValue);
                }
                DrawTrajectory();
                if ((Mouse.current?.leftButton.wasPressedThisFrame == true || keys.spaceKey.wasPressedThisFrame) && _controlled.Cooldown <= 0)
                {
                    Fire();
                }
                return;
            }
            var best = _interactionRange * _interactionRange;
            for (var i = 0; i < _cannons.Count; i++)
            {
                var distance = (_localActor.Transform.position - _cannons[i].InteractionPosition).sqrMagnitude;
                if (distance < best) { _nearby = _cannons[i]; best = distance; }
            }
            if (_nearby != null && keys.eKey.wasPressedThisFrame)
            {
                if (_cameraDirector == null) { return; }
                _nearby.CenterAim(_startingElevation, _yawLimit, _elevationLimits);
                var boreElevation = Mathf.Asin(Mathf.Clamp(_nearby.Direction.y, -1, 1)) * Mathf.Rad2Deg;
                var viewLimits = _elevationLimits + Vector2.one * (boreElevation - _nearby.Aim.y);
                if (!_cameraDirector.BeginEquipmentView(_nearby.ViewMount, _nearby.Direction, _yawLimit, viewLimits,
                    _cameraDistance, _cameraHeight, _mouseSensitivityMultiplier)) { return; }
                _controlled = _nearby;
                _hasControl = true;
                _previousInput = _input.InputEnabled;
                _input.SetInputEnabled(false);
                _trajectory.enabled = true;
                DrawTrajectory();
            }
        }
        private void Fire()
        {
            for (var i = 0; i < _balls.Length; i++)
            {
                if (_balls[i].gameObject.activeSelf) { continue; }
                _balls[i].Launch(_controlled.ShotOrigin, _controlled.Direction * _muzzleSpeed, _localActor.Combatant,
                    _controlled.transform, _damage, _knockback, _ballRadius);
                _controlled.MarkFired(_cooldownSeconds);
                return;
            }
        }
        private void DrawTrajectory()
        {
            const float step = .06f;
            var origin = _controlled.ShotOrigin;
            var velocity = _controlled.Direction * _muzzleSpeed;
            _trajectoryPoints[0] = origin;
            var used = 1;
            for (var i = 1; i < _trajectoryPoints.Length; i++)
            {
                var t = step * i;
                var point = origin + velocity * t + Physics.gravity * (.5f * t * t);
                var displacement = point - _trajectoryPoints[i - 1];
                var count = Physics.SphereCastNonAlloc(_trajectoryPoints[i - 1], _ballRadius, displacement.normalized,
                    _previewHits, displacement.magnitude, ~0, QueryTriggerInteraction.Ignore);
                var nearest = float.PositiveInfinity;
                for (var j = 0; j < count; j++)
                {
                    if (_previewHits[j].collider.transform.IsChildOf(_controlled.transform) ||
                        _previewHits[j].collider.transform.IsChildOf(_localActor.Transform)) { continue; }
                    nearest = Mathf.Min(nearest, _previewHits[j].distance);
                }
                var collided = !float.IsPositiveInfinity(nearest);
                _trajectoryPoints[used++] = collided ? _trajectoryPoints[i - 1] + displacement.normalized * nearest : point;
                if (collided) { break; }
            }
            _trajectory.positionCount = used;
            for (var i = 0; i < used; i++) { _trajectory.SetPosition(i, _trajectoryPoints[i]); }
        }
        private void OnHit(CatCombatant attacker, CatCombatant target) => ExitControl();
        private void ReleaseParticipant(string playerId)
        {
            if (_localActor?.PlayerId == playerId) { Stop(); }
        }
        private void ExitControl()
        {
            if (_hasControl && _cameraDirector != null) { _cameraDirector.EndEquipmentView(); }
            if (_hasControl && _input != null) { _input.SetInputEnabled(_previousInput); }
            _hasControl = false;
            _controlled = null;
            if (_trajectory != null) { _trajectory.enabled = false; }
        }
        private void Stop()
        {
            ExitControl();
            _nearby = null;
            if (_localActor?.Combatant != null) { _localActor.Combatant.HitReceived -= OnHit; }
            _localActor = null;
            for (var i = 0; i < _balls.Length; i++)
            {
                if (_balls[i] != null) { _balls[i].gameObject.SetActive(false); }
            }
        }
    }
}
