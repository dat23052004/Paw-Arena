$ErrorActionPreference = 'Stop'
$projectPath = (Resolve-Path (Join-Path $PSScriptRoot '../..')).Path
$probePath = Join-Path $projectPath 'Builds/R06ImplementationProbe'
New-Item -ItemType Directory -Path $probePath -Force | Out-Null
$folders = @('ProjectSettings', 'Packages', 'Assets/_Project/Settings/Rendering',
    'Assets/_Project/Models/Characters/Cat/R06', 'Assets/_Project/Materials/Characters/Cat/R06',
    'Assets/_Project/Prefabs/Characters/Cat/R06', 'Assets/_Project/Scripts/Gameplay/Characters/PhysicsFirst',
    'Assets/_Project/Scripts/Editor/PhysicsFirst', 'Docs/Character/ActiveRagdoll')
foreach ($relative in $folders) {
    $sourcePath = Join-Path $projectPath $relative
    $destinationPath = Join-Path $probePath $relative
    New-Item -ItemType Directory -Path $destinationPath -Force | Out-Null
    Get-ChildItem -LiteralPath $sourcePath -File -Recurse | ForEach-Object {
        $targetPath = Join-Path $destinationPath ([IO.Path]::GetRelativePath($sourcePath, $_.FullName))
        New-Item -ItemType Directory -Path (Split-Path $targetPath) -Force | Out-Null
        Copy-Item -LiteralPath $_.FullName -Destination $targetPath -Force
    }
}
foreach ($relative in @('Assets/_Project/Scripts/Gameplay/Characters/CharacterBoneRegistry.cs',
    'Assets/_Project/Scripts/Gameplay/Characters/CharacterBoneRegistry.cs.meta',
    'Assets/_Project/Scripts/Editor/Characters/R06SourceWeightsImporter.cs',
    'Assets/_Project/Scripts/Editor/Characters/R06SourceWeightsImporter.cs.meta')) {
    $destinationPath = Join-Path $probePath $relative
    New-Item -ItemType Directory -Path (Split-Path $destinationPath) -Force | Out-Null
    Copy-Item -LiteralPath (Join-Path $projectPath $relative) -Destination $destinationPath -Force
}
New-Item -ItemType Directory -Path (Join-Path $probePath 'Assets/_Project/Scenes/Tests') -Force | Out-Null
Write-Output $probePath
