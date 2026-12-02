using System;
using System.Collections.Generic;
using System.IO;
using PawArena.Gameplay.Maps;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;

namespace PawArena.EditorTools
{
    /// <summary>Renders map-card thumbnails from the gameplay prefabs referenced by map definitions.</summary>
    public static class MapThumbnailGenerator
    {
        private const int ThumbnailWidth = 1024;
        private const int ThumbnailHeight = 576;
        private const float FramePadding = 1.1f;
        private const string OutputFolder = "Assets/_Project/Sprites/UI/MapThumbnails";

        private static readonly Color BackgroundColor = new(0.055f, 0.11f, 0.19f, 1f);
        private static readonly Color AmbientColor = new(0.56f, 0.6f, 0.68f, 1f);

        /// <summary>Regenerates thumbnails for every ArenaMapDefinition and assigns the sprites.</summary>
        [MenuItem("Paw Arena/Maps/Regenerate Map Thumbnails")]
        public static void GenerateAll()
        {
            if (SystemInfo.graphicsDeviceType == GraphicsDeviceType.Null)
            {
                Debug.LogError("Map thumbnails require a graphics device. Run this command without -nographics.");
                return;
            }

            Directory.CreateDirectory(OutputFolder);
            var definitions = LoadDefinitions();
            var generatedCount = 0;

            try
            {
                for (var index = 0; index < definitions.Count; index++)
                {
                    var definition = definitions[index];
                    EditorUtility.DisplayProgressBar(
                        "Paw Arena Map Thumbnails",
                        $"Rendering {definition.DisplayName}",
                        (float)index / definitions.Count);
                    if (Generate(definition))
                    {
                        generatedCount++;
                    }
                }

                AssetDatabase.SaveAssets();
                Debug.Log($"MAP_THUMBNAILS_GENERATED: {generatedCount}/{definitions.Count}");
            }
            finally
            {
                EditorUtility.ClearProgressBar();
            }
        }

        private static List<ArenaMapDefinition> LoadDefinitions()
        {
            var definitions = new List<ArenaMapDefinition>();
            var guids = AssetDatabase.FindAssets("t:ArenaMapDefinition");
            for (var index = 0; index < guids.Length; index++)
            {
                var path = AssetDatabase.GUIDToAssetPath(guids[index]);
                var definition = AssetDatabase.LoadAssetAtPath<ArenaMapDefinition>(path);
                if (definition != null && definition.Prefab != null)
                {
                    definitions.Add(definition);
                }
            }

            definitions.Sort((left, right) =>
                string.Compare(left.MapId, right.MapId, StringComparison.Ordinal));
            return definitions;
        }

        private static bool Generate(ArenaMapDefinition definition)
        {
            var previewScene = EditorSceneManager.NewPreviewScene();
            var previousSun = RenderSettings.sun;
            var previousAmbientMode = RenderSettings.ambientMode;
            var previousAmbientLight = RenderSettings.ambientLight;
            var previousSkybox = RenderSettings.skybox;

            GameObject mapInstance = null;
            GameObject cameraObject = null;
            GameObject sunObject = null;
            GameObject fillObject = null;
            Material[] previewMaterials = null;
            try
            {
                mapInstance = PrefabUtility.InstantiatePrefab(definition.Prefab, previewScene) as GameObject;
                if (mapInstance == null)
                {
                    Debug.LogError($"Could not instantiate map prefab for '{definition.MapId}'.", definition);
                    return false;
                }

                mapInstance.transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity);
                mapInstance.SetActive(true);
                if (!TryGetRendererBounds(mapInstance, out var bounds))
                {
                    Debug.LogError($"Map '{definition.MapId}' has no renderable geometry.", definition);
                    return false;
                }

                previewMaterials = AddTestArenaSpawnMarkers(definition, mapInstance, previewScene);
                cameraObject = CreateCamera(previewScene, definition.MapId, bounds, out var camera);
                sunObject = CreateLight(
                    previewScene,
                    "Thumbnail Sun",
                    Quaternion.Euler(42f, -32f, 0f),
                    1.35f,
                    LightShadows.Soft);
                fillObject = CreateLight(
                    previewScene,
                    "Thumbnail Fill",
                    Quaternion.Euler(24f, 148f, 0f),
                    0.45f,
                    LightShadows.None);

                RenderSettings.sun = sunObject.GetComponent<Light>();
                RenderSettings.ambientMode = AmbientMode.Flat;
                RenderSettings.ambientLight = AmbientColor;
                RenderSettings.skybox = null;

                var assetPath = $"{OutputFolder}/{SanitizeFileName(definition.name)}.png";
                Render(camera, assetPath);
                ConfigureSprite(assetPath);
                AssignThumbnail(definition, assetPath);
                return true;
            }
            catch (Exception exception)
            {
                Debug.LogException(exception);
                return false;
            }
            finally
            {
                RenderSettings.sun = previousSun;
                RenderSettings.ambientMode = previousAmbientMode;
                RenderSettings.ambientLight = previousAmbientLight;
                RenderSettings.skybox = previousSkybox;
                UnityEngine.Object.DestroyImmediate(fillObject);
                UnityEngine.Object.DestroyImmediate(sunObject);
                UnityEngine.Object.DestroyImmediate(cameraObject);
                UnityEngine.Object.DestroyImmediate(mapInstance);
                if (previewMaterials != null)
                {
                    foreach (var material in previewMaterials)
                    {
                        UnityEngine.Object.DestroyImmediate(material);
                    }
                }

                EditorSceneManager.ClosePreviewScene(previewScene);
            }
        }

        private static Material[] AddTestArenaSpawnMarkers(
            ArenaMapDefinition definition,
            GameObject mapInstance,
            Scene previewScene)
        {
            if (definition.MapId != "combat-test" && definition.MapId != "test-small")
            {
                return Array.Empty<Material>();
            }

            var redMaterial = CreatePreviewMaterial(new Color(0.94f, 0.2f, 0.14f));
            var blueMaterial = CreatePreviewMaterial(new Color(0.08f, 0.58f, 0.95f));
            var spawnPoints = new List<Transform>();
            foreach (var transform in mapInstance.GetComponentsInChildren<Transform>(true))
            {
                if (transform.name.StartsWith("Spawn_", StringComparison.Ordinal))
                {
                    spawnPoints.Add(transform);
                }
            }

            spawnPoints.Sort((left, right) => string.Compare(left.name, right.name, StringComparison.Ordinal));
            for (var index = 0; index < spawnPoints.Count; index++)
            {
                var marker = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
                marker.name = $"Thumbnail_{spawnPoints[index].name}";
                SceneManager.MoveGameObjectToScene(marker, previewScene);
                marker.transform.SetPositionAndRotation(
                    spawnPoints[index].position + Vector3.up * 0.08f,
                    Quaternion.identity);
                marker.transform.localScale = new Vector3(0.72f, 0.04f, 0.72f);
                marker.transform.SetParent(mapInstance.transform, true);
                marker.GetComponent<Renderer>().sharedMaterial = index % 2 == 0 ? redMaterial : blueMaterial;
                UnityEngine.Object.DestroyImmediate(marker.GetComponent<Collider>());
            }

            return new[] { redMaterial, blueMaterial };
        }

        private static Material CreatePreviewMaterial(Color color)
        {
            var shader = Shader.Find("Universal Render Pipeline/Lit");
            if (shader == null)
            {
                throw new InvalidOperationException("URP Lit shader is required to render map thumbnails.");
            }

            var material = new Material(shader)
            {
                color = color,
                hideFlags = HideFlags.HideAndDontSave
            };
            if (material.HasProperty("_BaseColor"))
            {
                material.SetColor("_BaseColor", color);
            }

            if (material.HasProperty("_Smoothness"))
            {
                material.SetFloat("_Smoothness", 0.2f);
            }

            return material;
        }

        private static GameObject CreateCamera(
            Scene previewScene,
            string mapId,
            Bounds bounds,
            out Camera camera)
        {
            var cameraObject = new GameObject("Map Thumbnail Camera");
            SceneManager.MoveGameObjectToScene(cameraObject, previewScene);
            camera = cameraObject.AddComponent<Camera>();
            camera.scene = previewScene;
            cameraObject.AddComponent<UniversalAdditionalCameraData>();
            camera.clearFlags = CameraClearFlags.SolidColor;
            camera.backgroundColor = BackgroundColor;
            camera.orthographic = true;
            camera.allowHDR = true;
            camera.allowMSAA = true;
            camera.aspect = (float)ThumbnailWidth / ThumbnailHeight;

            var viewDirection = GetViewDirection(mapId);
            var distance = Mathf.Max(12f, bounds.extents.magnitude * 3.2f);
            camera.transform.position = bounds.center + viewDirection * distance;
            camera.transform.LookAt(bounds.center, Vector3.up);
            camera.orthographicSize = CalculateOrthographicSize(camera.transform, bounds, camera.aspect);
            camera.nearClipPlane = 0.1f;
            camera.farClipPlane = distance + bounds.extents.magnitude * 4f + 20f;
            return cameraObject;
        }

        private static GameObject CreateLight(
            Scene previewScene,
            string objectName,
            Quaternion rotation,
            float intensity,
            LightShadows shadows)
        {
            var lightObject = new GameObject(objectName);
            SceneManager.MoveGameObjectToScene(lightObject, previewScene);
            lightObject.transform.rotation = rotation;
            var light = lightObject.AddComponent<Light>();
            light.type = LightType.Directional;
            light.color = Color.white;
            light.intensity = intensity;
            light.shadows = shadows;
            return lightObject;
        }

        private static bool TryGetRendererBounds(GameObject root, out Bounds bounds)
        {
            bounds = default;
            var renderers = root.GetComponentsInChildren<Renderer>(true);
            var hasBounds = false;
            for (var index = 0; index < renderers.Length; index++)
            {
                var renderer = renderers[index];
                if (renderer == null || !renderer.enabled || !renderer.gameObject.activeInHierarchy ||
                    renderer is ParticleSystemRenderer || renderer is TrailRenderer || renderer is LineRenderer)
                {
                    continue;
                }

                if (!hasBounds)
                {
                    bounds = renderer.bounds;
                    hasBounds = true;
                }
                else
                {
                    bounds.Encapsulate(renderer.bounds);
                }
            }

            return hasBounds;
        }

        private static float CalculateOrthographicSize(Transform cameraTransform, Bounds bounds, float aspect)
        {
            var extents = bounds.extents;
            var right = cameraTransform.right;
            var up = cameraTransform.up;
            var maximumHorizontal = 0f;
            var maximumVertical = 0f;

            for (var x = -1; x <= 1; x += 2)
            {
                for (var y = -1; y <= 1; y += 2)
                {
                    for (var z = -1; z <= 1; z += 2)
                    {
                        var cornerOffset = new Vector3(extents.x * x, extents.y * y, extents.z * z);
                        maximumHorizontal = Mathf.Max(maximumHorizontal, Mathf.Abs(Vector3.Dot(cornerOffset, right)));
                        maximumVertical = Mathf.Max(maximumVertical, Mathf.Abs(Vector3.Dot(cornerOffset, up)));
                    }
                }
            }

            return Mathf.Max(maximumVertical, maximumHorizontal / aspect) * FramePadding;
        }

        private static Vector3 GetViewDirection(string mapId)
        {
            return mapId switch
            {
                "rocket" => new Vector3(1.15f, 0.52f, -1f).normalized,
                "water-tower" => new Vector3(1.05f, 0.62f, -1f).normalized,
                "pirate-ships" => new Vector3(1.2f, 0.78f, -1.1f).normalized,
                "cauldron" => new Vector3(1.1f, 0.72f, -1f).normalized,
                "the-grinder" => new Vector3(1f, 0.92f, -1f).normalized,
                _ => new Vector3(1f, 0.86f, -1f).normalized
            };
        }

        private static void Render(Camera camera, string assetPath)
        {
            var target = new RenderTexture(
                ThumbnailWidth,
                ThumbnailHeight,
                24,
                RenderTextureFormat.ARGB32,
                RenderTextureReadWrite.sRGB)
            {
                antiAliasing = 4
            };
            var pixels = new Texture2D(ThumbnailWidth, ThumbnailHeight, TextureFormat.RGB24, false);
            var previousTarget = RenderTexture.active;
            var asyncCompilation = ShaderUtil.allowAsyncCompilation;
            try
            {
                ShaderUtil.allowAsyncCompilation = false;
                target.Create();
                for (var frame = 0; frame < 3; frame++)
                {
                    RenderPipeline.SubmitRenderRequest(
                        camera,
                        new UniversalRenderPipeline.SingleCameraRequest { destination = target });
                }

                RenderTexture.active = target;
                pixels.ReadPixels(new Rect(0f, 0f, ThumbnailWidth, ThumbnailHeight), 0, 0);
                pixels.Apply(false, false);
                ValidateRenderedPixels(pixels, assetPath);
                File.WriteAllBytes(assetPath, pixels.EncodeToPNG());
            }
            finally
            {
                ShaderUtil.allowAsyncCompilation = asyncCompilation;
                RenderTexture.active = previousTarget;
                target.Release();
                UnityEngine.Object.DestroyImmediate(target);
                UnityEngine.Object.DestroyImmediate(pixels);
            }
        }

        private static void ValidateRenderedPixels(Texture2D pixels, string assetPath)
        {
            var colors = pixels.GetPixels32();
            var minimumLuminance = byte.MaxValue;
            var maximumLuminance = byte.MinValue;
            for (var index = 0; index < colors.Length; index++)
            {
                var color = colors[index];
                var luminance = (byte)((color.r * 54 + color.g * 183 + color.b * 19) >> 8);
                minimumLuminance = Math.Min(minimumLuminance, luminance);
                maximumLuminance = Math.Max(maximumLuminance, luminance);
            }

            if (maximumLuminance - minimumLuminance < 8)
            {
                throw new InvalidOperationException(
                    $"Thumbnail render for '{assetPath}' is blank or nearly uniform.");
            }
        }

        private static void ConfigureSprite(string assetPath)
        {
            AssetDatabase.ImportAsset(assetPath, ImportAssetOptions.ForceSynchronousImport);
            var importer = AssetImporter.GetAtPath(assetPath) as TextureImporter;
            if (importer == null)
            {
                throw new InvalidOperationException($"Texture importer was not created for '{assetPath}'.");
            }

            importer.textureType = TextureImporterType.Sprite;
            importer.spriteImportMode = SpriteImportMode.Single;
            importer.spritePixelsPerUnit = 100f;
            importer.mipmapEnabled = false;
            importer.sRGBTexture = true;
            importer.alphaIsTransparency = false;
            importer.wrapMode = TextureWrapMode.Clamp;
            importer.filterMode = FilterMode.Bilinear;
            importer.maxTextureSize = 2048;
            importer.textureCompression = TextureImporterCompression.CompressedHQ;
            importer.SaveAndReimport();
        }

        private static void AssignThumbnail(ArenaMapDefinition definition, string assetPath)
        {
            var thumbnail = AssetDatabase.LoadAssetAtPath<Sprite>(assetPath);
            if (thumbnail == null)
            {
                throw new InvalidOperationException($"Sprite could not be loaded from '{assetPath}'.");
            }

            var serializedDefinition = new SerializedObject(definition);
            serializedDefinition.FindProperty("_thumbnail").objectReferenceValue = thumbnail;
            serializedDefinition.ApplyModifiedPropertiesWithoutUndo();
            EditorUtility.SetDirty(definition);
        }

        private static string SanitizeFileName(string value)
        {
            foreach (var invalidCharacter in Path.GetInvalidFileNameChars())
            {
                value = value.Replace(invalidCharacter, '_');
            }

            return value;
        }
    }
}
