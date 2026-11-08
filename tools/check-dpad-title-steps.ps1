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
foreach ($pair in @(@($helpers, 'Wait-RingBack'), @($helpers, 'Get-KeysBreakdown'), @($helpers, 'Assert-PageSilent'), @($browse, 'Assert-TitleStep'), @($browse, 'Assert-TitleWalk'))) {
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
function Note { param([string]$Text) }
function Problem { param([string]$Text) $problems.Add($Text) }
function Add-Jsonl { param($Record) $records.Add($Record) }
function Get-State {
    $script:readCount++
    if ($reads.Count -gt 1) { return $reads.Dequeue() }
    return $reads.Peek()
}
function Get-PageFacts { return $script:facts }

function Reset-Case {
    param([object[]]$States = @())
    $problems.Clear(); $records.Clear(); $reads.Clear(); $script:readCount = 0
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
function New-Key { param([string]$K, [bool]$T = $true, [bool]$F = $false, [string]$M = '', [bool]$R = $false) return [pscustomobject]@{ k = $K; t = $T; f = $F; m = $M; r = $R } }

$facts = [pscustomobject]@{ entries = 0; keydown = 24; keys = @(1..24 | ForEach-Object { New-Key -K 'ArrowRight' -R ($_ -gt 1) }) }
Assert-PageSilent -Step 'before-search'
$keysRecord = @($records | Where-Object { $_.stage -ceq 'page-keys' })
$want = 'before-search: the page saw keydown x24 [ArrowRight x24; isTrusted 24; field 0; repeat 23; modifiers none]'
Report -Name 'keys-breakdown' -Ok ($problems.Count -eq 1 -and $problems[0] -ceq $want -and $keysRecord.Count -eq 1 -and $keysRecord[0].step -ceq 'before-search' -and $keysRecord[0].keydown -eq 24 -and @($keysRecord[0].keys).Count -eq 24 -and $keysRecord[0].breakdown -ceq '[ArrowRight x24; isTrusted 24; field 0; repeat 23; modifiers none]') -Detail ($problems -join ' | ')

Reset-Case
$facts = [pscustomobject]@{ entries = 0; keydown = 2; keys = @((New-Key -K 'Escape'), (New-Key -K 'other' -T $false -F $true)) }
Assert-PageSilent -Step 'before-back-title'
Report -Name 'keys-mixed' -Ok ($problems.Count -eq 1 -and $problems[0] -ceq 'before-back-title: the page saw keydown x2 [Escape x1, other x1; isTrusted 1; field 1; repeat 0; modifiers none]') -Detail ($problems -join ' | ')

Reset-Case
$facts = [pscustomobject]@{ entries = 0; keydown = 2; keys = @((New-Key -K 'ArrowRight' -M 'alt'), (New-Key -K 'ArrowRight' -R $true)) }
Assert-PageSilent -Step 'before-search'
$sets = Get-KeysBreakdown -Keys @((New-Key -K 'ArrowDown' -M 'alt'), (New-Key -K 'ArrowDown' -M 'ctrl+shift'), (New-Key -K 'Enter'), (New-Key -K 'ArrowDown' -M 'ctrl+shift'))
$want = 'before-search: the page saw keydown x2 [ArrowRight x2; isTrusted 2; field 0; repeat 1; modifiers alt x1]'
Report -Name 'keys-modifiers-repeat' -Ok ($problems.Count -eq 1 -and $problems[0] -ceq $want -and $problems[0] -cnotmatch '\btrusted\b' -and $sets -ceq '[ArrowDown x3, Enter x1; isTrusted 4; field 0; repeat 0; modifiers alt x1, ctrl+shift x2]') -Detail (($problems -join ' | ') + ' / ' + $sets)

Reset-Case
$facts = [pscustomobject]@{ entries = 0; keydown = 0; keys = @() }
Assert-PageSilent -Step 'before-search'
Report -Name 'page-silent' -Ok ($problems.Count -eq 0 -and $records.Count -eq 0) -Detail ($problems -join ' | ')

if ($BreakCase.Length -gt 0 -and $names -cnotcontains $BreakCase) { Report -Name "break-case $BreakCase" -Ok $false -Detail 'no case of that name' }
if ($failures -gt 0) { Write-Host "FAILED: $failures case(s)"; exit 1 }
Write-Host 'All title-step cases passed.'
exit 0
