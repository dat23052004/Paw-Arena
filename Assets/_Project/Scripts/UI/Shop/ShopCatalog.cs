using System;
using System.Collections.Generic;
using PawArena.Core.Economy;
using PawArena.Core.Inventory;
using UnityEngine;

namespace PawArena.UI.Shop
{
    /// <summary>Stores presentation and pricing data consumed by the main Shop screen.</summary>
    [CreateAssetMenu(fileName = "ShopCatalog", menuName = "Paw Arena/UI/Shop Catalog")]
    public sealed class ShopCatalog : ScriptableObject
    {
        private const int AuthoredRewardSlotCount = 4;

        [SerializeField] private List<EggOffer> _eggs = new();
        [SerializeField] private List<BundleOffer> _bundles = new();
        [SerializeField] private List<CoinPackOffer> _coinPacks = new();

        [Header("Card Prefabs")]
        [Tooltip("Prefab used by standard egg offers.")]
        [SerializeField] private ShopOfferCardView _eggStandardPrefab = null;
        [Tooltip("Prefab used by limited-time egg offers.")]
        [SerializeField] private ShopOfferCardView _eggLimitedPrefab = null;
        [SerializeField] private ShopOfferCardView _bundlePrefab = null;
        [SerializeField] private ShopOfferCardView _specialPackPrefab = null;
        [SerializeField] private ShopOfferCardView _coinPackPrefab = null;

        /// <summary>Gets egg offers in display order.</summary>
        public IReadOnlyList<EggOffer> Eggs => _eggs;

        /// <summary>Gets bundle offers in display order.</summary>
        public IReadOnlyList<BundleOffer> Bundles => _bundles;

        /// <summary>Gets coin packs in display order.</summary>
        public IReadOnlyList<CoinPackOffer> CoinPacks => _coinPacks;

        public ShopOfferCardView EggStandardPrefab => _eggStandardPrefab;
        public ShopOfferCardView EggLimitedPrefab => _eggLimitedPrefab;
        public ShopOfferCardView BundlePrefab => _bundlePrefab;
        public ShopOfferCardView SpecialPackPrefab => _specialPackPrefab;
        public ShopOfferCardView CoinPackPrefab => _coinPackPrefab;

        private void OnValidate()
        {
            for (var i = 0; i < _eggs.Count; i++)
            {
                var offer = _eggs[i];
                if (offer == null)
                {
                    continue;
                }

                if (offer.Rewards.Count != AuthoredRewardSlotCount)
                {
                    Debug.LogError(
                        $"Egg offer '{offer.Id}' must define exactly {AuthoredRewardSlotCount} rewards.",
                        this);
                }

                for (var rewardIndex = 0; rewardIndex < offer.Rewards.Count; rewardIndex++)
                {
                    var reward = offer.Rewards[rewardIndex];
                    if (reward != null && reward.Category != offer.RewardCategory)
                    {
                        Debug.LogError(
                            $"Egg offer '{offer.Id}' only accepts {offer.RewardCategory} rewards, " +
                            $"but reward {rewardIndex + 1} ('{reward.Title}') is {reward.Category}.",
                            this);
                    }
                }
            }

            for (var i = 0; i < _bundles.Count; i++)
            {
                var offer = _bundles[i];
                if (offer != null && !offer.SpecialPack && offer.Rewards.Count != 3)
                {
                    Debug.LogError(
                        $"Bundle offer '{offer.Id}' must define exactly three rewards.",
                        this);
                }
            }
        }

        /// <summary>Describes one reward preview shown inside an offer card.</summary>
        [Serializable]
        public sealed class RewardDefinition
        {
            [SerializeField] private string _title = string.Empty;
            [SerializeField] private string _subtitle = string.Empty;
            [SerializeField] private Sprite _icon = null;
            [SerializeField] private Sprite[] _previewIcons;
            [SerializeField] private ItemCategory _category = ItemCategory.Fur;
            [SerializeField] private ItemRarity _rarity = ItemRarity.Common;
            [Tooltip("Optional card background authored for this rarity. The view never recolors it.")]
            [SerializeField] private Sprite _rarityBackground = null;
            [SerializeField, Range(0f, 100f)] private float _chancePercent;
            [SerializeField] private bool _locked;

            public string Title => _title;
            public string Subtitle => _subtitle;
            public Sprite Icon => _icon;
            public Sprite[] PreviewIcons => _previewIcons;
            public ItemCategory Category => _category;
            public ItemRarity Rarity => _rarity;
            public Sprite RarityBackground => _rarityBackground;
            public float ChancePercent => _chancePercent;
            public bool Locked => _locked;
        }

        /// <summary>Describes an egg and its supported purchase packs.</summary>
        [Serializable]
        public sealed class EggOffer
        {
            [SerializeField] private string _id = string.Empty;
            [SerializeField] private string _title = string.Empty;
            [SerializeField] private string _subtitle = string.Empty;
            [SerializeField] private Sprite _artwork = null;
            [SerializeField] private ItemCategory _rewardCategory = ItemCategory.Fur;
            [SerializeField] private bool _limitedTime;
            [Tooltip("ISO-8601 UTC timestamp. Leave empty when the offer has no countdown.")]
            [SerializeField] private string _endsAtUtc = string.Empty;
            [SerializeField] private CurrencyType _hatchCurrency = CurrencyType.Coins;
            [SerializeField, Min(0)] private long _hatchPrice;
            [SerializeField] private CurrencyType _packCurrency = CurrencyType.Premium;
            [SerializeField, Min(0)] private long _buyOnePrice;
            [SerializeField, Min(0)] private long _buyThreePrice;
            [SerializeField, Min(0)] private long _buyThreeOriginalPrice;
            [SerializeField, Range(0, 100)] private int _buyThreeDiscountPercent;
            [SerializeField, Min(0)] private long _buyTenPrice;
            [SerializeField, Min(0)] private long _buyTenOriginalPrice;
            [SerializeField, Range(0, 100)] private int _buyTenDiscountPercent;
            [SerializeField] private bool _showTiers;
            [SerializeField] private List<RewardDefinition> _rewards = new();

            public string Id => _id;
            public string Title => _title;
            public string Subtitle => _subtitle;
            public Sprite Artwork => _artwork;
            public ItemCategory RewardCategory => _rewardCategory;
            public bool LimitedTime => _limitedTime;
            public string EndsAtUtc => _endsAtUtc;
            public CurrencyType HatchCurrency => _hatchCurrency;
            public long HatchPrice => _hatchPrice;
            public CurrencyType PackCurrency => _packCurrency;
            public long BuyOnePrice => _buyOnePrice;
            public long BuyThreePrice => _buyThreePrice;
            public long BuyThreeOriginalPrice => _buyThreeOriginalPrice;
            public int BuyThreeDiscountPercent => _buyThreeDiscountPercent;
            public long BuyTenPrice => _buyTenPrice;
            public long BuyTenOriginalPrice => _buyTenOriginalPrice;
            public int BuyTenDiscountPercent => _buyTenDiscountPercent;
            public bool ShowTiers => _showTiers;
            public IReadOnlyList<RewardDefinition> Rewards => _rewards;
        }

        /// <summary>Describes a standard or special bundle.</summary>
        [Serializable]
        public sealed class BundleOffer
        {
            [SerializeField] private string _id = string.Empty;
            [SerializeField] private string _title = string.Empty;
            [SerializeField] private string _subtitle = string.Empty;
            [SerializeField] private Sprite _artwork = null;
            [SerializeField] private bool _soldOut;
            [SerializeField] private bool _specialPack;
            [Tooltip("ISO-8601 UTC timestamp. Leave empty when the offer has no countdown.")]
            [SerializeField] private string _endsAtUtc = string.Empty;
            [SerializeField] private CurrencyType _currency = CurrencyType.Premium;
            [SerializeField, Min(0)] private long _originalPrice;
            [SerializeField, Min(0)] private long _price;
            [SerializeField, Range(0, 100)] private int _discountPercent;
            [SerializeField] private List<RewardDefinition> _rewards = new();

            public string Id => _id;
            public string Title => _title;
            public string Subtitle => _subtitle;
            public Sprite Artwork => _artwork;
            public bool SoldOut => _soldOut;
            public bool SpecialPack => _specialPack;
            public string EndsAtUtc => _endsAtUtc;
            public CurrencyType Currency => _currency;
            public long OriginalPrice => _originalPrice;
            public long Price => _price;
            public int DiscountPercent => _discountPercent;
            public IReadOnlyList<RewardDefinition> Rewards => _rewards;
        }

        /// <summary>Describes a premium-currency coin pack.</summary>
        [Serializable]
        public sealed class CoinPackOffer
        {
            [SerializeField] private string _id = string.Empty;
            [SerializeField] private string _title = string.Empty;
            [SerializeField] private Sprite _artwork = null;
            [SerializeField, Min(0)] private long _coinAmount;
            [SerializeField, Min(0)] private long _premiumPrice;
            [SerializeField, Range(0, 100)] private int _bonusPercent;

            public string Id => _id;
            public string Title => _title;
            public Sprite Artwork => _artwork;
            public long CoinAmount => _coinAmount;
            public long PremiumPrice => _premiumPrice;
            public int BonusPercent => _bonusPercent;
        }
    }
}
