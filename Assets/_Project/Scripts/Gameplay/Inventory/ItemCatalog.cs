using System;
using System.Collections.Generic;
using PawArena.Core.Inventory;
using UnityEngine;

namespace PawArena.Gameplay.Inventory
{
    /// <summary>
    /// Provides a validated, versioned inventory catalog to domain services.
    /// </summary>
    [CreateAssetMenu(fileName = "ItemCatalog", menuName = "Paw Arena/Inventory/Catalog")]
    public sealed class ItemCatalog : ScriptableObject, IItemCatalog
    {
        [SerializeField, Min(1)] private int _catalogVersion = 1;
        [SerializeField] private List<ItemDefinition> _definitions = new();

#if UNITY_EDITOR
        [Tooltip("Temporarily unlock every inventory tab in Play Mode. Restart Play Mode after changing this option.")]
        [SerializeField] private bool _previewAllInEditor;
#endif

        private readonly List<ItemDescriptor> _items = new();
        private readonly Dictionary<string, ItemDescriptor> _itemById = new(StringComparer.Ordinal);

        /// <summary>
        /// Gets the catalog version used by balancing and migration.
        /// </summary>
        public int CatalogVersion => _catalogVersion;

        /// <inheritdoc />
        public IReadOnlyList<ItemDescriptor> Items
        {
            get
            {
                EnsureCache();
                return _items;
            }
        }

        /// <inheritdoc />
        public bool TryGet(string itemId, out ItemDescriptor item)
        {
            item = null;
            EnsureCache();
            return !string.IsNullOrWhiteSpace(itemId) && _itemById.TryGetValue(itemId, out item);
        }

        /// <summary>Resolves the Unity presentation asset for a catalog identifier.</summary>
        public bool TryGetDefinition(string itemId, out ItemDefinition definition)
        {
            definition = null;
            if (string.IsNullOrWhiteSpace(itemId))
            {
                return false;
            }

            for (var i = 0; i < _definitions.Count; i++)
            {
                var candidate = _definitions[i];
                if (candidate != null && string.Equals(candidate.ItemId, itemId, StringComparison.Ordinal))
                {
                    definition = candidate;
                    return true;
                }
            }

            return false;
        }

        private void OnEnable() => RebuildCache(false);

        private void OnValidate()
        {
            _catalogVersion = Mathf.Max(1, _catalogVersion);
            RebuildCache(true);
        }

        private void EnsureCache()
        {
            if (_itemById.Count == 0 && _definitions.Count > 0)
            {
                RebuildCache(false);
            }
        }

        private void RebuildCache(bool logErrors)
        {
            _items.Clear();
            _itemById.Clear();

            bool previewAll = false;
#if UNITY_EDITOR
            previewAll = _previewAllInEditor;
#endif
            for (var i = 0; i < _definitions.Count; i++)
            {
                var definition = _definitions[i];
                if (definition == null)
                {
                    continue;
                }

                ItemDescriptor descriptor;
                try
                {
                    descriptor = definition.BuildDescriptor(previewAll);
                }
                catch (Exception exception)
                {
                    if (logErrors)
                    {
                        Debug.LogError(
                            $"Invalid item definition '{definition.name}': {exception.Message}",
                            definition);
                    }

                    continue;
                }

                if (!_itemById.TryAdd(descriptor.ItemId, descriptor))
                {
                    if (logErrors)
                    {
                        Debug.LogError($"Duplicate item ID '{descriptor.ItemId}'.", definition);
                    }

                    continue;
                }

                // Keep legacy grants and ownership resolvable without offering placeholder cards.
                if (descriptor.Category == ItemCategory.Emote && definition is not EmoteDefinition) { continue; }
                if (descriptor.Category == ItemCategory.Effect && definition is not EffectDefinition) { continue; }
                if (descriptor.Category == ItemCategory.Ability &&
                    (definition is not AbilityDefinition skill || skill.Tuning == null)) { continue; }
                _items.Add(descriptor);
            }
        }
    }
}
