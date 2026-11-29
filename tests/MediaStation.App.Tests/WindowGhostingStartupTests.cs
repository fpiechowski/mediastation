using System.IO;
using MediaStation.App.Platform.Window;

namespace MediaStation.App.Tests;

/// <summary>
/// Ticket 14.10 (AD-8, AD-15; DW-31): the process turns window ghosting off once, in the main mode, before the composition starts its first window.
/// The seam is tested with a fake port that writes its calls to a list, so no real window opens and the real API is never called.
/// </summary>
public sealed class WindowGhostingStartupTests
{
    private sealed class RecordingGhosting(List<string> calls, bool fails = false) : IWindowGhosting
    {
        public void DisableForProcess()
        {
            calls.Add("disable");
            if (fails)
            {
                throw new InvalidOperationException("ghosting port failed");
            }
        }
    }

    [Fact]
    public void Main_mode_disables_ghosting_once_before_the_start()
    {
        var calls = new List<string>();

        WindowGhostingStartup.Run([], new RecordingGhosting(calls), () => calls.Add("start"));

        Assert.Equal(["disable", "start"], calls);
    }

    [Theory]
    [InlineData("--supervise")]
    [InlineData("--supervise", "--rollback-to", "1.2.3")]
    [InlineData("--version")]
    [InlineData("--calibrate-input")]
    [InlineData("--smoke", "netflix")]
    [InlineData("--apply-version", "C:\\versions\\1.2.3")]
    [InlineData("--bogus")]
    public void Other_modes_and_invalid_arguments_start_without_touching_ghosting(params string[] args)
    {
        var calls = new List<string>();

        WindowGhostingStartup.Run(args, new RecordingGhosting(calls), () => calls.Add("start"));

        Assert.Equal(["start"], calls);
    }

    [Fact]
    public void A_port_that_throws_does_not_stop_the_start()
    {
        var calls = new List<string>();

        WindowGhostingStartup.Run([], new RecordingGhosting(calls, fails: true), () => calls.Add("start"));

        Assert.Equal(["disable", "start"], calls);
    }

    [Fact]
    public void A_start_that_throws_is_not_swallowed()
    {
        var calls = new List<string>();

        Assert.Throws<InvalidOperationException>(() =>
            WindowGhostingStartup.Run([], new RecordingGhosting(calls), () => throw new InvalidOperationException("start failed")));

        Assert.Equal(["disable"], calls);
    }

    [Fact]
    public void App_startup_calls_the_seam_and_the_composition_start_only_inside_it()
    {
        var path = Path.Combine(FindRepositoryRoot(), "src", "MediaStation.App", "App.xaml.cs");
        var code = string.Join('\n', File.ReadAllLines(path).Where(line => !line.TrimStart().StartsWith("//", StringComparison.Ordinal)));

        var seam = code.IndexOf("WindowGhostingStartup.Run(", StringComparison.Ordinal);
        Assert.True(seam >= 0, "App.OnStartup must call WindowGhostingStartup.Run");

        // The call ends at the first line that closes it; both start calls must sit between its opening and that line (inside its start callback).
        var end = code.IndexOf("\n            });", seam, StringComparison.Ordinal);
        Assert.True(end > seam, "the seam call must end with the callback closing line");
        var call = code[seam..end];

        Assert.Contains("e.Args", call, StringComparison.Ordinal);
        Assert.Contains("new Win32WindowGhosting()", call, StringComparison.Ordinal);
        Assert.Contains("base.OnStartup(e);", call, StringComparison.Ordinal);
        Assert.Contains("CompositionRoot.Start(this, e.Args);", call, StringComparison.Ordinal);

        // Neither start call appears anywhere outside the seam call.
        Assert.Equal(1, CountOf(code, "base.OnStartup("));
        Assert.Equal(1, CountOf(code, "CompositionRoot.Start("));
    }

    private static int CountOf(string text, string needle)
    {
        var count = 0;
        for (var at = text.IndexOf(needle, StringComparison.Ordinal); at >= 0; at = text.IndexOf(needle, at + needle.Length, StringComparison.Ordinal))
        {
            count++;
        }

        return count;
    }

    private static string FindRepositoryRoot()
    {
        for (var directory = new DirectoryInfo(AppContext.BaseDirectory); directory is not null; directory = directory.Parent)
        {
            if (File.Exists(Path.Combine(directory.FullName, "MediaStation.slnx")))
            {
                return directory.FullName;
            }
        }

        throw new FileNotFoundException("MediaStation.slnx not found above the test binaries");
    }
}
