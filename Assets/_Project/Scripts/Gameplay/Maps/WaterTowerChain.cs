using PawArena.Gameplay.Match;
using UnityEngine;

namespace PawArena.Gameplay.Maps
{
    /// <summary>A short joint chain with gravity and world collisions, not a cosmetic distance line.</summary>
    public sealed class WaterTowerChain : MonoBehaviour
    {
        private LocalMatchActor _first, _second;
        private Rigidbody[] _links;
        private Transform[] _visuals;
        private ConfigurableJoint[] _joints;
        private Mesh _mesh;
        private Vector3 _anchor;
        private bool _released;
        /// <summary>Builds bounded physical links between existing character rigidbodies.</summary>
        public void Initialize(LocalMatchActor first, LocalMatchActor second, float length, int count, float mass, float height, Material material)
        {
            _first = first;
            _second = second;
            _anchor = Vector3.up * height;
            if (first.Motor == null || second.Motor == null) { return; }
            count = Mathf.Clamp(count, 6, 20);
            var spacing = Mathf.Max(1, length) / (count + 1);
            _mesh = BuildLinkMesh(spacing);
            _links = new Rigidbody[count];
            _visuals = new Transform[count];
            _joints = new ConfigurableJoint[count + 1];
            var colliders = new SphereCollider[count];
            var firstPelvis = first.Motor.PhysicalActor.Pelvis;
            var secondPelvis = second.Motor.PhysicalActor.Pelvis;
            var a = first.Transform.TransformPoint(_anchor);
            var b = second.Transform.TransformPoint(_anchor);
            for (var i = 0; i < count; i++)
            {
                var link = new GameObject("Link_" + i);
                link.transform.SetParent(transform, false);
                link.transform.position = Vector3.Lerp(a, b, (i + 1f) / (count + 1));
                var body = link.AddComponent<Rigidbody>();
                body.mass = Mathf.Max(.01f, mass);
                body.linearDamping = .4f;
                body.angularDamping = 1;
                body.interpolation = RigidbodyInterpolation.Interpolate;
                body.collisionDetectionMode = CollisionDetectionMode.ContinuousSpeculative;
                body.solverIterations = 20;
                body.solverVelocityIterations = 8;
                colliders[i] = link.AddComponent<SphereCollider>();
                colliders[i].radius = .065f;
                _links[i] = body;
                var visual = new GameObject("SteelLink");
                visual.transform.SetParent(link.transform, false);
                visual.AddComponent<MeshFilter>().sharedMesh = _mesh;
                visual.AddComponent<MeshRenderer>().sharedMaterial = material;
                _visuals[i] = visual.transform;
                _joints[i] = Connect(body, i == 0 ? firstPelvis : _links[i - 1],
                    i == 0 ? Quaternion.Inverse(firstPelvis.rotation) * (a - firstPelvis.position) : Vector3.zero, spacing);
            }
            _joints[count] = Connect(_links[count - 1], secondPelvis,
                Quaternion.Inverse(secondPelvis.rotation) * (b - secondPelvis.position), spacing);
            // The chain collides with architecture, but cannot snag inside its owners or itself.
            var actorColliders = new System.Collections.Generic.List<Collider>(32);
            first.Instance.GetComponentsInChildren(false, actorColliders);
            var other = second.Instance.GetComponentsInChildren<Collider>();
            actorColliders.AddRange(other);
            for (var i = 0; i < count; i++)
            {
                for (var j = 0; j < i; j++) { Physics.IgnoreCollision(colliders[i], colliders[j]); }
                for (var j = 0; j < actorColliders.Count; j++) { Physics.IgnoreCollision(colliders[i], actorColliders[j]); }
            }
        }
        /// <summary>Checks ownership without relying on current teleported positions.</summary>
        public bool Contains(string playerId) => _first?.PlayerId == playerId || _second?.PlayerId == playerId;
        /// <summary>Disconnects synchronously before any character can be teleported.</summary>
        public void Release()
        {
            if (_released) { return; }
            _released = true;
            if (_joints == null) { return; }
            for (var i = 0; i < _joints.Length; i++)
            {
                if (_joints[i] == null) { continue; }
                _joints[i].xMotion = _joints[i].yMotion = _joints[i].zMotion = ConfigurableJointMotion.Free;
                _joints[i].connectedBody = null;
                Destroy(_joints[i]);
            }
            gameObject.SetActive(false);
        }
        private void OnDisable() => Release();
        private void OnDestroy() { Release(); if (_mesh != null) { Destroy(_mesh); } }
        private void LateUpdate()
        {
            if (_released || _links == null || _second.Transform == null) { return; }
            for (var i = 0; i < _links.Length; i++)
            {
                var end = i + 1 < _links.Length ? _links[i + 1].position : _joints[^1].connectedBody.transform.TransformPoint(_joints[^1].connectedAnchor);
                var direction = end - _links[i].position;
                if (direction.sqrMagnitude > .0001f)
                {
                    _visuals[i].rotation = Quaternion.LookRotation(direction) * Quaternion.Euler(0, 0, i % 2 * 90);
                }
            }
        }
        private static ConfigurableJoint Connect(Rigidbody body, Rigidbody connected, Vector3 anchor, float distance)
        {
            var joint = body.gameObject.AddComponent<ConfigurableJoint>();
            joint.autoConfigureConnectedAnchor = false;
            joint.connectedBody = connected;
            joint.anchor = Vector3.zero;
            joint.connectedAnchor = anchor;
            joint.xMotion = joint.yMotion = joint.zMotion = ConfigurableJointMotion.Limited;
            joint.angularXMotion = joint.angularYMotion = joint.angularZMotion = ConfigurableJointMotion.Free;
            joint.linearLimit = new SoftJointLimit { limit = distance, contactDistance = .01f };
            joint.breakForce = joint.breakTorque = float.PositiveInfinity;
            joint.enableCollision = false;
            joint.projectionMode = JointProjectionMode.PositionAndRotation;
            joint.projectionDistance = .03f;
            return joint;
        }
        private static Mesh BuildLinkMesh(float spacing)
        {
            const int around = 12, tube = 5;
            var vertices = new Vector3[around * tube];
            var triangles = new int[around * tube * 6];
            for (var i = 0; i < around; i++)
            {
                var angle = i * Mathf.PI * 2 / around;
                var center = new Vector3(Mathf.Cos(angle) * .09f, 0, Mathf.Sin(angle) * spacing * .62f);
                var outward = new Vector3(Mathf.Cos(angle), 0, Mathf.Sin(angle));
                for (var j = 0; j < tube; j++)
                {
                    var theta = j * Mathf.PI * 2 / tube;
                    var index = i * tube + j;
                    vertices[index] = center + .025f * (outward * Mathf.Cos(theta) + Vector3.up * Mathf.Sin(theta));
                    var next = i * tube + (j + 1) % tube;
                    var row = ((i + 1) % around) * tube + j;
                    var diagonal = ((i + 1) % around) * tube + (j + 1) % tube;
                    var t = index * 6;
                    triangles[t] = index; triangles[t + 1] = row; triangles[t + 2] = next;
                    triangles[t + 3] = next; triangles[t + 4] = row; triangles[t + 5] = diagonal;
                }
            }
            var mesh = new Mesh { name = "DuoChainLink", vertices = vertices, triangles = triangles };
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            return mesh;
        }
    }
}
