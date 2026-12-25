using System;
using System.Collections.Generic;
using PawArena.Core.Match;
using PawArena.Gameplay.Bots;
using PawArena.Gameplay.Characters;
using PawArena.Gameplay.Combat;
using PawArena.Gameplay.Maps;
using PawArena.Gameplay.Player;
using UnityEngine;

namespace PawArena.Gameplay.Match
{
    /// <summary>Applies authoritative participant snapshots to the local test scene.</summary>
    [DisallowMultipleComponent]
    public sealed class LocalParticipantSpawner : MonoBehaviour
    {
        [SerializeField] private CatPlayerController _player = null;
        [SerializeField] private GameObject _botPrefab = null;
        [SerializeField] private Transform _actorsRoot = null;
        [SerializeField] private Transform _lobbyCombatTarget = null;

        private readonly List<GameObject> _bots = new(AuthoritativeMatchServer.MaximumLobbyMembers - 1);
        private readonly List<LocalMatchActor> _actors = new(AuthoritativeMatchServer.MaximumLobbyMembers);
        private int _activeBotCount;
        private bool _readyHold;
        private bool _restoreCombatTarget;
        private bool _inLobby;

        /// <summary>Gets the currently presented match actors.</summary>
        public IReadOnlyList<LocalMatchActor> Actors => _actors;

        /// <summary>Applies the current arena ability rule to every presented participant.</summary>
        public void SetAbilitiesEnabled(bool enabled)
        {
            for (var index = 0; index < _actors.Count; index++)
            {
                var instance = _actors[index].Instance;
                if (instance != null)
                {
                    instance.GetComponent<CatPlayerCombat>()?.SetAbilitiesEnabled(enabled);
                }
            }
        }

        /// <summary>Holds the placed roster still until GO without stopping the camera or global time.</summary>
        public void SetReadyHold(bool held)
        {
            if (_readyHold == held) { return; }
            _readyHold = held;
            if (_player != null) { _player.SetInputEnabled(!held); }
            for (var i = 0; i < _actors.Count; i++)
            {
                if (_actors[i].Instance == null) { continue; }
                _actors[i].Instance.GetComponent<CatPlayerCombat>()?.ClearInput();
                _actors[i].Motor?.SetSuspended(held);
                if (_actors[i].IsBot)
                {
                    _actors[i].Instance.GetComponent<CatBotController>()?.SetDecisionEnabled(!held);
                }
            }
        }

        /// <summary>Spawns all lobby members so the single human can see stationary bots.</summary>
        public bool TrySpawnLobby(IReadOnlyList<LobbyMember> members, MapSpawnPoints spawnPoints)
        {
            if (members == null)
            {
                return false;
            }

            var participants = new MatchParticipant[members.Count];
            for (var index = 0; index < members.Count; index++)
            {
                participants[index] = new MatchParticipant(members[index].PlayerId, members[index].IsBot);
            }

            return TrySpawn(
                participants,
                spawnPoints,
                true,
                default);
        }

        /// <summary>Shows the server-selected roster in the lobby while map voting is active.</summary>
        public bool TrySpawnLobby(MatchAssignment assignment, MapSpawnPoints spawnPoints)
        {
            return assignment != null && TrySpawn(
                assignment.Participants,
                spawnPoints,
                true,
                default);
        }

        /// <summary>Spawns only participants selected by the authoritative server.</summary>
        public bool TrySpawnMatch(MatchAssignment assignment, MapSpawnPoints spawnPoints)
        {
            if (assignment == null)
            {
                return false;
            }

            if (!TryFindLocalParticipant(assignment.Participants, out var localParticipant))
            {
                return false;
            }

            // Resolve every mode/team marker before moving any actors out of the lobby.
            for (var i = 0; i < assignment.Participants.Count; i++)
            {
                if (spawnPoints == null || spawnPoints.GetMatchPoint(assignment, i) == null)
                {
                    Debug.LogError("Missing spawn layout for the selected match mode/team.", this);
                    return false;
                }
            }

            return TrySpawn(
                assignment.Participants,
                spawnPoints,
                false,
                localParticipant,
                assignment);
        }

        /// <summary>Resets one active participant at its authoritative match spawn.</summary>
        public bool TryRespawnMatchActor(
            string playerId,
            MatchAssignment assignment,
            MapSpawnPoints spawnPoints)
        {
            if (string.IsNullOrWhiteSpace(playerId) || assignment == null || spawnPoints == null)
            {
                return false;
            }

            var participantIndex = -1;
            for (var index = 0; index < assignment.Participants.Count; index++)
            {
                if (string.Equals(
                        assignment.Participants[index].PlayerId,
                        playerId,
                        StringComparison.Ordinal))
                {
                    participantIndex = index;
                    break;
                }
            }

            var actor = FindActor(playerId);
            var point = spawnPoints.GetMatchPoint(assignment, participantIndex);
            if (actor == null || point == null)
            {
                return false;
            }

            ConfigureActorAtSpawn(actor, point, false);
            if (actor.IsBot)
            {
                actor.Instance.GetComponent<CatBotController>()?.SetDecisionEnabled(!_readyHold);
            }

            return true;
        }

        /// <summary>Returns one eliminated actor to a unique lobby spawn point.</summary>
        public bool TryReturnToLobby(
            string playerId,
            MapSpawnPoints lobbySpawnPoints,
            int spawnIndex)
        {
            var actor = FindActor(playerId);
            if (actor == null || lobbySpawnPoints == null || lobbySpawnPoints.Count == 0)
            {
                return false;
            }

            var point = lobbySpawnPoints.GetPoint(Mathf.Clamp(spawnIndex, 0, lobbySpawnPoints.Count - 1));
            if (point == null)
            {
                return false;
            }

            ConfigureActorAtSpawn(actor, point, true);
            if (actor.IsBot)
            {
                actor.Instance.GetComponent<CatBotController>()?.SetDecisionEnabled(false);
            }
            actor.IsEliminated = true;
            return true;
        }

        private bool TrySpawn(
            IReadOnlyList<MatchParticipant> participants,
            MapSpawnPoints spawnPoints,
            bool isLobby,
            MatchParticipant localParticipant,
            MatchAssignment assignment = null)
        {
            if (_player == null || _botPrefab == null || spawnPoints == null ||
                participants == null || participants.Count > spawnPoints.Count)
            {
                Debug.LogError("Local participant spawning is not configured correctly.", this);
                return false;
            }

            // AFK cancels or reschedules a countdown. Refresh the lobby roster
            // without respawning the human already playing in this lobby.
            var keepPlayer = isLobby && _inLobby;
            _inLobby = false;
            DeactivateBots();
            _actors.Clear();
            for (var index = 0; index < participants.Count; index++)
            {
                var participant = participants[index];
                var point = isLobby ? spawnPoints.GetPoint(index) : spawnPoints.GetMatchPoint(assignment, index);
                if (point == null)
                {
                    DeactivateBots();
                    _actors.Clear();
                    return false;
                }

                var isLocalTeammate = !isLobby && participant.IsTeammateWith(localParticipant);
                if (!participant.IsBot)
                {
                    var motor = _player.GetComponent<CatLocomotion>();
                    var actor = new LocalMatchActor(
                        participant.PlayerId,
                        false,
                        _player.gameObject,
                        motor,
                        _player.GetComponent<CatCombatant>(),
                        participant.TeamIndex,
                        isLocalTeammate);
                    if (!keepPlayer) { ConfigureActorAtSpawn(actor, point, isLobby); }
                    else
                    {
                        actor.Combatant?.SetMatchTeam(isLobby ? MatchParticipant.NoTeam : actor.TeamIndex);
                        ConfigureTeamIndicator(actor, isLobby);
                    }
                    _actors.Add(actor);
                    continue;
                }

                var bot = AcquireBot(point);
                bot.name = $"Bot_{participant.PlayerId}";
                var botMotor = bot.GetComponent<CatLocomotion>();
                var botActor = new LocalMatchActor(
                    participant.PlayerId,
                    true,
                    bot,
                    botMotor,
                    bot.GetComponent<CatCombatant>(),
                    participant.TeamIndex,
                    isLocalTeammate);
                ConfigureActorAtSpawn(botActor, point, isLobby);
                _actors.Add(botActor);
            }

            if (!ConfigureBotControllers(isLobby, assignment?.MatchId))
            {
                DeactivateBots();
                _actors.Clear();
                return false;
            }

            // The optional practice bot is not a match participant. Keep a manually
            // disabled target off when the roster returns to the lobby.
            if (_lobbyCombatTarget != null)
            {
                var target = _lobbyCombatTarget.gameObject;
                if (!isLobby && target.activeSelf)
                {
                    _restoreCombatTarget = true;
                    target.SetActive(false);
                }
                else if (isLobby && _restoreCombatTarget)
                {
                    _restoreCombatTarget = false;
                    target.SetActive(true);
                }
            }

            _inLobby = isLobby;
            return true;
        }

        private void OnDestroy()
        {
            SetReadyHold(false);
            DestroyBots();
        }

        private void ConfigureActorAtSpawn(LocalMatchActor actor, Transform point, bool isLobby)
        {
            if (actor.Motor == null)
            {
                return;
            }

            actor.Instance.GetComponent<CatPlayerCombat>()?.ResetForRespawn();
            if (actor.Combatant != null)
            {
                actor.Combatant.SetMatchTeam(isLobby ? MatchParticipant.NoTeam : actor.TeamIndex);
                actor.Combatant.SetAutomaticRingOutRecovery(isLobby);
                actor.Combatant.SetSpawn(point.position, point.rotation);
                actor.Combatant.Respawn();
            }
            else
            {
                actor.Motor.SetSuspended(false);
                actor.Motor.Warp(point.position, point.rotation);
            }

            actor.Motor.SetSuspended(isLobby && actor.IsBot);
            actor.IsEliminated = false;
            ConfigureTeamIndicator(actor, isLobby);
            if (!actor.IsBot)
            {
                _player.SetHome(point.position, point.rotation);
            }
        }

        private bool ConfigureBotControllers(bool isLobby, string matchId)
        {
            for (var index = 0; index < _actors.Count; index++)
            {
                var actor = _actors[index];
                if (!actor.IsBot || actor.Instance == null)
                {
                    continue;
                }

                var controller = actor.Instance.GetComponent<CatBotController>();
                if (controller == null)
                {
                    Debug.LogError($"Bot prefab is missing {nameof(CatBotController)}.", actor.Instance);
                    return false;
                }

                controller.Configure(actor, _actors, matchId);
                // Match actors stay idle until the authoritative ready hold is released at GO.
                controller.SetDecisionEnabled(false);
                if (isLobby)
                {
                    actor.Motor?.SetSuspended(true);
                }
            }

            return true;
        }

        /// <summary>Live labels end with the round, including while the winner camera is orbiting.</summary>
        public void HideTeamIndicators()
        {
            foreach (var actor in _actors)
            {
                if (actor.Instance && actor.Instance.TryGetComponent<TeamMemberIndicator>(out var marker))
                {
                    marker.SetVisible(false);
                }
            }
        }

        private static void ConfigureTeamIndicator(LocalMatchActor actor, bool isLobby)
        {
            var indicator = actor.Instance.GetComponent<TeamMemberIndicator>();
            var shouldShow = !isLobby && actor.TeamIndex != MatchParticipant.NoTeam;
            if (indicator == null && shouldShow)
            {
                indicator = actor.Instance.AddComponent<TeamMemberIndicator>();
            }

            if (shouldShow) { indicator.ShowTeam(actor.TeamIndex, !actor.IsBot || actor.IsLocalTeammate); }
            else { indicator?.SetVisible(false); }
        }

        private static bool TryFindLocalParticipant(
            IReadOnlyList<MatchParticipant> participants,
            out MatchParticipant participant)
        {
            for (var index = 0; index < participants.Count; index++)
            {
                if (!participants[index].IsBot)
                {
                    participant = participants[index];
                    return true;
                }
            }

            participant = default;
            return false;
        }

        private LocalMatchActor FindActor(string playerId)
        {
            for (var index = 0; index < _actors.Count; index++)
            {
                if (string.Equals(_actors[index].PlayerId, playerId, StringComparison.Ordinal))
                {
                    return _actors[index];
                }
            }

            return null;
        }

        private GameObject AcquireBot(Transform point)
        {
            GameObject bot;
            if (_activeBotCount < _bots.Count)
            {
                bot = _bots[_activeBotCount];
            }
            else
            {
                bot = Instantiate(_botPrefab, point.position, point.rotation, _actorsRoot);
                _bots.Add(bot);
            }

            _activeBotCount++;
            if (bot.transform.parent != _actorsRoot)
            {
                bot.transform.SetParent(_actorsRoot, true);
            }

            bot.transform.SetPositionAndRotation(point.position, point.rotation);
            if (!bot.activeSelf)
            {
                bot.SetActive(true);
            }

            return bot;
        }

        private void DeactivateBots()
        {
            RemoveDestroyedBots();
            for (var index = 0; index < _bots.Count; index++)
            {
                var bot = _bots[index];
                if (bot != null && bot.activeSelf)
                {
                    bot.SetActive(false);
                }
            }

            _activeBotCount = 0;
        }

        private void RemoveDestroyedBots()
        {
            for (var index = _bots.Count - 1; index >= 0; index--)
            {
                if (_bots[index] == null)
                {
                    _bots.RemoveAt(index);
                }
            }
        }

        private void DestroyBots()
        {
            for (var index = 0; index < _bots.Count; index++)
            {
                var bot = _bots[index];
                if (bot == null)
                {
                    continue;
                }

                if (Application.isPlaying)
                {
                    Destroy(bot);
                }
                else
                {
                    DestroyImmediate(bot);
                }
            }

            _activeBotCount = 0;
            _bots.Clear();
            _actors.Clear();
        }
    }
}
