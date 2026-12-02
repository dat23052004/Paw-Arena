using System;
using System.Collections.Generic;
using System.IO;
using PawArena.UI.Shop;
using UnityEditor;
using UnityEngine;

namespace PawArena.Editor.UI
{
    /// <summary>
    /// Finalizes the production Shop hierarchy using the current hand-authored prefabs.
    /// It deliberately does not rebuild or restyle those prefabs.
    /// </summary>
    public static class ShopCurrentPrefabsFinalizer
    {
        private const string CanvasPrefabPath =
            "Assets/_Project/Prefabs/UI/PawArenaUI/PawArenaCanvas.prefab";
        private const string ShopFolder =
            "Assets/_Project/Prefabs/UI/PawArenaUI/Shop";
        private const string BundlePrefabPath = ShopFolder + "/PF_ShopBundleOffer.prefab";
        private const string SpecialPackPrefabPath = ShopFolder + "/PF_ShopSpecialPack.prefab";
        private const string RewardPrefabPath = ShopFolder + "/PF_ShopRewardCard.prefab";
        private const string CoinPackPrefabPath = ShopFolder + "/PF_ShopCoinPack.prefab";
        private const string DailyBoostPrefabPath = ShopFolder + "/PF_ShopDailyBoostCard.prefab";
        private const string RedeemCodePrefabPath = ShopFolder + "/PF_ShopRedeemCodeCard.prefab";
        private const string JoinGroupPrefabPath = ShopFolder + "/PF_ShopJoinGroupCard.prefab";
        private const string LikeGoalPrefabPath = ShopFolder + "/PF_ShopLikeGoalCard.prefab";
        private const string PendingMarker = "PawArenaShopCurrentPrefabsFinal.pending";
        private const string ResultMarker = "PawArenaShopCurrentPrefabsFinal.result";

        private static readonly string[] ProductionPrefabPaths =
        {
            BundlePrefabPath,
            SpecialPackPrefabPath,
            RewardPrefabPath,
            CoinPackPrefabPath,
            DailyBoostPrefabPath,
            RedeemCodePrefabPath,
            JoinGroupPrefabPath
        };

        [InitializeOnLoadMethod]
        private static void QueuePendingFinalize()
        {
            if (!File.Exists(GetLibraryPath(PendingMarker)))
            {
                return;
            }

            EditorApplication.update -= RunPendingFinalize;
            EditorApplication.update += RunPendingFinalize;
        }

        [MenuItem("Paw Arena/UI/Finalize Shop From Current Prefabs")]
        public static void FinalizeFromMenu() => FinalizeShop();

        /// <summary>Applies only hierarchy cleanup and required production bindings.</summary>
        public static void FinalizeShop()
        {
            AssetDatabase.Refresh(ImportAssetOptions.ForceSynchronousImport);
            RemoveLikeGoalAsset();

            var removedPrefabPreviewCount = 0;
            for (var index = 0; index < ProductionPrefabPaths.Length; index++)
            {
                removedPrefabPreviewCount += RemovePreviewObjectsFromPrefab(
                    ProductionPrefabPaths[index]);
            }

            BindBundleRewardTemplate();
            var removedCanvasObjectCount = FinalizeCanvas();

            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh(ImportAssetOptions.ForceSynchronousImport);
            ValidateResult();
            Debug.Log(
                $"Shop finalized from the current prefabs. Removed " +
                $"{removedCanvasObjectCount} Canvas preview/Like Goal objects and " +
                $"{removedPrefabPreviewCount} prefab preview objects.");
        }

        private static void RunPendingFinalize()
        {
            var pendingPath = GetLibraryPath(PendingMarker);
            if (!File.Exists(pendingPath))
            {
                EditorApplication.update -= RunPendingFinalize;
                return;
            }

            if (EditorApplication.isCompiling ||
                EditorApplication.isUpdating ||
                EditorApplication.isPlayingOrWillChangePlaymode)
            {
                return;
            }

            EditorApplication.update -= RunPendingFinalize;
            var resultPath = GetLibraryPath(ResultMarker);
            try
            {
                FinalizeShop();
                File.WriteAllText(
                    resultPath,
                    $"SUCCESS {DateTimeOffset.UtcNow:O}");
            }
            catch (Exception exception)
            {
                File.WriteAllText(resultPath, "FAILED\n" + exception);
                Debug.LogException(exception);
            }
            finally
            {
                File.Delete(pendingPath);
            }
        }

        private static int FinalizeCanvas()
        {
            var root = PrefabUtility.LoadPrefabContents(CanvasPrefabPath);
            try
            {
                var shop = Require(root.transform, "Window_Shop");
                var removedCount = RemoveObsoleteShopObjects(shop);
                var screen = shop.GetComponent<ShopScreenView>();
                if (screen == null)
                {
                    throw new InvalidOperationException(
                        $"{nameof(ShopScreenView)} is missing from Window_Shop.");
                }

                BindTemplate(screen, "_bundlePrefab", BundlePrefabPath);
                BindTemplate(screen, "_specialPackPrefab", SpecialPackPrefabPath);
                BindTemplate(screen, "_coinPackPrefab", CoinPackPrefabPath);

                var coinsSection = Require(shop, "ShopCoinsSection");
                EnsurePrefabInstance(
                    coinsSection,
                    DailyBoostPrefabPath,
                    "ShopDailyBoostCard");
                var communityRow = Require(shop, "ShopCommunityRewardsRow");
                EnsurePrefabInstance(
                    communityRow,
                    RedeemCodePrefabPath,
                    "ShopRedeemCodeCard");
                EnsurePrefabInstance(
                    communityRow,
                    JoinGroupPrefabPath,
                    "ShopJoinGroupCard");

                PrefabUtility.SaveAsPrefabAsset(root, CanvasPrefabPath);
                return removedCount;
            }
            finally
            {
                PrefabUtility.UnloadPrefabContents(root);
            }
        }

        private static void BindBundleRewardTemplate()
        {
            var root = PrefabUtility.LoadPrefabContents(BundlePrefabPath);
            try
            {
                var view = root.GetComponent<ShopOfferCardView>();
                if (view == null)
                {
                    throw new InvalidOperationException(
                        $"{nameof(ShopOfferCardView)} is missing from {BundlePrefabPath}.");
                }

                var serializedView = new SerializedObject(view);
                var rewardContainer = serializedView.FindProperty("_rewardContainer");
                var rewardTemplate = serializedView.FindProperty("_rewardTemplate");
                if (rewardContainer == null || rewardContainer.objectReferenceValue == null)
                {
                    throw new InvalidOperationException(
                        "PF_ShopBundleOffer requires its existing reward container.");
                }

                if (rewardTemplate == null)
                {
                    throw new InvalidOperationException(
                        "ShopOfferCardView._rewardTemplate was not found.");
                }

                if (rewardTemplate.objectReferenceValue == null)
                {
                    rewardTemplate.objectReferenceValue = LoadOfferRewardPrefab();
                    serializedView.ApplyModifiedPropertiesWithoutUndo();
                    PrefabUtility.SaveAsPrefabAsset(root, BundlePrefabPath);
                }
            }
            finally
            {
                PrefabUtility.UnloadPrefabContents(root);
            }
        }

        private static ShopRewardCardView LoadOfferRewardPrefab()
        {
            var prefab = LoadPrefab(RewardPrefabPath);
            var view = prefab.GetComponent<ShopRewardCardView>();
            if (view == null)
            {
                throw new InvalidOperationException(
                    $"{nameof(ShopRewardCardView)} is missing from {RewardPrefabPath}.");
            }

            return view;
        }

        private static void BindTemplate(
            ShopScreenView screen,
            string propertyName,
            string prefabPath)
        {
            var prefab = LoadPrefab(prefabPath);
            var template = prefab.GetComponent<ShopOfferCardView>();
            if (template == null)
            {
                throw new InvalidOperationException(
                    $"{nameof(ShopOfferCardView)} is missing from {prefabPath}.");
            }

            var serializedScreen = new SerializedObject(screen);
            var property = serializedScreen.FindProperty(propertyName);
            if (property == null)
            {
                throw new InvalidOperationException(
                    $"{nameof(ShopScreenView)}.{propertyName} was not found.");
            }

            property.objectReferenceValue = template;
            serializedScreen.ApplyModifiedPropertiesWithoutUndo();
        }

        private static int RemovePreviewObjectsFromPrefab(string prefabPath)
        {
            var root = PrefabUtility.LoadPrefabContents(prefabPath);
            try
            {
                var removedCount = RemoveMatchingDescendants(root.transform, false);
                if (removedCount > 0)
                {
                    PrefabUtility.SaveAsPrefabAsset(root, prefabPath);
                }

                return removedCount;
            }
            finally
            {
                PrefabUtility.UnloadPrefabContents(root);
            }
        }

        private static int RemoveObsoleteShopObjects(Transform shop) =>
            RemoveMatchingDescendants(shop, true);

        private static int RemoveMatchingDescendants(
            Transform root,
            bool removeLikeGoal)
        {
            var targets = new List<GameObject>();
            var descendants = root.GetComponentsInChildren<Transform>(true);
            for (var index = descendants.Length - 1; index >= 0; index--)
            {
                var item = descendants[index];
                if (item == root)
                {
                    continue;
                }

                var name = item.name;
                var isPreview =
                    name.IndexOf("AuthoringPreview", StringComparison.Ordinal) >= 0 ||
                    name.StartsWith("Preview_", StringComparison.Ordinal) ||
                    name.EndsWith("PreviewRow", StringComparison.Ordinal);
                var isLikeGoal = removeLikeGoal &&
                    name.IndexOf("LikeGoal", StringComparison.OrdinalIgnoreCase) >= 0;
                if (isPreview || isLikeGoal)
                {
                    targets.Add(item.gameObject);
                }
            }

            for (var index = 0; index < targets.Count; index++)
            {
                if (targets[index] != null)
                {
                    UnityEngine.Object.DestroyImmediate(targets[index]);
                }
            }

            return targets.Count;
        }

        private static void EnsurePrefabInstance(
            Transform parent,
            string prefabPath,
            string instanceName)
        {
            if (ContainsPrefabInstance(parent, prefabPath))
            {
                return;
            }

            var instance = (GameObject)PrefabUtility.InstantiatePrefab(
                LoadPrefab(prefabPath),
                parent);
            instance.name = instanceName;
            instance.SetActive(true);
        }

        private static bool ContainsPrefabInstance(Transform root, string prefabPath)
        {
            var prefab = LoadPrefab(prefabPath);
            var descendants = root.GetComponentsInChildren<Transform>(true);
            for (var index = 0; index < descendants.Length; index++)
            {
                var source = PrefabUtility.GetCorrespondingObjectFromSource(
                    descendants[index].gameObject);
                if (source == prefab)
                {
                    return true;
                }
            }

            return false;
        }

        private static void RemoveLikeGoalAsset()
        {
            if (AssetDatabase.LoadAssetAtPath<GameObject>(LikeGoalPrefabPath) != null)
            {
                AssetDatabase.DeleteAsset(LikeGoalPrefabPath);
            }
        }

        private static void ValidateResult()
        {
            if (AssetDatabase.LoadAssetAtPath<GameObject>(LikeGoalPrefabPath) != null)
            {
                throw new InvalidOperationException(
                    "PF_ShopLikeGoalCard still exists after finalization.");
            }

            var canvas = PrefabUtility.LoadPrefabContents(CanvasPrefabPath);
            try
            {
                var shop = Require(canvas.transform, "Window_Shop");
                var descendants = shop.GetComponentsInChildren<Transform>(true);
                for (var index = 0; index < descendants.Length; index++)
                {
                    var name = descendants[index].name;
                    if (name.IndexOf("AuthoringPreview", StringComparison.Ordinal) >= 0 ||
                        name.StartsWith("Preview_", StringComparison.Ordinal) ||
                        name.EndsWith("PreviewRow", StringComparison.Ordinal) ||
                        name.IndexOf("LikeGoal", StringComparison.OrdinalIgnoreCase) >= 0)
                    {
                        throw new InvalidOperationException(
                            $"Obsolete Shop object remains: {name}.");
                    }
                }

                var screen = shop.GetComponent<ShopScreenView>();
                if (screen == null)
                {
                    throw new InvalidOperationException(
                        $"{nameof(ShopScreenView)} is missing after finalization.");
                }

                var coinsSection = Require(shop, "ShopCoinsSection");
                var communityRow = Require(shop, "ShopCommunityRewardsRow");
                RequirePrefabInstance(coinsSection, DailyBoostPrefabPath);
                RequirePrefabInstance(communityRow, RedeemCodePrefabPath);
                RequirePrefabInstance(communityRow, JoinGroupPrefabPath);
            }
            finally
            {
                PrefabUtility.UnloadPrefabContents(canvas);
            }
        }

        private static void RequirePrefabInstance(Transform root, string prefabPath)
        {
            if (!ContainsPrefabInstance(root, prefabPath))
            {
                throw new InvalidOperationException(
                    $"Production instance is missing for {prefabPath}.");
            }
        }

        private static GameObject LoadPrefab(string path)
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(path);
            if (prefab == null)
            {
                throw new InvalidOperationException($"Prefab not found: {path}");
            }

            return prefab;
        }

        private static Transform Require(Transform root, string name)
        {
            var match = Find(root, name);
            if (match == null)
            {
                throw new InvalidOperationException(
                    $"{name} was not found under {root.name}.");
            }

            return match;
        }

        private static Transform Find(Transform root, string name)
        {
            if (root.name == name)
            {
                return root;
            }

            for (var index = 0; index < root.childCount; index++)
            {
                var match = Find(root.GetChild(index), name);
                if (match != null)
                {
                    return match;
                }
            }

            return null;
        }

        private static string GetLibraryPath(string fileName) =>
            Path.Combine(Directory.GetParent(Application.dataPath)!.FullName, "Library", fileName);
    }
}
