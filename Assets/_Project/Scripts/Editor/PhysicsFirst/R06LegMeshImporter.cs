using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEditor.AssetImporters;
using UnityEngine;

namespace PawArena.Editor.PhysicsFirst
{
    /// <summary>Build a separate skinned mesh for the Playable prefab, preserving the FBX's corrective shapes.</summary>
    [ScriptedImporter(1, "pawlegs")]
    public sealed class R06LegMeshImporter : ScriptedImporter
    {
        public override void OnImportAsset(AssetImportContext context)
        {
            var guid = File.ReadAllText(context.assetPath).Trim();
            var source = AssetDatabase.GUIDToAssetPath(guid);
            context.DependsOnArtifact(source);
            var model = AssetDatabase.LoadAssetAtPath<GameObject>(source);
            var skin = model.GetComponentInChildren<SkinnedMeshRenderer>();
            var mesh = Object.Instantiate(skin.sharedMesh);
            mesh.name = "PlayableLegs";
            ShapeLowerLegs(mesh, skin.bones);
            context.AddObjectToAsset("Legs", mesh);
            context.SetMainObject(mesh);
        }

        private static void ShapeLowerLegs(Mesh mesh, Transform[] bones)
        {
            var isLeg = new bool[bones.Length];
            for (var i = 0; i < bones.Length; i++)
            {
                var name = bones[i].name;
                isLeg[i] = name.EndsWith("Leg") || name.EndsWith("Foot");
            }
            var vertices = mesh.vertices;
            var normals = mesh.normals;
            var weights = mesh.boneWeights;
            var triangles = mesh.triangles;
            // Share the neighbourhood across UV splits to keep the outline continuous.
            var adjacent = new Dictionary<Vector3, HashSet<int>>();
            for (var i = 0; i < triangles.Length; i += 3)
            {
                for (var corner = 0; corner < 3; corner++)
                {
                    var point = vertices[triangles[i + corner]];
                    if (!adjacent.TryGetValue(point, out var neighbours))
                    {
                        neighbours = new HashSet<int>();
                        adjacent.Add(point, neighbours);
                    }
                    neighbours.Add(triangles[i + (corner + 1) % 3]);
                    neighbours.Add(triangles[i + (corner + 2) % 3]);
                }
            }
            var shaped = (Vector3[])vertices.Clone();
            var softened = (Vector3[])normals.Clone();
            for (var i = 0; i < vertices.Length; i++)
            {
                if (!isLeg[weights[i].boneIndex0]) { continue; }
                var point = vertices[i];
                // In the R06 bind mesh -Z is height, -Y is forward. Fade into the paw and thigh.
                var height = -point.z;
                var mask = Mathf.SmoothStep(0, 1, Mathf.InverseLerp(.05f, .15f, height)) *
                    Mathf.SmoothStep(0, 1, Mathf.InverseLerp(.54f, .36f, height));
                if (mask <= 0 || !adjacent.TryGetValue(point, out var neighbours)) { continue; }
                var centre = Vector3.zero;
                var normal = Vector3.zero;
                foreach (var j in neighbours)
                {
                    centre += vertices[j];
                    normal += normals[j];
                }
                centre /= neighbours.Count;
                var knee = Mathf.Exp(-Mathf.Pow((height - .25f) / .065f, 2));
                var ankle = Mathf.Exp(-Mathf.Pow((height - .155f) / .045f, 2));
                var axis = Mathf.Sign(point.x) * Mathf.Lerp(.262f, .198f, Mathf.InverseLerp(.13f, .57f, height));
                var radial = new Vector3(point.x - axis, point.y + .015f, 0);
                var offset = -radial * (.045f + .052f * ankle + .023f * knee);
                offset.y -= .008f * knee;
                offset += Vector3.ClampMagnitude(centre - point, .012f) * .28f;
                shaped[i] += mask * offset;
                softened[i] = Vector3.Slerp(normals[i], normal.normalized, .42f * mask);
            }
            mesh.vertices = shaped;
            mesh.normals = softened;
            mesh.RecalculateBounds();
        }
    }
}
