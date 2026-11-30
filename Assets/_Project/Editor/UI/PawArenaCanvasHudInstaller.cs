using System;
using PawArena.UI.Hud;
using TMPro;
using UnityEditor;
using UnityEngine;
using UnityEngine.UI;

namespace PawArena.Editor.UI
{
    /// <summary>Builds the lobby HUD overlays owned by PawArenaCanvas.</summary>
    public static class PawArenaCanvasHudInstaller
    {
        private const string CanvasPrefab =
            "Assets/_Project/Prefabs/UI/PawArenaUI/PawArenaCanvas.prefab";
        private const string HudRootName = "HUDRoot";
        private const string LobbyHudRootName = "HUD_LobbyRoot";
        private const string GameplayHudRootName = "HUD_GameplayRoot";
        private const string SpectatorOverlayName = "SpectatorHudOverlay";
        private const string CountdownName = "MatchCountdown";
        private const string GameplayControlGuideName = "GameplayControlGuide";
        private const string GameplayAbilityHudName = "GameplayAbilityHud";
        private const string KillFeedHudName = "KillFeedHud";
        private const string MatchPhaseHudName = "MatchPhaseHUD";

        private static readonly string[] LobbyHudSectionNames =
        {
            "HUD_NavigationPanel",
            "HUD_CurrencyPanel",
            "HUD_QuestPanel",
            "HUD_EventPanel",
            "HUD_ControlHintsPanel"
        };
        private const string ArrowButtonSpritePath =
            "Assets/Plugins/PawArenaUI/Sprites/Buttons/arrow_blue.png";
        private const string ArrowSpritePath =
            "Assets/Plugins/PawArenaUI/Sprites/Icons/icon_arrow_forward.png";
        private const string CardSpritePath =
            "Assets/_Project/Sprites/UI/Stats/UI_Stats_StatCard.png";
        private const string NavyPillSpritePath =
            "Assets/_Project/Sprites/UI/Extracted/GameUI/UI_Pill_Navy_BG.png";
        private const string BlueCardSpritePath =
            "Assets/_Project/Sprites/UI/Extracted/GameUI/UI_Card_Blue_BG.png";
        private const string StopButtonSpritePath =
            "Assets/Plugins/PawArenaUI/Sprites/Buttons/button_red_normal.png";
        private const string StopButtonHighlightedSpritePath =
            "Assets/Plugins/PawArenaUI/Sprites/Buttons/button_red_hover.png";
        private const string StopButtonPressedSpritePath =
            "Assets/Plugins/PawArenaUI/Sprites/Buttons/button_red_pressed.png";
        private const string InviteButtonSpritePath =
            "Assets/Plugins/PawArenaUI/Sprites/Buttons/button_green_normal.png";
        private const string InviteButtonHighlightedSpritePath =
            "Assets/Plugins/PawArenaUI/Sprites/Buttons/button_green_hover.png";
        private const string InviteButtonPressedSpritePath =
            "Assets/Plugins/PawArenaUI/Sprites/Buttons/button_green_pressed.png";
        private const string SolosModeSpritePath =
            "Assets/_Project/Sprites/UI/Hud/MatchModes/UI_Mode_Solos.png";
        private const string DuosModeSpritePath =
            "Assets/_Project/Sprites/UI/Hud/MatchModes/UI_Mode_Duos.png";
        private const string TriosModeSpritePath =
            "Assets/_Project/Sprites/UI/Hud/MatchModes/UI_Mode_Trios.png";
        private const string ControlHintGradientSpritePath =
            "Assets/_Project/Sprites/UI/Hud/Controls/UI_ControlHint_FaintGradient.png";
        private const string KillFeedActionIconSpritePath =
            "Assets/_Project/Sprites/UI/CatBattle_Lobby_UI/Currency/Stars_Icon.png";

        [MenuItem("Paw Arena/UI/Repair PawArenaCanvas HUD")]
        public static void RepairFromMenu() => RepairPrefab();

        [MenuItem("Paw Arena/UI/Repair Spectator HUD Only")]
        public static void RepairSpectatorFromMenu() => RepairSpectatorPrefab();

        [MenuItem("Paw Arena/UI/Repair Match Mode Presentation")]
        public static void RepairMatchPresentationFromMenu() => RepairMatchPresentationPrefab();

        [MenuItem("Paw Arena/UI/Repair Gameplay HUD Roots")]
        public static void RepairGameplayHudFromMenu() => RepairGameplayHudPrefab();

        [InitializeOnLoadMethod]
        private static void QueueMissingGameplayHudRepair()
        {
            EditorApplication.delayCall += RepairMissingGameplayHudRoots;
        }

        /// <summary>Batch-mode entry point. Only PawArenaCanvas.prefab is loaded and saved.</summary>
        public static void RepairPrefab()
        {
            var prefabRoot = PrefabUtility.LoadPrefabContents(CanvasPrefab);
            try
            {
                var canvas = prefabRoot.GetComponent<Canvas>() ??
                             prefabRoot.GetComponentInChildren<Canvas>(true);
                if (canvas == null)
                {
                    throw new InvalidOperationException(
                        $"No Canvas component was found in {CanvasPrefab}.");
                }

                var hudRoot = canvas.transform.Find(HudRootName);
                if (hudRoot == null)
                {
                    throw new InvalidOperationException(
                        $"{HudRootName} must exist directly under {canvas.name}.");
                }

                var referenceText = canvas.GetComponentInChildren<TMP_Text>(true);
                var referenceFont = referenceText != null ? referenceText.font : null;

                var spectatorOverlay = BuildSpectatorOverlay(canvas.transform, hudRoot, referenceFont);
                var countdown = BuildMatchCountdown(hudRoot, referenceFont);
                BuildGameplayHudRoots(hudRoot, referenceFont);
                ValidateHierarchy(hudRoot, spectatorOverlay, countdown);
                ValidateGameplayHudRoots(hudRoot);

                PrefabUtility.SaveAsPrefabAsset(prefabRoot, CanvasPrefab);
            }
            finally
            {
                PrefabUtility.UnloadPrefabContents(prefabRoot);
            }

            AssetDatabase.SaveAssets();
            Debug.Log(
                "PawArenaCanvas HUD repaired: always-on Spectate and Map chosen now live under HUDRoot.");
        }

        /// <summary>Authors lobby/gameplay ownership roots and their HUD sections in PawArenaCanvas.</summary>
        public static void RepairGameplayHudPrefab()
        {
            var prefabRoot = PrefabUtility.LoadPrefabContents(CanvasPrefab);
            try
            {
                var canvas = prefabRoot.GetComponent<Canvas>() ??
                             prefabRoot.GetComponentInChildren<Canvas>(true);
                if (canvas == null)
                {
                    throw new InvalidOperationException(
                        $"No Canvas component was found in {CanvasPrefab}.");
                }

                var hudRoot = canvas.transform.Find(HudRootName);
                if (hudRoot == null)
                {
                    throw new InvalidOperationException(
                        $"{HudRootName} must exist directly under {canvas.name}.");
                }

                var referenceText = canvas.GetComponentInChildren<TMP_Text>(true);
                BuildGameplayHudRoots(
                    hudRoot,
                    referenceText != null ? referenceText.font : null);
                ValidateGameplayHudRoots(hudRoot);
                PrefabUtility.SaveAsPrefabAsset(prefabRoot, CanvasPrefab);
            }
            finally
            {
                PrefabUtility.UnloadPrefabContents(prefabRoot);
            }

            AssetDatabase.SaveAssets();
            Debug.Log("PawArenaCanvas lobby/gameplay HUD ownership roots were authored and validated.");
        }

        private static void RepairMissingGameplayHudRoots()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode)
            {
                return;
            }

            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(CanvasPrefab);
            var canvas = prefab != null
                ? prefab.GetComponent<Canvas>() ?? prefab.GetComponentInChildren<Canvas>(true)
                : null;
            var hudRoot = canvas != null ? canvas.transform.Find(HudRootName) : null;
            if (hudRoot == null || HasAllGameplayHudRoots(hudRoot))
            {
                return;
            }

            try
            {
                RepairGameplayHudPrefab();
            }
            catch (Exception exception)
            {
                Debug.LogError($"Could not author PawArenaCanvas gameplay HUD roots: {exception}");
            }
        }

        /// <summary>Repairs only spectator controls and preserves hand-authored countdown children.</summary>
        public static void RepairSpectatorPrefab()
        {
            var prefabRoot = PrefabUtility.LoadPrefabContents(CanvasPrefab);
            try
            {
                var canvas = prefabRoot.GetComponent<Canvas>() ??
                             prefabRoot.GetComponentInChildren<Canvas>(true);
                if (canvas == null)
                {
                    throw new InvalidOperationException(
                        $"No Canvas component was found in {CanvasPrefab}.");
                }

                var hudRoot = canvas.transform.Find(HudRootName);
                if (hudRoot == null)
                {
                    throw new InvalidOperationException(
                        $"{HudRootName} must exist directly under {canvas.name}.");
                }

                var referenceText = canvas.GetComponentInChildren<TMP_Text>(true);
                var referenceFont = referenceText != null ? referenceText.font : null;
                var spectatorOverlay = BuildSpectatorOverlay(
                    canvas.transform,
                    hudRoot,
                    referenceFont);
                BindCountdownStatusTexts(hudRoot);
                ValidateSpectatorHierarchy(hudRoot, spectatorOverlay);
                PrefabUtility.SaveAsPrefabAsset(prefabRoot, CanvasPrefab);
            }
            finally
            {
                PrefabUtility.UnloadPrefabContents(prefabRoot);
            }

            AssetDatabase.SaveAssets();
            Debug.Log("PawArenaCanvas spectator HUD repaired without replacing MatchCountdown.");
        }

        /// <summary>Imports mode sprites and updates only the shared map/mode presentation.</summary>
        public static void RepairMatchPresentationPrefab()
        {
            ImportModeSprite(SolosModeSpritePath);
            ImportModeSprite(DuosModeSpritePath);
            ImportModeSprite(TriosModeSpritePath);

            var prefabRoot = PrefabUtility.LoadPrefabContents(CanvasPrefab);
            try
            {
                var canvas = prefabRoot.GetComponent<Canvas>() ??
                             prefabRoot.GetComponentInChildren<Canvas>(true);
                if (canvas == null)
                {
                    throw new InvalidOperationException(
                        $"No Canvas component was found in {CanvasPrefab}.");
                }

                var hudRoot = canvas.transform.Find(HudRootName);
                var countdown = hudRoot?.Find(CountdownName);
                var spectator = hudRoot?.Find(SpectatorOverlayName);
                if (hudRoot == null || countdown == null || spectator == null)
                {
                    throw new InvalidOperationException(
                        "HUDRoot, MatchCountdown, and SpectatorHudOverlay must already exist.");
                }

                var obsoleteTarget = spectator.Find("SpectatorTarget");
                if (obsoleteTarget != null)
                {
                    UnityEngine.Object.DestroyImmediate(obsoleteTarget.gameObject);
                }

                var referenceText = canvas.GetComponentInChildren<TMP_Text>(true);
                var referenceFont = referenceText != null ? referenceText.font : null;
                RepairModePanel(countdown, referenceFont);
                BindCountdownStatusTexts(hudRoot);
                ValidateSpectatorHierarchy(hudRoot, spectator.GetComponent<RectTransform>());
                PrefabUtility.SaveAsPrefabAsset(prefabRoot, CanvasPrefab);
            }
            finally
            {
                PrefabUtility.UnloadPrefabContents(prefabRoot);
            }

            AssetDatabase.SaveAssets();
            Debug.Log("PawArenaCanvas mode assets and shared map/mode position repaired.");
        }

        private static void BindCountdownStatusTexts(Transform hudRoot)
        {
            var countdown = hudRoot.Find(CountdownName);
            var countdownView = countdown?.GetComponent<MatchCountdownView>();
            var statusText = countdown?.Find("StatusText")?.GetComponent<TMP_Text>();
            var statusTextCount = countdown?.Find("StatusTextCount")?.GetComponent<TMP_Text>();
            if (countdownView == null || statusText == null || statusTextCount == null)
            {
                return;
            }

            var serializedView = new SerializedObject(countdownView);
            serializedView.FindProperty("_statusText").objectReferenceValue = statusText;
            serializedView.FindProperty("_statusTextCount").objectReferenceValue = statusTextCount;
            serializedView.ApplyModifiedPropertiesWithoutUndo();

            var serializedStatus = new SerializedObject(statusText);
            serializedStatus.FindProperty("m_text").stringValue = "Starting in";
            serializedStatus.ApplyModifiedPropertiesWithoutUndo();

            var serializedCount = new SerializedObject(statusTextCount);
            serializedCount.FindProperty("m_text").stringValue = "<color=#FFD33D>2</color>";
            serializedCount.ApplyModifiedPropertiesWithoutUndo();
        }

        private static RectTransform BuildSpectatorOverlay(
            Transform canvas,
            Transform hudRoot,
            TMP_FontAsset font)
        {
            var overlay = hudRoot.Find(SpectatorOverlayName);
            var legacyOverlay = canvas.Find(SpectatorOverlayName);
            if (overlay == null && legacyOverlay != null)
            {
                legacyOverlay.SetParent(hudRoot, false);
                overlay = legacyOverlay;
            }
            else if (overlay != null && legacyOverlay != null && legacyOverlay != overlay)
            {
                UnityEngine.Object.DestroyImmediate(legacyOverlay.gameObject);
            }

            GameObject overlayObject;
            if (overlay == null)
            {
                overlayObject = new GameObject(
                    SpectatorOverlayName,
                    typeof(RectTransform),
                    typeof(CanvasGroup));
                overlayObject.transform.SetParent(hudRoot, false);
            }
            else
            {
                overlayObject = overlay.gameObject;
                EnsureComponent<CanvasGroup>(overlayObject);
            }

            overlayObject.SetActive(true);
            overlayObject.transform.SetAsLastSibling();
            var overlayRect = overlayObject.GetComponent<RectTransform>();
            SetRect(
                overlayRect,
                new Vector2(0.5f, 0f),
                new Vector2(0.5f, 0f),
                new Vector2(0.5f, 0f),
                new Vector2(0f, 18f),
                new Vector2(500f, 190f));

            var group = overlayObject.GetComponent<CanvasGroup>();
            group.alpha = 1f;
            group.interactable = true;
            group.blocksRaycasts = true;
            group.ignoreParentGroups = false;

            DestroyChildren(overlayRect);
            var buttonSprite = AssetDatabase.LoadAssetAtPath<Sprite>(ArrowButtonSpritePath);
            var arrowSprite = AssetDatabase.LoadAssetAtPath<Sprite>(ArrowSpritePath);
            var stopSprite = AssetDatabase.LoadAssetAtPath<Sprite>(StopButtonSpritePath);
            var stopHighlightedSprite = AssetDatabase.LoadAssetAtPath<Sprite>(
                StopButtonHighlightedSpritePath);
            var stopPressedSprite = AssetDatabase.LoadAssetAtPath<Sprite>(StopButtonPressedSpritePath);
            var inviteSprite = AssetDatabase.LoadAssetAtPath<Sprite>(InviteButtonSpritePath);
            var inviteHighlightedSprite = AssetDatabase.LoadAssetAtPath<Sprite>(
                InviteButtonHighlightedSpritePath);
            var invitePressedSprite = AssetDatabase.LoadAssetAtPath<Sprite>(
                InviteButtonPressedSpritePath);

            CreateActionButton(
                overlayRect,
                "SpectatorStopButton",
                "Stop spectating",
                new Vector2(-112f, 158f),
                stopSprite,
                stopHighlightedSprite,
                stopPressedSprite,
                new Color32(232, 69, 86, 255),
                font);
            CreateActionButton(
                overlayRect,
                "SpectatorInviteButton",
                "Invite friends",
                new Vector2(112f, 158f),
                inviteSprite,
                inviteHighlightedSprite,
                invitePressedSprite,
                new Color32(73, 203, 58, 255),
                font);

            CreateArrowButton(
                overlayRect,
                "SpectatorPreviousButton",
                new Vector2(-174f, 62f),
                false,
                buttonSprite,
                arrowSprite,
                font);
            CreateArrowButton(
                overlayRect,
                "SpectatorNextButton",
                new Vector2(174f, 62f),
                true,
                buttonSprite,
                arrowSprite,
                font);
            CreateText(
                overlayRect,
                "SpectatorTitle",
                "Spectate",
                new Vector2(0f, 66f),
                new Vector2(240f, 54f),
                44f,
                32f,
                font,
                new Vector2(0.5f, 0f),
                new Vector2(0.5f, 0.5f),
                Color.white);
            CreateText(
                overlayRect,
                "SpectatorWatching",
                string.Empty,
                new Vector2(0f, 17f),
                new Vector2(250f, 24f),
                17f,
                13f,
                font,
                new Vector2(0.5f, 0f),
                new Vector2(0.5f, 0.5f),
                new Color32(220, 232, 248, 255));

            return overlayRect;
        }

        private static RectTransform BuildMatchCountdown(Transform hudRoot, TMP_FontAsset font)
        {
            var existing = hudRoot.Find(CountdownName);
            if (existing != null)
            {
                var existingRect = existing.GetComponent<RectTransform>();
                var existingView = EnsureComponent<MatchCountdownView>(existing.gameObject);
                var serializedExistingView = new SerializedObject(existingView);
                serializedExistingView.FindProperty("_canvasGroup").objectReferenceValue =
                    EnsureComponent<CanvasGroup>(existing.gameObject);
                serializedExistingView.FindProperty("_rootBackground").objectReferenceValue =
                    existing.GetComponent<Image>();
                serializedExistingView.FindProperty("_statusText").objectReferenceValue =
                    existing.Find("StatusText")?.GetComponent<TMP_Text>();
                serializedExistingView.FindProperty("_statusTextCount").objectReferenceValue =
                    existing.Find("StatusTextCount")?.GetComponent<TMP_Text>();
                var existingMapPanel = existing.Find("MapChosenPanel");
                serializedExistingView.FindProperty("_mapPanel").objectReferenceValue =
                    existingMapPanel != null ? existingMapPanel.gameObject : null;
                serializedExistingView.FindProperty("_mapThumbnail").objectReferenceValue =
                    existingMapPanel?.Find("Thumbnail")?.GetComponent<Image>();
                serializedExistingView.FindProperty("_mapNameText").objectReferenceValue =
                    existingMapPanel?.Find("MapName")?.GetComponent<TMP_Text>();
                var existingModePanel = existing.Find("ServerModePanel");
                serializedExistingView.FindProperty("_modePanel").objectReferenceValue =
                    existingModePanel != null ? existingModePanel.gameObject : null;
                serializedExistingView.ApplyModifiedPropertiesWithoutUndo();
                return existingRect;
            }

            var countdownObject = new GameObject(
                CountdownName,
                typeof(RectTransform),
                typeof(CanvasGroup),
                typeof(MatchCountdownView));
            countdownObject.transform.SetParent(hudRoot, false);
            countdownObject.transform.SetAsLastSibling();
            var countdownRect = countdownObject.GetComponent<RectTransform>();
            SetRect(
                countdownRect,
                Vector2.zero,
                Vector2.one,
                new Vector2(0.5f, 0.5f),
                Vector2.zero,
                Vector2.zero);

            var countdownGroup = countdownObject.GetComponent<CanvasGroup>();
            countdownGroup.alpha = 1f;
            countdownGroup.interactable = false;
            countdownGroup.blocksRaycasts = false;

            var statusText = CreateText(
                countdownRect,
                "StatusText",
                "Starting in",
                new Vector2(-46f, -66f),
                new Vector2(320f, 76f),
                48f,
                36f,
                font,
                new Vector2(0.5f, 1f),
                new Vector2(0.5f, 1f),
                Color.white);
            var statusTextCount = CreateText(
                countdownRect,
                "StatusTextCount",
                "<color=#FFD33D>2</color>",
                new Vector2(161f, -66f),
                new Vector2(74f, 76f),
                48f,
                36f,
                font,
                new Vector2(0.5f, 1f),
                new Vector2(0.5f, 1f),
                Color.white);

            var mapReferences = BuildMapChosenPanel(countdownRect, font);
            var modePanel = BuildModePanel(countdownRect, font);
            modePanel.gameObject.SetActive(false);

            var countdownView = countdownObject.GetComponent<MatchCountdownView>();
            var serializedView = new SerializedObject(countdownView);
            serializedView.FindProperty("_canvasGroup").objectReferenceValue = countdownGroup;
            serializedView.FindProperty("_rootBackground").objectReferenceValue = null;
            serializedView.FindProperty("_statusText").objectReferenceValue = statusText;
            serializedView.FindProperty("_statusTextCount").objectReferenceValue = statusTextCount;
            serializedView.FindProperty("_mapPanel").objectReferenceValue = mapReferences.Panel.gameObject;
            serializedView.FindProperty("_mapThumbnail").objectReferenceValue = mapReferences.Thumbnail;
            serializedView.FindProperty("_mapNameText").objectReferenceValue = mapReferences.MapName;
            serializedView.FindProperty("_modePanel").objectReferenceValue = modePanel.gameObject;
            serializedView.ApplyModifiedPropertiesWithoutUndo();

            // Spectate is always above the countdown/map presentation.
            var spectator = hudRoot.Find(SpectatorOverlayName);
            spectator?.SetAsLastSibling();
            return countdownRect;
        }

        private static MapViewReferences BuildMapChosenPanel(
            Transform parent,
            TMP_FontAsset font)
        {
            var cardSprite = AssetDatabase.LoadAssetAtPath<Sprite>(CardSpritePath);
            var navyPillSprite = AssetDatabase.LoadAssetAtPath<Sprite>(NavyPillSpritePath);
            var blueCardSprite = AssetDatabase.LoadAssetAtPath<Sprite>(BlueCardSpritePath);

            var panelObject = new GameObject(
                "MapChosenPanel",
                typeof(RectTransform),
                typeof(Image));
            panelObject.transform.SetParent(parent, false);
            var panelRect = panelObject.GetComponent<RectTransform>();
            SetRect(
                panelRect,
                new Vector2(0.5f, 1f),
                new Vector2(0.5f, 1f),
                new Vector2(0.5f, 1f),
                new Vector2(0f, -210f),
                new Vector2(340f, 196f));

            var panelImage = panelObject.GetComponent<Image>();
            panelImage.sprite = cardSprite;
            panelImage.type = cardSprite != null ? Image.Type.Sliced : Image.Type.Simple;
            panelImage.color = Color.white;
            panelImage.raycastTarget = false;

            CreateText(
                panelRect,
                "MapChosenLabel",
                "Map chosen",
                new Vector2(0f, 22f),
                new Vector2(300f, 38f),
                28f,
                22f,
                font,
                new Vector2(0.5f, 1f),
                new Vector2(0.5f, 0.5f),
                Color.white);

            var thumbnailObject = new GameObject(
                "Thumbnail",
                typeof(RectTransform),
                typeof(Image));
            thumbnailObject.transform.SetParent(panelRect, false);
            var thumbnailRect = thumbnailObject.GetComponent<RectTransform>();
            SetRect(
                thumbnailRect,
                new Vector2(0.5f, 0.5f),
                new Vector2(0.5f, 0.5f),
                new Vector2(0.5f, 0.5f),
                new Vector2(0f, 9f),
                new Vector2(320f, 150f));
            var thumbnail = thumbnailObject.GetComponent<Image>();
            thumbnail.color = new Color32(67, 157, 205, 255);
            thumbnail.preserveAspect = true;
            thumbnail.raycastTarget = false;

            var fallbackObject = new GameObject(
                "FallbackPlatform",
                typeof(RectTransform),
                typeof(Image));
            fallbackObject.transform.SetParent(thumbnailRect, false);
            var fallbackRect = fallbackObject.GetComponent<RectTransform>();
            SetRect(
                fallbackRect,
                new Vector2(0.5f, 0.5f),
                new Vector2(0.5f, 0.5f),
                new Vector2(0.5f, 0.5f),
                new Vector2(0f, 2f),
                new Vector2(176f, 82f));
            fallbackRect.localRotation = Quaternion.Euler(0f, 0f, -6f);
            var fallback = fallbackObject.GetComponent<Image>();
            fallback.sprite = blueCardSprite;
            fallback.type = blueCardSprite != null ? Image.Type.Sliced : Image.Type.Simple;
            fallback.color = new Color32(108, 203, 233, 235);
            fallback.raycastTarget = false;

            var nameBackgroundObject = new GameObject(
                "MapNameBackground",
                typeof(RectTransform),
                typeof(Image));
            nameBackgroundObject.transform.SetParent(panelRect, false);
            var nameBackgroundRect = nameBackgroundObject.GetComponent<RectTransform>();
            SetRect(
                nameBackgroundRect,
                new Vector2(0.5f, 0f),
                new Vector2(0.5f, 0f),
                new Vector2(0.5f, 0f),
                new Vector2(0f, 8f),
                new Vector2(320f, 44f));
            var nameBackground = nameBackgroundObject.GetComponent<Image>();
            nameBackground.sprite = navyPillSprite;
            nameBackground.type = navyPillSprite != null ? Image.Type.Sliced : Image.Type.Simple;
            nameBackground.color = Color.white;
            nameBackground.raycastTarget = false;

            var mapName = CreateText(
                panelRect,
                "MapName",
                "Sword Fight on the Heights",
                new Vector2(0f, 30f),
                new Vector2(300f, 38f),
                23f,
                18f,
                font,
                new Vector2(0.5f, 0f),
                new Vector2(0.5f, 0.5f),
                new Color32(255, 218, 62, 255));

            return new MapViewReferences(panelRect, thumbnail, mapName);
        }

        private static RectTransform BuildModePanel(Transform parent, TMP_FontAsset font)
        {
            var panelObject = new GameObject("ServerModePanel", typeof(RectTransform));
            panelObject.transform.SetParent(parent, false);
            var panelRect = panelObject.GetComponent<RectTransform>();
            SetRect(
                panelRect,
                new Vector2(0.5f, 1f),
                new Vector2(0.5f, 1f),
                new Vector2(0.5f, 1f),
                new Vector2(0f, -210f),
                new Vector2(500f, 196f));

            var names = new[] { "Solos", "Duos", "Squads" };
            var sprites = LoadModeSprites();
            for (var index = 0; index < names.Length; index++)
            {
                var cardObject = new GameObject(
                    $"Mode_{names[index]}",
                    typeof(RectTransform),
                    typeof(Image),
                    typeof(Button));
                cardObject.transform.SetParent(panelRect, false);
                var cardRect = cardObject.GetComponent<RectTransform>();
                SetRect(
                    cardRect,
                    new Vector2(0.5f, 1f),
                    new Vector2(0.5f, 1f),
                    new Vector2(0.5f, 1f),
                    new Vector2((index - 1) * 158f, -13f),
                    new Vector2(142f, 170f));
                var image = cardObject.GetComponent<Image>();
                image.sprite = sprites[index];
                image.type = Image.Type.Simple;
                image.preserveAspect = true;
                image.color = Color.white;
                image.raycastTarget = true;
                var button = cardObject.GetComponent<Button>();
                button.targetGraphic = image;
                button.navigation = new Navigation { mode = Navigation.Mode.None };
                ConfigureModeButtonColors(button);

                CreateText(
                    cardRect,
                    "Label",
                    names[index],
                    new Vector2(0f, 13f),
                    new Vector2(116f, 36f),
                    25f,
                    18f,
                    font,
                    new Vector2(0.5f, 0f),
                    new Vector2(0.5f, 0.5f),
                    Color.white);
                CreateText(
                    cardRect,
                    "Count",
                    "0",
                    new Vector2(56f, -8f),
                    new Vector2(34f, 28f),
                    17f,
                    13f,
                    font,
                    new Vector2(0.5f, 1f),
                    new Vector2(0.5f, 0.5f),
                    Color.white);
                var selectedMark = CreateText(
                    cardRect,
                    "SelectedMark",
                    "✓",
                    new Vector2(54f, 12f),
                    new Vector2(30f, 30f),
                    24f,
                    18f,
                    font,
                    new Vector2(0.5f, 0f),
                    new Vector2(0.5f, 0.5f),
                    new Color32(66, 224, 73, 255));
                selectedMark.gameObject.SetActive(index == 0);
            }

            return panelRect;
        }

        private static void RepairModePanel(Transform countdown, TMP_FontAsset font)
        {
            var existing = countdown.Find("ServerModePanel");
            RectTransform panel;
            if (existing == null)
            {
                panel = BuildModePanel(countdown, font);
            }
            else
            {
                panel = existing.GetComponent<RectTransform>();
                SetRect(
                    panel,
                    new Vector2(0.5f, 1f),
                    new Vector2(0.5f, 1f),
                    new Vector2(0.5f, 1f),
                    new Vector2(0f, -210f),
                    new Vector2(500f, 196f));

                var names = new[] { "Solos", "Duos", "Squads" };
                var sprites = LoadModeSprites();
                for (var index = 0; index < names.Length; index++)
                {
                    var card = panel.Find($"Mode_{names[index]}");
                    if (card == null)
                    {
                        throw new InvalidOperationException($"Mode_{names[index]} is missing.");
                    }

                    var cardRect = card.GetComponent<RectTransform>();
                    SetRect(
                        cardRect,
                        new Vector2(0.5f, 1f),
                        new Vector2(0.5f, 1f),
                        new Vector2(0.5f, 1f),
                        new Vector2((index - 1) * 158f, -13f),
                        new Vector2(142f, 170f));

                    var image = EnsureComponent<Image>(card.gameObject);
                    image.sprite = sprites[index];
                    image.type = Image.Type.Simple;
                    image.preserveAspect = true;
                    image.color = Color.white;
                    image.raycastTarget = true;
                    var button = EnsureComponent<Button>(card.gameObject);
                    button.targetGraphic = image;
                    button.navigation = new Navigation { mode = Navigation.Mode.None };
                    ConfigureModeButtonColors(button);
                    ConfigureModeCardText(card, font, index == 0);
                }
            }

            panel.gameObject.SetActive(false);
            var view = EnsureComponent<MatchCountdownView>(countdown.gameObject);
            var serializedView = new SerializedObject(view);
            serializedView.FindProperty("_modePanel").objectReferenceValue = panel.gameObject;
            serializedView.ApplyModifiedPropertiesWithoutUndo();
        }

        private static void ConfigureModeCardText(Transform card, TMP_FontAsset font, bool selected)
        {
            var label = card.Find("Label")?.GetComponent<TMP_Text>();
            if (label != null)
            {
                SetRect(
                    label.rectTransform,
                    new Vector2(0.5f, 0f),
                    new Vector2(0.5f, 0f),
                    new Vector2(0.5f, 0.5f),
                    new Vector2(0f, 13f),
                    new Vector2(116f, 36f));
                label.fontSizeMax = 25f;
                label.fontSizeMin = 18f;
            }

            var count = card.Find("Count")?.GetComponent<TMP_Text>();
            if (count != null)
            {
                SetRect(
                    count.rectTransform,
                    new Vector2(0.5f, 1f),
                    new Vector2(0.5f, 1f),
                    new Vector2(0.5f, 0.5f),
                    new Vector2(56f, -8f),
                    new Vector2(34f, 28f));
            }

            var mark = card.Find("SelectedMark")?.GetComponent<TMP_Text>();
            if (mark == null)
            {
                mark = CreateText(
                    card,
                    "SelectedMark",
                    "✓",
                    new Vector2(54f, 12f),
                    new Vector2(30f, 30f),
                    24f,
                    18f,
                    font,
                    new Vector2(0.5f, 0f),
                    new Vector2(0.5f, 0.5f),
                    new Color32(66, 224, 73, 255));
            }

            mark.gameObject.SetActive(selected);
        }

        private static Sprite[] LoadModeSprites()
        {
            return new[]
            {
                AssetDatabase.LoadAssetAtPath<Sprite>(SolosModeSpritePath),
                AssetDatabase.LoadAssetAtPath<Sprite>(DuosModeSpritePath),
                AssetDatabase.LoadAssetAtPath<Sprite>(TriosModeSpritePath)
            };
        }

        private static void ConfigureModeButtonColors(Button button)
        {
            var colors = button.colors;
            colors.normalColor = Color.white;
            colors.highlightedColor = new Color(1.08f, 1.08f, 1.08f, 1f);
            colors.pressedColor = new Color(0.78f, 0.9f, 1f, 1f);
            colors.selectedColor = Color.white;
            colors.disabledColor = new Color(0.55f, 0.58f, 0.66f, 0.75f);
            colors.colorMultiplier = 1f;
            colors.fadeDuration = 0.08f;
            button.transition = Selectable.Transition.ColorTint;
            button.colors = colors;
        }

        private static void ImportModeSprite(string assetPath)
        {
            AssetDatabase.ImportAsset(assetPath, ImportAssetOptions.ForceSynchronousImport);
            if (AssetImporter.GetAtPath(assetPath) is not TextureImporter importer)
            {
                throw new InvalidOperationException($"Mode sprite could not be imported: {assetPath}");
            }

            importer.textureType = TextureImporterType.Sprite;
            importer.spriteImportMode = SpriteImportMode.Single;
            importer.alphaIsTransparency = true;
            importer.mipmapEnabled = false;
            importer.sRGBTexture = true;
            importer.filterMode = FilterMode.Bilinear;
            importer.textureCompression = TextureImporterCompression.Uncompressed;
            importer.maxTextureSize = 1024;
            importer.SaveAndReimport();
        }

        private static void CreateArrowButton(
            Transform parent,
            string objectName,
            Vector2 anchoredPosition,
            bool pointsRight,
            Sprite buttonSprite,
            Sprite arrowSprite,
            TMP_FontAsset font)
        {
            var buttonObject = new GameObject(
                objectName,
                typeof(RectTransform),
                typeof(Image),
                typeof(Button));
            buttonObject.transform.SetParent(parent, false);
            var buttonRect = buttonObject.GetComponent<RectTransform>();
            SetRect(
                buttonRect,
                new Vector2(0.5f, 0f),
                new Vector2(0.5f, 0f),
                new Vector2(0.5f, 0.5f),
                anchoredPosition,
                new Vector2(72f, 72f));

            var image = buttonObject.GetComponent<Image>();
            image.sprite = buttonSprite;
            image.type = buttonSprite != null ? Image.Type.Sliced : Image.Type.Simple;
            image.color = Color.white;

            var button = buttonObject.GetComponent<Button>();
            button.targetGraphic = image;
            button.navigation = new Navigation { mode = Navigation.Mode.None };
            var colors = button.colors;
            colors.highlightedColor = new Color(0.92f, 0.97f, 1f, 1f);
            colors.pressedColor = new Color(0.72f, 0.84f, 1f, 1f);
            colors.selectedColor = colors.highlightedColor;
            colors.disabledColor = new Color(0.52f, 0.58f, 0.68f, 0.72f);
            colors.fadeDuration = 0.08f;
            button.colors = colors;

            if (arrowSprite == null)
            {
                CreateText(
                    buttonRect,
                    "Arrow",
                    pointsRight ? ">" : "<",
                    Vector2.zero,
                    new Vector2(48f, 48f),
                    44f,
                    34f,
                    font,
                    new Vector2(0.5f, 0.5f),
                    new Vector2(0.5f, 0.5f),
                    Color.white);
                return;
            }

            var arrowObject = new GameObject("Arrow", typeof(RectTransform), typeof(Image));
            arrowObject.transform.SetParent(buttonRect, false);
            var arrowRect = arrowObject.GetComponent<RectTransform>();
            SetRect(
                arrowRect,
                new Vector2(0.5f, 0.5f),
                new Vector2(0.5f, 0.5f),
                new Vector2(0.5f, 0.5f),
                Vector2.zero,
                new Vector2(48f, 48f));
            arrowRect.localScale = new Vector3(pointsRight ? 1f : -1f, 1f, 1f);
            var arrowImage = arrowObject.GetComponent<Image>();
            arrowImage.sprite = arrowSprite;
            arrowImage.preserveAspect = true;
            arrowImage.raycastTarget = false;
        }

        private static void CreateActionButton(
            Transform parent,
            string objectName,
            string label,
            Vector2 anchoredPosition,
            Sprite normalSprite,
            Sprite highlightedSprite,
            Sprite pressedSprite,
            Color fallbackColor,
            TMP_FontAsset font)
        {
            var buttonObject = new GameObject(
                objectName,
                typeof(RectTransform),
                typeof(Image),
                typeof(Button));
            buttonObject.transform.SetParent(parent, false);
            var rect = buttonObject.GetComponent<RectTransform>();
            SetRect(
                rect,
                new Vector2(0.5f, 0f),
                new Vector2(0.5f, 0f),
                new Vector2(0.5f, 0.5f),
                anchoredPosition,
                new Vector2(210f, 50f));

            var image = buttonObject.GetComponent<Image>();
            image.sprite = normalSprite;
            image.type = normalSprite != null ? Image.Type.Sliced : Image.Type.Simple;
            image.color = normalSprite != null ? Color.white : fallbackColor;

            var button = buttonObject.GetComponent<Button>();
            button.targetGraphic = image;
            button.transition = Selectable.Transition.SpriteSwap;
            button.spriteState = new SpriteState
            {
                highlightedSprite = highlightedSprite,
                pressedSprite = pressedSprite,
                selectedSprite = highlightedSprite,
                disabledSprite = normalSprite
            };
            button.navigation = new Navigation { mode = Navigation.Mode.None };

            CreateText(
                rect,
                "Label",
                label,
                Vector2.zero,
                new Vector2(194f, 42f),
                23f,
                17f,
                font,
                new Vector2(0.5f, 0.5f),
                new Vector2(0.5f, 0.5f),
                Color.white);
        }

        private static void BuildGameplayHudRoots(Transform hudRoot, TMP_FontAsset font)
        {
            var lobbyRoot = EnsureOwnershipRoot(hudRoot, LobbyHudRootName);
            var gameplayRoot = EnsureOwnershipRoot(hudRoot, GameplayHudRootName);
            MoveDirectChildren(hudRoot, lobbyRoot, LobbyHudSectionNames);

            BuildGameplayControlGuide(gameplayRoot, hudRoot, font);
            BuildGameplayAbilityHud(gameplayRoot, font);
            BuildKillFeedHud(gameplayRoot, font);
            BuildMatchPhaseHud(gameplayRoot, font);

            lobbyRoot.gameObject.SetActive(true);
            // Keep the ownership root enabled in edit mode so authored children can be previewed.
            // GameplayAbilityHudView disables it during Awake while the player is in the lobby.
            gameplayRoot.gameObject.SetActive(true);
        }

        private static RectTransform BuildGameplayControlGuide(
            Transform gameplayRoot,
            Transform hudRoot,
            TMP_FontAsset font)
        {
            var root = EnsureDirectHudRoot(gameplayRoot, GameplayControlGuideName);
            SetRect(
                root,
                new Vector2(1f, 0f),
                new Vector2(1f, 0f),
                new Vector2(1f, 0f),
                new Vector2(-26f, 210f),
                new Vector2(190f, 196f));

            var sourceRoot = FindDescendant(hudRoot, "HUD_ControlHintsPanel");
            string[] rowNames =
            {
                "Control_Punch",
                "Control_Grab",
                "Control_Lift",
                "Control_Jump",
                "Control_Ability",
                "Control_Emote"
            };
            string[] keys = { string.Empty, string.Empty, string.Empty, string.Empty, "Q", "G" };
            string[] actions = { string.Empty, string.Empty, string.Empty, string.Empty, "Ability", "Emote" };
            var hintGradient = AssetDatabase.LoadAssetAtPath<Sprite>(ControlHintGradientSpritePath);

            for (var index = 0; index < rowNames.Length; index++)
            {
                var row = root.Find(rowNames[index]) as RectTransform;
                if (row == null)
                {
                    Transform source = null;
                    if (sourceRoot != null)
                    {
                        source = index < 4
                            ? sourceRoot.Find(rowNames[index])
                            : sourceRoot.Find(index == 4 ? "Control_Lift" : "Control_Jump");
                    }

                    if (source != null)
                    {
                        var clone = UnityEngine.Object.Instantiate(source.gameObject, root, false);
                        clone.name = rowNames[index];
                        row = clone.GetComponent<RectTransform>();
                    }
                    else
                    {
                        row = BuildControlRow(root, rowNames[index], keys[index], actions[index], font);
                    }
                }

                if (index >= 4)
                {
                    ConfigureControlRowText(row, keys[index], actions[index], font);
                }

                SetRect(
                    row,
                    new Vector2(0.5f, 0.5f),
                    new Vector2(0.5f, 0.5f),
                    new Vector2(0.5f, 0.5f),
                    new Vector2(0f, 84f - index * 32f),
                    new Vector2(190f, 28f));
                var rowBackground = EnsureComponent<Image>(row.gameObject);
                rowBackground.sprite = hintGradient;
                rowBackground.type = Image.Type.Simple;
                rowBackground.color = Color.white;
                rowBackground.raycastTarget = false;
                row.localScale = Vector3.one * 1.25f;
                row.gameObject.SetActive(true);
            }

            root.gameObject.SetActive(false);
            return root;
        }

        private static RectTransform BuildControlRow(
            Transform parent,
            string objectName,
            string key,
            string action,
            TMP_FontAsset font)
        {
            var rowObject = new GameObject(objectName, typeof(RectTransform));
            rowObject.transform.SetParent(parent, false);
            var row = rowObject.GetComponent<RectTransform>();
            var keyBackground = new GameObject("Key", typeof(RectTransform), typeof(Image));
            keyBackground.transform.SetParent(row, false);
            var keyRect = keyBackground.GetComponent<RectTransform>();
            SetRect(
                keyRect,
                new Vector2(0.5f, 0.5f),
                new Vector2(0.5f, 0.5f),
                new Vector2(0.5f, 0.5f),
                new Vector2(-38f, 0f),
                new Vector2(38f, 24f));
            keyBackground.GetComponent<Image>().color = new Color32(20, 48, 78, 255);
            CreateText(
                keyBackground.transform,
                "Label",
                key,
                Vector2.zero,
                new Vector2(34f, 22f),
                16f,
                12f,
                font,
                new Vector2(0.5f, 0.5f),
                new Vector2(0.5f, 0.5f),
                Color.white);
            CreateText(
                row,
                "Action",
                action,
                new Vector2(25f, 0f),
                new Vector2(88f, 26f),
                17f,
                12f,
                font,
                new Vector2(0.5f, 0.5f),
                new Vector2(0.5f, 0.5f),
                Color.white);
            return row;
        }

        private static void ConfigureControlRowText(
            Transform row,
            string key,
            string action,
            TMP_FontAsset font)
        {
            var labels = row.GetComponentsInChildren<TMP_Text>(true);
            if (labels.Length < 2)
            {
                DestroyChildren(row);
                BuildControlRowContents(row, key, action, font);
                return;
            }

            labels[0].text = key;
            labels[labels.Length - 1].text = action;
        }

        private static void BuildControlRowContents(
            Transform row,
            string key,
            string action,
            TMP_FontAsset font)
        {
            var temporary = BuildControlRow(row.parent, "ControlRow_Temporary", key, action, font);
            while (temporary.childCount > 0)
            {
                temporary.GetChild(0).SetParent(row, false);
            }

            UnityEngine.Object.DestroyImmediate(temporary.gameObject);
        }

        private static RectTransform BuildGameplayAbilityHud(Transform gameplayRoot, TMP_FontAsset font)
        {
            var isNewRoot = gameplayRoot.Find(GameplayAbilityHudName) == null;
            var root = EnsureDirectHudRoot(gameplayRoot, GameplayAbilityHudName);
            var canvasGroup = EnsureComponent<CanvasGroup>(root.gameObject);
            canvasGroup.alpha = 1f;
            canvasGroup.interactable = false;
            canvasGroup.blocksRaycasts = false;
            var existingBackground = root.GetComponent<Image>();
            var background = existingBackground != null
                ? existingBackground
                : root.gameObject.AddComponent<Image>();
            if (existingBackground == null)
            {
                background.color = new Color32(66, 42, 117, 242);
            }

            background.raycastTarget = false;
            if (isNewRoot)
            {
                SetRect(
                    root,
                    new Vector2(1f, 0f),
                    new Vector2(1f, 0f),
                    new Vector2(1f, 0f),
                    new Vector2(-26f, 24f),
                    new Vector2(156f, 176f));
            }

            var isNewIcon = root.Find("AbilityIcon") == null;
            var icon = EnsureImageChild(root, "AbilityIcon");
            if (isNewIcon)
            {
                SetRect(
                    icon.rectTransform,
                    new Vector2(0.5f, 1f),
                    new Vector2(0.5f, 1f),
                    new Vector2(0.5f, 1f),
                    new Vector2(0f, -10f),
                    new Vector2(128f, 118f));
                icon.color = new Color32(193, 156, 255, 255);
            }

            DestroyChildIfExists(root, "CooldownOverlay");
            DestroyChildIfExists(root, "CooldownText");

            if (root.Find("AbilityName") == null)
            {
                EnsureTextChild(
                    root,
                    "AbilityName",
                    "Ability",
                    new Vector2(0f, 21f),
                    new Vector2(140f, 42f),
                    25f,
                    17f,
                    font);
            }

            var isNewKeyBadge = root.Find("AbilityKey") == null;
            var keyBadge = EnsureImageChild(root, "AbilityKey");
            if (isNewKeyBadge)
            {
                SetRect(
                    keyBadge.rectTransform,
                    new Vector2(1f, 1f),
                    new Vector2(1f, 1f),
                    new Vector2(1f, 1f),
                    new Vector2(-4f, -4f),
                    new Vector2(42f, 42f));
                keyBadge.color = new Color32(15, 34, 75, 255);
            }

            if (keyBadge.transform.Find("Label") == null)
            {
                EnsureTextChild(
                    keyBadge.transform,
                    "Label",
                    "Q",
                    Vector2.zero,
                    new Vector2(38f, 38f),
                    24f,
                    18f,
                    font);
            }

            root.gameObject.SetActive(true);
            return root;
        }

        private static RectTransform BuildKillFeedHud(Transform gameplayRoot, TMP_FontAsset font)
        {
            var root = EnsureDirectHudRoot(gameplayRoot, KillFeedHudName);
            var backgroundSprite = AssetDatabase.LoadAssetAtPath<Sprite>(NavyPillSpritePath);
            var actionIconSprite = AssetDatabase.LoadAssetAtPath<Sprite>(KillFeedActionIconSpritePath);
            SetRect(
                root,
                Vector2.one,
                Vector2.one,
                Vector2.one,
                new Vector2(-24f, -24f),
                new Vector2(430f, 220f));
            for (var index = 0; index < 5; index++)
            {
                var row = root.Find($"KillFeedEntry_{index}") as RectTransform;
                if (row == null)
                {
                    var rowObject = new GameObject(
                        $"KillFeedEntry_{index}",
                        typeof(RectTransform),
                        typeof(CanvasGroup),
                        typeof(Image));
                    rowObject.transform.SetParent(root, false);
                    row = rowObject.GetComponent<RectTransform>();
                }

                SetRect(
                    row,
                    Vector2.one,
                    Vector2.one,
                    Vector2.one,
                    new Vector2(0f, -index * 44f),
                    new Vector2(0f, 38f));
                var group = EnsureComponent<CanvasGroup>(row.gameObject);
                group.alpha = 0f;
                group.interactable = false;
                group.blocksRaycasts = false;
                var image = EnsureComponent<Image>(row.gameObject);
                image.sprite = backgroundSprite;
                image.type = backgroundSprite != null ? Image.Type.Sliced : Image.Type.Simple;
                image.color = backgroundSprite != null
                    ? Color.white
                    : new Color32(31, 58, 87, 235);
                image.raycastTarget = false;
                DestroyChildIfExists(row, "Label");

                var layout = EnsureComponent<HorizontalLayoutGroup>(row.gameObject);
                layout.padding = new RectOffset(12, 12, 3, 3);
                layout.spacing = 6f;
                layout.childAlignment = TextAnchor.MiddleRight;
                layout.childControlWidth = true;
                layout.childControlHeight = true;
                layout.childForceExpandWidth = false;
                layout.childForceExpandHeight = false;
                var fitter = EnsureComponent<ContentSizeFitter>(row.gameObject);
                fitter.horizontalFit = ContentSizeFitter.FitMode.PreferredSize;
                fitter.verticalFit = ContentSizeFitter.FitMode.Unconstrained;

                var killerName = EnsureKillFeedText(
                    row,
                    "KillerName",
                    new Color32(255, 211, 65, 255),
                    font);
                var actionIcon = EnsureImageChild(row, "ActionIcon");
                actionIcon.sprite = actionIconSprite;
                actionIcon.color = Color.white;
                actionIcon.preserveAspect = true;
                var actionIconLayout = EnsureComponent<LayoutElement>(actionIcon.gameObject);
                actionIconLayout.minWidth = 24f;
                actionIconLayout.preferredWidth = 24f;
                actionIconLayout.minHeight = 24f;
                actionIconLayout.preferredHeight = 24f;
                actionIconLayout.flexibleWidth = 0f;
                actionIconLayout.flexibleHeight = 0f;
                var victimName = EnsureKillFeedText(
                    row,
                    "VictimName",
                    new Color32(255, 101, 117, 255),
                    font);
                var outcomeText = EnsureKillFeedText(
                    row,
                    "OutcomeText",
                    new Color32(216, 229, 240, 255),
                    font);

                killerName.transform.SetSiblingIndex(0);
                actionIcon.transform.SetSiblingIndex(1);
                victimName.transform.SetSiblingIndex(2);
                outcomeText.transform.SetSiblingIndex(3);
            }

            root.gameObject.SetActive(false);
            return root;
        }

        private static TMP_Text EnsureKillFeedText(
            Transform row,
            string objectName,
            Color color,
            TMP_FontAsset font)
        {
            var text = row.Find(objectName)?.GetComponent<TMP_Text>();
            if (text == null)
            {
                text = CreateText(
                    row,
                    objectName,
                    string.Empty,
                    Vector2.zero,
                    Vector2.zero,
                    19f,
                    13f,
                    font,
                    new Vector2(0.5f, 0.5f),
                    new Vector2(0.5f, 0.5f),
                    color);
            }

            if (font != null)
            {
                text.font = font;
            }

            text.text = string.Empty;
            text.fontStyle = FontStyles.Bold;
            text.fontSize = 19f;
            text.enableAutoSizing = false;
            text.alignment = TextAlignmentOptions.Midline;
            text.color = color;
            text.richText = false;
            text.textWrappingMode = TextWrappingModes.NoWrap;
            text.overflowMode = TextOverflowModes.Overflow;
            text.raycastTarget = false;
            return text;
        }

        private static RectTransform BuildMatchPhaseHud(Transform gameplayRoot, TMP_FontAsset font)
        {
            var root = EnsureDirectHudRoot(gameplayRoot, MatchPhaseHudName);
            SetRect(
                root,
                Vector2.zero,
                Vector2.one,
                new Vector2(0.5f, 0.5f),
                Vector2.zero,
                Vector2.zero);
            EnsureTextChild(
                root,
                "Round",
                "Round 1",
                new Vector2(0f, -55f),
                new Vector2(600f, 52f),
                38f,
                24f,
                font,
                new Vector2(0.5f, 1f));
            EnsureTextChild(
                root,
                "MapName",
                "Map",
                new Vector2(0f, -98f),
                new Vector2(600f, 40f),
                25f,
                17f,
                font,
                new Vector2(0.5f, 1f));
            var warning = EnsureTextChild(
                root,
                "PhaseWarning",
                string.Empty,
                new Vector2(0f, -140f),
                new Vector2(800f, 40f),
                25f,
                17f,
                font,
                new Vector2(0.5f, 1f));
            warning.color = new Color32(255, 207, 68, 255);

            var banner = root.Find("PhaseBanner") as RectTransform;
            if (banner == null)
            {
                var bannerObject = new GameObject(
                    "PhaseBanner",
                    typeof(RectTransform),
                    typeof(Image));
                bannerObject.transform.SetParent(root, false);
                banner = bannerObject.GetComponent<RectTransform>();
            }

            SetRect(
                banner,
                new Vector2(0.12f, 0.66f),
                new Vector2(0.88f, 0.66f),
                new Vector2(0.5f, 0.5f),
                Vector2.zero,
                new Vector2(0f, 94f));
            var bannerImage = EnsureComponent<Image>(banner.gameObject);
            bannerImage.color = new Color(0f, 0f, 0f, 0f);
            bannerImage.raycastTarget = false;
            var bannerLabel = EnsureTextChild(
                banner,
                "Label",
                string.Empty,
                Vector2.zero,
                Vector2.zero,
                56f,
                24f,
                font);
            bannerLabel.rectTransform.anchorMin = Vector2.zero;
            bannerLabel.rectTransform.anchorMax = Vector2.one;
            bannerLabel.rectTransform.offsetMin = new Vector2(14f, 0f);
            bannerLabel.rectTransform.offsetMax = new Vector2(-14f, 0f);
            root.gameObject.SetActive(false);
            return root;
        }

        private static RectTransform EnsureDirectHudRoot(Transform hudRoot, string objectName)
        {
            var existing = hudRoot.Find(objectName);
            var legacy = hudRoot.parent != null ? hudRoot.parent.Find(objectName) : null;
            if (existing == null && legacy != null)
            {
                legacy.SetParent(hudRoot, false);
                existing = legacy;
            }

            if (existing == null)
            {
                var rootObject = new GameObject(objectName, typeof(RectTransform));
                rootObject.transform.SetParent(hudRoot, false);
                existing = rootObject.transform;
            }

            var rect = existing as RectTransform;
            if (rect == null)
            {
                throw new InvalidOperationException(
                    $"{objectName} must use a RectTransform under {hudRoot.name}.");
            }

            return rect;
        }

        private static RectTransform EnsureOwnershipRoot(Transform hudRoot, string objectName)
        {
            var root = EnsureDirectHudRoot(hudRoot, objectName);
            SetRect(
                root,
                Vector2.zero,
                Vector2.one,
                new Vector2(0.5f, 0.5f),
                Vector2.zero,
                Vector2.zero);
            return root;
        }

        private static void MoveDirectChildren(
            Transform source,
            Transform destination,
            string[] childNames)
        {
            for (var index = 0; index < childNames.Length; index++)
            {
                var child = source.Find(childNames[index]);
                if (child != null && child != destination)
                {
                    child.SetParent(destination, false);
                }
            }
        }

        private static Transform FindDescendant(Transform parent, string objectName)
        {
            var transforms = parent.GetComponentsInChildren<Transform>(true);
            for (var index = 0; index < transforms.Length; index++)
            {
                if (transforms[index].name == objectName)
                {
                    return transforms[index];
                }
            }

            return null;
        }

        private static Image EnsureImageChild(Transform parent, string objectName)
        {
            var child = parent.Find(objectName);
            if (child == null)
            {
                var childObject = new GameObject(objectName, typeof(RectTransform), typeof(Image));
                childObject.transform.SetParent(parent, false);
                child = childObject.transform;
            }

            var image = EnsureComponent<Image>(child.gameObject);
            image.raycastTarget = false;
            return image;
        }

        private static TextMeshProUGUI EnsureTextChild(
            Transform parent,
            string objectName,
            string value,
            Vector2 anchoredPosition,
            Vector2 size,
            float maximumFontSize,
            float minimumFontSize,
            TMP_FontAsset font,
            Vector2? anchor = null)
        {
            var existing = parent.Find(objectName)?.GetComponent<TextMeshProUGUI>();
            if (existing == null)
            {
                return CreateText(
                    parent,
                    objectName,
                    value,
                    anchoredPosition,
                    size,
                    maximumFontSize,
                    minimumFontSize,
                    font,
                    anchor ?? new Vector2(0.5f, 0.5f),
                    new Vector2(0.5f, 0.5f),
                    Color.white);
            }

            if (font != null)
            {
                existing.font = font;
            }

            existing.text = value;
            existing.fontStyle = FontStyles.Bold;
            existing.enableAutoSizing = true;
            existing.fontSizeMax = maximumFontSize;
            existing.fontSizeMin = minimumFontSize;
            existing.alignment = TextAlignmentOptions.Center;
            existing.raycastTarget = false;
            SetRect(
                existing.rectTransform,
                anchor ?? new Vector2(0.5f, 0.5f),
                anchor ?? new Vector2(0.5f, 0.5f),
                new Vector2(0.5f, 0.5f),
                anchoredPosition,
                size);
            return existing;
        }

        private static bool HasAllGameplayHudRoots(Transform hudRoot)
        {
            var lobbyRoot = hudRoot.Find(LobbyHudRootName);
            var gameplayRoot = hudRoot.Find(GameplayHudRootName);
            if (lobbyRoot == null || gameplayRoot == null)
            {
                return false;
            }

            for (var index = 0; index < LobbyHudSectionNames.Length; index++)
            {
                if (lobbyRoot.Find(LobbyHudSectionNames[index]) == null)
                {
                    return false;
                }
            }

            var controlGuide = gameplayRoot.Find(GameplayControlGuideName);
            var abilityHud = gameplayRoot.Find(GameplayAbilityHudName);
            var killFeed = gameplayRoot.Find(KillFeedHudName);
            var matchPhase = gameplayRoot.Find(MatchPhaseHudName);
            if (controlGuide == null || abilityHud == null || killFeed == null || matchPhase == null ||
                abilityHud.Find("AbilityIcon") == null || abilityHud.Find("AbilityName") == null ||
                abilityHud.Find("AbilityKey") == null || abilityHud.Find("CooldownOverlay") != null ||
                abilityHud.Find("CooldownText") != null)
            {
                return false;
            }

            for (var index = 0; index < 6; index++)
            {
                string[] controlNames =
                {
                    "Control_Punch",
                    "Control_Grab",
                    "Control_Lift",
                    "Control_Jump",
                    "Control_Ability",
                    "Control_Emote"
                };
                if (controlGuide.Find(controlNames[index])?.GetComponent<Image>() == null)
                {
                    return false;
                }
            }

            for (var index = 0; index < 5; index++)
            {
                var entry = killFeed.Find($"KillFeedEntry_{index}");
                if (entry == null || entry.Find("KillerName") == null ||
                    entry.Find("ActionIcon") == null || entry.Find("VictimName") == null ||
                    entry.Find("OutcomeText") == null)
                {
                    return false;
                }
            }

            return true;
        }

        private static void ValidateGameplayHudRoots(Transform hudRoot)
        {
            if (!HasAllGameplayHudRoots(hudRoot))
            {
                throw new InvalidOperationException(
                    "Lobby and gameplay HUD sections must be direct children of their owner roots.");
            }

            var gameplayRoot = hudRoot.Find(GameplayHudRootName);
            RequireComponent<CanvasGroup>(gameplayRoot.Find(GameplayAbilityHudName));
            RequireComponent<Image>(gameplayRoot.Find($"{GameplayAbilityHudName}/AbilityIcon"));
            RequireComponent<TMP_Text>(gameplayRoot.Find($"{GameplayAbilityHudName}/AbilityName"));
            RequireComponent<Image>(gameplayRoot.Find($"{GameplayAbilityHudName}/AbilityKey"));
            if (gameplayRoot.Find($"{GameplayAbilityHudName}/CooldownOverlay") != null ||
                gameplayRoot.Find($"{GameplayAbilityHudName}/CooldownText") != null)
            {
                throw new InvalidOperationException(
                    "GameplayAbilityHud must express cooldown through AbilityIcon alpha only.");
            }

            string[] controlNames =
            {
                "Control_Punch",
                "Control_Grab",
                "Control_Lift",
                "Control_Jump",
                "Control_Ability",
                "Control_Emote"
            };
            for (var index = 0; index < controlNames.Length; index++)
            {
                RequireComponent<Image>(
                    gameplayRoot.Find($"{GameplayControlGuideName}/{controlNames[index]}"));
            }

            for (var index = 0; index < 5; index++)
            {
                var entry = gameplayRoot.Find($"{KillFeedHudName}/KillFeedEntry_{index}");
                RequireComponent<CanvasGroup>(entry);
                RequireComponent<HorizontalLayoutGroup>(entry);
                RequireComponent<ContentSizeFitter>(entry);
                RequireComponent<TMP_Text>(entry?.Find("KillerName"));
                RequireComponent<Image>(entry?.Find("ActionIcon"));
                RequireComponent<TMP_Text>(entry?.Find("VictimName"));
                RequireComponent<TMP_Text>(entry?.Find("OutcomeText"));
            }

            RequireComponent<TMP_Text>(gameplayRoot.Find($"{MatchPhaseHudName}/Round"));
            RequireComponent<TMP_Text>(gameplayRoot.Find($"{MatchPhaseHudName}/MapName"));
            RequireComponent<TMP_Text>(gameplayRoot.Find($"{MatchPhaseHudName}/PhaseWarning"));
            RequireComponent<Image>(gameplayRoot.Find($"{MatchPhaseHudName}/PhaseBanner"));
        }

        private static TextMeshProUGUI CreateText(
            Transform parent,
            string objectName,
            string value,
            Vector2 anchoredPosition,
            Vector2 size,
            float maximumFontSize,
            float minimumFontSize,
            TMP_FontAsset font,
            Vector2 anchor,
            Vector2 pivot,
            Color color)
        {
            var textObject = new GameObject(
                objectName,
                typeof(RectTransform),
                typeof(TextMeshProUGUI));
            textObject.transform.SetParent(parent, false);
            var rect = textObject.GetComponent<RectTransform>();
            SetRect(rect, anchor, anchor, pivot, anchoredPosition, size);

            var text = textObject.GetComponent<TextMeshProUGUI>();
            if (font != null)
            {
                text.font = font;
            }

            text.text = value;
            text.alignment = TextAlignmentOptions.Center;
            text.fontStyle = FontStyles.Bold;
            text.enableAutoSizing = true;
            text.fontSizeMax = maximumFontSize;
            text.fontSizeMin = minimumFontSize;
            text.color = color;
            text.outlineColor = new Color32(10, 22, 51, 242);
            text.outlineWidth = 0.16f;
            text.raycastTarget = false;
            return text;
        }

        private static void SetRect(
            RectTransform rect,
            Vector2 anchorMin,
            Vector2 anchorMax,
            Vector2 pivot,
            Vector2 anchoredPosition,
            Vector2 size)
        {
            rect.anchorMin = anchorMin;
            rect.anchorMax = anchorMax;
            rect.pivot = pivot;
            rect.anchoredPosition = anchoredPosition;
            rect.sizeDelta = size;
            rect.localScale = Vector3.one;
        }

        private static void DestroyChildren(Transform parent)
        {
            for (var index = parent.childCount - 1; index >= 0; index--)
            {
                UnityEngine.Object.DestroyImmediate(parent.GetChild(index).gameObject);
            }
        }

        private static void DestroyChildIfExists(Transform parent, string childName)
        {
            var child = parent.Find(childName);
            if (child != null)
            {
                UnityEngine.Object.DestroyImmediate(child.gameObject);
            }
        }

        private static T EnsureComponent<T>(GameObject target) where T : Component
        {
            var component = target.GetComponent<T>();
            return component != null ? component : target.AddComponent<T>();
        }

        private static void ValidateHierarchy(
            Transform hudRoot,
            RectTransform spectatorOverlay,
            RectTransform countdown)
        {
            ValidateSpectatorHierarchy(hudRoot, spectatorOverlay);

            if (countdown.parent != hudRoot)
            {
                throw new InvalidOperationException(
                    $"{CountdownName} must be a direct child of {HudRootName}.");
            }

            var mapPanel = countdown.Find("MapChosenPanel");
            RequireComponent<Image>(mapPanel);
            RequireComponent<Image>(mapPanel?.Find("Thumbnail"));
            RequireComponent<TMP_Text>(mapPanel?.Find("MapName"));
        }

        private static void ValidateSpectatorHierarchy(
            Transform hudRoot,
            RectTransform spectatorOverlay)
        {
            if (spectatorOverlay.parent != hudRoot)
            {
                throw new InvalidOperationException(
                    $"{SpectatorOverlayName} must be a direct child of {HudRootName}.");
            }

            var spectatorGroup = spectatorOverlay.GetComponent<CanvasGroup>();
            if (spectatorGroup == null || spectatorGroup.alpha < 0.99f ||
                !spectatorGroup.interactable || !spectatorGroup.blocksRaycasts)
            {
                throw new InvalidOperationException(
                    $"{SpectatorOverlayName} must be visible and interactive in the prefab.");
            }

            RequireComponent<Button>(spectatorOverlay.Find("SpectatorPreviousButton"));
            RequireComponent<Button>(spectatorOverlay.Find("SpectatorNextButton"));
            RequireComponent<Button>(spectatorOverlay.Find("SpectatorStopButton"));
            RequireComponent<Button>(spectatorOverlay.Find("SpectatorInviteButton"));
            RequireComponent<TMP_Text>(spectatorOverlay.Find("SpectatorTitle"));
        }

        private static void RequireComponent<T>(Transform target) where T : Component
        {
            if (target == null || target.GetComponent<T>() == null)
            {
                throw new InvalidOperationException(
                    $"HUD element is missing required component {typeof(T).Name}.");
            }
        }

        private sealed class MapViewReferences
        {
            public MapViewReferences(
                RectTransform panel,
                Image thumbnail,
                TMP_Text mapName)
            {
                Panel = panel;
                Thumbnail = thumbnail;
                MapName = mapName;
            }

            public RectTransform Panel { get; }
            public Image Thumbnail { get; }
            public TMP_Text MapName { get; }
        }
    }
}
