# Target architecture draft — freeze before detailed legacy audit

Status: PROVISIONAL design, not a validated implementation. Scope: Phase 01B/01C only.

1. Pose-buffer Target + separate sibling Physics bodies + unchanged R06 Visual skeleton. No mandatory full duplicate Target hierarchy.
2. A central CharacterSimulation coordinator owns all drive/force/torque writes. Dynamic pelvis is physical reference; an inert world-space container never follows a moving gameplay parent. Gameplay identity is separate from placement. Lifecycle reset is the only explicit transform/velocity-write exception.
3. Provisional baseline: 15 bodies / 14 structural ConfigurableJoints. Merge Spine+Chest into UpperTorso, retain Hips, Head, three segments per arm and leg. Compare minimal 11, full 16, and short-leg fallback 13. Keep hands for physical grip and feet for support; do not copy V20 body count.
4. ConfigurableJoint, child attached, connected parent, configuredInWorldSpace=false, swapBodies=false. Local target formula must be tested in an isolated two-body Unity simulation with nonidentity bind and rotated parent. Slerp only for unlocked three-angular-DOF joints; hinge elbows/knees use X/YZ with YZ locked.
5. Motor-assisted physical locomotion: finite horizontal force on pelvis, finite body torque via the same resolver. No capsule chasing a ragdoll, no per-tick velocity replacement, no external-impulse cancellation. Fully physical locomotion is a later experiment, not the migration default.
6. Four parallel state domains: Global, Locomotion, LeftArm, RightArm. One Run gait, no Walk. Feet follow procedural desired targets through drives; soft-active arms swing from inertia/gravity, not a mandatory run clip. Grips have an independent authoritative lifecycle.
7. Bind-offset world mapping to all physical visual bones. Spine+Chest mapping first uses the same UpperTorso rigid motion with separate bind offsets; no fabricated spinal flexion. Clavicles initially rest-relative, exact physical upper-arm origins; animated compensation is a gated later option. Tail is visual-only.
8. Correctives reconstructed from actual displayed pose, source local axes/driver expression/FCurve, not raw Unity Euler angles. Full parity gate in Phase 04 before movement/action polish.
9. Preserve current automatic FixedUpdate simulation and timestep. One pre-sim coordinator reads previous completed feedback; collision collectors feed bounded per-tick buffers. Presentation reads Unity-interpolated transforms exactly once, then mapping and correctives. No production Physics.Simulate call.
10. Offline authority first; future server/host authoritative shared interaction island, snapshots for remote presentation, no deterministic lockstep assumption or cross-authority grip joints. Transport choice remains deferred without blocking the offline Phase 02 rig.
11. Immutable profiles generate versioned physics artifacts; per-instance runtime state is separate. Prototype isolation, finite test envelopes, quantitative thresholds declared before each run, human visual review and reversible production cutover.

This draft precedes the new detailed V20 source audit. Later ADRs must identify any evidence-driven changes instead of silently rewriting the original rationale.
