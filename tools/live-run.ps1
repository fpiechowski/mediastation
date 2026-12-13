<#
.SYNOPSIS
    Ticket 6.6 (AD-21, AD-22): the live run script. This ticket builds its core: the plan of invocations taken from tools/coverage-map.json, one run of
    each invocation, and the result of each map item judged from the STEP lines of the invocations in its `run`.

.DESCRIPTION
    The rules are in tools/live-run/plan.ps1 (pure functions; this script and its -SelfTest call the same ones):
      - One run per call (AD-22, "Jeden bieg na wywolanie"): the text of a `run` (trimmed, ordinal) is the invocation. Every item that names the same text shares
        one run of the check. The order is the order of the map. Only a `live-only` item puts an invocation in the plan; `desktop:*` items are of ticket 15.
      - Never a retry: the script does not run a call again for any result. A retry by reason is a decision of the Lead (AD-21).
      - Only the STEP lines of the invocations in the `run` of an item judge it; the exit code of a check is never read. The result is pass, fail, not-applicable
        or could-not-run, with the reason of the line for the last three. The reasons and the result of each come from tools/MediaStation.Checks.psm1.
      - A reason is required (AD-22, "Powod obowiazkowy"): NOT-APPLICABLE or COULD-NOT-RUN with no reason is `fail no-reason`.
      - A step with no STEP line in the invocation is `could-not-run no-step-line`. A line the module rejects, or two lines of one step in one invocation, is
        `fail bad-step-line`. A `run` the parser cannot split into a script path and constants is `fail bad-run` and does not start. These two reasons are
        new in this ticket; AD-22 names only no-step-line and no-reason.
      - A step that the call of the item did not select (`not-selected` in its `run`) is `fail not-selected`: the map names a call that cannot give the step. A
        not-selected line of another invocation of the same check does not touch the item.
      - An item with `needsPerson` is `not-applicable needs-person` and never waits for a person; an invocation whose items all have `needsPerson` does not run.
      - The field `excluded` (`DW-<n>`) of an item, the known red step (ticket 6.7, AD-22: the map owns the exclusion): a clean `STEP <step> FAIL` line of an invocation in the
        `run` of the item gives the result `excluded` with the reason `DW-<n>`, not `fail`. The check still prints PASS or FAIL; `excluded` is the result of the item, not of the line.
        PASS stays `pass`, the other results stay, and a fail with a reason (no-reason, bad-step-line, not-selected, bad-run) is an error of the check or of the map and stays `fail`.
        The rule of the field is Get-MapItemExclusion of tools/check-netflix-dpad/verdict.ps1 (the same one that check-netflix-dpad reads): only a `live-only` or `gap` item of
        a check step, and the whole step. A field with a problem is not applied. The rank is fail > could-not-run > excluded > not-applicable > pass.
      - An item with a list of `run` gets the worst result of the list: fail > could-not-run > excluded > not-applicable > pass; on a tie the first call of the list gives
        the reason and the evidence. A `covered` item with no `run` gets the worst result of the lines of the invocations of its check that are in the plan.
      - tools/live-run.config.json (schema 1) gives extra arguments for a script (`extraArguments`: { script, add[] }); the key of the invocation stays the text
        of the map. Today it has one row: -NonInteractive for tools/check-netflix-preflight.ps1 (DW-437).
    The result of an item never changes its `status` in the map (`MapStatus`).

    NOT in this ticket (later entries of epic-zywy-bieg-raz-na-epike): run.jsonl, report.json, the LIVE-RUN line and the retention (8),
    the idle check and the LL hook (11), foreground.lock and MS_FOREGROUND_LOCK_OWNER (12), the L5 sources (15), the gate mutex (16), the refusal on
    `live_run = false`, the worktree of the run and the time limit of a call (17). Without -SelfTest and -ShowPlan the script starts nothing and exits 2.

    -SelfTest runs every row of the I/O matrix of the ticket on a fake map, a fake config and fake checks in a temp folder (no app, no Edge, no Netflix, no
    file under %LOCALAPPDATA%\MediaStation), prints `CASE PASS|FAIL <case>` lines (Write-CaseResult) and `SELFTEST PASS|FAIL: <n> cases`, exit 0 or 1.
    For each of the rules no-reason, worst-of-list, not-selected and excluded it also runs itself as a child with -BreakRule: the rule turned wrong must give exit 1.

.PARAMETER SelfTest
    Run the cases and exit.

.PARAMETER ShowPlan
    Read the map and the config, print one `PLAN RUN <script> <arguments>`, `PLAN SKIP needs-person <run>` or `PLAN BAD-RUN <run>` line per invocation in the order
    of the plan, then `PLAN invocations=<n> run=<a> skip=<b> bad=<c>`. Nothing is started. Exit 0.

.PARAMETER BreakRule
    Test only (with -SelfTest): one rule turned wrong, to prove that its case gives exit 1: no-reason, worst-of-list, not-selected or excluded.

.PARAMETER MapPath
    The coverage map (default: tools/coverage-map.json under -Root).

.PARAMETER ConfigPath
    The config (default: tools/live-run.config.json under -Root).

.PARAMETER Root
    The folder that holds `tools/` (default: the folder above this script). The invocations start `<Root>\<script path of the run>`.

.EXAMPLE
    pwsh -NoProfile -File tools/live-run.ps1 -ShowPlan

.EXAMPLE
    powershell -NoProfile -ExecutionPolicy Bypass -File tools/live-run.ps1 -SelfTest
#>
param(
    [switch]$SelfTest,
    [switch]$ShowPlan,
    [ValidateSet('', 'no-reason', 'worst-of-list', 'not-selected', 'excluded')][string]$BreakRule = '',
    [string]$MapPath = '',
    [string]$ConfigPath = '',
    [string]$Root = ''
)

$ErrorActionPreference = 'Stop'
Import-Module (Join-Path $PSScriptRoot 'MediaStation.Checks.psm1') -Force -DisableNameChecking
. (Join-Path $PSScriptRoot 'live-run\plan.ps1')
# The one rule of the `excluded` field of a map item (ticket 6.7, AD-22), shared with tools/check-netflix-dpad.ps1: only its functions are used here.
. (Join-Path $PSScriptRoot 'check-netflix-dpad\verdict.ps1')
$script:LiveRunBrokenRule = $BreakRule
if ($Root -eq '') { $Root = Split-Path -Parent $PSScriptRoot }
if ($MapPath -eq '') { $MapPath = Join-Path $Root 'tools\coverage-map.json' }
if ($ConfigPath -eq '') { $ConfigPath = Join-Path $Root 'tools\live-run.config.json' }

function Read-LiveRunMap {
    # The items of the coverage map (tools/coverage-map.schema.md), in the order of the file.
    param([string]$Path)
    $map = [System.IO.File]::ReadAllText($Path) | ConvertFrom-Json
    if ($map.schemaVersion -ne 1 -or $null -eq $map.items) { throw "live-run: $Path has schemaVersion '$($map.schemaVersion)' or no items, expected 1 and a list" }
    return @($map.items)
}

function Read-LiveRunConfig {
    # The `extraArguments` rows of tools/live-run.config.json. A missing file is no row; another schema version is an error.
    param([string]$Path)
    if (-not (Test-Path -LiteralPath $Path -PathType Leaf)) { return @() }
    $config = [System.IO.File]::ReadAllText($Path) | ConvertFrom-Json
    if ($config.schemaVersion -ne 1) { throw "live-run: $Path has schemaVersion '$($config.schemaVersion)', expected 1" }
    return @($config.extraArguments)
}

function Get-LiveRunPlanLines {
    # The -ShowPlan lines of a plan.
    param($Plan)
    $lines = New-Object System.Collections.Generic.List[string]
    foreach ($invocation in $Plan.Invocations) {
        if ($invocation.Runs) { $lines.Add('PLAN RUN ' + ((@($invocation.Script) + @($invocation.Arguments)) -join ' ')) }
        elseif ($invocation.SkipReason -ceq 'bad-run') { $lines.Add('PLAN BAD-RUN ' + $invocation.Key) }
        else { $lines.Add('PLAN SKIP needs-person ' + $invocation.Key) }
    }
    $lines.Add(('PLAN invocations={0} run={1} skip={2} bad={3}' -f $Plan.Count, $Plan.Run, $Plan.Skip, $Plan.Bad))
    return $lines.ToArray()
}

function Get-LiveRunDefaultInvoker {
    # The seam of the run: a child process of the same edition, `-NoProfile -NonInteractive -ExecutionPolicy Bypass -File <script> <arguments>`.
    # Returns the lines of its output (stdout and stderr), with no carriage return. The exit code is not returned: it never judges an item.
    return {
        param([string]$ScriptPath, [string[]]$Arguments)
        $hostPath = (Get-Process -Id $PID).Path
        $saved = $ErrorActionPreference
        $ErrorActionPreference = 'Continue'
        try { return @(& $hostPath -NoProfile -NonInteractive -ExecutionPolicy Bypass -File $ScriptPath @Arguments 2>&1 | ForEach-Object { ([string]$_).TrimEnd("`r") }) }
        finally { $ErrorActionPreference = $saved }
    }
}

function Invoke-LiveRunPlan {
    # Runs each invocation that `Runs`, once, in plan order, through -Invoker (a script block taking the full script path and the argument list and returning
    # lines). Returns a dictionary: the key of the invocation -> its lines. There is no retry and no limit of time here (entry 17).
    param($Plan, [string]$Root, [scriptblock]$Invoker = $(Get-LiveRunDefaultInvoker))
    $output = New-Object 'System.Collections.Specialized.OrderedDictionary'
    foreach ($invocation in $Plan.Invocations) {
        if (-not $invocation.Runs) { continue }
        $scriptPath = Join-Path $Root ($invocation.Script -replace '/', '\')
        $output[$invocation.Key] = @(& $Invoker $scriptPath ([string[]]@($invocation.Arguments)))
    }
    return $output
}

# --- -SelfTest ---

function Add-LiveRunCase {
    param([string]$Name, [bool]$Ok, [string]$Detail = '')
    $script:caseCount++
    if ($Ok) { Write-CaseResult -Name $Name -Result PASS -Ledger $script:caseLedger }
    else { $script:caseFailed++; Write-CaseResult -Name $Name -Result FAIL -Detail $Detail -Ledger $script:caseLedger }
}

function New-FakeItem {
    param([string]$Id, [string]$Status = 'live-only', $Run = $null, [bool]$NeedsPerson = $false, $Excluded = $null)
    $item = [ordered]@{ id = $Id; status = $Status }
    if ($null -ne $Run) { $item['run'] = $Run }
    if ($NeedsPerson) { $item['needsPerson'] = $true }
    if ($null -ne $Excluded) { $item['excluded'] = $Excluded }
    return [pscustomobject]$item
}

function Get-FakeResults {
    # The plan and the results of fake items for lines given in memory: -Lines is a hashtable, run text -> lines.
    param([object[]]$Items, [hashtable]$Lines = @{}, [object[]]$Extra = @())
    $plan = Get-LiveRunPlan -Items $Items -ExtraArguments $Extra
    $output = New-Object 'System.Collections.Specialized.OrderedDictionary'
    foreach ($key in $Lines.Keys) { $output[$key] = @($Lines[$key]) }
    $byId = @{}
    foreach ($result in @(Get-LiveRunItemResults -Items $Items -Plan $plan -Output $output)) { $byId[$result.Id] = $result }
    return [pscustomobject]@{ Plan = $plan; ById = $byId }
}

function Test-FakeResult {
    # $true when the item has the result (and the reason, when -Reason is given; '' means no reason).
    param($Fake, [string]$Id, [string]$Result, [string]$Reason = '')
    if (-not $Fake.ById.ContainsKey($Id)) { return $false }
    $found = $Fake.ById[$Id]
    return ($found.Result -ceq $Result -and $found.Reason -ceq $Reason)
}

function Format-FakeResults {
    param($Fake)
    return (@($Fake.ById.Keys | Sort-Object | ForEach-Object { $r = $Fake.ById[$_]; "$_=$($r.Result) $($r.Reason)".TrimEnd() }) -join '; ')
}

function Invoke-LiveRunChild {
    # This script as a child of the same edition. Returns Code and Lines (stdout and stderr).
    param([string[]]$Arguments)
    $saved = $ErrorActionPreference
    $ErrorActionPreference = 'Continue'
    try {
        $lines = @(& (Get-Process -Id $PID).Path -NoProfile -NonInteractive -ExecutionPolicy Bypass -File $PSCommandPath @Arguments 2>&1 | ForEach-Object { ([string]$_).TrimEnd("`r") })
        return [pscustomobject]@{ Code = $LASTEXITCODE; Lines = $lines }
    }
    finally { $ErrorActionPreference = $saved }
}

function Read-FakeCount {
    param([string]$Path)
    if (-not (Test-Path -LiteralPath $Path)) { return @() }
    return @(Get-Content -LiteralPath $Path)
}

function Invoke-RuleCases {
    # The rules of plan.ps1 on lines in memory: no process starts. -BreakRule leaves these cases and only these.
    $a = 'tools/check-fake-a.ps1'
    $b = 'tools/check-fake-b.ps1'
    $c = 'tools/check-fake-c.ps1'
    $d = 'tools/check-fake-d.ps1'

    # The parser of a `run`: one command, a script path and constants.
    $good = @{
        'tools/check-a.ps1' = @()
        'tools/check-netflix-dpad.ps1 -EpisodePrompts -IntroEpisodeId 1' = @('-EpisodePrompts', '-IntroEpisodeId', '1')
        '  tools/check-osk-netflix.ps1 -Target foreground -ForegroundApp moonlight ' = @('-Target', 'foreground', '-ForegroundApp', 'moonlight')
        'tools/check-release-package.ps1 -Version 0.0.0-test.1' = @('-Version', '0.0.0-test.1')
        'tools/check-a.ps1 -Flag:$true' = $null
    }
    $parseWrong = New-Object System.Collections.Generic.List[string]
    foreach ($text in $good.Keys) {
        $parsed = ConvertTo-LiveRunInvocation -Run $text
        if ($null -eq $good[$text]) { if ($parsed.Ok) { $parseWrong.Add("accepted: $text") } }
        elseif (-not $parsed.Ok -or ($parsed.Tokens -join '|') -cne ($good[$text] -join '|') -or $parsed.Key -cne $text.Trim()) { $parseWrong.Add("not split: $text [$($parsed.Problem)]") }
    }
    Add-LiveRunCase 'run-parser-splits-script-and-arguments' ($parseWrong.Count -eq 0) ($parseWrong -join "`n")
    $badTexts = @('$x', 'tools/check-a.ps1; tools/check-b.ps1', 'tools/check-a.ps1 | Out-Null', 'tools/check-a.ps1 $env:X', 'tools/check-a.ps1 -X (Get-Date)', 'Invoke-Expression ''tools/check-a.ps1''',
        '& tools/check-a.ps1', 'tools/check-a.ps1 > out.txt', '../tools/check-a.ps1', 'tools/sub/check-a.ps1', 'tools/check-a.ps1 -List a,b', 'tools/check-a.ps1 "two words"', '', '   ', 'tools/check-a.ps1 -X "unterminated',
        'dotnet test MediaStation.slnx')
    $badAccepted = @($badTexts | Where-Object { (ConvertTo-LiveRunInvocation -Run $_).Ok })
    Add-LiveRunCase 'run-parser-refuses-what-is-not-a-plain-call' ($badAccepted.Count -eq 0) ("accepted: " + ($badAccepted -join ' | '))

    # Plan.
    $items = @((New-FakeItem 'check-fake-a#1' -Run $a), (New-FakeItem 'check-fake-a#2' -Run $a), (New-FakeItem 'check-fake-a#3' -Run "  $a  "))
    $plan = Get-LiveRunPlan -Items $items
    Add-LiveRunCase 'plan-one-invocation-for-three-items' ($plan.Count -eq 1 -and $plan.Run -eq 1 -and $plan.Invocations[0].ItemIds.Count -eq 3 -and $plan.Invocations[0].Key -ceq $a) "count $($plan.Count), items $(if ($plan.Count -gt 0) { $plan.Invocations[0].ItemIds.Count })"
    $planOther = Get-LiveRunPlan -Items @((New-FakeItem 'check-fake-a#1' -Run $a), (New-FakeItem 'check-fake-a#2' -Run "$a -X"), (New-FakeItem 'check-fake-a#3' -Run "$a -x"))
    Add-LiveRunCase 'plan-another-text-is-another-invocation' ($planOther.Count -eq 3) "count $($planOther.Count), expected 3"
    $planOrder = Get-LiveRunPlan -Items @((New-FakeItem 'x#1' -Run $a), (New-FakeItem 'x#2' -Run $b), (New-FakeItem 'x#3' -Run $a), (New-FakeItem 'x#4' -Run $c), (New-FakeItem 'x#5' -Run @($c, $d)))
    Add-LiveRunCase 'plan-order-of-the-map' (($planOrder.Invocations.Key -join ',') -ceq "$a,$b,$c,$d") "order [$($planOrder.Invocations.Key -join ',')]"
    $planUnsorted = Get-LiveRunPlan -Items @((New-FakeItem 'x#1' -Run $d), (New-FakeItem 'x#2' -Run @($b, $a)))
    Add-LiveRunCase 'plan-order-is-first-appearance-not-sorted' (($planUnsorted.Invocations.Key -join ',') -ceq "$d,$b,$a") "order [$($planUnsorted.Invocations.Key -join ',')]"
    $planCovered = Get-LiveRunPlan -Items @((New-FakeItem 'x#1' -Status 'covered' -Run $a), (New-FakeItem 'x#2' -Run $b))
    Add-LiveRunCase 'plan-covered-only-run-is-not-in-the-plan' ($planCovered.Count -eq 1 -and $planCovered.Invocations[0].Key -ceq $b) "keys [$($planCovered.Invocations.Key -join ',')]"
    $planGap = Get-LiveRunPlan -Items @((New-FakeItem 'x#1' -Status 'gap' -Run $a), (New-FakeItem 'x#2' -Status 'covered' -Run $b))
    Add-LiveRunCase 'plan-gap-item-puts-an-invocation-in-the-plan' ($planGap.Count -eq 1 -and $planGap.Invocations[0].Key -ceq $a) "keys [$($planGap.Invocations.Key -join ',')]"
    $planDesktop = Get-LiveRunPlan -Items @((New-FakeItem 'desktop:Some.Test' -Run 'dotnet test x'), (New-FakeItem 'x#1' -Run $a))
    Add-LiveRunCase 'plan-desktop-items-are-not-of-this-ticket' ($planDesktop.Count -eq 1 -and $planDesktop.Run -eq 1) "count $($planDesktop.Count)"

    # needsPerson.
    $personItems = @((New-FakeItem 'check-fake-b#1' -Run $b -NeedsPerson $true), (New-FakeItem 'check-fake-b#2' -Run $b -NeedsPerson $true))
    $personFake = Get-FakeResults -Items $personItems
    Add-LiveRunCase 'needs-person-only-invocation-does-not-run' ($personFake.Plan.Count -eq 1 -and $personFake.Plan.Run -eq 0 -and $personFake.Plan.Skip -eq 1 -and $personFake.Plan.Invocations[0].SkipReason -ceq 'needs-person' -and (Test-FakeResult $personFake 'check-fake-b#1' 'not-applicable' 'needs-person') -and (Test-FakeResult $personFake 'check-fake-b#2' 'not-applicable' 'needs-person')) (Format-FakeResults $personFake)
    $mixed = Get-FakeResults -Items @((New-FakeItem 'check-fake-b#p' -Run $b -NeedsPerson $true), (New-FakeItem 'check-fake-b#1' -Run $b)) -Lines @{ $b = @('STEP p PASS', 'STEP 1 PASS') }
    Add-LiveRunCase 'needs-person-in-a-running-invocation' ($mixed.Plan.Run -eq 1 -and (Test-FakeResult $mixed 'check-fake-b#p' 'not-applicable' 'needs-person') -and (Test-FakeResult $mixed 'check-fake-b#1' 'pass')) (Format-FakeResults $mixed)

    # Extra arguments.
    $preflight = 'tools/check-netflix-preflight.ps1'
    $row = @([pscustomobject]@{ script = $preflight; add = @('-NonInteractive') })
    $extraPlan = Get-LiveRunPlan -Items @((New-FakeItem 'check-netflix-preflight#1' -Run $preflight), (New-FakeItem 'check-fake-a#1' -Run $a)) -ExtraArguments $row
    Add-LiveRunCase 'extra-arguments-are-added-and-the-key-stays' ($extraPlan.Invocations[0].Key -ceq $preflight -and ($extraPlan.Invocations[0].Arguments -join ' ') -ceq '-NonInteractive' -and $extraPlan.Invocations[1].Arguments.Count -eq 0) "arguments [$($extraPlan.Invocations[0].Arguments -join ' ')], other [$($extraPlan.Invocations[1].Arguments -join ' ')]"
    $twicePlan = Get-LiveRunPlan -Items @((New-FakeItem 'check-netflix-preflight#1' -Run "$preflight -NonInteractive"), (New-FakeItem 'check-netflix-preflight#2' -Run "$preflight -nonInteractive:1")) -ExtraArguments $row
    Add-LiveRunCase 'extra-argument-already-present-is-not-added-twice' (($twicePlan.Invocations[0].Arguments -join ' ') -ceq '-NonInteractive' -and ($twicePlan.Invocations[1].Arguments -join ' ') -ceq '-nonInteractive:1') "arguments [$($twicePlan.Invocations[0].Arguments -join ' ')], second [$($twicePlan.Invocations[1].Arguments -join ' ')]"
    $realRows = Read-LiveRunConfig -Path $script:ConfigPath
    $realPlan = Get-LiveRunPlan -Items @((New-FakeItem 'check-netflix-preflight#1' -Run $preflight)) -ExtraArguments $realRows
    Add-LiveRunCase 'extra-arguments-real-config-row-for-preflight' ($realPlan.Invocations[0].Arguments -ccontains '-NonInteractive') "arguments [$($realPlan.Invocations[0].Arguments -join ' ')]"
    $emptyAddPlan = Get-LiveRunPlan -Items @((New-FakeItem 'check-netflix-preflight#1' -Run $preflight)) -ExtraArguments @([pscustomobject]@{ script = $preflight; add = @($null, '', '-NonInteractive') }, [pscustomobject]@{ script = $preflight })
    Add-LiveRunCase 'extra-argument-empty-add-is-skipped' (($emptyAddPlan.Invocations[0].Arguments -join '|') -ceq '-NonInteractive') "arguments [$($emptyAddPlan.Invocations[0].Arguments -join '|')]"
    $realItems = @(Read-LiveRunMap -Path $script:MapPath)
    $realMapPlan = Get-LiveRunPlan -Items $realItems -ExtraArguments $realRows
    $inRealPlan = @{}
    foreach ($invocation in $realMapPlan.Invocations) { foreach ($id in $invocation.ItemIds) { $inRealPlan[$id] = $true } }
    $notPlanned = @($realItems | Where-Object { ([string]$_.id).StartsWith('desktop:', [StringComparison]::Ordinal) -eq $false -and ([string]$_.status -ceq 'live-only' -or [string]$_.status -ceq 'gap') -and -not $inRealPlan.ContainsKey([string]$_.id) })
    $desktopPlanned = @($realItems | Where-Object { ([string]$_.id).StartsWith('desktop:', [StringComparison]::Ordinal) -and $inRealPlan.ContainsKey([string]$_.id) })
    $noScript = @($realMapPlan.Invocations | Where-Object { $_.Script.Length -eq 0 -and $_.SkipReason -cne 'bad-run' })
    Add-LiveRunCase 'plan-real-map-has-no-bad-run-and-no-unplanned-item' ($realMapPlan.Count -gt 0 -and $realMapPlan.Bad -eq 0 -and $notPlanned.Count -eq 0 -and $desktopPlanned.Count -eq 0 -and $noScript.Count -eq 0) "invocations $($realMapPlan.Count), bad $($realMapPlan.Bad), live-only or gap items not in the plan [$(($notPlanned | ForEach-Object { $_.id }) -join ',')], desktop items in the plan $($desktopPlanned.Count)"
    $noRowPlan = Get-LiveRunPlan -Items @((New-FakeItem 'check-netflix-preflight#1' -Run $preflight)) -ExtraArguments @()
    Add-LiveRunCase 'extra-arguments-none-without-a-row' ($noRowPlan.Invocations[0].Arguments.Count -eq 0) "arguments [$($noRowPlan.Invocations[0].Arguments -join ' ')]"

    # Lines of one invocation.
    $lineItems = @((New-FakeItem 'check-fake-a#3' -Run $a), (New-FakeItem 'check-fake-a#4' -Run $a), (New-FakeItem 'check-fake-a#5' -Run $a), (New-FakeItem 'check-fake-a#6' -Run $a), (New-FakeItem 'check-fake-a#7' -Run $a), (New-FakeItem 'check-fake-a#9' -Run $a))
    $lineFake = Get-FakeResults -Items $lineItems -Lines @{ $a = @('noise', 'STEP 3 PASS', 'STEP 4 FAIL', 'STEP 5 NOT-APPLICABLE no-content', 'STEP 6 COULD-NOT-RUN foreground-refused', 'STEP 7 COULD-NOT-RUN no-build', 'STEP 9 NOT-APPLICABLE no-hardware:moonlight') }
    Add-LiveRunCase 'line-pass-and-fail-have-no-reason' ((Test-FakeResult $lineFake 'check-fake-a#3' 'pass') -and (Test-FakeResult $lineFake 'check-fake-a#4' 'fail')) (Format-FakeResults $lineFake)
    Add-LiveRunCase 'line-reasons-of-the-module' ((Test-FakeResult $lineFake 'check-fake-a#5' 'not-applicable' 'no-content') -and (Test-FakeResult $lineFake 'check-fake-a#6' 'could-not-run' 'foreground-refused') -and (Test-FakeResult $lineFake 'check-fake-a#7' 'could-not-run' 'no-build') -and (Test-FakeResult $lineFake 'check-fake-a#9' 'not-applicable' 'no-hardware:moonlight')) (Format-FakeResults $lineFake)
    Add-LiveRunCase 'line-map-status-does-not-change' ((@($lineFake.ById.Values | Where-Object { $_.MapStatus -cne 'live-only' }).Count -eq 0)) (Format-FakeResults $lineFake)
    Add-LiveRunCase 'line-evidence-names-the-invocation-and-the-line' ($lineFake.ById['check-fake-a#4'].Evidence -ceq "${a}: STEP 4 FAIL") "evidence [$($lineFake.ById['check-fake-a#4'].Evidence)]"
    $none = Get-FakeResults -Items @((New-FakeItem 'check-fake-a#1' -Run $a), (New-FakeItem 'check-fake-gone#1' -Run 'tools/check-fake-gone.ps1')) -Lines @{ $a = @('STEP 2 PASS', 'step 1 PASS') }
    Add-LiveRunCase 'no-step-line' ((Test-FakeResult $none 'check-fake-a#1' 'could-not-run' 'no-step-line') -and (Test-FakeResult $none 'check-fake-gone#1' 'could-not-run' 'no-step-line')) (Format-FakeResults $none)
    $noReason = Get-FakeResults -Items @((New-FakeItem 'check-fake-a#8' -Run $a), (New-FakeItem 'check-fake-a#10' -Run $a)) -Lines @{ $a = @('STEP 8 NOT-APPLICABLE', 'STEP 10 COULD-NOT-RUN') }
    Add-LiveRunCase 'no-reason' ((Test-FakeResult $noReason 'check-fake-a#8' 'fail' 'no-reason') -and (Test-FakeResult $noReason 'check-fake-a#10' 'fail' 'no-reason')) (Format-FakeResults $noReason)
    $badLines = Get-FakeResults -Items @((New-FakeItem 'check-fake-a#1' -Run $a), (New-FakeItem 'check-fake-a#2' -Run $a), (New-FakeItem 'check-fake-a#3' -Run $a), (New-FakeItem 'check-fake-a#4' -Run $a), (New-FakeItem 'check-fake-a#5' -Run $a), (New-FakeItem 'check-fake-a#6' -Run $a)) -Lines @{ $a = @(
            'STEP 1 NOT-APPLICABLE dark-room', 'STEP 2 COULD-NOT-RUN no-content', 'STEP 3 PASS needs-person', 'STEP 4 PASS', 'STEP 4 PASS', 'STEP 5 FAIL extra field', 'STEP 6 pass') }
    Add-LiveRunCase 'bad-step-line' ((Test-FakeResult $badLines 'check-fake-a#1' 'fail' 'bad-step-line') -and (Test-FakeResult $badLines 'check-fake-a#2' 'fail' 'bad-step-line') -and (Test-FakeResult $badLines 'check-fake-a#3' 'fail' 'bad-step-line') -and (Test-FakeResult $badLines 'check-fake-a#4' 'fail' 'bad-step-line') -and (Test-FakeResult $badLines 'check-fake-a#5' 'fail' 'bad-step-line') -and (Test-FakeResult $badLines 'check-fake-a#6' 'fail' 'bad-step-line')) (Format-FakeResults $badLines)
    $badRun = Get-FakeResults -Items @((New-FakeItem 'check-fake-a#1' -Run 'tools/check-fake-a.ps1 $x'), (New-FakeItem 'check-fake-a#2' -Run 'tools/check-fake-a.ps1 $x'), (New-FakeItem 'check-fake-a#3' -Run 'tools/check-fake-a.ps1; tools/check-fake-b.ps1'), (New-FakeItem 'check-fake-a#4' -Run $a)) -Lines @{ $a = @('STEP 4 PASS') }
    Add-LiveRunCase 'bad-run' ($badRun.Plan.Bad -eq 2 -and $badRun.Plan.Run -eq 1 -and (Test-FakeResult $badRun 'check-fake-a#1' 'fail' 'bad-run') -and (Test-FakeResult $badRun 'check-fake-a#2' 'fail' 'bad-run') -and (Test-FakeResult $badRun 'check-fake-a#3' 'fail' 'bad-run') -and (Test-FakeResult $badRun 'check-fake-a#4' 'pass')) ((Format-FakeResults $badRun) + " bad $($badRun.Plan.Bad) run $($badRun.Plan.Run)")

    # Two run texts that differ only in case are two invocations all the way to the result (ordinal keys).
    $caseItems = @((New-FakeItem 'check-fake-a#1' -Run "$a -X"), (New-FakeItem 'check-fake-a#2' -Run "$a -x"))
    $casePlan = Get-LiveRunPlan -Items $caseItems
    $caseOutput = New-Object 'System.Collections.Specialized.OrderedDictionary'
    $caseOutput["$a -X"] = @('STEP 1 PASS', 'STEP 2 FAIL')
    $caseOutput["$a -x"] = @('STEP 1 FAIL', 'STEP 2 PASS')
    $caseResults = @(Get-LiveRunItemResults -Items $caseItems -Plan $casePlan -Output $caseOutput)
    Add-LiveRunCase 'item-results-keep-the-case-of-the-run-text' ($casePlan.Count -eq 2 -and $caseResults.Count -eq 2 -and $caseResults[0].Result -ceq 'pass' -and $caseResults[1].Result -ceq 'pass') "results [$(($caseResults | ForEach-Object { $_.Id + '=' + $_.Result }) -join ', ')]"

    # Lines outside the `run` of an item and lists.
    $outside = Get-FakeResults -Items @((New-FakeItem 'check-fake-a#1' -Run $a), (New-FakeItem 'check-fake-a#2' -Run "$a -Other")) -Lines @{ $a = @('STEP 1 PASS', 'STEP 2 FAIL'); "$a -Other" = @('STEP 1 FAIL', 'STEP 2 PASS') }
    Add-LiveRunCase 'lines-of-another-invocation-are-skipped' ((Test-FakeResult $outside 'check-fake-a#1' 'pass') -and (Test-FakeResult $outside 'check-fake-a#2' 'pass')) (Format-FakeResults $outside)
    $listItems = @((New-FakeItem 'check-fake-a#1' -Run @($a, $b)), (New-FakeItem 'check-fake-b#1' -Run $b))
    $worst = Get-FakeResults -Items $listItems -Lines @{ $a = @('STEP 1 PASS'); $b = @('STEP 1 COULD-NOT-RUN busy') }
    Add-LiveRunCase 'worst-of-list' ((Test-FakeResult $worst 'check-fake-a#1' 'could-not-run' 'busy') -and $worst.ById['check-fake-a#1'].Evidence -ceq "${b}: STEP 1 COULD-NOT-RUN busy") ((Format-FakeResults $worst) + " evidence [$($worst.ById['check-fake-a#1'].Evidence)]")
    $order = @(
        @(@('STEP 1 PASS', 'STEP 1 NOT-APPLICABLE no-content', 'STEP 1 COULD-NOT-RUN busy', 'STEP 1 FAIL'), 'fail'),
        @(@('STEP 1 PASS', 'STEP 1 NOT-APPLICABLE no-content', 'STEP 1 COULD-NOT-RUN busy'), 'could-not-run'),
        @(@('STEP 1 PASS', 'STEP 1 NOT-APPLICABLE no-content'), 'not-applicable'),
        @(@('STEP 1 PASS', 'STEP 1 PASS'), 'pass'))
    $orderWrong = New-Object System.Collections.Generic.List[string]
    foreach ($case in $order) {
        $runs = New-Object System.Collections.Generic.List[string]
        $lines = @{}
        for ($i = 0; $i -lt $case[0].Count; $i++) { $text = "tools/check-fake-l$i.ps1"; $runs.Add($text); $lines[$text] = @($case[0][$i]) }
        $fake = Get-FakeResults -Items @((New-FakeItem 'check-fake-l#1' -Run $runs.ToArray())) -Lines $lines
        if ($fake.ById['check-fake-l#1'].Result -cne $case[1]) { $orderWrong.Add("$($case[1]) expected, got $($fake.ById['check-fake-l#1'].Result)") }
    }
    Add-LiveRunCase 'worst-of-list-order-of-results' ($orderWrong.Count -eq 0) ($orderWrong -join '; ')
    $tie = Get-FakeResults -Items @((New-FakeItem 'check-fake-a#1' -Run @($a, $b))) -Lines @{ $a = @('STEP 1 COULD-NOT-RUN limit'); $b = @('STEP 1 COULD-NOT-RUN busy') }
    Add-LiveRunCase 'worst-of-list-tie-keeps-the-first-reason' (Test-FakeResult $tie 'check-fake-a#1' 'could-not-run' 'limit') (Format-FakeResults $tie)

    # not-selected.
    $notSelected = Get-FakeResults -Items @((New-FakeItem 'check-fake-a#3' -Run $a)) -Lines @{ $a = @('STEP 3 NOT-APPLICABLE not-selected') }
    Add-LiveRunCase 'not-selected-in-run' (Test-FakeResult $notSelected 'check-fake-a#3' 'fail' 'not-selected') (Format-FakeResults $notSelected)
    $notOutside = Get-FakeResults -Items @((New-FakeItem 'check-fake-a#3' -Run $a), (New-FakeItem 'check-fake-a#4' -Run "$a -Other")) -Lines @{ $a = @('STEP 3 PASS'); "$a -Other" = @('STEP 3 NOT-APPLICABLE not-selected', 'STEP 4 PASS') }
    Add-LiveRunCase 'not-selected-outside-the-run-of-the-item' ((Test-FakeResult $notOutside 'check-fake-a#3' 'pass') -and (Test-FakeResult $notOutside 'check-fake-a#4' 'pass')) (Format-FakeResults $notOutside)
    $dpad = 'tools/check-netflix-dpad.ps1'
    $dpadWith = "$dpad -EpisodePrompts -IntroEpisodeId 1"
    $dpadWithout = Get-FakeResults -Items @((New-FakeItem 'check-netflix-dpad#15' -Run $dpad), (New-FakeItem 'check-netflix-dpad#3' -Run $dpad)) -Lines @{ $dpad = @('STEP 15 NOT-APPLICABLE not-selected', 'STEP 3 PASS') }
    Add-LiveRunCase 'dpad-step-15-without-episode-prompts' ((Test-FakeResult $dpadWithout 'check-netflix-dpad#15' 'fail' 'not-selected') -and (Test-FakeResult $dpadWithout 'check-netflix-dpad#3' 'pass')) (Format-FakeResults $dpadWithout)
    $dpadFake = Get-FakeResults -Items @((New-FakeItem 'check-netflix-dpad#15' -Run $dpadWith), (New-FakeItem 'check-netflix-dpad#3' -Run $dpad)) -Lines @{ $dpadWith = @('STEP 15 PASS'); $dpad = @('STEP 15 NOT-APPLICABLE not-selected', 'STEP 3 PASS') }
    Add-LiveRunCase 'dpad-step-15-with-episode-prompts' ((Test-FakeResult $dpadFake 'check-netflix-dpad#15' 'pass') -and (Test-FakeResult $dpadFake 'check-netflix-dpad#3' 'pass')) (Format-FakeResults $dpadFake)

    # covered.
    $coveredWithRun = Get-FakeResults -Items @((New-FakeItem 'check-fake-a#1' -Run $a), (New-FakeItem 'check-fake-a#2' -Status 'covered' -Run $a)) -Lines @{ $a = @('STEP 1 PASS', 'STEP 2 NOT-APPLICABLE not-selected') }
    Add-LiveRunCase 'covered-with-run-is-judged-like-live-only' ((Test-FakeResult $coveredWithRun 'check-fake-a#2' 'fail' 'not-selected') -and $coveredWithRun.ById['check-fake-a#2'].MapStatus -ceq 'covered') (Format-FakeResults $coveredWithRun)
    $coveredNoRun = Get-FakeResults -Items @((New-FakeItem 'check-fake-a#1' -Run $a), (New-FakeItem 'check-fake-a#1b' -Run "$a -Other"), (New-FakeItem 'check-fake-a#2' -Status 'covered'), (New-FakeItem 'check-fake-a#3' -Status 'covered'), (New-FakeItem 'check-fake-a#4' -Status 'covered'), (New-FakeItem 'check-fake-a#5' -Status 'covered')) -Lines @{
        $a = @('STEP 2 PASS', 'STEP 3 NOT-APPLICABLE not-selected', 'STEP 4 PASS'); "$a -Other" = @('STEP 2 PASS', 'STEP 3 PASS', 'STEP 4 FAIL') }
    Add-LiveRunCase 'covered-without-run-takes-the-worst-line-of-the-check' ((Test-FakeResult $coveredNoRun 'check-fake-a#2' 'pass') -and (Test-FakeResult $coveredNoRun 'check-fake-a#3' 'pass') -and (Test-FakeResult $coveredNoRun 'check-fake-a#4' 'fail') -and (Test-FakeResult $coveredNoRun 'check-fake-a#5' 'could-not-run' 'no-step-line')) (Format-FakeResults $coveredNoRun)
    $coveredOnlyNotSelected = Get-FakeResults -Items @((New-FakeItem 'check-fake-a#1' -Run $a), (New-FakeItem 'check-fake-a#3' -Status 'covered')) -Lines @{ $a = @('STEP 3 NOT-APPLICABLE not-selected') }
    Add-LiveRunCase 'covered-without-run-only-not-selected-is-no-step-line' (Test-FakeResult $coveredOnlyNotSelected 'check-fake-a#3' 'could-not-run' 'no-step-line') (Format-FakeResults $coveredOnlyNotSelected)
    $coveredOutside = Get-FakeResults -Items @((New-FakeItem 'check-fake-a#1' -Run $a), (New-FakeItem 'check-fake-zz#all' -Status 'covered'), (New-FakeItem 'check-fake-zz#2' -Status 'covered' -Run 'tools/check-fake-zz.ps1')) -Lines @{ $a = @('STEP 1 PASS') }
    Add-LiveRunCase 'covered-outside-the-plan-has-no-result' (-not $coveredOutside.ById.ContainsKey('check-fake-zz#all') -and -not $coveredOutside.ById.ContainsKey('check-fake-zz#2') -and $coveredOutside.ById.Count -eq 1) (Format-FakeResults $coveredOutside)
    $desktop = Get-FakeResults -Items @((New-FakeItem 'desktop:Some.Test' -Run 'dotnet test x'), (New-FakeItem 'check-fake-a#1' -Run $a)) -Lines @{ $a = @('STEP 1 PASS') }
    Add-LiveRunCase 'desktop-items-have-no-result' ($desktop.ById.Count -eq 1 -and $desktop.ById.ContainsKey('check-fake-a#1')) (Format-FakeResults $desktop)

    # The `excluded` field of the map (ticket 6.7, AD-22): a known red step. The item has the run $a and `excluded` DW-94; the lines are those of the invocation.
    $excl = 'DW-94'
    $exFail = Get-FakeResults -Items @((New-FakeItem 'check-fake-a#5' -Run $a -Excluded $excl)) -Lines @{ $a = @('STEP 5 FAIL') }
    Add-LiveRunCase 'excluded-fail-is-excluded' ((Test-FakeResult $exFail 'check-fake-a#5' 'excluded' $excl) -and $exFail.ById['check-fake-a#5'].Evidence -ceq "${a}: STEP 5 FAIL (excluded DW-94)" -and $exFail.ById['check-fake-a#5'].MapStatus -ceq 'live-only') ((Format-FakeResults $exFail) + " evidence [$($exFail.ById['check-fake-a#5'].Evidence)]")
    $exMissing = Get-FakeResults -Items @((New-FakeItem 'check-fake-a#5' -Run $a)) -Lines @{ $a = @('STEP 5 FAIL') }
    Add-LiveRunCase 'excluded-missing-fail-is-fail' (Test-FakeResult $exMissing 'check-fake-a#5' 'fail') (Format-FakeResults $exMissing)
    $exPass = Get-FakeResults -Items @((New-FakeItem 'check-fake-a#5' -Run $a -Excluded $excl)) -Lines @{ $a = @('STEP 5 PASS') }
    Add-LiveRunCase 'excluded-pass-stays-pass' (Test-FakeResult $exPass 'check-fake-a#5' 'pass') (Format-FakeResults $exPass)
    $exOther = Get-FakeResults -Items @((New-FakeItem 'check-fake-a#5' -Run $a -Excluded $excl), (New-FakeItem 'check-fake-a#6' -Run $a -Excluded $excl), (New-FakeItem 'check-fake-a#7' -Run $a -Excluded $excl)) -Lines @{ $a = @('STEP 5 COULD-NOT-RUN busy', 'STEP 6 NOT-APPLICABLE needs-person') }
    Add-LiveRunCase 'excluded-other-results-stay' ((Test-FakeResult $exOther 'check-fake-a#5' 'could-not-run' 'busy') -and (Test-FakeResult $exOther 'check-fake-a#6' 'not-applicable' 'needs-person') -and (Test-FakeResult $exOther 'check-fake-a#7' 'could-not-run' 'no-step-line')) (Format-FakeResults $exOther)
    $exErrors = Get-FakeResults -Items @((New-FakeItem 'check-fake-a#5' -Run $a -Excluded $excl), (New-FakeItem 'check-fake-a#6' -Run $a -Excluded $excl), (New-FakeItem 'check-fake-a#7' -Run $a -Excluded $excl), (New-FakeItem 'check-fake-a#8' -Run 'tools/check-fake-a.ps1 $x' -Excluded $excl)) -Lines @{ $a = @('STEP 5 NOT-APPLICABLE', 'STEP 6 NOT-APPLICABLE not-selected', 'STEP 7 FAIL', 'STEP 7 FAIL') }
    Add-LiveRunCase 'excluded-check-errors-stay-fail' ((Test-FakeResult $exErrors 'check-fake-a#5' 'fail' 'no-reason') -and (Test-FakeResult $exErrors 'check-fake-a#6' 'fail' 'not-selected') -and (Test-FakeResult $exErrors 'check-fake-a#7' 'fail' 'bad-step-line') -and (Test-FakeResult $exErrors 'check-fake-a#8' 'fail' 'bad-run')) (Format-FakeResults $exErrors)
    $exCovered = Get-FakeResults -Items @((New-FakeItem 'check-fake-a#1' -Run $a), (New-FakeItem 'check-fake-a#5' -Status 'covered' -Run $a -Excluded $excl)) -Lines @{ $a = @('STEP 1 PASS', 'STEP 5 FAIL') }
    Add-LiveRunCase 'excluded-on-covered-is-not-applied' ((Test-FakeResult $exCovered 'check-fake-a#5' 'fail') -and $exCovered.ById['check-fake-a#5'].MapStatus -ceq 'covered') (Format-FakeResults $exCovered)
    $exBad = Get-FakeResults -Items @((New-FakeItem 'check-fake-a#5' -Run $a -Excluded '94'), (New-FakeItem 'check-fake-a#6' -Run $a -Excluded ''), (New-FakeItem 'check-fake-a#7' -Run $a -Excluded 'dw-94')) -Lines @{ $a = @('STEP 5 FAIL', 'STEP 6 FAIL', 'STEP 7 FAIL') }
    Add-LiveRunCase 'excluded-bad-dw-is-not-applied' ((Test-FakeResult $exBad 'check-fake-a#5' 'fail') -and (Test-FakeResult $exBad 'check-fake-a#6' 'fail') -and (Test-FakeResult $exBad 'check-fake-a#7' 'fail')) (Format-FakeResults $exBad)
    $exPerson = Get-FakeResults -Items @((New-FakeItem 'check-fake-a#5' -Run $a -NeedsPerson $true -Excluded $excl), (New-FakeItem 'check-fake-a#6' -Run $a)) -Lines @{ $a = @('STEP 5 FAIL', 'STEP 6 PASS') }
    Add-LiveRunCase 'excluded-with-needs-person' (Test-FakeResult $exPerson 'check-fake-a#5' 'not-applicable' 'needs-person') (Format-FakeResults $exPerson)
    $exListWrong = New-Object System.Collections.Generic.List[string]
    foreach ($listCase in @(
            @(@('STEP 5 FAIL'), @('STEP 5 PASS'), 'excluded', $excl),
            @(@('STEP 5 FAIL'), @('STEP 5 COULD-NOT-RUN busy'), 'could-not-run', 'busy'),
            @(@('STEP 5 FAIL'), @('STEP 5 NOT-APPLICABLE'), 'fail', 'no-reason'),
            @(@('STEP 5 PASS'), @('STEP 5 NOT-APPLICABLE no-content'), 'not-applicable', 'no-content'))) {
        $fake = Get-FakeResults -Items @((New-FakeItem 'check-fake-a#5' -Run @($a, $b) -Excluded $excl)) -Lines @{ $a = $listCase[0]; $b = $listCase[1] }
        if (-not (Test-FakeResult $fake 'check-fake-a#5' $listCase[2] $listCase[3])) { $exListWrong.Add("[$($listCase[0] -join ',')] + [$($listCase[1] -join ',')] expected $($listCase[2]) $($listCase[3]): $(Format-FakeResults $fake)") }
    }
    Add-LiveRunCase 'excluded-list-worst' ($exListWrong.Count -eq 0) ($exListWrong -join '; ')
    # The `excluded` of an invocation that did not fail the step, and the rank: excluded is worse than not-applicable and better than could-not-run.
    $exRank = Get-FakeResults -Items @((New-FakeItem 'check-fake-a#5' -Run @($a, $b) -Excluded $excl)) -Lines @{ $a = @('STEP 5 NOT-APPLICABLE no-content'); $b = @('STEP 5 FAIL') }
    Add-LiveRunCase 'excluded-rank-above-not-applicable' (Test-FakeResult $exRank 'check-fake-a#5' 'excluded' $excl) (Format-FakeResults $exRank)
    $exGap = Get-FakeResults -Items @((New-FakeItem 'check-fake-a#5' -Status 'gap' -Run $a -Excluded $excl)) -Lines @{ $a = @('STEP 5 FAIL') }
    Add-LiveRunCase 'excluded-on-gap-is-applied' ((Test-FakeResult $exGap 'check-fake-a#5' 'excluded' $excl) -and $exGap.ById['check-fake-a#5'].MapStatus -ceq 'gap') (Format-FakeResults $exGap)
    # An item with no `run` takes the lines of its check as they are: the field is not applied there (a live-only item with no run is an error of the map that the map test reports).
    $exNoRun = Get-FakeResults -Items @((New-FakeItem 'check-fake-a#1' -Run $a), (New-FakeItem 'check-fake-a#5' -Excluded $excl)) -Lines @{ $a = @('STEP 1 PASS', 'STEP 5 FAIL') }
    Add-LiveRunCase 'excluded-without-run-is-not-applied' (Test-FakeResult $exNoRun 'check-fake-a#5' 'fail') (Format-FakeResults $exNoRun)
}

function Invoke-ProcessCases {
    # The cases that start fake checks as child processes: a fake map, a fake config and fake checks in a temp folder; each fake check counts its calls.
    param([string]$Temp)
    $toolsDir = Join-Path $Temp 'tools'
    $counter = Join-Path $Temp 'count.txt'
    $fakes = [ordered]@{
        'check-fake-a.ps1' = "param()`r`nAdd-Content -LiteralPath `$env:LIVE_RUN_FAKE_COUNT -Value 'check-fake-a'`r`n'STEP 1 PASS'`r`n'STEP 2 FAIL'`r`n'STEP 3 NOT-APPLICABLE no-content'`r`nexit 0`r`n"
        'check-fake-b.ps1' = "param()`r`nAdd-Content -LiteralPath `$env:LIVE_RUN_FAKE_COUNT -Value 'check-fake-b'`r`n'STEP 1 PASS'`r`nexit 0`r`n"
        'check-fake-noreason.ps1' = "param()`r`nAdd-Content -LiteralPath `$env:LIVE_RUN_FAKE_COUNT -Value 'check-fake-noreason'`r`n'STEP 8 NOT-APPLICABLE'`r`n'STEP 9 COULD-NOT-RUN'`r`nexit 1`r`n"
        'check-netflix-preflight.ps1' = "param([switch]`$NonInteractive)`r`nAdd-Content -LiteralPath `$env:LIVE_RUN_FAKE_COUNT -Value ('check-netflix-preflight ' + (@(`$PSBoundParameters.Keys | Sort-Object) -join ' ')).Trim()`r`n'STEP 1 PASS'`r`n'STEP 2 FAIL'`r`n'STEP 3 COULD-NOT-RUN busy'`r`n'STEP 4 NOT-APPLICABLE no-content'`r`nif (`$NonInteractive) { 'STEP sound NOT-APPLICABLE needs-person' } else { 'STEP sound PASS' }`r`nexit 1`r`n"
    }
    [void](New-Item -ItemType Directory -Path $toolsDir -Force)
    foreach ($name in $fakes.Keys) { [System.IO.File]::WriteAllText((Join-Path $toolsDir $name), $fakes[$name]) }
    $savedCount = $env:LIVE_RUN_FAKE_COUNT
    $env:LIVE_RUN_FAKE_COUNT = $counter
    try {
        $a = 'tools/check-fake-a.ps1'
        $b = 'tools/check-fake-b.ps1'
        $noReasonRun = 'tools/check-fake-noreason.ps1'
        $preflight = 'tools/check-netflix-preflight.ps1'
        $rows = Read-LiveRunConfig -Path $script:ConfigPath
        $emptyRows = @(Read-LiveRunConfig -Path (Join-Path $Temp 'no-such-config.json'))

        # One run for three items; the exit code of the check is not read.
        $items = @((New-FakeItem 'check-fake-a#1' -Run $a), (New-FakeItem 'check-fake-a#2' -Run $a), (New-FakeItem 'check-fake-a#3' -Run $a))
        $plan = Get-LiveRunPlan -Items $items -ExtraArguments $emptyRows
        $output = Invoke-LiveRunPlan -Plan $plan -Root $Temp
        $count = @(Read-FakeCount -Path $counter)
        $byId = @{}
        foreach ($result in @(Get-LiveRunItemResults -Items $items -Plan $plan -Output $output)) { $byId[$result.Id] = $result }
        Add-LiveRunCase 'run-once-for-three-items' ($count.Count -eq 1 -and $byId['check-fake-a#1'].Result -ceq 'pass' -and $byId['check-fake-a#2'].Result -ceq 'fail' -and $byId['check-fake-a#3'].Reason -ceq 'no-content') "calls [$($count -join ',')], results $(($byId.Keys | Sort-Object | ForEach-Object { $byId[$_].Result }) -join ',')"

        # An invocation of needsPerson items only does not start.
        Remove-Item -LiteralPath $counter -Force -ErrorAction SilentlyContinue
        $personItems = @((New-FakeItem 'check-fake-b#1' -Run $b -NeedsPerson $true), (New-FakeItem 'check-fake-b#2' -Run $b -NeedsPerson $true))
        $personPlan = Get-LiveRunPlan -Items $personItems
        $personOutput = Invoke-LiveRunPlan -Plan $personPlan -Root $Temp
        $personResults = @(Get-LiveRunItemResults -Items $personItems -Plan $personPlan -Output $personOutput)
        Add-LiveRunCase 'needs-person-only-invocation-does-not-start' (@(Read-FakeCount -Path $counter).Count -eq 0 -and $personResults.Count -eq 2 -and @($personResults | Where-Object { $_.Result -ceq 'not-applicable' -and $_.Reason -ceq 'needs-person' }).Count -eq 2) "calls [$((Read-FakeCount -Path $counter) -join ',')], results $($personResults.Count)"

        # The preflight: -NonInteractive from the config row, the exit code 1 is not read, the sound step is needsPerson.
        Remove-Item -LiteralPath $counter -Force -ErrorAction SilentlyContinue
        $pfItems = @((New-FakeItem 'check-netflix-preflight#1' -Run $preflight), (New-FakeItem 'check-netflix-preflight#2' -Run $preflight), (New-FakeItem 'check-netflix-preflight#3' -Run $preflight), (New-FakeItem 'check-netflix-preflight#4' -Run $preflight), (New-FakeItem 'check-netflix-preflight#sound' -Run $preflight -NeedsPerson $true))
        $pfPlan = Get-LiveRunPlan -Items $pfItems -ExtraArguments $rows
        $pfOutput = Invoke-LiveRunPlan -Plan $pfPlan -Root $Temp
        $pfCount = @(Read-FakeCount -Path $counter)
        $pf = @{}
        foreach ($result in @(Get-LiveRunItemResults -Items $pfItems -Plan $pfPlan -Output $pfOutput)) { $pf[$result.Id] = $result }
        Add-LiveRunCase 'extra-argument-reaches-the-check' ($pfCount.Count -eq 1 -and $pfCount[0] -ceq 'check-netflix-preflight NonInteractive') "calls [$($pfCount -join ',')]"
        Add-LiveRunCase 'exit-code-of-the-check-is-not-read' ($pf['check-netflix-preflight#1'].Result -ceq 'pass' -and $pf['check-netflix-preflight#2'].Result -ceq 'fail' -and $pf['check-netflix-preflight#3'].Result -ceq 'could-not-run' -and $pf['check-netflix-preflight#3'].Reason -ceq 'busy' -and $pf['check-netflix-preflight#4'].Reason -ceq 'no-content' -and $pf['check-netflix-preflight#sound'].Result -ceq 'not-applicable' -and $pf['check-netflix-preflight#sound'].Reason -ceq 'needs-person') (($pf.Keys | Sort-Object | ForEach-Object { "$_=$($pf[$_].Result) $($pf[$_].Reason)" }) -join '; ')

        # Without a config row the check gets no extra argument.
        Remove-Item -LiteralPath $counter -Force -ErrorAction SilentlyContinue
        $bare = Get-LiveRunPlan -Items $pfItems -ExtraArguments $emptyRows
        [void](Invoke-LiveRunPlan -Plan $bare -Root $Temp)
        $bareCount = @(Read-FakeCount -Path $counter)
        Add-LiveRunCase 'no-extra-argument-without-a-config-row' ($bareCount.Count -eq 1 -and $bareCount[0] -ceq 'check-netflix-preflight') "calls [$($bareCount -join ',')]"

        # A line with no reason is a fail and the call is not repeated.
        Remove-Item -LiteralPath $counter -Force -ErrorAction SilentlyContinue
        $nrItems = @((New-FakeItem 'check-fake-noreason#8' -Run $noReasonRun), (New-FakeItem 'check-fake-noreason#9' -Run $noReasonRun))
        $nrPlan = Get-LiveRunPlan -Items $nrItems
        $nrOutput = Invoke-LiveRunPlan -Plan $nrPlan -Root $Temp
        $nrResults = @(Get-LiveRunItemResults -Items $nrItems -Plan $nrPlan -Output $nrOutput)
        Add-LiveRunCase 'no-reason-is-a-fail-and-no-retry' (@(Read-FakeCount -Path $counter).Count -eq 1 -and @($nrResults | Where-Object { $_.Result -ceq 'fail' -and $_.Reason -ceq 'no-reason' }).Count -eq 2) "calls $(@(Read-FakeCount -Path $counter).Count), results [$(($nrResults | ForEach-Object { "$($_.Result) $($_.Reason)" }) -join ', ')]"

        # A map or a config of another schema, or a map with no items, is refused (it is not an empty plan).
        $badMap = Join-Path $Temp 'bad-map.json'
        $badConfig = Join-Path $Temp 'bad-config.json'
        $refused = New-Object System.Collections.Generic.List[string]
        foreach ($case in @(@('{ "schemaVersion": 2, "items": [] }', 'map'), @('{ "schemaVersion": 1 }', 'map'), @('{ "schemaVersion": 2, "extraArguments": [] }', 'config'))) {
            [System.IO.File]::WriteAllText($(if ($case[1] -ceq 'map') { $badMap } else { $badConfig }), $case[0])
            $threw = $false
            try { if ($case[1] -ceq 'map') { [void](Read-LiveRunMap -Path $badMap) } else { [void](Read-LiveRunConfig -Path $badConfig) } } catch { $threw = $true }
            if (-not $threw) { $refused.Add("$($case[1]) $($case[0])") }
        }
        Add-LiveRunCase 'map-and-config-of-another-schema-are-refused' ($refused.Count -eq 0) ("read without an error: " + ($refused -join ' | '))

        # -ShowPlan and no switch run this script as a child on the fake map: nothing starts.
        $mapPath = Join-Path $Temp 'map.json'
        $configPath = Join-Path $Temp 'config.json'
        $mapJson = '{ "schemaVersion": 1, "items": [' +
            '{ "id": "check-fake-a#1", "status": "live-only", "run": "tools/check-fake-a.ps1" },' +
            '{ "id": "check-fake-a#2", "status": "live-only", "run": "tools/check-fake-a.ps1" },' +
            '{ "id": "check-netflix-preflight#1", "status": "live-only", "run": "tools/check-netflix-preflight.ps1" },' +
            '{ "id": "check-fake-b#1", "status": "live-only", "run": "tools/check-fake-b.ps1", "needsPerson": true },' +
            '{ "id": "check-fake-c#1", "status": "live-only", "run": "tools/check-fake-c.ps1 $x" },' +
            '{ "id": "check-fake-a#3", "status": "covered", "tests": [ "selftest:x" ] },' +
            '{ "id": "desktop:Some.Test", "status": "live-only", "run": "dotnet test x" }' +
            '] }'
        [System.IO.File]::WriteAllText($mapPath, $mapJson)
        [System.IO.File]::WriteAllText($configPath, [System.IO.File]::ReadAllText($script:ConfigPath))
        Remove-Item -LiteralPath $counter -Force -ErrorAction SilentlyContinue
        $show = Invoke-LiveRunChild -Arguments @('-ShowPlan', '-MapPath', $mapPath, '-ConfigPath', $configPath, '-Root', $Temp)
        $expected = @('PLAN RUN tools/check-fake-a.ps1', 'PLAN RUN tools/check-netflix-preflight.ps1 -NonInteractive', 'PLAN SKIP needs-person tools/check-fake-b.ps1', 'PLAN BAD-RUN tools/check-fake-c.ps1 $x', 'PLAN invocations=4 run=2 skip=1 bad=1')
        Add-LiveRunCase 'show-plan-on-a-fake-map' ($show.Code -eq 0 -and ($show.Lines -join "`n") -ceq ($expected -join "`n") -and @(Read-FakeCount -Path $counter).Count -eq 0) "exit $($show.Code), lines [$($show.Lines -join ' | ')], calls $(@(Read-FakeCount -Path $counter).Count)"
        $bareRun = Invoke-LiveRunChild -Arguments @('-MapPath', $mapPath, '-ConfigPath', $configPath, '-Root', $Temp)
        Add-LiveRunCase 'no-switch-exit-2-and-nothing-starts' ($bareRun.Code -eq 2 -and ($bareRun.Lines -join "`n") -match 'built by entry 17' -and @(Read-FakeCount -Path $counter).Count -eq 0) "exit $($bareRun.Code), lines [$($bareRun.Lines -join ' | ')], calls $(@(Read-FakeCount -Path $counter).Count)"
    }
    finally { $env:LIVE_RUN_FAKE_COUNT = $savedCount }
}

function Invoke-BreakRuleCases {
    # The negative case of each rule: the child with -BreakRule runs the rule cases with that rule turned wrong; it must give exit 1 and a CASE FAIL line of the case of the rule.
    $expected = [ordered]@{ 'no-reason' = 'no-reason'; 'worst-of-list' = 'worst-of-list'; 'not-selected' = 'not-selected-in-run'; 'excluded' = 'excluded-fail-is-excluded' }
    foreach ($rule in $expected.Keys) {
        $child = Invoke-LiveRunChild -Arguments @('-SelfTest', '-BreakRule', $rule)
        $text = $child.Lines -join "`n"
        Add-LiveRunCase "break-rule-$rule-is-red" ($child.Code -eq 1 -and $text -match ('(?m)^CASE FAIL ' + [regex]::Escape($expected[$rule]) + '\s*$')) "exit $($child.Code), last lines [$((@($child.Lines | Select-Object -Last 6)) -join ' | ')]"
    }
}

function Invoke-LiveRunSelfTest {
    $script:caseLedger = New-Object 'System.Collections.Generic.HashSet[string]' ([System.StringComparer]::Ordinal)
    $script:caseCount = 0
    $script:caseFailed = 0
    Invoke-RuleCases
    if ($BreakRule -eq '') {
        $temp = Join-Path ([System.IO.Path]::GetTempPath()) ('live-run-selftest-' + [Guid]::NewGuid().ToString('N'))
        [void](New-Item -ItemType Directory -Path $temp -Force)
        try {
            Invoke-ProcessCases -Temp $temp
            Invoke-BreakRuleCases
        }
        finally { Remove-Item -LiteralPath $temp -Recurse -Force -ErrorAction SilentlyContinue }
    }
    if ($script:caseFailed -gt 0) { Write-Host ("SELFTEST FAIL: {0} of {1} cases" -f $script:caseFailed, $script:caseCount); return 1 }
    Write-Host ("SELFTEST PASS: {0} cases" -f $script:caseCount)
    return 0
}

if ($SelfTest) { exit (Invoke-LiveRunSelfTest) }
if ($ShowPlan) {
    $plan = Get-LiveRunPlan -Items @(Read-LiveRunMap -Path $MapPath) -ExtraArguments @(Read-LiveRunConfig -Path $ConfigPath)
    foreach ($line in @(Get-LiveRunPlanLines -Plan $plan)) { Write-Host $line }
    exit 0
}
Write-Host 'live-run: the live run is built by entry 17; use -SelfTest or -ShowPlan'
exit 2
