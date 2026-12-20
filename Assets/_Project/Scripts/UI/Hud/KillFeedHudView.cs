using PawArena.UI.Navigation;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace PawArena.UI.Hud
{
    /// <summary>Displays recent server-confirmed eliminations in the top-right gameplay HUD.</summary>
    [DisallowMultipleComponent]
    public sealed class KillFeedHudView : MonoBehaviour
    {
        private const string HudRootName = "HUDRoot";
        private const string GameplayHudRootName = "HUD_GameplayRoot";
        private const string RingOutCause = "RingOut";
        private const int MaxEntries = 5;
        private const float EntryHeight = 43f;
        private const float EntryGap = 6f;

        private static readonly Color32 KillerColor = new(255, 211, 65, 255);
        private static readonly Color32 VictimColor = new(255, 101, 117, 255);
        private static readonly Color32 OutcomeColor = new(216, 229, 240, 255);

        [SerializeField] private Canvas _parentCanvas = null;
        [SerializeField] private RectTransform _root = null;

        [Header("Layout")]
        [SerializeField] private Vector2 _anchoredPosition = new(-24f, -24f);
        [SerializeField] private Vector2 _size = new(430f, 220f);
        [SerializeField, Min(1f)] private float _entryLifetimeSeconds = 6f;

        private readonly CanvasGroup[] _entryGroups = new CanvasGroup[MaxEntries];
        private readonly TMP_Text[] _killerNames = new TMP_Text[MaxEntries];
        private readonly Image[] _actionIcons = new Image[MaxEntries];
        private readonly TMP_Text[] _victimNames = new TMP_Text[MaxEntries];
        private readonly TMP_Text[] _outcomeTexts = new TMP_Text[MaxEntries];
        private readonly FeedEntry[] _entries = new FeedEntry[MaxEntries];
        private readonly float[] _expiresAt = new float[MaxEntries];
        private bool _initialized;
        private bool _presentationVisible;

        /// <summary>Gets whether the feed root is currently shown.</summary>
        public bool IsVisible => _root != null && _root.gameObject.activeSelf;

        private void Awake()
        {
            if (!Initialize())
            {
                Debug.LogWarning("Kill feed HUD could not find a root canvas.", this);
                enabled = false;
                return;
            }

            ClearAndHide();
        }

        private void Update()
        {
            if (!_presentationVisible)
            {
                return;
            }

            var now = Time.unscaledTime;
            for (var index = 0; index < MaxEntries; index++)
            {
                if (!_entries[index].Visible) { continue; }
                float remaining = _expiresAt[index] - now;
                if (remaining > 0f)
                {
                    float enter = Mathf.Clamp01((_entryLifetimeSeconds - remaining) * 5);
                    var group = _entryGroups[index];
                    group.alpha = Mathf.Min(enter, Mathf.Clamp01(remaining * 2.8f));
                    float shift = 60 * (1 - enter) * (1 - enter);
                    ((RectTransform)group.transform).anchoredPosition =
                        new Vector2(shift, -index * (EntryHeight + EntryGap));
                    continue;
                }

                _entries[index].Visible = false;
                RenderEntry(index);
            }
        }

        private void OnValidate()
        {
            _size.x = Mathf.Max(240f, _size.x);
            _size.y = Mathf.Max(MaxEntries * (EntryHeight + EntryGap), _size.y);
            _entryLifetimeSeconds = Mathf.Max(1f, _entryLifetimeSeconds);
        }

        /// <summary>Initializes an authored feed or builds the complete runtime presentation.</summary>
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

            var gameplayRoot = ResolveGameplayRoot();
            _root ??= gameplayRoot.Find("KillFeedHud") as RectTransform;
            var hudRoot = _parentCanvas.transform.Find(HudRootName);
            var legacyRoot = (hudRoot?.Find("KillFeedHud") ??
                              _parentCanvas.transform.Find("KillFeedHud")) as RectTransform;
            if (_root == null && legacyRoot != null)
            {
                legacyRoot.SetParent(gameplayRoot, false);
                _root = legacyRoot;
            }

            if (_root != null && _root.parent != gameplayRoot)
            {
                _root.SetParent(gameplayRoot, false);
            }

            if (_root == null)
            {
                BuildView(gameplayRoot);
            }
            else if (!BindEntries())
            {
                return false;
            }

            _root.SetParent(hudRoot ?? _parentCanvas.transform, false);
            ConfigureRoot();
            RuntimeUiState.EnsureNonInteractiveNestedCanvas(_root.gameObject);
            _initialized = true;
            return true;
        }

        /// <summary>Adds one authoritative elimination with the newest entry at the top.</summary>
        public void ShowElimination(
            string attackerName,
            string eliminatedName,
            bool hasAttacker,
            string cause)
        {
            if (!Initialize())
            {
                return;
            }

            SetVisible(true);
            for (var index = MaxEntries - 1; index > 0; index--)
            {
                _entries[index] = _entries[index - 1];
                _expiresAt[index] = _expiresAt[index - 1];
                RenderEntry(index);
            }

            var safeVictimName = string.IsNullOrWhiteSpace(eliminatedName)
                ? "Unknown"
                : eliminatedName;
            var creditedKiller = hasAttacker && !string.IsNullOrWhiteSpace(attackerName);
            _entries[0] = new FeedEntry
            {
                KillerName = creditedKiller ? attackerName : string.Empty,
                VictimName = safeVictimName,
                Outcome = creditedKiller ? string.Empty : ResolveOutcome(cause),
                HasKiller = creditedKiller,
                Visible = true
            };
            _expiresAt[0] = Time.unscaledTime + _entryLifetimeSeconds;
            RenderEntry(0);
        }

        /// <summary>Backwards-compatible overload for callers without an elimination cause.</summary>
        public void ShowElimination(string attackerName, string eliminatedName, bool hasAttacker)
        {
            ShowElimination(attackerName, eliminatedName, hasAttacker, RingOutCause);
        }

        /// <summary>Shows or hides the whole feed without changing its entries.</summary>
        public void SetVisible(bool visible)
        {
            if (!Initialize())
            {
                return;
            }

            _presentationVisible = visible;
            RuntimeUiState.SetActive(_root.gameObject, visible);
        }

        /// <summary>Clears all entries and hides the feed.</summary>
        public void ClearAndHide()
        {
            if (!Initialize())
            {
                return;
            }

            for (var index = 0; index < MaxEntries; index++)
            {
                _entries[index] = default;
                _expiresAt[index] = 0f;
                RenderEntry(index);
            }

            _presentationVisible = false;
            RuntimeUiState.SetActive(_root.gameObject, false);
        }

        private void BuildView(Transform hudRoot)
        {
            var rootObject = new GameObject("KillFeedHud", typeof(RectTransform));
            rootObject.transform.SetParent(hudRoot, false);
            _root = rootObject.GetComponent<RectTransform>();
            var font = _parentCanvas.GetComponentInChildren<TMP_Text>(true)?.font;
            var iconSprite = ResolveActionIconSprite();

            for (var index = 0; index < MaxEntries; index++)
            {
                var row = CreateEntryRow(index, font, iconSprite);
                BindEntry(index, row);
                RenderEntry(index);
            }
        }

        private bool BindEntries()
        {
            var font = _parentCanvas.GetComponentInChildren<TMP_Text>(true)?.font;
            var iconSprite = ResolveActionIconSprite();
            for (var index = 0; index < MaxEntries; index++)
            {
                var row = _root.Find($"KillFeedEntry_{index}") as RectTransform;
                row ??= CreateEntryRow(index, font, iconSprite);
                EnsureEntryStructure(row, font, iconSprite);
                if (!BindEntry(index, row))
                {
                    return false;
                }
            }

            return true;
        }

        private RectTransform CreateEntryRow(int index, TMP_FontAsset font, Sprite iconSprite)
        {
            var rowObject = new GameObject(
                $"KillFeedEntry_{index}",
                typeof(RectTransform),
                typeof(CanvasGroup),
                typeof(Image),
                typeof(HorizontalLayoutGroup),
                typeof(ContentSizeFitter));
            rowObject.transform.SetParent(_root, false);
            var row = rowObject.GetComponent<RectTransform>();
            ConfigureEntryRow(row, index);
            EnsureEntryStructure(row, font, iconSprite);
            return row;
        }

        private static void ConfigureEntryRow(RectTransform row, int index)
        {
            row.anchorMin = Vector2.one;
            row.anchorMax = Vector2.one;
            row.pivot = Vector2.one;
            row.sizeDelta = new Vector2(0f, EntryHeight);
            row.anchoredPosition = new Vector2(0f, -index * (EntryHeight + EntryGap));
            row.localScale = Vector3.one;

            var group = GetOrAddComponent<CanvasGroup>(row.gameObject);
            RuntimeUiState.SetCanvasGroup(group, 0f, false, false);

            var background = GetOrAddComponent<Image>(row.gameObject);
            PlazaStyle.Skin(background, "Night", 3);
            background.color = new Color32(255, 255, 255, 221);
            background.raycastTarget = false;

            var layout = GetOrAddComponent<HorizontalLayoutGroup>(row.gameObject);
            layout.padding = new RectOffset(12, 12, 3, 3);
            layout.spacing = 6f;
            layout.childAlignment = TextAnchor.MiddleRight;
            layout.childControlWidth = true;
            layout.childControlHeight = true;
            layout.childForceExpandWidth = false;
            layout.childForceExpandHeight = false;

            var fitter = GetOrAddComponent<ContentSizeFitter>(row.gameObject);
            fitter.horizontalFit = ContentSizeFitter.FitMode.PreferredSize;
            fitter.verticalFit = ContentSizeFitter.FitMode.Unconstrained;
        }

        private static void EnsureEntryStructure(
            RectTransform row,
            TMP_FontAsset font,
            Sprite iconSprite)
        {
            ConfigureEntryRow(row, row.GetSiblingIndex());
            var legacyLabel = row.Find("Label");
            if (legacyLabel != null)
            {
                RuntimeUiState.SetActive(legacyLabel.gameObject, false);
            }

            EnsureEntryText(row, "KillerName", KillerColor, font);

            var iconTransform = row.Find("ActionIcon") as RectTransform;
            if (iconTransform == null)
            {
                var iconObject = new GameObject(
                    "ActionIcon",
                    typeof(RectTransform),
                    typeof(Image),
                    typeof(LayoutElement));
                iconObject.transform.SetParent(row, false);
                iconTransform = iconObject.GetComponent<RectTransform>();
            }

            var icon = GetOrAddComponent<Image>(iconTransform.gameObject);
            icon.sprite = iconSprite != null ? iconSprite : PlazaStyle.Art("Star");
            icon.color = Color.white;
            icon.preserveAspect = true;
            icon.raycastTarget = false;
            var iconLayout = GetOrAddComponent<LayoutElement>(iconTransform.gameObject);
            iconLayout.minWidth = 24f;
            iconLayout.preferredWidth = 24f;
            iconLayout.minHeight = 24f;
            iconLayout.preferredHeight = 24f;
            iconLayout.flexibleWidth = 0f;
            iconLayout.flexibleHeight = 0f;

            EnsureEntryText(row, "VictimName", VictimColor, font);
            EnsureEntryText(row, "OutcomeText", OutcomeColor, font);
        }

        private static TMP_Text EnsureEntryText(
            Transform row,
            string objectName,
            Color color,
            TMP_FontAsset font)
        {
            var text = row.Find(objectName)?.GetComponent<TMP_Text>();
            if (text == null)
            {
                var textObject = new GameObject(objectName, typeof(RectTransform), typeof(TextMeshProUGUI));
                textObject.transform.SetParent(row, false);
                text = textObject.GetComponent<TextMeshProUGUI>();
            }

            if (font != null)
            {
                text.font = font;
            }

            text.text = string.Empty;
            text.fontSize = 23f;
            text.fontStyle = FontStyles.Bold;
            text.alignment = TextAlignmentOptions.Midline;
            text.color = color;
            text.richText = false;
            text.textWrappingMode = TextWrappingModes.NoWrap;
            text.overflowMode = TextOverflowModes.Overflow;
            text.raycastTarget = false;
            return text;
        }

        private bool BindEntry(int index, RectTransform row)
        {
            _entryGroups[index] = row.GetComponent<CanvasGroup>();
            _killerNames[index] = row.Find("KillerName")?.GetComponent<TMP_Text>();
            _actionIcons[index] = row.Find("ActionIcon")?.GetComponent<Image>();
            _victimNames[index] = row.Find("VictimName")?.GetComponent<TMP_Text>();
            _outcomeTexts[index] = row.Find("OutcomeText")?.GetComponent<TMP_Text>();
            return _entryGroups[index] != null &&
                   _killerNames[index] != null &&
                   _actionIcons[index] != null &&
                   _victimNames[index] != null &&
                   _outcomeTexts[index] != null;
        }

        private void RenderEntry(int index)
        {
            var entry = _entries[index];
            RuntimeUiState.SetText(_killerNames[index], entry.KillerName ?? string.Empty);
            RuntimeUiState.SetText(_victimNames[index], entry.VictimName ?? string.Empty);
            RuntimeUiState.SetText(_outcomeTexts[index], entry.Outcome ?? string.Empty);
            RuntimeUiState.SetActive(_killerNames[index]?.gameObject, entry.HasKiller);
            RuntimeUiState.SetActive(_actionIcons[index]?.gameObject, entry.Visible);
            RuntimeUiState.SetActive(_victimNames[index]?.gameObject, entry.Visible);
            RuntimeUiState.SetActive(
                _outcomeTexts[index]?.gameObject,
                entry.Visible && !string.IsNullOrEmpty(entry.Outcome));
            if (entry.Visible)
            {
                _killerNames[index].color = entry.KillerName == "You" ? new Color32(114, 255, 174, 255) : KillerColor;
                _victimNames[index].color = entry.VictimName == "You" ? new Color32(255, 160, 93, 255) : VictimColor;
            }
            SetEntryVisible(index, entry.Visible);
        }

        private void ConfigureRoot()
        {
            _root.anchorMin = Vector2.one;
            _root.anchorMax = Vector2.one;
            _root.pivot = Vector2.one;
            _root.sizeDelta = _size;
            _root.anchoredPosition = _anchoredPosition + new Vector2(0, -36);
            if (_root.GetSiblingIndex() != _root.parent.childCount - 1)
            {
                _root.SetAsLastSibling();
            }
        }

        private void SetEntryVisible(int index, bool visible)
        {
            RuntimeUiState.SetCanvasGroup(
                _entryGroups[index],
                visible ? 1f : 0f,
                false,
                false);
        }

        private Sprite ResolveActionIconSprite()
        {
            var images = _parentCanvas.GetComponentsInChildren<Image>(true);
            for (var index = 0; index < images.Length; index++)
            {
                var sprite = images[index].sprite;
                if (sprite != null && sprite.name == "Stars_Icon")
                {
                    return sprite;
                }
            }

            return null;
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

        private Transform ResolveGameplayRoot()
        {
            var hudRoot = _parentCanvas != null
                ? _parentCanvas.transform.Find(HudRootName)
                : null;
            hudRoot ??= _parentCanvas.transform;
            var gameplayRoot = hudRoot.Find(GameplayHudRootName);
            if (gameplayRoot != null)
            {
                return gameplayRoot;
            }

            var rootObject = new GameObject(GameplayHudRootName, typeof(RectTransform));
            rootObject.transform.SetParent(hudRoot, false);
            var rect = rootObject.GetComponent<RectTransform>();
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.offsetMin = Vector2.zero;
            rect.offsetMax = Vector2.zero;
            return rect;
        }

        private static string ResolveOutcome(string cause)
        {
            return string.IsNullOrEmpty(cause) ||
                   string.Equals(cause, RingOutCause, System.StringComparison.OrdinalIgnoreCase)
                ? "fell off"
                : "gave up";
        }

        private static T GetOrAddComponent<T>(GameObject target) where T : Component
        {
            var component = target.GetComponent<T>();
            return component != null ? component : target.AddComponent<T>();
        }

        private struct FeedEntry
        {
            public string KillerName;
            public string VictimName;
            public string Outcome;
            public bool HasKiller;
            public bool Visible;
        }
    }
}
