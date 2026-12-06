# Joint conversion test and evidence

Real engine: 6000.4.2f1. Temporary separate Unity project, entered PlayMode, then simulated isolated local PhysicsScenes only. No R06 mesh/production scene was loaded in this spike. Final JSON contains only fixture evidence. Historical failed JSON retains unused asset fields and temporary-project collision layers, which are not project measurements. Use preserved import evidence/project settings instead.

Initial same-project batch could not start alongside an existing Editor. First isolated EditMode attempt rejected runtime scene creation. First PlayMode test failed all15 cases because the parent Rigidbody pose was not synchronized with its Transform before joint frame capture. The failed data is retained. Corrected initializer sets both poses and synchronizes before joint creation; thresholds were unchanged.

Each case: 300 steps x .02 seconds, spring80/damping3/max200, mass1kg sphere radius.2m, gravity off; these are fixture settings only. Pass requires final angle <.25deg and anchor error <.0001m.

| Case | Angle error deg | Anchor error m | Inverse identity deg | Pass |
|---|---:|---:|---:|---|
| Neutral | 0 | 0 | 0 | True |
| PositiveX | 0 | 0 | 0 | True |
| NegativeX | 0 | 0 | 0 | True |
| PositiveY | 0 | 0 | 0 | True |
| NegativeY | 0 | 0 | 0 | True |
| PositiveZ | 0 | 0 | 0 | True |
| NegativeZ | 0 | 0 | 0 | True |
| Compound | 0 | 0 | 0 | True |
| MirroredFrame | 0 | 0 | 0 | True |
| ParentRotated | 0 | 0 | 0 | True |
| WholeCharacterRotated | 0 | 0 | 0 | True |
| DifferentVisualBind | 0 | 0 | 0 | True |
| QuaternionNegativeSign | 0 | 0 | 0 | True |
| Near180 | 0 | 0 | 0 | True |
| HingeXYAndZ | 0 | 0 | 0 | True |

Not covered: full15-body chain, actual R06 collider fit, hard-limit contact behavior, gravity, dynamic parent mass ratios, impacts, networking, aesthetics or gameplay. Phase03 must add those tests rather than extrapolate this simple fixture result. Repro source: Spikes/R06ArchitectureSpike.cs.txt; run only in an isolated temporary project, not the open production scene.
