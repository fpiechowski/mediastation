using MediaStation.App.Update;
using MediaStation.Core.Logging;
using MediaStation.Core.Supervise;
using MediaStation.Core.Tests;

namespace MediaStation.App.Tests;

/// <summary>The start decision of the Updater (AD-17, ticket 11.13): one log entry, and no endpoint, so no request, when the gate or the endpoint says no.</summary>
public class UpdaterSetupTests
{
    private static readonly InstallContext Install = new(@"C:\i", "0.0.0", "Task");

    private const string Repo = "fpiechowski/mediastation";

    [Fact]
    public void An_installed_build_gets_the_github_endpoint_and_no_log_entry()
    {
        var log = new RecordingLog();

        var endpoint = UpdaterSetup.Resolve(Install, devServer: false, Repo, null, log);

        Assert.Equal("https://api.github.com/repos/fpiechowski/mediastation/releases/latest", endpoint!.LatestUrl);
        Assert.Empty(log.Entries);
    }

    [Theory]
    [InlineData(false, true, "notInstalled")]
    [InlineData(false, false, "notInstalled")]
    [InlineData(true, true, "devServer")]
    public void A_closed_gate_gives_no_endpoint_and_one_reason_entry(bool installed, bool devServer, string reason)
    {
        var log = new RecordingLog();

        var endpoint = UpdaterSetup.Resolve(installed ? Install : null, devServer, Repo, null, log);

        Assert.Null(endpoint);
        var entry = Assert.Single(log.Entries);
        Assert.Equal("updateChecksDisabled", entry.Msg);
        Assert.Equal(LogLevel.Info, entry.Level);
        Assert.Equal(reason, entry.Data!["reason"]);
    }

    [Fact]
    public void A_version_folder_name_that_is_not_a_version_closes_the_gate()
    {
        var log = new RecordingLog();

        var endpoint = UpdaterSetup.Resolve(Install with { CurrentVersion = "0.0.0+abc" }, devServer: false, Repo, null, log);

        Assert.Null(endpoint);
        Assert.Equal("currentVersionInvalid", Assert.Single(log.Entries).Data!["reason"]);
    }

    [Fact]
    public void A_loopback_override_is_used_and_logged_once()
    {
        var log = new RecordingLog();

        var endpoint = UpdaterSetup.Resolve(Install, devServer: false, "check-owner/check", "http://localhost:5001", log);

        Assert.Equal("http://localhost:5001/repos/check-owner/check/releases/latest", endpoint!.LatestUrl);
        var entry = Assert.Single(log.Entries);
        Assert.Equal("updateApiOverride", entry.Msg);
        Assert.Equal("http://localhost:5001/repos/check-owner/check/releases/latest", entry.Data!["api"]);
    }

    [Theory]
    [InlineData("https://evil.example")]
    [InlineData("http://localhost:5/x")]
    public void A_bad_override_disables_the_updater_with_a_warning_so_nothing_reaches_github(string value)
    {
        var log = new RecordingLog();

        var endpoint = UpdaterSetup.Resolve(Install, devServer: false, Repo, value, log);

        Assert.Null(endpoint);
        var entry = Assert.Single(log.Entries);
        Assert.Equal(LogLevel.Warn, entry.Level);
        Assert.Equal("updateChecksDisabled", entry.Msg);
        Assert.Equal("apiOverrideInvalid", entry.Data!["reason"]);
    }

    [Fact]
    public void A_repo_that_is_not_owner_slash_name_disables_the_updater_with_a_warning()
    {
        var log = new RecordingLog();

        var endpoint = UpdaterSetup.Resolve(Install, devServer: false, "owner/..", null, log);

        Assert.Null(endpoint);
        Assert.Equal("repoInvalid", Assert.Single(log.Entries).Data!["reason"]);
    }
}
