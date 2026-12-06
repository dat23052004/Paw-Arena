$ErrorActionPreference = 'Stop'
$projectPath = (Resolve-Path (Join-Path $PSScriptRoot '../..')).Path
$probePath = Join-Path $projectPath 'Builds/R06MotionProbe'
$relative = 'Docs/Character/ActiveRagdoll/Implementation'
$sourcePath = Join-Path $probePath $relative
$outputPath = Join-Path $projectPath $relative

# Copy measurements, never acceptance flags or the protected source asset inventory.
$patterns = @('Experimental_Motion_*.json', 'Automatic_Motion_*.json', 'Whole_Chain_Drive_*.json',
    'Gait_Diagnostic_*.json', 'Arm_Interaction_*.json', 'Runtime_Corrective_Parity.json')
foreach ($pattern in $patterns) {
    Get-ChildItem -LiteralPath $sourcePath -Filter $pattern -File | ForEach-Object {
        Copy-Item -LiteralPath $_.FullName -Destination (Join-Path $outputPath $_.Name) -Force
    }
}
foreach ($pattern in @('Motion_Captures_*', 'Arm_Captures_*')) {
    Get-ChildItem -LiteralPath $sourcePath -Filter $pattern -Directory | ForEach-Object {
        $targetPath = Join-Path $outputPath $_.Name
        New-Item -ItemType Directory -Path $targetPath -Force | Out-Null
        Get-ChildItem -LiteralPath $_.FullName -File | ForEach-Object {
            Copy-Item -LiteralPath $_.FullName -Destination (Join-Path $targetPath $_.Name) -Force
        }
    }
}
function Read-Latest([string]$pattern) {
    $file = Get-ChildItem -LiteralPath $sourcePath -Filter $pattern -File | Sort-Object Name -Descending | Select-Object -First 1
    if (!$file) { throw "Missing measured evidence: $pattern" }
    return @{ name = $file.Name; data = Get-Content -LiteralPath $file.FullName -Raw | ConvertFrom-Json }
}
$motion = Read-Latest 'Experimental_Motion_20*.json'
$automatic = Read-Latest 'Automatic_Motion_20*.json'
$arms = Read-Latest 'Arm_Interaction_20*.json'
$correctives = Get-Content -LiteralPath (Join-Path $sourcePath 'Runtime_Corrective_Parity.json') -Raw | ConvertFrom-Json
$progressFile = Join-Path $outputPath 'Master_Implementation_Progress.json'
$progress = Get-Content -LiteralPath $progressFile -Raw | ConvertFrom-Json
$progress.generatedUtc = (Get-Date).ToUniversalTime().ToString('o')
$progress.experimentalScope = 'User-authorized parallel prototype, NOT acceptance. Finite muscles, 22-bone physical presentation, 72 source-expression correctives, standing/run/jump, independent punch/reach/grip/lift, stun/knockout cleanup. P02 and downstream acceptance remain unresolved.'
$progress.experimentalMotionEvidence = $motion.name
$progress.experimentalMotionMeasurements = @($motion.data.scenarios | Select-Object scenario,finalState,finite,allDynamic,maxAnchor,maxTilt,finalPelvisY,planarTravel,jumpRise,acceptedJumps,passiveDrivesZero)
$progress.automaticMotionEvidence = $automatic.name
$progress.automaticMotionMeasurements = $automatic.data
$progress | Add-Member -Force NoteProperty armInteractionEvidence $arms.name
$progress | Add-Member -Force NoteProperty correctiveEvidence 'Runtime_Corrective_Parity.json'
$progress | Add-Member -Force NoteProperty remainingAcceptanceGaps @(
    'P02 angular and positional stability is not accepted.',
    'Run speed, step mechanics and automatic anchor separation fail the intended envelope.',
    'Load lift observations do not establish all required hold/movement/combination scenarios.',
    'Dense corrective continuity, clavicle/tail behavior and visual acceptance remain incomplete.',
    'Main-project production compilation, slopes/platforms, multi-actor lifecycle and performance envelope are not certified by isolated tests.'
)
foreach ($phase in $progress.phases) {
    if ($phase.phase -eq 'P02') { continue }
    $phase.status = 'EXPERIMENTAL_PARTIAL_NOT_ACCEPTED'
    if ($phase.phase -eq 'P04') {
        $phase.tests = @(@{ name='18 recorded source poses plus return-to-neutral'; executed=$correctives.results.Count; passed=$correctives.pass; evidence='Runtime_Corrective_Parity.json'; accepted=$false })
        $phase.testsExecuted = $correctives.results.Count
    } elseif ($phase.phase -in 'P09','P10') {
        $phase.tests = @(@{ name='Actual contact, load and lifecycle fixtures'; executed=$arms.data.rows.Count; evidence=$arms.name; accepted=$false; scope=$arms.data.scope })
        $phase.testsExecuted = $arms.data.rows.Count
    } else {
        $phase.tests = @(@{ name='Shared whole-character smoke, not complete phase validation'; executed=$motion.data.scenarios.Count; evidence=$motion.name; accepted=$false; scope=$motion.data.scope })
        $phase.testsExecuted = $motion.data.scenarios.Count
    }
}
$testPath = Join-Path $outputPath 'EditMode_Actions_20261205.xml'
[xml]$test = Get-Content -LiteralPath $testPath
$progress.editModeTests.total = $test.'test-run'.total
$progress.editModeTests.passed = $test.'test-run'.passed
$progress.editModeTests.failed = $test.'test-run'.failed
$progress.editModeTests.runUtc = $test.'test-run'.'end-time'
$testEnd = [DateTimeOffset]::Parse($test.'test-run'.'end-time').UtcDateTime
$progress.editModeTests.mainSourceFilesModifiedAfterTest = @(Get-ChildItem -LiteralPath (Join-Path $projectPath 'Assets/_Project/Scripts/Gameplay/Characters/PhysicsFirst'),(Join-Path $projectPath 'Assets/_Project/Scripts/Editor/PhysicsFirst') -Recurse -File -Filter '*.cs' |
    Where-Object LastWriteTimeUtc -gt $testEnd | ForEach-Object { [IO.Path]::GetRelativePath($projectPath, $_.FullName) })
$progress | ConvertTo-Json -Depth 20 | Set-Content -LiteralPath $progressFile -Encoding utf8
$sourceChecks = @()
foreach ($folder in @('Assets/_Project/Scripts/Gameplay/Characters/PhysicsFirst', 'Assets/_Project/Scripts/Editor/PhysicsFirst',
    'Assets/_Project/ScriptableObjects/Characters/R06/PhysicsFirst')) {
    Get-ChildItem -LiteralPath (Join-Path $projectPath $folder) -Recurse -File | Where-Object Extension -in '.cs','.asmdef','.json','.asset' | ForEach-Object {
        $fileRelative = [IO.Path]::GetRelativePath($projectPath, $_.FullName).Replace('\','/')
        $probeFile = Join-Path $probePath $fileRelative
        $mainHash = (Get-FileHash -LiteralPath $_.FullName -Algorithm SHA256).Hash
        $probeHash = if (Test-Path -LiteralPath $probeFile) { (Get-FileHash -LiteralPath $probeFile -Algorithm SHA256).Hash } else { $null }
        $sourceChecks += [ordered]@{ path=$fileRelative; mainSha256=$mainHash; testedCopySha256=$probeHash; match=$mainHash -eq $probeHash }
    }
}
[ordered]@{ scope='Main candidate source/config versus isolated test copy at evidence synchronization; not production-build acceptance.';
    utc=(Get-Date).ToUniversalTime().ToString('o'); allMatched=@($sourceChecks | Where-Object { !$_.match }).Count -eq 0; files=$sourceChecks } |
    ConvertTo-Json -Depth 7 | Set-Content -LiteralPath (Join-Path $outputPath 'Candidate_Source_Verification.json') -Encoding utf8
Write-Output "Evidence synchronized: $($motion.name), $($automatic.name), $($arms.name). No acceptance promoted."
