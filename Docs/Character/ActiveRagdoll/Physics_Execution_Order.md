# Tick, feedback and presentation contract

Keep current automatic FixedUpdate simulation at .02 s / 50 Hz. No production `Physics.Simulate`, no new global timestep setting. An isolated local PhysicsScene test is a different execution mode and is clearly labeled.

## Fixed tick n

1. Update/input adapters queue timestamped held intent and monotonically numbered edges. They never write physics.
2. At start of coordinator FixedUpdate(n), seal/read contacts and body feedback from completed simulation n-1; drain validated network/gameplay requests up to tick boundary. Clear write buffer for n.
3. Lifecycle/global state gates; support/balance feedback; parallel locomotion/arm/interaction states; procedural targets; pose resolver; bounded muscle/assistance commands.
4. Coordinator alone writes joints/forces once. Begin tick marker n before yielding to Unity.
5. Unity performs physics after FixedUpdate; callbacks append contacts/hits to tick-n buffer. Callbacks do not run another controller or mutate pose. Structural interaction creation/destruction is scheduled at an explicit safe coordinator boundary.
6. At next fixed tick or presentation, read completed body state tagged n. Never label pre-simulation state as current post-simulation feedback.

Unity's fixed simulation placement is documented in [SimulationMode.FixedUpdate 6000.4](https://docs.unity3d.com/6000.4/Documentation/ScriptReference/SimulationMode.FixedUpdate.html). PlayerLoop names recorded by the isolated spike are engine evidence, not a claim that every project callback has been runtime instrumented. Avoid arbitrary execution-order numbers across many controllers: only input adapters and one orchestrator are MonoBehaviour writers; the orchestrator calls subsystems explicitly.

With no fixed tick in a render frame, queued edges survive. With several ticks, each edge is consumed once by sequence ID while held intent persists. Buffers have capacity, overflow counters and deterministic drop/reject policy; never allocate an unbounded list under contact spam. Ring-out and damage read authoritative completed snapshots, not interpolated visual locations.

## Presentation frame

Use one interpolation policy: local authoritative physical bodies can use Unity Rigidbody.Interpolate; the mapping reads their presented Transform poses and does **not** interpolate those again. Remote actors instead use snapshot interpolation with non-simulating presentation bodies/pose buffer; do not stack it with Rigidbody interpolation. Correctives always consume the same presented pose used by skinning. Order: obtain physical presented poses → world-bind mapping → visual-only clavicle/tail composition → finalize all bone locals → correctives → sockets/VFX/UI and camera tracking.

Unity interpolation introduces a one-physics-update lag; account for this in camera and hit/VFX diagnostics rather than adding more smoothing: [Rigidbody interpolation 6000.4](https://docs.unity3d.com/6000.4/Documentation/Manual/rigidbody-interpolation.html). Physics hit validation uses authoritative bodies, never interpolated hand renderers. A camera anchor may smooth cosmetically but has no influence on collider pose.

At pause/lifecycle boundaries flush edge/contact buffers and reset stamps coherently. Resuming cannot replay a stale jump/hit. Runtime order acceptance needs an instrumented player trace with 30/60/144 Hz rendering against 50 Hz physics, including a long frame with multiple fixed ticks; that test is NOT VERIFIED here.
