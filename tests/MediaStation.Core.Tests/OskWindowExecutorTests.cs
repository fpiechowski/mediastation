using MediaStation.App.Platform.Window;
using MediaStation.Core.Logging;

namespace MediaStation.Core.Tests;

/// <summary>
/// Ticket 8.4 (AD-9, AD-15): the WindowManager's two operations on the keyboard window. Show is <c>SetWindowPos</c> topmost without activation, asynchronous
/// (<see cref="IWindowApi.ShowOskWindow"/>), and hide is <c>ShowWindowAsync(SW_HIDE)</c> (<see cref="WindowShow.HideOsk"/>); neither activates, raises the foreground
/// or uses <c>SW_SHOW</c>, and each leaves one entry without text.
/// </summary>
public class OskWindowExecutorTests
{
    private const long Hwnd = 0x7777;

    private sealed class Api : IWindowApi
    {
        public bool Alive { get; set; } = true;

        public bool ShowResult { get; set; } = true;

        public bool HideResult { get; set; } = true;

        /// <summary>The window reports visible after this many reads following the show; a negative value means never.</summary>
        public int PollsUntilVisible { get; set; }

        private int _reads;

        public List<string> Calls { get; } = [];

        public bool IsWindow(long hwnd) => Alive;

        public bool IsIconic(long hwnd) => false;

        public bool IsVisible(long hwnd) => Calls.Contains("showOsk") && PollsUntilVisible >= 0 && _reads++ >= PollsUntilVisible;

        public bool IsChromiumKiosk(long hwnd) => false;

        public bool ShowAsync(long hwnd, WindowShow show)
        {
            Calls.Add($"show:{show}");
            return HideResult;
        }

        public bool RaiseAsync(long hwnd)
        {
            Calls.Add("raise");
            return true;
        }

        public bool ShowOskWindow(long hwnd)
        {
            Calls.Add("showOsk");
            return ShowResult;
        }

        public bool SetForeground(long hwnd)
        {
            Calls.Add("setForeground");
            return true;
        }

        public bool SimulateAlt()
        {
            Calls.Add("alt");
            return true;
        }

        public bool SetForegroundAttached(long hwnd)
        {
            Calls.Add("attach");
            return true;
        }

        public ForegroundWindow GetForeground() => new(0, 0);

        public IReadOnlyList<WindowInfo> EnumerateTopLevel() => [];
    }

    private static (OskWindowExecutor Executor, Api Api, RecordingLog Log) Make(Api? api = null)
    {
        api ??= new Api();
        var log = new RecordingLog();
        return (new OskWindowExecutor(api, log, _ => { }), api, log);
    }

    [Fact]
    public void Show_asks_for_the_topmost_no_activate_call_and_nothing_else_and_logs_the_timings()
    {
        var (executor, api, log) = Make();
        api.PollsUntilVisible = 3;

        var shown = executor.Show(Hwnd, 4, queuedMs: 7);

        Assert.True(shown);
        Assert.Equal(["showOsk"], api.Calls);
        var entry = Assert.Single(log.Entries);
        Assert.Equal(LogLevel.Info, entry.Level);
        Assert.Equal("window", entry.Src);
        Assert.Equal("oskWindowShown", entry.Msg);
        Assert.Equal(4L, entry.Data!["showId"]);
        Assert.Equal(Hwnd, entry.Data["hwnd"]);
        Assert.Equal(7L, entry.Data["queuedMs"]);
        Assert.Equal("completed", entry.Data["result"]);
        Assert.IsType<long>(entry.Data["visibleMs"]);
    }

    [Fact]
    public void Show_of_a_window_that_never_becomes_visible_is_a_warn()
    {
        var (executor, api, log) = Make();
        api.PollsUntilVisible = -1;

        var shown = executor.Show(Hwnd, 1, queuedMs: 0);

        Assert.False(shown);
        var entry = Assert.Single(log.Entries);
        Assert.Equal(LogLevel.Warn, entry.Level);
        Assert.Equal("notVisible", entry.Data!["result"]);
    }

    [Theory]
    [InlineData(false, true)]
    [InlineData(true, false)]
    public void Show_of_a_missing_window_or_a_refused_call_is_a_warn_without_polling(bool alive, bool accepted)
    {
        var (executor, api, log) = Make(new Api { Alive = alive, ShowResult = accepted });

        var shown = executor.Show(Hwnd, 1, queuedMs: 0);

        Assert.False(shown);
        Assert.Equal(LogLevel.Warn, Assert.Single(log.Entries).Level);
    }

    [Fact]
    public void Hide_sends_sw_hide_through_the_hide_osk_value_and_nothing_else()
    {
        var (executor, api, log) = Make();

        var hidden = executor.Hide(Hwnd, 4);

        Assert.True(hidden);
        Assert.Equal(["show:HideOsk"], api.Calls);
        var entry = Assert.Single(log.Entries);
        Assert.Equal("oskWindowHidden", entry.Msg);
        Assert.Equal(LogLevel.Info, entry.Level);
        Assert.Equal("completed", entry.Data!["result"]);
    }

    [Fact]
    public void Hide_of_a_missing_window_or_a_refused_call_is_a_warn()
    {
        var gone = Make(new Api { Alive = false });
        var refused = Make(new Api { HideResult = false });

        Assert.False(gone.Executor.Hide(Hwnd, 1));
        Assert.False(refused.Executor.Hide(Hwnd, 1));

        Assert.Equal(LogLevel.Warn, Assert.Single(gone.Log.Entries).Level);
        Assert.Equal(LogLevel.Warn, Assert.Single(refused.Log.Entries).Level);
    }

    [Fact]
    public void Neither_operation_activates_the_window_or_takes_the_foreground()
    {
        var (executor, api, _) = Make();

        executor.Show(Hwnd, 1, queuedMs: 0);
        executor.Hide(Hwnd, 1);

        Assert.DoesNotContain(api.Calls, call => call is "setForeground" or "alt" or "attach" or "raise" or "show:Show" or "show:Restore");
    }
}
