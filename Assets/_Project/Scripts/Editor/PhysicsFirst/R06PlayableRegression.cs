using System;
using System.IO;
using System.Linq;
using PawArena.Gameplay.Characters.PhysicsFirst;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using Object = UnityEngine.Object;

namespace PawArena.Editor.PhysicsFirst
{
    /// <summary>Passive regression of the saved playable rig, without changing its authoring assets.</summary>
    public static class R06PlayableRegression
    {
        private const string Pending = "R06.PlayableRegression";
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
            var run = DateTime.UtcNow.ToString("yyyyMMdd_HHmmss");
            var evidence = R06PlayableBuilder.Evidence;
            var directory = evidence + "/Regression_" + run;
            Directory.CreateDirectory(directory);
            var staging = new GameObject("InactiveFixtureStaging"); staging.SetActive(false);
            var template = Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>(R06PlayableBuilder.PrefabPath), staging.transform);
            var simulation = template.GetComponent<CharacterSimulation>();
            simulation.SetExperimentalMotionAuthoring(AssetDatabase.LoadAssetAtPath<ExperimentalMotionProfile>(R06PlayableBuilder.MotionPath), false);
            // Configure before Awake. This disposable fixture starts passive on every lifecycle reset.
            template.transform.SetParent(null); Object.DestroyImmediate(staging);
            var names = new[] { "NeutralRelease", "RelaxedRelease", "FlatFall", "SideFall", "BackFall", "ForwardFall", "Drop1m",
                "WallImpact", "PelvisImpulse", "TorsoImpulse", "HandImpulse", "HeadImpulse", "GroundCompression", "LimbContact",
                "SequentialImpacts", "TwoRagdolls", "ResetAfterFall", "NoGravityInitialization" };
            var result = new R06PassiveValidation.Results { run = run, unity = Application.unityVersion,
                profileHash = simulation.Profile.Fingerprint, runtimeRevision = CharacterSimulation.RuntimeRevision,
                gravity = Physics.gravity, step = Time.fixedDeltaTime,
                scope = "Saved playable candidate, disposable start-passive fixture; 18 whole-rig local PhysX scenarios and 100 lifecycle resets. Positional regression is separate from angular acceptance." };
            result.scenarios = names.Select(name => R06PassiveValidation.Test(template, name, eventDirectory: directory)).ToArray();
            result.lifecyclePassed = R06PassiveValidation.Lifecycle(template, directory + "/Lifecycle.json"); result.lifecycleCycles = 100;
            result.allPassed = result.scenarios.All(s => s.passed) && result.lifecyclePassed;
            File.WriteAllText(directory + "/Passive_Regression.json", JsonUtility.ToJson(result, true));
            File.WriteAllText(evidence + "/Latest_Regression.txt", directory);
            Object.DestroyImmediate(template);
            Debug.Log("Playable passive regression: " + result.scenarios.Count(s => s.passed) + "/18; lifecycle=" + result.lifecyclePassed);
        }
    }
}
