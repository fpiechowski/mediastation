using MediaStation.App.Platform.Window;
using MediaStation.App.Shell;
using MediaStation.Core.Logging;

namespace MediaStation.Core.Tests;

/// <summary>
/// Ticket 11.16 (AD-9, DW-235): the guard around the creation of the keyboard window. A window that cannot be built, get its handle or be shown is one
/// <c>oskWindowCreateFailed</c> entry with the failed <c>stage</c>, the result <c>(null, 0)</c> and no exception out of the start.
/// </summary>
public class OskWindowStartupTests
{
    private sealed class FakeWindow
    {
        public int Discards { get; private set; }

        public void Discard() => Discards++;
    }

    private sealed class Rig
    {
        public RecordingLog Log { get; } = new();

        public FakeWindow Window { get; } = new();

        public List<string> Calls { get; } = [];

        public (FakeWindow? Window, long Hwnd) Run(string? failAt = null, Exception? failWith = null, bool discardThrows = false)
        {
            var thrown = failWith ?? new InvalidOperationException("fake");
            return OskWindowStartup.Create(
                () =>
                {
                    Calls.Add("create");
                    return failAt == "create" ? throw thrown : Window;
                },
                created =>
                {
                    Calls.Add("handle");
                    return failAt == "handle" ? throw thrown : 0x4242;
                },
                created =>
                {
                    Calls.Add("show");
                    if (failAt == "show")
                    {
                        throw thrown;
                    }
                },
                created =>
                {
                    Calls.Add("discard");
                    created.Discard();
                    if (discardThrows)
                    {
                        throw new InvalidOperationException("close failed");
                    }
                },
                Log);
        }

        public LogEntry OnlyEntry() => Assert.Single(Log.Entries);
    }

    [Fact]
    public void A_healthy_start_returns_the_window_and_its_handle_and_logs_nothing()
    {
        var rig = new Rig();

        var (window, hwnd) = rig.Run();

        Assert.Same(rig.Window, window);
        Assert.Equal(0x4242, hwnd);
        Assert.Equal(["create", "handle", "show"], rig.Calls);
        Assert.Empty(rig.Log.Entries);
        Assert.Equal(0, rig.Window.Discards);
    }

    [Theory]
    [InlineData("create", new[] { "create" }, false)]
    [InlineData("handle", new[] { "create", "handle", "discard" }, true)]
    [InlineData("show", new[] { "create", "handle", "show", "discard" }, true)]
    public void A_failure_at_any_stage_is_one_error_entry_with_the_stage_and_gives_no_window(string stage, string[] calls, bool discarded)
    {
        var rig = new Rig();

        var (window, hwnd) = rig.Run(failAt: stage);

        Assert.Null(window);
        Assert.Equal(0, hwnd);
        Assert.Equal(calls, rig.Calls);
        var entry = rig.OnlyEntry();
        Assert.Equal(LogLevel.Error, entry.Level);
        Assert.Equal("osk", entry.Src);
        Assert.Equal("oskWindowCreateFailed", entry.Msg);
        Assert.NotNull(entry.Data);
        Assert.Equal(stage, entry.Data!["stage"]);
        Assert.Equal(discarded ? 1 : 0, rig.Window.Discards);
    }

    [Fact]
    public void An_exception_of_the_discard_is_swallowed_and_the_start_goes_on()
    {
        var rig = new Rig();

        var (window, hwnd) = rig.Run(failAt: "show", discardThrows: true);

        Assert.Null(window);
        Assert.Equal(0, hwnd);
        Assert.Equal(["oskWindowCreateFailed", "oskWindowDiscardFailed"], rig.Log.Entries.Select(entry => entry.Msg));
        Assert.Equal(1, rig.Window.Discards);

        // Review 11.16: the failed close is a warn with the stage, because a window may still exist.
        var discard = rig.Log.Entries[1];
        Assert.Equal(LogLevel.Warn, discard.Level);
        Assert.Equal("osk", discard.Src);
        Assert.Equal("show", discard.Data!["stage"]);
    }

    [Fact]
    public void Out_of_memory_is_not_swallowed()
    {
        var rig = new Rig();

        Assert.Throws<OutOfMemoryException>(() => rig.Run(failAt: "create", failWith: new OutOfMemoryException()));
        Assert.Empty(rig.Log.Entries);
    }

    [Fact]
    public void The_entry_source_is_the_one_of_the_keyboard_port()
    {
        Assert.Equal(WindowOskPort.Src, OskWindowStartup.Src);
    }
}
