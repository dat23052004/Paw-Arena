using System;
using System.Linq;
using PawArena.Gameplay.Characters.PhysicsFirst;
using UnityEditor;
using UnityEngine;
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;

namespace PawArena.Editor.PhysicsFirst
{
    public static class R06GaitDiagnostic
    {
        [Serializable] private sealed class Row { public float response, stride, cadence, targetRadiansPerSecond, ankleLow, meanSpeed, forwardTravel, maxAnchor, maxTilt, clearance; public bool finite = true; }
        [Serializable] private sealed class Report { public string scope = "Whole dynamic character: stand 2s, run 6s. Temporary cloned profiles; no assets changed."; public Row[] rows; }
        public static void Run()
        {
            var rows = new Row[4];
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(R06ExperimentalMotionBuilder.PrefabPath);
            for (var trial = 0; trial < rows.Length; trial++)
            {
                var scene = SceneManager.CreateScene("GaitDiagnostic" + trial, new CreateSceneParameters(LocalPhysicsMode.Physics3D));
                var tuning = Object.Instantiate(AssetDatabase.LoadAssetAtPath<ExperimentalMotionProfile>(R06ExperimentalMotionBuilder.ProfilePath));
                var serialized = new SerializedObject(tuning);
                serialized.FindProperty("_responseSeconds").floatValue = .35f;
                serialized.FindProperty("_stepLength").floatValue = trial < 2 ? .1f : .18f;
                serialized.FindProperty("_cadence").floatValue = 2.2f;
                serialized.FindProperty("_targetRadiansPerSecond").floatValue = trial == 0 ? 5 : trial == 3 ? 18 : 12;
                serialized.ApplyModifiedPropertiesWithoutUndo();
                var inactive = new GameObject("InactiveSetup"); inactive.SetActive(false); SceneManager.MoveGameObjectToScene(inactive, scene);
                var root = Object.Instantiate(prefab, inactive.transform);
                var sim = root.GetComponent<CharacterSimulation>(); sim.SetExperimentalMotionAuthoring(tuning, true);
                var rig = Object.Instantiate(sim.Profile);
                var rigSerialized = new SerializedObject(rig);
                var ankleLow = -20f;
                foreach (var index in new[] { 8, 14 })
                {
                    var limits = rigSerialized.FindProperty("_bodies").GetArrayElementAtIndex(index).FindPropertyRelative("<Limits>k__BackingField");
                    var value = limits.vector4Value; value.x = ankleLow; limits.vector4Value = value;
                }
                rigSerialized.ApplyModifiedPropertiesWithoutUndo();
                var setupBodies = root.GetComponentsInChildren<Rigidbody>(true);
                var setupJoints = root.GetComponentsInChildren<ConfigurableJoint>(true);
                foreach (var index in new[] { 8, 14 })
                { var limit = setupJoints[index - 1].lowAngularXLimit; limit.limit = ankleLow; setupJoints[index - 1].lowAngularXLimit = limit; }
                sim.SetEditorBindings(rig, setupBodies, setupBodies.Select(b => b.GetComponentInChildren<Collider>(true)).ToArray(), setupJoints);
                inactive.SetActive(true);
                var bodies = root.GetComponentsInChildren<Rigidbody>(); var anatomy = new MotionAnatomy(sim.Profile);
                var floor = new GameObject("Floor"); SceneManager.MoveGameObjectToScene(floor, scene);
                floor.transform.position = Vector3.down * .2f; floor.AddComponent<BoxCollider>().size = new Vector3(40, .4f, 40);
                var bottom = root.GetComponentsInChildren<Collider>().Min(c => c.bounds.min.y);
                sim.ResetPhysicalState(Vector3.up * (.003f - bottom), Quaternion.identity); Physics.SyncTransforms();
                var row = new Row { response = tuning.ResponseSeconds, stride = tuning.StepLength, cadence = tuning.Cadence, targetRadiansPerSecond = tuning.TargetRadiansPerSecond, ankleLow = ankleLow }; var start = Vector3.zero;
                for (var tick = 0; tick < 400; tick++)
                {
                    if (tick == 100) { start = sim.PelvisPosition; sim.SetMoveIntent(Vector2.up); }
                    sim.StepIsolatedTest(); scene.GetPhysicsScene().Simulate(.02f);
                    row.maxAnchor = Mathf.Max(row.maxAnchor, sim.MeasureAnchorError());
                    row.maxTilt = Mathf.Max(row.maxTilt, Vector3.Angle(bodies[0].rotation * Vector3.up, Vector3.up));
                    row.finite &= bodies.All(b => CharacterRigProfile.Finite(b.position));
                    if (tick >= 100)
                    {
                        row.meanSpeed += Vector3.ProjectOnPlane(sim.Motion.CenterVelocity, Vector3.up).magnitude / 300;
                        row.clearance = Mathf.Max(row.clearance, bodies[anatomy.Foot[0]].position.y - .10335f);
                    }
                }
                row.forwardTravel = sim.PelvisPosition.z - start.z; rows[trial] = row;
                Object.DestroyImmediate(inactive); Object.DestroyImmediate(floor); Object.DestroyImmediate(tuning); Object.DestroyImmediate(rig); SceneManager.UnloadSceneAsync(scene);
            }
            R06PhysicsRigBuilder.Write("Gait_Diagnostic_" + DateTime.UtcNow.ToString("yyyyMMdd_HHmmss") + ".json", new Report { rows = rows });
        }
    }
}
