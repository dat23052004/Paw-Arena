# R06 body, mass and collision design

Status: PROVISIONAL geometry fit; ACCEPTED initial construction layout. Measurements are in `R06_Physics_Anatomy.json`, copied from the preceding validated import with provenance; they are not measurements of a newly built physics rig.

## Candidate comparison

| Candidate | Bodies/joints | Benefit | Cost / reason not primary |
|---|---:|---|---|
| Minimal | 11/10 | Fewer constraints, cheaper initial stability | Hands merged into forearms and feet into shins; loses wrist/grip response and ankle support control |
| Balanced, selected | 15/14 | Independent hands and feet; long torso remains coherent | Merged Spine–Chest cannot physically bend internally; short shins need fitting tests |
| Full torso | 16/15 | Separate Spine and Chest can distribute bending | Extra short torso constraint, more tuning and potential compression; only adopt if torso expressiveness fails visual gate |
| Short-leg fallback | 13/12 | Merge each Foot into LowerLeg to remove short ankle constraint | Loses ankle DOF and foot articulation; requires mapping/profile version, not silent runtime switch |

Selected set: Pelvis, UpperTorso, Head; UpperArm, LowerArm, Hand on each side; UpperLeg, LowerLeg, Foot on each side. Root, clavicles and tail receive no bodies. No pelvis-to-world anchor. Structural graph is a tree; grip constraints may add controlled loops.

Measured source-derived segment spans: upper arm 0.381898 m, lower arm 0.406386 m, hand 0.134439 m; upper leg 0.334757 m, lower leg 0.113475 m, foot 0.121250 m. The leg share is 74.68/25.32, so a generic human collider template is unsuitable. Bone spans are joint landmarks, **not** visible mesh length, collider radius or mass. Shoulder distance is about 0.728153 m; hip-root distance about 0.396909 m. Character neutral height is 2.121281 m; source scale 0.4887082279 is already applied by import and must not be applied again.

## Construction and colliders

Bodies are siblings, initially aligned to character axes; segment-aligned collider children carry their own orientation. Body origins use the corresponding joint head; UpperTorso uses Spine head. Store initial world matrices before calculating anchors or joints. At spawn rotate the complete construction consistently; never recalculate rest offsets from a deformed pose.

Pelvis: capsule/rounded-box approximation of hips, not the whole actor. UpperTorso: capsule along Spine-to-Head span, fitted to union of Spine/Chest weighted regions. Head: sphere or short capsule excluding ears/whiskers. Arms/thighs: capsules along their segments. Hands: sphere/short capsule around fist volume. Shins: short capsule or box only if height >= diameter; feet: rounded-box approximation (box collider first prototype) aligned to sole, not a capsule forced to an impossible length. Ear/tail/fur mesh is not collision geometry.

JSON weighted bounds and p90 radius are **seed estimates** (weight >=0.25, can contain adjacent influence). Fit collider center/radius/height against front/side silhouettes and contact tests. Do not ship those estimates without neutral and folded-pose overlap checks. All candidate body dimensions are derived seeds, explicitly not approved final collider dimensions. If a short segment cannot fit at radius needed for silhouette, use compound/box or the documented 13-body fallback; do not move skeleton pivots.

## Mass

Prototype total mass: 12 kg, PROVISIONAL design normalization, not measured cat mass. Distribution: Pelvis 24%, UpperTorso 24%, Head 12%; each UpperArm 5%, LowerArm 3%, Hand 2%, UpperLeg 6%, LowerLeg 2%, Foot 2%. Sum 100%. This values hands/feet enough for contacts without treating giant stylized head geometry as uniform-density anatomy. Mirror symmetry is required. Recompute physical COM and automatic inertia after collider fitting; preserve `massScale=connectedMassScale=1` initially. No inertia overrides or extreme mass ratios to conceal bad anchors. Phase02 must log adjacent ratios and compare mass layouts under a fixed impulse suite.

## Collision policy

Candidate collisions are a separate manifest, not a runtime call to disable a global layer. World/Ground collide with all physical bodies. Other actors collide with physical bodies, not an additional capsule. UI and nonphysical visuals do not collide; map triggers query actor ID via body ownership. Connected adjacent pairs ignore collision. Initially nonadjacent same-actor pairs collide, including hand/head, hand/torso and opposite legs; allow a documented per-pair exception only when neutral anatomical overlap demands it. Ignore pairs must be symmetric and reference-counted. Two colliders sharing a Rigidbody do not form a self-collision pair.

Held object: disable only holder-hand contact pairs needed to avoid joint/contact conflict, not the object's world or opponent collisions. Each grip owns a reference-counted ignore lease; release, break, KO, disable, pooling and disconnect release it exactly once. Body materials: zero bounce baseline; low/medium body friction, higher foot friction are tuning candidates, not global settings changes. Log friction combine mode. CCD starts ContinuousSpeculative on fast hands/feet; compare sweep CCD on representative fast strikes before selecting. Per-body solver override 8/2 is an experiment baseline, not copied proof from V20. Global defaults 6/1 and fixed timestep .02 remain unchanged.
