using MediaStation.App.Platform.Window;
using MediaStation.Core.Logging;

namespace MediaStation.Core.Tests;

/// <summary>
/// Ticket 11.16 (AD-9, DW-236): the rounded region of the keyboard window with the result of every call checked. <c>SetWindowRgn</c> that returns 0 leaves the
/// region to the caller, which releases it; a region that was never created leaves nothing to release; success hands the region to the system.
/// </summary>
public class OskWindowRegionTests
{
    private sealed class Calls
    {
        public RecordingLog Log { get; } = new();

        public List<(int Left, int Top, int Right, int Bottom, int EllipseWidth, int EllipseHeight)> Created { get; } = [];

        public List<nint> Set { get; } = [];

        public List<nint> Deleted { get; } = [];

        public void Apply(int width, int height, int radius, nint region, bool setResult, bool deleteResult = true) =>
            OskWindowRegion.Apply(
                width,
                height,
                radius,
                (left, top, right, bottom, ellipseWidth, ellipseHeight) =>
                {
                    Created.Add((left, top, right, bottom, ellipseWidth, ellipseHeight));
                    return region;
                },
                handle =>
                {
                    Set.Add(handle);
                    return setResult;
                },
                handle =>
                {
                    Deleted.Add(handle);
                    return deleteResult;
                },
                Log);
    }

    [Fact]
    public void Success_asks_for_the_region_in_the_pixels_given_and_hands_it_to_the_system_without_an_entry()
    {
        var calls = new Calls();

        calls.Apply(3392, 664, 44, 0x77, setResult: true);

        // CreateRoundRectRgn takes an inclusive-exclusive rectangle (+1 on the far edges) and the diameter of the corner ellipse (2 * radius).
        Assert.Equal([(0, 0, 3393, 665, 88, 88)], calls.Created);
        Assert.Equal([(nint)0x77], calls.Set);
        Assert.Empty(calls.Deleted);
        Assert.Empty(calls.Log.Entries);
    }

    [Fact]
    public void A_region_that_was_not_created_is_one_warn_and_nothing_is_set_or_deleted()
    {
        var calls = new Calls();

        calls.Apply(100, 50, 10, region: 0, setResult: true);

        Assert.Empty(calls.Set);
        Assert.Empty(calls.Deleted);
        var entry = Assert.Single(calls.Log.Entries);
        Assert.Equal(LogLevel.Warn, entry.Level);
        Assert.Equal("osk", entry.Src);
        Assert.Equal("oskWindowRegionFailed", entry.Msg);
        Assert.Equal("create", entry.Data!["step"]);
        Assert.Single(entry.Data);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void A_region_the_system_did_not_take_is_deleted_once_and_logged_with_the_result_of_the_delete(bool released)
    {
        var calls = new Calls();

        calls.Apply(100, 50, 10, 0x55, setResult: false, deleteResult: released);

        Assert.Equal([(nint)0x55], calls.Set);
        Assert.Equal([(nint)0x55], calls.Deleted);
        var entry = Assert.Single(calls.Log.Entries);
        Assert.Equal(LogLevel.Warn, entry.Level);
        Assert.Equal("oskWindowRegionFailed", entry.Msg);
        Assert.Equal("set", entry.Data!["step"]);
        Assert.Equal(released, entry.Data["released"]);
    }

    [Theory]
    [InlineData(0, 50)]
    [InlineData(100, 0)]
    [InlineData(-1, 50)]
    public void A_size_that_is_not_positive_does_nothing(int width, int height)
    {
        var calls = new Calls();

        calls.Apply(width, height, 10, 0x55, setResult: true);

        Assert.Empty(calls.Created);
        Assert.Empty(calls.Set);
        Assert.Empty(calls.Deleted);
        Assert.Empty(calls.Log.Entries);
    }

    [Fact]
    public void The_entry_source_is_the_one_of_the_keyboard_port()
    {
        Assert.Equal(WindowOskPort.Src, OskWindowRegion.Src);
    }
}
