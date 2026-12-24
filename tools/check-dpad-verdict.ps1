<#
.SYNOPSIS
    Self-test of the verdict of tools/check-netflix-dpad.ps1 (story 7.26, DW-96): the exit code is a regression gate with an
    explicit list of known red steps.

.DESCRIPTION
    Takes the pure rules `Test-StepCovered`, `Find-StepExclusion`, `Get-DpadVerdict`, `Get-PassClaims`, `Get-MapItemExclusion`, `Get-MapExclusions`, `Get-PartialStepReason` and `Get-DpadStepResults`
    (tools/check-netflix-dpad/verdict.ps1 since ticket 3.16), the recording path (`Note` from `tools/MediaStation.Checks.psm1`, as the script imports it,
    `Add-ProblemRecord`, `Problem`, `Enter-Step`, `Write-DpadSteps`, the body of `Stop-CouldNotRun`, the body of the run's top-level catch, the end-of-run
    `-BreakStep` check, the `$verdict =` call, the top-level `Write-DpadSteps` call) and the `$Steps` literal out of the AST of the script and its files, and runs
    synthetic cases, one per row of the story's I/O matrix and a few more, printing one `CASE PASS|FAIL <case>` line per case (Write-CaseResult, ticket 3.4).
    Each function has exactly one definition in the script and its files together. It also checks that no `Note '=== ` step
    header is left and that the `Enter-Step -Id` literals are unique, with the whole-step ids exactly 1 to 17 in order,
    so a header removed between two steps leaves a gap instead of handing its step's problems to the step before, and a
    removed last step leaves the list short.
    The case `old-list-gone` checks that the script and its files have no variable of the old list of known red steps (ticket 3.16) and one top-level
    assignment of `$mapExcluded` in the script; `map-list` reads the real tools/coverage-map.json with `Get-MapExclusions`: no problem, and entries with a
    `step` matching `^\d+[a-z]?\d*$`, a non-empty `name` and a `dw` matching `^DW-\d+$`, with no step twice (an empty list is allowed). The `map-exclusions:`
    cases run `Get-MapExclusions` on small maps: an entry, no `excluded` field, another check, a step that is not numbered, a step that is not in `$Steps`,
    a `dw` that is not `DW-<n>`, a text that is not JSON, and the verdict that the entries give. Since ticket 6.7 (AD-22, DW-453) `excluded` is allowed only on a `live-only` or `gap` item of a check step:
    the cases `map-exclusions: covered`, `map-exclusions: desktop` and `map-exclusions: gap` and the case `map-item-exclusion` (the rows of `Get-MapItemExclusion`, the rule that tools/live-run.ps1 reads too).
    The `$Steps` of the script is read by `Read-StepsDeclaration` (the rule of Read-TopLevelList of tools/test-coverage-map.ps1: the begin, process and end blocks, a scope prefix, a type), and both readers run on
    the rows of tools/fixtures/steps-declarations.json: the case `steps-table` here, and the case of the same name there; `steps-table-old-rule-is-red` proves that the reader of before the ticket (the end block, the exact text) differs from the table. Nothing is started, no Netflix, no app,
    no log. The case `record-step-starts` (ticket 8.19) checks that each `Enter-Step` adds its id and its time in ms UTC
    to `$stepStarts`, in order, which step 11 uses to name the step of a stray page key.

    The `steps:` cases (ticket 3.16, AD-22) run `Write-DpadSteps` on artificial facts and read its output (`6>&1`): the lines are those of `$Steps` in order,
    each of the shape that `Get-StepLineProblems` of the module accepts, with the result of the rules of `Get-DpadStepResults` (a problem of a step, of a
    sub-step and of no step, a run that stopped with a text of `Get-StopReason`: `COULD-NOT-RUN` with the reason `limit` or `no-session`, `FAIL` for a text
    of the product or with no row, a run that did not get to a step, a step that ran in part (NOT-APPLICABLE with the reason `no-profile`, `busy` or `not-selected`; ticket 6.22), a run that could not start with the reason `lock`, `busy` or
    none, which is `FAIL`; ticket 6.2). The case `record-steps` runs the recording path of the script and its
    own top-level `Write-DpadSteps` call, `record-steps-could-not-run` the body of `Stop-CouldNotRun` (20 STEP lines, then the VERDICT line, and `exit 2` last),
    and `stop-step-reasons` reads the 17 calls of `Stop-CouldNotRun` from the AST for their `-StepReason`.

    The cases `producer-texts: step 14` and `producer-texts: step 15` (backlog-54, DW-500) collect from the AST of the script and its files every text that is
    added to `$promptGaps` or assigned to `$watchKeysNotApplicable`, put samples in its variables, run it through `Get-PartialStepReason` and
    `Get-DpadStepResults`, and compare the reason with the row of the table. A text with no row, a row with no producer, a write of those variables in a form
    the collector does not know and a variable with no sample are problems. `producer-texts-rule` demands a problem for each mutation of the two step files
    and of the table, in memory.

    The cases `early-exit-split-file-missing`, `early-exit-split-file-parse-error`, `early-exit-map-wrong-excluded` and `early-exit-map-missing` (backlog-42, DW-451, AD-22) run a copy of the script,
    the module, the folder and a map in %TEMP% with one change, as a child of this edition with -Manual (it stops before the lock wait, the app, Edge and the account), and check the exit code 1, one
    `STEP <id> FAIL` line for each step of `$Steps` in order (`Get-StepLineProblems` finds nothing), and the message (`missing `, `parse errors in `, `map: `) once, after the last STEP line.

    Since story 7.31 the script dot-sources its helpers and steps from tools/check-netflix-dpad/, one line per file,
    `. (Join-Path $dpadDir '<name>')`: the helper files at the top level, the step files inside the try, in step order.
    This self-test reads those lines from the script's AST, in order, and parses each file. The header and id checks
    above run over the script and then the files in that order. The verdict rules (verdict.ps1), the catch, the end-of-run statements and
    the `$verdict =` call still come from the script itself. The case `split-files` checks that every listed file exists
    and parses; that every listed file and the script itself are ASCII without a BOM and have at most 600 lines; that every
    *.ps1 in the folder is listed exactly once; that `$dpadFiles` of the missing-file check names the same files in the
    same order; that the script and the helper files have no `Enter-Step`; that each file's first statement is its
    guard against being run directly; and that no file has a `return` or `exit` at its own top level, which in a
    dot-sourced file ends only that file while the run goes on with the next one. The `split-files-*` cases run the same
    check on a copy of the script and its folder under %TEMP% (deleted afterwards): unchanged it reports nothing, and an
    unlisted file, a removed guard, two names swapped in `$dpadFiles`, a deleted listed file and a top-level `return` in a
    step file must each be reported.

    The cases use their own exclusion lists (steps 5, 6 and 7 with DW-94, the list of story 7.26, and entries of step 14
    with and without the optional `problem` prefix of DW-373), so they do not depend on what the map holds today.
    The `problem` cases check that only the problems that start with the prefix are excluded (Ordinal), that a problem
    of the same step with another start is counted, and that `watch-keys-r5:` and `watch-keys-next-late:`, which guard
    the account, are counted in every case. The `list-shape` cases check that `problem` matches `^[a-z0-9-]+:$`.

    Exit code 0 only when every case passes, else 1.

.PARAMETER BreakCase
    Test only: the name of a case whose expectation is turned wrong, to prove that a failing case gives exit code 1.
    `split-files` lowers its line limit to 0, so every file is too long. A name of a `steps:` case (for example `steps: a full run`) turns the first
    line of its expected list wrong.

.EXAMPLE
    powershell -NoProfile -ExecutionPolicy Bypass -File tools/check-dpad-verdict.ps1

.EXAMPLE
    powershell -NoProfile -ExecutionPolicy Bypass -File tools/check-dpad-verdict.ps1 -BreakCase counted-problem
#>
param([string]$BreakCase = '')

$ErrorActionPreference = 'Stop'
# Note comes from the module, like in the script; the rest of the recording path from the script's AST.
Import-Module (Join-Path $PSScriptRoot 'MediaStation.Checks.psm1') -Force -DisableNameChecking
# Ticket 3.4: every case prints one CASE line through Write-CaseResult; one ledger for the run, so a case name cannot be printed twice.
$caseLedger = New-Object 'System.Collections.Generic.HashSet[string]' ([System.StringComparer]::Ordinal)
$scriptPath = Join-Path $PSScriptRoot 'check-netflix-dpad.ps1'
$failures = 0

$tokens = $null
$errors = $null
$ast = [System.Management.Automation.Language.Parser]::ParseFile($scriptPath, [ref]$tokens, [ref]$errors)
if ($errors.Count -gt 0) { Write-CaseResult -Name 'parse' -Result FAIL -Detail "$($errors.Count) parse errors in check-netflix-dpad.ps1: $($errors[0].Message)" -Ledger $caseLedger; exit 1 }

# The split files (story 7.31): every `. (Join-Path $dpadDir '<name>')` of the script, in source order. A helper file is
# dot-sourced at the top level, a step file inside the try; any other dot-source is a problem of `split-files`.
$dpadDir = Join-Path $PSScriptRoot 'check-netflix-dpad'
# verdict.ps1 is the one file that tools/live-run.ps1 dot-sources too (ticket 6.7), so its guard names both scripts.
$guardPattern = '^if \(\$MyInvocation\.InvocationName -ne ''\.''\) \{ throw ''{0} is dot-sourced by tools/check-netflix-dpad\.ps1{1}'' \}$'
$guardEnding = '; run that script\.'
$guardEndingOf = @{ 'verdict.ps1' = ' and tools/live-run\.ps1; run one of them\.' }
function Get-EnterStepCalls([System.Management.Automation.Language.Ast]$Ast) {
    return @($Ast.FindAll({ param($n) $n -is [System.Management.Automation.Language.CommandAst] -and $n.GetCommandName() -eq 'Enter-Step' }, $true))
}

function Get-SplitFiles {
    # The files that the script at $MainPath dot-sources from $Dir, in source order, each parsed ($null ast when it is
    # missing or does not parse), and the problems found on the way.
    param([string]$MainPath, [string]$Dir)
    $mainAst = [System.Management.Automation.Language.Parser]::ParseFile($MainPath, [ref]$null, [ref]$null)
    $runTry = @($mainAst.EndBlock.Statements | Where-Object { $_ -is [System.Management.Automation.Language.TryStatementAst] -and $_.CatchClauses.Count -eq 1 })
    $problems = New-Object System.Collections.Generic.List[string]
    $files = New-Object System.Collections.Generic.List[object]
    foreach ($dot in @($mainAst.FindAll({ param($n) $n -is [System.Management.Automation.Language.CommandAst] -and $n.InvocationOperator -eq [System.Management.Automation.Language.TokenKind]::Dot }, $true))) {
        $name = $null
        $elements = $dot.CommandElements
        if ($elements.Count -eq 1 -and $elements[0] -is [System.Management.Automation.Language.ParenExpressionAst] -and $elements[0].Pipeline -is [System.Management.Automation.Language.PipelineAst] -and $elements[0].Pipeline.PipelineElements.Count -eq 1) {
            $join = $elements[0].Pipeline.PipelineElements[0]
            if ($join -is [System.Management.Automation.Language.CommandAst] -and $join.GetCommandName() -eq 'Join-Path' -and $join.CommandElements.Count -eq 3 -and $join.CommandElements[1].Extent.Text -ceq '$dpadDir' -and $join.CommandElements[2] -is [System.Management.Automation.Language.StringConstantExpressionAst] -and $join.CommandElements[2].StringConstantType -eq 'SingleQuoted') { $name = $join.CommandElements[2].Value }
        }
        if ($null -eq $name) { $problems.Add("line $($dot.Extent.StartLineNumber) dot-sources something other than (Join-Path `$dpadDir '<name>'): $($dot.Extent.Text)"); continue }
        # Where it stands: a statement of the top level, or of the run's try body; nothing deeper.
        $statement = $dot.Parent
        $place = if ($statement.Parent -eq $mainAst.EndBlock) { 'helper' } elseif ($runTry.Count -eq 1 -and $statement.Parent -eq $runTry[0].Body) { 'step' } else { 'elsewhere' }
        if ($place -eq 'elsewhere') { $problems.Add("line $($dot.Extent.StartLineNumber) dot-sources $name neither at the top level nor in the run's try body") }
        $path = Join-Path $Dir $name
        $file = [pscustomobject]@{ name = $name; place = $place; line = $dot.Extent.StartLineNumber; path = $path; ast = $null; text = '' }
        if (-not (Test-Path -LiteralPath $path)) { $problems.Add("$name is missing") }
        else {
            $fileTokens = $null
            $fileErrors = $null
            $file.ast = [System.Management.Automation.Language.Parser]::ParseFile($path, [ref]$fileTokens, [ref]$fileErrors)
            $file.text = [IO.File]::ReadAllText($path)
            if ($fileErrors.Count -gt 0) { $problems.Add("${name}: $($fileErrors.Count) parse errors, the first at line $($fileErrors[0].Extent.StartLineNumber): $($fileErrors[0].Message)"); $file.ast = $null }
        }
        $files.Add($file)
    }
    # Through New-Object: Windows PowerShell 5.1 throws "argument types do not match" on `[pscustomobject]@{ x = @($list) }`.
    return New-Object PSObject -Property ([ordered]@{ ast = $mainAst; files = [object[]]$files.ToArray(); problems = [string[]]$problems.ToArray() })
}

function Get-ShapeProblems {
    # ASCII, no BOM and at most $LineLimit lines.
    param([string]$Path, [string]$Label, [int]$LineLimit)
    $problems = New-Object System.Collections.Generic.List[string]
    $bytes = [IO.File]::ReadAllBytes($Path)
    if ($bytes.Length -ge 3 -and $bytes[0] -eq 0xEF -and $bytes[1] -eq 0xBB -and $bytes[2] -eq 0xBF) { $problems.Add("$Label has a BOM") }
    $text = [System.Text.Encoding]::GetEncoding(28591).GetString($bytes)
    if ([regex]::IsMatch($text, '[^\x00-\x7F]')) { $problems.Add("$Label is not ASCII") }
    $lineCount = @($text -split "`r?`n").Count - [int]($text.EndsWith("`n"))
    if ($lineCount -gt $LineLimit) { $problems.Add("$Label has $lineCount lines, more than $LineLimit") }
    return [string[]]$problems.ToArray()
}

function Get-SplitProblems {
    # Every problem of the split of the script at $MainPath into $Dir: each listed file exists, parses, is ASCII without a
    # BOM and has at most $LineLimit lines, and so does the script; the folder holds no file that is not listed, none
    # twice; `$dpadFiles` of the missing-file check names the same files in the same order; only step files enter a step;
    # each file's first statement is its guard against being run directly; no file has a top-level return or exit.
    param([string]$MainPath, [string]$Dir, [int]$LineLimit)
    $split = Get-SplitFiles -MainPath $MainPath -Dir $Dir
    $problems = New-Object System.Collections.Generic.List[string]
    foreach ($p in $split.problems) { $problems.Add($p) }
    $listed = @($split.files | ForEach-Object { $_.name })
    if ($listed.Count -eq 0) { $problems.Add('the script dot-sources no file of check-netflix-dpad') }
    if (Test-Path -LiteralPath $Dir) {
        $onDisk = @(Get-ChildItem -LiteralPath $Dir -Filter '*.ps1' | ForEach-Object { $_.Name })
        foreach ($name in $onDisk) { if (@($listed | Where-Object { $_ -ceq $name }).Count -ne 1) { $problems.Add("$name is dot-sourced $(@($listed | Where-Object { $_ -ceq $name }).Count) times, expected once") } }
    }
    else { $problems.Add("no folder $Dir") }
    $listAssignment = @($split.ast.EndBlock.Statements | Where-Object { $_ -is [System.Management.Automation.Language.AssignmentStatementAst] -and $_.Left.Extent.Text -ceq '$dpadFiles' })
    if ($listAssignment.Count -ne 1) { $problems.Add("$($listAssignment.Count) top-level assignments of `$dpadFiles, expected 1") }
    else {
        $checkedNames = @(& ([scriptblock]::Create($listAssignment[0].Right.Extent.Text)))
        if (($checkedNames -join ' ') -cne ($listed -join ' ')) { $problems.Add("`$dpadFiles [$($checkedNames -join ' ')] is not the dot-source order [$($listed -join ' ')]") }
    }
    if (@(Get-EnterStepCalls $split.ast).Count -gt 0) { $problems.Add("the script itself has $(@(Get-EnterStepCalls $split.ast).Count) Enter-Step call(s)") }
    foreach ($p in @(Get-ShapeProblems -Path $MainPath -Label (Split-Path -Leaf $MainPath) -LineLimit $LineLimit)) { $problems.Add($p) }
    foreach ($file in @($split.files | Where-Object { $null -ne $_.ast })) {
        foreach ($p in @(Get-ShapeProblems -Path $file.path -Label $file.name -LineLimit $LineLimit)) { $problems.Add($p) }
        if ($file.place -eq 'helper' -and @(Get-EnterStepCalls $file.ast).Count -gt 0) { $problems.Add("the helper file $($file.name) has an Enter-Step call") }
        $first = @($file.ast.EndBlock.Statements | Select-Object -First 1)
        if ($first.Count -eq 0 -or $first[0].Extent.Text -cnotmatch ($guardPattern.Replace('{0}', [regex]::Escape($file.name)).Replace('{1}', $(if ($guardEndingOf.ContainsKey($file.name)) { $guardEndingOf[$file.name] } else { $guardEnding })))) { $problems.Add("the first statement of $($file.name) is not its guard") }
        # Dot-sourced, a return or exit outside every function and script block ends only this file: the run goes on with
        # the next file, and the steps after it in this file never run, with no problem.
        foreach ($stop in @($file.ast.FindAll({ param($n) $n -is [System.Management.Automation.Language.ReturnStatementAst] -or $n -is [System.Management.Automation.Language.ExitStatementAst] }, $true))) {
            $owner = $stop.Parent
            while ($null -ne $owner -and $owner -isnot [System.Management.Automation.Language.ScriptBlockAst]) { $owner = $owner.Parent }
            $kind = if ($stop -is [System.Management.Automation.Language.ReturnStatementAst]) { 'return' } else { 'exit' }
            if ($owner -eq $file.ast) { $problems.Add("$($file.name) line $($stop.Extent.StartLineNumber): $kind at the top level ends only this file, and the run goes on") }
        }
    }
    return [string[]]$problems.ToArray()
}

function Read-StepsDeclaration {
    # Ticket 6.7 (AD-22, DW-439): what the top level of a parsed script declares in `$Steps`, read from its AST (the text is never run). The rule is the one of Read-TopLevelList of tools/test-coverage-map.ps1,
    # and both readers run on the same table of cases, tools/fixtures/steps-declarations.json (the cases `steps-table` here and there): an assignment that is a statement of the begin, process or end block (a
    # name in a function or a script block is a local variable), with or without a scope prefix (script, global, local), a type and any case of the letters; one such assignment, of a literal @(...) of constant
    # strings (no bareword, no variable, no expression) that are ids of the form [0-9A-Za-z][0-9A-Za-z-]*, are not repeated, and are at least one. Returns Declared, Items (the strings, in order) and Problems.
    param([System.Management.Automation.Language.ScriptBlockAst]$Ast)
    $problems = New-Object System.Collections.Generic.List[string]
    $assignments = New-Object System.Collections.Generic.List[object]
    foreach ($block in @($Ast.BeginBlock, $Ast.ProcessBlock, $Ast.EndBlock)) {
        if ($null -eq $block) { continue }
        foreach ($statement in @($block.Statements)) {
            if ($statement -isnot [System.Management.Automation.Language.AssignmentStatementAst]) { continue }
            $target = $statement.Left
            if ($target -is [System.Management.Automation.Language.ConvertExpressionAst]) { $target = $target.Child }
            if ($target -is [System.Management.Automation.Language.VariableExpressionAst] -and $target.VariablePath.UserPath -match '^(?i:(?:script|global|local):)?(?i:Steps)$') { $assignments.Add($statement) }
        }
    }
    if ($assignments.Count -eq 0) { return [pscustomobject]@{ Declared = $false; Items = @(); Problems = @() } }
    if ($assignments.Count -gt 1) { return [pscustomobject]@{ Declared = $false; Items = @(); Problems = @("the top level assigns `$Steps $($assignments.Count) times, expected once") } }
    $value = $assignments[0].Right
    $expression = $null
    if ($value -is [System.Management.Automation.Language.CommandExpressionAst]) { $expression = $value.Expression }
    elseif ($value -is [System.Management.Automation.Language.PipelineAst] -and $value.PipelineElements.Count -eq 1 -and $value.PipelineElements[0] -is [System.Management.Automation.Language.CommandExpressionAst]) { $expression = $value.PipelineElements[0].Expression }
    $literal = $expression -is [System.Management.Automation.Language.ArrayExpressionAst]
    $nodes = New-Object System.Collections.Generic.List[object]
    if ($literal) {
        foreach ($statement in @($expression.SubExpression.Statements)) {
            $inner = $null
            if ($statement -is [System.Management.Automation.Language.PipelineAst] -and $statement.PipelineElements.Count -eq 1 -and $statement.PipelineElements[0] -is [System.Management.Automation.Language.CommandExpressionAst]) { $inner = $statement.PipelineElements[0].Expression }
            if ($inner -is [System.Management.Automation.Language.ArrayLiteralAst]) { foreach ($element in $inner.Elements) { $nodes.Add($element) } }
            elseif ($null -ne $inner) { $nodes.Add($inner) }
            else { $literal = $false }
        }
    }
    $items = New-Object System.Collections.Generic.List[string]
    if ($literal) {
        foreach ($node in $nodes) {
            if ($node -is [System.Management.Automation.Language.StringConstantExpressionAst] -and $node.StringConstantType -ne [System.Management.Automation.Language.StringConstantType]::BareWord) { $items.Add([string]$node.Value) } else { $literal = $false }
        }
    }
    if (-not $literal) { $problems.Add('$Steps must be a literal @(...) of constant strings') }
    elseif ($items.Count -eq 0) { $problems.Add('$Steps is empty') }
    else {
        $seen = New-Object 'System.Collections.Generic.HashSet[string]' ([System.StringComparer]::Ordinal)
        foreach ($item in $items) {
            if ($item -cnotmatch '^[0-9A-Za-z][0-9A-Za-z-]*\z') { $problems.Add("the step '$item' is not an id of the form [0-9A-Za-z][0-9A-Za-z-]*") }
            if (-not $seen.Add($item)) { $problems.Add("the step '$item' is in `$Steps twice") }
        }
    }
    return [pscustomobject]@{ Declared = ($problems.Count -eq 0); Items = $items.ToArray(); Problems = $problems.ToArray() }
}

$parsedFiles = @((Get-SplitFiles -MainPath $scriptPath -Dir $dpadDir).files | Where-Object { $null -ne $_.ast })

# The pure rules and the recording path, from the script and its files (verdict.ps1 holds the rules): each has exactly one definition in them together.
# `$Steps` comes from the literal at the top level of the script, as the module's Get-StepLineProblems wants it.
$stepsDeclaration = Read-StepsDeclaration -Ast $ast
if (-not $stepsDeclaration.Declared) { Write-CaseResult -Name 'extract' -Result FAIL -Detail "the top level of check-netflix-dpad.ps1 has no good declaration of `$Steps: $(if (@($stepsDeclaration.Problems).Count -gt 0) { @($stepsDeclaration.Problems) -join '; ' } else { 'no assignment of $Steps in the begin, process or end block' })" -Ledger $caseLedger; exit 1 }
$dpadStepList = @($stepsDeclaration.Items)
# Set-Variable, not an assignment: tools/test-coverage-map.ps1 (strict mode, ticket 3.22) lets a pure check (a row of $pureCheckTable in tools/run-gates.ps1) use Set-Variable
# but not assign `$Steps` at the top level, because it wants a map item for each step of such an assignment, and this self-test has no steps of its own.
# The functions taken from the script read `$Steps` from this scope.
Set-Variable -Name 'Steps' -Scope Script -Value $dpadStepList
$extractAsts = @(@($ast) + @($parsedFiles | ForEach-Object { $_.ast }))
foreach ($name in 'Test-StepCovered', 'Find-StepExclusion', 'Get-DpadVerdict', 'Get-PassClaims', 'Get-MapItemExclusion', 'Get-MapExclusions', 'Get-PartialStepReason', 'Get-DpadStepResults', 'Add-ProblemRecord', 'Problem', 'Enter-Step', 'Write-DpadSteps') {
    $fn = @($extractAsts | ForEach-Object { $_.FindAll({ param($n) $n -is [System.Management.Automation.Language.FunctionDefinitionAst] -and $n.Name -eq $name }, $true) })
    if ($fn.Count -ne 1) { Write-CaseResult -Name 'extract' -Result FAIL -Detail "$($fn.Count) definitions of $name" -Ledger $caseLedger; exit 1 }
    . ([scriptblock]::Create($fn[0].Extent.Text))
}

# The name of the old list of known red steps, `$ExcludedSteps` (the list of story 7.26, gone since ticket 3.16, AD-22), is built from two parts, so that
# `git grep` finds only the comments that tell its history; this script reads the name as text, never as a variable.
$oldListName = 'Excluded' + 'Steps'

function Report {
    param([string]$Name, [bool]$Ok, [string]$Detail = '')
    if ($Ok) { Write-CaseResult -Name $Name -Result PASS -Ledger $caseLedger }
    else { $script:failures++; Write-CaseResult -Name $Name -Result FAIL -Detail $Detail -Ledger $caseLedger }
}

# The shape of a list: the problems found in it, '' when it is right. An entry may have `problem`, a message prefix (DW-373).
function Get-ListShapeProblems([object[]]$List) {
    $seen = @{}
    $found = ''
    foreach ($entry in $List) {
        $step = [string]$entry.step
        if ($step -cnotmatch '^\d+[a-z]?\d*$') { $found += "step '$step' does not match; " }
        if ([string]::IsNullOrWhiteSpace([string]$entry.name)) { $found += "step '$step' has no name; " }
        if ([string]$entry.dw -cnotmatch '^DW-\d+$') { $found += "step '$step' has dw '$($entry.dw)'; " }
        if ($null -ne $entry.problem -and [string]$entry.problem -cnotmatch '^[a-z0-9-]+:$') { $found += "step '$step' has problem '$($entry.problem)'; " }
        if ($seen.ContainsKey($step)) { $found += "step '$step' twice; " }
        $seen[$step] = $true
    }
    return $found
}

# The old list is gone from the script and its files, and the script has one top-level assignment of `$mapExcluded`, the list that it builds from the map.
$oldVariables = @($extractAsts | ForEach-Object { $_.FindAll({ param($n) $n -is [System.Management.Automation.Language.VariableExpressionAst] -and $n.VariablePath.UserPath -match ('^(script:)?' + $oldListName + '\z') }, $true) })
$mapAssignmentsTop = @($ast.EndBlock.Statements | Where-Object { $_ -is [System.Management.Automation.Language.AssignmentStatementAst] -and $_.Left.Extent.Text -ceq '$mapExcluded' })
$mapAssignmentsFiles = @($parsedFiles | ForEach-Object { $_.ast.FindAll({ param($n) $n -is [System.Management.Automation.Language.AssignmentStatementAst] -and $n.Left.Extent.Text -match '^\$(script:)?mapExcluded\z' }, $true) })
Report -Name 'old-list-gone' -Ok ($oldVariables.Count -eq 0 -and $mapAssignmentsTop.Count -eq 1 -and $mapAssignmentsFiles.Count -eq 0) -Detail "$($oldVariables.Count) variables of the old list (expected 0), $($mapAssignmentsTop.Count) top-level assignments of `$mapExcluded in the script (expected 1), $($mapAssignmentsFiles.Count) in its files (expected 0)"

# The real map (ticket 3.16): Get-MapExclusions reads it with no problem, and its entries have the shape of a list.
$realMap = Get-MapExclusions -MapText ([IO.File]::ReadAllText((Join-Path $PSScriptRoot 'coverage-map.json'))) -Steps $Steps
$mapEntries = @($realMap.entries)
$listDetail = (@($realMap.problems) -join '; ') + (Get-ListShapeProblems $mapEntries)
# The name of a case is its id in the inventory and in the map, so it has no count and no list; a FAIL shows them in its detail.
$mapListed = '{0} entries: {1}' -f $mapEntries.Count, ((@($mapEntries | ForEach-Object { '{0} {1} {2}' -f $_.step, $_.name, $_.dw })) -join ', ')
Report -Name 'map-list' -Ok ($listDetail.Length -eq 0) -Detail ($mapListed + ': ' + $listDetail)

# The split files, on the real tree.
$lineLimit = if ($BreakCase -ceq 'split-files') { 0 } else { 600 }
$listed = @((Get-SplitFiles -MainPath $scriptPath -Dir $dpadDir).files | ForEach-Object { $_.name })
$splitProblems = @(Get-SplitProblems -MainPath $scriptPath -Dir $dpadDir -LineLimit $lineLimit)
Report -Name 'split-files' -Ok ($splitProblems.Count -eq 0) -Detail (('{0} files: {1}: ' -f $listed.Count, ($listed -join ' ')) + ($splitProblems -join '; '))

# The same check on a temp copy of the script and its folder, each case with one change that it must report. Nothing runs.
$copyRoot = Join-Path $env:TEMP ('check-dpad-verdict-' + [Guid]::NewGuid().ToString('N'))
$ascii = New-Object System.Text.ASCIIEncoding
$copyCases = @(
    @{ name = 'split-files-copy-unchanged'; want = ''
        change = { param($Main, $Dir) } },
    @{ name = 'split-files-unlisted-file'; want = '^steps-99-unlisted\.ps1 is dot-sourced 0 times, expected once$'
        change = { param($Main, $Dir) [IO.File]::WriteAllText((Join-Path $Dir 'steps-99-unlisted.ps1'), "# listed nowhere`r`n", $ascii) } },
    @{ name = 'split-files-no-guard'; want = '^the first statement of steps-14-watch-keys\.ps1 is not its guard$'
        change = { param($Main, $Dir) $p = Join-Path $Dir 'steps-14-watch-keys.ps1'; [IO.File]::WriteAllText($p, ([regex]::Replace([IO.File]::ReadAllText($p), '(?m)^if \(\$MyInvocation\.InvocationName [^\r\n]*\r?\n', '')), $ascii) } },
    @{ name = 'split-files-list-order'; want = '^\$dpadFiles \[.*steps-15-episode-prompts\.ps1 steps-14-watch-keys\.ps1.*\] is not the dot-source order'
        change = { param($Main, $Dir) [IO.File]::WriteAllText($Main, [IO.File]::ReadAllText($Main).Replace("'steps-14-watch-keys.ps1', 'steps-15-episode-prompts.ps1'", "'steps-15-episode-prompts.ps1', 'steps-14-watch-keys.ps1'"), $ascii) } },
    @{ name = 'split-files-listed-file-missing'; want = '^steps-11-search\.ps1 is missing$'
        change = { param($Main, $Dir) Remove-Item -LiteralPath (Join-Path $Dir 'steps-11-search.ps1') } },
    @{ name = 'split-files-top-level-return'; want = '^steps-12-13-errors-back\.ps1 line \d+: return at the top level ends only this file, and the run goes on$'
        change = { param($Main, $Dir) $p = Join-Path $Dir 'steps-12-13-errors-back.ps1'; [IO.File]::WriteAllText($p, [IO.File]::ReadAllText($p) + 'if ($null -eq $app) { return }' + "`r`n", $ascii) } }
)
try {
    $k = 0
    foreach ($cc in $copyCases) {
        $k++
        try {
            $caseDir = Join-Path $copyRoot ([string]$k)
            [void](New-Item -ItemType Directory -Path $caseDir -Force)
            $copyMain = Join-Path $caseDir 'check-netflix-dpad.ps1'
            $copyDir = Join-Path $caseDir 'check-netflix-dpad'
            Copy-Item -LiteralPath $scriptPath -Destination $copyMain
            Copy-Item -LiteralPath $dpadDir -Destination $copyDir -Recurse
            & $cc.change $copyMain $copyDir
            $got = @(Get-SplitProblems -MainPath $copyMain -Dir $copyDir -LineLimit 600)
            $ok = if ($cc.want.Length -eq 0) { $got.Count -eq 0 } else { @($got | Where-Object { $_ -cmatch $cc.want }).Count -eq 1 }
            $expected = if ($cc.want.Length -eq 0) { 'no problem' } else { "a problem matching '$($cc.want)'" }
            Report -Name ('case {0}' -f $cc.name) -Ok $ok -Detail "expected $expected, got [$($got -join ' | ')]"
        }
        catch { Report -Name ('case {0}' -f $cc.name) -Ok $false -Detail ('THROW: ' + $_.Exception.Message) }
    }
}
finally { Remove-Item -LiteralPath $copyRoot -Recurse -Force -ErrorAction SilentlyContinue }

# Step headers: every one an Enter-Step with its own id, so no step's problems fall to the step before it. The script
# and then its files in dot-source order, which is the order the run enters them.
$sources = @(@([pscustomobject]@{ name = 'check-netflix-dpad.ps1'; ast = $ast; text = [IO.File]::ReadAllText($scriptPath) }) + $parsedFiles)
$oldHeaders = 0
foreach ($source in $sources) { $oldHeaders += @([regex]::Matches($source.text, "Note '=== ")).Count }
Report -Name 'no-note-headers' -Ok ($oldHeaders -eq 0) -Detail "$oldHeaders Note '=== header(s) left"
$stepIds = @($sources | ForEach-Object { Get-EnterStepCalls $_.ast } | ForEach-Object {
    $elements = $_.CommandElements
    for ($k = 0; $k -lt $elements.Count - 1; $k++) { if ($elements[$k] -is [System.Management.Automation.Language.CommandParameterAst] -and $elements[$k].ParameterName -eq 'Id') { $elements[$k + 1].Extent.Text.Trim("'") } }
})
$duplicates = @($stepIds | Group-Object | Where-Object { $_.Count -gt 1 } | ForEach-Object { $_.Name })
# Whole-step ids in source order are exactly 1..$stepCount, the steps of the script's help: a removed header, or one the
# extraction cannot read, leaves a gap, and a removed last step a short list. A new step raises $stepCount.
$stepCount = 17
$wholeIds = @($stepIds | Where-Object { $_ -cmatch '^\d+$' })
$inOrder = ($wholeIds -join ' ') -ceq ((1..$stepCount) -join ' ')
Report -Name ('enter-step-ids ({0}: {1})' -f $stepIds.Count, ($stepIds -join ' ')) -Ok ($stepIds.Count -gt 0 -and $duplicates.Count -eq 0 -and $inOrder) -Detail ("duplicates: " + ($duplicates -join ', ') + "; whole-step ids 1..$stepCount in order: $inOrder")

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
$prefixList = @([ordered]@{ step = '14'; name = 'paused left'; dw = 'DW-1'; problem = 'watch-keys-paused-left:' })
$wholeStepList = @([ordered]@{ step = '14'; name = 'paused left'; dw = 'DW-1' })

# Get-MapExclusions on the text of a small map (ticket 3.16): the entries `<step> <name> <dw>` and the start of each problem that it must give.
function New-MapText { param([string[]]$Items) return '{"schemaVersion":1,"items":[' + ($Items -join ',') + ']}' }
function New-MapItem { param([string]$Id, [string]$Excluded = '', [string]$Status = 'live-only') $extra = if ($Excluded.Length -gt 0) { ',"excluded":"' + $Excluded + '"' } else { '' }; return '{"id":"' + $Id + '","status":"' + $Status + '","reason":"r","run":"tools/x.ps1"' + $extra + '}' }
$excludedStepMap = New-MapText @((New-MapItem 'check-netflix-dpad#5' 'DW-94'), (New-MapItem 'check-netflix-dpad#6'))
$mapCases = @(
    @{ name = 'map-exclusions: an excluded step'; text = $excludedStepMap; entries = @('5 check-netflix-dpad#5 DW-94'); problems = @() },
    @{ name = 'map-exclusions: no excluded field'; text = (New-MapText @((New-MapItem 'check-netflix-dpad#5'), (New-MapItem 'check-netflix-dpad#6'))); entries = @(); problems = @() },
    @{ name = 'map-exclusions: another check'; text = (New-MapText @((New-MapItem 'check-netflix-screens#5' 'DW-1'))); entries = @(); problems = @() },
    @{ name = 'map-exclusions: a step that is not numbered'; text = (New-MapText @((New-MapItem 'check-netflix-dpad#cleanup' 'DW-1'))); entries = @(); problems = @('check-netflix-dpad#cleanup: excluded needs a numbered step of $Steps') },
    @{ name = 'map-exclusions: a step not in $Steps'; text = (New-MapText @((New-MapItem 'check-netflix-dpad#18' 'DW-1'))); entries = @(); problems = @('check-netflix-dpad#18: excluded needs a numbered step of $Steps') },
    @{ name = 'map-exclusions: a dw that is not DW-n'; text = (New-MapText @((New-MapItem 'check-netflix-dpad#5' '94'))); entries = @(); problems = @('check-netflix-dpad#5: excluded must be DW-<n>') },
    # Ticket 6.7 (AD-22, DW-453): `excluded` only on a live-only or gap item of a check step. A `desktop:` item is never read by this check (its id is not `check-netflix-dpad#<step>`); the map test holds the rule for it.
    @{ name = 'map-exclusions: covered'; text = (New-MapText @((New-MapItem 'check-netflix-dpad#5' 'DW-94' 'covered'))); entries = @(); problems = @('check-netflix-dpad#5: excluded is allowed only for a live-only or gap item of a check step') },
    @{ name = 'map-exclusions: desktop'; text = (New-MapText @((New-MapItem 'desktop:check-netflix-dpad#5' 'DW-94'), (New-MapItem 'desktop:MediaStation.App.Tests.OskKeyShapeTests' 'DW-94'))); entries = @(); problems = @() },
    @{ name = 'map-exclusions: gap'; text = (New-MapText @((New-MapItem 'check-netflix-dpad#5' 'DW-94' 'gap'))); entries = @('5 check-netflix-dpad#5 DW-94'); problems = @() },
    @{ name = 'map-exclusions: not JSON'; text = '{'; entries = @(); problems = @('the map is not JSON') }
)
foreach ($mc in $mapCases) {
    $detail = New-Object System.Collections.Generic.List[string]
    try {
        $got = Get-MapExclusions -MapText $mc.text -Steps $Steps
        $gotEntries = @($got.entries | ForEach-Object { '{0} {1} {2}' -f $_.step, $_.name, $_.dw })
        if (($gotEntries -join ' | ') -cne (@($mc.entries) -join ' | ')) { $detail.Add("entries [$($gotEntries -join ' | ')], expected [$(@($mc.entries) -join ' | ')]") }
        $gotProblems = @($got.problems)
        if ($gotProblems.Count -ne @($mc.problems).Count) { $detail.Add("problems [$($gotProblems -join ' | ')], expected $(@($mc.problems).Count)") }
        else { for ($k = 0; $k -lt $gotProblems.Count; $k++) { if (-not ([string]$gotProblems[$k]).StartsWith([string]$mc.problems[$k], [StringComparison]::Ordinal)) { $detail.Add("problem '$($gotProblems[$k])' does not start with '$($mc.problems[$k])'") } } }
    }
    catch { $detail.Add('THROW: ' + $_.Exception.Message) }
    Report -Name $mc.name -Ok ($detail.Count -eq 0) -Detail ($detail -join '; ')
}
# The one rule of the `excluded` field, Get-MapItemExclusion (ticket 6.7): the items as JSON text, the Dw and the start of the Problem that it must give. tools/live-run.ps1 reads the same function.
$itemRuleCases = @(
    @{ item = (New-MapItem 'check-netflix-dpad#5' 'DW-94'); dw = 'DW-94'; problem = '' },
    @{ item = (New-MapItem 'check-netflix-dpad#5' 'DW-94' 'gap'); dw = 'DW-94'; problem = '' },
    @{ item = (New-MapItem 'check-netflix-dpad#cleanup' 'DW-1'); dw = 'DW-1'; problem = '' },
    @{ item = (New-MapItem 'check-netflix-dpad#5'); dw = ''; problem = '' },
    @{ item = (New-MapItem 'check-netflix-dpad#5' 'DW-94' 'covered'); dw = ''; problem = 'excluded is allowed only for a live-only or gap item of a check step' },
    @{ item = (New-MapItem 'desktop:MediaStation.App.Tests.OskKeyShapeTests' 'DW-94'); dw = ''; problem = 'excluded is allowed only for a live-only or gap item of a check step' },
    @{ item = (New-MapItem 'desktop:check-checks-module#save-evidence-record' 'DW-94'); dw = ''; problem = 'excluded is allowed only for a live-only or gap item of a check step' },
    @{ item = (New-MapItem 'check-netflix-dpad' 'DW-94'); dw = ''; problem = 'excluded is allowed only for a live-only or gap item of a check step' },
    @{ item = (New-MapItem 'check-netflix-dpad#5' '94'); dw = ''; problem = 'excluded must be DW-<n>' },
    @{ item = (New-MapItem 'check-netflix-dpad#5' 'DW-94x'); dw = ''; problem = 'excluded must be DW-<n>' },
    @{ item = (New-MapItem 'check-netflix-dpad#5' '94' 'covered'); dw = ''; problem = 'excluded must be DW-<n>' },
    @{ item = '{"id":"check-netflix-dpad#5","status":"live-only","excluded":94}'; dw = ''; problem = 'excluded must be DW-<n>' },
    @{ item = '{"id":"check-netflix-dpad#5","status":"live-only","excluded":null}'; dw = ''; problem = 'excluded must be DW-<n>' },
    @{ item = '{"id":"check-netflix-dpad#5","excluded":"DW-94"}'; dw = ''; problem = 'excluded is allowed only for a live-only or gap item of a check step' }
)
$itemRuleDetail = New-Object System.Collections.Generic.List[string]
foreach ($rc in $itemRuleCases) {
    $gotRule = Get-MapItemExclusion -Item ($rc.item | ConvertFrom-Json)
    if ($gotRule.Dw -cne $rc.dw -or $gotRule.Problem -cne $rc.problem) { $itemRuleDetail.Add("$($rc.item): Dw '$($gotRule.Dw)' Problem '$($gotRule.Problem)', expected Dw '$($rc.dw)' Problem '$($rc.problem)'") }
}
Report -Name 'map-item-exclusion' -Ok ($itemRuleDetail.Count -eq 0) -Detail ($itemRuleDetail -join '; ')

# One table of cases for the two readers of the `$Steps` declaration (ticket 6.7, DW-439): Read-StepsDeclaration here, Read-TopLevelList of tools/test-coverage-map.ps1 on the same
# rows of tools/fixtures/steps-declarations.json (that script has the case `steps-table` too). A row is only parsed, never run.
function Get-StepsTableDifferences {
    param($Table, [scriptblock]$Reader)
    $found = New-Object System.Collections.Generic.List[string]
    if ($Table.schemaVersion -ne 1 -or @($Table.cases).Count -eq 0) { $found.Add('the table has no schemaVersion 1 and a list of cases'); return $found.ToArray() }
    foreach ($row in @($Table.cases)) {
        $errors = $null
        $rowAst = [System.Management.Automation.Language.Parser]::ParseInput([string]$row.script, [ref]$null, [ref]$errors)
        if ($errors.Count -gt 0) { $found.Add("row '$($row.name)': the script does not parse"); continue }
        $got = & $Reader $rowAst
        $gotProblem = @($got.Problems).Count -gt 0
        if ([bool]$got.Declared -ne [bool]$row.declared -or @($got.Items).Count -ne @($row.steps).Count -or (@($got.Items) -join [string][char]31) -cne (@($row.steps) -join [string][char]31) -or $gotProblem -ne [bool]$row.problem) {
            $found.Add(("row '{0}': declared {1} steps [{2}] problem {3}, expected declared {4} steps [{5}] problem {6}" -f $row.name, [bool]$got.Declared, (@($got.Items) -join ','), $gotProblem, $row.declared, (@($row.steps) -join ','), $row.problem))
        }
    }
    return $found.ToArray()
}
$stepsTable = [IO.File]::ReadAllText((Join-Path $PSScriptRoot 'fixtures\steps-declarations.json')) | ConvertFrom-Json
$stepsTableDifferences = @(Get-StepsTableDifferences -Table $stepsTable -Reader { param($a) Read-StepsDeclaration -Ast $a })
Report -Name 'steps-table' -Ok ($stepsTableDifferences.Count -eq 0) -Detail ($stepsTableDifferences -join '; ')
# The reader that this script had before the ticket (the end block only, the exact text `$Steps`; a model that never runs the text) must differ from the table in the rows that the new rule reads:
# a begin block, a process block, `$script:Steps` and `[string[]]$Steps`. When it does not, the table does not see the rule that changed.
$oldDifferences = @(Get-StepsTableDifferences -Table $stepsTable -Reader {
        param($a)
        $old = @($a.EndBlock.Statements | Where-Object { $_ -is [System.Management.Automation.Language.AssignmentStatementAst] -and $_.Left.Extent.Text -ceq '$Steps' })
        [pscustomobject]@{ Declared = ($old.Count -eq 1); Items = @(); Problems = @() }
    })
$oldMissing = @('begin-block', 'process-block', 'script-scope', 'global-scope', 'local-scope', 'typed', 'upper-case') | Where-Object { $name = $_; @($oldDifferences | Where-Object { $_.StartsWith("row '$name':", [StringComparison]::Ordinal) }).Count -eq 0 }
Report -Name 'steps-table-old-rule-is-red' -Ok (@($oldMissing).Count -eq 0) -Detail ('the old reader gives the same answer as the rule for the rows: ' + (@($oldMissing) -join ', '))

# The start statements of the script (ticket 3.16) read the map from a file, make `$mapExcluded` of its entries, and stop on a problem with a `map: ...` line and exit 1;
# the entries of the first map drive the verdict: the line names the map item, and the problem of step 5 stays out of the exit code.
$mapStart = @($ast.EndBlock.Statements | Where-Object { $_ -is [System.Management.Automation.Language.AssignmentStatementAst] -and $_.Left.Extent.Text -ceq '$mapCheck' })
$mapStop = @($ast.EndBlock.Statements | Where-Object { $_ -is [System.Management.Automation.Language.IfStatementAst] -and $_.Clauses[0].Item1.Extent.Text -match 'mapCheck' })
$mapAssign = @($ast.EndBlock.Statements | Where-Object { $_ -is [System.Management.Automation.Language.AssignmentStatementAst] -and $_.Left.Extent.Text -ceq '$mapExcluded' })
$mapDir = Join-Path $env:TEMP ('check-dpad-map-' + [Guid]::NewGuid().ToString('N'))
try {
    if ($mapStart.Count -ne 1 -or $mapStop.Count -ne 1 -or $mapAssign.Count -ne 1) { throw "$($mapStart.Count) `$mapCheck assignments, $($mapStop.Count) ifs on it and $($mapAssign.Count) `$mapExcluded assignments at the top level, expected 1 of each" }
    [void](New-Item -ItemType Directory -Path $mapDir -Force)
    $startText = $mapStart[0].Extent.Text
    $pathExpression = "(Join-Path `$PSScriptRoot 'coverage-map.json')"
    if (-not $startText.Contains($pathExpression) -or -not $startText.Contains('-Steps $Steps')) { throw 'the start statement no longer reads (Join-Path $PSScriptRoot ''coverage-map.json'') with -Steps $Steps' }
    # The start statement, run on a map file of the test; it gives the object that the script's `if` and `$mapExcluded =` read.
    $startOn = { param([string]$MapFile) . ([scriptblock]::Create($startText.Replace($pathExpression, "'" + $MapFile + "'"))); return $mapCheck }
    $goodFile = Join-Path $mapDir 'good.json'
    [IO.File]::WriteAllText($goodFile, $excludedStepMap, (New-Object System.Text.UTF8Encoding $false))
    $badFile = Join-Path $mapDir 'bad.json'
    [IO.File]::WriteAllText($badFile, (New-MapText @((New-MapItem 'check-netflix-dpad#5' '94'))), (New-Object System.Text.UTF8Encoding $false))
    $good = & $startOn $goodFile
    $bad = & $startOn $badFile
    $missing = & $startOn (Join-Path $mapDir 'missing.json')
    $mapCheck = $good
    . ([scriptblock]::Create($mapAssign[0].Extent.Text))
    $v = Get-DpadVerdict -Problems @((P '5' 'right-settled')) -Excluded $mapExcluded -Entered $all
    $stopBody = $mapStop[0].Clauses[0].Item2.Extent.Text
    $found = New-Object System.Collections.Generic.List[string]
    if (@($good.problems).Count -ne 0 -or @($mapExcluded).Count -ne 1) { $found.Add("the good map gives $(@($good.problems).Count) problems and $(@($mapExcluded).Count) entries, expected 0 and 1") }
    if (@($bad.problems).Count -ne 1 -or @($bad.entries).Count -ne 0) { $found.Add("the map with a wrong entry gives $(@($bad.problems).Count) problems and $(@($bad.entries).Count) entries, expected 1 and 0") }
    if (@($missing.problems).Count -ne 1 -or -not ([string]@($missing.problems)[0]).StartsWith('the map cannot be read', [StringComparison]::Ordinal)) { $found.Add("the missing map gives [$(@($missing.problems) -join ' | ')], expected one problem 'the map cannot be read: ...'") }
    if ($stopBody -cnotmatch "'map: '" -or $stopBody -cnotmatch '\bexit 1\b') { $found.Add("the stop of the script is not a 'map: ' line and exit 1: $stopBody") }
    if ($v.code -ne 0 -or @($v.excludedLines) -cnotcontains 'excluded 5 check-netflix-dpad#5 (DW-94): right-settled') { $found.Add("verdict code $($v.code), lines [$(@($v.excludedLines) -join ' | ')]") }
    Report -Name 'map-exclusions: the verdict' -Ok ($found.Count -eq 0) -Detail ($found -join '; ')
}
catch { Report -Name 'map-exclusions: the verdict' -Ok $false -Detail ('THROW: ' + $_.Exception.Message) }
finally { Remove-Item -LiteralPath $mapDir -Recurse -Force -ErrorAction SilentlyContinue }

# The STEP lines (ticket 3.16, AD-22): Write-DpadSteps on artificial facts, read back from its output (`6>&1`), then counted by Get-StepLineProblems against $Steps.
$allEntered = @(1..17 | ForEach-Object { [string]$_ })
function Get-StepIdRange { param([int]$From, [int]$To) return @($From..$To | ForEach-Object { [string]$_ }) }
function New-StepFacts {
    # The facts of a run that went through all steps with every part of them; -Over replaces some of them.
    param([hashtable]$Over = @{})
    $facts = @{ Problems = @(); Entered = $allEntered; StoppedIn = ''; NotApplicable = ''; NoGate = ''; WatchKeysNotApplicable = ''; EpisodePrompts = $true; PromptGaps = @(); LoginGap = '' }
    foreach ($key in $Over.Keys) { $facts[$key] = $Over[$key] }
    return $facts
}
function New-StepTails {
    # The same end of the STEP line for each step of -Ids, with -Over on top.
    param([string[]]$Ids, [string]$Tail, [hashtable]$Over = @{})
    $tails = @{}
    foreach ($stepId in $Ids) { $tails[$stepId] = $Tail }
    foreach ($key in $Over.Keys) { $tails[$key] = $Over[$key] }
    return $tails
}
function Get-DpadStepLines {
    param([hashtable]$Facts)
    $ledger = New-Object 'System.Collections.Generic.HashSet[string]' ([System.StringComparer]::Ordinal)
    return @(& { Write-DpadSteps -Facts $Facts -Ledger $ledger } 6>&1 | ForEach-Object { [string]$_ })
}
$limitText = 'the Netflix limit screen is showing: too many screens in use'
$stepCases = @(
    @{ name = 'steps: a full run'; facts = @{}; tail = @{} },
    @{ name = 'steps: a run without -EpisodePrompts'; facts = @{ EpisodePrompts = $false }; tail = @{ '15' = 'NOT-APPLICABLE not-selected' } },
    @{ name = 'steps: a gap of step 15 without -EpisodePrompts'; facts = @{ EpisodePrompts = $false; PromptGaps = @('no intro button in the first 30 s of the episode') }; tail = @{ '15' = 'NOT-APPLICABLE not-selected' } },
    @{ name = 'steps: no gate'; facts = @{ NoGate = 'the start gave no profile gate' }; tail = @{ '2' = 'NOT-APPLICABLE no-content' } },
    @{ name = 'steps: no progress-card for the watch keys'; facts = @{ WatchKeysNotApplicable = 'no progress-card' }; tail = @{ '14' = 'NOT-APPLICABLE no-content' } },
    @{ name = 'steps: the R5 button in the watch keys'; facts = @{ WatchKeysNotApplicable = 'the player showed skip-intro at 12 s (t 30 s), where OK goes to that button (R5)' }; tail = @{ '14' = 'NOT-APPLICABLE no-content' } },
    @{ name = 'steps: a watch keys text with no reason that fits'; facts = @{ WatchKeysNotApplicable = 'the keys did not reach the player' }; tail = @{ '14' = 'FAIL' } },
    @{ name = 'steps: another text of the player is not the R5 button'; facts = @{ WatchKeysNotApplicable = 'the player showed an error' }; tail = @{ '14' = 'FAIL' } },
    @{ name = 'steps: an intro gap with a fractional second count'; facts = @{ EpisodePrompts = $true; PromptGaps = @('no intro button in the first 280.5 s of the episode') }; tail = @{ '15' = 'NOT-APPLICABLE no-content' } },
        @{ name = 'steps: a part of step 15 could not run'; facts = @{ EpisodePrompts = $true; PromptGaps = @('no intro button in the first 30 s of the episode') }; tail = @{ '15' = 'NOT-APPLICABLE no-content' } },
    @{ name = 'steps: every content gap of step 15'; facts = @{ EpisodePrompts = $true; PromptGaps = @('no progress-card, so no title starts', 'the title of the progress-card is not a series', 'no next-episode button near the end of the episode') }; tail = @{ '15' = 'NOT-APPLICABLE no-content' } },
    @{ name = 'steps: the player API gap of step 15 is a fact of the run'; facts = @{ EpisodePrompts = $true; PromptGaps = @('the player API for the seek is missing') }; tail = @{ '15' = 'FAIL' } },
    @{ name = 'steps: an unknown duration in step 15 is a fact of the run'; facts = @{ EpisodePrompts = $true; PromptGaps = @('the duration of the episode is unknown, so the intro scan did not run') }; tail = @{ '15' = 'FAIL' } },
    @{ name = 'steps: an episode too short for the intro scan is a fact of the run'; facts = @{ EpisodePrompts = $true; PromptGaps = @('the episode is too short, so the intro scan did not run') }; tail = @{ '15' = 'FAIL' } },
    @{ name = 'steps: mixed gaps of step 15 are FAIL'; facts = @{ EpisodePrompts = $true; PromptGaps = @('no intro button in the first 30 s of the episode', 'the player API for the seek is missing') }; tail = @{ '15' = 'FAIL' } },
    @{ name = 'steps: the login gap of step 17'; facts = @{ LoginGap = 'step 17: the profile gate twice' }; tail = @{ '17' = 'FAIL' } },
    @{ name = 'steps: a gate with one tile is no-content, not no-profile'; facts = @{ Entered = @('1'); StoppedIn = '1'; NotApplicable = 'the gate has 1 tile, so there is no other profile to pick' }; tail = (New-StepTails (Get-StepIdRange 1 17) 'NOT-APPLICABLE no-content') },
    @{ name = 'steps: a stop for the missing build is no-build'; facts = @{ Entered = @(); StoppedIn = ''; NotApplicable = 'MediaStation.exe not found: C:\x\MediaStation.exe - publish Release first.' }; tail = (New-StepTails (Get-StepIdRange 1 17) 'COULD-NOT-RUN no-build') },
    @{ name = 'steps: a problem in step 5'; facts = @{ Problems = @((P '5' 'right-settled')) }; tail = @{ '5' = 'FAIL' } },
    @{ name = 'steps: a problem of a sub-step'; facts = @{ Problems = @((P '13e' 'back home: shell not on top')) }; tail = @{ '13' = 'FAIL' } },
    @{ name = 'steps: a problem wins over no gate'; facts = @{ NoGate = 'the start gave no profile gate'; Problems = @((P '2' 'gate: no ring')) }; tail = @{ '2' = 'FAIL' } },
    @{ name = 'steps: run aborted in step 4'; facts = @{ Entered = (Get-StepIdRange 1 4); Problems = @((P '4' 'run aborted: no cards' -Abort)); StoppedIn = '4' }; tail = (New-StepTails (Get-StepIdRange 5 17) 'FAIL' @{ '4' = 'FAIL' }) },
    @{ name = 'steps: run aborted in setup'; facts = @{ Entered = @(); Problems = @((P 'setup' 'run aborted: robocopy exit code 8' -Abort)); StoppedIn = 'setup' }; tail = (New-StepTails (Get-StepIdRange 1 17) 'FAIL' @{ 'setup' = 'FAIL' }) },
    @{ name = 'steps: the limit screen in step 12'; facts = @{ Entered = (Get-StepIdRange 1 12); StoppedIn = '12'; NotApplicable = $limitText }; tail = (New-StepTails (Get-StepIdRange 12 17) 'COULD-NOT-RUN limit') },
    @{ name = 'steps: no session in step 1'; facts = @{ Entered = @('1'); StoppedIn = '1'; NotApplicable = 'no Netflix session in profiles\netflix: the copy shows the login page' }; tail = (New-StepTails (Get-StepIdRange 1 17) 'COULD-NOT-RUN no-session') },
    @{ name = 'steps: another not applicable stop'; facts = @{ Entered = (Get-StepIdRange 1 3); StoppedIn = '3'; NotApplicable = 'no card inside the screen within 60 s' }; tail = (New-StepTails (Get-StepIdRange 3 17) 'FAIL') },
    @{ name = 'steps: no pageHello in step 1'; facts = @{ Entered = @('1'); StoppedIn = '1'; NotApplicable = 'no pageHello within 30s: the page state is unreadable' }; tail = (New-StepTails (Get-StepIdRange 1 17) 'FAIL') },
    @{ name = 'steps: a problem before a limit in the same step'; facts = @{ Entered = (Get-StepIdRange 1 12); StoppedIn = '12'; NotApplicable = $limitText; Problems = @((P '12' 'error-screen: no ring')) }; tail = (New-StepTails (Get-StepIdRange 13 17) 'COULD-NOT-RUN limit' @{ '12' = 'FAIL' }) },
    @{ name = 'steps: a cleanup problem'; facts = @{ Problems = @((P 'cleanup' 'cleanup: access denied')) }; tail = @{ 'cleanup' = 'FAIL' } },
    @{ name = 'steps: an end problem'; facts = @{ Problems = @((P 'end' 'measurements.jsonl: a 26-character identifier')) }; tail = @{ 'end' = 'FAIL' } },
    @{ name = 'steps: a problem outside every step'; facts = @{ Problems = @((P 'x' 'a problem of no step')) }; default = 'FAIL'; tail = @{} },
    @{ name = 'steps: could not run, lock'; facts = @{ CouldNotRun = $true; Reason = 'lock' }; default = 'COULD-NOT-RUN lock'; tail = @{} },
    @{ name = 'steps: could not run, busy'; facts = @{ CouldNotRun = $true; Reason = 'busy' }; default = 'COULD-NOT-RUN busy'; tail = @{} },
    @{ name = 'steps: could not run, no reason'; facts = @{ CouldNotRun = $true; Reason = '' }; default = 'FAIL'; tail = @{} }
)
foreach ($sc in $stepCases) {
    $detail = ''
    try {
        $lines = @(Get-DpadStepLines -Facts (New-StepFacts -Over $sc.facts))
        $defaultTail = if ($sc.ContainsKey('default')) { $sc.default } else { 'PASS' }
        $want = @(foreach ($stepId in $Steps) { if ($sc.tail.ContainsKey($stepId)) { "STEP $stepId $($sc.tail[$stepId])" } else { "STEP $stepId $defaultTail" } })
        if ($sc.name -ceq $BreakCase) { $want[0] = 'STEP setup BROKEN' }
        $found = @(Get-StepLineProblems -Lines $lines -Steps $Steps)
        if ($found.Count -gt 0 -or ($lines -join "`n") -cne ($want -join "`n")) { $detail = "STEP lines [$($lines -join ' | ')], expected [$($want -join ' | ')], problems [$($found -join ' | ')]" }
    }
    catch { $detail = 'THROW: ' + $_.Exception.Message }
    Report -Name $sc.name -Ok ($detail.Length -eq 0) -Detail $detail
}

# Backlog-54 (DW-500): the texts that steps 14 and 15 give as their reason are read from the AST of the script and its files and go through the real rules.
# The rows below hold the template of each text (the Value of its AST node), samples for its variables and the expected reason.
function Get-StatementExpression {
    # The expression of a statement that is only an expression, else $null.
    param($Statement)
    if ($Statement -is [System.Management.Automation.Language.PipelineAst] -and $Statement.PipelineElements.Count -eq 1) { $Statement = $Statement.PipelineElements[0] }
    if ($Statement -is [System.Management.Automation.Language.CommandExpressionAst]) { return $Statement.Expression }
    return $null
}

function Get-DpadProducers {
    # Every write of `$promptGaps` (step 15) and of `$watchKeysNotApplicable` (step 14) in -Files ({ name; ast }): the producers ({ step; file; node }, the node is
    # the text) and the problems ({ step; text }) of each write that is not a producer and not a known form. A read is not a write.
    param([object[]]$Files)
    $producers = New-Object System.Collections.Generic.List[object]
    $problems = New-Object System.Collections.Generic.List[object]
    foreach ($file in $Files) {
        foreach ($variable in @($file.ast.FindAll({ param($n) $n -is [System.Management.Automation.Language.VariableExpressionAst] -and $n.VariablePath.UserPath -match '^(script:)?(promptGaps|watchKeysNotApplicable)\z' }, $true))) {
            $name = $variable.VariablePath.UserPath -replace '^script:', ''
            $step = if ($name -eq 'promptGaps') { '15' } else { '14' }
            # The target of an assignment can be the variable, a member or an item of it, or a type on it.
            $target = $variable
            while ($true) {
                $above = $target.Parent
                $climbs = ($above -is [System.Management.Automation.Language.MemberExpressionAst] -and $above -isnot [System.Management.Automation.Language.InvokeMemberExpressionAst] -and $above.Expression -eq $target) -or ($above -is [System.Management.Automation.Language.IndexExpressionAst] -and $above.Target -eq $target) -or $above -is [System.Management.Automation.Language.ConvertExpressionAst] -or $above -is [System.Management.Automation.Language.ArrayLiteralAst]
                if (-not $climbs) { break }
                $target = $above
            }
            $write = $null
            $node = $null
            if ($variable.Parent -is [System.Management.Automation.Language.InvokeMemberExpressionAst] -and $variable.Parent.Expression -eq $variable) {
                $write = $variable.Parent
                $member = if ($write.Member -is [System.Management.Automation.Language.StringConstantExpressionAst]) { [string]$write.Member.Value } else { '' }
                $count = if ($null -eq $write.Arguments) { 0 } else { $write.Arguments.Count }
                if ($name -eq 'promptGaps' -and $member -eq 'ToArray' -and $count -eq 0) { continue }
                if ($name -eq 'promptGaps' -and $member -eq 'Add' -and $count -eq 1) { $node = $write.Arguments[0] }
            }
            elseif ($target.Parent -is [System.Management.Automation.Language.AssignmentStatementAst] -and $target.Parent.Left -eq $target) {
                $write = $target.Parent
                if ($write.Operator -eq [System.Management.Automation.Language.TokenKind]::Equals -and $target -eq $variable) {
                    if ($name -eq 'promptGaps') {
                        $right = $write.Right
                        if ($right -is [System.Management.Automation.Language.PipelineAst] -and $right.PipelineElements.Count -eq 1 -and $right.PipelineElements[0] -is [System.Management.Automation.Language.CommandAst] -and $right.PipelineElements[0].GetCommandName() -eq 'New-Object') { continue }
                    }
                    else {
                        $node = Get-StatementExpression $write.Right
                        if ($node -is [System.Management.Automation.Language.VariableExpressionAst] -and $node.VariablePath.UserPath -eq 'null') { continue }
                    }
                }
            }
            else { continue }
            $isText = $node -is [System.Management.Automation.Language.ExpandableStringExpressionAst] -or ($node -is [System.Management.Automation.Language.StringConstantExpressionAst] -and $node.StringConstantType -ne [System.Management.Automation.Language.StringConstantType]::BareWord)
            if ($isText) { $producers.Add([pscustomobject]@{ step = $step; file = $file.name; node = $node }) }
            else { $problems.Add([pscustomobject]@{ step = $step; text = "$($file.name) line $($write.Extent.StartLineNumber): `$$name is written in a form the collector does not know: $($write.Extent.Text)" }) }
        }
    }
    return New-Object PSObject -Property ([ordered]@{ producers = [object[]]$producers.ToArray(); problems = [object[]]$problems.ToArray() })
}

function Get-ProducerTextProblems {
    # The producers of step -Step in -Files against -Rows ({ Step; Text; Samples; Reason }): each sample of the row of a producer gives its variables, the text
    # node is run, and Get-PartialStepReason and Get-DpadStepResults must give the reason of the row ('' is FAIL). Every row needs a producer.
    param([object[]]$Files, [string]$Step, [object[]]$Rows)
    $collected = Get-DpadProducers -Files $Files
    $problems = New-Object System.Collections.Generic.List[string]
    foreach ($entry in @($collected.problems | Where-Object { $_.step -ceq $Step })) { $problems.Add($entry.text) }
    $stepRows = @($Rows | Where-Object { $_.Step -ceq $Step })
    $used = New-Object 'System.Collections.Generic.HashSet[int]'
    foreach ($producer in @($collected.producers | Where-Object { $_.step -ceq $Step })) {
        $where = "$($producer.file) line $($producer.node.Extent.StartLineNumber)"
        $index = -1
        for ($i = 0; $i -lt $stepRows.Count; $i++) { if ($stepRows[$i].Text -ceq $producer.node.Value) { $index = $i; break } }
        if ($index -lt 0) { $problems.Add("${where}: no row of step $Step for the text '$($producer.node.Value)'"); continue }
        [void]$used.Add($index)
        $variables = @($producer.node.FindAll({ param($n) $n -is [System.Management.Automation.Language.VariableExpressionAst] }, $true) | ForEach-Object { $_.VariablePath.UserPath } | Select-Object -Unique)
        foreach ($sample in @($stepRows[$index].Samples)) {
            $missing = @($variables | Where-Object { -not $sample.ContainsKey($_) })
            if ($missing.Count -gt 0) { $problems.Add("${where}: no sample for $($missing -join ', ') in the row of '$($stepRows[$index].Text)'"); continue }
            $text = [string](& {
                    foreach ($key in $sample.Keys) { Set-Variable -Name $key -Value $sample[$key] }
                    & ([scriptblock]::Create($producer.node.Extent.Text))
                })
            if ($Step -ceq '15') { $facts = @{ PromptGaps = @($text) } } else { $facts = @{ WatchKeysNotApplicable = $text } }
            $why = [string](Get-PartialStepReason -Step $Step -EpisodePrompts $true @facts)
            $got = (Get-DpadStepResults -Steps $Steps -Entered $allEntered -EpisodePrompts $true @facts)[$Step]
            $reason = $stepRows[$index].Reason
            $want = if ($reason.Length -gt 0) { "NOT-APPLICABLE $reason" } else { 'FAIL' }
            $result = "$($got.result) $($got.reason)".TrimEnd()
            if ($why -cne $reason -or $result -cne $want) { $problems.Add("${where}: the text '$text' gives the reason '$why' and the result '$result', expected '$reason' and '$want'") }
        }
    }
    for ($i = 0; $i -lt $stepRows.Count; $i++) { if (-not $used.Contains($i)) { $problems.Add("no producer for the row of step $Step '$($stepRows[$i].Text)'") } }
    return [string[]]$problems.ToArray()
}

# The samples of the text of the R5 button: a skip button and the next-episode button, a time and `unknown`, with and without the note of R5.
$r5Skip = @{ uia = 'player-skip-intro'; at = 'watch-keys-a' }
$r5Next = @{ uia = 'next-episode-seamless-button-draining'; at = 'watch-keys-paused-left' }
$r5Checked = '; R5 checked: OK clicked player-skip-intro with no trusted key'
$producerRows = @(
    @{ Step = '14'; Text = 'no progress-card'; Samples = @(@{}); Reason = 'no-content' },
    @{ Step = '14'; Text = 'the player showed $($seen.uia) at $($seen.at) (t $seenT s), where OK goes to that button (R5), whose branch step 15 checks with -EpisodePrompts$r5Note'
        Samples = @(@{ seen = $r5Skip; seenT = '30'; r5Note = '' }, @{ seen = $r5Skip; seenT = 'unknown'; r5Note = $r5Checked }, @{ seen = $r5Next; seenT = '12.5'; r5Note = $r5Checked }, @{ seen = $r5Next; seenT = 'unknown'; r5Note = '' }); Reason = 'no-content' },
    @{ Step = '15'; Text = 'no progress-card, so no title starts'; Samples = @(@{}); Reason = 'no-content' },
    @{ Step = '15'; Text = 'the title of the progress-card is not a series'; Samples = @(@{}); Reason = 'no-content' },
    @{ Step = '15'; Text = 'no intro button in the first $([math]::Max(0, $scanLast)) s of the episode'; Samples = @(@{ scanLast = 345 }, @{ scanLast = 0 }); Reason = 'no-content' },
    @{ Step = '15'; Text = 'no next-episode button near the end of the episode'; Samples = @(@{}); Reason = 'no-content' },
    @{ Step = '15'; Text = 'the player API for the seek is missing'; Samples = @(@{}); Reason = '' },
    @{ Step = '15'; Text = 'the episode is too short, so the intro scan did not run'; Samples = @(@{}); Reason = '' },
    @{ Step = '15'; Text = 'the duration of the episode is unknown, so the intro scan did not run'; Samples = @(@{}); Reason = '' }
)
$producerFiles = @(@([pscustomobject]@{ name = 'check-netflix-dpad.ps1'; ast = $ast; text = [IO.File]::ReadAllText($scriptPath) }) + $parsedFiles)
foreach ($producerStep in '14', '15') {
    $detail = ''
    try { $detail = @(Get-ProducerTextProblems -Files $producerFiles -Step $producerStep -Rows $producerRows) -join '; ' }
    catch { $detail = 'THROW: ' + $_.Exception.Message }
    Report -Name "producer-texts: step $producerStep" -Ok ($detail.Length -eq 0) -Detail $detail
}

# The rule case: each mutation of a producer file (Old replaced by New, found once; Old '' appends New) or of the rows gives the problem that -Want names.
function Get-ProducerMutationProblems {
    param([object[]]$Mutations)
    $wrong = New-Object System.Collections.Generic.List[string]
    foreach ($mutation in $Mutations) {
        $files = @($producerFiles)
        if ($null -ne $mutation.File) {
            $files = @(foreach ($file in $producerFiles) {
                    if ($file.name -cne $mutation.File) { $file; continue }
                    if ($mutation.Old.Length -eq 0) { $mutated = $file.text + "`r`n" + $mutation.New + "`r`n" }
                    else {
                        $found = [regex]::Matches($file.text, [regex]::Escape($mutation.Old)).Count
                        if ($found -ne 1) { $wrong.Add("$($mutation.Name): '$($mutation.Old)' found $found times, expected 1") }
                        $mutated = $file.text.Replace($mutation.Old, $mutation.New)
                    }
                    $errors = $null
                    $mutatedAst = [System.Management.Automation.Language.Parser]::ParseInput($mutated, [ref]$null, [ref]$errors)
                    if ($errors.Count -gt 0) { $wrong.Add("$($mutation.Name): the mutation does not parse") }
                    [pscustomobject]@{ name = $file.name; ast = $mutatedAst; text = $mutated }
                })
        }
        $rows = if ($null -ne $mutation.Rows) { @(& $mutation.Rows) } else { $producerRows }
        $found = @(foreach ($step in '14', '15') { Get-ProducerTextProblems -Files $files -Step $step -Rows $rows })
        if (@($found | Where-Object { $_ -like $mutation.Want }).Count -lt 1) { $wrong.Add("$($mutation.Name): no problem like '$($mutation.Want)', found [$($found -join ' | ')]") }
    }
    return [string[]]$wrong.ToArray()
}
# The rows with -Old replaced by -New in the text of each row.
$rowsWith = { param([string]$Old, [string]$New) foreach ($row in $producerRows) { $copy = $row.Clone(); $copy.Text = $copy.Text.Replace($Old, $New); $copy } }
$prompts = 'steps-15-episode-prompts.ps1'
$keys = 'steps-14-watch-keys.ps1'
$producerMutations = @(
    @{ Name = 'a new text in Add'; File = $prompts; Old = ''; New = '$promptGaps.Add(''x'')'; Want = "$prompts line *: no row of step 15 for the text 'x'" },
    @{ Name = 'a variable in Add'; File = $prompts; Old = ''; New = '$promptGaps.Add($x)'; Want = "$prompts line *: `$promptGaps is written in a form the collector does not know*" },
    @{ Name = 'a text joined in Add'; File = $prompts; Old = ''; New = '$promptGaps.Add(''a'' + ''b'')'; Want = "$prompts line *: `$promptGaps is written in a form the collector does not know*" },
    @{ Name = 'AddRange'; File = $prompts; Old = ''; New = '$script:promptGaps.AddRange([string[]]@(''x''))'; Want = "$prompts line *: `$promptGaps is written in a form the collector does not know*" },
    @{ Name = '+= on the list'; File = $prompts; Old = ''; New = '$promptGaps += ''x'''; Want = "$prompts line *: `$promptGaps is written in a form the collector does not know*" },
    @{ Name = 'a variable as the watch keys text'; File = $keys; Old = ''; New = '$watchKeysNotApplicable = $x'; Want = "$keys line *: `$watchKeysNotApplicable is written in a form the collector does not know*" },
    @{ Name = 'a producer of step 15 removed'; File = $prompts; Old = '$promptGaps.Add(''no next-episode button near the end of the episode'')'; New = '$null = 0'; Want = "no producer for the row of step 15 'no next-episode button*" },
    @{ Name = 'a producer of step 14 removed'; File = $keys; Old = '$watchKeysNotApplicable = ''no progress-card'''; New = '$null = 0'; Want = "no producer for the row of step 14 'no progress-card'" },
    @{ Name = 'a word of step 15 changed'; File = $prompts; Old = 'no intro button in the first'; New = 'no intro control in the first'; Want = "$prompts line *: no row of step 15 for the text 'no intro control*" },
    @{ Name = 'a word of step 14 changed'; File = $keys; Old = 'where OK goes to'; New = 'where OK leads to'; Want = "$keys line *: no row of step 14 for the text '*where OK leads to*" },
    @{ Name = 'a word of step 15 changed in the producer and the row'; File = $prompts; Old = 'no next-episode button'; New = 'no next-episode control'; Rows = { & $rowsWith 'no next-episode button' 'no next-episode control' }; Want = "$prompts line *: the text 'no next-episode control*' gives the reason '' and the result 'FAIL'*" },
    @{ Name = 'a word of step 14 changed in the producer and the row'; File = $keys; Old = 'where OK goes to'; New = 'where OK leads to'; Rows = { & $rowsWith 'where OK goes to' 'where OK leads to' }; Want = "$keys line *: the text '*where OK leads to*' gives the reason '' and the result 'FAIL'*" },
    @{ Name = 'a variable with no sample'; Rows = { foreach ($row in $producerRows) { $copy = $row.Clone(); if ($copy.Text -clike '*$scanLast*') { $copy.Samples = @(@{}) }; $copy } }; Want = "$prompts line *: no sample for scanLast*" }
)
$detail = ''
try { $detail = @(Get-ProducerMutationProblems -Mutations $producerMutations) -join '; ' }
catch { $detail = 'THROW: ' + $_.Exception.Message }
Report -Name 'producer-texts-rule' -Ok ($detail.Length -eq 0) -Detail $detail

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
    # The login of step 17 found the profile gate twice (story 7.39, DW-113): a third source of code 2, after the other two.
    @{ name = 'login-gap-on-its-own-line'
        in = @{ Problems = @(); Excluded = @(); Entered = $all; LoginGap = 'step 17: the profile gate twice' }
        code = 2; status = 'not applicable'; countedCount = 0; headline = 'VERDICT not applicable: the other steps passed'
        reasons = @('step 17: the profile gate twice'); lineCount = 0 },
    @{ name = 'login-gap-with-other-gaps'
        in = @{ Problems = @(); Excluded = $list; Entered = $all; NoGate = 'no gate'; PromptGaps = @('no intro button'); LoginGap = 'step 17: the profile gate twice' }
        code = 2; status = 'not applicable'; countedCount = 0
        reasons = @('no gate', 'no intro button', 'step 17: the profile gate twice') },
    @{ name = 'counted-wins-over-login-gap'
        in = @{ Problems = @((P '17' 'login-retry: pageScreen [browse] within 25 s, expected error or profiles')); Excluded = $list; Entered = $all; LoginGap = 'step 17: the profile gate twice' }
        code = 1; status = 'FAIL'; countedCount = 1; counted = @('[17] login-retry: pageScreen [browse] within 25 s, expected error or profiles'); reasons = @('step 17: the profile gate twice') },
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
        code = 1; status = 'FAIL'; countedCount = 1; counted = @('[end] -BreakStep 8: the run never entered that step') },
    # `problem` of an entry (DW-373): a message prefix, so only those problems of the step are excluded.
    @{ name = 'problem-prefix-matches'
        in = @{ Problems = @((P '14' 'watch-keys-paused-left: t is 3, expected from 1 to 2 (outcome no-seek)')); Excluded = $prefixList; Entered = $all }
        code = 0; status = 'PASS'; countedCount = 0; lines = @('excluded 14 paused left (DW-1): watch-keys-paused-left: t is 3, expected from 1 to 2 (outcome no-seek)') },
    @{ name = 'problem-prefix-other-problem-counts'
        in = @{ Problems = @((P '14' 'watch-keys-held: 2 rings')); Excluded = $prefixList; Entered = $all }
        code = 1; status = 'FAIL'; countedCount = 1; counted = @('[14] watch-keys-held: 2 rings') },
    @{ name = 'problem-prefix-mixed'
        in = @{ Problems = @((P '14' 'watch-keys-paused-left: t is 3'), (P '14' 'watch-keys-held: 2 rings')); Excluded = $prefixList; Entered = $all }
        code = 1; status = 'FAIL'; countedCount = 1; counted = @('[14] watch-keys-held: 2 rings'); lines = @('excluded 14 paused left (DW-1): watch-keys-paused-left: t is 3') },
    @{ name = 'problem-prefix-is-case-sensitive'
        in = @{ Problems = @((P '14' 'Watch-keys-paused-left: t is 3')); Excluded = $prefixList; Entered = $all }
        code = 1; status = 'FAIL'; countedCount = 1; counted = @('[14] Watch-keys-paused-left: t is 3') },
    @{ name = 'problem-prefix-other-step-counts'
        in = @{ Problems = @((P '13' 'watch-keys-paused-left: t is 3')); Excluded = $prefixList; Entered = $all }
        code = 1; status = 'FAIL'; countedCount = 1; counted = @('[13] watch-keys-paused-left: t is 3') },
    @{ name = 'no-problem-field-excludes-the-whole-step'
        in = @{ Problems = @((P '14' 'watch-keys-held: 2 rings')); Excluded = $wholeStepList; Entered = $all }
        code = 0; status = 'PASS'; countedCount = 0; lines = @('excluded 14 paused left (DW-1): watch-keys-held: 2 rings') },
    # The two problems that guard the account are never excluded, with or without a prefix (DW-373).
    @{ name = 'account-r5-counts-in-whole-step-entry'
        in = @{ Problems = @((P '14' 'watch-keys-r5: trustedKeyDispatched x1 after OK on player-skip-intro')); Excluded = $wholeStepList; Entered = $all }
        code = 1; status = 'FAIL'; countedCount = 1; counted = @('[14] watch-keys-r5: trustedKeyDispatched x1 after OK on player-skip-intro') },
    @{ name = 'account-next-late-counts-in-whole-step-entry'
        in = @{ Problems = @((P '14' 'watch-keys-next-late: left 6000 ms after the next-episode button, its countdown is 5-10 s')); Excluded = $wholeStepList; Entered = $all }
        code = 1; status = 'FAIL'; countedCount = 1; counted = @('[14] watch-keys-next-late: left 6000 ms after the next-episode button, its countdown is 5-10 s') },
    @{ name = 'account-r5-counts-in-prefix-entry-of-its-own-name'
        in = @{ Problems = @((P '14' 'watch-keys-r5: the ring is not on player-skip-intro after OK')); Excluded = @([ordered]@{ step = '14'; name = 'r5'; dw = 'DW-1'; problem = 'watch-keys-r5:' }); Entered = $all }
        code = 1; status = 'FAIL'; countedCount = 1; counted = @('[14] watch-keys-r5: the ring is not on player-skip-intro after OK') }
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

# The shape of `problem`: a lower-case prefix that ends in a colon, else `script-list` fails.
foreach ($sc in @(
        @{ name = 'prefix'; problem = 'watch-keys-paused-left:'; ok = $true },
        @{ name = 'no colon'; problem = 'watch-keys-paused-left'; ok = $false },
        @{ name = 'upper case'; problem = 'Watch-keys:'; ok = $false },
        @{ name = 'empty'; problem = ''; ok = $false },
        @{ name = 'text after the colon'; problem = 'watch-keys: x'; ok = $false })) {
    $got = Get-ListShapeProblems @([ordered]@{ step = '14'; name = 'n'; dw = 'DW-1'; problem = $sc.problem })
    Report -Name ('list-shape problem {0}' -f $sc.name) -Ok (($got.Length -eq 0) -eq $sc.ok) -Detail "got [$got]"
}

# The account guard names two prefixes: the step files must still raise problems that start with them, or a rename would end the guard.
$stepText = (@(Get-ChildItem -LiteralPath $dpadDir -Filter '*.ps1' | ForEach-Object { [IO.File]::ReadAllText($_.FullName) }) -join "`n")
foreach ($guarded in 'watch-keys-r5:', 'watch-keys-next-late:') {
    $raised = [regex]::IsMatch($stepText, '(?m)\bProblem\s+["'']' + [regex]::Escape($guarded))
    Report -Name ('account-guard prefix {0} is raised by a step file' -f $guarded) -Ok $raised -Detail "no Problem call that starts with '$guarded' in tools/check-netflix-dpad/*.ps1"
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
    $script:mapExcluded = $list
    $script:problems = New-Object System.Collections.Generic.List[object]
    # The step record of the module, as the script makes it: $enteredSteps is its set of the steps that began (Enter-Step fills it with Start-StepPart).
    $script:stepRecord = New-StepRecord -Problems $script:problems
    $script:enteredSteps = $script:stepRecord.Begun
    $script:stepStarts = New-Object System.Collections.Generic.List[object]
    $script:promptGaps = New-Object System.Collections.Generic.List[string]
    $script:currentStep = 'setup'; $script:stoppedIn = ''; $script:notApplicable = ''; $script:noGate = ''; $script:loginGap = ''; $script:breakStepEntered = $false
    $script:BreakStep = ''
    # The facts that the top-level Write-DpadSteps call of the script reads.
    $script:EpisodePrompts = $false
    $script:watchKeysNotApplicable = $null
    $script:stepLedger = New-Object 'System.Collections.Generic.HashSet[string]' ([System.StringComparer]::Ordinal)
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
# Each Enter-Step adds { id, at } to `$stepStarts`, `at` in ms since the epoch UTC (the clock of the page's Date.now()), which step 11 uses to
# name the step a stray page key came in (ticket 8.19).
try {
    Reset-Recording
    $before = [DateTimeOffset]::UtcNow.ToUnixTimeMilliseconds()
    Enter-Step -Id '5' -Title 'carousel'
    Enter-Step -Id '6' -Title 'held right'
    $after = [DateTimeOffset]::UtcNow.ToUnixTimeMilliseconds()
    $starts = @($script:stepStarts.ToArray())
    $ok = $starts.Count -eq 2 -and $starts[0].id -ceq '5' -and $starts[1].id -ceq '6' -and [int64]$starts[0].at -ge $before -and [int64]$starts[0].at -le [int64]$starts[1].at -and [int64]$starts[1].at -le $after
    Report -Name 'record-step-starts' -Ok $ok -Detail ("before $before, after $after, starts " + ($starts | ConvertTo-Json -Compress))
}
catch { Report -Name 'record-step-starts' -Ok $false -Detail ('THROW: ' + $_.Exception.Message) }

# The STEP lines at the end of a run (ticket 3.16): the recording path of the script, then its own top-level Write-DpadSteps call.
$writeCalls = @($ast.EndBlock.Statements | Where-Object { $_ -is [System.Management.Automation.Language.PipelineAst] -and $_.PipelineElements.Count -eq 1 -and $_.PipelineElements[0] -is [System.Management.Automation.Language.CommandAst] -and $_.PipelineElements[0].GetCommandName() -eq 'Write-DpadSteps' })
try {
    if ($writeCalls.Count -ne 1) { throw "$($writeCalls.Count) top-level calls of Write-DpadSteps, expected 1" }
    $callText = $writeCalls[0].Extent.Text
    $callLines = { @(& { . ([scriptblock]::Create($callText)) } 6>&1 | ForEach-Object { [string]$_ }) }
    $found = New-Object System.Collections.Generic.List[string]
    # A run that aborted in step 6 after a problem: the first steps pass, step 6 fails, the others did not run and fail with it (no stop text, no reason).
    Reset-Recording
    foreach ($stepId in (Get-StepIdRange 1 6)) { Enter-Step -Id $stepId -Title 'a step' }
    Problem 'x'
    . $catchRun
    $lines = @(& $callLines)
    $want = @(foreach ($stepId in $Steps) { if ($stepId -cmatch '^\d+$' -and [int]$stepId -ge 7) { "STEP $stepId FAIL" } elseif ($stepId -ceq '6') { "STEP $stepId FAIL" } else { "STEP $stepId PASS" } })
    $problemsFound = @(Get-StepLineProblems -Lines $lines -Steps $Steps)
    if ($problemsFound.Count -gt 0 -or ($lines -join "`n") -cne ($want -join "`n")) { $found.Add("aborted run: STEP lines [$($lines -join ' | ')], expected [$($want -join ' | ')], problems [$($problemsFound -join ' | ')]") }
    # Each gap fact of the call reaches its own step, one fact at a time (a swapped name would show here): 2, 14, 15 and 17.
    foreach ($gap in @(
            @{ label = 'no gate'; set = { $script:noGate = 'the start gave no profile gate' }; step = '2'; reason = 'NOT-APPLICABLE no-content' },
            @{ label = 'no progress-card'; set = { $script:watchKeysNotApplicable = 'no progress-card' }; step = '14'; reason = 'NOT-APPLICABLE no-content' },
            @{ label = 'a gap of step 15'; set = { $script:promptGaps.Add('no intro button in the first 30 s of the episode') }; step = '15'; reason = 'NOT-APPLICABLE no-content' },
            @{ label = 'the login gap'; set = { $script:loginGap = 'step 17: the profile gate twice' }; step = '17'; reason = 'FAIL' })) {
        Reset-Recording
        foreach ($stepId in $allEntered) { Enter-Step -Id $stepId -Title 'a step' }
        $script:EpisodePrompts = $true
        & $gap.set
        $lines = @(& $callLines)
        $want = @(foreach ($stepId in $Steps) { if ($stepId -ceq $gap.step) { "STEP $stepId $($gap.reason)" } else { "STEP $stepId PASS" } })
        if (($lines -join "`n") -cne ($want -join "`n")) { $found.Add("$($gap.label): STEP lines [$($lines -join ' | ')], expected [$($want -join ' | ')]") }
    }
    # A run that stopped in step 12 on the limit screen: the stop and its text reach step 12 and the steps after it.
    Reset-Recording
    foreach ($stepId in (Get-StepIdRange 1 12)) { Enter-Step -Id $stepId -Title 'a step' }
    $script:EpisodePrompts = $true
    $script:stoppedIn = '12'
    $script:notApplicable = $limitText
    $lines = @(& $callLines)
    $want = @(foreach ($stepId in $Steps) { if ($stepId -cmatch '^\d+$' -and [int]$stepId -ge 12) { "STEP $stepId COULD-NOT-RUN limit" } else { "STEP $stepId PASS" } })
    if (($lines -join "`n") -cne ($want -join "`n")) { $found.Add("limit run: STEP lines [$($lines -join ' | ')], expected [$($want -join ' | ')]") }
    Report -Name 'record-steps' -Ok ($found.Count -eq 0) -Detail ($found -join '; ')
}
catch { Report -Name 'record-steps' -Ok $false -Detail ('THROW: ' + $_.Exception.Message) }
# The body of Stop-CouldNotRun, without its last statement `exit 2`: 20 STEP lines with the reason, then the VERDICT line.
$stopFunctions = @($ast.FindAll({ param($n) $n -is [System.Management.Automation.Language.FunctionDefinitionAst] -and $n.Name -eq 'Stop-CouldNotRun' }, $true))
try {
    if ($stopFunctions.Count -ne 1) { throw "$($stopFunctions.Count) definitions of Stop-CouldNotRun, expected 1" }
    $stopBody = @($stopFunctions[0].Body.EndBlock.Statements)
    if ($stopBody.Count -lt 2 -or $stopBody[$stopBody.Count - 1].Extent.Text -cne 'exit 2') { throw "the last statement of Stop-CouldNotRun is not 'exit 2'" }
    $stopText = (@($stopBody[0..($stopBody.Count - 2)] | ForEach-Object { $_.Extent.Text })) -join "`n"
    Reset-Recording
    $script:Reason = 'x'
    $script:StepReason = 'lock'
    $lines = @(& { . ([scriptblock]::Create($stopText)) } 6>&1 | ForEach-Object { [string]$_ })
    $want = @(@(foreach ($stepId in $Steps) { "STEP $stepId COULD-NOT-RUN lock" }) + 'VERDICT not applicable: x')
    $found = @(Get-StepLineProblems -Lines $lines -Steps $Steps)
    Report -Name 'record-steps-could-not-run' -Ok ($found.Count -eq 0 -and ($lines -join "`n") -ceq ($want -join "`n")) -Detail "lines [$($lines -join ' | ')], expected [$($want -join ' | ')], problems [$($found -join ' | ')]"
}
catch { Report -Name 'record-steps-could-not-run' -Ok $false -Detail ('THROW: ' + $_.Exception.Message) }
# The 17 calls of Stop-CouldNotRun outside a function, each with the reason of its STEP lines (`-StepReason`): the lock, a missing profile, three busy stops, the missing build (ticket 6.23), the others none.
try {
    $stopCalls = @($ast.FindAll({ param($n) $n -is [System.Management.Automation.Language.CommandAst] -and $n.GetCommandName() -eq 'Stop-CouldNotRun' }, $true) | Where-Object {
            $owner = $_.Parent
            while ($null -ne $owner -and $owner -isnot [System.Management.Automation.Language.FunctionDefinitionAst]) { $owner = $owner.Parent }
            $null -eq $owner })
    $wrong = New-Object System.Collections.Generic.List[string]
    $counts = @{ 'lock' = 0; 'no-profile' = 0; 'busy' = 0; 'no-build' = 0; '' = 0 }
    foreach ($call in $stopCalls) {
        $elements = @($call.CommandElements)
        $given = ''
        for ($k = 0; $k -lt $elements.Count - 1; $k++) { if ($elements[$k] -is [System.Management.Automation.Language.CommandParameterAst] -and $elements[$k].ParameterName -eq 'StepReason') { $given = [string]$elements[$k + 1].Value } }
        $text = $call.Extent.Text
        $wanted = if ($text.Contains('$lockReason')) { 'lock' } elseif ($text.Contains('no profile to copy')) { 'no-profile' } elseif ($text.Contains('is in use;') -or $text.Contains('MediaStation is already running') -or $text.Contains('is already listening')) { 'busy' } elseif ($text.Contains('MediaStation.exe not found')) { 'no-build' } else { '' }
        $counts[$given]++
        if ($given -cne $wanted) { $wrong.Add("line $($call.Extent.StartLineNumber): '$given', expected '$wanted'") }
    }
    $summaryText = "$($stopCalls.Count) calls: lock $($counts['lock']), no-profile $($counts['no-profile']), busy $($counts['busy']), no-build $($counts['no-build']), none $($counts['']); $($wrong -join '; ')"
    Report -Name 'stop-step-reasons' -Ok ($stopCalls.Count -eq 17 -and $counts['lock'] -eq 1 -and $counts['no-profile'] -eq 1 -and $counts['busy'] -eq 3 -and $counts['no-build'] -eq 1 -and $counts[''] -eq 11 -and $wrong.Count -eq 0) -Detail $summaryText
}
catch { Report -Name 'stop-step-reasons' -Ok $false -Detail ('THROW: ' + $_.Exception.Message) }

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
    $mapExcluded = $list
    $problems = New-Object System.Collections.Generic.List[object]
    $problems.Add((P '5' 'right-settled'))
    $problems.Add((P '8' 'deliberately broken assertion (-BreakStep 8)'))
    $enteredSteps = New-Object 'System.Collections.Generic.HashSet[string]' ([System.StringComparer]::Ordinal)
    foreach ($id in $all) { [void]$enteredSteps.Add($id) }
    $promptGaps = New-Object System.Collections.Generic.List[string]
    $script:stoppedIn = ''; $script:notApplicable = ''; $script:noGate = ''; $script:loginGap = ''
    . ([scriptblock]::Create($verdictCalls[0].Extent.Text))
    $ok = $verdict.code -eq 1 -and @($verdict.counted).Count -eq 1 -and @($verdict.excludedLines) -ccontains 'excluded 5 carousel (DW-94): right-settled'
    Report -Name 'script-call' -Ok $ok -Detail ("code $($verdict.code), counted [$(@($verdict.counted) -join ' | ')]")
}
catch { Report -Name 'script-call' -Ok $false -Detail ('THROW: ' + $_.Exception.Message) }
# The same call passes the login gap of step 17 on: with nothing else it is code 2 with that reason (story 7.39).
try {
    $problems = New-Object System.Collections.Generic.List[object]
    $promptGaps = New-Object System.Collections.Generic.List[string]
    $script:stoppedIn = ''; $script:notApplicable = ''; $script:noGate = ''; $script:loginGap = 'step 17: the profile gate twice'
    . ([scriptblock]::Create($verdictCalls[0].Extent.Text))
    $ok = $verdict.code -eq 2 -and (@($verdict.reasons) -join ' | ') -ceq 'step 17: the profile gate twice'
    Report -Name 'script-call-login-gap' -Ok $ok -Detail ("code $($verdict.code), reasons [$(@($verdict.reasons) -join ' | ')]")
}
catch { Report -Name 'script-call-login-gap' -Ok $false -Detail ('THROW: ' + $_.Exception.Message) }
finally { $script:loginGap = '' }

# The summary record must serialise with its arrays intact on Windows PowerShell 5.1.
try {
    $v = Get-DpadVerdict -Problems @((P '5' 'only one')) -Excluded @($list[0]) -Entered $all
    $json = [ordered]@{ problems = @($v.counted); excluded = @($v.excluded) } | ConvertTo-Json -Compress -Depth 8
    $back = $json | ConvertFrom-Json
    $ok = ($json -like '*"problems":`[`]*') -and ($json -like '*"problems":`["only one"`]*') -and @($back.excluded).Count -eq 1 -and $back.excluded[0].result -eq 'excluded'
    Report -Name 'summary-json' -Ok $ok -Detail $json
}
catch { Report -Name 'summary-json' -Ok $false -Detail ('THROW: ' + $_.Exception.Message) }

# Ticket backlog-42 (DW-451, AD-22): the exits of check-netflix-dpad.ps1 before its first step (a split file that is missing or does not parse, a map that is wrong or cannot
# be read) print one `STEP <id> FAIL` line for each step of `$Steps`, in order, before their message, and keep the exit code 1. Each case runs a copy of the script, its module,
# its folder and a map in a temp folder, with one change, as a child of this edition with -Manual: the child stops before the lock wait, the build, the app, Edge and the account.
$earlyRoot = Join-Path $env:TEMP ('check-dpad-early-exit-' + [Guid]::NewGuid().ToString('N'))
$earlyMapOk = New-MapText @((New-MapItem 'check-netflix-dpad#1' '' 'live-only'))
$earlyCases = @(
    @{ name = 'early-exit-split-file-missing'; want = '^missing '
        change = { param($Tools) Remove-Item -LiteralPath (Join-Path $Tools 'check-netflix-dpad\steps-11-search.ps1') } },
    @{ name = 'early-exit-split-file-parse-error'; want = '^parse errors in '
        change = { param($Tools) $p = Join-Path $Tools 'check-netflix-dpad\steps-12-13-errors-back.ps1'; [IO.File]::WriteAllText($p, [IO.File]::ReadAllText($p) + "if (`r`n", $ascii) } },
    @{ name = 'early-exit-map-wrong-excluded'; want = '^map: .*excluded must be DW-<n>'
        change = { param($Tools) [IO.File]::WriteAllText((Join-Path $Tools 'coverage-map.json'), (New-MapText @((New-MapItem 'check-netflix-dpad#1' 'bogus' 'live-only'))), $ascii) } },
    @{ name = 'early-exit-map-missing'; want = '^map: the map cannot be read: '
        change = { param($Tools) Remove-Item -LiteralPath (Join-Path $Tools 'coverage-map.json') } }
)
$earlyEdition = (Get-Process -Id $PID).Path
$savedLocalAppData = $env:LOCALAPPDATA
$savedErrorAction = $ErrorActionPreference
try {
    $k = 0
    foreach ($ec in $earlyCases) {
        $k++
        $caseName = $ec.name
        try {
            $caseDir = Join-Path $earlyRoot ([string]$k)
            $tools = Join-Path $caseDir 'tools'
            [void](New-Item -ItemType Directory -Path $tools -Force)
            Copy-Item -LiteralPath $scriptPath -Destination (Join-Path $tools 'check-netflix-dpad.ps1')
            Copy-Item -LiteralPath (Join-Path $PSScriptRoot 'MediaStation.Checks.psm1') -Destination $tools
            Copy-Item -LiteralPath $dpadDir -Destination (Join-Path $tools 'check-netflix-dpad') -Recurse
            [IO.File]::WriteAllText((Join-Path $tools 'coverage-map.json'), $earlyMapOk, $ascii)
            & $ec.change $tools
            $env:LOCALAPPDATA = $caseDir
            $ErrorActionPreference = 'Continue'
            $out = @(& $earlyEdition -NoProfile -ExecutionPolicy Bypass -File (Join-Path $tools 'check-netflix-dpad.ps1') -Manual -LogsDir (Join-Path $caseDir 'logs') -MediaStation (Join-Path $caseDir 'missing.exe') 2>&1 | ForEach-Object { [string]$_ })
            $code = $LASTEXITCODE
            $ErrorActionPreference = $savedErrorAction
            $env:LOCALAPPDATA = $savedLocalAppData
            $stepLines = @($out | Where-Object { $_.StartsWith('STEP ', [StringComparison]::Ordinal) })
            $expected = @($dpadStepList | ForEach-Object { "STEP $_ FAIL" })
            $lineProblems = @(Get-StepLineProblems -Lines $out -Steps $dpadStepList)
            # One message line of the case, and no STEP line after it.
            $messageAt = @(0..($out.Count - 1) | Where-Object { $out[$_] -cmatch $ec.want })
            $lastStepAt = -1
            for ($i = 0; $i -lt $out.Count; $i++) { if ($out[$i].StartsWith('STEP ', [StringComparison]::Ordinal)) { $lastStepAt = $i } }
            $ok = $code -eq 1 -and (($stepLines -join "`n") -ceq ($expected -join "`n")) -and $lineProblems.Count -eq 0 -and $messageAt.Count -eq 1 -and $messageAt[0] -gt $lastStepAt
            Report -Name $caseName -Ok $ok -Detail "exit $code (expected 1), $($stepLines.Count) STEP lines (expected $($expected.Count), all FAIL, in order of `$Steps), line problems [$($lineProblems -join '; ')], message lines $($messageAt.Count) matching '$($ec.want)' after the last STEP line, output [$($out -join ' | ')]"
        }
        catch { Report -Name $caseName -Ok $false -Detail ('THROW: ' + $_.Exception.Message) }
        finally { $ErrorActionPreference = $savedErrorAction; $env:LOCALAPPDATA = $savedLocalAppData }
    }
}
finally { Remove-Item -LiteralPath $earlyRoot -Recurse -Force -ErrorAction SilentlyContinue }

if ($BreakCase.Length -gt 0 -and $BreakCase -cne 'split-files' -and @($cases | Where-Object { $_.name -ceq $BreakCase }).Count -eq 0 -and @($stepCases | Where-Object { $_.name -ceq $BreakCase }).Count -eq 0) { Report -Name "break-case $BreakCase" -Ok $false -Detail 'no case of that name' }

if ($failures -gt 0) { Write-Host "FAILED: $failures case(s)"; exit 1 }
Write-Host 'All verdict cases passed.'
exit 0
