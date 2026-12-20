using System;
using PawArena.Core.Eggs;
using PawArena.Core.Economy;
using PawArena.Core.Inventory;
using PawArena.Core.Settings;

namespace PawArena.Core.Profiles
{
    /// <summary>
    /// Versioned serializable aggregate for local offline profile persistence.
    /// </summary>
    [Serializable]
    public sealed class PlayerProfileSnapshot
    {
        public int Version = 3;
        public string PlayerId;
        public long CreatedAtUnixTimestamp;
        public long DailyRewardDay;
        public int DailyRewardCount;
        public RankSeason Season = new();
        public KrampusProgress Krampus = new();
        public PlayerStatsData Stats = new();
        public WalletSnapshot Wallet = new();
        public InventorySnapshot Inventory = new();
        public EggProgressSnapshot EggProgress = new();
        public WheelTicketSnapshot WheelTickets = new();
        public PlayerSettingsData Settings = new();
    }
}
