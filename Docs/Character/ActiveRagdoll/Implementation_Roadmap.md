# Implementation roadmap

No phase implementation is claimed complete by this architecture package. Phase02 is next; no production actor switch.

| Phase | Work | Inputs | Deliverable | Acceptance |
|---|---|---|---|---|
| 02 | Passive physics rig | construction profiles, frame contract, anatomy | candidate 15 bodies / 14 joints, no drives, primitive colliders, local collision pairs, lifecycle reset | 15/14 tree; anchor and collider fit; stable passive drop/impulse; no source change |
| 03 | Joint targets and muscles | Phase02 + conversion spike | finite drives, gains, ramps and diagnostics | direction/neutral/mirror/parent rotation pass; bounded energy/saturation |
| 04 | Mapping and corrective parity | Phase03 + source driver/basis evidence | 22-bone actual pose mapper + 72 evaluator + clavicle decision | golden activation/geometry parity; visual seam and compression review |
| 05 | Standing and balance | Phase04 + contact feedback | support detector, bounded upright and velocity assistance | support/COM/slip/fall/impact tests |
| 06 | Soft arms | Phase05 | passive/soft/medium/strong comparison | natural lag and damping without kinematic tracking |
| 07 | Procedural Run | Phase05/06 | one continuous gait, start/stop/turn/strafe | speed/foot slip/support consistency |
| 08 | Procedural Jump | Phase07 | one-shot launch, flight, compliant landing | no duplicated impulse; support and moving platform tests |
| 09 | Independent arm actions | Phase06/08 | per-arm punch/reach/recovery + contact hits | run-left-grab-right-punch and hit dedup |
| 10 | Physical Grip and Lift | Phase09 | compliant hand constraints, loops and cleanup | two-hand same object; heavy object failure; break/release |
| 11 | Combined actions | Phase10 | parallel state arbitration stress suite | all compatibility combinations and global overrides |
| 12 | Motion/visual polish | Phase11 | tuning only within approved envelopes | human front/side/back/3quarter video review + quantitative budgets |
| 13 | Gameplay migration | Phase12 | player/bot/camera/map/combat adapters | full lobby/match/ring-out/respawn regression; old factory fallback |
| 14 | Skin/cosmetic migration | Phase13 | versioned R06 materials/gear/detail catalog | equip/save/load/preview and bindpose/clipping validation |
| 15 | Network authority | Phase10 contracts; Phase14 integration | selected transport adapter and authoritative islands | latency/loss/reconnect/grip ownership tests |
| 16 | Production cutover | Phase13/14/15 or explicit offline release scope | staged factory switch and rollback rehearsal | approved gameplay/visual/performance/network gates; no legacy deletion |
