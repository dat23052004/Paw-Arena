using UnityEngine;

namespace PawArena.Gameplay.Characters.PhysicsFirst
{
    /// <summary>Simulation-clock interruption policy. Knockout requires an explicit lifecycle reset.</summary>
    public sealed class BodyInterruptionState
    {
        public enum Phase { Active, Stunned, Knockout }
        private const float MaximumStunSeconds = 10;
        private float _remaining, _pendingStun;
        private bool _pendingKnockout;
        public Phase State { get; private set; }
        public bool CanAct => State == Phase.Active;

        /// <summary>Data-only request; repeated stun extends the remaining interval, never stacks unboundedly.</summary>
        public void RequestStun(float seconds)
        { if (float.IsFinite(seconds) && seconds > 0) { _pendingStun = Mathf.Max(_pendingStun, Mathf.Min(seconds, MaximumStunSeconds)); } }
        public void RequestKnockout() { _pendingKnockout = true; }
        public void Reset() { State = Phase.Active; _remaining = _pendingStun = 0; _pendingKnockout = false; }
        public void Tick(float dt)
        {
            if (_pendingKnockout) { State = Phase.Knockout; }
            _pendingKnockout = false;
            if (State == Phase.Knockout) { _pendingStun = 0; return; }
            _remaining = Mathf.Max(Mathf.Max(0, _remaining - dt), _pendingStun);
            _pendingStun = 0;
            State = _remaining > 0 ? Phase.Stunned : Phase.Active;
        }
    }
}
