# Phase02 — exact construction brief

Inputs: locked R06 import/visual candidate, R06_Physics_Anatomy, Physics_Body_Candidates, Joint_Frame_Contract, Bone_Ownership_Matrix, Collision_Policy_Matrix, ownership/lifecycle contracts and profile/hash rules. Keep original22bone mesh, weights, bindposes, shape deltas and rest transforms unchanged.

Produce a **separate passive candidate**, not a replacement PF_Player/PF_Bot. Use15dynamic bodies and14 structural joints; no world anchor. Root/clavicle/tail have no physical bodies. Unit-scale stable containers; dynamic bodies are siblings. No locomotion, balance assistance, punches, grip gameplay or Animator-driven physics yet. All joint spring/drive commands are zero for passive foundation.

Fit primitive colliders from weighted-region seeds against actual neutral mesh in Front/Side/Back/3quarter and folded limb fixtures. Check short shins explicitly; no invalid capsule height<diameter. Initial body frames align with character; collider children may rotate. Snapshot initial poses and synchronize before joint creation, as the isolated spike demonstrated. Use explicit matched anchors; reject zero/collinear joint axes. Keep source visual skeleton separate.

Use existing Player/Bot actor layers only if read-only verification confirms required pairs; never use the legacy presentation ActiveRagdoll layer or call its global initialization routine. Initial candidate scene excludes legacy puppet initialization. Configure per-collider ignore pairs and retain a manifest. If existing project layer matrix cannot express a needed future rule, submit an explicit minimal settings change at that phase rather than silently changing it now.

Fixture tests: rest anchor equality before simulation; passive drop1m in upright/side/back orientations; identical10N·s pelvis/head/hand impulses; mirrored limb sweep with drives disabled/manual fixture targets in test copy; floor/wall/self contact; spawn/disable/respawn100cycles; target scene unload while external constraints exist. Record physics at50Hz and video at30/60fps. Include gravity/no-gravity checks to separate initialization from contact errors.

Initial gates (PROVISIONAL numbers fixed before tests): no NaN/Inf; 15/14 graph valid and connected, no hidden root constraint; bind anchor error<=0.0001m; steady drift<=0.01m, transient<=0.03m; no sustained energy growth after settling; no persistent enabled-pair penetration>0.02m; unchanged protected asset hashes. Human review of collider fit and passive silhouette is mandatory. Do not require passive ragdoll to stand upright without muscles.

If ankle fit/stability fails, compare documented13-body fallback in a separate profile, record lost ankle articulation, update mapping/acceptance and request the design tradeoff review. Do not shorten legs, move knees or redesign character to make collider fitting easier. Phase03 cannot start until passive failures have explanations and approved mitigation.
