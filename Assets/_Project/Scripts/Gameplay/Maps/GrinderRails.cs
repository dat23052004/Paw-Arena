using UnityEngine;

namespace PawArena.Gameplay.Maps
{
    /// <summary>Replaces the merged, already-bent rail with taut breakable strands around the pit.</summary>
    [DisallowMultipleComponent, RequireComponent(typeof(ArenaMapRuntime))]
    public sealed class GrinderRails : MonoBehaviour
    {
        private const int SideCount = 4;
        [Header("Authored pit rail coordinates")]
        [SerializeField] private float _halfWidth = 3.8f;
        [SerializeField] private float _height = .68f;
        [SerializeField, Min(.01f)] private float _radius = .065f;
        [SerializeField, Range(2, 8)] private int _linksPerSide = 4;
        [Header("Same impact contract as Boxing Ring")]
        [SerializeField, Min(1)] private float _segmentStrength = 84f;
        [SerializeField, Min(1)] private float _jointBreakForce = 2400f;
        [SerializeField, Min(.1f)] private float _linkMass = 1.2f;
        private ArenaMapRuntime _map;
        private Rigidbody[] _bodies;
        private readonly bool[] _broken = new bool[SideCount];

        private void Awake()
        {
            _map = GetComponent<ArenaMapRuntime>();
            Transform source = null;
            Collider posts = null;
            foreach (var node in _map.Geometry.GetComponentsInChildren<Transform>())
            {
                if (node.name == "GuardRail_Fixed") { source = node; }
                if (node.name == "GuardPosts_Fixed") { posts = node.GetComponent<Collider>(); }
            }
            if (source == null || !source.TryGetComponent<Renderer>(out var renderer))
            {
                Debug.LogError("Grinder rails require the imported GuardRail_Fixed mesh.", this);
                enabled = false;
                return;
            }
            _linksPerSide = Mathf.Clamp(_linksPerSide, 2, 8);
            _bodies = new Rigidbody[SideCount * _linksPerSide];
            var colliders = new CapsuleCollider[_bodies.Length];
            var corners = new[] { new Vector3(-_halfWidth, _height, -_halfWidth),
                new Vector3(_halfWidth, _height, -_halfWidth), new Vector3(_halfWidth, _height, _halfWidth),
                new Vector3(-_halfWidth, _height, _halfWidth) };
            System.Action<int> release = ReleaseTension;
            for (var side = 0; side < SideCount; side++)
            {
                var a = source.TransformPoint(corners[side]);
                var b = source.TransformPoint(corners[(side + 1) % SideCount]);
                var length = Vector3.Distance(a, b) / _linksPerSide;
                var joints = new ConfigurableJoint[_linksPerSide + 1];
                var links = new BoxingRingRopeLink[_linksPerSide];
                Rigidbody previous = null;
                for (var i = 0; i < _linksPerSide; i++)
                {
                    var index = side * _linksPerSide + i;
                    var start = Vector3.Lerp(a, b, (float)i / _linksPerSide);
                    var end = Vector3.Lerp(a, b, (i + 1f) / _linksPerSide);
                    var part = new GameObject($"GrinderRail_S{side + 1}_Link_{i + 1}");
                    part.transform.SetParent(transform, false);
                    part.transform.SetPositionAndRotation((start + end) * .5f, Quaternion.FromToRotation(Vector3.up, b - a));
                    var visual = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
                    visual.name = "RailMesh";
                    visual.transform.SetParent(part.transform, false);
                    visual.transform.localScale = new Vector3(_radius * 2, (length + .02f) * .5f, _radius * 2);
                    var primitiveCollider = visual.GetComponent<Collider>();
                    primitiveCollider.enabled = false;
                    Destroy(primitiveCollider);
                    visual.GetComponent<Renderer>().sharedMaterial = renderer.sharedMaterial;
                    var capsule = part.AddComponent<CapsuleCollider>();
                    capsule.radius = _radius;
                    capsule.height = length;
                    colliders[index] = capsule;
                    if (posts != null) { Physics.IgnoreCollision(capsule, posts); }
                    var body = part.AddComponent<Rigidbody>();
                    body.isKinematic = true;
                    body.useGravity = false;
                    body.mass = _linkMass;
                    body.linearDamping = .4f;
                    body.angularDamping = 1.5f;
                    body.interpolation = RigidbodyInterpolation.Interpolate;
                    body.collisionDetectionMode = CollisionDetectionMode.ContinuousSpeculative;
                    body.solverIterations = 20;
                    body.solverVelocityIterations = 8;
                    _bodies[index] = body;
                    links[i] = part.AddComponent<BoxingRingRopeLink>();
                    links[i].Initialize(release, side, body, _segmentStrength, 10, 7, 12);
                    joints[i] = Connect(body, previous, start);
                    previous = body;
                }
                joints[_linksPerSide] = Connect(previous, null, b);
                for (var i = 0; i < links.Length; i++) { links[i].SetConnections(joints[i], joints[i + 1]); }
            }
            for (var i = 0; i < colliders.Length; i++)
            {
                for (var j = 0; j < i; j++) { Physics.IgnoreCollision(colliders[i], colliders[j]); }
            }
            // Disable both the old visible rail AND its collider; there is no invisible fixed barrier left.
            source.gameObject.SetActive(false);
        }
        private void OnEnable()
        {
            _map.RoundStarted += Begin;
            _map.RoundEnded += Freeze;
        }
        private void OnDisable()
        {
            if (_map != null) { _map.RoundStarted -= Begin; _map.RoundEnded -= Freeze; }
            Freeze();
        }
        private void Begin()
        {
            if (_bodies == null) { return; }
            foreach (var body in _bodies) { body.isKinematic = false; body.WakeUp(); }
        }
        private void Freeze()
        {
            if (_bodies == null) { return; }
            foreach (var body in _bodies) { if (body != null) { body.isKinematic = true; } }
        }
        private void ReleaseTension(int side)
        {
            if (_broken[side]) { return; }
            _broken[side] = true;
            for (var i = 0; i < _linksPerSide; i++)
            {
                var body = _bodies[side * _linksPerSide + i];
                body.useGravity = true;
                if (!body.isKinematic) { body.WakeUp(); }
            }
        }
        private ConfigurableJoint Connect(Rigidbody body, Rigidbody previous, Vector3 position)
        {
            var joint = body.gameObject.AddComponent<ConfigurableJoint>();
            joint.autoConfigureConnectedAnchor = false;
            joint.connectedBody = previous;
            joint.anchor = body.transform.InverseTransformPoint(position);
            joint.connectedAnchor = previous != null ? previous.transform.InverseTransformPoint(position) : position;
            joint.xMotion = joint.yMotion = joint.zMotion = ConfigurableJointMotion.Locked;
            joint.angularXMotion = joint.angularYMotion = joint.angularZMotion = ConfigurableJointMotion.Free;
            joint.projectionMode = JointProjectionMode.PositionAndRotation;
            joint.projectionDistance = .01f;
            joint.breakForce = _jointBreakForce;
            joint.breakTorque = float.PositiveInfinity;
            joint.enableCollision = false;
            joint.enablePreprocessing = false;
            return joint;
        }
    }
}
