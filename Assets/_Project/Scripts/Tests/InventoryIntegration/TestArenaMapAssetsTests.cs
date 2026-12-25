using NUnit.Framework;
using PawArena.Core.Match;
using PawArena.Gameplay.Maps;
using UnityEditor;

namespace PawArena.Tests.Inventory
{
    /// <summary>Verifies all matchmaking maps and their spawn capacities.</summary>
    public sealed class TestArenaMapAssetsTests
    {
        private const string CatalogPath =
            "Assets/_Project/ScriptableObjects/Configs/Match/ArenaMapCatalog.asset";

        [Test]
        public void ArenaMapCatalog_ContainsAllMapsWithMatchingSpawnCounts()
        {
            var catalog = AssetDatabase.LoadAssetAtPath<ArenaMapCatalog>(CatalogPath);

            Assert.That(catalog, Is.Not.Null);
            Assert.That(catalog.TryValidate(out var error), Is.True, error);
            Assert.That(catalog.Maps.Count, Is.EqualTo(8));
            foreach (var definition in catalog.Maps) { AssertMap(definition); }
        }

        [Test]
        public void Elevators_OnlyAllowsSolo()
        {
            var map = AssetDatabase.LoadAssetAtPath<ArenaMapDefinition>(
                "Assets/_Project/ScriptableObjects/Configs/Match/Map_Elevators.asset");
            Assert.That(map.SupportedModes, Is.EqualTo(new[] { MatchMode.Solos }));
            Assert.That(map.ShowModeSelection, Is.False);
        }

        private static void AssertMap(ArenaMapDefinition definition)
        {
            Assert.That(definition, Is.Not.Null);
            Assert.That(definition.Prefab, Is.Not.Null);
            Assert.That(definition.MinimumPlayers, Is.GreaterThanOrEqualTo(1));
            Assert.That(definition.MaximumPlayers, Is.GreaterThanOrEqualTo(definition.MinimumPlayers));
            Assert.That(definition.SupportedModes.Count, Is.GreaterThan(0));
            var spawnPoints = definition.Prefab.GetComponent<ArenaMapRuntime>().SpawnPoints;
            Assert.That(spawnPoints, Is.Not.Null);
            Assert.That(spawnPoints.Count, Is.EqualTo(definition.SpawnPointCount));
            Assert.That(spawnPoints.Count, Is.GreaterThanOrEqualTo(definition.MaximumPlayers));
            if (definition.ShowModeSelection)
                Assert.That(definition.SupportedModes.Count, Is.GreaterThan(1));
        }
    }
}
