using System;
using DG.Tweening;
using PawArena.Core.Quests;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace PawArena.UI.Hud
{
    /// <summary>Renders all lobby daily quests and forwards button intents to a presenter.</summary>
    [DisallowMultipleComponent]
    [DefaultExecutionOrder(-200)]
    public sealed class LobbyDailyQuestHudView : MonoBehaviour
    {
        private const int QuestCount = 3;
        private const string HudRootName = "HUDRoot";
        private const string LobbyHudRootName = "HUD_LobbyRoot";
        private const string QuestPanelName = "HUD_QuestPanel";
        private const string InviteButtonName = "FriendQuestInviteButton";
        private const float InviteButtonWidth = 108f;
        private const float InviteButtonHeight = 48f;
        private const float InviteButtonGap = 10f;
        private const float ProgressTweenDuration = 0.22f;
        private static readonly Color QuestHeaderColor = new Color32(135, 217, 255, 255);
        private static readonly string[] Tracks = { "TaskOcean", "TaskHoney", "TaskBerry" };
        private static readonly string[] ProgressSprites = { "FillOcean", "FillHoney", "FillBerry" };
        private readonly Sprite[] _progressSprites = new Sprite[QuestCount];
        private Sprite _readySprite;
        private RectTransform _resetPrefix, _resetClock, _list;
        private readonly Vector2[] _rowSlots = new Vector2[QuestCount];
        [SerializeField] private Canvas _parentCanvas = null;
        [SerializeField] private GameObject _presentationRoot = null;
        [SerializeField] private GameObject _questRoot = null;
        [SerializeField] private TMP_Text _resetText = null;
        [SerializeField] private Button _inviteButton = null;

        private readonly GameObject[] _questRows = new GameObject[QuestCount];
        private readonly Button[] _questButtons = new Button[QuestCount];
        private readonly Image[] _questBackgrounds = new Image[QuestCount];
        private readonly TMP_Text[] _questTexts = new TMP_Text[QuestCount];
        private readonly TMP_Text[] _questProgressTexts = new TMP_Text[QuestCount];
        private readonly TMP_Text[] _questRewardTexts = new TMP_Text[QuestCount];
        private readonly Image[] _questProgressFills = new Image[QuestCount];
        private readonly Tween[] _questProgressTweens = new Tween[QuestCount];
        private readonly DailyQuestId[] _shown = { DailyQuestId.PlayMatches, DailyQuestId.WinMatches, DailyQuestId.PlayWithFriend };
        private readonly bool[] _questClaimed = new bool[QuestCount];
        private DateTimeOffset _resetAtUtc;
        private int _lastDisplayedMinute = -1;
        private bool _hasResetTimestamp;
        private bool _initialized;
        private bool _presentationVisible = true;
        private bool _inviteAvailable = true;

        /// <summary>Raised when the player clicks one of the three quest rows.</summary>
        public event Action<DailyQuestId> QuestRequested;

        /// <summary>Raised when the player asks the platform integration to invite friends.</summary>
        public event Action InviteRequested;

        private void OnEnable() => BindListeners();

        private void OnDisable()
        {
            UnbindListeners();
            KillProgressTweens();
        }

        private void Update()
        {
            if (!_hasResetTimestamp || _resetText == null)
            {
                return;
            }

            var remaining = _resetAtUtc - DateTimeOffset.UtcNow;
            var totalMinutes = Mathf.Max(0, Mathf.CeilToInt((float)remaining.TotalMinutes));
            if (totalMinutes == _lastDisplayedMinute)
            {
                return;
            }

            _lastDisplayedMinute = totalMinutes;
            _resetText.text = $"{totalMinutes / 60}h {totalMinutes % 60}m";
        }

        /// <summary>Initializes an authored or complete runtime quest panel exactly once.</summary>
        public bool Initialize()
        {
            if (_initialized)
            {
                return true;
            }

            _parentCanvas ??= FindRootCanvas();
            if (_parentCanvas == null)
            {
                return false;
            }

            var runtimeRoot = FindDescendant(_parentCanvas.transform, "DailyQuestHud");
            if (runtimeRoot != null && BindQuestPanel(runtimeRoot))
            {
                _questRoot = runtimeRoot.gameObject;
                _presentationRoot = _questRoot;
            }
            else if (!TryBindAuthoredPanel())
            {
                DisableLegacyPanels();
                BuildFullQuestPanel();
            }

            if (_presentationRoot == null || _questRoot == null ||
                _resetText == null || _inviteButton == null)
            {
                return false;
            }

            DisableObsoleteFriendOverlay();
            _readySprite = PlazaStyle.Art("FillReady");
            var inviteLabel = _inviteButton.GetComponentInChildren<TMP_Text>(true);
            if (inviteLabel != null)
            {
                inviteLabel.enableAutoSizing = true;
                inviteLabel.fontSizeMax = inviteLabel.fontSize = 23;
            }
            var panel = _questRoot.transform;
            _resetPrefix = panel.Find("Resets in") as RectTransform;
            _resetClock = panel.Find("QuestClockIcon") as RectTransform;
            _list = panel.Find("QuestList") as RectTransform;
            if (!_list)
                for (int i = 0; i < QuestCount; i++)
                    _rowSlots[i] = ((RectTransform)_questRows[i].transform).anchoredPosition;
            var questHeader = FindDescendant(_questRoot.transform, "QuestHeader")?.GetComponent<TMP_Text>();
            if (questHeader != null)
            {
                questHeader.color = QuestHeaderColor;
            }

            _presentationVisible = _presentationRoot.activeSelf;
            _initialized = true;
            BindListeners();
            RefreshPresentationVisibility();
            return true;
        }

        /// <summary>Initializes the quest presentation under the resolved game HUD canvas.</summary>
        public bool Initialize(Canvas parentCanvas)
        {
            if (parentCanvas == null)
            {
                return false;
            }

            var rootCanvas = parentCanvas.rootCanvas;
            if (_initialized && _parentCanvas == rootCanvas)
            {
                return true;
            }

            _parentCanvas = rootCanvas;
            return Initialize();
        }

        /// <summary>Renders one quest snapshot without owning quest progression logic.</summary>
        public void SetQuestProgress(DailyQuestProgress progress) => SetSlot((int)progress.QuestId, progress);

        public void SetSlot(int index, DailyQuestProgress progress)
        {
            if (!Initialize())
            {
                return;
            }

            if (index < 0 || index >= QuestCount)
            {
                return;
            }

            _shown[index] = progress.QuestId;
            var ready = progress.IsCompleted && !progress.IsClaimed;
            var title = ready ? "Claim!" : GetQuestTitle(progress.QuestId, progress.Target);
            _questProgressFills[index].sprite = ready ? _readySprite : _progressSprites[index];
            _questProgressTexts[index].gameObject.SetActive(!ready);
            _questClaimed[index] = progress.IsClaimed;
            _questTexts[index].text = title;
            _questRewardTexts[index].text = progress.CoinReward.ToString();
            SetProgressFill(index, progress.Progress, progress.Target);
            if (progress.IsClaimed)
            {
                _questProgressTexts[index].text = "CLAIMED";
                _questButtons[index].interactable = false;
            }
            else if (progress.IsCompleted)
            {
                _questButtons[index].interactable = true;
            }
            else
            {
                _questProgressTexts[index].text = $"{progress.Progress}/{progress.Target}";
                _questButtons[index].interactable = true;
            }

            RefreshQuestRows();

            if (index == 2 && _inviteButton != null)
            {
                _inviteAvailable = progress.QuestId == DailyQuestId.PlayWithFriend && !progress.IsClaimed;
                RefreshPresentationVisibility();
            }
        }

        /// <summary>Sets the server/service-owned UTC reset timestamp.</summary>
        public void SetResetAtUtc(DateTimeOffset resetAtUtc)
        {
            if (!Initialize())
            {
                return;
            }

            _resetAtUtc = resetAtUtc;
            _hasResetTimestamp = true;
            _lastDisplayedMinute = -1;
        }

        /// <summary>Shows or hides the complete Daily Quest panel.</summary>
        public void SetVisible(bool visible)
        {
            if (!Initialize())
            {
                return;
            }

            _presentationVisible = visible;
            RefreshPresentationVisibility();
        }

        private bool TryBindAuthoredPanel()
        {
            var authoredRoot = FindDescendant(_parentCanvas.transform, "HUD_Quests");
            if (authoredRoot == null)
            {
                var canvases = FindObjectsByType<Canvas>(FindObjectsInactive.Include);
                for (var index = 0; index < canvases.Length; index++)
                {
                    authoredRoot = FindDescendant(canvases[index].transform, "HUD_Quests");
                    if (authoredRoot == null)
                    {
                        continue;
                    }

                    _parentCanvas = canvases[index].rootCanvas;
                    break;
                }
            }

            if (authoredRoot == null || !BindQuestPanel(authoredRoot))
            {
                return false;
            }

            _questRoot = authoredRoot.gameObject;
            _presentationRoot = ResolvePresentationRoot(authoredRoot);
            return true;
        }

        private bool BindQuestPanel(Transform root)
        {
            for (var index = 0; index < QuestCount; index++)
            {
                var row = FindDescendant(root, $"QuestRow_{index}");
                var text = row?.Find($"QuestText_{index}")?.GetComponent<TMP_Text>();
                var progressText = row?.Find($"QuestProgress_{index}")?.GetComponent<TMP_Text>();
                var rewardText = row?.Find($"QuestRewardGroup_{index}/QuestReward_{index}")
                    ?.GetComponent<TMP_Text>();
                var background = row?.GetComponent<Image>();
                if (row == null || text == null || progressText == null ||
                    rewardText == null || background == null)
                {
                    return false;
                }

                _questRows[index] = row.gameObject;
                _questTexts[index] = text;
                _questProgressTexts[index] = progressText;
                _questRewardTexts[index] = rewardText;
                _questBackgrounds[index] = background;
                _questButtons[index] = row.GetComponent<Button>() ?? row.gameObject.AddComponent<Button>();
                ConfigureQuestButton(_questButtons[index], background);
                EnsureProgressFill(index, row);
            }

            _resetText = root.Find("QuestTimer")?.GetComponent<TMP_Text>();
            if (_resetText == null)
            {
                return false;
            }

            _inviteButton = ResolveInviteButton(root);
            if (_inviteButton == null)
            {
                _inviteButton = BuildInviteButton(root, _questTexts[2].font);
            }

            ConfigureFriendPresentation(root);
            return _inviteButton != null;
        }

        private void BuildFullQuestPanel()
        {
            var root = new GameObject("DailyQuestHud", typeof(RectTransform), typeof(Image));
            root.transform.SetParent(ResolveHudRoot(), false);
            var rootRect = root.GetComponent<RectTransform>();
            rootRect.anchorMin = new Vector2(1f, 0.7f);
            rootRect.anchorMax = new Vector2(1f, 0.7f);
            rootRect.pivot = new Vector2(1f, 0.5f);
            rootRect.sizeDelta = new Vector2(420f, 242f);
            rootRect.anchoredPosition = new Vector2(-32f, 0f);
            var rootImage = root.GetComponent<Image>();
            rootImage.color = new Color32(13, 42, 78, 235);
            rootImage.raycastTarget = false;
            _questRoot = root;
            _presentationRoot = root;

            var font = _parentCanvas.GetComponentInChildren<TMP_Text>(true)?.font;
            CreateText(root.transform, "QuestHeader", "Daily Quests", new Vector2(0f, 96f),
                new Vector2(380f, 40f), 27f, font);

            for (var index = 0; index < QuestCount; index++)
            {
                var row = new GameObject(
                    $"QuestRow_{index}",
                    typeof(RectTransform),
                    typeof(Image),
                    typeof(Button));
                row.transform.SetParent(root.transform, false);
                var rowRect = row.GetComponent<RectTransform>();
                rowRect.anchorMin = new Vector2(0.5f, 0.5f);
                rowRect.anchorMax = new Vector2(0.5f, 0.5f);
                rowRect.sizeDelta = new Vector2(382f, 48f);
                rowRect.anchoredPosition = new Vector2(0f, 48f - index * 53f);
                _questRows[index] = row;
                _questBackgrounds[index] = row.GetComponent<Image>();
                _questButtons[index] = row.GetComponent<Button>();
                ConfigureQuestButton(_questButtons[index], _questBackgrounds[index]);
                _questTexts[index] = CreateText(
                    row.transform,
                    $"QuestText_{index}",
                    string.Empty,
                    Vector2.zero,
                    new Vector2(356f, 40f),
                    20f,
                    font);
                _questProgressTexts[index] = CreateText(
                    row.transform,
                    $"QuestProgress_{index}",
                    "0/0",
                    new Vector2(90f, 0f),
                    new Vector2(64f, 40f),
                    18f,
                    font);
                _questRewardTexts[index] = CreateText(
                    row.transform,
                    $"QuestReward_{index}",
                    "0",
                    new Vector2(154f, 0f),
                    new Vector2(54f, 40f),
                    18f,
                    font);
                EnsureProgressFill(index, row.transform);
            }

            _resetText = CreateText(root.transform, "QuestTimer", string.Empty,
                new Vector2(0f, -105f), new Vector2(340f, 30f), 18f, font);
            _resetText.color = new Color32(255, 142, 174, 255);
            _inviteButton = BuildInviteButton(root.transform, font);
            ConfigureFriendPresentation(root.transform);
        }

        private void RefreshQuestRows()
        {
            int slot = 0;
            for (var questIndex = 0; questIndex < QuestCount; questIndex++)
            {
                var row = _questRows[questIndex];
                if (row == null)
                {
                    continue;
                }

                row.SetActive(!_questClaimed[questIndex]);
                // Only the fallback HUD has fixed slots. Main uses a vertical layout group.
                if (!_list && row.activeSelf)
                    ((RectTransform)row.transform).anchoredPosition = _rowSlots[slot++];
            }

            if (_questRoot != null)
            {
                ConfigureFriendPresentation(_questRoot.transform);
                PositionResetTimer();
            }
        }

        private void PositionResetTimer()
        {
            if (!_resetPrefix || !_resetClock || !_list || _questRoot.transform is not RectTransform root) return;

            // Read the bottom of the last visible row after the vertical layout has settled.
            float bottom = _list.anchoredPosition.y + _list.rect.height * .5f;
            for (int i = QuestCount - 1; i >= 0; --i)
            {
                if (_questClaimed[i]) continue;
                var row = (RectTransform)_questRows[i].transform;
                bottom = root.InverseTransformPoint(row.TransformPoint(new Vector3(0, row.rect.yMin, 0))).y;
                break;
            }

            float y = bottom - 22f;
            _resetClock.anchoredPosition = new Vector2(_resetClock.anchoredPosition.x, y);
            float fromBase = y - root.rect.yMin;
            _resetPrefix.anchoredPosition = new Vector2(_resetPrefix.anchoredPosition.x, fromBase);
            _resetText.rectTransform.anchoredPosition = new Vector2(_resetText.rectTransform.anchoredPosition.x, fromBase);
        }

        private void ConfigureFriendPresentation(Transform questRoot)
        {
            if (_questTexts[2] == null || _inviteButton == null)
            {
                return;
            }

            var friendRowRect = (RectTransform)_questRows[2].transform;
            PositionInviteBesideFriendQuest((RectTransform)questRoot, friendRowRect);
        }

        private void PositionInviteBesideFriendQuest(RectTransform questRoot, RectTransform friendRow)
        {
            if (questRoot == null || friendRow == null)
            {
                return;
            }

            Canvas.ForceUpdateCanvases();
            if (friendRow.parent is RectTransform friendLayout)
            {
                LayoutRebuilder.ForceRebuildLayoutImmediate(friendLayout);
            }

            var friendLeftWorld = friendRow.TransformPoint(
                new Vector3(friendRow.rect.xMin, friendRow.rect.center.y, 0f));
            var friendCenterWorld = friendRow.TransformPoint(friendRow.rect.center);

            var inviteRect = (RectTransform)_inviteButton.transform;
            inviteRect.SetParent(questRoot, false);
            inviteRect.name = InviteButtonName;
            inviteRect.anchorMin = new Vector2(0.5f, 0.5f);
            inviteRect.anchorMax = new Vector2(0.5f, 0.5f);
            inviteRect.pivot = new Vector2(0.5f, 0.5f);
            inviteRect.sizeDelta = new Vector2(InviteButtonWidth, InviteButtonHeight);

            var friendLeftLocal = questRoot.InverseTransformPoint(friendLeftWorld);
            var friendCenterLocal = questRoot.InverseTransformPoint(friendCenterWorld);
            inviteRect.anchoredPosition = new Vector2(
                friendLeftLocal.x - InviteButtonGap - InviteButtonWidth * 0.5f,
                friendCenterLocal.y);
            inviteRect.SetAsLastSibling();
        }

        private static Button ResolveInviteButton(Transform questRoot)
        {
            var nested = FindDescendant(questRoot, InviteButtonName)?.GetComponent<Button>();
            if (nested != null)
            {
                return nested;
            }

            return questRoot.parent?.Find(InviteButtonName)?.GetComponent<Button>();
        }

        private void EnsureProgressFill(int index, Transform row)
        {
            var fillName = $"QuestProgressFill_{index}";
            var legacyTrack = row.Find($"QuestProgressTrack_{index}");
            if (legacyTrack != null)
            {
                legacyTrack.gameObject.SetActive(false);
            }

            var fill = row.Find(fillName)?.GetComponent<Image>();
            var track = _questBackgrounds[index];
            track.overrideSprite = null;
            track.sprite = PlazaStyle.Art(Tracks[index]);
            track.type = Image.Type.Simple;
            track.preserveAspect = false;
            track.color = Color.white;
            if (fill == null)
            {
                var fillObject = new GameObject(fillName, typeof(RectTransform), typeof(Image));
                fillObject.transform.SetParent(row, false);
                fill = fillObject.GetComponent<Image>();
            }

            var fillRect = fill.rectTransform;
            fillRect.anchorMin = Vector2.zero;
            fillRect.anchorMax = Vector2.one;
            fillRect.pivot = new Vector2(0.5f, 0.5f);
            fillRect.offsetMin = Vector2.zero;
            fillRect.offsetMax = Vector2.zero;
            _progressSprites[index] = PlazaStyle.Art(ProgressSprites[index]);
            fill.overrideSprite = null;
            fill.sprite = _progressSprites[index];
            fill.type = Image.Type.Filled;
            fill.fillMethod = Image.FillMethod.Horizontal;
            fill.fillOrigin = (int)Image.OriginHorizontal.Left;
            fill.fillClockwise = true;
            fill.preserveAspect = false;
            // Only the curved end cap is lit before the first match.
            fill.fillAmount = CapWidth(index);

            fill.color = Color.white;
            fill.raycastTarget = false;
            fill.transform.SetAsFirstSibling();
            _questProgressFills[index] = fill;
        }

        private static float CapWidth(int index) => index == 2 ? 60f / 880f : 47f / 880f;

        private void SetProgressFill(int index, int progress, int target)
        {
            var fill = _questProgressFills[index];
            if (fill == null)
            {
                return;
            }

            var normalized = target > 0
                ? Mathf.Clamp01((float)progress / target)
                : 0f;
            KillProgressTween(index);
            _questProgressTweens[index] = DOTween.To(
                    () => fill.fillAmount,
                    value => fill.fillAmount = value,
                    Mathf.Max(CapWidth(index), normalized),
                    ProgressTweenDuration)
                .SetEase(Ease.OutCubic)
                .SetUpdate(true)
                .SetTarget(this)
                .SetLink(fill.gameObject, LinkBehaviour.KillOnDestroy)
                .OnComplete(() => _questProgressTweens[index] = null);
        }

        private void KillProgressTweens()
        {
            for (var index = 0; index < _questProgressTweens.Length; index++)
            {
                KillProgressTween(index);
            }
        }

        private void KillProgressTween(int index)
        {
            var tween = _questProgressTweens[index];
            if (tween != null && tween.IsActive())
            {
                tween.Kill(false);
            }

            _questProgressTweens[index] = null;
        }

        private void RefreshPresentationVisibility()
        {
            if (_presentationRoot != null)
            {
                if (_presentationRoot.activeSelf != _presentationVisible)
                {
                    _presentationRoot.SetActive(_presentationVisible);
                }
            }

            if (_inviteButton != null)
            {
                if (_inviteButton.gameObject.activeSelf != _inviteAvailable)
                {
                    _inviteButton.gameObject.SetActive(_inviteAvailable);
                }
            }
        }

        private GameObject ResolvePresentationRoot(Transform questRoot)
        {
            var current = questRoot;
            while (current != null && current != _parentCanvas.transform)
            {
                if (current.name == QuestPanelName)
                {
                    return current.gameObject;
                }

                current = current.parent;
            }

            return questRoot.gameObject;
        }

        private Transform ResolveHudRoot()
        {
            var hudRoot = _parentCanvas != null
                ? _parentCanvas.transform.Find(HudRootName)
                : null;
            hudRoot ??= _parentCanvas.transform;
            return hudRoot.Find(LobbyHudRootName) ?? hudRoot;
        }

        private void DisableLegacyPanels()
        {
            var transforms = _parentCanvas.GetComponentsInChildren<Transform>(true);
            for (var index = 0; index < transforms.Length; index++)
            {
                if (transforms[index].name == "HUD_Quests" ||
                    transforms[index].name == "DailyFriendQuestHud")
                {
                    transforms[index].gameObject.SetActive(false);
                }
            }
        }

        private void DisableObsoleteFriendOverlay()
        {
            var obsolete = FindDescendant(_parentCanvas.transform, "DailyFriendQuestHud");
            obsolete?.gameObject.SetActive(false);
        }

        private void BindListeners()
        {
            if (!_initialized)
            {
                return;
            }

            UnbindListeners();
            _questButtons[0].onClick.AddListener(HandlePlayMatchesClicked);
            _questButtons[1].onClick.AddListener(HandleWinMatchesClicked);
            _questButtons[2].onClick.AddListener(HandleFriendMatchesClicked);
            _inviteButton.onClick.AddListener(HandleInviteClicked);
        }

        private void UnbindListeners()
        {
            _questButtons[0]?.onClick.RemoveListener(HandlePlayMatchesClicked);
            _questButtons[1]?.onClick.RemoveListener(HandleWinMatchesClicked);
            _questButtons[2]?.onClick.RemoveListener(HandleFriendMatchesClicked);
            _inviteButton?.onClick.RemoveListener(HandleInviteClicked);
        }

        private void RequestQuest(int index)
        {
            var id = _shown[index];
            if (_questClaimed[index]) return;
            var row = _questRows[index].transform;
            var icon = FindDescendant(row, $"QuestRewardIcon_{index}");
            var amount = _questRewardTexts[index].text;
            QuestRequested?.Invoke(id);
            // The quest service publishes the new state synchronously on success.
            if (_shown[index] == id && !_questClaimed[index]) return;
            RewardFeedback.Show(_parentCanvas, amount + " coins", icon ? icon.GetComponent<Image>()?.sprite : null,
                icon ? icon : row);
        }

        private void HandlePlayMatchesClicked() => RequestQuest(0);

        private void HandleWinMatchesClicked() => RequestQuest(1);

        private void HandleFriendMatchesClicked() => RequestQuest(2);

        private void HandleInviteClicked() => InviteRequested?.Invoke();

        private static string GetQuestTitle(DailyQuestId questId, int target)
        {
            var matchLabel = target == 1 ? "match" : "matches";
            return questId switch
            {
                DailyQuestId.Knockouts => $"Knock out {target} cats",
                DailyQuestId.PlayMatches or DailyQuestId.PlayTen => $"Play {target} {matchLabel}",
                DailyQuestId.WinMatches or DailyQuestId.WinThree => $"Win {target} {matchLabel}",
                DailyQuestId.PlayWithFriend => $"Play {target} {matchLabel}\nwith a friend",
                _ => throw new ArgumentOutOfRangeException(nameof(questId))
            };
        }

        private static Button BuildInviteButton(Transform parent, TMP_FontAsset font)
        {
            var buttonObject = new GameObject(
                InviteButtonName,
                typeof(RectTransform),
                typeof(Image),
                typeof(Button));
            buttonObject.transform.SetParent(parent, false);
            var image = buttonObject.GetComponent<Image>();
            image.color = new Color32(62, 190, 78, 255);
            var button = buttonObject.GetComponent<Button>();
            button.targetGraphic = image;
            button.navigation = new UnityEngine.UI.Navigation
            {
                mode = UnityEngine.UI.Navigation.Mode.None
            };
            CreateText(buttonObject.transform, "Label", "Invite", Vector2.zero,
                new Vector2(82f, 36f), 20f, font);
            return button;
        }

        private static void ConfigureQuestButton(Button button, Image targetGraphic)
        {
            targetGraphic.raycastTarget = true;
            button.targetGraphic = targetGraphic;
            button.navigation = new UnityEngine.UI.Navigation
            {
                mode = UnityEngine.UI.Navigation.Mode.None
            };
            var colors = button.colors;
            colors.normalColor = Color.white;
            colors.highlightedColor = colors.pressedColor = colors.selectedColor = colors.normalColor;
            colors.disabledColor = Color.white;
            colors.colorMultiplier = 1f;
            button.colors = colors;
        }

        private static TextMeshProUGUI CreateText(
            Transform parent,
            string objectName,
            string value,
            Vector2 anchoredPosition,
            Vector2 size,
            float fontSize,
            TMP_FontAsset font)
        {
            var textObject = new GameObject(objectName, typeof(RectTransform), typeof(TextMeshProUGUI));
            textObject.transform.SetParent(parent, false);
            var rect = textObject.GetComponent<RectTransform>();
            rect.anchorMin = new Vector2(0.5f, 0.5f);
            rect.anchorMax = new Vector2(0.5f, 0.5f);
            rect.pivot = new Vector2(0.5f, 0.5f);
            rect.sizeDelta = size;
            rect.anchoredPosition = anchoredPosition;

            var text = textObject.GetComponent<TextMeshProUGUI>();
            if (font != null)
            {
                text.font = font;
            }

            text.text = value;
            text.fontStyle = FontStyles.Bold;
            text.fontSize = fontSize;
            text.enableAutoSizing = true;
            text.fontSizeMax = fontSize;
            text.fontSizeMin = Mathf.Max(11f, fontSize - 8f);
            text.alignment = TextAlignmentOptions.Center;
            text.color = Color.white;
            text.raycastTarget = false;
            return text;
        }

        private Canvas FindRootCanvas()
        {
            var canvases = FindObjectsByType<Canvas>(FindObjectsInactive.Include);
            Canvas fallback = null;
            for (var index = 0; index < canvases.Length; index++)
            {
                var canvas = canvases[index];
                if (!canvas.isRootCanvas)
                {
                    continue;
                }

                if (canvas.name == "PawArenaCanvas")
                {
                    return canvas;
                }

                fallback ??= canvas;
            }

            return fallback;
        }

        private static Transform FindDescendant(Transform root, string objectName)
        {
            var transforms = root.GetComponentsInChildren<Transform>(true);
            for (var index = 0; index < transforms.Length; index++)
            {
                if (transforms[index].name == objectName)
                {
                    return transforms[index];
                }
            }

            return null;
        }
    }
}
