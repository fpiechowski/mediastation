<#
.SYNOPSIS
    Ticket 11.17: the `-SelfTest` of tools/check-osk-netflix.ps1 and tools/check-netflix-dpad.ps1. Runs the test scripts of a live check, each in a child
    process of the same PowerShell host (5.1 under 5.1, 7 under 7), and exits 0 only when every one exits 0.

.DESCRIPTION
    Starts no app, no Edge and no Netflix, writes no `config\` and takes no foreground lock: the test scripts run on synthetic data only. The live checks
    call this script from a branch right after their `param` block, before they import anything. The output of each test script is shown as it is, with its
    `PASS <case>` lines (or `CASE PASS <case>` lines, ticket 3.4: the pure checks print them through Write-CaseResult) as `ok   <script>: <case>` (the form of the other `-SelfTest` of the tools), then a `SELFTEST PASS: <n> cases` or
    `SELFTEST FAIL` line. A test script that is missing, or exits with a code other than 0, fails the run.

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
$hostPath = (Get-Process -Id $PID).Path
$cases = 0
$failed = 0
foreach ($name in $Scripts) {
    $path = Join-Path $PSScriptRoot $name
    if (-not (Test-Path -LiteralPath $path)) { Write-Host "FAIL ${name}: the test script does not exist"; $failed++; continue }
    $lines = @(& $hostPath -NoProfile -ExecutionPolicy Bypass -File $path 2>&1 | ForEach-Object { [string]$_ })
    $code = $LASTEXITCODE
    $passes = 0
    $fails = 0
    $afterFail = $false
    foreach ($line in $lines) {
        # Ticket 3.4: CASE PASS|FAIL <case> (Write-CaseResult) or the old PASS|FAIL <case>; a CASE SKIP line is neither a pass nor a fail. The detail lines of a FAIL (indented by 4 spaces) are shown under it, also when the script exits 0.
        if ($line -match '^(?:CASE )?PASS (.*)$') { $cases++; $passes++; $afterFail = $false; Write-Host ('ok   {0}: {1}' -f $name, $Matches[1]) }
        elseif ($line -match '^(?:CASE )?FAIL (.*)$') { $cases++; $fails++; $afterFail = $true; Write-Host ('FAIL {0}: {1}' -f $name, $Matches[1]) -ForegroundColor Red }
        elseif ($afterFail -and $line -match '^ {4}\S') { Write-Host ('     {0}: {1}' -f $name, $line.Substring(4)) -ForegroundColor Red }
        elseif ($code -ne 0 -and $line.Trim().Length -gt 0) { Write-Host ('     {0}: {1}' -f $name, $line) }
    }
    # Independent review of 11.17: a FAIL case fails the script even when the script exits 0, and an exit code that is not set (a script that was not run) is a failure.
    if ($null -eq $code -or $code -ne 0) { $failed++; Write-Host ('FAIL {0}: exit code {1}' -f $name, $code) -ForegroundColor Red }
    elseif ($fails -gt 0) { $failed++; Write-Host ('FAIL {0}: exit 0 but {1} FAIL cases' -f $name, $fails) -ForegroundColor Red }
    elseif ($passes -eq 0) { $failed++; Write-Host ('FAIL {0}: exit 0 but no PASS case, so nothing was tested' -f $name) -ForegroundColor Red }
    else { Write-Host ('ok   {0}: exit 0' -f $name) }
}
if ($failed -gt 0) { Write-Host ('SELFTEST FAIL: {0} ({1} of {2} test scripts failed, {3} cases shown)' -f $Check, $failed, @($Scripts).Count, $cases) -ForegroundColor Red; exit 1 }
Write-Host ('SELFTEST PASS: {0}: {1} cases in {2} test scripts' -f $Check, $cases, @($Scripts).Count) -ForegroundColor Green
exit 0
