# Structural stabilization experiments — frozen before execution

The starting snapshot is `MOTION_EXPERIMENTAL_NOT_ACCEPTED_20261205_075326` (704 files). Protected assets: 1,260 SHA-256 matches. Prior failed measurements remain historical evidence.

The first experiment runs the existing 18 P02 fixtures at 50 Hz for 20 seconds each on the actual Paw Arena project. The no-gravity row remains diagnostic. Thresholds are unchanged: bind <=0.1 mm; peak <=30 mm; last-five-second anchor <=10 mm; settled penetration <=10 mm; no enabled pair >20 mm continuously for 0.5 seconds; finite bodies; original velocity and settling-energy checks. Angular results are measured separately and are not covered by the historical `passed` predicate.

Five candidates change one related variable group on disposable instances:

1. Baseline: actual current prefab/profile and production PGS settings.
2. LimitContact10: 10-degree angular-limit contact distance; hard angle range unchanged. Hypothesis: earlier limit response reduces overshoot at 50 Hz.
3. DisablePreprocessing: only joint preprocessing off. Hypothesis: contact/limit conflict is amplified by preprocessing.
4. InertiaFloor012: principal inertia floor `mass * (0.12 m)^2`; original mass, COM and geometry remain. Hypothesis: small distal inertia amplifies whole-chain angular response.
5. InertiaFloor018: the same controlled inertia experiment at 0.18 m radius of gyration. Artificial mass properties must not be promoted without physical rationale and motion/impact regression.

No projection, hidden support, velocity reset, gravity change, collision waiver, solver-type change or global timestep change is permitted by this experiment. ResetAfterFall resets poses but preserves candidate instance settings. Candidate pass counts are diagnostics, not phase acceptance; lifecycle, full angular-envelope and visual validation remain required.

For HandImpulse, Drop1m, SideFall and TwoRagdolls, save all-joint windows +/-10 samples around first 30 mm breach and worst anchor event. Log actual/desired relative rotation, logical-envelope angular distance, both anchors, velocity, angular velocity, mass/inertia, drive budgets, reaction force/torque and actor commands. Contact CSV is correlated by step and body index. PD saturation is an estimate; joint currentTorque is not a measurement of drive torque alone.

Basis: [PhysX joints](https://nvidia-omniverse.github.io/PhysX/physx/5.4.0/docs/Joints.html) and [PhysX stability guidance](https://nvidia-omniverse.github.io/PhysX/physx/5.3.1/docs/BestPractices.html). These motivate sensitivity experiments; they do not establish which cause applies to R06.

## Follow-up: angular integration envelope

Frozen after the first comparison and before follow-up execution. All four first-pass variants are rejected: each worsens peak separation relative to baseline. The baseline hand peak has approximately 191 rad/s post-solver angular speed and 94-degree logical-limit violation at the wrist. Increasing distal inertia did not solve the whole-chain problem.

Compare only the Rigidbody maximum angular velocity at 7, 12 and 20 rad/s, against the original 50 rad/s baseline. These correspond to pre-solver angular increments of approximately 8, 14 and 23 degrees per 20 ms step, instead of 57 degrees. The engine applies its cap before simulation; post-solver velocity may exceed it. This tests integration/linearization sensitivity. It is not a per-tick user velocity overwrite, a new solver, or an acceptance waiver. Preserve all 18 fixtures, original mass/inertia/limits/contact policy and per-body 24/8 iterations. Motion and impact behavior must be regressed before adopting any cap.

## Follow-up: explicit projection fallback

All three angular-cap candidates also fail and worsen peak separation. Before execution, declare two disposable diagnostic variants: PositionAndRotation projection at 20 mm or 10 mm distance and 5 degrees angle, otherwise original configuration. This exception applies only to these named experiments; the original no-projection baseline and prefab remain unchanged. It tests whether constraint drift can be arrested before catastrophic growth, not whether a low post-projection anchor metric proves correctness.

Native projection frequency/magnitude is not exposed by the Unity API. The trace additionally records positional integration residual (position delta minus final velocity times timestep). Solver/contact velocity changes also contribute, so it must not be reported as a direct projection measurement. A projection candidate requires angular/contact/energy and continuous visual/momentum validation; numerical anchor PASS alone cannot promote it. Historical failed tests remain failed.

## Angular constraint isolation — explicitly non-acceptance fixtures

Projection10mm passes the old positional predicate but retains 113.86 degrees maximum twist violation, so it is rejected for promotion. Before further tuning, isolate angular constraints on the original non-projected rig: (a) free shoulder angular axes only, (b) free wrist angular axes only, (c) free all angular axes. Run HandImpulse, Drop1m, SideFall and TwoRagdolls with unchanged contacts, impulses, mass and translation locks. These configurations intentionally lack anatomical angular constraints and cannot pass Phase 02, even if their positional numbers improve. Compare to the identical original baseline scenarios. This tests angular-limit/translation coupling and localizes the responsible region; it is not a new playable rig design.

## Contact/gravity causality at the impulse boundary

The free-angular experiment still fails HandImpulse, so angular limits alone do not explain the separation. Earlier no-contact tests also disabled gravity from initialization, confounding the comparison. Freeze four diagnostic conditions before execution: baseline; disable contact detection only; disable gravity only; disable both. Each follows the unchanged baseline through completed step 19; the intervention occurs immediately before the same 10 N.s hand impulse at step 20. All mass, inertia, joints and drive settings remain identical. Compare the first failing step and near-event windows, not only a 20-second maximum (the no-contact rig can fall through the floor). These three interventions violate normal gameplay conditions and are never acceptance candidates. No production settings or prefab edits are permitted. The original collision-policy field checks pair exclusions at initialization; it must not be read as proof of collision participation after an intervention.
