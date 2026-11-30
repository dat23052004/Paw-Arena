using System;
using System.Collections.Generic;
using System.IO;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace PawArena.Editor.UI
{
    /// <summary>Imports and applies the approved glossy Inventory UI skin.</summary>
    public static class InventoryUiSkinInstaller
    {
        private const string AssetRoot = "Assets/_Project/Sprites/UI/Inventory_Refresh";
        private const string CanvasPrefab = "Assets/_Project/Prefabs/UI/PawArenaUI/PawArenaCanvas.prefab";
        private const string MainScene = "Assets/_Project/Scenes/Main.unity";
        private const string PawCoinIcon =
            "Assets/_Project/Sprites/UI/CatBattle_Lobby_UI/Currency/Remade/PawCoin_Icon.png";

        private static readonly string[] PrefabPaths =
        {
            CanvasPrefab
        };

        private static readonly Dictionary<string, Vector4> Borders = new(StringComparer.Ordinal)
        {
            ["Inventory_MainPanel_BG.png"] = new Vector4(42f, 42f, 42f, 42f),
            ["Inventory_DetailPanel_BG.png"] = new Vector4(36f, 36f, 36f, 36f),
            ["Inventory_TabBar_BG.png"] = new Vector4(52f, 52f, 52f, 52f),
            ["Tab_Selected_BG.png"] = new Vector4(58f, 58f, 58f, 58f),
            ["SearchField_BG.png"] = new Vector4(34f, 34f, 34f, 34f),
            ["Button_Action_Green_BG.png"] = new Vector4(70f, 70f, 70f, 70f),
            ["DetailStat_Row_BG.png"] = new Vector4(64f, 64f, 64f, 64f),
            ["Scrollbar_Track.png"] = new Vector4(24f, 24f, 24f, 24f),
            ["Scrollbar_Thumb.png"] = new Vector4(28f, 28f, 28f, 28f),
            ["ItemCard_Common.png"] = new Vector4(54f, 54f, 54f, 54f),
            ["ItemCard_Uncommon.png"] = new Vector4(54f, 54f, 54f, 54f),
            ["ItemCard_Rare.png"] = new Vector4(54f, 54f, 54f, 54f),
            ["ItemCard_Epic.png"] = new Vector4(54f, 54f, 54f, 54f),
            ["ItemCard_Legendary.png"] = new Vector4(54f, 54f, 54f, 54f),
            ["RarityBadge_Common.png"] = new Vector4(48f, 48f, 48f, 48f),
            ["RarityBadge_Uncommon.png"] = new Vector4(48f, 48f, 48f, 48f),
            ["RarityBadge_Rare.png"] = new Vector4(48f, 48f, 48f, 48f),
            ["RarityBadge_Epic.png"] = new Vector4(48f, 48f, 48f, 48f),
            ["RarityBadge_Legendary.png"] = new Vector4(48f, 48f, 48f, 48f)
        };

        /// <summary>Applies the approved skin from the Unity menu.</summary>
        [MenuItem("Paw Arena/UI/Apply Approved Inventory Skin")]
        public static void ApplyFromMenu() => ApplyApprovedSkin();

        /// <summary>Runs the Inventory hierarchy regression test against the Main scene.</summary>
        [MenuItem("Paw Arena/UI/Validate Inventory In Main Scene")]
        public static void ValidateMainSceneFromMenu() => ValidateMainSceneInventory();

        /// <summary>Batch-mode entry point used to import, wire and validate the Inventory skin.</summary>
        public static void ApplyApprovedSkin()
        {
            ImportSprites();
            AssetDatabase.Refresh(ImportAssetOptions.ForceSynchronousImport);

            for (var i = 0; i < PrefabPaths.Length; i++)
            {
                ApplyToPrefab(PrefabPaths[i]);
            }

            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh(ImportAssetOptions.ForceSynchronousImport);
            Debug.Log("Approved Inventory UI skin and canonical hierarchy applied to PawArenaCanvas.");
        }

        private static void ImportSprites()
        {
            foreach (var pair in Borders)
            {
                var path = $"{AssetRoot}/{pair.Key}";
                AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceSynchronousImport);
                if (AssetImporter.GetAtPath(path) is not TextureImporter importer)
                {
                    throw new InvalidOperationException($"Texture importer is unavailable for {path}.");
                }

                importer.textureType = TextureImporterType.Sprite;
                importer.spriteImportMode = SpriteImportMode.Single;
                importer.alphaIsTransparency = true;
                importer.mipmapEnabled = false;
                importer.sRGBTexture = true;
                importer.wrapMode = TextureWrapMode.Clamp;
                importer.filterMode = FilterMode.Bilinear;
                importer.textureCompression = TextureImporterCompression.Uncompressed;
                importer.maxTextureSize = 2048;
                importer.spritePixelsPerUnit = 100f;
                importer.spriteBorder = pair.Value;
                importer.SaveAndReimport();
            }

            ConfigureSimpleSprite("Button_Close.png");
        }

        private static void ConfigureSimpleSprite(string fileName)
        {
            var path = $"{AssetRoot}/{fileName}";
            AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceSynchronousImport);
            if (AssetImporter.GetAtPath(path) is not TextureImporter importer)
            {
                throw new InvalidOperationException($"Texture importer is unavailable for {path}.");
            }

            importer.textureType = TextureImporterType.Sprite;
            importer.spriteImportMode = SpriteImportMode.Single;
            importer.alphaIsTransparency = true;
            importer.mipmapEnabled = false;
            importer.sRGBTexture = true;
            importer.wrapMode = TextureWrapMode.Clamp;
            importer.filterMode = FilterMode.Bilinear;
            importer.textureCompression = TextureImporterCompression.Uncompressed;
            importer.maxTextureSize = 1024;
            importer.spritePixelsPerUnit = 100f;
            importer.SaveAndReimport();
        }

        private static void ApplyToPrefab(string prefabPath)
        {
            var prefabRoot = PrefabUtility.LoadPrefabContents(prefabPath);
            try
            {
                var window = Find(prefabRoot.transform, "Window_Inventory");
                if (window == null && string.Equals(prefabRoot.name, "Window_Inventory", StringComparison.Ordinal))
                {
                    window = prefabRoot.transform;
                }

                if (window == null)
                {
                    throw new InvalidOperationException($"Window_Inventory was not found in {prefabPath}.");
                }

                ApplyVisuals(window, prefabRoot.transform);
                var itemTemplate = EnsureInventoryItemTemplate(window);
                RemoveLegacyPageContent(window);
                ApplyViewReferences(prefabRoot, itemTemplate);
                ValidatePrefabHierarchy(window, itemTemplate, prefabPath);
                PrefabUtility.SaveAsPrefabAsset(prefabRoot, prefabPath);
            }
            finally
            {
                PrefabUtility.UnloadPrefabContents(prefabRoot);
            }
        }

        private static void ApplyVisuals(Transform window, Transform prefabRoot)
        {
            var commonCard = Sprite("ItemCard_Common.png");
            var detailRow = Sprite("DetailStat_Row_BG.png");

            SetImage(window, "InventoryList", Sprite("Inventory_MainPanel_BG.png"), Image.Type.Sliced);
            SetImage(window, "InventoryDetail", Sprite("Inventory_DetailPanel_BG.png"), Image.Type.Sliced);
            SetImage(window, "InventoryTabBar", Sprite("Inventory_TabBar_BG.png"), Image.Type.Sliced);
            SetImage(window, "Btn_Equip", Sprite("Button_Action_Green_BG.png"), Image.Type.Sliced);
            SetImage(window, "Close_Inventory", Sprite("Button_Close.png"), Image.Type.Simple);

            // The search bar belongs to the full canvas composition and is intentionally
            // absent from the standalone Window_Inventory prefab.
            SetOptionalImage(
                prefabRoot,
                "InventorySearchPanel",
                Sprite("SearchField_BG.png"),
                Image.Type.Sliced);

            var closeIcon = Find(window, "Close_InventoryIcon");
            if (closeIcon != null && closeIcon.TryGetComponent<Image>(out var closeIconImage))
            {
                closeIconImage.enabled = false;
            }

            var placeholder = Find(prefabRoot, "InventorySearchPlaceholder");
            if (placeholder != null && placeholder.TryGetComponent<TMP_Text>(out var placeholderText))
            {
                placeholderText.text = "Search for an item...";
            }

            var searchLabel = Find(prefabRoot, "InventorySearchLabel");
            if (searchLabel != null && searchLabel.TryGetComponent<TMP_Text>(out var searchLabelText))
            {
                searchLabelText.text = "Search for an item...";
            }

            var detail = Find(window, "InventoryDetail");
            var icon = Find(window, "Inventory_Icon") as RectTransform;
            if (detail != null && icon != null)
            {
                EnsureBackingImage(detail, icon, "Inventory_IconBackground", icon.sizeDelta, Vector2.zero, commonCard);
            }

            var rarity = Find(window, "Inventory_Rarity_txt") as RectTransform;
            if (detail != null && rarity != null)
            {
                var rarityBackground = rarity.parent != null
                    ? rarity.parent.GetComponent<Image>()
                    : null;
                if (rarityBackground != null &&
                    string.Equals(rarity.parent.name, "Inventory_RarityBackground", StringComparison.Ordinal))
                {
                    rarityBackground.sprite = Sprite("RarityBadge_Common.png");
                    rarityBackground.type = Image.Type.Sliced;
                    rarityBackground.color = Color.white;
                    rarityBackground.raycastTarget = false;
                }
                else
                {
                    EnsureBackingImage(
                        detail,
                        rarity,
                        "Inventory_RarityBackground",
                        rarity.sizeDelta,
                        Vector2.zero,
                        Sprite("RarityBadge_Common.png"));
                }
            }

            var description = Find(window, "Inventory_Description") as RectTransform;
            if (detail != null && description != null)
            {
                var detailContent = description.parent as RectTransform;
                Require(detailContent, "Inventory_Description must be inside a detail content container.");
                var typeRow = EnsureBackingImage(
                    detailContent,
                    description,
                    "Inventory_DetailTypeRow",
                    new Vector2(410f, 42f),
                    Vector2.zero,
                    detailRow);
                var sourceRow = EnsureBackingImage(
                    detailContent,
                    description,
                    "Inventory_DetailSourceRow",
                    new Vector2(410f, 42f),
                    Vector2.zero,
                    detailRow);
                EnsureDetailRowText(typeRow.rectTransform, description, "Label", true);
                EnsureDetailRowText(typeRow.rectTransform, description, "Value", false);
                EnsureDetailRowText(sourceRow.rectTransform, description, "Label", true);
                EnsureDetailRowText(sourceRow.rectTransform, description, "Value", false);
                ConfigureDetailContent(detailContent, typeRow.rectTransform, sourceRow.rectTransform, description);
                typeRow.gameObject.SetActive(false);
                sourceRow.gameObject.SetActive(false);
            }

            EnsureInventoryPageLayouts(window);
        }

        private static void ValidatePrefabHierarchy(
            Transform window,
            GameObject itemTemplate,
            string prefabPath)
        {
            Require(HasCanonicalHierarchy(window), $"Inventory hierarchy is not canonical in {prefabPath}.");
            Require(itemTemplate, $"InventoryItemTemplate is missing in {prefabPath}.");
            RequireImage(window, "InventoryList");
            RequireImage(window, "InventoryDetail");
            RequireImage(window, "InventoryTabBar");
            RequireImage(window, "Btn_Equip");
            RequireImage(window, "Close_Inventory");

            RequireInventoryView(window.root);
        }

        private static void ValidateMainSceneInventory()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode)
            {
                return;
            }

            var scene = SceneManager.GetSceneByPath(MainScene);
            var closePreviewScene = !scene.IsValid() || !scene.isLoaded;
            if (closePreviewScene)
            {
                scene = EditorSceneManager.OpenPreviewScene(MainScene);
            }

            try
            {
                var window = FindInScene(scene, "Window_Inventory");
                Require(window, $"Window_Inventory was not found in {MainScene}.");
                RequireImage(window, "InventoryList");
                RequireImage(window, "InventoryDetail");
                RequireImage(window, "InventoryTabBar");
                RequireImage(window, "Btn_Equip");
                RequireImage(window, "Close_Inventory");
                RequireImage(window, "InventorySearchPanel");

                for (var pageIndex = 0; pageIndex < 5; pageIndex++)
                {
                    var page = Find(window, "InvPage_" + pageIndex);
                    Require(page, $"InvPage_{pageIndex} was not found in {MainScene}.");

                    var scroll = FindDirect(page, "InventoryScroll");
                    Require(scroll, $"InventoryScroll was not found under InvPage_{pageIndex}.");
                    var scrollRect = scroll.GetComponent<ScrollRect>();
                    Require(scrollRect, $"ScrollRect is missing on InvPage_{pageIndex}/InventoryScroll.");

                    var viewport = FindDirect(scroll, "Viewport");
                    var content = viewport != null ? FindDirect(viewport, "Content") : null;
                    var owned = content != null ? FindDirect(content, "OwnedGroup") : null;
                    var unowned = content != null ? FindDirect(content, "UnownedGroup") : null;
                    Require(viewport, $"Viewport is missing on InvPage_{pageIndex}.");
                    Require(content, $"Content is missing on InvPage_{pageIndex}.");
                    Require(owned, $"OwnedGroup is missing on InvPage_{pageIndex}.");
                    Require(unowned, $"UnownedGroup is missing on InvPage_{pageIndex}.");
                    Require(FindDirect(owned, "Items"), $"OwnedGroup/Items is missing on InvPage_{pageIndex}.");
                    Require(FindDirect(unowned, "Items"), $"UnownedGroup/Items is missing on InvPage_{pageIndex}.");
                    Require(scrollRect.content == content, $"ScrollRect content is not wired on InvPage_{pageIndex}.");
                    Require(scrollRect.viewport == viewport, $"ScrollRect viewport is not wired on InvPage_{pageIndex}.");
                    Require(scrollRect.verticalScrollbar != null, $"Scrollbar is not wired on InvPage_{pageIndex}.");
                }

                RequireImage(window, "Inventory_DetailTypeRow");
                RequireImage(window, "Inventory_DetailSourceRow");
                RequireInventoryView(window.root);
                Debug.Log("Inventory UI validation passed in Assets/_Project/Scenes/Main.unity.");
            }
            finally
            {
                if (closePreviewScene && scene.IsValid())
                {
                    EditorSceneManager.ClosePreviewScene(scene);
                }
            }
        }

        private static Transform FindInScene(Scene scene, string objectName)
        {
            var roots = scene.GetRootGameObjects();
            for (var i = 0; i < roots.Length; i++)
            {
                var found = Find(roots[i].transform, objectName);
                if (found != null)
                {
                    return found;
                }
            }

            return null;
        }

        private static void RequireInventoryView(Transform searchRoot)
        {
            var behaviours = searchRoot.GetComponentsInChildren<MonoBehaviour>(true);
            for (var i = 0; i < behaviours.Length; i++)
            {
                if (behaviours[i] == null)
                {
                    continue;
                }

                var serialized = new SerializedObject(behaviours[i]);
                if (serialized.FindProperty("_rarityCardSprites") != null)
                {
                    return;
                }
            }

            throw new InvalidOperationException(
                $"InventoryView was not found under {searchRoot.name} in {MainScene}.");
        }

        private static void RequireImage(Transform root, string objectName)
        {
            var target = Find(root, objectName);
            Require(target, $"{objectName} was not found under {root.name} in {MainScene}.");
            Require(target.GetComponent<Image>(), $"Image is missing on {objectName} in {MainScene}.");
        }

        private static void Require(UnityEngine.Object value, string message)
        {
            if (value == null)
            {
                throw new InvalidOperationException(message);
            }
        }

        private static void Require(bool condition, string message)
        {
            if (!condition)
            {
                throw new InvalidOperationException(message);
            }
        }

        private static void EnsureInventoryPageLayouts(Transform window)
        {
            for (var pageIndex = 0; pageIndex < 5; pageIndex++)
            {
                var page = Find(window, "InvPage_" + pageIndex) as RectTransform;
                if (page != null)
                {
                    EnsureInventoryPageLayout(page);
                }
            }
        }

        private static GameObject EnsureInventoryItemTemplate(Transform window)
        {
            var inventoryList = Find(window, "InventoryList");
            Require(inventoryList, "InventoryList is required before creating the shared item template.");

            var templateTransform = FindDirect(inventoryList, "InventoryItemTemplate");
            if (templateTransform == null)
            {
                var source = FindLegacyItem(window);
                Require(source, "No legacy Inventory item was available to migrate into InventoryItemTemplate.");
                var clone = UnityEngine.Object.Instantiate(source.gameObject, inventoryList, false);
                clone.name = "InventoryItemTemplate";
                templateTransform = clone.transform;
            }

            var background = EnsureComponent<Image>(templateTransform.gameObject);
            var button = EnsureComponent<Button>(templateTransform.gameObject);
            button.targetGraphic = background;
            templateTransform.gameObject.SetActive(false);
            return templateTransform.gameObject;
        }

        private static Transform FindLegacyItem(Transform window)
        {
            for (var pageIndex = 0; pageIndex < 5; pageIndex++)
            {
                var page = Find(window, "InvPage_" + pageIndex);
                if (page == null)
                {
                    continue;
                }

                var prefix = "Item_" + pageIndex + "_";
                for (var childIndex = 0; childIndex < page.childCount; childIndex++)
                {
                    var child = page.GetChild(childIndex);
                    if (child.name.StartsWith(prefix, StringComparison.Ordinal))
                    {
                        return child;
                    }
                }
            }

            return null;
        }

        private static void RemoveLegacyPageContent(Transform window)
        {
            for (var pageIndex = 0; pageIndex < 5; pageIndex++)
            {
                var page = Find(window, "InvPage_" + pageIndex);
                if (page == null)
                {
                    continue;
                }

                var itemPrefix = "Item_" + pageIndex + "_";
                for (var childIndex = page.childCount - 1; childIndex >= 0; childIndex--)
                {
                    var child = page.GetChild(childIndex);
                    var legacyLabel = string.Equals(
                            child.name,
                            "OwnedLabel_" + pageIndex,
                            StringComparison.Ordinal) ||
                        string.Equals(
                            child.name,
                            "UnownedLabel_" + pageIndex,
                            StringComparison.Ordinal);
                    if (legacyLabel || child.name.StartsWith(itemPrefix, StringComparison.Ordinal))
                    {
                        UnityEngine.Object.DestroyImmediate(child.gameObject);
                    }
                }
            }
        }

        private static bool HasCanonicalHierarchy(Transform window)
        {
            if (window == null)
            {
                return false;
            }

            var inventoryList = Find(window, "InventoryList");
            var template = inventoryList != null
                ? FindDirect(inventoryList, "InventoryItemTemplate")
                : null;
            if (template == null)
            {
                return false;
            }

            for (var pageIndex = 0; pageIndex < 5; pageIndex++)
            {
                var page = Find(window, "InvPage_" + pageIndex);
                if (page == null || CountDirect(page, "InventoryScroll") != 1)
                {
                    return false;
                }

                var scroll = FindDirect(page, "InventoryScroll");
                var viewport = scroll != null ? FindDirect(scroll, "Viewport") : null;
                var content = viewport != null ? FindDirect(viewport, "Content") : null;
                var owned = content != null ? FindDirect(content, "OwnedGroup") : null;
                var unowned = content != null ? FindDirect(content, "UnownedGroup") : null;
                if (owned == null || unowned == null ||
                    FindDirect(owned, "Items") == null ||
                    FindDirect(unowned, "Items") == null)
                {
                    return false;
                }

                var itemPrefix = "Item_" + pageIndex + "_";
                for (var childIndex = 0; childIndex < page.childCount; childIndex++)
                {
                    var childName = page.GetChild(childIndex).name;
                    if (childName.StartsWith(itemPrefix, StringComparison.Ordinal) ||
                        string.Equals(childName, "OwnedLabel_" + pageIndex, StringComparison.Ordinal) ||
                        string.Equals(childName, "UnownedLabel_" + pageIndex, StringComparison.Ordinal))
                    {
                        return false;
                    }
                }
            }

            return true;
        }

        private static void EnsureInventoryPageLayout(RectTransform page)
        {
            RemoveDuplicateDirectChildren(page, "InventoryScroll");
            var scroll = EnsureChild(page, "InventoryScroll");
            Stretch(scroll, new Vector2(18f, 14f), new Vector2(-18f, -14f));
            var scrollRect = EnsureComponent<ScrollRect>(scroll.gameObject);

            var viewport = EnsureChild(scroll, "Viewport");
            Stretch(viewport, Vector2.zero, new Vector2(-28f, 0f));
            var viewportImage = EnsureComponent<Image>(viewport.gameObject);
            viewportImage.color = Color.clear;
            viewportImage.raycastTarget = true;
            EnsureComponent<RectMask2D>(viewport.gameObject);

            var content = EnsureChild(viewport, "Content");
            content.anchorMin = new Vector2(0f, 1f);
            content.anchorMax = new Vector2(1f, 1f);
            content.pivot = new Vector2(0.5f, 1f);
            content.anchoredPosition = Vector2.zero;
            content.sizeDelta = Vector2.zero;
            ConfigureVerticalContent(content.gameObject, 10f, new RectOffset(6, 6, 0, 18));

            EnsureInventorySection(content, "OwnedGroup", "OWNED");
            EnsureInventorySection(content, "UnownedGroup", "UNOWNED");

            var scrollbar = EnsureScrollbar(scroll);
            scrollRect.content = content;
            scrollRect.viewport = viewport;
            scrollRect.horizontal = false;
            scrollRect.vertical = true;
            scrollRect.movementType = ScrollRect.MovementType.Clamped;
            scrollRect.scrollSensitivity = 36f;
            scrollRect.verticalScrollbar = scrollbar;
            scrollRect.verticalScrollbarVisibility = ScrollRect.ScrollbarVisibility.Permanent;
            scrollRect.verticalScrollbarSpacing = -4f;
        }

        private static void EnsureInventorySection(
            RectTransform content,
            string objectName,
            string label)
        {
            var section = EnsureChild(content, objectName);
            ConfigureVerticalContent(section.gameObject, 4f, new RectOffset());
            EnsureComponent<LayoutElement>(section.gameObject).minHeight = 70f;

            var header = EnsureChild(section, "Header");
            EnsureComponent<LayoutElement>(header.gameObject).preferredHeight = 54f;
            var headerText = EnsureComponent<TextMeshProUGUI>(header.gameObject);
            headerText.font = TMP_Settings.defaultFontAsset;
            headerText.text = "────────  " + label + "  ────────";
            headerText.fontSize = 30f;
            headerText.fontStyle = FontStyles.Bold;
            headerText.alignment = TextAlignmentOptions.Center;
            headerText.color = Color.white;
            headerText.raycastTarget = false;
            if (headerText.fontSharedMaterial != null)
            {
                headerText.outlineColor = new Color32(5, 20, 51, 242);
                headerText.outlineWidth = 0.18f;
            }

            var items = EnsureChild(section, "Items");
            var grid = EnsureComponent<GridLayoutGroup>(items.gameObject);
            grid.padding = new RectOffset(10, 10, 4, 8);
            grid.cellSize = new Vector2(159f, 201f);
            grid.spacing = new Vector2(18f, 16f);
            grid.startCorner = GridLayoutGroup.Corner.UpperLeft;
            grid.startAxis = GridLayoutGroup.Axis.Horizontal;
            grid.childAlignment = TextAnchor.UpperLeft;
            grid.constraint = GridLayoutGroup.Constraint.FixedColumnCount;
            grid.constraintCount = 5;
            var fitter = EnsureComponent<ContentSizeFitter>(items.gameObject);
            fitter.horizontalFit = ContentSizeFitter.FitMode.Unconstrained;
            fitter.verticalFit = ContentSizeFitter.FitMode.PreferredSize;
            EnsureComponent<LayoutElement>(items.gameObject).minHeight = 12f;
        }

        private static void ConfigureVerticalContent(
            GameObject target,
            float spacing,
            RectOffset padding)
        {
            var layout = EnsureComponent<VerticalLayoutGroup>(target);
            layout.padding = padding;
            layout.spacing = spacing;
            layout.childAlignment = TextAnchor.UpperCenter;
            layout.childControlWidth = true;
            layout.childControlHeight = true;
            layout.childForceExpandWidth = true;
            layout.childForceExpandHeight = false;
            var fitter = EnsureComponent<ContentSizeFitter>(target);
            fitter.horizontalFit = ContentSizeFitter.FitMode.Unconstrained;
            fitter.verticalFit = ContentSizeFitter.FitMode.PreferredSize;
        }

        private static Scrollbar EnsureScrollbar(RectTransform scroll)
        {
            var track = EnsureChild(scroll, "Scrollbar");
            track.anchorMin = new Vector2(1f, 0f);
            track.anchorMax = new Vector2(1f, 1f);
            track.pivot = new Vector2(1f, 0.5f);
            track.anchoredPosition = new Vector2(-8f, 0f);
            track.sizeDelta = new Vector2(14f, -24f);
            var trackImage = EnsureComponent<Image>(track.gameObject);
            trackImage.sprite = Sprite("Scrollbar_Track.png");
            trackImage.type = Image.Type.Sliced;
            trackImage.color = Color.white;

            var handle = EnsureChild(track, "Handle");
            handle.anchorMin = Vector2.zero;
            handle.anchorMax = Vector2.one;
            handle.offsetMin = new Vector2(-2f, 0f);
            handle.offsetMax = new Vector2(2f, 0f);
            var handleImage = EnsureComponent<Image>(handle.gameObject);
            handleImage.sprite = Sprite("Scrollbar_Thumb.png");
            handleImage.type = Image.Type.Sliced;
            handleImage.color = Color.white;

            var scrollbar = EnsureComponent<Scrollbar>(track.gameObject);
            scrollbar.handleRect = handle;
            scrollbar.targetGraphic = handleImage;
            scrollbar.direction = Scrollbar.Direction.BottomToTop;
            scrollbar.numberOfSteps = 0;
            return scrollbar;
        }

        private static void ApplyViewReferences(
            GameObject prefabRoot,
            GameObject itemTemplate)
        {
            MonoBehaviour view = null;
            var behaviours = prefabRoot.GetComponentsInChildren<MonoBehaviour>(true);
            for (var i = 0; i < behaviours.Length; i++)
            {
                if (behaviours[i] == null)
                {
                    continue;
                }

                var candidate = new SerializedObject(behaviours[i]);
                if (candidate.FindProperty("_rarityCardSprites") == null)
                {
                    continue;
                }

                view = behaviours[i];
                break;
            }

            if (view == null)
            {
                return;
            }

            var serialized = new SerializedObject(view);
            serialized.FindProperty("_activeTabSprite").objectReferenceValue = Sprite("Tab_Selected_BG.png");
            serialized.FindProperty("_inactiveTabSprite").objectReferenceValue = null;
            serialized.FindProperty("_ownedCardSprite").objectReferenceValue = Sprite("ItemCard_Common.png");
            serialized.FindProperty("_lockedCardSprite").objectReferenceValue = Sprite("ItemCard_Common.png");
            serialized.FindProperty("_detailRowSprite").objectReferenceValue = Sprite("DetailStat_Row_BG.png");
            var itemTemplateProperty = serialized.FindProperty("_itemTemplate");
            if (itemTemplateProperty == null)
            {
                throw new InvalidOperationException("InventoryView._itemTemplate was not found.");
            }

            itemTemplateProperty.objectReferenceValue = itemTemplate;
            serialized.FindProperty("_acquisitionIconSprite").objectReferenceValue =
                AssetDatabase.LoadAssetAtPath<Sprite>(PawCoinIcon);

            SetSpriteArray(serialized.FindProperty("_rarityCardSprites"), new[]
            {
                Sprite("ItemCard_Common.png"),
                Sprite("ItemCard_Uncommon.png"),
                Sprite("ItemCard_Rare.png"),
                Sprite("ItemCard_Epic.png"),
                Sprite("ItemCard_Legendary.png")
            });
            SetSpriteArray(serialized.FindProperty("_rarityBadgeSprites"), new[]
            {
                Sprite("RarityBadge_Common.png"),
                Sprite("RarityBadge_Uncommon.png"),
                Sprite("RarityBadge_Rare.png"),
                Sprite("RarityBadge_Epic.png"),
                Sprite("RarityBadge_Legendary.png")
            });

            serialized.ApplyModifiedPropertiesWithoutUndo();
            EditorUtility.SetDirty(view);
        }

        private static void SetSpriteArray(SerializedProperty property, IReadOnlyList<Sprite> sprites)
        {
            if (property == null)
            {
                throw new InvalidOperationException("Expected InventoryView sprite array was not found.");
            }

            property.arraySize = sprites.Count;
            for (var i = 0; i < sprites.Count; i++)
            {
                property.GetArrayElementAtIndex(i).objectReferenceValue = sprites[i];
            }
        }

        private static void SetImage(Transform root, string objectName, Sprite sprite, Image.Type type)
        {
            var target = Find(root, objectName);
            if (target == null || !target.TryGetComponent<Image>(out var image))
            {
                throw new InvalidOperationException($"Image {objectName} was not found under {root.name}.");
            }

            image.sprite = sprite;
            image.type = type;
            image.color = Color.white;
            image.preserveAspect = false;
            EditorUtility.SetDirty(image);
        }

        private static bool SetOptionalImage(
            Transform root,
            string objectName,
            Sprite sprite,
            Image.Type type)
        {
            var target = Find(root, objectName);
            if (target == null || !target.TryGetComponent<Image>(out var image))
            {
                return false;
            }

            image.sprite = sprite;
            image.type = type;
            image.color = Color.white;
            image.preserveAspect = false;
            EditorUtility.SetDirty(image);
            return true;
        }

        private static Image EnsureBackingImage(
            Transform parent,
            RectTransform foreground,
            string objectName,
            Vector2 size,
            Vector2 offset,
            Sprite sprite)
        {
            var existing = FindDirect(parent, objectName);
            var image = existing != null ? existing.GetComponent<Image>() : null;
            RectTransform rect;
            if (image == null)
            {
                var backgroundObject = new GameObject(
                    objectName,
                    typeof(RectTransform),
                    typeof(CanvasRenderer),
                    typeof(Image));
                rect = (RectTransform)backgroundObject.transform;
                rect.SetParent(parent, false);
                image = backgroundObject.GetComponent<Image>();
            }
            else
            {
                rect = image.rectTransform;
            }

            rect.anchorMin = foreground.anchorMin;
            rect.anchorMax = foreground.anchorMax;
            rect.pivot = foreground.pivot;
            rect.anchoredPosition = foreground.anchoredPosition + offset;
            rect.sizeDelta = size;
            rect.SetSiblingIndex(foreground.GetSiblingIndex());
            foreground.SetSiblingIndex(rect.GetSiblingIndex() + 1);
            image.sprite = sprite;
            image.type = Image.Type.Sliced;
            image.color = Color.white;
            image.raycastTarget = false;
            return image;
        }

        private static void EnsureDetailRowText(
            RectTransform row,
            RectTransform styleSource,
            string objectName,
            bool isLabel)
        {
            var rect = EnsureChild(row, objectName);
            rect.anchorMin = new Vector2(isLabel ? 0f : 0.42f, 0f);
            rect.anchorMax = new Vector2(isLabel ? 0.58f : 1f, 1f);
            rect.offsetMin = new Vector2(isLabel ? 14f : 4f, 2f);
            rect.offsetMax = new Vector2(isLabel ? -4f : -14f, -2f);

            var text = EnsureComponent<TextMeshProUGUI>(rect.gameObject);
            var sourceText = styleSource.GetComponent<TMP_Text>();
            text.font = sourceText != null ? sourceText.font : TMP_Settings.defaultFontAsset;
            if (sourceText != null && sourceText.fontSharedMaterial != null)
            {
                text.fontSharedMaterial = sourceText.fontSharedMaterial;
            }

            text.fontSize = 23f;
            text.enableAutoSizing = true;
            text.fontSizeMin = 14f;
            text.fontSizeMax = 23f;
            text.fontStyle = FontStyles.Bold;
            text.alignment = isLabel
                ? TextAlignmentOptions.MidlineLeft
                : TextAlignmentOptions.MidlineRight;
            text.color = Color.white;
            text.raycastTarget = false;
            text.textWrappingMode = TextWrappingModes.NoWrap;
            text.overflowMode = TextOverflowModes.Ellipsis;
            if (text.fontSharedMaterial != null)
            {
                text.outlineColor = new Color32(5, 20, 51, 230);
                text.outlineWidth = 0.12f;
            }
        }

        private static void ConfigureDetailContent(
            RectTransform content,
            RectTransform typeRow,
            RectTransform sourceRow,
            RectTransform description)
        {
            content.anchorMin = new Vector2(0f, 0.5f);
            content.anchorMax = new Vector2(1f, 0.5f);
            content.pivot = new Vector2(0.5f, 1f);
            content.anchoredPosition = new Vector2(0f, -15f);
            content.sizeDelta = new Vector2(-65f, 210f);

            var layout = EnsureComponent<VerticalLayoutGroup>(content.gameObject);
            layout.childAlignment = TextAnchor.UpperCenter;
            layout.spacing = 5f;
            layout.childControlWidth = true;
            layout.childControlHeight = true;
            layout.childForceExpandWidth = true;
            layout.childForceExpandHeight = false;

            var fitter = content.GetComponent<ContentSizeFitter>();
            if (fitter != null)
            {
                fitter.horizontalFit = ContentSizeFitter.FitMode.Unconstrained;
                fitter.verticalFit = ContentSizeFitter.FitMode.Unconstrained;
            }

            ConfigureDetailLayoutElement(typeRow.gameObject, 42f, 42f, 0f);
            ConfigureDetailLayoutElement(sourceRow.gameObject, 42f, 42f, 0f);
            ConfigureDetailLayoutElement(description.gameObject, 210f, 210f, 0f);
            typeRow.SetSiblingIndex(0);
            sourceRow.SetSiblingIndex(1);
            description.SetSiblingIndex(2);
        }

        private static void ConfigureDetailLayoutElement(
            GameObject target,
            float minHeight,
            float preferredHeight,
            float flexibleHeight)
        {
            var element = EnsureComponent<LayoutElement>(target);
            element.minHeight = minHeight;
            element.preferredHeight = preferredHeight;
            element.flexibleHeight = flexibleHeight;
        }

        private static RectTransform EnsureChild(Transform parent, string objectName)
        {
            var existing = FindDirect(parent, objectName) as RectTransform;
            if (existing != null)
            {
                return existing;
            }

            var child = new GameObject(objectName, typeof(RectTransform));
            var rect = (RectTransform)child.transform;
            rect.SetParent(parent, false);
            return rect;
        }

        private static void RemoveDuplicateDirectChildren(Transform parent, string objectName)
        {
            var found = false;
            for (var i = parent.childCount - 1; i >= 0; i--)
            {
                var child = parent.GetChild(i);
                if (!string.Equals(child.name, objectName, StringComparison.Ordinal))
                {
                    continue;
                }

                if (!found)
                {
                    found = true;
                    continue;
                }

                UnityEngine.Object.DestroyImmediate(child.gameObject);
            }
        }

        private static T EnsureComponent<T>(GameObject target) where T : Component
        {
            var component = target.GetComponent<T>();
            return component != null ? component : target.AddComponent<T>();
        }

        private static void Stretch(RectTransform rect, Vector2 offsetMin, Vector2 offsetMax)
        {
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.offsetMin = offsetMin;
            rect.offsetMax = offsetMax;
            rect.pivot = new Vector2(0.5f, 0.5f);
        }

        private static Sprite Sprite(string fileName)
        {
            var path = $"{AssetRoot}/{fileName}";
            var sprite = AssetDatabase.LoadAssetAtPath<Sprite>(path);
            return sprite != null
                ? sprite
                : throw new FileNotFoundException($"Sprite was not imported: {path}", path);
        }

        private static Transform Find(Transform root, string objectName)
        {
            if (string.Equals(root.name, objectName, StringComparison.Ordinal))
            {
                return root;
            }

            for (var i = 0; i < root.childCount; i++)
            {
                var result = Find(root.GetChild(i), objectName);
                if (result != null)
                {
                    return result;
                }
            }

            return null;
        }

        private static Transform FindDirect(Transform parent, string objectName)
        {
            for (var i = 0; i < parent.childCount; i++)
            {
                if (string.Equals(parent.GetChild(i).name, objectName, StringComparison.Ordinal))
                {
                    return parent.GetChild(i);
                }
            }

            return null;
        }

        private static int CountDirect(Transform parent, string objectName)
        {
            var count = 0;
            for (var i = 0; i < parent.childCount; i++)
            {
                if (string.Equals(parent.GetChild(i).name, objectName, StringComparison.Ordinal))
                {
                    count++;
                }
            }

            return count;
        }

    }
}
