using System;
using System.Collections.Generic;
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
    /// <summary>Controlled reconstruction of the passive foundation; no production asset mutations.</summary>
    public static class R06FoundationRecovery
    {
        private const string Pending = "R06.FoundationRecovery.Pending";
        private static readonly string[] Scenarios = { "NeutralRelease", "RelaxedRelease", "FlatFall", "SideFall", "BackFall", "ForwardFall", "Drop1m",
            "WallImpact", "PelvisImpulse", "TorsoImpulse", "HandImpulse", "HeadImpulse", "GroundCompression", "LimbContact", "SequentialImpacts", "TwoRagdolls", "ResetAfterFall", "NoGravityInitialization" };
        [Serializable] public sealed class Row
        {
            public string candidate, level, scope, firstJoint, worstLimitJoint;
            public int bodyCount, jointCount, colliderCount, firstStep = -1, longestViolationTicks;
            public float step, totalMass, maximumLogicalLimitViolation, settledLogicalLimitViolation, maximumNativeFrameViolation, cpuMilliseconds;
            public bool pure, dynamic, zeroDrives, topologyValid;
            public R06PassiveValidation.Metric metric;
            public JointMetric[] perJoint;
        }
        [Serializable] public sealed class JointMetric
        {
            public string joint, parent;
            public int firstFailureStep = -1, worstAnchorStep, failedSamples, longestFailureTicks, worstAngularStep;
            public float peakAnchor, settledAnchor, peakLogicalLimitViolation, settledLogicalLimitViolation;
        }
        [Serializable] private sealed class Report
        {
            public string run, unity, profileHash, status = "EXPERIMENTAL_NOT_PROMOTED";
            public int solverType;
            public string scope = "Independent pure PhysX reference; original scenarios/loads/thresholds. Smaller steps are isolated timestep candidates, not equivalent automatic-runtime acceptance. Angular values remain separate; no invented retrospective PASS.";
            public List<Row> rows = new();
        }
        private static string _directory;
        private static Report _report;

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
                try
                {
                    var settings = new SerializedObject(AssetDatabase.LoadAllAssetsAtPath("ProjectSettings/DynamicsManager.asset")[0]);
                    var property = settings.FindProperty("m_SolverType"); var original = property.intValue;
                    try
                    {
                        if (Environment.GetCommandLineArgs().Contains("-r06RecoveryTGS")) { property.intValue = 1; settings.ApplyModifiedPropertiesWithoutUndo(); }
                        Run();
                        _report.status = "DIAGNOSTIC_COMPLETE_NOT_PROMOTED"; SaveReport();
                    }
                    finally { settings.Update(); settings.FindProperty("m_SolverType").intValue = original; settings.ApplyModifiedPropertiesWithoutUndo(); }
                    EditorApplication.Exit(0);
                }
                catch (Exception error) { Debug.LogException(error); EditorApplication.Exit(1); }
            };
        }

        private static void Run()
        {
            var profile = AssetDatabase.LoadAssetAtPath<CharacterRigProfile>(R06PhysicsRigBuilder.ProfilePath); profile.Validate();
            _report = new Report { run = DateTime.UtcNow.ToString("yyyyMMdd_HHmmss"), unity = Application.unityVersion, profileHash = profile.Fingerprint };
            _report.solverType = new SerializedObject(AssetDatabase.LoadAllAssetsAtPath("ProjectSettings/DynamicsManager.asset")[0]).FindProperty("m_SolverType").intValue;
            _directory = R06PhysicsRigBuilder.Output + "/Recovery_" + _report.run; Directory.CreateDirectory(_directory);
            var args = Environment.GetCommandLineArgs();
            if (args.Contains("-r06RecoveryAngular"))
            {
                var settings = new SerializedObject(AssetDatabase.LoadAllAssetsAtPath("ProjectSettings/DynamicsManager.asset")[0]);
                foreach (var solver in new[] { 0, 1 })
                {
                    settings.Update(); settings.FindProperty("m_SolverType").intValue = solver; settings.ApplyModifiedPropertiesWithoutUndo();
                    foreach (var variant in new[] { "HeavyExtremities", "HeavyExtremitiesTargeted64", "HeavyExtremitiesContact10", "HeavyExtremitiesSwapBodies", "HeavyExtremitiesNoPreprocess" })
                    foreach (var dt in variant == "HeavyExtremities" ? new[] { .02f, .01f, .005f } : new[] { .02f })
                    foreach (var scenario in new[] { "HandImpulse", "SequentialImpacts", "SideFall", "Drop1m", "TwoRagdolls" })
                    { Add(Test(profile, "Clean15", variant, scenario, dt, null, "Solver" + solver + "AngularRecovery")); }
                }
                return;
            }
            if (args.Contains("-r06RecoverySelectFinal"))
            {
                // The uniform candidate's only positional failures are distal hand/head impulses.
                // Redistribute within 12kg, retaining all geometry and freedoms, then select by measured gates.
                foreach (var variant in new[] { "UniformMass", "BalancedExtremities", "HeavyExtremities" })
                foreach (var scenario in Scenarios)
                { Add(Test(profile, "Clean15", variant, scenario, .02f, null, "FinalMassComparison")); }
                var selected = _report.rows.GroupBy(r => r.candidate).OrderByDescending(g => g.Count(r => r.metric.passed))
                    .ThenBy(g => g.Max(r => r.maximumLogicalLimitViolation)).ThenBy(g => g.Max(r => r.metric.maxAnchor)).First().Key.Split('/')[1];
                File.WriteAllText(_directory + "/Selection.txt", selected + "\nExperimental only; ranked by positional gates, angular error, then separation. No candidate is promoted by this selection.");
                RunFinal(profile, selected); return;
            }
            if (args.Contains("-r06RecoveryFinal"))
            {
                var index = Array.IndexOf(args, "-r06CandidateVariant");
                RunFinal(profile, index >= 0 ? args[index + 1] : "UniformMass"); return;
            }
            if (args.Contains("-r06MassContactRecovery"))
            {
                foreach (var variant in new[] { "UniformMass", "UniformMassPawShell", "UniformMassContact10", "UniformMassPawShellContact10" })
                foreach (var scenario in Scenarios)
                { Add(Test(profile, "Clean15", variant, scenario, .02f, null, "MassAndLimitRefinement")); }
                return;
            }
            if (args.Contains("-r06UniformRecovery"))
            {
                var settings = new SerializedObject(AssetDatabase.LoadAllAssetsAtPath("ProjectSettings/DynamicsManager.asset")[0]);
                foreach (var solver in new[] { 0, 1 })
                {
                    settings.Update(); settings.FindProperty("m_SolverType").intValue = solver; settings.ApplyModifiedPropertiesWithoutUndo();
                    foreach (var variant in new[] { "UniformMass", "UniformMassDistal64" })
                    foreach (var dt in new[] { .02f, .01f, .005f })
                    foreach (var scenario in new[] { "HandImpulse", "Drop1m", "SideFall", "TwoRagdolls" })
                    { Add(Test(profile, "Clean15", variant, scenario, dt, null, "Solver" + solver + "UniformRefinement")); }
                }
                return;
            }
            if (args.Contains("-r06RecoveryResolution"))
            {
                var settings = new SerializedObject(AssetDatabase.LoadAllAssetsAtPath("ProjectSettings/DynamicsManager.asset")[0]);
                foreach (var solver in new[] { 0, 1 })
                {
                    settings.Update(); settings.FindProperty("m_SolverType").intValue = solver; settings.ApplyModifiedPropertiesWithoutUndo();
                    foreach (var dt in new[] { .02f, .005f, .002f, .001f })
                    foreach (var scenario in new[] { "HandImpulse", "Drop1m", "SideFall", "TwoRagdolls" })
                    { Add(Test(profile, "Clean15", "Base", scenario, dt, null, "Solver" + solver + "Resolution")); }
                }
                return;
            }
            if (args.Contains("-r06PairRecovery"))
            {
                foreach (var variant in new[] { "Base", "SwapBodies", "FreeAngular", "FreeTwist", "FreeSwing", "DistalIterations64", "VelocityIterations16", "MassScale", "SweepCCD", "Recenter", "NoPreprocess", "Inertia4" })
                foreach (var dt in new[] { .02f, .005f, .001f })
                { Add(Test(profile, "Clean15", variant, "ChildImpulse", dt, new[] { 4, 5 }, "IsolatedWrist")); }
                return;
            }
            if (args.Contains("-r06RecoveryCausality"))
            {
                foreach (var variant in new[] { "Base", "FreeAngular", "DistalIterations64", "Inertia4" })
                foreach (var dt in new[] { .02f, .005f, .001f })
                { Add(Test(profile, "Clean15", variant, "ChildImpulseNoContacts", dt, new[] { 4, 5 }, "IdenticalRestNoContacts")); }
                return;
            }
            if (args.Contains("-r06RecoverySweep"))
            {
                var settings = new SerializedObject(AssetDatabase.LoadAllAssetsAtPath("ProjectSettings/DynamicsManager.asset")[0]);
                foreach (var solver in new[] { 0, 1 })
                {
                settings.Update(); settings.FindProperty("m_SolverType").intValue = solver; settings.ApplyModifiedPropertiesWithoutUndo();
                foreach (var variant in new[] { "Base", "SwapBodies", "DistalIterations64", "VelocityIterations16", "LimitSpring", "MassScale", "SweepCCD", "Projection5mm", "Recenter", "NoPreprocess", "Inertia4", "NoSelf", "LinearLimitHard", "LinearLimitSoft", "Hands06", "UniformMass", "ShoulderCone85" })
                foreach (var scenario in new[] { "HandImpulse", "Drop1m", "SideFall", "TwoRagdolls" })
                { Add(Test(profile, "Clean15", variant, scenario, .02f, null, "Solver" + solver + "ControlledSweep")); }
                }
                return;
            }
            // Each actual anatomical joint has two dynamic bodies, actual primitive geometry and a non-origin parent anchor.
            for (var i = 1; i < 15; i++)
            foreach (var scenario in new[] { "NeutralRelease", "Drop1m", "ChildImpulse" })
            { Add(Test(profile, "Clean15", "Base", scenario, .02f, new[] { profile.Bodies[i].Parent, i }, "Pair_" + profile.Bodies[i].Id)); }
            var levels = new[] { new[] { 0, 1, 2 }, new[] { 0, 1, 2, 6, 7, 8 }, new[] { 0, 1, 2, 6, 7, 8, 12, 13, 14 },
                new[] { 0, 1, 2, 3, 4, 5, 6, 7, 8, 12, 13, 14 }, Enumerable.Range(0, 15).ToArray() };
            for (var level = 0; level < levels.Length; level++)
            {
                // Failures are isolated by the already-recorded corresponding pairs. Later levels remain diagnostic, never promoted.
                foreach (var scenario in new[] { "NeutralRelease", "Drop1m", "PelvisImpulse", "ChildImpulse" })
                { Add(Test(profile, "Clean15", "Base", scenario, .02f, levels[level], "Incremental_" + (level + 2))); }
            }
            foreach (var layout in new[] { "Clean15", "ShortLeg13", "Reduced11" })
            foreach (var dt in new[] { .02f, .005f })
            foreach (var scenario in Scenarios) { Add(Test(profile, layout, "Base", scenario, dt, null, "FullComparison")); }
            // Trace all eight original failures with the existing coordinator for attribution against the pure reference.
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(R06PhysicsRigBuilder.PrefabPath);
            foreach (var scenario in Scenarios)
            {
                var failedBefore = new[] { "SideFall", "Drop1m", "PelvisImpulse", "TorsoImpulse", "HandImpulse", "HeadImpulse", "TwoRagdolls", "ResetAfterFall" }.Contains(scenario);
                Add(new Row { candidate = "Existing15", level = "CoordinatorReference", step = .02f, bodyCount = 15, jointCount = 14, colliderCount = 15,
                    metric = R06PassiveValidation.Test(prefab, scenario, null, failedBefore ? _directory + "/Existing15" : null) });
            }
            R06PassiveValidation.Lifecycle(prefab, _directory + "/Existing_Lifecycle_100.json");
        }

        private static void Add(Row row)
        {
            _report.rows.Add(row);
            SaveReport();
            Debug.Log($"Recovery {row.candidate} {row.level} {row.metric.scenario} dt={row.step}: anchor={row.metric.maxAnchor:F6}, angular={row.maximumLogicalLimitViolation:F2}, positional={row.metric.passed}");
        }

        private static void SaveReport()
        {
            var path = _directory + "/Physics_Candidate_Comparison.json";
            File.WriteAllText(path + ".tmp", JsonUtility.ToJson(_report, true));
            // Windows indexers/readers can briefly hold the old file without delete sharing.
            for (var attempt = 0; ; attempt++)
            {
                try
                {
                    if (File.Exists(path)) { File.Replace(path + ".tmp", path, null); } else { File.Move(path + ".tmp", path); }
                    return;
                }
                catch (IOException) when (attempt < 9) { System.Threading.Thread.Sleep(100); }
            }
        }

        private static void RunFinal(CharacterRigProfile profile, string variant)
        {
            // Recheck every pair before adding its chain. Failures are explicitly retained and later levels are diagnostic only.
            for (var i = 1; i < 15; i++)
            foreach (var scenario in new[] { "NeutralRelease", "Drop1m", "ChildImpulse" })
            { Add(Test(profile, "Clean15", variant, scenario, .02f, new[] { profile.Bodies[i].Parent, i }, "Pair_" + profile.Bodies[i].Id)); }
            var levels = new[] { new[] { 0, 1, 2 }, new[] { 0, 1, 2, 6, 7, 8 }, new[] { 0, 1, 2, 6, 7, 8, 12, 13, 14 },
                new[] { 0, 1, 2, 3, 4, 5, 6, 7, 8, 12, 13, 14 }, Enumerable.Range(0, 15).ToArray() };
            for (var level = 0; level < levels.Length; level++)
            {
                foreach (var scenario in new[] { "NeutralRelease", "Drop1m", "PelvisImpulse", "ChildImpulse" })
                { Add(Test(profile, "Clean15", variant, scenario, .02f, levels[level], "Incremental_" + (level + 2))); }
                // Isolate newly added chain whenever the preceding level failed, before continuing diagnostic construction.
                if (_report.rows.Any(r => r.level == "Incremental_" + (level + 2) && !r.metric.passed))
                {
                    var chain = level == 1 ? new[] { 0, 6, 7, 8 } : level == 2 ? new[] { 0, 12, 13, 14 } :
                        level == 3 ? new[] { 1, 3, 4, 5 } : level == 4 ? new[] { 1, 9, 10, 11 } : new[] { 0, 1, 2 };
                    foreach (var scenario in new[] { "Drop1m", "ChildImpulse" })
                    { Add(Test(profile, "Clean15", variant, scenario, .02f, chain, "FailedChainIsolation_" + (level + 2))); }
                }
            }
            foreach (var layout in new[] { "Clean15", "ShortLeg13", "Reduced11" })
            foreach (var scenario in Scenarios)
            { Add(Test(profile, layout, "Base", scenario, .02f, null, "FinalLayoutComparison")); }
            foreach (var scenario in Scenarios)
            { Add(Test(profile, "Clean15", variant, scenario, .02f, null, "RetainedCandidate")); }
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(R06PhysicsRigBuilder.PrefabPath);
            foreach (var scenario in Scenarios)
            {
                Add(new Row { candidate = "Existing15", level = "CoordinatorReference", step = .02f, bodyCount = 15, jointCount = 14, colliderCount = 15,
                    metric = R06PassiveValidation.Test(prefab, scenario, null, _directory + "/Existing15") });
            }
            R06PassiveValidation.Lifecycle(prefab, _directory + "/Existing_Lifecycle_100.json");
            SaveCandidate(profile, variant);
            var oldParity = R06PhysicsRigBuilder.Output + "/Runtime_Corrective_Parity.json";
            File.Copy(oldParity, _directory + "/Corrective_Parity_Before.json");
            R06CorrectiveValidation.Run();
            File.Copy(oldParity, _directory + "/Corrective_Parity_After.json");
        }

        [Serializable] private sealed class BodyConfiguration
        {
            public string id; public float mass; public int solverIterations, velocityIterations;
            public Vector3 centerOfMass, inertiaTensor; public Quaternion inertiaRotation;
        }
        [Serializable] private sealed class CandidateConfiguration
        {
            public string variant, sourceProfile, prefab, status = "RETAINED_EXPERIMENTAL_NOT_PROMOTED";
            public float timestep = .02f; public int solverType; public BodyConfiguration[] bodies;
            public bool[] lifecycleCycles;
        }

        private static void SaveCandidate(CharacterRigProfile profile, string variant)
        {
            var scene = SceneManager.CreateScene("RecoverySave_" + Guid.NewGuid().ToString("N"), new CreateSceneParameters(LocalPhysicsMode.Physics3D));
            var rig = new R06PurePhysicsFixture(profile, scene, "Clean15"); Configure(rig, variant); Physics.SyncTransforms();
            var path = "Assets/_Project/Prefabs/Characters/Cat/R06/PhysicsFirst/Recovery/PF_R06_" + variant + ".prefab";
            Directory.CreateDirectory(Path.GetDirectoryName(path));
            PrefabUtility.SaveAsPrefabAsset(rig.Root, path);
            var result = new CandidateConfiguration { variant = variant, sourceProfile = profile.Fingerprint, prefab = path,
                solverType = new SerializedObject(AssetDatabase.LoadAllAssetsAtPath("ProjectSettings/DynamicsManager.asset")[0]).FindProperty("m_SolverType").intValue,
                bodies = rig.Bodies.Select(b => new BodyConfiguration { id = b.name, mass = b.mass, solverIterations = b.solverIterations,
                    velocityIterations = b.solverVelocityIterations, centerOfMass = b.centerOfMass, inertiaTensor = b.inertiaTensor, inertiaRotation = b.inertiaTensorRotation }).ToArray(),
                lifecycleCycles = new bool[100] };
            for (var i = 0; i < 100; i++)
            {
                rig.Root.SetActive(false); rig.Root.SetActive(true);
                rig.Reset(new Vector3(i % 3, 1, 0), Quaternion.Euler(0, i * 13, 0));
                var valid = rig.Joints.Max(AnchorError) <= .0001f && rig.ValidateExclusions() &&
                    rig.Bodies.All(b => !b.isKinematic && b.useGravity && b.linearVelocity.sqrMagnitude < 1e-10f && b.angularVelocity.sqrMagnitude < 1e-10f);
                scene.GetPhysicsScene().Simulate(.02f);
                result.lifecycleCycles[i] = valid && rig.Joints.Max(AnchorError) <= .03f && rig.Bodies.All(b => CharacterRigProfile.Finite(b.position)) &&
                    rig.Root.GetComponentsInChildren<Rigidbody>().Length == 15 && rig.Root.GetComponentsInChildren<Joint>().Length == 14;
            }
            File.WriteAllText(_directory + "/Retained_Physics_Configuration.json", JsonUtility.ToJson(result, true));
            Object.DestroyImmediate(rig.Root); SceneManager.UnloadSceneAsync(scene);
        }

        private static void Configure(R06PurePhysicsFixture rig, string variant)
        {
            foreach (var b in rig.Bodies)
            {
                if ((variant == "DistalIterations64" || variant == "UniformMassDistal64") && (b.name.Contains("Hand") || b.name.Contains("Foot") || b.name.Contains("Lower"))) { b.solverIterations = 64; }
                if (variant == "VelocityIterations16") { b.solverVelocityIterations = 16; }
                if (variant == "SweepCCD") { b.collisionDetectionMode = CollisionDetectionMode.ContinuousDynamic; }
                if (variant == "Inertia4" && (b.name.Contains("Hand") || b.name.Contains("LowerArm"))) { b.inertiaTensor *= 4; }
                if (variant == "Hands06") { b.mass = b.name.EndsWith("Hand") ? .6f : b.mass * (10.8f / 11.52f); }
                if (variant.StartsWith("UniformMass")) { b.mass = .8f * rig.SemanticBodies.Count(candidate => candidate == b); }
                if (variant == "BalancedExtremities" || variant.StartsWith("HeavyExtremities"))
                {
                    var heavy = variant.StartsWith("HeavyExtremities");
                    b.mass = b.name == "Head" ? (heavy ? 1.44f : 1.2f) : b.name.EndsWith("Hand") ? (heavy ? 1.2f : 1f) : (heavy ? .68f : 8.8f / 12);
                }
                // Additional iterations only on the hip/wrist constraint endpoints, not every body.
                if (variant == "HeavyExtremitiesTargeted64" &&
                    (b.name == "Pelvis" || b.name.EndsWith("UpperLeg") || b.name.EndsWith("LowerArm") || b.name.EndsWith("Hand")))
                { b.solverIterations = 64; }
                // 1.5 * solid-sphere inertia remains below the 5/3 thin-shell upper bound at the same radius and mass.
                if (variant.Contains("PawShell") && b.name.EndsWith("Hand")) { b.inertiaTensor *= 1.5f; }
            }
            foreach (var j in rig.Joints)
            {
                if (variant.EndsWith("NoPreprocess")) { j.enablePreprocessing = false; }
                if (variant.EndsWith("SwapBodies")) { j.swapBodies = true; }
                if (variant == "FreeAngular") { j.angularXMotion = j.angularYMotion = j.angularZMotion = ConfigurableJointMotion.Free; }
                if (variant == "FreeTwist") { j.angularXMotion = ConfigurableJointMotion.Free; }
                if (variant == "FreeSwing") { j.angularYMotion = j.angularZMotion = ConfigurableJointMotion.Free; }
                if (variant == "MassScale") { j.connectedMassScale = j.connectedBody.mass / j.GetComponent<Rigidbody>().mass; }
                if (variant == "Projection5mm") { j.projectionMode = JointProjectionMode.PositionAndRotation; j.projectionDistance = .005f; j.projectionAngle = 2; }
                if (variant == "LimitSpring") { j.angularXLimitSpring = j.angularYZLimitSpring = new SoftJointLimitSpring { spring = 100, damper = 10 }; }
                if (variant.StartsWith("LinearLimit"))
                {
                    j.xMotion = j.yMotion = j.zMotion = ConfigurableJointMotion.Limited;
                    j.linearLimit = new SoftJointLimit { limit = .001f, contactDistance = .0001f };
                    if (variant == "LinearLimitSoft") { j.linearLimitSpring = new SoftJointLimitSpring { spring = 20000, damper = 100 }; }
                }
                if (variant == "ShoulderCone85" && j.name.Contains("UpperArm"))
                { j.angularYLimit = j.angularZLimit = new SoftJointLimit { limit = 85 }; }
                if (variant.Contains("Contact10"))
                {
                    var low = j.lowAngularXLimit; low.contactDistance = 10; j.lowAngularXLimit = low;
                    var high = j.highAngularXLimit; high.contactDistance = 10; j.highAngularXLimit = high;
                    var y = j.angularYLimit; y.contactDistance = 10; j.angularYLimit = y;
                    var z = j.angularZLimit; z.contactDistance = 10; j.angularZLimit = z;
                }
            }
            if (variant == "NoSelf")
            {
                for (var a = 0; a < rig.Colliders.Length; a++)
                for (var b = a + 1; b < rig.Colliders.Length; b++) { Physics.IgnoreCollision(rig.Colliders[a], rig.Colliders[b]); }
            }
            if (variant != "Recenter") { return; }
            // Coordinate-only rebase to COM: retain each world collider pose, world pivot, mass and automatic inertia.
            var worldAnchors = rig.Joints.Select(j => j.transform.TransformPoint(j.anchor)).ToArray();
            foreach (var b in rig.Bodies)
            {
                var children = rig.Colliders.Where(c => c.attachedRigidbody == b).Select(c => c.transform).ToArray();
                var positions = children.Select(t => t.position).ToArray(); var center = b.worldCenterOfMass;
                b.position = center; b.transform.position = center;
                for (var c = 0; c < children.Length; c++) { children[c].position = positions[c]; }
                b.ResetCenterOfMass(); b.ResetInertiaTensor();
            }
            for (var i = 0; i < rig.Joints.Length; i++)
            { var j = rig.Joints[i]; j.anchor = j.transform.InverseTransformPoint(worldAnchors[i]); j.connectedAnchor = j.connectedBody.transform.InverseTransformPoint(worldAnchors[i]); }
            Physics.SyncTransforms();
        }

        private static Row Test(CharacterRigProfile profile, string layout, string variant, string name, float dt, int[] subset, string level)
        {
            var watch = System.Diagnostics.Stopwatch.StartNew();
            var scene = SceneManager.CreateScene("Recovery_" + Guid.NewGuid().ToString("N"), new CreateSceneParameters(LocalPhysicsMode.Physics3D));
            var rig = new R06PurePhysicsFixture(profile, scene, layout, subset);
            var rigs = new List<R06PurePhysicsFixture> { rig };
            var floor = new GameObject("Ground"); SceneManager.MoveGameObjectToScene(floor, scene);
            floor.transform.position = new Vector3(0, -.25f, 0); var ground = floor.AddComponent<BoxCollider>();
            ground.size = subset == null ? new Vector3(40, .5f, 40) : new Vector3(2000, .5f, 2000);
            var colliders = new List<Collider>(rig.Colliders) { ground };
            var rotation = name == "SideFall" ? Quaternion.Euler(0, 0, 80) : name == "BackFall" ? Quaternion.Euler(-80, 0, 0) :
                name == "ForwardFall" || name == "FlatFall" ? Quaternion.Euler(80, 0, 0) : Quaternion.identity;
            var offset = name.Contains("Fall") ? Vector3.up * 1.5f : Vector3.up * .05f;
            if (name == "GroundCompression") { offset = Vector3.down * .03f; }
            rig.Reset(offset, rotation);
            if (name == "Drop1m") { rig.Reset(offset + Vector3.up * (1 - rig.Colliders.Min(c => c.bounds.min.y)), rotation); }
            if (name == "WallImpact")
            {
                var wall = new GameObject("Wall"); SceneManager.MoveGameObjectToScene(wall, scene); wall.transform.position = new Vector3(0, 1, .7f);
                var box = wall.AddComponent<BoxCollider>(); box.size = new Vector3(5, 3, .2f); colliders.Add(box);
            }
            if (name == "TwoRagdolls")
            {
                var second = new R06PurePhysicsFixture(profile, scene, layout); rigs.Add(second);
                second.Reset(new Vector3(0, 2.5f, 0), Quaternion.Euler(0, 0, 80)); colliders.AddRange(second.Colliders);
            }
            if (name == "RelaxedRelease" || name == "LimbContact") { rig.Fold(name == "RelaxedRelease"); }
            foreach (var fixture in rigs) { Configure(fixture, variant); }
            var bodies = rigs.SelectMany(r => r.Bodies).ToArray(); var joints = rigs.SelectMany(r => r.Joints).ToArray();
            if (name == "NoGravityInitialization") { foreach (var b in bodies) { b.useGravity = false; } }
            if (name.EndsWith("NoContacts")) { foreach (var b in bodies) { b.useGravity = false; b.detectCollisions = false; } }
            Physics.SyncTransforms();
            var row = new Row { candidate = layout + "/" + variant, level = level, step = dt, totalMass = rig.Bodies.Sum(b => b.mass),
                bodyCount = rig.Bodies.Length, jointCount = rig.Joints.Length, colliderCount = rig.Colliders.Length,
                pure = rigs.All(r => r.Root.GetComponentsInChildren<MonoBehaviour>().Length == 0),
                topologyValid = joints.All(j => j.connectedBody != null && j.GetComponent<Rigidbody>() != j.connectedBody),
                scope = "Pure PhysX, no per-step pose/velocity writes. Scenario-specific loads unchanged. Anchor failures use 30mm transient / 10mm from 15s. Angular measurements independent of positional PASS.",
                perJoint = joints.Select(j => new JointMetric { joint = j.name, parent = j.connectedBody.name }).ToArray() };
            var metric = new R06PassiveValidation.Metric { scenario = name, bindAnchor = joints.Max(AnchorError),
                collisionPolicyPassed = rigs.All(r => r.ValidateExclusions()),
                effectiveSettingsPassed = bodies.All(b => b.mass > 0 && float.IsFinite(b.mass) &&
                    CharacterRigProfile.Finite(b.inertiaTensor) && b.inertiaTensor.x > 0 && b.inertiaTensor.y > 0 && b.inertiaTensor.z > 0 &&
                    b.solverIterations == ExpectedPositionIterations(b, profile, variant) &&
                    b.solverVelocityIterations == (variant == "VelocityIterations16" ? 16 : profile.SolverVelocityIterations) &&
                    b.collisionDetectionMode == (variant == "SweepCCD" ? CollisionDetectionMode.ContinuousDynamic : CollisionDetectionMode.ContinuousSpeculative) &&
                    b.maxAngularVelocity == profile.MaxAngularVelocity && b.maxDepenetrationVelocity == profile.MaxDepenetrationVelocity &&
                    b.sleepThreshold == profile.SleepThreshold && b.useGravity == !(name == "NoGravityInitialization" || name.EndsWith("NoContacts"))) &&
                    joints.All(j => !j.autoConfigureConnectedAnchor && !j.enableCollision &&
                        j.projectionMode == (variant == "Projection5mm" ? JointProjectionMode.PositionAndRotation : JointProjectionMode.None)) };
            row.metric = metric;
            var traced = Environment.GetCommandLineArgs().Contains("-r06RecoveryTrace") || level == "RetainedCandidate";
            using var trace = traced ? new R06StructuralEventTrace(_directory + "/" + layout + "_" + variant + "_" + dt.ToString("F3", System.Globalization.CultureInfo.InvariantCulture), level + "_" + name, joints, dt) : null;
            var pairs = new List<(Collider a, Collider b)>();
            for (var a = 0; a < colliders.Count; a++)
            for (var b = a + 1; b < colliders.Count; b++)
            {
                if (colliders[a].attachedRigidbody == colliders[b].attachedRigidbody || Physics.GetIgnoreCollision(colliders[a], colliders[b])) { continue; }
                pairs.Add((colliders[a], colliders[b]));
            }
            var durations = new int[pairs.Count]; var violations = new int[joints.Length];
            var sampleCount = Mathf.RoundToInt(20 / dt); var settledStart = Mathf.RoundToInt(15 / dt);
            var energyMiddle = Mathf.RoundToInt(17.5f / dt); var energyWindowSamples = Mathf.RoundToInt(2.5f / dt);
            for (var step = 0; step < sampleCount; step++)
            {
                if (step == Mathf.RoundToInt(.4f / dt) || name == "SequentialImpacts" && (step == Mathf.RoundToInt(2 / dt) || step == Mathf.RoundToInt(4 / dt) || step == Mathf.RoundToInt(6 / dt)))
                {
                    var index = name == "HandImpulse" ? 5 : name == "HeadImpulse" ? 2 : name == "PelvisImpulse" ? 0 : name.StartsWith("ChildImpulse") ? (subset?.Last() ?? 14) : 1;
                    if (name.Contains("Impulse") || name == "WallImpact" || name == "SequentialImpacts") { rig.SemanticBodies[index].AddForce(Vector3.forward * 10, ForceMode.Impulse); }
                }
                if (step == Mathf.RoundToInt(10 / dt) && name == "ResetAfterFall") { rig.Reset(Vector3.up, Quaternion.identity); }
                trace?.PrepareStep(step);
                scene.GetPhysicsScene().Simulate(dt); metric.samples++;
                trace?.Sample(step);
                for (var j = 0; j < joints.Length; j++)
                {
                    var joint = joints[j]; var error = AnchorError(joint);
                    var gate = step >= settledStart ? .01f : .03f;
                    violations[j] = error > gate ? violations[j] + 1 : 0;
                    row.longestViolationTicks = Mathf.Max(row.longestViolationTicks, violations[j]);
                    if (error > gate && row.firstStep < 0) { row.firstStep = step; row.firstJoint = joint.name; }
                    var jointMetric = row.perJoint[j];
                    if (error > jointMetric.peakAnchor) { jointMetric.peakAnchor = error; jointMetric.worstAnchorStep = step; }
                    if (step >= settledStart) { jointMetric.settledAnchor = Mathf.Max(jointMetric.settledAnchor, error); }
                    if (error > gate)
                    {
                        jointMetric.failedSamples++; jointMetric.longestFailureTicks = Mathf.Max(jointMetric.longestFailureTicks, violations[j]);
                        if (jointMetric.firstFailureStep < 0) { jointMetric.firstFailureStep = step; }
                    }
                    var actual = Quaternion.Inverse(joint.connectedBody.rotation) * joint.transform.rotation;
                    var limits = new Vector4(-joint.highAngularXLimit.limit, -joint.lowAngularXLimit.limit, joint.angularYLimit.limit, joint.angularZLimit.limit);
                    if (joint.angularXMotion == ConfigurableJointMotion.Free) { limits.x = -180; limits.y = 180; }
                    if (joint.angularYMotion == ConfigurableJointMotion.Free) { limits.z = 179.9f; }
                    if (joint.angularZMotion == ConfigurableJointMotion.Free) { limits.w = 179.9f; }
                    var bounded = JointTargetMath.Clamp(actual, Quaternion.identity, JointTargetMath.Frame(joint.axis, joint.secondaryAxis), limits,
                        joint.angularYMotion == ConfigurableJointMotion.Locked, 0, out _);
                    var angular = Quaternion.Angle(actual, bounded);
                    if (angular > jointMetric.peakLogicalLimitViolation) { jointMetric.peakLogicalLimitViolation = angular; jointMetric.worstAngularStep = step; }
                    if (step >= settledStart) { jointMetric.settledLogicalLimitViolation = Mathf.Max(jointMetric.settledLogicalLimitViolation, angular); }
                    var nativeLimits = new Vector4(joint.lowAngularXLimit.limit, joint.highAngularXLimit.limit, limits.z, limits.w);
                    var nativeActual = Quaternion.Inverse(actual);
                    var nativeBounded = JointTargetMath.Clamp(nativeActual, Quaternion.identity, JointTargetMath.Frame(joint.axis, joint.secondaryAxis), nativeLimits,
                        joint.angularYMotion == ConfigurableJointMotion.Locked, 0, out _);
                    row.maximumNativeFrameViolation = Mathf.Max(row.maximumNativeFrameViolation, Quaternion.Angle(nativeActual, nativeBounded));
                    if (angular > row.maximumLogicalLimitViolation) { row.maximumLogicalLimitViolation = angular; row.worstLimitJoint = joint.name; }
                    if (step >= settledStart) { row.settledLogicalLimitViolation = Mathf.Max(row.settledLogicalLimitViolation, angular); }
                }
                foreach (var joint in joints)
                {
                    var error = Vector3.Distance(joint.transform.TransformPoint(joint.anchor), joint.connectedBody.transform.TransformPoint(joint.connectedAnchor));
                    if (error > metric.maxAnchor) { metric.maxAnchor = error; metric.worstAnchorJoint = joint.name; metric.worstAnchorStep = step; }
                    if (step >= settledStart) { metric.settledAnchor = Mathf.Max(metric.settledAnchor, error); }
                    // This diagnostic rig has identity relative rest rotations; X is the profile's local twist axis.
                    // Observe every limited-X joint, not only hinges. Positional pass is NOT angular acceptance.
                    var relative = Quaternion.Inverse(joint.connectedBody.rotation) * joint.transform.rotation;
                    var qv = new Vector3(relative.x, relative.y, relative.z);
                    var angle = Mathf.DeltaAngle(0, 2 * Mathf.Atan2(Vector3.Dot(qv, joint.axis), relative.w) * Mathf.Rad2Deg);
                    var violation = Mathf.Max(0, Mathf.Max(-joint.highAngularXLimit.limit - angle, angle + joint.lowAngularXLimit.limit));
                    if (joint.angularXMotion == ConfigurableJointMotion.Limited)
                    {
                        if (violation > metric.maxAllJointTwistViolationDegrees)
                        {
                            metric.maxAllJointTwistViolationDegrees = violation;
                            metric.worstAllJointTwistJoint = joint.name; metric.worstAllJointTwistStep = step;
                        }
                        if (step >= settledStart)
                        { metric.settledAllJointTwistViolationDegrees = Mathf.Max(metric.settledAllJointTwistViolationDegrees, violation); }
                    }
                    if (joint.angularYMotion == ConfigurableJointMotion.Locked)
                    {
                        // Relative rotation about X preserves the hinge axis. Any deflection is locked Y/Z swing.
                        var lockedSwing = Vector3.Angle(joint.axis, relative * joint.axis);
                        if (violation > metric.maxHingeLimitViolationDegrees)
                        { metric.maxHingeLimitViolationDegrees = violation; metric.worstHingeJoint = joint.name; metric.worstHingeStep = step; }
                        if (lockedSwing > metric.maxLockedSwingDegrees)
                        { metric.maxLockedSwingDegrees = lockedSwing; metric.worstLockedSwingJoint = joint.name; metric.worstLockedSwingStep = step; }
                        if (step >= settledStart)
                        {
                            metric.settledHingeLimitViolationDegrees = Mathf.Max(metric.settledHingeLimitViolationDegrees, violation);
                            metric.settledLockedSwingDegrees = Mathf.Max(metric.settledLockedSwingDegrees, lockedSwing);
                        }
                    }
                }
                var energy = 0f;
                foreach (var body in bodies)
                {
                    var omega = Quaternion.Inverse(body.rotation * body.inertiaTensorRotation) * body.angularVelocity;
                    energy += .5f * (body.mass * body.linearVelocity.sqrMagnitude + Vector3.Dot(Vector3.Scale(body.inertiaTensor, omega), omega));
                    metric.maxSpeed = Mathf.Max(metric.maxSpeed, body.linearVelocity.magnitude); metric.maxAngularSpeed = Mathf.Max(metric.maxAngularSpeed, body.angularVelocity.magnitude);
                    if (!CharacterRigProfile.Finite(body.position) || !CharacterRigProfile.Finite(body.linearVelocity) || !CharacterRigProfile.Finite(body.angularVelocity) || !float.IsFinite(Quaternion.Dot(body.rotation, body.rotation))) { metric.nonfinite++; }
                }
                if (step >= settledStart && step < energyMiddle) { metric.energyFirstHalf += energy / energyWindowSamples; }
                if (step >= energyMiddle) { metric.energyLastHalf += energy / energyWindowSamples; }
                for (var p = 0; p < pairs.Count; p++)
                {
                    var pair = pairs[p];
                    var overlap = Physics.ComputePenetration(pair.a, pair.a.transform.position, pair.a.transform.rotation,
                        pair.b, pair.b.transform.position, pair.b.transform.rotation, out _, out var depth);
                    if (!overlap) { depth = 0; }
                    if (depth > metric.maxPenetration) { metric.maxPenetration = depth; metric.worstPenetrationPair = pair.a.transform.parent?.name + "/" + pair.b.transform.parent?.name; }
                    if (step >= settledStart) { metric.settledPenetration = Mathf.Max(metric.settledPenetration, depth); }
                    durations[p] = depth > .02f ? durations[p] + 1 : 0;
                    if (durations[p] == Mathf.RoundToInt(.5f / dt)) { metric.persistentPenetrations++; metric.persistentPairs += pair.a.transform.parent?.name + "/" + (pair.b.transform.parent?.name ?? pair.b.name) + "@" + step + "; "; }
                }

            }
            row.dynamic = bodies.All(b => !b.isKinematic);
            row.zeroDrives = joints.All(j => j.slerpDrive.maximumForce + j.angularXDrive.maximumForce + j.angularYZDrive.maximumForce + j.xDrive.maximumForce + j.yDrive.maximumForce + j.zDrive.maximumForce == 0);
            metric.passed = row.pure && row.dynamic && row.zeroDrives && row.topologyValid && metric.effectiveSettingsPassed && metric.collisionPolicyPassed && metric.bindAnchor <= .0001f && metric.maxAnchor <= .03f && metric.settledAnchor <= .01f && metric.settledPenetration <= .01f &&
                metric.persistentPenetrations == 0 && metric.nonfinite == 0 && metric.maxSpeed <= 100 && metric.maxAngularSpeed <= 500 &&
                metric.energyLastHalf <= metric.energyFirstHalf * 1.05f + .001f;

            watch.Stop(); row.cpuMilliseconds = (float)watch.Elapsed.TotalMilliseconds;
            foreach (var fixture in rigs) { Object.DestroyImmediate(fixture.Root); }
            Object.DestroyImmediate(floor);
            foreach (var root in scene.GetRootGameObjects()) { Object.DestroyImmediate(root); }
            SceneManager.UnloadSceneAsync(scene);
            return row;
        }

        private static float AnchorError(ConfigurableJoint j) => Vector3.Distance(j.transform.TransformPoint(j.anchor), j.connectedBody.transform.TransformPoint(j.connectedAnchor));

        private static int ExpectedPositionIterations(Rigidbody body, CharacterRigProfile profile, string variant)
        {
            if ((variant == "DistalIterations64" || variant == "UniformMassDistal64") &&
                (body.name.Contains("Hand") || body.name.Contains("Foot") || body.name.Contains("Lower"))) { return 64; }
            if (variant == "HeavyExtremitiesTargeted64" &&
                (body.name == "Pelvis" || body.name.EndsWith("UpperLeg") || body.name.EndsWith("LowerArm") || body.name.EndsWith("Hand"))) { return 64; }
            return profile.SolverIterations;
        }
    }
}
