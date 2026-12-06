$ErrorActionPreference = 'Stop'
$projectPath = (Resolve-Path (Join-Path $PSScriptRoot '../..')).Path
$probePath = Join-Path $projectPath 'Builds/R06SolverComparison'
if (Test-Path -LiteralPath (Join-Path $probePath 'ProjectSettings/DynamicsManager.asset')) { throw 'Probe already populated; refusing overwrite.' }
$files = @(
    'ProjectSettings/DynamicsManager.asset', 'ProjectSettings/TimeManager.asset', 'ProjectSettings/ProjectVersion.txt',
    'Assets/_Project/Scripts/Gameplay/Characters/PhysicsFirst/CharacterSimulation.cs',
    'Assets/_Project/Scripts/Gameplay/Characters/PhysicsFirst/CharacterSimulation.cs.meta',
    'Assets/_Project/Scripts/Gameplay/Characters/PhysicsFirst/CharacterRigProfile.cs',
    'Assets/_Project/Scripts/Gameplay/Characters/PhysicsFirst/CharacterRigProfile.cs.meta',
    'Assets/_Project/Scripts/Editor/PhysicsFirst/R06PassiveValidation.cs',
    'Assets/_Project/Scripts/Editor/PhysicsFirst/R06AutomaticPassiveProbe.cs',
    'Assets/_Project/Prefabs/Characters/Cat/R06/PhysicsFirst/PF_Cat_R06_PhysicsPrototype.prefab',
    'Assets/_Project/Prefabs/Characters/Cat/R06/PhysicsFirst/PF_Cat_R06_PhysicsPrototype.prefab.meta',
    'Assets/_Project/ScriptableObjects/Characters/R06/PhysicsFirst/Balanced15.asset',
    'Assets/_Project/ScriptableObjects/Characters/R06/PhysicsFirst/Balanced15.asset.meta'
)
foreach ($relative in $files) {
    $target = Join-Path $probePath $relative
    New-Item -ItemType Directory -Path ([IO.Path]::GetDirectoryName($target)) -Force | Out-Null
    Copy-Item -LiteralPath (Join-Path $projectPath $relative) -Destination $target
}
Write-Output $probePath
