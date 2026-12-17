using System;
using NUnit.Framework;
using PawArena.Gameplay.Characters.PhysicsFirst;
using UnityEngine;
using Object = UnityEngine.Object;

namespace PawArena.Editor.PhysicsFirst.Tests
{
    public sealed class ArmAndCorrectiveTests
    {
        private ArmActionProfile _profile;
        [SetUp] public void SetUp() { _profile = ScriptableObject.CreateInstance<ArmActionProfile>(); }
        [TearDown] public void TearDown() { Object.DestroyImmediate(_profile); }
        [Test] public void Punch_LeftHandDoesNotResetRightGrip()
        {
            var left = new ArmActionState(_profile); var right = new ArmActionState(_profile);
            right.Tick(true, false, true, true, false, .02f); left.Tick(true, true, false, false, false, .02f);
            Assert.That(right.State, Is.EqualTo(ArmActionState.Phase.GrabHold)); Assert.That(left.State, Is.EqualTo(ArmActionState.Phase.PunchWindup));
            left.Tick(true, false, false, false, false, _profile.WindupSeconds + _profile.LoadingSeconds);
            Assert.That(left.State, Is.EqualTo(ArmActionState.Phase.PunchStrike));
            Assert.That(right.State, Is.EqualTo(ArmActionState.Phase.GrabHold));
        }
        [Test] public void Punch_HitWindowFollowsTheHandAndClosesOnInterruption()
        {
            var arm = new ArmActionState(_profile);
            arm.Tick(true, true, false, false, false, .01f);
            Assert.That(arm.HitWindow, Is.False);
            arm.Tick(true, false, false, false, false, _profile.WindupSeconds);
            Assert.That(arm.State, Is.EqualTo(ArmActionState.Phase.PunchLoading));
            Assert.That(arm.TryHit(1, arm.StrikeId, 10), Is.False);
            arm.Tick(true, false, false, false, false, _profile.LoadingSeconds);
            Assert.That(arm.HitWindow, Is.True);
            arm.Tick(true, false, false, false, false, _profile.StrikeSeconds);
            Assert.That(arm.State, Is.EqualTo(ArmActionState.Phase.PunchFollowThrough));
            Assert.That(arm.TryHit(1, arm.StrikeId, 2), Is.True);
            arm.Tick(true, false, false, false, false, _profile.FollowThroughSeconds);
            Assert.That(arm.State, Is.EqualTo(ArmActionState.Phase.PunchRecovery));
            Assert.That(arm.TryHit(2, arm.StrikeId, 2), Is.False);
            arm.CancelPunch();
            Assert.That(arm.Strength, Is.Zero);
            Assert.That(arm.Punching, Is.False);
        }
        [Test] public void Punch_ReachHoldEndsOnContactWithoutExtendingDamageWindow()
        {
            var profile = UnityEditor.AssetDatabase.LoadAssetAtPath<ArmActionProfile>(
                "Assets/_Project/ScriptableObjects/Characters/R06/PhysicsFirst/PlayableArms.asset");
            Assert.That(profile.PunchReachHold, Is.GreaterThan(0));
            var free = new ArmActionState(profile);
            var blocked = new ArmActionState(profile);
            foreach (var arm in new[] { free, blocked })
            {
                arm.Tick(true, true, false, false, false, .01f);
                arm.Tick(true, false, false, false, false, profile.WindupSeconds + profile.LoadingSeconds);
                if (arm == blocked) { arm.YieldToContact(); }
                arm.Tick(true, false, false, false, false, profile.StrikeSeconds + profile.FollowThroughSeconds +
                    profile.RecoverySeconds * profile.PunchReachHold * .5f);
                Assert.That(arm.State, Is.EqualTo(ArmActionState.Phase.PunchRecovery));
                Assert.That(arm.HitWindow, Is.False);
            }
            Assert.That(free.Retraction, Is.Zero);
            Assert.That(blocked.Retraction, Is.GreaterThan(0));
        }
        [Test] public void Contact_DeduplicatesActorPerStrikeAndRejectsOldSequence()
        {
            var arm = new ArmActionState(_profile);
            arm.Tick(true, true, false, false, false, .02f); arm.Tick(true, false, false, false, false, _profile.WindupSeconds + _profile.LoadingSeconds);
            Assert.That(arm.TryHit(10, arm.StrikeId, 1), Is.True);
            Assert.That(arm.TryHit(10, arm.StrikeId, 1), Is.False);
            Assert.That(arm.TryHit(11, arm.StrikeId - 1, 1), Is.False);
            Assert.That(arm.TryHit(11, arm.StrikeId, .01f), Is.False);
            Assert.That(arm.TryHit(11, arm.StrikeId, float.NaN), Is.False);
            Assert.That(arm.TryHit(11, arm.StrikeId, 1), Is.True);
        }
        [Test] public void GrabHolding_RejectsPunchAndRequiresGripForLift()
        {
            var arm = new ArmActionState(_profile);
            arm.Tick(true, true, true, true, true, .02f);
            Assert.That(arm.State, Is.EqualTo(ArmActionState.Phase.Lift)); Assert.That(arm.RejectedPunches, Is.EqualTo(1));
            arm.Tick(true, false, false, false, true, .02f);
            Assert.That(arm.State, Is.EqualTo(ArmActionState.Phase.Release));
            arm.Tick(false, false, true, false, true, .02f);
            Assert.That(arm.State, Is.EqualTo(ArmActionState.Phase.Disabled)); Assert.That(arm.Strength, Is.Zero);
        }
        [TestCase(0, 0)] [TestCase(.5f, .5f)] [TestCase(1, 1)] [TestCase(2, 1)] [TestCase(-1, 0)]
        public void SourceExpression_CosineRampMatchesRecordedDefinition(float input, float expected)
        {
            var expression = new CorrectiveExpression("(0.5-0.5*cos(pi*min(max(((1*a)-(0.00000000))/(1.00000000),0),1)))");
            Assert.That(expression.Evaluate(input), Is.EqualTo(expected).Within(.00001f));
        }
        [Test] public void SourceExpression_RejectsUnlistedFunctions()
        { Assert.Throws<FormatException>(() => new CorrectiveExpression("eval(a)")); }
        [Test] public void Stun_UsesSimulationClockAndKnockoutRequiresReset()
        {
            var body = new BodyInterruptionState();
            body.RequestStun(.1f); body.Tick(.02f);
            Assert.That(body.State, Is.EqualTo(BodyInterruptionState.Phase.Stunned));
            body.Tick(.11f); Assert.That(body.CanAct, Is.True);
            body.RequestStun(float.NaN); body.Tick(.02f); Assert.That(body.CanAct, Is.True);
            body.RequestKnockout(); body.RequestStun(.1f); body.Tick(.02f);
            body.Tick(100); Assert.That(body.State, Is.EqualTo(BodyInterruptionState.Phase.Knockout));
            body.Reset(); Assert.That(body.CanAct, Is.True);
        }
        [Test] public void SourceXyz_CompoundAndQuaternionSignPreserveMatrix()
        {
            var q = Quaternion.AngleAxis(35, Vector3.forward) * Quaternion.AngleAxis(-22, Vector3.up) * Quaternion.AngleAxis(47, Vector3.right);
            var xyz = RuntimeCorrectives.SourceXyz(Matrix4x4.Rotate(q)) * Mathf.Rad2Deg;
            Assert.That(xyz.x, Is.EqualTo(47).Within(.001)); Assert.That(xyz.y, Is.EqualTo(-22).Within(.001)); Assert.That(xyz.z, Is.EqualTo(35).Within(.001));
            var neg = new Quaternion(-q.x, -q.y, -q.z, -q.w);
            Assert.That((RuntimeCorrectives.SourceXyz(Matrix4x4.Rotate(q)) - RuntimeCorrectives.SourceXyz(Matrix4x4.Rotate(neg))).magnitude, Is.LessThan(.00001f));
        }
    }
}
