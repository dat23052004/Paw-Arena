using System;
using System.Collections.Generic;
using PawArena.Core.Match;

namespace PawArena.Core.Profiles
{
    /// <summary>Local season standings, stored in the same snapshot as inventory and the wallet.</summary>
    [Serializable]
    public sealed class RankSeason
    {
        public const int BotCount = 7;
        public const int WinPoints = 25;
        public const int LossPoints = 10;
        public const int MaxMilestone = 17;
        public static readonly string[] Names = { "Bronze", "Silver", "Gold", "Platinum", "Diamond", "Champion" };

        public int Points;
        public int Peak;
        public int Wins;
        public int Played;
        public int Claimed;
        public string Ability = "ability_dash";
        public string LastMatch;
        public int[] Bots = new int[BotCount];
        public List<string> Friends = new();
        public int Tier => Math.Min(5, Points / 300);
        public string Rank => Title(Points);

        public static string Title(int points)
        {
            if (points >= 1500) return Names[5];
            int step = points / 100 % 3;
            return Names[points / 300] + (step == 0 ? " III" : step == 1 ? " II" : " I");
        }

        public static string BotId(int number) => $"bot-auto-{number:00}";

        public static bool IsBot(string id)
        {
            for (int i = 1; i <= BotCount; ++i)
                if (id == BotId(i)) return true;
            return false;
        }

        public void Normalize()
        {
            Points = Math.Max(0, Points);
            Peak = Math.Max(Peak, Points);
            Friends ??= new List<string>();
            Friends.RemoveAll(id => !IsBot(id));
            Array.Resize(ref Bots, BotCount);
        }

        public RankSeason Copy()
        {
            var copy = (RankSeason)MemberwiseClone();
            copy.Bots = (int[])Bots.Clone();
            copy.Friends = new List<string>(Friends);
            return copy;
        }

        public bool Record(MatchResult result, MatchAssignment assignment)
        {
            if (assignment == null || result.MatchId != assignment.MatchId || LastMatch == result.MatchId) return false;
            LastMatch = result.MatchId;
            Played++;
            if (result.IsDraw) return true;
            foreach (var p in assignment.Participants)
            {
                int delta = result.IsWinner(p.PlayerId) ? WinPoints : -LossPoints;
                if (!p.IsBot)
                {
                    if (delta > 0) Wins++;
                    Points = Math.Max(0, Points + delta);
                    Peak = Math.Max(Peak, Points);
                }
                else
                {
                    for (int i = 0; i < Bots.Length; ++i)
                        if (p.PlayerId == BotId(i + 1)) Bots[i] = Math.Max(0, Bots[i] + delta);
                }
            }
            return true;
        }

        public bool HasClaimed(int step) => (Claimed & (1 << step)) != 0;
        public bool CanClaim(int step) => step >= 1 && step <= MaxMilestone && Peak >= step * 100 && !HasClaimed(step);
    }
}
