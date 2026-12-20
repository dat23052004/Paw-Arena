using System;
using System.Collections.Generic;
using PawArena.Core.Economy;
using PawArena.Core.Eggs;
using PawArena.Core.Inventory;

namespace PawArena.Core.Profiles
{
    [Serializable]
    public sealed class KrampusProgress
    {
        public int Spins = 3;
        public int Knockouts, Pity, Total;
        public bool Fur, Fast;
        public string LastReward;
        public KrampusProgress Copy() => (KrampusProgress)MemberwiseClone();
    }

    // Seasonal tickets and pity belong to the profile, independently of the pass wheel.
    public sealed class KrampusEvent
    {
        public const int Limit = 150;
        public const string Hook = "ability_candy_hook", Fur = "fur_krampaws";
        public static readonly DateTimeOffset Opens = new(2026,12,18,0,0,0,TimeSpan.Zero);
        public static readonly DateTimeOffset Ends = new(2026,12,27,16,0,0,TimeSpan.Zero);
        public static readonly IReadOnlyList<string> Names = Array.AsReadOnly(new[]{
            "10 Coins","20 Coins","Naughty or Nice Egg","40 Coins","Naughty or Nice ×3","Naughty Basket"
        });
        // Weights in thousandths of a percent. Index six is the chosen jackpot.
        private static readonly int[] Weights = {49783,15366,14140,15366,4260,1000,85};
        private readonly ProfileService _profile;
        private readonly IItemCatalog _catalog;
        private readonly Time.IClock _clock;
        private readonly Random _rng = new();
        private bool _busy;
        public KrampusProgress State { get; }
        public bool Active => _clock.UtcNow >= Opens && _clock.UtcNow < Ends;
        public TimeSpan Remaining => Active ? Ends - _clock.UtcNow : TimeSpan.Zero;
        public string Target => State.Fur ? "Krampaws" : "Candy Cane Hook";
        public static string Chance(int index) => (Weights[index]/1000m).ToString("0.###",System.Globalization.CultureInfo.InvariantCulture)+"%";

        internal KrampusEvent(ProfileService profile, IItemCatalog catalog, Time.IClock clock, KrampusProgress saved)
        {
            _profile=profile;
            _catalog=catalog;
            _clock=clock;
            State=saved?.Copy() ?? new KrampusProgress();
        }

        internal void Record(int knockouts)
        {
            if (!Active) return;
            State.Knockouts+=knockouts;
            State.Spins+=State.Knockouts/2;
            State.Knockouts%=2;
        }

        public void Select(bool fur)
        {
            if (!Active || _busy || State.Fur==fur) return;
            State.Fur=fur;
            _profile.Save();
        }

        public static int Price(int quantity) => quantity==1 ? 39 : quantity==10 ? 299 : 0;

        public bool Purchase(int quantity)
        {
            int price=Price(quantity);
            if (!Active || _busy || price<=0) return false;
            _busy=true;
            try
            {
                if (_profile.Wallet.TryApply("krampus:"+Guid.NewGuid().ToString("N"),CurrencyType.Premium,-price,
                    "krampus-spins",quantity.ToString(),out _)!=WalletTransactionResult.Success) return false;
                State.Spins+=quantity;
                _profile.Save();
                return true;
            }
            finally { _busy=false; }
        }

        private int Roll()
        {
            if (State.Pity>=Limit-1) return 6;
            // The tenth roll only draws from eggs, basket and jackpot.
            bool bonus=(State.Total+1)%10==0;
            int draw=_rng.Next(bonus ? Weights[2]+Weights[4]+Weights[5]+Weights[6] : 100000);
            for (int i=0;i<Weights.Length;i++)
            {
                if (bonus && (i==0 || i==1 || i==3)) continue;
                draw-=Weights[i];
                if (draw<0) return i;
            }
            return 6;
        }

        private string Hatch(EggTierDescriptor egg)
        {
            int draw=_rng.Next(10000);
            foreach (var pool in egg.RarityPools)
            {
                draw-=pool.ChanceBasisPoints;
                if (draw<0) return pool.ItemIds[_rng.Next(pool.ItemIds.Count)];
            }
            throw new InvalidOperationException("Invalid Krampus egg pool.");
        }

        public bool Spin(IEggCatalog eggs, out int index)
        {
            index=-1;
            if (!Active || _busy || State.Spins<=0 || eggs==null ||
                !eggs.TryGet("naughty-or-nice-egg",out var egg)) return false;
            _busy=true;
            try
            {
                index=Roll();
                int coins=index switch { 0=>10, 1=>20, 3=>40, _=>0 };
                int hatches=index switch { 2=>1, 4=>3, 5=>5, _=>0 };
                var drops=new List<string>();
                if (index==6) drops.Add(State.Fur ? Fur : Hook);
                for(int i=0;i<hatches;i++) drops.Add(Hatch(egg.Tiers[0]));
                var grants=new HashSet<string>();
                var labels=new List<string>();
                foreach(var item in drops)
                {
                    if (!_catalog.TryGet(item,out var def)) return false;
                    if (_profile.Inventory.IsPermanentlyOwned(item) || !grants.Add(item))
                        coins+=index==6 ? 1500 : 200;
                    else labels.Add(def.DisplayName);
                }
                if (coins>0)
                {
                    if (_profile.Wallet.TryApply("krampus:2026:"+State.Total,CurrencyType.Coins,coins,
                        "krampus-drop",index.ToString(),out _)!=WalletTransactionResult.Success) return false;
                    labels.Add(coins+" Coins");
                }
                foreach(var item in grants) _profile.Inventory.TryGrant(item);
                State.Spins--;
                State.Total++;
                State.Pity=index==6 ? 0 : State.Pity+1;
                State.LastReward=string.Join("  +  ",labels);
                _profile.Save();
                return true;
            }
            finally { _busy=false; }
        }
    }
}
