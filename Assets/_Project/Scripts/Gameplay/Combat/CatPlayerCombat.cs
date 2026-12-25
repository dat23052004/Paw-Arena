using System;
using PawArena.Gameplay.Characters;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace PawArena.Gameplay.Combat
{
    /// <summary>Player combat state machine: punch, grab/lift/throw and all retained abilities.</summary>
    [DisallowMultipleComponent, DefaultExecutionOrder(90)]
    [RequireComponent(typeof(CatCombatant), typeof(CatCombatEffects))]
    public sealed class CatPlayerCombat : MonoBehaviour
    {
        private const int TargetCapacity = 16;

        private CatCombatSettings Settings => _actor != null ? _actor.Settings : null;
        [SerializeField] private CatCombatant _actor;
        [SerializeField] private CatCombatEffects _effects;
        [SerializeField] private CatCombatAbility _selectedAbility = CatCombatAbility.Dash;
        [SerializeField] private bool _abilitiesEnabled;

        private readonly float[] _cooldowns = new float[(int)CatCombatAbility.BassDrop + 1];
        private readonly Rigidbody[] _hitBodies = new Rigidbody[TargetCapacity];
        private readonly RaycastHit[] _obstacles = new RaycastHit[32];
        private readonly Collider[] _environmentHits = new Collider[256];
        private float _actionElapsed;
        private float _liftStartHeight;
        private bool _throwQueued;
        private int _hitCount;
        private bool _attackHeld;
        private bool _attackRequested;
        private bool _liftRequested;
        private bool _liftHeld;
        private bool _abilityRequested;
        private bool _grabHeld;
        private bool _queuedPunch;
        private bool _actionTriggered;
        private bool _secondTrigger;
        private bool _initialized;
        private CatCombatAbility _castingAbility;
        private CatCombatAbility _loadout;
        private CatCombatant _hissHolder;
        private bool _footRaised;
        private Vector3 _burstStart, _lastTrail;
        public bool LobbyAbilityTest { get; private set; }
        public bool AllowTestCycle { get; set; }
        public CatCombatAbility CastingAbility => _castingAbility;
        private float _punchScale = 1;
        private bool _reviveSpent;
        private float _travelScale = 1, _rangeScale = 1, _speedScale = 1;
        public bool Reviving => IsCasting && _castingAbility == CatCombatAbility.NineLives;
        public float MinPounceSpeed => Settings.Pounce.MinImpactSpeed;
        public float CastTime
        {
            get
            {
                if (Settings.Ability(_castingAbility) is not TravelAbilityTuning travel ||
                    _travelScale == 1 || _actionElapsed <= travel.Windup) { return _actionElapsed; }
                // Stretch only the flight, preserving windup and recovery.
                float elapsed = _actionElapsed - travel.Windup;
                float flight = travel.Duration * _travelScale;
                return travel.Windup + Mathf.Min(elapsed, flight) / _travelScale + Mathf.Max(0, elapsed - flight);
            }
        }
        public Vector3 CastDirection { get; private set; }
        public bool IsCasting => _actor != null && (_actor.Phase == CatCombatPhase.Ability ||
            (_hissHolder != null && _actor.Holder == _hissHolder));

        // During a round Inventory edits apply at the next map setup.
        public void SetLoadout(CatCombatAbility skill)
        {
            _loadout = skill;
            if (!_abilitiesEnabled || LobbyAbilityTest) { SetSelectedAbility(skill); }
        }

        public CatCombatAbility SelectedAbility => _selectedAbility;
        /// <summary>Gets whether this actor may request retained abilities.</summary>
        public bool AbilitiesEnabled => _abilitiesEnabled;
        private IPhysicalActor Rig => _actor.Motor.PhysicalActor;
        public bool AcceptsBodyImpact => isActiveAndEnabled && _actor.Phase == CatCombatPhase.Ability &&
            _actionTriggered && !_secondTrigger && _castingAbility == CatCombatAbility.Pounce;
        public bool ReviveSpent => _reviveSpent && !LobbyAbilityTest && Settings.NineLives.OncePerRound;
        public float SelectedCooldown => _cooldowns[(int)_selectedAbility];
        /// <summary>Gets the total configured cooldown for the selected ability.</summary>
        public float SelectedCooldownDuration => LobbyAbilityTest || Settings == null
            ? 0f
            : Mathf.Max(0f, Settings.Ability(_selectedAbility)?.Cooldown ?? 0);

        /// <summary>Gets the selected cooldown as a zero-to-one value for presentation.</summary>
        public float SelectedCooldownNormalized => _selectedAbility == CatCombatAbility.NineLives && ReviveSpent ? 1 : SelectedCooldownDuration <= 0f
            ? 0f
            : Mathf.Clamp01(SelectedCooldown / SelectedCooldownDuration);

        public bool CanMove => _actor != null && _actor.CanMove;
        public bool IsHeld => _actor != null && _actor.Holder != null;
        public int StruggleCount => _actor.StruggleCount;
        public int StruggleGoal => Settings.StrugglePresses;
        public void Struggle(Vector2Int direction) => _actor.TryStruggle(direction);
        public bool CanTurn => _actor != null && _actor.CanTurn;
        public float ActionNormalizedTime
        {
            get
            {
                if (_actor == null || Settings == null) { return 0; }
                if (_actor.Phase == CatCombatPhase.Punch) { return Rig.PunchProgress; }
                var duration = _actor.Phase switch
                {
                    CatCombatPhase.Throwing => .2f,
                    CatCombatPhase.Ability => Settings.Ability(_castingAbility).ActionSeconds,
                    _ => 1
                };
                return Mathf.Clamp01((_actor.Phase == CatCombatPhase.Ability ? CastTime : _actionElapsed) / Mathf.Max(.01f, duration));
            }
        }
        public event Action<CatCombatAbility> AbilityChanged;
        public event Action<CatCombatAbility> AbilityUsed;

        private void Awake() => Initialize();
        private void Update() => Step(Time.deltaTime);
        private void OnDisable()
        {
            ClearInput();
            _effects?.ClearEffects();
            if (_actor != null && _actor.Motor != null) { _actor.ReleaseHeld(Vector3.zero); }
        }

        /// <summary>Idempotent setup for scene play and deterministic tests.</summary>
        public void Initialize()
        {
            if (_initialized) { return; }
            if (Settings == null || _actor == null || _effects == null)
            {
                Debug.LogError($"{nameof(CatPlayerCombat)} has missing references.", this);
                enabled = false;
                return;
            }
            if (AbilityRoster.ItemId(_selectedAbility) == null) { _selectedAbility = CatCombatAbility.Dash; }
            _actor.Initialize();
            _effects.Initialize();
            _initialized = true;
        }

        /// <summary>Queues one primary attack edge. Carrying converts it into a throw.</summary>
        public void RequestAttack(bool repeatWhileHeld = false)
        {
            if (PrimaryInteraction != null && PrimaryInteraction(this)) { return; }
            _attackRequested = true;
            // Only an unconsumed punch press can start auto-repeat. A throw or an
            // equipment interaction must not turn into a punch when control returns.
            if (repeatWhileHeld && _actor.Phase is CatCombatPhase.Free or CatCombatPhase.Punch)
            { _attackHeld = true; }
        }

        /// <summary>Requests a specific free hand. Primary attacks alternate starting with the left.</summary>
        public bool RequestPunch(int side)
        {
            Initialize();
            if (!_initialized || !isActiveAndEnabled || !Rig.TryPunch(side)) { return false; }
            if (_actor.Phase == CatCombatPhase.Free) { BeginAction(CatCombatPhase.Punch); }
            else { _punchScale = _actor.ConsumePunchScale(); }
            return true;
        }

        /// <summary>Supplies continuous attack intent or ends it on release.</summary>
        public void SetAttackHeld(bool held) => _attackHeld = held;

        /// <summary>Map-owned nearby interaction may consume a primary press before punching.</summary>
        public Func<CatPlayerCombat, bool> PrimaryInteraction { get; set; }

        /// <summary>Supplies the continuous grab intent from the held right mouse button.</summary>
        public void SetGrabHeld(bool held) => _grabHeld = held;

        /// <summary>Raise free hands while Shift is held, including before making contact.</summary>
        public void SetLiftHeld(bool held) => _liftHeld = held;

        /// <summary>Queues a lift edge from Left Shift for the currently held target.</summary>
        public void RequestLift() => _liftRequested = true;

        /// <summary>Queues the selected ability without spending cooldown until validation succeeds.</summary>
        public void RequestAbility() => _abilityRequested = _abilitiesEnabled;

        /// <summary>Local lobby sandbox. The next map rule always ends this override.</summary>
        public void EnableLobbyAbilityTest()
        {
            if (LobbyAbilityTest) { return; }
            Array.Clear(_cooldowns, 0, _cooldowns.Length);
            LobbyAbilityTest = true;
            _abilitiesEnabled = true;
            SetSelectedAbility(_loadout);
        }

        /// <summary>Enables or disables retained abilities for the current map rules.</summary>
        public void SetAbilitiesEnabled(bool enabled)
        {
            bool restoreLoadout = LobbyAbilityTest || _abilitiesEnabled != enabled;
            LobbyAbilityTest = false;
            _abilitiesEnabled = enabled;
            if (restoreLoadout) { _reviveSpent = false; SetSelectedAbility(_loadout); }
            if (!enabled)
            {
                _abilityRequested = false;
                _hissHolder = null;
                if (_actor != null && _actor.Phase == CatCombatPhase.Ability) { _actor.SetPhase(CatCombatPhase.Free); }
            }
        }

        /// <summary>Clears combat intent and cooldowns after an authoritative respawn.</summary>
        public void ResetForRespawn()
        {
            ClearInput();
            _effects.ClearEffects();
            _punchScale = 1;
            Array.Clear(_cooldowns, 0, _cooldowns.Length);
            _actionElapsed = 0f;
            _hissHolder = null;
        }

        /// <summary>Selects and queues one ability for non-device owners such as server bots.</summary>
        public bool TryRequestAbility(CatCombatAbility ability)
        {
            var abilityIndex = (int)ability;
            if (AbilityRoster.ItemId(ability) == null || !_abilitiesEnabled || abilityIndex < 0 || abilityIndex >= _cooldowns.Length ||
                _cooldowns[abilityIndex] > 0f || (ability == CatCombatAbility.NineLives && (!_actor.IsKnockedOut || ReviveSpent)))
            {
                return false;
            }

            SetSelectedAbility(ability);
            _abilityRequested = true;
            return true;
        }

        /// <summary>Changes the selected ability without reading player input.</summary>
        public bool SetSelectedAbility(CatCombatAbility ability)
        {
            var abilityIndex = (int)ability;
            if (AbilityRoster.ItemId(ability) == null || abilityIndex < 0 || abilityIndex >= _cooldowns.Length)
            {
                return false;
            }

            if (_selectedAbility == ability)
            {
                return true;
            }

            _selectedAbility = ability;
            AbilityChanged?.Invoke(_selectedAbility);
            return true;
        }

        /// <summary>Cycles the retained ability roster in either direction.</summary>
        public void CycleAbility(int direction)
        {
            if (_abilitiesEnabled && (LobbyAbilityTest || AllowTestCycle) && !IsCasting)
            { SetSelectedAbility(AbilityRoster.Cycle(_selectedAbility, direction)); }
        }

        /// <summary>Clears device intent and safely drops a held target.</summary>
        public void ClearInput()
        {
            _actor?.Motor?.PhysicalActor?.DropGrips();
            _throwQueued = false;
            _attackHeld = _attackRequested = _liftHeld = _liftRequested = _abilityRequested = _grabHeld = _queuedPunch = false;
        }

        /// <summary>Advances action windows and resolves validated contacts.</summary>
        public void Step(float delta)
        {
            Initialize();
            if (!_initialized || _actor.Motor.Suspended || !float.IsFinite(delta) || delta <= 0) { return; }
            for (var i = 0; i < _cooldowns.Length; i++) { _cooldowns[i] = Mathf.Max(0, _cooldowns[i] - delta); }

            if (_hissHolder != null && _actor.Holder != _hissHolder) { _hissHolder = null; }
            if (IsCasting)
            {
                _actionElapsed += delta;
                TickAbility();
                UpdateCombatStance();
                ConsumeEdges();
                return;
            }

            if (_actor.IsKnockedOut || _actor.Phase == CatCombatPhase.HitStun)
            { _queuedPunch = _attackHeld = false; }
            if (_actor.IsKnockedOut)
            {
                if (_abilityRequested && _selectedAbility == CatCombatAbility.NineLives) { TryActivateAbility(); }
                UpdateCombatStance();
                ConsumeEdges();
                return;
            }
            if (_actor.Holder != null)
            {
                if (_abilityRequested && _selectedAbility == CatCombatAbility.Hiss) { TryActivateAbility(); }
                UpdateCombatStance();
                ConsumeEdges();
                return;
            }

            _actionElapsed += delta;
            switch (_actor.Phase)
            {
                case CatCombatPhase.Free: TickFree(); break;
                case CatCombatPhase.Punch: TickPunch(); break;
                case CatCombatPhase.Grab: TickGrab(); break;
                case CatCombatPhase.Holding: TickHolding(); break;
                case CatCombatPhase.Lifting: TickLifting(); break;
                case CatCombatPhase.Carrying: TickCarrying(); break;
                case CatCombatPhase.Throwing: TickThrowing(); break;
            }
            UpdateCombatStance();
            ConsumeEdges();
        }

        private void TickFree()
        {
            if (_abilityRequested && TryActivateAbility()) { return; }
            if (_attackRequested || _attackHeld) { BeginPunch(); return; }
            if (_grabHeld && _actor.CanStartGrip)
            {
                BeginAction(CatCombatPhase.Grab);
            }
        }

        private void TickPunch()
        {
            _queuedPunch |= _attackRequested;
            if (Rig.PunchActive)
            {
                if ((_queuedPunch || _attackHeld) && Rig.TryPunch())
                {
                    _queuedPunch = false;
                    BeginAction(CatCombatPhase.Punch);
                }
                return;
            }
            if (_queuedPunch || _attackHeld) { BeginPunch(); }
            else { BeginAction(_grabHeld && _actor.CanStartGrip ? CatCombatPhase.Grab : CatCombatPhase.Free); }
        }

        private void TickGrab()
        {
            if (_attackRequested) { BeginPunch(); return; }
            if (!_grabHeld) { _actor.SetPhase(CatCombatPhase.Free); }
        }

        private bool MaintainGrip()
        {
            if (_grabHeld && _actor.Held != null) { return true; }
            _actor.ReleaseHeld(Vector3.zero);
            return false;
        }

        private void TickHolding()
        {
            if (!MaintainGrip()) { return; }
            if (!_liftRequested && !_liftHeld) { return; }
            _throwQueued = false;
            _liftStartHeight = _actor.Held.Motor.PhysicalActor.Pelvis.position.y - Rig.Pelvis.position.y;
            BeginAction(CatCombatPhase.Lifting);
        }

        private void TickLifting()
        {
            if (!MaintainGrip()) { return; }
            _throwQueued |= _attackRequested;
            if (!Rig.Lifting || _actor.Held.Motor.PhysicalActor.Pelvis.position.y - Rig.Pelvis.position.y < _liftStartHeight + .04f)
            { return; }
            BeginAction(CatCombatPhase.Carrying);
            _actor.Held.SetPhase(CatCombatPhase.Carried);
        }

        private void TickCarrying()
        {
            if (!MaintainGrip()) { return; }
            if (!Rig.Lifting)
            {
                _actor.Held.SetPhase(CatCombatPhase.Held);
                BeginAction(CatCombatPhase.Lifting);
                return;
            }
            if (_attackRequested || _throwQueued) { BeginAction(CatCombatPhase.Throwing); }
        }

        private void TickThrowing()
        {
            if (_actionElapsed < .2f) { return; }
            _actor.ReleaseHeld(Rig.Lifting ? transform.forward * Settings.ThrowImpulse + Vector3.up * 2.5f : Vector3.zero);
        }

        private void BeginPunch()
        {
            _queuedPunch = false;
            Rig.SetStance(false, false);
            BeginAction(Rig.TryPunch() ? CatCombatPhase.Punch : CatCombatPhase.Free);
        }

        private bool TryActivateAbility()
        {
            var skill = _selectedAbility;
            if (!_abilitiesEnabled || AbilityRoster.ItemId(skill) == null || _cooldowns[(int)skill] > 0) { return false; }
            var tuning = Settings.Ability(skill);
            if (tuning == null) { return false; }
            _travelScale = _rangeScale = _speedScale = 1;
            if (skill == CatCombatAbility.NineLives)
            {
                if (ReviveSpent || !_actor.ReviveFromNineLives()) { return false; }
                _reviveSpent = !LobbyAbilityTest;
                CastDirection = transform.forward;
                _effects.PlayAbilityCue(_actor, skill, Rig.Pelvis.position, CastDirection);
            }
            else if (skill == CatCombatAbility.Hiss)
            {
                if (_actor.Holder == null) { return false; }
                // Keep Held/Carried intact until release, even if the holder changes lift phase.
                _hissHolder = _actor.Holder;
            }
            else
            {
                if (!_actor.CanAct || Rig.Fallen || Rig.ActiveGripCount != 0) { return false; }
                if (skill != CatCombatAbility.Catnip && !Rig.TryGetFootContact(out _)) { return false; }
                if (LobbyAbilityTest && tuning is TravelAbilityTuning travel && travel.LongRangeInLobby)
                {
                    _travelScale = Mathf.Max(.1f, travel.LobbyTimeScale);
                    _rangeScale = travel.LobbyRangeScale;
                    _speedScale = travel.LobbySpeedScale;
                }
                var move = _actor.Motor.MoveIntent;
                CastDirection = (skill == CatCombatAbility.Dash && move.sqrMagnitude > .01f
                    ? move : _actor.Motor.Aim).normalized;
                if (skill == CatCombatAbility.Catnip)
                {
                    _actor.ApplyBuff(skill, tuning.Duration);
                    _effects.PlayAbilityCue(_actor, skill, Rig.Pelvis.position, CastDirection);
                }
                else { _actor.SetPhase(CatCombatPhase.Ability); }
            }
            _castingAbility = skill;
            _cooldowns[(int)skill] = LobbyAbilityTest ? 0f : tuning.Cooldown;
            _actionElapsed = 0;
            _actionTriggered = _secondTrigger = _footRaised = false;
            _hitCount = 0;
            _effects.BeginPresentation();
            AbilityUsed?.Invoke(skill);
            return true;
        }

        private void TickAbility()
        {
            var tuning = Settings.Ability(_castingAbility);
            if (tuning == null || (_castingAbility != CatCombatAbility.Hiss && !Reviving && Rig.Fallen))
            {
                _actor.SetPhase(CatCombatPhase.Free);
                return;
            }
            switch (_castingAbility)
            {
                case CatCombatAbility.Dash:
                case CatCombatAbility.Pounce:
                    bool leap = _castingAbility == CatCombatAbility.Pounce;
                    var travel = (TravelAbilityTuning)tuning;
                    float windup = travel.Windup;
                    if (!_actionTriggered && _actionElapsed >= windup)
                    {
                        if (!Rig.TryGetFootContact(out var launchPoint)) { _actor.SetPhase(CatCombatPhase.Free); return; }
                        _effects.PlayAbilityCue(_actor, _castingAbility, launchPoint, CastDirection);
                        _actionTriggered = true;
                        _lastTrail = _burstStart = Rig.Pelvis.position;
                        Vector3 velocity = _actor.Body.linearVelocity;
                        float rise = leap ? Mathf.Abs(Physics.gravity.y) * travel.Duration * _travelScale * Settings.Pounce.GravityScale - velocity.y : 0;
                        Rig.ApplyVelocityChange(CastDirection * (travel.Power * _speedScale) + Vector3.up * rise -
                            Vector3.ProjectOnPlane(velocity, Vector3.up));
                    }
                    bool showTrail = LobbyAbilityTest ? travel.TrailInLobby : travel.ShowTrail;
                    if (_actionTriggered && !_secondTrigger && showTrail &&
                        Vector3.Dot(Rig.Pelvis.position - _lastTrail, CastDirection) >= travel.TrailSpacing)
                    {
                        _lastTrail = Rig.Pelvis.position;
                        _effects.Trail(_actor, travel, _lastTrail, CastDirection);
                    }
                    if (_actionTriggered && !_secondTrigger &&
                        (CastTime >= windup + travel.Duration ||
                         Vector3.Dot(Rig.Pelvis.position - _burstStart, CastDirection) >= travel.Range * _rangeScale - travel.BrakeMargin))
                    {
                        _secondTrigger = true;
                        // Remove only the remaining forward burst. Keep gravity and collision responses.
                        float along = Vector3.Dot(_actor.Body.linearVelocity, CastDirection);
                        if (along > 0) { Rig.ApplyVelocityChange(-CastDirection * along); }
                    }
                    break;
                case CatCombatAbility.Hiss:
                    if (!_actionTriggered && _actionElapsed >= Settings.Hiss.ReleaseTime && _hissHolder != null)
                    {
                        var holder = _hissHolder;
                        _hissHolder = null;
                        _actionTriggered = true;
                        var away = Vector3.ProjectOnPlane(holder.transform.position - transform.position, Vector3.up).normalized;
                        _effects.PlayAbilityCue(_actor, _castingAbility, Rig.Pelvis.position, away);
                        _actor.EscapeGrip(Settings.Hiss.GraceSeconds);
                        _actor.SetPhase(CatCombatPhase.Ability);
                        // Leave a small opening before the holder can reach again, even with RMB held.
                        if (away.sqrMagnitude < .01f) { away = -holder.transform.forward; }
                        if (Settings.Hiss.StunSeconds > 0) { holder.SetPhase(CatCombatPhase.HitStun, Settings.Hiss.StunSeconds); }
                        holder.Motor.PhysicalActor.ApplyVelocityChange(away * Settings.Hiss.Power + Vector3.up * Settings.Hiss.Lift);
                    }
                    break;
                case CatCombatAbility.Anchor:
                    if (!_actionTriggered && _actionElapsed >= tuning.CastSeconds && Rig.TryGetFootContact(out var floor))
                    {
                        _actor.ApplyBuff(_castingAbility, tuning.Duration);
                        _effects.PlayAbilityCue(_actor, _castingAbility, floor, CastDirection);
                    }
                    break;
                case CatCombatAbility.Stomp:
                    bool touching = Rig.TryGetFootContact(1, out var ground);
                    if (!touching && _actionElapsed > Settings.Stomp.RaiseCheck) { _footRaised = true; }
                    if (!_actionTriggered && _footRaised && _actionElapsed >= Settings.Stomp.ImpactTime && touching)
                    {
                        _actionTriggered = true;
                        _effects.PlayAbilityCue(_actor, _castingAbility, ground, CastDirection);
                        Stomp(ground + Vector3.up * Settings.Stomp.GroundOffset, Settings.Stomp.Range, Settings.Stomp.Power);
                    }
                    break;
                case CatCombatAbility.FluffUp:
                    if (!_actionTriggered && _actionElapsed >= tuning.ActionSeconds)
                    {
                        _actionTriggered = true;
                        _actor.ApplyBuff(_castingAbility, tuning.Duration);
                        _effects.PlayAbilityCue(_actor, _castingAbility, Rig.Pelvis.position, CastDirection);
                    }
                    break;
                case CatCombatAbility.FrostBreath:
                case CatCombatAbility.BassDrop:
                    var wave = (NoelAbilityTuning)tuning;
                    if (!_actionTriggered && _actionElapsed >= wave.ReleaseTime)
                    {
                        _actionTriggered = true;
                        ReleaseWave(wave);
                    }
                    break;
                case CatCombatAbility.SnowballCannon:
                case CatCombatAbility.CandyHook:
                case CatCombatAbility.SharkAttack:
                case CatCombatAbility.Hairball:
                case CatCombatAbility.WindShurikens:
                    bool fan = _castingAbility == CatCombatAbility.WindShurikens;
                    float release = fan ? Settings.WindShurikens.ReleaseTime :
                        _castingAbility == CatCombatAbility.Hairball ? Settings.Hairball.ReleaseTime : ((SharkAttackTuning)tuning).ReleaseTime;
                    if (!_actionTriggered && _actionElapsed >= release)
                    {
                        _actionTriggered = true;
                        _effects.Fire(_actor, tuning, Rig.Pelvis.position, CastDirection, false);
                    }
                    if (fan && !_secondTrigger && _actionElapsed >= release + Settings.WindShurikens.VolleyGap)
                    {
                        _secondTrigger = true;
                        _effects.Fire(_actor, tuning, Rig.Pelvis.position, CastDirection, true);
                    }
                    break;
            }
            if (CastTime >= tuning.ActionSeconds) { _actor.SetPhase(CatCombatPhase.Free); }
        }

        public void OnPunchContact(Rigidbody body, Vector3 point)
        {
            if (!isActiveAndEnabled || _actor.IsKnockedOut || _actor.Phase == CatCombatPhase.HitStun) { return; }
            var root = CatLocomotion.ResolveActorBody(body);
            if (root == null || root == _actor.Body) { return; }
            // The hand already validated and deduplicated this strike. Close strikes
            // have little run-up, so supplement the collision through the target rig.
            var damage = Settings.PunchDamage;
            if (root.TryGetComponent<CatCombatant>(out var target))
            {
                var offset = Vector3.ProjectOnPlane(root.position - _actor.Body.position, Vector3.up);
                var direction = offset.sqrMagnitude > .001f ? offset.normalized : transform.forward;
                var close = 1 - Mathf.InverseLerp(.55f, .95f, offset.magnitude);
                var push = Settings.PunchImpulse * _punchScale * (1 + .25f * close);
                if (target.ReceiveHit(_actor, damage, direction * push + Vector3.up * Settings.PunchLiftImpulse) && _punchScale > 1)
                { _effects.Flash(Settings.FluffUp, point, direction, true); }
            }
            else if (root.TryGetComponent<ICombatImpactReceiver>(out var receiver)) { receiver.ApplyImpact(point, Vector3.zero, damage); }
        }

        public void OnBodyImpact(Rigidbody body, Vector3 point)
        {
            if (!AcceptsBodyImpact) { return; }
            var p = Settings.Pounce;
            int before = _hitCount;
            Impact(body, point, p.Damage, Settings.PunchImpulse * p.PunchMultiplier, p.Lift);
            if (before != _hitCount) { _effects.Flash(p, point, CastDirection, true); }
        }

        private void Impact(Rigidbody body, Vector3 point, float damage, float strength, float lift, NoelAbilityTuning frost = null)
        {
            var root = CatLocomotion.ResolveActorBody(body);
            if (root == null || root == _actor.Body || _hitCount == TargetCapacity) { return; }
            for (var i = 0; i < _hitCount; i++) { if (_hitBodies[i] == root) { return; } }
            var target = root.GetComponent<CatCombatant>();
            var receiver = root.GetComponent<ICombatImpactReceiver>();
            if (_actor.IsTeammate(target) || (target == null && receiver == null)) { return; }
            _hitBodies[_hitCount++] = root;
            var direction = Vector3.ProjectOnPlane((target != null ? root.position : point) - _actor.Body.position, Vector3.up);
            var impulse = (direction.sqrMagnitude > .001f ? direction.normalized : transform.forward) * strength + Vector3.up * lift;
            if (target != null)
            {
                if (target.ReceiveHit(_actor, damage, impulse) && frost)
                    target.ApplySlip(_actor, frost.ChillSeconds, frost.ChillSpeed);
            }
            else { receiver.ApplyImpact(point, impulse, damage); }
        }

        private void ReleaseWave(NoelAbilityTuning wave)
        {
            var origin = Rig.Pelvis.position;
            var facing = Vector3.ProjectOnPlane(CastDirection, Vector3.up).normalized;
            bool frost = wave.Ability == CatCombatAbility.FrostBreath;
            float cutoff = Mathf.Cos(wave.HalfAngle * Mathf.Deg2Rad);
            _effects.PlayAbilityCue(_actor, wave.Ability, origin, facing);
            int count = gameObject.scene.GetPhysicsScene().OverlapSphere(origin, wave.Range,
                _environmentHits, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
            for (int i = 0; i < count; i++)
            {
                var hit = _environmentHits[i];
                if (!hit.attachedRigidbody) continue;
                var body = CatLocomotion.ResolveActorBody(hit.attachedRigidbody);
                if (!body || body == _actor.Body) continue;
                var point = hit.ClosestPoint(origin);
                var delta = point - origin;
                if (delta.sqrMagnitude > wave.Range * wave.Range) continue;
                if (frost && Vector3.Dot(Vector3.ProjectOnPlane(delta, Vector3.up).normalized, facing) < cutoff) continue;
                if (Blocked(origin, point, body)) continue;
                float gain = 1 - .35f * delta.magnitude / wave.Range;
                Impact(body, point, wave.Damage, wave.Power * gain, wave.Lift * gain, frost ? wave : null);
            }
            Array.Clear(_environmentHits, 0, count);
        }

        private void Stomp(Vector3 origin, float range, float impulse)
        {
            var count = gameObject.scene.GetPhysicsScene().OverlapSphere(origin, range, _environmentHits,
                Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
            for (var i = 0; i < count; i++)
            {
                var collider = _environmentHits[i];
                if (collider.attachedRigidbody == null) { continue; }
                var body = CatLocomotion.ResolveActorBody(collider.attachedRigidbody);
                if (body == null || body == _actor.Body) { continue; }
                Vector3 point;
                if (body.TryGetComponent<CatCombatant>(out var other))
                {
                    if (!other.Motor.PhysicalActor.TryGetFootContact(out point)) { continue; }
                    point.y += Settings.Stomp.GroundOffset;
                }
                else if (body.TryGetComponent<ICombatImpactReceiver>(out _)) { point = collider.ClosestPoint(origin); }
                else { continue; }
                float weight = 1 - Mathf.Clamp01(Vector3.Distance(point, origin) / range);
                if (weight <= 0 || Blocked(origin, point, body)) { continue; }
                Impact(body, point, Settings.Stomp.Damage * weight, impulse * weight, Settings.Stomp.Lift * weight);
            }
            Array.Clear(_environmentHits, 0, count);
        }

        private bool Blocked(Vector3 origin, Vector3 point, Rigidbody target)
        {
            var offset = point - origin;
            if (offset.sqrMagnitude < .0001f) { return false; }
            var count = gameObject.scene.GetPhysicsScene().Raycast(origin, offset.normalized, _obstacles,
                offset.magnitude, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
            for (var i = 0; i < count; i++)
            {
                var body = CatLocomotion.ResolveActorBody(_obstacles[i].rigidbody);
                if (body != _actor.Body && body != target) { return true; }
            }
            return false;
        }

        private void BeginAction(CatCombatPhase phase)
        {
            // Consume on an accepted swing, even when neither paw hits.
            if (phase == CatCombatPhase.Punch) { _punchScale = _actor.ConsumePunchScale(); }
            _actor.SetPhase(phase);
            _actionElapsed = 0;
            _actionTriggered = false;
            _hitCount = 0;
        }

        private void UpdateCombatStance()
        {
            var grabPhase = _actor.Phase is CatCombatPhase.Grab or CatCombatPhase.Holding or
                CatCombatPhase.Lifting or CatCombatPhase.Carrying or CatCombatPhase.Throwing;
            var raiseHands = _liftHeld && _actor.Phase is CatCombatPhase.Free or CatCombatPhase.Grab;
            Rig.SetStance(grabPhase, raiseHands || _actor.Phase is CatCombatPhase.Lifting or CatCombatPhase.Carrying or CatCombatPhase.Throwing);
        }

        private void ConsumeEdges() => _attackRequested = _liftRequested = _abilityRequested = false;
    }
}
