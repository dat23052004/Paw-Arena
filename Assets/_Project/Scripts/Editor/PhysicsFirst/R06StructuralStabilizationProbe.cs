using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using PawArena.Gameplay.Characters.PhysicsFirst;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace PawArena.Editor.PhysicsFirst
{
    /// <summary>Controlled main-project experiments on disposable instances. Never promotes a candidate or changes assets.</summary>
    public static class R06StructuralStabilizationProbe
    {
        private const string Pending = "R06.Stabilization.Pending";
        [Serializable] private sealed class Candidate
        { public string name; public R06PassiveValidation.Metric[] scenarios; }
        [Serializable] private sealed class Report
        {
            public string status = "DIAGNOSTIC_NOT_ACCEPTED", project, unity, profileHash, run;
            public string runtimeRevision = CharacterSimulation.RuntimeRevision;
            public bool lifecyclePassed; public int lifecycleCycles;
            public string contract = "Stabilization_Experiment_Contract.md; unchanged P02_Test_Envelope thresholds. Named overrides affect disposable instances only; production assets/settings unchanged. Projection, free-angular and Remove* causal interventions are non-acceptance diagnostics. Remove* variants change contact/gravity only at the impulse boundary.";
            public Candidate[] candidates;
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
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(R06PhysicsRigBuilder.PrefabPath);
            var run = DateTime.UtcNow.ToString("yyyyMMdd_HHmmss");
            var directory = R06PhysicsRigBuilder.Output + "/Stabilization_" + run;
            Directory.CreateDirectory(directory);
            var report = new Report { run = run, project = Application.dataPath, unity = Application.unityVersion,
                profileHash = prefab.GetComponent<CharacterSimulation>().Profile.Fingerprint };
            var results = new List<Candidate>();
            var args = Environment.GetCommandLineArgs();
            var variants = args.Contains("-r06ContactCausality") ? new[] { "Baseline", "RemoveContactsAtImpulse", "RemoveGravityAtImpulse", "RemoveBothAtImpulse" } :
                args.Contains("-r06BaselineOnly") ? new[] { "Baseline" } : args.Contains("-r06VelocityCapProbe") ?
                new[] { "AngularCap7", "AngularCap12", "AngularCap20" } : args.Contains("-r06ProjectionProbe") ?
                new[] { "Projection20mm5deg", "Projection10mm5deg" } :
                args.Contains("-r06LimitIsolation") ? new[] { "FreeShoulderDiagnostic", "FreeWristDiagnostic", "FreeAllAngularDiagnostic" } :
                new[] { "Baseline", "LimitContact10", "DisablePreprocessing", "InertiaFloor012", "InertiaFloor018" };
            var scenarios = new[] { "NeutralRelease", "RelaxedRelease", "FlatFall", "SideFall", "BackFall", "ForwardFall", "Drop1m",
                "WallImpact", "PelvisImpulse", "TorsoImpulse", "HandImpulse", "HeadImpulse", "GroundCompression", "LimbContact", "SequentialImpacts", "TwoRagdolls", "ResetAfterFall", "NoGravityInitialization" };
            if (args.Contains("-r06LimitIsolation")) { scenarios = new[] { "HandImpulse", "Drop1m", "SideFall", "TwoRagdolls" }; }
            if (args.Contains("-r06ContactCausality")) { scenarios = new[] { "HandImpulse" }; }
            foreach (var variant in variants)
            {
                var rows = new List<R06PassiveValidation.Metric>();
                foreach (var scenario in scenarios)
                {
                    var trace = scenario == "HandImpulse" || scenario == "Drop1m" || scenario == "SideFall" || scenario == "TwoRagdolls";
                    rows.Add(R06PassiveValidation.Test(prefab, scenario, sim => Configure(sim, variant), trace ? directory + "/" + variant : null,
                        (sim, step) => BeforeStep(sim, step, variant)));
                }
                results.Add(new Candidate { name = variant, scenarios = rows.ToArray() });
                report.candidates = results.ToArray();
                File.WriteAllText(directory + "/Structural_Comparison.json", JsonUtility.ToJson(report, true));
                Debug.Log("R06 structural " + variant + ": " + rows.Count(r => r.passed) + "/" + rows.Count + "; max anchor=" + rows.Max(r => r.maxAnchor));
            }
            if (args.Contains("-r06BaselineOnly"))
            {
                report.lifecyclePassed = R06PassiveValidation.Lifecycle(prefab, directory + "/Lifecycle_100.json"); report.lifecycleCycles = 100;
                File.WriteAllText(directory + "/Structural_Comparison.json", JsonUtility.ToJson(report, true));
            }
        }

        private static void BeforeStep(CharacterSimulation sim, int step, string variant)
        {
            // Preserve the exact baseline trajectory up to the impulse, then change one causal input.
            if (step != Mathf.RoundToInt(.4f / R06PassiveValidation.StepDuration) || !variant.StartsWith("Remove", StringComparison.Ordinal)) { return; }
            foreach (var body in sim.GetComponentsInChildren<Rigidbody>())
            {
                if (variant == "RemoveContactsAtImpulse" || variant == "RemoveBothAtImpulse") { body.detectCollisions = false; }
                if (variant == "RemoveGravityAtImpulse" || variant == "RemoveBothAtImpulse") { body.useGravity = false; }
            }
        }

        private static void Configure(CharacterSimulation sim, string variant)
        {
            var angularCap = variant == "AngularCap7" ? 7 : variant == "AngularCap12" ? 12 : variant == "AngularCap20" ? 20 : 0;
            if (angularCap > 0)
            { foreach (var body in sim.GetComponentsInChildren<Rigidbody>()) { body.maxAngularVelocity = angularCap; } }
            foreach (var joint in sim.GetComponentsInChildren<ConfigurableJoint>())
            {
                if (variant == "FreeAllAngularDiagnostic" || variant == "FreeShoulderDiagnostic" && joint.name.EndsWith("UpperArm", StringComparison.Ordinal) ||
                    variant == "FreeWristDiagnostic" && joint.name.EndsWith("Hand", StringComparison.Ordinal))
                { joint.angularXMotion = joint.angularYMotion = joint.angularZMotion = ConfigurableJointMotion.Free; }
                if (variant.StartsWith("Projection", StringComparison.Ordinal))
                {
                    joint.projectionMode = JointProjectionMode.PositionAndRotation;
                    joint.projectionDistance = variant == "Projection20mm5deg" ? .02f : .01f;
                    joint.projectionAngle = 5;
                }
                if (variant == "DisablePreprocessing") { joint.enablePreprocessing = false; }
                if (variant == "LimitContact10")
                {
                    var low = joint.lowAngularXLimit; low.contactDistance = 10; joint.lowAngularXLimit = low;
                    var high = joint.highAngularXLimit; high.contactDistance = 10; joint.highAngularXLimit = high;
                    var y = joint.angularYLimit; y.contactDistance = 10; joint.angularYLimit = y;
                    var z = joint.angularZLimit; z.contactDistance = 10; joint.angularZLimit = z;
                }
            }
            // Isolate sensitivity to very small distal inertia without changing mass, COM, geometry or pivot positions.
            // This is an artificial mass-property experiment, not an automatic production correction.
            var radius = variant == "InertiaFloor012" ? .12f : variant == "InertiaFloor018" ? .18f : 0;
            if (radius <= 0) { return; }
            foreach (var body in sim.GetComponentsInChildren<Rigidbody>())
            {
                var inertia = body.inertiaTensor; var minimum = body.mass * radius * radius;
                body.inertiaTensor = new Vector3(Mathf.Max(inertia.x, minimum), Mathf.Max(inertia.y, minimum), Mathf.Max(inertia.z, minimum));
            }
        }
    }
}
