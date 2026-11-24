using MediaStation.App.Hosts.Moonlight;
using MediaStation.App.Platform.Window;

namespace MediaStation.Core.Tests;

/// <summary>Pure decisions of the Moonlight client: window pick from the process tree, arguments, environment, executable path, timeout diagnostics, waiting for a window.</summary>
public class MoonlightCliTests
{
    private static readonly HashSet<int> Tree = [10, 11];

    [Fact]
    public void Picker_skips_owned_hidden_and_foreign_windows_and_takes_visible_ownerless_browser_window()
    {
        WindowInfo[] windows =
        [
            new(1, 10, "Chrome_WidgetWin_1", Visible: true, HasOwner: true),
            new(2, 10, "Chrome_WidgetWin_1", Visible: false, HasOwner: false),
            new(3, 10, "Notepad", Visible: true, HasOwner: false),
            new(4, 99, "Chrome_WidgetWin_1", Visible: true, HasOwner: false),
            new(5, 11, "Chrome_WidgetWin_1", Visible: true, HasOwner: false),
        ];

        Assert.Equal(5L, WindowTreePicker.Pick(windows, Tree)?.Hwnd);
    }

    [Fact]
    public void Picker_returns_null_when_no_candidate_matches()
    {
        WindowInfo[] windows = [new(1, 10, "Chrome_WidgetWin_1", Visible: true, HasOwner: true)];

        Assert.Null(WindowTreePicker.Pick(windows, Tree));
    }

    [Fact]
    public void Descendants_follow_parent_links_and_survive_cycles()
    {
        KeyValuePair<int, int>[] parents = [new(11, 10), new(12, 11), new(13, 99), new(10, 12)];

        Assert.Equal(new HashSet<int> { 10, 11, 12 }, WindowTreePicker.Descendants(10, parents));
    }

    [Fact]
    public void Picker_without_class_takes_any_visible_ownerless_window_from_tree()
    {
        WindowInfo[] windows =
        [
            new(1, 10, "SDL_app", Visible: true, HasOwner: true),
            new(2, 99, "SDL_app", Visible: true, HasOwner: false),
            new(3, 10, "SDL_app", Visible: false, HasOwner: false),
            new(4, 11, "SDL_app", Visible: true, HasOwner: false),
        ];

        Assert.Equal(4L, WindowTreePicker.Pick(windows, Tree, windowClass: null)?.Hwnd);
        Assert.Null(WindowTreePicker.Pick(windows, Tree));
    }

    [Fact]
    public void Moonlight_arguments_stream_host_app_borderless_and_mute()
    {
        Assert.Equal(
            ["stream", "desktop", "Desktop", "--display-mode", "borderless", "--mute-on-focus-loss"],
            MoonlightCli.BuildArguments("desktop", "Desktop"));
    }

    [Fact]
    public void Default_executable_is_the_moonlight_game_streaming_folder_under_program_files()
    {
        Assert.Equal(@"C:\Program Files\Moonlight Game Streaming\Moonlight.exe", MoonlightCli.DefaultExecutable(@"C:\Program Files"));
    }

    [Fact]
    public void Resolved_executable_is_the_configured_path_or_the_default_installation_when_the_file_exists()
    {
        const string programFiles = @"C:\Program Files";
        var defaultPath = @"C:\Program Files\Moonlight Game Streaming\Moonlight.exe";

        Assert.Equal(@"D:\M\Moonlight.exe", MoonlightCli.ResolveExecutable(@"D:\M\Moonlight.exe", programFiles, _ => true));
        Assert.Equal(defaultPath, MoonlightCli.ResolveExecutable(null, programFiles, _ => true));
        Assert.Null(MoonlightCli.ResolveExecutable(@"D:\M\Moonlight.exe", programFiles, path => path == defaultPath));
        Assert.Null(MoonlightCli.ResolveExecutable(null, programFiles, _ => false));
    }

    [Fact]
    public void Resolved_executable_does_not_fall_back_to_the_default_when_a_configured_file_is_missing()
    {
        var seen = new List<string>();

        Assert.Null(MoonlightCli.ResolveExecutable(@"D:\M\Moonlight.exe", @"C:\Program Files", path => { seen.Add(path); return false; }));
        Assert.Equal([@"D:\M\Moonlight.exe"], seen);
    }

    [Theory]
    [InlineData(@"""C:\M\Moonlight.exe"" stream desktop Desktop --display-mode borderless", true)]
    [InlineData(@"C:\M\Moonlight.exe stream DESKTOP desktop", true)]
    [InlineData(@"C:\M\Moonlight.exe stream desktop Desktop", true)]
    [InlineData(@"C:\M\Moonlight.exe stream desktop ""Steam Big Picture"" --quit-after", true)]
    [InlineData(@"C:\M\Moonlight.exe stream desktop Desktop2", false)]
    [InlineData(@"C:\M\Moonlight.exe stream other Desktop", false)]
    [InlineData(@"C:\M\Moonlight.exe", false)]
    [InlineData("", false)]
    [InlineData(null, false)]
    public void Moonlight_command_line_matcher(string? commandLine, bool expected)
    {
        var app = commandLine?.Contains("Steam", StringComparison.Ordinal) == true ? "Steam Big Picture" : "Desktop";
        Assert.Equal(expected, MoonlightCli.CommandLineMatches(commandLine, "desktop", app));
    }

    [Fact]
    public void Moonlight_roots_keep_only_matching_streams()
    {
        KeyValuePair<int, string>[] lines =
        [
            new(1, @"Moonlight.exe stream desktop Desktop"),
            new(2, @"Moonlight.exe stream other Desktop"),
            new(3, @"msedge.exe --user-data-dir=C:\p"),
        ];

        Assert.Equal([1], MoonlightCli.MatchingRoots(lines, "desktop", "Desktop"));
    }

    [Fact]
    public void Moonlight_picker_skips_the_qt_connecting_window_and_waits_for_the_sdl_stream_window()
    {
        var moonClass = MoonlightCli.StreamWindowClass;
        WindowInfo qt = new(1, 10, "Qt6120QWindowIcon", Visible: true, HasOwner: false);
        WindowInfo sdl = new(2, 10, "SDL_app", Visible: true, HasOwner: false);

        // Pierwsze ~5 s strumienia widać tylko okno Qt: nie jest oknem aplikacji, więc nic nie jest podpinane.
        Assert.Null(WindowTreePicker.Pick([qt], Tree, moonClass));

        // Po starcie strumienia okno Qt jest ukryte albo dalej widoczne: wybór zawsze pada na okno SDL.
        Assert.Equal(2L, WindowTreePicker.Pick([qt, sdl], Tree, moonClass)?.Hwnd);
        Assert.Equal(2L, WindowTreePicker.Pick([qt with { Visible = false }, sdl], Tree, moonClass)?.Hwnd);
    }

    [Fact]
    public void Moonlight_environment_removal_lists_only_mediastation_variables()
    {
        Assert.Equal(
            ["MEDIASTATION_DEV_HARNESS", "mediastation_harness_moonlight"],
            MoonlightCli.EnvironmentToRemove(["MEDIASTATION_DEV_HARNESS", "PATH", "mediastation_harness_moonlight"]));
    }

    [Fact]
    public void Moonlight_apply_sets_working_directory_and_strips_mediastation_variables()
    {
        var exe = @"C:\M\Moonlight.exe";
        var info = new System.Diagnostics.ProcessStartInfo(exe) { UseShellExecute = false };
        info.Environment["MEDIASTATION_X"] = "1";
        info.Environment["KEEP_ME"] = "2";
        var launch = MoonlightCli.BuildLaunch(exe, "desktop", "Desktop", info.Environment.Keys);

        MoonlightCli.Apply(info, launch);

        Assert.Equal(@"C:\M", info.WorkingDirectory);
        Assert.False(info.Environment.ContainsKey("mediastation_x"));
        Assert.True(info.Environment.ContainsKey("KEEP_ME"));
    }

    [Fact]
    public void ClassifyStage_is_handshake_with_only_qt_window_and_windowAttach_with_unselectable_sdl_window()
    {
        WindowInfo[] qtOnly = [new(1, 10, "Qt6QWindowIcon", Visible: true, HasOwner: false), new(2, 99, "SDL_app", Visible: true, HasOwner: false)];
        WindowInfo[] hiddenSdl = [new(1, 10, "Qt6QWindowIcon", Visible: true, HasOwner: false), new(3, 11, "SDL_app", Visible: false, HasOwner: false)];

        Assert.Equal("handshake", MoonlightCli.ClassifyStage(qtOnly, Tree, "SDL_app"));
        Assert.Equal("windowAttach", MoonlightCli.ClassifyStage(hiddenSdl, Tree, "SDL_app"));
        Assert.Equal("handshake", MoonlightCli.ClassifyStage([], Tree, "SDL_app"));
    }

    [Fact]
    public void TimeoutDiagnostics_has_stage_and_hints_for_qt_only_and_unselectable_sdl_trees()
    {
        WindowInfo[] qtOnly = [new(1, 10, "Qt6QWindowIcon", Visible: true, HasOwner: false)];
        WindowInfo[] hiddenSdl = [new(3, 11, "SDL_app", Visible: false, HasOwner: false)];
        string[] log = ["noise", "serverinfo request failed: HostNotFoundError"];

        var qt = MoonlightCli.TimeoutDiagnostics(qtOnly, Tree, "SDL_app", log);
        var sdl = MoonlightCli.TimeoutDiagnostics(hiddenSdl, Tree, "SDL_app", log);

        Assert.Equal("handshake", qt["failedStage"]);
        Assert.Equal("windowAttach", sdl["failedStage"]);
        Assert.Equal(["serverinfo request failed: HostNotFoundError"], Assert.IsAssignableFrom<IReadOnlyList<string>>(qt["moonlightLogHints"]));
        Assert.Equal(qt["moonlightLogHints"], sdl["moonlightLogHints"]);
    }

    [Fact]
    public void LogHints_keeps_last_five_matching_lines_in_order_and_is_empty_without_matches()
    {
        string[] lines = ["noise", "Warning a", "x", "Error b", "serverinfo request failed c", "d FAILED", "Warning e", "Error f", "tail"];

        Assert.Equal(["Error b", "serverinfo request failed c", "d FAILED", "Warning e", "Error f"], MoonlightCli.LogHints(lines));
        Assert.Empty(MoonlightCli.LogHints(["a", "b"]));
    }

    [Fact]
    public void LatestLogFile_picks_newest_or_null()
    {
        var t = new DateTime(2026, 10, 28, 12, 0, 0, DateTimeKind.Utc);

        Assert.Equal("b", MoonlightCli.LatestLogFile([new("a", t), new("b", t.AddMinutes(1)), new("c", t.AddMinutes(-1))]));
        Assert.Null(MoonlightCli.LatestLogFile([]));
    }

    private sealed class Clock
    {
        public TimeSpan Now;
        public int Sleeps;

        public void Sleep()
        {
            Sleeps++;
            Now += TimeSpan.FromMilliseconds(100);
        }
    }

    [Fact]
    public void Wait_returns_window_that_appears_after_some_polls()
    {
        var clock = new Clock();
        var polls = 0;

        var result = WindowWait.FindWindow(() => ++polls == 4 ? "w" : null, () => false, () => false, clock.Sleep, () => clock.Now, TimeSpan.FromSeconds(20));

        Assert.Equal("w", result);
        Assert.Equal(3, clock.Sleeps);
    }

    [Fact]
    public void Wait_returns_null_at_timeout_when_window_never_appears()
    {
        var clock = new Clock();

        var result = WindowWait.FindWindow<string>(() => null, () => false, () => false, clock.Sleep, () => clock.Now, TimeSpan.FromSeconds(1));

        Assert.Null(result);
        Assert.Equal(10, clock.Sleeps);
    }

    [Fact]
    public void Wait_returns_null_when_process_exited_or_stopping()
    {
        var clock = new Clock();

        Assert.Null(WindowWait.FindWindow(() => "w", () => true, () => false, clock.Sleep, () => clock.Now, TimeSpan.FromSeconds(20)));
        Assert.Null(WindowWait.FindWindow(() => "w", () => false, () => true, clock.Sleep, () => clock.Now, TimeSpan.FromSeconds(20)));
    }

    [Fact]
    public void Wait_is_stateless_so_a_second_wait_after_a_timeout_finds_the_window()
    {
        var first = new Clock();
        var second = new Clock();
        var secondPolls = 0;

        Assert.Null(WindowWait.FindWindow<string>(() => null, () => false, () => false, first.Sleep, () => first.Now, TimeSpan.FromSeconds(1)));
        Assert.Equal("w2", WindowWait.FindWindow(() => ++secondPolls == 2 ? "w2" : null, () => false, () => false, second.Sleep, () => second.Now, TimeSpan.FromSeconds(1)));
    }

    /// <summary>Ticket 10.4: the window wait ends two seconds before the <c>Starting</c> deadline, within 1-20 s.</summary>
    [Theory]
    [InlineData(30, 20)]
    [InlineData(22, 20)]
    [InlineData(10, 8)]
    [InlineData(3, 1)]
    [InlineData(1, 1)]
    [InlineData(600, 20)]
    public void The_window_timeout_ends_before_the_starting_deadline_within_one_to_twenty_seconds(int startingTimeout, int expectedSeconds)
    {
        Assert.Equal(TimeSpan.FromSeconds(expectedSeconds), MoonlightCli.WindowTimeout(startingTimeout));
    }
}
