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

        private readonly float[] _cooldowns = new float[11];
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
        private CatCombatant _abilityTarget;

        public CatCombatAbility SelectedAbility => _selectedAbility;
        /// <summary>Gets whether this actor may request retained abilities.</summary>
        public bool AbilitiesEnabled => _abilitiesEnabled;
        private IPhysicalActor Rig => _actor.Motor.PhysicalActor;
        public bool AcceptsBodyImpact => isActiveAndEnabled && _actor.Phase == CatCombatPhase.Ability &&
            _actionTriggered && _castingAbility is CatCombatAbility.Dash or CatCombatAbility.Pounce;
        public float SelectedCooldown => _cooldowns[(int)_selectedAbility];
        /// <summary>Gets the total configured cooldown for the selected ability.</summary>
        public float SelectedCooldownDuration => Settings == null
            ? 0f
            : Mathf.Max(0f, Settings.Ability(_selectedAbility).Cooldown);

        /// <summary>Gets the selected cooldown as a zero-to-one value for presentation.</summary>
        public float SelectedCooldownNormalized => SelectedCooldownDuration <= 0f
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
                    CatCombatPhase.Ability => Settings.Ability(_castingAbility).CastSeconds,
                    _ => 1
                };
                return Mathf.Clamp01(_actionElapsed / Mathf.Max(.01f, duration));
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

        /// <summary>Enables or disables retained abilities for the current map rules.</summary>
        public void SetAbilitiesEnabled(bool enabled)
        {
            _abilitiesEnabled = enabled;
            if (!enabled)
            {
                _abilityRequested = false;
            }
        }

        /// <summary>Clears combat intent and cooldowns after an authoritative respawn.</summary>
        public void ResetForRespawn()
        {
            ClearInput();
            _effects.ClearEffects();
            Array.Clear(_cooldowns, 0, _cooldowns.Length);
            _actionElapsed = 0f;
            _abilityTarget = null;
        }

        /// <summary>Selects and queues one ability for non-device owners such as server bots.</summary>
        public bool TryRequestAbility(CatCombatAbility ability)
        {
            var abilityIndex = (int)ability;
            if (!_abilitiesEnabled || abilityIndex < 0 || abilityIndex >= _cooldowns.Length ||
                _cooldowns[abilityIndex] > 0f)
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
            if (abilityIndex < 0 || abilityIndex >= _cooldowns.Length)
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
            if (!_abilitiesEnabled) { return; }
            var count = Enum.GetValues(typeof(CatCombatAbility)).Length;
            var index = ((int)_selectedAbility + (direction < 0 ? -1 : 1) + count) % count;
            SetSelectedAbility((CatCombatAbility)index);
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

            if (_actor.Phase == CatCombatPhase.Ability)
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
            if (_grabHeld)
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
            else { BeginAction(_grabHeld ? CatCombatPhase.Grab : CatCombatPhase.Free); }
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
            if (!_abilitiesEnabled) { return false; }
            var ability = _selectedAbility;
            if (_cooldowns[(int)ability] > 0) { return false; }
            var target = default(CatCombatant);
            if (ability == CatCombatAbility.NineLives)
            {
                if (!_actor.ReviveFromNineLives()) { return false; }
            }
            else if (ability == CatCombatAbility.Hiss)
            {
                if (_actor.Holder == null) { return false; }
                _actor.SetPhase(CatCombatPhase.Ability);
            }
            else
            {
                if (!_actor.CanAct) { return false; }
                if (ability is CatCombatAbility.Pounce)
                {
                    var pounce = Settings.Ability(ability);
                    var travel = pounce.Power * Mathf.Max(0, pounce.CastSeconds - .3f);
                    target = FindTarget(Mathf.Min(pounce.Range, travel), 130);
                    if (target == null || !_actor.Motor.Grounded) { return false; }
                }
                if (ability == CatCombatAbility.Stomp && !_actor.Motor.Grounded) { return false; }
                _actor.SetPhase(CatCombatPhase.Ability);
            }
            _castingAbility = ability;
            _abilityTarget = target;
            _cooldowns[(int)ability] = Settings.Ability(ability).Cooldown;
            _actionElapsed = 0;
            _actionTriggered = _secondTrigger = false;
            _hitCount = 0;
            AbilityUsed?.Invoke(ability);
            return true;
        }

        private void TickAbility()
        {
            var tuning = Settings.Ability(_castingAbility);
            switch (_castingAbility)
            {
                case CatCombatAbility.Dash:
                    TriggerOnce(.13f, () =>
                    {
                        Rig.ApplyVelocityChange(transform.forward * tuning.Power -
                            Vector3.ProjectOnPlane(_actor.Body.linearVelocity, Vector3.up));
                    });
                    break;
                case CatCombatAbility.NineLives:
                    break;
                case CatCombatAbility.Hiss:
                    TriggerOnce(.23f, () =>
                    {
                        var holder = _actor.Holder;
                        if (holder == null) { return; }
                        holder.ReleaseHeld(Vector3.zero);
                        _actor.SetPhase(CatCombatPhase.Ability);
                        var away = Vector3.ProjectOnPlane(holder.transform.position - transform.position, Vector3.up).normalized;
                        holder.ReceiveHit(_actor, 8, away * tuning.Power + Vector3.up);
                    });
                    break;
                case CatCombatAbility.Pounce:
                    TriggerOnce(.3f, () =>
                    {
                        if (_abilityTarget == null) { return; }
                        var offset = Vector3.ProjectOnPlane(_abilityTarget.Body.position - _actor.Body.position, Vector3.up);
                        // Aim the ballistic arc at the target's feet. Close pounces have a
                        // shallow trajectory and the same horizontal speed as distant ones.
                        var flight = Mathf.Clamp(offset.magnitude / Mathf.Max(.1f, tuning.Power), .2f, .68f);
                        var rise = Mathf.Abs(Physics.gravity.y) * flight * .5f;
                        Rig.ApplyVelocityChange(offset.normalized * tuning.Power + Vector3.up * rise - _actor.Body.linearVelocity);
                    });
                    break;
                case CatCombatAbility.Anchor:
                case CatCombatAbility.Catnip:
                case CatCombatAbility.FluffUp:
                    TriggerOnce(_castingAbility == CatCombatAbility.Anchor ? .4f : .37f,
                        () => _actor.ApplyBuff(_castingAbility, tuning.Duration));
                    break;
                case CatCombatAbility.Stomp:
                    if (!_actionTriggered && _actionElapsed >= .43f && Rig.TryGetFootContact(out var ground))
                    {
                        _actionTriggered = true;
                        Stomp(ground + Vector3.up * .08f, tuning.Range, tuning.Power);
                    }
                    break;
                case CatCombatAbility.Hairball:
                    TriggerOnce(.33f, () => _effects.SpawnPuddle(_actor,
                        transform.position + transform.forward * 1.6f, 1.4f, tuning.Duration));
                    break;
                case CatCombatAbility.SharkAttack:
                    TriggerOnce(.53f, () => _effects.SpawnProjectile(_actor, transform.position + Vector3.up * .8f,
                        transform.forward * tuning.Range, .65f, 1.2f, 34, tuning.Power));
                    break;
                case CatCombatAbility.WindShurikens:
                    TriggerOnce(.3f, () => SpawnFan(-8, tuning));
                    if (!_secondTrigger && _actionElapsed >= .67f) { _secondTrigger = true; SpawnFan(8, tuning); }
                    break;
            }
            if (_actionElapsed < tuning.CastSeconds) { return; }
            _actor.SetPhase(CatCombatPhase.Free);
        }

        private void TriggerOnce(float time, Action action)
        {
            if (_actionTriggered || _actionElapsed < time) { return; }
            _actionTriggered = true;
            action();
        }

        // Called only after the arm has validated the contact tick, strike ID and impact speed.
        public void OnPunchContact(Rigidbody body, Vector3 point)
        {
            if (!isActiveAndEnabled || _actor.IsKnockedOut || _actor.Phase == CatCombatPhase.HitStun) { return; }
            var root = CatLocomotion.ResolveActorBody(body);
            if (root == null || root == _actor.Body) { return; }
            // The hand already validated and deduplicated this strike. Close strikes
            // have little run-up, so supplement the collision through the target rig.
            var damage = Settings.PunchDamage * _actor.DamageMultiplier;
            if (root.TryGetComponent<CatCombatant>(out var target))
            {
                var offset = Vector3.ProjectOnPlane(root.position - _actor.Body.position, Vector3.up);
                var direction = offset.sqrMagnitude > .001f ? offset.normalized : transform.forward;
                var close = 1 - Mathf.InverseLerp(.55f, .95f, offset.magnitude);
                var push = Settings.PunchImpulse * (1 + .25f * close);
                target.ReceiveHit(_actor, damage, direction * push + Vector3.up * Settings.PunchLiftImpulse);
            }
            else if (root.TryGetComponent<ICombatImpactReceiver>(out var receiver)) { receiver.ApplyImpact(point, Vector3.zero, damage); }
        }

        public void OnBodyImpact(Rigidbody body, Vector3 point)
        {
            if (!AcceptsBodyImpact) { return; }
            if (_castingAbility == CatCombatAbility.Dash)
            { Impact(body, point, 18, Settings.Ability(_castingAbility).Power * .5f, 1.2f); }
            else { Impact(body, point, 32, Settings.Ability(_castingAbility).Power, 2); }
        }

        private void Impact(Rigidbody body, Vector3 point, float damage, float strength, float lift)
        {
            var root = CatLocomotion.ResolveActorBody(body);
            if (root == null || root == _actor.Body || _hitCount == TargetCapacity) { return; }
            for (var i = 0; i < _hitCount; i++) { if (_hitBodies[i] == root) { return; } }
            var target = root.GetComponent<CatCombatant>();
            var receiver = root.GetComponent<ICombatImpactReceiver>();
            if (target == null && receiver == null) { return; }
            _hitBodies[_hitCount++] = root;
            var direction = Vector3.ProjectOnPlane((target != null ? root.position : point) - _actor.Body.position, Vector3.up);
            var impulse = (direction.sqrMagnitude > .001f ? direction.normalized : transform.forward) * strength + Vector3.up * lift;
            if (target != null) { target.ReceiveHit(_actor, damage, impulse); }
            else { receiver.ApplyImpact(point, impulse, damage); }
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
                if (body == _actor.Body || (!body.TryGetComponent<CatCombatant>(out _) &&
                    !body.TryGetComponent<ICombatImpactReceiver>(out _))) { continue; }
                var point = collider.ClosestPoint(origin);
                if (Blocked(origin, point, body)) { continue; }
                Impact(body, point, 28, impulse, 4);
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

        // Selection only steers Pounce. A physical body impact is still required.
        private CatCombatant FindTarget(float range, float angle)
        {
            var actors = CatCombatant.Active;
            CatCombatant best = null;
            var bestDistance = range * range;
            for (var i = 0; i < actors.Count; i++)
            {
                var target = actors[i];
                if (!IsTargetInCone(target, range, angle)) { continue; }
                var distance = (target.transform.position - transform.position).sqrMagnitude;
                if (distance >= bestDistance) { continue; }
                best = target;
                bestDistance = distance;
            }
            return best;
        }

        private bool IsTargetInCone(CatCombatant target, float range, float angle)
        {
            if (target == null || target == _actor || target.Motor.Suspended || target.gameObject.scene != gameObject.scene || !target.isActiveAndEnabled || target.IsKnockedOut) { return false; }
            var offset = Vector3.ProjectOnPlane(target.transform.position - transform.position, Vector3.up);
            return offset.sqrMagnitude <= range * range && offset.sqrMagnitude > .001f &&
                Vector3.Angle(transform.forward, offset) <= angle * .5f;
        }

        private void SpawnFan(float offset, CatAbilityTuning tuning)
        {
            for (var i = -1; i <= 1; i++)
            {
                var direction = Quaternion.AngleAxis(i * 18 + offset, Vector3.up) * transform.forward;
                _effects.SpawnProjectile(_actor, transform.position + Vector3.up, direction * tuning.Range,
                    .24f, 1.2f, 18, tuning.Power);
            }
        }

        private void BeginAction(CatCombatPhase phase)
        {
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
