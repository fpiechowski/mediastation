<#
.SYNOPSIS
    Ticket 10.1, 10.2 and 11.20 check: a `native` tile starts its exe through NativeAppHost, takes the foreground, Back leaves it for the home screen (the `home` policy), and Zamknij closes it (N1-N4, on Notepad); after a MediaStation restart over a live app, the start adopts it and starts no second instance (R1-R3, on a stand-in), live on this machine.

.DESCRIPTION
    Everything the run writes lives in a data root of its own (AD-17; the only other writes are the git-ignored build folders of the stand-in project): a copy of the published app under `<tmp>\app\current`, an
    `install.json` beside it that names `<tmp>\data`, so the `config\`, the log and the profiles are the check's, never the user's.
    `<tmp>` is `<LocalApplicationData>\Temp\ms-check-native-<ts>-<pid>`. The user's `config\` is hashed before and after (the hash must
    not change), the user's log must hold no `start` entry of a process of the run, and no process under `<tmp>` is alive after the run.
    The run stops only what runs from under `<tmp>` (its MediaStation copies and the stand-in), never anything else.

    Plex is not on the development machine, so the check uses two stand-ins for it: Notepad (N1-N4) and the SDL stand-in app of
    tools/sdl-app-standin (R1-R3). A generated `apps.json` has one `native` tile per phase (`native-tracer-notepad`, `native-tracer-standin`;
    title and icon of the `native` entry of tools/samples/config/apps.json). The published MediaStation copy runs with the dev harness
    off, so the tile is hosted by NativeAppHost alone (HostSelection.For(Native) is not Missing).

    Notepad of Windows 11 is a packaged app that restores the tabs of the person's last session, so the check never types
    into a Notepad window and never uses `taskkill` on it: it stops with "VERDICT could not run", exit 2, when any Notepad
    process already runs, and the only close it makes is the product's own (`WM_CLOSE` to the window the host attached).

      N1  Before OK there is no `appWindowAttached` and no Notepad process.
      N2  OK on the tile: one `appLaunch` (its `pid`), one `appWindowAttached` with `rootPid` equal to that pid and
          `adopted: false`, `appStateChanged` notRunning>starting>foreground, and the attached window (class `Notepad`; its title
          names the temporary file, or is a bare 'Notatnik' / 'Notepad' because Notepad of Windows 11 keeps the file name in
          the tab; a title that names another document fails) is the foreground window. Screenshot.
      N2b Back (Escape, the keyboard's `back`), with the attached window still on top: the `back` policy of a `native` tile
          is `home` (AD-11), so the log has `action {kind: back}`, `backPolicyApplied {appId, policy: home}` (no `vk`,
          no `cmdId`) and `appStateChanged` foreground>background, no `keyInjection`; the shell is the foreground window
          and the Notepad window exists and is minimized (`IsIconic`). The hook swallows Back over a managed window, so
          Notepad never gets the key. Screenshot.
      N2c OK on the tile: background>foreground with the same window on top, still one `appLaunch` and one `appWindowAttached`.
          Screenshot.
      N3  Home: foreground>background, the shell is the foreground window. Screenshot.
      N4  Long-press OK on the tile (`timing.longPressMs` of input.json + 300 ms) opens the AppMenu, Down, OK ("Zamknij"):
          the log has `appStopped {graceful: true}`, one `processExited {cause: stop}`, `appStateChanged` through
          `stopping` to `notRunning`, no `processKillTimedOut`; the attached window no longer exists (`IsWindow` false),
          the root pid is gone and no Notepad process is left. Screenshot.
    The whole Notepad run has one `appWindowAttached`, one `processExited`, one `appLaunch` and no warn/error but `appIconMissing`.

    R1-R3 (ticket 11.20, F1): the stand-in is started by MediaStation M2, and M2 is closed with the stand-in left alive, as a restart of
    MediaStation does (the exit of MediaStation never stops an app, AD-17). Each of the next instances checks that its tile adopts the
    live stand-in P (window H) and starts no second one:
      R1  M2: OK starts the stand-in (`appLaunch`, `appWindowAttached` `adopted: false`, foreground). M2 exits by `CloseMainWindow`;
          P lives and is the only process under `<tmp>\standin`.
      R2  The check hides H (`SW_HIDE`), so the startup probe of M3 finds no window, waits for `snapshotPublished` and 10 s (no
          `appWindowAttached` yet), shows H again (`SW_SHOWNA`) and presses OK: the start branch. M3 logs one
          `appWindowAttached {adopted: true, rootPid: P, hwnd: H}`, `notRunning>starting` and `starting>foreground`, H on top, no
          `appLaunch`, no `nativeStartFailed`, one stand-in process (P). A branch other than the start is a FAIL.
      R3  M4 with H visible; OK right after `snapshotPublished` (a quick OK after the restart). One `appWindowAttached`
          `{adopted: true}` with P and H, `foreground`, no `appLaunch`, one stand-in process. The branch is logged in the evidence
          (`start`: `notRunning>starting` before the fact; `probe`: `notRunning>background`, then `background>foreground`); both pass.
          Then Zamknij from the AppMenu: `appStopped {graceful: true}`, one `processExited {cause: stop}`, P and H gone, no process
          under `<tmp>\standin`.
    Every instance has no warn/error but `appIconMissing`. Branches that this run does not reach live: the `key:<VK>` policy and the `moonlight`
    Back (unit tests of the Orchestrator and the loop cover them), Home from a gamepad (no pad), the adoption by a launcher whose root exits
    before its window (Plex HTPC, best-effort in the epic acceptance) and the kill after the grace period.
    Evidence (`measurements.jsonl`, screenshots, a copy of the run's log) goes to `%LOCALAPPDATA%\MediaStation\logs\native-tracer-evidence-<ts>`.
    Exit code 0 = PASS, 1 = FAIL, 2 = could not run (foreground.lock still held, MediaStation or Notepad already running, no `dotnet` to build the stand-in).

    Before it starts anything it waits up to -LockWaitMinutes (default 240) for foreground.lock of the pause measurement.

    Steps (AD-22): `$Steps` is `N1`, `N2`, `N3`, `N4`, `R1`, `R2` and `R3` (`N2b` and `N2c` are parts of `N2`). The run prints one
    `STEP <id> PASS|FAIL|COULD-NOT-RUN` line for each step (Write-RunSteps, from the facts of the run), after the cleanup, before the empty line, the
    `Evidence:` line and the verdict. A step has FAIL when a problem came up while it was at work (a problem of the cleanup counts for the last step
    that began), PASS when it ran to its end with no problem, and FAIL when it stopped with no problem. A step that did not begin is COULD-NOT-RUN
    with the reason `lock` while foreground.lock is held, `busy` while MediaStation, its mutex or Notepad runs or `no-build` when MediaStation.exe is missing, and FAIL when no reason fits. A run that
    could not run before the steps prints a STEP line for each step, before the `VERDICT could not run` line. tools/coverage-map.json has an item for each step.

.PARAMETER MediaStation
    The published MediaStation.exe (default: the Release publish folder of this checkout).

.PARAMETER EvidenceDir
    The evidence folder (default `%LOCALAPPDATA%\MediaStation\logs\native-tracer-evidence-<ts>`).

.PARAMETER LockWaitMinutes
    How long to wait for foreground.lock before the run (default 240); a lock still held then stops the run with
    "VERDICT could not run", exit 2 (AGENTS.md, DW-143).

.PARAMETER SelfTest
    Runs the scoring of R1-R3 on artificial log entries and stand-in lists, and the N2 rule for the attached window (class and title) on artificial titles, with no application and no process; every case prints
    one `CASE PASS|FAIL <case>` line (Write-CaseResult). The cases `steps: <case>` run Write-RunSteps on artificial facts and check its `STEP` lines (AD-22). A last pair of cases runs this script as a child
    with a missing MediaStation.exe: exit 2 and the `VERDICT could not run` line, and the `steps:` case, the seven `STEP COULD-NOT-RUN no-build` lines before that line. The case `early exit: a top-level exception` runs it as a child
    with an evidence folder on a drive that does not exist: exit 1, the error text and the seven `STEP FAIL` lines (a top-level `trap`, Write-UnfinishedSteps; DW-451, backlog-42). The children start no application.
    Exit code 0 only when every case passes.

.PARAMETER Manual
    A person runs this live check by hand (AD-21). Without -Manual a live run (no -SelfTest) outside tools/live-run.ps1 (no MS_FOREGROUND_LOCK_OWNER) stops before its
    first action: each step prints STEP <id> COULD-NOT-RUN not-under-runner and the check exits 2. An agent does not pass -Manual.

.EXAMPLE
    powershell -NoProfile -ExecutionPolicy Bypass -File tools/check-native-tracer.ps1
#>
param(
    [string]$MediaStation = '',
    [string]$EvidenceDir = '',
    [ValidateRange(1, 1440)][int]$LockWaitMinutes = 240,
    [switch]$SelfTest,
    [switch]$Manual
)

$ErrorActionPreference = 'Stop'
Import-Module (Join-Path $PSScriptRoot 'MediaStation.Checks.psm1') -Force -DisableNameChecking
Set-ChecksPSModulePath

# The steps of the live run, in order (AD-22): the run prints one STEP line for each, and tools/coverage-map.json has an item for each.
$Steps = @('N1', 'N2', 'N3', 'N4', 'R1', 'R2', 'R3')
if (-not (Test-UnderRunner -Steps $Steps -SelfTest:$SelfTest -Manual:$Manual)) { exit 2 }
# The STEP lines printed. The other facts of the run that Write-RunSteps reads (the count of problems when each step began, the steps that ran to their end) are in the step record below.
$stepLedger = New-Object 'System.Collections.Generic.HashSet[string]' ([System.StringComparer]::Ordinal)
# AD-22 (DW-451, backlog-42): an exception that leaves the top level still prints a STEP FAIL line for each step with none; break keeps the error and the exit code 1.
trap { if (-not $SelfTest -and $null -ne $stepLedger) { Write-UnfinishedSteps -Steps $Steps -Ledger $stepLedger }; break }

$NotepadAppId = 'native-tracer-notepad'
$StandinAppId = 'native-tracer-standin'
$MutexName = 'Local\MediaStation.SingleInstance'
$allowed = @('appIconMissing')

if ([string]::IsNullOrWhiteSpace($MediaStation)) {
    $repoRoot = Split-Path -Parent $PSScriptRoot
    $MediaStation = Join-Path $repoRoot 'src\MediaStation.App\bin\Release\net10.0-windows\win-x64\publish\MediaStation.exe'
}

if (-not ('NativeTracer.Native' -as [type])) {
    Add-Type -Namespace NativeTracer -Name Native -MemberDefinition @'
[DllImport("user32.dll")] public static extern bool IsWindow(IntPtr hWnd);
[DllImport("user32.dll")] public static extern bool IsIconic(IntPtr hWnd);
[DllImport("user32.dll")] public static extern bool IsWindowVisible(IntPtr hWnd);
[DllImport("user32.dll")] public static extern bool ShowWindow(IntPtr hWnd, int nCmdShow);
[DllImport("user32.dll")] public static extern IntPtr GetForegroundWindow();
[DllImport("user32.dll")] public static extern uint GetWindowThreadProcessId(IntPtr hWnd, out uint pid);
'@
}

$native = [NativeTracer.Native]
$problems = New-Object System.Collections.Generic.List[string]
$stepRecord = New-StepRecord -Problems $problems
$stepMarks = $stepRecord.Marks
$stepsDone = $stepRecord.Done
# The check's own data root (AD-17): the copy of the app, its install.json, the config and the log all live under $tmp.
$userDataRoot = Join-Path $env:LOCALAPPDATA 'MediaStation'
$userLogsDir = Join-Path $userDataRoot 'logs'
$userConfigDir = Join-Path $userDataRoot 'config'
$stamp = [DateTime]::UtcNow.ToString('yyyyMMdd-HHmmss')
$tmp = Join-Path ([System.IO.Path]::GetTempPath()) ("ms-check-native-{0}-{1}" -f $stamp, $PID)
$dataRoot = Join-Path $tmp 'data'
$appDir = Join-Path $tmp 'app\current'
$standinDir = Join-Path $tmp 'standin'
$standinExe = Join-Path $standinDir 'sdl-app-standin.exe'
$checkLogsDir = Join-Path $dataRoot 'logs'
$evidenceDir = if ([string]::IsNullOrWhiteSpace($EvidenceDir)) { Join-Path $userLogsDir ('native-tracer-evidence-' + $stamp) } else { $EvidenceDir }
$lockPath = Join-Path $userDataRoot 'pause-measure\foreground.lock'
$utf8 = New-Object System.Text.UTF8Encoding $false
Set-CheckContext -LogsDir $checkLogsDir -EvidenceDir $evidenceDir -EvidenceJsonl (Join-Path $evidenceDir 'measurements.jsonl') -LockPath $lockPath -LockWaitMinutes $LockWaitMinutes `
    -OnProblem { param($Message) $problems.Add($Message) } -Foreground { Get-Foreground }
$notepadExe = Join-Path $env:WINDIR 'System32\notepad.exe'
$tempDir = Join-Path ([System.IO.Path]::GetTempPath()) 'MediaStation.NativeTracer'
$stem = 'mediastation-native-tracer-' + [Guid]::NewGuid().ToString('N').Substring(0, 12)
$tempFile = Join-Path $tempDir ($stem + '.txt')
$AppId = $NotepadAppId
$script:notepadOwnerPid = 0

function Write-RunSteps {
    # AD-22: one STEP line for each step of $Steps, from the facts of the run; it prints nothing else and starts nothing, so -SelfTest runs it on artificial facts.
    # -Marks: step -> the count of problems when the step began, in the order of $Steps. -Done: the steps whose block ran to its end. -Final: the count of problems
    # at the end of the run. The window of a step is the problems from its mark to the mark of the next step that began; the last step that began has the window up to -Final.
    # No mark: the result that goes with -Reason (Get-StepReasonResult: COULD-NOT-RUN lock, busy or no-build), and FAIL when there is no -Reason. A problem in the window: FAIL. A step in -Done with no problem in the window: PASS.
    # A step that began, is not in -Done and has no problem: FAIL (the run stopped in it).
    param(
        [System.Collections.Specialized.OrderedDictionary]$Marks,
        [string[]]$Done = @(),
        [int]$Final = 0,
        [string]$Reason = '',
        [System.Collections.Generic.HashSet[string]]$Ledger = $null
    )
    $result = New-Object 'System.Collections.Generic.Dictionary[string,string]' ([System.StringComparer]::Ordinal)
    $why = New-Object 'System.Collections.Generic.Dictionary[string,string]' ([System.StringComparer]::Ordinal)
    for ($i = 0; $i -lt $Steps.Count; $i++) {
        $id = $Steps[$i]
        $why[$id] = ''
        if (-not $Marks.Contains($id)) {
            if ((Get-StepReasonResult -Reason $Reason).Length -gt 0) { $result[$id] = Get-StepReasonResult -Reason $Reason; $why[$id] = $Reason } else { $result[$id] = 'FAIL' }
            continue
        }
        $end = $Final
        for ($j = $i + 1; $j -lt $Steps.Count; $j++) {
            if ($Marks.Contains($Steps[$j])) { $end = [int]$Marks[$Steps[$j]]; break }
        }
        if ($end -gt [int]$Marks[$id]) { $result[$id] = 'FAIL' }
        elseif ($Done -ccontains $id) { $result[$id] = 'PASS' }
        else { $result[$id] = 'FAIL' }
    }
    Write-StepResult -Id 'N1' -Result $result['N1'] -Reason $why['N1'] -Ledger $Ledger
    Write-StepResult -Id 'N2' -Result $result['N2'] -Reason $why['N2'] -Ledger $Ledger
    Write-StepResult -Id 'N3' -Result $result['N3'] -Reason $why['N3'] -Ledger $Ledger
    Write-StepResult -Id 'N4' -Result $result['N4'] -Reason $why['N4'] -Ledger $Ledger
    Write-StepResult -Id 'R1' -Result $result['R1'] -Reason $why['R1'] -Ledger $Ledger
    Write-StepResult -Id 'R2' -Result $result['R2'] -Reason $why['R2'] -Ledger $Ledger
    Write-StepResult -Id 'R3' -Result $result['R3'] -Reason $why['R3'] -Ledger $Ledger
}

function Stop-CouldNotRun {
    # Every "could not run" before the steps ends here: the STEP lines (COULD-NOT-RUN with the reason `lock`, `busy` or `no-build`, else FAIL), then the VERDICT line, then exit 2.
    param([string]$Reason, [string]$StepReason = '')
    Write-RunSteps -Marks ([ordered]@{}) -Reason $StepReason -Ledger $stepLedger
    Write-Host "VERDICT could not run: $Reason"
    exit 2
}

function Problem { param([string]$Message) $problems.Add($Message); Note "  PROBLEM: $Message" }

function Get-Foreground {
    $window = $native::GetForegroundWindow()
    [uint32]$owner = 0
    [void]$native::GetWindowThreadProcessId($window, [ref]$owner)
    return [ordered]@{ hwnd = $window.ToInt64(); pid = [int]$owner }
}

# The tile's `appStateChanged` entries of the phase as `from>to`.
function Get-Transitions {
    param($App, [int]$Mark)
    return @(Get-Since -App $App -Mark $Mark -Msg 'appStateChanged' | Where-Object { $_.data.appId -eq $script:AppId } | ForEach-Object { '{0}>{1}' -f $_.data.from, $_.data.to })
}

function Wait-State {
    param($App, [int]$Mark, [string]$To, [double]$Seconds)
    return Wait-For -Seconds $Seconds -Condition { @(Get-Since -App $App -Mark $Mark -Msg 'appStateChanged' | Where-Object { $_.data.appId -eq $script:AppId -and $_.data.to -eq $To }).Count -ge 1 }
}


function Test-InTree {
    # The process or one of its ancestors (up to 16 levels) is the root.
    param([int]$ProcessId, [int]$Root)
    $current = $ProcessId
    for ($depth = 0; $depth -lt 16 -and $current -gt 0; $depth++) {
        if ($current -eq $Root) { return $true }
        $process = Get-CimInstance Win32_Process -Filter "ProcessId=$current"
        if ($null -eq $process) { return $false }
        $current = [int]$process.ParentProcessId
    }
    return $false
}

function Get-NotepadWindowProblems {
    # Scores the window the host attached to the Notepad tile of N2. Pure. The window is the host's when its class is the expected one and its title either
    # names the file of the check or is a bare Notepad title: Notepad of Windows 11 keeps the file name in the tab and shows only 'Notatnik' / 'Notepad'
    # (ticket 11.20, E2E attempt 1), so the absence of the file name proves nothing. A title that names another document is never the check's window.
    # Which process the window belongs to is proven by the other N2 asserts (`rootPid` equals the `appLaunch` pid, `adopted: false`, foreground).
    param([string]$Title, [string]$WindowClass, [string]$ExpectedClass, [string]$Stem)
    $found = New-Object System.Collections.Generic.List[string]
    if ($WindowClass -cne $ExpectedClass) { $found.Add("the attached window has class '$WindowClass', expected '$ExpectedClass'") }
    if ($Title.IndexOf($Stem, [StringComparison]::OrdinalIgnoreCase) -lt 0) {
        # No file name in the title: only a bare Notepad title is accepted (an unsaved-changes star and the ' - Notepad' suffix are allowed).
        $core = ($Title.Trim() -replace '^\*\s*', '') -replace '\s+-\s+(Notatnik|Notepad)$', ''
        if ($core -notmatch '^(Notatnik|Notepad|Untitled|Bez\s+tytu\S*)$') { $found.Add("the attached window title '$Title' names another document than the file of the check ($Stem)") }
    }
    return $found.ToArray()
}

function Get-AdoptTransitions {
    # The `from>to` strings of the tile's appStateChanged entries, in order. Pure.
    param([object[]]$Entries, [string]$TileId)
    return @($Entries | Where-Object { $_.msg -ceq 'appStateChanged' -and $_.data.appId -ceq $TileId } | ForEach-Object { '{0}>{1}' -f $_.data.from, $_.data.to })
}

function Get-AdoptRunProblems {
    # Scores one MediaStation instance of R2 or R3 (the stand-in P with the window H was alive before it started). Pure: the entries of the instance, the
    # tile, the expected root pid and window, the branch it must take ('start' or 'any') and the pids of the stand-in processes under <tmp>\standin.
    # Returns @{ Problems; Branch }, Branch is 'start' (notRunning>starting first), 'probe' (notRunning>background first) or 'unknown'.
    param([object[]]$Entries, [string]$TileId, [int]$RootPid, [long]$Hwnd, [string]$ExpectedBranch, [int[]]$StandinPids)
    $found = New-Object System.Collections.Generic.List[string]
    $launches = @($Entries | Where-Object { $_.msg -ceq 'appLaunch' })
    if ($launches.Count -ne 0) { $found.Add("appLaunch x$($launches.Count), expected none (a second instance was started)") }
    $attached = @($Entries | Where-Object { $_.msg -ceq 'appWindowAttached' })
    if ($attached.Count -ne 1) { $found.Add("appWindowAttached x$($attached.Count), expected 1") }
    else {
        if ($attached[0].data.adopted -ne $true) { $found.Add("appWindowAttached adopted is '$($attached[0].data.adopted)', expected true") }
        if ([int]$attached[0].data.rootPid -ne $RootPid) { $found.Add("appWindowAttached rootPid $($attached[0].data.rootPid), expected the stand-in $RootPid") }
        if ([long]$attached[0].data.hwnd -ne $Hwnd) { $found.Add("appWindowAttached hwnd $($attached[0].data.hwnd), expected the window $Hwnd of the stand-in") }
    }
    $failed = @($Entries | Where-Object { $_.msg -ceq 'nativeStartFailed' })
    if ($failed.Count -ne 0) { $found.Add("nativeStartFailed x$($failed.Count)") }
    foreach ($entry in @($Entries | Where-Object { $_.level -in @('warn', 'error') -and $_.msg -cne 'appIconMissing' })) {
        $found.Add(('unexpected log {0}: {1}' -f $entry.level, $entry.msg))
    }
    $transitions = @(Get-AdoptTransitions -Entries $Entries -TileId $TileId)
    $branch = 'unknown'
    if ($transitions.Count -gt 0 -and $transitions[0] -ceq 'notRunning>starting') { $branch = 'start' }
    elseif ($transitions.Count -gt 0 -and $transitions[0] -ceq 'notRunning>background') { $branch = 'probe' }
    $expected = @{ start = 'notRunning>starting starting>foreground'; probe = 'notRunning>background background>foreground' }
    if ($branch -ceq 'unknown') { $found.Add("appStateChanged [$($transitions -join ', ')] starts neither with notRunning>starting nor with notRunning>background") }
    elseif (($transitions -join ' ') -cne $expected[$branch]) { $found.Add("appStateChanged [$($transitions -join ', ')], expected [$($expected[$branch] -replace ' ', ', ')] (branch $branch)") }
    if ($ExpectedBranch -ceq 'start' -and $branch -cne 'start') { $found.Add("the branch was '$branch', expected 'start'") }
    $pids = @($StandinPids)
    if ($pids.Count -ne 1 -or ($pids.Count -eq 1 -and [int]$pids[0] -ne $RootPid)) { $found.Add("stand-in processes under the check's folder: [$($pids -join ', ')], expected only $RootPid") }
    return [pscustomobject]@{ Problems = $found.ToArray(); Branch = $branch }
}

function Get-AdoptStopProblems {
    # Scores the Zamknij of R3 on the entries since the stop began. Pure.
    param([object[]]$Entries, [string]$TileId)
    $found = New-Object System.Collections.Generic.List[string]
    $stopped = @($Entries | Where-Object { $_.msg -ceq 'appStopped' -and $_.data.appId -ceq $TileId })
    $exited = @($Entries | Where-Object { $_.msg -ceq 'processExited' -and $_.data.appId -ceq $TileId })
    if ($stopped.Count -ne 1 -or $stopped[0].data.graceful -ne $true) { $found.Add("expected one appStopped {graceful: true}, got $($stopped.Count)") }
    if ($exited.Count -ne 1 -or $exited[0].data.cause -cne 'stop') { $found.Add("expected one processExited {cause: stop}, got $($exited.Count)") }
    if (@($Entries | Where-Object { $_.msg -ceq 'processKillTimedOut' }).Count -ne 0) { $found.Add('processKillTimedOut') }
    return $found.ToArray()
}

function Invoke-SelfTest {
    # No application and no process: the scoring of R1-R3 on artificial entries and stand-in lists.
    # Every case prints one CASE line (Write-CaseResult); one ledger for the run, so a case name cannot be printed twice.
    $script:failed = 0
    $script:caseLedger = New-Object 'System.Collections.Generic.HashSet[string]' ([System.StringComparer]::Ordinal)
    function Assert-Case {
        param([string]$Name, [bool]$Ok, [string]$Detail = '')
        if ($Ok) { Write-CaseResult -Name $Name -Result PASS -Ledger $script:caseLedger } else { $script:failed++; Write-CaseResult -Name $Name -Result FAIL -Detail $Detail -Ledger $script:caseLedger }
    }
    $tile = 'native-tracer-standin'
    $startLines = @(
        '{"msg":"appStateChanged","level":"info","data":{"appId":"native-tracer-standin","from":"notRunning","to":"starting"}}',
        '{"msg":"appWindowAttached","level":"info","data":{"appId":"native-tracer-standin","hwnd":7001,"class":"SDL_app","rootPid":700,"adopted":true}}',
        '{"msg":"appStateChanged","level":"info","data":{"appId":"native-tracer-standin","from":"starting","to":"foreground"}}',
        '{"msg":"appIconMissing","level":"warn","data":{"appId":"native-tracer-standin"}}'
    )
    $probeLines = @(
        '{"msg":"appStateChanged","level":"info","data":{"appId":"native-tracer-standin","from":"notRunning","to":"background"}}',
        '{"msg":"appWindowAttached","level":"info","data":{"appId":"native-tracer-standin","hwnd":7001,"class":"SDL_app","rootPid":700,"adopted":true}}',
        '{"msg":"appStateChanged","level":"info","data":{"appId":"native-tracer-standin","from":"background","to":"foreground"}}'
    )
    $entriesOf = { param([string[]]$Text) @($Text | ForEach-Object { $_ | ConvertFrom-Json }) }
    $score = { param([string[]]$Lines, [string]$Branch, [int[]]$Standins) Get-AdoptRunProblems -Entries (& $entriesOf $Lines) -TileId $tile -RootPid 700 -Hwnd 7001 -ExpectedBranch $Branch -StandinPids $Standins }
    $good = & $score $startLines 'start' @(700)
    Assert-Case 'R2: a clean start-branch run' (@($good.Problems).Count -eq 0 -and $good.Branch -ceq 'start') ("problems [{0}] branch {1}" -f (@($good.Problems) -join '; '), $good.Branch)
    $goodProbe = & $score $probeLines 'any' @(700)
    Assert-Case 'R3: a clean probe-branch run' (@($goodProbe.Problems).Count -eq 0 -and $goodProbe.Branch -ceq 'probe') ("problems [{0}] branch {1}" -f (@($goodProbe.Problems) -join '; '), $goodProbe.Branch)
    $goodStartAny = & $score $startLines 'any' @(700)
    Assert-Case 'R3: the start branch passes too' (@($goodStartAny.Problems).Count -eq 0 -and $goodStartAny.Branch -ceq 'start') (@($goodStartAny.Problems) -join '; ')
    $badProbeForStart = & $score $probeLines 'start' @(700)
    Assert-Case 'R2: the probe branch is a problem where the start is expected' (@($badProbeForStart.Problems).Count -ge 1) 'the scoring let the branch through'
    $mutations = [ordered]@{
        'an appLaunch' = { param($l) @($l) + '{"msg":"appLaunch","level":"info","data":{"appId":"native-tracer-standin","pid":900}}' }
        'adopted false' = { param($l) @($l | ForEach-Object { $_ -replace '"adopted":true', '"adopted":false' }) }
        'another root pid' = { param($l) @($l | ForEach-Object { $_ -replace '"rootPid":700', '"rootPid":701' }) }
        'another window' = { param($l) @($l | ForEach-Object { $_ -replace '"hwnd":7001', '"hwnd":7002' }) }
        'a nativeStartFailed' = { param($l) @($l) + '{"msg":"nativeStartFailed","level":"warn","data":{"appId":"native-tracer-standin","reason":"exitedBeforeWindow"}}' }
        'a warn entry' = { param($l) @($l) + '{"msg":"commandFailed","level":"warn","data":{"appId":"native-tracer-standin","errorCode":"WindowNotFound"}}' }
        'no appWindowAttached' = { param($l) @($l | Where-Object { $_ -notlike '*appWindowAttached*' }) }
        'two appWindowAttached' = { param($l) @($l) + @($l | Where-Object { $_ -like '*appWindowAttached*' }) }
        'a missing foreground transition' = { param($l) @($l | Where-Object { $_ -notlike '*"to":"foreground"*' }) }
    }
    foreach ($name in $mutations.Keys) {
        $result = & $score (& $mutations[$name] $startLines) 'start' @(700)
        Assert-Case "R2: $name is a problem" (@($result.Problems).Count -ge 1) 'the scoring let it through'
    }
    $twoStandins = & $score $startLines 'start' @(700, 701)
    Assert-Case 'R2: two stand-in processes are a problem' (@($twoStandins.Problems).Count -ge 1) 'the scoring let it through'
    $noStandin = & $score $startLines 'start' @()
    Assert-Case 'R2: no stand-in process is a problem' (@($noStandin.Problems).Count -ge 1) 'the scoring let it through'
    $otherStandin = & $score $startLines 'start' @(701)
    Assert-Case 'R2: another stand-in pid is a problem' (@($otherStandin.Problems).Count -ge 1) 'the scoring let it through'
    $stopLines = @(
        '{"msg":"appStopped","level":"info","data":{"appId":"native-tracer-standin","cmdId":5,"graceful":true}}',
        '{"msg":"processExited","level":"info","data":{"appId":"native-tracer-standin","cause":"stop"}}'
    )
    Assert-Case 'R3: a clean Zamknij' (@(Get-AdoptStopProblems -Entries (& $entriesOf $stopLines) -TileId $tile).Count -eq 0) 'a clean stop was refused'
    $stopMutations = [ordered]@{
        'a kill (graceful false)' = { param($l) @($l | ForEach-Object { $_ -replace '"graceful":true', '"graceful":false' }) }
        'an exit by itself' = { param($l) @($l | ForEach-Object { $_ -replace '"cause":"stop"', '"cause":"exit"' }) }
        'no processExited' = { param($l) @($l | Where-Object { $_ -notlike '*processExited*' }) }
        'a processKillTimedOut' = { param($l) @($l) + '{"msg":"processKillTimedOut","level":"warn","data":{"pid":700}}' }
    }
    foreach ($name in $stopMutations.Keys) {
        $result = @(Get-AdoptStopProblems -Entries (& $entriesOf (& $stopMutations[$name] $stopLines)) -TileId $tile)
        Assert-Case "R3: Zamknij with $name is a problem" ($result.Count -ge 1) 'the scoring let it through'
    }
    # N2: the window the host attached to the Notepad tile (11.20: Notepad of Windows 11 keeps the file name in the tab, the title is a bare 'Notatnik').
    $stemText = 'mediastation-native-tracer-0123456789ab'
    $windowCases = [ordered]@{
        'a title that names the file' = @{ Title = "$stemText - Notepad"; Class = 'Notepad'; Ok = $true }
        'a title that names the file in another case' = @{ Title = "*$($stemText.ToUpperInvariant()).txt - Notatnik"; Class = 'Notepad'; Ok = $true }
        'a bare Polish title' = @{ Title = 'Notatnik'; Class = 'Notepad'; Ok = $true }
        'a bare English title' = @{ Title = 'Notepad'; Class = 'Notepad'; Ok = $true }
        'an untitled document with the suffix' = @{ Title = 'Untitled - Notepad'; Class = 'Notepad'; Ok = $true }
        'a Polish untitled document' = @{ Title = 'Bez tytulu - Notatnik'; Class = 'Notepad'; Ok = $true }
        'an unsaved star on a bare title' = @{ Title = '*Notatnik'; Class = 'Notepad'; Ok = $true }
        'another document in the title' = @{ Title = 'notes.txt - Notatnik'; Class = 'Notepad'; Ok = $false }
        'another document with the star' = @{ Title = '*todo.txt - Notepad'; Class = 'Notepad'; Ok = $false }
        'a title of another program' = @{ Title = 'Calculator'; Class = 'Notepad'; Ok = $false }
        'an empty title (the window is gone)' = @{ Title = ''; Class = 'Notepad'; Ok = $false }
        'another window class (bare title)' = @{ Title = 'Notatnik'; Class = 'SDL_app'; Ok = $false }
        'another window class (file in the title)' = @{ Title = "$stemText - Notepad"; Class = 'Chrome_WidgetWin_1'; Ok = $false }
        'no window class' = @{ Title = 'Notatnik'; Class = ''; Ok = $false }
    }
    foreach ($name in $windowCases.Keys) {
        $case = $windowCases[$name]
        $result = @(Get-NotepadWindowProblems -Title $case.Title -WindowClass $case.Class -ExpectedClass 'Notepad' -Stem $stemText)
        Assert-Case "N2: $name" (($result.Count -eq 0) -eq $case.Ok) ("title '{0}', class '{1}': problems [{2}], expected {3}" -f $case.Title, $case.Class, ($result -join '; '), $(if ($case.Ok) { 'none' } else { 'a problem' }))
    }
    # AD-22: Write-RunSteps on artificial facts (no application, no process): each case checks the exact STEP lines, in the order of $Steps, and Get-StepLineProblems.
    $marksOf = { param([int[]]$Counts) $marks = [ordered]@{}; for ($i = 0; $i -lt $Counts.Count; $i++) { $marks[$Steps[$i]] = $Counts[$i] }; $marks }
    $stepsCase = {
        param([string]$Name, [string[]]$Expected, [System.Collections.Specialized.OrderedDictionary]$Marks, [string[]]$Done, [int]$Final, [string]$Reason = '')
        $expectedLines = @(for ($i = 0; $i -lt $Steps.Count; $i++) { 'STEP {0} {1}' -f $Steps[$i], $Expected[$i] })
        $printed = @(& { Write-RunSteps -Marks $Marks -Done $Done -Final $Final -Reason $Reason -Ledger (New-Object 'System.Collections.Generic.HashSet[string]') } 6>&1 | ForEach-Object { [string]$_ })
        $found = @(Get-StepLineProblems -Lines $printed -Steps $Steps)
        Assert-Case "steps: $Name" ((($printed -join "`n") -ceq ($expectedLines -join "`n")) -and $found.Count -eq 0) "STEP lines [$($printed -join ' | ')], expected [$($expectedLines -join ' | ')], problems [$($found -join '; ')]"
    }
    $allPass = @('PASS') * 7
    & $stepsCase 'a full run' $allPass (& $marksOf @(0, 0, 0, 0, 0, 0, 0)) $Steps 0
    & $stepsCase 'a problem in N3' @('PASS', 'PASS', 'FAIL', 'PASS', 'PASS', 'PASS', 'PASS') (& $marksOf @(0, 0, 0, 1, 1, 1, 1)) $Steps 1
    & $stepsCase 'run aborted in R2' @('PASS', 'PASS', 'PASS', 'PASS', 'PASS', 'FAIL', 'FAIL') (& $marksOf @(0, 0, 0, 0, 0, 0)) @('N1', 'N2', 'N3', 'N4', 'R1') 1
    & $stepsCase 'a cleanup problem' @('PASS', 'PASS', 'PASS', 'PASS', 'PASS', 'PASS', 'FAIL') (& $marksOf @(0, 0, 0, 0, 0, 0, 0)) $Steps 1
    & $stepsCase 'lock' (@('COULD-NOT-RUN lock') * 7) ([ordered]@{}) @() 0 'lock'
    & $stepsCase 'busy' (@('COULD-NOT-RUN busy') * 7) ([ordered]@{}) @() 0 'busy'
    & $stepsCase 'no build' (@('COULD-NOT-RUN no-build') * 7) ([ordered]@{}) @() 0 'no-build'
    & $stepsCase 'no step began and no reason fits' (@('FAIL') * 7) ([ordered]@{}) @() 0

    # AD-22: this script runs as a child of this edition with a MediaStation.exe that does not exist. The child stops in the preflight (exit 2), before the lock wait,
    # the build and any process; LOCALAPPDATA and -EvidenceDir are in a temp folder. One run gives two cases: the exit code and the VERDICT line, and `steps:`,
    # one STEP COULD-NOT-RUN no-build line for each step, in order, before the VERDICT line.
    $ErrorActionPreference = 'Continue'
    $edition = (Get-Process -Id $PID).Path
    $selfTemp = Join-Path ([System.IO.Path]::GetTempPath()) ('check-native-tracer-selftest-' + [Guid]::NewGuid().ToString('N'))
    $savedLocalAppData = $env:LOCALAPPDATA
    try {
        [void](New-Item -ItemType Directory -Path $selfTemp -Force)
        $env:LOCALAPPDATA = $selfTemp
        $caseName = 'no MediaStation.exe'
        $out = @(& $edition -NoProfile -ExecutionPolicy Bypass -File $PSCommandPath -Manual -MediaStation (Join-Path $selfTemp 'missing.exe') -EvidenceDir (Join-Path $selfTemp 'evidence') 2>&1 | ForEach-Object { [string]$_ })
        $code = $LASTEXITCODE
        $verdicts = @($out | Where-Object { $_ -like 'VERDICT could not run: MediaStation.exe not found*' })
        Assert-Case $caseName ($code -eq 2 -and $verdicts.Count -eq 1) "exit $code, output [$($out -join ' | ')]"
        $stepLines = @($out | Where-Object { $_.StartsWith('STEP ', [StringComparison]::Ordinal) })
        $expected = @($Steps | ForEach-Object { "STEP $_ COULD-NOT-RUN no-build" })
        $stepProblems = @(Get-StepLineProblems -Lines $out -Steps $Steps)
        $seenVerdict = $false
        $late = $false
        foreach ($line in $out) {
            if ($line.StartsWith('VERDICT ', [StringComparison]::Ordinal)) { $seenVerdict = $true }
            elseif ($seenVerdict -and $line.StartsWith('STEP ', [StringComparison]::Ordinal)) { $late = $true }
        }
        Assert-Case "steps: $caseName" ((($stepLines -join "`n") -ceq ($expected -join "`n")) -and $stepProblems.Count -eq 0 -and $seenVerdict -and -not $late) "STEP lines [$($stepLines -join ' | ')], expected [$($expected -join ' | ')], line problems [$($stepProblems -join '; ')], VERDICT seen $seenVerdict, a STEP line after it $late"
        # AD-22 (DW-451, backlog-42): an exception at the top level (here Join-Path on a drive that does not exist, in the Set-CheckContext line before the preflight) still prints one
        # STEP FAIL line for each step of $Steps, with the error text and exit code 1. The child stops before the preflight, so it starts no application.
        $caseName = 'early exit: a top-level exception'
        $out = @(& $edition -NoProfile -ExecutionPolicy Bypass -File $PSCommandPath -Manual -MediaStation (Join-Path $selfTemp 'missing.exe') -EvidenceDir 'msnodrive:\evidence' 2>&1 | ForEach-Object { [string]$_ })
        $code = $LASTEXITCODE
        $stepLines = @($out | Where-Object { $_.StartsWith('STEP ', [StringComparison]::Ordinal) })
        $expected = @($Steps | ForEach-Object { "STEP $_ FAIL" })
        $stepProblems = @(Get-StepLineProblems -Lines $out -Steps $Steps)
        $errorLines = @($out | Where-Object { $_.Contains('msnodrive') })
        Assert-Case $caseName ($code -eq 1 -and (($stepLines -join "`n") -ceq ($expected -join "`n")) -and $stepProblems.Count -eq 0 -and $errorLines.Count -gt 0) "exit $code (expected 1), STEP lines [$($stepLines -join ' | ')], expected [$($expected -join ' | ')], line problems [$($stepProblems -join '; ')], lines with msnodrive $($errorLines.Count), output [$($out -join ' | ')]"
    }
    finally {
        $env:LOCALAPPDATA = $savedLocalAppData
        Remove-Item -LiteralPath $selfTemp -Recurse -Force -ErrorAction SilentlyContinue
    }
    if ($script:failed -gt 0) { Write-Host "FAILED: $($script:failed) case(s)"; exit 1 }
    Write-Host 'All self-test cases passed.'
    exit 0
}

if ($SelfTest) { Invoke-SelfTest }

# --- Preflight: a missing prerequisite is "could not run" (exit 2), not a FAIL. ---
if (-not (Test-Path -LiteralPath $MediaStation)) { Stop-CouldNotRun "MediaStation.exe not found: $MediaStation - publish Release first." -StepReason 'no-build' }
if (-not (Test-Path -LiteralPath $notepadExe)) { Stop-CouldNotRun "$notepadExe not found." }
if ($null -eq (Get-Command -Name 'dotnet' -ErrorAction SilentlyContinue)) { Stop-CouldNotRun 'dotnet not found: the stand-in app cannot be built.' }
# The pause measurement holds the foreground while foreground.lock is held (AGENTS.md, DW-143); the wait can be long,
# so the checks of what it may find running come after it.
$lockReason = Wait-ForegroundLock
if ($lockReason) { Stop-CouldNotRun -Reason $lockReason -StepReason 'lock' }
if (@(Get-Process -Name 'MediaStation' -ErrorAction SilentlyContinue).Count -gt 0) { Stop-CouldNotRun 'MediaStation is already running; close it and retry.' -StepReason 'busy' }
# A MediaStation of the user's (or any instance holding the mutex) is never touched: it ends the run before anything starts.
$mutexProbe = $null
if ([System.Threading.Mutex]::TryOpenExisting($MutexName, [ref]$mutexProbe)) { $mutexProbe.Dispose(); Stop-CouldNotRun "the instance mutex $MutexName is held: another MediaStation instance runs." -StepReason 'busy' }
if ((Get-NotepadProcessCount) -gt 0) { Stop-CouldNotRun 'Notepad is already running (its tabs are a person''s work); close it and retry.' -StepReason 'busy' }

$sample = @((Get-Content -LiteralPath (Join-Path $PSScriptRoot 'samples\config\apps.json') -Raw -Encoding UTF8 | ConvertFrom-Json).apps | Where-Object { $_.type -eq 'native' })
if ($sample.Count -lt 1) { throw 'tools/samples/config/apps.json has no native entry.' }
$inputConfig = Get-Content -LiteralPath (Join-Path $PSScriptRoot 'samples\config\input.json') -Raw -Encoding UTF8 | ConvertFrom-Json
$LongPressMs = if ($null -ne $inputConfig.timing -and $null -ne $inputConfig.timing.longPressMs) { [int]$inputConfig.timing.longPressMs } else { 600 }

[void](New-Item -ItemType Directory -Path $evidenceDir -Force)
[void](New-Item -ItemType Directory -Path $tempDir -Force)
$machine = [ordered]@{ computer = $env:COMPUTERNAME; board = (Get-CimInstance Win32_BaseBoard).Product; model = (Get-CimInstance Win32_ComputerSystem).Model; mediaStation = $MediaStation; notepad = $notepadExe }
Note ('machine ' + ($machine | ConvertTo-Json -Compress))
Add-Jsonl -Record ([ordered]@{ utc = [DateTimeOffset]::UtcNow.ToString('o'); stage = 'machine'; machine = $machine })

$notepadTile = [ordered]@{ type = 'native'; id = $NotepadAppId; category = [string]$sample[0].category; title = [string]$sample[0].title; icon = [string]$sample[0].icon; exe = $notepadExe; args = @($tempFile) }
$standinTile = [ordered]@{ type = 'native'; id = $StandinAppId; category = [string]$sample[0].category; title = 'Native tracer stand-in'; icon = [string]$sample[0].icon; exe = $standinExe; args = @() }
$appExe = Join-Path $appDir (Split-Path -Leaf $MediaStation)
$instances = New-Object System.Collections.Generic.List[object]
$notBefore = [DateTimeOffset]::UtcNow
$userConfigHashBefore = Get-FolderHash -Folder $userConfigDir

function Start-Run {
    $started = Start-Process -FilePath $appExe -PassThru
    $instances.Add($started)
    Note ('MediaStation pid {0}' -f $started.Id)
    Add-Jsonl -Record ([ordered]@{ utc = [DateTimeOffset]::UtcNow.ToString('o'); stage = 'mediastation-start'; pid = $started.Id })
    if (-not (Wait-For -Seconds 30 -Condition { $started.Refresh(); $started.MainWindowHandle -ne 0 })) { throw 'MediaStation window did not appear within 30s.' }
    if (-not (Wait-For -Seconds 30 -Condition { @(Get-RunEntries -ProcessId $started.Id -Msg 'snapshotPublished').Count -ge 1 })) { throw 'No snapshotPublished within 30s.' }
    if (@(Get-RunEntries -ProcessId $started.Id -Msg 'devHarnessEnabled').Count -ne 0) { throw 'The dev harness is enabled.' }
    return $started
}

function Stop-Run {
    # The way a restart of MediaStation ends the instance: its own window close; a forced stop only of this pid when it does not leave.
    param($Run)
    if ($null -ne $Run -and -not $Run.HasExited) {
        [void]$Run.CloseMainWindow()
        if (-not $Run.WaitForExit(8000)) { Stop-Process -Id $Run.Id -Force -ErrorAction SilentlyContinue }
    }
}

function Get-StandinPids { return @(Get-ProcessesUnder -Folder $standinDir | Where-Object { [string]$_.Name -ieq 'sdl-app-standin.exe' } | ForEach-Object { [int]$_.ProcessId }) }

$app = $null
try {
    Start-StepPart -Id 'N1'
    # The copy of the published app and its install.json (AD-17: beside the version folder), then the check's own config.
    [void](New-Item -ItemType Directory -Path (Split-Path -Parent $appDir) -Force)
    Copy-Item -LiteralPath (Split-Path -Parent $MediaStation) -Destination $appDir -Recurse -Force
    [System.IO.File]::WriteAllText((Join-Path $tmp 'app\install.json'), (([ordered]@{ schemaVersion = 1; dataRoot = $dataRoot } | ConvertTo-Json -Compress)), $utf8)
    Note "data root $dataRoot, app copy $appDir"
    [System.IO.File]::WriteAllText($tempFile, '', $utf8)
    Remove-Item Env:\MEDIASTATION_DEV_HARNESS -ErrorAction SilentlyContinue
    # Windows PowerShell 5.1 turns native stderr into a terminating error under 'Stop'; a build that writes to stderr is judged by its exit code.
    $build = @(& {
            $ErrorActionPreference = 'Continue'
            & dotnet build (Join-Path $PSScriptRoot 'sdl-app-standin\sdl-app-standin.csproj') -c Release -o $standinDir 2>&1 | ForEach-Object { [string]$_ }
        })
    $buildExit = $LASTEXITCODE
    [System.IO.File]::WriteAllLines((Join-Path $evidenceDir 'standin-build-output.txt'), [string[]]$build, $utf8)
    if ($buildExit -ne 0 -or -not (Test-Path -LiteralPath $standinExe)) { throw "the stand-in app did not build (exit $buildExit)" }

    # ===== Notepad phase: N1-N4 =====
    $script:AppId = $NotepadAppId
    Write-CheckConfig -DataRoot $dataRoot -Apps @($notepadTile)
    $app = Start-Run
    Note ('tile {0} -> {1} {2}' -f $NotepadAppId, $notepadExe, $tempFile)

    # N1: nothing attached and no Notepad before OK.
    Note '=== N1. before OK ==='
    $beforeAttached = @(Get-RunEntries -ProcessId $app.Id -Msg 'appWindowAttached').Count
    $beforeNotepad = Get-NotepadProcessCount
    Note ('N1: appWindowAttached {0}, Notepad processes {1}' -f $beforeAttached, $beforeNotepad)
    if ($beforeAttached -ne 0) { Problem "N1: appWindowAttached x$beforeAttached before OK" }
    if ($beforeNotepad -ne 0) { Problem "N1: $beforeNotepad Notepad process(es) before OK" }
    Complete-StepPart -Id 'N1'

    # N2: OK starts the tile (N2b and N2c below are parts of N2).
    Start-StepPart -Id 'N2'
    Note '=== N2. OK on the tile ==='
    $mark = Get-Mark -App $app
    Send-ShellTileKey -App $app -Vk 0x0D -Name 'OK (start)'
    if (-not (Wait-For -Seconds 30 -Condition { @(Get-Since -App $app -Mark $mark -Msg 'appWindowAttached').Count -ge 1 })) { throw 'N2: no appWindowAttached within 30s (the Notepad window never appeared).' }
    if (-not (Wait-State -App $app -Mark $mark -To 'foreground' -Seconds 15)) { Problem 'N2: the tile did not reach foreground' }
    $attachedList = @(Get-Since -App $app -Mark $mark -Msg 'appWindowAttached')
    $launchList = @(Get-Since -App $app -Mark $mark -Msg 'appLaunch')
    $attached = $attachedList[0]
    $window = [IntPtr]([int64]$attached.data.hwnd)
    $rootPid = [int]$attached.data.rootPid
    $edgeFront = Wait-For -Seconds 10 -Condition { (Get-Foreground).hwnd -eq $window.ToInt64() }
    # The file name reaches the title a moment after the window exists, and Notepad of Windows 11 may keep it in the tab only: wait for it, then score what is there.
    $title = Wait-WindowTitle -Handle $window -Contains $stem -Seconds 5
    [uint32]$ownerPid = 0
    [void]$native::GetWindowThreadProcessId($window, [ref]$ownerPid)
    $script:notepadOwnerPid = [int]$ownerPid
    $transitions = @(Get-Transitions -App $app -Mark $mark)
    Note ('N2: root {0}, window 0x{1:X} "{2}", owner pid {3}, class {4}, adopted {5}, appStateChanged [{6}], window foreground {7}' -f $rootPid, $window.ToInt64(), $title, $ownerPid, $attached.data.class, $attached.data.adopted, ($transitions -join ', '), $edgeFront)
    if ($attachedList.Count -ne 1) { Problem "N2: appWindowAttached x$($attachedList.Count), expected 1" }
    if ($launchList.Count -ne 1) { Problem "N2: appLaunch x$($launchList.Count), expected 1" }
    elseif ([int]$launchList[0].data.pid -ne $rootPid) { Problem "N2: rootPid $rootPid differs from the appLaunch pid $($launchList[0].data.pid)" }
    if ($attached.data.adopted -ne $false) { Problem "N2: appWindowAttached adopted is '$($attached.data.adopted)', expected false" }
    if (($transitions -join ' ') -ne 'notRunning>starting starting>foreground') { Problem ("N2: appStateChanged [{0}], expected [notRunning>starting, starting>foreground]" -f ($transitions -join ', ')) }
    foreach ($problem in @(Get-NotepadWindowProblems -Title $title -WindowClass ([string]$attached.data.class) -ExpectedClass 'Notepad' -Stem $stem)) { Problem "N2: $problem" }
    if (-not $edgeFront) { Problem ("N2: the attached window is not the foreground window ({0})" -f ((Get-Foreground) | ConvertTo-Json -Compress)) }
    [void](Save-Evidence -Stage 'n2-foreground' -Window $window -Extra @{ rootPid = $rootPid; ownerPid = $ownerPid; title = $title; transitions = $transitions; windowForeground = $edgeFront })

    # N2b: Back (Escape) over the attached window runs the `home` policy of a native tile. Notepad stays on top, so no Set-Front.
    Note '=== N2b. Back ==='
    $mark = Get-Mark -App $app
    Start-Sleep -Seconds 2
    Note 'injected Back (Escape)'
    Send-Key -Vk 0x1B
    if (-not (Wait-State -App $app -Mark $mark -To 'background' -Seconds 10)) { Problem 'N2b: the tile did not reach background on Back' }
    $shellTop = Wait-For -Seconds 5 -Condition { (Get-Foreground).pid -eq $app.Id }
    $minimized = Wait-For -Seconds 5 -Condition { $native::IsWindow($window) -and $native::IsIconic($window) }
    $transitions = @(Get-Transitions -App $app -Mark $mark)
    $backActions = @(Get-Since -App $app -Mark $mark -Msg 'action' | Where-Object { [string]$_.data.kind -eq 'back' })
    $applied = @(Get-Since -App $app -Mark $mark -Msg 'backPolicyApplied')
    $injected = @(Get-Since -App $app -Mark $mark -Msg 'keyInjection')
    Note ('N2b: action back x{0}, backPolicyApplied {1}, keyInjection x{2}, appStateChanged [{3}], shell foreground {4}, window minimized {5}' -f $backActions.Count, (@($applied | ForEach-Object { $_.data | ConvertTo-Json -Compress }) -join ' '), $injected.Count, ($transitions -join ', '), $shellTop, $minimized)
    if ($backActions.Count -ne 1) { Problem "N2b: action {kind: back} x$($backActions.Count), expected 1" }
    if ($applied.Count -ne 1) { Problem "N2b: backPolicyApplied x$($applied.Count), expected 1" }
    elseif ($applied[0].data.appId -ne $NotepadAppId -or $applied[0].data.policy -ne 'home' -or $null -ne $applied[0].data.vk -or $null -ne $applied[0].data.cmdId) { Problem ("N2b: backPolicyApplied is {0}, expected {{appId: {1}, policy: home}} only" -f ($applied[0].data | ConvertTo-Json -Compress), $NotepadAppId) }
    if ($injected.Count -ne 0) { Problem "N2b: keyInjection x$($injected.Count) on a home policy" }
    if (($transitions -join ' ') -ne 'foreground>background') { Problem ("N2b: appStateChanged [{0}], expected [foreground>background]" -f ($transitions -join ', ')) }
    if (-not $shellTop) { Problem 'N2b: the shell is not the foreground window after Back' }
    if (-not $minimized) { Problem 'N2b: the Notepad window is not minimized after Back' }
    [void](Save-Evidence -Stage 'n2b-back' -Window $window -Extra @{ transitions = $transitions; backActions = $backActions.Count; policy = @($applied | ForEach-Object { $_.data }); shellForeground = $shellTop; minimized = $minimized })

    # N2c: OK on the tile brings the same window back.
    Note '=== N2c. OK on the tile (back to the app) ==='
    $mark = Get-Mark -App $app
    Send-ShellTileKey -App $app -Vk 0x0D -Name 'OK (resume)'
    if (-not (Wait-State -App $app -Mark $mark -To 'foreground' -Seconds 15)) { Problem 'N2c: the tile did not return to foreground' }
    $edgeFront = Wait-For -Seconds 10 -Condition { (Get-Foreground).hwnd -eq $window.ToInt64() }
    $transitions = @(Get-Transitions -App $app -Mark $mark)
    $again = @(Get-Since -App $app -Mark $mark | Where-Object { $_.msg -in @('appLaunch', 'appWindowAttached') })
    Note ('N2c: appStateChanged [{0}], window foreground {1}, appLaunch/appWindowAttached since Back {2}' -f ($transitions -join ', '), $edgeFront, $again.Count)
    if (($transitions -join ' ') -ne 'background>foreground') { Problem ("N2c: appStateChanged [{0}], expected [background>foreground]" -f ($transitions -join ', ')) }
    if (-not $edgeFront) { Problem ("N2c: the same window is not the foreground window ({0})" -f ((Get-Foreground) | ConvertTo-Json -Compress)) }
    if ($again.Count -ne 0) { Problem "N2c: a second appLaunch or appWindowAttached ($($again.Count)) on the return" }
    [void](Save-Evidence -Stage 'n2c-resumed' -Window $window -Extra @{ transitions = $transitions; windowForeground = $edgeFront })
    Complete-StepPart -Id 'N2'

    # N3: Home sends it to the background and puts the shell on top.
    Start-StepPart -Id 'N3'
    Note '=== N3. Home ==='
    $mark = Get-Mark -App $app
    Note 'injected Home'
    Send-Key -Vk 0x24
    if (-not (Wait-State -App $app -Mark $mark -To 'background' -Seconds 10)) { Problem 'N3: the tile did not reach background' }
    $shellTop = Wait-For -Seconds 5 -Condition { (Get-Foreground).pid -eq $app.Id }
    $transitions = @(Get-Transitions -App $app -Mark $mark)
    Note ('N3: appStateChanged [{0}], shell foreground {1}' -f ($transitions -join ', '), $shellTop)
    if (($transitions -join ' ') -ne 'foreground>background') { Problem ("N3: appStateChanged [{0}], expected [foreground>background]" -f ($transitions -join ', ')) }
    if (-not $shellTop) { Problem 'N3: the shell is not the foreground window after Home' }
    if (-not $native::IsWindow($window)) { Problem 'N3: the Notepad window vanished on Home' }
    [void](Save-Evidence -Stage 'n3-home' -Window $window -Extra @{ transitions = $transitions; shellForeground = $shellTop })
    Complete-StepPart -Id 'N3'

    # N4: long-press OK opens the AppMenu, Down, OK = Zamknij.
    Start-StepPart -Id 'N4'
    Note '=== N4. Zamknij ==='
    Send-ShellTileKey -App $app -Vk 0x0D -Name ('long OK ({0} ms, AppMenu)' -f ($LongPressMs + 300)) -HoldMs ($LongPressMs + 300)
    Start-Sleep -Milliseconds 1200
    [void](Save-Evidence -Stage 'n4-appmenu' -Window ([IntPtr]::Zero))
    $mark = Get-Mark -App $app
    Send-AppMenuKey -Vk 0x28 -Name 'Down'
    Send-AppMenuKey -Vk 0x0D -Name 'OK (Zamknij)'
    if (-not (Wait-State -App $app -Mark $mark -To 'notRunning' -Seconds 30)) { Problem 'N4: the tile did not reach notRunning' }
    $windowGone = Wait-For -Seconds 10 -Condition { -not $native::IsWindow($window) }
    $rootGone = Wait-For -Seconds 10 -Condition { $null -eq (Get-Process -Id $rootPid -ErrorAction SilentlyContinue) }
    $notepadGone = Wait-For -Seconds 10 -Condition { (Get-NotepadProcessCount) -eq 0 }
    $transitions = @(Get-Transitions -App $app -Mark $mark)
    $stopped = @(Get-Since -App $app -Mark $mark -Msg 'appStopped' | Where-Object { $_.data.appId -eq $NotepadAppId })
    $exited = @(Get-Since -App $app -Mark $mark -Msg 'processExited' | Where-Object { $_.data.appId -eq $NotepadAppId })
    $killTimeouts = @(Get-Since -App $app -Mark $mark -Msg 'processKillTimedOut')
    Note ('N4: appStateChanged [{0}], appStopped {1} graceful [{2}], processExited {3} cause [{4}], window gone {5}, root {6} gone {7}, Notepad gone {8}' -f ($transitions -join ', '), $stopped.Count, (@($stopped | ForEach-Object { $_.data.graceful }) -join ','), $exited.Count, (@($exited | ForEach-Object { $_.data.cause }) -join ','), $windowGone, $rootPid, $rootGone, $notepadGone)
    $stoppingAt = [Array]::IndexOf($transitions, @($transitions | Where-Object { $_ -like '*>stopping' } | Select-Object -First 1)[0])
    $notRunningAt = [Array]::IndexOf($transitions, @($transitions | Where-Object { $_ -like '*>notRunning' } | Select-Object -First 1)[0])
    if ($stoppingAt -lt 0 -or $notRunningAt -le $stoppingAt) { Problem ("N4: appStateChanged [{0}], expected stopping and then notRunning" -f ($transitions -join ', ')) }
    if ($stopped.Count -ne 1 -or $stopped[0].data.graceful -ne $true) { Problem "N4: expected one appStopped {graceful: true}, got $($stopped.Count)" }
    if ($exited.Count -ne 1 -or $exited[0].data.cause -ne 'stop') { Problem "N4: expected one processExited {cause: stop}, got $($exited.Count)" }
    if ($killTimeouts.Count -ne 0) { Problem "N4: processKillTimedOut x$($killTimeouts.Count)" }
    if (-not $windowGone) { Problem 'N4: the attached window still exists' }
    if (-not $rootGone) { Problem "N4: the root process $rootPid is still alive" }
    if (-not $notepadGone) { Problem 'N4: a Notepad process is left' }
    [void](Save-Evidence -Stage 'n4-closed' -Window ([IntPtr]::Zero) -Extra @{ transitions = $transitions; windowGone = $windowGone; rootGone = $rootGone; notepadGone = $notepadGone })

    # The whole Notepad run: counts and no unexpected warning.
    $entries = @(Get-RunEntries -ProcessId $app.Id)
    $attachedAll = @($entries | Where-Object { $_.msg -eq 'appWindowAttached' }).Count
    $exitedAll = @($entries | Where-Object { $_.msg -eq 'processExited' }).Count
    $launchAll = @($entries | Where-Object { $_.msg -eq 'appLaunch' }).Count
    Note ('log: appLaunch={0} appWindowAttached={1} processExited={2}' -f $launchAll, $attachedAll, $exitedAll)
    if ($attachedAll -ne 1) { Problem "appWindowAttached x$attachedAll over the run, expected 1" }
    if ($exitedAll -ne 1) { Problem "processExited x$exitedAll over the run, expected 1" }
    if ($launchAll -ne 1) { Problem "appLaunch x$launchAll over the run, expected 1" }
    foreach ($entry in @($entries | Where-Object { $_.level -in @('warn', 'error') -and $allowed -notcontains $_.msg })) {
        Problem ("unexpected log {0}: {1} {2}" -f $entry.level, $entry.msg, ($entry.data | ConvertTo-Json -Compress -Depth 4))
    }
    Add-Jsonl -Record ([ordered]@{ utc = [DateTimeOffset]::UtcNow.ToString('o'); stage = 'summary-n'; appLaunch = $launchAll; appWindowAttached = $attachedAll; processExited = $exitedAll; problems = @($problems) })
    Stop-Run -Run $app
    $app = $null
    Complete-StepPart -Id 'N4'

    # ===== Restart phase: R1-R3 on the stand-in (F1) =====
    Start-StepPart -Id 'R1'
    $script:AppId = $StandinAppId
    Write-CheckConfig -DataRoot $dataRoot -Apps @($standinTile)

    # R1: MediaStation M2 starts the stand-in and exits; the stand-in stays alive.
    Note '=== R1. start the stand-in, then restart MediaStation (M2 exits) ==='
    $m2 = Start-Run
    $mark = Get-Mark -App $m2
    Send-ShellTileKey -App $m2 -Vk 0x0D -Name 'OK (start the stand-in)'
    if (-not (Wait-For -Seconds 30 -Condition { @(Get-Since -App $m2 -Mark $mark -Msg 'appWindowAttached').Count -ge 1 })) { throw 'R1: no appWindowAttached within 30s (the stand-in window never appeared).' }
    if (-not (Wait-State -App $m2 -Mark $mark -To 'foreground' -Seconds 15)) { Problem 'R1: the tile did not reach foreground' }
    $r1Attached = @(Get-Since -App $m2 -Mark $mark -Msg 'appWindowAttached')
    $r1Launch = @(Get-Since -App $m2 -Mark $mark -Msg 'appLaunch')
    $standinPid = [int]$r1Attached[0].data.rootPid
    $standinHwnd = [int64]$r1Attached[0].data.hwnd
    $standinWindow = [IntPtr]$standinHwnd
    Note ('R1: stand-in pid {0}, window 0x{1:X}, adopted {2}, appLaunch x{3}' -f $standinPid, $standinHwnd, $r1Attached[0].data.adopted, $r1Launch.Count)
    if ($r1Attached.Count -ne 1) { Problem "R1: appWindowAttached x$($r1Attached.Count), expected 1" }
    if ($r1Launch.Count -ne 1) { Problem "R1: appLaunch x$($r1Launch.Count), expected 1" }
    elseif ([int]$r1Launch[0].data.pid -ne $standinPid) { Problem "R1: rootPid $standinPid differs from the appLaunch pid $($r1Launch[0].data.pid)" }
    if ($r1Attached[0].data.adopted -ne $false) { Problem "R1: appWindowAttached adopted is '$($r1Attached[0].data.adopted)', expected false" }
    [void](Save-Evidence -Stage 'r1-started' -Window $standinWindow -Extra @{ standinPid = $standinPid; hwnd = $standinHwnd })
    Stop-Run -Run $m2
    $standinAlive = $null -ne (Get-Process -Id $standinPid -ErrorAction SilentlyContinue)
    $standinsAfterExit = @(Get-StandinPids)
    Note ('R1: MediaStation M2 exited {0}, stand-in alive {1}, stand-in processes [{2}]' -f $m2.HasExited, $standinAlive, ($standinsAfterExit -join ', '))
    if (-not $m2.HasExited) { Problem 'R1: MediaStation M2 did not exit' }
    if (-not $standinAlive) { Problem "R1: the stand-in $standinPid did not survive the exit of MediaStation" }
    if ($standinsAfterExit.Count -ne 1 -or $standinsAfterExit[0] -ne $standinPid) { Problem ("R1: stand-in processes [{0}], expected only {1}" -f ($standinsAfterExit -join ', '), $standinPid) }
    if (-not $standinAlive) { throw 'R1: no live stand-in, R2 and R3 cannot run.' }
    Complete-StepPart -Id 'R1'

    # R2: the window is hidden while M3 starts, so the startup probe finds nothing; the OK after it takes the start branch and adopts.
    Start-StepPart -Id 'R2'
    Note '=== R2. restart with the window hidden for the probe, then OK (start branch) ==='
    [void]$native::ShowWindow($standinWindow, 0)
    $hiddenOk = Wait-For -Seconds 5 -Condition { -not $native::IsWindowVisible($standinWindow) }
    if (-not $hiddenOk) { Problem 'R2: the stand-in window could not be hidden' }
    $m3 = Start-Run
    # The startup probe lists the image paths of the machine (a slow query); it must be done before the window comes back, or it takes the probe branch.
    Start-Sleep -Seconds 10
    $attachedWhileHidden = @(Get-Since -App $m3 -Mark 0 -Msg 'appWindowAttached').Count
    Note ('R2: appWindowAttached while the window was hidden: {0}' -f $attachedWhileHidden)
    if ($attachedWhileHidden -ne 0) { Problem "R2: appWindowAttached x$attachedWhileHidden while the stand-in window was hidden (the probe must find no window)" }
    [void]$native::ShowWindow($standinWindow, 8)
    if (-not (Wait-For -Seconds 5 -Condition { $native::IsWindowVisible($standinWindow) })) { Problem 'R2: the stand-in window could not be shown again' }
    Send-ShellTileKey -App $m3 -Vk 0x0D -Name 'OK (start branch)'
    if (-not (Wait-For -Seconds 30 -Condition { @(Get-RunEntries -ProcessId $m3.Id -Msg 'appWindowAttached').Count -ge 1 })) { Problem 'R2: no appWindowAttached within 30s of OK' }
    $r2Foreground = Wait-For -Seconds 15 -Condition { @(Get-RunEntries -ProcessId $m3.Id -Msg 'appStateChanged' | Where-Object { $_.data.appId -eq $StandinAppId -and $_.data.to -eq 'foreground' }).Count -ge 1 }
    $r2Front = Wait-For -Seconds 10 -Condition { (Get-Foreground).hwnd -eq $standinHwnd }
    Start-Sleep -Milliseconds 500
    $r2Entries = @(Get-RunEntries -ProcessId $m3.Id)
    $r2 = Get-AdoptRunProblems -Entries $r2Entries -TileId $StandinAppId -RootPid $standinPid -Hwnd $standinHwnd -ExpectedBranch 'start' -StandinPids @(Get-StandinPids)
    Note ('R2: branch {0}, window foreground {1}, appStateChanged [{2}]' -f $r2.Branch, $r2Front, ((Get-AdoptTransitions -Entries $r2Entries -TileId $StandinAppId) -join ', '))
    foreach ($problem in @($r2.Problems)) { Problem "R2: $problem" }
    if (-not $r2Foreground) { Problem 'R2: the tile did not reach foreground' }
    if (-not $r2Front) { Problem ("R2: the stand-in window is not the foreground window ({0})" -f ((Get-Foreground) | ConvertTo-Json -Compress)) }
    [void](Save-Evidence -Stage 'r2-adopted' -Window $standinWindow -Extra @{ branch = $r2.Branch; windowForeground = $r2Front; transitions = @(Get-AdoptTransitions -Entries $r2Entries -TileId $StandinAppId) })
    Stop-Run -Run $m3
    if (-not (Wait-For -Seconds 5 -Condition { $null -ne (Get-Process -Id $standinPid -ErrorAction SilentlyContinue) })) { throw 'R2: the stand-in did not survive the exit of MediaStation.' }
    Complete-StepPart -Id 'R2'

    # R3: a quick OK right after the startup of M4; whichever branch finds the stand-in, there is one adoption and no second instance.
    Start-StepPart -Id 'R3'
    Note '=== R3. restart with the window visible, quick OK ==='
    $m4 = Start-Run
    Send-ShellTileKey -App $m4 -Vk 0x0D -Name 'OK (quick, after the restart)' -NoLeadIn
    if (-not (Wait-For -Seconds 30 -Condition { @(Get-RunEntries -ProcessId $m4.Id -Msg 'appWindowAttached').Count -ge 1 })) { Problem 'R3: no appWindowAttached within 30s of OK' }
    $r3Foreground = Wait-For -Seconds 15 -Condition { @(Get-RunEntries -ProcessId $m4.Id -Msg 'appStateChanged' | Where-Object { $_.data.appId -eq $StandinAppId -and $_.data.to -eq 'foreground' }).Count -ge 1 }
    $r3Front = Wait-For -Seconds 10 -Condition { (Get-Foreground).hwnd -eq $standinHwnd }
    Start-Sleep -Milliseconds 500
    $r3Entries = @(Get-RunEntries -ProcessId $m4.Id)
    $r3 = Get-AdoptRunProblems -Entries $r3Entries -TileId $StandinAppId -RootPid $standinPid -Hwnd $standinHwnd -ExpectedBranch 'any' -StandinPids @(Get-StandinPids)
    Note ('R3: branch {0}, window foreground {1}, appStateChanged [{2}]' -f $r3.Branch, $r3Front, ((Get-AdoptTransitions -Entries $r3Entries -TileId $StandinAppId) -join ', '))
    foreach ($problem in @($r3.Problems)) { Problem "R3: $problem" }
    if (-not $r3Foreground) { Problem 'R3: the tile did not reach foreground' }
    if (-not $r3Front) { Problem ("R3: the stand-in window is not the foreground window ({0})" -f ((Get-Foreground) | ConvertTo-Json -Compress)) }
    [void](Save-Evidence -Stage 'r3-adopted' -Window $standinWindow -Extra @{ branch = $r3.Branch; windowForeground = $r3Front; transitions = @(Get-AdoptTransitions -Entries $r3Entries -TileId $StandinAppId) })

    Note '=== R3. Zamknij ==='
    Send-ShellTileKey -App $m4 -Vk 0x0D -Name ('long OK ({0} ms, AppMenu)' -f ($LongPressMs + 300)) -HoldMs ($LongPressMs + 300)
    Start-Sleep -Milliseconds 1200
    [void](Save-Evidence -Stage 'r3-appmenu' -Window ([IntPtr]::Zero))
    $mark = Get-Mark -App $m4
    Send-AppMenuKey -Vk 0x28 -Name 'Down'
    Send-AppMenuKey -Vk 0x0D -Name 'OK (Zamknij)'
    if (-not (Wait-For -Seconds 30 -Condition { @(Get-Since -App $m4 -Mark $mark -Msg 'appStateChanged' | Where-Object { $_.data.appId -eq $StandinAppId -and $_.data.to -eq 'notRunning' }).Count -ge 1 })) { Problem 'R3: the tile did not reach notRunning' }
    $r3WindowGone = Wait-For -Seconds 10 -Condition { -not $native::IsWindow($standinWindow) }
    $r3RootGone = Wait-For -Seconds 10 -Condition { $null -eq (Get-Process -Id $standinPid -ErrorAction SilentlyContinue) }
    $r3StopEntries = @(Get-Since -App $m4 -Mark $mark)
    foreach ($problem in @(Get-AdoptStopProblems -Entries $r3StopEntries -TileId $StandinAppId)) { Problem "R3 Zamknij: $problem" }
    $standinsLeft = @(Get-StandinPids)
    Note ('R3: window gone {0}, stand-in {1} gone {2}, stand-in processes [{3}]' -f $r3WindowGone, $standinPid, $r3RootGone, ($standinsLeft -join ', '))
    if (-not $r3WindowGone) { Problem 'R3: the stand-in window still exists after Zamknij' }
    if (-not $r3RootGone) { Problem "R3: the stand-in $standinPid is still alive after Zamknij" }
    if ($standinsLeft.Count -ne 0) { Problem ("R3: stand-in processes left after Zamknij: [{0}]" -f ($standinsLeft -join ', ')) }
    [void](Save-Evidence -Stage 'r3-closed' -Window ([IntPtr]::Zero) -Extra @{ windowGone = $r3WindowGone; rootGone = $r3RootGone })
    Add-Jsonl -Record ([ordered]@{ utc = [DateTimeOffset]::UtcNow.ToString('o'); stage = 'summary-r'; r2Branch = $r2.Branch; r3Branch = $r3.Branch; standinPid = $standinPid; problems = @($problems) })
    Complete-StepPart -Id 'R3'
}
catch {
    $problems.Add('run aborted: ' + $_.Exception.Message)
}
finally {
    Invoke-RunCleanup -Actions @(
        {
            foreach ($run in @($instances.ToArray())) { Stop-Run -Run $run }
        },
        {
            # Notepad is the product's to close; a window that the run left behind is closed by its own window message, never by taskkill.
            # The window is found by the title that names the file, or by the process that owns the window the host attached (a Notepad title may lack the file name).
            foreach ($left in @(Get-Process -Name 'Notepad' -ErrorAction SilentlyContinue | Where-Object { $_.MainWindowHandle -ne 0 -and ($_.MainWindowTitle.IndexOf($stem, [StringComparison]::OrdinalIgnoreCase) -ge 0 -or ($script:notepadOwnerPid -gt 0 -and $_.Id -eq $script:notepadOwnerPid)) })) {
                [void]$left.CloseMainWindow()
            }
        },
        {
            # Only what runs from under the check's folder (the app copies, the stand-in), never anything else.
            if (-not (Stop-ProcessesUnder -Folder $tmp)) { $problems.Add("cleanup: processes under $tmp are still alive") }
        },
        {
            # The log of the check's own data root is the run's log, kept in the evidence.
            try {
                $runLog = @(Get-ChildItem -LiteralPath $checkLogsDir -Filter 'mediastation-*.jsonl' -ErrorAction SilentlyContinue | Sort-Object Name | ForEach-Object { [System.IO.File]::ReadAllLines($_.FullName, $utf8) })
                [void](New-Item -ItemType Directory -Path $evidenceDir -Force)
                [System.IO.File]::WriteAllText((Join-Path $evidenceDir 'mediastation.jsonl'), $(if ($runLog.Count -gt 0) { ($runLog -join "`n") + "`n" } else { '' }), $utf8)
            }
            catch { $problems.Add('cleanup: the run log was not kept: ' + $_.Exception.Message) }
        },
        {
            # The user's own data stayed untouched: its config is byte for byte the same and its log has no start of a process of the check.
            try {
                if ((Get-FolderHash -Folder $userConfigDir) -cne $userConfigHashBefore) { $problems.Add("the user's config folder changed during the run") }
                foreach ($problem in (Get-UserLogStartProblems -LogsDir $userLogsDir -Since $notBefore -Pids @(Get-StartPids -LogsDir $checkLogsDir))) { $problems.Add($problem) }
            }
            catch { $problems.Add('cleanup: the isolation check failed: ' + $_.Exception.Message) }
        },
        {
            if (@(Get-ProcessesUnder -Folder $tmp).Count -ne 0) { $problems.Add("a process under $tmp is still alive after the run") }
        },
        {
            Remove-Item -LiteralPath $tempFile -Force -ErrorAction SilentlyContinue
        },
        {
            try { Remove-Item -LiteralPath $tmp -Recurse -Force -ErrorAction Stop } catch { Note ("could not remove $tmp (" + $_.Exception.Message + ')') }
        }
    )
}

# The STEP lines (AD-22), from the facts of the whole run: a problem of the cleanup above counts for the last step that began.
Write-RunSteps -Marks $stepMarks -Done @($stepsDone) -Final $problems.Count -Ledger $stepLedger

Write-Host ''
Write-Host ('Evidence: ' + $evidenceDir)
if ($problems.Count -gt 0) {
    Write-Host ('FAIL ({0} problems)' -f $problems.Count) -ForegroundColor Red
    $problems | ForEach-Object { Write-Host ('  - ' + $_) }
    exit 1
}

Write-Host 'PASS: OK on a native tile started its exe through NativeAppHost (one appWindowAttached with the root pid, adopted false, foreground), Back ran the home policy (backPolicyApplied, shell on top, window minimized), OK brought the same window back, Home sent it to the background, and Zamknij closed the window gracefully with one processExited; after a restart of MediaStation the live stand-in was adopted (adopted true, one window, no second instance) on the start branch and on a quick OK, and Zamknij closed it with one processExited.' -ForegroundColor Green
exit 0
