using PawArena.Core.Match;
using UnityEngine;

namespace PawArena.Gameplay.Maps
{
    /// <summary>Spawn markers belong to a map prefab, not to another Unity scene.</summary>
    [DisallowMultipleComponent]
    public sealed class MapSpawnPoints : MonoBehaviour
    {
        [SerializeField] private Transform[] _points = System.Array.Empty<Transform>();
        [SerializeField, Tooltip("Consecutive pairs: team 0, team 1, team 2. Empty preserves legacy map spawning.")]
        private Transform[] _duoPoints = System.Array.Empty<Transform>();
        [SerializeField, Tooltip("Optional six-player layout for maps supporting both three and four Duo teams.")]
        private Transform[] _duoThreeTeamPoints = System.Array.Empty<Transform>();
        [SerializeField, Tooltip("First half belongs to side 0; second half belongs to the opposing side 1.")]
        private Transform[] _teamPoints = System.Array.Empty<Transform>();

        /// <summary>Gets the number of authored spawn points.</summary>
        public int Count => _points == null ? 0 : _points.Length;

        /// <summary>Gets a spawn point, or null when the index is outside the map capacity.</summary>
        public Transform GetPoint(int index) => index >= 0 && index < Count ? _points[index] : null;

        /// <summary>Returns an authored marker in a mode-specific layout.</summary>
        public Transform GetPoint(MatchMode mode, int index, int participantCount = 0)
        {
            var points = GetLayout(mode, participantCount);
            return points != null && index >= 0 && index < points.Length ? points[index] : null;
        }

        /// <summary>Uses authoritative team identity, not participant order alone, to select a starting side.</summary>
        public Transform GetMatchPoint(MatchAssignment assignment, int participantIndex)
        {
            if (assignment == null || participantIndex < 0 || participantIndex >= assignment.Participants.Count)
            {
                return null;
            }
            var points = GetLayout(assignment.Mode, assignment.Participants.Count);
            if (points == null || points.Length < assignment.Participants.Count) { return null; }
            if (assignment.Mode == MatchMode.Solos || assignment.Mode == MatchMode.Squads ||
                (assignment.Mode == MatchMode.Duos && points == _points))
            {
                return GetPoint(participantIndex);
            }
            var team = assignment.Participants[participantIndex].TeamIndex;
            var slotsPerTeam = assignment.Mode == MatchMode.Duos ? 2 : points.Length / 2;
            if (team < 0 || (assignment.Mode == MatchMode.Teams && team > 1)) { return null; }
            var memberIndex = 0;
            for (var i = 0; i < participantIndex; i++)
            {
                if (assignment.Participants[i].TeamIndex == team) { memberIndex++; }
            }
            var slot = team * slotsPerTeam + memberIndex;
            return memberIndex < slotsPerTeam && slot < points.Length ? points[slot] : null;
        }

        private Transform[] GetLayout(MatchMode mode, int participantCount = 0) => mode switch
        {
            MatchMode.Duos when participantCount == 6 && _duoThreeTeamPoints != null &&
                _duoThreeTeamPoints.Length > 0 => _duoThreeTeamPoints,
            MatchMode.Duos when _duoPoints != null && _duoPoints.Length > 0 => _duoPoints,
            MatchMode.Teams => _teamPoints,
            _ => _points
        };

        /// <summary>Checks capacity, ownership and distinct positions before participants are moved.</summary>
        public bool TryValidate(int requiredCount, out string error)
            => TryValidate(MatchMode.Solos, requiredCount, out error);

        /// <summary>Checks the selected layout independently; different modes may reuse physical positions.</summary>
        public bool TryValidate(MatchMode mode, int requiredCount, out string error)
        {
            error = string.Empty;
            var points = GetLayout(mode, requiredCount);
            if (points == null || points.Length < requiredCount ||
                (mode == MatchMode.Teams && points.Length % 2 != 0))
            {
                error = "Not enough spawn points.";
                return false;
            }
            for (var i = 0; i < points.Length; i++)
            {
                if (points[i] == null || !points[i].IsChildOf(transform))
                {
                    error = $"Spawn {i} is missing or belongs to another hierarchy.";
                    return false;
                }
                for (var j = 0; j < i; j++)
                {
                    if ((points[i].position - points[j].position).sqrMagnitude < .01f)
                    {
                        error = $"Spawns {j} and {i} overlap.";
                        return false;
                    }
                }
            }
            return true;
        }
    }
}
