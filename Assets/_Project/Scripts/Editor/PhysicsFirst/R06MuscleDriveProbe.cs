using System;
using PawArena.Gameplay.Characters.PhysicsFirst;
using UnityEditor;
using UnityEngine;
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;

namespace PawArena.Editor.PhysicsFirst
{
    public static class R06MuscleDriveProbe
    {
        [Serializable] private sealed class Row { public string body; public bool angularAcceleration; public float initial, final, spring, cap; }
        [Serializable] private sealed class Report { public string scope = "Two-body copied-joint drive diagnostic; one kinematic support, gravity/contacts disabled. NOT production configuration."; public Row[] rows; }
        public static void Run()
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(R06ExperimentalMotionBuilder.PrefabPath);
            var report = new Report { rows = new Row[4] };
            for (var trial = 0; trial < 4; trial++)
            {
                var scene = SceneManager.CreateScene("DriveProbe" + trial, new CreateSceneParameters(LocalPhysicsMode.Physics3D));
                var root = Object.Instantiate(prefab); SceneManager.MoveGameObjectToScene(root, scene);
                var sim = root.GetComponent<CharacterSimulation>(); sim.enabled = false;
                var bodies = root.GetComponentsInChildren<Rigidbody>(); var index = trial % 2 == 0 ? 1 : 2;
                var child = bodies[index]; var joint = child.GetComponent<ConfigurableJoint>();
                foreach (var other in root.GetComponentsInChildren<ConfigurableJoint>()) { if (other != joint) { Object.DestroyImmediate(other); } }
                foreach (var body in bodies) { body.useGravity = false; body.detectCollisions = false; }
                child.isKinematic = false; child.rotation = Quaternion.AngleAxis(20, joint.axis);
                joint.targetRotation = Quaternion.identity; joint.rotationDriveMode = RotationDriveMode.Slerp;
                joint.slerpDrive = new JointDrive { positionSpring = 100, positionDamper = 8, maximumForce = 35, useAcceleration = trial >= 2 };
                Physics.SyncTransforms(); var initial = Quaternion.Angle(child.rotation, joint.connectedBody.rotation);
                for (var step = 0; step < 150; step++) { scene.GetPhysicsScene().Simulate(.02f); }
                report.rows[trial] = new Row { body = child.name, angularAcceleration = trial >= 2, initial = initial,
                    final = Quaternion.Angle(child.rotation, joint.connectedBody.rotation), spring = 100, cap = 35 };
                Object.DestroyImmediate(root); SceneManager.UnloadSceneAsync(scene);
            }
            R06PhysicsRigBuilder.Write("Muscle_Drive_Probe_" + DateTime.UtcNow.ToString("yyyyMMdd_HHmmss") + ".json", report);
        }
    }
}
