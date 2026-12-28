<#
.SYNOPSIS
    Backlog-67: the pure checks of tools/run-gates.ps1 on their own: each one in Windows PowerShell 5.1 and in pwsh 7, in the same pool and with the same
    verdict as in the gate.
.DESCRIPTION
    For the dev and review stages: a change of a pure check does not need the whole gate. The script has no list of its own: it takes the functions, the
    tables and the variables of tools/run-gates.ps1 (the statements above its -SelfTest line).

    It takes no gate mutex, so that a caller that holds Local\MediaStation.Gate can start it: the caller holds the mutex. It does not replace the gate of a
    merge or of CI: it does not check the case counts of other runners, the coverage map or the steps that are not pure checks.

    Exit code: 0 when all runs pass, 1 when a run fails or the script cannot start.
.PARAMETER OutputDir
    The folder of the logs, one for each run, and of inventory\cases.jsonl. The rule of -LogDir of the gate: the script makes the folder new, and it does
    not touch a folder that is not empty and was not made by the gate or by this script.
.EXAMPLE
    pwsh -NoProfile -File tools/run-pure-checks.ps1 -OutputDir "$env:TEMP\mediastation-briefs\pure-checks"
#>
param([Parameter(Mandatory = $true)][string]$OutputDir)

$pureGatePath = Join-Path $PSScriptRoot 'run-gates.ps1'
$pureParseErrors = $null
$pureGateAst = [System.Management.Automation.Language.Parser]::ParseFile($pureGatePath, [ref]$null, [ref]$pureParseErrors)
if ($pureParseErrors.Count -gt 0) { Write-Host ('PURE FAIL: could not parse {0}: {1}' -f $pureGatePath, $pureParseErrors[0].Message); exit 1 }

. (Join-Path $PSScriptRoot 'process-pool.ps1')
foreach ($statement in $pureGateAst.EndBlock.Statements) {
    if ($statement -is [System.Management.Automation.Language.IfStatementAst] -and $statement.Clauses[0].Item1.Extent.Text -ceq '$SelfTest') { break }
    if ($statement -is [System.Management.Automation.Language.AssignmentStatementAst] -and $statement.Left.Extent.Text -ceq '$repoRoot') { continue }
    if ($statement -is [System.Management.Automation.Language.FunctionDefinitionAst] -or $statement -is [System.Management.Automation.Language.AssignmentStatementAst]) {
        . ([scriptblock]::Create($statement.Extent.Text))
    }
}
# What the taken statements do not give: the repo folder and the values of the parameters of the gate that its functions read.
$repoRoot = Split-Path -Parent $PSScriptRoot
$StepTimeoutMinutes = 125
$StubCase = ''

if (-not [System.IO.Path]::IsPathRooted($OutputDir)) { $OutputDir = Join-Path (Get-Location).ProviderPath $OutputDir }
$OutputDir = [System.IO.Path]::GetFullPath($OutputDir)
$problem = Initialize-GateLogDir -Path $OutputDir
if ($problem -ne '') { Write-Host ('PURE FAIL: ' + $problem); exit 1 }

$watch = [System.Diagnostics.Stopwatch]::StartNew()
$steps = @(Get-PureCheckSteps -TrxDir (Join-Path $OutputDir 'trx') -SelfTestsDir (Join-Path $OutputDir 'selftests'))
$results = @(Invoke-PureSteps -Steps $steps -Folder $OutputDir -TrxDir (Join-Path $OutputDir 'trx'))
$watch.Stop()
$failed = @($results | Where-Object { -not $_.Ok }).Count
# A run with no result is a FAIL too.
$passed = $steps.Count -gt 0 -and $results.Count -eq $steps.Count -and $failed -eq 0
Write-Host ('PURE {0}: {1} runs, {2} failed, {3} s' -f $(if ($passed) { 'PASS' } else { 'FAIL' }), $results.Count, $failed, (Format-Seconds $watch.Elapsed.TotalSeconds))
exit $(if ($passed) { 0 } else { 1 })
