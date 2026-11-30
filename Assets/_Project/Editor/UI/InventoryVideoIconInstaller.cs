using System;
using System.Collections.Generic;
using System.IO;
using PawArena.Core.Inventory;
using PawArena.Gameplay.Inventory;
using UnityEditor;
using UnityEditor.U2D;
using UnityEngine;
using UnityEngine.U2D;

namespace PawArena.Editor.UI
{
    /// <summary>Imports the video-matched Inventory icon set and wires it to the UI catalog.</summary>
    public static class InventoryVideoIconInstaller
    {
        private const string IconRoot = "Assets/_Project/Sprites/UI/Inventory_Items";
        private const string DefinitionRoot =
            "Assets/_Project/ScriptableObjects/Inventory/VideoPreview";
        private const string CatalogPath =
            "Assets/_Project/ScriptableObjects/Inventory/CatSkins/CatSkinCatalog.asset";
        private const string AtlasPath = "Assets/_Project/Atlases/Atlas_UI_Inventory.spriteatlas";
        private const string PendingMarker = "CodexReview/InventoryVideoIcons.pending";
        private const string PendingSessionKey = "PawArena.InventoryVideoIcons.Pending";

        private static readonly ItemSpec[] Specs =
        {
            // Furs: 45 entries visible in the reference video.
            Fur("ginger", "Ginger", ItemRarity.Common),
            Fur("grey", "Grey", ItemRarity.Common),
            Fur("black", "Black", ItemRarity.Common),
            Fur("tuxedo", "Tuxedo", ItemRarity.Common),
            Fur("white", "White", ItemRarity.Common),
            Fur("candy_corn", "Candy Corn", ItemRarity.Rare),
            Fur("wraith", "Wraith", ItemRarity.Rare),
            Fur("mummy", "Mummy", ItemRarity.Rare),
            Fur("pumpkin", "Pumpkin", ItemRarity.Rare),
            Fur("roswell_grey", "Roswell Grey", ItemRarity.Rare),
            Fur("scarecrow", "Scarecrow", ItemRarity.Rare),
            Fur("tiger", "Tiger", ItemRarity.Common),
            Fur("cosmic_jelly", "Cosmic Jelly", ItemRarity.Epic),
            Fur("harlequin", "Harlequin", ItemRarity.Rare),
            Fur("hellfire", "Hellfire", ItemRarity.Epic),
            Fur("hazmat", "Hazmat", ItemRarity.Rare),
            Fur("hologram", "Hologram", ItemRarity.Epic),
            Fur("vampire", "Vampire", ItemRarity.Epic),
            Fur("geode", "Geode", ItemRarity.Legendary),
            Fur("tentacat", "Tentacat", ItemRarity.Epic),
            Fur("rainbow", "Rainbow", ItemRarity.Epic),
            Fur("galaxy_emperor", "Galaxy Emperor", ItemRarity.Legendary),
            Fur("calico", "Calico", ItemRarity.Common),
            Fur("russian_blue", "Russian Blue", ItemRarity.Common),
            Fur("siamese", "Siamese", ItemRarity.Common),
            Fur("ninja", "Ninja", ItemRarity.Rare),
            Fur("plasma", "Plasma", ItemRarity.Epic),
            Fur("gold", "Gold", ItemRarity.Legendary),
            Fur("skeleton", "Skeleton", ItemRarity.Epic),
            Fur("snow_leopard", "Snow Leopard", ItemRarity.Rare),
            Fur("cathulhu", "Cathulhu", ItemRarity.Legendary),
            Fur("death_moth", "Death Moth", ItemRarity.Legendary),
            Fur("grave_warlock", "Grave Warlock", ItemRarity.Mythic),
            Fur("meowdusa", "Meowdusa", ItemRarity.Mythic),
            Fur("oni_ronin", "Oni Ronin", ItemRarity.Mythic),
            Fur("porcelain", "Porcelain", ItemRarity.Mythic),
            Fur("voltage", "Voltage", ItemRarity.Legendary),
            Fur("galaxy", "Galaxy", ItemRarity.Legendary),
            Fur("apothecat", "Apothecat", ItemRarity.Mythic),
            Fur("fairy_queen", "Fairy Queen", ItemRarity.Mythic),
            Fur("hyper_rainbow", "Hyper Rainbow", ItemRarity.Mythic),
            Fur("toxic_tabby", "Toxic Tabby", ItemRarity.Legendary),
            Fur("wendigo", "Wendigo", ItemRarity.Mythic),
            Fur("wild_card", "Wild Card", ItemRarity.Mythic),
            Fur("glitch", "Glitch", ItemRarity.Mythic),

            // Abilities: 16 entries visible in the reference video.
            Ability("dash", "Dash", ItemRarity.Common, UnlockType.Default),
            Ability("nine_lives", "Nine Lives", ItemRarity.Common, UnlockType.Default),
            Ability("hiss", "Hiss", ItemRarity.Common, UnlockType.Coins, 750),
            Ability("pounce", "Pounce", ItemRarity.Common, UnlockType.Coins, 750),
            Ability("anchor", "Anchor", ItemRarity.Rare, UnlockType.Coins, 2000),
            Ability("stomp", "Stomp", ItemRarity.Rare, UnlockType.Coins, 2000),
            Ability("catnip", "Catnip", ItemRarity.Epic, UnlockType.Coins, 5000),
            Ability("fluff_up", "Fluff Up", ItemRarity.Epic, UnlockType.Coins, 5000),
            Ability("hairball", "Hairball", ItemRarity.Legendary, UnlockType.Coins, 12000),
            Ability("graveyard", "Graveyard", ItemRarity.Mythic, UnlockType.Pack),
            Ability("shark_attack", "Shark Attack", ItemRarity.Mythic, UnlockType.Pack),
            Ability("stone_gaze", "Stone Gaze", ItemRarity.Mythic, UnlockType.Pack),
            Ability("strings_attached", "Strings Attached", ItemRarity.Mythic, UnlockType.Pack),
            Ability("thunderbolt", "Thunderbolt", ItemRarity.Mythic, UnlockType.Pack),
            Ability("void_crush", "Void Crush", ItemRarity.Mythic, UnlockType.Pack),
            Ability("wind_shurikens", "Wind Shurikens", ItemRarity.Mythic, UnlockType.Pack),

            // Gear: the eight existing gameplay definitions receive the new icons.
            Gear("hachimaki", "Hachimaki", ItemRarity.Common),
            Gear("black_mawashi", "Black Mawashi", ItemRarity.Common),
            Gear("indigo_mawashi", "Indigo Mawashi", ItemRarity.Common),
            Gear("crimson_mawashi", "Crimson Mawashi", ItemRarity.Rare),
            Gear("gyoji_fan", "Gyoji Fan", ItemRarity.Rare),
            Gear("topknot", "Topknot", ItemRarity.Rare),
            Gear("kesho_mawashi", "Kesho Mawashi", ItemRarity.Epic),
            Gear("yokozuna_rope", "Yokozuna Rope", ItemRarity.Legendary),

            // Effects: 25 entries visible in the reference video.
            Effect("confetti", "Confetti", ItemRarity.Common, UnlockType.Default),
            Effect("dizzy_stars", "Dizzy Stars", ItemRarity.Common, UnlockType.Default),
            Effect("dust_puffs", "Dust Puffs", ItemRarity.Common, UnlockType.Default),
            Effect("poof", "Poof", ItemRarity.Common, UnlockType.Default),
            Effect("sparks", "Sparks", ItemRarity.Common, UnlockType.Default),
            Effect("paw_prints", "Paw Prints", ItemRarity.Common, UnlockType.Default),
            Effect("comet_trail", "Comet Trail", ItemRarity.Rare, UnlockType.Default),
            Effect("fish_bones", "Fish Bones", ItemRarity.Common, UnlockType.Coins, 300),
            Effect("bird_flock", "Bird Flock", ItemRarity.Rare, UnlockType.Coins, 2000),
            Effect("fireworks", "Fireworks", ItemRarity.Rare, UnlockType.Coins, 2000),
            Effect("skull_mark", "Skull Mark", ItemRarity.Rare, UnlockType.Coins, 2000),
            Effect("sparkle_steps", "Sparkle Steps", ItemRarity.Rare, UnlockType.Coins, 2000),
            Effect("bullseye", "Bullseye", ItemRarity.Epic, UnlockType.Coins, 5000),
            Effect("explosion", "Explosion", ItemRarity.Epic, UnlockType.Coins, 5000),
            Effect("sakura_trail", "Sakura Trail", ItemRarity.Epic, UnlockType.Coins, 5000),
            Effect("crimson_bloom", "Crimson Bloom", ItemRarity.Legendary, UnlockType.Pack),
            Effect("dragged_under", "Dragged Under", ItemRarity.Legendary, UnlockType.Pack),
            Effect("gone_batty", "Gone Batty", ItemRarity.Legendary, UnlockType.Pack),
            Effect("petrified", "Petrified", ItemRarity.Legendary, UnlockType.Pack),
            Effect("raijins_claw", "Raijin's Claw", ItemRarity.Legendary, UnlockType.Pack),
            Effect("shattered", "Shattered", ItemRarity.Legendary, UnlockType.Pack),
            Effect("gold_rain", "Gold Rain", ItemRarity.Legendary, UnlockType.Coins, 12000),
            Effect("close_encounter", "Close Encounter", ItemRarity.Mythic, UnlockType.Pack),
            Effect("rainbow_burst", "Rainbow Burst", ItemRarity.Mythic, UnlockType.Pack),
            Effect("rainbow_trail", "Rainbow Trail", ItemRarity.Mythic, UnlockType.Pack),

            // Emotes: ten named entries plus five obscured bottom-row previews.
            Emote("wave", "Wave", ItemRarity.Common, UnlockType.Default),
            Emote("stretch", "Stretch", ItemRarity.Common, UnlockType.Default),
            Emote("loaf", "Loaf", ItemRarity.Common, UnlockType.Default),
            Emote("nap_attack", "Nap Attack", ItemRarity.Common, UnlockType.Default),
            Emote(
                "beam_me_up",
                "Beam Me Up",
                ItemRarity.Epic,
                UnlockType.Default,
                itemIdOverride: "beam"),
            Emote("lick_paw", "Lick Paw", ItemRarity.Common, UnlockType.Coins, 750),
            Emote("salt_throw", "Salt Throw", ItemRarity.Rare, UnlockType.Coins, 2000),
            Emote("tea_ceremony", "Tea Ceremony", ItemRarity.Rare, UnlockType.Coins, 2000),
            Emote("bumper_cart", "Bumper Cart", ItemRarity.Epic, UnlockType.Egg),
            Emote("fish_shred", "Fish Shred", ItemRarity.Legendary, UnlockType.Pack),
            EmotePreview(11, UnlockType.Egg),
            EmotePreview(12, UnlockType.Egg),
            EmotePreview(13, UnlockType.Coins, 5000),
            EmotePreview(14, UnlockType.Coins, 5000),
            EmotePreview(15, UnlockType.Coins, 5000)
        };

        /// <summary>Runs the complete import from the Unity menu.</summary>
        [MenuItem("Paw Arena/UI/Import Video Inventory Icons")]
        public static void ApplyFromMenu() => Apply();

        [InitializeOnLoadMethod]
        private static void QueuePendingImport()
        {
            if (!File.Exists(PendingMarker) || SessionState.GetBool(PendingSessionKey, false))
            {
                return;
            }

            EditorApplication.delayCall += TryApplyPendingImport;
        }

        private static void TryApplyPendingImport()
        {
            if (!File.Exists(PendingMarker))
            {
                return;
            }

            if (EditorApplication.isCompiling || EditorApplication.isUpdating)
            {
                EditorApplication.delayCall += TryApplyPendingImport;
                return;
            }

            SessionState.SetBool(PendingSessionKey, true);
            try
            {
                Apply();
                File.Delete(PendingMarker);
                Debug.Log("Pending Inventory video icon import completed successfully.");
            }
            catch (Exception exception)
            {
                Debug.LogException(exception);
            }
            finally
            {
                SessionState.SetBool(PendingSessionKey, false);
            }
        }

        /// <summary>Batch-mode entry point used by Codex to apply and validate the icon set.</summary>
        public static void Apply()
        {
            AssetDatabase.Refresh(ImportAssetOptions.ForceSynchronousImport);
            var definitions = LoadDefinitions();
            var catalog = AssetDatabase.LoadAssetAtPath<ItemCatalog>(CatalogPath);
            if (catalog == null)
            {
                throw new InvalidOperationException($"Inventory catalog was not found at {CatalogPath}.");
            }

            var changed = false;
            var created = 0;
            var updated = 0;

            for (var i = 0; i < Specs.Length; i++)
            {
                var spec = Specs[i];
                ConfigureSprite(spec.IconPath);
                var sprite = AssetDatabase.LoadAssetAtPath<Sprite>(spec.IconPath);
                if (sprite == null)
                {
                    throw new InvalidOperationException($"Sprite import failed for {spec.IconPath}.");
                }

                if (!definitions.TryGetValue(spec.ItemId, out var definition))
                {
                    definition = CreateDefinition(spec, sprite);
                    definitions.Add(spec.ItemId, definition);
                    created++;
                    changed = true;
                }
                else if (AssignIcon(definition, sprite))
                {
                    updated++;
                    changed = true;
                }

                changed |= EnsureCatalogContains(catalog, definition);
            }

            changed |= EnsureAtlasContainsIconFolder();
            if (changed)
            {
                IncrementCatalogVersion(catalog);
            }

            EditorUtility.SetDirty(catalog);
            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh(ImportAssetOptions.ForceSynchronousImport);
            Validate(catalog);
            Debug.Log(
                $"Inventory video icon import complete: {Specs.Length} sprites, " +
                $"{created} preview definitions created, {updated} existing definitions updated.");
        }

        private static Dictionary<string, ItemDefinition> LoadDefinitions()
        {
            var result = new Dictionary<string, ItemDefinition>(StringComparer.Ordinal);
            var guids = AssetDatabase.FindAssets(
                "t:ItemDefinition",
                new[] { "Assets/_Project/ScriptableObjects/Inventory" });
            for (var i = 0; i < guids.Length; i++)
            {
                var path = AssetDatabase.GUIDToAssetPath(guids[i]);
                var definition = AssetDatabase.LoadAssetAtPath<ItemDefinition>(path);
                if (definition != null && !string.IsNullOrWhiteSpace(definition.ItemId))
                {
                    result[definition.ItemId] = definition;
                }
            }

            return result;
        }

        private static void ConfigureSprite(string path)
        {
            AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceSynchronousImport);
            if (AssetImporter.GetAtPath(path) is not TextureImporter importer)
            {
                throw new InvalidOperationException($"Texture importer is unavailable for {path}.");
            }

            var changed = importer.textureType != TextureImporterType.Sprite ||
                importer.spriteImportMode != SpriteImportMode.Single ||
                !importer.alphaIsTransparency || importer.mipmapEnabled ||
                importer.wrapMode != TextureWrapMode.Clamp ||
                importer.filterMode != FilterMode.Bilinear ||
                importer.textureCompression != TextureImporterCompression.Uncompressed ||
                importer.maxTextureSize != 512 || importer.spritePixelsPerUnit != 100f;
            if (!changed)
            {
                return;
            }

            importer.textureType = TextureImporterType.Sprite;
            importer.spriteImportMode = SpriteImportMode.Single;
            importer.alphaSource = TextureImporterAlphaSource.FromInput;
            importer.alphaIsTransparency = true;
            importer.mipmapEnabled = false;
            importer.sRGBTexture = true;
            importer.wrapMode = TextureWrapMode.Clamp;
            importer.filterMode = FilterMode.Bilinear;
            importer.textureCompression = TextureImporterCompression.Uncompressed;
            importer.maxTextureSize = 512;
            importer.npotScale = TextureImporterNPOTScale.None;
            importer.spritePixelsPerUnit = 100f;
            importer.SaveAndReimport();
        }

        private static ItemDefinition CreateDefinition(ItemSpec spec, Sprite sprite)
        {
            EnsureFolder(DefinitionRoot);
            var categoryFolder = $"{DefinitionRoot}/{spec.Category}";
            EnsureFolder(categoryFolder);
            var fileName = spec.ItemId.Replace("/", "_") + ".asset";
            var path = $"{categoryFolder}/{fileName}";
            var definition = ScriptableObject.CreateInstance<ItemDefinition>();
            definition.name = spec.DisplayName.Replace(" ", "_");
            AssetDatabase.CreateAsset(definition, path);
            Undo.RegisterCreatedObjectUndo(definition, "Create Inventory Preview Item");

            var serialized = new SerializedObject(definition);
            serialized.FindProperty("_itemId").stringValue = spec.ItemId;
            serialized.FindProperty("_displayName").stringValue = spec.DisplayName;
            serialized.FindProperty("_description").stringValue =
                $"{spec.DisplayName} inventory preview reconstructed from the reference video.";
            serialized.FindProperty("_category").enumValueIndex = (int)spec.Category;
            serialized.FindProperty("_rarity").enumValueIndex = (int)spec.Rarity;
            serialized.FindProperty("_unlockType").enumValueIndex = (int)spec.UnlockType;
            serialized.FindProperty("_price").longValue = spec.Price;
            serialized.FindProperty("_icon").objectReferenceValue = sprite;
            serialized.FindProperty("_previewPrefab").objectReferenceValue = null;
            serialized.FindProperty("_allowedSlots").ClearArray();
            serialized.ApplyModifiedPropertiesWithoutUndo();
            EditorUtility.SetDirty(definition);
            return definition;
        }

        private static bool AssignIcon(ItemDefinition definition, Sprite sprite)
        {
            if (definition.Icon == sprite)
            {
                return false;
            }

            Undo.RecordObject(definition, "Assign Inventory Icon");
            var serialized = new SerializedObject(definition);
            serialized.FindProperty("_icon").objectReferenceValue = sprite;
            serialized.ApplyModifiedProperties();
            EditorUtility.SetDirty(definition);
            return true;
        }

        private static bool EnsureCatalogContains(ItemCatalog catalog, ItemDefinition definition)
        {
            var serialized = new SerializedObject(catalog);
            var definitions = serialized.FindProperty("_definitions");
            for (var i = 0; i < definitions.arraySize; i++)
            {
                if (definitions.GetArrayElementAtIndex(i).objectReferenceValue == definition)
                {
                    return false;
                }
            }

            Undo.RecordObject(catalog, "Add Inventory Preview Item");
            definitions.InsertArrayElementAtIndex(definitions.arraySize);
            definitions.GetArrayElementAtIndex(definitions.arraySize - 1).objectReferenceValue = definition;
            serialized.ApplyModifiedProperties();
            EditorUtility.SetDirty(catalog);
            return true;
        }

        private static void IncrementCatalogVersion(ItemCatalog catalog)
        {
            Undo.RecordObject(catalog, "Increment Inventory Catalog Version");
            var serialized = new SerializedObject(catalog);
            var version = serialized.FindProperty("_catalogVersion");
            version.intValue = Math.Max(1, version.intValue + 1);
            serialized.ApplyModifiedProperties();
        }

        private static bool EnsureAtlasContainsIconFolder()
        {
            var atlas = AssetDatabase.LoadAssetAtPath<SpriteAtlas>(AtlasPath);
            var folder = AssetDatabase.LoadAssetAtPath<DefaultAsset>(IconRoot);
            if (atlas == null || folder == null)
            {
                throw new InvalidOperationException("Inventory sprite atlas or icon folder is missing.");
            }

            var packables = atlas.GetPackables();
            for (var i = 0; i < packables.Length; i++)
            {
                if (AssetDatabase.GetAssetPath(packables[i]) == IconRoot)
                {
                    return false;
                }
            }

            Undo.RecordObject(atlas, "Add Inventory Icons To Atlas");
            atlas.Add(new UnityEngine.Object[] { folder });
            EditorUtility.SetDirty(atlas);
            SpriteAtlasUtility.PackAtlases(
                new[] { atlas },
                EditorUserBuildSettings.activeBuildTarget);
            return true;
        }

        private static void Validate(ItemCatalog catalog)
        {
            for (var i = 0; i < Specs.Length; i++)
            {
                var spec = Specs[i];
                if (!catalog.TryGetDefinition(spec.ItemId, out var definition) || definition.Icon == null)
                {
                    throw new InvalidOperationException(
                        $"Catalog validation failed for '{spec.ItemId}'.");
                }
            }
        }

        private static void EnsureFolder(string path)
        {
            if (AssetDatabase.IsValidFolder(path))
            {
                return;
            }

            var parent = Path.GetDirectoryName(path)?.Replace('\\', '/');
            var name = Path.GetFileName(path);
            if (string.IsNullOrWhiteSpace(parent) || string.IsNullOrWhiteSpace(name))
            {
                throw new InvalidOperationException($"Invalid asset folder path: {path}.");
            }

            EnsureFolder(parent);
            AssetDatabase.CreateFolder(parent, name);
        }

        private static ItemSpec Fur(string id, string name, ItemRarity rarity) =>
            new($"fur_{id}", name, ItemCategory.Fur, rarity, UnlockType.Grant, 0,
                $"{IconRoot}/Furs/fur_{id}.png");

        private static ItemSpec Ability(
            string id,
            string name,
            ItemRarity rarity,
            UnlockType unlockType,
            long price = 0) =>
            new($"ability_{id}", name, ItemCategory.Ability, rarity, unlockType, price,
                $"{IconRoot}/Abilities/ability_{id}.png");

        private static ItemSpec Gear(string id, string name, ItemRarity rarity) =>
            new($"gear_{id}", name, ItemCategory.Gear, rarity, UnlockType.Grant, 0,
                $"{IconRoot}/Gear/gear_{id}.png");

        private static ItemSpec Effect(
            string id,
            string name,
            ItemRarity rarity,
            UnlockType unlockType,
            long price = 0) =>
            new($"effect_{id}", name, ItemCategory.Effect, rarity, unlockType, price,
                $"{IconRoot}/Effects/effect_{id}.png");

        private static ItemSpec Emote(
            string id,
            string name,
            ItemRarity rarity,
            UnlockType unlockType,
            long price = 0,
            string itemIdOverride = null) =>
            new(
                $"emote_{itemIdOverride ?? id}",
                name,
                ItemCategory.Emote,
                rarity,
                unlockType,
                price,
                $"{IconRoot}/Emotes/emote_{id}.png");

        private static ItemSpec EmotePreview(int index, UnlockType unlockType, long price = 0) =>
            new(
                $"emote_video_preview_{index}",
                "Locked Emote",
                ItemCategory.Emote,
                index >= 13 ? ItemRarity.Epic : ItemRarity.Rare,
                unlockType,
                price,
                $"{IconRoot}/Emotes/emote_preview_{index}.png");

        private sealed class ItemSpec
        {
            public ItemSpec(
                string itemId,
                string displayName,
                ItemCategory category,
                ItemRarity rarity,
                UnlockType unlockType,
                long price,
                string iconPath)
            {
                ItemId = itemId;
                DisplayName = displayName;
                Category = category;
                Rarity = rarity;
                UnlockType = unlockType;
                Price = price;
                IconPath = iconPath;
            }

            public string ItemId { get; }
            public string DisplayName { get; }
            public ItemCategory Category { get; }
            public ItemRarity Rarity { get; }
            public UnlockType UnlockType { get; }
            public long Price { get; }
            public string IconPath { get; }
        }
    }
}
