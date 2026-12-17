using System;
using System.Collections.Generic;
using System.Linq;
using PawArena.Gameplay.Characters.PhysicsFirst;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace PawArena.Editor.PhysicsFirst
{
    /// <summary>Disposable PhysX reference. No character coordinator, pose writer, muscles or animation.</summary>
    public sealed class R06PurePhysicsFixture
    {
        public readonly GameObject Root;
        public readonly Rigidbody[] SemanticBodies = new Rigidbody[15];
        public readonly Collider[] SemanticColliders = new Collider[15];
        public readonly int[] Owners = Enumerable.Range(0, 15).ToArray();
        public readonly CharacterRigProfile Profile;
        public readonly Rigidbody[] Bodies;
        public readonly ConfigurableJoint[] Joints;
        public readonly Collider[] Colliders;

        public R06PurePhysicsFixture(CharacterRigProfile profile, Scene scene, string layout, int[] subset = null)
        {
            Profile = profile;
            Root = new GameObject("PurePhysX_" + layout);
            SceneManager.MoveGameObjectToScene(Root, scene);
            if (layout == "ShortLeg13" || layout == "Reduced11") { Owners[8] = 7; Owners[14] = 13; }
            if (layout == "Reduced11") { Owners[1] = 0; Owners[2] = 0; }
            var included = new HashSet<int>(subset ?? Enumerable.Range(0, 15));
            for (var i = 0; i < 15; i++)
            {
                if (!included.Contains(i) || Owners[i] != i) { continue; }
                var spec = profile.Bodies[i];
                var go = new GameObject(spec.Id); go.transform.SetParent(Root.transform, false);
                go.transform.localPosition = spec.Position;
                var body = go.AddComponent<Rigidbody>(); SemanticBodies[i] = body;
                body.mass = Enumerable.Range(0, 15).Where(k => included.Contains(k) && Owners[k] == i).Sum(k => profile.Bodies[k].Mass);
                body.interpolation = RigidbodyInterpolation.None;
                body.collisionDetectionMode = CollisionDetectionMode.ContinuousSpeculative;
                body.solverIterations = profile.SolverIterations; body.solverVelocityIterations = profile.SolverVelocityIterations;
                body.maxAngularVelocity = profile.MaxAngularVelocity; body.maxDepenetrationVelocity = profile.MaxDepenetrationVelocity;
                body.sleepThreshold = profile.SleepThreshold; body.linearDamping = .05f; body.angularDamping = .05f;
            }
            for (var i = 0; i < 15; i++)
            {
                if (!included.Contains(i)) { continue; }
                var spec = profile.Bodies[i]; var owner = Owners[i]; SemanticBodies[i] = SemanticBodies[owner];
                var shape = new GameObject(spec.Id + "_Collider"); shape.transform.SetParent(SemanticBodies[i].transform, false);
                shape.transform.localPosition = owner == i ? spec.Center : spec.Position + spec.Center - profile.Bodies[owner].Position;
                shape.transform.localRotation = spec.ColliderRotation;
                Collider collider;
                if (spec.Shape == "Sphere") { var c = shape.AddComponent<SphereCollider>(); c.radius = spec.Size.x * .5f; collider = c; }
                else if (spec.Shape == "Capsule") { var c = shape.AddComponent<CapsuleCollider>(); c.radius = spec.Size.x * .5f; c.height = spec.Size.y; collider = c; }
                else if (spec.Shape == "RoundedSole") { collider = R06PlayableBuilder.AddRoundedSole(shape, spec); }
                else { var c = shape.AddComponent<BoxCollider>(); c.size = spec.Size; collider = c; }
                collider.contactOffset = .002f; SemanticColliders[i] = collider;
            }
            Physics.SyncTransforms();
            var joints = new List<ConfigurableJoint>();
            for (var i = 1; i < 15; i++)
            {
                var spec = profile.Bodies[i];
                if (!included.Contains(i) || Owners[i] != i || !included.Contains(spec.Parent)) { continue; }
                var parent = SemanticBodies[spec.Parent];
                var j = SemanticBodies[i].gameObject.AddComponent<ConfigurableJoint>(); joints.Add(j);
                j.connectedBody = parent; j.autoConfigureConnectedAnchor = false;
                j.anchor = Vector3.zero; j.connectedAnchor = spec.Position - profile.Bodies[Owners[spec.Parent]].Position;
                j.axis = spec.Axis; j.secondaryAxis = spec.SecondaryAxis;
                j.xMotion = j.yMotion = j.zMotion = ConfigurableJointMotion.Locked;
                j.angularXMotion = ConfigurableJointMotion.Limited;
                j.angularYMotion = j.angularZMotion = spec.Hinge ? ConfigurableJointMotion.Locked : ConfigurableJointMotion.Limited;
                j.lowAngularXLimit = new SoftJointLimit { limit = -spec.Limits.y };
                j.highAngularXLimit = new SoftJointLimit { limit = -spec.Limits.x };
                j.angularYLimit = new SoftJointLimit { limit = spec.Limits.z };
                j.angularZLimit = new SoftJointLimit { limit = spec.Limits.w };
                j.rotationDriveMode = spec.Hinge ? RotationDriveMode.XYAndZ : RotationDriveMode.Slerp;
                j.xDrive = j.yDrive = j.zDrive = j.slerpDrive = j.angularXDrive = j.angularYZDrive = default;
                j.projectionMode = JointProjectionMode.None; j.enableCollision = false; j.enablePreprocessing = profile.JointPreprocessing;
            }
            Bodies = SemanticBodies.Where(b => b != null).Distinct().ToArray();
            Colliders = SemanticColliders.Where(c => c != null).ToArray(); Joints = joints.ToArray();
            ApplyExclusions();
        }

        /// <summary>Explicit setup/reset transaction only; never called to support the simulated body.</summary>
        public void Reset(Vector3 offset, Quaternion rotation)
        {
            foreach (var c in Colliders) { c.enabled = false; }
            for (var i = 0; i < 15; i++)
            {
                var b = SemanticBodies[i]; if (b == null || Owners[i] != i) { continue; }
                b.linearVelocity = Vector3.zero; b.angularVelocity = Vector3.zero;
                b.position = offset + rotation * Profile.Bodies[i].Position; b.rotation = rotation;
            }
            Physics.SyncTransforms();
            foreach (var c in Colliders) { c.enabled = true; }
            ApplyExclusions();
        }

        public void Fold(bool relaxed)
        {
            for (var i = 1; i < 15; i++)
            {
                var spec = Profile.Bodies[i]; var b = SemanticBodies[i]; var parent = SemanticBodies[spec.Parent];
                if (b == null || parent == null || Owners[i] != i) { continue; }
                var relative = Quaternion.identity;
                if (spec.Id.Contains("UpperArm")) { relative = Quaternion.AngleAxis(spec.Id.StartsWith("Left") ? 30 : -30, Vector3.forward); }
                if (!relaxed && (spec.Id.Contains("LowerArm") || spec.Id.Contains("LowerLeg"))) { relative = Quaternion.AngleAxis(70, spec.Axis); }
                b.position = parent.position + parent.rotation * (spec.Position - Profile.Bodies[Owners[spec.Parent]].Position);
                b.rotation = parent.rotation * relative;
            }
            Physics.SyncTransforms();
        }

        public bool ValidateExclusions()
        {
            for (var a = 0; a < Colliders.Length; a++)
            for (var b = a + 1; b < Colliders.Length; b++)
            {
                if (Physics.GetIgnoreCollision(Colliders[a], Colliders[b]) != Adjacent(Colliders[a], Colliders[b])) { return false; }
            }
            return true;
        }

        private bool Adjacent(Collider a, Collider b) => a.attachedRigidbody == b.attachedRigidbody ||
            Joints.Any(j => j.GetComponent<Rigidbody>() == a.attachedRigidbody && j.connectedBody == b.attachedRigidbody ||
                j.GetComponent<Rigidbody>() == b.attachedRigidbody && j.connectedBody == a.attachedRigidbody);

        private void ApplyExclusions()
        {
            for (var a = 0; a < Colliders.Length; a++)
            for (var b = a + 1; b < Colliders.Length; b++) { Physics.IgnoreCollision(Colliders[a], Colliders[b], Adjacent(Colliders[a], Colliders[b])); }
        }
    }
}
