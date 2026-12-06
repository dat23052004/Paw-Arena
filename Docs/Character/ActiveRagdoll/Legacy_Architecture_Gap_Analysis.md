# Architecture gap analysis

| Current confirmed behavior | Target contract | Required change, not automatic bug claim |
|---|---|---|
| Capsule velocity motor | Body-authoritative bounded assistance | Replace normal movement writer; preserve intent semantics |
| Puppet follows root with position muscles | Pelvis free physical root | Remove gameplay anchor and capsule chase from candidate |
| Arms kinematic outside KO; wrist anchors kinematic | Soft-active dynamic hands/arms | Real arm-chain joints/drives and contact response |
| Single CatCombatPhase | Parallel global/locomotion/two-arm regions | Extract rules and timers; explicit compatibility policy |
| Hold moves suspended root | Physical contact grip | Compliant constraints, authority and lifecycle |
| HitCone + visual punch | Physical hand hit candidates | Keep damage rules, replace hit producer, deduplicate |
| Animator + secondary/combat/ragdoll write bones | One actual-pose mapper | Retire competing writers only on R06 physical candidate |
| Bone-name cosmetic mapping and mesh identity | Versioned appearance contract | Rebind/re-author assets only after separate validation |
| Root Transform used for actor position | Stable identity + snapshot pose | Adapt maps/camera/spawn/ring-out |
| Local authoritative domain | Network physics island authority | Transport deferred; no framework replacement now |

Source anchors and implementation details are in Legacy_Source_Code_Audit.md and Legacy_Physics_Audit.md. The target was frozen in Target_Architecture_Draft.md before this detailed audit. New evidence refined migration breadth (map chains/seats/launch pads), not the character's mesh or design.

Missing target capabilities are NOT IMPLEMENTED, not hidden in existing Animator settings: physical support/balance, finite muscle profiles, procedural one-gait Run/Jump, independent hand actions, physical grip loops, source-equivalent corrective evaluator, lifecycle/network ownership contracts and performance evidence.
