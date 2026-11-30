# Map foundation — steps 1 and 2

## Authoring boundaries

- `PF_Map_<Name>` is the imported model, materials and model colliders. Keep Blender reimport work here.
- `PF_Arena_<Name>` nests that model and owns `ArenaMapRuntime`, `GameplaySpawns` and `ArenaMapBounds`. Edit gameplay configuration here; do not regenerate this prefab from Blender.
- Base Plate, Boxing Ring, Cauldron and Pirate Ships model prefabs have no legacy spawn objects or MapSpawnPoints component. Their spawn configuration lives only in `PF_Arena_<Name>/GameplaySpawns`. Keep future model imports geometry-only.
- `ScriptableObjects/Configs/Match/Map_<Name>.asset` owns the stable map ID, wrapper reference, matchmaking readiness, player limits, modes and timing.
- The existing `ArenaMapCatalog.asset` remains the catalog used by Main. On `feature/bot`, it contains only `Map_TestLarge.asset`, repurposed as the dedicated combat test arena.
- Standalone map scenes remain map-only. Start the existing Main/bootstrap flow to play a match; do not add another HUD, camera, player or match manager to a map scene.

## Current integration

### Combat test arena

`Map_TestLarge.asset` now runs as **Combat Test Arena**: Solo only, exactly eight participants, and a 1,800-second round. Matchmaking therefore keeps the local player and automatically fills the other seven slots with bots. Its plain 20-by-20 floor and eight surrounding spawn markers intentionally remove map mechanics from combat testing. The complete ability roster is enabled for the local player during this map. Falling below local Y = -5 or leaving the horizontal test boundary returns that participant to the same authoritative match spawn with restored health, state and ability cooldowns; it does not submit an elimination or end the round. Other arenas retain their normal elimination behavior because respawn is enabled per map definition.

### Whole-map placement

Edit `Assets/_Project/ScriptableObjects/Configs/Match/Map_<Name>.asset` in the Inspector under **Map Placement > Spawn Offset**. This moves the entire arena relative to Main's `GameplayMapAnchor`, not individual players. With the current unrotated/unit-scale anchor at (0, 0, -35), an offset (0, 0, -10) places that map at (0, 0, -45); an offset (0, 0, 10) places it at (0, 0, -25). X moves sideways and Y changes the whole arena's height. Geometry, player spawn markers and map-local elimination bounds move together. Keep sufficient clearance from the lobby and other permanent geometry.

Offsets initially remain zero on all seven map definitions to preserve existing placements. Rocket remains disabled; no model or gameplay behavior is changed. The loader applies the offset before activation on the next map load, not continuously to the running instance. Standalone map-only scenes are modeling previews and do not apply catalog offsets automatically. Do not move only the geometry child or rely on a prefab root position: the loader explicitly sets the wrapper position from the map definition. Changing the shared anchor still moves all maps together.

Base Plate supports Solo, Duo and Team with a maximum of six participants and a 120-second round limit. Under `GameplaySpawns`, Solo has six separate positions; Duo has three separated pairs; Team has two opposing three-player sides facing each other. These are three alternative layouts, not eighteen concurrent participants. The spawner selects markers using the final voted mode and authoritative TeamIndex. With fewer eligible players, Duo requires at least four and an even count; Team splits an even count into two equal sides. The original single slab, material and Ground-layer BoxCollider are unchanged. Falling below local Y = -5 eliminates a participant through the existing authoritative match flow. The BasePlate scene uses the gameplay wrapper.

Boxing Ring is enabled with a maximum of eight participants and a 120-second round. Solo supports 2–8, including odd counts. Duo requires 3 or 4 complete pairs (6 or 8 players), enforced by `Minimum Duo Teams = 3` in its map definition. Team supports 2/4/6/8 players split into two equal sides. Its wrapper contains `Solo_8`, `Duo_3Teams`, `Duo_4Teams` and `Team_2Sides`; all markers stand at local Y = 1.19 on the ring canvas. The six-player Duo layout uses three separated pairs, the eight-player layout uses four corner groups, and Team faces across the ring. The standalone BoxingRing scene contains this wrapper only, without cameras/HUD/players. Imported geometry and materials are unchanged except for removing obsolete spawn markers.

Matchmaking keeps every eligible human that the selected map can hold, rather than dropping an odd participant just to expose more mode votes. Mode voting only exposes options valid for the locked, backfilled count: e.g. Boxing Ring with 7 participants offers Solo only; 6 or 8 offers all three modes; 4 offers Solo and Team. This policy is shared, including Base Plate.

Automatic bots are server backfill, not permanent lobby members. A map keeps every eligible human it can hold, then adds only the number of bots needed to reach the map minimum or the next complete team size. If the human count already supports a mode, no bot is added. The selected backfilled roster is shown during lobby voting and remains locked for that round.

The shared authoritative elimination tracker now resolves Duo/Team (and legacy Squads) when every active participant belongs to one remaining team. All original members of that team win, including members eliminated earlier. `MatchResult.IsWinner(playerId)` is the victory check used by UI, daily quests and live-event progression; `WinnerId` remains a surviving representative for the spectator camera, not the sole team winner. If every team loses its last member in the same elimination batch, the result is a draw. At the deadline, one remaining team wins; multiple remaining teams draw. Solo keeps the existing last-survivor/last-to-fall rules. These rules apply to all maps using the shared match system, not only Boxing Ring.

Cauldron, Pirate Ships, Water Tower and The Grinder are now enabled with their round mechanics below. Rocket remains disabled and untouched pending model revisions. Standalone map scenes now use their gameplay wrappers; Cauldron retains the existing `Cauldron_ScalePreview.unity` filename to preserve scene references. The separate water preview scene is not a matchmaking map.

The loader creates a fresh instance for each round, destroys it on lobby return, and never changes every collider's layer. A failed load/spawn cancels preparation on the local authoritative host instead of leaving its countdown running. This is the existing local-host integration, not a new network transport.

## Boxing Ring chairs

All 28 chairs are instances of `PF_Boxing_Chair`. The shared prefab now has a dynamic Rigidbody (mass 2, no position/rotation locks, interpolation and continuous collision detection) and a Convex MeshCollider. This replaces its static concave collision setup, preserving meshes/materials and placements. Chairs use Default rather than Ground, can be pushed/tipped by player or bot contacts, and settle under gravity with linear/angular damping 0.5/0.8. The convex hull approximates the chair; its gaps under the seat are not traversable collision holes. No per-chair Update script is needed. A fresh map restores the original chair arrangement each round.

## Boxing Ring ropes

`BoxingRingRopes` on `PF_Arena_BoxingRing` owns rope settings. It references the imported geometry and binds once to `Rope_S{1..4}_L{1..2}_Link_{01..06}`, each link's `End_A` / `End_B`, and the matching strand `AnchorA` / `AnchorB`. Preserve those names when updating Blender geometry. Startup builds 48 capsule Rigidbody segments and 56 ConfigurableJoints; no per-frame name lookup or repeated debris spawning. The shared source rope prefab stays geometry-only. Dynamic links switch from Ground to Default so grounding queries do not treat ropes as floors.

The ropes remain kinematic during lobby countdown. `LocalMatchSession` calls `ArenaMapRuntime.BeginRound(assignment, actors, localPlayerId)` after successful spawning/playing authorization; the component subscribes to `RoundStarted` and then enables simulation. Opening the map-only scene in Play Mode does not start a match or its mechanics.

- Intact strands begin straight and taut: their bodies are dynamic but gravity-free, and joint translation is Locked so adjoining mesh endpoints cannot intentionally separate. Angular motion stays free for collision reactions. Solver iterations are 20/8 and positional projection tolerance is 0.01 m. This replaces the old 0.035 m slack/spring joints, which let gravity sag the chain and open visible seams. Rope-to-rope collisions are ignored; actor, post and floor contacts remain.
- Existing punch/cone and area-hit resolution also calls `ICombatImpactReceiver` on nearby environment bodies. Each rope segment starts with strength 84; default punches apply 24 damage, so four hits on the same segment detach it unless a stronger physical hit breaks it earlier.
- Strong collisions require both relative speed 7 and impulse 10. Joint break force is 2400. These thresholds were increased moderately from 6 / 8 / 1800 to make the ropes harder to break. Mass, break force and strength are exposed on the wrapper for tuning. These are initial values, not play-tested balance.
- Detaching destroys both incident joints, leaving a gap and a falling segment; adjacent chain sections can hang from the corner anchors. The first break enables gravity for all six segments of that strand only. Both explicit combat/collision detachment and native `OnJointBreak` release the strand's tension. Other intact strands stay taut.
- All debris remains bounded by the original 48 segments and is removed with the map on lobby return. A new round instantiates intact ropes. Network replication of rigidbodies/break events is not implemented by this local-host feature.

The original floor island and local Y = -5 elimination bound remain unchanged; this does not introduce an automatic loss simply for stepping outside the ropes. Before gameplay setup, the model/wrapper/scene were backed up locally under `Blender/Map/BoxingRing/Backups/BeforeGameplaySetup`.

Implementation reference: [Unity ConfigurableJoint API](https://docs.unity.com/en-us/engine/6000.0/script-reference/unityengine/configurablejoint).

## Timing contract

`Timing > Round Duration Seconds` is the hard round deadline already consumed by the host. The legacy session-wide duration is only a fallback for older programmatically constructed rules.

`Timing > End Only On Elimination` disables the hard deadline. Cauldron enables this so the last survivor wins rather than drawing automatically at 120 seconds. Other existing arenas retain their current deadline settings.

`Timing > Milestones` defines host-clock per-map events:

- `Event Id`: unique ID such as `rocket.launch`.
- `Seconds After Round Start`: offset from authoritative gameplay start, not from lobby countdown.
- `Countdown Lead Seconds`: show only the last N seconds before this event; zero means no warning.
- `Is Sudden Death`: this event marks the start of that phase; at most one such marker per round.

Milestones must be ordered and occur before the round deadline. A launch or Sudden Death milestone does not itself mean the round ends. Base Plate preserves the user-authored Sudden Death marker at 60 seconds with a 30-second warning; its event ID is `base-plate.sudden-death`. Its announcement now executes, but no new Base Plate destruction behavior is added.

The loader binds the selected definition's timing to ArenaMapRuntime before activation. LocalMatchSession advances milestones from the same IClock and StartsAtUtc as the host, after the full elimination batch. MilestoneReached fires once in order; time moving backward cannot replay an event. Mechanics and HUD consume the same event. Round end/unload stops dispatch. Do not run independent phase timers from model OnEnable. Rocket launch remains unimplemented and Rocket assets are unchanged.

## Completing the next map

1. Open its `PF_Arena_<Name>`; keep transform scale 1 and the imported model nested.
2. Author safe spawn positions, correct ground/hazard layers and elimination bounds.
3. Add that map's mechanic components outside the imported geometry, referencing its moving/breakable parts explicitly.
4. Configure real milestone times/warnings, then subscribe map-specific behavior to MilestoneReached.
5. Confirm supported player counts/modes, then enable `Enabled For Matchmaking` on its definition.
6. If updating its standalone map scene, use the wrapper and retain map-only content.

`Paw Arena > Maps > Set Up Map Foundation` creates missing shells/configs without replacing existing ones. It retains custom catalog entries and backs up the catalog/BasePlate scene under local `Blender/Map/System/Backups` before updating them. Do not use old full-scene model import commands to regenerate an authored gameplay scene; reimport the model prefab instead.

## Round mechanics added 2026-11-11

All tuning lives on the root of the corresponding PF_Arena prefab. The imported geometry is not regenerated. Mechanics wait for RoundStarted, stop at RoundEnded, and fresh map instances reset tile/damage/chain/cannon state next round. The host snapshots all elimination decisions before teleporting anyone. ParticipantLeaving releases cannon input and chain attachments before a lobby warp.

### Cauldron

Solo only, 6/7/8 participants. The existing eight spawn markers sit on the top tile layer. CauldronTiles binds the authored Tile_* meshes once; a valid top-side player contact lights a tile immediately. Warning Delay = 1 second, then flashes while falling for Fall Duration = 0.2 seconds (both configurable). Collision opens when the fall starts; the visual disappears at its end. Repeated steps cannot restart the timer. MaterialPropertyBlock avoids per-tile material clones. Falling below map-local Y = 11.4 (just below the existing water surface at 11.8) eliminates. Last survivor decides the round; no hard timed draw.

### Pirate Ships

Teams only, 6 or 8 players: two opposing ships with 3 or 4 players each. The eight authored markers are grouped by ship in Team Points. Local Y below 0.65 eliminates, catching both water falls and breaches into the lower hold (bottom surface at 0.24), without a deck-wide collider sealing holes.

PirateCannonController binds all four original rigs. Interaction Range = 2.5 m. E enters/exits; Esc exits; WASD or arrows aim; left mouse or Space fires. The local player remains physically vulnerable, exits control on damage/knockout, distance loss, elimination, focus loss or round end. Existing input state is restored. UI is built under Main's existing canvas; map scenes still contain no HUD/camera/player.

Yaw +/-55 degrees; elevation -10 to 50; muzzle speed 20; cooldown 3 seconds per cannon; damage 100; knockback impulse 12. All are configurable. A yellow swept ballistic preview uses the same gravity, radius and launch speed as the pooled cannonballs. The pool is bounded to 12; each ball expires after 8 seconds or the first hit. Hits push players even during hit immunity/knockout. The existing local authoritative actor roster owns elimination; this is not a network transport or multiplayer replication layer. Bots can be hit and fight normally but do not autonomously operate cannons in this pass.

PirateShipDestruction accepts the existing combat-impact interface as well as cannonballs. Each deck/cabin plank, bridge plank and crate starts at strength 75. Six authored damage presets are installed on each ship (round breach, displaced, long gap, missing plank, two snapped shapes). Source ownership prevents overlapping presets or restoring intact colliders across an old hole. The round breach is at its authored location, not an arbitrary circular cut at any coordinate. Other planks fall visually for 0.7 seconds and disappear; their collider opens immediately. Hull, lower bottom, mast and cannon mounts are not destructible. Presets preserve their pre-cut static collision geometry and wood materials.

### The Grinder

Same population rules as Boxing Ring: Solo 2-8 (odd allowed); Duo 6/8 (three/four complete pairs); Teams 2/4/6/8 (two balanced opposing groups). Separate Duo-three, Duo-four and Team spawn arrays avoid the central pit.

Only Rotor_01/02/03_Pivot rotates around its authored local Z axle at 90/-90/90 degrees per second. Kinematic rigidbodies move the existing capsule collision geometry. GrinderMechanism counts real continuous collision contact across all drums; leaving every drum resets the timer to zero. Contact Seconds defaults to 2. Falling below local Y = -2.6 also eliminates, including falling between the drums onto the pit bottom. No ghost/grab effect is added.

### Water Tower

Exactly 6 participants; Solo or three Duo pairs. Solo and Duo markers avoid the tank/skylight; pairs start together in three separated areas. Falling below local Y = -1.6 is outside.

Solo eliminates individually. Duo only eliminates when both partners are outside together; the first falling player stays in the match and can be pulled back. Each pair has an unbreakable joint chain with 12 physical bodies, gravity and environment collisions, length limit 5 m, link mass 0.08, attachment height 0.65. Its steel-link mesh is shared within each chain. Self/owner collisions are ignored to avoid snagging; world collision remains. Chain attachments are disconnected before either character is teleported. Length, mass, count and attachment height are editable. Sudden Death now releases the authored tank pieces as described below.

## Phase, breakaway and glow follow-up

Map creation is deferred until `HandleSpawnRequested`, after the server ends lobby voting and authorizes arena entry. `HandleMatchScheduled` only presents the selected map/mode card; it does not instantiate or activate gameplay geometry. The entry callback loads the selected arena, places all participants, holds their controls/physics and confirms preparation. The separate three-second ready countdown then runs with the map and players present. Only GO releases controls and begins map mechanics/timing. Failed map creation or roster placement cancels entry and restores the lobby without starting this countdown.

- GrinderRails replaces GuardRail_Fixed only at runtime: its old renderer and collider are both disabled. Four straight sides, four links per side, fixed corner anchors; the existing posts remain. BoxingRingRopeLink is reused via a tension-release callback, including strength 84 and break force 2400. Intact strands have no gravity; a severed connection releases gravity for its strand. The linked pieces physically fall, and all bodies freeze on round end. Geometry is prepared once per instance, not rebuilt during hits.
- Map_WaterTower > Timing > Milestones contains water-tower.sudden-death at 60 seconds **after GO**, with a five-second warning. WaterTowerSuddenDeath releases all five existing Rigidbody pieces under SD_BREAKAWAY_PIECES, front panel first, 0.18 seconds apart. A 0.3-second / 0.65-metre outward burst clears the authored seams before dynamic gravity takes over; panel collisions against the fixed tank are ignored, while roof and player collisions remain. Existing compound colliders/materials and the fixed rear shell/cap are retained. Outward speed 5, upward speed 2, debris lifetime 20 seconds are editable on PF_Arena_WaterTower. The event is handled once and reconciled with the map's authoritative Sudden Death flag.
- WaterTowerSpill recreates the Blender preview's four visual proxies: reservoir, spill sheet, roof spread and foam ring. Material M_WaterTower_Spill uses an animated turquoise URP shader. Spread duration defaults to 3.2 seconds, reservoir/stream drain to 8 seconds; the shallow roof pool remains until round end. Four low-poly meshes and one material instance are created per loaded map, with no per-frame mesh allocation, fluid solver, runtime mesh cutting, extra water damage or water colliders. The roof water shader clips the actual skylight opening and outer roof boundary. Effects hide on round end and generated resources are destroyed on map unload.
- PF_Arena_Cauldron > CauldronTiles > Emission Intensity defaults to 14 (HDR). Shared tile material variants have emission enabled but remain black-emissive until touched. Per-tile MaterialPropertyBlock sets the bright emission immediately and during the fall flash. CauldronGlow enables the referenced CauldronBloom profile (intensity 1.1, threshold 1.2) and the existing Main camera's post-processing during this round only, restoring its settings afterward. No per-tile lights or material clones. PC rendering already supports HDR; the existing Mobile low-cost pipeline remains unchanged and does not provide the same HDR glow.
- MatchPhaseHUD is created once under Main's existing canvas. Lobby selection keeps its existing 15-second timer, but no large 3-2-1 banner. At its deadline the server locks the mode and sends MatchPreparationAuthorized; the client places all actors in the map, holds movement/physics/input and confirms preparation. Only then does the server set GameplayStartsAtUtc three seconds ahead. The HUD shows Round N, map name, 3-2-1 while players are already in the map. MatchStartAuthorized releases the hold, shows Go!, begins map mechanics and starts the round deadline/timeline. Cancellation releases the hold and restores lobby actors. The header stays during gameplay/spectating. Standoff appears once when a match that began with more than two opposing sides reaches two (Solo: players, Duo/Team: distinct teams). Sudden Death and other authored phases announce through MilestoneReached; their final-seconds warnings use the same clock. Results continue using the existing winner/draw UI. No HUD or camera is saved into a map scene.

This follow-up was statically compiled and serialized references inspected, without tests or Play Mode. Physics balance, Bloom appearance and HUD layout still require visual verification in a real round.

### Verification and local backups

C# compilation and serialized reference review only; no automated tests or Play Mode. Physical balance and visual timing have not been play-tested. Model/wrapper/map-scene snapshots before these edits are under Blender/Map/<Map>/Backups/BeforeRoundMechanics_20261111 (local, Git-ignored). Obsolete Cauldron/Pirate Ships source spawns were removed after backup; current gameplay spawns remain on the wrappers.

Physical tether reference: [Unity ConfigurableJoint API](https://docs.unity.com/en-us/engine/6000.7/script-reference/unityengine/configurablejoint).
