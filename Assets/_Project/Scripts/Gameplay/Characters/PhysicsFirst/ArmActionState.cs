using UnityEngine;

namespace PawArena.Gameplay.Characters.PhysicsFirst
{
    /// <summary>One independent arm's simulation-clock state. Gripping is separate feedback, never inferred from reach.</summary>
    public sealed class ArmActionState
    {
        public enum Phase { Relaxed, PunchWindup, PunchLoading, PunchStrike, PunchFollowThrough, PunchRecovery, GrabReach, GrabHold, Lift, Release, Disabled }
        private readonly ArmActionProfile _profile;
        private float _elapsed;
        private readonly int[] _hitActors = new int[16];
        private int _hitCount;
        public Phase State { get; private set; }
        public uint StrikeId { get; private set; }
        public uint RejectedPunches { get; private set; }
        public float Strength { get; private set; }
        public float Progress => Mathf.Clamp01(_elapsed / Duration);
        public bool Punching => State is >= Phase.PunchWindup and <= Phase.PunchRecovery;
        // The fist is still travelling into contact during the first part of follow-through.
        public bool HitWindow => State == Phase.PunchStrike ||
            (State == Phase.PunchFollowThrough && _elapsed < Mathf.Min(.042f, _profile.FollowThroughSeconds * .6f));
        public bool CanPunch => State is Phase.Relaxed or Phase.Release;
        public float SwingHeight { get; private set; }
        public float LoadVariation { get; private set; }
        private float _rhythm;
        private float LoadTime => _profile.LoadingSeconds * (1 + .3f * _rhythm);
        private float ReturnTime => _profile.RecoverySeconds * (1 + _rhythm);

        // Sample once per accepted swing. Different periods keep height, loading and
        // tempo independent without consuming the game's random stream.
        private void BeginSwing(int sequence)
        {
            SwingHeight = Mathf.Sin(sequence * 2.17f) * _profile.SwingVariation;
            LoadVariation = Mathf.Sin(sequence * 1.31f) * _profile.SwingVariation;
            _rhythm = -Mathf.Sin(sequence * 2.43f) * _profile.RhythmVariation;
            Blocked = false;
            StrikeId++;
            _hitCount = 0;
            Change(Phase.PunchWindup);
        }
        public bool Blocked { get; private set; }
        public void YieldToContact()
        {
            if (HitWindow) { Blocked = true; }
        }
        public void CancelPunch()
        {
            if (!Punching) { return; }
            Change(Phase.Relaxed);
            Strength = 0;
            Blocked = false;
        }
        // Keep reach independent of the damage window and the opposite hand's start time.
        public float Retraction => State == Phase.PunchRecovery
            ? Mathf.InverseLerp(Blocked ? 0 : _profile.PunchReachHold, 1, Progress) : 0;
        // Carry the chest forward before the elbow opens. Release it with the returning arm,
        // independently of the other shoulder winding back for the next punch.
        public float ReachWeight
        {
            get
            {
                if (State == Phase.PunchRecovery) { return Mathf.SmoothStep(1, 0, Retraction); }
                if (State == Phase.PunchFollowThrough) { return 1; }
                if (State is not (Phase.PunchLoading or Phase.PunchStrike)) { return 0; }
                var lead = LoadTime * .68f;
                var elapsed = State == Phase.PunchLoading ? _elapsed - (LoadTime - lead) : lead + _elapsed;
                return Mathf.SmoothStep(0, 1, elapsed / (lead + .62f * _profile.StrikeSeconds));
            }
        }
        // Shoulder leads the fist by a few simulation steps.
        public float PunchTwist => State switch
        {
            Phase.PunchWindup => Mathf.SmoothStep(0, -.48f, Progress),
            Phase.PunchLoading => Progress < .6f ? Mathf.SmoothStep(-.48f, -.65f, Progress / .6f) :
                Mathf.SmoothStep(-.65f, -.23f, (Progress - .6f) / .4f),
            Phase.PunchStrike => Mathf.SmoothStep(-.23f, 1, Progress / .47f),
            Phase.PunchFollowThrough => Mathf.SmoothStep(1, Blocked ? .86f : 1.04f, Progress),
            Phase.PunchRecovery => Mathf.SmoothStep(Blocked ? .86f : 1.04f, 0, Retraction),
            _ => 0
        };
        private float Duration => State switch
        {
            Phase.PunchWindup => _profile.WindupSeconds,
            Phase.PunchLoading => LoadTime,
            Phase.PunchStrike => _profile.StrikeSeconds,
            Phase.PunchFollowThrough => _profile.FollowThroughSeconds,
            Phase.PunchRecovery => ReturnTime,
            _ => _profile.RecoverySeconds
        };
        public float PunchProgress
        {
            get
            {
                if (!Punching) { return 0; }
                var elapsed = _elapsed;
                if (State > Phase.PunchWindup) { elapsed += _profile.WindupSeconds; }
                if (State > Phase.PunchLoading) { elapsed += LoadTime; }
                if (State > Phase.PunchStrike) { elapsed += _profile.StrikeSeconds; }
                if (State > Phase.PunchFollowThrough) { elapsed += _profile.FollowThroughSeconds; }
                return Mathf.Clamp01(elapsed / (_profile.WindupSeconds + LoadTime +
                    _profile.StrikeSeconds + _profile.FollowThroughSeconds + ReturnTime));
            }
        }

        public bool CanAcquire => State == Phase.GrabReach;
        public ArmActionState(ArmActionProfile profile) { _profile = profile; }
        public void Reset() { State = Phase.Relaxed; _elapsed = Strength = 0; _hitCount = 0; Blocked = false; }
        public void Tick(bool active, bool punch, bool grabHeld, bool attached, bool lift, float dt, int sequence = 0)
        {
            _elapsed += dt;
            if (!active) { Change(Phase.Disabled); Strength = 0; return; }
            if (State == Phase.Disabled) { Change(Phase.Relaxed); }
            if (attached) { Change(lift ? Phase.Lift : Phase.GrabHold); }
            else if (State == Phase.GrabHold || State == Phase.Lift) { Change(Phase.Release); }
            if (!attached)
            {
                // Carry fractional ticks forward so physics rounding cannot lengthen a combo.
                while (Punching && _elapsed + 1e-6f >= Duration)
                {
                    _elapsed = Mathf.Max(0, _elapsed - Duration);
                    State = State == Phase.PunchRecovery ? Phase.Relaxed : State + 1;
                }
                if (State == Phase.Release && _elapsed >= Duration) { Change(Phase.Relaxed); }
                if (grabHeld && (State == Phase.Relaxed || State == Phase.PunchRecovery || State == Phase.Release)) { Change(Phase.GrabReach); }
                if (!grabHeld && State == Phase.GrabReach) { Change(Phase.Release); }
            }
            if (punch)
            {
                if (!attached && !grabHeld && CanPunch) { BeginSwing(sequence); }
                else { RejectedPunches++; }
            }
            if (Punching)
            {
                Strength = State switch
                {
                    Phase.PunchWindup => Mathf.Lerp(.22f, 1, Progress),
                    Phase.PunchRecovery => Mathf.SmoothStep(1, 0, Retraction),
                    _ => 1
                };
                return;
            }
            var effort = State switch
            {
                Phase.Relaxed or Phase.Release => 0f,
                _ => 1f
            };
            Strength = Mathf.MoveTowards(Strength, effort, dt / _profile.StrengthRampSeconds);
        }
        /// <summary>Actual-contact only caller; each actor can produce at most one hit per strike.</summary>
        public bool TryHit(int actor, uint strike, float speed)
        {
            if (!HitWindow || strike != StrikeId || !float.IsFinite(speed) || speed < _profile.MinimumHitSpeed || _hitCount == _hitActors.Length) { return false; }
            for (var i = 0; i < _hitCount; i++) { if (_hitActors[i] == actor) { return false; } }
            _hitActors[_hitCount++] = actor; return true;
        }
        private void Change(Phase next) { if (State == next) { return; } State = next; _elapsed = 0; }
    }
}
