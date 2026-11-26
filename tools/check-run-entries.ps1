<#
.SYNOPSIS
    Self-test of the two-file Get-RunEntries (DW-92) of tools/MediaStation.Checks.psm1, which every check script imports.

.DESCRIPTION
    Imports the module, runs Get-RunEntries -LogsDir on synthetic logs in a temp directory and prints PASS/FAIL per case.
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
    $verdict = if ($Got -eq $Expect) { 'PASS' } else { $script:failures++; 'FAIL' }
    Write-Host ('{0} {1,-8} {2,-30} got=[{3}] expect=[{4}]' -f $verdict, $Variant, $Name, $Got, $Expect)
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
if ($definers.Count -gt 0) { Write-Host "FAIL single-source: Get-RunEntries is defined in $($definers -join ', ')"; $failures++ }
else { Write-Host 'PASS single-source: no tools/*.ps1 defines Get-RunEntries other than the stubs listed in check-self-test-stubs.psd1; the module is the one definition' }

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
if ($loose.Count -gt 0) { Write-Host "FAIL through-other-starts-callers: without -ThroughOtherStarts: $($loose -join ', ')"; $failures++ }
else { Write-Host 'PASS through-other-starts-callers: every Get-RunEntries call in check-smoke.ps1 and inject-power.ps1 reads through other starts' }

# Get-LastScreenTargets of check-smoke.ps1 (ticket 12.1), taken out of its AST: the OK targets of the last screen visit.
$smokeAst = [System.Management.Automation.Language.Parser]::ParseFile((Join-Path $PSScriptRoot 'check-smoke.ps1'), [ref]$null, [ref]$null)
$targetsFn = @($smokeAst.FindAll({ param($n) $n -is [System.Management.Automation.Language.FunctionDefinitionAst] -and $n.Name -eq 'Get-LastScreenTargets' }, $true))
if ($targetsFn.Count -ne 1) { Write-Host "FAIL last-screen-targets: check-smoke.ps1 defines Get-LastScreenTargets $($targetsFn.Count) times, expected 1"; $failures++ }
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
    @{ name = 'landing-edge-moving'; attempts = @((A 3 4), (A 2 6), (A 5 2)); threshold = 1; expect = 'moving off=2 still=0 drift=6' }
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

# Ticket 10.10 (E2E attempt 1): the entry of tools/check-osk-netflix.ps1 has to run, not only parse. A parameter named like a variable of the script ($App against
# $app, PowerShell names ignore case) passes the AST parse and every case above, and stops the real run at its first assignment. With a MediaStation.exe path that does
# not exist, each entry runs its setup and leaves at its first preflight check, "MediaStation.exe not found" (exit 2), before it waits for a lock, looks at a process,
# starts anything or writes anything (web: before the Edge preflight; foreground.ps1 and moonlight-ui.ps1: the first line of their preflight). Any other exit or text
# (a ValidateSetFailure, a parse error, a thrown assignment) is the class of error this guards against. The `-Target web -ForegroundApp moonlight` case ends at the
# gate of the script itself, which has to come before every other action. A child that outlives 120 s is killed and reported, so a gate moved behind Wait-ForegroundLock
# (it waits up to 240 minutes) fails this merge check instead of hanging it. Run in Windows PowerShell 5.1 and in pwsh.
function Invoke-EntryWithMissingExe([string]$Shell, [string[]]$EntryArgs) {
    $missing = Join-Path ([IO.Path]::GetTempPath()) ('check-run-entries-no-such-app-' + [guid]::NewGuid().ToString('N') + '\MediaStation.exe')
    $outFile = Join-Path ([IO.Path]::GetTempPath()) ('check-run-entries-entry-' + [guid]::NewGuid().ToString('N') + '.out')
    $errFile = $outFile + '.err'
    $argLine = @('-NoProfile', '-ExecutionPolicy', 'Bypass', '-File', ('"' + (Join-Path $PSScriptRoot 'check-osk-netflix.ps1') + '"')) + $EntryArgs + @('-MediaStation', ('"' + $missing + '"'))
    try {
        $child = Start-Process -FilePath $Shell -ArgumentList $argLine -PassThru -NoNewWindow -RedirectStandardOutput $outFile -RedirectStandardError $errFile
        $null = $child.Handle
        if (-not $child.WaitForExit(120000)) {
            Stop-Process -Id $child.Id -Force -ErrorAction SilentlyContinue
            return 'exit=timeout after 120 s'
        }
        $exit = $child.ExitCode
        $out = ((Get-Content -LiteralPath $outFile -Raw -ErrorAction SilentlyContinue), (Get-Content -LiteralPath $errFile -Raw -ErrorAction SilentlyContinue)) -join "`n"
    }
    finally { Remove-Item -LiteralPath $outFile, $errFile -Force -ErrorAction SilentlyContinue }
    $first = @($out -split "`r?`n" | Where-Object { $_.Trim().Length -gt 0 })[0]
    return ('exit={0} first-line=[{1}]' -f $exit, $first)
}

$entryShells = @('powershell')
if (Get-Command pwsh -ErrorAction SilentlyContinue) { $entryShells += 'pwsh' } else { Write-Host 'SKIP entry  pwsh is not installed: the entry of check-osk-netflix.ps1 is run in Windows PowerShell 5.1 only' }
$exeGate = 'exit=2 first-line=[VERDICT not applicable: MediaStation.exe not found: '
$entryCases = @(
    @{ n = 'web'; a = @('-Target', 'web'); expect = $exeGate },
    @{ n = 'foreground'; a = @('-Target', 'foreground'); expect = $exeGate },
    @{ n = 'foreground-moonlight'; a = @('-Target', 'foreground', '-ForegroundApp', 'moonlight'); expect = $exeGate },
    @{ n = 'web-foregroundapp-gate'; a = @('-Target', 'web', '-ForegroundApp', 'moonlight'); expect = 'exit=2 first-line=[VERDICT not applicable: -ForegroundApp applies to -Target foreground only]' }
)
foreach ($shell in $entryShells) {
    foreach ($entry in $entryCases) {
        $got = Invoke-EntryWithMissingExe -Shell $shell -EntryArgs $entry.a
        # The path in the message is a temp path of this run; the case compares the text before it.
        if ($entry.expect -eq $exeGate -and $got.StartsWith($exeGate, [System.StringComparison]::Ordinal)) { $got = $exeGate }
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
        Invoke-Cases -Variant $Baseline -CaseList $cases -Read ([scriptblock]::Create("param(`$LogsDir, `$msg)`n$text`nGet-RunEntries -ProcessId 100 -Msg `$msg"))
        $script:failures = $before
    }
    Write-Host "Baseline $Baseline is informational; it does not change the exit code."
}

if ($failures -gt 0) { Write-Host "FAILED: $failures problem(s)"; exit 1 }
Write-Host 'All Get-RunEntries cases passed.'
exit 0
