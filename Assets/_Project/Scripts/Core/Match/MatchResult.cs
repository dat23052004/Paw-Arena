using System;
using System.Collections.Generic;

namespace PawArena.Core.Match
{
    /// <summary>Immutable result emitted once after an authoritative round resolves.</summary>
    public readonly struct MatchResult
    {
        private readonly string[] _winningTeamMembers;
        private readonly string[] _objectiveWinners;

        /// <summary>Creates a resolved match result.</summary>
        public MatchResult(string matchId, string winnerId, MatchWinReason winReason)
        {
            MatchId = matchId ?? throw new ArgumentNullException(nameof(matchId));
            WinnerId = winnerId ?? throw new ArgumentNullException(nameof(winnerId));
            WinReason = winReason;
            WinningTeamIndex = MatchParticipant.NoTeam;
            _winningTeamMembers = null;
            _objectiveWinners = null;
        }

        private MatchResult(string matchId, string[] winners)
            : this(matchId, winners.Length == 0 ? string.Empty : winners[0],
                winners.Length == 0 ? MatchWinReason.Draw : MatchWinReason.ObjectiveCompleted)
        { _objectiveWinners = winners; }

        /// <summary>Snapshots independent objective winners; an empty set is a draw.</summary>
        public static MatchResult CreateObjectiveVictory(string matchId, IReadOnlyList<string> winners)
        {
            if (winners == null) { throw new ArgumentNullException(nameof(winners)); }
            var copy = new string[winners.Count];
            for (var i = 0; i < copy.Length; i++) { copy[i] = winners[i]; }
            return new MatchResult(matchId, copy);
        }

        /// <summary>Independent winners of a map objective, not a team.</summary>
        public IReadOnlyList<string> ObjectiveWinners => _objectiveWinners ?? Array.Empty<string>();

        private MatchResult(string matchId, string winnerId, int teamIndex, string[] teamMembers)
            : this(matchId, winnerId, MatchWinReason.LastTeamStanding)
        {
            WinningTeamIndex = teamIndex;
            _winningTeamMembers = teamMembers;
        }

        /// <summary>Snapshots every member of the winning team, including members eliminated earlier.</summary>
        public static MatchResult CreateTeamVictory(string matchId, string survivorId, int teamIndex,
            IReadOnlyList<MatchParticipant> participants)
        {
            if (teamIndex < 0) { throw new ArgumentOutOfRangeException(nameof(teamIndex)); }
            if (participants == null) { throw new ArgumentNullException(nameof(participants)); }
            var count = 0;
            var hasRepresentative = false;
            for (var i = 0; i < participants.Count; i++)
            {
                if (participants[i].TeamIndex != teamIndex) { continue; }
                count++;
                hasRepresentative |= string.Equals(participants[i].PlayerId, survivorId, StringComparison.Ordinal);
            }
            if (!hasRepresentative)
            {
                throw new ArgumentException("The surviving representative must belong to the winning team.", nameof(survivorId));
            }
            var members = new string[count];
            var next = 0;
            for (var i = 0; i < participants.Count; i++)
            {
                if (participants[i].TeamIndex == teamIndex) { members[next++] = participants[i].PlayerId; }
            }
            return new MatchResult(matchId, survivorId, teamIndex, members);
        }

        /// <summary>Gets the match identifier.</summary>
        public string MatchId { get; }

        /// <summary>Solo winner, or a surviving team representative for spectator targeting.</summary>
        public string WinnerId { get; }

        /// <summary>Winning team index, or NoTeam for solo results and draws.</summary>
        public int WinningTeamIndex { get; }

        /// <summary>Whether victory belongs to a team rather than a single participant.</summary>
        public bool HasWinningTeam => HasWinner && _winningTeamMembers != null;

        /// <summary>Checks victory membership without confusing a team representative with its only winner.</summary>
        public bool IsWinner(string playerId)
        {
            if (!HasWinner || string.IsNullOrEmpty(playerId)) { return false; }
            if (_objectiveWinners != null)
            {
                for (var i = 0; i < _objectiveWinners.Length; i++)
                { if (string.Equals(_objectiveWinners[i], playerId, StringComparison.Ordinal)) { return true; } }
                return false;
            }
            if (_winningTeamMembers == null) { return string.Equals(WinnerId, playerId, StringComparison.Ordinal); }
            for (var i = 0; i < _winningTeamMembers.Length; i++)
            {
                if (string.Equals(_winningTeamMembers[i], playerId, StringComparison.Ordinal)) { return true; }
            }
            return false;
        }

        /// <summary>Gets how the authoritative match was resolved.</summary>
        public MatchWinReason WinReason { get; }

        /// <summary>Gets whether the server resolved the match without a winner.</summary>
        public bool IsDraw => WinReason == MatchWinReason.Draw;

        /// <summary>Gets whether this result contains an authoritative winner.</summary>
        public bool HasWinner => !IsDraw && !string.IsNullOrEmpty(WinnerId);
    }
}
