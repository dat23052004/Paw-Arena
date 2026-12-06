# R06 parallel motion experiment — NOT ACCEPTED

## Authorization and scope

The user explicitly permitted experimental movement development in a separate scene while P02 passive joint defects remain unresolved. No production cutover or acceptance waiver was requested or performed. The source R06 mesh, skeleton, weights, UVs, corrective shapes and V20 production assets remain protected.

Scene: `Assets/_Project/Scenes/Tests/PawArena_R06_MotionExperimental.unity`.

- WASD: movement intent; Space: one jump request.
- P: active/passive; R: explicit spawn/reset transaction; I: bounded external impulse.
- F1: diagnostics; F2: visual mesh versus physical primitives.
- Mouse left/right: independent punch; hold Q/E: left/right grab; hold Left Shift: lift.
- T: 0.5-second stun; K: knockout until explicit R reset. These are diagnostic commands, not a production damage system.

## Implemented, not accepted

- Finite stiffness/damping/torque budgets with activation ramp, joint-space target conversion, target slew and logical-limit clamping. The coordinator remains the sole runtime physics writer.
- Semantic body-name mapping with verified arm/leg parent chains. The serialized order is left arm, left leg, right arm, right leg, not both arms followed by both legs. An initial implementation assumed the wrong order; it was corrected and regression-tested. The early `045656` and `045854` measurements must not be treated as valid semantic locomotion evidence.
- Actual foot-contact feedback, planar center-of-mass assistance and bounded orientation torque. There is no vertical support force, hidden kinematic root, ordinary transform teleport or infinite-force drive.
- Initial unequal-segment leg IK, alternating stance/swing targets, heading slew, weak arm rest attraction, airborne/landing/falling states.
- One bounded pending jump edge with real-time expiry, consumed once; one total mass-distributed launch impulse. No duplicate root and foot impulse budgets.
- Physical-pose mapping to 22 original visual bones with all 72 source-expression correctives evaluated from actual presented bone rotations. Clavicle/tail still retain local rest transforms. The sandbox disables Animator only on its instance.
- Independent arm state machines, physical-contact-only punch events with per-actor/per-strike deduplication, bounded contact buffers, compliant one/two-hand grip constraints, lift targets, release/break/reset/disable/generation cleanup. Stun cancels actions; knockout requires an explicit reset. Interrupted/broken grips require the grab key to be released before reacquisition.

## December 5 continuation: measured progress, not acceptance

The `Whole_Chain_Drive_20261205_062931.json` experiment improved torso/head posture using finite stiffness/damping changes while retaining the original torque caps. The selected leg-gain-4 candidate measured torso/head deviations about 1.05/1.29 degrees and standing pelvis height about 0.533 m, versus the prior 0.415 m. These are dynamic whole-chain measurements, not source mesh changes.

`Runtime_Corrective_Parity.json` passes 19 checks: 18 recorded Blender pose/activation goldens plus return-to-neutral. Maximum activation error is below 0.000001; maximum CPU-skinned position difference from the previous source-driven Unity probes is below 0.000001 m. This does not yet cover dense driver knots, Euler branch continuity, all animation clips or full visual acceptance.

`EditMode_Actions_20261205.xml` records the selected unit/regression suite. Physics scenario reports remain separate; a unit test pass is never used as a runtime phase pass.

The swing-leg IK origin now uses the actual hip position; only the loaded stance leg uses the virtual extension-planning origin. No body position or velocity is overwritten. Gait diagnostics also tested larger target slew rates and wider ankle limits on disposable clones; those variants were not promoted. Larger target slew increased anchor errors and/or tilt, and wider ankles did not establish useful running.

`Automatic_Motion_20261205_064828.json` observed 1,000 consecutive fixed ticks, all bodies dynamic/finite, passive drives zero, one consumed launch and reset clearing jump state. Mean run speed was 0.1106 m/s against the requested 0.8 m/s; maximum anchor separation was 41.29 mm. Both are unresolved failures, not successful locomotion.

Timestamped `Arm_Interaction_*.json` separates spawn-contact lifecycle fixtures from ordinary reach fixtures. Real punch contacts and light-object lift have been observed. Two-hand acquisition is observed, but stable lifting under a 3 kg load is not established. Early `BothLift` uses a wide bar at the initial A-pose hand span; it is a difficult/unreachable hold envelope, not a representative positive two-hand lift test. `ReachBothLift` uses a narrower supported load approached through real contacts. The narrow support and full-width punch support are physical test fixtures, never hidden character support.

Grip separation tolerance is provisional at 60 mm for 1200 N/m total shared stiffness: a 3 kg static load alone implies roughly 24.5 mm deflection before transient motion. Lift target speed is reduced to 0.4 m/s. This tuning does not relax the separate 30 mm structural-joint anchor gate. Break and passive/knockout fixtures exposed structural anchor spikes; those failures remain in the evidence. No phase is accepted on the basis of grip cleanup alone.

The support-contact follow-up `Arm_Interaction_20261205_065421.json` completes 17 fixtures. All retain finite/dynamic state, unchanged object parenting, and eventual grip cleanup. The punch fixture records four actual hit events. `MediumLift` (spawn-contact 3 kg) records 1.56 s of unsupported lifting; this does not certify ordinary reach-to-lift. `ReachBothLift` retains both grips until release and raises its center by 66.8 mm, but records **zero unsupported lift time**: it tilts on the support rather than completing the required lift. `ReachLightLift` records only 0.14 s unsupported. These are explicitly failed sustained-lift observations, not successful lift acceptance.

`Break` now declares a 10 N.s prop impulse, while `Break30Stress` separately retains the earlier 30 N.s stress envelope. A large separation triggers immediate release rather than waiting the full soft-break timer. Structural anchor peaks are still approximately 50 mm at 10 N.s, 140 mm at 30 N.s, and 70 mm in passive/knockout fixtures. These exceed the 30 mm structural gate. Earlier reports retain their original `Break`=30 N.s scope; do not compare the renamed scenarios without their impulse magnitudes.

The first support sensor run (`R06_Actions08_Isolated.log`) failed because Unity cannot attach an Editor-assembly MonoBehaviour. The sensor was moved to a runtime-compatible location and is instantiated only by the disposable test harness. The subsequent `R06_Actions09_Isolated.log` completed without that error. No production prefab contains this test sensor.

The isolated editor occasionally reports a `UnityEditor.Search.SearchDatabase.EnumerateAll` startup exception. The affected logs are retained; do not describe those runs as exception-free. The runtime measurement reports still completed. Main project interactive Play Mode and production compilation have not been certified by this isolated test project.

## Measured problems — do not hide with source mesh edits

The five manually stepped 20-second scenarios cover standing, run/stop/turn, jump, passive toggle and impact. The motion05 run `Experimental_Motion_20261205_055126.json` retained all 15 dynamic bodies and finite state. It measured one accepted jump and approximately 0.316 m center-of-mass rise. Standing pelvis tilt peaked at 2.88 degrees, but the pelvis settled at 0.415 m versus approximately 0.568 m initially. This is not satisfactory standing posture.

Small pelvis tilt is not whole-body posture acceptance: CPU-baked images and physical body pose snapshots expose forward collapse of the torso and head. The run/stop/turn state machine transitions, but movement speed and natural foot mechanics remain unsatisfactory. The automatic run `Automatic_Motion_20261205_055510.json` measured only 0.028 m/s mean planar movement during a commanded 0.8 m/s interval and 36.68 mm maximum anchor separation. Do not label it successful running.

That first automatic report recorded `passiveDrivesZero=false` because a float-time window included the reset tick near 12 seconds. The harness was corrected to use exact integer tick boundaries and rerun; the original report is retained, not relabelled. The later automatic report is the applicable lifecycle measurement.

The corrected automatic rerun `Automatic_Motion_20261205_055859.json` observed 1,000 consecutive fixed ticks with zero missed ticks, all bodies dynamic, finite state, zero passive drive budgets, one consumed/accepted jump, and reset clearing the jump counters. It reproduced the same poor movement speed and 36.68 mm anchor peak; lifecycle success is not locomotion acceptance.

`Muscle_Drive_Probe_20261205_055857.json` tested copied torso/head joints without gravity or contact, using one kinematic support only in the disposable diagnostic. With finite force-mode drives, a 20-degree initial offset reduced to 0.745 degrees for torso and 0 for head after three seconds. Acceleration-mode diagnostic variants reached zero. This shows the copied drives can respond in isolation; it does NOT justify switching the production drive mode or blaming the source mesh. Whole-chain load, target/support interaction and angular constraints remain to be resolved.

## Evidence interpretation

- `Experimental_Motion_*.json`: actual local PhysicsScene stepping; not keyboard/render-rate or complete phase acceptance. `uprightThroughout` means only pelvis tilt stayed below 60 degrees, not correct posture or balance.
- `Automatic_Motion_*.json`: normal automatic FixedUpdate on the default PhysicsScene, including jump deduplication, passive switch and explicit reset.
- `Motion_EditMode_Final.xml`: selected static/math/regression tests only; this cannot establish motion quality.
- Captures before `Motion_Captures_20261205_055506` did not force a CPU skin update and may show a cached earlier pose during many physics steps within one render frame. They are retained for traceability but are NOT authoritative pose evidence. Later captures use a disposable CPU-baked mesh. `Motion_Captures_20261205_055700` additionally samples Rigidbody poses directly and records per-body position, rotation, desired orientation and drive budgets alongside each PNG.
- Screenshots are diagnostic renders of the original material, not an approved final look. No skin or geometry was modified to improve the screenshots.

## Remaining work

1. Resolve torso/head and lower-body control response, retaining actual-pose diagnostics and finite budgets. Improve standing height and real step progression before calling locomotion usable.
2. Continue P02 angular/constraint validation independently; no passive gate is waived.
3. Expand source-equivalent corrective validation to branch continuity, dense driver coverage, clavicle behavior and visual deformation acceptance.
4. Complete ordinary reach, stable medium/two-hand load lifting, global interruptions and basic action combinations. Code exists; the required runtime envelope has not passed.
5. Full movement, contact, slope/platform, lifecycle, input sequencing and multi-actor performance acceptance remains outstanding. No animation clips were edited in this work.
