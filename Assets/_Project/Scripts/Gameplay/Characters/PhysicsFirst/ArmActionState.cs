using UnityEngine;

namespace PawArena.Gameplay.Characters.PhysicsFirst
{
    /// <summary>One independent arm's simulation-clock state. Gripping is separate feedback, never inferred from reach.</summary>
    public sealed class ArmActionState
    {
        public enum Phase { Relaxed, PunchWindup, PunchStrike, PunchRecovery, GrabReach, GrabHold, Lift, Release, Disabled }
        private readonly ArmActionProfile _profile;
        private float _elapsed;
        private readonly int[] _hitActors = new int[16];
        private int _hitCount;
        public Phase State { get; private set; }
        public uint StrikeId { get; private set; }
        public uint RejectedPunches { get; private set; }
        public float Strength { get; private set; }
        public float Progress => Mathf.Clamp01(_elapsed / Duration);
        private float Duration => State == Phase.PunchWindup ? _profile.WindupSeconds : State == Phase.PunchStrike ? _profile.StrikeSeconds : _profile.RecoverySeconds;
        public bool CanAcquire => State == Phase.GrabReach;
        public ArmActionState(ArmActionProfile profile) { _profile = profile; }
        public void Reset() { State = Phase.Relaxed; _elapsed = Strength = 0; _hitCount = 0; }
        public void Tick(bool active, bool punch, bool grabHeld, bool attached, bool lift, float dt)
        {
            _elapsed += dt;
            if (!active) { Change(Phase.Disabled); Strength = 0; return; }
            if (State == Phase.Disabled) { Change(Phase.Relaxed); }
            if (attached) { Change(lift ? Phase.Lift : Phase.GrabHold); }
            else if (State == Phase.GrabHold || State == Phase.Lift) { Change(Phase.Release); }
            if (!attached)
            {
                if (State == Phase.PunchWindup && _elapsed >= _profile.WindupSeconds) { Change(Phase.PunchStrike); }
                else if (State == Phase.PunchStrike && _elapsed >= _profile.StrikeSeconds) { Change(Phase.PunchRecovery); }
                else if ((State == Phase.PunchRecovery || State == Phase.Release) && _elapsed >= _profile.RecoverySeconds) { Change(Phase.Relaxed); }
                if (grabHeld && (State == Phase.Relaxed || State == Phase.PunchRecovery || State == Phase.Release)) { Change(Phase.GrabReach); }
                if (!grabHeld && State == Phase.GrabReach) { Change(Phase.Release); }
            }
            if (punch)
            {
                if (!attached && !grabHeld && State == Phase.Relaxed) { StrikeId++; _hitCount = 0; Change(Phase.PunchWindup); }
                else { RejectedPunches++; }
            }
            var effort = State == Phase.Relaxed || State == Phase.Release ? 0 : 1;
            Strength = Mathf.MoveTowards(Strength, effort, dt / _profile.StrengthRampSeconds);
        }
        /// <summary>Actual-contact only caller; each actor can produce at most one hit per strike.</summary>
        public bool TryHit(int actor, uint strike, float speed)
        {
            if (State != Phase.PunchStrike || strike != StrikeId || !float.IsFinite(speed) || speed < _profile.MinimumHitSpeed || _hitCount == _hitActors.Length) { return false; }
            for (var i = 0; i < _hitCount; i++) { if (_hitActors[i] == actor) { return false; } }
            _hitActors[_hitCount++] = actor; return true;
        }
        private void Change(Phase next) { if (State == next) { return; } State = next; _elapsed = 0; }
    }
}
