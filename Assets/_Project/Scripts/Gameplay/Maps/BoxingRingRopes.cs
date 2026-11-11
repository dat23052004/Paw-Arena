using System;
using System.Collections.Generic;
using UnityEngine;

namespace PawArena.Gameplay.Maps
{
    /// <summary>Builds physical chains from the imported ring's eight strands, once per round instance.</summary>
    [DisallowMultipleComponent, RequireComponent(typeof(ArenaMapRuntime))]
    public sealed class BoxingRingRopes : MonoBehaviour
    {
        private const int SideCount = 4;
        private const int LevelsPerSide = 2;
        private const int LinksPerStrand = 6;
        private const int StrandCount = SideCount * LevelsPerSide;
        private const int LinkCount = StrandCount * LinksPerStrand;

        [Header("Imported Geometry")]
        [SerializeField] private Transform _geometry;
        [Header("Rope Physics")]
        [SerializeField, Min(.1f)] private float _linkMass = 1.2f;
        [SerializeField, Min(1)] private float _jointBreakForce = 2400f;
        [Header("Destruction")]
        [SerializeField, Min(1)] private float _segmentStrength = 84f;
        [SerializeField, Min(1)] private float _collisionBreakImpulse = 10f;
        [SerializeField, Min(1)] private float _collisionBreakSpeed = 7f;
        [SerializeField, Min(1)] private float _maximumHitImpulse = 12f;

        private ArenaMapRuntime _runtime;
        private readonly Rigidbody[] _bodies = new Rigidbody[LinkCount];
        private readonly bool[] _brokenStrands = new bool[StrandCount];
        private bool _prepared;

        private void Awake()
        {
            _runtime = GetComponent<ArenaMapRuntime>();
            if (!TryResolveGeometry(out var parts, out var anchors, out var error))
            {
                Debug.LogError($"Boxing Ring ropes cannot initialize: {error}", this);
                enabled = false;
                return;
            }

            var colliders = new CapsuleCollider[LinkCount];
            var links = new BoxingRingRopeLink[LinkCount];
            for (var i = 0; i < parts.Length; i++)
            {
                var part = parts[i];
                part.gameObject.isStatic = false;
                // Dynamic ropes are not walkable Ground for character grounding queries.
                part.gameObject.layer = 0;
                colliders[i] = part.GetComponent<CapsuleCollider>();
                var body = part.gameObject.AddComponent<Rigidbody>();
                body.isKinematic = true;
                // Intact arena ropes represent pre-tensioned cables, not hanging chains.
                // Restore gravity for the whole strand as soon as any connection breaks.
                body.useGravity = false;
                body.mass = _linkMass;
                body.linearDamping = .4f;
                body.angularDamping = 1.5f;
                body.interpolation = RigidbodyInterpolation.Interpolate;
                body.collisionDetectionMode = CollisionDetectionMode.ContinuousSpeculative;
                body.solverIterations = 20;
                body.solverVelocityIterations = 8;
                body.maxAngularVelocity = 15f;
                _bodies[i] = body;
                links[i] = part.gameObject.AddComponent<BoxingRingRopeLink>();
                links[i].Initialize(ReleaseStrandTension, i / LinksPerStrand, body, _segmentStrength, _collisionBreakImpulse,
                    _collisionBreakSpeed, _maximumHitImpulse);
            }

            // Ignore rope-to-rope contacts; retain contacts with actors, posts and the floor.
            for (var i = 0; i < colliders.Length; i++)
            {
                for (var j = 0; j < i; j++) { Physics.IgnoreCollision(colliders[i], colliders[j]); }
            }
            for (var strand = 0; strand < StrandCount; strand++)
            {
                BuildStrand(strand, parts, anchors, links);
            }
            _prepared = true;
        }

        private void OnEnable()
        {
            if (!_prepared) { return; }
            _runtime.RoundStarted += StartSimulation;
            if (_runtime.HasRoundStarted) { StartSimulation(); }
        }

        private void OnDisable()
        {
            if (_runtime != null) { _runtime.RoundStarted -= StartSimulation; }
            for (var i = 0; i < _bodies.Length; i++)
            {
                if (_bodies[i] != null) { _bodies[i].isKinematic = true; }
            }
        }

        private void StartSimulation()
        {
            for (var i = 0; i < _bodies.Length; i++)
            {
                _bodies[i].isKinematic = false;
                _bodies[i].WakeUp();
            }
        }

        internal void ReleaseStrandTension(int strand)
        {
            if (strand < 0 || strand >= StrandCount || _brokenStrands[strand]) { return; }
            _brokenStrands[strand] = true;
            var offset = strand * LinksPerStrand;
            for (var i = 0; i < LinksPerStrand; i++)
            {
                var body = _bodies[offset + i];
                body.useGravity = true;
                if (!body.isKinematic) { body.WakeUp(); }
            }
        }

        private void BuildStrand(int strand, Transform[] parts, Transform[] anchors, BoxingRingRopeLink[] links)
        {
            var offset = strand * LinksPerStrand;
            var joints = new ConfigurableJoint[LinksPerStrand + 1];
            var connection = anchors[strand * 2].position;
            Rigidbody previousBody = null;
            for (var i = 0; i < LinksPerStrand; i++)
            {
                var part = parts[offset + i];
                var endA = part.Find("End_A");
                var endB = part.Find("End_B");
                var start = (endA.position - connection).sqrMagnitude < (endB.position - connection).sqrMagnitude
                    ? endA : endB;
                var end = start == endA ? endB : endA;
                joints[i] = CreateJoint(_bodies[offset + i], start.position, previousBody, connection);
                previousBody = _bodies[offset + i];
                connection = end.position;
            }
            joints[LinksPerStrand] = CreateJoint(previousBody, connection, null, anchors[strand * 2 + 1].position);
            for (var i = 0; i < LinksPerStrand; i++) { links[offset + i].SetConnections(joints[i], joints[i + 1]); }
        }

        private ConfigurableJoint CreateJoint(Rigidbody body, Vector3 anchor, Rigidbody connectedBody, Vector3 connectedAnchor)
        {
            var joint = body.gameObject.AddComponent<ConfigurableJoint>();
            joint.autoConfigureConnectedAnchor = false;
            joint.connectedBody = connectedBody;
            joint.anchor = body.transform.InverseTransformPoint(anchor);
            joint.connectedAnchor = connectedBody != null
                ? connectedBody.transform.InverseTransformPoint(connectedAnchor) : connectedAnchor;
            // Keep the mesh endpoints coincident. Slack/spring limits opened visible gaps
            // between the six separate meshes, even before anyone touched the rope.
            joint.xMotion = joint.yMotion = joint.zMotion = ConfigurableJointMotion.Locked;
            joint.angularXMotion = joint.angularYMotion = joint.angularZMotion = ConfigurableJointMotion.Free;
            joint.projectionMode = JointProjectionMode.PositionAndRotation;
            joint.projectionDistance = .01f;
            joint.breakForce = _jointBreakForce;
            joint.breakTorque = Mathf.Infinity;
            joint.enableCollision = false;
            joint.enablePreprocessing = false;
            return joint;
        }

        // Name binding happens only during preparation, never in a physics/update callback.
        private bool TryResolveGeometry(out Transform[] parts, out Transform[] anchors, out string error)
        {
            parts = new Transform[LinkCount];
            anchors = new Transform[StrandCount * 2];
            error = string.Empty;
            if (_geometry == null || !_geometry.IsChildOf(transform))
            {
                error = "Imported geometry reference is missing or outside this map.";
                return false;
            }
            var named = new Dictionary<string, Transform>(StringComparer.Ordinal);
            foreach (var child in _geometry.GetComponentsInChildren<Transform>(true))
            {
                if (child.name.StartsWith("Rope_S", StringComparison.Ordinal)) { named.Add(child.name, child); }
            }
            for (var side = 1; side <= SideCount; side++)
            {
                for (var level = 1; level <= LevelsPerSide; level++)
                {
                    var strand = (side - 1) * LevelsPerSide + level - 1;
                    var prefix = $"Rope_S{side}_L{level}";
                    if (!named.TryGetValue(prefix + "_AnchorA", out anchors[strand * 2]) ||
                        !named.TryGetValue(prefix + "_AnchorB", out anchors[strand * 2 + 1]))
                    {
                        error = $"Missing anchors for {prefix}.";
                        return false;
                    }
                    for (var i = 0; i < LinksPerStrand; i++)
                    {
                        var name = $"{prefix}_Link_{i + 1:00}";
                        if (!named.TryGetValue(name, out var part) || part.Find("End_A") == null ||
                            part.Find("End_B") == null || !part.TryGetComponent<CapsuleCollider>(out _) ||
                            part.GetComponent<Rigidbody>() != null)
                        {
                            error = $"{name} must have two end markers, a capsule, and no pre-existing Rigidbody.";
                            return false;
                        }
                        parts[strand * LinksPerStrand + i] = part;
                    }
                }
            }
            return true;
        }
    }
}
