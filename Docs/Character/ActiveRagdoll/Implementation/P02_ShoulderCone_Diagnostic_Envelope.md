# Shoulder-cone isolation — declared before execution

Observation motivating this probe: the corrected two-dynamic-body test records large shoulder twist excursions even without gravity or collisions. Small-torque cases also show this; contact generation alone is not a sufficient explanation.

One isolated change: shoulder angular Y/Z cone half-angles 110/110 degrees to 85/85 degrees, both shoulders. Retain twist bounds +/-65 degrees, every other joint limit, original mass layout (12 kg total), automatic inertia, pivots, collider geometry, TGS 24/8, 50 Hz and original safety settings. No projection or drives.

This intentionally narrows the motion envelope to test a mechanism. It is NOT an accepted design change and must NOT be promoted solely for an improved pass count. Required reach/raise/punch/grab ranges and reference-pose compatibility have not been validated for the narrower cone. Existing distance/energy/angular-speed test thresholds are unchanged. Keep this candidate separate from the original-range regression; preserve failures.
