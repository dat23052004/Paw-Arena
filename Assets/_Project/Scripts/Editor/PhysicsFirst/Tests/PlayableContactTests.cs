using System.Collections;
using System.Linq;
using NUnit.Framework;
using PawArena.Gameplay.Combat;
using PawArena.Gameplay.Characters.PhysicsFirst;
using UnityEditor;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace PawArena.Editor.PhysicsFirst.Tests
{
    public sealed class PlayableContactTests
    {
        // Collision callbacks require Play Mode. Step a local scene so no controller,
        // camera or default-world physics can move the actors between assertions.
        [UnityTest] public IEnumerator Playable_MovementAndContactCombat()
        {
            yield return new EnterPlayMode();
            var scene = SceneManager.CreateScene("PlayableChecks", new CreateSceneParameters(LocalPhysicsMode.Physics3D));
            var floor = GameObject.CreatePrimitive(PrimitiveType.Cube);
            SceneManager.MoveGameObjectToScene(floor, scene);
            floor.transform.position = Vector3.down * .1f;
            floor.transform.localScale = new Vector3(60, .2f, 60);
            var a = Spawn("Assets/_Project/Prefabs/Player/PF_Player.prefab");
            var b = Spawn("Assets/_Project/Prefabs/Bots/PF_Bot.prefab");
            var rig = a.GetComponent<PlayableActor>();
            var other = b.GetComponent<PlayableActor>();
            var combat = a.GetComponent<CatPlayerCombat>();
            var effects = a.GetComponent<CatCombatEffects>();
            // Match Main's scene-local physics rate, including recovery and joint drives.
            floor.AddComponent<PlayablePhysicsSettings>();
            var dt = Time.fixedDeltaTime;
            ResetPair(10);
            var generation = rig.Simulation.Generation;
            a.Motor.SubmitFacing(Vector3.forward);
            foreach (var direction in new[] { Vector3.forward, Vector3.right, Vector3.back, Vector3.left })
            {
                a.Motor.Submit(direction, false);
                Tick(1);
                Assert.That(Vector3.Dot(a.Body.linearVelocity, direction), Is.GreaterThan(a.Motor.RunSpeed * .65f));
                Assert.That(Vector3.Dot(a.Body.rotation * Vector3.forward, Vector3.forward), Is.GreaterThan(.85f));
            }
            a.Motor.Submit(Vector3.forward, true);
            Tick(.3f);
            a.Motor.Submit(Vector3.forward, true);
            Tick(1.1f);
            Assert.That(rig.Simulation.Motion.AcceptedJumps, Is.EqualTo(1));
            Assert.That(a.Motor.Grounded, Is.True);
            Assert.That(rig.Simulation.Generation, Is.EqualTo(generation));
            // A player waits on the floor for a fresh Jump edge. The same edge
            // must never launch a second, airborne jump once the feet touch down.
            ResetPair(10);
            foreach (var side in new[] { Vector3.right, Vector3.left, Vector3.forward, Vector3.back })
            {
                rig.Simulation.ResetPhysicalState(Vector3.up * 1.24f, Quaternion.AngleAxis(90, side));
                var fallGeneration = rig.Simulation.Generation;
                Tick(3);
                Assert.That(rig.Simulation.Motion.State, Is.EqualTo(ProceduralMotion.MotionState.Falling));
                a.Motor.Submit(Vector3.zero, true);
                Tick(3);
                Assert.That(rig.Simulation.Motion.HasFallen, Is.False);
                Assert.That(rig.Simulation.Motion.AcceptedJumps, Is.Zero);
                Assert.That(a.Motor.Grounded, Is.True);
                Assert.That(rig.Simulation.Generation, Is.EqualTo(fallGeneration));
            }
            // Run at full speed before each reversal. Exercise fast alternations,
            // airborne steering and a boosted sprint without resetting the rig.
            ResetPair(20);
            var runSpeed = a.Motor.RunSpeed;
            Assert.That(runSpeed, Is.EqualTo(3.5f).Within(.001f));
            generation = rig.Simulation.Generation;
            a.Motor.SubmitFacing(Vector3.forward);
            foreach (var direction in new[] { Vector3.forward, Vector3.back, Vector3.right, Vector3.left })
            {
                a.Motor.Submit(direction, false);
                Tick(.4f);
                Assert.That(Vector3.Dot(a.Body.linearVelocity, direction), Is.GreaterThan(runSpeed * .85f));
                Tick(.6f);
                Assert.That(Vector3.Dot(a.Body.linearVelocity, direction), Is.GreaterThan(runSpeed * .9f));
            }
            a.Motor.Submit(Vector3.zero, false);
            Tick(.3f);
            Assert.That(a.Motor.PlanarSpeed, Is.LessThan(.5f));
            var sequence = new[] { Vector3.forward, Vector3.back, Vector3.left, Vector3.right };
            for (var j = 0; j < 32; j++)
            {
                if (j == 20) { a.ApplyBuff(CatCombatAbility.Catnip, 2); }
                a.Motor.Submit(sequence[j % 4], j % 3 == 1);
                Tick(.32f);
                Assert.That(rig.Simulation.Motion.HasFallen, Is.False);
            }
            a.Motor.Submit(Vector3.zero, false);
            Tick(1);
            Assert.That(a.Motor.Grounded, Is.True);
            Assert.That(rig.Simulation.Motion.AcceptedJumps, Is.GreaterThan(5));
            Assert.That(rig.Simulation.Generation, Is.EqualTo(generation));
            // At a sprint, the punch must still
            // extend in front of the torso while the character keeps moving.
            ResetPair(20);
            a.Motor.SubmitFacing(Vector3.forward);
            a.Motor.Submit(Vector3.forward, false);
            Tick(.8f);
            Assert.That(a.Motor.PlanarSpeed, Is.GreaterThan(runSpeed * .85f));
            combat.RequestAttack();
            Tick(.28f);
            var torso = rig.Simulation.GetPhysicalBodyPose(1);
            Assert.That(rig.Simulation.Arm(0).State, Is.EqualTo(ArmActionState.Phase.PunchStrike));
            Assert.That(Vector3.Dot(rig.Simulation.HandTarget(0) - torso.position, torso.rotation * Vector3.forward),
                Is.GreaterThan(.35f));
            var anchorHeight = rig.CameraFollowPosition.y;
            for (var i = 0; i < 24; i++)
            {
                Tick(2 * dt);
                Assert.That(Mathf.Abs(rig.CameraFollowPosition.y - anchorHeight), Is.LessThan(.025f),
                    "A free arm swing on flat ground must not lift the camera.");
            }
            a.Motor.Submit(Vector3.back, true);
            Tick(1.2f);
            Assert.That(rig.Simulation.Motion.HasFallen, Is.False);
            ResetPair(20);
            Assert.That(combat.RequestPunch(1), Is.True);
            Assert.That(combat.RequestPunch(0), Is.False);
            Tick(dt);
            Assert.That(rig.Simulation.Arm(1).State, Is.EqualTo(ArmActionState.Phase.PunchWindup));
            Tick(.13f);
            Assert.That(combat.RequestPunch(1), Is.False);
            Assert.That(combat.RequestPunch(0), Is.False);
            Assert.That(rig.Simulation.Arm(1).State, Is.EqualTo(ArmActionState.Phase.PunchLoading));
            a.SetPhase(CatCombatPhase.HitStun, .2f);
            Tick(dt);
            Assert.That(rig.Simulation.Arm(0).Punching || rig.Simulation.Arm(1).Punching, Is.False);
            ResetPair(20);
            var startCenter = rig.Simulation.Motion.CenterOfMass;
            combat.RequestAttack(repeatWhileHeld: true);
            var shortest = int.MaxValue;
            var longest = 0;
            var high = -1f;
            var low = 1f;
            var leftStart = rig.Simulation.Arm(0).StrikeId;
            var rightStart = rig.Simulation.Arm(1).StrikeId;
            Tick(dt);
            for (var strike = 0; strike < 6; strike++)
            {
                var side = strike % 2;
                var upper = side == 0 ? 3 : 9;
                var arm = rig.Simulation.Arm(side);
                var otherArm = rig.Simulation.Arm(1 - side);
                float Depth(int bone) => rig.Simulation.GetPhysicalBodyPose(bone).position.z -
                    rig.Simulation.GetPhysicalBodyPose(0).position.z;
                Assert.That(arm.State, Is.EqualTo(ArmActionState.Phase.PunchWindup));
                if (strike > 0) { Assert.That(otherArm.State, Is.EqualTo(ArmActionState.Phase.PunchRecovery)); }
                if (strike == 5) { combat.SetAttackHeld(false); }
                var rearShoulder = Depth(upper);
                var startWrist = Depth(upper + 2);
                var rearWrist = startWrist;
                var ticks = 1;
                while (arm.State != ArmActionState.Phase.PunchStrike && ticks * dt < .27f)
                {
                    Tick(dt);
                    ticks++;
                    rearShoulder = Mathf.Min(rearShoulder, Depth(upper));
                    rearWrist = Mathf.Min(rearWrist, Depth(upper + 2));
                }
                Assert.That(startWrist - rearWrist, Is.GreaterThan(.025f), $"Drawback on punch {strike + 1}");
                Assert.That(arm.State, Is.EqualTo(ArmActionState.Phase.PunchStrike));
                Assert.That(otherArm.HitWindow, Is.False);
                var slip = Vector3.ProjectOnPlane(rig.Simulation.Motion.CenterOfMass - startCenter, Vector3.up);
                Assert.That(slip.magnitude, Is.LessThan(.07f), "Punching in place must not walk the actor away.");
                var peakHeight = -1f;
                var furthest = 0f;
                var inwardAtReach = 0f;
                var centerGap = 0f;
                var straightTicks = 0;
                var reachTicks = 0;
                var longestReach = 0;
                var inwardSign = side == 0 ? 1f : -1f;
                var frontShoulder = rearShoulder;
                var minBend = 180f;
                var loadedBend = ElbowBend(side);
                while (arm.Punching && otherArm.State != ArmActionState.Phase.PunchWindup && ticks * dt < .72f)
                {
                    Tick(dt);
                    ticks++;
                    Assert.That(arm.HitWindow && otherArm.HitWindow, Is.False);
                    var bend = ElbowBend(side);
                    // Count sustained reach beyond the damage window, in the pelvis frame.
                    reachTicks = bend < 5f && Depth(upper + 2) > .94f ? reachTicks + 1 : 0;
                    longestReach = Mathf.Max(longestReach, reachTicks);
                    if (!arm.HitWindow) { continue; }
                    // ResetPair faces +Z. Test the physical wrist independently of chest rotation.
                    var offset = rig.Simulation.GetPhysicalBodyPose(upper + 2).position -
                        rig.Simulation.GetPhysicalBodyPose(upper).position;
                    frontShoulder = Mathf.Max(frontShoulder, Depth(upper));
                    if (offset.z > furthest)
                    {
                        furthest = offset.z;
                        inwardAtReach = offset.x * inwardSign;
                        centerGap = (rig.Simulation.GetPhysicalBodyPose(0).position.x -
                            rig.Simulation.GetPhysicalBodyPose(upper + 2).position.x) * inwardSign;
                    }
                    peakHeight = Mathf.Max(peakHeight, offset.y);
                    if (bend < 8) { straightTicks++; }
                    minBend = Mathf.Min(minBend, bend);
                }
                high = Mathf.Max(high, peakHeight);
                low = Mathf.Min(low, peakHeight);
                if (strike < 5)
                {
                    shortest = Mathf.Min(shortest, ticks);
                    longest = Mathf.Max(longest, ticks);
                }
                Assert.That(frontShoulder - rearShoulder, Is.GreaterThan(.08f), "The shoulder must travel with the punch.");
                Assert.That(frontShoulder, Is.GreaterThan(.24f), "The striking shoulder must reach forward of the pelvis.");
                Assert.That(furthest, Is.GreaterThan(.72f), "The fist must reach forward on a free punch.");
                Assert.That(inwardAtReach, Is.GreaterThan(.15f), "Both wrists must converge towards the center.");
                Assert.That(centerGap, Is.InRange(0f, .17f), "The wrist must stay on its own side at full reach.");
                Assert.That(straightTicks * dt, Is.GreaterThanOrEqualTo(.024f), "Hold extension through contact.");
                Assert.That(longestReach * dt, Is.GreaterThanOrEqualTo(.09f), "The arm must stay extended after impact.");
                Assert.That(minBend, Is.LessThan(3.5f), "The elbow must reach near-full extension during the hit window.");
                Assert.That(loadedBend - minBend, Is.GreaterThan(50f), "The elbow must fold before extension.");
            }
            Assert.That(rig.PunchActive, Is.False);
            Assert.That(rig.Simulation.Arm(0).StrikeId - leftStart, Is.EqualTo(3));
            Assert.That(rig.Simulation.Arm(1).StrikeId - rightStart, Is.EqualTo(3));
            Assert.That((longest - shortest) * dt, Is.GreaterThan(.03f));
            Assert.That(high - low, Is.GreaterThan(.12f), "Consecutive punches should reach different heights.");
            Tick(.92f);
            combat.RequestAttack();
            Tick(.22f);
            Assert.That(rig.Simulation.Arm(0).State, Is.EqualTo(ArmActionState.Phase.PunchStrike));
            combat.RequestAttack();
            Tick(.45f);
            Assert.That(rig.Simulation.Arm(1).State, Is.EqualTo(ArmActionState.Phase.PunchStrike));
            Assert.That(rig.Simulation.Arm(0).Punching, Is.False);
            ResetPair(1.4f);
            combat.RequestAttack();
            Tick(1.2f);
            Assert.That(b.Health, Is.EqualTo(b.Settings.MaxHealth));
            ResetPair(.6f);
            var beforePunch = b.Body.position;
            combat.RequestAttack();
            Tick(1.2f);
            Assert.That(b.Health, Is.EqualTo(b.Settings.MaxHealth - a.Settings.PunchDamage));
            Assert.That(b.Body.position.z - beforePunch.z, Is.InRange(.35f, 1.4f),
                "A close hit should make space without launching the target across the arena.");
            Assert.That(rig.Simulation.Motion.HasFallen, Is.False);
            ResetPair(.85f);
            combat.RequestAttack();
            Tick(.12f);
            Assert.That(b.Health, Is.EqualTo(b.Settings.MaxHealth));
            Tick(1.1f);
            Assert.That(b.Health, Is.EqualTo(b.Settings.MaxHealth - a.Settings.PunchDamage));
            ResetPair(4);
            combat.SetGrabHeld(true);
            Tick(.65f);
            Vector3 Bone(int index) => rig.Simulation.GetPhysicalBodyPose(index).position;
            var openWidth = Vector3.Distance(Bone(5), Bone(11));
            Assert.That(openWidth, Is.GreaterThan(Vector3.Distance(Bone(3), Bone(9)) + .2f));
            Assert.That(rig.Simulation.ActiveGripCount, Is.Zero);
            combat.SetLiftHeld(true);
            Tick(.6f);
            Assert.That(Bone(5).y - Bone(3).y, Is.GreaterThan(.52f));
            Assert.That(Bone(11).y - Bone(9).y, Is.GreaterThan(.52f));
            Assert.That(ElbowBend(0), Is.LessThan(20));
            Assert.That(ElbowBend(1), Is.LessThan(20));
            Assert.That(rig.Lifting, Is.False, "Raising empty hands must not start a carry.");
            combat.SetLiftHeld(false);
            Tick(.55f);
            Assert.That(Bone(5).y - Bone(3).y, Is.LessThan(.1f));
            combat.SetGrabHeld(false);
            // A single touching paw cannot take ownership or pull the opponent.
            ResetPair(.85f);
            var leftPaw = rig.Simulation.GetComponentsInChildren<Rigidbody>().Single(body => body.name == "LeftHand");
            var pawCollider = leftPaw.GetComponentInChildren<Collider>();
            pawCollider.enabled = false;
            combat.SetGrabHeld(true);
            Tick(.55f);
            Assert.That(rig.Simulation.ActiveGripCount, Is.Zero);
            Assert.That(a.Held, Is.Null);
            Assert.That(b.Holder, Is.Null);
            Assert.That(a.Phase, Is.EqualTo(CatCombatPhase.Grab));
            pawCollider.enabled = true;
            combat.SetGrabHeld(false);
            Tick(.25f);
            ResetPair(.85f);
            combat.SetGrabHeld(true);
            Tick(.5f);
            Assert.That(rig.Simulation.ActiveGripCount, Is.EqualTo(2));
            var link = leftPaw.GetComponents<ConfigurableJoint>().Single(joint =>
                joint.connectedBody != null && joint.connectedBody.name == "UpperTorso");
            Assert.That(link.connectedBody.GetComponentInParent<CharacterSimulation>(), Is.EqualTo(other.Simulation));
            link.connectedBody = null;
            Tick(dt);
            Assert.That(rig.Simulation.ActiveGripCount, Is.Zero);
            Assert.That(a.Held, Is.Null);
            Assert.That(b.Holder, Is.Null);
            combat.SetGrabHeld(false);
            Tick(.25f);
            ResetPair(.82f, .32f);
            combat.SetGrabHeld(true);
            Tick(.65f);
            Assert.That(a.Held, Is.EqualTo(b), "Both hands must reach an offset opponent.");
            Assert.That(rig.Simulation.ActiveGripCount, Is.EqualTo(2));
            combat.SetGrabHeld(false);
            Tick(.25f);
            // Lateral drag loads one hand first. Walking backwards after lift loads
            // both hands continuously. Check the original grip, not a later re-grab.
            foreach (var lifting in new[] { false, true })
            foreach (var direction in new[] { Vector3.left, Vector3.right, Vector3.back, Vector3.forward })
            {
                ResetPair(.85f);
                combat.SetGrabHeld(true);
                Tick(.5f);
                if (lifting)
                {
                    combat.RequestLift();
                    Tick(.75f);
                }
                var dragOrigin = a.Body.position;
                a.Motor.SubmitFacing(Vector3.forward);
                a.Motor.Submit(direction, false);
                for (var step = 0; step < Mathf.CeilToInt(2f / dt); step++)
                {
                    Tick(dt);
                    Assert.That(a.Held, Is.EqualTo(b), $"Lost grip while moving {direction} at step {step}");
                    Assert.That(rig.Simulation.ActiveGripCount, Is.EqualTo(2));
                    Assert.That(rig.Simulation.Motion.HasFallen, Is.False);
                }
                Assert.That(Vector3.Dot(a.Body.position - dragOrigin, direction), Is.GreaterThan(4.2f),
                    "The carrier should retain most of its running speed.");
                if (lifting) { Assert.That(a.Phase, Is.EqualTo(CatCombatPhase.Carrying)); }
                a.Motor.Submit(Vector3.zero, false);
                combat.SetGrabHeld(false);
                Tick(.1f);
                Assert.That(rig.Simulation.ActiveGripCount, Is.Zero);
                Assert.That(b.Holder, Is.Null);
            }
            // Keep both original anchors through a camera reversal while strafing.
            ResetPair(.85f);
            combat.SetGrabHeld(true);
            Tick(.5f);
            a.Motor.SubmitFacing(Vector3.back);
            a.Motor.Submit(Vector3.right, false);
            for (var step = 0; step < Mathf.CeilToInt(2.7f / dt); step++)
            {
                Tick(dt);
                Assert.That(a.Held, Is.EqualTo(b), $"Lost grip during a camera reversal at step {step}");
            }
            a.Motor.Submit(Vector3.zero, false);
            combat.SetGrabHeld(false);
            Tick(.1f);
            // Passive targets stay held until a real release. Separate input edges,
            // not the duration of a key press, advance the escape.
            ResetPair(.85f);
            combat.SetGrabHeld(true);
            Tick(4);
            Assert.That(a.Held, Is.EqualTo(b));
            Assert.That(b.CanMove, Is.False);
            var defender = b.GetComponent<CatPlayerCombat>();
            defender.Struggle(Vector2Int.left);
            defender.Struggle(Vector2Int.right);
            Tick(.15f);
            defender.Struggle(Vector2Int.left);
            Assert.That(b.StruggleCount, Is.EqualTo(1));
            Tick(b.Settings.StruggleResetSeconds + .05f);
            Assert.That(b.StruggleCount, Is.Zero);
            combat.SetLiftHeld(true);
            Tick(.75f);
            Assert.That(a.Phase, Is.EqualTo(CatCombatPhase.Carrying));
            for (var press = 0; press < b.Settings.StrugglePresses; press++)
            {
                Assert.That(b.Holder, Is.EqualTo(a));
                defender.Struggle(press % 2 == 0 ? Vector2Int.left : Vector2Int.right);
                Tick(.16f);
            }
            Assert.That(a.Held, Is.Null);
            Assert.That(b.Holder, Is.Null);
            Assert.That(b.CanMove, Is.True);
            Assert.That(b.StruggleCount, Is.Zero);
            Assert.That(rig.Simulation.ActiveGripCount, Is.Zero);
            Assert.That(a.CanGrip(b), Is.False, "Held RMB must not immediately recapture the escaping actor.");
            Assert.That(b.Health, Is.EqualTo(b.Settings.MaxHealth));
            combat.SetGrabHeld(false);
            combat.SetLiftHeld(false);
            Tick(1);
            ResetPair(.85f);
            combat.SetGrabHeld(true);
            Tick(.5f);
            for (var press = 0; press < b.Settings.StrugglePresses; press++)
            {
                defender.Struggle(press % 2 == 0 ? Vector2Int.up : Vector2Int.down);
                Tick(.15f);
            }
            Assert.That(a.Held, Is.Null);
            Assert.That(b.Holder, Is.Null);
            combat.SetGrabHeld(false);
            Tick(.1f);
            // Repeated jumps while dragging and carrying must keep both original
            // anchors close, including the frame of landing and rapid reversals.
            foreach (var lifted in new[] { false, true })
            {
                ResetPair(.85f);
                combat.SetGrabHeld(true);
                Tick(.5f);
                if (lifted)
                {
                    combat.RequestLift();
                    Tick(.75f);
                    Assert.That(a.Phase, Is.EqualTo(CatCombatPhase.Carrying));
                }
                var motion = rig.Simulation.Motion;
                var jumpsBefore = motion.AcceptedJumps;
                var maxGap = 0f;
                var airborneSteps = 0;
                a.Motor.SubmitFacing(Vector3.forward);
                for (var step = 0; step < Mathf.CeilToInt(1.8f / dt); step++)
                {
                    var lateral = step % 84 < 42 ? Vector3.left : Vector3.right;
                    a.Motor.Submit(lifted ? Vector3.back : lateral, step % 14 == 0);
                    Tick(dt);
                    Assert.That(a.Held, Is.EqualTo(b));
                    Assert.That(rig.Simulation.ActiveGripCount, Is.EqualTo(2));
                    Assert.That(motion.HasFallen, Is.False);
                    if (!motion.Grounded) { airborneSteps++; }
                    maxGap = Mathf.Max(maxGap, Mathf.Max(rig.Simulation.GripSeparation(0), rig.Simulation.GripSeparation(1)));
                }
                Assert.That(motion.AcceptedJumps - jumpsBefore, Is.GreaterThanOrEqualTo(3));
                Assert.That(airborneSteps, Is.GreaterThan(10));
                Assert.That(maxGap, Is.LessThan(.025f), "Keep both hands within 25 mm of their contact points.");
                if (lifted) { Assert.That(a.Phase, Is.EqualTo(CatCombatPhase.Carrying)); }
                combat.SetGrabHeld(false);
                a.Motor.Submit(Vector3.zero, false);
                Tick(.1f);
                Assert.That(rig.Simulation.ActiveGripCount, Is.Zero);
                Assert.That(b.Holder, Is.Null);
            }
            ResetPair(.85f);
            combat.SetGrabHeld(true);
            Tick(.4f);
            Assert.That(rig.Simulation.ActiveGripCount, Is.EqualTo(2));
            Assert.That(a.Held, Is.EqualTo(b));
            Assert.That(b.Motor.Suspended, Is.False);
            Assert.That(Vector3.Distance(Bone(5), Bone(11)), Is.InRange(.2f, openWidth - .16f));
            var heldHeight = b.Body.position.y;
            combat.RequestLift();
            Tick(.75f);
            Assert.That(a.Phase, Is.EqualTo(CatCombatPhase.Carrying));
            Assert.That(b.Body.position.y, Is.GreaterThan(heldHeight + .55f));
            for (var side = 0; side < 2; side++)
            {
                var shoulder = side == 0 ? 3 : 9;
                Assert.That(Bone(shoulder + 2).y - Bone(shoulder).y, Is.GreaterThan(.35f));
                Assert.That(ElbowBend(side), Is.LessThan(20));
                Assert.That(rig.Simulation.GripSeparation(side), Is.LessThan(.025f));
            }
            combat.RequestAttack();
            Tick(.25f);
            combat.SetGrabHeld(false);
            Assert.That(rig.Simulation.ActiveGripCount, Is.Zero);
            Assert.That(b.Holder, Is.Null);
            Assert.That(b.Body.linearVelocity.z, Is.GreaterThan(2));
            Assert.That(b.Health, Is.EqualTo(b.Settings.MaxHealth), "Release alone cannot damage the target.");
            Tick(1);
            Assert.That(b.Health, Is.EqualTo(b.Settings.MaxHealth - a.Settings.PunchDamage));
            ResetPair(.85f);
            combat.SetLiftHeld(true);
            Tick(.5f);
            Assert.That(rig.Simulation.ActiveGripCount, Is.Zero, "Shift alone must never attach a joint.");
            combat.SetGrabHeld(true);
            Tick(1.1f);
            Assert.That(rig.Simulation.ActiveGripCount, Is.EqualTo(2));
            Assert.That(a.Phase, Is.EqualTo(CatCombatPhase.Carrying));
            b.Respawn();
            Assert.That(a.Held, Is.Null);
            Assert.That(rig.Simulation.ActiveGripCount, Is.Zero);
            ResetPair(1.7f);
            combat.SetAbilitiesEnabled(true);
            combat.TryRequestAbility(CatCombatAbility.Dash);
            Tick(.4f);
            Assert.That(b.Health, Is.EqualTo(b.Settings.MaxHealth - 18));
            Assert.That(combat.TryRequestAbility(CatCombatAbility.Dash), Is.False);
            ResetPair(1.8f);
            combat.TryRequestAbility(CatCombatAbility.Pounce);
            Tick(2);
            Assert.That(b.Health, Is.EqualTo(b.Settings.MaxHealth - 32));
            ResetPair(2);
            var wall = GameObject.CreatePrimitive(PrimitiveType.Cube);
            SceneManager.MoveGameObjectToScene(wall, scene);
            wall.transform.position = new Vector3(0, 1, 1);
            wall.transform.localScale = new Vector3(3, 2, .08f);
            Physics.SyncTransforms();
            FireProjectile();
            Assert.That(b.Health, Is.EqualTo(b.Settings.MaxHealth));
            Assert.That(combat.TryRequestAbility(CatCombatAbility.Stomp), Is.True);
            Tick(.9f);
            Assert.That(b.Health, Is.EqualTo(b.Settings.MaxHealth), "Solid cover must block the shockwave.");
            wall.SetActive(false);
            FireProjectile();
            Assert.That(b.Health, Is.EqualTo(b.Settings.MaxHealth - 17));
            ResetPair(2);
            combat.TryRequestAbility(CatCombatAbility.Stomp);
            Tick(1);
            Assert.That(b.Health, Is.EqualTo(b.Settings.MaxHealth - 28));
            yield return new ExitPlayMode();

            void FireProjectile()
            {
                effects.SpawnProjectile(a, Vector3.up * .8f, Vector3.forward * 100, .18f, 1, 17, 1);
                Tick(.1f);
            }

            CatCombatant Spawn(string path)
            {
                var obj = Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>(path));
                SceneManager.MoveGameObjectToScene(obj, scene);
                obj.GetComponent<PlayableActor>().Initialize();
                return obj.GetComponent<CatCombatant>();
            }

            void ResetPair(float distance, float lateral = 0)
            {
                a.SetSpawn(Vector3.zero, Quaternion.identity);
                b.SetSpawn(Vector3.forward * distance + Vector3.right * lateral, Quaternion.Euler(0, 180, 0));
                a.Respawn();
                b.Respawn();
                combat.ResetForRespawn();
                Physics.SyncTransforms();
                Tick(1.1f);
            }

            float ElbowBend(int side)
            {
                var upper = side == 0 ? 3 : 9;
                var shoulder = rig.Simulation.GetPhysicalBodyPose(upper).position;
                var elbow = rig.Simulation.GetPhysicalBodyPose(upper + 1).position;
                var wrist = rig.Simulation.GetPhysicalBodyPose(upper + 2).position;
                return Vector3.Angle(elbow - shoulder, wrist - elbow);
            }

            void Tick(float seconds)
            {
                for (var i = 0; i < Mathf.CeilToInt(seconds / dt); i++)
                {
                    a.Step(dt);
                    b.Step(dt);
                    combat.Step(dt);
                    effects.Step(dt);
                    a.Motor.Step(dt);
                    b.Motor.Step(dt);
                    rig.Simulation.StepIsolatedTest();
                    if (a.Held != null || b.Holder != null)
                    {
                        Assert.That(rig.Simulation.ActiveGripCount, Is.EqualTo(2));
                        Assert.That(a.Held, Is.EqualTo(b));
                        Assert.That(b.Holder, Is.EqualTo(a));
                    }
                    other.Simulation.StepIsolatedTest();
                    scene.GetPhysicsScene().Simulate(dt);
                }
                Assert.That(rig.Simulation.PhysicsFaulted || other.Simulation.PhysicsFaulted, Is.False);
            }
        }
    }
}
