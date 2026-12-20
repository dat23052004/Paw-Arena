using System;
using PawArena.Core.Eggs;
using PawArena.Core.Economy;
using PawArena.Core.Inventory;
using PawArena.Core.Settings;
using PawArena.Core.Time;

namespace PawArena.Core.Profiles
{
    /// <summary>
    /// Composes wallet, inventory, settings and stats for one offline profile.
    /// </summary>
    public sealed class ProfileService : IProfileService
    {
        private readonly IProfileStore _store;
        private readonly IItemCatalog _catalog;
        private readonly IClock _clock;
        private readonly long _createdAtUnixTimestamp;
        private PlayerStatsData _stats;
        public RankSeason Season { get; }
        public KrampusEvent Krampus { get; }
        public DailyRewards DailyRewards { get; }

        /// <summary>
        /// Loads an existing profile or creates a new local profile.
        /// </summary>
        public ProfileService(
            string playerId,
            IProfileStore store,
            IItemCatalog catalog,
            IClock clock)
        {
            if (string.IsNullOrWhiteSpace(playerId))
            {
                throw new ArgumentException("Player ID is required.", nameof(playerId));
            }

            PlayerId = playerId;
            _store = store ?? throw new ArgumentNullException(nameof(store));
            _catalog = catalog ?? throw new ArgumentNullException(nameof(catalog));
            _clock = clock ?? throw new ArgumentNullException(nameof(clock));

            var hasSnapshot = _store.TryLoad(playerId, out var snapshot) && snapshot != null;
            if (!hasSnapshot)
            {
                snapshot = CreateDefaultSnapshot(playerId);
            }

            snapshot = PlayerProfileMigrator.Migrate(snapshot);
            Season = snapshot.Season ?? new RankSeason();
            Season.Normalize();
            Krampus = new KrampusEvent(this, _catalog, _clock, snapshot.Krampus);
            DailyRewards = new DailyRewards(this, catalog, clock, snapshot);

            _createdAtUnixTimestamp = snapshot.CreatedAtUnixTimestamp > 0L
                ? snapshot.CreatedAtUnixTimestamp
                : _clock.UtcNow.ToUnixTimeSeconds();

            _stats = snapshot.Stats?.Clone() ?? new PlayerStatsData();
            _stats.Normalize();
            Wallet = new WalletService(_clock, snapshot.Wallet);
            Inventory = new InventoryService(_catalog, snapshot.Inventory);
            Purchases = new InventoryPurchaseService(_catalog, Inventory, Wallet);
            EggProgress = new EggProgressService(snapshot.EggProgress);
            WheelTickets = new WheelTicketService(snapshot.WheelTickets);
            Settings = new SettingsService(snapshot.Settings);
            GrantDefaultItems();
            var slot = new EquipmentSlotId(EquipmentSlotType.Ability, 0);
            if (!Inventory.TryGetEquipped(slot, out _) && Inventory.IsOwned("ability_dash"))
            { Inventory.TryEquip("ability_dash", slot); }
        }

        /// <inheritdoc />
        public event Action<PlayerStatsData> StatsChanged;

        /// <inheritdoc />
        public event Action Saved;

        /// <inheritdoc />
        public string PlayerId { get; }

        /// <inheritdoc />
        public IWalletService Wallet { get; }

        /// <inheritdoc />
        public IInventoryService Inventory { get; }

        /// <inheritdoc />
        public IInventoryPurchaseService Purchases { get; }

        /// <inheritdoc />
        public IEggProgressService EggProgress { get; }

        /// <inheritdoc />
        public IWheelTicketService WheelTickets { get; }

        /// <inheritdoc />
        public ISettingsService Settings { get; }

        /// <inheritdoc />
        public PlayerStatsData Stats => _stats.Clone();

        /// <inheritdoc />
        public void RecordMatchResult(bool won, int knockouts)
        {
            if (knockouts < 0)
            {
                throw new ArgumentOutOfRangeException(nameof(knockouts));
            }

            _stats.Knockouts += knockouts;
            Krampus.Record(knockouts);
            if (won)
            {
                _stats.Wins++;
                _stats.CurrentWinStreak++;
                _stats.BestWinStreak = Math.Max(
                    _stats.BestWinStreak,
                    _stats.CurrentWinStreak);
            }
            else
            {
                _stats.CurrentWinStreak = 0;
            }

            StatsChanged?.Invoke(Stats);
        }

        /// <inheritdoc />
        public void Save()
        {
            _store.Save(CaptureSnapshot());
            Saved?.Invoke();
        }

        /// <inheritdoc />
        public PlayerProfileSnapshot CaptureSnapshot()
        {
            return new PlayerProfileSnapshot
            {
                Version = PlayerProfileMigrator.CurrentVersion,
                PlayerId = PlayerId,
                CreatedAtUnixTimestamp = _createdAtUnixTimestamp,
                DailyRewardDay = DailyRewards.LastClaimDay,
                DailyRewardCount = DailyRewards.Claimed,
                Season = Season.Copy(),
                Krampus = Krampus.State.Copy(),
                Stats = Stats,
                Wallet = Wallet.CaptureSnapshot(),
                Inventory = Inventory.CaptureSnapshot(),
                EggProgress = EggProgress.CaptureSnapshot(),
                WheelTickets = WheelTickets.CaptureSnapshot(),
                Settings = Settings.Current
            };
        }

        private PlayerProfileSnapshot CreateDefaultSnapshot(string playerId)
        {
            return new PlayerProfileSnapshot
            {
                Version = PlayerProfileMigrator.CurrentVersion,
                PlayerId = playerId,
                CreatedAtUnixTimestamp = _clock.UtcNow.ToUnixTimeSeconds()
            };
        }

        private void GrantDefaultItems()
        {
            var items = _catalog.Items;
            for (var i = 0; i < items.Count; i++)
            {
                var item = items[i];
                if (item.UnlockType == UnlockType.Default && !Inventory.IsOwned(item.ItemId))
                {
                    Inventory.TryGrant(item.ItemId);
                }
            }
        }
    }
}
