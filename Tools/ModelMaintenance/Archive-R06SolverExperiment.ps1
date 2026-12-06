param([Parameter(Mandatory=$true)][ValidatePattern('^[A-Za-z0-9_]+$')][string]$Name,
      [Parameter(Mandatory=$true)][string]$ExpectedRevision,
      [Parameter(Mandatory=$true)][string]$LogName)
$ErrorActionPreference = 'Stop'
$projectPath = (Resolve-Path (Join-Path $PSScriptRoot '../..')).Path
$probePath = Join-Path $projectPath 'Builds/R06SolverComparison'
$evidencePath = Join-Path $probePath 'Evidence'
$target = Join-Path $projectPath "Docs/Character/ActiveRagdoll/Implementation/Solver_Comparison/$Name"
if (Test-Path -LiteralPath $target) { throw 'Refusing overwrite of experiment archive.' }
$report = Get-Content -LiteralPath (Join-Path $evidencePath 'Passive_Ragdoll_Test_Results.json') -Raw | ConvertFrom-Json
$automatic = Get-Content -LiteralPath (Join-Path $evidencePath 'Automatic_Passive_Latest.json') -Raw | ConvertFrom-Json
if ($report.builderRevision -ne $ExpectedRevision -or $automatic.profileHash -ne $report.profileHash -or $automatic.run -lt $report.run) { throw 'Stale or mismatched result; not archiving.' }
New-Item -ItemType Directory -Path (Join-Path $target 'Evidence') -Force | Out-Null
foreach ($file in @('Passive_Ragdoll_Test_Results.json',"Passive_Ragdoll_$($report.run).json",'Automatic_Passive_Latest.json',"Automatic_Passive_$($automatic.run).json",'Physics_Body_And_Joint_Inventory.json','Joint_Limit_Sign_Probe.json')) {
    Copy-Item -LiteralPath (Join-Path $evidencePath $file) -Destination (Join-Path $target "Evidence/$file")
}
foreach ($scenario in $report.scenarios) {
    if ($scenario.traceFile) {
        $file = [IO.Path]::GetFileName($scenario.traceFile)
        Copy-Item -LiteralPath (Join-Path $evidencePath $file) -Destination (Join-Path $target "Evidence/$file")
        $contacts = $file.Replace('.csv','_Contacts.csv')
        if (Test-Path -LiteralPath (Join-Path $evidencePath $contacts)) {
            Copy-Item -LiteralPath (Join-Path $evidencePath $contacts) -Destination (Join-Path $target "Evidence/$contacts")
        }
    }
}
Copy-Item -LiteralPath (Join-Path $probePath 'ProjectSettings/DynamicsManager.asset') -Destination (Join-Path $target 'DynamicsManager.asset')
Copy-Item -LiteralPath (Join-Path $probePath 'ProjectSettings/TimeManager.asset') -Destination (Join-Path $target 'TimeManager.asset')
Copy-Item -LiteralPath (Join-Path $probePath 'Assets/_Project/ScriptableObjects/Characters/R06/PhysicsFirst/Balanced15.asset') -Destination (Join-Path $target 'Balanced15.asset')
Copy-Item -LiteralPath (Join-Path $probePath 'Assets/_Project/Prefabs/Characters/Cat/R06/PhysicsFirst/PF_Cat_R06_PhysicsPrototype.prefab') -Destination (Join-Path $target 'Prototype.prefab')
Copy-Item -LiteralPath (Join-Path $projectPath ('Logs/' + [IO.Path]::GetFileName($LogName))) -Destination (Join-Path $target 'Unity.log')
Write-Output $target
