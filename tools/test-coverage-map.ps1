<#
.SYNOPSIS
    Ticket 3.3 (AD-20, AD-22): the coverage map test. It checks tools/coverage-map.json against tools/coverage-map.schema.md and against the `$Steps` of the
    live checks. It is the last step (`coverage-map`) of the gate, tools/run-gates.ps1.

.DESCRIPTION
    The script reads the map and the files tools/check-*.ps1. It runs no check, no app, no browser, no dotnet and no npm. It does not import
    MediaStation.Checks.psm1.

    Rules of the map file: it is JSON, `schemaVersion` is 1, `items` is an array, and there is no other top-level field.
    Rules of an item: no field other than id, status, tests, reason, owner, excluded, needsPerson and run; `id` is unique and has the form
    `<check>#<step>` or `desktop:<name>`; `status` is covered, live-only or gap; `tests` is a non-empty list of `<runner>:<id>` names, and only for covered;
    `reason` is not empty for live-only and gap; `owner` is required for gap and only there; `excluded` is `DW-<n>`; `needsPerson` is only true;
    `run` is not empty for live-only and gap, and for `<check>#<step>` it starts with tools/<check>.ps1.
    Rules of the steps (AST, no run): the name of each tools/check-*.ps1 is check-[a-z0-9-]+.ps1; each such file that assigns `$Steps` does it once, at the top
    level, with a literal @('<id>', ...) of strings without doubles. Each step of such a check has one item `<check>#<step>`, and each item `<check>#<step>` has a
    step in a declaration (bijection). All comparisons of ids and steps are ordinal (case-sensitive).

    Not checked yet: the encoding of the map file (ASCII only, no BOM: DW-NEW-3.3-1), the inventory of the tests (3.5), the items `desktop:` against their source (3.20, 3.21), a call of Write-StepResult for each step
    and a check without `$Steps` (3.22). An item `desktop:` gets the schema check only.

    Output: one line `FAIL <where>: <problem>` for each problem (<where> is the id of an item, the name of a check without .ps1, or `map`), then
    `MAP covered=<n> live-only=<n> gap=<n>` (when the map parses and `items` is an array), then `MAPTEST PASS` or `MAPTEST FAIL: <n> problems`.
    Exit code 0 only without a problem, else 1. A gap in the map (`gap` items) is not a problem.

    -SelfTest runs the cases of the I/O matrix on a copy of the map and on fake checks in a temporary folder (never on the file of the repository) and prints
    `PASS <case>` or `FAIL <case>` for each, then `SELFTEST PASS: <n> cases` or `SELFTEST FAIL: <k> of <n> cases`.

.PARAMETER MapPath
    The map file (default: coverage-map.json beside this script).

.PARAMETER ToolsDir
    The folder with the files check-*.ps1 (default: the folder of this script).

.PARAMETER SelfTest
    Run the cases of the matrix.

.EXAMPLE
    pwsh -NoProfile -File tools/test-coverage-map.ps1

.EXAMPLE
    powershell -NoProfile -ExecutionPolicy Bypass -File tools/test-coverage-map.ps1 -SelfTest
#>
param(
    [string]$MapPath = '',
    [string]$ToolsDir = '',
    [switch]$SelfTest
)

$ErrorActionPreference = 'Stop'
if ($MapPath -eq '') { $MapPath = Join-Path $PSScriptRoot 'coverage-map.json' }
if ($ToolsDir -eq '') { $ToolsDir = $PSScriptRoot }

$itemFields = @('id', 'status', 'tests', 'reason', 'owner', 'excluded', 'needsPerson', 'run')
$statuses = @('covered', 'live-only', 'gap')
$testNamePattern = '^(dotnet|vitest|vitest-edge|node|selftest|check):.+\z'
$ownerPattern = '^(epic-[a-z0-9][a-z0-9-]*|[0-9]+\.[0-9]+|backlog-[0-9]+)\z'
$stepIdPattern = '^[0-9A-Za-z][0-9A-Za-z-]*\z'
$checkItemPattern = '^(check-[a-z0-9-]+)#([0-9A-Za-z][0-9A-Za-z-]*)\z'
$desktopItemPattern = '^desktop:\S+\z'

function Test-IsText {
    # A string with at least one character that is not white space.
    param($Value)
    return ($Value -is [string]) -and $Value.Trim() -ne ''
}

function Get-ItemProblems {
    # The problems of one item (an object from ConvertFrom-Json), as `<problem>` texts. The caller adds the id.
    param($Item)
    $problems = New-Object System.Collections.Generic.List[string]
    $names = @($Item.PSObject.Properties | ForEach-Object { $_.Name })
    foreach ($name in $names) {
        if ($itemFields -cnotcontains $name) { $problems.Add(('the field "{0}" is not in the schema' -f $name)) }
    }
    $has = { param($n) $names -ccontains $n }
    $status = if (& $has 'status') { $Item.status } else { $null }
    if (-not (& $has 'status')) { $problems.Add('the item has no status') }
    elseif ($status -isnot [string] -or $statuses -cnotcontains $status) { $problems.Add('the status must be covered, live-only or gap') }
    $isCovered = $status -is [string] -and $status -ceq 'covered'
    $needsReason = $status -is [string] -and ($status -ceq 'live-only' -or $status -ceq 'gap')
    $isGap = $status -is [string] -and $status -ceq 'gap'
    if (& $has 'tests') {
        if (-not $isCovered) { $problems.Add('tests is allowed only for a covered item') }
        else {
            $tests = $Item.tests
            if ($tests -isnot [System.Array] -or $tests.Count -eq 0) { $problems.Add('tests must be a list with at least one name') }
            else {
                foreach ($test in $tests) {
                    if ($test -isnot [string] -or $test -cnotmatch $testNamePattern) { $problems.Add(('the test name "{0}" is not <runner>:<id> with a runner of the closed list' -f $test)) }
                }
            }
        }
    }
    elseif ($isCovered) { $problems.Add('a covered item needs tests') }
    if (& $has 'reason') {
        if ($Item.reason -isnot [string]) { $problems.Add('reason must be a string') }
        elseif ($needsReason -and -not (Test-IsText $Item.reason)) { $problems.Add('reason must not be empty') }
    }
    elseif ($needsReason) { $problems.Add('a live-only or gap item needs a reason') }
    if (& $has 'owner') {
        if (-not $isGap) { $problems.Add('owner is allowed only for a gap item') }
        elseif ($Item.owner -isnot [string] -or $Item.owner -cnotmatch $ownerPattern) { $problems.Add('owner must be epic-<slug>, a ticket ref <n>.<m> or backlog-<n>') }
    }
    elseif ($isGap) { $problems.Add('a gap item needs an owner') }
    if ((& $has 'excluded') -and ($Item.excluded -isnot [string] -or $Item.excluded -cnotmatch '^DW-[0-9]+\z')) { $problems.Add('excluded must be DW-<n>') }
    if ((& $has 'needsPerson') -and ($Item.needsPerson -isnot [bool] -or $Item.needsPerson -ne $true)) { $problems.Add('needsPerson must be true when it is present') }
    if (& $has 'run') {
        if ($Item.run -isnot [string]) { $problems.Add('run must be a string') }
        elseif ($needsReason -and -not (Test-IsText $Item.run)) { $problems.Add('run must not be empty') }
    }
    elseif ($needsReason) { $problems.Add('a live-only or gap item needs run') }
    return $problems.ToArray()
}

function Get-StepsDeclaration {
    # What one check file declares in `$Steps`, from its AST (the file is parsed, never run).
    # Returns Problems (texts), Declared ($true when the check assigns $Steps once and the literal is good) and Steps (the ids, in order).
    param([string]$Path)
    $problems = New-Object System.Collections.Generic.List[string]
    $tokens = $null
    $parseErrors = $null
    $ast = [System.Management.Automation.Language.Parser]::ParseFile($Path, [ref]$tokens, [ref]$parseErrors)
    if (@($parseErrors).Count -gt 0) {
        return [pscustomobject]@{ Problems = @('the file has a syntax error: ' + @($parseErrors)[0].Message); Declared = $false; Steps = @(); Skip = $true }
    }
    # Only an assignment that is a statement of the top level of the script is a declaration. A variable $steps inside a function or a script block
    # (check-browserhost-e2e and check-browserhost-reload have such local variables) is a local variable, not a declaration.
    # The begin, process and end blocks of the script are all top level; a scope prefix (script:, global:, local:) names the same variable.
    $topStatements = @(foreach ($block in @($ast.BeginBlock, $ast.ProcessBlock, $ast.EndBlock)) { if ($null -ne $block) { @($block.Statements) } })
    $assignments = @(foreach ($statement in $topStatements) {
            if ($statement -isnot [System.Management.Automation.Language.AssignmentStatementAst]) { continue }
            $left = $statement.Left
            if ($left -is [System.Management.Automation.Language.ConvertExpressionAst]) { $left = $left.Child }
            if (($left -is [System.Management.Automation.Language.VariableExpressionAst]) -and ($left.VariablePath.UserPath -match '^(?i:(?:script|global|local):)?(?i:steps)$')) { $statement }
        })
    if ($assignments.Count -eq 0) { return [pscustomobject]@{ Problems = @(); Declared = $false; Steps = @(); Skip = $false } }
    if ($assignments.Count -gt 1) {
        return [pscustomobject]@{ Problems = @('the file assigns $Steps ' + $assignments.Count + ' times at the top level; it must do it once'); Declared = $false; Steps = @(); Skip = $true }
    }
    $assignment = $assignments[0]
    $elements = New-Object System.Collections.Generic.List[object]
    $literal = $true
    $right = $assignment.Right
    $expression = $null
    if ($right -is [System.Management.Automation.Language.CommandExpressionAst]) { $expression = $right.Expression }
    elseif ($right -is [System.Management.Automation.Language.PipelineAst] -and $right.PipelineElements.Count -eq 1 -and $right.PipelineElements[0] -is [System.Management.Automation.Language.CommandExpressionAst]) {
        $expression = $right.PipelineElements[0].Expression
    }
    if ($expression -isnot [System.Management.Automation.Language.ArrayExpressionAst]) { $literal = $false }
    else {
        foreach ($statement in @($expression.SubExpression.Statements)) {
            $inner = $null
            if ($statement -is [System.Management.Automation.Language.PipelineAst] -and $statement.PipelineElements.Count -eq 1 -and $statement.PipelineElements[0] -is [System.Management.Automation.Language.CommandExpressionAst]) {
                $inner = $statement.PipelineElements[0].Expression
            }
            if ($inner -is [System.Management.Automation.Language.ArrayLiteralAst]) { foreach ($element in $inner.Elements) { $elements.Add($element) } }
            elseif ($null -ne $inner) { $elements.Add($inner) }
            else { $literal = $false }
        }
    }
    $steps = New-Object System.Collections.Generic.List[string]
    if ($literal) {
        foreach ($element in $elements) {
            if ($element -is [System.Management.Automation.Language.StringConstantExpressionAst] -and $element.StringConstantType -ne [System.Management.Automation.Language.StringConstantType]::BareWord) { $steps.Add([string]$element.Value) }
            else { $literal = $false }
        }
    }
    if (-not $literal) { $problems.Add('$Steps must be a literal @(...) of strings (an array of constant strings, no variable and no expression)') }
    elseif ($steps.Count -eq 0) { $problems.Add('$Steps is empty') }
    else {
        $seen = New-Object 'System.Collections.Generic.HashSet[string]' ([System.StringComparer]::Ordinal)
        foreach ($step in $steps) {
            if ($step -cnotmatch $stepIdPattern) { $problems.Add(('the step "{0}" is not an id of the form [0-9A-Za-z][0-9A-Za-z-]*' -f $step)) }
            if (-not $seen.Add($step)) { $problems.Add(('the step "{0}" is in $Steps twice' -f $step)) }
        }
    }
    return [pscustomobject]@{ Problems = $problems.ToArray(); Declared = ($problems.Count -eq 0); Steps = $steps.ToArray(); Skip = ($problems.Count -gt 0) }
}

function Get-CoverageMapReport {
    # The lines of the report and the number of problems for one map and one folder of checks. Writes nothing.
    param([string]$MapFile, [string]$ChecksDir)
    $problems = New-Object System.Collections.Generic.List[string]
    $mapLine = $null
    $map = $null
    try { $map = [System.IO.File]::ReadAllText($MapFile) | ConvertFrom-Json }
    catch { $problems.Add('FAIL map: the file is not readable JSON: ' + ($_.Exception.Message -replace '\s+', ' ')) }
    if ($null -eq $map -and $problems.Count -eq 0) { $problems.Add('FAIL map: the file has no top-level object') }
    $items = @()
    $itemsOk = $false
    if ($null -ne $map) {
        $top = @($map.PSObject.Properties | ForEach-Object { $_.Name })
        foreach ($name in $top) { if (@('schemaVersion', 'items') -cnotcontains $name) { $problems.Add(('FAIL map: the top-level field "{0}" is not in the schema' -f $name)) } }
        # A plain assignment: the output of `if` would unroll an array [1] to the number 1.
        $version = $null
        if ($top -ccontains 'schemaVersion') { $version = $map.schemaVersion }
        # Only a JSON number: ConvertFrom-Json gives Int32 (5.1), Int64 (7) or Double. A string, a bool or an array ([1]: `-ne` filters an array) is not one.
        $isNumber = $version -is [int] -or $version -is [long] -or $version -is [double] -or $version -is [decimal]
        if (-not $isNumber -or $version -ne 1) { $problems.Add('FAIL map: schemaVersion must be the number 1') }
        if ($top -ccontains 'items' -and $map.items -is [System.Array]) { $items = @($map.items); $itemsOk = $true }
        else { $problems.Add('FAIL map: items must be an array') }
    }
    # The items: the schema, then the ids.
    $ids = New-Object 'System.Collections.Generic.HashSet[string]' ([System.StringComparer]::Ordinal)
    $counts = @{ 'covered' = 0; 'live-only' = 0; 'gap' = 0 }
    $position = 0
    foreach ($item in $items) {
        $position++
        if ($item -isnot [System.Management.Automation.PSCustomObject]) { $problems.Add(('FAIL map: item {0} is not an object' -f $position)); continue }
        $where = ('map: item {0}' -f $position)
        $id = if ($item.PSObject.Properties['id']) { $item.id } else { $null }
        $idOk = $id -is [string] -and $id -cmatch ('(?:' + $checkItemPattern + ')|(?:' + $desktopItemPattern + ')')
        if (-not $idOk) { $problems.Add(('FAIL map: item {0} has no id of the form <check>#<step> or desktop:<name>' -f $position)) }
        else {
            $where = $id
            if (-not $ids.Add($id)) { $problems.Add(('FAIL {0}: the id is used twice' -f $id)) }
        }
        foreach ($problem in (Get-ItemProblems -Item $item)) { $problems.Add(('FAIL {0}: {1}' -f $where, $problem)) }
        if ($idOk -and $id -cmatch $checkItemPattern -and $item.PSObject.Properties['run'] -and $item.run -is [string] -and $item.run -ne '') {
            $expected = 'tools/' + $Matches[1] + '.ps1'
            if (-not ($item.run -ceq $expected -or $item.run.StartsWith($expected + ' ', [System.StringComparison]::Ordinal))) { $problems.Add(('FAIL {0}: run must start with {1}' -f $id, $expected)) }
        }
        $itemStatus = if ($item.PSObject.Properties['status']) { $item.status } else { $null }
        if ($itemStatus -is [string] -and $counts.ContainsKey($itemStatus) -and $itemStatus -cin $statuses) { $counts[$itemStatus]++ }
    }
    if ($itemsOk) { $mapLine = 'MAP covered={0} live-only={1} gap={2}' -f $counts['covered'], $counts['live-only'], $counts['gap'] }
    # The steps of the checks: the AST of each file, then the two directions of the bijection.
    # Ordinal, as the ids: a hashtable @{} is not case-sensitive.
    $declared = New-Object 'System.Collections.Generic.Dictionary[string,string[]]' ([System.StringComparer]::Ordinal)
    $withoutSteps = New-Object 'System.Collections.Generic.HashSet[string]' ([System.StringComparer]::Ordinal)
    $skipped = New-Object 'System.Collections.Generic.HashSet[string]' ([System.StringComparer]::Ordinal)
    $files = @()
    if (Test-Path -LiteralPath $ChecksDir -PathType Container) {
        # -Filter is not case-sensitive on Windows. A name that is not check-[a-z0-9-]+.ps1 cannot have an item id, so it is a problem, not a silent skip.
        $files = @(Get-ChildItem -LiteralPath $ChecksDir -Filter 'check-*.ps1' -File | Sort-Object Name)
    }
    else { $problems.Add(('FAIL map: the folder of the checks {0} does not exist' -f $ChecksDir)) }
    foreach ($file in $files) {
        $check = $file.Name.Substring(0, $file.Name.Length - 4)
        if ($file.Name -cnotmatch '^check-[a-z0-9-]+\.ps1\z') {
            $problems.Add(('FAIL {0}: the file name must be check-<lower-case letters, digits and ->.ps1' -f $check))
            [void]$skipped.Add($check)
            continue
        }
        $result = Get-StepsDeclaration -Path $file.FullName
        foreach ($problem in $result.Problems) { $problems.Add(('FAIL {0}: {1}' -f $check, $problem)) }
        if ($result.Skip) { [void]$skipped.Add($check) }
        elseif ($result.Declared) { $declared[$check] = $result.Steps }
        else { [void]$withoutSteps.Add($check) }
    }
    if ($itemsOk) {
        foreach ($check in @($declared.Keys | Sort-Object)) {
            foreach ($step in $declared[$check]) {
                $stepId = '{0}#{1}' -f $check, $step
                if (-not $ids.Contains($stepId)) { $problems.Add(('FAIL {0}: the step has no item in the map' -f $stepId)) }
            }
        }
        foreach ($id in $ids) {
            if ($id -cnotmatch $checkItemPattern) { continue }
            $check = $Matches[1]
            $step = $Matches[2]
            if ($skipped.Contains($check)) { continue }
            if (-not ($declared.ContainsKey($check) -and $declared[$check] -ccontains $step)) { $problems.Add(('FAIL {0}: the item has no step in a $Steps declaration' -f $id)) }
        }
    }
    $lines = New-Object System.Collections.Generic.List[string]
    foreach ($problem in $problems) { $lines.Add($problem) }
    if ($null -ne $mapLine) { $lines.Add($mapLine) }
    $lines.Add($(if ($problems.Count -eq 0) { 'MAPTEST PASS' } else { 'MAPTEST FAIL: {0} problems' -f $problems.Count }))
    return [pscustomobject]@{ Lines = $lines.ToArray(); Problems = $problems.Count }
}

function Invoke-CoverageMapTest {
    # Prints the report with Write-Host and returns the exit code: 0 without a problem, else 1.
    param([string]$MapFile, [string]$ChecksDir)
    $report = Get-CoverageMapReport -MapFile $MapFile -ChecksDir $ChecksDir
    foreach ($line in $report.Lines) { Write-Host $line }
    return $(if ($report.Problems -eq 0) { 0 } else { 1 })
}

function ConvertTo-MapFile {
    # Writes a map object as JSON (ASCII, no BOM) and returns the path.
    param($Map, [string]$Path)
    [System.IO.File]::WriteAllText($Path, ($Map | ConvertTo-Json -Depth 6), (New-Object System.Text.UTF8Encoding($false)))
    return $Path
}

function Invoke-SelfTest {
    # The cases of the I/O matrix. Each one runs Get-CoverageMapReport on a map and a folder of checks in a temporary folder.
    $realMap = Join-Path $PSScriptRoot 'coverage-map.json'
    $realTools = $PSScriptRoot
    $base = Join-Path ([System.IO.Path]::GetTempPath()) ('test-coverage-map-selftest-' + [Guid]::NewGuid().ToString('N'))
    [void](New-Item -ItemType Directory -Path $base -Force)
    $failures = 0
    $count = 0
    $itemOf = { param($map, $id) @($map.items | Where-Object { $_.id -ceq $id })[0] }
    $liveItem = { param($id, $check) [pscustomobject]@{ id = $id; status = 'live-only'; reason = 'needs the app'; run = ('tools/{0}.ps1' -f $check) } }
    # Six steps with three different counts (covered=1, live-only=2, gap=3), so a swap of two counts in the MAP line fails the case counts.
    $fixtureItems = '{"id":"check-fake#1","status":"covered","tests":["dotnet:A.B.C"]},{"id":"check-fake#2","status":"live-only","reason":"needs the app","run":"tools/check-fake.ps1"},{"id":"check-fake#3","status":"gap","reason":"no test yet","owner":"epic-luki-mapy","run":"tools/check-fake.ps1"},{"id":"check-fake#4","status":"live-only","reason":"needs the app","run":"tools/check-fake.ps1"},{"id":"check-fake#5","status":"gap","reason":"no test yet","owner":"3.4","run":"tools/check-fake.ps1"},{"id":"check-fake#6","status":"gap","reason":"no test yet","owner":"backlog-1","run":"tools/check-fake.ps1"}'
    $fixtureMap = '{"schemaVersion":1,"items":[' + $fixtureItems + ']}'
    $oneItemMap = '{"schemaVersion":1,"items":[{"id":"check-fake#1","status":"covered","tests":["dotnet:A.B.C"]}]}'
    $fakeSteps = '@(''1'', ''2'', ''3'', ''4'', ''5'', ''6'')'
    $fake = '$Steps = ' + $fakeSteps + "`r`n" + 'Write-Output ''fake check'''
    $noSteps = 'param()' + "`r`n" + 'Write-Output ''a check without steps'''
    # Kind 'copy': the map of the repository with a change, the real folder of the checks. Kind 'fixture': a map text and fake check files.
    $cases = @(
        @{ Name = 'repo-copy'; Kind = 'copy'; Change = { param($m) }; Code = 0; Has = @('MAP covered=', 'MAPTEST PASS'); NoFail = $true }
        @{ Name = 'step-item-removed'; Text = 'the step has no item in the map'; Kind = 'copy'; Change = { param($m) $m.items = @($m.items | Where-Object { $_.id -cne 'check-release-package#3' }) }; Code = 1; Fail = @('check-release-package#3') }
        @{ Name = 'item-without-step'; Text = 'the item has no step in a $Steps declaration'; Kind = 'copy'; Change = { param($m) $m.items = @($m.items) + @([pscustomobject]@{ id = 'check-release-package#7'; status = 'covered'; tests = @('dotnet:A.B.C') }) }; Code = 1; Fail = @('check-release-package#7') }
        @{ Name = 'gap-without-owner'; Text = 'a gap item needs an owner'; Kind = 'copy'; Change = { param($m) (& $itemOf $m 'check-release-package#1').status = 'gap' }; Code = 1; Fail = @('check-release-package#1') }
        @{ Name = 'live-only-without-reason'; Text = 'a live-only or gap item needs a reason'; Kind = 'copy'; Change = { param($m) [void](& $itemOf $m 'check-release-package#4').PSObject.Properties.Remove('reason') }; Code = 1; Fail = @('check-release-package#4') }
        @{ Name = 'excluded-without-dw'; Text = 'excluded must be DW-<n>'; Kind = 'copy'; Change = { param($m) (& $itemOf $m 'check-release-package#4') | Add-Member -NotePropertyName excluded -NotePropertyValue '418' }; Code = 1; Fail = @('check-release-package#4') }
        @{ Name = 'excluded-with-dw'; Kind = 'copy'; Change = { param($m) (& $itemOf $m 'check-release-package#4') | Add-Member -NotePropertyName excluded -NotePropertyValue 'DW-418' }; Code = 0; Has = @('MAPTEST PASS'); NoFail = $true }
        @{ Name = 'no-status'; Text = 'the item has no status'; Kind = 'copy'; Change = { param($m) [void](& $itemOf $m 'check-release-package#2').PSObject.Properties.Remove('status') }; Code = 1; Fail = @('check-release-package#2') }
        @{ Name = 'bad-status'; Text = 'the status must be covered, live-only or gap'; Kind = 'copy'; Change = { param($m) (& $itemOf $m 'check-release-package#2').status = 'done' }; Code = 1; Fail = @('check-release-package#2') }
        @{ Name = 'duplicate-id'; Text = 'the id is used twice'; Kind = 'copy'; Change = { param($m) $m.items = @($m.items) + @([pscustomobject]@{ id = 'check-release-package#2'; status = 'covered'; tests = @('dotnet:A.B.C') }) }; Code = 1; Fail = @('check-release-package#2') }
        @{ Name = 'covered-without-tests'; Text = 'tests must be a list with at least one name'; Kind = 'copy'; Change = { param($m) (& $itemOf $m 'check-release-package#2').tests = @() }; Code = 1; Fail = @('check-release-package#2') }
        @{ Name = 'bad-runner'; Text = 'is not <runner>:<id>'; Kind = 'copy'; Change = { param($m) (& $itemOf $m 'check-release-package#2').tests = @('foo:x') }; Code = 1; Fail = @('check-release-package#2') }
        @{ Name = 'tests-on-live-only'; Text = 'tests is allowed only for a covered item'; Kind = 'copy'; Change = { param($m) (& $itemOf $m 'check-release-package#4') | Add-Member -NotePropertyName tests -NotePropertyValue @('dotnet:A.B.C') }; Code = 1; Fail = @('check-release-package#4') }
        @{ Name = 'unknown-field'; Text = 'is not in the schema'; Kind = 'copy'; Change = { param($m) (& $itemOf $m 'check-release-package#2') | Add-Member -NotePropertyName note -NotePropertyValue 'x' }; Code = 1; Fail = @('check-release-package#2') }
        @{ Name = 'owner-on-covered'; Text = 'owner is allowed only for a gap item'; Kind = 'copy'; Change = { param($m) (& $itemOf $m 'check-release-package#2') | Add-Member -NotePropertyName owner -NotePropertyValue 'epic-x' }; Code = 1; Fail = @('check-release-package#2') }
        @{ Name = 'needs-person-not-true'; Text = 'needsPerson must be true'; Kind = 'copy'; Change = { param($m) (& $itemOf $m 'check-release-package#4') | Add-Member -NotePropertyName needsPerson -NotePropertyValue $false }; Code = 1; Fail = @('check-release-package#4') }
        @{ Name = 'live-only-without-run'; Text = 'needs run'; Kind = 'copy'; Change = { param($m) [void](& $itemOf $m 'check-release-package#4').PSObject.Properties.Remove('run') }; Code = 1; Fail = @('check-release-package#4') }
        @{ Name = 'run-of-another-check'; Text = 'run must start with tools/check-release-package.ps1'; Kind = 'copy'; Change = { param($m) (& $itemOf $m 'check-release-package#4').run = 'tools/check-log-append.ps1' }; Code = 1; Fail = @('check-release-package#4') }
        @{ Name = 'not-json'; Text = 'not readable JSON'; Kind = 'text'; MapText = 'this is not JSON {'; Code = 1; Fail = @('map'); NoMapLine = $true }
        @{ Name = 'wrong-schema-version'; Text = 'schemaVersion must be the number 1'; Kind = 'copy'; Change = { param($m) $m.schemaVersion = 2 }; Code = 1; Fail = @('map') }
        @{ Name = 'counts'; Kind = 'fixture'; Checks = @{ 'check-fake.ps1' = $fake }; MapText = $fixtureMap; Code = 0; Has = @('MAP covered=1 live-only=2 gap=3', 'MAPTEST PASS'); NoFail = $true }
        @{ Name = 'check-without-steps-needs-no-item'; Kind = 'fixture'; Checks = @{ 'check-fake.ps1' = $fake; 'check-nosteps.ps1' = $noSteps }; MapText = $fixtureMap; Code = 0; NoFail = $true }
        @{ Name = 'item-of-check-without-steps'; Text = 'the item has no step in a $Steps declaration'; Kind = 'fixture'; Checks = @{ 'check-fake.ps1' = $fake; 'check-nosteps.ps1' = $noSteps }; MapText = ('{"schemaVersion":1,"items":[' + $fixtureItems + ',{"id":"check-nosteps#1","status":"live-only","reason":"needs the app","run":"tools/check-nosteps.ps1"}]}'); Code = 1; Fail = @('check-nosteps#1') }
        @{ Name = 'item-of-missing-check'; Text = 'the item has no step in a $Steps declaration'; Kind = 'fixture'; Checks = @{ 'check-fake.ps1' = $fake }; MapText = ('{"schemaVersion":1,"items":[' + $fixtureItems + ',{"id":"check-absent#1","status":"live-only","reason":"needs the app","run":"tools/check-absent.ps1"}]}'); Code = 1; Fail = @('check-absent#1') }
        @{ Name = 'steps-not-literal'; Text = 'must be a literal'; Kind = 'fixture'; Checks = @{ 'check-fake.ps1' = ('$x = ''2''' + "`r`n" + '$Steps = @(''1'', $x)') }; MapText = $oneItemMap; Code = 1; Fail = @('check-fake') }
        @{ Name = 'steps-twice'; Text = 'times at the top level'; Kind = 'fixture'; Checks = @{ 'check-fake.ps1' = ('$Steps = @(''1'')' + "`r`n" + '$Steps = @(''1'', ''2'')') }; MapText = $oneItemMap; Code = 1; Fail = @('check-fake') }
        @{ Name = 'steps-duplicate'; Text = 'is in $Steps twice'; Kind = 'fixture'; Checks = @{ 'check-fake.ps1' = '$Steps = @(''1'', ''1'')' }; MapText = $oneItemMap; Code = 1; Fail = @('check-fake') }
        @{ Name = 'steps-bad-id'; Text = 'is not an id of the form'; Kind = 'fixture'; Checks = @{ 'check-fake.ps1' = '$Steps = @(''1 a'')' }; MapText = $oneItemMap; Code = 1; Fail = @('check-fake') }
        @{ Name = 'check-parse-error'; Text = 'syntax error'; Kind = 'fixture'; Checks = @{ 'check-fake.ps1' = '$Steps = @(''1''' }; MapText = $oneItemMap; Code = 1; Fail = @('check-fake') }
        @{ Name = 'desktop-item-schema-only'; Kind = 'copy'; Change = { param($m) $m.items = @($m.items) + @([pscustomobject]@{ id = 'desktop:Fake.Class'; status = 'live-only'; reason = 'opens a window'; run = 'tools/check-fake.ps1' }) }; Code = 0; Has = @('MAPTEST PASS'); NoFail = $true }
        # Review of 3.3: one case for each rule that had no case (a mutation of such a rule passed the self-test), and the positive forms of a declaration.
        @{ Name = 'null-map'; Text = 'no top-level object'; Kind = 'text'; MapText = 'null'; Code = 1; Fail = @('map'); NoMapLine = $true }
        @{ Name = 'top-level-field'; Text = 'the top-level field "extra" is not in the schema'; Kind = 'copy'; Change = { param($m) $m | Add-Member -NotePropertyName extra -NotePropertyValue 1 }; Code = 1; Fail = @('map') }
        @{ Name = 'schema-version-string'; Text = 'schemaVersion must be the number 1'; Kind = 'copy'; Change = { param($m) $m.schemaVersion = '1' }; Code = 1; Fail = @('map') }
        @{ Name = 'schema-version-bool'; Text = 'schemaVersion must be the number 1'; Kind = 'copy'; Change = { param($m) $m.schemaVersion = $true }; Code = 1; Fail = @('map') }
        @{ Name = 'schema-version-array'; Text = 'schemaVersion must be the number 1'; Kind = 'fixture'; Checks = @{}; MapText = '{"schemaVersion":[1],"items":[]}'; Code = 1; Fail = @('map') }
        @{ Name = 'items-not-array'; Text = 'items must be an array'; Kind = 'text'; MapText = '{"schemaVersion":1,"items":"x"}'; Code = 1; Fail = @('map'); NoMapLine = $true }
        @{ Name = 'item-not-object'; Text = 'is not an object'; Kind = 'copy'; Change = { param($m) $m.items = @($m.items) + @(5) }; Code = 1; Fail = @('map') }
        @{ Name = 'bad-id'; Text = 'has no id of the form'; Kind = 'copy'; Change = { param($m) $m.items = @($m.items) + @([pscustomobject]@{ id = 'check-X#1'; status = 'covered'; tests = @('dotnet:A.B.C') }) }; Code = 1; Fail = @('map') }
        @{ Name = 'covered-without-tests-field'; Text = 'a covered item needs tests'; Kind = 'copy'; Change = { param($m) [void](& $itemOf $m 'check-release-package#2').PSObject.Properties.Remove('tests') }; Code = 1; Fail = @('check-release-package#2') }
        @{ Name = 'tests-not-array'; Text = 'tests must be a list with at least one name'; Kind = 'copy'; Change = { param($m) (& $itemOf $m 'check-release-package#2').tests = 'dotnet:A.B.C' }; Code = 1; Fail = @('check-release-package#2') }
        @{ Name = 'reason-blank'; Text = 'reason must not be empty'; Kind = 'copy'; Change = { param($m) (& $itemOf $m 'check-release-package#4').reason = '  ' }; Code = 1; Fail = @('check-release-package#4') }
        @{ Name = 'reason-not-string'; Text = 'reason must be a string'; Kind = 'copy'; Change = { param($m) (& $itemOf $m 'check-release-package#4').reason = 5 }; Code = 1; Fail = @('check-release-package#4') }
        @{ Name = 'bad-owner'; Text = 'owner must be epic-<slug>'; Kind = 'copy'; Change = { param($m) $item = & $itemOf $m 'check-release-package#4'; $item.status = 'gap'; $item | Add-Member -NotePropertyName owner -NotePropertyValue 'Epic X' }; Code = 1; Fail = @('check-release-package#4') }
        @{ Name = 'needs-person-string'; Text = 'needsPerson must be true'; Kind = 'copy'; Change = { param($m) (& $itemOf $m 'check-release-package#4') | Add-Member -NotePropertyName needsPerson -NotePropertyValue 'true' }; Code = 1; Fail = @('check-release-package#4') }
        @{ Name = 'needs-person-true'; Kind = 'copy'; Change = { param($m) (& $itemOf $m 'check-release-package#4') | Add-Member -NotePropertyName needsPerson -NotePropertyValue $true }; Code = 0; Has = @('MAPTEST PASS'); NoFail = $true }
        @{ Name = 'run-blank'; Text = 'run must not be empty'; Kind = 'copy'; Change = { param($m) (& $itemOf $m 'check-release-package#4').run = '  ' }; Code = 1; Fail = @('check-release-package#4') }
        @{ Name = 'run-not-string'; Text = 'run must be a string'; Kind = 'copy'; Change = { param($m) (& $itemOf $m 'check-release-package#4').run = 5 }; Code = 1; Fail = @('check-release-package#4') }
        @{ Name = 'run-shared-prefix'; Text = 'run must start with tools/check-release-package.ps1'; Kind = 'copy'; Change = { param($m) (& $itemOf $m 'check-release-package#4').run = 'tools/check-release-package.ps1x' }; Code = 1; Fail = @('check-release-package#4') }
        @{ Name = 'run-with-parameters'; Kind = 'copy'; Change = { param($m) (& $itemOf $m 'check-release-package#4').run = 'tools/check-release-package.ps1 -Version 1.0.0' }; Code = 0; Has = @('MAPTEST PASS'); NoFail = $true }
        @{ Name = 'tools-folder-missing'; Text = 'does not exist'; Kind = 'fixture'; Checks = @{}; MissingTools = $true; MapText = '{"schemaVersion":1,"items":[]}'; Code = 1; Fail = @('map') }
        @{ Name = 'steps-empty'; Text = '$Steps is empty'; Kind = 'fixture'; Checks = @{ 'check-fake.ps1' = '$Steps = @()' }; MapText = $oneItemMap; Code = 1; Fail = @('check-fake') }
        @{ Name = 'steps-typed'; Kind = 'fixture'; Checks = @{ 'check-fake.ps1' = ('[string[]]$Steps = ' + $fakeSteps) }; MapText = $fixtureMap; Code = 0; NoFail = $true }
        @{ Name = 'steps-script-scope'; Kind = 'fixture'; Checks = @{ 'check-fake.ps1' = ('$script:Steps = ' + $fakeSteps) }; MapText = $fixtureMap; Code = 0; NoFail = $true }
        @{ Name = 'steps-multiline'; Kind = 'fixture'; Checks = @{ 'check-fake.ps1' = ('$Steps = @(' + "`r`n    '1'`r`n    '2', '3'`r`n    '4'`r`n    '5'`r`n    '6'`r`n)") }; MapText = $fixtureMap; Code = 0; NoFail = $true }
        @{ Name = 'steps-local-in-function'; Kind = 'fixture'; Checks = @{ 'check-fake.ps1' = ('function Get-X { $steps = @(1, 2) }' + "`r`n" + $fake) }; MapText = $fixtureMap; Code = 0; NoFail = $true }
        @{ Name = 'steps-only-in-function'; Text = 'the item has no step in a $Steps declaration'; Kind = 'fixture'; Checks = @{ 'check-fake.ps1' = 'function Get-X { $Steps = @(''1'') }' }; MapText = $oneItemMap; Code = 1; Fail = @('check-fake#1') }
        @{ Name = 'step-case-differs'; Text = 'has no '; Kind = 'fixture'; Checks = @{ 'check-fake.ps1' = '$Steps = @(''a'')' }; MapText = '{"schemaVersion":1,"items":[{"id":"check-fake#A","status":"covered","tests":["dotnet:A.B.C"]}]}'; Code = 1; Fail = @('check-fake#a', 'check-fake#A') }
        @{ Name = 'bad-file-name'; Text = 'the file name must be'; Kind = 'fixture'; Checks = @{ 'check-fake.ps1' = $fake; 'check-Odd_name.ps1' = '$Steps = @(''1'')' }; MapText = $fixtureMap; Code = 1; Fail = @('check-Odd_name') }
    )
    try {
        foreach ($case in $cases) {
            $count++
            $folder = Join-Path $base $case.Name
            [void](New-Item -ItemType Directory -Path $folder -Force)
            $problems = New-Object System.Collections.Generic.List[string]
            $report = $null
            try {
                $mapFile = Join-Path $folder 'map.json'
                $checksDir = $realTools
                if ($case.Kind -eq 'copy') {
                    $map = [System.IO.File]::ReadAllText($realMap) | ConvertFrom-Json
                    & $case.Change $map
                    [void](ConvertTo-MapFile -Map $map -Path $mapFile)
                }
                else {
                    [System.IO.File]::WriteAllText($mapFile, $case.MapText, (New-Object System.Text.UTF8Encoding($false)))
                    if ($case.Kind -eq 'fixture') {
                        $checksDir = Join-Path $folder 'tools'
                        [void](New-Item -ItemType Directory -Path $checksDir -Force)
                        foreach ($name in $case.Checks.Keys) { [System.IO.File]::WriteAllText((Join-Path $checksDir $name), $case.Checks[$name], (New-Object System.Text.UTF8Encoding($false))) }
                        if ($case.ContainsKey('MissingTools')) { $checksDir = Join-Path $folder 'missing' }
                    }
                }
                $report = Get-CoverageMapReport -MapFile $mapFile -ChecksDir $checksDir
            }
            catch { $problems.Add('the case did not run: ' + $_.Exception.Message) }
            if ($null -ne $report) {
                $code = if ($report.Problems -eq 0) { 0 } else { 1 }
                if ($code -ne $case.Code) { $problems.Add(('expected exit {0}, got {1}' -f $case.Code, $code)) }
                $last = $report.Lines[$report.Lines.Count - 1]
                if ($code -eq 0 -and $last -cne 'MAPTEST PASS') { $problems.Add('the last line is not MAPTEST PASS') }
                if ($code -ne 0 -and $last -cnotmatch '^MAPTEST FAIL: [0-9]+ problems$') { $problems.Add('the last line is not MAPTEST FAIL: <n> problems') }
                if ($case.ContainsKey('Fail')) { foreach ($where in $case.Fail) { if (@($report.Lines | Where-Object { $_.StartsWith('FAIL ' + $where + ': ', [System.StringComparison]::Ordinal) -and (-not $case.ContainsKey('Text') -or $_.Contains($case.Text)) }).Count -eq 0) { $problems.Add(('missing a line "FAIL {0}: ...{1}"' -f $where, $(if ($case.ContainsKey('Text')) { $case.Text } else { '' }))) } } }
                # Review of 3.3: a negative case has no FAIL line of another place, so a false problem (or the items of a skipped check) fails the case.
                if ($case.ContainsKey('Fail')) {
                    foreach ($line in @($report.Lines | Where-Object { $_.StartsWith('FAIL ', [System.StringComparison]::Ordinal) })) {
                        $rest = $line.Substring(5)
                        $cut = $rest.IndexOf(': ', [System.StringComparison]::Ordinal)
                        $place = if ($cut -ge 0) { $rest.Substring(0, $cut) } else { $rest }
                        if ($case.Fail -cnotcontains $place) { $problems.Add(('unexpected a line of another place: {0}' -f $line)) }
                    }
                }
                if ($case.ContainsKey('Has')) { foreach ($want in $case.Has) { if (@($report.Lines | Where-Object { $_.StartsWith($want, [System.StringComparison]::Ordinal) }).Count -eq 0) { $problems.Add(('missing a line that starts with "{0}"' -f $want)) } } }
                if ($case.ContainsKey('NoFail') -and @($report.Lines | Where-Object { $_.StartsWith('FAIL ', [System.StringComparison]::Ordinal) }).Count -gt 0) { $problems.Add('unexpected a line "FAIL "') }
                if ($case.ContainsKey('NoMapLine') -and @($report.Lines | Where-Object { $_.StartsWith('MAP ', [System.StringComparison]::Ordinal) }).Count -gt 0) { $problems.Add('unexpected a line "MAP "') }
            }
            if ($problems.Count -eq 0) { Write-Host ('PASS {0}' -f $case.Name) }
            else {
                $failures++
                Write-Host ('FAIL {0}' -f $case.Name)
                foreach ($problem in $problems) { Write-Host ('     ' + $problem) }
                if ($null -ne $report) { foreach ($line in $report.Lines) { Write-Host ('     | ' + $line) } }
            }
        }
    }
    finally { Remove-Item -LiteralPath $base -Recurse -Force -ErrorAction SilentlyContinue }
    if ($failures -eq 0) { Write-Host ('SELFTEST PASS: {0} cases' -f $count); return 0 }
    Write-Host ('SELFTEST FAIL: {0} of {1} cases' -f $failures, $count)
    return 1
}

if ($SelfTest) { exit (Invoke-SelfTest) }
exit (Invoke-CoverageMapTest -MapFile $MapPath -ChecksDir $ToolsDir)
