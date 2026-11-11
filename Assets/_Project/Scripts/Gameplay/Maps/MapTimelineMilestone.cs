using System;
using UnityEngine;

namespace PawArena.Gameplay.Maps
{
    /// <summary>Authoring data for a host-timed map event, not an independent timer.</summary>
    [Serializable]
    public sealed class MapTimelineMilestone
    {
        [SerializeField] private string _eventId = string.Empty;
        [SerializeField] private string _displayName = string.Empty;
        [SerializeField] private bool _isSuddenDeath;
        [SerializeField, Min(0)] private float _secondsAfterRoundStart;
        [SerializeField, Min(0), Tooltip("Show only the final N seconds before THIS event; zero hides its countdown.")]
        private int _countdownLeadSeconds;

        /// <summary>Stable event identity, for example rocket.launch.</summary>
        public string EventId => _eventId;
        /// <summary>Player-facing phase label, separate from the stable event ID.</summary>
        public string DisplayName => !string.IsNullOrWhiteSpace(_displayName) ? _displayName :
            _isSuddenDeath ? "Sudden Death" : _eventId;
        /// <summary>Whether the event begins this map's sudden death phase.</summary>
        public bool IsSuddenDeath => _isSuddenDeath;
        /// <summary>Offset from authoritative gameplay start, excluding lobby countdown.</summary>
        public float SecondsAfterRoundStart => _secondsAfterRoundStart;
        /// <summary>Length of the optional final-seconds warning.</summary>
        public int CountdownLeadSeconds => _countdownLeadSeconds;

        /// <summary>Rejects invalid times instead of silently moving authored events.</summary>
        public bool IsValid(float durationSeconds)
        {
            return !string.IsNullOrWhiteSpace(_eventId) && float.IsFinite(_secondsAfterRoundStart) &&
                   _secondsAfterRoundStart >= 0 && _secondsAfterRoundStart < durationSeconds &&
                   _countdownLeadSeconds >= 0 && _countdownLeadSeconds <= _secondsAfterRoundStart;
        }
    }
}
