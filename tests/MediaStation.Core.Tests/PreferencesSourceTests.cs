namespace MediaStation.Core.Tests;

/// <summary>Ticket 1.1: what only the source can show, because the composition root and the flush to disk have no seam.</summary>
public class PreferencesSourceTests
{
    private static string Source(string relative)
    {
        var root = new DirectoryInfo(AppContext.BaseDirectory);
        while (!File.Exists(Path.Combine(root.FullName, "MediaStation.slnx")))
        {
            root = root.Parent!;
        }

        return File.ReadAllText(Path.Combine(root.FullName, relative)).ReplaceLineEndings("\n");
    }

    private static int IndexOf(string source, string part)
    {
        var index = source.IndexOf(part, StringComparison.Ordinal);
        Assert.True(index >= 0, part);
        return index;
    }

    [Fact]
    public void The_atomic_write_flushes_to_disk_before_the_move()
    {
        var source = Source("src/MediaStation.App/Supervise/AtomicFile.cs");

        Assert.Contains("stream.Flush(flushToDisk: true);", source, StringComparison.Ordinal);
        Assert.DoesNotContain("File.WriteAll", source, StringComparison.Ordinal);
    }

    [Fact]
    public void The_writes_open_only_after_the_readiness_signal_and_before_the_readiness_event()
    {
        var source = Source("src/MediaStation.App/CompositionRoot.cs");

        var signal = IndexOf(source, "if (readiness.Signal())");
        var after = IndexOf(source, "afterReadiness?.Invoke();");
        var held = IndexOf(source, "\"preferencesWritesHeld\"");
        var open = IndexOf(source, "preferences.OpenWrites();");
        var reported = IndexOf(source, "loop.Post(new ReadinessReported());");
        Assert.True(signal < after && after < held, "a failed signal must not run the steps");
        Assert.True(open < reported);
        Assert.Single(source.Split("OpenWrites()")[1..]);
        Assert.Contains("OnHomeScreen, readiness.SignalConfigBlocked", source, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("src/MediaStation.App/Calibration")]
    [InlineData("src/MediaStation.App/Smoke")]
    [InlineData("src/MediaStation.App/Supervise")]
    public void Only_the_running_app_has_the_writer(string folder)
    {
        var root = new DirectoryInfo(AppContext.BaseDirectory);
        while (!File.Exists(Path.Combine(root.FullName, "MediaStation.slnx")))
        {
            root = root.Parent!;
        }

        foreach (var file in Directory.EnumerateFiles(Path.Combine(root.FullName, folder), "*.cs"))
        {
            var text = File.ReadAllText(file);
            Assert.DoesNotContain("PreferencesStore", text, StringComparison.Ordinal);
            Assert.DoesNotContain("LastGoodCopy", text, StringComparison.Ordinal);
        }
    }
}
