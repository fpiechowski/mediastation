<#
.SYNOPSIS
    Story 7.16 check (AD-15, DW-60, DW-61): the Orchestrator sees the real foreground window from the start of the app, after a
    silent first raise and after Alt+Tab, live on this machine.

.DESCRIPTION
    Windows PowerShell, no elevation, no change in `config`, no tile and no CDP port. The harness has to stay off: a run that
    logs `devHarnessEnabled` fails. While `foreground.lock` of the pause measurement names a live process the script waits,
    because the check needs the foreground; a MediaStation that is still running after that gives code 2.

    A witness (`SetWinEventHook` on its own thread with a message pump) counts `EVENT_SYSTEM_FOREGROUND` independently of the
    app. A step without an event for the window that came on top, whose entry came from the probe (`foregroundProbeDetected`),
    is a silent step. The probe corrects a dead hook within 500 ms, so the last entry alone cannot show one: a run in which
    every step with a witness event also needed the probe is a failure. A silent first raise needs a window
    shown while its thread is in the background, so the window on top belongs to another process: a child PowerShell with a
    `Form`. With it on top this script has no foreground right to pass on, so the app's shell and the second helper (a `Form`
    on a thread of this script, with a pump) start in the background.

      1. Starts: `-Starts` runs of the app started through `Win32_Process.Create`, with the foreign window on top, so the
         shell stays behind it. Each has a `foregroundChanged` entry within 5 s. After 1.5 s the entries pass
         `Test-ForegroundStep` against `GetForegroundWindow`, with its owner: a run in which the shell still won the foreground
         is evaluated against the shell, not failed. `CloseMainWindow` ends each run with code 0.
      2. Raises: one instance, `-Raises` raises with `SetForegroundWindow` after an Alt tap: the shell, the new second window,
         the foreign window, and again in that order. After 1.5 s the last entry of the step names `GetForegroundWindow`,
         and the shell has `owner: shell`.
      3. Alt+Tab: `-AltTabs` real switches through the system switcher (`keybd_event`). Same evaluation, and the app has to
         log the target, not the switcher. Each one has to land on the other of the two windows on top.

    A step that does not reach its target is code 2, not a failure of the code. The evaluations are the pure functions
    `Test-ForegroundStep` and `Test-HookReported`; `-SelfTest` runs them on tables without windows. Each case prints one `CASE PASS|FAIL <case>`
    line (Write-CaseResult). The cases `steps: <case>` run Write-RunSteps on artificial facts and check its `STEP` lines (AD-22). A last pair of
    cases runs this script as a child with a missing MediaStation.exe: exit 2 and the `VERDICT could not run` line, and the `steps:` case, the
    three `STEP FAIL` lines before that line. The child starts no app.

    Warnings and errors of the run other than `appIconMissing` are failures. Evidence (`measurements.jsonl`, a screenshot) goes
    to `logs\foreground-report-evidence-<ts>`. Exit code: 0 = PASS, 1 = FAIL, 2 = could not run, or no raise of the shell was
    silent, so the first silent raise of the shell has no evidence in this run.

    Steps (AD-22): `$Steps` is `1`, `2` and `3`, the numbered steps above. The run prints one `STEP <id> PASS|FAIL|COULD-NOT-RUN` line for each
    step (Write-RunSteps, from the facts of the run), after the cleanup, before the `summary` record and the `Evidence:` line. A step has FAIL when a
    problem came up while it was at work (a problem of the cleanup counts for the last step that began), PASS when it ran to its end with no
    problem, and FAIL when it stopped with no problem. A step that did not begin is COULD-NOT-RUN with the reason `lock` while foreground.lock is held,
    `busy` while MediaStation runs or `no-build` when MediaStation.exe is missing, and FAIL when no reason fits. With the verdict `undecided` (no raise of the shell was silent) step `2` is
    FAIL, not PASS, because the run did not look for the first silent raise (no reason of the list fits; ticket 6.23). A run that could not run before the steps
    prints a STEP line for each step, before the `VERDICT could not run` line. tools/coverage-map.json has an item for each step.

.PARAMETER Manual
    A person runs this live check by hand (AD-21). Without -Manual a live run (no -SelfTest) outside tools/live-run.ps1 (no MS_FOREGROUND_LOCK_OWNER) stops before its
    first action: each step prints STEP <id> COULD-NOT-RUN not-under-runner and the check exits 2. An agent does not pass -Manual.

.EXAMPLE
    powershell -NoProfile -ExecutionPolicy Bypass -File tools/check-foreground-report.ps1
#>
param(
    [string]$MediaStation = '',
    [string]$LogsDir = (Join-Path $env:LOCALAPPDATA 'MediaStation\logs'),
    [ValidateRange(1, 50)][int]$Starts = 5,
    [ValidateRange(1, 50)][int]$Raises = 5,
    [ValidateRange(1, 50)][int]$AltTabs = 4,
    [ValidateRange(1, 1440)][int]$LockWaitMinutes = 240,
    [string]$EvidenceDir = '',
    [switch]$SelfTest,
    [switch]$Manual
)

$ErrorActionPreference = 'Stop'
Import-Module (Join-Path $PSScriptRoot 'MediaStation.Checks.psm1') -Force -DisableNameChecking

# The steps of the live run, in order (AD-22): the run prints one STEP line for each, and tools/coverage-map.json has an item for each.
$Steps = @('1', '2', '3')
if (-not (Test-UnderRunner -Steps $Steps -SelfTest:$SelfTest -Manual:$Manual)) { exit 2 }
# The STEP lines printed. The other facts of the run that Write-RunSteps reads (the count of problems when each step began, the steps that ran to their end) are in the step record below.
$stepLedger = New-Object 'System.Collections.Generic.HashSet[string]' ([System.StringComparer]::Ordinal)

function Test-ForegroundStep {
    # One step: the foreground at its end, its foregroundChanged entries in log order (hwnd, owner), the witness events and
    # the probe entries for that window. Once the app has named the target no other window may follow: with the probe a late
    # event of the switcher would still end on the target, 500 ms late.
    param([long]$Foreground, [object[]]$Entries = @(), [int]$WitnessCount = 0, [int]$ProbeCount = 0, [string]$ExpectedOwner = '')
    $reason = ''
    $hwnds = @($Entries | ForEach-Object { [long]$_.hwnd })
    if ($hwnds.Count -eq 0) {
        $reason = "no foregroundChanged entry, foreground $Foreground"
    }
    elseif ($hwnds[-1] -ne $Foreground) {
        $reason = "last entry names $($hwnds[-1]), foreground $Foreground"
    }
    else {
        $seen = $false
        foreach ($hwnd in $hwnds) {
            if ($hwnd -eq $Foreground) { $seen = $true }
            elseif ($seen) { $reason = "entry for $hwnd after the entry for the foreground $Foreground"; break }
        }
        if ($reason.Length -eq 0 -and $ExpectedOwner.Length -gt 0 -and [string]$Entries[-1].owner -ne $ExpectedOwner) {
            $reason = "owner $($Entries[-1].owner), expected $ExpectedOwner"
        }
    }
    $pass = $reason.Length -eq 0
    return [pscustomobject]@{ Pass = $pass; Silent = ($pass -and $WitnessCount -eq 0 -and $ProbeCount -gt 0); Reason = $reason }
}

function Test-HookReported {
    # Steps with a witness event, and how many of them also needed the probe. All of them means the hook reports nothing;
    # a single one is a tick that beat the event.
    param([int]$EventSteps, [int]$FromProbe)
    return ($EventSteps -eq 0 -or $FromProbe -lt $EventSteps)
}

function Write-RunSteps {
    # AD-22: one STEP line for each step of $Steps, from the facts of the run; it prints nothing else and starts nothing, so -SelfTest runs it on artificial facts.
    # -Marks: step -> the count of problems when the step began, in the order of $Steps. -Done: the steps whose block ran to its end. -Final: the count of problems
    # at the end of the run. The window of a step is the problems from its mark to the mark of the next step that began; the last step that began has the window up to -Final.
    # No mark: the result that goes with -Reason (Get-StepReasonResult: COULD-NOT-RUN lock, busy or no-build), and FAIL when there is no -Reason. A problem in the window: FAIL. A step in -Done with no problem in the window: PASS.
    # A step that began, is not in -Done and has no problem: FAIL (the run stopped in it). -NoSilentShellRaise (the verdict `undecided`, the run did not look for the first silent raise):
    # step 2 is FAIL when it would be PASS: the reason not-selected comes from the parameters of the call, and this switch is no parameter (AD-22, ticket 6.23).
    param(
        [System.Collections.Specialized.OrderedDictionary]$Marks,
        [string[]]$Done = @(),
        [int]$Final = 0,
        [string]$Reason = '',
        [System.Collections.Generic.HashSet[string]]$Ledger = $null,
        [switch]$NoSilentShellRaise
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
    if ($NoSilentShellRaise -and $result['2'] -ceq 'PASS') { $result['2'] = 'FAIL' }
    Write-StepResult -Id '1' -Result $result['1'] -Reason $why['1'] -Ledger $Ledger
    Write-StepResult -Id '2' -Result $result['2'] -Reason $why['2'] -Ledger $Ledger
    Write-StepResult -Id '3' -Result $result['3'] -Reason $why['3'] -Ledger $Ledger
}

if ($SelfTest) {
    $target = 100; $switcher = 200
    $cases = @(
        @{ Name = 'matching'; Foreground = $target; Entries = @(@{ hwnd = $target; owner = 'foreign' }); Witness = 1; Owner = 'foreign'; Pass = $true; Silent = $false },
        @{ Name = 'repeated'; Foreground = $target; Entries = @(@{ hwnd = $target; owner = 'foreign' }, @{ hwnd = $target; owner = 'foreign' }); Witness = 2; Owner = ''; Pass = $true; Silent = $false },
        @{ Name = 'switcher then target'; Foreground = $target; Entries = @(@{ hwnd = $switcher; owner = 'foreign' }, @{ hwnd = $target; owner = 'foreign' }); Witness = 1; Owner = ''; Pass = $true; Silent = $false },
        @{ Name = 'late switcher'; Foreground = $target; Entries = @(@{ hwnd = $target; owner = 'foreign' }, @{ hwnd = $switcher; owner = 'foreign' }); Witness = 1; Owner = ''; Pass = $false; Silent = $false },
        @{ Name = 'late switcher corrected by the probe'; Foreground = $target; Entries = @(@{ hwnd = $target; owner = 'foreign' }, @{ hwnd = $switcher; owner = 'foreign' }, @{ hwnd = $target; owner = 'foreign' }); Witness = 1; Owner = ''; Pass = $false; Silent = $false },
        @{ Name = 'no entry'; Foreground = $target; Entries = @(); Witness = 1; Owner = ''; Pass = $false; Silent = $false },
        @{ Name = 'silent with an entry'; Foreground = $target; Entries = @(@{ hwnd = $target; owner = 'shell' }); Witness = 0; Probe = 1; Owner = 'shell'; Pass = $true; Silent = $true },
        @{ Name = 'witness missed the event the hook reported'; Foreground = $target; Entries = @(@{ hwnd = $target; owner = 'shell' }); Witness = 0; Probe = 0; Owner = 'shell'; Pass = $true; Silent = $false },
        @{ Name = 'silent without an entry'; Foreground = $target; Entries = @(); Witness = 0; Owner = ''; Pass = $false; Silent = $false },
        @{ Name = 'wrong owner'; Foreground = $target; Entries = @(@{ hwnd = $target; owner = 'foreign' }); Witness = 1; Owner = 'shell'; Pass = $false; Silent = $false }
    )
    # Every case prints one CASE line (Write-CaseResult); one ledger for the run, so a case name cannot be printed twice.
    $caseLedger = New-Object 'System.Collections.Generic.HashSet[string]' ([System.StringComparer]::Ordinal)
    $failed = 0
    $total = 0
    foreach ($case in $cases) {
        $total++
        $result = Test-ForegroundStep -Foreground $case.Foreground -Entries $case.Entries -WitnessCount $case.Witness -ProbeCount $case.Probe -ExpectedOwner $case.Owner
        $ok = $result.Pass -eq $case.Pass -and $result.Silent -eq $case.Silent
        if ($ok) { Write-CaseResult -Name $case.Name -Result PASS -Ledger $caseLedger }
        else { $failed++; Write-CaseResult -Name $case.Name -Result FAIL -Detail ('pass {0}, silent {1} {2}' -f $result.Pass, $result.Silent, $result.Reason) -Ledger $caseLedger }
    }
    $hookCases = @(
        @{ Name = 'hook reports every event'; EventSteps = 7; FromProbe = 0; Pass = $true },
        @{ Name = 'a tick beat one event'; EventSteps = 7; FromProbe = 1; Pass = $true },
        @{ Name = 'dead hook, the probe reports everything'; EventSteps = 7; FromProbe = 7; Pass = $false },
        @{ Name = 'no step with an event'; EventSteps = 0; FromProbe = 0; Pass = $true }
    )
    foreach ($case in $hookCases) {
        $total++
        $pass = Test-HookReported -EventSteps $case.EventSteps -FromProbe $case.FromProbe
        $ok = $pass -eq $case.Pass
        if ($ok) { Write-CaseResult -Name $case.Name -Result PASS -Ledger $caseLedger }
        else { $failed++; Write-CaseResult -Name $case.Name -Result FAIL -Detail "pass $pass" -Ledger $caseLedger }
    }

    # AD-22: Write-RunSteps on artificial facts (no window, no app): each case checks the exact STEP lines, in the order of $Steps, and Get-StepLineProblems.
    $stepsCase = {
        param([string]$Name, [string[]]$Expected, [System.Collections.Specialized.OrderedDictionary]$Marks, [string[]]$Done, [int]$Final, [string]$Reason = '', [bool]$NoSilent = $false)
        $expectedLines = @(for ($i = 0; $i -lt $Steps.Count; $i++) { 'STEP {0} {1}' -f $Steps[$i], $Expected[$i] })
        $printed = @(& { Write-RunSteps -Marks $Marks -Done $Done -Final $Final -Reason $Reason -Ledger (New-Object 'System.Collections.Generic.HashSet[string]') -NoSilentShellRaise:$NoSilent } 6>&1 | ForEach-Object { [string]$_ })
        $found = @(Get-StepLineProblems -Lines $printed -Steps $Steps)
        $script:total++
        if (($printed -join "`n") -ceq ($expectedLines -join "`n") -and $found.Count -eq 0) { Write-CaseResult -Name "steps: $Name" -Result PASS -Ledger $caseLedger }
        else {
            $script:failed++
            Write-CaseResult -Name "steps: $Name" -Result FAIL -Detail "STEP lines [$($printed -join ' | ')], expected [$($expectedLines -join ' | ')], problems [$($found -join '; ')]" -Ledger $caseLedger
        }
    }
    & $stepsCase 'a full run' @('PASS', 'PASS', 'PASS') ([ordered]@{ '1' = 0; '2' = 0; '3' = 0 }) @('1', '2', '3') 0
    & $stepsCase 'no silent raise of the shell' @('PASS', 'FAIL', 'PASS') ([ordered]@{ '1' = 0; '2' = 0; '3' = 0 }) @('1', '2', '3') 0 '' $true
    & $stepsCase 'a problem in step 1' @('FAIL', 'PASS', 'PASS') ([ordered]@{ '1' = 0; '2' = 1; '3' = 1 }) @('1', '2', '3') 1
    & $stepsCase 'a problem in step 2 and no silent raise' @('PASS', 'FAIL', 'PASS') ([ordered]@{ '1' = 0; '2' = 0; '3' = 1 }) @('1', '2', '3') 1 '' $true
    & $stepsCase 'run stopped in step 2' @('PASS', 'FAIL', 'FAIL') ([ordered]@{ '1' = 0; '2' = 0 }) @('1') 0
    & $stepsCase 'no step began and no reason fits' @('FAIL', 'FAIL', 'FAIL') ([ordered]@{}) @() 0
    & $stepsCase 'busy' @('COULD-NOT-RUN busy', 'COULD-NOT-RUN busy', 'COULD-NOT-RUN busy') ([ordered]@{}) @() 0 'busy'
    & $stepsCase 'run aborted in step 3' @('PASS', 'PASS', 'FAIL') ([ordered]@{ '1' = 0; '2' = 0; '3' = 0 }) @('1', '2') 1
    & $stepsCase 'a cleanup problem' @('PASS', 'PASS', 'FAIL') ([ordered]@{ '1' = 0; '2' = 0; '3' = 0 }) @('1', '2', '3') 1
    & $stepsCase 'lock' @('COULD-NOT-RUN lock', 'COULD-NOT-RUN lock', 'COULD-NOT-RUN lock') ([ordered]@{}) @() 0 'lock'
    & $stepsCase 'no build' @('COULD-NOT-RUN no-build', 'COULD-NOT-RUN no-build', 'COULD-NOT-RUN no-build') ([ordered]@{}) @() 0 'no-build'

    # AD-22: this script runs as a child of this edition with a MediaStation.exe that does not exist. The child stops in the preflight (exit 2), before the lock wait,
    # the app and any window; LOCALAPPDATA, -LogsDir and -EvidenceDir are in a temp folder. One run gives two cases: the exit code and the VERDICT line, and `steps:`,
    # one STEP COULD-NOT-RUN no-build line for each step, in order, before the VERDICT line.
    $ErrorActionPreference = 'Continue'
    $edition = (Get-Process -Id $PID).Path
    $temp = Join-Path ([System.IO.Path]::GetTempPath()) ('check-foreground-report-selftest-' + [Guid]::NewGuid().ToString('N'))
    $savedLocalAppData = $env:LOCALAPPDATA
    try {
        [void](New-Item -ItemType Directory -Path $temp -Force)
        $env:LOCALAPPDATA = $temp
        $name = 'no MediaStation.exe'
        $out = @(& $edition -NoProfile -ExecutionPolicy Bypass -File $PSCommandPath -Manual -MediaStation (Join-Path $temp 'missing.exe') -LogsDir (Join-Path $temp 'logs') -EvidenceDir (Join-Path $temp 'evidence') 2>&1 | ForEach-Object { [string]$_ })
        $code = $LASTEXITCODE
        $verdicts = @($out | Where-Object { $_ -like 'VERDICT could not run: MediaStation.exe not found*' })
        $total++
        if ($code -eq 2 -and $verdicts.Count -eq 1) { Write-CaseResult -Name $name -Result PASS -Ledger $caseLedger }
        else { $failed++; Write-CaseResult -Name $name -Result FAIL -Detail "exit $code, output [$($out -join ' | ')]" -Ledger $caseLedger }
        $stepLines = @($out | Where-Object { $_.StartsWith('STEP ', [StringComparison]::Ordinal) })
        $expected = @($Steps | ForEach-Object { "STEP $_ COULD-NOT-RUN no-build" })
        $stepProblems = @(Get-StepLineProblems -Lines $out -Steps $Steps)
        $seenVerdict = $false
        $late = $false
        foreach ($line in $out) {
            if ($line.StartsWith('VERDICT ', [StringComparison]::Ordinal)) { $seenVerdict = $true }
            elseif ($seenVerdict -and $line.StartsWith('STEP ', [StringComparison]::Ordinal)) { $late = $true }
        }
        $total++
        if (($stepLines -join "`n") -ceq ($expected -join "`n") -and $stepProblems.Count -eq 0 -and $seenVerdict -and -not $late) { Write-CaseResult -Name "steps: $name" -Result PASS -Ledger $caseLedger }
        else {
            $failed++
            Write-CaseResult -Name "steps: $name" -Result FAIL -Detail "STEP lines [$($stepLines -join ' | ')], expected [$($expected -join ' | ')], line problems [$($stepProblems -join '; ')], VERDICT seen $seenVerdict, a STEP line after it $late" -Ledger $caseLedger
        }
    }
    finally {
        $env:LOCALAPPDATA = $savedLocalAppData
        Remove-Item -LiteralPath $temp -Recurse -Force -ErrorAction SilentlyContinue
    }
    if ($failed -gt 0) { Write-Host "VERDICT FAIL: $failed self-test cases" -ForegroundColor Red; exit 1 }
    Write-Host ('VERDICT PASS: {0} self-test cases' -f $total) -ForegroundColor Green
    exit 0
}

$repoRoot = Split-Path -Parent $PSScriptRoot
if ([string]::IsNullOrWhiteSpace($MediaStation)) {
    $MediaStation = Join-Path $repoRoot 'src\MediaStation.App\bin\Release\net10.0-windows\win-x64\publish\MediaStation.exe'
    if (-not (Test-Path -LiteralPath $MediaStation)) {
        $MediaStation = Join-Path $repoRoot 'src\MediaStation.App\bin\Release\net10.0-windows\MediaStation.exe'
    }
}

if (-not ('ForegroundReport.Native' -as [type])) {
    # PowerShell 7 (Core) needs these references for ManualResetEvent and Thread; Windows PowerShell has it in mscorlib (the self-test child of pwsh compiles this too).
    $nativeReferences = @('System.Windows.Forms', 'System.Drawing')
    if ($PSVersionTable.PSEdition -eq 'Core') { $nativeReferences += 'System.Threading', 'System.Threading.Thread', 'System.Runtime.InteropServices', 'System.Collections', 'System.ComponentModel.Primitives', 'System.Drawing.Primitives' }
    Add-Type -ReferencedAssemblies $nativeReferences -TypeDefinition @'
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;
using System.Windows.Forms;

namespace ForegroundReport
{
    public static class Native
    {
        [DllImport("user32.dll")] public static extern void keybd_event(byte vk, byte scan, uint flags, UIntPtr extra);
        [DllImport("user32.dll")] public static extern bool IsIconic(IntPtr hWnd);
        [DllImport("user32.dll")] public static extern bool ShowWindow(IntPtr hWnd, int nCmdShow);
        [DllImport("user32.dll")] public static extern bool SetForegroundWindow(IntPtr hWnd);
        [DllImport("user32.dll")] public static extern IntPtr GetForegroundWindow();
        [DllImport("user32.dll")] public static extern uint GetWindowThreadProcessId(IntPtr hWnd, out uint pid);
        [DllImport("user32.dll")] public static extern int GetSystemMetrics(int index);
        [DllImport("user32.dll")] public static extern bool SetProcessDPIAware();
        [DllImport("user32.dll", CharSet = CharSet.Unicode)] private static extern int GetClassName(IntPtr hWnd, StringBuilder name, int size);

        public static string ClassOf(long hwnd)
        {
            var name = new StringBuilder(256);
            return GetClassName(new IntPtr(hwnd), name, name.Capacity) > 0 ? name.ToString() : "";
        }
    }

    /// <summary>EVENT_SYSTEM_FOREGROUND in this process, independent of the app. The callback goes through the pump of its thread.</summary>
    public sealed class Witness : IDisposable
    {
        private const uint EventSystemForeground = 3;
        private const uint WinEventOutOfContext = 0;
        private const uint WmQuit = 0x0012;

        private delegate void WinEventProc(IntPtr hook, uint eventType, IntPtr hwnd, int idObject, int idChild, uint thread, uint time);

        [StructLayout(LayoutKind.Sequential)]
        private struct Msg
        {
            public IntPtr Hwnd;
            public uint Message;
            public UIntPtr WParam;
            public IntPtr LParam;
            public uint Time;
            public int X;
            public int Y;
        }

        [DllImport("user32.dll")] private static extern IntPtr SetWinEventHook(uint min, uint max, IntPtr module, WinEventProc proc, uint pid, uint thread, uint flags);
        [DllImport("user32.dll")] private static extern bool UnhookWinEvent(IntPtr hook);
        [DllImport("user32.dll")] private static extern int GetMessage(out Msg message, IntPtr hwnd, uint min, uint max);
        [DllImport("user32.dll")] private static extern bool PostThreadMessage(uint thread, uint message, UIntPtr wParam, IntPtr lParam);
        [DllImport("user32.dll")] private static extern bool PeekMessage(out Msg message, IntPtr hwnd, uint min, uint max, uint remove);
        [DllImport("kernel32.dll")] private static extern uint GetCurrentThreadId();

        private readonly List<long> _events = new List<long>();
        private readonly ManualResetEvent _ready = new ManualResetEvent(false);
        private readonly WinEventProc _proc;
        private readonly Thread _thread;
        private uint _threadId;
        private bool _hooked;

        public Witness()
        {
            _proc = OnEvent;
            _thread = new Thread(Run);
            _thread.IsBackground = true;
            _thread.Start();
            if (!_ready.WaitOne(10000) || !_hooked) { throw new InvalidOperationException("The witness hook did not start."); }
        }

        public int Count { get { lock (_events) { return _events.Count; } } }

        public long[] Since(int mark)
        {
            lock (_events) { return _events.GetRange(mark, _events.Count - mark).ToArray(); }
        }

        public void Dispose()
        {
            PostThreadMessage(_threadId, WmQuit, UIntPtr.Zero, IntPtr.Zero);
            _thread.Join(5000);
        }

        private void OnEvent(IntPtr hook, uint eventType, IntPtr hwnd, int idObject, int idChild, uint thread, uint time)
        {
            lock (_events) { _events.Add(hwnd.ToInt64()); }
        }

        private void Run()
        {
            Msg message;
            _threadId = GetCurrentThreadId();
            PeekMessage(out message, IntPtr.Zero, 0, 0, 0);
            var hook = SetWinEventHook(EventSystemForeground, EventSystemForeground, IntPtr.Zero, _proc, 0, 0, WinEventOutOfContext);
            _hooked = hook != IntPtr.Zero;
            _ready.Set();
            while (GetMessage(out message, IntPtr.Zero, 0, 0) > 0) { }
            if (_hooked) { UnhookWinEvent(hook); }
        }
    }

    /// <summary>A plain window on its own thread with a pump. Shown while another process has the foreground, it stays behind it.</summary>
    public sealed class HelperWindow : IDisposable
    {
        private readonly ManualResetEvent _ready = new ManualResetEvent(false);
        private readonly Thread _thread;
        private readonly string _title;
        private readonly int _left;
        private Form _form;

        public HelperWindow(string title, int left)
        {
            _title = title;
            _left = left;
            _thread = new Thread(Run);
            _thread.IsBackground = true;
            _thread.SetApartmentState(ApartmentState.STA);
            _thread.Start();
            if (!_ready.WaitOne(10000)) { throw new InvalidOperationException("The helper window did not appear."); }
        }

        public long Handle { get; private set; }

        public void Dispose()
        {
            try { _form.BeginInvoke(new MethodInvoker(_form.Close)); } catch (InvalidOperationException) { }
            _thread.Join(5000);
        }

        private void Run()
        {
            _form = new Form();
            _form.Text = _title;
            _form.StartPosition = FormStartPosition.Manual;
            _form.Location = new Point(_left, 40);
            _form.Size = new Size(320, 200);
            _form.Shown += delegate { Handle = _form.Handle.ToInt64(); _ready.Set(); };
            Application.Run(_form);
        }
    }
}
'@
}

$native = [ForegroundReport.Native]
# Physical pixels: without DPI awareness a scaled TV output gives logical metrics and the screenshot shows only a corner.
[void]$native::SetProcessDPIAware()
$SW_RESTORE = 9
$VK_MENU = 0x12
$VK_TAB = 0x09
$KEYEVENTF_KEYUP = 2
$problems = New-Object System.Collections.Generic.List[string]
$stepRecord = New-StepRecord -Problems $problems
$stepMarks = $stepRecord.Marks
$stepsDone = $stepRecord.Done
$allowed = @('appIconMissing')
$couldNotRun = ''
$evidenceDir = if ([string]::IsNullOrWhiteSpace($EvidenceDir)) { Join-Path $LogsDir ('foreground-report-evidence-' + [DateTime]::UtcNow.ToString('yyyyMMdd-HHmmss')) } else { $EvidenceDir }
$evidenceJsonl = Join-Path $evidenceDir 'measurements.jsonl'
$lockPath = Join-Path $env:LOCALAPPDATA 'MediaStation\pause-measure\foreground.lock'
$utf8 = New-Object System.Text.UTF8Encoding $false
Set-CheckContext -LogsDir $LogsDir -EvidenceDir $evidenceDir -EvidenceJsonl $evidenceJsonl -LockPath $lockPath -LockWaitMinutes $LockWaitMinutes

function Stop-CouldNotRun {
    # Every "could not run" before the steps ends here: the STEP lines (COULD-NOT-RUN with the reason `lock` or `busy`, else FAIL), then the VERDICT line, then exit 2.
    param([string]$Reason, [string]$StepReason = '')
    Write-RunSteps -Marks ([ordered]@{}) -Reason $StepReason -Ledger $stepLedger
    Write-Host "VERDICT could not run: $Reason"
    exit 2
}

function Problem { param([string]$Message) $problems.Add($Message); Note "  PROBLEM: $Message" }

function Abort-CouldNotRun {
    # Inside the run: the cleanup in `finally` still has to happen, so the verdict comes at the end of the script.
    param([string]$Reason)
    $script:couldNotRun = $Reason
    throw "could not run: $Reason"
}

function Get-ForegroundHwnd { return $native::GetForegroundWindow().ToInt64() }

function Send-AltTab {
    # Through the real system switcher: Alt held over Tab, then released.
    $native::keybd_event($VK_MENU, 0, 0, [UIntPtr]::Zero)
    Start-Sleep -Milliseconds 100
    $native::keybd_event($VK_TAB, 0, 0, [UIntPtr]::Zero)
    Start-Sleep -Milliseconds 60
    $native::keybd_event($VK_TAB, 0, $KEYEVENTF_KEYUP, [UIntPtr]::Zero)
    Start-Sleep -Milliseconds 150
    $native::keybd_event($VK_MENU, 0, $KEYEVENTF_KEYUP, [UIntPtr]::Zero)
}

function Save-Screenshot {
    param([string]$Stage)
    $png = Join-Path $evidenceDir ('{0}.png' -f $Stage)
    try {
        $left = $native::GetSystemMetrics(76); $top = $native::GetSystemMetrics(77)
        $width = $native::GetSystemMetrics(78); $height = $native::GetSystemMetrics(79)
        $bitmap = New-Object System.Drawing.Bitmap($width, $height)
        $graphics = [System.Drawing.Graphics]::FromImage($bitmap)
        $graphics.CopyFromScreen($left, $top, 0, 0, [System.Drawing.Size]::new($width, $height))
        $bitmap.Save($png, [System.Drawing.Imaging.ImageFormat]::Png)
        $graphics.Dispose(); $bitmap.Dispose()
        Add-Jsonl -Record ([ordered]@{ utc = [DateTimeOffset]::UtcNow.ToString('o'); stage = $Stage; screenshot = $png; foreground = (Get-ForegroundHwnd) })
    } catch { Problem "${Stage}: screenshot failed: $($_.Exception.Message)" }
}

function Start-App {
    # In the background: this script's own Alt taps give what it starts the foreground right, so the shell would win the
    # foreground at its start. Started by WMI it has no such right, stays behind the foreign window, and its first raise
    # is the silent case of DW-61.
    $created = Invoke-CimMethod -ClassName Win32_Process -MethodName Create -Arguments @{ CommandLine = '"' + $MediaStation + '"'; CurrentDirectory = (Split-Path -Parent $MediaStation) }
    if ($created.ReturnValue -ne 0) { throw "Win32_Process.Create returned $($created.ReturnValue)" }
    $started = Get-Process -Id ([int]$created.ProcessId)
    # The handle has to be taken while the process lives, or ExitCode stays empty after it exits.
    [void]$started.Handle
    Note ("MediaStation pid {0}" -f $started.Id)
    Add-Jsonl -Record ([ordered]@{ utc = [DateTimeOffset]::UtcNow.ToString('o'); stage = 'mediastation-start'; pid = $started.Id })
    return $started
}

function Stop-App {
    # Closes the app, then checks the exit code and the levels of the whole run.
    param($App)
    if (-not (Wait-For -Seconds 30 -Condition { $App.Refresh(); $App.HasExited -or $App.MainWindowHandle -ne 0 })) { Problem "pid $($App.Id): no main window to close" }
    $entries = $null
    if (-not $App.HasExited) { [void]$App.CloseMainWindow() }
    if (-not $App.WaitForExit(15000)) {
        Problem "pid $($App.Id): did not exit within 15 s"
        Stop-Process -Id $App.Id -Force -ErrorAction SilentlyContinue
        [void]$App.WaitForExit(5000)
    }
    elseif ($App.ExitCode -ne 0) { Problem "pid $($App.Id): exit code $($App.ExitCode)" }
    $entries = @(Get-RunEntries -ProcessId $App.Id)
    if (@($entries | Where-Object { $_.msg -eq 'devHarnessEnabled' }).Count -ne 0) { Problem "pid $($App.Id): the dev harness is enabled" }
    foreach ($entry in @($entries | Where-Object { $_.level -in @('warn', 'error') -and $allowed -notcontains $_.msg })) {
        Problem ("pid {0}: unexpected log {1}: {2} {3}" -f $App.Id, $entry.level, $entry.msg, ($entry.data | ConvertTo-Json -Compress -Depth 4))
    }
    Add-Jsonl -Record ([ordered]@{ utc = [DateTimeOffset]::UtcNow.ToString('o'); stage = 'mediastation-stop'; pid = $App.Id; exitCode = $App.ExitCode })
}

function Start-ForeignWindow {
    # A window of another process: while it is on top, this script cannot pass the foreground right to what it starts.
    # No console and no show flags, because the first ShowWindow of a process obeys STARTUPINFO.
    $handleFile = Join-Path $evidenceDir 'foreign-window.txt'
    $code = @"
Add-Type -AssemblyName System.Windows.Forms
Add-Type -AssemblyName System.Drawing
`$form = New-Object System.Windows.Forms.Form
`$form.Text = 'Foreground check foreign'
`$form.StartPosition = 'Manual'
`$form.Location = New-Object System.Drawing.Point(60, 40)
`$form.Size = New-Object System.Drawing.Size(320, 200)
`$form.Add_Shown({ [System.IO.File]::WriteAllText('$handleFile', `$form.Handle.ToInt64().ToString()) })
[System.Windows.Forms.Application]::Run(`$form)
"@
    $info = New-Object System.Diagnostics.ProcessStartInfo
    $info.FileName = 'powershell.exe'
    $info.Arguments = '-NoProfile -NonInteractive -EncodedCommand ' + [Convert]::ToBase64String([System.Text.Encoding]::Unicode.GetBytes($code))
    $info.UseShellExecute = $false
    $info.CreateNoWindow = $true
    # A stale file from a reused -EvidenceDir would name a dead window, and a file just created can still be empty.
    Remove-Item -LiteralPath $handleFile -Force -ErrorAction SilentlyContinue
    $script:foreignProcess = [System.Diagnostics.Process]::Start($info)
    if (-not (Wait-For -Seconds 30 -Condition { (Read-WindowHandle -Path $handleFile) -gt 0 })) { throw 'The foreign window did not appear within 30s.' }
    return (Read-WindowHandle -Path $handleFile)
}

function Read-WindowHandle {
    # The hwnd in the file, or 0 while the file is missing, locked, empty or not a number.
    param([string]$Path)
    $value = [long]0
    try { [void][long]::TryParse(([string](Get-Content -LiteralPath $Path -Raw -ErrorAction Stop)).Trim(), [ref]$value) } catch { return [long]0 }
    return $value
}

function Show-ForeignOnTop {
    param([long]$Hwnd, [string]$Stage)
    Set-Front -Hwnd $Hwnd
    if (-not (Wait-For -Seconds 3 -Condition { (Get-ForegroundHwnd) -eq $Hwnd })) { Abort-CouldNotRun "${Stage}: the foreign window did not come on top: $(Get-ForegroundHwnd)" }
    # Before a start, so that the Alt tap and the raise are not the newest input of this process.
    Start-Sleep -Milliseconds 300
}

function Get-StepEntries {
    param($App, [int]$Mark, [string]$Msg = 'foregroundChanged')
    return @(Get-RunEntries -ProcessId $App.Id -Msg $Msg | Select-Object -Skip $Mark | ForEach-Object { $_.data })
}

function Assert-StartupReport {
    # The startup report has to name the window on top, as no event says so (DW-60). A start in which the shell still won the
    # foreground is not a failure of the code, so the entries are compared with the real foreground. Returns the shell's hwnd.
    param($App, [string]$Label, [long]$Foreign)
    $managed = @(Get-RunEntries -ProcessId $App.Id -Msg 'managedShell') | Select-Object -Last 1
    if ($null -eq $managed) { throw "${Label}: no managedShell entry" }
    $shell = [long]$managed.data.hwnd
    $foreground = Get-ForegroundHwnd
    $entries = @(Get-StepEntries -App $App -Mark 0)
    $result = Test-ForegroundStep -Foreground $foreground -Entries $entries -WitnessCount 0 -ExpectedOwner $(if ($foreground -eq $shell) { 'shell' } else { 'foreign' })
    Note ("{0}: foreground {1} ({2}), entries [{3}], pass {4}" -f $Label, $foreground, $native::ClassOf($foreground), (@($entries | ForEach-Object { '{0}:{1}' -f $_.hwnd, $_.owner }) -join ', '), $result.Pass)
    Add-Jsonl -Record ([ordered]@{ utc = [DateTimeOffset]::UtcNow.ToString('o'); stage = 'start'; label = $Label; pid = $App.Id; foreground = $foreground; foregroundClass = $native::ClassOf($foreground); foreign = $Foreign; shell = $shell; entries = @($entries | ForEach-Object { [ordered]@{ hwnd = $_.hwnd; pid = $_.pid; owner = $_.owner } }); pass = $result.Pass; reason = $result.Reason })
    if (-not $result.Pass) { Problem "${Label}: $($result.Reason)" }
    return $shell
}

function Invoke-Step {
    # One raise or switch and its evaluation after 1.5 s.
    param($App, [string]$Stage, [int]$Index, [long]$Shell, [long]$Expected, [scriptblock]$Act)
    $before = Get-ForegroundHwnd
    $mark = @(Get-RunEntries -ProcessId $App.Id -Msg 'foregroundChanged').Count
    $probeMark = @(Get-RunEntries -ProcessId $App.Id -Msg 'foregroundProbeDetected').Count
    $witnessMark = $witness.Count
    & $Act
    Start-Sleep -Milliseconds 1500
    $foreground = Get-ForegroundHwnd
    if ($foreground -eq $before) { Abort-CouldNotRun "${Stage} ${Index}: the foreground stayed on $before ($($native::ClassOf($before)))" }
    if ($foreground -ne $Expected) { Abort-CouldNotRun "${Stage} ${Index}: the foreground is $foreground ($($native::ClassOf($foreground))), expected $Expected" }

    $entries = @(Get-StepEntries -App $App -Mark $mark)
    $events = @($witness.Since($witnessMark))
    $forTarget = @($events | Where-Object { $_ -eq $foreground }).Count
    $probesForTarget = @(Get-StepEntries -App $App -Mark $probeMark -Msg 'foregroundProbeDetected' | Where-Object { [long]$_.hwnd -eq $foreground }).Count
    $owner = if ($foreground -eq $Shell) { 'shell' } else { 'foreign' }
    $result = Test-ForegroundStep -Foreground $foreground -Entries $entries -WitnessCount $forTarget -ProbeCount $probesForTarget -ExpectedOwner $owner
    $lateEvent = $events.Count -gt 0 -and $events[-1] -ne $foreground
    Note ("{0} {1}: foreground {2} ({3}), entries [{4}], witness {5}/{6}, probe {7}, silent {8}, late last event {9}, pass {10}" -f $Stage, $Index, $foreground, $native::ClassOf($foreground), (@($entries | ForEach-Object { $_.hwnd }) -join ', '), $forTarget, $events.Count, $probesForTarget, $result.Silent, $lateEvent, $result.Pass)
    Add-Jsonl -Record ([ordered]@{
            utc = [DateTimeOffset]::UtcNow.ToString('o'); stage = $Stage; index = $Index; before = $before; foreground = $foreground; foregroundClass = $native::ClassOf($foreground)
            entries = @($entries | ForEach-Object { [ordered]@{ hwnd = $_.hwnd; pid = $_.pid; owner = $_.owner } })
            witness = @($events | ForEach-Object { [ordered]@{ hwnd = $_; class = $native::ClassOf($_) } })
            witnessForTarget = $forTarget; probesForTarget = $probesForTarget; silent = $result.Silent; lateLastEvent = $lateEvent; pass = $result.Pass; reason = $result.Reason
        })
    if (-not $result.Pass) { Problem "${Stage} ${Index}: $($result.Reason)" }
    if ($result.Silent) { $script:silentSteps++ }
    if ($result.Silent -and $foreground -eq $Shell) { $script:silentShellSteps++ }
    if ($lateEvent) { $script:lateSteps++ }
    if ($forTarget -gt 0) {
        $script:eventSteps++
        if ($probesForTarget -gt 0) { $script:eventStepsFromProbe++ }
    }
}

# --- Preflight. ---
if (-not (Test-Path -LiteralPath $MediaStation)) { Stop-CouldNotRun "MediaStation.exe not found: $MediaStation - build or publish Release first." -StepReason 'no-build' }
$lockReason = Wait-ForegroundLock
if ($lockReason) { Stop-CouldNotRun -Reason $lockReason -StepReason 'lock' }
if (@(Get-Process -Name 'MediaStation' -ErrorAction SilentlyContinue).Count -gt 0) { Stop-CouldNotRun 'MediaStation is already running; close it and retry' -StepReason 'busy' }

[void](New-Item -ItemType Directory -Path $evidenceDir -Force)
$machine = [ordered]@{ computer = $env:COMPUTERNAME; board = (Get-CimInstance Win32_BaseBoard).Product; model = (Get-CimInstance Win32_ComputerSystem).Model; mediaStation = $MediaStation }
Note ('machine ' + ($machine | ConvertTo-Json -Compress))
Add-Jsonl -Record ([ordered]@{ utc = [DateTimeOffset]::UtcNow.ToString('o'); stage = 'machine'; machine = $machine })

$app = $null
$witness = $null
$foreignProcess = $null
$secondHelper = $null
$silentSteps = 0
$silentShellSteps = 0
$lateSteps = 0
$eventSteps = 0
$eventStepsFromProbe = 0
try {
    Start-StepPart -Id '1'
    $witness = New-Object ForegroundReport.Witness
    $foreignHwnd = Start-ForeignWindow

    # 1. Starts.
    Note '=== 1. starts ==='
    for ($run = 1; $run -le $Starts; $run++) {
        Show-ForeignOnTop -Hwnd $foreignHwnd -Stage "start $run"
        $app = Start-App
        if (Wait-For -Seconds 5 -Condition { @(Get-RunEntries -ProcessId $app.Id -Msg 'foregroundChanged').Count -ge 1 }) {
            Start-Sleep -Milliseconds 1500
            [void](Assert-StartupReport -App $app -Label "start $run" -Foreign $foreignHwnd)
        }
        else { Problem "start ${run}: no foregroundChanged within 5 s" }
        Stop-App -App $app
        $app = $null
    }
    Complete-StepPart -Id '1'

    # 2. Raises.
    Start-StepPart -Id '2'
    Note '=== 2. raises ==='
    Show-ForeignOnTop -Hwnd $foreignHwnd -Stage 'raises'
    $app = Start-App
    if (-not (Wait-For -Seconds 30 -Condition { @(Get-RunEntries -ProcessId $app.Id -Msg 'snapshotPublished').Count -ge 1 })) { throw 'No snapshotPublished within 30s.' }
    Start-Sleep -Seconds 2
    $shellHwnd = Assert-StartupReport -App $app -Label 'raises start' -Foreign $foreignHwnd

    # Created now, behind the foreign window, so its first raise repeats the silent case of the shell.
    $secondHelper = New-Object ForegroundReport.HelperWindow('Foreground check 2', 400)
    Start-Sleep -Milliseconds 300
    $sequence = @($shellHwnd, $secondHelper.Handle, $foreignHwnd)
    for ($step = 0; $step -lt $Raises; $step++) {
        $target = $sequence[$step % $sequence.Count]
        # The shell can win the foreground at its start; a raise of the window on top would not be a raise.
        if ((Get-ForegroundHwnd) -eq $target) { $target = $sequence[($step + 1) % $sequence.Count] }
        Invoke-Step -App $app -Stage 'raise' -Index ($step + 1) -Shell $shellHwnd -Expected $target -Act { Set-Front -Hwnd $target }
    }
    Complete-StepPart -Id '2'

    # 3. Alt+Tab: the shell and the foreign window are the two windows on top, so each switch goes between them.
    Start-StepPart -Id '3'
    Note '=== 3. Alt+Tab ==='
    Set-Front -Hwnd $shellHwnd
    Start-Sleep -Milliseconds 500
    Set-Front -Hwnd $foreignHwnd
    Start-Sleep -Milliseconds 500
    for ($step = 1; $step -le $AltTabs; $step++) {
        $target = if ((Get-ForegroundHwnd) -eq $shellHwnd) { $foreignHwnd } else { $shellHwnd }
        Invoke-Step -App $app -Stage 'alt-tab' -Index $step -Shell $shellHwnd -Expected $target -Act { Send-AltTab }
    }
    if (-not (Test-HookReported -EventSteps $eventSteps -FromProbe $eventStepsFromProbe)) { Problem "all $eventSteps steps with a witness event needed the probe: the hook reports nothing" }
    Save-Screenshot -Stage 'after-alt-tab'
    Stop-App -App $app
    $app = $null
    Complete-StepPart -Id '3'
}
catch {
    if ($couldNotRun.Length -eq 0) { $problems.Add('run aborted: ' + $_.Exception.Message) }
}
finally {
    Invoke-RunCleanup -Actions @(
        {
            try {
                if ($null -ne $app -and -not $app.HasExited) {
                    [void]$app.CloseMainWindow()
                    if (-not $app.WaitForExit(8000)) { Stop-Process -Id $app.Id -Force -ErrorAction SilentlyContinue }
                }
            }
            catch { $problems.Add('cleanup: ' + $_.Exception.Message) }
        },
        {
            foreach ($disposable in @($secondHelper, $witness)) {
                if ($null -ne $disposable) {
                    try { $disposable.Dispose() } catch { $problems.Add('cleanup: ' + $_.Exception.Message) }
                }
            }
        },
        {
            if ($null -ne $foreignProcess -and -not $foreignProcess.HasExited) {
                try { $foreignProcess.Kill() } catch { $problems.Add('cleanup: ' + $_.Exception.Message) }
            }
        }
    )
}

# The STEP lines (AD-22), from the facts of the whole run: a problem of the cleanup above counts for the last step that began.
Write-RunSteps -Marks $stepMarks -Done @($stepsDone) -Final $problems.Count -Ledger $stepLedger -NoSilentShellRaise:($silentShellSteps -eq 0)

Add-Jsonl -Record ([ordered]@{ utc = [DateTimeOffset]::UtcNow.ToString('o'); stage = 'summary'; silentSteps = $silentSteps; silentShellSteps = $silentShellSteps; lateSteps = $lateSteps; eventSteps = $eventSteps; eventStepsFromProbe = $eventStepsFromProbe; couldNotRun = $couldNotRun; problems = @($problems) })
Write-Host ''
Write-Host ('Evidence: ' + $evidenceDir)
Write-Host ('Silent steps (witness 0, probe entry present): {0}, of the shell: {1}; steps with a late last event: {2}; steps with a witness event: {3}, of them also from the probe: {4}' -f $silentSteps, $silentShellSteps, $lateSteps, $eventSteps, $eventStepsFromProbe)
if ($problems.Count -gt 0) {
    Write-Host ('VERDICT FAIL ({0} problems)' -f $problems.Count) -ForegroundColor Red
    $problems | ForEach-Object { Write-Host ('  - ' + $_) }
    exit 1
}

if ($couldNotRun.Length -gt 0) { Write-Host "VERDICT could not run: $couldNotRun" -ForegroundColor Yellow; exit 2 }

if ($silentShellSteps -eq 0) {
    Write-Host ('VERDICT undecided: no raise of the shell was silent in this run ({0} silent steps of other windows), so the first silent raise of the shell has no live evidence.' -f $silentSteps) -ForegroundColor Yellow
    exit 2
}

Write-Host ('VERDICT PASS: {0} starts, {1} raises and {2} Alt+Tab switches: the last foregroundChanged named GetForegroundWindow each time, and the app exited with code 0.' -f $Starts, $Raises, $AltTabs) -ForegroundColor Green
exit 0
