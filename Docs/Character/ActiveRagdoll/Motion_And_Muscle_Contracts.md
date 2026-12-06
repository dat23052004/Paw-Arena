# Muscles, motor assistance, balance, Run and Jump

## Muscle profiles

Immutable muscle profiles contain per-joint kp (N·m/rad), kd (N·m·s/rad), torque cap (N·m), target slew (rad/s), activation ramp (s), and physical angular-speed guard (rad/s). Runtime activation is per-instance. Values are finite/nonnegative; cap is strictly positive for active muscles. Disabled/KO can set spring to zero while retaining explicitly configured damping. Profile blending affects coefficients and quaternion targets continuously; never snap from zero to infinity. Group multipliers are bounded and composed once, not multiplied by several competing scripts.

Profiles: Relaxed uses low rest attraction and damping; Locomotion stronger legs/torso with soft arms; Jump briefly strengthens takeoff legs then softens landing; Punch strengthens only the striking chain and modest torso contribution; Grab supports reach then compliant hold; Lift increases bilateral effort within the same global budget; Stunned reduces spring; KO relinquishes postural drive; Recovery ramps support muscles once actual contact and orientation qualify. Numeric production gains remain REQUIRES_PROTOTYPE_TUNING; the spike's 80/3/200 gains are not production defaults. Schema records units and calibration requirements.

## Motor alternatives and selected contract

Fully physical stepping is desirable but has a high early balance/short-leg tuning cost. A root capsule motor is responsive but makes the puppet non-authoritative and suppresses interaction. Select **motor-assisted physical body**: bounded horizontal pelvis force plus bounded upright/heading torques, no kinematic chase body. Assistance does not write dynamic transforms or velocity every tick.

`Fmove = clampMagnitude(M * (vDesired-vPlanarRelative)/responseSeconds, forceBudget)`, applied at aggregate COM/pelvis according to the tested profile; support relative velocity subtracts moving-platform point velocity. Gravity remains engine-owned. Separate acceleration, braking, turn and upright budgets; include mass in units. A short impact-yield window reduces braking/heading assistance so an external impulse is not immediately canceled. Air-control has its own lower cap, zero upright support guarantee and cannot hover. No vertical position servo. Falling is permitted when support/torque budget is inadequate. Full-physical mode remains an experimental profile, not a prerequisite to Phase02.

## Contact and balance

Contact collector stores body ID, actor ID, world point/normal, impulse, other body velocity and completed simulation tick in preallocated buffers. Support uses foot/lower-leg eligible contacts plus short downward shape probes, rejecting own colliders, triggers and steep/wall normals. Initial normal threshold .65 is LEGACY_REFERENCE only. Debounce onset/loss with time-based hysteresis; never assert grounded from a proximity ray alone while moving upward.

Compute mass-weighted COM and COM velocity from actual bodies. Project onto support plane/hull for diagnostics and desired correction, but a projection inside the hull is not a guarantee of dynamic balance. Use lean/angular velocity, load share, support motion and measured foot slip to cap recovery. Shift desired pelvis/foot targets within kinematic reach; output finite torques/forces through the coordinator. Two feet/one foot/airborne/sliding/unstable are feedback states, not authored animation clips. Emergency recovery cannot teleport or freeze bodies.

## Single Run gait

There is one continuous Run gait, not Walk/Run clip switching. Desired movement plus actual speed and contact state determine phase frequency, stride, lateral placement and clearance. Preserve phase through speed changes; stop blends phase amplitude to standing support. Separate yaw intent controls turn anticipation. Each foot alternates stance/swing; stance targets are platform-local points, swing uses a smooth clearance arc and reachable two-segment target. Short shins require reach clamp based on measured lengths and knee envelope. Foot targets produce joint targets, never foot `MovePosition`. Airborne gait amplitude fades; left/right actions do not reset leg phase. Heading changes shorten inside stride; reverse/strafe tests are required, not assumed supported by forward-only gait.

## Jump

Input edge has sequence ID and expiry; coordinator consumes once across zero or multiple FixedUpdates in a render frame. Eligibility: Alive, approved support/coyote window, no jump cooldown, not disabled/KO; gripping does not itself forbid jump but load and movement budget may prevent takeoff. Use one declared takeoff impulse budget to raise aggregate COM velocity toward the chosen takeoff speed, accounting for existing upward velocity. A leg-extension visual target must not add a duplicate jump impulse. Request is world-up impulse (N·s), applied once under authority, not direct y-velocity replacement.

During flight gravity and collisions dominate, arms retain independent actions. Landing is actual contact plus approach velocity, with temporary compliant leg drive and bounded posture recovery. Repeated buffered jump, spring-pad bounce and abilities all route through an exclusive launch-request arbitration; no two sources silently add a launch in one tick. Spring-pad and dash behavior require explicit migration tests.

## Natural arms

Soft-active relaxation combines gravity, body inertia and weak rest-target attraction with damping and collision. No sine-wave animation is the primary arm motion source. Compare passive, soft, medium and strong settings using identical acceleration/turn/impact trials; select with arm lag, overshoot, collision and visual readability, not merely smallest pose error. External hit or held mass must visibly affect the arms. Tail may use a cheap visual spring; it does not transmit gameplay impulses.
