using PawArena.Gameplay.Combat;
using UnityEngine;

namespace PawArena.Gameplay.Characters.PhysicsFirst
{
    /// <summary>Physical contacts for throws and pounce. Root triggers never report these.</summary>
    [DisallowMultipleComponent]
    public sealed class RigImpactContact : MonoBehaviour
    {
        private CatCombatant _actor;
        private CatPlayerCombat _combat;

        private bool _canPounce;
        internal void Bind(CatCombatant actor, CatPlayerCombat combat, bool canPounce)
        {
            _actor = actor;
            _combat = combat;
            _canPounce = canPounce;
        }

        private void OnCollisionEnter(Collision collision)
        {
            if (_actor != null && _actor.AwaitingThrowImpact && collision.contactCount > 0)
            {
                var speed = Mathf.Abs(Vector3.Dot(collision.relativeVelocity, collision.GetContact(0).normal));
                _actor.OnThrowImpact(collision.rigidbody, speed);
            }
            Report(collision);
        }

        private void OnCollisionStay(Collision collision) => Report(collision);

        private void Report(Collision collision)
        {
            if (!_canPounce || _combat == null || !_combat.AcceptsBodyImpact || collision.rigidbody == null ||
                collision.contactCount == 0) { return; }
            var point = collision.GetContact(0);
            if (Mathf.Abs(Vector3.Dot(collision.relativeVelocity, point.normal)) < _combat.MinPounceSpeed) { return; }
            _combat.OnBodyImpact(collision.rigidbody, point.point);
        }
    }
}
