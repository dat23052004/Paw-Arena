using System;
using System.Collections;
using System.Linq;
using PawArena.Gameplay.Characters.PhysicsFirst;
using UnityEditor;
using UnityEngine;
using Object = UnityEngine.Object;

namespace PawArena.Editor.PhysicsFirst
{
    /// <summary>Automatic FixedUpdate/PhysX smoke test, separate from manually stepped acceptance fixtures.</summary>
    public static class R06AutomaticPassiveProbe
    {
        [Serializable] private sealed class Sample
        {
            public string scenario; public bool passed; public int samples, missedTicks, nonfinite;
            public float maximumAnchor, settledAnchor, settledPenetration;
        }
        [Serializable] private sealed class Result
        {
            public string run, profileHash, runtimeRevision;
            public string scope = "Automatic default PhysicsScene, normal FixedUpdate, 2 x 20 s. Supplemental smoke test, not replacement for full manual suite.";
            public bool automaticMode, passed, manualSuitePassed; public float fixedDeltaTime; public Sample[] scenarios;
        }

        public static void Start(bool manualPassed)
        {
            var root = Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>(R06PhysicsRigBuilder.PrefabPath));
            var simulation = root.GetComponent<CharacterSimulation>();
            var floor = new GameObject("AutomaticProbeFloor"); floor.transform.position = new Vector3(0, -.25f, 0);
            var ground = floor.AddComponent<BoxCollider>(); ground.size = new Vector3(40, .5f, 40);
            simulation.StartCoroutine(Observe(simulation, ground, manualPassed));
        }

        private static IEnumerator Observe(CharacterSimulation simulation, BoxCollider ground, bool manualPassed)
        {
            // Let the manually stepped scenes finish their asynchronous unloads first.
            yield return null;
            var result = new Result { run = DateTime.UtcNow.ToString("yyyyMMdd_HHmmss"), profileHash = simulation.Profile.Fingerprint,
                runtimeRevision = CharacterSimulation.RuntimeRevision, fixedDeltaTime = Time.fixedDeltaTime,
                automaticMode = Physics.simulationMode == SimulationMode.FixedUpdate, manualSuitePassed = manualPassed,
                scenarios = new Sample[2] };
            var bodies = simulation.GetComponentsInChildren<Rigidbody>();
            var colliders = simulation.GetComponentsInChildren<Collider>();
            var wait = new WaitForFixedUpdate();
            var sampleCount = Mathf.RoundToInt(20 / Time.fixedDeltaTime);
            var settledStart = Mathf.RoundToInt(15 / Time.fixedDeltaTime);
            var impulseStep = Mathf.RoundToInt(.4f / Time.fixedDeltaTime);
            for (var test = 0; test < result.scenarios.Length; test++)
            {
                var metric = new Sample { scenario = test == 0 ? "AutomaticNeutralRelease" : "AutomaticHandImpulse10Ns" };
                simulation.ResetPhysicalState(Vector3.up * .05f, Quaternion.identity);
                var previousTick = simulation.PhysicsTick;
                for (var step = 0; step < sampleCount; step++)
                {
                    if (test == 1 && step == impulseStep) { simulation.RequestImpulse(5, Vector3.forward * 10); }
                    yield return wait;
                    if (simulation.PhysicsTick != previousTick + 1) { metric.missedTicks++; }
                    previousTick = simulation.PhysicsTick; metric.samples++;
                    var anchor = simulation.MeasureAnchorError();
                    metric.maximumAnchor = Mathf.Max(metric.maximumAnchor, anchor);
                    if (step >= settledStart) { metric.settledAnchor = Mathf.Max(metric.settledAnchor, anchor); }
                    for (var i = 0; i < bodies.Length; i++)
                    {
                        var body = bodies[i];
                        if (!CharacterRigProfile.Finite(body.position) || !CharacterRigProfile.Finite(body.linearVelocity) || !CharacterRigProfile.Finite(body.angularVelocity)) { metric.nonfinite++; }
                        if (step < settledStart) { continue; }
                        var spec = simulation.Profile.Bodies[i];
                        var position = body.position + body.rotation * spec.Center;
                        var rotation = body.rotation * spec.ColliderRotation;
                        if (Physics.ComputePenetration(colliders[i], position, rotation, ground, ground.transform.position, ground.transform.rotation, out _, out var depth))
                        { metric.settledPenetration = Mathf.Max(metric.settledPenetration, depth); }
                        for (var j = i + 1; j < bodies.Length; j++)
                        {
                            if (Physics.GetIgnoreCollision(colliders[i], colliders[j])) { continue; }
                            var other = simulation.Profile.Bodies[j];
                            if (Physics.ComputePenetration(colliders[i], position, rotation, colliders[j], bodies[j].position + bodies[j].rotation * other.Center,
                                bodies[j].rotation * other.ColliderRotation, out _, out depth))
                            { metric.settledPenetration = Mathf.Max(metric.settledPenetration, depth); }
                        }
                    }
                }
                metric.passed = metric.samples == sampleCount && metric.missedTicks == 0 && metric.nonfinite == 0 && metric.maximumAnchor <= .03f && metric.settledAnchor <= .01f && metric.settledPenetration <= .01f;
                result.scenarios[test] = metric;
            }
            result.passed = result.automaticMode && Mathf.Abs(result.fixedDeltaTime - R06PassiveValidation.StepDuration) < .000001f && result.scenarios.All(s => s.passed);
            R06PhysicsRigBuilder.Write("Automatic_Passive_" + result.run + ".json", result);
            R06PhysicsRigBuilder.Write("Automatic_Passive_Latest.json", result);
            Debug.Log("P02 automatic FixedUpdate smoke: " + result.passed + "; manual suite: " + manualPassed);
            Object.Destroy(ground.gameObject); Object.Destroy(simulation.gameObject);
            EditorApplication.Exit(result.passed && manualPassed ? 0 : 2);
        }
    }
}
