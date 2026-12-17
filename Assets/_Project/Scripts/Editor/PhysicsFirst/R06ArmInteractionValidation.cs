using System;
using System.Linq;
using PawArena.Gameplay.Characters.PhysicsFirst;
using UnityEditor;
using UnityEngine;
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;

namespace PawArena.Editor.PhysicsFirst
{
    /// <summary>Actual contact acquisition/lifecycle fixtures. No fabricated contacts, hand teleport, or support.</summary>
    public static class R06ArmInteractionValidation
    {
        [Serializable] private sealed class Row
        {
            public string scenario; public float mass, maxAnchor, liftDisplacement, maxGripDrift;
            public int maxGrips, maxGameplayConstraints, hitEvents, closeEvents;
            public bool finite = true, allDynamic = true, unchangedParent = true, cleanup, acquired;
            public Vector3 handAtTwoSeconds, targetAtTwoSeconds, loadAtTwoSeconds;
            public string armAtTwoSeconds;
            public float longestUnsupportedLiftSeconds;
            public int gripsBeforeRelease;
        }
        [Serializable] private sealed class Report
        {
            public string status = "MEASUREMENTS_NOT_PHASE_ACCEPTANCE";
            public string scope = "Actual spawn-contact and Reach-prefixed approach fixtures; gravity/ground enabled, all bodies dynamic, local PhysicsScene 50Hz. Unsupported lift requires real support-contact absence, retained grip and load rise >3cm. Break is 10 Ns; Break30Stress is an extra 30 Ns negative stress case. Not full phase acceptance.";
            public Row[] rows;
        }
        public static void Run()
        {
            var names = new[] { "LeftRelease", "RightRelease", "BothLift", "LightLift", "MediumLift", "HeavyLift", "Destroy", "Reset", "Passive", "Break", "Break30Stress", "PunchLeftGrabRight", "ReachLightLift", "ReachBothLift", "PunchContact", "Stunned", "Knockout" };
            R06PhysicsRigBuilder.Write("Arm_Interaction_" + DateTime.UtcNow.ToString("yyyyMMdd_HHmmss") + ".json", new Report { rows = names.Select(Test).ToArray() });
        }
        private static Row Test(string name)
        {
            var scene = SceneManager.CreateScene("Arms_" + name, new CreateSceneParameters(LocalPhysicsMode.Physics3D));
            var root = Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>(R06ExperimentalMotionBuilder.PrefabPath));
            SceneManager.MoveGameObjectToScene(root, scene);
            var sim = root.GetComponent<CharacterSimulation>(); var anatomy = new MotionAnatomy(sim.Profile);
            var bodies = root.GetComponentsInChildren<Rigidbody>();
            var floor = new GameObject("Ground"); SceneManager.MoveGameObjectToScene(floor, scene);
            floor.transform.position = Vector3.down * .2f; floor.AddComponent<BoxCollider>().size = new Vector3(30, .4f, 30);
            var bottom = root.GetComponentsInChildren<Collider>().Min(c => c.bounds.min.y);
            var spawn = Vector3.up * (.003f - bottom); sim.ResetPhysicalState(spawn, Quaternion.identity);
            var side = name is "RightRelease" or "PunchLeftGrabRight" ? 1 : 0;
            var handCollider = bodies[anatomy.Hand[side]].GetComponentInChildren<Collider>();
            var mass = name == "HeavyLift" ? 18 : name == "MediumLift" || name == "BothLift" ? 3 : .5f;
            var prop = new GameObject("ContactLoad"); SceneManager.MoveGameObjectToScene(prop, scene);
            var box = prop.AddComponent<BoxCollider>(); box.size = new Vector3(.2f, .2f, .2f);
            prop.transform.position = handCollider.bounds.center + Vector3.forward * (handCollider.bounds.extents.z + .095f);
            if (name == "BothLift")
            {
                var right = bodies[anatomy.Hand[1]].GetComponentInChildren<Collider>().bounds;
                box.size = new Vector3(Mathf.Abs(right.center.x - handCollider.bounds.center.x) + .2f, .2f, .2f);
                prop.transform.position = new Vector3(0, handCollider.bounds.center.y, prop.transform.position.z);
            }
            var propBody = prop.AddComponent<Rigidbody>(); propBody.mass = mass; propBody.collisionDetectionMode = CollisionDetectionMode.ContinuousSpeculative;
            prop.AddComponent<PhysicalGrabbable>(); var originalParent = prop.transform.parent;
            var supportProbe = prop.AddComponent<R06LoadSupportProbe>(); var unsupportedSeconds = 0f;
            GameObject pedestal = null;
            if (name.StartsWith("Reach", StringComparison.Ordinal) || name == "PunchContact")
            {
                prop.transform.position = new Vector3(name == "ReachBothLift" ? 0 : -.36f, 1.05f, .62f);
                box.size = new Vector3(name == "ReachBothLift" ? 1 : .3f, .3f, .3f);
                pedestal = new GameObject("LoadSupportFixture"); SceneManager.MoveGameObjectToScene(pedestal, scene);
                // A narrow support leaves the hand approach corridor clear. A full-width table
                // blocks the arm's lower reach arc and tests obstacle pushing, not grip acquisition.
                pedestal.transform.position = new Vector3(name == "ReachBothLift" ? 0 : -.36f, .45f, .72f);
                pedestal.AddComponent<BoxCollider>().size = new Vector3(.1f, .9f, .1f);
                if (name == "PunchContact")
                {
                    pedestal.transform.position = new Vector3(0, .45f, .62f);
                    pedestal.GetComponent<BoxCollider>().size = new Vector3(1.1f, .9f, .4f);
                }
                if (name == "ReachBothLift") { mass = propBody.mass = 3; }
            }
            var row = new Row { scenario = name, mass = mass };
            sim.PunchHit += (_, _, _) => row.hitEvents++;
            sim.GripClosed += (_, _, _) => row.closeEvents++;
            if (name != "PunchContact") { sim.SetGrabIntent(side, true); }
            if (name == "BothLift" || name == "ReachBothLift") { sim.SetGrabIntent(1, true); }
            Physics.SyncTransforms(); var liftBase = prop.transform.position.y;
            for (var tick = 0; tick < 300; tick++)
            {
                if (tick == 20) { liftBase = prop != null ? prop.transform.position.y : 0; sim.SetLiftIntent(name.Contains("Lift")); }
                if (tick == 25 && name == "PunchLeftGrabRight") { sim.RequestPunch(0); sim.SetMoveIntent(Vector2.up); }
                if (name == "PunchContact" && tick % 50 == 25) { sim.RequestPunch(0); }
                if (tick == 50)
                {
                    if (name.Contains("Release")) { sim.SetGrabIntent(side, false); }
                    if (name == "Destroy") { Object.DestroyImmediate(prop); }
                    if (name == "Reset") { sim.ResetPhysicalState(spawn, Quaternion.identity); }
                    if (name == "Passive") { sim.SetMotionActive(false); }
                    if (name == "Stunned") { sim.RequestStun(.5f); }
                    if (name == "Knockout") { sim.RequestKnockout(); }
                    if (name == "Break" || name == "Break30Stress") { propBody.AddForce(new Vector3(0, 0, name == "Break" ? 10 : 30), ForceMode.Impulse); }
                }
                if (tick == 249) { row.gripsBeforeRelease = sim.ActiveGripCount; }
                if (tick == 250) { sim.SetGrabIntent(0, false); sim.SetGrabIntent(1, false); }
                if (supportProbe != null) { supportProbe.BeginStep(); }
                sim.StepIsolatedTest(); scene.GetPhysicsScene().Simulate(.02f);
                if (tick == 100)
                {
                    row.handAtTwoSeconds = bodies[anatomy.Hand[side]].position;
                    row.targetAtTwoSeconds = sim.HandTarget(side); row.armAtTwoSeconds = sim.Arm(side).State.ToString();
                    if (propBody != null) { row.loadAtTwoSeconds = propBody.position; }
                    if (name == "ReachBothLift")
                    { R06ExperimentalMotionCapture.Capture(root, R06PhysicsRigBuilder.Output + "/Arm_Captures_" + DateTime.UtcNow.ToString("yyyyMMdd_HHmmss"), name); }
                }
                row.maxGrips = Mathf.Max(row.maxGrips, sim.ActiveGripCount); row.acquired |= sim.ActiveGripCount > 0;
                row.maxAnchor = Mathf.Max(row.maxAnchor, sim.MeasureAnchorError());
                row.allDynamic &= bodies.All(b => !b.isKinematic);
                row.finite &= bodies.All(b => CharacterRigProfile.Finite(b.position) && CharacterRigProfile.Finite(b.linearVelocity));
                var activeConstraints = 0;
                foreach (var joint in root.GetComponentsInChildren<ConfigurableJoint>())
                {
                    if (joint.connectedBody != propBody || joint.xDrive.maximumForce <= 0) { continue; }
                    activeConstraints++;
                    var hand = joint.GetComponent<Rigidbody>();
                    row.maxGripDrift = Mathf.Max(row.maxGripDrift, Vector3.Distance(hand.position + hand.rotation * joint.anchor,
                        propBody.position + propBody.rotation * joint.connectedAnchor));
                }
                row.maxGameplayConstraints = Mathf.Max(row.maxGameplayConstraints, activeConstraints);
                if (prop != null)
                {
                    row.unchangedParent &= prop.transform.parent == originalParent;
                    row.finite &= CharacterRigProfile.Finite(propBody.position) && CharacterRigProfile.Finite(propBody.linearVelocity);
                    if (tick >= 20 && sim.ActiveGripCount > 0) { row.liftDisplacement = Mathf.Max(row.liftDisplacement, propBody.position.y - liftBase); }
                    unsupportedSeconds = tick >= 20 && name.Contains("Lift") && sim.ActiveGripCount > 0 &&
                        !supportProbe.Supported && propBody.position.y > liftBase + .03f ? unsupportedSeconds + .02f : 0;
                    row.longestUnsupportedLiftSeconds = Mathf.Max(row.longestUnsupportedLiftSeconds, unsupportedSeconds);
                }
            }
            row.cleanup = sim.ActiveGripCount == 0;
            Object.DestroyImmediate(root); if (prop != null) { Object.DestroyImmediate(prop); }
            if (pedestal != null) { Object.DestroyImmediate(pedestal); }
            Object.DestroyImmediate(floor); SceneManager.UnloadSceneAsync(scene); return row;
        }
    }
}
