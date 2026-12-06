# Batch01 implementation — parallel motion experiment, NOT ACCEPTED

## Current outcome

P02 remains unaccepted. The user explicitly authorized separate parallel experimental movement development, without declaring P02 passed. P03–P10 now have partial experimental code: finite joint drives, semantic limb mapping, 22-bone presentation with 72 source-expression correctives, initial balance/soft arms/procedural locomotion, a single-budget jump, independent punch/reach/grab/lift and compliant grip constraints. Stun/knockout interruption and bounded real-contact hit handling are implemented. This is not completion of Phase 10: locomotion, loaded two-hand lifting, structural stability and the complete regression envelope still fail or remain untested. Production acceptance requires the original gates.

Open `Assets/_Project/Scenes/Tests/PawArena_R06_MotionExperimental.unity` for the experiment. WASD requests movement; Space requests one jump; mouse left/right punch independently; hold Q/E to grab and Left Shift to lift. P switches active/passive; R performs an explicit lifecycle reset; I applies a bounded impact; T stuns; K knocks out until reset; F1/F2 toggle diagnostics and mesh/collider views. This is not a production-ready controller. See `Experimental_Motion_Report.md` and the timestamped measurements for failures and test scope. The passive diagnostic remains separate.

The solver evidence below is historical P02 work. It is not a claim that the experimental movement has passed P02.

## Latest isolated comparison

| Candidate | Numeric scenarios | Automatic smoke | Lifecycle | Decision |
| --- | --- | --- | --- | --- |
| PGS 24/8 | 10/18 | Failed | 100/100 | Main baseline still fails |
| TGS 24/8 | 17/18 | 2/2 passed | 100/100 | Diagnostic only; two-character impact fails |
| TGS 32/12 | 14/18 | 2/2 passed | 100/100 | Rejected; increasing iterations regressed behavior |
| TGS 24/8, limit contact distance 5 degrees | 15/18 | 2/2 passed | 100/100 | Not accepted |
| TGS 24/8, angular velocity cap 500 | 16/18 | 2/2 passed | 100/100 | Not accepted |
| TGS 24/8, depenetration cap 2 | 16/18 | Failed | 100/100 | Not accepted |
| TGS 24/8, preprocessing off | 16/18 | 2/2 passed | 100/100 | Not accepted |
| TGS 24/8, rounded torso collider | 13/18 | 2/2 passed | 100/100 | Not accepted |
| TGS 24/8, distal-biased mass | 15/18 | 2/2 passed | 100/100 | Not accepted |
| TGS 24/8, uniform mass (0.8 kg x 15) | 18/18 | 2/2 passed | 100/100 | Promising positional result, angular gate unresolved; single run only |
| TGS 24/8, uniform mass repeat | 18/18 | 2/2 passed | 100/100 | Reproduces both positional pass and angular defects |
| PGS 24/8, uniform mass | 16/18 | Failed | 100/100 | Not accepted |
| TGS 24/8, original mass, sweep CCD | 11/18 | Failed | 100/100 | Rejected; severe instability |
| TGS 24/8, original mass, 100 Hz | 16/18 | 2/2 passed | 100/100 | Not accepted; separate timestep envelope |
| TGS 24/8, original mass, 50 Hz all-joint review | 17/18 | 2/2 passed | 100/100 | Original metrics reproduced; wrist defects exposed |
| TGS 24/8, shoulder cone 85 degrees | 18/18 | 2/2 passed | 100/100 | Not accepted; angular defects remain and reach envelope narrowed |

The 18 scenarios include a no-gravity initialization diagnostic. Passing it is not gravity-test acceptance. All thresholds remain unchanged. Full results, profile hashes, configuration snapshots and logs are retained under `Solver_Comparison`; `Summary.json` indexes the selected results. Seven EditMode regression tests passed at 2026-12-04 23:52:51 UTC. The new test verifies identity relative rest orientation and unit scale required by the angular telemetry. These tests do not certify physics stability. Both 100 Hz timing support and the joint-pair impulse case have now been compiled and exercised in isolated runtime tests.

TGS 24/8 reduced the measured 10 N.s hand-impact anchor error from 419.52 mm to 6.56 mm, but TwoRagdolls reached 31.15 mm against the 30 mm limit. TGS 32/12 reached 45.09 mm for that scenario and failed additional angular-speed/settling-energy conditions. New hinge diagnostics also revealed large transient locked-axis swing. No candidate is promoted, and no tolerance was relaxed.

## Changes and protection

- Added read-only hinge overshoot, locked-axis swing and settled-window telemetry to the existing test harness.
- Ran isolated solver controls and a bounded iteration experiment; added evidence summary and diagnostic checkpoint tooling.
- Main project retains PGS, the original fixed timestep, gravity and layer matrix. No global physics migration performed.
- R06 geometry, source skeleton, weights, UVs, correctives and protected V20 production files are unchanged. `Protection_Verification.json` records 1,260 unchanged files.
- Existing unrelated user changes and staged architecture files were not committed or reset.

## Remaining blocker and next work

Transient angular stability is unresolved, particularly elbow and short-leg chains under impacts. More solver iterations alone are not supported by these results. Production acceptance is blocked. Subsequent user authorization permits parallel experimental muscle/balance/locomotion development in a separate scene; it does not waive acceptance criteria or authorize production replacement.

Uniform-mass run `20261204_233410` is the first 18/18 positional/contact/energy result. It is not a full P02 pass: in HandImpulse, LeftLowerArm locked-axis swing reached 23.1479 degrees and RightLowerArm exceeded its physical lower limit by 27.0591 degrees, both at step 48. HandImpulse peak anchor error remained 24.1832 mm, below the unchanged 30 mm gate. Changing mass allocation therefore materially improved the numeric suite but did not establish anatomically stable hinges. The uniform mass layout is a diagnostic extreme, not a production mass recommendation.

The earlier approval block was resolved after user confirmation. Uniform-mass repeat `20261204_234300` reproduced 18/18, the same peak anchor/twist/locked-swing metrics per scenario, and two passing automatic smoke tests. This verifies repeatability of the observed defects as well as the positional result; it does not resolve the defects.

Additional isolated controls: PGS with uniform mass passed 16/18 and failed automatic smoke; TGS with original masses and sweep CCD passed 11/18 and failed automatic smoke; TGS with original masses at 100 Hz passed 16/18 (2,000 samples per 20-second scenario), while automatic smoke passed. No candidate is promoted. Main project remains original-mass PGS at 50 Hz.

The original-range TGS 50 Hz regression with expanded all-joint twist telemetry (`20261204_235233`) reproduced the earlier 17/18 and all 12 compared existing fields exactly. Newly observed worst all-joint twist violation is 123.2161 degrees at LeftHand in TwoRagdolls. The old hinge-only angular summary could not expose this wrist defect. All-joint twist and hinge locked-swing are diagnostics, not a full three-axis angular acceptance test. Final visual and gameplay acceptance have not been performed.

The predeclared shoulder-cone probe (`20261204_235414`) passed 18/18 with 23.2247 mm peak anchor error but still reached 59.6439 degrees locked swing and 76.5012 degrees all-joint twist violation. Narrowing the cone is not adopted: it neither resolves angular stability nor preserves the unvalidated gameplay reach range. The isolated project has been restored to the original-mass/original-range 50 Hz TGS diagnostic and its corresponding latest-result pointers. Timestamped probe results and configuration snapshots remain archived. Main PGS settings and all protected source assets are unchanged.

`Master_Implementation_Progress.json` records the diagnostic snapshot identifier and downstream status. This snapshot is rollback evidence, not a phase-pass checkpoint. No final animation, visual-deformation or playable-prototype acceptance is claimed.
