using System;
using System.Collections.Generic;
using System.IO;
using PawArena.Gameplay.Maps;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;

namespace PawArena.Editor
{
    /// <summary>Creates gameplay shells without rewriting the imported models or existing shell edits.</summary>
    public static class MapFoundationSetup
    {
        private const string ConfigFolder = "Assets/_Project/ScriptableObjects/Configs/Match";
        private const string CatalogPath = ConfigFolder + "/ArenaMapCatalog.asset";
        private const string BaseScenePath = "Assets/_Project/Scenes/Maps/BasePlate.unity";
        private static readonly string[] Names =
            { "BasePlate", "BoxingRing", "Cauldron", "PirateShips", "Rocket", "WaterTower", "TheGrinder" };
        private static readonly string[] Ids =
            { "base-plate", "boxing-ring", "cauldron", "pirate-ships", "rocket", "water-tower", "the-grinder" };
        private static readonly string[] DisplayNames =
            { "Base Plate", "Boxing Ring", "Cauldron", "Pirate Ships", "Rocket", "Water Tower", "The Grinder" };

        /// <summary>Explicit setup only. Existing shells and timing settings are never regenerated.</summary>
        [MenuItem("Paw Arena/Maps/Set Up Map Foundation")]
        public static void SetUp()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode)
            {
                throw new InvalidOperationException("Leave Play Mode before authoring maps.");
            }
            if (!Application.isBatchMode &&
                (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo() ||
                 !EditorUtility.DisplayDialog("Map foundation",
                     "Create missing gameplay shells and map definitions, replace test maps in the catalog, " +
                     "and point the BasePlate scene at its gameplay shell? Existing shells/configuration are preserved. " +
                     "Catalog and scene backups are saved outside Assets.", "Set up", "Cancel")))
            {
                return;
            }

            var catalog = AssetDatabase.LoadAssetAtPath<ArenaMapCatalog>(CatalogPath);
            if (catalog == null) { throw new InvalidOperationException("Existing map catalog was not found."); }
            foreach (var name in Names)
            {
                if (AssetDatabase.LoadAssetAtPath<GameObject>(ModelPath(name)) == null)
                {
                    throw new InvalidOperationException($"Missing imported model: {ModelPath(name)}");
                }
            }

            var backup = "Blender/Map/System/Backups/" + DateTime.UtcNow.ToString("yyyyMMdd-HHmmss-fff");
            Directory.CreateDirectory(backup);
            BackupAsset(CatalogPath, backup);
            BackupAsset(BaseScenePath, backup);
            var definitions = new List<ArenaMapDefinition>();
            // Keep user-authored additions. Only retire the two original placeholder entries.
            foreach (var entry in catalog.Maps)
            {
                var path = AssetDatabase.GetAssetPath(entry);
                if (path == ConfigFolder + "/Map_TestSmall.asset" || path == ConfigFolder + "/Map_TestLarge.asset")
                {
                    continue;
                }
                if (entry != null && !definitions.Contains(entry)) { definitions.Add(entry); }
            }
            for (var i = 0; i < Names.Length; i++)
            {
                var shell = EnsureShell(i);
                var definition = EnsureDefinition(i, shell);
                if (!definition.TryValidate(out var error))
                {
                    throw new InvalidOperationException($"{Names[i]}: {error}");
                }
                if (!definitions.Contains(definition)) { definitions.Add(definition); }
            }
            var serializedCatalog = new SerializedObject(catalog);
            var maps = serializedCatalog.FindProperty("_maps");
            maps.arraySize = definitions.Count;
            for (var i = 0; i < definitions.Count; i++)
            {
                maps.GetArrayElementAtIndex(i).objectReferenceValue = definitions[i];
            }
            serializedCatalog.ApplyModifiedProperties();
            if (!catalog.TryValidate(out var catalogError)) { throw new InvalidOperationException(catalogError); }
            SaveBasePlateScene();
            AssetDatabase.SaveAssets();
            Debug.Log("MAP_FOUNDATION_READY: seven shells and definitions; only new BasePlate enabled. " +
                      "Other map scenes/models preserved. Timing milestones are authoring data, not a running timeline. " +
                      "No Play Mode or tests executed. Backup: " + backup);
        }

        private static GameObject EnsureShell(int index)
        {
            var path = ShellPath(Names[index]);
            var existing = AssetDatabase.LoadAssetAtPath<GameObject>(path);
            if (existing != null) { return existing; }
            var scene = EditorSceneManager.NewPreviewScene();
            try
            {
                var root = new GameObject("PF_Arena_" + Names[index]);
                SceneManager.MoveGameObjectToScene(root, scene);
                var geometry = (GameObject)PrefabUtility.InstantiatePrefab(
                    AssetDatabase.LoadAssetAtPath<GameObject>(ModelPath(Names[index])), root.transform);
                geometry.transform.SetLocalPositionAndRotation(Vector3.zero, Quaternion.identity);
                geometry.transform.localScale = Vector3.one;
                var markers = new GameObject("GameplaySpawns");
                markers.transform.SetParent(root.transform, false);
                var spawns = markers.AddComponent<MapSpawnPoints>();
                var spawnData = new SerializedObject(spawns);
                var points = spawnData.FindProperty("_points");
                points.arraySize = 8;
                var importedSpawns = geometry.GetComponentInChildren<MapSpawnPoints>(true);
                for (var i = 0; i < points.arraySize; i++)
                {
                    var marker = new GameObject($"Spawn_{i + 1:00}").transform;
                    marker.SetParent(markers.transform, false);
                    var source = importedSpawns != null ? importedSpawns.GetPoint(i) : null;
                    if (source != null)
                    {
                        marker.SetPositionAndRotation(source.position, source.rotation);
                    }
                    else
                    {
                        // Staging markers only: WaterTower/Grinder remain disabled until individually authored.
                        var angle = i * Mathf.PI / 4;
                        marker.localPosition = new Vector3(Mathf.Sin(angle) * 7.5f, .2f, Mathf.Cos(angle) * 7.5f);
                        marker.localRotation = Quaternion.LookRotation(-new Vector3(marker.localPosition.x, 0, marker.localPosition.z));
                    }
                    points.GetArrayElementAtIndex(i).objectReferenceValue = marker;
                }
                spawnData.ApplyModifiedPropertiesWithoutUndo();
                var bounds = root.AddComponent<ArenaMapBounds>();
                var runtime = root.AddComponent<ArenaMapRuntime>();
                var runtimeData = new SerializedObject(runtime);
                runtimeData.FindProperty("_mapId").stringValue = Ids[index];
                runtimeData.FindProperty("_importedGeometry").objectReferenceValue = geometry.transform;
                runtimeData.FindProperty("_spawnPoints").objectReferenceValue = spawns;
                runtimeData.FindProperty("_bounds").objectReferenceValue = bounds;
                runtimeData.ApplyModifiedPropertiesWithoutUndo();
                var saved = PrefabUtility.SaveAsPrefabAsset(root, path);
                if (saved == null) { throw new InvalidOperationException($"Could not save {path}"); }
                return saved;
            }
            finally { EditorSceneManager.ClosePreviewScene(scene); }
        }

        private static ArenaMapDefinition EnsureDefinition(int index, GameObject shell)
        {
            var path = ConfigFolder + "/Map_" + Names[index] + ".asset";
            var existing = AssetDatabase.LoadAssetAtPath<ArenaMapDefinition>(path);
            if (existing != null) { return existing; }
            var definition = ScriptableObject.CreateInstance<ArenaMapDefinition>();
            var data = new SerializedObject(definition);
            data.FindProperty("_mapId").stringValue = Ids[index];
            data.FindProperty("_displayName").stringValue = DisplayNames[index];
            data.FindProperty("_enabledForMatchmaking").boolValue = index == 0;
            data.FindProperty("_prefab").objectReferenceValue = shell;
            data.FindProperty("_minimumPlayers").intValue = 2;
            data.FindProperty("_maximumPlayers").intValue = 8;
            data.FindProperty("_spawnPointCount").intValue = 8;
            // Begin with solo elimination. Team spawning and map-specific mechanics are separate work.
            data.FindProperty("_showModeSelection").boolValue = false;
            data.ApplyModifiedPropertiesWithoutUndo();
            AssetDatabase.CreateAsset(definition, path);
            return definition;
        }

        private static void SaveBasePlateScene()
        {
            // Preserve lighting/settings and any non-map objects; no helpers are added to the scene.
            if (!File.Exists(BaseScenePath)) { return; }
            var existingScene = SceneManager.GetSceneByPath(BaseScenePath);
            var openedHere = !existingScene.IsValid() || !existingScene.isLoaded;
            var scene = openedHere ? EditorSceneManager.OpenScene(BaseScenePath, OpenSceneMode.Additive) : existingScene;
            try
            {
                var shell = AssetDatabase.LoadAssetAtPath<GameObject>(ShellPath("BasePlate"));
                var model = AssetDatabase.LoadAssetAtPath<GameObject>(ModelPath("BasePlate"));
                foreach (var root in scene.GetRootGameObjects())
                {
                    if (PrefabUtility.GetCorrespondingObjectFromSource(root) == shell) { return; }
                }
                foreach (var root in scene.GetRootGameObjects())
                {
                    if (PrefabUtility.GetCorrespondingObjectFromSource(root) != model) { continue; }
                    var instance = (GameObject)PrefabUtility.InstantiatePrefab(shell, scene);
                    Undo.RegisterCreatedObjectUndo(instance, "Install BasePlate gameplay shell");
                    instance.transform.SetPositionAndRotation(root.transform.position, root.transform.rotation);
                    instance.transform.localScale = root.transform.localScale;
                    Undo.DestroyObjectImmediate(root);
                }
                EditorSceneManager.SaveScene(scene);
            }
            finally { if (openedHere) { EditorSceneManager.CloseScene(scene, true); } }
        }

        private static string ModelPath(string name) => $"Assets/_Project/Prefabs/Maps/{name}/PF_Map_{name}.prefab";
        private static string ShellPath(string name) => $"Assets/_Project/Prefabs/Maps/{name}/PF_Arena_{name}.prefab";

        private static void BackupAsset(string path, string backup)
        {
            foreach (var suffix in new[] { "", ".meta" })
            {
                if (File.Exists(path + suffix)) { File.Copy(path + suffix, backup + "/" + Path.GetFileName(path) + suffix); }
            }
        }
    }
}
