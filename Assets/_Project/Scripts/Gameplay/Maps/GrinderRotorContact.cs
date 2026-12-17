using System.Collections.Generic;
using UnityEngine;

namespace PawArena.Gameplay.Maps
{
    /// <summary>Tracks real collider contacts rather than an oversized rotor kill trigger.</summary>
    public sealed class GrinderRotorContact : MonoBehaviour
    {
        private readonly Dictionary<Collider, Rigidbody> _contacts = new Dictionary<Collider, Rigidbody>(16);
        private Rigidbody _body;
        private float _direction;
        /// <summary>Configures the existing drum pivot.</summary>
        public void Initialize(Rigidbody body, float direction) { _body = body; _direction = direction; }
        /// <summary>Rotates around the authored Unity local Z axle.</summary>
        public void Rotate(float degrees) => _body.MoveRotation(_body.rotation * Quaternion.AngleAxis(degrees * _direction, Vector3.forward));
        private void OnCollisionEnter(Collision hit) { if (hit.rigidbody != null) { _contacts[hit.collider] = Characters.CatLocomotion.ResolveActorBody(hit.rigidbody); } }
        private void OnCollisionExit(Collision hit) => _contacts.Remove(hit.collider);
        private void OnDisable() => _contacts.Clear();
        /// <summary>Multiple colliders on one player do not reset contact when only one exits.</summary>
        public bool IsTouching(Rigidbody body)
        {
            foreach (var pair in _contacts)
            {
                if (pair.Key != null && pair.Key.enabled && pair.Value == body) { return true; }
            }
            return false;
        }
    }
}
