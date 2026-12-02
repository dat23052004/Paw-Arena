using System;
using PawArena.UI.Motion;
using UnityEditor;
using UnityEngine;
using UnityEngine.UI;

namespace PawArena.Editor.UI
{
    /// <summary>Installs alpha-driven outer glows directly on the lobby button Images.</summary>
    [InitializeOnLoad]
    public static class LobbyButtonGlowFrameInstaller
    {
        private const int InstallVersion = 5;
        private const int MaxInstallAttempts = 8;
        private const string InstallVersionKey =
            "PawArena.UI.LobbyButtonGlowFrameInstaller.Version";
        private const string GlowShaderName = "PawArena/UI/Button Outer Glow";
        private const string GlowMaterialPath =
            "Assets/_Project/Materials/UI/M_UI_ButtonOuterGlow.mat";
        private const string OuterGlowName = "GlowFrame_Outer";
        private const string BorderFrameName = "GlowFrame_Border";
        private static int _installAttempt;

        private static readonly string[] PrefabPaths =
        {
            "Assets/_Project/Prefabs/UI/PawArenaUI/PawArenaCanvas.prefab",
            "Assets/_Project/Prefabs/UI/PawArenaUI/HUDRoot.prefab"
        };

        private static readonly ButtonStyle[] ButtonStyles =
        {
            new("Nav_Shop", new Color32(255, 210, 76, 255)),
            new("Nav_Inventory", new Color32(190, 114, 255, 255)),
            new("Nav_Emotes", new Color32(255, 104, 199, 255)),
            new("Nav_Event", new Color32(255, 151, 62, 255)),
            new("Nav_Ranked", new Color32(112, 174, 255, 255)),
            new("Nav_Trading", new Color32(87, 238, 249, 255)),
            new("Nav_Rewards", new Color32(255, 221, 88, 255)),
            new("FriendQuestInviteButton", new Color32(123, 255, 112, 255), 0.72f)
        };

        static LobbyButtonGlowFrameInstaller()
        {
            EditorApplication.delayCall += TryInstallMissingGlow;
        }

        [MenuItem("Paw Arena/UI/Refresh Lobby Button Outer Glows")]
        public static void RefreshFromMenu() => Install();

        private static void TryInstallMissingGlow()
        {
            if (EditorApplication.isCompiling || EditorApplication.isUpdating ||
                Shader.Find(GlowShaderName) == null)
            {
                QueueInstallRetry();
                return;
            }

            if (!NeedsInstall())
            {
                return;
            }

            try
            {
                Install();
                _installAttempt = 0;
            }
            catch (Exception exception)
            {
                if (_installAttempt < MaxInstallAttempts)
                {
                    Debug.LogWarning(
                        $"Lobby button outer glow install is waiting for Unity import: {exception.Message}");
                    QueueInstallRetry();
                    return;
                }

                Debug.LogError($"Could not install lobby button outer glows: {exception}");
            }
        }

        private static void QueueInstallRetry()
        {
            if (_installAttempt++ >= MaxInstallAttempts)
            {
                Debug.LogError(
                    $"Could not install lobby button outer glows after {MaxInstallAttempts} attempts.");
                return;
            }

            EditorApplication.delayCall -= TryInstallMissingGlow;
            EditorApplication.delayCall += TryInstallMissingGlow;
        }

        private static void Install()
        {
            var glowMaterial = EnsureGlowMaterial();
            for (var index = 0; index < PrefabPaths.Length; index++)
            {
                if (AssetDatabase.LoadAssetAtPath<GameObject>(PrefabPaths[index]) != null)
                {
                    InstallOnPrefab(PrefabPaths[index], glowMaterial);
                }
            }

            AssetDatabase.SaveAssets();
            EditorPrefs.SetInt(InstallVersionKey, InstallVersion);
            Debug.Log("Lobby button outer glows now follow each Button Image's own sprite mesh.");
        }

        private static bool NeedsInstall()
        {
            if (EditorPrefs.GetInt(InstallVersionKey, 0) < InstallVersion)
            {
                return true;
            }

            var glowMaterial = AssetDatabase.LoadAssetAtPath<Material>(GlowMaterialPath);
            if (glowMaterial == null || glowMaterial.shader == null ||
                glowMaterial.shader.name != GlowShaderName)
            {
                return true;
            }

            var canvasPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(PrefabPaths[0]);
            if (canvasPrefab == null)
            {
                return false;
            }

            for (var index = 0; index < ButtonStyles.Length; index++)
            {
                var target = FindDescendant(canvasPrefab.transform, ButtonStyles[index].ObjectName);
                if (target == null)
                {
                    continue;
                }

                var image = target.GetComponent<Image>();
                if (image == null || image.material != glowMaterial ||
                    target.GetComponent<UIButtonGlowFrame>() == null ||
                    target.Find(OuterGlowName) != null ||
                    target.Find(BorderFrameName) != null)
                {
                    return true;
                }
            }

            return false;
        }

        private static Material EnsureGlowMaterial()
        {
            var shader = Shader.Find(GlowShaderName);
            if (shader == null)
            {
                throw new InvalidOperationException($"Shader '{GlowShaderName}' was not imported.");
            }

            var material = AssetDatabase.LoadAssetAtPath<Material>(GlowMaterialPath);
            if (material == null)
            {
                material = new Material(shader)
                {
                    name = "M_UI_ButtonOuterGlow"
                };
                AssetDatabase.CreateAsset(material, GlowMaterialPath);
            }
            else if (material.shader != shader)
            {
                material.shader = shader;
                EditorUtility.SetDirty(material);
            }

            return material;
        }

        private static void InstallOnPrefab(string prefabPath, Material glowMaterial)
        {
            var root = PrefabUtility.LoadPrefabContents(prefabPath);
            try
            {
                for (var index = 0; index < ButtonStyles.Length; index++)
                {
                    var style = ButtonStyles[index];
                    var target = FindDescendant(root.transform, style.ObjectName);
                    var button = target != null ? target.GetComponent<Button>() : null;
                    var image = target != null ? target.GetComponent<Image>() : null;
                    if (button == null || image == null)
                    {
                        continue;
                    }

                    RemoveGlowChild(target, "ButtonGlowOuter");
                    RemoveGlowChild(target, "ButtonGlowInner");
                    RemoveGlowChild(target, OuterGlowName);
                    RemoveGlowChild(target, BorderFrameName);

                    image.material = glowMaterial;
                    var glow = target.GetComponent<UIButtonGlowFrame>() ??
                               target.gameObject.AddComponent<UIButtonGlowFrame>();
                    glow.Configure(button, style.AccentColor, style.RadiusScale);
                    EditorUtility.SetDirty(image);
                    EditorUtility.SetDirty(glow);
                }

                PrefabUtility.SaveAsPrefabAsset(root, prefabPath);
            }
            finally
            {
                PrefabUtility.UnloadPrefabContents(root);
            }
        }

        private static void RemoveGlowChild(Transform parent, string objectName)
        {
            var child = parent.Find(objectName);
            if (child != null)
            {
                UnityEngine.Object.DestroyImmediate(child.gameObject);
            }
        }

        private static Transform FindDescendant(Transform root, string objectName)
        {
            var descendants = root.GetComponentsInChildren<Transform>(true);
            for (var index = 0; index < descendants.Length; index++)
            {
                if (descendants[index].name == objectName)
                {
                    return descendants[index];
                }
            }

            return null;
        }

        private readonly struct ButtonStyle
        {
            public ButtonStyle(string objectName, Color accentColor, float radiusScale = 1f)
            {
                ObjectName = objectName;
                AccentColor = accentColor;
                RadiusScale = radiusScale;
            }

            public string ObjectName { get; }
            public Color AccentColor { get; }
            public float RadiusScale { get; }
        }
    }
}
