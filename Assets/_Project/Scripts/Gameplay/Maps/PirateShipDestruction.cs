using System;
using System.Collections.Generic;
using UnityEngine;

namespace PawArena.Gameplay.Maps
{
    /// <summary>Swaps authored deck presets atomically; other planks fall without runtime mesh cutting.</summary>
    [DisallowMultipleComponent, RequireComponent(typeof(ArenaMapRuntime))]
    public sealed class PirateShipDestruction : MonoBehaviour
    {
        [Serializable]
        private sealed class DamagePreset
        {
            [SerializeField] internal GameObject _prefab;
            [SerializeField] internal string[] _sourceSuffixes;
        }
        [SerializeField, Min(1)] private float _plankStrength = 75f;
        [SerializeField, Min(.01f)] private float _debrisSeconds = .7f;
        [SerializeField] private DamagePreset[] _presets = Array.Empty<DamagePreset>();
        private ArenaMapRuntime _map;
        private readonly Dictionary<string, PirateBreakablePart> _parts = new Dictionary<string, PirateBreakablePart>(256);
        private readonly List<PirateBreakablePart> _falling = new List<PirateBreakablePart>(32);
        private readonly List<PresetInstance> _instances = new List<PresetInstance>(12);
        /// <summary>Only active rounds accept structural damage.</summary>
        public bool AcceptsDamage => _map.HasRoundStarted;

        private void Awake()
        {
            _map = GetComponent<ArenaMapRuntime>();
            var nodes = _map.Geometry.GetComponentsInChildren<Transform>();
            foreach (var node in nodes)
            {
                if (!node.name.Contains("_Deck_R") && !node.name.Contains("_CabinEntrance_Plank_") &&
                    !node.name.StartsWith("Bridge_Plank_", StringComparison.Ordinal) && !node.name.Contains("_Crate_")) { continue; }
                if (!node.TryGetComponent<Renderer>(out var visual)) { continue; }
                var body = node.gameObject.AddComponent<Rigidbody>();
                body.isKinematic = true;
                body.useGravity = false;
                var part = node.gameObject.AddComponent<PirateBreakablePart>();
                part.Initialize(this, visual, node.GetComponent<Collider>(), _plankStrength);
                _parts.Add(node.name, part);
            }
            BuildPresets("Blue_");
            BuildPresets("Red_");
        }

        private void BuildPresets(string prefix)
        {
            if (_presets.Length == 0 || _presets[0]._prefab == null) { return; }
            // Calibrate to an unchanged source plank. This preserves FBX axis conversion on both ships.
            var reference = _presets[0]._prefab.transform.Find("Broken_Deck_R03_P04");
            if (reference == null || !_parts.TryGetValue(prefix + "Deck_R03_P04", out var original)) { return; }
            var rotation = original.transform.rotation * Quaternion.Inverse(reference.localRotation);
            var position = original.transform.position - rotation * reference.localPosition;
            foreach (var preset in _presets)
            {
                if (preset._prefab == null || preset._sourceSuffixes == null) { continue; }
                var sources = new PirateBreakablePart[preset._sourceSuffixes.Length];
                var valid = true;
                for (var i = 0; i < sources.Length; i++)
                {
                    if (!_parts.TryGetValue(prefix + preset._sourceSuffixes[i], out sources[i])) { valid = false; break; }
                }
                if (!valid) { continue; }
                var replacement = Instantiate(preset._prefab, position, rotation, transform);
                replacement.name = prefix + preset._prefab.name;
                replacement.SetActive(false);
                _instances.Add(new PresetInstance { Sources = sources, Replacement = replacement });
            }
        }

        /// <summary>Consumes each source plank once; overlapping presets can never re-seal another hole.</summary>
        public void Break(PirateBreakablePart part)
        {
            if (!AcceptsDamage || part.Broken) { return; }
            for (var i = 0; i < _instances.Count; i++)
            {
                var preset = _instances[i];
                if (preset.Used) { continue; }
                var contains = false;
                var valid = true;
                for (var j = 0; j < preset.Sources.Length; j++)
                {
                    contains |= preset.Sources[j] == part;
                    valid &= !preset.Sources[j].Broken;
                }
                if (!contains || !valid) { continue; }
                preset.Used = true;
                for (var j = 0; j < preset.Sources.Length; j++) { preset.Sources[j].RemoveForReplacement(); }
                preset.Replacement.SetActive(true);
                return;
            }
            part.BeginFall();
            _falling.Add(part);
        }

        private void Update()
        {
            if (!AcceptsDamage) { return; }
            for (var i = _falling.Count - 1; i >= 0; i--)
            {
                if (_falling[i].Advance(Time.deltaTime, _debrisSeconds)) { _falling.RemoveAt(i); }
            }
        }
        private sealed class PresetInstance
        {
            internal PirateBreakablePart[] Sources;
            internal GameObject Replacement;
            internal bool Used;
        }
    }
}
