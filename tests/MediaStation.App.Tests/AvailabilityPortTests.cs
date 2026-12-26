using System.Collections.Concurrent;
using System.IO;
using MediaStation.App.Hosts;
using MediaStation.App.Hosts.Native;
using MediaStation.Core.Config;
using MediaStation.Core.Contracts;
using MediaStation.Core.Logging;
using MediaStation.Core.Tests;

namespace MediaStation.App.Tests;

/// <summary>E02-REQ-19 (ticket 2.5): the port of the availability check, with its own queue and thread (AD-4, AD-31).</summary>
public class AvailabilityPortTests
{
    private static readonly TimeSpan Wait = TimeSpan.FromSeconds(10);

    private readonly RecordingLog _log = new();
    private readonly BlockingCollection<IOrchestratorMessage> _posted = [];

    private AvailabilityPort Port(Func<string?>? findEdge = null, Func<string, string?>? findExe = null) =>
        new(findEdge ?? (() => "msedge.exe"), findExe ?? NativeExe.Find, _posted.Add, _log);

    private static SetAppRegistry Registry(params AppEntry[] entries) => new(1) { Entries = entries };

    private static NativeApp Native(string id, string exe) => new(id, AppCategory.Game, id, id + ".png", exe);

    private AvailabilityRead Next()
    {
        Assert.True(_posted.TryTake(out var message, Wait), "the port posts");
        return Assert.IsType<AvailabilityRead>(message);
    }

    [Fact]
    public void A_check_posts_the_missing_programs_of_the_native_entries_on_the_thread_of_the_port()
    {
        var threads = new ConcurrentQueue<int>();
        var asked = new ConcurrentQueue<string>();
        using var port = Port(
            findExe: exe =>
            {
                threads.Enqueue(Environment.CurrentManagedThreadId);
                asked.Enqueue(exe);
                return exe == "here.exe" ? exe : null;
            });
        port.SetRegistry(Registry(
            new WebApp("netflix", AppCategory.Video, "Netflix", "netflix.png", "netflix", BrowserKind.Edge, 9222),
            Native("here", "here.exe"),
            Native("gone", "gone.exe"),
            new MoonlightApp("pc", AppCategory.Game, "Pc", "pc.png", "192.168.1.10", "Desktop")));

        port.Check(new CheckAvailability(4));

        var read = Next();
        Assert.Equal(4, read.CmdId);
        Assert.False(read.EdgeMissing);
        Assert.Equal(["gone"], read.MissingPrograms);
        Assert.Equal(["here.exe", "gone.exe"], asked);
        Assert.All(threads, thread => Assert.NotEqual(Environment.CurrentManagedThreadId, thread));
    }

    [Fact]
    public void A_check_reads_a_real_file_again_after_it_comes_back()
    {
        var folder = Directory.CreateTempSubdirectory("ms-availability-");
        try
        {
            var exe = Path.Combine(folder.FullName, "program.exe");
            using var port = Port(findEdge: () => null);
            port.SetRegistry(Registry(Native("program", exe)));

            port.Check(new CheckAvailability(1));
            var gone = Next();

            File.WriteAllText(exe, "");
            port.Check(new CheckAvailability(2));
            var back = Next();

            Assert.True(gone.EdgeMissing);
            Assert.Equal(["program"], gone.MissingPrograms);
            Assert.Empty(back.MissingPrograms);
        }
        finally
        {
            folder.Delete(recursive: true);
        }
    }

    [Fact]
    public void A_check_that_throws_posts_nothing_warns_and_the_next_one_works()
    {
        var fail = true;
        using var port = Port(findEdge: () => fail ? throw new UnauthorizedAccessException("denied") : "msedge.exe");

        port.Check(new CheckAvailability(1));
        Assert.True(SpinWait.SpinUntil(() => _log.Entries.Any(entry => entry.Msg == "availabilityCheckFailed"), Wait));
        fail = false;
        port.Check(new CheckAvailability(2));

        Assert.Equal(2, Next().CmdId);
        var warning = Assert.Single(_log.Entries, entry => entry.Msg == "availabilityCheckFailed");
        Assert.Equal(LogLevel.Warn, warning.Level);
    }

    [Fact]
    public void While_one_check_waits_the_next_one_is_left_out()
    {
        using var entered = new ManualResetEventSlim();
        using var release = new ManualResetEventSlim();
        using var port = Port(findEdge: () =>
        {
            entered.Set();
            release.Wait(Wait, TestContext.Current.CancellationToken);
            return "msedge.exe";
        });

        port.Check(new CheckAvailability(1));
        Assert.True(entered.Wait(Wait, TestContext.Current.CancellationToken));
        port.Check(new CheckAvailability(2));
        port.Check(new CheckAvailability(3));
        release.Set();

        Assert.Equal(1, Next().CmdId);
        Assert.Equal(2, Next().CmdId);
        port.Dispose();
        Assert.Empty(_posted);
    }

    [Fact]
    public async Task A_check_that_does_not_answer_does_not_hold_the_exit()
    {
        using var entered = new ManualResetEventSlim();
        using var release = new ManualResetEventSlim();
        var port = Port(findEdge: () =>
        {
            entered.Set();
            release.Wait(TestContext.Current.CancellationToken);
            return "msedge.exe";
        });

        try
        {
            port.Check(new CheckAvailability(1));
            Assert.True(entered.Wait(Wait, TestContext.Current.CancellationToken));

            await Task.Run(port.Dispose, TestContext.Current.CancellationToken).WaitAsync(Wait, TestContext.Current.CancellationToken);

            Assert.False(release.IsSet);
            Assert.Equal(LogLevel.Warn, Assert.Single(_log.Entries, entry => entry.Msg == "availabilityStopTimeout").Level);
        }
        finally
        {
            release.Set();
        }

        // The late answer ends the thread, so the events above are free to go.
        Assert.Equal(1, Next().CmdId);
    }

    [Fact]
    public void A_check_after_the_dispose_does_nothing()
    {
        var port = Port();
        port.Dispose();

        port.Check(new CheckAvailability(1));
        port.Dispose();

        Assert.Empty(_posted);
    }
}
