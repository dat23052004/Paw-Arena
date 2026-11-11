using System;

namespace PawArena.Core.Match
{
    /// <summary>Provides shared validation rules for server-owned match modes.</summary>
    public static class MatchModeRules
    {
        /// <summary>Gets a fixed team size. For Teams, use the overload taking participantCount.</summary>
        public static int GetTeamSize(MatchMode mode)
        {
            return mode switch
            {
                MatchMode.Solos => 1,
                MatchMode.Duos => 2,
                MatchMode.Squads => 4,
                _ => throw new ArgumentOutOfRangeException(nameof(mode))
            };
        }

        /// <summary>Returns whether a participant snapshot can form complete teams.</summary>
        public static bool SupportsParticipantCount(MatchMode mode, int participantCount)
        {
            if (mode == MatchMode.Teams)
            {
                return participantCount >= 2 && participantCount % 2 == 0;
            }
            if (mode == MatchMode.Duos && participantCount < 4)
            {
                return false;
            }
            return participantCount > 0 && participantCount % GetTeamSize(mode) == 0;
        }

        /// <summary>Teams splits the locked participant snapshot into two equal opposing sides.</summary>
        public static int GetTeamSize(MatchMode mode, int participantCount)
        {
            if (!SupportsParticipantCount(mode, participantCount))
            {
                throw new ArgumentOutOfRangeException(nameof(participantCount));
            }
            return mode == MatchMode.Teams ? participantCount / 2 : GetTeamSize(mode);
        }
    }
}
