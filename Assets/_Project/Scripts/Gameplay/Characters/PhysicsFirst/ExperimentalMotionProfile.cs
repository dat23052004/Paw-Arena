using System;
using UnityEngine;

namespace PawArena.Gameplay.Characters.PhysicsFirst
{
    /// <summary>Provisional SI-unit tuning for the explicitly unaccepted motion sandbox. Shared data is immutable at runtime.</summary>
    [CreateAssetMenu(menuName = "Paw Arena/R06/Experimental Motion Profile")]
    public sealed class ExperimentalMotionProfile : ScriptableObject
    {
        [Serializable]
        public struct Muscle
        {
            [field: SerializeField] public float Stiffness { get; private set; }
            [field: SerializeField] public float Damping { get; private set; }
            [field: SerializeField] public float TorqueCap { get; private set; }
            public Muscle(float stiffness, float damping, float torqueCap)
            { Stiffness = stiffness; Damping = damping; TorqueCap = torqueCap; }
        }

        [SerializeField] private string _version = "EXPERIMENTAL-motion06-loaded-posture-NOT-ACCEPTED";
        [SerializeField] private Muscle _torso = new(400, 16, 35);
        [SerializeField] private Muscle _head = new(80, 4, 10);
        [SerializeField] private Muscle _hip = new(720, 16, 60);
        [SerializeField] private Muscle _knee = new(480, 10, 40);
        [SerializeField] private Muscle _ankle = new(400, 10, 35);
        [SerializeField] private Muscle _relaxedArm = new(1.5f, .3f, 3);
        [SerializeField, Min(.01f)] private float _activationSeconds = .6f;
        [SerializeField, Min(.01f)] private float _targetRadiansPerSecond = 5;
        [SerializeField, Min(0)] private float _maxSpeed = .8f;
        [SerializeField, Min(.01f)] private float _responseSeconds = .55f;
        [SerializeField, Min(0)] private float _motorForce = 45;
        [SerializeField, Min(0)] private float _motorIntegralGain;
        [SerializeField, Min(0)] private float _supportCenterStiffness = 120;
        [SerializeField, Min(0)] private float _airForce = 5;
        [SerializeField, Range(0, 1)] private float _airBalanceFraction = .05f;
        [SerializeField, Min(0)] private float _structuralAbortDistance;
        [SerializeField, Min(0)] private float _uprightStiffness = 180;
        [SerializeField, Min(0)] private float _uprightDamping = 25;
        [SerializeField, Min(0)] private float _uprightTorque = 70;
        [SerializeField, Min(0)] private float _turnTorque = 15;
        [SerializeField, Min(.01f)] private float _cadence = 2.2f;
        [SerializeField, Min(0)] private float _stepLength = .18f;
        [SerializeField, Min(0)] private float _footClearance = .07f;
        [SerializeField, Min(0)] private float _takeoffSpeed = 2.6f;
        [SerializeField, Min(0)] private float _jumpImpulseCap = 36;
        [SerializeField, Range(10, 85)] private float _fallAngle = 60;
        [Header("Optional finite swing-leg muscle for playable recovery")]
        [SerializeField, Min(0)] private float _swingFootStiffness;
        [SerializeField, Min(0)] private float _swingFootDamping;
        [SerializeField, Min(0)] private float _swingFootForceCap;
        public float SwingFootStiffness => _swingFootStiffness;
        public float SwingFootDamping => _swingFootDamping;
        public float SwingFootForceCap => _swingFootForceCap;
        public string Version => _version;
        public float ActivationSeconds => _activationSeconds;
        public float TargetRadiansPerSecond => _targetRadiansPerSecond;
        public float MaxSpeed => _maxSpeed;
        public float ResponseSeconds => _responseSeconds;
        public float MotorForce => _motorForce;
        public float MotorIntegralGain => _motorIntegralGain;
        public float SupportCenterStiffness => _supportCenterStiffness;
        public float AirForce => _airForce;
        public float AirBalanceFraction => _airBalanceFraction;
        public float StructuralAbortDistance => _structuralAbortDistance;
        public float UprightStiffness => _uprightStiffness;
        public float UprightDamping => _uprightDamping;
        public float UprightTorque => _uprightTorque;
        public float TurnTorque => _turnTorque;
        public float Cadence => _cadence;
        public float StepLength => _stepLength;
        public float FootClearance => _footClearance;
        public float TakeoffSpeed => _takeoffSpeed;
        public float JumpImpulseCap => _jumpImpulseCap;
        public float FallAngle => _fallAngle;

        public Muscle ForBody(string id)
        {
            if (id == "UpperTorso") { return _torso; }
            if (id == "Head") { return _head; }
            if (id.EndsWith("UpperLeg", StringComparison.Ordinal)) { return _hip; }
            if (id.EndsWith("LowerLeg", StringComparison.Ordinal)) { return _knee; }
            if (id.EndsWith("Foot", StringComparison.Ordinal)) { return _ankle; }
            if (id.EndsWith("Arm", StringComparison.Ordinal) || id.EndsWith("Hand", StringComparison.Ordinal)) { return _relaxedArm; }
            throw new ArgumentException("Unknown driven body: " + id);
        }

        public void Validate()
        {
            foreach (var m in new[] { _torso, _head, _hip, _knee, _ankle, _relaxedArm })
            {
                if (!float.IsFinite(m.Stiffness + m.Damping + m.TorqueCap) || m.Stiffness < 0 || m.Damping < 0 || m.TorqueCap <= 0)
                { throw new InvalidOperationException("Invalid finite muscle budget."); }
            }
            var values = new[] { _activationSeconds, _targetRadiansPerSecond, _maxSpeed, _responseSeconds, _motorForce,
                _airForce, _uprightStiffness, _uprightDamping, _uprightTorque, _turnTorque, _cadence, _stepLength,
                _footClearance, _takeoffSpeed, _jumpImpulseCap, _fallAngle, _supportCenterStiffness,
                _swingFootStiffness, _swingFootDamping, _swingFootForceCap, _motorIntegralGain, _airBalanceFraction, _structuralAbortDistance };
            foreach (var value in values)
            { if (!float.IsFinite(value) || value < 0) { throw new InvalidOperationException("Invalid motion tuning."); } }
            if (_activationSeconds <= 0 || _targetRadiansPerSecond <= 0 || _responseSeconds <= 0 || _cadence <= 0)
            { throw new InvalidOperationException("Motion time constants must be positive."); }
            if (_airBalanceFraction > 1) { throw new InvalidOperationException("Air balance cannot exceed the grounded torque budget."); }
        }
    }
}
