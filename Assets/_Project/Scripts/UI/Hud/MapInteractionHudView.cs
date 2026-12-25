using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace PawArena.UI.Hud
{
    /// <summary>Map interaction text built under the existing game canvas, never saved inside a map scene.</summary>
    public sealed class MapInteractionHudView : MonoBehaviour
    {
        private TMP_Text _label;
        private GameObject _root;
        private Transform _mount;
        private RectTransform _key;
        private Canvas _canvas;
        private Camera _camera;
        private RectTransform _reload;
        private Image _reloadFill;
        private Sprite _disc;
        private TMP_Text _seconds;
        private int _lastState = -1, _lastTenths = -1;
        /// <summary>Binds presentation to the persistent gameplay canvas.</summary>
        public void Initialize(Transform canvas)
        {
            if (_root != null) { return; }
            if (canvas == null)
            {
                foreach (var candidate in FindObjectsByType<Canvas>(FindObjectsInactive.Include))
                {
                    if (candidate.isRootCanvas && candidate.name == "PawArenaCanvas") { canvas = candidate.transform; break; }
                }
            }
            if (canvas == null) { Debug.LogError("Map interaction HUD requires the existing gameplay canvas.", this); return; }
            _canvas = canvas.GetComponent<Canvas>();
            _key = PlazaStyle.Graphic(canvas, "CannonKey", PlazaStyle.Art("DaySpot"), 0, 0, 68, 68).rectTransform;
            PlazaStyle.Text(_key, "E", 0, 1, 60, 60, 44);
            _key.gameObject.SetActive(false);
            var disc = _disc = CreateDial();
            var plate = PlazaStyle.Graphic(canvas, "CannonReload", disc, 0, 0, 86, 86);
            plate.color = new Color32(8, 20, 48, 228);
            _reload = plate.rectTransform;
            var track = PlazaStyle.Graphic(_reload, "Track", disc, 0, 0, 78, 78);
            track.color = new Color32(81, 112, 142, 255);
            _reloadFill = PlazaStyle.Graphic(_reload, "Loaded", disc, 0, 0, 78, 78);
            _reloadFill.type = Image.Type.Filled;
            _reloadFill.fillMethod = Image.FillMethod.Radial360;
            _reloadFill.fillOrigin = (int)Image.Origin360.Top;
            PlazaStyle.Graphic(_reload, "Dial", disc, 0, 0, 66, 66).color = new Color32(11, 30, 61, 255);
            _seconds = PlazaStyle.Text(_reload, "", 0, 1, 62, 38, 26);
            _reload.gameObject.SetActive(false);
            _root = new GameObject("MapInteractionPrompt", typeof(RectTransform));
            var rect = (RectTransform)_root.transform;
            rect.SetParent(canvas, false);
            rect.anchorMin = rect.anchorMax = new Vector2(.5f, 0);
            rect.pivot = new Vector2(.5f, 0);
            rect.anchoredPosition = new Vector2(0, 120);
            rect.sizeDelta = new Vector2(740, 80);
            _label = _root.AddComponent<TextMeshProUGUI>();
            _label.fontSize = 24;
            _label.alignment = TextAlignmentOptions.Center;
            _label.color = Color.white;
            _label.raycastTarget = false;
            _root.SetActive(false);
        }
        private static Sprite CreateDial()
        {
            const int size = 128;
            var texture = new Texture2D(size, size, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp };
            var pixels = new Color32[size * size];
            for (int i = 0; i < pixels.Length; i++)
            {
                var distance = new Vector2(i % size - 63.5f, i / size - 63.5f).magnitude;
                pixels[i] = new Color(1, 1, 1, Mathf.Clamp01(63.5f - distance));
            }
            texture.SetPixels32(pixels);
            texture.Apply(false, true);
            return Sprite.Create(texture, new Rect(0, 0, size, size), Vector2.one * .5f, 100, 0, SpriteMeshType.FullRect);
        }

        // Reproject after camera movement, including when switching between nearby cannons.
        private void LateUpdate()
        {
            if (!_key) { return; }
            bool loading = _lastState == 3;
            if (!_mount)
            {
                // In the gun camera the barrel is below the frame. Keep the aim line clear.
                _key.gameObject.SetActive(false);
                _reload.anchoredPosition = new Vector2(104, -((RectTransform)_reload.parent).rect.height * .26f);
                _reload.gameObject.SetActive(loading);
                return;
            }

            if (!_camera || !_camera.isActiveAndEnabled) { _camera = Camera.main; }
            var point = Vector2.zero;
            var screen = _camera ? _camera.WorldToScreenPoint(_mount.position + Vector3.up * 2.65f) : Vector3.zero;
            var uiCamera = _canvas.renderMode == RenderMode.ScreenSpaceOverlay ? null : _canvas.worldCamera;
            bool visible = _mount.gameObject.activeInHierarchy && screen.z > 0 && _camera.pixelRect.Contains(screen) &&
                RectTransformUtility.ScreenPointToLocalPointInRectangle((RectTransform)_key.parent, screen, uiCamera, out point);
            _key.gameObject.SetActive(visible && !loading);
            _reload.gameObject.SetActive(visible && loading);
            if (visible) { (loading ? _reload : _key).localPosition = point; }
        }

        public void Present(Transform mount, float cooldown, float duration)
        {
            if (_root == null) { return; }
            _mount = mount;
            if (_lastState > 3) { _root.SetActive(false); }
            _lastState = cooldown > 0 ? 3 : 0;
            if (cooldown <= 0) { _lastTenths = -1; return; }
            float progress = 1 - Mathf.Clamp01(cooldown / Mathf.Max(.1f, duration));
            _reloadFill.fillAmount = progress;
            _reloadFill.color = Color.Lerp(new Color32(255, 191, 62, 255), new Color32(94, 245, 255, 255), progress);
            int tenths = Mathf.CeilToInt(cooldown * 10);
            if (tenths == _lastTenths) { return; }
            _lastTenths = tenths;
            _seconds.SetText("{0}.{1}", tenths / 10, tenths % 10);
        }

        /// <summary>Shows Rocket's primary-action seat interaction without adding UI to the map scene.</summary>
        public void PresentSeat(bool nearby, bool seated)
        {
            if (_root == null) { return; }
            _mount = null;
            var state = seated ? 5 : nearby ? 4 : 0;
            if (_lastState == state) { return; }
            _lastState = state; _lastTenths = -1;
            _root.SetActive(state != 0);
            if (state != 0)
            { _label.text = seated ? "Đã giữ ghế • Trụ lại đến lúc phóng!" : "Bấm đánh / chuột trái để ngồi vào ghế"; }
        }
        private void OnDestroy()
        {
            if (_root) { Destroy(_root); }
            if (_key) { Destroy(_key.gameObject); }
            if (_reload) { Destroy(_reload.gameObject); }
            if (_disc) { Destroy(_disc.texture); Destroy(_disc); }
        }
    }
}
