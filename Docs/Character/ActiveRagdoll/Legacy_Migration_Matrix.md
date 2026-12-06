# Selective legacy migration matrix

Full dependencies, rollback and confidence are in the matching JSON. All changes below are future work; old code is retained.

| Component | Decision | Target contract | Required regression |
|---|---|---|---|
| CatLocomotion | REPLACE | ICharacterIntentSink + bounded physical motor | Run/Jump/bounce/traction/warp parity |
| CatLocomotionSettings | ADAPT | Split motor/gait/balance profiles; keep reference intent speeds | Profile unit/hash validation |
| CatAnimationController | RETIRE | Keep isolated V20 preview; remove from R06 physical play | No duplicate writer; preview still works |
| CatRigBones | ADAPT | Use explicit CharacterBoneRegistry cached binding | 22 exact names and parent map |
| CatActiveRagdoll | REPLACE | 15-body authoritative tree and simulation coordinator | Passive/drive/contact/impulse gates |
| CatActiveRagdollSettings | REPLACE | Typed physical force/muscle profiles | Mass/gain/limits units validated |
| CatActiveRagdollPoseRestorer | RETIRE | Not present on candidate; single writer needs no restore cycle | Writer instrumentation |
| CatSecondaryMotion | REFACTOR | Physical soft arms; retain only visual-tail math where useful | Arm passive/soft/medium/strong trials |
| CatCombatPose | REFACTOR | Reuse reach timing as target generator, never bone writer | Independent arm combinations |
| CatPlayerController | ADAPT | Intent adapter; lifecycle and preview interfaces | Focus/UI-block/keyboard/mouse parity |
| CatPlayerCombat | REFACTOR | Separate action state, game rules and physical requests | Cooldown/abilities/hit dedup/independent hands |
| CatCombatant | REFACTOR | Keep health/attribution/events; extract physical grip/lifecycle | Health/KO/grab/release/respawn/ring-out |
| CatSkinController | ADAPT | R06 compatibility catalog keyed by mesh contract version | Equip/unequip/load-cancel/default-fallback |
| CatSkinDefinition | ADAPT | Keep item IDs; new R06 material/detail binding metadata | Every approved skin on R06 |
| CatGearController | ADAPT | Preserve slot/event flow; validate R06 bindpose assets | Gear attach, deformation, bounds and release |
| CatGearDefinition | ADAPT | Versioned compatible R06 gear resources | Per-gear bind and clipping review |
| LocalParticipantSpawner | ADAPT | Actor factory/lifecycle interface | Lobby/match/respawn/pool reuse |
| LocalMatchActor | ADAPT | Keep identity/team; expose read-only actor pose/lifecycle | Ring-out/camera/map reference correctness |
| CatBotController | ADAPT | Same decisions emit shared intent contract | Bots run/jump/fight with no player input |
| CinemachineCameraDirector | ADAPT | Follow presentation anchor via actor adapter | Lobby/match/spectator/KO camera |
| InventoryBootstrap | KEEP | Preserve services; inject candidate appearance adapter at migration | Inventory persistence and previews |
| LocalSkinInventoryBootstrap | ADAPT | Bind candidate visual adapter, no physics in preview | Appearance binding and unsubscribe |
| LocalMatchSession | ADAPT | Preserve match rules; read actor snapshot adapters | Map switch/countdown/elimination/win |
| CharacterBoneRegistry | KEEP | Extend read-only mapping data outside the locked prefab if needed | Missing/duplicate/parent/hash checks |
| WaterTowerChain | ADAPT | Coordinator-managed external constraints to approved pelvis anchors | Duo chain pull, release-before-respawn, map unload |
| RocketJumpPad | ADAPT | Support footprint plus one launch request | Pad edge/fast descent/duplicate jump arbitration |
| RocketRoundController | REFACTOR | External seat constraint/lease plus lifecycle and launch requests | Board/hit/eject/KO/launch/map unload |
| CauldronWaterInteractor | ADAPT | Body registry and actor support/volume query | Enter/leave/water reset and KO |
| PirateCannonball | ADAPT | Actor ID hit request once with physical body point | Multi-collider dedup, immunity and knockback |
| GrinderMechanism | ADAPT | Body registry resolves any physical body to actor ID | Limb contact, no duplicate elimination |
| CauldronTiles | ADAPT | Actor ID dedup across physical body contacts | Multi-foot/body tile contact and elimination |
