using UnityEngine;

namespace PawArena.Gameplay.Characters.PhysicsFirst
{
    /// <summary>Disposable fixture sensor: observes real static/kinematic support contacts only.</summary>
    public sealed class R06LoadSupportProbe : MonoBehaviour
    {
        public bool Supported { get; private set; }
        public void BeginStep() { Supported = false; }
        private void OnCollisionEnter(Collision collision) { Observe(collision); }
        private void OnCollisionStay(Collision collision) { Observe(collision); }
        private void Observe(Collision collision)
        {
            if (collision.rigidbody != null && !collision.rigidbody.isKinematic) { return; }
            for (var i = 0; i < collision.contactCount; i++)
            { if (Vector3.Dot(collision.GetContact(i).normal, Vector3.up) > .5f) { Supported = true; } }
        }
    }
}
