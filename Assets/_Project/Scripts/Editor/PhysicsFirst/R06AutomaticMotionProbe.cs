using System;
using System.Collections;
using System.Linq;
using PawArena.Gameplay.Characters.PhysicsFirst;
using UnityEditor;
using UnityEngine;
using Object = UnityEngine.Object;

namespace PawArena.Editor.PhysicsFirst
{
    public static class R06AutomaticMotionProbe
    {
        [Serializable] private sealed class Result
        {
            public string status = "EXPERIMENTAL_NOT_ACCEPTED", run, profileHash;
            public string scope = "Default PhysicsScene, actual automatic FixedUpdate. Stand 2s, move forward 2s, stop 2s, jump once, passive at 10s, manual reset at 12s; observe to 20s.";
            public bool automaticMode, finite = true, allDynamic = true, passiveDrivesZero = true, resetClearedJump;
            public int samples, missedTicks; public uint consumedBeforeReset, launchesBeforeReset;
            public float maxAnchor, maxTiltActive, jumpRise, runMeanPlanarSpeed, finalPelvisY;
        }
        public static void Start()
        {
            var root = Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>(R06ExperimentalMotionBuilder.PrefabPath));
            var floor = new GameObject("AutomaticMotionGround"); floor.transform.position = Vector3.down * .2f;
            floor.AddComponent<BoxCollider>().size = new Vector3(40, .4f, 40);
            var sim = root.GetComponent<CharacterSimulation>(); sim.StartCoroutine(Observe(sim, floor));
        }
        private static IEnumerator Observe(CharacterSimulation sim, GameObject floor)
        {
            yield return null;
            var result = new Result { run = DateTime.UtcNow.ToString("yyyyMMdd_HHmmss"), profileHash = sim.Profile.Fingerprint,
                automaticMode = Physics.simulationMode == SimulationMode.FixedUpdate };
            var bodies = sim.GetComponentsInChildren<Rigidbody>(); var joints = sim.GetComponentsInChildren<ConfigurableJoint>();
            sim.ResetPhysicalState(Vector3.zero, Quaternion.identity); Physics.SyncTransforms();
            var bottom = sim.GetComponentsInChildren<Collider>().Min(c => c.bounds.min.y);
            var spawn = Vector3.up * (.003f - bottom); sim.ResetPhysicalState(spawn, Quaternion.identity);
            var previous = sim.PhysicsTick; var wait = new WaitForFixedUpdate(); var jumpBase = 0f; var runSamples = 0;
            var count = Mathf.RoundToInt(20 / Time.fixedDeltaTime);
            for (var step = 0; step < count; step++)
            {
                var seconds = step * Time.fixedDeltaTime;
                sim.SetMoveIntent(seconds >= 2 && seconds < 4 ? Vector2.up : Vector2.zero);
                if (step == Mathf.RoundToInt(6 / Time.fixedDeltaTime)) { jumpBase = sim.Motion.CenterOfMass.y; sim.RequestJump(); sim.RequestJump(); }
                if (step == Mathf.RoundToInt(10 / Time.fixedDeltaTime)) { sim.SetMotionActive(false); }
                if (step == Mathf.RoundToInt(12 / Time.fixedDeltaTime))
                {
                    result.consumedBeforeReset = sim.ConsumedJumpEdges; result.launchesBeforeReset = sim.Motion.AcceptedJumps;
                    sim.ResetPhysicalState(spawn, Quaternion.identity);
                    result.resetClearedJump = sim.ConsumedJumpEdges == 0 && sim.Motion.AcceptedJumps == 0;
                }
                yield return wait;
                result.samples++; if (sim.PhysicsTick != previous + 1) { result.missedTicks++; } previous = sim.PhysicsTick;
                result.maxAnchor = Mathf.Max(result.maxAnchor, sim.MeasureAnchorError());
                if (sim.MotionActive) { result.maxTiltActive = Mathf.Max(result.maxTiltActive, Vector3.Angle(bodies[0].rotation * Vector3.up, Vector3.up)); }
                result.finite &= bodies.All(b => CharacterRigProfile.Finite(b.position) && CharacterRigProfile.Finite(b.linearVelocity));
                result.allDynamic &= bodies.All(b => !b.isKinematic);
                if (seconds >= 6 && seconds < 7) { result.jumpRise = Mathf.Max(result.jumpRise, sim.Motion.CenterOfMass.y - jumpBase); }
                if (seconds >= 2 && seconds < 4) { result.runMeanPlanarSpeed += Vector3.ProjectOnPlane(sim.Motion.CenterVelocity, Vector3.up).magnitude; runSamples++; }
                if (step >= Mathf.RoundToInt(10 / Time.fixedDeltaTime) && step < Mathf.RoundToInt(12 / Time.fixedDeltaTime))
                { result.passiveDrivesZero &= joints.All(j => j.slerpDrive.maximumForce + j.angularXDrive.maximumForce + j.angularYZDrive.maximumForce == 0); }
            }
            result.runMeanPlanarSpeed /= Mathf.Max(1, runSamples); result.finalPelvisY = sim.PelvisPosition.y;
            R06PhysicsRigBuilder.Write("Automatic_Motion_" + result.run + ".json", result);
            Debug.Log("Automatic experimental motion measured; not a phase acceptance.");
            Object.Destroy(sim.gameObject); Object.Destroy(floor); EditorApplication.Exit(0);
        }
    }
}
