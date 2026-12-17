using UnityEngine;

namespace PawArena.Gameplay.Characters.PhysicsFirst
{
    /// <summary>Applies the Main scene's physics sampling rate and restores it when unloading Main.</summary>
    [DisallowMultipleComponent, DefaultExecutionOrder(-10000)]
    public sealed class PlayablePhysicsSettings : MonoBehaviour
    {
        [Tooltip("Seconds per physics step. The Playable gait is calibrated at 120 Hz.")]
        [SerializeField, Range(.005f, .02f)] private float _fixedTimestep = 1f / 120;
        private float _previousTimestep;

        private void OnEnable()
        {
            _previousTimestep = Time.fixedDeltaTime;
            Time.fixedDeltaTime = _fixedTimestep;
        }

        private void OnDisable()
        {
            if (Mathf.Approximately(Time.fixedDeltaTime, _fixedTimestep))
            { Time.fixedDeltaTime = _previousTimestep; }
        }
    }
}
