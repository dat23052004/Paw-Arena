using NUnit.Framework;
using PawArena.Gameplay.Characters.PhysicsFirst;
using UnityEditor;
using UnityEngine;

namespace PawArena.Editor.PhysicsFirst.Tests
{
    public sealed class PlayableMotionTests
    {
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
            var tuning = AssetDatabase.LoadAssetAtPath<ExperimentalMotionProfile>(R06PlayableBuilder.MotionPath);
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
