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
