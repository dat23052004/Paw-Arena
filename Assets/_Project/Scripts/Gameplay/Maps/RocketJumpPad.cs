using PawArena.Gameplay.Match;
using UnityEngine;

namespace PawArena.Gameplay.Maps
{
    /// <summary>Launches active round participants only from the top of the authored trampoline.</summary>
    [DisallowMultipleComponent, RequireComponent(typeof(ArenaMapRuntime))]
    public sealed class RocketJumpPad : MonoBehaviour
    {
        [SerializeField, Min(1)] private float _bounceHeight = 18;
        [SerializeField, Min(.1f)] private float _surfaceRadius = 1.55f;
        [SerializeField, Min(.1f)] private float _bounceCooldown = .5f;
        [SerializeField] private Transform _surface;
        private ArenaMapRuntime _map;
        private CapsuleCollider[] _capsules;
        private float[] _nextBounce;

        private void Awake()
        {
            _map = GetComponent<ArenaMapRuntime>();
            if (_surface == null)
            {
                foreach (var node in _map.Geometry.GetComponentsInChildren<Transform>(true))
                { if (node.name == "JumpPad_TriggerAnchor") { _surface = node; break; } }
            }
        }
        private void OnEnable() => _map.RoundStarted += BindActors;
        private void OnDisable() => _map.RoundStarted -= BindActors;
        private void BindActors()
        {
            _capsules = new CapsuleCollider[_map.Actors.Count];
            _nextBounce = new float[_map.Actors.Count];
            for (var i = 0; i < _capsules.Length; i++)
            { _capsules[i] = _map.Actors[i].Instance.GetComponent<CapsuleCollider>(); }
        }
        private void FixedUpdate()
        {
            if (!_map.HasRoundStarted || _surface == null || _capsules == null) { return; }
            var center = _surface.position;
            for (var i = 0; i < _capsules.Length; i++)
            {
                LocalMatchActor actor = _map.Actors[i];
                var body = actor.Motor.Body;
                if (actor.IsEliminated || _capsules[i] == null || actor.Motor.Suspended ||
                    body == null || body.isKinematic || Time.time < _nextBounce[i] || body.linearVelocity.y > .2f) { continue; }
                var foot = _capsules[i].bounds;
                var dx = foot.center.x - center.x;
                var dz = foot.center.z - center.z;
                if (dx * dx + dz * dz > _surfaceRadius * _surfaceRadius) { continue; }
                var height = foot.min.y - center.y;
                // Include this step's descent to avoid tunnelling past a thin fabric surface.
                if (height < -.25f || height + body.linearVelocity.y * Time.fixedDeltaTime > .15f) { continue; }
                if (actor.Motor.TryBounce(_bounceHeight)) { _nextBounce[i] = Time.time + _bounceCooldown; }
            }
        }
    }
}
