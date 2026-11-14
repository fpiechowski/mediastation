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
    function T([string]$target) { [pscustomobject]@{ msg = 'pageActionResult'; data = [pscustomobject]@{ appId = 'netflix'; cmdId = 4; target = $target } } }
    function D { [pscustomobject]@{ msg = 'pageActionDelivered'; data = [pscustomobject]@{ appId = 'netflix'; cmdId = 4; key = 'ok' } } }
    # got = <count>:<targets>:<is an array>
    $targetCases = @(
        @{ name = 'targets-after-visit-start'; entries = @((S 'profiles'), (T 'tile'), (S 'browse'), (T 'none'), (T 'ring')); expect = '2:none,ring:True' },
        @{ name = 'targets-no-screen'; entries = @((T 'ring'), (T 'card')); expect = '2:ring,card:True' },
        @{ name = 'targets-screen-last'; entries = @((S 'browse'), (T 'card'), (S 'modal' $false)); expect = '0::True' },
        @{ name = 'targets-delivered-not-counted'; entries = @((S 'browse'), (D), (T 'ring'), (D)); expect = '1:ring:True' },
        @{ name = 'targets-single-is-array'; entries = @((S 'browse'), (T 'none')); expect = '1:none:True' },
        @{ name = 'targets-repeated-screen-keeps-visit'; entries = @((S 'profiles'), (T 'tile'), (S 'browse'), (T 'header'), (S 'browse'), (T 'none'), (T 'ring')); expect = '3:header,none,ring:True' },
        @{ name = 'targets-other-root-cuts-visit'; entries = @((S 'browse'), (T 'header'), (S 'browse' $false), (T 'ring')); expect = '1:ring:True' },
        @{ name = 'targets-screen-after-failure-skipped'; entries = @((S 'profiles'), (T 'tile'), (S 'browse'), (T 'ring'), (T 'card'), (S 'modal' $false)); last = 'browse'; expect = '2:ring,card:True' },
        @{ name = 'targets-last-screen-final'; entries = @((S 'browse'), (T 'card'), (S 'modal' $false)); last = 'modal'; expect = '0::True' },
        # A lastScreen the log does not carry gives $null, not the last screen of another name (DW-210).
        @{ name = 'targets-last-screen-without-any-screen-is-null'; entries = @((T 'card')); last = 'browse'; expect = 'null' },
        @{ name = 'targets-last-screen-unknown-is-null'; entries = @((S 'browse'), (T 'card'), (S 'modal' $false), (T 'modalAction')); last = 'title'; expect = 'null' },
        # -PreviousVisit (DW-163): the targets of the visit before the failure screen, its repeats folded, none without one.
        @{ name = 'previous-visit-targets'; entries = @((S 'profiles'), (T 'tile'), (S 'browse'), (T 'none'), (T 'header'), (S 'search' $false)); last = 'search'; previous = $true; expect = '2:none,header:True' },
        @{ name = 'previous-visit-repeats-folded'; entries = @((S 'profiles'), (T 'tile'), (S 'browse'), (T 'ring'), (S 'browse'), (T 'header'), (S 'error'), (S 'error')); last = 'error'; previous = $true; expect = '2:ring,header:True' },
        @{ name = 'previous-visit-none'; entries = @((S 'error'), (T 'x')); last = 'error'; previous = $true; expect = 'null' },
        @{ name = 'previous-visit-no-screen'; entries = @((T 'ring')); last = 'error'; previous = $true; expect = 'null' },
        @{ name = 'previous-visit-last-screen-not-logged'; entries = @((S 'profiles'), (T 'tile'), (S 'browse'), (T 'header')); last = 'error'; previous = $true; expect = 'null' }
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
$markerWalk = 'down down ok up up ok down down ok up up ok'
# Step 4b of the check: to the first letter, "123", the digit, "abc", z, "Usun" (deletes z), "Spacja", then a with long OK and its variant.
$wordWalk = 'up up up left left left left left left left left left left down down down ok up up up ok down down down ok up ok right right right right right right right ok down left ok left up up long-ok ok'
$replayCases = @(
    @{ name = 'replay-marker-walk'; steps = $markerWalk; expect = 'zqzq' },
    @{ name = 'replay-word-walk'; steps = $wordWalk; expect = '1 \u0105' },
    @{ name = 'replay-marker-then-word'; steps = ($markerWalk + ' ' + $wordWalk); expect = 'zqzq1 \u0105' },
    @{ name = 'replay-empty'; steps = ''; expect = '' },
    @{ name = 'replay-moves-without-ok-type-nothing'; steps = 'down right right up left'; expect = '' },
    @{ name = 'replay-long-ok-without-variants-types-nothing'; steps = 'long-ok right long-ok'; expect = '' },
    @{ name = 'replay-delete-on-empty-text'; steps = 'down down right right right right right right right ok'; expect = '' },
    @{ name = 'replay-done-types-nothing'; steps = 'down down down right right ok'; expect = '' },
    @{ name = 'replay-vertical-moves-keep-the-anchor'; steps = 'down down ok up up ok'; expect = 'zq' },
    @{ name = 'replay-repeat-moves-like-press'; steps = 'repeat-right repeat-right ok'; expect = 'e' },
    @{ name = 'replay-variant-row-back-closes-without-typing'; steps = 'down long-ok back ok'; expect = 'a' },
    @{ name = 'replay-variant-row-second-variant'; steps = 'down down long-ok right ok'; expect = '\u017c' },
    @{ name = 'replay-back-without-a-row-leaves-the-focus-on-q'; steps = 'back ok'; expect = 'q' }
)
foreach ($c in $replayCases) {
    try { $got = Escape-Text (Get-OskReplayText -Steps @(Steps $c.steps)) }
    catch { $got = 'THROW: ' + $_.Exception.Message }
    Report -Variant 'osk' -Name $c.name -Got $got -Expect $c.expect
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
