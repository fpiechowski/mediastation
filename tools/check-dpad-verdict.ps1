<#
.SYNOPSIS
    Self-test of the verdict of tools/check-netflix-dpad.ps1 (story 7.26, DW-96): the exit code is a regression gate with an
    explicit list of known red steps.

.DESCRIPTION
    Takes `Test-StepCovered`, `Find-StepExclusion`, `Get-DpadVerdict`, `Get-PassClaims`, the recording path (`Note` from
    `tools/MediaStation.Checks.psm1`, as the script imports it,
    `Add-ProblemRecord`, `Problem`, `Enter-Step`, the body of the run's top-level catch, the end-of-run `-BreakStep` check,
    the `$verdict =` call) and the `$ExcludedSteps` assignment out of the script's AST and runs synthetic cases, one per
    row of the story's I/O matrix and a few more, printing PASS/FAIL per case. It also checks that no `Note '=== ` step
    header is left and that the `Enter-Step -Id` literals are unique, with the whole-step ids exactly 1, 2, 3, ... in
    order, so a header removed between two steps leaves a gap instead of handing its step's problems to the step before.
    It also checks the shape of the script's list: each entry has a `step` matching `^\d+[a-z]?\d*$`, a non-empty `name`
    and a `dw` matching `^DW-\d+$`, with no step twice; an empty list is allowed. Nothing is started, no Netflix, no app,
    no log.

    The cases use their own exclusion list (steps 5, 6 and 7 with DW-94, the list of story 7.26), so they do not depend on
    what the script's list holds today.

    Exit code 0 only when every case passes, else 1.

.PARAMETER BreakCase
    Test only: the name of a case whose expectation is turned wrong, to prove that a failing case gives exit code 1.

.EXAMPLE
    powershell -NoProfile -ExecutionPolicy Bypass -File tools/check-dpad-verdict.ps1

.EXAMPLE
    powershell -NoProfile -ExecutionPolicy Bypass -File tools/check-dpad-verdict.ps1 -BreakCase counted-problem
#>
param([string]$BreakCase = '')

$ErrorActionPreference = 'Stop'
# Note comes from the module, like in the script; the rest of the recording path from the script's AST.
Import-Module (Join-Path $PSScriptRoot 'MediaStation.Checks.psm1') -Force -DisableNameChecking
$scriptPath = Join-Path $PSScriptRoot 'check-netflix-dpad.ps1'
$failures = 0

$tokens = $null
$errors = $null
$ast = [System.Management.Automation.Language.Parser]::ParseFile($scriptPath, [ref]$tokens, [ref]$errors)
if ($errors.Count -gt 0) { Write-Host "FAIL parse: $($errors.Count) parse errors in check-netflix-dpad.ps1: $($errors[0].Message)"; exit 1 }

foreach ($name in 'Test-StepCovered', 'Find-StepExclusion', 'Get-DpadVerdict', 'Get-PassClaims', 'Add-ProblemRecord', 'Problem', 'Enter-Step') {
    $fn = @($ast.FindAll({ param($n) $n -is [System.Management.Automation.Language.FunctionDefinitionAst] -and $n.Name -eq $name }, $true))
    if ($fn.Count -ne 1) { Write-Host "FAIL extract: $($fn.Count) definitions of $name"; exit 1 }
    . ([scriptblock]::Create($fn[0].Extent.Text))
}

# Only the top-level assignment: the list must be one place in the script.
$assignments = @($ast.EndBlock.Statements | Where-Object { $_ -is [System.Management.Automation.Language.AssignmentStatementAst] -and $_.Left.Extent.Text -eq '$ExcludedSteps' })
$allAssignments = @($ast.FindAll({ param($n) $n -is [System.Management.Automation.Language.AssignmentStatementAst] -and $n.Left.Extent.Text -match '^\$(script:)?ExcludedSteps$' }, $true))
if ($assignments.Count -ne 1 -or $allAssignments.Count -ne 1) { Write-Host "FAIL list: $($allAssignments.Count) assignments of `$ExcludedSteps, expected exactly 1 at the top level"; exit 1 }
$scriptList = @(& ([scriptblock]::Create($assignments[0].Right.Extent.Text)))

function Report {
    param([string]$Name, [bool]$Ok, [string]$Detail = '')
    if ($Ok) { Write-Host ('PASS {0}' -f $Name) }
    else { $script:failures++; Write-Host ('FAIL {0}: {1}' -f $Name, $Detail) }
}

# The script's list.
$seen = @{}
$listOk = $true
$listDetail = ''
foreach ($entry in $scriptList) {
    $step = [string]$entry.step
    if ($step -cnotmatch '^\d+[a-z]?\d*$') { $listOk = $false; $listDetail += "step '$step' does not match; " }
    if ([string]::IsNullOrWhiteSpace([string]$entry.name)) { $listOk = $false; $listDetail += "step '$step' has no name; " }
    if ([string]$entry.dw -cnotmatch '^DW-\d+$') { $listOk = $false; $listDetail += "step '$step' has dw '$($entry.dw)'; " }
    if ($seen.ContainsKey($step)) { $listOk = $false; $listDetail += "step '$step' twice; " }
    $seen[$step] = $true
}
Report -Name ('script-list ({0} entries: {1})' -f $scriptList.Count, ((@($scriptList | ForEach-Object { '{0} {1} {2}' -f $_.step, $_.name, $_.dw })) -join ', ')) -Ok $listOk -Detail $listDetail

# Step headers: every one an Enter-Step with its own id, so no step's problems fall to the step before it.
$scriptText = [IO.File]::ReadAllText($scriptPath)
$oldHeaders = @([regex]::Matches($scriptText, "Note '=== ")).Count
Report -Name 'no-note-headers' -Ok ($oldHeaders -eq 0) -Detail "$oldHeaders Note '=== header(s) left"
$stepIds = @($ast.FindAll({ param($n) $n -is [System.Management.Automation.Language.CommandAst] -and $n.GetCommandName() -eq 'Enter-Step' }, $true) | ForEach-Object {
    $elements = $_.CommandElements
    for ($k = 0; $k -lt $elements.Count - 1; $k++) { if ($elements[$k] -is [System.Management.Automation.Language.CommandParameterAst] -and $elements[$k].ParameterName -eq 'Id') { $elements[$k + 1].Extent.Text.Trim("'") } }
})
$duplicates = @($stepIds | Group-Object | Where-Object { $_.Count -gt 1 } | ForEach-Object { $_.Name })
# Whole-step ids in source order are 1..N: a removed header, or one the extraction cannot read, leaves a gap.
$wholeIds = @($stepIds | Where-Object { $_ -cmatch '^\d+$' })
$inOrder = $wholeIds.Count -gt 0 -and (($wholeIds -join ' ') -ceq ((1..$wholeIds.Count) -join ' '))
Report -Name ('enter-step-ids ({0}: {1})' -f $stepIds.Count, ($stepIds -join ' ')) -Ok ($stepIds.Count -gt 0 -and $duplicates.Count -eq 0 -and $inOrder) -Detail ("duplicates: " + ($duplicates -join ', ') + "; whole-step ids 1..$($wholeIds.Count) in order: $inOrder")

# Step id matching.
$matching = @(
    @{ id = '5'; e = '5'; want = $true },
    @{ id = '13e'; e = '13'; want = $true },
    @{ id = '13'; e = '1'; want = $false },
    @{ id = '11g2'; e = '11g'; want = $true },
    @{ id = '11g2'; e = '11'; want = $true },
    @{ id = '11g'; e = '11g2'; want = $false },
    @{ id = '11'; e = '11g'; want = $false },
    @{ id = '15'; e = '1'; want = $false },
    @{ id = '1'; e = '13'; want = $false },
    @{ id = 'setup'; e = '5'; want = $false },
    @{ id = 'cleanup'; e = '5'; want = $false },
    @{ id = 'end'; e = '5'; want = $false },
    @{ id = ''; e = '5'; want = $false },
    @{ id = '5'; e = ''; want = $false }
)
foreach ($m in $matching) {
    $got = Test-StepCovered -Id $m.id -Exclusion $m.e
    Report -Name ("match '{0}' by '{1}' = {2}" -f $m.id, $m.e, $m.want) -Ok ($got -eq $m.want) -Detail "got $got"
}

function P([string]$Step, [string]$Message, [switch]$Abort) { return [pscustomobject]@{ step = $Step; message = $Message; abort = [bool]$Abort } }

$list = @(
    [ordered]@{ step = '5'; name = 'carousel'; dw = 'DW-94' },
    [ordered]@{ step = '6'; name = 'held arrow'; dw = 'DW-94' },
    [ordered]@{ step = '7'; name = 'modal'; dw = 'DW-94' }
)
$all = @('1', '2', '3', '4', '5', '6', '7', '8', '9', '10', '11', '12', '13', '14', '15', '16', '17')

# Each case: the verdict's inputs and what must hold. `lines` must each be among the excluded lines; `noLines` must not
# match any of them; `counted` must each be among the counted problems, `countedCount` is their number.
$cases = @(
    @{ name = 'excluded-with-problems'
        in = @{ Problems = @((P '5' 'right-settled: ring off screen'), (P '7' 'modal-closed: no ring')); Excluded = $list; Entered = $all }
        code = 0; status = 'PASS'; countedCount = 0
        lines = @('excluded 5 carousel (DW-94): right-settled: ring off screen', 'excluded 7 modal (DW-94): modal-closed: no ring', 'excluded-passed 6 held arrow (DW-94)') },
    @{ name = 'excluded-passed'
        in = @{ Problems = @(); Excluded = $list; Entered = $all }
        code = 0; status = 'PASS'; countedCount = 0
        lines = @('excluded-passed 5 carousel (DW-94)', 'excluded-passed 6 held arrow (DW-94)', 'excluded-passed 7 modal (DW-94)') },
    @{ name = 'excluded-with-problems-gets-no-passed-line'
        in = @{ Problems = @((P '6' 'held arrow: 2 rings')); Excluded = $list; Entered = $all }
        code = 0; status = 'PASS'; countedCount = 0
        lines = @('excluded 6 held arrow (DW-94): held arrow: 2 rings'); noLines = @('^excluded-passed 6 ') },
    @{ name = 'counted-problem'
        in = @{ Problems = @((P '5' 'left-1: ring off screen'), (P '8' 'deliberately broken assertion (-BreakStep 8)')); Excluded = $list; Entered = $all }
        code = 1; status = 'FAIL'; countedCount = 1; headline = 'VERDICT FAIL (1 problems)'
        counted = @('[8] deliberately broken assertion (-BreakStep 8)'); lines = @('excluded 5 carousel (DW-94): left-1: ring off screen') },
    @{ name = 'abort-in-excluded-step'
        in = @{ Problems = @((P '7' 'run aborted: no modal' -Abort)); Excluded = $list; Entered = @('1', '2', '3', '4', '5', '6', '7'); StoppedIn = '7' }
        code = 1; status = 'FAIL'; countedCount = 1
        counted = @('[7] run aborted: no modal'); lines = @('excluded 7 modal (DW-94): run aborted: no modal'); noLines = @('^excluded-passed 7 ', 'the run stopped in this step') },
    @{ name = 'excluded-not-run'
        in = @{ Problems = @((P '3' 'run aborted: no cards' -Abort)); Excluded = $list; Entered = @('1', '2', '3'); StoppedIn = '3' }
        code = 1; status = 'FAIL'; countedCount = 1
        counted = @('[3] run aborted: no cards'); lines = @('excluded 5 carousel (DW-94): did not run', 'excluded 6 held arrow (DW-94): did not run', 'excluded 7 modal (DW-94): did not run'); noLines = @('^excluded-passed ') },
    @{ name = 'gate-gap-only'
        in = @{ Problems = @((P '5' 'right-settled')); Excluded = $list; Entered = $all; NoGate = 'the start gave no profile gate, so the steps of the gate did not run' }
        code = 2; status = 'not applicable'; countedCount = 0; headline = 'VERDICT not applicable: the other steps that are not excluded passed'
        reasons = @('the start gave no profile gate, so the steps of the gate did not run'); lines = @('excluded 5 carousel (DW-94): right-settled') },
    @{ name = 'prompt-gaps-each-on-its-own-line'
        in = @{ Problems = @(); Excluded = $list; Entered = $all; NoGate = 'no gate'; PromptGaps = @('no intro button', 'no next-episode button') }
        code = 2; status = 'not applicable'; countedCount = 0
        reasons = @('no gate', 'no intro button', 'no next-episode button') },
    @{ name = 'not-applicable'
        in = @{ Problems = @((P '6' 'held arrow: 2 rings')); Excluded = $list; Entered = @('1', '2', '3', '4', '5', '6', '7', '8', '9', '10', '11', '12'); StoppedIn = '12'; NotApplicable = 'error: limit' }
        code = 2; status = 'not applicable'; countedCount = 0; headline = 'VERDICT not applicable: error: limit'
        lines = @('excluded 6 held arrow (DW-94): held arrow: 2 rings') },
    @{ name = 'not-applicable-inside-excluded-step'
        in = @{ Problems = @(); Excluded = $list; Entered = @('1', '2', '3', '4', '5', '6', '7'); StoppedIn = '7'; NotApplicable = 'error: limit' }
        code = 2; status = 'not applicable'; countedCount = 0
        lines = @('excluded 7 modal (DW-94): the run stopped in this step', 'excluded-passed 6 held arrow (DW-94)'); noLines = @('^excluded-passed 7 ') },
    @{ name = 'counted-wins-over-not-applicable'
        in = @{ Problems = @((P '9' 'cursor still shown')); Excluded = $list; Entered = $all; NotApplicable = 'error: limit'; NoGate = 'no gate' }
        code = 1; status = 'FAIL'; countedCount = 1; counted = @('[9] cursor still shown'); reasons = @('error: limit', 'no gate') },
    @{ name = 'empty-list'
        in = @{ Problems = @(); Excluded = @(); Entered = $all }
        code = 0; status = 'PASS'; countedCount = 0; headline = 'VERDICT PASS'; lineCount = 0 },
    @{ name = 'empty-list-counts-step-5'
        in = @{ Problems = @((P '5' 'right-settled')); Excluded = @(); Entered = $all }
        code = 1; status = 'FAIL'; countedCount = 1; counted = @('[5] right-settled'); lineCount = 0 },
    @{ name = 'empty-list-gate-gap'
        in = @{ Problems = @(); Excluded = @(); Entered = $all; NoGate = 'no gate' }
        code = 2; status = 'not applicable'; countedCount = 0; headline = 'VERDICT not applicable: the other steps passed'; reasons = @('no gate'); lineCount = 0 },
    @{ name = 'sub-step-covered'
        in = @{ Problems = @((P '13e' 'back home: shell not on top')); Excluded = @([ordered]@{ step = '13'; name = 'back'; dw = 'DW-1' }); Entered = $all }
        code = 0; status = 'PASS'; countedCount = 0; lines = @('excluded 13 back (DW-1): back home: shell not on top') },
    @{ name = 'prefix-not-covered'
        in = @{ Problems = @((P '13' 'back: handled false')); Excluded = @([ordered]@{ step = '1'; name = 'start'; dw = 'DW-1' }); Entered = $all }
        code = 1; status = 'FAIL'; countedCount = 1; counted = @('[13] back: handled false'); lines = @('excluded-passed 1 start (DW-1)') },
    @{ name = 'outside-steps-always-count'
        in = @{ Problems = @((P 'setup' 'robocopy exit code 8'), (P 'cleanup' 'cleanup: access denied'), (P 'end' 'measurements.jsonl: a 26-character identifier')); Excluded = $list; Entered = $all }
        code = 1; status = 'FAIL'; countedCount = 3 },
    @{ name = 'break-step-never-entered'
        in = @{ Problems = @((P 'end' '-BreakStep 8: the run never entered that step')); Excluded = $list; Entered = @('1', '2') }
        code = 1; status = 'FAIL'; countedCount = 1; counted = @('[end] -BreakStep 8: the run never entered that step') }
)

foreach ($c in $cases) {
    $in = $c.in
    $want = @{} + $c
    if ($c.name -ceq $BreakCase) { $want.code = 99 }
    $detail = New-Object System.Collections.Generic.List[string]
    try {
        $v = Get-DpadVerdict @in
        if ($v.code -ne $want.code) { $detail.Add("code $($v.code), expected $($want.code)") }
        if ($v.status -cne $want.status) { $detail.Add("status '$($v.status)', expected '$($want.status)'") }
        if (@($v.counted).Count -ne $want.countedCount) { $detail.Add("counted [$(@($v.counted) -join ' | ')], expected $($want.countedCount)") }
        if ($want.ContainsKey('headline') -and $v.headline -cne $want.headline) { $detail.Add("headline '$($v.headline)'") }
        foreach ($line in @($want.counted)) { if ($null -ne $line -and @($v.counted) -cnotcontains $line) { $detail.Add("no counted '$line' in [$(@($v.counted) -join ' | ')]") } }
        foreach ($line in @($want.lines)) { if ($null -ne $line -and @($v.excludedLines) -cnotcontains $line) { $detail.Add("no line '$line' in [$(@($v.excludedLines) -join ' | ')]") } }
        foreach ($pattern in @($want.noLines)) { if ($null -ne $pattern -and @(@($v.excludedLines) | Where-Object { $_ -cmatch $pattern }).Count -gt 0) { $detail.Add("a line matches '$pattern'") } }
        if ($want.ContainsKey('reasons') -and ((@($v.reasons) -join "`n") -cne (@($want.reasons) -join "`n"))) { $detail.Add("reasons [$(@($v.reasons) -join ' | ')]") }
        if ($want.ContainsKey('lineCount') -and @($v.excludedLines).Count -ne $want.lineCount) { $detail.Add("$(@($v.excludedLines).Count) excluded lines") }
        # One record per exclusion, its result one of the three, and the names in the PASS line.
        if (@($v.excluded).Count -ne @($in.Excluded).Count) { $detail.Add("$(@($v.excluded).Count) excluded records") }
        foreach ($record in @($v.excluded)) { if (@('excluded', 'excluded-passed', 'not-run') -cnotcontains $record.result) { $detail.Add("result '$($record.result)'") } }
        foreach ($entry in @($in.Excluded)) { if ($v.excludedNames -notlike ('*{0} {1} ({2})*' -f $entry.step, $entry.name, $entry.dw)) { $detail.Add("excludedNames '$($v.excludedNames)' misses $($entry.step)") } }
    }
    catch { $detail.Add('THROW: ' + $_.Exception.Message) }
    Report -Name ('case {0}' -f $c.name) -Ok ($detail.Count -eq 0) -Detail ($detail -join '; ')
}

# PASS claims: no claim of an excluded step, or of a step holding an excluded sub-step.
$claims = @(@{ step = '4'; text = 'c4' }, @{ step = '5'; text = 'c5' }, @{ step = '6'; text = 'c6' }, @{ step = '7'; text = 'c7' }, @{ step = '8'; text = 'c8' }, @{ step = '13'; text = 'c13' })
foreach ($pc in @(
        @{ name = 'steps 5-7 excluded'; excluded = $list; want = 'c4,c8,c13' },
        @{ name = 'sub-step 13e excluded'; excluded = @([ordered]@{ step = '13e'; name = 'back home'; dw = 'DW-1' }); want = 'c4,c5,c6,c7,c8' },
        @{ name = 'empty list'; excluded = @(); want = 'c4,c5,c6,c7,c8,c13' })) {
    try { $got = @(Get-PassClaims -Claims $claims -Excluded $pc.excluded) -join ',' } catch { $got = 'THROW: ' + $_.Exception.Message }
    Report -Name ('pass-claims {0}' -f $pc.name) -Ok ($got -ceq $pc.want) -Detail "got [$got], expected [$($pc.want)]"
}

# The recording path of the script: Enter-Step, Problem, the top-level catch and the verdict call, as the script runs them.
$tries = @($ast.EndBlock.Statements | Where-Object { $_ -is [System.Management.Automation.Language.TryStatementAst] -and $_.CatchClauses.Count -eq 1 })
$verdictCalls = @($ast.FindAll({ param($n) $n -is [System.Management.Automation.Language.AssignmentStatementAst] -and $n.Left.Extent.Text -eq '$verdict' }, $true))
function Reset-Recording {
    $script:ExcludedSteps = $list
    $script:problems = New-Object System.Collections.Generic.List[object]
    $script:enteredSteps = New-Object System.Collections.Generic.List[string]
    $script:promptGaps = New-Object System.Collections.Generic.List[string]
    $script:currentStep = 'setup'; $script:stoppedIn = ''; $script:notApplicable = ''; $script:noGate = ''; $script:breakStepEntered = $false
    $script:BreakStep = ''
}
try {
    if ($tries.Count -ne 1) { throw "$($tries.Count) top-level try with one catch" }
    if ($verdictCalls.Count -ne 1) { throw "$($verdictCalls.Count) assignments of `$verdict" }
    $catchRun = [scriptblock]::Create("try { throw 'boom' } catch {`n" + $tries[0].CatchClauses[0].Body.Extent.Text.Trim().TrimStart('{').TrimEnd('}') + "`n}")
    Reset-Recording
    Enter-Step -Id '6' -Title 'held right'
    Problem 'x'
    . $catchRun
    . ([scriptblock]::Create($verdictCalls[0].Extent.Text))
    $ok = $verdict.code -eq 1 -and @($verdict.counted) -ccontains '[6] run aborted: boom' -and @($verdict.counted).Count -eq 1 -and @($verdict.excludedLines) -ccontains 'excluded 6 held arrow (DW-94): x' -and $script:stoppedIn -ceq '6'
    Report -Name 'record-abort-in-excluded-step' -Ok $ok -Detail ("code $($verdict.code), stoppedIn '$($script:stoppedIn)', counted [$(@($verdict.counted) -join ' | ')], lines [$(@($verdict.excludedLines) -join ' | ')]")
}
catch { Report -Name 'record-abort-in-excluded-step' -Ok $false -Detail ('THROW: ' + $_.Exception.Message) }
try {
    Reset-Recording
    $script:BreakStep = '8'
    Enter-Step -Id '8' -Title 'raw keys'
    . ([scriptblock]::Create($verdictCalls[0].Extent.Text))
    $ok = $verdict.code -eq 1 -and @($verdict.counted) -ccontains '[8] deliberately broken assertion (-BreakStep 8)' -and $script:breakStepEntered -eq $true
    Report -Name 'record-break-step' -Ok $ok -Detail ("code $($verdict.code), counted [$(@($verdict.counted) -join ' | ')]")
}
catch { Report -Name 'record-break-step' -Ok $false -Detail ('THROW: ' + $_.Exception.Message) }
# An excluded step that `Enter-Step` entered with no problem is `excluded-passed`; one it never entered did not run.
try {
    Reset-Recording
    Enter-Step -Id '5' -Title 'carousel'
    Enter-Step -Id '6' -Title 'held right'
    . ([scriptblock]::Create($verdictCalls[0].Extent.Text))
    $wantLines = @('excluded-passed 5 carousel (DW-94)', 'excluded-passed 6 held arrow (DW-94)', 'excluded 7 modal (DW-94): did not run')
    $ok = $verdict.code -eq 0 -and (@($verdict.excludedLines) -join ' | ') -ceq ($wantLines -join ' | ')
    Report -Name 'record-excluded-passed' -Ok $ok -Detail ("code $($verdict.code), lines [$(@($verdict.excludedLines) -join ' | ')]")
}
catch { Report -Name 'record-excluded-passed' -Ok $false -Detail ('THROW: ' + $_.Exception.Message) }

# The end of the run, as the script runs it after `finally`: the step is `end`, and a `-BreakStep` id the run never
# entered is a counted problem, or only a note when the run stopped as not applicable.
$endStatements = @($ast.EndBlock.Statements | Where-Object {
        ($_ -is [System.Management.Automation.Language.AssignmentStatementAst] -and $_.Extent.Text -ceq "`$script:currentStep = 'end'") -or
        ($_ -is [System.Management.Automation.Language.IfStatementAst] -and $_.Clauses[0].Item1.Extent.Text -match 'breakStepEntered') })
foreach ($ec in @(
        @{ name = 'record-break-step-never-entered'; enter = ''; na = ''; code = 1; counted = @('[end] -BreakStep 8: the run never entered that step') },
        @{ name = 'record-break-step-never-entered-not-applicable'; enter = ''; na = 'error: limit'; code = 2; counted = @() },
        @{ name = 'record-break-step-entered-adds-nothing-at-end'; enter = '8'; na = ''; code = 1; counted = @('[8] deliberately broken assertion (-BreakStep 8)') })) {
    try {
        if ($endStatements.Count -ne 2) { throw "$($endStatements.Count) of the 2 end-of-run statements" }
        Reset-Recording
        $script:BreakStep = '8'
        if ($ec.enter.Length -gt 0) { Enter-Step -Id $ec.enter -Title 'raw keys' }
        $script:notApplicable = $ec.na
        foreach ($statement in $endStatements) { . ([scriptblock]::Create($statement.Extent.Text)) }
        . ([scriptblock]::Create($verdictCalls[0].Extent.Text))
        $got = @($verdict.counted) -join ' | '
        $ok = $verdict.code -eq $ec.code -and $got -ceq (@($ec.counted) -join ' | ') -and $script:currentStep -ceq 'end'
        Report -Name $ec.name -Ok $ok -Detail "code $($verdict.code), step '$($script:currentStep)', counted [$got]"
    }
    catch { Report -Name $ec.name -Ok $false -Detail ('THROW: ' + $_.Exception.Message) }
}

# The script's own call, on the List types the script fills: Windows PowerShell 5.1 rejects some ways of passing them.
try {
    if ($verdictCalls.Count -ne 1) { throw "$($verdictCalls.Count) assignments of `$verdict" }
    $ExcludedSteps = $list
    $problems = New-Object System.Collections.Generic.List[object]
    $problems.Add((P '5' 'right-settled'))
    $problems.Add((P '8' 'deliberately broken assertion (-BreakStep 8)'))
    $enteredSteps = New-Object System.Collections.Generic.List[string]
    foreach ($id in $all) { $enteredSteps.Add($id) }
    $promptGaps = New-Object System.Collections.Generic.List[string]
    $script:stoppedIn = ''; $script:notApplicable = ''; $script:noGate = ''
    . ([scriptblock]::Create($verdictCalls[0].Extent.Text))
    $ok = $verdict.code -eq 1 -and @($verdict.counted).Count -eq 1 -and @($verdict.excludedLines) -ccontains 'excluded 5 carousel (DW-94): right-settled'
    Report -Name 'script-call' -Ok $ok -Detail ("code $($verdict.code), counted [$(@($verdict.counted) -join ' | ')]")
}
catch { Report -Name 'script-call' -Ok $false -Detail ('THROW: ' + $_.Exception.Message) }

# The summary record must serialise with its arrays intact on Windows PowerShell 5.1.
try {
    $v = Get-DpadVerdict -Problems @((P '5' 'only one')) -Excluded @($list[0]) -Entered $all
    $json = [ordered]@{ problems = @($v.counted); excluded = @($v.excluded) } | ConvertTo-Json -Compress -Depth 8
    $back = $json | ConvertFrom-Json
    $ok = ($json -like '*"problems":`[`]*') -and ($json -like '*"problems":`["only one"`]*') -and @($back.excluded).Count -eq 1 -and $back.excluded[0].result -eq 'excluded'
    Report -Name 'summary-json' -Ok $ok -Detail $json
}
catch { Report -Name 'summary-json' -Ok $false -Detail ('THROW: ' + $_.Exception.Message) }

if ($BreakCase.Length -gt 0 -and @($cases | Where-Object { $_.name -ceq $BreakCase }).Count -eq 0) { Report -Name "break-case $BreakCase" -Ok $false -Detail 'no case of that name' }

if ($failures -gt 0) { Write-Host "FAILED: $failures case(s)"; exit 1 }
Write-Host 'All verdict cases passed.'
exit 0
