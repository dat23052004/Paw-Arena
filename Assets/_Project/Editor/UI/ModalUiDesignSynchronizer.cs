using System;
using System.IO;
using TMPro;
using UnityEditor;
using UnityEngine;
using UnityEngine.UI;

namespace PawArena.Editor.UI
{
    /// <summary>
    /// Uses the approved Inventory modal as the visual and vertical-layout
    /// reference for the Shop modal in PawArenaCanvas.
    /// </summary>
    public static class ModalUiDesignSynchronizer
    {
        private const string CanvasPrefab =
            "Assets/_Project/Prefabs/UI/PawArenaUI/PawArenaCanvas.prefab";
        private const string PendingFileName = "PawArenaModalUiSync.pending";
        private const string ResultFileName = "PawArenaModalUiSync.result";

        [InitializeOnLoadMethod]
        private static void QueuePendingSynchronization()
        {
            if (File.Exists(GetLibraryPath(PendingFileName)))
            {
                EditorApplication.delayCall += RunPendingSynchronization;
            }
        }

        [MenuItem("Paw Arena/UI/Synchronize Shop With Inventory Style")]
        public static void ApplyFromMenu() => ApplyToCanvasPrefab();

        /// <summary>
        /// Updates only PawArenaCanvas and does not open or save any scene.
        /// </summary>
        public static void ApplyToCanvasPrefab()
        {
            var prefabRoot = PrefabUtility.LoadPrefabContents(CanvasPrefab);
            try
            {
                var modalLayer = Require(prefabRoot.transform, "ModalLayer");
                var inventory = Require(prefabRoot.transform, "Window_Inventory");
                var shop = Require(prefabRoot.transform, "Window_Shop");

                NormalizeShopParent(shop, modalLayer);
                SynchronizeWindowHeight(inventory, shop);

                var inventoryHeader = Require(inventory, "InventoryHeaderPanel");
                var shopHeader = EnsureShopHeader(shop);
                SynchronizeHeader(
                    inventoryHeader,
                    shopHeader,
                    inventory,
                    shop);
                SynchronizeContent(inventory, shop);
                SynchronizeAdditionalModalTitles(
                    prefabRoot.transform,
                    inventory);

                ValidateHierarchy(modalLayer, inventory, shop, shopHeader);
                ValidateAdditionalModalTitles(
                    prefabRoot.transform,
                    inventory);
                PrefabUtility.SaveAsPrefabAsset(prefabRoot, CanvasPrefab);
            }
            finally
            {
                PrefabUtility.UnloadPrefabContents(prefabRoot);
            }

            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
            ValidateSavedPrefab();
            Debug.Log(
                "Shop and modal titles synchronized with Inventory header, " +
                "tab, close-button, frame, and vertical layout metrics.");
        }

        private static void RunPendingSynchronization()
        {
            if (EditorApplication.isCompiling ||
                EditorApplication.isUpdating ||
                EditorApplication.isPlayingOrWillChangePlaymode)
            {
                EditorApplication.delayCall += RunPendingSynchronization;
                return;
            }

            var markerPath = GetLibraryPath(PendingFileName);
            if (!File.Exists(markerPath))
            {
                return;
            }

            var resultPath = GetLibraryPath(ResultFileName);
            try
            {
                ApplyToCanvasPrefab();
                File.WriteAllText(
                    resultPath,
                    "SUCCESS\n" + DateTimeOffset.UtcNow.ToString("O"));
            }
            catch (Exception exception)
            {
                Debug.LogException(exception);
                File.WriteAllText(resultPath, "FAILED\n" + exception);
            }
            finally
            {
                File.Delete(markerPath);
            }
        }

        private static void NormalizeShopParent(
            Transform shop,
            Transform modalLayer)
        {
            if (shop.parent != modalLayer)
            {
                shop.SetParent(modalLayer, false);
            }

            shop.localScale = Vector3.one;
        }

        private static void SynchronizeWindowHeight(
            Transform inventory,
            Transform shop)
        {
            var inventoryRect = RequireRect(inventory);
            var shopRect = RequireRect(shop);
            shopRect.sizeDelta = new Vector2(
                shopRect.sizeDelta.x,
                inventoryRect.sizeDelta.y);
            shopRect.anchoredPosition = new Vector2(
                shopRect.anchoredPosition.x,
                inventoryRect.anchoredPosition.y);
        }

        private static Transform EnsureShopHeader(Transform shop)
        {
            var header = FindDirect(shop, "ShopHeaderPanel");
            if (header == null)
            {
                var headerObject = new GameObject(
                    "ShopHeaderPanel",
                    typeof(RectTransform));
                headerObject.transform.SetParent(shop, false);
                header = headerObject.transform;
            }

            SetStretch(RequireRect(header));
            header.SetAsLastSibling();
            return header;
        }

        private static void SynchronizeHeader(
            Transform inventoryHeader,
            Transform shopHeader,
            Transform inventory,
            Transform shop)
        {
            var inventoryTitle = Require(inventoryHeader, "Title_Inventory");
            var shopTitle = Require(shop, "Title_Shop");
            var inventoryTabs = Require(inventoryHeader, "InventoryTabBar");
            var shopTabs = Require(shop, "ShopTabNavigation");
            var inventoryClose = Require(inventoryHeader, "Close_Inventory");
            var shopClose = Require(shop, "Close_Shop");

            ReparentToHeader(shopTitle, shopHeader);
            ReparentToHeader(shopTabs, shopHeader);
            ReparentToHeader(shopClose, shopHeader);

            SynchronizeTitle(inventoryTitle, shopTitle);
            SynchronizeTabBar(inventoryTabs, shopTabs);
            SynchronizeCloseButton(inventoryClose, shopClose);
        }

        private static void SynchronizeTitle(
            Transform inventoryTitle,
            Transform shopTitle)
        {
            var sourceRect = RequireRect(inventoryTitle);
            var targetRect = RequireRect(shopTitle);
            var sourceLeft = sourceRect.anchoredPosition.x -
                             sourceRect.sizeDelta.x * sourceRect.pivot.x;

            targetRect.anchorMin = sourceRect.anchorMin;
            targetRect.anchorMax = sourceRect.anchorMax;
            targetRect.pivot = sourceRect.pivot;
            targetRect.anchoredPosition = new Vector2(
                sourceLeft + targetRect.sizeDelta.x * targetRect.pivot.x,
                sourceRect.anchoredPosition.y);
            targetRect.sizeDelta = new Vector2(
                targetRect.sizeDelta.x,
                sourceRect.sizeDelta.y);
            targetRect.localScale = Vector3.one;

            CopyTextStyle(
                RequireComponent<TMP_Text>(inventoryTitle),
                RequireComponent<TMP_Text>(shopTitle));
        }

        private static void SynchronizeAdditionalModalTitles(
            Transform prefabRoot,
            Transform inventory)
        {
            var inventoryTitle = Require(inventory, "Title_Inventory");
            SynchronizeTitle(
                inventoryTitle,
                Require(prefabRoot, "Title_Settings"));
            SynchronizeTitle(
                inventoryTitle,
                Require(prefabRoot, "Title_Stats"));
            SynchronizeTitle(
                inventoryTitle,
                Require(prefabRoot, "Title_Updates"));
            SynchronizeTitle(
                inventoryTitle,
                Require(prefabRoot, "Title_Rewards"));
        }

        private static void SynchronizeTabBar(
            Transform inventoryTabs,
            Transform shopTabs)
        {
            var sourceRect = RequireRect(inventoryTabs);
            var targetRect = RequireRect(shopTabs);
            targetRect.anchorMin = sourceRect.anchorMin;
            targetRect.anchorMax = sourceRect.anchorMax;
            targetRect.pivot = sourceRect.pivot;
            targetRect.anchoredPosition = new Vector2(
                targetRect.anchoredPosition.x,
                sourceRect.anchoredPosition.y);
            targetRect.sizeDelta = new Vector2(
                targetRect.sizeDelta.x,
                sourceRect.sizeDelta.y);
            targetRect.localScale = Vector3.one;

            CopyImageStyle(
                RequireComponent<Image>(inventoryTabs),
                RequireComponent<Image>(shopTabs));

            var sourceTab = Require(inventoryTabs, "InvTab_0");
            var sourceBackground = Require(sourceTab, "TabBackground_0");
            var sourceLabel = Require(sourceTab, "InvTabLabel_0");
            SynchronizeShopTab(
                Require(shopTabs, "ShopTab_Eggs"),
                "TabBackground_Eggs",
                "ShopTab_EggsLabel",
                sourceTab,
                sourceBackground,
                sourceLabel);
            SynchronizeShopTab(
                Require(shopTabs, "ShopTab_Bundles"),
                "TabBackground_Bundles",
                "ShopTab_BundlesLabel",
                sourceTab,
                sourceBackground,
                sourceLabel);
            SynchronizeShopTab(
                Require(shopTabs, "ShopTab_Coins"),
                "TabBackground_Coins",
                "ShopTab_CoinsLabel",
                sourceTab,
                sourceBackground,
                sourceLabel);
        }

        private static void SynchronizeShopTab(
            Transform targetTab,
            string backgroundName,
            string labelName,
            Transform sourceTab,
            Transform sourceBackground,
            Transform sourceLabel)
        {
            var sourceTabRect = RequireRect(sourceTab);
            var targetTabRect = RequireRect(targetTab);
            targetTabRect.sizeDelta = new Vector2(
                targetTabRect.sizeDelta.x,
                sourceTabRect.sizeDelta.y);
            targetTabRect.anchoredPosition = new Vector2(
                targetTabRect.anchoredPosition.x,
                sourceTabRect.anchoredPosition.y);

            var targetBackground = Require(targetTab, backgroundName);
            CopyImageStyle(
                RequireComponent<Image>(sourceBackground),
                RequireComponent<Image>(targetBackground));

            var targetLabel = Require(targetTab, labelName);
            var sourceLabelRect = RequireRect(sourceLabel);
            var targetLabelRect = RequireRect(targetLabel);
            targetLabelRect.anchorMin = new Vector2(0f, 0.5f);
            targetLabelRect.anchorMax = new Vector2(1f, 0.5f);
            targetLabelRect.pivot = sourceLabelRect.pivot;
            targetLabelRect.anchoredPosition = Vector2.zero;
            targetLabelRect.sizeDelta = new Vector2(
                -11f,
                sourceLabelRect.sizeDelta.y);
            CopyTextStyle(
                RequireComponent<TMP_Text>(sourceLabel),
                RequireComponent<TMP_Text>(targetLabel));
        }

        private static void SynchronizeCloseButton(
            Transform inventoryClose,
            Transform shopClose)
        {
            CopyRect(RequireRect(inventoryClose), RequireRect(shopClose));
            CopyImageStyle(
                RequireComponent<Image>(inventoryClose),
                RequireComponent<Image>(shopClose));

            var sourceButton = RequireComponent<Button>(inventoryClose);
            var targetButton = RequireComponent<Button>(shopClose);
            targetButton.transition = sourceButton.transition;
            targetButton.colors = sourceButton.colors;
            targetButton.spriteState = sourceButton.spriteState;
            targetButton.navigation = sourceButton.navigation;

            var inventoryIcon = Require(inventoryClose, "Close_InventoryIcon");
            var shopIcon = Require(shopClose, "Close_ShopIcon");
            CopyRect(RequireRect(inventoryIcon), RequireRect(shopIcon));
            CopyImageStyle(
                RequireComponent<Image>(inventoryIcon),
                RequireComponent<Image>(shopIcon));
        }

        private static void SynchronizeContent(
            Transform inventory,
            Transform shop)
        {
            var inventoryPanel = Require(inventory, "InventoryContentPanel");
            var shopPanel = Require(shop, "ShopPanel");
            var sourceRect = RequireRect(inventoryPanel);
            var targetRect = RequireRect(shopPanel);
            var previousPanelHeight = targetRect.sizeDelta.y;

            targetRect.anchorMin = sourceRect.anchorMin;
            targetRect.anchorMax = sourceRect.anchorMax;
            targetRect.pivot = sourceRect.pivot;
            targetRect.anchoredPosition = new Vector2(
                targetRect.anchoredPosition.x,
                sourceRect.anchoredPosition.y);
            targetRect.sizeDelta = new Vector2(
                targetRect.sizeDelta.x,
                sourceRect.sizeDelta.y);
            targetRect.localScale = Vector3.one;
            CopyImageStyle(
                RequireComponent<Image>(inventoryPanel),
                RequireComponent<Image>(shopPanel));

            var scrollView = Require(shopPanel, "ShopScrollView");
            var scrollRect = RequireRect(scrollView);
            var verticalPadding = previousPanelHeight - scrollRect.sizeDelta.y;
            scrollRect.sizeDelta = new Vector2(
                scrollRect.sizeDelta.x,
                targetRect.sizeDelta.y - verticalPadding);
        }

        private static void CopyTextStyle(TMP_Text source, TMP_Text target)
        {
            var retainedText = target.text;
            target.font = source.font;
            target.fontSharedMaterial = source.fontSharedMaterial;
            target.color = source.color;
            target.fontSize = source.fontSize;
            target.fontStyle = source.fontStyle;
            target.enableAutoSizing = source.enableAutoSizing;
            target.fontSizeMin = source.fontSizeMin;
            target.fontSizeMax = source.fontSizeMax;
            target.alignment = source.alignment;
            target.characterSpacing = source.characterSpacing;
            target.wordSpacing = source.wordSpacing;
            target.lineSpacing = source.lineSpacing;
            target.paragraphSpacing = source.paragraphSpacing;
            target.textWrappingMode = source.textWrappingMode;
            target.overflowMode = source.overflowMode;
            target.text = retainedText;
        }

        private static void CopyImageStyle(Image source, Image target)
        {
            target.sprite = source.sprite;
            target.overrideSprite = source.overrideSprite;
            target.color = source.color;
            target.type = source.type;
            target.preserveAspect = source.preserveAspect;
            target.fillCenter = source.fillCenter;
            target.fillMethod = source.fillMethod;
            target.fillOrigin = source.fillOrigin;
            target.fillClockwise = source.fillClockwise;
            target.fillAmount = source.fillAmount;
            target.pixelsPerUnitMultiplier = source.pixelsPerUnitMultiplier;
        }

        private static void ReparentToHeader(
            Transform child,
            Transform header)
        {
            if (child.parent != header)
            {
                child.SetParent(header, false);
            }
        }

        private static void ValidateHierarchy(
            Transform modalLayer,
            Transform inventory,
            Transform shop,
            Transform shopHeader)
        {
            if (shop.parent != modalLayer)
            {
                throw new InvalidOperationException(
                    "Window_Shop must be a direct child of ModalLayer.");
            }

            var inventoryRect = RequireRect(inventory);
            var shopRect = RequireRect(shop);
            if (!Mathf.Approximately(
                    inventoryRect.sizeDelta.y,
                    shopRect.sizeDelta.y))
            {
                throw new InvalidOperationException(
                    "Inventory and Shop window heights must match.");
            }

            var inventoryTitle = Require(inventory, "Title_Inventory");
            var shopTitle = Require(shopHeader, "Title_Shop");
            ValidateTitleMatch(inventoryTitle, shopTitle);

            var inventoryTabs = Require(inventory, "InventoryTabBar");
            var shopTabs = Require(shopHeader, "ShopTabNavigation");
            ValidateSameVerticalMetrics(
                RequireRect(inventoryTabs),
                RequireRect(shopTabs),
                "Tab bar");

            var inventoryPanel = Require(inventory, "InventoryContentPanel");
            var shopPanel = Require(shop, "ShopPanel");
            ValidateSameVerticalMetrics(
                RequireRect(inventoryPanel),
                RequireRect(shopPanel),
                "Content panel");
        }

        private static void ValidateAdditionalModalTitles(
            Transform prefabRoot,
            Transform inventory)
        {
            var inventoryTitle = Require(inventory, "Title_Inventory");
            ValidateTitleMatch(
                inventoryTitle,
                Require(prefabRoot, "Title_Settings"));
            ValidateTitleMatch(
                inventoryTitle,
                Require(prefabRoot, "Title_Stats"));
            ValidateTitleMatch(
                inventoryTitle,
                Require(prefabRoot, "Title_Updates"));
            ValidateTitleMatch(
                inventoryTitle,
                Require(prefabRoot, "Title_Rewards"));
        }

        private static void ValidateTitleMatch(
            Transform source,
            Transform target)
        {
            var sourceRect = RequireRect(source);
            var targetRect = RequireRect(target);
            ValidateSameVerticalMetrics(sourceRect, targetRect, target.name);

            var sourceLeft = sourceRect.anchoredPosition.x -
                             sourceRect.sizeDelta.x * sourceRect.pivot.x;
            var targetLeft = targetRect.anchoredPosition.x -
                             targetRect.sizeDelta.x * targetRect.pivot.x;
            if (!Mathf.Approximately(sourceLeft, targetLeft))
            {
                throw new InvalidOperationException(
                    target.name + " left edge is not synchronized.");
            }

            var sourceText = RequireComponent<TMP_Text>(source);
            var targetText = RequireComponent<TMP_Text>(target);
            if (!Mathf.Approximately(sourceText.fontSize, targetText.fontSize) ||
                sourceText.fontStyle != targetText.fontStyle ||
                sourceText.enableAutoSizing != targetText.enableAutoSizing)
            {
                throw new InvalidOperationException(
                    target.name + " typography is not synchronized.");
            }
        }

        private static void ValidateSameVerticalMetrics(
            RectTransform source,
            RectTransform target,
            string label)
        {
            if (!Mathf.Approximately(
                    source.anchoredPosition.y,
                    target.anchoredPosition.y) ||
                !Mathf.Approximately(
                    source.sizeDelta.y,
                    target.sizeDelta.y))
            {
                throw new InvalidOperationException(
                    label + " vertical metrics are not synchronized.");
            }
        }

        private static void ValidateSavedPrefab()
        {
            var root = PrefabUtility.LoadPrefabContents(CanvasPrefab);
            try
            {
                var modalLayer = Require(root.transform, "ModalLayer");
                var inventory = Require(root.transform, "Window_Inventory");
                var shop = Require(root.transform, "Window_Shop");
                var shopHeader = Require(shop, "ShopHeaderPanel");
                ValidateHierarchy(modalLayer, inventory, shop, shopHeader);
                ValidateAdditionalModalTitles(root.transform, inventory);
            }
            finally
            {
                PrefabUtility.UnloadPrefabContents(root);
            }
        }

        private static T RequireComponent<T>(Transform target)
            where T : Component
        {
            var component = target.GetComponent<T>();
            if (component == null)
            {
                throw new InvalidOperationException(
                    target.name + " requires " + typeof(T).Name + ".");
            }

            return component;
        }

        private static RectTransform RequireRect(Transform target)
        {
            var rect = target as RectTransform;
            if (rect == null)
            {
                throw new InvalidOperationException(
                    target.name + " requires RectTransform.");
            }

            return rect;
        }

        private static Transform Require(
            Transform root,
            string objectName)
        {
            var result = Find(root, objectName);
            if (result == null)
            {
                throw new InvalidOperationException(
                    objectName + " was not found under " + root.name + ".");
            }

            return result;
        }

        private static Transform Find(Transform root, string objectName)
        {
            if (string.Equals(root.name, objectName, StringComparison.Ordinal))
            {
                return root;
            }

            for (var index = 0; index < root.childCount; index++)
            {
                var found = Find(root.GetChild(index), objectName);
                if (found != null)
                {
                    return found;
                }
            }

            return null;
        }

        private static Transform FindDirect(
            Transform parent,
            string objectName)
        {
            for (var index = 0; index < parent.childCount; index++)
            {
                var child = parent.GetChild(index);
                if (string.Equals(
                        child.name,
                        objectName,
                        StringComparison.Ordinal))
                {
                    return child;
                }
            }

            return null;
        }

        private static void SetStretch(RectTransform rect)
        {
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.pivot = new Vector2(0.5f, 0.5f);
            rect.anchoredPosition = Vector2.zero;
            rect.sizeDelta = Vector2.zero;
            rect.localScale = Vector3.one;
        }

        private static void CopyRect(
            RectTransform source,
            RectTransform target)
        {
            target.anchorMin = source.anchorMin;
            target.anchorMax = source.anchorMax;
            target.pivot = source.pivot;
            target.anchoredPosition = source.anchoredPosition;
            target.sizeDelta = source.sizeDelta;
            target.localRotation = source.localRotation;
            target.localScale = source.localScale;
        }

        private static string GetLibraryPath(string fileName)
        {
            return Path.GetFullPath(
                Path.Combine(Application.dataPath, "..", "Library", fileName));
        }
    }
}
