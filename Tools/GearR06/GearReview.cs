using System;
using System.IO;
using System.Linq;
using UnityEngine;
using UnityEditor;
using UnityEditor.SceneManagement;
using PawArena.Gameplay.Inventory;
using PawArena.Core.Inventory;
using Object = UnityEngine.Object;

public static class GearReview
{
    public static void Run()
    {
        const string root = "Assets/_Project/ScriptableObjects/Inventory/";
        const string dir = "Library/GearReview/";
        Directory.CreateDirectory(dir);
        EditorSceneManager.OpenScene("Assets/_Project/Scenes/Main.unity");
        var camera = GameObject.Find("MainCamera").GetComponent<Camera>();
        foreach (var b in camera.GetComponents<Behaviour>())
            if (b.GetType().Name == "CinemachineBrain") b.enabled = false;
        foreach (var cv in Object.FindObjectsByType<Canvas>(FindObjectsSortMode.None)) cv.enabled = false;
        foreach (var r in GameObject.Find("Actors").GetComponentsInChildren<Renderer>(true)) r.enabled = false;
        var lib = AssetDatabase.LoadAssetAtPath<CatSkinLibrary>(root + "CatSkins/CatSkinLibrary.asset");
        var cat = AssetDatabase.LoadAssetAtPath<ItemCatalog>(root + "CatSkins/CatSkinCatalog.asset");
        var library = AssetDatabase.LoadAssetAtPath<CatGearLibrary>(root + "CatGear/CatGearLibrary.asset");
        var inv = new InventoryService(cat);
        var actor = Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>("Assets/_Project/Prefabs/Player/PF_Player.prefab"));
        var skin = actor.GetComponent<CatSkinController>();
        skin.Initialize(lib, inv);
        var gear = actor.GetComponent<CatGearController>() ?? actor.AddComponent<CatGearController>();
        gear.Initialize(library, inv);
        var body = actor.GetComponentsInChildren<SkinnedMeshRenderer>(true).Single(x => x.name == "SK_Cat_UnityRefined");
        var spawn = GameObject.Find("Spawn_0").transform.position;
        actor.transform.position = spawn;
        const int size = 608;
        var rt = new RenderTexture(size, size, 24);
        var im = new Texture2D(size, size, TextureFormat.RGB24, false);
        camera.targetTexture = rt;
        camera.aspect = 1;
        camera.fieldOfView = 36;
        void Snap(string id, int sign)
        {
            var center = spawn + Vector3.up * 1.12f + Vector3.right * .24f;
            camera.transform.position = sign == 0 ? center + new Vector3(4.8f, .35f, -.24f) : center + new Vector3(.56f, .38f, 4.82f * sign);
            camera.transform.LookAt(center);
            camera.Render();
            camera.Render();
            RenderTexture.active = rt;
            im.ReadPixels(new Rect(0, 0, size, size), 0, 0);
            File.WriteAllBytes(dir + id + ".png", im.EncodeToPNG());
            RenderTexture.active = null;
        }
        if (library.Gear.Count != 8) throw new Exception("Incomplete gear library");
        foreach (var d in library.Gear)
        {
            if (!d.IsValid || d.Mesh.bindposeCount != 22 || !d.BoneNames.SequenceEqual(body.bones.Select(b => b.name))
                || d.RootBoneName != body.rootBone.name || !d.Mesh.bindposes.SequenceEqual(body.sharedMesh.bindposes)
                || d.Material.GetTexture("_BaseMap") == null || d.Thumbnail == null) throw new Exception(d.name);
            inv.TryGrant(d.ItemId);
        }
        void Wear(int i)
        {
            var d = library.Gear[i];
            var slot = d.BuildDescriptor().AllowedSlots.Single();
            if (gear.GetDisplayedItem(slot.Index) != d.ItemId && inv.TryEquip(d.ItemId, slot) != InventoryOperationResult.Success)
                throw new Exception("Equip " + d.ItemId);
            var renderer = body.GetComponentsInChildren<SkinnedMeshRenderer>().Single(r => r.sharedMesh == d.Mesh);
            if (gear.GetDisplayedItem(slot.Index) != d.ItemId || renderer.sharedMaterial != d.Material ||
                !renderer.bones.SequenceEqual(body.bones) || renderer.rootBone != body.rootBone) throw new Exception("Renderer " + d.name);
        }
        foreach (var def in lib.Skins)
        {
            string id = def.ItemId.Substring(4);
            if (skin.CurrentSkinId != def.ItemId && inv.TryEquip(def.ItemId, SkinInventorySession.SkinSlot) != InventoryOperationResult.Success)
                throw new Exception(id);
            if (skin.CurrentSkinId != def.ItemId) throw new Exception("Fur " + id);
            Wear(7);
            for (int i = 2; i <= 6; i++)
            {
                Wear(i % 2);
                Wear(i);
                if (id == "ginger")
                {
                    Snap("kit" + i, 1);
                    Snap("back" + i, -1);
                }
            }
            Snap(id + "_band", 1);
            Wear(1);
            Wear(5);
            Snap(id + "_bun", 1);
            Snap(id + "_side", 0);
            Snap(id + "_rear", -1);
            if (body.GetComponentsInChildren<SkinnedMeshRenderer>().Count(r => r.name.StartsWith("EquippedGear_")) != 3)
                throw new Exception("Duplicate renderer " + id);
        }
        foreach (var slot in new[] { CatGearSlots.Head, CatGearSlots.Waist, CatGearSlots.Hand })
            if (inv.TryUnequip(slot) != InventoryOperationResult.Success || gear.GetDisplayedItem(slot.Index) != null)
                throw new Exception("Unequip");
        if (body.GetComponentsInChildren<SkinnedMeshRenderer>(true).Any(r => r.name.StartsWith("EquippedGear_")))
            throw new Exception("Renderer left behind");
        camera.targetTexture = null;
        Object.DestroyImmediate(im);
        rt.Release();
        Object.DestroyImmediate(rt);
        Object.DestroyImmediate(actor);
        Debug.Log($"GEAR PASS {library.Gear.Count} pieces x {lib.Skins.Count} Fur, equip, replace and unequip");
    }
}
