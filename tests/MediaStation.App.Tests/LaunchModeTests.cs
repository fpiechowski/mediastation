using System.IO;
using MediaStation.App.Setup;
using MediaStation.Core.Cli;
using MediaStation.Core.Install;
using MediaStation.Core.Logging;
using MediaStation.Core.Tests;

namespace MediaStation.App.Tests;

/// <summary>Ticket 6.2 (AD-32): <c>--launch</c> runs the task of the installation, on a fake Task Scheduler.</summary>
public sealed class LaunchModeTests
{
    private readonly FakeScheduler _scheduler = new();
    private readonly RecordingLog _log = new();
    private readonly StringWriter _error = new();
    private readonly List<string> _logFolders = [];

    private int Launch(DataRootResolution resolution) => LaunchMode.Run(
        resolution,
        _scheduler.Create,
        folder =>
        {
            _logFolders.Add(folder);
            return _log;
        },
        _error);

    private static DataRootResolution Installed(string? taskName) =>
        new DataRootResolution.Resolved(@"D:\data", new DataRootResolution.InstallInfo(taskName));

    [Theory]
    [InlineData(null, "MediaStation")]
    [InlineData("Stacja", "Stacja")]
    public void It_runs_the_task_of_the_installation_also_with_the_logon_trigger_off(string? inFile, string run)
    {
        var task = FakeDefinition.Installed(new FakeTrigger { Type = FakeDefinition.Logon, Enabled = false });
        _scheduler.Tasks[run] = task;

        Assert.Equal((int)ExitCode.Ok, Launch(Installed(inFile)));

        Assert.Equal([run], _scheduler.Runs);
        Assert.Empty(_scheduler.Registrations);
        Assert.Equal(@"D:\data\logs", Assert.Single(_logFolders));
        Assert.Equal("launched", Assert.Single(_log.Entries).Msg);
    }

    [Fact]
    public void A_task_that_already_runs_is_a_success()
    {
        _scheduler.RunFailure = new System.Runtime.InteropServices.COMException("already running", unchecked((int)0x8004131F));

        Assert.Equal((int)ExitCode.Ok, Launch(Installed(null)));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Without_a_task_or_when_the_run_fails_it_reports_a_failure(bool noTask)
    {
        if (noTask)
        {
            _scheduler.Task = null;
        }
        else
        {
            _scheduler.RunFailure = new UnauthorizedAccessException("denied");
        }

        Assert.Equal(1, Launch(Installed(null)));

        var entry = Assert.Single(_log.Entries);
        Assert.Equal((LogLevel.Error, "launchFailed"), (entry.Level, entry.Msg));
        Assert.NotEmpty(_error.ToString());
    }

    [Fact]
    public void Without_install_json_there_is_nothing_to_launch()
    {
        Assert.Equal(1, Launch(new DataRootResolution.Resolved(@"D:\data")));

        Assert.Equal(0, _scheduler.Connects);
        Assert.Equal("launchFailed", Assert.Single(_log.Entries).Msg);
    }

    [Fact]
    public void A_bad_install_json_gives_its_own_code_and_no_log()
    {
        Assert.Equal((int)ExitCode.InstallInvalid, Launch(new DataRootResolution.Invalid("install.json is not valid JSON")));

        Assert.Equal(0, _scheduler.Connects);
        Assert.Empty(_logFolders);
        Assert.Contains("not valid JSON", _error.ToString());
    }
}
