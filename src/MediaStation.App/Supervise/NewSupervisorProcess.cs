using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.Win32.SafeHandles;
using MediaStation.Core.Supervise;
using Windows.Win32;
using Windows.Win32.Foundation;
using Windows.Win32.System.Threading;

namespace MediaStation.App.Supervise;

/// <summary>
/// What <c>CreateProcess</c> gets to start the new supervisor (AD-17, ticket 14.2, DW-356): the data of the start, with no Win32 call in it, so a test can read it.
/// <paramref name="CommandLine"/> holds the exe as its first token and the arguments after it, quoted as <see cref="System.Diagnostics.ProcessStartInfo.ArgumentList"/> quotes them.
/// </summary>
public sealed record SupervisorStartSpec(
    string ExePath,
    string CommandLine,
    string WorkingDirectory,
    uint CreationFlags,
    bool InheritHandles,
    IReadOnlyDictionary<string, string> Environment,
    bool Breakaway);

/// <summary>The pure part of the start of the new supervisor: the command line, the flags and the environment block.</summary>
public static class SupervisorStart
{
    /// <summary><c>CREATE_BREAKAWAY_FROM_JOB</c>: the process does not belong to the job of the task instance, so the end of the instance does not end it.</summary>
    public const uint CreateBreakawayFromJob = 0x01000000;

    /// <summary><c>CREATE_UNICODE_ENVIRONMENT</c>: the environment block is UTF-16.</summary>
    public const uint CreateUnicodeEnvironment = 0x00000400;

    /// <summary><c>ERROR_ACCESS_DENIED</c>: what <c>CreateProcess</c> says when the job does not allow a breakaway.</summary>
    public const int ErrorAccessDenied = 5;

    /// <summary>
    /// The data of the start: the exe of the new version in its folder, the arguments as a list, no inherited handles and an environment without the supervisor
    /// variable (a supervisor is nobody's child). <paramref name="breakaway"/> adds <see cref="CreateBreakawayFromJob"/>.
    /// </summary>
    public static SupervisorStartSpec CreateSpec(
        string exePath,
        string workingDirectory,
        IReadOnlyList<string> arguments,
        IEnumerable<KeyValuePair<string, string>> environment,
        bool breakaway)
    {
        ArgumentException.ThrowIfNullOrEmpty(exePath);
        ArgumentNullException.ThrowIfNull(arguments);
        ArgumentNullException.ThrowIfNull(environment);

        var commandLine = new StringBuilder();
        AppendArgument(commandLine, exePath);
        foreach (var argument in arguments)
        {
            AppendArgument(commandLine, argument);
        }

        var variables = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        foreach (var (name, value) in environment)
        {
            if (!string.Equals(name, SupervisedChild.EnvironmentVariable, StringComparison.OrdinalIgnoreCase))
            {
                variables[name] = value;
            }
        }

        var flags = CreateUnicodeEnvironment | (breakaway ? CreateBreakawayFromJob : 0u);
        return new SupervisorStartSpec(exePath, commandLine.ToString(), workingDirectory, flags, InheritHandles: false, variables, breakaway);
    }

    /// <summary>The environment block of <c>CreateProcess</c>: <c>name=value</c> entries, sorted by name as the documentation asks, each ended by a NUL, and one more NUL at the end.</summary>
    public static string EnvironmentBlock(IReadOnlyDictionary<string, string> environment)
    {
        var block = new StringBuilder();
        foreach (var (name, value) in environment.OrderBy(pair => pair.Key, StringComparer.OrdinalIgnoreCase))
        {
            block.Append(name).Append('=').Append(value).Append('\0');
        }

        if (block.Length == 0)
        {
            block.Append('\0');
        }

        return block.Append('\0').ToString();
    }

    /// <summary>Adds one argument the way .NET does for <c>ArgumentList</c>: quotes when it is empty or has white space or a quote, and doubles the backslashes before a quote and at the end.</summary>
    private static void AppendArgument(StringBuilder builder, string argument)
    {
        if (builder.Length != 0)
        {
            builder.Append(' ');
        }

        if (argument.Length != 0 && !argument.Any(c => char.IsWhiteSpace(c) || c == '"'))
        {
            builder.Append(argument);
            return;
        }

        builder.Append('"');
        var index = 0;
        while (index < argument.Length)
        {
            var c = argument[index++];
            if (c == '\\')
            {
                var backslashes = 1;
                while (index < argument.Length && argument[index] == '\\')
                {
                    index++;
                    backslashes++;
                }

                if (index == argument.Length)
                {
                    builder.Append('\\', backslashes * 2);
                }
                else if (argument[index] == '"')
                {
                    builder.Append('\\', (backslashes * 2) + 1).Append('"');
                    index++;
                }
                else
                {
                    builder.Append('\\', backslashes);
                }
            }
            else if (c == '"')
            {
                builder.Append('\\').Append('"');
            }
            else
            {
                builder.Append(c);
            }
        }

        builder.Append('"');
    }

    /// <summary>
    /// Starts the process of <paramref name="spec"/> with <c>CreateProcess</c> and keeps the process handle (<c>Process.GetProcessById</c> would not do: the process may be gone).
    /// </summary>
    /// <exception cref="Win32Exception">The start failed; <see cref="Win32Exception.NativeErrorCode"/> is the Win32 error (5 when the job refuses the breakaway).</exception>
    public static INewSupervisor Start(SupervisorStartSpec spec)
    {
        ArgumentNullException.ThrowIfNull(spec);
        return NewSupervisorProcess.Start(spec);
    }

    /// <summary>The environment of this process as a list, for <see cref="CreateSpec"/>.</summary>
    public static IReadOnlyList<KeyValuePair<string, string>> CurrentEnvironment() =>
        System.Environment.GetEnvironmentVariables()
            .Cast<System.Collections.DictionaryEntry>()
            .Select(entry => new KeyValuePair<string, string>((string)entry.Key, (string?)entry.Value ?? string.Empty))
            .ToArray();
}

/// <summary>The new supervisor as a process handle from <c>CreateProcess</c> (AD-17, ticket 14.2). Closing the handle does not end the process.</summary>
internal sealed class NewSupervisorProcess : INewSupervisor
{
    private readonly SafeProcessHandle _process;
    private readonly ProcessWaitHandle _wait;

    private NewSupervisorProcess(SafeProcessHandle process, int id, bool breakaway)
    {
        _process = process;
        _wait = new ProcessWaitHandle(process);
        Id = id;
        Breakaway = breakaway;
    }

    public int Id { get; }

    public bool Breakaway { get; }

    public int? BreakawayRefusedError => null;

    public bool HasExited => _wait.WaitOne(0);

    public int ExitCode
    {
        get
        {
            if (!PInvoke.GetExitCodeProcess(_process, out var code))
            {
                throw new Win32Exception(Marshal.GetLastWin32Error());
            }

            return unchecked((int)code);
        }
    }

    public async Task<int> WaitForExitAsync(CancellationToken cancellationToken)
    {
        var completion = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var registration = ThreadPool.RegisterWaitForSingleObject(
            _wait,
            static (state, _) => ((TaskCompletionSource)state!).TrySetResult(),
            completion,
            Timeout.Infinite,
            executeOnlyOnce: true);
        try
        {
            using (cancellationToken.Register(() => completion.TrySetCanceled(cancellationToken)))
            {
                await completion.Task.ConfigureAwait(false);
            }
        }
        finally
        {
            registration.Unregister(null);
        }

        return ExitCode;
    }

    // The process only: the new supervisor has no child yet, because it never proved it was alive.
    public void Kill()
    {
        if (!PInvoke.TerminateProcess(_process, 1))
        {
            throw new Win32Exception(Marshal.GetLastWin32Error());
        }
    }

    public void Dispose()
    {
        _wait.Dispose();
        _process.Dispose();
    }

    public static unsafe INewSupervisor Start(SupervisorStartSpec spec)
    {
        var commandLine = (spec.CommandLine + '\0').ToCharArray();
        var environment = SupervisorStart.EnvironmentBlock(spec.Environment);
        var startup = new STARTUPINFOW { cb = (uint)sizeof(STARTUPINFOW) };
        PROCESS_INFORMATION info;
        bool started;
        fixed (char* environmentPointer = environment)
        {
            Span<char> commandLineSpan = commandLine;
            started = PInvoke.CreateProcess(
                spec.ExePath,
                ref commandLineSpan,
                lpProcessAttributes: null,
                lpThreadAttributes: null,
                bInheritHandles: spec.InheritHandles,
                (PROCESS_CREATION_FLAGS)spec.CreationFlags,
                environmentPointer,
                spec.WorkingDirectory,
                in startup,
                out info);
        }

        if (!started)
        {
            throw new Win32Exception(Marshal.GetLastWin32Error());
        }

        PInvoke.CloseHandle(info.hThread);
        return new NewSupervisorProcess(new SafeProcessHandle(info.hProcess, ownsHandle: true), checked((int)info.dwProcessId), spec.Breakaway);
    }

    /// <summary>A wait handle on the process handle that does not own it, so the registered waits and the process handle close apart.</summary>
    private sealed class ProcessWaitHandle : WaitHandle
    {
        public ProcessWaitHandle(SafeProcessHandle process)
        {
            SafeWaitHandle = new SafeWaitHandle(process.DangerousGetHandle(), ownsHandle: false);
        }
    }
}
