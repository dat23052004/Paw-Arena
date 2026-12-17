using System.Collections.Generic;
using UnityEngine;

namespace PawArena.Gameplay.Maps
{
    /// <summary>Owns touched tile timers; intact tiles have no per-frame callbacks.</summary>
    [DisallowMultipleComponent, RequireComponent(typeof(ArenaMapRuntime))]
    public sealed class CauldronTiles : MonoBehaviour
    {
        [SerializeField, Min(0)] private float _warningDelay = 1f;
        [SerializeField, Min(.01f)] private float _fallDuration = .2f;
        [SerializeField, Min(.01f)] private float _fallDistance = 1.5f;
        [SerializeField, Min(1)] private float _flashFrequency = 18f;
        [SerializeField] private Color _litColor = new Color(1, .94f, .48f, 1);
        [SerializeField, Min(0), Tooltip("HDR emission; Bloom spreads the light beyond the tile edges.")]
        private float _emissionIntensity = 14f;
        private readonly List<CauldronFallingTile> _falling = new List<CauldronFallingTile>(128);
        private ArenaMapRuntime _map;

        private void Awake()
        {
            _map = GetComponent<ArenaMapRuntime>();
            foreach (var mesh in _map.Geometry.GetComponentsInChildren<MeshRenderer>())
            {
                if (!mesh.name.StartsWith("Tile_", System.StringComparison.Ordinal)) { continue; }
                var tile = mesh.gameObject.AddComponent<CauldronFallingTile>();
                tile.Initialize(this, mesh, mesh.GetComponent<Collider>());
            }
        }

        /// <summary>Only living participants stepping on a tile may start its one-way timer.</summary>
        public void Touch(CauldronFallingTile tile, Rigidbody body)
        {
            if (!_map.HasRoundStarted || tile.Activated || body == null) { return; }
            body = Characters.CatLocomotion.ResolveActorBody(body);
            for (var i = 0; i < _map.Actors.Count; i++)
            {
                var actor = _map.Actors[i];
                if (actor.IsEliminated || actor.Motor == null || actor.Motor.Body != body) { continue; }
                tile.Activate(_litColor, _emissionIntensity);
                _falling.Add(tile);
                return;
            }
        }

        private void Update()
        {
            if (!_map.HasRoundStarted) { return; }
            for (var i = _falling.Count - 1; i >= 0; i--)
            {
                if (_falling[i].Advance(Time.deltaTime, _warningDelay, _fallDuration, _fallDistance, _flashFrequency))
                {
                    _falling.RemoveAt(i);
                }
            }
        }
    }
}
