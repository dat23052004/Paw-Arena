using PawArena.UI.Navigation;
using PawArena.Core.Match;
using static PawArena.UI.PlazaStyle;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace PawArena.UI.Hud
{
    /// <summary>Non-interactive round headers, countdowns and phase banners on the shared game HUD.</summary>
    [DisallowMultipleComponent]
    public sealed class MatchPhaseHudView : MonoBehaviour
    {
        private const string HudRootName = "HUDRoot";
        private const string GameplayHudRootName = "HUD_GameplayRoot";
        private const string ViewName = "MatchPhaseHUD";

        private GameObject _root;
        private GameObject _bannerRoot;
        private TMP_Text _round;
        private TMP_Text _mapName;
        private TMP_Text _banner;
        private TMP_Text _warning;
        private Image _background;
        private CanvasGroup _fade;
        private RectTransform _counters;
        private MatchAssignment _roster;
        private readonly Image[] _portraits = new Image[AuthoritativeMatchServer.MaximumLobbyMembers];
        private readonly Image[] _frames = new Image[AuthoritativeMatchServer.MaximumLobbyMembers];
        private readonly Image[] _out = new Image[AuthoritativeMatchServer.MaximumLobbyMembers];
        private Image _flash;
        private TMP_Text _clock;
        private TMP_Text _alive;
        private TMP_Text _objective;
        private int _lastTime = int.MinValue;
        private int _lastCount = -1;
        private float _bannerStart;
        private float _hideBannerAt;
        private float _tickStart;
        private bool _counting;
        private string _pendingPhase;
        private bool _pendingUrgent;
        private int _shownRound = -1;
        private int _warningSeconds = -1;
        private string _shownMap;
        private string _warningName;

        /// <summary>Binds the authored MatchPhaseHUD under HUDRoot, with a runtime fallback for old prefabs.</summary>
        public void Initialize(Transform canvas, Transform fontSource)
        {
            if (_root != null || canvas == null)
            {
                return;
            }

            var canvasTransform = ResolveCanvasTransform(canvas);
            var hudRoot = canvasTransform.Find(HudRootName) ?? canvasTransform;
            var gameplayRoot = ResolveGameplayRoot(hudRoot);
            var rootTransform = gameplayRoot.Find(ViewName);
            var legacyRoot = hudRoot.Find(ViewName) ?? canvasTransform.Find(ViewName);
            if (rootTransform == null && legacyRoot != null && legacyRoot != gameplayRoot)
            {
                legacyRoot.SetParent(gameplayRoot, false);
                rootTransform = legacyRoot;
            }

            var font = fontSource != null
                ? fontSource.GetComponentInChildren<TMP_Text>(true)?.font
                : null;
            if (rootTransform == null)
            {
                rootTransform = BuildRoot(gameplayRoot);
            }

            _root = rootTransform.gameObject;
            ConfigureRoot(rootTransform as RectTransform);
            BindOrBuildChildren(rootTransform, font);
            // The round also belongs to spectators, independently of the ability controls.
            rootTransform.SetParent(hudRoot, false);
            ConfigureHeader(rootTransform);
            RuntimeUiState.EnsureNonInteractiveNestedCanvas(_root);
            Hide();
        }

        /// <summary>Displays the last countdown seconds without inventing a second gameplay clock.</summary>
        public void ShowCountdown(int round, string mapName, int seconds)
        {
            ShowHeader(round, mapName);
            _round.gameObject.SetActive(true);
            _mapName.gameObject.SetActive(true);
            _counters.anchoredPosition = Vector2.zero;
            _warning.rectTransform.anchoredPosition = new Vector2(0, _counters.gameObject.activeSelf ? -268 : -130);
            _counting = true;
            ShowBanner(Mathf.Max(1, seconds).ToString(), new Color(0f, 0f, 0f, 0f), 0f);
            if (_banner != null)
            {
                _banner.color = new Color32(255, 219, 66, 255);
            }
        }

        /// <summary>Displays the server-authorized start and keeps round/map identification visible.</summary>
        public void ShowGo(int round, string mapName)
        {
            ShowHeader(round, mapName);
            _counting = true;
            _round.gameObject.SetActive(false);
            _mapName.gameObject.SetActive(false);
            _counters.anchoredPosition = new Vector2(0, 85);
            _warning.rectTransform.anchoredPosition = new Vector2(0, _counters.gameObject.activeSelf ? -183 : -76);
            ShowBanner("GO!", new Color(0f, 0f, 0f, 0f), 1.25f);
            if (_banner != null)
            {
                _banner.color = new Color32(105, 255, 75, 255);
            }
        }

        /// <summary>Pulses the final seconds only for arenas ending at a deadline.</summary>
        public void ShowFinalSecond(int seconds)
        {
            _counting = true;
            ShowBanner(seconds.ToString(), Color.clear, .9f);
            _banner.fontSizeMax = 73;
            _banner.color = new Color32(255, 110, 76, 255);
            _background.rectTransform.anchoredPosition = new Vector2(0, 68);
            _flash.color = new Color32(255, 78, 54, 123);
        }

        /// <summary>Shows a time-bounded phase announcement without blocking input.</summary>
        public void ShowPhase(string phase, bool suddenDeath)
        {
            if (string.IsNullOrWhiteSpace(phase)) { return; }
            if (_counting && _hideBannerAt > Time.unscaledTime)
            {
                _pendingPhase = phase;
                _pendingUrgent = suddenDeath;
                return;
            }
            _counting = false;
            ShowBanner(
                phase,
                suddenDeath
                    ? new Color32(210, 105, 20, 240)
                    : new Color32(170, 30, 50, 240),
                3f);
        }

        /// <summary>Updates the final seconds before the next configured map event.</summary>
        public void SetWarning(string name, int seconds)
        {
            if (_warning == null || (_warningName == name && _warningSeconds == seconds))
            {
                return;
            }

            _warningName = name;
            _warningSeconds = seconds;
            _warning.text = seconds > 0 ? $"{name} in {seconds}s" : string.Empty;
        }

        /// <summary>Clears and hides the entire match phase section from its root parent.</summary>
        public void Hide()
        {
            if (_root == null)
            {
                return;
            }

            _lastCount = -1;
            _lastTime = int.MinValue;
            _pendingPhase = null;
            _counting = false;
            SetWarning(null, 0);
            RuntimeUiState.SetActive(_root, false);
            _hideBannerAt = 0f;
        }

        /// <summary>Shows the authoritative roster and deadline. Untimed arenas have no clock.</summary>
        public void SetRoundStatus(int active, int total, int seconds, string objective)
        {
            if (!_clock || !_counters.gameObject.activeSelf) { return; }
            if (_lastCount != active)
            {
                _lastCount = active;
                _alive.text = $"<color=#79FFCD>{active}</color>/{total} alive";
            }
            if (_objective.text != objective) { _objective.text = objective; }
            if (_lastTime == seconds) { return; }
            _lastTime = seconds;
            _clock.transform.parent.gameObject.SetActive(seconds >= 0);
            ((RectTransform)_alive.transform.parent).anchoredPosition =
                new Vector2(seconds < 0 ? 0 : 71, -128);
            if (seconds < 0) { return; }
            _clock.transform.localScale = Vector3.one;
            _clock.text = $"{seconds / 60}:{seconds % 60:00}";
            _clock.color = seconds <= 10 ? new Color32(255, 105, 91, 255) : new Color32(255, 226, 100, 255);
            _tickStart = Time.unscaledTime;
        }

        /// <summary>Reuses roster slots across rounds, using the same portraits as Social.</summary>
        public void BindRoster(MatchAssignment assignment, string localId, System.Func<string, Sprite> portrait,
            bool showRoundStatus)
        {
            _counters.gameObject.SetActive(showRoundStatus);
            _roster = showRoundStatus ? assignment : null;
            if (!showRoundStatus) { return; }
            int count = assignment.Participants.Count;
            float pitch = Mathf.Min(66, 680f / count);
            for (int i = 0; i < _frames.Length; i++)
            {
                if (i >= count || portrait == null)
                {
                    if (_frames[i]) { _frames[i].gameObject.SetActive(false); }
                    continue;
                }
                if (!_frames[i])
                {
                    var frame = Graphic(_counters, "Contender", null, 0, -189, 59, 59);
                    _frames[i] = frame;
                    _portraits[i] = Graphic(frame.transform, "Portrait", null, 0, 0, 55, 55);
                    _out[i] = Graphic(frame.transform, "Eliminated", Art("Cross"), 0, 0, 34, 34);
                }
                var member = assignment.Participants[i];
                var tile = _frames[i];
                tile.gameObject.SetActive(true);
                tile.rectTransform.anchoredPosition = new Vector2((i - .5f * (count - 1)) * pitch, -189);
                tile.rectTransform.localScale = Vector3.one * (pitch / 66);
                string skin = !member.HasTeam ? "Blue" : (member.TeamIndex % 3) switch
                {
                    0 => "Ice",
                    1 => "Pink",
                    _ => "Green"
                };
                Skin(tile, member.PlayerId == localId ? "Gold" : skin, 2);
                _portraits[i].sprite = portrait(member.PlayerId);
                _portraits[i].color = Color.white;
                _portraits[i].enabled = _portraits[i].sprite;
                _out[i].gameObject.SetActive(false);
            }
        }

        /// <summary>Marks an elimination only when confirmed by the host.</summary>
        public void MarkOut(string playerId)
        {
            if (_roster == null) { return; }
            for (int i = 0; i < _roster.Participants.Count; i++)
            {
                if (_roster.Participants[i].PlayerId != playerId || !_frames[i]) { continue; }
                _frames[i].color = new Color32(93, 104, 141, 225);
                _portraits[i].color = new Color32(150, 150, 167, 160);
                _out[i].gameObject.SetActive(true);
                return;
            }
        }

        private void ConfigureHeader(Transform parent)
        {
            var top = new Vector2(.5f, 1);
            var counters = Rect(parent, "Round status", 0, 0, 600, 0);
            _counters = counters;
            counters.anchorMin = counters.anchorMax = top;
            _round.rectTransform.anchoredPosition = new Vector2(0, -36);
            _mapName.rectTransform.anchoredPosition = new Vector2(0, -79);
            _warning.rectTransform.anchoredPosition = new Vector2(0, -208);
            _round.fontSize = 41;
            _mapName.fontSize = 27;
            _warning.fontSize = 31;
            var timePlate = Graphic(counters, "Match clock", null, -92, -128, 132, 46);
            var alivePlate = Graphic(counters, "Survivors", null, 71, -128, 176, 46);
            Skin(timePlate, "Night", 3);
            Skin(alivePlate, "Night", 3);
            _clock = Text(timePlate.transform, "", 0, 1, 112, 42, 30);
            _alive = Text(alivePlate.transform, "", 0, 1, 165, 42, 25);
            _objective = Text(counters, "", 0, -238, 780, 37, 27);
            if (!_bannerRoot.TryGetComponent(out _fade)) { _fade = _bannerRoot.AddComponent<CanvasGroup>(); }
            _fade.blocksRaycasts = false;
            _background.rectTransform.anchorMin = _background.rectTransform.anchorMax = new Vector2(.5f, .656f);
            Skin(_background, "Night", 1.5f);
            _flash = Graphic(_bannerRoot.transform, "Pulse", Art("Glow"), 0, 0, 380, 245);
            _flash.transform.SetAsFirstSibling();
            _flash.color = new Color32(255, 215, 75, 135);
        }

        private void Update()
        {
            if (!_root || !_root.activeInHierarchy) { return; }
            float now = Time.unscaledTime;
            if (_lastTime >= 0 && _lastTime <= 10)
            {
                _clock.transform.localScale = Vector3.one * (1 + .18f * Mathf.Clamp01(1 - (now - _tickStart) * 4));
            }
            if (!_bannerRoot.activeSelf) { return; }
            float t = Mathf.Clamp01((now - _bannerStart) / .32f);
            float pop = 1 - t;
            _bannerRoot.transform.localScale = Vector3.one * (1 + pop * pop * (1.4f * t - .2f));
            if (_counting) { _flash.transform.localScale = Vector3.one * (.72f + .38f * t); }
            if (_hideBannerAt <= 0f) { return; }
            _fade.alpha = Mathf.Clamp01((_hideBannerAt - now) * 3.5f);
            if (now < _hideBannerAt) { return; }
            _bannerRoot.SetActive(false);
            _hideBannerAt = 0f;
            _counting = false;
            if (_pendingPhase != null)
            {
                var phase = _pendingPhase;
                _pendingPhase = null;
                ShowPhase(phase, _pendingUrgent);
            }
        }

        private void ShowHeader(int number, string name)
        {
            if (_root == null)
            {
                return;
            }

            RuntimeUiState.SetActive(_root, true);
            if (_round != null && _shownRound != number)
            {
                _shownRound = number;
                _round.SetText("Round {0}", number);
            }

            if (_mapName != null && _shownMap != name)
            {
                _shownMap = name;
                _mapName.text = name;
            }
        }

        private void ShowBanner(string label, Color color, float duration)
        {
            if (_root == null || _bannerRoot == null || _banner == null || _background == null)
            {
                return;
            }

            RuntimeUiState.SetActive(_root, true);
            RuntimeUiState.SetActive(_bannerRoot, true);
            _banner.text = label;
            _banner.color = Color.white;
            _bannerStart = Time.unscaledTime;
            _fade.alpha = 1f;
            _bannerRoot.transform.localScale = Vector3.one * .8f;
            _flash.gameObject.SetActive(_counting);
            _flash.color = new Color32(255, 215, 75, 135);
            _background.enabled = !_counting;
            _background.color = Color.white;
            if (!_counting) { _banner.color = Color.Lerp(color, Color.white, .55f); }
            _banner.fontSizeMax = _counting ? 112f : 47f;
            _background.rectTransform.sizeDelta = _counting
                ? new Vector2(370, 155)
                : new Vector2(Mathf.Clamp(label.Length * 33 + 130, 390, 850), 85);
            _background.rectTransform.anchoredPosition = new Vector2(0, _counting ? 0 : 35);
            _hideBannerAt = duration > 0f ? Time.unscaledTime + duration : 0f;
        }

        private void BindOrBuildChildren(Transform root, TMP_FontAsset font)
        {
            _round = BindOrCreateLabel(
                root,
                "Round",
                font,
                38f,
                new Vector2(0.5f, 1f),
                new Vector2(0f, -55f),
                new Vector2(600f, 52f));
            _mapName = BindOrCreateLabel(
                root,
                "MapName",
                font,
                25f,
                new Vector2(0.5f, 1f),
                new Vector2(0f, -98f),
                new Vector2(600f, 40f));
            _warning = BindOrCreateLabel(
                root,
                "PhaseWarning",
                font,
                25f,
                new Vector2(0.5f, 1f),
                new Vector2(0f, -140f),
                new Vector2(800f, 40f));
            _warning.color = new Color32(255, 207, 68, 255);

            var bannerTransform = root.Find("PhaseBanner");
            if (bannerTransform == null)
            {
                var bannerObject = new GameObject(
                    "PhaseBanner",
                    typeof(RectTransform),
                    typeof(Image));
                bannerObject.transform.SetParent(root, false);
                bannerTransform = bannerObject.transform;
            }

            _bannerRoot = bannerTransform.gameObject;
            var bannerRect = bannerTransform as RectTransform;
            bannerRect.anchorMin = new Vector2(0.12f, 0.66f);
            bannerRect.anchorMax = new Vector2(0.88f, 0.66f);
            bannerRect.pivot = new Vector2(0.5f, 0.5f);
            bannerRect.sizeDelta = new Vector2(0f, 94f);
            bannerRect.anchoredPosition = Vector2.zero;
            _background = bannerTransform.GetComponent<Image>() ??
                          bannerTransform.gameObject.AddComponent<Image>();
            _background.raycastTarget = false;
            _banner = BindOrCreateLabel(
                bannerTransform,
                "Label",
                font,
                56f,
                new Vector2(0.5f, 0.5f),
                Vector2.zero,
                Vector2.zero);
            _banner.rectTransform.anchorMin = Vector2.zero;
            _banner.rectTransform.anchorMax = Vector2.one;
            _banner.rectTransform.offsetMin = new Vector2(14f, 0f);
            _banner.rectTransform.offsetMax = new Vector2(-14f, 0f);
            _banner.enableAutoSizing = true;
            _banner.fontSizeMin = 24f;
            _banner.fontSizeMax = 56f;
        }

        private static Transform BuildRoot(Transform hudRoot)
        {
            var root = new GameObject(ViewName, typeof(RectTransform));
            root.transform.SetParent(hudRoot, false);
            return root.transform;
        }

        private static Transform ResolveGameplayRoot(Transform hudRoot)
        {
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
            rect.pivot = new Vector2(0.5f, 0.5f);
            rect.offsetMin = Vector2.zero;
            rect.offsetMax = Vector2.zero;
            return rect;
        }

        private static void ConfigureRoot(RectTransform rect)
        {
            if (rect == null)
            {
                return;
            }

            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.pivot = new Vector2(0.5f, 0.5f);
            rect.offsetMin = Vector2.zero;
            rect.offsetMax = Vector2.zero;
            rect.localScale = Vector3.one;
            rect.localRotation = Quaternion.identity;
        }

        private static TMP_Text BindOrCreateLabel(
            Transform parent,
            string objectName,
            TMP_FontAsset font,
            float size,
            Vector2 anchor,
            Vector2 position,
            Vector2 dimensions)
        {
            var existing = parent.Find(objectName)?.GetComponent<TMP_Text>();
            return existing != null
                ? existing
                : CreateLabel(objectName, parent, font, size, anchor, position, dimensions);
        }

        private static TMP_Text CreateLabel(
            string objectName,
            Transform parent,
            TMP_FontAsset font,
            float size,
            Vector2 anchor,
            Vector2 position,
            Vector2 dimensions)
        {
            var labelObject = new GameObject(
                objectName,
                typeof(RectTransform),
                typeof(TextMeshProUGUI));
            labelObject.transform.SetParent(parent, false);
            var label = labelObject.GetComponent<TextMeshProUGUI>();
            label.rectTransform.anchorMin = anchor;
            label.rectTransform.anchorMax = anchor;
            label.rectTransform.sizeDelta = dimensions;
            label.rectTransform.anchoredPosition = position;
            if (font != null)
            {
                label.font = font;
            }

            label.fontSize = size;
            label.fontStyle = FontStyles.Bold;
            label.alignment = TextAlignmentOptions.Center;
            label.raycastTarget = false;
            return label;
        }

        private static Transform ResolveCanvasTransform(Transform source)
        {
            var ownCanvas = source.GetComponent<Canvas>();
            if (ownCanvas != null)
            {
                return ownCanvas.rootCanvas.transform;
            }

            var parentCanvas = source.GetComponentInParent<Canvas>();
            return parentCanvas != null ? parentCanvas.rootCanvas.transform : source;
        }
    }
}
