using System.Collections;
using System.Linq;
using NUnit.Framework;
using PawArena.Core.Inventory;
using PawArena.Gameplay.Inventory;
using PawArena.Gameplay.Combat;
using PawArena.Gameplay.Characters.PhysicsFirst;
using UnityEditor;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace PawArena.Editor.PhysicsFirst.Tests
{
    public sealed class PlayableContactTests
    {
        [Test]
        public void AbilityRoster_MapsEverySkillToOneSharedAsset()
        {
            const string root = "Assets/_Project/ScriptableObjects/";
            var settings = AssetDatabase.LoadAssetAtPath<CatCombatSettings>(root + "Characters/CatCombat.asset");
            var catalog = AssetDatabase.LoadAssetAtPath<PawArena.Gameplay.Inventory.ItemCatalog>(
                root + "Inventory/CatSkins/CatSkinCatalog.asset");
            Assert.That(settings.AbilityInk, Is.Not.Null);
            Assert.That(settings.AbilityInk.shader.name, Is.EqualTo("PawArena/Combat/Ability Ink"));
            foreach (CatCombatAbility skill in System.Enum.GetValues(typeof(CatCombatAbility)))
            {
                var tuning = settings.Ability(skill);
                Assert.That(tuning, Is.Not.Null, skill.ToString());
                Assert.That(tuning.Ability, Is.EqualTo(skill));
                Assert.That(tuning.Presentation, Is.Not.Null);
                Assert.That(tuning.Effects.Sound, Is.Not.Null, skill.ToString());
                Assert.That(tuning.Effects.Sound.samples, Is.Positive, skill.ToString());
                Assert.That(tuning.Effects.Volume, Is.InRange(0f, 1f));
                Assert.That(AssetDatabase.GetAssetPath(tuning), Is.EqualTo(root + "Characters/Abilities/" + skill + ".asset"));
                Assert.That(catalog.TryGetDefinition(AbilityRoster.ItemId(skill), out var item), Is.True);
                Assert.That((item as PawArena.Gameplay.Inventory.AbilityDefinition)?.Tuning, Is.SameAs(tuning));
                Assert.That(AbilityRoster.Cycle(AbilityRoster.Cycle(skill, 1), -1), Is.EqualTo(skill));
            }
        }

        [Test]
        public void SocialItems_HavePlayableAssetsAndMatchingEquipmentSlots()
        {
            var catalog = AssetDatabase.LoadAssetAtPath<ItemCatalog>(
                "Assets/_Project/ScriptableObjects/Inventory/CatSkins/CatSkinCatalog.asset");
            var inventory = new InventoryService(catalog);
            var entries = catalog.Items.Where(x => x.Category is ItemCategory.Emote or ItemCategory.Effect);
            var styles = new System.Collections.Generic.List<EffectStyle>();
            var gestures = new System.Collections.Generic.List<CatGesture>();
            foreach (var entry in entries)
            {
                string id = entry.ItemId;
                Assert.That(catalog.TryGetDefinition(id, out var item), Is.True, id);
                Assert.That(item.Icon, Is.Not.Null, id);
                var media = item is EmoteDefinition gesture ? gesture.Media : (item as EffectDefinition)?.Media;
                Assert.That(media, Is.Not.Null, id);
                Assert.That(media.Preview, Is.Not.Null, id);
                Assert.That(media.Preview.width, Is.EqualTo(media.Preview.height), id);
                Assert.That(media.Preview.width % 6, Is.Zero, id);
                Assert.That(UnityEngine.Experimental.Rendering.GraphicsFormatUtility.HasAlphaChannel(
                    media.Preview.graphicsFormat), Is.True, id + " must show the rarity background");
                Assert.That(media.PreviewSeconds, Is.Positive, id);
                if (media.Sound != null)
                {
                    Assert.That(media.Sound.samples, Is.Positive, id);
                    Assert.That(media.Volume, Is.InRange(0f, 1f), id);
                }
                var slot = EquipmentSlotType.Emote;
                if (entry.Category == ItemCategory.Emote)
                {
                    Assert.That(item, Is.TypeOf<EmoteDefinition>(), id);
                    gestures.Add(((EmoteDefinition)item).Gesture);
                }
                else
                {
                    Assert.That(item, Is.TypeOf<EffectDefinition>(), id);
                    var effect = (EffectDefinition)item;
                    styles.Add(effect.Style);
                    slot = (EquipmentSlotType)((int)EquipmentSlotType.EffectWin + (int)effect.TriggerType);
                }
                Assert.That(inventory.CaptureSnapshot().OwnedItemIds, Does.Not.Contain(id));
                inventory.TryGrant(id);
                Assert.That(inventory.TryEquip(id, new EquipmentSlotId(slot)), Is.EqualTo(InventoryOperationResult.Success), id);
                Assert.That(inventory.CaptureSnapshot().OwnedItemIds, Does.Contain(id));
            }
            CollectionAssert.AreEquivalent(System.Enum.GetValues(typeof(EffectStyle)), styles);
            CollectionAssert.AreEquivalent(System.Enum.GetValues(typeof(CatGesture)), gestures);
        }

        [Test]
        public void EditorInventoryPreview_UnlocksEveryTabWithoutSavingPreviewItems()
        {
            var original = AssetDatabase.LoadAssetAtPath<ItemCatalog>(
                "Assets/_Project/ScriptableObjects/Inventory/CatSkins/CatSkinCatalog.asset");
            var catalog = Object.Instantiate(original);
            try
            {
                var settings = new SerializedObject(catalog);
                settings.FindProperty("_previewAllInEditor").boolValue = true;
                settings.ApplyModifiedPropertiesWithoutUndo();
                var inventory = new InventoryService(catalog);
                foreach (var item in catalog.Items.Where(i => i.UnlockType != UnlockType.Default))
                {
                    Assert.That(inventory.IsOwned(item.ItemId), Is.True, item.ItemId);
                    if (item.AllowedSlots.Count == 0) { continue; }
                    Assert.That(inventory.TryEquip(item.ItemId, item.AllowedSlots[0]),
                        Is.EqualTo(InventoryOperationResult.Success), item.ItemId);
                }
                var snapshot = inventory.CaptureSnapshot();
                Assert.That(snapshot.OwnedItemIds, Is.Empty);
                Assert.That(snapshot.Equipment, Is.Empty);
                settings.FindProperty("_previewAllInEditor").boolValue = false;
                settings.ApplyModifiedPropertiesWithoutUndo();
                var restored = new InventoryService(catalog, snapshot);
                Assert.That(restored.IsOwned("emote_salt_throw"), Is.False);
                Assert.That(restored.IsOwned("effect_gold_rain"), Is.False);
            }
            finally { Object.DestroyImmediate(catalog); }
        }

        [Test]
        public void CommonItems_AreStarterOrCoinOnlyInInventoryAndExcludedFromEggs()
        {
            var catalog = AssetDatabase.LoadAssetAtPath<ItemCatalog>(
                "Assets/_Project/ScriptableObjects/Inventory/CatSkins/CatSkinCatalog.asset");
            foreach (var item in catalog.Items.Where(x => x.Rarity == ItemRarity.Common && x.UnlockType != UnlockType.Default))
            {
                Assert.That(item.UnlockType, Is.EqualTo(UnlockType.Coins), item.ItemId);
                Assert.That(item.Price, Is.Positive, item.ItemId);
            }

            var eggs = AssetDatabase.LoadAssetAtPath<PawArena.Gameplay.Eggs.EggCatalog>(
                "Assets/_Project/Resources/EggCatalog.asset");
            foreach (var egg in eggs.Eggs)
            foreach (var tier in egg.Tiers)
            {
                Assert.That(tier.RarityPools.Sum(pool => pool.ChanceBasisPoints), Is.EqualTo(10000), egg.EggId);
                foreach (var pool in tier.RarityPools)
                {
                    Assert.That(pool.Rarity, Is.Not.EqualTo(ItemRarity.Common), egg.EggId);
                    foreach (var id in pool.ItemIds)
                    {
                        Assert.That(catalog.TryGet(id, out var item), Is.True, id);
                        Assert.That(item.Rarity, Is.EqualTo(pool.Rarity), id);
                        Assert.That(item.Category, Is.EqualTo(egg.RewardCategory), id);
                    }
                }
            }
        }

        [Test]
        public void SocialItems_CoinPricesAndEggRewardsMatchInventory()
        {
            var catalog = AssetDatabase.LoadAssetAtPath<ItemCatalog>(
                "Assets/_Project/ScriptableObjects/Inventory/CatSkins/CatSkinCatalog.asset");
            var eggs = AssetDatabase.LoadAssetAtPath<PawArena.Gameplay.Eggs.EggCatalog>(
                "Assets/_Project/Resources/EggCatalog.asset");
            Assert.That(eggs.TryGet("emote-egg", out var egg), Is.True);
            var pools = egg.Tiers.Single().RarityPools;
            Assert.That(pools.Sum(pool => pool.ChanceBasisPoints), Is.EqualTo(10000));
            var social = catalog.Items.Where(item => item.Category is ItemCategory.Emote or ItemCategory.Effect);
            foreach (var item in social)
            {
                if (item.UnlockType == UnlockType.Coins)
                {
                    Assert.That(item.Price, Is.Positive, item.ItemId);
                }
                else if (item.UnlockType == UnlockType.Egg)
                {
                    Assert.That(pools.Any(pool => pool.Rarity == item.Rarity && pool.ChanceBasisPoints > 0 &&
                        pool.ItemIds.Contains(item.ItemId)), Is.True, item.ItemId);
                }
            }
        }

        [Test]
        public void EmoteMotion_SamplesEveryPoseAndStaysWithinTheAuthoredLimits()
        {
            var catalog = AssetDatabase.LoadAssetAtPath<ItemCatalog>(
                "Assets/_Project/ScriptableObjects/Inventory/CatSkins/CatSkinCatalog.asset");
            foreach (var entry in catalog.Items.Where(x => x.Category == ItemCategory.Emote))
            {
                Assert.That(catalog.TryGetDefinition(entry.ItemId, out var item), Is.True);
                var emote = (EmoteDefinition)item;
                var poses = emote.Poses;
                Assert.That(poses.Length, Is.GreaterThanOrEqualTo(3), entry.ItemId);
                Assert.That(poses[0].Time, Is.Zero);
                Assert.That(poses[^1].Time, Is.EqualTo(1f));
                Assert.That(emote.Sample(-.1f).Left, Is.EqualTo(poses[0].Left));
                Assert.That(emote.Sample(1.1f).Right, Is.EqualTo(poses[^1].Right));
                for (int i = 1; i < poses.Length; i++)
                {
                    var a = poses[i - 1];
                    var b = poses[i];
                    Assert.That(b.Time, Is.GreaterThan(a.Time), entry.ItemId);
                    var end = emote.Sample(b.Time);
                    Assert.That(Vector3.Distance(end.Left, b.Left) + Vector3.Distance(end.Right, b.Right),
                        Is.LessThan(.001f), entry.ItemId);
                    for (int j = 1; j < 10; j++)
                    {
                        var sample = emote.Sample(Mathf.Lerp(a.Time, b.Time, j * .1f));
                        CheckBetween(a.Left, b.Left, sample.Left);
                        CheckBetween(a.Right, b.Right, sample.Right);
                        CheckBetween(a.Chest, b.Chest, sample.Chest);
                        CheckBetween(a.Head, b.Head, sample.Head);
                        CheckBetween(a.Knees, b.Knees, sample.Knees);
                    }
                }
            }

            static void CheckBetween(Vector3 a, Vector3 b, Vector3 value)
            {
                for (int axis = 0; axis < 3; axis++)
                {
                    Assert.That(value[axis], Is.InRange(Mathf.Min(a[axis], b[axis]) - .001f,
                        Mathf.Max(a[axis], b[axis]) + .001f));
                }
            }
        }

        [UnityTest]
        public IEnumerator PairedGrip_ClearsBoxingRopes_AndReleasesWithoutSupport()
        {
            yield return new EnterPlayMode();
            var scene = SceneManager.CreateScene("Climb checks", new CreateSceneParameters(LocalPhysicsMode.Physics3D));
            var physics = scene.GetPhysicsScene();
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/_Project/Prefabs/Player/PF_Player.prefab");
            for (int trial = 0; trial < 3; trial++)
            {
                var surface = trial == 0 ? Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>(
                    "Assets/_Project/Prefabs/Maps/BoxingRing/PF_Arena_BoxingRing.prefab")) :
                    GameObject.CreatePrimitive(PrimitiveType.Cube);
                SceneManager.MoveGameObjectToScene(surface, scene);
                surface.AddComponent<PlayablePhysicsSettings>();
                float dt = Time.fixedDeltaTime;
                if (trial != 0)
                {
                    surface.transform.position = new Vector3(0, -1.62f, 3.5f);
                    surface.transform.localScale = new Vector3(9, 6, 7);
                }
                var start = new Vector3(0, .08f, trial == 0 ? -6.94f : -.49f);
                var obj = Object.Instantiate(prefab, start, Quaternion.identity);
                SceneManager.MoveGameObjectToScene(obj, scene);
                var rig = obj.GetComponent<PlayableActor>();
                var actor = obj.GetComponent<CatCombatant>();
                var combat = obj.GetComponent<CatPlayerCombat>();
                rig.Initialize();
                actor.Motor.Warp(start, Quaternion.identity);
                Physics.SyncTransforms();
                bool held = false;
                for (int tick = 0; tick * dt < 3; tick++)
                {
                    combat.SetGrabHeld(trial != 2 || tick * dt < .55f);
                    combat.Step(dt);
                    if (trial == 1) rig.Simulation.SetGrabIntent(1, false);
                    actor.Step(dt);
                    actor.Motor.SubmitFacing(Vector3.forward);
                    actor.Motor.Submit(Vector3.zero, trial == 0 && tick == Mathf.RoundToInt(.8f / dt));
                    actor.Motor.Step(dt);
                    rig.Simulation.StepIsolatedTest();
                    physics.Simulate(dt);
                    held |= rig.HasSurfaceGrip;
                    if (actor.Body.position.y < -2) break;
                }
                Assert.That(rig.Simulation.PhysicsFaulted, Is.False);
                Assert.That(held, Is.EqualTo(trial != 1));
                Assert.That(rig.HasSurfaceGrip, Is.False);
                if (trial == 0)
                {
                    Assert.That(actor.Body.position.z, Is.GreaterThan(-6));
                    Assert.That(actor.Body.position.y, Is.EqualTo(1.15f).Within(.18f));
                }
                else Assert.That(actor.Body.position.y, Is.LessThan(-2));
                Object.DestroyImmediate(obj);
                Object.DestroyImmediate(surface);
            }
            yield return new ExitPlayMode();
        }

        // Collision callbacks require Play Mode. Step a local scene so no controller,
        // camera or default-world physics can move the actors between assertions.
        [UnityTest] public IEnumerator Playable_MovementAndContactCombat()
        {
            yield return new EnterPlayMode();
            var scene = SceneManager.CreateScene("PlayableChecks", new CreateSceneParameters(LocalPhysicsMode.Physics3D));
            var floor = GameObject.CreatePrimitive(PrimitiveType.Cube);
            SceneManager.MoveGameObjectToScene(floor, scene);
            floor.transform.position = Vector3.down * .1f;
            floor.transform.localScale = new Vector3(60, .2f, 60);
            var a = Spawn("Assets/_Project/Prefabs/Player/PF_Player.prefab");
            var b = Spawn("Assets/_Project/Prefabs/Bots/PF_Bot.prefab");
            var rig = a.GetComponent<PlayableActor>();
            var other = b.GetComponent<PlayableActor>();
            var combat = a.GetComponent<CatPlayerCombat>();
            var effects = a.GetComponent<CatCombatEffects>();
            // Match Main's scene-local physics rate, including recovery and joint drives.
            floor.AddComponent<PlayablePhysicsSettings>();
            var dt = Time.fixedDeltaTime;
            ResetPair(10);
            var generation = rig.Simulation.Generation;
            a.Motor.SubmitFacing(Vector3.forward);
            foreach (var direction in new[] { Vector3.forward, Vector3.right, Vector3.back, Vector3.left })
            {
                a.Motor.Submit(direction, false);
                Tick(1);
                Assert.That(Vector3.Dot(a.Body.linearVelocity, direction), Is.GreaterThan(a.Motor.RunSpeed * .65f));
                Assert.That(Vector3.Dot(a.Body.rotation * Vector3.forward, Vector3.forward), Is.GreaterThan(.85f));
            }
            a.Motor.Submit(Vector3.forward, true);
            Tick(.3f);
            a.Motor.Submit(Vector3.forward, true);
            Tick(1.1f);
            Assert.That(rig.Simulation.Motion.AcceptedJumps, Is.EqualTo(1));
            Assert.That(a.Motor.Grounded, Is.True);
            Assert.That(rig.Simulation.Generation, Is.EqualTo(generation));
            // A player waits on the floor for a fresh Jump edge. The same edge
            // must never launch a second, airborne jump once the feet touch down.
            ResetPair(10);
            foreach (var side in new[] { Vector3.right, Vector3.left, Vector3.forward, Vector3.back })
            {
                rig.Simulation.ResetPhysicalState(Vector3.up * 1.24f, Quaternion.AngleAxis(90, side));
                var fallGeneration = rig.Simulation.Generation;
                Tick(3);
                Assert.That(rig.Simulation.Motion.State, Is.EqualTo(ProceduralMotion.MotionState.Falling));
                a.Motor.Submit(Vector3.zero, true);
                Tick(3);
                Assert.That(rig.Simulation.Motion.HasFallen, Is.False);
                Assert.That(rig.Simulation.Motion.AcceptedJumps, Is.Zero);
                Assert.That(a.Motor.Grounded, Is.True);
                Assert.That(rig.Simulation.Generation, Is.EqualTo(fallGeneration));
            }
            // Run at full speed before each reversal. Exercise fast alternations,
            // airborne steering and a boosted sprint without resetting the rig.
            ResetPair(20);
            var runSpeed = a.Motor.RunSpeed;
            Assert.That(runSpeed, Is.EqualTo(3.5f).Within(.001f));
            generation = rig.Simulation.Generation;
            a.Motor.SubmitFacing(Vector3.forward);
            foreach (var direction in new[] { Vector3.forward, Vector3.back, Vector3.right, Vector3.left })
            {
                a.Motor.Submit(direction, false);
                Tick(.4f);
                Assert.That(Vector3.Dot(a.Body.linearVelocity, direction), Is.GreaterThan(runSpeed * .85f));
                Tick(.6f);
                Assert.That(Vector3.Dot(a.Body.linearVelocity, direction), Is.GreaterThan(runSpeed * .9f));
            }
            a.Motor.Submit(Vector3.zero, false);
            Tick(.3f);
            Assert.That(a.Motor.PlanarSpeed, Is.LessThan(.5f));
            var sequence = new[] { Vector3.forward, Vector3.back, Vector3.left, Vector3.right };
            for (var j = 0; j < 32; j++)
            {
                if (j == 20) { a.ApplyBuff(CatCombatAbility.Catnip, 2); }
                a.Motor.Submit(sequence[j % 4], j % 3 == 1);
                Tick(.32f);
                Assert.That(rig.Simulation.Motion.HasFallen, Is.False);
            }
            a.Motor.Submit(Vector3.zero, false);
            Tick(1);
            Assert.That(a.Motor.Grounded, Is.True);
            Assert.That(rig.Simulation.Motion.AcceptedJumps, Is.GreaterThan(5));
            Assert.That(rig.Simulation.Generation, Is.EqualTo(generation));
            // At a sprint, the punch must still
            // extend in front of the torso while the character keeps moving.
            ResetPair(20);
            a.Motor.SubmitFacing(Vector3.forward);
            a.Motor.Submit(Vector3.forward, false);
            Tick(.8f);
            Assert.That(a.Motor.PlanarSpeed, Is.GreaterThan(runSpeed * .85f));
            combat.RequestAttack();
            Tick(.28f);
            var torso = rig.Simulation.GetPhysicalBodyPose(1);
            Assert.That(rig.Simulation.Arm(0).State, Is.EqualTo(ArmActionState.Phase.PunchStrike));
            Assert.That(Vector3.Dot(rig.Simulation.HandTarget(0) - torso.position, torso.rotation * Vector3.forward),
                Is.GreaterThan(.35f));
            var anchorHeight = rig.CameraFollowPosition.y;
            for (var i = 0; i < 24; i++)
            {
                Tick(2 * dt);
                Assert.That(Mathf.Abs(rig.CameraFollowPosition.y - anchorHeight), Is.LessThan(.025f),
                    "A free arm swing on flat ground must not lift the camera.");
            }
            a.Motor.Submit(Vector3.back, true);
            Tick(1.2f);
            Assert.That(rig.Simulation.Motion.HasFallen, Is.False);
            ResetPair(20);
            Assert.That(combat.RequestPunch(1), Is.True);
            Assert.That(combat.RequestPunch(0), Is.False);
            Tick(dt);
            Assert.That(rig.Simulation.Arm(1).State, Is.EqualTo(ArmActionState.Phase.PunchWindup));
            Tick(.13f);
            Assert.That(combat.RequestPunch(1), Is.False);
            Assert.That(combat.RequestPunch(0), Is.False);
            Assert.That(rig.Simulation.Arm(1).State, Is.EqualTo(ArmActionState.Phase.PunchLoading));
            a.SetPhase(CatCombatPhase.HitStun, .2f);
            Tick(dt);
            Assert.That(rig.Simulation.Arm(0).Punching || rig.Simulation.Arm(1).Punching, Is.False);
            ResetPair(20);
            var startCenter = rig.Simulation.Motion.CenterOfMass;
            combat.RequestAttack(repeatWhileHeld: true);
            var shortest = int.MaxValue;
            var longest = 0;
            var high = -1f;
            var low = 1f;
            var leftStart = rig.Simulation.Arm(0).StrikeId;
            var rightStart = rig.Simulation.Arm(1).StrikeId;
            Tick(dt);
            for (var strike = 0; strike < 6; strike++)
            {
                var side = strike % 2;
                var upper = side == 0 ? 3 : 9;
                var arm = rig.Simulation.Arm(side);
                var otherArm = rig.Simulation.Arm(1 - side);
                float Depth(int bone) => rig.Simulation.GetPhysicalBodyPose(bone).position.z -
                    rig.Simulation.GetPhysicalBodyPose(0).position.z;
                Assert.That(arm.State, Is.EqualTo(ArmActionState.Phase.PunchWindup));
                if (strike > 0) { Assert.That(otherArm.State, Is.EqualTo(ArmActionState.Phase.PunchRecovery)); }
                if (strike == 5) { combat.SetAttackHeld(false); }
                var rearShoulder = Depth(upper);
                var startWrist = Depth(upper + 2);
                var rearWrist = startWrist;
                var ticks = 1;
                while (arm.State != ArmActionState.Phase.PunchStrike && ticks * dt < .27f)
                {
                    Tick(dt);
                    ticks++;
                    rearShoulder = Mathf.Min(rearShoulder, Depth(upper));
                    rearWrist = Mathf.Min(rearWrist, Depth(upper + 2));
                }
                Assert.That(startWrist - rearWrist, Is.GreaterThan(.025f), $"Drawback on punch {strike + 1}");
                Assert.That(arm.State, Is.EqualTo(ArmActionState.Phase.PunchStrike));
                Assert.That(otherArm.HitWindow, Is.False);
                var slip = Vector3.ProjectOnPlane(rig.Simulation.Motion.CenterOfMass - startCenter, Vector3.up);
                Assert.That(slip.magnitude, Is.LessThan(.07f), "Punching in place must not walk the actor away.");
                var peakHeight = -1f;
                var furthest = 0f;
                var inwardAtReach = 0f;
                var centerGap = 0f;
                var straightTicks = 0;
                var reachTicks = 0;
                var longestReach = 0;
                var inwardSign = side == 0 ? 1f : -1f;
                var frontShoulder = rearShoulder;
                var minBend = 180f;
                var loadedBend = ElbowBend(side);
                while (arm.Punching && otherArm.State != ArmActionState.Phase.PunchWindup && ticks * dt < .72f)
                {
                    Tick(dt);
                    ticks++;
                    Assert.That(arm.HitWindow && otherArm.HitWindow, Is.False);
                    var bend = ElbowBend(side);
                    // Count sustained reach beyond the damage window, in the pelvis frame.
                    reachTicks = bend < 5f && Depth(upper + 2) > .94f ? reachTicks + 1 : 0;
                    longestReach = Mathf.Max(longestReach, reachTicks);
                    if (!arm.HitWindow) { continue; }
                    // ResetPair faces +Z. Test the physical wrist independently of chest rotation.
                    var offset = rig.Simulation.GetPhysicalBodyPose(upper + 2).position -
                        rig.Simulation.GetPhysicalBodyPose(upper).position;
                    frontShoulder = Mathf.Max(frontShoulder, Depth(upper));
                    if (offset.z > furthest)
                    {
                        furthest = offset.z;
                        inwardAtReach = offset.x * inwardSign;
                        centerGap = (rig.Simulation.GetPhysicalBodyPose(0).position.x -
                            rig.Simulation.GetPhysicalBodyPose(upper + 2).position.x) * inwardSign;
                    }
                    peakHeight = Mathf.Max(peakHeight, offset.y);
                    if (bend < 8) { straightTicks++; }
                    minBend = Mathf.Min(minBend, bend);
                }
                high = Mathf.Max(high, peakHeight);
                low = Mathf.Min(low, peakHeight);
                if (strike < 5)
                {
                    shortest = Mathf.Min(shortest, ticks);
                    longest = Mathf.Max(longest, ticks);
                }
                Assert.That(frontShoulder - rearShoulder, Is.GreaterThan(.08f), "The shoulder must travel with the punch.");
                Assert.That(frontShoulder, Is.GreaterThan(.24f), "The striking shoulder must reach forward of the pelvis.");
                Assert.That(furthest, Is.GreaterThan(.72f), "The fist must reach forward on a free punch.");
                Assert.That(inwardAtReach, Is.GreaterThan(.15f), "Both wrists must converge towards the center.");
                Assert.That(centerGap, Is.InRange(0f, .17f), "The wrist must stay on its own side at full reach.");
                Assert.That(straightTicks * dt, Is.GreaterThanOrEqualTo(.024f), "Hold extension through contact.");
                Assert.That(longestReach * dt, Is.GreaterThanOrEqualTo(.09f), "The arm must stay extended after impact.");
                Assert.That(minBend, Is.LessThan(3.5f), "The elbow must reach near-full extension during the hit window.");
                Assert.That(loadedBend - minBend, Is.GreaterThan(50f), "The elbow must fold before extension.");
            }
            Assert.That(rig.PunchActive, Is.False);
            Assert.That(rig.Simulation.Arm(0).StrikeId - leftStart, Is.EqualTo(3));
            Assert.That(rig.Simulation.Arm(1).StrikeId - rightStart, Is.EqualTo(3));
            Assert.That((longest - shortest) * dt, Is.GreaterThan(.03f));
            Assert.That(high - low, Is.GreaterThan(.12f), "Consecutive punches should reach different heights.");
            Tick(.92f);
            combat.RequestAttack();
            Tick(.22f);
            Assert.That(rig.Simulation.Arm(0).State, Is.EqualTo(ArmActionState.Phase.PunchStrike));
            combat.RequestAttack();
            Tick(.45f);
            Assert.That(rig.Simulation.Arm(1).State, Is.EqualTo(ArmActionState.Phase.PunchStrike));
            Assert.That(rig.Simulation.Arm(0).Punching, Is.False);
            ResetPair(1.4f);
            combat.RequestAttack();
            Tick(1.2f);
            Assert.That(b.Health, Is.EqualTo(b.Settings.MaxHealth));
            ResetPair(.6f);
            var beforePunch = b.Body.position;
            combat.RequestAttack();
            Tick(1.2f);
            Assert.That(b.Health, Is.EqualTo(b.Settings.MaxHealth - a.Settings.PunchDamage));
            Assert.That(b.Body.position.z - beforePunch.z, Is.InRange(.35f, 1.4f),
                "A close hit should make space without launching the target across the arena.");
            Assert.That(rig.Simulation.Motion.HasFallen, Is.False);
            ResetPair(.85f);
            combat.RequestAttack();
            Tick(.12f);
            Assert.That(b.Health, Is.EqualTo(b.Settings.MaxHealth));
            Tick(1.1f);
            Assert.That(b.Health, Is.EqualTo(b.Settings.MaxHealth - a.Settings.PunchDamage));
            ResetPair(4);
            combat.SetGrabHeld(true);
            Tick(.65f);
            Vector3 Bone(int index) => rig.Simulation.GetPhysicalBodyPose(index).position;
            var openWidth = Vector3.Distance(Bone(5), Bone(11));
            Assert.That(openWidth, Is.GreaterThan(Vector3.Distance(Bone(3), Bone(9)) + .2f));
            Assert.That(rig.Simulation.ActiveGripCount, Is.Zero);
            combat.SetLiftHeld(true);
            Tick(.6f);
            Assert.That(Bone(5).y - Bone(3).y, Is.GreaterThan(.52f));
            Assert.That(Bone(11).y - Bone(9).y, Is.GreaterThan(.52f));
            Assert.That(ElbowBend(0), Is.LessThan(20));
            Assert.That(ElbowBend(1), Is.LessThan(20));
            Assert.That(rig.Lifting, Is.False, "Raising empty hands must not start a carry.");
            combat.SetLiftHeld(false);
            Tick(.55f);
            Assert.That(Bone(5).y - Bone(3).y, Is.LessThan(.1f));
            combat.SetGrabHeld(false);
            // A single touching paw cannot take ownership or pull the opponent.
            ResetPair(.85f);
            var leftPaw = rig.Simulation.GetComponentsInChildren<Rigidbody>().Single(body => body.name == "LeftHand");
            var pawCollider = leftPaw.GetComponentInChildren<Collider>();
            pawCollider.enabled = false;
            combat.SetGrabHeld(true);
            Tick(.55f);
            Assert.That(rig.Simulation.ActiveGripCount, Is.Zero);
            Assert.That(a.Held, Is.Null);
            Assert.That(b.Holder, Is.Null);
            Assert.That(a.Phase, Is.EqualTo(CatCombatPhase.Grab));
            pawCollider.enabled = true;
            combat.SetGrabHeld(false);
            Tick(.25f);
            ResetPair(.85f);
            combat.SetGrabHeld(true);
            Tick(.5f);
            Assert.That(rig.Simulation.ActiveGripCount, Is.EqualTo(2));
            var link = leftPaw.GetComponents<ConfigurableJoint>().Single(joint =>
                joint.connectedBody != null && joint.connectedBody.name == "UpperTorso");
            Assert.That(link.connectedBody.GetComponentInParent<CharacterSimulation>(), Is.EqualTo(other.Simulation));
            link.connectedBody = null;
            Tick(dt);
            Assert.That(rig.Simulation.ActiveGripCount, Is.Zero);
            Assert.That(a.Held, Is.Null);
            Assert.That(b.Holder, Is.Null);
            combat.SetGrabHeld(false);
            Tick(.25f);
            ResetPair(.82f, .32f);
            combat.SetGrabHeld(true);
            Tick(.65f);
            Assert.That(a.Held, Is.EqualTo(b), "Both hands must reach an offset opponent.");
            Assert.That(rig.Simulation.ActiveGripCount, Is.EqualTo(2));
            combat.SetGrabHeld(false);
            Tick(.25f);
            // Lateral drag loads one hand first. Walking backwards after lift loads
            // both hands continuously. Check the original grip, not a later re-grab.
            foreach (var lifting in new[] { false, true })
            foreach (var direction in new[] { Vector3.left, Vector3.right, Vector3.back, Vector3.forward })
            {
                ResetPair(.85f);
                combat.SetGrabHeld(true);
                Tick(.5f);
                if (lifting)
                {
                    combat.RequestLift();
                    Tick(.75f);
                }
                var dragOrigin = a.Body.position;
                a.Motor.SubmitFacing(Vector3.forward);
                a.Motor.Submit(direction, false);
                for (var step = 0; step < Mathf.CeilToInt(2f / dt); step++)
                {
                    Tick(dt);
                    Assert.That(a.Held, Is.EqualTo(b), $"Lost grip while moving {direction} at step {step}");
                    Assert.That(rig.Simulation.ActiveGripCount, Is.EqualTo(2));
                    Assert.That(rig.Simulation.Motion.HasFallen, Is.False);
                }
                Assert.That(Vector3.Dot(a.Body.position - dragOrigin, direction), Is.GreaterThan(4.2f),
                    "The carrier should retain most of its running speed.");
                if (lifting) { Assert.That(a.Phase, Is.EqualTo(CatCombatPhase.Carrying)); }
                a.Motor.Submit(Vector3.zero, false);
                combat.SetGrabHeld(false);
                Tick(.1f);
                Assert.That(rig.Simulation.ActiveGripCount, Is.Zero);
                Assert.That(b.Holder, Is.Null);
            }
            // Keep both original anchors through a camera reversal while strafing.
            ResetPair(.85f);
            combat.SetGrabHeld(true);
            Tick(.5f);
            a.Motor.SubmitFacing(Vector3.back);
            a.Motor.Submit(Vector3.right, false);
            for (var step = 0; step < Mathf.CeilToInt(2.7f / dt); step++)
            {
                Tick(dt);
                Assert.That(a.Held, Is.EqualTo(b), $"Lost grip during a camera reversal at step {step}");
            }
            a.Motor.Submit(Vector3.zero, false);
            combat.SetGrabHeld(false);
            Tick(.1f);
            // Passive targets stay held until a real release. Separate input edges,
            // not the duration of a key press, advance the escape.
            ResetPair(.85f);
            combat.SetGrabHeld(true);
            Tick(4);
            Assert.That(a.Held, Is.EqualTo(b));
            Assert.That(b.CanMove, Is.False);
            var defender = b.GetComponent<CatPlayerCombat>();
            defender.Struggle(Vector2Int.left);
            defender.Struggle(Vector2Int.right);
            Tick(.15f);
            defender.Struggle(Vector2Int.left);
            Assert.That(b.StruggleCount, Is.EqualTo(1));
            Tick(b.Settings.StruggleResetSeconds + .05f);
            Assert.That(b.StruggleCount, Is.Zero);
            combat.SetLiftHeld(true);
            Tick(.75f);
            Assert.That(a.Phase, Is.EqualTo(CatCombatPhase.Carrying));
            for (var press = 0; press < b.Settings.StrugglePresses; press++)
            {
                Assert.That(b.Holder, Is.EqualTo(a));
                defender.Struggle(press % 2 == 0 ? Vector2Int.left : Vector2Int.right);
                Tick(.16f);
            }
            Assert.That(a.Held, Is.Null);
            Assert.That(b.Holder, Is.Null);
            Assert.That(b.CanMove, Is.True);
            Assert.That(b.StruggleCount, Is.Zero);
            Assert.That(rig.Simulation.ActiveGripCount, Is.Zero);
            Assert.That(a.CanGrip(b), Is.False, "Held RMB must not immediately recapture the escaping actor.");
            Assert.That(b.Health, Is.EqualTo(b.Settings.MaxHealth));
            combat.SetGrabHeld(false);
            combat.SetLiftHeld(false);
            Tick(1);
            ResetPair(.85f);
            combat.SetGrabHeld(true);
            Tick(.5f);
            for (var press = 0; press < b.Settings.StrugglePresses; press++)
            {
                defender.Struggle(press % 2 == 0 ? Vector2Int.up : Vector2Int.down);
                Tick(.15f);
            }
            Assert.That(a.Held, Is.Null);
            Assert.That(b.Holder, Is.Null);
            combat.SetGrabHeld(false);
            Tick(.1f);
            // Repeated jumps while dragging and carrying must keep both original
            // anchors close, including the frame of landing and rapid reversals.
            foreach (var lifted in new[] { false, true })
            {
                ResetPair(.85f);
                combat.SetGrabHeld(true);
                Tick(.5f);
                if (lifted)
                {
                    combat.RequestLift();
                    Tick(.75f);
                    Assert.That(a.Phase, Is.EqualTo(CatCombatPhase.Carrying));
                }
                var motion = rig.Simulation.Motion;
                var jumpsBefore = motion.AcceptedJumps;
                var maxGap = 0f;
                var airborneSteps = 0;
                a.Motor.SubmitFacing(Vector3.forward);
                for (var step = 0; step < Mathf.CeilToInt(1.8f / dt); step++)
                {
                    var lateral = step % 84 < 42 ? Vector3.left : Vector3.right;
                    a.Motor.Submit(lifted ? Vector3.back : lateral, step % 14 == 0);
                    Tick(dt);
                    Assert.That(a.Held, Is.EqualTo(b));
                    Assert.That(rig.Simulation.ActiveGripCount, Is.EqualTo(2));
                    Assert.That(motion.HasFallen, Is.False);
                    if (!motion.Grounded) { airborneSteps++; }
                    maxGap = Mathf.Max(maxGap, Mathf.Max(rig.Simulation.GripSeparation(0), rig.Simulation.GripSeparation(1)));
                }
                Assert.That(motion.AcceptedJumps - jumpsBefore, Is.GreaterThanOrEqualTo(3));
                Assert.That(airborneSteps, Is.GreaterThan(10));
                Assert.That(maxGap, Is.LessThan(.025f), "Keep both hands within 25 mm of their contact points.");
                if (lifted) { Assert.That(a.Phase, Is.EqualTo(CatCombatPhase.Carrying)); }
                combat.SetGrabHeld(false);
                a.Motor.Submit(Vector3.zero, false);
                Tick(.1f);
                Assert.That(rig.Simulation.ActiveGripCount, Is.Zero);
                Assert.That(b.Holder, Is.Null);
            }
            ResetPair(.85f);
            combat.SetGrabHeld(true);
            Tick(.4f);
            Assert.That(rig.Simulation.ActiveGripCount, Is.EqualTo(2));
            Assert.That(a.Held, Is.EqualTo(b));
            Assert.That(b.Motor.Suspended, Is.False);
            Assert.That(Vector3.Distance(Bone(5), Bone(11)), Is.InRange(.2f, openWidth - .16f));
            var heldHeight = b.Body.position.y;
            combat.RequestLift();
            Tick(.75f);
            Assert.That(a.Phase, Is.EqualTo(CatCombatPhase.Carrying));
            Assert.That(b.Body.position.y, Is.GreaterThan(heldHeight + .55f));
            for (var side = 0; side < 2; side++)
            {
                var shoulder = side == 0 ? 3 : 9;
                Assert.That(Bone(shoulder + 2).y - Bone(shoulder).y, Is.GreaterThan(.35f));
                Assert.That(ElbowBend(side), Is.LessThan(20));
                Assert.That(rig.Simulation.GripSeparation(side), Is.LessThan(.025f));
            }
            combat.RequestAttack();
            Tick(.25f);
            combat.SetGrabHeld(false);
            Assert.That(rig.Simulation.ActiveGripCount, Is.Zero);
            Assert.That(b.Holder, Is.Null);
            Assert.That(b.Body.linearVelocity.z, Is.GreaterThan(2));
            Assert.That(b.Health, Is.EqualTo(b.Settings.MaxHealth), "Release alone cannot damage the target.");
            Tick(1);
            Assert.That(b.Health, Is.EqualTo(b.Settings.MaxHealth - a.Settings.PunchDamage));
            ResetPair(.85f);
            combat.SetLiftHeld(true);
            Tick(.5f);
            Assert.That(rig.Simulation.ActiveGripCount, Is.Zero, "Shift alone must never attach a joint.");
            combat.SetGrabHeld(true);
            Tick(1.1f);
            Assert.That(rig.Simulation.ActiveGripCount, Is.EqualTo(2));
            Assert.That(a.Phase, Is.EqualTo(CatCombatPhase.Carrying));
            b.Respawn();
            Assert.That(a.Held, Is.Null);
            Assert.That(rig.Simulation.ActiveGripCount, Is.Zero);
            ResetPair(.85f);
            combat.SetGrabHeld(true);
            combat.SetLiftHeld(true);
            Tick(1.35f);
            Assert.That(a.Held, Is.EqualTo(b));
            defender.SetAbilitiesEnabled(true);
            defender.TryRequestAbility(CatCombatAbility.Hiss);
            defender.Step(dt);
            defender.Step(.12f);
            Assert.That(a.Held, Is.EqualTo(b));
            defender.Step(.1f);
            Assert.That(rig.ActiveGripCount, Is.Zero);
            Assert.That(b.Holder, Is.Null);
            defender.Step(.3f);
            Tick(.25f);
            Assert.That(b.Holder, Is.Null, "Hiss must prevent immediate re-grab.");
            ResetPair(1.7f);
            combat.SetAbilitiesEnabled(true);
            Assert.That(combat.TryRequestAbility(CatCombatAbility.NineLives), Is.False);
            Assert.That(combat.TryRequestAbility(CatCombatAbility.Hiss), Is.True);
            Tick(.05f);
            Assert.That(combat.SelectedCooldown, Is.Zero, "No holder, no cooldown.");
            Assert.That(combat.TryRequestAbility(CatCombatAbility.Dash), Is.True);
            Tick(.4f);
            Assert.That(b.Health, Is.EqualTo(b.Settings.MaxHealth), "Dash is movement only.");
            Assert.That(combat.TryRequestAbility(CatCombatAbility.Dash), Is.False);
            ResetPair(12);
            a.Motor.SubmitFacing(Vector3.forward);
            a.Motor.Submit(Vector3.right, false);
            var origin = a.Body.position;
            combat.TryRequestAbility(CatCombatAbility.Dash);
            Tick(.5f);
            Assert.That(a.Body.position.x - origin.x, Is.InRange(1.35f, 2.2f));
            Assert.That(Vector3.Dot(a.Body.rotation * Vector3.forward, Vector3.forward), Is.GreaterThan(.8f));
            ResetPair(12);
            combat.TryRequestAbility(CatCombatAbility.Anchor);
            Tick(.45f);
            Assert.That(a.KnockbackMultiplier, Is.EqualTo(.35f));
            Assert.That(a.MovementMultiplier, Is.EqualTo(.55f));
            a.Motor.Submit(Vector3.zero, true);
            Tick(.28f);
            Assert.That(a.Anchored, Is.False);
            ResetPair(12);
            combat.TryRequestAbility(CatCombatAbility.Catnip);
            Tick(.4f);
            Assert.That(a.Motor.SpeedMultiplier, Is.EqualTo(1.2f).Within(.01f));
            Tick(2.8f);
            Assert.That(a.Motor.SpeedMultiplier, Is.EqualTo(1));
            ResetPair(1.8f);
            combat.TryRequestAbility(CatCombatAbility.Pounce);
            Tick(2);
            Assert.That(b.Health, Is.EqualTo(b.Settings.MaxHealth - 12));
            ResetPair(2);
            var wall = GameObject.CreatePrimitive(PrimitiveType.Cube);
            SceneManager.MoveGameObjectToScene(wall, scene);
            wall.transform.position = new Vector3(0, 1, 1);
            wall.transform.localScale = new Vector3(3, 2, .08f);
            Physics.SyncTransforms();
            FireProjectile();
            Assert.That(b.Health, Is.EqualTo(b.Settings.MaxHealth));
            Assert.That(combat.TryRequestAbility(CatCombatAbility.Stomp), Is.True);
            Tick(.9f);
            Assert.That(b.Health, Is.EqualTo(b.Settings.MaxHealth), "Solid cover must block the shockwave.");
            wall.SetActive(false);
            FireProjectile();
            Assert.That(b.Health, Is.EqualTo(b.Settings.MaxHealth - 17));
            ResetPair(2);
            combat.TryRequestAbility(CatCombatAbility.Stomp);
            Tick(1);
            Assert.That(b.Health, Is.InRange(b.Settings.MaxHealth - 8, b.Settings.MaxHealth - .01f));
            ResetPair(3.5f);
            combat.TryRequestAbility(CatCombatAbility.SharkAttack);
            Tick(1.5f);
            Assert.That(b.Health, Is.EqualTo(b.Settings.MaxHealth - a.Settings.SharkAttack.Damage));

            ResetPair(2.4f);
            combat.TryRequestAbility(CatCombatAbility.WindShurikens);
            Tick(1.5f);
            Assert.That(b.Health, Is.InRange(b.Settings.MaxHealth - 2 * a.Settings.WindShurikens.Damage,
                b.Settings.MaxHealth - a.Settings.WindShurikens.Damage));

            ResetPair(4);
            combat.TryRequestAbility(CatCombatAbility.Hairball);
            Tick(1.5f);
            Assert.That(b.MovementMultiplier, Is.EqualTo(a.Settings.Hairball.SpeedScale));
            Tick(4.5f);
            Assert.That(b.MovementMultiplier, Is.EqualTo(1));

            ResetPair(12);
            combat.TryRequestAbility(CatCombatAbility.FluffUp);
            Tick(1);
            Assert.That(a.FluffReady, Is.True);
            combat.RequestAttack();
            Tick(.5f);
            Assert.That(a.FluffReady, Is.False, "A miss spends the boost.");

            ResetPair(12);
            Assert.That(a.ReceiveHit(b, a.Health, Vector3.zero), Is.True);
            Tick(.55f);
            Assert.That(combat.TryRequestAbility(CatCombatAbility.NineLives), Is.True);
            Tick(.1f);
            Assert.That(a.Health, Is.EqualTo(a.Settings.NineLives.Health));
            Assert.That(a.ReceiveHit(b, 5, Vector3.zero), Is.False);
            Tick(2);
            Assert.That(rig.Fallen, Is.False);
            ResetPair(12);
            a.ReceiveHit(b, a.Health, Vector3.zero);
            Assert.That(combat.TryRequestAbility(CatCombatAbility.NineLives), Is.False, "Respawn must not restore the round charge.");
            combat.SetAbilitiesEnabled(false);
            combat.SetAbilitiesEnabled(true);
            Assert.That(combat.ReviveSpent, Is.False);

            combat.EnableLobbyAbilityTest();
            foreach (var skill in new[] { CatCombatAbility.Dash, CatCombatAbility.Pounce })
            {
                ResetPair(12);
                a.Motor.SubmitFacing(Vector3.forward);
                var start = a.Body.position;
                combat.TryRequestAbility(skill);
                Tick(1.6f);
                Assert.That(combat.SelectedCooldown, Is.Zero);
                Assert.That(a.Body.position.z - start.z, Is.GreaterThan(((TravelAbilityTuning)a.Settings.Ability(skill)).Range));
                Assert.That(rig.Fallen, Is.False);
            }
            ResetPair(12);
            combat.TryRequestAbility(CatCombatAbility.FluffUp);
            Tick(1.1f);
            effects.SendMessage("LateUpdate");
            var pool = effects.transform.Find("CombatEffects");
            Assert.That(pool.GetComponent<MeshFilter>().sharedMesh.vertexCount, Is.GreaterThan(0));
            Assert.That(pool.GetComponent<Collider>(), Is.Null);
            Assert.That(pool.GetComponent<MeshRenderer>().enabled, Is.True);
            combat.ResetForRespawn();
            Assert.That(pool.GetComponent<MeshRenderer>().enabled, Is.False);
            yield return new ExitPlayMode();

            void FireProjectile()
            {
                effects.SpawnProjectile(a, Vector3.up * .8f, Vector3.forward * 100, .18f, 1, 17, 1);
                Tick(.1f);
            }

            CatCombatant Spawn(string path)
            {
                var obj = Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>(path));
                SceneManager.MoveGameObjectToScene(obj, scene);
                obj.GetComponent<PlayableActor>().Initialize();
                return obj.GetComponent<CatCombatant>();
            }

            void ResetPair(float distance, float lateral = 0)
            {
                a.SetSpawn(Vector3.zero, Quaternion.identity);
                b.SetSpawn(Vector3.forward * distance + Vector3.right * lateral, Quaternion.Euler(0, 180, 0));
                a.Respawn();
                b.Respawn();
                combat.ResetForRespawn();
                Physics.SyncTransforms();
                Tick(1.1f);
            }

            float ElbowBend(int side)
            {
                var upper = side == 0 ? 3 : 9;
                var shoulder = rig.Simulation.GetPhysicalBodyPose(upper).position;
                var elbow = rig.Simulation.GetPhysicalBodyPose(upper + 1).position;
                var wrist = rig.Simulation.GetPhysicalBodyPose(upper + 2).position;
                return Vector3.Angle(elbow - shoulder, wrist - elbow);
            }

            void Tick(float seconds)
            {
                for (var i = 0; i < Mathf.CeilToInt(seconds / dt); i++)
                {
                    a.Step(dt);
                    b.Step(dt);
                    combat.Step(dt);
                    effects.Step(dt);
                    a.Motor.Step(dt);
                    b.Motor.Step(dt);
                    rig.Simulation.StepIsolatedTest();
                    if (a.Held != null || b.Holder != null)
                    {
                        Assert.That(rig.Simulation.ActiveGripCount, Is.EqualTo(2));
                        Assert.That(a.Held, Is.EqualTo(b));
                        Assert.That(b.Holder, Is.EqualTo(a));
                    }
                    other.Simulation.StepIsolatedTest();
                    scene.GetPhysicsScene().Simulate(dt);
                }
                Assert.That(rig.Simulation.PhysicsFaulted || other.Simulation.PhysicsFaulted, Is.False);
            }
        }
    }
}
