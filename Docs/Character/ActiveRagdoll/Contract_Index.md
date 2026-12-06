# Contract coverage index

Related contracts are deliberately consolidated to avoid contradictory duplicate documents. Each required topic below points to substantive sections, not an empty framework stub. JSON contains inventories and proposed parameters, not a claim of runtime implementation.

| Requested contract | Authoritative document / section |
|---|---|
| Physics Ownership | Physics_Ownership_Contract — Authority |
| Character Runtime Hierarchy | Physics_Ownership_Contract — Three representations |
| Physics Rig Design | Physics_Rig_Design — Candidates and construction |
| Joint Space Convention | Joint_Space_Convention — Frames and derivation |
| Joint Drive Architecture | Joint_Space_Convention — Degrees of freedom and envelopes |
| Muscle System | Motion_And_Muscle_Contracts — Muscle profiles |
| Mass Distribution | Physics_Rig_Design — Mass |
| Collision Architecture | Physics_Rig_Design — Collision policy; Collision_Policy_Matrix.json |
| Motor Assistance | Motion_And_Muscle_Contracts — Motor alternatives |
| Body Balance | Motion_And_Muscle_Contracts — Contact and balance |
| Procedural Locomotion | Motion_And_Muscle_Contracts — Single Run gait |
| Procedural Jump | Motion_And_Muscle_Contracts — Jump |
| Independent Arm Action | Actions_Grip_And_Pose_Contract — Parallel states and punch |
| Grip and Lift | Actions_Grip_And_Pose_Contract — Physical grip and lift |
| Action State | Actions_Grip_And_Pose_Contract; Action_State_Contract.json |
| Pose Composition | Actions_Grip_And_Pose_Contract — Resolve once |
| Physics Execution Order | Physics_Execution_Order |
| Physics-to-Deform Mapping | Deformation_And_Corrective_Contract — Mapping |
| Clavicle Mapping | Deformation_And_Corrective_Contract — Clavicle decision |
| Runtime Correctives | Deformation_And_Corrective_Contract — Source truth and parity |
| Character Data Architecture | Data_Lifecycle_Network_Contracts — Configuration |
| Runtime Data Contracts | Runtime_Data_Contracts.json; Configuration_Schema.json |
| Character Lifecycle | Data_Lifecycle_Network_Contracts — Lifecycle transaction |
| Network Physics Authority | Data_Lifecycle_Network_Contracts — Network decision |
| Gameplay Integration | Data_Lifecycle_Network_Contracts; Legacy_Migration_Matrix |
| Diagnostics and Performance | Diagnostics_And_Performance_Design; Phase_Acceptance_Criteria.json |

Naming aliases: `Physics_Body_Candidates.json` covers R06_Physics_Body_Candidates; `Diagrams/Runtime_Component.mmd` is Component Dependency; `Diagrams/Physics_Tick_Sequence.mmd` is Runtime Sequence. Fifteen editable Mermaid graphs have dependency-free SVG companions for offline viewing.

Rebuild package with Tools/ModelMaintenance/build_active_ragdoll_architecture.py from the repository; it retains authored Markdown, regenerates evidence-derived JSON/review/ZIP, validates counts/frames/links and checks protected hashes. The tool reads actual scripts and copies exact prior evidence. No production C# framework is generated.
