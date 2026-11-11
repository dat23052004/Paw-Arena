using System.Collections.Generic;
using PawArena.Gameplay.Match;
using UnityEngine;

namespace PawArena.Gameplay.Maps
{
    /// <summary>Three authored drums rotate; continuous physical contact controls elimination.</summary>
    [DisallowMultipleComponent, RequireComponent(typeof(ArenaMapRuntime))]
    public sealed class GrinderMechanism : MonoBehaviour, IArenaEliminationRule
    {
        [SerializeField, Min(.01f)] private float _contactSeconds = 2f;
        [SerializeField] private float _rotationSpeed = 90f;
        private ArenaMapRuntime _map;
        private readonly List<GrinderRotorContact> _rotors = new List<GrinderRotorContact>(3);
        private float[] _contactTime;

        private void Awake()
        {
            _map = GetComponent<ArenaMapRuntime>();
            foreach (var node in _map.Geometry.GetComponentsInChildren<Transform>())
            {
                if (!node.name.StartsWith("Rotor_", System.StringComparison.Ordinal) || !node.name.EndsWith("_Pivot", System.StringComparison.Ordinal)) { continue; }
                var body = node.gameObject.AddComponent<Rigidbody>();
                body.isKinematic = true;
                body.useGravity = false;
                body.interpolation = RigidbodyInterpolation.Interpolate;
                var rotor = node.gameObject.AddComponent<GrinderRotorContact>();
                rotor.Initialize(body, node.name.Contains("02") ? -1 : 1);
                _rotors.Add(rotor);
            }
        }

        private void OnEnable() => _map.RoundStarted += Begin;
        private void OnDisable() => _map.RoundStarted -= Begin;
        private void Begin() => _contactTime = new float[_map.Actors.Count];

        private void FixedUpdate()
        {
            if (!_map.HasRoundStarted || _contactTime == null) { return; }
            for (var r = 0; r < _rotors.Count; r++) { _rotors[r].Rotate(_rotationSpeed * Time.fixedDeltaTime); }
            for (var i = 0; i < _map.Actors.Count; i++)
            {
                var actor = _map.Actors[i];
                var touching = false;
                if (!actor.IsEliminated && actor.Motor != null)
                {
                    for (var r = 0; r < _rotors.Count; r++)
                    {
                        if (_rotors[r].IsTouching(actor.Motor.Body)) { touching = true; break; }
                    }
                }
                _contactTime[i] = touching ? _contactTime[i] + Time.fixedDeltaTime : 0;
            }
        }

        /// <summary>Leaving all drums resets the timer; ordinary falls still eliminate.</summary>
        public bool ShouldEliminate(LocalMatchActor actor, bool outsideBounds)
        {
            if (outsideBounds) { return true; }
            for (var i = 0; i < _map.Actors.Count; i++)
            {
                if (_map.Actors[i] == actor) { return _contactTime != null && _contactTime[i] >= _contactSeconds; }
            }
            return false;
        }
    }
}
