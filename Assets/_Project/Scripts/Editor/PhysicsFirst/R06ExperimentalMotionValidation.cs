using System;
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
    /// <summary>Actual dynamic whole-character sandbox measurements; never promotes phase acceptance.</summary>
    public static class R06ExperimentalMotionValidation
    {
        private const string Pending = "R06.ExperimentalMotion.Pending";
        private static string _captureDirectory;
        [Serializable] private sealed class Sample
        {
            public float seconds, pelvisY, tilt, anchor, speed, activation, tracking, motor, torque;
            public string state; public bool grounded; public Vector3 pelvis;
            public float leftKneeTarget, leftKneeActual, rightKneeTarget, rightKneeActual;
            public float gaitPhase, leftFootTargetY, rightFootTargetY, leftFootActualY, rightFootActualY;
        }
        [Serializable] private sealed class Row
        {
            public string scenario, finalState; public bool finite = true, uprightThroughout = true, allDynamic = true, passiveDrivesZero = true;
            public float maxAnchor, maxTilt, maxSpeed, maxMotor, maxTorque, finalPelvisY, planarTravel, jumpRise;
            public uint consumedJumpEdges, acceptedJumps, rejectedJumps; public Sample[] samples;
        }
        [Serializable] private sealed class Report
        {
            public string status = "EXPERIMENTAL_NOT_ACCEPTED", scope = "PlayMode local PhysicsScene, manually stepped at 50Hz; actual contacts and dynamic 15-body feedback. Not automatic input/render-rate or full phase acceptance.", utc, unity, profileHash, motionProfileJson;
            public int solverType; public Row[] scenarios;
        }

        public static void RunBatch()
        {
            if (Environment.GetCommandLineArgs().Contains("-r06Correctives")) { R06CorrectiveValidation.Run(); }
            if (Environment.GetCommandLineArgs().Contains("-r06RebuildMotion")) { R06ExperimentalMotionBuilder.Build(); }
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            SessionState.SetBool(Pending, true); EditorApplication.isPlaying = true;
        }

        [InitializeOnLoadMethod] private static void Resume()
        {
            EditorApplication.playModeStateChanged += state =>
            {
                if (state != PlayModeStateChange.EnteredPlayMode || !SessionState.GetBool(Pending, false)) { return; }
                SessionState.SetBool(Pending, false);
                try
                {
                    var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(R06ExperimentalMotionBuilder.PrefabPath);
                    if (Environment.GetCommandLineArgs().Contains("-r06MuscleProbe")) { R06MuscleDriveProbe.Run(); }
                    if (Environment.GetCommandLineArgs().Contains("-r06WholeChainProbe")) { R06WholeChainDriveProbe.Run(); }
                    if (Environment.GetCommandLineArgs().Contains("-r06ArmProbe")) { R06ArmInteractionValidation.Run(); }
                    if (Environment.GetCommandLineArgs().Contains("-r06GaitProbe")) { R06GaitDiagnostic.Run(); }
                    _captureDirectory = Environment.GetCommandLineArgs().Contains("-r06MotionRender") ?
                        R06PhysicsRigBuilder.Output + "/Motion_Captures_" + DateTime.UtcNow.ToString("yyyyMMdd_HHmmss") : null;
                    var report = new Report { utc = DateTime.UtcNow.ToString("yyyyMMdd_HHmmss"), unity = Application.unityVersion,
                        profileHash = prefab.GetComponent<CharacterSimulation>().Profile.Fingerprint,
                        motionProfileJson = JsonUtility.ToJson(AssetDatabase.LoadAssetAtPath<ExperimentalMotionProfile>(R06ExperimentalMotionBuilder.ProfilePath)),
                        solverType = new SerializedObject(AssetDatabase.LoadAllAssetsAtPath("ProjectSettings/DynamicsManager.asset")[0]).FindProperty("m_SolverType").intValue,
                        scenarios = new[] { Test(prefab, "Standing"), Test(prefab, "RunStopTurn"), Test(prefab, "Jump"), Test(prefab, "PassiveToggle"), Test(prefab, "Impact") } };
                    var path = R06PhysicsRigBuilder.Output + "/Experimental_Motion_" + report.utc + ".json";
                    File.WriteAllText(path, JsonUtility.ToJson(report, true));
                    Debug.Log("R06 experimental measurements saved: " + path);
                    if (Environment.GetCommandLineArgs().Contains("-r06MotionAutomatic")) { R06AutomaticMotionProbe.Start(); }
                    else { EditorApplication.Exit(0); }
                }
                catch (Exception error) { Debug.LogException(error); EditorApplication.Exit(1); }
            };
        }

        private static Row Test(GameObject prefab, string scenario)
        {
            var scene = SceneManager.CreateScene("Motion_" + scenario, new CreateSceneParameters(LocalPhysicsMode.Physics3D));
            var root = Object.Instantiate(prefab); SceneManager.MoveGameObjectToScene(root, scene);
            var sim = root.GetComponent<CharacterSimulation>();
            var anatomy = new MotionAnatomy(sim.Profile);
            var ground = new GameObject("MeasuredGround"); SceneManager.MoveGameObjectToScene(ground, scene);
            ground.transform.position = Vector3.down * .2f; ground.AddComponent<BoxCollider>().size = new Vector3(40, .4f, 40);
            var bodies = root.GetComponentsInChildren<Rigidbody>(); var joints = root.GetComponentsInChildren<ConfigurableJoint>();
            foreach (var body in bodies) { body.interpolation = RigidbodyInterpolation.None; }
            var bottom = root.GetComponentsInChildren<Collider>().Min(c => c.bounds.min.y);
            var spawn = Vector3.up * (.003f - bottom); sim.ResetPhysicalState(spawn, Quaternion.identity);
            Physics.SyncTransforms();
            var initial = sim.PelvisPosition; var jumpBase = 0f; var row = new Row { scenario = scenario, samples = new Sample[100] };
            for (var step = 0; step < 1000; step++)
            {
                if (scenario == "RunStopTurn")
                { sim.SetMoveIntent(step >= 100 && step < 300 ? Vector2.up : step >= 400 && step < 600 ? Vector2.right : Vector2.zero); }
                if (scenario == "Jump" && step == 100) { jumpBase = sim.Motion.CenterOfMass.y; sim.RequestJump(); sim.RequestJump(); }
                if (scenario == "PassiveToggle" && step == 100) { sim.SetMotionActive(false); }
                if (scenario == "Impact" && step == 100) { sim.RequestImpulse(1, new Vector3(3, 0, 1)); }
                sim.StepIsolatedTest(); scene.GetPhysicsScene().Simulate(.02f);
                if (_captureDirectory != null && (scenario == "Standing" && (step == 0 || step == 25 || step == 100 || step == 250) ||
                    scenario == "RunStopTurn" && step == 150 || scenario == "Jump" && step == 110))
                { R06ExperimentalMotionCapture.Capture(root, _captureDirectory, scenario + "_step" + step); }
                var tilt = Vector3.Angle(bodies[0].rotation * Vector3.up, Vector3.up);
                row.maxAnchor = Mathf.Max(row.maxAnchor, sim.MeasureAnchorError()); row.maxTilt = Mathf.Max(row.maxTilt, tilt);
                row.uprightThroughout &= tilt < 60; row.allDynamic &= bodies.All(b => !b.isKinematic);
                row.maxSpeed = Mathf.Max(row.maxSpeed, bodies.Max(b => b.linearVelocity.magnitude));
                row.maxMotor = Mathf.Max(row.maxMotor, sim.Motion.MotorForce.magnitude); row.maxTorque = Mathf.Max(row.maxTorque, sim.Motion.BalanceTorque.magnitude);
                row.finite &= bodies.All(b => CharacterRigProfile.Finite(b.position) && CharacterRigProfile.Finite(b.linearVelocity) && JointTargetMath.Finite(b.rotation));
                if (scenario == "Jump" && step >= 100 && step < 200) { row.jumpRise = Mathf.Max(row.jumpRise, sim.Motion.CenterOfMass.y - jumpBase); }
                if (scenario == "PassiveToggle" && step >= 100)
                { row.passiveDrivesZero &= joints.All(j => j.angularXDrive.maximumForce + j.angularYZDrive.maximumForce + j.slerpDrive.maximumForce == 0); }
                if (step % 10 == 0)
                { row.samples[step / 10] = new Sample { seconds = step * .02f, pelvis = sim.PelvisPosition, pelvisY = sim.PelvisPosition.y, tilt = tilt,
                    anchor = sim.MeasureAnchorError(), state = sim.Motion.State.ToString(), grounded = sim.Motion.Grounded, speed = sim.Motion.CenterVelocity.magnitude,
                    activation = sim.MuscleActivation, tracking = sim.MaximumTrackingError, motor = sim.Motion.MotorForce.magnitude, torque = sim.Motion.BalanceTorque.magnitude,
                    leftKneeTarget = Quaternion.Angle(Quaternion.identity, sim.Motion.DesiredRelative[anatomy.Knee[0]]),
                    gaitPhase = sim.Motion.GaitPhase, leftFootTargetY = sim.Motion.FootTargets[0].y, rightFootTargetY = sim.Motion.FootTargets[1].y,
                    leftFootActualY = bodies[anatomy.Foot[0]].position.y, rightFootActualY = bodies[anatomy.Foot[1]].position.y,
                    rightKneeTarget = Quaternion.Angle(Quaternion.identity, sim.Motion.DesiredRelative[anatomy.Knee[1]]),
                    leftKneeActual = Quaternion.Angle(bodies[anatomy.Hip[0]].rotation, bodies[anatomy.Knee[0]].rotation),
                    rightKneeActual = Quaternion.Angle(bodies[anatomy.Hip[1]].rotation, bodies[anatomy.Knee[1]].rotation) }; }
            }
            row.finalPelvisY = sim.PelvisPosition.y; row.planarTravel = Vector3.ProjectOnPlane(sim.PelvisPosition - initial, Vector3.up).magnitude;
            row.finalState = sim.Motion.State.ToString(); row.consumedJumpEdges = sim.ConsumedJumpEdges;
            row.acceptedJumps = sim.Motion.AcceptedJumps; row.rejectedJumps = sim.Motion.RejectedJumps;
            Object.DestroyImmediate(root); Object.DestroyImmediate(ground); SceneManager.UnloadSceneAsync(scene);
            return row;
        }
    }
}
