using MediaStation.Core.Cli;
using MediaStation.Core.Logging;
using MediaStation.Core.Supervise;

namespace MediaStation.Core.Tests;

public class SupervisorRunTests
{
    private const string Exe = @"C:\install\1.2.3\MediaStation.exe";
    private const string Folder = @"C:\install\1.2.3";

    [Theory]
    [InlineData(0)]
    [InlineData((int)ExitCode.ConfigInvalid)]
    [InlineData((int)ExitCode.AlreadyRunning)]
    [InlineData(-532462766)]
    public async Task The_child_exit_code_is_passed_on_unchanged(int childCode)
    {
        var launcher = new FakeLauncher(childCode);

        var code = await SupervisorRun.RunAsync(launcher, new RecordingLog(), Exe, Folder, CancellationToken.None);

        Assert.Equal(childCode, code);
    }

    [Fact]
    public async Task The_child_starts_from_the_given_exe_and_folder()
    {
        var launcher = new FakeLauncher(0);

        await SupervisorRun.RunAsync(launcher, new RecordingLog(), Exe, Folder, CancellationToken.None);

        Assert.Equal((Exe, Folder), Assert.Single(launcher.Starts));
    }

    [Fact]
    public async Task The_log_has_started_then_exited_with_the_pid_and_the_code()
    {
        var log = new RecordingLog();

        await SupervisorRun.RunAsync(new FakeLauncher(6) { Pid = 4242 }, log, Exe, Folder, CancellationToken.None);

        Assert.Equal(["superviseChildStarted", "superviseChildExited"], log.Messages());
        Assert.All(log.Entries, entry => Assert.Equal("supervise", entry.Src));
        Assert.Equal(4242, log.Entries[0].Data!["pid"]);
        Assert.Equal(4242, log.Entries[1].Data!["pid"]);
        Assert.Equal(6, log.Entries[1].Data!["exitCode"]);
    }

    [Fact]
    public async Task A_start_failure_logs_once_and_returns_the_start_failed_code()
    {
        var log = new RecordingLog();
        var launcher = new FakeLauncher(0) { ThrowOnStart = new FileNotFoundException("no exe") };

        var code = await SupervisorRun.RunAsync(launcher, log, Exe, Folder, CancellationToken.None);

        Assert.Equal((int)ExitCode.SuperviseChildStartFailed, code);
        var entry = Assert.Single(log.Entries);
        Assert.Equal("superviseChildStartFailed", entry.Msg);
        Assert.Equal(LogLevel.Error, entry.Level);
        Assert.Single(launcher.Starts);
    }

    [Fact]
    public async Task The_child_is_disposed_after_it_exits()
    {
        var launcher = new FakeLauncher(0);

        await SupervisorRun.RunAsync(launcher, new RecordingLog(), Exe, Folder, CancellationToken.None);

        Assert.True(launcher.Child!.Disposed);
    }

    private sealed class FakeLauncher(int exitCode) : IChildLauncher
    {
        public List<(string Exe, string Folder)> Starts { get; } = [];

        public int Pid { get; init; } = 100;

        public Exception? ThrowOnStart { get; init; }

        public FakeChild? Child { get; private set; }

        public IChildProcess Start(string exePath, string workingDirectory)
        {
            Starts.Add((exePath, workingDirectory));
            if (ThrowOnStart is { } ex)
            {
                throw ex;
            }

            return Child = new FakeChild(Pid, exitCode);
        }
    }

    private sealed class FakeChild(int id, int exitCode) : IChildProcess
    {
        public int Id { get; } = id;

        public bool Disposed { get; private set; }

        public Task<int> WaitForExitAsync(CancellationToken cancellationToken) => Task.FromResult(exitCode);

        public void Dispose() => Disposed = true;
    }
}
