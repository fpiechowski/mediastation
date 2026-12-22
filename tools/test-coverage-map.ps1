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
    `reason` is not empty for live-only and gap; `owner` is required for gap and only there; `excluded` is `DW-<n>`; `needsPerson` is only true; both only on a live-only or gap item of a check step (ticket 6.7), and `excluded` of check-netflix-dpad only on a numbered step (the check reads it itself); the `$Steps` reader has a table of cases beside the one of tools/check-dpad-verdict.ps1 (tools/fixtures/steps-declarations.json, case `steps-table`);
    `run` is not empty for live-only and gap, and for `<check>#<step>` and `desktop:<check>#<case>` (ticket 3.21) it starts with tools/<check>.ps1.
    `run` is a string or a non-empty list of strings (ticket 6.4, AD-22): each element is a string that is not empty, with no duplicate, and has the form of a single `run` (the prefix rule holds for each element).
    The run of an item `check-osk-netflix#<step>` (ticket 6.5, AD-22, DW-449) must select the scenario of its step: each call (the text, or each element of a list) is equal (ordinal, not a prefix) to the call of that scenario (the table at the top of this script).
    The run of an item `<check>#<step>` must also select its step (backlog-41, AD-22 "A step of a mode that does not run", DW-505): the table `$switchStepRules` at the top of this script says which switch of a check adds a step (the call must have it), takes a step away (the call must not have it) or lists the parts to run (the list must name the step). Each call (the text, or each element of a list) that has passed the rule of the prefix is read for it, unless the item has `needsPerson: true`. A switch is matched by the prefix of its name, with no regard to the case, as PowerShell binds it (the guard does not check that the prefix is unique: PowerShell stops on an ambiguous one), and only by its name, not by its value; it also does not prefer the exact name of another parameter and does not read a value bound by position (a simplification of the binding of PowerShell). The names of a list compare in the ordinal way, except for a rule with IgnoreCase (-Phases: the check lower-cases them). A self-test case reads the table itself (each switch is a parameter of its check, each step has an item in the map). The texts of the lines are in tools/coverage-map.schema.md, field `run`.
    Rules of the steps (AST, no run): the name of each tools/check-*.ps1 is check-[a-z0-9-]+.ps1; each such file that assigns `$Steps` does it once, at the top
    level, with a literal @('<id>', ...) of strings without doubles. Each step of such a check has one item `<check>#<step>`, and each item `<check>#<step>` has a
    step in a declaration (bijection). All comparisons of ids and steps are ordinal (case-sensitive).

    Encoding of the map file (DW-425): the file has no BOM and no byte above 0x7F. A BOM is `FAIL map: the file has a BOM`, and such a byte is `FAIL map: the file is not ASCII ...`. The rest of the map is
    checked anyway.

    The inventory (ticket 3.5, AD-22, "Inventory of the gate"): every name `<runner>:<id>` of the `tests` of a covered item must be in the inventory of a gate run as executed and passed. The inventory is
    the folder -InventoryDir with the files that the gate writes in <LogDir>\inventory: dotnet.jsonl, vitest.jsonl, vitest-edge.jsonl and node.jsonl (one record for each test: the fields `runner` (the runner
    of the file), `test` and `result`) and cases.jsonl (one record for each line `CASE` of a self-test or of a pure check: the fields `runner`, `check`, `edition` (5.1 or 7), `case` and `result`). A
    `<runner>:<id>` name of dotnet, vitest, vitest-edge and node passes when it has at least one record and every record of it is PASS. A `selftest:<check>#<case>` or `check:<check>#<case>` name passes when
    its records (the same runner, check and case) are PASS in both editions and none has another result. The forms are checked first (ticket 3.6): `dotnet:Namespace.Class.Method` (no white space and no
    bracket, at least two dots), `vitest:`, `vitest-edge:` and `node:` with `<path>#<name>` (the path has no drive letter, no leading `/` and no `\`; the name is not empty), and `selftest:` and `check:` with
    `<check>#<case>`. A name of a runner without an inventory file is `no inventory for runner <runner>` (the gate writes vitest-edge.jsonl only when it has the step npm-test-edge), and a run without
    -InventoryDir has none for any runner. A line of an inventory file that is not a record of its runner is `FAIL inventory: <file> line <n> ...`. All comparisons are ordinal.

    Live and pure checks (ticket 3.22, AD-22, the guard L0; strict mode): the pure checks are the rows of `$pureCheckTable` in run-gates.ps1 of -ToolsDir (parsed with the AST, never run); every other
    tools/check-*.ps1 is a live check. A live check assigns `$Steps` once at the top level; has no other assignment of `$Steps` (in a function, a script block or a statement block) and no Set-Variable or
    New-Variable of the name Steps; has a call `Write-StepResult -Id '<step>'` with a constant string id for each step; and, with a script parameter SelfTest, has a call of Get-StepLineProblems with -Lines
    and -Steps in the check or in a script of a constant list `-Scripts @('<file>.ps1', ...)` of a command in it. A pure check does not assign `$Steps` at the top level (Set-Variable and an assignment in a
    function are allowed). No check, live or pure, uses the old exclusion variable: the map is the only owner of an exclusion (the field `excluded`). The texts of the lines are in tools/coverage-map.schema.md,
    "Live and pure checks (ticket 3.22)". A problem with run-gates.ps1 is a line `FAIL map: ...` and switches the rules of the live and the pure checks off for the run.

    Desktop classes (ticket 3.20, AD-22): the map has one item `desktop:<full class name>` for each test class with [Trait("Category", "Desktop")] in the tests folder (-TestsDir), and each other item
    `desktop:<x>` has such a class (bijection). The reader is a port of the reader of DesktopTraitGuardTests: it reads the *.cs files below -TestsDir (not the paths with a segment bin or obj), blanks the
    comments and the text of the literals with a lexer of C#, and takes each type of the top level whose header (the text before the declaration, after the last ; { or }) has the trait. The full name is
    the namespace (file-scoped or block) and the name of the type. Two lines are new: `FAIL desktop:<name>: the class has the Desktop trait (<path>) but no item in the map` and
    `FAIL desktop:<x>: the item has no class with the Desktop trait in the tests`. A folder of the tests that is not there is `FAIL map: the folder of the tests <dir> does not exist`. A file that
    cannot be read is `FAIL tests: <path> is not readable: <message>` (here <where> is `tests`).

    Desktop cases of a check (ticket 3.21, AD-22, DW-419): a check file that assigns `$desktopCases` has one item `desktop:<check>#<case>` for each case of the list, and each item `desktop:check-<check>#<case>`
    has a case in the declaration of its check (bijection; the cases are the ones that check-checks-module leaves out with -NoDesktop). The list is read from the AST in the same file parse as `$Steps`: one assignment
    at the top level (a scope prefix is allowed, the name has no case), a literal @('<case>', ...) of constant strings, each case an id of the form [0-9A-Za-z][0-9A-Za-z-]*, no case twice. An empty list is allowed.
    The list `$deferredEdgeCases` (it held the Edge cases of DW-409 and is empty since ticket 4.7) is not read: its cases have no item (the ADR). A check with a syntax error or a bad declaration of `$desktopCases` has no bijection of cases (as `$skipped`
    for the steps); a bad `$desktopCases` does not change the bijection of the steps of that check, and a bad `$Steps` does not change the bijection of its cases. The run of such an item starts with tools/<check>.ps1
    (the text of the steps). The declaration has four lines (`FAIL <check>: the file assigns $desktopCases <n> times at the top level; it must do it once`, `... $desktopCases must be a literal @(...) of strings ...`,
    `... the case "<x>" is not an id of the form ...` and `... the case "<x>" is in $desktopCases twice`), the bijection has two:
    `FAIL desktop:<check>#<case>: the case is in $desktopCases of <check> but has no item in the map` and `FAIL <id>: the item has no case in a $desktopCases declaration`. All comparisons are ordinal.

    Output: one line `FAIL <where>: <problem>` for each problem (<where> is the id of an item, the name of a check without .ps1, or `map`), then
    `MAP covered=<n> live-only=<n> gap=<n>` (when the map parses and `items` is an array), then `MAPTEST PASS` or `MAPTEST FAIL: <n> problems`.
    Exit code 0 only without a problem, else 1. A gap in the map (`gap` items) is not a problem.

    -SelfTest runs the cases of the I/O matrix on a copy of the map and on fake checks in a temporary folder (never on the file of the repository, nor on a real inventory) and prints
    `PASS <case>` or `FAIL <case>` for each, then `SELFTEST PASS: <n> cases` or `SELFTEST FAIL: <k> of <n> cases`. The cases `reader-` (ticket 3.20) run the reader of the Desktop classes on a C# source
    in memory, with no map and no folder. A fixture case has a tests folder of its own (`<case>\tests`) with the C# files that the case gives; the other cases read the tests folder of the repository.
    A fixture case has a gate script of its own, `<case>\tools\run-gates.ps1`, with the rows that the key Pure gives (default: none); the key GateText gives its whole text and NoGate leaves it out (ticket 3.22).

.PARAMETER MapPath
    The map file (default: coverage-map.json beside this script).

.PARAMETER ToolsDir
    The folder with the files check-*.ps1 (default: the folder of this script).

.PARAMETER TestsDir
    The folder with the test sources, *.cs below it (default: the folder `tests` beside the folder of this script, that is the `tests` folder of the repository). Ticket 3.20.

.PARAMETER InventoryDir
    The inventory folder of a gate run, <LogDir>\inventory (ticket 3.5). Without it, every name of a covered item is `no inventory for runner <runner>`.

.PARAMETER SelfTest
    Run the cases of the matrix. Each case gets an inventory in a folder of its own: made from its map (every name passed, the five files dotnet, cases, vitest, vitest-edge and node, also when
    they are empty) and changed by the case, or the files that the case gives.

.EXAMPLE
    pwsh -NoProfile -File tools/test-coverage-map.ps1 -InventoryDir $env:TEMP\mediastation-briefs\local-gate\inventory

.EXAMPLE
    powershell -NoProfile -ExecutionPolicy Bypass -File tools/test-coverage-map.ps1 -SelfTest
#>
param(
    [string]$MapPath = '',
    [string]$ToolsDir = '',
    [string]$TestsDir = '',
    [string]$InventoryDir = '',
    [switch]$SelfTest
)

$ErrorActionPreference = 'Stop'
if ($MapPath -eq '') { $MapPath = Join-Path $PSScriptRoot 'coverage-map.json' }
if ($ToolsDir -eq '') { $ToolsDir = $PSScriptRoot }
if ($TestsDir -eq '') { $TestsDir = Join-Path (Split-Path -Parent $PSScriptRoot) 'tests' }

$itemFields = @('id', 'status', 'tests', 'reason', 'owner', 'excluded', 'needsPerson', 'run')
$statuses = @('covered', 'live-only', 'gap')
$testNamePattern = '^(dotnet|vitest|vitest-edge|node|selftest|check):.+\z'
$ownerPattern = '^(epic-[a-z0-9][a-z0-9-]*|[0-9]+\.[0-9]+|backlog-[0-9]+)\z'
$stepIdPattern = '^[0-9A-Za-z][0-9A-Za-z-]*\z'
$checkItemPattern = '^(check-[a-z0-9-]+)#([0-9A-Za-z][0-9A-Za-z-]*)\z'
# Ticket 6.5 (AD-22, DW-449): the run of an item check-osk-netflix#<step> is the call of the scenario of the step. This table repeats the rule `$own` of Get-OskStepResults in tools/check-osk-netflix.ps1
# (ordinal, case-sensitive): a step that starts with F is the scenario foreground, a step that starts with M is moonlight, every other step is web. When that rule changes, change this table and the map in one commit.
$oskCheckName = 'check-osk-netflix'
$oskWebCall = 'tools/check-osk-netflix.ps1 -Target web'
$oskForegroundCall = 'tools/check-osk-netflix.ps1 -Target foreground'
$oskMoonlightCall = 'tools/check-osk-netflix.ps1 -Target foreground -ForegroundApp moonlight'
# Ticket 6.7 (AD-22, DW-453): the checks that read the `excluded` fields of the map themselves at their start (Get-MapExclusions of tools/check-netflix-dpad/verdict.ps1) take `excluded` only on
# a numbered step (`^[0-9]+\z`): the verdict of the check assigns a sub-step such as `13e` to its numbered step. This table repeats that rule; change it and Get-MapExclusions in one commit.
$checksThatReadExcluded = @('check-netflix-dpad')
# Backlog-41 (AD-22, "A step of a mode that does not run", DW-505): the run of an item <check>#<step> must select its step, else the run script gives the item `fail not-selected`, a mistake of the map. A switch of a check
# adds a step (kind needs: without the switch the step is NOT-APPLICABLE not-selected), takes steps away (kind forbids: with the switch they are not-selected), or lists the parts to run (kind lists: a step whose name is not
# in the list is not-selected). This table repeats those rules of the checks (the map test imports no check); when a switch of a check changes, change this table and the map in one commit.
# The run script (tools/live-run/plan.ps1) takes only constant arguments, so a value of a list in the map is one name; the guard reads a comma list too (a run that has one is `bad-run` there, and the guard does not judge it).
# Switch is the full name of the parameter. Steps are the steps of the check that the rule covers. Names (kind lists) is the name of each step in the value of the list, at the same position as in Steps.
$switchStepRules = @(
    # tools/check-netflix-dpad.ps1: the step 15 runs only with -EpisodePrompts (tools/check-netflix-dpad/verdict.ps1).
    [pscustomobject]@{ Check = 'check-netflix-dpad'; Switch = 'EpisodePrompts'; Kind = 'needs'; Steps = @('15'); Names = @() }
    # tools/check-home-s10.ps1: -SkipShellTopPass takes s10-shell-top away; -Restore is the mode of the restore-* steps and takes the s10-* steps away; -Targets lists the targets of the other steps.
    [pscustomobject]@{ Check = 'check-home-s10'; Switch = 'SkipShellTopPass'; Kind = 'forbids'; Steps = @('s10-shell-top'); Names = @() }
    [pscustomobject]@{ Check = 'check-home-s10'; Switch = 'Restore'; Kind = 'needs'; Steps = @('restore-edge', 'restore-chrome', 'restore-moonlight', 'restore-desktop'); Names = @() }
    [pscustomobject]@{ Check = 'check-home-s10'; Switch = 'Restore'; Kind = 'forbids'; Steps = @('s10-shell-hung', 's10-edge', 's10-moonlight', 's10-desktop', 's10-shell-top'); Names = @() }
    [pscustomobject]@{ Check = 'check-home-s10'; Switch = 'Targets'; Kind = 'lists'; Steps = @('s10-shell-hung', 's10-edge', 's10-moonlight', 's10-desktop', 'restore-edge', 'restore-chrome', 'restore-moonlight', 'restore-desktop'); Names = @('shell-hung', 'edge', 'moonlight', 'desktop', 'edge', 'chrome', 'moonlight', 'desktop') }
    # tools/check-browserhost-e2e.ps1: -Phases lists the phases to run (the steps that are phases). The check lower-cases the names it reads, so the guard compares them with no regard to the case (IgnoreCase).
    [pscustomobject]@{ Check = 'check-browserhost-e2e'; Switch = 'Phases'; Kind = 'lists'; Steps = @('tracer', 'reconnect', 'errors', 'adopt', 'restart'); Names = @('tracer', 'reconnect', 'errors', 'adopt', 'restart'); IgnoreCase = $true }
    # tools/check-audio-tiles.ps1: a stand-in takes the parts of its side away; -CrashRecovery is the mode of K, D and T and takes the other parts away.
    [pscustomobject]@{ Check = 'check-audio-tiles'; Switch = 'NetflixStandIn'; Kind = 'forbids'; Steps = @('start', 'home', 'moonlight', 'web', 'end'); Names = @() }
    [pscustomobject]@{ Check = 'check-audio-tiles'; Switch = 'MoonlightStandIn'; Kind = 'forbids'; Steps = @('home', 'moonlight', 'web', 'end'); Names = @() }
    [pscustomobject]@{ Check = 'check-audio-tiles'; Switch = 'CrashRecovery'; Kind = 'needs'; Steps = @('K', 'D', 'T'); Names = @() }
    [pscustomobject]@{ Check = 'check-audio-tiles'; Switch = 'CrashRecovery'; Kind = 'forbids'; Steps = @('start', 'home', 'moonlight', 'web', 'end'); Names = @() }
    # tools/check-supervise.ps1: the steps 12 and 14 are not-selected without -Netflix; tools/check-update.ps1: the step G is not-selected without -GitHub. The map has these switches today; the rows keep them.
    [pscustomobject]@{ Check = 'check-supervise'; Switch = 'Netflix'; Kind = 'needs'; Steps = @('12', '14'); Names = @() }
    [pscustomobject]@{ Check = 'check-update'; Switch = 'GitHub'; Kind = 'needs'; Steps = @('G'); Names = @() }
)
$desktopItemPattern = '^desktop:\S+\z'
# Ticket 3.20: the ids of the cases of a check on the desktop (`desktop:check-<check>#<case>`) are not classes: the bijection of the classes skips them. Ticket 3.21: they have a bijection of their own with
# $desktopCases of the check ($desktopCasePattern: group 1 is the check, group 2 the case).
$desktopCaseIdPattern = '^desktop:check-[a-z0-9-]+#'
$desktopCasePattern = '^desktop:(check-[a-z0-9-]+)#(.+)\z'
# Ticket 3.20: the patterns of the reader of the Desktop classes, the same as DesktopTraitGuardTests (TypeDeclaration, DesktopTrait).
$typeDeclarationPattern = '\b(?:record\s+(?:class|struct)|record|class|struct|interface|enum)\s+(?<name>@?[A-Za-z_]\w*)'
$desktopTraitPattern = '\bTrait(?:Attribute)?\s*\(\s*"Category"\s*,\s*"Desktop"\s*\)'
$namespacePattern = '\bnamespace\s+([A-Za-z_][\w.]*)\s*([;{])'
# Ticket 3.5 (AD-22, "Inventory of the gate"): the forms of the test ids that the map test checks, the results of an inventory record and the two editions of a self-test.
$dotnetIdPattern = '^[^\s()\[\]]+\.[^\s()\[\]]+\.[^\s()\[\]]+\z'
# Ticket 3.6: `<path>#<name>` of vitest, vitest-edge and node: a path below its base (no drive letter, no leading `/`, no `\`, no `#`), then `#` and a name that is not empty and has no white space at its ends.
$pathNamePattern = '^(?![A-Za-z]:|/)[^\\#]+#\S(?:.*\S)?\z'
# The runners that have an inventory file of their own, <runner>.jsonl, with records of the fields runner, test and result.
$testRunners = @('dotnet', 'vitest', 'vitest-edge', 'node')
$caseIdPattern = '^check-[a-z0-9-]+#\S(?:.*\S)?\z'
$resultPattern = '^(PASS|FAIL|SKIP)\z'
$editions = @('5.1', '7')
# Ticket 3.22 (AD-22, the guard L0): the old exclusion variable is named in two parts, so that `git grep` finds only comments; the commands that set a variable by name; the name `Steps` with a scope prefix;
# the cache of the analysis of a check file (key: path, length and time of the file).
$excludedName = 'Excluded' + 'Steps'
$excludedNamePattern = '^(?i:(?:[a-z]+:)?' + $excludedName + ')\z'
$stepsNamePattern = '^(?i:(?:script|global|local|private):)?(?i:Steps)\z'
$variableCommands = @('set-variable', 'sv', 'set', 'new-variable', 'nv')
$checkAnalysisCache = @{}

function Test-IsText {
    # A string with at least one character that is not white space.
    param($Value)
    return ($Value -is [string]) -and $Value.Trim() -ne ''
}

function Get-OskScenarioCall {
    # Ticket 6.5: the call of the scenario of a step of check-osk-netflix (the table at the top of the script).
    param([string]$Step)
    if ($Step -cmatch '^F') { return $oskForegroundCall }
    if ($Step -cmatch '^M') { return $oskMoonlightCall }
    return $oskWebCall
}

function Get-SwitchRunProblem {
    # Backlog-41: '' when the call selects the step, else the text after `run does not select the step: ` (the first rule of the table that the call breaks). The caller has checked that the call starts with tools/<check>.ps1.
    param([string]$Check, [string]$Step, [string]$Call)
    $rest = $Call.Substring(('tools/' + $Check + '.ps1').Length)
    $tokens = @($rest -split '\s+' | Where-Object { $_ -ne '' })
    foreach ($rule in $switchStepRules) {
        if ($rule.Check -cne $Check) { continue }
        $index = [System.Array]::IndexOf([string[]]$rule.Steps, $Step)
        if ($index -lt 0) { continue }
        # The token of the switch: -<name> or -<name>:<value>, where <name> is not empty and the full name of the switch starts with it (PowerShell binds the prefix of a parameter, with no regard to the case).
        $at = -1
        for ($i = 0; $i -lt $tokens.Count; $i++) {
            if (-not $tokens[$i].StartsWith('-', [System.StringComparison]::Ordinal)) { continue }
            $name = $tokens[$i].Substring(1)
            $colon = $name.IndexOf(':')
            if ($colon -ge 0) { $name = $name.Substring(0, $colon) }
            if ($name -ne '' -and $rule.Switch.StartsWith($name, [System.StringComparison]::OrdinalIgnoreCase)) { $at = $i; break }
        }
        if ($rule.Kind -ceq 'needs') {
            if ($at -lt 0) { return ('the call has no -' + $rule.Switch) }
        }
        elseif ($rule.Kind -ceq 'forbids') {
            if ($at -ge 0) { return ('the call has -' + $rule.Switch) }
        }
        elseif ($at -ge 0) {
            # kind lists: the value is the text after the colon, then the next tokens up to the next switch; the names are split at the comma and compared in the ordinal way (with no regard to the case for a rule with IgnoreCase).
            $value = ''
            $colon = $tokens[$at].IndexOf(':')
            if ($colon -ge 0) { $value = $tokens[$at].Substring($colon + 1) }
            for ($i = $at + 1; $i -lt $tokens.Count -and -not $tokens[$i].StartsWith('-', [System.StringComparison]::Ordinal); $i++) { $value += ' ' + $tokens[$i] }
            $names = @($value -split ',' | ForEach-Object { $_.Trim().Trim('''', '"') } | Where-Object { $_ -ne '' })
            $named = if ($rule.PSObject.Properties['IgnoreCase'] -and $rule.IgnoreCase) { $names -contains $rule.Names[$index] } else { $names -ccontains $rule.Names[$index] }
            if (-not $named) { return ('-' + $rule.Switch + ' of the call does not name ' + $rule.Names[$index]) }
        }
    }
    return ''
}

function Get-SwitchRuleTableProblems {
    # Backlog-41: the problems of a table of switch rules, as texts: a kind that is not needs, forbids or lists; a Switch that is not a parameter of its check (AST of tools/<check>.ps1 in $ToolsDir); a step that has no item
    # <check>#<step> in the map; a step that the rule names twice; a number of names that is not the number of steps for a lists rule (and none for another kind). A typo in the table would switch the guard off for a step with no line.
    param($Rules, $Map, [string]$ToolsDir)
    $lines = New-Object System.Collections.Generic.List[string]
    $ids = New-Object 'System.Collections.Generic.HashSet[string]' ([System.StringComparer]::Ordinal)
    foreach ($item in @($Map.items)) { [void]$ids.Add([string]$item.id) }
    $parameters = @{}
    foreach ($rule in $Rules) {
        $label = '{0} -{1} ({2})' -f $rule.Check, $rule.Switch, $rule.Kind
        if (@('needs', 'forbids', 'lists') -cnotcontains $rule.Kind) { $lines.Add(('rule {0}: the kind is not needs, forbids or lists' -f $label)) }
        if (-not $parameters.ContainsKey($rule.Check)) {
            $names = @()
            $checkFile = Join-Path $ToolsDir ($rule.Check + '.ps1')
            # A missing or broken check file has its own line (one cause, one line), not the line of a missing parameter.
            if (-not (Test-Path -LiteralPath $checkFile -PathType Leaf)) { $names = $null; $lines.Add(('rule {0}: tools/{1}.ps1 does not exist' -f $label, $rule.Check)) }
            else {
                $parseErrors = $null
                $ast = [System.Management.Automation.Language.Parser]::ParseFile($checkFile, [ref]$null, [ref]$parseErrors)
                if (@($parseErrors).Count -gt 0) { $names = $null; $lines.Add(('rule {0}: tools/{1}.ps1 has a syntax error: {2}' -f $label, $rule.Check, @($parseErrors)[0].Message)) }
                elseif ($null -ne $ast.ParamBlock) { $names = @($ast.ParamBlock.Parameters | ForEach-Object { $_.Name.VariablePath.UserPath }) }
            }
            $parameters[$rule.Check] = $names
        }
        if ($null -ne $parameters[$rule.Check] -and @($parameters[$rule.Check]) -cnotcontains $rule.Switch) { $lines.Add(('rule {0}: the check has no parameter {1}' -f $label, $rule.Switch)) }
        $seen = New-Object 'System.Collections.Generic.HashSet[string]' ([System.StringComparer]::Ordinal)
        foreach ($step in @($rule.Steps)) {
            if (-not $seen.Add([string]$step)) { $lines.Add(('rule {0}: the step {1} is named twice' -f $label, $step)) }
            if (-not $ids.Contains($rule.Check + '#' + $step)) { $lines.Add(('rule {0}: the map has no item {1}#{2}' -f $label, $rule.Check, $step)) }
        }
        $wanted = if ($rule.Kind -ceq 'lists') { @($rule.Steps).Count } else { 0 }
        if (@($rule.Names).Count -ne $wanted) { $lines.Add(('rule {0}: it has {1} names, wants {2}' -f $label, @($rule.Names).Count, $wanted)) }
    }
    return $lines.ToArray()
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
    # Ticket 6.7 (AD-22, DW-453): `excluded` and `needsPerson` only on a live-only or gap item of a check step `<check>#<step>` (not on a covered item, which would hide the regression that the
    # live run must show, and not on a `desktop:` item). The rule is checked only for a good status, so an item with no status has the one line of its status. It repeats Get-MapItemExclusion of
    # tools/check-netflix-dpad/verdict.ps1 (the script of the run reads the same rule); this script imports nothing, so it keeps its own copy.
    $statusIsGood = $status -is [string] -and $statuses -ccontains $status
    $isCheckStep = $Item.PSObject.Properties['id'] -and $Item.id -is [string] -and $Item.id -cmatch $checkItemPattern
    $liveOrGapCheckStep = $needsReason -and $isCheckStep
    if (& $has 'excluded') {
        if ($Item.excluded -isnot [string] -or $Item.excluded -cnotmatch '^DW-[0-9]+\z') { $problems.Add('excluded must be DW-<n>') }
        elseif ($statusIsGood -and -not $liveOrGapCheckStep) { $problems.Add('excluded is allowed only for a live-only or gap item of a check step') }
        elseif ($isCheckStep) {
            # A check that reads `excluded` itself at its start takes it only on a numbered step (Get-MapExclusions): a map that it rejects must be red in the gate, not at the first live run (DW-451).
            $null = $Item.id -cmatch $checkItemPattern
            if ($checksThatReadExcluded -ccontains $Matches[1] -and $Matches[2] -cnotmatch '^[0-9]+\z') { $problems.Add(('excluded of {0} must be on a numbered step (the check reads it at its start)' -f $Matches[1])) }
        }
    }
    if (& $has 'needsPerson') {
        if ($Item.needsPerson -isnot [bool] -or $Item.needsPerson -ne $true) { $problems.Add('needsPerson must be true when it is present') }
        elseif ($statusIsGood -and -not $liveOrGapCheckStep) { $problems.Add('needsPerson is allowed only for a live-only or gap item of a check step') }
    }
    if (& $has 'run') {
        $run = $Item.run
        if ($run -is [string]) {
            if ($needsReason -and -not (Test-IsText $run)) { $problems.Add('run must not be empty') }
        }
        elseif ($run -is [System.Array]) {
            # Ticket 6.4 (AD-22): a list of calls. Ordinal duplicates, as the rest of the map.
            if ($run.Count -eq 0) { $problems.Add('run must not be an empty list') }
            else {
                $calls = New-Object 'System.Collections.Generic.HashSet[string]' ([System.StringComparer]::Ordinal)
                $position = 0
                foreach ($call in $run) {
                    $position++
                    if (-not (Test-IsText $call)) { $problems.Add(('run element {0} must be a string that is not empty' -f $position)) }
                    elseif (-not $calls.Add($call)) { $problems.Add(('run has the call "{0}" twice' -f $call)) }
                }
            }
        }
        else { $problems.Add('run must be a string or a list of strings') }
    }
    elseif ($needsReason) { $problems.Add('a live-only or gap item needs run') }
    return $problems.ToArray()
}

function Read-TopLevelList {
    # What the top level of a parsed check file declares in the variable $<VariableName> (`$Steps`, ticket 3.3; `$desktopCases`, ticket 3.21), from its AST (the file is never run).
    # Returns Problems (texts), Declared ($true when the file assigns the variable once and the literal is good), Assigned (how many assignments the top level has), Items (the strings, in order) and Skip ($true when the declaration has a problem).
    # -ItemWord is the word of the texts ('step', 'case'); -NotEmpty makes an empty list a problem ($Steps; an empty $desktopCases is allowed).
    param($Ast, [string]$VariableName, [string]$ItemWord, [bool]$NotEmpty)
    $problems = New-Object System.Collections.Generic.List[string]
    # Only an assignment that is a statement of the top level of the script is a declaration. A variable $steps inside a function or a script block
    # (check-browserhost-e2e has such a local variable) is a local variable, not a declaration.
    # The begin, process and end blocks of the script are all top level; a scope prefix (script:, global:, local:) names the same variable.
    $namePattern = '^(?i:(?:script|global|local):)?(?i:' + [regex]::Escape($VariableName) + ')$'
    $topStatements = @(foreach ($block in @($Ast.BeginBlock, $Ast.ProcessBlock, $Ast.EndBlock)) { if ($null -ne $block) { @($block.Statements) } })
    $assignments = @(foreach ($statement in $topStatements) {
            if ($statement -isnot [System.Management.Automation.Language.AssignmentStatementAst]) { continue }
            $left = $statement.Left
            if ($left -is [System.Management.Automation.Language.ConvertExpressionAst]) { $left = $left.Child }
            if (($left -is [System.Management.Automation.Language.VariableExpressionAst]) -and ($left.VariablePath.UserPath -match $namePattern)) { $statement }
        })
    if ($assignments.Count -eq 0) { return [pscustomobject]@{ Problems = @(); Declared = $false; Assigned = 0; Items = @(); Skip = $false } }
    if ($assignments.Count -gt 1) {
        return [pscustomobject]@{ Problems = @(('the file assigns ${0} {1} times at the top level; it must do it once' -f $VariableName, $assignments.Count)); Declared = $false; Assigned = $assignments.Count; Items = @(); Skip = $true }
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
    $items = New-Object System.Collections.Generic.List[string]
    if ($literal) {
        foreach ($element in $elements) {
            if ($element -is [System.Management.Automation.Language.StringConstantExpressionAst] -and $element.StringConstantType -ne [System.Management.Automation.Language.StringConstantType]::BareWord) { $items.Add([string]$element.Value) }
            else { $literal = $false }
        }
    }
    if (-not $literal) { $problems.Add(('${0} must be a literal @(...) of strings (an array of constant strings, no variable and no expression)' -f $VariableName)) }
    elseif ($NotEmpty -and $items.Count -eq 0) { $problems.Add(('${0} is empty' -f $VariableName)) }
    else {
        $seen = New-Object 'System.Collections.Generic.HashSet[string]' ([System.StringComparer]::Ordinal)
        foreach ($item in $items) {
            if ($item -cnotmatch $stepIdPattern) { $problems.Add(('the {0} "{1}" is not an id of the form [0-9A-Za-z][0-9A-Za-z-]*' -f $ItemWord, $item)) }
            if (-not $seen.Add($item)) { $problems.Add(('the {0} "{1}" is in ${2} twice' -f $ItemWord, $item, $VariableName)) }
        }
    }
    return [pscustomobject]@{ Problems = $problems.ToArray(); Declared = ($problems.Count -eq 0); Assigned = 1; Items = $items.ToArray(); Skip = ($problems.Count -gt 0) }
}

function Read-StepsTable {
    # The table of the two readers of the `$Steps` declaration (ticket 6.7): tools/fixtures/steps-declarations.json beside this script.
    return ([System.IO.File]::ReadAllText((Join-Path $PSScriptRoot 'fixtures\steps-declarations.json')) | ConvertFrom-Json)
}

function Get-StepsTableDifferences {
    # Ticket 6.7 (AD-22, DW-439): the table tools/fixtures/steps-declarations.json is the one list of cases for the two readers of the `$Steps` declaration of a check: Read-TopLevelList (this script) and Read-StepsDeclaration
    # (tools/check-dpad-verdict.ps1). -Reader takes the parsed script of a row and returns Declared, Items and Problems; -Table is the parsed file. Returns the texts of what is wrong, none when every row gives its
    # `declared`, `steps` and `problem`. A script of a row is only parsed, never run. Also the shape of the table: a row has name (`^[a-z0-9-]+$`, once), script (text), declared and problem (true or false) and steps (a list of strings).
    param($Table, [scriptblock]$Reader)
    $found = New-Object System.Collections.Generic.List[string]
    $names = New-Object 'System.Collections.Generic.HashSet[string]' ([System.StringComparer]::Ordinal)
    if ($Table.schemaVersion -ne 1 -or $null -eq $Table.PSObject.Properties['cases'] -or @($Table.cases).Count -eq 0) { $found.Add('the table has no schemaVersion 1 and a list of cases'); return $found.ToArray() }
    foreach ($row in @($Table.cases)) {
        $name = [string]$row.name
        if ($name -cnotmatch '^[a-z0-9-]+\z' -or -not $names.Add($name)) { $found.Add("row '$name': the name is not [a-z0-9-]+ or is used twice"); continue }
        if ($row.script -isnot [string] -or $row.declared -isnot [bool] -or $row.problem -isnot [bool] -or $null -eq $row.PSObject.Properties['steps']) { $found.Add("row '$name': script, declared, steps or problem is missing or of the wrong type"); continue }
        $errors = $null
        $ast = [System.Management.Automation.Language.Parser]::ParseInput($row.script, [ref]$null, [ref]$errors)
        if ($errors.Count -gt 0) { $found.Add("row '$name': the script does not parse: $($errors[0].Message)"); continue }
        $got = & $Reader $ast
        $gotSteps = (@($got.Items) -join [string][char]31)
        $wantSteps = (@($row.steps) -join [string][char]31)
        $gotProblem = @($got.Problems).Count -gt 0
        if ([bool]$got.Declared -ne $row.declared -or @($got.Items).Count -ne @($row.steps).Count -or $gotSteps -cne $wantSteps -or $gotProblem -ne $row.problem) {
            $found.Add(("row '{0}': declared {1} steps [{2}] problem {3}, expected declared {4} steps [{5}] problem {6}" -f $name, [bool]$got.Declared, (@($got.Items) -join ','), $gotProblem, $row.declared, (@($row.steps) -join ','), $row.problem))
        }
    }
    return $found.ToArray()
}

function Get-OldEndBlockStepsDeclared {
    # Ticket 6.7: a model of the reader that tools/check-dpad-verdict.ps1 had before this ticket (never run, it only finds the assignment): one assignment, in the end block of the script,
    # whose left side is exactly the text `$Steps`. It does not see a begin or process block, a scope prefix, a type or another case of the letters. Used to prove that the table of the readers sees the rule that changed.
    param($Ast)
    $found = @($Ast.EndBlock.Statements | Where-Object { $_ -is [System.Management.Automation.Language.AssignmentStatementAst] -and $_.Left.Extent.Text -ceq '$Steps' })
    return [pscustomobject]@{ Declared = ($found.Count -eq 1); Items = @(); Problems = @() }
}

function Test-NamePrefix {
    # Whether a parameter name written in a command is a prefix of the full parameter name, not case-sensitive: `-Id`, `-I` and `-id` all name the parameter Id.
    param([string]$Written, [string]$Full)
    return $Written.Length -gt 0 -and $Full.StartsWith($Written, [System.StringComparison]::OrdinalIgnoreCase)
}

function Get-ConstantStrings {
    # The constant strings of one argument of a command: a string, or a list of strings. Anything else (a variable, an expression) gives nothing.
    param($Node)
    if ($Node -is [System.Management.Automation.Language.StringConstantExpressionAst]) { return @([string]$Node.Value) }
    if ($Node -is [System.Management.Automation.Language.ArrayLiteralAst]) {
        return @(foreach ($element in $Node.Elements) { if ($element -is [System.Management.Automation.Language.StringConstantExpressionAst]) { [string]$element.Value } })
    }
    return @()
}

function Get-ParameterValueNode {
    # The node of the value of the parameter at an index of the elements of a command: the argument of `-Name:<value>`, or the element after `-Name <value>`. $null when there is none.
    param($Elements, [int]$Index)
    $parameter = $Elements[$Index]
    if ($null -ne $parameter.Argument) { return $parameter.Argument }
    if ($Index + 1 -lt $Elements.Count -and $Elements[$Index + 1] -isnot [System.Management.Automation.Language.CommandParameterAst]) { return $Elements[$Index + 1] }
    return $null
}

function Get-VariableCommandNames {
    # The names that a Set-Variable or New-Variable command gives to a variable (ticket 3.22): the value of -Name (or -Name:), else the first positional argument. Constant strings only.
    param($Command)
    $elements = @($Command.CommandElements)
    $valueParameters = @('Value', 'Include', 'Exclude', 'Scope', 'Option', 'Description', 'Visibility')
    for ($i = 1; $i -lt $elements.Count; $i++) {
        $element = $elements[$i]
        if ($element -is [System.Management.Automation.Language.CommandParameterAst]) {
            if (Test-NamePrefix -Written $element.ParameterName -Full 'Name') { return @(Get-ConstantStrings (Get-ParameterValueNode $elements $i)) }
            # A parameter that takes a value (not a switch) uses the next element as its value, so that element is not the first positional argument.
            if ($null -eq $element.Argument) {
                foreach ($full in $valueParameters) { if (Test-NamePrefix -Written $element.ParameterName -Full $full) { $i++; break } }
            }
            continue
        }
        return @(Get-ConstantStrings $element)
    }
    return @()
}

function Get-ConstantId {
    # The text of a constant argument: a string (any quote, or a bare word), or a number that the command binds to a string parameter (`-Id 3` is the id "3"). $null for anything else.
    param($Node)
    if ($Node -is [System.Management.Automation.Language.StringConstantExpressionAst]) { return [string]$Node.Value }
    if ($Node -is [System.Management.Automation.Language.ConstantExpressionAst] -and ($Node.Value -is [int] -or $Node.Value -is [long] -or $Node.Value -is [double] -or $Node.Value -is [decimal])) {
        return [System.Convert]::ToString($Node.Value, [System.Globalization.CultureInfo]::InvariantCulture)
    }
    return $null
}

function Get-StepResultId {
    # The step id of a call of Write-StepResult when it is a constant string (ticket 3.22): the value of -Id (or -Id:), else the first positional argument. $null for a variable or an expression.
    param($Command)
    $elements = @($Command.CommandElements)
    $valueParameters = @('Result', 'Reason', 'Ledger')
    $positional = $null
    for ($i = 1; $i -lt $elements.Count; $i++) {
        $element = $elements[$i]
        if ($element -is [System.Management.Automation.Language.CommandParameterAst]) {
            if (Test-NamePrefix -Written $element.ParameterName -Full 'Id') {
                $value = Get-ParameterValueNode $elements $i
                return (Get-ConstantId $value)
            }
            if ($null -eq $element.Argument) {
                foreach ($full in $valueParameters) { if (Test-NamePrefix -Written $element.ParameterName -Full $full) { $i++; break } }
            }
            continue
        }
        if ($null -eq $positional) { $positional = $element }
    }
    return (Get-ConstantId $positional)
}

function Read-CheckFile {
    # What one check file declares in `$Steps` and in `$desktopCases`, from its AST (the file is parsed once, never run), and what the rules of the guard L0 read from it (ticket 3.22).
    # Returns Parsed, Problems, Declared, Assigned (how many assignments of `$Steps` the top level has), Steps and Skip for `$Steps` (ticket 3.3), Cases (the object of Read-TopLevelList: Problems, Declared, Items, Skip)
    # for `$desktopCases` (ticket 3.21), and, for the rules of the live and the pure checks (the caller knows which check is which): ExcludedLines (the lines that use the old exclusion variable or name it in
    # Set-Variable or New-Variable), SetVariables (Line and Command of each Set-Variable or New-Variable of the name Steps), Reassigned (the lines of the assignments of `$Steps` that are not the declaration),
    # StepCalls (the ids that a call of Write-StepResult gives as a constant string, ordinal), HasSelfTestParam, HasStepLineCall (a call of Get-StepLineProblems with -Lines and -Steps) and ScriptsListed
    # (the constant strings of the parameter -Scripts of any command).
    # A syntax error is one problem of the steps and skips both bijections; the other fields are empty.
    param([string]$Path)
    $tokens = $null
    $parseErrors = $null
    $ast = [System.Management.Automation.Language.Parser]::ParseFile($Path, [ref]$tokens, [ref]$parseErrors)
    $stepCalls = New-Object 'System.Collections.Generic.HashSet[string]' ([System.StringComparer]::Ordinal)
    if (@($parseErrors).Count -gt 0) {
        return [pscustomobject]@{
            Parsed = $false; Problems = @('the file has a syntax error: ' + @($parseErrors)[0].Message); Declared = $false; Assigned = 0; Steps = @(); Skip = $true
            Cases = [pscustomobject]@{ Problems = @(); Declared = $false; Items = @(); Skip = $true }
            ExcludedLines = @(); SetVariables = @(); Reassigned = @(); StepCalls = $stepCalls; HasSelfTestParam = $false; HasStepLineCall = $false; ScriptsListed = @()
        }
    }
    $stepsResult = Read-TopLevelList -Ast $ast -VariableName 'Steps' -ItemWord 'step' -NotEmpty $true
    $casesResult = Read-TopLevelList -Ast $ast -VariableName 'desktopCases' -ItemWord 'case' -NotEmpty $false
    # The assignments that are statements of the top level of the script (the begin, process and end blocks) with a plain variable on the left: the declarations. Another assignment of `$Steps` is a second one.
    $topStatements = @(foreach ($block in @($ast.BeginBlock, $ast.ProcessBlock, $ast.EndBlock)) { if ($null -ne $block) { @($block.Statements) } })
    $topAssignments = New-Object 'System.Collections.Generic.HashSet[object]'
    foreach ($statement in $topStatements) {
        if ($statement -isnot [System.Management.Automation.Language.AssignmentStatementAst]) { continue }
        $left = $statement.Left
        if ($left -is [System.Management.Automation.Language.ConvertExpressionAst]) { $left = $left.Child }
        if ($left -is [System.Management.Automation.Language.VariableExpressionAst]) { [void]$topAssignments.Add($statement) }
    }
    $excludedLines = New-Object System.Collections.Generic.List[int]
    $setVariables = New-Object System.Collections.Generic.List[object]
    $reassigned = New-Object System.Collections.Generic.List[int]
    $scriptsListed = New-Object System.Collections.Generic.List[string]
    $hasStepLineCall = $false
    # One walk of the whole tree (the nodes of functions and script blocks too): the variables, the assignments and the commands.
    $nodes = @($ast.FindAll({ param($n) $n -is [System.Management.Automation.Language.VariableExpressionAst] -or $n -is [System.Management.Automation.Language.CommandAst] -or $n -is [System.Management.Automation.Language.AssignmentStatementAst] }, $true))
    foreach ($node in $nodes) {
        if ($node -is [System.Management.Automation.Language.VariableExpressionAst]) {
            if ($node.VariablePath.UserPath -match $excludedNamePattern) { $excludedLines.Add($node.Extent.StartLineNumber) }
        }
        elseif ($node -is [System.Management.Automation.Language.AssignmentStatementAst]) {
            if ($topAssignments.Contains($node)) { continue }
            $targets = @($node.Left)
            if ($node.Left -is [System.Management.Automation.Language.ArrayLiteralAst]) { $targets = @($node.Left.Elements) }
            foreach ($target in $targets) {
                if ($target -is [System.Management.Automation.Language.ConvertExpressionAst]) { $target = $target.Child }
                if ($target -is [System.Management.Automation.Language.VariableExpressionAst] -and $target.VariablePath.UserPath -match $stepsNamePattern) { $reassigned.Add($node.Extent.StartLineNumber); break }
            }
        }
        else {
            $elements = @($node.CommandElements)
            for ($i = 1; $i -lt $elements.Count; $i++) {
                if ($elements[$i] -is [System.Management.Automation.Language.CommandParameterAst] -and $elements[$i].ParameterName -ieq 'Scripts') {
                    $value = Get-ParameterValueNode $elements $i
                    if ($null -ne $value) {
                        foreach ($string in @($value.FindAll({ param($s) $s -is [System.Management.Automation.Language.StringConstantExpressionAst] }, $true)) + @($value)) {
                            if ($string -is [System.Management.Automation.Language.StringConstantExpressionAst]) { $scriptsListed.Add([string]$string.Value) }
                        }
                    }
                }
            }
            $commandName = $node.GetCommandName()
            if ($null -eq $commandName) { continue }
            $lower = $commandName.ToLowerInvariant()
            if ($variableCommands -ccontains $lower) {
                foreach ($name in @(Get-VariableCommandNames -Command $node)) {
                    if ($name -match $excludedNamePattern) { $excludedLines.Add($node.Extent.StartLineNumber) }
                    if ($name -match $stepsNamePattern) { $setVariables.Add([pscustomobject]@{ Line = $node.Extent.StartLineNumber; Command = $commandName }) }
                }
            }
            elseif ($lower -ceq 'write-stepresult') {
                $id = Get-StepResultId -Command $node
                if ($null -ne $id) { [void]$stepCalls.Add($id) }
            }
            elseif ($lower -ceq 'get-steplineproblems') {
                $named = @($elements | Where-Object { $_ -is [System.Management.Automation.Language.CommandParameterAst] } | ForEach-Object { $_.ParameterName })
                $hasLines = @($named | Where-Object { Test-NamePrefix -Written $_ -Full 'Lines' }).Count -gt 0
                $hasSteps = @($named | Where-Object { Test-NamePrefix -Written $_ -Full 'Steps' }).Count -gt 0
                if ($hasLines -and $hasSteps) { $hasStepLineCall = $true }
            }
        }
    }
    $hasSelfTest = $false
    if ($null -ne $ast.ParamBlock) {
        foreach ($parameter in $ast.ParamBlock.Parameters) { if ($parameter.Name.VariablePath.UserPath -ieq 'SelfTest') { $hasSelfTest = $true } }
    }
    return [pscustomobject]@{
        Parsed = $true; Problems = $stepsResult.Problems; Declared = $stepsResult.Declared; Assigned = $stepsResult.Assigned; Steps = $stepsResult.Items; Skip = $stepsResult.Skip; Cases = $casesResult
        ExcludedLines = @($excludedLines | Sort-Object -Unique); SetVariables = $setVariables.ToArray(); Reassigned = @($reassigned | Sort-Object -Unique); StepCalls = $stepCalls
        HasSelfTestParam = $hasSelfTest; HasStepLineCall = $hasStepLineCall; ScriptsListed = $scriptsListed.ToArray()
    }
}

function Get-CheckDeclarations {
    # What one check file declares and what the rules of the guard L0 read from it (Read-CheckFile). The result is cached for the path, the length and the time of the file: the self-test reads
    # the real folder of the checks in many cases (ticket 3.22).
    param([string]$Path)
    $file = New-Object System.IO.FileInfo($Path)
    $key = '{0}|{1}|{2}' -f $file.FullName, $file.Length, $file.LastWriteTimeUtc.Ticks
    if ($script:checkAnalysisCache.ContainsKey($key)) { return $script:checkAnalysisCache[$key] }
    $result = Read-CheckFile -Path $Path
    $script:checkAnalysisCache[$key] = $result
    return $result
}

function Read-PureChecks {
    # Ticket 3.22 (AD-22): the pure checks of the gate are the rows of `$pureCheckTable` in <ChecksDir>\run-gates.ps1, which is parsed (AST) and never run. The one assignment at the top level
    # is `$pureCheckTable = @(...)` of rows `[pscustomobject]@{ Check = '<check>'; ... }` with a constant Check. Returns Problems (the `FAIL map: ...` lines) and Checks (the names, in the order of the table;
    # $null when there is a problem: the rules of the live and the pure checks are then off for the run).
    param([string]$ChecksDir)
    $path = Join-Path $ChecksDir 'run-gates.ps1'
    if (-not (Test-Path -LiteralPath $path -PathType Leaf)) {
        return [pscustomobject]@{ Problems = @(('FAIL map: the gate script {0} does not exist; the pure checks are the rows of its $pureCheckTable' -f $path)); Checks = $null }
    }
    $tokens = $null
    $parseErrors = $null
    $ast = [System.Management.Automation.Language.Parser]::ParseFile($path, [ref]$tokens, [ref]$parseErrors)
    if (@($parseErrors).Count -gt 0) {
        return [pscustomobject]@{ Problems = @(('FAIL map: the gate script {0} has a syntax error: {1}' -f $path, @($parseErrors)[0].Message)); Checks = $null }
    }
    $noTable = [pscustomobject]@{ Problems = @(('FAIL map: the gate script {0} has no literal $pureCheckTable at the top level (one assignment of @(...) of [pscustomobject]@{{ Check = ''<check>''; ... }} rows with a constant Check)' -f $path)); Checks = $null }
    $namePattern = '^(?i:(?:script|global|local):)?(?i:pureCheckTable)\z'
    $topStatements = @(foreach ($block in @($ast.BeginBlock, $ast.ProcessBlock, $ast.EndBlock)) { if ($null -ne $block) { @($block.Statements) } })
    $assignments = @(foreach ($statement in $topStatements) {
            if ($statement -isnot [System.Management.Automation.Language.AssignmentStatementAst]) { continue }
            $left = $statement.Left
            if ($left -is [System.Management.Automation.Language.ConvertExpressionAst]) { $left = $left.Child }
            if (($left -is [System.Management.Automation.Language.VariableExpressionAst]) -and ($left.VariablePath.UserPath -match $namePattern)) { $statement }
        })
    if ($assignments.Count -ne 1) { return $noTable }
    $right = $assignments[0].Right
    $expression = $null
    if ($right -is [System.Management.Automation.Language.CommandExpressionAst]) { $expression = $right.Expression }
    elseif ($right -is [System.Management.Automation.Language.PipelineAst] -and $right.PipelineElements.Count -eq 1 -and $right.PipelineElements[0] -is [System.Management.Automation.Language.CommandExpressionAst]) {
        $expression = $right.PipelineElements[0].Expression
    }
    if ($expression -isnot [System.Management.Automation.Language.ArrayExpressionAst]) { return $noTable }
    $rows = New-Object System.Collections.Generic.List[object]
    foreach ($statement in @($expression.SubExpression.Statements)) {
        $inner = $null
        if ($statement -is [System.Management.Automation.Language.PipelineAst] -and $statement.PipelineElements.Count -eq 1 -and $statement.PipelineElements[0] -is [System.Management.Automation.Language.CommandExpressionAst]) {
            $inner = $statement.PipelineElements[0].Expression
        }
        if ($inner -is [System.Management.Automation.Language.ArrayLiteralAst]) { foreach ($element in $inner.Elements) { $rows.Add($element) } }
        elseif ($null -ne $inner) { $rows.Add($inner) }
        else { return $noTable }
    }
    $checks = New-Object System.Collections.Generic.List[string]
    foreach ($row in $rows) {
        if ($row -isnot [System.Management.Automation.Language.ConvertExpressionAst] -or $row.Type.TypeName.Name -ine 'pscustomobject' -or $row.Child -isnot [System.Management.Automation.Language.HashtableAst]) { return $noTable }
        $name = $null
        foreach ($pair in $row.Child.KeyValuePairs) {
            if ($pair.Item1 -isnot [System.Management.Automation.Language.StringConstantExpressionAst] -or $pair.Item1.Value -ine 'Check') { continue }
            $value = $pair.Item2
            if ($value -is [System.Management.Automation.Language.PipelineAst] -and $value.PipelineElements.Count -eq 1 -and $value.PipelineElements[0] -is [System.Management.Automation.Language.CommandExpressionAst]) { $value = $value.PipelineElements[0].Expression }
            if ($value -is [System.Management.Automation.Language.StringConstantExpressionAst] -and ([string]$value.Value).Trim() -ne '') { $name = [string]$value.Value }
        }
        if ($null -eq $name) { return $noTable }
        $checks.Add($name)
    }
    return [pscustomobject]@{ Problems = @(); Checks = $checks.ToArray() }
}

function Test-InventoryRecord {
    # Whether one object of an inventory file has the fields of its kind (the runner of the file: dotnet, vitest, vitest-edge or node; or cases for cases.jsonl); extra fields are allowed (reason, rows).
    # Ticket 3.6: a file of a runner has only records of that runner (the field runner is the kind).
    param($Record, [string]$Kind)
    if ($Record -isnot [System.Management.Automation.PSCustomObject]) { return $false }
    $field = { param($n) $Record.PSObject.Properties[$n] -and $Record.PSObject.Properties[$n].Value -is [string] }
    if (-not ((& $field 'runner') -and (& $field 'result') -and $Record.result -cmatch $resultPattern)) { return $false }
    if ($testRunners -ccontains $Kind) { return ($Record.runner -ceq $Kind) -and (& $field 'test') -and $Record.test.Length -gt 0 }
    return (@('selftest', 'check') -ccontains $Record.runner) -and (& $field 'check') -and (& $field 'edition') -and ($editions -ccontains $Record.edition) -and (& $field 'case') -and $Record.check.Length -gt 0 -and $Record.case.Length -gt 0
}

function Read-InventoryFile {
    # Reads one inventory file once. Returns Exists, Records (the objects of the good lines, in order) and Problems (`FAIL inventory: <file> line <n> ...` texts).
    # The lines are parsed as one JSON array (fast); when that fails or the count is not the count of the lines, each line is parsed alone, so that a bad line has its number.
    param([string]$Dir, [string]$FileName, [string]$Kind)
    $records = New-Object System.Collections.Generic.List[object]
    $problems = New-Object System.Collections.Generic.List[string]
    $exists = $false
    $path = if ($Dir -ne '') { Join-Path $Dir $FileName } else { '' }
    if ($path -ne '' -and (Test-Path -LiteralPath $path -PathType Leaf)) {
        $exists = $true
        $text = $null
        try { $text = [System.IO.File]::ReadAllText($path) }
        catch { $problems.Add(('FAIL inventory: {0} is not readable: {1}' -f $FileName, ($_.Exception.Message -replace '\s+', ' '))) }
        if ($null -ne $text) {
            $lines = New-Object System.Collections.Generic.List[object]
            $number = 0
            foreach ($raw in ($text -split "`n")) {
                $number++
                $line = $raw.TrimEnd("`r")
                if ($line.Length -gt 0) { $lines.Add([pscustomobject]@{ Number = $number; Text = $line }) }
            }
            $objects = $null
            if ($lines.Count -gt 0) {
                try {
                    # An object around the array: Windows PowerShell 5.1 does not unroll an array that ConvertFrom-Json returns, pwsh 7 does.
                    $whole = ('{"r":[' + (@($lines | ForEach-Object { $_.Text }) -join ',') + ']}') | ConvertFrom-Json
                    if ($whole.r -is [System.Array] -and $whole.r.Count -eq $lines.Count) { $objects = @($whole.r) }
                }
                catch { $objects = $null }
                # `$broken[$i]` is true for a line that is not JSON (its problem is added here, and it is not judged as a record).
                $broken = New-Object bool[] $lines.Count
                if ($null -eq $objects) {
                    $single = New-Object System.Collections.Generic.List[object]
                    for ($i = 0; $i -lt $lines.Count; $i++) {
                        $value = $null
                        try { $value = $lines[$i].Text | ConvertFrom-Json }
                        catch { $broken[$i] = $true; $problems.Add(('FAIL inventory: {0} line {1} is not JSON: {2}' -f $FileName, $lines[$i].Number, ($_.Exception.Message -replace '\s+', ' '))) }
                        $single.Add($value)
                    }
                    $objects = $single.ToArray()
                }
                for ($i = 0; $i -lt $lines.Count; $i++) {
                    if ($broken[$i]) { continue }
                    if (Test-InventoryRecord -Record $objects[$i] -Kind $Kind) { $records.Add($objects[$i]) }
                    else { $problems.Add(('FAIL inventory: {0} line {1} is not a record of {2} (a JSON object with the string fields of the schema)' -f $FileName, $lines[$i].Number, $Kind)) }
                }
            }
        }
    }
    return [pscustomobject]@{ Exists = $exists; Records = $records.ToArray(); Problems = $problems.ToArray() }
}

function Get-Inventory {
    # The inventory of one gate run (ticket 3.5, AD-22; ticket 3.6): the files of the runners (dotnet, vitest, vitest-edge, node) and cases.jsonl in a folder, read once and indexed. Tests = the index of
    # each runner file (the results of each name), `$null` for a file that is not there. Cases = the index of cases.jsonl, `$null` when it is not there.
    param([string]$Dir)
    $problems = New-Object System.Collections.Generic.List[string]
    $tests = New-Object 'System.Collections.Generic.Dictionary[string,object]' ([System.StringComparer]::Ordinal)
    foreach ($runner in $testRunners) {
        $file = Read-InventoryFile -Dir $Dir -FileName ($runner + '.jsonl') -Kind $runner
        foreach ($problem in $file.Problems) { $problems.Add($problem) }
        $index = $null
        if ($file.Exists) {
            $index = New-Object 'System.Collections.Generic.Dictionary[string,System.Collections.Generic.List[string]]' ([System.StringComparer]::Ordinal)
            foreach ($record in $file.Records) {
                if (-not $index.ContainsKey($record.test)) { $index[$record.test] = New-Object System.Collections.Generic.List[string] }
                $index[$record.test].Add($record.result)
            }
        }
        $tests[$runner] = $index
    }
    $casesFile = Read-InventoryFile -Dir $Dir -FileName 'cases.jsonl' -Kind 'cases'
    foreach ($problem in $casesFile.Problems) { $problems.Add($problem) }
    $cases = $null
    if ($casesFile.Exists) {
        $cases = New-Object 'System.Collections.Generic.Dictionary[string,System.Collections.Generic.List[object]]' ([System.StringComparer]::Ordinal)
        foreach ($record in $casesFile.Records) {
            $key = $record.runner + "`t" + $record.check + "`t" + $record.case
            if (-not $cases.ContainsKey($key)) { $cases[$key] = New-Object System.Collections.Generic.List[object] }
            $cases[$key].Add([pscustomobject]@{ Edition = $record.edition; Result = $record.result })
        }
    }
    return [pscustomobject]@{ Tests = $tests; Cases = $cases; Problems = $problems.ToArray() }
}

function Get-InventoryNameProblem {
    # The rule of the inventory for one name `<runner>:<id>` of a covered item (a name that passed the pattern of the runners): '' when the test is in the inventory as
    # executed and passed, else the text of the problem. dotnet, vitest, vitest-edge and node: every record of the name is PASS and there is one at least. selftest and check: the records of
    # (runner, check, case) are PASS in both editions and no record has another result. A runner without a file in the inventory gives `no inventory for runner <runner>`.
    # Ticket 3.6: the form of a name is checked first for every runner (dotnet: Namespace.Class.Method; vitest, vitest-edge, node: <path>#<name>; selftest, check: <check>#<case>). All comparisons are ordinal.
    param($Inventory, [string]$Name)
    $colon = $Name.IndexOf(':')
    $runner = $Name.Substring(0, $colon)
    $id = $Name.Substring($colon + 1)
    if ($runner -ceq 'dotnet' -and $id -cnotmatch $dotnetIdPattern) { return ('the test name "{0}" is not dotnet:Namespace.Class.Method' -f $Name) }
    if (@('vitest', 'vitest-edge', 'node') -ccontains $runner -and $id -cnotmatch $pathNamePattern) { return ('the test name "{0}" is not {1}:<path>#<name> (a path below its base, with no drive letter, no leading / and no backslash)' -f $Name, $runner) }
    if (@('selftest', 'check') -ccontains $runner -and $id -cnotmatch $caseIdPattern) { return ('the test name "{0}" is not {1}:<check>#<case>' -f $Name, $runner) }
    if ($testRunners -ccontains $runner) {
        $index = $Inventory.Tests[$runner]
        if ($null -eq $index) { return ('no inventory for runner {0}: there is no {0}.jsonl for the test "{1}" (run the map test with -InventoryDir of a gate run)' -f $runner, $Name) }
        if (-not $index.ContainsKey($id)) { return ('the test "{0}" is not in the inventory' -f $Name) }
        if (@($index[$id] | Where-Object { $_ -cne 'PASS' }).Count -gt 0) { return ('the test "{0}" did not pass in the inventory' -f $Name) }
        return ''
    }
    if ($null -eq $Inventory.Cases) { return ('no inventory for runner {0}: there is no cases.jsonl for the test "{1}" (run the map test with -InventoryDir of a gate run)' -f $runner, $Name) }
    $hash = $id.IndexOf('#')
    $key = $runner + "`t" + $id.Substring(0, $hash) + "`t" + $id.Substring($hash + 1)
    if (-not $Inventory.Cases.ContainsKey($key)) { return ('the test "{0}" is not in the inventory' -f $Name) }
    $found = $Inventory.Cases[$key]
    foreach ($edition in $editions) {
        $results = @($found | Where-Object { $_.Edition -ceq $edition } | ForEach-Object { $_.Result })
        if ($results.Count -eq 0 -or @($results | Where-Object { $_ -cne 'PASS' }).Count -gt 0) { return ('the test "{0}" did not pass in the inventory (edition {1})' -f $Name, $edition) }
    }
    return ''
}

# Ticket 3.20 (AD-22, R1): the reader of the test classes with the Desktop trait. It is a port of the reader of DesktopTraitGuardTests.cs (Lexer, FindTypes, HeaderBefore and the top-level
# rule of Analyze) to PowerShell: the map test has no parser of C# in Windows PowerShell 5.1, so the lexer is a loop over the characters. It works on text, so the self-test gives it a source in memory.
# The state of the lexer is in the script variables lexSource, lexLength, lexPos, lexCode and lexFull; each call of ConvertTo-CSharpViews sets them again.
$lexCodeStops = [char[]]@('/', "'", '"', '$', '@')
$lexHoleStops = [char[]]@('/', "'", '"', '$', '@', '{', '}')
$bracesStops = [char[]]@('{', '}')
$typeBodyStops = [char[]]@('(', ')', ';', '{')
$headerStops = [char[]]@(';', '{', '}')
$desktopClassCache = New-Object 'System.Collections.Generic.Dictionary[string,object]' ([System.StringComparer]::OrdinalIgnoreCase)

function Clear-LexRange {
    # Blanks the characters of a view from `From` up to `To` (not the new lines), as Blank of the guard does.
    param([char[]]$Target, [int]$From, [int]$To)
    $stop = [Math]::Min($To, $Target.Length)
    for ($k = [Math]::Max($From, 0); $k -lt $stop; $k++) {
        $ch = $Target[$k]
        if ($ch -ne "`n" -and $ch -ne "`r") { $Target[$k] = ' ' }
    }
}

function Read-LexChar {
    # A character literal ('x', '\n', '{'): the text between the quotes is blanked in Code. An unterminated one stops at the end of the line.
    $s = $script:lexSource
    $n = $script:lexLength
    $start = $script:lexPos
    $i = $start + 1
    while ($i -lt $n -and $s[$i] -ne "'" -and $s[$i] -ne "`n") {
        if ($s[$i] -eq '\') { $i += 2 } else { $i++ }
    }
    $i = [Math]::Min($i, $n)
    Clear-LexRange -Target $script:lexCode -From ($start + 1) -To $i
    if ($i -lt $n -and $s[$i] -eq "'") { $i++ }
    $script:lexPos = $i
}

function Read-LexStringBody {
    # The body of a string after its opening quotes: plain, verbatim (@""), raw ("""...""") and interpolated ($, with `Dollars` braces for a hole). The text of the string is blanked in Code,
    # the holes are scanned as code. An unterminated plain string stops at the end of the line.
    param([int]$Dollars, [bool]$Verbatim, [int]$RawQuotes)
    $s = $script:lexSource
    $n = $script:lexLength
    $i = $script:lexPos
    $segment = $i
    while ($i -lt $n) {
        $c = $s[$i]
        if ($RawQuotes -gt 0) {
            if ($c -eq '"') {
                $run = 0
                while ($i + $run -lt $n -and $s[$i + $run] -eq '"') { $run++ }
                if ($run -ge $RawQuotes) {
                    Clear-LexRange -Target $script:lexCode -From $segment -To $i
                    $script:lexPos = $i + $run
                    return
                }
                $i += $run
                continue
            }
        }
        elseif ($Verbatim) {
            if ($c -eq '"') {
                if ($i + 1 -lt $n -and $s[$i + 1] -eq '"') { $i += 2; continue }
                Clear-LexRange -Target $script:lexCode -From $segment -To $i
                $script:lexPos = $i + 1
                return
            }
        }
        else {
            if ($c -eq '\') { $i += 2; continue }
            if ($c -eq '"') {
                Clear-LexRange -Target $script:lexCode -From $segment -To $i
                $script:lexPos = $i + 1
                return
            }
            if ($c -eq "`n") {
                Clear-LexRange -Target $script:lexCode -From $segment -To $i
                $script:lexPos = $i
                return
            }
        }
        if ($Dollars -gt 0 -and $c -eq '{') {
            $run = 0
            while ($i + $run -lt $n -and $s[$i + $run] -eq '{') { $run++ }
            if ($Dollars -eq 1 -and $run -ge 2) { $i += 2; continue }
            if ($run -lt $Dollars) { $i += $run; continue }
            # The hole opens with the last `Dollars` braces of the run; the braces before them are text.
            $open = $i + $run - $Dollars
            Clear-LexRange -Target $script:lexCode -From $segment -To ($open + $Dollars)
            $script:lexPos = $open + $Dollars
            Read-LexCode -InHole $true
            $i = $script:lexPos
            $close = [Math]::Min($i + $Dollars, $n)
            Clear-LexRange -Target $script:lexCode -From $i -To $close
            $i = $close
            $segment = $i
            continue
        }
        if ($Dollars -eq 1 -and $c -eq '}' -and $i + 1 -lt $n -and $s[$i + 1] -eq '}') { $i += 2; continue }
        $i++
    }
    Clear-LexRange -Target $script:lexCode -From $segment -To $n
    $script:lexPos = $i
}

function Read-LexString {
    # Tries to read a string at the position: the prefixes $ and @ (any number, any order), then the quotes. Returns $false (and moves nothing) when no string starts here.
    $s = $script:lexSource
    $n = $script:lexLength
    $p = $script:lexPos
    $dollars = 0
    $verbatim = $false
    while ($p -lt $n -and ($s[$p] -eq '$' -or $s[$p] -eq '@')) {
        if ($s[$p] -eq '$') { $dollars++ } else { $verbatim = $true }
        $p++
    }
    if ($p -ge $n -or $s[$p] -ne '"') { return $false }
    $quotes = 0
    while ($p + $quotes -lt $n -and $s[$p + $quotes] -eq '"') { $quotes++ }
    $rawQuotes = 0
    if (-not $verbatim -and $quotes -ge 3) { $rawQuotes = $quotes; $p += $quotes }
    elseif (-not $verbatim -and $quotes -eq 2) { $script:lexPos = $p + 2; return $true }
    else { $p++ }
    $script:lexPos = $p
    Read-LexStringBody -Dollars $dollars -Verbatim $verbatim -RawQuotes $rawQuotes
    return $true
}

function Read-LexCode {
    # Scans code from the position: blanks the comments in both views, and calls the readers of the char literals and of the strings. In an interpolation hole it stops at the closing brace
    # and leaves the position on it.
    param([bool]$InHole)
    $s = $script:lexSource
    $n = $script:lexLength
    $stops = if ($InHole) { $lexHoleStops } else { $lexCodeStops }
    $depth = 0
    $i = $script:lexPos
    while ($i -lt $n) {
        $j = $s.IndexOfAny($stops, $i)
        if ($j -lt 0) { $i = $n; break }
        $i = $j
        $c = $s[$i]
        $next = if ($i + 1 -lt $n) { $s[$i + 1] } else { [char]0 }
        if ($c -eq '/' -and $next -eq '/') {
            $end = $s.IndexOf([char]10, $i)
            if ($end -lt 0) { $end = $n }
            Clear-LexRange -Target $script:lexCode -From $i -To $end
            Clear-LexRange -Target $script:lexFull -From $i -To $end
            $i = $end
            continue
        }
        if ($c -eq '/' -and $next -eq '*') {
            $close = $s.IndexOf('*/', $i + 2, [System.StringComparison]::Ordinal)
            $end = if ($close -lt 0) { $n } else { $close + 2 }
            Clear-LexRange -Target $script:lexCode -From $i -To $end
            Clear-LexRange -Target $script:lexFull -From $i -To $end
            $i = $end
            continue
        }
        if ($c -eq "'") {
            $script:lexPos = $i
            Read-LexChar
            $i = $script:lexPos
            continue
        }
        if ($c -eq '"' -or $c -eq '$' -or $c -eq '@') {
            $script:lexPos = $i
            if (Read-LexString) { $i = $script:lexPos; continue }
        }
        if ($c -eq '{') { $depth++ }
        elseif ($c -eq '}') {
            if ($depth -eq 0 -and $InHole) { $script:lexPos = $i; return }
            $depth = [Math]::Max($depth - 1, 0)
        }
        $i++
    }
    $script:lexPos = $i
}

function ConvertTo-CSharpViews {
    # Two views of a C# source of the same length (the new lines stay, so the offsets agree). Code: the comments and the text of the literals replaced by spaces. Full: only the comments replaced.
    # A pure function of the text.
    param([string]$Source)
    $script:lexSource = $Source
    $script:lexLength = $Source.Length
    $script:lexPos = 0
    $script:lexCode = $Source.ToCharArray()
    $script:lexFull = $Source.ToCharArray()
    Read-LexCode -InHole $false
    return [pscustomobject]@{ Code = (New-Object System.String -ArgumentList (, $script:lexCode)); Full = (New-Object System.String -ArgumentList (, $script:lexFull)) }
}

function Find-CSharpBlockEnd {
    # The index of the brace that closes the block opened at `Open` in a view of Code (the last character when the block has no end).
    param([string]$Code, [int]$Open)
    $depth = 0
    $i = $Open
    while ($i -lt $Code.Length) {
        $j = $Code.IndexOfAny($bracesStops, $i)
        if ($j -lt 0) { break }
        if ($Code[$j] -eq '{') { $depth++ }
        else {
            $depth--
            if ($depth -eq 0) { return $j }
        }
        $i = $j + 1
    }
    return $Code.Length - 1
}

function Get-DesktopClassNames {
    # The full names of the types of the top level of one C# source that have [Trait("Category", "Desktop")] in their header, in the order of the file, without a repeat. A pure function of the text.
    # A type of the top level is a class, struct, interface, enum or record that is not in the body of another type. Its header is the text of the Full view from the last ; { or } of the Code view
    # before it. The namespace is the file-scoped one and the blocks `namespace X { }` around the type; without one, the name is the name of the type. The class needs no test attribute.
    param([string]$Source)
    $names = New-Object System.Collections.Generic.List[string]
    $seen = New-Object 'System.Collections.Generic.HashSet[string]' ([System.StringComparer]::Ordinal)
    $views = ConvertTo-CSharpViews -Source $Source
    $code = $views.Code
    $full = $views.Full
    $options = [System.Text.RegularExpressions.RegexOptions]::CultureInvariant
    $types = New-Object System.Collections.Generic.List[object]
    foreach ($match in [regex]::Matches($code, $typeDeclarationPattern, $options)) {
        $name = $match.Groups['name'].Value
        if ($name -ceq 'where' -or $name -ceq 'new') { continue }
        # The body starts at the first { outside the parentheses of a primary constructor; a ; before it means no body (`record Pair(int A);`).
        $bodyStart = -1
        $parentheses = 0
        $i = $match.Index + $match.Length
        while ($i -lt $code.Length) {
            $j = $code.IndexOfAny($typeBodyStops, $i)
            if ($j -lt 0) { break }
            $c = $code[$j]
            if ($c -eq '(') { $parentheses++ }
            elseif ($c -eq ')') { $parentheses-- }
            elseif ($parentheses -eq 0 -and $c -eq ';') { break }
            elseif ($parentheses -eq 0 -and $c -eq '{') { $bodyStart = $j; break }
            $i = $j + 1
        }
        $bodyEnd = -1
        if ($bodyStart -ge 0) { $bodyEnd = Find-CSharpBlockEnd -Code $code -Open $bodyStart }
        $types.Add([pscustomobject]@{ Name = $name; Start = $match.Index; BodyStart = $bodyStart; BodyEnd = $bodyEnd })
    }
    $fileScoped = $null
    $blocks = New-Object System.Collections.Generic.List[object]
    foreach ($match in [regex]::Matches($code, $namespacePattern, $options)) {
        if ($match.Groups[2].Value -ceq ';') {
            if ($null -eq $fileScoped) { $fileScoped = $match.Groups[1].Value }
        }
        else {
            $open = $match.Groups[2].Index
            $blocks.Add([pscustomobject]@{ Name = $match.Groups[1].Value; Start = $open; End = (Find-CSharpBlockEnd -Code $code -Open $open) })
        }
    }
    foreach ($type in $types) {
        $nested = $false
        foreach ($other in $types) {
            if ([object]::ReferenceEquals($other, $type)) { continue }
            if ($other.BodyStart -ge 0 -and $other.BodyStart -lt $type.Start -and $type.Start -lt $other.BodyEnd) { $nested = $true; break }
        }
        if ($nested) { continue }
        $boundary = if ($type.Start -eq 0) { -1 } else { $code.LastIndexOfAny($headerStops, $type.Start - 1) }
        $header = $full.Substring($boundary + 1, $type.Start - $boundary - 1)
        if (-not [regex]::IsMatch($header, $desktopTraitPattern, $options)) { continue }
        $parts = New-Object System.Collections.Generic.List[string]
        if ($null -ne $fileScoped) { $parts.Add($fileScoped) }
        foreach ($block in $blocks) { if ($block.Start -lt $type.Start -and $type.Start -lt $block.End) { $parts.Add($block.Name) } }
        $name = $type.Name
        if ($name.StartsWith('@', [System.StringComparison]::Ordinal)) { $name = $name.Substring(1) }
        $parts.Add($name)
        $fullName = $parts -join '.'
        if ($seen.Add($fullName)) { $names.Add($fullName) }
    }
    return $names.ToArray()
}

function Get-DesktopClasses {
    # The classes with the Desktop trait in the *.cs files below `Dir`: Classes (a dictionary, ordinal, full name -> the relative path of the first file that has it, with `/`) and Problems (the lines
    # `FAIL tests: ...` of the files that are not readable). A path with a segment bin or obj (any case) is not read. A file without the text "Desktop" (with the quotes) has no trait, so it is
    # not lexed. The files are in the ordinal order of the relative path. The result is kept by the full path of the folder (any case), so the cases of the self-test read the tests once.
    param([string]$Dir)
    $root = [System.IO.Path]::GetFullPath($Dir).TrimEnd('\', '/')
    if ($desktopClassCache.ContainsKey($root)) { return $desktopClassCache[$root] }
    $classes = New-Object 'System.Collections.Generic.Dictionary[string,string]' ([System.StringComparer]::Ordinal)
    $problems = New-Object System.Collections.Generic.List[string]
    $paths = @()
    try { $paths = @([System.IO.Directory]::GetFiles($root, '*.cs', [System.IO.SearchOption]::AllDirectories)) }
    catch { $problems.Add(('FAIL tests: {0} is not readable: {1}' -f $root, ($_.Exception.Message -replace '\s+', ' '))) }
    $entries = New-Object System.Collections.Generic.List[object]
    foreach ($path in $paths) {
        # The filter of the file system may find more than *.cs (a long extension); the name must end with .cs.
        if (-not $path.EndsWith('.cs', [System.StringComparison]::OrdinalIgnoreCase)) { continue }
        $relative = $path.Substring($root.Length).TrimStart('\', '/').Replace('\', '/')
        $segments = $relative.Split('/')
        $skip = $false
        for ($k = 0; $k -lt $segments.Length - 1; $k++) {
            if ($segments[$k] -ieq 'bin' -or $segments[$k] -ieq 'obj') { $skip = $true }
        }
        if (-not $skip) { $entries.Add([pscustomobject]@{ Relative = $relative; Path = $path }) }
    }
    $ordered = $entries.ToArray()
    if ($ordered.Length -gt 1) {
        $keys = [string[]]@($ordered | ForEach-Object { $_.Relative })
        [System.Array]::Sort($keys, $ordered, [System.StringComparer]::Ordinal)
    }
    foreach ($entry in $ordered) {
        $text = $null
        try { $text = [System.IO.File]::ReadAllText($entry.Path) }
        catch { $problems.Add(('FAIL tests: {0} is not readable: {1}' -f $entry.Relative, ($_.Exception.Message -replace '\s+', ' '))); continue }
        if (-not $text.Contains('"Desktop"')) { continue }
        foreach ($name in @(Get-DesktopClassNames -Source $text)) {
            if (-not $classes.ContainsKey($name)) { $classes[$name] = $entry.Relative }
        }
    }
    $result = [pscustomobject]@{ Classes = $classes; Problems = $problems.ToArray() }
    $desktopClassCache[$root] = $result
    return $result
}

function Get-CoverageMapReport {
    # The lines of the report and the number of problems for one map and one folder of checks. Writes nothing.
    # Ticket 3.5: -InventoryDir is the inventory folder of a gate run (dotnet.jsonl and cases.jsonl); without it every test name of a covered item has no inventory.
    # Ticket 3.20: -TestsDir is the folder of the test sources for the bijection of the items `desktop:<class>` (empty: the folder of the script parameter).
    param([string]$MapFile, [string]$ChecksDir, [string]$InventoryDir = '', [string]$TestsDir = '')
    if ($TestsDir -eq '') { $TestsDir = $script:TestsDir }
    $problems = New-Object System.Collections.Generic.List[string]
    $mapLine = $null
    $map = $null
    # DW-425: the map is ASCII with no BOM (a BOM breaks JSON.parse in Node and a byte above 0x7F is read as ANSI by Windows PowerShell 5.1); the rest of the map is checked as before.
    $mapBytes = $null
    try { $mapBytes = [System.IO.File]::ReadAllBytes($MapFile) } catch { $mapBytes = $null }
    if ($null -ne $mapBytes) {
        $skip = 0
        if ($mapBytes.Length -ge 3 -and $mapBytes[0] -eq 0xEF -and $mapBytes[1] -eq 0xBB -and $mapBytes[2] -eq 0xBF) { $problems.Add('FAIL map: the file has a BOM'); $skip = 3 }
        for ($offset = $skip; $offset -lt $mapBytes.Length; $offset++) {
            if ($mapBytes[$offset] -gt 0x7F) { $problems.Add(('FAIL map: the file is not ASCII (byte {0} at offset {1}, the first one)' -f $mapBytes[$offset], $offset)); break }
        }
    }
    $inventory = Get-Inventory -Dir $InventoryDir
    foreach ($problem in $inventory.Problems) { $problems.Add($problem) }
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
        # Ticket 3.5 (AD-22): each name of a covered item that has the form <runner>:<id> (a bad name has its own line above) must be in the inventory as executed and passed.
        if ($item.PSObject.Properties['status'] -and $item.status -is [string] -and $item.status -ceq 'covered' -and $item.PSObject.Properties['tests'] -and $item.tests -is [System.Array]) {
            foreach ($test in $item.tests) {
                if ($test -isnot [string] -or $test -cnotmatch $testNamePattern) { continue }
                $inventoryProblem = Get-InventoryNameProblem -Inventory $inventory -Name $test
                if ($inventoryProblem -ne '') { $problems.Add(('FAIL {0}: {1}' -f $where, $inventoryProblem)) }
            }
        }
        # The run of an item <check>#<step> and of an item desktop:<check>#<case> (ticket 3.21) starts with tools/<check>.ps1.
        $runCheck = $null
        $switchStep = ''
        $oskCall = ''
        if ($idOk -and $id -cmatch $checkItemPattern) {
            $runCheck = $Matches[1]
            # Backlog-41: the step of the item for the rule of the switches, read before the next -cmatch too.
            $switchStep = $Matches[2]
            # Ticket 6.5: keep the call of the scenario before the next -cmatch (it overwrites $Matches).
            if ($runCheck -ceq $oskCheckName) { $oskCall = Get-OskScenarioCall -Step $Matches[2] }
        }
        elseif ($idOk -and $id -cmatch $desktopCasePattern) { $runCheck = $Matches[1] }
        # Backlog-41: an item with needsPerson true is outside the rule of the switches (the run script gives it needs-person, not not-selected).
        $switchGuard = $switchStep -ne '' -and -not ($item.PSObject.Properties['needsPerson'] -and $item.needsPerson -is [bool] -and $item.needsPerson)
        if ($null -ne $runCheck -and $item.PSObject.Properties['run'] -and $item.run -is [string] -and $item.run -ne '') {
            $expected = 'tools/' + $runCheck + '.ps1'
            if (-not ($item.run -ceq $expected -or $item.run.StartsWith($expected + ' ', [System.StringComparison]::Ordinal))) { $problems.Add(('FAIL {0}: run must start with {1}' -f $id, $expected)) }
            # Ticket 6.5: one cause, one line: the scenario rule only for a call that has passed the rule of the prefix.
            elseif ($oskCall -ne '' -and $item.run -cne $oskCall) { $problems.Add(('FAIL {0}: run must select the scenario of the step: {1}' -f $id, $oskCall)) }
            # Backlog-41: the same one-cause rule for the switches of the step (the call has passed the rule of the prefix).
            elseif ($switchGuard) {
                $switchProblem = Get-SwitchRunProblem -Check $runCheck -Step $switchStep -Call $item.run
                if ($switchProblem -ne '') { $problems.Add(('FAIL {0}: run does not select the step: {1}' -f $id, $switchProblem)) }
            }
        }
        elseif ($null -ne $runCheck -and $item.PSObject.Properties['run'] -and $item.run -is [System.Array]) {
            # Ticket 6.4: the same rule for each element that is a string that is not empty (the other elements have their line from Get-ItemProblems). The number counts from 1.
            $expected = 'tools/' + $runCheck + '.ps1'
            $callPosition = 0
            foreach ($call in $item.run) {
                $callPosition++
                if (-not (Test-IsText $call)) { continue }
                if (-not ($call -ceq $expected -or $call.StartsWith($expected + ' ', [System.StringComparison]::Ordinal))) { $problems.Add(('FAIL {0}: run element {1} must start with {2}' -f $id, $callPosition, $expected)) }
                # Ticket 6.5: the same scenario rule for each element that has passed the rule of the prefix.
                elseif ($oskCall -ne '' -and $call -cne $oskCall) { $problems.Add(('FAIL {0}: run element {1} must select the scenario of the step: {2}' -f $id, $callPosition, $oskCall)) }
                # Backlog-41: the same rule of the switches for each element that has passed the rule of the prefix.
                elseif ($switchGuard) {
                    $switchProblem = Get-SwitchRunProblem -Check $runCheck -Step $switchStep -Call $call
                    if ($switchProblem -ne '') { $problems.Add(('FAIL {0}: run element {1} does not select the step: {2}' -f $id, $callPosition, $switchProblem)) }
                }
            }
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
    # Ticket 3.21: the same for the cases of $desktopCases (a check with a bad declaration is in $skippedCases and has no bijection of cases).
    $declaredCases = New-Object 'System.Collections.Generic.Dictionary[string,string[]]' ([System.StringComparer]::Ordinal)
    $skippedCases = New-Object 'System.Collections.Generic.HashSet[string]' ([System.StringComparer]::Ordinal)
    $files = @()
    # Ticket 3.22 (AD-22): the pure checks are the rows of $pureCheckTable in the gate script of the folder of the checks. A problem there switches off the rules of the live and the pure checks for this run.
    $pureChecks = $null
    $pureRows = @()
    if (Test-Path -LiteralPath $ChecksDir -PathType Container) {
        $gate = Read-PureChecks -ChecksDir $ChecksDir
        foreach ($problem in $gate.Problems) { $problems.Add($problem) }
        if ($null -ne $gate.Checks) {
            $pureRows = @($gate.Checks)
            $pureChecks = New-Object 'System.Collections.Generic.HashSet[string]' ([System.StringComparer]::Ordinal)
            foreach ($row in $pureRows) { [void]$pureChecks.Add($row) }
        }
    }
    $stepCallChecks = New-Object 'System.Collections.Generic.Dictionary[string,object]' ([System.StringComparer]::Ordinal)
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
        $result = Get-CheckDeclarations -Path $file.FullName
        foreach ($problem in $result.Problems) { $problems.Add(('FAIL {0}: {1}' -f $check, $problem)) }
        if ($result.Skip) { [void]$skipped.Add($check) }
        elseif ($result.Declared) { $declared[$check] = $result.Steps }
        else { [void]$withoutSteps.Add($check) }
        foreach ($problem in $result.Cases.Problems) { $problems.Add(('FAIL {0}: {1}' -f $check, $problem)) }
        if ($result.Cases.Skip) { [void]$skippedCases.Add($check) }
        elseif ($result.Cases.Declared) { $declaredCases[$check] = $result.Cases.Items }
        # Ticket 3.22 (AD-22, the guard L0): a check is pure when it is a row of $pureCheckTable, live when it is not; without the table (a problem above) the check is neither.
        # The order of the lines of one check: the old exclusion variable, Set-Variable, the second assignments, a live check without $Steps or a pure check with it, -SelfTest. A file with a syntax error has only its line above.
        $isPure = $null -ne $pureChecks -and $pureChecks.Contains($check)
        $isLive = $null -ne $pureChecks -and -not $isPure
        if ($result.Parsed) {
            foreach ($line in $result.ExcludedLines) { $problems.Add(('FAIL {0}: line {1} uses the variable ${2}; the map is the only owner of an exclusion (the field excluded, AD-22)' -f $check, $line, $excludedName)) }
            if ($isLive) {
                foreach ($call in $result.SetVariables) { $problems.Add(('FAIL {0}: line {1} sets the variable Steps with {2}; a live check declares its steps only in the literal $Steps' -f $check, $call.Line, $call.Command)) }
                foreach ($line in $result.Reassigned) { $problems.Add(('FAIL {0}: line {1} assigns $Steps again (in a function, a script block or a statement block); a live check assigns $Steps only in its declaration' -f $check, $line)) }
                if ($result.Assigned -eq 0) { $problems.Add(('FAIL {0}: a live check must assign $Steps at the top level (the pure checks are the rows of $pureCheckTable in tools/run-gates.ps1)' -f $check)) }
                if ($result.Declared) { $stepCallChecks[$check] = $result }
                if ($result.HasSelfTestParam) {
                    $hasCase = $result.HasStepLineCall
                    # A check that delegates its self-test names the scripts in a constant list `-Scripts @('<file>.ps1', ...)`; the case that counts the STEP lines may be in one of them.
                    foreach ($name in $result.ScriptsListed) {
                        if ($hasCase) { break }
                        if ($name -cnotmatch '^check-[a-z0-9-]+\.ps1\z') { continue }
                        $helper = Join-Path $ChecksDir $name
                        if (Test-Path -LiteralPath $helper -PathType Leaf) { $hasCase = (Get-CheckDeclarations -Path $helper).HasStepLineCall }
                    }
                    if (-not $hasCase) { $problems.Add(('FAIL {0}: the check has -SelfTest but no case counts its STEP lines (no call of Get-StepLineProblems with -Lines and -Steps in the check or in a script of its -Scripts list)' -f $check)) }
                }
            }
            elseif ($isPure -and $result.Assigned -gt 0) {
                $problems.Add(('FAIL {0}: a pure check (a row of $pureCheckTable) must not assign $Steps at the top level' -f $check))
                [void]$skipped.Add($check)
                [void]$declared.Remove($check)
            }
        }
    }
    # A row of the table of the pure checks needs its file (a wrong name in the table would make the check a live one).
    foreach ($row in $pureRows) {
        if (-not (Test-Path -LiteralPath (Join-Path $ChecksDir ($row + '.ps1')) -PathType Leaf)) { $problems.Add(('FAIL {0}: the pure check is a row of $pureCheckTable but tools/{0}.ps1 does not exist' -f $row)) }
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
    # Ticket 3.22 (AD-22): each step of the declaration of a live check has a call of Write-StepResult with its id as a constant string; the checks in the order of their names, the steps in the order of the declaration.
    foreach ($check in @($stepCallChecks.Keys | Sort-Object)) {
        $analysis = $stepCallChecks[$check]
        foreach ($step in $analysis.Steps) {
            if (-not $analysis.StepCalls.Contains($step)) { $problems.Add(('FAIL {0}#{1}: the step has no call Write-StepResult -Id ''{1}'' in tools/{0}.ps1' -f $check, $step)) }
        }
    }
    # Ticket 3.20 (AD-22, R1): the bijection of the items `desktop:<full class name>` and the classes with the Desktop trait in the tests folder. The ids `desktop:check-<check>#<case>` have their own bijection below (ticket 3.21).
    if ($itemsOk) {
        if (-not (Test-Path -LiteralPath $TestsDir -PathType Container)) { $problems.Add(('FAIL map: the folder of the tests {0} does not exist' -f $TestsDir)) }
        else {
            $desktop = Get-DesktopClasses -Dir $TestsDir
            foreach ($problem in $desktop.Problems) { $problems.Add($problem) }
            $classNames = [string[]]@($desktop.Classes.Keys)
            [System.Array]::Sort($classNames, [System.StringComparer]::Ordinal)
            foreach ($className in $classNames) {
                if (-not $ids.Contains('desktop:' + $className)) { $problems.Add(('FAIL desktop:{0}: the class has the Desktop trait ({1}) but no item in the map' -f $className, $desktop.Classes[$className])) }
            }
            foreach ($id in $ids) {
                if (-not $id.StartsWith('desktop:', [System.StringComparison]::Ordinal) -or $id -cmatch $desktopCaseIdPattern) { continue }
                if (-not $desktop.Classes.ContainsKey($id.Substring(8))) { $problems.Add(('FAIL {0}: the item has no class with the Desktop trait in the tests' -f $id)) }
            }
        }
    }
    # Ticket 3.21 (AD-22, DW-419): the bijection of the cases of $desktopCases of each check and the items `desktop:<check>#<case>`: the cases of the checks in the order of the names of the checks and of the list, then the items.
    if ($itemsOk) {
        foreach ($check in @($declaredCases.Keys | Sort-Object { $_ } -CaseSensitive)) {
            foreach ($case in $declaredCases[$check]) {
                $caseId = 'desktop:{0}#{1}' -f $check, $case
                if (-not $ids.Contains($caseId)) { $problems.Add(('FAIL {0}: the case is in $desktopCases of {1} but has no item in the map' -f $caseId, $check)) }
            }
        }
        foreach ($id in $ids) {
            if ($id -cnotmatch $desktopCasePattern) { continue }
            $check = $Matches[1]
            $case = $Matches[2]
            if ($skippedCases.Contains($check)) { continue }
            if (-not ($declaredCases.ContainsKey($check) -and $declaredCases[$check] -ccontains $case)) { $problems.Add(('FAIL {0}: the item has no case in a $desktopCases declaration' -f $id)) }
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
    param([string]$MapFile, [string]$ChecksDir, [string]$InventoryDir = '', [string]$TestsDir = '')
    $report = Get-CoverageMapReport -MapFile $MapFile -ChecksDir $ChecksDir -InventoryDir $InventoryDir -TestsDir $TestsDir
    foreach ($line in $report.Lines) { Write-Host $line }
    return $(if ($report.Problems -eq 0) { 0 } else { 1 })
}

function ConvertTo-MapFile {
    # Writes a map object as JSON (ASCII, no BOM) and returns the path.
    param($Map, [string]$Path)
    [System.IO.File]::WriteAllText($Path, ($Map | ConvertTo-Json -Depth 6), (New-Object System.Text.UTF8Encoding($false)))
    return $Path
}

function New-InventoryFromMap {
    # Self-test helper (ticket 3.5): the inventory of a run in which every test name of every covered item of a map text passed: a record of the file of its runner for each name of dotnet,
    # vitest, vitest-edge and node, and for each selftest and check name one record of cases.jsonl in each of the editions 5.1 and 7. Ticket 3.6: Dotnet, Vitest, VitestEdge, Node and Cases are
    # lists of [ordered] records in the order of the map (the gate writes the five files, so the case does too, also when a list is empty); a map text that is not readable, or has no items,
    # gives empty lists.
    param([string]$MapText)
    $byRunner = @{ 'dotnet' = (New-Object System.Collections.Generic.List[object]); 'vitest' = (New-Object System.Collections.Generic.List[object]); 'vitest-edge' = (New-Object System.Collections.Generic.List[object]); 'node' = (New-Object System.Collections.Generic.List[object]) }
    $cases = New-Object System.Collections.Generic.List[object]
    $map = $null
    try { $map = $MapText | ConvertFrom-Json } catch { $map = $null }
    if ($null -ne $map -and $map.PSObject.Properties['items'] -and $map.items -is [System.Array]) {
        foreach ($item in $map.items) {
            if ($item -isnot [System.Management.Automation.PSCustomObject] -or -not $item.PSObject.Properties['tests'] -or $item.tests -isnot [System.Array]) { continue }
            foreach ($test in $item.tests) {
                if ($test -isnot [string] -or $test -cnotmatch $testNamePattern) { continue }
                $runner = $test.Substring(0, $test.IndexOf(':'))
                $id = $test.Substring($test.IndexOf(':') + 1)
                if ($testRunners -ccontains $runner) { $byRunner[$runner].Add([ordered]@{ runner = $runner; test = $id; result = 'PASS'; rows = 1 }) }
                elseif ((@('selftest', 'check') -ccontains $runner) -and $id.Contains('#')) {
                    foreach ($edition in $editions) { $cases.Add([ordered]@{ runner = $runner; check = $id.Substring(0, $id.IndexOf('#')); edition = $edition; case = $id.Substring($id.IndexOf('#') + 1); result = 'PASS' }) }
                }
            }
        }
    }
    return [pscustomobject]@{ Dotnet = $byRunner['dotnet']; Vitest = $byRunner['vitest']; VitestEdge = $byRunner['vitest-edge']; Node = $byRunner['node']; Cases = $cases }
}

function Invoke-SelfTest {
    # The cases of the I/O matrix. Each one runs Get-CoverageMapReport on a map and a folder of checks in a temporary folder.
    $realMap = Join-Path $PSScriptRoot 'coverage-map.json'
    $realTools = $PSScriptRoot
    # Ticket 3.20: the cases of the kinds copy and text read the tests folder of the repository (the cache of Get-DesktopClasses reads it once); a fixture case has a tests folder of its own.
    $realTests = Join-Path (Split-Path -Parent $PSScriptRoot) 'tests'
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
    # Ticket 3.22: a good declaration of $Steps has one call Write-StepResult -Id '<step>' for each step; $calls gives the lines of the calls for the ids that it gets.
    $calls = { param([string[]]$ids) (@($ids | ForEach-Object { 'Write-StepResult -Id ''' + $_ + ''' -Result PASS' }) -join "`r`n") }
    $fakeCalls = & $calls @('1', '2', '3', '4', '5', '6')
    $fake = '$Steps = ' + $fakeSteps + "`r`n" + $fakeCalls + "`r`n" + 'Write-Output ''fake check'''
    $noSteps = 'param()' + "`r`n" + 'Write-Output ''a check without steps'''
    $oneStep = '$Steps = @(''1'')' + "`r`n" + (& $calls @('1'))
    $excl = $excludedName
    $pureTable = '$pureCheckTable = @('
    # Ticket 3.5: the text of the map of the repository (for the cases of the encoding) and one record of dotnet.jsonl.
    $realMapText = [System.IO.File]::ReadAllText($realMap)
    $dotnetA = '{"runner":"dotnet","test":"A.B.C","result":"PASS","rows":1}' + "`n"
    # Ticket 3.6: one name and one record of each of the runners vitest, vitest-edge and node, and a map of one covered item with the names that the case gives (a text that is put in the JSON as it is).
    $vitestName = 'vitest:shell/src/a.test.ts#a > b'
    $edgeName = 'vitest-edge:shell/src/a.test.ts#a > b'
    $nodeName = 'node:tools/a.test.mjs#a'
    $vitestA = '{"runner":"vitest","test":"shell/src/a.test.ts#a > b","result":"PASS","rows":1}' + "`n"
    $edgeA = $vitestA.Replace('"runner":"vitest"', '"runner":"vitest-edge"')
    $nodeA = '{"runner":"node","test":"tools/a.test.mjs#a","result":"PASS","rows":1}' + "`n"
    $oneNameMap = { param($names) '{"schemaVersion":1,"items":[{"id":"check-fake#1","status":"covered","tests":["' + $names + '"]}]}' }
    # Ticket 3.20: C# sources for the cases of the reader of the Desktop classes (kind reader: the source is in memory, the new line is "\n" except in reader-crlf) and for the tests folders of
    # the fixture cases (key Sources: the path below the tests folder, with `/`, and the text). Each item of a map for a Desktop class is live-only, as the items of the repository.
    $joinLines = { param([string[]]$text) $text -join "`n" }
    $trait = '[Trait("Category", "Desktop")]'
    $srcFileScoped = & $joinLines @('namespace A.B;', '', '[Collection("X")]', $trait, 'public class FooTests { [Fact] public void T() { } }')
    $srcBlocks = & $joinLines @(('namespace A { namespace B { ' + $trait + ' public class X { } } }'), ('namespace C { ' + $trait + ' class Y { } }'))
    $srcNoNamespace = & $joinLines @($trait, 'public class FooTests { }')
    $srcForms = & $joinLines @('namespace N;', '[Collection("X"), Trait("Category", "Desktop")]', 'public class P { }', '[Xunit.Trait("Category", "Desktop")]', 'public class Q { }', '[TraitAttribute( "Category" , "Desktop" )]', 'public class R { }')
    $srcComments = & $joinLines @(('// ' + $trait), ('/* ' + $trait + ' */'), ('/// ' + $trait), 'public class C { }')
    $srcOtherCategory = & $joinLines @('[Trait("Category", "Area")]', 'public class P', '{', '    [Fact, Trait("Category", "Desktop")]', '    public void M() { }', '}')
    $srcLiterals = & $joinLines @(
        'public class Literals', '{', '    char a = ''{'';', '    string b = "a}b";', '    string c = @"a}b";', '    string d = """{ // """;', '    string e = $"{(x > 0 ? "a}" : "b{")}";',
        '    string f = $$"""{ {{x}} }""";', '    string g = "[Trait(\"Category\", \"Desktop\")] public class Z { }";', '    string h = """[Trait("Category", "Desktop")] public class Z { }""";', '}',
        $trait, 'public class W { }')
    $srcNested = & $joinLines @('public class Outer1', '{', ('    ' + $trait), '    public class Inner1 { }', '}', $trait, 'public class O', '{', '    public class Inner2 { }', '}')
    $srcTwoClasses = & $joinLines @('public class A { }', $trait, 'public class B { }')
    $srcNewClass = & $joinLines @('namespace Fake;', $trait, 'public class NewTests { }')
    $srcPartial = & $joinLines @('namespace Fake;', $trait, 'public partial class PartTests { }')
    $srcBinClass = & $joinLines @('namespace Fake;', $trait, 'public class InBinTests { }')
    $srcObjClass = & $joinLines @('namespace Fake;', $trait, 'public class InObjTests { }')
    $desktopRun = 'dotnet test MediaStation.slnx --filter \"Category=Desktop\"'
    $desktopItem = { param($name) ',{"id":"desktop:' + $name + '","status":"live-only","reason":"opens a window","run":"' + $desktopRun + '"}' }
    # Ticket 3.21: a fixture check with the lists $desktopCases and $deferredEdgeCases (the lines that the case gives, after $fake with its $Steps), and the map of the fixture with the items desktop:check-fake#<case>.
    $withLists = { param([string[]]$lines) $fake + "`r`n" + ($lines -join "`r`n") }
    $caseMap = { param([string[]]$names) '{"schemaVersion":1,"items":[' + $fixtureItems + (@($names | ForEach-Object { ',{"id":"desktop:check-fake#' + $_ + '","status":"live-only","reason":"opens a window","run":"tools/check-fake.ps1"}' }) -join '') + ']}' }
    $copyCase = { param($m, $id) @($m.items | Where-Object { $_.id -ceq $id })[0] }
    # Kind 'copy': the map of the repository with a change, the real folder of the checks. Kind 'fixture': a map text and fake check files.
    $cases = @(
        @{ Name = 'repo-copy'; Kind = 'copy'; Change = { param($m) }; Code = 0; Has = @('MAP covered=', 'MAPTEST PASS'); NoFail = $true }
        @{ Name = 'step-item-removed'; Text = 'the step has no item in the map'; Kind = 'copy'; Change = { param($m) $m.items = @($m.items | Where-Object { $_.id -cne 'check-release-package#3' }) }; Code = 1; Fail = @('check-release-package#3') }
        @{ Name = 'item-without-step'; Text = 'the item has no step in a $Steps declaration'; Kind = 'copy'; Change = { param($m) $m.items = @($m.items) + @([pscustomobject]@{ id = 'check-release-package#7'; status = 'covered'; tests = @('dotnet:A.B.C') }) }; Code = 1; Fail = @('check-release-package#7') }
        @{ Name = 'gap-without-owner'; Text = 'a gap item needs an owner'; Kind = 'copy'; Change = { param($m) (& $itemOf $m 'check-release-package#1').status = 'gap' }; Code = 1; Fail = @('check-release-package#1') }
        @{ Name = 'live-only-without-reason'; Text = 'a live-only or gap item needs a reason'; Kind = 'copy'; Change = { param($m) [void](& $itemOf $m 'check-release-package#4').PSObject.Properties.Remove('reason') }; Code = 1; Fail = @('check-release-package#4') }
        @{ Name = 'excluded-without-dw'; Text = 'excluded must be DW-<n>'; Kind = 'copy'; Change = { param($m) (& $itemOf $m 'check-release-package#4') | Add-Member -NotePropertyName excluded -NotePropertyValue '418' }; Code = 1; Fail = @('check-release-package#4') }
        @{ Name = 'excluded-with-dw'; Kind = 'copy'; Change = { param($m) (& $itemOf $m 'check-release-package#4') | Add-Member -NotePropertyName excluded -NotePropertyValue 'DW-418' }; Code = 0; Has = @('MAPTEST PASS'); NoFail = $true }
        # Ticket 6.7 (AD-22, DW-453): `excluded` and `needsPerson` only on a live-only or gap item of a check step; a check that reads `excluded` itself takes it on a numbered step only.
        @{ Name = 'excluded-on-covered'; Text = 'excluded is allowed only for a live-only or gap item of a check step'; Kind = 'copy'; Change = { param($m) (& $itemOf $m 'check-release-package#2') | Add-Member -NotePropertyName excluded -NotePropertyValue 'DW-418' }; Code = 1; Fail = @('check-release-package#2') }
        @{ Name = 'excluded-on-desktop-class'; Text = 'excluded is allowed only for a live-only or gap item of a check step'; Kind = 'copy'; Change = { param($m) (& $itemOf $m 'desktop:MediaStation.App.Tests.OskKeyShapeTests') | Add-Member -NotePropertyName excluded -NotePropertyValue 'DW-418' }; Code = 1; Fail = @('desktop:MediaStation.App.Tests.OskKeyShapeTests') }
        @{ Name = 'excluded-on-desktop-case'; Text = 'excluded is allowed only for a live-only or gap item of a check step'; Kind = 'copy'; Change = { param($m) (& $itemOf $m 'desktop:check-checks-module#save-evidence-record') | Add-Member -NotePropertyName excluded -NotePropertyValue 'DW-418' }; Code = 1; Fail = @('desktop:check-checks-module#save-evidence-record') }
        @{ Name = 'excluded-on-gap'; Kind = 'copy'; Change = { param($m) $item = & $itemOf $m 'check-release-package#4'; $item.status = 'gap'; $item | Add-Member -NotePropertyName owner -NotePropertyValue 'epic-luki-mapy'; $item | Add-Member -NotePropertyName excluded -NotePropertyValue 'DW-418' }; Code = 0; Has = @('MAPTEST PASS'); NoFail = $true }
        @{ Name = 'needs-person-on-covered'; Text = 'needsPerson is allowed only for a live-only or gap item of a check step'; Kind = 'copy'; Change = { param($m) (& $itemOf $m 'check-release-package#2') | Add-Member -NotePropertyName needsPerson -NotePropertyValue $true }; Code = 1; Fail = @('check-release-package#2') }
        @{ Name = 'needs-person-on-desktop-class'; Text = 'needsPerson is allowed only for a live-only or gap item of a check step'; Kind = 'copy'; Change = { param($m) (& $itemOf $m 'desktop:MediaStation.App.Tests.OskKeyShapeTests') | Add-Member -NotePropertyName needsPerson -NotePropertyValue $true }; Code = 1; Fail = @('desktop:MediaStation.App.Tests.OskKeyShapeTests') }
        @{ Name = 'needs-person-on-gap'; Kind = 'copy'; Change = { param($m) $item = & $itemOf $m 'check-release-package#4'; $item.status = 'gap'; $item | Add-Member -NotePropertyName owner -NotePropertyValue 'epic-luki-mapy'; $item | Add-Member -NotePropertyName needsPerson -NotePropertyValue $true }; Code = 0; Has = @('MAPTEST PASS'); NoFail = $true }
        @{ Name = 'excluded-dpad-not-numbered'; Text = 'excluded of check-netflix-dpad must be on a numbered step (the check reads it at its start)'; Kind = 'copy'; Change = { param($m) (& $itemOf $m 'check-netflix-dpad#cleanup') | Add-Member -NotePropertyName excluded -NotePropertyValue 'DW-418' }; Code = 1; Fail = @('check-netflix-dpad#cleanup') }
        @{ Name = 'excluded-dpad-numbered'; Kind = 'copy'; Change = { param($m) (& $itemOf $m 'check-netflix-dpad#6') | Add-Member -NotePropertyName excluded -NotePropertyValue 'DW-418' }; Code = 0; Has = @('MAPTEST PASS'); NoFail = $true }
        @{ Name = 'excluded-other-check-not-numbered'; Kind = 'fixture'; Checks = @{ 'check-fake.ps1' = ('$Steps = @(''1'', ''setup'')' + "`r`n" + (& $calls @('1', 'setup'))) }; MapText = '{"schemaVersion":1,"items":[{"id":"check-fake#1","status":"covered","tests":["dotnet:A.B.C"]},{"id":"check-fake#setup","status":"live-only","reason":"needs the app","run":"tools/check-fake.ps1","excluded":"DW-418"}]}'; Code = 0; Has = @('MAPTEST PASS'); NoFail = $true }
        # Ticket 6.7 (AD-22, DW-439): one table of cases for the two readers of the $Steps declaration; the old reader of check-dpad-verdict does not see the rows that changed.
        @{ Name = 'steps-table'; Kind = 'inline'; Run = { Get-StepsTableDifferences -Table (Read-StepsTable) -Reader { param($a) Read-TopLevelList -Ast $a -VariableName 'Steps' -ItemWord 'step' -NotEmpty $true } } }
        @{ Name = 'steps-table-old-rule-is-red'; Kind = 'inline'; Run = {
                $seen = @{}
                foreach ($line in @(Get-StepsTableDifferences -Table (Read-StepsTable) -Reader { param($a) Get-OldEndBlockStepsDeclared -Ast $a })) { $seen[([regex]::Match($line, "^row '([^']+)'").Groups[1].Value)] = $true }
                foreach ($row in 'begin-block', 'process-block', 'script-scope', 'global-scope', 'local-scope', 'typed', 'upper-case') { if (-not $seen.ContainsKey($row)) { "the old reader (the end block, the exact text `$Steps) gives the same answer as the rule for the row '$row': the table does not see the rule that changed" } }
            } }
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
        # Ticket 3.22 (strict mode): a check that is not a row of $pureCheckTable needs `$Steps`; a pure check (key Pure) needs no item.
        @{ Name = 'live-check-without-steps'; Text = 'a live check must assign $Steps'; Kind = 'fixture'; Checks = @{ 'check-fake.ps1' = $fake; 'check-nosteps.ps1' = $noSteps }; MapText = $fixtureMap; Code = 1; Fail = @('check-nosteps') }
        @{ Name = 'item-of-check-without-steps'; Text = 'the item has no step in a $Steps declaration'; Kind = 'fixture'; Pure = @('check-nosteps'); Checks = @{ 'check-fake.ps1' = $fake; 'check-nosteps.ps1' = $noSteps }; MapText = ('{"schemaVersion":1,"items":[' + $fixtureItems + ',{"id":"check-nosteps#1","status":"live-only","reason":"needs the app","run":"tools/check-nosteps.ps1"}]}'); Code = 1; Fail = @('check-nosteps#1') }
        @{ Name = 'item-of-missing-check'; Text = 'the item has no step in a $Steps declaration'; Kind = 'fixture'; Checks = @{ 'check-fake.ps1' = $fake }; MapText = ('{"schemaVersion":1,"items":[' + $fixtureItems + ',{"id":"check-absent#1","status":"live-only","reason":"needs the app","run":"tools/check-absent.ps1"}]}'); Code = 1; Fail = @('check-absent#1') }
        @{ Name = 'steps-not-literal'; Text = 'must be a literal'; Kind = 'fixture'; Checks = @{ 'check-fake.ps1' = ('$x = ''2''' + "`r`n" + '$Steps = @(''1'', $x)') }; MapText = $oneItemMap; Code = 1; Fail = @('check-fake') }
        @{ Name = 'steps-twice'; Text = 'times at the top level'; Kind = 'fixture'; Checks = @{ 'check-fake.ps1' = ('$Steps = @(''1'')' + "`r`n" + '$Steps = @(''1'', ''2'')') }; MapText = $oneItemMap; Code = 1; Fail = @('check-fake') }
        @{ Name = 'steps-duplicate'; Text = 'is in $Steps twice'; Kind = 'fixture'; Checks = @{ 'check-fake.ps1' = '$Steps = @(''1'', ''1'')' }; MapText = $oneItemMap; Code = 1; Fail = @('check-fake') }
        @{ Name = 'steps-bad-id'; Text = 'is not an id of the form'; Kind = 'fixture'; Checks = @{ 'check-fake.ps1' = '$Steps = @(''1 a'')' }; MapText = $oneItemMap; Code = 1; Fail = @('check-fake') }
        @{ Name = 'check-parse-error'; Text = 'syntax error'; Kind = 'fixture'; Checks = @{ 'check-fake.ps1' = '$Steps = @(''1''' }; MapText = $oneItemMap; Code = 1; Fail = @('check-fake') }
        # Ticket 3.20: an item desktop:<x> needs a class with the Desktop trait in the tests (the schema-only case of 3.3 is gone).
        @{ Name = 'desktop-item-without-class'; Text = 'the item has no class with the Desktop trait'; Kind = 'copy'; Change = { param($m) $m.items = @($m.items) + @([pscustomobject]@{ id = 'desktop:Fake.Class'; status = 'live-only'; reason = 'opens a window'; run = 'dotnet test MediaStation.slnx --filter "Category=Desktop"' }) }; Code = 1; Fail = @('desktop:Fake.Class') }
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
        # Ticket 3.19: an item with `needsPerson` and no `status` fails (the field is only for an item that has a status).
        @{ Name = 'needs-person-without-status'; Text = 'the item has no status'; Kind = 'copy'; Change = { param($m) $item = & $itemOf $m 'check-release-package#4'; $item | Add-Member -NotePropertyName needsPerson -NotePropertyValue $true; [void]$item.PSObject.Properties.Remove('status') }; Code = 1; Fail = @('check-release-package#4') }
        @{ Name = 'run-blank'; Text = 'run must not be empty'; Kind = 'copy'; Change = { param($m) (& $itemOf $m 'check-release-package#4').run = '  ' }; Code = 1; Fail = @('check-release-package#4') }
        @{ Name = 'run-not-string'; Text = 'run must be a string'; Kind = 'copy'; Change = { param($m) (& $itemOf $m 'check-release-package#4').run = 5 }; Code = 1; Fail = @('check-release-package#4') }
        @{ Name = 'run-shared-prefix'; Text = 'run must start with tools/check-release-package.ps1'; Kind = 'copy'; Change = { param($m) (& $itemOf $m 'check-release-package#4').run = 'tools/check-release-package.ps1x' }; Code = 1; Fail = @('check-release-package#4') }
        @{ Name = 'run-with-parameters'; Kind = 'copy'; Change = { param($m) (& $itemOf $m 'check-release-package#4').run = 'tools/check-release-package.ps1 -Version 1.0.0' }; Code = 0; Has = @('MAPTEST PASS'); NoFail = $true }
        # Ticket 6.4 (AD-22): run as a list of calls.
        @{ Name = 'run-list-two-calls'; Kind = 'copy'; Change = { param($m) (& $itemOf $m 'check-release-package#4').run = @('tools/check-release-package.ps1', 'tools/check-release-package.ps1 -Version 1.0.0') }; Code = 0; Has = @('MAPTEST PASS'); NoFail = $true }
        @{ Name = 'run-list-one-call'; Kind = 'copy'; Change = { param($m) (& $itemOf $m 'check-release-package#4').run = @('tools/check-release-package.ps1 -Version 1.0.0') }; Code = 0; Has = @('MAPTEST PASS'); NoFail = $true }
        @{ Name = 'run-list-empty'; Text = 'run must not be an empty list'; Kind = 'copy'; Change = { param($m) (& $itemOf $m 'check-release-package#4').run = @() }; Code = 1; Fail = @('check-release-package#4') }
        @{ Name = 'run-list-duplicate'; Text = 'run has the call "tools/check-release-package.ps1" twice'; Kind = 'copy'; Change = { param($m) (& $itemOf $m 'check-release-package#4').run = @('tools/check-release-package.ps1', 'tools/check-release-package.ps1') }; Code = 1; Fail = @('check-release-package#4') }
        @{ Name = 'run-list-not-string'; Text = 'run element 2 must be a string that is not empty'; Kind = 'copy'; Change = { param($m) (& $itemOf $m 'check-release-package#4').run = @('tools/check-release-package.ps1', 5) }; Code = 1; Fail = @('check-release-package#4') }
        @{ Name = 'run-list-blank-element'; Text = 'run element 2 must be a string that is not empty'; Kind = 'copy'; Change = { param($m) (& $itemOf $m 'check-release-package#4').run = @('tools/check-release-package.ps1', '  ') }; Code = 1; Fail = @('check-release-package#4') }
        @{ Name = 'run-list-null-element'; Text = 'run element 2 must be a string that is not empty'; Kind = 'copy'; Change = { param($m) (& $itemOf $m 'check-release-package#4').run = @('tools/check-release-package.ps1', $null) }; Code = 1; Fail = @('check-release-package#4') }
        @{ Name = 'run-list-other-check'; Text = 'run element 2 must start with tools/check-release-package.ps1'; Kind = 'copy'; Change = { param($m) (& $itemOf $m 'check-release-package#4').run = @('tools/check-release-package.ps1', 'tools/check-log-append.ps1') }; Code = 1; Fail = @('check-release-package#4') }
        @{ Name = 'run-list-shared-prefix'; Text = 'run element 1 must start with tools/check-release-package.ps1'; Kind = 'copy'; Change = { param($m) (& $itemOf $m 'check-release-package#4').run = @('tools/check-release-package.ps1x') }; Code = 1; Fail = @('check-release-package#4') }
        @{ Name = 'run-list-desktop-case-other-check'; Text = 'run element 2 must start with tools/check-checks-module.ps1'; Kind = 'copy'; Change = { param($m) (& $copyCase $m 'desktop:check-checks-module#save-evidence-record').run = @('tools/check-checks-module.ps1', 'tools/check-other.ps1') }; Code = 1; Fail = @('desktop:check-checks-module#save-evidence-record') }
        @{ Name = 'run-list-desktop-class'; Kind = 'copy'; Change = { param($m) $class = @($m.items | Where-Object { $_.id -cmatch '^desktop:' -and $_.id -cnotmatch '^desktop:check-' })[0]; $class.run = @('dotnet test MediaStation.slnx --filter "Category=Desktop"', 'dotnet test MediaStation.slnx --filter "Category=Desktop" --no-build') }; Code = 0; Has = @('MAPTEST PASS'); NoFail = $true }
        @{ Name = 'run-object'; Text = 'run must be a string or a list of strings'; Kind = 'copy'; Change = { param($m) (& $itemOf $m 'check-release-package#4').run = [pscustomobject]@{ a = 1 } }; Code = 1; Fail = @('check-release-package#4') }
        # The numbers of the items count on: a list run (two elements) does not change the number of the next item.
        @{ Name = 'run-list-keeps-item-numbers'; Kind = 'copy'; Change = { param($m) $item = & $itemOf $m 'check-release-package#4'; $item.run = @('tools/check-release-package.ps1', 'tools/check-release-package.ps1 -Version 1.0.0'); $m.items = @($item) + @(5) + @($m.items | Where-Object { $_.id -cne 'check-release-package#4' }) }; Code = 1; Has = @('FAIL map: item 2 is not an object') }
        # Ticket 6.5 (AD-22, DW-449): the run of an item check-osk-netflix#<step> selects the scenario of its step (F... foreground, M... moonlight, any other web). The calls are written in full on purpose: they do not use the table.
        @{ Name = 'osk-run-web-on-foreground-step'; Text = 'run must select the scenario of the step: tools/check-osk-netflix.ps1 -Target foreground'; Kind = 'copy'; Change = { param($m) (& $itemOf $m 'check-osk-netflix#F1').run = 'tools/check-osk-netflix.ps1 -Target web' }; Code = 1; Fail = @('check-osk-netflix#F1'); Has = @('MAPTEST FAIL: 1 problems') }
        @{ Name = 'osk-run-without-target'; Text = 'run must select the scenario of the step: tools/check-osk-netflix.ps1 -Target web'; Kind = 'copy'; Change = { param($m) (& $itemOf $m 'check-osk-netflix#1').run = 'tools/check-osk-netflix.ps1' }; Code = 1; Fail = @('check-osk-netflix#1'); Has = @('MAPTEST FAIL: 1 problems') }
        @{ Name = 'osk-run-foreground-on-moonlight-step'; Text = 'run must select the scenario of the step: tools/check-osk-netflix.ps1 -Target foreground -ForegroundApp moonlight'; Kind = 'copy'; Change = { param($m) (& $itemOf $m 'check-osk-netflix#M1').run = 'tools/check-osk-netflix.ps1 -Target foreground' }; Code = 1; Fail = @('check-osk-netflix#M1'); Has = @('MAPTEST FAIL: 1 problems') }
        @{ Name = 'osk-run-moonlight-on-web-frame-step'; Text = 'run must select the scenario of the step: tools/check-osk-netflix.ps1 -Target web'; Kind = 'copy'; Change = { param($m) (& $itemOf $m 'check-osk-netflix#cleanup').run = 'tools/check-osk-netflix.ps1 -Target foreground -ForegroundApp moonlight' }; Code = 1; Fail = @('check-osk-netflix#cleanup'); Has = @('MAPTEST FAIL: 1 problems') }
        @{ Name = 'osk-run-extra-parameter'; Text = 'run must select the scenario of the step: tools/check-osk-netflix.ps1 -Target web'; Kind = 'copy'; Change = { param($m) (& $itemOf $m 'check-osk-netflix#1').run = 'tools/check-osk-netflix.ps1 -Target web -StrictKnownRed' }; Code = 1; Fail = @('check-osk-netflix#1'); Has = @('MAPTEST FAIL: 1 problems') }
        @{ Name = 'osk-run-list-own-call'; Kind = 'copy'; Change = { param($m) (& $itemOf $m 'check-osk-netflix#F1').run = @('tools/check-osk-netflix.ps1 -Target foreground') }; Code = 0; Has = @('MAPTEST PASS'); NoFail = $true }
        @{ Name = 'osk-run-list-two-scenarios'; Text = 'run element 2 must select the scenario of the step: tools/check-osk-netflix.ps1 -Target foreground'; Kind = 'copy'; Change = { param($m) (& $itemOf $m 'check-osk-netflix#F1').run = @('tools/check-osk-netflix.ps1 -Target foreground', 'tools/check-osk-netflix.ps1 -Target web') }; Code = 1; Fail = @('check-osk-netflix#F1'); Has = @('MAPTEST FAIL: 1 problems') }
        @{ Name = 'osk-run-list-other-check'; Text = 'run element 2 must start with tools/check-osk-netflix.ps1'; Kind = 'copy'; Change = { param($m) (& $itemOf $m 'check-osk-netflix#F1').run = @('tools/check-osk-netflix.ps1 -Target foreground', 'tools/check-log-append.ps1') }; Code = 1; Fail = @('check-osk-netflix#F1'); Has = @('MAPTEST FAIL: 1 problems') }
        @{ Name = 'osk-run-other-check'; Text = 'run must start with tools/check-osk-netflix.ps1'; Kind = 'copy'; Change = { param($m) (& $itemOf $m 'check-osk-netflix#F1').run = 'tools/check-log-append.ps1' }; Code = 1; Fail = @('check-osk-netflix#F1'); Has = @('MAPTEST FAIL: 1 problems') }
        # Backlog-41 (AD-22, DW-505): the run of an item <check>#<step> selects its step (the table $switchStepRules). The calls are written in full on purpose: they do not use the table.
        @{ Name = 'switch-dpad-15-without-episodeprompts'; Text = 'run does not select the step: the call has no -EpisodePrompts'; Kind = 'copy'; Change = { param($m) (& $itemOf $m 'check-netflix-dpad#15').run = 'tools/check-netflix-dpad.ps1' }; Code = 1; Fail = @('check-netflix-dpad#15'); Has = @('MAPTEST FAIL: 1 problems') }
        @{ Name = 'switch-dpad-15-with-episodeprompts-and-value'; Kind = 'copy'; Change = { param($m) (& $itemOf $m 'check-netflix-dpad#15').run = 'tools/check-netflix-dpad.ps1 -EpisodePrompts -IntroEpisodeId 1' }; Code = 0; Has = @('MAPTEST PASS'); NoFail = $true }
        @{ Name = 'switch-dpad-15-needs-person'; Kind = 'copy'; Change = { param($m) $item = & $itemOf $m 'check-netflix-dpad#15'; $item.run = 'tools/check-netflix-dpad.ps1'; $item | Add-Member -NotePropertyName needsPerson -NotePropertyValue $true }; Code = 0; Has = @('MAPTEST PASS'); NoFail = $true }
        @{ Name = 'switch-dpad-15-prefix-and-case'; Kind = 'copy'; Change = { param($m) (& $itemOf $m 'check-netflix-dpad#15').run = 'tools/check-netflix-dpad.ps1 -episodeprompts' }; Code = 0; Has = @('MAPTEST PASS'); NoFail = $true }
        @{ Name = 'switch-dpad-15-other-switch'; Text = 'run does not select the step: the call has no -EpisodePrompts'; Kind = 'copy'; Change = { param($m) (& $itemOf $m 'check-netflix-dpad#15').run = 'tools/check-netflix-dpad.ps1 -EpisodePrompt2' }; Code = 1; Fail = @('check-netflix-dpad#15'); Has = @('MAPTEST FAIL: 1 problems') }
        @{ Name = 'switch-list-second-call'; Text = 'run element 2 does not select the step: the call has no -EpisodePrompts'; Kind = 'copy'; Change = { param($m) (& $itemOf $m 'check-netflix-dpad#15').run = @('tools/check-netflix-dpad.ps1 -EpisodePrompts', 'tools/check-netflix-dpad.ps1') }; Code = 1; Fail = @('check-netflix-dpad#15'); Has = @('MAPTEST FAIL: 1 problems') }
        @{ Name = 'switch-list-both-calls-select'; Kind = 'copy'; Change = { param($m) (& $itemOf $m 'check-netflix-dpad#15').run = @('tools/check-netflix-dpad.ps1 -EpisodePrompts', 'tools/check-netflix-dpad.ps1 -EpisodePrompts -Manual') }; Code = 0; Has = @('MAPTEST PASS'); NoFail = $true }
        @{ Name = 'switch-list-forbids-element'; Text = 'run element 2 does not select the step: the call has -SkipShellTopPass'; Kind = 'copy'; Change = { param($m) (& $itemOf $m 'check-home-s10#s10-shell-top').run = @('tools/check-home-s10.ps1 -InjectHome', 'tools/check-home-s10.ps1 -InjectHome -SkipShellTopPass') }; Code = 1; Fail = @('check-home-s10#s10-shell-top'); Has = @('MAPTEST FAIL: 1 problems') }
        @{ Name = 'switch-list-lists-element'; Text = 'run element 2 does not select the step: -Phases of the call does not name tracer'; Kind = 'copy'; Change = { param($m) (& $itemOf $m 'check-browserhost-e2e#tracer').run = @('tools/check-browserhost-e2e.ps1', 'tools/check-browserhost-e2e.ps1 -Phases reconnect') }; Code = 1; Fail = @('check-browserhost-e2e#tracer'); Has = @('MAPTEST FAIL: 1 problems') }
        @{ Name = 'switch-list-needs-person'; Kind = 'copy'; Change = { param($m) $item = & $itemOf $m 'check-netflix-dpad#15'; $item.run = @('tools/check-netflix-dpad.ps1', 'tools/check-netflix-dpad.ps1 -Manual'); $item | Add-Member -NotePropertyName needsPerson -NotePropertyValue $true }; Code = 0; Has = @('MAPTEST PASS'); NoFail = $true }
        @{ Name = 'switch-s10-first-rule-wins'; Text = 'run does not select the step: the call has -SkipShellTopPass'; Kind = 'copy'; Change = { param($m) (& $itemOf $m 'check-home-s10#s10-shell-top').run = 'tools/check-home-s10.ps1 -InjectHome -Restore -SkipShellTop' }; Code = 1; Fail = @('check-home-s10#s10-shell-top'); Has = @('MAPTEST FAIL: 1 problems') }
        @{ Name = 'switch-run-other-check-one-line'; Text = 'run must start with tools/check-netflix-dpad.ps1'; Kind = 'copy'; Change = { param($m) (& $itemOf $m 'check-netflix-dpad#15').run = 'tools/check-log-append.ps1' }; Code = 1; Fail = @('check-netflix-dpad#15'); Has = @('MAPTEST FAIL: 1 problems') }
        @{ Name = 'switch-s10-shell-top-skip-prefix'; Text = 'run does not select the step: the call has -SkipShellTopPass'; Kind = 'copy'; Change = { param($m) (& $itemOf $m 'check-home-s10#s10-shell-top').run = 'tools/check-home-s10.ps1 -InjectHome -SkipShellTop' }; Code = 1; Fail = @('check-home-s10#s10-shell-top'); Has = @('MAPTEST FAIL: 1 problems') }
        @{ Name = 'switch-s10-targets-missing-name'; Text = 'run does not select the step: -Targets of the call does not name shell-hung'; Kind = 'copy'; Change = { param($m) (& $itemOf $m 'check-home-s10#s10-shell-hung').run = 'tools/check-home-s10.ps1 -InjectHome -Targets edge' }; Code = 1; Fail = @('check-home-s10#s10-shell-hung'); Has = @('MAPTEST FAIL: 1 problems') }
        @{ Name = 'switch-s10-targets-named'; Kind = 'copy'; Change = { param($m) (& $itemOf $m 'check-home-s10#s10-shell-hung').run = 'tools/check-home-s10.ps1 -InjectHome -Targets shell-hung'; (& $itemOf $m 'check-home-s10#restore-edge').run = 'tools/check-home-s10.ps1 -Restore -Targets:edge'; (& $itemOf $m 'check-home-s10#restore-chrome').run = 'tools/check-home-s10.ps1 -Restore -Targets chrome' }; Code = 0; Has = @('MAPTEST PASS'); NoFail = $true }
        # The run script calls a list value `bad-run` (it takes constant arguments only); the guard reads a comma list all the same and does not judge the form.
        @{ Name = 'switch-s10-targets-list-is-read'; Kind = 'copy'; Change = { param($m) (& $itemOf $m 'check-home-s10#restore-edge').run = 'tools/check-home-s10.ps1 -Restore -Targets:shell-hung,edge'; (& $itemOf $m 'check-home-s10#restore-chrome').run = 'tools/check-home-s10.ps1 -Restore -Targets edge, chrome' }; Code = 0; Has = @('MAPTEST PASS'); NoFail = $true }
        @{ Name = 'switch-s10-targets-case-differs'; Text = 'run does not select the step: -Targets of the call does not name shell-hung'; Kind = 'copy'; Change = { param($m) (& $itemOf $m 'check-home-s10#s10-shell-hung').run = 'tools/check-home-s10.ps1 -InjectHome -Targets Shell-Hung' }; Code = 1; Fail = @('check-home-s10#s10-shell-hung'); Has = @('MAPTEST FAIL: 1 problems') }
        @{ Name = 'switch-s10-restore-missing'; Text = 'run does not select the step: the call has no -Restore'; Kind = 'copy'; Change = { param($m) (& $itemOf $m 'check-home-s10#restore-edge').run = 'tools/check-home-s10.ps1' }; Code = 1; Fail = @('check-home-s10#restore-edge'); Has = @('MAPTEST FAIL: 1 problems') }
        @{ Name = 'switch-s10-restore-on-s10-step'; Text = 'run does not select the step: the call has -Restore'; Kind = 'copy'; Change = { param($m) (& $itemOf $m 'check-home-s10#s10-shell-hung').run = 'tools/check-home-s10.ps1 -InjectHome -Restore' }; Code = 1; Fail = @('check-home-s10#s10-shell-hung'); Has = @('MAPTEST FAIL: 1 problems') }
        @{ Name = 'switch-browserhost-phases-missing-name'; Text = 'run does not select the step: -Phases of the call does not name tracer'; Kind = 'copy'; Change = { param($m) (& $itemOf $m 'check-browserhost-e2e#tracer').run = 'tools/check-browserhost-e2e.ps1 -Phases reconnect' }; Code = 1; Fail = @('check-browserhost-e2e#tracer'); Has = @('MAPTEST FAIL: 1 problems') }
        @{ Name = 'switch-browserhost-phases-named'; Kind = 'copy'; Change = { param($m) (& $itemOf $m 'check-browserhost-e2e#tracer').run = 'tools/check-browserhost-e2e.ps1 -Phases tracer,errors'; (& $itemOf $m 'check-browserhost-e2e#errors').run = 'tools/check-browserhost-e2e.ps1 -Phases tracer,errors' }; Code = 0; Has = @('MAPTEST PASS'); NoFail = $true }
        # The check lower-cases the phases it reads (IgnoreCase); -Targets of check-home-s10 compares in the ordinal way (switch-s10-targets-case-differs).
        @{ Name = 'switch-browserhost-phases-case-ignored'; Kind = 'copy'; Change = { param($m) (& $itemOf $m 'check-browserhost-e2e#tracer').run = 'tools/check-browserhost-e2e.ps1 -Phases Tracer' }; Code = 0; Has = @('MAPTEST PASS'); NoFail = $true }
        @{ Name = 'switch-browserhost-steps-without-phase-name'; Kind = 'copy'; Change = { param($m) (& $itemOf $m 'check-browserhost-e2e#requirements').run = 'tools/check-browserhost-e2e.ps1 -Phases tracer'; (& $itemOf $m 'check-browserhost-e2e#isolation').run = 'tools/check-browserhost-e2e.ps1 -Phases tracer' }; Code = 0; Has = @('MAPTEST PASS'); NoFail = $true }
        @{ Name = 'switch-audio-tiles-netflix-stand-in'; Text = 'run does not select the step: the call has -NetflixStandIn'; Kind = 'copy'; Change = { param($m) (& $itemOf $m 'check-audio-tiles#start').run = 'tools/check-audio-tiles.ps1 -NetflixStandIn' }; Code = 1; Fail = @('check-audio-tiles#start'); Has = @('MAPTEST FAIL: 1 problems') }
        @{ Name = 'switch-audio-tiles-moonlight-stand-in'; Text = 'run does not select the step: the call has -MoonlightStandIn'; Kind = 'copy'; Change = { param($m) (& $itemOf $m 'check-audio-tiles#web').run = 'tools/check-audio-tiles.ps1 -MoonlightStandIn' }; Code = 1; Fail = @('check-audio-tiles#web'); Has = @('MAPTEST FAIL: 1 problems') }
        @{ Name = 'switch-audio-tiles-moonlight-stand-in-keeps-start'; Kind = 'copy'; Change = { param($m) (& $itemOf $m 'check-audio-tiles#start').run = 'tools/check-audio-tiles.ps1 -MoonlightStandIn' }; Code = 0; Has = @('MAPTEST PASS'); NoFail = $true }
        @{ Name = 'switch-audio-tiles-crash-missing'; Text = 'run does not select the step: the call has no -CrashRecovery'; Kind = 'copy'; Change = { param($m) (& $itemOf $m 'check-audio-tiles#K').run = 'tools/check-audio-tiles.ps1' }; Code = 1; Fail = @('check-audio-tiles#K'); Has = @('MAPTEST FAIL: 1 problems') }
        @{ Name = 'switch-audio-tiles-crash-on-web'; Text = 'run does not select the step: the call has -CrashRecovery'; Kind = 'copy'; Change = { param($m) (& $itemOf $m 'check-audio-tiles#web').run = 'tools/check-audio-tiles.ps1 -CrashRecovery' }; Code = 1; Fail = @('check-audio-tiles#web'); Has = @('MAPTEST FAIL: 1 problems') }
        @{ Name = 'switch-supervise-without-netflix'; Text = 'run does not select the step: the call has no -Netflix'; Kind = 'copy'; Change = { param($m) (& $itemOf $m 'check-supervise#12').run = 'tools/check-supervise.ps1' }; Code = 1; Fail = @('check-supervise#12'); Has = @('MAPTEST FAIL: 1 problems') }
        @{ Name = 'switch-update-without-github'; Text = 'run does not select the step: the call has no -GitHub'; Kind = 'copy'; Change = { param($m) (& $itemOf $m 'check-update#G').run = 'tools/check-update.ps1' }; Code = 1; Fail = @('check-update#G'); Has = @('MAPTEST FAIL: 1 problems') }
        @{ Name = 'switch-rule-table'; Kind = 'inline'; Run = { Get-SwitchRuleTableProblems -Rules $switchStepRules -Map ([System.IO.File]::ReadAllText($realMap) | ConvertFrom-Json) -ToolsDir $realTools } }
        @{ Name = 'switch-rule-table-typo-is-red'; Kind = 'inline'; Run = {
                $typos = @(
                    [pscustomobject]@{ Check = 'check-home-s10'; Switch = 'Restor'; Kind = 'forbids'; Steps = @('s10-destkop'); Names = @() }
                    [pscustomobject]@{ Check = 'check-browserhost-e2e'; Switch = 'Phases'; Kind = 'lists'; Steps = @('tracer', 'errors'); Names = @('tracer') }
                    [pscustomobject]@{ Check = 'check-audio-tiles'; Switch = 'CrashRecovery'; Kind = 'needs'; Steps = @('K', 'K'); Names = @('x') }
                    [pscustomobject]@{ Check = 'check-update'; Switch = 'GitHub'; Kind = 'sometimes'; Steps = @('G'); Names = @() }
                    [pscustomobject]@{ Check = 'check-missing-file'; Switch = 'Any'; Kind = 'needs'; Steps = @(); Names = @() }
                )
                $got = @(Get-SwitchRuleTableProblems -Rules $typos -Map ([System.IO.File]::ReadAllText($realMap) | ConvertFrom-Json) -ToolsDir $realTools)
                foreach ($want in 'the check has no parameter Restor', 'the map has no item check-home-s10#s10-destkop', 'it has 1 names, wants 2', 'the step K is named twice', 'it has 1 names, wants 0', 'the kind is not needs, forbids or lists', 'tools/check-missing-file.ps1 does not exist') {
                    if (@($got | Where-Object { $_.Contains($want) }).Count -eq 0) { "the table test does not see: $want" }
                }
            } }
        @{ Name = 'tools-folder-missing'; Text = 'does not exist'; Kind = 'fixture'; Checks = @{}; MissingTools = $true; MapText = '{"schemaVersion":1,"items":[]}'; Code = 1; Fail = @('map') }
        @{ Name = 'steps-empty'; Text = '$Steps is empty'; Kind = 'fixture'; Checks = @{ 'check-fake.ps1' = '$Steps = @()' }; MapText = $oneItemMap; Code = 1; Fail = @('check-fake') }
        @{ Name = 'steps-typed'; Kind = 'fixture'; Checks = @{ 'check-fake.ps1' = ('[string[]]$Steps = ' + $fakeSteps + "`r`n" + $fakeCalls) }; MapText = $fixtureMap; Code = 0; NoFail = $true }
        @{ Name = 'steps-script-scope'; Kind = 'fixture'; Checks = @{ 'check-fake.ps1' = ('$script:Steps = ' + $fakeSteps + "`r`n" + $fakeCalls) }; MapText = $fixtureMap; Code = 0; NoFail = $true }
        @{ Name = 'steps-multiline'; Kind = 'fixture'; Checks = @{ 'check-fake.ps1' = ('$Steps = @(' + "`r`n    '1'`r`n    '2', '3'`r`n    '4'`r`n    '5'`r`n    '6'`r`n)" + "`r`n" + $fakeCalls) }; MapText = $fixtureMap; Code = 0; NoFail = $true }
        @{ Name = 'steps-assigned-in-function'; Text = 'assigns $Steps again'; Kind = 'fixture'; Checks = @{ 'check-fake.ps1' = ('function Get-X { $steps = @(1, 2) }' + "`r`n" + $fake) }; MapText = $fixtureMap; Code = 1; Fail = @('check-fake') }
        @{ Name = 'steps-only-in-function'; TextOf = @{ 'check-fake' = 'a live check must assign $Steps'; 'check-fake#1' = 'the item has no step in a $Steps declaration' }; Kind = 'fixture'; Checks = @{ 'check-fake.ps1' = 'function Get-X { $Steps = @(''1'') }' }; MapText = $oneItemMap; Code = 1; Fail = @('check-fake', 'check-fake#1') }
        @{ Name = 'step-case-differs'; Text = 'has no '; Kind = 'fixture'; Checks = @{ 'check-fake.ps1' = ('$Steps = @(''a'')' + "`r`n" + (& $calls @('a'))) }; MapText = '{"schemaVersion":1,"items":[{"id":"check-fake#A","status":"covered","tests":["dotnet:A.B.C"]}]}'; Code = 1; Fail = @('check-fake#a', 'check-fake#A') }
        @{ Name = 'bad-file-name'; Text = 'the file name must be'; Kind = 'fixture'; Checks = @{ 'check-fake.ps1' = $fake; 'check-Odd_name.ps1' = '$Steps = @(''1'')' }; MapText = $fixtureMap; Code = 1; Fail = @('check-Odd_name') }
        # Ticket 3.5 (AD-22, DW-425): the rule of the inventory and the encoding of the map. A case without Inventory or InvChange gets the inventory that the map before its change has
        # (New-InventoryFromMap: PASS for every name of a covered item, in 5.1 and in 7 for selftest and check); InvChange changes that inventory, Inventory is the text of the two files.
        @{ Name = 'inventory-missing-test'; Text = 'is not in the inventory'; Kind = 'copy'; Change = { param($m) $item = & $itemOf $m 'check-release-package#2'; $item.tests = @($item.tests) + @('selftest:check-release-package#no such case') }; Code = 1; Fail = @('check-release-package#2') }
        @{ Name = 'inventory-skipped-case'; Text = 'did not pass'; Kind = 'copy'; Change = { param($m) }; InvChange = { param($s) foreach ($r in $s.Cases) { if ($r['check'] -ceq 'check-release-package' -and $r['edition'] -ceq '7' -and $r['case'] -ceq 'sha256: CRLF') { $r['result'] = 'SKIP'; $r['reason'] = '-NoDesktop' } } }; Code = 1; Fail = @('check-release-package#2') }
        @{ Name = 'inventory-one-edition'; Text = 'did not pass'; Kind = 'copy'; Change = { param($m) }; InvChange = { param($s) $s.Cases = @($s.Cases | Where-Object { -not ($_['edition'] -ceq '7' -and $_['case'] -ceq 'entries: no page/runtime.js') }) }; Code = 1; Fail = @('check-release-package#3') }
        @{ Name = 'inventory-failed-edition'; Text = 'did not pass'; Kind = 'copy'; Change = { param($m) }; InvChange = { param($s) foreach ($r in $s.Cases) { if ($r['edition'] -ceq '5.1' -and $r['case'] -ceq 'entries: a backslash in a name') { $r['result'] = 'FAIL' } } }; Code = 1; Fail = @('check-release-package#3') }
        @{ Name = 'inventory-runner-mismatch'; Text = 'is not in the inventory'; Kind = 'copy'; Change = { param($m) }; InvChange = { param($s) foreach ($r in $s.Cases) { if ($r['case'] -ceq 'sha256: two lines') { $r['runner'] = 'check' } } }; Code = 1; Fail = @('check-release-package#2') }
        # Ticket 3.6: the three runners have an inventory file now, so the case takes the file away (RemoveFiles); the name stays in the correct form. Ticket 4.15: the cases of vitest and node are fixtures with
        # one name, like the one of vitest-edge below, so that they do not depend on the map of the repo (it has covered items with vitest-edge names only).
        @{ Name = 'no-inventory-vitest'; Text = 'no inventory for runner vitest'; Kind = 'fixture'; Checks = @{ 'check-fake.ps1' = $oneStep }; MapText = (& $oneNameMap $vitestName); RemoveFiles = @('vitest.jsonl'); Code = 1; Fail = @('check-fake#1') }
        # Ticket 4.14: the vitest-edge case is a fixture with one name: the map of the repo has covered items with vitest-edge names now, and each one would fail without the file.
        @{ Name = 'no-inventory-vitest-edge'; Text = 'no inventory for runner vitest-edge'; Kind = 'fixture'; Checks = @{ 'check-fake.ps1' = $oneStep }; MapText = (& $oneNameMap $edgeName); RemoveFiles = @('vitest-edge.jsonl'); Code = 1; Fail = @('check-fake#1') }
        @{ Name = 'no-inventory-node'; Text = 'no inventory for runner node'; Kind = 'fixture'; Checks = @{ 'check-fake.ps1' = $oneStep }; MapText = (& $oneNameMap $nodeName); RemoveFiles = @('node.jsonl'); Code = 1; Fail = @('check-fake#1') }
        @{ Name = 'inventory-bad-case-name'; Text = 'is not selftest:<check>#<case>'; Kind = 'copy'; Change = { param($m) $item = & $itemOf $m 'check-release-package#2'; $item.tests = @($item.tests) + @('selftest:check-release-package') }; Code = 1; Fail = @('check-release-package#2') }
        @{ Name = 'inventory-dotnet-pass'; Kind = 'fixture'; Checks = @{ 'check-fake.ps1' = $fake }; MapText = $fixtureMap; Inventory = @{ dotnet = $dotnetA; cases = '' }; Code = 0; Has = @('MAPTEST PASS'); NoFail = $true }
        @{ Name = 'inventory-dotnet-skipped'; Text = 'did not pass'; Kind = 'fixture'; Checks = @{ 'check-fake.ps1' = $fake }; MapText = $fixtureMap; Inventory = @{ dotnet = $dotnetA.Replace('PASS', 'SKIP'); cases = '' }; Code = 1; Fail = @('check-fake#1') }
        @{ Name = 'inventory-no-dotnet-file'; Text = 'no inventory for runner dotnet'; Kind = 'fixture'; Checks = @{ 'check-fake.ps1' = $fake }; MapText = $fixtureMap; Inventory = @{ cases = '' }; Code = 1; Fail = @('check-fake#1') }
        @{ Name = 'inventory-name-case'; Text = 'is not in the inventory'; Kind = 'fixture'; Checks = @{ 'check-fake.ps1' = $fake }; MapText = $fixtureMap; Inventory = @{ dotnet = $dotnetA.Replace('A.B.C', 'A.B.c'); cases = '' }; Code = 1; Fail = @('check-fake#1') }
        @{ Name = 'inventory-bad-dotnet-name'; Text = 'is not dotnet:Namespace.Class.Method'; Kind = 'fixture'; Checks = @{ 'check-fake.ps1' = $fake }; MapText = $fixtureMap.Replace('"dotnet:A.B.C"', '"dotnet:A.B.C(x: 1)","dotnet:A.B.C[0]"'); Code = 1; Fail = @('check-fake#1'); Has = @('FAIL check-fake#1: the test name "dotnet:A.B.C(x: 1)" is not dotnet:', 'FAIL check-fake#1: the test name "dotnet:A.B.C[0]" is not dotnet:') }
        @{ Name = 'inventory-check-runner'; Kind = 'fixture'; Checks = @{ 'check-fake.ps1' = $oneStep }; MapText = '{"schemaVersion":1,"items":[{"id":"check-fake#1","status":"covered","tests":["check:check-dpad-verdict#case-a"]}]}'; Code = 0; Has = @('MAPTEST PASS'); NoFail = $true }
        # Ticket 3.6 (AD-22, verify 4): the inventory files of vitest, vitest-edge and node. A fake check has one step and one name; the case gives the file of the runner (the other files are not there).
        @{ Name = 'inventory-vitest-pass'; Kind = 'fixture'; Checks = @{ 'check-fake.ps1' = $oneStep }; MapText = (& $oneNameMap $vitestName); Inventory = @{ vitest = $vitestA }; Code = 0; Has = @('MAPTEST PASS'); NoFail = $true }
        @{ Name = 'inventory-vitest-edge-pass'; Kind = 'fixture'; Checks = @{ 'check-fake.ps1' = $oneStep }; MapText = (& $oneNameMap $edgeName); Inventory = @{ 'vitest-edge' = $edgeA }; Code = 0; Has = @('MAPTEST PASS'); NoFail = $true }
        @{ Name = 'inventory-node-pass'; Kind = 'fixture'; Checks = @{ 'check-fake.ps1' = $oneStep }; MapText = (& $oneNameMap $nodeName); Inventory = @{ node = $nodeA }; Code = 0; Has = @('MAPTEST PASS'); NoFail = $true }
        @{ Name = 'inventory-vitest-missing'; Text = 'is not in the inventory'; Kind = 'fixture'; Checks = @{ 'check-fake.ps1' = $oneStep }; MapText = (& $oneNameMap $vitestName); Inventory = @{ vitest = $vitestA.Replace('#a > b', '#x > y') }; Code = 1; Fail = @('check-fake#1') }
        @{ Name = 'inventory-vitest-edge-missing'; Text = 'is not in the inventory'; Kind = 'fixture'; Checks = @{ 'check-fake.ps1' = $oneStep }; MapText = (& $oneNameMap $edgeName); Inventory = @{ 'vitest-edge' = $edgeA.Replace('#a > b', '#x > y') }; Code = 1; Fail = @('check-fake#1') }
        @{ Name = 'inventory-node-missing'; Text = 'is not in the inventory'; Kind = 'fixture'; Checks = @{ 'check-fake.ps1' = $oneStep }; MapText = (& $oneNameMap $nodeName); Inventory = @{ node = $nodeA.Replace('#a"', '#x"') }; Code = 1; Fail = @('check-fake#1') }
        @{ Name = 'inventory-vitest-skipped'; Text = 'did not pass'; Kind = 'fixture'; Checks = @{ 'check-fake.ps1' = $oneStep }; MapText = (& $oneNameMap $vitestName); Inventory = @{ vitest = $vitestA.Replace('PASS', 'SKIP') }; Code = 1; Fail = @('check-fake#1') }
        @{ Name = 'inventory-node-skipped'; Text = 'did not pass'; Kind = 'fixture'; Checks = @{ 'check-fake.ps1' = $oneStep }; MapText = (& $oneNameMap $nodeName); Inventory = @{ node = $nodeA.Replace('PASS', 'SKIP') }; Code = 1; Fail = @('check-fake#1') }
        @{ Name = 'inventory-bad-vitest-name'; Kind = 'fixture'; Checks = @{ 'check-fake.ps1' = $oneStep }; MapText = (& $oneNameMap 'vitest:C:/x/a.test.ts#a","vitest:a.test.ts'); Code = 1; Fail = @('check-fake#1'); Has = @('FAIL check-fake#1: the test name "vitest:C:/x/a.test.ts#a" is not vitest:<path>#<name>', 'FAIL check-fake#1: the test name "vitest:a.test.ts" is not vitest:<path>#<name>') }
        @{ Name = 'inventory-bad-node-name'; Kind = 'fixture'; Checks = @{ 'check-fake.ps1' = $oneStep }; MapText = (& $oneNameMap 'node:/tools/a.test.mjs#a'); Code = 1; Fail = @('check-fake#1'); Has = @('FAIL check-fake#1: the test name "node:/tools/a.test.mjs#a" is not node:<path>#<name>') }
        @{ Name = 'inventory-runner-file-mismatch'; Kind = 'fixture'; Checks = @{ 'check-fake.ps1' = $oneStep }; MapText = (& $oneNameMap $vitestName); Inventory = @{ vitest = $vitestA.Replace('"runner":"vitest"', '"runner":"node"') }; Code = 1; Fail = @('inventory', 'check-fake#1'); Has = @('FAIL inventory: vitest.jsonl line 1') }
        @{ Name = 'inventory-bad-line'; Text = 'cases.jsonl line 1'; Kind = 'fixture'; Checks = @{ 'check-fake.ps1' = $oneStep }; MapText = $oneItemMap; Inventory = @{ dotnet = $dotnetA; cases = ('not json' + "`n") }; Code = 1; Fail = @('inventory') }
        @{ Name = 'map-bom'; Text = 'the file has a BOM'; Kind = 'text'; MapText = $realMapText; Bom = $true; Code = 1; Fail = @('map') }
        @{ Name = 'map-non-ascii'; Text = 'the file is not ASCII'; Kind = 'text'; MapText = $realMapText.Replace('"reads ProductVersion', '"r' + [char]0x00E9 + 'ads ProductVersion'); Code = 1; Fail = @('map') }
        # Ticket 3.20 (AD-22, R1): the bijection of the items desktop:<class> and the classes with the Desktop trait. The copy cases read the tests folder of the repository, the fixture cases their own.
        @{ Name = 'desktop-class-without-item'; Text = 'the class has the Desktop trait (MediaStation.App.Tests/OskKeyShapeTests.cs) but no item in the map'; Kind = 'copy'; Change = { param($m) $m.items = @($m.items | Where-Object { $_.id -cne 'desktop:MediaStation.App.Tests.OskKeyShapeTests' }) }; Code = 1; Fail = @('desktop:MediaStation.App.Tests.OskKeyShapeTests') }
        @{ Name = 'desktop-item-case-differs'; Kind = 'copy'; Change = { param($m) (& $itemOf $m 'desktop:MediaStation.App.Tests.OskKeyShapeTests').id = 'desktop:MediaStation.App.Tests.oskKeyShapeTests' }; Code = 1; Fail = @('desktop:MediaStation.App.Tests.OskKeyShapeTests', 'desktop:MediaStation.App.Tests.oskKeyShapeTests') }
        # Ticket 3.21 (AD-22, DW-419): the bijection of the cases of $desktopCases and the items desktop:<check>#<case>. The copy cases read the real check-checks-module.ps1, the fixture cases a fake check with the lists.
        @{ Name = 'desktop-case-without-item'; Text = 'the case is in $desktopCases of check-checks-module but has no item in the map'; Kind = 'copy'; Change = { param($m) $m.items = @($m.items | Where-Object { $_.id -cne 'desktop:check-checks-module#save-evidence-record' }) }; Code = 1; Fail = @('desktop:check-checks-module#save-evidence-record') }
        @{ Name = 'desktop-case-item-without-case'; Text = 'the item has no case in a $desktopCases declaration'; Kind = 'copy'; Change = { param($m) $m.items = @($m.items) + @([pscustomobject]@{ id = 'desktop:check-checks-module#window-case'; status = 'live-only'; reason = 'opens a window'; run = 'tools/check-checks-module.ps1' }) }; Code = 1; Fail = @('desktop:check-checks-module#window-case') }
        @{ Name = 'desktop-case-item-of-deferred-case'; Text = 'the item has no case in a $desktopCases declaration'; Kind = 'copy'; Change = { param($m) $m.items = @($m.items) + @([pscustomobject]@{ id = 'desktop:check-checks-module#fetch-interceptor-live-cleanup'; status = 'live-only'; reason = 'opens a window'; run = 'tools/check-checks-module.ps1' }) }; Code = 1; Fail = @('desktop:check-checks-module#fetch-interceptor-live-cleanup') }
        @{ Name = 'desktop-case-item-case-differs'; Kind = 'copy'; Change = { param($m) (& $copyCase $m 'desktop:check-checks-module#save-evidence-record').id = 'desktop:check-checks-module#Save-evidence-record' }; Code = 1; Fail = @('desktop:check-checks-module#save-evidence-record', 'desktop:check-checks-module#Save-evidence-record') }
        @{ Name = 'desktop-case-item-bad-run'; Text = 'run must start with tools/check-checks-module.ps1'; Kind = 'copy'; Change = { param($m) (& $copyCase $m 'desktop:check-checks-module#save-evidence-record').run = 'tools/check-other.ps1' }; Code = 1; Fail = @('desktop:check-checks-module#save-evidence-record') }
        @{ Name = 'desktop-cases-fixture-pass'; Kind = 'fixture'; Checks = @{ 'check-fake.ps1' = (& $withLists @('$desktopCases = @(''a'', ''b'')', '$deferredEdgeCases = @(''c'')')) }; MapText = (& $caseMap @('a', 'b')); Code = 0; Has = @('MAP covered=1 live-only=4 gap=3', 'MAPTEST PASS'); NoFail = $true }
        @{ Name = 'desktop-case-moved-to-deferred'; Text = 'the item has no case in a $desktopCases declaration'; Kind = 'fixture'; Checks = @{ 'check-fake.ps1' = (& $withLists @('$desktopCases = @(''a'')', '$deferredEdgeCases = @(''b'')')) }; MapText = (& $caseMap @('a', 'b')); Code = 1; Fail = @('desktop:check-fake#b') }
        @{ Name = 'desktop-case-moved-to-desktop'; Text = 'the case is in $desktopCases of check-fake but has no item in the map'; Kind = 'fixture'; Checks = @{ 'check-fake.ps1' = (& $withLists @('$desktopCases = @(''a'', ''b'')', '$deferredEdgeCases = @()')) }; MapText = (& $caseMap @('a')); Code = 1; Fail = @('desktop:check-fake#b') }
        @{ Name = 'desktop-cases-empty'; Kind = 'fixture'; Checks = @{ 'check-fake.ps1' = (& $withLists @('$desktopCases = @()')) }; MapText = $fixtureMap; Code = 0; Has = @('MAPTEST PASS'); NoFail = $true }
        @{ Name = 'desktop-cases-not-literal'; Text = '$desktopCases must be a literal'; Kind = 'fixture'; Checks = @{ 'check-fake.ps1' = (& $withLists @('$x = ''b''', '$desktopCases = @(''a'', $x)')) }; MapText = (& $caseMap @('a')); Code = 1; Fail = @('check-fake') }
        @{ Name = 'desktop-cases-twice'; Text = 'times at the top level'; Kind = 'fixture'; Checks = @{ 'check-fake.ps1' = (& $withLists @('$desktopCases = @(''a'')', '$desktopCases = @(''a'')')) }; MapText = (& $caseMap @('a')); Code = 1; Fail = @('check-fake') }
        @{ Name = 'desktop-cases-duplicate'; Text = 'is in $desktopCases twice'; Kind = 'fixture'; Checks = @{ 'check-fake.ps1' = (& $withLists @('$desktopCases = @(''a'', ''a'')')) }; MapText = (& $caseMap @('a')); Code = 1; Fail = @('check-fake') }
        @{ Name = 'desktop-cases-only-in-function'; Text = 'the item has no case in a $desktopCases declaration'; Kind = 'fixture'; Checks = @{ 'check-fake.ps1' = (& $withLists @('function Get-X { $desktopCases = @(''a'') }')) }; MapText = (& $caseMap @('a')); Code = 1; Fail = @('desktop:check-fake#a') }
        @{ Name = 'desktop-case-item-of-missing-check'; Text = 'the item has no case in a $desktopCases declaration'; Kind = 'fixture'; Checks = @{ 'check-fake.ps1' = $fake }; MapText = ('{"schemaVersion":1,"items":[' + $fixtureItems + ',{"id":"desktop:check-nosuch#a","status":"live-only","reason":"opens a window","run":"tools/check-nosuch.ps1"}]}'); Code = 1; Fail = @('desktop:check-nosuch#a') }
        @{ Name = 'desktop-new-class-without-item'; Text = 'the class has the Desktop trait (App/NewTests.cs) but no item in the map'; Kind = 'fixture'; Checks = @{ 'check-fake.ps1' = $fake }; MapText = $fixtureMap; Sources = @{ 'App/NewTests.cs' = $srcNewClass }; Code = 1; Fail = @('desktop:Fake.NewTests') }
        @{ Name = 'desktop-new-class-with-item'; Kind = 'fixture'; Checks = @{ 'check-fake.ps1' = $fake }; MapText = ('{"schemaVersion":1,"items":[' + $fixtureItems + (& $desktopItem 'Fake.NewTests') + ']}'); Sources = @{ 'App/NewTests.cs' = $srcNewClass }; Code = 0; Has = @('MAP covered=1 live-only=3 gap=3', 'MAPTEST PASS'); NoFail = $true }
        @{ Name = 'desktop-partial-class'; Kind = 'fixture'; Checks = @{ 'check-fake.ps1' = $fake }; MapText = ('{"schemaVersion":1,"items":[' + $fixtureItems + (& $desktopItem 'Fake.PartTests') + ']}'); Sources = @{ 'App/PartTests.One.cs' = $srcPartial; 'App/PartTests.Two.cs' = $srcPartial }; Code = 0; Has = @('MAPTEST PASS'); NoFail = $true }
        @{ Name = 'desktop-class-in-bin-or-obj'; Kind = 'fixture'; Checks = @{ 'check-fake.ps1' = $fake }; MapText = $fixtureMap; Sources = @{ 'App/bin/X.cs' = $srcBinClass; 'App/obj/Y.cs' = $srcObjClass }; Code = 0; Has = @('MAPTEST PASS'); NoFail = $true }
        @{ Name = 'tests-folder-missing'; Text = 'the folder of the tests'; Kind = 'fixture'; Checks = @{ 'check-fake.ps1' = $fake }; MapText = $fixtureMap; MissingTests = $true; Code = 1; Fail = @('map') }
        # Ticket 3.22 (AD-22, the guard L0): the rules of the live and the pure checks. Key Pure: the rows of $pureCheckTable in the run-gates.ps1 of the case (default: none); GateText: the whole text of that file; NoGate: no such file;
        # TextOf: the text that the line of one place has (Text is for all places).
        @{ Name = 'pure-check-without-steps-needs-no-item'; Kind = 'fixture'; Pure = @('check-nosteps'); Checks = @{ 'check-fake.ps1' = $fake; 'check-nosteps.ps1' = $noSteps }; MapText = $fixtureMap; Code = 0; NoFail = $true }
        @{ Name = 'pure-check-with-steps'; Text = 'must not assign $Steps'; Kind = 'fixture'; Pure = @('check-pure'); Checks = @{ 'check-fake.ps1' = $fake; 'check-pure.ps1' = $oneStep }; MapText = $fixtureMap; Code = 1; Fail = @('check-pure') }
        @{ Name = 'pure-row-without-file'; Text = 'does not exist'; Kind = 'fixture'; Pure = @('check-gone'); Checks = @{ 'check-fake.ps1' = $fake }; MapText = $fixtureMap; Code = 1; Fail = @('check-gone') }
        @{ Name = 'no-gate-script'; Text = 'does not exist; the pure checks'; Kind = 'fixture'; NoGate = $true; Checks = @{ 'check-fake.ps1' = $fake; 'check-nosteps.ps1' = $noSteps }; MapText = $fixtureMap; Code = 1; Fail = @('map') }
        @{ Name = 'no-pure-table'; Text = 'has no literal $pureCheckTable'; Kind = 'fixture'; GateText = '$otherTable = @()'; Checks = @{ 'check-fake.ps1' = $fake; 'check-nosteps.ps1' = $noSteps }; MapText = $fixtureMap; Code = 1; Fail = @('map') }
        @{ Name = 'pure-table-not-literal'; Text = 'has no literal $pureCheckTable'; Kind = 'fixture'; GateText = ('$x = ''check-a''' + "`r`n" + $pureTable + ' [pscustomobject]@{ Check = $x } )'); Checks = @{ 'check-fake.ps1' = $fake }; MapText = $fixtureMap; Code = 1; Fail = @('map') }
        @{ Name = 'gate-script-syntax-error'; Text = 'has a syntax error'; Kind = 'fixture'; GateText = $pureTable; Checks = @{ 'check-fake.ps1' = $fake }; MapText = $fixtureMap; Code = 1; Fail = @('map') }
        @{ Name = 'step-without-call'; Text = 'has no call Write-StepResult -Id ''3'''; Kind = 'fixture'; Checks = @{ 'check-fake.ps1' = ('$Steps = ' + $fakeSteps + "`r`n" + (& $calls @('1', '2', '4', '5', '6'))) }; MapText = $fixtureMap; Code = 1; Fail = @('check-fake#3') }
        @{ Name = 'step-call-with-variable-only'; Text = 'has no call Write-StepResult -Id ''3'''; Kind = 'fixture'; Checks = @{ 'check-fake.ps1' = ('$Steps = ' + $fakeSteps + "`r`n" + (& $calls @('1', '2', '4', '5', '6')) + "`r`n" + 'foreach ($s in $Steps) { Write-StepResult -Id $s -Result PASS }') }; MapText = $fixtureMap; Code = 1; Fail = @('check-fake#3') }
        @{ Name = 'step-call-forms'; Kind = 'fixture'; Checks = @{ 'check-fake.ps1' = ('$Steps = ' + $fakeSteps + "`r`n" + 'function W { Write-StepResult -Id:''1'' -Result PASS }' + "`r`n" + 'Write-StepResult ''2'' PASS' + "`r`n" + 'Write-StepResult -Result PASS -Id "3"' + "`r`n" + 'Write-StepResult -Result PASS ''4''' + "`r`n" + 'Write-StepResult -Id 5 -Result PASS' + "`r`n" + (& $calls @('6'))) }; MapText = $fixtureMap; Code = 0; NoFail = $true }
        @{ Name = 'step-call-case-differs'; Text = 'has no call'; Kind = 'fixture'; Checks = @{ 'check-fake.ps1' = ('$Steps = @(''a'')' + "`r`n" + 'Write-StepResult -Id ''A'' -Result PASS') }; MapText = '{"schemaVersion":1,"items":[{"id":"check-fake#a","status":"covered","tests":["dotnet:A.B.C"]}]}'; Code = 1; Fail = @('check-fake#a') }
        @{ Name = 'excluded-steps-in-live-check'; Text = ('uses the variable $' + $excl); Kind = 'fixture'; Checks = @{ 'check-fake.ps1' = ($fake + "`r`n" + '$' + $excl + ' = @()' + "`r`n" + '$m = "old $' + $excl + ' list"') }; MapText = $fixtureMap; Code = 1; Fail = @('check-fake'); Has = @('FAIL check-fake: line 9 uses the variable', 'FAIL check-fake: line 10 uses the variable') }
        @{ Name = 'excluded-steps-read-in-pure-check'; Text = ('uses the variable $' + $excl); Kind = 'fixture'; Pure = @('check-pure'); Checks = @{ 'check-fake.ps1' = $fake; 'check-pure.ps1' = ('if ($script:' + $excl + ') { }') }; MapText = $fixtureMap; Code = 1; Fail = @('check-pure') }
        @{ Name = 'excluded-steps-in-comment-and-string'; Kind = 'fixture'; Checks = @{ 'check-fake.ps1' = ($fake + "`r`n" + '# the old list $' + $excl + ' is gone' + "`r`n" + '$n = ''Excluded'' + ''Steps''' + "`r`n" + '$t = ''the old $' + $excl + ' list''') }; MapText = $fixtureMap; Code = 0; NoFail = $true }
        @{ Name = 'set-variable-steps-in-live-check'; Text = 'sets the variable Steps with '; Kind = 'fixture'; Checks = @{ 'check-fake.ps1' = ($fake + "`r`n" + 'Set-Variable -Name ''Steps'' -Scope Script -Value @(''1'')' + "`r`n" + 'Set-Variable -Scope Script Steps @(''1'')' + "`r`n" + 'sv -Name:Steps -Value @(''1'')') }; MapText = $fixtureMap; Code = 1; Fail = @('check-fake'); Has = @('FAIL check-fake: line 9 sets the variable Steps with Set-Variable', 'FAIL check-fake: line 10 sets the variable Steps with Set-Variable', 'FAIL check-fake: line 11 sets the variable Steps with sv') }
        @{ Name = 'new-variable-steps-positional'; Text = 'sets the variable Steps with New-Variable'; Kind = 'fixture'; Checks = @{ 'check-fake.ps1' = ($fake + "`r`n" + 'New-Variable Steps @(''1'')') }; MapText = $fixtureMap; Code = 1; Fail = @('check-fake') }
        @{ Name = 'set-variable-steps-in-pure-check'; Kind = 'fixture'; Pure = @('check-pure'); Checks = @{ 'check-fake.ps1' = $fake; 'check-pure.ps1' = 'Set-Variable -Name ''Steps'' -Scope Script -Value @(''1'')' }; MapText = $fixtureMap; Code = 0; NoFail = $true }
        @{ Name = 'steps-assigned-in-statement-block'; Text = 'assigns $Steps again'; Kind = 'fixture'; Checks = @{ 'check-fake.ps1' = ($fake + "`r`n" + 'if ($true) { $script:steps += @(''7'') }' + "`r`n" + 'if ($true) { $global:Steps = @(''8'') }' + "`r`n" + '$a, $Steps = 1, 2') }; MapText = $fixtureMap; Code = 1; Fail = @('check-fake'); Has = @('FAIL check-fake: line 9 assigns $Steps again', 'FAIL check-fake: line 10 assigns $Steps again', 'FAIL check-fake: line 11 assigns $Steps again') }
        @{ Name = 'steps-parameter-in-function'; Kind = 'fixture'; Checks = @{ 'check-fake.ps1' = ($fake + "`r`n" + 'function F([string[]]$Steps) { $Steps.Count }') }; MapText = $fixtureMap; Code = 0; NoFail = $true }
        @{ Name = 'selftest-without-step-line-case'; Text = 'no case counts its STEP lines'; Kind = 'fixture'; Checks = @{ 'check-fake.ps1' = ('param([switch]$SelfTest)' + "`r`n" + $fake) }; MapText = $fixtureMap; Code = 1; Fail = @('check-fake') }
        @{ Name = 'selftest-with-step-line-case'; Kind = 'fixture'; Checks = @{ 'check-fake.ps1' = ('param([switch]$SelfTest)' + "`r`n" + $fake + "`r`n" + 'if ($SelfTest) { $p = Get-StepLineProblems -Lines @() -Steps $Steps }') }; MapText = $fixtureMap; Code = 0; NoFail = $true }
        @{ Name = 'selftest-delegated'; Kind = 'fixture'; Pure = @('check-helper'); Checks = @{ 'check-fake.ps1' = ('param([switch]$SelfTest)' + "`r`n" + $fake + "`r`n" + '& (Join-Path $PSScriptRoot ''run-check-selftests.ps1'') -Check ''check-fake'' -Scripts @(''check-helper.ps1'')'); 'check-helper.ps1' = '$null = Get-StepLineProblems -Lines @() -Steps @(''1'')' }; MapText = $fixtureMap; Code = 0; NoFail = $true }
        @{ Name = 'selftest-delegated-without-case'; Text = 'no case counts its STEP lines'; Kind = 'fixture'; Pure = @('check-helper'); Checks = @{ 'check-fake.ps1' = ('param([switch]$SelfTest)' + "`r`n" + $fake + "`r`n" + '& (Join-Path $PSScriptRoot ''run-check-selftests.ps1'') -Check ''check-fake'' -Scripts @(''check-helper.ps1'')'); 'check-helper.ps1' = 'Write-Output ''helper''' }; MapText = $fixtureMap; Code = 1; Fail = @('check-fake') }
        # Ticket 3.20: the cases of the reader. Kind reader: Get-DesktopClassNames on the source in memory; Expect is the list of the full names, in order.
        @{ Name = 'reader-file-scoped-namespace'; Kind = 'reader'; Source = $srcFileScoped; Expect = @('A.B.FooTests') }
        @{ Name = 'reader-block-namespaces'; Kind = 'reader'; Source = $srcBlocks; Expect = @('A.B.X', 'C.Y') }
        @{ Name = 'reader-no-namespace'; Kind = 'reader'; Source = $srcNoNamespace; Expect = @('FooTests') }
        @{ Name = 'reader-attribute-forms'; Kind = 'reader'; Source = $srcForms; Expect = @('N.P', 'N.Q', 'N.R') }
        @{ Name = 'reader-comments'; Kind = 'reader'; Source = $srcComments; Expect = @() }
        @{ Name = 'reader-other-category-or-method'; Kind = 'reader'; Source = $srcOtherCategory; Expect = @() }
        @{ Name = 'reader-literals'; Kind = 'reader'; Source = $srcLiterals; Expect = @('W') }
        @{ Name = 'reader-nested-types'; Kind = 'reader'; Source = $srcNested; Expect = @('O') }
        @{ Name = 'reader-crlf'; Kind = 'reader'; Source = $srcFileScoped.Replace("`n", "`r`n"); Expect = @('A.B.FooTests') }
        @{ Name = 'reader-two-top-level-classes'; Kind = 'reader'; Source = $srcTwoClasses; Expect = @('B') }
    )
    try {
        foreach ($case in $cases) {
            $count++
            $folder = Join-Path $base $case.Name
            [void](New-Item -ItemType Directory -Path $folder -Force)
            $problems = New-Object System.Collections.Generic.List[string]
            $report = $null
            try {
                if ($case.Kind -eq 'inline') {
                    # Ticket 6.7: a case that is a script block; its output lines are its problems (none: the case passes).
                    foreach ($line in @(& $case.Run)) { if ($null -ne $line -and ([string]$line).Length -gt 0) { $problems.Add([string]$line) } }
                }
                elseif ($case.Kind -eq 'reader') {
                    # Ticket 3.20: the reader on a source in memory; the lists are compared in order, ordinal.
                    $got = @(Get-DesktopClassNames -Source $case.Source)
                    $want = @($case.Expect)
                    $same = $got.Count -eq $want.Count
                    for ($k = 0; $same -and $k -lt $want.Count; $k++) { if ($got[$k] -cne $want[$k]) { $same = $false } }
                    if (-not $same) { $problems.Add(('expected [{0}], got [{1}]' -f ($want -join ', '), ($got -join ', '))) }
                }
                else {
                    $mapFile = Join-Path $folder 'map.json'
                    $checksDir = $realTools
                    $testsDir = $realTests
                    $inventoryText = if ($case.Kind -eq 'copy') { $realMapText } else { $case.MapText }
                    if ($case.Kind -eq 'copy') {
                        $map = [System.IO.File]::ReadAllText($realMap) | ConvertFrom-Json
                        & $case.Change $map
                        [void](ConvertTo-MapFile -Map $map -Path $mapFile)
                    }
                    else {
                        [System.IO.File]::WriteAllText($mapFile, $case.MapText, (New-Object System.Text.UTF8Encoding($case.ContainsKey('Bom'))))
                        if ($case.Kind -eq 'fixture') {
                            $checksDir = Join-Path $folder 'tools'
                            [void](New-Item -ItemType Directory -Path $checksDir -Force)
                            foreach ($name in $case.Checks.Keys) { [System.IO.File]::WriteAllText((Join-Path $checksDir $name), $case.Checks[$name], (New-Object System.Text.UTF8Encoding($false))) }
                            # Ticket 3.22: the gate script of the case: the table of the pure checks (key Pure; default none), the whole text (GateText) or no file (NoGate).
                            if (-not $case.ContainsKey('NoGate')) {
                                $gateRows = @(if ($case.ContainsKey('Pure')) { foreach ($pure in $case.Pure) { ('    [pscustomobject]@{{ Check = ''{0}''; Args = '''' }}' -f $pure) } })
                                $gateText = if ($case.ContainsKey('GateText')) { $case.GateText } else { '$pureCheckTable = @(' + "`r`n" + (($gateRows) -join "`r`n") + "`r`n" + ')' }
                                [System.IO.File]::WriteAllText((Join-Path $checksDir 'run-gates.ps1'), $gateText, (New-Object System.Text.UTF8Encoding($false)))
                            }
                            if ($case.ContainsKey('MissingTools')) { $checksDir = Join-Path $folder 'missing' }
                            # Ticket 3.20: the tests folder of the case (always made); Sources = the C# files in it (path with `/` -> text); MissingTests = a folder that is not there.
                            $testsDir = Join-Path $folder 'tests'
                            [void](New-Item -ItemType Directory -Path $testsDir -Force)
                            if ($case.ContainsKey('Sources')) {
                                foreach ($relative in $case.Sources.Keys) {
                                    $sourceFile = Join-Path $testsDir ($relative.Replace('/', [string][System.IO.Path]::DirectorySeparatorChar))
                                    [void](New-Item -ItemType Directory -Path (Split-Path -Parent $sourceFile) -Force)
                                    [System.IO.File]::WriteAllText($sourceFile, $case.Sources[$relative], (New-Object System.Text.UTF8Encoding($false)))
                                }
                            }
                            if ($case.ContainsKey('MissingTests')) { $testsDir = Join-Path $folder 'missing-tests' }
                        }
                    }
                    # Ticket 3.5: the inventory of the case: the text of the two files (Inventory; a key that is not there is a file that is not there), or the one that the map has
                    # (before Change), changed by InvChange.
                    $inventoryDir = Join-Path $folder 'inventory'
                    [void](New-Item -ItemType Directory -Path $inventoryDir -Force)
                    $utf8 = New-Object System.Text.UTF8Encoding($false)
                    if ($case.ContainsKey('Inventory')) {
                        # Ticket 3.6: the key is the name of a file without .jsonl (dotnet, cases, vitest, vitest-edge, node); a key that is not there is a file that is not there.
                        foreach ($key in $case.Inventory.Keys) { [System.IO.File]::WriteAllText((Join-Path $inventoryDir ($key + '.jsonl')), $case.Inventory[$key], $utf8) }
                    }
                    else {
                        $state = New-InventoryFromMap -MapText $inventoryText
                        if ($case.ContainsKey('InvChange')) { & $case.InvChange $state }
                        foreach ($pair in @(@('dotnet.jsonl', $state.Dotnet), @('cases.jsonl', $state.Cases), @('vitest.jsonl', $state.Vitest), @('vitest-edge.jsonl', $state.VitestEdge), @('node.jsonl', $state.Node))) {
                            # No @() around the list: it throws "Argument types do not match" on a List[object] of ordered dictionaries.
                            $records = @(foreach ($record in $pair[1]) { ConvertTo-Json -InputObject $record -Compress })
                            [System.IO.File]::WriteAllText((Join-Path $inventoryDir $pair[0]), $(if ($records.Count -gt 0) { ($records -join "`n") + "`n" } else { '' }), $utf8)
                        }
                        # RemoveFiles = the files of the inventory that the case takes away (the runner then has no inventory).
                        if ($case.ContainsKey('RemoveFiles')) { foreach ($removed in $case.RemoveFiles) { Remove-Item -LiteralPath (Join-Path $inventoryDir $removed) -Force } }
                    }
                    $report = Get-CoverageMapReport -MapFile $mapFile -ChecksDir $checksDir -InventoryDir $inventoryDir -TestsDir $testsDir
                }
            }
            catch { $problems.Add('the case did not run: ' + $_.Exception.Message) }
            if ($null -ne $report) {
                $code = if ($report.Problems -eq 0) { 0 } else { 1 }
                if ($code -ne $case.Code) { $problems.Add(('expected exit {0}, got {1}' -f $case.Code, $code)) }
                $last = $report.Lines[$report.Lines.Count - 1]
                if ($code -eq 0 -and $last -cne 'MAPTEST PASS') { $problems.Add('the last line is not MAPTEST PASS') }
                if ($code -ne 0 -and $last -cnotmatch '^MAPTEST FAIL: [0-9]+ problems$') { $problems.Add('the last line is not MAPTEST FAIL: <n> problems') }
                # Text is the text that each line of Fail has; TextOf (ticket 3.22) gives the text of the line of one place.
                if ($case.ContainsKey('Fail')) {
                    foreach ($where in $case.Fail) {
                        $wantText = ''
                        if ($case.ContainsKey('TextOf') -and $case.TextOf.ContainsKey($where)) { $wantText = $case.TextOf[$where] }
                        elseif ($case.ContainsKey('Text')) { $wantText = $case.Text }
                        if (@($report.Lines | Where-Object { $_.StartsWith('FAIL ' + $where + ': ', [System.StringComparison]::Ordinal) -and $_.Contains($wantText) }).Count -eq 0) { $problems.Add(('missing a line "FAIL {0}: ...{1}"' -f $where, $wantText)) }
                    }
                }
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
exit (Invoke-CoverageMapTest -MapFile $MapPath -ChecksDir $ToolsDir -InventoryDir $InventoryDir -TestsDir $TestsDir)
