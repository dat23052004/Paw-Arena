using System.Collections.Generic;
using PawArena.Core.Match;
using PawArena.Gameplay.Match;
using UnityEngine;

namespace PawArena.Gameplay.Maps
{
    /// <summary>Hand-authored gameplay shell around a replaceable imported geometry prefab.</summary>
    [DisallowMultipleComponent]
    public sealed class ArenaMapRuntime : MonoBehaviour
    {
        [SerializeField] private string _mapId = string.Empty;
        [SerializeField] private Transform _importedGeometry;
        [SerializeField] private MapSpawnPoints _spawnPoints;
        [SerializeField] private ArenaMapBounds _bounds;
        private IArenaEliminationRule _eliminationRule;
        private IReadOnlyList<MapTimelineMilestone> _milestones = System.Array.Empty<MapTimelineMilestone>();
        private int _nextMilestone;
        private double _timelineElapsed;

        /// <summary>Raised once per configured milestone by the host's round clock.</summary>
        public event System.Action<MapTimelineMilestone> MilestoneReached;
        /// <summary>Trusted map mechanic submits participants who completed its win objective.</summary>
        public event System.Action<IReadOnlyList<string>> ObjectiveCompleted;
        /// <summary>Elapsed seconds on the authoritative round clock.</summary>
        public double ElapsedSeconds => _timelineElapsed;
        /// <summary>Submits objective completion while this round is active.</summary>
        public void CompleteObjective(IReadOnlyList<string> winners)
        { if (HasRoundStarted) { ObjectiveCompleted?.Invoke(winners); } }
        /// <summary>Whether this arena resets ringed-out actors instead of eliminating them.</summary>
        public bool RespawnAfterRingOut { get; private set; }
        /// <summary>Whether this arena enables the complete retained ability roster.</summary>
        public bool EnableAllAbilities { get; private set; }
        /// <summary>True after this round's Sudden Death milestone.</summary>
        public bool IsSuddenDeath { get; private set; }
        /// <summary>Next event currently inside its final-seconds warning window.</summary>
        public MapTimelineMilestone WarningMilestone { get; private set; }
        /// <summary>Whole seconds remaining to the warned event.</summary>
        public int WarningSeconds { get; private set; }

        /// <summary>Binds immutable round rules before this map is activated.</summary>
        public void Configure(ArenaMapDefinition definition)
        {
            if (definition == null)
            {
                Debug.LogError($"{nameof(ArenaMapDefinition)} is required to configure a map runtime.", this);
                return;
            }

            _milestones = definition.Timing.Milestones;
            RespawnAfterRingOut = definition.RespawnAfterRingOut;
            EnableAllAbilities = definition.EnableAllAbilities;
        }

        /// <summary>Advances from authoritative elapsed time; no independent map timer or duplicate firing.</summary>
        public void AdvanceTimeline(double elapsedSeconds)
        {
            if (!HasRoundStarted || double.IsNaN(elapsedSeconds) || double.IsInfinity(elapsedSeconds)) { return; }
            _timelineElapsed = System.Math.Max(_timelineElapsed, elapsedSeconds);
            WarningMilestone = null;
            WarningSeconds = 0;
            while (_nextMilestone < _milestones.Count && HasRoundStarted)
            {
                var milestone = _milestones[_nextMilestone];
                var remaining = milestone.SecondsAfterRoundStart - _timelineElapsed;
                if (remaining > 0)
                {
                    if (milestone.CountdownLeadSeconds > 0 && remaining <= milestone.CountdownLeadSeconds)
                    {
                        WarningMilestone = milestone;
                        WarningSeconds = (int)System.Math.Ceiling(remaining);
                    }
                    break;
                }
                _nextMilestone++;
                IsSuddenDeath |= milestone.IsSuddenDeath;
                MilestoneReached?.Invoke(milestone);
            }
        }

        /// <summary>Imported model owned by this arena instance.</summary>
        public Transform Geometry => _importedGeometry;
        /// <summary>Authoritative roster for this round.</summary>
        public IReadOnlyList<LocalMatchActor> Actors { get; private set; } = System.Array.Empty<LocalMatchActor>();
        /// <summary>Selected mode and team membership.</summary>
        public MatchAssignment Assignment { get; private set; }
        /// <summary>Local input owner; spectators cannot operate map equipment.</summary>
        public string LocalPlayerId { get; private set; }
        /// <summary>Releases mechanics before results or map teardown.</summary>
        public event System.Action RoundEnded;
        /// <summary>Releases attachments before an actor is teleported out.</summary>
        public event System.Action<string> ParticipantLeaving;

        private ArenaEventEffects _effects;
        public ArenaEventEffects Effects => _effects ? _effects : _effects = gameObject.AddComponent<ArenaEventEffects>();

        private void Awake() => _eliminationRule = GetComponent<IArenaEliminationRule>();
        private void OnDisable() => EndRound();

        /// <summary>Uses the map's elimination policy, including paired fall rules.</summary>
        public bool ShouldEliminate(LocalMatchActor actor)
        {
            var outside = _bounds.IsOutside(actor.Transform.position);
            return _eliminationRule == null ? outside : _eliminationRule.ShouldEliminate(actor, outside);
        }

        /// <summary>Releases external attachments before returning a participant to the lobby.</summary>
        public void ReleaseParticipant(string playerId) => ParticipantLeaving?.Invoke(playerId);

        /// <summary>Stops this round without modifying its reusable assets.</summary>
        public void EndRound()
        {
            if (!HasRoundStarted) { return; }
            HasRoundStarted = false;
            WarningMilestone = null;
            WarningSeconds = 0;
            RoundEnded?.Invoke();
        }

        /// <summary>Stable identity matching the catalog entry.</summary>
        public string MapId => _mapId;
        /// <summary>Gameplay-owned spawn markers, outside the generated model.</summary>
        public MapSpawnPoints SpawnPoints => _spawnPoints;
        /// <summary>Map-specific elimination boundary.</summary>
        public ArenaMapBounds Bounds => _bounds;

        /// <summary>True only after the host authorizes gameplay, not while loading/counting down.</summary>
        public bool HasRoundStarted { get; private set; }
        /// <summary>Starts map mechanics independently of model activation.</summary>
        public event System.Action RoundStarted;

        /// <summary>Notifies map mechanics once for this fresh round instance.</summary>
        public void BeginRound(MatchAssignment assignment, IReadOnlyList<LocalMatchActor> actors, string localPlayerId)
        {
            if (HasRoundStarted) { return; }
            Assignment = assignment;
            Actors = actors;
            LocalPlayerId = localPlayerId;
            HasRoundStarted = true;
            RoundStarted?.Invoke();
        }

        /// <summary>Validates the instance before replacing the current map.</summary>
        public bool TryValidate(ArenaMapDefinition definition, out string error)
        {
            error = string.Empty;
            if (definition == null || _mapId != definition.MapId || _importedGeometry == null ||
                !_importedGeometry.IsChildOf(transform) || _bounds == null ||
                !_bounds.transform.IsChildOf(transform) || !_bounds.IsValid || _spawnPoints == null ||
                !_spawnPoints.transform.IsChildOf(transform))
            {
                error = "Missing or mismatched map identity, geometry, spawn points or bounds.";
                return false;
            }
            if (_spawnPoints.Count != definition.SpawnPointCount ||
                !_spawnPoints.TryValidate(definition.MaximumPlayers, out error))
            {
                error = string.IsNullOrEmpty(error) ? "Spawn count differs from the map definition." : error;
                return false;
            }
            var rule = definition.ToRule();
            foreach (var mode in definition.SupportedModes)
            {
                var hasValidCount = false;
                for (var count = definition.MinimumPlayers; count <= definition.MaximumPlayers; count++)
                {
                    if (!rule.SupportsParticipantCount(mode, count)) { continue; }
                    hasValidCount = true;
                    if (!_spawnPoints.TryValidate(mode, count, out error)) { return false; }
                    // Team layouts reserve the second half even in a smaller match.
                    var markerCount = mode == PawArena.Core.Match.MatchMode.Teams ? definition.MaximumPlayers : count;
                    for (var i = 0; i < markerCount; i++)
                    {
                        var marker = _spawnPoints.GetPoint(mode, i, count);
                        if (marker == null || _bounds.IsOutside(marker.position))
                        {
                            error = $"{mode} spawn {i} is outside the map's gameplay bounds.";
                            return false;
                        }
                    }
                }
                if (!hasValidCount)
                {
                    error = $"{mode} has no valid participant count within this map's limits.";
                    return false;
                }
            }
            return true;
        }
    }
}
