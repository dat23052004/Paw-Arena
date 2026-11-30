using PawArena.UI.Navigation;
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
        private float _hideBannerAt;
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
            RuntimeUiState.EnsureNonInteractiveNestedCanvas(_root);
            Hide();
        }

        /// <summary>Displays the last countdown seconds without inventing a second gameplay clock.</summary>
        public void ShowCountdown(int round, string mapName, int seconds)
        {
            ShowHeader(round, mapName);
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
            ShowBanner("Go!", new Color(0f, 0f, 0f, 0f), 1.25f);
            if (_banner != null)
            {
                _banner.color = new Color32(105, 255, 75, 255);
            }
        }

        /// <summary>Shows a time-bounded phase announcement without blocking input.</summary>
        public void ShowPhase(string phase, bool suddenDeath)
        {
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
            _warning.text = seconds > 0 ? $"{name} trong {seconds}s" : string.Empty;
        }

        /// <summary>Clears and hides the entire match phase section from its root parent.</summary>
        public void Hide()
        {
            if (_root == null)
            {
                return;
            }

            SetWarning(null, 0);
            RuntimeUiState.SetActive(_root, false);
            _hideBannerAt = 0f;
        }

        private void Update()
        {
            if (_bannerRoot != null && _hideBannerAt > 0f &&
                Time.unscaledTime >= _hideBannerAt)
            {
                RuntimeUiState.SetActive(_bannerRoot, false);
                _hideBannerAt = 0f;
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
            _background.color = color;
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
            label.outlineWidth = 0.15f;
            label.outlineColor = new Color32(20, 30, 35, 255);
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
