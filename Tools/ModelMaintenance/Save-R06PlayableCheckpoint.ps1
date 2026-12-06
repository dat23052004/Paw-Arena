param()
$ErrorActionPreference = 'Stop'
$projectPath = (Resolve-Path (Join-Path $PSScriptRoot '../..')).Path
$evidenceRelative = 'Docs/Character/ActiveRagdoll/Implementation'
$evidencePath = Join-Path $projectPath $evidenceRelative
$playablePath = Join-Path $evidencePath 'Playable'
$status = Get-Content -LiteralPath (Join-Path $playablePath 'Status.json') -Raw | ConvertFrom-Json
$checkpointId = 'PLAYABLE_PARTIAL_NOT_ACCEPTED_' + (Get-Date).ToUniversalTime().ToString('yyyyMMdd_HHmmss')
$checkpointPath = Join-Path $evidencePath ('Checkpoints/' + $checkpointId)
if (Test-Path -LiteralPath $checkpointPath) { throw 'Refusing to overwrite an existing checkpoint.' }
$files = [System.Collections.Generic.HashSet[string]]::new([StringComparer]::OrdinalIgnoreCase)
foreach ($relative in @(
    'Assets/_Project/Scripts/Gameplay/Characters/PhysicsFirst',
    'Assets/_Project/Scripts/Editor/PhysicsFirst',
    'Assets/_Project/ScriptableObjects/Characters/R06/PhysicsFirst'
)) {
    Get-ChildItem -LiteralPath (Join-Path $projectPath $relative) -File -Recurse | ForEach-Object { [void]$files.Add($_.FullName) }
    [void]$files.Add((Join-Path $projectPath ($relative + '.meta')))
}
foreach ($relative in @(
    'Assets/_Project/Prefabs/Characters/Cat/R06/PhysicsFirst/PF_R06_PlayableCandidate.prefab',
    'Assets/_Project/Prefabs/Characters/Cat/R06/PhysicsFirst/PF_R06_PlayableCandidate.prefab.meta',
    'Assets/_Project/Scenes/Tests/PawArena_R06_PlayablePrototype.unity',
    'Assets/_Project/Scenes/Tests/PawArena_R06_PlayablePrototype.unity.meta',
    'Tools/ModelMaintenance/Save-R06PlayableCheckpoint.ps1',
    'Tools/ModelMaintenance/record_playable_observation.py',
    'Tools/ModelMaintenance/Protect-R06Implementation.ps1',
    "$evidenceRelative/Prototype_User_Guide.md",
    "$evidenceRelative/Master_Implementation_Progress.json",
    "$evidenceRelative/Protected_Asset_Hashes.json",
    "$evidenceRelative/Protection_Verification.json",
    "$evidenceRelative/Playable/Status.json",
    "$evidenceRelative/Playable/Input_Integration.json",
    "$evidenceRelative/Playable/EditMode_20261206.xml",
    $status.formalEngineering.playablePassiveRegression.evidence
)) { [void]$files.Add((Join-Path $projectPath $relative)) }
foreach ($runFile in @($status.primaryEvidence, $status.isolatedLiftEvidence, $status.continuousRecording, $status.isolatedLiftRecording)) {
    [void]$files.Add((Join-Path $playablePath $runFile))
}
$regressionFolder = Split-Path (Join-Path $projectPath $status.formalEngineering.playablePassiveRegression.evidence)
Get-ChildItem -LiteralPath $regressionFolder -File | ForEach-Object { [void]$files.Add($_.FullName) }
$manifest = @()
foreach ($source in ($files | Sort-Object)) {
    $resolved = (Resolve-Path -LiteralPath $source).Path
    if (!$resolved.StartsWith($projectPath + [IO.Path]::DirectorySeparatorChar, [StringComparison]::OrdinalIgnoreCase)) { throw 'Checkpoint source escaped project.' }
    $relative = [IO.Path]::GetRelativePath($projectPath, $resolved).Replace('\', '/')
    $destination = Join-Path $checkpointPath $relative
    New-Item -ItemType Directory -Path ([IO.Path]::GetDirectoryName($destination)) -Force | Out-Null
    Copy-Item -LiteralPath $resolved -Destination $destination
    $hash = (Get-FileHash -LiteralPath $resolved -Algorithm SHA256).Hash
    if ((Get-FileHash -LiteralPath $destination -Algorithm SHA256).Hash -ne $hash) { throw "Checkpoint copy mismatch: $relative" }
    $manifest += [ordered]@{ path = $relative; sha256 = $hash }
}
[ordered]@{
    id = $checkpointId
    status = 'PLAYABLE PARTIAL, NOT ACCEPTED. Loaded hold/drag/lift blocked by structural arm instability.'
    sourceRevision = (git -C $projectPath rev-parse HEAD)
    runtimeRevision = $status.runtimeRevision
    rigFingerprint = $status.rigFingerprint
    scope = 'Experimental code, profiles, saved scene/prefab and selected evidence. Requires existing protected R06 model/material dependencies in this workspace; not a standalone Unity project.'
    rollback = 'Compare current hashes and restore only intended experimental candidate files. Never reset the entire worktree or overwrite protected R06/V20 source assets.'
    files = $manifest
} | ConvertTo-Json -Depth 8 | Set-Content -LiteralPath (Join-Path $checkpointPath 'Manifest.json') -Encoding utf8
$checkpointId | Set-Content -LiteralPath (Join-Path $playablePath 'Latest_Checkpoint.txt') -Encoding utf8
[ordered]@{ checkpoint = $checkpointId; files = $manifest.Count; path = $checkpointPath } | ConvertTo-Json
