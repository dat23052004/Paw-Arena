using UnityEngine;

namespace PawArena.Gameplay.Characters.PhysicsFirst
{
    /// <summary>Data-only actual hand contact collector. Joint creation and hit acceptance occur at coordinator boundary.</summary>
    public sealed class ExperimentalHandContact : MonoBehaviour
    {
        [SerializeField] private CharacterSimulation _owner;
        [SerializeField] private int _side;
        private void OnCollisionEnter(Collision collision) { Record(collision); }
        private void OnCollisionStay(Collision collision) { Record(collision); }
        private void Record(Collision collision)
        {
            if (_owner == null || collision.contactCount == 0) { return; }
            var body = collision.rigidbody;
            var otherActor = body != null ? body.GetComponentInParent<CharacterSimulation>() : null;
            if (otherActor == _owner) { return; }
            var grabbable = body != null ? body.GetComponentInParent<PhysicalGrabbable>() : null;
            _owner.RecordHandContact(_side, collision, otherActor, grabbable);
        }
#if UNITY_EDITOR
        public void Bind(CharacterSimulation owner, int side) { _owner = owner; _side = side; }
#endif
    }
}
