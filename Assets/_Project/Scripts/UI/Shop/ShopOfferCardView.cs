using System;
using System.Collections.Generic;
using PawArena.Core.Eggs;
using PawArena.Core.Services;
using PawArena.Core.Inventory;
using PawArena.UI.Events;
using PawArena.Core.Economy;
using TMPro;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.UI;

namespace PawArena.UI.Shop
{
    /// <summary>Reusable card renderer for egg, bundle and coin-pack catalog entries.</summary>
    [DisallowMultipleComponent]
    public sealed class ShopOfferCardView : MonoBehaviour
    {
        [Header("Content")]
        [SerializeField] private Image _artwork = null;
        [SerializeField] private TMP_Text _title = null;
        [SerializeField] private TMP_Text _subtitle = null;
        [SerializeField] private TMP_Text _badge = null;
        [SerializeField] private TMP_Text _countdown = null;
        [Tooltip("Root used by the segmented limited-offer countdown.")]
        [SerializeField] private GameObject _countdownPanel = null;
        [SerializeField] private TMP_Text _countdownDays = null;
        [SerializeField] private TMP_Text _countdownHours = null;
        [SerializeField] private TMP_Text _countdownMinutes = null;
        [SerializeField] private TMP_Text _countdownSeconds = null;
        [SerializeField] private GameObject _soldOutOverlay = null;
        [Header("Rewards")]
        [SerializeField] private RectTransform _rewardContainer = null;
        [SerializeField] private ShopRewardCardView _rewardTemplate = null;

        [Header("Actions")]
        [SerializeField] private Button _secondaryButton = null;
        [SerializeField] private TMP_Text _secondaryLabel = null;
        [SerializeField] private Button _primaryButton = null;
        [SerializeField] private TMP_Text _primaryLabel = null;
        [SerializeField] private TMP_Text _primaryPriceLabel = null;
        [SerializeField] private Button _buyOneButton = null;
        [SerializeField] private TMP_Text _buyOneLabel = null;
        [SerializeField] private Button _buyThreeButton = null;
        [SerializeField] private TMP_Text _buyThreeLabel = null;
        [SerializeField] private TMP_Text _buyThreeOriginalPriceLabel = null;
        [SerializeField] private GameObject _buyThreeOriginalPriceStrike = null;
        [SerializeField] private TMP_Text _buyThreePriceLabel = null;
        [SerializeField] private TMP_Text _buyThreeDiscountLabel = null;
        [SerializeField] private Button _buyTenButton = null;
        [SerializeField] private TMP_Text _buyTenLabel = null;
        [SerializeField] private TMP_Text _buyTenOriginalPriceLabel = null;
        [SerializeField] private GameObject _buyTenOriginalPriceStrike = null;
        [SerializeField] private TMP_Text _buyTenPriceLabel = null;
        [SerializeField] private TMP_Text _buyTenDiscountLabel = null;
        [SerializeField] private Button _giftButton = null;

        private readonly List<ShopRewardCardView> _authoredRewardSlots = new();
        private readonly List<ShopRewardCardView> _spawnedRewardCards = new();
        private readonly List<ButtonBinding> _buttonBindings = new();
        private string _endsAtUtc = string.Empty;

        /// <summary>Applies one egg definition and forwards all purchase controls as intents.</summary>
        public void BindEgg(ShopCatalog.EggOffer offer, Action<ShopPurchaseRequest> onPurchase)
        {
            ResetBindings();
            if (offer == null)
            {
                gameObject.SetActive(false);
                return;
            }

            gameObject.SetActive(true);
            ApplyCommon(offer.Title, offer.Subtitle, offer.Artwork, offer.EndsAtUtc);
            SetText(_badge, offer.LimitedTime ? "LIMITED TIME" : string.Empty);
            SetActive(_soldOutOverlay, false);
            RefreshRewards(offer.Rewards, true);

            ConfigureButton(
                _secondaryButton,
                _secondaryLabel,
                offer.ShowTiers ? "Tiers" : "Odds",
                true,
                false,
                null);
            ConfigureButton(
                _primaryButton,
                _primaryPriceLabel,
                FormatPrice(offer.HatchPrice),
                true,
                offer.HatchPrice >= 0,
                () => onPurchase?.Invoke(new ShopPurchaseRequest(
                    ShopPurchaseKind.Hatch,
                    offer.Id,
                    1,
                    offer.HatchCurrency,
                    offer.HatchPrice,
                    false)));
            ConfigureButton(
                _buyOneButton,
                _buyOneLabel,
                FormatPrice(offer.BuyOnePrice),
                offer.BuyOnePrice > 0,
                true,
                () => RaiseEggPack(onPurchase, offer, 1, offer.BuyOnePrice, false));
            ConfigureButton(
                _buyThreeButton,
                _buyThreePriceLabel,
                FormatPrice(offer.BuyThreePrice),
                offer.BuyThreePrice > 0,
                true,
                () => RaiseEggPack(onPurchase, offer, 3, offer.BuyThreePrice, false));
            ConfigureButton(
                _buyTenButton,
                _buyTenPriceLabel,
                FormatPrice(offer.BuyTenPrice),
                offer.BuyTenPrice > 0,
                true,
                () => RaiseEggPack(onPurchase, offer, 10, offer.BuyTenPrice, false));
            StyleEggActions(offer);
            ConfigureGiftButton(
                offer.BuyOnePrice > 0,
                () => RaiseEggPack(onPurchase, offer, 1, offer.BuyOnePrice, true));
            RefreshCountdown(DateTimeOffset.UtcNow);
        }

        /// <summary>Applies authoritative egg and selected-tier data while retaining catalog artwork.</summary>
        public void BindEgg(
            ShopCatalog.EggOffer offer,
            EggDescriptor egg,
            EggTierDescriptor tier,
            Action<ShopPurchaseRequest> onPurchase,
            Action<string> onOdds,
            Action<string> onTiers,
            Action<string> onGift)
        {
            ResetBindings();
            if (offer == null || egg == null || tier == null)
            {
                gameObject.SetActive(false);
                return;
            }

            gameObject.SetActive(true);
            var subtitle = egg.Tiers.Count > 1
                ? $"{offer.Subtitle}  •  {tier.DisplayName}"
                : offer.Subtitle;
            var endsAt = egg.EndsAtUtc?.ToString("O") ?? string.Empty;
            ApplyCommon(offer.Title, subtitle, offer.Artwork, endsAt);
            SetText(_badge, egg.IsLimitedTime ? "LIMITED TIME" : string.Empty);
            SetActive(_soldOutOverlay, false);
            RefreshRewards(offer.Rewards, true);

            var hud = GetComponentInParent<SeasonHud>();
            if (hud && _authoredRewardSlots.Count > 0 && ServiceRegistry.TryGet<IItemCatalog>(out var items))
            {
                // The emote tier has more pools than the prefab. Clone a clean slot before binding.
                int count = tier.RarityPools.Count;
                for (int i = _authoredRewardSlots.Count; i < count; i++)
                    _spawnedRewardCards.Add(Instantiate(_authoredRewardSlots[0], _rewardContainer));

                for (int i = 0; i < _authoredRewardSlots.Count; i++)
                    _authoredRewardSlots[i].gameObject.SetActive(i < count);

                for (int i = 0; i < count; i++)
                {
                    var slot = i < _authoredRewardSlots.Count ? _authoredRewardSlots[i]
                        : _spawnedRewardCards[i - _authoredRewardSlots.Count];
                    slot.ShowPool(tier.RarityPools[i], items, hud, transform, egg.RewardCategory == ItemCategory.Fur);
                }
            }
            if (offer.RewardCategory != egg.RewardCategory)
            {
                Debug.LogError(
                    $"Egg '{egg.EggId}' presentation category {offer.RewardCategory} " +
                    $"does not match runtime category {egg.RewardCategory}.",
                    this);
            }

            var isAvailable = egg.IsAvailable(DateTimeOffset.UtcNow);
            ConfigureButton(
                _secondaryButton,
                _secondaryLabel,
                egg.Tiers.Count > 1 ? "Tiers" : "Odds",
                true,
                true,
                egg.Tiers.Count > 1
                    ? () => onTiers?.Invoke(egg.EggId)
                    : () => onOdds?.Invoke(egg.EggId));
            ConfigureEggOption(
                _primaryButton,
                _primaryPriceLabel,
                egg.EggId,
                tier,
                EggHatchOptionIds.CoinsSingle,
                isAvailable,
                onPurchase);
            ConfigureEggOption(
                _buyOneButton,
                _buyOneLabel,
                egg.EggId,
                tier,
                EggHatchOptionIds.PremiumSingle,
                isAvailable,
                onPurchase);
            ConfigureEggOption(
                _buyThreeButton,
                _buyThreePriceLabel,
                egg.EggId,
                tier,
                EggHatchOptionIds.PremiumTriple,
                isAvailable,
                onPurchase);
            ConfigureEggOption(
                _buyTenButton,
                _buyTenPriceLabel,
                egg.EggId,
                tier,
                EggHatchOptionIds.PremiumTen,
                isAvailable,
                onPurchase);
            StyleEggActions(offer);
            ConfigureGiftButton(true, () => onGift?.Invoke(egg.EggId));
            RefreshCountdown(DateTimeOffset.UtcNow);
        }

        /// <summary>Applies one bundle definition and its availability state.</summary>
        public void BindBundle(ShopCatalog.BundleOffer offer, Action<ShopPurchaseRequest> onPurchase)
        {
            ResetBindings();
            if (offer == null)
            {
                gameObject.SetActive(false);
                return;
            }

            gameObject.SetActive(true);
            ApplyCommon(offer.Title, offer.Subtitle, offer.Artwork, offer.EndsAtUtc);
            var badge = offer.SoldOut
                ? "SOLD OUT"
                : offer.DiscountPercent > 0
                    ? $"{offer.DiscountPercent}% OFF"
                    : offer.SpecialPack ? "SPECIAL" : string.Empty;
            SetText(_badge, badge);
            SetActive(_soldOutOverlay, offer.SoldOut);
            RefreshRewards(offer.Rewards, false);
            if (_rewardContainer)
            {
                int separator = 0;
                foreach (Transform child in _rewardContainer)
                    if (child.name.StartsWith("RewardPlus", StringComparison.Ordinal))
                        child.gameObject.SetActive(++separator < offer.Rewards.Count);
            }
            ConfigureButton(_secondaryButton, _secondaryLabel, string.Empty, false, false, null);
            if (offer.SpecialPack)
            {
                StylePrice(_primaryButton, "Green");
                _artwork.preserveAspect = true;
                if (offer.Id == "double-coins") _artwork.sprite = PlazaStyle.Art("Coins");
                var light = PlazaStyle.Graphic(_artwork.transform.parent, "Soft light", PlazaStyle.Art("Glow"), 0, 0, 184, 184);
                light.rectTransform.SetSiblingIndex(_artwork.transform.GetSiblingIndex());
                light.rectTransform.position = _artwork.rectTransform.TransformPoint(_artwork.rectTransform.rect.center);
                light.color = offer.Id == "vip" ? new Color32(122,150,255,135) : new Color32(255,174,58,125);
            }
            var usesSoldOutReplacement = offer.SoldOut && _soldOutOverlay != null;
            ConfigureButton(
                _primaryButton,
                _primaryLabel,
                offer.SoldOut ? "SOLD OUT" : FormatPrice(offer.Price),
                !usesSoldOutReplacement,
                !offer.SoldOut,
                () => onPurchase?.Invoke(new ShopPurchaseRequest(
                    ShopPurchaseKind.Bundle,
                    offer.Id,
                    1,
                    offer.Currency,
                    offer.Price,
                    false)));
            ConfigureButton(_buyOneButton, _buyOneLabel, string.Empty, false, false, null);
            ConfigureButton(_buyThreeButton, _buyThreeLabel, string.Empty, false, false, null);
            ConfigureButton(_buyTenButton, _buyTenLabel, string.Empty, false, false, null);
            ConfigureGiftButton(
                true,
                () => onPurchase?.Invoke(new ShopPurchaseRequest(
                    ShopPurchaseKind.Bundle,
                    offer.Id,
                    1,
                    offer.Currency,
                    offer.Price,
                    true)));
            RefreshCountdown(DateTimeOffset.UtcNow);
        }

        /// <summary>Applies one coin pack without executing its platform purchase.</summary>
        public void BindCoinPack(ShopCatalog.CoinPackOffer offer, Action<ShopPurchaseRequest> onPurchase)
        {
            ResetBindings();
            if (offer == null)
            {
                gameObject.SetActive(false);
                return;
            }

            gameObject.SetActive(true);
            ApplyCommon(
                string.IsNullOrWhiteSpace(offer.Title) ? $"{offer.CoinAmount:N0} Coins" : offer.Title,
                $"{offer.CoinAmount:N0} Coins",
                offer.Artwork,
                string.Empty);
            StylePrice(_primaryButton, "Green");
            _primaryLabel.enableAutoSizing = true;
            _primaryLabel.fontSizeMin = 18;
            _primaryLabel.fontSizeMax = 26;
            _artwork.sprite = PlazaStyle.Art("Coins");
            _artwork.preserveAspect = true;
            _artwork.rectTransform.anchoredPosition = new Vector2(7, -10);
            _artwork.rectTransform.sizeDelta = new Vector2(63, 63);
            _title.enableAutoSizing = true;
            _title.fontSizeMin = 16;
            _title.fontSizeMax = 24;
            _title.textWrappingMode = TextWrappingModes.NoWrap;
            _title.rectTransform.sizeDelta = new Vector2(-86, 35);
            _title.rectTransform.anchoredPosition = new Vector2(34, offer.BonusPercent > 0 ? -11 : -25);
            if (_badge)
            {
                _badge.color = new Color32(112,255,154,255);
                _badge.rectTransform.anchoredPosition = new Vector2(38, -45);
            }
            SetText(_badge, offer.BonusPercent > 0 ? $"+{offer.BonusPercent}%" : string.Empty);
            SetActive(_soldOutOverlay, false);
            RefreshRewards(Array.Empty<ShopCatalog.RewardDefinition>(), false);

            ConfigureButton(_secondaryButton, _secondaryLabel, string.Empty, false, false, null);
            ConfigureButton(
                _primaryButton,
                _primaryLabel,
                FormatPrice(offer.PremiumPrice),
                true,
                true,
                () => onPurchase?.Invoke(new ShopPurchaseRequest(
                    ShopPurchaseKind.CoinPack,
                    offer.Id,
                    1,
                    CurrencyType.Premium,
                    offer.PremiumPrice,
                    false)));
            ConfigureButton(_buyOneButton, _buyOneLabel, string.Empty, false, false, null);
            ConfigureButton(_buyThreeButton, _buyThreeLabel, string.Empty, false, false, null);
            ConfigureButton(_buyTenButton, _buyTenLabel, string.Empty, false, false, null);
            ConfigureGiftButton(
                true,
                () => onPurchase?.Invoke(new ShopPurchaseRequest(
                    ShopPurchaseKind.CoinPack,
                    offer.Id,
                    1,
                    CurrencyType.Premium,
                    offer.PremiumPrice,
                    true)));
        }

        /// <summary>Refreshes the countdown using an externally supplied clock value.</summary>
        public void RefreshCountdown(DateTimeOffset now)
        {
            var hasSegmentedCountdown =
                _countdownDays != null &&
                _countdownHours != null &&
                _countdownMinutes != null &&
                _countdownSeconds != null;
            if (_countdown == null && !hasSegmentedCountdown)
            {
                return;
            }

            if (!DateTimeOffset.TryParse(_endsAtUtc, out var endsAt))
            {
                SetActive(_countdownPanel, false);
                if (_countdown != null)
                {
                    _countdown.gameObject.SetActive(false);
                }

                return;
            }

            SetActive(_countdownPanel, true);
            if (_countdown != null)
            {
                _countdown.gameObject.SetActive(true);
            }

            var remaining = endsAt.ToUniversalTime() - now.ToUniversalTime();
            if (remaining <= TimeSpan.Zero)
            {
                SetCountdownSegments(TimeSpan.Zero);
                if (!hasSegmentedCountdown)
                {
                    SetText(_countdown, "Ended");
                }

                return;
            }

            SetCountdownSegments(remaining);
            if (!hasSegmentedCountdown)
            {
                SetText(
                    _countdown,
                    remaining.Days > 0
                        ? $"{remaining.Days:00}d {remaining.Hours:00}h {remaining.Minutes:00}m"
                        : $"{remaining.Hours:00}:{remaining.Minutes:00}:{remaining.Seconds:00}");
            }
        }

        private void SetCountdownSegments(TimeSpan remaining)
        {
            SetText(_countdownDays, Mathf.Max(0, remaining.Days).ToString("00"));
            SetText(_countdownHours, Mathf.Max(0, remaining.Hours).ToString("00"));
            SetText(_countdownMinutes, Mathf.Max(0, remaining.Minutes).ToString("00"));
            SetText(_countdownSeconds, Mathf.Max(0, remaining.Seconds).ToString("00"));
        }

        private void OnDestroy() => ResetBindings();

        private void ApplyCommon(string title, string subtitle, Sprite artwork, string endsAtUtc)
        {
            SetText(_title, title);
            SetText(_subtitle, subtitle);
            _endsAtUtc = endsAtUtc ?? string.Empty;
            if (_artwork != null)
            {
                _artwork.sprite = artwork;
                _artwork.enabled = artwork != null;
            }
        }

        private void RefreshRewards(
            IReadOnlyList<ShopCatalog.RewardDefinition> rewards,
            bool preserveAuthoredSlots)
        {
            CacheAuthoredRewardSlots();
            for (var i = 0; i < _spawnedRewardCards.Count; i++)
            {
                if (_spawnedRewardCards[i] != null)
                {
                    _spawnedRewardCards[i].gameObject.SetActive(false);
                    Destroy(_spawnedRewardCards[i].gameObject);
                }
            }

            _spawnedRewardCards.Clear();
            if (_rewardContainer == null)
            {
                return;
            }

            if (_authoredRewardSlots.Count > 0)
            {
                for (var i = 0; i < _authoredRewardSlots.Count; i++)
                {
                    var slot = _authoredRewardSlots[i];
                    slot.gameObject.SetActive(i < rewards.Count);
                    if (i < rewards.Count)
                    {
                        slot.Bind(rewards[i]);
                    }
                }

                if (preserveAuthoredSlots && rewards.Count != _authoredRewardSlots.Count)
                {
                    Debug.LogError(
                        $"Offer '{name}' has {_authoredRewardSlots.Count} authored reward slots " +
                        $"but {rewards.Count} reward definitions.",
                        this);
                }

                return;
            }

            if (_rewardTemplate == null)
            {
                return;
            }

            for (var i = 0; i < rewards.Count; i++)
            {
                var card = Instantiate(_rewardTemplate, _rewardContainer);
                card.name = $"Reward_{i + 1}";
                card.Bind(rewards[i]);
                _spawnedRewardCards.Add(card);
            }
        }

        private void CacheAuthoredRewardSlots()
        {
            _authoredRewardSlots.Clear();
            if (_rewardContainer == null)
            {
                return;
            }

            var candidates = _rewardContainer.GetComponentsInChildren<ShopRewardCardView>(true);
            for (var i = 0; i < candidates.Length; i++)
            {
                var candidate = candidates[i];
                if (candidate != null && !_spawnedRewardCards.Contains(candidate))
                {
                    _authoredRewardSlots.Add(candidate);
                }
            }
        }

        private static void RaiseEggPack(
            Action<ShopPurchaseRequest> onPurchase,
            ShopCatalog.EggOffer offer,
            int quantity,
            long price,
            bool isGift)
        {
            onPurchase?.Invoke(new ShopPurchaseRequest(
                ShopPurchaseKind.EggPack,
                offer.Id,
                quantity,
                offer.PackCurrency,
                price,
                isGift));
        }

        private void ConfigureEggOption(
            Button button,
            TMP_Text priceLabel,
            string eggId,
            EggTierDescriptor tier,
            string optionId,
            bool isAvailable,
            Action<ShopPurchaseRequest> onPurchase)
        {
            if (!tier.TryGetHatchOption(optionId, out var option))
            {
                ConfigureButton(button, priceLabel, string.Empty, false, false, null);
                return;
            }

            ConfigureButton(
                button,
                priceLabel,
                FormatPrice(option.Price),
                true,
                isAvailable,
                () => onPurchase?.Invoke(new ShopPurchaseRequest(
                    eggId,
                    tier.TierId,
                    option.OptionId,
                    option.Quantity,
                    option.Currency,
                    option.Price)));
        }

        private void LayoutEggActions()
        {
            // Both prefabs share a 1044-unit strip. Reserve gift space only on giftable offers.
            if (!_primaryButton || !_primaryLabel || !_primaryPriceLabel) return;
            bool gift = _giftButton != null;
            if (_primaryButton.transform.parent.TryGetComponent<HorizontalLayoutGroup>(out var row))
            {
                row.padding.right = row.padding.left = 0;
                row.childAlignment = TextAnchor.MiddleCenter;
            }
            void Size(Button button, float width)
            {
                if (button) ((RectTransform)button.transform).sizeDelta = new Vector2(width, 90);
            }
            Size(_secondaryButton, gift ? 132 : 152);
            Size(_primaryButton, gift ? 224 : 252);
            Size(_buyOneButton, gift ? 130 : 144);
            Size(_buyThreeButton, gift ? 190 : 208);
            Size(_buyTenButton, gift ? 210 : 231);
            Size(_giftButton, 81);
            foreach (var image in _primaryButton.GetComponentsInChildren<Image>())
            {
                if (image.name.EndsWith("PrimaryIcon"))
                    image.rectTransform.anchoredPosition = new Vector2(gift ? 104 : 110, 0);
            }
            _primaryLabel.rectTransform.offsetMin = new Vector2(9, 5);
            _primaryLabel.rectTransform.offsetMax = new Vector2(gift ? -122 : -145, -5);
            _primaryPriceLabel.rectTransform.offsetMin = new Vector2(gift ? 141 : 146, 5);
            _primaryPriceLabel.rectTransform.offsetMax = new Vector2(-10, -5);
            _primaryPriceLabel.enableAutoSizing = true;
            _primaryPriceLabel.fontSizeMin = 16;
            _primaryPriceLabel.fontSizeMax = 28;
            AlignPack(_buyThreeLabel, _buyThreeOriginalPriceLabel, _buyThreePriceLabel, 32);
            AlignPack(_buyTenLabel, _buyTenOriginalPriceLabel, _buyTenPriceLabel, 43);
        }

        private static void AlignPack(TMP_Text quantity, TMP_Text previous, TMP_Text price, float x)
        {
            if (!quantity || !previous || !price) return;
            quantity.rectTransform.sizeDelta = new Vector2(-125, -21);
            quantity.rectTransform.anchoredPosition = new Vector2(-54, -3);
            quantity.enableAutoSizing = true;
            quantity.fontSizeMin = 18;
            quantity.fontSizeMax = 30;
            var upper = (RectTransform)previous.transform.parent;
            upper.anchoredPosition = new Vector2(x, 22);
            var lower = (RectTransform)price.transform.parent;
            lower.anchoredPosition = new Vector2(x, -15);
            lower.sizeDelta = new Vector2(103, 46);
            price.enableAutoSizing = true;
            price.fontSizeMin = 18;
            price.fontSizeMax = 32;
        }

        private static void StylePrice(Button button, string surface)
        {
            if (!button || !button.image) return;
            var h = ((RectTransform)button.transform).rect.height;
            PlazaStyle.Skin(button.image, surface, 148f / Mathf.Max(45, h));
        }

        private void StyleEmoteEgg()
        {
            if (transform.Find("Stage")) return;
            var background = GetComponent<Image>();
            PlazaStyle.Skin(background, "Frame");
            background.color = new Color32(236, 174, 255, 255);
            var inset = PlazaStyle.Graphic(transform, "Stage", null, 0, 0, -8, -8);
            inset.rectTransform.SetAsFirstSibling();
            inset.rectTransform.anchorMin = Vector2.zero;
            inset.rectTransform.anchorMax = Vector2.one;
            PlazaStyle.Skin(inset, "Frame");
            inset.color = new Color32(59, 37, 116, 255);
            var spot = PlazaStyle.Graphic(inset.transform, "Spotlight", PlazaStyle.Art("Glow"), -400, 14, 310, 310);
            spot.color = new Color32(255, 92, 194, 170);
            var stage = PlazaStyle.Graphic(inset.transform, "Light pool", PlazaStyle.Art("Glow"), -406, -98, 216, 55);
            stage.preserveAspect = false;
            stage.color = new Color32(255, 155, 240, 236);
            for (int i = 0; i < 10; i++)
            {
                float size = i % 3 == 0 ? 29 : 14;
                float x = i < 4 ? -491 + (i % 2) * 171 : -178 + (i - 4) * 116;
                float y = i < 4 ? 103 - 128 * (i / 2) - i * 14 : 183 + (i * 37) % 43;
                var star = PlazaStyle.Graphic(inset.transform, "Spark", PlazaStyle.Art("Star"), x, y, size, size);
                star.color = new Color32(255, 221, 243, 185);
            }
            _artwork.rectTransform.sizeDelta = new Vector2(196, 226);
        }

        private void AnimateEgg()
        {
            if (_title)
            {
                _title.color = Color.white;
                _title.enableAutoSizing = true;
                _title.fontSizeMax = 39;
                _title.fontSizeMin = 25;
                _title.textWrappingMode = TextWrappingModes.NoWrap;
                _title.rectTransform.sizeDelta = new Vector2(590, -8);
            }
            EggPreviewMotion.Attach(_artwork, null, .6f, true);
        }

        private void StyleEggActions(ShopCatalog.EggOffer offer)
        {
            if (offer.LimitedTime || offer.RewardCategory == ItemCategory.Emote) AnimateEgg();
            if (offer.RewardCategory == ItemCategory.Emote) StyleEmoteEgg();
            StylePrice(_secondaryButton, "Navy");
            StylePrice(_primaryButton, "Gold");
            StylePrice(_buyOneButton, "Green");
            StylePrice(_buyThreeButton, "Green");
            StylePrice(_buyTenButton, "Green");
            LayoutEggActions();
            SetText(_primaryLabel, "Hatch");
            SetText(_buyThreeLabel, "×3");
            SetText(_buyTenLabel, "×10");
            SetDiscountPresentation(
                _buyThreeOriginalPriceLabel,
                _buyThreeOriginalPriceStrike,
                _buyThreeDiscountLabel,
                offer.BuyThreeOriginalPrice,
                offer.BuyThreeDiscountPercent);
            SetDiscountPresentation(
                _buyTenOriginalPriceLabel,
                _buyTenOriginalPriceStrike,
                _buyTenDiscountLabel,
                offer.BuyTenOriginalPrice,
                offer.BuyTenDiscountPercent);
        }

        private static void SetDiscountPresentation(
            TMP_Text originalPriceLabel,
            GameObject originalPriceStrike,
            TMP_Text discountLabel,
            long originalPrice,
            int discountPercent)
        {
            var showDiscount = originalPrice > 0 && discountPercent > 0;
            SetText(
                originalPriceLabel,
                showDiscount ? FormatPrice(originalPrice) : string.Empty);
            SetActive(originalPriceStrike, showDiscount);
            SetText(
                discountLabel,
                showDiscount ? $"-{discountPercent}%" : string.Empty);
        }

        private void ConfigureGiftButton(bool visible, UnityAction action)
        {
            if (_giftButton == null)
            {
                return;
            }

            _giftButton.gameObject.SetActive(visible);
            _giftButton.interactable = visible;
            if (_giftButton.image)
            {
                PlazaStyle.Skin(_giftButton.image,"Pink",2.1f);
                foreach (var mark in _giftButton.GetComponentsInChildren<Image>(true))
                {
                    if (mark == _giftButton.image || !mark.name.EndsWith("GiftIcon")) continue;
                    mark.sprite = PlazaStyle.Art("Gift");
                    mark.color = Color.white;
                    var rt = mark.rectTransform;
                    rt.anchorMin = Vector2.one * .16f;
                    rt.anchorMax = Vector2.one * .84f;
                    rt.offsetMin = rt.offsetMax = Vector2.zero;
                    mark.preserveAspect = true;
                }
            }
            AddBinding(_giftButton, visible ? action : null);
        }

        private void ConfigureButton(
            Button button,
            TMP_Text label,
            string text,
            bool visible,
            bool interactable,
            UnityAction action)
        {
            if (button == null)
            {
                return;
            }

            button.gameObject.SetActive(visible);
            button.interactable = visible && interactable;
            SetText(label, text);
            AddBinding(button, visible && interactable ? action : null);
        }

        private void AddBinding(Button button, UnityAction action)
        {
            if (button == null || action == null)
            {
                return;
            }

            button.onClick.AddListener(action);
            _buttonBindings.Add(new ButtonBinding(button, action));
        }

        private void ResetBindings()
        {
            for (var i = 0; i < _buttonBindings.Count; i++)
            {
                var binding = _buttonBindings[i];
                if (binding.Button != null)
                {
                    binding.Button.onClick.RemoveListener(binding.Action);
                }
            }

            _buttonBindings.Clear();
        }

        private static void SetText(TMP_Text target, string value)
        {
            if (target != null)
            {
                target.text = value ?? string.Empty;
            }
        }

        private static void SetActive(GameObject target, bool active)
        {
            if (target != null)
            {
                target.SetActive(active);
            }
        }

        private static string FormatPrice(long price) => price.ToString("N0");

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
