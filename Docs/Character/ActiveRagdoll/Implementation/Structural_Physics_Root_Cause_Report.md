# R06 structural investigation — unresolved foundation gate

The final current configuration remains the original 12 kg Balanced15 profile, PGS, 24/8 per-body iterations, 50 Hz, gravity and original collision pairs. No experimental projection, inertia, angular-limit or collision override was saved to a prefab. Source assets and production settings remain protected.

## Verified defect fixed in code

Serialized body/collider/joint arrays were treated as semantic order. CharacterSimulation now resolves bodies by actual ID, colliders by attached Rigidbody and joints by actual child/parent. It rejects missing/duplicate bindings, wrong chains, extra colliders/constraints and non-unit physical scale. The anchor diagnostic uses each joint's actual attached body rather than the next body-array element. Invalid runtime bindings disable the simulation with a specific error.

Five regression tests cover shuffled arrays, wrong limb parent, duplicate body reference, an untracked collider and an extra constraint type. The main-project EditMode suite passes 33/33. The current correctly ordered prefab reproduces its prior physics results, so this defensive fix does **not** explain or cure its instability.

## First failure and worst event

Authoritative final passive run: `Stabilization_20261205_114804/Structural_Comparison.json`. Its HandImpulse event JSON and contact CSV contain completed-step windows for all 14 joints. CSV body indices are linked from each joint sample; actor IDs distinguish two-character fixtures. The impulse is 10 N.s applied once to LeftHand at step 20, after 0.4 seconds of normal passive simulation.

- Before the impulse, LeftUpperArm/LeftLowerArm/LeftHand anchor errors are approximately 0.18/0.83/1.10 mm.
- At completed step 20, LeftLowerArm and LeftHand both first exceed 30 mm: approximately 139.33 and 314.60 mm. The first failure is simultaneous at the available 20 ms sampling resolution. Array order cannot establish within-step causality.
- Worst anchor: LeftHand, step 26, 419.518 mm. The wrist has approximately 191 rad/s post-solver angular speed and 94 degrees distance to the logical angular envelope.
- All muscle budgets, motor requests and balance requests are zero. All bodies are dynamic. This failure exists in passive structure independently of active muscle control.
- A hand/lower-leg contact impulse is present at the first event, but coincidence alone does not prove it caused failure.

## Controlled interventions

All contracts were recorded before their respective experiments in `Stabilization_Experiment_Contract.md`. Each comparison uses disposable runtime instances; original failed evidence remains available.

| Experiment | Original positional/contact predicate | Worst anchor | Decision |
|---|---:|---:|---|
| Original baseline | 10/18 | 419.5 mm | FAIL |
| Angular limit contact distance 10 degrees | 8/18 | 896.5 mm | Reject |
| Preprocessing disabled | 8/18 | 1330.9 mm | Reject |
| Inertia floor, radius 0.12 m | 11/18 | 724.6 mm | Reject |
| Inertia floor, radius 0.18 m | 12/18 | 3814.4 mm | Reject |
| Angular speed cap 7 / 12 / 20 rad/s | 9/18, 8/18, 10/18 | 949.9 / 1415.2 / 716.3 mm | Reject |
| Native projection 20 mm / 5 degrees | 16/18 | 20.0004 mm | Not accepted; twist violation 79.24 degrees |
| Native projection 10 mm / 5 degrees | 18/18 | 10.0006 mm | Not accepted; twist violation 113.86 degrees |

The historical predicate does not include complete angular acceptance. Projection's 18/18 is therefore not a Phase 02 pass. Native projection frequency and displacement are not exposed by Unity; the recorded integration residual is only an indirect diagnostic and includes solver/contact effects. Momentum preservation and visual snapping were not certified. Projection remains disabled in the actual prefab.

Freeing shoulders, wrists or all angular axes also fails HandImpulse. With all angular axes free, the peak is 534.1 mm. These deliberately non-anatomical fixtures cannot qualify for acceptance; they establish that angular limits are not necessary for the observed positional failure.

## Contact/gravity causality

`Stabilization_20261205_114631` uses identical baseline motion through step 19. It changes only contact detection and/or gravity immediately before the same impulse at step 20.

| Step-20 intervention | First failing step | Maximum anchor at that completed step |
|---|---:|---:|
| None | 20 | 314.599 mm |
| Remove contacts only | 20 | 378.224 mm |
| Remove gravity only | 20 | 316.423 mm |
| Remove both | 20 | 378.224 mm |

Both LeftLowerArm and LeftHand first breach in every condition. Contact and gravity are therefore not necessary causes of this immediate failure under the tested conditions. This replaces the weaker historical comparison that disabled both from initialization. Long-run maxima for no-contact variants are not gameplay comparisons because those bodies can fall through the floor.

The evidence supports a coupled constraint/integration instability under distal impulse at the current geometry, inertia and timestep. It does not identify a single engine defect or prove that a specific mass distribution will fix it. Lower angular caps and simple inertia floors were falsified as remedies. Do not respond by raising active muscle force.

## Remaining passive failures

SideFall, Drop1m, HandImpulse, HeadImpulse, TwoRagdolls and ResetAfterFall exceed the 30 mm transient gate. PelvisImpulse also fails settled anchor (13.93 mm) and penetration (10.67 mm); TorsoImpulse fails settled anchor (10.15 mm). HandImpulse retains 12.81 mm settled drift. The original thresholds remain unchanged, including the persistent-penetration duration contract.

The strengthened 100-cycle lifecycle fixture passes. Each cycle queues an impulse, disables/enables, resets, verifies clean dynamic state and collision exclusions, then executes a real local PhysX step. Per-cycle results are in `Stabilization_20261205_114804/Lifecycle_100.json`. This is a lifecycle result, not sustained passive stability.

Next foundation work must test a physically justified collider/mass/inertia or integration change against this same envelope, including angular behavior, contacts and visual continuity. No stabilized checkpoint or Phase 03 promotion is warranted yet.
