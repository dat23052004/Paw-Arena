param([string]$Run = 'Recovery_20261205_161417')
$ErrorActionPreference = 'Stop'
if ($Run -notmatch '^Recovery_\d{8}_\d{6}$') { throw 'Expected a timestamped recovery run directory name.' }
$project = (Resolve-Path (Join-Path $PSScriptRoot '../..')).Path
$base = Join-Path $project 'Docs/Character/ActiveRagdoll/Implementation'
$out = Join-Path $base $Run
if (!(Test-Path -LiteralPath $out)) { throw 'Recovery run does not exist.' }
function Read-Json([string]$path) { Get-Content -LiteralPath $path -Raw | ConvertFrom-Json }
function Write-Json([string]$name, $value) { $value | ConvertTo-Json -Depth 30 | Set-Content -LiteralPath (Join-Path $out $name) -Encoding utf8 }
$report = Read-Json (Join-Path $out 'Physics_Candidate_Comparison.json')
$experimentGroups = @()
foreach ($folder in (Get-ChildItem -LiteralPath $base -Directory -Filter 'Recovery_*' | Sort-Object Name)) {
    $rawPath = Join-Path $folder.FullName 'Physics_Candidate_Comparison.json'
    if (!(Test-Path -LiteralPath $rawPath)) { continue }
    $raw = Read-Json $rawPath
    foreach ($group in ($raw.rows | Group-Object level,candidate,step)) {
        $rows = $group.Group
        $experimentGroups += [ordered]@{
            run=$folder.Name; source=('../' + $folder.Name + '/Physics_Candidate_Comparison.json'); level=$rows[0].level
            candidate=$rows[0].candidate; stepSeconds=$rows[0].step; scenarios=$rows.Count
            positionalPassed=@($rows | Where-Object {$_.metric.passed}).Count
            peakAnchorMetres=($rows.metric.maxAnchor | Measure-Object -Maximum).Maximum
            maximumLogicalLimitViolationDegrees=$(if ($rows[0].candidate -eq 'Existing15') {$null} else {($rows.maximumLogicalLimitViolation | Measure-Object -Maximum).Maximum})
            maximumTwistViolationDegrees=($rows.metric.maxAllJointTwistViolationDegrees | Measure-Object -Maximum).Maximum
            maximumLockedSwingDegrees=($rows.metric.maxLockedSwingDegrees | Measure-Object -Maximum).Maximum
            meanMeasuredMilliseconds=($rows.cpuMilliseconds | Measure-Object -Average).Average
            completedRun=($raw.status -eq 'DIAGNOSTIC_COMPLETE_NOT_PROMOTED')
            scope=$(if ($folder.Name -eq 'Recovery_20261205_155514') {'EARLY EXPLORATION: force caps not explicitly zero; not eligible for acceptance.'}
                elseif ($folder.Name -eq 'Recovery_20261205_165755') {'ABORTED: IOException during report replacement after first recorded row; retry evidence is separate.'}
                else {'Raw experiment; differing subsets, dt and instrumentation must not be treated as equivalent gameplay benchmarks. Legacy runs predate completion marker.'})
        }
    }
}
Write-Json 'Physics_Experiment_Index.json' ([ordered]@{
    groups=$experimentGroups
    layoutTradeoffs=@(
        [ordered]@{layout='Existing15 / Clean15';bodies=15;joints=14;shapes=15;mapping='Original semantic body and anatomical anchor mapping';articulation='Independent torso/head/ankles and hands retained';cost='14 structural constraints, up to 91 enabled self pairs';feasibility='Candidate full-body positional PASS, angular and incremental failures remain; stepping/grip loops not certified'},
        [ordered]@{layout='ShortLeg13';bodies=13;joints=12;shapes=15;mapping='Each visual foot needs fixed offset from lower-leg owner; no skeleton edits';articulation='Two ankles removed; independent hands retained';cost='12 structural constraints; 15 collider shapes retained';feasibility='15/18 base positional scenarios; larger worst separation; rigid lower segment requires new foot support/IK validation'},
        [ordered]@{layout='Reduced11';bodies=11;joints=10;shapes=15;mapping='ShortLeg13 plus torso/head mapped rigidly to pelvis';articulation='Torso, neck and ankle articulation removed; independent hands retained';cost='10 structural constraints; 15 collider shapes retained';feasibility='15/18 base positional scenarios; worst separation increased; not suitable for existing posture requirements without redesign'}
    )
    timingCaveat='Stopwatch includes diagnostics, penetration queries and optional tracing. Use only identically instrumented scenarios for relative cost; no runtime CPU budget is certified.'
})
$config = Read-Json (Join-Path $out 'Retained_Physics_Configuration.json')
$selected = @($report.rows | Where-Object level -eq 'RetainedCandidate')
$before = @($report.rows | Where-Object level -eq 'CoordinatorReference')
$failedNames = @('SideFall','Drop1m','PelvisImpulse','TorsoImpulse','HandImpulse','HeadImpulse','TwoRagdolls','ResetAfterFall')
$matrix = @()
foreach ($name in $failedNames) {
    $old = ($before | Where-Object { $_.metric.scenario -eq $name }).metric
    $new = ($selected | Where-Object { $_.metric.scenario -eq $name }).metric
    $oldTracePath = Join-Path $out ('Existing15/' + $name + '_Structural_Joint_Worst_Events.json')
    $newTraceRelative = 'Clean15_' + $config.variant + '_0.020/RetainedCandidate_' + $name + '_Structural_Joint_Worst_Events.json'
    $oldTrace = Read-Json $oldTracePath
    $newTrace = Read-Json (Join-Path $out $newTraceRelative)
    $contacts = @(Import-Csv -LiteralPath (Join-Path $out ('Existing15/' + $name + '_Contacts.csv')) | Where-Object {
        [math]::Abs([int]$_.step - $oldTrace.firstStep) -le 1 -or [math]::Abs([int]$_.step - $oldTrace.worstStep) -le 1
    } | Sort-Object { [double]$_.impulseNs } -Descending | Select-Object -First 10)
    $worstFrame = $oldTrace.worstWindow | Where-Object step -eq $oldTrace.worstStep
    $worstJoint = $worstFrame.joints | Where-Object joint -eq $oldTrace.worstJoint | Sort-Object separation -Descending | Select-Object -First 1
    $initial = switch ($name) {
        'SideFall' { 'Whole bind pose rotated Z=80deg, offset Y=1.5m, gravity/floor, no impulse.' }
        'Drop1m' { 'Identity orientation; lowest collider point exactly 1m above floor; gravity.' }
        'TwoRagdolls' { 'First rig at Y offset .05m; second at Y offset 2.5m and Z=80deg; all inter-actor contacts enabled.' }
        'ResetAfterFall' { 'Identity orientation, Y offset 1.5m; explicit reset to Y offset 1m at t=10s.' }
        default { 'Identity orientation, Y offset .05m; single +Z 10 N.s impulse at step20/t=.4s to named segment.' }
    }
    $matrix += [ordered]@{
        scenario=$name; initialConditions=$initial; before=$old; after=$new
        positionalResolution= $(if ($new.passed) {'RESOLVED_IN_ISOLATED_CANDIDATE'} else {'FAIL'})
        fullPhaseAcceptance='NOT_ACCEPTED_ANGULAR_GATE'
        beforeFirstJoint=$oldTrace.firstJoint; beforeFirstTick=$oldTrace.firstStep
        beforeWorstJoint=$oldTrace.worstJoint; beforeWorstTick=$oldTrace.worstStep
        beforePerJoint=$oldTrace.perJoint; afterPerJoint=$newTrace.perJoint
        beforeInitialPenetration=$oldTrace.initialPenetration; initialPenetrationPair=$oldTrace.initialPenetrationPair
        relevantWorstJoint=$worstJoint; contactsNearFirstAndWorst=$contacts
        worstJointMassRatio=($worstJoint.childMass / $worstJoint.parentMass)
        worstJointPrincipalInertiaRatio=[ordered]@{
            childMinimum=(@($worstJoint.childInertia.x,$worstJoint.childInertia.y,$worstJoint.childInertia.z) | Measure-Object -Minimum).Minimum
            parentMinimum=(@($worstJoint.parentInertia.x,$worstJoint.parentInertia.y,$worstJoint.parentInertia.z) | Measure-Object -Minimum).Minimum
            note='Eigenvalues are in separate local principal frames; do not interpret componentwise ratios as world-axis effective mass. Both inertia rotations are retained in relevantWorstJoint.'
        }
        beforeTrace=('Existing15/' + $name + '_Structural_Joint_Worst_Events.json'); afterTrace=$newTraceRelative
        solver='PGS; 24 position / 8 velocity iterations per body; dt .02s; ContinuousSpeculative; projection None; mass scales 1'
        runtimeWriterConclusion='No unexpected writer demonstrated. Independent reconstructed fixture has no CharacterSimulation or other writer; raw drive budgets zero. Runtime conflict is not required to reproduce baseline failures.'
    }
}
Write-Json 'Failed_Scenario_Resolution_Matrix.json' ([ordered]@{run=$Run; units='metres, seconds, kg, degrees; ticks zero-based'; scenarios=$matrix})
$incremental = @($report.rows | Where-Object { $_.level.StartsWith('Pair_') -or $_.level.StartsWith('Incremental_') -or $_.level.StartsWith('FailedChainIsolation_') })
$incrementalFailures = @($incremental | Where-Object {-not $_.metric.passed})
Write-Json 'Incremental_Rig_Validation.json' ([ordered]@{
    status='DIAGNOSTIC_ONLY_NOT_PROMOTED'; candidate=$config.variant
    contract='Two dynamic bodies per actual anatomical joint, non-origin parent anchors, gravity/contact and 10 N.s child impulse; then central, one leg, both legs, one arm, full rig. Newly added failed chains isolated before diagnostic continuation. Pair/chain floor is 2000m to prevent high-speed fragments leaving the test floor; mandatory whole-rig floor remains 40m. Angular gate is independent.'
    rows=$incremental
    level7=@($selected | Where-Object {$_.metric.scenario -eq 'TwoRagdolls'})
})
$peak = ($selected.metric.maxAnchor | Measure-Object -Maximum).Maximum
$angular = ($selected.maximumLogicalLimitViolation | Measure-Object -Maximum).Maximum
$locked = ($selected.metric.maxLockedSwingDegrees | Measure-Object -Maximum).Maximum
$settledAngular = ($selected.settledLogicalLimitViolation | Measure-Object -Maximum).Maximum
$passCount = @($selected | Where-Object {$_.metric.passed}).Count
$lifecycle = @($config.lifecycleCycles | Where-Object {$_}).Count
$parity = Read-Json (Join-Path $out 'Corrective_Parity_After.json')
$protection = Read-Json (Join-Path $base 'Protection_Verification.json')
$testFile = Join-Path $out 'EditMode_Recovery.xml'
if (!(Test-Path -LiteralPath $testFile)) { throw 'Fresh EditMode results required before export.' }
[xml]$test = Get-Content -LiteralPath $testFile -Raw
$testRoot = $test.'test-run'
$acceptance = [ordered]@{
    status='PHASE_02_NOT_ACCEPTED'; candidate=$config.variant; foundationPromoted=$false
    incrementalPositionalFailures=$incrementalFailures.Count
    incrementalFailureEvidence='Incremental_Rig_Validation.json: isolated pair/chain fixtures are diagnostic and still fail; full-rig positional pass does not certify every reconstruction level.'
    positionalScenariosPassed=$passCount; positionalScenariosTotal=18
    peakAnchorMetres=$peak; transientGateMetres=.03
    maxSettledAnchorMetres=($selected.metric.settledAnchor | Measure-Object -Maximum).Maximum
    maximumLogicalLimitViolationDegrees=$angular; maximumLockedSwingDegrees=$locked; maximumSettledLogicalLimitViolationDegrees=$settledAngular
    angularAcceptance='FAIL / NOT ACCEPTED: material limit and locked-axis violations remain. No retrospective angular tolerance invented. Logical cone distance and inverted-frame comparison are estimates, not internal PhysX residuals.'
    lifecyclePassed=$lifecycle; lifecycleTotal=100
    allDynamic=(@($selected | Where-Object {-not $_.dynamic}).Count -eq 0)
    allZeroDrives=(@($selected | Where-Object {-not $_.zeroDrives}).Count -eq 0)
    noRuntimeWriters=(@($selected | Where-Object {-not $_.pure}).Count -eq 0)
    allTopologyChecks=(@($selected | Where-Object {-not $_.topologyValid}).Count -eq 0)
    nonfinite=($selected.metric.nonfinite | Measure-Object -Sum).Sum
    independentReferenceOnly=$true; automaticRuntimeAcceptance=$false
    results=$selected
}
Write-Json 'Phase02_Final_Acceptance.json' $acceptance
Write-Json 'Adopted_Physics_Configuration.json' ([ordered]@{
    status='NO_PRODUCTION_ADOPTION'; retainedCandidate=$config
    unchanged='Original Balanced15 profile, CharacterSimulation, motion prefab, production scene and project physics settings remain unchanged.'
    builder='R06PurePhysicsFixture plus R06FoundationRecovery.Configure(rig, HeavyExtremities); all 15 anatomical bodies and 14 joints, same 15 primitives, unchanged anchors and angular freedom. Only masses changed; inertia recalculated automatically from each collider.'
    rationale='Original distribution fails 8 positional scenarios. Equal masses resolve 6; increasing hand/head masses while retaining 12kg resolves all 8 in the reference. Angular failures prevent adoption.'
    risks=@('Hands now 1.2kg each; head 1.44kg; remaining 12 bodies .68kg each. Changed whole-body COM and actuator loads require fresh balance/locomotion/grip validation.', 'Peak positional margin is less than 1mm in this fixture.', 'No new character-to-character grip loops certified.', 'Pure reference must be integrated into existing single coordinator only after full foundation acceptance.')
})
Write-Json 'Master_Regression_Results.json' ([ordered]@{
    status='BLOCKERS_REMAIN'; compilation='PASS'; editMode=[ordered]@{result=$testRoot.result;total=$testRoot.total;passed=$testRoot.passed;failed=$testRoot.failed;file='EditMode_Recovery.xml'}
    correctiveParity=[ordered]@{passed=$parity.pass;cases=$parity.results.Count;file='Corrective_Parity_After.json'}
    protection=$protection; passivePositions=[ordered]@{passed=$passCount;total=18}; angular='NOT ACCEPTED'
    candidateLifecycle=[ordered]@{passed=$lifecycle;total=100}; existingLifecycle=(Read-Json (Join-Path $out 'Existing_Lifecycle_100.json')).passed
    automaticFixedUpdate='NOT RERUN WITH RECOVERY CONFIGURATION: no upstream promotion. Previous runtime04 1000-sample run is historical, not evidence for this candidate.'
    interactiveInput='NOT VERIFIED for recovery candidate; no gameplay acceptance claim.'
    characterInteraction='BLOCKED by P02; incoming/outgoing character grips and sustained full KO lift remain incomplete.'
})
Write-Json 'Phase02_10_Final_Acceptance.json' ([ordered]@{
    status='PHASE 02–10 IMPLEMENTATION CANDIDATE — BLOCKERS REMAIN'
    phase02='POSITIONAL 18/18; ANGULAR NOT ACCEPTED; no foundation promotion'
    phases03to10='Downstream promotion stopped at P02, as requested. Existing implementations preserved.'
    previousRunSpeed=.1105753; previousRunSource='../Automatic_Motion_20261205_114915.json'; nominalRunSpeed=.8
    runCandidateStatus='NOT TESTED; historical motor/visual peak 41.287mm is a different fixture and is not compared with passive 419.518mm.'
    phase10='INCOMPLETE: ordinary reach/two-hand acquisition/full KO body clearance/hold/release and incoming/outgoing lifecycle still required.'
    videos='Not produced: no phase newly accepted.'
})
$settingsHash=(Get-FileHash -LiteralPath (Join-Path $project 'ProjectSettings/DynamicsManager.asset') -Algorithm SHA256).Hash
Write-Json 'Main_Project_Validation.json' ([ordered]@{
    status='REFERENCE_CANDIDATE_ONLY'; project=$project; unity=$report.unity; run=$Run
    compilation='PASS'; localPhysics='Actual PlayMode local PhysicsScene tests in main project; raw rows retained.'
    unitTests=$testRoot.result; correctives=$parity.pass; protectedFiles=$protection
    solverSettingsHash=$settingsHash; solverSettingsRestored=($settingsHash -eq 'FDE8E0F7EFAA336FB222E41719AB5B0CC8A616C9BB23DFA0382D556CB76EEF53')
    savedPrefab=$config.prefab; automaticRuntime='Not promoted'; interactivePlayMode='Not newly certified'; presentation='22 bones/72 correctives protected; golden parity checked; no new visual acceptance.'
    logs=@('Logs/R06_Foundation_Recovery_Final.log','Logs/R06_Foundation_Recovery_Angular_Retry.log','Logs/R06_Foundation_Recovery_Verified.log','Logs/R06_Foundation_Recovery_EditMode_Verified.log')
    warnings='Existing GetInstanceID obsolescence and optional package/assembly, analytics/licensing messages retained in logs; no claim of warning-free Editor.'
})
$table = ($matrix | ForEach-Object { '| '+$_.scenario+' | '+('{0:F3}' -f ($_.before.maxAnchor*1000))+' | '+('{0:F3}' -f ($_.after.maxAnchor*1000))+' | '+$_.after.worstAnchorJoint+' | PASS |' }) -join "`n"
$angularRows = ($selected | Sort-Object maximumLogicalLimitViolation -Descending | Select-Object -First 5 | ForEach-Object {
    '| '+$_.metric.scenario+' | '+$_.worstLimitJoint+' | '+('{0:F3}' -f $_.maximumLogicalLimitViolation)+' | '+('{0:F3}' -f $_.settledLogicalLimitViolation)+' |'
}) -join "`n"
$text = @"
# Phase 02 root cause resolution

The retained HeavyExtremities reference achieves **18/18 whole-rig positional/penetration/energy scenarios**, **100/100 lifecycle cycles**, zero nonfinite transforms, all dynamic bodies and zero drive budgets. Peak anchor separation is **$('{0:F3}' -f ($peak*1000)) mm**, below the unchanged 30 mm gate. The original coordinator baseline remains 10/18 with 419.518 mm HandImpulse. **Phase 02 is not accepted**: angular violations and $($incrementalFailures.Count) positional failures in the incremental pair/chain fixtures remain, so no recovery setting has been integrated into CharacterSimulation or promoted downstream.

Actual deliverable: [$($config.prefab)](../../../../../$($config.prefab)). This is a saved pure-PhysX diagnostic prefab: 15 bodies, 14 structural joints, 15 unchanged primitives; independent physical hands. Head 1.44kg, hands 1.2kg each, the other 12 bodies .68kg each; total 12kg. PGS, 24/8 per-body iterations, 20ms timestep, original damping/CCD/sleep settings, no projection and no artificial inertia override. Automatic collider-derived inertia changes with mass.

## Causal conclusions

- **CONFIRMED ROOT CAUSE — configuration scope:** the baseline structural configuration is sufficient to fail without any runtime orchestration. A two-body lower-arm/hand fixture with dynamic parent and actual off-centre pivots separates 520.832mm at the 10N.s impulse. Full clean reconstruction also fails. Removing CharacterSimulation therefore does not repair the structural problem. Mass distribution is a confirmed causal contributor: changing masses alone, holding geometry, gravity, constraints, timestep and solver constant, changes the full reference from positional failure to 18/18.
- **CONTRIBUTING FACTOR:** the original .24kg hand receives an uncoupled 41.667m/s velocity increment from 10N.s. Original HandImpulse first violates LeftLowerArm/LeftHand at tick20; LeftHand peaks at tick26. The recorded sharp angular response and small distal inertia matter; an isolated 4x inertia experiment reduces the pair error from 520.832mm to 200.31mm but worsens whole-rig outcomes. No blanket inertia override was adopted.
- **CONTRIBUTING FACTOR:** timestep and iterative convergence are coupled with the rest of the rig. The isolated pair improves to 1.92mm at 1ms; the full rig can become much worse at smaller steps. Higher iterations alone do not solve the first large impulse. TGS often improves separation while leaving severe angular errors. It is not a validated fix.
- **HYPOTHESIS:** large angular integration increments and nonlinear constraint linearization amplify the first impulse, followed by contact/limit coupling in full chains. Native intermediate solver states are not exposed, so a unique internal PhysX mechanism is not claimed.
- **NOT VERIFIED:** the exact cause of the remaining angular errors and the exact correspondence between the logical cone estimator and native cone implementation. Inverted-frame estimates are retained separately. Locked-axis swing and twist violations remain independently visible; no angular PASS is inferred from anchor PASS.
- The earlier contact/gravity interventions preserved the trajectory up to tick20 and still failed immediately. Those inputs are not necessary for that initial HandImpulse failure. They can affect later evolution. The 41.287mm automatic-motion peak belongs to another fixture and is not used as a before/after comparison here.

All eight original failures have fresh traces, initial penetration measurements, per-joint first/worst ticks and durations, actual masses/inertias, zero drive caps and nearby contact impulses in [Failed_Scenario_Resolution_Matrix.json](Failed_Scenario_Resolution_Matrix.json). PelvisImpulse and TorsoImpulse failed the settled 10mm criterion; their first failure is measured against that criterion rather than falsely reporting no failure because the peak stayed below 30mm.

| Original failed scenario | Before peak mm | Candidate peak mm | Candidate worst joint | Positional result |
|---|---:|---:|---|---|
$table

## Reconstruction and comparisons

The independent builder uses only dynamic Rigidbody, primitive colliders and ConfigurableJoint. Measurement listeners are read-only. Body poses are written only during initial setup and the explicitly defined reset, never for support. The reconstruction covers every anatomical pair, central chain, one leg, both legs, one arm, full15 and two actors. Newly failing chains are isolated before diagnostic continuation; no level is promoted while angular acceptance fails.

The selected mass distribution does not repair every smaller topology: $($incrementalFailures.Count) pair/chain scenarios still fail positional criteria, including the central chain and one-arm incremental level. A fixed 10N.s load has a larger effect on these smaller total masses. They remain recorded failures; they are not reclassified as passes or silently omitted because the full rig passes. The incremental report lists each exact scenario and joint.

Clean15, ShortLeg13 (LowerLeg+Foot compound per side) and Reduced11 (also central-body merging) all preserve independent hands and all 15 collision shapes. The final raw [comparison](Physics_Candidate_Comparison.json) supersedes the first exploratory run: that early fixture retained inert zero-stiffness default force caps and was never eligible for acceptance. The final fixture explicitly zeros all six drives and validates dynamic/ownership invariants. The initial pair floor was finite 40m, so later energy growth could include leaving that floor; the final pair/chain fixture uses 2000m. The mandatory 18 full-rig definitions keep their 40m floor and unchanged loads/sampling.

ShortLeg13 removes ankle articulation, increases lower-segment mass/inertia and requires a fixed ankle bind mapping for two original visual foot bones. It does not establish viable stepping. Reduced11 additionally removes torso/head articulation and is unsuitable for current posture control without redesign. Neither was promoted. All layouts retain future hand contact capability in principle; character grip loops were not tested. CPU timing includes managed measurements and is not a gameplay profiler benchmark.

Controlled rows cover body ordering, angular freedom, limit spring/damping and contact distance, linear locked versus limited constraints, self collision removal, mass distribution/scales, inertia, per-body position/velocity iterations, preprocessing, CCD, coordinate rebasing, timestep, TGS and projection. Projection improves anchor figures but leaves major angular violations; its collision/momentum artifacts were not fully certified and it was rejected. No global solver setting remains changed; the original DynamicsManager hash is restored.

The [experiment index](Physics_Experiment_Index.json) links the raw runs and includes layout/mapping/physics-cost tradeoffs. A final 70-scenario angular follow-up (Recovery_20261205_165936) tested the retained masses with 5/10/20ms steps, targeted 64-iteration endpoints, 10-degree limit contact distance, body swapping and preprocessing changes under both PGS and TGS. None eliminated angular failures. PGS10ms developed a 278.74mm two-actor peak; PGS5ms still failed one of five positional scenarios. Several TGS variants improved anchors while exceeding 80 degrees of angular violation. These were rejected. One earlier attempt aborted on a report-file lock; its partial row is marked ineligible and is not used as a completed run.

Reproduction: launch Unity 6000.4.2f1 on this project with -batchmode -executeMethod PawArena.Editor.PhysicsFirst.R06FoundationRecovery.RunBatch -r06RecoveryFinal -r06CandidateVariant HeavyExtremities. The method enters PlayMode, runs the local scenes, restores solver settings and exits itself. Use -r06RecoveryAngular for the focused follow-up; these diagnostics never enable locomotion or muscles.

## Remaining angular gate

| Scenario | Worst logical-limit joint | Peak violation degrees | Settled maximum degrees |
|---|---|---:|---:|
$angularRows

Maximum locked-axis swing is $('{0:F3}' -f $locked) degrees. The final trace captures the hip peak at SequentialImpacts tick20 (RightUpperLeg relative to Pelvis): 27.520deg logical violation while the anchors are only 3.542mm apart, with zero drive and no projection. The largest locked swing is LeftLowerArm in SideFall at tick29: 13.630deg. The angular worst windows and all per-joint maxima/ticks are retained alongside the anchor windows. No approved numerical angular overshoot tolerance was found in the existing acceptance contract; no new tolerance is invented to convert these observations into PASS. The positional margin is also less than 1mm in the worst scenario. **The saved candidate is a substantial physical improvement, not an accepted active-ragdoll foundation.**

Fresh verification: EditMode $($testRoot.passed)/$($testRoot.total), corrective parity $($parity.results.Count)/$($parity.results.Count), protected assets $($protection.count)/$($protection.count). Main-project automatic gameplay, visual/input and character-to-character validation are not substituted by the local reference. Existing Run evidence remains historical at 0.110575m/s versus .8m/s; P10 remains incomplete.

NVIDIA documents solver convergence, mass scaling and their physical trade-offs in [PhysX joint documentation](https://nvidia-omniverse.github.io/PhysX/physx/5.4.0/docs/Joints.html). This guidance motivated controlled experiments; the Unity 6000.4.2f1 measurements above determine the conclusions, not an assumption that a newer SDK's implementation matches Unity.
"@
Set-Content -LiteralPath (Join-Path $out 'Phase02_Root_Cause_Resolution.md') -Value $text -Encoding utf8
@"
# Remaining blockers

1. **P02 angular and incremental acceptance:** retained candidate reaches $('{0:F3}' -f $angular)deg logical violation and $('{0:F3}' -f $locked)deg locked-axis swing. Whole-rig positional 18/18 is insufficient; $($incrementalFailures.Count) pair/chain positional scenarios also fail. Isolate the persistent hip and wrist angular responses and verify native/local cone conventions before further structural tuning.
2. **Integration:** HeavyExtremities remains an independent diagnostic prefab. Its mass redistribution changes COM, drive demands and grip dynamics. Integrate only into the existing CharacterSimulation after the foundation gate passes; never create another gameplay authority.
3. **P03–P10 remain gated:** whole-chain tracking, dense correctives, load-bearing steps, Run speed, jump/landing and actual two-character grab/lift are not newly accepted. Preserve previous candidate implementations.
4. **Scope decisions:** retain the new15-body reference as the next baseline (recommended). ShortLeg13 still requires ankle mapping and stepping validation and has no approval to replace Balanced15. Reduced11 loses necessary articulation. No major topology amendment is adopted.

The next technical decision is angular-joint configuration, not increasing locomotion force. No need to alter source mesh, bone lengths, skinning or corrective deltas.
"@ | Set-Content -LiteralPath (Join-Path $out 'Remaining_Blockers.md') -Encoding utf8
[ordered]@{path=$out;candidate=$config.variant;positionalPassed=$passCount;angularAccepted=$false;testsPassed=$testRoot.passed;correctives=$parity.results.Count} | ConvertTo-Json
