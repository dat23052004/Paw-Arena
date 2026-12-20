using System;
using System.Collections.Generic;
using PawArena.Bootstrap;
using PawArena.UI.Inventory;
using PawArena.UI.Shop;
using UnityEditor;
using UnityEngine;
using UnityEngine.UI;

namespace PawArena.Editor.UI
{
    /// <summary>Audits and repairs runtime Shop, Inventory and Emote prefab wiring.</summary>
    public static class UiRegressionFixer
    {
        private const string CanvasPath =
            "Assets/_Project/Prefabs/UI/PawArenaUI/PawArenaCanvas.prefab";
        private const string ShopPrefabFolder =
            "Assets/_Project/Prefabs/UI/PawArenaUI/Shop/";
        private const string SpriteFolder =
            "Assets/_Project/Sprites/UI/Extracted/GameUI/";
        private const string LockSpritePath =
            "Assets/_Project/Sprites/UI/LiveEvents/Navigation/UI_StarPass_Lock.png";
        private const string CheckSpritePath =
            "Assets/_Project/Sprites/UI/Rewards/UI_Rewards_Check.png";
        private const string CoinSpritePath =
            "Assets/_Project/Sprites/UI/CatBattle_Lobby_UI/Currency/Remade/PawCoin_Icon.png";
        private const string ClockSpritePath =
            "Assets/_Project/Sprites/UI/LiveEvents/Navigation/UI_EventClock_Red.png";

        private static readonly string[] ProtectedHierarchyNames =
        {
            "EventSidebar",
            "EventBanner"
        };

        [MenuItem("Paw Arena/UI/Fix Shop Inventory Emote Regressions")]
        public static void FixRuntimeUiRegressions()
        {
            var root = PrefabUtility.LoadPrefabContents(CanvasPath);
            try
            {
                var protectedLayout = CaptureProtectedLayout(root.transform);
                var repairedSprites = RepairCanvas(root.transform);
                AssertProtectedLayout(root.transform, protectedLayout);
                PrefabUtility.SaveAsPrefabAsset(root, CanvasPath);

                repairedSprites += RepairPrefabSprites(ShopPrefabFolder + "PF_ShopBundleOffer.prefab");
                repairedSprites += RepairPrefabSprites(ShopPrefabFolder + "PF_ShopSpecialPack.prefab");
                repairedSprites += RepairPrefabSprites(ShopPrefabFolder + "PF_ShopCoinPack.prefab");

                AssetDatabase.SaveAssets();
                AssetDatabase.Refresh();
                ValidateSavedCanvas();
                Debug.Log(
                    "[UI Regression Fix] Shop containers, owned-emote binding and persistent " +
                    $"Inventory tabs repaired. Filled {repairedSprites} explicit presentation sprites. " +
                    "EventSidebar/EventBanner layouts were preserved.");
            }
            finally
            {
                PrefabUtility.UnloadPrefabContents(root);
            }
        }

        [MenuItem("Paw Arena/UI/Audit Missing Runtime UI Sprites")]
        public static void AuditMissingSprites()
        {
            var root = PrefabUtility.LoadPrefabContents(CanvasPath);
            try
            {
                AuditWindow(root.transform, "Window_Shop");
                AuditWindow(root.transform, "Window_Inventory");
                AuditWindow(root.transform, "Window_Emotes");
            }
            finally
            {
                PrefabUtility.UnloadPrefabContents(root);
            }
        }

        private static int RepairCanvas(Transform root)
        {
            var shopWindow = Require(root, "Window_Shop");
            var shopView = shopWindow.GetComponent<ShopScreenView>();
            if (shopView == null)
            {
                throw new InvalidOperationException("Window_Shop requires ShopScreenView.");
            }

            var bundlesSection = Require(shopWindow, "ShopBundlesSection");
            Require(shopWindow, "ShopEggsSection").gameObject.SetActive(true);
            bundlesSection.gameObject.SetActive(true);
            Require(shopWindow, "ShopCoinsSection").gameObject.SetActive(true);

            var bundleContainer = EnsureBundleContainer(bundlesSection);
            var specialContainer = EnsureSpecialPackContainer(bundlesSection);
            var shopSerialized = new SerializedObject(shopView);
            SetObjectReference(shopSerialized, "_bundleContainer", bundleContainer);
            SetObjectReference(shopSerialized, "_specialPackContainer", specialContainer);
            shopSerialized.ApplyModifiedPropertiesWithoutUndo();

            var emoteWindow = Require(root, "Window_Emotes");
            var emoteView = emoteWindow.GetComponent<EmoteWheelView>();
            if (emoteView == null)
            {
                emoteView = emoteWindow.gameObject.AddComponent<EmoteWheelView>();
            }

            var bootstrap = root.GetComponent<InventoryBootstrap>();
            if (bootstrap == null)
            {
                bootstrap = root.GetComponentInChildren<InventoryBootstrap>(true);
            }

            if (bootstrap == null)
            {
                throw new InvalidOperationException("PawArenaCanvas requires InventoryBootstrap.");
            }

            var bootstrapSerialized = new SerializedObject(bootstrap);
            SetObjectReference(bootstrapSerialized, "_emoteView", emoteView);
            bootstrapSerialized.ApplyModifiedPropertiesWithoutUndo();

            EditorUtility.SetDirty(shopView);
            EditorUtility.SetDirty(emoteView);
            EditorUtility.SetDirty(bootstrap);
            return FillExplicitMissingSprites(shopWindow) +
                   FillExplicitMissingSprites(Require(root, "Window_Inventory")) +
                   FillExplicitMissingSprites(emoteWindow);
        }

        private static RectTransform EnsureBundleContainer(Transform bundlesSection)
        {
            var container = FindDirect(bundlesSection, "ShopBundleOffersColumn");
            var created = container == null;
            GameObject containerObject;
            if (created)
            {
                containerObject = new GameObject(
                    "ShopBundleOffersColumn",
                    typeof(RectTransform),
                    typeof(VerticalLayoutGroup),
                    typeof(ContentSizeFitter));
                containerObject.layer = bundlesSection.gameObject.layer;
                containerObject.transform.SetParent(bundlesSection, false);
                container = containerObject.transform;
            }
            else
            {
                containerObject = container.gameObject;
            }

            var rect = containerObject.GetComponent<RectTransform>();
            if (!created)
            {
                return rect;
            }

            SetTopStretch(rect);
            var layout = containerObject.GetComponent<VerticalLayoutGroup>() ??
                         containerObject.AddComponent<VerticalLayoutGroup>();
            layout.padding = new RectOffset(0, 0, 0, 0);
            layout.spacing = 12f;
            layout.childAlignment = TextAnchor.UpperCenter;
            layout.childControlWidth = true;
            layout.childControlHeight = true;
            layout.childForceExpandWidth = true;
            layout.childForceExpandHeight = false;

            var fitter = containerObject.GetComponent<ContentSizeFitter>() ??
                         containerObject.AddComponent<ContentSizeFitter>();
            fitter.horizontalFit = ContentSizeFitter.FitMode.Unconstrained;
            fitter.verticalFit = ContentSizeFitter.FitMode.PreferredSize;

            var title = FindDirect(bundlesSection, "ShopBundlesSectionTitle");
            container.SetSiblingIndex(title == null ? 0 : title.GetSiblingIndex() + 1);
            return rect;
        }

        private static RectTransform EnsureSpecialPackContainer(Transform bundlesSection)
        {
            var container = FindDirect(bundlesSection, "ShopSpecialPacksRow");
            var created = container == null;
            GameObject containerObject;
            if (created)
            {
                containerObject = new GameObject(
                    "ShopSpecialPacksRow",
                    typeof(RectTransform),
                    typeof(GridLayoutGroup),
                    typeof(ContentSizeFitter));
                containerObject.layer = bundlesSection.gameObject.layer;
                containerObject.transform.SetParent(bundlesSection, false);
                container = containerObject.transform;
            }
            else
            {
                containerObject = container.gameObject;
            }

            var rect = containerObject.GetComponent<RectTransform>();
            if (!created)
            {
                return rect;
            }

            SetTopStretch(rect);
            var grid = containerObject.GetComponent<GridLayoutGroup>() ??
                       containerObject.AddComponent<GridLayoutGroup>();
            grid.padding = new RectOffset(0, 0, 0, 0);
            grid.cellSize = new Vector2(537f, 250f);
            grid.spacing = new Vector2(14f, 14f);
            grid.startCorner = GridLayoutGroup.Corner.UpperLeft;
            grid.startAxis = GridLayoutGroup.Axis.Horizontal;
            grid.childAlignment = TextAnchor.UpperCenter;
            grid.constraint = GridLayoutGroup.Constraint.FixedColumnCount;
            grid.constraintCount = 2;

            var fitter = containerObject.GetComponent<ContentSizeFitter>() ??
                         containerObject.AddComponent<ContentSizeFitter>();
            fitter.horizontalFit = ContentSizeFitter.FitMode.Unconstrained;
            fitter.verticalFit = ContentSizeFitter.FitMode.PreferredSize;
            container.SetAsLastSibling();
            return rect;
        }

        private static int RepairPrefabSprites(string prefabPath)
        {
            var root = PrefabUtility.LoadPrefabContents(prefabPath);
            try
            {
                var count = FillExplicitMissingSprites(root.transform);
                if (count > 0)
                {
                    PrefabUtility.SaveAsPrefabAsset(root, prefabPath);
                }

                return count;
            }
            finally
            {
                PrefabUtility.UnloadPrefabContents(root);
            }
        }

        private static int FillExplicitMissingSprites(Transform root)
        {
            var images = root.GetComponentsInChildren<Image>(true);
            var repaired = 0;
            for (var index = 0; index < images.Length; index++)
            {
                var image = images[index];
                if (image.sprite != null || image.color.a <= 0.01f)
                {
                    continue;
                }

                var scrollbar = image.GetComponentInParent<Scrollbar>(true);
                if ((scrollbar != null && scrollbar.handleRect == image.rectTransform) ||
                    image.name == "UpdateScrollbar")
                {
                    InventoryUiSkinInstaller.ApplyScrollbarThumb(image);
                    EditorUtility.SetDirty(image);
                    repaired++;
                    continue;
                }

                var sprite = ResolvePresentationSprite(image.name);
                if (sprite == null)
                {
                    continue;
                }

                image.sprite = sprite;
                image.preserveAspect = true;
                image.type = Image.Type.Simple;
                EditorUtility.SetDirty(image);
                repaired++;
            }

            return repaired;
        }

        private static Sprite ResolvePresentationSprite(string objectName)
        {
            if (objectName.IndexOf("Lock", StringComparison.OrdinalIgnoreCase) >= 0)
            {
                return LoadSprite(LockSpritePath);
            }

            if (objectName.IndexOf("Check", StringComparison.OrdinalIgnoreCase) >= 0)
            {
                return LoadSprite(CheckSpritePath);
            }

            if (objectName.EndsWith("ClockIcon", StringComparison.OrdinalIgnoreCase) ||
                objectName.EndsWith("CountdownIcon", StringComparison.OrdinalIgnoreCase))
            {
                return LoadSprite(ClockSpritePath);
            }

            if (objectName.EndsWith("GiftIcon", StringComparison.OrdinalIgnoreCase))
            {
                return LoadSprite(SpriteFolder + "UI_Gift_Icon.png");
            }

            if (objectName.EndsWith("PurchaseIcon", StringComparison.OrdinalIgnoreCase))
            {
                return LoadSprite(SpriteFolder + "UI_ShopCart_Icon.png");
            }

            if (objectName.EndsWith("PrimaryIcon", StringComparison.OrdinalIgnoreCase) ||
                objectName.EndsWith("BuyOneIcon", StringComparison.OrdinalIgnoreCase) ||
                objectName.EndsWith("BuyThreeIcon", StringComparison.OrdinalIgnoreCase) ||
                objectName.EndsWith("BuyTenIcon", StringComparison.OrdinalIgnoreCase))
            {
                return LoadSprite(CoinSpritePath);
            }

            return null;
        }

        private static Dictionary<string, RectLayoutSnapshot> CaptureProtectedLayout(Transform root)
        {
            var result = new Dictionary<string, RectLayoutSnapshot>(StringComparer.Ordinal);
            for (var index = 0; index < ProtectedHierarchyNames.Length; index++)
            {
                var protectedRoot = Find(root, ProtectedHierarchyNames[index]);
                if (protectedRoot == null)
                {
                    continue;
                }

                var rects = protectedRoot.GetComponentsInChildren<RectTransform>(true);
                for (var rectIndex = 0; rectIndex < rects.Length; rectIndex++)
                {
                    var rect = rects[rectIndex];
                    result.Add(GetPath(root, rect), new RectLayoutSnapshot(rect));
                }
            }

            return result;
        }

        private static void AssertProtectedLayout(
            Transform root,
            IReadOnlyDictionary<string, RectLayoutSnapshot> expected)
        {
            foreach (var pair in expected)
            {
                var target = FindByPath(root, pair.Key) as RectTransform;
                if (target == null || !pair.Value.Matches(target))
                {
                    throw new InvalidOperationException(
                        $"Protected UI layout changed unexpectedly: {pair.Key}");
                }
            }
        }

        private static void ValidateSavedCanvas()
        {
            var root = PrefabUtility.LoadPrefabContents(CanvasPath);
            try
            {
                var shopView = Require(root.transform, "Window_Shop")
                    .GetComponent<ShopScreenView>();
                var serialized = new SerializedObject(shopView);
                if (serialized.FindProperty("_bundleContainer").objectReferenceValue == null ||
                    serialized.FindProperty("_specialPackContainer").objectReferenceValue == null)
                {
                    throw new InvalidOperationException("Shop bundle containers were not persisted.");
                }

                if (Require(root.transform, "Window_Emotes").GetComponent<EmoteWheelView>() == null)
                {
                    throw new InvalidOperationException("EmoteWheelView was not persisted.");
                }
            }
            finally
            {
                PrefabUtility.UnloadPrefabContents(root);
            }
        }

        private static void AuditWindow(Transform root, string windowName)
        {
            var window = Find(root, windowName);
            if (window == null)
            {
                Debug.LogWarning($"[UI Sprite Audit] Missing {windowName}.");
                return;
            }

            var images = window.GetComponentsInChildren<Image>(true);
            var missingCount = 0;
            for (var index = 0; index < images.Length; index++)
            {
                var image = images[index];
                if (!image.enabled || image.sprite != null)
                {
                    continue;
                }

                missingCount++;
                Debug.Log(
                    $"[UI Sprite Audit] {GetPath(window, image.transform)} " +
                    $"alpha={image.color.a:0.###} raycast={image.raycastTarget}");
            }

            Debug.Log($"[UI Sprite Audit] {windowName}: {missingCount} enabled Images without sprites.");
        }

        private static void SetTopStretch(RectTransform rect)
        {
            rect.anchorMin = new Vector2(0f, 1f);
            rect.anchorMax = new Vector2(1f, 1f);
            rect.pivot = new Vector2(0.5f, 1f);
            rect.anchoredPosition = Vector2.zero;
            rect.sizeDelta = Vector2.zero;
        }

        private static void SetObjectReference(
            SerializedObject serialized,
            string propertyName,
            UnityEngine.Object value)
        {
            var property = serialized.FindProperty(propertyName);
            if (property == null)
            {
                throw new InvalidOperationException(
                    $"Serialized property '{propertyName}' was not found on {serialized.targetObject.name}.");
            }

            property.objectReferenceValue = value;
        }

        private static Sprite LoadSprite(string path) => AssetDatabase.LoadAssetAtPath<Sprite>(path);

        private static Transform Require(Transform root, string objectName) =>
            Find(root, objectName) ??
            throw new InvalidOperationException($"Required UI object '{objectName}' was not found.");

        private static Transform Find(Transform root, string objectName)
        {
            if (root == null)
            {
                return null;
            }

            if (string.Equals(root.name, objectName, StringComparison.Ordinal))
            {
                return root;
            }

            for (var index = 0; index < root.childCount; index++)
            {
                var match = Find(root.GetChild(index), objectName);
                if (match != null)
                {
                    return match;
                }
            }

            return null;
        }

        private static Transform FindDirect(Transform root, string objectName)
        {
            for (var index = 0; index < root.childCount; index++)
            {
                var child = root.GetChild(index);
                if (string.Equals(child.name, objectName, StringComparison.Ordinal))
                {
                    return child;
                }
            }

            return null;
        }

        private static Transform FindByPath(Transform root, string path)
        {
            var rootPrefix = root.name + "/";
            if (path.StartsWith(rootPrefix, StringComparison.Ordinal))
            {
                path = path.Substring(rootPrefix.Length);
            }

            return root.Find(path);
        }

        private static string GetPath(Transform root, Transform target)
        {
            var path = target.name;
            while (target != null && target != root)
            {
                target = target.parent;
                if (target != null)
                {
                    path = target.name + "/" + path;
                }
            }

            return path;
        }

        private readonly struct RectLayoutSnapshot
        {
            private readonly Vector2 _anchorMin;
            private readonly Vector2 _anchorMax;
            private readonly Vector2 _pivot;
            private readonly Vector2 _anchoredPosition;
            private readonly Vector2 _sizeDelta;
            private readonly Vector3 _localScale;
            private readonly Quaternion _localRotation;

            public RectLayoutSnapshot(RectTransform rect)
            {
                _anchorMin = rect.anchorMin;
                _anchorMax = rect.anchorMax;
                _pivot = rect.pivot;
                _anchoredPosition = rect.anchoredPosition;
                _sizeDelta = rect.sizeDelta;
                _localScale = rect.localScale;
                _localRotation = rect.localRotation;
            }

            public bool Matches(RectTransform rect) =>
                _anchorMin == rect.anchorMin &&
                _anchorMax == rect.anchorMax &&
                _pivot == rect.pivot &&
                _anchoredPosition == rect.anchoredPosition &&
                _sizeDelta == rect.sizeDelta &&
                _localScale == rect.localScale &&
                _localRotation == rect.localRotation;
        }
    }
}
