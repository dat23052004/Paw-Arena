using PawArena.Gameplay.Combat;
using UnityEngine;

namespace PawArena.Gameplay.Maps
{
    /// <summary>Pooled ballistic projectile with swept collision and one authoritative impact.</summary>
    public sealed class PirateCannonball : MonoBehaviour
    {
        private readonly RaycastHit[] _hits = new RaycastHit[64];
        private Vector3 _velocity;
        private CatCombatant _owner;
        private Transform _cannon;
        private float _age, _damage, _knockback, _radius;
        /// <summary>Arms an inactive pooled ball.</summary>
        public void Launch(Vector3 origin, Vector3 velocity, CatCombatant owner, Transform cannon, float damage, float knockback, float radius)
        {
            transform.position = origin;
            _velocity = velocity;
            _owner = owner;
            _cannon = cannon;
            _damage = damage;
            _knockback = knockback;
            _radius = radius;
            _age = 0;
            gameObject.SetActive(true);
        }
        private void FixedUpdate()
        {
            var delta = Time.fixedDeltaTime;
            var displacement = _velocity * delta + Physics.gravity * (.5f * delta * delta);
            var distance = displacement.magnitude;
            var count = Physics.SphereCastNonAlloc(transform.position, _radius, displacement.normalized, _hits, distance, ~0, QueryTriggerInteraction.Ignore);
            var nearest = -1;
            var closest = float.PositiveInfinity;
            for (var i = 0; i < count; i++)
            {
                var hit = _hits[i];
                if (hit.collider.transform.IsChildOf(_cannon) || (_owner != null && ResolveActor(hit) == _owner)) { continue; }
                if (hit.distance < closest) { closest = hit.distance; nearest = i; }
            }
            if (nearest >= 0)
            {
                Impact(_hits[nearest]);
                gameObject.SetActive(false);
                return;
            }
            transform.position += displacement;
            _velocity += Physics.gravity * delta;
            _age += delta;
            if (_age >= 8) { gameObject.SetActive(false); }
        }
        private static CatCombatant ResolveActor(RaycastHit hit)
        {
            var body = Characters.CatLocomotion.ResolveActorBody(hit.rigidbody);
            return body != null ? body.GetComponentInParent<CatCombatant>() : hit.collider.GetComponentInParent<CatCombatant>();
        }
        private void Impact(RaycastHit hit)
        {
            var impulse = _velocity.normalized * _knockback + Vector3.up * (_knockback * .2f);
            var combatant = ResolveActor(hit);
            if (combatant != null)
            {
                if (!combatant.ReceiveHit(_owner, _damage, impulse) && combatant.Body != null && !combatant.Body.isKinematic)
                {
                    // Knocked-out or briefly immune players are still physically pushed by a cannonball.
                    combatant.Motor.PhysicalActor.ApplyVelocityChange(impulse);
                }
                return;
            }
            var receiver = hit.collider.GetComponentInParent<ICombatImpactReceiver>();
            receiver?.ApplyImpact(hit.point, impulse, _damage);
            if (receiver == null && hit.rigidbody != null && !hit.rigidbody.isKinematic)
            {
                hit.rigidbody.AddForceAtPosition(impulse, hit.point, ForceMode.Impulse);
            }
        }
    }
}
