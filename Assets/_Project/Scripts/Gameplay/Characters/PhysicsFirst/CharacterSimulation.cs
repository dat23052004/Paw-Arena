using System;
using UnityEngine;

namespace PawArena.Gameplay.Characters.PhysicsFirst
{
    /// <summary>Sole physics writer. P02 implements passive lifecycle and bounded external impulse requests only.</summary>
    [DisallowMultipleComponent]
    public sealed partial class CharacterSimulation : MonoBehaviour, IActorRig
    {
        public Rigidbody OwnerBody { get; internal set; }
        public const string RuntimeRevision = "Playable-Main-19";
        [SerializeField] private CharacterRigProfile _profile;
        [SerializeField] private string _generatedFingerprint;
        [SerializeField] private Rigidbody[] _bodies = Array.Empty<Rigidbody>();
        [SerializeField] private Collider[] _colliders = Array.Empty<Collider>();
        [SerializeField] private ConfigurableJoint[] _joints = Array.Empty<ConfigurableJoint>();
        private Vector3 _spawnPosition;
        private Quaternion _spawnRotation;
        private bool _initialized;
        private Rigidbody[] _jointChildren;
        private int _pendingBody = -1;
        private Vector3 _pendingImpulse;
        public CharacterRigProfile Profile => _profile;
        public int BodyCount => _bodies.Length;
        public int JointCount => _joints.Length;
        public uint Generation { get; private set; }
        public ulong PhysicsTick { get; private set; }
        public float AnchorError { get; private set; }
        public bool PhysicsFaulted { get; private set; }
        public float FaultAnchorError { get; private set; }
        public Vector3 PelvisPosition => _bodies[0].position;

        private void Awake()
        {
            if (_profile == null || _profile.Fingerprint != _generatedFingerprint || _bodies.Length != 15 || _joints.Length != 14)
            { Debug.LogError("R06 rig is missing or stale. Rebuild from its profile.", this); enabled = false; return; }
            try { _profile.Validate(); ResolveSemanticBindings(); }
            catch (Exception error)
            { Debug.LogError("Invalid R06 physical bindings: " + error.Message, this); enabled = false; return; }
            // These Rigidbody/Collider API settings are not all serialized in Unity prefabs.
            // Reapply on the live instance; authoring-time assignments alone are insufficient.
            for (var i = 0; i < _bodies.Length; i++)
            {
                _bodies[i].solverIterations = _profile.SolverIterations;
                _bodies[i].solverVelocityIterations = _profile.SolverVelocityIterations;
                _bodies[i].maxAngularVelocity = _profile.MaxAngularVelocity;
                _bodies[i].maxDepenetrationVelocity = _profile.MaxDepenetrationVelocity;
                _bodies[i].sleepThreshold = _profile.SleepThreshold;
                _colliders[i].contactOffset = .002f;
            }
            _spawnPosition = transform.position; _spawnRotation = transform.rotation;
            _initialized = true;
            InitializeExperimentalMotion();
        }

        private void OnEnable()
        { if (_initialized) { ResetPhysicalState(_spawnPosition, _spawnRotation); } }

        private void FixedUpdate()
        {
            PhysicsTick++;
            AnchorError = MeasureAnchorError();
            if (!PhysicsFaulted && _motionProfile != null && _motionProfile.StructuralAbortDistance > 0 &&
                (!float.IsFinite(AnchorError) || AnchorError > _motionProfile.StructuralAbortDistance))
            {
                PhysicsFaulted = true; FaultAnchorError = AnchorError;
                // Stop the failed interaction, including incoming grips. Bodies stay dynamic;
                // only an explicit lifecycle reset clears the fault. This is not acceptance.
                ClearArms(); SetMotionActive(false); _interruption.RequestKnockout();
                _pendingBody = -1; _pendingImpulse = Vector3.zero;
            }
            StepExperimentalMotion(Time.fixedDeltaTime);
            if (_pendingBody >= 0)
            {
                _bodies[_pendingBody].AddForce(_pendingImpulse, ForceMode.Impulse);
                _pendingBody = -1; _pendingImpulse = Vector3.zero;
            }
        }

        private void OnDisable()
        {
            if (!_initialized) { return; }
            ClearExperimentalMotion();
            _pendingBody = -1; _pendingImpulse = Vector3.zero;
            SetCollisionExclusions(false);
            for (var i = 0; i < _bodies.Length; i++)
            { _colliders[i].enabled = false; _bodies[i].isKinematic = true; }
        }

        /// <summary>Exclusive lifecycle transaction; never used to correct ordinary simulation errors.</summary>
        public void ResetPhysicalState(Vector3 position, Quaternion rotation)
        {
            if (!_initialized) { throw new InvalidOperationException("Rig is not initialized."); }
            var rotationLength = Quaternion.Dot(rotation, rotation);
            if (!CharacterRigProfile.Finite(position) || !float.IsFinite(rotationLength) || rotationLength < .5f)
            { throw new ArgumentException("Invalid lifecycle pose."); }
            rotation = Quaternion.Normalize(rotation);
            PhysicsFaulted = false; FaultAnchorError = 0;
            ClearArms();
            _pendingBody = -1; _pendingImpulse = Vector3.zero;
            SetCollisionExclusions(false);
            for (var i = 0; i < _bodies.Length; i++)
            {
                _colliders[i].enabled = false;
                if (!_bodies[i].isKinematic)
                { _bodies[i].linearVelocity = Vector3.zero; _bodies[i].angularVelocity = Vector3.zero; }
                _bodies[i].isKinematic = true;
                var p = position + rotation * _profile.Bodies[i].Position;
                _bodies[i].transform.SetPositionAndRotation(p, rotation);
                _bodies[i].position = p; _bodies[i].rotation = rotation;
            }
            foreach (var joint in _joints)
            {
                joint.targetRotation = Quaternion.identity; joint.targetAngularVelocity = Vector3.zero;
                joint.slerpDrive = joint.angularXDrive = joint.angularYZDrive = default;
            }
            Physics.SyncTransforms();
            for (var i = 0; i < _bodies.Length; i++)
            {
                _bodies[i].isKinematic = false;
                _bodies[i].linearVelocity = Vector3.zero; _bodies[i].angularVelocity = Vector3.zero;
                _colliders[i].enabled = true; _bodies[i].WakeUp();
            }
            SetCollisionExclusions(true);
            _spawnPosition = position; _spawnRotation = rotation;
            Generation++; AnchorError = MeasureAnchorError();
            ResetExperimentalMotion();
        }

        /// <summary>One pending external impulse, capped to the P02 10 N.s validation envelope.</summary>
        public bool RequestImpulse(int body, Vector3 impulse)
        {
            if (!_initialized || !isActiveAndEnabled || body < 0 || body >= _bodies.Length ||
                !CharacterRigProfile.Finite(impulse) || impulse.magnitude > 10.001f || _pendingBody >= 0) { return false; }
            _pendingBody = body; _pendingImpulse = impulse;
            _motion?.YieldToImpact();
            return true;
        }

        /// <summary>Read-only positional constraint diagnostic.</summary>
        public float MeasureAnchorError()
        {
            if (_jointChildren == null || _jointChildren.Length != _joints.Length)
            {
                _jointChildren = new Rigidbody[_joints.Length];
                for (var i = 0; i < _joints.Length; i++) { _jointChildren[i] = _joints[i].GetComponent<Rigidbody>(); }
            }
            var error = 0f;
            for (var i = 0; i < _joints.Length; i++)
            {
                var joint = _joints[i]; var child = _jointChildren[i];
                error = Mathf.Max(error, Vector3.Distance(child.position + child.rotation * joint.anchor,
                    joint.connectedBody.position + joint.connectedBody.rotation * joint.connectedAnchor));
            }
            return error;
        }

        // Serialized component arrays are references, not semantic body order. Resolve and audit once.
        private void ResolveSemanticBindings()
        {
            _ = new MotionAnatomy(_profile);
            if (_bodies.Length != 15 || _colliders.Length != 15 || _joints.Length != 14 ||
                GetComponentsInChildren<Rigidbody>(true).Length != 15 || GetComponentsInChildren<Collider>(true).Length != 15 ||
                GetComponentsInChildren<Joint>(true).Length != 14)
            { throw new InvalidOperationException("Balanced15 bindings require exactly 15 bodies/colliders and 14 structural joints."); }
            var bodies = new Rigidbody[15]; var colliders = new Collider[15]; var joints = new ConfigurableJoint[14];
            for (var i = 0; i < bodies.Length; i++)
            {
                var id = _profile.Bodies[i].Id;
                foreach (var body in _bodies)
                {
                    if (body == null || body.name != id) { continue; }
                    if (bodies[i] != null) { throw new InvalidOperationException("Duplicate physical body ID: " + id); }
                    bodies[i] = body;
                }
                if (bodies[i] == null || !bodies[i].transform.IsChildOf(transform) ||
                    Vector3.Distance(bodies[i].transform.lossyScale, Vector3.one) > .0001f)
                { throw new InvalidOperationException("Missing, external or non-unit-scale body: " + id); }
                foreach (var collider in _colliders)
                {
                    if (collider == null || collider.attachedRigidbody != bodies[i]) { continue; }
                    if (colliders[i] != null) { throw new InvalidOperationException("Duplicate collider binding: " + id); }
                    colliders[i] = collider;
                }
                if (colliders[i] == null) { throw new InvalidOperationException("Missing collider binding: " + id); }
                if (i == 0) { continue; }
                foreach (var joint in _joints)
                {
                    if (joint == null || joint.GetComponent<Rigidbody>() != bodies[i]) { continue; }
                    if (joints[i - 1] != null) { throw new InvalidOperationException("Duplicate structural joint: " + id); }
                    joints[i - 1] = joint;
                }
                if (joints[i - 1] == null || joints[i - 1].connectedBody != bodies[_profile.Bodies[i].Parent])
                { throw new InvalidOperationException("Incorrect physical parent chain: " + id); }
            }
            _bodies = bodies; _colliders = colliders; _joints = joints; _jointChildren = null;
        }

        private void SetCollisionExclusions(bool ignore)
        {
            for (var i = 1; i < _bodies.Length; i++)
            {
                var parent = _profile.Bodies[i].Parent;
                if (_colliders[i] != null && _colliders[parent] != null)
                { Physics.IgnoreCollision(_colliders[i], _colliders[parent], ignore); }
            }
        }

#if UNITY_EDITOR
        /// <summary>Test harness only: local PhysicsScene manual stepping does not invoke FixedUpdate.</summary>
        public void StepIsolatedTest() { FixedUpdate(); }
        public void SetEditorBindings(CharacterRigProfile profile, Rigidbody[] bodies, Collider[] colliders, ConfigurableJoint[] joints)
        { _profile = profile; _generatedFingerprint = profile.Fingerprint; _bodies = bodies; _colliders = colliders; _joints = joints; _jointChildren = null; }
        public void ValidateEditorBindings() { _profile.Validate(); ResolveSemanticBindings(); }
#endif
    }
}
