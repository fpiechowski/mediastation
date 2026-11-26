using System.IO;
using System.Threading;
using MediaStation.App.Supervise;
using MediaStation.Core.Cli;
using MediaStation.Core.Contracts;
using MediaStation.Core.Logging;
using MediaStation.Core.Supervise;
using MediaStation.Core.Tests;

namespace MediaStation.App.Tests;

/// <summary>The executor of <c>ApplyUpdate</c> (AD-17, ticket 11.11) in a temporary directory: no Task Scheduler, no process exit.</summary>
public sealed class ApplyUpdateExecutorTests : IDisposable
{
    private readonly string _staging = Path.Combine(Path.GetTempPath(), "ms-apply-" + Guid.NewGuid().ToString("N"), "staging");
    private readonly RecordingLog _log = new();
    private readonly List<IOrchestratorMessage> _posted = [];
    private readonly List<int> _shutdowns = [];

    private static readonly InstallContext Install = new(@"C:\i", "1.0.0", "T");

    private ApplyUpdateExecutor Executor(InstallContext? install = null, int? supervisorPid = 4242, Func<string, bool>? exists = null, bool noInstall = false) =>
        new(noInstall ? null : install ?? Install, supervisorPid, _staging, exists ?? (_ => true), _posted.Add, _shutdowns.Add, _log);

    public void Dispose()
    {
        var root = Path.GetDirectoryName(_staging)!;
        if (Directory.Exists(root))
        {
            Directory.Delete(root, recursive: true);
        }
    }

    [Fact]
    public void An_accepted_target_leaves_the_version_for_the_supervisor_completes_the_command_and_exits_with_apply_version()
    {
        Executor().Apply(new ApplyUpdate(7, @"C:\i\1.0.1"));

        var file = Path.Combine(_staging, "handoff-4242.json");
        Assert.Equal("""{"schemaVersion":1,"version":"1.0.1"}""", File.ReadAllText(file));
        Assert.Equal([new CommandCompleted(7)], _posted);
        Assert.Equal([(int)ExitCode.ApplyVersion], _shutdowns);
        var entry = Assert.Single(_log.Entries);
        Assert.Equal("applyUpdate", entry.Msg);
        Assert.Equal("update", entry.Src);
        Assert.Equal(7L, entry.Data!["cmdId"]);
        Assert.Equal("1.0.1", entry.Data["version"]);
        Assert.Empty(Directory.GetFiles(_staging, "*.tmp"));
    }

    [Fact]
    public void A_target_that_does_not_exist_is_an_error_with_no_file_and_no_exit()
    {
        Executor(exists: _ => false).Apply(new ApplyUpdate(8, @"C:\i\9.9.9"));

        Assert.False(Directory.Exists(_staging) && Directory.GetFiles(_staging).Length > 0);
        Assert.Equal([new CommandFailed(8, ErrorCode.UpdateApplyRejected)], _posted);
        Assert.Empty(_shutdowns);
        var entry = Assert.Single(_log.Entries);
        Assert.Equal("applyUpdateRejected", entry.Msg);
        Assert.Equal(LogLevel.Error, entry.Level);
        Assert.Equal("noExe", entry.Data!["reason"]);
        Assert.Equal(@"C:\i\9.9.9", entry.Data["path"]);
    }

    [Theory]
    [InlineData(@"C:\j\1.0.1", "notInInstallRoot")]
    [InlineData(@"C:\i\..\i\1.0.1", "notInInstallRoot")]
    [InlineData(@"C:\i\1.0.0", "sameVersion")]
    [InlineData(@"i\1.0.1", "notAbsolute")]
    public void A_target_the_rules_refuse_is_an_error_with_the_reason(string path, string reason)
    {
        Executor().Apply(new ApplyUpdate(9, path));

        Assert.Equal([new CommandFailed(9, ErrorCode.UpdateApplyRejected)], _posted);
        Assert.Empty(_shutdowns);
        Assert.Equal(reason, Assert.Single(_log.Entries).Data!["reason"]);
    }

    [Fact]
    public void Without_a_supervisor_the_command_fails_and_the_process_keeps_running()
    {
        Executor(supervisorPid: null).Apply(new ApplyUpdate(10, @"C:\i\1.0.1"));

        Assert.Equal([new CommandFailed(10, ErrorCode.UpdateApplyRejected)], _posted);
        Assert.Empty(_shutdowns);
        Assert.Equal("notSupervised", Assert.Single(_log.Entries).Data!["reason"]);
        Assert.False(Directory.Exists(_staging));
    }

    [Fact]
    public void Without_install_json_the_command_fails_with_not_installed()
    {
        Executor(noInstall: true).Apply(new ApplyUpdate(11, @"C:\i\1.0.1"));

        Assert.Equal([new CommandFailed(11, ErrorCode.UpdateApplyRejected)], _posted);
        Assert.Empty(_shutdowns);
        Assert.Equal("notInstalled", Assert.Single(_log.Entries).Data!["reason"]);
    }

    [Fact]
    public void Install_json_without_a_task_name_fails_the_command_and_the_process_keeps_running()
    {
        Executor(install: Install with { TaskName = null }).Apply(new ApplyUpdate(13, @"C:\i\1.0.1"));

        Assert.Equal([new CommandFailed(13, ErrorCode.UpdateApplyRejected)], _posted);
        Assert.Empty(_shutdowns);
        Assert.Equal("noTaskName", Assert.Single(_log.Entries).Data!["reason"]);
        Assert.False(Directory.Exists(_staging));
    }

    [Fact]
    public void A_staging_path_that_is_a_file_fails_the_write_and_keeps_the_process_running()
    {
        Directory.CreateDirectory(Path.GetDirectoryName(_staging)!);
        File.WriteAllText(_staging, "in the way");

        Executor().Apply(new ApplyUpdate(12, @"C:\i\1.0.1"));

        Assert.Equal([new CommandFailed(12, ErrorCode.UpdateApplyRejected)], _posted);
        Assert.Empty(_shutdowns);
        var entry = Assert.Single(_log.Entries);
        Assert.Equal("applyUpdateFailed", entry.Msg);
        Assert.Equal("writeFailed", entry.Data!["reason"]);
    }

    [Fact]
    public void A_second_request_replaces_the_file_of_the_first()
    {
        var executor = Executor();

        executor.Apply(new ApplyUpdate(1, @"C:\i\1.0.1"));
        executor.Apply(new ApplyUpdate(2, @"C:\i\1.0.2"));

        Assert.Equal("""{"schemaVersion":1,"version":"1.0.2"}""", File.ReadAllText(Path.Combine(_staging, "handoff-4242.json")));
    }
}
