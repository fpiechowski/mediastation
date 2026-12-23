if ($MyInvocation.InvocationName -ne '.') { throw 'start.ps1 is dot-sourced by tools/live-run.ps1; run that script.' }

# The start part of tools/live-run.ps1 (ticket 6.17, AD-21 steps 1, 3, 4, 5, 6 and 7, "Done when" 3 and 4 of epic-zywy-bieg-raz-na-epike): the real path of a run. The pipeline of report.ps1
# (Invoke-LiveRunPipeline) has the seams of the idle check, the lock, L5 and the gate mutex; this file gives them their real versions, refuses a run that must not start, makes the worktree of
# the run on `master` with its build, and runs every call (a check, an L5 call, a step of the build) through one runner of processes with a time limit. The script that dot-sources this file has already
# imported tools/MediaStation.Checks.psm1 (Start-CheckChildProcess, Read-IdleMachineConfig) and dot-sourced plan.ps1, l5.ps1, report.ps1, idle.ps1, lock.ps1 and mutex.ps1; this file keeps no copy of their rules.
# `$script:LiveRunBrokenRule` is declared in plan.ps1; here -BreakRule `live-run-key`, `worktree-check`, `build-stop`, `call-limit` and `input-stop` turn one rule wrong (test only).
#
# The order of a real run (Invoke-LiveRunStart), from AD-21:
#   (0) the trigger and the scope are a pair of AD-22; (1) the refusal: first the switch, then the linked worktree; a refusal does nothing else: no idle decision, no lock, no worktree, no build, no report
#   folder; (2) the SHA of `refs/heads/master`, the map and the config of that SHA (`git show`); (3) the pipeline: the idle decision, the lock, -Prepare (the worktree of the run and its build), the idle decision
#   after the build, [the gate mutex for L5], the calls one by one, and the release of the mutex, the lock and the hook in a `finally`; then the report.
#
# The rules:
#   - The switch is the key `live_run` in the section `[workflow]` of <repo>\_bmad\custom\fp-lead-core.toml (the file of the checkout of the script). Only a bare `true` (an optional `#` comment after it) turns the run on.
#     No file, no key, another value (`"true"`, `True`, `1`), the key twice or the key outside `[workflow]` is off. No other key is read: the old key of the live checks (removed by ticket 6.18) does not start this run.
#   - The refusal prints `REFUSED <reason>: <detail>` (reason `live-run-off` or `worktree`; they are reasons of the script, not of a step, so they are not in $script:StepReasons), then `LIVE-RUN could-not-run none`, and gives exit 2.
#     A checkout of the script is a linked worktree when `--git-dir` and `--git-common-dir` of git differ; no answer of git is `worktree` (the safe direction).
#   - Every `git` call of this file runs with no GIT_* variable of the process (put back in `finally`): a parent such as a hook of git sets GIT_DIR and would send the call to another repository (DW-506).
#   - The worktree of the run is `%LOCALAPPDATA%\MediaStation\live-runs\tree`, detached on the SHA of step 2, and the build runs only in it. A folder that exists and is not a worktree of this repository is not touched (`prepare-failed`).
#     An existing worktree is put on the SHA with `checkout --detach --force` and `clean -ffdx`. A failed step, no MediaStation.exe after the publish or another HEAD is `prepare-failed` for every invocation (ticket backlog-39, AD-22; `no-build` stays the reason of a STEP line of a check).
#   - A check runs with -Root and the working folder in the worktree, with MS_FOREGROUND_LOCK_OWNER (the seam of the lock, ticket 6.12) and with no __COMPAT_LAYER (Start-CheckChildProcess, DW-476).
#   - Every call has a time limit. At the limit, and at real input of a person (the watch of the hook: Peek), Invoke-LiveRunProcess stops the whole process tree (taskkill /T) and gives the lines it has plus one
#     line `live-run: ...` (never a STEP line): the check then has no STEP line (`no-step-line`) or, with real input, the pipeline decides `user-returned`.
#   - Test only: -TestStart runs Invoke-LiveRunStart on a spec file in the temp folder (a temp git repository, fake build steps, fake seams); Get-LiveRunTestStartRefusal is its guard.

$script:LiveRunMasterRef = 'refs/heads/master'
$script:LiveRunSwitchFile = '_bmad\custom\fp-lead-core.toml'
$script:LiveRunPeekStates = @{}
$script:LiveRunInvokerStates = @{}
$script:LiveRunL5States = @{}
$script:LiveRunPrepareStates = @{}

function Read-LiveRunSwitch {
    # Pure on its file. The switch of the live run: { On; Detail } from the key `live_run` of the section `[workflow]` of the TOML file -Path (see the rules above). No parser of TOML: Windows PowerShell 5.1 has none,
    # so the file is read line by line, knowing only the headers of sections, the lines `key = value` and the multi-line strings (a line inside one is never read). Any doubt is off.
    param([string]$Path)
    $key = 'live_run'
    # -BreakRule live-run-key: the other key of the file is read. Its name is built from two parts, so that this file does not hold it as one text.
    if ($script:LiveRunBrokenRule -ceq 'live-run-key') { $key = 'live_' + 'checks' }
    $off = { param([string]$Detail) return [pscustomobject]@{ On = $false; Detail = $Detail } }
    if ([string]::IsNullOrEmpty($Path) -or -not (Test-Path -LiteralPath $Path -PathType Leaf)) { return (& $off "there is no file $Path") }
    $lines = $null
    try { $lines = [System.IO.File]::ReadAllLines($Path) } catch { return (& $off "$Path cannot be read ($($_.Exception.Message))") }
    $section = ''
    $multiline = ''
    $found = New-Object System.Collections.Generic.List[object]
    foreach ($line in $lines) {
        if ($multiline.Length -gt 0) { if ($line.Contains($multiline)) { $multiline = '' }; continue }
        $text = $line.Trim()
        if ($text.Length -eq 0 -or $text.StartsWith('#')) { continue }
        $header = [regex]::Match($text, '^\[+\s*([^\]]*?)\s*\]+\s*(#.*)?$')
        if ($header.Success) { $section = $header.Groups[1].Value; continue }
        $pair = [regex]::Match($text, '^([A-Za-z0-9_-]+)\s*=\s*(.*)$')
        if (-not $pair.Success) { continue }
        $value = $pair.Groups[2].Value
        foreach ($delimiter in @('"""', "'''")) { if (([regex]::Matches($value, [regex]::Escape($delimiter))).Count % 2 -eq 1) { $multiline = $delimiter } }
        if ($pair.Groups[1].Value -ceq $key) { $found.Add([pscustomobject]@{ Section = $section; Value = $value }) }
    }
    if ($found.Count -eq 0) { return (& $off "$key is not set in [workflow] of $Path") }
    if ($found.Count -gt 1) { return (& $off "$key is set $($found.Count) times in $Path") }
    if ($found[0].Section -cne 'workflow') { return (& $off "$key is in [$($found[0].Section)], not in [workflow], of $Path") }
    $value = [regex]::Match($found[0].Value, '^(true|false)\s*(#.*)?$')
    if (-not $value.Success) { return (& $off "$key in $Path is not a bare true or false") }
    if ($value.Groups[1].Value -cne 'true') { return (& $off "$key is false in $Path") }
    return [pscustomobject]@{ On = $true; Detail = "$key is true in $Path" }
}

function Invoke-LiveRunGit {
    # `git` with -Arguments and with no GIT_* variable of this process (DW-506): each is removed for the call and put back in `finally`. Returns { ExitCode; Lines; Errors }: the lines of stdout (read as UTF-8,
    # with no carriage return), the lines of stderr, and the exit code (-1 when git cannot be started). It never throws for a failed git.
    param([string[]]$Arguments)
    $saved = [ordered]@{}
    foreach ($entry in @([Environment]::GetEnvironmentVariables().GetEnumerator())) {
        if ([string]$entry.Key -like 'GIT_*') { $saved[[string]$entry.Key] = [string]$entry.Value }
    }
    $savedPreference = $ErrorActionPreference
    $savedEncoding = $null
    $lines = New-Object System.Collections.Generic.List[string]
    $errors = New-Object System.Collections.Generic.List[string]
    $code = -1
    try {
        foreach ($name in @($saved.Keys)) { Remove-Item -LiteralPath "Env:\$name" -ErrorAction SilentlyContinue }
        # The text of a file of git is UTF-8; the console of a child process may be another code page.
        try { $savedEncoding = [Console]::OutputEncoding; [Console]::OutputEncoding = (New-Object System.Text.UTF8Encoding $false) } catch { $savedEncoding = $null }
        $ErrorActionPreference = 'Continue'
        try {
            foreach ($item in @(& git @Arguments 2>&1)) {
                if ($item -is [System.Management.Automation.ErrorRecord]) { $errors.Add(([string]$item).TrimEnd("`r")) }
                else { $lines.Add(([string]$item).TrimEnd("`r")) }
            }
            $code = $LASTEXITCODE
        }
        catch { $errors.Add($_.Exception.Message); $code = -1 }
    }
    finally {
        $ErrorActionPreference = $savedPreference
        if ($null -ne $savedEncoding) { try { [Console]::OutputEncoding = $savedEncoding } catch { } }
        foreach ($name in @($saved.Keys)) { [Environment]::SetEnvironmentVariable([string]$name, [string]$saved[$name]) }
    }
    return [pscustomobject]@{ ExitCode = $code; Lines = $lines.ToArray(); Errors = $errors.ToArray() }
}

function Read-LiveRunGitDirs {
    # { Ok; GitDir; CommonDir } of the checkout -Root: `git rev-parse --path-format=absolute --git-dir --git-common-dir`. Not Ok when git gives no two lines (not a repository, no git).
    param([string]$Root)
    $answer = Invoke-LiveRunGit -Arguments @('-C', $Root, 'rev-parse', '--path-format=absolute', '--git-dir', '--git-common-dir')
    if ($answer.ExitCode -ne 0 -or @($answer.Lines).Count -ne 2 -or [string]::IsNullOrWhiteSpace($answer.Lines[0]) -or [string]::IsNullOrWhiteSpace($answer.Lines[1])) {
        return [pscustomobject]@{ Ok = $false; GitDir = ''; CommonDir = '' }
    }
    return [pscustomobject]@{ Ok = $true; GitDir = [string]$answer.Lines[0]; CommonDir = [string]$answer.Lines[1] }
}

function Get-LiveRunCheckoutKind {
    # Pure. `main` when the git dir and the common git dir are the same folder, `linked` when they differ (a linked worktree keeps its git dir under <common>\worktrees), `unknown` when one of them is empty.
    # -BreakRule worktree-check: a linked worktree is `main`.
    param([string]$GitDir, [string]$CommonDir)
    if ([string]::IsNullOrWhiteSpace($GitDir) -or [string]::IsNullOrWhiteSpace($CommonDir)) { return 'unknown' }
    $full = { param([string]$Path) return [System.IO.Path]::GetFullPath($Path).TrimEnd('\', '/') }
    if ((& $full $GitDir) -ieq (& $full $CommonDir)) { return 'main' }
    if ($script:LiveRunBrokenRule -ceq 'worktree-check') { return 'main' }
    return 'linked'
}

function Get-LiveRunRealPaths {
    # Pure. The folders of a real run under the local application data folder: ReportRoot = <L>\MediaStation\live-runs and Tree = <ReportRoot>\tree.
    param([string]$LocalAppData)
    $reportRoot = Join-Path (Join-Path $LocalAppData 'MediaStation') 'live-runs'
    return [pscustomobject]@{ ReportRoot = $reportRoot; Tree = (Join-Path $reportRoot 'tree') }
}

function ConvertTo-LiveRunCommandLine {
    # Pure. The arguments as one command line for Start-Process (which joins the elements of -ArgumentList with spaces and quotes none): an argument that is empty or holds a space, a tab or a quote is put in
    # quotes, with the rule of the C run time (backslashes before a quote are doubled and the quote is escaped; backslashes at the end are doubled).
    param([string[]]$Arguments = @())
    $parts = New-Object System.Collections.Generic.List[string]
    foreach ($argument in @($Arguments)) {
        $text = [string]$argument
        if ($text.Length -gt 0 -and $text -notmatch '[\s"]') { $parts.Add($text); continue }
        $builder = New-Object System.Text.StringBuilder
        [void]$builder.Append([char]34)
        $slashes = 0
        foreach ($character in $text.ToCharArray()) {
            if ($character -eq [char]92) { $slashes++; continue }
            if ($character -eq [char]34) { [void]$builder.Append([char]92, ($slashes * 2 + 1)); [void]$builder.Append([char]34); $slashes = 0; continue }
            if ($slashes -gt 0) { [void]$builder.Append([char]92, $slashes); $slashes = 0 }
            [void]$builder.Append($character)
        }
        if ($slashes -gt 0) { [void]$builder.Append([char]92, ($slashes * 2)) }
        [void]$builder.Append([char]34)
        $parts.Add($builder.ToString())
    }
    return ($parts.ToArray() -join ' ')
}

function Read-LiveRunOutputFile {
    # The lines of a file of redirected output, read as UTF-8 while another process may still hold it (a grandchild that lives on), then deleted when it can be. A file that is not there gives no line.
    param([string]$Path)
    $lines = @()
    if (Test-Path -LiteralPath $Path -PathType Leaf) {
        try {
            $stream = New-Object System.IO.FileStream($Path, [System.IO.FileMode]::Open, [System.IO.FileAccess]::Read, ([System.IO.FileShare]::ReadWrite -bor [System.IO.FileShare]::Delete))
            try {
                $reader = New-Object System.IO.StreamReader($stream, (New-Object System.Text.UTF8Encoding $false), $true)
                try { $text = $reader.ReadToEnd() } finally { $reader.Dispose() }
            }
            finally { $stream.Dispose() }
            if ($text.Length -gt 0) {
                $lines = @($text -split "`r?`n")
                if ($lines.Count -gt 0 -and $lines[$lines.Count - 1].Length -eq 0) { $lines = @($lines | Select-Object -First ($lines.Count - 1)) }
            }
        }
        catch { $lines = @() }
        Remove-Item -LiteralPath $Path -Force -ErrorAction SilentlyContinue
    }
    return $lines
}

function Invoke-LiveRunProcess {
    # The one runner of the live run (a check, an L5 call, a step of the build; DW-513). Starts -Path with -Arguments in -WorkingDirectory through Start-CheckChildProcess (no __COMPAT_LAYER, DW-476), with the
    # output in two temp files and not in pipes (a grandchild that lives on would hold a pipe open, DW-478), and looks at it every 250 ms. At the limit (-TimeoutMinutes) and when -StopWhen (a script block with no
    # argument) says $true, it stops the whole process tree (`taskkill /PID <pid> /T /F`) and goes on. Returns { Lines; ExitCode; TimedOut; Stopped; Error }: the lines of stdout and then of stderr, plus one line
    # `live-run: ...` that says why the tree was stopped (it never starts with STEP). A process that cannot be started gives one such line and ExitCode -1.
    # -BreakRule call-limit: the limit is ignored. -BreakRule input-stop: -StopWhen is ignored.
    param([string]$Path, [string[]]$Arguments = @(), [string]$WorkingDirectory = '', [double]$TimeoutMinutes = 30, [scriptblock]$StopWhen = $null)
    $folder = [System.IO.Path]::GetTempPath()
    $token = [Guid]::NewGuid().ToString('N')
    $outFile = Join-Path $folder "live-run-$token.out"
    $errFile = Join-Path $folder "live-run-$token.err"
    $commandLine = ConvertTo-LiveRunCommandLine -Arguments $Arguments
    $startArguments = @{ FilePath = $Path; RedirectStandardOutput = $outFile; RedirectStandardError = $errFile; NoNewWindow = $true }
    if ($commandLine.Length -gt 0) { $startArguments['ArgumentList'] = [string[]]@($commandLine) }
    if ($WorkingDirectory.Length -gt 0) { $startArguments['WorkingDirectory'] = $WorkingDirectory }
    $process = $null
    # No GIT_* variable of this process reaches the child (a run started from a hook of git has GIT_DIR set, and a check, npm or dotnet publish would read the wrong repository): each is removed while the child starts and put back at once.
    $savedGit = [ordered]@{}
    foreach ($entry in @([Environment]::GetEnvironmentVariables().GetEnumerator())) {
        if ([string]$entry.Key -like 'GIT_*') { $savedGit[[string]$entry.Key] = [string]$entry.Value }
    }
    try {
        # Remove-Item Env: and not SetEnvironmentVariable($name, $null): PowerShell passes $null as '' to a string argument, and the variable would stay (empty) in pwsh 7.
        foreach ($name in @($savedGit.Keys)) { Remove-Item -LiteralPath "Env:\$name" -ErrorAction SilentlyContinue }
        $process = Start-CheckChildProcess @startArguments
    }
    catch {
        foreach ($file in @($outFile, $errFile)) { Remove-Item -LiteralPath $file -Force -ErrorAction SilentlyContinue }
        return [pscustomobject]@{ Lines = @("live-run: the process could not be started: $Path ($($_.Exception.Message))"); ExitCode = -1; TimedOut = $false; Stopped = $false; Error = $_.Exception.Message }
    }
    finally { foreach ($name in @($savedGit.Keys)) { [Environment]::SetEnvironmentVariable([string]$name, [string]$savedGit[$name]) } }
    # Windows PowerShell 5.1: the exit code of a process that is not waited for is empty unless the handle is read while it runs.
    try { [void]$process.Handle } catch { }
    $limitMs = [long]([Math]::Min([double][int]::MaxValue, [Math]::Max(0.0, $TimeoutMinutes * 60 * 1000)))
    $watch = [System.Diagnostics.Stopwatch]::StartNew()
    $note = ''
    $timedOut = $false
    $stopped = $false
    try {
        while (-not $process.WaitForExit(250)) {
            if ($script:LiveRunBrokenRule -cne 'call-limit' -and $watch.ElapsedMilliseconds -ge $limitMs) {
                $timedOut = $true
                $note = Format-LiveRunCallLimitNote -Minutes $TimeoutMinutes
                break
            }
            if ($null -ne $StopWhen -and $script:LiveRunBrokenRule -cne 'input-stop') {
                $realInput = $false
                try { $realInput = [bool](& $StopWhen) } catch { $realInput = $false }
                if ($realInput) { $stopped = $true; $note = 'live-run: real input during the call; its process tree was stopped'; break }
            }
        }
    }
    finally {
        # Also when the script itself is stopped (Ctrl+C) the tree of the call goes with it.
        if (-not $process.HasExited) {
            $killer = Join-Path $env:SystemRoot 'System32\taskkill.exe'
            $savedPreference = $ErrorActionPreference
            $ErrorActionPreference = 'Continue'
            try { & $killer /PID $process.Id /T /F 2>&1 | Out-Null } catch { }
            finally { $ErrorActionPreference = $savedPreference }
            try { [void]$process.WaitForExit(10000) } catch { }
        }
    }
    $exitCode = -1
    try { $exitCode = [int]$process.ExitCode } catch { $exitCode = -1 }
    $lines = New-Object System.Collections.Generic.List[string]
    foreach ($line in @(Read-LiveRunOutputFile -Path $outFile)) { $lines.Add([string]$line) }
    foreach ($line in @(Read-LiveRunOutputFile -Path $errFile)) { $lines.Add([string]$line) }
    if ($note.Length -gt 0) { $lines.Add($note) }
    return [pscustomobject]@{ Lines = $lines.ToArray(); ExitCode = $exitCode; TimedOut = $timedOut; Stopped = $stopped; Error = '' }
}

function Test-LiveRunRealInputNow {
    # $true when the watch of the input (the hook, its Peek) holds a real event now. A watch that cannot be read is no reason to stop a call: Stop of the same watch decides it at the end of the call (busy).
    param([string]$Id)
    $watch = $script:LiveRunPeekStates[$Id]
    if ($null -eq $watch) { return $false }
    try { return [bool](Get-LiveRunInputVerdict -Events @(& $watch['Peek'] '')).RealInput }
    catch { return $false }
}

function New-LiveRunPeekStop {
    # The -StopWhen of Invoke-LiveRunProcess for a watch of the input (@{ Start; Stop; Peek }); $null when the watch has no Peek (a fake watch): such a call is never stopped for input.
    param($InputWatch)
    if ($null -eq $InputWatch -or $null -eq $InputWatch['Peek']) { return $null }
    $id = [Guid]::NewGuid().ToString('N')
    $script:LiveRunPeekStates[$id] = $InputWatch
    return [scriptblock]::Create("Test-LiveRunRealInputNow -Id '$id'")
}

function Invoke-LiveRunCheckCall {
    param([string]$Id, [string]$ScriptPath, [string[]]$Arguments)
    $state = $script:LiveRunInvokerStates[$Id]
    $hostPath = (Get-Process -Id $PID).Path
    $all = @('-NoProfile', '-NonInteractive', '-ExecutionPolicy', 'Bypass', '-File', $ScriptPath) + @($Arguments | Where-Object { $null -ne $_ })
    $result = Invoke-LiveRunProcess -Path $hostPath -Arguments $all -WorkingDirectory $state.WorkingDirectory -TimeoutMinutes $state.TimeoutMinutes -StopWhen (New-LiveRunPeekStop -InputWatch $state.InputWatch)
    return $result.Lines
}

function New-LiveRunCheckInvoker {
    # The seam -Invoker of Invoke-LiveRunPipeline for the real run: a check is a child process of the same edition as this script, `-NoProfile -NonInteractive -ExecutionPolicy Bypass -File <script> <arguments>`, with
    # -WorkingDirectory as its folder, a time limit and the stop at real input (-InputWatch). It returns the lines of the call (stdout, stderr, and the line `live-run: ...` of a stop); the exit code never judges an item.
    param([string]$WorkingDirectory, [double]$TimeoutMinutes = 30, $InputWatch = $null)
    $id = [Guid]::NewGuid().ToString('N')
    $script:LiveRunInvokerStates[$id] = @{ WorkingDirectory = $WorkingDirectory; TimeoutMinutes = $TimeoutMinutes; InputWatch = $InputWatch }
    return [scriptblock]::Create("param([string]`$ScriptPath, [string[]]`$Arguments) Invoke-LiveRunCheckCall -Id '$id' -ScriptPath `$ScriptPath -Arguments `$Arguments")
}

function Invoke-LiveRunL5Call {
    param([string]$Id, $Invocation)
    $state = $script:LiveRunL5States[$Id]
    $command = $Invocation.Command
    $path = [string]$command.Path
    # `dotnet` by its path: a start of a program by name that is not an application (an alias, a function of the profile) would not work in a child process.
    if ($path -ceq 'dotnet') {
        $application = Get-Command dotnet -CommandType Application -ErrorAction SilentlyContinue | Select-Object -First 1
        if ($null -ne $application) { $path = [string]$application.Source }
    }
    $result = Invoke-LiveRunProcess -Path $path -Arguments @($command.Arguments) -WorkingDirectory $state.Root -TimeoutMinutes $state.TimeoutMinutes -StopWhen (New-LiveRunPeekStop -InputWatch $state.InputWatch)
    return $result.Lines
}

function Get-LiveRunBuildSteps {
    # Pure. The steps that build the worktree -Tree, in order: `npm-ci`, `npm-contracts` and `npm-build-page` (each `<ComSpec> /d /c npm ...` in <Tree>\web) and `dotnet-publish` (the command of
    # tools/check-browserhost-e2e.ps1: `dotnet publish src/MediaStation.App -c Release -r win-x64 --self-contained`, in <Tree>). Each step: Name, Path, Arguments, WorkingDirectory.
    param([string]$Tree, [string]$ComSpec = 'cmd.exe', [string]$Dotnet = 'dotnet')
    $web = Join-Path $Tree 'web'
    return @(
        [pscustomobject]@{ Name = 'npm-ci'; Path = $ComSpec; Arguments = [string[]]@('/d', '/c', 'npm', 'ci'); WorkingDirectory = $web }
        [pscustomobject]@{ Name = 'npm-contracts'; Path = $ComSpec; Arguments = [string[]]@('/d', '/c', 'npm', 'run', 'contracts'); WorkingDirectory = $web }
        [pscustomobject]@{ Name = 'npm-build-page'; Path = $ComSpec; Arguments = [string[]]@('/d', '/c', 'npm', 'run', 'build:page'); WorkingDirectory = $web }
        [pscustomobject]@{ Name = 'dotnet-publish'; Path = $Dotnet; Arguments = [string[]]@('publish', 'src/MediaStation.App', '-c', 'Release', '-r', 'win-x64', '--self-contained'); WorkingDirectory = $Tree }
    )
}

function Get-LiveRunExePath {
    # Pure. MediaStation.exe of the publish of the worktree -Tree (the path that tools/check-browserhost-action.ps1 uses).
    param([string]$Tree)
    return (Join-Path $Tree 'src\MediaStation.App\bin\Release\net10.0-windows\win-x64\publish\MediaStation.exe')
}

function Invoke-LiveRunBuildStep {
    # The real runner of one step of the build (-Step of Get-LiveRunBuildSteps): Invoke-LiveRunProcess with the time limit of the step and no watch of the input (the build has none; the machine is decided again after it).
    # Returns { ExitCode; Lines; TimedOut; Error }.
    param($Step, [double]$TimeoutMinutes = 30)
    $path = [string]$Step.Path
    if ($path -ceq 'dotnet') {
        $application = Get-Command dotnet -CommandType Application -ErrorAction SilentlyContinue | Select-Object -First 1
        if ($null -ne $application) { $path = [string]$application.Source }
    }
    $result = Invoke-LiveRunProcess -Path $path -Arguments @($Step.Arguments) -WorkingDirectory ([string]$Step.WorkingDirectory) -TimeoutMinutes $TimeoutMinutes
    return [pscustomobject]@{ ExitCode = $result.ExitCode; Lines = $result.Lines; TimedOut = $result.TimedOut; Error = $result.Error }
}

function Get-LiveRunRegisteredTrees {
    # The folders that git lists as worktrees of the repository -RepoRoot, as full paths (`git worktree list --porcelain`); $null when git cannot answer.
    param([string]$RepoRoot)
    $answer = Invoke-LiveRunGit -Arguments @('-C', $RepoRoot, 'worktree', 'list', '--porcelain')
    if ($answer.ExitCode -ne 0) { return $null }
    $paths = New-Object System.Collections.Generic.List[string]
    foreach ($line in $answer.Lines) {
        if ($line.StartsWith('worktree ', [StringComparison]::Ordinal)) { $paths.Add([System.IO.Path]::GetFullPath($line.Substring('worktree '.Length)).TrimEnd('\', '/')) }
    }
    return $paths.ToArray()
}

function Invoke-LiveRunPrepare {
    # The worktree of the run and its build (AD-21 step 3). -Tree is put on -Sha: a worktree that is registered and is there gets `checkout --detach --force <sha>` and `clean -ffdx` (no old node_modules, bin, obj or
    # generated file); one that is registered and is not there gets `worktree add --force`; one that is not registered gets `worktree add --detach <tree> <sha>`; a folder that exists and is not a worktree of
    # -RepoRoot is an error and is not changed. Then HEAD of the tree must be -Sha, the steps of Get-LiveRunBuildSteps run in order up to the first one that fails (-StepRunner, a script block, param($Step), returns
    # { ExitCode; Lines; TimedOut; Error }; the default is Invoke-LiveRunBuildStep), and MediaStation.exe must be in the publish folder. Returns { Ok; Sha; Tree; Steps; Error }; Steps are { name; exitCode; seconds;
    # timedOut; error } of the steps that ran. The script never retries and never deletes a folder that is not its worktree.
    param([string]$RepoRoot, [string]$Tree, [string]$Sha, [scriptblock]$StepRunner = $null, [double]$StepTimeoutMinutes = 30)
    $steps = New-Object System.Collections.Generic.List[object]
    $fail = { param([string]$Text) return [pscustomobject]@{ Ok = $false; Sha = $Sha; Tree = $Tree; Steps = $steps.ToArray(); Error = $Text } }
    $treeFull = [System.IO.Path]::GetFullPath($Tree).TrimEnd('\', '/')
    $registered = Get-LiveRunRegisteredTrees -RepoRoot $RepoRoot
    if ($null -eq $registered) { return (& $fail 'git cannot list the worktrees of the repository') }
    $isRegistered = (@($registered | Where-Object { $_ -ieq $treeFull }).Count -gt 0)
    $exists = Test-Path -LiteralPath $Tree
    if ($exists -and -not $isRegistered) { return (& $fail "the folder $Tree exists and is not a worktree of this repository; it is not touched") }
    # A registered folder with no `.git` of its own would make git look at a repository above it: it is not touched.
    if ($exists -and -not (Test-Path -LiteralPath (Join-Path $Tree '.git'))) { return (& $fail "the folder $Tree is registered as a worktree but has no .git; it is not touched") }
    if ($exists) {
        $checkout = Invoke-LiveRunGit -Arguments @('-C', $Tree, 'checkout', '--detach', '--force', $Sha)
        if ($checkout.ExitCode -ne 0) { return (& $fail "git checkout of $Sha in the worktree failed: $((@($checkout.Errors) + @($checkout.Lines)) -join ' | ')") }
        $clean = Invoke-LiveRunGit -Arguments @('-C', $Tree, 'clean', '-ffdx')
        if ($clean.ExitCode -ne 0) { return (& $fail "git clean in the worktree failed: $((@($clean.Errors) + @($clean.Lines)) -join ' | ')") }
    }
    else {
        # A tree that is registered and whose folder is gone is made again with `--force`; `worktree prune` is not used, because it would drop the records of every other worktree whose folder is missing at that moment.
        $addArguments = @('-C', $RepoRoot, 'worktree', 'add', '--detach')
        if ($isRegistered) { $addArguments += '--force' }
        $addArguments += @($Tree, $Sha)
        $add = Invoke-LiveRunGit -Arguments $addArguments
        if ($add.ExitCode -ne 0) { return (& $fail "git worktree add of $Tree failed: $((@($add.Errors) + @($add.Lines)) -join ' | ')") }
    }
    $head = Invoke-LiveRunGit -Arguments @('-C', $Tree, 'rev-parse', 'HEAD')
    $headText = $(if ($head.ExitCode -eq 0 -and @($head.Lines).Count -gt 0) { ([string]$head.Lines[0]).Trim() } else { '' })
    if ($headText -cne $Sha) { return (& $fail "HEAD of the worktree is [$headText], not $Sha") }
    foreach ($step in @(Get-LiveRunBuildSteps -Tree $Tree -ComSpec $(if ([string]::IsNullOrEmpty($env:ComSpec)) { 'cmd.exe' } else { $env:ComSpec }))) {
        $watch = [System.Diagnostics.Stopwatch]::StartNew()
        $result = $null
        $problem = ''
        try { $result = $(if ($null -ne $StepRunner) { & $StepRunner $step } else { Invoke-LiveRunBuildStep -Step $step -TimeoutMinutes $StepTimeoutMinutes }) }
        catch { $problem = $_.Exception.Message }
        $exitCode = $(if ($null -ne $result -and $null -ne $result.ExitCode) { [int]$result.ExitCode } else { -1 })
        $timedOut = ($null -ne $result -and $true -eq [bool]$result.TimedOut)
        # -BreakRule build-stop: a step that fails does not stop the build.
        $failed = ($problem.Length -gt 0 -or $null -eq $result -or $exitCode -ne 0 -or $timedOut -or ($null -ne $result.Error -and ([string]$result.Error).Length -gt 0))
        if ($failed -and $problem.Length -eq 0) {
            $last = $(if ($null -ne $result -and @($result.Lines).Count -gt 0) { " (last line: $([string]@($result.Lines)[-1]))" } else { '' })
            $problem = $(if ($timedOut) { "step $($step.Name) passed its time limit" } elseif ($null -ne $result -and ([string]$result.Error).Length -gt 0) { "step $($step.Name) could not run: $($result.Error)" } else { "step $($step.Name) ended with exit code $exitCode$last" })
        }
        $steps.Add([ordered]@{ name = [string]$step.Name; exitCode = $exitCode; seconds = [Math]::Round($watch.Elapsed.TotalSeconds, 1); timedOut = $timedOut; error = $(if ($failed) { $problem } else { $null }) })
        if ($failed -and $script:LiveRunBrokenRule -cne 'build-stop') { return (& $fail $problem) }
    }
    if (-not (Test-Path -LiteralPath (Get-LiveRunExePath -Tree $Tree) -PathType Leaf)) { return (& $fail "MediaStation.exe is not in the publish folder of the worktree: $(Get-LiveRunExePath -Tree $Tree)") }
    return [pscustomobject]@{ Ok = $true; Sha = $Sha; Tree = $Tree; Steps = $steps.ToArray(); Error = '' }
}

function Invoke-LiveRunPrepareFromState {
    param([string]$Id)
    $state = $script:LiveRunPrepareStates[$Id]
    return (Invoke-LiveRunPrepare -RepoRoot $state.RepoRoot -Tree $state.Tree -Sha $state.Sha -StepRunner $state.StepRunner -StepTimeoutMinutes $state.StepTimeoutMinutes)
}

function Get-LiveRunStartRefusal {
    # The refusal of AD-21 step 1, in its order: the switch first, then the linked worktree. Returns { Refused; Reason; Detail }; it reads one file of the checkout and asks git, and starts nothing.
    param([string]$RepoRoot)
    $switch = Read-LiveRunSwitch -Path (Join-Path $RepoRoot $script:LiveRunSwitchFile)
    if (-not $switch.On) { return [pscustomobject]@{ Refused = $true; Reason = 'live-run-off'; Detail = $switch.Detail } }
    $dirs = Read-LiveRunGitDirs -Root $RepoRoot
    $kind = $(if ($dirs.Ok) { Get-LiveRunCheckoutKind -GitDir $dirs.GitDir -CommonDir $dirs.CommonDir } else { 'unknown' })
    if ($kind -ceq 'main') { return [pscustomobject]@{ Refused = $false; Reason = ''; Detail = '' } }
    $detail = $(if ($kind -ceq 'linked') { "the checkout $RepoRoot is a linked worktree (git dir $($dirs.GitDir), common git dir $($dirs.CommonDir)); the run starts from the main checkout" } else { "git does not say which checkout $RepoRoot is; the run starts from the main checkout" })
    return [pscustomobject]@{ Refused = $true; Reason = 'worktree'; Detail = $detail }
}

function Get-LiveRunShownText {
    # The text of a file of the commit -Sha of -RepoRoot (`git show <sha>:<path>`), the lines joined with `\n`, no BOM; $null when git cannot show it.
    param([string]$RepoRoot, [string]$Sha, [string]$RelativePath)
    $shown = Invoke-LiveRunGit -Arguments @('-C', $RepoRoot, 'show', "${Sha}:${RelativePath}")
    if ($shown.ExitCode -ne 0) { return $null }
    return ((@($shown.Lines) -join "`n").TrimStart([char]0xFEFF))
}

function Invoke-LiveRunStart {
    # The real run (AD-21), in the order of the header: the pair -Trigger and -Scope, the refusal, the SHA of `master`, the map and the config of that SHA, then Invoke-LiveRunPipeline with -Root = the worktree -Tree,
    # -Sha, the real check invoker and -Prepare. -Seams is the hashtable of the seams (IdleFacts, InputWatch, Lock, L5Invoker, GateMutexName, GateMutexWaitMinutes and, when it has it, IdleConfig; the self-test gives the
    # fake ones, New-LiveRunRealSeams the real ones); without IdleConfig it is the section of this machine in the config of the SHA. -StepRunner is the seam of the steps of the build (see Invoke-LiveRunPrepare).
    # -Trigger probe (ticket 7.7): the same order, but the one item is the drift probe (tools/live-run/probe.ps1); the map is read but not planned, `allowLocked` comes from tools/drift-probe.config.json of the SHA, and the seam
    # -Seams.ProbeRunner (default: New-LiveRunProbeRunner) runs its three tools with the limit of a call for each. Ticket 7.11 (DW-554): the seam -Seams.ProbeSummary (default: New-LiveRunProbeSummaryRunner, limit of
    # one minute, no stop at input) runs `summary` once after the run (Invoke-LiveRunPipeline, report.ps1); `--out` is the default of the pipeline, `drift-probe` beside -ReportRoot, so -SummaryOut is not passed here.
    # -Trigger measure (ticket 7.9): the same order, but the one item is the measurement of the screens (tools/live-run/measure.ps1); the map is read but not planned. `allowLocked` is the switch -AllowLocked of the call and
    # nothing else (the file tools/drift-probe.config.json is not read for it, AD-21); -AllowLocked with any other trigger is an error of the call (`live-run: -AllowLocked is only for -Trigger measure`, exit 2, nothing starts).
    # The seam -Seams.ProbeRunner (default: New-LiveRunProbeRunner) runs its one tool, `capture --measure`.
    # -CallTimeoutMinutes is the limit of a check; -StepTimeoutMinutes the limit of a step of the build (both 30). Returns the exit code: 0, 1 or 2; a failure of the script itself is a message on stderr,
    # the last line `LIVE-RUN could-not-run none` and 2, never an exception.
    param([string]$Trigger, [string]$Scope = '', [string]$RepoRoot, [string]$Tree, [string]$ReportRoot, [hashtable]$Seams, [scriptblock]$StepRunner = $null,
        [scriptblock]$Clock = { [datetime]::UtcNow }, [double]$CallTimeoutMinutes = 30, [double]$StepTimeoutMinutes = 30, [switch]$AllowLocked)
    try {
        if (-not (Test-LiveRunTriggerScope -Trigger $Trigger -Scope $Scope)) { throw "live-run: the trigger '$Trigger' with the scope '$Scope' is not one of epic+epic-<slug>, backlog+backlog, probe, measure" }
        # Ticket 7.9: the switch is for the measurement only. An error of the call, before the refusal, the SHA, the folder of the run and the lock: a person who gives it to the probe would think that it works there.
        if ($AllowLocked -and $Trigger -cne 'measure') { throw 'live-run: -AllowLocked is only for -Trigger measure' }
        $refusal = Get-LiveRunStartRefusal -RepoRoot $RepoRoot
        if ($refusal.Refused) {
            Write-Host "REFUSED $($refusal.Reason): $($refusal.Detail)"
            Write-Host (Format-LiveRunLine -Verdict 'could-not-run' -Path '')
            return 2
        }
        $shaAnswer = Invoke-LiveRunGit -Arguments @('-C', $RepoRoot, 'rev-parse', '--verify', "$($script:LiveRunMasterRef)^{commit}")
        $sha = $(if ($shaAnswer.ExitCode -eq 0 -and @($shaAnswer.Lines).Count -gt 0) { ([string]$shaAnswer.Lines[0]).Trim() } else { '' })
        if ($sha -cnotmatch '^[0-9a-f]{40}\z') { throw "live-run: git cannot find $($script:LiveRunMasterRef) in $RepoRoot; the run is built from master" }
        $mapText = Get-LiveRunShownText -RepoRoot $RepoRoot -Sha $sha -RelativePath 'tools/coverage-map.json'
        if ($null -eq $mapText) { throw "live-run: git cannot show tools/coverage-map.json at $sha" }
        $configText = Get-LiveRunShownText -RepoRoot $RepoRoot -Sha $sha -RelativePath 'tools/live-run.config.json'
        $items = @(Read-LiveRunMap -Text $mapText)
        $extra = $(if ($null -ne $configText) { @(Read-LiveRunConfig -Text $configText) } else { @() })
        $arguments = @{}
        foreach ($name in @('IdleFacts', 'InputWatch', 'Lock', 'L5Invoker', 'GateMutexName', 'GateMutexWaitMinutes', 'ProbeRunner', 'ProbeSummary')) { if ($Seams.ContainsKey($name)) { $arguments[$name] = $Seams[$name] } }
        if ($Seams.ContainsKey('IdleConfig')) { $arguments['IdleConfig'] = $Seams['IdleConfig'] }
        else {
            $arguments['IdleConfig'] = $null
            if ($null -ne $configText) {
                $temp = Join-Path ([System.IO.Path]::GetTempPath()) ('live-run-config-' + [Guid]::NewGuid().ToString('N') + '.json')
                [System.IO.File]::WriteAllText($temp, $configText)
                try { $arguments['IdleConfig'] = Read-IdleMachineConfig -Path $temp } finally { Remove-Item -LiteralPath $temp -Force -ErrorAction SilentlyContinue }
            }
        }
        # Ticket 7.7: a probe reads `allowLocked` (kept in $probeAllowLocked: PowerShell variable names ignore case, so $allowLocked would be the switch) from tools/drift-probe.config.json of the same commit (AD-21; no file or no `true` is false) and, without a seam of its own (the self-test gives a fake one), gets the real
        # runner of its three Node tools in the tree of the run.
        $probeAllowLocked = $false
        if ($Trigger -ceq 'probe') {
            $probeAllowLocked = [bool](Read-LiveRunProbeConfig -Text (Get-LiveRunShownText -RepoRoot $RepoRoot -Sha $sha -RelativePath 'tools/drift-probe.config.json')).AllowLocked
        }
        # Ticket 7.9: the measurement takes `allowLocked` from the switch of the call only, never from the config of the commit.
        elseif ($Trigger -ceq 'measure') { $probeAllowLocked = [bool]$AllowLocked }
        if (($Trigger -ceq 'probe' -or $Trigger -ceq 'measure') -and -not $arguments.ContainsKey('ProbeRunner')) { $arguments['ProbeRunner'] = New-LiveRunProbeRunner -Tree $Tree -TimeoutMinutes $CallTimeoutMinutes -InputWatch $Seams['InputWatch'] }
        if ($Trigger -ceq 'probe' -and -not $arguments.ContainsKey('ProbeSummary')) { $arguments['ProbeSummary'] = New-LiveRunProbeSummaryRunner -Tree $Tree }
        $invoker = New-LiveRunCheckInvoker -WorkingDirectory $Tree -TimeoutMinutes $CallTimeoutMinutes -InputWatch $Seams['InputWatch']
        $prepareId = [Guid]::NewGuid().ToString('N')
        $script:LiveRunPrepareStates[$prepareId] = @{ RepoRoot = $RepoRoot; Tree = $Tree; Sha = $sha; StepRunner = $StepRunner; StepTimeoutMinutes = $StepTimeoutMinutes }
        $prepare = [scriptblock]::Create("Invoke-LiveRunPrepareFromState -Id '$prepareId'")
        $code = @(Invoke-LiveRunPipeline -Items $items -ExtraArguments $extra -Root $Tree -ReportRoot $ReportRoot -Trigger $Trigger -Scope $Scope -Invoker $invoker -Clock $Clock -Sha $sha -Prepare $prepare -AllowLocked:$probeAllowLocked @arguments) | Select-Object -Last 1
        if (@(0, 1, 2) -notcontains $code -or $code -isnot [int]) { return 2 }
        return [int]$code
    }
    catch {
        $message = $_.Exception.Message
        [Console]::Error.WriteLine($(if ($message.StartsWith('live-run:', [StringComparison]::Ordinal)) { $message } else { "live-run: $message" }))
        Write-Host (Format-LiveRunLine -Verdict 'could-not-run' -Path '')
        return 2
    }
}

function New-LiveRunRealSeams {
    # The real seams of a run (nothing starts here: each is a block or a record of state): the facts of the machine and the lock at -LockPath, the hook of the input, the L5 calls in the worktree -Tree with the limit
    # of a call and the stop at real input, and the real name of the gate mutex with the limit of 60 minutes.
    param([string]$Tree, [string]$LockPath, [double]$CallTimeoutMinutes = 30)
    $watch = New-LiveRunInputHookWatch
    return @{
        IdleFacts = (New-LiveRunIdleFactsReader -LockPath $LockPath)
        InputWatch = $watch
        Lock = (New-LiveRunLockSeam -Path $LockPath)
        L5Invoker = (Get-LiveRunDefaultL5Invoker -Root $Tree -TimeoutMinutes $CallTimeoutMinutes -InputWatch $watch)
        GateMutexName = $script:LiveRunGateMutexName
        GateMutexWaitMinutes = 60
    }
}

function Get-LiveRunTestStartRefusal {
    # The guard of -TestStart: the reason to refuse, or '' when it may run. -Spec is the object of the spec file, -SpecPath its path. The guard compares paths as text. It refuses a path of the spec (the file, repoRoot,
    # tree, reportRoot, lockPath) that is not in the temp folder or is in %LOCALAPPDATA%\MediaStation, a repoRoot that is the repository of the script or holds tools\live-run.ps1, the real gate mutex in the spec or in
    # -MutexName, and -BreakRule. The caller asks it once for each local application data folder it knows (-LocalAppData).
    param($Spec, [string]$SpecPath, [string]$ScriptRepoRoot, [string]$LocalAppData, [string]$MutexName = '', [string]$BreakRule = '')
    if ($BreakRule.Length -gt 0) { return "-BreakRule $BreakRule is only for -SelfTest" }
    if ([string]::IsNullOrWhiteSpace($SpecPath)) { return 'no -StartSpecPath' }
    if ([string]::IsNullOrWhiteSpace($LocalAppData)) { return 'LOCALAPPDATA is not set' }
    $full = { param([string]$Path) return [System.IO.Path]::GetFullPath($Path).TrimEnd('\', '/') }
    $temp = & $full ([System.IO.Path]::GetTempPath())
    $real = (& $full $LocalAppData) + '\MediaStation'
    $inTemp = { param([string]$Path) $f = & $full $Path; return ($f.StartsWith($temp + '\', [StringComparison]::OrdinalIgnoreCase)) }
    $inReal = { param([string]$Path) $f = & $full $Path; return ($f -ieq $real -or $f.StartsWith($real + '\', [StringComparison]::OrdinalIgnoreCase)) }
    $paths = [ordered]@{ 'the spec file' = $SpecPath }
    foreach ($name in @('repoRoot', 'tree', 'reportRoot', 'lockPath')) {
        $value = [string](Get-LiveRunPropertyValue -Object $Spec -Name $name)
        if ([string]::IsNullOrWhiteSpace($value)) { return "the spec has no $name" }
        $paths[$name] = $value
    }
    # The fake lock of the idle seams (`idle.lock.path`, `idle.lock.log`) and the log of the build are paths of the spec too.
    $idleLock = Get-LiveRunPropertyValue -Object (Get-LiveRunPropertyValue -Object $Spec -Name 'idle') -Name 'lock'
    foreach ($pair in @(@('idle.lock.path', [string](Get-LiveRunPropertyValue -Object $idleLock -Name 'path')), @('idle.lock.log', [string](Get-LiveRunPropertyValue -Object $idleLock -Name 'log')),
            @('buildLog', [string](Get-LiveRunPropertyValue -Object $Spec -Name 'buildLog')))) {
        if (-not [string]::IsNullOrWhiteSpace([string]$pair[1])) { $paths[[string]$pair[0]] = [string]$pair[1] }
    }
    foreach ($name in @($paths.Keys)) {
        $path = [string]$paths[$name]
        if (-not [System.IO.Path]::IsPathRooted($path)) { return "$name is not a full path ($path)" }
        if (-not (& $inTemp $path)) { return "$name is not in the temp folder ($path)" }
        if (& $inReal $path) { return "$name is in $real ($path)" }
    }
    $repo = & $full ([string]$paths['repoRoot'])
    if ($repo -ieq (& $full $ScriptRepoRoot)) { return "repoRoot is the repository of the script ($repo)" }
    if (Test-Path -LiteralPath (Join-Path $repo 'tools\live-run.ps1') -PathType Leaf) { return "repoRoot holds tools\live-run.ps1, so it is a checkout of this repository ($repo)" }
    $idle = Get-LiveRunPropertyValue -Object $Spec -Name 'idle'
    $gate = Get-LiveRunPropertyValue -Object $idle -Name 'gateMutex'
    $specName = [string](Get-LiveRunPropertyValue -Object $gate -Name 'name')
    foreach ($name in @($MutexName, $specName)) { if ($name.Length -gt 0 -and (Test-LiveRunRealGateMutexName -Name $name)) { return "the gate mutex $name is the real gate mutex; a test uses a name of its own" } }
    return ''
}
