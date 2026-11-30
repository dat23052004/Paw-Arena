using System;
using System.IO;
using TMPro;
using UnityEditor;
using UnityEngine;
using UnityEngine.UI;

namespace PawArena.Editor.UI
{
    [InitializeOnLoad]
    public static class EmotesVisualInstaller
    {
        private const string WindowPrefabPath =
            "Assets/_Project/Prefabs/UI/PawArenaUI/Window_Emotes.prefab";
        private const string CanvasPrefabPath =
            "Assets/_Project/Prefabs/UI/PawArenaUI/PawArenaCanvas.prefab";
        private const string SpriteFolder =
            "Assets/_Project/Sprites/UI/Extracted/GameUI";
        private const string PluginIconFolder =
            "Assets/Plugins/PawArenaUI/Sprites/Icons";
        private const string ObsoleteNormalSlotPath =
            "Assets/_Project/Sprites/UI/Extracted/GameUI/UI_EmoteSlot_Normal_BG.png";
        private const string PendingFileName = "PawArenaEmotesVisual.pending";
        private const string ResultFileName = "PawArenaEmotesVisual.result";
        private const int GroupCount = 3;
        private const int SlotCount = 8;
        private const float RootWidth = 700f;
        private const float RootHeight = 800f;
        private const float WheelSize = 620f;
        private const float SlotRadius = 211f;
        private const float SlotHitAreaSize = 150f;
        private const float SelectionVisualSize = 150f;
        private const float SelectedSlotScale = 1.1f;
        private const float IconSize = 94f;

        private static readonly string[][] GroupIconNames =
        {
            new[]
            {
                "icon_wave", "icon_stretch", "icon_ninelives", "icon_beam",
                "icon_pounce", "icon_poof", "icon_sparks", "icon_confetti"
            },
            new[]
            {
                "icon_stomp", "icon_dash", "icon_firework", "icon_fishbone",
                "icon_paw", "icon_sound", "icon_music", "icon_heart"
            },
            new[]
            {
                "icon_star_wand", "icon_flame", "icon_candy", "icon_bolt",
                "icon_trophy", "icon_skull", "icon_crown", "icon_egg"
            }
        };

        private static bool _isRunning;

        static EmotesVisualInstaller()
        {
            EditorApplication.delayCall += TryRunPendingInstall;
        }

        [MenuItem("Paw Arena/UI/Rebuild Emotes Visual Layout")]
        public static void RebuildFromMenu()
        {
            RebuildAndValidate();
            File.WriteAllText(
                ResultPath,
                $"SUCCESS {DateTimeOffset.Now:O}");
            if (File.Exists(PendingPath))
            {
                File.Delete(PendingPath);
            }

            Debug.Log("[Emotes UI] Visual layout rebuilt successfully.");
        }

        private static string ProjectRoot =>
            Directory.GetParent(Application.dataPath)?.FullName ?? string.Empty;

        private static string PendingPath =>
            Path.Combine(ProjectRoot, "Library", PendingFileName);

        private static string ResultPath =>
            Path.Combine(ProjectRoot, "Library", ResultFileName);

        private static void TryRunPendingInstall()
        {
            if (_isRunning || !File.Exists(PendingPath) || EditorApplication.isCompiling)
            {
                return;
            }

            _isRunning = true;
            try
            {
                RebuildAndValidate();
                File.WriteAllText(
                    ResultPath,
                    $"SUCCESS {DateTimeOffset.Now:O}");
                File.Delete(PendingPath);
                Debug.Log("[Emotes UI] Pending visual layout install completed.");
            }
            catch (Exception exception)
            {
                File.WriteAllText(
                    ResultPath,
                    $"FAILED {DateTimeOffset.Now:O}{Environment.NewLine}{exception}");
                Debug.LogException(exception);
            }
            finally
            {
                _isRunning = false;
            }
        }

        private static void RebuildAndValidate()
        {
            ValidateRequiredAssets();
            RebuildStandaloneWindow();
            RebuildCanvasWindow();
            DeleteObsoleteNormalSlotAsset();
            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
            ValidateSavedPrefab(WindowPrefabPath);
            ValidateCanvasWindow();
        }

        private static void RebuildStandaloneWindow()
        {
            var root = PrefabUtility.LoadPrefabContents(WindowPrefabPath);
            try
            {
                RebuildWindow(root);
                PrefabUtility.SaveAsPrefabAsset(root, WindowPrefabPath);
            }
            finally
            {
                PrefabUtility.UnloadPrefabContents(root);
            }
        }

        private static void RebuildCanvasWindow()
        {
            var canvasRoot = PrefabUtility.LoadPrefabContents(CanvasPrefabPath);
            try
            {
                var window = FindDescendant(canvasRoot.transform, "Window_Emotes");
                if (window == null)
                {
                    throw new InvalidOperationException(
                        $"Window_Emotes was not found in {CanvasPrefabPath}.");
                }

                RebuildWindow(window.gameObject);
                PrefabUtility.SaveAsPrefabAsset(canvasRoot, CanvasPrefabPath);
            }
            finally
            {
                PrefabUtility.UnloadPrefabContents(canvasRoot);
            }
        }

        private static void RebuildWindow(GameObject root)
        {
            Undo.RegisterFullObjectHierarchyUndo(root, "Rebuild Emotes visual layout");

            var font = root.GetComponentInChildren<TMP_Text>(true)?.font ??
                       TMP_Settings.defaultFontAsset;
            var rootRect = RequireComponent<RectTransform>(root);
            rootRect.anchorMin = new Vector2(0.5f, 0.5f);
            rootRect.anchorMax = new Vector2(0.5f, 0.5f);
            rootRect.pivot = new Vector2(0.5f, 0.5f);
            rootRect.anchoredPosition = Vector2.zero;
            rootRect.sizeDelta = new Vector2(RootWidth, RootHeight);

            for (var index = root.transform.childCount - 1; index >= 0; index--)
            {
                Undo.DestroyObjectImmediate(root.transform.GetChild(index).gameObject);
            }

            BuildHeader(rootRect, font, root.layer);
            BuildContent(rootRect, font, root.layer);
            BuildFooter(rootRect, font, root.layer);
            EditorUtility.SetDirty(root);
        }

        private static void BuildHeader(
            RectTransform root,
            TMP_FontAsset font,
            int layer)
        {
            var header = CreateImage(
                "EmotesHeaderPanel",
                root,
                LoadSprite("UI_Pill_Navy_BG"),
                Image.Type.Sliced,
                layer);
            SetCenteredRect(header.rectTransform, new Vector2(316f, 76f), new Vector2(0f, 350f));
            header.color = new Color(1f, 1f, 1f, 0.94f);

            var previous = CreateNavigationButton(
                "EmoteGroupPrevious",
                header.rectTransform,
                "PreviousIcon",
                LoadSprite("UI_Navigation_Left_Icon"),
                layer);
            SetCenteredRect(
                previous.image.rectTransform,
                new Vector2(70f, 66f),
                new Vector2(-116f, 0f));

            var indicator = CreateText(
                "EmoteGroupIndicator",
                header.rectTransform,
                "1 / 3",
                font,
                34f,
                layer);
            SetCenteredRect(indicator.rectTransform, new Vector2(142f, 64f), Vector2.zero);

            var next = CreateNavigationButton(
                "EmoteGroupNext",
                header.rectTransform,
                "NextIcon",
                LoadSprite("UI_Navigation_Right_Icon"),
                layer);
            SetCenteredRect(
                next.image.rectTransform,
                new Vector2(70f, 66f),
                new Vector2(116f, 0f));
        }

        private static void BuildContent(
            RectTransform root,
            TMP_FontAsset font,
            int layer)
        {
            var content = CreateRectObject("EmotesContentPanel", root, layer);
            SetCenteredRect(content, new Vector2(WheelSize, WheelSize), new Vector2(0f, 4f));

            var wheel = CreateImage(
                "EmoteWheelBackground",
                content,
                LoadSprite("UI_EmoteWheel_BG"),
                Image.Type.Simple,
                layer);
            Stretch(wheel.rectTransform);
            wheel.preserveAspect = false;
            wheel.raycastTarget = false;

            for (var groupIndex = 0; groupIndex < GroupCount; groupIndex++)
            {
                var group = CreateRectObject($"EmoteGroup_{groupIndex}", content, layer);
                Stretch(group);
                BuildGroup(group, groupIndex, layer);
                group.gameObject.SetActive(groupIndex == 0);
            }

            var title = CreateText(
                "EmotesTitle",
                content,
                "EMOTES",
                font,
                46f,
                layer);
            SetCenteredRect(title.rectTransform, new Vector2(260f, 108f), Vector2.zero);
        }

        private static void BuildGroup(
            RectTransform group,
            int groupIndex,
            int layer)
        {
            var selectedSprite = LoadSprite("UI_EmoteSlot_Selected_BG");
            for (var slotIndex = 0; slotIndex < SlotCount; slotIndex++)
            {
                var angle = (90f - slotIndex * 45f) * Mathf.Deg2Rad;
                var position = new Vector2(
                    Mathf.Cos(angle) * SlotRadius,
                    Mathf.Sin(angle) * SlotRadius);
                var slot = CreateButton(
                    $"EmoteSlot_{slotIndex}",
                    group,
                    null,
                    Image.Type.Simple,
                    layer);
                SetCenteredRect(
                    slot.image.rectTransform,
                    new Vector2(SlotHitAreaSize, SlotHitAreaSize),
                    position);
                slot.image.color = Color.clear;

                var selection = CreateImage(
                    "SelectionVisual",
                    slot.image.rectTransform,
                    selectedSprite,
                    Image.Type.Simple,
                    layer);
                SetCenteredRect(
                    selection.rectTransform,
                    new Vector2(SelectionVisualSize, SelectionVisualSize),
                    Vector2.zero);
                selection.preserveAspect = false;
                selection.raycastTarget = false;
                selection.gameObject.SetActive(slotIndex == 0);

                var iconName = GroupIconNames[groupIndex][slotIndex];
                var icon = CreateImage(
                    $"EmoteIcon_{slotIndex}",
                    slot.image.rectTransform,
                    LoadPluginIcon(iconName),
                    Image.Type.Simple,
                    layer);
                SetCenteredRect(
                    icon.rectTransform,
                    new Vector2(IconSize, IconSize),
                    Vector2.zero);
                icon.preserveAspect = true;
                icon.raycastTarget = false;

                if (slotIndex == 0)
                {
                    slot.image.rectTransform.localScale =
                        Vector3.one * SelectedSlotScale;
                }
            }
        }

        private static Button CreateNavigationButton(
            string name,
            RectTransform parent,
            string iconObjectName,
            Sprite iconSprite,
            int layer)
        {
            var button = CreateButton(
                name,
                parent,
                LoadSprite("UI_Button_Blue_BG"),
                Image.Type.Sliced,
                layer);

            var icon = CreateImage(
                iconObjectName,
                button.image.rectTransform,
                iconSprite,
                Image.Type.Simple,
                layer);
            SetCenteredRect(icon.rectTransform, new Vector2(30f, 44f), Vector2.zero);
            icon.preserveAspect = true;
            icon.raycastTarget = false;
            return button;
        }

        private static void BuildFooter(
            RectTransform root,
            TMP_FontAsset font,
            int layer)
        {
            var footer = CreateRectObject("EmotesFooterPanel", root, layer);
            SetCenteredRect(footer, new Vector2(220f, 68f), new Vector2(0f, -356f));

            var close = CreateButton(
                "Close_Emotes",
                footer,
                LoadSprite("UI_Button_Pink_BG"),
                Image.Type.Sliced,
                layer);
            SetCenteredRect(close.image.rectTransform, new Vector2(210f, 62f), Vector2.zero);

            var label = CreateText(
                "CloseEmotesLabel",
                close.image.rectTransform,
                "CLOSE",
                font,
                28f,
                layer);
            Stretch(label.rectTransform, 8f, 8f, 4f, 4f);
        }

        private static RectTransform CreateRectObject(
            string name,
            RectTransform parent,
            int layer)
        {
            var gameObject = new GameObject(name, typeof(RectTransform));
            Undo.RegisterCreatedObjectUndo(gameObject, $"Create {name}");
            gameObject.layer = layer;
            var rect = gameObject.GetComponent<RectTransform>();
            rect.SetParent(parent, false);
            return rect;
        }

        private static Image CreateImage(
            string name,
            RectTransform parent,
            Sprite sprite,
            Image.Type imageType,
            int layer)
        {
            var gameObject = new GameObject(
                name,
                typeof(RectTransform),
                typeof(CanvasRenderer),
                typeof(Image));
            Undo.RegisterCreatedObjectUndo(gameObject, $"Create {name}");
            gameObject.layer = layer;
            var rect = gameObject.GetComponent<RectTransform>();
            rect.SetParent(parent, false);
            var image = gameObject.GetComponent<Image>();
            image.sprite = sprite;
            image.type = imageType;
            return image;
        }

        private static Button CreateButton(
            string name,
            RectTransform parent,
            Sprite sprite,
            Image.Type imageType,
            int layer)
        {
            var image = CreateImage(name, parent, sprite, imageType, layer);
            image.raycastTarget = true;
            var button = Undo.AddComponent<Button>(image.gameObject);
            button.targetGraphic = image;
            button.transition = Selectable.Transition.ColorTint;
            button.navigation = new Navigation { mode = Navigation.Mode.None };

            var colors = button.colors;
            colors.normalColor = Color.white;
            colors.highlightedColor = new Color(1.08f, 1.08f, 1.08f, 1f);
            colors.pressedColor = new Color(0.82f, 0.9f, 1f, 1f);
            colors.selectedColor = Color.white;
            colors.disabledColor = new Color(0.55f, 0.58f, 0.66f, 0.75f);
            colors.colorMultiplier = 1f;
            colors.fadeDuration = 0.08f;
            button.colors = colors;
            return button;
        }

        private static TextMeshProUGUI CreateText(
            string name,
            RectTransform parent,
            string value,
            TMP_FontAsset font,
            float fontSize,
            int layer)
        {
            var gameObject = new GameObject(
                name,
                typeof(RectTransform),
                typeof(CanvasRenderer),
                typeof(TextMeshProUGUI),
                typeof(Outline));
            Undo.RegisterCreatedObjectUndo(gameObject, $"Create {name}");
            gameObject.layer = layer;
            var rect = gameObject.GetComponent<RectTransform>();
            rect.SetParent(parent, false);

            var text = gameObject.GetComponent<TextMeshProUGUI>();
            text.text = value;
            text.font = font;
            text.fontSize = fontSize;
            text.fontStyle = FontStyles.Bold;
            text.color = Color.white;
            text.alignment = TextAlignmentOptions.Center;
            text.textWrappingMode = TextWrappingModes.NoWrap;
            text.raycastTarget = false;

            var outline = gameObject.GetComponent<Outline>();
            outline.effectColor = new Color(0.01f, 0.02f, 0.08f, 0.9f);
            outline.effectDistance = new Vector2(2f, -2f);
            return text;
        }

        private static void SetCenteredRect(
            RectTransform rect,
            Vector2 size,
            Vector2 position)
        {
            rect.anchorMin = new Vector2(0.5f, 0.5f);
            rect.anchorMax = new Vector2(0.5f, 0.5f);
            rect.pivot = new Vector2(0.5f, 0.5f);
            rect.anchoredPosition = position;
            rect.sizeDelta = size;
            rect.localScale = Vector3.one;
        }

        private static void Stretch(
            RectTransform rect,
            float left = 0f,
            float right = 0f,
            float top = 0f,
            float bottom = 0f)
        {
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.pivot = new Vector2(0.5f, 0.5f);
            rect.offsetMin = new Vector2(left, bottom);
            rect.offsetMax = new Vector2(-right, -top);
            rect.localScale = Vector3.one;
        }

        private static Sprite LoadSprite(string fileName)
        {
            var path = $"{SpriteFolder}/{fileName}.png";
            var sprite = AssetDatabase.LoadAssetAtPath<Sprite>(path);
            if (sprite == null)
            {
                throw new InvalidOperationException($"Sprite is missing: {path}");
            }

            return sprite;
        }

        private static Sprite LoadPluginIcon(string fileName)
        {
            var path = $"{PluginIconFolder}/{fileName}.png";
            var sprite = AssetDatabase.LoadAssetAtPath<Sprite>(path);
            if (sprite == null)
            {
                throw new InvalidOperationException($"Emote icon is missing: {path}");
            }

            return sprite;
        }

        private static T RequireComponent<T>(GameObject gameObject)
            where T : Component
        {
            var component = gameObject.GetComponent<T>();
            if (component == null)
            {
                throw new InvalidOperationException(
                    $"{typeof(T).Name} is missing from {gameObject.name}.");
            }

            return component;
        }

        private static Transform FindDescendant(Transform root, string objectName)
        {
            foreach (var child in root.GetComponentsInChildren<Transform>(true))
            {
                if (child.name == objectName)
                {
                    return child;
                }
            }

            return null;
        }

        private static Transform FindDirectChild(Transform parent, string objectName)
        {
            for (var index = 0; index < parent.childCount; index++)
            {
                var child = parent.GetChild(index);
                if (child.name == objectName)
                {
                    return child;
                }
            }

            return null;
        }

        private static void ValidateRequiredAssets()
        {
            if (AssetDatabase.LoadAssetAtPath<GameObject>(WindowPrefabPath) == null)
            {
                throw new InvalidOperationException(
                    $"Window prefab is missing: {WindowPrefabPath}");
            }

            if (AssetDatabase.LoadAssetAtPath<GameObject>(CanvasPrefabPath) == null)
            {
                throw new InvalidOperationException(
                    $"Canvas prefab is missing: {CanvasPrefabPath}");
            }

            LoadSprite("UI_EmoteWheel_BG");
            LoadSprite("UI_EmoteSlot_Selected_BG");
            LoadSprite("UI_Button_Blue_BG");
            LoadSprite("UI_Navigation_Left_Icon");
            LoadSprite("UI_Navigation_Right_Icon");
            LoadSprite("UI_Pill_Navy_BG");
            LoadSprite("UI_Button_Pink_BG");
            foreach (var group in GroupIconNames)
            {
                foreach (var icon in group)
                {
                    LoadPluginIcon(icon);
                }
            }
        }

        private static void DeleteObsoleteNormalSlotAsset()
        {
            if (AssetDatabase.LoadMainAssetAtPath(ObsoleteNormalSlotPath) == null)
            {
                return;
            }

            if (!AssetDatabase.DeleteAsset(ObsoleteNormalSlotPath))
            {
                throw new InvalidOperationException(
                    $"Could not delete obsolete sprite: {ObsoleteNormalSlotPath}");
            }
        }

        private static void ValidateSavedPrefab(string prefabPath)
        {
            var root = PrefabUtility.LoadPrefabContents(prefabPath);
            try
            {
                ValidateWindow(root);
            }
            finally
            {
                PrefabUtility.UnloadPrefabContents(root);
            }
        }

        private static void ValidateCanvasWindow()
        {
            var canvasRoot = PrefabUtility.LoadPrefabContents(CanvasPrefabPath);
            try
            {
                var window = FindDescendant(canvasRoot.transform, "Window_Emotes");
                if (window == null)
                {
                    throw new InvalidOperationException(
                        "Window_Emotes is missing from PawArenaCanvas.");
                }

                ValidateWindow(window.gameObject);
            }
            finally
            {
                PrefabUtility.UnloadPrefabContents(canvasRoot);
            }
        }

        private static void ValidateWindow(GameObject root)
        {
            var header = FindDirectChild(root.transform, "EmotesHeaderPanel");
            var content = FindDirectChild(root.transform, "EmotesContentPanel");
            var footer = FindDirectChild(root.transform, "EmotesFooterPanel");
            if (root.transform.childCount != 3 ||
                header == null || content == null || footer == null)
            {
                throw new InvalidOperationException(
                    $"{root.name} must contain exactly Header, Content and Footer panels.");
            }

            var previous = FindDirectChild(header, "EmoteGroupPrevious");
            var next = FindDirectChild(header, "EmoteGroupNext");
            if (previous == null ||
                FindDirectChild(header, "EmoteGroupIndicator") == null ||
                next == null ||
                FindDirectChild(previous, "PreviousIcon") == null ||
                FindDirectChild(next, "NextIcon") == null)
            {
                throw new InvalidOperationException("Emotes header is incomplete.");
            }

            ValidateNavigationBackground(previous);
            ValidateNavigationBackground(next);

            var foundGroups = 0;
            for (var groupIndex = 0; groupIndex < GroupCount; groupIndex++)
            {
                var group = FindDirectChild(content, $"EmoteGroup_{groupIndex}");
                if (group == null)
                {
                    throw new InvalidOperationException(
                        $"EmoteGroup_{groupIndex} is missing.");
                }

                foundGroups++;
                if (group.childCount != SlotCount)
                {
                    throw new InvalidOperationException(
                        $"EmoteGroup_{groupIndex} expected {SlotCount} slots, " +
                        $"found {group.childCount}.");
                }

                for (var slotIndex = 0; slotIndex < SlotCount; slotIndex++)
                {
                    var slot = FindDirectChild(group, $"EmoteSlot_{slotIndex}");
                    var selection = slot == null
                        ? null
                        : FindDirectChild(slot, "SelectionVisual");
                    var icon = slot == null
                        ? null
                        : FindDirectChild(slot, $"EmoteIcon_{slotIndex}");
                    var slotImage = slot?.GetComponent<Image>();
                    if (slot == null || selection == null || icon == null ||
                        slotImage == null || slotImage.sprite != null)
                    {
                        throw new InvalidOperationException(
                            $"EmoteGroup_{groupIndex}/EmoteSlot_{slotIndex} " +
                            "must use a transparent hit area with SelectionVisual and icon children.");
                    }
                }
            }

            if (foundGroups != GroupCount)
            {
                throw new InvalidOperationException(
                    $"Expected exactly {GroupCount} emote groups.");
            }

            if (FindDirectChild(footer, "Close_Emotes") == null)
            {
                throw new InvalidOperationException("Close_Emotes is missing.");
            }
        }

        private static void ValidateNavigationBackground(Transform navigationButton)
        {
            var image = navigationButton.GetComponent<Image>();
            if (image == null || image.sprite == null ||
                image.sprite.name != "UI_Button_Blue_BG")
            {
                throw new InvalidOperationException(
                    $"{navigationButton.name} must use UI_Button_Blue_BG.");
            }
        }

    }
}
