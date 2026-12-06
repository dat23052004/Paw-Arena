using System.Linq;
using NUnit.Framework;
using PawArena.Gameplay.Characters.PhysicsFirst;
using UnityEditor;
using UnityEngine;

namespace PawArena.Editor.PhysicsFirst.Tests
{
    public sealed class PassiveRigTests
    {
        private GameObject _root;
        [SetUp] public void SetUp() { _root = PrefabUtility.LoadPrefabContents(R06PhysicsRigBuilder.PrefabPath); }
        [TearDown] public void TearDown() { if (_root != null) { PrefabUtility.UnloadPrefabContents(_root); } }

        [Test] public void GeneratedRig_UsesDynamicBalanced15Tree()
        {
            var bodies = _root.GetComponentsInChildren<Rigidbody>();
            var joints = _root.GetComponentsInChildren<ConfigurableJoint>();
            Assert.That(bodies.Length, Is.EqualTo(15)); Assert.That(joints.Length, Is.EqualTo(14));
            Assert.That(bodies.All(b => !b.isKinematic && b.useGravity && b.constraints == RigidbodyConstraints.None), Is.True);
            Assert.That(joints.All(j => j.connectedBody != null && j.connectedBody != j.GetComponent<Rigidbody>()), Is.True);
            Assert.That(bodies.Sum(b => b.mass), Is.EqualTo(12).Within(.001f));
            Assert.That(bodies.Select(b => b.transform.parent).Distinct().Count(), Is.EqualTo(1));
        }

        [Test] public void TemporaryContactDiagnostic_CanAttachOutsideEditorAssembly()
        {
            var fixture = new GameObject("ContactTraceRegression");
            try
            {
                var listener = fixture.AddComponent<R06ContactTrace>();
                Assert.That(listener, Is.Not.Null, "Unity rejects MonoBehaviour listeners compiled in an Editor-only assembly.");
                Assert.That(listener.GetType().Assembly, Is.EqualTo(typeof(CharacterSimulation).Assembly));
            }
            finally { Object.DestroyImmediate(fixture); }
        }

        [Test] public void SerializedBindings_ShuffledArraysResolveByBodyIdentity()
        {
            var sim = _root.GetComponent<CharacterSimulation>();
            sim.SetEditorBindings(sim.Profile, _root.GetComponentsInChildren<Rigidbody>().Reverse().ToArray(),
                _root.GetComponentsInChildren<Collider>().Reverse().ToArray(), _root.GetComponentsInChildren<ConfigurableJoint>().Reverse().ToArray());
            // The diagnostic must use the joint's actual body even before canonicalization.
            Assert.That(sim.MeasureAnchorError(), Is.LessThan(.0001f));
            sim.ValidateEditorBindings();
            for (var i = 0; i < 15; i++)
            { Assert.That(Vector3.Distance(sim.GetPhysicalBodyPose(i).position, sim.Profile.Bodies[i].Position), Is.LessThan(.0001f), sim.Profile.Bodies[i].Id); }
        }

        [Test] public void SerializedBindings_RejectWrongLimbParent()
        {
            var sim = _root.GetComponent<CharacterSimulation>();
            var bodies = _root.GetComponentsInChildren<Rigidbody>();
            bodies.Single(b => b.name == "LeftHand").GetComponent<ConfigurableJoint>().connectedBody = bodies.Single(b => b.name == "RightLowerArm");
            Assert.Throws<System.InvalidOperationException>(sim.ValidateEditorBindings);
        }

        [Test] public void SerializedBindings_RejectDuplicateBodyReference()
        {
            var sim = _root.GetComponent<CharacterSimulation>(); var bodies = _root.GetComponentsInChildren<Rigidbody>();
            bodies[14] = bodies[13];
            sim.SetEditorBindings(sim.Profile, bodies, _root.GetComponentsInChildren<Collider>(), _root.GetComponentsInChildren<ConfigurableJoint>());
            Assert.Throws<System.InvalidOperationException>(sim.ValidateEditorBindings);
        }

        [Test] public void SerializedBindings_RejectUntrackedCollider()
        {
            _root.GetComponentsInChildren<Rigidbody>()[0].gameObject.AddComponent<SphereCollider>();
            Assert.Throws<System.InvalidOperationException>(_root.GetComponent<CharacterSimulation>().ValidateEditorBindings);
        }

        [Test] public void SerializedBindings_RejectExtraConstraintType()
        {
            _root.GetComponentsInChildren<Rigidbody>()[0].gameObject.AddComponent<FixedJoint>();
            Assert.Throws<System.InvalidOperationException>(_root.GetComponent<CharacterSimulation>().ValidateEditorBindings);
        }

        [Test] public void Profile_RequiresRebuildWhenAuthoringDataChanges()
        {
            var profile = _root.GetComponent<CharacterSimulation>().Profile;
            Assert.DoesNotThrow(profile.Validate);
            var clone = Object.Instantiate(profile);
            try
            {
                var before = clone.Fingerprint;
                var serialized = new SerializedObject(clone);
                serialized.FindProperty("_solverIterations").intValue++;
                serialized.ApplyModifiedPropertiesWithoutUndo();
                Assert.That(clone.Fingerprint, Is.Not.EqualTo(before));
            }
            finally { Object.DestroyImmediate(clone); }
        }

        [Test] public void StructuralJoints_ArePassiveWithMatchedAnchorsAndRightHandedFrames()
        {
            Assert.That(_root.GetComponent<CharacterSimulation>().MeasureAnchorError(), Is.LessThanOrEqualTo(.0001f));
            foreach (var joint in _root.GetComponentsInChildren<ConfigurableJoint>())
            {
                Assert.That(Vector3.Dot(joint.axis, joint.secondaryAxis), Is.EqualTo(0).Within(.001f), joint.name);
                Assert.That(Vector3.Cross(joint.axis, joint.secondaryAxis).magnitude, Is.EqualTo(1).Within(.001f), joint.name);
                Assert.That(joint.slerpDrive.maximumForce + joint.angularXDrive.maximumForce + joint.angularYZDrive.maximumForce, Is.Zero, joint.name);
                Assert.That(joint.xMotion, Is.EqualTo(ConfigurableJointMotion.Locked));
                Assert.That(joint.yMotion, Is.EqualTo(ConfigurableJointMotion.Locked));
                Assert.That(joint.zMotion, Is.EqualTo(ConfigurableJointMotion.Locked));
                Assert.That(joint.projectionMode, Is.EqualTo(JointProjectionMode.None));
            }
        }

        [Test] public void ColliderGeometry_UsesPositivePrimitivesAndValidCapsules()
        {
            Assert.That(_root.GetComponentsInChildren<Collider>().Length, Is.EqualTo(15));
            Assert.That(_root.GetComponentsInChildren<MeshCollider>(), Is.Empty);
            foreach (var capsule in _root.GetComponentsInChildren<CapsuleCollider>())
            { Assert.That(capsule.height, Is.GreaterThanOrEqualTo(capsule.radius * 2)); }
            foreach (var box in _root.GetComponentsInChildren<BoxCollider>())
            { Assert.That(Mathf.Min(box.size.x, box.size.y, box.size.z), Is.GreaterThan(0)); }
        }

        [Test] public void SerializedTwistLimits_ConvertPhysicalBoundsWithOppositeSign()
        {
            var profile = _root.GetComponent<CharacterSimulation>().Profile;
            var joints = _root.GetComponentsInChildren<ConfigurableJoint>();
            for (var i = 0; i < joints.Length; i++)
            {
                Assert.That(joints[i].lowAngularXLimit.limit, Is.EqualTo(-profile.Bodies[i + 1].Limits.y).Within(.001f), joints[i].name);
                Assert.That(joints[i].highAngularXLimit.limit, Is.EqualTo(-profile.Bodies[i + 1].Limits.x).Within(.001f), joints[i].name);
            }
        }

        [Test] public void AngularTelemetryFixture_HasIdentityRelativeRestAndUnitScale()
        {
            foreach (var joint in _root.GetComponentsInChildren<ConfigurableJoint>())
            {
                Assert.That(Quaternion.Angle(joint.transform.rotation, joint.connectedBody.rotation),
                    Is.LessThan(.001f), joint.name + ": telemetry requires identity relative rest rotation.");
                Assert.That(Vector3.Distance(joint.transform.lossyScale, Vector3.one),
                    Is.LessThan(.0001f), joint.name + ": non-unit physics scale invalidates metric assumptions.");
            }
        }
    }
}
