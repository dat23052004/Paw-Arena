using PawArena.UI.Navigation;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace PawArena.UI.Hud
{
    /// <summary>Displays the selected ability below a non-overlapping in-match control guide.</summary>
    [DisallowMultipleComponent]
    public sealed class GameplayAbilityHudView : MonoBehaviour
    {
        private const string HudRootName = "HUDRoot";
        private const string LobbyHudRootName = "HUD_LobbyRoot";
        private const string GameplayHudRootName = "HUD_GameplayRoot";
        private const string EventWindowName = "Window_Event";
        private const string ModalDimmerName = "ModalDimmer";
        private const float ControlRowHeight = 28f;
        private const float ControlRowSpacing = 4f;

        private static readonly string[] ControlRootNames =
        {
            "Control_Punch",
            "Control_Grab",
            "Control_Lift",
            "Control_Jump",
            "Control_Ability",
            "Control_Emote"
        };

        private static readonly string[] LobbyHudSectionNames =
        {
            "HUD_NavigationPanel",
            "HUD_CurrencyPanel",
            "HUD_QuestPanel",
            "HUD_EventPanel",
            "HUD_ControlHintsPanel"
        };

        private static readonly string[] GameplayHudSectionNames =
        {
            "GameplayControlGuide",
            "GameplayAbilityHud",
            "KillFeedHud",
            "MatchPhaseHUD"
        };

        [SerializeField] private Canvas _parentCanvas = null;
        [SerializeField] private Sprite[] _abilityIcons = new Sprite[0];
        [SerializeField] private Sprite _keyboardKeySprite = null;

        [Header("Match Layout")]
        [SerializeField] private Vector2 _cardPosition = new(-26f, 24f);
        [SerializeField] private Vector2 _cardSize = new(156f, 176f);
        [SerializeField] private Vector2 _controlGuideSize = new(190f, 196f);
        [SerializeField, Min(0f)] private float _columnGap = 10f;
        [SerializeField, Min(0.75f)] private float _controlScale = 1.25f;

        [Header("Cooldown Presentation")]
        [SerializeField, Range(0.05f, 1f)] private float _cooldownIconAlpha = 0.28f;
        [SerializeField, Range(0.05f, 1f)] private float _readyIconAlpha = 1f;

        [Header("Runtime Bindings")]
        [SerializeField] private CanvasGroup _canvasGroup = null;
        [SerializeField] private Image _abilityIcon = null;
        [SerializeField] private TMP_Text _abilityNameText = null;
        [SerializeField] private GameObject _lobbyHudRoot = null;
        [SerializeField] private GameObject _gameplayHudRoot = null;

        private readonly RectTransform[] _controlRoots = new RectTransform[ControlRootNames.Length];

        private RectTransform _matchControlsRoot;
        private TextMeshProUGUI _escapeText;
        private int _shownStruggleCount = -1;
        private GameObject _eventWindow;
        private UIScreen _eventScreen;
        private GameObject _modalDimmer;
        private bool _initialized;
        private bool _lobbyHudOriginalActive;

        /// <summary>Gets whether the in-match skill card is visible.</summary>
        public bool IsVisible => _canvasGroup != null && _canvasGroup.gameObject.activeInHierarchy;

        private void Awake()
        {
            if (EnsureInitialized())
            {
                Hide();
            }
        }

        private void OnDisable()
        {
            ShowStruggle(-1, 0);
            SetMatchLayoutActive(false);
            HideCard();
        }

        private void OnValidate()
        {
            _cardSize.x = Mathf.Max(140f, _cardSize.x);
            _cardSize.y = Mathf.Max(160f, _cardSize.y);
            _controlGuideSize.x = Mathf.Max(170f, _controlGuideSize.x);
            _controlGuideSize.y = Mathf.Max(190f, _controlGuideSize.y);
            _columnGap = Mathf.Max(0f, _columnGap);
            _controlScale = Mathf.Max(0.75f, _controlScale);
            _cooldownIconAlpha = Mathf.Clamp(_cooldownIconAlpha, 0.05f, 1f);
            _readyIconAlpha = Mathf.Clamp(_readyIconAlpha, _cooldownIconAlpha, 1f);
        }

        /// <summary>Shows the selected ability below the control guide and hides Event UI.</summary>
        public void ShowAbility(int abilityIndex, string displayName, float cooldownNormalized, float seconds)
        {
            if (!EnsureInitialized() || _canvasGroup == null)
            {
                return;
            }

            SetMatchLayoutActive(true);
            CloseOpenEventWindow();
            if (_canvasGroup != null)
            {
                RuntimeUiState.SetActive(_canvasGroup.gameObject, true);
            }

            RuntimeUiState.SetCanvasGroup(_canvasGroup, 1f, false, false);
            RuntimeUiState.SetText(_abilityNameText, displayName);

            if (_abilityIcon != null)
            {
                var icon = abilityIndex >= 0 && abilityIndex < _abilityIcons.Length
                    ? _abilityIcons[abilityIndex]
                    : null;
                if (_abilityIcon.sprite != icon)
                {
                    _abilityIcon.sprite = icon;
                }

                Color iconColor = icon == null
                    ? new Color32(193, 156, 255, 255)
                    : Color.white;
                if (_abilityIcon.color != iconColor)
                {
                    _abilityIcon.color = iconColor;
                }

                var preserveAspect = icon != null;
                if (_abilityIcon.preserveAspect != preserveAspect)
                {
                    _abilityIcon.preserveAspect = preserveAspect;
                }
            }

            SetCooldown(cooldownNormalized, seconds);
        }

        /// <summary>Enables the gameplay-owned HUD root before the ready countdown begins.</summary>
        public void ShowGameplayLayout()
        {
            if (!EnsureInitialized())
            {
                return;
            }

            SetMatchLayoutActive(true);
            CloseOpenEventWindow();
        }

        /// <summary>Initializes the ability presentation under the resolved game HUD canvas.</summary>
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
            _initialized = false;
            if (!EnsureInitialized())
            {
                return false;
            }

            Hide();
            return true;
        }

        public void ShowStruggle(int count, int goal)
        {
            if (count == _shownStruggleCount || !_initialized) { return; }
            _shownStruggleCount = count;
            if (count < 0)
            {
                if (_escapeText != null) { RuntimeUiState.SetActive(_escapeText.transform.parent.gameObject, false); }
                return;
            }
            if (_escapeText == null)
            {
                var panel = new GameObject("StruggleHint", typeof(RectTransform), typeof(Image));
                var rect = (RectTransform)panel.transform;
                rect.SetParent(ResolveHudRoot(), false);
                rect.anchorMin = rect.anchorMax = new Vector2(.5f, .18f);
                rect.sizeDelta = new Vector2(368, 44);
                var background = panel.GetComponent<Image>();
                background.color = new Color32(20, 25, 44, 215);
                background.raycastTarget = false;
                _escapeText = CreateAnchoredText(rect, "Progress", "", Vector2.zero, new Vector2(352, 38),
                    20, _abilityNameText != null ? _abilityNameText.font : null);
            }
            RuntimeUiState.SetActive(_escapeText.transform.parent.gameObject, true);
            _escapeText.SetText("Escape    A / D  or  W / S     {0} / {1}", count, goal);
        }

        /// <summary>Dims the ability icon while the gameplay-owned cooldown is active.</summary>
        public void SetCooldown(float normalized, float seconds)
        {
            _ = seconds;
            normalized = Mathf.Clamp01(normalized);
            if (_abilityIcon == null)
            {
                return;
            }

            var iconColor = _abilityIcon.color;
            var targetAlpha = Mathf.Lerp(_readyIconAlpha, _cooldownIconAlpha, normalized);
            if (Mathf.Approximately(iconColor.a, targetAlpha))
            {
                return;
            }

            iconColor.a = targetAlpha;
            _abilityIcon.color = iconColor;
        }

        /// <summary>Hides the skill card, restores lobby navigation, and returns controls to lobby layout.</summary>
        public void Hide()
        {
            if (!EnsureInitialized())
            {
                return;
            }

            HideCard();

            SetMatchLayoutActive(false);
        }

        private bool EnsureInitialized()
        {
            if (_initialized)
            {
                return true;
            }

            _initialized = TryBindOrBuild();
            return _initialized;
        }

        private bool TryBindOrBuild()
        {
            _parentCanvas ??= FindRootCanvas();
            if (_parentCanvas == null)
            {
                return false;
            }

            var hudRoot = ResolveHudRoot();
            BindHudOwnershipRoots(hudRoot);
            BindHudElements();
            var gameplayRoot = _gameplayHudRoot.transform;
            EnsureMatchControlsRoot(gameplayRoot);
            var existing = gameplayRoot.Find("GameplayAbilityHud");
            var legacy = hudRoot.Find("GameplayAbilityHud") ??
                         _parentCanvas.transform.Find("GameplayAbilityHud");
            if (existing == null && legacy != null && legacy != gameplayRoot)
            {
                legacy.SetParent(gameplayRoot, false);
                existing = legacy;
            }

            if (existing != null && BindExisting(existing))
            {
                RuntimeUiState.EnsureNonInteractiveNestedCanvas(existing.gameObject);
                return true;
            }

            BuildView(gameplayRoot);
            RuntimeUiState.EnsureNonInteractiveNestedCanvas(_canvasGroup?.gameObject);
            return _canvasGroup != null && _abilityIcon != null && _abilityNameText != null;
        }

        private void BindHudElements()
        {
            var transforms = _parentCanvas.GetComponentsInChildren<RectTransform>(true);
            for (var index = 0; index < transforms.Length; index++)
            {
                if (transforms[index].name == EventWindowName)
                {
                    _eventWindow = transforms[index].gameObject;
                    _eventScreen = _eventWindow.GetComponent<UIScreen>();
                }
                else if (transforms[index].name == ModalDimmerName)
                {
                    _modalDimmer = transforms[index].gameObject;
                }
            }
        }

        private void BindHudOwnershipRoots(Transform hudRoot)
        {
            var lobbyRoot = EnsureOwnershipRoot(hudRoot, LobbyHudRootName);
            var gameplayRoot = EnsureOwnershipRoot(hudRoot, GameplayHudRootName);
            _lobbyHudRoot = lobbyRoot.gameObject;
            _gameplayHudRoot = gameplayRoot.gameObject;
            _lobbyHudOriginalActive = _lobbyHudRoot.activeSelf;

            MoveNamedChildren(hudRoot, lobbyRoot, LobbyHudSectionNames);
            MoveNamedChildren(hudRoot, gameplayRoot, GameplayHudSectionNames);
        }

        private static RectTransform EnsureOwnershipRoot(Transform hudRoot, string rootName)
        {
            var existing = hudRoot.Find(rootName) as RectTransform;
            if (existing == null)
            {
                var rootObject = new GameObject(rootName, typeof(RectTransform));
                rootObject.transform.SetParent(hudRoot, false);
                existing = rootObject.GetComponent<RectTransform>();
            }

            existing.anchorMin = Vector2.zero;
            existing.anchorMax = Vector2.one;
            existing.pivot = new Vector2(0.5f, 0.5f);
            existing.offsetMin = Vector2.zero;
            existing.offsetMax = Vector2.zero;
            existing.localScale = Vector3.one;
            existing.localRotation = Quaternion.identity;
            return existing;
        }

        private static void MoveNamedChildren(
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

        private void EnsureMatchControlsRoot(Transform gameplayRoot)
        {
            var existing = gameplayRoot.Find("GameplayControlGuide");
            var hudRoot = ResolveHudRoot();
            var legacy = hudRoot.Find("GameplayControlGuide") ??
                         _parentCanvas.transform.Find("GameplayControlGuide");
            if (existing == null && legacy != null && legacy != gameplayRoot)
            {
                legacy.SetParent(gameplayRoot, false);
                existing = legacy;
            }

            if (existing != null)
            {
                _matchControlsRoot = existing as RectTransform;
            }
            else
            {
                var root = new GameObject("GameplayControlGuide", typeof(RectTransform));
                root.transform.SetParent(gameplayRoot, false);
                _matchControlsRoot = root.GetComponent<RectTransform>();
            }

            _matchControlsRoot.anchorMin = new Vector2(1f, 0f);
            _matchControlsRoot.anchorMax = new Vector2(1f, 0f);
            _matchControlsRoot.pivot = new Vector2(1f, 0f);
            _matchControlsRoot.sizeDelta = _controlGuideSize;
            _matchControlsRoot.anchoredPosition = new Vector2(
                _cardPosition.x,
                _cardPosition.y + _cardSize.y + _columnGap);
            BindAuthoredControlRows();
            EnsureBaseControlRows();
            EnsureSupplementalControlRows();
            LayoutControlRows();
            RuntimeUiState.SetActive(_matchControlsRoot.gameObject, false);
        }

        private void BindAuthoredControlRows()
        {
            for (var index = 0; index < ControlRootNames.Length; index++)
            {
                _controlRoots[index] =
                    _matchControlsRoot.Find(ControlRootNames[index]) as RectTransform;
            }
        }

        private void EnsureBaseControlRows()
        {
            var sourceRoot = FindDescendant(_parentCanvas.transform, "HUD_ControlHintsPanel");
            if (sourceRoot == null)
            {
                return;
            }

            for (var index = 0; index < 4; index++)
            {
                if (_controlRoots[index] != null)
                {
                    continue;
                }

                var source = sourceRoot.Find(ControlRootNames[index]);
                if (source == null)
                {
                    continue;
                }

                var clone = Instantiate(source.gameObject, _matchControlsRoot, false);
                clone.name = ControlRootNames[index];
                _controlRoots[index] = clone.GetComponent<RectTransform>();
            }
        }

        private void EnsureSupplementalControlRows()
        {
            if (_controlRoots[4] == null)
            {
                _controlRoots[4] = CreateControlRow("Control_Ability", "Q", "Ability");
            }

            if (_controlRoots[5] == null)
            {
                _controlRoots[5] = CreateControlRow("Control_Emote", "G", "Emote");
            }
        }

        private RectTransform CreateControlRow(string objectName, string key, string action)
        {
            var rowObject = new GameObject(objectName, typeof(RectTransform));
            rowObject.transform.SetParent(_matchControlsRoot, false);
            var row = rowObject.GetComponent<RectTransform>();
            row.sizeDelta = new Vector2(_controlGuideSize.x, ControlRowHeight);

            var keyObject = new GameObject("Key", typeof(RectTransform), typeof(Image));
            keyObject.transform.SetParent(row, false);
            var keyRect = keyObject.GetComponent<RectTransform>();
            keyRect.anchorMin = new Vector2(0.5f, 0.5f);
            keyRect.anchorMax = new Vector2(0.5f, 0.5f);
            keyRect.pivot = new Vector2(0.5f, 0.5f);
            keyRect.sizeDelta = new Vector2(38f, 24f);
            keyRect.anchoredPosition = new Vector2(-38f, 0f);
            var keyImage = keyObject.GetComponent<Image>();
            keyImage.sprite = _keyboardKeySprite;
            keyImage.type = Image.Type.Simple;
            keyImage.preserveAspect = _keyboardKeySprite != null;
            keyImage.color = _keyboardKeySprite != null
                ? Color.white
                : new Color32(20, 48, 78, 255);
            keyImage.raycastTarget = false;

            var font = _abilityNameText != null
                ? _abilityNameText.font
                : _parentCanvas.GetComponentInChildren<TMP_Text>(true)?.font;
            CreateAnchoredText(keyObject.transform, "Label", key, Vector2.zero,
                new Vector2(34f, 22f), 16f, font);
            CreateAnchoredText(row, "Action", action, new Vector2(25f, 0f),
                new Vector2(88f, 26f), 17f, font);
            return row;
        }

        private void LayoutControlRows()
        {
            var top = (_controlGuideSize.y - ControlRowHeight) * 0.5f;
            for (var index = 0; index < _controlRoots.Length; index++)
            {
                var control = _controlRoots[index];
                if (control == null)
                {
                    continue;
                }

                control.SetParent(_matchControlsRoot, false);
                control.anchorMin = new Vector2(0.5f, 0.5f);
                control.anchorMax = new Vector2(0.5f, 0.5f);
                control.pivot = new Vector2(0.5f, 0.5f);
                control.sizeDelta = new Vector2(_controlGuideSize.x, ControlRowHeight);
                control.anchoredPosition = new Vector2(
                    0f,
                    top - index * (ControlRowHeight + ControlRowSpacing));
                control.localScale = Vector3.one * _controlScale;
                control.localRotation = Quaternion.identity;
                RuntimeUiState.SetActive(control.gameObject, true);
            }
        }

        private bool BindExisting(Transform root)
        {
            _canvasGroup = root.GetComponent<CanvasGroup>();
            _abilityIcon = root.Find("AbilityIcon")?.GetComponent<Image>();
            _abilityNameText = root.Find("AbilityName")?.GetComponent<TMP_Text>();
            return _canvasGroup != null && _abilityIcon != null && _abilityNameText != null;
        }

        private void BuildView(Transform parent)
        {
            var root = new GameObject(
                "GameplayAbilityHud",
                typeof(RectTransform),
                typeof(CanvasGroup),
                typeof(Image));
            root.transform.SetParent(parent, false);
            var rootRect = root.GetComponent<RectTransform>();
            ConfigureCardRect(rootRect);
            var background = root.GetComponent<Image>();
            background.color = new Color32(66, 42, 117, 242);
            background.raycastTarget = false;
            _canvasGroup = root.GetComponent<CanvasGroup>();

            var iconSize = Mathf.Min(_cardSize.x - 28f, _cardSize.y - 58f);
            var iconObject = new GameObject("AbilityIcon", typeof(RectTransform), typeof(Image));
            iconObject.transform.SetParent(root.transform, false);
            var iconRect = iconObject.GetComponent<RectTransform>();
            iconRect.anchorMin = new Vector2(0.5f, 1f);
            iconRect.anchorMax = new Vector2(0.5f, 1f);
            iconRect.pivot = new Vector2(0.5f, 1f);
            iconRect.sizeDelta = new Vector2(iconSize, iconSize);
            iconRect.anchoredPosition = new Vector2(0f, -10f);
            _abilityIcon = iconObject.GetComponent<Image>();
            _abilityIcon.raycastTarget = false;

            var font = parent.GetComponentInChildren<TMP_Text>(true)?.font;
            _abilityNameText = CreateText(root.transform, "AbilityName", string.Empty,
                new Vector2(0f, 21f), new Vector2(_cardSize.x - 16f, 42f), 25f, font);

            var keyBadge = new GameObject("AbilityKey", typeof(RectTransform), typeof(Image));
            keyBadge.transform.SetParent(root.transform, false);
            var keyRect = keyBadge.GetComponent<RectTransform>();
            keyRect.anchorMin = new Vector2(1f, 1f);
            keyRect.anchorMax = new Vector2(1f, 1f);
            keyRect.pivot = new Vector2(1f, 1f);
            keyRect.sizeDelta = new Vector2(48f, 48f);
            keyRect.anchoredPosition = new Vector2(-4f, -4f);
            var keyImage = keyBadge.GetComponent<Image>();
            keyImage.color = new Color32(20, 48, 93, 255);
            keyImage.raycastTarget = false;
            CreateText(keyBadge.transform, "Label", "Q", new Vector2(0f, 24f),
                new Vector2(44f, 44f), 28f, font);
        }

        private void ConfigureCardRect(RectTransform rootRect)
        {
            rootRect.anchorMin = new Vector2(1f, 0f);
            rootRect.anchorMax = new Vector2(1f, 0f);
            rootRect.pivot = new Vector2(1f, 0f);
            rootRect.sizeDelta = _cardSize;
            rootRect.anchoredPosition = _cardPosition;
        }

        private void SetMatchLayoutActive(bool active)
        {
            if (_lobbyHudRoot != null)
            {
                RuntimeUiState.SetActive(
                    _lobbyHudRoot,
                    !active && _lobbyHudOriginalActive);
            }

            if (_gameplayHudRoot != null)
            {
                RuntimeUiState.SetActive(_gameplayHudRoot, active);
            }

            if (_matchControlsRoot != null)
            {
                RuntimeUiState.SetActive(_matchControlsRoot.gameObject, active);
            }
        }

        private void HideCard()
        {
            if (_canvasGroup == null)
            {
                return;
            }

            RuntimeUiState.SetActive(_canvasGroup.gameObject, false);
        }

        private void CloseOpenEventWindow()
        {
            if (_eventScreen != null)
            {
                _eventScreen.Hide();
            }
            else
            {
                RuntimeUiState.SetActive(_eventWindow, false);
            }

            RuntimeUiState.SetActive(_modalDimmer, false);
        }

        private static TextMeshProUGUI CreateAnchoredText(
            Transform parent,
            string name,
            string value,
            Vector2 anchoredPosition,
            Vector2 size,
            float fontSize,
            TMP_FontAsset font)
        {
            var textObject = new GameObject(name, typeof(RectTransform), typeof(TextMeshProUGUI));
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
            text.fontSizeMin = Mathf.Max(11f, fontSize - 5f);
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

        private Transform ResolveHudRoot()
        {
            var hudRoot = _parentCanvas != null
                ? _parentCanvas.transform.Find(HudRootName)
                : null;
            return hudRoot != null ? hudRoot : _parentCanvas.transform;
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

        private static TextMeshProUGUI CreateText(Transform parent, string name, string value,
            Vector2 anchoredPosition, Vector2 size, float fontSize, TMP_FontAsset font)
        {
            var textObject = new GameObject(name, typeof(RectTransform), typeof(TextMeshProUGUI));
            textObject.transform.SetParent(parent, false);
            var rect = textObject.GetComponent<RectTransform>();
            rect.anchorMin = new Vector2(0.5f, 0f);
            rect.anchorMax = new Vector2(0.5f, 0f);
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
            text.fontSizeMin = Mathf.Max(12f, fontSize - 8f);
            text.alignment = TextAlignmentOptions.Center;
            text.color = Color.white;
            text.raycastTarget = false;
            return text;
        }
    }
}
