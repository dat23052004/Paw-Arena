using PawArena.Gameplay.Characters;
using UnityEngine;

namespace PawArena.Gameplay.Maps
{
    /// <summary>Small procedural seated pose for the existing cat rig; no replacement animation controller.</summary>
    [DefaultExecutionOrder(350)]
    public sealed class RocketSeatPose : MonoBehaviour
    {
        private readonly Transform[] _legs = new Transform[4];
        private readonly Quaternion[] _previous = new Quaternion[4];
        private Transform _hips;
        private bool _seated, _applied;
        /// <summary>Rest-pose pelvis height used to place hips on the seat marker.</summary>
        public float HipHeight { get; private set; } = .75f;
        private void Awake()
        {
            var animator = GetComponentInChildren<Animator>();
            if (animator == null) { return; }
            _hips = CatRigBones.Find(animator, HumanBodyBones.Hips);
            _legs[0] = CatRigBones.Find(animator, HumanBodyBones.LeftUpperLeg);
            _legs[1] = CatRigBones.Find(animator, HumanBodyBones.LeftLowerLeg);
            _legs[2] = CatRigBones.Find(animator, HumanBodyBones.RightUpperLeg);
            _legs[3] = CatRigBones.Find(animator, HumanBodyBones.RightLowerLeg);
            if (_hips != null) { HipHeight = Vector3.Dot(_hips.position - transform.position, Vector3.up); }
        }
        /// <summary>Restores the ordinary animation pose when leaving a seat.</summary>
        public void SetSeated(bool seated) { Restore(); _seated = seated; }
        private void Update() => Restore();
        private void OnDisable() { Restore(); _seated = false; }
        private void Restore()
        {
            if (!_applied) { return; }
            for (var i = 0; i < _legs.Length; i++)
            { if (_legs[i] != null) { _legs[i].localRotation = _previous[i]; } }
            _applied = false;
        }
        private void LateUpdate()
        {
            if (!_seated) { return; }
            for (var i = 0; i < _legs.Length; i++)
            { if (_legs[i] != null) { _previous[i] = _legs[i].localRotation; } }
            for (var i = 0; i < _legs.Length; i += 2)
            {
                var upper = _legs[i]; var lower = _legs[i + 1];
                if (upper == null || lower == null || lower.childCount == 0) { continue; }
                upper.rotation = Quaternion.FromToRotation(lower.position - upper.position, transform.forward) * upper.rotation;
                lower.rotation = Quaternion.FromToRotation(lower.GetChild(0).position - lower.position, Vector3.down) * lower.rotation;
            }
            _applied = true;
        }
    }
}
