# Legacy source code audit

Scope: exact source lines plus serialized references. These are current source facts, not a claim that every branch was exercised. Full declarations, callers, serialized fields and write candidates are in `Legacy_Dependency_Map.json`. Prior AssetDatabase dependency evidence is preserved separately. No production fixes applied.

Review grade: **B for preserving separable gameplay responsibilities; C as a fit for the new physics-first target**. This is a scoped architecture assessment, not a measured performance score. Initialization caches, input separation, nonalloc ray buffers, event cleanup and pooled bots are useful existing work. A presentation-only puppet is not inherently a bug; it is incompatible with the newly requested authority model.

## CatLocomotion — REPLACE

Source: `Assets/_Project/Scripts/Gameplay/Characters/CatLocomotion.cs`; SHA-256 `78fd4f35a0043f0b38e05cd0156306ea6e1dfc79ec3be1b786cc35f2dfe63c3f`.
Responsibility: Capsule velocity/rotation motor. Target: ICharacterIntentSink + bounded physical motor.
Risk: Root velocity erases interaction response; direct Warp must become whole-rig lifecycle. Verification: Run/Jump/bounce/traction/warp parity. Rollback: Select unchanged legacy factory/prefabs and old binding catalog; never delete original.
Dependencies: CatLocomotionSettings.
Update/lifecycle lines: 39, 40, 41.
Direct prefab/scene references: Assets/_Project/Prefabs/Bots/PF_Bot.prefab:404; Assets/_Project/Prefabs/Player/PF_Player.prefab:962.

- CONFIRMED `Assets/_Project/Scripts/Gameplay/Characters/CatLocomotion.cs:149`: `_body.linearVelocity = velocity;`
- CONFIRMED `Assets/_Project/Scripts/Gameplay/Characters/CatLocomotion.cs:162`: `if (!_body.isKinematic) { _body.linearVelocity = _body.angularVelocity = Vector3.zero; }`
- CONFIRMED `Assets/_Project/Scripts/Gameplay/Characters/CatLocomotion.cs:163`: `_body.isKinematic = suspended; Suspended = suspended;`
- CONFIRMED `Assets/_Project/Scripts/Gameplay/Characters/CatLocomotion.cs:173`: `_body.position = position; _body.rotation = rotation;`
- CONFIRMED `Assets/_Project/Scripts/Gameplay/Characters/CatLocomotion.cs:174`: `transform.SetPositionAndRotation(position, rotation);`
- CONFIRMED `Assets/_Project/Scripts/Gameplay/Characters/CatLocomotion.cs:175`: `if (!_body.isKinematic) { _body.linearVelocity = _body.angularVelocity = Vector3.zero; }`
- CONFIRMED `Assets/_Project/Scripts/Gameplay/Characters/CatLocomotion.cs:208`: `_body.linearVelocity = new Vector3(planar.x, velocity.y, planar.z);`
- CONFIRMED `Assets/_Project/Scripts/Gameplay/Characters/CatLocomotion.cs:217`: `_body.MoveRotation(Quaternion.Euler(0, yaw, 0));`
- CONFIRMED `Assets/_Project/Scripts/Gameplay/Characters/CatLocomotion.cs:223`: `_body.linearVelocity = new Vector3(planar.x, Mathf.Sqrt(2 * Mathf.Abs(Physics.gravity.y) * _settings.JumpHeight), planar.z);`

## CatLocomotionSettings — ADAPT

Source: `Assets/_Project/Scripts/Gameplay/Characters/CatLocomotionSettings.cs`; SHA-256 `abe0e197a42ca5de92e76aa4d94fab53baf9ad3c66a3df0644f8507007edbb32`.
Responsibility: Validated movement tuning asset. Target: Split motor/gait/balance profiles; keep reference intent speeds.
Risk: Old units/gains are not interchangeable. Verification: Profile unit/hash validation. Rollback: Select unchanged legacy factory/prefabs and old binding catalog; never delete original.
Dependencies: none among audited target classes.
Update/lifecycle lines: .
Direct prefab/scene references: none directly; may be runtime-created or indirectly referenced.


## CatAnimationController — RETIRE

Source: `Assets/_Project/Scripts/Gameplay/Characters/CatAnimationController.cs`; SHA-256 `5e183e321e1547a581eca276d81db05ec77c704b221c7351269e37d3610fa46e`.
Responsibility: Legacy clip selection and preview timing. Target: Keep isolated V20 preview; remove from R06 physical play.
Risk: Animator cannot share visual bone authority. Verification: No duplicate writer; preview still works. Rollback: Select unchanged legacy factory/prefabs and old binding catalog; never delete original.
Dependencies: CatLocomotion.
Update/lifecycle lines: 43, 44, 45, 46, 245.
Direct prefab/scene references: Assets/_Project/Prefabs/Bots/PF_Bot.prefab:420; Assets/_Project/Prefabs/Player/PF_Player.prefab:978.


## CatRigBones — ADAPT

Source: `Assets/_Project/Scripts/Gameplay/Characters/CatRigBones.cs`; SHA-256 `c01d10783f69ef82d42ae70cc466de343eee847e94b8748be567503c67d1fbd0`.
Responsibility: Generic/Humanoid bone lookup. Target: Use explicit CharacterBoneRegistry cached binding.
Risk: Already Generic-compatible; not a proven Humanoid blocker. Verification: 22 exact names and parent map. Rollback: Select unchanged legacy factory/prefabs and old binding catalog; never delete original.
Dependencies: none among audited target classes.
Update/lifecycle lines: .
Direct prefab/scene references: none directly; may be runtime-created or indirectly referenced.


## CatActiveRagdoll — REPLACE

Source: `Assets/_Project/Scripts/Gameplay/Characters/CatActiveRagdoll.cs`; SHA-256 `8a648dcec8145ae7656f8c84fe070e49f2be69e011944e58adffd544f0d3d8df`.
Responsibility: Capsule-following visual puppet. Target: 15-body authoritative tree and simulation coordinator.
Risk: Kinematic wrists and world-position tracking conflict with target design. Verification: Passive/drive/contact/impulse gates. Rollback: Select unchanged legacy factory/prefabs and old binding catalog; never delete original.
Dependencies: CatActiveRagdollPoseRestorer, CatActiveRagdollSettings, CatCombatant, CatLocomotion, CatRigBones.
Update/lifecycle lines: 67, 69, 87, 93, 135, 168, 187.
Direct prefab/scene references: Assets/_Project/Prefabs/Bots/PF_Bot.prefab:485; Assets/_Project/Prefabs/Player/PF_Player.prefab:1027.

- CONFIRMED `Assets/_Project/Scripts/Gameplay/Characters/CatActiveRagdoll.cs:153`: `binding.Visual.SetPositionAndRotation(`
- CONFIRMED `Assets/_Project/Scripts/Gameplay/Characters/CatActiveRagdoll.cs:163`: `hand.Visual.localRotation = hand.AnimationLocalRotation *`
- CONFIRMED `Assets/_Project/Scripts/Gameplay/Characters/CatActiveRagdoll.cs:316`: `Physics.IgnoreLayerCollision(ragdollLayer, layer, !collidesWithPresentation);`
- CONFIRMED `Assets/_Project/Scripts/Gameplay/Characters/CatActiveRagdoll.cs:334`: `anchorObject.transform.SetPositionAndRotation(_motor.Body.position, _motor.Body.rotation);`
- CONFIRMED `Assets/_Project/Scripts/Gameplay/Characters/CatActiveRagdoll.cs:336`: `_anchor.isKinematic = true;`
- CONFIRMED `Assets/_Project/Scripts/Gameplay/Characters/CatActiveRagdoll.cs:356`: `bodyObject.transform.SetPositionAndRotation(visual.position, _motor.Body.rotation);`
- CONFIRMED `Assets/_Project/Scripts/Gameplay/Characters/CatActiveRagdoll.cs:368`: `Physics.IgnoreCollision(_rootCollider, collider, true);`
- CONFIRMED `Assets/_Project/Scripts/Gameplay/Characters/CatActiveRagdoll.cs:402`: `colliderObject.transform.localRotation = Quaternion.FromToRotation(Vector3.up, localSegment.normalized);`
- CONFIRMED `Assets/_Project/Scripts/Gameplay/Characters/CatActiveRagdoll.cs:476`: `anchorObject.transform.SetPositionAndRotation(visual.position, visual.rotation);`
- CONFIRMED `Assets/_Project/Scripts/Gameplay/Characters/CatActiveRagdoll.cs:478`: `anchor.isKinematic = true;`
- CONFIRMED `Assets/_Project/Scripts/Gameplay/Characters/CatActiveRagdoll.cs:486`: `handObject.transform.SetPositionAndRotation(visual.position, visual.rotation);`
- CONFIRMED `Assets/_Project/Scripts/Gameplay/Characters/CatActiveRagdoll.cs:542`: `Physics.IgnoreCollision(_bindings[first].Collider, _bindings[second].Collider, true);`
- CONFIRMED `Assets/_Project/Scripts/Gameplay/Characters/CatActiveRagdoll.cs:548`: `Physics.IgnoreCollision(_rootCollider, hand.Collider, true);`
- CONFIRMED `Assets/_Project/Scripts/Gameplay/Characters/CatActiveRagdoll.cs:551`: `Physics.IgnoreCollision(hand.Collider, binding.Collider, true);`

## CatActiveRagdollSettings — REPLACE

Source: `Assets/_Project/Scripts/Gameplay/Characters/CatActiveRagdollSettings.cs`; SHA-256 `9888e3673a303206b87b320c8062dce4ac6912bcd4384640cea716110e22e25a`.
Responsibility: Presentation puppet acceleration settings. Target: Typed physical force/muscle profiles.
Risk: Different authority and units; do not copy gains. Verification: Mass/gain/limits units validated. Rollback: Select unchanged legacy factory/prefabs and old binding catalog; never delete original.
Dependencies: none among audited target classes.
Update/lifecycle lines: .
Direct prefab/scene references: none directly; may be runtime-created or indirectly referenced.


## CatActiveRagdollPoseRestorer — RETIRE

Source: `Assets/_Project/Scripts/Gameplay/Characters/CatActiveRagdollPoseRestorer.cs`; SHA-256 `a7f9a2c6a7831fbebba274ee9f21d6dd5e1023905e332cf054c883d7df6862a3`.
Responsibility: Restores previous animation locals. Target: Not present on candidate; single writer needs no restore cycle.
Risk: Can overwrite mapped actual pose. Verification: Writer instrumentation. Rollback: Select unchanged legacy factory/prefabs and old binding catalog; never delete original.
Dependencies: CatActiveRagdoll.
Update/lifecycle lines: 12, 14.
Direct prefab/scene references: none directly; may be runtime-created or indirectly referenced.


## CatSecondaryMotion — REFACTOR

Source: `Assets/_Project/Scripts/Gameplay/Characters/CatSecondaryMotion.cs`; SHA-256 `6f16be95ff59314353858a85dc0e7fecb294b2a2b8fd41fe3424b1dd467f4d57`.
Responsibility: Visual torso/arm/tail springs. Target: Physical soft arms; retain only visual-tail math where useful.
Risk: Restoring arm rotations after physics violates ownership. Verification: Arm passive/soft/medium/strong trials. Rollback: Select unchanged legacy factory/prefabs and old binding catalog; never delete original.
Dependencies: CatLocomotion, CatRigBones.
Update/lifecycle lines: 30, 31, 36, 37, 41, 53.
Direct prefab/scene references: Assets/_Project/Prefabs/Bots/PF_Bot.prefab:467; Assets/_Project/Prefabs/Player/PF_Player.prefab:1009.

- CONFIRMED `Assets/_Project/Scripts/Gameplay/Characters/CatSecondaryMotion.cs:113`: `for (var i = 0; i < _bones.Length; i++) { if (_bones[i] != null) { _bones[i].localRotation = _basePose[i]; } }`
- CONFIRMED `Assets/_Project/Scripts/Gameplay/Characters/CatSecondaryMotion.cs:174`: `bone.rotation = Quaternion.Slerp(bone.rotation, upright, weight);`
- CONFIRMED `Assets/_Project/Scripts/Gameplay/Characters/CatSecondaryMotion.cs:180`: `bone.rotation = Quaternion.Slerp(Quaternion.identity, offset, weight) * bone.rotation;`
- CONFIRMED `Assets/_Project/Scripts/Gameplay/Characters/CatSecondaryMotion.cs:183`: `{ var basis = transform.rotation; bone.rotation = basis * Quaternion.Euler(angles) * Quaternion.Inverse(basis) * bone.rotation; }`

## CatCombatPose — REFACTOR

Source: `Assets/_Project/Scripts/Gameplay/Combat/CatCombatPose.cs`; SHA-256 `5f761631f3631560255288b321e012ebfc716f2d3b9d6199c7a807c0f8b0780d`.
Responsibility: LateUpdate procedural punch/torso bone writes. Target: Reuse reach timing as target generator, never bone writer.
Risk: Existing arm geometry/look reference useful, old rest offsets unsafe. Verification: Independent arm combinations. Rollback: Select unchanged legacy factory/prefabs and old binding catalog; never delete original.
Dependencies: CatCombatant, CatPlayerCombat, CatRigBones.
Update/lifecycle lines: 29, 30.
Direct prefab/scene references: Assets/_Project/Prefabs/Bots/PF_Bot.prefab:548; Assets/_Project/Prefabs/Player/PF_Player.prefab:1090.

- CONFIRMED `Assets/_Project/Scripts/Gameplay/Combat/CatCombatPose.cs:125`: `bone.rotation = Quaternion.Slerp(Quaternion.identity, offset, weight) * bone.rotation;`
- CONFIRMED `Assets/_Project/Scripts/Gameplay/Combat/CatCombatPose.cs:145`: `bone.rotation = basis * Quaternion.Euler(angles) * Quaternion.Inverse(basis) * bone.rotation;`

## CatPlayerController — ADAPT

Source: `Assets/_Project/Scripts/Gameplay/Player/CatPlayerController.cs`; SHA-256 `88a59aa8c3037f11f44356fe04e5a9d7db974a63bca1985ad0fca819339d648c`.
Responsibility: Human input/UI/camera modes. Target: Intent adapter; lifecycle and preview interfaces.
Risk: Concrete motor/animation dependencies. Verification: Focus/UI-block/keyboard/mouse parity. Rollback: Select unchanged legacy factory/prefabs and old binding catalog; never delete original.
Dependencies: CatAnimationController, CatCombatant, CatLocomotion, CatPlayerCombat, CatSecondaryMotion.
Update/lifecycle lines: 36, 45, 47, 49, 97.
Direct prefab/scene references: Assets/_Project/Prefabs/Player/PF_Player.prefab:992; Assets/_Project/Scenes/Main.unity:726.


## CatPlayerCombat — REFACTOR

Source: `Assets/_Project/Scripts/Gameplay/Combat/CatPlayerCombat.cs`; SHA-256 `c1ed5021d68c6b40afdf92cc6efca604f9fce020ab5815500e4854fbee6bfe9a`.
Responsibility: Exclusive action timers, abilities, hit cone. Target: Separate action state, game rules and physical requests.
Risk: Update velocity writes and hit cone duplicate physical contacts. Verification: Cooldown/abilities/hit dedup/independent hands. Rollback: Select unchanged legacy factory/prefabs and old binding catalog; never delete original.
Dependencies: CatAnimationController, CatCombatant.
Update/lifecycle lines: 90, 91, 92.
Direct prefab/scene references: Assets/_Project/Prefabs/Bots/PF_Bot.prefab:530; Assets/_Project/Prefabs/Player/PF_Player.prefab:1072; Assets/_Project/Scenes/Main.unity:737.

- CONFIRMED `Assets/_Project/Scripts/Gameplay/Combat/CatPlayerCombat.cs:406`: `_actor.Body.linearVelocity = transform.forward * tuning.Power + Vector3.up * _actor.Body.linearVelocity.y;`
- CONFIRMED `Assets/_Project/Scripts/Gameplay/Combat/CatPlayerCombat.cs:428`: `_actor.Body.rotation = Quaternion.LookRotation(direction);`
- CONFIRMED `Assets/_Project/Scripts/Gameplay/Combat/CatPlayerCombat.cs:429`: `_actor.Body.linearVelocity = direction * tuning.Power + Vector3.up * 6;`

## CatCombatant — REFACTOR

Source: `Assets/_Project/Scripts/Gameplay/Combat/CatCombatant.cs`; SHA-256 `106d42eafb0e14f0cb3a19ffd280f631adfb98a780e2a419baff6cd1e6f0ed4e`.
Responsibility: Health/status/hold/respawn. Target: Keep health/attribution/events; extract physical grip/lifecycle.
Risk: Kinematic hold and capsule API assumptions. Verification: Health/KO/grab/release/respawn/ring-out. Rollback: Select unchanged legacy factory/prefabs and old binding catalog; never delete original.
Dependencies: CatActiveRagdoll, CatLocomotion.
Update/lifecycle lines: 64, 66, 71, 73, 77, 89.
Direct prefab/scene references: Assets/_Project/Prefabs/Bots/PF_Bot.prefab:502; Assets/_Project/Prefabs/Player/PF_Player.prefab:1044.

- CONFIRMED `Assets/_Project/Scripts/Gameplay/Combat/CatCombatant.cs:85`: `Held._body.MovePosition(target);`
- CONFIRMED `Assets/_Project/Scripts/Gameplay/Combat/CatCombatant.cs:86`: `Held._body.MoveRotation(_body.rotation);`
- CONFIRMED `Assets/_Project/Scripts/Gameplay/Combat/CatCombatant.cs:179`: `if (!_body.isKinematic) { _body.AddForce(appliedImpulse, ForceMode.Impulse); }`
- CONFIRMED `Assets/_Project/Scripts/Gameplay/Combat/CatCombatant.cs:207`: `Physics.IgnoreCollision(_capsule, target._capsule, true);`
- CONFIRMED `Assets/_Project/Scripts/Gameplay/Combat/CatCombatant.cs:228`: `Physics.IgnoreCollision(_capsule, target._capsule, false);`
- CONFIRMED `Assets/_Project/Scripts/Gameplay/Combat/CatCombatant.cs:240`: `if (!target._body.isKinematic) { target._body.AddForce(impulse, ForceMode.Impulse); }`

## CatSkinController — ADAPT

Source: `Assets/_Project/Scripts/Gameplay/Inventory/CatSkinController.cs`; SHA-256 `367c1ab962bf8dc66f4f77dc181b7c49a891c6ba288e7ca9040c6d67648d64bc`.
Responsibility: Inventory-driven materials/detail renderers. Target: R06 compatibility catalog keyed by mesh contract version.
Risk: CompatibleMesh equality currently rejects R06. Verification: Equip/unequip/load-cancel/default-fallback. Rollback: Select unchanged legacy factory/prefabs and old binding catalog; never delete original.
Dependencies: CatSkinDefinition.
Update/lifecycle lines: 32, 37, 38, 43.
Direct prefab/scene references: Assets/_Project/Prefabs/Bots/PF_Bot.prefab:134; Assets/_Project/Prefabs/Player/PF_Player.prefab:70; Assets/_Project/Prefabs/UI/PF_LocalSkinInventoryRoom.prefab:538; Assets/_Project/Prefabs/Characters/Cat/PF_Cat_Base.prefab:887; Assets/_Project/Prefabs/Characters/Cat/Skins/PF_Cat_Geode.prefab:1161.


## CatSkinDefinition — ADAPT

Source: `Assets/_Project/Scripts/Gameplay/Inventory/CatSkinDefinition.cs`; SHA-256 `f69aac749f3865e87812e467a5911f554693822ec092e9edb441957cfdb9f9f8`.
Responsibility: Skin identity and old mesh binding. Target: Keep item IDs; new R06 material/detail binding metadata.
Risk: Name match does not prove bindpose compatibility. Verification: Every approved skin on R06. Rollback: Select unchanged legacy factory/prefabs and old binding catalog; never delete original.
Dependencies: none among audited target classes.
Update/lifecycle lines: .
Direct prefab/scene references: none directly; may be runtime-created or indirectly referenced.


## CatGearController — ADAPT

Source: `Assets/_Project/Scripts/Gameplay/Inventory/CatGearController.cs`; SHA-256 `a7fbc110d6798e9add87c92dc56b3bd5138318d6db0582d047b94fcb98bb9dae`.
Responsibility: Slot renderers and bone-name mapping. Target: Preserve slot/event flow; validate R06 bindpose assets.
Risk: Old bindposes cannot be corrected by name lookup. Verification: Gear attach, deformation, bounds and release. Rollback: Select unchanged legacy factory/prefabs and old binding catalog; never delete original.
Dependencies: none among audited target classes.
Update/lifecycle lines: 37, 38, 39.
Direct prefab/scene references: Assets/_Project/Prefabs/UI/PF_LocalSkinInventoryRoom.prefab:551.

- CONFIRMED `Assets/_Project/Scripts/Gameplay/Inventory/CatGearController.cs:90`: `instance.transform.localRotation = definition.LocalRotation;`

## CatGearDefinition — ADAPT

Source: `Assets/_Project/Scripts/Gameplay/Inventory/CatGearDefinition.cs`; SHA-256 `16bb295fe7d24ad2441e995fb332a5325ef9a92d2fdb96fc61c013de31024cc3`.
Responsibility: Gear mesh/material/bones/transform. Target: Versioned compatible R06 gear resources.
Risk: Rest-space/scale assumptions. Verification: Per-gear bind and clipping review. Rollback: Select unchanged legacy factory/prefabs and old binding catalog; never delete original.
Dependencies: none among audited target classes.
Update/lifecycle lines: .
Direct prefab/scene references: none directly; may be runtime-created or indirectly referenced.


## LocalParticipantSpawner — ADAPT

Source: `Assets/_Project/Scripts/Gameplay/Match/LocalParticipantSpawner.cs`; SHA-256 `02998f05ba59d8328c519e9f966746518b57ff99cbbb8c0aef41bacc7dd7e78d`.
Responsibility: Roster spawn and bot reuse. Target: Actor factory/lifecycle interface.
Risk: ReadyHold currently suspends capsule motor. Verification: Lobby/match/respawn/pool reuse. Rollback: Select unchanged legacy factory/prefabs and old binding catalog; never delete original.
Dependencies: CatBotController, CatCombatant, CatLocomotion, CatPlayerCombat, CatPlayerController, LocalMatchActor.
Update/lifecycle lines: 258.
Direct prefab/scene references: Assets/_Project/Scenes/Main.unity:3118.

- CONFIRMED `Assets/_Project/Scripts/Gameplay/Match/LocalParticipantSpawner.cs:383`: `bot.transform.SetPositionAndRotation(point.position, point.rotation);`

## LocalMatchActor — ADAPT

Source: `Assets/_Project/Scripts/Gameplay/Match/LocalMatchActor.cs`; SHA-256 `78cdb7f741d3a5c9951876e6496582f6f8782846d03b30b55cc9c808d8fb6b00`.
Responsibility: Participant ID and concrete motor handle. Target: Keep identity/team; expose read-only actor pose/lifecycle.
Risk: Transform points to stable container in target design. Verification: Ring-out/camera/map reference correctness. Rollback: Select unchanged legacy factory/prefabs and old binding catalog; never delete original.
Dependencies: CatCombatant, CatLocomotion.
Update/lifecycle lines: .
Direct prefab/scene references: none directly; may be runtime-created or indirectly referenced.


## CatBotController — ADAPT

Source: `Assets/_Project/Scripts/Gameplay/Bots/CatBotController.cs`; SHA-256 `1f8e91a36320341269a9aa5381da5cc6007135f57188093bd2d1f7ef72879abb`.
Responsibility: Decisions/navigation/target selection. Target: Same decisions emit shared intent contract.
Risk: Concrete movement/combat APIs and root position. Verification: Bots run/jump/fight with no player input. Rollback: Select unchanged legacy factory/prefabs and old binding catalog; never delete original.
Dependencies: CatCombatant, CatLocomotion, CatPlayerCombat, LocalMatchActor.
Update/lifecycle lines: 81, 102, 108, 126.
Direct prefab/scene references: Assets/_Project/Prefabs/Bots/PF_Bot.prefab:434.


## CinemachineCameraDirector — ADAPT

Source: `Assets/_Project/Scripts/Gameplay/Cameras/CinemachineCameraDirector.cs`; SHA-256 `945ad910c93c1e90e8874f7c50165fed21db8b56d861b01e55be670364e1fc54`.
Responsibility: Lobby/match/spectator camera routing. Target: Follow presentation anchor via actor adapter.
Risk: Root transform no longer follows COM. Verification: Lobby/match/spectator/KO camera. Rollback: Select unchanged legacy factory/prefabs and old binding catalog; never delete original.
Dependencies: none among audited target classes.
Update/lifecycle lines: 76, 91, 99, 104, 128.
Direct prefab/scene references: Assets/_Project/Scenes/Main.unity:2347.


## InventoryBootstrap — KEEP

Source: `Assets/_Project/Scripts/Bootstrap/InventoryBootstrap.cs`; SHA-256 `9becdc84fc27b0266fce51e75a5866da1ceb6b2f74b1eae79e269552cfa06191`.
Responsibility: Inventory/UI/service composition. Target: Preserve services; inject candidate appearance adapter at migration.
Risk: Discovery of old controller needs boundary update. Verification: Inventory persistence and previews. Rollback: Select unchanged legacy factory/prefabs and old binding catalog; never delete original.
Dependencies: CatGearController, CatGearDefinition, CatPlayerController, CatSkinController, CatSkinDefinition.
Update/lifecycle lines: 38, 106.
Direct prefab/scene references: Assets/_Project/Prefabs/UI/PawArenaUI/PawArenaCanvas.prefab:49277.


## LocalSkinInventoryBootstrap — ADAPT

Source: `Assets/_Project/Scripts/Bootstrap/LocalSkinInventoryBootstrap.cs`; SHA-256 `4ab5852ed3e8af8ffe503315db284e53481d55fd684d13f73dc5dd8126e05568`.
Responsibility: Profile inventory binds skin/gear. Target: Bind candidate visual adapter, no physics in preview.
Risk: Serialized old visual component refs. Verification: Appearance binding and unsubscribe. Rollback: Select unchanged legacy factory/prefabs and old binding catalog; never delete original.
Dependencies: CatGearController, CatSkinController.
Update/lifecycle lines: 31, 82.
Direct prefab/scene references: Assets/_Project/Prefabs/UI/PF_LocalSkinInventoryRoom.prefab:436.


## LocalMatchSession — ADAPT

Source: `Assets/_Project/Scripts/Bootstrap/LocalMatchSession.cs`; SHA-256 `b7a09c5fe69e856b5e30f3396ceb396274d90f40bb543b887ba81eebafede734`.
Responsibility: Local server/client composition. Target: Preserve match rules; read actor snapshot adapters.
Risk: Authoritative domain is not a network physics transport. Verification: Map switch/countdown/elimination/win. Rollback: Select unchanged legacy factory/prefabs and old binding catalog; never delete original.
Dependencies: CatPlayerCombat, CinemachineCameraDirector, LocalMatchActor, LocalParticipantSpawner, RocketRoundController.
Update/lifecycle lines: 84, 205, 232, 255.
Direct prefab/scene references: Assets/_Project/Scenes/Main.unity:3090.


## CharacterBoneRegistry — KEEP

Source: `Assets/_Project/Scripts/Gameplay/Characters/CharacterBoneRegistry.cs`; SHA-256 `26f4618429534de1b9a55944e1340aaaa84a6971b24886790c4281c5c4b9ae29`.
Responsibility: Explicit imported 22-bone validation. Target: Extend read-only mapping data outside the locked prefab if needed.
Risk: No physics ownership currently. Verification: Missing/duplicate/parent/hash checks. Rollback: Select unchanged legacy factory/prefabs and old binding catalog; never delete original.
Dependencies: none among audited target classes.
Update/lifecycle lines: 44.
Direct prefab/scene references: Assets/_Project/Prefabs/Characters/Cat/R06/PF_Cat_R06_Visual.prefab:177.


## WaterTowerChain — ADAPT

Source: `Assets/_Project/Scripts/Gameplay/Maps/WaterTowerChain.cs`; SHA-256 `9a78427aa4f1fc3ccb8b513bbc04579c6435c95e549885ae62b7339f3de68004`.
Responsibility: Physical chain links between two actor root bodies. Target: Coordinator-managed external constraints to approved pelvis anchors.
Risk: Legacy Motor.Body/root-local anchors and infinite break force; shared authority island required. Verification: Duo chain pull, release-before-respawn, map unload. Rollback: Select unchanged legacy factory/prefabs and old binding catalog; never delete original.
Dependencies: LocalMatchActor.
Update/lifecycle lines: 85, 86, 87.
Direct prefab/scene references: none directly; may be runtime-created or indirectly referenced.

- CONFIRMED `Assets/_Project/Scripts/Gameplay/Maps/WaterTowerChain.cs:36`: `link.transform.position = Vector3.Lerp(a, b, (i + 1f) / (count + 1));`
- CONFIRMED `Assets/_Project/Scripts/Gameplay/Maps/WaterTowerChain.cs:64`: `for (var j = 0; j < i; j++) { Physics.IgnoreCollision(colliders[i], colliders[j]); }`
- CONFIRMED `Assets/_Project/Scripts/Gameplay/Maps/WaterTowerChain.cs:65`: `for (var j = 0; j < actorColliders.Count; j++) { Physics.IgnoreCollision(colliders[i], actorColliders[j]); }`
- CONFIRMED `Assets/_Project/Scripts/Gameplay/Maps/WaterTowerChain.cs:96`: `_visuals[i].rotation = Quaternion.LookRotation(direction) * Quaternion.Euler(0, 0, i % 2 * 90);`

## RocketJumpPad — ADAPT

Source: `Assets/_Project/Scripts/Gameplay/Maps/RocketJumpPad.cs`; SHA-256 `71491530965eec594bf3d07c73807ed7462d041d358c3188e3aa0879e5aedf3e`.
Responsibility: Capsule-bottom spring pad detection. Target: Support footprint plus one launch request.
Risk: Capsule bounds and motor velocity assumptions. Verification: Pad edge/fast descent/duplicate jump arbitration. Rollback: Select unchanged legacy factory/prefabs and old binding catalog; never delete original.
Dependencies: LocalMatchActor.
Update/lifecycle lines: 18, 27, 28, 36.
Direct prefab/scene references: Assets/_Project/Prefabs/Maps/Rocket/PF_Arena_Rocket.prefab:100.


## RocketRoundController — REFACTOR

Source: `Assets/_Project/Scripts/Gameplay/Maps/RocketRoundController.cs`; SHA-256 `13023b4a8863fbee6ae125fdbf2dfcd22c36d747c3c6ea4e647c7d82257ebf94`.
Responsibility: Seat capture, held root motion and ejection. Target: External seat constraint/lease plus lifecycle and launch requests.
Risk: Direct MovePosition, suspension and velocity writes. Verification: Board/hit/eject/KO/launch/map unload. Rollback: Select unchanged legacy factory/prefabs and old binding catalog; never delete original.
Dependencies: CatCombatant, CatPlayerCombat, CatPlayerController, LocalMatchActor.
Update/lifecycle lines: 50, 64, 71, 174, 201.
Direct prefab/scene references: Assets/_Project/Prefabs/Maps/Rocket/PF_Arena_Rocket.prefab:81.

- CONFIRMED `Assets/_Project/Scripts/Gameplay/Maps/RocketRoundController.cs:153`: `if (interpolate) { body.MovePosition(position); body.MoveRotation(rotation); }`
- CONFIRMED `Assets/_Project/Scripts/Gameplay/Maps/RocketRoundController.cs:154`: `else { body.position = position; body.rotation = rotation; rider.Actor.Transform.SetPositionAndRotation(position, rotation); }`
- CONFIRMED `Assets/_Project/Scripts/Gameplay/Maps/RocketRoundController.cs:209`: `_hinges[i].localRotation = _hingeRest[i] * Quaternion.AngleAxis(sign * 80 * release, Vector3.forward);`
- CONFIRMED `Assets/_Project/Scripts/Gameplay/Maps/RocketRoundController.cs:231`: `rider.Actor.Motor.Body.linearVelocity = forward * _ejectSpeed + Vector3.up * 2;`

## CauldronWaterInteractor — ADAPT

Source: `Assets/_Project/Scripts/Gameplay/Maps/CauldronWaterInteractor.cs`; SHA-256 `94eddc22d74fe662a1e15314c8f3bd56ca6ad061c480b4afd8eb59f9b59ba9ed`.
Responsibility: Capsule/motor water sensing. Target: Body registry and actor support/volume query.
Risk: Root capsule and warp callback assumptions. Verification: Enter/leave/water reset and KO. Rollback: Select unchanged legacy factory/prefabs and old binding catalog; never delete original.
Dependencies: CatCombatant, CatLocomotion, CatPlayerCombat, CatPlayerController.
Update/lifecycle lines: 34, 44, 46, 52.
Direct prefab/scene references: none directly; may be runtime-created or indirectly referenced.

- CONFIRMED `Assets/_Project/Scripts/Gameplay/Maps/CauldronWaterInteractor.cs:71`: `_body.linearVelocity = next;`
- CONFIRMED `Assets/_Project/Scripts/Gameplay/Maps/CauldronWaterInteractor.cs:111`: `_body.linearVelocity = velocity;`

## PirateCannonball — ADAPT

Source: `Assets/_Project/Scripts/Gameplay/Maps/PirateCannonball.cs`; SHA-256 `dab9c170b931092795e07df3b75f07b2f92a7380a8e5e265fb58f8e27aa9b186`.
Responsibility: Projectile sweep and hit impulse. Target: Actor ID hit request once with physical body point.
Risk: Direct fallback Body.AddForce and child-collider identity. Verification: Multi-collider dedup, immunity and knockback. Rollback: Select unchanged legacy factory/prefabs and old binding catalog; never delete original.
Dependencies: CatCombatant.
Update/lifecycle lines: 27.
Direct prefab/scene references: none directly; may be runtime-created or indirectly referenced.

- CONFIRMED `Assets/_Project/Scripts/Gameplay/Maps/PirateCannonball.cs:17`: `transform.position = origin;`
- CONFIRMED `Assets/_Project/Scripts/Gameplay/Maps/PirateCannonball.cs:61`: `combatant.Body.AddForce(impulse, ForceMode.Impulse);`
- CONFIRMED `Assets/_Project/Scripts/Gameplay/Maps/PirateCannonball.cs:69`: `hit.rigidbody.AddForceAtPosition(impulse, hit.point, ForceMode.Impulse);`

## GrinderMechanism — ADAPT

Source: `Assets/_Project/Scripts/Gameplay/Maps/GrinderMechanism.cs`; SHA-256 `3285418b09f5641c5bc75fed8642b6148d6d7e95232593c46f7b1d9498e52996`.
Responsibility: Rotors test actor root body contact. Target: Body registry resolves any physical body to actor ID.
Risk: Single Motor.Body equality misses limb contacts. Verification: Limb contact, no duplicate elimination. Rollback: Select unchanged legacy factory/prefabs and old binding catalog; never delete original.
Dependencies: LocalMatchActor.
Update/lifecycle lines: 17, 33, 34, 37.
Direct prefab/scene references: Assets/_Project/Prefabs/Maps/TheGrinder/PF_Arena_TheGrinder.prefab:500.

- CONFIRMED `Assets/_Project/Scripts/Gameplay/Maps/GrinderMechanism.cs:24`: `body.isKinematic = true;`

## CauldronTiles — ADAPT

Source: `Assets/_Project/Scripts/Gameplay/Maps/CauldronTiles.cs`; SHA-256 `f04cfc8ec5af294acc0b3c2c73c3ff0de5172fac5bcf7e43c57f6447a0675c29`.
Responsibility: Tile detects actor root Rigidbody. Target: Actor ID dedup across physical body contacts.
Risk: Single Motor.Body equality. Verification: Multi-foot/body tile contact and elimination. Rollback: Select unchanged legacy factory/prefabs and old binding catalog; never delete original.
Dependencies: none among audited target classes.
Update/lifecycle lines: 20, 45.
Direct prefab/scene references: Assets/_Project/Prefabs/Maps/Cauldron/PF_Arena_Cauldron.prefab:453.
