param([switch]$Verify)
$ErrorActionPreference = 'Stop'
$projectPath = (Resolve-Path (Join-Path $PSScriptRoot '../..')).Path
$outputPath = Join-Path $projectPath 'Docs/Character/ActiveRagdoll/Implementation'
New-Item -ItemType Directory -Path $outputPath -Force | Out-Null
$checkpointPath = Join-Path $outputPath 'Protected_Asset_Hashes.json'
if ($Verify) {
    $baseline = Get-Content -LiteralPath $checkpointPath -Raw | ConvertFrom-Json -AsHashtable
    $changed = @($baseline.Keys | Where-Object {
        $filePath = Join-Path $projectPath $_
        !(Test-Path -LiteralPath $filePath) -or (Get-FileHash -LiteralPath $filePath -Algorithm SHA256).Hash -ne $baseline[$_]
    })
    $result = @{ passed = $changed.Count -eq 0; count = $baseline.Count; changed = $changed }
    $result | ConvertTo-Json -Depth 5 | Set-Content -LiteralPath (Join-Path $outputPath 'Protection_Verification.json') -Encoding utf8
    $result | ConvertTo-Json -Depth 5
    exit
}
if (Test-Path -LiteralPath $checkpointPath) { throw 'Checkpoint exists; refusing overwrite.' }
$prior = Get-Content -LiteralPath (Join-Path $projectPath 'Docs/Character/ActiveRagdoll/Evidence/Protected_Asset_Hashes.json') -Raw | ConvertFrom-Json -AsHashtable
$hashes = @{}
foreach ($relative in $prior.Keys) {
    $hashes[$relative] = (Get-FileHash -LiteralPath (Join-Path $projectPath $relative) -Algorithm SHA256).Hash
}
$hashes | ConvertTo-Json -Depth 5 | Set-Content -LiteralPath $checkpointPath -Encoding utf8
git status --porcelain=v1 | Set-Content -LiteralPath (Join-Path $outputPath 'Initial_Git_Status.txt') -Encoding utf8
Write-Output "Protected $($hashes.Count) existing files."
