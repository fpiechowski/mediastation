<#
.SYNOPSIS
    Ticket 11.18: runs the `-SelfTest` of every tools/check-*.ps1 that has one (and of tools/live-run.ps1, ticket 6.6, of tools/register-drift-probe-task.ps1, ticket 7.8, of tools/probe-moonlight.ps1, ticket 1.2, and of tools/probe-tiles.ps1, ticket 1.3), in Windows PowerShell 5.1 and in pwsh 7, and exits 0 only when every run exits 0.
    The merge check of the branches that change tools/ (`workflow.merge_checks` in _bmad/custom/fp-lead-core.toml).

.DESCRIPTION
    Which checks have a `-SelfTest` is a rule, not a list: a file tools/check-*.ps1 (no subfolder) whose script `param` block declares a parameter
    named `SelfTest` of type `[switch]` (the AST of the file, not its text). A comment that names -SelfTest, `[switch]$SelfTestOnly`, a file that is
    not `check-*` and a file in a subfolder do not count. `tools/check-checks-module.ps1` has no such parameter (it is a self-test by itself) and
    is a merge check of its own. Four files that are not `check-*` count, by their names: tools/live-run.ps1 (ticket 6.6, AD-21), tools/register-drift-probe-task.ps1 (ticket 7.8, AD-23),
    tools/probe-moonlight.ps1 (ticket 1.2 of epic-ustawienia-w-aplikacji, AD-29) and tools/probe-tiles.ps1 (ticket 1.3 of the same epic, AD-31), each with the same rule of the param block; they run after the checks, in this order, and their rows have the
    names `live-run`, `register-drift-probe-task`, `probe-moonlight` and `probe-tiles`. When such a file exists and has
    no `[switch]$SelfTest` parameter, the runner prints `FAIL <name>: tools/<name>.ps1 has no [switch]$SelfTest parameter` (for example `FAIL live-run: tools/live-run.ps1 has no [switch]$SelfTest parameter`)
    and ends with 1, also with -List (a script that no gate tests is a failure, not a skip). A new tools/*.ps1 that has a `-SelfTest` and is not `check-*` is added to the list `$script:NamedSelfTestFiles`.

    Each check runs in each edition as `<host> -NoProfile -NonInteractive -ExecutionPolicy Bypass -File <check> -SelfTest`, one after another (some
    self-tests use files of fixed names), each child with a time limit (-TimeoutMinutes): past it the runner stops the process tree of its own
    child, and the run is a FAIL. It stops no other process. A self-test starts no app, no Edge and no Netflix and does not touch the user's
    config. Per run it prints `PASS|FAIL <check> [5.1|7] <s> s`, for a FAIL the last 20 lines of the output, then
    `SELFTESTS PASS|FAIL: <n> checks x 2 editions[ + node --test (<k> files)], <total> s` and the three slowest runs. Exit code 0 = every run exited 0; 1 = a run failed, the list is
    empty or `pwsh.exe` is not found.

    The runner reads only the exit code of each run, never its lines, so a self-test may print `CASE PASS|FAIL|SKIP <case>` lines (Write-CaseResult, ticket 3.4) or the old
    formats (`PASS <case>`, `ok <case>`) alike. The self-tests of the live checks keep their format until the tickets 3.7 to 3.19 of their checks change it.

    DW-368 (ticket 13.12): after the checks, when the folder has `*.test.mjs` files (no subfolders), one run `node --test <the files>` goes through the
    same time limit and prints `PASS|FAIL node --test <s> s`. A FAIL of it (a red test, a time-out, or no `node.exe`) is a failed run, so exit code 1. The
    `-List` output stays the list of checks. The tests need no browser and no account: they run on stubs.
    Ticket 3.6 (AD-22): the same run also writes the JUnit report of `node --test` to `<OutputDir>\node-test.junit.xml` (reporter `junit`; the console keeps the `spec`
    reporter, which is the console format of `node --test` on a terminal, set by name so that it does not depend on the Node version). The gate reads that file to make the inventory of the
    runner `node`. The exit code and the line `PASS|FAIL node --test <s> s` do not change.

.PARAMETER ToolsDir
    The folder searched for checks (default: the folder of this script).

.PARAMETER List
    Print the names of the checks with a `-SelfTest` and exit 0.

.PARAMETER TimeoutMinutes
    The time limit of one run (default 30; a fraction is allowed, so a self-test can run the runner on a check that hangs).

.PARAMETER OutputDir
    Ticket 2.5: a folder for the output files of the runs (`<check>-<edition>.out.txt` and `.err.txt`, `node-test.out.txt` and `.err.txt`, and the JUnit report `node-test.junit.xml`). The runner
    creates it when it does not exist and does not delete it, so a caller can read the whole output of a run that passed (the console shows the output of a
    FAIL only). Without it the files go to a temporary folder that the runner deletes at the end.

.EXAMPLE
    powershell -NoProfile -ExecutionPolicy Bypass -File tools/run-all-check-selftests.ps1

.EXAMPLE
    pwsh -NoProfile -File tools/run-all-check-selftests.ps1 -List
#>
param(
    [string]$ToolsDir = $PSScriptRoot,
    [switch]$List,
    [ValidateRange(0.01, 600)][double]$TimeoutMinutes = 30,
    [string]$OutputDir = ''
)

# Windows PowerShell 5.1 turns a line a native child writes to stderr into a terminating error under 'Stop', which would end this run and hide the other checks.
$ErrorActionPreference = 'Continue'
$invariant = [System.Globalization.CultureInfo]::InvariantCulture

function Format-Seconds { param([double]$Value) return $Value.ToString('0.0', $invariant) }

function Test-HasSelfTestSwitch {
    # $true when the script param block of the file (its AST, not its text) has a [switch]$SelfTest parameter.
    param([string]$Path)
    $ast = [System.Management.Automation.Language.Parser]::ParseFile($Path, [ref]$null, [ref]$null)
    if ($null -eq $ast.ParamBlock) { return $false }
    foreach ($parameter in $ast.ParamBlock.Parameters) {
        $isSwitch = @($parameter.Attributes | Where-Object { $_ -is [System.Management.Automation.Language.TypeConstraintAst] -and ($_.TypeName.Name -ieq 'switch' -or $_.TypeName.FullName -ieq 'System.Management.Automation.SwitchParameter') }).Count -gt 0
        if ($parameter.Name.VariablePath.UserPath -ieq 'SelfTest' -and $isSwitch) { return $true }
    }
    return $false
}

# The files that are not `check-*` and count by their names, in this order, after the checks: live-run (ticket 6.6), register-drift-probe-task (ticket 7.8),
# probe-moonlight and probe-tiles (tickets 1.2 and 1.3 of epic-ustawienia-w-aplikacji).
$script:NamedSelfTestFiles = @('live-run', 'register-drift-probe-task', 'probe-moonlight', 'probe-tiles')

function Get-SelfTestChecks {
    # The check-*.ps1 files of the folder (no subfolders) whose script param block has a [switch]$SelfTest parameter, in name order; then, by their names,
    # the files of $script:NamedSelfTestFiles that exist in the folder and have the same parameter.
    param([string]$Folder)
    $found = New-Object System.Collections.Generic.List[object]
    foreach ($file in @(Get-ChildItem -LiteralPath $Folder -Filter 'check-*.ps1' -File | Sort-Object Name)) {
        if (Test-HasSelfTestSwitch -Path $file.FullName) { $found.Add($file) }
    }
    foreach ($named in $script:NamedSelfTestFiles) {
        $path = Join-Path $Folder ($named + '.ps1')
        if ((Test-Path -LiteralPath $path -PathType Leaf) -and (Test-HasSelfTestSwitch -Path $path)) { $found.Add((Get-Item -LiteralPath $path)) }
    }
    return $found.ToArray()
}

function Get-SelfTestProblems {
    # Each named file of $script:NamedSelfTestFiles (tickets 6.6 and 7.8) that exists and has no [switch]$SelfTest parameter: one FAIL line `FAIL <name>: tools/<name>.ps1 has no [switch]$SelfTest parameter`. No file: no problem.
    param([string]$Folder)
    $problems = New-Object System.Collections.Generic.List[string]
    foreach ($named in $script:NamedSelfTestFiles) {
        $path = Join-Path $Folder ($named + '.ps1')
        if ((Test-Path -LiteralPath $path -PathType Leaf) -and -not (Test-HasSelfTestSwitch -Path $path)) { $problems.Add(('FAIL {0}: tools/{0}.ps1 has no [switch]$SelfTest parameter' -f $named)) }
    }
    return $problems.ToArray()
}

function Stop-OwnTree {
    # Stops a process of this runner and its descendants (children first). Only called with the pid of a child this runner started.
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
    # One child process with its output in files of its own and a time limit. Returns the run: Ok, Seconds, Code, TimedOut, StartError, Output (all lines).
    param([string]$FilePath, [string]$ArgumentList, [string]$OutPath, [string]$ErrPath)
    $watch = [System.Diagnostics.Stopwatch]::StartNew()
    $process = $null
    $startError = ''
    try {
        $process = Start-Process -FilePath $FilePath -ArgumentList $ArgumentList -NoNewWindow -PassThru -RedirectStandardOutput $OutPath -RedirectStandardError $ErrPath -ErrorAction Stop
    }
    catch {
        $startError = $_.Exception.Message
    }
    $timedOut = $false
    if ($null -eq $process) {
        $code = $null
    }
    else {
        # Windows PowerShell 5.1 keeps no exit code of a process whose handle was not read while it ran.
        $handle = $process.Handle
        $timedOut = -not $process.WaitForExit([int]($TimeoutMinutes * 60 * 1000))
        if ($timedOut) { Stop-OwnTree -RootPid $process.Id; [void]$process.WaitForExit(10000) }
        $code = if ($timedOut) { -1 } else { $process.ExitCode }
    }
    $watch.Stop()
    $output = @()
    foreach ($path in @($OutPath, $ErrPath)) { if (Test-Path -LiteralPath $path) { $output += @(Get-Content -LiteralPath $path) } }
    $ok = (-not $timedOut) -and $null -ne $code -and $code -eq 0
    return [pscustomobject]@{ Started = ($null -ne $process); Ok = $ok; Seconds = $watch.Elapsed.TotalSeconds; Code = $code; TimedOut = $timedOut; StartError = $startError; Output = $output }
}

function Write-RunVerdict {
    param([string]$Name, [string]$Edition, $Run)
    $label = if ($Edition -eq '') { $Name } else { '{0} [{1}]' -f $Name, $Edition }
    $verdict = if ($Run.Ok) { 'PASS' } else { 'FAIL' }
    Write-Host ('{0} {1} {2} s' -f $verdict, $label, (Format-Seconds $Run.Seconds))
    if (-not $Run.Ok) {
        if (-not $Run.Started) { Write-Host ('     the process did not start: {0}' -f $Run.StartError) }
        elseif ($Run.TimedOut) { Write-Host ('     timed out after {0} min, the process tree was stopped' -f $TimeoutMinutes.ToString($invariant)) }
        else { Write-Host ('     exit code {0}' -f $Run.Code) }
        foreach ($line in @($Run.Output | Select-Object -Last 20)) { Write-Host ('     ' + $line) }
    }
}

if (-not (Test-Path -LiteralPath $ToolsDir -PathType Container)) { Write-Host "SELFTESTS FAIL: the folder $ToolsDir does not exist"; exit 1 }
$checks = @(Get-SelfTestChecks -Folder $ToolsDir)
$fileProblems = @(Get-SelfTestProblems -Folder $ToolsDir)
if ($List) {
    foreach ($check in $checks) { Write-Host $check.BaseName }
    foreach ($problem in $fileProblems) { Write-Host $problem }
    if ($fileProblems.Count -gt 0) { Write-Host ('SELFTESTS FAIL: {0} file problems' -f $fileProblems.Count); exit 1 }
    exit 0
}
foreach ($problem in $fileProblems) { Write-Host $problem }
if ($checks.Count -eq 0) { Write-Host "SELFTESTS FAIL: no check with a [switch]`$SelfTest parameter in $ToolsDir"; exit 1 }

$nodeFiles = @(Get-ChildItem -LiteralPath $ToolsDir -Filter '*.test.mjs' -File | Sort-Object Name)
$editions = New-Object System.Collections.Generic.List[object]
$windowsPowerShell = Join-Path $env:SystemRoot 'System32\WindowsPowerShell\v1.0\powershell.exe'
if (-not (Test-Path -LiteralPath $windowsPowerShell)) { $found = Get-Command powershell.exe -CommandType Application -ErrorAction SilentlyContinue | Select-Object -First 1; $windowsPowerShell = if ($found) { $found.Source } else { '' } }
$pwshCommand = Get-Command pwsh.exe -CommandType Application -ErrorAction SilentlyContinue | Select-Object -First 1
if ($windowsPowerShell -eq '') { Write-Host 'SELFTESTS FAIL: powershell.exe (Windows PowerShell 5.1) not found'; exit 1 }
if ($null -eq $pwshCommand) { Write-Host 'SELFTESTS FAIL: pwsh.exe (PowerShell 7) not found'; exit 1 }
$editions.Add([pscustomobject]@{ Label = '5.1'; Path = $windowsPowerShell })
$editions.Add([pscustomobject]@{ Label = '7'; Path = $pwshCommand.Source })

$keepOutput = $OutputDir -ne ''
if ($keepOutput) {
    # A relative folder is read from the current folder of the caller.
    if (-not [System.IO.Path]::IsPathRooted($OutputDir)) { $OutputDir = Join-Path (Get-Location).ProviderPath $OutputDir }
    $tempDir = [System.IO.Path]::GetFullPath($OutputDir)
}
else {
    $tempDir = Join-Path ([System.IO.Path]::GetTempPath()) ('run-all-check-selftests-' + [Guid]::NewGuid().ToString('N'))
}
[void](New-Item -ItemType Directory -Path $tempDir -Force)
$results = New-Object System.Collections.Generic.List[object]
$runStart = [System.Diagnostics.Stopwatch]::StartNew()
# Started from PowerShell 7, Windows PowerShell inherits a PSModulePath without its own modules (DW-182), so a self-test that calls Import-PowerShellDataFile
# or Get-FileHash fails in 5.1 without a regression. The children get the Machine and User values, the ones a console started from Explorer has.
$savedModulePath = $env:PSModulePath
$env:PSModulePath = (@([Environment]::GetEnvironmentVariable('PSModulePath', 'Machine'), [Environment]::GetEnvironmentVariable('PSModulePath', 'User')) | Where-Object { $_ }) -join ';'
try {
    foreach ($check in $checks) {
        foreach ($edition in $editions) {
            # Files of their own per run: a left-over grandchild of a run that timed out can still hold the files of that run open.
            $outPath = Join-Path $tempDir ('{0}-{1}.out.txt' -f $check.BaseName, $edition.Label)
            $errPath = Join-Path $tempDir ('{0}-{1}.err.txt' -f $check.BaseName, $edition.Label)
            $arguments = '-NoProfile -NonInteractive -ExecutionPolicy Bypass -File "{0}" -SelfTest' -f $check.FullName
            $run = Invoke-TimedChild -FilePath $edition.Path -ArgumentList $arguments -OutPath $outPath -ErrPath $errPath
            $results.Add([pscustomobject]@{ Check = $check.BaseName; Edition = $edition.Label; Seconds = $run.Seconds; Ok = $run.Ok })
            Write-RunVerdict -Name $check.BaseName -Edition $edition.Label -Run $run
        }
    }
    # DW-368: the `node:test` files of the folder, in one run. Without node.exe the run is a FAIL with the reason, not a skip.
    if ($nodeFiles.Count -gt 0) {
        $nodeCommand = Get-Command node.exe -CommandType Application -ErrorAction SilentlyContinue | Select-Object -First 1
        if ($null -eq $nodeCommand) {
            $run = [pscustomobject]@{ Started = $false; Ok = $false; Seconds = 0.0; Code = $null; TimedOut = $false; StartError = 'node.exe not found'; Output = @() }
        }
        else {
            # Ticket 3.6 (AD-22): the console keeps the spec reporter; the junit reporter writes node-test.junit.xml, the source of the inventory of the runner `node`.
            $nodeArguments = ('--test --test-reporter=spec --test-reporter-destination=stdout --test-reporter=junit --test-reporter-destination="{0}" ' -f (Join-Path $tempDir 'node-test.junit.xml')) + ((@($nodeFiles | ForEach-Object { '"{0}"' -f $_.FullName })) -join ' ')
            $run = Invoke-TimedChild -FilePath $nodeCommand.Source -ArgumentList $nodeArguments -OutPath (Join-Path $tempDir 'node-test.out.txt') -ErrPath (Join-Path $tempDir 'node-test.err.txt')
        }
        $results.Add([pscustomobject]@{ Check = 'node --test'; Edition = ''; Seconds = $run.Seconds; Ok = $run.Ok })
        Write-RunVerdict -Name 'node --test' -Edition '' -Run $run
    }
}
finally {
    $env:PSModulePath = $savedModulePath
    if (-not $keepOutput) { Remove-Item -LiteralPath $tempDir -Recurse -Force -ErrorAction SilentlyContinue }
}
$runStart.Stop()
$failedRuns = @($results | Where-Object { -not $_.Ok })
$total = ($results | Measure-Object -Property Seconds -Sum).Sum
$nodeNote = if ($nodeFiles.Count -gt 0) { ' + node --test ({0} files)' -f $nodeFiles.Count } else { '' }
$problemNote = if ($fileProblems.Count -gt 0) { ', {0} file problems' -f $fileProblems.Count } else { '' }
Write-Host ('SELFTESTS {0}: {1} checks x {2} editions{3}, {4} s ({5} failed runs){6}' -f $(if ($failedRuns.Count -eq 0 -and $fileProblems.Count -eq 0) { 'PASS' } else { 'FAIL' }), $checks.Count, $editions.Count, $nodeNote, (Format-Seconds $total), $failedRuns.Count, $problemNote)
Write-Host 'slowest:'
foreach ($run in @($results | Sort-Object -Property Seconds -Descending | Select-Object -First 3)) { Write-Host ('  {0}{1} {2} s' -f $run.Check, $(if ($run.Edition -eq '') { '' } else { ' [' + $run.Edition + ']' }), (Format-Seconds $run.Seconds)) }
if ($failedRuns.Count -gt 0 -or $fileProblems.Count -gt 0) { exit 1 }
exit 0
