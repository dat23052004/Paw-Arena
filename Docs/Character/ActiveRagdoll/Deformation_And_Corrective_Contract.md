# Physics-to-deform, clavicles and 72 correctives

## Mapping without double offsets

Bind-time immutable matrix `K_i = inverse(WphysicalBind_owner)*WvisualBind_i`. Presentation computes `Wvisual_i = WphysicalPresented_owner*K_i`, then `Lvisual_i = inverse(WactualVisualParent)*Wvisual_i`. Evaluate parents before children and use actual mapped parent matrices. Store separate K for every mapped bone; copying body-local rotations into a different bone hierarchy is invalid. Mapping includes translation and rotation; no second scale conversion or pelvis translation addition. Runtime transforms remain unit scale; imported tiny rest shear must be handled by the already validated TRS tolerance, not silently altering bind poses.

Root, Hips map to Pelvis with different K. Spine and Chest map to UpperTorso with distinct K; they share rigid motion and therefore do not introduce a fake extra physical bend. Head maps to Head. Limb bones map one-to-one to their physical segment. Tail uses pelvis-following visual base plus three local spring rotations. Exact ownership for all 22 bones is machine-readable. No Animator, legacy pose-restorer, CatCombatPose or CatSecondaryMotion writes this visual rig during physical play. Reference clips may be sampled in an isolated preview or a future target-buffer adapter, never evaluated onto the same renderer skeleton.

## Clavicle decision

Options: (1) fixed imported local rest, (2) procedural shoulder compensation, (3) helper physical body. Choose (1) initially: no physical clavicle body, retain its short rest connection to Chest. UpperArm mapped world pose is converted through the actual clavicle parent, preserving physical anchor exactly. This may alter upper-arm local translation; measure shoulder seam/stretch rather than pretending simple rotation-only copy is exact. Source authoring offset 0.124 Blender units =0.0605998 m at 12 degrees is not a runtime shoulder anchor.

Option (2) is allowed only in Phase04 after visual validation: small bounded compensation derived from actual arm/chest relative pose, before upper-arm local reconstruction and before correctives. It must preserve final upper-arm world anchor and avoid scale/stretch or mesh edits. Option (3) adds constraints and mass to a small region and is deferred. Shoulder quality failure blocks acceptance and may require approved mapping revision, not hidden shape-key/weight changes.

## Corrective source of truth

Import has 72 shapes, Basis excluded, exact-name lookup cached once. `Character_Corrective_BlendShape_Map.json` carries driver variables, expression, transform space, source FCurve handles/extrapolation and activation ranges; `Character_Bone_Axis_Mapping.json` carries measured source/import bases. They are copied into Evidence with source hashes. Shapes are not ordinary animation clips and do not work automatically after FBX import.

Evaluate from **actual presented visual local pose**, after mapping, clavicle compensation and tail secondary motion. Reconstruct rest-relative rotation in the measured source basis, using matrix conjugation and the proper handedness conversion; do not copy Unity Euler XYZ. Decompose in Blender's recorded XYZ LOCAL_SPACE convention with continuity and source-equivalent branch handling. Evaluate a whitelisted compiled expression AST (no runtime arbitrary eval), then the recorded driver FCurve including handles/extrapolation/modifiers. Evaluate any cross-shape dependency graph topologically, rejecting missing variables or cycles. Convert source activation to Unity weight by x100. Clamp only to each recorded source range, not a global guessed range or independent shoulder clamp.

72 current source ranges are 0..1, but retain per-shape metadata so future profiles do not inherit an accidental assumption. Set every output each presentation frame, including zeros, to avoid stale values. Neutral/reset clearing is lifecycle-owned before the first mapped pose; disabled snapshots keep or clear weights according to the matching displayed pose, not zero weights on a nonneutral frozen body.

## Early parity gate (Phase04, before Run)

Use source sampled activations and geometry from the previous integration package as golden data, not target rotations from the controller. Tests: neutral; positive/negative single axes at ramp boundaries; elbow/knee45/90; combined shoulder/clavicle; head/torso twist; mirrored poses; q/-q; +/-180 wrap; dense samples around driver knots; idle loop; actual physical contact poses. Compare activation error <=0.001 source units and skinned vertex max <=0.0001 m for covered reference poses (PROVISIONAL gate chosen before implementation). No allocation in steady presentation after warmup. Visual review still required for clipping, folds, neck attachment, ankle compression and tail faceting: numerical parity preserves existing limitations, it does not prove aesthetic quality.

The previous 18 pose and idle checks supplied source activations manually; they establish import/deformation parity, **not** a working runtime evaluator. Runtime evaluator remains NOT IMPLEMENTED in this phase.
