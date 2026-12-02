using System;
using System.IO;
using PawArena.UI.Shop;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace PawArena.Editor.UI
{
    /// <summary>
    /// Builds the two production Egg offer prefabs, wires them into PawArenaCanvas,
    /// and installs an edit-mode Shop preview in SampleScene.
    /// </summary>
    public static class ShopEggUiInstaller
    {
        private const string CanvasPrefabPath =
            "Assets/_Project/Prefabs/UI/PawArenaUI/PawArenaCanvas.prefab";
        private const string SampleScenePath =
            "Assets/_Project/Scenes/Prototype/SampleScene.unity";
        private const string ShopFolder =
            "Assets/_Project/Prefabs/UI/PawArenaUI/Shop";
        private const string StandardEggPrefabPath =
            ShopFolder + "/PF_ShopEggOfferStandard.prefab";
        private const string LimitedEggPrefabPath =
            ShopFolder + "/PF_ShopEggOfferLimited.prefab";
        private const string EggRewardPrefabPath =
            ShopFolder + "/PF_ShopEggRewardCard.prefab";
        private const string PendingMarker = "PawArenaShopEggUi.pending";
        private const string ResultMarker = "PawArenaShopEggUi.result";

        private const float OfferWidth = 1080f;
        private const float StandardOfferHeight = 430f;
        private const float LimitedOfferHeight = 500f;
        private const float HeaderHeight = 72f;
        private const float ActionHeight = 76f;

        private const string MainPanelSprite =
            "Assets/_Project/Sprites/UI/Inventory_Refresh/Inventory_MainPanel_BG.png";
        private const string DetailPanelSprite =
            "Assets/_Project/Sprites/UI/Inventory_Refresh/Inventory_DetailPanel_BG.png";
        private const string StatRowSprite =
            "Assets/_Project/Sprites/UI/Inventory_Refresh/DetailStat_Row_BG.png";
        private const string CommonCardSprite =
            "Assets/Plugins/PawArenaUI/Sprites/Cards/rarity_common.png";
        private const string RareCardSprite =
            "Assets/Plugins/PawArenaUI/Sprites/Cards/rarity_rare.png";
        private const string EpicCardSprite =
            "Assets/Plugins/PawArenaUI/Sprites/Cards/rarity_epic.png";
        private const string LegendaryCardSprite =
            "Assets/Plugins/PawArenaUI/Sprites/Cards/rarity_legendary.png";
        private const string BlueButtonSprite =
            "Assets/Plugins/PawArenaUI/Sprites/Buttons/button_blue_normal.png";
        private const string BlueButtonHoverSprite =
            "Assets/Plugins/PawArenaUI/Sprites/Buttons/button_blue_hover.png";
        private const string BlueButtonPressedSprite =
            "Assets/Plugins/PawArenaUI/Sprites/Buttons/button_blue_pressed.png";
        private const string GoldButtonSprite =
            "Assets/Plugins/PawArenaUI/Sprites/Buttons/button_gold_normal.png";
        private const string GoldButtonHoverSprite =
            "Assets/Plugins/PawArenaUI/Sprites/Buttons/button_gold_hover.png";
        private const string GoldButtonPressedSprite =
            "Assets/Plugins/PawArenaUI/Sprites/Buttons/button_gold_pressed.png";
        private const string GreenButtonSprite =
            "Assets/Plugins/PawArenaUI/Sprites/Buttons/button_green_normal.png";
        private const string GreenButtonHoverSprite =
            "Assets/Plugins/PawArenaUI/Sprites/Buttons/button_green_hover.png";
        private const string GreenButtonPressedSprite =
            "Assets/Plugins/PawArenaUI/Sprites/Buttons/button_green_pressed.png";
        private const string PurpleButtonSprite =
            "Assets/Plugins/PawArenaUI/Sprites/Buttons/button_purple_normal.png";
        private const string PurpleButtonHoverSprite =
            "Assets/Plugins/PawArenaUI/Sprites/Buttons/button_purple_hover.png";
        private const string PurpleButtonPressedSprite =
            "Assets/Plugins/PawArenaUI/Sprites/Buttons/button_purple_pressed.png";
        private const string RedButtonSprite =
            "Assets/Plugins/PawArenaUI/Sprites/Buttons/button_red_normal.png";
        private const string CoinIconSprite =
            "Assets/Plugins/PawArenaUI/Sprites/Icons/icon_coin.png";
        private const string PawIconSprite =
            "Assets/Plugins/PawArenaUI/Sprites/Icons/icon_paw.png";
        private const string GiftIconSprite =
            "Assets/Plugins/PawArenaUI/Sprites/Icons/icon_gift.png";
        private const string ClockIconSprite =
            "Assets/Plugins/PawArenaUI/Sprites/Icons/icon_clock.png";
        private const string EggIconSprite =
            "Assets/Plugins/PawArenaUI/Sprites/Icons/icon_egg.png";
        private const string LockIconSprite =
            "Assets/Plugins/PawArenaUI/Sprites/Icons/icon_lock.png";
        private const string FireworkIconSprite =
            "Assets/Plugins/PawArenaUI/Sprites/Icons/icon_firework.png";
        private const string ConfettiIconSprite =
            "Assets/Plugins/PawArenaUI/Sprites/Icons/icon_confetti.png";
        private const string NineLivesIconSprite =
            "Assets/Plugins/PawArenaUI/Sprites/Icons/icon_ninelives.png";
        private const string BlackWidowIconSprite =
            "Assets/Plugins/PawArenaUI/Sprites/Icons/fur_black_widow.png";
        private const string PumpkinIconSprite =
            "Assets/Plugins/PawArenaUI/Sprites/Icons/fur_pumpkin.png";

        private static readonly Color StandardBackground =
            new(1f, 0.72f, 0.22f, 1f);
        private static readonly Color LimitedBackground =
            new(0.42f, 0.055f, 0.18f, 1f);
        private static readonly Color NavyPanel =
            new(0.075f, 0.12f, 0.29f, 0.96f);
        private static readonly Color StandardTitle =
            new(1f, 0.95f, 0.82f, 1f);
        private static readonly Color LimitedTitle =
            new(0.48f, 1f, 0.27f, 1f);
        private static readonly Color GoldText =
            new(1f, 0.83f, 0.24f, 1f);

        [InitializeOnLoadMethod]
        private static void QueuePendingInstall()
        {
            if (File.Exists(GetLibraryPath(PendingMarker)))
            {
                EditorApplication.delayCall += RunPendingInstall;
            }
        }

        [MenuItem("Paw Arena/UI/Rebuild Shop Egg UI In SampleScene")]
        public static void ApplyFromMenu() => ApplyAll();

        /// <summary>Batch-mode entry point used by the validation workflow.</summary>
        public static void ApplyFromBatch() => ApplyAll();

        /// <summary>Rebuilds only reusable Egg offer and reward prefab assets.</summary>
        public static void RebuildEggPrefabs()
        {
            EnsureAssetFolder(ShopFolder);
            BuildRewardPrefab();
            BuildOfferPrefab(false);
            BuildOfferPrefab(true);
            AssetDatabase.SaveAssets();
        }

        private static void ApplyAll()
        {
            RebuildEggPrefabs();
            RewireCanvasPrefab();
            InstallSampleScenePreview();
            AssetDatabase.SaveAssets();
            ValidateAssets();
            Debug.Log(
                "Shop Egg UI rebuilt with separate Standard/Limited prefabs and " +
                "installed in SampleScene.");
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

            var markerPath = GetLibraryPath(PendingMarker);
            if (!File.Exists(markerPath))
            {
                return;
            }

            try
            {
                ApplyAll();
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
                File.Delete(markerPath);
            }
        }

        private static void BuildRewardPrefab()
        {
            var root = CreateImageObject(
                "PF_ShopEggRewardCard",
                null,
                LoadSprite(CommonCardSprite),
                Color.white,
                Image.Type.Sliced);
            try
            {
                root.SetActive(false);
                var rect = root.GetComponent<RectTransform>();
                SetFixedRect(rect, new Vector2(150f, 178f));
                var layout = root.AddComponent<LayoutElement>();
                layout.preferredWidth = 150f;
                layout.preferredHeight = 178f;

                var view = root.AddComponent<ShopRewardCardView>();
                var icon = CreateImageObject(
                    "RewardIcon",
                    rect,
                    LoadSprite(FireworkIconSprite),
                    Color.white,
                    Image.Type.Simple);
                SetAnchoredRect(
                    icon.GetComponent<RectTransform>(),
                    new Vector2(0.5f, 0.5f),
                    new Vector2(0.5f, 0.5f),
                    new Vector2(0.5f, 0.5f),
                    new Vector2(0f, 17f),
                    new Vector2(112f, 112f));
                icon.GetComponent<Image>().preserveAspect = true;

                var title = CreateText(
                    "RewardTitle",
                    rect,
                    "Reward",
                    18f,
                    Color.white,
                    TextAlignmentOptions.Center,
                    FontStyles.Bold);
                SetBottomRect(title.rectTransform, 7f, 38f, 8f, 8f);

                var subtitle = CreateText(
                    "RewardSubtitle",
                    rect,
                    string.Empty,
                    12f,
                    GoldText,
                    TextAlignmentOptions.Center,
                    FontStyles.Bold);
                SetBottomRect(subtitle.rectTransform, 5f, 22f, 8f, 8f);

                var chance = CreateText(
                    "RewardChance",
                    rect,
                    "30%",
                    20f,
                    Color.white,
                    TextAlignmentOptions.Center,
                    FontStyles.Bold);
                SetTopRightRect(chance.rectTransform, 8f, 8f, 66f, 30f);

                var help = CreateImageObject(
                    "RewardHelpBadge",
                    rect,
                    LoadSprite(DetailPanelSprite),
                    NavyPanel,
                    Image.Type.Sliced);
                SetTopCenterRect(help.GetComponent<RectTransform>(), -10f, 38f, 38f);
                var helpImage = help.GetComponent<Image>();
                helpImage.raycastTarget = true;
                var helpButton = help.AddComponent<Button>();
                helpButton.targetGraphic = helpImage;
                helpButton.transition = Selectable.Transition.ColorTint;
                helpButton.colors = new ColorBlock
                {
                    normalColor = Color.white,
                    highlightedColor = new Color(0.75f, 0.88f, 1f, 1f),
                    pressedColor = new Color(0.52f, 0.7f, 1f, 1f),
                    selectedColor = new Color(0.75f, 0.88f, 1f, 1f),
                    disabledColor = new Color(0.45f, 0.45f, 0.45f, 0.6f),
                    colorMultiplier = 1f,
                    fadeDuration = 0.08f
                };
                helpButton.navigation = new Navigation { mode = Navigation.Mode.None };
                var helpText = CreateText(
                    "RewardHelpText",
                    help.GetComponent<RectTransform>(),
                    "?",
                    23f,
                    Color.white,
                    TextAlignmentOptions.Center,
                    FontStyles.Bold);
                Stretch(helpText.rectTransform, 0f, 0f, 0f, 0f);

                var lockedOverlay = CreateImageObject(
                    "RewardLockOverlay",
                    rect,
                    LoadSprite(StatRowSprite),
                    new Color(0.02f, 0.04f, 0.12f, 0.68f),
                    Image.Type.Sliced);
                Stretch(lockedOverlay.GetComponent<RectTransform>(), 4f, 4f, 4f, 4f);
                lockedOverlay.SetActive(false);
                var lockIcon = CreateImageObject(
                    "RewardLockIcon",
                    lockedOverlay.GetComponent<RectTransform>(),
                    LoadSprite(LockIconSprite),
                    Color.white,
                    Image.Type.Simple);
                SetCenterRect(lockIcon.GetComponent<RectTransform>(), 46f, 46f);
                lockIcon.GetComponent<Image>().preserveAspect = true;

                SetSerializedReference(view, "_icon", icon.GetComponent<Image>());
                SetSerializedReference(view, "_title", title);
                SetSerializedReference(view, "_subtitle", subtitle);
                SetSerializedReference(view, "_chance", chance);
                SetSerializedReference(view, "_helpButton", helpButton);
                SetSerializedReference(view, "_lockedOverlay", lockedOverlay);
                PrefabUtility.SaveAsPrefabAsset(root, EggRewardPrefabPath);
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(root);
            }
        }

        private static void BuildOfferPrefab(bool limited)
        {
            var prefix = limited ? "ShopEggLimited" : "ShopEggStandard";
            var assetPath = limited ? LimitedEggPrefabPath : StandardEggPrefabPath;
            var root = CreateImageObject(
                limited ? "PF_ShopEggOfferLimited" : "PF_ShopEggOfferStandard",
                null,
                LoadSprite(MainPanelSprite),
                limited ? LimitedBackground : StandardBackground,
                Image.Type.Sliced);
            try
            {
                root.SetActive(false);
                var rootRect = root.GetComponent<RectTransform>();
                var offerHeight = limited ? LimitedOfferHeight : StandardOfferHeight;
                SetFixedRect(rootRect, new Vector2(OfferWidth, offerHeight));
                var rootImage = root.GetComponent<Image>();
                rootImage.raycastTarget = false;

                var layout = root.AddComponent<LayoutElement>();
                layout.minHeight = offerHeight;
                layout.preferredHeight = offerHeight;
                layout.flexibleWidth = 1f;

                var view = root.AddComponent<ShopOfferCardView>();
                var header = CreateRectObject(prefix + "Header", rootRect);
                SetTopStretch(header, 14f, 14f, 10f, HeaderHeight);

                var title = CreateText(
                    prefix + "Title",
                    header,
                    limited ? "Jester Egg" : "Emote Egg",
                    limited ? 38f : 36f,
                    limited ? LimitedTitle : StandardTitle,
                    TextAlignmentOptions.Left,
                    FontStyles.Bold);
                SetLeftStretch(title.rectTransform, 12f, limited ? 470f : 650f, 4f, 4f);

                TMP_Text badge = null;
                TMP_Text countdown = null;
                GameObject countdownPanelObject = null;
                TMP_Text countdownDays = null;
                TMP_Text countdownHours = null;
                TMP_Text countdownMinutes = null;
                TMP_Text countdownSeconds = null;
                if (limited)
                {
                    var badgePanel = CreateImageObject(
                        prefix + "BadgePanel",
                        header,
                        LoadSprite(PurpleButtonSprite),
                        Color.white,
                        Image.Type.Sliced);
                    SetAnchoredRect(
                        badgePanel.GetComponent<RectTransform>(),
                        new Vector2(0f, 0.5f),
                        new Vector2(0f, 0.5f),
                        new Vector2(0f, 0.5f),
                        new Vector2(255f, 0f),
                        new Vector2(130f, 36f));
                    badge = CreateText(
                        prefix + "Badge",
                        badgePanel.GetComponent<RectTransform>(),
                        "LIMITED",
                        17f,
                        Color.white,
                        TextAlignmentOptions.Center,
                        FontStyles.Bold);
                    Stretch(badge.rectTransform, 4f, 4f, 2f, 2f);

                    var countdownPanel = CreateImageObject(
                        prefix + "CountdownPanel",
                        header,
                        LoadSprite(DetailPanelSprite),
                        NavyPanel,
                        Image.Type.Sliced);
                    countdownPanelObject = countdownPanel;
                    SetTopRightRect(
                        countdownPanel.GetComponent<RectTransform>(),
                        10f,
                        3f,
                        430f,
                        62f);
                    var clock = CreateImageObject(
                        prefix + "ClockIcon",
                        countdownPanel.GetComponent<RectTransform>(),
                        LoadSprite(ClockIconSprite),
                        new Color(1f, 0.25f, 0.3f, 1f),
                        Image.Type.Simple);
                    SetAnchoredRect(
                        clock.GetComponent<RectTransform>(),
                        new Vector2(0f, 0.5f),
                        new Vector2(0f, 0.5f),
                        new Vector2(0f, 0.5f),
                        new Vector2(10f, 0f),
                        new Vector2(32f, 32f));
                    clock.GetComponent<Image>().preserveAspect = true;
                    countdown = CreateText(
                        prefix + "Countdown",
                        countdownPanel.GetComponent<RectTransform>(),
                        "Ends in",
                        18f,
                        GoldText,
                        TextAlignmentOptions.Left,
                        FontStyles.Bold);
                    SetAnchoredRect(
                        countdown.rectTransform,
                        new Vector2(0f, 0.5f),
                        new Vector2(0f, 0.5f),
                        new Vector2(0f, 0.5f),
                        new Vector2(46f, 0f),
                        new Vector2(82f, 42f));

                    countdownDays = CreateCountdownUnit(
                        prefix + "CountdownDaysBox",
                        countdownPanel.GetComponent<RectTransform>(),
                        134f,
                        "04",
                        "Days");
                    countdownHours = CreateCountdownUnit(
                        prefix + "CountdownHoursBox",
                        countdownPanel.GetComponent<RectTransform>(),
                        206f,
                        "22",
                        "Hrs");
                    countdownMinutes = CreateCountdownUnit(
                        prefix + "CountdownMinutesBox",
                        countdownPanel.GetComponent<RectTransform>(),
                        278f,
                        "41",
                        "Mins");
                    countdownSeconds = CreateCountdownUnit(
                        prefix + "CountdownSecondsBox",
                        countdownPanel.GetComponent<RectTransform>(),
                        350f,
                        "56",
                        "Sec");
                }

                var body = CreateRectObject(prefix + "Body", rootRect);
                SetStretchBetween(
                    body,
                    18f,
                    18f,
                    HeaderHeight + 14f,
                    ActionHeight + 24f);

                var artworkPanel = CreateImageObject(
                    prefix + "ArtworkPanel",
                    body,
                    LoadSprite(DetailPanelSprite),
                    limited ? new Color(0.24f, 0.025f, 0.12f, 0.9f) : NavyPanel,
                    Image.Type.Sliced);
                SetLeftStretch(
                    artworkPanel.GetComponent<RectTransform>(),
                    0f,
                    205f,
                    0f,
                    0f);

                var artwork = CreateImageObject(
                    prefix + "Artwork",
                    artworkPanel.GetComponent<RectTransform>(),
                    LoadSprite(EggIconSprite),
                    Color.white,
                    Image.Type.Simple);
                SetAnchoredRect(
                    artwork.GetComponent<RectTransform>(),
                    new Vector2(0.5f, 0.5f),
                    new Vector2(0.5f, 0.5f),
                    new Vector2(0.5f, 0.5f),
                    new Vector2(0f, 18f),
                    new Vector2(168f, 168f));
                artwork.GetComponent<Image>().preserveAspect = true;

                var subtitle = CreateText(
                    prefix + "Subtitle",
                    artworkPanel.GetComponent<RectTransform>(),
                    limited ? "Limited event egg" : "Seasonal rewards",
                    17f,
                    limited ? new Color(1f, 0.58f, 0.82f, 1f) : GoldText,
                    TextAlignmentOptions.Center,
                    FontStyles.Bold);
                SetBottomRect(subtitle.rectTransform, 9f, 34f, 8f, 8f);

                var rewardGrid = CreateRectObject(prefix + "Rewards", body);
                SetStretchBetween(rewardGrid, 226f, 0f, 0f, 0f);
                ConfigureRewardGrid(rewardGrid.gameObject);
                var rewardTemplate = InstantiateRewardTemplate(rewardGrid);

                var actions = CreateRectObject(prefix + "Actions", rootRect);
                SetBottomStretch(actions, 18f, 18f, 14f, ActionHeight);
                ConfigureActionLayout(actions.gameObject);

                var secondary = CreateButton(
                    prefix + "Secondary",
                    actions,
                    "Odds",
                    BlueButtonSprite,
                    BlueButtonHoverSprite,
                    BlueButtonPressedSprite,
                    limited ? 138f : 150f,
                    null,
                    out var secondaryLabel);
                var primary = CreateButton(
                    prefix + "Primary",
                    actions,
                    "Hatch   200",
                    GoldButtonSprite,
                    GoldButtonHoverSprite,
                    GoldButtonPressedSprite,
                    limited ? 190f : 215f,
                    CoinIconSprite,
                    out var primaryLabel);
                var buyOne = CreateButton(
                    prefix + "BuyOne",
                    actions,
                    limited ? "13" : "9",
                    GreenButtonSprite,
                    GreenButtonHoverSprite,
                    GreenButtonPressedSprite,
                    limited ? 120f : 135f,
                    PawIconSprite,
                    out var buyOneLabel);
                var buyThree = CreateButton(
                    prefix + "BuyThree",
                    actions,
                    limited ? "×3   35" : "×3   25",
                    GreenButtonSprite,
                    GreenButtonHoverSprite,
                    GreenButtonPressedSprite,
                    limited ? 170f : 190f,
                    PawIconSprite,
                    out var buyThreeLabel);
                AddDiscountBadge(buyThree.transform, limited ? "-10%" : "-7%");
                var buyTen = CreateButton(
                    prefix + "BuyTen",
                    actions,
                    limited ? "×10   99" : "×10   79",
                    GreenButtonSprite,
                    GreenButtonHoverSprite,
                    GreenButtonPressedSprite,
                    limited ? 190f : 220f,
                    PawIconSprite,
                    out var buyTenLabel);
                AddDiscountBadge(buyTen.transform, limited ? "-24%" : "-12%");

                Button giftButton = null;
                if (limited)
                {
                    giftButton = CreateButton(
                        prefix + "Gift",
                        actions,
                        string.Empty,
                        PurpleButtonSprite,
                        PurpleButtonHoverSprite,
                        PurpleButtonPressedSprite,
                        72f,
                        GiftIconSprite,
                        out _);
                }

                var soldOut = CreateImageObject(
                    prefix + "SoldOut",
                    rootRect,
                    LoadSprite(StatRowSprite),
                    new Color(0.015f, 0.025f, 0.08f, 0.86f),
                    Image.Type.Sliced);
                Stretch(soldOut.GetComponent<RectTransform>(), 8f, 8f, 8f, 8f);
                var soldOutText = CreateText(
                    prefix + "SoldOutLabel",
                    soldOut.GetComponent<RectTransform>(),
                    "SOLD OUT",
                    48f,
                    Color.white,
                    TextAlignmentOptions.Center,
                    FontStyles.Bold);
                Stretch(soldOutText.rectTransform, 0f, 0f, 0f, 0f);
                soldOut.SetActive(false);

                SetSerializedReference(view, "_artwork", artwork.GetComponent<Image>());
                SetSerializedReference(view, "_title", title);
                SetSerializedReference(view, "_subtitle", subtitle);
                SetSerializedReference(view, "_badge", badge);
                SetSerializedReference(view, "_countdown", countdown);
                SetSerializedReference(view, "_countdownPanel", countdownPanelObject);
                SetSerializedReference(view, "_countdownDays", countdownDays);
                SetSerializedReference(view, "_countdownHours", countdownHours);
                SetSerializedReference(view, "_countdownMinutes", countdownMinutes);
                SetSerializedReference(view, "_countdownSeconds", countdownSeconds);
                SetSerializedReference(view, "_soldOutOverlay", soldOut);
                SetSerializedReference(view, "_rewardContainer", rewardGrid);
                SetSerializedReference(view, "_rewardTemplate", rewardTemplate);
                SetSerializedReference(view, "_secondaryButton", secondary);
                SetSerializedReference(view, "_secondaryLabel", secondaryLabel);
                SetSerializedReference(view, "_primaryButton", primary);
                SetSerializedReference(view, "_primaryLabel", primaryLabel);
                SetSerializedReference(view, "_buyOneButton", buyOne);
                SetSerializedReference(view, "_buyOneLabel", buyOneLabel);
                SetSerializedReference(view, "_buyThreeButton", buyThree);
                SetSerializedReference(view, "_buyThreeLabel", buyThreeLabel);
                SetSerializedReference(view, "_buyTenButton", buyTen);
                SetSerializedReference(view, "_buyTenLabel", buyTenLabel);
                SetSerializedReference(view, "_giftButton", giftButton);

                SetLayerRecursively(root.transform, LayerMask.NameToLayer("UI"));
                PrefabUtility.SaveAsPrefabAsset(root, assetPath);
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(root);
            }
        }

        private static TMP_Text CreateCountdownUnit(
            string name,
            RectTransform parent,
            float left,
            string value,
            string unit)
        {
            var box = CreateImageObject(
                name,
                parent,
                LoadSprite(StatRowSprite),
                new Color(0.035f, 0.055f, 0.16f, 0.98f),
                Image.Type.Sliced);
            SetAnchoredRect(
                box.GetComponent<RectTransform>(),
                new Vector2(0f, 0.5f),
                new Vector2(0f, 0.5f),
                new Vector2(0f, 0.5f),
                new Vector2(left, 0f),
                new Vector2(64f, 54f));

            var valueText = CreateText(
                name + "Value",
                box.GetComponent<RectTransform>(),
                value,
                21f,
                Color.white,
                TextAlignmentOptions.Center,
                FontStyles.Bold);
            SetTopStretch(valueText.rectTransform, 3f, 3f, 2f, 31f);

            var unitText = CreateText(
                name + "Label",
                box.GetComponent<RectTransform>(),
                unit,
                11f,
                new Color(0.82f, 0.88f, 1f, 1f),
                TextAlignmentOptions.Center,
                FontStyles.Bold);
            SetBottomRect(unitText.rectTransform, 2f, 18f, 3f, 3f);
            return valueText;
        }

        private static ShopRewardCardView InstantiateRewardTemplate(RectTransform parent)
        {
            var prefab = LoadPrefab(EggRewardPrefabPath);
            var instance = (GameObject)PrefabUtility.InstantiatePrefab(prefab, parent);
            instance.name = "RewardTemplate";
            instance.SetActive(false);
            return RequireComponent<ShopRewardCardView>(instance);
        }

        private static void RewireCanvasPrefab()
        {
            var root = PrefabUtility.LoadPrefabContents(CanvasPrefabPath);
            try
            {
                var window = Require(root.transform, "Window_Shop");
                var container = Require(window, "ShopEggsSectionContent");
                RemoveDirectChild(container, "ShopEggStandardTemplate");
                RemoveDirectChild(container, "ShopEggLimitedTemplate");

                ConfigureEggContainer(container.gameObject);
                var standard = InstantiateOfferTemplate(
                    StandardEggPrefabPath,
                    container,
                    "ShopEggStandardTemplate",
                    0);
                var limited = InstantiateOfferTemplate(
                    LimitedEggPrefabPath,
                    container,
                    "ShopEggLimitedTemplate",
                    1);

                var screen = RequireComponent<ShopScreenView>(window.gameObject);
                SetSerializedReference(screen, "_eggContainer", container.GetComponent<RectTransform>());
                SetSerializedReference(screen, "_eggStandardPrefab", standard);
                SetSerializedReference(screen, "_eggLimitedPrefab", limited);
                PrefabUtility.SaveAsPrefabAsset(root, CanvasPrefabPath);
            }
            finally
            {
                PrefabUtility.UnloadPrefabContents(root);
            }
        }

        private static ShopOfferCardView InstantiateOfferTemplate(
            string prefabPath,
            Transform parent,
            string name,
            int siblingIndex)
        {
            var instance = (GameObject)PrefabUtility.InstantiatePrefab(
                LoadPrefab(prefabPath),
                parent);
            instance.name = name;
            instance.SetActive(false);
            instance.transform.SetSiblingIndex(siblingIndex);
            return RequireComponent<ShopOfferCardView>(instance);
        }

        private static void ConfigureEggContainer(GameObject container)
        {
            var layout = container.GetComponent<VerticalLayoutGroup>() ??
                         container.AddComponent<VerticalLayoutGroup>();
            layout.padding = new RectOffset(8, 8, 8, 8);
            layout.spacing = 18f;
            layout.childAlignment = TextAnchor.UpperCenter;
            layout.childControlWidth = true;
            layout.childControlHeight = true;
            layout.childForceExpandWidth = true;
            layout.childForceExpandHeight = false;

            var fitter = container.GetComponent<ContentSizeFitter>() ??
                         container.AddComponent<ContentSizeFitter>();
            fitter.horizontalFit = ContentSizeFitter.FitMode.Unconstrained;
            fitter.verticalFit = ContentSizeFitter.FitMode.PreferredSize;
        }

        private static void InstallSampleScenePreview()
        {
            var activeScene = SceneManager.GetActiveScene();
            var wasAlreadyLoaded = activeScene.path == SampleScenePath;
            var scene = wasAlreadyLoaded
                ? activeScene
                : EditorSceneManager.OpenScene(SampleScenePath, OpenSceneMode.Additive);
            try
            {
                var canvas = FindSceneObject(scene, "PawArenaCanvas");
                if (canvas == null)
                {
                    canvas = (GameObject)PrefabUtility.InstantiatePrefab(
                        LoadPrefab(CanvasPrefabPath),
                        scene);
                    canvas.name = "PawArenaCanvas";
                }

                canvas.SetActive(true);
                var modalLayer = Find(canvas.transform, "ModalLayer");
                if (modalLayer != null)
                {
                    modalLayer.gameObject.SetActive(true);
                }

                SetWindowVisibility(canvas.transform, "Window_Shop");
                var shop = Require(canvas.transform, "Window_Shop");
                shop.gameObject.SetActive(true);
                var standard = Require(shop, "ShopEggStandardTemplate");
                var limited = Require(shop, "ShopEggLimitedTemplate");
                standard.gameObject.SetActive(true);
                limited.gameObject.SetActive(true);

                var scroll = shop.GetComponentInChildren<ScrollRect>(true);
                if (scroll != null)
                {
                    scroll.verticalNormalizedPosition = 1f;
                }

                EditorSceneManager.MarkSceneDirty(scene);
                EditorSceneManager.SaveScene(scene);
            }
            finally
            {
                if (!wasAlreadyLoaded)
                {
                    EditorSceneManager.CloseScene(scene, true);
                }
            }
        }

        private static void SetWindowVisibility(Transform root, string visibleWindow)
        {
            var descendants = root.GetComponentsInChildren<Transform>(true);
            for (var index = 0; index < descendants.Length; index++)
            {
                var item = descendants[index];
                if (!item.name.StartsWith("Window_", StringComparison.Ordinal))
                {
                    continue;
                }

                item.gameObject.SetActive(
                    string.Equals(item.name, visibleWindow, StringComparison.Ordinal));
            }
        }

        private static void ValidateAssets()
        {
            ValidateOfferPrefab(StandardEggPrefabPath, false, StandardOfferHeight);
            ValidateOfferPrefab(LimitedEggPrefabPath, true, LimitedOfferHeight);
            var reward = LoadPrefab(EggRewardPrefabPath);
            RequireComponent<ShopRewardCardView>(reward);

            var canvas = PrefabUtility.LoadPrefabContents(CanvasPrefabPath);
            try
            {
                var window = Require(canvas.transform, "Window_Shop");
                var standard = Require(window, "ShopEggStandardTemplate");
                var limited = Require(window, "ShopEggLimitedTemplate");
                if (standard.gameObject.activeSelf || limited.gameObject.activeSelf)
                {
                    throw new InvalidOperationException(
                        "Embedded runtime Egg templates must remain inactive in PawArenaCanvas.");
                }

                var screen = RequireComponent<ShopScreenView>(window.gameObject);
                var serialized = new SerializedObject(screen);
                RequireReference(serialized, "_eggStandardPrefab");
                RequireReference(serialized, "_eggLimitedPrefab");
            }
            finally
            {
                PrefabUtility.UnloadPrefabContents(canvas);
            }

            var activeScene = SceneManager.GetActiveScene();
            var wasAlreadyLoaded = activeScene.path == SampleScenePath;
            var scene = wasAlreadyLoaded
                ? activeScene
                : EditorSceneManager.OpenScene(SampleScenePath, OpenSceneMode.Additive);
            try
            {
                var previewCanvas = FindSceneObject(scene, "PawArenaCanvas");
                if (previewCanvas == null)
                {
                    throw new InvalidOperationException(
                        "SampleScene does not contain PawArenaCanvas.");
                }
            }
            finally
            {
                if (!wasAlreadyLoaded)
                {
                    EditorSceneManager.CloseScene(scene, true);
                }
            }
        }

        private static void ValidateOfferPrefab(
            string path,
            bool limited,
            float expectedHeight)
        {
            var prefab = LoadPrefab(path);
            RequireComponent<ShopOfferCardView>(prefab);
            var rect = RequireComponent<RectTransform>(prefab);
            if (Mathf.Abs(rect.sizeDelta.y - expectedHeight) > 0.1f)
            {
                throw new InvalidOperationException(
                    $"{path} has an invalid authored height.");
            }

            Require(prefab.transform, limited ? "ShopEggLimitedHeader" : "ShopEggStandardHeader");
            Require(prefab.transform, limited ? "ShopEggLimitedBody" : "ShopEggStandardBody");
            Require(prefab.transform, limited ? "ShopEggLimitedActions" : "ShopEggStandardActions");
            if (limited)
            {
                Require(prefab.transform, "ShopEggLimitedCountdown");
                Require(prefab.transform, "ShopEggLimitedCountdownDaysBox");
                Require(prefab.transform, "ShopEggLimitedCountdownHoursBox");
                Require(prefab.transform, "ShopEggLimitedCountdownMinutesBox");
                Require(prefab.transform, "ShopEggLimitedCountdownSecondsBox");
                Require(prefab.transform, "ShopEggLimitedGift");
            }
        }

        private static void ConfigureRewardGrid(GameObject target)
        {
            var grid = target.AddComponent<GridLayoutGroup>();
            grid.padding = new RectOffset(8, 8, 4, 4);
            grid.cellSize = new Vector2(150f, 178f);
            grid.spacing = new Vector2(18f, 0f);
            grid.startCorner = GridLayoutGroup.Corner.UpperLeft;
            grid.startAxis = GridLayoutGroup.Axis.Horizontal;
            grid.childAlignment = TextAnchor.MiddleCenter;
            grid.constraint = GridLayoutGroup.Constraint.FixedColumnCount;
            grid.constraintCount = 4;
        }

        private static void ConfigureActionLayout(GameObject target)
        {
            var layout = target.AddComponent<HorizontalLayoutGroup>();
            layout.padding = new RectOffset(12, 12, 4, 4);
            layout.spacing = 10f;
            layout.childAlignment = TextAnchor.MiddleCenter;
            layout.childControlWidth = true;
            layout.childControlHeight = true;
            layout.childForceExpandWidth = false;
            layout.childForceExpandHeight = true;
        }

        private static Button CreateButton(
            string name,
            RectTransform parent,
            string labelText,
            string normalSprite,
            string hoverSprite,
            string pressedSprite,
            float width,
            string iconSprite,
            out TMP_Text label)
        {
            var root = CreateImageObject(
                name,
                parent,
                LoadSprite(normalSprite),
                Color.white,
                Image.Type.Sliced);
            var image = root.GetComponent<Image>();
            image.raycastTarget = true;
            var button = root.AddComponent<Button>();
            button.targetGraphic = image;
            button.transition = Selectable.Transition.SpriteSwap;
            button.spriteState = new SpriteState
            {
                highlightedSprite = LoadSprite(hoverSprite),
                pressedSprite = LoadSprite(pressedSprite),
                selectedSprite = LoadSprite(hoverSprite),
                disabledSprite = LoadSprite(normalSprite)
            };
            button.navigation = new Navigation { mode = Navigation.Mode.None };

            var layout = root.AddComponent<LayoutElement>();
            layout.minWidth = Mathf.Max(64f, width * 0.68f);
            layout.preferredWidth = width;
            layout.flexibleWidth = Mathf.Max(0.7f, width / 100f);
            layout.minHeight = 64f;
            layout.preferredHeight = 64f;

            var leftInset = 8f;
            if (!string.IsNullOrWhiteSpace(iconSprite))
            {
                var icon = CreateImageObject(
                    name + "Icon",
                    root.GetComponent<RectTransform>(),
                    LoadSprite(iconSprite),
                    Color.white,
                    Image.Type.Simple);
                SetAnchoredRect(
                    icon.GetComponent<RectTransform>(),
                    new Vector2(0f, 0.5f),
                    new Vector2(0f, 0.5f),
                    new Vector2(0f, 0.5f),
                    new Vector2(12f, 0f),
                    new Vector2(34f, 34f));
                icon.GetComponent<Image>().preserveAspect = true;
                leftInset = 43f;
            }

            label = CreateText(
                name + "Label",
                root.GetComponent<RectTransform>(),
                labelText,
                26f,
                Color.white,
                TextAlignmentOptions.Center,
                FontStyles.Bold);
            Stretch(label.rectTransform, leftInset, 8f, 5f, 5f);
            return button;
        }

        private static void AddDiscountBadge(Transform button, string value)
        {
            var badge = CreateImageObject(
                button.name + "DiscountBadge",
                button,
                LoadSprite(RedButtonSprite),
                Color.white,
                Image.Type.Sliced);
            SetAnchoredRect(
                badge.GetComponent<RectTransform>(),
                Vector2.one,
                Vector2.one,
                Vector2.one,
                new Vector2(-4f, 10f),
                new Vector2(64f, 28f));
            var text = CreateText(
                button.name + "DiscountLabel",
                badge.GetComponent<RectTransform>(),
                value,
                15f,
                Color.white,
                TextAlignmentOptions.Center,
                FontStyles.Bold);
            Stretch(text.rectTransform, 2f, 2f, 1f, 1f);
        }

        private static GameObject CreateImageObject(
            string name,
            Transform parent,
            Sprite sprite,
            Color color,
            Image.Type type)
        {
            var target = new GameObject(
                name,
                typeof(RectTransform),
                typeof(CanvasRenderer),
                typeof(Image));
            if (parent != null)
            {
                target.transform.SetParent(parent, false);
            }

            var image = target.GetComponent<Image>();
            image.sprite = sprite;
            image.color = color;
            image.type = type;
            image.raycastTarget = false;
            return target;
        }

        private static RectTransform CreateRectObject(string name, Transform parent)
        {
            var target = new GameObject(name, typeof(RectTransform));
            target.transform.SetParent(parent, false);
            return target.GetComponent<RectTransform>();
        }

        private static TMP_Text CreateText(
            string name,
            Transform parent,
            string value,
            float fontSize,
            Color color,
            TextAlignmentOptions alignment,
            FontStyles style)
        {
            var target = new GameObject(
                name,
                typeof(RectTransform),
                typeof(CanvasRenderer),
                typeof(TextMeshProUGUI));
            target.transform.SetParent(parent, false);
            var text = target.GetComponent<TextMeshProUGUI>();
            text.text = value;
            text.font = LoadDefaultFont();
            text.fontSize = fontSize;
            text.fontStyle = style;
            text.color = color;
            text.alignment = alignment;
            text.textWrappingMode = TextWrappingModes.NoWrap;
            text.overflowMode = TextOverflowModes.Ellipsis;
            text.raycastTarget = false;
            return text;
        }

        private static TMP_FontAsset LoadDefaultFont()
        {
            var font = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(
                "Assets/_Project/Resources/Fonts/PawArena UI SDF.asset");
            if (font == null)
            {
                font = TMP_Settings.defaultFontAsset;
            }

            if (font == null)
            {
                throw new InvalidOperationException("A default TMP font asset is required.");
            }

            return font;
        }

        private static Sprite LoadSprite(string path)
        {
            var sprite = AssetDatabase.LoadAssetAtPath<Sprite>(path);
            if (sprite == null)
            {
                throw new InvalidOperationException($"Sprite was not found: {path}");
            }

            return sprite;
        }

        private static GameObject LoadPrefab(string path)
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(path);
            if (prefab == null)
            {
                throw new InvalidOperationException($"Prefab was not found: {path}");
            }

            return prefab;
        }

        private static void SetSerializedReference(
            UnityEngine.Object target,
            string propertyName,
            UnityEngine.Object value)
        {
            var serialized = new SerializedObject(target);
            var property = serialized.FindProperty(propertyName);
            if (property == null)
            {
                throw new InvalidOperationException(
                    $"Serialized property {propertyName} was not found on {target.name}.");
            }

            property.objectReferenceValue = value;
            serialized.ApplyModifiedPropertiesWithoutUndo();
        }

        private static void RequireReference(SerializedObject serialized, string propertyName)
        {
            var property = serialized.FindProperty(propertyName);
            if (property == null || property.objectReferenceValue == null)
            {
                throw new InvalidOperationException(
                    $"{propertyName} is not assigned on {serialized.targetObject.name}.");
            }
        }

        private static void SetImage(Transform root, string objectName, Sprite sprite)
        {
            var target = Require(root, objectName);
            var image = RequireComponent<Image>(target.gameObject);
            image.sprite = sprite;
            image.enabled = sprite != null;
            image.preserveAspect = true;
        }

        private static void SetText(Transform root, string objectName, string value)
        {
            var target = Require(root, objectName);
            RequireComponent<TMP_Text>(target.gameObject).text = value;
        }

        private static void SetFixedRect(RectTransform rect, Vector2 size)
        {
            rect.anchorMin = new Vector2(0.5f, 0.5f);
            rect.anchorMax = new Vector2(0.5f, 0.5f);
            rect.pivot = new Vector2(0.5f, 0.5f);
            rect.anchoredPosition = Vector2.zero;
            rect.sizeDelta = size;
            rect.localScale = Vector3.one;
        }

        private static void SetAnchoredRect(
            RectTransform rect,
            Vector2 anchorMin,
            Vector2 anchorMax,
            Vector2 pivot,
            Vector2 position,
            Vector2 size)
        {
            rect.anchorMin = anchorMin;
            rect.anchorMax = anchorMax;
            rect.pivot = pivot;
            rect.anchoredPosition = position;
            rect.sizeDelta = size;
            rect.localScale = Vector3.one;
        }

        private static void SetTopStretch(
            RectTransform rect,
            float left,
            float right,
            float top,
            float height)
        {
            rect.anchorMin = new Vector2(0f, 1f);
            rect.anchorMax = new Vector2(1f, 1f);
            rect.pivot = new Vector2(0.5f, 1f);
            rect.offsetMin = new Vector2(left, -top - height);
            rect.offsetMax = new Vector2(-right, -top);
            rect.localScale = Vector3.one;
        }

        private static void SetBottomStretch(
            RectTransform rect,
            float left,
            float right,
            float bottom,
            float height)
        {
            rect.anchorMin = new Vector2(0f, 0f);
            rect.anchorMax = new Vector2(1f, 0f);
            rect.pivot = new Vector2(0.5f, 0f);
            rect.offsetMin = new Vector2(left, bottom);
            rect.offsetMax = new Vector2(-right, bottom + height);
            rect.localScale = Vector3.one;
        }

        private static void SetStretchBetween(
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

        private static void SetLeftStretch(
            RectTransform rect,
            float left,
            float width,
            float top,
            float bottom)
        {
            rect.anchorMin = new Vector2(0f, 0f);
            rect.anchorMax = new Vector2(0f, 1f);
            rect.pivot = new Vector2(0f, 0.5f);
            rect.offsetMin = new Vector2(left, bottom);
            rect.offsetMax = new Vector2(left + width, -top);
            rect.localScale = Vector3.one;
        }

        private static void SetBottomRect(
            RectTransform rect,
            float bottom,
            float height,
            float left,
            float right)
        {
            rect.anchorMin = new Vector2(0f, 0f);
            rect.anchorMax = new Vector2(1f, 0f);
            rect.pivot = new Vector2(0.5f, 0f);
            rect.offsetMin = new Vector2(left, bottom);
            rect.offsetMax = new Vector2(-right, bottom + height);
            rect.localScale = Vector3.one;
        }

        private static void SetTopRightRect(
            RectTransform rect,
            float right,
            float top,
            float width,
            float height)
        {
            rect.anchorMin = Vector2.one;
            rect.anchorMax = Vector2.one;
            rect.pivot = Vector2.one;
            rect.anchoredPosition = new Vector2(-right, -top);
            rect.sizeDelta = new Vector2(width, height);
            rect.localScale = Vector3.one;
        }

        private static void SetTopCenterRect(
            RectTransform rect,
            float top,
            float width,
            float height)
        {
            rect.anchorMin = new Vector2(0.5f, 1f);
            rect.anchorMax = new Vector2(0.5f, 1f);
            rect.pivot = new Vector2(0.5f, 1f);
            rect.anchoredPosition = new Vector2(0f, -top);
            rect.sizeDelta = new Vector2(width, height);
            rect.localScale = Vector3.one;
        }

        private static void SetCenterRect(RectTransform rect, float width, float height)
        {
            SetAnchoredRect(
                rect,
                new Vector2(0.5f, 0.5f),
                new Vector2(0.5f, 0.5f),
                new Vector2(0.5f, 0.5f),
                Vector2.zero,
                new Vector2(width, height));
        }

        private static void Stretch(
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

        private static void SetLayerRecursively(Transform root, int layer)
        {
            if (layer < 0)
            {
                return;
            }

            root.gameObject.layer = layer;
            for (var index = 0; index < root.childCount; index++)
            {
                SetLayerRecursively(root.GetChild(index), layer);
            }
        }

        private static void RemoveDirectChild(Transform parent, string objectName)
        {
            for (var index = parent.childCount - 1; index >= 0; index--)
            {
                var child = parent.GetChild(index);
                if (string.Equals(child.name, objectName, StringComparison.Ordinal))
                {
                    UnityEngine.Object.DestroyImmediate(child.gameObject);
                }
            }
        }

        private static GameObject FindSceneObject(Scene scene, string objectName)
        {
            var roots = scene.GetRootGameObjects();
            for (var index = 0; index < roots.Length; index++)
            {
                if (string.Equals(roots[index].name, objectName, StringComparison.Ordinal))
                {
                    return roots[index];
                }
            }

            return null;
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
                var result = Find(root.GetChild(index), objectName);
                if (result != null)
                {
                    return result;
                }
            }

            return null;
        }

        private static T RequireComponent<T>(GameObject target) where T : Component
        {
            var component = target.GetComponent<T>();
            if (component == null)
            {
                throw new InvalidOperationException(
                    $"{target.name} requires {typeof(T).Name}.");
            }

            return component;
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
