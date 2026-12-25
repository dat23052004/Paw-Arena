using UnityEngine;

namespace PawArena.Gameplay.Maps
{
    /// <summary>Suspended platforms with a host-triggered release and a hinge at the facade.</summary>
    [RequireComponent(typeof(ArenaMapRuntime))]
    public sealed class ElevatorPlatforms : MonoBehaviour
    {
        [SerializeField] private Rigidbody[] _cars;
        [SerializeField] private Transform[] _suspension;
        [SerializeField, Range(0, 25)] private float _tilt = 15;
        [SerializeField, Min(1)] private float _cycle = 9;
        private readonly Vector3[] _rest = new Vector3[2];
        private ArenaMapRuntime _map;
        private bool _released;
        private float _motionTime;
        private float _releaseTime;

        private void Awake()
        {
            _map = GetComponent<ArenaMapRuntime>();
            for (var i = 0; i < _cars.Length; i++) { _rest[i] = _cars[i].transform.localPosition; }
        }

        private void FixedUpdate()
        {
            if (!_map.HasRoundStarted) { return; }
            // Multiple physics ticks can share one host timestamp. Keep platform velocity continuous.
            _motionTime += Time.fixedDeltaTime;
            float time = _motionTime;
            if (!_released && _map.IsSuddenDeath)
            {
                _released = true;
                _releaseTime = time;
                foreach (var cable in _suspension)
                {
                    _map.Effects.Sparks(cable.position, 16);
                    cable.gameObject.SetActive(false);
                }
            }

            var phase = time * (2 * Mathf.PI / _cycle);
            var drop = _released ? Mathf.SmoothStep(0, 1, (time - _releaseTime) / 1.6f) : 0;
            var hinge = Vector3.forward * 3;
            for (var i = 0; i < _cars.Length; i++)
            {
                float wave = Mathf.Sin(phase) * (i == 0 ? 1 : -1);
                var turn = Quaternion.AngleAxis(-drop * (_tilt + 4 * wave), Vector3.right);
                var local = _rest[i] + Vector3.up * (.39f * wave) + hinge - turn * hinge;
                _cars[i].MovePosition(transform.TransformPoint(local));
                _cars[i].MoveRotation(transform.rotation * turn);
            }
        }
    }
}
