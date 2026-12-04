<#
.SYNOPSIS
    Tickets 2.4, 2.5 and 2.6 (AD-20): the one entry to the gate, levels L0-L2, the self-tests of the live checks and the pure checks. Runs the build and test steps, prints one report and exits 0 only when
    every step passes and no test was skipped. ci.yml and release.yml call it (tickets 8 and 9).

.DESCRIPTION
    The script takes the mutex `Local\MediaStation.Gate` (it waits when another gate run holds it) and runs these steps in this order, each one as a
    child process with its whole output in `<LogDir>\<step>.log` and a time limit (-StepTimeoutMinutes; past it the script stops the process tree of
    its own child and the step is a FAIL). Every step runs, whatever the verdict of the steps before it, so one run gives the whole picture:

      1. dotnet-test          dotnet test MediaStation.slnx --filter "Category!=Desktop" with xUnit TRX files in <LogDir>\trx (once)
      2. dotnet-list-desktop  the list of the tests that step 1 left out (the xUnit trait Desktop), from the test platform, never run
      3. npm-ci               npm ci, in web/
      4. npm-contracts        npm run contracts, in web/
      5. npm-typecheck        npm run typecheck, in web/
      6. npm-test             npm test, in web/
      7. selftests            tools/run-all-check-selftests.ps1 -OutputDir <LogDir>\selftests (ticket 2.5): the -SelfTest of every live check in
                              Windows PowerShell 5.1 and in pwsh 7, and node --test; the same PowerShell host as this script

      8. the pure checks (ticket 2.6): seven checks that start no window, no browser and no account, each one in Windows PowerShell 5.1 and in pwsh 7
                              (14 steps, named `<check> [5.1]` and `<check> [7]`, the log in <LogDir>\<check>-<5.1|7>.log): check-checks-module (with
                              -NoDesktop), check-run-entries, check-dpad-verdict, check-watch-keys-prompt, check-dpad-title-steps, check-dpad-login-step and
                              check-log-append. The table is $pureCheckTable. The children get the Machine and User PSModulePath (DW-182). A missing PowerShell
                              host is a FAIL of the step with the reason, and the gate goes on.
      9. coverage-map         tools/test-coverage-map.ps1 (ticket 3.3, AD-20, AD-22): the coverage map test, the last step of the gate. It reads
                              tools/coverage-map.json and the `$Steps` of the checks (no run of a check) and prints `MAP covered=<n> live-only=<n> gap=<n>`
                              before its verdict. A map problem is a FAIL of the step; `gap` items alone are not.

    The counts come from the TRX files, not from the console text: `dotnet test` exits 0 when tests are skipped (DW-347). passed = Passed;
    failed = Failed, Error, Timeout, Aborted and any other outcome; skipped = NotExecuted and NotRunnable. No TRX file or no result at all fails the step dotnet-test.
    desktopExcluded is the count in the last total line of step 2, in one of two forms: `Discovered <n> tests in <m> assemblies.` (a solution) or
    `Discovered <n> tests.` (one project); a line `Discovered <n> tests in assembly - <path> ...` is not a total. No total line fails step 2, and
    desktopExcluded=0 is a valid state (PASS).

    The -LogDir folder (ticket 3.1, DW-418): the script owns the whole folder. Under the mutex, before step 1, it makes the folder new, so no file of an earlier
    run reaches the counts: in a folder that has the marker file `.gate-logdir` (the script writes it) all contents except the marker are deleted, then the
    folder and the marker are made (the folder itself is kept). A folder
    without the marker that is not empty is not touched: the run prints `FAIL gate-logdir` with the reason and `GATE FAIL`, and no step runs. An empty folder
    without the marker is allowed. A file that cannot be deleted (it is held open) gives the same `FAIL gate-logdir` after 3 tries, and so does a folder that cannot
    be read or made (for example, the path is a file). A run that cannot take the mutex does not touch the folder.

    Step 7 (R10, DW-217): the runner prints the output of a self-test only for a FAIL, so the script makes <LogDir>\selftests new before step 1 (it is inside the
    folder that the script makes new) and the runner writes the output files of every run there. After the step the script reads `check-netflix-pause-5.1.out.txt` and `check-netflix-pause-7.out.txt`
    (and the `.err.txt` files): a missing `.out.txt` file fails the step, and so does the line `info: title id not applicable: node is not available` in any
    of them (the reason starts with `DW-217:` and names the file). The reasons add up: the exit code of the runner and the DW-217 problem are both in the
    report. The whole console of the runner (`PASS|FAIL <check> [5.1|7]`, `PASS|FAIL node --test`, `SELFTESTS ...`) is in <LogDir>\selftests.log.

    Step 8: check-checks-module with -NoDesktop leaves out 15 cases that need a desktop (the window, the screenshot and the Edge of fetch-interceptor-live)
    and prints one line `CASE SKIP <case>: -NoDesktop` for each and, last, `NODESKTOP excluded=<n>`. The script reads that last line from the log of each of the
    two runs: a run without the line is a FAIL of its step (a guard that finds nothing fails).

    Step 9 (ticket 3.3): the step coverage-map has the same time limit, log (<LogDir>\coverage-map.log), `PASS|FAIL` line and share in `GATE` as the other steps.
    Ticket 3.5: it runs with -InventoryDir <LogDir>\inventory, so it also checks that every test named in the map was executed and passed in this run.

    The inventory of the gate (ticket 3.5, AD-22, "Inventory of the gate"): the steps that have result files write what ran into <LogDir>\inventory (new for each run: the folder of the
    run is made new, see above). No step is added and no line of the report changes. Both files are UTF-8 without a BOM, one JSON object in each line, the keys in the order shown.
      dotnet.jsonl   written by the step dotnet-test from the TRX files: one record for each name `className.name` of a TestMethod (the id of the UnitTest is the testId of the result), as
                     {"runner":"dotnet","test":"<Namespace.Class.Method>","result":"PASS|FAIL|SKIP","rows":<n>}. A theory has many rows with one name: PASS when every row is Passed; FAIL when a row
                     has an outcome other than Passed, NotExecuted and NotRunnable; else SKIP. A result whose testId has no TestMethod is a FAIL of the step (the reason has `has no TestMethod`)
                     and no file is written.
      cases.jsonl    made by the step selftests (also empty: a missing file means that the step did not run) with the lines `CASE` of <LogDir>\selftests\check-*-<5.1|7>.out.txt, as
                     {"runner":"selftest","check":"<check>","edition":"5.1|7","case":"<case>","result":"PASS|FAIL|SKIP"}; each pure check appends the lines `CASE` of its log, with "runner":"check".
                     A SKIP record has the field "reason" after "result". A line that starts with `CASE ` but is not a line of Write-CaseResult, and a case that a log prints twice, are a FAIL of the
                     step that read the log (the step goes on, so does the gate).
    The step coverage-map reads these two files (tools/test-coverage-map.ps1 -InventoryDir). The runners vitest, vitest-edge and node have no file yet (ticket 3.6); the line `DOTNET ... skipped=<n>`
    is unchanged, and so is each other line of the report.

    Report: `PASS|FAIL <step> <s> s` after each step (for a FAIL the last 20 lines of its log, and for dotnet-test one `failed: <test>` line per
    failed test), then `DOTNET passed=<n> failed=<n> skipped=<n> desktopExcluded=<n>` (`n/a` for a value the script does not know), then
    `CHECKS runs=<n> failed=<n> desktopExcluded=<n>` (runs = the steps of the pure checks, failed = how many of them are a FAIL, desktopExcluded = the sum of the
    NODESKTOP counts of the two runs of check-checks-module, or `n/a` when one run has no count; it is not the number of the DOTNET line, which counts xUnit
    tests), then `MAP covered=<n> live-only=<n> gap=<n>` (the counts from the log of the step coverage-map, `n/a` for all three when the log has no such line; the
    step is a FAIL then), then `GATE PASS` or `GATE FAIL` as the last line. Exit code 0 = every step PASS, failed=0 and skipped=0; 1 = anything else.

    The script starts no app, no browser, no account and no live check (step 7 runs only the `-SelfTest` of the checks, through their runner; step 8 runs only the
    pure checks), and it never runs the tests of the Desktop trait. It always runs the whole
    set; it does not choose steps by the changed paths.

    -SelfTest runs this script as a child process for each case of the I/O matrix, on stub steps (no dotnet, no npm, no runner of the self-tests), with a mutex name and a log
    folder of its own per case (the cases logdir-* first put files in that folder), and checks the exit code and the lines of the result. It does not take the gate mutex.

.PARAMETER Ref
    A label of the run: the ticket or the commit (default `local`). It names the default log folder.

.PARAMETER LogDir
    The folder of the logs, the TRX files and the output files of the self-tests (default `%TEMP%\mediastation-briefs\<Ref>-gate\`). The script owns it: it deletes
    all contents of the folder at the start when the folder has the file `.gate-logdir`, and it makes the folder and that file again. It does not touch a folder that has no
    such file and is not empty (`FAIL gate-logdir`).

.PARAMETER StepTimeoutMinutes
    The time limit of one step (default 60; a fraction is allowed).

.PARAMETER MutexName
    The name of the gate mutex (default `Local\MediaStation.Gate`).

.PARAMETER MutexWaitMinutes
    How long to wait for the mutex (default 120; a fraction is allowed). Past it the run is `FAIL gate-mutex` and no step runs.

.PARAMETER SelfTest
    Run the cases of the I/O matrix on stub steps and print `PASS|FAIL selftest <case>` and `SELFTEST PASS|FAIL (<n> cases)`.

.PARAMETER StubCase
    For -SelfTest only: the name of the case whose fixtures the stub steps write. With it, the steps are short PowerShell processes, not dotnet and npm.

.EXAMPLE
    pwsh -NoProfile -File tools/run-gates.ps1 -Ref 2.4

.EXAMPLE
    powershell -NoProfile -ExecutionPolicy Bypass -File tools/run-gates.ps1 -SelfTest
#>
param(
    [string]$Ref = 'local',
    [string]$LogDir = '',
    [ValidateRange(0.01, 600)][double]$StepTimeoutMinutes = 60,
    [string]$MutexName = 'Local\MediaStation.Gate',
    [ValidateRange(0, 1440)][double]$MutexWaitMinutes = 120,
    [switch]$SelfTest,
    [string]$StubCase = ''
)

# Windows PowerShell 5.1 turns a line a native child writes to stderr into a terminating error under 'Stop', which would end this run and hide the other steps.
$ErrorActionPreference = 'Continue'
$invariant = [System.Globalization.CultureInfo]::InvariantCulture
$repoRoot = Split-Path -Parent $PSScriptRoot

# Step 7 (DW-217): the line that check-netflix-pause prints when node is not in PATH, and the check whose output files the gate reads.
$dw217Line = 'info: title id not applicable: node is not available'
$dw217Check = 'check-netflix-pause'

# Ticket 3.1 (DW-418, AD-20): the name of the marker file. The script owns the whole -LogDir folder, but it deletes only a folder that has this file.
$logDirMarker = '.gate-logdir'

# The steps, in this order. Tool is the program ('dotnet', 'npm', 'shell' = the PowerShell host of this script, or a stub), Dir is 'repo' or 'web',
# {trx} is the TRX folder, {tools} is <repo>\tools and {selftests} is the folder of the output files of the self-tests. The pure checks ($pureCheckTable) run after the row selftests,
# so the last row, coverage-map (ticket 3.3), is the last step of the gate.
$stepTable = @(
    [pscustomobject]@{ Name = 'dotnet-test'; Tool = 'dotnet'; Dir = 'repo'; Args = 'test MediaStation.slnx --filter "Category!=Desktop" --report-xunit-trx --results-directory "{trx}" --results-directory-layout per-module' }
    [pscustomobject]@{ Name = 'dotnet-list-desktop'; Tool = 'dotnet'; Dir = 'repo'; Args = 'test MediaStation.slnx --no-build --list-tests --filter "Category=Desktop" --ignore-exit-code 8' }
    [pscustomobject]@{ Name = 'npm-ci'; Tool = 'npm'; Dir = 'web'; Args = 'ci' }
    [pscustomobject]@{ Name = 'npm-contracts'; Tool = 'npm'; Dir = 'web'; Args = 'run contracts' }
    [pscustomobject]@{ Name = 'npm-typecheck'; Tool = 'npm'; Dir = 'web'; Args = 'run typecheck' }
    [pscustomobject]@{ Name = 'npm-test'; Tool = 'npm'; Dir = 'web'; Args = 'test' }
    [pscustomobject]@{ Name = 'selftests'; Tool = 'shell'; Dir = 'repo'; Args = '-NoProfile -NonInteractive -ExecutionPolicy Bypass -File "{tools}\run-all-check-selftests.ps1" -OutputDir "{selftests}"' }
    [pscustomobject]@{ Name = 'coverage-map'; Tool = 'shell'; Dir = 'repo'; Args = '-NoProfile -NonInteractive -ExecutionPolicy Bypass -File "{tools}\test-coverage-map.ps1" -InventoryDir "{inventory}"' }
)

# Ticket 3.5 (AD-22, "Inventory of the gate"): the forms of a CASE line. The same forms as Write-CaseResult of the module (ticket 3.4). The name of a case may have ': ',
# the reason of a SKIP has no colon, so a SKIP line is split at its last ': '.
$casePassFailPattern = '^CASE (PASS|FAIL) (\S(?:.*\S)?)\z'
$caseSkipPattern = '^CASE SKIP (\S(?:.*\S)?): ([^:\s](?:[^:\r\n]*[^:\s])?)\z'

# Ticket 2.6: the pure checks (no window, no browser, no account), each one run in Windows PowerShell 5.1 and in pwsh 7 after the step selftests. Check is the name of
# the script in tools without its extension; Args is what follows -File <script>. The script of the first row takes -NoDesktop: it leaves out its cases that need a desktop.
$pureCheckTable = @(
    [pscustomobject]@{ Check = 'check-checks-module'; Args = '-NoDesktop' }
    [pscustomobject]@{ Check = 'check-run-entries'; Args = '' }
    [pscustomobject]@{ Check = 'check-dpad-verdict'; Args = '' }
    [pscustomobject]@{ Check = 'check-watch-keys-prompt'; Args = '' }
    [pscustomobject]@{ Check = 'check-dpad-title-steps'; Args = '' }
    [pscustomobject]@{ Check = 'check-dpad-login-step'; Args = '' }
    [pscustomobject]@{ Check = 'check-log-append'; Args = '' }
)
# The check whose log the gate reads for the line `NODESKTOP excluded=<n>`.
$noDesktopCheck = 'check-checks-module'

function Format-Seconds { param([double]$Value) return $Value.ToString('0.0', $invariant) }

function Get-ShellPath {
    # The PowerShell host of this process: the stub steps and the self-test children run in the same edition as their parent.
    return (Get-Process -Id $PID).Path
}

function Stop-OwnTree {
    # Stops a process of this script and its descendants (children first). Only called with the pid of a child this script started.
    param([int]$RootPid)
    if ($RootPid -le 4) { return }
    $all = @(Get-CimInstance Win32_Process)
    $root = @($all | Where-Object { [int]$_.ProcessId -eq $RootPid }) | Select-Object -First 1
    if ($null -eq $root) { return }
    $ids = New-Object System.Collections.Generic.List[int]
    $created = @{}
    $ids.Add($RootPid)
    $created[$RootPid] = $root.CreationDate
    for ($i = 0; $i -lt $ids.Count; $i++) {
        # A process whose parent pid is in the tree but that started before that parent is not its child: the pid was reused after the real parent ended.
        foreach ($child in @($all | Where-Object { [int]$_.ParentProcessId -eq $ids[$i] -and $_.CreationDate -ge $created[$ids[$i]] })) {
            if (-not $ids.Contains([int]$child.ProcessId)) { $ids.Add([int]$child.ProcessId); $created[[int]$child.ProcessId] = $child.CreationDate }
        }
    }
    for ($i = $ids.Count - 1; $i -ge 0; $i--) { Stop-Process -Id $ids[$i] -Force -ErrorAction SilentlyContinue }
}

function Invoke-TimedChild {
    # One child process with its output in files of its own and a time limit. Returns the run: Started, Ok, Seconds, Code, TimedOut, StartError.
    param([string]$FilePath, [string]$ArgumentList, [string]$WorkingDirectory, [string]$OutPath, [string]$ErrPath, [double]$LimitMinutes)
    $watch = [System.Diagnostics.Stopwatch]::StartNew()
    $process = $null
    $startError = ''
    try {
        $process = Start-Process -FilePath $FilePath -ArgumentList $ArgumentList -WorkingDirectory $WorkingDirectory -NoNewWindow -PassThru -RedirectStandardOutput $OutPath -RedirectStandardError $ErrPath -ErrorAction Stop
    }
    catch {
        $startError = $_.Exception.Message
    }
    $timedOut = $false
    $code = $null
    if ($null -ne $process) {
        # Windows PowerShell 5.1 keeps no exit code of a process whose handle was not read while it ran.
        $handle = $process.Handle
        $timedOut = -not $process.WaitForExit([int]($LimitMinutes * 60 * 1000))
        if ($timedOut) { Stop-OwnTree -RootPid $process.Id; [void]$process.WaitForExit(10000) }
        $code = if ($timedOut) { -1 } else { $process.ExitCode }
    }
    $watch.Stop()
    $ok = (-not $timedOut) -and $null -ne $code -and $code -eq 0
    return [pscustomobject]@{ Started = ($null -ne $process); Ok = $ok; Seconds = $watch.Elapsed.TotalSeconds; Code = $code; TimedOut = $timedOut; StartError = $startError }
}

function Read-LogText {
    param([string]$Path)
    if (-not (Test-Path -LiteralPath $Path)) { return '' }
    return [System.IO.File]::ReadAllText($Path)
}

function Merge-StepLog {
    # The log of a step is its stdout, then its stderr, in one file.
    param([string]$OutPath, [string]$ErrPath, [string]$LogPath)
    $text = (Read-LogText -Path $OutPath) + (Read-LogText -Path $ErrPath)
    [System.IO.File]::WriteAllText($LogPath, $text, (New-Object System.Text.UTF8Encoding($false)))
    Remove-Item -LiteralPath $OutPath, $ErrPath -Force -ErrorAction SilentlyContinue
}

function Get-TrxCounts {
    # The counts of all *.trx files under a folder (recursive). Files = how many files, Results = how many results, Parsed = false when a file is not readable XML.
    # Ticket 3.5 (AD-22): Records = the lines of dotnet.jsonl, one for each name `className.name` of a TestMethod (a theory has one name for all its rows) and
    # Problems = the results whose testId has no TestMethod (a guard that finds nothing fails). Both come from the files that parse.
    param([string]$TrxDir)
    $files = @()
    if (Test-Path -LiteralPath $TrxDir) { $files = @(Get-ChildItem -LiteralPath $TrxDir -Filter '*.trx' -File -Recurse) }
    $passed = 0; $failed = 0; $skipped = 0; $parsed = $true
    $failedNames = New-Object System.Collections.Generic.List[string]
    $problems = New-Object System.Collections.Generic.List[string]
    $order = New-Object System.Collections.Generic.List[string]
    $byName = New-Object 'System.Collections.Generic.Dictionary[string,object]' ([System.StringComparer]::Ordinal)
    foreach ($file in $files) {
        try {
            $doc = New-Object System.Xml.XmlDocument
            $doc.Load($file.FullName)
            # The name of a test comes from the element TestMethod of its UnitTest (the id of the UnitTest is the testId of the result), not from the attribute testName of the result.
            $methods = New-Object 'System.Collections.Generic.Dictionary[string,string]' ([System.StringComparer]::Ordinal)
            foreach ($unit in @($doc.GetElementsByTagName('UnitTest'))) {
                foreach ($child in @($unit.ChildNodes)) {
                    if ($child.LocalName -eq 'TestMethod') { $methods[$unit.GetAttribute('id')] = $child.GetAttribute('className') + '.' + $child.GetAttribute('name'); break }
                }
            }
            foreach ($result in @($doc.GetElementsByTagName('UnitTestResult'))) {
                $outcome = $result.GetAttribute('outcome')
                switch ($outcome) {
                    'Passed' { $passed++ }
                    { $_ -in @('NotExecuted', 'NotRunnable') } { $skipped++ }
                    default { $failed++; $failedNames.Add($result.GetAttribute('testName')) }
                }
                $testId = $result.GetAttribute('testId')
                $name = ''
                if (-not $methods.TryGetValue($testId, [ref]$name)) { $problems.Add(('{0}: the result "{1}" (testId {2}) has no TestMethod in TestDefinitions' -f $file.Name, $result.GetAttribute('testName'), $testId)); continue }
                if (-not $byName.ContainsKey($name)) { $byName[$name] = [pscustomobject]@{ Rows = 0; Passed = 0; Bad = 0 }; $order.Add($name) }
                $entry = $byName[$name]
                $entry.Rows++
                if ($outcome -eq 'Passed') { $entry.Passed++ } elseif ($outcome -notin @('NotExecuted', 'NotRunnable')) { $entry.Bad++ }
            }
        }
        catch {
            $parsed = $false
        }
    }
    # PASS = every row is Passed; FAIL = a row has an outcome other than Passed, NotExecuted and NotRunnable; else SKIP.
    $records = New-Object System.Collections.Generic.List[string]
    foreach ($name in $order) {
        $entry = $byName[$name]
        $verdict = if ($entry.Bad -gt 0) { 'FAIL' } elseif ($entry.Passed -eq $entry.Rows) { 'PASS' } else { 'SKIP' }
        $records.Add((ConvertTo-Json -InputObject ([ordered]@{ runner = 'dotnet'; test = $name; result = $verdict; rows = $entry.Rows }) -Compress))
    }
    return [pscustomobject]@{ Files = $files.Count; Results = ($passed + $failed + $skipped); Passed = $passed; Failed = $failed; Skipped = $skipped; FailedNames = $failedNames.ToArray(); Parsed = $parsed; Records = $records.ToArray(); Problems = $problems.ToArray() }
}

function Get-CaseRecords {
    # Ticket 3.5 (AD-22): the records of cases.jsonl from the text of one output: one for each line `CASE ...` (a line that starts with `CASE ` but has not the form of
    # Write-CaseResult is a problem, and so is a name that is printed twice). Lines with other text, and the detail lines under a FAIL (they start with spaces), are left out.
    param([string]$Text, [string]$Runner, [string]$Check, [string]$Edition, [string]$Where)
    $records = New-Object System.Collections.Generic.List[string]
    $problems = New-Object System.Collections.Generic.List[string]
    $seen = New-Object 'System.Collections.Generic.HashSet[string]' ([System.StringComparer]::Ordinal)
    $number = 0
    foreach ($raw in ($Text -split "`n")) {
        $number++
        $line = $raw.TrimEnd("`r")
        if (-not $line.StartsWith('CASE ', [System.StringComparison]::Ordinal)) { continue }
        $reason = ''
        if ($line -cmatch $casePassFailPattern) { $result = $Matches[1]; $name = $Matches[2] }
        elseif ($line -cmatch $caseSkipPattern) { $result = 'SKIP'; $name = $Matches[1]; $reason = $Matches[2] }
        else {
            $shown = if ($line.Length -gt 60) { $line.Substring(0, 60) + '...' } else { $line }
            $problems.Add(('{0} line {1}: "{2}" is not a CASE line of the form "CASE PASS|FAIL <case>" or "CASE SKIP <case>: <reason>"' -f $Where, $number, $shown))
            continue
        }
        if (-not $seen.Add($name)) { $problems.Add(('{0} line {1}: the case "{2}" is printed twice' -f $Where, $number, $name)); continue }
        $record = [ordered]@{ runner = $Runner; check = $Check; edition = $Edition; case = $name; result = $result }
        if ($result -ceq 'SKIP') { $record['reason'] = $reason }
        $records.Add((ConvertTo-Json -InputObject $record -Compress))
    }
    return [pscustomobject]@{ Records = $records.ToArray(); Problems = $problems.ToArray() }
}

function Write-InventoryFile {
    # Ticket 3.5: the lines of one inventory file, UTF-8 without a BOM, one record in each line and a line feed after the last one. -Append adds to the file.
    # Returns '' or the reason it failed (the caller makes the step a FAIL; the gate goes on).
    param([string]$Path, [string[]]$Lines, [switch]$Append)
    try {
        [void][System.IO.Directory]::CreateDirectory((Split-Path -Parent $Path))
        $text = if (@($Lines).Count -gt 0) { (@($Lines) -join "`n") + "`n" } else { '' }
        $encoding = New-Object System.Text.UTF8Encoding($false)
        if ($Append) { [System.IO.File]::AppendAllText($Path, $text, $encoding) } else { [System.IO.File]::WriteAllText($Path, $text, $encoding) }
    }
    catch { return ('could not write {0}: {1}' -f $Path, $_.Exception.Message) }
    return ''
}

function Join-Problems {
    # The reason of a step: the problems, at most 5 of them, and the count of the rest.
    param([string[]]$Problems)
    $shown = @($Problems | Select-Object -First 5)
    $text = $shown -join '; '
    if (@($Problems).Count -gt 5) { $text += ('; and {0} more' -f (@($Problems).Count - 5)) }
    return $text
}

function Get-DiscoveredCount {
    # The count of the last total line of a log, or $null when there is none (read from the whole text: the console breaks long lines).
    # A total line is `Discovered <n> test(s) in <m> assembly|assemblies.` (a solution) or `Discovered <n> test(s).` (one project);
    # `Discovered <n> tests in assembly - <path> ...` is the line of one assembly, not a total.
    param([string]$Text)
    $found = @([regex]::Matches($Text, 'Discovered\s+(\d+)\s+tests?(?:\s+in\s+\d+\s+assembl(?:y|ies))?\.'))
    if ($found.Count -eq 0) { return $null }
    return [int]$found[$found.Count - 1].Groups[1].Value
}

function Get-NoDesktopCount {
    # The count of the last line `NODESKTOP excluded=<n>` of a log, or $null when there is none.
    param([string]$Text)
    $found = @([regex]::Matches($Text, '(?m)^NODESKTOP excluded=(\d+)[ \t\r]*$'))
    if ($found.Count -eq 0) { return $null }
    return [int]$found[$found.Count - 1].Groups[1].Value
}

function Get-MapCounts {
    # Ticket 3.3: the counts of the last line `MAP covered=<n> live-only=<n> gap=<n>` of the log of the step coverage-map, or $null when there is none.
    param([string]$Text)
    $found = @([regex]::Matches($Text, '(?m)^MAP covered=(\d+) live-only=(\d+) gap=(\d+)[ \t\r]*$'))
    if ($found.Count -eq 0) { return $null }
    $last = $found[$found.Count - 1]
    return [pscustomobject]@{ Covered = [int]$last.Groups[1].Value; LiveOnly = [int]$last.Groups[2].Value; Gap = [int]$last.Groups[3].Value }
}

function ConvertTo-StubArguments {
    # The arguments of a PowerShell child that runs a script text (encoded, so no quote of the text can break the command line).
    param([string]$ScriptText)
    $encoded = [Convert]::ToBase64String([System.Text.Encoding]::Unicode.GetBytes($ScriptText))
    return '-NoProfile -NonInteractive -ExecutionPolicy Bypass -EncodedCommand ' + $encoded
}

function Get-StubScript {
    # What a stub step does: writes the fixture of the case (TRX files, the list lines or the pause output files) and ends with the code of the case.
    param([string]$Step, [string]$Case, [string]$TrxDir, [string]$SelfTestsDir)
    $code = 0
    $text = "Write-Output 'stub $Step ($Case)'"
    if ($Step -eq 'dotnet-test') {
        $files = @(switch ($Case) {
            'skipped' { @(, @('ModA', 'Passed', 'Passed', 'NotExecuted')) }
            'not-runnable' { @(, @('ModA', 'Passed', 'Passed', 'NotRunnable')) }
            'failed-test' { $code = 2; @(, @('ModA', 'Passed', 'Passed', 'Failed')) }
            'no-trx' { @() }
            'two-trx' { @(@('ModA', 'Passed', 'Passed'), @('ModB', 'Passed', 'Passed')) }
            # Ticket 2.14: the exit code of the stub is 0 in these cases, so the FAIL comes from the outcome in the TRX file only.
            'trx-error' { @(, @('ModA', 'Passed', 'Passed', 'Error')) }
            'trx-timeout' { @(, @('ModA', 'Passed', 'Passed', 'Timeout')) }
            'trx-aborted' { @(, @('ModA', 'Passed', 'Passed', 'Aborted')) }
            # A good file and a file whose text is not XML (the marker 'bad-xml' in place of the results).
            'bad-trx' { @(@('ModA', 'Passed', 'Passed', 'Passed'), @('ModB', 'bad-xml')) }
            # Ticket 3.5: the third result has a testId that is not in TestDefinitions (the marker Passed:nodef: outcome Passed, no UnitTest).
            'trx-no-testmethod' { @(, @('ModA', 'Passed', 'Passed', 'Passed:nodef')) }
            default { @(, @('ModA', 'Passed', 'Passed', 'Passed')) }
        })
        foreach ($file in $files) {
            $dir = Join-Path $TrxDir ($file[0] + '\net10.0_x64')
            $results = ''
            $definitions = ''
            for ($i = 1; $i -lt $file.Count; $i++) {
                # Ticket 3.5: every result has a testId and, except for the marker nodef, a UnitTest with a TestMethod (the name of a test in the inventory is className.name).
                # The case failed-test has a theory: its second row is Passed and has the name of the failed row (Probe.Class.Breaks), so the record is FAIL with rows=2.
                $outcome = ($file[$i] -split ':')[0]
                $breaks = ($outcome -notin @('Passed', 'NotExecuted', 'NotRunnable')) -or ($Case -eq 'failed-test' -and $i -eq 2)
                $name = if ($breaks) { 'Probe.Breaks' } else { 'Probe.Test' + $i }
                $method = if ($breaks) { 'Breaks' } else { 'Test' + $i }
                $testId = $file[0] + '-' + $i
                $results += '<UnitTestResult testId="' + $testId + '" testName="' + $name + '" outcome="' + $outcome + '" />'
                if ($file[$i] -ne 'Passed:nodef') { $definitions += '<UnitTest id="' + $testId + '"><TestMethod className="Probe.Class" name="' + $method + '" /></UnitTest>' }
            }
            $xml = '<?xml version="1.0" encoding="UTF-8"?><TestRun xmlns="http://microsoft.com/schemas/VisualStudio/TeamTest/2010"><Results>' + $results + '</Results><TestDefinitions>' + $definitions + '</TestDefinitions></TestRun>'
            if ($file[1] -eq 'bad-xml') { $xml = 'this text is not XML, it is a stub of a broken TRX file' }
            $text += "; New-Item -ItemType Directory -Force -Path '" + $dir.Replace("'", "''") + "' | Out-Null"
            $text += "; Set-Content -LiteralPath '" + (Join-Path $dir 'stub.trx').Replace("'", "''") + "' -Value '" + $xml + "' -Encoding UTF8"
        }
    }
    elseif ($Step -eq 'dotnet-list-desktop') {
        $lines = switch ($Case) {
            'no-list-line' { @('Discovered 2 tests in assembly - C:\probe\Probe.Tests.dll (net10.0|x64)') }
            'zero-desktop' { @('Discovered 0 tests in assembly - C:\probe\Probe.App.Tests.dll (net10.0|x64)', 'Discovered 0 tests in assembly - C:\probe\Probe.Core.Tests.dll (net10.0|x64)', 'Discovered 0 tests in 2 assemblies.') }
            'one-assembly' { @('Discovered 1 test in assembly - C:\probe\Probe.Tests.dll (net10.0|x64)', 'Discovered 1 test.') }
            default { @('Discovered 2 tests in 1 assemblies.') }
        }
        foreach ($line in $lines) { $text += "; Write-Output '" + $line + "'" }
    }
    elseif ($Step -eq 'selftests') {
        # The output files of the pause check in both editions, as the runner leaves them (none in the case no-pause-output); ticket 3.5: each has a line CASE.
        $text += "; New-Item -ItemType Directory -Force -Path '" + $SelfTestsDir.Replace("'", "''") + "' | Out-Null"
        if ($Case -ne 'no-pause-output') {
            foreach ($edition in @('5.1', '7')) {
                $line = if ($Case -eq 'dw217' -and $edition -eq '7') { $dw217Line } else { 'stub output of the pause self-test' }
                $text += "; Set-Content -LiteralPath '" + (Join-Path $SelfTestsDir ($dw217Check + '-' + $edition + '.out.txt')).Replace("'", "''") + "' -Value @('" + $line + "', 'CASE PASS stub-selftest-case'" + $(if ($Case -eq 'bad-case-line' -and $edition -eq '7') { ", 'CASE OK stub-selftest-case'" } else { '' }) + ')'
            }
        }
    }
    elseif ($Step -eq 'coverage-map') {
        # Ticket 3.3: the map test prints the line `MAP covered=<n> live-only=<n> gap=<n>`; the case map-fail ends with code 1 and a gap, the case no-map-line prints no line.
        if ($Case -eq 'map-fail') { $code = 1; $text += "; Write-Output 'MAP covered=1 live-only=2 gap=1'" }
        elseif ($Case -ne 'no-map-line') { $text += "; Write-Output 'MAP covered=1 live-only=2 gap=0'" }
    }
    elseif ($Step -eq 'npm-test' -and $Case -eq 'step-fail') {
        $code = 1
    }
    elseif ($Step -eq 'npm-test' -and $Case -eq 'step-timeout') {
        # Ticket 2.14: the step starts a grandchild in the same console (it writes the pid of the grandchild to <LogDir>\stub-grandchild.pid) and sleeps past the time limit.
        # The self-test then checks that the limit stopped the whole process tree: the grandchild must be gone.
        $pidPath = Join-Path (Split-Path -Parent $TrxDir) 'stub-grandchild.pid'
        $text += "; `$g = Start-Process -FilePath (Get-Process -Id `$PID).Path -ArgumentList '-NoProfile -NonInteractive -Command Start-Sleep -Seconds 120' -NoNewWindow -PassThru"
        $text += "; Set-Content -LiteralPath '" + $pidPath.Replace("'", "''") + "' -Value `$g.Id; Start-Sleep -Seconds 120"
    }
    elseif ($Step -match '^check-[a-z0-9-]+ \[(5\.1|7)\]$') {
        # A pure check: exit 0 unless the case says otherwise; the check of the NODESKTOP line prints it, except in the case that leaves it out of one edition.
        if ($Case -eq 'pure-fail' -and $Step -eq 'check-dpad-verdict [7]') { $code = 1 }
        # Ticket 3.5: every pure check prints a line CASE. The case bad-case-line prints a line that is not a CASE line in one step and the same case twice in another.
        if ($Case -eq 'bad-case-line' -and $Step -eq 'check-dpad-verdict [7]') { $text += "; Write-Output 'CASE OK stub-case'" }
        elseif ($Case -eq 'pure-fail' -and $Step -eq 'check-dpad-verdict [7]') { $text += "; Write-Output 'CASE FAIL stub-case'; Write-Output '    stub detail of the failure'" }
        elseif ($Case -eq 'bad-case-line' -and $Step -eq 'check-dpad-login-step [5.1]') { $text += "; Write-Output 'CASE PASS stub-case'; Write-Output 'CASE PASS stub-case'" }
        else { $text += "; Write-Output 'CASE PASS stub-case'" }
        # A case that the check leaves out with -NoDesktop is a line CASE SKIP with the reason (ticket 3.5: the record of it has the field reason).
        if ($Step.StartsWith($noDesktopCheck + ' ')) { $text += "; Write-Output 'CASE SKIP stub-skipped-case: -NoDesktop'" }
        if ($Step.StartsWith($noDesktopCheck + ' ') -and -not ($Case -eq 'no-nodesktop-line' -and $Step -eq ($noDesktopCheck + ' [5.1]'))) { $text += "; Write-Output 'NODESKTOP excluded=15'" }
    }
    return $text + "; exit $code"
}

function Get-PureCheckHosts {
    # The PowerShell hosts of the pure checks: Windows PowerShell 5.1 and pwsh 7, each a full path or '' when it is not found.
    # Same host choice as run-all-check-selftests.ps1 (copied, not imported).
    $windowsPowerShell = Join-Path $env:SystemRoot 'System32\WindowsPowerShell\v1.0\powershell.exe'
    if (-not (Test-Path -LiteralPath $windowsPowerShell)) { $found = Get-Command powershell.exe -CommandType Application -ErrorAction SilentlyContinue | Select-Object -First 1; $windowsPowerShell = if ($found) { $found.Source } else { '' } }
    $pwshCommand = Get-Command pwsh.exe -CommandType Application -ErrorAction SilentlyContinue | Select-Object -First 1
    $pwshPath = if ($null -ne $pwshCommand) { $pwshCommand.Source } else { '' }
    return [pscustomobject]@{ WindowsPowerShell = $windowsPowerShell; Pwsh = $pwshPath }
}

function Get-PureCheckSteps {
    # Ticket 2.6: the pure checks, two steps each. A host that is missing is a FAIL of the step with the reason. Ticket 2.14: the hosts are looked up in a stub run too
    # (the stub steps still run in the shell of this script), so that the self-test case no-host can check the real lookup.
    param([string]$TrxDir, [string]$SelfTestsDir)
    $steps = New-Object System.Collections.Generic.List[object]
    $hosts = Get-PureCheckHosts
    foreach ($row in $pureCheckTable) {
        foreach ($edition in @('5.1', '7')) {
            $name = '{0} [{1}]' -f $row.Check, $edition
            $hostPath = if ($edition -eq '5.1') { $hosts.WindowsPowerShell } else { $hosts.Pwsh }
            $hostError = ''
            if ($hostPath -eq '') { $hostError = if ($edition -eq '5.1') { 'powershell.exe (Windows PowerShell 5.1) not found' } else { 'pwsh.exe (PowerShell 7) not found' } }
            if ($StubCase -ne '') {
                $filePath = Get-ShellPath
                $arguments = ConvertTo-StubArguments -ScriptText (Get-StubScript -Step $name -Case $StubCase -TrxDir $TrxDir -SelfTestsDir $SelfTestsDir)
            }
            else {
                $filePath = $hostPath
                $arguments = ('-NoProfile -NonInteractive -ExecutionPolicy Bypass -File "{0}" {1}' -f (Join-Path (Join-Path $repoRoot 'tools') ($row.Check + '.ps1')), $row.Args).TrimEnd()
            }
            $steps.Add([pscustomobject]@{ Name = $name; LogName = ('{0}-{1}' -f $row.Check, $edition); FilePath = $filePath; Args = $arguments; Dir = $repoRoot; Pure = $true; Check = $row.Check; Edition = $edition; HostError = $hostError })
        }
    }
    return $steps.ToArray()
}

function Get-GateSteps {
    # The steps of this run: the table, with the program, the folder and the arguments filled in (stubs in a self-test child).
    # Ticket 3.3: the 14 steps of the pure checks follow the row selftests, so the last row of the table (coverage-map) is the last step.
    param([string]$TrxDir, [string]$SelfTestsDir, [string]$InventoryDir)
    $dotnet = Get-Command dotnet.exe -CommandType Application -ErrorAction SilentlyContinue | Select-Object -First 1
    $npm = Get-Command npm.cmd -CommandType Application -ErrorAction SilentlyContinue | Select-Object -First 1
    $steps = New-Object System.Collections.Generic.List[object]
    foreach ($row in $stepTable) {
        $dir = if ($row.Dir -eq 'web') { Join-Path $repoRoot 'web' } else { $repoRoot }
        if ($StubCase -ne '') {
            $filePath = Get-ShellPath
            $arguments = ConvertTo-StubArguments -ScriptText (Get-StubScript -Step $row.Name -Case $StubCase -TrxDir $TrxDir -SelfTestsDir $SelfTestsDir)
        }
        elseif ($row.Tool -eq 'shell') {
            $filePath = Get-ShellPath
            $arguments = $row.Args.Replace('{tools}', (Join-Path $repoRoot 'tools')).Replace('{selftests}', $SelfTestsDir).Replace('{inventory}', $InventoryDir)
        }
        else {
            $tool = if ($row.Tool -eq 'dotnet') { $dotnet } else { $npm }
            $filePath = if ($null -ne $tool) { $tool.Source } else { $row.Tool }
            $arguments = $row.Args.Replace('{trx}', $TrxDir)
        }
        $steps.Add([pscustomobject]@{ Name = $row.Name; LogName = $row.Name; FilePath = $filePath; Args = $arguments; Dir = $dir; Pure = $false; Check = ''; Edition = ''; HostError = '' })
        if ($row.Name -eq 'selftests') { foreach ($pureStep in @(Get-PureCheckSteps -TrxDir $TrxDir -SelfTestsDir $SelfTestsDir)) { $steps.Add($pureStep) } }
    }
    return $steps.ToArray()
}

function Write-StepVerdict {
    # `PASS|FAIL <step> <s> s`; for a FAIL the reason and the last 20 lines of the log of the step.
    param([string]$Name, [double]$Seconds, [bool]$Ok, [string]$Reason, [string]$LogPath)
    $verdict = if ($Ok) { 'PASS' } else { 'FAIL' }
    Write-Host ('{0} {1} {2} s' -f $verdict, $Name, (Format-Seconds $Seconds))
    if (-not $Ok) {
        if ($Reason -ne '') { Write-Host ('     ' + $Reason) }
        if ($LogPath -ne '' -and (Test-Path -LiteralPath $LogPath)) {
            # The log is UTF-8 without a BOM; Windows PowerShell 5.1 reads such a file as ANSI unless told.
            foreach ($line in @(Get-Content -LiteralPath $LogPath -Tail 20 -Encoding UTF8)) { Write-Host ('     ' + $line) }
        }
    }
}

function Get-PauseOutputProblems {
    # DW-217 (R10): the problems in the output files that the runner of the self-tests left in a folder, for the pause check in each edition.
    # A missing .out.txt file is a problem (the guard that finds nothing fails), and so is the DW-217 line in a .out.txt or .err.txt file.
    param([string]$Folder)
    $problems = New-Object System.Collections.Generic.List[string]
    foreach ($edition in @('5.1', '7')) {
        $outName = '{0}-{1}.out.txt' -f $dw217Check, $edition
        $errName = '{0}-{1}.err.txt' -f $dw217Check, $edition
        if (-not (Test-Path -LiteralPath (Join-Path $Folder $outName))) { $problems.Add('no output file ' + $outName + ' of the self-test in ' + $Folder); continue }
        foreach ($name in @($outName, $errName)) {
            if ((Read-LogText -Path (Join-Path $Folder $name)).Contains($dw217Line)) { $problems.Add('DW-217: ' + $name + ' has the line "' + $dw217Line + '"') }
        }
    }
    return $problems.ToArray()
}

function Invoke-GateStep {
    # Runs one step. Returns Ok, Seconds and, for the two dotnet steps, their counts (Trx or Desktop). The step selftests also reads <Folder>\selftests.
    param($Step, [string]$Folder, [string]$TrxDir)
    $logPath = Join-Path $Folder ($Step.LogName + '.log')
    $outPath = Join-Path $Folder ($Step.LogName + '.out.tmp')
    $errPath = Join-Path $Folder ($Step.LogName + '.err.tmp')
    $inventoryDir = Join-Path $Folder 'inventory'
    if ($Step.HostError -ne '') {
        # The PowerShell host of a pure check is missing: a FAIL of the step with the reason, the gate goes on.
        Write-StepVerdict -Name $Step.Name -Seconds 0 -Ok $false -Reason $Step.HostError -LogPath ''
        return [pscustomobject]@{ Name = $Step.Name; Ok = $false; Seconds = 0.0; Trx = $null; Desktop = $null; Pure = $Step.Pure; Check = $Step.Check; Excluded = $null; Map = $null }
    }
    # DW-182: a Windows PowerShell child started from pwsh 7 inherits a PSModulePath without its own modules; the pure checks get the Machine and User values.
    $savedModulePath = $env:PSModulePath
    if ($Step.Pure) { $env:PSModulePath = (@([Environment]::GetEnvironmentVariable('PSModulePath', 'Machine'), [Environment]::GetEnvironmentVariable('PSModulePath', 'User')) | Where-Object { $_ }) -join ';' }
    try { $run = Invoke-TimedChild -FilePath $Step.FilePath -ArgumentList $Step.Args -WorkingDirectory $Step.Dir -OutPath $outPath -ErrPath $errPath -LimitMinutes $StepTimeoutMinutes }
    finally { $env:PSModulePath = $savedModulePath }
    Merge-StepLog -OutPath $outPath -ErrPath $errPath -LogPath $logPath
    $ok = $run.Ok
    $reason = ''
    $trx = $null
    $desktop = $null
    $excluded = $null
    $map = $null
    if (-not $run.Started) { $reason = 'the process did not start: ' + $run.StartError }
    elseif ($run.TimedOut) { $reason = 'timed out after {0} min, the process tree was stopped' -f $StepTimeoutMinutes.ToString($invariant) }
    elseif (-not $run.Ok) { $reason = 'exit code {0}' -f $run.Code }
    if ($Step.Name -eq 'dotnet-test') {
        $trx = Get-TrxCounts -TrxDir $TrxDir
        if ($trx.Files -eq 0 -or $trx.Results -eq 0 -or -not $trx.Parsed) {
            $ok = $false
            if ($reason -eq '') { $reason = 'no TRX result found under ' + $TrxDir }
        }
        elseif ($trx.Failed -gt 0 -and $reason -eq '') { $ok = $false; $reason = '{0} test(s) failed' -f $trx.Failed }
        elseif ($trx.Failed -gt 0) { $ok = $false }
        # Ticket 3.5 (AD-22): the inventory of the tests of this run. A result without a TestMethod is a FAIL of the step and no file is written (the map test then
        # says "no inventory for runner dotnet"); a TRX that cannot be read is already a FAIL above.
        if ($trx.Files -gt 0 -and $trx.Results -gt 0 -and $trx.Parsed) {
            $inventoryProblems = @($trx.Problems)
            if ($inventoryProblems.Count -eq 0) {
                $writeProblem = Write-InventoryFile -Path (Join-Path $inventoryDir 'dotnet.jsonl') -Lines $trx.Records
                if ($writeProblem -ne '') { $inventoryProblems = @($writeProblem) }
            }
            if ($inventoryProblems.Count -gt 0) { $ok = $false; $reason = (@($reason) + (Join-Problems -Problems $inventoryProblems) | Where-Object { $_ -ne '' }) -join '; ' }
        }
    }
    elseif ($Step.Name -eq 'dotnet-list-desktop') {
        $desktop = Get-DiscoveredCount -Text (Read-LogText -Path $logPath)
        if ($null -eq $desktop) {
            $ok = $false
            if ($reason -eq '') { $reason = 'no total line "Discovered <n> tests in <m> assemblies." or "Discovered <n> tests." in the log' }
        }
    }
    elseif ($Step.Name -eq 'selftests') {
        $problems = @(Get-PauseOutputProblems -Folder (Join-Path $Folder 'selftests'))
        if ($problems.Count -gt 0) { $ok = $false; $reason = (@($reason) + $problems | Where-Object { $_ -ne '' }) -join '; ' }
        # Ticket 3.5 (AD-22): cases.jsonl is made here, also when it stays empty (no file means the step did not run); the pure checks append to it. One record for each
        # line CASE of the file <check>-<edition>.out.txt of a self-test (the files of node --test do not have that name).
        $caseRecords = New-Object System.Collections.Generic.List[string]
        $caseProblems = New-Object System.Collections.Generic.List[string]
        $selftestsFolder = Join-Path $Folder 'selftests'
        if (Test-Path -LiteralPath $selftestsFolder -PathType Container) {
            foreach ($outFile in @(Get-ChildItem -LiteralPath $selftestsFolder -Filter '*.out.txt' -File | Sort-Object Name)) {
                if ($outFile.Name -cmatch '^(check-[a-z0-9-]+)-(5\.1|7)\.out\.txt\z') { $selfCheck = $Matches[1]; $selfEdition = $Matches[2] } else { continue }
                $found = Get-CaseRecords -Text (Read-LogText -Path $outFile.FullName) -Runner 'selftest' -Check $selfCheck -Edition $selfEdition -Where $outFile.Name
                foreach ($record in $found.Records) { $caseRecords.Add($record) }
                foreach ($problem in $found.Problems) { $caseProblems.Add($problem) }
            }
        }
        $writeProblem = Write-InventoryFile -Path (Join-Path $inventoryDir 'cases.jsonl') -Lines $caseRecords.ToArray()
        if ($writeProblem -ne '') { $caseProblems.Add($writeProblem) }
        if ($caseProblems.Count -gt 0) { $ok = $false; $reason = (@($reason) + (Join-Problems -Problems $caseProblems.ToArray()) | Where-Object { $_ -ne '' }) -join '; ' }
    }
    elseif ($Step.Name -eq 'coverage-map') {
        # Ticket 3.3: the last line `MAP covered=<n> live-only=<n> gap=<n>` of the log (the map test prints it before its verdict). No line: the guard that finds nothing fails.
        $map = Get-MapCounts -Text (Read-LogText -Path $logPath)
        if ($null -eq $map) {
            $ok = $false
            $reason = (@($reason) + 'no line "MAP covered=<n> live-only=<n> gap=<n>" in the log' | Where-Object { $_ -ne '' }) -join '; '
        }
    }
    elseif ($Step.Check -eq $noDesktopCheck) {
        # The last line `NODESKTOP excluded=<n>` of the log: how many desktop cases this run of the check left out. No line: the guard that finds nothing fails.
        $excluded = Get-NoDesktopCount -Text (Read-LogText -Path $logPath)
        if ($null -eq $excluded) {
            $ok = $false
            $reason = (@($reason) + 'no line "NODESKTOP excluded=<n>" in the log' | Where-Object { $_ -ne '' }) -join '; '
        }
    }
    if ($Step.Pure) {
        # Ticket 3.5 (AD-22): one record for each line CASE of the log of a pure check, appended to cases.jsonl (also for check-checks-module: not an elseif of the chain above).
        $found = Get-CaseRecords -Text (Read-LogText -Path $logPath) -Runner 'check' -Check $Step.Check -Edition $Step.Edition -Where $Step.Name
        $caseProblems = New-Object System.Collections.Generic.List[string]
        foreach ($problem in $found.Problems) { $caseProblems.Add($problem) }
        $writeProblem = Write-InventoryFile -Path (Join-Path $inventoryDir 'cases.jsonl') -Lines $found.Records -Append
        if ($writeProblem -ne '') { $caseProblems.Add($writeProblem) }
        if ($caseProblems.Count -gt 0) { $ok = $false; $reason = (@($reason) + (Join-Problems -Problems $caseProblems.ToArray()) | Where-Object { $_ -ne '' }) -join '; ' }
    }
    Write-StepVerdict -Name $Step.Name -Seconds $run.Seconds -Ok $ok -Reason $reason -LogPath $logPath
    if ($null -ne $trx -and -not $ok) {
        foreach ($name in $trx.FailedNames) { Write-Host ('     failed: ' + $name) }
    }
    return [pscustomobject]@{ Name = $Step.Name; Ok = $ok; Seconds = $run.Seconds; Trx = $trx; Desktop = $desktop; Pure = $Step.Pure; Check = $Step.Check; Excluded = $excluded; Map = $map }
}

function Invoke-EdgeStep {
    # Placeholder. epic-kontrakt-strony-headless adds `npm run test:edge` here (L3, Edge with --headless=new on fixtures). It prints nothing until then.
}

function Get-GateMutex {
    # Takes the named mutex, waits for it (one line when it is held) and takes it over from a run that ended without releasing it.
    # The mutex belongs to the thread that took it, so the caller releases it on the same thread.
    param([string]$Name, [double]$WaitMinutes)
    $mutex = New-Object System.Threading.Mutex($false, $Name)
    $held = $false
    $abandoned = $false
    try { $held = $mutex.WaitOne(0) } catch [System.Threading.AbandonedMutexException] { $held = $true; $abandoned = $true }
    if (-not $held) {
        Write-Host ('waiting for {0}: another gate run holds it' -f $Name)
        try { $held = $mutex.WaitOne([int]($WaitMinutes * 60 * 1000)) } catch [System.Threading.AbandonedMutexException] { $held = $true; $abandoned = $true }
    }
    if ($abandoned) { Write-Host ('info: {0} was left by a gate run that ended without releasing it; taken' -f $Name) }
    return [pscustomobject]@{ Mutex = $mutex; Held = $held }
}

function Initialize-GateLogDir {
    # Ticket 3.1 (DW-418): makes the -LogDir folder new for this run. Called under the gate mutex, before the first step. Returns '' or the reason it failed.
    # A folder that has the marker file is a folder of an earlier gate run: all its contents except the marker are deleted. The folder itself and the marker stay,
    # so a failed delete leaves a folder that the next run can clean, and a shell whose current folder is -LogDir does not stop the delete.
    # A folder without the marker that is not empty is not ours: it is not touched. An empty folder without the marker is allowed. Then the folder and the marker are made.
    param([string]$Path)
    $markerPath = Join-Path $Path $logDirMarker
    if (Test-Path -LiteralPath $Path -PathType Container) {
        $hasMarker = Test-Path -LiteralPath $markerPath -PathType Leaf
        # A folder that cannot be read is not a folder that is empty: the gate must not write its marker in it (the next run would delete it).
        $children = @()
        try { $children = @(Get-ChildItem -LiteralPath $Path -Force -ErrorAction Stop) }
        catch { return ('could not read {0}: {1}' -f $Path, $_.Exception.Message) }
        if (-not $hasMarker -and $children.Count -gt 0) {
            return ('{0} has no {1} file and is not empty, so it is not a folder of the gate: give another -LogDir, or examine it and delete it by hand if it is a gate folder from before ticket 3.1' -f $Path, $logDirMarker)
        }
        if ($hasMarker) {
            # Up to 3 tries, 500 ms apart: a short hold of a file (an indexer, an antivirus) is not a FAIL.
            $deleteFailed = $false
            $deleteError = ''
            for ($attempt = 1; $attempt -le 3; $attempt++) {
                $deleteFailed = $false
                $deleteError = ''
                try {
                    foreach ($child in @(Get-ChildItem -LiteralPath $Path -Force -ErrorAction Stop | Where-Object { $_.Name -ne $logDirMarker })) { Remove-Item -LiteralPath $child.FullName -Recurse -Force -ErrorAction Stop }
                }
                catch { $deleteFailed = $true; $deleteError = $_.Exception.Message }
                if (-not $deleteFailed) { break }
                if ($attempt -lt 3) { Start-Sleep -Milliseconds 500 }
            }
            if ($deleteFailed) { return ('could not delete the contents of {0} after 3 tries: {1}' -f $Path, $deleteError) }
        }
    }
    try {
        [void][System.IO.Directory]::CreateDirectory($Path)
        [System.IO.File]::WriteAllText($markerPath, 'This folder belongs to tools/run-gates.ps1. The next gate run with this -LogDir deletes all its contents.')
    }
    catch { return ('could not make {0}: {1}' -f $Path, $_.Exception.Message) }
    return ''
}

function Start-MutexHolder {
    # A child that takes the mutex, writes the signal file, holds it for some seconds and then releases it (or ends without releasing it).
    param([string]$Name, [int]$HoldSeconds, [bool]$Release, [string]$SignalPath, [string]$Folder)
    $text = "`$m = New-Object System.Threading.Mutex(`$false, '{0}'); [void]`$m.WaitOne(); Set-Content -LiteralPath '{1}' -Value held; Start-Sleep -Seconds {2}" -f $Name, $SignalPath, $HoldSeconds
    if ($Release) { $text += '; $m.ReleaseMutex()' }
    $process = Start-Process -FilePath (Get-ShellPath) -ArgumentList (ConvertTo-StubArguments -ScriptText $text) -NoNewWindow -PassThru -RedirectStandardOutput (Join-Path $Folder 'holder.out.txt') -RedirectStandardError (Join-Path $Folder 'holder.err.txt')
    $handle = $process.Handle
    $until = (Get-Date).AddSeconds(30)
    while (-not (Test-Path -LiteralPath $SignalPath) -and (Get-Date) -lt $until) { Start-Sleep -Milliseconds 100 }
    return $process
}

function Remove-PureCheckHostFromPath {
    # Ticket 2.14: a PATH value without the folders that have a pwsh.exe, for the self-test case no-host.
    param([string]$PathValue)
    $kept = foreach ($entry in @($PathValue -split ';')) {
        if ($entry -eq '') { continue }
        $hasPwsh = $false
        try { $hasPwsh = [System.IO.File]::Exists([System.IO.Path]::Combine($entry, 'pwsh.exe')) } catch { $hasPwsh = $false }
        if (-not $hasPwsh) { $entry }
    }
    return (@($kept) -join ';')
}

function Stop-LeftoverGrandchild {
    # Ticket 2.14: the self-test case step-timeout. The stub wrote the pid of its grandchild to a file. Returns a problem text, or '' when the grandchild is gone.
    # A process that is still there and started before the file was written is the grandchild: it is stopped. A later one has a pid that was reused: it is left alone.
    param([string]$PidPath)
    if (-not (Test-Path -LiteralPath $PidPath)) { return 'no pid file of the grandchild: ' + $PidPath }
    $grandchildPid = 0
    if (-not [int]::TryParse((Read-LogText -Path $PidPath).Trim(), [ref]$grandchildPid)) { return 'the pid file of the grandchild has no pid: ' + $PidPath }
    $process = Get-Process -Id $grandchildPid -ErrorAction SilentlyContinue
    if ($null -eq $process) { return '' }
    $started = $null
    try { $started = $process.StartTime.ToUniversalTime() } catch { $started = $null }
    $written = (Get-Item -LiteralPath $PidPath).LastWriteTimeUtc
    if ($null -ne $started -and $started -gt $written) { return '' }
    Stop-Process -Id $grandchildPid -Force -ErrorAction SilentlyContinue
    return ('the grandchild {0} is still running after the time limit' -f $grandchildPid)
}

function Resolve-GatePath {
    # Ticket 3.1: a path under the folder of a self-test case; `.` is the folder itself.
    param([string]$Root, [string]$Relative)
    if ($Relative -eq '.') { return $Root }
    return (Join-Path $Root $Relative)
}

function Set-LogDirListDenied {
    # Ticket 3.1 (review): adds or removes an ACL rule that denies the current user the right to list the folder, for the self-test case logdir-unreadable.
    param([string]$Path, [bool]$Denied)
    $user = [System.Security.Principal.WindowsIdentity]::GetCurrent().User
    $rule = New-Object System.Security.AccessControl.FileSystemAccessRule($user, [System.Security.AccessControl.FileSystemRights]::ListDirectory, [System.Security.AccessControl.AccessControlType]::Deny)
    $acl = Get-Acl -LiteralPath $Path
    if ($Denied) { $acl.AddAccessRule($rule) } else { [void]$acl.RemoveAccessRule($rule) }
    Set-Acl -LiteralPath $Path -AclObject $acl
}

function New-LogDirSeed {
    # Ticket 3.1: the state of the -LogDir folder before the child runs, for the self-test cases logdir-*. Seeds: stale (a folder of an earlier run: marker, old files, an old
    # inventory file with the test Old.Stale (ticket 3.5), an old TRX file with a Failed result), empty (a folder with no file), foreign (a folder with one file and no marker), locked (a folder with the marker and a file that this process
    # holds open with FileShare.None), unreadable (a folder with one file and no marker that the current user cannot list) and file (the -LogDir path is a file). Returns the open FileStream for locked, and $null for the others: the caller closes it.
    param([string]$Seed, [string]$GateDir)
    if ($Seed -eq 'file') {
        [System.IO.File]::WriteAllText($GateDir, 'this file is not a folder')
        return $null
    }
    [void](New-Item -ItemType Directory -Path $GateDir -Force)
    if ($Seed -eq 'empty') { return $null }
    if ($Seed -eq 'foreign') {
        [System.IO.File]::WriteAllText((Join-Path $GateDir 'foreign.txt'), 'foreign file')
        return $null
    }
    if ($Seed -eq 'unreadable') {
        # A foreign folder that this user cannot list: the caller removes the rule (Set-LogDirListDenied -Denied $false) before the checks.
        [System.IO.File]::WriteAllText((Join-Path $GateDir 'foreign.txt'), 'foreign file')
        Set-LogDirListDenied -Path $GateDir -Denied $true
        return $null
    }
    [System.IO.File]::WriteAllText((Join-Path $GateDir $logDirMarker), 'marker of an earlier gate run')
    if ($Seed -eq 'locked') {
        $oldDir = Join-Path $GateDir 'trx\Old'
        [void](New-Item -ItemType Directory -Path $oldDir -Force)
        return (New-Object System.IO.FileStream((Join-Path $oldDir 'locked.trx'), [System.IO.FileMode]::Create, [System.IO.FileAccess]::ReadWrite, [System.IO.FileShare]::None))
    }
    # stale
    [System.IO.File]::WriteAllText((Join-Path $GateDir 'stale-old-run.txt'), 'a file of an earlier run')
    [void](New-Item -ItemType Directory -Path (Join-Path $GateDir 'inventory') -Force)
    [System.IO.File]::WriteAllText((Join-Path $GateDir 'inventory\dotnet.jsonl'), '{"runner":"dotnet","test":"Old.Stale","result":"PASS","rows":1}' + "`n")
    $trxDir = Join-Path $GateDir 'trx\Old\net10.0_x64'
    [void](New-Item -ItemType Directory -Path $trxDir -Force)
    [System.IO.File]::WriteAllText((Join-Path $trxDir 'old.trx'), '<?xml version="1.0" encoding="UTF-8"?><TestRun xmlns="http://microsoft.com/schemas/VisualStudio/TeamTest/2010"><Results><UnitTestResult testName="Old.Breaks" outcome="Failed" /></Results></TestRun>')
    return $null
}

function Invoke-SelfTest {
    # The cases of the I/O matrix. Each one runs this script as a child on stub steps and checks its exit code and its lines.
    # The lines `PASS <check> [5.1|7] ` of the 14 steps of the pure checks (the case all-pass).
    $pureStepNames = @(foreach ($row in $pureCheckTable) { foreach ($edition in @('5.1', '7')) { 'PASS {0} [{1}] ' -f $row.Check, $edition } })
    $cases = @(
        [pscustomobject]@{ Name = 'all-pass'; Stub = 'all-pass'; Exit = 'zero'; Has = @('PASS dotnet-test ', 'PASS dotnet-list-desktop ', 'PASS npm-ci ', 'PASS npm-contracts ', 'PASS npm-typecheck ', 'PASS npm-test ', 'PASS selftests ', 'PASS coverage-map ', 'DOTNET passed=3 failed=0 skipped=0 desktopExcluded=2', 'CHECKS runs=14 failed=0 desktopExcluded=30', 'MAP covered=1 live-only=2 gap=0', 'GATE PASS') + $pureStepNames; Not = @('FAIL '); LogFile = 'selftests.log'; LogHas = 'stub selftests (all-pass)'; Present = @('.gate-logdir', 'inventory\dotnet.jsonl', 'inventory\cases.jsonl'); FileHas = @(@{ Path = 'inventory\dotnet.jsonl'; Text = '"test":"Probe.Class.Test1","result":"PASS"' }, @{ Path = 'inventory\cases.jsonl'; Text = '"runner":"selftest","check":"check-netflix-pause","edition":"5.1"' }, @{ Path = 'inventory\cases.jsonl'; Text = '"runner":"check","check":"check-dpad-verdict","edition":"7","case":"stub-case","result":"PASS"' }, @{ Path = 'inventory\cases.jsonl'; Text = '"runner":"check","check":"check-checks-module","edition":"5.1","case":"stub-skipped-case","result":"SKIP","reason":"-NoDesktop"' }); Order = @('PASS check-log-append [7] ', 'PASS coverage-map ', 'CHECKS runs=', 'MAP covered=', 'GATE PASS') }
        [pscustomobject]@{ Name = 'skipped'; Stub = 'skipped'; Exit = 'nonzero'; Has = @('PASS dotnet-test ', 'DOTNET passed=2 failed=0 skipped=1 desktopExcluded=2', 'GATE FAIL'); Not = @('FAIL dotnet-test'); FileHas = @(@{ Path = 'inventory\dotnet.jsonl'; Text = '"test":"Probe.Class.Test3","result":"SKIP","rows":1' }) }
        [pscustomobject]@{ Name = 'not-runnable'; Stub = 'not-runnable'; Exit = 'nonzero'; Has = @('PASS dotnet-test ', 'skipped=1', 'GATE FAIL'); Not = @('FAIL dotnet-test'); FileHas = @(@{ Path = 'inventory\dotnet.jsonl'; Text = '"test":"Probe.Class.Test3","result":"SKIP","rows":1' }) }
        [pscustomobject]@{ Name = 'step-fail'; Stub = 'step-fail'; Exit = 'nonzero'; Has = @('FAIL npm-test ', 'stub npm-test (step-fail)', 'GATE FAIL'); Not = @('GATE PASS') }
        [pscustomobject]@{ Name = 'failed-test'; Stub = 'failed-test'; Exit = 'nonzero'; Has = @('FAIL dotnet-test ', 'failed: Probe.Breaks', 'DOTNET passed=2 failed=1 skipped=0', 'GATE FAIL'); Not = @('GATE PASS'); FileHas = @(@{ Path = 'inventory\dotnet.jsonl'; Text = '"test":"Probe.Class.Breaks","result":"FAIL","rows":2' }) }
        [pscustomobject]@{ Name = 'no-trx'; Stub = 'no-trx'; Exit = 'nonzero'; Has = @('FAIL dotnet-test ', 'DOTNET passed=n/a', 'GATE FAIL'); Not = @('GATE PASS') }
        [pscustomobject]@{ Name = 'no-list-line'; Stub = 'no-list-line'; Exit = 'nonzero'; Has = @('FAIL dotnet-list-desktop ', 'desktopExcluded=n/a', 'GATE FAIL'); Not = @('GATE PASS') }
        [pscustomobject]@{ Name = 'zero-desktop'; Stub = 'zero-desktop'; Exit = 'zero'; Has = @('PASS dotnet-list-desktop ', 'desktopExcluded=0', 'GATE PASS'); Not = @('FAIL ') }
        [pscustomobject]@{ Name = 'one-assembly'; Stub = 'one-assembly'; Exit = 'zero'; Has = @('PASS dotnet-list-desktop ', 'desktopExcluded=1', 'GATE PASS'); Not = @('FAIL ') }
        [pscustomobject]@{ Name = 'dw217'; Stub = 'dw217'; Exit = 'nonzero'; Has = @('FAIL selftests ', 'DW-217:', 'GATE FAIL'); Not = @('FAIL dotnet-test', 'GATE PASS') }
        [pscustomobject]@{ Name = 'no-pause-output'; Stub = 'no-pause-output'; Exit = 'nonzero'; Has = @('FAIL selftests ', 'GATE FAIL'); Not = @('GATE PASS') }
        [pscustomobject]@{ Name = 'two-trx'; Stub = 'two-trx'; Exit = 'zero'; Has = @('DOTNET passed=4 failed=0 skipped=0 desktopExcluded=2', 'GATE PASS'); Not = @('FAIL ') }
        [pscustomobject]@{ Name = 'pure-fail'; Stub = 'pure-fail'; Exit = 'nonzero'; Has = @('FAIL check-dpad-verdict [7]', 'stub check-dpad-verdict [7] (pure-fail)', 'CHECKS runs=14 failed=1 desktopExcluded=30', 'GATE FAIL'); Not = @('FAIL dotnet-test', 'GATE PASS'); FileHas = @(@{ Path = 'inventory\cases.jsonl'; Text = '"runner":"check","check":"check-dpad-verdict","edition":"7","case":"stub-case","result":"FAIL"' }) }
        [pscustomobject]@{ Name = 'no-nodesktop-line'; Stub = 'no-nodesktop-line'; Exit = 'nonzero'; Has = @('FAIL check-checks-module [5.1]', 'no line "NODESKTOP excluded=<n>" in the log', 'CHECKS runs=14 failed=1 desktopExcluded=n/a', 'GATE FAIL'); Not = @('FAIL dotnet-test', 'GATE PASS') }
        # Ticket 3.3 (AD-20, AD-22): the step coverage-map is the last step; its line `MAP covered=<n> live-only=<n> gap=<n>` is in the report before the verdict.
        # map-fail: the stub ends with code 1 and a gap, so the step is a FAIL and the report has the counts of the step. no-map-line: the stub ends with code 0 and prints no line, so the guard fails the step.
        # Keep Order in map-fail: the FAIL of the step prints the last 20 lines of its log, which also has the MAP line, so only the place after `CHECKS runs=` proves the report line.
        [pscustomobject]@{ Name = 'map-fail'; Stub = 'map-fail'; Exit = 'nonzero'; Has = @('FAIL coverage-map ', 'stub coverage-map (map-fail)', 'MAP covered=1 live-only=2 gap=1', 'GATE FAIL'); Not = @('FAIL dotnet-test', 'GATE PASS'); Order = @('FAIL coverage-map ', 'CHECKS runs=', 'MAP covered=1 live-only=2 gap=1', 'GATE FAIL') }
        [pscustomobject]@{ Name = 'no-map-line'; Stub = 'no-map-line'; Exit = 'nonzero'; Has = @('FAIL coverage-map ', 'no line "MAP covered=<n> live-only=<n> gap=<n>" in the log', 'MAP covered=n/a live-only=n/a gap=n/a', 'GATE FAIL'); Not = @('FAIL dotnet-test', 'GATE PASS') }
        [pscustomobject]@{ Name = 'mutex-wait'; Stub = 'all-pass'; Exit = 'zero'; Has = @('waiting for ', 'PASS dotnet-test ', 'GATE PASS'); Not = @('FAIL '); Holder = 'release'; WaitMinutes = '1'; MinSeconds = 3 }
        [pscustomobject]@{ Name = 'mutex-timeout'; Stub = 'all-pass'; Exit = 'nonzero'; Has = @('waiting for ', 'FAIL gate-mutex ', 'GATE FAIL'); Not = @('PASS dotnet-test'); Holder = 'long'; WaitMinutes = '0.05' }
        [pscustomobject]@{ Name = 'mutex-abandoned'; Stub = 'all-pass'; Exit = 'zero'; Has = @('info: ', 'PASS dotnet-test ', 'GATE PASS'); Not = @('FAIL '); Holder = 'abandon'; WaitMinutes = '1' }
        # Ticket 2.14 (retro D2): the limit of a step, a missing host, a TRX that is not XML and the TRX outcomes Error, Timeout and Aborted.
        # step-timeout: the limit is 15 s a step; the stub of npm-test starts a grandchild and sleeps, so the step times out and the tree must be stopped.
        [pscustomobject]@{ Name = 'step-timeout'; Stub = 'step-timeout'; Exit = 'nonzero'; Has = @('FAIL npm-test ', 'timed out after 0.25 min, the process tree was stopped', 'GATE FAIL'); Not = @('FAIL dotnet-test', 'GATE PASS'); StepTimeoutMinutes = '0.25'; MinSeconds = 15; GoneFile = 'stub-grandchild.pid' }
        # no-host: the child runs with a PATH that has no folder with pwsh.exe, so the seven steps [7] are a FAIL with the reason and the steps [5.1] are not.
        [pscustomobject]@{ Name = 'no-host'; Stub = 'all-pass'; Exit = 'nonzero'; Has = @('FAIL check-dpad-verdict [7] ', 'pwsh.exe (PowerShell 7) not found', 'CHECKS runs=14 failed=7 desktopExcluded=n/a', 'GATE FAIL'); Not = @('FAIL check-dpad-verdict [5.1]', 'FAIL dotnet-test', 'GATE PASS'); HidePwsh = $true }
        [pscustomobject]@{ Name = 'bad-trx'; Stub = 'bad-trx'; Exit = 'nonzero'; Has = @('FAIL dotnet-test ', 'DOTNET passed=n/a', 'GATE FAIL'); Not = @('GATE PASS') }
        [pscustomobject]@{ Name = 'trx-error'; Stub = 'trx-error'; Exit = 'nonzero'; Has = @('FAIL dotnet-test ', '1 test(s) failed', 'failed: Probe.Breaks', 'DOTNET passed=2 failed=1 skipped=0', 'GATE FAIL'); Not = @('GATE PASS') }
        [pscustomobject]@{ Name = 'trx-timeout'; Stub = 'trx-timeout'; Exit = 'nonzero'; Has = @('FAIL dotnet-test ', '1 test(s) failed', 'failed: Probe.Breaks', 'DOTNET passed=2 failed=1 skipped=0', 'GATE FAIL'); Not = @('GATE PASS') }
        [pscustomobject]@{ Name = 'trx-aborted'; Stub = 'trx-aborted'; Exit = 'nonzero'; Has = @('FAIL dotnet-test ', '1 test(s) failed', 'failed: Probe.Breaks', 'DOTNET passed=2 failed=1 skipped=0', 'GATE FAIL'); Not = @('GATE PASS') }
        # Ticket 3.5 (AD-22, "Inventory of the gate"): the inventory of the run. trx-no-testmethod: a result whose testId has no TestMethod fails the step and no dotnet.jsonl is written.
        # bad-case-line: a line that starts with "CASE " but is not a CASE line, and a case printed twice, fail the step of the pure check that printed them; the other steps still run.
        [pscustomobject]@{ Name = 'trx-no-testmethod'; Stub = 'trx-no-testmethod'; Exit = 'nonzero'; Has = @('FAIL dotnet-test ', 'has no TestMethod', 'GATE FAIL'); Not = @('GATE PASS'); Present = @('inventory\cases.jsonl'); Absent = @('inventory\dotnet.jsonl') }
        [pscustomobject]@{ Name = 'bad-case-line'; Stub = 'bad-case-line'; Exit = 'nonzero'; Has = @('FAIL check-dpad-verdict [7] ', 'not a CASE line of the form', 'FAIL check-dpad-login-step [5.1] ', 'printed twice', 'FAIL selftests ', 'CHECKS runs=14 failed=2', 'GATE FAIL'); Not = @('FAIL dotnet-test', 'GATE PASS') }
        # Ticket 3.1 (DW-418): the gate owns the -LogDir folder. Seed = the state of the folder before the child runs; Present and Absent = paths under the folder after it (`.` = the folder itself);
        # KeepFile and KeepText = a file that must keep its text.
        # logdir-stale: a folder of an earlier run (marker, old files, an old TRX file with a Failed result, an old inventory file with the test Old.Stale) is deleted, so no old file reaches the counts or the inventory (ticket 3.5, verify 4).
        [pscustomobject]@{ Name = 'logdir-stale'; Stub = 'all-pass'; Exit = 'zero'; Has = @('PASS dotnet-test ', 'DOTNET passed=3 failed=0 skipped=0', 'GATE PASS'); Not = @('FAIL '); Seed = 'stale'; Present = @('.gate-logdir', 'dotnet-test.log', 'inventory\dotnet.jsonl'); Absent = @('stale-old-run.txt', 'trx\Old\net10.0_x64\old.trx'); FileNot = @(@{ Path = 'inventory\dotnet.jsonl'; Text = 'Old.Stale' }) }
        # logdir-empty: an empty folder without the marker is allowed; the gate writes the marker.
        [pscustomobject]@{ Name = 'logdir-empty'; Stub = 'all-pass'; Exit = 'zero'; Has = @('PASS dotnet-test ', 'GATE PASS'); Not = @('FAIL '); Seed = 'empty'; Present = @('.gate-logdir', 'dotnet-test.log') }
        # logdir-foreign: a folder that is not empty and has no marker is not touched: FAIL gate-logdir and no step runs.
        [pscustomobject]@{ Name = 'logdir-foreign'; Stub = 'all-pass'; Exit = 'nonzero'; Has = @('FAIL gate-logdir ', 'has no .gate-logdir file and is not empty', 'GATE FAIL'); Not = @('PASS dotnet-test', 'DOTNET passed=', 'GATE PASS'); Seed = 'foreign'; Present = @('foreign.txt'); Absent = @('.gate-logdir', 'dotnet-test.log'); KeepFile = 'foreign.txt'; KeepText = 'foreign file' }
        # logdir-locked: a file that another process holds open cannot be deleted: FAIL gate-logdir after 3 tries, the marker stays and no step runs.
        [pscustomobject]@{ Name = 'logdir-locked'; Stub = 'all-pass'; Exit = 'nonzero'; Has = @('FAIL gate-logdir ', 'could not delete ', ' after 3 tries: ', 'GATE FAIL'); Not = @('PASS dotnet-test', 'DOTNET passed=', 'GATE PASS'); Seed = 'locked'; Present = @('.gate-logdir', 'trx\Old\locked.trx'); Absent = @('dotnet-test.log'); MinSeconds = 1 }
        # logdir-unreadable: a folder without the marker that cannot be listed is not an empty folder: FAIL gate-logdir, no marker is written and no step runs.
        [pscustomobject]@{ Name = 'logdir-unreadable'; Stub = 'all-pass'; Exit = 'nonzero'; Has = @('FAIL gate-logdir ', 'could not read ', 'GATE FAIL'); Not = @('PASS dotnet-test', 'DOTNET passed=', 'GATE PASS'); Seed = 'unreadable'; Present = @('foreign.txt'); Absent = @('.gate-logdir', 'dotnet-test.log'); KeepFile = 'foreign.txt'; KeepText = 'foreign file' }
        # logdir-file: the -LogDir path is a file, so the folder cannot be made: FAIL gate-logdir and the file is not touched.
        [pscustomobject]@{ Name = 'logdir-file'; Stub = 'all-pass'; Exit = 'nonzero'; Has = @('FAIL gate-logdir ', 'could not make ', 'GATE FAIL'); Not = @('PASS dotnet-test', 'DOTNET passed=', 'GATE PASS'); Seed = 'file'; Present = @('.'); KeepFile = '.'; KeepText = 'this file is not a folder' }
        # logdir-mutex: a run that cannot take the mutex does not touch the folder of the run that holds it (the I/O matrix row "mutex busy").
        [pscustomobject]@{ Name = 'logdir-mutex'; Stub = 'all-pass'; Exit = 'nonzero'; Has = @('waiting for ', 'FAIL gate-mutex ', 'GATE FAIL'); Not = @('FAIL gate-logdir', 'PASS dotnet-test', 'GATE PASS'); Holder = 'long'; WaitMinutes = '0.05'; Seed = 'stale'; Present = @('.gate-logdir', 'stale-old-run.txt', 'inventory\dotnet.jsonl', 'trx\Old\net10.0_x64\old.trx'); Absent = @('dotnet-test.log') }
    )
    $base = Join-Path ([System.IO.Path]::GetTempPath()) ('run-gates-selftest-' + [Guid]::NewGuid().ToString('N'))
    [void](New-Item -ItemType Directory -Path $base -Force)
    $failures = 0
    try {
        foreach ($case in $cases) {
            $folder = Join-Path $base $case.Name
            [void](New-Item -ItemType Directory -Path $folder -Force)
            $name = 'Local\MediaStation.Gate.SelfTest.' + [Guid]::NewGuid().ToString('N')
            $holder = $null
            $problems = New-Object System.Collections.Generic.List[string]
            $run = $null
            $text = ''
            $goneProblem = ''
            $seedStream = $null
            try {
                if ($case.PSObject.Properties['Seed']) { $seedStream = New-LogDirSeed -Seed $case.Seed -GateDir (Join-Path $folder 'gate') }
                if ($case.PSObject.Properties['Holder']) {
                    $hold = switch ($case.Holder) { 'release' { 4 } 'long' { 60 } default { 6 } }
                    $holder = Start-MutexHolder -Name $name -HoldSeconds $hold -Release ($case.Holder -eq 'release') -SignalPath (Join-Path $folder 'holder.signal') -Folder $folder
                    if (-not (Test-Path -LiteralPath (Join-Path $folder 'holder.signal'))) { $problems.Add('the holder did not take the mutex') }
                }
                $waitMinutes = if ($case.PSObject.Properties['WaitMinutes']) { $case.WaitMinutes } else { '1' }
                $arguments = '-NoProfile -NonInteractive -ExecutionPolicy Bypass -File "{0}" -Ref selftest-{1} -LogDir "{2}" -MutexName "{3}" -MutexWaitMinutes {4} -StubCase {5}' -f $PSCommandPath, $case.Name, (Join-Path $folder 'gate'), $name, $waitMinutes, $case.Stub
                if ($case.PSObject.Properties['StepTimeoutMinutes']) { $arguments += ' -StepTimeoutMinutes ' + $case.StepTimeoutMinutes }
                $outPath = Join-Path $folder 'child.out.txt'
                $errPath = Join-Path $folder 'child.err.txt'
                $savedPath = $env:PATH
                $childHost = Get-ShellPath
                try {
                    if ($case.PSObject.Properties['HidePwsh']) {
                        # A pwsh child puts its own folders into PATH when it starts, so this child is Windows PowerShell 5.1, which does not.
                        $childHost = (Get-PureCheckHosts).WindowsPowerShell
                        $env:PATH = Remove-PureCheckHostFromPath -PathValue $savedPath
                    }
                    $run = Invoke-TimedChild -FilePath $childHost -ArgumentList $arguments -WorkingDirectory $repoRoot -OutPath $outPath -ErrPath $errPath -LimitMinutes 5
                }
                finally { $env:PATH = $savedPath }
                $text = (Read-LogText -Path $outPath) + (Read-LogText -Path $errPath)
            }
            finally {
                # The file that the case logdir-locked holds open is closed before the check of the files and before the folder of the run is deleted.
                if ($null -ne $seedStream) { $seedStream.Dispose() }
                # The rule of the case logdir-unreadable is removed before the check of the files and before the folder of the run is deleted.
                if ($case.PSObject.Properties['Seed'] -and $case.Seed -eq 'unreadable') { Set-LogDirListDenied -Path (Join-Path $folder 'gate') -Denied $false }
                if ($null -ne $holder) { Stop-OwnTree -RootPid $holder.Id }
                # The grandchild of the case step-timeout is stopped in any case; a grandchild that the time limit left alive is a problem of the case.
                if ($case.PSObject.Properties['GoneFile']) { $goneProblem = Stop-LeftoverGrandchild -PidPath (Join-Path (Join-Path $folder 'gate') $case.GoneFile) }
            }
            if ($goneProblem -ne '') { $problems.Add($goneProblem) }
            if ($null -ne $run) {
                if (-not $run.Started) { $problems.Add('the child did not start: ' + $run.StartError) }
                elseif ($run.TimedOut) { $problems.Add('the child timed out') }
                elseif ($case.Exit -eq 'zero' -and $run.Code -ne 0) { $problems.Add('expected exit 0') }
                elseif ($case.Exit -eq 'nonzero' -and $run.Code -eq 0) { $problems.Add('expected an exit code other than 0') }
                foreach ($want in $case.Has) { if (-not $text.Contains($want)) { $problems.Add('missing: ' + $want) } }
                foreach ($unwanted in $case.Not) { if ($text.Contains($unwanted)) { $problems.Add('unexpected: ' + $unwanted) } }
                if ($case.PSObject.Properties['Order']) {
                    # Each text must come after the one before it (the first place of it after the place of the one before).
                    $at = 0
                    foreach ($next in $case.Order) {
                        $found = $text.IndexOf($next, $at, [System.StringComparison]::Ordinal)
                        if ($found -lt 0) { $problems.Add('not in this order: ' + ($case.Order -join ' < ') + ' (stops at: ' + $next + ')'); break }
                        $at = $found + $next.Length
                    }
                }
                if ($case.PSObject.Properties['LogFile'] -and -not (Read-LogText -Path (Join-Path (Join-Path $folder 'gate') $case.LogFile)).Contains($case.LogHas)) { $problems.Add('missing in ' + $case.LogFile + ': ' + $case.LogHas) }
                $gateDir = Join-Path $folder 'gate'
                if ($case.PSObject.Properties['Present']) { foreach ($relative in $case.Present) { if (-not (Test-Path -LiteralPath (Resolve-GatePath -Root $gateDir -Relative $relative))) { $problems.Add('missing path after the run: ' + $relative) } } }
                if ($case.PSObject.Properties['Absent']) { foreach ($relative in $case.Absent) { if (Test-Path -LiteralPath (Resolve-GatePath -Root $gateDir -Relative $relative)) { $problems.Add('unexpected path after the run: ' + $relative) } } }
                if ($case.PSObject.Properties['KeepFile']) {
                    $keepPath = Resolve-GatePath -Root $gateDir -Relative $case.KeepFile
                    if (-not (Test-Path -LiteralPath $keepPath -PathType Leaf)) { $problems.Add('the file ' + $case.KeepFile + ' is gone or is not a file') }
                    elseif ([System.IO.File]::ReadAllText($keepPath) -ne $case.KeepText) { $problems.Add('the text of ' + $case.KeepFile + ' changed') }
                }
                if ($case.PSObject.Properties['FileHas']) {
                    foreach ($want in $case.FileHas) { $wantPath = Resolve-GatePath -Root $gateDir -Relative $want.Path; if (-not (Test-Path -LiteralPath $wantPath -PathType Leaf) -or -not (Read-LogText -Path $wantPath).Contains($want.Text)) { $problems.Add('missing in ' + $want.Path + ': ' + $want.Text) } }
                }
                if ($case.PSObject.Properties['FileNot']) {
                    foreach ($unwanted in $case.FileNot) { $unwantedPath = Resolve-GatePath -Root $gateDir -Relative $unwanted.Path; if (-not (Test-Path -LiteralPath $unwantedPath -PathType Leaf)) { $problems.Add('no file to read: ' + $unwanted.Path) } elseif ((Read-LogText -Path $unwantedPath).Contains($unwanted.Text)) { $problems.Add('unexpected in ' + $unwanted.Path + ': ' + $unwanted.Text) } }
                }
                if ($case.PSObject.Properties['MinSeconds'] -and $run.Seconds -lt $case.MinSeconds) { $problems.Add(('ran {0} s, expected at least {1} s' -f (Format-Seconds $run.Seconds), $case.MinSeconds)) }
            }
            $lines = @($text -split "`r?`n" | Where-Object { $_.Trim() -ne '' })
            $last = if ($lines.Count -gt 0) { $lines[$lines.Count - 1] } else { '' }
            $code = if ($null -ne $run -and $null -ne $run.Code) { $run.Code } else { 'n/a' }
            $ok = $problems.Count -eq 0
            if (-not $ok) { $failures++ }
            Write-Host ('{0} selftest {1}: exit {2}, {3}' -f $(if ($ok) { 'PASS' } else { 'FAIL' }), $case.Name, $code, $last)
            if (-not $ok) {
                foreach ($problem in $problems) { Write-Host ('     ' + $problem) }
                foreach ($line in @($lines | Select-Object -Last 20)) { Write-Host ('     | ' + $line) }
            }
        }
    }
    finally {
        Remove-Item -LiteralPath $base -Recurse -Force -ErrorAction SilentlyContinue
    }
    Write-Host ('SELFTEST {0} ({1} cases)' -f $(if ($failures -eq 0) { 'PASS' } else { 'FAIL' }), $cases.Count)
    return $(if ($failures -eq 0) { 0 } else { 1 })
}

if ($SelfTest) { exit (Invoke-SelfTest) }

if ($LogDir -eq '') { $LogDir = Join-Path ([System.IO.Path]::GetTempPath()) ('mediastation-briefs\' + $Ref + '-gate') }
# The children run in the repo folder, so a relative folder would mean two places: make it a full path first.
if (-not [System.IO.Path]::IsPathRooted($LogDir)) { $LogDir = Join-Path (Get-Location).ProviderPath $LogDir }
$LogDir = [System.IO.Path]::GetFullPath($LogDir)
$trxDir = Join-Path $LogDir 'trx'
$selftestsDir = Join-Path $LogDir 'selftests'
$inventoryDir = Join-Path $LogDir 'inventory'
$gateExit = 1
$lock = $null
$lockError = ''
$waitWatch = [System.Diagnostics.Stopwatch]::StartNew()
try { $lock = Get-GateMutex -Name $MutexName -WaitMinutes $MutexWaitMinutes } catch { $lockError = $_.Exception.Message }
$waitWatch.Stop()
$held = $null -ne $lock -and $lock.Held
try {
    if (-not $held) {
        $reason = if ($lockError -ne '') { 'could not create {0}: {1}' -f $MutexName, $lockError } else { 'could not take {0} in {1} min' -f $MutexName, $MutexWaitMinutes.ToString($invariant) }
        Write-StepVerdict -Name 'gate-mutex' -Seconds $waitWatch.Elapsed.TotalSeconds -Ok $false -Reason $reason -LogPath ''
        Write-Host 'GATE FAIL'
    }
    else {
        # Ticket 3.1 (DW-418): under the mutex, before the first step, the gate makes the whole -LogDir folder new. A folder that it cannot make or delete is a FAIL, and no step runs.
        $logDirWatch = [System.Diagnostics.Stopwatch]::StartNew()
        $logDirProblem = Initialize-GateLogDir -Path $LogDir
        $logDirWatch.Stop()
        if ($logDirProblem -ne '') {
            Write-StepVerdict -Name 'gate-logdir' -Seconds $logDirWatch.Elapsed.TotalSeconds -Ok $false -Reason $logDirProblem -LogPath ''
            Write-Host 'GATE FAIL'
        }
        else {
            $results = New-Object System.Collections.Generic.List[object]
            foreach ($step in @(Get-GateSteps -TrxDir $trxDir -SelfTestsDir $selftestsDir -InventoryDir $inventoryDir)) { $results.Add((Invoke-GateStep -Step $step -Folder $LogDir -TrxDir $trxDir)) }
            Invoke-EdgeStep
            $trxResult = @($results | Where-Object { $_.Name -eq 'dotnet-test' })[0].Trx
            $desktopResult = @($results | Where-Object { $_.Name -eq 'dotnet-list-desktop' })[0].Desktop
            $known = $null -ne $trxResult -and $trxResult.Files -gt 0 -and $trxResult.Results -gt 0 -and $trxResult.Parsed
            $passedText = if ($known) { [string]$trxResult.Passed } else { 'n/a' }
            $failedText = if ($known) { [string]$trxResult.Failed } else { 'n/a' }
            $skippedText = if ($known) { [string]$trxResult.Skipped } else { 'n/a' }
            $desktopText = if ($null -ne $desktopResult) { [string]$desktopResult } else { 'n/a' }
            Write-Host ('DOTNET passed={0} failed={1} skipped={2} desktopExcluded={3}' -f $passedText, $failedText, $skippedText, $desktopText)
            # Ticket 2.6: runs = the steps of the pure checks, failed = how many of them are a FAIL, desktopExcluded = the sum of the cases the two runs of the check left out (n/a when a run printed no count).
            $pureResults = @($results | Where-Object { $_.Pure })
            $noDesktopResults = @($pureResults | Where-Object { $_.Check -eq $noDesktopCheck })
            $excludedText = if ($noDesktopResults.Count -gt 0 -and @($noDesktopResults | Where-Object { $null -eq $_.Excluded }).Count -eq 0) { [string](@($noDesktopResults | ForEach-Object { $_.Excluded } | Measure-Object -Sum).Sum) } else { 'n/a' }
            Write-Host ('CHECKS runs={0} failed={1} desktopExcluded={2}' -f $pureResults.Count, @($pureResults | Where-Object { -not $_.Ok }).Count, $excludedText)
            # Ticket 3.3 (AD-22): the counts of the map test, from the log of the step coverage-map; n/a when the step has no line (it is a FAIL then).
            $mapResult = @($results | Where-Object { $_.Name -eq 'coverage-map' })[0].Map
            if ($null -ne $mapResult) { Write-Host ('MAP covered={0} live-only={1} gap={2}' -f $mapResult.Covered, $mapResult.LiveOnly, $mapResult.Gap) }
            else { Write-Host 'MAP covered=n/a live-only=n/a gap=n/a' }
            $allPass = @($results | Where-Object { -not $_.Ok }).Count -eq 0
            if ($allPass -and $known -and $trxResult.Failed -eq 0 -and $trxResult.Skipped -eq 0) { Write-Host 'GATE PASS'; $gateExit = 0 }
            else { Write-Host 'GATE FAIL' }
        }
    }
}
finally {
    if ($held) { $lock.Mutex.ReleaseMutex() }
    if ($null -ne $lock) { $lock.Mutex.Dispose() }
}
exit $gateExit
