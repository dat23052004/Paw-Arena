using UnityEngine;

namespace PawArena.Bootstrap
{
    /// <summary>Local movement about an authored pivot, independent of the prize disc.</summary>
    public sealed class WinterOrnament : MonoBehaviour
    {
        [SerializeField] private Vector3 _swingDegrees;
        [SerializeField] private float _lift;
        [SerializeField] private float _period;
        [SerializeField] private float _phase;
        private Vector3 _home;
        private Quaternion _rest;

        public void Configure(Vector3 swingDegrees, float lift, float period, float phase)
        {
            _swingDegrees = swingDegrees;
            _lift = lift;
            _period = period;
            _phase = phase;
        }

        private void Awake()
        {
            _home = transform.localPosition;
            _rest = transform.localRotation;
        }

        private void Update()
        {
            float angle = Time.time * (Mathf.PI * 2f / _period) + _phase;
            float swing = Mathf.Sin(angle) + .14f * Mathf.Sin(angle * 2f + .67f);
            transform.localRotation = _rest * Quaternion.Euler(_swingDegrees * swing);
            if (_lift != 0f)
            {
                transform.localPosition = _home + Vector3.up * (_lift * Mathf.Cos(angle));
            }
        }
    }
}
