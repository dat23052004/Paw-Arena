using System;
using System.Collections.Generic;
using UnityEngine;

namespace PawArena.Gameplay.Characters
{
    /// <summary>Explicit deform references and bind frames; no pose writer or physics ownership.</summary>
    [DisallowMultipleComponent]
    public sealed class CharacterBoneRegistry : MonoBehaviour
    {
        [Serializable]
        public sealed class Binding
        {
            [SerializeField] private string _name;
            [SerializeField] private string _parentName;
            [SerializeField] private Transform _bone;
            [SerializeField] private Matrix4x4 _bindLocal;
            [SerializeField] private Matrix4x4 _bindCharacter;
            public string Name => _name;
            public string ParentName => _parentName;
            public Transform Bone => _bone;
            public Matrix4x4 BindLocal => _bindLocal;
            public Matrix4x4 BindCharacter => _bindCharacter;
#if UNITY_EDITOR
            public Binding(string name, string parentName, Transform bone, Transform root)
            {
                _name = name; _parentName = parentName; _bone = bone;
                _bindLocal = Matrix4x4.TRS(bone.localPosition, bone.localRotation, bone.localScale);
                _bindCharacter = root.worldToLocalMatrix * bone.localToWorldMatrix;
            }
#endif
        }

        [SerializeField] private SkinnedMeshRenderer _renderer;
        [SerializeField] private Binding[] _bindings = Array.Empty<Binding>();
        private Dictionary<string, Transform> _byName;
        public SkinnedMeshRenderer Renderer => _renderer;
        public IReadOnlyList<Binding> Bindings => _bindings;
#if UNITY_EDITOR
        public void SetEditorBindings(SkinnedMeshRenderer renderer, Binding[] bindings)
        { _renderer = renderer; _bindings = bindings; _byName = null; }
#endif

        private void Awake()
        {
            if (!TryValidate(out var issue)) { Debug.LogError(issue, this); return; }
            _byName = new Dictionary<string, Transform>(_bindings.Length, StringComparer.Ordinal);
            foreach (var binding in _bindings) { _byName.Add(binding.Name, binding.Bone); }
        }

        /// <summary>Cached lookup; only available after validated initialization.</summary>
        public bool TryGetBone(string boneName, out Transform bone)
        {
            bone = null;
            return boneName != null && _byName != null && _byName.TryGetValue(boneName, out bone);
        }

        public bool TryValidate(out string issue)
        {
            issue = null;
            if (_renderer == null || _renderer.sharedMesh == null || _bindings.Length != 22)
            { issue = "R06 registry requires its renderer and exactly 22 original bone references."; return false; }
            var names = new HashSet<string>(StringComparer.Ordinal);
            var transforms = new HashSet<Transform>();
            foreach (var binding in _bindings)
            {
                if (binding == null || string.IsNullOrEmpty(binding.Name) || binding.Bone == null ||
                    binding.Bone.name != binding.Name || !binding.Bone.IsChildOf(transform) ||
                    !names.Add(binding.Name) || !transforms.Add(binding.Bone))
                { issue = "R06 registry has a missing, duplicate or foreign bone."; return false; }
            }
            foreach (var binding in _bindings)
            {
                if (string.IsNullOrEmpty(binding.ParentName)) { continue; }
                Binding parent = null;
                foreach (var candidate in _bindings)
                { if (candidate.Name == binding.ParentName) { parent = candidate; break; } }
                if (parent == null || binding.Bone.parent != parent.Bone)
                { issue = "R06 registry parent mismatch: " + binding.Name; return false; }
            }
            return true;
        }
    }
}
