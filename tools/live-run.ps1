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

    The report (ticket 6.8, AD-22 "Raport"; the functions are in tools/live-run/report.ps1): the verdict is `red` (exit 1) with one `fail`, else `could-not-run` (exit 2) with one
      `could-not-run`, else `green` (exit 0); `not-applicable` and `excluded` do not block and a run with no item is green. A run writes `<report folder>\<runId>\run.jsonl` (JSON Lines,
      UTC) and `report.json` (the fields of AD-22), and its last line of output is `LIVE-RUN <verdict> <full path of report.json>`. At the start it deletes the run folders of the
      report folder that are older than 90 days (by the date in their name; `tree` and any other name stay). The report folder, the clock, the machine, the SHA and the call of a
      check are parameters of Invoke-LiveRunPipeline: tests give a temp folder and a fake clock. The default report folder, `%LOCALAPPDATA%\MediaStation\live-runs`, is set by the
      real path of entry 17.

    NOT in this ticket (later entries of epic-zywy-bieg-raz-na-epike): the idle check and the LL hook (11), foreground.lock and MS_FOREGROUND_LOCK_OWNER (12), the L5 sources (15),
    the gate mutex (16), the refusal on `live_run = false`, the worktree of the run and the time limit of a call (17). Without -SelfTest, -ShowPlan and -TestPipeline the script
    starts nothing and exits 2.

    -SelfTest runs every row of the I/O matrix of the ticket on a fake map, a fake config and fake checks in a temp folder (no app, no Edge, no Netflix, no
    file under %LOCALAPPDATA%\MediaStation), prints `CASE PASS|FAIL <case>` lines (Write-CaseResult) and `SELFTEST PASS|FAIL: <n> cases`, exit 0 or 1.
    For each of the rules no-reason, worst-of-list, not-selected, excluded, verdict, retention and report it also runs itself as a child with -BreakRule: the rule turned wrong must give exit 1.

.PARAMETER SelfTest
    Run the cases and exit.

.PARAMETER ShowPlan
    Read the map and the config, print one `PLAN RUN <script> <arguments>`, `PLAN SKIP needs-person <run>` or `PLAN BAD-RUN <run>` line per invocation in the order
    of the plan, then `PLAN invocations=<n> run=<a> skip=<b> bad=<c>`. Nothing is started. Exit 0.

.PARAMETER TestPipeline
    Test only: run the whole pipeline (Invoke-LiveRunPipeline) on -MapPath, -ConfigPath, -Root and -ReportRoot, with -Trigger and -Scope. It starts the checks of the map under
    -Root, so it first asks Get-LiveRunTestPipelineRefusal, on -Root and -ReportRoot resolved once by the PowerShell provider: it refuses (`live-run: -TestPipeline refused:
    <reason>` on the error stream, the last line `LIVE-RUN could-not-run none`, exit 2, nothing starts) a -Root that is the repository of this script or holds
    tools\live-run.ps1, tools\coverage-map.json or .git (another checkout or copy), an empty -ReportRoot, a -ReportRoot under the MediaStation folder of %LOCALAPPDATA%,
    of the known local application data folder or of AppData\Local in the real user profile, and -BreakRule. Exit code 0, 1 or 2 as the verdict; the last line of stdout is `LIVE-RUN <verdict> <path>`.

.PARAMETER ReportRoot
    The folder of the runs (-TestPipeline): the run writes `<ReportRoot>\<runId>\run.jsonl` and `report.json`, and the retention works in it. There is no default here.

.PARAMETER Trigger
    -TestPipeline: `epic`, `backlog`, `probe` or `measure`. Allowed pairs with -Scope: epic and epic-<slug>, backlog and backlog, probe and measure with no scope.

.PARAMETER Scope
    -TestPipeline: `epic-<slug>` or `backlog`; empty for `probe` and `measure`.

.PARAMETER BreakRule
    Test only (with -SelfTest): one rule turned wrong, to prove that its case gives exit 1: no-reason, worst-of-list, not-selected, excluded, verdict (a could-not-run gives green),
    verdict-excluded (an `excluded` result blocks), retention (nothing expires) or report (no `machine` field). -TestPipeline refuses it.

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
    [switch]$TestPipeline,
    [ValidateSet('', 'no-reason', 'worst-of-list', 'not-selected', 'excluded', 'verdict', 'verdict-excluded', 'retention', 'report')][string]$BreakRule = '',
    [string]$MapPath = '',
    [string]$ConfigPath = '',
    [string]$Root = '',
    [string]$ReportRoot = '',
    # No ValidateSet: a bad trigger must stop with `LIVE-RUN could-not-run none` and exit 2 (Test-LiveRunTriggerScope), not with a binding error and exit 1.
    [string]$Trigger = '',
    [string]$Scope = ''
)

$ErrorActionPreference = 'Stop'
Import-Module (Join-Path $PSScriptRoot 'MediaStation.Checks.psm1') -Force -DisableNameChecking
. (Join-Path $PSScriptRoot 'live-run\plan.ps1')
. (Join-Path $PSScriptRoot 'live-run\report.ps1')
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

    # The report (ticket 6.8, AD-22): the verdict, the exit code, report.json, the run id, the retention, the guard of -TestPipeline and the last line. All in memory.
    $rowOf = { param([string]$Id, [string]$Result, [string]$Reason = '') return [pscustomobject]@{ Id = $Id; MapStatus = 'live-only'; Result = $Result; Reason = $Reason; Evidence = "${a}: STEP $Id $Result" } }
    $verdictText = { param([object[]]$Rows) $v = Get-LiveRunVerdict -Results $Rows; return "$v/$(Get-LiveRunExitCode -Verdict $v)" }
    $greenText = & $verdictText @((& $rowOf 'a#1' 'pass'), (& $rowOf 'a#2' 'pass'))
    Add-LiveRunCase 'verdict-all-pass-is-green' ($greenText -ceq 'green/0') "got $greenText, expected green/0"
    $redText = & $verdictText @((& $rowOf 'a#1' 'pass'), (& $rowOf 'a#2' 'fail'))
    Add-LiveRunCase 'verdict-one-fail-is-red' ($redText -ceq 'red/1') "got $redText, expected red/1"
    $cnrText = & $verdictText @((& $rowOf 'a#1' 'pass'), (& $rowOf 'a#2' 'could-not-run' 'busy'))
    Add-LiveRunCase 'verdict-one-could-not-run' ($cnrText -ceq 'could-not-run/2') "got $cnrText, expected could-not-run/2"
    $naText = & $verdictText @((& $rowOf 'a#1' 'not-applicable' 'no-content'), (& $rowOf 'a#2' 'excluded' 'DW-94'))
    $naOnlyText = & $verdictText @((& $rowOf 'a#1' 'excluded' 'DW-94'))
    Add-LiveRunCase 'verdict-not-applicable-and-excluded-are-green' ($naText -ceq 'green/0' -and $naOnlyText -ceq 'green/0') "got $naText and $naOnlyText, expected green/0"
    $bothText = & $verdictText @((& $rowOf 'a#1' 'fail'), (& $rowOf 'a#2' 'could-not-run' 'busy'))
    $bothReverseText = & $verdictText @((& $rowOf 'a#2' 'could-not-run' 'busy'), (& $rowOf 'a#1' 'fail'))
    Add-LiveRunCase 'verdict-fail-beats-could-not-run' ($bothText -ceq 'red/1' -and $bothReverseText -ceq 'red/1') "got $bothText and $bothReverseText, expected red/1"
    $noneText = & $verdictText @()
    Add-LiveRunCase 'verdict-no-items-is-green' ($noneText -ceq 'green/0') "got $noneText, expected green/0"
    $unknownText = & $verdictText @((& $rowOf 'a#1' 'pass'), (& $rowOf 'a#2' 'maybe'))
    $emptyResultText = & $verdictText @((& $rowOf 'a#1' ''))
    $nullRowText = & $verdictText @((& $rowOf 'a#1' 'pass'), $null)
    Add-LiveRunCase 'verdict-unknown-result-is-could-not-run' ($unknownText -ceq 'could-not-run/2' -and $emptyResultText -ceq 'could-not-run/2' -and $nullRowText -ceq 'could-not-run/2') "got $unknownText, $emptyResultText and $nullRowText (a null row), expected could-not-run/2"
    $scriptWrong = New-Object System.Collections.Generic.List[string]
    foreach ($scriptCase in @(
            @('no-reason', 'tools/check-fake-a.ps1', @('STEP 8 NOT-APPLICABLE'), 'check-fake-a#8'),
            @('bad-step-line', 'tools/check-fake-a.ps1', @('STEP 4 PASS', 'STEP 4 PASS'), 'check-fake-a#4'),
            @('bad-run', 'tools/check-fake-a.ps1 $x', @('STEP 4 PASS'), 'check-fake-a#4'),
            @('not-selected', 'tools/check-fake-a.ps1', @('STEP 3 NOT-APPLICABLE not-selected'), 'check-fake-a#3'))) {
        $scriptFake = Get-FakeResults -Items @((New-FakeItem $scriptCase[3] -Run $scriptCase[1])) -Lines @{ $scriptCase[1] = $scriptCase[2] }
        $scriptText = & $verdictText @($scriptFake.ById.Values)
        if (-not (Test-FakeResult $scriptFake $scriptCase[3] 'fail' $scriptCase[0]) -or $scriptText -cne 'red/1') { $scriptWrong.Add("$($scriptCase[0]): $(Format-FakeResults $scriptFake) -> $scriptText") }
    }
    Add-LiveRunCase 'verdict-script-fail-reasons-are-red' ($scriptWrong.Count -eq 0) ($scriptWrong -join '; ')
    $codeWrong = New-Object System.Collections.Generic.List[string]
    foreach ($pair in @(@('green', 0), @('red', 1), @('could-not-run', 2))) { if ((Get-LiveRunExitCode -Verdict $pair[0]) -ne $pair[1]) { $codeWrong.Add("$($pair[0]) is not $($pair[1])") } }
    $unknownThrew = $false
    try { [void](Get-LiveRunExitCode -Verdict 'blue') } catch { $unknownThrew = $true }
    Add-LiveRunCase 'exit-code-of-each-verdict' ($codeWrong.Count -eq 0 -and $unknownThrew) (($codeWrong -join '; ') + $(if (-not $unknownThrew) { ' an unknown verdict did not throw' }))

    $machine = [pscustomobject]@{ computerName = 'ALDER'; board = 'B760 Pro RS/D4'; model = 'B760 Pro RS/D4' }
    $reportRows = @((& $rowOf 'check-fake-a#1' 'pass'), (& $rowOf 'check-fake-a#2' 'fail'), (& $rowOf 'check-fake-a#3' 'excluded' 'DW-1'))
    $reportOf = { param([object[]]$Rows, [string]$Trigger = 'probe', [string]$Scope = '') return (New-LiveRunReport -RunId '20261213T101500Z-3fa9c1' -Trigger $Trigger -Scope $Scope -Machine $machine -Sha $null -StartedAt '2026-12-13T10:15:00.000Z' -EndedAt '2026-12-13T10:15:04.120Z' -Verdict 'red' -Results $Rows) }
    $reportJson = (& $reportOf $reportRows) | ConvertTo-Json -Depth 8
    $reportParsed = $reportJson | ConvertFrom-Json
    $topNames = @($reportParsed.PSObject.Properties.Name) -join ','
    $itemNames = @($reportParsed.items[0].PSObject.Properties.Name) -join ','
    $reportWrong = New-Object System.Collections.Generic.List[string]
    if ($topNames -cne 'schemaVersion,runId,trigger,scope,machine,sha,startedAt,endedAt,verdict,items') { $reportWrong.Add("fields [$topNames]") }
    if ($itemNames -cne 'id,mapStatus,result,reason,evidence') { $reportWrong.Add("item fields [$itemNames]") }
    if ($reportParsed.schemaVersion -ne 1 -or $reportParsed.runId -cne '20261213T101500Z-3fa9c1' -or $reportParsed.trigger -cne 'probe' -or $reportParsed.verdict -cne 'red') { $reportWrong.Add('a plain field is wrong') }
    if ($null -ne $reportParsed.scope -or $null -ne $reportParsed.sha) { $reportWrong.Add('scope or sha is not null') }
    if (@($reportParsed.machine.PSObject.Properties.Name) -join ',' -cne 'computerName,board,model' -or $reportParsed.machine.computerName -cne 'ALDER') { $reportWrong.Add('machine is wrong') }
    if ($reportJson -cnotmatch '"startedAt":\s*"2026-12-13T10:15:00\.000Z"' -or $reportJson -cnotmatch '"endedAt":\s*"2026-12-13T10:15:04\.120Z"') { $reportWrong.Add('the times are not in the UTC text format') }
    if ($reportParsed.items.Count -ne 3 -or $null -ne $reportParsed.items[0].reason -or $null -ne $reportParsed.items[1].reason -or $reportParsed.items[2].reason -cne 'DW-1' -or $reportParsed.items[1].result -cne 'fail') { $reportWrong.Add('the items or their reasons are wrong') }
    elseif ($reportParsed.items[1].mapStatus -cne 'live-only' -or $reportParsed.items[1].evidence -cne "${a}: STEP check-fake-a#2 fail" -or $reportParsed.items[2].evidence -cne "${a}: STEP check-fake-a#3 excluded") { $reportWrong.Add('mapStatus or evidence of an item is lost') }
    $epicReport = (& $reportOf @((& $rowOf 'check-fake-a#1' 'pass')) 'epic' 'epic-fake') | ConvertTo-Json -Depth 8 | ConvertFrom-Json
    if ($epicReport.scope -cne 'epic-fake' -or $epicReport.items -isnot [System.Array] -or $epicReport.items.Count -ne 1) { $reportWrong.Add('one item is not an array or the scope is lost') }
    $emptyReport = (& $reportOf @()) | ConvertTo-Json -Depth 8 | ConvertFrom-Json
    if ($emptyReport.items -isnot [System.Array] -or $emptyReport.items.Count -ne 0) { $reportWrong.Add('no item is not an empty array') }
    Add-LiveRunCase 'report-has-all-ad22-fields' ($reportWrong.Count -eq 0) ($reportWrong -join '; ')

    $pairWrong = New-Object System.Collections.Generic.List[string]
    foreach ($good in @(@('epic', 'epic-fake'), @('epic', 'epic-a-b1'), @('backlog', 'backlog'), @('probe', ''), @('measure', ''), @('probe', $null))) {
        if (-not (Test-LiveRunTriggerScope -Trigger $good[0] -Scope $good[1])) { $pairWrong.Add("refused: $($good[0]) + $($good[1])") }
    }
    foreach ($bad in @(@('epic', ''), @('epic', 'backlog'), @('epic', 'epic-'), @('epic', 'Epic-x'), @('epic', 'epic--x'), @('epic', 'epic-x_y'), @('backlog', ''), @('backlog', 'epic-x'), @('probe', 'backlog'),
            @('measure', 'epic-x'), @('bogus', ''), @('', ''), @('EPIC', 'epic-x'))) {
        if (Test-LiveRunTriggerScope -Trigger $bad[0] -Scope $bad[1]) { $pairWrong.Add("accepted: $($bad[0]) + $($bad[1])") }
    }
    Add-LiveRunCase 'report-trigger-and-scope-pairs' ($pairWrong.Count -eq 0) ($pairWrong -join '; ')

    $clock = [datetime]::new(2026, 12, 13, 10, 15, 0, [System.DateTimeKind]::Utc)
    $ids = @(1..20 | ForEach-Object { New-LiveRunId -Now $clock })
    $idUnspecified = New-LiveRunId -Now ([datetime]::new(2026, 12, 13, 10, 15, 0))
    $idLocal = New-LiveRunId -Now ([datetime]::new(2026, 12, 13, 12, 15, 0, [System.DateTimeKind]::Utc).ToLocalTime())
    Add-LiveRunCase 'run-id-format' (@($ids | Where-Object { $_ -cnotmatch '^20261213T101500Z-[0-9a-f]{6}\z' }).Count -eq 0 -and @($ids | Select-Object -Unique).Count -gt 1 -and $idUnspecified -cmatch '^20261213T101500Z-[0-9a-f]{6}\z' -and $idLocal -cmatch '^20261213T121500Z-[0-9a-f]{6}\z') "ids [$($ids -join ',')], unspecified [$idUnspecified], local [$idLocal]"

    $nameAt = { param([datetime]$Time, [string]$Suffix = 'a1b2c3') return ($Time.ToString("yyyyMMdd'T'HHmmss'Z'", [System.Globalization.CultureInfo]::InvariantCulture) + '-' + $Suffix) }
    $older91 = & $nameAt $clock.AddDays(-91)
    $younger89 = & $nameAt $clock.AddDays(-89)
    $exact90 = & $nameAt $clock.AddDays(-90)
    $over90 = & $nameAt $clock.AddDays(-90).AddSeconds(-1)
    $today = & $nameAt $clock
    $names = @($older91, $younger89, $exact90, $over90, $today, 'tree', '20261345T101500Z-a1b2c3', '20250101T101500Z-A1B2C3', '20250101T101500Z-a1b2c', '20250101T101500Z', 'old-run', '')
    $expired = @(Get-LiveRunExpiredRuns -Names $names -Now $clock -Days 90)
    Add-LiveRunCase 'retention-selects-older-than-90-days' (($expired -join ',') -ceq "$older91,$over90") "expired [$($expired -join ',')], expected [$older91,$over90]"

    $fakeRepo = 'C:\fake\repo'
    $fakeLocal = 'C:\fake\Local'
    $guardWrong = New-Object System.Collections.Generic.List[string]
    foreach ($refuse in @(
            @('C:\fake\repo', 'C:\tmp\reports'), @('c:\FAKE\Repo\', 'C:\tmp\reports'), @('C:\fake\repo\\', 'C:\tmp\reports'), @('C:/fake/repo', 'C:\tmp\reports'), @('', 'C:\tmp\reports'),
            @('C:\tmp\root', ''), @('C:\tmp\root', '   '),
            @('C:\tmp\root', 'C:\fake\Local\MediaStation'), @('C:\tmp\root', 'c:\fake\local\mediastation\'), @('C:\tmp\root', 'C:\fake\Local\MediaStation\live-runs'), @('C:\tmp\root', 'C:\fake\Local\MediaStation\x\y'))) {
        if ((Get-LiveRunTestPipelineRefusal -Root $refuse[0] -ReportRoot $refuse[1] -RepoRoot $fakeRepo -LocalAppData $fakeLocal).Length -eq 0) { $guardWrong.Add("allowed: root [$($refuse[0])] report [$($refuse[1])]") }
    }
    if ((Get-LiveRunTestPipelineRefusal -Root 'C:\tmp\root' -ReportRoot 'C:\tmp\reports' -RepoRoot $fakeRepo -LocalAppData '').Length -eq 0) { $guardWrong.Add('allowed with no LOCALAPPDATA') }
    foreach ($allow in @(@('C:\tmp\root', 'C:\tmp\reports'), @('C:\fake\repo2', 'C:\tmp\reports'), @('C:\fake', 'C:\fake\Local\Temp\r'), @('C:\tmp\root', 'C:\fake\Local\MediaStationX'), @('C:\tmp\root', 'C:\fake\MediaStation\live-runs'))) {
        $reason = Get-LiveRunTestPipelineRefusal -Root $allow[0] -ReportRoot $allow[1] -RepoRoot $fakeRepo -LocalAppData $fakeLocal
        if ($reason.Length -gt 0) { $guardWrong.Add("refused: root [$($allow[0])] report [$($allow[1])]: $reason") }
    }
    Add-LiveRunCase 'test-pipeline-guard' ($guardWrong.Count -eq 0) ($guardWrong -join '; ')

    $lineWrong = New-Object System.Collections.Generic.List[string]
    if ((Format-LiveRunLine -Verdict 'green' -Path 'C:\r\x\report.json') -cne 'LIVE-RUN green C:\r\x\report.json') { $lineWrong.Add('green line') }
    if ((Format-LiveRunLine -Verdict 'red' -Path 'C:\r\x\report.json') -cne 'LIVE-RUN red C:\r\x\report.json') { $lineWrong.Add('red line') }
    if ((Format-LiveRunLine -Verdict 'could-not-run' -Path '') -cne 'LIVE-RUN could-not-run none') { $lineWrong.Add('line with no report') }
    $lineThrew = $false
    try { [void](Format-LiveRunLine -Verdict 'blue' -Path 'x') } catch { $lineThrew = $true }
    if (-not $lineThrew) { $lineWrong.Add('an unknown verdict did not throw') }
    Add-LiveRunCase 'live-run-line-format' ($lineWrong.Count -eq 0) ($lineWrong -join '; ')
}

function New-PipelineMap {
    # A fake map in the temp folder with the given items. Returns its path.
    param([string]$Temp, [string]$Name, [object[]]$Items)
    $path = Join-Path $Temp "$Name-map.json"
    [System.IO.File]::WriteAllText($path, ([ordered]@{ schemaVersion = 1; items = @($Items) } | ConvertTo-Json -Depth 8))
    return $path
}

function Invoke-PipelineChild {
    # -TestPipeline as a child on a fake map, with its own report folder in the temp folder (-ReportRoot overrides it). Returns Child, ReportRoot, Reports (the run folders it made).
    param([string]$Temp, [string]$Name, [object[]]$Items, [string]$Trigger = 'epic', [string]$Scope = 'epic-fake', [string]$ReportRoot = '')
    if ($ReportRoot -eq '') { $ReportRoot = Join-Path $Temp "reports-$Name" }
    $config = Join-Path $Temp 'pipeline-config.json'
    [System.IO.File]::WriteAllText($config, '{ "schemaVersion": 1, "extraArguments": [] }')
    $map = New-PipelineMap -Temp $Temp -Name $Name -Items $Items
    $arguments = New-Object System.Collections.Generic.List[string]
    foreach ($argument in @('-TestPipeline', '-MapPath', $map, '-ConfigPath', $config, '-Root', $Temp, '-ReportRoot', $ReportRoot)) { $arguments.Add($argument) }
    # An empty argument is dropped by a native call in Windows PowerShell 5.1, so an empty trigger or scope is not passed at all.
    if ($Trigger -ne '') { $arguments.Add('-Trigger'); $arguments.Add($Trigger) }
    if ($Scope -ne '') { $arguments.Add('-Scope'); $arguments.Add($Scope) }
    $child = Invoke-LiveRunChild -Arguments $arguments.ToArray()
    return [pscustomobject]@{ Child = $child; ReportRoot = $ReportRoot }
}

function Get-PipelineProblems {
    # What is wrong with the run of a child (an empty list when all is well): the exit code, the last line, report.json (read like a Lead reads it) and run.jsonl.
    # -Reasons: id -> the expected `reason` of an item (an item not in it has no reason check, except that `pass` has none).
    param($Run, [string]$Verdict, [hashtable]$Results, [hashtable]$Reasons = @{})
    $problems = New-Object System.Collections.Generic.List[string]
    $expectedCode = Get-LiveRunExitCode -Verdict $Verdict
    $lines = @($Run.Child.Lines)
    if ($Run.Child.Code -ne $expectedCode) { $problems.Add("exit code $($Run.Child.Code), expected $expectedCode") }
    if (@($lines | Where-Object { $_ -cmatch '^LIVE-RUN ' }).Count -ne 1) { $problems.Add("lines that start with LIVE-RUN: $(@($lines | Where-Object { $_ -cmatch '^LIVE-RUN ' }).Count), expected 1") }
    $last = if ($lines.Count -gt 0) { [string]$lines[-1] } else { '' }
    $match = [regex]::Match($last, '^LIVE-RUN (green|red|could-not-run) (.+)$')
    if (-not $match.Success) { $problems.Add("the last line is [$last]"); return $problems.ToArray() }
    if ($match.Groups[1].Value -cne $Verdict) { $problems.Add("the last line says $($match.Groups[1].Value), expected $Verdict") }
    $reportPath = $match.Groups[2].Value
    if (-not (Test-Path -LiteralPath $reportPath -PathType Leaf)) { $problems.Add("report.json does not exist: $reportPath"); return $problems.ToArray() }
    $runDir = Split-Path -Parent $reportPath
    $reportRootFull = [System.IO.Path]::GetFullPath($Run.ReportRoot).TrimEnd('\')
    if ((Split-Path -Leaf $reportPath) -cne 'report.json' -or (Split-Path -Leaf $runDir) -cnotmatch '^\d{8}T\d{6}Z-[0-9a-f]{6}\z' -or [System.IO.Path]::GetFullPath((Split-Path -Parent $runDir)).TrimEnd('\') -ine $reportRootFull) {
        $problems.Add("the path is not <ReportRoot>\<runId>\report.json: $reportPath")
    }
    $bytes = [System.IO.File]::ReadAllBytes($reportPath)
    if ($bytes.Length -ge 3 -and $bytes[0] -eq 0xEF -and $bytes[1] -eq 0xBB -and $bytes[2] -eq 0xBF) { $problems.Add('report.json has a BOM') }
    if ($bytes -contains 13) { $problems.Add('report.json has a carriage return') }
    $raw = Get-Content -LiteralPath $reportPath -Raw -Encoding UTF8
    $report = $raw | ConvertFrom-Json
    $names = @($report.PSObject.Properties.Name) -join ','
    if ($names -cne 'schemaVersion,runId,trigger,scope,machine,sha,startedAt,endedAt,verdict,items') { $problems.Add("report fields [$names]") }
    if ($report.schemaVersion -ne 1 -or $report.runId -cne (Split-Path -Leaf $runDir) -or $report.trigger -cne 'epic' -or $report.scope -cne 'epic-fake' -or $report.verdict -cne $Verdict) { $problems.Add('a plain field of report.json is wrong') }
    if ($null -ne $report.sha) { $problems.Add("sha is [$($report.sha)], expected null for a root that is not a repository") }
    if ($report.machine.computerName -cne $env:COMPUTERNAME -or (@($report.machine.PSObject.Properties.Name) -join ',') -cne 'computerName,board,model') { $problems.Add("machine is [$($report.machine | ConvertTo-Json -Compress)]") }
    # The RESULT line before the LIVE-RUN line counts the results of the items.
    $countOf = { param([string]$Name) return @($Results.Values | Where-Object { $_ -ceq $Name }).Count }
    $expectedResultLine = 'RESULT pass={0} fail={1} could-not-run={2} not-applicable={3} excluded={4}' -f (& $countOf 'pass'), (& $countOf 'fail'), (& $countOf 'could-not-run'), (& $countOf 'not-applicable'), (& $countOf 'excluded')
    if (@($lines | Where-Object { $_ -ceq $expectedResultLine }).Count -ne 1) { $problems.Add("the RESULT line [$expectedResultLine] is not in the output") }
    # Windows PowerShell 5.1 gives the text of a time; PowerShell 7 gives a DateTime: the raw text of the file is what is checked.
    if ($raw -cnotmatch '"startedAt":\s*"\d{4}-\d{2}-\d{2}T\d{2}:\d{2}:\d{2}\.\d{3}Z"' -or $raw -cnotmatch '"endedAt":\s*"\d{4}-\d{2}-\d{2}T\d{2}:\d{2}:\d{2}\.\d{3}Z"') { $problems.Add('startedAt or endedAt is not in the UTC text format') }
    if ($null -eq $report.PSObject.Properties['startedAt'] -or $null -eq $report.PSObject.Properties['endedAt']) { $problems.Add('startedAt or endedAt is missing') }
    $items = @($report.items)
    if ($items.Count -ne $Results.Count) { $problems.Add("items: $($items.Count), expected $($Results.Count)") }
    foreach ($id in $Results.Keys) {
        $found = @($items | Where-Object { $_.id -ceq $id })
        if ($found.Count -ne 1) { $problems.Add("item $id is not in the report"); continue }
        $names = @($found[0].PSObject.Properties.Name) -join ','
        if ($names -cne 'id,mapStatus,result,reason,evidence') { $problems.Add("item $id fields [$names]") }
        if ($found[0].result -cne $Results[$id]) { $problems.Add("item $id is $($found[0].result), expected $($Results[$id])") }
        if (($Results[$id] -ceq 'pass') -and $null -ne $found[0].reason) { $problems.Add("item $id has a reason with pass") }
        if ($Reasons.ContainsKey($id) -and [string]$found[0].reason -cne $Reasons[$id]) { $problems.Add("item $id has the reason [$($found[0].reason)], expected $($Reasons[$id])") }
        if ($found[0].mapStatus -cne 'live-only') { $problems.Add("item $id has the mapStatus [$($found[0].mapStatus)], expected live-only") }
        if ([string]$found[0].evidence -cnotmatch 'STEP ') { $problems.Add("item $id has no STEP line in its evidence [$($found[0].evidence)]") }
    }
    $eventsPath = Join-Path $runDir 'run.jsonl'
    if (-not (Test-Path -LiteralPath $eventsPath -PathType Leaf)) { $problems.Add('run.jsonl does not exist'); return $problems.ToArray() }
    $eventBytes = [System.IO.File]::ReadAllBytes($eventsPath)
    if (($eventBytes.Length -ge 3 -and $eventBytes[0] -eq 0xEF -and $eventBytes[1] -eq 0xBB -and $eventBytes[2] -eq 0xBF) -or $eventBytes -contains 13) { $problems.Add('run.jsonl has a BOM or a carriage return') }
    $eventLines = @([System.IO.File]::ReadAllLines($eventsPath) | Where-Object { $_.Length -gt 0 })
    $events = New-Object System.Collections.Generic.List[object]
    foreach ($eventLine in $eventLines) {
        try { $events.Add(($eventLine | ConvertFrom-Json)) } catch { $problems.Add("a line of run.jsonl is not JSON: $eventLine"); continue }
        if ($eventLine -cnotmatch '"ts":"\d{4}-\d{2}-\d{2}T\d{2}:\d{2}:\d{2}\.\d{3}Z"') { $problems.Add("a line of run.jsonl has no UTC ts: $eventLine") }
    }
    if ($events.Count -lt 3 -or $events[0].event -cne 'start' -or $events[$events.Count - 1].event -cne 'end') { $problems.Add("run.jsonl does not start with start and end with end: [$(($events | ForEach-Object { $_.event }) -join ',')]") }
    elseif ($events[$events.Count - 1].verdict -cne $Verdict -or @($events | Where-Object { $_.event -ceq 'item' }).Count -ne $Results.Count -or @($events | Where-Object { $_.event -ceq 'retention' }).Count -ne 1 -or @($events | Where-Object { $_.event -ceq 'plan' }).Count -ne 1) {
        $problems.Add("run.jsonl events are wrong: [$(($events | ForEach-Object { $_.event }) -join ',')]")
    }
    elseif ([string]$events[$events.Count - 1].report -cne $reportPath) { $problems.Add("the end event has the report [$($events[$events.Count - 1].report)], expected $reportPath") }
    # Each invocation event names its key and script and keeps the lines the check printed (here each fake check prints STEP lines).
    $invocations = @($events | Where-Object { $_.event -ceq 'invocation' })
    if ($Results.Count -gt 0 -and $invocations.Count -lt 1) { $problems.Add('run.jsonl has no invocation event') }
    foreach ($invocation in $invocations) {
        if ([string]::IsNullOrEmpty([string]$invocation.key) -or [string]::IsNullOrEmpty([string]$invocation.script) -or $null -eq $invocation.PSObject.Properties['lines'] -or @(@($invocation.lines) | Where-Object { [string]$_ -cmatch '^STEP ' }).Count -eq 0) {
            $problems.Add("an invocation event has no key, script or STEP lines: $($invocation | ConvertTo-Json -Compress)")
        }
    }
    return $problems.ToArray()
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
        'check-fake-busy.ps1' = "param()`r`nAdd-Content -LiteralPath `$env:LIVE_RUN_FAKE_COUNT -Value 'check-fake-busy'`r`n'STEP 1 PASS'`r`n'STEP 2 COULD-NOT-RUN busy'`r`nexit 0`r`n"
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

        # The pipeline (ticket 6.8) as a child with -TestPipeline: a fake map, fake checks, a report folder in the temp folder. Never -Root of the real repository.
        $pipelineCases = [ordered]@{
            'pipeline-green' = @{ Verdict = 'green'; Items = @((New-FakeItem 'check-fake-a#1' -Run $a), (New-FakeItem 'check-fake-b#1' -Run $b)); Results = @{ 'check-fake-a#1' = 'pass'; 'check-fake-b#1' = 'pass' } }
            'pipeline-fail' = @{ Verdict = 'red'; Items = @((New-FakeItem 'check-fake-a#1' -Run $a), (New-FakeItem 'check-fake-a#2' -Run $a)); Results = @{ 'check-fake-a#1' = 'pass'; 'check-fake-a#2' = 'fail' } }
            'pipeline-could-not-run' = @{ Verdict = 'could-not-run'; Items = @((New-FakeItem 'check-fake-b#1' -Run $b), (New-FakeItem 'check-fake-busy#2' -Run 'tools/check-fake-busy.ps1')); Results = @{ 'check-fake-b#1' = 'pass'; 'check-fake-busy#2' = 'could-not-run' }; Reasons = @{ 'check-fake-busy#2' = 'busy' } }
            'pipeline-not-applicable-and-excluded' = @{ Verdict = 'green'; Items = @((New-FakeItem 'check-fake-a#2' -Run $a -Excluded 'DW-1'), (New-FakeItem 'check-fake-a#3' -Run $a)); Results = @{ 'check-fake-a#2' = 'excluded'; 'check-fake-a#3' = 'not-applicable' }; Reasons = @{ 'check-fake-a#2' = 'DW-1'; 'check-fake-a#3' = 'no-content' } }
            'pipeline-no-items-is-green' = @{ Verdict = 'green'; Items = @(); Results = @{} }
        }
        foreach ($caseName in $pipelineCases.Keys) {
            $case = $pipelineCases[$caseName]
            $run = Invoke-PipelineChild -Temp $Temp -Name $caseName -Items $case.Items
            $caseReasons = if ($case.ContainsKey('Reasons')) { $case.Reasons } else { @{} }
            $problems = @(Get-PipelineProblems -Run $run -Verdict $case.Verdict -Results $case.Results -Reasons $caseReasons)
            Add-LiveRunCase $caseName ($problems.Count -eq 0) (($problems -join "`n") + "`nlines [$($run.Child.Lines -join ' | ')]")
        }

        # The retention at the start of a run: the folder of a run older than 90 days goes, the younger one, `tree`, a file with the name of a run and a bad date stay.
        # An old folder with a file held open cannot be deleted: it is an entry of `errors` and the verdict stays green. A step of the host that throws (a junction that
        # cannot be made) is a CASE FAIL of this case, not the end of the self-test.
        $retentionRoot = Join-Path $Temp 'reports-retention'
        $retentionProblems = New-Object System.Collections.Generic.List[string]
        $retentionRun = $null
        $linkPath = $null
        $held = $null
        try {
            $now = [datetime]::UtcNow
            $nameAt = { param([datetime]$Time) return ($Time.ToString("yyyyMMdd'T'HHmmss'Z'", [System.Globalization.CultureInfo]::InvariantCulture) + '-a1b2c3') }
            $oldName = & $nameAt $now.AddDays(-91)
            $youngName = & $nameAt $now.AddDays(-1)
            $oldFileName = (& $nameAt $now.AddDays(-100)).Replace('a1b2c3', 'd4e5f6')
            $lockedName = (& $nameAt $now.AddDays(-120)).Replace('a1b2c3', '0f0f0f')
            $badDateName = '20261345T101500Z-a1b2c3'
            foreach ($folderName in @($oldName, $youngName, 'tree', $badDateName, $lockedName)) {
                [void](New-Item -ItemType Directory -Path (Join-Path $retentionRoot $folderName) -Force)
                [System.IO.File]::WriteAllText((Join-Path (Join-Path $retentionRoot $folderName) 'inside.txt'), 'x')
            }
            [System.IO.File]::WriteAllText((Join-Path $retentionRoot $oldFileName), 'x')
            $held = [System.IO.File]::Open((Join-Path (Join-Path $retentionRoot $lockedName) 'inside.txt'), [System.IO.FileMode]::Open, [System.IO.FileAccess]::Read, [System.IO.FileShare]::None)
            # An old folder that is a link (a junction) is not deleted: Remove-Item -Recurse on a link could reach the files of its target. It is an entry of `errors`.
            $linkTarget = Join-Path $Temp 'link-target'
            [void](New-Item -ItemType Directory -Path $linkTarget -Force)
            [System.IO.File]::WriteAllText((Join-Path $linkTarget 'keep.txt'), 'x')
            $linkName = & $nameAt $now.AddDays(-95)
            $linkPath = Join-Path $retentionRoot $linkName
            [void](New-Item -ItemType Junction -Path $linkPath -Target $linkTarget)
            $retentionRun = Invoke-PipelineChild -Temp $Temp -Name 'retention' -Items @((New-FakeItem 'check-fake-b#1' -Run $b)) -ReportRoot $retentionRoot
            $held.Dispose()
            $held = $null
            foreach ($problem in @(Get-PipelineProblems -Run $retentionRun -Verdict 'green' -Results @{ 'check-fake-b#1' = 'pass' })) { $retentionProblems.Add($problem) }
            if (Test-Path -LiteralPath (Join-Path $retentionRoot $oldName)) { $retentionProblems.Add("the folder of $oldName (91 days) is still there") }
            foreach ($stays in @($youngName, 'tree', $badDateName, $oldFileName, $linkName, $lockedName)) { if (-not (Test-Path -LiteralPath (Join-Path $retentionRoot $stays))) { $retentionProblems.Add("$stays was deleted") } }
            if (-not (Test-Path -LiteralPath (Join-Path $linkTarget 'keep.txt'))) { $retentionProblems.Add('the file in the target of the link is gone') }
            if (-not (Test-Path -LiteralPath (Join-Path (Join-Path $retentionRoot 'tree') 'inside.txt'))) { $retentionProblems.Add('the content of tree is gone') }
            $known = @($oldName, $youngName, $badDateName, $linkName, $lockedName)
            $retentionEventLine = @(Get-ChildItem -LiteralPath $retentionRoot -Directory | Where-Object { $_.Name -cmatch '^\d{8}T\d{6}Z-[0-9a-f]{6}\z' -and $known -cnotcontains $_.Name } |
                    ForEach-Object { [System.IO.File]::ReadAllLines((Join-Path $_.FullName 'run.jsonl')) } | Where-Object { $_ -cmatch '"event":"retention"' })
            if ($retentionEventLine.Count -ne 1) { $retentionProblems.Add("retention events: $($retentionEventLine.Count), expected 1") }
            else {
                $retentionEvent = $retentionEventLine[0] | ConvertFrom-Json
                $retentionErrors = @($retentionEvent.errors)
                if (@($retentionEvent.deleted).Count -ne 1 -or @($retentionEvent.deleted)[0] -cne $oldName -or $retentionErrors.Count -ne 2 -or @($retentionErrors | Where-Object { $_ -clike "$linkName*" }).Count -ne 1 -or @($retentionErrors | Where-Object { $_ -clike "${lockedName}:*" }).Count -ne 1) {
                    $retentionProblems.Add("the retention event is wrong: $($retentionEventLine[0])")
                }
            }
        }
        catch { $retentionProblems.Add("the case stopped: $($_.Exception.Message)") }
        finally {
            if ($null -ne $held) { $held.Dispose() }
            if ($null -ne $linkPath -and (Test-Path -LiteralPath $linkPath)) { [System.IO.Directory]::Delete($linkPath) }
        }
        $retentionLines = if ($null -ne $retentionRun) { $retentionRun.Child.Lines -join ' | ' } else { '' }
        Add-LiveRunCase 'pipeline-retention' ($retentionProblems.Count -eq 0) (($retentionProblems -join "`n") + "`nlines [$retentionLines]")

        # A report folder that is a file: no report, the last line says could-not-run, exit 2. A pair of trigger and scope that is not allowed stops before the start.
        $fileRoot = Join-Path $Temp 'report-root-is-a-file'
        [System.IO.File]::WriteAllText($fileRoot, 'x')
        $fileRun = Invoke-PipelineChild -Temp $Temp -Name 'file-root' -Items @((New-FakeItem 'check-fake-b#1' -Run $b)) -ReportRoot $fileRoot
        $fileLines = @($fileRun.Child.Lines)
        $fileStdout = @($fileLines | Where-Object { $_ -cnotmatch '^live-run: ' })
        Add-LiveRunCase 'pipeline-report-root-is-a-file' ($fileRun.Child.Code -eq 2 -and @($fileLines | Where-Object { $_ -cmatch '^LIVE-RUN ' }).Count -eq 1 -and $fileStdout.Count -gt 0 -and $fileStdout[-1] -ceq 'LIVE-RUN could-not-run none' -and @($fileLines | Where-Object { $_ -cmatch '^live-run: ' }).Count -ge 1 -and (Test-Path -LiteralPath $fileRoot -PathType Leaf)) "exit $($fileRun.Child.Code), lines [$($fileLines -join ' | ')]"
        $pairWrong = New-Object System.Collections.Generic.List[string]
        # `bogus` and `EPIC` are not triggers: they too stop with exit 2 and the LIVE-RUN line, not with a binding error (exit 1).
        foreach ($pair in @(@('probe', 'epic-fake'), @('epic', 'backlog'), @('epic', ''), @('', ''), @('bogus', ''), @('EPIC', 'epic-fake'))) {
            $pairRun = Invoke-PipelineChild -Temp $Temp -Name "pair-$($pair[0])-$($pair[1])" -Items @((New-FakeItem 'check-fake-b#1' -Run $b)) -Trigger $pair[0] -Scope $pair[1]
            $pairStdout = @(@($pairRun.Child.Lines) | Where-Object { $_ -cnotmatch '^live-run: ' })
            $made = @(Get-ChildItem -LiteralPath $pairRun.ReportRoot -Force -ErrorAction SilentlyContinue)
            if ($pairRun.Child.Code -ne 2 -or $pairStdout.Count -eq 0 -or $pairStdout[-1] -cne 'LIVE-RUN could-not-run none' -or $made.Count -ne 0) { $pairWrong.Add("[$($pair[0]) + $($pair[1])] exit $($pairRun.Child.Code), lines [$($pairRun.Child.Lines -join ' | ')], made $($made.Count)") }
        }
        Add-LiveRunCase 'pipeline-bad-trigger-scope-pair-stops-before-the-start' ($pairWrong.Count -eq 0) ($pairWrong -join "`n")

        # The guard of -TestPipeline refuses another checkout of the repository (a -Root that holds tools\live-run.ps1), and lets the temp root of these cases pass.
        $checkout = Join-Path $Temp 'checkout'
        [void](New-Item -ItemType Directory -Path (Join-Path $checkout 'tools') -Force)
        [System.IO.File]::WriteAllText((Join-Path $checkout 'tools\live-run.ps1'), '# a fake checkout')
        $checkoutReason = Get-LiveRunTestPipelineRefusal -Root $checkout -ReportRoot (Join-Path $Temp 'reports-guard') -RepoRoot 'C:\fake\repo' -LocalAppData 'C:\fake\Local'
        $tempReason = Get-LiveRunTestPipelineRefusal -Root $Temp -ReportRoot (Join-Path $Temp 'reports-guard') -RepoRoot 'C:\fake\repo' -LocalAppData 'C:\fake\Local'
        $copy = Join-Path $Temp 'copy'
        [void](New-Item -ItemType Directory -Path (Join-Path $copy 'tools') -Force)
        [System.IO.File]::WriteAllText((Join-Path $copy 'tools\coverage-map.json'), '{}')
        $copyReason = Get-LiveRunTestPipelineRefusal -Root $copy -ReportRoot (Join-Path $Temp 'reports-guard') -RepoRoot 'C:\fake\repo' -LocalAppData 'C:\fake\Local'
        $gitCopy = Join-Path $Temp 'git-copy'
        [void](New-Item -ItemType Directory -Path $gitCopy -Force)
        [System.IO.File]::WriteAllText((Join-Path $gitCopy '.git'), 'gitdir: C:/fake/repo/.git/worktrees/x')
        $gitCopyReason = Get-LiveRunTestPipelineRefusal -Root $gitCopy -ReportRoot (Join-Path $Temp 'reports-guard') -RepoRoot 'C:\fake\repo' -LocalAppData 'C:\fake\Local'
        Add-LiveRunCase 'test-pipeline-guard-refuses-another-checkout' ($checkoutReason.Length -gt 0 -and $copyReason.Length -gt 0 -and $gitCopyReason.Length -gt 0 -and $tempReason.Length -eq 0) "checkout: [$checkoutReason], copy with the map: [$copyReason], .git: [$gitCopyReason], temp root: [$tempReason]"

        # The guard as the script calls it: each refusal is a child with -TestPipeline that stops before the map is read (no check starts, no run folder), with the message on the
        # error stream, the last line of stdout `LIVE-RUN could-not-run none` and exit 2. The fake home and %LOCALAPPDATA% of the child are in the temp folder, so a broken guard
        # writes there and never into the real %LOCALAPPDATA%\MediaStation.
        $fakeHome = Join-Path $Temp 'fake-home'
        $fakeLocal = Join-Path $fakeHome 'AppData\Local'
        [void](New-Item -ItemType Directory -Path $fakeLocal -Force)
        $refuseConfig = Join-Path $Temp 'pipeline-config.json'
        [System.IO.File]::WriteAllText($refuseConfig, '{ "schemaVersion": 1, "extraArguments": [] }')
        $refuseMap = New-PipelineMap -Temp $Temp -Name 'refuse' -Items @((New-FakeItem 'check-fake-b#1' -Run $b))
        $refuseReports = Join-Path $Temp 'reports-refuse'
        $refuseCases = [ordered]@{
            'no-report-root' = @('-Root', $Temp)
            'another-checkout' = @('-Root', $checkout, '-ReportRoot', $refuseReports)
            'report-root-in-localappdata' = @('-Root', $Temp, '-ReportRoot', (Join-Path $fakeLocal 'MediaStation\live-runs'))
            'break-rule' = @('-Root', $Temp, '-ReportRoot', $refuseReports, '-BreakRule', 'verdict')
        }
        # `~`: only in Windows PowerShell 5.1, where `~` of the child follows HOMEDRIVE and HOMEPATH into the fake home. PowerShell 7 takes `~` from the real profile, so a
        # broken guard would write into the real %LOCALAPPDATA%\MediaStation (seen in the review of 6.8): the row does not run there.
        if ($PSVersionTable.PSEdition -ceq 'Desktop') { $refuseCases['report-root-with-tilde'] = @('-Root', $Temp, '-ReportRoot', '~\AppData\Local\MediaStation\live-runs') }
        $refuseWrong = New-Object System.Collections.Generic.List[string]
        $savedLocal = $env:LOCALAPPDATA
        $savedProfile = $env:USERPROFILE
        $savedHomeDrive = $env:HOMEDRIVE
        $savedHomePath = $env:HOMEPATH
        # `~` of the child: USERPROFILE in PowerShell 7, HOMEDRIVE and HOMEPATH in Windows PowerShell 5.1.
        $env:LOCALAPPDATA = $fakeLocal
        $env:USERPROFILE = $fakeHome
        $env:HOMEDRIVE = Split-Path -Qualifier $fakeHome
        $env:HOMEPATH = Split-Path -NoQualifier $fakeHome
        try {
            foreach ($refuseName in $refuseCases.Keys) {
                Remove-Item -LiteralPath $counter -Force -ErrorAction SilentlyContinue
                $refuseRun = Invoke-LiveRunChild -Arguments (@('-TestPipeline', '-MapPath', $refuseMap, '-ConfigPath', $refuseConfig, '-Trigger', 'epic', '-Scope', 'epic-fake') + $refuseCases[$refuseName])
                $refuseStdout = @(@($refuseRun.Lines) | Where-Object { $_ -cnotmatch '^live-run: ' })
                $madeFolders = @(@($refuseReports, (Join-Path $fakeLocal 'MediaStation')) | Where-Object { Test-Path -LiteralPath $_ })
                if ($refuseRun.Code -ne 2 -or @($refuseRun.Lines | Where-Object { $_ -cmatch '^live-run: -TestPipeline refused: ' }).Count -ne 1 -or $refuseStdout.Count -eq 0 -or $refuseStdout[-1] -cne 'LIVE-RUN could-not-run none' -or @(Read-FakeCount -Path $counter).Count -ne 0 -or $madeFolders.Count -ne 0) {
                    $refuseWrong.Add("${refuseName}: exit $($refuseRun.Code), lines [$($refuseRun.Lines -join ' | ')], calls $(@(Read-FakeCount -Path $counter).Count), made [$($madeFolders -join ',')]")
                }
            }
        }
        finally {
            $env:LOCALAPPDATA = $savedLocal
            $env:USERPROFILE = $savedProfile
            $env:HOMEDRIVE = $savedHomeDrive
            $env:HOMEPATH = $savedHomePath
        }
        # A map that cannot be read stops after the guard in the same way.
        $missingRun = Invoke-LiveRunChild -Arguments @('-TestPipeline', '-MapPath', (Join-Path $Temp 'no-such-map.json'), '-ConfigPath', $refuseConfig, '-Root', $Temp, '-ReportRoot', $refuseReports, '-Trigger', 'probe')
        $missingStdout = @(@($missingRun.Lines) | Where-Object { $_ -cnotmatch '^live-run: ' })
        if ($missingRun.Code -ne 2 -or $missingStdout.Count -eq 0 -or $missingStdout[-1] -cne 'LIVE-RUN could-not-run none' -or (Test-Path -LiteralPath $refuseReports)) { $refuseWrong.Add("missing-map: exit $($missingRun.Code), lines [$($missingRun.Lines -join ' | ')]") }
        Add-LiveRunCase 'test-pipeline-refusals-in-the-script' ($refuseWrong.Count -eq 0) ($refuseWrong -join "`n")

        # The SHA of a report: git -C <root> rev-parse HEAD on a repository made here (40 hex digits), $null on a folder that is not one, and the value that a caller gives goes into the report.
        $gitRoot = Join-Path $Temp 'git-root'
        [void](New-Item -ItemType Directory -Path $gitRoot -Force)
        $savedPreference = $ErrorActionPreference
        $ErrorActionPreference = 'Continue'
        # A GIT_* variable of the caller (a gate started from a git hook) would point `git -C` at another repository, and the commit could land there: they are cleared
        # for these calls. No signing and no hooks: the commit must not wait for a person or run code of the user.
        $gitVariables = @('GIT_DIR', 'GIT_WORK_TREE', 'GIT_INDEX_FILE', 'GIT_COMMON_DIR', 'GIT_OBJECT_DIRECTORY', 'GIT_CEILING_DIRECTORIES')
        $savedGit = @{}
        # Remove-Item Env: and not SetEnvironmentVariable($name, $null): PowerShell passes $null as '' to a string argument, and GIT_DIR='' breaks git.
        foreach ($name in $gitVariables) { $savedGit[$name] = [Environment]::GetEnvironmentVariable($name); Remove-Item -LiteralPath "Env:\$name" -ErrorAction SilentlyContinue }
        $expectedSha = ''
        $gotSha = $null
        $noSha = $null
        $gitMissing = $null -eq (Get-Command git -ErrorAction SilentlyContinue)
        try {
            if (-not $gitMissing) {
                [void](& git -C $gitRoot init -q 2>&1)
                [void](& git -C $gitRoot -c user.name=live-run-selftest -c user.email=live-run-selftest@example.invalid -c commit.gpgsign=false -c core.hooksPath=NUL commit -q --allow-empty -m 'selftest' 2>&1)
                $expectedSha = "$(& git -C $gitRoot rev-parse HEAD 2>$null)".Trim()
                $gotSha = Get-LiveRunSha -Root $gitRoot
                $noSha = Get-LiveRunSha -Root $Temp
            }
        }
        finally {
            $ErrorActionPreference = $savedPreference
            foreach ($name in $gitVariables) { if ($null -ne $savedGit[$name]) { Set-Item -LiteralPath "Env:\$name" -Value $savedGit[$name] } }
        }
        if ($gitMissing) { $expectedSha = 'git is not on PATH' }
        $shaReport = New-LiveRunReport -RunId '20261213T101500Z-3fa9c1' -Trigger 'probe' -Sha $expectedSha -StartedAt '2026-12-13T10:15:00.000Z' -EndedAt '2026-12-13T10:15:01.000Z' -Verdict 'green'
        Add-LiveRunCase 'report-sha-from-git' ($expectedSha -cmatch '^[0-9a-f]{40}\z' -and $gotSha -ceq $expectedSha -and $null -eq $noSha -and $shaReport['sha'] -ceq $expectedSha) "expected [$expectedSha], got [$gotSha], not a repository [$noSha]"

        # The pipeline in process with every seam given (a fake clock, a fake invoker, a fake machine, a fake SHA); `6>&1` collects what it writes to the host. An invoker that throws is
        # an invocation with no lines and an `error`, and the run goes on to a report.
        $seamRoot = Join-Path $Temp 'reports-seams'
        $script:seamNow = [datetime]::new(2026, 12, 13, 10, 15, 0, [System.DateTimeKind]::Utc)
        $seamClock = { $script:seamNow = $script:seamNow.AddSeconds(1); return $script:seamNow }
        $seamMachine = [pscustomobject]@{ computerName = 'FAKE-PC'; board = 'FAKE-BOARD'; model = 'FAKE-MODEL' }
        $seamSha = '0123456789abcdef0123456789abcdef01234567'
        $seamInvoker = { param([string]$ScriptPath, [string[]]$Arguments) throw 'cannot start the check' }
        $seamOut = @(Invoke-LiveRunPipeline -Items @((New-FakeItem 'check-fake-b#1' -Run $b)) -ExtraArguments @() -Root $Temp -ReportRoot $seamRoot -Trigger 'epic' -Scope 'epic-fake' -Invoker $seamInvoker -Clock $seamClock -Machine $seamMachine -Sha $seamSha 6>&1 2>$null)
        $seamCode = @($seamOut | Where-Object { $_ -is [int] } | Select-Object -Last 1)
        $seamLines = @($seamOut | Where-Object { $_ -isnot [int] } | ForEach-Object { [string]$_ })
        $seamWrong = New-Object System.Collections.Generic.List[string]
        $seamDirs = @(Get-ChildItem -LiteralPath $seamRoot -Directory -ErrorAction SilentlyContinue)
        if ($seamCode.Count -ne 1 -or $seamCode[0] -ne 2) { $seamWrong.Add("exit code [$($seamCode -join ',')], expected 2") }
        if ($seamDirs.Count -ne 1 -or $seamDirs[0].Name -cnotmatch '^20261213T101501Z-[0-9a-f]{6}\z') { $seamWrong.Add("run folders [$(($seamDirs | ForEach-Object { $_.Name }) -join ',')], expected one from the fake clock") }
        else {
            $seamReportPath = Join-Path $seamDirs[0].FullName 'report.json'
            if ($seamLines.Count -eq 0 -or $seamLines[-1] -cne "LIVE-RUN could-not-run $seamReportPath") { $seamWrong.Add("last line [$(if ($seamLines.Count -gt 0) { $seamLines[-1] })]") }
            $seamReport = Get-Content -LiteralPath $seamReportPath -Raw -Encoding UTF8 | ConvertFrom-Json
            if ($seamReport.sha -cne $seamSha -or $seamReport.machine.computerName -cne 'FAKE-PC' -or $seamReport.machine.board -cne 'FAKE-BOARD' -or $seamReport.machine.model -cne 'FAKE-MODEL') { $seamWrong.Add('sha or machine of the seams is not in the report') }
            $seamRaw = Get-Content -LiteralPath $seamReportPath -Raw -Encoding UTF8
            $seamTimes = [regex]::Matches($seamRaw, '"(?:startedAt|endedAt)":\s*"([^"]+)"')
            if ($seamTimes.Count -ne 2 -or $seamTimes[0].Groups[1].Value -cne '2026-12-13T10:15:01.000Z' -or [string]::CompareOrdinal($seamTimes[1].Groups[1].Value, $seamTimes[0].Groups[1].Value) -le 0) { $seamWrong.Add("startedAt and endedAt [$(($seamTimes | ForEach-Object { $_.Groups[1].Value }) -join ' , ')]") }
            if ($seamReport.verdict -cne 'could-not-run' -or @($seamReport.items).Count -ne 1 -or $seamReport.items[0].result -cne 'could-not-run' -or $seamReport.items[0].reason -cne 'no-step-line') { $seamWrong.Add('the item of a check that could not start is not could-not-run no-step-line') }
            $seamEvents = @([System.IO.File]::ReadAllLines((Join-Path $seamDirs[0].FullName 'run.jsonl')) | ForEach-Object { $_ | ConvertFrom-Json })
            $seamInvocation = @($seamEvents | Where-Object { $_.event -ceq 'invocation' })
            if ($seamInvocation.Count -ne 1 -or $seamInvocation[0].error -cne 'cannot start the check' -or @($seamInvocation[0].lines).Count -ne 0) { $seamWrong.Add('the invocation event has no error or has lines') }
        }
        Add-LiveRunCase 'pipeline-seams-and-an-invoker-that-throws' ($seamWrong.Count -eq 0) (($seamWrong -join "`n") + "`nlines [$($seamLines -join ' | ')]")

        # A failure of the script after the start (report.json.tmp is a folder, so the report cannot be written): an `error` event closes run.jsonl, no report.json, last line none, exit 2.
        $lateRoot = Join-Path $Temp 'reports-late'
        $lateInvoker = {
            param([string]$ScriptPath, [string[]]$Arguments)
            $dir = (@(Get-ChildItem -LiteralPath $lateRoot -Directory))[0].FullName
            [void](New-Item -ItemType Directory -Path (Join-Path $dir 'report.json.tmp'))
            return @('STEP 1 PASS')
        }
        # The message goes to the console error stream: it is caught here, so that the output of the self-test has no stray line, and it is checked.
        $savedConsoleError = [Console]::Error
        $caughtError = New-Object System.IO.StringWriter
        [Console]::SetError($caughtError)
        try { $lateOut = @(Invoke-LiveRunPipeline -Items @((New-FakeItem 'check-fake-b#1' -Run $b)) -ExtraArguments @() -Root $Temp -ReportRoot $lateRoot -Trigger 'probe' -Invoker $lateInvoker -Machine $seamMachine -Sha $null 6>&1) }
        finally { [Console]::SetError($savedConsoleError) }
        $lateCode = @($lateOut | Where-Object { $_ -is [int] } | Select-Object -Last 1)
        $lateLines = @($lateOut | Where-Object { $_ -isnot [int] } | ForEach-Object { [string]$_ })
        $lateDirs = @(Get-ChildItem -LiteralPath $lateRoot -Directory -ErrorAction SilentlyContinue)
        $lateWrong = New-Object System.Collections.Generic.List[string]
        if ($lateCode.Count -ne 1 -or $lateCode[0] -ne 2) { $lateWrong.Add("exit code [$($lateCode -join ',')], expected 2") }
        if ($lateLines.Count -eq 0 -or $lateLines[-1] -cne 'LIVE-RUN could-not-run none' -or @($lateLines | Where-Object { $_ -cmatch '^LIVE-RUN ' }).Count -ne 1) { $lateWrong.Add("lines [$($lateLines -join ' | ')]") }
        if ($caughtError.ToString() -cnotmatch '^live-run: ') { $lateWrong.Add("the message on the error stream is [$($caughtError.ToString().Trim())]") }
        if ($lateDirs.Count -ne 1) { $lateWrong.Add("run folders: $($lateDirs.Count)") }
        else {
            if (Test-Path -LiteralPath (Join-Path $lateDirs[0].FullName 'report.json') -PathType Leaf) { $lateWrong.Add('report.json exists') }
            $lateEvents = @([System.IO.File]::ReadAllLines((Join-Path $lateDirs[0].FullName 'run.jsonl')) | ForEach-Object { $_ | ConvertFrom-Json })
            if ($lateEvents.Count -lt 2 -or $lateEvents[$lateEvents.Count - 1].event -cne 'error' -or ([string]$lateEvents[$lateEvents.Count - 1].message).Length -eq 0) { $lateWrong.Add("run.jsonl does not end with an error event: [$(($lateEvents | ForEach-Object { $_.event }) -join ',')]") }
        }
        Add-LiveRunCase 'pipeline-late-failure-writes-an-error-event' ($lateWrong.Count -eq 0) ($lateWrong -join "`n")
    }
    finally { $env:LIVE_RUN_FAKE_COUNT = $savedCount }
}

function Invoke-BreakRuleCases {
    # The negative case of each rule: the child with -BreakRule runs the rule cases with that rule turned wrong; it must give exit 1 and a CASE FAIL line of the case of the rule.
    $expected = [ordered]@{ 'no-reason' = 'no-reason'; 'worst-of-list' = 'worst-of-list'; 'not-selected' = 'not-selected-in-run'; 'excluded' = 'excluded-fail-is-excluded'
        'verdict' = 'verdict-one-could-not-run'; 'verdict-excluded' = 'verdict-not-applicable-and-excluded-are-green'; 'retention' = 'retention-selects-older-than-90-days'; 'report' = 'report-has-all-ad22-fields' }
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
if ($TestPipeline) {
    # Test only (ticket 6.8): the whole pipeline on the map, the config, the root and the report folder that the call gives. The guard comes first: this call starts the checks of the map.
    # Each stop before the pipeline (a refusal, a bad map, an error of this block) writes a `live-run: ...` message to the error stream, the last line `LIVE-RUN could-not-run none`
    # and gives exit 2: exit 1 means red, and a fault of the call is not a red product.
    $pipelineCode = $null
    try {
        $refusal = ''
        # -BreakRule turns a rule wrong (test only, with -SelfTest): a run with it could give a false green.
        if ($BreakRule -ne '') { $refusal = "-BreakRule $BreakRule is only for -SelfTest" }
        # The guard and the pipeline see the same paths, resolved once by the PowerShell provider (`~`, a relative path): never two ways to read one path.
        $resolvedRoot = $ExecutionContext.SessionState.Path.GetUnresolvedProviderPathFromPSPath($Root)
        $resolvedReportRoot = if ([string]::IsNullOrWhiteSpace($ReportRoot)) { '' } else { $ExecutionContext.SessionState.Path.GetUnresolvedProviderPathFromPSPath($ReportRoot) }
        # Three ways to the local application data folder: the variable, the known folder (it follows a changed USERPROFILE) and the real profile (it does not; PowerShell 7
        # takes `~` from it). A parent process can change the variables, so the guard asks each.
        $profileLocal = Join-Path ([Environment]::GetFolderPath('UserProfile')) 'AppData\Local'
        foreach ($localAppData in @($env:LOCALAPPDATA, [Environment]::GetFolderPath('LocalApplicationData'), $profileLocal)) {
            if ($refusal.Length -gt 0) { break }
            $refusal = Get-LiveRunTestPipelineRefusal -Root $resolvedRoot -ReportRoot $resolvedReportRoot -RepoRoot (Split-Path -Parent $PSScriptRoot) -LocalAppData $localAppData
        }
        if ($refusal.Length -gt 0) { throw "-TestPipeline refused: $refusal" }
        $pipelineItems = @(Read-LiveRunMap -Path $MapPath)
        $pipelineExtra = @(Read-LiveRunConfig -Path $ConfigPath)
        $pipelineCode = @(Invoke-LiveRunPipeline -Items $pipelineItems -ExtraArguments $pipelineExtra -Root $resolvedRoot -ReportRoot $resolvedReportRoot -Trigger $Trigger -Scope $Scope) | Select-Object -Last 1
    }
    catch {
        [Console]::Error.WriteLine("live-run: $($_.Exception.Message)")
        Write-Host (Format-LiveRunLine -Verdict 'could-not-run' -Path '')
        exit 2
    }
    # Never green by silence: a pipeline that returned no exit code, or not one of 0, 1 and 2, is a could-not-run.
    if (@(0, 1, 2) -notcontains $pipelineCode -or $pipelineCode -isnot [int]) { exit 2 }
    exit ([int]$pipelineCode)
}
if ($ShowPlan) {
    $plan = Get-LiveRunPlan -Items @(Read-LiveRunMap -Path $MapPath) -ExtraArguments @(Read-LiveRunConfig -Path $ConfigPath)
    foreach ($line in @(Get-LiveRunPlanLines -Plan $plan)) { Write-Host $line }
    exit 0
}
Write-Host 'live-run: the live run is built by entry 17; use -SelfTest or -ShowPlan'
exit 2
