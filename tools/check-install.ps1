<#
.SYNOPSIS
    Ticket 11.1 check (AD-2, AD-13, AD-17): package -> tools/install.ps1 -> "at logon" task -> `--supervise` -> the child shows the home screen.

.DESCRIPTION
    Windows PowerShell 5.1 or PowerShell 7, no elevation. The live run installs a package of its own into a temporary folder with
    a test task, so it never touches the install of the user. Steps (each one writes a record to steps.jsonl):
      0. Preflight: foreground.lock free (`Wait-ForegroundLock`), the instance mutex `Local\MediaStation.SingleInstance` free,
         and no MediaStation.exe running from outside the temporary folder; otherwise `VERDICT could not run: <reason>` (exit 2)
         before anything is built, and nothing is stopped. The hash of the files of the user's `config\` is taken.
      1. `tools/package.ps1 -Version 0.0.0-check.<ts>`: the zip exists, its MediaStation.exe has that ProductVersion.
      2. `tools/install.ps1 -Package <zip> -InstallRoot <tmp>\install -TaskName MediaStation-Check-<unique>`: exit 0,
         <tmp>\install\<version>\MediaStation.exe; config\ data\ profiles\ logs\ in the data root `%LOCALAPPDATA%\MediaStation`
         (AD-17) and none of them in the version folder or the install root; the task (only that one is read) has exactly one
         at-logon trigger of the current user, one action <version>\MediaStation.exe with the argument `--supervise` and the
         version folder as working directory, an interactive limited principal, no time limit and priority 4.
      3. Second install of the same version: exit 0, "already installed", the exe keeps its (back-dated) timestamp.
      4. Run A: Start-ScheduledTask. The supervisor S (`--supervise`) and one child C from the same folder with
         `Win32_Process.ParentProcessId` = S, no other child of S and no WebView2Loader.dll in S; the log (from the start of the
         check) has S's `start` (`args` = ["--supervise"], the package version), C's `start` (no args, same version) and
         C's `snapshotPublished` (the home screen), no `instanceRejected`. The main window of C is closed: both stop with 0 and
         the task result is 0.
      5. Run B: the check holds the instance mutex itself, then starts the task: S starts and starts C anyway (no mutex in
         S), C logs `instanceRejected` and exits 3, S passes 3 on, the task result is 3.
      6. Run C: S is killed after C showed the home screen: C is still the only process of the folder and nothing
         new starts for 10 s.
      7. `finally`: the mutex is released, the test task is unregistered, the processes whose exe is in the temporary folder
         (and their children) are killed, the folder is removed, and the hash of `config\` is compared with step 0.
    The restart of Windows (Done when 1 of the epic) is not applicable here: the real restart goes to the user's batch acceptance
    on UM760. The verdict says so.

    Evidence goes to `%LOCALAPPDATA%\MediaStation\logs\install-evidence-<ts>`: `steps.jsonl` and the log slices of S and C.
    The child writes to the real log of the data root, as a normal start does.

    -SelfTest needs no app, task or log: the scoring functions run on `tools/fixtures/check-install.fixture.jsonl` and short
    mutations of it (one problem each), the preflight on artificial process lists, the process and task scoring on artificial
    facts, and the real `tools/install.ps1` on bad packages (a bad name, a missing file, a zip without MediaStation.exe), which
    must exit 1 and leave no install root and register nothing. Every case prints PASS or FAIL.

    Exit code: 0 = PASS, 1 = FAIL, 2 = could not run (reason in the verdict).

.PARAMETER SelfTest
    Runs the self-test and exits.

.PARAMETER LockWaitMinutes
    How long to wait for foreground.lock (default 30).

.PARAMETER LogsDir
    The log folder of the data root; the child writes there.

.PARAMETER EvidenceDir
    Evidence folder (default: <LogsDir>\install-evidence-<ts>).

.EXAMPLE
    powershell -NoProfile -ExecutionPolicy Bypass -File tools/check-install.ps1
    powershell -NoProfile -ExecutionPolicy Bypass -File tools/check-install.ps1 -SelfTest
#>
param(
    [switch]$SelfTest,
    [ValidateRange(0, 1440)][int]$LockWaitMinutes = 30,
    [string]$LogsDir = (Join-Path $env:LOCALAPPDATA 'MediaStation\logs'),
    [string]$LockPath = (Join-Path $env:LOCALAPPDATA 'MediaStation\pause-measure\foreground.lock'),
    [string]$EvidenceDir = ''
)

$ErrorActionPreference = 'Stop'
Import-Module (Join-Path $PSScriptRoot 'MediaStation.Checks.psm1') -Force -DisableNameChecking
Set-ChecksPSModulePath

$repoRoot = Split-Path -Parent $PSScriptRoot
$MutexName = 'Local\MediaStation.SingleInstance'
$DataFolders = @('config', 'data', 'profiles', 'logs')
$psExe = (Get-Process -Id $PID).Path
$utf8 = New-Object System.Text.UTF8Encoding $false

function Stop-CouldNotRun { param([string]$Reason) Write-Host "VERDICT could not run: $Reason" -ForegroundColor Yellow; exit 2 }

# --- Scoring: pure functions, shared by the live run and -SelfTest ---

function ConvertTo-UtcOffset {
    param([object]$Value)
    if ($Value -is [DateTime]) { return ([DateTimeOffset]$Value).ToUniversalTime() }
    return [DateTimeOffset]::Parse([string]$Value, [System.Globalization.CultureInfo]::InvariantCulture, [System.Globalization.DateTimeStyles]::AssumeUniversal).ToUniversalTime()
}

function Test-PathUnder {
    # Case-insensitive prefix test on a folder boundary; a path that cannot be read is under nothing.
    param([string]$Path, [string]$Folder)
    if ([string]::IsNullOrEmpty($Path) -or [string]::IsNullOrEmpty($Folder)) { return $false }
    return $Path.StartsWith($Folder.TrimEnd('\') + '\', [StringComparison]::OrdinalIgnoreCase)
}

function Get-PreflightReason {
    # '' when it is safe to run: the mutex is free and every MediaStation.exe runs from under $TempRoot (an earlier run of this check).
    param([bool]$MutexExists, [object[]]$Processes, [string]$TempRoot)
    if ($MutexExists) { return 'the instance mutex Local\MediaStation.SingleInstance is held: another MediaStation instance runs' }
    foreach ($process in @($Processes)) {
        if (Test-PathUnder -Path $process.ExecutablePath -Folder $TempRoot) { continue }
        if ([string]::IsNullOrEmpty($process.ExecutablePath)) { return "a MediaStation.exe runs and its path cannot be read (pid $($process.ProcessId))" }
        return "MediaStation.exe already runs (pid $($process.ProcessId), $($process.ExecutablePath))"
    }
    return ''
}

function ConvertTo-Entries {
    param([string[]]$Lines)
    return @($Lines | Where-Object { $_.Trim().Length -gt 0 } | ForEach-Object { $_ | ConvertFrom-Json })
}

function Get-SupervisedRunProblems {
    # S = the entries of the supervisor's run (start .. its own stop, the child's run nested in it), C = the child's run.
    # Kind 'home': the child shows the home screen and both close with 0. Kind 'busy': the instance mutex was held, so the
    # child is rejected with 3 and the supervisor passes 3 on. -NotBefore is the start of the check: older entries are not this run.
    param([object[]]$SEntries, [object[]]$CEntries, [string]$Version, [DateTimeOffset]$NotBefore, [ValidateSet('home', 'busy')][string]$Kind)
    $problems = New-Object System.Collections.Generic.List[string]
    $expectedExit = if ($Kind -ceq 'busy') { 3 } else { 0 }

    $sStarts = @($SEntries | Where-Object { $_.msg -ceq 'start' })
    if ($sStarts.Count -eq 0) { $problems.Add('supervisor: no start entry') }
    else {
        $data = $sStarts[0].data
        $argList = @($data.args | ForEach-Object { [string]$_ })
        if ($argList.Count -ne 1 -or $argList[0] -cne '--supervise') { $problems.Add("supervisor: start args [$($argList -join ' ')], expected [--supervise]") }
        if ([string]$data.version -cne $Version) { $problems.Add("supervisor: start version '$($data.version)', expected '$Version'") }
        if ((ConvertTo-UtcOffset $sStarts[0].ts) -lt $NotBefore) { $problems.Add('supervisor: the start entry is older than this check') }
    }

    $cStarts = @($CEntries | Where-Object { $_.msg -ceq 'start' })
    $started = @($SEntries | Where-Object { $_.msg -ceq 'superviseChildStarted' })
    if ($started.Count -ne 1) { $problems.Add("supervisor: $($started.Count) superviseChildStarted entries, expected 1") }
    if ($cStarts.Count -eq 0) { $problems.Add('child: no start entry') }
    else {
        $data = $cStarts[0].data
        $argList = @($data.args | ForEach-Object { [string]$_ })
        if ($argList.Count -ne 0) { $problems.Add("child: start args [$($argList -join ' ')], expected none") }
        if ([string]$data.version -cne $Version) { $problems.Add("child: start version '$($data.version)', expected '$Version'") }
        if ($started.Count -eq 1 -and [int]$started[0].data.pid -ne [int]$data.pid) { $problems.Add("supervisor started pid $($started[0].data.pid), the child's start says pid $($data.pid)") }
    }

    $rejected = @($CEntries | Where-Object { $_.msg -ceq 'instanceRejected' })
    $snapshots = @($CEntries | Where-Object { $_.msg -ceq 'snapshotPublished' })
    if ($Kind -ceq 'home') {
        if ($rejected.Count -ne 0) { $problems.Add("child: $($rejected.Count) instanceRejected entries, expected none") }
        if ($snapshots.Count -lt 1) { $problems.Add('child: no snapshotPublished after its start (the home screen got no snapshot)') }
    }
    else {
        if ($rejected.Count -ne 1) { $problems.Add("child: $($rejected.Count) instanceRejected entries, expected 1") }
        if ($snapshots.Count -ne 0) { $problems.Add('child: snapshotPublished although the mutex was held') }
    }

    $exited = @($SEntries | Where-Object { $_.msg -ceq 'superviseChildExited' })
    if ($exited.Count -ne 1) { $problems.Add("supervisor: $($exited.Count) superviseChildExited entries, expected 1") }
    elseif ([int]$exited[0].data.exitCode -ne $expectedExit) { $problems.Add("supervisor: superviseChildExited exitCode $($exited[0].data.exitCode), expected $expectedExit") }

    $cStops = @($CEntries | Where-Object { $_.msg -ceq 'stop' })
    if ($cStops.Count -eq 0) { $problems.Add('child: no stop entry') }
    elseif ([int]$cStops[-1].data.exitCode -ne $expectedExit) { $problems.Add("child: stop exitCode $($cStops[-1].data.exitCode), expected $expectedExit") }

    # The supervisor's run ends at its own stop, so the last stop of its slice is its own; the child's stop is the one before it.
    $sStops = @($SEntries | Where-Object { $_.msg -ceq 'stop' })
    if ($sStops.Count -lt 2) { $problems.Add('supervisor: no stop entry of its own') }
    elseif ([int]$sStops[-1].data.exitCode -ne $expectedExit) { $problems.Add("supervisor: stop exitCode $($sStops[-1].data.exitCode), expected $expectedExit") }
    return $problems.ToArray()
}

function Get-ParentageProblems {
    # S and C are Win32_Process-like objects: ProcessId, ParentProcessId, ExecutablePath, CommandLine.
    param([object]$Supervisor, [object]$Child, [string]$VersionDir, [object[]]$ChildrenOfSupervisor)
    $problems = New-Object System.Collections.Generic.List[string]
    if (-not (Test-PathUnder -Path $Supervisor.ExecutablePath -Folder $VersionDir)) { $problems.Add('supervisor: the exe is not in the version folder') }
    if (-not (Test-PathUnder -Path $Child.ExecutablePath -Folder $VersionDir)) { $problems.Add('child: the exe is not in the version folder') }
    if ([int]$Child.ParentProcessId -ne [int]$Supervisor.ProcessId) { $problems.Add("child: ParentProcessId $($Child.ParentProcessId), expected the supervisor $($Supervisor.ProcessId)") }
    if ([string]$Child.CommandLine -match '--supervise') { $problems.Add('child: the command line has --supervise') }
    if (@($ChildrenOfSupervisor).Count -ne 1) { $problems.Add("supervisor: $(@($ChildrenOfSupervisor).Count) child processes, expected 1") }
    return $problems.ToArray()
}

function Get-TaskProblems {
    # Facts of the test task (see Get-TaskFacts): one at-logon trigger of the user, one `--supervise` action, the kiosk settings.
    param([object]$Facts, [string]$ExePath, [string]$VersionDir, [string]$User)
    $problems = New-Object System.Collections.Generic.List[string]
    if (@($Facts.TriggerClasses).Count -ne 1 -or @($Facts.TriggerClasses)[0] -cne 'MSFT_TaskLogonTrigger') { $problems.Add("task: triggers [$(@($Facts.TriggerClasses) -join ',')], expected one MSFT_TaskLogonTrigger") }
    elseif ([string]$Facts.TriggerUser -ine $User) { $problems.Add("task: the trigger is for '$($Facts.TriggerUser)', expected '$User'") }
    if ([int]$Facts.ActionCount -ne 1) { $problems.Add("task: $($Facts.ActionCount) actions, expected 1") }
    else {
        if (([string]$Facts.Execute).Trim('"') -ine $ExePath) { $problems.Add("task: action runs '$($Facts.Execute)', expected '$ExePath'") }
        if ([string]$Facts.Arguments -cne '--supervise') { $problems.Add("task: action arguments '$($Facts.Arguments)', expected exactly --supervise") }
        if (([string]$Facts.WorkingDirectory).Trim('"').TrimEnd('\') -ine $VersionDir.TrimEnd('\')) { $problems.Add("task: working directory '$($Facts.WorkingDirectory)', expected '$VersionDir'") }
    }
    if ([string]$Facts.LogonType -cne 'Interactive') { $problems.Add("task: logon type '$($Facts.LogonType)', expected Interactive") }
    if ([string]$Facts.RunLevel -cne 'Limited') { $problems.Add("task: run level '$($Facts.RunLevel)', expected Limited") }
    if ([string]$Facts.TimeLimit -cne 'PT0S') { $problems.Add("task: execution time limit '$($Facts.TimeLimit)', expected PT0S (none)") }
    if ([int]$Facts.Priority -ne 4) { $problems.Add("task: priority $($Facts.Priority), expected 4") }
    if ([string]$Facts.MultipleInstances -cne 'IgnoreNew') { $problems.Add("task: multiple instances '$($Facts.MultipleInstances)', expected IgnoreNew") }
    return $problems.ToArray()
}

function Get-TaskFacts {
    # Reads only the task of that exact name.
    param([string]$TaskName)
    $task = Get-ScheduledTask -TaskName $TaskName
    $triggers = @($task.Triggers)
    $actions = @($task.Actions)
    return [pscustomobject]@{
        TriggerClasses = @($triggers | ForEach-Object { $_.CimClass.CimClassName })
        TriggerUser = if ($triggers.Count -gt 0) { [string]$triggers[0].UserId } else { '' }
        ActionCount = $actions.Count
        Execute = if ($actions.Count -gt 0) { [string]$actions[0].Execute } else { '' }
        Arguments = if ($actions.Count -gt 0) { [string]$actions[0].Arguments } else { '' }
        WorkingDirectory = if ($actions.Count -gt 0) { [string]$actions[0].WorkingDirectory } else { '' }
        LogonType = [string]$task.Principal.LogonType
        RunLevel = [string]$task.Principal.RunLevel
        TimeLimit = [string]$task.Settings.ExecutionTimeLimit
        Priority = [int]$task.Settings.Priority
        MultipleInstances = [string]$task.Settings.MultipleInstances
    }
}

function Get-FolderHash {
    # One hash over the relative names and the bytes of every file under a folder; 'absent' when there is no folder or no file in it
    # (install.ps1 may create an empty config\ on a machine that had none, and that is not a change of the user's files).
    param([string]$Folder)
    if (-not (Test-Path -LiteralPath $Folder -PathType Container)) { return 'absent' }
    if (@(Get-ChildItem -LiteralPath $Folder -Recurse -File).Count -eq 0) { return 'absent' }
    $sha = [System.Security.Cryptography.SHA256]::Create()
    try {
        $prefix = (Resolve-Path -LiteralPath $Folder).ProviderPath.TrimEnd('\') + '\'
        foreach ($file in @(Get-ChildItem -LiteralPath $Folder -Recurse -File | Sort-Object FullName)) {
            $nameBytes = $utf8.GetBytes($file.FullName.Substring($prefix.Length).ToLowerInvariant() + "`n")
            [void]$sha.TransformBlock($nameBytes, 0, $nameBytes.Length, $null, 0)
            $bytes = [System.IO.File]::ReadAllBytes($file.FullName)
            [void]$sha.TransformBlock($bytes, 0, $bytes.Length, $null, 0)
        }
        [void]$sha.TransformFinalBlock([byte[]]@(), 0, 0)
        return ([System.BitConverter]::ToString($sha.Hash)).Replace('-', '')
    }
    finally { $sha.Dispose() }
}

function Invoke-ToolScript {
    # Runs another tools script in a new process of the same edition; returns its exit code and its output lines.
    param([string]$Script, [string[]]$ScriptArgs)
    $result = & {
        $ErrorActionPreference = 'Continue'
        $lines = @(& $psExe -NoProfile -ExecutionPolicy Bypass -File $Script @ScriptArgs 2>&1 | ForEach-Object { "$_" })
        [pscustomobject]@{ ExitCode = $LASTEXITCODE; Output = $lines }
    }
    return $result
}

# --- Self-test ---

function Invoke-SelfTest {
    $failed = New-Object System.Collections.Generic.List[string]
    $script:caseNo = 0
    function Assert-Case {
        param([string]$Name, [bool]$Ok, [string]$Detail = '')
        $script:caseNo++
        if ($Ok) { Write-Host ("PASS {0}" -f $Name) } else { Write-Host ("FAIL {0} {1}" -f $Name, $Detail) -ForegroundColor Red; $failed.Add($Name) }
    }

    $fixture = Join-Path $PSScriptRoot 'fixtures\check-install.fixture.jsonl'
    $version = '0.0.0-selftest'
    $before = [DateTimeOffset]::Parse('2026-11-25T11:00:00Z')
    $aLines = [string[]](Get-RunEntries -Path $fixture -ProcessId 5000 -ThroughOtherStarts -Raw)
    $aChild = [string[]](Get-RunEntries -Path $fixture -ProcessId 5001 -ThroughOtherStarts -Raw)
    $bLines = [string[]](Get-RunEntries -Path $fixture -ProcessId 6000 -ThroughOtherStarts -Raw)
    $bChild = [string[]](Get-RunEntries -Path $fixture -ProcessId 6001 -ThroughOtherStarts -Raw)
    Assert-Case 'fixture slices' ($aLines.Count -eq 7 -and $aChild.Count -eq 4 -and $bLines.Count -eq 7 -and $bChild.Count -eq 3) "counts $($aLines.Count)/$($aChild.Count)/$($bLines.Count)/$($bChild.Count)"

    function Score {
        param([string[]]$S, [string[]]$C, [string]$Kind, [string]$Ver = $version, [DateTimeOffset]$NotBefore = $before)
        return @(Get-SupervisedRunProblems -SEntries (ConvertTo-Entries $S) -CEntries (ConvertTo-Entries $C) -Version $Ver -NotBefore $NotBefore -Kind $Kind)
    }
    function Assert-One {
        param([string]$Name, [object[]]$Problems, [string]$Needle)
        Assert-Case $Name ($Problems.Count -eq 1 -and $Problems[0] -like "*$Needle*") "got $($Problems.Count): $($Problems -join ' | ')"
    }

    Assert-Case 'run A fixture has no problems' (@(Score $aLines $aChild 'home').Count -eq 0) (Score $aLines $aChild 'home' | Out-String)
    Assert-Case 'run B fixture has no problems' (@(Score $bLines $bChild 'busy').Count -eq 0) (Score $bLines $bChild 'busy' | Out-String)
    Assert-One 'A without snapshotPublished' (Score ($aLines | Where-Object { $_ -notlike '*snapshotPublished*' }) ($aChild | Where-Object { $_ -notlike '*snapshotPublished*' }) 'home') 'no snapshotPublished'
    $mutantChild = $aChild | ForEach-Object { $_.Replace('"pid":5001,"args":[]', '"pid":5001,"args":["--supervise"]') }
    Assert-One 'A child with --supervise in args' (Score $aLines $mutantChild 'home') 'child: start args'
    $mutantChild = $aChild | ForEach-Object { $_.Replace('"version":"0.0.0-selftest","pid":5001', '"version":"9.9.9","pid":5001') }
    Assert-One 'A child with a wrong version' (Score $aLines $mutantChild 'home') 'child: start version'
    $rejectedLine = '{"ts":"2026-11-25T12:00:01.000Z","level":"warn","src":"app","msg":"instanceRejected","data":{"mode":"run"}}'
    Assert-One 'A with instanceRejected' (Score $aLines (@($aChild[0]) + @($rejectedLine) + @($aChild[1..($aChild.Count - 1)])) 'home') 'instanceRejected'
    $mutantS = @($aLines[0..($aLines.Count - 2)]) + @($aLines[-1].Replace('"exitCode":0', '"exitCode":5'))
    Assert-One 'A supervisor stop with a wrong exit code' (Score $mutantS $aChild 'home') 'supervisor: stop exitCode'
    Assert-One 'A older than the check' (Score $aLines $aChild 'home' -NotBefore ([DateTimeOffset]::Parse('2026-11-25T13:00:00Z'))) 'older than this check'
    Assert-One 'A with the supervisor killed (no own stop)' (Score @($aLines[0..($aLines.Count - 2)]) $aChild 'home') 'no stop entry of its own'
    Assert-One 'B without instanceRejected' (Score ($bLines | Where-Object { $_ -notlike '*instanceRejected*' }) ($bChild | Where-Object { $_ -notlike '*instanceRejected*' }) 'busy') 'instanceRejected'

    $sObj = [pscustomobject]@{ ProcessId = 10; ParentProcessId = 4; ExecutablePath = 'C:\t\install\1.0.0\MediaStation.exe'; CommandLine = '"C:\t\install\1.0.0\MediaStation.exe" --supervise' }
    $cObj = [pscustomobject]@{ ProcessId = 11; ParentProcessId = 10; ExecutablePath = 'C:\t\install\1.0.0\MediaStation.exe'; CommandLine = '"C:\t\install\1.0.0\MediaStation.exe"' }
    $dir = 'C:\t\install\1.0.0'
    Assert-Case 'parentage: a proper pair' (@(Get-ParentageProblems $sObj $cObj $dir @($cObj)).Count -eq 0)
    $wrongParent = $cObj.PSObject.Copy(); $wrongParent.ParentProcessId = 99
    Assert-One 'parentage: a wrong ParentProcessId' @(Get-ParentageProblems $sObj $wrongParent $dir @($cObj)) 'ParentProcessId'
    $elsewhere = $cObj.PSObject.Copy(); $elsewhere.ExecutablePath = 'C:\other\MediaStation.exe'
    Assert-One 'parentage: the child exe elsewhere' @(Get-ParentageProblems $sObj $elsewhere $dir @($cObj)) 'not in the version folder'
    Assert-One 'parentage: two children' @(Get-ParentageProblems $sObj $cObj $dir @($cObj, $wrongParent)) '2 child processes'

    Assert-Case 'preflight: nothing runs' ((Get-PreflightReason -MutexExists $false -Processes @() -TempRoot 'C:\t') -eq '')
    Assert-Case 'preflight: an exe under the temp folder is free' ((Get-PreflightReason -MutexExists $false -Processes @($cObj) -TempRoot 'C:\t') -eq '')
    Assert-Case 'preflight: an exe elsewhere stops it' ((Get-PreflightReason -MutexExists $false -Processes @($elsewhere) -TempRoot 'C:\t') -like 'MediaStation.exe already runs*')
    Assert-Case 'preflight: an exe with no readable path stops it' ((Get-PreflightReason -MutexExists $false -Processes @([pscustomobject]@{ ProcessId = 7; ExecutablePath = $null }) -TempRoot 'C:\t') -like '*path cannot be read*')
    Assert-Case 'preflight: a held mutex stops it' ((Get-PreflightReason -MutexExists $true -Processes @() -TempRoot 'C:\t') -like '*mutex*')
    Assert-Case 'path prefix needs a folder boundary' (-not (Test-PathUnder -Path 'C:\t2\a.exe' -Folder 'C:\t'))

    $exe = 'C:\t\install\1.0.0\MediaStation.exe'
    $good = [pscustomobject]@{ TriggerClasses = @('MSFT_TaskLogonTrigger'); TriggerUser = 'PC\user'; ActionCount = 1; Execute = $exe; Arguments = '--supervise'; WorkingDirectory = $dir
        LogonType = 'Interactive'; RunLevel = 'Limited'; TimeLimit = 'PT0S'; Priority = 4; MultipleInstances = 'IgnoreNew' }
    Assert-Case 'task: the registered shape' (@(Get-TaskProblems $good $exe $dir 'PC\user').Count -eq 0)
    $bad = $good.PSObject.Copy(); $bad.Arguments = '--supervise --x'
    Assert-One 'task: extra arguments' @(Get-TaskProblems $bad $exe $dir 'PC\user') 'arguments'
    $bad = $good.PSObject.Copy(); $bad.TimeLimit = 'PT72H'
    Assert-One 'task: the default time limit' @(Get-TaskProblems $bad $exe $dir 'PC\user') 'time limit'
    $bad = $good.PSObject.Copy(); $bad.TriggerClasses = @('MSFT_TaskBootTrigger')
    Assert-One 'task: not an at-logon trigger' @(Get-TaskProblems $bad $exe $dir 'PC\user') 'triggers'

    # install.ps1 on bad packages: it must stop before it writes anything, so no install root appears and no task is reached.
    $work = Join-Path ([Environment]::GetFolderPath('LocalApplicationData')) ('Temp\ms-check-install-selftest-' + [guid]::NewGuid().ToString('N'))
    try {
        [void](New-Item -ItemType Directory -Path $work -Force)
        $installScript = Join-Path $PSScriptRoot 'install.ps1'
        $root = Join-Path $work 'install-root'
        $taskName = 'MediaStation-Check-selftest-' + [guid]::NewGuid().ToString('N')
        $badName = Join-Path $work 'package.zip'
        [System.IO.File]::WriteAllText($badName, 'x')
        $r = Invoke-ToolScript $installScript @('-Package', $badName, '-InstallRoot', $root, '-TaskName', $taskName)
        Assert-Case 'install.ps1: a bad package name exits 1, nothing written' ($r.ExitCode -eq 1 -and -not (Test-Path -LiteralPath $root)) "exit $($r.ExitCode)"
        $r = Invoke-ToolScript $installScript @('-Package', (Join-Path $work 'MediaStation-1.2.3-win-x64.zip'), '-InstallRoot', $root, '-TaskName', $taskName)
        Assert-Case 'install.ps1: a missing package exits 1, nothing written' ($r.ExitCode -eq 1 -and -not (Test-Path -LiteralPath $root)) "exit $($r.ExitCode)"
        $noExe = Join-Path $work 'MediaStation-1.2.3-win-x64.zip'
        Add-Type -AssemblyName System.IO.Compression, System.IO.Compression.FileSystem
        $archive = [System.IO.Compression.ZipFile]::Open($noExe, [System.IO.Compression.ZipArchiveMode]::Create)
        try {
            $entry = $archive.CreateEntry('readme.txt')
            $writer = New-Object System.IO.StreamWriter($entry.Open())
            try { $writer.Write('no exe here') } finally { $writer.Dispose() }
        }
        finally { $archive.Dispose() }
        $r = Invoke-ToolScript $installScript @('-Package', $noExe, '-InstallRoot', $root, '-TaskName', $taskName)
        Assert-Case 'install.ps1: a zip without MediaStation.exe exits 1, nothing written' ($r.ExitCode -eq 1 -and -not (Test-Path -LiteralPath $root)) "exit $($r.ExitCode)"
    }
    finally { if (Test-Path -LiteralPath $work) { Remove-Item -LiteralPath $work -Recurse -Force -ErrorAction SilentlyContinue } }

    Write-Host ''
    if ($failed.Count -gt 0) { Write-Host ("SELFTEST FAIL: {0} of {1} cases" -f $failed.Count, $script:caseNo) -ForegroundColor Red; return 1 }
    Write-Host ("SELFTEST PASS: {0} cases" -f $script:caseNo) -ForegroundColor Green
    return 0
}

if ($SelfTest) { exit (Invoke-SelfTest) }

# --- Live run ---

$failures = New-Object System.Collections.Generic.List[string]
$remarks = New-Object System.Collections.Generic.List[string]
$stamp = [DateTime]::UtcNow.ToString('yyyyMMddHHmmss')
$unique = "$stamp-$PID"
$localApp = [Environment]::GetFolderPath('LocalApplicationData')
$tmp = Join-Path $localApp "Temp\ms-check-install-$unique"
$taskName = "MediaStation-Check-$unique"
$version = "0.0.0-check.$stamp"
$dataRoot = Join-Path $localApp 'MediaStation'
$installRoot = Join-Path $tmp 'install'
$versionDir = Join-Path $installRoot $version
$exePath = Join-Path $versionDir 'MediaStation.exe'
$user = [System.Security.Principal.WindowsIdentity]::GetCurrent().Name
$evidenceDir = if ([string]::IsNullOrWhiteSpace($EvidenceDir)) { Join-Path $LogsDir ('install-evidence-' + $stamp) } else { $EvidenceDir }
$stepsJsonl = Join-Path $evidenceDir 'steps.jsonl'
Set-CheckContext -LogsDir $LogsDir -EvidenceDir $evidenceDir -EvidenceJsonl $stepsJsonl -LockPath $LockPath -LockWaitMinutes $LockWaitMinutes

function Complete-Step {
    param([string]$Name, [System.Collections.Generic.List[string]]$Found, [string]$Detail = '')
    $status = if ($Found.Count -gt 0) { 'fail' } else { 'pass' }
    Add-Jsonl -Record ([ordered]@{ utc = [DateTimeOffset]::UtcNow.ToString('o'); step = $Name; status = $status; problems = @($Found); detail = $Detail })
    Note ("{0}: {1}" -f $Name, $status)
    foreach ($problem in $Found) { $failures.Add("${Name}: $problem"); Note "  PROBLEM: $problem" }
}

function New-Found { return , (New-Object System.Collections.Generic.List[string]) }

function Get-CheckProcesses {
    # MediaStation.exe processes whose exe is under $Folder: only the check's own.
    param([string]$Folder)
    return @(Get-CimInstance Win32_Process -Filter "Name='MediaStation.exe'" | Where-Object { Test-PathUnder -Path $_.ExecutablePath -Folder $Folder })
}

function Find-Pair {
    # The supervisor (`--supervise` in its command line) and its child, as Win32_Process objects, or $null for what is not there yet.
    $all = Get-CheckProcesses -Folder $versionDir
    $supervisor = @($all | Where-Object { ([string]$_.CommandLine) -match '--supervise' }) | Select-Object -First 1
    $child = $null
    if ($null -ne $supervisor) { $child = @($all | Where-Object { [int]$_.ParentProcessId -eq [int]$supervisor.ProcessId }) | Select-Object -First 1 }
    return [pscustomobject]@{ Supervisor = $supervisor; Child = $child; All = $all }
}

function Get-SupervisorPidSince {
    # The pid of the newest `start` entry with --supervise in args written since $Since, or 0. The log is read as the module does it:
    # the two newest files, shared for reading, because the app keeps its log open.
    param([DateTimeOffset]$Since)
    $files = @(Get-ChildItem -LiteralPath $LogsDir -Filter 'mediastation-*.jsonl' | Sort-Object Name | Select-Object -Last 2)
    $found = 0
    foreach ($file in $files) {
        $stream = [System.IO.File]::Open($file.FullName, 'Open', 'Read', 'ReadWrite')
        try { $text = (New-Object System.IO.StreamReader($stream, [System.Text.Encoding]::UTF8)).ReadToEnd() } finally { $stream.Dispose() }
        foreach ($line in ($text -split "`n")) {
            if (-not $line.Contains('"msg":"start"') -or -not $line.Contains('--supervise')) { continue }
            try { $entry = $line | ConvertFrom-Json } catch { continue }
            if ((ConvertTo-UtcOffset $entry.ts) -ge $Since) { $found = [int]$entry.data.pid }
        }
    }
    return $found
}

function Save-RunSlices {
    param([string]$Name, [int]$SupervisorPid, [int]$ChildPid)
    [System.IO.File]::WriteAllLines((Join-Path $evidenceDir "run-$Name-supervisor.jsonl"), [string[]]@(Get-RunEntries -ProcessId $SupervisorPid -ThroughOtherStarts -Raw), $utf8)
    [System.IO.File]::WriteAllLines((Join-Path $evidenceDir "run-$Name-child.jsonl"), [string[]]@(Get-RunEntries -ProcessId $ChildPid -ThroughOtherStarts -Raw), $utf8)
}

function Stop-OwnProcesses {
    # Only processes whose exe is in the check's own temporary folder, with their children.
    if ([string]::IsNullOrEmpty($tmp)) { return }
    foreach ($process in @(Get-CheckProcesses -Folder $tmp)) {
        & { $ErrorActionPreference = 'Continue'; & taskkill.exe /PID $process.ProcessId /T /F 2>&1 | Out-Null }
    }
}

function Close-Child {
    # Closes the main window of the child (the way a user would), then waits for the supervisor to end.
    param([int]$ChildPid, [int]$SupervisorPid)
    $process = Get-Process -Id $ChildPid -ErrorAction SilentlyContinue
    if ($null -ne $process) {
        if (-not (Wait-For -Seconds 20 -Condition { $process.Refresh(); $process.MainWindowHandle -ne [IntPtr]::Zero })) { Note 'the child has no main window yet; closing it anyway' }
        [void]$process.CloseMainWindow()
    }
    return (Wait-For -Seconds 60 -What 'the supervisor ends after its child closed' -Condition { $null -eq (Get-Process -Id $SupervisorPid -ErrorAction SilentlyContinue) })
}

function Start-TestTask {
    Note "Start-ScheduledTask $taskName"
    Start-ScheduledTask -TaskName $taskName
}

# --- Preflight (before anything is built) ---

$lockReason = Wait-ForegroundLock
if ($lockReason) { Stop-CouldNotRun $lockReason }
$mutexProbe = $null
$mutexExists = [System.Threading.Mutex]::TryOpenExisting($MutexName, [ref]$mutexProbe)
if ($mutexExists) { $mutexProbe.Dispose() }
$running = @(Get-CimInstance Win32_Process -Filter "Name='MediaStation.exe'")
# $tmp does not exist yet, so any running MediaStation.exe (also a leftover of an earlier run of this check) stops the run.
$preflight = Get-PreflightReason -MutexExists $mutexExists -Processes $running -TempRoot $tmp
if ($preflight) { Stop-CouldNotRun $preflight }

[void](New-Item -ItemType Directory -Path $evidenceDir -Force)
$board = Get-CimInstance Win32_BaseBoard
$system = Get-CimInstance Win32_ComputerSystem
$configDir = Join-Path $dataRoot 'config'
$configHashBefore = Get-FolderHash -Folder $configDir
$installRootExisted = Test-Path -LiteralPath (Join-Path $localApp 'Programs\MediaStation')
Add-Jsonl -Record ([ordered]@{ utc = [DateTimeOffset]::UtcNow.ToString('o'); step = '0 preflight'; status = 'pass'; computer = $env:COMPUTERNAME; board = $board.Product; model = $system.Model; version = $version; task = $taskName; tmp = $tmp; configHash = $configHashBefore; programsFolderExisted = $installRootExisted })
Note ("machine {0} / {1} / {2}; version {3}; task {4}" -f $env:COMPUTERNAME, $board.Product, $system.Model, $version, $taskName)
$notBefore = [DateTimeOffset]::UtcNow.AddSeconds(-1)
$mutex = $null
$taskRegistered = $false

try {
    [void](New-Item -ItemType Directory -Path $tmp -Force)

    # --- 1. Package ---
    $found = New-Found
    $pkgDir = Join-Path $tmp 'pkg'
    $pkg = Invoke-ToolScript (Join-Path $PSScriptRoot 'package.ps1') @('-Version', $version, '-OutDir', $pkgDir)
    [System.IO.File]::WriteAllLines((Join-Path $evidenceDir 'package-output.txt'), [string[]]$pkg.Output, $utf8)
    $zip = Join-Path $pkgDir "MediaStation-$version-win-x64.zip"
    if ($pkg.ExitCode -ne 0) { $found.Add("package.ps1 exit $($pkg.ExitCode)") }
    elseif (-not (Test-Path -LiteralPath $zip)) { $found.Add("no zip at $zip") }
    else {
        $productVersion = (Get-Item -LiteralPath (Join-Path $pkgDir "publish-$version\MediaStation.exe")).VersionInfo.ProductVersion
        if ($productVersion -cne $version) { $found.Add("ProductVersion '$productVersion', expected '$version'") }
    }
    Complete-Step -Name '1 package' -Found $found -Detail $zip
    if ($found.Count -gt 0) { throw 'no package, the install steps cannot run' }

    # --- 2. Install ---
    $found = New-Found
    $install = Invoke-ToolScript (Join-Path $PSScriptRoot 'install.ps1') @('-Package', $zip, '-InstallRoot', $installRoot, '-TaskName', $taskName)
    [System.IO.File]::WriteAllLines((Join-Path $evidenceDir 'install-output.txt'), [string[]]$install.Output, $utf8)
    $taskRegistered = $null -ne (Get-ScheduledTask -TaskName $taskName -ErrorAction SilentlyContinue)
    if ($install.ExitCode -ne 0) { $found.Add("install.ps1 exit $($install.ExitCode)") }
    if (-not (Test-Path -LiteralPath $exePath -PathType Leaf)) { $found.Add("no $exePath") }
    foreach ($name in $DataFolders) {
        if (-not (Test-Path -LiteralPath (Join-Path $dataRoot $name) -PathType Container)) { $found.Add("no $name\ in the data root") }
        if (Test-Path -LiteralPath (Join-Path $versionDir $name)) { $found.Add("$name\ is inside the version folder") }
        if (Test-Path -LiteralPath (Join-Path $installRoot $name)) { $found.Add("$name\ is inside the install root") }
    }
    if (-not $taskRegistered) { $found.Add("the task $taskName is not registered") }
    else { foreach ($problem in (Get-TaskProblems -Facts (Get-TaskFacts -TaskName $taskName) -ExePath $exePath -VersionDir $versionDir -User $user)) { $found.Add($problem) } }
    Complete-Step -Name '2 install' -Found $found -Detail $versionDir
    if ($found.Count -gt 0 -and -not $taskRegistered) { throw 'the task is not registered, the runs cannot start' }

    # --- 3. The same version again ---
    $found = New-Found
    $old = [DateTime]::new(2001, 1, 1, 0, 0, 0, [DateTimeKind]::Utc)
    (Get-Item -LiteralPath $exePath).LastWriteTimeUtc = $old
    $again = Invoke-ToolScript (Join-Path $PSScriptRoot 'install.ps1') @('-Package', $zip, '-InstallRoot', $installRoot, '-TaskName', $taskName)
    if ($again.ExitCode -ne 0) { $found.Add("the second install.ps1 exit $($again.ExitCode)") }
    if (-not (($again.Output -join "`n") -match 'already installed')) { $found.Add('the second install.ps1 did not say "already installed"') }
    if ((Get-Item -LiteralPath $exePath).LastWriteTimeUtc -ne $old) { $found.Add('the second install.ps1 replaced MediaStation.exe') }
    Complete-Step -Name '3 reinstall' -Found $found

    # --- 4. Run A: the task starts the supervisor, the child shows the home screen ---
    $found = New-Found
    Start-TestTask
    $pair = $null
    if (-not (Wait-For -Seconds 60 -What 'the supervisor and its child' -Condition { $script:pair = Find-Pair; $null -ne $script:pair.Supervisor -and $null -ne $script:pair.Child })) {
        $found.Add('no supervisor with a child of the version folder within 60 s')
    }
    else {
        $s = $pair.Supervisor
        $c = $pair.Child
        Note "supervisor pid $($s.ProcessId), child pid $($c.ProcessId)"
        $siblings = @(Get-CimInstance Win32_Process -Filter "ParentProcessId=$($s.ProcessId)")
        foreach ($problem in (Get-ParentageProblems -Supervisor $s -Child $c -VersionDir $versionDir -ChildrenOfSupervisor $siblings)) { $found.Add($problem) }
        try {
            $modules = @((Get-Process -Id $s.ProcessId).Modules | ForEach-Object { $_.ModuleName })
            if ($modules -contains 'WebView2Loader.dll') { $found.Add('supervisor: WebView2Loader.dll is loaded') }
        }
        catch { Note "the modules of the supervisor cannot be read: $($_.Exception.Message)" }

        if (-not (Wait-For -Seconds 60 -What 'snapshotPublished of the child' -Condition { @(Get-RunEntries -ProcessId $c.ProcessId -ThroughOtherStarts -Msg 'snapshotPublished').Count -ge 1 })) {
            $found.Add('no snapshotPublished of the child within 60 s')
        }
        if (-not (Close-Child -ChildPid $c.ProcessId -SupervisorPid $s.ProcessId)) { $found.Add('the supervisor did not end within 60 s of the child window closing') }
        Save-RunSlices -Name 'A' -SupervisorPid $s.ProcessId -ChildPid $c.ProcessId
        $sEntries = @(Get-RunEntries -ProcessId $s.ProcessId -ThroughOtherStarts)
        $cEntries = @(Get-RunEntries -ProcessId $c.ProcessId -ThroughOtherStarts)
        foreach ($problem in (Get-SupervisedRunProblems -SEntries $sEntries -CEntries $cEntries -Version $version -NotBefore $notBefore -Kind 'home')) { $found.Add($problem) }
        if (-not (Wait-For -Seconds 15 -Condition { (Get-ScheduledTaskInfo -TaskName $taskName).LastTaskResult -eq 0 })) { $found.Add("LastTaskResult $((Get-ScheduledTaskInfo -TaskName $taskName).LastTaskResult), expected 0") }
    }
    Complete-Step -Name '4 run A (home screen)' -Found $found
    [void](Wait-For -Seconds 30 -Condition { @(Get-CheckProcesses -Folder $versionDir).Count -eq 0 })

    # --- 5. Run B: the mutex is held, the supervisor starts its child anyway ---
    $found = New-Found
    $mutex = New-Object System.Threading.Mutex($false, $MutexName)
    if (-not $mutex.WaitOne(0)) { $found.Add('the check could not take the instance mutex') }
    else {
        $markB = [DateTimeOffset]::UtcNow.AddSeconds(-1)
        Start-TestTask
        # The rejected child exits within a second or two, so the supervisor is found by its own start entry, not by a process list.
        $sPid = 0
        if (-not (Wait-For -Seconds 60 -What 'the start entry of the supervisor (mutex held)' -Condition { $script:sPid = Get-SupervisorPidSince -Since $markB; $script:sPid -gt 0 })) {
            $found.Add('no start entry of a supervisor within 60 s')
        }
        else {
            if (-not (Wait-For -Seconds 60 -What 'the supervisor ends after the rejected child' -Condition { $null -eq (Get-Process -Id $script:sPid -ErrorAction SilentlyContinue) })) { $found.Add('the supervisor did not end within 60 s') }
            $sEntries = @(Get-RunEntries -ProcessId $sPid -ThroughOtherStarts)
            $startedEntry = @($sEntries | Where-Object { $_.msg -ceq 'superviseChildStarted' }) | Select-Object -First 1
            if ($null -eq $startedEntry) { $found.Add('no superviseChildStarted entry of the supervisor') }
            else {
                $cPid = [int]$startedEntry.data.pid
                Save-RunSlices -Name 'B' -SupervisorPid $sPid -ChildPid $cPid
                $cEntries = @(Get-RunEntries -ProcessId $cPid -ThroughOtherStarts)
                foreach ($problem in (Get-SupervisedRunProblems -SEntries $sEntries -CEntries $cEntries -Version $version -NotBefore $notBefore -Kind 'busy')) { $found.Add($problem) }
            }
        }
        if (-not (Wait-For -Seconds 15 -Condition { (Get-ScheduledTaskInfo -TaskName $taskName).LastTaskResult -eq 3 })) { $found.Add("LastTaskResult $((Get-ScheduledTaskInfo -TaskName $taskName).LastTaskResult), expected 3") }
    }
    try { $mutex.ReleaseMutex() } catch { }
    $mutex.Dispose()
    $mutex = $null
    Complete-Step -Name '5 run B (mutex held)' -Found $found
    [void](Wait-For -Seconds 30 -Condition { @(Get-CheckProcesses -Folder $versionDir).Count -eq 0 })

    # --- 6. Run C: the supervisor dies, the child stays and nothing else starts ---
    $found = New-Found
    Start-TestTask
    $pair = $null
    if (-not (Wait-For -Seconds 60 -What 'the supervisor and its child (run C)' -Condition { $script:pair = Find-Pair; $null -ne $script:pair.Supervisor -and $null -ne $script:pair.Child })) {
        $found.Add('no supervisor with a child of the version folder within 60 s')
    }
    else {
        $s = $pair.Supervisor
        $c = $pair.Child
        if (-not (Wait-For -Seconds 60 -What 'snapshotPublished of the child (run C)' -Condition { @(Get-RunEntries -ProcessId $c.ProcessId -ThroughOtherStarts -Msg 'snapshotPublished').Count -ge 1 })) {
            $found.Add('no snapshotPublished of the child within 60 s')
        }
        Stop-Process -Id $s.ProcessId -Force
        Note "killed the supervisor $($s.ProcessId)"
        Start-Sleep -Seconds 10
        $left = @(Get-CheckProcesses -Folder $versionDir)
        if ($left.Count -ne 1 -or [int]$left[0].ProcessId -ne [int]$c.ProcessId) { $found.Add("after the supervisor was killed: $($left.Count) processes of the folder ($(@($left | ForEach-Object { $_.ProcessId }) -join ',')), expected only the child $($c.ProcessId)") }
        $cEntries = @(Get-RunEntries -ProcessId $c.ProcessId -ThroughOtherStarts)
        $newStarts = @($cEntries | Where-Object { $_.msg -ceq 'start' }).Count - 1
        if ($newStarts -ne 0) { $found.Add("$newStarts new start entries after the child's own") }
        $process = Get-Process -Id $c.ProcessId -ErrorAction SilentlyContinue
        if ($null -ne $process) { [void]$process.CloseMainWindow() }
        if (-not (Wait-For -Seconds 60 -What 'the child closes' -Condition { $null -eq (Get-Process -Id $c.ProcessId -ErrorAction SilentlyContinue) })) { $found.Add('the child did not close within 60 s') }
    }
    Complete-Step -Name '6 run C (supervisor killed)' -Found $found

    Add-Jsonl -Record ([ordered]@{ utc = [DateTimeOffset]::UtcNow.ToString('o'); step = 'windows restart'; status = 'notApplicable'; reason = "the real restart goes to the user's batch acceptance on UM760" })
    $remarks.Add("Windows restart (Done when 1 of the epic): not applicable here; the real restart goes to the user's batch acceptance on UM760")
}
catch {
    $failures.Add('run aborted: ' + $_.Exception.Message)
}
finally {
    # --- 7. Clean up: only what this run created ---
    $stepFound = New-Found
    if ($null -ne $mutex) { try { $mutex.ReleaseMutex() } catch { } ; $mutex.Dispose() }
    if ($null -ne (Get-ScheduledTask -TaskName $taskName -ErrorAction SilentlyContinue)) {
        try { Unregister-ScheduledTask -TaskName $taskName -Confirm:$false } catch { $stepFound.Add("could not remove the test task: $($_.Exception.Message)") }
    }
    Stop-OwnProcesses
    if (-not (Wait-For -Seconds 15 -Condition { @(Get-CheckProcesses -Folder $tmp).Count -eq 0 })) { $stepFound.Add('processes of the temporary folder are still running') }
    for ($try = 0; $try -lt 10 -and (Test-Path -LiteralPath $tmp); $try++) {
        try { Remove-Item -LiteralPath $tmp -Recurse -Force -ErrorAction Stop } catch { Start-Sleep -Seconds 1 }
    }
    if (Test-Path -LiteralPath $tmp) { Note "the temporary folder $tmp could not be removed" }
    if ($null -ne (Get-ScheduledTask -TaskName $taskName -ErrorAction SilentlyContinue)) { $stepFound.Add('the test task is still registered') }
    try {
        if ((Get-FolderHash -Folder $configDir) -cne $configHashBefore) { $stepFound.Add('the files of the config folder changed during the run') }
    }
    catch { $stepFound.Add("the config folder could not be hashed after the run: $($_.Exception.Message)") }
    if (-not $installRootExisted -and (Test-Path -LiteralPath (Join-Path $localApp 'Programs\MediaStation'))) { $stepFound.Add('Programs\MediaStation was created') }
    Complete-Step -Name '7 cleanup' -Found $stepFound
}

Write-Host ''
Write-Host ('Evidence: ' + $evidenceDir)
foreach ($remark in $remarks) { Write-Host ('REMARK: ' + $remark) -ForegroundColor Yellow }
if ($failures.Count -gt 0) {
    Write-Host ('VERDICT FAIL ({0} problems)' -f $failures.Count) -ForegroundColor Red
    $failures | ForEach-Object { Write-Host ('  - ' + $_) }
    exit 1
}
Write-Host 'VERDICT PASS: the package installs to a version folder with a test task; the task starts the supervisor, which starts one child that shows the home screen, passes on the exit code (0, and 3 with the mutex held), holds no mutex, and leaves the child alone when it dies; the files of the config folder are unchanged.' -ForegroundColor Green
exit 0
