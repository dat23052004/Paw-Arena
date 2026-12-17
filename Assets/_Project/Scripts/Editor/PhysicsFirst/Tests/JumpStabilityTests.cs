using System;
using NUnit.Framework;
using PawArena.Gameplay.Characters.PhysicsFirst;
using UnityEditor;
using UnityEngine;
using Object = UnityEngine.Object;

namespace PawArena.Editor.PhysicsFirst.Tests
{
    public sealed class JumpStabilityTests
    {
        [TestCase(-.5f, 3.3f)]
        [TestCase(.4f, 3.3f)]
        [TestCase(-2f, 2f)]
        public void Takeoff_AccountsForCrouchVelocityWithinImpulseBudget(float verticalSpeed, float expectedSpeed)
        {
            var rig = AssetDatabase.LoadAssetAtPath<CharacterRigProfile>(R06PlayableBuilder.RigPath);
            using var baseline = new MotionBaseline();
            var data = new SerializedObject(baseline.Profile);
            data.FindProperty("_takeoffSpeed").floatValue = 3.3f;
            data.FindProperty("_jumpImpulseCap").floatValue = 48;
            data.ApplyModifiedPropertiesWithoutUndo();
            var bodies = new MotionBodyState[15];
            for (var i = 0; i < bodies.Length; i++)
            {
                bodies[i] = new MotionBodyState { Position = rig.Bodies[i].Position, CenterOfMass = rig.Bodies[i].Position,
                    Rotation = Quaternion.identity, Velocity = Vector3.up * verticalSpeed };
            }
            var motion = new ProceduralMotion(rig, baseline.Profile);
            motion.Reset(bodies);
            motion.Tick(bodies, Vector2.zero, true, true, Vector3.zero, 0, .01f, true);
            Assert.That(verticalSpeed + motion.LaunchImpulse / 12, Is.EqualTo(expectedSpeed).Within(.001f));
            Assert.That(motion.LaunchImpulse, Is.LessThanOrEqualTo(baseline.Profile.JumpImpulseCap));
        }

        [TestCase(0f)]
        [TestCase(3f)]
        public void JumpTuck_FollowsVerticalSpeedPastCooldownAndClearsOnLanding(float travelSpeed)
        {
            var rig = AssetDatabase.LoadAssetAtPath<CharacterRigProfile>(R06PlayableBuilder.RigPath);
            using var baseline = new MotionBaseline();
            var profile = baseline.Profile;
            var data = new SerializedObject(profile);
            data.FindProperty("_useStableAirPose").boolValue = true;
            data.FindProperty("_preserveJumpMovement").boolValue = true;
            data.FindProperty("_movingAirKneeDegrees").floatValue = 22;
            data.FindProperty("_jumpTuckDegrees").floatValue = 32;
            data.FindProperty("_takeoffSpeed").floatValue = 5;
            data.FindProperty("_jumpImpulseCap").floatValue = 60;
            data.ApplyModifiedPropertiesWithoutUndo();
            var bodies = new MotionBodyState[15];
            for (var i = 0; i < bodies.Length; i++)
            {
                bodies[i] = new MotionBodyState { Position = rig.Bodies[i].Position, CenterOfMass = rig.Bodies[i].Position,
                    Rotation = Quaternion.identity, Velocity = Vector3.forward * travelSpeed };
            }
            var motion = new ProceduralMotion(rig, profile);
            motion.Reset(bodies);
            motion.Tick(bodies, Vector2.zero, true, true, Vector3.zero, 0, .01f, true);
            Assert.That(motion.AcceptedJumps, Is.EqualTo(1));
            float Sample(float verticalSpeed, bool grounded = false)
            {
                for (var i = 0; i < bodies.Length; i++) { bodies[i].Velocity.y = verticalSpeed; }
                motion.Tick(bodies, Vector2.zero, false, grounded, Vector3.zero, 0, .01f, true);
                return Quaternion.Angle(Quaternion.identity, motion.DesiredRelative[7]);
            }

            var extended = Sample(5);
            for (var i = 1; i < 50; i++) { Sample(5 - i * .1f); }
            var apex = Sample(0);
            Assert.That(apex, Is.GreaterThan(extended + 20));
            Assert.That(Quaternion.Angle(Quaternion.identity, motion.DesiredRelative[13]), Is.EqualTo(apex).Within(.5f));
            Assert.That(Sample(-4.9f), Is.EqualTo(extended).Within(1));
            Sample(0, true);
            Assert.That(Sample(0), Is.EqualTo(extended).Within(1), "Walking off an edge must not reapply a previous jump's tuck.");
        }

        [Test]
        public void RunningJump_LoadsBothKneesExtendsThenTucksWithoutRelaunching()
        {
            var rig = AssetDatabase.LoadAssetAtPath<CharacterRigProfile>(R06PlayableBuilder.RigPath);
            var tuning = AssetDatabase.LoadAssetAtPath<ExperimentalMotionProfile>(R06PlayableBuilder.MotionPath);
            var bodies = new MotionBodyState[15];
            for (var i = 0; i < bodies.Length; i++)
            {
                bodies[i] = new MotionBodyState { Position = rig.Bodies[i].Position, CenterOfMass = rig.Bodies[i].Position,
                    Rotation = Quaternion.identity, Velocity = Vector3.forward * tuning.MaxSpeed };
            }
            bodies[8].Position += Vector3.forward * .15f;
            bodies[14].Position -= Vector3.forward * .09f;
            var motion = new ProceduralMotion(rig, tuning);
            motion.Reset(bodies);
            const float dt = 1f / 120;
            void Tick(bool jump, bool supported, float verticalSpeed = 0)
            {
                for (var i = 0; i < bodies.Length; i++) { bodies[i].Velocity.y = verticalSpeed; }
                motion.Tick(bodies, Vector2.up, jump, supported, Vector3.zero, 0, dt, true, facingIntent: Vector3.forward);
            }
            float Bend(int index) => Quaternion.Angle(Quaternion.identity, motion.DesiredRelative[index]);
            for (var tick = 0; tick < 100; tick++) { Tick(false, true); }
            for (var tick = 0; tick < Mathf.CeilToInt(tuning.JumpCrouchSeconds / dt) - 1; tick++) { Tick(true, true); }
            Assert.That(motion.State, Is.EqualTo(ProceduralMotion.MotionState.JumpPreparation));
            var loaded = Mathf.Min(Bend(7), Bend(13));
            Assert.That(loaded, Is.EqualTo(tuning.RunningJumpCrouchKneeDegrees).Within(1));
            Tick(true, true);
            Assert.That(motion.LaunchImpulse, Is.GreaterThan(0));
            Tick(true, false, tuning.TakeoffSpeed * .85f);
            var extended = Mathf.Max(Bend(7), Bend(13));
            Assert.That(extended, Is.LessThan(loaded - 20));
            Tick(true, false);
            Assert.That(Mathf.Min(Bend(7), Bend(13)), Is.GreaterThan(extended + 20));
            Tick(true, false, -tuning.TakeoffSpeed);
            Assert.That(motion.AcceptedJumps, Is.EqualTo(1));
            Assert.That(motion.LaunchImpulse, Is.Zero);
        }

        [Test]
        public void RunningJump_KeepsPlanarIntentThroughPreparationFlightAndLanding()
        {
            var rig = AssetDatabase.LoadAssetAtPath<CharacterRigProfile>(R06PlayableBuilder.RigPath);
            var tuning = Object.Instantiate(AssetDatabase.LoadAssetAtPath<ExperimentalMotionProfile>(R06PlayableBuilder.MotionPath));
            try
            {
                var data = new SerializedObject(tuning);
                data.FindProperty("_useStandingPose").boolValue = true;
                data.FindProperty("_useContinuousGait").boolValue = true;
                data.FindProperty("_preserveJumpMovement").boolValue = true;
                data.FindProperty("_maxSpeed").floatValue = 3;
                data.FindProperty("_jumpCrouchSeconds").floatValue = .12f;
                data.FindProperty("_jumpCrouchKneeDegrees").floatValue = 50;
                data.FindProperty("_landingGaitSeconds").floatValue = .12f;
                data.ApplyModifiedPropertiesWithoutUndo();
                foreach (var input in new[] { Vector2.up, Vector2.down, Vector2.left, Vector2.right })
                {
                    var direction = new Vector3(input.x, 0, input.y);
                    var bodies = new MotionBodyState[15];
                    for (var i = 0; i < bodies.Length; i++)
                    { bodies[i] = new MotionBodyState { Position = rig.Bodies[i].Position, CenterOfMass = rig.Bodies[i].Position, Rotation = Quaternion.identity, Velocity = direction * 2.4f }; }
                    var motion = new ProceduralMotion(rig, tuning); motion.Reset(bodies);
                    for (var tick = 0; tick < 120; tick++)
                    { motion.Tick(bodies, input, false, true, Vector3.zero, 0, .01f, true, facingIntent: Vector3.forward); }
                    var impulses = 0;
                    for (var tick = 0; tick < 20; tick++)
                    {
                        motion.Tick(bodies, input, tick == 0 || tick == 4, impulses == 0, Vector3.zero, 0, .01f, true, facingIntent: Vector3.forward);
                        if (motion.LaunchImpulse > 0) { impulses++; }
                        Assert.That(Vector3.Dot(motion.MotorForce, direction), Is.GreaterThanOrEqualTo(0), "Jump must not brake the held movement input.");
                        Assert.That(motion.MotorForce.y, Is.Zero);
                    }
                    Assert.That(impulses, Is.EqualTo(1));
                    for (var tick = 0; tick < 30; tick++)
                    { motion.Tick(bodies, input, false, false, Vector3.zero, 0, .01f, true, facingIntent: Vector3.forward); }
                    motion.Tick(bodies, input, false, true, Vector3.zero, 0, .01f, true, facingIntent: Vector3.forward);
                    Assert.That(Vector3.Dot(motion.MotorForce, direction), Is.GreaterThan(0), "Landing gait blend must not brake the requested horizontal pace.");
                    Assert.That(motion.SwingMuscleStrength, Is.LessThan(1), "Leg touchdown still blends in.");
                }
            }
            finally { Object.DestroyImmediate(tuning); }
        }

        [Test]
        public void Preparation_BendsBothKneesBeforeOneBoundedLaunch_ExtraEdgesDoNotRestartIt()
        {
            var rig = AssetDatabase.LoadAssetAtPath<CharacterRigProfile>(R06PlayableBuilder.RigPath);
            var tuning = MotionBaseline.Create();
            try
            {
                var serialized = new SerializedObject(tuning);
                serialized.FindProperty("_useStandingPose").boolValue = true;
                serialized.FindProperty("_jumpCrouchSeconds").floatValue = .24f;
                serialized.FindProperty("_jumpCrouchKneeDegrees").floatValue = 60;
                serialized.ApplyModifiedPropertiesWithoutUndo();
                var bodies = new MotionBodyState[15];
                for (var i = 0; i < bodies.Length; i++)
                { bodies[i] = new MotionBodyState { Position = rig.Bodies[i].Position, CenterOfMass = rig.Bodies[i].Position, Rotation = Quaternion.identity }; }
                var motion = new ProceduralMotion(rig, tuning); motion.Reset(bodies);
                motion.Tick(bodies, Vector2.zero, false, true, Vector3.zero, 0, .02f, true);
                var idleKnee = motion.DesiredRelative[7];
                for (var i = 0; i < 10; i++)
                {
                    motion.Tick(bodies, Vector2.up, i == 0 || i == 4, true, Vector3.zero, 0, .02f, true);
                    Assert.That(motion.State, Is.EqualTo(ProceduralMotion.MotionState.JumpPreparation));
                    Assert.That(motion.LaunchImpulse, Is.Zero);
                    Assert.That(motion.IsFootSwing(0) || motion.IsFootSwing(1), Is.False);
                }
                Assert.That(Quaternion.Angle(idleKnee, motion.DesiredRelative[7]), Is.GreaterThan(25));
                Assert.That(Quaternion.Angle(motion.DesiredRelative[7], motion.DesiredRelative[13]), Is.LessThan(1));
                var impulseCount = 0;
                for (var i = 0; i < 5; i++)
                {
                    motion.Tick(bodies, Vector2.zero, false, true, Vector3.zero, 0, .02f, true);
                    if (motion.LaunchImpulse > 0) { impulseCount++; }
                    Assert.That(motion.LaunchImpulse, Is.LessThanOrEqualTo(tuning.JumpImpulseCap));
                }
                Assert.That(impulseCount, Is.EqualTo(1)); Assert.That(motion.AcceptedJumps, Is.EqualTo(1));
                Assert.That(motion.RejectedJumps, Is.EqualTo(1));
                Assert.That(motion.MotorForce.y, Is.Zero);
            }
            finally { Object.DestroyImmediate(tuning); }
        }

        [Test]
        public void Preparation_CancelsOnLostSupportOrDisabledMotion()
        {
            var rig = AssetDatabase.LoadAssetAtPath<CharacterRigProfile>(R06PlayableBuilder.RigPath);
            var tuning = MotionBaseline.Create();
            try
            {
                var serialized = new SerializedObject(tuning);
                serialized.FindProperty("_useStandingPose").boolValue = true;
                serialized.FindProperty("_jumpCrouchSeconds").floatValue = .24f;
                serialized.ApplyModifiedPropertiesWithoutUndo();
                var bodies = new MotionBodyState[15];
                for (var i = 0; i < bodies.Length; i++)
                { bodies[i] = new MotionBodyState { Position = rig.Bodies[i].Position, CenterOfMass = rig.Bodies[i].Position, Rotation = Quaternion.identity }; }
                foreach (var loseSupport in new[] { true, false })
                {
                    var motion = new ProceduralMotion(rig, tuning); motion.Reset(bodies);
                    motion.Tick(bodies, Vector2.zero, true, true, Vector3.zero, 0, .02f, true);
                    motion.Tick(bodies, Vector2.zero, false, !loseSupport, Vector3.zero, 0, .02f, loseSupport);
                    for (var i = 0; i < 30; i++)
                    { motion.Tick(bodies, Vector2.zero, false, true, Vector3.zero, 0, .02f, true); Assert.That(motion.LaunchImpulse, Is.Zero); }
                    Assert.That(motion.AcceptedJumps, Is.Zero);
                }
            }
            finally { Object.DestroyImmediate(tuning); }
        }

        [Test]
        public void AirPose_LevelsSolesWithoutLiftingBodiesOrTwistingHipsTowardInput()
        {
            var rig = AssetDatabase.LoadAssetAtPath<CharacterRigProfile>(R06PlayableBuilder.RigPath);
            var tuning = Object.Instantiate(AssetDatabase.LoadAssetAtPath<ExperimentalMotionProfile>(R06PlayableBuilder.MotionPath));
            try
            {
                var serialized = new SerializedObject(tuning);
                serialized.FindProperty("_useStableAirPose").boolValue = true;
                serialized.FindProperty("_standingKneeDegrees").floatValue = 5;
                serialized.ApplyModifiedPropertiesWithoutUndo();
                var bodies = new MotionBodyState[15];
                var yaw = Quaternion.Euler(0, 30, 0);
                for (var i = 0; i < bodies.Length; i++)
                {
                    bodies[i] = new MotionBodyState { Position = yaw * rig.Bodies[i].Position + Vector3.up,
                        CenterOfMass = yaw * rig.Bodies[i].Position + Vector3.up, Rotation = yaw };
                }
                bodies[0].Rotation = yaw * Quaternion.Euler(10, 0, 5);
                bodies[7].Rotation = bodies[13].Rotation = yaw * Quaternion.Euler(12, 0, 0);
                var motion = new ProceduralMotion(rig, tuning); motion.Reset(bodies);
                motion.Tick(bodies, Vector2.left, false, false, Vector3.zero, 0, .02f, true);
                foreach (var foot in new[] { 8, 14 })
                {
                    var sole = bodies[foot - 1].Rotation * motion.DesiredRelative[foot];
                    Assert.That(Vector3.Angle(sole * Vector3.up, Vector3.up), Is.LessThan(.1f));
                }
                Assert.That(motion.MotorForce.y, Is.Zero);
                Assert.That(motion.LaunchImpulse, Is.Zero);
                var leftHip = motion.DesiredRelative[6]; var rightHip = motion.DesiredRelative[12];
                for (var step = 0; step < 60; step++)
                { motion.Tick(bodies, Vector2.right, false, false, Vector3.zero, 0, .02f, true); }
                Assert.That(Quaternion.Angle(leftHip, motion.DesiredRelative[6]), Is.LessThan(.1f));
                Assert.That(Quaternion.Angle(rightHip, motion.DesiredRelative[12]), Is.LessThan(.1f));
                for (var i = 0; i < bodies.Length; i++)
                { Assert.That(Vector3.Distance(bodies[i].Position, yaw * rig.Bodies[i].Position + Vector3.up), Is.LessThan(.0001f)); }
            }
            finally { Object.DestroyImmediate(tuning); }
        }

        [Test]
        public void AirFractions_PreserveLegacyDefaultsAndRejectInvalidBudgets()
        {
            using var reference = new MotionBaseline();
            var original = reference.Profile;
            Assert.That(original.AirLegStrength, Is.EqualTo(.4f));
            Assert.That(original.AirYawBalanceFraction, Is.EqualTo(.1f));
            Assert.That(original.UseStableAirPose, Is.False);
            Assert.That(original.AirTurnRadiansPerSecond, Is.EqualTo(2));
            Assert.That(original.GroundTurnRadiansPerSecond, Is.EqualTo(2));
            Assert.That(original.HeadingStiffness, Is.EqualTo(25));
            Assert.That(original.HeadingDamping, Is.EqualTo(6));
            Assert.That(original.JumpCrouchSeconds, Is.Zero);
            Assert.That(original.JumpBrakingResponseSeconds, Is.Zero);
            Assert.That(original.LandingGaitSeconds, Is.Zero);
            Assert.That(original.LevelMovingSoles, Is.False);
            Assert.That(original.SwingFootVelocityTracking, Is.Zero);

            var tuning = Object.Instantiate(original);
            try
            {
                foreach (var name in new[] { "_airLegStrength", "_airYawBalanceFraction", "_swingFootVelocityTracking" })
                {
                    foreach (var value in new[] { -.1f, 1.1f, float.NaN })
                    {
                        var serialized = new SerializedObject(tuning);
                        serialized.FindProperty(name).floatValue = value; serialized.ApplyModifiedPropertiesWithoutUndo();
                        Assert.Throws<InvalidOperationException>(() => tuning.Validate());
                        serialized.FindProperty(name).floatValue = .4f; serialized.ApplyModifiedPropertiesWithoutUndo();
                    }
                }
            }
            finally { Object.DestroyImmediate(tuning); }
        }

        [Test]
        public void MovingSoles_UseActualShinDuringBothAlternatingSwings()
        {
            var rig = AssetDatabase.LoadAssetAtPath<CharacterRigProfile>(R06PlayableBuilder.RigPath);
            var tuning = Object.Instantiate(AssetDatabase.LoadAssetAtPath<ExperimentalMotionProfile>(R06PlayableBuilder.MotionPath));
            try
            {
                var serialized = new SerializedObject(tuning);
                serialized.FindProperty("_levelMovingSoles").boolValue = true;
                serialized.ApplyModifiedPropertiesWithoutUndo();
                var bodies = new MotionBodyState[15];
                for (var i = 0; i < bodies.Length; i++)
                { bodies[i] = new MotionBodyState { Position = rig.Bodies[i].Position, CenterOfMass = rig.Bodies[i].Position, Rotation = Quaternion.identity }; }
                bodies[7].Rotation = Quaternion.Euler(12, 0, 0); bodies[13].Rotation = Quaternion.Euler(-10, 0, 0);
                var motion = new ProceduralMotion(rig, tuning); motion.Reset(bodies);
                var leftSwung = false; var rightSwung = false;
                for (var i = 0; i < 100; i++)
                {
                    motion.Tick(bodies, Vector2.up, false, true, Vector3.zero, 0, .02f, true);
                    leftSwung |= motion.IsFootSwing(0); rightSwung |= motion.IsFootSwing(1);
                    foreach (var foot in new[] { 8, 14 })
                    { Assert.That(Vector3.Angle(bodies[foot - 1].Rotation * motion.DesiredRelative[foot] * Vector3.up, Vector3.up), Is.LessThan(.1f)); }
                }
                Assert.That(leftSwung && rightSwung, Is.True);
            }
            finally { Object.DestroyImmediate(tuning); }
        }

        [Test]
        public void GroundTurnAndHeading_RejectInvalidTuning()
        {
            var tuning = Object.Instantiate(AssetDatabase.LoadAssetAtPath<ExperimentalMotionProfile>(R06PlayableBuilder.MotionPath));
            try
            {
                foreach (var value in new[] { 0, -1, float.NaN, float.PositiveInfinity })
                {
                    var serialized = new SerializedObject(tuning);
                    serialized.FindProperty("_groundTurnRadiansPerSecond").floatValue = value;
                    serialized.ApplyModifiedPropertiesWithoutUndo();
                    Assert.Throws<InvalidOperationException>(() => tuning.Validate());
                }
                var valid = new SerializedObject(tuning);
                valid.FindProperty("_groundTurnRadiansPerSecond").floatValue = 2; valid.ApplyModifiedPropertiesWithoutUndo();
                foreach (var name in new[] { "_headingStiffness", "_headingDamping", "_jumpBrakingResponseSeconds" })
                {
                    foreach (var value in new[] { -1, float.NaN, float.PositiveInfinity })
                    {
                        var serialized = new SerializedObject(tuning);
                        serialized.FindProperty(name).floatValue = value; serialized.ApplyModifiedPropertiesWithoutUndo();
                        Assert.Throws<InvalidOperationException>(() => tuning.Validate());
                        serialized.FindProperty(name).floatValue = 6; serialized.ApplyModifiedPropertiesWithoutUndo();
                    }
                }
            }
            finally { Object.DestroyImmediate(tuning); }
        }

        [Test]
        public void LandingBlend_ReducesInitialMotorDemandThenRestoresPace_AndResetClearsIt()
        {
            var rig = AssetDatabase.LoadAssetAtPath<CharacterRigProfile>(R06PlayableBuilder.RigPath);
            var original = MotionBaseline.Create();
            var baseline = new SerializedObject(original);
            baseline.FindProperty("_motorIntegralGain").floatValue = 0;
            baseline.ApplyModifiedPropertiesWithoutUndo();
            var tuning = Object.Instantiate(original);
            try
            {
                var serialized = new SerializedObject(tuning);
                serialized.FindProperty("_landingGaitSeconds").floatValue = .18f;
                serialized.ApplyModifiedPropertiesWithoutUndo();
                var bodies = new MotionBodyState[15];
                for (var i = 0; i < bodies.Length; i++)
                { bodies[i] = new MotionBodyState { Position = rig.Bodies[i].Position, CenterOfMass = rig.Bodies[i].Position, Rotation = Quaternion.identity }; }
                var blended = new ProceduralMotion(rig, tuning); blended.Reset(bodies);
                var immediate = new ProceduralMotion(rig, original); immediate.Reset(bodies);
                for (var step = 0; step < 60; step++)
                {
                    blended.Tick(bodies, Vector2.up, false, false, Vector3.zero, 0, .02f, true);
                    immediate.Tick(bodies, Vector2.up, false, false, Vector3.zero, 0, .02f, true);
                }
                blended.Tick(bodies, Vector2.up, false, true, Vector3.zero, 0, .02f, true);
                immediate.Tick(bodies, Vector2.up, false, true, Vector3.zero, 0, .02f, true);
                Assert.That(blended.MotorForce.magnitude, Is.LessThan(immediate.MotorForce.magnitude * .1f));
                Assert.That(blended.SwingMuscleStrength, Is.LessThan(.1f));
                var previous = blended.MotorForce.magnitude;
                for (var step = 0; step < 10; step++)
                {
                    blended.Tick(bodies, Vector2.up, false, true, Vector3.zero, 0, .02f, true);
                    Assert.That(blended.MotorForce.magnitude, Is.GreaterThanOrEqualTo(previous - .001f));
                    previous = blended.MotorForce.magnitude;
                }
                Assert.That(blended.MotorForce.magnitude, Is.EqualTo(immediate.MotorForce.magnitude).Within(.001f));
                Assert.That(blended.SwingMuscleStrength, Is.EqualTo(1));
                blended.Reset(bodies); immediate.Reset(bodies);
                blended.Tick(bodies, Vector2.up, false, true, Vector3.zero, 0, .02f, true);
                immediate.Tick(bodies, Vector2.up, false, true, Vector3.zero, 0, .02f, true);
                Assert.That(blended.MotorForce, Is.EqualTo(immediate.MotorForce));
                foreach (var invalid in new[] { -.1f, .51f, float.NaN, float.PositiveInfinity })
                {
                    serialized.Update(); serialized.FindProperty("_landingGaitSeconds").floatValue = invalid;
                    serialized.ApplyModifiedPropertiesWithoutUndo();
                    Assert.Throws<InvalidOperationException>(() => tuning.Validate());
                }
            }
            finally { Object.DestroyImmediate(tuning); Object.DestroyImmediate(original); }
        }

        [Test]
        public void RunningPreparation_ResolvesStaggeredFeetFromOneHipLoweringDistance()
        {
            var rig = AssetDatabase.LoadAssetAtPath<CharacterRigProfile>(R06PlayableBuilder.RigPath);
            var tuning = MotionBaseline.Create();
            try
            {
                var serialized = new SerializedObject(tuning);
                serialized.FindProperty("_useStandingPose").boolValue = true;
                serialized.FindProperty("_jumpCrouchSeconds").floatValue = .28f;
                serialized.FindProperty("_jumpCrouchKneeDegrees").floatValue = 65;
                serialized.ApplyModifiedPropertiesWithoutUndo();
                var bodies = new MotionBodyState[15];
                for (var i = 0; i < bodies.Length; i++)
                { bodies[i] = new MotionBodyState { Position = rig.Bodies[i].Position, CenterOfMass = rig.Bodies[i].Position, Rotation = Quaternion.identity }; }
                bodies[8].Position += Vector3.forward * .15f; bodies[14].Position -= Vector3.forward * .03f;
                var motion = new ProceduralMotion(rig, tuning); motion.Reset(bodies);
                for (var i = 0; i < 11; i++) { motion.Tick(bodies, Vector2.up, i == 0, true, Vector3.zero, 0, .02f, true); }
                Assert.That(motion.State, Is.EqualTo(ProceduralMotion.MotionState.JumpPreparation));
                var heightCorrections = new float[2];
                for (var side = 0; side < 2; side++)
                {
                    var hip = side == 0 ? 6 : 12; var knee = hip + 1; var foot = hip + 2;
                    var upper = motion.DesiredRelative[hip]; var lower = upper * motion.DesiredRelative[knee];
                    var predicted = bodies[hip].Position + upper * (rig.Bodies[knee].Position - rig.Bodies[hip].Position) +
                        lower * (rig.Bodies[foot].Position - rig.Bodies[knee].Position);
                    var correction = predicted - motion.FootTargets[side];
                    Assert.That(Vector3.ProjectOnPlane(correction, Vector3.up).magnitude, Is.LessThan(.01f));
                    heightCorrections[side] = correction.y;
                }
                Assert.That(Mathf.Abs(heightCorrections[0] - heightCorrections[1]), Is.LessThan(.01f));
                Assert.That(heightCorrections[0], Is.GreaterThan(.02f));
            }
            finally { Object.DestroyImmediate(tuning); }
        }
    }
}
