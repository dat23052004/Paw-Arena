using System;
using System.Collections.Generic;
using DG.Tweening;
using PawArena.Core.Eggs;
using PawArena.Core.Services;
using PawArena.UI.Events;
using PawArena.LiveEvents;
using UnityEngine;
using UnityEngine.Serialization;
using UnityEngine.UI;

namespace PawArena.UI.Shop
{
    /// <summary>Owns Shop presentation, section navigation and purchase-intent forwarding.</summary>
    [DisallowMultipleComponent]
    public sealed class ShopScreenView : MonoBehaviour
    {
        private const float CountdownRefreshInterval = 1f;
        private const float SectionScrollDuration = 0.42f;
        private const float TabHitAreaAlpha = 0.001f;

        [Header("Data")]
        [SerializeField] private ShopCatalog _catalog = null;

        [Header("Scrolling")]
        [SerializeField] private ScrollRect _scrollRect = null;
        [SerializeField] private RectTransform _viewport = null;
        [SerializeField] private RectTransform _content = null;
        [SerializeField] private RectTransform _eggsSection = null;
        [SerializeField] private RectTransform _bundlesSection = null;
        [SerializeField] private RectTransform _coinsSection = null;

        [Header("Tabs")]
        [SerializeField] private Button _eggsTab = null;
        [SerializeField] private Button _bundlesTab = null;
        [SerializeField] private Button _coinsTab = null;
        [SerializeField] private Image _eggsTabBackground = null;
        [SerializeField] private Image _bundlesTabBackground = null;
        [SerializeField] private Image _coinsTabBackground = null;
        [Header("Dynamic content")]
        [SerializeField] private RectTransform _eggContainer = null;
        [FormerlySerializedAs("_eggTemplate")]
        [FormerlySerializedAs("_eggStandardTemplate")]
        [SerializeField] private ShopOfferCardView _eggStandardPrefab = null;
        [FormerlySerializedAs("_eggLimitedTemplate")]
        [SerializeField] private ShopOfferCardView _eggLimitedPrefab = null;
        [SerializeField] private RectTransform _bundleContainer = null;
        [FormerlySerializedAs("_bundleTemplate")]
        [SerializeField] private ShopOfferCardView _bundlePrefab = null;
        [SerializeField] private RectTransform _specialPackContainer = null;
        [FormerlySerializedAs("_specialPackTemplate")]
        [SerializeField] private ShopOfferCardView _specialPackPrefab = null;
        [SerializeField] private RectTransform _coinPackContainer = null;
        [FormerlySerializedAs("_coinPackTemplate")]
        [SerializeField] private ShopOfferCardView _coinPackPrefab = null;

        private readonly List<ShopOfferCardView> _cards = new();
        private readonly Vector3[] _viewportCorners = new Vector3[4];
        private readonly Vector3[] _sectionCorners = new Vector3[4];
        private bool _initialized;
        private bool _isProgrammaticScroll;
        private float _nextCountdownRefresh;
        private readonly List<SeasonalBundleCard> _liveCards = new();
        private ShopSection _selectedSection = ShopSection.Eggs;
        private EggShopRuntimeController _eggRuntimeController;
        private Tween _sectionScrollTween;

        /// <summary>Raised when a purchase button is pressed; no transaction is executed by the view.</summary>
        public event Action<ShopPurchaseRequest> PurchaseRequested;

        /// <summary>Raised when the player requests the odds for an egg.</summary>
        public event Action<string> EggOddsRequested;

        /// <summary>Raised when the player requests the tier selector for an egg.</summary>
        public event Action<string> EggTiersRequested;

        /// <summary>Raised by the gift placeholder button.</summary>
        public event Action<string> EggGiftRequested;

        private void Awake() => Initialize();

        private void Start()
        {
            if (!_initialized)
            {
                return;
            }

            _eggRuntimeController = GetComponent<EggShopRuntimeController>();
            if (_eggRuntimeController == null)
            {
                _eggRuntimeController = gameObject.AddComponent<EggShopRuntimeController>();
            }

            if (_eggRuntimeController.Initialize(this, _catalog))
            {
                Refresh();
            }
        }

        private void OnEnable()
        {
            Initialize();
            if (!_initialized)
            {
                return;
            }

            RebuildLayoutHierarchy();
            SelectSection(ShopSection.Eggs, true, false);
            RefreshCountdowns();
        }

        private RectTransform _group;
        private RectTransform _groupSource;
        private float _groupScroll;

        internal RectTransform OpenGroup(RectTransform button, float width, float height)
        {
            bool same = _group && _groupSource == button;
            CloseGroup();
            if (same) return null;

            _scrollRect.StopMovement();
            _groupScroll = _content.anchoredPosition.y;
            _groupSource = button;
            // Keep the entire sheet inside the mask even for a partially visible egg.
            var point = (Vector2)_viewport.InverseTransformPoint(button.position) - _viewport.rect.center;
            float dx = Mathf.Max(0, (_viewport.rect.width - width) * .5f - 10);
            float dy = Mathf.Max(0, (_viewport.rect.height - height) * .5f - 10);
            float y = point.y - height * .5f - 32;
            if (y < -dy && point.y + height * .5f + 32 <= dy)
                y = point.y + height * .5f + 32;
            _group = PlazaStyle.Rect(_viewport, "Group preview", Mathf.Clamp(point.x, -dx, dx),
                Mathf.Clamp(y, -dy, dy), width, height);
            return _group;
        }

        internal void CloseGroup()
        {
            if (!_group) return;
            _group.gameObject.SetActive(false);
            Destroy(_group.gameObject);
            _group = _groupSource = null;
        }

        private void OnDisable()
        {
            CloseGroup();
            KillSectionScrollTween();
        }

        private void Update()
        {
            if (Time.unscaledTime < _nextCountdownRefresh)
            {
                return;
            }

            RefreshCountdowns();
        }

        private void OnDestroy()
        {
            KillSectionScrollTween();
            if (!_initialized)
            {
                return;
            }

            _eggsTab?.onClick.RemoveListener(HandleEggsRequested);
            _bundlesTab?.onClick.RemoveListener(HandleBundlesRequested);
            _coinsTab?.onClick.RemoveListener(HandleCoinsRequested);
            _scrollRect?.onValueChanged.RemoveListener(HandleScrollChanged);
        }

        /// <summary>Rebuilds visible cards from the currently assigned catalog.</summary>
        public void Refresh()
        {
            ClearCards();
            if (_catalog == null)
            {
                Debug.LogError($"{nameof(_catalog)} is not assigned.", this);
                return;
            }

            BuildEggs();
            BuildBundles();
            BuildCoinPacks();
            RebuildLayoutHierarchy();
        }

        private void Initialize()
        {
            if (_initialized)
            {
                return;
            }

            ResolveFallbackReferences();
            if (_scrollRect == null || _viewport == null || _content == null)
            {
                Debug.LogError("Shop ScrollRect, Viewport and Content references are required.", this);
                enabled = false;
                return;
            }

            _eggsTab?.onClick.AddListener(HandleEggsRequested);
            _bundlesTab?.onClick.AddListener(HandleBundlesRequested);
            _coinsTab?.onClick.AddListener(HandleCoinsRequested);
            _scrollRect.onValueChanged.AddListener(HandleScrollChanged);
            ConfigureLayoutHierarchy();
            _initialized = true;
            Refresh();
        }

        private void ResolveFallbackReferences()
        {
            _eggsTab ??= FindNamedComponent<Button>("ShopTab_Eggs");
            _bundlesTab ??= FindNamedComponent<Button>("ShopTab_Bundles");
            _coinsTab ??= FindNamedComponent<Button>("ShopTab_Coins");
            _eggsTabBackground ??= FindNamedComponent<Image>("TabBackground_Eggs");
            _bundlesTabBackground ??= FindNamedComponent<Image>("TabBackground_Bundles");
            _coinsTabBackground ??= FindNamedComponent<Image>("TabBackground_Coins");
            _eggsSection ??= FindRectTransform("ShopEggsSection");
            _bundlesSection ??= FindRectTransform("ShopBundlesSection");
            _coinsSection ??= FindRectTransform("ShopCoinsSection");
            _eggContainer ??= FindRectTransform("ShopEggsSectionContent");
            _bundleContainer ??= _bundlesSection;
            _specialPackContainer ??= FindRectTransform("ShopSpecialPacksRow");
            _coinPackContainer ??= FindRectTransform("ShopCoinPacksRow");
            _eggStandardPrefab ??= _catalog?.EggStandardPrefab;
            _eggLimitedPrefab ??= _catalog?.EggLimitedPrefab;
            _bundlePrefab ??= _catalog?.BundlePrefab;
            _specialPackPrefab ??= _catalog?.SpecialPackPrefab;
            _coinPackPrefab ??= _catalog?.CoinPackPrefab;
            HideAuthoredPreview("ShopEggStandardTemplate");
            HideAuthoredPreview("ShopEggLimitedTemplate");
            ConfigureTabButton(_eggsTab);
            ConfigureTabButton(_bundlesTab);
            ConfigureTabButton(_coinsTab);
            ConfigureSelectedBackground(_eggsTabBackground);
            ConfigureSelectedBackground(_bundlesTabBackground);
            ConfigureSelectedBackground(_coinsTabBackground);
            EnsureViewportRaycastTarget();
        }

        private static void ConfigureTabButton(Button button)
        {
            if (button == null)
            {
                return;
            }

            button.gameObject.SetActive(true);
            button.enabled = true;
            button.interactable = true;
            button.transition = Selectable.Transition.None;
            button.navigation = new UnityEngine.UI.Navigation
            {
                mode = UnityEngine.UI.Navigation.Mode.None
            };

            var hitArea = button.GetComponent<Image>();
            if (hitArea == null)
            {
                hitArea = button.gameObject.AddComponent<Image>();
            }

            hitArea.sprite = null;
            hitArea.color = new Color(1f, 1f, 1f, TabHitAreaAlpha);
            hitArea.raycastTarget = true;
            button.targetGraphic = hitArea;
        }

        private static void ConfigureSelectedBackground(Image background)
        {
            if (background != null)
            {
                background.raycastTarget = false;
            }
        }

        private void HideAuthoredPreview(string objectName)
        {
            var preview = FindRectTransform(objectName);
            if (preview != null)
            {
                preview.gameObject.SetActive(false);
            }
        }

        private void EnsureViewportRaycastTarget()
        {
            if (_viewport == null)
            {
                return;
            }

            var image = _viewport.GetComponent<Image>();
            if (image == null)
            {
                image = _viewport.gameObject.AddComponent<Image>();
                image.color = new Color(1f, 1f, 1f, 0.001f);
            }

            image.raycastTarget = true;
        }

        private RectTransform FindRectTransform(string objectName)
        {
            return FindNamedComponent<RectTransform>(objectName);
        }

        private T FindNamedComponent<T>(string objectName) where T : Component
        {
            var components = GetComponentsInChildren<T>(true);
            for (var index = 0; index < components.Length; index++)
            {
                if (string.Equals(components[index].name, objectName, StringComparison.Ordinal))
                {
                    return components[index];
                }
            }

            return null;
        }

        private void ConfigureLayoutHierarchy()
        {
            SetSectionActive(_eggsSection);
            SetSectionActive(_bundlesSection);
            SetSectionActive(_coinsSection);
            SetSectionActive(_specialPackContainer);
        }

        private static void SetSectionActive(RectTransform section)
        {
            if (section != null)
            {
                section.gameObject.SetActive(true);
            }
        }

        private void BuildEggs()
        {
            if ((_eggStandardPrefab == null && _eggLimitedPrefab == null) ||
                _eggContainer == null)
            {
                return;
            }

            if (_eggStandardPrefab != null)
            {
                HideSceneTemplate(_eggStandardPrefab);
            }

            if (_eggLimitedPrefab != null)
            {
                HideSceneTemplate(_eggLimitedPrefab);
            }

            foreach (var offer in _catalog.Eggs)
            {
                if (offer == null) continue;
                BuildEggCard(offer.LimitedTime ? _eggLimitedPrefab : _eggStandardPrefab,
                    offer, offer.LimitedTime ? "EggLimited" : "EggStandard");
            }
        }

        private void BuildEggCard(
            ShopOfferCardView prefab,
            ShopCatalog.EggOffer offer,
            string instancePrefix)
        {
            if (prefab == null || offer == null)
            {
                return;
            }

            var card = Instantiate(prefab, _eggContainer);
            card.name = $"{instancePrefix}_{offer.Id}";
            card.gameObject.SetActive(true);
            if (_eggRuntimeController != null
                && _eggRuntimeController.TryGetBinding(
                    offer.Id,
                    out EggDescriptor egg,
                    out EggTierDescriptor tier))
            {
                card.BindEgg(
                    offer,
                    egg,
                    tier,
                    HandlePurchaseRequested,
                    HandleEggOddsRequested,
                    HandleEggTiersRequested,
                    HandleEggGiftRequested);
            }
            else
            {
                card.BindEgg(offer, HandlePurchaseRequested);
            }

            _cards.Add(card);
        }

        private void BuildBundles()
        {
            SetSectionActive(_bundlesSection);
            if (_bundlePrefab != null)
            {
                HideSceneTemplate(_bundlePrefab);
            }

            if (_specialPackPrefab != null)
            {
                HideSceneTemplate(_specialPackPrefab);
            }

            var hud = GetComponentInParent<SeasonHud>();
            if (hud && _bundleContainer && ServiceRegistry.TryGet<ILiveEventService>(out var season) && season.IsActive)
            {
                foreach (var bundle in season.Definition.Bundles)
                {
                    if (bundle.BundleId?.StartsWith("noel-") != true) continue;
                    if (!season.IsAvailable(bundle.StartHourOffset, bundle.EndHourOffset)) continue;
                    _liveCards.Add(SeasonalBundleCard.Create(_bundleContainer,season,bundle,hud,
                        () => HandleEggGiftRequested(bundle.BundleId)));
                }
            }
            bool showSeason = _liveCards.Count > 0;
            for (var i = 0; i < _catalog.Bundles.Count; i++)
            {
                var offer = _catalog.Bundles[i];
                if (offer == null)
                {
                    continue;
                }

                if (offer.Id == "voltage" && !offer.SpecialPack && !offer.SoldOut &&
                    _bundleContainer && string.IsNullOrEmpty(offer.EndsAtUtc))
                {
                    _liveCards.Add(SeasonalBundleCard.CreateVoltage(_bundleContainer, offer, HandlePurchaseRequested));
                    continue;
                }
                if (showSeason && !offer.SpecialPack && offer.SoldOut) continue;
                if (offer.SpecialPack &&
                    (_specialPackPrefab == null || _specialPackContainer == null))
                {
                    Debug.LogError(
                        $"Special pack '{offer.Id}' requires the authored " +
                        "ShopSpecialPacksRow and PF_ShopSpecialPack references.",
                        this);
                    continue;
                }

                var prefab = offer.SpecialPack ? _specialPackPrefab : _bundlePrefab;
                var container = offer.SpecialPack ? _specialPackContainer : _bundleContainer;
                if (prefab == null || container == null)
                {
                    continue;
                }

                var card = Instantiate(prefab, container);
                card.gameObject.SetActive(true);
                card.name = offer.SpecialPack
                    ? $"SpecialPack_{offer.Id}"
                    : $"Bundle_{offer.Id}";
                card.BindBundle(offer, HandlePurchaseRequested);
                _cards.Add(card);
            }

            if (_specialPackContainer != null && _specialPackContainer != _bundleContainer)
            {
                _specialPackContainer.SetAsLastSibling();
            }
        }

        private void BuildCoinPacks()
        {
            if (_coinPackPrefab == null || _coinPackContainer == null)
            {
                return;
            }

            HideSceneTemplate(_coinPackPrefab);
            for (var i = 0; i < _catalog.CoinPacks.Count; i++)
            {
                var card = Instantiate(_coinPackPrefab, _coinPackContainer);
                card.gameObject.SetActive(true);
                card.name = $"CoinPack_{_catalog.CoinPacks[i].Id}";
                card.BindCoinPack(_catalog.CoinPacks[i], HandlePurchaseRequested);
                _cards.Add(card);
            }
        }

        private void ClearCards()
        {
            CloseGroup();
            foreach (var card in _liveCards)
            {
                if (!card) continue;
                card.gameObject.SetActive(false);
                Destroy(card.gameObject);
            }
            _liveCards.Clear();
            for (var i = 0; i < _cards.Count; i++)
            {
                if (_cards[i] != null)
                {
                    _cards[i].gameObject.SetActive(false);
                    Destroy(_cards[i].gameObject);
                }
            }

            _cards.Clear();
        }

        private static void HideSceneTemplate(ShopOfferCardView candidate)
        {
            if (candidate != null && candidate.gameObject.scene.IsValid())
            {
                candidate.gameObject.SetActive(false);
            }
        }

        private void RebuildLayoutHierarchy()
        {
            Canvas.ForceUpdateCanvases();
            RebuildLayout(_eggContainer);
            RebuildLayout(_bundleContainer);
            RebuildLayout(_specialPackContainer);
            RebuildLayout(_coinPackContainer);
            RebuildLayout(_eggsSection);
            RebuildLayout(_bundlesSection);
            RebuildLayout(_coinsSection);
            RebuildLayout(_content);
            Canvas.ForceUpdateCanvases();
        }

        private static void RebuildLayout(RectTransform target)
        {
            if (target != null)
            {
                LayoutRebuilder.ForceRebuildLayoutImmediate(target);
            }
        }

        private void HandleEggsRequested() => SelectSection(ShopSection.Eggs, true);
        private void HandleBundlesRequested() => SelectSection(ShopSection.Bundles, true);
        private void HandleCoinsRequested() => SelectSection(ShopSection.Coins, true);

        private void HandlePurchaseRequested(ShopPurchaseRequest request) => PurchaseRequested?.Invoke(request);

        private void HandleEggOddsRequested(string eggId) => EggOddsRequested?.Invoke(eggId);

        private void HandleEggTiersRequested(string eggId) => EggTiersRequested?.Invoke(eggId);

        private void HandleEggGiftRequested(string eggId) => EggGiftRequested?.Invoke(eggId);

        private void HandleScrollChanged(Vector2 _)
        {
            if (_group && Mathf.Abs(_content.anchoredPosition.y - _groupScroll) > 3) CloseGroup();
            if (_isProgrammaticScroll)
            {
                return;
            }

            SelectSection(FindVisibleSection(), false);
        }

        private void SelectSection(ShopSection section, bool scroll, bool animated = true)
        {
            if (scroll) CloseGroup();
            _selectedSection = section;
            ApplyTabVisuals();
            if (!scroll)
            {
                return;
            }

            var target = section switch
            {
                ShopSection.Bundles => _bundlesSection,
                ShopSection.Coins => _coinsSection,
                _ => _eggsSection
            };
            ScrollTo(target, animated);
        }

        private void ScrollTo(RectTransform section, bool animated)
        {
            if (section == null)
            {
                return;
            }

            RebuildLayoutHierarchy();
            var scrollableHeight = Mathf.Max(0f, _content.rect.height - _viewport.rect.height);
            var bounds = RectTransformUtility.CalculateRelativeRectTransformBounds(_content, section);
            var distanceFromTop = Mathf.Max(0f, _content.rect.yMax - bounds.max.y);
            var normalized = scrollableHeight <= 0.01f
                ? 1f
                : 1f - Mathf.Clamp01(distanceFromTop / scrollableHeight);

            KillSectionScrollTween();
            _scrollRect.StopMovement();
            if (!animated || Mathf.Approximately(_scrollRect.verticalNormalizedPosition, normalized))
            {
                _isProgrammaticScroll = true;
                _scrollRect.verticalNormalizedPosition = normalized;
                _isProgrammaticScroll = false;
                return;
            }

            _isProgrammaticScroll = true;
            _sectionScrollTween = DOTween.To(
                    () => _scrollRect.verticalNormalizedPosition,
                    value => _scrollRect.verticalNormalizedPosition = value,
                    normalized,
                    SectionScrollDuration)
                .SetEase(Ease.OutCubic)
                .SetUpdate(true)
                .SetTarget(this)
                .SetLink(gameObject, LinkBehaviour.KillOnDestroy)
                .OnComplete(CompleteSectionScroll);
        }

        private void CompleteSectionScroll()
        {
            _sectionScrollTween = null;
            _isProgrammaticScroll = false;
        }

        private void KillSectionScrollTween()
        {
            if (_sectionScrollTween != null && _sectionScrollTween.IsActive())
            {
                _sectionScrollTween.Kill(false);
            }

            _sectionScrollTween = null;
            _isProgrammaticScroll = false;
        }

        private ShopSection FindVisibleSection()
        {
            _viewport.GetWorldCorners(_viewportCorners);
            // Keep the current category selected until the next section reaches mid-screen.
            var midpoint = (_viewportCorners[1].y + _viewportCorners[0].y) * .5f;
            var bestSection = ShopSection.Eggs;
            var bestDistance = float.MaxValue;
            EvaluateSection(_eggsSection, ShopSection.Eggs, midpoint, ref bestSection, ref bestDistance);
            EvaluateSection(_bundlesSection, ShopSection.Bundles, midpoint, ref bestSection, ref bestDistance);
            EvaluateSection(_coinsSection, ShopSection.Coins, midpoint, ref bestSection, ref bestDistance);
            return bestSection;
        }

        private void EvaluateSection(
            RectTransform section,
            ShopSection candidate,
            float midpoint,
            ref ShopSection bestSection,
            ref float bestDistance)
        {
            if (section == null)
            {
                return;
            }

            section.GetWorldCorners(_sectionCorners);
            var distance = Mathf.Abs(midpoint - Mathf.Clamp(midpoint, _sectionCorners[0].y, _sectionCorners[1].y));
            if (distance >= bestDistance)
            {
                return;
            }

            bestDistance = distance;
            bestSection = candidate;
        }

        private void ApplyTabVisuals()
        {
            SetTabSelected(_eggsTabBackground, _selectedSection == ShopSection.Eggs);
            SetTabSelected(_bundlesTabBackground, _selectedSection == ShopSection.Bundles);
            SetTabSelected(_coinsTabBackground, _selectedSection == ShopSection.Coins);
        }

        private static void SetTabSelected(Image selectedBackground, bool selected)
        {
            if (selectedBackground != null)
            {
                selectedBackground.gameObject.SetActive(selected);
            }
        }

        private void RefreshCountdowns()
        {
            _nextCountdownRefresh = Time.unscaledTime + CountdownRefreshInterval;
            foreach (var card in _liveCards) card.Tick();
            var now = DateTimeOffset.UtcNow;
            for (var i = 0; i < _cards.Count; i++)
            {
                _cards[i]?.RefreshCountdown(now);
            }
        }

        private enum ShopSection
        {
            Eggs,
            Bundles,
            Coins
        }
    }
}
