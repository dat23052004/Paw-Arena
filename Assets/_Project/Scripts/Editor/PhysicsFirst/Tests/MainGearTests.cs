using System.Linq;
using NUnit.Framework;
using PawArena.Gameplay.Inventory;
using UnityEditor;
using UnityEngine;

namespace PawArena.Editor.PhysicsFirst.Tests
{
    public sealed class MainGearTests
    {
        [Test]
        public void SumoGearUsesPlayableBodyBindPose()
        {
            const string path = "Assets/_Project/ScriptableObjects/Inventory/CatGear/CatGearLibrary.asset";
            var library = AssetDatabase.LoadAssetAtPath<CatGearLibrary>(path);
            var player = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/_Project/Prefabs/Player/PF_Player.prefab");
            var body = player.GetComponentsInChildren<SkinnedMeshRenderer>(true).Single(r => r.name == "SK_Cat_UnityRefined");
            Assert.That(library.Gear.Count, Is.GreaterThanOrEqualTo(8));
            Assert.That(library.Gear.Select(g => g.ItemId), Is.Unique);
            foreach (var gear in library.Gear)
            {
                Assert.That(gear.IsValid, Is.True, gear.name);
                Assert.That(gear.Icon && gear.Thumbnail, Is.True, gear.name);
                Assert.That(gear.Mesh.vertexCount, Is.Positive, gear.name);
                Assert.That(gear.BoneNames, Is.EqualTo(body.bones.Select(b => b.name)), gear.name);
                Assert.That(gear.RootBoneName, Is.EqualTo(body.rootBone.name), gear.name);
                Assert.That(gear.Mesh.bindposes, Is.EqualTo(body.sharedMesh.bindposes), gear.name);
                Assert.That(gear.LocalScale, Is.EqualTo(Vector3.one), gear.name);
                Assert.That(gear.LocalPosition, Is.EqualTo(Vector3.zero), gear.name);
                Assert.That(gear.LocalRotation, Is.EqualTo(Quaternion.identity), gear.name);
            }
        }
    }
}
