<#
.SYNOPSIS
    Self-test of the two-file Get-RunEntries (DW-92) of tools/MediaStation.Checks.psm1, which every check script imports.

.DESCRIPTION
    Imports the module, runs Get-RunEntries -LogsDir on synthetic logs in a temp directory and prints one `CASE PASS|FAIL|SKIP <case>` line per case (Write-CaseResult, ticket 3.4). The case of a cases table is `<variant>/<name>`.
    The cases cover one day, a run across UTC midnight (start in the older file), a start not logged yet, another process
    starting later (same file and next file), a single file, three files and pid reuse; then -ThroughOtherStarts (a
    rejected second instance inside the main run does not end it, the run's own `stop` does), -Path (files named by the
    caller, oldest first), -Raw (lines instead of entries) and the call of the scripts, with LogsDir from Set-CheckContext,
    also after a later Set-CheckContext of another key. No tools/*.ps1 other than the module may define
    Get-RunEntries (AST), so a copy cannot drift again; only a self-test that tools/check-self-test-stubs.psd1 lists
    with Get-RunEntries may define it as a stub (story 7.37). Every Get-RunEntries call in check-smoke.ps1 and
    inject-power.ps1 carries -ThroughOtherStarts (AST): both read runs that a rejected second instance can cross.
    Get-LastScreenTargets of check-smoke.ps1 (ticket 12.1), taken out of its AST, runs on synthetic entries: the OK targets
    of the last screen visit only, all of them without a `pageScreen`, none after a final `pageScreen`, no
    `pageActionDelivered`, an array also for one target, a repeated identical `pageScreen` does not cut the visit, one with
    another root does, and with -LastScreen a `pageScreen` of another name logged after the failure is skipped. With
    -PreviousVisit (DW-163): the targets of the visit before the last one, its repeats folded, and $null without one.
    A -LastScreen that the log does not carry gives $null in both modes (DW-210).
    Get-OskReplayText of the module (ticket 8.13) runs on synthetic (kind, phase) steps: the marker walk of
    tools/check-osk-netflix.ps1 gives its marker `zqzq`, the word of its step 4b gives the word (a digit through "123", a typed
    and a deleted letter, a space, a Polish letter with long OK), both together give both, and an empty sequence, moves
    without OK, long OK without variants, "Gotowe", a delete on empty text, Back and the variants row give what the panel model
    of the app does. The step 8 of that check relies on it to find the text in an app log that still carries the sequence.
    The walks are read from tools/fixtures/osk-replay-walks.json, the list the xunit parity test also runs (independent
    review of 8.13), and compared case-sensitively. Get-OskShowLeaks (the scan of step 8) runs on synthetic entries: the old
    log shape is flagged and replays the marker, the shape of 8.13 gives zeros, and entries outside a show, another showId's
    close, a show without a close, other entries with a panel kind or a key code, a keyboard entry with a field outside its
    list and a log without oskOpened give what the gate expects.
    Get-ShellAfterOskClose (the "no shell after Back" scan of ticket 8.21) runs on synthetic entries: the show is found by its
    showId, a foreground>background logged before the close in the closing step is counted, an earlier Home's ShowShell and
    another app's state change are not, the scan ends 1.5 s after the close by `ts` or at the next oskOpened, and an unknown
    showId is not found.
    Resolve-CursorLanding of the module (ticket 8.19) runs on synthetic cursor attempts: a cursor at rest and a rounding
    of 1 px are `ok`, a brief move followed by an attempt at rest is `ok`, a fixed offset at rest of 4 px or of 1920 px is
    `mismatch` (the old problem, the threshold stays 3 px and 1 px on an edge), a cursor that never rests and a single
    attempt at rest that is too far are `moving`. The measuring loops of step 4 of tools/check-osk-netflix.ps1
    (Measure-CenterLanding, Measure-EdgeLanding and Get-CursorDrift, taken out of its AST with its `$script:LandingAttempts`)
    run over stubbed cursor reads: `off` from the first read and `drift` between the two, a retry after a move ending at the
    first landing, three attempts for a fixed offset, and a push that leaves the window stopping at once as `outside`.
    Test-ClipInsetOfWindow and Get-MaxClipInset of the module (ticket 8.22, DW-243) run on synthetic rectangles: a clip drawn in
    by 13 px, by 0 and by the largest inset of the window is on it, one over the largest inset, unequal insets, the whole screen
    (a foreign window on top) and a clip wider than the window are not; with -MinInset 1 a clip equal to the window is not either. Step 6c of tools/check-osk-netflix.ps1 relies on it.
    Ticket 3.18 (AD-22): the STEP lines of tools/check-osk-netflix.ps1 (38 steps of three scenarios). The `osk-steps/` cases take Get-OskStepResults and Write-OskSteps
    out of its AST and run them on fake facts: all 38 lines in the order of `$Steps`, the steps of the other scenarios NOT-APPLICABLE, and a problem, a part that did not run,
    a run that stopped (aborted, limit screen, no session, no pageHello, no foreground, no field), a problem outside every step, and a run that could not start (lock, busy, no profile)
    each with its own result. A stop text takes its result and reason from Get-StopReason of the module (ticket 6.3): COULD-NOT-RUN with `limit` or `no-session`, FAIL for any other text,
    and the steps that were not entered or not started with no reason are FAIL. The cases `osk-steps/wiring:` read the three files of the check (AST): each part that did not run is recorded with its step, each scenario prints
    its lines once after its `try`, and the 28 calls of Stop-CouldNotRun carry the reasons of the plan. The `entry/` cases check the STEP lines of a real run of each scenario
    that leaves at its first preflight check, of the `-ForegroundApp` gate (every step NOT-APPLICABLE not-selected, and every step
    COULD-NOT-RUN not-under-runner without -Manual outside the live-run script) and of a copy of the tree without one borrowed file of check-netflix-dpad (every step FAIL).
    Nothing is started and no real log is read.

    Exit code 0 only when every case passes.

.PARAMETER Baseline
    Optional git revision (for example 0fab374). The default cases then also run against the copies in that revision's
    scripts (taken out of their AST), for information only: the result does not change the exit code.

.EXAMPLE
    powershell -NoProfile -ExecutionPolicy Bypass -File tools/check-run-entries.ps1

.EXAMPLE
    powershell -NoProfile -ExecutionPolicy Bypass -File tools/check-run-entries.ps1 -Baseline 0fab374
#>
param([string]$Baseline = '')

$ErrorActionPreference = 'Stop'
Import-Module (Join-Path $PSScriptRoot 'MediaStation.Checks.psm1') -Force -DisableNameChecking
# Ticket 3.4: every case prints one CASE line through Write-CaseResult; one ledger for the run, so a case name cannot be printed twice.
$caseLedger = New-Object 'System.Collections.Generic.HashSet[string]' ([System.StringComparer]::Ordinal)
$repoRoot = Split-Path -Parent $PSScriptRoot
# The scripts that held the copies before story 7.30; only -Baseline reads them.
$baselineScripts = 'check-netflix-dpad', 'check-browserhost-action', 'check-browserhost-reload', 'check-browserhost-restart',
    'check-foreground-report', 'check-netflix-pause', 'check-netflix-playback', 'check-netflix-screens'

function L([string]$msg, [int]$procId = 0) {
    if ($msg -eq 'start') { return '{"ts":"2026-11-05T10:00:00.000Z","level":"info","src":"app","msg":"start","data":{"version":"1.0.0","pid":' + $procId + ',"args":[]}}' }
    if ($msg -eq 'stop') { return '{"ts":"2026-11-05T10:00:00.000Z","level":"info","src":"app","msg":"stop","data":{"exitCode":0}}' }
    return '{"ts":"2026-11-05T10:00:00.000Z","level":"info","src":"browser","msg":"' + $msg + '","data":{"appId":"netflix"}}'
}

# files: oldest first, each an array of lines (a single file needs the leading comma).
$cases = @(
    @{ name = 'one-day'; files = @(@((L 'start' 50), (L 'old1')), @((L 'start' 100), (L 'a1'), (L 'a2'))); msg = ''; expect = 'start,a1,a2' },
    @{ name = 'midnight'; files = @(@((L 'start' 50), (L 'x'), (L 'start' 100), (L 'a1'), (L 'a2')), @((L 'cdpReconnected'), (L 'b2'))); msg = ''; expect = 'start,a1,a2,cdpReconnected,b2' },
    @{ name = 'midnight-msg'; files = @(@((L 'start' 100), (L 'a1')), @((L 'cdpReconnected'), (L 'b2'))); msg = 'cdpReconnected'; expect = 'cdpReconnected' },
    @{ name = 'not-logged'; files = @(@((L 'start' 50), (L 'x')), @((L 'start' 60), (L 'y'))); msg = ''; expect = '' },
    @{ name = 'other-later-same-file'; files = @(, @((L 'start' 100), (L 'a1'), (L 'start' 200), (L 'z'))); msg = ''; expect = 'start,a1' },
    @{ name = 'other-later-next-file'; files = @(@((L 'start' 100), (L 'a1')), @((L 'b1'), (L 'start' 200), (L 'z'))); msg = ''; expect = 'start,a1,b1' },
    @{ name = 'only-one-file'; files = @(, @((L 'start' 100), (L 'a1'))); msg = ''; expect = 'start,a1' },
    @{ name = 'only-one-file-no-start'; files = @(, @((L 'start' 7), (L 'a1'))); msg = ''; expect = '' },
    @{ name = 'three-files-start-in-oldest'; files = @(@((L 'start' 100), (L 'a1')), @(, (L 'b1')), @(, (L 'c1'))); msg = ''; expect = '' },
    @{ name = 'pid-in-both-newest-wins'; files = @(@((L 'start' 100), (L 'old')), @((L 'start' 100), (L 'new'))); msg = ''; expect = 'start,new' }
)

# -ThroughOtherStarts: check-smoke's rule. A rejected instance (start 200 ... stop) inside the main run does not end it.
$throughCases = @(
    @{ name = 'through-rejected-instance'; files = @(, @((L 'start' 100), (L 'snapshotPublished'), (L 'start' 200), (L 'instanceRejected'), (L 'stop'), (L 'appLaunch'), (L 'stop'), (L 'start' 300), (L 'later'))); msg = ''; expect = 'start,snapshotPublished,start,instanceRejected,stop,appLaunch,stop' },
    @{ name = 'through-rejected-instance-msg'; files = @(, @((L 'start' 100), (L 'start' 200), (L 'stop'), (L 'appLaunch'), (L 'stop'))); msg = 'appLaunch'; expect = 'appLaunch' },
    @{ name = 'through-own-stop-ends'; files = @(, @((L 'start' 100), (L 'a1'), (L 'stop'), (L 'after'))); msg = ''; expect = 'start,a1,stop' },
    @{ name = 'through-midnight'; files = @(@((L 'start' 100), (L 'a1')), @((L 'b1'), (L 'stop'), (L 'c1'))); msg = ''; expect = 'start,a1,b1,stop' },
    @{ name = 'through-no-stop-yet'; files = @(, @((L 'start' 100), (L 'a1'), (L 'start' 200), (L 'z'))); msg = ''; expect = 'start,a1,start,z' }
)

$failures = 0

function Report([string]$Variant, [string]$Name, [string]$Got, [string]$Expect) {
    # The case is `<variant>/<name>`: the -Baseline mode runs the same names again with the revision as variant. got and expect are the detail of a FAIL only.
    if ($Got -eq $Expect) { Write-CaseResult -Name "$Variant/$Name" -Result PASS -Ledger $caseLedger }
    else { $script:failures++; Write-CaseResult -Name "$Variant/$Name" -Result FAIL -Detail ('got=[{0}] expect=[{1}]' -f $Got, $Expect) -Ledger $caseLedger }
}

function New-LogsDir([object[]]$Files) {
    $dir = Join-Path ([IO.Path]::GetTempPath()) ('check-run-entries-' + [guid]::NewGuid().ToString('N'))
    New-Item -ItemType Directory -Path $dir | Out-Null
    for ($k = 0; $k -lt $Files.Count; $k++) {
        $name = 'mediastation-{0:yyyy-MM-dd}.jsonl' -f ([datetime]'2026-10-30').AddDays($k)
        [IO.File]::WriteAllText((Join-Path $dir $name), ((@($Files[$k]) -join "`n") + "`n"), (New-Object Text.UTF8Encoding $false))
    }
    return $dir
}

function Invoke-Cases([string]$Variant, [object[]]$CaseList, [scriptblock]$Read) {
    # $Read gets (LogsDir, Msg) and returns the entries.
    foreach ($c in $CaseList) {
        $dir = New-LogsDir -Files $c.files
        try {
            try { $got = (@(& $Read $dir $c.msg) | ForEach-Object { $_.msg }) -join ',' }
            catch { $got = 'THROW: ' + $_.Exception.Message }
            Report -Variant $Variant -Name $c.name -Got $got -Expect $c.expect
        }
        finally { Remove-Item -LiteralPath $dir -Recurse -Force }
    }
}

Invoke-Cases -Variant 'module' -CaseList $cases -Read { param($dir, $msg) Get-RunEntries -ProcessId 100 -Msg $msg -LogsDir $dir }
Invoke-Cases -Variant 'module' -CaseList $throughCases -Read { param($dir, $msg) Get-RunEntries -ProcessId 100 -Msg $msg -LogsDir $dir -ThroughOtherStarts }

# -Path: the caller's files, oldest first, instead of the two newest of a directory.
$dir = New-LogsDir -Files @(@((L 'start' 100), (L 'a1')), @(, (L 'b1')), @(, (L 'c1')))
try {
    $paths = @(Get-ChildItem -LiteralPath $dir -Filter 'mediastation-*.jsonl' | Sort-Object Name | ForEach-Object { $_.FullName })
    $got = (@(Get-RunEntries -ProcessId 100 -Path $paths) | ForEach-Object { $_.msg }) -join ','
    Report -Variant 'module' -Name 'path-three-files' -Got $got -Expect 'start,a1,b1,c1'
    $got = (@(Get-RunEntries -ProcessId 100 -Path @($paths[0])) | ForEach-Object { $_.msg }) -join ','
    Report -Variant 'module' -Name 'path-one-file' -Got $got -Expect 'start,a1'
    $got = (@(Get-RunEntries -ProcessId 100 -Path @($paths[1], $paths[2])) | ForEach-Object { $_.msg }) -join ','
    Report -Variant 'module' -Name 'path-without-start' -Got $got -Expect ''
}
finally { Remove-Item -LiteralPath $dir -Recurse -Force }

# -Raw: the lines themselves, with the -Msg filter.
$dir = New-LogsDir -Files @(, @((L 'start' 100), (L 'a1'), (L 'a2')))
try {
    $raw = @(Get-RunEntries -ProcessId 100 -LogsDir $dir -Raw)
    $ok = $raw.Count -eq 3 -and ($raw | Where-Object { $_ -isnot [string] }).Count -eq 0 -and $raw[0] -ceq (L 'start' 100) -and $raw[2] -ceq (L 'a2')
    Report -Variant 'module' -Name 'raw-lines' -Got ([string]$ok) -Expect 'True'
    $raw = @(Get-RunEntries -ProcessId 100 -LogsDir $dir -Raw -Msg 'a1')
    Report -Variant 'module' -Name 'raw-msg' -Got ($raw -join '|') -Expect (L 'a1')
}
finally { Remove-Item -LiteralPath $dir -Recurse -Force }

# The scripts' call: no -LogsDir or -Path, the directory comes from Set-CheckContext, and a later one-key call keeps it.
$dir = New-LogsDir -Files @(@((L 'start' 100), (L 'a1')), @((L 'b1'), (L 'start' 200), (L 'z')))
try {
    Set-CheckContext -LogsDir $dir
    $got = (@(Get-RunEntries -ProcessId 100) | ForEach-Object { $_.msg }) -join ','
    Report -Variant 'module' -Name 'context-logsdir' -Got $got -Expect 'start,a1,b1'
    Set-CheckContext -LockWaitMinutes 1
    $got = (@(Get-RunEntries -ProcessId 100) | ForEach-Object { $_.msg }) -join ','
    Report -Variant 'module' -Name 'context-logsdir-after-one-key' -Got $got -Expect 'start,a1,b1'
}
finally { Remove-Item -LiteralPath $dir -Recurse -Force }

# Single source: no script defines its own Get-RunEntries any more, except a self-test whose stubs
# tools/check-self-test-stubs.psd1 lists with Get-RunEntries (story 7.37).
$selfTestStubs = Import-PowerShellDataFile -LiteralPath (Join-Path $PSScriptRoot 'check-self-test-stubs.psd1')
$definers = New-Object System.Collections.Generic.List[string]
foreach ($file in Get-ChildItem -LiteralPath $PSScriptRoot -Filter '*.ps1') {
    if (@($selfTestStubs[$file.Name]) -contains 'Get-RunEntries') { continue }
    $ast = [System.Management.Automation.Language.Parser]::ParseFile($file.FullName, [ref]$null, [ref]$null)
    $found = @($ast.FindAll({ param($n) $n -is [System.Management.Automation.Language.FunctionDefinitionAst] -and $n.Name -eq 'Get-RunEntries' }, $true))
    if ($found.Count -gt 0) { $definers.Add($file.Name) }
}
if ($definers.Count -gt 0) { Write-CaseResult -Name 'single-source' -Result FAIL -Detail "Get-RunEntries is defined in $($definers -join ', ')" -Ledger $caseLedger; $failures++ }
else { Write-CaseResult -Name 'single-source' -Result PASS -Ledger $caseLedger }   # no tools/*.ps1 defines Get-RunEntries other than the stubs of check-self-test-stubs.psd1; the module is the one definition

# check-smoke (a rejected second instance inside its runs) and inject-power (attached to a shell that someone may have
# started again meanwhile) must read through other pids' start...stop; without the switch their run ends at that start.
$loose = New-Object System.Collections.Generic.List[string]
foreach ($name in @('check-smoke.ps1', 'inject-power.ps1')) {
    $ast = [System.Management.Automation.Language.Parser]::ParseFile((Join-Path $PSScriptRoot $name), [ref]$null, [ref]$null)
    $calls = @($ast.FindAll({ param($n) $n -is [System.Management.Automation.Language.CommandAst] -and $n.GetCommandName() -eq 'Get-RunEntries' }, $true))
    if ($calls.Count -eq 0) { $loose.Add("${name}: no Get-RunEntries call") }
    foreach ($call in $calls) {
        $switch = @($call.CommandElements | Where-Object { $_ -is [System.Management.Automation.Language.CommandParameterAst] -and $_.ParameterName -eq 'ThroughOtherStarts' })
        if ($switch.Count -eq 0) { $loose.Add(('{0}:{1}' -f $name, $call.Extent.StartLineNumber)) }
    }
}
if ($loose.Count -gt 0) { Write-CaseResult -Name 'through-other-starts-callers' -Result FAIL -Detail "without -ThroughOtherStarts: $($loose -join ', ')" -Ledger $caseLedger; $failures++ }
else { Write-CaseResult -Name 'through-other-starts-callers' -Result PASS -Ledger $caseLedger }   # every Get-RunEntries call in check-smoke.ps1 and inject-power.ps1 reads through other starts

# Get-LastScreenTargets of check-smoke.ps1 (ticket 12.1), taken out of its AST: the OK targets of the last screen visit.
$smokeAst = [System.Management.Automation.Language.Parser]::ParseFile((Join-Path $PSScriptRoot 'check-smoke.ps1'), [ref]$null, [ref]$null)
$targetsFn = @($smokeAst.FindAll({ param($n) $n -is [System.Management.Automation.Language.FunctionDefinitionAst] -and $n.Name -eq 'Get-LastScreenTargets' }, $true))
if ($targetsFn.Count -ne 1) { Write-CaseResult -Name 'last-screen-targets' -Result FAIL -Detail "check-smoke.ps1 defines Get-LastScreenTargets $($targetsFn.Count) times, expected 1" -Ledger $caseLedger; $failures++ }
else {
    . ([scriptblock]::Create($targetsFn[0].Extent.Text))
    function S([string]$name, [bool]$root = $true) { [pscustomobject]@{ msg = 'pageScreen'; data = [pscustomobject]@{ appId = 'netflix'; name = $name; root = $root } } }
    # Ticket 11.8 (DW-209): an OK is its `pageActionDelivered {cmdId}`, and its target is the `pageActionResult` with the same cmdId anywhere in the log.
    function T([string]$target, [long]$cmd = 4) { [pscustomobject]@{ msg = 'pageActionResult'; data = [pscustomobject]@{ appId = 'netflix'; cmdId = $cmd; target = $target } } }
    function D([long]$cmd = 4) { [pscustomobject]@{ msg = 'pageActionDelivered'; data = [pscustomobject]@{ appId = 'netflix'; cmdId = $cmd; key = 'ok' } } }
    # got = <count>:<targets>:<is an array>
    $targetCases = @(
        @{ name = 'targets-after-visit-start'; entries = @((S 'profiles'), (D 1), (T 'tile' 1), (S 'browse'), (D 2), (T 'none' 2), (D 3), (T 'ring' 3)); expect = '2:none,ring:True' },
        @{ name = 'targets-no-screen'; entries = @((D 1), (T 'ring' 1), (D 2), (T 'card' 2)); expect = '2:ring,card:True' },
        @{ name = 'targets-screen-last'; entries = @((S 'browse'), (D 1), (T 'card' 1), (S 'modal' $false)); expect = '0::True' },
        @{ name = 'targets-delivered-without-result-not-counted'; entries = @((S 'browse'), (D 1), (T 'ring' 1), (D 2)); expect = '1:ring:True' },
        @{ name = 'targets-single-is-array'; entries = @((S 'browse'), (D 1), (T 'none' 1)); expect = '1:none:True' },
        @{ name = 'targets-repeated-screen-keeps-visit'; entries = @((S 'profiles'), (D 1), (T 'tile' 1), (S 'browse'), (D 2), (T 'header' 2), (S 'browse'), (D 3), (T 'none' 3), (D 4), (T 'ring' 4)); expect = '3:header,none,ring:True' },
        @{ name = 'targets-other-root-cuts-visit'; entries = @((S 'browse'), (D 1), (T 'header' 1), (S 'browse' $false), (D 2), (T 'ring' 2)); expect = '1:ring:True' },
        @{ name = 'targets-screen-after-failure-skipped'; entries = @((S 'profiles'), (D 1), (T 'tile' 1), (S 'browse'), (D 2), (T 'ring' 2), (D 3), (T 'card' 3), (S 'modal' $false)); last = 'browse'; expect = '2:ring,card:True' },
        @{ name = 'targets-last-screen-final'; entries = @((S 'browse'), (D 1), (T 'card' 1), (S 'modal' $false)); last = 'modal'; expect = '0::True' },
        # A lastScreen the log does not carry gives $null, not the last screen of another name (DW-210).
        @{ name = 'targets-last-screen-without-any-screen-is-null'; entries = @((D 1), (T 'card' 1)); last = 'browse'; expect = 'null' },
        @{ name = 'targets-last-screen-unknown-is-null'; entries = @((S 'browse'), (D 1), (T 'card' 1), (S 'modal' $false), (D 2), (T 'modalAction' 2)); last = 'title'; expect = 'null' },
        # -PreviousVisit (DW-163): the targets of the visit before the failure screen, its repeats folded, none without one.
        @{ name = 'previous-visit-targets'; entries = @((S 'profiles'), (D 1), (T 'tile' 1), (S 'browse'), (D 2), (T 'none' 2), (D 3), (T 'header' 3), (S 'search' $false)); last = 'search'; previous = $true; expect = '2:none,header:True' },
        @{ name = 'previous-visit-repeats-folded'; entries = @((S 'profiles'), (D 1), (T 'tile' 1), (S 'browse'), (D 2), (T 'ring' 2), (S 'browse'), (D 3), (T 'header' 3), (S 'error'), (S 'error')); last = 'error'; previous = $true; expect = '2:ring,header:True' },
        @{ name = 'previous-visit-none'; entries = @((S 'error'), (D 1), (T 'x' 1)); last = 'error'; previous = $true; expect = 'null' },
        @{ name = 'previous-visit-no-screen'; entries = @((D 1), (T 'ring' 1)); last = 'error'; previous = $true; expect = 'null' },
        @{ name = 'previous-visit-last-screen-not-logged'; entries = @((S 'profiles'), (D 1), (T 'tile' 1), (S 'browse'), (D 2), (T 'header' 2)); last = 'error'; previous = $true; expect = 'null' },
        # DW-209: a result that comes after the next screen answers an OK of the visit before it.
        @{ name = 'targets-late-result-is-not-counted-on-the-next-visit'; entries = @((S 'browse'), (D 1), (S 'modal' $false), (T 'card' 1)); last = 'modal'; expect = '0::True' },
        @{ name = 'targets-late-result-is-counted-on-the-visit-of-its-ok'; entries = @((S 'browse'), (D 1), (S 'modal' $false), (T 'card' 1)); last = 'modal'; previous = $true; expect = '1:card:True' },
        @{ name = 'targets-late-result-and-own-result-of-the-next-visit'; entries = @((S 'browse'), (D 1), (S 'modal' $false), (T 'card' 1), (D 2), (T 'modalAction' 2)); last = 'modal'; expect = '1:modalAction:True' },
        @{ name = 'targets-result-without-a-delivery-is-not-counted'; entries = @((S 'browse'), (T 'ring' 1)); expect = '0::True' },
        @{ name = 'targets-the-first-result-of-a-cmdid-counts'; entries = @((S 'browse'), (D 1), (T 'ring' 1), (T 'card' 1)); expect = '1:ring:True' }
    )
    foreach ($c in $targetCases) {
        try {
            $last = if ($c.ContainsKey('last')) { $c.last } else { '' }
            $result = Get-LastScreenTargets -Entries $c.entries -LastScreen $last -PreviousVisit:($c.ContainsKey('previous'))
            $got = if ($null -eq $result) { 'null' } else { '{0}:{1}:{2}' -f @($result).Count, (@($result) -join ','), ($result -is [array]) }
        }
        catch { $got = 'THROW: ' + $_.Exception.Message }
        Report -Variant 'smoke' -Name $c.name -Got $got -Expect $c.expect
    }
}

# Get-OskReplayText of the module (ticket 8.13): the text a reader gets by walking a fresh on-screen keyboard through the (kind, phase) pairs of an app log.
# The check of tools/check-osk-netflix.ps1 (step 8) uses it to prove that the log no longer carries such a sequence, and these cases prove that it would find
# the sequence of the old log shape: the marker walk of that check gives its marker, and the word of its step 4b gives the word.
function Steps([string]$Spec) {
    # 'down down ok long-ok': one step per word; long-ok is OK with the phase long, the others are presses.
    foreach ($word in @($Spec -split '\s+' | Where-Object { $_.Length -gt 0 })) {
        if ($word -eq 'long-ok') { [pscustomobject]@{ kind = 'ok'; phase = 'long' } }
        elseif ($word -like 'repeat-*') { [pscustomobject]@{ kind = $word.Substring(7); phase = 'repeat' } }
        else { [pscustomobject]@{ kind = $word; phase = 'press' } }
    }
}
function Escape-Text([string]$Text) { -join ($Text.ToCharArray() | ForEach-Object { if ([int]$_ -lt 128) { [string]$_ } else { '\u{0:x4}' -f [int]$_ } }) }
# The walks and their texts are in tools/fixtures/osk-replay-walks.json, which the xunit test
# `The_walks_of_the_powershell_replay_port_give_the_same_text_in_the_panel_model` runs through the panel model of the app: one list for both sides.
# The marker walk is the one of the check, the word walk its step 4b: to the first letter, "123", the digit, "abc", z, "Usun" (deletes z), "Spacja",
# then a with long OK and its variant.
$replayFixture = Join-Path $PSScriptRoot 'fixtures\osk-replay-walks.json'
$replayCases = @((Get-Content -LiteralPath $replayFixture -Raw -Encoding UTF8 | ConvertFrom-Json))
Report -Variant 'osk' -Name 'replay-fixture-cases' -Got ([string]$replayCases.Count) -Expect '17'
foreach ($c in $replayCases) {
    $expect = Escape-Text ([string]$c.expect)
    try { $got = Escape-Text (Get-OskReplayText -Steps @(Steps ([string]$c.walk))) }
    catch { $got = 'THROW: ' + $_.Exception.Message }
    # Report compares with -eq, which ignores case; the replay must match exactly.
    if ($got -cne $expect -and $got -eq $expect) { $got = 'CASE: ' + $got }
    Report -Variant 'osk' -Name $c.name -Got $got -Expect $expect
}
# Ticket 10.10: the `ml-` walks are one session of the Moonlight address field (tools/check-osk-netflix.ps1 -ForegroundApp moonlight): each starts with the words of
# the one before it, so the check types only the rest of each walk into the same open keyboard.
# The phrase of step F3p of tools/check-osk-netflix.ps1 is the ticket's "pamietniki wampirow" with its Polish letters, built from code points here (20 characters).
$fgPhrase = ' pami' + [string][char]0x0119 + 'tniki wampir' + [string][char]0x00F3 + 'w'
Report -Variant 'osk' -Name 'fg-phrase-text' -Got (Escape-Text ([string]@($replayCases | Where-Object { $_.name -eq 'fg-phrase-walk' })[0].expect)) -Expect (Escape-Text $fgPhrase)
Report -Variant 'osk' -Name 'fg-phrase-length' -Got ([string]@($replayCases | Where-Object { $_.name -eq 'fg-phrase-walk' })[0].expect.Length) -Expect '20'
$mlCases = @($replayCases | Where-Object { $_.name -like 'ml-*' })
Report -Variant 'osk' -Name 'ml-walks-count' -Got ([string]$mlCases.Count) -Expect '3'
for ($i = 1; $i -lt $mlCases.Count; $i++) {
    $before = ([string]$mlCases[$i - 1].walk) + ' '
    Report -Variant 'osk' -Name ('ml-walk-extends-' + $mlCases[$i - 1].name) -Got ([string](([string]$mlCases[$i].walk).StartsWith($before, [System.StringComparison]::Ordinal))) -Expect 'True'
}

# Get-OskShowLeaks of the module (ticket 8.13, independent review): the scan of step 8 of tools/check-osk-netflix.ps1 over synthetic log entries, parsed
# with ConvertFrom-Json as Get-RunEntries does. The old log shape (an `action` and an `oskActionApplied` with kind and phase per key) is flagged and
# replays the marker; the shape of 8.13 gives zeros; entries outside a show, another showId's close, a show without a close, other entries with a panel
# kind or a key code, a keyboard entry with a field outside its list, and the opening OK's `pageActionDelivered {key}` give what the gate expects.
$markerWalk = [string]@($replayCases | Where-Object { $_.name -eq 'replay-marker-walk' })[0].walk
function Leak-Entries([string[]]$Lines) { @($Lines | ForEach-Object { $_ | ConvertFrom-Json }) }
function Leak-Summary($Leaks) { 'shows={0} action={1} applied={2} other={3} fields={4} marker={5}' -f $Leaks.shows, $Leaks.panelActionEntries, $Leaks.appliedWithKind, $Leaks.otherKeyEntries, $Leaks.fieldsOutsideList, $Leaks.replayHoldsMarker }
$open1 = '{"msg":"oskOpened","data":{"reason":"textFocus","showId":1}}'
$close1 = '{"msg":"oskClosed","data":{"reason":"back","showId":1}}'
$applied = '{"msg":"oskActionApplied","data":{"showId":1,"focusChanged":true,"typed":false,"deleted":false,"close":null}}'
$oldShape = New-Object System.Collections.Generic.List[string]
$oldShape.Add('{"msg":"action","data":{"kind":"ok","phase":"press","source":"keyboard"}}')
$oldShape.Add($open1)
foreach ($word in @($markerWalk -split ' ')) {
    $oldShape.Add('{"msg":"action","data":{"kind":"' + $word + '","phase":"press","source":"keyboard"}}')
    $oldShape.Add('{"msg":"oskActionApplied","data":{"showId":1,"kind":"' + $word + '","phase":"press","focusChanged":true,"typed":false,"deleted":false,"close":null}}')
}
$oldShape.Add($close1)
$leakCases = @(
    @{ name = 'leaks-old-shape-is-flagged-and-replays-the-marker'; lines = $oldShape.ToArray(); expect = 'shows=1 action=12 applied=12 other=0 fields=12 marker=True' },
    @{ name = 'leaks-shape-of-8.13-gives-zeros'; lines = @($open1, '{"msg":"pageActionDelivered","data":{"appId":"a","cmdId":3,"key":"ok"}}', $applied, $applied, '{"msg":"action","data":{"kind":"home","phase":"press","source":"remote"}}', '{"msg":"action","data":{"kind":"keyboard","phase":"press","source":"remote"}}', $close1); expect = 'shows=1 action=0 applied=0 other=0 fields=0 marker=False' },
    @{ name = 'leaks-oskClosed-with-an-action-name-is-not-a-panel-key'; lines = @($open1, $applied, '{"msg":"oskClosed","data":{"reason":"back","showId":1,"action":"back"}}'); expect = 'shows=1 action=0 applied=0 other=0 fields=0 marker=False' },
    @{ name = 'leaks-entries-outside-the-show-are-not-counted'; lines = @('{"msg":"action","data":{"kind":"ok","phase":"press","source":"remote"}}', $open1, $applied, $close1, '{"msg":"action","data":{"kind":"down","phase":"press","source":"remote"}}'); expect = 'shows=1 action=0 applied=0 other=0 fields=0 marker=False' },
    @{ name = 'leaks-a-close-of-another-show-does-not-end-the-show'; lines = @($open1, '{"msg":"oskClosed","data":{"reason":"back","showId":2}}', '{"msg":"action","data":{"kind":"down","phase":"press","source":"remote"}}', $close1); expect = 'shows=1 action=1 applied=0 other=0 fields=0 marker=False' },
    @{ name = 'leaks-a-show-without-a-close-ends-at-the-next-open'; lines = @($open1, '{"msg":"action","data":{"kind":"down","phase":"press","source":"remote"}}', '{"msg":"oskOpened","data":{"reason":"keyboard","showId":2}}', '{"msg":"oskClosed","data":{"reason":"back","showId":2}}', '{"msg":"action","data":{"kind":"down","phase":"press","source":"remote"}}'); expect = 'shows=2 action=1 applied=0 other=0 fields=0 marker=False' },
    @{ name = 'leaks-other-entries-with-a-panel-kind-or-a-key-code'; lines = @($open1, '{"msg":"keyTrace","data":{"vk":"0x28","transition":"down"}}', '{"msg":"hidTrace","data":{"usagePage":"0x000C","usage":"0x0042"}}', '{"msg":"shellActionDropped","data":{"kind":"down","phase":"press","reason":"x"}}', $close1); expect = 'shows=1 action=0 applied=0 other=3 fields=0 marker=False' },
    @{ name = 'leaks-a-keyboard-entry-with-a-field-outside-its-list'; lines = @($open1, '{"msg":"oskActionApplied","data":{"showId":1,"focusChanged":true,"typed":false,"deleted":false,"close":null,"col":3}}', '{"msg":"oskPointerApplied","data":{"showId":1,"event":"move","focusChanged":true,"typed":false,"deleted":false,"close":null}}', $close1); expect = 'shows=1 action=0 applied=0 other=0 fields=1 marker=False' },
    @{ name = 'leaks-8.25-opened-with-field-fieldgained-and-the-body-font-are-in-their-lists'; lines = @('{"msg":"oskOpened","data":{"reason":"keyboard","showId":1,"appId":"netflix","field":false}}', '{"msg":"oskFont","data":{"requested":"Roboto Flex","loaded":"Roboto Flex","loadedBody":"Roboto Flex"}}', '{"msg":"oskFieldGained","data":{"reason":"textFocus","showId":1,"appId":"netflix"}}', $close1); expect = 'shows=1 action=0 applied=0 other=0 fields=0 marker=False' },
    @{ name = 'leaks-8.25-fieldgained-with-a-field-outside-its-list'; lines = @($open1, '{"msg":"oskFieldGained","data":{"reason":"textFocus","showId":1,"appId":"netflix","text":"x"}}', $close1); expect = 'shows=1 action=0 applied=0 other=0 fields=1 marker=False' },
    @{ name = 'leaks-no-open-gives-no-show'; lines = @('{"msg":"action","data":{"kind":"down","phase":"press","source":"remote"}}'); expect = 'shows=0 action=0 applied=0 other=0 fields=0 marker=False' }
)
foreach ($c in $leakCases) {
    try { $got = Leak-Summary (Get-OskShowLeaks -Entries @(Leak-Entries $c.lines) -Marker 'zqzq') }
    catch { $got = 'THROW: ' + $_.Exception.Message }
    Report -Variant 'osk' -Name $c.name -Got $got -Expect $c.expect
}

# Get-ShellAfterOskClose of the module (ticket 8.21, independent review): the "no shell after Back" scan of tools/check-osk-netflix.ps1 and
# tools/check-netflix-dpad over synthetic log entries. The show is found by its showId; the loop logs a step's `appStateChanged` before its `oskClosed`,
# so a foreground>background in the closing step is counted; an earlier Home's ShowShell (another show) and another app's state change are not.
$sOpen1 = '{"msg":"oskOpened","data":{"reason":"textFocus","showId":1,"appId":"netflix"}}'
$sOpen2 = '{"msg":"oskOpened","data":{"reason":"textFocus","showId":2,"appId":"netflix"}}'
$sBack2 = '{"msg":"oskClosed","data":{"reason":"back","showId":2,"appId":"netflix","action":"back"}}'
$sHome1 = '{"msg":"oskClosed","data":{"reason":"exit","showId":1,"appId":"netflix","action":"home"}}'
$sLeft = '{"msg":"appStateChanged","data":{"appId":"netflix","from":"Foreground","to":"Background","cause":"Action"}}'
$sLeftOther = '{"msg":"appStateChanged","data":{"appId":"other","from":"Foreground","to":"Background","cause":"Action"}}'
$sShell = '{"msg":"windowCommand","data":{"type":"ShowShell","result":"completed"}}'
$sOtherCmd = '{"msg":"windowCommand","data":{"type":"FocusApp","result":"completed"}}'
$shellCases = @(
    @{ name = 'shell-clean-back'; lines = @($sOpen2, $sBack2, $sOtherCmd); show = '2'; expect = 'found=True shell=0 left=0' },
    @{ name = 'shell-state-change-before-the-close-is-counted'; lines = @($sOpen2, $sLeft, $sBack2, $sShell); show = '2'; expect = 'found=True shell=1 left=1' },
    @{ name = 'shell-an-earlier-home-of-another-show-is-not-counted'; lines = @($sOpen1, $sLeft, $sHome1, $sShell, $sOpen2, $sBack2); show = '2'; expect = 'found=True shell=0 left=0' },
    @{ name = 'shell-the-earlier-home-itself-is-counted'; lines = @($sOpen1, $sLeft, $sHome1, $sShell, $sOpen2, $sBack2); show = '1'; expect = 'found=True shell=1 left=1' },
    @{ name = 'shell-another-app-does-not-count'; lines = @($sOpen2, $sLeftOther, $sBack2); show = '2'; expect = 'found=True shell=0 left=0' },
    @{ name = 'shell-a-shell-after-the-close-is-counted'; lines = @($sOpen2, $sBack2, $sLeft, $sShell); show = '2'; expect = 'found=True shell=1 left=1' },
    @{ name = 'shell-the-next-show-ends-the-scan'; lines = @($sOpen1, '{"msg":"oskClosed","data":{"reason":"back","showId":1}}', $sOpen2, $sShell); show = '1'; expect = 'found=True shell=0 left=0' },
    @{ name = 'shell-no-open-starts-after-the-previous-close'; lines = @($sShell, $sHome1, $sLeft, $sBack2); show = '2'; expect = 'found=True shell=0 left=1' },
    @{ name = 'shell-an-unknown-show-is-not-found'; lines = @($sOpen2, $sBack2); show = '3'; expect = 'found=False shell=0 left=0' },
    @{ name = 'shell-within-the-window-after-the-close-is-counted'; lines = @($sOpen2, '{"ts":"2026-11-15T12:00:00.000Z","msg":"oskClosed","data":{"reason":"back","showId":2}}', '{"ts":"2026-11-15T12:00:01.400Z","msg":"windowCommand","data":{"type":"ShowShell"}}'); show = '2'; expect = 'found=True shell=1 left=0' },
    @{ name = 'shell-past-the-window-after-the-close-is-not-counted'; lines = @($sOpen2, '{"ts":"2026-11-15T12:00:00.000Z","msg":"oskClosed","data":{"reason":"back","showId":2}}', '{"ts":"2026-11-15T12:00:03.000Z","msg":"windowCommand","data":{"type":"ShowShell"}}', $sLeft); show = '2'; expect = 'found=True shell=0 left=0' }
)
foreach ($c in $shellCases) {
    try {
        $shell = Get-ShellAfterOskClose -Entries @(Leak-Entries $c.lines) -ShowId $c.show -AppId 'netflix'
        $got = 'found={0} shell={1} left={2}' -f $shell.found, $shell.showShell, $shell.leftForeground
    }
    catch { $got = 'THROW: ' + $_.Exception.Message }
    Report -Variant 'osk' -Name $c.name -Got $got -Expect $c.expect
}

# Resolve-CursorLanding of the module (ticket 8.19, DW-267): the verdict of one cursor measurement of step 4 of tools/check-osk-netflix.ps1 over synthetic
# attempts (off = px from the target on the first read, drift = px the cursor moved between two reads 80 ms apart). A fixed offset at rest keeps the old
# verdict `mismatch` (4 px, a whole screen half), a moving cursor is `moving`, never `mismatch`.
function A([int]$Off, [int]$Drift) { [pscustomobject]@{ off = $Off; drift = $Drift } }
$landingCases = @(
    @{ name = 'landing-rest'; attempts = @((A 0 0)); threshold = 3; expect = 'ok off=0 still=1 drift=0' },
    @{ name = 'landing-rounding'; attempts = @((A 1 0)); threshold = 3; expect = 'ok off=1 still=1 drift=0' },
    @{ name = 'landing-at-the-threshold'; attempts = @((A 3 0)); threshold = 3; expect = 'ok off=3 still=1 drift=0' },
    @{ name = 'landing-mismatch-4px'; attempts = @((A 4 0), (A 4 0), (A 4 0)); threshold = 3; expect = 'mismatch off=4 still=3 drift=0' },
    @{ name = 'landing-mismatch-half-screen'; attempts = @((A 1920 0), (A 1920 0), (A 1920 0)); threshold = 3; expect = 'mismatch off=1920 still=3 drift=0' },
    @{ name = 'landing-mismatch-uses-the-smallest-off'; attempts = @((A 5 0), (A 4 0)); threshold = 3; expect = 'mismatch off=4 still=2 drift=0' },
    @{ name = 'landing-brief-move'; attempts = @((A 4 3), (A 0 0)); threshold = 3; expect = 'ok off=0 still=1 drift=3' },
    @{ name = 'landing-continuous-move'; attempts = @((A 4 3), (A 9 2), (A 2 5)); threshold = 3; expect = 'moving off=2 still=0 drift=5' },
    @{ name = 'landing-one-attempt-at-rest-too-far'; attempts = @((A 5 0), (A 7 2), (A 9 1)); threshold = 3; expect = 'moving off=5 still=1 drift=2' },
    @{ name = 'landing-edge-one-px'; attempts = @((A 1 0)); threshold = 1; expect = 'ok off=1 still=1 drift=0' },
    @{ name = 'landing-edge-gap-over-one-px'; attempts = @((A 30 0), (A 30 0), (A 30 0)); threshold = 1; expect = 'mismatch off=30 still=3 drift=0' },
    @{ name = 'landing-edge-moving'; attempts = @((A 3 4), (A 2 6), (A 5 2)); threshold = 1; expect = 'moving off=2 still=0 drift=6' },
    # Ticket 11.17 (DW-271): two attempts at rest that disagree with each other are a cursor moved by another source between the reads, not a steady mismatch.
    @{ name = 'dw271-steady-offset-is-mismatch'; attempts = @((A 4 0), (A 4 0), (A 4 0)); threshold = 3; expect = 'mismatch off=4 still=3 drift=0' },
    @{ name = 'dw271-offsets-at-rest-that-differ-are-moving'; attempts = @((A 4 0), (A 9 0)); threshold = 3; expect = 'moving off=4 still=2 drift=0' },
    @{ name = 'dw271-spread-at-the-threshold-is-mismatch'; attempts = @((A 4 0), (A 7 0)); threshold = 3; expect = 'mismatch off=4 still=2 drift=0' },
    @{ name = 'dw271-spread-over-the-threshold-is-moving'; attempts = @((A 4 0), (A 8 0)); threshold = 3; expect = 'moving off=4 still=2 drift=0' },
    @{ name = 'dw271-edge-gaps-that-differ-over-one-px-are-moving'; attempts = @((A 30 0), (A 33 0), (A 30 0)); threshold = 1; expect = 'moving off=30 still=3 drift=0' },
    @{ name = 'dw271-a-landing-still-wins-over-the-spread'; attempts = @((A 4 0), (A 9 0), (A 2 0)); threshold = 3; expect = 'ok off=2 still=3 drift=0' }
)
foreach ($c in $landingCases) {
    try {
        $landing = Resolve-CursorLanding -Attempts @($c.attempts) -ThresholdPx $c.threshold
        $got = '{0} off={1} still={2} drift={3}' -f $landing.verdict, $landing.off, $landing.still, $landing.maxDrift
    }
    catch { $got = 'THROW: ' + $_.Exception.Message }
    Report -Variant 'cursor' -Name $c.name -Got $got -Expect $c.expect
}

# Test-ClipInsetOfWindow and Get-MaxClipInset of the module (ticket 8.22, DW-288, DW-243): the cursor clip of the app is the window rectangle drawn in by one
# corner inset, so step 6c of tools/check-osk-netflix.ps1 asks whether the clip is on the window with this rule, not by comparing it with the window rectangle.
# The window is the one of the E2E of ticket 8.22 at 200%: 224,1388-3616,2052, the clip 237,1401-3603,2039 (inset 13), the whole screen with a foreign window on top.
function Rc([int]$Left, [int]$Top, [int]$Right, [int]$Bottom) { [pscustomobject]@{ Left = $Left; Top = $Top; Right = $Right; Bottom = $Bottom } }
$clipWindow = Rc 224 1388 3616 2052
$clipCases = @(
    @{ name = 'clip-inset-13-is-on-the-window'; clip = (Rc 237 1401 3603 2039); expect = 'onWindow=True same=True inset=13' },
    @{ name = 'clip-equal-to-the-window-is-on-the-window'; clip = (Rc 224 1388 3616 2052); expect = 'onWindow=True same=True inset=0' },
    @{ name = 'clip-inset-at-the-maximum'; clip = (Rc 268 1432 3572 2008); expect = 'onWindow=True same=True inset=44' },
    @{ name = 'clip-inset-over-the-maximum'; clip = (Rc 269 1433 3571 2007); expect = 'onWindow=False same=True inset=45' },
    @{ name = 'clip-unequal-insets'; clip = (Rc 237 1401 3603 2052); expect = 'onWindow=False same=False inset=13' },
    @{ name = 'clip-unequal-right-inset-only'; clip = (Rc 237 1401 3616 2039); expect = 'onWindow=False same=False inset=13' },
    @{ name = 'clip-equal-to-the-window-is-not-drawn-in'; clip = (Rc 224 1388 3616 2052); minInset = 1; expect = 'onWindow=False same=True inset=0' },
    @{ name = 'clip-inset-13-is-drawn-in'; clip = (Rc 237 1401 3603 2039); minInset = 1; expect = 'onWindow=True same=True inset=13' },
    @{ name = 'clip-whole-screen-with-a-foreign-window'; clip = (Rc 0 0 3840 2160); expect = 'onWindow=False same=False inset=-224' },
    @{ name = 'clip-wider-than-the-window-by-one-inset'; clip = (Rc 211 1375 3629 2065); expect = 'onWindow=False same=True inset=-13' }
)
foreach ($c in $clipCases) {
    try {
        $minInset = if ($c.ContainsKey('minInset')) { [int]$c.minInset } else { 0 }
        $fit = Test-ClipInsetOfWindow -Clip $c.clip -Rect $clipWindow -MaxInset 44 -MinInset $minInset
        $got = 'onWindow={0} same={1} inset={2}' -f $fit.onWindow, $fit.same, $fit.inset
    }
    catch { $got = 'THROW: ' + $_.Exception.Message }
    Report -Variant 'cursor' -Name $c.name -Got $got -Expect $c.expect
}
foreach ($c in @(@{ width = 3392; expect = 44 }, @{ width = 1696; expect = 22 }, @{ width = 1697; expect = 23 })) {
    try { $got = [string](Get-MaxClipInset -PanelWidth $c.width) }
    catch { $got = 'THROW: ' + $_.Exception.Message }
    Report -Variant 'cursor' -Name "clip-max-inset-$($c.width)" -Got $got -Expect ([string]$c.expect)
}

# The measuring loops of step 4 (ticket 8.19) over stubbed reads of the cursor: each read takes the next point, moves and pushes only count.
$oskAst = [System.Management.Automation.Language.Parser]::ParseFile((Join-Path $PSScriptRoot 'check-osk-netflix.ps1'), [ref]$null, [ref]$null)
foreach ($name in 'Get-CursorDrift', 'Measure-CenterLanding', 'Measure-EdgeLanding') {
    $found = @($oskAst.FindAll({ param($n) $n -is [System.Management.Automation.Language.FunctionDefinitionAst] -and $n.Name -ceq $name }, $true))
    if ($found.Count -ne 1) { Report -Variant 'cursor' -Name "loop-function $name" -Got "$($found.Count) definitions" -Expect '1 definitions'; continue }
    . ([ScriptBlock]::Create($found[0].Extent.Text))
}
$attemptsAssignment = @($oskAst.FindAll({ param($n) $n -is [System.Management.Automation.Language.AssignmentStatementAst] -and $n.Left.Extent.Text -ceq '$script:LandingAttempts' }, $true))
if ($attemptsAssignment.Count -eq 1) { . ([ScriptBlock]::Create($attemptsAssignment[0].Extent.Text)) }
else { Report -Variant 'cursor' -Name 'loop-attempts' -Got "$($attemptsAssignment.Count) assignments" -Expect '1 assignments' }
$cursorReads = New-Object System.Collections.Generic.Queue[object]
$cursorMoves = 0
function Get-CursorPhysical { $point = $script:cursorReads.Dequeue(); return [pscustomobject]@{ X = $point[0]; Y = $point[1] } }
function Move-CursorTo { param([int]$X, [int]$Y) $script:cursorMoves++ }
function Move-CursorBy { param([int]$Dx, [int]$Dy) $script:cursorMoves++ }
function Set-CursorReads { param([object[]]$Points) $script:cursorReads.Clear(); $script:cursorMoves = 0; foreach ($point in $Points) { $script:cursorReads.Enqueue($point) } }
$windowRect = [pscustomobject]@{ Left = 0; Top = 0; Right = 200; Bottom = 100 }
$rightEdge = @{ name = 'right'; dx = 4000; dy = 0 }
$loopCases = @(
    @{ name = 'loop-center-at-rest'; kind = 'center'; reads = @(@(100, 100), @(100, 100)); expect = 'ok off=0 attempts=[0/0] moves=1 left=0' },
    @{ name = 'loop-center-retry-after-a-move'; kind = 'center'; reads = @(@(110, 100), @(112, 100), @(100, 100), @(100, 100)); expect = 'ok off=0 attempts=[10/2 0/0] moves=2 left=0' },
    @{ name = 'loop-center-fixed-offset'; kind = 'center'; reads = @(@(104, 100), @(104, 100), @(104, 100), @(104, 100), @(104, 100), @(104, 100)); expect = 'mismatch off=4 attempts=[4/0 4/0 4/0] moves=3 left=0' },
    @{ name = 'loop-center-never-rests'; kind = 'center'; reads = @(@(110, 100), @(120, 100), @(130, 100), @(140, 100), @(150, 100), @(160, 100)); expect = 'moving off=10 attempts=[10/10 30/10 50/10] moves=3 left=0' },
    @{ name = 'loop-edge-on-the-edge'; kind = 'edge'; reads = @(@(199, 50), @(199, 50)); expect = 'ok off=0 attempts=[0/0] moves=3 left=0 inside=True' },
    @{ name = 'loop-edge-off-from-the-first-read'; kind = 'edge'; reads = @(@(190, 50), @(199, 50), @(199, 50), @(199, 50)); expect = 'ok off=0 attempts=[9/9 0/0] moves=6 left=0 inside=True' },
    @{ name = 'loop-edge-fixed-gap'; kind = 'edge'; reads = @(@(150, 50), @(150, 50), @(150, 50), @(150, 50), @(150, 50), @(150, 50)); expect = 'mismatch off=49 attempts=[49/0 49/0 49/0] moves=9 left=0 inside=True' },
    @{ name = 'loop-edge-outside-stops-at-once'; kind = 'edge'; reads = @(@(250, 50), @(250, 50), @(199, 50), @(199, 50)); expect = 'outside off=51 attempts=[51/0] moves=3 left=2 inside=False' }
)
foreach ($c in $loopCases) {
    try {
        Set-CursorReads -Points $c.reads
        if ($c.kind -eq 'center') {
            $measure = Measure-CenterLanding -X 100 -Y 100
            $verdict = $measure.landing.verdict
            $tail = ''
        }
        else {
            $measure = Measure-EdgeLanding -Edge $rightEdge -Rect $windowRect
            $verdict = $measure.verdict
            $tail = " inside=$($measure.inside)"
        }
        $shape = (@($measure.attempts | ForEach-Object { '{0}/{1}' -f $_.off, $_.drift }) -join ' ')
        $got = '{0} off={1} attempts=[{2}] moves={3} left={4}{5}' -f $verdict, $measure.landing.off, $shape, $cursorMoves, $cursorReads.Count, $tail
    }
    catch { $got = 'THROW: ' + $_.Exception.Message }
    Report -Variant 'cursor' -Name $c.name -Got $got -Expect $c.expect
}

# Find-CardPointUnder and Get-GalleryCardRects of step 7 (ticket 8.15, E2E attempt 1): over a stubbed page, with none, one and several cards. In Windows PowerShell 5.1
# the cards used to reach the loop as one array, and `originX + $card.x * dpr` threw op_Addition on the first run with two cards in the gallery.
foreach ($name in 'Get-GalleryCardRects', 'Find-CardPointUnder', 'ConvertTo-CssPoint', 'Get-CssPointFacts') {
    $found = @($oskAst.FindAll({ param($n) $n -is [System.Management.Automation.Language.FunctionDefinitionAst] -and $n.Name -ceq $name }, $true))
    if ($found.Count -ne 1) { Report -Variant 'cursor' -Name "card-function $name" -Got "$($found.Count) definitions" -Expect '1 definitions'; continue }
    . ([ScriptBlock]::Create($found[0].Extent.Text))
}
$pageCards = '[]'
$pageInCard = $true
function Invoke-PageEvaluate {
    param([string]$Expression)
    if ($Expression.Contains('getBoundingClientRect')) { return $script:pageCards }
    return ('{{"inCard":{0},"inGallery":true,"previewOpen":false,"hit":"a"}}' -f $script:pageInCard.ToString().ToLowerInvariant())
}
$calibration = [pscustomobject]@{ dpr = 2.0; originX = 10.0; originY = 20.0 }
$keyboardRect = [pscustomobject]@{ Left = 0; Top = 1000; Right = 2000; Bottom = 1400 }
$oneCard = '{"x":100,"y":480,"w":300,"h":200}'
$twoCards = '[' + $oneCard + ',{"x":420,"y":480,"w":400,"h":200}]'
$cardCases = @(
    @{ name = 'cards-none'; json = '[]'; inCard = $true; expect = 'cards=0 point=none' },
    @{ name = 'cards-one'; json = "[$oneCard]"; inCard = $true; expect = 'cards=1 point=510,1200' },
    @{ name = 'cards-two-the-larger-overlap-wins'; json = $twoCards; inCard = $true; expect = 'cards=2 point=1250,1200' },
    @{ name = 'cards-the-page-sees-no-card'; json = $twoCards; inCard = $false; expect = 'cards=2 point=none' },
    @{ name = 'cards-outside-the-keyboard'; json = '[{"x":100,"y":100,"w":300,"h":200},{"x":420,"y":100,"w":300,"h":200}]'; inCard = $true; expect = 'cards=2 point=none' }
)
foreach ($c in $cardCases) {
    try {
        $script:pageCards = $c.json
        $script:pageInCard = $c.inCard
        $cards = @(Get-GalleryCardRects)
        $point = Find-CardPointUnder -Calibration $calibration -Rect $keyboardRect
        $got = 'cards={0} point={1}' -f $cards.Count, $(if ($null -eq $point) { 'none' } else { '{0},{1}' -f $point.x, $point.y })
    }
    catch { $got = 'THROW: ' + $_.Exception.Message }
    Report -Variant 'cursor' -Name $c.name -Got $got -Expect $c.expect
}

# Ticket 11.17: the decisions that tools/check-osk-netflix.ps1 took out of its steps, each with a green and a red case, named by the entry of the register they close
# (DW-298, DW-275, DW-276, DW-280). The functions come out of the AST of the script, as above, and run over synthetic measurements.
foreach ($name in 'Test-InRect', 'Test-InInsetBand', 'Get-ReopenClipVerdict', 'Get-CornerClickProblems', 'Get-AfterCloseSampleProblems', 'Get-PreviewControlProblems', 'Get-DoneHoldProblems', 'Get-SeriesExitFindings', 'Add-SeriesExitFindings', 'Get-ShortHoldProblems', 'Get-BareRingProblems', 'Get-SearchFieldGivenProblems', 'Add-KnownRed') {
    $found = @($oskAst.FindAll({ param($n) $n -is [System.Management.Automation.Language.FunctionDefinitionAst] -and $n.Name -ceq $name }, $true))
    if ($found.Count -ne 1) { Report -Variant 'steps' -Name "step-function $name" -Got "$($found.Count) definitions" -Expect '1 definitions'; continue }
    . ([ScriptBlock]::Create($found[0].Extent.Text))
}
function Report-Problems([string]$Name, [object[]]$Problems, [string]$Pattern, [int]$Count) {
    # `Count` problems, and, when a pattern is given, one of them matches it.
    $list = @($Problems)
    $matched = if ($Pattern.Length -eq 0) { 'n/a' } else { [string](@($list | Where-Object { $_ -match $Pattern }).Count -ge 1) }
    Report -Variant 'steps' -Name $Name -Got ('problems={0} match={1}' -f $list.Count, $matched) -Expect ('problems={0} match={1}' -f $Count, $(if ($Pattern.Length -eq 0) { 'n/a' } else { 'True' }))
}

# DW-298: the band of 4.0 is [rect.Left, clip.Left) over the height of the rectangle; the reopened window of `reopen-open-back` decides N/A, not a failed clip.
$bandRect = Rc 224 1388 3616 2052
$bandClip = Rc 237 1401 3603 2039
function Pt([int]$X, [int]$Y) { [pscustomobject]@{ X = $X; Y = $Y } }
foreach ($c in @(
        @{ name = 'dw298-band-the-left-edge-is-in-the-band'; point = (Pt 224 1720); clip = $bandClip; expect = 'True' },
        @{ name = 'dw298-band-the-last-pixel-of-the-strip'; point = (Pt 236 1720); clip = $bandClip; expect = 'True' },
        @{ name = 'dw298-band-inside-the-clip-is-not-in-the-band'; point = (Pt 237 1720); clip = $bandClip; expect = 'False' },
        @{ name = 'dw298-band-left-of-the-window-is-not-in-the-band'; point = (Pt 223 1720); clip = $bandClip; expect = 'False' },
        @{ name = 'dw298-band-above-the-window-is-not-in-the-band'; point = (Pt 224 1387); clip = $bandClip; expect = 'False' },
        @{ name = 'dw298-band-a-window-with-no-strip-has-no-point'; point = (Pt 224 1720); clip = (Rc 224 1388 3616 2052); expect = 'False' })) {
    Report -Variant 'steps' -Name $c.name -Got ([string](Test-InInsetBand -Point $c.point -Rect $bandRect -Clip $c.clip)) -Expect $c.expect
}
$reopen = Get-ReopenClipVerdict -Label 'results-back' -CursorInside $true -Engaged $true -ClipText '1,2,3,4'
Report -Variant 'steps' -Name 'dw298-reopen-inside-and-engaged' -Got ('problem=[{0}] na=[{1}]' -f $reopen.problem, $reopen.notApplicable) -Expect 'problem=[] na=[]'
$reopen = Get-ReopenClipVerdict -Label 'results-back' -CursorInside $true -Engaged $false -ClipText '1,2,3,4'
Report -Variant 'steps' -Name 'dw298-reopen-inside-not-engaged-is-a-problem' -Got ('problem=[{0}] na=[{1}]' -f $reopen.problem, $reopen.notApplicable) -Expect 'problem=[results-back: the clip did not engage after the reopen with the cursor inside the keyboard window (GetClipCursor is 1,2,3,4)] na=[]'
$reopen = Get-ReopenClipVerdict -Label 'results-back' -CursorInside $false -Engaged $false -ClipText '1,2,3,4'
Report -Variant 'steps' -Name 'dw298-reopen-outside-is-not-applicable' -Got ('problem=[{0}] na-has-reason=[{1}]' -f $reopen.problem, ($reopen.notApplicable -like '*reopen-open-back*outside the reopened keyboard window*')) -Expect 'problem=[] na-has-reason=[True]'

# DW-275: the decision of the corner click of 4.6. Today the live click never reaches the page (the clip corner is in the rounded region), so the red fixtures
# carry the proof that the decision would see it: a click the page counted, a recorder that was not in the page, a close, a typed key.
function Corner([hashtable]$Change = @{}) {
    $record = [ordered]@{ name = 'up-left'; atX = 237; atY = 1401; onKeyboard = $true; movesBase = 4; pageMoves = 0; clicksBefore = 0; pageClicks = 0; closed = 0; open = $true; focusLost = 0; fieldFocused = $true; fieldIsMarker = $true; applied = 0 }
    foreach ($key in $Change.Keys) { $record[$key] = $Change[$key] }
    return [pscustomobject]$record
}
Report-Problems 'dw275-corner-click-swallowed' @((Get-CornerClickProblems -Record (Corner)).problems) '' 0
Report-Problems 'dw275-corner-click-reached-the-page' @((Get-CornerClickProblems -Record (Corner @{ pageClicks = 1 })).problems) '^cursor: a click in the up-left corner reached the page$' 1
Report-Problems 'dw275-corner-click-recorder-missing' @((Get-CornerClickProblems -Record (Corner @{ clicksBefore = -1; pageClicks = -1 })).problems) 'click recorder was not in the page' 1
Report-Problems 'dw275-corner-click-page-moved' @((Get-CornerClickProblems -Record (Corner @{ pageMoves = 2 })).problems) 'the page saw 2 mousemove' 1
Report-Problems 'dw275-corner-not-on-the-keyboard' @((Get-CornerClickProblems -Record (Corner @{ onKeyboard = $false })).problems) 'is not over the keyboard window' 1
Report-Problems 'dw275-corner-click-applied-by-keyboard' @((Get-CornerClickProblems -Record (Corner @{ applied = 1 })).problems) 'was applied by the keyboard' 1
$cornerClosed = Get-CornerClickProblems -Record (Corner @{ closed = 1; open = $false; fieldFocused = $false })
Report -Variant 'steps' -Name 'dw275-corner-click-closed-the-keyboard' -Got ('problems={0} closed={1} first=[{2}]' -f @($cornerClosed.problems).Count, $cornerClosed.keyboardClosed, @($cornerClosed.problems)[0]) -Expect 'problems=1 closed=True first=[cursor: a click in the up-left corner closed the keyboard]'

# DW-276: the samples after the close (a preview or a hover in any sample, not only the last; outside the view, too short or none is "not measured") and the
# positive control (a latch over all samples: the preview's modal covers the card, so the last sample alone has no hover).
function Sample([int]$T, [bool]$Hover = $false, [bool]$Preview = $false, [bool]$InView = $true, [bool]$Sheet = $true) { [pscustomobject]@{ t = $T; inView = $InView; inCard = $true; cardHovered = $Hover; previewOpen = $Preview; pointerSheetOn = $Sheet } }
function Quiet-Samples { @(0, 150, 300, 600, 1000, 1500, 2000, 2500, 3000 | ForEach-Object { Sample $_ }) }
Report-Problems 'dw276-after-close-quiet-for-3-s' @(Get-AfterCloseSampleProblems -Label 'results-back' -Samples (Quiet-Samples)) '' 0
$samples = @(Quiet-Samples | ForEach-Object { if ($_.t -eq 1000) { Sample 1000 $false $true } else { $_ } })
Report-Problems 'dw276-after-close-preview-at-1-s' @(Get-AfterCloseSampleProblems -Label 'results-back' -Samples $samples) 'a hover preview opened under the closed keyboard \(first sample at 1000 ms' 1
$samples = @(Quiet-Samples | ForEach-Object { if ($_.t -eq 600) { Sample 600 $true $false } else { $_ } })
Report-Problems 'dw276-after-close-hover-at-0-6-s' @(Get-AfterCloseSampleProblems -Label 'results-done' -Samples $samples) 'has the hover after the close \(first sample at 600 ms' 1
Report-Problems 'dw276-after-close-a-gap-in-the-samples' @(Get-AfterCloseSampleProblems -Label 'results-back' -Samples @(Quiet-Samples | Where-Object { $_.t -ne 1000 -and $_.t -ne 1500 -and $_.t -ne 2000 })) 'gap of 1900 ms, more than 500 ms' 1
$samples = @(Quiet-Samples | ForEach-Object { Sample $_.t $false $false $false })
Report-Problems 'dw276-after-close-outside-the-view' @(Get-AfterCloseSampleProblems -Label 'results-back' -Samples $samples) 'outside the view of the page.*not measured' 1
Report-Problems 'dw276-after-close-samples-stop-early' @(Get-AfterCloseSampleProblems -Label 'results-back' -Samples @(Quiet-Samples | Where-Object { $_.t -le 2000 })) 'stop at 2000 ms, expected at least 3000 ms' 1
Report-Problems 'dw276-after-close-no-samples' @(Get-AfterCloseSampleProblems -Label 'results-back' -Samples @()) 'no sample of the cursor point' 1
# Independent review of 11.17: one late sample is not a span from the start (the first gap counts from t = 0), and a sample with no facts measured nothing.
Report-Problems 'review-after-close-one-late-sample-is-not-measured' @(Get-AfterCloseSampleProblems -Label 'results-back' -Samples @((Sample 3000))) 'gap of 3000 ms' 1
$samples = @(Quiet-Samples | ForEach-Object { if ($_.t -eq 1500) { [pscustomobject]@{ t = 1500; inView = $null; inCard = $null; cardHovered = $null; previewOpen = $null; pointerSheetOn = $true } } else { $_ } })
Report-Problems 'review-after-close-a-sample-with-no-facts-is-not-measured' @(Get-AfterCloseSampleProblems -Label 'results-back' -Samples $samples) '1 samples after the close have no inView.*first at 1500 ms' 1
Report-Problems 'dw276-after-close-sheet-off-at-the-end'@(Get-AfterCloseSampleProblems -Label 'results-back' -Samples @(Quiet-Samples | ForEach-Object { if ($_.t -eq 3000) { Sample 3000 $false $false $true $false } else { $_ } })) 'does not hold the sheet' 1
function Control([double]$Seconds, [bool]$Hover, [bool]$Preview, [bool]$Sheet = $false, [bool]$Hidden = $false) { [pscustomobject]@{ seconds = $Seconds; pointerSheetOn = $Sheet; cardHovered = $Hover; previewOpen = $Preview; cursorHandleZero = $Hidden } }
$wake = [pscustomobject]@{ wakeSeen = $true }
# The run of ticket 11.16: hover from 0.83 s, the preview from 1.65 s, and in the last sample the card under the modal has no hover.
$control1116 = @((Control 0.0 $false $false), (Control 0.83 $true $false), (Control 1.65 $true $true), (Control 2.4 $false $true))
Report-Problems 'dw276-control-the-run-of-11-16-passes' @(Get-PreviewControlProblems -Wake $wake -Samples $control1116) '' 0
Report-Problems 'dw276-control-no-hover-in-any-sample' @(Get-PreviewControlProblems -Wake $wake -Samples @((Control 0.0 $false $false), (Control 0.8 $false $true))) '^preview-control: the card under the cursor has no hover after the trusted moves$' 1
Report-Problems 'dw276-control-no-preview-in-any-sample' @(Get-PreviewControlProblems -Wake $wake -Samples @((Control 0.0 $false $false), (Control 0.8 $true $false), (Control 1.6 $true $false))) '^preview-control: the preview detector saw no preview over a card$' 1
Report-Problems 'dw276-control-the-moves-did-not-reach-the-page' @(Get-PreviewControlProblems -Wake ([pscustomobject]@{ wakeSeen = $false }) -Samples $control1116) 'BLOCKED \(ticket 8.23\)' 1
Report-Problems 'dw276-control-the-sheet-is-still-on' @(Get-PreviewControlProblems -Wake $wake -Samples @((Control 0.0 $true $true), (Control 0.8 $true $true $true))) 'the sheet with pointer-events none is still on' 1
Report-Problems 'dw276-control-the-cursor-is-still-hidden' @(Get-PreviewControlProblems -Wake $wake -Samples @((Control 0.0 $true $true), (Control 0.8 $true $true $false $true))) 'the cursor is still hidden' 1
Report-Problems 'dw276-control-no-samples' @(Get-PreviewControlProblems -Wake $wake -Samples @()) 'no sample of the control loop' 1

# DW-280: "Gotowe" held (mouse and OK), the series on "Usun" that the cursor leaves, and the hold below the threshold.
function Done-Entry([hashtable]$Data = @{}) { $d = [ordered]@{ showId = 1; focusChanged = $false; typed = $false; deleted = $false; close = $null }; foreach ($k in $Data.Keys) { $d[$k] = $Data[$k] }; [pscustomobject]@{ msg = 'oskActionApplied'; data = [pscustomobject]$d } }
Report-Problems 'dw280-done-held-does-nothing' @(Get-DoneHoldProblems -Label 'ok-hold-done' -Closed 0 -Open $true -Entries @((Done-Entry)) -FieldIsMarker $true) '' 0
Report-Problems 'dw280-done-held-closed-the-keyboard' @(Get-DoneHoldProblems -Label 'ok-hold-done' -Closed 1 -Open $false -Entries @() -FieldIsMarker $true) '^ok-hold-done: "Gotowe" held past the threshold closed the keyboard$' 1
Report-Problems 'dw280-done-held-asked-to-close' @(Get-DoneHoldProblems -Label 'ok-hold-done' -Closed 0 -Open $true -Entries @((Done-Entry @{ close = 'Done' })) -FieldIsMarker $true) 'closed, typed or deleted' 1
Report-Problems 'dw280-done-held-typed' @(Get-DoneHoldProblems -Label 'cursor-hold-done' -Closed 0 -Open $true -Entries @((Done-Entry @{ typed = $true })) -FieldIsMarker $false) 'closed, typed or deleted' 2
# The series of 4.7e (DW-280): the exit and the release outside the window are the product's (DW-339, `productGap`), the rest is the check's (`problems`).
$seriesCase = Get-SeriesExitFindings -AtExit 2 -AfterExit 3 -Later 3 -Dropped 3 -PageClicks 0
Report-Problems 'dw280-series-stops-at-the-exit' (@($seriesCase.problems) + @($seriesCase.productGap)) '' 0
$seriesCase = Get-SeriesExitFindings -AtExit 2 -AfterExit 5 -Later 5 -Dropped 5 -PageClicks 0
Report-Problems 'dw280-series-goes-on-after-the-exit' @($seriesCase.productGap) 'went on after the cursor left the window \(3 deletions' 1
Report-Problems 'dw280-series-goes-on-after-the-exit-is-no-check-problem' @($seriesCase.problems) '' 0
$seriesCase = Get-SeriesExitFindings -AtExit 2 -AfterExit 3 -Later 4 -Dropped 4 -PageClicks 0
Report-Problems 'dw280-series-goes-on-after-the-release' @($seriesCase.productGap) 'went on after the release outside the window' 1
Report-Problems 'dw280-series-goes-on-after-the-release-is-no-check-problem' @($seriesCase.problems) '' 0
$seriesCase = Get-SeriesExitFindings -AtExit 2 -AfterExit 2 -Later 2 -Dropped 3 -PageClicks 0
Report-Problems 'dw280-series-lost-more-than-logged' @($seriesCase.problems) 'lost 3 characters but 2 deletions' 1
$seriesCase = Get-SeriesExitFindings -AtExit 2 -AfterExit 2 -Later 2 -Dropped 2 -PageClicks 1
Report-Problems 'dw280-series-release-reached-the-page' @($seriesCase.problems) 'release outside the window reached the page' 1
$seriesCase = Get-SeriesExitFindings -AtExit 0 -AfterExit 0 -Later 0 -Dropped 0 -PageClicks 0
Report-Problems 'dw280-series-never-started' @($seriesCase.problems) 'series was not running' 1
# DW-339 (ticket 11.17, E2E attempt 1; fixed by ticket 13.14): the series that goes on after the exit and the release is the product's, named apart from the problems of the check in the record (both are problems of the run now).
# The run of attempt 1: 2 deletions at the exit, 7 after it, 14 after the release, 8 characters lost of a field of 8.
$gapFindings = Get-SeriesExitFindings -AtExit 2 -AfterExit 7 -Later 14 -Dropped 8 -PageClicks 0 -LengthBefore 8
Report-Problems 'dw339-series-gap-of-attempt-1-is-the-product-gap' @($gapFindings.productGap) 'went on after the cursor left the window' 2
Report-Problems 'dw339-series-gap-of-attempt-1-emptied-field-is-no-check-problem' @($gapFindings.problems) '' 0
# While the series runs on the log and the field are read a moment apart: the count of the lost characters is not judged then.
$gapFindings = Get-SeriesExitFindings -AtExit 2 -AfterExit 7 -Later 9 -Dropped 10 -PageClicks 0 -LengthBefore 20
Report-Problems 'dw339-series-gap-with-a-deletion-between-the-reads-is-no-check-problem' @($gapFindings.problems) '' 0
$gapFindings = Get-SeriesExitFindings -AtExit 2 -AfterExit 3 -Later 3 -Dropped 3 -PageClicks 0 -LengthBefore 20
Report-Problems 'dw339-series-that-stops-has-no-product-gap' @($gapFindings.productGap) '' 0
$gapFindings = Get-SeriesExitFindings -AtExit 2 -AfterExit 3 -Later 3 -Dropped 2 -PageClicks 0 -LengthBefore 20
Report-Problems 'dw339-series-an-unlogged-deletion-stays-a-check-problem' @($gapFindings.problems) 'lost 2 characters but 3 deletions' 1
$gapFindings = Get-SeriesExitFindings -AtExit 0 -AfterExit 0 -Later 0 -Dropped 0 -PageClicks 0 -LengthBefore 0
Report-Problems 'dw339-series-an-empty-field-before-is-not-emptied-by-the-series' @($gapFindings.problems) 'series was not running' 1
$gapFindings = Get-SeriesExitFindings -AtExit 2 -AfterExit 7 -Later 9 -Dropped 9 -PageClicks 1 -LengthBefore 20
Report-Problems 'dw339-series-a-page-click-stays-a-check-problem-beside-the-gap' @($gapFindings.problems) 'reached the page as a click' 1
# Independent review of 11.17: a cursor that did not leave the window (a clamped or reverted move) makes the series a plain hold: a problem of the check, never the
# known red of DW-339.
$gapFindings = Get-SeriesExitFindings -AtExit 2 -AfterExit 7 -Later 14 -Dropped 8 -PageClicks 0 -LengthBefore 8 -CursorLeft $false
Report-Problems 'review-series-cursor-that-stayed-in-is-a-check-problem' @($gapFindings.problems) 'the cursor did not leave the window' 1
Report-Problems 'review-series-cursor-that-stayed-in-files-no-product-gap' @($gapFindings.productGap) '' 0
$gapFindings = Get-SeriesExitFindings -AtExit 2 -AfterExit 7 -Later 14 -Dropped 8 -PageClicks 0 -LengthBefore 8 -CursorLeft $true
Report-Problems 'review-series-cursor-that-left-keeps-the-product-gap' @($gapFindings.productGap) 'went on after' 2
# Add-KnownRed and Add-SeriesExitFindings run in a child scope: they read `$knownRed`, `$StrictKnownRed` and `Problem` of the caller, and nothing here may leak into the
# cases after it. Note and Add-Jsonl are the module's own (a script may not define them); the records go to a file of the temp directory.
& {
    $script:currentStep = '4'
    $problems = New-Object System.Collections.Generic.List[string]
    $knownRed = New-Object System.Collections.Generic.List[string]
    $knownRedJsonl = Join-Path ([System.IO.Path]::GetTempPath()) ('check-run-entries-known-red-' + [guid]::NewGuid().ToString('N') + '.jsonl')
    Set-CheckContext -EvidenceJsonl $knownRedJsonl
    function Problem { param([string]$Message) $problems.Add(('[{0}] {1}' -f $script:currentStep, $Message)) }
    try {
    $StrictKnownRed = $false
    Add-KnownRed -Dw 'DW-0' -Message 'cursor-series-exit: the series went on'
    Report-Problems 'known-red-is-listed-not-a-problem' @($problems) '' 0
    Report -Variant 'steps' -Name 'known-red-is-listed-with-step-and-entry' -Got (($knownRed -join '|') + ' ' + (@(Get-Content -LiteralPath $knownRedJsonl | ForEach-Object { ($_ | ConvertFrom-Json).stage }) -join ',')) -Expect '[4] cursor-series-exit: the series went on (DW-0) known-red'
    $StrictKnownRed = $true
    Add-KnownRed -Dw 'DW-0' -Message 'cursor-series-exit: the series went on'
    Report-Problems 'known-red-strict-is-a-problem' @($problems) 'cursor-series-exit: the series went on \(DW-0, -StrictKnownRed\)' 1
    Report -Variant 'steps' -Name 'known-red-strict-is-not-listed-again' -Got ([string]$knownRed.Count) -Expect '1'
    # The routing (ticket 13.14, DW-339 fixed): a fault of the check and a gap of the product are both a Problem; nothing of the series is a known red now.
    $StrictKnownRed = $false
    $problems.Clear(); $knownRed.Clear()
    Add-SeriesExitFindings -Findings (Get-SeriesExitFindings -AtExit 2 -AfterExit 7 -Later 9 -Dropped 9 -PageClicks 1 -LengthBefore 20)
    Report -Variant 'steps' -Name 'dw339-routing-a-gap-is-a-problem-not-known-red' -Got ('problems={0} knownRed={1} click={2}' -f $problems.Count, $knownRed.Count, @($problems | Where-Object { $_ -match 'reached the page as a click' }).Count) -Expect 'problems=3 knownRed=0 click=1'
    $problems.Clear(); $knownRed.Clear()
    Add-SeriesExitFindings -Findings (Get-SeriesExitFindings -AtExit 2 -AfterExit 3 -Later 3 -Dropped 3 -PageClicks 0 -LengthBefore 20)
    Report -Variant 'steps' -Name 'dw339-routing-a-series-that-stops-files-nothing' -Got ('problems={0} knownRed={1}' -f $problems.Count, $knownRed.Count) -Expect 'problems=0 knownRed=0'
    }
    finally {
        # Independent review of 11.17: the context and the temp file are reset also when a case throws.
        Set-CheckContext -EvidenceJsonl ''
        Remove-Item -LiteralPath $knownRedJsonl -Force -ErrorAction SilentlyContinue
    }
}
# Independent review of 11.17: the switch that Add-KnownRed reads is the parameter of the check, by name, so -StrictKnownRed on the command line reaches it.
$strictParam = @($oskAst.ParamBlock.Parameters | Where-Object { $_.Name.VariablePath.UserPath -ceq 'StrictKnownRed' -and $_.StaticType -eq [switch] })
$knownRedFn = $oskAst.Find({ param($n) $n -is [System.Management.Automation.Language.FunctionDefinitionAst] -and $n.Name -ceq 'Add-KnownRed' }, $true)
$readsStrict = ($null -ne $knownRedFn) -and @($knownRedFn.FindAll({ param($n) $n -is [System.Management.Automation.Language.VariableExpressionAst] -and $n.VariablePath.UserPath -ceq 'StrictKnownRed' }, $true)).Count -gt 0
Report -Variant 'steps' -Name 'review-strict-known-red-is-the-switch-of-the-check' -Got ('param={0} read={1}' -f $strictParam.Count, $readsStrict) -Expect 'param=1 read=True'
Report-Problems 'dw280-short-hold-is-a-click' @(Get-ShortHoldProblems -Deletes 1 -Holds 0 -Dropped 1) '' 0
Report-Problems 'dw280-short-hold-took-the-long-step' @(Get-ShortHoldProblems -Deletes 2 -Holds 1 -Dropped 2) 'logged 1 hold entries' 3
Report-Problems 'dw280-short-hold-deleted-nothing' @(Get-ShortHoldProblems -Deletes 0 -Holds 0 -Dropped 0) 'logged 0 deletions, expected exactly 1' 2

# Ticket 13.13 (DW-299): `bare-ring-kept` of step 1b and `search-field-given` of step 5b, each with a green and a red case.
$ringBefore = [pscustomobject]@{ ringCount = 1; onCard = $true }
$ringKept = [pscustomobject]@{ ringCount = 1; sameHref = $true; sameRow = $true; maxShift = 0.5 }
Report-Problems 'dw299-bare-ring-kept-passes' @(Get-BareRingProblems -Before $ringBefore -After $ringKept) '' 0
Report-Problems 'dw299-bare-ring-kept-within-2-px' @(Get-BareRingProblems -Before $ringBefore -After ([pscustomobject]@{ ringCount = 1; sameHref = $true; sameRow = $true; maxShift = 2 })) '' 0
Report-Problems 'dw299-bare-ring-gone-after-the-close' @(Get-BareRingProblems -Before $ringBefore -After ([pscustomobject]@{ ringCount = 0; sameHref = $false; sameRow = $false; maxShift = $null })) '0 rings after the keyboard without a field closed' 4
Report-Problems 'dw299-bare-ring-on-another-card' @(Get-BareRingProblems -Before $ringBefore -After ([pscustomobject]@{ ringCount = 1; sameHref = $false; sameRow = $true; maxShift = 0 })) 'not on the card of the same href' 1
Report-Problems 'dw299-bare-ring-in-another-row' @(Get-BareRingProblems -Before $ringBefore -After ([pscustomobject]@{ ringCount = 1; sameHref = $true; sameRow = $false; maxShift = 0 })) 'not in the row of the same index' 1
Report-Problems 'dw299-bare-ring-card-moved-3-px' @(Get-BareRingProblems -Before $ringBefore -After ([pscustomobject]@{ ringCount = 1; sameHref = $true; sameRow = $true; maxShift = 3 })) 'moved 3 px' 1
Report-Problems 'dw299-bare-ring-not-set-up-before-f2' @(Get-BareRingProblems -Before ([pscustomobject]@{ ringCount = 0; onCard = $false }) -After $ringKept) 'the ring was not set up, so the close was not measured' 1
Report-Problems 'dw299-field-given-passes' @(Get-SearchFieldGivenProblems -Gained $true -SameShow $true -ClosedBetween $false -ActiveIsField $true -CaretAtEnd $true) '' 0
Report-Problems 'dw299-field-given-no-field-gained' @(Get-SearchFieldGivenProblems -Gained $false -SameShow $false -ClosedBetween $false -ActiveIsField $false -CaretAtEnd $false) 'no oskFieldGained within 3 s' 1
Report-Problems 'dw299-field-given-another-show' @(Get-SearchFieldGivenProblems -Gained $true -SameShow $false -ClosedBetween $false -ActiveIsField $true -CaretAtEnd $true) 'another show' 1
Report-Problems 'dw299-field-given-closed-between' @(Get-SearchFieldGivenProblems -Gained $true -SameShow $true -ClosedBetween $true -ActiveIsField $true -CaretAtEnd $true) 'oskClosed came between' 1
Report-Problems 'dw299-field-given-not-active' @(Get-SearchFieldGivenProblems -Gained $true -SameShow $true -ClosedBetween $false -ActiveIsField $false -CaretAtEnd $true) 'not document.activeElement' 1
Report-Problems 'dw299-field-given-caret-not-at-the-end' @(Get-SearchFieldGivenProblems -Gained $true -SameShow $true -ClosedBetween $false -ActiveIsField $true -CaretAtEnd $false) 'caret of the search field is not at the end' 1

# DW-291, DW-293 (module): `foregroundChanged owner=shell` in the scan, the budget of the wait after a Back, and the `foregroundSettleMs` it takes from a config.
$sFgShell = '{"msg":"foregroundChanged","data":{"owner":"shell","appId":null}}'
$sFgApp = '{"msg":"foregroundChanged","data":{"owner":"app","appId":"netflix"}}'
$sCloseTs = '{"ts":"2026-11-15T12:00:00.000Z","msg":"oskClosed","data":{"reason":"back","showId":2}}'
$sFgShellAt = { param([string]$Time) '{"ts":"2026-11-15T' + $Time + 'Z","msg":"foregroundChanged","data":{"owner":"shell","appId":null}}' }
foreach ($c in @(
        @{ name = 'dw291-shell-foreground-in-the-scan-is-counted'; lines = @($sOpen2, $sFgShell, $sBack2); window = 1500; expect = 'found=True shell=0 left=0 shellForeground=1' },
        @{ name = 'dw291-app-foreground-is-not-counted'; lines = @($sOpen2, $sFgApp, $sBack2); window = 1500; expect = 'found=True shell=0 left=0 shellForeground=0' },
        @{ name = 'dw291-shell-foreground-of-an-earlier-show-is-not-counted'; lines = @($sOpen1, $sFgShell, $sHome1, $sOpen2, $sBack2); window = 1500; expect = 'found=True shell=0 left=0 shellForeground=0' },
        @{ name = 'dw291-shell-foreground-after-the-close-in-the-window'; lines = @($sOpen2, $sCloseTs, (& $sFgShellAt '12:00:01.400')); window = 1500; expect = 'found=True shell=0 left=0 shellForeground=1' },
        @{ name = 'dw291-shell-foreground-past-the-window-is-not-counted'; lines = @($sOpen2, $sCloseTs, (& $sFgShellAt '12:00:02.900')); window = 1500; expect = 'found=True shell=0 left=0 shellForeground=0' },
        @{ name = 'dw293-a-longer-budget-sees-the-late-shell-foreground'; lines = @($sOpen2, $sCloseTs, (& $sFgShellAt '12:00:02.900')); window = 3200; expect = 'found=True shell=0 left=0 shellForeground=1' })) {
    try {
        $shell = Get-ShellAfterOskClose -Entries @(Leak-Entries $c.lines) -ShowId '2' -AppId 'netflix' -WindowMs $c.window
        $got = 'found={0} shell={1} left={2} shellForeground={3}' -f $shell.found, $shell.showShell, $shell.leftForeground, $shell.shellForeground
    }
    catch { $got = 'THROW: ' + $_.Exception.Message }
    Report -Variant 'osk' -Name $c.name -Got $got -Expect $c.expect
}
foreach ($c in @(
        @{ name = 'dw293-budget-the-default-settle'; settle = 300; expect = '1500' },
        @{ name = 'dw293-budget-the-largest-settle'; settle = 2000; expect = '3200' },
        @{ name = 'dw293-budget-the-smallest-settle'; settle = 100; expect = '1300' },
        @{ name = 'dw293-budget-no-settle-is-the-default'; settle = -1; expect = '1500' },
        @{ name = 'dw293-budget-a-settle-below-the-range-is-the-default'; settle = 50; expect = '1500' },
        @{ name = 'dw293-budget-a-settle-above-the-range-is-the-default'; settle = 5000; expect = '1500' })) {
    try { $got = [string](Get-ShellAfterBackBudgetMs -ForegroundSettleMs $c.settle) }
    catch { $got = 'THROW: ' + $_.Exception.Message }
    Report -Variant 'osk' -Name $c.name -Got $got -Expect $c.expect
}
# The two product constants of the budget (the page's deadline and the reconcile pass) are read from the sources: a change there fails here.
$backPolicy = Get-Content -Raw -LiteralPath (Join-Path $repoRoot 'src\MediaStation.Core\Orchestrator\BackPolicy.cs')
$windowPort = Get-Content -Raw -LiteralPath (Join-Path $repoRoot 'src\MediaStation.App\Platform\Window\Win32WindowManagerPort.cs')
$pageAnswer = [regex]::Match($backPolicy, 'PageAnswerTimeout\s*=\s*TimeSpan\.FromMilliseconds\((\d+)\)').Groups[1].Value
$reconcile = [regex]::Match($windowPort, 'ReconcileIntervalMs\s*=\s*(\d+)').Groups[1].Value
Report -Variant 'osk' -Name 'dw293-budget-constants-match-the-product' -Got ("pageAnswer=$pageAnswer reconcile=$reconcile") -Expect 'pageAnswer=500 reconcile=500'
$settleDir = Join-Path ([IO.Path]::GetTempPath()) ('check-run-entries-settle-' + [guid]::NewGuid().ToString('N'))
New-Item -ItemType Directory -Path $settleDir | Out-Null
try {
    $noFile = Read-ForegroundSettleMs -ConfigDir $settleDir
    [IO.File]::WriteAllText((Join-Path $settleDir 'settings.json'), '{"foregroundSettleMs": 700, "other": 1}', (New-Object Text.UTF8Encoding $false))
    $withValue = Read-ForegroundSettleMs -ConfigDir $settleDir
    [IO.File]::WriteAllText((Join-Path $settleDir 'settings.json'), '{"other": 1}', (New-Object Text.UTF8Encoding $false))
    $withoutProperty = Read-ForegroundSettleMs -ConfigDir $settleDir
    [IO.File]::WriteAllText((Join-Path $settleDir 'settings.json'), '{"foregroundSettleMs": ', (New-Object Text.UTF8Encoding $false))
    $broken = Read-ForegroundSettleMs -ConfigDir $settleDir
    Report -Variant 'osk' -Name 'dw293-settle-read-from-the-config' -Got ("file=$withValue budget=" + (Get-ShellAfterBackBudgetMs -ForegroundSettleMs $withValue)) -Expect 'file=700 budget=1900'
    Report -Variant 'osk' -Name 'dw293-settle-missing-file-property-or-json' -Got ("none=$noFile property=$withoutProperty broken=$broken") -Expect 'none=-1 property=-1 broken=-1'
}
finally { Remove-Item -LiteralPath $settleDir -Recurse -Force -ErrorAction SilentlyContinue }

# Ticket 3.18 (AD-22): the STEP lines of tools/check-osk-netflix.ps1, which has three scenarios (-Target web, -Target foreground, and -Target foreground -ForegroundApp moonlight)
# and one `$Steps` of 38 steps. Get-OskStepResults and Write-OskSteps come out of the AST of the check, with its top-level `$Steps` (the text of the assignment runs here).
# The expected lists come from the arrays of this test, not from the check: a step that the check forgets or renames fails the case "the scenarios split $Steps".
# Every case runs Write-OskSteps on fake facts and compares the STEP lines (all 38, in the order of `$Steps`) and the result of Get-StepLineProblems.
# The wiring that fake facts cannot reach (what the real run puts into the facts) is read from the AST of the three files in the cases `wiring:`; DW-431 stays open.
$webSteps = @('setup', '1', '1b', '2', '3', '4', '4b', '4c', '5', '5b', '6', '6b', '6c', '6d', '7', 'cleanup', 'end')
$fgSteps = @('F-setup', 'F1', 'F2', 'F3', 'F3v', 'F3p', 'F4', 'F5', 'F6', 'F-end')
$mlSteps = @('M-setup', 'M1', 'M2a', 'M2', 'M3', 'M4', 'M5', 'M6', 'M7', 'M-cleanup', 'M-end')
$oskStepsReady = $true
foreach ($name in 'Get-OskStepResults', 'Write-OskSteps') {
    $found = @($oskAst.FindAll({ param($n) $n -is [System.Management.Automation.Language.FunctionDefinitionAst] -and $n.Name -ceq $name }, $true))
    if ($found.Count -ne 1) { Report -Variant 'osk-steps' -Name "step-function $name" -Got "$($found.Count) definitions" -Expect '1 definitions'; $oskStepsReady = $false; continue }
    . ([ScriptBlock]::Create($found[0].Extent.Text))
}
$stepsAssignment = @($oskAst.EndBlock.Statements | Where-Object { $_ -is [System.Management.Automation.Language.AssignmentStatementAst] -and $_.Left.Extent.Text -ceq '$Steps' })
if ($stepsAssignment.Count -eq 1) { . ([ScriptBlock]::Create($stepsAssignment[0].Extent.Text)) }
else { Report -Variant 'osk-steps' -Name 'step-function $Steps' -Got "$($stepsAssignment.Count) assignments" -Expect '1 assignments'; $oskStepsReady = $false }

function Get-OskStepLines([hashtable]$Facts) {
    # The lines that Write-OskSteps prints (Write-Host goes to the information stream) for the facts, with a fresh ledger of the check.
    $ledger = New-Object 'System.Collections.Generic.HashSet[string]' ([System.StringComparer]::Ordinal)
    return @(& { Write-OskSteps -Facts $Facts -Ledger $ledger } 6>&1 | ForEach-Object { [string]$_ })
}

function Get-OskExpectedLines([string]$Scenario, [hashtable]$Expect) {
    # Every step of the scenario is PASS unless $Expect says otherwise (step -> `RESULT` or `RESULT reason`); every step of the other scenarios is NOT-APPLICABLE not-selected (ticket 6.22).
    $own = switch ($Scenario) { 'foreground' { $fgSteps } 'moonlight' { $mlSteps } default { $webSteps } }
    $lines = New-Object System.Collections.Generic.List[string]
    foreach ($step in ($webSteps + $fgSteps + $mlSteps)) {
        $what = if ($own -ccontains $step) { if ($Expect.ContainsKey($step)) { [string]$Expect[$step] } else { 'PASS' } } else { 'NOT-APPLICABLE not-selected' }
        $lines.Add("STEP $step $what")
    }
    return $lines.ToArray()
}

function Test-OskStepCase([string]$Name, [hashtable]$Facts, [hashtable]$Expect = @{}) {
    if (-not $oskStepsReady) { Report -Variant 'osk-steps' -Name $Name -Got 'the functions of the check were not found' -Expect 'the STEP lines'; return }
    $want = Get-OskExpectedLines -Scenario $Facts.Scenario -Expect $Expect
    try {
        $got = Get-OskStepLines -Facts $Facts
        $lineProblems = @(Get-StepLineProblems -Lines $got -Steps $Steps)
        $gotText = ($got -join '; ') + ' | line problems: ' + $lineProblems.Count + $(if ($lineProblems.Count -gt 0) { ' (' + ($lineProblems -join ' / ') + ')' } else { '' })
    }
    catch { $gotText = 'THROW: ' + $_.Exception.Message }
    Report -Variant 'osk-steps' -Name $Name -Got $gotText -Expect (($want -join '; ') + ' | line problems: 0')
}

$webEntered = @('1', '1b', '2', '3', '4', '4b', '4c', '5', '5b', '6', '6b', '6c', '6d', '7')
$fgEntered = @('F1', 'F2', 'F3', 'F3v', 'F3p', 'F4', 'F5', 'F6', 'end')
$mlEntered = @('M1', 'M2a', 'M2', 'M3', 'M4', 'M5', 'M6', 'M7', 'end')
$webAll = @{}; foreach ($k in $webEntered) { $webAll[$k] = $true }
$limitText = 'the Netflix limit screen is showing: too many screens in use'
$noSessionText = 'no Netflix session in profiles\netflix: the copy shows the login page'

# The split: the three arrays of this test make the `$Steps` of the check, in this order.
if ($oskStepsReady) { Report -Variant 'osk-steps' -Name 'the scenarios split $Steps' -Got ($Steps -join ',') -Expect (($webSteps + $fgSteps + $mlSteps) -join ',') }

# Scenario web.
$w = @{ Scenario = 'web'; Entered = $webEntered }
Test-OskStepCase 'web: a full run' $w
Test-OskStepCase 'web: the parts that did not run' ($w + @{ PartNotApplicable = @('5b', '6b', '6c', '6d', '7') }) @{ '5b' = 'FAIL'; '6b' = 'FAIL'; '6c' = 'FAIL'; '6d' = 'FAIL'; '7' = 'FAIL' }
Test-OskStepCase 'web: a part that the foreground lock stopped' ($w + @{ PartNotApplicable = @('6c', '6c:foreground-refused') }) @{ '6c' = 'COULD-NOT-RUN foreground-refused' }
Test-OskStepCase 'web: a lock entry of another step does not reach a part' ($w + @{ PartNotApplicable = @('5b', '6c:foreground-refused') }) @{ '5b' = 'FAIL' }
Test-OskStepCase 'web: a problem in step 4' ($w + @{ Problems = @('[4] cursor: x') }) @{ '4' = 'FAIL' }
Test-OskStepCase 'web: a problem wins over a part that did not run' ($w + @{ PartNotApplicable = @('6c'); Problems = @('[6c] x') }) @{ '6c' = 'FAIL' }
$abortedIn3 = @{ '3' = 'FAIL' }; foreach ($k in '4', '4b', '4c', '5', '5b', '6', '6b', '6c', '6d', '7') { $abortedIn3[$k] = 'FAIL' }
Test-OskStepCase 'web: run aborted in step 3' @{ Scenario = 'web'; Entered = @('1', '1b', '2', '3'); Problems = @('[3] run aborted: x'); StoppedIn = '3' } $abortedIn3
$abortedInSetup = @{ 'setup' = 'FAIL' }; foreach ($k in $webEntered) { $abortedInSetup[$k] = 'FAIL' }
Test-OskStepCase 'web: run aborted in setup' @{ Scenario = 'web'; Entered = @(); Problems = @('[setup] run aborted: x'); StoppedIn = 'setup' } $abortedInSetup
$limitIn1 = @{}; foreach ($k in $webEntered) { $limitIn1[$k] = 'COULD-NOT-RUN limit' }
Test-OskStepCase 'web: the limit screen in step 1' @{ Scenario = 'web'; Entered = @('1'); StoppedIn = '1'; NotApplicable = $limitText } $limitIn1
$noSessionIn1 = @{}; foreach ($k in $webEntered) { $noSessionIn1[$k] = 'COULD-NOT-RUN no-session' }
Test-OskStepCase 'web: no session in step 1' @{ Scenario = 'web'; Entered = @('1'); StoppedIn = '1'; NotApplicable = $noSessionText } $noSessionIn1
Test-OskStepCase 'web: another not applicable stop' @{ Scenario = 'web'; Entered = @('1', '1b', '2', '3', '4', '4b', '4c', '5', '5b', '6', '6b'); StoppedIn = '6b'; NotApplicable = 'no results of /search within 20 s on x' } @{ '6b' = 'FAIL'; '6c' = 'FAIL'; '6d' = 'FAIL'; '7' = 'FAIL' }
$noPageHello = @{ 'setup' = 'FAIL' }; foreach ($k in $webEntered) { $noPageHello[$k] = 'FAIL' }
Test-OskStepCase 'web: no pageHello in setup' @{ Scenario = 'web'; Entered = @(); StoppedIn = 'setup'; NotApplicable = 'no pageHello within 45s: the page state is unreadable' } $noPageHello
Test-OskStepCase 'web: a cleanup problem' ($w + @{ Problems = @('[cleanup] x') }) @{ 'cleanup' = 'FAIL' }
Test-OskStepCase 'web: an end problem' ($w + @{ Problems = @('[end] the typed marker is in the app log') }) @{ 'end' = 'FAIL' }
$allFail = @{}; foreach ($k in $webSteps) { $allFail[$k] = 'FAIL' }
Test-OskStepCase 'web: a problem outside every step' ($w + @{ Problems = @('x') }) $allFail
Test-OskStepCase 'web: a problem of a foreground step' ($w + @{ Problems = @('[F3] x') }) $allFail
foreach ($pair in @(@('lock', 'lock'), @('busy', 'busy'), @('no profile', 'no-profile'), @('no reason', ''))) {
    $cnr = @{}; foreach ($k in $webSteps) { $cnr[$k] = $(if ($pair[1].Length -gt 0) { 'COULD-NOT-RUN ' + $pair[1] } else { 'FAIL' }) }
    Test-OskStepCase ('web: ' + $pair[0]) @{ Scenario = 'web'; CouldNotRun = $true; Reason = $pair[1] } $cnr
}

# Scenario foreground (Notepad).
$f = @{ Scenario = 'foreground'; Entered = $fgEntered }
Test-OskStepCase 'foreground: a full run' $f
Test-OskStepCase 'foreground: the parts that did not run' ($f + @{ PartNotApplicable = @('F4', 'F5') }) @{ 'F4' = 'FAIL'; 'F5' = 'FAIL' }
Test-OskStepCase 'foreground: parts that the foreground lock stopped' ($f + @{ PartNotApplicable = @('F4', 'F4:foreground-refused', 'F5', 'F5:foreground-refused') }) @{ 'F4' = 'COULD-NOT-RUN foreground-refused'; 'F5' = 'COULD-NOT-RUN foreground-refused' }
$fgAborted = @{ 'F3' = 'FAIL' }; foreach ($k in 'F3v', 'F3p', 'F4', 'F5', 'F6', 'F-end') { $fgAborted[$k] = 'FAIL' }
Test-OskStepCase 'foreground: run aborted in F3' @{ Scenario = 'foreground'; Entered = @('F1', 'F2', 'F3'); Problems = @('[F3] run aborted: x'); StoppedIn = 'F3' } $fgAborted
$fgNoForeground = @{}; foreach ($k in 'F1', 'F2', 'F3', 'F3v', 'F3p', 'F4', 'F5', 'F6', 'F-end') { $fgNoForeground[$k] = 'COULD-NOT-RUN foreground-refused' }
Test-OskStepCase 'foreground: no foreground in F1' @{ Scenario = 'foreground'; Entered = @('F1'); StoppedIn = 'F1'; NotApplicable = 'F1: the system did not put the Notepad window in the foreground (foreground lock)' } $fgNoForeground
$fgNoLockLines = @(Get-OskStepLines -Facts @{ Scenario = 'foreground'; Entered = @('F1'); StoppedIn = 'F1'; NotApplicable = 'F1: the system did not put the Notepad window in the foreground (foreground lock)' })
if ($oskStepsReady) { Report -Variant 'osk-steps' -Name 'foreground: a line with (foreground lock) has no lock reason' -Got ('lines with lock: ' + @($fgNoLockLines | Where-Object { $_ -cmatch ' lock$' }).Count + ', with foreground-refused: ' + @($fgNoLockLines | Where-Object { $_ -cmatch ' COULD-NOT-RUN foreground-refused$' }).Count) -Expect 'lines with lock: 0, with foreground-refused: 9' }
Test-OskStepCase 'foreground: an end problem' ($f + @{ Problems = @('[end] x') }) @{ 'F-end' = 'FAIL' }
$fgSetup = @{ 'F-setup' = 'FAIL' }; foreach ($k in $fgSteps) { if ($k -cne 'F-setup') { $fgSetup[$k] = 'FAIL' } }
Test-OskStepCase 'foreground: run aborted in setup' @{ Scenario = 'foreground'; Entered = @(); Problems = @('[setup] run aborted: x'); StoppedIn = 'setup' } $fgSetup
$fgLock = @{}; foreach ($k in $fgSteps) { $fgLock[$k] = 'COULD-NOT-RUN lock' }
Test-OskStepCase 'foreground: lock' @{ Scenario = 'foreground'; CouldNotRun = $true; Reason = 'lock' } $fgLock

# Scenario moonlight.
$m = @{ Scenario = 'moonlight'; Entered = $mlEntered }
Test-OskStepCase 'moonlight: a full run' $m
Test-OskStepCase 'moonlight: a part that did not run' ($m + @{ PartNotApplicable = @('M3') }) @{ 'M3' = 'FAIL' }
$mlNoField = @{}; foreach ($k in 'M2', 'M3', 'M4', 'M5', 'M6', 'M7', 'M-end') { $mlNoField[$k] = 'FAIL' }
Test-OskStepCase 'moonlight: no field in M2' @{ Scenario = 'moonlight'; Entered = @('M1', 'M2a', 'M2'); StoppedIn = 'M2'; NotApplicable = 'M2: Ctrl+N opened no empty field in the Add computer dialog' } $mlNoField
Test-OskStepCase 'moonlight: a cleanup problem' ($m + @{ Problems = @('[cleanup] the host list of the client changed (host list changed); it is put back from the copy') }) @{ 'M-cleanup' = 'FAIL' }
Test-OskStepCase 'moonlight: an end problem' ($m + @{ Problems = @('[end] x') }) @{ 'M-end' = 'FAIL' }
$mlBusy = @{}; foreach ($k in $mlSteps) { $mlBusy[$k] = 'COULD-NOT-RUN busy' }
Test-OskStepCase 'moonlight: busy' @{ Scenario = 'moonlight'; CouldNotRun = $true; Reason = 'busy' } $mlBusy

# The wiring, from the AST of the three files: what the real run puts into the facts and where it prints the lines.
$oskParsed = @(
    @{ file = 'web'; ast = $oskAst },
    @{ file = 'foreground'; ast = [System.Management.Automation.Language.Parser]::ParseFile((Join-Path $PSScriptRoot 'check-osk-netflix\foreground.ps1'), [ref]$null, [ref]$null) },
    @{ file = 'moonlight'; ast = [System.Management.Automation.Language.Parser]::ParseFile((Join-Path $PSScriptRoot 'check-osk-netflix\moonlight-ui.ps1'), [ref]$null, [ref]$null) }
)

function Find-OskStatementSlot([System.Management.Automation.Language.Ast]$Node) {
    # The statement that holds the node directly in a block, with all the statements of that block and its place in them.
    $statement = $Node
    while ($null -ne $statement.Parent) {
        $parent = $statement.Parent
        if ($parent -is [System.Management.Automation.Language.StatementBlockAst] -or $parent -is [System.Management.Automation.Language.NamedBlockAst]) {
            $list = @($parent.Statements)
            for ($k = 0; $k -lt $list.Count; $k++) { if ([object]::ReferenceEquals($list[$k], $statement)) { return [pscustomobject]@{ list = $list; index = $k } } }
            return $null
        }
        $statement = $parent
    }
    return $null
}

function Get-OskEnclosingFunction([System.Management.Automation.Language.Ast]$Node) {
    $up = $Node.Parent
    while ($null -ne $up -and $up -isnot [System.Management.Automation.Language.FunctionDefinitionAst]) { $up = $up.Parent }
    if ($null -eq $up) { return 'script' }
    return $up.Name
}

# Every `$stepsNotApplicable.Add(...)` is followed, in its own block, by the line that records its step.
$sites = 0; $recorded = 0; $perFile = @()
foreach ($p in $oskParsed) {
    $calls = @($p.ast.FindAll({ param($n) $n -is [System.Management.Automation.Language.InvokeMemberExpressionAst] -and $n.Member.Extent.Text -ceq 'Add' -and $n.Expression.Extent.Text -ceq '$stepsNotApplicable' }, $true))
    $perFile += "$($p.file)=$($calls.Count)"
    foreach ($call in $calls) {
        $sites++
        $slot = Find-OskStatementSlot $call
        if ($null -ne $slot -and ($slot.index + 1) -lt $slot.list.Count -and $slot.list[$slot.index + 1].Extent.Text -ceq '[void]$stepsPartNotApplicable.Add($script:currentStep)') { $recorded++ }
    }
}
Report -Variant 'osk-steps' -Name 'wiring: every part not applicable is recorded' -Got ('sites={0} ({1}) recorded={2}' -f $sites, ($perFile -join ' '), $recorded) -Expect 'sites=11 (web=6 foreground=4 moonlight=1) recorded=11'

# A part that the text "(foreground lock)" stopped is COULD-NOT-RUN foreground-refused, not NOT-APPLICABLE busy and not lock (ticket 6.23, AD-22): its site adds the marker <step>:foreground-refused right after the line that records the step.
$lockSites = 0; $lockMarked = 0
foreach ($p in $oskParsed) {
    $lockCalls = @($p.ast.FindAll({ param($n) $n -is [System.Management.Automation.Language.InvokeMemberExpressionAst] -and $n.Member.Extent.Text -ceq 'Add' -and $n.Expression.Extent.Text -ceq '$stepsNotApplicable' }, $true))
    foreach ($call in $lockCalls) {
        $slot = Find-OskStatementSlot $call
        # The text sits in the call itself (6c) or in a statement before it in the same block (F4, F5: $reason = '...').
        $textNear = $call.Extent.Text.Contains('(foreground lock)') -or ($null -ne $slot -and @($slot.list[0..($slot.index - 1)] | Where-Object { $_.Extent.Text.Contains('(foreground lock)') }).Count -gt 0)
        if (-not $textNear) { continue }
        $lockSites++
        if ($null -ne $slot -and ($slot.index + 2) -lt $slot.list.Count -and $slot.list[$slot.index + 2].Extent.Text -ceq '[void]$stepsPartNotApplicable.Add($script:currentStep + '':foreground-refused'')') { $lockMarked++ }
    }
}
Report -Variant 'osk-steps' -Name 'wiring: every part that the foreground lock stopped has the foreground-refused marker' -Got ('sites={0} marked={1}' -f $lockSites, $lockMarked) -Expect 'sites=3 marked=3'

# Each scenario prints its STEP lines once, after its `try` and before its `Write-Host ''`, with the facts of the run (the same keys and expressions in the three), and the first statement of its `catch` keeps the step it stopped in.
$places = New-Object System.Collections.Generic.List[string]; $afterTry = 0; $catchFirst = 0; $factsOk = 0
$wantFacts = 'Scenario=$OskScenario; Problems=$problems.ToArray(); Entered=@($stepRecord.Begun); StoppedIn=$script:stoppedIn; NotApplicable=$script:notApplicable; PartNotApplicable=@($stepsPartNotApplicable)'
foreach ($p in $oskParsed) {
    foreach ($call in @($p.ast.FindAll({ param($n) $n -is [System.Management.Automation.Language.CommandAst] -and $n.GetCommandName() -ceq 'Write-OskSteps' }, $true))) {
        $place = Get-OskEnclosingFunction $call
        $places.Add($place)
        if ($place -ceq 'Stop-CouldNotRun') { continue }
        # The facts of the call: each key with the expression that the run keeps for it.
        $factPairs = @()
        $callElements = @($call.CommandElements)
        for ($e = 0; $e -lt $callElements.Count - 1; $e++) {
            if ($callElements[$e] -is [System.Management.Automation.Language.CommandParameterAst] -and $callElements[$e].ParameterName -ceq 'Facts' -and $callElements[$e + 1] -is [System.Management.Automation.Language.HashtableAst]) {
                $factPairs = @($callElements[$e + 1].KeyValuePairs | ForEach-Object { $_.Item1.Extent.Text + '=' + $_.Item2.Extent.Text })
            }
        }
        if (($factPairs -join '; ') -ceq $wantFacts) { $factsOk++ }
        $slot = Find-OskStatementSlot $call
        $try = $null
        if ($null -ne $slot) { for ($k = $slot.index - 1; $k -ge 0; $k--) { if ($slot.list[$k] -is [System.Management.Automation.Language.TryStatementAst]) { $try = $slot.list[$k]; break } } }
        if ($null -ne $try -and ($slot.index + 1) -lt $slot.list.Count -and $slot.list[$slot.index + 1].Extent.Text -ceq "Write-Host ''") { $afterTry++ }
        if ($null -ne $try -and $try.CatchClauses.Count -ge 1 -and $try.CatchClauses[0].Body.Statements.Count -ge 1 -and $try.CatchClauses[0].Body.Statements[0].Extent.Text -ceq '$script:stoppedIn = $script:currentStep') { $catchFirst++ }
    }
}
$sortedPlaces = [string[]]$places.ToArray(); [Array]::Sort($sortedPlaces, [System.StringComparer]::Ordinal)
Report -Variant 'osk-steps' -Name 'wiring: each scenario writes its steps once' -Got ('calls={0} places={1} after-try-before-host={2} catch-first={3} facts={4}' -f $places.Count, ($sortedPlaces -join ','), $afterTry, $catchFirst, $factsOk) -Expect 'calls=4 places=Invoke-ForegroundScenario,Invoke-MoonlightUiScenario,Stop-CouldNotRun,script after-try-before-host=3 catch-first=3 facts=3'

# The 28 calls of Stop-CouldNotRun: the reason of the STEP lines is `lock` (inside `if ($lockReason)`), `no-profile`, `busy`, `no-build` (ticket 6.23), `no-hardware:moonlight-client` (ticket 6.23), or none; the function prints the lines first and ends with `exit 2`.
$calls28 = 0; $lock = 0; $lockInIf = 0; $noProfile = 0; $busy = 0; $noBuild = 0; $noClient = 0; $none = 0; $bodyFirst = $false; $bodyLast = $false
foreach ($p in $oskParsed) {
    foreach ($call in @($p.ast.FindAll({ param($n) $n -is [System.Management.Automation.Language.CommandAst] -and $n.GetCommandName() -ceq 'Stop-CouldNotRun' }, $true))) {
        $calls28++
        $reason = ''
        $elements = @($call.CommandElements)
        for ($k = 0; $k -lt $elements.Count - 1; $k++) { if ($elements[$k] -is [System.Management.Automation.Language.CommandParameterAst] -and $elements[$k].ParameterName -ceq 'StepReason') { $reason = [string]$elements[$k + 1].Value } }
        switch ($reason) {
            'lock' {
                $lock++
                $up = $call.Parent
                while ($null -ne $up -and $up -isnot [System.Management.Automation.Language.IfStatementAst]) { $up = $up.Parent }
                if ($null -ne $up -and $up.Clauses[0].Item1.Extent.Text -ceq '$lockReason') { $lockInIf++ }
            }
            'no-profile' { $noProfile++ }
            'busy' { $busy++ }
            'no-build' { $noBuild++ }
            'no-hardware:moonlight-client' { $noClient++ }
            '' { $none++ }
        }
    }
}
$stopFn = @($oskAst.FindAll({ param($n) $n -is [System.Management.Automation.Language.FunctionDefinitionAst] -and $n.Name -ceq 'Stop-CouldNotRun' }, $true))
if ($stopFn.Count -eq 1) {
    $stopStatements = @($stopFn[0].Body.EndBlock.Statements)
    if ($stopStatements.Count -gt 0) {
        $bodyFirst = $stopStatements[0].Extent.Text.StartsWith('Write-OskSteps ', [StringComparison]::Ordinal)
        $bodyLast = $stopStatements[$stopStatements.Count - 1].Extent.Text -ceq 'exit 2'
    }
}
Report -Variant 'osk-steps' -Name 'wiring: the step reasons of Stop-CouldNotRun' -Got ('calls={0} lock={1} lock-in-if={2} no-profile={3} busy={4} no-build={5} moonlight-client={6} none={7} prints-first={8} exits-last={9}' -f $calls28, $lock, $lockInIf, $noProfile, $busy, $noBuild, $noClient, $none, $bodyFirst, $bodyLast) -Expect 'calls=28 lock=3 lock-in-if=3 no-profile=1 busy=7 no-build=3 moonlight-client=1 none=13 prints-first=True exits-last=True'

# Ticket 10.10 (E2E attempt 1): the entry of tools/check-osk-netflix.ps1 has to run, not only parse. A parameter named like a variable of the script ($App against
# $app, PowerShell names ignore case) passes the AST parse and every case above, and stops the real run at its first assignment. With a MediaStation.exe path that does
# not exist, the entry of each scenario runs its setup and leaves at its first preflight check, "MediaStation.exe not found" (exit 2), before it waits for a lock, looks at a process,
# starts anything or writes anything (web: before the Edge preflight; foreground.ps1 and moonlight-ui.ps1: the first line of their preflight). Any other exit or text
# (a ValidateSetFailure, a parse error, a thrown assignment) is the class of error this guards against. The `-Target web -ForegroundApp moonlight` case ends at the
# gate of the script itself, which has to come before Wait-ForegroundLock and every action on the machine. A child that outlives 120 s is killed and reported, so a gate moved behind Wait-ForegroundLock
# (it waits up to 240 minutes) fails this merge check instead of hanging it. Run in Windows PowerShell 5.1 and in pwsh.
# Ticket 3.18 (AD-22): the run also prints the STEP lines of its scenario before that VERDICT line (the steps of the scenario are COULD-NOT-RUN no-build, because the run stops for the missing build, ticket 6.23; the others NOT-APPLICABLE not-selected, ticket 6.22),
# so each case compares the first line that is not a STEP line, the STEP lines (`<id>:<result>[:<reason>]`, in the order of the output) and whether every STEP line comes before
# that first line. The two early exits of the script print one STEP line for each step too (DW-440, backlog-51): the -ForegroundApp gate prints every step
# NOT-APPLICABLE not-selected, and a missing file of check-netflix-dpad prints every step FAIL. With -MissingFile the child is a copy of the script, its module and
# that folder in a temp folder, without that one file. With -NoRunner the child has no -Manual and no MS_FOREGROUND_LOCK_OWNER, so it stops at the refusal
# not-under-runner (AD-21), which stands before the -ForegroundApp gate.
function Invoke-EntryWithMissingExe([string]$Shell, [string[]]$EntryArgs, [string]$MissingFile = '', [bool]$NoRunner = $false) {
    $missing = Join-Path ([IO.Path]::GetTempPath()) ('check-run-entries-no-such-app-' + [guid]::NewGuid().ToString('N') + '\MediaStation.exe')
    $outFile = Join-Path ([IO.Path]::GetTempPath()) ('check-run-entries-entry-' + [guid]::NewGuid().ToString('N') + '.out')
    $errFile = $outFile + '.err'
    $toolsDir = $PSScriptRoot
    $treeName = 'check-run-entries-tree-' + [guid]::NewGuid().ToString('N')
    $treeDir = Join-Path ([IO.Path]::GetTempPath()) $treeName
    $savedOwner = $env:MS_FOREGROUND_LOCK_OWNER
    try {
        if ($MissingFile.Length -gt 0) {
            $toolsDir = Join-Path $treeDir 'tools'
            [void](New-Item -ItemType Directory -Path $toolsDir -Force)
            Copy-Item -LiteralPath (Join-Path $PSScriptRoot 'check-osk-netflix.ps1'), (Join-Path $PSScriptRoot 'MediaStation.Checks.psm1') -Destination $toolsDir
            Copy-Item -LiteralPath (Join-Path $PSScriptRoot 'check-netflix-dpad') -Destination $toolsDir -Recurse
            Remove-Item -LiteralPath (Join-Path $toolsDir ('check-netflix-dpad\' + $MissingFile)) -Force
        }
        $argLine = @('-NoProfile', '-ExecutionPolicy', 'Bypass', '-File', ('"' + (Join-Path $toolsDir 'check-osk-netflix.ps1') + '"')) + $EntryArgs + @('-MediaStation', ('"' + $missing + '"'))
        if ($NoRunner) { $env:MS_FOREGROUND_LOCK_OWNER = $null } else { $argLine += '-Manual' }
        $child = Start-Process -FilePath $Shell -ArgumentList $argLine -PassThru -NoNewWindow -RedirectStandardOutput $outFile -RedirectStandardError $errFile
        $null = $child.Handle
        if (-not $child.WaitForExit(120000)) {
            Stop-Process -Id $child.Id -Force -ErrorAction SilentlyContinue
            return 'exit=timeout after 120 s'
        }
        $exit = $child.ExitCode
        $out = ((Get-Content -LiteralPath $outFile -Raw -ErrorAction SilentlyContinue), (Get-Content -LiteralPath $errFile -Raw -ErrorAction SilentlyContinue)) -join "`n"
    }
    finally {
        $env:MS_FOREGROUND_LOCK_OWNER = $savedOwner
        Remove-Item -LiteralPath $outFile, $errFile, $treeDir -Recurse -Force -ErrorAction SilentlyContinue
    }
    $lines = @($out -split "`r?`n" | Where-Object { $_.Trim().Length -gt 0 })
    $first = ''; $firstAt = -1
    for ($k = 0; $k -lt $lines.Count; $k++) { if (-not $lines[$k].StartsWith('STEP ', [System.StringComparison]::Ordinal)) { $first = $lines[$k]; $firstAt = $k; break } }
    # The path in the message is a temp path of this run: the line is cut after the text that comes before it.
    $pathText = 'VERDICT not applicable: MediaStation.exe not found: '
    if ($first.StartsWith($pathText, [System.StringComparison]::Ordinal)) { $first = $pathText }
    # The folder of the copy is random: the path of the missing file is cut to `<tools>`.
    $fileTail = $treeName + '\tools\check-netflix-dpad\' + $MissingFile
    if ($MissingFile.Length -gt 0 -and $first.StartsWith('missing ', [System.StringComparison]::Ordinal) -and $first.EndsWith($fileTail, [System.StringComparison]::Ordinal)) { $first = 'missing <tools>\check-netflix-dpad\' + $MissingFile }
    $stepParts = New-Object System.Collections.Generic.List[string]
    $stepsFirst = $true
    for ($k = 0; $k -lt $lines.Count; $k++) {
        if (-not $lines[$k].StartsWith('STEP ', [System.StringComparison]::Ordinal)) { continue }
        $stepParts.Add((($lines[$k].Substring(5) -split ' ') -join ':'))
        if ($firstAt -ge 0 -and $k -gt $firstAt) { $stepsFirst = $false }
    }
    return ('exit={0} first-line=[{1}] steps=[{2}] order={3}' -f $exit, $first, ($stepParts -join ' '), $stepsFirst)
}

$entryShells = @('powershell')
$pwshMissing = -not (Get-Command pwsh -ErrorAction SilentlyContinue)
if (-not $pwshMissing) { $entryShells += 'pwsh' }
function Get-EntrySteps([string[]]$Own) {
    # The steps of the scenario are COULD-NOT-RUN with the reason no-build (the run stopped for the missing MediaStation.exe, ticket 6.23, AD-22), the others NOT-APPLICABLE, in the order of `$Steps` (the arrays of this test).
    return (($webSteps + $fgSteps + $mlSteps | ForEach-Object { $_ + ':' + $(if ($Own -ccontains $_) { 'COULD-NOT-RUN:no-build' } else { 'NOT-APPLICABLE:not-selected' }) }) -join ' ')
}
$exeGate = 'exit=2 first-line=[VERDICT not applicable: MediaStation.exe not found: ] steps=['
function Get-MissingFileExpect([string]$File) {
    $steps = ($webSteps + $fgSteps + $mlSteps | ForEach-Object { $_ + ':FAIL' }) -join ' '
    return ('exit=1 first-line=[missing <tools>\check-netflix-dpad\' + $File + '] steps=[' + $steps + '] order=True')
}
$refusal = 'VERDICT could not run: not-under-runner: a live check runs only under tools/live-run.ps1 (MS_FOREGROUND_LOCK_OWNER is not set); a person passes -Manual (AD-21)'
$refusalSteps = ($webSteps + $fgSteps + $mlSteps | ForEach-Object { $_ + ':COULD-NOT-RUN:not-under-runner' }) -join ' '
$entryCases = @(
    @{ n = 'web'; a = @('-Target', 'web'); expect = ($exeGate + (Get-EntrySteps $webSteps) + '] order=True') },
    @{ n = 'foreground'; a = @('-Target', 'foreground'); expect = ($exeGate + (Get-EntrySteps $fgSteps) + '] order=True') },
    @{ n = 'foreground-moonlight'; a = @('-Target', 'foreground', '-ForegroundApp', 'moonlight'); expect = ($exeGate + (Get-EntrySteps $mlSteps) + '] order=True') },
    @{ n = 'web-foregroundapp-gate'; a = @('-Target', 'web', '-ForegroundApp', 'moonlight'); expect = ('exit=2 first-line=[VERDICT not applicable: -ForegroundApp applies to -Target foreground only] steps=[' + (Get-EntrySteps @()) + '] order=True') },
    @{ n = 'web-foregroundapp-gate-not-under-runner'; a = @('-Target', 'web', '-ForegroundApp', 'moonlight'); noRunner = $true; expect = ('exit=2 first-line=[' + $refusal + '] steps=[' + $refusalSteps + '] order=True') },
    @{ n = 'web-missing-helpers'; a = @('-Target', 'web'); missing = 'helpers.ps1'; expect = (Get-MissingFileExpect 'helpers.ps1') },
    @{ n = 'web-missing-page-expressions'; a = @('-Target', 'web'); missing = 'page-expressions.ps1'; expect = (Get-MissingFileExpect 'page-expressions.ps1') }
)
# Without pwsh the entry of check-osk-netflix.ps1 is run in Windows PowerShell 5.1 only: one SKIP line for each case that pwsh would run.
if ($pwshMissing) { foreach ($entry in $entryCases) { Write-CaseResult -Name ('entry/osk-entry-pwsh-' + $entry.n) -Result SKIP -Reason 'pwsh is not installed' -Ledger $caseLedger } }
foreach ($shell in $entryShells) {
    foreach ($entry in $entryCases) {
        $got = Invoke-EntryWithMissingExe -Shell $shell -EntryArgs $entry.a -MissingFile ([string]$entry.missing) -NoRunner ([bool]$entry.noRunner)
        Report -Variant 'entry' -Name ('osk-entry-' + $shell + '-' + $entry.n) -Got $got -Expect $entry.expect
    }
}
if ($Baseline.Length -gt 0) {
    foreach ($s in $baselineScripts) {
        $source = (git -C $repoRoot show "${Baseline}:tools/$s.ps1") -join "`n"
        $ast = [System.Management.Automation.Language.Parser]::ParseInput($source, [ref]$null, [ref]$null)
        $fn = @($ast.FindAll({ param($n) $n -is [System.Management.Automation.Language.FunctionDefinitionAst] -and $n.Name -eq 'Get-RunEntries' }, $true))
        if ($fn.Count -ne 1) { Write-Host "$Baseline ${s}: no single Get-RunEntries"; continue }
        $text = $fn[0].Extent.Text
        $before = $script:failures
        # The old copies read $LogsDir from their scope.
        Invoke-Cases -Variant "$Baseline/$s" -CaseList $cases -Read ([scriptblock]::Create("param(`$LogsDir, `$msg)`n$text`nGet-RunEntries -ProcessId 100 -Msg `$msg"))
        $script:failures = $before
    }
    Write-Host "Baseline $Baseline is informational; it does not change the exit code."
}

if ($failures -gt 0) { Write-Host "FAILED: $failures problem(s)"; exit 1 }
Write-Host 'All Get-RunEntries cases passed.'
exit 0
