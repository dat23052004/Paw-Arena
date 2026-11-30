using System;
using System.Collections.Generic;
using PawArena.Core.Match;
using PawArena.UI.Navigation;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace PawArena.UI.Hud
{
    /// <summary>Displays server-selected match data without making matchmaking decisions.</summary>
    [DisallowMultipleComponent]
    public sealed class MatchCountdownView : MonoBehaviour
    {
        private const string RuntimeObjectName = "MatchCountdown";
        private const string HudRootName = "HUDRoot";
        private const string ModalDimmerName = "ModalDimmer";
        private const string ModalLayerName = "ModalLayer";
        private const int InitialMapPreviewSeconds = 4;
        private const int FinalMapPreviewStartsAtSeconds = 5;

        private static readonly MatchMode[] DisplayModes =
        {
            MatchMode.Solos,
            MatchMode.Duos,
            MatchMode.Squads
        };

        [SerializeField] private CanvasGroup _canvasGroup = null;
        [SerializeField] private Image _rootBackground = null;
        [SerializeField] private TMP_Text _statusText = null;
        [SerializeField] private TMP_Text _statusTextCount = null;
        [SerializeField] private GameObject _mapPanel = null;
        [SerializeField] private Image _mapThumbnail = null;
        [SerializeField] private TMP_Text _mapNameText = null;
        [SerializeField] private GameObject _modePanel = null;

        private readonly Image[] _modeCards = new Image[3];
        private readonly Button[] _modeButtons = new Button[3];
        private readonly TMP_Text[] _modeLabels = new TMP_Text[3];
        private readonly TMP_Text[] _modeCounts = new TMP_Text[3];
        private readonly TMP_Text[] _modeSelectedMarks = new TMP_Text[3];
        private Image _fallbackMapArt;
        private bool _dynamicPresentationIsolated;
        private MatchMode _thirdDisplayMode = MatchMode.Squads;

        /// <summary>Raised when the player submits a vote intent for server validation.</summary>
        public event Action<MatchMode> ModeVoteRequested;

        /// <summary>Creates the fallback countdown presentation under an existing UI root.</summary>
        public static MatchCountdownView CreateRuntime(Transform parent)
        {
            if (parent == null)
            {
                return null;
            }

            parent = ResolveHudRoot(parent);

            var countdownObject = new GameObject(
                RuntimeObjectName,
                typeof(RectTransform),
                typeof(CanvasRenderer),
                typeof(CanvasGroup),
                typeof(Image));
            countdownObject.SetActive(false);
            var countdownTransform = countdownObject.GetComponent<RectTransform>();
            countdownTransform.SetParent(parent, false);
            countdownTransform.anchorMin = Vector2.zero;
            countdownTransform.anchorMax = Vector2.one;
            countdownTransform.pivot = new Vector2(0.5f, 0.5f);
            countdownTransform.anchoredPosition = Vector2.zero;
            countdownTransform.sizeDelta = Vector2.zero;

            var background = countdownObject.GetComponent<Image>();
            background.color = Color.clear;
            background.raycastTarget = false;

            var statusObject = new GameObject(
                "StatusText",
                typeof(RectTransform),
                typeof(CanvasRenderer),
                typeof(TextMeshProUGUI));
            var statusTransform = statusObject.GetComponent<RectTransform>();
            statusTransform.SetParent(countdownTransform, false);
            statusTransform.anchorMin = new Vector2(0.5f, 1f);
            statusTransform.anchorMax = new Vector2(0.5f, 1f);
            statusTransform.pivot = new Vector2(0.5f, 1f);
            statusTransform.anchoredPosition = new Vector2(0f, -18f);
            statusTransform.sizeDelta = new Vector2(650f, 82f);

            var statusText = statusObject.GetComponent<TextMeshProUGUI>();
            statusText.font = TMP_Settings.defaultFontAsset;
            statusText.fontSize = 42f;
            statusText.fontStyle = FontStyles.Bold;
            statusText.alignment = TextAlignmentOptions.Center;
            statusText.color = Color.white;
            statusText.raycastTarget = false;

            var countdownView = countdownObject.AddComponent<MatchCountdownView>();
            countdownObject.SetActive(true);
            return countdownView;
        }

        private static Transform ResolveHudRoot(Transform parent)
        {
            var root = parent.Find(HudRootName);
            return root != null ? root : parent;
        }

        private void Awake()
        {
            PreparePresentation();
            Hide();
        }

        private void OnEnable() => PreparePresentation();

        private void OnDisable() => UnbindModeButtonListeners();

        /// <summary>Shows the current authoritative match assignment.</summary>
        public void ShowCountdown(string mapName, int participantCount, int seconds)
        {
            ShowCountdown(
                mapName,
                null,
                new Color(0.18f, 0.62f, 0.9f, 1f),
                participantCount,
                seconds,
                false,
                MatchMode.Solos,
                null,
                null);
        }

        /// <summary>Shows map art and the mode already selected by the authoritative server.</summary>
        public void ShowCountdown(
            string mapName,
            Sprite thumbnail,
            Color thumbnailTint,
            int participantCount,
            int seconds,
            bool showModes,
            MatchMode selectedMode,
            IReadOnlyList<MatchMode> supportedModes,
            MatchModeVoteState voteState = null)
        {
            PreparePresentation();
            var modeVotingVisible = ShouldShowModeVoting(showModes, seconds);
            SetRootBackgroundVisible(true);
            SetVisible(true, modeVotingVisible);
            RuntimeUiState.SetText(_statusText, "Starting in");
            RuntimeUiState.SetText(
                _statusTextCount,
                $"<color=#FFD33D>{Mathf.Max(0, seconds)}</color>");

            RuntimeUiState.SetActive(_mapPanel, !modeVotingVisible);
            RuntimeUiState.SetText(
                _mapNameText,
                string.IsNullOrWhiteSpace(mapName) ? "Unknown Map" : mapName);

            if (_mapThumbnail != null)
            {
                if (_mapThumbnail.sprite != thumbnail)
                {
                    _mapThumbnail.sprite = thumbnail;
                }

                var thumbnailColor = thumbnail == null ? thumbnailTint : Color.white;
                if (_mapThumbnail.color != thumbnailColor)
                {
                    _mapThumbnail.color = thumbnailColor;
                }

                var preserveAspect = thumbnail != null;
                if (_mapThumbnail.preserveAspect != preserveAspect)
                {
                    _mapThumbnail.preserveAspect = preserveAspect;
                }
            }

            if (_fallbackMapArt != null)
            {
                RuntimeUiState.SetActive(_fallbackMapArt.gameObject, thumbnail == null);
                var fallbackColor = Color.Lerp(thumbnailTint, Color.white, 0.22f);
                if (_fallbackMapArt.color != fallbackColor)
                {
                    _fallbackMapArt.color = fallbackColor;
                }
            }

            UpdateModeCards(modeVotingVisible, selectedMode, supportedModes, voteState);
        }

        /// <summary>Shows a preparation failure without incorrectly labelling the player AFK.</summary>
        public void ShowMapUnavailable()
        {
            PreparePresentation();
            SetRootBackgroundVisible(true);
            SetVisible(true, false);
            SetMatchDetailsVisible(false);
            SetStatusMessage("Không thể chuẩn bị map\nĐã hủy bắt đầu trận");
        }

        /// <summary>Keeps countdown presentation silent while the local player is AFK.</summary>
        public void ShowAfk() => Hide();

        /// <summary>Shows the currently followed active participant.</summary>
        public void ShowSpectating(string playerName, int activeCount)
        {
            PreparePresentation();
            SetRootBackgroundVisible(true);
            SetVisible(true, false);
            SetMatchDetailsVisible(false);
            SetStatusMessage(
                $"ĐANG THEO DÕI: {playerName}\nCòn lại: {Mathf.Max(0, activeCount)}\n" +
                "Tab / phím trái-phải để đổi người xem");
        }

        /// <summary>Shows the server-confirmed winner.</summary>
        public void ShowWinner(string playerName, bool isLocalPlayer)
        {
            PreparePresentation();
            SetRootBackgroundVisible(true);
            SetVisible(true, false);
            SetMatchDetailsVisible(false);
            SetStatusMessage(
                isLocalPlayer ? "BẠN CHIẾN THẮNG!" : $"NGƯỜI CHIẾN THẮNG: {playerName}");
        }

        /// <summary>Shows victory for the entire authoritative team, not just its surviving representative.</summary>
        public void ShowTeamWinner(int teamIndex, bool isLocalTeam)
        {
            ShowWinner(string.Empty, false);
            SetStatusMessage(isLocalTeam
                ? "ĐỘI CỦA BẠN CHIẾN THẮNG!"
                : $"ĐỘI {teamIndex + 1} CHIẾN THẮNG!");
        }
        /// <summary>Shows all independent Rocket winners, not only the spectator representative.</summary>
        public void ShowObjectiveWinners(string names, bool isLocalWinner)
        {
            ShowWinner(string.Empty, isLocalWinner);
            SetStatusMessage((isLocalWinner ? "BẠN CHIẾN THẮNG!" : "ROCKET ĐÃ PHÓNG!") +
                "\nNgười chiến thắng: " + names);
        }

        /// <summary>Shows a server-confirmed draw.</summary>
        public void ShowDraw()
        {
            PreparePresentation();
            SetRootBackgroundVisible(true);
            SetVisible(true, false);
            SetMatchDetailsVisible(false);
            SetStatusMessage("HÒA!");
        }

        /// <summary>Hides the countdown once gameplay starts.</summary>
        public void Hide() => SetVisible(false, false);

        private void PreparePresentation()
        {
            PlaceBelowModalLayers();
            EnsurePresentation();
            BindModeButtonListeners();
        }

        private void EnsurePresentation()
        {
            _canvasGroup ??= GetComponent<CanvasGroup>();
            _rootBackground ??= GetComponent<Image>();
            _statusText ??= transform.Find("StatusText")?.GetComponent<TMP_Text>();
            _statusTextCount ??= transform.Find("StatusTextCount")?.GetComponent<TMP_Text>();
            EnsureStatusCountText();
            if (_fallbackMapArt == null && _mapPanel != null)
            {
                _fallbackMapArt = _mapPanel.transform
                    .Find("Thumbnail/FallbackPlatform")
                    ?.GetComponent<Image>();
            }

            if (_mapPanel != null && _mapThumbnail != null && _mapNameText != null &&
                _modePanel != null && BindModeCards())
            {
                IsolateDynamicPresentation();
                return;
            }

            if (transform is RectTransform rootRect)
            {
                rootRect.anchorMin = Vector2.zero;
                rootRect.anchorMax = Vector2.one;
                rootRect.pivot = new Vector2(0.5f, 0.5f);
                rootRect.anchoredPosition = Vector2.zero;
                rootRect.sizeDelta = Vector2.zero;
            }

            var referenceFont = _statusText != null ? _statusText.font : null;
            ConfigureStatusText();
            BuildMapPanel(referenceFont);
            BuildModePanel(referenceFont);
            IsolateDynamicPresentation();
        }

        private void IsolateDynamicPresentation()
        {
            if (_dynamicPresentationIsolated || _statusText == null)
            {
                return;
            }

            RuntimeUiState.EnsureNonInteractiveNestedCanvas(_statusText.gameObject);
            if (_statusTextCount != null)
            {
                RuntimeUiState.EnsureNonInteractiveNestedCanvas(_statusTextCount.gameObject);
            }

            _dynamicPresentationIsolated = true;
        }

        private void SetStatusMessage(string message)
        {
            RuntimeUiState.SetText(_statusText, message);
            RuntimeUiState.SetText(_statusTextCount, string.Empty);
        }

        private void EnsureStatusCountText()
        {
            if (_statusTextCount != null || _statusText == null)
            {
                return;
            }

            _statusTextCount = CreateText(
                transform,
                "StatusTextCount",
                string.Empty,
                new Vector2(161f, -66f),
                new Vector2(74f, 76f),
                48f,
                _statusText.font,
                new Vector2(0.5f, 1f));
        }

        private void ConfigureStatusText()
        {
            if (_statusText == null)
            {
                return;
            }

            var rect = _statusText.rectTransform;
            rect.anchorMin = new Vector2(0.5f, 1f);
            rect.anchorMax = new Vector2(0.5f, 1f);
            rect.pivot = new Vector2(0.5f, 1f);
            rect.sizeDelta = new Vector2(320f, 76f);
            rect.anchoredPosition = new Vector2(-46f, -66f);
            _statusText.fontSize = 48f;
            _statusText.fontStyle = FontStyles.Bold;
            _statusText.alignment = TextAlignmentOptions.Center;

            if (_statusTextCount == null)
            {
                return;
            }

            var countRect = _statusTextCount.rectTransform;
            countRect.anchorMin = new Vector2(0.5f, 1f);
            countRect.anchorMax = new Vector2(0.5f, 1f);
            countRect.pivot = new Vector2(0.5f, 1f);
            countRect.sizeDelta = new Vector2(74f, 76f);
            countRect.anchoredPosition = new Vector2(161f, -66f);
            _statusTextCount.fontSize = 48f;
            _statusTextCount.fontStyle = FontStyles.Bold;
            _statusTextCount.alignment = TextAlignmentOptions.Center;
        }

        private void BuildMapPanel(TMP_FontAsset font)
        {
            var existing = transform.Find("MapChosenPanel");
            if (existing != null)
            {
                _mapPanel = existing.gameObject;
                _mapThumbnail = existing.Find("Thumbnail")?.GetComponent<Image>();
                _mapNameText = existing.Find("MapName")?.GetComponent<TMP_Text>();
                _fallbackMapArt = existing.Find("Thumbnail/FallbackPlatform")?.GetComponent<Image>();
                if (_mapThumbnail != null && _mapNameText != null)
                {
                    return;
                }
            }

            _mapPanel = new GameObject("MapChosenPanel", typeof(RectTransform), typeof(Image));
            _mapPanel.transform.SetParent(transform, false);
            var rect = _mapPanel.GetComponent<RectTransform>();
            rect.anchorMin = new Vector2(0.5f, 1f);
            rect.anchorMax = new Vector2(0.5f, 1f);
            rect.pivot = new Vector2(0.5f, 1f);
            rect.sizeDelta = new Vector2(330f, 190f);
            rect.anchoredPosition = new Vector2(0f, -210f);
            var background = _mapPanel.GetComponent<Image>();
            background.color = new Color32(29, 78, 119, 245);
            background.raycastTarget = false;

            CreateText(_mapPanel.transform, "MapChosenLabel", "Map chosen", new Vector2(0f, 20f),
                new Vector2(300f, 36f), 27f, font, new Vector2(0.5f, 1f));

            var thumbnailObject = new GameObject("Thumbnail", typeof(RectTransform), typeof(Image));
            thumbnailObject.transform.SetParent(_mapPanel.transform, false);
            var thumbnailRect = thumbnailObject.GetComponent<RectTransform>();
            thumbnailRect.anchorMin = new Vector2(0.5f, 0.5f);
            thumbnailRect.anchorMax = new Vector2(0.5f, 0.5f);
            thumbnailRect.sizeDelta = new Vector2(314f, 142f);
            thumbnailRect.anchoredPosition = new Vector2(0f, 8f);
            _mapThumbnail = thumbnailObject.GetComponent<Image>();
            _mapThumbnail.raycastTarget = false;

            var fallbackObject = new GameObject("FallbackPlatform", typeof(RectTransform), typeof(Image));
            fallbackObject.transform.SetParent(thumbnailObject.transform, false);
            var fallbackRect = fallbackObject.GetComponent<RectTransform>();
            fallbackRect.anchorMin = new Vector2(0.5f, 0.5f);
            fallbackRect.anchorMax = new Vector2(0.5f, 0.5f);
            fallbackRect.sizeDelta = new Vector2(176f, 82f);
            fallbackRect.anchoredPosition = new Vector2(0f, -4f);
            fallbackRect.localRotation = Quaternion.Euler(0f, 0f, -7f);
            _fallbackMapArt = fallbackObject.GetComponent<Image>();
            _fallbackMapArt.raycastTarget = false;

            var nameBackgroundObject = new GameObject(
                "MapNameBackground",
                typeof(RectTransform),
                typeof(Image));
            nameBackgroundObject.transform.SetParent(_mapPanel.transform, false);
            var nameBackgroundRect = nameBackgroundObject.GetComponent<RectTransform>();
            nameBackgroundRect.anchorMin = new Vector2(0.5f, 0f);
            nameBackgroundRect.anchorMax = new Vector2(0.5f, 0f);
            nameBackgroundRect.pivot = new Vector2(0.5f, 0f);
            nameBackgroundRect.sizeDelta = new Vector2(314f, 42f);
            nameBackgroundRect.anchoredPosition = new Vector2(0f, 8f);
            var nameBackground = nameBackgroundObject.GetComponent<Image>();
            nameBackground.color = new Color32(11, 38, 71, 238);
            nameBackground.raycastTarget = false;

            _mapNameText = CreateText(_mapPanel.transform, "MapName", string.Empty, new Vector2(0f, 29f),
                new Vector2(296f, 38f), 23f, font, new Vector2(0.5f, 0f));
            _mapNameText.color = new Color32(255, 218, 62, 255);
        }

        private void BuildModePanel(TMP_FontAsset font)
        {
            var existing = transform.Find("ServerModePanel");
            if (existing != null)
            {
                _modePanel = existing.gameObject;
                if (BindModeCards())
                {
                    return;
                }
            }

            _modePanel = new GameObject("ServerModePanel", typeof(RectTransform));
            _modePanel.transform.SetParent(transform, false);
            var panelRect = _modePanel.GetComponent<RectTransform>();
            panelRect.anchorMin = new Vector2(0.5f, 1f);
            panelRect.anchorMax = new Vector2(0.5f, 1f);
            panelRect.pivot = new Vector2(0.5f, 1f);
            panelRect.sizeDelta = new Vector2(500f, 196f);
            panelRect.anchoredPosition = new Vector2(0f, -210f);

            for (var index = 0; index < DisplayModes.Length; index++)
            {
                var card = new GameObject(
                    $"Mode_{DisplayModes[index]}",
                    typeof(RectTransform),
                    typeof(Image),
                    typeof(Button));
                card.transform.SetParent(_modePanel.transform, false);
                var rect = card.GetComponent<RectTransform>();
                rect.anchorMin = new Vector2(0.5f, 1f);
                rect.anchorMax = new Vector2(0.5f, 1f);
                rect.pivot = new Vector2(0.5f, 1f);
                rect.sizeDelta = new Vector2(142f, 170f);
                rect.anchoredPosition = new Vector2((index - 1) * 158f, -13f);
                _modeCards[index] = card.GetComponent<Image>();
                _modeCards[index].raycastTarget = true;
                _modeButtons[index] = card.GetComponent<Button>();
                ConfigureModeButton(_modeButtons[index], _modeCards[index]);
                _modeLabels[index] = CreateText(card.transform, "Label", DisplayModes[index].ToString(),
                    new Vector2(0f, 13f), new Vector2(116f, 36f), 25f, font, new Vector2(0.5f, 0f));
                _modeCounts[index] = CreateText(card.transform, "Count", string.Empty,
                    new Vector2(56f, -8f), new Vector2(34f, 28f), 17f, font, new Vector2(0.5f, 1f));
                _modeSelectedMarks[index] = CreateText(card.transform, "SelectedMark", "✓",
                    new Vector2(54f, 12f), new Vector2(30f, 30f), 24f, font, new Vector2(0.5f, 0f));
                _modeSelectedMarks[index].color = new Color32(66, 224, 73, 255);
            }
        }

        private bool BindModeCards()
        {
            if (_modePanel == null)
            {
                return false;
            }

            for (var index = 0; index < DisplayModes.Length; index++)
            {
                var card = _modePanel.transform.Find($"Mode_{DisplayModes[index]}");
                _modeCards[index] = card?.GetComponent<Image>();
                _modeButtons[index] = card?.GetComponent<Button>();
                if (card != null && _modeButtons[index] == null)
                {
                    _modeButtons[index] = card.gameObject.AddComponent<Button>();
                }

                _modeLabels[index] = card?.Find("Label")?.GetComponent<TMP_Text>();
                _modeCounts[index] = card?.Find("Count")?.GetComponent<TMP_Text>();
                _modeSelectedMarks[index] = card?.Find("SelectedMark")?.GetComponent<TMP_Text>();
                if (card != null && _modeSelectedMarks[index] == null)
                {
                    _modeSelectedMarks[index] = CreateText(
                        card,
                        "SelectedMark",
                        "✓",
                        new Vector2(54f, 12f),
                        new Vector2(30f, 30f),
                        24f,
                        _statusText != null ? _statusText.font : null,
                        new Vector2(0.5f, 0f));
                    _modeSelectedMarks[index].color = new Color32(66, 224, 73, 255);
                }

                if (_modeCards[index] == null || _modeButtons[index] == null ||
                    _modeLabels[index] == null || _modeCounts[index] == null ||
                    _modeSelectedMarks[index] == null)
                {
                    return false;
                }

                _modeCards[index].raycastTarget = true;
                ConfigureModeButton(_modeButtons[index], _modeCards[index]);
            }

            BindModeButtonListeners();
            return true;
        }

        private void UpdateModeCards(bool showModes, MatchMode selectedMode,
            IReadOnlyList<MatchMode> supportedModes, MatchModeVoteState voteState)
        {
            if (_modePanel == null)
            {
                return;
            }

            RuntimeUiState.SetActive(_modePanel, showModes);
            if (!showModes)
            {
                return;
            }

            // Reuse the existing third card without changing serialized scene UI references.
            _thirdDisplayMode = ContainsMode(supportedModes, MatchMode.Teams) ? MatchMode.Teams : MatchMode.Squads;
            for (var index = 0; index < DisplayModes.Length; index++)
            {
                var mode = index == 2 ? _thirdDisplayMode : DisplayModes[index];
                RuntimeUiState.SetText(_modeLabels[index], mode switch
                {
                    MatchMode.Solos => "Solo",
                    MatchMode.Duos => "Duo",
                    MatchMode.Teams => "Trios",
                    _ => "Squads"
                });
                var supported = ContainsMode(supportedModes, mode);
                RuntimeUiState.SetActive(_modeCards[index].gameObject, supported);
                if (_modeButtons[index].interactable != supported)
                {
                    _modeButtons[index].interactable = supported;
                }
                if (!supported)
                {
                    continue;
                }

                var selected = mode == selectedMode;
                var cardColor = Color.white;
                if (_modeCards[index].color != cardColor)
                {
                    _modeCards[index].color = cardColor;
                }

                var labelColor = Color.white;
                if (_modeLabels[index].color != labelColor)
                {
                    _modeLabels[index].color = labelColor;
                }

                RuntimeUiState.SetText(
                    _modeCounts[index],
                    (voteState?.GetVoteCount(mode) ?? 0).ToString());
                RuntimeUiState.SetActive(_modeSelectedMarks[index].gameObject, selected);
            }
        }

        private static bool ShouldShowModeVoting(bool mapSupportsVoting, int seconds)
        {
            if (!mapSupportsVoting)
            {
                return false;
            }

            var modeVotingStartsAt = AuthoritativeMatchServer.CountdownSeconds -
                                     InitialMapPreviewSeconds;
            return seconds <= modeVotingStartsAt && seconds > FinalMapPreviewStartsAtSeconds;
        }

        private static bool ContainsMode(IReadOnlyList<MatchMode> modes, MatchMode target)
        {
            if (modes == null)
            {
                return target == MatchMode.Solos;
            }

            for (var index = 0; index < modes.Count; index++)
            {
                if (modes[index] == target)
                {
                    return true;
                }
            }

            return false;
        }

        private void SetMatchDetailsVisible(bool visible)
        {
            RuntimeUiState.SetActive(_mapPanel, visible);
            RuntimeUiState.SetActive(_modePanel, visible);
        }

        private void SetVisible(bool visible, bool allowInteraction)
        {
            if (_canvasGroup == null)
            {
                return;
            }

            RuntimeUiState.SetCanvasGroup(
                _canvasGroup,
                visible ? 1f : 0f,
                visible && allowInteraction,
                visible && allowInteraction);
        }

        private void SetRootBackgroundVisible(bool visible)
        {
            if (_rootBackground != null)
            {
                if (_rootBackground.enabled != visible)
                {
                    _rootBackground.enabled = visible;
                }
            }
        }

        private void PlaceBelowModalLayers()
        {
            var parent = transform.parent;
            if (parent == null)
            {
                return;
            }

            var currentIndex = transform.GetSiblingIndex();
            var targetIndex = currentIndex;
            var modalDimmer = parent.Find(ModalDimmerName);
            if (modalDimmer != null)
            {
                targetIndex = Mathf.Min(targetIndex, modalDimmer.GetSiblingIndex());
            }

            var modalLayer = parent.Find(ModalLayerName);
            if (modalLayer != null)
            {
                targetIndex = Mathf.Min(targetIndex, modalLayer.GetSiblingIndex());
            }

            if (targetIndex < currentIndex)
            {
                transform.SetSiblingIndex(targetIndex);
            }
        }

        private void BindModeButtonListeners()
        {
            if (_modeButtons[0] == null || _modeButtons[1] == null || _modeButtons[2] == null)
            {
                return;
            }

            UnbindModeButtonListeners();
            _modeButtons[0].onClick.AddListener(HandleSolosClicked);
            _modeButtons[1].onClick.AddListener(HandleDuosClicked);
            _modeButtons[2].onClick.AddListener(HandleSquadsClicked);
        }

        private void UnbindModeButtonListeners()
        {
            _modeButtons[0]?.onClick.RemoveListener(HandleSolosClicked);
            _modeButtons[1]?.onClick.RemoveListener(HandleDuosClicked);
            _modeButtons[2]?.onClick.RemoveListener(HandleSquadsClicked);
        }

        private void HandleSolosClicked() => ModeVoteRequested?.Invoke(MatchMode.Solos);

        private void HandleDuosClicked() => ModeVoteRequested?.Invoke(MatchMode.Duos);

        private void HandleSquadsClicked() => ModeVoteRequested?.Invoke(_thirdDisplayMode);

        private static void ConfigureModeButton(Button button, Graphic targetGraphic)
        {
            button.targetGraphic = targetGraphic;
            button.navigation = new UnityEngine.UI.Navigation
            {
                mode = UnityEngine.UI.Navigation.Mode.None
            };
            var colors = button.colors;
            colors.normalColor = Color.white;
            colors.highlightedColor = new Color(1f, 1f, 1f, 0.88f);
            colors.pressedColor = new Color(0.82f, 0.82f, 0.82f, 1f);
            colors.disabledColor = new Color(0.45f, 0.45f, 0.45f, 0.7f);
            colors.colorMultiplier = 1f;
            button.colors = colors;
        }

        private static TextMeshProUGUI CreateText(Transform parent, string name, string value,
            Vector2 anchoredPosition, Vector2 size, float fontSize, TMP_FontAsset font, Vector2 anchor)
        {
            var textObject = new GameObject(name, typeof(RectTransform), typeof(TextMeshProUGUI));
            textObject.transform.SetParent(parent, false);
            var rect = textObject.GetComponent<RectTransform>();
            rect.anchorMin = anchor;
            rect.anchorMax = anchor;
            rect.pivot = new Vector2(0.5f, 0.5f);
            rect.sizeDelta = size;
            rect.anchoredPosition = anchoredPosition;

            var text = textObject.GetComponent<TextMeshProUGUI>();
            if (font != null)
            {
                text.font = font;
            }

            text.text = value;
            text.alignment = TextAlignmentOptions.Center;
            text.fontStyle = FontStyles.Bold;
            text.fontSize = fontSize;
            text.enableAutoSizing = true;
            text.fontSizeMax = fontSize;
            text.fontSizeMin = Mathf.Max(12f, fontSize - 8f);
            text.color = Color.white;
            text.outlineColor = new Color32(10, 22, 51, 242);
            text.outlineWidth = 0.14f;
            text.raycastTarget = false;
            return text;
        }
    }
}
