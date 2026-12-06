$ErrorActionPreference = 'Stop'
$projectPath = (Resolve-Path (Join-Path $PSScriptRoot '../..')).Path
$probePath = Join-Path $projectPath 'Builds/R06MotionProbe'
$folders = @('ProjectSettings', 'Packages', 'Assets/_Project/Settings/Rendering',
    'Assets/_Project/Models/Characters/Cat/R06', 'Assets/_Project/Materials/Characters/Cat/R06',
    'Assets/_Project/Prefabs/Characters/Cat/R06', 'Assets/_Project/ScriptableObjects/Characters/R06/PhysicsFirst',
    'Assets/_Project/Scripts/Gameplay/Characters/PhysicsFirst', 'Assets/_Project/Scripts/Editor/PhysicsFirst')
foreach ($relative in $folders) {
    $sourcePath = Join-Path $projectPath $relative
    if (!(Test-Path -LiteralPath $sourcePath)) { continue }
    Get-ChildItem -LiteralPath $sourcePath -File -Recurse | ForEach-Object {
        $targetPath = Join-Path (Join-Path $probePath $relative) ([IO.Path]::GetRelativePath($sourcePath, $_.FullName))
        New-Item -ItemType Directory -Path (Split-Path $targetPath) -Force | Out-Null
        Copy-Item -LiteralPath $_.FullName -Destination $targetPath -Force
    }
}
foreach ($relative in @('Assets/_Project/Scripts/Gameplay/Characters/CharacterBoneRegistry.cs',
    'Assets/_Project/Scripts/Gameplay/Characters/CharacterBoneRegistry.cs.meta',
    'Assets/_Project/Scripts/Editor/Characters/R06SourceWeightsImporter.cs',
    'Assets/_Project/Scripts/Editor/Characters/R06SourceWeightsImporter.cs.meta',
    'Blender/Characters/Unity_Integration_Review/Blender_Pose_Probes.json',
    'Blender/Characters/Unity_Integration_Review/Unity_Pose_Probes.json')) {
    $targetPath = Join-Path $probePath $relative
    New-Item -ItemType Directory -Path (Split-Path $targetPath) -Force | Out-Null
    Copy-Item -LiteralPath (Join-Path $projectPath $relative) -Destination $targetPath -Force
}
New-Item -ItemType Directory -Path (Join-Path $probePath 'Assets/_Project/Scenes/Tests'),(Join-Path $probePath 'Docs/Character/ActiveRagdoll/Implementation') -Force | Out-Null
Write-Output $probePath
