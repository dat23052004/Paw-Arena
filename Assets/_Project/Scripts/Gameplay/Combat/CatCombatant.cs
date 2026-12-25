using System;
using System.Collections.Generic;
using PawArena.Gameplay.Characters;
using PawArena.Core.Match;
using UnityEngine;

namespace PawArena.Gameplay.Combat
{
    /// <summary>Health, reactions, temporary statuses and physical grab links shared by players and targets.</summary>
    [DisallowMultipleComponent]
    [RequireComponent(typeof(CatLocomotion), typeof(Rigidbody), typeof(CapsuleCollider))]
    public sealed class CatCombatant : MonoBehaviour
    {
        private static readonly List<CatCombatant> ActiveCombatants = new(16);

        [SerializeField] private CatCombatSettings _settings;
        [SerializeField] private CatLocomotion _motor;
        [SerializeField] private bool _isPlayer;

        private Rigidbody _body;
        private CapsuleCollider _capsule;
        private Vector3 _spawnPosition;
        private Quaternion _spawnRotation;
        private float _phaseRemaining;
        private float _hitImmunity;
        private float _anchorRemaining;
        private float _catnipRemaining, _catnipBlend, _anchorAirTime;
        private uint _anchorJumps;
        public bool Anchored => _anchorRemaining > 0;
        public float CatnipBlend => _catnipBlend;
        private float _fluffRemaining;
        private float _slipRemaining, _slipScale;
        private float _struggleAge, _escapeGrace;
        private Vector2Int _lastStruggle;
        private CatCombatant _escapedFrom;
        private bool _gripExhausted;
        public float GripStrength { get; private set; } = 1f;
        public bool CanStartGrip => !_gripExhausted;
        public int StruggleCount { get; private set; }
        public float StruggleLean => Holder != null && StruggleCount > 0
            ? (_lastStruggle.x + _lastStruggle.y) * Mathf.SmoothStep(1, 0, _struggleAge / .24f) : 0;
        private float _lastAttackedAt = float.NegativeInfinity;
        private bool _initialized;
        private bool _automaticRingOutRecovery = true;
        private CatCombatant _lastAttacker;
        private CatCombatant _thrower;
        private float _throwRemaining;
        public bool AwaitingThrowImpact => _thrower != null && _throwRemaining > 0;

        public static IReadOnlyList<CatCombatant> Active => ActiveCombatants;
        public CatCosmetics Cosmetics { get; internal set; }
        public CatCombatSettings Settings => _settings;
        public CatLocomotion Motor => _motor;
        public Rigidbody Body => _body;
        public CapsuleCollider Capsule => _capsule;
        public bool IsPlayer => _isPlayer;
        public int TeamIndex { get; private set; } = MatchParticipant.NoTeam;
        public void SetMatchTeam(int teamIndex) => TeamIndex = teamIndex;
        public bool IsTeammate(CatCombatant other) =>
            other != null && other != this && TeamIndex != MatchParticipant.NoTeam && other.TeamIndex == TeamIndex;
        public float Health { get; private set; }
        public float HealthNormalized => _settings == null ? 0 : Health / _settings.MaxHealth;
        public CatCombatPhase Phase { get; private set; } = CatCombatPhase.Free;
        public float PhaseRemaining => _phaseRemaining;
        public CatCombatant Held { get; private set; }
        public CatCombatant Holder { get; private set; }
        public bool IsKnockedOut => Phase == CatCombatPhase.KnockedOut;
        public bool CanAct => Phase == CatCombatPhase.Free;
        public bool CanMove => Phase is CatCombatPhase.Free or CatCombatPhase.Punch or CatCombatPhase.Grab or
            CatCombatPhase.Holding or CatCombatPhase.Lifting or CatCombatPhase.Carrying;
        public bool CanTurn => Phase is CatCombatPhase.Free or CatCombatPhase.Punch or CatCombatPhase.Grab or
            CatCombatPhase.Holding or CatCombatPhase.Lifting or CatCombatPhase.Carrying or CatCombatPhase.Throwing;
        public bool FluffReady => _fluffRemaining > 0;
        public float AnchorRemaining => _anchorRemaining;
        internal float ConsumePunchScale()
        {
            if (!FluffReady) { return 1; }
            _fluffRemaining = 0;
            return _settings.FluffUp.PunchMultiplier;
        }
        public float KnockbackMultiplier => Anchored ? _settings.Anchor.KnockbackScale : 1;
        public float MovementMultiplier => (Anchored ? _settings.Anchor.SpeedScale : 1 + _settings.Catnip.SpeedBonus * _catnipBlend) *
            (_slipRemaining > 0 ? _slipScale : 1);
        /// <summary>Gets the most recent combatant that successfully hit or grabbed this actor.</summary>
        public CatCombatant LastAttacker => _lastAttacker;
        /// <summary>Gets the unscaled timestamp of the most recent accepted attack.</summary>
        public float LastAttackedAt => _lastAttackedAt;
        public event Action<CatCombatant> Changed;
        public event Action<CatCombatant, CatCombatant> HitReceived;
        public event Action<CatCombatant> KnockedOut;

        private void Awake() => Initialize();

        private void OnEnable()
        {
            if (!ActiveCombatants.Contains(this)) { ActiveCombatants.Add(this); }
        }

        private void Start() => SetSpawn(transform.position, transform.rotation);

        private void Update() => Step(Time.deltaTime);

        private void OnDisable()
        {
            _thrower = null;
            ActiveCombatants.Remove(this);
            ReleaseHeld(Vector3.zero);
            if (Holder != null) { Holder.ReleaseHeld(Vector3.zero); }
            _motor?.SetSpeedMultiplier(1);
            _motor?.SetMovementControl(true);
        }

        /// <summary>Idempotent setup for runtime and isolated tests.</summary>
        public void Initialize()
        {
            if (_initialized) { return; }
            if (_settings == null || _motor == null)
            {
                Debug.LogError($"{nameof(CatCombatant)} requires settings and locomotion.", this);
                enabled = false;
                return;
            }
            _motor.Initialize();
            _body = GetComponent<Rigidbody>();
            _capsule = GetComponent<CapsuleCollider>();
            Health = _settings.MaxHealth;
            _spawnPosition = transform.position;
            _spawnRotation = transform.rotation;
            if (!ActiveCombatants.Contains(this)) { ActiveCombatants.Add(this); }
            _initialized = true;
        }

        /// <summary>Advances reactions and status effects without allocating.</summary>
        public void Step(float delta)
        {
            Initialize();
            if (!_initialized || !float.IsFinite(delta) || delta <= 0) { return; }
            StepGrip(delta);
            _throwRemaining = Mathf.Max(0, _throwRemaining - delta);
            _hitImmunity = Mathf.Max(0, _hitImmunity - delta);
            if (Anchored)
            {
                _anchorAirTime = _motor.Grounded ? 0 : _anchorAirTime + delta;
                if (_anchorAirTime > _settings.Anchor.AirGrace || _motor.PhysicalActor.AcceptedJumps != _anchorJumps ||
                    Phase == CatCombatPhase.Carried || _motor.PhysicalActor.Fallen) { _anchorRemaining = 0; }
            }
            _anchorRemaining = Mathf.Max(0, _anchorRemaining - delta);
            _catnipRemaining = Mathf.Max(0, _catnipRemaining - delta);
            if (_catnipRemaining > 0 || _catnipBlend > 0)
            {
                float ramp = Mathf.Max(.001f, _settings.Catnip.RampSeconds);
                _catnipBlend = Mathf.MoveTowards(_catnipBlend, Mathf.Clamp01(_catnipRemaining / ramp), delta / ramp);
            }
            _fluffRemaining = Mathf.Max(0, _fluffRemaining - delta);
            _slipRemaining = Mathf.Max(0, _slipRemaining - delta);
            if (_escapeGrace > 0)
            {
                _escapeGrace = Mathf.Max(0, _escapeGrace - delta);
                if (_escapeGrace == 0) { _escapedFrom = null; }
            }
            if (StruggleCount > 0 && (_struggleAge += delta) > _settings.StruggleResetSeconds)
            { ResetStruggle(); }
            _motor.SetSpeedMultiplier(MovementMultiplier);
            if (transform.position.y < _settings.RingOutY)
            {
                if (_automaticRingOutRecovery)
                {
                    Respawn();
                }

                return;
            }
            if (_phaseRemaining <= 0) { return; }
            _phaseRemaining = Mathf.Max(0, _phaseRemaining - delta);
            if (_phaseRemaining > 0) { return; }
            if (Phase == CatCombatPhase.KnockedOut)
            {
                Health = Mathf.Max(_settings.MaxHealth * .5f, 1);
                _hitImmunity = .8f;
            }
            if (Holder == null && Held == null) { SetPhase(CatCombatPhase.Free); }
            Changed?.Invoke(this);
        }

        /// <summary>Sets the point used by ring-out recovery and manual reset.</summary>
        public void SetSpawn(Vector3 position, Quaternion rotation)
        {
            _spawnPosition = position;
            _spawnRotation = rotation;
        }

        /// <summary>
        /// Enables legacy self-respawn outside matches. Authoritative matches disable this so the
        /// server can confirm elimination before presentation moves the actor.
        /// </summary>
        public void SetAutomaticRingOutRecovery(bool enabled)
        {
            _automaticRingOutRecovery = enabled;
        }

        /// <summary>Applies a validated hit once, including health, reaction and impulse.</summary>
        public bool ReceiveHit(CatCombatant attacker, float damage, Vector3 impulse)
        {
            Initialize();
            if (IsTeammate(attacker) || !_initialized || !isActiveAndEnabled || _motor.Suspended || _hitImmunity > 0 || IsKnockedOut) { return false; }
            RecordAttacker(attacker);
            if (Holder != null) { Holder.ReleaseHeld(Vector3.zero); }
            ReleaseHeld(Vector3.zero);
            Health = Mathf.Max(0, Health - Mathf.Max(0, damage));
            _thrower = null;
            if (impulse.sqrMagnitude > 0) { _motor.PhysicalActor.ApplyVelocityChange(impulse * KnockbackMultiplier); }
            _hitImmunity = _settings.HitImmunitySeconds;
            if (Health <= 0)
            {
                SetPhase(CatCombatPhase.KnockedOut, _settings.KnockoutSeconds);
                KnockedOut?.Invoke(this);
            }
            else { SetPhase(CatCombatPhase.HitStun, _settings.HitStunSeconds); }
            if (attacker != null && attacker != this && damage > 0)
            { attacker.Cosmetics?.ShowHit(this); }
            HitReceived?.Invoke(attacker, this);
            Changed?.Invoke(this);
            return true;
        }

        private void ResetStruggle()
        {
            StruggleCount = 0;
            _struggleAge = 0;
            _lastStruggle = Vector2Int.zero;
        }

        // A click has no direction. Alternate the torso impulse on the current axis,
        // including when the previous effort came from the keyboard.
        public void TryStruggleClick() => TryStruggle(StruggleCount == 0 ? Vector2Int.left : -_lastStruggle);

        // A press must oppose the previous press. Holding a key or pressing both
        // directions at once cannot free a character, even across a lift transition.
        public void TryStruggle(Vector2Int direction)
        {
            if (Holder == null || Phase is not (CatCombatPhase.Held or CatCombatPhase.Carried) ||
                direction.sqrMagnitude != 1 || (StruggleCount > 0 && (_struggleAge < .09f || direction != -_lastStruggle))) { return; }
            _lastStruggle = direction;
            _struggleAge = 0;
            StruggleCount++;
            if (StruggleCount < _settings.StrugglePresses) { return; }
            EscapeGrip();
        }

        internal void EscapeGrip(float? grace = null)
        {
            if (Holder == null) { return; }
            _escapedFrom = Holder;
            _escapeGrace = grace ?? _settings.EscapeGraceSeconds;
            Holder.ReleaseHeld(Vector3.zero);
        }

        private void StepGrip(float delta)
        {
            // Only the holder spends stamina, and only after the two hand joints attach.
            if (Held == null)
            {
                if (GripStrength >= 1f) { return; }
                GripStrength = Mathf.Min(1f, GripStrength + delta / _settings.GripRefillSeconds);
                if (GripStrength >= _settings.GripRestartFraction) { _gripExhausted = false; }
                return;
            }

            // A throw already in progress owns the release impulse.
            if (Phase == CatCombatPhase.Throwing) { return; }
            bool lifting = Phase is CatCombatPhase.Lifting or CatCombatPhase.Carrying;
            float duration = lifting ? _settings.GripLiftSeconds : _settings.GripHoldSeconds;
            GripStrength = Mathf.Max(0f, GripStrength - delta / duration);
            if (GripStrength > 0f) { return; }
            _gripExhausted = true;
            ReleaseHeld(Vector3.zero);
        }

        // Called for targeting and again before the two physical hand joints are created.
        public bool CanGrip(CatCombatant target)
        {
            if (target == null || target == this || IsTeammate(target) || !target.isActiveAndEnabled || target.IsKnockedOut ||
                target.Motor.Suspended || target.Held != null || Holder != null) { return false; }
            return CanStartGrip && Phase == CatCombatPhase.Grab && Held == null && target.Holder == null &&
                !(target._escapeGrace > 0 && target._escapedFrom == this);
        }

        public void OnGripAttached(CatCombatant target)
        {
            if (!CanGrip(target)) { return; }
            Held = target;
            target.Holder = this;
            target.ResetStruggle();
            target._thrower = null;
            target.RecordAttacker(this);
            SetPhase(CatCombatPhase.Holding);
            target.SetPhase(CatCombatPhase.Held);
        }

        public void OnGripDetached(CatCombatant target)
        {
            if (target == null || Held != target) { return; }
            Held = null;
            target.Holder = null;
            target.ResetStruggle();
            if (target.Phase is CatCombatPhase.Held or CatCombatPhase.Carried)
            { target.SetPhase(CatCombatPhase.Free); }
            if (Phase is CatCombatPhase.Holding or CatCombatPhase.Lifting or CatCombatPhase.Carrying or CatCombatPhase.Throwing)
            { SetPhase(CatCombatPhase.Free); }
        }

        public void SetPhase(CatCombatPhase phase, float duration = 0)
        {
            var wasOut = IsKnockedOut;
            Phase = phase;
            _phaseRemaining = Mathf.Max(0, duration);
            if (wasOut != IsKnockedOut) { _motor.PhysicalActor.SetKnockedOut(IsKnockedOut); }
            _motor.SetMovementControl(CanMove || CanTurn);
            if (!CanMove && CanTurn) { _motor.ClearMovementInput(); }
            Changed?.Invoke(this);
        }

        /// <summary>Detach both hands before imparting the throw to the released rig.</summary>
        public void ReleaseHeld(Vector3 impulse)
        {
            var target = Held;
            _motor?.PhysicalActor?.DropGrips();
            if (target == null) { return; }
            OnGripDetached(target);
            if (impulse.sqrMagnitude <= .01f) { return; }
            target.RecordAttacker(this);
            target.SetPhase(CatCombatPhase.HitStun, _settings.HitStunSeconds);
            target._thrower = this;
            target._throwRemaining = 1.25f;
            target._motor.PhysicalActor.ApplyVelocityChange(impulse * target.KnockbackMultiplier);
        }

        // The release only launches. Charge the original throw damage once, on impact.
        public void OnThrowImpact(Rigidbody body, float normalSpeed)
        {
            if (!AwaitingThrowImpact || normalSpeed < 2.5f) { return; }
            var other = CatLocomotion.ResolveActorBody(body);
            if (other == _body || other == _thrower.Body) { return; }
            var source = _thrower;
            _thrower = null;
            ReceiveHit(source, source.Settings.PunchDamage, Vector3.zero);
        }

        /// <summary>Activates one of the three persistent ability statuses.</summary>
        public void ApplyBuff(CatCombatAbility ability, float duration)
        {
            switch (ability)
            {
                case CatCombatAbility.Anchor:
                    _anchorAirTime = 0;
                    _anchorJumps = _motor.PhysicalActor.AcceptedJumps;
                    _anchorRemaining = Mathf.Max(_anchorRemaining, duration);
                    break;
                case CatCombatAbility.Catnip: _catnipRemaining = Mathf.Max(_catnipRemaining, duration); break;
                case CatCombatAbility.FluffUp: _fluffRemaining = Mathf.Max(_fluffRemaining, duration); break;
            }
            Changed?.Invoke(this);
        }

        /// <summary>Applies temporary traction loss without combat attribution.</summary>
        public void ApplySlip(float duration) => ApplySlip(null, duration);

        /// <summary>Applies temporary traction loss and remembers its source for ring-out credit.</summary>
        public void ApplySlip(CatCombatant attacker, float duration, float speedScale = .55f)
        {
            if (IsTeammate(attacker)) { return; }
            _slipScale = speedScale;
            RecordAttacker(attacker);
            _slipRemaining = Mathf.Max(_slipRemaining, duration);
        }

        /// <summary>Nine Lives immediately restores an incapacitated combatant.</summary>
        public bool ReviveFromNineLives()
        {
            if (!IsKnockedOut || !_motor.PhysicalActor.HasRecoveryFloor || Body.position.y < _settings.RingOutY)
            { return false; }
            Health = Mathf.Clamp(_settings.NineLives.Health, 1, _settings.MaxHealth);
            _hitImmunity = _settings.NineLives.ImmunitySeconds;
            SetPhase(CatCombatPhase.Ability);
            return true;
        }

        /// <summary>Restores combat state at the registered spawn without replacing the object.</summary>
        public void Respawn()
        {
            if (Holder != null) { Holder.ReleaseHeld(Vector3.zero); }
            ReleaseHeld(Vector3.zero);
            Health = _settings.MaxHealth;
            GripStrength = 1f;
            _gripExhausted = false;
            _hitImmunity = 1;
            _anchorRemaining = _catnipRemaining = _fluffRemaining = _slipRemaining = _catnipBlend = 0;
            _escapeGrace = 0;
            _escapedFrom = null;
            ResetStruggle();
            _thrower = null;
            _lastAttacker = null;
            _lastAttackedAt = float.NegativeInfinity;
            _motor.SetSuspended(false);
            _motor.SetSpeedMultiplier(1);
            _motor.SetMovementControl(true);
            _motor.Warp(_spawnPosition, _spawnRotation);
            SetPhase(CatCombatPhase.Free);
            Changed?.Invoke(this);
        }

        private void RecordAttacker(CatCombatant attacker)
        {
            if (attacker == null || attacker == this)
            {
                return;
            }

            _lastAttacker = attacker;
            _lastAttackedAt = Time.unscaledTime;
        }
    }
}
