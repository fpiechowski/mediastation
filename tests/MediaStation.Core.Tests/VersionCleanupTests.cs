using MediaStation.Core.Supervise;

namespace MediaStation.Core.Tests;

/// <summary>Which version folders the cleanup deletes (AD-17, ticket 11.12): only the older and the rejected ones, never the current or the previous, never one with a live process.</summary>
public class VersionCleanupTests
{
    private static readonly DateTimeOffset At = new(2026, 11, 26, 10, 0, 0, TimeSpan.Zero);

    private static IReadOnlyList<RejectedVersion> Rejected(params string[] versions) =>
        [.. versions.Select(version => new RejectedVersion(version, At, RejectedVersions.NotReady, 3))];

    private static CleanupPlan Plan(
        string current,
        string[] folders,
        string[]? rejected = null,
        string[]? busy = null,
        bool pathsUnknown = false) =>
        VersionCleanup.Plan(current, folders, Rejected(rejected ?? []), busy ?? [], pathsUnknown);

    [Fact]
    public void The_row_of_the_plan_deletes_the_older_and_the_rejected_and_keeps_the_previous_the_higher_and_the_rest()
    {
        var plan = Plan(
            "1.0.1",
            ["0.9.0", "1.0.0", "1.0.1", "1.1.0", "2.0.0", ".1.2.0.partial-x", "install.json"],
            rejected: ["2.0.0"]);

        Assert.Equal("1.0.1", plan.Current);
        Assert.Equal("1.0.0", plan.Previous);
        Assert.Equal(["0.9.0", "2.0.0"], plan.Remove);
        Assert.Empty(plan.Skipped);
    }

    [Fact]
    public void A_rejected_version_is_never_the_previous_one_so_the_next_lower_one_is()
    {
        var plan = Plan("1.0.2", ["0.9.0", "1.0.0", "1.0.1", "1.0.2"], rejected: ["1.0.1"]);

        Assert.Equal("1.0.0", plan.Previous);
        Assert.Equal(["0.9.0", "1.0.1"], plan.Remove);
    }

    [Fact]
    public void After_a_downgrade_the_higher_versions_stay_and_only_the_lower_ones_go()
    {
        var plan = Plan("1.0.0", ["0.8.0", "0.9.0", "1.0.0", "1.1.0", "1.2.0"]);

        Assert.Equal("0.9.0", plan.Previous);
        Assert.Equal(["0.8.0"], plan.Remove);
    }

    [Fact]
    public void The_order_is_semver_so_a_prerelease_is_older_than_its_release_and_ten_is_above_nine()
    {
        var plan = Plan("1.0.10", ["1.0.0-rc.1", "1.0.0", "1.0.9", "1.0.10"]);

        Assert.Equal("1.0.9", plan.Previous);
        Assert.Equal(["1.0.0-rc.1", "1.0.0"], plan.Remove);
    }

    [Fact]
    public void A_folder_with_a_live_process_is_skipped_with_a_reason_and_the_others_still_go()
    {
        var plan = Plan("1.0.1", ["0.8.0", "0.9.0", "1.0.0", "1.0.1"], busy: ["0.9.0"]);

        Assert.Equal(["0.8.0"], plan.Remove);
        Assert.Equal([new CleanupSkip("0.9.0", VersionCleanup.ProcessRunning)], plan.Skipped);
    }

    [Fact]
    public void A_busy_current_or_previous_version_is_not_a_skip_because_it_is_never_a_candidate()
    {
        var plan = Plan("1.0.1", ["0.9.0", "1.0.0", "1.0.1"], busy: ["1.0.0", "1.0.1", "0.9.0"]);

        Assert.Empty(plan.Remove);
        Assert.Equal([new CleanupSkip("0.9.0", VersionCleanup.ProcessRunning)], plan.Skipped);
    }

    [Fact]
    public void When_a_process_path_is_unknown_nothing_is_removed_and_each_candidate_says_why()
    {
        var plan = Plan("1.0.1", ["0.8.0", "0.9.0", "1.0.0", "1.0.1", "2.0.0"], rejected: ["2.0.0"], pathsUnknown: true);

        Assert.Empty(plan.Remove);
        Assert.Equal(
            [
                new CleanupSkip("0.8.0", VersionCleanup.ProcessPathUnknown),
                new CleanupSkip("0.9.0", VersionCleanup.ProcessPathUnknown),
                new CleanupSkip("2.0.0", VersionCleanup.ProcessPathUnknown),
            ],
            plan.Skipped);
    }

    [Fact]
    public void Names_are_compared_without_regard_to_case_and_a_name_listed_twice_counts_once()
    {
        var plan = Plan("1.0.1-RC.1", ["1.0.0-rc.1", "1.0.0-RC.1", "1.0.1-rc.1", "0.9.0"], busy: ["0.9.0"]);

        Assert.Equal([new CleanupSkip("0.9.0", VersionCleanup.ProcessRunning)], plan.Skipped);
        Assert.Empty(plan.Remove);
        Assert.Equal("1.0.0-rc.1", plan.Previous);
    }

    [Fact]
    public void Only_the_version_folder_names_are_candidates()
    {
        var plan = Plan("1.0.1", ["0.8.0", "0.9.0", "backup", "1.0", "..", "1.0.0.0", ".1.0.0.partial-1", "logs", "config"]);

        Assert.Equal(["0.8.0"], plan.Remove);
        Assert.Equal("0.9.0", plan.Previous);
    }

    [Fact]
    public void A_current_version_that_is_not_a_name_removes_nothing()
    {
        var plan = Plan("not-a-version", ["0.9.0", "1.0.0"]);

        Assert.Empty(plan.Remove);
        Assert.Null(plan.Previous);
    }

    [Fact]
    public void An_install_root_with_only_the_current_version_has_nothing_to_remove_and_no_previous()
    {
        var plan = Plan("1.0.1", ["1.0.1"]);

        Assert.Empty(plan.Remove);
        Assert.Empty(plan.Skipped);
        Assert.Null(plan.Previous);
    }
}
