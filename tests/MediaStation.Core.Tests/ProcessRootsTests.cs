using MediaStation.App.Platform.System;

namespace MediaStation.Core.Tests;

/// <summary><see cref="ProcessRoots"/>: the choice of a host app's root processes in a process snapshot (ticket 10.12).</summary>
public class ProcessRootsTests
{
    [Fact]
    public void A_match_whose_parent_matches_too_is_dropped_and_the_parent_stays()
    {
        KeyValuePair<int, int>[] parentOf = [new(30, 10), new(20, 10), new(10, 1), new(40, 5)];

        var roots = ProcessRoots.Topmost(new HashSet<int> { 10, 20, 30, 40 }, parentOf);

        Assert.Equal([10, 40], roots);
    }

    [Fact]
    public void A_match_without_a_parent_entry_is_a_root_and_the_result_is_in_pid_order()
    {
        KeyValuePair<int, int>[] parentOf = [new(7, 1)];

        var roots = ProcessRoots.Topmost(new HashSet<int> { 90, 7, 50 }, parentOf);

        Assert.Equal([7, 50, 90], roots);
    }

    [Fact]
    public void A_repeated_pid_in_the_snapshot_takes_its_last_entry()
    {
        // The last entry decides: in the first list 20 is a child of the match 10, in the second its parent is not a match.
        KeyValuePair<int, int>[] childLast = [new(20, 3), new(20, 10)];
        KeyValuePair<int, int>[] rootLast = [new(20, 10), new(20, 3)];

        Assert.Equal([10], ProcessRoots.Topmost(new HashSet<int> { 10, 20 }, childLast));
        Assert.Equal([10, 20], ProcessRoots.Topmost(new HashSet<int> { 10, 20 }, rootLast));
    }

    [Fact]
    public void Nothing_matching_gives_no_roots()
    {
        Assert.Empty(ProcessRoots.Topmost(new HashSet<int>(), [new(2, 1)]));
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("bad\0path")]
    public void A_missing_blank_or_invalid_path_has_no_full_path(string? path)
    {
        Assert.False(ProcessRoots.TryFullPath(path, out var full));
        Assert.Equal(string.Empty, full);
    }

    [Fact]
    public void A_valid_path_is_normalised_to_its_full_form()
    {
        Assert.True(ProcessRoots.TryFullPath(@"C:\Apps\Plex\..\Plex\Plex.exe", out var full));
        Assert.Equal(@"C:\Apps\Plex\Plex.exe", full);
    }
}
