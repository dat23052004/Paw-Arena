using System;
using System.Collections.Generic;
using UnityEngine;

namespace PawArena.Gameplay.Maps
{
    /// <summary>Lists authored maps, including disabled maps still being completed.</summary>
    [CreateAssetMenu(fileName = "ArenaMapCatalog", menuName = "Paw Arena/Match/Arena Map Catalog")]
    public sealed class ArenaMapCatalog : ScriptableObject
    {
        [SerializeField] private ArenaMapDefinition[] _maps = Array.Empty<ArenaMapDefinition>();

        /// <summary>Gets all configured maps.</summary>
        [SerializeField] private ArenaMapDefinition[] _ranked = Array.Empty<ArenaMapDefinition>();
        public IReadOnlyList<ArenaMapDefinition> Ranked => _ranked ?? Array.Empty<ArenaMapDefinition>();
        public IReadOnlyList<ArenaMapDefinition> Maps => _maps ?? Array.Empty<ArenaMapDefinition>();

        /// <summary>Finds a map by its server id.</summary>
        public bool TryGet(string mapId, out ArenaMapDefinition definition)
        {
            for (var index = 0; index < Maps.Count; index++)
            {
                var candidate = _maps[index];
                if (candidate != null && string.Equals(candidate.MapId, mapId, StringComparison.Ordinal))
                {
                    definition = candidate;
                    return true;
                }
            }

            foreach (var map in Ranked)
            {
                if (map && map.MapId == mapId) { definition = map; return true; }
            }
            definition = null;
            return false;
        }

        /// <summary>Rejects missing entries and duplicate server IDs before matchmaking starts.</summary>
        public bool TryValidate(out string error)
        {
            var ids = new HashSet<string>(StringComparer.Ordinal);
            var enabledCount = 0;
            foreach (var map in Maps)
            {
                if (map == null || string.IsNullOrWhiteSpace(map.MapId) || !ids.Add(map.MapId))
                {
                    error = "Catalog contains missing entries or duplicate map IDs.";
                    return false;
                }
                if (!map.EnabledForMatchmaking)
                {
                    continue;
                }
                if (!map.TryValidate(out error))
                {
                    error = $"Map '{map.MapId}': {error}";
                    return false;
                }
                enabledCount++;
            }
            error = enabledCount == 0 ? "No map is ready for matchmaking." : string.Empty;
            return enabledCount > 0;
        }
    }
}
