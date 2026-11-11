using System;
using System.Collections.Generic;

namespace PawArena.Core.Match
{
    /// <summary>
    /// Contains the server-side matchmaking limits for one arena map.
    /// </summary>
    public readonly struct ArenaMapRule
    {
        private static readonly MatchMode[] DefaultModes = { MatchMode.Solos };
        private readonly MatchMode[] _supportedModes;

        /// <summary>
        /// Creates a validated map rule.
        /// </summary>
        public ArenaMapRule(
            string mapId,
            int minimumPlayers,
            int maximumPlayers,
            int spawnPointCount,
            IReadOnlyList<MatchMode> supportedModes = null,
            double roundDurationSeconds = 0,
            int minimumDuoTeams = 2,
            bool endOnlyOnElimination = false,
            int objectiveWinnerLimit = 0)
        {
            if (string.IsNullOrWhiteSpace(mapId))
            {
                throw new ArgumentException("Map id cannot be empty.", nameof(mapId));
            }

            if (minimumPlayers < 1)
            {
                throw new ArgumentOutOfRangeException(nameof(minimumPlayers));
            }

            if (maximumPlayers < minimumPlayers)
            {
                throw new ArgumentOutOfRangeException(nameof(maximumPlayers));
            }

            if (spawnPointCount < maximumPlayers)
            {
                throw new ArgumentOutOfRangeException(
                    nameof(spawnPointCount),
                    "A map must have at least one spawn point for every supported player.");
            }

            if (double.IsNaN(roundDurationSeconds) || double.IsInfinity(roundDurationSeconds) || roundDurationSeconds < 0)
            {
                throw new ArgumentOutOfRangeException(nameof(roundDurationSeconds));
            }
            if (minimumDuoTeams < 2) { throw new ArgumentOutOfRangeException(nameof(minimumDuoTeams)); }
            MinimumDuoTeams = minimumDuoTeams;
            EndOnlyOnElimination = endOnlyOnElimination;
            if (objectiveWinnerLimit < 0 || objectiveWinnerLimit > maximumPlayers)
            { throw new ArgumentOutOfRangeException(nameof(objectiveWinnerLimit)); }
            ObjectiveWinnerLimit = objectiveWinnerLimit;
            RoundDurationSeconds = roundDurationSeconds;
            MapId = mapId.Trim();
            MinimumPlayers = minimumPlayers;
            MaximumPlayers = maximumPlayers;
            SpawnPointCount = spawnPointCount;
            var sourceModes = supportedModes == null || supportedModes.Count == 0
                ? DefaultModes
                : supportedModes;
            _supportedModes = new MatchMode[sourceModes.Count];
            for (var index = 0; index < sourceModes.Count; index++)
            {
                var mode = sourceModes[index];
                if (!Enum.IsDefined(typeof(MatchMode), mode))
                {
                    throw new ArgumentOutOfRangeException(nameof(supportedModes));
                }

                _supportedModes[index] = mode;
            }
        }

        /// <summary>Gets the stable map identifier.</summary>
        public string MapId { get; }

        /// <summary>Gets the minimum participant count required by the map.</summary>
        public int MinimumPlayers { get; }

        /// <summary>Gets the maximum participant count supported by the map.</summary>
        public int MaximumPlayers { get; }

        /// <summary>Gets the number of authored spawn points on the map.</summary>
        public int SpawnPointCount { get; }

        /// <summary>Per-map hard deadline; zero preserves the host's legacy default.</summary>
        public double RoundDurationSeconds { get; }
        /// <summary>Disables the hard deadline for last-survivor maps.</summary>
        public bool EndOnlyOnElimination { get; }
        /// <summary>Nonzero disables survival victory and lets the host submit objective winners.</summary>
        public int ObjectiveWinnerLimit { get; }

        /// <summary>Minimum number of complete pairs for this map's Duo mode.</summary>
        public int MinimumDuoTeams { get; }

        /// <summary>Applies map limits as well as the mode's team-size constraints.</summary>
        public bool SupportsParticipantCount(MatchMode mode, int count)
        {
            if (count < MinimumPlayers || count > MaximumPlayers ||
                !MatchModeRules.SupportsParticipantCount(mode, count) ||
                (mode == MatchMode.Duos && count / 2 < MinimumDuoTeams)) { return false; }
            for (var i = 0; i < SupportedModes.Count; i++)
            {
                if (SupportedModes[i] == mode) { return true; }
            }
            return false;
        }

        /// <summary>Gets the modes from which the server may choose for this map.</summary>
        public IReadOnlyList<MatchMode> SupportedModes => _supportedModes ?? DefaultModes;
    }
}
