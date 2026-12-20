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
        private readonly Transform[] _tail = new Transform[3];
        public int ActiveCorrectives => _correctives?.ActiveCount ?? 0;
        private readonly Pose[] _presented = new Pose[15];
        private readonly Pose[] _legSamples = new Pose[15];
        private readonly Pose[] _smoothLegs = new Pose[15];
        private uint _sampleGeneration;
        private bool _hasLegSamples;
        public int BindingCount => _bindings.Length;
        private void Awake()
        {
            if (_simulation == null || _skin == null || _bindings.Length != 22)
            { Debug.LogError("Experimental mapper requires all 22 original bone bindings.", this); enabled = false; return; }
            _skin.updateWhenOffscreen = true;
            foreach (var binding in _bindings)
            {
                if (binding.Body >= 0) { continue; }
                int link = binding.Bone.name switch { "Tail_01" => 0, "Tail_02" => 1, "Tail_03" => 2, _ => -1 };
                if (link >= 0) { _tail[link] = binding.Bone; }
            }
            if (_correctiveSource != null) { _correctives = new RuntimeCorrectives(_correctiveSource, _skin, _bindings); }
            for (var i = 0; i < _skin.sharedMesh.blendShapeCount; i++) { _skin.SetBlendShapeWeight(i, 0); }
        }
        private void OnDisable() { _hasLegSamples = false; }
        private void LateUpdate() { Present(); }
        public void Present(bool physicalSnapshot = false) => PresentPose(physicalSnapshot, Time.deltaTime);

        private void PresentPose(bool physicalSnapshot, float dt)
        {
            if (_simulation == null || _bindings.Length != 22) { return; }
            for (var i = 0; i < 15; i++) { _presented[i] = physicalSnapshot ? _simulation.GetPhysicalBodyPose(i) : _simulation.GetPresentedBodyPose(i); }
            if (!physicalSnapshot) { SmoothLegs(dt); }
            // Builder orders parents before children. Clavicles/tail retain original local rest transforms.
            foreach (var binding in _bindings)
            {
                if (binding.Body < 0)
                { binding.Bone.SetLocalPositionAndRotation(binding.LocalPosition, binding.LocalRotation); continue; }
                var pose = _presented[binding.Body];
                binding.Bone.SetPositionAndRotation(pose.position + pose.rotation * binding.Offset, pose.rotation * binding.RotationOffset);
            }
            // The unpowered tail inherits the pelvis pose. Each segment trails the
            // previous segment, starting from the bind rotation again on every frame.
            var social = _simulation.SocialPresentation;
            if (social != null && social.Emote != null)
            {
                var basis = _presented[0].rotation;
                for (int i = 0; i < _tail.Length; i++)
                {
                    if (_tail[i] == null) { continue; }
                    _tail[i].rotation = basis * social.TailOffset(i) * Quaternion.Inverse(basis) * _tail[i].rotation;
                }
            }
            _correctives?.Evaluate();
        }

        private void SmoothLegs(float dt)
        {
            var seconds = _simulation.LegSmoothingSeconds;
            // Keep interpolation history across toe-off, flight, landing and recovery.
            // Only a lifecycle reset or suspension invalidates the sampled poses.
            if (seconds <= 0 || !_simulation.MotionActive || !_simulation.isActiveAndEnabled)
            {
                _hasLegSamples = false;
                return;
            }

            // Filter relative to the moving pelvis so travelling at speed never pulls both feet behind the body.
            var origin = _presented[0].position;
            var seed = !_hasLegSamples || _sampleGeneration != _simulation.Generation;
            var blend = seed ? 1f : 1 - Mathf.Exp(-dt / seconds);
            for (var i = 1; i < _presented.Length; i++)
            {
                if (!_simulation.IsLegBody(i)) { continue; }
                var pose = _presented[i];
                pose.position -= origin;
                if (seed)
                {
                    _legSamples[i] = _smoothLegs[i] = pose;
                    continue;
                }
                _legSamples[i] = BlendLegPose(_legSamples[i], pose, blend);
                _smoothLegs[i] = BlendLegPose(_smoothLegs[i], _legSamples[i], blend);
                // Keep the paw on its interpolated contact even when render and physics
                // rates differ. Only soften small high-frequency changes around that pose.
                var residual = _smoothLegs[i].position - pose.position;
                // Leave 0.02 mm for world/local transform rounding within the arena.
                const float maxCorrection = .00798f;
                _presented[i].position += Vector3.ClampMagnitude(residual, maxCorrection);
                _presented[i].rotation = Quaternion.RotateTowards(pose.rotation, _smoothLegs[i].rotation, 3f);
            }
            _sampleGeneration = _simulation.Generation;
            _hasLegSamples = true;
        }

        private static Pose BlendLegPose(Pose previous, Pose next, float blend) =>
            new(Vector3.Lerp(previous.position, next.position, blend), Quaternion.Slerp(previous.rotation, next.rotation, blend));
#if UNITY_EDITOR
        public void PresentTestFrame(float dt) { PresentPose(false, dt); }
        public void Bind(CharacterSimulation simulation, SkinnedMeshRenderer skin, Binding[] bindings)
        { _simulation = simulation; _skin = skin; _bindings = bindings; }
        public void BindCorrectiveSource(TextAsset source) { _correctiveSource = source; }
#endif
    }
}
