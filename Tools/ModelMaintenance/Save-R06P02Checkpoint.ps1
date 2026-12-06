param([switch]$IncludeMotion, [switch]$IncludeRecovery)
$ErrorActionPreference = 'Stop'
$projectPath = (Resolve-Path (Join-Path $PSScriptRoot '../..')).Path
$evidenceRelative = 'Docs/Character/ActiveRagdoll/Implementation'
$evidencePath = Join-Path $projectPath $evidenceRelative
$checkpointId = $(if ($IncludeRecovery) { 'FOUNDATION_RECOVERY_NOT_ACCEPTED_' } elseif ($IncludeMotion) { 'MOTION_EXPERIMENTAL_NOT_ACCEPTED_' } else { 'P02_DIAGNOSTIC_NOT_ACCEPTED_' }) + (Get-Date).ToUniversalTime().ToString('yyyyMMdd_HHmmss')
$checkpointPath = Join-Path $evidencePath ('Checkpoints/' + $checkpointId)
if (Test-Path -LiteralPath $checkpointPath) { throw 'Refusing to overwrite a checkpoint.' }
$progressPath = Join-Path $evidencePath 'Master_Implementation_Progress.json'
if (Test-Path -LiteralPath $progressPath) {
    $progress = Get-Content -LiteralPath $progressPath -Raw | ConvertFrom-Json
    $progress.phases[0].checkpoint = $checkpointId
    $progress | ConvertTo-Json -Depth 15 | Set-Content -LiteralPath $progressPath -Encoding utf8
}
$roots = @(
    'Assets/_Project/Scripts/Gameplay/Characters/PhysicsFirst',
    'Assets/_Project/Scripts/Editor/PhysicsFirst',
    'Assets/_Project/Prefabs/Characters/Cat/R06/PhysicsFirst',
    'Assets/_Project/ScriptableObjects/Characters/R06/PhysicsFirst'
)
$files = [System.Collections.Generic.List[string]]::new()
foreach ($relative in $roots) {
    Get-ChildItem -LiteralPath (Join-Path $projectPath $relative) -File -Recurse | ForEach-Object { $files.Add($_.FullName) }
    $folderMeta = Join-Path $projectPath ($relative + '.meta')
    if (Test-Path -LiteralPath $folderMeta) { $files.Add($folderMeta) }
}
foreach ($relative in @('Assets/_Project/Scenes/Tests/PawArena_R06_PassiveFoundation.unity',
    'Assets/_Project/Scenes/Tests/PawArena_R06_PassiveFoundation.unity.meta',
    'Tools/ModelMaintenance/Protect-R06Implementation.ps1', 'Tools/ModelMaintenance/Save-R06P02Checkpoint.ps1',
    'Tools/ModelMaintenance/New-R06SolverProbe.ps1', 'Tools/ModelMaintenance/R06SolverCandidate.cs.txt',
    'Tools/ModelMaintenance/Summarize-R06SolverEvidence.ps1', 'Tools/ModelMaintenance/Archive-R06SolverExperiment.ps1')) {
    $files.Add((Join-Path $projectPath $relative))
}
foreach ($relative in @('Tools/ModelMaintenance/Export-R06StabilizationReview.ps1',
    'Docs/Character/ActiveRagdoll/Character_Grab_Lift_Architecture.md',
    'Docs/Character/ActiveRagdoll/Phase_Acceptance_Criteria.json')) {
    $candidatePath = Join-Path $projectPath $relative
    if (Test-Path -LiteralPath $candidatePath) { $files.Add($candidatePath) }
}
Get-ChildItem -LiteralPath $evidencePath -Directory -Filter 'Stabilization_*' | ForEach-Object {
    Get-ChildItem -LiteralPath $_.FullName -File -Recurse | ForEach-Object { $files.Add($_.FullName) }
}
Get-ChildItem -LiteralPath $evidencePath -Directory -Filter 'Interactive_Captures_*' | ForEach-Object {
    Get-ChildItem -LiteralPath $_.FullName -File -Recurse | ForEach-Object { $files.Add($_.FullName) }
}
if ($IncludeRecovery) {
    $files.Add((Join-Path $projectPath 'Tools/ModelMaintenance/Export-R06FoundationRecovery.ps1'))
    Get-ChildItem -LiteralPath $evidencePath -Directory -Filter 'Recovery_*' | ForEach-Object {
        Get-ChildItem -LiteralPath $_.FullName -File -Recurse | ForEach-Object { $files.Add($_.FullName) }
    }
    Get-ChildItem -LiteralPath (Join-Path $projectPath 'Logs') -File -Filter 'R06_Foundation_Recovery_*.log' | ForEach-Object { $files.Add($_.FullName) }
}
if ($IncludeMotion) {
    foreach ($relative in @('Assets/_Project/Scenes/Tests/PawArena_R06_MotionExperimental.unity', 'Assets/_Project/Scenes/Tests/PawArena_R06_MotionExperimental.unity.meta')) {
        $files.Add((Join-Path $projectPath $relative))
    }
    foreach ($relative in @('Tools/ModelMaintenance/Export-R06CorrectiveProfile.ps1', 'Tools/ModelMaintenance/Sync-R06MotionProbe.ps1', 'Tools/ModelMaintenance/Sync-R06MotionEvidence.ps1')) {
        $files.Add((Join-Path $projectPath $relative))
    }
    foreach ($relative in @('Logs/R06_Actions09_Isolated.log', 'Logs/R06_Actions08_Isolated.log', 'Logs/R06_Actions06_Isolated.log', 'Logs/R06_EditMode_Actions_Final.log')) {
        $logPath = Join-Path $projectPath $relative
        if (Test-Path -LiteralPath $logPath) { $files.Add($logPath) }
    }
    Get-ChildItem -LiteralPath $evidencePath -Directory -Filter 'Motion_Captures*' | ForEach-Object {
        Get-ChildItem -LiteralPath $_.FullName -File -Recurse | ForEach-Object { $files.Add($_.FullName) }
    }
    Get-ChildItem -LiteralPath $evidencePath -Directory -Filter 'Arm_Captures*' | ForEach-Object {
        Get-ChildItem -LiteralPath $_.FullName -File -Recurse | ForEach-Object { $files.Add($_.FullName) }
    }
    Get-ChildItem -LiteralPath (Join-Path $evidencePath 'Joint_Frame_Followup') -File | ForEach-Object { $files.Add($_.FullName) }
}
Get-ChildItem -LiteralPath $evidencePath -File | Where-Object Extension -in '.json', '.md', '.xml' | ForEach-Object { $files.Add($_.FullName) }
$comparisonPath = Join-Path $evidencePath 'Solver_Comparison'
if (Test-Path -LiteralPath $comparisonPath) {
    Get-ChildItem -LiteralPath $comparisonPath -File -Recurse | ForEach-Object { $files.Add($_.FullName) }
}
$manifest = @()
foreach ($source in ($files | Sort-Object -Unique)) {
    $resolved = (Resolve-Path -LiteralPath $source).Path
    if (!$resolved.StartsWith($projectPath + [IO.Path]::DirectorySeparatorChar, [StringComparison]::OrdinalIgnoreCase)) { throw 'Snapshot path escaped project.' }
    $relative = [IO.Path]::GetRelativePath($projectPath, $resolved).Replace('\', '/')
    $destination = Join-Path $checkpointPath $relative
    New-Item -ItemType Directory -Path ([IO.Path]::GetDirectoryName($destination)) -Force | Out-Null
    Copy-Item -LiteralPath $resolved -Destination $destination
    $manifest += [ordered]@{ path = $relative; sha256 = (Get-FileHash -LiteralPath $resolved -Algorithm SHA256).Hash }
}
$result = [ordered]@{
    id = $checkpointId
    status = 'DIAGNOSTIC NOT ACCEPTED — not a P02 phase-pass checkpoint'
    sourceRevision = (git -C $projectPath rev-parse HEAD)
    productionFilesIncluded = $false
    rollback = 'Restore only these candidate paths from the snapshot after comparing current hashes. Never reset the whole worktree. Source R06 and V20 remain protected separately.'
    files = $manifest
}
$result | ConvertTo-Json -Depth 8 | Set-Content -LiteralPath (Join-Path $checkpointPath 'Manifest.json') -Encoding utf8
[ordered]@{ checkpoint = $checkpointId; path = $checkpointPath; files = $manifest.Count } | ConvertTo-Json
