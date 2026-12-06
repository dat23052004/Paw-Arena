# Phase 02 root cause resolution

The retained HeavyExtremities reference achieves **18/18 whole-rig positional/penetration/energy scenarios**, **100/100 lifecycle cycles**, zero nonfinite transforms, all dynamic bodies and zero drive budgets. Peak anchor separation is **29.057 mm**, below the unchanged 30 mm gate. The original coordinator baseline remains 10/18 with 419.518 mm HandImpulse. **Phase 02 is not accepted**: angular violations and 13 positional failures in the incremental pair/chain fixtures remain, so no recovery setting has been integrated into CharacterSimulation or promoted downstream.

Actual deliverable: [Assets/_Project/Prefabs/Characters/Cat/R06/PhysicsFirst/Recovery/PF_R06_HeavyExtremities.prefab](../../../../../Assets/_Project/Prefabs/Characters/Cat/R06/PhysicsFirst/Recovery/PF_R06_HeavyExtremities.prefab). This is a saved pure-PhysX diagnostic prefab: 15 bodies, 14 structural joints, 15 unchanged primitives; independent physical hands. Head 1.44kg, hands 1.2kg each, the other 12 bodies .68kg each; total 12kg. PGS, 24/8 per-body iterations, 20ms timestep, original damping/CCD/sleep settings, no projection and no artificial inertia override. Automatic collider-derived inertia changes with mass.

## Causal conclusions

- **CONFIRMED ROOT CAUSE — configuration scope:** the baseline structural configuration is sufficient to fail without any runtime orchestration. A two-body lower-arm/hand fixture with dynamic parent and actual off-centre pivots separates 520.832mm at the 10N.s impulse. Full clean reconstruction also fails. Removing CharacterSimulation therefore does not repair the structural problem. Mass distribution is a confirmed causal contributor: changing masses alone, holding geometry, gravity, constraints, timestep and solver constant, changes the full reference from positional failure to 18/18.
- **CONTRIBUTING FACTOR:** the original .24kg hand receives an uncoupled 41.667m/s velocity increment from 10N.s. Original HandImpulse first violates LeftLowerArm/LeftHand at tick20; LeftHand peaks at tick26. The recorded sharp angular response and small distal inertia matter; an isolated 4x inertia experiment reduces the pair error from 520.832mm to 200.31mm but worsens whole-rig outcomes. No blanket inertia override was adopted.
- **CONTRIBUTING FACTOR:** timestep and iterative convergence are coupled with the rest of the rig. The isolated pair improves to 1.92mm at 1ms; the full rig can become much worse at smaller steps. Higher iterations alone do not solve the first large impulse. TGS often improves separation while leaving severe angular errors. It is not a validated fix.
- **HYPOTHESIS:** large angular integration increments and nonlinear constraint linearization amplify the first impulse, followed by contact/limit coupling in full chains. Native intermediate solver states are not exposed, so a unique internal PhysX mechanism is not claimed.
- **NOT VERIFIED:** the exact cause of the remaining angular errors and the exact correspondence between the logical cone estimator and native cone implementation. Inverted-frame estimates are retained separately. Locked-axis swing and twist violations remain independently visible; no angular PASS is inferred from anchor PASS.
- The earlier contact/gravity interventions preserved the trajectory up to tick20 and still failed immediately. Those inputs are not necessary for that initial HandImpulse failure. They can affect later evolution. The 41.287mm automatic-motion peak belongs to another fixture and is not used as a before/after comparison here.

All eight original failures have fresh traces, initial penetration measurements, per-joint first/worst ticks and durations, actual masses/inertias, zero drive caps and nearby contact impulses in [Failed_Scenario_Resolution_Matrix.json](Failed_Scenario_Resolution_Matrix.json). PelvisImpulse and TorsoImpulse failed the settled 10mm criterion; their first failure is measured against that criterion rather than falsely reporting no failure because the peak stayed below 30mm.

| Original failed scenario | Before peak mm | Candidate peak mm | Candidate worst joint | Positional result |
|---|---:|---:|---|---|
| SideFall | 65.659 | 25.901 | RightHand | PASS |
| Drop1m | 57.557 | 27.343 | UpperTorso | PASS |
| PelvisImpulse | 22.284 | 12.921 | RightUpperArm | PASS |
| TorsoImpulse | 21.973 | 25.703 | UpperTorso | PASS |
| HandImpulse | 419.518 | 27.560 | LeftHand | PASS |
| HeadImpulse | 38.044 | 23.842 | RightUpperArm | PASS |
| TwoRagdolls | 57.671 | 29.057 | Head | PASS |
| ResetAfterFall | 73.362 | 27.204 | UpperTorso | PASS |

## Reconstruction and comparisons

The independent builder uses only dynamic Rigidbody, primitive colliders and ConfigurableJoint. Measurement listeners are read-only. Body poses are written only during initial setup and the explicitly defined reset, never for support. The reconstruction covers every anatomical pair, central chain, one leg, both legs, one arm, full15 and two actors. Newly failing chains are isolated before diagnostic continuation; no level is promoted while angular acceptance fails.

The selected mass distribution does not repair every smaller topology: 13 pair/chain scenarios still fail positional criteria, including the central chain and one-arm incremental level. A fixed 10N.s load has a larger effect on these smaller total masses. They remain recorded failures; they are not reclassified as passes or silently omitted because the full rig passes. The incremental report lists each exact scenario and joint.

Clean15, ShortLeg13 (LowerLeg+Foot compound per side) and Reduced11 (also central-body merging) all preserve independent hands and all 15 collision shapes. The final raw [comparison](Physics_Candidate_Comparison.json) supersedes the first exploratory run: that early fixture retained inert zero-stiffness default force caps and was never eligible for acceptance. The final fixture explicitly zeros all six drives and validates dynamic/ownership invariants. The initial pair floor was finite 40m, so later energy growth could include leaving that floor; the final pair/chain fixture uses 2000m. The mandatory 18 full-rig definitions keep their 40m floor and unchanged loads/sampling.

ShortLeg13 removes ankle articulation, increases lower-segment mass/inertia and requires a fixed ankle bind mapping for two original visual foot bones. It does not establish viable stepping. Reduced11 additionally removes torso/head articulation and is unsuitable for current posture control without redesign. Neither was promoted. All layouts retain future hand contact capability in principle; character grip loops were not tested. CPU timing includes managed measurements and is not a gameplay profiler benchmark.

Controlled rows cover body ordering, angular freedom, limit spring/damping and contact distance, linear locked versus limited constraints, self collision removal, mass distribution/scales, inertia, per-body position/velocity iterations, preprocessing, CCD, coordinate rebasing, timestep, TGS and projection. Projection improves anchor figures but leaves major angular violations; its collision/momentum artifacts were not fully certified and it was rejected. No global solver setting remains changed; the original DynamicsManager hash is restored.

The [experiment index](Physics_Experiment_Index.json) links the raw runs and includes layout/mapping/physics-cost tradeoffs. A final 70-scenario angular follow-up (Recovery_20261205_165936) tested the retained masses with 5/10/20ms steps, targeted 64-iteration endpoints, 10-degree limit contact distance, body swapping and preprocessing changes under both PGS and TGS. None eliminated angular failures. PGS10ms developed a 278.74mm two-actor peak; PGS5ms still failed one of five positional scenarios. Several TGS variants improved anchors while exceeding 80 degrees of angular violation. These were rejected. One earlier attempt aborted on a report-file lock; its partial row is marked ineligible and is not used as a completed run.

Reproduction: launch Unity 6000.4.2f1 on this project with -batchmode -executeMethod PawArena.Editor.PhysicsFirst.R06FoundationRecovery.RunBatch -r06RecoveryFinal -r06CandidateVariant HeavyExtremities. The method enters PlayMode, runs the local scenes, restores solver settings and exits itself. Use -r06RecoveryAngular for the focused follow-up; these diagnostics never enable locomotion or muscles.

## Remaining angular gate

| Scenario | Worst logical-limit joint | Peak violation degrees | Settled maximum degrees |
|---|---|---:|---:|
| SequentialImpacts | RightUpperLeg | 27.520 | 14.178 |
| WallImpact | RightUpperLeg | 27.520 | 9.745 |
| TorsoImpulse | RightUpperLeg | 27.520 | 2.400 |
| HandImpulse | LeftHand | 27.105 | 0.954 |
| SideFall | RightHand | 24.540 | 9.325 |

Maximum locked-axis swing is 13.630 degrees. The final trace captures the hip peak at SequentialImpacts tick20 (RightUpperLeg relative to Pelvis): 27.520deg logical violation while the anchors are only 3.542mm apart, with zero drive and no projection. The largest locked swing is LeftLowerArm in SideFall at tick29: 13.630deg. The angular worst windows and all per-joint maxima/ticks are retained alongside the anchor windows. No approved numerical angular overshoot tolerance was found in the existing acceptance contract; no new tolerance is invented to convert these observations into PASS. The positional margin is also less than 1mm in the worst scenario. **The saved candidate is a substantial physical improvement, not an accepted active-ragdoll foundation.**

Fresh verification: EditMode 33/33, corrective parity 19/19, protected assets 1260/1260. Main-project automatic gameplay, visual/input and character-to-character validation are not substituted by the local reference. Existing Run evidence remains historical at 0.110575m/s versus .8m/s; P10 remains incomplete.

NVIDIA documents solver convergence, mass scaling and their physical trade-offs in [PhysX joint documentation](https://nvidia-omniverse.github.io/PhysX/physx/5.4.0/docs/Joints.html). This guidance motivated controlled experiments; the Unity 6000.4.2f1 measurements above determine the conclusions, not an assumption that a newer SDK's implementation matches Unity.
