using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using PawArena.Gameplay.Characters.PhysicsFirst;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;

namespace PawArena.Editor.PhysicsFirst
{
    /// <summary>Controlled external-load bench, not ordinary gameplay acquisition or lift acceptance.</summary>
    public static class R06LoadedChainProbe
    {
        private const string Pending = "R06.LoadedChainProbe";
        private const string RootPath = "Assets/_Project/ScriptableObjects/Characters/R06/PhysicsFirst/";
        [Serializable] private sealed class Row
        {
            public string scenario, firstJoint;
            public float peakAnchor, firstFailureSeconds = -1, peakOmega, peakGripSeparation;
            public bool finite = true, dynamic = true, faulted;
        }
        [Serializable] private sealed class Report
        {
            public string scope = "Diagnostic only: full R06 target plus one/two dynamic hands with original R06 geometry/mass/inertia. Fixture joints are attached at initial surface contact, not acquired through gameplay. Known external force is applied only to fixture hands. 0-1s settle, 1-3s 60N total horizontal pull plus hand-weight compensation, 3-5s 160N total upward load, 5-6s release. No mass/gravity/structural limit changes. Active, passive and knockout target variants. This cannot pass character gameplay drag/lift gates.";
            public Row[] rows;
        }
        public static void RunBatch()
        {
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            SessionState.SetBool(Pending, true); EditorApplication.isPlaying = true;
        }
        [InitializeOnLoadMethod] private static void Register()
        {
            EditorApplication.playModeStateChanged += state =>
            {
                if (state != PlayModeStateChange.EnteredPlayMode || !SessionState.GetBool(Pending, false)) { return; }
                SessionState.SetBool(Pending, false);
                try { Run(); EditorApplication.Exit(0); }
                catch (Exception error) { Debug.LogException(error); EditorApplication.Exit(1); }
            };
        }
        private static void Run()
        {
            var directory = "Docs/Character/ActiveRagdoll/Implementation/Playable/LoadFixtures_" + DateTime.UtcNow.ToString("yyyyMMdd_HHmmss");
            Directory.CreateDirectory(directory);
            var rows = new List<Row>();
            foreach (var mode in new[] { "Passive", "Active", "Knockout" })
            foreach (var names in new[] { new[] { "LeftHand" }, new[] { "LeftLowerArm" }, new[] { "LeftUpperArm" },
                new[] { "UpperTorso" }, new[] { "UpperTorso", "UpperTorso" }, new[] { "LeftLowerArm", "UpperTorso" } })
            { rows.Add(Test(directory, names, mode)); }
            File.WriteAllText(directory + "/Load_Matrix.json", JsonUtility.ToJson(new Report { rows = rows.ToArray() }, true));
            File.WriteAllText("Docs/Character/ActiveRagdoll/Implementation/Playable/Latest_Load_Fixtures.txt", directory);
        }
        private static Row Test(string directory, string[] names, string mode)
        {
            var row = new Row { scenario = mode + "_" + string.Join("_", names) };
            var scene = SceneManager.CreateScene(row.scenario, new CreateSceneParameters(LocalPhysicsMode.Physics3D));
            try
            {
                var target = Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>("Assets/_Project/Prefabs/Characters/Cat/R06/PhysicsFirst/PF_R06_PlayableCandidate.prefab"));
                target.name = "TargetR06"; SceneManager.MoveGameObjectToScene(target, scene);
                var sim = target.GetComponent<CharacterSimulation>();
                sim.SetExperimentalMotionAuthoring(AssetDatabase.LoadAssetAtPath<ExperimentalMotionProfile>(RootPath + "PlayableMotion.asset"), mode != "Passive");
                var floor = new GameObject("Ground"); SceneManager.MoveGameObjectToScene(floor, scene);
                floor.transform.position = Vector3.down * .2f; floor.AddComponent<BoxCollider>().size = new Vector3(40, .4f, 40);
                var bottom = target.GetComponentsInChildren<Collider>().Min(c => c.bounds.min.y);
                sim.ResetPhysicalState(Vector3.up * (.003f - bottom), Quaternion.identity);
                if (mode == "Knockout") { sim.RequestKnockout(); }
                var bodies = target.GetComponentsInChildren<Rigidbody>();
                var hands = new Rigidbody[names.Length]; var grips = new ConfigurableJoint[names.Length];
                var arms = AssetDatabase.LoadAssetAtPath<ArmActionProfile>(RootPath + "PlayableArms.asset");
                for (var side = 0; side < names.Length; side++)
                {
                    var index = side == 0 ? 5 : 11;
                    var handFixture = new R06PurePhysicsFixture(sim.Profile, scene, "Hand" + side, new[] { index });
                    var hand = hands[side] = handFixture.SemanticBodies[index]; hand.name = "LoadHand" + side;
                    var body = bodies.Single(b => b.name == names[side]); var collider = body.GetComponentInChildren<Collider>();
                    var direction = new Vector3(names.Length == 1 ? 0 : side == 0 ? -.8f : .8f, 0, 1).normalized;
                    var point = collider.ClosestPoint(collider.bounds.center + direction * 3);
                    var handPosition = point + direction * (sim.Profile.Bodies[index].Size.x * .5f - .001f) - sim.Profile.Bodies[index].Center;
                    // Explicit fixture setup only; update both representations before initial overlap audit.
                    hand.transform.position = handPosition; hand.position = handPosition;
                    Physics.SyncTransforms();
                    var grip = grips[side] = hand.gameObject.AddComponent<ConfigurableJoint>();
                    grip.autoConfigureConnectedAnchor = false; grip.connectedBody = body;
                    grip.anchor = point - hand.position; grip.connectedAnchor = Quaternion.Inverse(body.rotation) * (point - body.position);
                    grip.xMotion = grip.yMotion = grip.zMotion = ConfigurableJointMotion.Free;
                    grip.angularXMotion = grip.angularYMotion = grip.angularZMotion = ConfigurableJointMotion.Free;
                    grip.xDrive = grip.yDrive = grip.zDrive = new JointDrive { positionSpring = arms.GripSpring / names.Length,
                        positionDamper = arms.GripDamping / names.Length, maximumForce = arms.GripForceCap / names.Length };
                    grip.breakForce = arms.GripBreakForce; grip.breakTorque = arms.GripBreakTorque;
                    grip.enablePreprocessing = false; grip.enableCollision = false; grip.projectionMode = JointProjectionMode.None;
                }
                using var trace = new R06StructuralEventTrace(directory, row.scenario, target.GetComponentsInChildren<ConfigurableJoint>(), .02f);
                using var loads = new StreamWriter(directory + "/" + row.scenario + "_Loads.csv");
                loads.WriteLine("step,hand,connectedBody,alive,externalForceN,anchorSeparation,relativePointSpeed,estimatedDriveN,reactionN");
                for (var step = 0; step < 300; step++)
                {
                    trace.PrepareStep(step); sim.StepIsolatedTest();
                    for (var side = 0; side < hands.Length; side++)
                    {
                        var hand = hands[side]; var grip = grips[side];
                        if (step == 250 && grip != null) { Object.DestroyImmediate(grip); grips[side] = null; grip = null; }
                        var force = step < 50 || step >= 250 ? Vector3.zero : step < 150 ?
                            Vector3.back * (60f / hands.Length) + Vector3.up * (hand.mass * 9.81f) : Vector3.up * (160f / hands.Length);
                        force *= Mathf.Clamp01((step < 150 ? step - 50 : step - 150) * .02f);
                        hand.AddForce(force, ForceMode.Force);
                        if (grip == null) { loads.WriteLine(step + "," + side + ",,false," + F(force.magnitude) + ",0,0,0,0"); continue; }
                        var a = hand.position + hand.rotation * grip.anchor;
                        var b = grip.connectedBody.position + grip.connectedBody.rotation * grip.connectedAnchor;
                        var relative = hand.GetPointVelocity(a) - grip.connectedBody.GetPointVelocity(b);
                        var demand = Quaternion.Inverse(hand.rotation) * ((b - a) * grip.xDrive.positionSpring - relative * grip.xDrive.positionDamper);
                        var cap = grip.xDrive.maximumForce;
                        demand = new Vector3(Mathf.Clamp(demand.x, -cap, cap), Mathf.Clamp(demand.y, -cap, cap), Mathf.Clamp(demand.z, -cap, cap));
                        row.peakGripSeparation = Mathf.Max(row.peakGripSeparation, Vector3.Distance(a, b));
                        // Native joint reaction excludes drive effort; PD estimate is explicitly a separate column.
                        loads.WriteLine(string.Join(",", step, side, grip.connectedBody.name, true, F(force.magnitude), F(Vector3.Distance(a, b)), F(relative.magnitude), F(demand.magnitude), F(grip.currentForce.magnitude)));
                    }
                    scene.GetPhysicsScene().Simulate(.02f); trace.Sample(step);
                    var anchor = sim.MeasureAnchorError(); row.peakAnchor = Mathf.Max(row.peakAnchor, anchor);
                    if (row.firstFailureSeconds < 0 && anchor > .03f)
                    {
                        row.firstFailureSeconds = (step + 1) * .02f;
                        row.firstJoint = target.GetComponentsInChildren<ConfigurableJoint>().OrderByDescending(j =>
                            Vector3.Distance(j.GetComponent<Rigidbody>().position + j.GetComponent<Rigidbody>().rotation * j.anchor,
                                j.connectedBody.position + j.connectedBody.rotation * j.connectedAnchor)).First().name;
                    }
                    row.peakOmega = Mathf.Max(row.peakOmega, bodies.Max(b => b.angularVelocity.magnitude));
                    row.faulted |= sim.PhysicsFaulted;
                    row.finite &= bodies.All(b => CharacterRigProfile.Finite(b.position) && CharacterRigProfile.Finite(b.angularVelocity));
                    row.dynamic &= bodies.All(b => !b.isKinematic && b.useGravity);
                    if (!row.finite || anchor > .5f) { break; }
                }
                return row;
            }
            finally { foreach (var root in scene.GetRootGameObjects()) { Object.DestroyImmediate(root); } SceneManager.UnloadSceneAsync(scene); }
        }
        private static string F(float value) => value.ToString("R", CultureInfo.InvariantCulture);
    }
}
