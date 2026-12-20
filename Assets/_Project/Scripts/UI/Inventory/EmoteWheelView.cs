using System;
using System.Collections.Generic;
using PawArena.Core.Inventory;
using PawArena.UI.Motion;
using PawArena.UI.Navigation;
using TMPro;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace PawArena.UI.Inventory
{
    /// <summary>Shows eight fixed positions per page. Only owned emotes can be played.</summary>
    [DisallowMultipleComponent]
    public sealed class EmoteWheelView : MonoBehaviour
    {
        private const int SlotsPerPage = 8;
        public event Action<string> EmoteRequested;

        [SerializeField] private UIScreen _screen = null;
        [SerializeField] private Button _previousButton = null;
        [SerializeField] private Button _nextButton = null;
        [SerializeField] private TMP_Text _pageIndicator = null;
        [SerializeField] private TMP_Text _emoteName = null;
        [SerializeField] private RectTransform _headerPanel = null;
        [SerializeField] private RectTransform[] _groups = Array.Empty<RectTransform>();

        private readonly List<ItemDescriptor> _ownedEmotes = new();
        private readonly List<SlotBinding> _slots = new();
        private InventorySession _session;
        private Func<string, Sprite> _iconResolver;
        private SlotBinding _hoveredSlot;
        private int _activePage;
        private int _pageCount = 1;
        private bool _listening;

        /// <summary>Binds profile ownership and presentation sprites to the authored wheel.</summary>
        public void Bind(InventorySession session, Func<string, Sprite> iconResolver)
        {
            Unbind();
            _session = session ?? throw new ArgumentNullException(nameof(session));
            _iconResolver = iconResolver;
            ResolveReferences();
            Listen();
            Refresh();
        }

        /// <summary>Removes callbacks while leaving the shared inventory session alive.</summary>
        public void Unbind()
        {
            StopListening();
            _session = null;
            _iconResolver = null;
            _ownedEmotes.Clear();
            _hoveredSlot = null;
            _activePage = 0;
        }

        private void OnDestroy() => Unbind();
        private void OnDisable() => _hoveredSlot = null;

        private void Update()
        {
            var keyboard = Keyboard.current;
            if (_session == null || keyboard == null || !keyboard.anyKey.wasPressedThisFrame) { return; }
            for (int i = 0; i < SlotsPerPage; i++)
            {
                if (!keyboard[(Key)((int)Key.Digit1 + i)].wasPressedThisFrame) { continue; }
                foreach (var slot in _slots)
                {
                    if (slot.PageIndex != _activePage || slot.SlotIndex != i || !slot.Root.activeInHierarchy) { continue; }
                    HandleSlotRequested(slot);
                    return;
                }
            }
        }

        private void Listen()
        {
            if (_listening || _session == null)
            {
                return;
            }

            _session.Changed += Refresh;
            if (_screen != null)
            {
                _screen.Shown += Refresh;
            }

            _previousButton?.onClick.AddListener(ShowPreviousPage);
            _nextButton?.onClick.AddListener(ShowNextPage);
            for (var index = 0; index < _slots.Count; index++)
            {
                var slot = _slots[index];
                slot.Button?.onClick.AddListener(slot.Action);
                if (slot.Motion != null)
                {
                    slot.Motion.PointerEntered += slot.PointerEntered;
                    slot.Motion.PointerExited += slot.PointerExited;
                }
            }

            _listening = true;
        }

        private void StopListening()
        {
            if (!_listening)
            {
                return;
            }

            if (_session != null)
            {
                _session.Changed -= Refresh;
            }

            if (_screen != null)
            {
                _screen.Shown -= Refresh;
            }

            _previousButton?.onClick.RemoveListener(ShowPreviousPage);
            _nextButton?.onClick.RemoveListener(ShowNextPage);
            for (var index = 0; index < _slots.Count; index++)
            {
                var slot = _slots[index];
                slot.Button?.onClick.RemoveListener(slot.Action);
                if (slot.Motion != null)
                {
                    slot.Motion.PointerEntered -= slot.PointerEntered;
                    slot.Motion.PointerExited -= slot.PointerExited;
                }
            }

            _listening = false;
        }

        private void Refresh()
        {
            if (_session == null)
            {
                return;
            }

            _ownedEmotes.Clear();
            for (var index = 0; index < _session.Items.Count; index++)
            {
                var item = _session.Items[index];
                if (item.Category == ItemCategory.Emote &&
                    _session.Inventory.IsOwned(item.ItemId))
                {
                    _ownedEmotes.Add(item);
                }
            }

            var availablePages = Mathf.CeilToInt(_ownedEmotes.Count / (float)SlotsPerPage);
            _pageCount = Mathf.Max(1, Mathf.Min(availablePages, _groups.Length));
            _activePage = Mathf.Clamp(_activePage, 0, _pageCount - 1);

            if (_headerPanel != null)
            {
                _headerPanel.gameObject.SetActive(true);
            }
            if (_pageIndicator != null)
            {
                _pageIndicator.text = $"{_activePage + 1}/{_pageCount}";
            }

            for (var groupIndex = 0; groupIndex < _groups.Length; groupIndex++)
            {
                var group = _groups[groupIndex];
                if (group != null)
                {
                    group.gameObject.SetActive(groupIndex == _activePage);
                }
            }

            for (var index = 0; index < _slots.Count; index++)
            {
                var slot = _slots[index];
                var itemIndex = slot.PageIndex * SlotsPerPage + slot.SlotIndex;
                var hasItem = itemIndex < _ownedEmotes.Count;
                slot.ItemId = hasItem ? _ownedEmotes[itemIndex].ItemId : string.Empty;
                slot.Root.SetActive(true);
                if ((!hasItem || slot.PageIndex != _activePage) &&
                    ReferenceEquals(_hoveredSlot, slot))
                {
                    _hoveredSlot = null;
                }

                if (slot.Button != null)
                {
                    slot.Button.interactable = hasItem;
                }

                if (slot.Background != null)
                {
                    slot.Background.color = Color.white;
                }

                slot.Motion?.ConfigureHover(hasItem ? 1.12f : 1f);
                if (!hasItem)
                {
                    if (slot.Icon != null)
                    {
                        slot.Icon.sprite = null;
                        slot.Icon.enabled = false;
                    }

                    continue;
                }

                var sprite = _iconResolver?.Invoke(slot.ItemId);
                if (slot.Icon != null)
                {
                    slot.Icon.sprite = sprite;
                    slot.Icon.enabled = sprite != null;
                    slot.Icon.preserveAspect = true;
                }

            }

            RefreshSelectionVisuals();

            if (_previousButton != null) { _previousButton.interactable = _pageCount > 1; }
            if (_nextButton != null) { _nextButton.interactable = _pageCount > 1; }
        }

        private void ShowPreviousPage() => ChangePage(-1);

        private void ShowNextPage() => ChangePage(1);

        private void ChangePage(int direction)
        {
            if (_pageCount <= 1) { return; }
            _hoveredSlot = null;
            _activePage = (_activePage + direction + _pageCount) % _pageCount;
            Refresh();
        }

        private void HandleSlotRequested(SlotBinding slot)
        {
            if (_session == null || slot.PageIndex != _activePage || string.IsNullOrWhiteSpace(slot.ItemId))
            {
                return;
            }

            // The wheel plays an owned emote. Inventory handles the favorite slot.
            if (_session.Inventory.IsOwned(slot.ItemId)) { EmoteRequested?.Invoke(slot.ItemId); }
        }

        private void HandleSlotHoverChanged(SlotBinding slot, bool hovered)
        {
            var canSelect = hovered &&
                            slot.Root.activeInHierarchy &&
                            slot.Button != null &&
                            slot.Button.IsInteractable() &&
                            !string.IsNullOrWhiteSpace(slot.ItemId);
            if (canSelect)
            {
                _hoveredSlot = slot;
            }
            else if (ReferenceEquals(_hoveredSlot, slot))
            {
                _hoveredSlot = null;
            }

            RefreshSelectionVisuals();
        }

        private void RefreshSelectionVisuals()
        {
            var selectedSlot = ResolveSelectedSlot();
            if (_emoteName != null)
            {
                _emoteName.text = selectedSlot == null ? "Emotes" : _session.Find(selectedSlot.ItemId)?.DisplayName;
            }
            for (var index = 0; index < _slots.Count; index++)
            {
                var slot = _slots[index];
                if (slot.Selection != null)
                {
                    slot.Selection.SetActive(ReferenceEquals(slot, selectedSlot));
                }
            }
        }

        private SlotBinding ResolveSelectedSlot()
        {
            if (_hoveredSlot != null &&
                _hoveredSlot.PageIndex == _activePage &&
                _hoveredSlot.Root.activeInHierarchy)
            {
                return _hoveredSlot;
            }

            SlotBinding firstOwned = null;
            for (var index = 0; index < _slots.Count; index++)
            {
                var slot = _slots[index];
                if (slot.PageIndex != _activePage ||
                    string.IsNullOrWhiteSpace(slot.ItemId))
                {
                    continue;
                }

                firstOwned ??= slot;
                if (_session != null && _session.Inventory.IsEquipped(slot.ItemId))
                {
                    return slot;
                }
            }

            return firstOwned;
        }

        private void ResolveReferences()
        {
            _screen ??= GetComponent<UIScreen>();
            _previousButton ??= FindComponent<Button>("EmoteGroupPrevious");
            _nextButton ??= FindComponent<Button>("EmoteGroupNext");
            _pageIndicator ??= FindComponent<TMP_Text>("EmoteGroupIndicator");
            _headerPanel ??= FindTransform("EmotesHeaderPanel") as RectTransform;
            _emoteName ??= FindComponent<TMP_Text>("EmotesTitle");
            if (_emoteName != null)
            {
                _emoteName.rectTransform.sizeDelta = new Vector2(172, 124);
                _emoteName.enableAutoSizing = true;
                _emoteName.fontSizeMin = 20;
                _emoteName.fontSizeMax = 44;
                _emoteName.raycastTarget = false;
            }

            if (_groups == null || _groups.Length == 0)
            {
                var groups = new List<RectTransform>();
                for (var groupIndex = 0; ; groupIndex++)
                {
                    var group = FindTransform($"EmoteGroup_{groupIndex}") as RectTransform;
                    if (group == null)
                    {
                        break;
                    }

                    groups.Add(group);
                }

                _groups = groups.ToArray();
            }

            _slots.Clear();
            for (var groupIndex = 0; groupIndex < _groups.Length; groupIndex++)
            {
                var group = _groups[groupIndex];
                if (group == null)
                {
                    continue;
                }

                for (var slotIndex = 0; slotIndex < SlotsPerPage; slotIndex++)
                {
                    var slotTransform = group.Find($"EmoteSlot_{slotIndex}");
                    if (slotTransform == null)
                    {
                        continue;
                    }

                    float angle = slotIndex * (2 * Mathf.PI / SlotsPerPage);
                    ((RectTransform)slotTransform).anchoredPosition =
                        new Vector2(Mathf.Sin(angle), Mathf.Cos(angle)) * 211;
                    var button = slotTransform.GetComponent<Button>();
                    if (button != null)
                    {
                        var colors = button.colors;
                        colors.disabledColor = new Color(.87f, .9f, 1f, 1f);
                        button.colors = colors;
                    }
                    var motion = slotTransform.GetComponent<UIButtonMotion>() ??
                                 slotTransform.gameObject.AddComponent<UIButtonMotion>();
                    var binding = new SlotBinding(
                        groupIndex,
                        slotIndex,
                        slotTransform.gameObject,
                        button,
                        motion,
                        slotTransform.GetComponent<Image>(),
                        slotTransform.Find($"EmoteIcon_{slotIndex}")?.GetComponent<Image>(),
                        slotTransform.Find("SelectionVisual")?.gameObject);
                    if (binding.Icon != null)
                    {
                        binding.Icon.rectTransform.sizeDelta = new Vector2(126, 126);
                        binding.Icon.rectTransform.anchoredPosition = Vector2.zero;
                    }
                    binding.Action = () => HandleSlotRequested(binding);
                    binding.PointerEntered = () => HandleSlotHoverChanged(binding, true);
                    binding.PointerExited = () => HandleSlotHoverChanged(binding, false);
                    _slots.Add(binding);
                }
            }
        }

        private Transform FindTransform(string objectName)
        {
            var transforms = GetComponentsInChildren<Transform>(true);
            for (var index = 0; index < transforms.Length; index++)
            {
                if (string.Equals(transforms[index].name, objectName, StringComparison.Ordinal))
                {
                    return transforms[index];
                }
            }

            return null;
        }

        private T FindComponent<T>(string objectName) where T : Component =>
            FindTransform(objectName)?.GetComponent<T>();

        private sealed class SlotBinding
        {
            public SlotBinding(
                int pageIndex,
                int slotIndex,
                GameObject root,
                Button button,
                UIButtonMotion motion,
                Image background,
                Image icon,
                GameObject selection)
            {
                PageIndex = pageIndex;
                SlotIndex = slotIndex;
                Root = root;
                Button = button;
                Motion = motion;
                Background = background;
                Icon = icon;
                Selection = selection;
            }

            public int PageIndex { get; }
            public int SlotIndex { get; }
            public GameObject Root { get; }
            public Button Button { get; }
            public UIButtonMotion Motion { get; }
            public Image Background { get; }
            public Image Icon { get; }
            public GameObject Selection { get; }
            public UnityAction Action { get; set; }
            public Action PointerEntered { get; set; }
            public Action PointerExited { get; set; }
            public string ItemId { get; set; } = string.Empty;
        }
    }
}
