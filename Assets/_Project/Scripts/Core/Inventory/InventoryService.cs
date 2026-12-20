using System;
using System.Collections.Generic;

namespace PawArena.Core.Inventory
{
    /// <summary>
    /// Enforces ownership-before-equip and catalog slot compatibility.
    /// </summary>
    public sealed class InventoryService : IInventoryService
    {
        private readonly IItemCatalog _catalog;
        private readonly HashSet<string> _ownedItemIds = new(StringComparer.Ordinal);
        private readonly Dictionary<EquipmentSlotId, string> _equipment = new();
        private readonly HashSet<string> _previewItemIds = new(StringComparer.Ordinal);
        private readonly Dictionary<EquipmentSlotId, string> _beforePreviewEquipment = new();

        /// <summary>
        /// Creates an inventory from an optional persisted snapshot.
        /// </summary>
        public InventoryService(IItemCatalog catalog, InventorySnapshot snapshot = null)
        {
            _catalog = catalog ?? throw new ArgumentNullException(nameof(catalog));
            RestoreSnapshot(snapshot);
#if UNITY_EDITOR || DEVELOPMENT_BUILD
            foreach (var item in _catalog.Items)
            {
                if (item.DevelopmentPreview && _ownedItemIds.Add(item.ItemId))
                {
                    _previewItemIds.Add(item.ItemId);
                }
            }
#endif
        }

        /// <inheritdoc />
        public event Action<string> ItemGranted;

        /// <inheritdoc />
        public event Action<EquipmentSlotId, string> ItemEquipped;

        /// <inheritdoc />
        public event Action<EquipmentSlotId, string> ItemUnequipped;

        /// <inheritdoc />
        public IReadOnlyCollection<string> OwnedItemIds => _ownedItemIds;

        /// <inheritdoc />
        public bool IsOwned(string itemId)
        {
            return !string.IsNullOrWhiteSpace(itemId) && _ownedItemIds.Contains(itemId);
        }

        /// <inheritdoc />
        public bool IsPermanentlyOwned(string itemId) => IsOwned(itemId) && !_previewItemIds.Contains(itemId);

        /// <inheritdoc />
        public bool IsEquipped(string itemId)
        {
            if (string.IsNullOrWhiteSpace(itemId))
            {
                return false;
            }

            foreach (var equippedItemId in _equipment.Values)
            {
                if (string.Equals(equippedItemId, itemId, StringComparison.Ordinal))
                {
                    return true;
                }
            }

            return false;
        }

        /// <inheritdoc />
        public InventoryOperationResult TryGrant(string itemId)
        {
            if (!_catalog.TryGet(itemId, out _))
            {
                return InventoryOperationResult.UnknownItem;
            }

            var wasPreview = _previewItemIds.Remove(itemId);
            if (!_ownedItemIds.Add(itemId) && !wasPreview)
            {
                return InventoryOperationResult.AlreadyOwned;
            }

            ItemGranted?.Invoke(itemId);
            return InventoryOperationResult.Success;
        }

        /// <inheritdoc />
        public InventoryOperationResult TryEquip(string itemId, EquipmentSlotId slot)
        {
            if (!_catalog.TryGet(itemId, out var item))
            {
                return InventoryOperationResult.UnknownItem;
            }

            if (!_ownedItemIds.Contains(itemId))
            {
                return InventoryOperationResult.NotOwned;
            }

            if (!item.SupportsSlot(slot))
            {
                return InventoryOperationResult.InvalidSlot;
            }

            if (_previewItemIds.Contains(itemId))
            {
                if (!_beforePreviewEquipment.ContainsKey(slot))
                {
                    _equipment.TryGetValue(slot, out var original);
                    _beforePreviewEquipment.Add(slot, original);
                }
            }
            else { _beforePreviewEquipment.Remove(slot); }

            if (_equipment.TryGetValue(slot, out var previousItemId))
            {
                if (string.Equals(previousItemId, itemId, StringComparison.Ordinal))
                {
                    return InventoryOperationResult.AlreadyEquipped;
                }

                _equipment[slot] = itemId;
                ItemUnequipped?.Invoke(slot, previousItemId);
            }
            else
            {
                _equipment.Add(slot, itemId);
            }

            ItemEquipped?.Invoke(slot, itemId);
            return InventoryOperationResult.Success;
        }

        /// <inheritdoc />
        public InventoryOperationResult TryUnequip(EquipmentSlotId slot)
        {
            if (!_equipment.TryGetValue(slot, out var itemId))
            {
                return InventoryOperationResult.NotEquipped;
            }

            _equipment.Remove(slot);
            _beforePreviewEquipment.Remove(slot);
            ItemUnequipped?.Invoke(slot, itemId);
            return InventoryOperationResult.Success;
        }

        /// <inheritdoc />
        public bool TryGetEquipped(EquipmentSlotId slot, out string itemId)
        {
            return _equipment.TryGetValue(slot, out itemId);
        }

        /// <inheritdoc />
        public InventorySnapshot CaptureSnapshot()
        {
            var snapshot = new InventorySnapshot();
            foreach (var itemId in _ownedItemIds)
            {
                if (!_previewItemIds.Contains(itemId)) { snapshot.OwnedItemIds.Add(itemId); }
            }

            snapshot.OwnedItemIds.Sort(StringComparer.Ordinal);

            foreach (var entry in _equipment)
            {
                var savedItemId = entry.Value;
                if (_previewItemIds.Contains(savedItemId))
                {
                    if (!_beforePreviewEquipment.TryGetValue(entry.Key, out savedItemId) || string.IsNullOrEmpty(savedItemId))
                    {
                        continue;
                    }
                }
                snapshot.Equipment.Add(new EquipmentEntryData
                {
                    SlotType = entry.Key.Type,
                    SlotIndex = entry.Key.Index,
                    ItemId = savedItemId
                });
            }

            snapshot.Equipment.Sort(CompareEquipmentEntries);
            return snapshot;
        }

        /// <summary>Swap two equally rare cosmetics in the local exchange. Commit the profile before notifying views.</summary>
        public bool Exchange(string give, string receive, Action persist)
        {
            if (persist == null || !_catalog.TryGet(give, out var a) || !_catalog.TryGet(receive, out var b) ||
                a.Rarity != b.Rarity || !IsTransferable(a) || !IsTransferable(b) ||
                !IsPermanentlyOwned(give) || IsPermanentlyOwned(receive) || IsEquipped(give) ||
                _beforePreviewEquipment.ContainsValue(give)) return false;

            bool wasPreview = _previewItemIds.Remove(receive);
            _ownedItemIds.Add(receive);
            _ownedItemIds.Remove(give);
            if (a.DevelopmentPreview)
            {
                _ownedItemIds.Add(give);
                _previewItemIds.Add(give);
            }
            try { persist(); }
            catch
            {
                _ownedItemIds.Add(give);
                _previewItemIds.Remove(give);
                if (wasPreview) _previewItemIds.Add(receive);
                else _ownedItemIds.Remove(receive);
                throw;
            }
            ItemGranted?.Invoke(receive);
            return true;
        }

        public static bool IsTransferable(ItemDescriptor item) =>
            item.Category != ItemCategory.Ability && item.AllowedSlots.Count > 0 &&
            (item.UnlockType == UnlockType.Coins || item.UnlockType == UnlockType.Egg);

        private static int CompareEquipmentEntries(EquipmentEntryData left, EquipmentEntryData right)
        {
            var typeComparison = left.SlotType.CompareTo(right.SlotType);
            return typeComparison != 0 ? typeComparison : left.SlotIndex.CompareTo(right.SlotIndex);
        }

        private void RestoreSnapshot(InventorySnapshot snapshot)
        {
            if (snapshot?.OwnedItemIds != null)
            {
                for (var i = 0; i < snapshot.OwnedItemIds.Count; i++)
                {
                    var itemId = snapshot.OwnedItemIds[i];
                    if (!string.IsNullOrWhiteSpace(itemId))
                    {
                        // Preserve retired entitlements so a temporary catalog omission cannot
                        // erase an item from the next profile save. Unknown items remain
                        // unequippable until their definition is restored.
                        _ownedItemIds.Add(itemId);
                    }
                }
            }

            if (snapshot?.Equipment == null)
            {
                return;
            }

            for (var i = 0; i < snapshot.Equipment.Count; i++)
            {
                var entry = snapshot.Equipment[i];
                if (entry == null || entry.SlotIndex < 0 ||
                    !_ownedItemIds.Contains(entry.ItemId) ||
                    !_catalog.TryGet(entry.ItemId, out var item))
                {
                    continue;
                }

                var slot = new EquipmentSlotId(entry.SlotType, entry.SlotIndex);
                if (item.SupportsSlot(slot))
                {
                    _equipment[slot] = entry.ItemId;
                }
            }
        }
    }
}
