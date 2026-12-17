using System;
using System.Collections.Generic;
using PawArena.Gameplay.Combat;
using PawArena.Gameplay.Match;
using PawArena.Gameplay.Player;
using UnityEngine;

namespace PawArena.Gameplay.Maps
{
    /// <summary>Host-owned three-seat launch objective. Timing comes from the map timeline.</summary>
    [DisallowMultipleComponent, RequireComponent(typeof(ArenaMapRuntime))]
    public sealed class RocketRoundController : MonoBehaviour
    {
        [Header("Seat interaction")]
        [SerializeField, Min(.1f)] private float _seatRange = 1.25f;
        [SerializeField, Min(1)] private int _hitsToEject = 3;
        [SerializeField, Min(.1f)] private float _hitRecoverySeconds = 4;
        [SerializeField, Min(.1f)] private float _reseatCooldown = 1.25f;
        [SerializeField, Min(0)] private float _ejectSpeed = 5;
        [Header("Launch")]
        [SerializeField, Min(1)] private float _launchHeight = 45;
        [SerializeField, Min(.1f)] private float _launchDuration = 4;
        private readonly Transform[] _seats = new Transform[3];
        private readonly int[] _occupants = { -1, -1, -1 };
        private readonly List<Transform> _hinges = new(6);
        private readonly List<Quaternion> _hingeRest = new(6);
        private readonly List<string> _winners = new(3);
        private readonly RaycastHit[] _accessHits = new RaycastHit[16];
        private ArenaMapRuntime _map;
        private Transform _vehicle;
        private Rider[] _riders = Array.Empty<Rider>();
        private Vector3 _vehicleRest;
        private double _launchTime;
        private bool _launched, _resolved;
        /// <summary>Whether the local player may occupy a nearby free seat.</summary>
        public bool CanSit => !_launched && FindLocalRider(out var i) && FindSeat(i) >= 0;
        /// <summary>Whether the local actor is currently attached to a seat.</summary>
        public bool IsLocalSeated => FindLocalRider(out var i) && _riders[i].Seat >= 0;
        private sealed class Rider
        {
            public LocalMatchActor Actor;
            public CatPlayerCombat Combat;
            public CatPlayerController Input;
            public RocketSeatPose Pose;
            public Func<CatPlayerCombat, bool> PreviousInteraction;
            public int Seat = -1, Hits;
            public float NextSeat, LastHit;
            public bool InputWasEnabled;
        }
        private void Awake()
        {
            _map = GetComponent<ArenaMapRuntime>();
            foreach (var node in _map.Geometry.GetComponentsInChildren<Transform>(true))
            {
                if (node.name == "Rocket_Assembly") { _vehicle = node; }
                for (var i = 0; i < 3; i++)
                { if (node.name == "SeatAnchor_0" + (i + 1)) { _seats[i] = node; } }
                if (node.name.StartsWith("Rear_Hinge_", StringComparison.Ordinal))
                { _hinges.Add(node); _hingeRest.Add(node.localRotation); }
            }
            if (_vehicle == null || _seats[0] == null || _seats[1] == null || _seats[2] == null)
            { Debug.LogError("Rocket requires its authored vehicle and three seat markers.", this); enabled = false; }
        }
        private void OnEnable()
        {
            _map.RoundStarted += Begin;
            _map.RoundEnded += Stop;
            _map.ParticipantLeaving += ReleaseParticipant;
            _map.MilestoneReached += OnMilestone;
        }
        private void OnDisable()
        {
            _map.RoundStarted -= Begin;
            _map.RoundEnded -= Stop;
            _map.ParticipantLeaving -= ReleaseParticipant;
            _map.MilestoneReached -= OnMilestone;
            Stop();
        }
        private void Begin()
        {
            _vehicleRest = _vehicle.localPosition;
            _riders = new Rider[_map.Actors.Count];
            for (var i = 0; i < _riders.Length; i++)
            {
                var actor = _map.Actors[i];
                var combat = actor.Instance.GetComponent<CatPlayerCombat>();
                var pose = actor.Instance.GetComponent<RocketSeatPose>();
                if (pose == null) { pose = actor.Instance.AddComponent<RocketSeatPose>(); }
                _riders[i] = new Rider { Actor = actor, Combat = combat, Pose = pose,
                    Input = actor.Instance.GetComponent<CatPlayerController>(), PreviousInteraction = combat?.PrimaryInteraction };
                if (combat != null) { combat.PrimaryInteraction = TryPrimaryInteraction; }
                if (actor.Combatant != null) { actor.Combatant.HitReceived += OnHit; }
            }
        }
        private bool FindLocalRider(out int index)
        {
            for (var i = 0; i < _riders.Length; i++)
            { if (_riders[i].Actor.PlayerId == _map.LocalPlayerId) { index = i; return true; } }
            index = -1; return false;
        }
        private int FindSeat(int index)
        {
            var rider = _riders[index];
            if (!_map.HasRoundStarted || _launched || rider.Seat >= 0 || rider.Actor.IsEliminated ||
                Time.time < rider.NextSeat || rider.Actor.Combatant == null || !rider.Actor.Combatant.CanAct ||
                rider.Actor.Combatant.Held != null || rider.Actor.Combatant.Holder != null) { return -1; }
            var origin = rider.Actor.Transform.position + Vector3.up * rider.Pose.HipHeight;
            var closest = _seatRange * _seatRange; var result = -1;
            for (var seat = 0; seat < _seats.Length; seat++)
            {
                var delta = _seats[seat].position - origin;
                if (_occupants[seat] >= 0 || delta.sqrMagnitude > closest) { continue; }
                var blocked = false;
                var count = Physics.RaycastNonAlloc(origin, delta.normalized, _accessHits,
                    Mathf.Max(0, delta.magnitude - .2f), ~0, QueryTriggerInteraction.Ignore);
                for (var hit = 0; hit < count; hit++)
                {
                    var hitTransform = _accessHits[hit].transform;
                    if (hitTransform.IsChildOf(rider.Actor.Transform) || hitTransform.IsChildOf(_seats[seat].parent)) { continue; }
                    blocked = true; break;
                }
                if (!blocked) { result = seat; closest = delta.sqrMagnitude; }
            }
            return result;
        }
        private bool TryPrimaryInteraction(CatPlayerCombat combat)
        {
            for (var i = 0; i < _riders.Length; i++)
            {
                var rider = _riders[i];
                if (rider.Combat != combat) { continue; }
                if (rider.Seat >= 0) { return true; }
                var seat = FindSeat(i);
                if (seat < 0) { return rider.PreviousInteraction?.Invoke(combat) ?? false; }
                rider.Seat = seat; rider.Hits = 0; _occupants[seat] = i;
                rider.InputWasEnabled = rider.Input != null && rider.Input.InputEnabled;
                rider.Input?.SetInputEnabled(false);
                combat.ClearInput();
                rider.Actor.Motor.SetSuspended(true);
                rider.Pose.SetSeated(true);
                PositionRider(rider, false);
                return true;
            }
            return false;
        }
        private void PositionRider(Rider rider, bool interpolate)
        {
            var seat = _seats[rider.Seat];
            // Authored seats face away from the rear wall, toward local -Z after FBX axis conversion.
            var rotation = _map.transform.rotation * Quaternion.Euler(0, 180, 0);
            var position = seat.position - Vector3.up * rider.Pose.HipHeight;
            var body = rider.Actor.Motor.Body;
            if (interpolate) { body.MovePosition(position); body.MoveRotation(rotation); }
            else { body.position = position; body.rotation = rotation; rider.Actor.Transform.SetPositionAndRotation(position, rotation); }
        }
        private void OnHit(CatCombatant attacker, CatCombatant target)
        {
            for (var i = 0; i < _riders.Length; i++)
            {
                var rider = _riders[i];
                if (rider.Seat < 0 || rider.Actor.Combatant != target) { continue; }
                if (!_launched)
                {
                    if (Time.time - rider.LastHit > _hitRecoverySeconds) { rider.Hits = 0; }
                    rider.LastHit = Time.time;
                    rider.Hits++;
                    if (rider.Hits >= _hitsToEject || target.IsKnockedOut) { Release(i, true); return; }
                }
                // ReceiveHit temporarily resumes the motor; a still-attached seat must regain it.
                target.Motor.SetSuspended(true);
                return;
            }
        }
        private void FixedUpdate()
        {
            if (!_map.HasRoundStarted) { return; }
            for (var i = 0; i < _riders.Length; i++)
            {
                var rider = _riders[i];
                if (rider.Seat < 0) { continue; }
                if (!_launched && (rider.Actor.IsEliminated || rider.Actor.Combatant.Holder != null))
                { Release(i, true); continue; }
                rider.Actor.Motor.SetSuspended(true);
                rider.Combat?.ClearInput();
                PositionRider(rider, true);
            }
        }
        private void OnMilestone(MapTimelineMilestone milestone)
        {
            if (milestone.EventId != "rocket.launch" || _launched) { return; }
            _launched = true;
            _launchTime = milestone.SecondsAfterRoundStart;
            for (var i = 0; i < _occupants.Length; i++)
            {
                var index = _occupants[i];
                if (index >= 0 && !_riders[index].Actor.IsEliminated) { _winners.Add(_riders[index].Actor.PlayerId); }
            }
            // Once launched, scenery cannot catch the moving vehicle or permit late boarding.
            foreach (var collider in _vehicle.GetComponentsInChildren<Collider>()) { collider.enabled = false; }
        }
        private void Update()
        {
            if (!_map.HasRoundStarted || !_launched || _resolved) { return; }
            var elapsed = Mathf.Max(0, (float)(_map.ElapsedSeconds - _launchTime));
            var release = Mathf.Clamp01(elapsed / .6f);
            for (var i = 0; i < _hinges.Count; i++)
            {
                var sign = _hinges[i].name.EndsWith("_L", StringComparison.Ordinal) ? -1 : 1;
                _hinges[i].localRotation = _hingeRest[i] * Quaternion.AngleAxis(sign * 80 * release, Vector3.forward);
            }
            var travel = Mathf.Clamp01((elapsed - .6f) / Mathf.Max(.1f, _launchDuration - .6f));
            _vehicle.localPosition = _vehicleRest + Vector3.up * (_launchHeight * travel * travel);
            if (elapsed < _launchDuration) { return; }
            _resolved = true;
            _map.CompleteObjective(_winners);
        }
        private void Release(int index, bool eject)
        {
            var rider = _riders[index];
            if (rider.Seat < 0) { return; }
            var seat = _seats[rider.Seat];
            _occupants[rider.Seat] = -1; rider.Seat = -1;
            rider.NextSeat = Time.time + _reseatCooldown;
            rider.Pose.SetSeated(false);
            rider.Actor.Motor.SetSuspended(false);
            rider.Input?.SetInputEnabled(rider.InputWasEnabled);
            if (eject)
            {
                var forward = _map.transform.TransformDirection(Vector3.back);
                rider.Actor.Motor.Warp(seat.position + forward * .9f - Vector3.up * .55f, rider.Actor.Transform.rotation);
                rider.Actor.Motor.PhysicalActor.ApplyVelocityChange(forward * _ejectSpeed + Vector3.up * 2);
            }
        }
        private void ReleaseParticipant(string id)
        {
            for (var i = 0; i < _riders.Length; i++)
            { if (_riders[i].Actor.PlayerId == id) { Release(i, false); } }
        }
        private void Stop()
        {
            for (var i = 0; i < _riders.Length; i++)
            {
                var rider = _riders[i];
                Release(i, false);
                if (rider.Combat != null && rider.Combat.PrimaryInteraction == TryPrimaryInteraction)
                { rider.Combat.PrimaryInteraction = rider.PreviousInteraction; }
                if (rider.Actor.Combatant != null) { rider.Actor.Combatant.HitReceived -= OnHit; }
            }
            _riders = Array.Empty<Rider>();
        }
    }
}
