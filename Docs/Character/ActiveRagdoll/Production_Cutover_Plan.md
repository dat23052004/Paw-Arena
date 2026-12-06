# Controlled production cutover

No cutover occurs in Phase01B/C. Existing PF_Player, PF_Bot, PF_Cat_Base, V20 models, controllers and Main remain. Candidate assets are separate and never silently replace references in scene YAML.

1. Build and verify Phase02–12 in isolated candidate scenes. Capture profile/source hashes, quantitative tests and human visual acceptance. Resolve shoulder/ankle and corrective parity gates early.
2. Introduce actor factory selection with Legacy default; migrate adapters in Phase13 without enabling two physical writers on one instance. Existing input, UI-block/focus, bots, health/status/abilities, camera and match identities remain.
3. Test lobby→map→ready hold→GO→KO→ring-out→spectator→respawn→results→lobby. Include map unload while gripping/seated/chained, water, jump pads, cannon hits, grinder contacts and duo chains. Register every body collider to one actor ID; no root-capsule identity shortcuts.
4. Phase14 catalog migration preserves saved item IDs. Visual-only preview must not activate gameplay. Test gear/detail bindposes, async cancellation and pool reuse.
5. Phase15 network gates before multiplayer rollout; an offline-only release requires an explicit scope decision, not an implicit claim multiplayer passed.
6. Stage candidate factory in a test scene/build, then player+bot cohorts. Record GUID/reference diff and performance baselines. Do not mix a new physical actor with legacy components on that actor. Mixed old/new actors need interaction adapters and dedicated tests, not assumed compatibility.
7. Require rollback rehearsal and user acceptance before switching production defaults. Keep old assets until a separately approved cleanup after release; this task does not authorize deletion.

Gates: no ownership conflict; passive and driven stability; mapping/corrective parity; visual approval; complete gameplay/map/cosmetic regression; hardware budget; network authority if applicable; lifecycle cleanup and protection hashes. Failure blocks cutover even if isolated joint spike passed.
