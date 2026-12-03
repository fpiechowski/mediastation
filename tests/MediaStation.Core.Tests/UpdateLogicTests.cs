using MediaStation.Core.Config;
using MediaStation.Core.Supervise;
using MediaStation.Core.Update;

namespace MediaStation.Core.Tests;

/// <summary>The pure logic of the Updater (AD-17, ticket 11.13): the gate, the endpoint, the release JSON, the offer decision and the <c>.sha256</c> format.</summary>
public class UpdateLogicTests
{
    private const string Repo = "check-owner/mediastation-check";

    private static readonly UpdateEndpoint Github = Assert.IsType<RequestParse<UpdateEndpoint>.Parsed>(UpdateEndpoint.Resolve("fpiechowski/mediastation", null)).Value;

    private static readonly UpdateEndpoint Local = Assert.IsType<RequestParse<UpdateEndpoint>.Parsed>(UpdateEndpoint.Resolve(Repo, "http://localhost:5001")).Value;

    private static string Zip(string version) => $"MediaStation-{version}-win-x64.zip";

    private static GitHubRelease Release(string tag, bool draft = false, bool prerelease = false, string? origin = null, bool sha = true)
    {
        var v = tag.TrimStart('v');
        var prefix = origin ?? "https://github.com/fpiechowski/mediastation/releases/download/" + tag + "/";
        var assets = new List<ReleaseAsset> { new(Zip(v), prefix + Zip(v)) };
        if (sha)
        {
            assets.Add(new ReleaseAsset(Zip(v) + ".sha256", prefix + Zip(v) + ".sha256"));
        }

        return new GitHubRelease(tag, draft, prerelease, assets);
    }

    private static string ReasonOf(RequestParse<UpdateOffer> decision) => Assert.IsType<RequestParse<UpdateOffer>.Invalid>(decision).Reason;

    // ── UpdateGate ──────────────────────────────────────────────────────────────

    [Fact]
    public void The_gate_opens_only_for_an_installed_non_dev_build_with_a_valid_version_name()
    {
        var install = new InstallContext(@"C:\i", "0.0.0", "Task");

        Assert.Null(UpdateGate.Reason(install, devServer: false));
        Assert.Equal("notInstalled", UpdateGate.Reason(null, devServer: false));
        Assert.Equal("notInstalled", UpdateGate.Reason(null, devServer: true));
        Assert.Equal("devServer", UpdateGate.Reason(install, devServer: true));
        Assert.Equal("currentVersionInvalid", UpdateGate.Reason(install with { CurrentVersion = "1.0" }, devServer: false));
        Assert.Equal("currentVersionInvalid", UpdateGate.Reason(install with { CurrentVersion = "0.0.0+abc" }, devServer: false));
    }

    // ── UpdateEndpoint ──────────────────────────────────────────────────────────

    [Fact]
    public void Without_an_override_the_api_is_github_and_assets_must_sit_under_the_repo_downloads()
    {
        Assert.Equal("https://api.github.com/repos/fpiechowski/mediastation/releases/latest", Github.LatestUrl);
        Assert.False(Github.IsOverride);
        Assert.True(Github.IsAllowedAsset("https://github.com/fpiechowski/mediastation/releases/download/v1.0.0/MediaStation-1.0.0-win-x64.zip"));
        Assert.True(Github.IsAllowedAsset("https://github.com/FPiechowski/MediaStation/releases/download/v1.0.0/x.zip"));
        Assert.False(Github.IsAllowedAsset("https://github.com/other/mediastation/releases/download/v1.0.0/x.zip"));
        Assert.False(Github.IsAllowedAsset("https://github.com/fpiechowski/mediastation/releases/download/../../../evil/x.zip"));
        Assert.False(Github.IsAllowedAsset("http://github.com/fpiechowski/mediastation/releases/download/v1.0.0/x.zip"));
        Assert.False(Github.IsAllowedAsset("https://evil.example/fpiechowski/mediastation/releases/download/v1.0.0/x.zip"));
        Assert.False(Github.IsAllowedAsset("https://user@github.com/fpiechowski/mediastation/releases/download/v1.0.0/x.zip"));
        Assert.False(Github.IsAllowedAsset(null));
        Assert.False(Github.IsAllowedAsset("/releases/download/v1.0.0/x.zip"));
    }

    [Theory]
    [InlineData("http://localhost:1/")]
    [InlineData("http://127.0.0.1:5/")]
    [InlineData("http://[::1]:5")]
    [InlineData("http://localhost:65535")]
    public void A_loopback_origin_override_moves_the_api_and_the_asset_origin(string value)
    {
        var parsed = Assert.IsType<RequestParse<UpdateEndpoint>.Parsed>(UpdateEndpoint.Resolve(Repo, value));
        var origin = value.TrimEnd('/');

        Assert.Equal($"{origin}/repos/{Repo}/releases/latest", parsed.Value.LatestUrl);
        Assert.True(parsed.Value.IsOverride);
        Assert.True(parsed.Value.IsAllowedAsset(origin + "/download/MediaStation-0.0.1-win-x64.zip"));
        Assert.False(parsed.Value.IsAllowedAsset("https://github.com/check-owner/mediastation-check/releases/download/v0.0.1/x.zip"));
        Assert.False(parsed.Value.IsAllowedAsset("http://localhost:2/download/x.zip"));
    }

    [Fact]
    public void The_override_origin_is_written_as_uri_writes_it_so_assets_at_the_normalised_address_are_allowed()
    {
        var defaultPort = Assert.IsType<RequestParse<UpdateEndpoint>.Parsed>(UpdateEndpoint.Resolve(Repo, "http://localhost:80")).Value;
        Assert.Equal($"http://localhost/repos/{Repo}/releases/latest", defaultPort.LatestUrl);
        Assert.True(defaultPort.IsAllowedAsset("http://localhost/download/x.zip"));
        Assert.True(defaultPort.IsAllowedAsset("http://localhost:80/download/x.zip"));

        var zeros = Assert.IsType<RequestParse<UpdateEndpoint>.Parsed>(UpdateEndpoint.Resolve(Repo, "http://localhost:05001")).Value;
        Assert.Equal($"http://localhost:5001/repos/{Repo}/releases/latest", zeros.LatestUrl);
        Assert.True(zeros.IsAllowedAsset("http://localhost:5001/download/x.zip"));
    }

    [Fact]
    public void A_port_above_65535_gives_no_endpoint()
    {
        Assert.Equal("apiOverrideInvalid", Assert.IsType<RequestParse<UpdateEndpoint>.Invalid>(UpdateEndpoint.Resolve(Repo, "http://localhost:99999")).Reason);
    }

    [Theory]
    [InlineData("https://github.com/fpiechowski/mediastation/releases/download/%2e%2e/%2e%2e/evil/x.zip")]
    [InlineData("https://github.com/fpiechowski/mediastation/releases/download/..\\..\\x.zip")]
    [InlineData("https://github.com:444/fpiechowski/mediastation/releases/download/v1/x.zip")]
    public void An_asset_address_that_climbs_out_of_the_downloads_folder_or_changes_the_port_is_not_allowed(string url)
    {
        Assert.False(Github.IsAllowedAsset(url));
    }

    [Fact]
    public void An_asset_address_with_the_explicit_https_port_and_a_query_stays_allowed_under_the_downloads_folder()
    {
        Assert.True(Github.IsAllowedAsset("https://github.com:443/fpiechowski/mediastation/releases/download/v1/x.zip?token=1"));
    }

    [Theory]
    [InlineData("https://evil.example")]
    [InlineData("https://localhost:5")]
    [InlineData("http://localhost:5/x")]
    [InlineData("http://u@localhost:5")]
    [InlineData("ftp://localhost")]
    [InlineData("http://localhost")]
    [InlineData("http://localhost:5?x=1")]
    [InlineData("http://example.com:5")]
    [InlineData(" http://localhost:5")]
    public void Any_other_override_value_gives_no_endpoint(string value)
    {
        var invalid = Assert.IsType<RequestParse<UpdateEndpoint>.Invalid>(UpdateEndpoint.Resolve(Repo, value));

        Assert.Equal("apiOverrideInvalid", invalid.Reason);
    }

    [Fact]
    public void An_override_with_a_trailing_newline_gives_no_endpoint()
    {
        Assert.Equal("apiOverrideInvalid", Assert.IsType<RequestParse<UpdateEndpoint>.Invalid>(UpdateEndpoint.Resolve(Repo, "http://localhost:5\n")).Reason);
    }

    [Theory]
    [InlineData("")]
    [InlineData("a b/c")]
    [InlineData("owner/..")]
    [InlineData("owner/")]
    [InlineData(null)]
    public void A_repo_that_is_not_owner_slash_name_gives_no_endpoint(string? repo)
    {
        Assert.Equal("repoInvalid", Assert.IsType<RequestParse<UpdateEndpoint>.Invalid>(UpdateEndpoint.Resolve(repo, null)).Reason);
    }

    [Fact]
    public void An_empty_override_is_no_override()
    {
        Assert.False(Assert.IsType<RequestParse<UpdateEndpoint>.Parsed>(UpdateEndpoint.Resolve(Repo, "")).Value.IsOverride);
    }

    // ── GitHubRelease ───────────────────────────────────────────────────────────

    [Fact]
    public void A_release_json_gives_the_tag_the_flags_and_the_assets()
    {
        const string json = """
            {"tag_name":"v0.0.1","draft":false,"prerelease":true,"name":"x","assets":[
              {"name":"a.zip","browser_download_url":"https://h/a.zip","size":3},
              {"name":"b","browser_download_url":5},
              {"name":"a.zip.sha256","browser_download_url":"https://h/a.zip.sha256"}]}
            """;

        var release = Assert.IsType<RequestParse<GitHubRelease>.Parsed>(GitHubRelease.Parse(json)).Value;

        Assert.Equal("v0.0.1", release.Tag);
        Assert.False(release.Draft);
        Assert.True(release.Prerelease);
        Assert.Equal([new ReleaseAsset("a.zip", "https://h/a.zip"), new ReleaseAsset("a.zip.sha256", "https://h/a.zip.sha256")], release.Assets);
    }

    [Theory]
    [InlineData("not json")]
    [InlineData("")]
    [InlineData("[]")]
    [InlineData("{}")]
    [InlineData("""{"tag_name":5}""")]
    [InlineData("""{"tag_name":""}""")]
    public void A_text_that_is_not_a_release_is_invalid(string json)
    {
        Assert.Equal("invalidRelease", Assert.IsType<RequestParse<GitHubRelease>.Invalid>(GitHubRelease.Parse(json)).Reason);
    }

    [Fact]
    public void A_release_without_flags_or_assets_is_a_release_with_none()
    {
        var release = Assert.IsType<RequestParse<GitHubRelease>.Parsed>(GitHubRelease.Parse("""{"tag_name":"v1.0.0"}""")).Value;

        Assert.False(release.Draft);
        Assert.False(release.Prerelease);
        Assert.Empty(release.Assets);
    }

    // ── UpdateOffer ─────────────────────────────────────────────────────────────

    [Fact]
    public void A_newer_release_is_offered_with_its_two_assets()
    {
        var release = Release("v0.0.1");

        var offer = Assert.IsType<RequestParse<UpdateOffer>.Parsed>(UpdateOffer.Decide("0.0.0", release, [], Github)).Value;

        Assert.Equal("0.0.1", offer.Version);
        Assert.Equal("MediaStation-0.0.1-win-x64.zip", offer.ZipName);
        Assert.Equal(release.Assets[0].Url, offer.ZipUrl);
        Assert.Equal(release.Assets[1].Url, offer.ShaUrl);
    }

    [Fact]
    public void A_newer_release_from_the_local_server_is_offered_with_the_override_origin()
    {
        var release = Release("v0.0.1", origin: "http://localhost:5001/download/");

        Assert.IsType<RequestParse<UpdateOffer>.Parsed>(UpdateOffer.Decide("0.0.0-check.1", release, [], Local));
    }

    [Theory]
    [InlineData("0.0.0", "v0.0.0", "notNewer")]
    [InlineData("0.0.0", "v0.0.0-rc.1", "notNewer")]
    [InlineData("1.2.3", "v1.2.2", "notNewer")]
    [InlineData("0.0.0-check.1", "v0.0.0-check.1", "notNewer")]
    [InlineData("0.0.0", "vfoo", "badTag")]
    [InlineData("0.0.0", "0.0.1", "badTag")]
    [InlineData("0.0.0", "v0.0", "badTag")]
    [InlineData("0.0.0", "v", "badTag")]
    public void A_release_that_is_not_newer_or_has_a_bad_tag_is_not_offered(string current, string tag, string reason)
    {
        Assert.Equal(reason, ReasonOf(UpdateOffer.Decide(current, Release(tag), [], Github)));
    }

    [Fact]
    public void A_draft_and_a_prerelease_are_not_offered()
    {
        Assert.Equal("draft", ReasonOf(UpdateOffer.Decide("0.0.0", Release("v0.0.1", draft: true), [], Github)));
        Assert.Equal("prerelease", ReasonOf(UpdateOffer.Decide("0.0.0", Release("v0.0.1", prerelease: true), [], Github)));
    }

    // ── The update channel (AD-17, backlog-31) ───────────────────────────────────

    private static string OfferedVersion(RequestParse<UpdateOffer> decision) => Assert.IsType<RequestParse<UpdateOffer>.Parsed>(decision).Value.Version;

    [Fact]
    public void On_the_release_channel_and_by_default_a_prerelease_is_still_rejected()
    {
        var release = Release("v0.0.1-rc.1", prerelease: true);

        Assert.Equal("prerelease", ReasonOf(UpdateOffer.Decide("0.0.0", release, [], Github)));
        Assert.Equal("prerelease", ReasonOf(UpdateOffer.Decide("0.0.0", release, [], Github, UpdateChannel.Release)));
    }

    [Fact]
    public void On_the_prerelease_channel_a_newer_prerelease_is_offered()
    {
        var decision = UpdateOffer.Decide("0.0.0", Release("v0.0.1-rc.1", prerelease: true), [], Github, UpdateChannel.Prerelease);

        Assert.Equal("0.0.1-rc.1", OfferedVersion(decision));
    }

    [Fact]
    public void A_higher_release_wins_over_a_lower_prerelease()
    {
        var candidate = Release("v1.2.0-rc1", prerelease: true);
        var final = Release("v1.2.0");

        Assert.Equal("1.2.0", OfferedVersion(UpdateOffer.Choose("1.1.0", [candidate, final], [], Github)));
        Assert.Equal("1.2.0", OfferedVersion(UpdateOffer.Choose("1.1.0", [final, candidate], [], Github)));
    }

    [Fact]
    public void A_draft_is_skipped_and_never_offered_on_the_prerelease_channel()
    {
        var draft = Release("v0.0.2", draft: true);
        var candidate = Release("v0.0.1-rc.1", prerelease: true);

        Assert.Equal("0.0.1-rc.1", OfferedVersion(UpdateOffer.Choose("0.0.0", [draft, candidate], [], Github)));
        Assert.Equal("draft", ReasonOf(UpdateOffer.Choose("0.0.0", [draft], [], Github)));
        Assert.Equal("draft", ReasonOf(UpdateOffer.Decide("0.0.0", draft, [], Github, UpdateChannel.Prerelease)));
    }

    [Fact]
    public void Choosing_never_goes_back_below_the_current_version()
    {
        // The instance runs a prerelease 1.3.0-rc1 and the channel is changed to release.
        Assert.Equal("notNewer", ReasonOf(UpdateOffer.Decide("1.3.0-rc1", Release("v1.2.0"), [], Github, UpdateChannel.Release)));
        Assert.Equal("notNewer", ReasonOf(UpdateOffer.Choose("1.3.0-rc1", [Release("v1.2.0"), Release("v1.2.1-rc1", prerelease: true)], [], Github)));
        Assert.Equal("1.3.0", OfferedVersion(UpdateOffer.Decide("1.3.0-rc1", Release("v1.3.0"), [], Github, UpdateChannel.Release)));
        Assert.Equal("1.3.0", OfferedVersion(UpdateOffer.Choose("1.3.0-rc1", [Release("v1.3.0-rc1", prerelease: true), Release("v1.3.0")], [], Github)));
    }

    [Fact]
    public void When_nothing_is_offered_the_reason_is_that_of_the_highest_version()
    {
        Assert.Equal("noAssets", ReasonOf(UpdateOffer.Choose("0.0.0", [Release("v0.0.3", sha: false), Release("v0.0.2", prerelease: true, sha: false)], [], Github)));
        Assert.Equal("noAssets", ReasonOf(UpdateOffer.Choose("0.0.0", [Release("v0.0.2", prerelease: true, sha: false), Release("v0.0.3", sha: false)], [], Github)));
        // A release that cannot be offered does not hide a lower one that can.
        Assert.Equal("0.0.2", OfferedVersion(UpdateOffer.Choose("0.0.0", [Release("v0.0.3", sha: false), Release("v0.0.2", prerelease: true)], [], Github)));
        Assert.Equal("badTag", ReasonOf(UpdateOffer.Choose("0.0.0", [Release("vfoo"), Release("v0.0")], [], Github)));
        Assert.Equal("badTag", ReasonOf(UpdateOffer.Choose("0.0.0", [], [], Github)));
        Assert.Equal("rejectedUnreadable", ReasonOf(UpdateOffer.Choose("0.0.0", [Release("v0.0.1", prerelease: true)], null, Github)));
        Assert.Equal("assetUrlRejected", ReasonOf(UpdateOffer.Choose("0.0.0", [Release("v0.0.1", origin: "https://evil.example/")], [], Github)));

        // A version on the rejected list does not hide the next lower one.
        var rejected = new List<RejectedVersion> { new("0.0.3", DateTimeOffset.UnixEpoch, RejectedVersions.NotReady, 3) };
        Assert.Equal("0.0.2", OfferedVersion(UpdateOffer.Choose("0.0.0", [Release("v0.0.3"), Release("v0.0.2", prerelease: true)], rejected, Github)));
    }

    [Fact]
    public void The_releases_url_is_the_list_of_thirty_on_the_same_origin()
    {
        Assert.Equal("https://api.github.com/repos/fpiechowski/mediastation/releases?per_page=30", Github.ReleasesUrl);
        Assert.Equal($"http://localhost:5001/repos/{Repo}/releases?per_page=30", Local.ReleasesUrl);
    }

    [Fact]
    public void A_release_list_json_gives_the_releases_and_anything_else_is_invalid()
    {
        var two = GitHubRelease.ParseList("""[{"tag_name":"v0.0.2","prerelease":true},{"tag_name":"v0.0.1","draft":true}]""");
        var releases = Assert.IsType<RequestParse<IReadOnlyList<GitHubRelease>>.Parsed>(two).Value;

        Assert.Equal(["v0.0.2", "v0.0.1"], releases.Select(r => r.Tag));
        Assert.True(releases[0].Prerelease);
        Assert.True(releases[1].Draft);
        Assert.Empty(Assert.IsType<RequestParse<IReadOnlyList<GitHubRelease>>.Parsed>(GitHubRelease.ParseList("[]")).Value);

        foreach (var text in new[] { "{}", "[5]", """[{"tag_name":5}]""", "not json", """[{"tag_name":"v0.0.1"},{}]""" })
        {
            Assert.Equal(GitHubRelease.InvalidRelease, Assert.IsType<RequestParse<IReadOnlyList<GitHubRelease>>.Invalid>(GitHubRelease.ParseList(text)).Reason);
        }
    }

    [Fact]
    public void A_version_on_the_rejected_list_is_not_offered_and_an_unreadable_list_offers_nothing()
    {
        var rejected = new List<RejectedVersion> { new("0.0.1", DateTimeOffset.UnixEpoch, RejectedVersions.NotReady, 3) };

        Assert.Equal("rejected", ReasonOf(UpdateOffer.Decide("0.0.0", Release("v0.0.1"), rejected, Github)));
        Assert.Equal("rejectedUnreadable", ReasonOf(UpdateOffer.Decide("0.0.0", Release("v0.0.1"), null, Github)));

        // Another version on the list does not block this one.
        Assert.IsType<RequestParse<UpdateOffer>.Parsed>(UpdateOffer.Decide("0.0.0", Release("v0.0.2"), rejected, Github));
    }

    [Fact]
    public void A_release_without_both_assets_or_with_a_foreign_address_is_not_offered()
    {
        Assert.Equal("noAssets", ReasonOf(UpdateOffer.Decide("0.0.0", Release("v0.0.1", sha: false), [], Github)));
        Assert.Equal("noAssets", ReasonOf(UpdateOffer.Decide("0.0.0", new GitHubRelease("v0.0.1", false, false, []), [], Github)));
        Assert.Equal("assetUrlRejected", ReasonOf(UpdateOffer.Decide("0.0.0", Release("v0.0.1", origin: "https://evil.example/"), [], Github)));
        Assert.Equal("assetUrlRejected", ReasonOf(UpdateOffer.Decide("0.0.0", Release("v0.0.1"), [], Local)));
    }

    // ── Sha256File ──────────────────────────────────────────────────────────────

    private const string Sum = "0123456789abcdef0123456789abcdef0123456789abcdef0123456789ABCDEF";

    private const string ZipFileName = "MediaStation-0.0.1-win-x64.zip";

    [Theory]
    [InlineData("  MediaStation-0.0.1-win-x64.zip\n")]
    [InlineData("  MediaStation-0.0.1-win-x64.zip\r\n")]
    [InlineData("  MediaStation-0.0.1-win-x64.zip")]
    public void A_sha256_file_with_one_line_for_the_zip_gives_the_sum_in_lower_case(string tail)
    {
        var parsed = Assert.IsType<RequestParse<string>.Parsed>(Sha256File.Parse(Sum + tail, ZipFileName));

        Assert.Equal(Sum.ToLowerInvariant(), parsed.Value);
    }

    [Theory]
    [InlineData("")]
    [InlineData("\n")]
    [InlineData("abc  MediaStation-0.0.1-win-x64.zip\n")]
    [InlineData("zz23456789abcdef0123456789abcdef0123456789abcdef0123456789ABCDEF  MediaStation-0.0.1-win-x64.zip\n")]
    [InlineData("0123456789abcdef0123456789abcdef0123456789abcdef0123456789ABCDEF MediaStation-0.0.1-win-x64.zip\n")]
    [InlineData("0123456789abcdef0123456789abcdef0123456789abcdef0123456789ABCDEF  other.zip\n")]
    [InlineData("0123456789abcdef0123456789abcdef0123456789abcdef0123456789ABCDEF  MediaStation-0.0.1-win-x64.zip\n0123456789abcdef0123456789abcdef0123456789abcdef0123456789ABCDEF  MediaStation-0.0.1-win-x64.zip\n")]
    [InlineData("0123456789abcdef0123456789abcdef0123456789abcdef0123456789ABCDEF  MediaStation-0.0.1-win-x64.zip\n\n")]
    public void A_sha256_file_that_is_not_exactly_one_line_for_the_zip_is_invalid(string text)
    {
        Assert.Equal("checksumFileInvalid", Assert.IsType<RequestParse<string>.Invalid>(Sha256File.Parse(text, ZipFileName)).Reason);
    }
}
