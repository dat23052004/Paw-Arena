using System;
using NUnit.Framework;
using PawArena.Gameplay.Characters.PhysicsFirst;
using UnityEditor;
using UnityEngine;
using Object = UnityEngine.Object;

namespace PawArena.Editor.PhysicsFirst.Tests
{
    public sealed class StandingPoseTests
    {
        private static MotionBodyState[] Bodies(CharacterRigProfile rig)
        {
            var result = new MotionBodyState[15];
            for (var i = 0; i < result.Length; i++)
            { result[i] = new MotionBodyState { Position = rig.Bodies[i].Position, CenterOfMass = rig.Bodies[i].Position, Rotation = Quaternion.identity }; }
            return result;
        }

        [Test]
        public void IdlePose_ReducesShortShinCrouchWithoutMovingPhysicalSnapshots()
        {
            var rig = AssetDatabase.LoadAssetAtPath<CharacterRigProfile>(R06PlayableBuilder.RigPath);
            using var reference = new MotionBaseline();
            var original = reference.Profile;
            var tuned = Object.Instantiate(original);
            try
            {
                var serialized = new SerializedObject(tuned);
                serialized.FindProperty("_useStandingPose").boolValue = true;
                serialized.FindProperty("_standingKneeDegrees").floatValue = 10;
                serialized.ApplyModifiedPropertiesWithoutUndo();
                var bodies = Bodies(rig); var before = new ProceduralMotion(rig, original); var after = new ProceduralMotion(rig, tuned);
                before.Reset(bodies); after.Reset(bodies);
                before.Tick(bodies, Vector2.zero, false, true, Vector3.zero, 0, .02f, true);
                after.Tick(bodies, Vector2.zero, false, true, Vector3.zero, 0, .02f, true);
                foreach (var knee in new[] { 7, 13 })
                {
                    Assert.That(Quaternion.Angle(Quaternion.identity, after.DesiredRelative[knee]),
                        Is.LessThan(Quaternion.Angle(Quaternion.identity, before.DesiredRelative[knee]) - 10));
                }
                for (var i = 0; i < 15; i++) { Assert.That(bodies[i].Position, Is.EqualTo(rig.Bodies[i].Position)); }
                Assert.That(after.MotorForce.y, Is.Zero);
                Assert.That(after.IsFootSwing(0) || after.IsFootSwing(1), Is.False);
            }
            finally { Object.DestroyImmediate(tuned); }
        }

        [Test]
        public void FullSpeedAndAirborne_PreserveExistingTargets()
        {
            var rig = AssetDatabase.LoadAssetAtPath<CharacterRigProfile>(R06PlayableBuilder.RigPath);
            using var reference = new MotionBaseline();
            var original = reference.Profile;
            var tuned = Object.Instantiate(original);
            try
            {
                var serialized = new SerializedObject(tuned);
                serialized.FindProperty("_useStandingPose").boolValue = true; serialized.ApplyModifiedPropertiesWithoutUndo();
                var bodies = Bodies(rig); var before = new ProceduralMotion(rig, original); var after = new ProceduralMotion(rig, tuned);
                before.Reset(bodies); after.Reset(bodies);
                for (var step = 0; step < 100; step++)
                {
                    before.Tick(bodies, Vector2.up, false, true, Vector3.zero, 0, .02f, true);
                    after.Tick(bodies, Vector2.up, false, true, Vector3.zero, 0, .02f, true);
                }
                foreach (var index in new[] { 6, 7, 8, 12, 13, 14 })
                { Assert.That(Quaternion.Angle(before.DesiredRelative[index], after.DesiredRelative[index]), Is.LessThan(.05f)); }
                before.Tick(bodies, Vector2.zero, false, false, Vector3.zero, 0, .02f, true);
                after.Tick(bodies, Vector2.zero, false, false, Vector3.zero, 0, .02f, true);
                foreach (var index in new[] { 6, 7, 8, 12, 13, 14 })
                { Assert.That(Quaternion.Angle(before.DesiredRelative[index], after.DesiredRelative[index]), Is.LessThan(.05f)); }
                Assert.That(original.UseStandingPose, Is.False);
                Assert.That(original.StanceHeightReduction, Is.EqualTo(.015f));
            }
            finally { Object.DestroyImmediate(tuned); }
        }

        [Test]
        public void UnreachableHorizontalStance_ProducesFiniteTargets()
        {
            var rig = AssetDatabase.LoadAssetAtPath<CharacterRigProfile>(R06PlayableBuilder.RigPath);
            var tuned = Object.Instantiate(AssetDatabase.LoadAssetAtPath<ExperimentalMotionProfile>(R06PlayableBuilder.MotionPath));
            try
            {
                var serialized = new SerializedObject(tuned);
                serialized.FindProperty("_useStandingPose").boolValue = true; serialized.ApplyModifiedPropertiesWithoutUndo();
                var bodies = Bodies(rig); var motion = new ProceduralMotion(rig, tuned); motion.Reset(bodies);
                bodies[6].Position += Vector3.forward * 2; bodies[12].Position += Vector3.forward * 2;
                motion.Tick(bodies, Vector2.zero, false, true, Vector3.zero, 0, .02f, true);
                foreach (var rotation in motion.DesiredRelative) { Assert.That(JointTargetMath.Finite(rotation), Is.True); }
            }
            finally { Object.DestroyImmediate(tuned); }
        }

        [Test]
        public void IdleDrift_DoesNotTiltLegGoalAndSoleUsesMeasuredShin()
        {
            var rig = AssetDatabase.LoadAssetAtPath<CharacterRigProfile>(R06PlayableBuilder.RigPath);
            var tuned = Object.Instantiate(AssetDatabase.LoadAssetAtPath<ExperimentalMotionProfile>(R06PlayableBuilder.MotionPath));
            try
            {
                var serialized = new SerializedObject(tuned);
                serialized.FindProperty("_useStandingPose").boolValue = true;
                serialized.FindProperty("_standingKneeDegrees").floatValue = 5;
                serialized.ApplyModifiedPropertiesWithoutUndo();
                var bodies = Bodies(rig); var motion = new ProceduralMotion(rig, tuned); motion.Reset(bodies);
                motion.Tick(bodies, Vector2.zero, false, true, Vector3.zero, 0, .02f, true);
                var leftHipTarget = motion.DesiredRelative[6]; var rightHipTarget = motion.DesiredRelative[12];
                bodies[6].Position += Vector3.back * .15f; bodies[12].Position += Vector3.back * .15f;
                bodies[7].Rotation = Quaternion.Euler(5, 0, 0); bodies[13].Rotation = Quaternion.Euler(-5, 0, 0);
                motion.Tick(bodies, Vector2.zero, false, true, Vector3.zero, 0, .02f, true);
                Assert.That(Quaternion.Angle(leftHipTarget, motion.DesiredRelative[6]), Is.LessThan(.05f));
                Assert.That(Quaternion.Angle(rightHipTarget, motion.DesiredRelative[12]), Is.LessThan(.05f));
                foreach (var foot in new[] { 8, 14 })
                { Assert.That(Quaternion.Angle(bodies[foot - 1].Rotation * motion.DesiredRelative[foot], Quaternion.identity), Is.LessThan(.05f)); }
            }
            finally { Object.DestroyImmediate(tuned); }
        }

        [Test]
        public void InvalidStandingAngles_AreRejected()
        {
            var tuned = Object.Instantiate(AssetDatabase.LoadAssetAtPath<ExperimentalMotionProfile>(R06PlayableBuilder.MotionPath));
            try
            {
                foreach (var value in new[] { 0f, 31f, float.NaN })
                {
                    var serialized = new SerializedObject(tuned);
                    serialized.FindProperty("_standingKneeDegrees").floatValue = value; serialized.ApplyModifiedPropertiesWithoutUndo();
                    Assert.Throws<InvalidOperationException>(() => tuned.Validate());
                }
            }
            finally { Object.DestroyImmediate(tuned); }
        }
    }
}
