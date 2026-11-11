using PawArena.UI.Navigation;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace PawArena.UI.Hud
{
    /// <summary>Non-interactive round headers, countdowns and phase banners on the shared game HUD.</summary>
    public sealed class MatchPhaseHudView : MonoBehaviour
    {
        private GameObject _root, _bannerRoot;
        private TMP_Text _round, _mapName, _banner, _warning;
        private Image _background;
        private float _hideBannerAt;
        private int _shownRound = -1, _warningSeconds = -1;
        private string _shownMap, _warningName;
        /// <summary>Creates one isolated HUD canvas, never an object inside the map scene.</summary>
        public void Initialize(Transform canvas, Transform fontSource)
        {
            if (_root != null || canvas == null) { return; }
            var font = fontSource != null ? fontSource.GetComponentInChildren<TMP_Text>(true)?.font : null;
            _root = new GameObject("MatchPhaseHUD", typeof(RectTransform));
            var rect = (RectTransform)_root.transform;
            rect.SetParent(canvas, false);
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.offsetMin = rect.offsetMax = Vector2.zero;
            RuntimeUiState.EnsureNonInteractiveNestedCanvas(_root);
            _round = CreateLabel("Round", _root.transform, font, 38, new Vector2(.5f, 1), new Vector2(0, -55), new Vector2(600, 52));
            _mapName = CreateLabel("MapName", _root.transform, font, 25, new Vector2(.5f, 1), new Vector2(0, -98), new Vector2(600, 40));
            _warning = CreateLabel("PhaseWarning", _root.transform, font, 25, new Vector2(.5f, 1), new Vector2(0, -140), new Vector2(800, 40));
            _warning.color = new Color32(255, 207, 68, 255);
            _bannerRoot = new GameObject("PhaseBanner", typeof(RectTransform), typeof(Image));
            var bannerRect = (RectTransform)_bannerRoot.transform;
            bannerRect.SetParent(_root.transform, false);
            bannerRect.anchorMin = new Vector2(.12f, .66f);
            bannerRect.anchorMax = new Vector2(.88f, .66f);
            bannerRect.sizeDelta = new Vector2(0, 94);
            _background = _bannerRoot.GetComponent<Image>();
            _background.raycastTarget = false;
            _banner = CreateLabel("Label", _bannerRoot.transform, font, 56, new Vector2(.5f, .5f), Vector2.zero, Vector2.zero);
            _banner.rectTransform.anchorMin = Vector2.zero;
            _banner.rectTransform.anchorMax = Vector2.one;
            _banner.rectTransform.offsetMin = new Vector2(14, 0);
            _banner.rectTransform.offsetMax = new Vector2(-14, 0);
            _banner.enableAutoSizing = true;
            _banner.fontSizeMin = 24;
            _banner.fontSizeMax = 56;
            Hide();
        }
        /// <summary>Displays the last countdown seconds without inventing a second gameplay clock.</summary>
        public void ShowCountdown(int round, string mapName, int seconds)
        {
            ShowHeader(round, mapName);
            ShowBanner(Mathf.Max(1, seconds).ToString(), new Color(0, 0, 0, 0), 0);
            if (_banner != null) { _banner.color = new Color32(255, 219, 66, 255); }
        }
        /// <summary>Displays the server-authorized start and keeps round/map identification visible.</summary>
        public void ShowGo(int round, string mapName)
        {
            ShowHeader(round, mapName);
            ShowBanner("Go!", new Color(0, 0, 0, 0), 1.25f);
            if (_banner != null) { _banner.color = new Color32(105, 255, 75, 255); }
        }
        /// <summary>Shows a time-bounded phase announcement without blocking input.</summary>
        public void ShowPhase(string phase, bool suddenDeath)
        {
            ShowBanner(phase, suddenDeath ? new Color32(210, 105, 20, 240) : new Color32(170, 30, 50, 240), 3f);
        }
        /// <summary>Updates the final seconds before the next configured map event.</summary>
        public void SetWarning(string name, int seconds)
        {
            if (_warning == null || (_warningName == name && _warningSeconds == seconds)) { return; }
            _warningName = name;
            _warningSeconds = seconds;
            _warning.text = seconds > 0 ? $"{name} trong {seconds}s" : string.Empty;
        }
        /// <summary>Clears all round-only presentation on cancellation, results or lobby return.</summary>
        public void Hide()
        {
            if (_root == null) { return; }
            SetWarning(null, 0);
            _bannerRoot.SetActive(false);
            _root.SetActive(false);
            _hideBannerAt = 0;
        }
        private void Update()
        {
            if (_hideBannerAt > 0 && Time.unscaledTime >= _hideBannerAt)
            {
                _bannerRoot.SetActive(false);
                _hideBannerAt = 0;
            }
        }
        private void OnDestroy() { if (_root != null) { Destroy(_root); } }
        private void ShowHeader(int number, string name)
        {
            if (_root == null) { return; }
            _root.SetActive(true);
            if (_shownRound != number) { _shownRound = number; _round.SetText("Round {0}", number); }
            if (_shownMap != name) { _shownMap = name; _mapName.text = name; }
        }
        private void ShowBanner(string label, Color color, float duration)
        {
            if (_root == null) { return; }
            _bannerRoot.SetActive(true);
            _banner.text = label;
            _banner.color = Color.white;
            _background.color = color;
            _hideBannerAt = duration > 0 ? Time.unscaledTime + duration : 0;
        }
        private static TMP_Text CreateLabel(string name, Transform parent, TMP_FontAsset font, float size,
            Vector2 anchor, Vector2 position, Vector2 dimensions)
        {
            var label = new GameObject(name, typeof(RectTransform), typeof(TextMeshProUGUI)).GetComponent<TextMeshProUGUI>();
            label.transform.SetParent(parent, false);
            label.rectTransform.anchorMin = label.rectTransform.anchorMax = anchor;
            label.rectTransform.sizeDelta = dimensions;
            label.rectTransform.anchoredPosition = position;
            if (font != null) { label.font = font; }
            label.fontSize = size;
            label.fontStyle = FontStyles.Bold;
            label.alignment = TextAlignmentOptions.Center;
            label.outlineWidth = .15f;
            label.outlineColor = new Color32(20, 30, 35, 255);
            label.raycastTarget = false;
            return label;
        }
    }
}
