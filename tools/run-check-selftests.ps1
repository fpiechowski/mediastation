<#
.SYNOPSIS
    Ticket 11.17: the `-SelfTest` of tools/check-osk-netflix.ps1 and tools/check-netflix-dpad.ps1. Runs the test scripts of a live check, each in a child
    process of the same PowerShell host (5.1 under 5.1, 7 under 7), and exits 0 only when every one exits 0.

.DESCRIPTION
    Starts no app, no Edge and no Netflix, writes no `config\` and takes no foreground lock: the test scripts run on synthetic data only. The live checks
    call this script from a branch right after their `param` block, before they import anything. The output of each test script is read line by line:
    its `PASS <case>`, `FAIL <case>` and `SKIP <case>: <reason>` lines (with or without the prefix `CASE `; ticket 3.4: the pure checks print them through
    Write-CaseResult) are printed again through Write-CaseResult (ticket 3.16, AD-20) as `CASE <result> <script>: <case>`, one ledger for the whole run, so a case
    name cannot be printed twice. The lines of a failure, 4 spaces in, go with it as its detail. The end of each test script is one more case,
    `CASE <result> <script>: exit`: PASS when the script exits 0, has at least one PASS case and no FAIL case, else FAIL with the reason (the exit code and
    the other lines of the script, or "exit 0 but <n> FAIL cases", or "exit 0 but no PASS case, so nothing was tested"). A test script that does not exist
    is that case as a FAIL. Then a `SELFTEST PASS: <check>: <n> cases in <k> test scripts` line (n counts the cases of the scripts, not their `exit` cases)
    or a `SELFTEST FAIL` line. The code is 1 when any script failed.

.PARAMETER Check
    Name of the check, for the summary line.

.PARAMETER Scripts
    File names in tools/ of the test scripts to run.

.EXAMPLE
    powershell -NoProfile -ExecutionPolicy Bypass -File tools/run-check-selftests.ps1 -Check check-osk-netflix -Scripts check-run-entries.ps1, check-dpad-title-steps.ps1
#>
param(
    [Parameter(Mandatory)][string]$Check,
    [Parameter(Mandatory)][string[]]$Scripts
)

# Windows PowerShell 5.1 turns a line a native child writes to stderr into a terminating error under 'Stop', which would end this run and hide the other scripts.
$ErrorActionPreference = 'Continue'
# Started from PowerShell 7, Windows PowerShell inherits a PSModulePath without its own modules (NetTCPIP); the checks do the same before they import the module.
$env:PSModulePath = (@([Environment]::GetEnvironmentVariable('PSModulePath', 'Machine'), [Environment]::GetEnvironmentVariable('PSModulePath', 'User')) | Where-Object { $_ }) -join ';'
Import-Module (Join-Path $PSScriptRoot 'MediaStation.Checks.psm1') -Force -DisableNameChecking
$caseLedger = New-Object 'System.Collections.Generic.HashSet[string]' ([System.StringComparer]::Ordinal)
$hostPath = (Get-Process -Id $PID).Path
$cases = 0
$failed = 0

function Write-ChildCase {
    # One case of a test script, printed under the name of the script. A name that the ledger knows already is a failure of the run, not a crash.
    param([string]$Script, [string]$Case, [string]$Result, [string]$Reason = '', [string]$Detail = '')
    try { Write-CaseResult -Name ('{0}: {1}' -f $Script, $Case) -Result $Result -Reason $Reason -Detail $Detail -Ledger $caseLedger }
    catch { $script:failed++; Write-Host ('SELFTEST: {0}' -f $_.Exception.Message) -ForegroundColor Red }
}

foreach ($name in $Scripts) {
    $path = Join-Path $PSScriptRoot $name
    if (-not (Test-Path -LiteralPath $path)) { $failed++; Write-ChildCase -Script $name -Case 'exit' -Result FAIL -Detail 'the test script does not exist'; continue }
    $lines = @(& $hostPath -NoProfile -ExecutionPolicy Bypass -File $path 2>&1 | ForEach-Object { [string]$_ })
    $code = $LASTEXITCODE
    $passes = 0
    $fails = 0
    $other = New-Object System.Collections.Generic.List[string]
    # A FAIL case waits for its detail lines (4 spaces in) before it is printed.
    $pendingCase = $null
    $pendingDetail = New-Object System.Collections.Generic.List[string]
    foreach ($line in $lines) {
        if ($null -ne $pendingCase -and $line -match '^ {4}\S') { $pendingDetail.Add($line.Substring(4)); continue }
        if ($null -ne $pendingCase) { Write-ChildCase -Script $name -Case $pendingCase -Result FAIL -Detail ($pendingDetail -join "`n"); $pendingCase = $null; $pendingDetail.Clear() }
        # Ticket 3.4: CASE PASS|FAIL|SKIP <case> (Write-CaseResult) or the old PASS|FAIL <case>.
        if ($line -match '^(?:CASE )?PASS (.*\S)\s*$') { $cases++; $passes++; Write-ChildCase -Script $name -Case $Matches[1] -Result PASS }
        elseif ($line -match '^(?:CASE )?FAIL (.*\S)\s*$') { $cases++; $fails++; $pendingCase = $Matches[1] }
        elseif ($line -match '^CASE SKIP (.*\S)\s*$') {
            $cases++
            $text = $Matches[1]
            $cut = $text.LastIndexOf(': ', [StringComparison]::Ordinal)
            if ($cut -gt 0) { Write-ChildCase -Script $name -Case $text.Substring(0, $cut) -Result SKIP -Reason $text.Substring($cut + 2) }
            else { Write-ChildCase -Script $name -Case $text -Result SKIP -Reason 'skipped' }
        }
        elseif ($line.Trim().Length -gt 0) { $other.Add($line) }
    }
    if ($null -ne $pendingCase) { Write-ChildCase -Script $name -Case $pendingCase -Result FAIL -Detail ($pendingDetail -join "`n") }
    # Independent review of 11.17: a FAIL case fails the script even when the script exits 0, and an exit code that is not set (a script that was not run) is a failure.
    if ($null -eq $code -or $code -ne 0) {
        $failed++
        Write-ChildCase -Script $name -Case 'exit' -Result FAIL -Detail ((@("exit code $code") + @($other)) -join "`n")
    }
    elseif ($fails -gt 0) { $failed++; Write-ChildCase -Script $name -Case 'exit' -Result FAIL -Detail "exit 0 but $fails FAIL cases" }
    elseif ($passes -eq 0) { $failed++; Write-ChildCase -Script $name -Case 'exit' -Result FAIL -Detail 'exit 0 but no PASS case, so nothing was tested' }
    else { Write-ChildCase -Script $name -Case 'exit' -Result PASS }
}
if ($failed -gt 0) { Write-Host ('SELFTEST FAIL: {0} ({1} of {2} test scripts failed, {3} cases shown)' -f $Check, $failed, @($Scripts).Count, $cases) -ForegroundColor Red; exit 1 }
Write-Host ('SELFTEST PASS: {0}: {1} cases in {2} test scripts' -f $Check, $cases, @($Scripts).Count) -ForegroundColor Green
exit 0
