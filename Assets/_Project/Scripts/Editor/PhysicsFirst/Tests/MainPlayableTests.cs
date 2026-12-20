using System.Linq;
using NUnit.Framework;
using PawArena.Gameplay.Bots;
using PawArena.Gameplay.Characters;
using PawArena.Gameplay.Characters.PhysicsFirst;
using PawArena.Gameplay.Combat;
using PawArena.Gameplay.Inventory;
using PawArena.Gameplay.Player;
using UnityEditor;
using UnityEngine;

namespace PawArena.Editor.PhysicsFirst.Tests
{
    public sealed class MainPlayableTests
    {
        [TestCase("Assets/_Project/Prefabs/Player/PF_Player.prefab")]
        [TestCase("Assets/_Project/Prefabs/Bots/PF_Bot.prefab")]
        public void MainActorUsesOnePlayableRig(string prefabPath)
        {
            var actor = AssetDatabase.LoadAssetAtPath<GameObject>(prefabPath);
            var simulations = actor.GetComponentsInChildren<CharacterSimulation>(true);
            Assert.That(simulations, Has.Length.EqualTo(1));
            var sim = simulations[0];
            Assert.That(actor.transform.Find("ActiveRagdoll"), Is.EqualTo(sim.transform));
            Assert.That(PrefabUtility.GetPrefabAssetPathOfNearestInstanceRoot(sim.gameObject), Is.EqualTo(R06PlayableBuilder.PrefabPath));
            Assert.That(actor.GetComponent<PlayableActor>().Simulation, Is.EqualTo(sim));
            Assert.That(actor.GetComponentsInChildren<IPhysicalActor>(true), Has.Length.EqualTo(1));
            Assert.That(actor.GetComponentsInChildren<ExperimentalHandContact>(true), Has.Length.EqualTo(2));
            Assert.That(new SerializedObject(actor.GetComponent<CatLocomotion>()).FindProperty("_settings"), Is.Null);
            Assert.That(actor.GetComponentsInChildren<MonoBehaviour>(true), Has.None.Null);
            var isPlayer = actor.GetComponent<CatPlayerController>() != null;
            Assert.That(actor.GetComponent<CatBotController>() != null, Is.EqualTo(!isPlayer));
            Assert.That(actor.GetComponent<CatCombatant>().IsPlayer, Is.EqualTo(isPlayer));
            var combat = new SerializedObject(actor.GetComponent<CatPlayerCombat>());
            Assert.That(combat.FindProperty("_effects").objectReferenceValue, Is.EqualTo(actor.GetComponent<CatCombatEffects>()));
            var skin = new SerializedObject(actor.GetComponent<CatSkinController>());
            var body = (SkinnedMeshRenderer)skin.FindProperty("_bodyRenderer").objectReferenceValue;
            Assert.That(body.transform.IsChildOf(sim.transform), Is.True);
            foreach (var animator in actor.GetComponentsInChildren<Animator>(true))
            {
                Assert.That(animator.enabled, Is.False);
                Assert.That(animator.runtimeAnimatorController, Is.Null);
            }
            Assert.That(actor.GetComponent<CapsuleCollider>().isTrigger, Is.True);
            Assert.That(actor.GetComponent<Rigidbody>().useGravity, Is.False);
            Assert.That(sim.BodyCount, Is.EqualTo(15));
            Assert.That(sim.JointCount, Is.EqualTo(14));
            Assert.That(sim.GetComponent<ExperimentalPhysicsPresentation>().BindingCount, Is.EqualTo(22));
            Assert.That(AssetDatabase.GetAssetPath(sim.Profile), Is.EqualTo(R06PlayableBuilder.RigPath));
            var data = new SerializedObject(sim);
            Assert.That(data.FindProperty("_generatedFingerprint").stringValue, Is.EqualTo(sim.Profile.Fingerprint));
            Assert.That(data.FindProperty("_startMotionActive").boolValue, Is.True);
            Assert.That(AssetDatabase.GetAssetPath(data.FindProperty("_motionProfile").objectReferenceValue), Is.EqualTo(R06PlayableBuilder.MotionPath));
            Assert.That(AssetDatabase.GetAssetPath(data.FindProperty("_armProfile").objectReferenceValue), Is.EqualTo(R06PlayableBuilder.ArmsPath));
        }

        [TestCase("LeftFoot")]
        [TestCase("RightFoot")]
        public void PlayableFoot_HasOneConvexSoleWithFlatBaseAndRoundedEdges(string id)
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(R06PlayableBuilder.PrefabPath);
            var sim = prefab.GetComponent<CharacterSimulation>();
            var spec = sim.Profile.Bodies.Single(b => b.Id == id);
            var body = sim.GetComponentsInChildren<Rigidbody>(true).Single(b => b.name == id);
            var sole = body.GetComponentsInChildren<Collider>(true).Single() as MeshCollider;
            Assert.That(spec.Shape, Is.EqualTo("RoundedSole"));
            Assert.That(sole, Is.Not.Null);
            Assert.That(sole.convex && sole.enabled && !sole.isTrigger, Is.True);
            Assert.That(Vector3.Distance(sole.transform.localPosition, spec.Center), Is.LessThan(.0001f));
            Assert.That(Vector3.Distance(sole.transform.localScale, Vector3.one), Is.LessThan(.0001f));
            var mesh = sole.sharedMesh;
            Assert.That(mesh, Is.Not.Null);
            Assert.That(mesh.bounds.center.magnitude, Is.LessThan(.0001f));
            Assert.That(Vector3.Distance(mesh.bounds.size, spec.Size), Is.LessThan(.0001f));
            var half = spec.Size * .5f;
            var baseRing = mesh.vertices.Where(v => Mathf.Abs(v.y + half.y) < .0001f).ToArray();
            Assert.That(baseRing.Length, Is.GreaterThanOrEqualTo(4));
            Assert.That(baseRing.Max(v => Mathf.Abs(v.x)), Is.InRange(half.x * .6f, half.x - .005f));
            Assert.That(baseRing.Max(v => Mathf.Abs(v.z)), Is.InRange(half.z * .6f, half.z - .005f));
            Assert.That(mesh.vertices.Any(v => v.y > -half.y + .001f && v.y < 0 &&
                Mathf.Abs(v.x) > baseRing.Max(p => Mathf.Abs(p.x)) && Mathf.Abs(v.x) < half.x - .001f), Is.True);
        }

        [TestCase("Assets/_Project/Prefabs/Player/PF_Player.prefab")]
        [TestCase("Assets/_Project/Prefabs/Bots/PF_Bot.prefab")]
        public void R06FursKeepFaceSkeletonAndPhysicsWhenSwapping(string path)
        {
            const string folder = "Assets/_Project/ScriptableObjects/Inventory/CatSkins/";
            var library = AssetDatabase.LoadAssetAtPath<CatSkinLibrary>(folder + "CatSkinLibrary.asset");
            var instance = Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>(path));
            try
            {
                var controller = instance.GetComponent<CatSkinController>();
                var body = instance.GetComponentsInChildren<SkinnedMeshRenderer>(true)
                    .Single(r => r.name == "SK_Cat_UnityRefined");
                var original = body.sharedMesh;
                var face = body.sharedMaterials.Skip(1).ToArray();
                var bones = body.bones;
                var colliders = instance.GetComponentsInChildren<Collider>(true);
                Assert.That(library.Skins.Select(s => s.ItemId).Distinct().Count(), Is.EqualTo(53));
                Assert.That(library.Skins.Count(s => s.DetailMesh != null && s.DetailMesh.vertexCount > 0), Is.EqualTo(53));
                Assert.That(library.Skins.Select(s => s.DetailMesh).Distinct().Count(), Is.EqualTo(53));
                Assert.That(library.Skins.Count(s => s.DetailMesh != null && s.DetailMesh.blendShapeCount == 3), Is.EqualTo(5));
                foreach (var skin in library.Skins.Concat(new[] { library.DefaultSkin }))
                {
                    Assert.That(skin.CompatibleMesh, Is.SameAs(original), skin.ItemId);
                    Assert.That(controller.TryApply(skin), Is.True, skin.ItemId);
                    Assert.That(body.sharedMesh, Is.SameAs(original));
                    Assert.That(body.sharedMaterials[0], Is.SameAs(skin.Coat));
                    Assert.That(body.sharedMaterials.Skip(1), Is.EqualTo(face));
                    Assert.That(body.bones, Is.EqualTo(bones));
                    var detail = body.transform.Find("Skin Detail Geometry");
                    Assert.That(detail != null && detail.gameObject.activeSelf, Is.EqualTo(skin.DetailMesh != null));
                    if (skin.DetailMesh != null)
                    {
                        var renderer = detail.GetComponent<SkinnedMeshRenderer>();
                        Assert.That(renderer.bones, Is.EqualTo(bones));
                        Assert.That(renderer.sharedMesh, Is.SameAs(skin.DetailMesh));
                    }
                }
                Assert.That(instance.GetComponentsInChildren<Collider>(true), Is.EqualTo(colliders));
            }
            finally { Object.DestroyImmediate(instance); }
        }


        [Test]
        public void MainLoadsBothActorsAndTheSamePlayablePrefab()
        {
            var paths = AssetDatabase.GetDependencies(R06PlayableBuilder.ScenePath, true);
            Assert.That(paths, Does.Contain("Assets/_Project/Prefabs/Player/PF_Player.prefab"));
            Assert.That(paths, Does.Contain("Assets/_Project/Prefabs/Bots/PF_Bot.prefab"));
            Assert.That(paths, Does.Contain(R06PlayableBuilder.PrefabPath));
            Assert.That(paths.Any(path => path.Contains("RefinementCandidate") || path.Contains("/RefinementMotion.")), Is.False);
        }
    }
}
