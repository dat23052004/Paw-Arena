# Diagnostics, performance and acceptance

Instrument body/joint IDs, tick/frame stamps, anchor errors, joint angles/limits, target errors, saturation, command budgets, COM/support, contact overflow, grip leases and corrective activations. Use cached references, reusable arrays and ring buffers; no string formatting, LINQ or hierarchy searches in steady physics/presentation. Debug gizmos are opt-in and sampled, not a shipping per-frame report generator.

Profile standalone development/player builds on declared target hardware. Compare 1/2/4/8 actors and 0/2/8 grip loops with fixed render/physics conditions. Report p50/p95/p99 and environment, not a single FPS claim. Shared meshes/materials are shared costs; per-instance joint/skin/shape buffers and skinning work are separate. Camera-distance visual LOD must not disable authoritative collision or held-object simulation.

All thresholds below are gates or provisional proposals, not measured production performance.

| Metric | Method / units | Scenario / duration | Threshold | Rationale |
|---|---|---|---|---|
| AnchorDrift | max norm(Wc*a-Wp*b) (m) | 15 bodies drop from 1 m and 10 N*s impulse; 50Hz, 10 s each | <=0.01 steady; <=0.03 transient | limits visible dislocation; provisional until first controlled baseline |
| Nonfinite | count NaN/Inf transforms or velocities (count) | all tests; each fixed tick, 60 s | 0 | hard safety invariant |
| CollisionPenetration | ComputePenetration depth for enabled pairs (m) | neutral and folded/passive resting poses; 50Hz, 10 s | <=0.01 after settling; no persistent >0.02 | visual/contact risk, provisional |
| PassiveSettling | total kinetic energy trend after last contact impulse (J) | drop on level plane, drives off; 50Hz, 20 s | no sustained energy growth over last 5 s | detect explosions; no exact final energy fabricated |
| PoseError | quaternion angle of actual relative vs desired (degrees) | single joint neutral +/-axes and compound; 50Hz, 6 s | <0.25 at final in isolated spike | fixed before test; not full-ragdoll tracking target |
| FootSlip | stance point tangential displacement relative platform (m) | run/stop/turn; 50Hz, 30 s | <=0.05 per stance | provisional readability target |
| SupportError | false grounded/airborne classifications against known contact fixture (count) | walls/edges/jump/platform; 50Hz, 30 s | 0 known-wall false positives | support correctness |
| CorrectiveActivation | max abs(runtime-source activation) (unitless) | source golden poses + ramp knots/wrap; every pose, full golden set | <=0.001 | provisional parity gate |
| SkinParity | max corresponding skinned vertex distance (m) | covered Blender golden poses; every pose, full golden set | <=0.0001 | preserves previous import tolerance; visual gate separate |
| GripDrift | distance between hand/object anchor worlds (m) | one/two hands and heavy load; 50Hz, 30 s | <=0.03 supported load or explicit break | provisional; never infinite grip |
| InputDedup | accepted launch/hit event count per sequence/target (count) | 0/1/many fixed ticks per render; each tick, 1000 inputs | exactly one eligible event | hard determinism of command consumption, not PhysX lockstep |
| WriterConflict | distinct writers per protected resource/tick (count) | all candidate scenarios; each tick/frame, 60 s | <=1 normal writer | hard ownership invariant |
| GC | managed allocation per steady coordinator/presentation tick (bytes) | 1/2/4/8 actors, warmed caches; ProfilerRecorder, 60 s after 10 s warmup | 0 within own steady hot paths | gate excludes spawn/load and engine/editor allocations |
| CPU | p50/p95/p99 main-thread physics/controller/deformation milliseconds (ms) | 1/2/4/8 characters with 0/2/8 grips; ProfilerRecorder, 60 s x3 | freeze target-hardware budget before tuning; not yet measured | requires declared hardware/build/render budget |
| Memory | shared mesh/texture versus per-instance rig/shape buffers (bytes) | 1/2/4/8 actors; memory snapshot, after warmup | no growth after 100 spawn/despawn cycles; absolute budget pending hardware | 44,931,152 bytes prior Editor mesh figure is not per-actor VRAM |
| Network | payload bytes/s, correction error and grip discontinuities (bytes/s,m) | latency 0/50/100/200ms, loss 0/1/5%; transport counters, 60 s x3 | no cross-authority joint; quantitative budget set before transport spike | future transport unselected |

Visual acceptance remains independent: no unacceptable silhouette change, separated shoulder/hip seams, inversion, limb collapse or artificial arm stiffness. Existing R06 limitations must be shown, not hidden by numerical parity.
