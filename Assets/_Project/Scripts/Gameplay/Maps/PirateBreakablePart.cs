using PawArena.Gameplay.Combat;
using UnityEngine;

namespace PawArena.Gameplay.Maps
{
    /// <summary>A single authored deck plank, bridge plank or crate receiving combat/projectile impacts.</summary>
    public sealed class PirateBreakablePart : MonoBehaviour, ICombatImpactReceiver
    {
        private PirateShipDestruction _owner;
        private Collider _collider;
        private float _strength, _elapsed;
        private Vector3 _rest, _drift;
        /// <summary>Prevents overlapping damage variants from owning the same intact plank.</summary>
        public bool Broken { get; private set; }
        /// <summary>Registers the original collider and health without changing its mesh shape.</summary>
        public void Initialize(PirateShipDestruction owner, Renderer visual, Collider collider, float strength)
        {
            _owner = owner;
            _collider = collider;
            _strength = strength;
            _rest = transform.position;
        }
        /// <summary>Accepts both punches and cannonball damage.</summary>
        public void ApplyImpact(Vector3 worldPoint, Vector3 impulse, float damage)
        {
            if (Broken || !_owner.AcceptsDamage) { return; }
            _strength -= Mathf.Max(0, damage);
            _drift = Vector3.ClampMagnitude(impulse, 2);
            if (_strength <= 0) { _owner.Break(this); }
        }
        /// <summary>Disables intact collision and visuals before a precut variant is enabled.</summary>
        public void RemoveForReplacement()
        {
            Broken = true;
            gameObject.SetActive(false);
        }
        /// <summary>Starts cheap visual debris; the hole is immediately physically open.</summary>
        public void BeginFall()
        {
            Broken = true;
            if (_collider != null) { _collider.enabled = false; }
        }
        /// <summary>Finite visual fall; no runtime non-convex dynamic mesh cooking.</summary>
        public bool Advance(float delta, float duration)
        {
            _elapsed += delta;
            transform.position = _rest + _drift * _elapsed + Physics.gravity * (.5f * _elapsed * _elapsed);
            transform.Rotate(Vector3.forward, 70 * delta, Space.Self);
            if (_elapsed < duration) { return false; }
            gameObject.SetActive(false);
            return true;
        }
    }
}
