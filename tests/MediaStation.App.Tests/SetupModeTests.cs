using System.IO;
using MediaStation.App.Setup;
using MediaStation.Core.Cli;
using MediaStation.Core.Install;
using MediaStation.Core.Supervise;

namespace MediaStation.App.Tests;

/// <summary>
/// Ticket 6.2 (AD-32): the dispatch of the setup modes. Each case ends before the mode reaches the account of the user, and <c>--shutdown</c> gets
/// fake processes and its own event.
/// </summary>
public sealed class SetupModeTests
{
    private static DataRootResolution Unreadable() => throw new IOException("install.json cannot be read");

    [Theory]
    [InlineData("--register", "--force")]
    [InlineData("--shutdown", "x")]
    [InlineData("--launch", "x")]
    public void Wrong_arguments_end_with_code_2(params string[] args)
    {
        Assert.Equal((int)ExitCode.InvalidArguments, SetupMode.Run(CliArgs.Parse(args), @"C:\none\1.0.0\", "1.0.0", Unreadable));
    }

    [Theory]
    [InlineData("--shutdown", (int)ExitCode.ShutdownFailed)]
    [InlineData("--launch", 1)]
    public void An_unexpected_error_gives_the_code_of_the_mode(string flag, int code)
    {
        Assert.Equal(code, SetupMode.Run(CliArgs.Parse([flag]), @"C:\none\1.0.0\", "1.0.0", Unreadable));
    }

    // A bad install.json must not keep the processes alive, and the install folder is the one above the folder of the exe.
    [Theory]
    [InlineData("")]
    [InlineData(@"\")]
    public void Shutdown_looks_at_the_folder_above_the_program_also_with_a_bad_install_json(string end)
    {
        var root = Path.Combine(Path.GetTempPath(), "ms-setup-mode-" + Guid.NewGuid().ToString("N"));
        var processes = new ScanOnly();

        var code = SetupMode.Shutdown(
            Path.Combine(root, "1.2.0") + end,
            () => new DataRootResolution.Invalid("install.json is not valid JSON"),
            processes,
            $@"Local\MediaStation.Test.Shutdown.{Guid.NewGuid():N}");

        Assert.Equal(ExitCode.Ok, code);
        Assert.Equal([root], processes.Scanned);
    }

    [Fact]
    public void Shutdown_writes_its_log_in_the_data_root()
    {
        var root = Directory.CreateTempSubdirectory("ms-setup-mode-").FullName;
        try
        {
            var code = SetupMode.Shutdown(
                Path.Combine(root, "app", "1.2.0"),
                () => new DataRootResolution.Resolved(Path.Combine(root, "data"), Install: null),
                new ScanOnly(),
                $@"Local\MediaStation.Test.Shutdown.{Guid.NewGuid():N}");

            Assert.Equal(ExitCode.Ok, code);
            var file = Assert.Single(Directory.GetFiles(Path.Combine(root, "data", "logs")));
            Assert.Contains("shutdownNothingToDo", File.ReadAllText(file));
        }
        finally
        {
            Directory.Delete(root, recursive: true);
        }
    }

    // The product calls this on the WPF thread and blocks it: a continuation that needs that thread would never run.
    [Fact]
    public void Shutdown_ends_on_a_thread_whose_context_is_blocked()
    {
        ExitCode? code = null;
        var thread = new Thread(() =>
        {
            SynchronizationContext.SetSynchronizationContext(new NeverRuns());
            code = SetupMode.Shutdown(
                @"C:\none\1.2.0",
                () => new DataRootResolution.Invalid("install.json is not valid JSON"),
                new RunsUntilTheKill(),
                $@"Local\MediaStation.Test.Shutdown.{Guid.NewGuid():N}");
        }) { IsBackground = true };
        thread.Start();

        Assert.True(thread.Join(TimeSpan.FromSeconds(30)), "--shutdown waits for its own thread");
        Assert.Equal(ExitCode.Ok, code);
    }

    // Read only: the folders, the registry root and the user that --register and the repair after an update work on.
    [Fact]
    public void The_account_is_the_one_of_the_user()
    {
        var account = SetupMode.Account();

        Assert.Equal(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), account.LocalApplicationData);
        Assert.EndsWith(@"\Start Menu\Programs", account.ProgramsFolder, StringComparison.OrdinalIgnoreCase);
        Assert.Equal("HKEY_CURRENT_USER", account.UserRegistry.Name);
        Assert.Equal($@"{Environment.UserDomainName}\{Environment.UserName}", account.UserId, ignoreCase: true);
    }

    private sealed class NeverRuns : SynchronizationContext
    {
        public override void Post(SendOrPostCallback d, object? state)
        {
        }
    }

    /// <summary>One process that is still in the list for two looks after its kill, so the mode has to wait.</summary>
    private sealed class RunsUntilTheKill : IInstallProcesses
    {
        private int _looksLeft = int.MaxValue;

        public ProcessScan Scan(string installRoot) =>
            new(_looksLeft-- > 0 ? [new OwnProcess(1, DateTimeOffset.UnixEpoch, @"C:\none\1.2.0\MediaStation.exe")] : [], []);

        public IReadOnlySet<int> Supervisors(IReadOnlyList<OwnProcess> processes) => new HashSet<int>();

        public void Kill(string installRoot, OwnProcess process) => _looksLeft = 2;
    }

    private sealed class ScanOnly : IInstallProcesses
    {
        public List<string> Scanned { get; } = [];

        public ProcessScan Scan(string installRoot)
        {
            Scanned.Add(installRoot);
            return new ProcessScan([], []);
        }

        public IReadOnlySet<int> Supervisors(IReadOnlyList<OwnProcess> processes) => throw new InvalidOperationException("No own process.");

        public void Kill(string installRoot, OwnProcess process) => throw new InvalidOperationException("No own process.");
    }
}
