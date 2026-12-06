#if UNITY_EDITOR
using System.Globalization;
using System.IO;
using UnityEngine;

namespace PawArena.Gameplay.Characters.PhysicsFirst
{
    /// <summary>Disposable diagnostic listener. Never changes collision response or body state.</summary>
    public sealed class R06ContactTrace : MonoBehaviour
    {
        private StreamWriter _writer;
        public int BodyIndex { get; private set; }
        public int Step { get; set; }
        public void Configure(StreamWriter writer, int bodyIndex) { _writer = writer; BodyIndex = bodyIndex; }
        private void OnCollisionEnter(Collision collision) { Record(collision); }
        private void OnCollisionStay(Collision collision) { Record(collision); }
        private void Record(Collision collision)
        {
            if (_writer == null) { return; }
            var other = collision.rigidbody == null ? null : collision.rigidbody.GetComponent<R06ContactTrace>();
            var depth = 0f;
            for (var i = 0; i < collision.contactCount; i++) { depth = Mathf.Max(depth, -collision.GetContact(i).separation); }
            _writer.WriteLine(Step + "," + BodyIndex + "," + name + "," + (other == null ? -1 : other.BodyIndex) + "," +
                (collision.rigidbody == null ? collision.collider.name : collision.rigidbody.name) + "," +
                collision.impulse.magnitude.ToString("R", CultureInfo.InvariantCulture) + "," +
                collision.relativeVelocity.magnitude.ToString("R", CultureInfo.InvariantCulture) + "," + depth.ToString("R", CultureInfo.InvariantCulture));
        }
    }
}
#endif
