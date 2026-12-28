# Backlog-67 (AD-20): the child processes of tools/run-gates.ps1 and tools/run-all-check-selftests.ps1: the stop of a process tree, the read of
# an output file that another process may hold, and a pool that runs several children at once and reports them in the order of its list.
# Functions only: the scripts load this file with `.`. ASCII, for Windows PowerShell 5.1 and pwsh 7.

function Get-ParallelLimit {
    # The runs at once: half of the processors, at least 1. MS_GATE_PARALLEL can only lower it (a value that is larger, below 1 or not a number has no effect).
    param([int]$Processors = [Environment]::ProcessorCount, [string]$Override = $env:MS_GATE_PARALLEL)
    $limit = [Math]::Max(1, [int][Math]::Floor($Processors / 2))
    $wanted = 0
    if ([int]::TryParse($Override, [ref]$wanted) -and $wanted -ge 1 -and $wanted -lt $limit) { return $wanted }
    return $limit
}

function Initialize-ProcessJobType {
    # The calls of a Windows job object, compiled once in a process. $false when the compile fails: the stop of a tree then has only the list of processes.
    if ('MediaStationTools.ProcessJob' -as [type]) { return $true }
    # The job allows a breakaway (flag 0x800), so that a child that starts a process with CREATE_BREAKAWAY_FROM_JOB still can. It does not end its processes when it is closed.
    $source = @'
using System;
using System.Runtime.InteropServices;
namespace MediaStationTools {
    public static class ProcessJob {
        [StructLayout(LayoutKind.Sequential)]
        private struct BasicLimits { public long PerProcessUserTimeLimit; public long PerJobUserTimeLimit; public uint LimitFlags; public UIntPtr MinimumWorkingSetSize; public UIntPtr MaximumWorkingSetSize; public uint ActiveProcessLimit; public UIntPtr Affinity; public uint PriorityClass; public uint SchedulingClass; }
        [StructLayout(LayoutKind.Sequential)]
        private struct IoCounters { public ulong ReadOperations; public ulong WriteOperations; public ulong OtherOperations; public ulong ReadTransfer; public ulong WriteTransfer; public ulong OtherTransfer; }
        [StructLayout(LayoutKind.Sequential)]
        private struct ExtendedLimits { public BasicLimits Basic; public IoCounters Io; public UIntPtr ProcessMemoryLimit; public UIntPtr JobMemoryLimit; public UIntPtr PeakProcessMemoryUsed; public UIntPtr PeakJobMemoryUsed; }

        [DllImport("kernel32.dll", SetLastError = true, CharSet = CharSet.Unicode)]
        private static extern IntPtr CreateJobObject(IntPtr attributes, string name);
        [DllImport("kernel32.dll", SetLastError = true)]
        private static extern bool SetInformationJobObject(IntPtr job, int infoClass, ref ExtendedLimits info, uint length);
        [DllImport("kernel32.dll", SetLastError = true)]
        private static extern bool AssignProcessToJobObject(IntPtr job, IntPtr process);
        [DllImport("kernel32.dll", SetLastError = true)]
        private static extern bool TerminateJobObject(IntPtr job, uint exitCode);
        [DllImport("kernel32.dll", SetLastError = true)]
        private static extern bool CloseHandle(IntPtr handle);

        // A job with the process in it, or zero.
        public static IntPtr Create(IntPtr process) {
            IntPtr job = CreateJobObject(IntPtr.Zero, null);
            if (job == IntPtr.Zero) { return IntPtr.Zero; }
            ExtendedLimits limits = new ExtendedLimits();
            limits.Basic.LimitFlags = 0x800;
            if (!SetInformationJobObject(job, 9, ref limits, (uint)Marshal.SizeOf(typeof(ExtendedLimits))) || !AssignProcessToJobObject(job, process)) {
                CloseHandle(job);
                return IntPtr.Zero;
            }
            return job;
        }
        public static void Terminate(IntPtr job) { TerminateJobObject(job, 1); }
        public static void Close(IntPtr job) { CloseHandle(job); }
    }
}
'@
    try { Add-Type -TypeDefinition $source -ErrorAction Stop }
    catch { return $false }
    return $true
}

function Stop-OwnTree {
    # Stops a process of the caller and all its descendants. Only called with the pid of a child that the caller started. -Job is the job object of that child:
    # it also holds a descendant whose parent ended, which the list of processes does not lead to. The list is the second way, for a process that started
    # before the child was in its job: it is read again until it shows no new descendant, for at most 5 s.
    param([int]$RootPid, [System.IntPtr]$Job = [System.IntPtr]::Zero)
    if ($RootPid -le 4) { return }
    $ids = New-Object System.Collections.Generic.List[int]
    $created = @{}
    $watch = [System.Diagnostics.Stopwatch]::StartNew()
    $jobStopped = $Job -eq [System.IntPtr]::Zero
    do {
        # A WMI service that does not answer must not block the pool: past the timeout the list is empty and the job is stopped all the same.
        $all = @(Get-CimInstance Win32_Process -OperationTimeoutSec 10 -ErrorAction SilentlyContinue)
        $byId = @{}
        foreach ($process in $all) { $byId[[int]$process.ProcessId] = $process }
        $new = New-Object System.Collections.Generic.List[int]
        if ($ids.Count -eq 0 -and $byId.ContainsKey($RootPid)) { $ids.Add($RootPid); $created[$RootPid] = $byId[$RootPid].CreationDate; $new.Add($RootPid) }
        for ($i = 0; $i -lt $ids.Count; $i++) {
            $parent = $ids[$i]
            # A pid that now belongs to a later process: the parent is gone and the children of the new one are not ours.
            if ($byId.ContainsKey($parent) -and $byId[$parent].CreationDate -ne $created[$parent]) { continue }
            # A process whose parent pid is in the tree but that started before that parent is not its child: the pid was reused after the real parent ended.
            foreach ($child in @($all | Where-Object { [int]$_.ParentProcessId -eq $parent -and $_.CreationDate -ge $created[$parent] })) {
                $childId = [int]$child.ProcessId
                if ($childId -ne $PID -and -not $ids.Contains($childId)) { $ids.Add($childId); $created[$childId] = $child.CreationDate; $new.Add($childId) }
            }
        }
        # Children first.
        for ($i = $new.Count - 1; $i -ge 0; $i--) { Stop-Process -Id $new[$i] -Force -ErrorAction SilentlyContinue }
        if (-not $jobStopped) { [MediaStationTools.ProcessJob]::Terminate($Job); $jobStopped = $true }
    } while ($new.Count -gt 0 -and $watch.Elapsed.TotalSeconds -lt 5)
}

function Read-SharedText {
    # The whole text of a file, also while another process holds it open for a write; '' when the file is not there. UTF-8, or the encoding of its BOM, as ReadAllText.
    param([string]$Path)
    if (-not (Test-Path -LiteralPath $Path)) { return '' }
    $share = [System.IO.FileShare]'ReadWrite, Delete'
    $stream = New-Object System.IO.FileStream($Path, [System.IO.FileMode]::Open, [System.IO.FileAccess]::Read, $share)
    try { return (New-Object System.IO.StreamReader($stream, [System.Text.Encoding]::UTF8, $true)).ReadToEnd() }
    finally { $stream.Dispose() }
}

function Start-PoolChild {
    # Starts the process of one run. The variables of -Environment are set only for the start ($null removes one). Returns Process ($null when it did not start), Job, Watch, StartError.
    param($Run, [hashtable]$Environment, [bool]$UseJob)
    $arguments = @{ FilePath = $Run.FilePath; ArgumentList = $Run.ArgumentList; NoNewWindow = $true; PassThru = $true; RedirectStandardOutput = $Run.OutPath; RedirectStandardError = $Run.ErrPath; ErrorAction = 'Stop' }
    if ([string]$Run.WorkingDirectory -ne '') { $arguments['WorkingDirectory'] = $Run.WorkingDirectory }
    $saved = @{}
    foreach ($name in $Environment.Keys) {
        $saved[$name] = [System.Environment]::GetEnvironmentVariable($name)
        if ($null -eq $Environment[$name]) { Remove-Item -LiteralPath ('env:' + $name) -ErrorAction SilentlyContinue } else { Set-Item -LiteralPath ('env:' + $name) -Value $Environment[$name] }
    }
    $process = $null
    $startError = ''
    $watch = [System.Diagnostics.Stopwatch]::StartNew()
    $handle = $null
    try {
        $process = Start-Process @arguments
        # Windows PowerShell 5.1 keeps no exit code of a process whose handle was not read while it ran, so the handle is read at once, before any other work.
        $handle = $process.Handle
    }
    catch { $startError = $_.Exception.Message }
    finally {
        foreach ($name in $saved.Keys) {
            if ($null -eq $saved[$name]) { Remove-Item -LiteralPath ('env:' + $name) -ErrorAction SilentlyContinue } else { Set-Item -LiteralPath ('env:' + $name) -Value $saved[$name] }
        }
    }
    $job = [System.IntPtr]::Zero
    # A child that ended before the read of its handle has none; it needs no job.
    if ($UseJob -and $null -ne $handle) { $job = [MediaStationTools.ProcessJob]::Create($handle) }
    return [pscustomobject]@{ Process = $process; Job = $job; Watch = $watch; StartError = $startError; Index = 0; Group = ''; LimitMinutes = [double]$Run.LimitMinutes }
}

function Get-RunSeconds {
    # The time of a process that ended, from its own start and end, so that work of the caller between the end and the judging does not count. An end before
    # the start (a process with no end time yet reads as the year 1601) is never used: -Elapsed, the time of the caller's own watch, is the time then.
    param([datetime]$Started, [datetime]$Ended, [double]$Elapsed)
    if ($Ended -ge $Started) { return ($Ended - $Started).TotalSeconds }
    return $Elapsed
}

function Invoke-ProcessPool {
    # Runs the runs of a list, at most -Limit at once, and writes one result for each run to the pipeline, in the order of the list, as soon as that run and all runs
    # before it have ended (a caller that prints in the pipeline prints in a fixed order while the runs go on). A run has FilePath, ArgumentList, OutPath, ErrPath,
    # LimitMinutes and, when needed, WorkingDirectory, Group (two runs of one group never run at once) and Environment (a hashtable of variables of the child).
    # The limit of a run counts from the start of its process; past it the process tree is stopped. In a pool of more than one run each child gets MS_GATE_PARALLEL=1
    # and VITEST_MAX_WORKERS=1, so a gate script and Vitest start no parallel work of their own in it (node --test keeps its own file concurrency).
    # -StartFromEnd starts the last runs of the list first. -OnEnd is called with the result of each run as soon as it ends, out of the order of the list.
    # Result: Index, Started, Ok, Seconds, Code, TimedOut, StartError, LimitMinutes. Seconds is the time of the process, so work of the caller between two
    # results does not count.
    param([object[]]$Runs, [int]$Limit = 1, [switch]$StartFromEnd, [scriptblock]$OnEnd = $null)
    $list = @($Runs)
    if ($list.Count -eq 0) { return }
    $Limit = [Math]::Max(1, $Limit)
    $useJob = Initialize-ProcessJobType
    $waiting = New-Object System.Collections.Generic.List[int]
    for ($i = 0; $i -lt $list.Count; $i++) { $waiting.Add($i) }
    if ($StartFromEnd) { $waiting.Reverse() }
    $live = New-Object System.Collections.Generic.List[object]
    $busy = New-Object 'System.Collections.Generic.HashSet[string]' ([System.StringComparer]::Ordinal)
    $results = New-Object object[] $list.Count
    $next = 0
    try {
        while ($next -lt $list.Count) {
            $at = 0
            while ($live.Count -lt $Limit -and $at -lt $waiting.Count) {
                $index = $waiting[$at]
                $run = $list[$index]
                $group = [string]$run.Group
                if ($group -ne '' -and $busy.Contains($group)) { $at++; continue }
                $waiting.RemoveAt($at)
                $environment = @{}
                if ($list.Count -gt 1) { $environment['MS_GATE_PARALLEL'] = '1'; $environment['VITEST_MAX_WORKERS'] = '1' }
                if ($null -ne $run.Environment) { foreach ($name in $run.Environment.Keys) { $environment[$name] = $run.Environment[$name] } }
                $child = Start-PoolChild -Run $run -Environment $environment -UseJob $useJob
                if ($null -eq $child.Process) {
                    $results[$index] = [pscustomobject]@{ Index = $index; Started = $false; Ok = $false; Seconds = $child.Watch.Elapsed.TotalSeconds; Code = $null; TimedOut = $false; StartError = $child.StartError; LimitMinutes = $child.LimitMinutes }
                    if ($null -ne $OnEnd) { & $OnEnd $results[$index] }
                    continue
                }
                $child.Index = $index
                $child.Group = $group
                if ($group -ne '') { [void]$busy.Add($group) }
                $live.Add($child)
            }
            for ($i = $live.Count - 1; $i -ge 0; $i--) {
                $child = $live[$i]
                $timedOut = $false
                if (-not $child.Process.HasExited) {
                    if ($child.Watch.Elapsed.TotalMinutes -lt $child.LimitMinutes) { continue }
                    $timedOut = $true
                    Stop-OwnTree -RootPid $child.Process.Id -Job $child.Job
                    # With no job object and no list of processes nothing stopped the child yet.
                    if (-not $child.Process.WaitForExit(10000)) {
                        try { $child.Process.Kill() } catch { }
                        [void]$child.Process.WaitForExit(10000)
                    }
                }
                # HasExited can be true before the process ended in full: its end time is then not there yet.
                [void]$child.Process.WaitForExit(10000)
                $child.Watch.Stop()
                $code = if ($timedOut) { -1 } else { $child.Process.ExitCode }
                $ok = (-not $timedOut) -and $null -ne $code -and $code -eq 0
                $seconds = if ($timedOut) { $child.Watch.Elapsed.TotalSeconds } else { Get-RunSeconds -Started $child.Process.StartTime -Ended $child.Process.ExitTime -Elapsed $child.Watch.Elapsed.TotalSeconds }
                $results[$child.Index] = [pscustomobject]@{ Index = $child.Index; Started = $true; Ok = $ok; Seconds = $seconds; Code = $code; TimedOut = $timedOut; StartError = ''; LimitMinutes = $child.LimitMinutes }
                if ($null -ne $OnEnd) { & $OnEnd $results[$child.Index] }
                if ($child.Job -ne [System.IntPtr]::Zero) { [MediaStationTools.ProcessJob]::Close($child.Job) }
                if ($child.Group -ne '') { [void]$busy.Remove($child.Group) }
                $live.RemoveAt($i)
            }
            while ($next -lt $list.Count -and $null -ne $results[$next]) { $results[$next]; $next++ }
            if ($next -lt $list.Count -and $live.Count -gt 0) { [void]$live[0].Process.WaitForExit(50) }
        }
    }
    finally {
        # A caller that stops early (an error in the pipeline) leaves no child of this pool behind, also no descendant of a child that already ended.
        foreach ($child in $live) {
            if (-not $child.Process.HasExited) { Stop-OwnTree -RootPid $child.Process.Id -Job $child.Job }
            if ($child.Job -ne [System.IntPtr]::Zero) {
                [MediaStationTools.ProcessJob]::Terminate($child.Job)
                [MediaStationTools.ProcessJob]::Close($child.Job)
            }
        }
    }
}

function Invoke-TimedChild {
    # One child process with its output in files of its own and a time limit: the pool with one run. Returns Started, Ok, Seconds, Code, TimedOut, StartError, LimitMinutes.
    param([string]$FilePath, [string]$ArgumentList, [string]$WorkingDirectory, [string]$OutPath, [string]$ErrPath, [double]$LimitMinutes)
    $run = [pscustomobject]@{ FilePath = $FilePath; ArgumentList = $ArgumentList; WorkingDirectory = $WorkingDirectory; OutPath = $OutPath; ErrPath = $ErrPath; LimitMinutes = $LimitMinutes; Group = ''; Environment = $null }
    return @(Invoke-ProcessPool -Runs @($run))[0]
}
