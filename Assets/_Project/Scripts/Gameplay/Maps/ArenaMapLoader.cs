using System;
using UnityEngine;
using UnityEngine.Serialization;

namespace PawArena.Gameplay.Maps
{
    /// <summary>Owns one fresh gameplay map per round without modifying authored collision layers.</summary>
    [DisallowMultipleComponent]
    public sealed class ArenaMapLoader : MonoBehaviour
    {
        [Header("Permanent Lobby")]
        [SerializeField] private MapSpawnPoints _lobbySpawnPoints;
        [Header("Gameplay Arena Placement")]
        [FormerlySerializedAs("_mapAnchor")]
        [SerializeField] private Transform _gameplayMapAnchor;
        [Header("Map Data")]
        [SerializeField] private ArenaMapCatalog _catalog;

        /// <summary>Permanent lobby markers are not owned by a gameplay map.</summary>
        public MapSpawnPoints LobbySpawnPoints => _lobbySpawnPoints;
        /// <summary>Shared placement origin; each map definition adds its own local spawn offset.</summary>
        public Transform GameplayMapAnchor => _gameplayMapAnchor;
        /// <summary>Only the currently committed map instance.</summary>
        public ArenaMapRuntime CurrentMap { get; private set; }
        /// <summary>Spawn markers for the active arena.</summary>
        public MapSpawnPoints CurrentSpawnPoints => CurrentMap != null ? CurrentMap.SpawnPoints : null;
        /// <summary>Legacy upright height accessor; use IsOutsideCurrentMap for elimination.</summary>
        public float RingOutY => CurrentMap != null ? CurrentMap.Bounds.WorldRingOutY : float.NegativeInfinity;

        /// <summary>Loads a ready map transactionally; a failed candidate never replaces the active arena.</summary>
        public bool TryLoad(string mapId, out MapSpawnPoints spawnPoints)
        {
            spawnPoints = null;
            if (_gameplayMapAnchor == null || _lobbySpawnPoints == null || _catalog == null ||
                !_catalog.TryGet(mapId, out var definition) || !definition.EnabledForMatchmaking)
            {
                Debug.LogError($"Map '{mapId}' is unavailable or loader references are missing.", this);
                return false;
            }
            if (!definition.TryValidate(out var error))
            {
                Debug.LogError($"Map '{mapId}' cannot be loaded: {error}", this);
                return false;
            }

            GameObject staging = null;
            GameObject candidate = null;
            try
            {
                // Inactive parent prevents OnEnable hazards before validation.
                staging = new GameObject("MapPreparation");
                staging.SetActive(false);
                staging.transform.SetParent(_gameplayMapAnchor, false);
                candidate = Instantiate(definition.Prefab, staging.transform, false);
                candidate.name = definition.Prefab.name;
                candidate.SetActive(false);
                candidate.transform.SetParent(_gameplayMapAnchor, false);
                // Place the entire gameplay shell before activation so mechanics cache the final world poses.
                candidate.transform.SetLocalPositionAndRotation(definition.SpawnOffset, Quaternion.identity);
                candidate.transform.localScale = Vector3.one;
                var runtime = candidate.GetComponent<ArenaMapRuntime>();
                if (runtime == null || !runtime.TryValidate(definition, out error))
                {
                    Debug.LogError($"Map '{mapId}' instance is invalid: {error}", this);
                    return false;
                }

                UnloadGameplayMap();
                CurrentMap = runtime;
                runtime.ConfigureTimeline(definition.Timing);
                candidate.SetActive(true);
                spawnPoints = runtime.SpawnPoints;
                candidate = null;
                return true;
            }
            catch (Exception exception)
            {
                Debug.LogException(exception, this);
                return false;
            }
            finally
            {
                DestroyMap(candidate);
                DestroyMap(staging);
            }
        }

        /// <summary>Uses the selected map's bounds rather than a shared fall threshold.</summary>
        public bool IsOutsideCurrentMap(Vector3 worldPosition) =>
            CurrentMap != null && CurrentMap.Bounds.IsOutside(worldPosition);

        /// <summary>Destroys only this loader's instance. The lobby is untouched.</summary>
        public void UnloadGameplayMap()
        {
            var instance = CurrentMap;
            CurrentMap = null;
            if (instance != null)
            {
                DestroyMap(instance.gameObject);
            }
        }

        private void OnDestroy() => UnloadGameplayMap();

        private static void DestroyMap(GameObject instance)
        {
            if (instance == null)
            {
                return;
            }
            instance.SetActive(false);
            if (Application.isPlaying)
            {
                Destroy(instance);
            }
            else
            {
                DestroyImmediate(instance);
            }
        }
    }
}
