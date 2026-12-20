using System;
using System.Linq;
using PawArena.Core.Services;
using PawArena.LiveEvents;
using TMPro;
using UnityEngine;

namespace PawArena.Bootstrap
{
    /// <summary>Shows the scheduled wheel's base odds and icons on the physical prize disc.</summary>
    public sealed class WinterWheelFace : MonoBehaviour
    {
        [Serializable]
        public struct Slot
        {
            public Transform Anchor;
            public SpriteRenderer Icon;
            public SpriteRenderer[] Pile;
            public TMP_Text Title;
            public TMP_Text Odds;
        }

        [SerializeField] private Slot[] _slots;
        [SerializeField] private TMP_Text _prompt;
        private ILiveEventService _service;
        private LiveEventWheelDefinition _shown;
        private float _nextCheck;
        private bool _available;
        private bool _initialized;

        public void Configure(Slot[] slots, TMP_Text prompt, LiveEventWheelDefinition wheel)
        {
            _slots = slots;
            _prompt = prompt;
            Show(wheel);
        }

        private void Update()
        {
            if (Time.unscaledTime >= _nextCheck)
            {
                _nextCheck = Time.unscaledTime + .5f;
                if (_service != null || ServiceRegistry.TryGet(out _service))
                {
                    var wheel = _service.ActiveWheel;
                    if (!_initialized || wheel != _shown) { Show(wheel); }
                }
            }
            if (!_available) { return; }
            // One slow sector at a time, with a pause for reading the prizes.
            const float period = 8.4f;
            float cycle = Time.time / period;
            float turn = Mathf.Floor(cycle) + Mathf.SmoothStep(0, 1, Mathf.Repeat(Time.time, period) / 3.8f);
            var rotation = Quaternion.AngleAxis(turn * (360f / _slots.Length), Vector3.forward);
            transform.localRotation = rotation;
            var upright = Quaternion.Inverse(rotation);
            foreach (var slot in _slots) { slot.Anchor.localRotation = upright; }
        }

        private void Show(LiveEventWheelDefinition wheel)
        {
            _initialized = true;
            _shown = wheel;
            var prizes = wheel?.Prizes?.Where(p => p != null).OrderBy(p => p.DisplayOrder).ToArray();
            _available = prizes != null && prizes.Length == _slots.Length;
            _prompt.text = _available ? "SPIN" : wheel == null ? "CLOSED" : "VIEW ODDS";
            foreach (var slot in _slots) { slot.Anchor.gameObject.SetActive(_available); }
            if (!_available) { return; }

            float total = prizes.Sum(p => p.Weight);
            for (int i = 0; i < _slots.Length; i++)
            {
                var prize = prizes[i];
                var slot = _slots[i];
                slot.Title.text = prize.Title;
                slot.Odds.text = (prize.Weight * 100f / total).ToString("0.#") + "%";
                // Layer the same event sprite according to its place among the currency amounts.
                int extra = 0;
                if (prize.Grant.Kind == LiveEventGrantKind.Currency)
                {
                    foreach (var other in prizes)
                    {
                        if (other.Grant.Kind == LiveEventGrantKind.Currency &&
                            other.Grant.Currency == prize.Grant.Currency &&
                            other.Grant.Amount < prize.Grant.Amount) { extra++; }
                    }
                }
                extra = Mathf.Min(extra, slot.Pile.Length);
                float size = prize.Grant.Kind == LiveEventGrantKind.Item ? 1.27f : extra == 0 ? .78f : extra == 1 ? .655f : .55f;
                SetSprite(slot.Icon, prize.Icon, size, extra == 1 ? .1f : 0f, extra == 0 ? .224f : .13f);
                for (int j = 0; j < slot.Pile.Length; j++)
                {
                    var icon = slot.Pile[j];
                    icon.enabled = j < extra;
                    if (!icon.enabled) { continue; }
                    float x = j == 0 ? -.207f : j == 1 ? .207f : 0;
                    float y = j == 2 ? .434f : extra == 1 ? .286f : .24f;
                    SetSprite(icon, prize.Icon, size * .92f, x, y);
                }
            }
        }
        private static void SetSprite(SpriteRenderer icon, Sprite sprite, float diameter, float x, float y)
        {
            icon.sprite = sprite;
            if (sprite == null) { return; }
            var size = sprite.bounds.size;
            icon.transform.localPosition = new Vector3(x, y, -.08f);
            icon.transform.localScale = Vector3.one * (diameter / Mathf.Max(.001f, Mathf.Max(size.x, size.y)));
        }
    }
}
