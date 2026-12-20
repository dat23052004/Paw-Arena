using System;
using System.Collections.Generic;
using PawArena.Core.Match;
using UnityEngine;

namespace PawArena.Gameplay.Maps
{
    /// <summary>Stores designer-authored presentation data and server matchmaking limits for one map.</summary>
    [CreateAssetMenu(fileName = "ArenaMap", menuName = "Paw Arena/Match/Arena Map")]
    public sealed class ArenaMapDefinition : ScriptableObject
    {
        [Header("Identity")]
        [SerializeField] private string _mapId = string.Empty;
        [SerializeField] private string _displayName = string.Empty;

        [Header("Presentation")]
        [SerializeField] private Sprite _thumbnail = null;
        [SerializeField] private Color _thumbnailTint = new(0.18f, 0.62f, 0.9f, 1f);
        [SerializeField] private bool _showModeSelection;
        [SerializeField, Tooltip("Display the round clock, survivors, portraits and objective during play.")]
        private bool _showRoundStatus;

        [Header("Map Placement")]
        [SerializeField, Tooltip("Whole-map position relative to Main's GameplayMapAnchor, not a player spawn. Zero keeps the shared anchor position. Applied on the next map load.")]
        private Vector3 _spawnOffset = Vector3.zero;

        [Header("Runtime")]
        [SerializeField, Tooltip("Only enable after this map's gameplay is ready for matchmaking.")]
        private bool _enabledForMatchmaking;
        [SerializeField] private GameObject _prefab = null;
        [SerializeField, Min(1)] private int _minimumPlayers = 2;
        [SerializeField, Range(1, AuthoritativeMatchServer.MaximumLobbyMembers)]
        private int _maximumPlayers = 4;
        [SerializeField, Min(0), Tooltip("Zero: last survivor/team. Nonzero: map objective selects up to this many winners.")]
        private int _objectiveWinnerLimit;
        [SerializeField, Min(1)] private int _spawnPointCount = 4;
        [SerializeField] private MatchMode[] _supportedModes = { MatchMode.Solos };
        [SerializeField, Min(2)] private int _minimumDuoTeams = 2;

        [Header("Round Rules")]
        [SerializeField, Tooltip("Return ringed-out participants to their authored match spawn instead of eliminating them.")]
        private bool _respawnAfterRingOut;
        [SerializeField, Tooltip("Enable the complete retained ability roster for the local player during this round.")]
        private bool _enableAllAbilities;

        [Header("Round Timing")]
        [SerializeField] private ArenaMapTiming _timing = new();

        /// <summary>Whether the server may select this map.</summary>
        public bool EnabledForMatchmaking => _enabledForMatchmaking;
        /// <summary>Per-map deadline and future milestone authoring data.</summary>
        public ArenaMapTiming Timing => _timing;

        /// <summary>Gets the stable server map identifier.</summary>
        public string MapId => _mapId;

        /// <summary>Gets the user-facing map name.</summary>
        public string DisplayName => _displayName;

        /// <summary>Gets the runtime map prefab.</summary>
        public GameObject Prefab => _prefab;

        /// <summary>Whole-arena translation in GameplayMapAnchor local space, including geometry, player markers and bounds.</summary>
        public Vector3 SpawnOffset => _spawnOffset;

        /// <summary>Gets the optional map-card thumbnail.</summary>
        public Sprite Thumbnail => _thumbnail;

        /// <summary>Gets the fallback color used when the map has no authored thumbnail.</summary>
        public Color ThumbnailTint => _thumbnailTint;

        /// <summary>Gets whether the client should display the server-selected mode cards.</summary>
        public bool ShowRoundStatus => _showRoundStatus;
        public bool ShowModeSelection => _showModeSelection;

        /// <summary>Gets whether ring-outs reset actors instead of eliminating them.</summary>
        public bool RespawnAfterRingOut => _respawnAfterRingOut;

        /// <summary>Gets whether the local player may test the complete ability roster.</summary>
        public bool EnableAllAbilities => _enableAllAbilities;

        /// <summary>Gets the minimum supported participant count.</summary>
        public int MinimumPlayers => _minimumPlayers;

        /// <summary>Gets the maximum supported participant count.</summary>
        public int MaximumPlayers => _maximumPlayers;

        /// <summary>Gets the authored spawn point count.</summary>
        public int SpawnPointCount => _spawnPointCount;

        /// <summary>Gets the modes available to the authoritative server.</summary>
        public IReadOnlyList<MatchMode> SupportedModes => _supportedModes;

        /// <summary>Creates the Unity-free rule consumed by the authoritative server.</summary>
        public ArenaMapRule ToRule()
        {
            return new ArenaMapRule(
                _mapId,
                _minimumPlayers,
                _maximumPlayers,
                _spawnPointCount,
                _supportedModes,
                _timing.RoundDurationSeconds,
                _minimumDuoTeams,
                _timing.EndOnlyOnElimination,
                _objectiveWinnerLimit);
        }

        /// <summary>Checks catalog data and the gameplay shell before creating server rules.</summary>
        public bool TryValidate(out string error)
        {
            error = string.Empty;
            if (!float.IsFinite(_spawnOffset.x) || !float.IsFinite(_spawnOffset.y) ||
                !float.IsFinite(_spawnOffset.z))
            {
                error = "Map Spawn Offset must contain finite X, Y and Z values.";
                return false;
            }
            if (string.IsNullOrWhiteSpace(_mapId) || _prefab == null || _minimumPlayers < 1 ||
                _maximumPlayers < _minimumPlayers || _maximumPlayers > AuthoritativeMatchServer.MaximumLobbyMembers ||
                _spawnPointCount < _maximumPlayers || _minimumDuoTeams < 2 ||
                _supportedModes == null || _supportedModes.Length == 0 || _timing == null)
            {
                error = "Invalid map identity, prefab, player limits or timing.";
                return false;
            }
            foreach (var mode in _supportedModes)
            {
                if (!Enum.IsDefined(typeof(MatchMode), mode))
                {
                    error = "Unsupported match mode.";
                    return false;
                }
            }
            if (!_timing.TryValidate(out error))
            {
                return false;
            }
            var runtime = _prefab.GetComponent<ArenaMapRuntime>();
            if (runtime == null)
            {
                error = "Prefab needs an ArenaMapRuntime gameplay shell.";
                return false;
            }
            return runtime.TryValidate(this, out error);
        }

        private void OnValidate()
        {
            _mapId = _mapId?.Trim() ?? string.Empty;
            _displayName = string.IsNullOrWhiteSpace(_displayName) ? name : _displayName.Trim();
            _minimumPlayers = Mathf.Clamp(_minimumPlayers, 1, AuthoritativeMatchServer.MaximumLobbyMembers);
            _maximumPlayers = Mathf.Clamp(
                _maximumPlayers,
                _minimumPlayers,
                AuthoritativeMatchServer.MaximumLobbyMembers);
            _spawnPointCount = Mathf.Max(_maximumPlayers, _spawnPointCount);
            _minimumDuoTeams = Mathf.Max(2, _minimumDuoTeams);
            if (_supportedModes == null || _supportedModes.Length == 0)
            {
                _supportedModes = new[] { MatchMode.Solos };
            }

            for (var index = 0; index < _supportedModes.Length; index++)
            {
                if (!Enum.IsDefined(typeof(MatchMode), _supportedModes[index]))
                {
                    _supportedModes[index] = MatchMode.Solos;
                }
            }
        }
    }
}
