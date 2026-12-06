param()
$ErrorActionPreference = 'Stop'
$projectPath = (Resolve-Path (Join-Path $PSScriptRoot '../..')).Path
$outputPath = Join-Path $projectPath 'Docs/Character/ActiveRagdoll/Implementation'
$comparisonPath = Join-Path $outputPath 'Solver_Comparison'
$runs = @()
foreach ($candidate in @(Get-ChildItem -LiteralPath $comparisonPath -Directory | Select-Object -ExpandProperty Name | Sort-Object)) {
    $folder = Join-Path $comparisonPath $candidate
    $reportPath = Join-Path $folder 'Evidence/Passive_Ragdoll_Test_Results.json'
    if (!(Test-Path -LiteralPath $reportPath)) { continue }
    $report = Get-Content -LiteralPath $reportPath -Raw | ConvertFrom-Json
    $automatic = Get-Content -LiteralPath (Join-Path $folder 'Evidence/Automatic_Passive_Latest.json') -Raw | ConvertFrom-Json
    $runs += [ordered]@{
        candidate = $candidate; run = $report.run; profileHash = $report.profileHash
        fixedStepSeconds = $report.step
        numericPassed = @($report.scenarios | Where-Object passed).Count
        numericTotal = $report.scenarios.Count; numericSuitePassed = $report.allPassed
        lifecyclePassed = $report.lifecyclePassed
        automaticSmokePassed = $automatic.passed
        maximumAnchorMetres = ($report.scenarios | Measure-Object maxAnchor -Maximum).Maximum
        maximumHingeOvershootDegrees = ($report.scenarios | Measure-Object maxHingeLimitViolationDegrees -Maximum).Maximum
        maximumLockedSwingDegrees = ($report.scenarios | Measure-Object maxLockedSwingDegrees -Maximum).Maximum
        maximumAllJointTwistViolationDegrees = ($report.scenarios | Measure-Object maxAllJointTwistViolationDegrees -Maximum).Maximum
        failed = @($report.scenarios | Where-Object { !$_.passed } | Select-Object scenario,maxAnchor,settledAnchor,settledPenetration,persistentPenetrations,maxSpeed,maxAngularSpeed,energyFirstHalf,energyLastHalf)
        report = "Solver_Comparison/$candidate/Evidence/Passive_Ragdoll_Test_Results.json"
        reportSha256 = (Get-FileHash -LiteralPath $reportPath -Algorithm SHA256).Hash
        phaseAccepted = $false
    }
}
$comparison = [ordered]@{
    generatedUtc = (Get-Date).ToUniversalTime().ToString('o')
    scope = 'Isolated numerical solver experiments; not production, not complete angular/visual/gameplay acceptance.'
    mainSolverSetting = (Select-String -LiteralPath (Join-Path $projectPath 'ProjectSettings/DynamicsManager.asset') -Pattern 'm_SolverType:').Line.Trim()
    runs = $runs
}
$comparison | ConvertTo-Json -Depth 10 | Set-Content -LiteralPath (Join-Path $comparisonPath 'Summary.json') -Encoding utf8
$phaseTests = @($runs | ForEach-Object {
    [ordered]@{ name = $_.candidate; executed = $_.numericTotal; passed = $_.numericPassed;
        failed = $_.numericTotal - $_.numericPassed; skipped = 0; lifecycleCycles = 100;
        lifecyclePassed = $_.lifecyclePassed; automaticSmokePassed = $_.automaticSmokePassed; evidence = $_.report }
})
$phases = @([ordered]@{
    phase = 'P02'; status = 'IMPLEMENTED_NOT_ACCEPTED'; checkpoint = $null
    tests = $phaseTests
    blockers = @('Main project PGS candidate fails stability gates.', 'Isolated TGS is not deployed; angular and visual acceptance remain incomplete.')
    knownLimitations = @('Numeric pass count includes no-gravity initialization diagnostic.', 'Automatic tests are two smoke scenarios, not complete gameplay acceptance.', 'No runtime visual/corrective acceptance; angular overshoot remains unresolved.')
    nextDependency = 'P03 requires accepted P02'
})
foreach ($number in 3..10) {
    $experimental = $number -le 8 -and (Test-Path -LiteralPath (Join-Path $outputPath 'Experimental_Motion_Assets.json'))
    $phaseStatus = if ($experimental) { 'EXPERIMENTAL_PARTIAL_NOT_ACCEPTED' } else { 'NOT_IMPLEMENTED' }
    $phases += [ordered]@{ phase = ('P{0:D2}' -f $number); status = $phaseStatus; checkpoint = $null;
        tests = @(); testsExecuted = 0; blockedBy = 'Acceptance still requires prior gates; user authorized parallel experimental development only.';
        nextDependency = ('P{0:D2}' -f ($number - 1)) }
}
$testPath = Join-Path $outputPath 'EditMode_Results.xml'
if (Test-Path -LiteralPath (Join-Path $outputPath 'Motion_EditMode_Final.xml')) { $testPath = Join-Path $outputPath 'Motion_EditMode_Final.xml' }
[xml]$tests = Get-Content -LiteralPath $testPath -Raw
$testEndUtc = [DateTimeOffset]::Parse($tests.'test-run'.'end-time').UtcDateTime
$sourceRoots = @('Assets/_Project/Scripts/Gameplay/Characters/PhysicsFirst', 'Assets/_Project/Scripts/Editor/PhysicsFirst')
$newerSources = @($sourceRoots | ForEach-Object {
    Get-ChildItem -LiteralPath (Join-Path $projectPath $_) -Recurse -File -Filter '*.cs' |
        Where-Object { $_.LastWriteTimeUtc -gt $testEndUtc } |
        ForEach-Object { [IO.Path]::GetRelativePath($projectPath, $_.FullName) }
})
$progress = [ordered]@{
    generatedUtc = $comparison.generatedUtc
    status = 'IN_PROGRESS_NOT_ACCEPTED'; currentPhase = 'P02'; phases = $phases
    sourceRevision = (git -C $projectPath rev-parse HEAD)
    sourceRevisionScope = 'HEAD only; candidate changes are uncommitted and require diagnostic checkpoint manifest.'
    editModeTests = @{ total = $tests.'test-run'.total; passed = $tests.'test-run'.passed; failed = $tests.'test-run'.failed;
        runUtc = $tests.'test-run'.'start-time'; mainSourceFilesModifiedAfterTest = $newerSources;
        limitation = 'EditMode results certify the selected static regression tests only. Source timestamps are a staleness hint, not proof of runtime scenario execution; use each archived scenario report.' }
    solverComparison = 'Solver_Comparison/Summary.json'
    productionMigrationPerformed = $false; globalPhysicsSettingsChanged = $false
    diagnosticScene = 'Assets/_Project/Scenes/Tests/PawArena_R06_PassiveFoundation.unity'
    experimentalScene = 'Assets/_Project/Scenes/Tests/PawArena_R06_MotionExperimental.unity'
    experimentalScope = 'User authorized parallel movement prototype, not phase acceptance. Finite muscles, 22-bone mapper without corrective evaluator, initial standing/soft arms/run/jump. Punch/grab/lift absent.'
    playablePrototypeAccepted = $false
}
$motionRuns = @(Get-ChildItem -LiteralPath $outputPath -Filter 'Experimental_Motion_2*.json' | Sort-Object Name)
if ($motionRuns.Count -gt 0) {
    $motionFile = $motionRuns[-1]
    $motion = Get-Content -LiteralPath $motionFile.FullName -Raw | ConvertFrom-Json
    $progress['experimentalMotionEvidence'] = $motionFile.Name
    $progress['experimentalMotionMeasurements'] = @($motion.scenarios | Select-Object scenario,finalState,finite,allDynamic,maxAnchor,maxTilt,finalPelvisY,planarTravel,jumpRise,acceptedJumps,passiveDrivesZero)
    foreach ($phase in $phases | Where-Object status -eq 'EXPERIMENTAL_PARTIAL_NOT_ACCEPTED') {
        $phase.tests = @([ordered]@{ name = 'Shared whole-character experimental smoke'; executed = $motion.scenarios.Count;
            accepted = $false; evidence = $motionFile.Name; scope = $motion.scope })
        $phase.testsExecuted = $motion.scenarios.Count
    }
}
$automaticMotionRuns = @(Get-ChildItem -LiteralPath $outputPath -Filter 'Automatic_Motion_2*.json' | Sort-Object Name)
if ($automaticMotionRuns.Count -gt 0) {
    $progress['automaticMotionEvidence'] = $automaticMotionRuns[-1].Name
    $progress['automaticMotionMeasurements'] = Get-Content -LiteralPath $automaticMotionRuns[-1].FullName -Raw | ConvertFrom-Json
}
$progress | ConvertTo-Json -Depth 10 | Set-Content -LiteralPath (Join-Path $outputPath 'Master_Implementation_Progress.json') -Encoding utf8
$comparison | ConvertTo-Json -Depth 10
