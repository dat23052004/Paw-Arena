using PawArena.Core.Match;

namespace PawArena.Core.Events
{
    /// <summary>
    /// Announces a resolved match result to progression and presentation systems.
    /// </summary>
    public readonly struct MatchEndedEvent
    {
        private readonly MatchResult _result;
        /// <summary>
        /// Creates a resolved match message.
        /// </summary>
        public MatchEndedEvent(string matchId, string winnerId)
            : this(new MatchResult(matchId ?? string.Empty, winnerId ?? string.Empty,
                string.IsNullOrEmpty(winnerId) ? MatchWinReason.Draw : MatchWinReason.LastStanding))
        {
        }

        /// <summary>Preserves the full team result for progression subscribers.</summary>
        public MatchEndedEvent(MatchResult result)
        {
            _result = result;
        }

        public string MatchId => _result.MatchId;
        public string WinnerId => _result.WinnerId;

        /// <summary>True for every member of the winning team, or the individual Solo winner.</summary>
        public bool IsWinner(string playerId) => _result.IsWinner(playerId);
    }
}
