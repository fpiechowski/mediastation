using MediaStation.App.Platform.Window;

namespace MediaStation.Core.Tests;

/// <summary>The window pick from a process tree (<see cref="WindowTreePicker"/>) and the wait for a window (<see cref="WindowWait"/>) that the app hosts share.</summary>
public class WindowTreePickerTests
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
    public void Every_browser_window_of_the_tree_comes_in_the_order_of_the_enumeration()
    {
        WindowInfo[] windows =
        [
            new(1, 11, "Chrome_WidgetWin_1", Visible: true, HasOwner: false),
            new(2, 10, "Chrome_WidgetWin_1", Visible: true, HasOwner: true),
            new(3, 10, "Chrome_WidgetWin_1", Visible: false, HasOwner: false),
            new(4, 10, "Notepad", Visible: true, HasOwner: false),
            new(5, 99, "Chrome_WidgetWin_1", Visible: true, HasOwner: false),
            new(6, 10, "Chrome_WidgetWin_1", Visible: true, HasOwner: false),
        ];

        Assert.Equal([1L, 6L], WindowTreePicker.AllInTree(windows, [new(11, 10)], 10));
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
}
