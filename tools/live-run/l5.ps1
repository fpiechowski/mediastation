if ($MyInvocation.InvocationName -ne '.') { throw 'l5.ps1 is dot-sourced by tools/live-run.ps1; run that script.' }

# The L5 part of tools/live-run.ps1 (ticket 6.15, AD-22, "L5" and "Inwentarz bramki"): the result of the items `desktop:` of the coverage map. L5 has two sources. The class items
# `desktop:<className>` (a test class with the trait Category=Desktop) are judged from the rows of the TRX files of `dotnet test MediaStation.slnx --filter "Category=Desktop"`, in the form of the runner of global.json (Microsoft.Testing.Platform, ticket 6.24): `--report-xunit-trx --results-directory <dir> --results-directory-layout per-module`, the same TRX options as the step `dotnet-test` of the gate (`--logger trx` is not an option of that runner). The case items
# `desktop:check-checks-module#<case>` are judged from the `CASE` lines of `tools/check-checks-module.ps1 -DesktopOnly`. The functions here run no process, except Read-LiveRunTrx (it reads
# files) and Get-LiveRunDefaultL5Invoker (the real call, which no test runs), so `tools/live-run.ps1 -SelfTest` runs every rule on a fake TRX and on fake `CASE` lines.
#
# The rules, from AD-20 and AD-22:
#   - An L5 call never waits for a `STEP` line and never reads the exit code of its command: only the TRX files and the `CASE` lines judge an item. The rules of L7 (Get-LiveRunStepVerdict) do not change.
#   - The safe direction (AD-22): a state with no full proof is `could-not-run` or `fail`, never `pass`: no TRX file, a file that is not XML, a class with no row, a result with no TestMethod, a case with no line.
#   - The name of a test comes from the element TestMethod of its UnitTest (`className` and `name`), not from the attribute testName of the result (a theory has one name for all its rows).
#   - Reasons of this file (none of them is a reason of a `STEP` line, so none is in $script:StepReasons of the module): `no-test` (could-not-run: the item has no test or case result; a defect of the map,
#     the filter or the build, not a state of the machine, so the Lead does not retry it), `skipped` (could-not-run: a skipped test or a `CASE SKIP` line, AD-20), `no-map-item` (fail: a class that ran
#     with no item in the map, DW-442) and `bad-run` (fail: the `run` of an item is not the source that this script runs).
#   - The row outcome `NotRunnable` (an `Explicit` test that was not selected, DW-301) is left out of the judgment of a class and counted in the evidence; a class with only such rows is `no-test`.
#   - More than one skipped row of a class with the text DW-310 or DW-311 (the reason of a foreground skip) is `fail` (AD-20, DW-347); one skipped row is `could-not-run skipped`.
#   - The TRX options of the call are the TRX options of the step `dotnet-test` of tools/run-gates.ps1 (ticket 6.24): Get-LiveRunL5TrxOptionProblems compares them, the gate read from its syntax tree.
#     Get-LiveRunL5ProbeProblems judges the output of a real call of that command shape on an empty filter (the case l5-dotnet-real-command-runs-under-mtp of the self-test).
#   - -BreakRule (test only): `no-test` (an item with no result gets `pass`), `no-map-item` (a class with no item is not reported), `theory-row` (only the first row of each test counts).

$script:LiveRunL5DotnetRun = 'dotnet test MediaStation.slnx --filter "Category=Desktop"'
$script:LiveRunL5CasesRun = 'tools/check-checks-module.ps1 -DesktopOnly'
$script:LiveRunL5CasesCheck = 'check-checks-module'

function Get-LiveRunL5Kind {
    # Pure. The source of an item: `dotnet` for `desktop:<className>`, `cases` for `desktop:check-checks-module#<case>`, `none` for `desktop:check-<other>#<case>` (no L5 source), '' for an item that is not `desktop:`.
    param($Item)
    $id = [string]$Item.id
    if (-not $id.StartsWith('desktop:', [StringComparison]::Ordinal)) { return '' }
    $rest = $id.Substring('desktop:'.Length)
    $hash = $rest.IndexOf('#')
    if ($hash -lt 0) { return 'dotnet' }
    if ($rest.Substring(0, $hash) -ceq $script:LiveRunL5CasesCheck) { return 'cases' }
    return 'none'
}

function Get-LiveRunL5ExpectedRun {
    # Pure. The `run` that an item of the kind must have (AD-22: `run` tells how a person runs the source of the item). The script never parses it: the call of L5 is fixed in Get-LiveRunL5Command.
    param([string]$Kind)
    switch -CaseSensitive ($Kind) {
        'dotnet' { return $script:LiveRunL5DotnetRun }
        'cases' { return $script:LiveRunL5CasesRun }
        default { return '' }
    }
}

function Get-LiveRunL5Name {
    # Pure. The part of the id after `desktop:` (the class name) or after `#` (the case name).
    param($Item)
    $rest = ([string]$Item.id).Substring('desktop:'.Length)
    $hash = $rest.IndexOf('#')
    if ($hash -ge 0) { return $rest.Substring($hash + 1) }
    return $rest
}

function Get-LiveRunL5Command {
    # Pure. The command of an L5 call: `dotnet` with the TRX report of Microsoft.Testing.Platform for -Kind dotnet, the form of the step `dotnet-test` of the gate (the files go to -OutDir, one folder for each test module: <OutDir>\<module>\<tfm>_<arch>\), Windows PowerShell 5.1 with -DesktopOnly for -Kind cases. 5.1 on purpose, whatever the edition
    # of this script (ticket 6.15, Design Notes 2). Returns Path, Arguments and Text (for the log).
    param([string]$Kind, [string]$Root, [string]$OutDir, [string]$SystemRoot)
    if ($Kind -ceq 'dotnet') {
        $path = 'dotnet'
        $arguments = @('test', (Join-Path $Root 'MediaStation.slnx'), '--filter', 'Category=Desktop', '--report-xunit-trx', '--results-directory', $OutDir, '--results-directory-layout', 'per-module')
    }
    elseif ($Kind -ceq 'cases') {
        $path = Join-Path $SystemRoot 'System32\WindowsPowerShell\v1.0\powershell.exe'
        $arguments = @('-NoProfile', '-NonInteractive', '-ExecutionPolicy', 'Bypass', '-File', (Join-Path $Root 'tools\check-checks-module.ps1'), '-DesktopOnly')
    }
    else { throw "live-run: no L5 command for the kind '$Kind'" }
    $shown = foreach ($argument in $arguments) { if ($argument -match '\s') { '"' + $argument + '"' } else { $argument } }
    return [pscustomobject]@{ Path = $path; Arguments = [string[]]$arguments; Text = (@($path) + @($shown)) -join ' ' }
}

function Split-LiveRunCommandText {
    # Pure (ticket 6.24). Splits the text of the arguments of a command at the spaces outside double quotes and takes the quotes off (`"{trx}"` is `{trx}`).
    param([string]$Text)
    $parts = New-Object System.Collections.Generic.List[string]
    $current = New-Object System.Text.StringBuilder
    $quoted = $false
    $started = $false
    foreach ($char in $Text.ToCharArray()) {
        if ($char -eq [char]'"') { $quoted = -not $quoted; $started = $true; continue }
        if ($char -eq [char]' ' -and -not $quoted) {
            if ($started) { $parts.Add($current.ToString()); [void]$current.Clear(); $started = $false }
            continue
        }
        [void]$current.Append($char)
        $started = $true
    }
    if ($started) { $parts.Add($current.ToString()) }
    return ,[string[]]$parts.ToArray()
}

function Get-LiveRunGateDotnetTestArguments {
    # The arguments of the step `dotnet-test` of the gate script -Path (the file is parsed, not run): the table of that step is a hashtable with `Name = 'dotnet-test'`, and its `Args` text is split into arguments with
    # the quotes taken off (Split-LiveRunCommandText). $null when the file has no such step; an empty list when the step has no Args text (ticket 6.24, the rule of the TRX options of L5).
    param([string]$Path)
    $tokens = $null
    $errors = $null
    $tree = [System.Management.Automation.Language.Parser]::ParseFile($Path, [ref]$tokens, [ref]$errors)
    if ($null -eq $tree) { return $null }
    $stringFinder = { param($node) $node -is [System.Management.Automation.Language.StringConstantExpressionAst] }
    foreach ($table in @($tree.FindAll({ param($node) $node -is [System.Management.Automation.Language.HashtableAst] }, $true))) {
        $isStep = $false
        $argumentText = $null
        foreach ($pair in $table.KeyValuePairs) {
            if ($pair.Item1 -isnot [System.Management.Automation.Language.StringConstantExpressionAst]) { continue }
            $value = $pair.Item2.Find($stringFinder, $true)
            if ($null -eq $value) { continue }
            if ($pair.Item1.Value -ceq 'Name' -and $value.Value -ceq 'dotnet-test') { $isStep = $true }
            if ($pair.Item1.Value -ceq 'Args') { $argumentText = [string]$value.Value }
        }
        if (-not $isStep) { continue }
        if ($null -eq $argumentText) { return ,[string[]]@() }
        $split = Split-LiveRunCommandText -Text $argumentText
        return ,[string[]]$split
    }
    return $null
}

function Get-LiveRunTrxReportOptions {
    # Pure (ticket 6.24). The options of a `dotnet test` call that decide where the TRX files go and how: every `--report-*` option, `--logger`, `--results-directory` and `--results-directory-layout`, each with its value
    # (the value of `--results-directory` is replaced by `<dir>`: the folder differs in each call). A sorted list of texts (ordinal), such as `--report-xunit-trx`, `--results-directory <dir>`, `--results-directory-layout per-module`.
    param([string[]]$Arguments = @())
    $options = New-Object System.Collections.Generic.List[string]
    $list = @($Arguments)
    for ($i = 0; $i -lt $list.Count; $i++) {
        $argument = [string]$list[$i]
        $valued = @('--logger', '--results-directory', '--results-directory-layout') -ccontains $argument
        if (-not $valued -and -not $argument.StartsWith('--report-', [StringComparison]::Ordinal)) { continue }
        $value = ''
        if ($i + 1 -lt $list.Count -and -not ([string]$list[$i + 1]).StartsWith('--', [StringComparison]::Ordinal)) {
            $value = [string]$list[$i + 1]
            $i++
            if ($argument -ceq '--results-directory') { $value = '<dir>' }
        }
        if ($value.Length -gt 0) { $options.Add("$argument $value") } else { $options.Add($argument) }
    }
    $sorted = [string[]]$options.ToArray()
    [Array]::Sort($sorted, [System.StringComparer]::Ordinal)
    return ,$sorted
}

function Get-LiveRunL5TrxOptionProblems {
    # Pure (ticket 6.24). The problems of the TRX options of the L5 `dotnet` call (-L5Arguments) against the step `dotnet-test` of the gate (-GateArguments, from Get-LiveRunGateDotnetTestArguments; $null is a gate with no
    # such step). Each side must have `--report-xunit-trx`, `--results-directory <dir>` and `--results-directory-layout per-module` and no `--logger` (the runner of global.json is Microsoft.Testing.Platform, which
    # has no such option: exit code 5, "Handshake failure", no TRX file). Then the two lists must be equal. An empty list is no problem.
    param($GateArguments, [string[]]$L5Arguments = @())
    $problems = New-Object System.Collections.Generic.List[string]
    $required = @('--report-xunit-trx', '--results-directory <dir>', '--results-directory-layout per-module')
    $sides = @(@{ Name = 'gate dotnet-test'; Arguments = $GateArguments }, @{ Name = 'L5 dotnet'; Arguments = $L5Arguments })
    $lists = @()
    foreach ($side in $sides) {
        if ($null -eq $side.Arguments) { $problems.Add("$($side.Name): the step dotnet-test is not in tools/run-gates.ps1"); continue }
        $options = [string[]](Get-LiveRunTrxReportOptions -Arguments @($side.Arguments))
        $lists += ,@($options)
        foreach ($need in $required) {
            if ($options -cnotcontains $need) { $problems.Add("$($side.Name): the TRX options [$($options -join ', ')] have no '$need'") }
        }
        if (@($options | Where-Object { $_ -clike '--logger*' }).Count -gt 0) { $problems.Add("$($side.Name): --logger is not an option of Microsoft.Testing.Platform (global.json test.runner)") }
    }
    if ($lists.Count -eq 2 -and (($lists[0] -join "`n") -cne ($lists[1] -join "`n"))) { $problems.Add("the TRX options differ: gate [$($lists[0] -join ', ')], L5 [$($lists[1] -join ', ')]") }
    return $problems.ToArray()
}

function Get-LiveRunL5ProbeProblems {
    # Pure (ticket 6.24). The problems of a real call of the L5 command shape on an empty filter (`--no-build`, a filter that selects no test), from its exit code and its output lines: the exit code must be 8 (the runner
    # ran no test) or 0; a line with "Handshake failure" (the runner did not know an option) is a problem; so is a line that starts with `live-run:` (the process was stopped, timed out or did not start).
    param([int]$ExitCode, [string[]]$Lines = @())
    $problems = New-Object System.Collections.Generic.List[string]
    if ($ExitCode -ne 8 -and $ExitCode -ne 0) { $problems.Add("exit code $ExitCode, expected 8 (zero tests) or 0") }
    foreach ($line in @($Lines)) {
        if (([string]$line).Contains('Handshake failure')) { $problems.Add("the runner reports a handshake failure: $line"); break }
    }
    foreach ($line in @($Lines)) {
        if (([string]$line).StartsWith('live-run:', [StringComparison]::Ordinal)) { $problems.Add("the call did not end by itself: $line"); break }
    }
    return $problems.ToArray()
}

function Get-LiveRunDefaultL5Invoker {
    # The real seam of an L5 call (ticket 6.17): runs the command of the call (Get-LiveRunL5Command, carried by -Invocation.Command) with Invoke-LiveRunProcess of tools/live-run/start.ps1, in the folder -Root
    # (the worktree of the run), with the time limit -TimeoutMinutes and the stop at real input (-InputWatch, the watch of the hook: Peek), and returns its output lines (stdout, stderr, and the line
    # `live-run: ...` of a stop). The exit code is not returned: it never judges an item. Only Invoke-LiveRunStart passes it; no test calls it (a test of L5 gives a fake seam: no real `dotnet test`, no window).
    # The state is in $script:LiveRunL5States under an id (a closure would not see the functions of this script); the block is a plain call, like the seam of the lock.
    param([string]$Root, [double]$TimeoutMinutes = 30, $InputWatch = $null)
    $id = [Guid]::NewGuid().ToString('N')
    $script:LiveRunL5States[$id] = @{ Root = $Root; TimeoutMinutes = $TimeoutMinutes; InputWatch = $InputWatch }
    return [scriptblock]::Create("param(`$Invocation, [string]`$OutDir) Invoke-LiveRunL5Call -Id '$id' -Invocation `$Invocation")
}

function Get-LiveRunXmlChild {
    # The first child element of -Node with the local name -Name, or $null.
    param($Node, [string]$Name)
    if ($null -eq $Node) { return $null }
    foreach ($child in @($Node.ChildNodes)) { if ($child.NodeType -eq [System.Xml.XmlNodeType]::Element -and $child.LocalName -ceq $Name) { return $child } }
    return $null
}

function Read-LiveRunTrx {
    # Reads every *.trx file under -Folder (recursive, ordinal order of the paths; the layout per-module of the MTP runner is <Folder>\<module>\<tfm>_<arch>\<user>_<host>_<time>.trx). Returns Files (how many), Rows and Problems. A row is one UnitTestResult: Class and Method from the TestMethod of its
    # UnitTest (the id of the UnitTest is the testId of the result), Outcome, Message (the text of Output/ErrorInfo/Message, else of Output/StdOut: the reason of a skip). A file that is not XML, a result whose
    # testId has no TestMethod and a TestMethod with no className are Problems: the row of such a result does not exist, so a class cannot be `pass` from it (the safe direction).
    param([string]$Folder)
    $files = @()
    if (-not [string]::IsNullOrEmpty($Folder) -and (Test-Path -LiteralPath $Folder -PathType Container)) { $files = @(Get-ChildItem -LiteralPath $Folder -Filter '*.trx' -File -Recurse | Sort-Object -Property FullName) }
    $rows = New-Object System.Collections.Generic.List[object]
    $problems = New-Object System.Collections.Generic.List[string]
    foreach ($file in $files) {
        $doc = New-Object System.Xml.XmlDocument
        try {
            $settings = New-Object System.Xml.XmlReaderSettings
            $settings.DtdProcessing = [System.Xml.DtdProcessing]::Prohibit
            $settings.XmlResolver = $null
            $reader = [System.Xml.XmlReader]::Create($file.FullName, $settings)
            try { $doc.Load($reader) } finally { $reader.Dispose() }
        }
        catch { $problems.Add("$($file.Name) is not readable XML: $($_.Exception.Message)"); continue }
        $methods = New-Object 'System.Collections.Generic.Dictionary[string,object]' ([System.StringComparer]::Ordinal)
        foreach ($unit in @($doc.GetElementsByTagName('UnitTest'))) {
            $method = Get-LiveRunXmlChild -Node $unit -Name 'TestMethod'
            if ($null -ne $method) { $methods[$unit.GetAttribute('id')] = [pscustomobject]@{ Class = $method.GetAttribute('className'); Method = $method.GetAttribute('name') } }
        }
        foreach ($result in @($doc.GetElementsByTagName('UnitTestResult'))) {
            $testId = $result.GetAttribute('testId')
            $found = $null
            if (-not $methods.TryGetValue($testId, [ref]$found)) { $problems.Add(('{0}: the result "{1}" (testId {2}) has no TestMethod in TestDefinitions' -f $file.Name, $result.GetAttribute('testName'), $testId)); continue }
            if ([string]::IsNullOrEmpty($found.Class)) { $problems.Add(('{0}: the TestMethod "{1}" has no className' -f $file.Name, $found.Method)); continue }
            $output = Get-LiveRunXmlChild -Node $result -Name 'Output'
            $message = ''
            $errorInfo = Get-LiveRunXmlChild -Node $output -Name 'ErrorInfo'
            $text = Get-LiveRunXmlChild -Node $errorInfo -Name 'Message'
            if ($null -eq $text) { $text = Get-LiveRunXmlChild -Node $output -Name 'StdOut' }
            if ($null -ne $text) { $message = ([string]$text.InnerText -replace '\s+', ' ').Trim() }
            $rows.Add([pscustomobject]@{ Class = $found.Class; Method = $found.Method; Outcome = $result.GetAttribute('outcome'); Message = $message })
        }
    }
    return [pscustomobject]@{ Files = $files.Count; Rows = $rows.ToArray(); Problems = $problems.ToArray() }
}

function Get-LiveRunMissingVerdict {
    # Pure. The verdict of an item that has no result in its source: `could-not-run no-test`. -BreakRule no-test: `pass` (the wrong direction, to prove that the case of the rule turns red).
    param([string]$Evidence)
    if ($script:LiveRunBrokenRule -ceq 'no-test') { return (New-LiveRunVerdict -Result 'pass' -Evidence $Evidence) }
    return (New-LiveRunVerdict -Result 'could-not-run' -Reason 'no-test' -Evidence $Evidence)
}

function Get-LiveRunClassVerdict {
    # Pure. The verdict of ONE class from its rows (the rules of the matrix of ticket 6.15): any outcome other than Passed, NotExecuted and NotRunnable is `fail`; then two or more skipped rows with the
    # text DW-310 or DW-311 are `fail` (AD-20, DW-347); then a skipped row is `could-not-run skipped`; a class with no Passed row is `could-not-run no-test`; the rest is `pass`, but a problem of the TRX
    # (-Problems) turns a `pass` into `could-not-run no-test`. NotRunnable rows are left out and counted in the evidence.
    param([string]$Class, [object[]]$Rows = @(), [string[]]$Problems = @())
    if ($script:LiveRunBrokenRule -ceq 'theory-row') {
        # -BreakRule theory-row: only the first row of each test counts (a failed row of a theory is lost).
        $firsts = New-Object 'System.Collections.Generic.HashSet[string]' ([System.StringComparer]::Ordinal)
        $Rows = @($Rows | Where-Object { $firsts.Add($_.Class + '.' + $_.Method) })
    }
    $passed = @($Rows | Where-Object { $_.Outcome -ceq 'Passed' })
    $skipped = @($Rows | Where-Object { $_.Outcome -ceq 'NotExecuted' })
    $notRunnable = @($Rows | Where-Object { $_.Outcome -ceq 'NotRunnable' })
    $bad = @($Rows | Where-Object { @('Passed', 'NotExecuted', 'NotRunnable') -cnotcontains [string]$_.Outcome })
    $left = if ($notRunnable.Count -gt 0) { ", $($notRunnable.Count) NotRunnable left out" } else { '' }
    if ($bad.Count -gt 0) {
        $names = @($bad | ForEach-Object { "$($_.Class).$($_.Method) ($($_.Outcome))" } | Select-Object -Unique | Select-Object -First 3) -join '; '
        return (New-LiveRunVerdict -Result 'fail' -Evidence "TRX: $($bad.Count) of $($Rows.Count) row(s) not Passed: $names$left")
    }
    $foreground = @($skipped | Where-Object { $_.Message -cmatch '\bDW-31[01]\b' })
    if ($foreground.Count -ge 2) {
        return (New-LiveRunVerdict -Result 'fail' -Evidence "TRX: $($foreground.Count) skipped row(s) with a foreground reason (DW-310 or DW-311), more than one skip is a fail (AD-20, DW-347)$left")
    }
    if ($skipped.Count -gt 0) {
        $reason = [string]$skipped[0].Message
        if ($reason.Length -gt 200) { $reason = $reason.Substring(0, 200) }
        return (New-LiveRunVerdict -Result 'could-not-run' -Reason 'skipped' -Evidence "TRX: $($skipped.Count) row(s) NotExecuted, the first: $($skipped[0].Class).$($skipped[0].Method): $reason$left")
    }
    if ($passed.Count -eq 0) { return (New-LiveRunVerdict -Result 'could-not-run' -Reason 'no-test' -Evidence "TRX: no row Passed in $($Rows.Count) row(s)$left") }
    if (@($Problems).Count -gt 0) { return (New-LiveRunVerdict -Result 'could-not-run' -Reason 'no-test' -Evidence "TRX: $($passed.Count) row(s) Passed, but the TRX has a problem: $(@($Problems)[0])$left") }
    return (New-LiveRunVerdict -Result 'pass' -Evidence "TRX: $($passed.Count) row(s) Passed$left")
}

function Get-LiveRunDesktopClassVerdicts {
    # Pure. The verdict of each class that has a row. Returns ByClass (class -> verdict, ordinal) and Classes (the names, in ordinal order). A class with no row is not here: the caller judges it
    # (Get-LiveRunMissingVerdict). -Problems and -Files come from Read-LiveRunTrx.
    param([object[]]$Rows = @(), [string[]]$Problems = @(), [int]$Files = 0)
    $groups = New-Object 'System.Collections.Generic.Dictionary[string,object]' ([System.StringComparer]::Ordinal)
    foreach ($row in $Rows) {
        $list = $null
        if (-not $groups.TryGetValue([string]$row.Class, [ref]$list)) { $list = New-Object System.Collections.Generic.List[object]; $groups.Add([string]$row.Class, $list) }
        $list.Add($row)
    }
    $byClass = New-Object 'System.Collections.Generic.Dictionary[string,object]' ([System.StringComparer]::Ordinal)
    foreach ($class in $groups.Keys) { $byClass[$class] = Get-LiveRunClassVerdict -Class $class -Rows $groups[$class].ToArray() -Problems $Problems }
    $names = [string[]]@($groups.Keys)
    [Array]::Sort($names, [System.StringComparer]::Ordinal)
    return [pscustomobject]@{ ByClass = $byClass; Classes = $names }
}

function ConvertFrom-LiveRunCaseLines {
    # Pure. The `CASE` lines of a run of `check-checks-module.ps1 -DesktopOnly` (the form of Write-CaseResult: `CASE PASS|FAIL <case>`, `CASE SKIP <case>: <reason>`). A line of detail (4 spaces in front) is
    # not read. Returns Cases (case -> { Result PASS|FAIL|SKIP; Reason; Line; Count }), BadLines (a line that starts with `CASE ` and is not of that form or has a bad name; it makes no row) and Last (the last
    # line that starts with `FAILED:` or `DESKTOPONLY`, or '').
    param([string[]]$Lines = @())
    $cases = New-Object 'System.Collections.Generic.Dictionary[string,object]' ([System.StringComparer]::Ordinal)
    $badLines = New-Object System.Collections.Generic.List[string]
    $last = ''
    foreach ($raw in $Lines) {
        $line = [string]$raw
        if ($line.StartsWith('FAILED:', [StringComparison]::Ordinal) -or $line.StartsWith('DESKTOPONLY', [StringComparison]::Ordinal)) { $last = $line }
        if (-not $line.StartsWith('CASE ', [StringComparison]::Ordinal)) { continue }
        $result = ''
        $name = ''
        $reason = ''
        $match = [regex]::Match($line, '^CASE (PASS|FAIL) (\S(?:.*\S)?)\z')
        if ($match.Success) { $result = $match.Groups[1].Value; $name = $match.Groups[2].Value }
        else {
            $skip = [regex]::Match($line, '^CASE SKIP (\S(?:.*\S)?): ([^:\s](?:[^:\r\n]*[^:\s])?)\z')
            if ($skip.Success) { $result = 'SKIP'; $name = $skip.Groups[1].Value; $reason = $skip.Groups[2].Value }
        }
        # The form of the name is the one of Get-CaseFieldProblems of the module (not exported): no white space at its ends, no line break.
        if ($result.Length -eq 0 -or $name -cnotmatch '^\S(?:[^\r\n]*\S)?\z') { $badLines.Add($line); continue }
        $entry = $null
        if ($cases.TryGetValue($name, [ref]$entry)) { $entry.Count++ }
        else { $cases[$name] = [pscustomobject]@{ Result = $result; Reason = $reason; Line = $line; Count = 1 } }
    }
    return [pscustomobject]@{ Cases = $cases; BadLines = $badLines.ToArray(); Last = $last }
}

function Get-LiveRunCaseVerdict {
    # Pure. The verdict of ONE case from the parsed lines (ConvertFrom-LiveRunCaseLines). Two lines of one case are `fail` (the check printed it twice: the ledger of Write-CaseResult forbids it); a missing
    # case is `could-not-run no-test`, with the last `FAILED:` or `DESKTOPONLY` line and the first bad `CASE` line in the evidence when there are some.
    param([string]$Case, $Parsed)
    $entry = $null
    if (-not $Parsed.Cases.TryGetValue($Case, [ref]$entry)) {
        $evidence = "no CASE line for $Case"
        if ($Parsed.Last.Length -gt 0) { $evidence += " (last line: $($Parsed.Last))" }
        if ($Parsed.BadLines.Count -gt 0) { $evidence += " (bad CASE line: $($Parsed.BadLines[0]))" }
        return (Get-LiveRunMissingVerdict -Evidence $evidence)
    }
    if ($entry.Count -gt 1) { return (New-LiveRunVerdict -Result 'fail' -Evidence "the CASE line of $Case was printed twice ($($entry.Count) lines)") }
    if ($entry.Result -ceq 'PASS') { return (New-LiveRunVerdict -Result 'pass' -Evidence $entry.Line) }
    if ($entry.Result -ceq 'FAIL') { return (New-LiveRunVerdict -Result 'fail' -Evidence $entry.Line) }
    return (New-LiveRunVerdict -Result 'could-not-run' -Reason 'skipped' -Evidence $entry.Line)
}

function Get-LiveRunDesktopResults {
    # Pure. The result of each item `desktop:` of the map, in the order of the map, then one row for each class that ran with no item (`desktop:<class>`, MapStatus $null, `fail no-map-item`, DW-442), in ordinal
    # order. The rules, in this order for an item:
    #   - `desktop:check-<other>#<case>` has no L5 source: `fail bad-run`, evidence `no L5 source for check-<other>`.
    #   - a `run` that is not the one text of its source (Get-LiveRunL5ExpectedRun): `fail bad-run` (the map and this script must not drift apart silently).
    #   - the call of its source was stopped (-Stopped, key = the Slot of the call; ticket 6.11): `could-not-run <reason of the stop>`; no line is read.
    #   - a class: the verdict of its rows in the TRX (-Trx, from Read-LiveRunTrx; $null is no TRX file); a case: the verdict of its `CASE` line (-CaseLines; $null is no line).
    # -Plan holds the L5 calls (Kind `l5-dotnet` and `l5-cases`).
    param([object[]]$Items = @(), $Plan, $Trx = $null, [string[]]$CaseLines = $null, [System.Collections.IDictionary]$Stopped = $null)
    $calls = @{}
    foreach ($invocation in @($Plan.Invocations)) { if ($invocation.Kind -cne 'check') { $calls[[string]$invocation.L5Kind] = $invocation } }
    $classVerdicts = $null
    $trxFiles = 0
    $trxRows = 0
    $trxProblems = @()
    if ($null -ne $Trx) {
        $classVerdicts = Get-LiveRunDesktopClassVerdicts -Rows @($Trx.Rows) -Problems @($Trx.Problems) -Files ([int]$Trx.Files)
        $trxFiles = [int]$Trx.Files
        $trxRows = @($Trx.Rows).Count
        $trxProblems = @($Trx.Problems)
    }
    $parsed = ConvertFrom-LiveRunCaseLines -Lines @($CaseLines | Where-Object { $null -ne $_ })
    $results = New-Object System.Collections.Generic.List[object]
    $mapped = New-Object 'System.Collections.Generic.HashSet[string]' ([System.StringComparer]::Ordinal)
    $make = { param($Item, $Verdict) return [pscustomobject]@{ Id = [string]$Item.id; MapStatus = [string]$Item.status; Result = $Verdict.Result; Reason = $Verdict.Reason; Evidence = $Verdict.Evidence } }
    foreach ($item in $Items) {
        $kind = Get-LiveRunL5Kind -Item $item
        if ($kind.Length -eq 0) { continue }
        if ($kind -ceq 'dotnet') { [void]$mapped.Add((Get-LiveRunL5Name -Item $item)) }
        if ($kind -ceq 'none') {
            $id = [string]$item.id
            $check = $id.Substring('desktop:'.Length)
            $check = $check.Substring(0, $check.IndexOf('#'))
            $results.Add((& $make $item (New-LiveRunVerdict -Result 'fail' -Reason 'bad-run' -Evidence "no L5 source for $check")))
            continue
        }
        $expected = Get-LiveRunL5ExpectedRun -Kind $kind
        $texts = @(Get-LiveRunTexts -Item $item)
        if ($texts.Count -ne 1 -or $texts[0] -cne $expected) {
            $results.Add((& $make $item (New-LiveRunVerdict -Result 'fail' -Reason 'bad-run' -Evidence "run [$($texts -join ' | ')] is not the source of L5, expected [$expected]")))
            continue
        }
        $call = $calls[$kind]
        if ($null -eq $call) {
            $results.Add((& $make $item (New-LiveRunVerdict -Result 'could-not-run' -Reason 'no-test' -Evidence "${expected}: the plan has no L5 call for this source")))
            continue
        }
        if ($null -ne $Stopped -and $Stopped.Contains($call.Slot)) {
            $results.Add((& $make $item (New-LiveRunStoppedVerdict -Key $expected -Stop $Stopped[$call.Slot])))
            continue
        }
        if ($kind -ceq 'dotnet') {
            $class = Get-LiveRunL5Name -Item $item
            $verdict = $null
            if ($null -ne $classVerdicts -and $classVerdicts.ByClass.ContainsKey($class)) { $verdict = $classVerdicts.ByClass[$class] }
            elseif ($trxFiles -eq 0) { $verdict = Get-LiveRunMissingVerdict -Evidence 'no TRX file' }
            else {
                $evidence = "TRX: no row of this class ($trxFiles file(s), $trxRows row(s))"
                if ($trxProblems.Count -gt 0) { $evidence += "; the TRX has a problem: $($trxProblems[0])" }
                $verdict = Get-LiveRunMissingVerdict -Evidence $evidence
            }
            $results.Add((& $make $item $verdict))
        }
        else { $results.Add((& $make $item (Get-LiveRunCaseVerdict -Case (Get-LiveRunL5Name -Item $item) -Parsed $parsed))) }
    }
    # DW-442: a class that ran in the TRX with no item in the map. -BreakRule no-map-item leaves it out.
    if ($null -ne $classVerdicts -and $script:LiveRunBrokenRule -cne 'no-map-item' -and $calls.ContainsKey('dotnet') -and ($null -eq $Stopped -or -not $Stopped.Contains($calls['dotnet'].Slot))) {
        foreach ($class in $classVerdicts.Classes) {
            if ($mapped.Contains($class)) { continue }
            $results.Add([pscustomobject]@{ Id = "desktop:$class"; MapStatus = $null; Result = 'fail'; Reason = 'no-map-item'; Evidence = "TRX: the class $class ran with no item desktop:$class in the map (DW-442)" })
        }
    }
    return $results.ToArray()
}

function Join-LiveRunResults {
    # Pure. The results of the checks (Get-LiveRunItemResults) and of L5 (Get-LiveRunDesktopResults) in the order of the map; the rows of L5 that no item of the map names (`no-map-item`) go at the end, in their own order.
    # A result is taken by the id of its item; an item with no result in either list adds none.
    param([object[]]$Items = @(), [object[]]$Checks = @(), [object[]]$Desktop = @())
    $joined = New-Object System.Collections.Generic.List[object]
    $checkIndex = 0
    $desktopIndex = 0
    foreach ($item in $Items) {
        $id = [string]$item.id
        if ($id.StartsWith('desktop:', [StringComparison]::Ordinal)) {
            if ($desktopIndex -lt $Desktop.Count -and [string]$Desktop[$desktopIndex].Id -ceq $id) { $joined.Add($Desktop[$desktopIndex]); $desktopIndex++ }
        }
        elseif ($checkIndex -lt $Checks.Count -and [string]$Checks[$checkIndex].Id -ceq $id) { $joined.Add($Checks[$checkIndex]); $checkIndex++ }
    }
    for (; $desktopIndex -lt $Desktop.Count; $desktopIndex++) { $joined.Add($Desktop[$desktopIndex]) }
    for (; $checkIndex -lt $Checks.Count; $checkIndex++) { $joined.Add($Checks[$checkIndex]) }
    return $joined.ToArray()
}
