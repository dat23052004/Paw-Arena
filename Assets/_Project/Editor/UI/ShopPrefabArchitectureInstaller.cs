using System;
using System.IO;
using PawArena.UI.Shop;
using TMPro;
using UnityEditor;
using UnityEngine;
using UnityEngine.UI;

namespace PawArena.Editor.UI
{
    /// <summary>
    /// Splits Shop authoring templates into prefab assets and normalizes the
    /// PawArenaCanvas Shop hierarchy, including distinct standard and limited
    /// Egg templates, without opening or modifying a scene.
    /// </summary>
    public static class ShopPrefabArchitectureInstaller
    {
        private const string CanvasPrefab =
            "Assets/_Project/Prefabs/UI/PawArenaUI/PawArenaCanvas.prefab";
        private const string ShopPrefabFolder =
            "Assets/_Project/Prefabs/UI/PawArenaUI/Shop";
        private const string EggPrefab = ShopPrefabFolder + "/PF_ShopEggOffer.prefab";
        private const string StandardEggPrefab =
            ShopPrefabFolder + "/PF_ShopEggOfferStandard.prefab";
        private const string LimitedEggPrefab =
            ShopPrefabFolder + "/PF_ShopEggOfferLimited.prefab";
        private const string StandardEggTemplateInstance =
            "ShopEggStandardTemplate";
        private const string LimitedEggTemplateInstance =
            "ShopEggLimitedTemplate";
        private const string BundlePrefab = ShopPrefabFolder + "/PF_ShopBundleOffer.prefab";
        private const string SpecialPackPrefab = ShopPrefabFolder + "/PF_ShopSpecialPack.prefab";
        private const string CoinPackPrefab = ShopPrefabFolder + "/PF_ShopCoinPack.prefab";
        private const string RewardPrefab = ShopPrefabFolder + "/PF_ShopRewardCard.prefab";
        private const string DailyBoostPrefab = ShopPrefabFolder + "/PF_ShopDailyBoostCard.prefab";
        private const string RedeemCodePrefab = ShopPrefabFolder + "/PF_ShopRedeemCodeCard.prefab";
        private const string JoinGroupPrefab = ShopPrefabFolder + "/PF_ShopJoinGroupCard.prefab";
        private const string PendingFileName = "PawArenaShopArchitecture.pending";
        private const string ResultFileName = "PawArenaShopArchitecture.result";

        [InitializeOnLoadMethod]
        private static void QueuePendingUpgrade()
        {
            if (File.Exists(GetLibraryPath(PendingFileName)))
            {
                EditorApplication.delayCall += RunPendingUpgrade;
            }
        }

        [MenuItem("Paw Arena/UI/Apply Shop Prefab Architecture")]
        public static void ApplyFromMenu() => ApplyArchitecture();

        /// <summary>Batch/editor entry point that updates only prefab assets.</summary>
        public static void ApplyArchitecture()
        {
            EnsureAssetFolder(ShopPrefabFolder);

            var prefabRoot = PrefabUtility.LoadPrefabContents(CanvasPrefab);
            try
            {
                var window = Find(prefabRoot.transform, "Window_Shop");
                if (window == null)
                {
                    throw new InvalidOperationException(
                        $"Window_Shop was not found in {CanvasPrefab}.");
                }

                var screen = window.GetComponent<ShopScreenView>();
                if (screen == null)
                {
                    throw new InvalidOperationException(
                        "ShopScreenView is required on Window_Shop.");
                }

                var eggSource = Find(window, "ShopEggTemplate");
                var bundleSource = Find(window, "ShopBundleTemplate");
                var coinSource = Find(window, "ShopCoinPackTemplate");
                var hasEmbeddedTemplates = eggSource != null ||
                                           bundleSource != null ||
                                           coinSource != null;
                if (hasEmbeddedTemplates)
                {
                    if (eggSource == null || bundleSource == null || coinSource == null)
                    {
                        throw new InvalidOperationException(
                            "The embedded Shop templates are incomplete. " +
                            "Egg, Bundle, and Coin templates must be present together.");
                    }

                    var rewardSource = Require(
                        eggSource,
                        "ShopEggTemplateRewardTemplate");
                    SaveSimplePrefab(
                        rewardSource.gameObject,
                        RewardPrefab,
                        "PF_ShopRewardCard");
                }

                var rewardAsset = LoadPrefab(RewardPrefab);
                if (hasEmbeddedTemplates)
                {
                    SaveOfferPrefab(
                        eggSource.gameObject,
                        EggPrefab,
                        "PF_ShopEggOffer",
                        rewardAsset);
                    SaveOfferPrefab(
                        bundleSource.gameObject,
                        BundlePrefab,
                        "PF_ShopBundleOffer",
                        rewardAsset);
                    SaveOfferPrefab(
                        bundleSource.gameObject,
                        SpecialPackPrefab,
                        "PF_ShopSpecialPack",
                        rewardAsset);
                    SaveOfferPrefab(
                        coinSource.gameObject,
                        CoinPackPrefab,
                        "PF_ShopCoinPack",
                        rewardAsset);
                }

                CreateEggOfferVariants();

                var screenObject = new SerializedObject(screen);
                EnsureViewport(window, screenObject);
                EnsureTabBackgrounds(window, screenObject);
                var specialPackContainer = EnsureSpecialPackContainer(window);
                var eggContainer = Require(window, "ShopEggsSectionContent");
                var standardEggTemplate = EnsureEggTemplateInstance(
                    eggContainer,
                    StandardEggPrefab,
                    StandardEggTemplateInstance,
                    0);
                var limitedEggTemplate = EnsureEggTemplateInstance(
                    eggContainer,
                    LimitedEggPrefab,
                    LimitedEggTemplateInstance,
                    1);

                SetObjectReference(
                    screenObject,
                    "_eggStandardPrefab",
                    standardEggTemplate);
                SetObjectReference(
                    screenObject,
                    "_eggLimitedPrefab",
                    limitedEggTemplate);
                SetObjectReference(
                    screenObject,
                    "_bundlePrefab",
                    LoadOfferView(BundlePrefab));
                SetObjectReference(
                    screenObject,
                    "_specialPackContainer",
                    specialPackContainer);
                SetObjectReference(
                    screenObject,
                    "_specialPackPrefab",
                    LoadOfferView(SpecialPackPrefab));
                SetObjectReference(
                    screenObject,
                    "_coinPackPrefab",
                    LoadOfferView(CoinPackPrefab));
                screenObject.ApplyModifiedPropertiesWithoutUndo();

                if (hasEmbeddedTemplates)
                {
                    UnityEngine.Object.DestroyImmediate(eggSource.gameObject);
                    UnityEngine.Object.DestroyImmediate(bundleSource.gameObject);
                    UnityEngine.Object.DestroyImmediate(coinSource.gameObject);
                }

                ExtractPromoCards(window);
                ValidateLoadedHierarchy(window, screen);
                PrefabUtility.SaveAsPrefabAsset(prefabRoot, CanvasPrefab);
            }
            finally
            {
                PrefabUtility.UnloadPrefabContents(prefabRoot);
            }

            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
            ValidateSavedAssets();
            Debug.Log(
                "Shop prefab architecture applied to PawArenaCanvas. " +
                "Item and promo prefabs were saved under " + ShopPrefabFolder + ".");
        }

        private static void RunPendingUpgrade()
        {
            if (EditorApplication.isCompiling ||
                EditorApplication.isUpdating ||
                EditorApplication.isPlayingOrWillChangePlaymode)
            {
                EditorApplication.delayCall += RunPendingUpgrade;
                return;
            }

            var markerPath = GetLibraryPath(PendingFileName);
            var resultPath = GetLibraryPath(ResultFileName);
            if (!File.Exists(markerPath))
            {
                return;
            }

            try
            {
                ApplyArchitecture();
                File.WriteAllText(
                    resultPath,
                    "SUCCESS\n" + DateTimeOffset.UtcNow.ToString("O"));
            }
            catch (Exception exception)
            {
                Debug.LogException(exception);
                File.WriteAllText(
                    resultPath,
                    "FAILED\n" + exception);
            }
            finally
            {
                File.Delete(markerPath);
            }
        }

        private static void EnsureViewport(Transform window, SerializedObject screenObject)
        {
            var scrollView = Require(window, "ShopScrollView");
            var content = Require(scrollView, "ShopScrollViewContent")
                .GetComponent<RectTransform>();
            var scrollRect = scrollView.GetComponent<ScrollRect>();
            if (scrollRect == null)
            {
                throw new InvalidOperationException(
                    "ShopScrollView requires a ScrollRect component.");
            }

            var viewport = FindDirect(scrollView, "Viewport");
            if (viewport == null)
            {
                var viewportObject = new GameObject(
                    "Viewport",
                    typeof(RectTransform),
                    typeof(RectMask2D));
                viewportObject.transform.SetParent(scrollView, false);
                viewport = viewportObject.transform;
            }

            viewport.SetSiblingIndex(0);
            var viewportRect = viewport.GetComponent<RectTransform>();
            SetStretch(viewportRect, 0f, 26f, 0f, 0f);

            var oldMask = scrollView.GetComponent<RectMask2D>();
            if (oldMask != null && oldMask.gameObject != viewport.gameObject)
            {
                UnityEngine.Object.DestroyImmediate(oldMask);
            }

            if (viewport.GetComponent<RectMask2D>() == null)
            {
                viewport.gameObject.AddComponent<RectMask2D>();
            }

            content.SetParent(viewport, false);
            var retainedHeight = content.sizeDelta.y;
            content.anchorMin = new Vector2(0f, 1f);
            content.anchorMax = new Vector2(1f, 1f);
            content.pivot = new Vector2(0.5f, 1f);
            content.anchoredPosition = Vector2.zero;
            content.sizeDelta = new Vector2(0f, retainedHeight);

            scrollRect.viewport = viewportRect;
            scrollRect.content = content;
            SetObjectReference(screenObject, "_scrollRect", scrollRect);
            SetObjectReference(screenObject, "_viewport", viewportRect);
            SetObjectReference(screenObject, "_content", content);
        }

        private static void EnsureTabBackgrounds(
            Transform window,
            SerializedObject screenObject)
        {
            SetObjectReference(
                screenObject,
                "_eggsTabBackground",
                EnsureTabBackground(window, "ShopTab_Eggs", "TabBackground_Eggs"));
            SetObjectReference(
                screenObject,
                "_bundlesTabBackground",
                EnsureTabBackground(window, "ShopTab_Bundles", "TabBackground_Bundles"));
            SetObjectReference(
                screenObject,
                "_coinsTabBackground",
                EnsureTabBackground(window, "ShopTab_Coins", "TabBackground_Coins"));
        }

        private static Image EnsureTabBackground(
            Transform window,
            string tabName,
            string backgroundName)
        {
            var tab = Require(window, tabName);
            var background = FindDirect(tab, backgroundName);
            Image image;
            if (background == null)
            {
                var backgroundObject = new GameObject(
                    backgroundName,
                    typeof(RectTransform),
                    typeof(CanvasRenderer),
                    typeof(Image));
                backgroundObject.transform.SetParent(tab, false);
                backgroundObject.transform.SetSiblingIndex(0);
                background = backgroundObject.transform;
                SetStretch(background.GetComponent<RectTransform>(), 0f, 0f, 0f, 0f);
                image = backgroundObject.GetComponent<Image>();

                var tabImage = tab.GetComponent<Image>();
                if (tabImage != null)
                {
                    image.sprite = tabImage.sprite;
                    image.type = tabImage.type;
                    image.material = tabImage.material;
                }
            }
            else
            {
                image = background.GetComponent<Image>() ??
                        background.gameObject.AddComponent<Image>();
            }

            image.raycastTarget = false;
            return image;
        }

        private static RectTransform EnsureSpecialPackContainer(Transform window)
        {
            var bundlesSection = Require(window, "ShopBundlesSection");
            var existing = FindDirect(bundlesSection, "ShopSpecialPacksRow");
            if (existing == null)
            {
                throw new InvalidOperationException(
                    "The authored ShopSpecialPacksRow is missing from PawArenaCanvas.");
            }

            if (existing is RectTransform rect)
            {
                return rect;
            }

            throw new InvalidOperationException(
                "ShopSpecialPacksRow must use a RectTransform.");
        }

        private static void ExtractPromoCards(Transform window)
        {
            var coinsSection = Require(window, "ShopCoinsSection");
            var daily = Require(coinsSection, "ShopDailyBoostCard");
            ExtractAndReplace(
                daily.gameObject,
                DailyBoostPrefab,
                "ShopDailyBoostCard");

            var communityRow = Require(coinsSection, "ShopCommunityRewardsRow");
            var redeem = Require(communityRow, "ShopRedeemCodeCard");
            ExtractAndReplace(
                redeem.gameObject,
                RedeemCodePrefab,
                "ShopRedeemCodeCard");
            var join = Require(communityRow, "ShopJoinGroupCard");
            ExtractAndReplace(
                join.gameObject,
                JoinGroupPrefab,
                "ShopJoinGroupCard");

        }

        private static GameObject ExtractAndReplace(
            GameObject source,
            string assetPath,
            string instanceName)
        {
            SaveSimplePrefab(source, assetPath, "PF_" + instanceName);
            var prefab = LoadPrefab(assetPath);
            var parent = source.transform.parent;
            var siblingIndex = source.transform.GetSiblingIndex();
            var wasActive = source.activeSelf;
            UnityEngine.Object.DestroyImmediate(source);

            var instance = (GameObject)PrefabUtility.InstantiatePrefab(prefab, parent);
            instance.name = instanceName;
            instance.SetActive(wasActive);
            instance.transform.SetSiblingIndex(siblingIndex);
            return instance;
        }

        private static void SaveOfferPrefab(
            GameObject source,
            string assetPath,
            string rootName,
            GameObject rewardPrefab)
        {
            var clone = UnityEngine.Object.Instantiate(source);
            try
            {
                clone.name = rootName;
                clone.transform.SetParent(null, false);
                clone.SetActive(false);
                ReplaceRewardTemplate(clone, rewardPrefab);
                PrefabUtility.SaveAsPrefabAsset(clone, assetPath);
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(clone);
            }
        }

        private static void CreateEggOfferVariants()
        {
            ShopEggUiInstaller.RebuildEggPrefabs();
        }

        private static ShopOfferCardView EnsureEggTemplateInstance(
            Transform parent,
            string prefabPath,
            string instanceName,
            int siblingIndex)
        {
            var existing = FindDirect(parent, instanceName);
            if (existing != null)
            {
                UnityEngine.Object.DestroyImmediate(existing.gameObject);
            }

            var prefab = LoadPrefab(prefabPath);
            var instance = (GameObject)PrefabUtility.InstantiatePrefab(
                prefab,
                parent);
            instance.name = instanceName;
            instance.SetActive(false);
            instance.transform.SetSiblingIndex(siblingIndex);

            var view = instance.GetComponent<ShopOfferCardView>();
            if (view == null)
            {
                throw new InvalidOperationException(
                    $"{prefabPath} requires ShopOfferCardView on its root.");
            }

            return view;
        }

        private static void SaveEggOfferVariant(
            GameObject source,
            string assetPath,
            string rootName,
            string childPrefix,
            bool limited,
            GameObject rewardPrefab)
        {
            var clone = UnityEngine.Object.Instantiate(source);
            try
            {
                clone.name = rootName;
                clone.transform.SetParent(null, false);
                clone.SetActive(false);
                if (PrefabUtility.IsPartOfPrefabInstance(clone))
                {
                    PrefabUtility.UnpackPrefabInstance(
                        clone,
                        PrefabUnpackMode.Completely,
                        InteractionMode.AutomatedAction);
                }

                ReplaceRewardTemplate(clone, rewardPrefab);
                RenameDescendants(clone.transform, "ShopEggTemplate", childPrefix);
                ConfigureEggOfferVariant(clone, childPrefix, limited);
                PrefabUtility.SaveAsPrefabAsset(clone, assetPath);
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(clone);
            }
        }

        private static void ConfigureEggOfferVariant(
            GameObject root,
            string prefix,
            bool limited)
        {
            var view = root.GetComponent<ShopOfferCardView>();
            if (view == null)
            {
                throw new InvalidOperationException(
                    $"{root.name} requires ShopOfferCardView.");
            }

            var serialized = new SerializedObject(view);
            if (!limited)
            {
                RemoveOptionalElement(root.transform, prefix + "Countdown", serialized, "_countdown");
                RemoveOptionalElement(root.transform, prefix + "Gift", serialized, "_giftButton");
                RemoveOptionalElement(root.transform, prefix + "Badge", serialized, "_badge");
            }

            serialized.ApplyModifiedPropertiesWithoutUndo();

            var header = CreateStretchGroup(root.transform, prefix + "Header", 0);
            var body = CreateStretchGroup(root.transform, prefix + "Body", 1);
            var actions = CreateStretchGroup(root.transform, prefix + "Actions", 2);
            var state = CreateStretchGroup(root.transform, prefix + "State", 3);

            MoveIfPresent(root.transform, header, prefix + "Title");
            MoveIfPresent(root.transform, header, prefix + "Subtitle");
            MoveIfPresent(root.transform, header, prefix + "Badge");
            MoveIfPresent(root.transform, header, prefix + "Countdown");

            MoveIfPresent(root.transform, body, prefix + "Artwork");
            MoveIfPresent(root.transform, body, prefix + "Rewards");

            MoveIfPresent(root.transform, actions, prefix + "Secondary");
            MoveIfPresent(root.transform, actions, prefix + "Primary");
            MoveIfPresent(root.transform, actions, prefix + "BuyOne");
            MoveIfPresent(root.transform, actions, prefix + "BuyThree");
            MoveIfPresent(root.transform, actions, prefix + "BuyTen");
            MoveIfPresent(root.transform, actions, prefix + "Gift");

            MoveIfPresent(root.transform, state, prefix + "SoldOut");

            var image = root.GetComponent<Image>();
            if (image != null)
            {
                image.raycastTarget = false;
                image.color = limited
                    ? new Color(0.34f, 0.08f, 0.28f, 1f)
                    : new Color(1f, 0.72f, 0.24f, 1f);
            }

            var layout = root.GetComponent<LayoutElement>() ??
                         root.AddComponent<LayoutElement>();
            layout.minHeight = limited ? 410f : 350f;
            layout.preferredHeight = limited ? 410f : 350f;
            layout.flexibleWidth = 1f;

            var title = Find(root.transform, prefix + "Title")?.GetComponent<TMP_Text>();
            if (title != null)
            {
                title.color = limited
                    ? new Color(0.42f, 1f, 0.25f, 1f)
                    : Color.white;
            }
        }

        private static RectTransform CreateStretchGroup(
            Transform parent,
            string groupName,
            int siblingIndex)
        {
            var groupObject = new GameObject(groupName, typeof(RectTransform));
            groupObject.transform.SetParent(parent, false);
            groupObject.transform.SetSiblingIndex(siblingIndex);
            var rect = groupObject.GetComponent<RectTransform>();
            SetStretch(rect, 0f, 0f, 0f, 0f);
            return rect;
        }

        private static void MoveIfPresent(
            Transform searchRoot,
            Transform destination,
            string objectName)
        {
            var target = Find(searchRoot, objectName);
            if (target == null || target == destination)
            {
                return;
            }

            target.SetParent(destination, false);
        }

        private static void RemoveOptionalElement(
            Transform root,
            string objectName,
            SerializedObject serialized,
            string propertyName)
        {
            var property = serialized.FindProperty(propertyName);
            if (property != null)
            {
                property.objectReferenceValue = null;
            }

            var target = Find(root, objectName);
            if (target != null)
            {
                UnityEngine.Object.DestroyImmediate(target.gameObject);
            }
        }

        private static void ReplaceRewardTemplate(
            GameObject offerRoot,
            GameObject rewardPrefab)
        {
            var offerView = offerRoot.GetComponent<ShopOfferCardView>();
            if (offerView == null)
            {
                throw new InvalidOperationException(
                    $"{offerRoot.name} requires ShopOfferCardView.");
            }

            var serialized = new SerializedObject(offerView);
            var containerProperty = serialized.FindProperty("_rewardContainer");
            var templateProperty = serialized.FindProperty("_rewardTemplate");
            var container = containerProperty.objectReferenceValue as RectTransform;
            var oldTemplate = templateProperty.objectReferenceValue as ShopRewardCardView;
            if (container == null || oldTemplate == null)
            {
                return;
            }

            var oldRect = oldTemplate.GetComponent<RectTransform>();
            var oldSiblingIndex = oldRect.GetSiblingIndex();
            var rewardInstance = (GameObject)PrefabUtility.InstantiatePrefab(
                rewardPrefab,
                container);
            rewardInstance.name = "RewardTemplate";
            var rewardRect = rewardInstance.GetComponent<RectTransform>();
            CopyRect(oldRect, rewardRect);
            rewardRect.SetSiblingIndex(oldSiblingIndex);
            rewardInstance.SetActive(false);
            UnityEngine.Object.DestroyImmediate(oldTemplate.gameObject);

            templateProperty.objectReferenceValue =
                rewardInstance.GetComponent<ShopRewardCardView>();
            serialized.ApplyModifiedPropertiesWithoutUndo();
        }

        private static void SaveSimplePrefab(
            GameObject source,
            string assetPath,
            string rootName)
        {
            var clone = UnityEngine.Object.Instantiate(source);
            try
            {
                clone.name = rootName;
                clone.transform.SetParent(null, false);
                clone.SetActive(false);
                if (PrefabUtility.IsPartOfPrefabInstance(clone))
                {
                    PrefabUtility.UnpackPrefabInstance(
                        clone,
                        PrefabUnpackMode.Completely,
                        InteractionMode.AutomatedAction);
                }

                PrefabUtility.SaveAsPrefabAsset(clone, assetPath);
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(clone);
            }
        }

        private static void ValidateLoadedHierarchy(
            Transform window,
            ShopScreenView screen)
        {
            var scrollView = Require(window, "ShopScrollView");
            var viewport = Require(scrollView, "Viewport");
            var content = Require(viewport, "ShopScrollViewContent");
            if (content.parent != viewport)
            {
                throw new InvalidOperationException(
                    "ShopScrollViewContent must be a direct child of Viewport.");
            }

            Require(window, "ShopEggsSection");
            Require(window, "ShopBundlesSection");
            Require(window, "ShopSpecialPacksRow");
            Require(window, "ShopCoinsSection");
            Require(window, "ShopDailyBoostCard");
            Require(window, "ShopCommunityRewardsRow");

            var eggContainer = Require(window, "ShopEggsSectionContent");
            var standardEggTemplate = Require(
                eggContainer,
                StandardEggTemplateInstance);
            var limitedEggTemplate = Require(
                eggContainer,
                LimitedEggTemplateInstance);
            if (standardEggTemplate.parent != eggContainer ||
                limitedEggTemplate.parent != eggContainer)
            {
                throw new InvalidOperationException(
                    "Both Egg template instances must be direct children of " +
                    "ShopEggsSectionContent.");
            }

            if (Find(window, "ShopEggTemplate") != null ||
                Find(window, "ShopBundleTemplate") != null ||
                Find(window, "ShopCoinPackTemplate") != null)
            {
                throw new InvalidOperationException(
                    "Embedded Shop offer templates must be removed from PawArenaCanvas.");
            }

            var serialized = new SerializedObject(screen);
            var standardReference = RequireObjectReference(
                serialized,
                "_eggStandardPrefab");
            var limitedReference = RequireObjectReference(
                serialized,
                "_eggLimitedPrefab");
            if (standardReference !=
                    standardEggTemplate.GetComponent<ShopOfferCardView>() ||
                limitedReference !=
                    limitedEggTemplate.GetComponent<ShopOfferCardView>())
            {
                throw new InvalidOperationException(
                    "ShopScreenView Egg template fields must reference the " +
                    "instances stored under ShopEggsSectionContent.");
            }
            RequireObjectReference(serialized, "_bundlePrefab");
            RequireObjectReference(serialized, "_specialPackContainer");
            RequireObjectReference(serialized, "_specialPackPrefab");
            RequireObjectReference(serialized, "_coinPackPrefab");
        }

        private static void ValidateSavedAssets()
        {
            ValidatePrefabComponent<ShopOfferCardView>(EggPrefab);
            ValidatePrefabComponent<ShopOfferCardView>(StandardEggPrefab);
            ValidatePrefabComponent<ShopOfferCardView>(LimitedEggPrefab);
            ValidatePrefabComponent<ShopOfferCardView>(BundlePrefab);
            ValidatePrefabComponent<ShopOfferCardView>(SpecialPackPrefab);
            ValidatePrefabComponent<ShopOfferCardView>(CoinPackPrefab);
            ValidatePrefabComponent<ShopRewardCardView>(RewardPrefab);

            var root = PrefabUtility.LoadPrefabContents(CanvasPrefab);
            try
            {
                var window = Require(root.transform, "Window_Shop");
                var screen = window.GetComponent<ShopScreenView>();
                if (screen == null)
                {
                    throw new InvalidOperationException(
                        "Saved Window_Shop has no ShopScreenView.");
                }

                ValidateLoadedHierarchy(window, screen);
            }
            finally
            {
                PrefabUtility.UnloadPrefabContents(root);
            }
        }

        private static void ValidatePrefabComponent<T>(string assetPath)
            where T : Component
        {
            var prefab = LoadPrefab(assetPath);
            if (prefab.GetComponent<T>() == null)
            {
                throw new InvalidOperationException(
                    $"{assetPath} requires {typeof(T).Name} on its root.");
            }
        }

        private static UnityEngine.Object RequireObjectReference(
            SerializedObject serialized,
            string propertyName)
        {
            var property = serialized.FindProperty(propertyName);
            if (property == null || property.objectReferenceValue == null)
            {
                throw new InvalidOperationException(
                    $"{propertyName} is not assigned on ShopScreenView.");
            }

            return property.objectReferenceValue;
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
                    $"Serialized property {propertyName} was not found.");
            }

            property.objectReferenceValue = value;
        }

        private static ShopOfferCardView LoadOfferView(string path)
        {
            var prefab = LoadPrefab(path);
            var view = prefab.GetComponent<ShopOfferCardView>();
            if (view == null)
            {
                throw new InvalidOperationException(
                    $"{path} has no ShopOfferCardView on its root.");
            }

            return view;
        }

        private static GameObject LoadPrefab(string path)
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(path);
            if (prefab == null)
            {
                throw new InvalidOperationException($"Prefab was not created: {path}");
            }

            return prefab;
        }

        private static Transform Require(Transform root, string objectName)
        {
            var result = Find(root, objectName);
            if (result == null)
            {
                throw new InvalidOperationException(
                    $"{objectName} was not found under {root.name}.");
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

        private static Transform FindDirect(Transform parent, string objectName)
        {
            for (var index = 0; index < parent.childCount; index++)
            {
                var child = parent.GetChild(index);
                if (string.Equals(child.name, objectName, StringComparison.Ordinal))
                {
                    return child;
                }
            }

            return null;
        }

        private static void SetStretch(
            RectTransform rect,
            float left,
            float right,
            float top,
            float bottom)
        {
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.pivot = new Vector2(0.5f, 0.5f);
            rect.offsetMin = new Vector2(left, bottom);
            rect.offsetMax = new Vector2(-right, -top);
            rect.localScale = Vector3.one;
        }

        private static void CopyRect(RectTransform source, RectTransform target)
        {
            target.anchorMin = source.anchorMin;
            target.anchorMax = source.anchorMax;
            target.pivot = source.pivot;
            target.anchoredPosition = source.anchoredPosition;
            target.sizeDelta = source.sizeDelta;
            target.localRotation = source.localRotation;
            target.localScale = source.localScale;
        }

        private static void RenameDescendants(
            Transform root,
            string oldPrefix,
            string newPrefix)
        {
            if (root.name.Contains(oldPrefix, StringComparison.Ordinal))
            {
                root.name = root.name.Replace(
                    oldPrefix,
                    newPrefix,
                    StringComparison.Ordinal);
            }

            for (var index = 0; index < root.childCount; index++)
            {
                RenameDescendants(root.GetChild(index), oldPrefix, newPrefix);
            }
        }

        private static void SetTextByObjectName(
            Transform root,
            string objectName,
            string value)
        {
            var target = Require(root, objectName);
            var text = target.GetComponent<TMP_Text>();
            if (text == null)
            {
                throw new InvalidOperationException(
                    $"{objectName} requires TMP_Text.");
            }

            text.text = value;
        }

        private static void EnsureAssetFolder(string folderPath)
        {
            var parts = folderPath.Split('/');
            var current = parts[0];
            for (var index = 1; index < parts.Length; index++)
            {
                var next = current + "/" + parts[index];
                if (!AssetDatabase.IsValidFolder(next))
                {
                    AssetDatabase.CreateFolder(current, parts[index]);
                }

                current = next;
            }
        }

        private static string GetLibraryPath(string fileName)
        {
            return Path.GetFullPath(
                Path.Combine(Application.dataPath, "..", "Library", fileName));
        }
    }
}
