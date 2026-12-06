# Joint frames, targets and drive contract

Status: explicit convention; real-engine result in `Evidence/Unity_Architecture_Spike.json`. Re-run after Unity, axis convention or initialization changes.

## Frames and anchors

Unity character coordinates: X right, Y up, Z forward; character left is negative X. All target math uses normalized quaternions and rigid transforms, not Euler component subtraction. No negative or nonuniform scales. A joint is attached to the **child** body and connected to the parent. `configuredInWorldSpace=false`, `swapBodies=false`, `autoConfigureConnectedAnchor=false`. These flags are part of the serialized contract and cannot be toggled without a new derivation/test.

For shared world pivot p: `anchor = inverse(Wchild)*p`, `connectedAnchor = inverse(Wparent)*p`. Translation is Locked on all structural joints. The initial joint frame J maps joint coordinates into child-body local coordinates. Normalize axis X; orthogonalize secondary Y: `Y=normalize(s-X*dot(X,s))`; `Z=cross(X,Y)`. Reject collinear input, nonfinite components or determinant <=0. Mirroring positions does not mean reflecting a quaternion: construct both right-handed frames independently.

For 3-DOF shoulders/wrists/hips, X is segment twist axis and Y is projected character forward; Z completes the basis. For elbows, X is `normalize(cross(distalDirection, characterForward))`, so positive flexion aims the distal segment forward; both sides must pass the directional visual test. Knees use character +X as bend axis, positive bends the shin backward. Ankle +X gives plantar flexion, negative dorsiflexion. Torso/head use character X/Y/Z: positive X forward bend/pitch down, positive Y yaw toward character right, positive Z lean toward character left. Numeric bases and pivot seeds are in `Joint_Frame_Contract.json`; confirm signs by isolated motions, not bone names.

## Local target derivation

Let `R0 = inverse(QparentBind)*QchildBind`, `Rd = inverse(QparentDesired)*QchildDesired`. Both are body-relative, not visual bone local rotations. In the chosen convention the joint error target is:

`T = inverse(J) * inverse(Rd) * R0 * J`.

Inverse check: `Rd = R0 * J * inverse(T) * inverse(J)`. Neutral gives identity. For visual target `Wv`, remove immutable physics-to-visual bind offset first: `WpDesired = Wv * inverse(K)`. The full matrix handles positional offsets; quaternion K only handles rotation. Use desired **parent** target in Rd; do not unintentionally substitute actual parent and change the controller's meaning. Joint feedback tracks actual parent-relative orientation separately.

q and -q represent the same rotation; use shortest-arc continuity for rate limiting. Desired angular velocity initially zero, avoiding an unverified sign convention for `targetAngularVelocity`; add feed-forward only after a dedicated derivative test. No angle-unwrapping via Unity `eulerAngles`.

The isolated spike tests neutral, +/-X/Y/Z, compound, mirrored basis, moving parent, rotated whole actor, nonidentity visual K, negative quaternion sign, near-180 and locked-axis hinge. Each is 300 x .02 s, angle error <.25 degrees and anchor separation <.0001 m. These are mathematical/simple-joint checks, not contact/deformation acceptance. Keep failed initialization evidence; synchronize initial body transforms **before** joint creation. Do not fix failure by loosening thresholds.

## Degrees of freedom and envelopes

| Joint | X/Y/Z angular | Drive | Initial hard envelope (degrees, PROVISIONAL) |
|---|---|---|---|
| Pelvis–UpperTorso | Limited/Limited/Limited | Slerp | X -25..35, Y +/-25, Z +/-20 |
| UpperTorso–Head | Limited/Limited/Limited | Slerp | X -30..35, Y +/-55, Z +/-25 |
| Shoulder | Limited/Limited/Limited | Slerp | Twist -65..65, two swings +/-110 |
| Elbow | Limited/Locked/Locked | X and YZ, X drive only | X 0..120 |
| Wrist | Limited/Limited/Limited | Slerp | Twist -35..35, swings +/-30 |
| Hip | Limited/Limited/Limited | Slerp | Twist -25..25, swings +/-65 |
| Knee | Limited/Locked/Locked | X and YZ, X drive only | X 0..105 |
| Ankle | Limited/Limited/Limited | Slerp | X -20..30, Y +/-12, Z +/-15 |

These are construction seeds, not evidence that deformation is safe throughout. Desired action envelope must be narrower than the empirically approved visual/deformation envelope, itself inside hard safety limits. Shoulder swing settings are broad reach candidates; anatomical forward/back asymmetry is enforced in pose-space resolver after testing, not inferred from a symmetric cone. Do not put Slerp on a joint with locked angular DOF. No projection initially; measure drift before enabling a capped projection fallback, since projection can hide constraint instability.

Use force-mode drives (`useAcceleration=false`) with finite stiffness, damping and maximum torque. No infinite drives. For a single uncoupled axis, `kd≈2*zeta*sqrt(kp*Ieff)` is a dimensional initialization heuristic only, not an exact PhysX multi-body tuning law. Joint drive saturation, position/velocity error, applied assistance and angular velocities must be observable.

Unity API semantics: [ConfigurableJoint 6000.4](https://docs.unity3d.com/6000.4/Documentation/Manual/class-ConfigurableJoint.html). The equations above are this project's derived convention, validated separately by the spike; they are not claimed as a formula supplied by that documentation.
