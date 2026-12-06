using System;
using UnityEngine;

namespace PawArena.Gameplay.Characters.PhysicsFirst
{
    /// <summary>Maps actual interpolated body poses, then evaluates source corrective drivers on that same pose.</summary>
    public sealed class ExperimentalPhysicsPresentation : MonoBehaviour
    {
        [Serializable]
        public sealed class Binding
        {
            [field: SerializeField] public Transform Bone { get; private set; }
            [field: SerializeField] public int Body { get; private set; }
            [field: SerializeField] public Vector3 Offset { get; private set; }
            [field: SerializeField] public Quaternion RotationOffset { get; private set; }
            [field: SerializeField] public Vector3 LocalPosition { get; private set; }
            [field: SerializeField] public Quaternion LocalRotation { get; private set; }
#if UNITY_EDITOR
            public Binding(Transform bone, int body, Vector3 offset, Quaternion rotationOffset)
            { Bone = bone; Body = body; Offset = offset; RotationOffset = rotationOffset; LocalPosition = bone.localPosition; LocalRotation = bone.localRotation; }
#endif
        }
        [SerializeField] private CharacterSimulation _simulation;
        [SerializeField] private Binding[] _bindings = Array.Empty<Binding>();
        [SerializeField] private SkinnedMeshRenderer _skin;
        [SerializeField] private TextAsset _correctiveSource;
        private RuntimeCorrectives _correctives;
        public int ActiveCorrectives => _correctives?.ActiveCount ?? 0;
        private readonly Pose[] _presented = new Pose[15];
        public int BindingCount => _bindings.Length;
        private void Awake()
        {
            if (_simulation == null || _skin == null || _bindings.Length != 22)
            { Debug.LogError("Experimental mapper requires all 22 original bone bindings.", this); enabled = false; return; }
            _skin.updateWhenOffscreen = true;
            if (_correctiveSource != null) { _correctives = new RuntimeCorrectives(_correctiveSource, _skin, _bindings); }
            for (var i = 0; i < _skin.sharedMesh.blendShapeCount; i++) { _skin.SetBlendShapeWeight(i, 0); }
        }
        private void LateUpdate() { Present(); }
        public void Present(bool physicalSnapshot = false)
        {
            if (_simulation == null || _bindings.Length != 22) { return; }
            for (var i = 0; i < 15; i++) { _presented[i] = physicalSnapshot ? _simulation.GetPhysicalBodyPose(i) : _simulation.GetPresentedBodyPose(i); }
            // Builder orders parents before children. Clavicles/tail retain original local rest transforms.
            foreach (var binding in _bindings)
            {
                if (binding.Body < 0)
                { binding.Bone.SetLocalPositionAndRotation(binding.LocalPosition, binding.LocalRotation); continue; }
                var pose = _presented[binding.Body];
                binding.Bone.SetPositionAndRotation(pose.position + pose.rotation * binding.Offset, pose.rotation * binding.RotationOffset);
            }
            _correctives?.Evaluate();
        }
#if UNITY_EDITOR
        public void Bind(CharacterSimulation simulation, SkinnedMeshRenderer skin, Binding[] bindings)
        { _simulation = simulation; _skin = skin; _bindings = bindings; }
        public void BindCorrectiveSource(TextAsset source) { _correctiveSource = source; }
#endif
    }
}
