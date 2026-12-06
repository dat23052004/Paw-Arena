# Character-to-character assisted physical grab and lift

Scope amendment approved by the user's Phase 02–10 stabilization request on 2026-12-05. This changes gameplay scope, not structural thresholds. Existing object-fixture failures remain engineering evidence.

| Contract | Previous | Amended |
|---|---|---|
| Primary target | Generic physical objects | Complete R06 actors at their unchanged baseline mass |
| Positive lift outcome | Object load tests | Ordinary two-hand contact acquisition, lift a Knockout R06 target fully clear, hold, lower, release |
| Active target | Not sufficiently covered | Own movement, balance, muscles and arms remain enabled; resisting lift may legitimately fail |
| Knockout | Generic release language | Release outgoing grips; preserve incoming grips until holder release/break or lifecycle invalidation |
| Identity | Object reference | Holder actor/generation/hand/grip ID and target actor/generation/physical body ID |
| Two hands | Same Rigidbody | Same actor, including different segments; count supported load once and coordinate reachable targets |

Each physical hand connects to the segment actually contacted. Acquisition requires a current real contact, eligible live body, matching lifecycle generation and reachable anchors. Being grabbed alone never changes target global state, gravity, mass, parent, dynamic status or velocity. There is no direct target lifting force.

CharacterSimulation remains each actor's sole physics writer. Holder-side assistance is bounded shoulder/elbow/wrist effort, load-aware torso/leg posture, and support-aware motor/balance requests. Physics resolves the reactions. Lift modifies an existing grab; releasing Lift lowers the hand targets while retaining grips. Releasing the hand preserves physical velocities.

Incoming and outgoing relationships have distinct lifecycle ownership. Holder Stun/KO releases outgoing grips. Target Stun/KO keeps incoming grips. Reset, disable, destruction and generation changes invalidate both incident relationship directions before reused poses are exposed. Selective collision exclusions require leases preserving the prior pair policy; no whole-actor collision disabling.

Initial provisional functional lift gate, frozen before new interaction tests: ordinary reach; two valid grips; every target collider >=20 mm above flat support; no environmental support contact for >=2 consecutive seconds; unchanged full dynamic tree and mass/gravity; controlled lowering and release; structural peak <=30 mm and steady <=10 mm. Full clearance and continuous unsupported time are separate from COM rise. This is a new engineering target, not a previously passed test.

Active/KO drag, mutual grab, two holders, opposite-hand punching, target/holder reset and destruction must be measured separately. Networking remains deferred; future authority must own the whole interaction island.

Implementation status at amendment: existing experimental code resolves actor identity and real contact bodies, but shares load only for the exact same Rigidbody and does not yet certify the above actor-level lifecycle/load/positive-lift contract. No Phase 10 acceptance is claimed.
