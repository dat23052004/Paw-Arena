# Isolated 100 Hz diagnostic envelope — defined before execution

This is a separate timestep experiment, NOT a reinterpretation of the frozen 50 Hz results. Main project remains 50 Hz / PGS. Isolated candidate uses the original Balanced15 geometry, 12 kg mass layout, 24/8 iterations, TGS, original limit contact distances and original safety settings.

Use 0.01 s steps, 2,000 samples per scenario, 20 s total duration. Preserve impulse timing at 0.4 s, sequential impulses at 2/4/6 s, reset at 10 s, settled window at 15–20 s, energy means at 15–17.5 and 17.5–20 s. Persistent penetration remains >20 mm for 0.5 s (now 50 consecutive samples). Every physics step is observed, not only every second step. Automatic smoke scenarios also run 20 s each at the corresponding rate.

All distance, speed, energy and collision-policy gates remain unchanged. No extra impulse, mass/inertia scaling, projection, drive, gravity suppression or visual modification. Twice the physics tick rate can increase CPU cost; passing this diagnostic alone does not authorize changing global project settings or establish performance acceptance.
