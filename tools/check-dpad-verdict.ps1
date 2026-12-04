<#
.SYNOPSIS
    Self-test of the verdict of tools/check-netflix-dpad.ps1 (story 7.26, DW-96): the exit code is a regression gate with an
    explicit list of known red steps.

.DESCRIPTION
    Takes `Test-StepCovered`, `Find-StepExclusion`, `Get-DpadVerdict`, `Get-PassClaims`, the recording path (`Note` from
    `tools/MediaStation.Checks.psm1`, as the script imports it,
    `Add-ProblemRecord`, `Problem`, `Enter-Step`, the body of the run's top-level catch, the end-of-run `-BreakStep` check,
    the `$verdict =` call) and the `$ExcludedSteps` assignment out of the script's AST and runs synthetic cases, one per
    row of the story's I/O matrix and a few more, printing one `CASE PASS|FAIL <case>` line per case (Write-CaseResult, ticket 3.4). It also checks that no `Note '=== ` step
    header is left and that the `Enter-Step -Id` literals are unique, with the whole-step ids exactly 1 to 17 in order,
    so a header removed between two steps leaves a gap instead of handing its step's problems to the step before, and a
    removed last step leaves the list short.
    It also checks the shape of the script's list: each entry has a `step` matching `^\d+[a-z]?\d*$`, a non-empty `name`
    and a `dw` matching `^DW-\d+$`, with no step twice; an empty list is allowed. Nothing is started, no Netflix, no app,
    no log. The case `record-step-starts` (ticket 8.19) checks that each `Enter-Step` adds its id and its time in ms UTC
    to `$stepStarts`, in order, which step 11 uses to name the step of a stray page key.

    Since story 7.31 the script dot-sources its helpers and steps from tools/check-netflix-dpad/, one line per file,
    `. (Join-Path $dpadDir '<name>')`: the helper files at the top level, the step files inside the try, in step order.
    This self-test reads those lines from the script's AST, in order, and parses each file. The header and id checks
    above run over the script and then the files in that order, and `$ExcludedSteps` must have exactly one assignment in
    all of them together, at the top level of the script. The verdict functions, the catch, the end-of-run statements and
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
    with and without the optional `problem` prefix of DW-373), so they do not depend on what the script's list holds today.
    The `problem` cases check that only the problems that start with the prefix are excluded (Ordinal), that a problem
    of the same step with another start is counted, and that `watch-keys-r5:` and `watch-keys-next-late:`, which guard
    the account, are counted in every case. The `list-shape` cases check that `problem` matches `^[a-z0-9-]+:$`.

    Exit code 0 only when every case passes, else 1.

.PARAMETER BreakCase
    Test only: the name of a case whose expectation is turned wrong, to prove that a failing case gives exit code 1.
    `split-files` lowers its line limit to 0, so every file is too long.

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

foreach ($name in 'Test-StepCovered', 'Find-StepExclusion', 'Get-DpadVerdict', 'Get-PassClaims', 'Add-ProblemRecord', 'Problem', 'Enter-Step') {
    $fn = @($ast.FindAll({ param($n) $n -is [System.Management.Automation.Language.FunctionDefinitionAst] -and $n.Name -eq $name }, $true))
    if ($fn.Count -ne 1) { Write-CaseResult -Name 'extract' -Result FAIL -Detail "$($fn.Count) definitions of $name" -Ledger $caseLedger; exit 1 }
    . ([scriptblock]::Create($fn[0].Extent.Text))
}

# The split files (story 7.31): every `. (Join-Path $dpadDir '<name>')` of the script, in source order. A helper file is
# dot-sourced at the top level, a step file inside the try; any other dot-source is a problem of `split-files`.
$dpadDir = Join-Path $PSScriptRoot 'check-netflix-dpad'
$guardPattern = '^if \(\$MyInvocation\.InvocationName -ne ''\.''\) \{ throw ''{0} is dot-sourced by tools/check-netflix-dpad\.ps1; run that script\.'' \}$'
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
        if ($first.Count -eq 0 -or $first[0].Extent.Text -cnotmatch ($guardPattern.Replace('{0}', [regex]::Escape($file.name)))) { $problems.Add("the first statement of $($file.name) is not its guard") }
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

$parsedFiles = @((Get-SplitFiles -MainPath $scriptPath -Dir $dpadDir).files | Where-Object { $null -ne $_.ast })

# Only the top-level assignment of the script: the list must be one place in the script and its files.
$assignments = @($ast.EndBlock.Statements | Where-Object { $_ -is [System.Management.Automation.Language.AssignmentStatementAst] -and $_.Left.Extent.Text -eq '$ExcludedSteps' })
$allAssignments = @(@($ast) + @($parsedFiles | ForEach-Object { $_.ast }) | ForEach-Object { $_.FindAll({ param($n) $n -is [System.Management.Automation.Language.AssignmentStatementAst] -and $n.Left.Extent.Text -match '^\$(script:)?ExcludedSteps$' }, $true) })
if ($assignments.Count -ne 1 -or $allAssignments.Count -ne 1) { Write-CaseResult -Name 'list' -Result FAIL -Detail "$($allAssignments.Count) assignments of `$ExcludedSteps in the script and its files, expected exactly 1 at the top level of the script" -Ledger $caseLedger; exit 1 }
$scriptList = @(& ([scriptblock]::Create($assignments[0].Right.Extent.Text)))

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

# The script's list.
$listDetail = Get-ListShapeProblems $scriptList
Report -Name ('script-list ({0} entries: {1})' -f $scriptList.Count, ((@($scriptList | ForEach-Object { '{0} {1} {2}{3}' -f $_.step, $_.name, $_.dw, $(if ($null -ne $_.problem) { ' ' + $_.problem } else { '' }) })) -join ', ')) -Ok ($listDetail.Length -eq 0) -Detail $listDetail

# The split files, on the real tree.
$lineLimit = if ($BreakCase -ceq 'split-files') { 0 } else { 600 }
$listed = @((Get-SplitFiles -MainPath $scriptPath -Dir $dpadDir).files | ForEach-Object { $_.name })
$splitProblems = @(Get-SplitProblems -MainPath $scriptPath -Dir $dpadDir -LineLimit $lineLimit)
Report -Name ('split-files ({0} files: {1})' -f $listed.Count, ($listed -join ' ')) -Ok ($splitProblems.Count -eq 0) -Detail ($splitProblems -join '; ')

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
    $script:ExcludedSteps = $list
    $script:problems = New-Object System.Collections.Generic.List[object]
    $script:enteredSteps = New-Object System.Collections.Generic.List[string]
    $script:stepStarts = New-Object System.Collections.Generic.List[object]
    $script:promptGaps = New-Object System.Collections.Generic.List[string]
    $script:currentStep = 'setup'; $script:stoppedIn = ''; $script:notApplicable = ''; $script:noGate = ''; $script:loginGap = ''; $script:breakStepEntered = $false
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

if ($BreakCase.Length -gt 0 -and $BreakCase -cne 'split-files' -and @($cases | Where-Object { $_.name -ceq $BreakCase }).Count -eq 0) { Report -Name "break-case $BreakCase" -Ok $false -Detail 'no case of that name' }

if ($failures -gt 0) { Write-Host "FAILED: $failures case(s)"; exit 1 }
Write-Host 'All verdict cases passed.'
exit 0
