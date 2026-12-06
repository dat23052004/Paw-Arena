using System;
using NUnit.Framework;
using PawArena.Gameplay.Characters.PhysicsFirst;
using UnityEditor;
using UnityEngine;
using Object = UnityEngine.Object;

namespace PawArena.Editor.PhysicsFirst.Tests
{
    public sealed class ExperimentalMotionTests
    {
        [Test] public void ExperimentalPrefab_CollectsGroundOnlyFromActualFeet()
        {
            var root = PrefabUtility.LoadPrefabContents(R06ExperimentalMotionBuilder.PrefabPath);
            try
            {
                var collectors = root.GetComponentsInChildren<ExperimentalFootContact>();
                Assert.That(collectors.Length, Is.EqualTo(2));
                foreach (var collector in collectors)
                {
                    var serialized = new SerializedObject(collector);
                    Assert.That(collector.name, Is.EqualTo(serialized.FindProperty("_side").intValue == 0 ? "LeftFoot" : "RightFoot"));
                }
                Assert.That(root.GetComponent<ExperimentalPhysicsPresentation>().BindingCount, Is.EqualTo(22));
            }
            finally { PrefabUtility.UnloadPrefabContents(root); }
        }

        [Test] public void SemanticAnatomy_ResolvesInterleavedSidesAndCorrectMuscles()
        {
            var rig = AssetDatabase.LoadAssetAtPath<CharacterRigProfile>(R06PhysicsRigBuilder.ProfilePath);
            var anatomy = new MotionAnatomy(rig); var tuning = ScriptableObject.CreateInstance<ExperimentalMotionProfile>();
            try
            {
                Assert.That(anatomy.UpperArm, Is.EqualTo(new[] { 3, 9 })); Assert.That(anatomy.Foot, Is.EqualTo(new[] { 8, 14 }));
                for (var side = 0; side < 2; side++)
                {
                    Assert.That(anatomy.IsLeg[anatomy.Hand[side]], Is.False); Assert.That(anatomy.IsLeg[anatomy.Knee[side]], Is.True);
                    Assert.That(tuning.ForBody(rig.Bodies[anatomy.Hip[side]].Id).Stiffness, Is.GreaterThan(tuning.ForBody(rig.Bodies[anatomy.UpperArm[side]].Id).Stiffness));
                }
            }
            finally { Object.DestroyImmediate(tuning); }
        }

        [Test] public void JointFrame_IsRightHandedAndRejectsCollinearAxes()
        {
            var frame = JointTargetMath.Frame(new Vector3(1, 2, 3), Vector3.up);
            Assert.That(Vector3.Distance(frame * Vector3.right, new Vector3(1, 2, 3).normalized), Is.LessThan(.0001f));
            Assert.That(Vector3.Distance(Vector3.Cross(frame * Vector3.right, frame * Vector3.up), frame * Vector3.forward), Is.LessThan(.0001f));
            Assert.Throws<ArgumentException>(() => JointTargetMath.Frame(Vector3.up, Vector3.up));
        }

        [Test] public void TargetConversion_RoundTripsNonIdentityRestAndFrame()
        {
            var frame = Quaternion.Euler(31, -71, 19); var rest = Quaternion.Euler(40, 18, -99);
            var desired = Quaternion.Euler(-20, 66, 37);
            var target = JointTargetMath.ToTarget(frame, rest, desired);
            var recovered = rest * frame * Quaternion.Inverse(target) * Quaternion.Inverse(frame);
            Assert.That(Quaternion.Angle(recovered, desired), Is.LessThan(.05f));
            Assert.That(Quaternion.Angle(JointTargetMath.ToTarget(frame, rest, rest), Quaternion.identity), Is.LessThan(.05f));
        }

        [Test] public void HingeClamp_RemovesSwingAndKeepsNeutral()
        {
            var limits = new Vector4(0, 105, 0, 0);
            var clamped = JointTargetMath.Clamp(Quaternion.Euler(130, 40, 25), Quaternion.identity, Quaternion.identity, limits, true, 3, out var changed);
            Assert.That(changed, Is.True); Assert.That(Mathf.Abs(clamped.y) + Mathf.Abs(clamped.z), Is.LessThan(.0001f));
            Assert.That(Mathf.DeltaAngle(0, 2 * Mathf.Atan2(clamped.x, clamped.w) * Mathf.Rad2Deg), Is.InRange(0, 102.001f));
            var neutral = JointTargetMath.Clamp(Quaternion.identity, Quaternion.identity, Quaternion.identity, limits, true, 3, out _);
            Assert.That(Quaternion.Angle(neutral, Quaternion.identity), Is.LessThan(.01f));
        }

        [TestCase(0f)] [TestCase(.3f)] [TestCase(2f)]
        public void UnequalLegIk_PreservesBothLengthsAndFiniteReach(float distance)
        {
            const float upper = .334757f, lower = .113475f;
            var bend = JointTargetMath.SolveBend(Vector3.zero, Vector3.down * distance, Vector3.forward, upper, lower, out var end);
            Assert.That(bend.magnitude, Is.EqualTo(upper).Within(.0001f));
            Assert.That(Vector3.Distance(bend, end), Is.EqualTo(lower).Within(.0001f));
            Assert.That(CharacterRigProfile.Finite(bend) && CharacterRigProfile.Finite(end), Is.True);
        }

        [Test] public void JumpPlanner_UsesSingleFiniteBudgetAndRejectsAirborneEdge()
        {
            var rig = AssetDatabase.LoadAssetAtPath<CharacterRigProfile>(R06PhysicsRigBuilder.ProfilePath);
            var tuning = ScriptableObject.CreateInstance<ExperimentalMotionProfile>();
            try
            {
                var bodies = new MotionBodyState[15];
                for (var i = 0; i < 15; i++) { bodies[i] = new MotionBodyState { Position = rig.Bodies[i].Position, CenterOfMass = rig.Bodies[i].Position, Rotation = Quaternion.identity }; }
                var motion = new ProceduralMotion(rig, tuning); motion.Reset(bodies);
                motion.Tick(bodies, Vector2.zero, true, true, Vector3.zero, 0, .02f, true);
                Assert.That(motion.AcceptedJumps, Is.EqualTo(1));
                Assert.That(motion.LaunchImpulse, Is.EqualTo(12 * tuning.TakeoffSpeed).Within(.001f));
                Assert.That(motion.LaunchImpulse, Is.LessThanOrEqualTo(tuning.JumpImpulseCap));
                motion.Tick(bodies, Vector2.zero, true, false, Vector3.zero, 0, .02f, true);
                Assert.That(motion.LaunchImpulse, Is.Zero); Assert.That(motion.RejectedJumps, Is.EqualTo(1));
                motion.Tick(bodies, Vector2.one, false, true, Vector3.zero, 0, .02f, false);
                Assert.That(motion.MotorForce, Is.EqualTo(Vector3.zero)); Assert.That(motion.BalanceTorque, Is.EqualTo(Vector3.zero));
            }
            finally { Object.DestroyImmediate(tuning); }
        }

        [Test] public void IdleFeedback_DoesNotStartGaitAndNeverAddsVerticalSupportForce()
        {
            var rig = AssetDatabase.LoadAssetAtPath<CharacterRigProfile>(R06PhysicsRigBuilder.ProfilePath);
            var tuning = ScriptableObject.CreateInstance<ExperimentalMotionProfile>();
            try
            {
                var bodies = new MotionBodyState[15];
                for (var i = 0; i < 15; i++) { bodies[i] = new MotionBodyState { Position = rig.Bodies[i].Position, CenterOfMass = rig.Bodies[i].Position,
                    Rotation = Quaternion.identity, Velocity = Vector3.back * .3f }; }
                var motion = new ProceduralMotion(rig, tuning); motion.Reset(bodies);
                for (var step = 0; step < 100; step++)
                {
                    motion.Tick(bodies, Vector2.zero, false, true, Vector3.zero, 0, .02f, true, Vector3.forward * .2f);
                    Assert.That(motion.MotorForce.y, Is.Zero);
                    Assert.That(motion.MotorForce.magnitude, Is.LessThanOrEqualTo(tuning.MotorForce + .001f));
                }
                Assert.That(motion.GaitPhase, Is.Zero);
                Assert.That(motion.State, Is.EqualTo(ProceduralMotion.MotionState.Idle));
                motion.Tick(bodies, Vector2.one, false, false, Vector3.zero, 0, .02f, true);
                Assert.That(motion.MotorForce.magnitude, Is.LessThanOrEqualTo(tuning.AirForce + .001f));
            }
            finally { Object.DestroyImmediate(tuning); }
        }
    }
}
