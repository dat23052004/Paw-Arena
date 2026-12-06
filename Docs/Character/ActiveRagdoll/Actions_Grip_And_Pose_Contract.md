# Independent arms, gripping and pose composition

## Parallel state ownership

Global state: Alive, Stunned, KO, Recovering, Disabled. Locomotion: SupportedIdle, Run, Takeoff, Airborne, Landing, Unstable. Each arm owns Relaxed, PunchWindup, Strike, PunchRecovery, GrabReach, GrabHold, Lift, Release, Disabled. Grip lifecycle is separate: None, Candidate, PendingAuthority, Attached, Breaking, Released. Leaving a motion state must not accidentally lose an attachment; global disable/KO release is an explicit transition.

State evaluation consumes immutable intent and previous completed feedback at each fixed tick. Priority: lifecycle/authority gate > KO/disable > stun > existing grip safety > accepted per-arm requests > locomotion contribution > relaxation. Gameplay timers advance with simulation time; presentation and clip time are not action clocks. Events carry tick and action sequence ID.

Proposed policies (PROVISIONAL gameplay choices, not claims of current V20 behavior): a holding hand cannot punch until it releases; the other hand can punch. Two hands can hold one object and lift together. Holding different objects allows independent holds, but coordinated Lift rejects a two-object request. Jump while holding is allowed within mass/budget and support checks. KO releases grips. Stun retains a grip only under a finite reduced-strength profile until timeout/break; this is a tuning decision with a test gate. Throw is an explicit release plus one budgeted impulse, not a second physical mode hidden inside Punch.

## Resolve once

Procedural legs own leg targets; each arm controller owns its chain. Torso contributions are bounded character-frame quaternion-log vectors, accumulated in fixed priority and clamped once, then composed onto base torso target. Do not sum Euler angles or sequentially overwrite Chest from several scripts. Resolve desired target, muscle activation, torque cap and allowed range together. Action request validity is independent of visibility/LOD. A camera/look request may aim head inside safe limits but cannot overwrite physical body orientation.

Required combinations: Run+left Grab+right Punch; Jump+Grab; Run+Lift; both Grab; left Release+right Hold; KO during Lift; Stun during Strike; takeoff while holding; reach failure; two simultaneous hit contacts. `Arm_Action_Compatibility_Matrix.json` supplies the complete per-arm-state Cartesian matrix and `Action_State_Contract.json` defines cross-layer overrides. Reject invalid requests explicitly and preserve unaffected arm/leg states.

## Physical punch

Windup/strike/recovery generate desired reach and torque budgets on one arm, with slight torso intent. Reach is clamped to chain length and safe envelope. Actual hand contacts during Strike create hit candidates. Deduplicate by (attacker ID, action sequence, target ID); minimum relative speed/impulse and team/health rules validate damage. Existing hit-cone timing may remain only in legacy mode. Never simultaneously use both cone damage and hand-contact damage. Solver impulse is physical; any extra arcade impulse has a separate capped, logged reason/ID.

## Physical grip and lift

Choose a compliant ConfigurableJoint between physical hand and authoritative dynamic object body. A FixedJoint is simpler but excessively rigid for two-hand loops; custom force-only attachment is possible but adds controller/stability burden. Candidate contact must be within reach, allowed by gameplay, and refer to a live collider with stable actor/body ID. Store anchors by inverse body transforms at accepted contact point, never at an arbitrary visual hand position.

PendingAuthority validates ownership and reserves a grip ID before attachment. Finite linear/angular drive and break force/torque make resistance observable. Break detection uses measured separation and load over a time window as well as joint callbacks; thresholds are provisional. Attachment never parents the object to the hand, makes the target kinematic, or copies target velocity each tick.

Two hands on one object form a loop: share one load budget, use compliant secondary grip, avoid two incompatible rigid orientation demands, and break/release the weaker constraint when saturated. Grip configuration includes maximum simultaneous constraints and a graph-cycle budget. Held characters use body ownership and the same server island, not a separate capsule hold. Structural joints are never destroyed to implement gripping.

Release order: mark grip closed → stop commands → destroy constraint safely → release ignore-collision leases → emit one event → clear references. Invoke on release input, distance timeout, break, KO, respawn, disable, despawn, disconnect and destroyed target. Pooling invalidates generation IDs to prevent a stale grip attaching to a reused object. Lift changes hand targets and shared effort gradually; heavy objects can remain on the ground or pull the character over.
