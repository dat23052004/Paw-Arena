using System;
using System.Collections.Generic;
using UnityEngine;

namespace PawArena.Gameplay.Maps
{
    /// <summary>Round deadline and milestones driven by the authoritative round clock.</summary>
    [Serializable]
    public sealed class ArenaMapTiming
    {
        [SerializeField, Min(1), Tooltip("Final round deadline, not the launch or Sudden Death time.")]
        private float _roundDurationSeconds = 120;
        [SerializeField, Tooltip("No timed draw: keep playing until elimination determines the winner.")]
        private bool _endOnlyOnElimination;
        [SerializeField, Tooltip("Ordered events executed once by the host after gameplay starts.")]
        private MapTimelineMilestone[] _milestones = Array.Empty<MapTimelineMilestone>();

        /// <summary>Hard deadline used by the authoritative server.</summary>
        public float RoundDurationSeconds => _roundDurationSeconds;
        /// <summary>Whether this arena must finish through elimination instead of a deadline.</summary>
        public bool EndOnlyOnElimination => _endOnlyOnElimination;
        /// <summary>Ordered map events; empty is a plain elimination arena.</summary>
        public IReadOnlyList<MapTimelineMilestone> Milestones => _milestones;

        /// <summary>Checks unique IDs, chronological order and at most one Sudden Death marker.</summary>
        public bool TryValidate(out string error)
        {
            error = string.Empty;
            if (!float.IsFinite(_roundDurationSeconds) || _roundDurationSeconds < 1 || _milestones == null)
            {
                error = "Invalid round duration or milestone list.";
                return false;
            }
            var previousTime = -1f;
            var suddenDeathCount = 0;
            var ids = new HashSet<string>(StringComparer.Ordinal);
            foreach (var milestone in _milestones)
            {
                if (milestone == null || !milestone.IsValid(_roundDurationSeconds) ||
                    milestone.SecondsAfterRoundStart < previousTime || !ids.Add(milestone.EventId))
                {
                    error = "Milestones need unique IDs and ordered times before the round deadline.";
                    return false;
                }
                previousTime = milestone.SecondsAfterRoundStart;
                if (milestone.IsSuddenDeath && ++suddenDeathCount > 1)
                {
                    error = "Only one Sudden Death start is allowed per round.";
                    return false;
                }
            }
            return true;
        }
    }
}
