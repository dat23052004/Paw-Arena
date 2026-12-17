using NUnit.Framework;
using PawArena.Gameplay.Characters.PhysicsFirst;
using UnityEditor;
using UnityEngine;

namespace PawArena.Editor.PhysicsFirst.Tests
{
    // Comparison tests need a neutral profile with the feature under test switched off.
    // A live Playable asset already has standing, landing and continuous gait enabled.
    internal sealed class MotionBaseline : System.IDisposable
    {
        public ExperimentalMotionProfile Profile { get; } = Create();

        public static ExperimentalMotionProfile Create()
        {
            var profile = ScriptableObject.CreateInstance<ExperimentalMotionProfile>();
            var fields = new SerializedObject(profile);
            fields.FindProperty("_responseSeconds").floatValue = .16f;
            fields.FindProperty("_motorForce").floatValue = 90;
            fields.FindProperty("_motorIntegralGain").floatValue = 100;
            fields.FindProperty("_cadence").floatValue = 3.2f;
            fields.FindProperty("_stepLength").floatValue = .13f;
            fields.FindProperty("_swingFootForceCap").floatValue = 90;
            fields.ApplyModifiedPropertiesWithoutUndo();
            return profile;
        }

        public void Dispose() => UnityEngine.Object.DestroyImmediate(Profile);
    }

    public sealed class PlayableMotionTests
    {
        [Test]
        public void WorldPosture_CountersParentPitchWithinExistingJointEnvelope()
        {
            var rig = AssetDatabase.LoadAssetAtPath<CharacterRigProfile>(R06PlayableBuilder.RigPath);
            var tuning = Object.Instantiate(AssetDatabase.LoadAssetAtPath<ExperimentalMotionProfile>(R06PlayableBuilder.MotionPath));
            try
            {
                var serialized = new SerializedObject(tuning);
                serialized.FindProperty("_worldPosture").boolValue = true; serialized.ApplyModifiedPropertiesWithoutUndo();
                var bodies = new MotionBodyState[15];
                for (var i = 0; i < bodies.Length; i++)
                { bodies[i] = new MotionBodyState { Position = rig.Bodies[i].Position, CenterOfMass = rig.Bodies[i].Position, Rotation = Quaternion.identity }; }
                bodies[0].Rotation = Quaternion.Euler(15, 0, 0);
                bodies[1].Rotation = Quaternion.Euler(20, 0, 0);
                var motion = new ProceduralMotion(rig, tuning); motion.Reset(bodies);
                motion.Tick(bodies, Vector2.zero, false, true, Vector3.zero, 0, .02f, true);
                Assert.That(Quaternion.Angle(bodies[0].Rotation * motion.DesiredRelative[1], Quaternion.identity), Is.LessThan(.1f));
                Assert.That(Quaternion.Angle(bodies[1].Rotation * motion.DesiredRelative[2], Quaternion.identity), Is.LessThan(.1f));
                for (var i = 0; i < 100; i++)
                { motion.Tick(bodies, Vector2.zero, false, true, Vector3.zero, 0, .02f, true, posture:
                    new ProceduralMotion.PostureRequest { PitchDegrees = 1000, YawDegrees = -1000 }); }
                Assert.That(Quaternion.Angle(bodies[0].Rotation * motion.DesiredRelative[1], Quaternion.identity), Is.LessThan(8));
                Assert.That(motion.MotorForce.y, Is.Zero);
            }
            finally { Object.DestroyImmediate(tuning); }
        }

        [Test]
        public void BaselineProfile_PreservesRelativePostureTargets()
        {
            var rig = AssetDatabase.LoadAssetAtPath<CharacterRigProfile>(R06PlayableBuilder.RigPath);
            using var reference = new MotionBaseline();
            var tuning = reference.Profile;
            Assert.That(tuning.WorldPosture, Is.False);
            var bodies = new MotionBodyState[15];
            for (var i = 0; i < bodies.Length; i++)
            { bodies[i] = new MotionBodyState { Position = rig.Bodies[i].Position, CenterOfMass = rig.Bodies[i].Position, Rotation = Quaternion.Euler(15, 0, 0) }; }
            var motion = new ProceduralMotion(rig, tuning); motion.Reset(bodies);
            motion.Tick(bodies, Vector2.zero, false, true, Vector3.zero, 0, .02f, true);
            Assert.That(motion.DesiredRelative[1], Is.EqualTo(Quaternion.identity));
            Assert.That(motion.DesiredRelative[2], Is.EqualTo(Quaternion.identity));
        }

        [Test]
        public void AirBalance_IsBoundedAndPassiveStateRemovesAllAssistance()
        {
            var rig = AssetDatabase.LoadAssetAtPath<CharacterRigProfile>(R06PlayableBuilder.RigPath);
            var tuning = AssetDatabase.LoadAssetAtPath<ExperimentalMotionProfile>(R06PlayableBuilder.MotionPath);
            var bodies = new MotionBodyState[15];
            for (var i = 0; i < bodies.Length; i++)
            { bodies[i] = new MotionBodyState { Position = rig.Bodies[i].Position, CenterOfMass = rig.Bodies[i].Position,
                Rotation = Quaternion.Euler(30, 0, 0), AngularVelocity = new Vector3(10, 0, 0) }; }
            var motion = new ProceduralMotion(rig, tuning); motion.Reset(bodies);
            motion.Tick(bodies, Vector2.zero, false, false, Vector3.zero, 0, .02f, true);
            Assert.That(motion.BalanceTorque.magnitude, Is.GreaterThan(0));
            Assert.That(motion.BalanceTorque.magnitude, Is.LessThanOrEqualTo(tuning.UprightTorque * tuning.AirBalanceFraction + .001f));
            Assert.That(motion.MotorForce.y, Is.Zero);
            motion.Tick(bodies, Vector2.zero, false, false, Vector3.zero, 0, .02f, false);
            Assert.That(motion.BalanceTorque, Is.EqualTo(Vector3.zero));
        }
        [Test]
        public void ContactDragCompensation_StaysBoundedAndClearsOnAirborneStopAndDisable()
        {
            var rig = AssetDatabase.LoadAssetAtPath<CharacterRigProfile>(R06PlayableBuilder.RigPath);
            using var reference = new MotionBaseline();
            var tuning = reference.Profile;
            var bodies = new MotionBodyState[15];
            for (var i = 0; i < bodies.Length; i++)
            {
                bodies[i] = new MotionBodyState { Position = rig.Bodies[i].Position, CenterOfMass = rig.Bodies[i].Position,
                    Rotation = Quaternion.identity, Velocity = Vector3.forward * .4f };
            }
            var motion = new ProceduralMotion(rig, tuning); motion.Reset(bodies);
            var forceAfterRamp = 0f;
            for (var step = 0; step < 200; step++)
            {
                motion.Tick(bodies, Vector2.up, false, true, Vector3.zero, 0, .02f, true);
                Assert.That(motion.MotorForce.y, Is.Zero);
                Assert.That(motion.MotorForce.magnitude, Is.LessThanOrEqualTo(tuning.MotorForce + .001f));
                if (step == 20) { forceAfterRamp = motion.MotorForce.z; }
            }
            Assert.That(motion.MotorForce.z, Is.GreaterThan(forceAfterRamp));
            motion.Tick(bodies, Vector2.up, false, false, Vector3.zero, 0, .02f, true);
            Assert.That(motion.MotorForce.magnitude, Is.LessThanOrEqualTo(tuning.AirForce + .001f));
            for (var step = 0; step < 50; step++)
            { motion.Tick(bodies, Vector2.zero, false, true, Vector3.zero, 0, .02f, true, motion.CenterOfMass); }
            Assert.That(motion.MotorForce.z, Is.LessThan(0), "Releasing movement must brake; stored drag compensation must not keep driving forward.");
            motion.Tick(bodies, Vector2.up, false, true, Vector3.zero, 0, .02f, false);
            Assert.That(motion.MotorForce, Is.EqualTo(Vector3.zero));
            Assert.That(motion.BalanceTorque, Is.EqualTo(Vector3.zero));
        }
    }
}
