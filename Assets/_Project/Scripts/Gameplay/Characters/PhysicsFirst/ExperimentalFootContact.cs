using UnityEngine;

namespace PawArena.Gameplay.Characters.PhysicsFirst
{
    /// <summary>Collects real foot contacts only; never applies forces or changes state machines.</summary>
    public sealed class ExperimentalFootContact : MonoBehaviour
    {
        [SerializeField] private CharacterSimulation _simulation;
        [SerializeField] private int _side;
        private void OnCollisionEnter(Collision collision) { Collect(collision); }
        private void OnCollisionStay(Collision collision) { Collect(collision); }
        private void Collect(Collision collision)
        {
            if (_simulation == null || !_simulation.isActiveAndEnabled || collision.collider.isTrigger ||
                collision.collider.transform.IsChildOf(_simulation.transform)) { return; }
            var point = Vector3.zero; var normal = Vector3.zero; var velocity = Vector3.zero; var count = 0;
            for (var i = 0; i < collision.contactCount; i++)
            {
                var contact = collision.GetContact(i);
                if (Vector3.Dot(contact.normal, Vector3.up) < .65f) { continue; }
                count++; point += contact.point; normal += contact.normal;
                velocity += collision.rigidbody != null ? collision.rigidbody.GetPointVelocity(contact.point) : Vector3.zero;
            }
            if (count > 0) { _simulation.RecordFootSupport(_side, point / count, normal.normalized, velocity / count); }
        }
#if UNITY_EDITOR
        public void Bind(CharacterSimulation simulation, int side) { _simulation = simulation; _side = side; }
#endif
    }
}
