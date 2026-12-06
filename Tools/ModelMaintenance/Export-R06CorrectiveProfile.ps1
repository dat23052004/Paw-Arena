$ErrorActionPreference = 'Stop'
$projectPath = (Resolve-Path (Join-Path $PSScriptRoot '../..')).Path
$mappingPath = Join-Path $projectPath 'Docs/Character/ActiveRagdoll/Evidence/Character_Corrective_BlendShape_Map.json'
$basisPath = Join-Path $projectPath 'Docs/Character/ActiveRagdoll/Evidence/Character_Bone_Axis_Mapping.json'
$mapping = Get-Content -LiteralPath $mappingPath -Raw | ConvertFrom-Json
$basis = Get-Content -LiteralPath $basisPath -Raw | ConvertFrom-Json
$rows = @($mapping.correctives | ForEach-Object {
    $shape = $_
    $driver = $shape.source_driver
    if ($driver.type -ne 'SCRIPTED' -or $driver.variables.Count -ne 1 -or $driver.modifiers.Count -ne 0) { throw "Unsupported driver: $($shape.name)" }
    $target = $driver.variables[0].targets[0]
    if ($driver.variables[0].name -ne 'a' -or $target.rotation_mode -ne 'XYZ' -or $target.transform_space -ne 'LOCAL_SPACE') { throw 'Unsupported source input' }
    # All current source FCurves are identity Bezier curves. Fail closed if this changes.
    if ($driver.extrapolation -ne 'LINEAR' -or $driver.fcurve.Count -ne 2) { throw 'Unsupported FCurve' }
    foreach ($key in $driver.fcurve) {
        if ($key.interpolation -ne 'BEZIER') { throw 'Unsupported interpolation' }
        foreach ($point in @($key.co, $key.handle_left, $key.handle_right)) {
            if ([math]::Abs($point[0] - $point[1]) -gt 1e-7) { throw 'Non-identity FCurve requires an evaluator extension' }
        }
    }
    $bone = $basis.bones | Where-Object name -EQ $target.bone_target
    if ($null -eq $bone) { throw 'Missing measured basis' }
    [ordered]@{ name=$shape.name; bone=$target.bone_target; axis='XYZ'.IndexOf($target.transform_type.Substring(4));
        expression=$driver.expression; minimum=$shape.source_activation_range[0]; maximum=$shape.source_activation_range[1];
        basis=@($bone.source_to_unity_local_vector_basis | ForEach-Object { $_ | ForEach-Object { [double]$_ } });
        fcurve='VERIFIED_IDENTITY_BEZIER_LINEAR_EXTRAPOLATION' }
})
if ($rows.Count -ne 72) { throw 'Expected exactly 72 source drivers' }
$outputPath = Join-Path $projectPath 'Assets/_Project/ScriptableObjects/Characters/R06/PhysicsFirst/CorrectiveSource.json'
$result = [ordered]@{ version='R06-source-drivers-01'; mappingHash=(Get-FileHash -LiteralPath $mappingPath).Hash;
    basisHash=(Get-FileHash -LiteralPath $basisPath).Hash; drivers=$rows }
[IO.File]::WriteAllText($outputPath, ($result | ConvertTo-Json -Depth 20), [Text.UTF8Encoding]::new($false))
Write-Output "Exported $($rows.Count) authoritative drivers: $outputPath"
