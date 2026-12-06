using System;
using System.Linq;
using PawArena.Gameplay.Characters.PhysicsFirst;
using UnityEditor;
using UnityEngine;
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;

namespace PawArena.Editor.PhysicsFirst
{
    /// <summary>Disposable whole-chain experiments. Never saves modified prefab or configuration.</summary>
    public static class R06WholeChainDriveProbe
    {
        [Serializable] private sealed class Row
        {
            public string variant;
            public float torsoError, headError, pelvisHeight, maxAnchor, torsoTorque, headTorque;
        }
        [Serializable] private sealed class Report
        {
            public string scope = "Dynamic whole chain, actual ground, 500 x .02 seconds; diagnostic overrides only, no acceptance.";
            public Row[] rows;
        }
        public static void Run()
        {
            var report = new Report { rows = new Row[7] };
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(R06ExperimentalMotionBuilder.PrefabPath);
            for (var trial = 0; trial < 7; trial++)
            {
                var scene = SceneManager.CreateScene("WholeChainDrive" + trial, new CreateSceneParameters(LocalPhysicsMode.Physics3D));
                var root = Object.Instantiate(prefab); SceneManager.MoveGameObjectToScene(root, scene);
                var sim = root.GetComponent<CharacterSimulation>();
                var bodies = root.GetComponentsInChildren<Rigidbody>();
                var ground = new GameObject("Ground"); SceneManager.MoveGameObjectToScene(ground, scene);
                ground.transform.position = Vector3.down * .2f; ground.AddComponent<BoxCollider>().size = new Vector3(40, .4f, 40);
                var bottom = root.GetComponentsInChildren<Collider>().Min(c => c.bounds.min.y);
                sim.ResetPhysicalState(Vector3.up * (.003f - bottom), Quaternion.identity);
                var row = new Row { variant = new[] { "Baseline", "ReassertSlerpLast", "CentralGain4", "CentralExplicitPD", "Central4OriginalCapsLeg1", "Central4OriginalCapsLeg2", "Central4OriginalCapsLeg4" }[trial] };
                for (var step = 0; step < 500; step++)
                {
                    sim.StepIsolatedTest();
                    if (trial >= 4)
                    {
                        var anatomy = new MotionAnatomy(sim.Profile);
                        for (var i = 1; i < bodies.Length; i++)
                        {
                            var j = bodies[i].GetComponent<ConfigurableJoint>(); var hinge = sim.Profile.Bodies[i].Hinge;
                            var d = hinge ? j.angularXDrive : j.slerpDrive;
                            var gain = i <= 2 ? 4 : anatomy.IsLeg[i] ? Mathf.Pow(2, trial - 4) : 1;
                            d.positionSpring *= gain; d.positionDamper *= Mathf.Sqrt(gain);
                            if (hinge) { j.angularXDrive = d; } else { j.slerpDrive = d; }
                        }
                    }
                    for (var index = 1; index <= 2; index++)
                    {
                        var joint = bodies[index].GetComponent<ConfigurableJoint>();
                        var drive = joint.slerpDrive;
                        if (trial == 1) { joint.slerpDrive = drive; }
                        if (trial == 2)
                        {
                            drive.positionSpring *= 4; drive.positionDamper *= 2; drive.maximumForce *= 4;
                            joint.slerpDrive = drive;
                        }
                        if (trial == 3)
                        {
                            joint.slerpDrive = default;
                            var error = joint.connectedBody.rotation * Quaternion.Inverse(bodies[index].rotation);
                            if (error.w < 0) { error = new Quaternion(-error.x, -error.y, -error.z, -error.w); }
                            error.ToAngleAxis(out var angle, out var axis);
                            var torque = Vector3.ClampMagnitude(axis * angle * Mathf.Deg2Rad * drive.positionSpring -
                                (bodies[index].angularVelocity - joint.connectedBody.angularVelocity) * drive.positionDamper, drive.maximumForce);
                            if (CharacterRigProfile.Finite(torque))
                            { bodies[index].AddTorque(torque); joint.connectedBody.AddTorque(-torque); }
                        }
                    }
                    scene.GetPhysicsScene().Simulate(.02f);
                    row.maxAnchor = Mathf.Max(row.maxAnchor, sim.MeasureAnchorError());
                }
                row.torsoError = Quaternion.Angle(bodies[0].rotation, bodies[1].rotation);
                row.headError = Quaternion.Angle(bodies[1].rotation, bodies[2].rotation);
                row.pelvisHeight = bodies[0].position.y;
                row.torsoTorque = bodies[1].GetComponent<ConfigurableJoint>().currentTorque.magnitude;
                row.headTorque = bodies[2].GetComponent<ConfigurableJoint>().currentTorque.magnitude;
                report.rows[trial] = row;
                Object.DestroyImmediate(root); Object.DestroyImmediate(ground); SceneManager.UnloadSceneAsync(scene);
            }
            R06PhysicsRigBuilder.Write("Whole_Chain_Drive_" + DateTime.UtcNow.ToString("yyyyMMdd_HHmmss") + ".json", report);
        }
    }
}
