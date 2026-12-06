# P02 engineering findings — ongoing, NOT ACCEPTED

## Measured limit convention correction

`Joint_Limit_Sign_Probe.json` was generated in Unity 6000.4.2f1. With an identity bind, child-attached ConfigurableJoint, local axes, swapBodies=false and serialized X bounds 0..105, positive physical torque stopped at 0 degrees and negative torque reached -105 degrees. The probe is only a convention diagnostic with a kinematic parent, not whole-character acceptance.

Architecture JSON limits are interpreted as **physical child-relative** angles. The builder therefore converts to Unity API bounds as `apiLow = -physicalHigh`, `apiHigh = -physicalLow`. The basis, bones, pivot positions, source rest transforms and requested anatomical ranges are unchanged. Hinge telemetry compares physical angles with the inverse-converted bounds. The old raw assignment was incorrect. Prior failed reports are retained, not reclassified.

## Effective runtime solver configuration

Per-Rigidbody solver settings assigned during authoring did not survive prefab serialization. The loaded prefab inventory records 6 position / 1 velocity iteration (project defaults), even though the previous authoring script assigned 8/2 or 24/8. Since runtime02, Awake reapplies profile solver counts, max angular velocity and collider contact offset. Every scenario now validates the **actual runtime** iteration counts. A 24/8 authoring-only report must not be interpreted as a 24/8 simulation.

The effective 24/8 run was 20261204_120059 (10/18 numeric scenarios). Effective 48/16 was 20261204_120242 (8/18); increasing iterations alone did not meet the gate and was not retained. Preprocessing-off (8/18) and reduced angular/depenetration velocity caps (10/18, worse hand-impact drift) also failed. The main candidate is restored to 24/8, preprocessing on, max angular velocity 50 rad/s, max depenetration velocity 10 m/s and sleep threshold 0.005. The global solver, timestep, gravity and collision matrix remain untouched. Preprocessing was investigated using [Unity 6.4 joint stability guidance](https://docs.unity3d.com/6000.4/Documentation/Manual/RagdollStability.html), not assumed to be a universal fix.

## Test harness corrections and limitations

- From 20261204_115914, Drop1m places the lowest collider point exactly 1 m above ground; earlier runs incorrectly used a 1.5 m actor-origin offset. Other scenario thresholds were not relaxed.
- Collision policy is now queried for every real collider pair: 14 adjacent exclusions, 91 enabled nonadjacent self pairs, and no layer-level suppression. Earlier static inventory counts were expectations, not live measurements; fields now explicitly say `expected`.
- Timestamped failing runs remain in this directory. Latest-results JSON is only a convenience pointer.
- Isolated scenes use manual PhysX steps in Play Mode, not the automatic gameplay scheduler. Separate default-scene automatic FixedUpdate smoke tests now run for neutral release and 10 N.s hand impulse (20 s each); these do not replace a full automatic gameplay acceptance suite.
- Hinge violation is diagnostic so far; passing positional metrics alone must not certify angular limits. Angular and locked-axis behavior needs its own acceptance check.

## Neutral collider-fit inspection

Inspected Front, Side, Back and ThreeQuarter rendered from the actual imported R06 mesh and exact primitive dimensions. The translucent mesh is a disposable review material, not a changed source material. Limbs have deliberate pivot gaps; head sphere covers the central skull, not ears/cheeks; the tail has no physical body by design. Short shins use boxes. Foot boxes retain the sole area. Conservative primitive coverage is not full mesh collision fidelity, and neutral fit does not establish folded-joint clearance or deformation acceptance.

Protected-file verification: 1260 baseline files unchanged at this inspection. No R06 mesh, skin weights, UV, source correctives or production V20 files modified.

## Solver comparison, 2026-12-04

An isolated minimal project at `Builds/R06SolverComparison` uses the copied main candidate prefab, profile and runtime. This is a numerical diagnostic, not a production migration. Its builder adapter does not generate geometry. Main-project Physics Settings remain PGS.

With 24/8 body iterations, TGS run `20261204_131325` passed 17/18 positional/contact/energy scenarios plus 100 lifecycle cycles; automatic neutral and hand-impulse smoke tests passed. `TwoRagdolls` still failed: peak anchor drift 0.03114619 m exceeds the unchanged 0.03 m gate. `Drop1m` was only narrowly below the gate (0.02993313 m). Hinge overshoot reached 33.2339 degrees, which requires further angular investigation; no angular pass is inferred from positional results.

The PGS control in the same minimal project (`20261204_131735`) reproduced 10/18 and the main baseline's 0.4195178 m hand-impact drift. TGS reduced that particular metric to 0.0065576 m. This supports solver choice as a material contributor, not proof of complete ragdoll stability. Frozen run copies and settings are in `Solver_Comparison`.

Five EditMode tests passed (`EditMode_Results.xml`). They verify static structure/configuration contracts, not runtime stability or visual deformation.

The test harness now additionally records settled hinge overshoot and locked-axis swing, including the joint and step with worst hinge overshoot. These are new read-only diagnostics; old results are not reclassified and existing thresholds are not relaxed. No candidate may be promoted solely because the positional test count improves.

The bounded isolated TGS 32/12 experiment (`20261204_131922`) regressed to 14/18 and is **rejected**. PelvisImpulse and SequentialImpacts failed the settling-energy condition; HandImpulse reached 520.50 rad/s (ceiling 500); TwoRagdolls reached 45.09 mm anchor drift and 626.39 rad/s. The two automatic smoke tests still passed, showing why smoke tests alone are insufficient. Additional diagnostics measured transient locked hinge swing up to 76.18 degrees in SideFall and hinge-limit overshoot up to 51.43 degrees in ResetAfterFall. These are not acceptable evidence of a reliable anatomical hinge, despite small settled errors. Increasing iterations is not a monotonic solution.

Next engineering work is isolated investigation of transient angular constraint behavior (especially elbow/short-leg chains), including recorded poses/contact context and verification of joint reference frames. Do not change global production solver settings or increase the acceptance envelope to conceal these failures. P03–P10 remain blocked by the P02 gate; no production migration or complete playable-prototype claim is made.

## Follow-up isolated diagnostics, 2026-12-04 23:19–23:35 UTC

Each candidate starts from original geometry, mass layout and safety settings except the single named change; all use TGS 24/8, 50 Hz, total 12 kg. Archived results are independent experiments, not cumulative patches. Contact-distance 5 degrees passed 15/18, angular cap 500 passed 16/18, depenetration cap 2 passed 16/18, preprocessing off passed 16/18, rounded torso passed 13/18, distal-biased mass passed 15/18. None is promoted. Contact distance zero uses the engine default, not necessarily zero anticipation.

Read-only per-tick joint and contact CSV recording was added. The contact listener must be a runtime-assembly MonoBehaviour guarded by UNITY_EDITOR; an initial editor-assembly attachment attempt aborted before producing valid depenetration-candidate results. The corrected retry is the archived result. A new attachment regression test brought EditMode tests to 6/6 at 23:31:20 UTC.

The isolated two-body joint-frame probe at `232428` retained actual automatic collider inertia and tested 14 joints, two actor orientations and three small-torque loads (84 rows). Maximum locked swing was about 0.095 degrees. This weak-load, no-contact diagnostic does not prove full-range or collision stability. The earlier `232317` probe had colliders disabled and unit inertia: retain it as INVALID FOR ANATOMICAL-INERTIA conclusions, not supporting evidence. The subsequently added 10 N.s pair impulse case is not executed or compiled yet.

The depenetration-2 contact trace recorded large self-contact impulses (for example LeftLowerArm/UpperTorso around 115 N.s). This is correlation with instability, not a proven cause. Do not remove self-collision or redesign protected geometry based only on these traces. Mirrored callbacks record a contact on both bodies; do not sum both as separate physical impulses.

Uniform mass (0.8 kg per body, 15 bodies) run `20261204_233410`, profile hash `37f7cf5c74fa0205aecb83f22bb9a70c`, passed all 18 existing numeric scenarios and 100 lifecycle cycles. The following automatic run `20261204_233421` passed both smoke tests. Automatic inertia was recomputed; no custom inertia or joint mass scaling was introduced. This comparison is required by the provisional mass-layout design, but equal mass is not accepted as an anatomical/gameplay choice.

The same run still exposes transient angular failure: HandImpulse step 48 has LeftLowerArm swing 23.147932 degrees off its locked axis (anchor error 10.6183 mm), and RightLowerArm twist -27.059082 degrees against its physical range 0..120 degrees. These are different joints; `worstHingeJoint` in the scenario JSON identifies worst twist violation, not worst locked swing. Full HandImpulse peak anchor error is 24.1832 mm. TwoRagdolls peak anchor error is 5.6403 mm but transient hinge overshoot is still 14.5688 degrees. Small settled values cannot erase these transient excursions.

Repeat execution was blocked before launch by the execution approval service's usage limit. No second uniform run or PGS uniform control exists. Optional 100 Hz harness timing support and its predeclared envelope are prepared but not run, and were added after the latest passing EditMode test. They require compilation and a default-50-Hz regression before use. No source animation or production model changes were made.

## Resumed verification after approval, 2026-12-04 23:43 UTC onward

This section supersedes the execution-block status above; historical observations are retained.

- Uniform TGS repeat `20261204_234300` reproduced 18/18, matching per-scenario peak anchor, hinge overshoot and locked-swing values exactly. Automatic smoke passed again. These are two reproducible numerical runs, not P02 acceptance.
- PGS uniform control `20261204_234427`: 16/18; HandImpulse and HeadImpulse fail anchor limits, automatic smoke fails. Same 0.8 kg x 15 layout does not fix the main solver's positional stability.
- Original-mass TGS sweep CCD `20261204_234558`: 11/18; peak anchor error 2.8021 m and angular speed 12,571 rad/s. Rejected. This test changes detection mode only; it is not evidence that switching CCD is universally beneficial. Unity documents possible false contacts for [speculative CCD](https://docs.unity3d.com/6000.4/Documentation/Manual/speculative-ccd.html), but [sweep CCD](https://docs.unity3d.com/6000.4/Documentation/Manual/sweep-based-ccd.html) does not cover purely rotational sweeps. Neither a discrete pass count nor this comparison proves continuous collision safety.
- Original-mass TGS 100 Hz `20261204_234731`: 16/18, all scenarios observed for 2,000 steps over 20 seconds. HandImpulse fails anchor and angular-speed gates; HeadImpulse fails angular-speed gate. Peak hinge overshoot 51.5099 degrees, locked swing 65.9772 degrees. Automatic smoke at 100 Hz passes. Higher frequency alone is not a solution. The original time-based windows and impulse magnitudes remain unchanged.
- Corrected pair probe `20261204_234944`: 112 rows including 28 cases with 10 N.s impulses. Peak anchor error 4.2118 mm, peak hinge locked swing 5.5713 degrees. Shoulder twist excursions also occur in small-torque, no-gravity/no-contact pairs (up to 114.8756 degrees beyond the selected twist bound). Do not infer that all joints are correct from the earlier small locked-hinge number.
- TGS whole-chain contact diagnostic: with no contacts AND no gravity, the 10 N.s case reaches 1.255 m anchor error and severe angular instability; the 1 N.s case is much smaller. This establishes that contact is not required for an unstable response in this fixture. Gravity also changes between diagnostic branches, so it is NOT a clean measurement of the contact-only contribution. The diagnostic pass flag includes penetration metrics even when response is disabled; it must not be used for acceptance.

Expanded the full-suite read-only angular telemetry to record X twist violation for every limited-X joint and the joint/step responsible for worst locked-hinge swing. Existing pass predicates and thresholds remain unchanged. This is still not full elliptical Y/Z cone validation. Seven EditMode tests passed at `2026-12-04 23:52:51Z`, including a fixture guard for identity relative rest orientations and unit scale.

Original-mass/original-range TGS 50 Hz regression `20261204_235233` reproduced 17/18. Comparison with the archived original TGS 24/8 run found zero differences in scenario, pass, sample count, peak/settled anchors, settled penetration, linear/angular speeds, both energy means and hinge overshoot. Added telemetry exposed all-joint twist violations up to 123.2161 degrees at LeftHand (TwoRagdolls step 126), 119.7418 degrees at RightHand (Drop1m), and 116.8547 degrees at LeftHand (HandImpulse). This is a previously unreported wrist problem, not proof that the read-only telemetry changed simulation behavior.

Do not blame or alter the protected source mesh/skin/animation to conceal these physics-constraint defects. Next diagnosis must account for multi-axis joint limits and inertia under high impulse, not only elbow hinge alignment. A separate, predeclared 85-degree shoulder-cone probe is diagnostic only and cannot authorize narrowing the gameplay reach envelope.

Shoulder-cone probe `20261204_235414` passed 18/18 positional/contact/energy scenarios and both automatic smoke tests, with peak anchor 23.2247 mm. It still recorded hinge overshoot 28.1378 degrees, locked swing 59.6439 degrees and all-joint twist violation 76.5012 degrees. It is NOT accepted or promoted. Original 110-degree cone, original masses and 50 Hz have been restored in the isolated project with matching baseline-result pointers; timestamped probe evidence remains immutable. No production physics settings changed.
