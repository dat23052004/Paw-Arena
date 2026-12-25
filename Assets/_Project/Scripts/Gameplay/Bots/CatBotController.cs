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
        private static readonly CatCombatAbility[] BotLoadouts =
        {
            CatCombatAbility.Dash,
            CatCombatAbility.Pounce,
            CatCombatAbility.Anchor,
            CatCombatAbility.Stomp,
            CatCombatAbility.Catnip,
            CatCombatAbility.FluffUp,
            CatCombatAbility.Hairball,
            CatCombatAbility.SharkAttack,
            CatCombatAbility.WindShurikens,
            CatCombatAbility.Hiss,
            CatCombatAbility.NineLives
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
        [SerializeField, Min(.1f)] private float _minimumPunchBurstSeconds = 1.0f;
        [SerializeField, Min(.1f)] private float _maximumPunchBurstSeconds = 1.8f;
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
        private float _nextJumpAt, _climbingUntil;
        private float _attackReleaseAt;
        private float _grabReleaseAt;
        private CatCombatant _struggleAgainst;
        private uint _randomState = 1;
        private BotNavigationSensor _navigation;
        private CatCombatant _carrying;
        private Vector3 _throwDirection;
        private float _throwAt;
        private bool _preferLeft;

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
        public void Configure(LocalMatchActor owner, IReadOnlyList<LocalMatchActor> roster, string matchId = null)
        {
            _owner = owner;
            _roster = roster;
            _target = null;
            // Choose once per match. Respawns and contextual reactions keep this same slot.
            var skill = BotLoadouts[CreateSeed(matchId + "/" + owner?.PlayerId) % BotLoadouts.Length];
            _combat.SetLoadout(skill);
            _combat.SetSelectedAbility(skill);
            _randomState = CreateSeed(owner?.PlayerId);
            _preferLeft = Next01() < .5f;
            _nextJumpAt = 0;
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
                _attackReleaseAt = _grabReleaseAt = 0;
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
                _attackReleaseAt = _grabReleaseAt = 0;
                TryRequestContextAbility(CatCombatAbility.NineLives, now);
                ChangeState(BotState.Recovering);
                _motor.ClearInput();
                return;
            }

            if (_combatant.Held != null)
            {
                // Keep the same victim even when another opponent moves closer.
                if (_carrying != _combatant.Held)
                {
                    _carrying = _combatant.Held;
                    _throwDirection = _navigation.FindThrowDirection(transform.forward);
                    _throwAt = now + 1.28f;
                    _nextActionAt = now + .13f;
                }
                ChangeState(BotState.Engaging);
                _motor.SubmitFacing(_throwDirection);
                bool carrying = _combatant.Phase == CatCombatPhase.Carrying;
                bool aimed = Vector3.Dot(transform.forward, _throwDirection) > .9f;
                var step = carrying && aimed && now < _throwAt && _navigation.SafeLanding(_throwDirection, 1.05f);
                if (_combat.CanMove) { _motor.Submit(step ? _throwDirection * .64f : Vector3.zero, false); }
                if (now < _nextActionAt) { return; }
                if (_combatant.Phase == CatCombatPhase.Holding)
                {
                    _combat.RequestLift();
                    _nextActionAt = now + .47f;
                }
                else if (carrying && ((aimed && !step) || now >= _throwAt))
                {
                    _combat.RequestAttack();
                    ScheduleNextAction(now);
                }
                return;
            }
            if (_carrying != null)
            {
                _carrying = null;
                _attackReleaseAt = _grabReleaseAt = 0;
                _combat.SetGrabHeld(false);
            }
            if (!_combat.CanMove || !_motor.MovementControlEnabled || _motor.Suspended ||
                _motor.PhysicalActor.Fallen)
            {
                ChangeState(BotState.Recovering);
                _motor.ClearInput();
                _attackReleaseAt = _grabReleaseAt = 0;
                if (_motor.PhysicalActor.Fallen && _motor.MovementControlEnabled &&
                    _motor.PhysicalActor.HasRecoveryFloor && now >= _nextJumpAt)
                {
                    _motor.Submit(Vector3.zero, true);
                    _nextJumpAt = now + _jumpCooldown;
                }
                return;
            }

            // Let the arena validate seat access using the same interaction as a player's click.
            if (_combatant.CanAct && _combat.PrimaryInteraction?.Invoke(_combat) == true)
            {
                ResetIntent();
                ChangeState(BotState.Idle);
                return;
            }
            RefreshTarget(now);
            if (_target == null)
            {
                ChangeState(BotState.Idle);
                ResetIntent();
                return;
            }

            var delta = _target.Transform.position - transform.position;
            var offset = Vector3.ProjectOnPlane(delta, Vector3.up);
            var distance = offset.magnitude;
            var velocity = Vector3.ProjectOnPlane(_target.Motor.Body.linearVelocity, Vector3.up);
            var lead = Vector3.ClampMagnitude(velocity * Mathf.Min(.25f, distance * .09f), .65f);
            var aim = (offset + lead).normalized;
            if (aim.sqrMagnitude < .1f) { aim = transform.forward; }
            _motor.SubmitFacing(aim);
            var facing = Vector3.Dot(transform.forward, aim);
            if (now < _climbingUntil || (delta.y > .82f && facing > .76f && _navigation.HasClimbableStep(aim)))
            {
                ChangeState(BotState.Pursuing);
                _attackReleaseAt = 0;
                _combat.SetAttackHeld(false);
                _combat.SetGrabHeld(true);
                bool climb = _motor.PhysicalActor.HasSurfaceGrip && now >= _nextJumpAt;
                if (climb)
                {
                    _climbingUntil = now + 1.08f;
                    _nextJumpAt = now + _jumpCooldown;
                }
                _grabReleaseAt = Mathf.Max(now + .2f, _climbingUntil);
                _motor.Submit(aim, climb);
                return;
            }
            bool clear = Mathf.Abs(delta.y) < 1.05f && _navigation.ClearShot(offset.normalized, distance);
            if (clear && AllyInFront(offset.normalized, distance))
            {
                // Step around the ally instead of continuing a burst through their back.
                _attackReleaseAt = _grabReleaseAt = 0;
                _combat.SetAttackHeld(false);
                _combat.SetGrabHeld(false);
                var side = Vector3.Cross(Vector3.up, aim) * (_preferLeft ? -1 : 1);
                if (!_navigation.SafeLanding(side, .55f)) { side = -side; }
                _motor.Submit(_navigation.SafeLanding(side, .55f) ? side : Vector3.zero, false);
                return;
            }
            bool close = clear && distance <= _engageDistance + (_state == BotState.Engaging ? .14f : 0);

            if (!close)
            {
                ChangeState(BotState.Pursuing);
                if (distance > _engageDistance + .4f || !clear)
                {
                    _attackReleaseAt = _grabReleaseAt = 0;
                    _combat.SetAttackHeld(false);
                    _combat.SetGrabHeld(false);
                }
                if (!_motor.Grounded)
                {
                    _motor.Submit(aim, false);
                    return;
                }
                var direction = _navigation.ResolveSafeDirection(aim, _preferLeft, now >= _nextJumpAt, out bool jump);
                if (jump) { _nextJumpAt = now + _jumpCooldown; }
                _motor.Submit(direction, jump);
                if (!jump && Vector3.Dot(aim, direction) > .95f && clear && facing > .92f && distance > 1.7f && now >= _nextActionAt &&
                    _combatant.CanAct && _combat.AbilitiesEnabled && Next01() < _abilityChance &&
                    TryRequestGeneralAbility(distance))
                { ScheduleNextAction(now); }
                return;
            }

            ChangeState(BotState.Engaging);
            // Feather the last step into reach. Slip around the opponent between strikes.
            var reach = now < _grabReleaseAt ? .51f : .65f;
            var pressure = Mathf.Clamp((distance - reach) * 2.3f, -.46f, .8f);
            var sidestep = _combatant.CanAct && now >= _attackReleaseAt && now >= _grabReleaseAt
                ? (_preferLeft ? -.32f : .32f) : 0;
            var footwork = aim * pressure + Vector3.Cross(Vector3.up, aim) * sidestep;
            if (footwork.sqrMagnitude > .002f &&
                !_navigation.SafeLanding(footwork.normalized, .45f)) { footwork = Vector3.zero; }
            _motor.Submit(footwork, false);
            if (!_combatant.CanAct || facing < .76f || now < _nextActionAt ||
                now < _attackReleaseAt || now < _grabReleaseAt) { return; }

            var roll = Next01();
            if (roll < _abilityChance && TryRequestGeneralAbility(distance))
            {
                ScheduleNextAction(now);
                return;
            }

            bool vulnerable = _target.Motor.PhysicalActor.Fallen || _target.Combatant.Phase == CatCombatPhase.HitStun;
            if (_combatant.CanStartGrip && distance < .88f && (vulnerable || roll < _abilityChance + .23f))
            {
                _combat.SetGrabHeld(true);
                _grabReleaseAt = now + Mathf.Min(_grabHoldSeconds, .72f);
            }
            else
            {
                _attackReleaseAt = now + Mathf.Lerp(_minimumPunchBurstSeconds, _maximumPunchBurstSeconds, Next01());
                _combat.SetAttackHeld(true);
            }
            _preferLeft = !_preferLeft;
            ScheduleNextAction(now);
        }


        private void RefreshTarget(float now)
        {
            if (now < _nextTargetRefreshAt && (_target == null || IsValidTarget(_target)))
            {
                return;
            }

            _nextTargetRefreshAt = now + _targetRefreshInterval;
            var previous = _target;
            _target = null;
            var bestScore = float.PositiveInfinity;
            for (var index = 0; index < _roster.Count; index++)
            {
                var candidate = _roster[index];
                if (!IsValidTarget(candidate))
                {
                    continue;
                }

                var delta = candidate.Transform.position - transform.position;
                var distance = delta.magnitude;
                if (distance > _targetDropDistance || delta.y < -2.3f) { continue; }
                // Avoid swapping opponents for tiny distance changes or chasing a lower floor.
                float score = distance + Mathf.Abs(delta.y) * 2.6f;
                if (previous == candidate) { score -= .63f; }
                if (candidate.Combatant.Held != null) { score -= .65f; }
                if (candidate.Combatant.Holder != null) { score += 1.8f; }
                if (candidate.Motor.PhysicalActor.Fallen) { score -= .32f; }
                if (distance > .1f && !_navigation.ClearShot(delta / distance, distance)) { score += 3; }
                if (score >= bestScore) { continue; }
                bestScore = score;
                _target = candidate;
            }
        }

        private bool AllyInFront(Vector3 forward, float distance)
        {
            if (_owner.TeamIndex == MatchParticipant.NoTeam) { return false; }
            for (int i = 0; i < _roster.Count; i++)
            {
                var ally = _roster[i];
                if (ally == null || ally == _owner || ally.TeamIndex != _owner.TeamIndex ||
                    ally.IsEliminated || !ally.Transform) { continue; }
                var delta = ally.Transform.position - transform.position;
                if (Mathf.Abs(delta.y) > 1.05f) { continue; }
                delta.y = 0;
                float along = Vector3.Dot(forward, delta);
                if (along > 0 && along < distance && (delta - forward * along).sqrMagnitude < .42f * .42f)
                    return true;
            }
            return false;
        }

        private bool IsValidTarget(LocalMatchActor candidate)
        {
            if (candidate == null || candidate == _owner || candidate.IsEliminated ||
                candidate.Transform == null || candidate.Combatant == null || candidate.Motor == null ||
                candidate.Motor.Suspended || candidate.Motor.PhysicalActor == null ||
                !candidate.Combatant.isActiveAndEnabled || candidate.Combatant.IsKnockedOut)
            {
                return false;
            }

            return _owner.TeamIndex == MatchParticipant.NoTeam ||
                   candidate.TeamIndex != _owner.TeamIndex;
        }

        private bool TryRequestGeneralAbility(float distance)
        {
            var ability = _combat.SelectedAbility;
            return _combat.AbilitiesEnabled && ability != CatCombatAbility.Hiss && ability != CatCombatAbility.NineLives &&
                CanUseAbilityAtDistance(ability, distance) && _combat.TryRequestAbility(ability);
        }

        private bool CanUseAbilityAtDistance(CatCombatAbility ability, float distance)
        {
            return ability switch
            {
                CatCombatAbility.Dash => _motor.Grounded && distance >= 2 && distance <= _combatant.Settings.Dash.Range &&
                    _navigation.SafeLanding(transform.forward, _combatant.Settings.Dash.Range),
                CatCombatAbility.Pounce => _motor.Grounded && _navigation.SafeLanding(transform.forward, _combatant.Settings.Pounce.Range) && distance >= _combatant.Settings.Pounce.BotMinDistance && distance <= _combatant.Settings.Pounce.Range,
                CatCombatAbility.Stomp => _motor.Grounded && distance <= _combatant.Settings.Stomp.BotDistance,
                CatCombatAbility.Hairball => _motor.Grounded && distance <= _combatant.Settings.Hairball.Range,
                CatCombatAbility.SharkAttack => _motor.Grounded && distance <= _combatant.Settings.SharkAttack.Range,
                CatCombatAbility.WindShurikens => _motor.Grounded && distance <= _combatant.Settings.WindShurikens.Range,
                _ => distance < 1.5f
            };
        }

        private void TryRequestContextAbility(CatCombatAbility ability, float now)
        {
            if (now < _nextActionAt || _combat.SelectedAbility != ability || !_combat.TryRequestAbility(ability))
            {
                return;
            }

            ScheduleNextAction(now);
        }

        private void UpdateContinuousCombatIntent(float now)
        {
            if (_combatant.Holder != null || _combatant.IsKnockedOut || _combatant.Phase == CatCombatPhase.HitStun ||
                _motor.Suspended || !_motor.MovementControlEnabled)
            {
                _attackReleaseAt = _grabReleaseAt = 0;
            }
            var phaseCanUseGrab = _combatant.Phase is CatCombatPhase.Free or
                CatCombatPhase.Punch or CatCombatPhase.Grab or CatCombatPhase.Holding or
                CatCombatPhase.Lifting or CatCombatPhase.Carrying;
            var holdGrab = phaseCanUseGrab && _combatant.CanStartGrip && (_combatant.Held != null || now < _grabReleaseAt);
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
            _carrying = null;
            _attackReleaseAt = 0f;
            _grabReleaseAt = _climbingUntil = 0f;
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
