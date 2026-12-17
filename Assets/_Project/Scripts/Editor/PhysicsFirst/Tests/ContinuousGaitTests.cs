using NUnit.Framework;
using PawArena.Gameplay.Characters.PhysicsFirst;
using UnityEditor;
using UnityEngine;
using Object = UnityEngine.Object;

namespace PawArena.Editor.PhysicsFirst.Tests
{
    public sealed class ContinuousGaitTests
    {
        private static MotionBodyState[] Bodies(CharacterRigProfile rig)
        {
            var bodies = new MotionBodyState[15];
            for (var i = 0; i < bodies.Length; i++)
            { bodies[i] = new MotionBodyState { Position = rig.Bodies[i].Position, CenterOfMass = rig.Bodies[i].Position, Rotation = Quaternion.identity }; }
            return bodies;
        }

        [Test]
        public void SteadyTravel_VelocityRippleDoesNotAlternateTouchdownGoals()
        {
            var rig = AssetDatabase.LoadAssetAtPath<CharacterRigProfile>(R06PlayableBuilder.RigPath);
            var tuning = Object.Instantiate(AssetDatabase.LoadAssetAtPath<ExperimentalMotionProfile>(R06PlayableBuilder.MotionPath));
            try
            {
                var data = new SerializedObject(tuning);
                data.FindProperty("_useContinuousGait").boolValue = true;
                data.FindProperty("_swingFootForceCap").floatValue = 280;
                data.ApplyModifiedPropertiesWithoutUndo();
                foreach (var input in new[] { Vector2.up, Vector2.down, Vector2.left, Vector2.right })
                {
                    var steadyBodies = Bodies(rig); var rippleBodies = Bodies(rig);
                    var steady = new ProceduralMotion(rig, tuning); var ripple = new ProceduralMotion(rig, tuning);
                    steady.Reset(steadyBodies); ripple.Reset(rippleBodies);
                    var direction = new Vector3(input.x, 0, input.y);
                    var samples = new int[2];
                    for (var tick = 0; tick < 240; tick++)
                    {
                        for (var body = 0; body < steadyBodies.Length; body++)
                        {
                            steadyBodies[body].Velocity = direction * tuning.MaxSpeed;
                            rippleBodies[body].Velocity = direction * (tuning.MaxSpeed * (tick % 17 < 8 ? .5f : 1.5f));
                        }
                        steady.Tick(steadyBodies, input, false, true, Vector3.zero, 0, .01f, true, facingIntent: Vector3.forward);
                        ripple.Tick(rippleBodies, input, false, true, Vector3.zero, 0, .01f, true, facingIntent: Vector3.forward);
                        for (var side = 0; side < 2; side++)
                        {
                            if (!steady.IsFootSwing(side)) { continue; }
                            samples[side]++;
                            Assert.That(Vector3.Distance(steady.FootTargets[side], ripple.FootTargets[side]), Is.LessThan(.0001f),
                                "Contact-speed ripple must affect motor feedback, not the requested touchdown.");
                        }
                    }
                    Assert.That(samples[0], Is.GreaterThan(10));
                    Assert.That(samples[1], Is.GreaterThan(10));
                }
            }
            finally { Object.DestroyImmediate(tuning); }
        }

        [Test]
        public void BriefContactGap_PreservesWalkingPhase_ButSustainedLossEntersFlight()
        {
            var rig = AssetDatabase.LoadAssetAtPath<CharacterRigProfile>(R06PlayableBuilder.RigPath);
            var tuning = Object.Instantiate(AssetDatabase.LoadAssetAtPath<ExperimentalMotionProfile>(R06PlayableBuilder.MotionPath));
            try
            {
                var data = new SerializedObject(tuning); data.FindProperty("_useContinuousGait").boolValue = true;
                data.FindProperty("_supportGraceSeconds").floatValue = .05f; data.ApplyModifiedPropertiesWithoutUndo();
                var bodies = Bodies(rig); var motion = new ProceduralMotion(rig, tuning); motion.Reset(bodies);
                for (var i = 0; i < 100; i++) { motion.Tick(bodies, Vector2.up, false, true, Vector3.zero, 0, .01f, true); }
                var phase = motion.GaitPhase;
                motion.Tick(bodies, Vector2.up, false, false, Vector3.zero, 0, .01f, true);
                Assert.That(motion.Grounded, Is.True);
                Assert.That(Mathf.Repeat(motion.GaitPhase - phase, 1), Is.GreaterThan(0).And.LessThan(.1f));
                Assert.That(motion.MotorForce.y, Is.Zero);
                for (var i = 0; i < 8; i++) { motion.Tick(bodies, Vector2.up, false, false, Vector3.zero, 0, .01f, true); }
                Assert.That(motion.Grounded, Is.False);
                Assert.That(motion.State, Is.EqualTo(ProceduralMotion.MotionState.Airborne));
                motion.Reset(bodies);
                motion.Tick(bodies, Vector2.up, false, false, Vector3.zero, 0, .01f, true);
                Assert.That(motion.Grounded, Is.False, "Reset cannot inherit previous support.");
            }
            finally { Object.DestroyImmediate(tuning); }
        }

        [Test]
        public void MovementFromRest_UsesInputDirectionEvenBeforeBodyFinishesTurning()
        {
            var rig = AssetDatabase.LoadAssetAtPath<CharacterRigProfile>(R06PlayableBuilder.RigPath);
            var tuning = Object.Instantiate(AssetDatabase.LoadAssetAtPath<ExperimentalMotionProfile>(R06PlayableBuilder.MotionPath));
            try
            {
                var data = new SerializedObject(tuning); data.FindProperty("_useContinuousGait").boolValue = true;
                data.FindProperty("_supportCenterStiffness").floatValue = 0; data.ApplyModifiedPropertiesWithoutUndo();
                foreach (var input in new[] { Vector2.up, Vector2.down, Vector2.left, Vector2.right })
                {
                    var bodies = Bodies(rig); var motion = new ProceduralMotion(rig, tuning); motion.Reset(bodies);
                    for (var i = 0; i < 5; i++) { motion.Tick(bodies, input, false, true, Vector3.zero, 0, .01f, true); }
                    Assert.That(Vector3.Angle(motion.MotorForce, new Vector3(input.x, 0, input.y)), Is.LessThan(.01f));
                    Assert.That(motion.MotorForce.magnitude, Is.LessThanOrEqualTo(tuning.MotorForce));
                }
            }
            finally { Object.DestroyImmediate(tuning); }
        }

        [Test]
        public void Strafe_BanksPelvisAndTurnsShouldersWithoutMovingAim()
        {
            var rig = AssetDatabase.LoadAssetAtPath<CharacterRigProfile>(R06PlayableBuilder.RigPath);
            var tuning = AssetDatabase.LoadAssetAtPath<ExperimentalMotionProfile>(R06PlayableBuilder.MotionPath);
            var bodies = Bodies(rig);
            var motion = new ProceduralMotion(rig, tuning);
            motion.Reset(bodies);
            foreach (var sign in new[] { 1f, -1f, 0f })
            {
                var previous = motion.DesiredRelative[1];
                for (var i = 0; i < 130; i++)
                {
                    motion.Tick(bodies, Vector2.right * sign, false, true, Vector3.zero, 0, 1f / 120, true,
                        facingIntent: Vector3.forward);
                    Assert.That(Quaternion.Angle(previous, motion.DesiredRelative[1]), Is.LessThan(1.5f));
                    previous = motion.DesiredRelative[1];
                }
                var yaw = Mathf.DeltaAngle(0, motion.DesiredRelative[1].eulerAngles.y);
                Assert.That(yaw, Is.EqualTo(sign * tuning.StrafeTorsoYaw).Within(.2f));
                Assert.That(Quaternion.Angle(Quaternion.identity, motion.DesiredRelative[2]), Is.LessThan(.2f));
                if (sign != 0) { Assert.That(-motion.BalanceTorque.z * sign, Is.GreaterThan(1)); }
                else { Assert.That(Mathf.Abs(motion.BalanceTorque.z), Is.LessThan(.2f)); }
            }
        }

        [Test]
        public void FacingIntent_AllowsStrafeAndBackpedalWithoutTurningTowardTravel()
        {
            var rig = AssetDatabase.LoadAssetAtPath<CharacterRigProfile>(R06PlayableBuilder.RigPath);
            var tuning = Object.Instantiate(AssetDatabase.LoadAssetAtPath<ExperimentalMotionProfile>(R06PlayableBuilder.MotionPath));
            try
            {
                var data = new SerializedObject(tuning); data.FindProperty("_useContinuousGait").boolValue = true;
                data.FindProperty("_supportCenterStiffness").floatValue = 0; data.ApplyModifiedPropertiesWithoutUndo();
                foreach (var input in new[] { Vector2.down, Vector2.left, Vector2.right })
                {
                    var bodies = Bodies(rig); var motion = new ProceduralMotion(rig, tuning); motion.Reset(bodies);
                    for (var i = 0; i < 100; i++)
                    {
                        motion.Tick(bodies, input, false, true, Vector3.zero, 0, .01f, true, facingIntent: Vector3.forward);
                        Assert.That(Mathf.Abs(motion.BalanceTorque.y), Is.LessThan(.001f), "Travel must not steer facing.");
                        Assert.That(Vector3.Angle(motion.MotorForce, new Vector3(input.x, 0, input.y)), Is.LessThan(.01f));
                    }
                    Assert.That(motion.DesiredSpeed, Is.EqualTo(tuning.MaxSpeed).Within(.001f), "Backpedal and strafe must not receive turn slowdown.");
                    motion.Tick(bodies, input, false, true, Vector3.zero, 0, .01f, true, facingIntent: Vector3.right);
                    Assert.That(motion.BalanceTorque.y, Is.GreaterThan(0).And.LessThanOrEqualTo(tuning.TurnTorque));
                }
            }
            finally { Object.DestroyImmediate(tuning); }
        }

        [TestCase(1, 0)]
        [TestCase(-1, 0)]
        [TestCase(0, 1)]
        [TestCase(0, -1)]
        public void HeldReversal_CrossesZeroWithoutStoppingTheStride(int x, int y)
        {
            var rig = AssetDatabase.LoadAssetAtPath<CharacterRigProfile>(R06PlayableBuilder.RigPath);
            var tuning = AssetDatabase.LoadAssetAtPath<ExperimentalMotionProfile>(R06PlayableBuilder.MotionPath);
            var bodies = Bodies(rig);
            var motion = new ProceduralMotion(rig, tuning);
            motion.Reset(bodies);
            var slowest = float.MaxValue;
            var slowTicks = 0;
            var initial = new Vector3(x, 0, y);
            for (var tick = 0; tick < 300; tick++)
            {
                var phase = motion.GaitPhase;
                var input = new Vector2(x, y) * (tick < 100 ? 1 : -1);
                motion.Tick(bodies, input, false, true, Vector3.zero, 0, 1f / 120, true, facingIntent: Vector3.forward);
                if (tick < 100) { continue; }
                slowest = Mathf.Min(slowest, motion.DesiredSpeed);
                if (motion.DesiredSpeed < .5f) { slowTicks++; }
                if (tick == 135)
                {
                    Assert.That(motion.DesiredSpeed, Is.GreaterThan(1));
                    Assert.That(Vector3.Dot(motion.MotorForce, initial), Is.LessThan(0));
                }
                Assert.That(motion.State, Is.EqualTo(ProceduralMotion.MotionState.Run));
                Assert.That(Mathf.Repeat(motion.GaitPhase - phase, 1), Is.GreaterThan(0).And.LessThan(.04f));
            }
            // At 120 Hz the nearest sample can sit half a velocity increment from zero.
            Assert.That(slowest, Is.LessThanOrEqualTo(tuning.DirectionChangeAcceleration / 240f + .001f));
            Assert.That(slowTicks, Is.InRange(1, 11), "A reversal must spend under 100 ms at walking speed.");
        }

        [Test]
        public void MidSwingStrafe_DoesNotApplyFullSideClearanceAtOnce()
        {
            var rig = AssetDatabase.LoadAssetAtPath<CharacterRigProfile>(R06PlayableBuilder.RigPath);
            var tuning = AssetDatabase.LoadAssetAtPath<ExperimentalMotionProfile>(R06PlayableBuilder.MotionPath);
            var bodies = Bodies(rig);
            var straight = new ProceduralMotion(rig, tuning);
            var turning = new ProceduralMotion(rig, tuning);
            straight.Reset(bodies);
            turning.Reset(bodies);
            for (var tick = 0; tick < 180; tick++)
            {
                var switchNow = tick > 80 && straight.GaitPhase > .71f && straight.GaitPhase < .76f;
                for (var i = 0; i < bodies.Length; i++)
                {
                    bodies[i].Velocity = Vector3.forward * tuning.MaxSpeed;
                    bodies[i].Position += bodies[i].Velocity / 120;
                    bodies[i].CenterOfMass = bodies[i].Position;
                }
                straight.Tick(bodies, Vector2.up, false, true, Vector3.zero, 0, 1f / 120, true, facingIntent: Vector3.forward);
                turning.Tick(bodies, switchNow ? Vector2.left : Vector2.up, false, true,
                    Vector3.zero, 0, 1f / 120, true, facingIntent: Vector3.forward);
                if (!switchNow) { continue; }
                Assert.That(turning.IsFootSwing(0), Is.True);
                Assert.That(Mathf.Abs(turning.FootTargets[0].y - straight.FootTargets[0].y), Is.LessThan(.01f));
                return;
            }
            Assert.Fail("No mid-swing sample.");
        }

        [Test]
        public void Rest_ShiftsLoadBetweenBentKneesWithoutTakingAStep()
        {
            var rig = AssetDatabase.LoadAssetAtPath<CharacterRigProfile>(R06PlayableBuilder.RigPath);
            var tuning = AssetDatabase.LoadAssetAtPath<ExperimentalMotionProfile>(R06PlayableBuilder.MotionPath);
            var bodies = Bodies(rig);
            var motion = new ProceduralMotion(rig, tuning);
            motion.Reset(bodies);
            var minDifference = float.MaxValue;
            var maxDifference = float.MinValue;
            for (var tick = 0; tick < 450; tick++)
            {
                var previous = motion.DesiredRelative[7];
                motion.Tick(bodies, Vector2.zero, false, true, Vector3.zero, 0, 1f / 120, true);
                var left = Quaternion.Angle(Quaternion.identity, motion.DesiredRelative[7]);
                var right = Quaternion.Angle(Quaternion.identity, motion.DesiredRelative[13]);
                minDifference = Mathf.Min(minDifference, left - right);
                maxDifference = Mathf.Max(maxDifference, left - right);
                Assert.That(Mathf.Min(left, right), Is.GreaterThan(3));
                Assert.That(motion.IsFootSwing(0) || motion.IsFootSwing(1), Is.False);
                if (tick > 0) { Assert.That(Quaternion.Angle(previous, motion.DesiredRelative[7]), Is.LessThan(.25f)); }
            }
            Assert.That(minDifference, Is.LessThan(-1));
            Assert.That(maxDifference, Is.GreaterThan(1));
        }

        [TestCase(0)]
        [TestCase(9)]
        [TestCase(19)]
        public void JumpDuringReversal_PreservesBothLegGoalsOnEntry(int offset)
        {
            var rig = AssetDatabase.LoadAssetAtPath<CharacterRigProfile>(R06PlayableBuilder.RigPath);
            var tuning = AssetDatabase.LoadAssetAtPath<ExperimentalMotionProfile>(R06PlayableBuilder.MotionPath);
            var bodies = Bodies(rig);
            var motion = new ProceduralMotion(rig, tuning);
            motion.Reset(bodies);
            for (var i = 0; i < 100 + offset; i++)
            {
                motion.Tick(bodies, i < 100 ? Vector2.left : Vector2.right, false, true,
                    Vector3.zero, 0, 1f / 120, true, facingIntent: Vector3.forward);
            }
            var previous = (Quaternion[])motion.DesiredRelative.Clone();
            motion.Tick(bodies, Vector2.right, true, true, Vector3.zero, 0, 1f / 120, true, facingIntent: Vector3.forward);
            Assert.That(motion.State, Is.EqualTo(ProceduralMotion.MotionState.JumpPreparation));
            foreach (var joint in new[] { 6, 7, 12, 13 })
            { Assert.That(Quaternion.Angle(previous[joint], motion.DesiredRelative[joint]), Is.LessThan(8)); }
        }

        [TestCase(0)]
        [TestCase(9)]
        [TestCase(19)]
        public void Jump_ResumesInterruptedStepFromActualPaw(int offset)
        {
            var rig = AssetDatabase.LoadAssetAtPath<CharacterRigProfile>(R06PlayableBuilder.RigPath);
            var tuning = AssetDatabase.LoadAssetAtPath<ExperimentalMotionProfile>(R06PlayableBuilder.MotionPath);
            var bodies = Bodies(rig);
            var motion = new ProceduralMotion(rig, tuning);
            motion.Reset(bodies);
            void Tick(bool jump, bool supported, float speedY = 0)
            {
                for (var i = 0; i < bodies.Length; i++)
                {
                    bodies[i].Position += Vector3.forward * (tuning.MaxSpeed / 120);
                    bodies[i].CenterOfMass = bodies[i].Position;
                    bodies[i].Velocity = Vector3.forward * tuning.MaxSpeed + Vector3.up * speedY;
                }
                motion.Tick(bodies, Vector2.up, jump, supported, Vector3.zero, 0, 1f / 120, true, facingIntent: Vector3.forward);
            }
            for (var i = 0; i < 100 + offset; i++) { Tick(false, true); }
            bodies[8].Position += Vector3.forward * .11f;
            bodies[14].Position -= Vector3.forward * .11f;
            for (var i = 0; i < 60 && motion.AcceptedJumps == 0; i++) { Tick(i == 0, true); }
            Assert.That(motion.AcceptedJumps, Is.EqualTo(1));
            var previous = motion.GaitPhase;
            for (var i = 0; i < 60; i++) { Tick(false, false, tuning.TakeoffSpeed - i * 9.81f / 120); }
            var knee = motion.DesiredRelative[7];
            Tick(false, true, -2);
            Assert.That(motion.State, Is.EqualTo(ProceduralMotion.MotionState.Landing));
            Assert.That(Mathf.Repeat(motion.GaitPhase - previous, 1), Is.GreaterThan(0).And.LessThan(.04f));
            Assert.That(Quaternion.Angle(motion.DesiredRelative[7], knee), Is.LessThan(4));
            for (var side = 0; side < 2; side++)
            {
                if (!motion.IsFootSwing(side)) { continue; }
                Assert.That(motion.FootTargetVelocities[side].magnitude, Is.LessThan(12));
            }
        }

        [Test]
        public void HingedLeg_ReconstructsReachWithoutUnsupportedKneeSwing()
        {
            var rig = AssetDatabase.LoadAssetAtPath<CharacterRigProfile>(R06PlayableBuilder.RigPath);
            foreach (var hip in new[] { 6, 12 })
            {
                var upper = rig.Bodies[hip + 1].Position - rig.Bodies[hip].Position;
                var lower = rig.Bodies[hip + 2].Position - rig.Bodies[hip + 1].Position;
                foreach (var yaw in new[] { 0f, 90f, 180f, 270f })
                {
                    var facing = Quaternion.Euler(0, yaw, 0);
                    foreach (var target in new[] { new Vector3(0, -.36f, .1f), new Vector3(.03f, -.34f, -.12f), new Vector3(0, -2, 1) })
                    {
                        var world = facing * target;
                        var rotation = JointTargetMath.SolveHingedLeg(Vector3.zero, world, facing, upper, lower, Vector3.right,
                            3, 102, out var knee, out var reachable);
                        Assert.That(Vector3.Distance(rotation * (upper + knee * lower), reachable), Is.LessThan(.0001f));
                        Assert.That(Vector3.Angle(reachable, world), Is.LessThan(.05f));
                        Assert.That(Vector3.Distance(knee * Vector3.right, Vector3.right), Is.LessThan(.0001f));
                        Assert.That(Quaternion.Angle(Quaternion.identity, knee), Is.InRange(2.99f, 102.01f));
                    }
                }
            }
        }
    }
}
