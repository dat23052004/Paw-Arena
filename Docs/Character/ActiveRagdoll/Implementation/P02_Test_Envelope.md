# P02 test envelope — frozen before first simulation

Unity 6000.4.2f1; PlayMode isolated local PhysicsScene, manually stepped 0.02 s, 50 Hz. Production automatic simulation settings remain unchanged. No active drives, balance or motor. All 15 bodies dynamic, normal gravity. No joint projection, no mass/inertia override.

Each scenario: 20 seconds / 1000 samples. Settled window = last 5 seconds. Persistent penetration = one enabled collider pair continuously deeper than 0.02 m for >=0.5 seconds (25 samples). All enabled self pairs, floor/wall and second-ragdoll pairs are included. Adjacent pairs are ignored as the approved policy specifies; no other exceptions. Discrete measurements do not prove continuous collision safety.

Thresholds: bind anchor <=0.0001 m; transient <=0.03 m; settled <=0.01 m; settled penetration <=0.01 m; zero persistent penetration events; zero nonfinite poses/velocities. Safety diagnostic velocity ceilings: 100 m/s and 500 rad/s. Settling energy: last 2.5 s mean <= preceding 2.5 s mean *1.05 + 0.001 J. Track linear plus rotational kinetic energy using actual automatic inertia tensor.

Scenarios: neutral/relaxed release, flat/side/back/forward falls, 1 m drop, wall impact, 10 N.s impulses to pelvis/torso/hand/head, ground compression, folded limb contact, repeated impacts, two ragdolls, reset after fall. No-gravity initialization diagnostic is separate, not a substitute for gravity tests. Lifecycle: 100 disable/enable/reset cycles, duplicate body/joint and residual velocity/exclusion checks.

Configuration changes produce separate run IDs and retain failed results; thresholds do not change. Collider fit uses imported geometry and recorded provisional inset parameters; visual silhouette/contact fit remains a distinct review, not inferred from metric PASS. Human final visual acceptance is deferred by Batch01; agent visual inspection is required before progressing.
