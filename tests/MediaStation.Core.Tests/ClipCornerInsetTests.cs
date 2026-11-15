using MediaStation.App.Platform.Input;

namespace MediaStation.Core.Tests;

/// <summary>
/// The corner inset of the cursor clip (ticket 8.22, AD-8 "Narożniki") without Win32: the smallest inset that puts the four corner pixels of the narrowed
/// rectangle in the region of the window, measured by the region seam in window coordinates.
/// </summary>
public class ClipCornerInsetTests
{
    /// <summary>A region shaped like the keyboard window: the rectangle with rounded corners of the given radius (the pixels of a circle quarter are in).</summary>
    private static Func<int, int, bool> Rounded(int width, int height, int radius) => (x, y) =>
    {
        if (x < 0 || y < 0 || x >= width || y >= height)
        {
            return false;
        }

        var cx = x < radius ? radius : x >= width - radius ? width - 1 - radius : x;
        var cy = y < radius ? radius : y >= height - radius ? height - 1 - radius : y;
        var dx = x - cx;
        var dy = y - cy;
        return (dx * dx) + (dy * dy) <= radius * radius;
    };

    [Fact]
    public void A_rounded_rectangle_gives_the_smallest_inset_that_puts_the_corners_in_the_region()
    {
        // Radius 44 (the keyboard window on a 200% screen): the diagonal of the arc is at 44 - 44 / sqrt(2) = 12.9 px, so the corner pixel is in from 13.
        var region = Rounded(3392, 664, 44);

        var inset = ClipCornerInset.Of(3392, 664, region);

        Assert.Equal(13, inset);
        Assert.False(region(inset - 1, inset - 1));
        Assert.True(region(inset, inset));
        Assert.True(region(3392 - 1 - inset, 664 - 1 - inset));
    }

    [Fact]
    public void A_rectangle_without_rounding_has_no_inset()
    {
        Assert.Equal(0, ClipCornerInset.Of(300, 100, (x, y) => x >= 0 && y >= 0 && x < 300 && y < 100));
    }

    [Fact]
    public void A_region_with_no_corner_in_reach_has_no_inset()
    {
        // The corners are in only beyond a quarter of the shorter side: the clip would shrink the window too much, so the click rule keeps them.
        Assert.Equal(0, ClipCornerInset.Of(300, 100, (x, y) => x >= 30 && y >= 30 && x < 270 && y < 70));
        Assert.Equal(0, ClipCornerInset.Of(300, 100, (_, _) => false));
    }

    [Fact]
    public void The_search_stops_at_a_quarter_of_the_shorter_side()
    {
        // Corner pixels come into the region at exactly 25 = 100 / 4: still found; at 26 they are out of reach.
        Assert.Equal(25, ClipCornerInset.Of(300, 100, (x, y) => x >= 25 && y >= 25 && x < 275 && y < 75));
        Assert.Equal(0, ClipCornerInset.Of(300, 100, (x, y) => x >= 26 && y >= 26 && x < 274 && y < 74));
    }

    [Fact]
    public void All_four_corners_must_be_in_the_region()
    {
        // Only the bottom right corner is cut: the other three are in at 0, the fourth decides.
        var region = new Func<int, int, bool>((x, y) => x >= 0 && y >= 0 && x < 200 && y < 100 && !(x > 190 && y > 90));

        Assert.Equal(9, ClipCornerInset.Of(200, 100, region));
    }

    [Theory]
    [InlineData(0, 10)]
    [InlineData(10, 0)]
    [InlineData(-5, 10)]
    [InlineData(1, 1)]
    public void An_empty_or_one_pixel_window_has_no_inset(int width, int height)
    {
        Assert.Equal(0, ClipCornerInset.Of(width, height, (_, _) => true));
        Assert.Equal(0, ClipCornerInset.Of(width, height, (_, _) => false));
    }

    [Fact]
    public void A_region_seam_is_required()
    {
        Assert.Throws<ArgumentNullException>(() => ClipCornerInset.Of(10, 10, null!));
    }
}
