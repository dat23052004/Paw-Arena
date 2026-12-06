param([switch]$PrepareOnly, [switch]$PackageOnly)
$ErrorActionPreference = 'Stop'
$projectPath = (Resolve-Path (Join-Path $PSScriptRoot '../..')).Path
$relativeEvidence = 'Docs/Character/ActiveRagdoll/Implementation'
$evidencePath = Join-Path $projectPath $relativeEvidence
$passiveRun = 'Stabilization_20261205_114804'
$causalRun = 'Stabilization_20261205_114631'
$motionName = 'Experimental_Motion_20261205_114912.json'
$automaticName = 'Automatic_Motion_20261205_114915.json'
$armName = 'Arm_Interaction_20261205_114910.json'
$muscleName = 'Whole_Chain_Drive_20261205_114910.json'
$testName = 'EditMode_Stabilization_20261205.xml'
function Read-Evidence([string]$name) { Get-Content -LiteralPath (Join-Path $evidencePath $name) -Raw | ConvertFrom-Json }
function Write-Evidence([string]$name, $value) { $value | ConvertTo-Json -Depth 40 | Set-Content -LiteralPath (Join-Path $evidencePath $name) -Encoding utf8 }
$passive = Read-Evidence ($passiveRun + '/Structural_Comparison.json')
$automatic = Read-Evidence $automaticName
$motion = Read-Evidence $motionName
$arms = Read-Evidence $armName
$parity = Read-Evidence 'Runtime_Corrective_Parity.json'
[xml]$tests = Get-Content -LiteralPath (Join-Path $evidencePath $testName) -Raw
$protection = Read-Evidence 'Protection_Verification.json'
if (!$protection.passed) { throw 'Protected asset verification must pass before packaging.' }
if ($tests.'test-run'.result -ne 'Passed') { throw 'Selected EditMode tests must pass before packaging.' }
$utc = (Get-Date).ToUniversalTime().ToString('o')
$status = 'PHASE 02–10 IMPLEMENTATION CANDIDATE — BLOCKERS REMAIN.'
if (!$PackageOnly) {
$rows = $passive.candidates[0].scenarios
$passiveFinal = [ordered]@{
    status = 'FAIL'; generatedUtc = $utc; source = $passiveRun + '/Structural_Comparison.json'
    runtimeRevision = $passive.runtimeRevision; profileHash = $passive.profileHash
    scope = 'Actual main-project PlayMode; 18 manually stepped passive fixtures, original PGS 24/8 at 50 Hz. NoGravityInitialization is a diagnostic row. Historical passed predicate excludes complete angular acceptance.'
    passed = @($rows | Where-Object passed).Count; executed = $rows.Count
    lifecyclePassed = $passive.lifecyclePassed; lifecycleCycles = $passive.lifecycleCycles
    lifecycleEvidence = $passiveRun + '/Lifecycle_100.json'; scenarios = $rows
}
Write-Evidence 'Passive_Ragdoll_Final_Results.json' $passiveFinal
Write-Evidence 'Runtime_Corrective_Final_Parity.json' ([ordered]@{ status = 'GOLDEN_PARITY_ONLY'; generatedUtc=$utc; report=$parity; limitation='19 source-pose checks do not certify dense driver coverage, branch continuity or visual acceptance.' })
$phaseReasons = @(
    'Original passive baseline fails 8 of 18 fixtures; 419.518 mm peak vs 30 mm gate. Lifecycle 100/100 passes.',
    'P02 fails; finite muscle implementation and selected tests do not close full dynamic joint/muscle acceptance.',
    'Prior gates fail; 19/19 golden parity passes, dense driver/branch/visual/clavicle/tail acceptance remains open.',
    'Prior gates fail; whole-body support/slip/posture/impact recovery is not certified.',
    'Prior gates fail; required soft-arm comparative envelope remains incomplete.',
    'Run mean speed 0.110575 m/s at command 0.8 m/s; automatic sequence anchor 41.287 mm.',
    'Prior gates fail; one launch and reset dedup pass but complete landing/platform/combined-action coverage is missing.',
    'Prior gates fail; actual contact/punch regressions do not certify all independent moving action combinations.',
    'Full-character interaction scope is not completed: no representative KO sustained lift, active resistance, drag or mutual-grab acceptance.'
)
$phases = for ($number = 2; $number -le 10; $number++) {
    [ordered]@{ phase=$number; accepted=$false; status=$(if ($number -in 2,7) {'FAIL'} elseif ($number -eq 10) {'NOT_COMPLETE_BLOCKED'} else {'BLOCKED'}); reason=$phaseReasons[$number-2] }
}
Write-Evidence 'Final_Phase_Acceptance.json' ([ordered]@{
    status=$status; generatedUtc=$utc; structuralThresholdsChanged=$false; productionMigrationPerformed=$false
    phase11_12Ready=$false; phases=@($phases)
    phase10ScopeAmendment='../Character_Grab_Lift_Architecture.md'; evidence='Full_Regression_Results.json'
})
$eventFiles = Get-ChildItem -LiteralPath (Join-Path $evidencePath $passiveRun) -Recurse -File -Filter '*_Structural_Joint_Worst_Events.json'
$eventIndex = foreach ($file in $eventFiles) {
    $eventData = Get-Content -LiteralPath $file.FullName -Raw | ConvertFrom-Json
    [ordered]@{ scenario=$eventData.scenario; firstStep=$eventData.firstStep; firstJoints=$eventData.firstJoints; worstStep=$eventData.worstStep; worstJoint=$eventData.worstJoint; maxAnchor=$eventData.maximumSeparation; evidence=[IO.Path]::GetRelativePath($evidencePath,$file.FullName).Replace('\','/') }
}
Write-Evidence 'Structural_Joint_Worst_Events.json' ([ordered]@{ scope='Index only; each linked raw JSON includes all-joint first/worst windows and a correlated contact CSV.'; events=@($eventIndex); causalComparison=$causalRun + '/Structural_Comparison.json' })
$comparisonRows = foreach ($dir in (Get-ChildItem -LiteralPath $evidencePath -Directory -Filter 'Stabilization_*')) {
    $path = Join-Path $dir.FullName 'Structural_Comparison.json'
    if (!(Test-Path -LiteralPath $path)) { continue }
    $report = Get-Content -LiteralPath $path -Raw | ConvertFrom-Json
    foreach ($candidate in $report.candidates) {
        [ordered]@{ run=$dir.Name; variant=$candidate.name; executed=$candidate.scenarios.Count; positionalPredicatePassed=@($candidate.scenarios | Where-Object passed).Count; maximumAnchor=($candidate.scenarios | Measure-Object maxAnchor -Maximum).Maximum; maximumTwistViolation=($candidate.scenarios | Measure-Object maxAllJointTwistViolationDegrees -Maximum).Maximum; accepted=$false; evidence=$dir.Name + '/Structural_Comparison.json' }
    }
}
$regression = [ordered]@{
    status=$status; generatedUtc=$utc; project=$projectPath; unity='6000.4.2f1'
    editMode=[ordered]@{executed=[int]$tests.'test-run'.total; passed=[int]$tests.'test-run'.passed; failed=[int]$tests.'test-run'.failed; evidence=$testName}
    passive='Passive_Ragdoll_Final_Results.json'; structuralComparisons=@($comparisonRows)
    automatic=[ordered]@{evidence=$automaticName; measurements=$automatic; acceptance=$false}
    motion=[ordered]@{evidence=$motionName; scenarios=$motion.scenarios; acceptance=$false}
    muscle=[ordered]@{evidence=$muscleName; scope='Seven disposable whole-chain diagnostics, not adoption of additional gains.'; acceptance=$false}
    corrective=[ordered]@{evidence='Runtime_Corrective_Final_Parity.json'; passed=@($parity.results | Where-Object pass).Count; executed=$parity.results.Count; acceptance=$false}
    propInteractions=[ordered]@{evidence=$armName; executed=$arms.rows.Count; scope=$arms.scope; acceptance=$false}
    characterGrip=[ordered]@{status='NOT_EXECUTED_FOR_AMENDED_ACCEPTANCE'; incomingOutgoingLifecycle='NOT_COMPLETE'; drag='NOT_ACCEPTED'; fullCharacterLift='NOT_ACCEPTED'; mutualGrab='NOT_ACCEPTED'}
    protectedAssets=$protection; inputAndInteractiveEvidence='Main_Project_Validation.json'
    continuousVideos='NOT_RECORDED; PNGs are diagnostic snapshots only.'
    playerBuild='NOT_RUN'; performanceEnvelope='NOT_CERTIFIED'; fullPhaseAcceptance=$false
}
Write-Evidence 'Full_Regression_Results.json' $regression
$progressPath = Join-Path $evidencePath 'Master_Implementation_Progress.json'
$progressBackup = Join-Path $evidencePath ('Master_Implementation_Progress_BeforeStabilization_' + (Get-Date).ToUniversalTime().ToString('yyyyMMdd_HHmmss') + '.json')
Copy-Item -LiteralPath $progressPath -Destination $progressBackup
$progress = Get-Content -LiteralPath $progressPath -Raw | ConvertFrom-Json
$progress.generatedUtc = $utc; $progress.status = 'IMPLEMENTATION_CANDIDATE_BLOCKERS_REMAIN'; $progress.currentPhase='P02'
$progress.editModeTests = $regression.editMode
$progress.experimentalMotionEvidence=$motionName; $progress.automaticMotionEvidence=$automaticName
$progress.automaticMotionMeasurements=$automatic; $progress.armInteractionEvidence=$armName
$progress.experimentalMotionMeasurements=$motion.scenarios
$progress.remainingAcceptanceGaps=@($phaseReasons)
$progress | Add-Member -NotePropertyName stabilizationReview -NotePropertyValue ([ordered]@{ finalAcceptance='Final_Phase_Acceptance.json'; regression='Full_Regression_Results.json'; rootCause='Structural_Physics_Root_Cause_Report.md'; accepted=$false }) -Force
$progress.phases[0].tests += [pscustomobject]@{name='MainProjectFinalBaseline'; executed=$rows.Count; passed=$passiveFinal.passed; failed=$rows.Count-$passiveFinal.passed; skipped=0; lifecycleCycles=100; lifecyclePassed=$passive.lifecyclePassed; evidence='Passive_Ragdoll_Final_Results.json'}
$progress.phases[0].status='IMPLEMENTED_NOT_ACCEPTED'
foreach ($phase in $progress.phases | Select-Object -Skip 1) {
    $phase.status=$(if ($phase.phase -eq 'P10') {'NOT_COMPLETE_BLOCKED'} else {'IMPLEMENTED_NOT_ACCEPTED'})
    $phase | Add-Member -NotePropertyName blockedBy -NotePropertyValue 'P02 structural gate fails; no downstream promotion.' -Force
}
$progress | ConvertTo-Json -Depth 40 | Set-Content -LiteralPath $progressPath -Encoding utf8
}
if ($PrepareOnly) { Write-Output 'Prepared consolidated candidate evidence; package not yet created.'; exit }

$reviewPath = Join-Path $projectPath 'Docs/Character/ActiveRagdoll/PawArena_ActiveRagdoll_Phase02_10_Final_Review'
$zipPath = $reviewPath + '_Essential_Review.zip'
# Match the specifically requested archive name.
$zipPath = Join-Path (Split-Path -Parent $reviewPath) 'PawArena_ActiveRagdoll_Phase02_10_Final_Essential_Review.zip'
if ((Test-Path -LiteralPath $reviewPath) -or (Test-Path -LiteralPath $zipPath)) { throw 'Review output already exists; preserve it and choose a new dated destination before rerunning.' }
New-Item -ItemType Directory -Path $reviewPath | Out-Null
$sources = [System.Collections.Generic.List[string]]::new()
foreach ($name in @('Master_Implementation_Completion_Report.md','Structural_Physics_Root_Cause_Report.md','Prototype_User_Guide.md','Stabilization_Experiment_Contract.md','Main_Project_Validation.json','Full_Regression_Results.json','Final_Phase_Acceptance.json','Passive_Ragdoll_Final_Results.json','Runtime_Corrective_Final_Parity.json','Structural_Joint_Worst_Events.json','Master_Implementation_Progress.json','Protection_Verification.json',$motionName,$automaticName,$armName,$muscleName,$testName)) {
    $sources.Add((Join-Path $evidencePath $name))
}
foreach ($name in @($passiveRun,$causalRun,'Motion_Captures_20261205_114912','Interactive_Captures_20261205')) {
    Get-ChildItem -LiteralPath (Join-Path $evidencePath $name) -Recurse -File | ForEach-Object {$sources.Add($_.FullName)}
}
Get-ChildItem -LiteralPath $evidencePath -Directory -Filter 'Stabilization_*' | ForEach-Object {
    $path=Join-Path $_.FullName 'Structural_Comparison.json'; if (Test-Path -LiteralPath $path) {$sources.Add($path)}
}
foreach ($relative in @('Assets/_Project/Scripts/Gameplay/Characters/PhysicsFirst','Assets/_Project/Scripts/Editor/PhysicsFirst','Assets/_Project/Prefabs/Characters/Cat/R06/PhysicsFirst','Assets/_Project/ScriptableObjects/Characters/R06/PhysicsFirst')) {
    Get-ChildItem -LiteralPath (Join-Path $projectPath $relative) -Recurse -File | ForEach-Object {$sources.Add($_.FullName)}
}
foreach ($relative in @('Assets/_Project/Scenes/Tests/PawArena_R06_MotionExperimental.unity','Assets/_Project/Scenes/Tests/PawArena_R06_MotionExperimental.unity.meta','Assets/_Project/Scenes/Tests/PawArena_R06_PassiveFoundation.unity','Assets/_Project/Scenes/Tests/PawArena_R06_PassiveFoundation.unity.meta','Docs/Character/ActiveRagdoll/Character_Grab_Lift_Architecture.md','Docs/Character/ActiveRagdoll/Phase_Acceptance_Criteria.json','Tools/ModelMaintenance/Export-R06StabilizationReview.ps1','Tools/ModelMaintenance/Save-R06P02Checkpoint.ps1','Tools/ModelMaintenance/Protect-R06Implementation.ps1')) {$sources.Add((Join-Path $projectPath $relative))}
$manifest = foreach ($source in ($sources | Sort-Object -Unique)) {
    $resolved=(Resolve-Path -LiteralPath $source).Path
    if (!$resolved.StartsWith($projectPath + [IO.Path]::DirectorySeparatorChar,[StringComparison]::OrdinalIgnoreCase)) {throw 'Source escaped the project.'}
    $relative=[IO.Path]::GetRelativePath($projectPath,$resolved)
    $destination=Join-Path $reviewPath $relative
    New-Item -ItemType Directory -Path ([IO.Path]::GetDirectoryName($destination)) -Force | Out-Null
    Copy-Item -LiteralPath $resolved -Destination $destination
    $hash=(Get-FileHash -LiteralPath $resolved -Algorithm SHA256).Hash
    if ((Get-FileHash -LiteralPath $destination -Algorithm SHA256).Hash -ne $hash) {throw 'Copy hash mismatch.'}
    [ordered]@{path=$relative.Replace('\','/'); sha256=$hash}
}
[ordered]@{status=$status; generatedUtc=$utc; sourceRevision=(git -C $projectPath rev-parse HEAD); sourceScope='Uncommitted candidate snapshot; HEAD alone is not the implementation revision.'; files=@($manifest)} | ConvertTo-Json -Depth 8 | Set-Content -LiteralPath (Join-Path $reviewPath 'Manifest.json') -Encoding utf8
@'
# R06 essential review — candidate with blockers

Start with Docs/Character/ActiveRagdoll/Implementation/Master_Implementation_Completion_Report.md.
No Phase 02–10 acceptance or Phase 11–12 readiness is claimed. Final_Phase_Acceptance.json is authoritative for this candidate.
The archive includes candidate code/configuration, original experimental scenes, current measurements and selected raw failure windows. It is not a full standalone Unity project: protected R06 source/imported assets and package dependencies remain in the original Paw Arena workspace.
Historical failed experiments remain in the workspace. Full raw contact streams for rejected parameter sweeps are not duplicated here; their comparison reports are included. The final baseline and causal-intervention streams are included in full.
There are no continuous acceptance videos. Diagnostic PNGs must not be presented as continuous gameplay evidence.
'@ | Set-Content -LiteralPath (Join-Path $reviewPath 'README.md') -Encoding utf8
Compress-Archive -LiteralPath $reviewPath -DestinationPath $zipPath -CompressionLevel Optimal
[ordered]@{review=$reviewPath; archive=$zipPath; files=$manifest.Count; archiveBytes=(Get-Item -LiteralPath $zipPath).Length; sha256=(Get-FileHash -LiteralPath $zipPath -Algorithm SHA256).Hash} | ConvertTo-Json
