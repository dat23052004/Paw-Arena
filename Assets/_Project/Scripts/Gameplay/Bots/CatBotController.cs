using System;
using System.Collections.Generic;
using PawArena.Core.Match;
using PawArena.Gameplay.Characters;
using PawArena.Gameplay.Combat;
using PawArena.Gameplay.Match;
using UnityEngine;

namespace PawArena.Gameplay.Bots
{
    /// <summary>Turns server-owned decisions into the same locomotion and combat intents used by a player.</summary>
    [DisallowMultipleComponent]
    [RequireComponent(typeof(CatLocomotion), typeof(CatCombatant), typeof(CatPlayerCombat))]
    public sealed class CatBotController : MonoBehaviour
    {
        private static readonly CatCombatAbility[] GeneralAbilities =
        {
            CatCombatAbility.Dash,
            CatCombatAbility.Pounce,
            CatCombatAbility.Anchor,
            CatCombatAbility.Stomp,
            CatCombatAbility.Catnip,
            CatCombatAbility.FluffUp,
            CatCombatAbility.Hairball,
            CatCombatAbility.SharkAttack,
            CatCombatAbility.WindShurikens
        };
        [Header("Dependencies")]
        [SerializeField] private CatLocomotion _motor;
        [SerializeField] private CatCombatant _combatant;
        [SerializeField] private CatPlayerCombat _combat;
        [Header("Awareness")]
        [SerializeField, Min(.05f)] private float _decisionInterval = .12f;
        [SerializeField, Min(.1f)] private float _targetRefreshInterval = .4f;
        [SerializeField, Min(.5f)] private float _engageDistance = .91f;
        [SerializeField, Min(1f)] private float _targetDropDistance = 30f;
        [Header("Navigation")]
        [SerializeField] private LayerMask _navigationMask = ~0;
        [SerializeField, Min(.1f)] private float _edgeLookAhead = .75f;
        [SerializeField, Min(.1f)] private float _groundProbeHeight = .65f;
        [SerializeField, Min(.5f)] private float _groundProbeDepth = 2.5f;
        [SerializeField, Min(.1f)] private float _obstacleDistance = .8f;
        [SerializeField, Min(.1f)] private float _jumpCooldown = 1.1f;
        [Header("Combat")]
        [SerializeField, Min(.1f)] private float _minimumActionInterval = .38f;
        [SerializeField, Min(.1f)] private float _maximumActionInterval = .62f;
        [SerializeField, Min(.1f)] private float _minimumPunchBurstSeconds = .8f;
        [SerializeField, Min(.1f)] private float _maximumPunchBurstSeconds = 1.6f;
        [SerializeField, Min(.5f)] private float _grabHoldSeconds = 3f;
        [SerializeField, Range(0f, 1f)] private float _abilityChance = .12f;
        private IReadOnlyList<LocalMatchActor> _roster;
        private LocalMatchActor _owner;
        private LocalMatchActor _target;
        private BotState _state;
        private bool _decisionEnabled;
        private float _nextDecisionAt;
        private float _nextTargetRefreshAt;
        private float _nextActionAt;
        private float _nextJumpAt;
        private float _attackReleaseAt;
        private float _grabReleaseAt;
        private CatCombatant _struggleAgainst;
        private int _nextAbilityIndex;
        private uint _randomState = 1;
        private BotNavigationSensor _navigation;

        /// <summary>High-level behavior modes used by the bot decision state machine.</summary>
        public enum BotState
        {
            Idle,
            Pursuing,
            Engaging,
            Recovering
        }

        /// <summary>Gets the current high-level decision state.</summary>
        public BotState CurrentState => _state;

        /// <summary>Gets whether authoritative match flow currently permits this bot to act.</summary>
        public bool DecisionEnabled => _decisionEnabled;

        private void Awake()
        {
            _motor ??= GetComponent<CatLocomotion>();
            _combatant ??= GetComponent<CatCombatant>();
            _combat ??= GetComponent<CatPlayerCombat>();
            _navigation = new BotNavigationSensor(
                transform,
                _navigationMask,
                _edgeLookAhead,
                _groundProbeHeight,
                _groundProbeDepth,
                _obstacleDistance);
            SetBotLayer();

            if (_motor == null || _combatant == null || _combat == null)
            {
                Debug.LogError($"{nameof(CatBotController)} has missing gameplay dependencies.", this);
                enabled = false;
            }
        }

        private void OnEnable()
        {
            ResetIntent();
            ChangeState(BotState.Idle);
        }

        private void Update()
        {
            if (!_decisionEnabled || _owner == null || _owner.IsEliminated)
            {
                return;
            }

            var now = Time.time;
            UpdateContinuousCombatIntent(now);
            if (now < _nextDecisionAt)
            {
                return;
            }

            _nextDecisionAt = now + _decisionInterval;
            TickDecision(now);
        }

        private void OnDisable()
        {
            _decisionEnabled = false;
            _owner = null;
            _roster = null;
            _target = null;
            ResetIntent();
            ChangeState(BotState.Idle);
        }

        private void OnValidate()
        {
            _decisionInterval = Mathf.Max(.05f, _decisionInterval);
            _targetRefreshInterval = Mathf.Max(.1f, _targetRefreshInterval);
            _engageDistance = Mathf.Max(.5f, _engageDistance);
            _targetDropDistance = Mathf.Max(_engageDistance, _targetDropDistance);
            _edgeLookAhead = Mathf.Max(.1f, _edgeLookAhead);
            _groundProbeHeight = Mathf.Max(.1f, _groundProbeHeight);
            _groundProbeDepth = Mathf.Max(.5f, _groundProbeDepth);
            _obstacleDistance = Mathf.Max(.1f, _obstacleDistance);
            _jumpCooldown = Mathf.Max(.1f, _jumpCooldown);
            _minimumActionInterval = Mathf.Max(.1f, _minimumActionInterval);
            _maximumActionInterval = Mathf.Max(_minimumActionInterval, _maximumActionInterval);
            _minimumPunchBurstSeconds = Mathf.Max(.1f, _minimumPunchBurstSeconds);
            _maximumPunchBurstSeconds = Mathf.Max(_minimumPunchBurstSeconds, _maximumPunchBurstSeconds);
            _grabHoldSeconds = Mathf.Max(.5f, _grabHoldSeconds);
        }

        /// <summary>Assigns the authoritative actor and read-only roster used for opponent selection.</summary>
        public void Configure(LocalMatchActor owner, IReadOnlyList<LocalMatchActor> roster)
        {
            _owner = owner;
            _roster = roster;
            _target = null;
            _nextAbilityIndex = 0;
            _randomState = CreateSeed(owner?.PlayerId);
            _nextTargetRefreshAt = 0f;
            ResetIntent();
        }

        /// <summary>Starts or stops decisions without disabling presentation and reaction components.</summary>
        public void SetDecisionEnabled(bool decisionEnabled)
        {
            var canEnable = decisionEnabled && isActiveAndEnabled && _owner != null && _roster != null;
            if (_decisionEnabled == canEnable)
            {
                return;
            }

            _decisionEnabled = canEnable;
            _nextDecisionAt = 0f;
            _nextTargetRefreshAt = 0f;
            _nextActionAt = 0f;
            if (!canEnable)
            {
                _target = null;
                ResetIntent();
                ChangeState(BotState.Idle);
            }
        }

        private void TickDecision(float now)
        {
            if (_combatant.Holder != null)
            {
                ChangeState(BotState.Recovering);
                _motor.ClearInput();
                if (_struggleAgainst != _combatant.Holder)
                {
                    _struggleAgainst = _combatant.Holder;
                    ScheduleNextAction(now);
                    return;
                }
                if (now < _nextActionAt) { return; }
                // Give the carrier time to lift even on maps with Hiss enabled.
                if (_combatant.StruggleCount * 2 >= _combatant.Settings.StrugglePresses)
                {
                    TryRequestContextAbility(CatCombatAbility.Hiss, now);
                    if (now < _nextActionAt) { return; }
                }
                _combatant.TryStruggle(_combatant.StruggleCount % 2 == 0 ? Vector2Int.left : Vector2Int.right);
                ScheduleNextAction(now);
                return;
            }
            _struggleAgainst = null;

            if (_combatant.IsKnockedOut)
            {
                TryRequestContextAbility(CatCombatAbility.NineLives, now);
                ChangeState(BotState.Recovering);
                _motor.ClearInput();
                return;
            }

            RefreshTarget(now);
            if (_target == null)
            {
                ChangeState(BotState.Idle);
                ResetIntent();
                return;
            }

            var offset = Vector3.ProjectOnPlane(
                _target.Transform.position - transform.position,
                Vector3.up);
            var distance = offset.magnitude;
            if (offset.sqrMagnitude > .001f && _combat.CanTurn)
            {
                _motor.SubmitFacing(offset);
            }

            if (HandleLinkedCombatPhase(now))
            {
                return;
            }

            if (distance > _engageDistance)
            {
                Pursue(offset, now);
                return;
            }

            Engage(distance, now);
        }

        private bool HandleLinkedCombatPhase(float now)
        {
            switch (_combatant.Phase)
            {
                case CatCombatPhase.Holding:
                    ChangeState(BotState.Engaging);
                    _motor.ClearMovementInput();
                    if (now >= _nextActionAt)
                    {
                        _combat.RequestLift();
                        ScheduleNextAction(now);
                    }
                    return true;
                case CatCombatPhase.Lifting:
                case CatCombatPhase.Throwing:
                    ChangeState(BotState.Engaging);
                    _motor.ClearMovementInput();
                    return true;
                case CatCombatPhase.Carrying:
                    ChangeState(BotState.Engaging);
                    _motor.ClearMovementInput();
                    if (now >= _nextActionAt)
                    {
                        _combat.RequestAttack();
                        ScheduleNextAction(now);
                    }
                    return true;
                case CatCombatPhase.Held:
                case CatCombatPhase.Carried:
                case CatCombatPhase.HitStun:
                    ChangeState(BotState.Recovering);
                    _motor.ClearInput();
                    return true;
                default:
                    return false;
            }
        }

        private void Pursue(Vector3 targetOffset, float now)
        {
            ChangeState(BotState.Pursuing);
            if (!_combat.CanMove || targetOffset.sqrMagnitude <= .001f)
            {
                _motor.ClearMovementInput();
                return;
            }

            var desiredDirection = targetOffset.normalized;
            var moveDirection = _navigation.ResolveSafeDirection(desiredDirection, Next01() < .5f);
            var jump = false;
            if (moveDirection.sqrMagnitude > .001f && _motor.Grounded && now >= _nextJumpAt &&
                _navigation.HasObstacleAhead(moveDirection))
            {
                jump = true;
                _nextJumpAt = now + _jumpCooldown;
            }

            _motor.Submit(moveDirection, jump);
        }

        private void Engage(float distance, float now)
        {
            ChangeState(BotState.Engaging);
            _motor.ClearMovementInput();
            if (!_combatant.CanAct || now < _nextActionAt)
            {
                return;
            }

            var roll = Next01();
            if (roll < _abilityChance && TryRequestGeneralAbility(distance))
            {
                ScheduleNextAction(now);
                return;
            }

            if (roll < _abilityChance + .25f)
            {
                _combat.SetGrabHeld(true);
                _grabReleaseAt = now + _grabHoldSeconds;
            }
            else
            {
                _attackReleaseAt = now + Mathf.Lerp(
                    _minimumPunchBurstSeconds,
                    _maximumPunchBurstSeconds,
                    Next01());
                _combat.SetAttackHeld(true);
            }

            ScheduleNextAction(now);
        }

        private void RefreshTarget(float now)
        {
            if (now < _nextTargetRefreshAt && IsValidTarget(_target))
            {
                return;
            }

            _nextTargetRefreshAt = now + _targetRefreshInterval;
            _target = null;
            var bestDistance = _targetDropDistance * _targetDropDistance;
            for (var index = 0; index < _roster.Count; index++)
            {
                var candidate = _roster[index];
                if (!IsValidTarget(candidate))
                {
                    continue;
                }

                var distance = (candidate.Transform.position - transform.position).sqrMagnitude;
                if (distance >= bestDistance)
                {
                    continue;
                }

                bestDistance = distance;
                _target = candidate;
            }
        }

        private bool IsValidTarget(LocalMatchActor candidate)
        {
            if (candidate == null || candidate == _owner || candidate.IsEliminated ||
                candidate.Transform == null || candidate.Combatant == null ||
                !candidate.Combatant.isActiveAndEnabled || candidate.Combatant.IsKnockedOut)
            {
                return false;
            }

            return _owner.TeamIndex == MatchParticipant.NoTeam ||
                   candidate.TeamIndex != _owner.TeamIndex;
        }

        private bool TryRequestGeneralAbility(float distance)
        {
            if (!_combat.AbilitiesEnabled)
            {
                return false;
            }

            for (var offset = 0; offset < GeneralAbilities.Length; offset++)
            {
                var index = (_nextAbilityIndex + offset) % GeneralAbilities.Length;
                var ability = GeneralAbilities[index];
                if (!CanUseAbilityAtDistance(ability, distance) || !_combat.TryRequestAbility(ability))
                {
                    continue;
                }

                _nextAbilityIndex = (index + 1) % GeneralAbilities.Length;
                return true;
            }

            return false;
        }

        private bool CanUseAbilityAtDistance(CatCombatAbility ability, float distance)
        {
            return ability switch
            {
                CatCombatAbility.Pounce => _motor.Grounded && distance >= _combatant.Settings.Pounce.BotMinDistance && distance <= _combatant.Settings.Pounce.Range,
                CatCombatAbility.Stomp => _motor.Grounded && distance <= _combatant.Settings.Stomp.BotDistance,
                CatCombatAbility.Hairball => _motor.Grounded && distance <= _combatant.Settings.Hairball.Range,
                CatCombatAbility.SharkAttack => _motor.Grounded && distance <= _combatant.Settings.SharkAttack.Range,
                CatCombatAbility.WindShurikens => _motor.Grounded && distance <= _combatant.Settings.WindShurikens.Range,
                _ => true
            };
        }

        private void TryRequestContextAbility(CatCombatAbility ability, float now)
        {
            if (now < _nextActionAt || !_combat.TryRequestAbility(ability))
            {
                return;
            }

            ScheduleNextAction(now);
        }

        private void UpdateContinuousCombatIntent(float now)
        {
            var phaseCanUseGrab = _combatant.Phase is CatCombatPhase.Free or
                CatCombatPhase.Punch or CatCombatPhase.Grab or CatCombatPhase.Holding or
                CatCombatPhase.Lifting or CatCombatPhase.Carrying;
            var holdGrab = phaseCanUseGrab && (_combatant.Held != null || now < _grabReleaseAt);
            _combat.SetAttackHeld(now < _attackReleaseAt && !holdGrab);
            _combat.SetGrabHeld(holdGrab);
        }

        private void ScheduleNextAction(float now)
        {
            _nextActionAt = now + Mathf.Lerp(
                _minimumActionInterval,
                _maximumActionInterval,
                Next01());
        }

        private void ResetIntent()
        {
            _motor?.ClearInput();
            _combat?.ClearInput();
            _attackReleaseAt = 0f;
            _grabReleaseAt = 0f;
            _struggleAgainst = null;
        }

        private void ChangeState(BotState state)
        {
            _state = state;
        }

        private float Next01()
        {
            var value = _randomState;
            value ^= value << 13;
            value ^= value >> 17;
            value ^= value << 5;
            _randomState = value == 0 ? 1u : value;
            return (_randomState & 0x00FFFFFFu) / 16777216f;
        }

        private static uint CreateSeed(string playerId)
        {
            var hash = 2166136261u;
            if (!string.IsNullOrEmpty(playerId))
            {
                for (var index = 0; index < playerId.Length; index++)
                {
                    hash = (hash ^ playerId[index]) * 16777619u;
                }
            }

            return hash == 0 ? 1u : hash;
        }

        private void SetBotLayer()
        {
            var botLayer = LayerMask.NameToLayer("Bot");
            var playerLayer = LayerMask.NameToLayer("Player");
            if (botLayer >= 0)
            {
                SetActorLayerRecursively(transform, botLayer, playerLayer, botLayer);
            }
        }

        private static void SetActorLayerRecursively(
            Transform node,
            int targetLayer,
            int playerLayer,
            int botLayer)
        {
            var currentLayer = node.gameObject.layer;
            if (currentLayer == 0 || currentLayer == playerLayer || currentLayer == botLayer)
            {
                node.gameObject.layer = targetLayer;
            }

            for (var index = 0; index < node.childCount; index++)
            {
                SetActorLayerRecursively(node.GetChild(index), targetLayer, playerLayer, botLayer);
            }
        }

        private void OnDrawGizmosSelected()
        {
            Gizmos.color = Color.cyan;
            Gizmos.DrawWireSphere(transform.position, _engageDistance);
            BotNavigationSensor.DrawProbeGizmo(
                transform,
                _edgeLookAhead,
                _groundProbeHeight,
                _groundProbeDepth);
        }
    }

}
