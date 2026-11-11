using UnityEngine;

namespace PawArena.Gameplay.Maps
{
    /// <summary>One-shot tile contact and presentation, driven centrally by CauldronTiles.</summary>
    public sealed class CauldronFallingTile : MonoBehaviour
    {
        private static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");
        private static readonly int ColorId = Shader.PropertyToID("_Color");
        private static readonly int EmissionColorId = Shader.PropertyToID("_EmissionColor");
        private CauldronTiles _owner;
        private Renderer _renderer;
        private Collider _collider;
        private MaterialPropertyBlock _properties;
        private Vector3 _rest;
        private Color _lit;
        private float _elapsed;
        private float _emission;
        /// <summary>Activated tiles cannot reset their delay by repeated footsteps.</summary>
        public bool Activated { get; private set; }

        /// <summary>Initializes the authored tile without duplicating its material.</summary>
        public void Initialize(CauldronTiles owner, Renderer visual, Collider collider)
        {
            _owner = owner;
            _renderer = visual;
            _collider = collider;
            _properties = new MaterialPropertyBlock();
            _rest = transform.localPosition;
        }

        private void OnCollisionEnter(Collision collision) => Contact(collision);
        private void OnCollisionStay(Collision collision) => Contact(collision);
        private void Contact(Collision collision)
        {
            if (Activated || _owner == null || collision.rigidbody == null) { return; }
            // Sideways punches/bodies under a layer do not count as stepping on its top.
            if (_collider == null || collision.rigidbody.position.y < _collider.bounds.max.y - .12f) { return; }
            _owner.Touch(this, collision.rigidbody);
        }

        /// <summary>Lights immediately on the first valid footstep.</summary>
        public void Activate(Color lit, float emissionIntensity)
        {
            Activated = true;
            _lit = lit;
            _emission = Mathf.Max(0, emissionIntensity);
            SetColor(lit);
        }

        /// <summary>Flashes while falling after the delay, then removes both visual and collision.</summary>
        public bool Advance(float delta, float delay, float duration, float distance, float frequency)
        {
            _elapsed += delta;
            if (_elapsed < delay) { return false; }
            if (_collider != null) { _collider.enabled = false; }
            var t = Mathf.Clamp01((_elapsed - delay) / Mathf.Max(.01f, duration));
            transform.localPosition = _rest + Vector3.down * (distance * t * t);
            SetColor(Mathf.Sin((_elapsed - delay) * frequency * Mathf.PI * 2) >= 0 ? Color.white : _lit * .45f);
            if (t < 1) { return false; }
            gameObject.SetActive(false);
            return true;
        }

        private void SetColor(Color color)
        {
            _renderer.GetPropertyBlock(_properties);
            _properties.SetColor(BaseColorId, color);
            _properties.SetColor(ColorId, color);
            _properties.SetColor(EmissionColorId, new Color(color.r * _emission, color.g * _emission, color.b * _emission, 1));
            _renderer.SetPropertyBlock(_properties);
        }
    }
}
