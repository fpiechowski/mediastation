if ($MyInvocation.InvocationName -ne '.') { throw 'idle.ps1 is dot-sourced by tools/live-run.ps1; run that script.' }

# The idle part of tools/live-run.ps1 (ticket 6.11, AD-21 "Between items and during an item", R4): when a live run may start an invocation and when it must stop. The functions
# that decide are pure or call one seam: they run no process and read no file of the machine, so `tools/live-run.ps1 -SelfTest` runs every rule on artificial facts and artificial
# input events. The script that dot-sources this file has already imported tools/MediaStation.Checks.psm1: Get-IdleVerdict (the one place that decides idle or busy), Get-IdleFacts
# and Read-IdleMachineConfig have their one home there, and this file keeps no copy of them. `$script:LiveRunBrokenRule` is declared in plan.ps1; here -BreakRule `injected` and
# `between-threshold` turn one rule wrong (test only). ConvertTo-LiveRunUtc is from report.ps1 (dot-sourced before this file is used).
#
# The rules, from AD-21 and the decisions of the plan of ticket 6.11:
#   - "An item of a run" is one invocation of the plan (a `run` text that runs): the script starts invocations, not map items (AD-22, "One run per call").
#   - Before the first invocation the six signals of Get-IdleVerdict decide (the `lock` signal included). Between invocations the `lock` signal is left out (-BetweenItems: the lock
#     of the run is its own then) and the `input` threshold is InputReadAt of the facts minus the end of the invocation before, in whole seconds rounded down (DW-511 b). A check
#     injects input itself, so "no input since the end of the invocation before" is the only honest threshold there.
#   - During an invocation a low-level hook (WH_KEYBOARD_LL, WH_MOUSE_LL) records the raw events: the kind, the flags and the time. Input that a check injects with SendInput has the
#     flag LLKHF_INJECTED (0x10, keyboard) or LLMHF_INJECTED (0x01, mouse); input of a person has not. Get-LiveRunInputVerdict is the decision: one real event ends the invocation as
#     `could-not-run user-returned`, never as `fail`. An event with no flag that is a bool, a flag that cannot be read and a kind that is not known are real (the safe direction).
#   - An error while the facts are read, a config that is $null and a hook that cannot start are `busy`, never an exception of the run: a signal that cannot be read is busy (AD-21).
#   - Every decision is one `idleVerdict` event of run.jsonl (the fields are in Invoke-LiveRunIdleDecision and New-LiveRunDuringItemData).
#   - Ticket 6.16: a wait for the gate mutex (tools/live-run/mutex.ps1) is a long gap with no watch of the input, so the pipeline decides again after it (-AfterWait of Invoke-LiveRunIdleDecision).
#
# The thin layer at the end of the file (Get-LiveRunInputHookType, New-LiveRunInputHookWatch, New-LiveRunIdleFactsReader) is the only part that touches the machine. Two tests look at the hook (DW-515, ticket backlog-43):
# tools/live-run.ps1 -SelfTest compares its offsets of the field `flags` and the bits of ConvertTo-LiveRunInputEvent with the Win32 structures and values, with no desktop; the two desktop cases of
# tools/check-checks-module.ps1 (-DesktopOnly, run by L5 of a live run, never by a build or the gate) start it and inject keys and mouse moves with SendInput and SetCursorPos. What stays open is the event of a
# person (Injected = $false), measured in the first live run or at the acceptance on UM760. Stopping the process of a check at real input is a job of Invoke-LiveRunProcess (tools/live-run/start.ps1), which asks the watch (Peek()) every 250 ms.

function Get-LiveRunPropertyValue {
    # Pure. The value of a property or of a key, $null when it is missing: facts come as a hashtable (tests) or as an object (Get-IdleFacts).
    param($Object, [string]$Name)
    # The comma keeps a list a list: a plain return would unroll it, and a list of one item would come back as the item.
    if ($null -eq $Object) { return $null }
    if ($Object -is [System.Collections.IDictionary]) { if ($Object.Contains($Name)) { return ,$Object[$Name] } else { return $null } }
    $property = $Object.PSObject.Properties[$Name]
    if ($null -eq $property) { return $null }
    return ,$property.Value
}

function ConvertTo-LiveRunInstant {
    # Pure. A DateTimeOffset or a DateTime as a UTC DateTime; anything else (a missing value, a text) is $null.
    param($Value)
    if ($null -eq $Value) { return $null }
    if ($Value -is [System.DateTimeOffset]) { return $Value.UtcDateTime }
    if ($Value -is [datetime]) { return (ConvertTo-LiveRunUtc -Time $Value) }
    return $null
}

function ConvertTo-LiveRunInputEvent {
    # Pure. A raw event of the hook as a decision event: `keyboard` is injected when the bit 0x10 (LLKHF_INJECTED) of its flags is set, `mouse` when the bit 0x01 (LLMHF_INJECTED) is set.
    # Any other kind is real, and so are flags that are missing or cannot be read (the safe direction: a person may have been there).
    param([string]$Kind, $Flags = $null, $Time = $null)
    $value = $null
    try { if ($null -ne $Flags) { $value = [long]$Flags } } catch { $value = $null }
    $injected = $false
    if ($null -ne $value) {
        if ($Kind -ceq 'keyboard') { $injected = (($value -band 0x10) -ne 0) }
        elseif ($Kind -ceq 'mouse') { $injected = (($value -band 0x01) -ne 0) }
    }
    return [pscustomobject]@{ Kind = $Kind; Flags = $value; Injected = $injected; Time = $Time }
}

function Get-LiveRunInputVerdict {
    # Pure. The decision on the events of one invocation: RealInput is $true with one real event. Real and Injected are the counts, First is the first real event ($null with none).
    # An event with no `Injected` of the type bool (or no event at all) is real.
    param([object[]]$Events = @())
    $real = 0
    $injected = 0
    $first = $null
    foreach ($inputEvent in $Events) {
        $flag = Get-LiveRunPropertyValue -Object $inputEvent -Name 'Injected'
        $isInjected = ($flag -is [bool]) -and $flag
        # -BreakRule injected: the flag is read the other way round, so a person looks like a check and a check looks like a person.
        if ($script:LiveRunBrokenRule -ceq 'injected' -and $flag -is [bool]) { $isInjected = -not $flag }
        if ($isInjected) { $injected++; continue }
        $real++
        if ($null -eq $first) { $first = [pscustomobject]@{ Kind = [string](Get-LiveRunPropertyValue -Object $inputEvent -Name 'Kind'); Flags = (Get-LiveRunPropertyValue -Object $inputEvent -Name 'Flags') } }
    }
    return [pscustomobject]@{ RealInput = ($real -gt 0); Real = $real; Injected = $injected; First = $first }
}

function Get-LiveRunBetweenThreshold {
    # Pure. The `input` threshold between two invocations: InputReadAt minus the end of the invocation before, in whole seconds rounded down (DW-511 b). A missing time or a result
    # of 0 or less is 0: Get-IdleVerdict then gives `input:unreadable` (busy), the safe direction.
    param($InputReadAt = $null, $PreviousEndedAt = $null)
    $read = ConvertTo-LiveRunInstant -Value $InputReadAt
    $ended = ConvertTo-LiveRunInstant -Value $PreviousEndedAt
    if ($null -eq $read -or $null -eq $ended) { return 0 }
    $seconds = [Math]::Floor(($read - $ended).TotalSeconds)
    if ($seconds -le 0) { return 0 }
    if ($seconds -ge [int]::MaxValue) { return [int]::MaxValue }
    return [int]$seconds
}

function Get-LiveRunConfigThresholdS {
    # Pure. The `input` threshold of the config in seconds, $null when the config has no whole InputIdleMinutes above 0.
    param($Config = $null)
    if ($null -eq $Config) { return $null }
    $minutes = Get-LiveRunPropertyValue -Object $Config -Name 'InputIdleMinutes'
    if ($minutes -is [bool] -or ($minutes -isnot [int] -and $minutes -isnot [long])) { return $null }
    if ($minutes -le 0 -or $minutes -gt 35000000) { return $null }
    return ([long]$minutes * 60)
}

function New-LiveRunIdleEventData {
    # Pure. The data of an `idleVerdict` event, the fields in the order of AD-21: phase, next (before the first invocation and between invocations) or invocation (during one), idle, result,
    # reason, reasons, inputIdleS, notificationState, xinput, displayRequired, processes (the fields of Get-IdleVerdict), thresholdS (the `input` threshold that the decision used) and error (the
    # message of a facts read that failed, else $null).
    param([string]$Phase, [string]$Key = '', $Verdict, $ThresholdS = $null, $ErrorMessage = $null)
    $data = [ordered]@{}
    $data['phase'] = $Phase
    if ($Phase -ceq 'during-item') { $data['invocation'] = $Key } else { $data['next'] = $Key }
    $data['idle'] = [bool]$Verdict.idle
    $data['result'] = [string]$Verdict.result
    $data['reason'] = [string]$Verdict.reason
    $data['reasons'] = @($Verdict.reasons | ForEach-Object { [string]$_ })
    $data['inputIdleS'] = $Verdict.inputIdleS
    $data['notificationState'] = $Verdict.notificationState
    $data['xinput'] = $(if ($null -ne $Verdict.xinput) { @($Verdict.xinput) } else { $null })
    $data['displayRequired'] = $Verdict.displayRequired
    $data['processes'] = $(if ($null -ne $Verdict.processes) { @($Verdict.processes) } else { $null })
    $data['thresholdS'] = $ThresholdS
    $data['error'] = $ErrorMessage
    return $data
}

function Invoke-LiveRunIdleDecision {
    # The decision before an invocation: it calls the seam of the facts (-Facts, a script block taking { Phase; PreviousEndedAt; Index; Config } and returning the facts of Get-IdleFacts), then
    # Get-IdleVerdict. Phase `before-first-item` uses the six signals and the threshold of the config; `between-items` leaves out the `lock` signal and uses the threshold since the end of the
    # invocation before (-PreviousEndedAt). An error of the seam or of the verdict is a busy result with the reason `idle-check:error`, never an exception. Returns Idle, Result (`idle`, `busy` or
    # `could-not-run`), Reason (`''`, `busy` or `locked`), Verdict (the object of Get-IdleVerdict) and Data (the data of the `idleVerdict` event).
    # -AfterWait (ticket 6.16): the decision after a wait for the gate mutex; the seam of the facts gets `AfterWait = $true` in its context (the phase is `between-items`, -PreviousEndedAt is the start of the wait).
    # -After (ticket 6.17): what the decision follows, `''` (nothing), `gate-mutex-wait` or `build` (the build of the tree of the run, which has no watch of the input either; the phase is `between-items`, -PreviousEndedAt
    # is the start of the build). The context of the facts has `After`; `AfterWait` stays and is $true for `gate-mutex-wait` (and for the switch -AfterWait).
    # -AllowLocked (ticket 7.7, AD-21, the drift probe only): a locked screen (the signal `notification:locked`) does not stop the run. When it is the only reason of the verdict the decision is `idle`; when another
    # reason is there too, the decision is `busy` with the reason `busy` (not `locked`). The verdict of Get-IdleVerdict is not changed and the `reasons` of the event stay complete; the event has `allowLocked` = true, and
    # its `idle`, `result` and `reason` are those of the decision. Without the switch, or when the verdict has no such reason, nothing changes.
    param([scriptblock]$Facts, $Config = $null, [string]$Phase, $PreviousEndedAt = $null, [string]$Next = '', [int]$Index = 0, [switch]$AfterWait, [ValidateSet('', 'gate-mutex-wait', 'build')][string]$After = '', [switch]$AllowLocked)
    if ($AfterWait -and $After.Length -eq 0) { $After = 'gate-mutex-wait' }
    $between = ($Phase -ceq 'between-items')
    $verdict = $null
    $threshold = $null
    $message = $null
    try {
        $context = [pscustomobject]@{ Phase = $Phase; PreviousEndedAt = $PreviousEndedAt; Index = $Index; Config = $Config; AfterWait = ($After -ceq 'gate-mutex-wait'); After = $After }
        $read = & $Facts $context
        if ($between) {
            # -BreakRule between-threshold: the threshold of the config, not the one since the end of the invocation before.
            if ($script:LiveRunBrokenRule -ceq 'between-threshold') {
                $threshold = Get-LiveRunConfigThresholdS -Config $Config
                $verdict = Get-IdleVerdict -Facts $read -Config $Config -BetweenItems
            }
            else {
                $threshold = Get-LiveRunBetweenThreshold -InputReadAt (Get-LiveRunPropertyValue -Object $read -Name 'InputReadAt') -PreviousEndedAt $PreviousEndedAt
                $verdict = Get-IdleVerdict -Facts $read -Config $Config -InputThresholdS $threshold -BetweenItems
            }
        }
        else {
            $threshold = Get-LiveRunConfigThresholdS -Config $Config
            $verdict = Get-IdleVerdict -Facts $read -Config $Config
        }
    }
    catch {
        $message = $_.Exception.Message
        $verdict = [pscustomobject]@{ idle = $false; result = 'busy'; reason = 'busy'; reasons = [string[]]@('idle-check:error'); inputIdleS = $null; notificationState = $null; xinput = $null; displayRequired = $null; processes = $null }
    }
    # The rule of -AllowLocked: only the reason `notification:locked` is let through; any other reason keeps the run stopped.
    $shown = $verdict
    $allowed = $false
    if ($AllowLocked -and $null -eq $message -and @($verdict.reasons) -ccontains 'notification:locked') {
        $allowed = $true
        $rest = @(@($verdict.reasons) | Where-Object { [string]$_ -cne 'notification:locked' })
        $shown = [pscustomobject]@{
            idle = ($rest.Count -eq 0); result = $(if ($rest.Count -eq 0) { 'idle' } else { 'busy' }); reason = $(if ($rest.Count -eq 0) { '' } else { 'busy' }); reasons = $verdict.reasons
            inputIdleS = $verdict.inputIdleS; notificationState = $verdict.notificationState; xinput = $verdict.xinput; displayRequired = $verdict.displayRequired; processes = $verdict.processes
        }
    }
    $data = New-LiveRunIdleEventData -Phase $Phase -Key $Next -Verdict $shown -ThresholdS $threshold -ErrorMessage $message
    if ($allowed) { $data['allowLocked'] = $true }
    return [pscustomobject]@{
        Idle = [bool]$shown.idle; Result = [string]$shown.result; Reason = [string]$shown.reason; Verdict = $verdict
        Data = $data
    }
}

function New-LiveRunDuringItemData {
    # Pure. The data of the `idleVerdict` event of the phase `during-item`. -InputVerdict is the object of Get-LiveRunInputVerdict, or $null when the hook could not start or be read
    # (-HookError is its message): then the result is busy with the reason `input-hook:unreadable`. With real input the result is `could-not-run` with the reason `user-returned`. The fields
    # of the facts are $null (the six signals are not read during an invocation); realInput, injectedInput and firstRealInput come after the fields of AD-21.
    param([string]$Key, $InputVerdict = $null, $HookError = $null)
    if ($null -eq $InputVerdict) {
        $verdict = [pscustomobject]@{ idle = $false; result = 'busy'; reason = 'busy'; reasons = [string[]]@('input-hook:unreadable'); inputIdleS = $null; notificationState = $null; xinput = $null; displayRequired = $null; processes = $null }
        $data = New-LiveRunIdleEventData -Phase 'during-item' -Key $Key -Verdict $verdict -ThresholdS $null -ErrorMessage $HookError
        $data['realInput'] = $null
        $data['injectedInput'] = $null
        $data['firstRealInput'] = $null
        return $data
    }
    if ($InputVerdict.RealInput) { $verdict = [pscustomobject]@{ idle = $false; result = 'could-not-run'; reason = 'user-returned'; reasons = [string[]]@('user-returned'); inputIdleS = $null; notificationState = $null; xinput = $null; displayRequired = $null; processes = $null } }
    else { $verdict = [pscustomobject]@{ idle = $true; result = 'idle'; reason = ''; reasons = [string[]]@(); inputIdleS = $null; notificationState = $null; xinput = $null; displayRequired = $null; processes = $null } }
    $data = New-LiveRunIdleEventData -Phase 'during-item' -Key $Key -Verdict $verdict -ThresholdS $null -ErrorMessage $null
    $data['realInput'] = [int]$InputVerdict.Real
    $data['injectedInput'] = [int]$InputVerdict.Injected
    $data['firstRealInput'] = $(if ($null -ne $InputVerdict.First) { [ordered]@{ kind = [string]$InputVerdict.First.Kind; flags = $InputVerdict.First.Flags } } else { $null })
    return $data
}

# --- The thin layer: the only code that touches the machine. A live run starts the hook; the only tests that start it are the desktop cases of check-checks-module.ps1 (see the header). ---

$script:LiveRunHookTypeName = 'MediaStationLiveRun.InputHook'
$script:LiveRunHookSource = @'
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Threading;

namespace MediaStationLiveRun
{
    public class InputRecord
    {
        public string Kind;
        public uint Flags;
        public long Ticks;
    }

    // One low-level keyboard hook and one low-level mouse hook on a background thread with a message loop. The callbacks only queue the kind, the flags and the time and call the
    // next hook: they decide nothing (the decision is Get-LiveRunInputVerdict of idle.ps1).
    public static class InputHook
    {
        private const int WH_KEYBOARD_LL = 13;
        private const int WH_MOUSE_LL = 14;
        private const uint WM_QUIT = 0x12;
        private const int MaxRecords = 200000;
        // The offset of the field `flags` in KBDLLHOOKSTRUCT (vkCode 0, scanCode 4, flags 8, time 12, dwExtraInfo) and in MSLLHOOKSTRUCT (pt 0, mouseData 8, flags 12, time 16, dwExtraInfo).
        // tools/live-run.ps1 -SelfTest compares both with Marshal.OffsetOf of the Win32 layout (case input-hook-flags-offsets-match-win32), and reads `flags` only through them.
        public const int KeyboardFlagsOffset = 8;
        public const int MouseFlagsOffset = 12;

        private delegate IntPtr HookProc(int nCode, IntPtr wParam, IntPtr lParam);

        [StructLayout(LayoutKind.Sequential)]
        private struct POINT { public int X; public int Y; }

        [StructLayout(LayoutKind.Sequential)]
        private struct MSG { public IntPtr hwnd; public uint message; public IntPtr wParam; public IntPtr lParam; public uint time; public POINT pt; }

        [DllImport("user32.dll", SetLastError = true)]
        private static extern IntPtr SetWindowsHookEx(int idHook, HookProc lpfn, IntPtr hMod, uint dwThreadId);
        [DllImport("user32.dll", SetLastError = true)]
        [return: MarshalAs(UnmanagedType.Bool)]
        private static extern bool UnhookWindowsHookEx(IntPtr hhk);
        [DllImport("user32.dll")]
        private static extern IntPtr CallNextHookEx(IntPtr hhk, int nCode, IntPtr wParam, IntPtr lParam);
        [DllImport("user32.dll")]
        private static extern int GetMessage(out MSG lpMsg, IntPtr hWnd, uint wMsgFilterMin, uint wMsgFilterMax);
        [DllImport("user32.dll")]
        [return: MarshalAs(UnmanagedType.Bool)]
        private static extern bool PeekMessage(out MSG lpMsg, IntPtr hWnd, uint wMsgFilterMin, uint wMsgFilterMax, uint wRemoveMsg);
        [DllImport("user32.dll", SetLastError = true)]
        [return: MarshalAs(UnmanagedType.Bool)]
        private static extern bool PostThreadMessage(uint idThread, uint msg, IntPtr wParam, IntPtr lParam);
        [DllImport("kernel32.dll")]
        private static extern uint GetCurrentThreadId();
        [DllImport("kernel32.dll", CharSet = CharSet.Unicode)]
        private static extern IntPtr GetModuleHandle(string lpModuleName);

        private static readonly object Gate = new object();
        private static List<InputRecord> records = new List<InputRecord>();
        private static int dropped;
        private static Thread thread;
        private static uint threadId;
        private static HookProc keyboardProc;
        private static HookProc mouseProc;
        private static IntPtr keyboardHook = IntPtr.Zero;
        private static IntPtr mouseHook = IntPtr.Zero;
        private static string startError;
        private static ManualResetEvent ready;

        private static void Record(string kind, uint flags)
        {
            try
            {
                lock (Gate)
                {
                    if (records.Count >= MaxRecords) { dropped++; return; }
                    InputRecord record = new InputRecord();
                    record.Kind = kind;
                    record.Flags = flags;
                    record.Ticks = DateTime.UtcNow.Ticks;
                    records.Add(record);
                }
            }
            catch (Exception) { }
        }

        private static IntPtr OnKeyboard(int nCode, IntPtr wParam, IntPtr lParam)
        {
            // KBDLLHOOKSTRUCT: the field flags is at KeyboardFlagsOffset.
            if (nCode >= 0) { try { Record("keyboard", (uint)Marshal.ReadInt32(lParam, KeyboardFlagsOffset)); } catch (Exception) { } }
            return CallNextHookEx(keyboardHook, nCode, wParam, lParam);
        }

        private static IntPtr OnMouse(int nCode, IntPtr wParam, IntPtr lParam)
        {
            // MSLLHOOKSTRUCT: the field flags is at MouseFlagsOffset.
            if (nCode >= 0) { try { Record("mouse", (uint)Marshal.ReadInt32(lParam, MouseFlagsOffset)); } catch (Exception) { } }
            return CallNextHookEx(mouseHook, nCode, wParam, lParam);
        }

        private static void Run()
        {
            bool installed = false;
            try
            {
                threadId = GetCurrentThreadId();
                MSG first;
                PeekMessage(out first, IntPtr.Zero, 0, 0, 0);
                IntPtr module = GetModuleHandle(Process.GetCurrentProcess().MainModule.ModuleName);
                keyboardHook = SetWindowsHookEx(WH_KEYBOARD_LL, keyboardProc, module, 0);
                if (keyboardHook == IntPtr.Zero) { startError = "WH_KEYBOARD_LL did not install, error " + Marshal.GetLastWin32Error(); }
                else
                {
                    mouseHook = SetWindowsHookEx(WH_MOUSE_LL, mouseProc, module, 0);
                    if (mouseHook == IntPtr.Zero) { startError = "WH_MOUSE_LL did not install, error " + Marshal.GetLastWin32Error(); }
                    else { installed = true; }
                }
            }
            catch (Exception e) { startError = e.Message; }
            ready.Set();
            if (installed)
            {
                MSG message;
                while (GetMessage(out message, IntPtr.Zero, 0, 0) > 0) { }
            }
            if (mouseHook != IntPtr.Zero) { UnhookWindowsHookEx(mouseHook); mouseHook = IntPtr.Zero; }
            if (keyboardHook != IntPtr.Zero) { UnhookWindowsHookEx(keyboardHook); keyboardHook = IntPtr.Zero; }
        }

        // Starts both hooks and waits until they are installed. Throws when one cannot be installed (for example a session with no desktop).
        public static void Start()
        {
            lock (Gate)
            {
                if (thread != null) { throw new InvalidOperationException("the input hook is already running"); }
                records = new List<InputRecord>();
                dropped = 0;
                startError = null;
                keyboardProc = OnKeyboard;
                mouseProc = OnMouse;
                ready = new ManualResetEvent(false);
                Thread started = new Thread(Run);
                started.IsBackground = true;
                started.Name = "live-run-input-hook";
                started.Start();
                if (!ready.WaitOne(5000)) { throw new InvalidOperationException("the input hook did not start in 5 seconds"); }
                if (startError != null) { started.Join(2000); throw new InvalidOperationException(startError); }
                thread = started;
            }
        }

        // Stops the message loop, removes both hooks and returns the events recorded since Start().
        public static InputRecord[] Stop()
        {
            Thread running;
            uint id;
            lock (Gate) { running = thread; id = threadId; thread = null; }
            if (running == null) { throw new InvalidOperationException("the input hook is not running"); }
            PostThreadMessage(id, WM_QUIT, IntPtr.Zero, IntPtr.Zero);
            running.Join(3000);
            lock (Gate)
            {
                InputRecord[] result = records.ToArray();
                records = new List<InputRecord>();
                return result;
            }
        }

        // The events recorded so far, while the hook runs (for Invoke-LiveRunProcess of start.ps1, which stops a process at real input).
        public static InputRecord[] Peek()
        {
            lock (Gate) { return records.ToArray(); }
        }

        // The number of events that did not fit in the queue (0 in practice).
        public static int Dropped { get { lock (Gate) { return dropped; } } }
    }
}
'@

function Get-LiveRunInputHookType {
    # The type of the hook, compiled once per session (C# 5 syntax, like IdleNative of the module). Compiling installs no hook.
    if (-not ($script:LiveRunHookTypeName -as [type])) { Add-Type -TypeDefinition $script:LiveRunHookSource -Language CSharp }
    return ($script:LiveRunHookTypeName -as [type])
}

function New-LiveRunInputHookWatch {
    # The seam of the observer on the real hook: @{ Start; Stop; Peek }. Start and Stop take the key of the invocation. Start throws when the hook cannot start. Stop returns the events
    # of the invocation as decision events (ConvertTo-LiveRunInputEvent), and one `overflow` event (real) when the queue of the hook lost events. Peek returns the events so far.
    return @{
        Start = { param([string]$Key) $type = Get-LiveRunInputHookType; $type::Start() }
        Stop = {
            param([string]$Key)
            $type = Get-LiveRunInputHookType
            $dropped = $type::Dropped
            $records = $type::Stop()
            $events = New-Object System.Collections.Generic.List[object]
            foreach ($record in $records) {
                $events.Add((ConvertTo-LiveRunInputEvent -Kind ([string]$record.Kind) -Flags $record.Flags -Time ([datetime]::new([long]$record.Ticks, [System.DateTimeKind]::Utc))))
            }
            if ($dropped -gt 0) { $events.Add((ConvertTo-LiveRunInputEvent -Kind 'overflow' -Flags $null -Time ([datetime]::UtcNow))) }
            return $events.ToArray()
        }
        Peek = {
            param([string]$Key)
            $type = Get-LiveRunInputHookType
            $events = New-Object System.Collections.Generic.List[object]
            foreach ($record in $type::Peek()) {
                $events.Add((ConvertTo-LiveRunInputEvent -Kind ([string]$record.Kind) -Flags $record.Flags -Time ([datetime]::new([long]$record.Ticks, [System.DateTimeKind]::Utc))))
            }
            return $events.ToArray()
        }
    }
}

function New-LiveRunIdleFactsReader {
    # The seam of the facts on the real machine: a script block taking { Phase; PreviousEndedAt; Index; Config } and returning Get-IdleFacts of the module for that config. -LockPath is the path of
    # foreground.lock that it reads (read only; empty is the path of the module). The window of the pad is 60 s unless the context says `XInputWindowS`. Never called by a self-test with the real
    # path of the lock: the guard of ticket 5.10 compares the real roots.
    param([string]$LockPath = '')
    $lockText = $(if ($LockPath.Length -gt 0) { " -LockPath '" + $LockPath.Replace("'", "''") + "'" } else { '' })
    $text = @'
param($Context)
$window = 60
if ($null -ne $Context -and $null -ne $Context.PSObject.Properties['XInputWindowS']) { $window = [int]$Context.XInputWindowS }
$config = $(if ($null -ne $Context) { $Context.Config } else { $null })
return (Get-IdleFacts -Config $config__LOCK__ -XInputWindowS $window)
'@
    return [scriptblock]::Create($text.Replace('__LOCK__', $lockText))
}
