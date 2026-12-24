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

        // The whole blocks, so a moved call or a turned condition fails.
        Assert.Matches(@"if \(readiness\.Signal\(\)\)\s*\{\s*afterReadiness\?\.Invoke\(\);\s*\}\s*else\s*\{\s*log\.Warn\(ConfigLoader\.Src, ""preferencesWritesHeld""\);\s*\}", source);
        Assert.Matches(@"afterReadiness = \(\) =>\s*\{\s*preferences\.OpenWrites\(\);\s*loop\.Post\(new ReadinessReported\(\)\);\s*\};", source);
        Assert.Single(source.Split("OpenWrites()")[1..]);
        Assert.Contains("OnHomeScreen, readiness.SignalConfigBlocked", source, StringComparison.Ordinal);
    }

    [Fact]
    public void The_check_and_calibration_modes_do_not_touch_the_writer_or_the_choices()
    {
        var check = Source("src/MediaStation.App/Config/CheckConfigMode.cs");

        Assert.DoesNotContain("PreferencesStore", check, StringComparison.Ordinal);
        Assert.DoesNotContain("LastGoodCopy", check, StringComparison.Ordinal);
        Assert.Contains("LoadConfig(log, readPreferences: false)", Source("src/MediaStation.App/CompositionRoot.cs"), StringComparison.Ordinal);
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
