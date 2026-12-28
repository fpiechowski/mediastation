using System.IO;
using System.Text;
using MediaStation.App.Supervise;
using MediaStation.Core.Cli;
using MediaStation.Core.Logging;
using MediaStation.Core.Supervise;

namespace MediaStation.App.Tests;

/// <summary>
/// A supervisor with the real code of <see cref="SupervisorRun"/> and no <c>MediaStation.exe</c> and no window (ticket 5.6, check-install#6): the exe of this
/// test project plays two roles when <see cref="FolderVariable"/> is set, and does nothing else without it. The role starts from the startup hook of the
/// runtime (<c>StartupHook</c>, <c>DOTNET_STARTUP_HOOKS</c> set by the test), before the entry point, so the test runner never starts in that process. A module
/// initializer does not work here: the thread pool threads of the supervisor use types of this module, and they wait until the initializer ends. The supervisor role (no
/// <see cref="SupervisedChild.EnvironmentVariable"/>) runs <see cref="SupervisorRun.RunAsync"/> with the ports of <see cref="SuperviseMode"/>, and
/// starts its child with <see cref="SuperviseMode.ProcessChildLauncher"/>, the launcher of the product itself (ticket 5.9: no copy of its body).
/// The child role (the variable of the supervisor is set) signals readiness like the real child and sleeps. With <see cref="RestartOnceVariable"/> the first
/// child instead signals a config error and ends with <see cref="ExitCode.RestartRequested"/>, as after a choice on the config error screen (AD-24). Two differences from <see cref="SuperviseMode.Start"/>:
/// the end of the session is a <see cref="SessionEndLatch"/> that nothing sets (the real source makes a hidden window of <c>SystemEvents</c>), the shutdown
/// event has a name of the stand-in, and there is no WPF application. Both roles log to JSON Lines files in the folder of the test.
/// </summary>
internal static class SupervisorStandIn
{
    /// <summary>The folder of the test. A process that has it set plays a role; the test sets it only in the environment of the supervisor it starts, never in its own.</summary>
    public const string FolderVariable = "MEDIASTATION_TEST_SUPERVISOR_STANDIN";

    /// <summary>Set to any value: the first child of the folder ends with <see cref="ExitCode.RestartRequested"/>; the next one is ready.</summary>
    public const string RestartOnceVariable = "MEDIASTATION_TEST_SUPERVISOR_RESTART_ONCE";

    public const string SupervisorLogFile = "supervisor.jsonl";

    public const string ChildLogFile = "child.jsonl";

    /// <summary>The variable of the runtime that lists the startup hook assemblies (the full path of this test assembly).</summary>
    public const string StartupHooksVariable = "DOTNET_STARTUP_HOOKS";

    /// <summary>A process of a role ends by itself after this time, so a test that crashes does not leave a process that runs for ever.</summary>
    private static readonly TimeSpan Guard = TimeSpan.FromMinutes(10);

    /// <summary>Plays the role the environment asks for and ends the process with its exit code; without <see cref="FolderVariable"/> it does nothing.</summary>
    internal static void Start()
    {
        var folder = Environment.GetEnvironmentVariable(FolderVariable);
        if (string.IsNullOrEmpty(folder))
        {
            return;
        }

        var supervised = SupervisedChild.IsSupervised(Environment.GetEnvironmentVariable(SupervisedChild.EnvironmentVariable));
        Environment.Exit(supervised ? RunChild(folder) : RunSupervisor(folder));
    }

    private static int RunSupervisor(string folder)
    {
        using var guard = new CancellationTokenSource(Guard);
        var log = new JsonLinesLog(TimeProvider.System, new FileSink(Path.Combine(folder, SupervisorLogFile)));
        var exePath = Environment.ProcessPath ?? string.Empty;
        var workingDirectory = AppContext.BaseDirectory;
        var supervisorPid = Environment.ProcessId;
        try
        {
            using var readiness = new NamedReadinessEvent(supervisorPid);
            using var configBlocked = new NamedReadinessEvent(SupervisedChild.ConfigBlockedEventName(supervisorPid));
            // A shutdown event of the test's own: the event of the product would end this stand-in at a real `--shutdown`, and the reverse.
            using var shutdown = new NamedReadinessEvent($@"Local\MediaStation.Test.Shutdown.{supervisorPid}");
            var ports = new SupervisorPorts(
                new SuperviseMode.ProcessChildLauncher(supervisorPid),
                readiness,
                new SupervisorHandoffPlatform(Path.Combine(folder, "staging")),
                new RejectedVersionsFile(Path.Combine(folder, "rejected.json")),
                new VersionFolderStore(null),
                new ProbationFileStore(Path.Combine(folder, "probation.json")),
                configBlocked,
                new ConfigFolderStamp(Path.Combine(folder, "config")),
                shutdown,
                new SessionEndLatch());
            var context = new SupervisorContext(exePath, workingDirectory, supervisorPid, null, null);
            return SupervisorRun.RunAsync(ports, log, TimeProvider.System, context, guard.Token).GetAwaiter().GetResult();
        }
        catch (OperationCanceledException)
        {
            return 1;
        }
        catch (Exception ex)
        {
            log.Error(SupervisorRun.Src, "superviseFailed", ex);
            return 1;
        }
    }

    private static int RunChild(string folder)
    {
        var log = new JsonLinesLog(TimeProvider.System, new FileSink(Path.Combine(folder, ChildLogFile)));
        var supervisorPid = SupervisedChild.SupervisorPid(Environment.GetEnvironmentVariable(SupervisedChild.EnvironmentVariable));
        var signal = new ReadinessSignal(supervisorPid, ReadinessSignal.OpenNamedEvent, log);
        var restarted = Path.Combine(folder, "restarted");
        if (!string.IsNullOrEmpty(Environment.GetEnvironmentVariable(RestartOnceVariable)) && !File.Exists(restarted))
        {
            File.WriteAllText(restarted, string.Empty);
            signal.SignalConfigBlocked();
            return (int)ExitCode.RestartRequested;
        }

        signal.Signal();
        Thread.Sleep(Guard);
        return 0;
    }

    /// <summary>Appends every line to one file; the test reads the file while the process writes it.</summary>
    private sealed class FileSink(string path) : ILogLineSink
    {
        public void Append(string fileName, string line)
        {
            try
            {
                using var stream = new FileStream(path, FileMode.Append, FileAccess.Write, FileShare.ReadWrite);
                using var writer = new StreamWriter(stream, new UTF8Encoding(encoderShouldEmitUTF8Identifier: false));
                writer.WriteLine(line);
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
            {
                // The port does not throw on a failed write.
            }
        }
    }
}
