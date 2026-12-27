using MediaStation.App.Platform.Window;
using MediaStation.Core.Contracts;
using MediaStation.Core.Logging;

namespace MediaStation.Core.Tests;

/// <summary>Wykonawca komend okienkowych: mapowanie na wywołania, kolejność odblokowania foregroundu, wyniki i log.</summary>
public class WindowCommandExecutorTests
{
    private sealed class FakeWindowApi : IWindowApi
    {
        public HashSet<long> Alive { get; } = [100, 200];

        public HashSet<long> Iconic { get; } = [];

        public bool ShowResult { get; set; } = true;

        public bool DirectForeground { get; set; } = true;

        public bool ForegroundAfterAlt { get; set; }

        public bool ForegroundAttached { get; set; }

        public bool AltResult { get; set; } = true;

        public bool RaiseResult { get; set; } = true;

        public List<string> Calls { get; } = [];

        public List<WindowShow> Shows { get; } = [];

        /// <summary>Every show command with the window it went to.</summary>
        public List<(long Hwnd, WindowShow Show)> ShowsByWindow { get; } = [];

        public bool IsWindow(long hwnd) => Alive.Contains(hwnd);

        /// <summary>Po Restore okno przestaje być iconic dopiero po tylu odczytach <see cref="IsIconic"/>; <c>null</c> = od razu.</summary>
        public int? PollsUntilRestored { get; set; }

        private bool _restoring;

        /// <summary>Po minimalizacji okno staje się iconic dopiero po tylu odczytach <see cref="IsIconic"/>; <c>null</c> = nigdy.</summary>
        public int? PollsUntilMinimized { get; set; }

        /// <summary>
        /// When the posted minimize lands and the minimized window is the one on top, the foreground passes to this window
        /// (SW_MINIMIZE of the window on top hands it over); <c>null</c> = the foreground does not change. Leaves a "handoff" call.
        /// </summary>
        public long? MinimizeHandsOverTo { get; set; }

        /// <summary>The foreground passes on only this many <see cref="IsIconic"/> reads after the window became iconic (0 = at once).</summary>
        public int HandoffExtraPolls { get; set; }

        private bool _minimizing;
        private int _handoffPollsLeft;

        private void HandOver()
        {
            Calls.Add("handoff");
            Foreground = new(MinimizeHandsOverTo!.Value, 4242);
        }

        public bool IsIconic(long hwnd)
        {
            if (_handoffPollsLeft > 0 && Foreground.Hwnd == hwnd && --_handoffPollsLeft == 0)
            {
                HandOver();
            }

            if (_minimizing && --PollsUntilMinimized <= 0)
            {
                _minimizing = false;
                Iconic.Add(hwnd);
                if (MinimizeHandsOverTo is not null && Foreground.Hwnd == hwnd)
                {
                    if (HandoffExtraPolls > 0)
                    {
                        _handoffPollsLeft = HandoffExtraPolls;
                    }
                    else
                    {
                        HandOver();
                    }
                }
            }

            if (_restoring && Iconic.Contains(hwnd) && --PollsUntilRestored <= 0)
            {
                Iconic.Remove(hwnd);
            }

            return Iconic.Contains(hwnd);
        }

        public bool IsVisible(long hwnd) => !Iconic.Contains(hwnd);

        public bool ChromiumKiosk { get; set; } = true;

        public string? AppUserModelId(long hwnd) => null;

        public bool IsCloaked(long hwnd) => false;

        public bool IsChromiumKiosk(long hwnd)
        {
            Calls.Add("isChromium");
            return ChromiumKiosk;
        }

        public bool ShowAsync(long hwnd, WindowShow show)
        {
            Calls.Add($"show:{show}");
            Shows.Add(show);
            ShowsByWindow.Add((hwnd, show));
            if ((show == WindowShow.Minimize || show == WindowShow.MinimizeNoActivate) && PollsUntilMinimized is not null)
            {
                _minimizing = true;
            }

            if (show is WindowShow.Restore or WindowShow.RestoreNoActivate)
            {
                if (PollsUntilRestored is null)
                {
                    Iconic.Remove(hwnd);
                }
                else
                {
                    _restoring = true;
                }
            }

            return ShowResult;
        }

        public bool ShowOskWindow(long hwnd)
        {
            Calls.Add("showOsk");
            return true;
        }

        public bool RaiseAsync(long hwnd)
        {
            Calls.Add("raise");
            return RaiseResult;
        }

        public bool SetForeground(long hwnd)
        {
            Calls.Add("foreground");
            return Calls.Contains("alt") ? ForegroundAfterAlt : DirectForeground;
        }

        public bool SimulateAlt()
        {
            Calls.Add("alt");
            return AltResult;
        }

        public bool SetForegroundAttached(long hwnd)
        {
            Calls.Add("attach");
            return ForegroundAttached;
        }

        public ForegroundWindow Foreground { get; set; } = new(100, 4242);

        public ForegroundWindow GetForeground() => Foreground;

        public IReadOnlyList<WindowInfo> EnumerateTopLevel() => [];
    }

    private sealed class Rig
    {
        public FakeWindowApi Api { get; } = new();

        public RecordingLog Log { get; } = new();

        public List<IOrchestratorMessage> Posted { get; } = [];

        public long? Shell { get; set; } = 200;

        public WindowCommandExecutor Executor => _executor ??= new(Api, Log, Posted.Add, () => Shell, static _ => { });

        private WindowCommandExecutor? _executor;
    }

    [Fact]
    public void Report_foreground_posts_one_foreground_changed_before_completion()
    {
        var rig = new Rig();

        rig.Executor.Execute(new ReportForeground(7));

        Assert.Equal<IOrchestratorMessage[]>([new ForegroundChanged(100, 4242), new CommandCompleted(7)], rig.Posted.ToArray());
        Assert.Empty(rig.Api.Calls);
    }

    [Fact]
    public void Report_foreground_without_a_window_reports_zero_zero_and_completes()
    {
        var rig = new Rig();
        rig.Api.Foreground = new(0, 0);

        rig.Executor.Execute(new ReportForeground(8));

        Assert.Equal<IOrchestratorMessage[]>([new ForegroundChanged(0, 0), new CommandCompleted(8)], rig.Posted.ToArray());
    }

    [Theory]
    [InlineData(false, "MinimizeNoActivate")]
    [InlineData(true, "Minimize")]
    public void Minimize_uses_show_min_no_active_or_sw_minimize_and_never_hides(bool onTop, string expected)
    {
        var rig = new Rig();
        rig.Api.Foreground = new(onTop ? 100 : 200, 4242);

        rig.Executor.Execute(new MinimizeWindow(1, 100));

        Assert.Equal([Enum.Parse<WindowShow>(expected)], rig.Api.Shows);
        Assert.DoesNotContain(WindowShow.HideOsk, rig.Api.Shows);
        Assert.Equal(new CommandCompleted(1), Assert.Single(rig.Posted));
        var entry = Assert.Single(rig.Log.Entries);
        Assert.Equal("windowCommand", entry.Msg);
        Assert.Equal("MinimizeWindow", entry.Data!["type"]);
        Assert.Equal(1L, entry.Data["cmdId"]);
        Assert.Equal(100L, entry.Data["hwnd"]);
        Assert.Equal("completed", entry.Data["result"]);
    }

    [Fact]
    public void Minimize_of_the_foreground_window_uses_sw_minimize_and_logs_show_minimize()
    {
        var rig = new Rig();

        rig.Executor.Execute(new MinimizeWindow(1, 100));

        Assert.Equal(["show:Minimize"], rig.Api.Calls);
        var entry = Assert.Single(rig.Log.Entries);
        Assert.Equal("minimize", entry.Data!["show"]);
        Assert.False(entry.Data.ContainsKey("unlock"));
    }

    [Fact]
    public void Minimize_of_a_background_window_uses_show_min_no_active_and_logs_show_minimize_no_activate()
    {
        var rig = new Rig();
        rig.Api.Foreground = new(200, 4242);

        rig.Executor.Execute(new MinimizeWindow(1, 100));

        Assert.Equal(["show:MinimizeNoActivate"], rig.Api.Calls);
        Assert.Equal("minimizeNoActivate", Assert.Single(rig.Log.Entries).Data!["show"]);
    }

    [Fact]
    public void A_minimize_the_system_refuses_still_logs_how_it_was_requested()
    {
        var rig = new Rig();
        rig.Api.ShowResult = false;

        rig.Executor.Execute(new MinimizeWindow(1, 100));

        Assert.Equal(new CommandFailed(1, ErrorCode.Unexpected), Assert.Single(rig.Posted));
        Assert.Equal("minimize", Assert.Single(rig.Log.Entries).Data!["show"]);
    }

    [Fact]
    public void Show_shell_after_a_handoff_minimize_waits_then_logs_unlock_handoff_without_unlocking()
    {
        var rig = new Rig();
        var delays = new List<TimeSpan>();
        var executor = new WindowCommandExecutor(rig.Api, rig.Log, rig.Posted.Add, () => rig.Shell, delays.Add);
        rig.Api.PollsUntilMinimized = 3;
        rig.Api.MinimizeHandsOverTo = 200;

        executor.Execute(new MinimizeWindow(1, 100));
        executor.Execute(new ShowShell(2));

        // The shell is shown and raised only after the minimize landed and handed the foreground over.
        Assert.Equal(["show:Minimize", "handoff", "show:Show", "raise"], rig.Api.Calls);
        Assert.Equal(2, delays.Count);
        Assert.Equal<IOrchestratorMessage[]>([new CommandCompleted(1), new CommandCompleted(2)], rig.Posted.ToArray());
        Assert.Equal("handoff", rig.Log.Entries[1].Data!["unlock"]);
        Assert.Equal(200L, rig.Log.Entries[1].Data!["hwnd"]);
    }

    [Fact]
    public void Show_shell_keeps_waiting_after_the_minimize_landed_until_the_foreground_moved()
    {
        var rig = new Rig();
        var delays = new List<TimeSpan>();
        var executor = new WindowCommandExecutor(rig.Api, rig.Log, rig.Posted.Add, () => rig.Shell, delays.Add);
        rig.Api.PollsUntilMinimized = 1;
        rig.Api.HandoffExtraPolls = 2;
        rig.Api.MinimizeHandsOverTo = 200;

        executor.Execute(new MinimizeWindow(1, 100));
        executor.Execute(new ShowShell(2));

        // Iconic is not enough: the shell is shown and raised only once the window is no longer on top, with no key and no unlock call.
        Assert.Equal(["show:Minimize", "handoff", "show:Show", "raise"], rig.Api.Calls);
        Assert.Equal(2, delays.Count);
        Assert.Equal("handoff", rig.Log.Entries[1].Data!["unlock"]);
    }

    [Fact]
    public void Show_shell_after_a_handoff_to_a_third_window_falls_back_to_the_unlock_chain()
    {
        var rig = new Rig();
        rig.Api.PollsUntilMinimized = 1;
        rig.Api.MinimizeHandsOverTo = 300;
        rig.Api.DirectForeground = false;
        rig.Api.ForegroundAttached = true;

        rig.Executor.Execute(new MinimizeWindow(1, 100));
        rig.Executor.Execute(new ShowShell(2));

        Assert.Equal(["show:Minimize", "handoff", "show:Show", "raise", "foreground", "attach"], rig.Api.Calls);
        Assert.Equal("attach", rig.Log.Entries[1].Data!["unlock"]);
    }

    [Fact]
    public void Show_shell_after_a_minimize_that_never_lands_waits_ten_polls_then_unlocks()
    {
        var rig = new Rig();
        var delays = new List<TimeSpan>();
        var executor = new WindowCommandExecutor(rig.Api, rig.Log, rig.Posted.Add, () => rig.Shell, delays.Add);

        executor.Execute(new MinimizeWindow(1, 100));
        executor.Execute(new ShowShell(2));

        Assert.Equal(10, delays.Count);
        Assert.All(delays, delay => Assert.Equal(TimeSpan.FromMilliseconds(50), delay));
        Assert.Equal(["show:Minimize", "show:Show", "raise", "foreground"], rig.Api.Calls);
        Assert.Equal("direct", rig.Log.Entries[1].Data!["unlock"]);
        Assert.Equal(new CommandCompleted(2), rig.Posted[^1]);
    }

    [Fact]
    public void Show_shell_with_the_shell_already_on_top_logs_handoff_and_does_not_wait()
    {
        var rig = new Rig();
        var delays = new List<TimeSpan>();
        var executor = new WindowCommandExecutor(rig.Api, rig.Log, rig.Posted.Add, () => rig.Shell, delays.Add);
        rig.Api.Foreground = new(200, 4242);

        executor.Execute(new ShowShell(1));

        Assert.Empty(delays);
        Assert.Equal(["show:Show", "raise"], rig.Api.Calls);
        Assert.Equal(new CommandCompleted(1), Assert.Single(rig.Posted));
        Assert.Equal("handoff", Assert.Single(rig.Log.Entries).Data!["unlock"]);
    }

    [Fact]
    public void A_pending_handoff_is_dropped_by_the_next_window_command()
    {
        var rig = new Rig();
        var delays = new List<TimeSpan>();
        var executor = new WindowCommandExecutor(rig.Api, rig.Log, rig.Posted.Add, () => rig.Shell, delays.Add);

        executor.Execute(new MinimizeWindow(1, 100));
        executor.Execute(new ReportForeground(2));
        executor.Execute(new ShowShell(3));

        Assert.Empty(delays);
        Assert.Equal(["show:Minimize", "show:Show", "raise", "foreground"], rig.Api.Calls);
        Assert.Equal("direct", rig.Log.Entries[2].Data!["unlock"]);
    }

    // AD-31: the Orchestrator minimizes the other windows of a website tile first and the one on top last, so the handoff is not dropped.
    [Fact]
    public void Show_shell_after_the_minimizes_of_two_windows_waits_for_the_one_on_top_that_went_last()
    {
        var rig = new Rig();
        var delays = new List<TimeSpan>();
        var executor = new WindowCommandExecutor(rig.Api, rig.Log, rig.Posted.Add, () => rig.Shell, delays.Add);
        rig.Api.Alive.Add(300);
        rig.Api.PollsUntilMinimized = 3;
        rig.Api.MinimizeHandsOverTo = 200;

        executor.Execute(new MinimizeWindow(1, 300));
        executor.Execute(new MinimizeWindow(2, 100));
        executor.Execute(new ShowShell(3));

        Assert.Equal(["show:MinimizeNoActivate", "show:Minimize", "handoff", "show:Show", "raise"], rig.Api.Calls);
        Assert.Equal(2, delays.Count);
        Assert.Equal("handoff", rig.Log.Entries[2].Data!["unlock"]);
    }

    [Fact]
    public void Activate_right_after_a_foreground_minimize_still_waits_for_it()
    {
        var rig = new Rig();
        rig.Api.PollsUntilMinimized = 3;
        rig.Api.MinimizeHandsOverTo = 200;

        rig.Executor.Execute(new MinimizeWindow(1, 100));
        rig.Executor.Execute(new ActivateWindow(2, 100));

        Assert.Equal(["show:Minimize", "handoff", "isChromium", "show:RestoreNoActivate", "foreground", "raise"], rig.Api.Calls);
        Assert.DoesNotContain(100L, rig.Api.Iconic);
        Assert.Equal<IOrchestratorMessage[]>([new CommandCompleted(1), new CommandCompleted(2)], rig.Posted.ToArray());
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Dead_hwnd_fails_with_window_not_found_and_logs_result(bool activate)
    {
        var rig = new Rig();
        WindowCommand command = activate ? new ActivateWindow(2, 999) : new MinimizeWindow(2, 999);

        rig.Executor.Execute(command);

        Assert.Equal(new CommandFailed(2, ErrorCode.WindowNotFound), Assert.Single(rig.Posted));
        Assert.Empty(rig.Api.Calls);
        var entry = Assert.Single(rig.Log.Entries);
        Assert.Equal(LogLevel.Warn, entry.Level);
        Assert.Equal("WindowNotFound", entry.Data!["result"]);
    }

    [Fact]
    public void Activate_iconic_window_restores_then_takes_foreground()
    {
        var rig = new Rig();
        rig.Api.Iconic.Add(100);

        rig.Executor.Execute(new ActivateWindow(3, 100));

        Assert.Equal(["isChromium", "show:RestoreNoActivate", "foreground", "raise"], rig.Api.Calls);
        Assert.Equal(new CommandCompleted(3), Assert.Single(rig.Posted));
    }

    [Fact]
    public void Activate_right_after_minimize_waits_for_the_posted_minimize_and_ends_restored()
    {
        var rig = new Rig();
        rig.Api.PollsUntilMinimized = 3;

        rig.Executor.Execute(new MinimizeWindow(1, 100));
        rig.Executor.Execute(new ActivateWindow(2, 100));

        Assert.Equal(["show:Minimize", "isChromium", "show:RestoreNoActivate", "foreground", "raise"], rig.Api.Calls);
        Assert.DoesNotContain(100L, rig.Api.Iconic);
        Assert.Equal<IOrchestratorMessage[]>([new CommandCompleted(1), new CommandCompleted(2)], rig.Posted.ToArray());
    }

    [Fact]
    public void Activate_after_a_minimize_that_never_lands_waits_a_bounded_time_and_takes_the_foreground()
    {
        var rig = new Rig();
        var delays = new List<TimeSpan>();
        var executor = new WindowCommandExecutor(rig.Api, rig.Log, rig.Posted.Add, () => rig.Shell, delays.Add);

        executor.Execute(new MinimizeWindow(1, 100));
        executor.Execute(new ActivateWindow(2, 100));

        Assert.Equal(["show:Minimize", "foreground", "isChromium", "raise"], rig.Api.Calls);
        Assert.Equal(10, delays.Count);
        Assert.Equal(new CommandCompleted(2), rig.Posted[^1]);
    }

    [Fact]
    public void Only_the_activation_right_after_a_minimize_of_the_same_window_waits()
    {
        var rig = new Rig();
        var delays = new List<TimeSpan>();
        var executor = new WindowCommandExecutor(rig.Api, rig.Log, rig.Posted.Add, () => rig.Shell, delays.Add);

        executor.Execute(new MinimizeWindow(1, 200));
        executor.Execute(new ActivateWindow(2, 100));
        Assert.Empty(delays);

        executor.Execute(new ActivateWindow(3, 200));
        Assert.Equal(10, delays.Count);

        executor.Execute(new ActivateWindow(4, 200));
        Assert.Equal(10, delays.Count);
    }

    [Fact]
    public void Foreground_unlock_order_is_direct_then_attach_then_alt()
    {
        var rig = new Rig();
        rig.Api.DirectForeground = false;
        rig.Api.ForegroundAfterAlt = true;

        rig.Executor.Execute(new ActivateWindow(4, 100));

        Assert.Equal(["foreground", "attach", "alt", "foreground", "isChromium", "raise"], rig.Api.Calls);
        Assert.Equal(new CommandCompleted(4), Assert.Single(rig.Posted));
        Assert.Equal("alt", Assert.Single(rig.Log.Entries).Data!["unlock"]);
    }

    [Fact]
    public void Attach_success_skips_alt()
    {
        var rig = new Rig();
        rig.Api.DirectForeground = false;
        rig.Api.ForegroundAttached = true;

        rig.Executor.Execute(new ActivateWindow(5, 100));

        Assert.Equal(["foreground", "attach", "isChromium", "raise"], rig.Api.Calls);
        Assert.DoesNotContain("alt", rig.Api.Calls);
        Assert.Equal(new CommandCompleted(5), Assert.Single(rig.Posted));
        Assert.Equal("attach", Assert.Single(rig.Log.Entries).Data!["unlock"]);
    }

    [Fact]
    public void Refusal_after_attach_and_alt_is_foreground_denied()
    {
        var rig = new Rig();
        rig.Api.DirectForeground = false;

        rig.Executor.Execute(new ActivateWindow(6, 100));

        Assert.Equal(["foreground", "attach", "alt", "foreground"], rig.Api.Calls);
        Assert.Equal(new CommandFailed(6, ErrorCode.ForegroundDenied), Assert.Single(rig.Posted));
        Assert.DoesNotContain("isChromium", rig.Api.Calls);
        Assert.DoesNotContain("raise", rig.Api.Calls);
        var entry = Assert.Single(rig.Log.Entries);
        Assert.Equal("ForegroundDenied", entry.Data!["result"]);
        Assert.False(entry.Data.ContainsKey("unlock"));
    }

    [Fact]
    public void Alt_send_failure_is_foreground_denied_without_a_retry()
    {
        var rig = new Rig();
        rig.Api.DirectForeground = false;
        rig.Api.AltResult = false;

        rig.Executor.Execute(new ActivateWindow(20, 100));

        Assert.Equal(["foreground", "attach", "alt"], rig.Api.Calls);
        Assert.Equal(new CommandFailed(20, ErrorCode.ForegroundDenied), Assert.Single(rig.Posted));
    }

    [Fact]
    public void Unlock_is_logged_when_the_foreground_was_taken_but_the_raise_failed()
    {
        var rig = new Rig();
        rig.Api.RaiseResult = false;

        rig.Executor.Execute(new ActivateWindow(21, 100));

        Assert.Equal(new CommandFailed(21, ErrorCode.Unexpected), Assert.Single(rig.Posted));
        var entry = Assert.Single(rig.Log.Entries);
        Assert.Equal("Unexpected", entry.Data!["result"]);
        Assert.Equal("direct", entry.Data["unlock"]);
    }

    [Fact]
    public void Direct_foreground_sends_no_alt_and_logs_unlock_direct()
    {
        var rig = new Rig();

        rig.Executor.Execute(new ActivateWindow(15, 100));

        Assert.DoesNotContain("alt", rig.Api.Calls);
        Assert.DoesNotContain("attach", rig.Api.Calls);
        Assert.Equal("direct", Assert.Single(rig.Log.Entries).Data!["unlock"]);
    }

    [Theory]
    [InlineData(false, "attach")]
    [InlineData(true, "alt")]
    public void Show_shell_unlocks_attach_before_alt_and_logs_how(bool attachFails, string expected)
    {
        var rig = new Rig();
        rig.Api.DirectForeground = false;
        rig.Api.ForegroundAttached = !attachFails;
        rig.Api.ForegroundAfterAlt = true;

        rig.Executor.Execute(new ShowShell(16));

        var tail = attachFails
            ? new[] { "foreground", "attach", "alt", "foreground" }
            : new[] { "foreground", "attach" };
        Assert.Equal(["show:Show", "raise", .. tail], rig.Api.Calls);
        Assert.Equal(new CommandCompleted(16), Assert.Single(rig.Posted));
        Assert.Equal(expected, Assert.Single(rig.Log.Entries).Data!["unlock"]);
    }

    [Fact]
    public void Commands_without_a_foreground_take_log_no_unlock()
    {
        var rig = new Rig();

        rig.Executor.Execute(new ActivateWindow(17, 100));
        rig.Executor.Execute(new MinimizeWindow(18, 100));
        rig.Executor.Execute(new ReportForeground(19));

        Assert.False(rig.Log.Entries[1].Data!.ContainsKey("unlock"));
        Assert.False(rig.Log.Entries[2].Data!.ContainsKey("unlock"));
    }

    [Fact]
    public void Show_shell_shows_raises_async_and_takes_foreground()
    {
        var rig = new Rig();

        rig.Executor.Execute(new ShowShell(7));

        Assert.Equal(["show:Show", "raise", "foreground"], rig.Api.Calls);
        Assert.Equal(new CommandCompleted(7), Assert.Single(rig.Posted));
        Assert.Equal(200L, Assert.Single(rig.Log.Entries).Data!["hwnd"]);
    }

    [Fact]
    public void Show_shell_restores_iconic_shell()
    {
        var rig = new Rig();
        rig.Api.Iconic.Add(200);

        rig.Executor.Execute(new ShowShell(8));

        Assert.Equal(WindowShow.Restore, rig.Api.Shows[0]);
    }

    [Fact]
    public void Show_shell_without_handle_is_window_not_found()
    {
        var rig = new Rig { Shell = null };

        rig.Executor.Execute(new ShowShell(9));

        Assert.Equal(new CommandFailed(9, ErrorCode.WindowNotFound), Assert.Single(rig.Posted));
        Assert.False(Assert.Single(rig.Log.Entries).Data!.ContainsKey("hwnd"));
    }

    [Fact]
    public void Api_exception_becomes_unexpected_failure_and_does_not_throw()
    {
        var rig = new Rig();
        var throwing = new ThrowingApi();
        var executor = new WindowCommandExecutor(throwing, rig.Log, rig.Posted.Add, () => null, static _ => { });

        executor.Execute(new MinimizeWindow(10, 100));

        Assert.Equal(new CommandFailed(10, ErrorCode.Unexpected), Assert.Single(rig.Posted));
        var entry = Assert.Single(rig.Log.Entries, e => e.Msg == "windowCommand");
        Assert.Equal(100L, entry.Data!["hwnd"]);
        Assert.Equal("Unexpected", entry.Data["result"]);
    }

    [Fact]
    public void Restore_that_clears_after_a_few_polls_takes_foreground()
    {
        var rig = new Rig();
        rig.Api.Iconic.Add(100);
        rig.Api.PollsUntilRestored = 3;

        rig.Executor.Execute(new ActivateWindow(11, 100));

        Assert.Contains("foreground", rig.Api.Calls);
        Assert.Equal(new CommandCompleted(11), Assert.Single(rig.Posted));
    }

    [Fact]
    public void Restore_that_never_clears_is_unexpected_and_skips_foreground()
    {
        var rig = new Rig();
        rig.Api.Iconic.Add(100);
        rig.Api.PollsUntilRestored = 1000;

        rig.Executor.Execute(new ActivateWindow(12, 100));

        Assert.DoesNotContain("foreground", rig.Api.Calls);
        Assert.Equal(new CommandFailed(12, ErrorCode.Unexpected), Assert.Single(rig.Posted));
        Assert.Equal("Unexpected", Assert.Single(rig.Log.Entries).Data!["result"]);
    }

    [Theory]
    [InlineData("minimize")]
    [InlineData("activate")]
    [InlineData("shell")]
    public void Show_refused_by_the_system_is_unexpected_and_logged(string kind)
    {
        var rig = new Rig();
        rig.Api.ShowResult = false;
        if (kind == "activate")
        {
            rig.Api.Iconic.Add(100);
        }

        WindowCommand command = kind switch
        {
            "minimize" => new MinimizeWindow(13, 100),
            "activate" => new ActivateWindow(13, 100),
            _ => new ShowShell(13),
        };

        rig.Executor.Execute(command);

        Assert.Equal(new CommandFailed(13, ErrorCode.Unexpected), Assert.Single(rig.Posted));
        Assert.Equal("Unexpected", Assert.Single(rig.Log.Entries).Data!["result"]);
    }

    [Fact]
    public void Shell_handle_of_a_dead_window_is_window_not_found_and_logs_hwnd()
    {
        var rig = new Rig { Shell = 999 };

        rig.Executor.Execute(new ShowShell(14));

        Assert.Equal(new CommandFailed(14, ErrorCode.WindowNotFound), Assert.Single(rig.Posted));
        var entry = Assert.Single(rig.Log.Entries);
        Assert.Equal(999L, entry.Data!["hwnd"]);
        Assert.Equal("WindowNotFound", entry.Data["result"]);
    }

    [Fact]
    public void Activate_non_chromium_window_does_not_raise()
    {
        var rig = new Rig();
        rig.Api.ChromiumKiosk = false;

        rig.Executor.Execute(new ActivateWindow(15, 100));

        Assert.Equal(["foreground", "isChromium"], rig.Api.Calls);
        Assert.Equal(new CommandCompleted(15), Assert.Single(rig.Posted));
    }

    [Fact]
    public void Activate_iconic_non_chromium_window_restores_with_activation_and_does_not_raise()
    {
        var rig = new Rig();
        rig.Api.ChromiumKiosk = false;
        rig.Api.Iconic.Add(100);

        rig.Executor.Execute(new ActivateWindow(20, 100));

        Assert.Equal(["isChromium", "show:Restore", "foreground"], rig.Api.Calls);
        Assert.Equal(new CommandCompleted(20), Assert.Single(rig.Posted));
    }

    [Fact]
    public void Kiosk_re_entry_after_home_sends_the_same_commands_as_the_first_entry_and_no_activating_show()
    {
        var rig = new Rig();
        rig.Api.PollsUntilMinimized = 1;

        // First entry: the window is not minimized, so no show command comes before the foreground.
        rig.Executor.Execute(new ActivateWindow(1, 100));
        var firstEntry = rig.Api.Calls.ToArray();
        rig.Api.Calls.Clear();

        // Home: the shell takes the foreground, then the kiosk window is minimized without activation.
        rig.Executor.Execute(new ShowShell(2));
        rig.Api.Foreground = new(200, 4242);
        rig.Executor.Execute(new MinimizeWindow(3, 100));
        Assert.Equal([(100L, WindowShow.MinimizeNoActivate)], rig.Api.ShowsByWindow.Where(s => s.Hwnd == 100));
        rig.Api.Calls.Clear();
        rig.Api.ShowsByWindow.Clear();

        // Re-entry into the same window.
        rig.Executor.Execute(new ActivateWindow(4, 100));

        Assert.Equal(["foreground", "isChromium", "raise"], firstEntry);
        Assert.Equal(["isChromium", "show:RestoreNoActivate", "foreground", "raise"], rig.Api.Calls);
        Assert.Equal([(100L, WindowShow.RestoreNoActivate)], rig.Api.ShowsByWindow);
        Assert.DoesNotContain(100L, rig.Api.Iconic);
        // After the restore step the commands are the ones of the first entry, without the class reads.
        var afterRestore = rig.Api.Calls.SkipWhile(c => c != "show:RestoreNoActivate").Skip(1);
        Assert.Equal(firstEntry.Where(c => c != "isChromium"), afterRestore);
        Assert.Equal<IOrchestratorMessage[]>(
            [new CommandCompleted(1), new CommandCompleted(2), new CommandCompleted(3), new CommandCompleted(4)],
            rig.Posted.ToArray());
    }

    [Fact]
    public void Raise_is_refused_when_chromium_raise_fails()
    {
        var rig = new Rig();
        rig.Api.RaiseResult = false;

        rig.Executor.Execute(new ActivateWindow(16, 100));

        Assert.Equal(new CommandFailed(16, ErrorCode.Unexpected), Assert.Single(rig.Posted));
    }

    private sealed class ThrowingApi : IWindowApi
    {
        public bool IsWindow(long hwnd) => throw new InvalidOperationException("boom");

        public bool IsIconic(long hwnd) => false;

        public bool IsVisible(long hwnd) => false;

        public string? AppUserModelId(long hwnd) => null;

        public bool IsCloaked(long hwnd) => false;

        public bool IsChromiumKiosk(long hwnd) => false;

        public bool ShowAsync(long hwnd, WindowShow show) => false;

        public bool RaiseAsync(long hwnd) => false;

        public bool ShowOskWindow(long hwnd) => false;

        public bool SetForeground(long hwnd) => false;

        public bool SimulateAlt() => false;

        public bool SetForegroundAttached(long hwnd) => false;

        public ForegroundWindow Foreground { get; set; } = new(100, 4242);

        public ForegroundWindow GetForeground() => Foreground;

        public IReadOnlyList<WindowInfo> EnumerateTopLevel() => [];
    }
}
