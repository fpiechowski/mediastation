<#
.SYNOPSIS
    Self-test of the PowerShell side of steps 5 and 6 and of the page silence of tools/check-netflix-dpad.ps1 (story 7.35,
    the modifiers and `repeat` of the breakdown since story 7.39):
    the wait for a ring that comes back, the title assertions and the key breakdown of a stray keydown, without Netflix.

.DESCRIPTION
    Takes `Wait-RingBack`, `Get-KeysBreakdown` and `Assert-PageSilent` from the AST of tools/check-netflix-dpad/helpers.ps1,
    `Assert-TitleStep` and `Assert-TitleWalk` from the AST of tools/check-netflix-dpad/steps-03-07-browse.ps1, and the value
    of `$RingGapMs` from tools/check-netflix-dpad.ps1, and runs them over stubs of Note, Problem, Add-Jsonl, Get-State and
    Get-PageFacts. The page side of the title walk ($MarkTemplate, $StateTemplate) is covered by
    web/page/drivers/netflix/check-title-walk.test.ts. One case per row of the plan's I/O matrix that these functions decide:

      ring-present      a state with one ring: returned as it is, no `ring-gap` record, no read.
      ring-back         no ring at the read, back at the third read: that state, one `ring-gap` record with ringCount 1, no
                        problem, well within $RingGapMs.
      ring-missing      no ring at all: after at least $RingGapMs the state without a ring, a `ring-gap` record with
                        ringCount 0 (the caller's Assert-Ring raises the problem).
      title-ok          titleStep 1 where 1 is expected: no problem.
      title-wrong       titleStep 2 where 1 is expected: the problem names both.
      title-unknown     titleStep null: the problem `title distance unknown`.
      walk-broken       walkBroken true at a settled read: the problem names the broken walk.
      walk-settled      walkBroken false and titleStep 0: no problem.
      keys-breakdown    24 ArrowRight keydowns with isTrusted, 23 of them repeats: the problem ends with
                        `[ArrowRight x24; isTrusted 24; field 0; repeat 23; modifiers none]` and a `page-keys` record carries
                        the step, the count, the keys and that breakdown.
      keys-mixed        an Escape and a key over a field: `[Escape x1, other x1; isTrusted 1; field 1; repeat 0; modifiers none]`.
      keys-modifiers-repeat  an ArrowRight with Alt held and a repeated one (story 7.39, DW-153):
                        `[ArrowRight x2; isTrusted 2; field 0; repeat 1; modifiers alt x1]`, and modifier sets counted apart in
                        the order they came (`alt x1, ctrl+shift x2`); no bare `trusted` label in the problem.
                        Since ticket 8.19 each such problem also ends with the origins of the keys (`in step <id> x<n> [foreground
                        <owner> <appId>; <class> x<n>]`), `unknown` for a key without a time or one with no step or foreground entry
                        before it.
      keys-origin-device     two volume keys (`AudioVolumeUp`, `AudioVolumeDown`, with times) in step 9 over an app foreground: the
                        problem names `in step 9 x2`, the owner `app netflix-dpad-check` and `device x2`, adds that keys outside the
                        product's key map come from a device, and the `page-keys` record carries the origins.
      keys-origin-product    a navigation key and a code of input.json are `product`, another named key (`F5`) is `device`.
      keys-origin-text       an `other` key has no code, is class `text` and does not add the device note.
      keys-origin-no-time, -no-foreground, -before-first-step   the old entry without a time (step and owner `unknown`), a timeline
                        that starts after the key (owner `unknown`, step known), a key before the first step (step `unknown`).
      keys-origin-empty-owner   a foreground entry with no owner and no appId is `unknown`, not an empty name.
      keys-times-merge, keys-record-carries-time-and-code   the recorder's parallel lists `keyTimes` and `keyCodes` go into the keys (a 0 or
                        a missing list leaves the field out, an `other` key never has a code) and into the `page-keys` record.
      keys-origin-groups-in-order, -ts-forms, -mapped-codes   groups in the order of their first key; the log's `ts` as a DateTime (also
                        read by ConvertFrom-Json, also of an unspecified kind) and as a string; the hex codes of input.json as numbers.
      keys-origin-foreground-unavailable, -key-map-unavailable   an app log that cannot be read leaves the owner `unknown`, an input.json
                        that cannot be parsed leaves the classes by name; each says so in a note, and the problem, the step and the
                        `page-keys` record stay.
      keys-foreground-timeline-from-log   the real Get-ForegroundTimeline over log lines of `foregroundChanged` (`ts`, `data.owner`,
                        `data.appId`), with Get-RunEntries stubbed.
      keys-modifiers-in-order   key names and modifier sets in the order they came, not sorted.
      keys-nav-lists-agree   the navigation names of Get-PageKeyOrigins are the recorder's `nav` list, the space as `Space`.
      page-silent       no keydown and no entry: no problem and no record.

    Exit code 0 only when every case passes, else 1.

.PARAMETER BreakCase
    Test only: the name of a case whose result is turned wrong, to prove that a failing case gives exit code 1.

.EXAMPLE
    powershell -NoProfile -ExecutionPolicy Bypass -File tools/check-dpad-title-steps.ps1
#>
param([string]$BreakCase = '')

$ErrorActionPreference = 'Stop'
$failures = 0
$names = New-Object System.Collections.Generic.List[string]

function Report {
    param([string]$Name, [bool]$Ok, [string]$Detail = '')
    $names.Add($Name)
    if ($Name -ceq $BreakCase) { $Ok = -not $Ok; $Detail = "-BreakCase $BreakCase" }
    if ($Ok) { Write-Host ('PASS {0}' -f $Name) }
    else { $script:failures++; Write-Host ('FAIL {0}: {1}' -f $Name, $Detail) }
}

function Get-FunctionText {
    param([string]$Path, [string]$Name)
    $tokens = $null; $errors = $null
    $ast = [System.Management.Automation.Language.Parser]::ParseFile($Path, [ref]$tokens, [ref]$errors)
    if ($errors.Count -gt 0) { throw "parse errors in ${Path}: $($errors[0].Message)" }
    $found = @($ast.FindAll({ param($node) $node -is [System.Management.Automation.Language.FunctionDefinitionAst] -and $node.Name -ceq $Name }, $true))
    if ($found.Count -ne 1) { throw "expected one function $Name in $Path, found $($found.Count)" }
    return $found[0].Extent.Text
}

$helpers = Join-Path $PSScriptRoot 'check-netflix-dpad\helpers.ps1'
$browse = Join-Path $PSScriptRoot 'check-netflix-dpad\steps-03-07-browse.ps1'
foreach ($pair in @(@($helpers, 'Wait-RingBack'), @($helpers, 'Get-KeysBreakdown'), @($helpers, 'Get-PageKeyOrigins'), @($helpers, 'Add-PageKeyTimes'), @($helpers, 'ConvertTo-UnixMs'), @($helpers, 'Get-MappedKeyCodes'), @($helpers, 'Assert-PageSilent'), @($browse, 'Assert-TitleStep'), @($browse, 'Assert-TitleWalk'))) {
    . ([ScriptBlock]::Create((Get-FunctionText -Path $pair[0] -Name $pair[1])))
}
$gapMatch = [regex]::Match((Get-Content -Raw (Join-Path $PSScriptRoot 'check-netflix-dpad.ps1')), '(?m)^\$RingGapMs = (\d+)\s*$')
if (-not $gapMatch.Success) { Write-Host 'FAIL setup: no $RingGapMs assignment in tools/check-netflix-dpad.ps1'; exit 1 }
$RingGapMs = [int]$gapMatch.Groups[1].Value

# --- Stubs. ---
$problems = New-Object System.Collections.Generic.List[string]
$records = New-Object System.Collections.Generic.List[object]
$reads = New-Object System.Collections.Generic.Queue[object]
$readCount = 0
$facts = $null
$notes = New-Object System.Collections.Generic.List[string]
function Note { param([string]$Text) $notes.Add($Text) }
function Problem { param([string]$Text) $problems.Add($Text) }
function Add-Jsonl { param($Record) $records.Add($Record) }
function Get-State {
    $script:readCount++
    if ($reads.Count -gt 1) { return $reads.Dequeue() }
    return $reads.Peek()
}
function Get-PageFacts { return $script:facts }
# Page key origins (ticket 8.19): the step times of Enter-Step, the foreground timeline of the app log and input.json, as the real functions read them.
$stepStarts = New-Object System.Collections.Generic.List[object]
$timeline = @()
$timelineError = ''
function Get-ForegroundTimeline { if ($script:timelineError.Length -gt 0) { throw $script:timelineError }; return @($script:timeline) }
# The real Get-ForegroundTimeline, renamed, over a stub of the module's Get-RunEntries that parses log lines as the module does (ConvertFrom-Json).
. ([ScriptBlock]::Create(((Get-FunctionText -Path $helpers -Name 'Get-ForegroundTimeline') -replace '^function Get-ForegroundTimeline\b', 'function Get-ForegroundTimelineOfLog')))
$app = [pscustomobject]@{ Id = 4242 }
$runLines = @()
$runEntriesAsked = ''
function Get-RunEntries {
    param([int]$ProcessId, [string]$Msg = '')
    $script:runEntriesAsked = "$ProcessId|$Msg"
    return @($script:runLines | ForEach-Object { $_ | ConvertFrom-Json } | Where-Object { $Msg.Length -eq 0 -or $_.msg -ceq $Msg })
}
$inputPath = Join-Path ([System.IO.Path]::GetTempPath()) ('dpad-title-steps-input-' + [guid]::NewGuid().ToString('N') + '.json')
Set-Content -LiteralPath $inputPath -Encoding UTF8 -Value '{"devices":[{"signature":"X","source":"remote","keys":{"0x25":"left","0xB3":"ok"},"hid":{}},{"signature":"*","source":"keyboard","keys":{"0x0D":"ok"}}]}'

function Reset-Case {
    param([object[]]$States = @())
    $problems.Clear(); $records.Clear(); $reads.Clear(); $notes.Clear(); $script:readCount = 0; $script:timelineError = ''
    foreach ($state in $States) { $reads.Enqueue($state) }
}
function New-State { param([int]$Rings, $TitleStep = $null, $WalkBroken = $false) return [pscustomobject]@{ ringCount = $Rings; titleStep = $TitleStep; walkBroken = $WalkBroken } }

# --- Cases. ---
Reset-Case
$state = Wait-RingBack -State (New-State -Rings 1) -Step 'right-1'
Report -Name 'ring-present' -Ok ($state.ringCount -eq 1 -and $records.Count -eq 0 -and $readCount -eq 0 -and $problems.Count -eq 0) -Detail "rings $($state.ringCount), records $($records.Count), reads $readCount"

Reset-Case -States @((New-State -Rings 0), (New-State -Rings 0), (New-State -Rings 1))
$clock = [System.Diagnostics.Stopwatch]::StartNew()
$state = Wait-RingBack -State (New-State -Rings 0) -Step 'right-3'
$elapsed = $clock.ElapsedMilliseconds
$gap = @($records | Where-Object { $_.stage -ceq 'ring-gap' })
Report -Name 'ring-back' -Ok ($state.ringCount -eq 1 -and $gap.Count -eq 1 -and $gap[0].step -ceq 'right-3' -and $gap[0].ringCount -eq 1 -and $problems.Count -eq 0 -and $elapsed -lt $RingGapMs) -Detail "rings $($state.ringCount), gap records $($gap.Count), $elapsed ms"

Reset-Case -States @((New-State -Rings 0))
$clock = [System.Diagnostics.Stopwatch]::StartNew()
$state = Wait-RingBack -State (New-State -Rings 0) -Step 'left-settled'
$elapsed = $clock.ElapsedMilliseconds
$gap = @($records | Where-Object { $_.stage -ceq 'ring-gap' })
Report -Name 'ring-missing' -Ok ($state.ringCount -eq 0 -and $gap.Count -eq 1 -and $gap[0].ringCount -eq 0 -and $gap[0].ms -ge $RingGapMs -and $elapsed -ge $RingGapMs) -Detail "rings $($state.ringCount), gap records $($gap.Count), $elapsed ms"

Reset-Case
Assert-TitleStep -State (New-State -Rings 1 -TitleStep 1) -Expected 1 -Step 'right-1'
Report -Name 'title-ok' -Ok ($problems.Count -eq 0) -Detail ($problems -join ' | ')

Reset-Case
Assert-TitleStep -State (New-State -Rings 1 -TitleStep 2) -Expected 1 -Step 'right-2'
Report -Name 'title-wrong' -Ok ($problems.Count -eq 1 -and $problems[0] -ceq 'right-2: the ring moved 2 titles, expected 1') -Detail ($problems -join ' | ')

Reset-Case
Assert-TitleStep -State (New-State -Rings 1 -TitleStep $null) -Expected -1 -Step 'left-4'
Report -Name 'title-unknown' -Ok ($problems.Count -eq 1 -and $problems[0] -clike 'left-4: title distance unknown*') -Detail ($problems -join ' | ')

Reset-Case
Assert-TitleWalk -State (New-State -Rings 1 -TitleStep 0 -WalkBroken $true) -Step 'right-settled'
Report -Name 'walk-broken' -Ok ($problems.Count -eq 1 -and $problems[0] -clike 'right-settled: the title walk broke*') -Detail ($problems -join ' | ')

Reset-Case
Assert-TitleWalk -State (New-State -Rings 1 -TitleStep 0 -WalkBroken $false) -Step 'left-settled'
Report -Name 'walk-settled' -Ok ($problems.Count -eq 0) -Detail ($problems -join ' | ')

Reset-Case
function New-Key {
    # `A` (the time) and `C` (the keyCode) are left out of the entry when not given, as the recorder leaves `c` out of an `other` key and an old entry has no `a`.
    param([string]$K, [bool]$T = $true, [bool]$F = $false, [string]$M = '', [bool]$R = $false, [long]$A = 0, [int]$C = 0)
    $key = [ordered]@{ k = $K; t = $T; f = $F; m = $M; r = $R }
    if ($A -gt 0) { $key.a = $A }
    if ($C -gt 0) { $key.c = $C }
    return [pscustomobject]$key
}
function New-Facts {
    # What Get-PageFacts returns for these keys: the entries as the recorder keeps them (k, t, f, m, r), and beside them the lists of the times and
    # codes (0 where a key has none: an old entry without a time, an `other` key).
    param([object[]]$Keys = @())
    $entries = @($Keys | ForEach-Object { $key = [ordered]@{}; foreach ($name in 'k', 't', 'f', 'm', 'r') { $key[$name] = $_.$name }; [pscustomobject]$key })
    return [pscustomobject]@{
        entries   = 0
        keydown   = @($Keys).Count
        keys      = $entries
        keyTimes  = @($Keys | ForEach-Object { if ($null -ne $_.a) { [long]$_.a } else { 0 } })
        keyCodes  = @($Keys | ForEach-Object { if ($null -ne $_.c) { [int]$_.c } else { 0 } })
    }
}

$facts = New-Facts -Keys @(1..24 | ForEach-Object { New-Key -K 'ArrowRight' -R ($_ -gt 1) })
Assert-PageSilent -Step 'before-search'
$keysRecord = @($records | Where-Object { $_.stage -ceq 'page-keys' })
$want = 'before-search: the page saw keydown x24 [ArrowRight x24; isTrusted 24; field 0; repeat 23; modifiers none] in step unknown x24 [foreground unknown; product x24]'
Report -Name 'keys-breakdown' -Ok ($problems.Count -eq 1 -and $problems[0] -ceq $want -and $keysRecord.Count -eq 1 -and $keysRecord[0].step -ceq 'before-search' -and $keysRecord[0].keydown -eq 24 -and @($keysRecord[0].keys).Count -eq 24 -and $keysRecord[0].breakdown -ceq '[ArrowRight x24; isTrusted 24; field 0; repeat 23; modifiers none]') -Detail ($problems -join ' | ')

Reset-Case
$facts = New-Facts -Keys @((New-Key -K 'Escape'), (New-Key -K 'other' -T $false -F $true))
Assert-PageSilent -Step 'before-back-title'
Report -Name 'keys-mixed' -Ok ($problems.Count -eq 1 -and $problems[0] -ceq 'before-back-title: the page saw keydown x2 [Escape x1, other x1; isTrusted 1; field 1; repeat 0; modifiers none] in step unknown x2 [foreground unknown; product x1, text x1]') -Detail ($problems -join ' | ')

Reset-Case
$facts = New-Facts -Keys @((New-Key -K 'ArrowRight' -M 'alt'), (New-Key -K 'ArrowRight' -R $true))
Assert-PageSilent -Step 'before-search'
$sets = Get-KeysBreakdown -Keys @((New-Key -K 'ArrowDown' -M 'alt'), (New-Key -K 'ArrowDown' -M 'ctrl+shift'), (New-Key -K 'Enter'), (New-Key -K 'ArrowDown' -M 'ctrl+shift'))
$want = 'before-search: the page saw keydown x2 [ArrowRight x2; isTrusted 2; field 0; repeat 1; modifiers alt x1] in step unknown x2 [foreground unknown; product x2]'
Report -Name 'keys-modifiers-repeat' -Ok ($problems.Count -eq 1 -and $problems[0] -ceq $want -and $problems[0] -cnotmatch '\btrusted\b' -and $sets -ceq '[ArrowDown x3, Enter x1; isTrusted 4; field 0; repeat 0; modifiers alt x1, ctrl+shift x2]') -Detail (($problems -join ' | ') + ' / ' + $sets)

# Origins of the stray keys (ticket 8.19, DW-267): the step of each key, the foreground owner and the class, from the times of the keys, of Enter-Step and of the app log.
function Set-Origins {
    param([object[]]$Steps, [object[]]$Foreground)
    $stepStarts.Clear()
    foreach ($s in $Steps) { $stepStarts.Add([pscustomobject]@{ id = $s[0]; at = [long]$s[1] }) }
    $script:timeline = @($Foreground | ForEach-Object { [pscustomobject]@{ at = [long]$_[0]; owner = $_[1]; appId = $_[2] } })
}
$stepTimes = @(@('8', 1000), @('9', 2000), @('10', 5000))
$ownerApp = @(, @(500, 'app', 'netflix-dpad-check'))
$device = 'keys outside the product''s key map come from a device, not the product'

Reset-Case
Set-Origins -Steps $stepTimes -Foreground $ownerApp
$facts = New-Facts -Keys @((New-Key -K 'AudioVolumeUp' -A 2100 -C 175), (New-Key -K 'AudioVolumeDown' -A 2300 -C 174))
Assert-PageSilent -Step 'before-search'
$keysRecord = @($records | Where-Object { $_.stage -ceq 'page-keys' })
$want = "before-search: the page saw keydown x2 [AudioVolumeUp x1, AudioVolumeDown x1; isTrusted 2; field 0; repeat 0; modifiers none] in step 9 x2 [foreground app netflix-dpad-check; device x2]; $device"
Report -Name 'keys-origin-device' -Ok ($problems.Count -eq 1 -and $problems[0] -ceq $want -and $keysRecord.Count -eq 1 -and @($keysRecord[0].origins).Count -eq 1 -and $keysRecord[0].origins[0].step -ceq '9' -and $keysRecord[0].origins[0].count -eq 2) -Detail ($problems -join ' | ')

Reset-Case
Set-Origins -Steps $stepTimes -Foreground $ownerApp
$facts = New-Facts -Keys @((New-Key -K 'ArrowRight' -A 2100 -C 39), (New-Key -K 'MediaPlayPause' -A 2200 -C 179), (New-Key -K 'F5' -A 2300 -C 116))
Assert-PageSilent -Step 'before-search'
$want = "before-search: the page saw keydown x3 [ArrowRight x1, MediaPlayPause x1, F5 x1; isTrusted 3; field 0; repeat 0; modifiers none] in step 9 x3 [foreground app netflix-dpad-check; product x2, device x1]; $device"
Report -Name 'keys-origin-product' -Ok ($problems.Count -eq 1 -and $problems[0] -ceq $want) -Detail ($problems -join ' | ')

Reset-Case
Set-Origins -Steps $stepTimes -Foreground $ownerApp
$facts = New-Facts -Keys @((New-Key -K 'ArrowDown' -A 2100 -C 40), (New-Key -K 'other' -F $true -A 2200))
Assert-PageSilent -Step 'before-search'
$keysRecord = @($records | Where-Object { $_.stage -ceq 'page-keys' })
$want = 'before-search: the page saw keydown x2 [ArrowDown x1, other x1; isTrusted 2; field 1; repeat 0; modifiers none] in step 9 x2 [foreground app netflix-dpad-check; product x1, text x1]'
Report -Name 'keys-origin-text' -Ok ($problems.Count -eq 1 -and $problems[0] -ceq $want -and $problems[0] -cnotmatch 'device') -Detail ($problems -join ' | ')

Reset-Case
Set-Origins -Steps $stepTimes -Foreground $ownerApp
$facts = New-Facts -Keys @((New-Key -K 'AudioVolumeUp' -C 175))
Assert-PageSilent -Step 'before-search'
$want = "before-search: the page saw keydown x1 [AudioVolumeUp x1; isTrusted 1; field 0; repeat 0; modifiers none] in step unknown x1 [foreground unknown; device x1]; $device"
Report -Name 'keys-origin-no-time' -Ok ($problems.Count -eq 1 -and $problems[0] -ceq $want) -Detail ($problems -join ' | ')

Reset-Case
Set-Origins -Steps $stepTimes -Foreground @(, @(3000, 'app', 'netflix-dpad-check'))
$facts = New-Facts -Keys @((New-Key -K 'AudioVolumeUp' -A 2100 -C 175))
Assert-PageSilent -Step 'before-search'
$want = "before-search: the page saw keydown x1 [AudioVolumeUp x1; isTrusted 1; field 0; repeat 0; modifiers none] in step 9 x1 [foreground unknown; device x1]; $device"
Report -Name 'keys-origin-no-foreground' -Ok ($problems.Count -eq 1 -and $problems[0] -ceq $want) -Detail ($problems -join ' | ')

Reset-Case
Set-Origins -Steps $stepTimes -Foreground @(, @(500, '', ''))
$facts = New-Facts -Keys @((New-Key -K 'AudioVolumeUp' -A 2100 -C 175))
Assert-PageSilent -Step 'before-search'
$want = "before-search: the page saw keydown x1 [AudioVolumeUp x1; isTrusted 1; field 0; repeat 0; modifiers none] in step 9 x1 [foreground unknown; device x1]; $device"
Report -Name 'keys-origin-empty-owner' -Ok ($problems.Count -eq 1 -and $problems[0] -ceq $want) -Detail ($problems -join ' | ')

Reset-Case
Set-Origins -Steps $stepTimes -Foreground @()
$facts = New-Facts -Keys @((New-Key -K 'AudioVolumeUp' -A 600 -C 175))
Assert-PageSilent -Step 'before-search'
$want = "before-search: the page saw keydown x1 [AudioVolumeUp x1; isTrusted 1; field 0; repeat 0; modifiers none] in step unknown x1 [foreground unknown; device x1]; $device"
Report -Name 'keys-origin-before-first-step' -Ok ($problems.Count -eq 1 -and $problems[0] -ceq $want) -Detail ($problems -join ' | ')

Reset-Case
Set-Origins -Steps $stepTimes -Foreground @(@(500, 'app', 'netflix-dpad-check'), @(2050, 'shell', ''))
$origins = Get-PageKeyOrigins -Keys @((New-Key -K 'ArrowUp' -A 1500 -C 38), (New-Key -K 'AudioVolumeUp' -A 2100 -C 175), (New-Key -K 'AudioVolumeDown' -A 2200 -C 174)) -Steps @($stepStarts.ToArray()) -Foreground @($timeline) -MappedCodes @(Get-MappedKeyCodes)
Report -Name 'keys-origin-groups-in-order' -Ok ($origins.text -ceq 'in step 8 x1 [foreground app netflix-dpad-check; product x1], in step 9 x2 [foreground shell; device x2]' -and $origins.hasDevice) -Detail $origins.text

# Add-PageKeyTimes: the recorder's parallel lists go into the keys; a 0 (no time, an `other` key) and a missing list leave the field out, and the
# `page-keys` record of a problem carries `a` and `c` for the keys that have them.
$merged = @(Add-PageKeyTimes -Keys @((New-Key -K 'AudioVolumeUp'), (New-Key -K 'other')) -Times @(2100, 0) -Codes @(175, 0))
$bare = @(Add-PageKeyTimes -Keys @((New-Key -K 'Escape')))
Report -Name 'keys-times-merge' -Ok ($merged[0].a -eq 2100 -and $merged[0].c -eq 175 -and $null -eq $merged[1].a -and $null -eq $merged[1].c -and $merged[1].k -ceq 'other' -and $bare.Count -eq 1 -and $null -eq $bare[0].a -and $null -eq $bare[0].c) -Detail (($merged | ConvertTo-Json -Compress) + ' / ' + ($bare | ConvertTo-Json -Compress))
Reset-Case
Set-Origins -Steps $stepTimes -Foreground $ownerApp
$facts = New-Facts -Keys @((New-Key -K 'AudioVolumeUp' -A 2100 -C 175))
Assert-PageSilent -Step 'before-search'
$keysRecord = @($records | Where-Object { $_.stage -ceq 'page-keys' })
Report -Name 'keys-record-carries-time-and-code' -Ok ($keysRecord.Count -eq 1 -and @($keysRecord[0].keys)[0].a -eq 2100 -and @($keysRecord[0].keys)[0].c -eq 175) -Detail ($keysRecord | ConvertTo-Json -Compress -Depth 4)

# The log's `ts` is a DateTime in pwsh 7 and a string in Windows PowerShell 5.1; input.json keys are `0x` hex.
$utcMs = [DateTimeOffset]::new(2026, 11, 15, 10, 0, 0, 250, [TimeSpan]::Zero).ToUnixTimeMilliseconds()
$fromString = ConvertTo-UnixMs '2026-11-15T10:00:00.250Z'
$fromDate = ConvertTo-UnixMs ([datetime]::SpecifyKind([datetime]'2026-11-15T10:00:00.250', [DateTimeKind]::Utc))
$fromJson = ConvertTo-UnixMs (('{"ts":"2026-11-15T10:00:00.250Z"}' | ConvertFrom-Json).ts)
$fromUnspecified = ConvertTo-UnixMs ([datetime]::SpecifyKind([datetime]'2026-11-15T10:00:00.250', [DateTimeKind]::Unspecified))
Report -Name 'keys-origin-ts-forms' -Ok ($fromString -eq $utcMs -and $fromDate -eq $utcMs -and $fromJson -eq $utcMs -and $fromUnspecified -eq $utcMs) -Detail "string $fromString, date $fromDate, json $fromJson, unspecified $fromUnspecified, want $utcMs"
$codes = @(Get-MappedKeyCodes)
Report -Name 'keys-origin-mapped-codes' -Ok (($codes | Sort-Object) -join ',' -ceq '13,37,179') -Detail ($codes -join ',')

# A source of the origins that cannot be read loses only its part: the problem, the step, the class and the `page-keys` record stay.
Reset-Case
Set-Origins -Steps $stepTimes -Foreground $ownerApp
$script:timelineError = 'no mediastation-*.jsonl in C:\logs'
$facts = New-Facts -Keys @((New-Key -K 'AudioVolumeUp' -A 2100 -C 175))
Assert-PageSilent -Step 'before-search'
$keysRecord = @($records | Where-Object { $_.stage -ceq 'page-keys' })
$want = "before-search: the page saw keydown x1 [AudioVolumeUp x1; isTrusted 1; field 0; repeat 0; modifiers none] in step 9 x1 [foreground unknown; device x1]; $device"
Report -Name 'keys-origin-foreground-unavailable' -Ok ($problems.Count -eq 1 -and $problems[0] -ceq $want -and $keysRecord.Count -eq 1 -and @($notes | Where-Object { $_ -like 'page key origins: no foreground timeline: no mediastation-*' }).Count -eq 1) -Detail (($problems -join ' | ') + ' / ' + ($notes -join ' | '))
Reset-Case
Set-Origins -Steps $stepTimes -Foreground $ownerApp
$goodInput = Get-Content -LiteralPath $inputPath -Raw
Set-Content -LiteralPath $inputPath -Encoding UTF8 -Value '{"devices":['
$facts = New-Facts -Keys @((New-Key -K 'ArrowRight' -A 2100 -C 39), (New-Key -K 'MediaPlayPause' -A 2200 -C 179))
Assert-PageSilent -Step 'before-search'
Set-Content -LiteralPath $inputPath -Encoding UTF8 -Value $goodInput.TrimEnd()
$want = "before-search: the page saw keydown x2 [ArrowRight x1, MediaPlayPause x1; isTrusted 2; field 0; repeat 0; modifiers none] in step 9 x2 [foreground app netflix-dpad-check; product x1, device x1]; $device"
Report -Name 'keys-origin-key-map-unavailable' -Ok ($problems.Count -eq 1 -and $problems[0] -ceq $want -and @($notes | Where-Object { $_ -like 'page key origins: no key map of input.json: *' }).Count -eq 1) -Detail (($problems -join ' | ') + ' / ' + ($notes -join ' | '))

# The real Get-ForegroundTimeline maps the app's `foregroundChanged` entries (`ts`, `data.owner`, `data.appId`, as OrchestratorLoop writes them).
$runLines = @(
    '{"ts":"2026-11-15T10:00:00.250Z","level":"info","src":"app","msg":"foregroundChanged","data":{"owner":"app","appId":"netflix-dpad-check"}}',
    '{"ts":"2026-11-15T10:00:01.000Z","level":"info","src":"app","msg":"pageScreen","data":{"appId":"netflix-dpad-check"}}',
    '{"ts":"2026-11-15T10:00:02.500Z","level":"info","src":"app","msg":"foregroundChanged","data":{"owner":"shell","appId":null}}')
$fromLog = @(Get-ForegroundTimelineOfLog)
$ok = $runEntriesAsked -ceq '4242|foregroundChanged' -and $fromLog.Count -eq 2 -and $fromLog[0].at -eq $utcMs -and $fromLog[0].owner -ceq 'app' -and $fromLog[0].appId -ceq 'netflix-dpad-check' -and $fromLog[1].at -eq ($utcMs + 2250) -and $fromLog[1].owner -ceq 'shell' -and $fromLog[1].appId -ceq ''
Report -Name 'keys-foreground-timeline-from-log' -Ok $ok -Detail ("asked $runEntriesAsked, got " + ($fromLog | ConvertTo-Json -Compress))

# Modifier sets in the order they came, not sorted (Group-Object of PowerShell 7 sorts by name).
$sets = Get-KeysBreakdown -Keys @((New-Key -K 'Escape' -M 'shift'), (New-Key -K 'ArrowDown' -M 'alt'), (New-Key -K 'Escape' -M 'shift'))
Report -Name 'keys-modifiers-in-order' -Ok ($sets -ceq '[Escape x2, ArrowDown x1; isTrusted 3; field 0; repeat 0; modifiers shift x2, alt x1]') -Detail $sets

# The navigation names of Get-PageKeyOrigins are the recorder's `nav` (pinned to SWALLOWED_KEYS by check-recorder.test.ts), the space as `Space`.
$recorderNav = [regex]::Match((Get-FunctionText -Path $helpers -Name 'Install-Recorder'), "const nav=\[([^\]]*)\]").Groups[1].Value
$recorderNames = @([regex]::Matches($recorderNav, "'([^']*)'") | ForEach-Object { if ($_.Groups[1].Value -ceq ' ') { 'Space' } else { $_.Groups[1].Value } })
$originsNav = [regex]::Match((Get-FunctionText -Path $helpers -Name 'Get-PageKeyOrigins'), '\$nav = @\(([^)]*)\)').Groups[1].Value
$originsNames = @([regex]::Matches($originsNav, "'([^']*)'") | ForEach-Object { $_.Groups[1].Value })
Report -Name 'keys-nav-lists-agree' -Ok ($recorderNames.Count -gt 0 -and ($recorderNames -join ',') -ceq ($originsNames -join ',')) -Detail ("recorder $($recorderNames -join ','); origins $($originsNames -join ',')")

Reset-Case
$facts = New-Facts -Keys @()
Assert-PageSilent -Step 'before-search'
Report -Name 'page-silent' -Ok ($problems.Count -eq 0 -and $records.Count -eq 0) -Detail ($problems -join ' | ')

Remove-Item -LiteralPath $inputPath -ErrorAction SilentlyContinue
if ($BreakCase.Length -gt 0 -and $names -cnotcontains $BreakCase) { Report -Name "break-case $BreakCase" -Ok $false -Detail 'no case of that name' }
if ($failures -gt 0) { Write-Host "FAILED: $failures case(s)"; exit 1 }
Write-Host 'All title-step cases passed.'
exit 0
