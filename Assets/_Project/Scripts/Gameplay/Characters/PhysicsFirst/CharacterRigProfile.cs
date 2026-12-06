using System;
using System.Collections.Generic;
using UnityEngine;

namespace PawArena.Gameplay.Characters.PhysicsFirst
{
    /// <summary>Immutable, versioned Balanced15 authoring data. Dimensions are metres, masses kg, limits degrees.</summary>
    [CreateAssetMenu(menuName = "Paw Arena/R06/Physics Rig Profile")]
    public sealed class CharacterRigProfile : ScriptableObject
    {
        [Serializable]
        public sealed class Body
        {
            [field: SerializeField] public string Id { get; private set; }
            [field: SerializeField] public string Bone { get; private set; }
            [field: SerializeField] public int Parent { get; private set; }
            [field: SerializeField] public Vector3 Position { get; private set; }
            [field: SerializeField] public float Mass { get; private set; }
            [field: SerializeField] public string Shape { get; private set; }
            [field: SerializeField] public Vector3 Center { get; private set; }
            [field: SerializeField] public Quaternion ColliderRotation { get; private set; }
            [field: SerializeField] public Vector3 Size { get; private set; }
            [field: SerializeField] public Vector3 Axis { get; private set; }
            [field: SerializeField] public Vector3 SecondaryAxis { get; private set; }
            [field: SerializeField] public Vector4 Limits { get; private set; }
            [field: SerializeField] public bool Hinge { get; private set; }
#if UNITY_EDITOR
            public Body(string id, string bone, int parent, Vector3 position, float mass, string shape,
                Vector3 center, Quaternion rotation, Vector3 size, Vector3 axis, Vector3 secondary, Vector4 limits, bool hinge)
            {
                Id = id; Bone = bone; Parent = parent; Position = position; Mass = mass; Shape = shape;
                Center = center; ColliderRotation = rotation; Size = size; Axis = axis; SecondaryAxis = secondary;
                Limits = limits; Hinge = hinge;
            }
#endif
        }

        [SerializeField] private string _version = "P02-fit01";
        [SerializeField] private string _provenance;
        [SerializeField] private Body[] _bodies = Array.Empty<Body>();
        [SerializeField, Min(1)] private int _solverIterations = 8;
        [SerializeField, Min(1)] private int _solverVelocityIterations = 2;
        [SerializeField] private bool _jointPreprocessing = true;
        [SerializeField, Min(.1f)] private float _maxAngularVelocity = 50;
        [SerializeField, Min(.1f)] private float _maxDepenetrationVelocity = 10;
        [SerializeField, Min(0)] private float _sleepThreshold = .005f;
        public string Version => _version;
        public string Provenance => _provenance;
        public IReadOnlyList<Body> Bodies => _bodies;
        public int SolverIterations => _solverIterations;
        public int SolverVelocityIterations => _solverVelocityIterations;
        public bool JointPreprocessing => _jointPreprocessing;
        public float MaxAngularVelocity => _maxAngularVelocity;
        public float MaxDepenetrationVelocity => _maxDepenetrationVelocity;
        public float SleepThreshold => _sleepThreshold;
        public string Fingerprint => Hash128.Compute(JsonUtility.ToJson(this)).ToString();

        /// <summary>Reject broken topology/data before constructing any physics body.</summary>
        public void Validate()
        {
            if (_bodies.Length != 15) { throw new InvalidOperationException("Balanced15 requires 15 bodies."); }
            var ids = new HashSet<string>();
            var mass = 0f;
            for (var i = 0; i < _bodies.Length; i++)
            {
                var b = _bodies[i];
                if (!ids.Add(b.Id) || b.Parent >= i || (i == 0 ? b.Parent != -1 : b.Parent < 0) ||
                    !float.IsFinite(b.Mass) || b.Mass <= 0 || !Finite(b.Position) || !Finite(b.Size) ||
                    Mathf.Min(b.Size.x, b.Size.y, b.Size.z) <= 0)
                { throw new InvalidOperationException("Invalid rig body: " + b.Id); }
                if (i > 0 && (Mathf.Abs(b.Axis.magnitude - 1) > .001f ||
                    Mathf.Abs(b.SecondaryAxis.magnitude - 1) > .001f || Mathf.Abs(Vector3.Dot(b.Axis, b.SecondaryAxis)) > .001f))
                { throw new InvalidOperationException("Nonorthogonal joint frame: " + b.Id); }
                if (b.Shape == "Capsule" && b.Size.y < b.Size.x)
                { throw new InvalidOperationException("Capsule shorter than its diameter: " + b.Id); }
                mass += b.Mass;
            }
            if (Mathf.Abs(mass - 12f) > .001f) { throw new InvalidOperationException("Expected 12 kg profile."); }
        }

        public static bool Finite(Vector3 v) => float.IsFinite(v.x) && float.IsFinite(v.y) && float.IsFinite(v.z);
#if UNITY_EDITOR
        public void SetSafetyAuthoring(float angularVelocity, float depenetrationVelocity, float sleepThreshold)
        {
            _maxAngularVelocity = angularVelocity; _maxDepenetrationVelocity = depenetrationVelocity; _sleepThreshold = sleepThreshold;
        }
        public void SetSolverAuthoring(int positionIterations, int velocityIterations, string version, bool preprocessing = true)
        {
            if (positionIterations < 1 || positionIterations > 64 || velocityIterations < 1 || velocityIterations > 32)
            { throw new ArgumentOutOfRangeException(nameof(positionIterations)); }
            _solverIterations = positionIterations; _solverVelocityIterations = velocityIterations; _version = version;
            _jointPreprocessing = preprocessing;
        }
        public void SetAuthoringData(Body[] bodies, string provenance)
        { _bodies = bodies; _provenance = provenance; Validate(); }
#endif
    }
}
