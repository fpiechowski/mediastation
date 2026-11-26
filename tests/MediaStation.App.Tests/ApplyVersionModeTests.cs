using System.IO;
using System.Threading;
using MediaStation.App.Supervise;
using MediaStation.Core.Cli;
using MediaStation.Core.Logging;
using MediaStation.Core.Supervise;
using MediaStation.Core.Tests;

namespace MediaStation.App.Tests;

/// <summary>The author's <c>--apply-version</c> (AD-17, ticket 11.11): target check, request file and the wait for the child, in a temporary folder.</summary>
public sealed class ApplyVersionModeTests : IDisposable
{
    private readonly string _staging = Path.Combine(Path.GetTempPath(), "ms-mode-" + Guid.NewGuid().ToString("N"), "staging");
    private readonly RecordingLog _log = new();
    private string RequestFile => Path.Combine(_staging, ApplyVersionRequest.FileName);

    private static readonly InstallContext Install = new(@"C:\i", "1.0.0", "T");

    public void Dispose()
    {
        var root = Path.GetDirectoryName(_staging)!;
        if (Directory.Exists(root))
        {
            Directory.Delete(root, recursive: true);
        }
    }

    private ApplyVersionRunner Runner(InstallContext? install, Func<string, bool>? exists = null, TimeSpan? timeout = null) =>
        new(install, _staging, exists ?? (_ => true), TimeProvider.System, _log, timeout ?? TimeSpan.FromSeconds(10), TimeSpan.FromMilliseconds(20));

    [Fact]
    public async Task A_rejected_target_is_an_error_exit_16_and_no_file()
    {
        var code = await Runner(Install, exists: _ => false).RunAsync(@"C:\i\9.9.9", TestContext.Current.CancellationToken);

        Assert.Equal((int)ExitCode.ApplyVersionFailed, code);
        Assert.False(File.Exists(RequestFile));
        var entry = Assert.Single(_log.Entries);
        Assert.Equal("applyVersionRejected", entry.Msg);
        Assert.Equal("applyVersion", entry.Src);
        Assert.Equal(LogLevel.Error, entry.Level);
        Assert.Equal(@"C:\i\9.9.9", entry.Data!["path"]);
        Assert.Equal("noExe", entry.Data["reason"]);
    }

    [Fact]
    public async Task An_exe_without_install_json_is_rejected_as_not_installed()
    {
        var code = await Runner(null).RunAsync(@"C:\i\1.0.1", TestContext.Current.CancellationToken);

        Assert.Equal((int)ExitCode.ApplyVersionFailed, code);
        Assert.Equal("notInstalled", Assert.Single(_log.Entries).Data!["reason"]);
    }

    [Fact]
    public async Task The_current_version_is_not_rejected_here_because_the_author_may_run_the_exe_of_any_version()
    {
        var run = Runner(Install, timeout: TimeSpan.FromMilliseconds(200)).RunAsync(@"C:\i\1.0.0", TestContext.Current.CancellationToken);

        Assert.Equal((int)ExitCode.ApplyVersionFailed, await run);
        Assert.Equal("applyVersionUndelivered", Assert.Single(_log.Entries).Msg);
    }

    [Fact]
    public async Task With_no_receiver_the_file_is_removed_after_the_timeout_and_the_exit_is_16()
    {
        var code = await Runner(Install, timeout: TimeSpan.FromMilliseconds(300)).RunAsync(@"C:\i\1.0.1", TestContext.Current.CancellationToken);

        Assert.Equal((int)ExitCode.ApplyVersionFailed, code);
        Assert.False(File.Exists(RequestFile));
        var entry = Assert.Single(_log.Entries);
        Assert.Equal("applyVersionUndelivered", entry.Msg);
        Assert.Equal(LogLevel.Error, entry.Level);
        Assert.Equal("1.0.1", entry.Data!["version"]);
    }

    [Fact]
    public async Task A_receiver_that_takes_the_file_gives_exit_0_and_a_delivered_entry()
    {
        var run = Runner(Install).RunAsync(@"C:/i/1.0.1\", TestContext.Current.CancellationToken);
        var deadline = DateTime.UtcNow + TimeSpan.FromSeconds(10);
        while (!File.Exists(RequestFile))
        {
            Assert.True(DateTime.UtcNow < deadline, "the request file never appeared");
            await Task.Delay(10, TestContext.Current.CancellationToken);
        }

        var request = ApplyVersionRequest.Parse(File.ReadAllText(RequestFile));
        Assert.Equal(@"C:\i\1.0.1", Assert.IsType<RequestParse<string>.Parsed>(request).Value);
        File.Delete(RequestFile);

        Assert.Equal(0, await run);
        var entry = Assert.Single(_log.Entries);
        Assert.Equal("applyVersionDelivered", entry.Msg);
        Assert.Equal(LogLevel.Info, entry.Level);
        Assert.Equal("1.0.1", entry.Data!["version"]);
    }

    [Fact]
    public async Task A_staging_path_that_is_a_file_is_a_rejection_with_a_write_reason()
    {
        Directory.CreateDirectory(Path.GetDirectoryName(_staging)!);
        File.WriteAllText(_staging, "in the way");

        var code = await Runner(Install).RunAsync(@"C:\i\1.0.1", TestContext.Current.CancellationToken);

        Assert.Equal((int)ExitCode.ApplyVersionFailed, code);
        Assert.Equal("writeFailed", Assert.Single(_log.Entries).Data!["reason"]);
    }
}
