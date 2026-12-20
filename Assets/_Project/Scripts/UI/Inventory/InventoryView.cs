using System;
using System.Collections.Generic;
using PawArena.Core.Economy;
using PawArena.Core.Inventory;
using PawArena.UI.Navigation;
using TMPro;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.UI;

namespace PawArena.UI.Inventory
{
    /// <summary>Renders the inventory session and raises item-selection intents from uGUI.</summary>
    [DisallowMultipleComponent]
    public sealed class InventoryView : MonoBehaviour
    {
        /// <summary>Provides the optional two-row metadata shown for abilities and effects.</summary>
        public readonly struct DetailStats
        {
            /// <summary>Creates a pair of detail rows.</summary>
            public DetailStats(
                string firstLabel,
                string firstValue,
                string secondLabel,
                string secondValue,
                Texture2D preview = null,
                float previewSeconds = 0)
            {
                FirstLabel = firstLabel ?? string.Empty;
                FirstValue = firstValue ?? string.Empty;
                SecondLabel = secondLabel ?? string.Empty;
                SecondValue = secondValue ?? string.Empty;
                Preview = preview;
                PreviewSeconds = previewSeconds;
            }

            /// <summary>Gets the first row label.</summary>
            public string FirstLabel { get; }

            /// <summary>Gets the first row value.</summary>
            public string FirstValue { get; }

            /// <summary>Gets the second row label.</summary>
            public string SecondLabel { get; }

            /// <summary>Gets the second row value.</summary>
            public string SecondValue { get; }
            public Texture2D Preview { get; }
            public float PreviewSeconds { get; }

            /// <summary>Gets whether the two rows contain displayable data.</summary>
            public bool HasRows =>
                !string.IsNullOrWhiteSpace(FirstLabel) &&
                !string.IsNullOrWhiteSpace(SecondLabel);
        }

        private const int CategoryCount = 5;
        private const int RarityCount = 5;
        private const float ScrollbarContentEpsilon = 0.5f;
        private const string PreviewItemPrefix = "PreviewItem_";

        private static readonly ItemCategory[] Categories =
        {
            ItemCategory.Fur,
            ItemCategory.Ability,
            ItemCategory.Gear,
            ItemCategory.Effect,
            ItemCategory.Emote
        };

        [Header("Screen")]
        [SerializeField] private UIScreen _screen = null;
        [SerializeField] private Button[] _categoryButtons = new Button[CategoryCount];
        [SerializeField] private Image[] _categoryBackgrounds = new Image[CategoryCount];
        [SerializeField] private RectTransform[] _categoryPages = new RectTransform[CategoryCount];
        [SerializeField] private GameObject _itemTemplate = null;
        [SerializeField] private TMP_InputField _searchInput = null;

        [Header("Details")]
        [SerializeField] private Image _detailIcon = null;
        [SerializeField] private TMP_Text _detailName = null;
        [SerializeField] private TMP_Text _detailRarity = null;
        [SerializeField] private TMP_Text _detailDescription = null;
        [SerializeField] private TMP_Text _coinText = null;
        [SerializeField] private Button _actionButton = null;
        [SerializeField] private TMP_Text _actionLabel = null;

        [Header("States")]
        [SerializeField] private Sprite _ownedCardSprite = null;
        [SerializeField] private Sprite _lockedCardSprite = null;

        [Header("Rarity Cards")]
        [SerializeField] private Sprite[] _rarityCardSprites = new Sprite[RarityCount];

        [Header("Rarity Details")]
        [SerializeField] private Sprite[] _rarityBadgeSprites = new Sprite[RarityCount];
        [SerializeField] private Sprite _detailRowSprite = null;
        [SerializeField] private Sprite _acquisitionIconSprite = null;

        private readonly Dictionary<string, CardBinding> _cards = new(StringComparer.Ordinal);
        private readonly List<CardBinding> _orderedCards = new();
        private readonly List<ButtonBinding> _buttons = new();
        private readonly List<RectTransform> _runtimeContents = new();
        private readonly List<ScrollRect> _runtimeScrollRects = new();
        private InventorySession _session;
        private Func<string, Sprite> _iconResolver;
        private Func<string, string> _descriptionResolver;
        private Func<string, DetailStats> _detailStatsResolver;
        private string _searchQuery = string.Empty;
        private int _activeCategory;
        private bool _listening;
        private bool _built;
        private Image _detailIconBackground;
        private InventoryMotionPreview _preview;
        private string _detailItemId;
        private InventorySelectionLight _selectionLight;
        private Vector4 _originalDescriptionMargin;
        private Image _detailRarityBackground;
        private DetailRowBinding _detailFirstRow;
        private DetailRowBinding _detailSecondRow;

        internal DetailStats GetDetailStats(string itemId) => _detailStatsResolver?.Invoke(itemId) ?? default;

        private void Awake() => HideAuthoredPreviewItems();

        /// <summary>Binds live inventory state and presentation resolvers to this view.</summary>
        public void Bind(
            InventorySession session,
            Func<string, Sprite> iconResolver,
            Func<string, string> descriptionResolver,
            Func<string, DetailStats> detailStatsResolver = null)
        {
            Unbind();
            _session = session ?? throw new ArgumentNullException(nameof(session));
            _iconResolver = iconResolver;
            _descriptionResolver = descriptionResolver;
            _detailStatsResolver = detailStatsResolver;
            Build();
            Listen();
            SwitchCategory(_activeCategory);
        }

        /// <summary>Disconnects UI callbacks without disposing the shared domain session.</summary>
        public void Unbind()
        {
            StopListening();
            for (var i = 0; i < _buttons.Count; i++)
            {
                _buttons[i].Button.onClick.RemoveListener(_buttons[i].Action);
            }

            if (_searchInput != null)
            {
                _searchInput.onValueChanged.RemoveListener(HandleSearchChanged);
            }

            _buttons.Clear();
            _selectionLight = null;
            _cards.Clear();
            _orderedCards.Clear();
            DestroyRuntimeLists();
            _session = null;
            _iconResolver = null;
            _descriptionResolver = null;
            ShowPreview(default);
            _detailItemId = null;
            _detailStatsResolver = null;
            _searchQuery = string.Empty;
            _built = false;
        }

        private void OnEnable()
        {
            if (_session == null)
            {
                return;
            }

            Listen();
            Refresh();
        }

        private void OnDisable() => StopListening();

        private void OnDestroy() => Unbind();

        private void Build()
        {
            if (_built)
            {
                return;
            }

            ResolveFallbackReferences();
            EnsureDetailIconBackground();
            EnsureDetailDecorations();
            _cards.Clear();
            _orderedCards.Clear();
            if (_actionButton != null)
            {
                BindButton(_actionButton, HandleActionRequested);
            }

            for (var i = 0; i < Categories.Length; i++)
            {
                var index = i;
                if (i < _categoryButtons.Length)
                {
                    BindButton(_categoryButtons[i], () => SwitchCategory(index));
                }

                BuildCategory(index);
            }

            _orderedCards.Sort(CompareCardsByRarity);

            if (_searchInput != null)
            {
                _searchInput.onValueChanged.AddListener(HandleSearchChanged);
            }

            _built = true;
        }

        private void BuildCategory(int categoryIndex)
        {
            if (categoryIndex >= _categoryPages.Length)
            {
                return;
            }

            var page = _categoryPages[categoryIndex];
            if (page == null || _itemTemplate == null)
            {
                Debug.LogError(
                    $"Inventory category {categoryIndex} is missing its page or shared item template.",
                    this);
                return;
            }

            if (!TryUseAuthoredList(page, out var ownedGrid, out var unownedGrid))
            {
                Debug.LogError(
                    $"InvPage_{categoryIndex} does not contain the approved InventoryScroll hierarchy.",
                    page);
                return;
            }

            for (var i = 0; i < _session.Items.Count; i++)
            {
                var item = _session.Items[i];
                if (item.Category != Categories[categoryIndex])
                {
                    continue;
                }

                var owned = _session.Inventory.IsOwned(item.ItemId);
                var cardObject = Instantiate(_itemTemplate, owned ? ownedGrid : unownedGrid, false);
                cardObject.name = "RuntimeItem_" + item.ItemId;
                cardObject.SetActive(true);
                var cardBackground = cardObject.GetComponent<Image>();
                var cardButton = cardObject.GetComponent<Button>();
                if (cardBackground == null || cardButton == null)
                {
                    Debug.LogError("InventoryItemTemplate requires Image and Button components.", cardObject);
                    Destroy(cardObject);
                    continue;
                }

                cardButton.targetGraphic = cardBackground;
                var motion = cardObject.GetComponent<Motion.UIButtonMotion>() ?? cardObject.AddComponent<Motion.UIButtonMotion>();
                motion.ConfigureHover(1.025f);
                // UIButtonMotion handles pressing. Keep the rarity artwork at full brightness.
                cardButton.transition = Selectable.Transition.None;
                var card = new CardBinding(
                    item,
                    cardObject,
                    cardButton,
                    cardBackground,
                    FindChildComponent<Image>(cardObject.transform, "ItemIcon_"),
                    FindChildComponent<TMP_Text>(cardObject.transform, "ItemName_"),
                    FindChildComponent<Transform>(cardObject.transform, "ItemLock_"),
                    FindChildComponent<Transform>(cardObject.transform, "ItemCheck_"),
                    FindChildComponent<TMP_Text>(cardObject.transform, "ItemPrice_"),
                    null,
                    ownedGrid,
                    unownedGrid);
                if (card.Name)
                {
                    var label = card.Name;
                    label.rectTransform.anchoredPosition = new Vector2(0, -63);
                    label.rectTransform.sizeDelta = new Vector2(147, 33);
                    label.alignment = TextAlignmentOptions.Center;
                    label.textWrappingMode = TextWrappingModes.NoWrap;
                    label.enableAutoSizing = true;
                    label.fontSizeMin = 13;
                    label.fontSizeMax = 23;
                    label.characterSpacing = 0;
                    label.text = item.DisplayName;
                    ConfigureRarityText(label, item.Rarity);
                }
                if (card.Price)
                {
                    // The authored price line groups its coin and label in one container.
                    var priceLine = (RectTransform)card.Price.transform.parent;
                    if (priceLine == cardObject.transform) { priceLine = card.Price.rectTransform; }
                    priceLine.anchoredPosition = new Vector2(0, -30);
                    if (card.Lock is RectTransform padlock)
                    {
                        padlock.anchoredPosition = new Vector2(0, 22);
                        padlock.sizeDelta = Vector2.one * 72;
                    }
                }
                card.AcquisitionIcon = EnsureCardAcquisitionIcon(card);
                _cards.Add(item.ItemId, card);
                _orderedCards.Add(card);

                var itemId = item.ItemId;
                BindButton(card.Button, () => _session?.Select(itemId));
            }
        }

        private bool TryUseAuthoredList(
            RectTransform page,
            out RectTransform ownedGrid,
            out RectTransform unownedGrid)
        {
            ownedGrid = null;
            unownedGrid = null;
            var scrollTransform = page.Find("InventoryScroll") as RectTransform;
            var viewport = scrollTransform?.Find("Viewport") as RectTransform;
            var content = viewport?.Find("Content") as RectTransform;
            var ownedGroup = content?.Find("OwnedGroup");
            var unownedGroup = content?.Find("UnownedGroup");
            ownedGrid = ownedGroup?.Find("Items") as RectTransform;
            unownedGrid = unownedGroup?.Find("Items") as RectTransform;
            if (scrollTransform == null || viewport == null || content == null ||
                ownedGrid == null || unownedGrid == null)
            {
                return false;
            }

            var scroll = scrollTransform.GetComponent<ScrollRect>();
            if (scroll == null)
            {
                return false;
            }

            scroll.content = content;
            scroll.viewport = viewport;
            scroll.horizontal = false;
            scroll.vertical = true;
            scroll.movementType = ScrollRect.MovementType.Clamped;
            scroll.scrollSensitivity = 36f;
            _runtimeContents.Add(content);
            _runtimeScrollRects.Add(scroll);
            return true;
        }

        private void SwitchCategory(int categoryIndex)
        {
            if (_session == null || categoryIndex < 0 || categoryIndex >= Categories.Length)
            {
                return;
            }

            _activeCategory = categoryIndex;
            for (var i = 0; i < Categories.Length; i++)
            {
                if (i < _categoryPages.Length && _categoryPages[i] != null)
                {
                    _categoryPages[i].gameObject.SetActive(i == categoryIndex);
                }

                if (i < _categoryBackgrounds.Length && _categoryBackgrounds[i] != null)
                {
                    var background = _categoryBackgrounds[i];
                    background.enabled = true;
                    background.color = Color.white;
                    background.gameObject.SetActive(i == categoryIndex);
                }
            }

            var selected = _session.Find(_session.SelectedItemId);
            if (selected == null || selected.Category != Categories[categoryIndex])
            {
                SelectFirstItemInCategory(categoryIndex);
            }

            Refresh();
        }

        private void SelectFirstItemInCategory(int categoryIndex)
        {
            for (var i = 0; i < _orderedCards.Count; i++)
            {
                var item = _orderedCards[i].Item;
                if (item.Category != Categories[categoryIndex])
                {
                    continue;
                }

                _session.Select(item.ItemId);
                return;
            }
        }

        private void HandleActionRequested()
        {
            if (_session == null)
            {
                return;
            }

            if (_session.HasSaveError)
            {
                _session.Save();
            }
            else
            {
                _session.ActivateSelected();
            }
        }

        private void HandleScreenShown() => SwitchCategory(_activeCategory);

        private void HandleSearchChanged(string value)
        {
            _searchQuery = value?.Trim() ?? string.Empty;
            RefreshCards();
        }

        private void Refresh()
        {
            if (_session == null)
            {
                return;
            }

            if (_coinText != null)
            {
                _coinText.text = _session.Wallet.GetBalance(CurrencyType.Coins).ToString("N0");
            }

            RefreshCards();
            var selected = _session.Find(_session.SelectedItemId);
            if (selected == null || selected.Category != Categories[_activeCategory])
            {
                RefreshEmptyDetails();
                return;
            }

            var owned = _session.Inventory.IsOwned(selected.ItemId);
            var equipped = _session.Inventory.IsEquipped(selected.ItemId);
            var detailStats = GetDetailStats(selected.ItemId);
            ShowPreview(detailStats);
            if (_detailIcon != null)
            {
                _detailIcon.sprite = _iconResolver?.Invoke(selected.ItemId);
                _detailIcon.preserveAspect = true;
            }

            if (_detailItemId != selected.ItemId)
            {
                _detailItemId = selected.ItemId;
                Graphic visual = detailStats.Preview != null ? _preview : _detailIcon;
                if (visual != null && visual.isActiveAndEnabled)
                {
                    visual.canvasRenderer.SetAlpha(.55f);
                    visual.CrossFadeAlpha(1f, .12f, true);
                }
            }

            if (_detailIconBackground != null)
            {
                _detailIconBackground.sprite = ResolveRaritySprite(selected.Rarity);
                _detailIconBackground.color = Color.white;
            }

            if (_detailName != null)
            {
                _detailName.text = selected.DisplayName;
                ConfigureRarityText(_detailName, selected.Rarity);
            }

            if (_detailRarity != null)
            {
                _detailRarity.text = RarityLabel(selected.Rarity);
                _detailRarity.color = Color.white;
            }

            if (_detailRarityBackground != null)
            {
                _detailRarityBackground.sprite = ResolveRarityBadgeSprite(selected.Rarity);
                _detailRarityBackground.color = Color.white;
            }

            if (_detailDescription != null)
            {
                var description = _descriptionResolver?.Invoke(selected.ItemId);
                if (string.IsNullOrWhiteSpace(description))
                {
                    description = CategoryDescription(selected.Category);
                }

                var showDetailRows =
                    selected.Category == ItemCategory.Ability ||
                    selected.Category == ItemCategory.Effect ||
                    selected.Category == ItemCategory.Emote;
                if (showDetailRows && !detailStats.HasRows)
                {
                    detailStats = DefaultDetailStats(selected.Category);
                }

                _detailDescription.margin = detailStats.Preview != null ? new Vector4(4, 5, 4, 2) : _originalDescriptionMargin;
                RefreshDetailRows(detailStats, showDetailRows);
                _detailDescription.text = BuildDetailDescription(description, _session.Status);
                _detailDescription.color = _session.HasSaveError
                    ? new Color(1f, 0.55f, 0.55f)
                    : Color.white;
            }

            RefreshAction(selected, owned, equipped);
        }

        private void RefreshCards()
        {
            for (var i = 0; i < _orderedCards.Count; i++)
            {
                RefreshCard(_orderedCards[i]);
            }

            if (Categories[_activeCategory] is ItemCategory.Emote or ItemCategory.Effect)
            {
                bool anyLocked = false;
                Transform lockedGroup = null;
                foreach (var card in _orderedCards)
                {
                    if (card.Item.Category != Categories[_activeCategory]) { continue; }
                    lockedGroup = card.UnownedParent.parent;
                    if (card.Root.activeSelf && card.Root.transform.parent == card.UnownedParent)
                    { anyLocked = true; break; }
                }
                if (lockedGroup != null) { lockedGroup.gameObject.SetActive(anyLocked); }
            }
            ApplyCardOrder();
            RefreshSelectionLight();
            RebuildRuntimeLayouts();
        }

        private void ApplyCardOrder()
        {
            for (var i = 0; i < _orderedCards.Count; i++)
            {
                _orderedCards[i].Root.transform.SetAsLastSibling();
            }
        }

        private static int CompareCardsByRarity(CardBinding left, CardBinding right)
        {
            var rarityComparison = left.Item.Rarity.CompareTo(right.Item.Rarity);
            if (rarityComparison != 0)
            {
                return rarityComparison;
            }

            var nameComparison = string.Compare(
                left.Item.DisplayName,
                right.Item.DisplayName,
                StringComparison.OrdinalIgnoreCase);
            return nameComparison != 0
                ? nameComparison
                : string.CompareOrdinal(left.Item.ItemId, right.Item.ItemId);
        }

        private void RefreshCard(CardBinding card)
        {
            var owned = _session.Inventory.IsOwned(card.Item.ItemId);
            var equipped = _session.Inventory.IsEquipped(card.Item.ItemId);
            var expectedParent = owned ? card.OwnedParent : card.UnownedParent;
            if (card.Root.transform.parent != expectedParent)
            {
                card.Root.transform.SetParent(expectedParent, false);
            }

            var matchesSearch = string.IsNullOrWhiteSpace(_searchQuery) ||
                card.Item.DisplayName.IndexOf(_searchQuery, StringComparison.OrdinalIgnoreCase) >= 0 ||
                card.Item.ItemId.IndexOf(_searchQuery, StringComparison.OrdinalIgnoreCase) >= 0;
            card.Root.SetActive(matchesSearch);

            if (card.Icon != null)
            {
                card.Icon.sprite = _iconResolver?.Invoke(card.Item.ItemId);
                card.Icon.preserveAspect = true;
                card.Icon.color = owned ? Color.white : new Color(0.68f, 0.68f, 0.72f, 0.82f);
            }

            if (card.Lock != null)
            {
                card.Lock.gameObject.SetActive(!owned);
            }

            if (card.Check != null)
            {
                card.Check.gameObject.SetActive(equipped);
            }

            if (card.Price != null)
            {
                card.Price.text = owned ? string.Empty : CardUnlockLabel(card.Item);
                var showCoinPrice =
                    !owned &&
                    card.Item.UnlockType == UnlockType.Coins &&
                    card.Item.Price > 0L;
                card.Price.rectTransform.anchoredPosition = showCoinPrice
                    ? new Vector2(12f, card.Price.rectTransform.anchoredPosition.y)
                    : new Vector2(0f, card.Price.rectTransform.anchoredPosition.y);
                card.Price.rectTransform.sizeDelta = new Vector2(
                    showCoinPrice ? 106f : 130f,
                    card.Price.rectTransform.sizeDelta.y);
            }

            if (card.AcquisitionIcon != null)
            {
                var showCoinIcon =
                    !owned &&
                    card.Item.UnlockType == UnlockType.Coins &&
                    card.Item.Price > 0L;
                card.AcquisitionIcon.gameObject.SetActive(showCoinIcon);
            }

            if (card.Background != null)
            {
                card.Background.sprite = ResolveCardSprite(card.Item.Rarity, owned) ?? card.Background.sprite;
                card.Background.color = Color.white;
            }
        }

        private void RebuildRuntimeLayouts()
        {
            Canvas.ForceUpdateCanvases();
            for (var i = 0; i < _runtimeContents.Count; i++)
            {
                if (_runtimeContents[i] != null)
                {
                    LayoutRebuilder.ForceRebuildLayoutImmediate(_runtimeContents[i]);
                }
            }

            Canvas.ForceUpdateCanvases();
            for (var i = 0; i < _runtimeScrollRects.Count; i++)
            {
                RefreshScrollbarSize(_runtimeScrollRects[i]);
            }
        }

        private static void RefreshScrollbarSize(ScrollRect scrollRect)
        {
            if (scrollRect == null ||
                scrollRect.verticalScrollbar == null ||
                scrollRect.viewport == null ||
                scrollRect.content == null)
            {
                return;
            }

            var contentHeight = scrollRect.content.rect.height;
            var viewportHeight = scrollRect.viewport.rect.height;
            var handleSize = contentHeight <= ScrollbarContentEpsilon
                ? 1f
                : Mathf.Clamp01(viewportHeight / contentHeight);
            scrollRect.verticalScrollbar.size = handleSize;
        }

        private Sprite ResolveCardSprite(ItemRarity rarity, bool owned)
        {
            var raritySprite = ResolveRaritySprite(rarity);
            if (raritySprite != null)
            {
                return raritySprite;
            }

            return owned ? _ownedCardSprite : _lockedCardSprite;
        }

        private Sprite ResolveRaritySprite(ItemRarity rarity)
        {
            var index = (int)rarity;
            if (_rarityCardSprites == null || index < 0 || index >= _rarityCardSprites.Length)
            {
                return null;
            }

            return _rarityCardSprites[index];
        }

        private Sprite ResolveRarityBadgeSprite(ItemRarity rarity)
        {
            var index = (int)rarity;
            if (_rarityBadgeSprites == null || index < 0 || index >= _rarityBadgeSprites.Length)
            {
                return null;
            }

            return _rarityBadgeSprites[index];
        }

        private void RefreshSelectionLight()
        {
            if (string.IsNullOrEmpty(_session.SelectedItemId) ||
                !_cards.TryGetValue(_session.SelectedItemId, out var selected))
            {
                if (_selectionLight != null) { _selectionLight.gameObject.SetActive(false); }
                return;
            }

            if (_selectionLight == null)
            {
                var node = new GameObject("SelectionLight", typeof(RectTransform), typeof(CanvasRenderer));
                _selectionLight = node.AddComponent<InventorySelectionLight>();
            }

            _selectionLight.ShowOn(selected.Background.rectTransform);
        }

        private void RefreshAction(ItemDescriptor item, bool owned, bool equipped)
        {
            if (_actionButton == null || _actionLabel == null)
            {
                return;
            }

            if (_session.HasSaveError)
            {
                _actionButton.interactable = true;
                _actionLabel.text = "Retry Save";
                return;
            }

            if (!owned)
            {
                var purchasable = item.UnlockType == UnlockType.Coins && item.Price > 0L;
                _actionButton.interactable = purchasable;
                _actionLabel.text = purchasable
                    ? "Buy  •  " + item.Price.ToString("N0")
                    : UnlockLabel(item.UnlockType);
                return;
            }

            _actionButton.interactable = item.AllowedSlots.Count > 0 && !(equipped && item.Category == ItemCategory.Ability);
            if (item.AllowedSlots.Count > 0 && item.Category is ItemCategory.Emote or ItemCategory.Effect)
            {
                _actionLabel.text = equipped ? "Unequip" : "Equip";
                return;
            }
            _actionLabel.text = item.AllowedSlots.Count == 0
                ? "Owned"
                : equipped ? "Equipped" : "Equip";
        }

        private void ShowPreview(DetailStats stats)
        {
            if (_detailIcon == null) { return; }
            _detailIcon.enabled = stats.Preview == null;
            if (_preview == null && stats.Preview != null)
            {
                var node = new GameObject("MotionPreview", typeof(RectTransform), typeof(CanvasRenderer));
                var rect = (RectTransform)node.transform;
                rect.SetParent(_detailIcon.rectTransform, false);
                rect.anchorMin = Vector2.zero;
                rect.anchorMax = Vector2.one;
                // Leave the rounded edge of the rarity artwork visible under wide particles.
                rect.sizeDelta = new Vector2(-14f, -14f);
                rect.anchoredPosition = Vector2.zero;
                _preview = node.AddComponent<InventoryMotionPreview>();
            }
            if (_preview != null) { _preview.Show(stats.Preview, stats.PreviewSeconds); }
        }

        private void RefreshEmptyDetails()
        {
            ShowPreview(default);
            if (_detailIcon != null)
            {
                _detailIcon.sprite = null;
            }

            if (_detailName != null)
            {
                _detailName.text = "No items yet";
            }

            if (_detailRarity != null)
            {
                _detailRarity.text = string.Empty;
            }

            if (_detailRarityBackground != null)
            {
                _detailRarityBackground.sprite = null;
            }

            if (_detailDescription != null)
            {
                _detailDescription.text = "This category does not have any designed items yet.";
                _detailDescription.color = new Color(0.84f, 0.91f, 1f);
            }

            SetDetailRowsVisible(false);

            if (_actionButton != null)
            {
                _actionButton.interactable = false;
            }

            if (_actionLabel != null)
            {
                _actionLabel.text = "Unavailable";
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
                _screen.Shown += HandleScreenShown;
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
                _screen.Shown -= HandleScreenShown;
            }

            _listening = false;
        }

        private void BindButton(Button button, UnityAction action)
        {
            if (button == null)
            {
                return;
            }

            button.onClick.AddListener(action);
            _buttons.Add(new ButtonBinding(button, action));
        }

        private void ResolveFallbackReferences()
        {
            _screen ??= FindComponent<UIScreen>("Window_Inventory");
            _detailIcon ??= FindComponent<Image>("Inventory_Icon");
            _detailName ??= FindComponent<TMP_Text>("Inventory_Name");
            _detailRarity ??= FindComponent<TMP_Text>("Inventory_Rarity");
            _detailDescription ??= FindComponent<TMP_Text>("Inventory_Description");
            _coinText ??= FindComponent<TMP_Text>("HUD_CoinText");
            _actionButton ??= FindComponent<Button>("Btn_Equip");
            _actionLabel ??= FindComponent<TMP_Text>("EquipButtonLabel");
            _searchInput ??= FindComponent<TMP_InputField>("InventorySearchPanel");
            _acquisitionIconSprite ??= FindComponent<Image>("HUD_CoinIcon")?.sprite;

            EnsureArraySize(ref _categoryButtons);
            EnsureArraySize(ref _categoryBackgrounds);
            EnsureArraySize(ref _categoryPages);
            for (var i = 0; i < CategoryCount; i++)
            {
                _categoryButtons[i] ??= FindComponent<Button>("InvTab_" + i);
                _categoryBackgrounds[i] ??= FindComponent<Image>("TabBackground_" + i);
                _categoryPages[i] ??= FindTransform("InvPage_" + i) as RectTransform;

                ConfigureCategoryButton(_categoryButtons[i]);
                var categoryLabel = FindComponent<TMP_Text>("InvTabLabel_" + i);
                if (categoryLabel != null)
                {
                    categoryLabel.gameObject.SetActive(true);
                    categoryLabel.enabled = true;
                }

                if (_categoryBackgrounds[i] != null)
                {
                    _categoryBackgrounds[i].enabled = true;
                    _categoryBackgrounds[i].raycastTarget = false;
                    _categoryBackgrounds[i].color = Color.white;
                    _categoryBackgrounds[i].gameObject.SetActive(false);
                }
            }

            _itemTemplate ??= FindTransform("InventoryItemTemplate")?.gameObject;

            ConfigureDetailLayout();
        }

        private static void ConfigureCategoryButton(Button button)
        {
            if (button == null)
            {
                return;
            }

            button.gameObject.SetActive(true);
            button.enabled = true;
            button.interactable = true;

            var hitArea = button.GetComponent<Image>();
            if (hitArea == null)
            {
                hitArea = button.gameObject.AddComponent<Image>();
            }

            hitArea.color = new Color(1f, 1f, 1f, 0f);
            hitArea.raycastTarget = true;
            button.targetGraphic = hitArea;

            var navigation = button.navigation;
            navigation.mode = UnityEngine.UI.Navigation.Mode.None;
            button.navigation = navigation;
        }

        private void ConfigureDetailLayout()
        {
            if (_detailDescription == null)
            {
                return;
            }

            _originalDescriptionMargin = _detailDescription.margin;
            _detailDescription.alignment = TextAlignmentOptions.Top;
            _detailDescription.textWrappingMode = TextWrappingModes.Normal;
            _detailDescription.richText = true;

            var content = _detailDescription.transform.parent as RectTransform;
            if (content == null)
            {
                return;
            }

            var layout = content.GetComponent<VerticalLayoutGroup>();
            if (layout != null)
            {
                layout.childControlWidth = true;
                layout.childControlHeight = true;
                layout.childForceExpandWidth = true;
                layout.childForceExpandHeight = false;
            }

            var fitter = content.GetComponent<ContentSizeFitter>();
            if (fitter != null)
            {
                fitter.verticalFit = ContentSizeFitter.FitMode.Unconstrained;
            }

            ConfigureDetailLayoutElement(_detailDescription.gameObject, 100f, 116f, 1f);
        }

        private void EnsureDetailIconBackground()
        {
            if (_detailIcon == null)
            {
                return;
            }

            var iconTransform = _detailIcon.rectTransform;
            var existing = iconTransform.parent.Find("Inventory_IconBackground");
            if (existing != null)
            {
                _detailIconBackground = existing.GetComponent<Image>();
                return;
            }

            var backgroundObject = new GameObject(
                "Inventory_IconBackground",
                typeof(RectTransform),
                typeof(CanvasRenderer),
                typeof(Image));
            var backgroundTransform = (RectTransform)backgroundObject.transform;
            backgroundTransform.SetParent(iconTransform.parent, false);
            backgroundTransform.anchorMin = iconTransform.anchorMin;
            backgroundTransform.anchorMax = iconTransform.anchorMax;
            backgroundTransform.pivot = iconTransform.pivot;
            backgroundTransform.anchoredPosition = iconTransform.anchoredPosition;
            backgroundTransform.sizeDelta = iconTransform.sizeDelta;
            backgroundTransform.SetSiblingIndex(iconTransform.GetSiblingIndex());

            _detailIconBackground = backgroundObject.GetComponent<Image>();
            _detailIconBackground.raycastTarget = false;
            _detailIconBackground.type = Image.Type.Sliced;

            iconTransform.sizeDelta = Vector2.Scale(iconTransform.sizeDelta, new Vector2(0.78f, 0.78f));
            iconTransform.SetSiblingIndex(backgroundTransform.GetSiblingIndex() + 1);
        }

        private void EnsureDetailDecorations()
        {
            if (_detailRarity != null)
            {
                var rarityContainer = _detailRarity.transform.parent;
                var authoredBackground = rarityContainer != null &&
                    string.Equals(
                        rarityContainer.name,
                        "Inventory_RarityBackground",
                        StringComparison.Ordinal)
                    ? rarityContainer.GetComponent<Image>()
                    : null;
                if (authoredBackground != null)
                {
                    _detailRarityBackground = authoredBackground;
                    var duplicateBackground = rarityContainer.Find("Inventory_RarityBackground");
                    if (duplicateBackground != null)
                    {
                        duplicateBackground.gameObject.SetActive(false);
                    }
                }
                else
                {
                    _detailRarityBackground = EnsureBackingImage(
                        _detailRarity.rectTransform,
                        "Inventory_RarityBackground",
                        _detailRarity.rectTransform.sizeDelta,
                        Vector2.zero,
                        ResolveRarityBadgeSprite(ItemRarity.Common));
                }
            }

            if (_detailDescription == null)
            {
                return;
            }

            var descriptionTransform = _detailDescription.rectTransform;
            _detailFirstRow = EnsureDetailRow(
                descriptionTransform.parent,
                "Inventory_DetailTypeRow",
                _detailRowSprite);
            _detailSecondRow = EnsureDetailRow(
                descriptionTransform.parent,
                "Inventory_DetailSourceRow",
                _detailRowSprite);

            _detailFirstRow?.Background.transform.SetSiblingIndex(0);
            _detailSecondRow?.Background.transform.SetSiblingIndex(1);
            descriptionTransform.SetSiblingIndex(2);
            SetDetailRowsVisible(false);
        }

        private void RefreshDetailRows(DetailStats stats, bool visible)
        {
            _detailFirstRow?.Set(stats.FirstLabel, stats.FirstValue);
            _detailSecondRow?.Set(stats.SecondLabel, stats.SecondValue);
            SetDetailRowsVisible(visible);
        }

        private void SetDetailRowsVisible(bool visible)
        {
            _detailFirstRow?.SetVisible(visible);
            _detailSecondRow?.SetVisible(visible);

            if (_detailDescription?.transform.parent is RectTransform content)
            {
                var descriptionLayout = _detailDescription.GetComponent<LayoutElement>();
                if (descriptionLayout != null)
                {
                    descriptionLayout.minHeight = visible ? 100f : 210f;
                    descriptionLayout.preferredHeight = visible ? 116f : 210f;
                    descriptionLayout.flexibleHeight = visible ? 1f : 0f;
                }

                _detailDescription.alignment = TextAlignmentOptions.Top;
                Canvas.ForceUpdateCanvases();
                LayoutRebuilder.ForceRebuildLayoutImmediate(content);
            }
        }

        private DetailRowBinding EnsureDetailRow(
            Transform parent,
            string objectName,
            Sprite sprite)
        {
            var existing = parent.Find(objectName);
            var image = existing != null ? existing.GetComponent<Image>() : null;
            RectTransform row;
            if (image == null)
            {
                var rowObject = new GameObject(
                    objectName,
                    typeof(RectTransform),
                    typeof(CanvasRenderer),
                    typeof(Image));
                row = (RectTransform)rowObject.transform;
                row.SetParent(parent, false);
                image = rowObject.GetComponent<Image>();
            }
            else
            {
                row = image.rectTransform;
            }

            image.sprite = sprite;
            image.type = Image.Type.Sliced;
            image.color = sprite != null ? Color.white : new Color(0.015f, 0.055f, 0.16f, 0.92f);
            image.raycastTarget = false;
            ConfigureDetailLayoutElement(row.gameObject, 42f, 42f, 0f);

            var label = EnsureDetailRowText(row, "Label", TextAlignmentOptions.MidlineLeft);
            var value = EnsureDetailRowText(row, "Value", TextAlignmentOptions.MidlineRight);
            ConfigureDetailRowText(label.rectTransform, true);
            ConfigureDetailRowText(value.rectTransform, false);
            return new DetailRowBinding(image, label, value);
        }

        private static void ConfigureDetailLayoutElement(
            GameObject target,
            float minHeight,
            float preferredHeight,
            float flexibleHeight)
        {
            var layoutElement = target.GetComponent<LayoutElement>();
            if (layoutElement == null)
            {
                layoutElement = target.AddComponent<LayoutElement>();
            }

            layoutElement.minHeight = minHeight;
            layoutElement.preferredHeight = preferredHeight;
            layoutElement.flexibleHeight = flexibleHeight;
        }

        private TMP_Text EnsureDetailRowText(
            RectTransform parent,
            string objectName,
            TextAlignmentOptions alignment)
        {
            var existing = parent.Find(objectName);
            var text = existing != null ? existing.GetComponent<TMP_Text>() : null;
            if (text == null)
            {
                var textObject = new GameObject(
                    objectName,
                    typeof(RectTransform),
                    typeof(CanvasRenderer),
                    typeof(TextMeshProUGUI));
                textObject.transform.SetParent(parent, false);
                text = textObject.GetComponent<TMP_Text>();
            }

            var detailFont = _detailDescription != null ? _detailDescription.font : null;
            text.font = detailFont != null ? detailFont : TMP_Settings.defaultFontAsset;
            text.fontSize = 23f;
            text.enableAutoSizing = true;
            text.fontSizeMin = 14f;
            text.fontSizeMax = 23f;
            text.fontStyle = FontStyles.Bold;
            text.alignment = alignment;
            text.color = Color.white;
            text.raycastTarget = false;
            text.textWrappingMode = TextWrappingModes.NoWrap;
            text.overflowMode = TextOverflowModes.Ellipsis;
            return text;
        }

        private static void ConfigureDetailRowText(RectTransform rect, bool isLabel)
        {
            rect.anchorMin = new Vector2(isLabel ? 0f : 0.42f, 0f);
            rect.anchorMax = new Vector2(isLabel ? 0.58f : 1f, 1f);
            rect.offsetMin = new Vector2(isLabel ? 14f : 4f, 2f);
            rect.offsetMax = new Vector2(isLabel ? -4f : -14f, -2f);
        }

        private static Image EnsureBackingImage(
            RectTransform foreground,
            string objectName,
            Vector2 size,
            Vector2 offset,
            Sprite sprite)
        {
            var parent = foreground.parent;
            var existing = parent.Find(objectName);
            var image = existing != null ? existing.GetComponent<Image>() : null;
            RectTransform rect;
            if (image == null)
            {
                var backgroundObject = new GameObject(
                    objectName,
                    typeof(RectTransform),
                    typeof(CanvasRenderer),
                    typeof(Image));
                rect = (RectTransform)backgroundObject.transform;
                rect.SetParent(parent, false);
                image = backgroundObject.GetComponent<Image>();
            }
            else
            {
                rect = image.rectTransform;
            }

            rect.anchorMin = foreground.anchorMin;
            rect.anchorMax = foreground.anchorMax;
            rect.pivot = foreground.pivot;
            rect.anchoredPosition = foreground.anchoredPosition + offset;
            rect.sizeDelta = size;
            rect.SetSiblingIndex(foreground.GetSiblingIndex());
            foreground.SetSiblingIndex(rect.GetSiblingIndex() + 1);

            image.sprite = sprite;
            image.type = Image.Type.Sliced;
            image.color = sprite != null ? Color.white : Color.clear;
            image.raycastTarget = false;
            return image;
        }

        private Image EnsureCardAcquisitionIcon(CardBinding card)
        {
            if (card.Price == null || _acquisitionIconSprite == null)
            {
                return null;
            }

            var authoredIcon = FindChildComponent<Image>(card.Root.transform, "coinIcon_");
            if (authoredIcon != null)
            {
                authoredIcon.sprite = _acquisitionIconSprite;
                authoredIcon.preserveAspect = true;
                authoredIcon.raycastTarget = false;
                return authoredIcon;
            }

            var priceTransform = card.Price.rectTransform;
            var iconObject = new GameObject(
                "ItemAcquisitionIcon_" + card.Item.ItemId,
                typeof(RectTransform),
                typeof(CanvasRenderer),
                typeof(Image));
            var iconTransform = (RectTransform)iconObject.transform;
            iconTransform.SetParent(priceTransform.parent, false);
            iconTransform.anchorMin = priceTransform.anchorMin;
            iconTransform.anchorMax = priceTransform.anchorMax;
            iconTransform.pivot = priceTransform.pivot;
            iconTransform.anchoredPosition = priceTransform.anchoredPosition + new Vector2(-48f, 0f);
            iconTransform.sizeDelta = new Vector2(28f, 28f);
            iconTransform.SetSiblingIndex(priceTransform.GetSiblingIndex());

            priceTransform.anchoredPosition += new Vector2(12f, 0f);
            priceTransform.sizeDelta = new Vector2(106f, priceTransform.sizeDelta.y);

            var image = iconObject.GetComponent<Image>();
            image.sprite = _acquisitionIconSprite;
            image.preserveAspect = true;
            image.raycastTarget = false;
            return image;
        }

        private Transform FindTransform(string objectName)
        {
            var transforms = GetComponentsInChildren<Transform>(true);
            for (var i = 0; i < transforms.Length; i++)
            {
                if (string.Equals(transforms[i].name, objectName, StringComparison.Ordinal))
                {
                    return transforms[i];
                }
            }

            return null;
        }

        private T FindComponent<T>(string objectName) where T : Component =>
            FindTransform(objectName)?.GetComponent<T>();

        private static T FindChildComponent<T>(Transform parent, string namePrefix) where T : Component
        {
            var descendants = parent.GetComponentsInChildren<Transform>(true);
            for (var i = 0; i < descendants.Length; i++)
            {
                if (!descendants[i].name.StartsWith(namePrefix, StringComparison.Ordinal))
                {
                    continue;
                }

                var component = descendants[i].GetComponent<T>();
                if (component != null)
                {
                    return component;
                }
            }

            return null;
        }

        private void DestroyRuntimeLists()
        {
            _runtimeContents.Clear();
            _runtimeScrollRects.Clear();
            var transforms = GetComponentsInChildren<Transform>(true);
            for (var i = transforms.Length - 1; i >= 0; i--)
            {
                var isRuntimeItem = transforms[i].name.StartsWith(
                    "RuntimeItem_",
                    StringComparison.Ordinal);
                var isLegacyViewport = transforms[i].name.StartsWith(
                    "RuntimeInventoryViewport_",
                    StringComparison.Ordinal);
                var isRuntimeScroll = transforms[i].name.StartsWith(
                    "RuntimeInventoryScroll_",
                    StringComparison.Ordinal);
                if (!isRuntimeItem && !isLegacyViewport && !isRuntimeScroll)
                {
                    continue;
                }

                var runtimeObject = transforms[i].gameObject;
                runtimeObject.SetActive(false);
                if (Application.isPlaying)
                {
                    Destroy(runtimeObject);
                }
                else
                {
                    DestroyImmediate(runtimeObject);
                }
            }
        }

        private void HideAuthoredPreviewItems()
        {
            var transforms = GetComponentsInChildren<Transform>(true);
            for (var i = 0; i < transforms.Length; i++)
            {
                if (transforms[i].name.StartsWith(PreviewItemPrefix, StringComparison.Ordinal))
                {
                    transforms[i].gameObject.SetActive(false);
                }
            }
        }

        private static void EnsureArraySize<T>(ref T[] array) where T : UnityEngine.Object
        {
            if (array != null && array.Length == CategoryCount)
            {
                return;
            }

            var resized = new T[CategoryCount];
            if (array != null)
            {
                Array.Copy(array, resized, Mathf.Min(array.Length, resized.Length));
            }

            array = resized;
        }

        private static string RarityLabel(ItemRarity rarity) => rarity switch
        {
            ItemRarity.Common => "Common",
            ItemRarity.Rare => "Rare",
            ItemRarity.Epic => "Epic",
            ItemRarity.Legendary => "Legendary",
            ItemRarity.Mythic => "Mythic",
            _ => rarity.ToString()
        };

        private static Color RarityColor(ItemRarity rarity) => rarity switch
        {
            ItemRarity.Common => PlazaStyle.CommonInk,
            ItemRarity.Rare => PlazaStyle.RareInk,
            ItemRarity.Epic => new Color32(196, 105, 255, 255),
            ItemRarity.Legendary => new Color32(255, 196, 35, 255),
            ItemRarity.Mythic => new Color32(255, 73, 131, 255),
            _ => Color.white
        };

        private static void ConfigureRarityText(TMP_Text text, ItemRarity rarity)
        {
            text.color = RarityColor(rarity);
            text.fontStyle |= FontStyles.Bold;
        }

        private static DetailStats DefaultDetailStats(ItemCategory category) => category switch
        {
            ItemCategory.Ability => new DetailStats("Cooldown", "—", "Lasts", "—"),
            ItemCategory.Effect => new DetailStats("Type", "—", "Plays", "—"),
            ItemCategory.Emote => new DetailStats("Duration", "—", "Play", "G / V"),
            _ => default
        };

        private static string UnlockLabel(UnlockType unlockType) => unlockType switch
        {
            UnlockType.Event => "Event only",
            UnlockType.Egg => "Eggs only",
            UnlockType.Pack => "Bundle",
            UnlockType.Grant => "Reward only",
            _ => "Locked"
        };

        private static string CardUnlockLabel(ItemDescriptor item) => item.UnlockType switch
        {
            UnlockType.Coins when item.Price > 0L => item.Price.ToString("N0"),
            UnlockType.Egg => "Eggs",
            UnlockType.Pack => "Pack",
            UnlockType.Event => "Event",
            UnlockType.Grant => "Reward",
            _ => string.Empty
        };

        private static string CategoryDescription(ItemCategory category) => category switch
        {
            ItemCategory.Fur => "Changes your cat's coat and appearance. Cosmetic only.",
            ItemCategory.Ability => "An active skill that can be equipped for matches.",
            ItemCategory.Gear => "A cosmetic accessory for your cat. No stat bonus.",
            ItemCategory.Effect => "A visual effect that plays when its trigger occurs.",
            ItemCategory.Emote => "A social animation you can use during a match.",
            _ => string.Empty
        };

        private static string BuildDetailDescription(string description, string status)
        {
            var result = "<color=#DCEBFFFF>" + description + "</color>";

            if (!string.IsNullOrWhiteSpace(status))
            {
                result += "\n\n<color=#9FB9DFFF>" + status + "</color>";
            }

            return result;
        }

        private sealed class DetailRowBinding
        {
            public DetailRowBinding(Image background, TMP_Text label, TMP_Text value)
            {
                Background = background;
                Label = label;
                Value = value;
            }

            public Image Background { get; }
            public TMP_Text Label { get; }
            public TMP_Text Value { get; }

            public void Set(string label, string value)
            {
                if (Label != null)
                {
                    Label.text = label ?? string.Empty;
                }

                if (Value != null)
                {
                    Value.text = value ?? string.Empty;
                }
            }

            public void SetVisible(bool visible)
            {
                if (Background != null)
                {
                    Background.gameObject.SetActive(visible);
                }
            }
        }

        private sealed class CardBinding
        {
            public CardBinding(
                ItemDescriptor item,
                GameObject root,
                Button button,
                Image background,
                Image icon,
                TMP_Text name,
                Transform itemLock,
                Transform check,
                TMP_Text price,
                Image acquisitionIcon,
                RectTransform ownedParent,
                RectTransform unownedParent)
            {
                Item = item;
                Root = root;
                Button = button;
                Background = background;
                Icon = icon;
                Name = name;
                Lock = itemLock;
                Check = check;
                Price = price;
                AcquisitionIcon = acquisitionIcon;
                OwnedParent = ownedParent;
                UnownedParent = unownedParent;
            }

            public ItemDescriptor Item { get; }
            public GameObject Root { get; }
            public Button Button { get; }
            public Image Background { get; }
            public Image Icon { get; }
            public TMP_Text Name { get; }
            public Transform Lock { get; }
            public Transform Check { get; }
            public TMP_Text Price { get; }
            public Image AcquisitionIcon { get; set; }
            public RectTransform OwnedParent { get; }
            public RectTransform UnownedParent { get; }
        }

        private readonly struct ButtonBinding
        {
            public ButtonBinding(Button button, UnityAction action)
            {
                Button = button;
                Action = action;
            }

            public Button Button { get; }
            public UnityAction Action { get; }
        }
    }
}
