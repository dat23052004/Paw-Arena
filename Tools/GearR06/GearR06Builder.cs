using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using PawArena.Gameplay.Inventory;
using UnityEditor;
using UnityEngine;

public static class GearR06Builder
{
    const string Inventory = "Assets/_Project/ScriptableObjects/Inventory/CatGear/";
    const string Input = "UserSettings/GearR06/";
    const string Textures = "Assets/_Project/Textures/Characters/Cat/Gear/";
    static readonly string[] Names = { "Hachimaki", "Topknot", "Black_Mawashi", "Indigo_Mawashi",
        "Crimson_Mawashi", "Kesho_Mawashi", "Yokozuna_Rope", "Gyoji_Fan" };

    public static void Run()
    {
        var player = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/_Project/Prefabs/Player/PF_Player.prefab");
        var body = player.GetComponentsInChildren<SkinnedMeshRenderer>(true).Single(r => r.name == "SK_Cat_UnityRefined");
        var bones = body.bones.Select(b => b.name).ToArray();
        if (bones.Length != 22 || !bones.Contains(body.rootBone.name)) throw new Exception("Unexpected R06 skeleton");
        var library = AssetDatabase.LoadAssetAtPath<CatGearLibrary>(Inventory + "CatGearLibrary.asset");
        var serialized = new SerializedObject(library);
        var items = serialized.FindProperty("_gear");
        items.arraySize = Names.Length;
        for (int i = 0; i < Names.Length; i++)
        {
            string name = Names[i];
            var def = AssetDatabase.LoadAssetAtPath<CatGearDefinition>(Inventory + "Gear_" + name + ".asset");
            if (def.ItemId != "gear_" + name.ToLowerInvariant()) throw new Exception(name);
            int slot = def.BuildDescriptor().AllowedSlots.Single().Index;
            BuildMesh(name, slot, bones, body.sharedMesh.bindposes, def.Mesh);
            var asset = new SerializedObject(def);
            var names = asset.FindProperty("_boneNames");
            names.arraySize = bones.Length;
            for (int j = 0; j < bones.Length; j++) names.GetArrayElementAtIndex(j).stringValue = bones[j];
            asset.FindProperty("_rootBoneName").stringValue = body.rootBone.name;
            asset.FindProperty("_localPosition").vector3Value = Vector3.zero;
            asset.FindProperty("_localRotation").quaternionValue = Quaternion.identity;
            asset.FindProperty("_localScale").vector3Value = Vector3.one;
            asset.ApplyModifiedPropertiesWithoutUndo();
            items.GetArrayElementAtIndex(i).objectReferenceValue = def;
            string icon = "Icon_" + name + ".png";
            File.Copy(Input + "Icons/" + icon, Textures + icon, true);
            AssetDatabase.ImportAsset(Textures + icon, ImportAssetOptions.ForceUpdate);
        }
        serialized.ApplyModifiedPropertiesWithoutUndo();
        AssetDatabase.SaveAssets();
        GearReview.Run();
    }

    // Convert the same Blender rest space as the R06 coat meshes. The Z reflection reverses winding.
    static Vector3 Read(BinaryReader f) => new Vector3(f.ReadSingle(), f.ReadSingle(), -f.ReadSingle());

    static void BuildMesh(string name, int slot, string[] bones, Matrix4x4[] poses, Mesh mesh)
    {
        var points = new List<Vector3>();
        var normals = new List<Vector3>();
        var uv = new List<Vector2>();
        var weights = new List<BoneWeight>();
        var triangles = new List<int>();
        var swatches = new List<int>();
        int primary = Array.IndexOf(bones, new[] { "Head", "Hips", "RightHand" }[slot]);
        int spine = Array.IndexOf(bones, "Spine");
        if (primary < 0 || spine < 0) throw new Exception(name);
        using var f = new BinaryReader(File.OpenRead(Input + name + ".bin"));
        while (f.BaseStream.Position < f.BaseStream.Length)
        {
            int color = f.ReadInt32(), count = f.ReadInt32(), faces = f.ReadInt32(), start = points.Count;
            if (!swatches.Contains(color)) swatches.Add(color);
            var stripe = new Vector2((swatches.IndexOf(color) + .5f) / 16f, .5f);
            for (int v = 0; v < count; v++)
            {
                var p = Read(f);
                points.Add(p * .48870823f);
                normals.Add(Read(f).normalized);
                uv.Add(stripe);
                float blend = slot == 1 ? Mathf.InverseLerp(1.24f, 1.58f, -p.z) * .24f : 0;
                weights.Add(new BoneWeight { boneIndex0 = primary, weight0 = 1 - blend, boneIndex1 = spine, weight1 = blend });
            }
            for (int t = 0; t < faces; t++)
            {
                int a = f.ReadInt32(), b = f.ReadInt32(), c = f.ReadInt32();
                triangles.Add(start + a);
                triangles.Add(start + c);
                triangles.Add(start + b);
            }
        }
        if (points.Count > 65534 || points.Count == 0 || swatches.Count > 16) throw new Exception(name);
        mesh.Clear(false);
        mesh.SetVertices(points);
        mesh.SetNormals(normals);
        mesh.SetUVs(0, uv);
        mesh.SetTriangles(triangles, 0);
        mesh.bindposes = poses;
        mesh.boneWeights = weights.ToArray();
        mesh.RecalculateBounds();
        EditorUtility.SetDirty(mesh);
        SavePalette(name, swatches, false);
        SavePalette(name, swatches, true);
        Debug.Log($"GEAR {name} {points.Count} vertices {triangles.Count/3} triangles {swatches.Count} swatches");
    }

    static void SavePalette(string name, List<int> swatches, bool mask)
    {
        var tex = new Texture2D(128, 8, TextureFormat.RGBA32, false, mask);
        var pixels = new Color32[128 * 8];
        for (int i = 0; i < pixels.Length; i++)
        {
            int rgb = swatches[Math.Min(i % 128 / 8, swatches.Count - 1)];
            bool gold = rgb == 0xffbf38 || rgb == 0xffe594 || rgb == 0xb4601b;
            pixels[i] = !mask ? new Color32((byte)(rgb >> 16), (byte)(rgb >> 8), (byte)rgb, 255)
                : gold ? new Color32(175, 0, 0, 163)
                : new Color32(0, 0, 0, (byte)(name == "Topknot" || name == "Gyoji_Fan" ? 120 : 72));
        }
        tex.SetPixels32(pixels);
        tex.Apply();
        var path = Textures + "T_Gear_" + name + (mask ? "_MetallicSmoothness.png" : "_BaseColor.png");
        File.WriteAllBytes(path, tex.EncodeToPNG());
        UnityEngine.Object.DestroyImmediate(tex);
        AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceUpdate);
    }
}
