using System;
using System.Collections.Generic;
using PawArena.Core.Economy;
using PawArena.Core.Inventory;
using PawArena.Core.Time;

namespace PawArena.Core.Profiles
{
    /// <summary>Five consecutive claims. Missed days pause the sequence, reset is midnight UTC.</summary>
    public sealed class DailyRewards
    {
        private readonly IProfileService _profile;
        private readonly IItemCatalog _catalog;
        private readonly IClock _clock;
        private bool _granting;
        private long Today => _clock.UtcNow.ToUnixTimeSeconds() / 86400;
        public long LastClaimDay { get; private set; }
        public int Claimed { get; private set; }
        public bool Ready => Today > LastClaimDay;
        public int Completed => Ready && Claimed == 5 ? 0 : Claimed;
        public TimeSpan Remaining => DateTimeOffset.FromUnixTimeSeconds((LastClaimDay + 1) * 86400) - _clock.UtcNow;

        internal DailyRewards(IProfileService profile, IItemCatalog catalog, IClock clock, PlayerProfileSnapshot snapshot)
        {
            _profile = profile;
            _catalog = catalog;
            _clock = clock;
            LastClaimDay = snapshot.DailyRewardDay;
            Claimed = Math.Max(0, Math.Min(5, snapshot.DailyRewardCount));
        }

        public bool TryClaim(int index, out string summary)
        {
            summary = string.Empty;
            if (!Ready || _granting || index != Completed) { return false; }
            var day = Today;
            _granting = true;
            try
            {
                int coins = index == 0 ? 700 : index == 2 ? 3000 : 0;
                var rewards = new List<string>();
                if (coins == 0)
                {
                    // The daily eggs open immediately. Prefer new items, including items only previewed in Editor.
                    var pool = new List<ItemDescriptor>();
                    var category = index == 3 ? ItemCategory.Emote : ItemCategory.Fur;
                    foreach (var item in _catalog.Items)
                    {
                        if (item.Category != category || _profile.Inventory.IsPermanentlyOwned(item.ItemId)) { continue; }
                        if (item.UnlockType != UnlockType.Egg && !(index == 4 && item.UnlockType == UnlockType.Grant)) { continue; }
                        if (index == 1 && item.Rarity != ItemRarity.Epic) { continue; }
                        if (index == 4 && item.Rarity != ItemRarity.Legendary) { continue; }
                        pool.Add(item);
                    }

                    var random = new Random();
                    var rolls = index == 4 ? 3 : index == 3 ? 2 : 1;
                    for (var i = 0; i < rolls; i++)
                    {
                        if (pool.Count == 0)
                        {
                            coins += index == 4 ? 1500 : 750;
                            continue;
                        }
                        var pick = random.Next(pool.Count);
                        var item = pool[pick];
                        pool.RemoveAt(pick);
                        if (_profile.Inventory.TryGrant(item.ItemId) == InventoryOperationResult.Success)
                        {
                            rewards.Add(item.DisplayName);
                        }
                    }
                }

                if (coins > 0)
                {
                    var result = _profile.Wallet.TryApply("daily:" + day, CurrencyType.Coins, coins,
                        "daily-rewards", "day-" + (index + 1), out _);
                    if (result != WalletTransactionResult.Success) { return false; }
                    rewards.Add(coins.ToString("N0") + " coins");
                }
                LastClaimDay = day;
                Claimed = index + 1;
                summary = string.Join("  +  ", rewards);
                _profile.Save();
                return true;
            }
            finally { _granting = false; }
        }
    }
}
