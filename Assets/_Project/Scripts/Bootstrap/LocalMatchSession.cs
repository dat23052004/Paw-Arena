using System;
using System.Collections.Generic;
using PawArena.Core.Economy;
using PawArena.Core.Inventory;
using PawArena.Gameplay.Inventory;
using PawArena.Core.Events;
using PawArena.Core.Match;
using PawArena.Core.Profiles;
using PawArena.Core.Quests;
using PawArena.Core.Services;
using PawArena.Core.Time;
using PawArena.Gameplay.Combat;
using PawArena.Gameplay.Cameras;
using PawArena.Gameplay.Maps;
using PawArena.Gameplay.Match;
using PawArena.Infrastructure.Time;
using PawArena.UI.Hud;
using PawArena.UI.Navigation;
using UnityEngine;

namespace PawArena.Bootstrap
{
    /// <summary>
    /// Composes the local authoritative server and read-only client presentation for the test slice.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class LocalMatchSession : MonoBehaviour
    {
        private const string LocalPlayerId = "local-player";
        private const string RingOutCause = "RingOut";

        [Header("Server Data")]
        [SerializeField] private ArenaMapCatalog _mapCatalog = null;
        [SerializeField, Min(0f), Tooltip("Seconds the server keeps the winner visible before returning everyone to MainLobby.")]
        private float _returnToLobbyDelaySeconds = AuthoritativeMatchServer.DefaultResultsDisplaySeconds;
        [SerializeField, Min(0f), Tooltip("Seconds spent in MainLobby before the server selects the next map.")]
        private float _nextMatchSelectionDelaySeconds =
            AuthoritativeMatchServer.DefaultNextMatchSelectionDelaySeconds;
        [SerializeField, Min(1f), Tooltip("Legacy fallback only. Authored maps use their own Timing > Round Duration Seconds.")]
        private float _matchDurationSeconds = AuthoritativeMatchServer.DefaultMatchDurationSeconds;
        [SerializeField, Min(0f), Tooltip("Seconds after a hit or grab that the server may award ring-out credit.")]
        private float _killCreditWindowSeconds = 10f;

        [Header("Client Presentation")]
        [SerializeField] private MatchManager _matchManager = null;
        [SerializeField] private ArenaMapLoader _mapLoader = null;
        [SerializeField] private LocalParticipantSpawner _participantSpawner = null;
        [SerializeField] private LocalSpectatorController _spectatorController = null;
        [SerializeField] private LobbyHudView _lobbyHud = null;
        [SerializeField] private MatchCountdownView _countdownView = null;
        [SerializeField] private SpectatorHudView _spectatorHud = null;
        [SerializeField] private LobbyDailyQuestHudView _dailyQuestHud = null;
        [SerializeField] private GameplayAbilityHudView _abilityHud = null;
        [SerializeField] private KillFeedHudView _killFeedHud = null;
        [SerializeField] private CatPlayerCombat _playerCombat = null;

        private readonly bool[] _fallenThisStep = new bool[AuthoritativeMatchServer.MaximumLobbyMembers];
        private AuthoritativeMatchServer _server;
        private DailyQuestService _dailyQuests;
        private IEventBus _eventBus;
        private IUIService _uiService;
        private MatchAssignment _visibleAssignment;
        private string _visibleMapName = string.Empty;
        private bool _roundPresentationActive;
        private bool _inLobby;
        private int _lastRoundSecond;
        private string _roundGoal;
        private bool _closingPhase;
        private PlazaSocial _social;
        private int _localRingOuts;
        private bool _localPlayerActiveInRound;
        private bool _mapPreparationFailed;
        private float _nextDailyResetCheck;
        private MapInteractionHudView _mapInteractionHud;
        private PirateCannonController _mapCannons;
        private RocketRoundController _mapRocket;
        private MatchPhaseHudView _phaseHud;
        private ArenaMapRuntime _phaseMap;
        private IClock _roundClock;
        private int _roundNumber;
        private bool _standoffShown;
        private int _initialContenders;
        private int _readySecond = -1;
        private CinemachineCameraDirector _cameraDirector;

        /// <summary>Raised for a platform-specific friend invitation adapter.</summary>
        public event Action InviteFriendsRequested;

        /// <summary>Gets the local server used by the current offline test slice.</summary>
        public AuthoritativeMatchServer Server => _server;

        private void Start()
        {
            ResolveHudReferences();
            _cameraDirector = FindAnyObjectByType<CinemachineCameraDirector>();
            _playerCombat ??= FindAnyObjectByType<CatPlayerCombat>(FindObjectsInactive.Include);
            _killFeedHud ??= FindAnyObjectByType<KillFeedHudView>(FindObjectsInactive.Include);
            _killFeedHud ??= gameObject.AddComponent<KillFeedHudView>();
            if (!ValidateDependencies())
            {
                enabled = false;
                return;
            }

            if (!ServiceRegistry.TryGet(out _uiService))
            {
                _uiService = FindAnyObjectByType<UIManager>(FindObjectsInactive.Include);
            }

            ServiceRegistry.TryGet(out _eventBus);

            var hudCanvas = ResolveHudCanvas();
            if (hudCanvas == null)
            {
                Debug.LogError("The game HUD could not resolve PawArenaCanvas.", this);
                enabled = false;
                return;
            }

            if (!_spectatorHud.Initialize(hudCanvas))
            {
                Debug.LogError("Spectator HUD could not bind or build its presentation.", this);
                enabled = false;
                return;
            }

            if (!_abilityHud.Initialize(hudCanvas))
            {
                Debug.LogError("Gameplay ability HUD could not bind or build its presentation.", this);
                enabled = false;
                return;
            }

            if (!_dailyQuestHud.Initialize(hudCanvas))
            {
                Debug.LogError("Daily Quest HUD could not bind or build its complete panel.", this);
                enabled = false;
                return;
            }

            if (!_killFeedHud.Initialize())
            {
                Debug.LogError("Kill feed HUD could not bind or build its presentation.", this);
                enabled = false;
                return;
            }

            var members = CreateLobbyMembers();
            _phaseHud = gameObject.AddComponent<MatchPhaseHudView>();
            var phaseCanvas = _countdownView.GetComponentInParent<Canvas>();
            _phaseHud.Initialize(phaseCanvas != null ? phaseCanvas.rootCanvas.transform : null, _countdownView.transform);
            if (!_mapCatalog.TryValidate(out var catalogError))
            {
                Debug.LogError($"Map catalog is not ready: {catalogError}", this);
                enabled = false;
                return;
            }
            var mapRules = CreateMapRules();
            var clock = ServiceRegistry.TryGet<IClock>(out var registeredClock)
                ? registeredClock
                : new SystemClock();
            var wallet = ServiceRegistry.TryGet<IWalletService>(out var registeredWallet)
                ? registeredWallet
                : new WalletService(clock);
            _roundClock = clock;
            _dailyQuests = new DailyQuestService(clock, wallet, LocalPlayerId);
            _server = new AuthoritativeMatchServer(
                clock,
                members,
                mapRules,
                Environment.TickCount,
                TimeSpan.FromSeconds(_returnToLobbyDelaySeconds),
                TimeSpan.FromSeconds(_matchDurationSeconds),
                TimeSpan.FromSeconds(_nextMatchSelectionDelaySeconds));
            foreach (var map in _mapCatalog.Ranked)
            {
                if (map && map.EnabledForMatchmaking && map.TryValidate(out _)) _server.RegisterRankedMap(map.ToRule());
            }
            _server.MatchScheduled += HandleMatchScheduled;
            _server.ModeVoteStateChanged += HandleModeVoteStateChanged;
            _server.MatchCancelled += HandleMatchCancelled;
            _server.MatchStartAuthorized += HandleMatchStartAuthorized;
            _server.MatchPreparationAuthorized += HandleMatchPreparationAuthorized;
            _server.ParticipantEliminated += HandleParticipantEliminated;
            _server.MatchResolved += HandleMatchResolved;
            _server.LobbyReturnAuthorized += HandleLobbyReturnAuthorized;
            _server.NextMatchSelectionAuthorized += HandleNextMatchSelectionAuthorized;
            _matchManager.CountdownChanged += HandleCountdownChanged;
            _matchManager.SpawnRequested += HandleSpawnRequested;
            _countdownView.ModeVoteRequested += HandleModeVoteRequested;
            if (_uiService != null)
            {
                _uiService.ScreenChanged += HandleScreenChanged;
                _countdownView.SetEmoteWheelOpen(_uiService.CurrentScreen == UIScreenId.Emote);
            }
            _spectatorController.TargetChanged += HandleSpectatorTargetChanged;
            _spectatorHud.PreviousRequested += HandleSpectatorPreviousRequested;
            _spectatorHud.NextRequested += HandleSpectatorNextRequested;
            _spectatorHud.StopRequested += HandleStopSpectatingRequested;
            _spectatorHud.InviteRequested += HandleInviteFriendsRequested;
            _dailyQuestHud.InviteRequested += HandleInviteFriendsRequested;
            _dailyQuestHud.QuestRequested += HandleDailyQuestRequested;
            _dailyQuests.Changed += RefreshDailyQuestHud;
            _playerCombat.AbilityChanged += HandleAbilityChanged;
            _lobbyHud.AfkChanged += HandleAfkChanged;
            _spectatorHud.Hide();
            _abilityHud.Hide();
            _killFeedHud.ClearAndHide();
            _dailyQuestHud.SetVisible(true);
            RefreshDailyQuestHud();

            if (!_participantSpawner.TrySpawnLobby(_server.Members, _mapLoader.LobbySpawnPoints))
            {
                Debug.LogError("The local lobby participants could not be spawned.", this);
                enabled = false;
                return;
            }

            EnterLobby();
            _server.TryScheduleMatch();
            if (_uiService is UIManager navigation && ServiceRegistry.TryGet<IProfileService>(out var current) &&
                current is ProfileService local && ServiceRegistry.TryGet<IItemCatalog>(out var catalog) && catalog is ItemCatalog items)
            {
                _social = gameObject.AddComponent<PlazaSocial>();
                _social.Initialize(this, navigation, local, items, _mapCatalog);
            }
        }

        private void EnterLobby()
        {
            _inLobby = true;
            _playerCombat.SetAbilitiesEnabled(false);
            _abilityHud.Hide();
        }

        private void Update()
        {
            _server?.Tick();
            if (_server != null && _server.IsReadyCountdown)
            {
                double remaining = (_server.GameplayStartsAtUtc.Value - _roundClock.UtcNow).TotalSeconds;
                _cameraDirector.SetReadyProgress(1 - (float)remaining / AuthoritativeMatchServer.ReadyCountdownSeconds);
                var seconds = Math.Max(1, (int)Math.Ceiling(remaining));
                if (seconds != _readySecond)
                {
                    _readySecond = seconds;
                    _phaseHud?.ShowCountdown(_roundNumber + 1, _visibleMapName, seconds);
                }
            }
            if (_dailyQuests != null && Time.unscaledTime >= _nextDailyResetCheck)
            {
                _nextDailyResetCheck = Time.unscaledTime + 30f;
                _dailyQuests.RefreshDailyReset();
            }

            var struggling = (_inLobby || _localPlayerActiveInRound) && _playerCombat != null && _playerCombat.IsHeld;
            _abilityHud.ShowStruggle(struggling ? _playerCombat.StruggleCount : -1,
                struggling ? _playerCombat.StruggleGoal : 0);
            if (_localPlayerActiveInRound && _playerCombat != null)
            {
                _abilityHud.SetCooldown(
                    _playerCombat.SelectedCooldownNormalized,
                    _playerCombat.SelectedCooldown);
            }
        }

        private void LateUpdate()
        {
            if (_mapInteractionHud != null)
            {
                if (_mapRocket != null)
                {
                    var rocketVisible = _roundPresentationActive && _localPlayerActiveInRound;
                    _mapInteractionHud.PresentSeat(rocketVisible && _mapRocket.CanSit, rocketVisible && _mapRocket.IsLocalSeated);
                }
                else
                {
                var visible = _roundPresentationActive && _localPlayerActiveInRound && _mapCannons != null;
                _mapInteractionHud.Present(visible && _mapCannons.CanInteract,
                    visible && _mapCannons.IsControlling, visible ? _mapCannons.Cooldown : 0);
                }
            }
            if (_roundPresentationActive)
            {
                EvaluateAuthoritativeRingOuts();
                PresentRoundPhases();
            }
        }

        private void OnDestroy()
        {
            if (_participantSpawner != null && _server != null && (_server.IsReadyCountdown || _server.ReturnToLobbyAtUtc.HasValue))
            {
                _participantSpawner.SetReadyHold(false);
            }
            UnbindPhaseMap();
            if (_server != null)
            {
                _server.MatchScheduled -= HandleMatchScheduled;
                _server.ModeVoteStateChanged -= HandleModeVoteStateChanged;
                _server.MatchCancelled -= HandleMatchCancelled;
                _server.MatchStartAuthorized -= HandleMatchStartAuthorized;
                _server.MatchPreparationAuthorized -= HandleMatchPreparationAuthorized;
                _server.ParticipantEliminated -= HandleParticipantEliminated;
                _server.MatchResolved -= HandleMatchResolved;
                _server.LobbyReturnAuthorized -= HandleLobbyReturnAuthorized;
                _server.NextMatchSelectionAuthorized -= HandleNextMatchSelectionAuthorized;
            }

            if (_matchManager != null)
            {
                _matchManager.CountdownChanged -= HandleCountdownChanged;
                _matchManager.SpawnRequested -= HandleSpawnRequested;
            }

            if (_uiService != null) { _uiService.ScreenChanged -= HandleScreenChanged; }
            if (_countdownView != null)
            {
                _countdownView.ModeVoteRequested -= HandleModeVoteRequested;
            }

            if (_spectatorController != null)
            {
                _spectatorController.TargetChanged -= HandleSpectatorTargetChanged;
            }

            if (_spectatorHud != null)
            {
                _spectatorHud.PreviousRequested -= HandleSpectatorPreviousRequested;
                _spectatorHud.NextRequested -= HandleSpectatorNextRequested;
                _spectatorHud.StopRequested -= HandleStopSpectatingRequested;
                _spectatorHud.InviteRequested -= HandleInviteFriendsRequested;
            }

            if (_dailyQuestHud != null)
            {
                _dailyQuestHud.InviteRequested -= HandleInviteFriendsRequested;
                _dailyQuestHud.QuestRequested -= HandleDailyQuestRequested;
            }

            if (_dailyQuests != null)
            {
                _dailyQuests.Changed -= RefreshDailyQuestHud;
            }

            if (_playerCombat != null)
            {
                _playerCombat.AbilityChanged -= HandleAbilityChanged;
            }

            if (_lobbyHud != null)
            {
                _lobbyHud.AfkChanged -= HandleAfkChanged;
            }
        }

        private void OnValidate()
        {
            if (!float.IsFinite(_returnToLobbyDelaySeconds) || _returnToLobbyDelaySeconds < 0f)
            {
                _returnToLobbyDelaySeconds = AuthoritativeMatchServer.DefaultResultsDisplaySeconds;
            }

            if (!float.IsFinite(_matchDurationSeconds) || _matchDurationSeconds < 1f)
            {
                _matchDurationSeconds = AuthoritativeMatchServer.DefaultMatchDurationSeconds;
            }

            if (!float.IsFinite(_nextMatchSelectionDelaySeconds) ||
                _nextMatchSelectionDelaySeconds < 0f)
            {
                _nextMatchSelectionDelaySeconds =
                    AuthoritativeMatchServer.DefaultNextMatchSelectionDelaySeconds;
            }

            if (!float.IsFinite(_killCreditWindowSeconds) || _killCreditWindowSeconds < 0f)
            {
                _killCreditWindowSeconds = 10f;
            }
        }

        private List<LobbyMember> CreateLobbyMembers()
        {
            return new List<LobbyMember>(1)
            {
                new(LocalPlayerId, false)
            };
        }

        private List<ArenaMapRule> CreateMapRules()
        {
            var rules = new List<ArenaMapRule>(_mapCatalog.Maps.Count);
            for (var index = 0; index < _mapCatalog.Maps.Count; index++)
            {
                var definition = _mapCatalog.Maps[index];
                if (definition != null && definition.EnabledForMatchmaking)
                {
                    rules.Add(definition.ToRule());
                }
            }

            return rules;
        }

        private void HandleMatchScheduled(MatchAssignment assignment)
        {
            UnbindPhaseMap();
            _phaseHud?.Hide();
            _mapPreparationFailed = false;
            _localPlayerActiveInRound = false;
            _spectatorController.StopSpectating();
            _spectatorHud.Hide();
            _abilityHud.Hide();
            _killFeedHud.ClearAndHide();
            _dailyQuestHud.SetVisible(true);
            _visibleAssignment = assignment;
            _visibleMapName = _mapCatalog.TryGet(assignment.MapId, out var definition)
                ? definition.DisplayName
                : assignment.MapId;
            // Selection/voting is lobby-only. Do not instantiate the chosen arena until entry is authorized.

            if (!_participantSpawner.TrySpawnLobby(assignment, _mapLoader.LobbySpawnPoints))
            {
                Debug.LogError("The server-selected lobby roster could not be presented.", this);
                AbortMapPreparation(assignment);
                return;
            }

            EnterLobby();
            if (!_matchManager.TryBeginCountdown(assignment))
            {
                Debug.LogError("Client could not enter the authoritative countdown.", this);
                AbortMapPreparation(assignment);
            }
        }

        private void HandleModeVoteStateChanged(MatchModeVoteState voteState)
        {
            if (voteState == null)
            {
                return;
            }

            _visibleAssignment = voteState.Assignment;
            if (_mapCatalog.TryGet(_visibleAssignment.MapId, out var map)) _visibleMapName = map.DisplayName;
            HandleCountdownChanged(Mathf.CeilToInt(_matchManager.CountdownRemaining));
        }

        private void HandleMatchCancelled()
        {
            _readySecond = -1;
            _participantSpawner.SetReadyHold(false);
            _participantSpawner.SetAbilitiesEnabled(false);
            UnbindPhaseMap();
            _phaseHud?.Hide();
            _visibleAssignment = null;
            _visibleMapName = string.Empty;
            _roundPresentationActive = false;
            _localPlayerActiveInRound = false;
            _spectatorController.StopSpectating();
            _spectatorHud.Hide();
            _abilityHud.Hide();
            _killFeedHud.ClearAndHide();
            _dailyQuestHud.SetVisible(true);
            _mapLoader.UnloadGameplayMap();
            _matchManager.TryCancelStart();
            if (!_participantSpawner.TrySpawnLobby(_server.Members, _mapLoader.LobbySpawnPoints))
            {
                Debug.LogError("Could not restore lobby actors after cancelling map preparation.", this);
            }
            EnterLobby();
            ShowUnavailableMatch();
        }

        private void AbortMapPreparation(MatchAssignment assignment)
        {
            _mapPreparationFailed = true;
            _server.TryAbortMatchStart(assignment.MatchId);
        }

        private void ShowUnavailableMatch()
        {
            if (_mapPreparationFailed) { _countdownView.ShowMapUnavailable(); }
            else { _countdownView.Hide(); }
        }

        private void HandleMatchPreparationAuthorized(MatchAssignment assignment)
        {
            if (!_matchManager.TryAuthorizeSpawn(assignment))
            {
                Debug.LogError("Client rejected a valid server start authorization.", this);
                AbortMapPreparation(assignment);
            }
        }

        private void HandleSpawnRequested(MatchAssignment assignment)
        {
            _inLobby = false;
            _localRingOuts = 0;
            // Create the arena and place its roster together, before starting the in-map ready countdown.
            if (!_mapLoader.TryLoad(assignment.MapId, out var spawnPoints) ||
                !_participantSpawner.TrySpawnMatch(assignment, spawnPoints))
            {
                Debug.LogError("The authoritative match could not be presented locally.", this);
                AbortMapPreparation(assignment);
                return;
            }

            _playerCombat.AllowTestCycle = _mapLoader.CurrentMap.MapId == "combat-test";
            _participantSpawner.SetAbilitiesEnabled(_server.Ranked || _mapLoader.CurrentMap.EnableAllAbilities);
            if (_server.Ranked && _social != null) _social.BeginRanked(_playerCombat);

            _participantSpawner.SetReadyHold(true);
            Transform localPlayer = null;
            for (var i = 0; i < _participantSpawner.Actors.Count; i++)
            {
                var actor = _participantSpawner.Actors[i];
                if (actor.PlayerId == LocalPlayerId) { localPlayer = actor.Transform; break; }
            }
            if (_cameraDirector == null || !_cameraDirector.PrepareMatchView(localPlayer))
            {
                Debug.LogError("Could not prepare the in-map camera before the ready countdown.", this);
                AbortMapPreparation(assignment);
                return;
            }
            _uiService?.CloseAll();
            _countdownView.Hide();
            _dailyQuestHud.SetVisible(false);
            _abilityHud.ShowGameplayLayout();
            _readySecond = -1;
            if (!_server.TryConfirmMatchPrepared(assignment.MatchId))
            {
                AbortMapPreparation(assignment);
                return;
            }
            // Show 3 in this same spawn frame; subsequent seconds follow the server's GO deadline.
            _roundGoal = RoundGoal(assignment);
            _phaseHud.BindRoster(assignment, LocalPlayerId, _social ? _social.MatchPortrait : null,
                _mapCatalog.TryGet(assignment.MapId, out var settings) && settings.ShowRoundStatus);
            _lastRoundSecond = int.MaxValue;
            _closingPhase = false;
            _phaseHud.SetRoundStatus(assignment.Participants.Count, assignment.Participants.Count, -1, _roundGoal);
            _readySecond = AuthoritativeMatchServer.ReadyCountdownSeconds;
            _phaseHud?.ShowCountdown(_roundNumber + 1, _visibleMapName, _readySecond);
        }

        private void HandleMatchStartAuthorized(MatchAssignment assignment)
        {
            if (!_matchManager.TryBeginPlaying())
            {
                Debug.LogError("Client could not enter the playing state after spawning.", this);
                AbortMapPreparation(assignment);
                return;
            }

            _participantSpawner.SetReadyHold(false);
            _readySecond = -1;
            _phaseMap = _mapLoader.CurrentMap;
            if (_phaseMap != null)
            {
                _phaseMap.MilestoneReached += HandleMapMilestone;
                _phaseMap.ObjectiveCompleted += HandleMapObjective;
            }
            _standoffShown = false;
            _initialContenders = CountContenders(assignment.Mode);
            _phaseHud?.ShowGo(++_roundNumber, _visibleMapName);
            _mapLoader.CurrentMap?.BeginRound(assignment, _participantSpawner.Actors, LocalPlayerId);
            _mapCannons = _mapLoader.CurrentMap != null ? _mapLoader.CurrentMap.GetComponent<PirateCannonController>() : null;
            _mapRocket = _mapLoader.CurrentMap != null ? _mapLoader.CurrentMap.GetComponent<RocketRoundController>() : null;
            if ((_mapCannons != null || _mapRocket != null) && _mapInteractionHud == null)
            {
                _mapInteractionHud = gameObject.AddComponent<MapInteractionHudView>();
                var canvas = _countdownView.GetComponentInParent<Canvas>();
                _mapInteractionHud.Initialize(canvas != null ? canvas.rootCanvas.transform : null);
            }
            _roundPresentationActive = true;
            _localPlayerActiveInRound = true;
            _uiService?.CloseAll();
            _countdownView.Hide();
            _spectatorHud.Hide();
            _killFeedHud.ClearAndHide();
            _killFeedHud.SetVisible(true);
            _dailyQuestHud.SetVisible(false);
            ShowSelectedAbility();
        }

        private void HandleParticipantEliminated(MatchElimination elimination)
        {
            _phaseHud.MarkOut(elimination.PlayerId);
            _mapLoader.CurrentMap?.ReleaseParticipant(elimination.PlayerId);
            if (elimination.HasAttacker && elimination.AttackerId == LocalPlayerId && elimination.PlayerId != LocalPlayerId)
            {
                _localRingOuts++;
                _playerCombat.GetComponent<CatCosmetics>()?.PlayEffect(EffectTriggerType.Kill);
            }
            _killFeedHud.ShowElimination(
                FormatPlayerName(elimination.AttackerId),
                FormatPlayerName(elimination.PlayerId),
                elimination.HasAttacker,
                elimination.Cause);
            _eventBus?.Publish(new RingOutConfirmedEvent(
                elimination.PlayerId,
                elimination.AttackerId,
                elimination.Cause));

            if (!_participantSpawner.TryReturnToLobby(
                    elimination.PlayerId,
                    _mapLoader.LobbySpawnPoints,
                    elimination.EliminationOrder - 1))
            {
                Debug.LogError($"Could not return '{elimination.PlayerId}' to MainLobby.", this);
            }

            if (string.Equals(elimination.PlayerId, LocalPlayerId, StringComparison.Ordinal))
            {
                _localPlayerActiveInRound = false;
                _abilityHud.Hide();
                _dailyQuestHud.SetVisible(true);
                if (!_matchManager.TryBeginSpectating())
                {
                    Debug.LogError("Client could not enter spectator flow after elimination.", this);
                }

                _spectatorController.BeginSpectating(_participantSpawner.Actors);
            }
            else if (_spectatorController.IsSpectating)
            {
                _spectatorController.RefreshTarget();
            }

            RefreshSpectatorHud(elimination.ActiveCount);
        }

        private void HandleMatchResolved(MatchResult result)
        {
            _phaseHud?.Hide();
            _mapLoader.CurrentMap?.EndRound();
            _participantSpawner.SetReadyHold(true);
            _roundPresentationActive = false;
            _localPlayerActiveInRound = false;
            _spectatorHud.Hide();
            _abilityHud.ShowWatchLayout();
            _dailyQuestHud.SetVisible(false);
            if (_server.CurrentRound != null && _server.CurrentRound.TryGetState(LocalPlayerId, out _))
            {
                if (result.IsWinner(LocalPlayerId))
                { _playerCombat.GetComponent<CatCosmetics>()?.PlayEffect(EffectTriggerType.Win); }
                if (ServiceRegistry.TryGet<IProfileService>(out var profile))
                {
                    if (_server.Ranked && _social != null) _social.ResolveRanked(result, _visibleAssignment);
                    profile.RecordMatchResult(result.IsWinner(LocalPlayerId), _localRingOuts);
                    try { profile.Save(); }
                    catch (Exception error)
                    {
                        Debug.LogWarning($"Could not save plaza records. {error.Message}", this);
                    }
                }
                _dailyQuests.ReportMatch(result.IsWinner(LocalPlayerId), HasHumanFriend(_visibleAssignment));
                _eventBus?.Publish(new MatchEndedEvent(result));
            }
            if (!_matchManager.TryResolveMatch() || !_matchManager.TryShowResults())
            {
                Debug.LogError("Client could not enter match results after server resolution.", this);
            }

            if (result.IsDraw)
            {
                _countdownView.ShowDraw();
                return;
            }

            _spectatorController.FollowWinner(result.WinnerId);
            if (result.WinReason == MatchWinReason.ObjectiveCompleted)
            {
                var names = new string[result.ObjectiveWinners.Count];
                for (var i = 0; i < names.Length; i++) { names[i] = FormatPlayerName(result.ObjectiveWinners[i]); }
                _countdownView.ShowObjectiveWinners(string.Join(", ", names), result.IsWinner(LocalPlayerId));
            }
            else if (result.HasWinningTeam)
            {
                _countdownView.ShowTeamWinner(result.WinningTeamIndex, result.IsWinner(LocalPlayerId));
            }
            else
            {
                _countdownView.ShowWinner(FormatPlayerName(result.WinnerId), result.IsWinner(LocalPlayerId));
            }
        }

        private void HandleLobbyReturnAuthorized()
        {
            UnbindPhaseMap();
            _phaseHud?.Hide();
            _visibleAssignment = null;
            _visibleMapName = string.Empty;
            _roundPresentationActive = false;
            _localPlayerActiveInRound = false;
            _spectatorHud.Hide();
            _abilityHud.Hide();
            _killFeedHud.ClearAndHide();
            _dailyQuestHud.SetVisible(true);
            _participantSpawner.SetAbilitiesEnabled(false);
            _participantSpawner.SetReadyHold(false);

            if (!_matchManager.TryResetToLobby())
            {
                Debug.LogError("Client could not return to the lobby after match results.", this);
            }

            _spectatorController.StopSpectating();
            if (!_participantSpawner.TrySpawnLobby(_server.Members, _mapLoader.LobbySpawnPoints))
            {
                Debug.LogError("Lobby participants could not be restored after match results.", this);
                return;
            }

            _mapLoader.UnloadGameplayMap();
            _countdownView.Hide();
            EnterLobby();
        }

        private void HandleNextMatchSelectionAuthorized()
        {
            if (!_server.TryScheduleMatch())
            {
                _mapLoader.UnloadGameplayMap();
                ShowUnavailableMatch();
            }
        }

        private void HandleScreenChanged(UIScreenId previous, UIScreenId current)
        {
            if (previous == UIScreenId.Emote || current == UIScreenId.Emote)
            {
                _countdownView.SetEmoteWheelOpen(current == UIScreenId.Emote);
            }
        }

        private void HandleCountdownChanged(int seconds)
        {
            if (_visibleAssignment == null || _matchManager.CurrentState != MatchState.Countdown)
            {
                return;
            }

            if (_mapCatalog.TryGet(_visibleAssignment.MapId, out var definition))
            {
                _countdownView.ShowCountdown(
                    _visibleMapName,
                    definition.Thumbnail,
                    definition.ThumbnailTint,
                    _visibleAssignment.Participants.Count,
                    seconds,
                    !_server.Ranked && definition.ShowModeSelection,
                    _visibleAssignment.Mode,
                    _server.CurrentModeVoteState?.AvailableModes ?? definition.SupportedModes,
                    _server.CurrentModeVoteState);
                return;
            }

            _countdownView.ShowCountdown(_visibleMapName, _visibleAssignment.Participants.Count, seconds);
        }

        private void PresentRoundPhases()
        {
            if (!_roundPresentationActive || _phaseMap == null || !_phaseMap.HasRoundStarted) { return; }
            if (_server.GameplayStartsAtUtc.HasValue)
            {
                _phaseMap.AdvanceTimeline((_roundClock.UtcNow - _server.GameplayStartsAtUtc.Value).TotalSeconds);
            }
            if (!_roundPresentationActive || _server.CurrentRound == null) { return; }
            int seconds = _server.MatchEndsAtUtc.HasValue
                ? (int)Math.Ceiling(_server.MatchTimeRemaining.TotalSeconds) : -1;
            var map = _phaseMap;
            bool rocket = _mapRocket != null;
            int alive = _server.CurrentRound.ActiveCount;
            int contenders = _standoffShown || rocket ? 0 : CountContenders(map.Assignment.Mode);
            if (!_standoffShown && _initialContenders > 2 && contenders == 2 && !rocket)
            {
                _standoffShown = true;
                if (!map.IsSuddenDeath && !_closingPhase)
                {
                    _phaseHud.ShowPhase(map.Assignment.Mode == MatchMode.Solos ? "Final showdown" : "Last two teams", false);
                }
            }
            if (seconds > 0 && seconds <= 10 && _lastRoundSecond > 10 && !rocket)
            {
                _closingPhase = true;
                _phaseHud.ShowPhase("Final 10 seconds", false);
            }
            if (!rocket && seconds > 0 && seconds <= 5 && seconds != _lastRoundSecond)
            {
                _phaseHud.ShowFinalSecond(seconds);
            }
            _lastRoundSecond = seconds;
            string status = map.IsSuddenDeath ? "Sudden Death"
                : _standoffShown ? "Final showdown" : _roundGoal;
            if (rocket && _mapRocket.IsLocalSeated) { status = "Hold your seat until launch"; }
            _phaseHud.SetRoundStatus(alive, map.Assignment.Participants.Count, rocket ? -1 : seconds, status);
            _phaseHud.SetWarning(map.WarningMilestone?.DisplayName, map.WarningSeconds);
        }

        private static string RoundGoal(MatchAssignment assignment)
        {
            string mode = assignment.Mode switch
            {
                MatchMode.Solos => "Solo",
                MatchMode.Duos => "Duo",
                MatchMode.Teams => "Teams",
                _ => "Squads"
            };
            string goal = assignment.MapId switch
            {
                "rocket" => "Secure a seat before launch",
                "cauldron" => "Avoid the falling tiles",
                "pirate-ships" => "Sink the rival crew",
                "the-grinder" => "Avoid the grinders",
                "water-tower" => "Stay above the water",
                "boxing-ring" => "Knock rivals out of the ring",
                _ => assignment.Mode == MatchMode.Solos ? "Last cat standing" : "Last team standing"
            };
            return $"{mode}  ·  {goal}";
        }

        private int CountContenders(MatchMode mode)
        {
            var actors = _participantSpawner.Actors;
            var count = 0;
            for (var i = 0; i < actors.Count; i++)
            {
                if (actors[i].IsEliminated) { continue; }
                var counted = false;
                if (mode != MatchMode.Solos)
                {
                    for (var j = 0; j < i; j++)
                    {
                        if (!actors[j].IsEliminated && actors[j].TeamIndex == actors[i].TeamIndex) { counted = true; break; }
                    }
                }
                if (!counted) { count++; }
            }
            return count;
        }

        private void HandleMapMilestone(MapTimelineMilestone milestone) =>
            _phaseHud?.ShowPhase(milestone.DisplayName, milestone.IsSuddenDeath);

        private void UnbindPhaseMap()
        {
            if (_phaseMap != null)
            {
                _phaseMap.MilestoneReached -= HandleMapMilestone;
                _phaseMap.ObjectiveCompleted -= HandleMapObjective;
            }
            _phaseMap = null;
        }

        private void HandleMapObjective(System.Collections.Generic.IReadOnlyList<string> winners)
        {
            if (_phaseMap?.Assignment != null)
            { _server.TryCompleteObjective(_phaseMap.Assignment.MatchId, winners); }
        }

        private void HandleAfkChanged(bool isAfk)
        {
            _server?.SetMemberAfk(LocalPlayerId, isAfk);
        }

        private void HandleModeVoteRequested(MatchMode mode)
        {
            _server?.TrySubmitModeVote(LocalPlayerId, mode);
        }

        private void HandleSpectatorTargetChanged(string playerId)
        {
            RefreshSpectatorHud(_server?.CurrentRound?.ActiveCount ?? 0);
        }

        private void HandleSpectatorPreviousRequested()
        {
            if (_spectatorController.IsSpectating)
            {
                _spectatorController.TrySelectPrevious();
                return;
            }

            TryResumeSpectating(-1);
        }

        private void HandleSpectatorNextRequested()
        {
            if (_spectatorController.IsSpectating)
            {
                _spectatorController.TrySelectNext();
                return;
            }

            TryResumeSpectating(1);
        }

        private void HandleStopSpectatingRequested()
        {
            _spectatorController.PauseSpectating();
            RefreshSpectatorHud(_server?.CurrentRound?.ActiveCount ?? 0);
        }

        private void HandleInviteFriendsRequested() => InviteFriendsRequested?.Invoke();

        private void HandleDailyQuestRequested(DailyQuestId questId)
        {
            if (_dailyQuests == null ||
                _dailyQuests.TryClaim(questId) != DailyQuestClaimResult.Success)
            {
                return;
            }

            if (!ServiceRegistry.TryGet<IProfileService>(out var profile))
            {
                return;
            }

            try
            {
                profile.Save();
            }
            catch (Exception exception)
            {
                Debug.LogWarning($"Daily Quest reward was granted but profile save failed: {exception.Message}", this);
            }
        }

        private void HandleAbilityChanged(CatCombatAbility ability) => ShowSelectedAbility();

        private void RefreshDailyQuestHud()
        {
            if (_dailyQuests == null || _dailyQuestHud == null)
            {
                return;
            }

            _dailyQuestHud.SetQuestProgress(_dailyQuests.GetProgress(DailyQuestId.PlayMatches));
            _dailyQuestHud.SetQuestProgress(_dailyQuests.GetProgress(DailyQuestId.WinMatches));
            _dailyQuestHud.SetQuestProgress(_dailyQuests.GetProgress(DailyQuestId.PlayWithFriend));
            _dailyQuestHud.SetResetAtUtc(_dailyQuests.ResetAtUtc);
        }

        private void RefreshSpectatorHud(int activeCount)
        {
            if (!CanLocalPlayerSpectate(activeCount))
            {
                _spectatorHud.Hide();
                return;
            }

            if (!_spectatorController.IsSpectating ||
                string.IsNullOrEmpty(_spectatorController.CurrentTargetId))
            {
                _abilityHud.Hide();
                _dailyQuestHud.SetVisible(true);
                _spectatorHud.ShowAvailable();
                return;
            }

            _abilityHud.ShowWatchLayout();
            _dailyQuestHud.SetVisible(false);
            _spectatorHud.Show(
                FormatPlayerName(_spectatorController.CurrentTargetId),
                activeCount > 1,
                1);
        }

        private bool CanLocalPlayerSpectate(int activeCount)
        {
            return _roundPresentationActive && activeCount > 0 &&
                   _server?.CurrentRound != null &&
                   _server.CurrentRound.TryGetState(LocalPlayerId, out var state) &&
                   state == ParticipantRoundState.Eliminated;
        }

        private void TryResumeSpectating(int direction)
        {
            var activeCount = _server?.CurrentRound?.ActiveCount ?? 0;
            if (!CanLocalPlayerSpectate(activeCount))
            {
                _spectatorHud.Hide();
                return;
            }

            if (_spectatorController.ResumeSpectating(direction) ||
                _spectatorController.BeginSpectating(_participantSpawner.Actors))
            {
                RefreshSpectatorHud(activeCount);
            }
        }

        private void ShowSelectedAbility()
        {
            if (_playerCombat == null || !_playerCombat.AbilitiesEnabled ||
                !_localPlayerActiveInRound)
            {
                return;
            }

            ItemDefinition item = null;
            if (ServiceRegistry.TryGet<IItemCatalog>(out var service) && service is ItemCatalog catalog)
            { catalog.TryGetDefinition(AbilityRoster.ItemId(_playerCombat.SelectedAbility), out item); }
            _abilityHud.ShowAbility(
                (int)_playerCombat.SelectedAbility,
                item != null ? item.DisplayName : FormatAbilityName(_playerCombat.SelectedAbility),
                _playerCombat.SelectedCooldownNormalized,
                _playerCombat.SelectedCooldown, item != null ? item.Icon : null);
        }

        private static bool HasHumanFriend(MatchAssignment assignment)
        {
            if (assignment == null)
            {
                return false;
            }

            var humanCount = 0;
            for (var index = 0; index < assignment.Participants.Count; index++)
            {
                if (!assignment.Participants[index].IsBot && ++humanCount > 1)
                {
                    return true;
                }
            }

            return false;
        }

        private static string FormatAbilityName(CatCombatAbility ability)
        {
            return ability switch
            {
                CatCombatAbility.NineLives => "Nine Lives",
                CatCombatAbility.FluffUp => "Fluff Up",
                CatCombatAbility.CandyHook => "Candy Cane Hook",
                CatCombatAbility.SnowballCannon => "Snowball Cannon",
                CatCombatAbility.FrostBreath => "Frost Breath",
                CatCombatAbility.BassDrop => "Bass Drop",
                CatCombatAbility.SharkAttack => "Shark Attack",
                CatCombatAbility.WindShurikens => "Wind Shurikens",
                _ => ability.ToString()
            };
        }

        private void EvaluateAuthoritativeRingOuts()
        {
            if (_server?.CurrentRound == null || _server.CurrentRound.IsResolved)
            {
                return;
            }

            var actors = _participantSpawner.Actors;
            var lastToFallIndex = -1;
            var highestFallenY = float.NegativeInfinity;
            for (var index = 0; index < actors.Count; index++)
            {
                var actor = actors[index];
                var hasFallen = !actor.IsEliminated && actor.Transform != null &&
                                _mapLoader.CurrentMap != null && _mapLoader.CurrentMap.ShouldEliminate(actor);
                _fallenThisStep[index] = hasFallen;
                if (hasFallen && actor.Transform.position.y > highestFallenY)
                {
                    highestFallenY = actor.Transform.position.y;
                    lastToFallIndex = index;
                }
            }

            if (lastToFallIndex >= 0)
            {
                for (var index = 0; index < actors.Count; index++)
                {
                    if (_fallenThisStep[index] && index != lastToFallIndex)
                    {
                        TryEliminateActor(actors[index]);
                    }
                }

                TryEliminateActor(actors[lastToFallIndex]);
            }

            _server.TryResolveRound();
        }

        private void TryEliminateActor(LocalMatchActor actor)
        {
            var currentMap = _mapLoader.CurrentMap;
            if (currentMap != null && currentMap.RespawnAfterRingOut)
            {
                currentMap.ReleaseParticipant(actor.PlayerId);
                if (!_participantSpawner.TryRespawnMatchActor(
                        actor.PlayerId,
                        _visibleAssignment,
                        currentMap.SpawnPoints))
                {
                    Debug.LogError($"Could not respawn '{actor.PlayerId}' in the combat test arena.", this);
                }
                return;
            }

            _server.TryEliminate(actor.PlayerId, ResolveRecentAttackerId(actor), RingOutCause);
        }

        private string ResolveRecentAttackerId(LocalMatchActor eliminatedActor)
        {
            var combatant = eliminatedActor?.Combatant;
            var attacker = combatant?.LastAttacker;
            if (attacker == null ||
                Time.unscaledTime - combatant.LastAttackedAt > _killCreditWindowSeconds)
            {
                return string.Empty;
            }

            var actors = _participantSpawner.Actors;
            for (var index = 0; index < actors.Count; index++)
            {
                var candidate = actors[index];
                if (candidate != eliminatedActor && candidate.Combatant == attacker)
                {
                    return candidate.PlayerId;
                }
            }

            return string.Empty;
        }

        private static string FormatPlayerName(string playerId)
        {
            if (playerId == LocalPlayerId) { return "You"; }
            if (string.IsNullOrEmpty(playerId)) { return string.Empty; }
            return RankSeason.IsBot(playerId) ? "Bot " + playerId.Substring("bot-auto-".Length) : playerId;
        }

        private bool ValidateDependencies()
        {
            var isValid = true;
            isValid &= ValidateReference(_mapCatalog, nameof(_mapCatalog));
            isValid &= ValidateReference(_matchManager, nameof(_matchManager));
            isValid &= ValidateReference(_mapLoader, nameof(_mapLoader));
            isValid &= ValidateReference(_participantSpawner, nameof(_participantSpawner));
            isValid &= ValidateReference(_spectatorController, nameof(_spectatorController));
            isValid &= ValidateReference(_lobbyHud, nameof(_lobbyHud));
            isValid &= ValidateReference(_countdownView, nameof(_countdownView));
            isValid &= ValidateReference(_spectatorHud, nameof(_spectatorHud));
            isValid &= ValidateReference(_dailyQuestHud, nameof(_dailyQuestHud));
            isValid &= ValidateReference(_abilityHud, nameof(_abilityHud));
            isValid &= ValidateReference(_killFeedHud, nameof(_killFeedHud));
            isValid &= ValidateReference(_playerCombat, nameof(_playerCombat));
            return isValid;
        }

        private void ResolveHudReferences()
        {
            _lobbyHud ??= FindAnyObjectByType<LobbyHudView>(FindObjectsInactive.Include);
            _countdownView ??= FindAnyObjectByType<MatchCountdownView>(FindObjectsInactive.Include);
            _countdownView ??= CreateRuntimeCountdownView();
        }

        private MatchCountdownView CreateRuntimeCountdownView()
        {
            var canvas = ResolveHudCanvas();
            if (canvas == null)
            {
                Debug.LogError("A Canvas is required to create the match countdown view.", this);
                return null;
            }

            return MatchCountdownView.CreateRuntime(canvas.rootCanvas.transform);
        }

        private Canvas ResolveHudCanvas()
        {
            var canvas = _lobbyHud != null
                ? _lobbyHud.GetComponentInParent<Canvas>(true)
                : null;
            canvas ??= _countdownView != null
                ? _countdownView.GetComponentInParent<Canvas>(true)
                : null;
            canvas ??= FindAnyObjectByType<Canvas>(FindObjectsInactive.Include);
            return canvas != null ? canvas.rootCanvas : null;
        }

        private bool ValidateReference(UnityEngine.Object value, string fieldName)
        {
            if (value != null)
            {
                return true;
            }

            Debug.LogError($"{fieldName} is not assigned.", this);
            return false;
        }
    }
}
