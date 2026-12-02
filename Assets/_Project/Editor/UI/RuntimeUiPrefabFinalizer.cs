using System;
using System.Collections.Generic;
using System.IO;
using PawArena.LiveEvents;
using PawArena.UI.Events;
using PawArena.UI.Inventory;
using TMPro;
using UnityEditor;
using UnityEngine;
using UnityEngine.UI;
using Object = UnityEngine.Object;

namespace PawArena.Editor.UI
{
    /// <summary>
    /// Extracts runtime-only UI templates and converts editor previews to nested prefab instances.
    /// The operation preserves every authored RectTransform and visual property.
    /// </summary>
    public static class RuntimeUiPrefabFinalizer
    {
        private const string PendingPath = "Library/RuntimeUiPrefabFinalizer.pending";
        private const string ResultPath = "Library/RuntimeUiPrefabFinalizer.result";

        private const string CanvasPath =
            "Assets/_Project/Prefabs/UI/PawArenaUI/PawArenaCanvas.prefab";

        private const string InventoryFolder =
            "Assets/_Project/Prefabs/UI/PawArenaUI/Inventory";

        private const string InventoryItemPath =
            InventoryFolder + "/PF_InventoryItemCard.prefab";

        private const string PassFolder =
            "Assets/_Project/Prefabs/UI/PawArenaUI/Pass";

        private const string EventShopOfferPath =
            PassFolder + "/PF_PassShopOffer.prefab";

        private const string InventoryPreviewPrefix = "PreviewItem_";
        private const string ShopPreviewPrefix = "PreviewShop_";
        private const int MaximumShopPreviewItems = 4;

        [InitializeOnLoadMethod]
        private static void QueuePendingRun()
        {
            if (File.Exists(PendingPath))
            {
                EditorApplication.update += RunPending;
            }
        }

        private static void RunPending()
        {
            if (EditorApplication.isCompiling ||
                EditorApplication.isUpdating ||
                EditorApplication.isPlayingOrWillChangePlaymode)
            {
                return;
            }

            EditorApplication.update -= RunPending;
            try
            {
                FinalizeRuntimePrefabs();
                File.WriteAllText(ResultPath, "SUCCESS " + DateTime.UtcNow.ToString("O"));
            }
            catch (Exception exception)
            {
                File.WriteAllText(ResultPath, exception.ToString());
                Debug.LogException(exception);
            }
            finally
            {
                File.Delete(PendingPath);
            }
        }

        [MenuItem("Paw Arena/UI/Finalize Runtime Item Prefabs")]
        public static void FinalizeRuntimePrefabs()
        {
            EnsureFolder(InventoryFolder);
            EnsureFolder(PassFolder);

            var backupFolder = ".codex_staging/runtime_ui";
            Directory.CreateDirectory(backupFolder);
            var backupPath = backupFolder + "/PawArenaCanvas.before-preview-prefabs-" +
                             DateTime.UtcNow.ToString("yyyyMMdd-HHmmss") + ".prefab";
            File.Copy(CanvasPath, backupPath, true);

            var root = PrefabUtility.LoadPrefabContents(CanvasPath);
            var convertedInventoryItems = 0;
            var shopPreviewItems = 0;
            try
            {
                Undo.RegisterFullObjectHierarchyUndo(root, "Finalize runtime UI prefabs");
                var inventoryView = root.GetComponentInChildren<InventoryView>(true);
                if (inventoryView == null)
                {
                    throw new InvalidOperationException("InventoryView is missing from PawArenaCanvas.");
                }

                var eventView = root.GetComponentInChildren<EventScreenView>(true);
                if (eventView == null)
                {
                    throw new InvalidOperationException("EventScreenView is missing from PawArenaCanvas.");
                }

                var inventoryTemplate = ExtractOrLoad(
                    root.transform,
                    "InventoryItemTemplate",
                    InventoryItemPath,
                    "PF_InventoryItemCard");
                ValidateChildren(
                    inventoryTemplate.transform,
                    "ItemIcon_0_0",
                    "ItemName_0_0",
                    "ItemLock_0_0",
                    "ItemCheck_0_0");
                AssignPrefab(inventoryView, "_itemTemplate", inventoryTemplate);
                RemoveEmbeddedTemplate(root.transform, "InventoryItemTemplate");

                var shopTemplate = ExtractOrLoad(
                    root.transform,
                    "EventShopTemplate",
                    EventShopOfferPath,
                    "PF_PassShopOffer");
                ValidateChildren(
                    shopTemplate.transform,
                    "ShopPreviewBackground",
                    "ShopIcon",
                    "ShopTitle",
                    "ShopRarity",
                    "ShopCurrencyIcon",
                    "ShopBuy",
                    "ShopBuyLabel");
                AssignPrefab(eventView, "_shopTemplate", shopTemplate);
                RemoveEmbeddedTemplate(root.transform, "EventShopTemplate");

                var protectedObjects = SnapshotProtectedObjects(root.transform);
                convertedInventoryItems = ConvertInventoryPreviews(
                    root.transform,
                    inventoryTemplate);
                shopPreviewItems = RebuildShopPreviews(
                    root.transform,
                    eventView,
                    shopTemplate);
                AssertProtectedObjectsUnchanged(protectedObjects);

                PrefabUtility.SaveAsPrefabAsset(root, CanvasPath);
            }
            finally
            {
                PrefabUtility.UnloadPrefabContents(root);
            }

            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
            Debug.Log(
                "Runtime UI prefabs finalized without changing authored sizes: " +
                InventoryItemPath + " and " + EventShopOfferPath + ". Converted " +
                convertedInventoryItems + " inventory previews and authored " +
                shopPreviewItems + " Shop previews. Backup: " + backupPath);
        }

        private static int ConvertInventoryPreviews(Transform root, GameObject itemPrefab)
        {
            var transforms = root.GetComponentsInChildren<Transform>(true);
            var candidates = new List<Transform>();
            foreach (var candidate in transforms)
            {
                if (candidate.name.StartsWith(InventoryPreviewPrefix, StringComparison.Ordinal))
                {
                    candidates.Add(candidate);
                }
            }

            var converted = 0;
            foreach (var source in candidates)
            {
                if (source == null)
                {
                    continue;
                }

                var corresponding = PrefabUtility.GetCorrespondingObjectFromSource(source.gameObject);
                if (corresponding == itemPrefab)
                {
                    continue;
                }

                var parent = source.parent;
                if (parent == null)
                {
                    throw new InvalidOperationException(source.name + " has no parent.");
                }

                var siblingIndex = source.GetSiblingIndex();
                var previewName = source.name;
                var replacement = (GameObject)PrefabUtility.InstantiatePrefab(itemPrefab, parent);
                if (replacement == null)
                {
                    throw new InvalidOperationException("Could not instantiate " + InventoryItemPath + ".");
                }

                Undo.RegisterCreatedObjectUndo(replacement, "Convert inventory preview to prefab");
                replacement.name = previewName;
                replacement.transform.SetSiblingIndex(siblingIndex);
                CopyVisualTree(source, replacement.transform);
                RecordPrefabOverrides(replacement);
                Undo.DestroyObjectImmediate(source.gameObject);
                converted++;
            }

            return converted;
        }

        private static int RebuildShopPreviews(
            Transform root,
            EventScreenView eventView,
            GameObject shopPrefab)
        {
            var shopContent = Find(root, "EventShopContent") as RectTransform;
            if (shopContent == null)
            {
                throw new InvalidOperationException("EventShopContent is missing from PawArenaCanvas.");
            }

            for (var index = shopContent.childCount - 1; index >= 0; index--)
            {
                var child = shopContent.GetChild(index);
                if (child.name.StartsWith(ShopPreviewPrefix, StringComparison.Ordinal))
                {
                    Undo.DestroyObjectImmediate(child.gameObject);
                }
            }

            var definition = AssetDatabase.LoadAssetAtPath<LiveEventDefinition>(
                "Assets/_Project/ScriptableObjects/LiveEvents/HalloweenEvent.asset");
            if (definition == null)
            {
                throw new InvalidOperationException("HalloweenEvent.asset is missing.");
            }

            var offers = GetShopPreviewOffers(definition);
            var eventViewProperties = new SerializedObject(eventView);
            eventViewProperties.Update();
            var count = Math.Min(MaximumShopPreviewItems, offers.Count);
            for (var index = 0; index < count; index++)
            {
                var offer = offers[index];
                var instance = (GameObject)PrefabUtility.InstantiatePrefab(shopPrefab, shopContent);
                if (instance == null)
                {
                    throw new InvalidOperationException("Could not instantiate " + EventShopOfferPath + ".");
                }

                Undo.RegisterCreatedObjectUndo(instance, "Add Shop prefab preview");
                instance.name = ShopPreviewPrefix + (index + 1).ToString("00") + "_" + offer.OfferId;
                instance.SetActive(true);
                if (instance.GetComponent<StarPassEditorPreview>() == null)
                {
                    Undo.AddComponent<StarPassEditorPreview>(instance);
                }

                SetImage(Find(instance.transform, "ShopPreviewBackground"),
                    GetShopRaritySprite(eventViewProperties, offer.Rarity), false);
                SetImage(Find(instance.transform, "ShopIcon"), offer.Icon, true);
                SetText(Find(instance.transform, "ShopTitle"), offer.Title, Color.white);
                SetText(Find(instance.transform, "ShopRarity"), offer.Rarity,
                    GetShopRarityColor(offer.Rarity));
                SetImage(Find(instance.transform, "ShopCurrencyIcon"),
                    GetShopCurrencySprite(eventViewProperties, definition, offer.PriceCurrency), true);
                SetText(Find(instance.transform, "ShopBuyLabel"), offer.Price.ToString("N0"), Color.white);

                var buyButton = Find(instance.transform, "ShopBuy")?.GetComponent<Button>();
                if (buyButton != null)
                {
                    buyButton.interactable = false;
                }

                RecordPrefabOverrides(instance);
            }

            var emptyState = eventViewProperties.FindProperty("_shopEmptyState")?.objectReferenceValue as TMP_Text;
            if (emptyState != null)
            {
                emptyState.gameObject.SetActive(count == 0);
            }

            LayoutRebuilder.ForceRebuildLayoutImmediate(shopContent);
            return count;
        }

        private static IReadOnlyList<LiveEventShopOfferDefinition> GetShopPreviewOffers(
            LiveEventDefinition definition)
        {
            var periods = definition.ShopPeriods;
            if (periods.Count == 0)
            {
                return definition.ShopOffers;
            }

            if (definition.TryGetSchedule(out var startsAt, out _) &&
                DateTimeOffset.UtcNow >= startsAt)
            {
                var elapsedHours = (DateTimeOffset.UtcNow - startsAt).TotalHours;
                var startHour = 0;
                for (var index = 0; index < periods.Count; index++)
                {
                    var period = periods[index];
                    if (period != null &&
                        elapsedHours >= startHour &&
                        elapsedHours < period.EndHourOffset &&
                        period.Offers.Count > 0)
                    {
                        return period.Offers;
                    }

                    if (period != null)
                    {
                        startHour = period.EndHourOffset;
                    }
                }
            }

            for (var index = 0; index < periods.Count; index++)
            {
                if (periods[index] != null && periods[index].Offers.Count > 0)
                {
                    return periods[index].Offers;
                }
            }

            return Array.Empty<LiveEventShopOfferDefinition>();
        }

        private static void CopyVisualTree(Transform source, Transform destination)
        {
            CopyRectTransform(source as RectTransform, destination as RectTransform);
            destination.gameObject.SetActive(source.gameObject.activeSelf);

            var sourceImage = source.GetComponent<Image>();
            var destinationImage = destination.GetComponent<Image>();
            if (sourceImage != null && destinationImage != null)
            {
                CopyImage(sourceImage, destinationImage);
            }

            var sourceText = source.GetComponent<TMP_Text>();
            var destinationText = destination.GetComponent<TMP_Text>();
            if (sourceText != null && destinationText != null)
            {
                EditorUtility.CopySerialized(sourceText, destinationText);
            }

            var sourceButton = source.GetComponent<Button>();
            var destinationButton = destination.GetComponent<Button>();
            if (sourceButton != null && destinationButton != null)
            {
                destinationButton.interactable = sourceButton.interactable;
                destinationButton.transition = sourceButton.transition;
                destinationButton.colors = sourceButton.colors;
                destinationButton.spriteState = sourceButton.spriteState;
                destinationButton.navigation = sourceButton.navigation;
                destinationButton.targetGraphic = destinationImage;
            }

            for (var index = 0; index < source.childCount; index++)
            {
                var sourceChild = source.GetChild(index);
                var destinationChild = FindDirectChild(destination, sourceChild.name);
                if (destinationChild == null)
                {
                    throw new InvalidOperationException(
                        destination.name + " is missing child " + sourceChild.name + ".");
                }

                CopyVisualTree(sourceChild, destinationChild);
            }
        }

        private static void CopyRectTransform(RectTransform source, RectTransform destination)
        {
            if (source == null || destination == null)
            {
                return;
            }

            destination.anchorMin = source.anchorMin;
            destination.anchorMax = source.anchorMax;
            destination.pivot = source.pivot;
            destination.anchoredPosition3D = source.anchoredPosition3D;
            destination.sizeDelta = source.sizeDelta;
            destination.localRotation = source.localRotation;
            destination.localScale = source.localScale;
        }

        private static void CopyImage(Image source, Image destination)
        {
            destination.enabled = source.enabled;
            destination.sprite = source.sprite;
            destination.overrideSprite = source.overrideSprite;
            destination.color = source.color;
            destination.material = source.material;
            destination.raycastTarget = source.raycastTarget;
            destination.maskable = source.maskable;
            destination.type = source.type;
            destination.preserveAspect = source.preserveAspect;
            destination.fillCenter = source.fillCenter;
            destination.fillMethod = source.fillMethod;
            destination.fillAmount = source.fillAmount;
            destination.fillClockwise = source.fillClockwise;
            destination.fillOrigin = source.fillOrigin;
            destination.useSpriteMesh = source.useSpriteMesh;
            destination.pixelsPerUnitMultiplier = source.pixelsPerUnitMultiplier;
        }

        private static void SetImage(Transform target, Sprite sprite, bool preserveAspect)
        {
            var image = target?.GetComponent<Image>();
            if (image == null)
            {
                return;
            }

            image.sprite = sprite;
            image.enabled = sprite != null;
            image.preserveAspect = preserveAspect;
            if (!preserveAspect)
            {
                image.type = Image.Type.Sliced;
            }
        }

        private static void SetText(Transform target, string value, Color color)
        {
            var text = target?.GetComponent<TMP_Text>();
            if (text == null)
            {
                return;
            }

            text.text = value ?? string.Empty;
            text.color = color;
        }

        private static Sprite GetShopRaritySprite(SerializedObject owner, string rarity)
        {
            var propertyName = Contains(rarity, "MYTHIC")
                ? "_shopMythicPreviewSprite"
                : Contains(rarity, "LEGENDARY")
                    ? "_shopLegendaryPreviewSprite"
                    : Contains(rarity, "EPIC")
                        ? "_shopEpicPreviewSprite"
                        : Contains(rarity, "RARE")
                            ? "_shopRarePreviewSprite"
                            : "_shopCommonPreviewSprite";
            return owner.FindProperty(propertyName)?.objectReferenceValue as Sprite;
        }

        private static Sprite GetShopCurrencySprite(
            SerializedObject owner,
            LiveEventDefinition definition,
            LiveEventShopPriceCurrency currency) => currency switch
        {
            LiveEventShopPriceCurrency.Coins =>
                owner.FindProperty("_shopCoinIcon")?.objectReferenceValue as Sprite,
            LiveEventShopPriceCurrency.EventCurrency => definition.CurrencyIcon,
            LiveEventShopPriceCurrency.Premium =>
                owner.FindProperty("_shopPremiumIcon")?.objectReferenceValue as Sprite,
            _ => null
        };

        private static Color GetShopRarityColor(string rarity)
        {
            if (Contains(rarity, "MYTHIC"))
            {
                return new Color32(255, 83, 135, 255);
            }

            if (Contains(rarity, "LEGENDARY"))
            {
                return new Color32(255, 211, 39, 255);
            }

            if (Contains(rarity, "EPIC"))
            {
                return new Color32(196, 105, 255, 255);
            }

            if (Contains(rarity, "RARE"))
            {
                return new Color32(83, 143, 255, 255);
            }

            return new Color32(81, 224, 255, 255);
        }

        private static bool Contains(string value, string token) =>
            !string.IsNullOrWhiteSpace(value) &&
            value.IndexOf(token, StringComparison.OrdinalIgnoreCase) >= 0;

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

        private static void RecordPrefabOverrides(GameObject instance)
        {
            foreach (var gameObject in instance.GetComponentsInChildren<Transform>(true))
            {
                PrefabUtility.RecordPrefabInstancePropertyModifications(gameObject.gameObject);
                foreach (var component in gameObject.GetComponents<Component>())
                {
                    if (component != null)
                    {
                        PrefabUtility.RecordPrefabInstancePropertyModifications(component);
                    }
                }
            }
        }

        private static Dictionary<Object, string> SnapshotProtectedObjects(Transform root)
        {
            var snapshot = new Dictionary<Object, string>();
            foreach (var protectedName in new[] { "EventBanner", "EventSidebar" })
            {
                var protectedRoot = Find(root, protectedName);
                if (protectedRoot == null)
                {
                    continue;
                }

                foreach (var component in protectedRoot.GetComponentsInChildren<Component>(true))
                {
                    if (component != null)
                    {
                        snapshot[component] = EditorJsonUtility.ToJson(component);
                    }
                }
            }

            return snapshot;
        }

        private static void AssertProtectedObjectsUnchanged(Dictionary<Object, string> snapshot)
        {
            foreach (var pair in snapshot)
            {
                if (pair.Key == null || EditorJsonUtility.ToJson(pair.Key) != pair.Value)
                {
                    throw new InvalidOperationException(
                        "EventBanner/EventSidebar changed during preview migration; prefab was not saved.");
                }
            }
        }

        private static GameObject ExtractOrLoad(
            Transform root,
            string sourceName,
            string assetPath,
            string prefabName)
        {
            var existing = AssetDatabase.LoadAssetAtPath<GameObject>(assetPath);
            if (existing != null)
            {
                return existing;
            }

            var source = Find(root, sourceName);
            if (source == null)
            {
                throw new InvalidOperationException(
                    $"Cannot create {assetPath}: embedded source {sourceName} is missing.");
            }

            var clone = Object.Instantiate(source.gameObject);
            try
            {
                clone.name = prefabName;
                clone.SetActive(true);
                return PrefabUtility.SaveAsPrefabAsset(clone, assetPath);
            }
            finally
            {
                Object.DestroyImmediate(clone);
            }
        }

        private static void AssignPrefab(Object owner, string propertyName, GameObject prefab)
        {
            var serialized = new SerializedObject(owner);
            var property = serialized.FindProperty(propertyName);
            if (property == null)
            {
                throw new InvalidOperationException(
                    $"{owner.GetType().Name}.{propertyName} was not found.");
            }

            property.objectReferenceValue = prefab;
            serialized.ApplyModifiedPropertiesWithoutUndo();
        }

        private static void RemoveEmbeddedTemplate(Transform root, string templateName)
        {
            var template = Find(root, templateName);
            if (template != null && !EditorUtility.IsPersistent(template.gameObject))
            {
                Object.DestroyImmediate(template.gameObject);
            }
        }

        private static void ValidateChildren(Transform root, params string[] requiredNames)
        {
            foreach (var requiredName in requiredNames)
            {
                if (Find(root, requiredName) == null)
                {
                    throw new InvalidOperationException(
                        $"{root.name} is missing required child {requiredName}.");
                }
            }
        }

        private static Transform Find(Transform root, string objectName)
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

        private static void EnsureFolder(string folderPath)
        {
            if (AssetDatabase.IsValidFolder(folderPath))
            {
                return;
            }

            var parent = Path.GetDirectoryName(folderPath)?.Replace('\\', '/');
            var name = Path.GetFileName(folderPath);
            if (string.IsNullOrWhiteSpace(parent) || string.IsNullOrWhiteSpace(name))
            {
                throw new InvalidOperationException("Invalid asset folder: " + folderPath);
            }

            EnsureFolder(parent);
            AssetDatabase.CreateFolder(parent, name);
        }
    }
}
