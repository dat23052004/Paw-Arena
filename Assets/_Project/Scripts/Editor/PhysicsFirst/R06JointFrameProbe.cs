using System;
using System.Collections.Generic;
using System.Linq;
using PawArena.Gameplay.Characters.PhysicsFirst;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;

namespace PawArena.Editor.PhysicsFirst
{
    /// <summary>Two-dynamic-body diagnostic, not a whole-character acceptance test.</summary>
    public static class R06JointFrameProbe
    {
        private const string Pending = "R06JointFrameProbe.Pending";
        [Serializable] private sealed class Row
        {
            public string joint, load, initialization; public int rootRotation;
            public float peakAnchor, peakLockedSwing, peakTwistViolation, finalTwist, finalSwing;
            public Vector3 childInertia, parentInertia;
        }
        [Serializable] private sealed class Report
        {
            public string scope = "Only one copied structural joint and two dynamic bodies; gravity/contacts disabled. Diagnostic, NOT P02 acceptance.";
            public string profileHash; public Row[] rows;
        }

        public static void RunBatch()
        {
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            SessionState.SetBool(Pending, true); EditorApplication.isPlaying = true;
        }

        [InitializeOnLoadMethod]
        private static void Register()
        {
            EditorApplication.playModeStateChanged += state =>
            {
                if (state != PlayModeStateChange.EnteredPlayMode || !SessionState.GetBool(Pending, false)) { return; }
                SessionState.SetBool(Pending, false);
                try { Run(); EditorApplication.Exit(0); }
                catch (Exception e) { Debug.LogException(e); EditorApplication.Exit(1); }
            };
        }

        private static void Run()
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(R06PhysicsRigBuilder.PrefabPath);
            var profile = prefab.GetComponent<CharacterSimulation>().Profile;
            var rows = new List<Row>();
            for (var index = 1; index < profile.Bodies.Count; index++)
            foreach (var rootRotation in new[] { 0, 73 })
            foreach (var load in new[] { "TwistPositive", "TwistNegative", "SwingY", "Impulse10" })
            foreach (var initialization in Environment.GetCommandLineArgs().Contains("-r06RebindProbe")
                ? new[] { "Serialized", "Reconnect", "Recreate" } : Environment.GetCommandLineArgs().Contains("-r06FrameProbe")
                    ? new[] { "AxisAligned", "Cone85", "AngularCap7" } : new[] { "Serialized" })
            {
                var scene = SceneManager.CreateScene("JointPair_" + index + "_" + rootRotation + "_" + load + "_" + initialization, new CreateSceneParameters(LocalPhysicsMode.Physics3D));
                var root = Object.Instantiate(prefab); SceneManager.MoveGameObjectToScene(root, scene);
                try
                {
                    var simulation = root.GetComponent<CharacterSimulation>();
                    simulation.ResetPhysicalState(Vector3.zero, Quaternion.Euler(rootRotation, rootRotation, 0));
                    simulation.enabled = false;
                    var bodies = root.GetComponentsInChildren<Rigidbody>();
                    var joint = bodies[index].GetComponent<ConfigurableJoint>();
                    foreach (var otherJoint in root.GetComponentsInChildren<ConfigurableJoint>())
                    { if (otherJoint != joint) { Object.DestroyImmediate(otherJoint); } }
                    var child = bodies[index]; var parent = joint.connectedBody;
                    foreach (var body in new[] { child, parent })
                    {
                        body.useGravity = false; body.detectCollisions = false; body.isKinematic = false;
                        body.GetComponentInChildren<Collider>(true).enabled = true;
                        body.ResetCenterOfMass(); body.ResetInertiaTensor();
                        body.linearVelocity = Vector3.zero; body.angularVelocity = Vector3.zero;
                    }
                    Physics.SyncTransforms();
                    if (initialization == "Reconnect")
                    {
                        joint.connectedBody = null;
                        joint.connectedBody = parent;
                    }
                    else if (initialization == "Recreate")
                    {
                        var saved = EditorJsonUtility.ToJson(joint);
                        Object.DestroyImmediate(joint);
                        joint = child.gameObject.AddComponent<ConfigurableJoint>();
                        EditorJsonUtility.FromJsonOverwrite(saved, joint);
                        joint.connectedBody = parent;
                    }
                    else if (initialization == "AxisAligned")
                    {
                        joint.axis = Vector3.right;
                        joint.secondaryAxis = Vector3.up;
                    }
                    else if (initialization == "Cone85" && joint.name.EndsWith("UpperArm", StringComparison.Ordinal))
                    {
                        var limit = joint.angularYLimit; limit.limit = 85;
                        joint.angularYLimit = joint.angularZLimit = limit;
                    }
                    else if (initialization == "AngularCap7")
                    {
                        child.maxAngularVelocity = parent.maxAngularVelocity = 7;
                    }
                    var row = new Row { joint = joint.name, load = load, rootRotation = rootRotation,
                        initialization = initialization,
                        childInertia = child.inertiaTensor, parentInertia = parent.inertiaTensor };
                    for (var step = 0; step < 300; step++)
                    {
                        var localAxis = load == "SwingY" ? joint.secondaryAxis : joint.axis * (load == "TwistNegative" ? -1 : 1);
                        if (load == "Impulse10")
                        { if (step == 20) { child.AddForce(Vector3.forward * 10, ForceMode.Impulse); } }
                        else { child.AddTorque(parent.rotation * localAxis * .02f, ForceMode.Force); }
                        scene.GetPhysicsScene().Simulate(.02f);
                        var relative = Quaternion.Inverse(parent.rotation) * child.rotation;
                        var angle = Mathf.DeltaAngle(0, 2 * Mathf.Atan2(Vector3.Dot(new Vector3(relative.x, relative.y, relative.z), joint.axis), relative.w) * Mathf.Rad2Deg);
                        var swing = Vector3.Angle(joint.axis, relative * joint.axis);
                        row.peakAnchor = Mathf.Max(row.peakAnchor, Vector3.Distance(child.position + child.rotation * joint.anchor, parent.position + parent.rotation * joint.connectedAnchor));
                        if (profile.Bodies[index].Hinge) { row.peakLockedSwing = Mathf.Max(row.peakLockedSwing, swing); }
                        row.peakTwistViolation = Mathf.Max(row.peakTwistViolation, -joint.highAngularXLimit.limit - angle, angle + joint.lowAngularXLimit.limit);
                        row.finalTwist = angle; row.finalSwing = swing;
                    }
                    rows.Add(row);
                }
                finally { Object.DestroyImmediate(root); SceneManager.UnloadSceneAsync(scene); }
            }
            R06PhysicsRigBuilder.Write("Joint_Frame_Pair_Probe_" + DateTime.UtcNow.ToString("yyyyMMdd_HHmmss") + ".json", new Report { profileHash = profile.Fingerprint, rows = rows.ToArray() });
        }
    }
}
