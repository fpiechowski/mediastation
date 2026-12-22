<#
.SYNOPSIS
    Tickets 11.1 and 11.2 check (AD-2, AD-13, AD-17): package -> tools/install.ps1 -DataRoot -> "at logon" task -> `--supervise` -> the child shows the home screen,
    all inside a data root of the check's own.

.DESCRIPTION
    Windows PowerShell 5.1 or PowerShell 7, no elevation. The live run installs a package of its own into a temporary folder with
    a test task and a data root of its own (`<tmp>\data`, from `install.json`, AD-17), so it never touches the install or the data of
    the user. Steps (each one writes a record to steps.jsonl):
      0. Preflight: foreground.lock free (`Wait-ForegroundLock`), the instance mutex `Local\MediaStation.SingleInstance` free,
         and no MediaStation.exe running from outside the temporary folder; otherwise `VERDICT could not run: <reason>` (exit 2)
         before anything is built, and nothing is stopped. The hash of the files of the user's `config\` is taken, and which of
         `config data profiles logs` the user's data root lacks (they must still be missing at the end).
      1. `tools/package.ps1 -Version 0.0.0-check.<ts>`: the zip exists, its MediaStation.exe has that ProductVersion.
      2. `tools/install.ps1 -Package <zip> -InstallRoot <tmp>\install -DataRoot <tmp>\data -TaskName MediaStation-Check-<unique>`:
         exit 0, <tmp>\install\<version>\MediaStation.exe; `<tmp>\install\install.json` with `dataRoot` = `<tmp>\data`;
         config\ data\ profiles\ logs\ in `<tmp>\data` (AD-17) and none of them in the version folder, the install root or the
         data of the user; the check writes its own `<tmp>\data\config` (one native tile whose exe does not exist, no tile of the
         user's apps.json); the task (only that one is read) has exactly one
         at-logon trigger of the current user, one action <version>\MediaStation.exe with the argument `--supervise` and the
         version folder as working directory, an interactive limited principal, no time limit and priority 4.
      3. Second install of the same version (same -DataRoot): exit 0, "already installed", the exe keeps its (back-dated) timestamp,
         install.json still correct.
      4. Run A: Start-ScheduledTask. The supervisor S (`--supervise`) and one child C from the same folder with
         `Win32_Process.ParentProcessId` = S, no other child of S and no WebView2Loader.dll in S; the log of `<tmp>\data\logs` (from the start of the
         check) has S's `start` (`args` = ["--supervise"], the package version), C's `start` (no args, same version) and
         C's `snapshotPublished` (the home screen), no `instanceRejected`, no `supervisorChildExited` (the run ends on purpose) and
         one `superviseChildStarted`. The main window of C is closed: both stop with 0 and the task result is 0.
      5. Run B: the check holds the instance mutex itself, then starts the task: S starts and starts C anyway (no mutex in
         S), C logs `instanceRejected` and exits 3, S passes 3 on, the task result is 3.
      6. Run C: S is killed after C showed the home screen: C is still the only process of the folder and nothing
         new starts for 10 s.
      7. `finally`: the mutex is released, the test task is unregistered, the processes of the temporary folder (exe under it,
         or a browser with a --user-data-dir under it, and their children) are killed, the folder is removed, the user's log
         has no `start` entry of any pid the check's data root saw since the check began, the user's folders that were missing
         are still missing, and the hash of `config\` is compared with step 0.
    The restart of Windows (Done when 1 of the epic) is not applicable here: the real restart goes to the user's batch acceptance
    on UM760. The verdict says so.

    Evidence goes to `%LOCALAPPDATA%\MediaStation\logs\install-evidence-<ts>`: `steps.jsonl` and the log slices of S and C.
    The child writes to the log of `<tmp>\data`, not to the log of the user (step 7 asserts it).

    -SelfTest needs no app, task or log: the scoring functions run on `tools/fixtures/check-install.fixture.jsonl` and short
    mutations of it (one problem each), the preflight on artificial process lists, the process and task scoring on artificial
    facts, and the real `tools/install.ps1` on bad packages (a bad name, a missing file, a zip without MediaStation.exe), which
    must exit 1 and leave no install root and register nothing. Every case prints one `CASE PASS <case>` or `CASE FAIL <case>` line (`Write-CaseResult`, AD-20).
    Two more cases run this script as a child of the same edition on a `foreground.lock` that this process holds, and check the verdict and the STEP lines.

    Exit code: 0 = PASS, 1 = FAIL, 2 = could not run (reason in the verdict).

    Steps (AD-22): `$Steps` is the list 0 to 7 above, and a live run prints one `STEP <id> <result> [<reason>]` line for each of them at its end (`Write-RunSteps`,
    after the cleanup and before the blank line, `Evidence:` and `VERDICT`). The result of a step is the one that its `Complete-Step` recorded: PASS without a problem,
    FAIL with one. A step that began and has no result (the run stopped in it, `run aborted`) is FAIL. A step that did not begin is FAIL. When the run
    stops before step 0 ends, every step is COULD-NOT-RUN with the reason `lock` (foreground.lock held) or `busy` (the instance mutex or a MediaStation.exe).

.PARAMETER SelfTest
    Runs the self-test and exits.

.PARAMETER LockWaitMinutes
    How long to wait for foreground.lock (default 30).

.PARAMETER LogsDir
    The log folder of the user's data root: the evidence goes there and step 7 asserts that the check wrote nothing to it.

.PARAMETER EvidenceDir
    Evidence folder (default: <LogsDir>\install-evidence-<ts>).

.PARAMETER Manual
    A person runs this live check by hand (AD-21). Without -Manual a live run (no -SelfTest) outside tools/live-run.ps1 (no MS_FOREGROUND_LOCK_OWNER) stops before its
    first action: each step prints STEP <id> COULD-NOT-RUN not-under-runner and the check exits 2. An agent does not pass -Manual.

.EXAMPLE
    powershell -NoProfile -ExecutionPolicy Bypass -File tools/check-install.ps1
    powershell -NoProfile -ExecutionPolicy Bypass -File tools/check-install.ps1 -SelfTest
#>
param(
    [switch]$SelfTest,
    [ValidateRange(0, 1440)][int]$LockWaitMinutes = 30,
    [string]$LogsDir = (Join-Path $env:LOCALAPPDATA 'MediaStation\logs'),
    [string]$LockPath = (Join-Path $env:LOCALAPPDATA 'MediaStation\pause-measure\foreground.lock'),
    [string]$EvidenceDir = '',
    [switch]$Manual
)

$ErrorActionPreference = 'Stop'
Import-Module (Join-Path $PSScriptRoot 'MediaStation.Checks.psm1') -Force -DisableNameChecking
Set-ChecksPSModulePath

$Steps = @('0', '1', '2', '3', '4', '5', '6', '7')
if (-not (Test-UnderRunner -Steps $Steps -SelfTest:$SelfTest -Manual:$Manual)) { exit 2 }
# The facts of the run that Write-RunSteps reads: the STEP lines printed, the result of each step that ended (PASS or FAIL), and the steps that began.
$stepLedger = New-Object 'System.Collections.Generic.HashSet[string]' ([System.StringComparer]::Ordinal)

$repoRoot = Split-Path -Parent $PSScriptRoot
$MutexName = 'Local\MediaStation.SingleInstance'
$DataFolders = @('config', 'data', 'profiles', 'logs')
$utf8 = New-Object System.Text.UTF8Encoding $false

function Write-RunSteps {
    # AD-22: one STEP line for each step of $Steps, from the facts of the run; it prints nothing else and starts nothing, so -SelfTest runs it on artificial facts.
    # -Results: step -> PASS or FAIL of a step that ended. -Begun: the steps that began. A step in -Results has that result. A step in -Begun with no result
    # is FAIL (the run stopped in it). Any other step is COULD-NOT-RUN with -Reason ('lock' or 'busy'), and FAIL when there is no -Reason.
    param(
        [System.Collections.Generic.Dictionary[string,string]]$Results = $null,
        [System.Collections.Generic.HashSet[string]]$Begun = $null,
        [string]$Reason = '',
        [System.Collections.Generic.HashSet[string]]$Ledger = $null
    )
    $result = New-Object 'System.Collections.Generic.Dictionary[string,string]' ([System.StringComparer]::Ordinal)
    $why = New-Object 'System.Collections.Generic.Dictionary[string,string]' ([System.StringComparer]::Ordinal)
    foreach ($id in $Steps) {
        $why[$id] = ''
        if ($null -ne $Results -and $Results.ContainsKey($id)) { $result[$id] = $Results[$id] }
        elseif ($null -ne $Begun -and $Begun.Contains($id)) { $result[$id] = 'FAIL' }
        elseif ($Reason.Length -gt 0) { $result[$id] = 'COULD-NOT-RUN'; $why[$id] = $Reason }
        else { $result[$id] = 'FAIL' }
    }
    Write-StepResult -Id '0' -Result $result['0'] -Reason $why['0'] -Ledger $Ledger
    Write-StepResult -Id '1' -Result $result['1'] -Reason $why['1'] -Ledger $Ledger
    Write-StepResult -Id '2' -Result $result['2'] -Reason $why['2'] -Ledger $Ledger
    Write-StepResult -Id '3' -Result $result['3'] -Reason $why['3'] -Ledger $Ledger
    Write-StepResult -Id '4' -Result $result['4'] -Reason $why['4'] -Ledger $Ledger
    Write-StepResult -Id '5' -Result $result['5'] -Reason $why['5'] -Ledger $Ledger
    Write-StepResult -Id '6' -Result $result['6'] -Reason $why['6'] -Ledger $Ledger
    Write-StepResult -Id '7' -Result $result['7'] -Reason $why['7'] -Ledger $Ledger
}

function Stop-CouldNotRun {
    # Every "could not run" before step 0 ends here: the STEP lines (COULD-NOT-RUN with -StepReason 'lock' or 'busy', else FAIL), then the VERDICT line, then exit 2.
    param([string]$Reason, [string]$StepReason = '')
    Write-RunSteps -Reason $StepReason -Ledger $stepLedger
    Write-Host "VERDICT could not run: $Reason" -ForegroundColor Yellow
    exit 2
}

# --- Scoring: pure functions, shared by the live run and -SelfTest ---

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

    # Ticket 11.2: these runs end on purpose (0 or 3), so the supervisor logs no failure and starts exactly one child.
    $failed = @($SEntries | Where-Object { $_.msg -ceq 'supervisorChildExited' })
    if ($failed.Count -ne 0) { $problems.Add("supervisor: $($failed.Count) supervisorChildExited entries, expected none") }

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

# --- Self-test ---

function Invoke-SelfTest {
    $failed = New-Object System.Collections.Generic.List[string]
    $script:caseNo = 0
    # One ledger for the run: a case name cannot be printed twice (Write-CaseResult throws).
    $caseLedger = New-Object 'System.Collections.Generic.HashSet[string]' ([System.StringComparer]::Ordinal)
    function Assert-Case {
        param([string]$Name, [bool]$Ok, [string]$Detail = '')
        $script:caseNo++
        if ($Ok) { Write-CaseResult -Name $Name -Result PASS -Ledger $caseLedger } else { Write-CaseResult -Name $Name -Result FAIL -Detail $Detail -Ledger $caseLedger; $failed.Add($Name) }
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
    Assert-Case 'path prefix needs a folder boundary' (-not (Test-PathUnderFolder -Path 'C:\t2\a.exe' -Folder 'C:\t'))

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

    # A mutation of run A (ticket 11.2): a failure entry in a run that ends on purpose.
    $failedLine = '{"ts":"2026-11-25T12:00:10.000Z","level":"warn","src":"supervise","msg":"supervisorChildExited","data":{"pid":5001,"exitCode":-1,"restartInMs":1000,"attempt":1}}'
    Assert-One 'A with supervisorChildExited' (Score (@($aLines[0..2]) + @($failedLine) + @($aLines[3..($aLines.Count - 1)])) $aChild 'home') 'supervisorChildExited'

    # The processes of a folder (ticket 11.2): exe under it, a browser with --user-data-dir under it, and descendants; nothing else.
    function New-Proc { param([int]$Id, [int]$Parent, [string]$Exe, [string]$Cmd = '') return [pscustomobject]@{ ProcessId = $Id; ParentProcessId = $Parent; ExecutablePath = $Exe; CommandLine = $Cmd; Name = [System.IO.Path]::GetFileName($Exe) } }
    $procs = @(
        (New-Proc 1 4 'C:\t\a\MediaStation.exe' '"C:\t\a\MediaStation.exe" --supervise'),
        (New-Proc 2 1 'C:\x\other.exe'),
        (New-Proc 3 99 'C:\Program Files\Edge\msedge.exe' '"msedge.exe" --user-data-dir=C:\t\data\profiles\x --remote-debugging-port=9999'),
        (New-Proc 4 3 'C:\Program Files\Edge\msedge.exe' '"msedge.exe" --type=renderer'),
        (New-Proc 5 99 'C:\Program Files\Edge\msedge.exe' '"msedge.exe" --user-data-dir=C:\Users\me\AppData\Local\MediaStation\profiles\netflix'),
        (New-Proc 6 1000 'C:\other\MediaStation.exe' '"C:\other\MediaStation.exe"'),
        (New-Proc 7 99 'C:\t2\MediaStation.exe' '"C:\t2\MediaStation.exe"'))
    $under = @(Get-ProcessesUnder -Folder 'C:\t' -Processes $procs | ForEach-Object { [int]$_.ProcessId } | Sort-Object)
    Assert-Case 'processes under a folder: exe, browser profile and descendants only' (($under -join ',') -ceq '1,2,3,4') "got $($under -join ',')"
    Assert-Case 'processes under a folder: an empty folder name selects nothing' (@(Get-ProcessesUnder -Folder '' -Processes $procs).Count -eq 0)

    # install.json of a check install (AD-17).
    $jsonDir = Join-Path ([Environment]::GetFolderPath('LocalApplicationData')) ('Temp\ms-check-install-selftest-json-' + [guid]::NewGuid().ToString('N'))
    try {
        [void](New-Item -ItemType Directory -Path $jsonDir -Force)
        $jsonPath = Join-Path $jsonDir 'install.json'
        function Set-InstallJson { param([string]$Text) [System.IO.File]::WriteAllText($jsonPath, $Text, (New-Object System.Text.UTF8Encoding $false)) }
        Set-InstallJson '{"schemaVersion":1,"dataRoot":"C:\\t\\data","taskName":"T"}'
        Assert-Case 'install.json: a correct file' (@(Get-InstallJsonProblems -Path $jsonPath -DataRoot 'C:\t\data' -TaskName 'T').Count -eq 0)
        Assert-One 'install.json: another dataRoot' @(Get-InstallJsonProblems -Path $jsonPath -DataRoot 'C:\u\data' -TaskName 'T') 'dataRoot'
        Assert-One 'install.json: a dataRoot nobody asked for' @(Get-InstallJsonProblems -Path $jsonPath -DataRoot '' -TaskName 'T') 'although none was asked for'
        Assert-One 'install.json: another taskName' @(Get-InstallJsonProblems -Path $jsonPath -DataRoot 'C:\t\data' -TaskName 'U') 'taskName'
        Set-InstallJson '{"schemaVersion":1,"taskName":"T"}'
        Assert-Case 'install.json: no dataRoot when none was asked for' (@(Get-InstallJsonProblems -Path $jsonPath -DataRoot '' -TaskName 'T').Count -eq 0)
        Assert-One 'install.json: no dataRoot although one was asked for' @(Get-InstallJsonProblems -Path $jsonPath -DataRoot 'C:\t\data' -TaskName 'T') 'no dataRoot'
        Set-InstallJson '{"schemaVersion":2,"taskName":"T"}'
        Assert-One 'install.json: a wrong schemaVersion' @(Get-InstallJsonProblems -Path $jsonPath -DataRoot '' -TaskName 'T') 'schemaVersion'
        Set-InstallJson 'not json'
        Assert-One 'install.json: not JSON' @(Get-InstallJsonProblems -Path $jsonPath -DataRoot '' -TaskName 'T') 'not valid JSON'
        Remove-Item -LiteralPath $jsonPath
        Assert-One 'install.json: no file' @(Get-InstallJsonProblems -Path $jsonPath -DataRoot '' -TaskName 'T') 'no file'
    }
    finally { if (Test-Path -LiteralPath $jsonDir) { Remove-Item -LiteralPath $jsonDir -Recurse -Force -ErrorAction SilentlyContinue } }

    # The user's log must hold no start entry of the check's processes (ticket 11.2).
    $userLines = @(
        '{"ts":"2026-11-25T12:00:00.000Z","level":"info","src":"app","msg":"start","data":{"version":"1.0.0","pid":100,"args":[]}}',
        '{"ts":"2026-11-25T12:00:01.000Z","level":"info","src":"shell","msg":"snapshotPublished","data":{"pid":200}}')
    $since = [DateTimeOffset]::Parse('2026-11-25T11:00:00Z')
    Assert-One 'user log: a start of a check pid' @(Get-UserLogStartProblems -Lines $userLines -Since $since -Pids @(100, 300)) 'pid 100'
    Assert-Case 'user log: the pid of another process' (@(Get-UserLogStartProblems -Lines $userLines -Since $since -Pids @(200, 300)).Count -eq 0)
    Assert-Case 'user log: a start older than the check' (@(Get-UserLogStartProblems -Lines $userLines -Since ([DateTimeOffset]::Parse('2026-11-25T13:00:00Z')) -Pids @(100)).Count -eq 0)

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
        $dataRootArg = Join-Path $work 'data-root'
        $r = Invoke-ToolScript $installScript @('-Package', $noExe, '-InstallRoot', $root, '-DataRoot', $dataRootArg, '-TaskName', $taskName)
        Assert-Case 'install.ps1: a bad package with -DataRoot exits 1, no install root and no data root' ($r.ExitCode -eq 1 -and -not (Test-Path -LiteralPath $root) -and -not (Test-Path -LiteralPath $dataRootArg)) "exit $($r.ExitCode)"
    }
    finally { if (Test-Path -LiteralPath $work) { Remove-Item -LiteralPath $work -Recurse -Force -ErrorAction SilentlyContinue } }

    # AD-22: the STEP lines of Write-RunSteps for the facts of a run, read back from its output (`6>&1`) and counted by Get-StepLineProblems against $Steps.
    function Get-RunStepLines {
        param([string[]]$Pass = @(), [string[]]$Fail = @(), [string[]]$Begun = @(), [string]$Reason = '')
        $results = New-Object 'System.Collections.Generic.Dictionary[string,string]' ([System.StringComparer]::Ordinal)
        foreach ($id in $Pass) { $results[$id] = 'PASS' }
        foreach ($id in $Fail) { $results[$id] = 'FAIL' }
        # Not `$begun`: a variable name has no case, so it would be the parameter $Begun.
        $begunSet = New-Object 'System.Collections.Generic.HashSet[string]' ([System.StringComparer]::Ordinal)
        foreach ($id in $Begun) { [void]$begunSet.Add($id) }
        $ledger = New-Object 'System.Collections.Generic.HashSet[string]' ([System.StringComparer]::Ordinal)
        return @(& { Write-RunSteps -Results $results -Begun $begunSet -Reason $Reason -Ledger $ledger } 6>&1 | ForEach-Object { [string]$_ })
    }
    function Assert-StepLines {
        # -Default is the end of the line of each step (for example 'PASS'), -Tail the end of the line of the steps that differ, by step.
        param([string]$Name, [string[]]$Lines, [string]$Default, [hashtable]$Tail = @{}, [bool]$InOrder = $true)
        $expected = @($Steps | ForEach-Object { if ($Tail.ContainsKey($_)) { "STEP $_ $($Tail[$_])" } else { "STEP $_ $Default" } })
        $problems = @(Get-StepLineProblems -Lines $Lines -Steps $Steps)
        Assert-Case $Name (($Lines -join "`n") -ceq ($expected -join "`n") -and $problems.Count -eq 0 -and $InOrder) "STEP lines [$($Lines -join ' | ')], expected [$($expected -join ' | ')], problems [$($problems -join ' | ')], before the VERDICT line $InOrder"
    }
    $all = @('0', '1', '2', '3', '4', '5', '6', '7')
    Assert-StepLines 'steps: a full run' (Get-RunStepLines -Pass $all) 'PASS'
    Assert-StepLines 'steps: a problem in step 4' (Get-RunStepLines -Pass @('0', '1', '2', '3', '5', '6', '7') -Fail @('4')) 'PASS' @{ '4' = 'FAIL' }
    Assert-StepLines 'steps: no package' (Get-RunStepLines -Pass @('0', '7') -Fail @('1') -Begun @('1', '7')) 'FAIL' @{ '0' = 'PASS'; '1' = 'FAIL'; '7' = 'PASS' }
    Assert-StepLines 'steps: run aborted in step 5' (Get-RunStepLines -Pass @('0', '1', '2', '3', '4', '7') -Begun @('1', '2', '3', '4', '5', '7')) 'PASS' @{ '5' = 'FAIL'; '6' = 'FAIL' }
    Assert-StepLines 'steps: a cleanup problem' (Get-RunStepLines -Pass @('0', '1', '2', '3', '4', '5', '6') -Fail @('7')) 'PASS' @{ '7' = 'FAIL' }
    Assert-StepLines 'steps: lock' (Get-RunStepLines -Reason 'lock') 'COULD-NOT-RUN lock'
    Assert-StepLines 'steps: busy' (Get-RunStepLines -Reason 'busy') 'COULD-NOT-RUN busy'
    Assert-StepLines 'steps: no step began and no reason fits' (Get-RunStepLines) 'FAIL'

    # AD-22: this script as a child of this edition on a foreground.lock that this process holds. The lock is the first step of the preflight and the run creates
    # nothing before it, so the child ends at once: exit 2, one VERDICT line, no logs and no evidence folder. The preflight with a held mutex stays in-process
    # (the child would reject a real start of MediaStation on this machine).
    $lockWork = Join-Path ([Environment]::GetFolderPath('LocalApplicationData')) ('Temp\ms-check-install-selftest-lock-' + [guid]::NewGuid().ToString('N'))
    try {
        [void](New-Item -ItemType Directory -Path $lockWork -Force)
        $lockFile = Join-Path $lockWork 'foreground.lock'
        [System.IO.File]::WriteAllText($lockFile, (@{ pid = $PID; startedAt = [DateTimeOffset]::UtcNow.ToString('o') } | ConvertTo-Json -Compress))
        $childOut = @()
        $childCode = -1
        $childNote = ''
        if ((Get-ForegroundLockState -Path $lockFile -OwnerPid 0) -cne 'held') { $childNote = 'the lock file is not held; the child was not started' }
        else {
            $edition = (Get-Process -Id $PID).Path
            $savedPreference = $ErrorActionPreference
            $ErrorActionPreference = 'Continue'
            try {
                $childOut = @(& $edition -NoProfile -ExecutionPolicy Bypass -File $PSCommandPath -Manual -LockPath $lockFile -LockWaitMinutes 0 -LogsDir (Join-Path $lockWork 'logs') -EvidenceDir (Join-Path $lockWork 'evidence') 2>&1 | ForEach-Object { [string]$_ })
                $childCode = $LASTEXITCODE
            }
            finally { $ErrorActionPreference = $savedPreference }
            $childNote = "exit $childCode, output [$($childOut -join ' | ')]"
        }
        $verdicts = @($childOut | Where-Object { $_.StartsWith('VERDICT ', [StringComparison]::Ordinal) })
        $stepLines = @($childOut | Where-Object { $_.StartsWith('STEP ', [StringComparison]::Ordinal) })
        $seenVerdict = $false
        $late = $false
        foreach ($line in $childOut) {
            if ($line.StartsWith('VERDICT ', [StringComparison]::Ordinal)) { $seenVerdict = $true }
            elseif ($seenVerdict -and $line.StartsWith('STEP ', [StringComparison]::Ordinal)) { $late = $true }
        }
        $noFolders = -not (Test-Path -LiteralPath (Join-Path $lockWork 'evidence')) -and -not (Test-Path -LiteralPath (Join-Path $lockWork 'logs'))
        Assert-Case 'held foreground.lock' ($childCode -eq 2 -and $verdicts.Count -eq 1 -and $verdicts[0] -ceq 'VERDICT could not run: foreground.lock still held after 0 minutes' -and $noFolders) $(if ($childNote -like 'the lock file is not held*') { $childNote } else { "$childNote, evidence or logs folder left: $(-not $noFolders)" })
        if ($childNote -like 'the lock file is not held*') { Assert-Case 'steps: held foreground.lock' $false $childNote }
        else { Assert-StepLines 'steps: held foreground.lock' $stepLines 'COULD-NOT-RUN lock' @{} ($seenVerdict -and -not $late) }
    }
    finally { if (Test-Path -LiteralPath $lockWork) { Remove-Item -LiteralPath $lockWork -Recurse -Force -ErrorAction SilentlyContinue } }

    Write-Host ''
    if ($failed.Count -gt 0) { Write-Host ("SELFTEST FAIL: {0} of {1} cases" -f $failed.Count, $script:caseNo) -ForegroundColor Red; return 1 }
    Write-Host ("SELFTEST PASS: {0} cases" -f $script:caseNo) -ForegroundColor Green
    return 0
}

if ($SelfTest) { exit (Invoke-SelfTest) }

# --- Live run ---

$failures = New-Object System.Collections.Generic.List[string]
$stepRecord = New-StepRecord -Problems $failures
$stepResults = $stepRecord.Results
$stepsBegun = $stepRecord.Begun
$remarks = New-Object System.Collections.Generic.List[string]
$stamp = [DateTime]::UtcNow.ToString('yyyyMMddHHmmss')
$unique = "$stamp-$PID"
$localApp = [Environment]::GetFolderPath('LocalApplicationData')
$tmp = Join-Path $localApp "Temp\ms-check-install-$unique"
$taskName = "MediaStation-Check-$unique"
$defaultTaskName = "$taskName-default"
$version = "0.0.0-check.$stamp"
$userDataRoot = Join-Path $localApp 'MediaStation'
$dataRoot = Join-Path $tmp 'data'
$checkLogsDir = Join-Path $dataRoot 'logs'
$installRoot = Join-Path $tmp 'install'
$versionDir = Join-Path $installRoot $version
$exePath = Join-Path $versionDir 'MediaStation.exe'
$user = [System.Security.Principal.WindowsIdentity]::GetCurrent().Name
$evidenceDir = if ([string]::IsNullOrWhiteSpace($EvidenceDir)) { Join-Path $LogsDir ('install-evidence-' + $stamp) } else { $EvidenceDir }
$stepsJsonl = Join-Path $evidenceDir 'steps.jsonl'
Set-CheckContext -LogsDir $LogsDir -EvidenceDir $evidenceDir -EvidenceJsonl $stepsJsonl -LockPath $LockPath -LockWaitMinutes $LockWaitMinutes

function Save-RunSlices {
    param([string]$Name, [int]$SupervisorPid, [int]$ChildPid)
    [System.IO.File]::WriteAllLines((Join-Path $evidenceDir "run-$Name-supervisor.jsonl"), [string[]]@(Get-RunEntries -ProcessId $SupervisorPid -ThroughOtherStarts -Raw), $utf8)
    [System.IO.File]::WriteAllLines((Join-Path $evidenceDir "run-$Name-child.jsonl"), [string[]]@(Get-RunEntries -ProcessId $ChildPid -ThroughOtherStarts -Raw), $utf8)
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

# --- Preflight (before anything is built) ---

$lockReason = Wait-ForegroundLock
if ($lockReason) { Stop-CouldNotRun $lockReason -StepReason 'lock' }
$mutexProbe = $null
$mutexExists = [System.Threading.Mutex]::TryOpenExisting($MutexName, [ref]$mutexProbe)
if ($mutexExists) { $mutexProbe.Dispose() }
$running = @(Get-CimInstance Win32_Process -Filter "Name='MediaStation.exe'")
# $tmp does not exist yet, so any running MediaStation.exe (also a leftover of an earlier run of this check) stops the run.
$preflight = Get-PreflightReason -MutexExists $mutexExists -Processes $running -TempRoot $tmp
if ($preflight) { Stop-CouldNotRun $preflight -StepReason 'busy' }

[void](New-Item -ItemType Directory -Path $evidenceDir -Force)
$board = Get-CimInstance Win32_BaseBoard
$system = Get-CimInstance Win32_ComputerSystem
$configDir = Join-Path $userDataRoot 'config'
$userFoldersAbsent = @($DataFolders | Where-Object { -not (Test-Path -LiteralPath (Join-Path $userDataRoot $_)) })
$configHashBefore = Get-FolderHash -Folder $configDir
$installRootExisted = Test-Path -LiteralPath (Join-Path $localApp 'Programs\MediaStation')
Add-Jsonl -Record ([ordered]@{ utc = [DateTimeOffset]::UtcNow.ToString('o'); step = '0 preflight'; status = 'pass'; computer = $env:COMPUTERNAME; board = $board.Product; model = $system.Model; version = $version; task = $taskName; tmp = $tmp; configHash = $configHashBefore; programsFolderExisted = $installRootExisted; userFoldersAbsent = $userFoldersAbsent; checkDataRoot = $dataRoot })
Save-StepResult -Id '0'
Note ("machine {0} / {1} / {2}; version {3}; task {4}" -f $env:COMPUTERNAME, $board.Product, $system.Model, $version, $taskName)
$notBefore = [DateTimeOffset]::UtcNow.AddSeconds(-1)
$mutex = $null
$taskRegistered = $false

try {
    [void](New-Item -ItemType Directory -Path $tmp -Force)

    # --- 1. Package ---
    Add-StepBegin -Id '1'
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
    Complete-Step -Failures $failures -Name '1 package' -Found $found -Detail $zip
    Save-StepResult -Id '1' -Found $found
    if ($found.Count -gt 0) { throw 'no package, the install steps cannot run' }

    # --- 2. Install ---
    Add-StepBegin -Id '2'
    $found = New-Found
    $install = Invoke-ToolScript (Join-Path $PSScriptRoot 'install.ps1') @('-Package', $zip, '-InstallRoot', $installRoot, '-DataRoot', $dataRoot, '-TaskName', $taskName)
    [System.IO.File]::WriteAllLines((Join-Path $evidenceDir 'install-output.txt'), [string[]]$install.Output, $utf8)
    $taskRegistered = $null -ne (Get-ScheduledTask -TaskName $taskName -ErrorAction SilentlyContinue)
    if ($install.ExitCode -ne 0) { $found.Add("install.ps1 exit $($install.ExitCode)") }
    if (-not (Test-Path -LiteralPath $exePath -PathType Leaf)) { $found.Add("no $exePath") }
    foreach ($name in $DataFolders) {
        if (-not (Test-Path -LiteralPath (Join-Path $dataRoot $name) -PathType Container)) { $found.Add("no $name\ in the data root $dataRoot") }
        if ($userFoldersAbsent -contains $name -and (Test-Path -LiteralPath (Join-Path $userDataRoot $name))) { $found.Add("$name\ was created in the data of the user") }
        if (Test-Path -LiteralPath (Join-Path $versionDir $name)) { $found.Add("$name\ is inside the version folder") }
        if (Test-Path -LiteralPath (Join-Path $installRoot $name)) { $found.Add("$name\ is inside the install root") }
    }
    foreach ($problem in (Get-InstallJsonProblems -Path (Join-Path $installRoot 'install.json') -DataRoot $dataRoot -TaskName $taskName)) { $found.Add($problem) }
    if (-not $taskRegistered) { $found.Add("the task $taskName is not registered") }
    else { foreach ($problem in (Get-TaskProblems -Facts (Get-TaskFacts -TaskName $taskName) -ExePath $exePath -VersionDir $versionDir -User $user)) { $found.Add($problem) } }
    # The check's own config: one tile whose exe does not exist, so nothing is ever launched from it (and no tile of the user's apps.json).
    Write-CheckConfig -DataRoot $dataRoot -Apps @([ordered]@{ type = 'native'; id = 'install-check-native'; category = 'video'; title = 'Install check'; icon = 'install-check.png'; exe = (Join-Path $tmp 'none\none.exe'); args = @() })
    Set-CheckContext -LogsDir $checkLogsDir
    Complete-Step -Failures $failures -Name '2 install' -Found $found -Detail $versionDir
    Save-StepResult -Id '2' -Found $found
    if ($found.Count -gt 0 -and -not $taskRegistered) { throw 'the task is not registered, the runs cannot start' }

    # --- 3. The same version again ---
    Add-StepBegin -Id '3'
    $found = New-Found
    $old = [DateTime]::new(2001, 1, 1, 0, 0, 0, [DateTimeKind]::Utc)
    (Get-Item -LiteralPath $exePath).LastWriteTimeUtc = $old
    $again = Invoke-ToolScript (Join-Path $PSScriptRoot 'install.ps1') @('-Package', $zip, '-InstallRoot', $installRoot, '-DataRoot', $dataRoot, '-TaskName', $taskName)
    if ($again.ExitCode -ne 0) { $found.Add("the second install.ps1 exit $($again.ExitCode)") }
    if (-not (($again.Output -join "`n") -match 'already installed')) { $found.Add('the second install.ps1 did not say "already installed"') }
    if ((Get-Item -LiteralPath $exePath).LastWriteTimeUtc -ne $old) { $found.Add('the second install.ps1 replaced MediaStation.exe') }
    foreach ($problem in (Get-InstallJsonProblems -Path (Join-Path $installRoot 'install.json') -DataRoot $dataRoot -TaskName $taskName)) { $found.Add($problem) }

    # The default install, without -DataRoot (the one the user will run): install.json without dataRoot, and the folders in the default data root,
    # which here sits under a LOCALAPPDATA of the check's own so that nothing is written to the data of the user. Its own task, removed at once.
    $defaultLocal = Join-Path $tmp 'default-local'
    $defaultRoot = Join-Path $tmp 'install-default'
    $savedLocal = $env:LOCALAPPDATA
    try {
        $env:LOCALAPPDATA = $defaultLocal
        $default = Invoke-ToolScript (Join-Path $PSScriptRoot 'install.ps1') @('-Package', $zip, '-InstallRoot', $defaultRoot, '-TaskName', $defaultTaskName)
    }
    finally { $env:LOCALAPPDATA = $savedLocal }
    if ($default.ExitCode -ne 0) { $found.Add("the install.ps1 without -DataRoot exit $($default.ExitCode)") }
    foreach ($problem in (Get-InstallJsonProblems -Path (Join-Path $defaultRoot 'install.json') -DataRoot '' -TaskName $defaultTaskName)) { $found.Add("install without -DataRoot: $problem") }
    foreach ($name in $DataFolders) {
        if (-not (Test-Path -LiteralPath (Join-Path $defaultLocal "MediaStation\$name") -PathType Container)) { $found.Add("install without -DataRoot: no $name\ in the default data root") }
    }
    if ($null -ne (Get-ScheduledTask -TaskName $defaultTaskName -ErrorAction SilentlyContinue)) { Unregister-ScheduledTask -TaskName $defaultTaskName -Confirm:$false }
    Complete-Step -Failures $failures -Name '3 reinstall' -Found $found
    Save-StepResult -Id '3' -Found $found

    # --- 4. Run A: the task starts the supervisor, the child shows the home screen ---
    Add-StepBegin -Id '4'
    $found = New-Found
    Start-TestTask -TaskName $taskName
    $pair = $null
    if (-not (Wait-For -Seconds 60 -What 'the supervisor and its child' -Condition { $script:pair = Find-SupervisorPair -Folder $versionDir; $null -ne $script:pair.Supervisor -and $null -ne $script:pair.Child })) {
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
    Complete-Step -Failures $failures -Name '4 run A (home screen)' -Found $found
    Save-StepResult -Id '4' -Found $found
    [void](Wait-For -Seconds 30 -Condition { @(Get-MediaStationProcessesUnder -Folder $versionDir).Count -eq 0 })

    # --- 5. Run B: the mutex is held, the supervisor starts its child anyway ---
    Add-StepBegin -Id '5'
    $found = New-Found
    $mutex = New-Object System.Threading.Mutex($false, $MutexName)
    if (-not $mutex.WaitOne(0)) { $found.Add('the check could not take the instance mutex') }
    else {
        $markB = [DateTimeOffset]::UtcNow.AddSeconds(-1)
        Start-TestTask -TaskName $taskName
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
    Complete-Step -Failures $failures -Name '5 run B (mutex held)' -Found $found
    Save-StepResult -Id '5' -Found $found
    [void](Wait-For -Seconds 30 -Condition { @(Get-MediaStationProcessesUnder -Folder $versionDir).Count -eq 0 })

    # --- 6. Run C: the supervisor dies, the child stays and nothing else starts ---
    Add-StepBegin -Id '6'
    $found = New-Found
    Start-TestTask -TaskName $taskName
    $pair = $null
    if (-not (Wait-For -Seconds 60 -What 'the supervisor and its child (run C)' -Condition { $script:pair = Find-SupervisorPair -Folder $versionDir; $null -ne $script:pair.Supervisor -and $null -ne $script:pair.Child })) {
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
        $left = @(Get-MediaStationProcessesUnder -Folder $versionDir)
        if ($left.Count -ne 1 -or [int]$left[0].ProcessId -ne [int]$c.ProcessId) { $found.Add("after the supervisor was killed: $($left.Count) processes of the folder ($(@($left | ForEach-Object { $_.ProcessId }) -join ',')), expected only the child $($c.ProcessId)") }
        $cEntries = @(Get-RunEntries -ProcessId $c.ProcessId -ThroughOtherStarts)
        $newStarts = @($cEntries | Where-Object { $_.msg -ceq 'start' }).Count - 1
        if ($newStarts -ne 0) { $found.Add("$newStarts new start entries after the child's own") }
        $process = Get-Process -Id $c.ProcessId -ErrorAction SilentlyContinue
        if ($null -ne $process) { [void]$process.CloseMainWindow() }
        if (-not (Wait-For -Seconds 60 -What 'the child closes' -Condition { $null -eq (Get-Process -Id $c.ProcessId -ErrorAction SilentlyContinue) })) { $found.Add('the child did not close within 60 s') }
    }
    Complete-Step -Failures $failures -Name '6 run C (supervisor killed)' -Found $found
    Save-StepResult -Id '6' -Found $found

    Add-Jsonl -Record ([ordered]@{ utc = [DateTimeOffset]::UtcNow.ToString('o'); step = 'windows restart'; status = 'notApplicable'; reason = "the real restart goes to the user's batch acceptance on UM760" })
    $remarks.Add("Windows restart (Done when 1 of the epic): not applicable here; the real restart goes to the user's batch acceptance on UM760")
}
catch {
    $failures.Add('run aborted: ' + $_.Exception.Message)
}
finally {
    # --- 7. Clean up: only what this run created ---
    Add-StepBegin -Id '7'
    $stepFound = New-Found
    $cleanupState = @{ CheckPids = @() }
    Invoke-RunCleanup -Actions @(
        {
            if ($null -ne $mutex) { try { $mutex.ReleaseMutex() } catch { } ; $mutex.Dispose() }
        },
        {
            if ($null -ne (Get-ScheduledTask -TaskName $taskName -ErrorAction SilentlyContinue)) {
                try { Unregister-ScheduledTask -TaskName $taskName -Confirm:$false } catch { $stepFound.Add("could not remove the test task: $($_.Exception.Message)") }
            }
        },
        {
            if ($null -ne (Get-ScheduledTask -TaskName $defaultTaskName -ErrorAction SilentlyContinue)) {
                try { Unregister-ScheduledTask -TaskName $defaultTaskName -Confirm:$false } catch { $stepFound.Add("could not remove the test task of the default install: $($_.Exception.Message)") }
            }
        },
        {
            if (-not (Stop-ProcessesUnder -Folder $tmp)) { $stepFound.Add('processes of the temporary folder are still running') }
        },
        {
            # The pids this run saw, from the log of its own data root, before that folder is removed.
            $cleanupState.CheckPids = @(Get-StartPids -LogsDir $checkLogsDir)
        },
        {
            for ($try = 0; $try -lt 10 -and (Test-Path -LiteralPath $tmp); $try++) {
                try { Remove-Item -LiteralPath $tmp -Recurse -Force -ErrorAction Stop } catch { Start-Sleep -Seconds 1 }
            }
        },
        {
            if (Test-Path -LiteralPath $tmp) { Note "the temporary folder $tmp could not be removed" }
        },
        {
            if ($null -ne (Get-ScheduledTask -TaskName $taskName -ErrorAction SilentlyContinue)) { $stepFound.Add('the test task is still registered') }
        },
        {
            try { foreach ($problem in (Get-UserLogStartProblems -LogsDir $LogsDir -Since $notBefore -Pids $cleanupState.CheckPids)) { $stepFound.Add($problem) } }
            catch { $stepFound.Add("the log of the user could not be read after the run: $($_.Exception.Message)") }
        },
        {
            foreach ($name in $userFoldersAbsent) { if (Test-Path -LiteralPath (Join-Path $userDataRoot $name)) { $stepFound.Add("$name\ appeared in the data of the user") } }
        },
        {
            try {
                if ((Get-FolderHash -Folder $configDir) -cne $configHashBefore) { $stepFound.Add('the files of the config folder changed during the run') }
            }
            catch { $stepFound.Add("the config folder could not be hashed after the run: $($_.Exception.Message)") }
        },
        {
            if (-not $installRootExisted -and (Test-Path -LiteralPath (Join-Path $localApp 'Programs\MediaStation'))) { $stepFound.Add('Programs\MediaStation was created') }
        }
    ) -OnProblem { param($Message) $stepFound.Add($Message) }
    Complete-Step -Failures $failures -Name '7 cleanup' -Found $stepFound
    Save-StepResult -Id '7' -Found $stepFound
}

Write-RunSteps -Results $stepResults -Begun $stepsBegun -Ledger $stepLedger
Write-Host ''
Write-Host ('Evidence: ' + $evidenceDir)
foreach ($remark in $remarks) { Write-Host ('REMARK: ' + $remark) -ForegroundColor Yellow }
if ($failures.Count -gt 0) {
    Write-Host ('VERDICT FAIL ({0} problems)' -f $failures.Count) -ForegroundColor Red
    $failures | ForEach-Object { Write-Host ('  - ' + $_) }
    exit 1
}
Write-Host 'VERDICT PASS: the package installs to a version folder with a data root of its own (install.json) and a test task; the task starts the supervisor, which starts one child that shows the home screen, passes on the exit code (0, and 3 with the mutex held), holds no mutex, and leaves the child alone when it dies; nothing reaches the log or the folders of the user and the files of the config folder are unchanged.' -ForegroundColor Green
exit 0
