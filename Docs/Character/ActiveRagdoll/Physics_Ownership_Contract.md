# Physics ownership and runtime hierarchy

Status: ACCEPTED DESIGN; implementation NOT VERIFIED. Scope: R06 candidate only. No existing character is modified by this document.

## Authority

`CharacterSimulation` is the sole normal-operation writer of Rigidbody forces/torques, ConfigurableJoint drives/targets and interaction constraints. It owns a private body registry. Controllers return commands; they never receive writable Rigidbody references. PhysX alone integrates dynamic position, rotation and velocity. `CharacterLifecycle` may write initial/reset poses and velocities while simulation is disabled; this is an explicit mutually exclusive authority lease, not a second motor.

The physical root is **Pelvis**. `CharacterEntity` is a stable identity/container with unit scale and no Rigidbody. Its transform is not chased after the pelvis while parenting dynamic bodies: that would move all children twice. Gameplay, camera, ring-out and navigation read an `ActorPoseSnapshot` derived from the pelvis/support, not `CharacterEntity.transform.position`.

No authoritative capsule, animated kinematic wrist, per-frame Rigidbody transform write, or root-motion displacement is allowed on the candidate. Damage may request an impulse with an ID, body and world contact point; the coordinator consumes it once. The collision solver already produces contact impulses; damage calculation must not replay that same impulse.

## Three distinct representations

```
CharacterEntity (stable identity, scale 1, no Rigidbody)
  Simulation (coordinator, immutable profile references, runtime buffers)
  PhysicsRig (stationary container)
    Pelvis, UpperTorso, Head, Left/Right limb bodies (siblings)
  VisualRoot (unit scale, no physics)
    CatArmature/Root/... (original 22-bone hierarchy)
    SK_Cat (original mesh, materials, 72 correctives)
  PresentationAnchors (camera, UI, sockets; never physics parents)
```

Target Rig is a **pose buffer**, not a duplicate animated GameObject hierarchy. Target rotations are desired character-space body poses, converted to parent-relative targets. It has no renderer/collider/Animator and cannot move actual bodies. Physics Rig owns 15 dynamic bodies and 14 structural joints. Visual Rig is written once by the presentation coordinator, never by Animator and legacy secondary-motion components simultaneously.

`Root` follows the presented pelvis through its bind offset. Spine and Chest share the UpperTorso rigid motion with distinct bind offsets. Clavicles initially preserve their imported local rest transforms. Upper-arm mapped world poses remain exact, even though their actual visual parent is a clavicle. Tail_01..03 are visual-only secondary motion, composed before corrective evaluation; they do not create collision or gameplay authority.

## Assembly boundary and capabilities

Pure intent/state contracts can reside in Core without UnityEngine Rigidbody types. Gameplay contains simulation, contacts, procedural controllers and presentation adapters. Existing Infrastructure services and UI depend on read-only actor/event contracts, not physics implementation. Bootstrap explicitly wires dependencies; no new service locator, DI package or framework is required. A single registry resolves 22 visual bones and 15 body IDs at initialization; no hot-path hierarchy searches.

Diagnostics assert exactly one physics writer token per actor/tick, one pose writer per visual bone/frame and one corrective writer. A legacy/candidate factory feature selection chooses the entire actor implementation; it must never enable both stacks on one actor.
