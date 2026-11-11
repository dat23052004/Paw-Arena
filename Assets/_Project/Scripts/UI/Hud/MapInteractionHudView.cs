using TMPro;
using UnityEngine;

namespace PawArena.UI.Hud
{
    /// <summary>Map interaction text built under the existing game canvas, never saved inside a map scene.</summary>
    public sealed class MapInteractionHudView : MonoBehaviour
    {
        private TMP_Text _label;
        private GameObject _root;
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
        /// <summary>Shows proximity, controls and a throttled cooldown countdown.</summary>
        public void Present(bool nearby, bool controlling, float cooldown)
        {
            if (_root == null) { return; }
            var state = controlling ? (cooldown > 0 ? 3 : 2) : nearby ? 1 : 0;
            var tenths = Mathf.CeilToInt(cooldown * 10);
            if (state == _lastState && tenths == _lastTenths) { return; }
            _lastState = state;
            _lastTenths = tenths;
            _root.SetActive(state != 0);
            switch (state)
            {
                case 1: _label.text = "Bấm E để điều khiển pháo"; break;
                case 2: _label.text = "Di chuyển chuột: ngắm • Chuột trái / Space: bắn\nE / Esc: rời pháo • SẴN SÀNG"; break;
                case 3: _label.SetText("Di chuyển chuột: ngắm • E / Esc: rời pháo\nNạp đạn: {0:1}s", tenths / 10f); break;
            }
        }
        /// <summary>Shows Rocket's primary-action seat interaction without adding UI to the map scene.</summary>
        public void PresentSeat(bool nearby, bool seated)
        {
            if (_root == null) { return; }
            var state = seated ? 5 : nearby ? 4 : 0;
            if (_lastState == state) { return; }
            _lastState = state; _lastTenths = -1;
            _root.SetActive(state != 0);
            if (state != 0)
            { _label.text = seated ? "Đã giữ ghế • Trụ lại đến lúc phóng!" : "Bấm đánh / chuột trái để ngồi vào ghế"; }
        }
        private void OnDestroy() { if (_root != null) { Destroy(_root); } }
    }
}
