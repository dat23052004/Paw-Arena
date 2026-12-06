# R06 playable prototype

Open `Assets/_Project/Scenes/Tests/PawArena_R06_PlayablePrototype.unity` in Unity 6000.4.2f1 and enter Play Mode. Keep the Game view focused for input. Player A is controllable; Player B is a second complete R06 character. The saved candidate prefab is `Assets/_Project/Prefabs/Characters/Cat/R06/PhysicsFirst/PF_R06_PlayableCandidate.prefab`.

This is an experimental playable candidate with engineering validation pending. Gameplay work continues independently of the still-open formal foundation gates. Current observations are in `Playable/Latest_Run.txt` and the referenced `Functional_Observation.json`; a successful process exit is not a milestone pass.

Current automatic Play Mode result (2026-12-06): standing, movement, turning, stopping and idle/run jumps work in the observed sequence. Run averages 0.831 m/s at a 0.8 m/s command; jump rises 0.305 m and returns to running. Independent arm states work, including left grab during right punch, but left-hand hit reliability remains incomplete. Two real grips hold the second R06 for 4 seconds; it moves 0.335 m during drag. Sustained hold/drag then fails at the target's left shoulder (314 mm separation), so the combined recording stops before lift. A separate lift experiment also fails without lifting the entire target off the floor. **M4–M8 are partial or blocked; the prototype is not functionally complete.**

The saved playable rig's passive regression is 17/18, with 100/100 lifecycle resets. `TwoRagdolls` reaches 30.017 mm against the unchanged 30 mm positional threshold. Angular errors remain (24.15° twist violation and 13.87° locked swing maximum). The immutable foundation's older 18/18 result remains historical evidence for that different configuration.

| Input | Request |
|---|---|
| WASD | Move |
| Space | Jump edge |
| Left / right mouse | Left / right punch |
| Hold Q / E | Left / right reach/grab; releasing the key releases that hand |
| Hold left Shift | Lift intent |
| P | Passive/active toggle |
| F3 | Reset Player B and return it to Active |
| F4 / F5 | Stun Player B for 3 seconds / knock it out until reset |
| F6 | Toggle Player B's physical movement away from Player A |
| I | Bounded torso push |
| R | Explicit lifecycle reset of both characters |
| F1 | Diagnostic HUD |
| F2 | Switch visual mesh / physical primitive display |

Release Shift to lower while keeping Q/E held; release Q/E to let go. Move close to B before reaching. All grip acquisition requires real hand contact. If a grip breaks, release and press its grab key again. R is a manual reset, not automatic stabilization. No production input assets, source mesh assets or production factories are changed.

If the HUD reports **PHYSICS FAULT**, press R before continuing that interaction. The playable profile stops actuation and releases incoming/outgoing grips when a structural anchor exceeds 80 mm. Bodies remain dynamic. This is fault handling, not a fix for the underlying constraint instability and not a relaxed acceptance threshold. The observation runner stops the affected scenario if separation exceeds 250 mm; historical failed recordings are retained.

Current milestone measurements, limitations and regression evidence are indexed in `Playable/Status.json`. Running, jumping and action requests use actual automatic main-project physics. The continuous videos have scripted input and clearly label the explicit interaction reset; they are not a claim of manual keyboard play or of successful lifting.

The saved scene's input integration check passes **19/19** using queued Input System keyboard/mouse events through the enabled controls component. W moves 1.544 m; Space produces one jump with 0.308 m observed rise; independent punch/reach/release, reset, stun/KO, target movement, passive/active and mesh/physics toggles respond. This checks the actual `Update` input path, not just direct simulation requests. It does not certify contact hits or loaded lifting. During the desktop attempt, the scene entered Play Mode and displayed both characters, but injected gameplay keys did not produce observable HUD changes despite Game-view focus; Editor shortcuts did respond. Physical keyboard/mouse play remains unverified.

Tuning is isolated in `Assets/_Project/ScriptableObjects/Characters/R06/PhysicsFirst/PlayableRig.asset`, `PlayableMotion.asset` and `PlayableArms.asset`. The immutable `Recovery/PF_R06_HeavyExtremities.prefab` is retained as the diagnostic reference. Playable ankle limits and finite motor/muscle assistance are separate experimental settings; their use does not change historical acceptance thresholds.

## Reproduce measurements

For the saved playable scene, use `PawArena.Editor.PhysicsFirst.R06PlayableProbe.RunBatch`. This enters actual main-project Play Mode and issues ordinary action requests under automatic FixedUpdate; it does not replace physics with manual fixture stepping. Its input sequence is scripted, so hardware input still requires a separate Game-view check.

Add `-r06RecordPlayable` to save a continuous 10 fps camera sequence. Encode it with `Tools/ModelMaintenance/record_playable_observation.py <run-directory>`; captions come from the measured trajectory and no gameplay frames are cut. `-r06LiftOnly` explicitly omits drag and requests lift at 33.5 seconds after the target is knocked out, to isolate that failure. It must not be reported as the combined drag/lift sequence.

Use `PawArena.Editor.PhysicsFirst.R06PlayableRegression.RunBatch` for the saved playable rig's 18 passive whole-rig scenarios and 100 lifecycle cycles. It uses disposable start-passive copies; it never modifies the saved candidate or the immutable recovery reference. Read positional and angular results separately.

Use `PawArena.Editor.PhysicsFirst.R06PlayableInputProbe.RunBatch` for the 19 saved-scene input integration checks. It adds temporary synthetic keyboard/mouse devices, uses a temporary copy of Input System settings for batch focus, then restores settings and removes those devices. Results are in `Playable/Input_Integration.json`. This is separate from desktop hardware input verification.

`Tools/ModelMaintenance/Save-R06PlayableCheckpoint.ps1` saves a hash-verified snapshot of experimental code, configuration, scene/prefab and selected evidence. `Playable/Latest_Checkpoint.txt` names the latest snapshot. It requires the existing protected R06 model/material dependencies in this workspace; it is not a standalone Unity project or a phase-pass checkpoint.

Close other Editor instances using this project before launching batch commands. Use the installed Unity executable with `-batchmode -projectPath "E:\Unity_\Paw Arena" -executeMethod PawArena.Editor.PhysicsFirst.R06StructuralStabilizationProbe.RunBatch -r06BaselineOnly -logFile <new-log-path>`. The method enters Play Mode, runs the original 18 fixtures plus 100 lifecycle cycles, writes a new timestamped `Stabilization_*` folder and exits. Do not add `-quit` to this asynchronous Play Mode entry point.

The same entry point accepts `-r06ContactCausality`, `-r06VelocityCapProbe`, `-r06ProjectionProbe` or `-r06LimitIsolation` for the documented diagnostic-only sweeps. No option saves a tested variant to an asset.

Use `PawArena.Editor.PhysicsFirst.R06ExperimentalMotionValidation.RunBatch` with `-r06Correctives -r06WholeChainProbe -r06ArmProbe -r06MotionAutomatic -r06MotionRender` for the existing downstream regression fixtures. They remain experimental while the foundation fails. Run EditMode tests with `-runTests -testPlatform EditMode -testFilter PawArena.Editor.PhysicsFirst.Tests -testResults <new-xml-path>`.

Keep all timestamped results. Do not equate a diagnostic method's exit code 0 with phase acceptance: successful execution can intentionally report failed physical gates. Read the measurements and `Final_Phase_Acceptance.json`.
