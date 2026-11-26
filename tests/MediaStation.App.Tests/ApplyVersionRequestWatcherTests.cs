using System.IO;
using System.Threading;
using MediaStation.App.Supervise;
using MediaStation.Core.Contracts;
using MediaStation.Core.Supervise;
using MediaStation.Core.Tests;

namespace MediaStation.App.Tests;

/// <summary>The child's watcher of <c>apply-version.request.json</c> (ticket 11.11) over a temporary staging folder.</summary>
public sealed class ApplyVersionRequestWatcherTests : IDisposable
{
    private readonly string _staging = Path.Combine(Path.GetTempPath(), "ms-watch-" + Guid.NewGuid().ToString("N"), "staging");
    private readonly RecordingLog _log = new();
    private readonly List<IOrchestratorMessage> _posted = [];
    private string RequestFile => Path.Combine(_staging, ApplyVersionRequest.FileName);

    public void Dispose()
    {
        var root = Path.GetDirectoryName(_staging)!;
        if (Directory.Exists(root))
        {
            Directory.Delete(root, recursive: true);
        }
    }

    private ApplyVersionRequestWatcher Watcher()
    {
        var watcher = new ApplyVersionRequestWatcher(_staging, message =>
        {
            lock (_posted)
            {
                _posted.Add(message);
            }
        }, _log);
        watcher.Start();
        return watcher;
    }

    private static void Wait(Func<bool> condition)
    {
        var deadline = DateTime.UtcNow + TimeSpan.FromSeconds(10);
        while (!condition())
        {
            Assert.True(DateTime.UtcNow < deadline, "timed out waiting for the watcher");
            Thread.Sleep(10);
        }
    }

    [Fact]
    public void A_request_file_is_taken_deleted_and_posted()
    {
        using var watcher = Watcher();

        File.WriteAllText(RequestFile, ApplyVersionRequest.Serialize(@"C:\i\1.0.1"));

        Wait(() => _posted.Count == 1);
        Assert.Equal(new ApplyVersionRequested(@"C:\i\1.0.1"), _posted[0]);
        Wait(() => !File.Exists(RequestFile));
        var entry = Assert.Single(_log.Entries.Where(e => e.Msg == "applyVersionRequested"));
        Assert.Equal(@"C:\i\1.0.1", entry.Data!["path"]);
        Assert.Equal("update", entry.Src);
    }

    [Fact]
    public void A_file_that_arrives_by_rename_is_taken_too()
    {
        using var watcher = Watcher();
        var temp = RequestFile + ".tmp";

        File.WriteAllText(temp, ApplyVersionRequest.Serialize(@"C:\i\1.0.2"));
        File.Move(temp, RequestFile);

        Wait(() => _posted.Count == 1);
        Assert.Equal(new ApplyVersionRequested(@"C:\i\1.0.2"), _posted[0]);
    }

    [Fact]
    public void A_file_that_is_not_a_request_is_deleted_and_warned_about_and_posts_nothing()
    {
        using var watcher = Watcher();

        File.WriteAllText(RequestFile, "{ not json");

        Wait(() => _log.Entries.Any(e => e.Msg == "applyVersionRequestInvalid"));
        Wait(() => !File.Exists(RequestFile));
        Assert.Empty(_posted);
        var entry = _log.Entries.Single(e => e.Msg == "applyVersionRequestInvalid");
        Assert.Equal(MediaStation.Core.Logging.LogLevel.Warn, entry.Level);
        Assert.Equal("notJson", entry.Data!["reason"]);
    }

    [Fact]
    public void A_file_that_was_there_before_the_start_is_discarded_never_applied()
    {
        Directory.CreateDirectory(_staging);
        File.WriteAllText(RequestFile, ApplyVersionRequest.Serialize(@"C:\i\1.0.1"));

        using var watcher = Watcher();

        Assert.False(File.Exists(RequestFile));
        Assert.Empty(_posted);
        Assert.Contains(_log.Entries, e => e.Msg == "applyVersionRequestDiscarded");
    }

    [Fact]
    public void Other_files_in_the_staging_folder_are_ignored()
    {
        using var watcher = Watcher();
        var other = Path.Combine(_staging, "handoff-1.json");

        File.WriteAllText(other, ApplyVersionRequest.Serialize(@"C:\i\1.0.1"));
        Thread.Sleep(300);

        Assert.True(File.Exists(other));
        Assert.Empty(_posted);
    }

    [Fact]
    public void Two_requests_in_a_row_are_both_posted()
    {
        using var watcher = Watcher();

        File.WriteAllText(RequestFile, ApplyVersionRequest.Serialize(@"C:\i\1.0.1"));
        Wait(() => _posted.Count == 1 && !File.Exists(RequestFile));
        File.WriteAllText(RequestFile, ApplyVersionRequest.Serialize(@"C:\i\1.0.2"));

        Wait(() => _posted.Count == 2);
        Assert.Equal(new ApplyVersionRequested(@"C:\i\1.0.2"), _posted[1]);
    }

    [Fact]
    public void After_dispose_a_new_file_is_left_alone()
    {
        var watcher = Watcher();
        watcher.Dispose();

        File.WriteAllText(RequestFile, ApplyVersionRequest.Serialize(@"C:\i\1.0.1"));
        Thread.Sleep(300);

        Assert.True(File.Exists(RequestFile));
        Assert.Empty(_posted);
    }
}
