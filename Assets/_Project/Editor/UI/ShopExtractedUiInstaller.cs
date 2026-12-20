using System;
using System.Collections.Generic;
using System.IO;
using PawArena.UI.Shop;
using TMPro;
using UnityEditor;
using UnityEngine;
using UnityEngine.UI;

namespace PawArena.Editor.UI
{
    /// <summary>
    /// Applies the approved extracted sprite set to the production Shop prefabs,
    /// removes legacy authoring-only duplicates, restores production reward previews,
    /// and keeps runtime bindings intact.
    /// </summary>
    public static class ShopExtractedUiInstaller
    {
        private const string CanvasPrefab =
            "Assets/_Project/Prefabs/UI/PawArenaUI/PawArenaCanvas.prefab";
        private const string ShopFolder =
            "Assets/_Project/Prefabs/UI/PawArenaUI/Shop";
        private const string SpriteFolder =
            "Assets/_Project/Sprites/UI/Extracted/GameUI";

        private const string EggStandardPrefab = ShopFolder + "/PF_ShopEggOfferStandard.prefab";
        private const string EggLimitedPrefab = ShopFolder + "/PF_ShopEggOfferLimited.prefab";
        private const string EggRewardPrefab = ShopFolder + "/PF_ShopEggRewardCard.prefab";
        private const string BundlePrefab = ShopFolder + "/PF_ShopBundleOffer.prefab";
        private const string SpecialPackPrefab = ShopFolder + "/PF_ShopSpecialPack.prefab";
        private const string CoinPackPrefab = ShopFolder + "/PF_ShopCoinPack.prefab";
        private const string RewardPrefab = ShopFolder + "/PF_ShopRewardCard.prefab";
        private const string DailyBoostPrefab = ShopFolder + "/PF_ShopDailyBoostCard.prefab";
        private const string RedeemCodePrefab = ShopFolder + "/PF_ShopRedeemCodeCard.prefab";
        private const string JoinGroupPrefab = ShopFolder + "/PF_ShopJoinGroupCard.prefab";
        private const string LegacyEggPrefab = ShopFolder + "/PF_ShopEggOffer.prefab";
        private const string PendingMarker = "PawArenaShopExtractedUi.pending";
        private const string ResultMarker = "PawArenaShopExtractedUi.result";
        private const float ThinBorderPixelsPerUnitMultiplier = 3f;
        private static readonly string[] ShopPrefabs =
        {
            EggStandardPrefab,
            EggLimitedPrefab,
            EggRewardPrefab,
            BundlePrefab,
            SpecialPackPrefab,
            CoinPackPrefab,
            RewardPrefab,
            DailyBoostPrefab,
            RedeemCodePrefab,
            JoinGroupPrefab
        };

        [MenuItem("Paw Arena/UI/Replace Shop With Extracted UI")]
        public static void ApplyFromMenu() => ApplyFromBatch();

        [InitializeOnLoadMethod]
        private static void QueuePendingInstall()
        {
            if (File.Exists(GetLibraryPath(PendingMarker)))
            {
                EditorApplication.delayCall += RunPendingInstall;
            }
        }

        /// <summary>Batch-mode entry point used by the asset validation workflow.</summary>
        public static void ApplyFromBatch()
        {
            AssetDatabase.Refresh(ImportAssetOptions.ForceSynchronousImport);
            ReimportExtractedSprites();
            var skin = new ShopSkin();

            ApplyEggReward(skin);
            ApplyReward(skin);
            ApplyEggOffer(EggStandardPrefab, false, skin);
            ApplyEggOffer(EggLimitedPrefab, true, skin);
            ApplyBundle(skin);
            ApplySpecialPack(skin);
            ApplyCoinPack(skin);
            ApplyDailyBoost(skin);
            ApplyRedeemCode(skin);
            ApplyJoinGroup(skin);
            ApplyCanvas(skin);
            DeleteLegacyAssets();

            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh(ImportAssetOptions.ForceSynchronousImport);
            ValidateResult();
            Debug.Log("Shop Panel replaced with extracted UI; legacy Shop previews removed.");
        }

        private static void RunPendingInstall()
        {
            if (EditorApplication.isCompiling ||
                EditorApplication.isUpdating ||
                EditorApplication.isPlayingOrWillChangePlaymode)
            {
                EditorApplication.delayCall += RunPendingInstall;
                return;
            }

            var pendingPath = GetLibraryPath(PendingMarker);
            if (!File.Exists(pendingPath))
            {
                return;
            }

            try
            {
                ApplyFromBatch();
                File.WriteAllText(
                    GetLibraryPath(ResultMarker),
                    "SUCCESS\n" + DateTimeOffset.UtcNow.ToString("O"));
            }
            catch (Exception exception)
            {
                Debug.LogException(exception);
                File.WriteAllText(
                    GetLibraryPath(ResultMarker),
                    "FAILED\n" + exception);
            }
            finally
            {
                File.Delete(pendingPath);
            }
        }

        private static void ApplyEggReward(ShopSkin skin)
        {
            EditPrefab(EggRewardPrefab, root =>
            {
                SetRootImage(root, skin.CardBlue);
                SetImage(root, "RewardHelpBadge", skin.InfoIcon, true);
                SetImage(root, "RewardLockOverlay", skin.CardPink, false);
            });
        }

        private static void ApplyReward(ShopSkin skin)
        {
            EditPrefab(RewardPrefab, root =>
            {
                SetRootImage(root, skin.CardBlue);
                SetImage(root, "RewardLocked", skin.ButtonGray, false);
            });
        }

        private static void ApplyEggOffer(string path, bool limited, ShopSkin skin)
        {
            EditPrefab(path, root =>
            {
                SetRootImage(root, limited ? skin.BannerFestive : skin.BannerGold);
                var prefix = limited ? "ShopEggLimited" : "ShopEggStandard";
                RemoveNamed(root.transform, prefix + "AuthoringPreview");
                SetImage(root, prefix + "Artwork", skin.EggIcon, true);
                SetImage(root, prefix + "CountdownPanel", skin.Timer, false);
                SetImage(root, prefix + "SoldOut", skin.ButtonGray, false);
                SetImage(root, prefix + "BuyThreeDiscountBadge", skin.BadgePink, false);
                SetImage(root, prefix + "BuyTenDiscountBadge", skin.BadgePink, false);

                StyleButton(root, prefix + "Secondary", skin.ButtonBlue, skin.ButtonGray);
                StyleButton(root, prefix + "Primary", skin.ButtonGold, skin.ButtonGray);
                StyleButton(root, prefix + "BuyOne", skin.ButtonGreen, skin.ButtonGray);
                StyleButton(root, prefix + "BuyThree", skin.ButtonGreen, skin.ButtonGray);
                StyleButton(root, prefix + "BuyTen", skin.ButtonGreen, skin.ButtonGray);
                StyleButton(root, prefix + "Gift", skin.ButtonPink, skin.ButtonGray, false);

                EnsureEggRewardBindings(root, prefix);
            });
        }

        private static void EnsureEggRewardBindings(
            GameObject root,
            string prefix)
        {
            var container = Require(root.transform, prefix + "Rewards");
            var containerRect = RequireComponent<RectTransform>(container.gameObject);
            var offer = RequireComponent<ShopOfferCardView>(root);

            RemoveNamed(root.transform, prefix + "RewardsPreview");

            var rewardPrefab = LoadPrefab(EggRewardPrefab);
            ShopRewardCardView rewardTemplate = null;
            foreach (var candidate in container.GetComponentsInChildren<ShopRewardCardView>(true))
            {
                rewardTemplate = candidate;
                break;
            }

            if (rewardTemplate == null)
            {
                var templateObject = (GameObject)PrefabUtility.InstantiatePrefab(
                    rewardPrefab,
                    container);
                templateObject.name = prefix + "RewardTemplate";
                rewardTemplate = RequireComponent<ShopRewardCardView>(templateObject);
            }

            rewardTemplate.gameObject.SetActive(false);

            var serialized = new SerializedObject(offer);
            SetObjectReference(serialized, "_rewardContainer", containerRect);
            SetObjectReference(serialized, "_rewardTemplate", rewardTemplate);
            serialized.ApplyModifiedPropertiesWithoutUndo();
        }

        private static void ApplyBundle(ShopSkin skin)
        {
            EditPrefab(BundlePrefab, root =>
            {
                SetRootImage(root, skin.BundlePorcelain);
                SetImage(root, "BundleCountdownPanel", skin.Timer, true);
                SetImage(root, "BundleSoldOut", skin.ButtonGray, false);
                StyleButton(root, "BundlePurchase", skin.ButtonGreen, skin.ButtonGray);
                StyleButton(root, "BundleGift", skin.ButtonPink, skin.ButtonGray);
                SetImage(root, "BundleGiftIcon", skin.GiftIcon, false);
                EnsureBundleRewardContainer(root);
            });
        }

        private static void ApplySpecialPack(ShopSkin skin)
        {
            EditPrefab(SpecialPackPrefab, root =>
            {
                SetRootImage(root, skin.BundleTentacle);
                RemoveNamed(root.transform, "SpecialPackAuthoringPreview");
                StyleButton(root, "SpecialPackPurchase", skin.ButtonGreen, skin.ButtonGray);
                StyleButton(root, "SpecialPackGift", skin.ButtonPink, skin.ButtonGray);
                SetImage(root, "SpecialPackGiftIcon", skin.GiftIcon, false);
            });
        }

        private static void ApplyCoinPack(ShopSkin skin)
        {
            EditPrefab(CoinPackPrefab, root =>
            {
                SetRootImage(root, skin.CoinReward);
                RemoveNamed(root.transform, "CoinPackAuthoringPreview");
                SetImage(root, "CoinPackArtwork", skin.CartIcon, true);
                StyleButton(root, "CoinPackPurchase", skin.ButtonGreen, skin.ButtonGray);
                StyleButton(root, "CoinPackGift", skin.ButtonPink, skin.ButtonGray);
                SetImage(root, "CoinPackGiftIcon", skin.GiftIcon, false);
            });
        }

        private static void ApplyDailyBoost(ShopSkin skin)
        {
            EditPrefab(DailyBoostPrefab, root =>
            {
                SetRootImage(root, skin.DailyBoost);
                StyleButton(root, "DailyBoostClaim", skin.ButtonGreen, skin.ButtonGray);
                SetImage(root, "DailyBoostIcon", skin.GiftIcon, false);
            });
        }

        private static void ApplyRedeemCode(ShopSkin skin)
        {
            EditPrefab(RedeemCodePrefab, root =>
            {
                SetRootImage(root, skin.CommunityTicket);
                SetImage(root, "RedeemCodeInput", skin.CodeInput, true);
                StyleButton(root, "RedeemCodeAction", skin.ButtonGreen, skin.ButtonGray);
            });
        }

        private static void ApplyJoinGroup(ShopSkin skin)
        {
            EditPrefab(JoinGroupPrefab, root =>
            {
                SetRootImage(root, skin.GroupReward);
                StyleButton(root, "JoinGroupAction", skin.ButtonGreen, skin.ButtonGray);
            });
        }

        private static void ApplyCanvas(ShopSkin skin)
        {
            EditPrefab(CanvasPrefab, root =>
            {
                var shop = Require(root.transform, "Window_Shop");
                var panel = Require(shop, "ShopPanel");
                RemoveNamed(panel, "ShopBundlesAuthoringPreview");
                RemoveNamed(panel, "ShopCoinsAuthoringPreview");

                SetImage(shop.gameObject, "ShopTab_Eggs", skin.PillNavy, true);
                SetImage(shop.gameObject, "ShopTab_Bundles", skin.PillNavy, true);
                SetImage(shop.gameObject, "ShopTab_Coins", skin.PillNavy, true);
                SetImage(shop.gameObject, "TabBackground_Eggs", skin.ButtonGreen, true);
                SetImage(shop.gameObject, "TabBackground_Bundles", skin.ButtonGreen, true);
                SetImage(shop.gameObject, "TabBackground_Coins", skin.ButtonGreen, true);
                SetImage(shop.gameObject, "ShopScrollViewScrollbar", skin.ProgressTrack, true);
                var handle = Find(shop.transform, "ShopScrollViewScrollbarHandle");
                if (handle != null)
                {
                    InventoryUiSkinInstaller.ApplyScrollbarThumb(
                        handle.GetComponent<Image>() ?? handle.gameObject.AddComponent<Image>());
                }

                var templates = panel.GetComponentsInChildren<ShopOfferCardView>(true);
                foreach (var template in templates)
                {
                    template.gameObject.SetActive(true);
                }
            });
        }

        private static void EnsureBundleRewardContainer(GameObject root)
        {
            RemoveNamed(root.transform, "BundleAuthoringPreview");
            RemoveNamed(root.transform, "BundleRewards");

            var container = new GameObject(
                "BundleRewards",
                typeof(RectTransform),
                typeof(HorizontalLayoutGroup));
            var containerRect = container.GetComponent<RectTransform>();
            containerRect.SetParent(root.transform, false);
            containerRect.anchorMin = new Vector2(0.23f, 0.18f);
            containerRect.anchorMax = new Vector2(0.78f, 0.72f);
            containerRect.offsetMin = Vector2.zero;
            containerRect.offsetMax = Vector2.zero;

            var layout = container.GetComponent<HorizontalLayoutGroup>();
            layout.spacing = 12f;
            layout.childAlignment = TextAnchor.MiddleCenter;
            layout.childControlWidth = false;
            layout.childControlHeight = false;
            layout.childForceExpandWidth = false;
            layout.childForceExpandHeight = false;

            var rewardPrefab = LoadPrefab(RewardPrefab);
            var templateObject = (GameObject)PrefabUtility.InstantiatePrefab(
                rewardPrefab,
                container.transform);
            templateObject.name = "BundleRewardTemplate";
            templateObject.SetActive(true);

            var offer = RequireComponent<ShopOfferCardView>(root);
            var reward = RequireComponent<ShopRewardCardView>(templateObject);
            var serialized = new SerializedObject(offer);
            SetObjectReference(serialized, "_rewardContainer", containerRect);
            SetObjectReference(serialized, "_rewardTemplate", reward);
            serialized.ApplyModifiedPropertiesWithoutUndo();
        }

        private static void StyleButton(
            GameObject root,
            string objectName,
            Sprite normal,
            Sprite disabled,
            bool required = true)
        {
            var target = Find(root.transform, objectName);
            if (target == null)
            {
                if (required)
                {
                    throw new InvalidOperationException(
                        $"Button {objectName} was not found under {root.name}.");
                }

                return;
            }

            var button = target.GetComponent<Button>();
            var image = target.GetComponent<Image>();
            if (button == null || image == null)
            {
                if (required)
                {
                    throw new InvalidOperationException(
                        $"{objectName} requires both Button and Image components.");
                }

                return;
            }

            ApplyImage(image, normal, false);
            button.targetGraphic = image;
            button.transition = Selectable.Transition.SpriteSwap;
            var state = button.spriteState;
            state.highlightedSprite = normal;
            state.selectedSprite = normal;
            state.pressedSprite = normal;
            state.disabledSprite = disabled;
            button.spriteState = state;
        }

        private static void SetRootImage(GameObject root, Sprite sprite)
        {
            // Several production card prefabs intentionally keep the root as a
            // layout/view object with only a CanvasRenderer.  The visual skin
            // belongs on that same root so it stays behind every child and does
            // not introduce another layout node.
            var image = root.GetComponent<Image>();
            if (image == null)
            {
                image = root.AddComponent<Image>();
            }

            ApplyImage(image, sprite, false);
        }

        private static void SetImage(
            GameObject root,
            string objectName,
            Sprite sprite,
            bool required)
        {
            var target = Find(root.transform, objectName);
            if (target == null)
            {
                if (required)
                {
                    throw new InvalidOperationException(
                        $"Image {objectName} was not found under {root.name}.");
                }

                return;
            }

            // Some layout panels and lock overlays were authored as an empty
            // RectTransform.  Keep their hierarchy/size intact and attach the
            // skin directly instead of introducing another wrapper object.
            var image = target.GetComponent<Image>();
            if (image == null)
            {
                image = target.gameObject.AddComponent<Image>();
            }

            ApplyImage(image, sprite, objectName.EndsWith("Icon", StringComparison.Ordinal));
        }

        private static void ApplyImage(Image image, Sprite sprite, bool preserveAspect)
        {
            image.sprite = sprite;
            var sliceable = !preserveAspect && HasBorder(sprite);
            image.type = sliceable ? Image.Type.Sliced : Image.Type.Simple;
            image.pixelsPerUnitMultiplier = sliceable
                ? ThinBorderPixelsPerUnitMultiplier
                : 1f;
            image.color = Color.white;
            image.preserveAspect = preserveAspect;
        }

        private static bool HasBorder(Sprite sprite) =>
            sprite != null && sprite.border.sqrMagnitude > 0f;

        private static void ReimportExtractedSprites()
        {
            var spriteGuids = AssetDatabase.FindAssets("t:Texture2D", new[] { SpriteFolder });
            foreach (var guid in spriteGuids)
            {
                var path = AssetDatabase.GUIDToAssetPath(guid);
                AssetDatabase.ImportAsset(
                    path,
                    ImportAssetOptions.ForceSynchronousImport |
                    ImportAssetOptions.ForceUpdate);
            }
        }

        private static void EditPrefab(string path, Action<GameObject> edit)
        {
            var root = PrefabUtility.LoadPrefabContents(path);
            try
            {
                edit(root);
                PrefabUtility.SaveAsPrefabAsset(root, path);
            }
            finally
            {
                PrefabUtility.UnloadPrefabContents(root);
            }
        }

        private static void DeleteLegacyAssets()
        {
            if (AssetDatabase.LoadAssetAtPath<GameObject>(LegacyEggPrefab) != null &&
                !AssetDatabase.DeleteAsset(LegacyEggPrefab))
            {
                throw new InvalidOperationException(
                    $"Could not delete legacy Shop prefab: {LegacyEggPrefab}");
            }
        }

        private static void ValidateResult()
        {
            if (AssetDatabase.LoadAssetAtPath<GameObject>(LegacyEggPrefab) != null)
            {
                throw new InvalidOperationException("Legacy Egg Shop prefab still exists.");
            }

            foreach (var path in ShopPrefabs)
            {
                var root = PrefabUtility.LoadPrefabContents(path);
                try
                {
                    foreach (var transform in root.GetComponentsInChildren<Transform>(true))
                    {
                        if (transform.name.IndexOf(
                                "AuthoringPreview",
                                StringComparison.OrdinalIgnoreCase) >= 0)
                        {
                            throw new InvalidOperationException(
                                $"Legacy preview {transform.name} remains in {path}.");
                        }
                    }

                    ValidateSlicedImages(root, path);
                    if (path == EggStandardPrefab)
                    {
                        ValidateEggRewards(root, "ShopEggStandard");
                    }
                    else if (path == EggLimitedPrefab)
                    {
                        ValidateEggRewards(root, "ShopEggLimited");
                    }
                }
                finally
                {
                    PrefabUtility.UnloadPrefabContents(root);
                }
            }

            var canvas = PrefabUtility.LoadPrefabContents(CanvasPrefab);
            try
            {
                var shopPanelCount = 0;
                var extractedSpriteCount = 0;
                foreach (var transform in canvas.GetComponentsInChildren<Transform>(true))
                {
                    if (transform.name == "ShopPanel")
                    {
                        shopPanelCount++;
                    }

                    if (transform.name.IndexOf(
                            "AuthoringPreview",
                            StringComparison.OrdinalIgnoreCase) >= 0)
                    {
                        throw new InvalidOperationException(
                            $"Legacy preview {transform.name} remains in PawArenaCanvas.");
                    }
                }

                foreach (var image in canvas.GetComponentsInChildren<Image>(true))
                {
                    var path = image.sprite != null
                        ? AssetDatabase.GetAssetPath(image.sprite)
                        : string.Empty;
                    if (path.StartsWith(SpriteFolder, StringComparison.Ordinal))
                    {
                        extractedSpriteCount++;
                    }
                }

                if (shopPanelCount != 1)
                {
                    throw new InvalidOperationException(
                        $"Expected one ShopPanel, found {shopPanelCount}.");
                }

                if (extractedSpriteCount < 12)
                {
                    throw new InvalidOperationException(
                        $"Only {extractedSpriteCount} extracted sprites are used by ShopPanel.");
                }
            }
            finally
            {
                PrefabUtility.UnloadPrefabContents(canvas);
            }
        }

        private static void ValidateSlicedImages(GameObject root, string prefabPath)
        {
            foreach (var image in root.GetComponentsInChildren<Image>(true))
            {
                if (image.type == Image.Type.Sliced &&
                    image.sprite != null &&
                    image.sprite.border.sqrMagnitude <= 0f)
                {
                    throw new InvalidOperationException(
                        $"Sliced image {image.name} has no sprite border in {prefabPath}.");
                }
            }
        }

        private static void ValidateEggRewards(GameObject root, string prefix)
        {
            var rewards = Find(root.transform, prefix + "Rewards");
            var preview = Find(root.transform, prefix + "RewardsPreview");
            if (rewards == null)
            {
                throw new InvalidOperationException(
                    $"{prefix} requires a runtime reward container.");
            }

            if (preview != null)
            {
                throw new InvalidOperationException(
                    $"{prefix} still contains an obsolete reward preview.");
            }

            var offer = RequireComponent<ShopOfferCardView>(root);
            var serialized = new SerializedObject(offer);
            if (serialized.FindProperty("_rewardContainer")?.objectReferenceValue == null ||
                serialized.FindProperty("_rewardTemplate")?.objectReferenceValue == null)
            {
                throw new InvalidOperationException(
                    $"{prefix} reward references are incomplete.");
            }
        }

        private static void RemoveNamed(Transform root, string objectName)
        {
            var matches = new List<GameObject>();
            foreach (var transform in root.GetComponentsInChildren<Transform>(true))
            {
                if (transform != root && transform.name == objectName)
                {
                    matches.Add(transform.gameObject);
                }
            }

            foreach (var match in matches)
            {
                UnityEngine.Object.DestroyImmediate(match, true);
            }
        }

        private static Transform Require(Transform root, string objectName)
        {
            var result = Find(root, objectName);
            return result ?? throw new InvalidOperationException(
                $"{objectName} was not found under {root.name}.");
        }

        private static Transform Find(Transform root, string objectName)
        {
            foreach (var transform in root.GetComponentsInChildren<Transform>(true))
            {
                if (transform.name == objectName)
                {
                    return transform;
                }
            }

            return null;
        }

        private static T RequireComponent<T>(GameObject target) where T : Component
        {
            var component = target.GetComponent<T>();
            return component != null
                ? component
                : throw new InvalidOperationException(
                    $"{target.name} requires {typeof(T).Name}.");
        }

        private static GameObject LoadPrefab(string path)
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(path);
            return prefab != null
                ? prefab
                : throw new InvalidOperationException($"Prefab not found: {path}");
        }

        private static Sprite LoadSprite(string name)
        {
            var path = $"{SpriteFolder}/{name}.png";
            var sprite = AssetDatabase.LoadAssetAtPath<Sprite>(path);
            return sprite != null
                ? sprite
                : throw new InvalidOperationException($"Sprite not found: {path}");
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
                    $"Serialized property {propertyName} was not found on " +
                    serialized.targetObject.name + ".");
            }

            property.objectReferenceValue = value;
        }

        private static string GetLibraryPath(string fileName) =>
            Path.GetFullPath(Path.Combine(Application.dataPath, "../Library", fileName));

        private sealed class ShopSkin
        {
            public ShopSkin()
            {
                ButtonBlue = LoadSprite("UI_Button_Blue_BG");
                ButtonGold = LoadSprite("UI_Button_Gold_BG");
                ButtonPink = LoadSprite("UI_Button_Pink_BG");
                ButtonGreen = LoadSprite("UI_Button_Green_BG");
                ButtonGray = LoadSprite("UI_Button_Gray_Disabled_BG");
                CardBlue = LoadSprite("UI_Card_Blue_BG");
                CardPink = LoadSprite("UI_Card_Pink_BG");
                PillNavy = LoadSprite("UI_Pill_Navy_BG");
                BadgePink = LoadSprite("UI_Badge_PinkBurst_BG");
                EggIcon = LoadSprite("UI_Egg_Icon");
                CartIcon = LoadSprite("UI_ShopCart_Icon");
                GiftIcon = LoadSprite("UI_Gift_Icon");
                InfoIcon = LoadSprite("UI_Info_Icon");
                BannerFestive = LoadSprite("Shop_Banner_FestiveRed_BG");
                BannerGold = LoadSprite("Shop_Banner_PawGold_BG");
                BundlePorcelain = LoadSprite("Shop_Bundle_Porcelain_BG");
                BundleTentacle = LoadSprite("Shop_Bundle_Tentacle_BG");
                Timer = LoadSprite("Shop_Bundle_Timer_BG");
                CoinReward = LoadSprite("Shop_Coin_Reward_BG");
                DailyBoost = LoadSprite("Shop_DailyBoost_BG");
                CommunityTicket = LoadSprite("Shop_Community_Ticket_BG");
                GroupReward = LoadSprite("Shop_Group_Reward_BG");
                CodeInput = LoadSprite("Shop_Code_Input_BG");
                ProgressTrack = LoadSprite("Shop_Progress_Track_BG");
                ProgressFill = LoadSprite("Shop_Progress_Fill_BG");
            }

            public Sprite ButtonBlue { get; }
            public Sprite ButtonGold { get; }
            public Sprite ButtonPink { get; }
            public Sprite ButtonGreen { get; }
            public Sprite ButtonGray { get; }
            public Sprite CardBlue { get; }
            public Sprite CardPink { get; }
            public Sprite PillNavy { get; }
            public Sprite BadgePink { get; }
            public Sprite EggIcon { get; }
            public Sprite CartIcon { get; }
            public Sprite GiftIcon { get; }
            public Sprite InfoIcon { get; }
            public Sprite BannerFestive { get; }
            public Sprite BannerGold { get; }
            public Sprite BundlePorcelain { get; }
            public Sprite BundleTentacle { get; }
            public Sprite Timer { get; }
            public Sprite CoinReward { get; }
            public Sprite DailyBoost { get; }
            public Sprite CommunityTicket { get; }
            public Sprite GroupReward { get; }
            public Sprite CodeInput { get; }
            public Sprite ProgressTrack { get; }
            public Sprite ProgressFill { get; }
        }
    }
}
