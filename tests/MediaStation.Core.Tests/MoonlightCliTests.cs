using MediaStation.App.Hosts.Moonlight;
using MediaStation.App.Platform.System;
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
    [InlineData(@"""C:\M\Moonlight.exe"" stream desktop Desktop --display-mode borderless", "desktop", "Desktop", true)]
    [InlineData(@"C:\M\Moonlight.exe stream DESKTOP desktop", "desktop", "Desktop", true)]
    [InlineData(@"C:\M\Moonlight.exe stream desktop Desktop", "desktop", "Desktop", true)]
    [InlineData(@"C:\M\Moonlight.exe stream desktop ""Steam Big Picture"" --quit-after", "desktop", "Steam Big Picture", true)]
    [InlineData(@"C:\M\Moonlight.exe stream desktop ""Steam Big Picture"" --quit-after", "desktop", "Steam", false)]
    [InlineData(@"C:\M\Moonlight.exe stream desktop Desktop2", "desktop", "Desktop", false)]
    [InlineData(@"C:\M\Moonlight.exe stream other Desktop", "desktop", "Desktop", false)]
    [InlineData(@"C:\M\Moonlight.exe stream desktop2 Desktop", "desktop", "Desktop", false)]
    [InlineData(@"stream desktop Desktop", "desktop", "Desktop", false)]
    [InlineData(@"C:\M\Moonlight.exe quit desktop", "desktop", "Desktop", false)]
    [InlineData(@"C:\M\Moonlight.exe --flag stream desktop Desktop", "desktop", "Desktop", false)]
    [InlineData(@"C:\M\Moonlight.exe stream desktop", "desktop", "Desktop", false)]
    [InlineData(@"C:\M\Moonlight.exe", "desktop", "Desktop", false)]
    [InlineData("", "desktop", "Desktop", false)]
    [InlineData(null, "desktop", "Desktop", false)]
    public void Command_line_is_a_stream_of_the_entry_only_by_whole_tokens(string? commandLine, string host, string app, bool expected)
    {
        Assert.Equal(expected, MoonlightCli.IsStreamOf(commandLine, host, app));
    }

    [Theory]
    [InlineData(@"a b  c", new[] { "a", "b", "c" })]
    [InlineData(@"  a   b ", new[] { "a", "b" })]
    [InlineData(@"""a b"" c", new[] { "a b", "c" })]
    [InlineData(@"a""b c""d e", new[] { "ab cd", "e" })]
    [InlineData(@"""C:\Program Files\M\Moonlight.exe"" stream h", new[] { @"C:\Program Files\M\Moonlight.exe", "stream", "h" })]
    [InlineData(@"a\b c", new[] { @"a\b", "c" })]
    [InlineData(@"a\\b", new[] { @"a\\b" })]
    [InlineData(@"a\""b c", new[] { @"a""b", "c" })]
    [InlineData(@"a\\""b c"" d", new[] { @"a\b c", "d" })]
    [InlineData(@"a\\\""b", new[] { @"a\""b" })]
    [InlineData(@"""C:\dir\\"" next", new[] { @"C:\dir\", "next" })]
    [InlineData(@"a """" b", new[] { "a", "", "b" })]
    [InlineData("a\tb", new[] { "a", "b" })]
    [InlineData("", new string[0])]
    [InlineData(null, new string[0])]
    public void Command_line_splits_by_the_windows_rules(string? commandLine, string[] expected)
    {
        Assert.Equal(expected, MoonlightCli.SplitCommandLine(commandLine));
    }

    private static ProcessCommandLine Client(int pid, string exe = @"C:\M\Moonlight.exe", string arguments = "stream desktop Desktop") =>
        new(pid, exe, $"\"{exe}\" {arguments}");

    [Fact]
    public void Adoption_roots_keep_the_clients_of_the_entry_in_pid_order()
    {
        ProcessCommandLine[] processes =
        [
            Client(30),
            Client(10),
            Client(20, arguments: "stream other Desktop"),
            Client(40, arguments: "quit desktop"),
            new(50, @"C:\Windows\msedge.exe", @"msedge.exe --user-data-dir=C:\p"),
        ];

        Assert.Equal([10, 30], MoonlightCli.AdoptionRoots(processes, [], @"C:\M\Moonlight.exe", "desktop", "Desktop"));
    }

    [Fact]
    public void Adoption_roots_drop_a_child_whose_parent_matches_too()
    {
        ProcessCommandLine[] processes = [Client(10), Client(11), Client(12)];
        KeyValuePair<int, int>[] parents = [new(11, 10), new(12, 11), new(10, 4)];

        Assert.Equal([10], MoonlightCli.AdoptionRoots(processes, parents, @"C:\M\Moonlight.exe", "desktop", "Desktop"));
    }

    [Fact]
    public void Adoption_roots_keep_a_match_whose_parent_is_another_process()
    {
        ProcessCommandLine[] processes = [Client(10), new(4, @"C:\Windows\explorer.exe", "explorer.exe")];

        Assert.Equal([10], MoonlightCli.AdoptionRoots(processes, [new KeyValuePair<int, int>(10, 4)], @"C:\M\Moonlight.exe", "desktop", "Desktop"));
    }

    [Fact]
    public void Adoption_roots_compare_normalized_full_paths_without_regard_to_case()
    {
        ProcessCommandLine[] processes = [Client(10, exe: @"c:\m\sub\..\MOONLIGHT.EXE")];

        Assert.Equal([10], MoonlightCli.AdoptionRoots(processes, [], @"C:\M\Moonlight.exe", "desktop", "Desktop"));
    }

    [Fact]
    public void Adoption_roots_resolve_a_relative_client_path_against_the_current_directory()
    {
        var relative = Path.Combine("sub", "Moonlight.exe");
        ProcessCommandLine[] processes = [Client(10, exe: Path.GetFullPath(relative))];

        Assert.Equal([10], MoonlightCli.AdoptionRoots(processes, [], relative, "desktop", "Desktop"));
    }

    [Fact]
    public void Adoption_roots_skip_a_client_with_another_image_path()
    {
        ProcessCommandLine[] processes = [Client(10, exe: @"D:\Other\Moonlight.exe")];

        Assert.Empty(MoonlightCli.AdoptionRoots(processes, [], @"C:\M\Moonlight.exe", "desktop", "Desktop"));
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("bad|path?.exe")]
    public void Adoption_roots_are_empty_without_a_usable_client_path(string exe)
    {
        ProcessCommandLine[] processes = [Client(10), new(11, "", "x stream desktop Desktop")];

        Assert.Empty(MoonlightCli.AdoptionRoots(processes, [], exe, "desktop", "Desktop"));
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

    // --- The answer of the host to `quit` and the log of that `quit` (ticket 10.13, DW-309) ---

    [Theory]
    [InlineData("00:00:01 - Qt Info: Quit response: \"<?xml version=\\\"1.0\\\" encoding=\\\"utf-8\\\"?>\\n<root status_code=\\\"200\\\"><cancel>1</cancel></root>\"", true)]
    [InlineData("Qt Info: Quit response: <root status_code=\"200\"><cancel>1</cancel></root>", true)]
    [InlineData("Qt Info: Quit response: <root status_code=200><cancel>1</cancel></root>", true)]
    [InlineData("Qt Info: Quit response: <root status_code=\"200\"><cancel>0</cancel></root>", true)]
    [InlineData("Qt Info: Quit response: <root status_code=\"503\"></root>", false)]
    [InlineData("Qt Info: Quit response: <root status_code=\"2000\"></root>", false)]
    [InlineData("Qt Info: Sent WoL packet to alder via 192.168.0.64:9", false)]
    [InlineData("Qt Info: <root status_code=\"200\">", false)]
    public void IsQuitAnswered_needs_a_quit_response_line_with_status_200(string line, bool expected)
    {
        Assert.Equal(expected, MoonlightCli.IsQuitAnswered(["00:00:00 - Qt Info: Loaded unique ID", line]));
    }

    [Fact]
    public void IsQuitAnswered_is_false_for_an_empty_list()
    {
        Assert.False(MoonlightCli.IsQuitAnswered([]));
    }

    [Fact]
    public void LatestLogFileSince_skips_logs_created_before_the_start_and_picks_the_newest_by_write_time()
    {
        var since = new DateTime(2026, 11, 25, 12, 0, 0, DateTimeKind.Utc);

        var picked = MoonlightCli.LatestLogFileSince(
            [
                ("older-run", since.AddSeconds(-2), since.AddSeconds(5)),
                ("the-quit", since.AddMilliseconds(40), since.AddSeconds(1)),
                ("the-stream", since.AddMilliseconds(-900), since.AddSeconds(3)),
                ("late", since.AddSeconds(0.5), since.AddSeconds(2)),
            ],
            since);

        Assert.Equal("the-stream", picked);
    }

    [Fact]
    public void LatestLogFileSince_ignores_a_log_that_only_a_late_write_ties_to_the_new_run()
    {
        var since = new DateTime(2026, 11, 25, 12, 0, 0, DateTimeKind.Utc);

        Assert.Null(MoonlightCli.LatestLogFileSince([("older-run", since.AddSeconds(-30), since.AddSeconds(10))], since));
    }

    /// <summary>The adapter on real files: a log of an earlier run that holds a 200 answer is not returned, however late it was written to.</summary>
    [Fact]
    public void ReadClientLogLinesSince_reads_the_log_created_after_the_start_and_not_an_older_one_with_an_answer()
    {
        var directory = Path.Combine(Path.GetTempPath(), "mediastation-cli-test-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(directory);
        try
        {
            var since = new DateTime(2026, 11, 25, 12, 0, 0, DateTimeKind.Utc);
            var older = Path.Combine(directory, "Moonlight-100.log");
            File.WriteAllText(older, "00:00:01 - Qt Info: Quit response: <root status_code=\"200\"><cancel>1</cancel></root>\n");
            File.SetCreationTimeUtc(older, since.AddMinutes(-5));
            File.SetLastWriteTimeUtc(older, since.AddSeconds(30));
            var current = Path.Combine(directory, "Moonlight-200.log");
            File.WriteAllText(current, "00:00:00 - Qt Info: Loaded unique ID\n");
            File.SetCreationTimeUtc(current, since.AddMilliseconds(80));
            File.SetLastWriteTimeUtc(current, since.AddSeconds(1));
            File.WriteAllText(Path.Combine(directory, "notes.txt"), "Quit response: status_code=200");

            var lines = MoonlightCli.ReadClientLogLinesSince(directory, new DateTimeOffset(since));

            Assert.Equal(["00:00:00 - Qt Info: Loaded unique ID"], lines);
            Assert.False(MoonlightCli.IsQuitAnswered(lines));
        }
        finally
        {
            Directory.Delete(directory, recursive: true);
        }
    }

    [Fact]
    public void ReadClientLogLinesSince_of_a_missing_folder_or_without_a_new_log_is_empty()
    {
        Assert.Empty(MoonlightCli.ReadClientLogLinesSince(Path.Combine(Path.GetTempPath(), "mediastation-no-such-" + Guid.NewGuid().ToString("N")), DateTimeOffset.UtcNow));
    }

    [Fact]
    public void LatestLogFileSince_of_an_empty_list_is_null()
    {
        Assert.Null(MoonlightCli.LatestLogFileSince([], DateTime.UtcNow));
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
