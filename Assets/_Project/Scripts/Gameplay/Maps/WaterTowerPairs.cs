using System.Collections.Generic;
using PawArena.Core.Match;
using PawArena.Gameplay.Match;
using UnityEngine;

namespace PawArena.Gameplay.Maps
{
    /// <summary>Physical unbreakable Duo tethers and simultaneous paired elimination.</summary>
    [DisallowMultipleComponent, RequireComponent(typeof(ArenaMapRuntime))]
    public sealed class WaterTowerPairs : MonoBehaviour, IArenaEliminationRule
    {
        [SerializeField, Min(1)] private float _chainLength = 5f;
        [SerializeField, Range(6, 20)] private int _physicalLinks = 12;
        [SerializeField, Min(.01f)] private float _linkMass = .08f;
        [SerializeField] private float _attachmentHeight = .65f;
        [SerializeField] private Material _chainMaterial;
        private ArenaMapRuntime _map;
        private readonly List<WaterTowerChain> _chains = new List<WaterTowerChain>(3);

        private void Awake() => _map = GetComponent<ArenaMapRuntime>();
        private void OnEnable()
        {
            _map.RoundStarted += Begin;
            _map.RoundEnded += Clear;
            _map.ParticipantLeaving += Release;
        }
        private void OnDisable()
        {
            _map.RoundStarted -= Begin;
            _map.RoundEnded -= Clear;
            _map.ParticipantLeaving -= Release;
            Clear();
        }
        private void Begin()
        {
            if (_map.Assignment.Mode != MatchMode.Duos) { return; }
            for (var i = 0; i < _map.Actors.Count; i++)
            {
                var first = _map.Actors[i];
                for (var j = i + 1; j < _map.Actors.Count; j++)
                {
                    var second = _map.Actors[j];
                    if (first.TeamIndex != second.TeamIndex) { continue; }
                    var root = new GameObject("DuoChain_" + first.TeamIndex);
                    root.transform.SetParent(transform, false);
                    var chain = root.AddComponent<WaterTowerChain>();
                    chain.Initialize(first, second, _chainLength, _physicalLinks, _linkMass, _attachmentHeight, _chainMaterial);
                    _chains.Add(chain);
                    break;
                }
            }
        }
        /// <summary>The first falling player remains attached and can be rescued until both are outside.</summary>
        public bool ShouldEliminate(LocalMatchActor actor, bool outsideBounds)
        {
            if (!outsideBounds || _map.Assignment.Mode != MatchMode.Duos) { return outsideBounds; }
            for (var i = 0; i < _map.Actors.Count; i++)
            {
                var partner = _map.Actors[i];
                if (partner == actor || partner.TeamIndex != actor.TeamIndex) { continue; }
                return partner.IsEliminated || partner.Transform == null || _map.Bounds.IsOutside(partner.Transform.position);
            }
            return true;
        }
        private void Release(string playerId)
        {
            for (var i = _chains.Count - 1; i >= 0; i--)
            {
                if (!_chains[i].Contains(playerId)) { continue; }
                _chains[i].Release();
                Destroy(_chains[i].gameObject);
                _chains.RemoveAt(i);
            }
        }
        private void Clear()
        {
            for (var i = 0; i < _chains.Count; i++)
            {
                if (_chains[i] == null) { continue; }
                _chains[i].Release();
                Destroy(_chains[i].gameObject);
            }
            _chains.Clear();
        }
    }
}
