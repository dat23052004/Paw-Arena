using System;
using System.IO;
using System.Linq;
using PawArena.Gameplay.Characters;
using PawArena.Gameplay.Characters.PhysicsFirst;
using UnityEditor;
using UnityEngine;
using Object = UnityEngine.Object;

namespace PawArena.Editor.PhysicsFirst
{
    /// <summary>Actual source world poses/activations against the runtime evaluator and previous imported skin samples.</summary>
    public static class R06CorrectiveValidation
    {
        [Serializable] private sealed class Source { public SourcePose[] poses; }
        [Serializable] private sealed class SourcePose { public string name; public Bone[] bones; public Morph[] morphs; }
        [Serializable] private sealed class Bone { public string name; public float[] matrix; }
        [Serializable] private sealed class Morph { public string name; public float value; }
        [Serializable] private sealed class SkinSource { public SkinPose[] poses; }
        [Serializable] private sealed class SkinPose { public string name; public Vector3[] vertices; }
        [Serializable] private sealed class Result { public string pose; public float activationError, importedSkinError; public bool pass; }
        [Serializable] private sealed class Report
        {
            public string scope = "18 Blender world-pose/activation golden probes plus return-to-neutral. Skin parity against previous source-driven Unity import samples, not new Blender render acceptance.";
            public bool pass; public Result[] results; public string sourceHash;
        }
        public static void Run()
        {
            const string directory = "Blender/Characters/Unity_Integration_Review/";
            var source = JsonUtility.FromJson<Source>(File.ReadAllText(directory + "Blender_Pose_Probes.json"));
            var skinSource = JsonUtility.FromJson<SkinSource>(File.ReadAllText(directory + "Unity_Pose_Probes.json"));
            var root = PrefabUtility.LoadPrefabContents(R06PhysicsRigBuilder.VisualPath);
            var mesh = new Mesh();
            try
            {
                var registry = root.GetComponent<CharacterBoneRegistry>();
                foreach (var animator in root.GetComponentsInChildren<Animator>()) { animator.enabled = false; }
                var bindings = registry.Bindings.Select(b => new ExperimentalPhysicsPresentation.Binding(b.Bone, -1, Vector3.zero, Quaternion.identity)).ToArray();
                var asset = AssetDatabase.LoadAssetAtPath<TextAsset>("Assets/_Project/ScriptableObjects/Characters/R06/PhysicsFirst/CorrectiveSource.json");
                var evaluator = new RuntimeCorrectives(asset, registry.Renderer, bindings);
                var transforms = bindings.ToDictionary(b => b.Bone.name, b => b.Bone);
                var imported = transforms.ToDictionary(b => b.Key, b => b.Value.localToWorldMatrix);
                var neutral = source.poses.Single(p => p.name == "Neutral").bones.ToDictionary(b => b.name, b => Matrix(b.matrix));
                var conversion = Matrix4x4.identity; conversion.m00 = -1; conversion.m11 = conversion.m22 = 0; conversion.m12 = 1; conversion.m21 = -1;
                var results = new Result[source.poses.Length + 1];
                for (var p = 0; p < results.Length; p++)
                {
                    var pose = source.poses[p % source.poses.Length];
                    foreach (var b in bindings) { b.Bone.SetLocalPositionAndRotation(b.LocalPosition, b.LocalRotation); }
                    foreach (var b in pose.bones)
                    {
                        var world = Matrix(b.matrix);
                        var expected = conversion * world * neutral[b.name].inverse * conversion.inverse * imported[b.name];
                        transforms[b.name].SetPositionAndRotation(conversion.MultiplyPoint3x4(world.GetColumn(3)) * .4887082279f, expected.rotation);
                    }
                    evaluator.Evaluate();
                    var row = new Result { pose = p == source.poses.Length ? "ReturnToNeutral" : pose.name };
                    foreach (var morph in pose.morphs)
                    {
                        var index = registry.Renderer.sharedMesh.GetBlendShapeIndex(morph.name);
                        row.activationError = Mathf.Max(row.activationError, Mathf.Abs(registry.Renderer.GetBlendShapeWeight(index) * .01f - morph.value));
                    }
                    registry.Renderer.BakeMesh(mesh);
                    var reference = skinSource.poses.Single(s => s.name == pose.name).vertices;
                    var vertices = mesh.vertices;
                    if (reference.Length != vertices.Length) { throw new InvalidOperationException("Skin vertex count differs."); }
                    for (var v = 0; v < vertices.Length; v++)
                    { row.importedSkinError = Mathf.Max(row.importedSkinError, Vector3.Distance(root.transform.InverseTransformPoint(registry.Renderer.transform.TransformPoint(vertices[v])), reference[v])); }
                    row.pass = row.activationError <= .001f && row.importedSkinError <= .0001f; results[p] = row;
                }
                R06PhysicsRigBuilder.Write("Runtime_Corrective_Parity.json", new Report { pass = results.All(r => r.pass), results = results,
                    sourceHash = Hash128.Compute(asset.text).ToString() });
            }
            finally { Object.DestroyImmediate(mesh); PrefabUtility.UnloadPrefabContents(root); }
        }
        private static Matrix4x4 Matrix(float[] values)
        { var m = new Matrix4x4(); for (var r = 0; r < 4; r++) { for (var c = 0; c < 4; c++) { m[r, c] = values[r * 4 + c]; } } return m; }
    }
}
