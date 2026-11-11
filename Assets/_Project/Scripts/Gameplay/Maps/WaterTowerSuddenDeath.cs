using System;
using UnityEngine;

namespace PawArena.Gameplay.Maps
{
    /// <summary>Releases the five authored tank panels on the host's Sudden Death event.</summary>
    [DisallowMultipleComponent, RequireComponent(typeof(ArenaMapRuntime))]
    public sealed class WaterTowerSuddenDeath : MonoBehaviour
    {
        [SerializeField] private string _eventId = "water-tower.sudden-death";
        [SerializeField, Min(0)] private float _releaseInterval = .18f;
        [SerializeField, Min(0)] private float _outwardSpeed = 5f;
        [SerializeField, Min(0)] private float _upwardSpeed = 2f;
        [SerializeField, Min(1)] private float _debrisLifetime = 20f;
        [SerializeField, Min(.05f), Tooltip("Brief outward release clears the fixed hoops before gravity takes over.")]
        private float _burstSeconds = .3f;
        [SerializeField, Min(.1f)] private float _burstDistance = .65f;
        [SerializeField] private Material _waterMaterial;
        [SerializeField, Min(1)] private float _waterSpreadSeconds = 3.2f;
        [SerializeField, Min(1)] private float _waterDrainSeconds = 8f;
        [SerializeField, Range(.05f, 1), Tooltip("Pool surface area relative to the original full-roof spill.")]
        private float _waterAreaMultiplier = 1f / 3f;
        [SerializeField, Range(.1f, 1)] private float _wetAccelerationMultiplier = .65f;
        [SerializeField, Range(.1f, 1)] private float _wetBrakingMultiplier = .35f;
        private ArenaMapRuntime _map;
        private Rigidbody[] _pieces;
        private Vector3[] _piecePositions, _directions;
        private Quaternion[] _pieceRotations;
        private WaterTowerSpill _spill;
        private Vector3 _center;
        private bool _released;
        private bool _triggered;
        private float _startedAt;
        private int _nextPiece;
        private void Awake()
        {
            _map = GetComponent<ArenaMapRuntime>();
            Transform group = null;
            foreach (var node in _map.Geometry.GetComponentsInChildren<Transform>(true))
            {
                if (node.name == "SD_BREAKAWAY_PIECES") { group = node; }
                if (node.name == "Tank_Platform" && node.TryGetComponent<Renderer>(out var platform))
                {
                    _center = platform.bounds.center;
                }
            }
            if (group == null)
            {
                Debug.LogError("Water Tower is missing SD_BREAKAWAY_PIECES.", this);
                enabled = false;
                return;
            }
            _pieces = group.GetComponentsInChildren<Rigidbody>(true);
            if (_pieces.Length == 0)
            {
                Debug.LogError("Water Tower breakaway group has no rigidbody panels to release.", this);
                enabled = false;
                return;
            }
            Array.Sort(_pieces, (a, b) => string.CompareOrdinal(a.name, b.name));
            _piecePositions = new Vector3[_pieces.Length];
            _pieceRotations = new Quaternion[_pieces.Length];
            _directions = new Vector3[_pieces.Length];
            var fixedColliders = group.parent.GetComponentsInChildren<Collider>(true);
            var index = 0;
            foreach (var body in _pieces)
            {
                _piecePositions[index] = body.position;
                _pieceRotations[index] = body.rotation;
                _directions[index] = Vector3.ProjectOnPlane(body.worldCenterOfMass - _center, transform.up).normalized;
                index++;
                body.isKinematic = true;
                body.useGravity = true;
                body.constraints = RigidbodyConstraints.None;
                body.gameObject.isStatic = false;
                foreach (var collider in body.GetComponentsInChildren<Collider>())
                {
                    collider.gameObject.isStatic = false;
                    collider.gameObject.layer = 0;
                    // Detached staves must not snag on the fixed tank hoops/cap at their authored seams.
                    // The roof and player colliders remain solid.
                    foreach (var fixedCollider in fixedColliders)
                    {
                        if (!fixedCollider.transform.IsChildOf(group))
                        {
                            Physics.IgnoreCollision(collider, fixedCollider);
                        }
                    }
                }
            }
            _spill = gameObject.AddComponent<WaterTowerSpill>();
            _spill.Initialize(_map, _center, _directions[0], _waterMaterial,
                _waterSpreadSeconds, _waterDrainSeconds, _waterAreaMultiplier,
                _wetAccelerationMultiplier, _wetBrakingMultiplier);
        }
        private void OnEnable()
        {
            _map.MilestoneReached += OnMilestone;
            _map.RoundEnded += Freeze;
        }
        private void OnDisable()
        {
            if (_map != null) { _map.MilestoneReached -= OnMilestone; _map.RoundEnded -= Freeze; }
            Freeze();
        }
        private void OnMilestone(MapTimelineMilestone milestone)
        {
            if (milestone.EventId != _eventId && !milestone.IsSuddenDeath) { return; }
            BeginRelease();
        }
        private void BeginRelease()
        {
            if (_triggered || _pieces == null || _pieces.Length == 0) { return; }
            _triggered = true;
            _released = true;
            _startedAt = Time.time;
            // Capture world poses after the loaded hierarchy has reached its final arena placement.
            for (var i = 0; i < _pieces.Length; i++)
            {
                _piecePositions[i] = _pieces[i].transform.position;
                _pieceRotations[i] = _pieces[i].transform.rotation;
            }
            _spill?.BeginSpill();
        }
        private void Update()
        {
            // Reconcile the authoritative phase as well as listening to its transition event.
            if (_map.HasRoundStarted && _map.IsSuddenDeath && !_triggered) { BeginRelease(); }
            if (!_released || !_map.HasRoundStarted) { return; }
            var elapsed = Time.time - _startedAt;
            if (elapsed < _debrisLifetime) { return; }
            foreach (var body in _pieces) { if (body != null) { body.gameObject.SetActive(false); } }
            _released = false;
        }
        private void FixedUpdate()
        {
            if (!_released || !_map.HasRoundStarted) { return; }
            var elapsed = Time.time - _startedAt;
            for (var i = _nextPiece; i < _pieces.Length; i++)
            {
                var age = elapsed - i * _releaseInterval;
                if (age < 0) { break; }
                var body = _pieces[i];
                var outward = _directions[i];
                var t = Mathf.Clamp01(age / Mathf.Max(.05f, _burstSeconds));
                body.MovePosition(_piecePositions[i] + (outward * _burstDistance + transform.up * .15f) * t);
                body.MoveRotation(Quaternion.AngleAxis(18 * t, Vector3.Cross(transform.up, outward)) * _pieceRotations[i]);
                if (t < 1) { continue; }
                body.position = _piecePositions[i] + outward * _burstDistance + transform.up * .15f;
                body.rotation = Quaternion.AngleAxis(18, Vector3.Cross(transform.up, outward)) * _pieceRotations[i];
                body.isKinematic = false;
                body.linearDamping = .15f;
                body.angularDamping = .35f;
                body.linearVelocity = outward * _outwardSpeed + transform.up * _upwardSpeed;
                body.angularVelocity = Vector3.Cross(transform.up, outward) * 1.5f;
                body.WakeUp();
                _nextPiece = i + 1;
            }
        }
        private void Freeze()
        {
            _released = false;
            _spill?.StopSpill();
            if (_pieces == null) { return; }
            foreach (var body in _pieces) { if (body != null) { body.isKinematic = true; } }
        }
    }
}
