using System;
using System.Collections;
using UnityEngine;

namespace PawArena.UI.Events
{
    /// <summary>Rotates Event Wheel content and stops on a service-selected reward sector.</summary>
    [DisallowMultipleComponent]
    public class EventWheelAnimator : MonoBehaviour
    {
        private const float DegreesPerCircle = 360f;

        [Header("References")]
        [SerializeField] private RectTransform _wheelRotator = null;

        [Header("Timing")]
        [SerializeField, Min(0.1f)] private float _normalDuration = 3.4f;
        [SerializeField, Min(0.1f)] private float _fastDuration = 0.85f;
        [SerializeField, Min(1)] private int _normalTurns = 5;
        [SerializeField, Min(1)] private int _fastTurns = 2;

        [Header("Idle drift")]
        [SerializeField, Min(1f)] private float _idlePause = 4.6f;
        [SerializeField, Min(1f)] private float _idleDuration = 3.8f;
        private float _idleElapsed, _idleStart;

        // Presentation only. Game results always come from Play, starting at the visible angle.
        public void TickIdle(int sectors)
        {
            if (!_wheelRotator || sectors < 2 || IsSpinning || !isActiveAndEnabled) return;
            _idleElapsed += Time.unscaledDeltaTime;
            if (_idleElapsed <= _idlePause)
            {
                _idleStart = _wheelRotator.localEulerAngles.z;
                return;
            }

            float t = Mathf.Clamp01((_idleElapsed - _idlePause) / _idleDuration);
            float step = DegreesPerCircle / sectors;
            float target = (Mathf.Round(_idleStart / step) + 1) * step;
            SetWheelAngle(Mathf.SmoothStep(_idleStart, target, t));
            if (t >= 1) _idleElapsed = 0;
        }

        private Coroutine _spinRoutine;
        private RectTransform _pointer;
        private Quaternion _restRotation;
        private Action _completion;

        /// <summary>Gets whether a spin presentation is active.</summary>
        public bool IsSpinning => _spinRoutine != null;

        /// <summary>Assigns the transform that contains the rotating sectors.</summary>
        public void Configure(RectTransform wheelRotator) => _wheelRotator = wheelRotator;

        /// <summary>Starts a presentation toward an already selected reward sector.</summary>
        public bool Play(int sectorIndex, int sectorCount, bool fastSpin, Action onComplete)
        {
            if (_wheelRotator == null || sectorCount <= 0 || IsSpinning || !isActiveAndEnabled)
            {
                return false;
            }

            _idleElapsed = 0;
            sectorIndex = Mathf.Clamp(sectorIndex, 0, sectorCount - 1);
            var sectorAngle = DegreesPerCircle / sectorCount;
            var desiredAngle = sectorIndex * sectorAngle;
            var currentAngle = _wheelRotator.localEulerAngles.z;
            var forwardDelta = Mathf.Repeat(desiredAngle - currentAngle, DegreesPerCircle);
            var turns = fastSpin ? _fastTurns : _normalTurns;
            var duration = fastSpin ? _fastDuration : _normalDuration;
            var targetAngle = currentAngle + turns * DegreesPerCircle + forwardDelta;

            _pointer = _wheelRotator.parent?.Find("EventWheelSelectionPointer") as RectTransform;
            if (_pointer) _restRotation = _pointer.localRotation;
            _completion = onComplete;
            _spinRoutine = StartCoroutine(SpinRoutine(currentAngle, targetAngle, desiredAngle, duration, sectorAngle));
            return true;
        }

        /// <summary>Cancels presentation only; reward state remains owned by LiveEvents.</summary>
        public void Cancel()
        {
            _idleElapsed = 0;
            if (_spinRoutine != null)
            {
                if (_pointer) _pointer.localRotation = _restRotation;
                StopCoroutine(_spinRoutine);
                _spinRoutine = null;
            }

            _completion = null;
        }

        private void OnDisable() => Cancel();

        private IEnumerator SpinRoutine(float startAngle, float targetAngle, float finalAngle, float duration, float sectorAngle)
        {
            float deflection = 0;
            int previous = Mathf.FloorToInt(startAngle / sectorAngle + .5f);
            var elapsed = 0f;
            while (elapsed < duration)
            {
                var progress = Mathf.Clamp01(elapsed / duration);
                // Integrate a short ramp-up and a long quadratic coast to rest.
                const float ramp = .105f;
                float distance = progress < ramp
                    ? progress * progress / (2 * ramp)
                    : ramp * .5f + (1 - ramp) * (1 - Mathf.Pow((1 - progress) / (1 - ramp), 3)) / 3;
                float phase = distance / (ramp * .5f + (1 - ramp) / 3);
                float settle = Mathf.InverseLerp(.86f, 1, progress);
                float angle = Mathf.Lerp(startAngle, targetAngle, phase) + 2.6f * Mathf.Sin(settle * Mathf.PI);
                SetWheelAngle(angle);
                int sector = Mathf.FloorToInt(angle / sectorAngle + .5f);
                deflection = sector != previous ? 12f : deflection * Mathf.Exp(-24f * Time.unscaledDeltaTime);
                previous = sector;
                if (_pointer) _pointer.localRotation = _restRotation * Quaternion.Euler(0, 0, deflection);
                yield return null;
                elapsed += Time.unscaledDeltaTime;
            }

            if (_pointer) _pointer.localRotation = _restRotation;
            SetWheelAngle(finalAngle);
            _spinRoutine = null;
            var completion = _completion;
            _completion = null;
            completion?.Invoke();
        }

        private void SetWheelAngle(float angle) =>
            _wheelRotator.localRotation = Quaternion.Euler(0f, 0f, angle);

#if UNITY_EDITOR
        private void OnValidate()
        {
            _normalDuration = Mathf.Max(0.1f, _normalDuration);
            _fastDuration = Mathf.Max(0.1f, _fastDuration);
            _normalTurns = Mathf.Max(1, _normalTurns);
            _fastTurns = Mathf.Max(1, _fastTurns);
        }
#endif
    }
}
