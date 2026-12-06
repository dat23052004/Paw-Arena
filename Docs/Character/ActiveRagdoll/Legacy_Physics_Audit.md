# Legacy physics and prefab audit

Classification vocabulary: CONFIRMED = directly read source/serialized asset; LIKELY_REQUIRES_TEST = inferred runtime risk; NOT_OBSERVED = absent from scoped search; NOT_VERIFIED = not executed. No production changes.

## Actual stack

`Assets/_Project/Prefabs/Player/PF_Player.prefab:904` and `Assets/_Project/Prefabs/Bots/PF_Bot.prefab:346` serialize root Rigidbody; mass1, nonkinematic, capsule radius0.44/height2.126 at Player lines911/926/949/950 and Bot353/368/391/392. The player serializes CatLocomotion, CatAnimationController, CatPlayerController, CatSecondaryMotion, CatActiveRagdoll, CatCombatant, effects, CatPlayerCombat and CatCombatPose; GUID-resolved evidence is in Legacy_Dependency_Map and prior AssetDatabase map. PF_Cat_Base is the visual prefab, not the complete actor. Main remains unchanged by this task.

`Assets/_Project/Scripts/Gameplay/Characters/CatLocomotion.cs:208` writes planar velocity every Step;217 MoveRotation;223 replaces jump velocity. Initialize freezes rotation, enables interpolation/ContinuousSpeculative. Ground ray at184–193 uses capsule-bottom geometry and normal.y>.65. This is CONFIRMED capsule authority, not a physical-foot support model.

`Assets/_Project/Scripts/Gameplay/Characters/CatActiveRagdoll.cs:20` definitions contain12 primary bodies (Hips/Spine/Chest/Head/upper-lower arms/upper-lower legs), no feet/clavicle/tail. CreateHands adds2 fists and2 kinematic wrist anchors; CreateRigRoot adds1 kinematic gameplay anchor. Thus17 generated puppet Rigidbodies, plus1 authoritative actor root =18 total when initialized. Normal active mode has10 dynamic puppet bodies and7 kinematic puppet bodies; KO can make all14 puppet body/fist bodies dynamic, with3 anchors still kinematic. These counts are DERIVED from source, not a fresh live profiler snapshot.

There are12 main ConfigurableJoints including pelvis-to-gameplay-anchor, plus2 hand joints. Primary bodies are created at visual positions but root rotation; per-bone visual rotation offsets bridge the difference. Main angular tracking uses custom AddTorque acceleration, with positional AddForce tracking on bodies and pelvis; wrist alone uses Slerp drive. Do not describe this legacy rig as a single joint-targetRotation muscle architecture.

CONFIRMED at `CatActiveRagdoll.cs:872`: upper/lower arms simulate only when KO. Other modes use kinematic MovePosition/MoveRotation; fists connect to independent kinematic wrists. At153 visual bones are written in LateUpdate; animation targets are cached at808 onward and restored by `CatActiveRagdollPoseRestorer.Update`. The ordered design is intentional, but cannot coexist on the same R06 bones with the new mapper. `CatSecondaryMotion` order120, `CatCombatPose` order140 and ragdoll order220 are additional bone writers; race/visual error requires runtime testing, not inferred solely from writer count.

CONFIRMED collision policy at `CatActiveRagdoll.cs:299`: initializes global ActiveRagdoll layer collision to Default/Ground only. At536 ignores all puppet self-pairs and root-capsule pairs. Consequently this presentation layer is not intended for player-player gameplay collision. New candidate must not call that routine; isolate Phase02 from legacy initialization and validate actual layer matrix before enabling bodies.

## Actual settings, not candidate tuning

`Assets/_Project/ScriptableObjects/Characters/CatActiveRagdollSettings.asset` serializes angularSpring180/damping28/maxAcceleration520; body position220/32/320; pelvis300/38/360, linearLimit.08; bodyMass.38, handMass.12; defaultJointLimit28; radiusScale.19; impulseMultiplier.12; maxDistance28. These are LEGACY_REFERENCE acceleration/presentation gains, not R06 physical force gains. Main bodies use solver8/2; all structural projection PositionAndRotation with distance.08/angle12, wrists.015/3. Hardcoded arm limits150/125 override general limit scaling. No evidence these values fit R06.

## Holding, hits and maps

`Assets/_Project/Scripts/Gameplay/Combat/CatCombatant.cs:194` TryHold suspends the target motor, making its root kinematic; at85 holder moves it toward a root-relative point. Release restores dynamic state and optional impulse. At179 damage adds gameplay impulse; the puppet receives a scaled presentation impulse too. This is not two authoritative gameplay impulses in V20, but reusing both paths on one new authoritative rig would double-apply effects.

`Assets/_Project/Scripts/Gameplay/Combat/CatPlayerCombat.cs:91` ticks in Update;406 Dash and429 Pounce directly set body velocity, and428 changes rotation. Punch damage is time-gated HitCone, while CatCombatPose supplies visual arm aiming. Keep game rules/timing references but separate physical contact hit validation and commands.

Map coupling is confirmed: `Gameplay/Maps/WaterTowerChain.cs:53` connects links to Motor.Body; `RocketRoundController.cs:152` moves/suspends seated bodies and231 writes ejection velocity; `RocketJumpPad.cs:43` uses root body/capsule bottom; `CauldronWaterInteractor` writes sinking velocity and requires capsule; `CauldronTiles.cs:38` and GrinderMechanism compare root Rigidbody identity. R06 limb colliders require actor-ID resolution and per-event dedup. External chains and seats must be registered with the simulation/interaction authority and torn down before reset.

## Unverified claims explicitly excluded

NOT VERIFIED: player/bot PlayMode regression, old cosmetic fit on R06, gameplay contact performance, multiplayer correctness, aesthetic acceptance under new physics. NOT_OBSERVED: installed replicated physics transport in project script/manifest search. `CatRigBones.cs:16` explicitly supports Humanoid and then Generic name lookup; Generic import is not itself a confirmed blocker. Existing authored clips are reference/legacy resources; their compatibility with R06 rest is not assumed.
