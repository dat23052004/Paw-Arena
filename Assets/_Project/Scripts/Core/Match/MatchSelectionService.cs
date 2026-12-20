using System;
using System.Collections.Generic;

namespace PawArena.Core.Match
{
    /// <summary>
    /// Selects maps and participants exclusively on the authoritative server.
    /// </summary>
    public sealed class MatchSelectionService
    {
        private const string AutomaticBotIdPrefix = "bot-auto-";

        private readonly Random _random;
        private string _previousMapId;

        /// <summary>Creates a deterministic selector from a server-owned random seed.</summary>
        public MatchSelectionService(int randomSeed)
        {
            _random = new Random(randomSeed);
        }

        /// <summary>
        /// Creates an assignment that keeps eligible humans and backfills only the missing valid slots.
        /// </summary>
        public bool TryCreateAssignment(
            IReadOnlyList<LobbyMember> lobbyMembers,
            IReadOnlyList<ArenaMapRule> maps,
            DateTimeOffset startsAtUtc,
            out MatchAssignment assignment)
        {
            assignment = null;
            if (lobbyMembers == null || maps == null)
            {
                return false;
            }

            var eligibleHumans = new List<LobbyMember>();
            var eligibleBots = new List<LobbyMember>();
            for (var index = 0; index < lobbyMembers.Count; index++)
            {
                var member = lobbyMembers[index];
                if (member == null || member.IsAfk)
                {
                    continue;
                }

                if (member.IsBot)
                {
                    eligibleBots.Add(member);
                }
                else
                {
                    eligibleHumans.Add(member);
                }
            }

            if (eligibleHumans.Count == 0)
            {
                return false;
            }

            var candidateMaps = new List<ArenaMapRule>();
            for (var index = 0; index < maps.Count; index++)
            {
                var map = maps[index];
                if (GetBackfilledParticipantCount(map, eligibleHumans.Count) > 0)
                {
                    candidateMaps.Add(map);
                }
            }

            if (candidateMaps.Count == 0)
            {
                return false;
            }

            // Avoid a repeat only when a different compatible arena exists.
            if (candidateMaps.Count > 1 && _previousMapId != null)
            {
                int previous = candidateMaps.FindIndex(map => map.MapId == _previousMapId);
                if (previous >= 0) { candidateMaps.RemoveAt(previous); }
            }
            var selectedMap = candidateMaps[_random.Next(candidateMaps.Count)];
            _previousMapId = selectedMap.MapId;
            var participantCount = GetBackfilledParticipantCount(
                selectedMap,
                eligibleHumans.Count);
            var validModes = GetCompatibleModes(selectedMap, participantCount);
            var selectedMode = validModes[_random.Next(validModes.Count)];

            Shuffle(eligibleHumans);
            Shuffle(eligibleBots);
            var participants = new List<MatchParticipant>(participantCount);
            var humanCount = Math.Min(eligibleHumans.Count, participantCount);
            for (var index = 0; index < humanCount; index++)
            {
                participants.Add(new MatchParticipant(eligibleHumans[index].PlayerId, false));
            }

            var requiredBotCount = participantCount - participants.Count;
            var retainedBotCount = Math.Min(requiredBotCount, eligibleBots.Count);
            for (var index = 0; index < retainedBotCount; index++)
            {
                participants.Add(new MatchParticipant(eligibleBots[index].PlayerId, true));
            }

            if (participants.Count < participantCount)
            {
                var usedIds = new HashSet<string>(StringComparer.Ordinal);
                for (var index = 0; index < lobbyMembers.Count; index++)
                {
                    var member = lobbyMembers[index];
                    if (member != null)
                    {
                        usedIds.Add(member.PlayerId);
                    }
                }

                var botNumber = 1;
                while (participants.Count < participantCount)
                {
                    var botId = CreateAutomaticBotId(usedIds, ref botNumber);
                    participants.Add(new MatchParticipant(botId, true));
                }
            }

            assignment = new MatchAssignment(
                Guid.NewGuid().ToString("N"),
                selectedMap.MapId,
                participants,
                startsAtUtc,
                selectedMode);
            return true;
        }

        private static int GetBackfilledParticipantCount(
            ArenaMapRule map,
            int eligibleHumanCount)
        {
            var retainedHumanCount = Math.Min(eligibleHumanCount, map.MaximumPlayers);
            var firstCandidate = Math.Max(retainedHumanCount, map.MinimumPlayers);
            for (var participantCount = firstCandidate;
                 participantCount <= map.MaximumPlayers;
                 participantCount++)
            {
                if (HasCompatibleMode(map, participantCount))
                {
                    return participantCount;
                }
            }

            // When a lobby is larger than the map capacity, retain the largest compatible
            // human-only snapshot. Bots never displace an eligible human.
            if (eligibleHumanCount > map.MaximumPlayers)
            {
                for (var participantCount = map.MaximumPlayers;
                     participantCount >= map.MinimumPlayers;
                     participantCount--)
                {
                    if (HasCompatibleMode(map, participantCount))
                    {
                        return participantCount;
                    }
                }
            }
            return 0;
        }

        private static bool HasCompatibleMode(ArenaMapRule map, int participantCount)
        {
            for (var modeIndex = 0; modeIndex < map.SupportedModes.Count; modeIndex++)
            {
                if (map.SupportsParticipantCount(
                        map.SupportedModes[modeIndex],
                        participantCount))
                {
                    return true;
                }
            }

            return false;
        }

        private static List<MatchMode> GetCompatibleModes(
            ArenaMapRule map,
            int participantCount)
        {
            var result = new List<MatchMode>(map.SupportedModes.Count);
            for (var index = 0; index < map.SupportedModes.Count; index++)
            {
                var mode = map.SupportedModes[index];
                if (map.SupportsParticipantCount(mode, participantCount))
                {
                    result.Add(mode);
                }
            }

            return result;
        }

        private void Shuffle<T>(IList<T> values)
        {
            for (var index = values.Count - 1; index > 0; index--)
            {
                var swapIndex = _random.Next(index + 1);
                (values[index], values[swapIndex]) = (values[swapIndex], values[index]);
            }
        }

        private static string CreateAutomaticBotId(
            ISet<string> usedIds,
            ref int botNumber)
        {
            string botId;
            do
            {
                botId = $"{AutomaticBotIdPrefix}{botNumber:00}";
                botNumber++;
            }
            while (!usedIds.Add(botId));

            return botId;
        }
    }
}
