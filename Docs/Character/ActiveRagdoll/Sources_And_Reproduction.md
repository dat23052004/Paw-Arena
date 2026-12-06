# Evidence, reproduction and review limits

## Primary sources

Project version: ProjectSettings/ProjectVersion.txt =6000.4.2f1. The serialized TimeManager, DynamicsManager, TagManager, input settings, package manifest/lock and assembly definitions were captured before work in Evidence/Project_Settings_Snapshot.json. Legacy code references include line numbers and SHA-256 in Legacy_Dependency_Map.json; source evidence is not a substitute for runtime regression.

Official Unity6000.4 references consulted:

- [ConfigurableJoint manual](https://docs.unity3d.com/6000.4/Documentation/Manual/class-ConfigurableJoint.html): axes/anchors, drive modes, finite force settings and world/local flags. The project target-rotation derivation is tested independently, not attributed to this manual.
- [SimulationMode.FixedUpdate](https://docs.unity3d.com/6000.4/Documentation/ScriptReference/SimulationMode.FixedUpdate.html): automatic simulation follows FixedUpdate; this motivates previous-completed-tick feedback.
- [Rigidbody interpolation](https://docs.unity3d.com/6000.4/Documentation/Manual/rigidbody-interpolation.html): interpolation delays presentation by one physics update; avoid stacking another interpolation stage.

No third-party ragdoll framework or package was installed. The 2D-oriented code-review skill was used only for applicable ownership, hot-path and lifecycle checks; the actual system is 3D PhysX. Its advice did not authorize production fixes.

## Rebuild documentation

From repository root, run the available Python environment (NumPy required):

```
python Tools/ModelMaintenance/build_active_ragdoll_architecture.py
python Tools/ModelMaintenance/architecture_evidence.py --verify
```

The builder reads current project source and the prior import package, regenerates JSON/HTML/SVG/Mermaid/ZIP, and checks protected hashes. It does not create runtime character components or change assets. Preserve the original checkpoint; do not rerun the checkpoint command without --verify to redefine the baseline.

## Reproduce the isolated engine spike

Use a **separate empty temporary Unity6000.4.2f1 project**. Copy Spikes/R06ArchitectureSpike.cs.txt as Assets/Editor/R06ArchitectureSpike.cs. The output path is explicit for this repository; adjust it deliberately if reproducing on a different machine. Start that temporary project with:

```
Unity.exe -batchmode -nographics -projectPath <temporary-project> -executeMethod PawArena.Editor.Characters.R06ArchitectureSpike.BeginIsolatedPlayMode -logFile <isolated-log>
```

Do not add -quit: the entry method enters PlayMode and the completion callback exits after writing results. Do not run this command on the user's open production project or main gameplay scene. Each case creates its own local PhysicsScene, with two bodies at coincident anchors, gravity disabled and no game assets. DifferentVisualBind checks algebraic offset removal, not actual skinned mesh deformation. MirroredFrame tests a right-handed alternate frame, not an automatically mirrored R06 limb. Dynamic-parent load response and nonzero separated anchor geometry remain follow-up tests.

The final test JSON omits unused asset fields. Historical Failed_Initialization JSON retains the original fixture output, including unpopulated asset fields and temporary-project layer values; these are not R06 measurements. Logs remain in the repository Logs directory; license/host startup details are not bundled.

## Review check

All JSON parses, structural counts/frames/mass/pair coverage and local HTML links are checked by Package_Validation.json. ZIP integrity is tested and size capped below25MiB. The generated page has no CDN, network fetch, analytics or external script requirement; official citations are optional links.

Automated browser viewing of this local file URL was blocked by browser security policy. No alternate browser/server workaround was attempted. Consequently browser-rendered layout is NOT VERIFIED; the user can open the supplied index.html locally. This does not convert source/spike validation into visual gameplay acceptance.

## Version control

Documents live under Docs/Character/ActiveRagdoll, with reproducible tooling under Tools/ModelMaintenance. They are not excluded by gitignore. A scoped staging operation may include only this package and the two new tooling scripts; pre-existing modified fonts, Main, R06 integration files and unrelated directories must remain untouched. No automatic commit or push.
