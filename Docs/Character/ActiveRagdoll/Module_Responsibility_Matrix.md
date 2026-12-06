# Module responsibility matrix

These are implementation boundaries, not empty components added to production. Controllers are called by one coordinator.

| Module | Layer | Input | Output | Authority | Cadence |
|---|---|---|---|---|---|
| HumanIntentAdapter | Intent | devices/UI gate | CharacterIntent | no physics | Update |
| BotIntentAdapter | Intent | bot decision/actor snapshot | CharacterIntent | no physics | decision cadence |
| GameplayRequestAdapter | Intent | damage/map/ability rules | ExternalRequest | no physics | queue |
| ActionStateCoordinator | ActionState | intent/feedback | parallel states | state only | fixed |
| LocomotionPlanner | ProceduralMotion | speed/support/gait phase | leg targets | target only | fixed |
| JumpPlanner | ProceduralMotion | jump edge/support | one takeoff request | target only | fixed |
| LeftArmController | ProceduralMotion | left intent/grip | left targets | target only | fixed |
| RightArmController | ProceduralMotion | right intent/grip | right targets | target only | fixed |
| PoseResolver | ProceduralMotion | all target contributions | DesiredPoseBuffer | single target composer | fixed |
| BalanceController | ActivePhysicalControl | contacts/COM/tilt | bounded balance commands | command only | fixed |
| MotorAssistance | ActivePhysicalControl | desired velocity/feedback | bounded force/torque | command only | fixed |
| MuscleResolver | ActivePhysicalControl | state/pose/profiles | joint targets/gains | command only | fixed |
| GripCoordinator | ActivePhysicalControl | grip requests/contacts | constraint commands | no direct external writes | fixed |
| ExternalConstraintRegistry | Physics | map seat/chain requests | validated opaque body endpoint leases | through simulation boundary | lifecycle/fixed |
| CharacterSimulation | Physics | resolved commands | body/constraint writes | sole physical writer | fixed |
| PhysicsFeedbackCollector | Physics | collision callbacks/body samples | completed tick feedback | buffer only | post physics/next fixed |
| CharacterLifecycle | Physics | spawn/reset/disable | exclusive reset transaction | mutually exclusive lease | lifecycle |
| DeformationPresenter | Deformation | presented physical poses/K | 22 bone locals | sole bone writer | LateUpdate |
| CorrectiveEvaluator | Deformation | final displayed local pose/source drivers | 72 weights | sole shape writer | after mapping |
| TailPresentation | Presentation | actual pelvis dynamics | tail local contribution | through presenter | render |
| CameraAndSockets | Presentation | presented actor pose | camera/VFX/UI anchors | visual only | after mapping |
| CharacterProfileValidator | Authoring | profiles/source hashes | rig artifact validation | editor only | generation |
| CharacterDiagnostics | Diagnostics | read-only samples | counters/reports | no control writes | sampled |
| NetworkAuthorityAdapter | Network | intent/snapshots/island IDs | authoritative requests/snapshots | not a second writer | future network tick |
