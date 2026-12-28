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

        // The temporary file is written, flushed and closed in one method, and the move takes its result.
        Assert.Matches(@"stream\.Write\(bytes\);\s*stream\.Flush\(flushToDisk: true\);\s*return temporary;", source);
        Assert.Contains("File.Move(WriteTemporary(path, bytes), path, overwrite: true)", source, StringComparison.Ordinal);
        Assert.DoesNotContain("File.WriteAll", source, StringComparison.Ordinal);
    }

    [Fact]
    public void The_composition_root_gives_the_signal_and_the_steps_to_the_readiness_gate()
    {
        var source = Source("src/MediaStation.App/CompositionRoot.cs");

        // ReadinessGateTests has the behavior; here only the arguments, and that nothing else opens the writes or reports the readiness.
        // The gate reads the probation file of the installed version and never writes it (AD-17, AD-24).
        Assert.Contains("new ReadinessGate(readiness.Signal, _install?.CurrentVersion, new ProbationFileStore(Paths.Probation).Read, log)", source, StringComparison.Ordinal);
        Assert.Contains("readinessGate.OnHomeScreen, readiness.SignalConfigBlocked", source, StringComparison.Ordinal);
        Assert.Matches(@"loop\.Start\(\);\s*readinessGate\.Attach\(\s*preferences\.OpenWrites,\s*loop\.Post,", source);
        Assert.Single(source.Split("OpenWrites")[1..]);
        Assert.DoesNotContain("ReadinessReported", source, StringComparison.Ordinal);
    }

    // Ticket 1.5 (DW-591): File.Replace first moves the old file away, so for a moment there is no preferences.json.
    [Fact]
    public void The_store_never_calls_File_Replace()
    {
        var source = Source("src/MediaStation.App/Config/PreferencesStore.cs");

        Assert.DoesNotContain("File.Replace", source, StringComparison.Ordinal);
        Assert.Contains("File.Move(temporary, _path, overwrite: true)", source, StringComparison.Ordinal);
    }

    [Fact]
    public void The_check_and_calibration_modes_do_not_touch_the_writer_or_the_choices()
    {
        var check = Source("src/MediaStation.App/Config/CheckConfigMode.cs");

        Assert.DoesNotContain("PreferencesStore", check, StringComparison.Ordinal);
        Assert.DoesNotContain("LastGoodCopy", check, StringComparison.Ordinal);
        Assert.Contains("LoadConfig(log, calibration: true)", Source("src/MediaStation.App/CompositionRoot.cs"), StringComparison.Ordinal);
    }

    [Fact]
    public void The_smoke_mode_reads_the_choices()
    {
        var source = Source("src/MediaStation.App/CompositionRoot.cs");

        Assert.Contains("() => LoadConfig(log).Result,", source, StringComparison.Ordinal);
        Assert.Contains("LoadConfig(ILog log, bool checkIcons = false, bool calibration = false)", source, StringComparison.Ordinal);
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
