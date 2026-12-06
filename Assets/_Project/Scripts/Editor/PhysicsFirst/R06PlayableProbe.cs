using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using PawArena.Gameplay.Characters.PhysicsFirst;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using Object = UnityEngine.Object;

namespace PawArena.Editor.PhysicsFirst
{
    /// <summary>Observes the saved playable scene under real automatic FixedUpdate; input requests only.</summary>
    public static class R06PlayableProbe
    {
        private const string Pending = "R06.PlayableProbe";
        public static void RunBatch()
        {
            EditorSceneManager.OpenScene(R06PlayableBuilder.ScenePath);
            SessionState.SetBool(Pending, true); EditorApplication.isPlaying = true;
        }
        [InitializeOnLoadMethod] private static void Register()
        {
            EditorApplication.playModeStateChanged += state =>
            {
                if (state != PlayModeStateChange.EnteredPlayMode || !SessionState.GetBool(Pending, false)) { return; }
                SessionState.SetBool(Pending, false);
                var controls = Object.FindFirstObjectByType<PlayablePrototypeControls>();
                controls.Player.StartCoroutine(Observe(controls));
            };
        }
        [Serializable] private sealed class Sample
        {
            public float time, height, tilt, signedSpeed, anchor, targetHeight, footLeftY, footRightY, motorZ, tracking;
            public string state, leftArm, rightArm, stage, leftGrip, rightGrip; public bool supported; public int grips;
            public Vector3 pelvis, targetPelvis, leftFoot, rightFoot, leftTarget, rightTarget;
            public Vector3 leftHand, rightHand, leftHandTarget, rightHandTarget;
            public float targetBottom, gripSeparation, heldMass;
            public float targetAnchor;
        }
        [Serializable] private sealed class Result
        {
            public string status = "FUNCTIONAL_OBSERVATION_ENGINEERING_PENDING", revision, run, abort, rigFingerprint, worstAnchorBody;
            public bool automatic, finite = true, dynamic = true;
            public int bodies, joints, bindings, correctiveShapes, punchHits, samples;
            public float maxAnchor, standMinHeight = 100, standMaxTilt, runMeanSignedSpeed, runDistance, jumpRise;
            public float worstAnchorTime;
            public float movingPunchInitialTargetDistance;
            public bool dragIsolatedOut;
            public bool playerPhysicsFault, targetPhysicsFault;
            public float firstPhysicsFaultTime = -1;
            public string worstPenetrations;
            public int leftHits, rightHits, maxGrips, separationBreaks;
            public float twoHandHoldSeconds, dragDistance, maxLiftClearance, fullBodyLiftSeconds, maxGripSeparation;
            public bool targetGravityPreserved = true, targetMassPreserved = true;
            public uint jumps; public List<Sample> trajectory = new();
        }
        private static IEnumerator Observe(PlayablePrototypeControls controls)
        {
            yield return null;
            var sim = controls.Player; var target = controls.Target;
            // Disable only hardware intent polling. Camera and HUD remain available during interactive testing.
            controls.enabled = false;
            var result = new Result { run = DateTime.UtcNow.ToString("yyyyMMdd_HHmmss"), revision = CharacterSimulation.RuntimeRevision,
                automatic = Physics.simulationMode == SimulationMode.FixedUpdate, rigFingerprint = sim.Profile.Fingerprint };
            var directory = R06PlayableBuilder.Evidence + "/Run_" + result.run; Directory.CreateDirectory(directory);
            var record = Array.IndexOf(Environment.GetCommandLineArgs(), "-r06RecordPlayable") >= 0;
            result.dragIsolatedOut = Array.IndexOf(Environment.GetCommandLineArgs(), "-r06LiftOnly") >= 0;
            if (record) { Directory.CreateDirectory(directory + "/Frames"); }
            var bodies = sim.GetComponentsInChildren<Rigidbody>();
            var targetBodies = target.GetComponentsInChildren<Rigidbody>(); var targetColliders = target.GetComponentsInChildren<Collider>();
            var spawn = sim.transform.position; var dragStart = Vector3.zero;
            sim.PunchHit += (side, strike, actor) => { if (side == 0) { result.leftHits++; } else { result.rightHits++; } };
            sim.GripClosed += (side, grip, reason) => { if (reason == "SeparationBreak") { result.separationBreaks++; } };
            var anatomy = new MotionAnatomy(sim.Profile);
            var presentation = sim.GetComponent<ExperimentalPhysicsPresentation>();
            result.bodies = bodies.Length; result.joints = sim.JointCount; result.bindings = presentation.BindingCount;
            result.correctiveShapes = sim.GetComponentInChildren<SkinnedMeshRenderer>().sharedMesh.blendShapeCount;
            var wait = new WaitForFixedUpdate(); var runStart = Vector3.zero; var runSamples = 0; var jumpY = 0f;
            var twoHandDuration = 0f; var liftDuration = 0f;
            var liftStart = result.dragIsolatedOut ? 33.5f : 39;
            for (var step = 0; step < 2400; step++)
            {
                var seconds = step * Time.fixedDeltaTime;
                var move = seconds >= 4 && seconds < 9 ? Vector2.up : seconds >= 9 && seconds < 12 ? Vector2.right :
                    seconds >= 17 && seconds < 20 ? Vector2.right : seconds >= 34 && seconds < 37 && !result.dragIsolatedOut ? Vector2.down : Vector2.zero;
                sim.SetMoveIntent(move);
                if (step == 200) { runStart = sim.PelvisPosition; }
                if (step == 450) { result.runDistance = sim.PelvisPosition.z - runStart.z; }
                if (step == 750) { jumpY = sim.Motion.CenterOfMass.y; sim.RequestJump(); sim.RequestJump(); }
                if (step == 900) { sim.RequestJump(); sim.RequestPunch(0); }
                if (step == 1000) { sim.RequestPunch(1); }
                if (step == 1200)
                {
                    result.jumps = sim.Motion.AcceptedJumps;
                    // Explicit scenario reset, labelled in the recording. Never used to hide an action failure.
                    sim.ResetPhysicalState(spawn, Quaternion.identity);
                    target.ResetPhysicalState(spawn + Vector3.forward * .7f, Quaternion.Euler(0, 180, 0));
                }
                if (step == 1300) { sim.RequestPunch(0); }
                if (step == 1350) { sim.RequestPunch(1); }
                sim.SetGrabIntent(0, seconds >= 28 && seconds < 45);
                sim.SetGrabIntent(1, seconds >= 31 && seconds < 45);
                sim.SetLiftIntent(seconds >= liftStart && seconds < 43);
                if (step == 1500) { sim.RequestPunch(1); }
                if (step == 1650) { target.RequestKnockout(); }
                if (step == 1700) { dragStart = target.PelvisPosition; }
                if (step == 1850) { result.dragDistance = Vector3.ProjectOnPlane(target.PelvisPosition - dragStart, Vector3.up).magnitude; }
                yield return wait;
                result.samples++;
                result.playerPhysicsFault |= sim.PhysicsFaulted; result.targetPhysicsFault |= target.PhysicsFaulted;
                if (result.firstPhysicsFaultTime < 0 && (sim.PhysicsFaulted || target.PhysicsFaulted)) { result.firstPhysicsFaultTime = seconds; }
                if (step == 900) { result.movingPunchInitialTargetDistance = Vector3.Distance(sim.HandTarget(0), sim.GetPhysicalBodyPose(anatomy.Hand[0]).position); }
                var pose = sim.GetPhysicalBodyPose(0); var tilt = Vector3.Angle(pose.rotation * Vector3.up, Vector3.up);
                result.finite &= bodies.All(b => CharacterRigProfile.Finite(b.position) && CharacterRigProfile.Finite(b.linearVelocity));
                result.dynamic &= bodies.All(b => !b.isKinematic);
                result.dynamic &= targetBodies.All(b => !b.isKinematic);
                result.finite &= targetBodies.All(b => CharacterRigProfile.Finite(b.position) && CharacterRigProfile.Finite(b.linearVelocity));
                result.targetGravityPreserved &= targetBodies.All(b => b.useGravity);
                result.targetMassPreserved &= Mathf.Abs(targetBodies.Sum(b => b.mass) - 12) < .001f;
                var anchor = Mathf.Max(sim.MeasureAnchorError(), target.MeasureAnchorError());
                if (anchor > result.maxAnchor)
                {
                    result.maxAnchor = anchor; result.worstAnchorTime = seconds;
                    var actor = sim.MeasureAnchorError() >= target.MeasureAnchorError() ? sim : target;
                    var worst = actor.GetComponentsInChildren<ConfigurableJoint>()
                        .Where(j => j.connectedBody != null && j.xMotion == ConfigurableJointMotion.Locked)
                        .OrderByDescending(j => Vector3.Distance(j.transform.TransformPoint(j.anchor), j.connectedBody.transform.TransformPoint(j.connectedAnchor))).First();
                    result.worstAnchorBody = actor.name + "/" + worst.name;
                    if (anchor > .03f)
                    {
                        var all = sim.GetComponentsInChildren<Collider>().Concat(targetColliders).ToArray();
                        var penetrations = new List<(string pair, float depth)>();
                        for (var a = 0; a < all.Length; a++)
                        for (var b = a + 1; b < all.Length; b++)
                        {
                            if (Physics.GetIgnoreCollision(all[a], all[b])) { continue; }
                            if (Physics.ComputePenetration(all[a], all[a].transform.position, all[a].transform.rotation,
                                all[b], all[b].transform.position, all[b].transform.rotation, out _, out var depth) && depth > .002f)
                            { penetrations.Add((all[a].GetComponentInParent<CharacterSimulation>().name + "/" + all[a].attachedRigidbody.name + " vs " +
                                all[b].GetComponentInParent<CharacterSimulation>().name + "/" + all[b].attachedRigidbody.name, depth)); }
                        }
                        result.worstPenetrations = string.Join("; ", penetrations.OrderByDescending(p => p.depth).Take(6)
                            .Select(p => p.pair + " " + p.depth.ToString("F4", CultureInfo.InvariantCulture) + "m"));
                    }
                }
                result.maxGrips = Mathf.Max(result.maxGrips, sim.ActiveGripCount);
                twoHandDuration = sim.ActiveGripCount == 2 ? twoHandDuration + Time.fixedDeltaTime : 0;
                result.twoHandHoldSeconds = Mathf.Max(result.twoHandHoldSeconds, twoHandDuration);
                var bottom = targetColliders.Min(c => c.bounds.min.y);
                if (seconds >= liftStart && seconds < 43)
                {
                    result.maxLiftClearance = Mathf.Max(result.maxLiftClearance, bottom);
                    liftDuration = sim.ActiveGripCount == 2 && bottom > .03f ? liftDuration + Time.fixedDeltaTime : 0;
                    result.fullBodyLiftSeconds = Mathf.Max(result.fullBodyLiftSeconds, liftDuration);
                }
                result.maxGripSeparation = Mathf.Max(result.maxGripSeparation, Mathf.Max(sim.GripSeparation(0), sim.GripSeparation(1)));
                if (seconds >= 2 && seconds < 4) { result.standMinHeight = Mathf.Min(result.standMinHeight, pose.position.y); result.standMaxTilt = Mathf.Max(result.standMaxTilt, tilt); }
                if (seconds >= 5.5f && seconds < 9) { result.runMeanSignedSpeed += sim.Motion.CenterVelocity.z; runSamples++; }
                if (seconds >= 15 && seconds < 16.5f) { result.jumpRise = Mathf.Max(result.jumpRise, sim.Motion.CenterOfMass.y - jumpY); }
                result.trajectory.Add(new Sample { time = seconds, height = pose.position.y, tilt = tilt, signedSpeed = sim.Motion.CenterVelocity.z,
                    anchor = sim.MeasureAnchorError(), supported = sim.Motion.Grounded, state = sim.Motion.State.ToString(),
                    leftArm = sim.Arm(0).State.ToString(), rightArm = sim.Arm(1).State.ToString(), grips = sim.ActiveGripCount,
                    targetHeight = target.PelvisPosition.y, footLeftY = sim.GetPhysicalBodyPose(anatomy.Foot[0]).position.y, footRightY = sim.GetPhysicalBodyPose(anatomy.Foot[1]).position.y });
                result.trajectory[result.trajectory.Count - 1].motorZ = sim.Motion.MotorForce.z;
                result.trajectory[result.trajectory.Count - 1].tracking = sim.MaximumTrackingError;
                var sample = result.trajectory[result.trajectory.Count - 1]; sample.pelvis = pose.position;
                sample.leftFoot = sim.GetPhysicalBodyPose(anatomy.Foot[0]).position; sample.rightFoot = sim.GetPhysicalBodyPose(anatomy.Foot[1]).position;
                sample.leftTarget = sim.Motion.FootTargets[0]; sample.rightTarget = sim.Motion.FootTargets[1];
                sample.stage = Stage(seconds); sample.targetBottom = bottom; sample.heldMass = sim.HeldMass; sample.targetPelvis = target.PelvisPosition;
                if (result.dragIsolatedOut && seconds >= 34 && seconds < 37) { sample.stage = "HoldDragIsolatedOut"; }
                if (result.dragIsolatedOut && seconds >= liftStart && seconds < 43) { sample.stage = "LiftKnockoutDragIsolatedOut"; }
                sample.targetAnchor = target.MeasureAnchorError();
                sample.leftGrip = sim.GripBodyName(0); sample.rightGrip = sim.GripBodyName(1);
                sample.leftHand = sim.GetPhysicalBodyPose(anatomy.Hand[0]).position; sample.rightHand = sim.GetPhysicalBodyPose(anatomy.Hand[1]).position;
                sample.leftHandTarget = sim.HandTarget(0); sample.rightHandTarget = sim.HandTarget(1);
                sample.gripSeparation = Mathf.Max(sim.GripSeparation(0), sim.GripSeparation(1));
                if (step == 149 || step == 399 || step == 599 || step == 799 || step == 999) { Capture(directory + "/Frame_" + step + ".png", sim); }
                if (step >= 1200 && step % 100 == 0) { Capture(directory + "/Frame_" + step + ".png", sim); }
                if (record && step % 5 == 0) { Capture(directory + "/Frames/" + (step / 5).ToString("D5", CultureInfo.InvariantCulture) + ".png", sim); }
                if (!result.finite || result.maxAnchor > .25f)
                { result.abort = "Serious instability: nonfinite pose or structural separation >250mm. Scenario stopped."; break; }
            }
            result.runMeanSignedSpeed /= Mathf.Max(1, runSamples); result.punchHits = sim.AcceptedPunchHits;
            File.WriteAllText(directory + "/Functional_Observation.json", JsonUtility.ToJson(result, true));
            File.WriteAllText(R06PlayableBuilder.Evidence + "/Latest_Run.txt", directory);
            var snapshot = new FinalSnapshot();
            snapshot.bodies = targetBodies.Select(b => new BodySnapshot { name = b.name, position = b.position, rotation = b.rotation,
                velocity = b.linearVelocity }).ToArray();
            snapshot.joints = target.GetComponentsInChildren<ConfigurableJoint>().Select(j => new JointSnapshot { name = j.name,
                separation = Vector3.Distance(j.transform.TransformPoint(j.anchor), j.connectedBody.transform.TransformPoint(j.connectedAnchor)) }).ToArray();
            File.WriteAllText(directory + "/Target_Final_Snapshot.json", JsonUtility.ToJson(snapshot, true));
            Debug.Log("Playable observation: stand=" + result.standMinHeight + " tilt=" + result.standMaxTilt + " speed=" + result.runMeanSignedSpeed + " jump=" + result.jumpRise + " anchor=" + result.maxAnchor);
            EditorApplication.Exit(result.abort == null ? 0 : 1);
        }
        [Serializable] private sealed class FinalSnapshot { public BodySnapshot[] bodies; public JointSnapshot[] joints; }
        [Serializable] private sealed class BodySnapshot { public string name; public Vector3 position, velocity; public Quaternion rotation; }
        [Serializable] private sealed class JointSnapshot { public string name; public float separation; }
        private static string Stage(float time) => time < 4 ? "Idle" : time < 9 ? "Run" : time < 12 ? "Turn" : time < 15 ? "Stop" :
            time < 17 ? "IdleJumpLand" : time < 20 ? "RunJumpPunch" : time < 24 ? "StopPunch" : time < 26 ? "ExplicitInteractionResetSettle" :
            time < 28 ? "IndependentPunchContact" : time < 31 ? "LeftGrabRightPunch" : time < 33 ? "TwoHandGrabActive" :
            time < 34 ? "TargetKnockout" : time < 37 ? "DragKnockout" : time < 39 ? "Hold" : time < 43 ? "LiftKnockout" : time < 45 ? "Lower" : "Release";
        private static void Capture(string path, CharacterSimulation sim)
        {
            var camera = Camera.main;
            camera.transform.position = sim.PelvisPosition + new Vector3(2.6f, 1.8f, -3.5f);
            camera.transform.LookAt(sim.PelvisPosition + Vector3.up * .25f);
            var old = camera.targetTexture; var active = RenderTexture.active;
            var rt = new RenderTexture(960, 600, 24); camera.targetTexture = rt; camera.Render(); RenderTexture.active = rt;
            var image = new Texture2D(960, 600, TextureFormat.RGB24, false); image.ReadPixels(new Rect(0, 0, 960, 600), 0, 0); image.Apply();
            File.WriteAllBytes(path, image.EncodeToPNG()); camera.targetTexture = old; RenderTexture.active = active;
            Object.Destroy(image); Object.Destroy(rt);
        }
    }
}
