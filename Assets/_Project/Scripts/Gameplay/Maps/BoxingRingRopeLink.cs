using PawArena.Gameplay.Combat;
using UnityEngine;

namespace PawArena.Gameplay.Maps
{
    /// <summary>A rope segment which can lose both connections and fall as bounded debris.</summary>
    [DisallowMultipleComponent]
    public sealed class BoxingRingRopeLink : MonoBehaviour, ICombatImpactReceiver
    {
        private System.Action<int> _releaseTension;
        private int _strandIndex;
        private Rigidbody _body;
        private ConfigurableJoint _incoming;
        private ConfigurableJoint _outgoing;
        private float _remainingStrength;
        private float _collisionBreakImpulse;
        private float _collisionBreakSpeed;
        private float _maximumHitImpulse;
        private bool _detached;

        private void OnCollisionEnter(Collision collision)
        {
            if (_body == null || _body.isKinematic || _detached || collision.rigidbody == null ||
                collision.rigidbody.TryGetComponent<BoxingRingRopeLink>(out _)) { return; }
            // Resting against a post/floor, or a small nudge, must not count as a destructive hit.
            if (collision.relativeVelocity.sqrMagnitude >= _collisionBreakSpeed * _collisionBreakSpeed &&
                collision.impulse.sqrMagnitude >= _collisionBreakImpulse * _collisionBreakImpulse)
            {
                Detach();
            }
        }

        private void OnJointBreak(float breakForce)
        {
            // Native force-based breaks must release tension too, not only combat damage.
            _releaseTension?.Invoke(_strandIndex);
        }

        internal void Initialize(System.Action<int> releaseTension, int strandIndex, Rigidbody body, float strength, float collisionImpulse,
            float collisionSpeed, float maximumHitImpulse)
        {
            _releaseTension = releaseTension;
            _strandIndex = strandIndex;
            _body = body;
            _remainingStrength = strength;
            _collisionBreakImpulse = collisionImpulse;
            _collisionBreakSpeed = collisionSpeed;
            _maximumHitImpulse = maximumHitImpulse;
        }

        internal void SetConnections(ConfigurableJoint incoming, ConfigurableJoint outgoing)
        {
            _incoming = incoming;
            _outgoing = outgoing;
        }

        /// <summary>Pushes the rope immediately; repeated hits sever this segment's two joints.</summary>
        public void ApplyImpact(Vector3 worldPoint, Vector3 impulse, float damage)
        {
            if (_body == null || _body.isKinematic || !isActiveAndEnabled) { return; }
            if (!float.IsFinite(impulse.sqrMagnitude) || !float.IsFinite(damage)) { return; }
            _remainingStrength -= Mathf.Max(0, damage);
            if (_remainingStrength <= 0) { Detach(); }
            _body.AddForceAtPosition(Vector3.ClampMagnitude(impulse, _maximumHitImpulse), worldPoint, ForceMode.Impulse);
        }

        private void Detach()
        {
            if (_detached) { return; }
            _detached = true;
            _releaseTension?.Invoke(_strandIndex);
            Release(_incoming);
            Release(_outgoing);
            _incoming = null;
            _outgoing = null;
            _body.WakeUp();
        }

        private static void Release(ConfigurableJoint joint)
        {
            if (joint == null) { return; }
            // Destroy is deferred; release constraints now so this hit can throw the segment.
            joint.xMotion = joint.yMotion = joint.zMotion = ConfigurableJointMotion.Free;
            joint.angularXMotion = joint.angularYMotion = joint.angularZMotion = ConfigurableJointMotion.Free;
            Destroy(joint);
        }
    }
}
