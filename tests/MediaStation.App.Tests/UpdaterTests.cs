using System.Collections.Concurrent;
using System.IO;
using System.IO.Compression;
using System.Security.Cryptography;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using MediaStation.App.Update;
using MediaStation.Core.Config;
using MediaStation.Core.Contracts;
using MediaStation.Core.Logging;
using MediaStation.Core.Supervise;
using MediaStation.Core.Tests;
using MediaStation.Core.Update;

namespace MediaStation.App.Tests;

/// <summary>The Updater (AD-4, AD-17, ticket 11.13) on a fake transport and a temporary install root: no network, no process, no scheduled task.</summary>
public sealed class UpdaterTests : IDisposable
{
    private const string Repo = "check-owner/mediastation-check";
    private const string Origin = "http://localhost:5001";
    private const string Current = "0.0.0";
    private const string Next = "0.0.1";

    private readonly string _root = Path.Combine(Path.GetTempPath(), "ms-updater-" + Guid.NewGuid().ToString("N"));
    private readonly RecordingLog _log = new();
    private readonly ConcurrentQueue<IOrchestratorMessage> _posted = new();
    private readonly FakeTransport _transport = new();
    private readonly UpdateEndpoint _endpoint = Assert.IsType<RequestParse<UpdateEndpoint>.Parsed>(UpdateEndpoint.Resolve(Repo, Origin)).Value;
    private readonly List<Updater> _updaters = [];

    private string InstallRoot => Path.Combine(_root, "install");

    private string Staging => Path.Combine(_root, "data", "staging");

    private string? _rejectedText;
    private Exception? _rejectedFails;

    public UpdaterTests()
    {
        Directory.CreateDirectory(Path.Combine(InstallRoot, Current));
        File.WriteAllText(Path.Combine(InstallRoot, Current, "MediaStation.exe"), "current");
    }

    public void Dispose()
    {
        foreach (var updater in _updaters)
        {
            updater.Dispose();
        }

        if (Directory.Exists(_root))
        {
            Directory.Delete(_root, recursive: true);
        }
    }

    private Updater Create(TimeSpan? checkTimeout = null, TimeSpan? downloadTimeout = null, Action<IOrchestratorMessage>? onPost = null, UpdateChannel channel = UpdateChannel.Release)
    {
        var updater = new Updater(
            _endpoint,
            Current,
            InstallRoot,
            Staging,
            () => _rejectedFails is null ? _rejectedText : throw _rejectedFails,
            _transport,
            message =>
            {
                onPost?.Invoke(message);
                _posted.Enqueue(message);
            },
            _log,
            checkTimeout,
            downloadTimeout,
            channel);
        _updaters.Add(updater);
        return updater;
    }

    // ── Fixtures ────────────────────────────────────────────────────────────────

    private static byte[] ZipBytes(string version, bool withExe = true)
    {
        using var stream = new MemoryStream();
        using (var archive = new ZipArchive(stream, ZipArchiveMode.Create, leaveOpen: true))
        {
            if (withExe)
            {
                Write(archive, "MediaStation.exe", "exe " + version);
            }

            Write(archive, "page/runtime.js", "js " + version);
        }

        return stream.ToArray();
    }

    private static void Write(ZipArchive archive, string name, string text)
    {
        var entry = archive.CreateEntry(name);
        using var writer = new StreamWriter(entry.Open(), new UTF8Encoding(false));
        writer.Write(text);
    }

    private static string ZipName(string version) => $"MediaStation-{version}-win-x64.zip";

    private static string Sum(byte[] bytes) => Convert.ToHexStringLower(SHA256.HashData(bytes));

    private static string ReleaseJson(string tag, bool draft = false, bool prerelease = false, bool assets = true)
    {
        var version = tag.TrimStart('v');
        var list = assets
            ? $$"""[{"name":"{{ZipName(version)}}","browser_download_url":"{{Origin}}/download/{{ZipName(version)}}"},{"name":"{{ZipName(version)}}.sha256","browser_download_url":"{{Origin}}/download/{{ZipName(version)}}.sha256"}]"""
            : "[]";
        return $$"""{"tag_name":"{{tag}}","draft":{{draft.ToString().ToLowerInvariant()}},"prerelease":{{prerelease.ToString().ToLowerInvariant()}},"assets":{{list}}}""";
    }

    /// <summary>A server that offers <paramref name="version"/> with a good package; returns the zip bytes.</summary>
    private byte[] Serve(string version = Next, string? shaText = null, byte[]? zip = null)
    {
        var bytes = zip ?? ZipBytes(version);
        _transport.LatestJson = ReleaseJson("v" + version);
        _transport.Files[ZipName(version)] = bytes;
        _transport.Files[ZipName(version) + ".sha256"] = Encoding.UTF8.GetBytes(shaText ?? $"{Sum(bytes)}  {ZipName(version)}\n");
        return bytes;
    }

    /// <summary>A server whose list of releases holds <paramref name="tags"/> (a tag with a <c>-</c> is a prerelease), each with a good package; returns the zip bytes of the last one.</summary>
    private byte[] ServeList(params string[] tags)
    {
        _transport.ListJson = "[" + string.Join(",", tags.Select(tag => ReleaseJson(tag, prerelease: tag.Contains('-')))) + "]";
        byte[] bytes = [];
        foreach (var version in tags.Select(tag => tag.TrimStart('v')))
        {
            bytes = ZipBytes(version);
            _transport.Files[ZipName(version)] = bytes;
            _transport.Files[ZipName(version) + ".sha256"] = Encoding.UTF8.GetBytes($"{Sum(bytes)}  {ZipName(version)}\n");
        }

        return bytes;
    }

    private async Task<T> PostedAsync<T>()
        where T : IOrchestratorMessage
    {
        T? found = default;
        await TestWait.UntilAsync(
            () => (found = _posted.OfType<T>().FirstOrDefault()) is not null,
            () => $"No {typeof(T).Name} was posted. Log: {string.Join(", ", _log.Messages())}",
            pollMs: 25,
            ct: TestContext.Current.CancellationToken);
        return found!;
    }

    private async Task<LogEntry> LoggedAsync(string msg)
    {
        LogEntry? found = null;
        await TestWait.UntilAsync(
            () => (found = _log.Entries.FirstOrDefault(entry => entry.Msg == msg)) is not null,
            () => $"No log entry {msg}. Log: {string.Join(", ", _log.Messages())}",
            pollMs: 25,
            ct: TestContext.Current.CancellationToken);
        return found!;
    }

    /// <summary>The hidden folders in the install root and the files in staging: what a download must not leave behind.</summary>
    private string[] Leftovers()
    {
        var staged = Directory.Exists(Staging) ? Directory.GetFiles(Staging) : [];
        return [.. Directory.GetDirectories(InstallRoot, ".*"), .. staged];
    }

    private void AssertNothingLeft(string version = Next)
    {
        Assert.False(Directory.Exists(Path.Combine(InstallRoot, version)));
        Assert.Empty(Directory.GetDirectories(InstallRoot, ".*"));
        Assert.True(!Directory.Exists(Staging) || Directory.GetFiles(Staging).Length == 0, "staging holds a file");
    }

    // ── Check ───────────────────────────────────────────────────────────────────

    [Fact]
    public async Task A_newer_release_posts_update_available_and_logs_the_check()
    {
        Serve();

        Create().Check(new CheckForUpdate(0));

        Assert.Equal(new UpdateAvailable(Next), await PostedAsync<UpdateAvailable>());
        var check = await LoggedAsync("updateCheck");
        Assert.Equal($"{Origin}/repos/{Repo}/releases/latest", check.Data!["api"]);
        Assert.Equal(Current, check.Data["current"]);
        var available = await LoggedAsync("updateAvailable");
        Assert.Equal(Next, available.Data!["version"]);
        Assert.Equal(LogLevel.Info, available.Level);
        Assert.Equal("update", available.Src);
    }

    // ── Channel (AD-17, backlog-31) ─────────────────────────────────────────────

    [Fact]
    public async Task On_the_prerelease_channel_the_check_asks_the_release_list_and_offers_a_newer_prerelease()
    {
        const string Candidate = "0.0.1-rc.1";
        ServeList("v" + Candidate, "v0.0.0");

        Create(channel: UpdateChannel.Prerelease).Check(new CheckForUpdate(0));

        Assert.Equal(new UpdateAvailable(Candidate), await PostedAsync<UpdateAvailable>());
        var check = await LoggedAsync("updateCheck");
        Assert.Equal($"{Origin}/repos/{Repo}/releases?per_page=30", check.Data!["api"]);
        Assert.Equal(Current, check.Data["current"]);
        Assert.Equal("prerelease", check.Data["channel"]);
        Assert.Equal([("releases", (long)Updater.ReleaseListLimit)], _transport.Limits.ToArray());
        Assert.Equal(4L * 1024 * 1024, Updater.ReleaseListLimit);
        Assert.Equal([$"{Origin}/repos/{Repo}/releases?per_page=30"], _transport.Requested.ToArray());
    }

    [Fact]
    public async Task On_the_release_channel_the_check_logs_the_channel_and_asks_latest_only()
    {
        Serve();

        Create().Check(new CheckForUpdate(0));

        await PostedAsync<UpdateAvailable>();
        var check = await LoggedAsync("updateCheck");
        Assert.Equal("release", check.Data!["channel"]);
        Assert.Equal([$"{Origin}/repos/{Repo}/releases/latest"], _transport.Requested.ToArray());
        Assert.Equal([("latest", (long)Updater.ReleaseJsonLimit)], _transport.Limits.ToArray());
    }

    [Fact]
    public async Task On_the_prerelease_channel_a_download_takes_the_offer_from_the_list()
    {
        const string Candidate = "0.0.1-rc.1";
        ServeList("v" + Candidate);
        var updater = Create(channel: UpdateChannel.Prerelease);

        updater.Download(new DownloadUpdate(7, Candidate));

        Assert.Equal(Candidate, (await PostedAsync<UpdateStaged>()).Version);
        Assert.Equal([$"{Origin}/repos/{Repo}/releases?per_page=30"], _transport.Requested.ToArray());
    }

    [Fact]
    public async Task On_the_prerelease_channel_a_download_of_a_version_that_is_no_longer_the_highest_is_release_changed()
    {
        ServeList("v0.0.1-rc.1", "v0.0.2-rc.1");

        Create(channel: UpdateChannel.Prerelease).Download(new DownloadUpdate(7, "0.0.1-rc.1"));

        Assert.Equal(new CommandFailed(7, ErrorCode.UpdateDownloadFailed), await PostedAsync<CommandFailed>());
        var entry = await LoggedAsync("updateDownloadFailed");
        Assert.Equal("releaseChanged", entry.Data!["reason"]);
        Assert.Equal("otherVersion", entry.Data!["cause"]);
        AssertNothingLeft("0.0.1-rc.1");
    }

    [Fact]
    public async Task On_the_prerelease_channel_a_version_on_the_rejected_list_is_not_offered()
    {
        ServeList("v0.0.1-rc.1");
        _rejectedText = RejectedVersions.Serialize([new RejectedVersion("0.0.1-rc.1", new DateTimeOffset(2026, 11, 25, 10, 0, 0, TimeSpan.Zero), RejectedVersions.ConfigErrors, 3)]);

        Create(channel: UpdateChannel.Prerelease).Check(new CheckForUpdate(0));

        Assert.Equal("rejected", (await LoggedAsync("updateCheckNoUpdate")).Data!["reason"]);
        Assert.Empty(_posted);
    }

    [Fact]
    public async Task On_the_prerelease_channel_an_unreadable_rejected_list_offers_nothing_and_warns()
    {
        ServeList("v0.0.1-rc.1");
        _rejectedText = "not json";

        Create(channel: UpdateChannel.Prerelease).Check(new CheckForUpdate(0));

        Assert.Equal("rejectedUnreadable", (await LoggedAsync("updateCheckNoUpdate")).Data!["reason"]);
        Assert.Equal(LogLevel.Warn, (await LoggedAsync("rejectedVersionsUnreadable")).Level);
        Assert.Empty(_posted);
    }

    [Fact]
    public async Task On_the_prerelease_channel_a_list_of_drafts_only_offers_nothing()
    {
        _transport.ListJson = "[" + ReleaseJson("v0.0.2", draft: true) + "]";

        Create(channel: UpdateChannel.Prerelease).Check(new CheckForUpdate(0));

        Assert.Equal("draft", (await LoggedAsync("updateCheckNoUpdate")).Data!["reason"]);
        Assert.Empty(_posted);
    }

    [Fact]
    public async Task On_the_prerelease_channel_a_transport_error_on_the_list_is_only_a_warning_in_the_log()
    {
        // The transport enforces the 4 MiB limit of the list and throws; the Updater logs the reason of the transport.
        _transport.TextFails = new UpdateTransportException("tooLarge");

        Create(channel: UpdateChannel.Prerelease).Check(new CheckForUpdate(0));

        var entry = await LoggedAsync("updateCheckFailed");
        Assert.Equal(LogLevel.Warn, entry.Level);
        Assert.Equal("tooLarge", entry.Data!["reason"]);
        Assert.Empty(_posted);
    }

    [Theory]
    [InlineData("[]", 200)]
    [InlineData("[]", 404)]
    public async Task On_the_prerelease_channel_a_download_with_an_empty_list_or_404_is_release_changed(string list, int status)
    {
        _transport.ListJson = list;
        _transport.ListStatus = status;

        Create(channel: UpdateChannel.Prerelease).Download(new DownloadUpdate(7, "0.0.1-rc.1"));

        Assert.Equal(new CommandFailed(7, ErrorCode.UpdateDownloadFailed), await PostedAsync<CommandFailed>());
        Assert.Equal("releaseChanged", (await LoggedAsync("updateDownloadFailed")).Data!["reason"]);
        AssertNothingLeft("0.0.1-rc.1");
    }

    [Theory]
    [InlineData("[]", 200, "updateCheckNoRelease", null)]
    [InlineData("[]", 404, "updateCheckNoRelease", null)]
    [InlineData("{}", 200, "updateCheckFailed", "invalidRelease")]
    [InlineData("[5]", 200, "updateCheckFailed", "invalidRelease")]
    [InlineData("not json", 200, "updateCheckFailed", "invalidRelease")]
    public async Task On_the_prerelease_channel_an_empty_list_or_404_is_no_release_and_a_bad_list_is_invalid_release(string list, int status, string logged, string? reason)
    {
        _transport.ListJson = list;
        _transport.ListStatus = status;

        Create(channel: UpdateChannel.Prerelease).Check(new CheckForUpdate(0));

        var entry = await LoggedAsync(logged);
        if (reason is not null)
        {
            Assert.Equal(reason, entry.Data!["reason"]);
        }

        Assert.Empty(_posted);
    }

    [Theory]
    [InlineData("v0.0.0")]
    [InlineData("v0.0.0-rc.1")]
    public async Task The_same_or_an_older_release_posts_nothing(string tag)
    {
        _transport.LatestJson = ReleaseJson(tag);

        Create().Check(new CheckForUpdate(0));

        var entry = await LoggedAsync("updateCheckNoUpdate");
        Assert.Equal("notNewer", entry.Data!["reason"]);
        Assert.Empty(_posted);
    }

    [Fact]
    public async Task No_release_at_all_logs_it_and_posts_nothing()
    {
        _transport.LatestStatus = 404;

        Create().Check(new CheckForUpdate(0));

        await LoggedAsync("updateCheckNoRelease");
        Assert.Empty(_posted);
    }

    [Fact]
    public async Task A_network_error_is_only_a_warning_in_the_log()
    {
        _transport.TextFails = new UpdateTransportException("network");

        Create().Check(new CheckForUpdate(0));

        var entry = await LoggedAsync("updateCheckFailed");
        Assert.Equal(LogLevel.Warn, entry.Level);
        Assert.Equal("network", entry.Data!["reason"]);
        Assert.Empty(_posted);
    }

    [Theory]
    [InlineData(500)]
    [InlineData(403)]
    [InlineData(503)]
    public async Task An_http_error_status_is_only_a_warning_with_the_status(int status)
    {
        _transport.LatestStatus = status;

        Create().Check(new CheckForUpdate(0));

        var entry = await LoggedAsync("updateCheckFailed");
        Assert.Equal("httpStatus", entry.Data!["reason"]);
        Assert.Equal(status, entry.Data["status"]);
        Assert.Empty(_posted);
    }

    [Fact]
    public async Task A_check_that_runs_out_of_time_is_a_timeout_warning()
    {
        _transport.TextHangs = true;

        Create(checkTimeout: TimeSpan.FromMilliseconds(100)).Check(new CheckForUpdate(0));

        var entry = await LoggedAsync("updateCheckFailed");
        Assert.Equal("timeout", entry.Data!["reason"]);
        Assert.Empty(_posted);
    }

    [Theory]
    [InlineData("not json")]
    [InlineData("{}")]
    [InlineData("[]")]
    public async Task An_answer_that_is_not_a_release_is_an_invalid_release_warning(string json)
    {
        _transport.LatestJson = json;

        Create().Check(new CheckForUpdate(0));

        var entry = await LoggedAsync("updateCheckFailed");
        Assert.Equal("invalidRelease", entry.Data!["reason"]);
        Assert.Empty(_posted);
    }

    [Fact]
    public async Task A_rejected_version_is_not_offered()
    {
        Serve();
        _rejectedText = """{"schemaVersion":1,"versions":[{"version":"0.0.1","rejectedAt":"2026-11-25T10:00:00Z","reason":"notReady","failedStarts":3}]}""";

        Create().Check(new CheckForUpdate(0));

        var entry = await LoggedAsync("updateCheckNoUpdate");
        Assert.Equal("rejected", entry.Data!["reason"]);
        Assert.Empty(_posted);
    }

    [Fact]
    public async Task A_version_rejected_for_a_config_error_is_not_offered_either()
    {
        Serve();
        _rejectedText = RejectedVersions.Serialize([new RejectedVersion(Next, new DateTimeOffset(2026, 11, 25, 10, 0, 0, TimeSpan.Zero), RejectedVersions.ConfigErrors, 3)]);

        Create().Check(new CheckForUpdate(0));

        var entry = await LoggedAsync("updateCheckNoUpdate");
        Assert.Equal("rejected", entry.Data!["reason"]);
        Assert.Empty(_posted);
    }

    [Fact]
    public async Task A_version_is_offered_again_after_the_supervisor_cleared_its_config_errors_entry()
    {
        Serve();
        var rejectedAt = new DateTimeOffset(2026, 11, 25, 10, 0, 0, TimeSpan.Zero);
        var list = new[] { new RejectedVersion(Next, rejectedAt, RejectedVersions.ConfigErrors, 3) };
        // The config was written after the rejection, so the next readiness of the supervisor clears the entry (AD-17, ticket 14.4); the Updater reads the list the supervisor wrote.
        var cleared = RejectedVersions.ClearOnReady(list, Current, rejectedAt.AddMinutes(5));
        Assert.Single(cleared.Removed);
        _rejectedText = RejectedVersions.Serialize(cleared.Kept);

        Create().Check(new CheckForUpdate(0));

        Assert.Equal(new UpdateAvailable(Next), await PostedAsync<UpdateAvailable>());
        Assert.Equal(Next, (await LoggedAsync("updateAvailable")).Data!["version"]);
    }

    [Theory]
    [InlineData("not json")]
    [InlineData("""{"schemaVersion":9,"versions":[]}""")]
    public async Task An_unreadable_rejected_list_offers_nothing_and_warns(string text)
    {
        Serve();
        _rejectedText = text;

        Create().Check(new CheckForUpdate(0));

        var entry = await LoggedAsync("updateCheckNoUpdate");
        Assert.Equal("rejectedUnreadable", entry.Data!["reason"]);
        Assert.Equal(LogLevel.Warn, (await LoggedAsync("rejectedVersionsUnreadable")).Level);
        Assert.Empty(_posted);
    }

    [Fact]
    public async Task A_rejected_list_that_cannot_be_read_from_disk_offers_nothing_and_warns()
    {
        Serve();
        _rejectedFails = new IOException("locked");

        Create().Check(new CheckForUpdate(0));

        Assert.Equal("rejectedUnreadable", (await LoggedAsync("updateCheckNoUpdate")).Data!["reason"]);
        Assert.Equal("readFailed", (await LoggedAsync("rejectedVersionsUnreadable")).Data!["reason"]);
        Assert.Empty(_posted);
    }

    [Theory]
    [InlineData("draft")]
    [InlineData("prerelease")]
    [InlineData("badTag")]
    [InlineData("noAssets")]
    public async Task A_release_that_is_not_for_users_is_not_offered(string reason)
    {
        _transport.LatestJson = reason switch
        {
            "draft" => ReleaseJson("v0.0.1", draft: true),
            "prerelease" => ReleaseJson("v0.0.1", prerelease: true),
            "badTag" => ReleaseJson("vfoo"),
            _ => ReleaseJson("v0.0.1", assets: false),
        };

        Create().Check(new CheckForUpdate(0));

        Assert.Equal(reason, (await LoggedAsync("updateCheckNoUpdate")).Data!["reason"]);
        Assert.Empty(_posted);
    }

    [Fact]
    public async Task An_asset_at_a_foreign_address_is_not_offered()
    {
        _transport.LatestJson = ReleaseJson("v0.0.1").Replace(Origin, "https://evil.example", StringComparison.Ordinal);

        Create().Check(new CheckForUpdate(0));

        Assert.Equal("assetUrlRejected", (await LoggedAsync("updateCheckNoUpdate")).Data!["reason"]);
        Assert.Empty(_posted);
    }

    [Fact]
    public async Task A_check_while_a_download_runs_is_skipped_as_busy()
    {
        Serve();
        _transport.HoldZip = new TaskCompletionSource();
        var updater = Create();
        updater.Download(new DownloadUpdate(5, Next));
        await _transport.ZipRequested.Task.WaitAsync(TestWait.HangGuard, TestContext.Current.CancellationToken);

        updater.Check(new CheckForUpdate(0));

        Assert.Equal("busy", (await LoggedAsync("updateCheckSkipped")).Data!["reason"]);
        _transport.HoldZip.SetResult();
        await PostedAsync<UpdateStaged>();
    }

    [Fact]
    public async Task A_download_during_a_check_cancels_the_check_and_is_staged()
    {
        Serve();
        _transport.HoldFirstText = new TaskCompletionSource();
        var updater = Create();
        updater.Check(new CheckForUpdate(0));
        await _transport.TextRequested.Task.WaitAsync(TestWait.HangGuard, TestContext.Current.CancellationToken);

        updater.Download(new DownloadUpdate(7, Next));

        Assert.Equal(new UpdateStaged(Next, Path.Combine(InstallRoot, Next)), await PostedAsync<UpdateStaged>());
        Assert.Equal("download", (await LoggedAsync("updateCheckCancelled")).Data!["reason"]);
        Assert.DoesNotContain(_posted, message => message is CommandFailed or UpdateAvailable);
        Assert.DoesNotContain("updateCheckFailed", _log.Messages());
        Assert.DoesNotContain("updateDownloadFailed", _log.Messages());
    }

    [Fact]
    public async Task A_check_answer_after_a_download_started_posts_no_offer()
    {
        Serve();
        _transport.HoldFirstText = new TaskCompletionSource();
        _transport.HoldFirstTextIgnoresToken = true;
        _transport.HoldZip = new TaskCompletionSource();
        var updater = Create();
        updater.Check(new CheckForUpdate(0));
        await _transport.TextRequested.Task.WaitAsync(TestWait.HangGuard, TestContext.Current.CancellationToken);
        updater.Download(new DownloadUpdate(7, Next));
        await _transport.ZipRequested.Task.WaitAsync(TestWait.HangGuard, TestContext.Current.CancellationToken);

        _transport.HoldFirstText.SetResult();

        var dropped = await LoggedAsync("updateCheckDropped");
        Assert.Equal(Next, dropped.Data!["version"]);
        Assert.Equal("download", dropped.Data["reason"]);
        _transport.HoldZip.SetResult();
        Assert.Equal(Next, (await PostedAsync<UpdateStaged>()).Version);
        Assert.DoesNotContain(_posted, message => message is CommandFailed or UpdateAvailable);
    }

    [Fact]
    public async Task A_second_check_while_one_runs_is_skipped_and_a_check_after_it_ends_runs()
    {
        Serve();
        _transport.HoldFirstText = new TaskCompletionSource();
        var updater = Create();
        updater.Check(new CheckForUpdate(0));
        await _transport.TextRequested.Task.WaitAsync(TestWait.HangGuard, TestContext.Current.CancellationToken);

        updater.Check(new CheckForUpdate(0));

        Assert.Equal("busy", (await LoggedAsync("updateCheckSkipped")).Data!["reason"]);
        Assert.Single(_transport.Limits, limit => limit.Name == "latest");
        _transport.HoldFirstText.SetResult();
        Assert.Equal(new UpdateAvailable(Next), await PostedAsync<UpdateAvailable>());

        // The first check clears its gate a moment after it posts its result, so an early second check is skipped as busy: try again.
        await TestWait.UntilAsync(
            () =>
            {
                if (_transport.Limits.Count(limit => limit.Name == "latest") >= 2)
                {
                    return true;
                }

                updater.Check(new CheckForUpdate(0));
                return false;
            },
            () => "The second check did not run.",
            pollMs: 250,
            ct: TestContext.Current.CancellationToken);

        Assert.Equal(2, _transport.Limits.Count(limit => limit.Name == "latest"));
    }

    [Fact]
    public async Task An_unexpected_exception_does_not_cross_the_port()
    {
        _transport.TextFails = new InvalidOperationException("boom");

        var updater = Create();
        var thrown = Record.Exception(() => updater.Check(new CheckForUpdate(0)));

        Assert.Null(thrown);
        Assert.Equal("unexpected", (await LoggedAsync("updateCheckFailed")).Data!["reason"]);
        Assert.Empty(_posted);
    }

    // ── Download ────────────────────────────────────────────────────────────────

    [Fact]
    public async Task A_good_package_is_unpacked_to_the_version_folder_and_staged()
    {
        Serve();

        Create().Download(new DownloadUpdate(7, Next));

        var staged = await PostedAsync<UpdateStaged>();
        var target = Path.Combine(InstallRoot, Next);
        Assert.Equal(new UpdateStaged(Next, target), staged);
        Assert.Equal("exe 0.0.1", File.ReadAllText(Path.Combine(target, "MediaStation.exe")));
        Assert.Equal("js 0.0.1", File.ReadAllText(Path.Combine(target, "page", "runtime.js")));
        Assert.Equal("current", File.ReadAllText(Path.Combine(InstallRoot, Current, "MediaStation.exe")));
        Assert.Empty(Directory.GetDirectories(InstallRoot, ".*"));
        Assert.Empty(Directory.GetFiles(Staging));
        var entry = await LoggedAsync("updateStaged");
        Assert.Equal(Next, entry.Data!["version"]);
        Assert.Equal(target, entry.Data["path"]);
        Assert.DoesNotContain(_posted, message => message is CommandFailed);
        Assert.Equal(Next, (await LoggedAsync("updateDownload")).Data!["version"]);

        // The Updater asks the transport for the limits of its constants: a swapped constant would fail every real download (or accept a huge `.sha256`).
        Assert.Equal(
            [("latest", (long)Updater.ReleaseJsonLimit), (ZipName(Next) + ".sha256", (long)Updater.ChecksumFileLimit), (ZipName(Next), Updater.PackageLimit)],
            _transport.Limits.ToArray());
    }

    [Fact]
    public async Task A_check_asks_for_the_release_json_limit()
    {
        Serve();

        Create().Check(new CheckForUpdate(0));

        await PostedAsync<UpdateAvailable>();
        Assert.Equal([("latest", (long)Updater.ReleaseJsonLimit)], _transport.Limits.ToArray());
    }

    [Fact]
    public async Task Leftover_folders_of_earlier_runs_are_removed_before_a_download_and_other_dot_folders_stay()
    {
        Serve();
        var leftovers = new[]
        {
            Path.Combine(InstallRoot, ".0.0.1." + "partial-" + new string('a', 32)),
            Path.Combine(InstallRoot, ".0.0.0." + "stale-" + new string('b', 32)),
        };
        var others = new[]
        {
            Path.Combine(InstallRoot, ".keep"),
            Path.Combine(InstallRoot, ".0.0.1.partial-short"),
            Path.Combine(InstallRoot, "0.0.5"),
        };
        foreach (var directory in leftovers.Concat(others))
        {
            Directory.CreateDirectory(directory);
            File.WriteAllText(Path.Combine(directory, "f.txt"), "x");
        }

        Create().Download(new DownloadUpdate(7, Next));

        await PostedAsync<UpdateStaged>();
        Assert.All(leftovers, directory => Assert.False(Directory.Exists(directory), directory));
        Assert.All(others, directory => Assert.True(Directory.Exists(directory), directory));
    }

    [Fact]
    public async Task Dispose_during_the_release_fetch_of_a_download_posts_no_result_and_logs_no_failure()
    {
        Serve();
        _transport.TextHangs = true;
        var updater = Create();
        updater.Download(new DownloadUpdate(7, Next));
        await _transport.TextRequested.Task.WaitAsync(TestWait.HangGuard, TestContext.Current.CancellationToken);

        updater.Dispose();

        Assert.Empty(_posted);
        Assert.DoesNotContain("updateDownloadFailed", _log.Messages());
        AssertNothingLeft();
    }

    [Fact]
    public async Task Dispose_during_a_check_posts_nothing_and_logs_no_failure()
    {
        Serve();
        _transport.TextHangs = true;
        var updater = Create();
        updater.Check(new CheckForUpdate(0));
        await _transport.TextRequested.Task.WaitAsync(TestWait.HangGuard, TestContext.Current.CancellationToken);

        updater.Dispose();

        Assert.Empty(_posted);
        Assert.DoesNotContain("updateCheckFailed", _log.Messages());
    }

    [Fact]
    public void A_check_and_a_download_after_dispose_never_reach_the_transport()
    {
        Serve();
        var updater = Create();
        updater.Dispose();

        updater.Check(new CheckForUpdate(0));
        updater.Download(new DownloadUpdate(7, Next));

        Assert.False(_transport.TextRequested.Task.IsCompleted);
        Assert.Empty(_transport.Downloads);
        Assert.DoesNotContain("updateCheck", _log.Messages());
    }

    [Fact]
    public async Task A_staging_folder_that_cannot_be_made_fails_with_a_file_error_and_leaves_nothing()
    {
        Serve();
        Directory.CreateDirectory(Path.GetDirectoryName(Staging)!);
        File.WriteAllText(Staging, "a file where the staging folder should be");

        Create().Download(new DownloadUpdate(7, Next));

        Assert.Equal(new CommandFailed(7, ErrorCode.UpdateDownloadFailed), await PostedAsync<CommandFailed>());
        Assert.Equal("fileError", (await LoggedAsync("updateDownloadFailed")).Data!["reason"]);
        Assert.False(Directory.Exists(Path.Combine(InstallRoot, Next)));
        Assert.Empty(Directory.GetDirectories(InstallRoot, ".*"));
    }

    [Fact]
    public async Task A_wrong_sum_fails_with_a_checksum_mismatch_and_leaves_no_folder_and_no_file()
    {
        var bytes = ZipBytes(Next);
        var wrong = new string('0', 64);
        Assert.NotEqual(wrong, Sum(bytes));
        Serve(shaText: $"{wrong}  {ZipName(Next)}\n", zip: bytes);

        Create().Download(new DownloadUpdate(7, Next));

        var failed = await PostedAsync<CommandFailed>();
        Assert.Equal(new CommandFailed(7, ErrorCode.UpdateChecksumMismatch), failed);
        var entry = await LoggedAsync("updateChecksumMismatch");
        Assert.Equal(LogLevel.Warn, entry.Level);
        Assert.Equal(Next, entry.Data!["version"]);
        Assert.Equal(wrong, entry.Data["expected"]);
        Assert.Equal(Sum(bytes), entry.Data["actual"]);
        Assert.DoesNotContain(_posted, message => message is UpdateStaged);
        AssertNothingLeft();
    }

    [Theory]
    [InlineData("0123456789abcdef0123456789abcdef0123456789abcdef0123456789abcdef  other.zip\n")]
    [InlineData("not a sum\n")]
    [InlineData("0123456789abcdef0123456789abcdef0123456789abcdef0123456789abcdef  MediaStation-0.0.1-win-x64.zip\n0123456789abcdef0123456789abcdef0123456789abcdef0123456789abcdef  MediaStation-0.0.1-win-x64.zip\n")]
    [InlineData("")]
    public async Task A_bad_checksum_file_fails_the_download_with_a_reason_and_leaves_nothing(string shaText)
    {
        Serve(shaText: shaText);

        Create().Download(new DownloadUpdate(7, Next));

        Assert.Equal(new CommandFailed(7, ErrorCode.UpdateDownloadFailed), await PostedAsync<CommandFailed>());
        Assert.Equal("checksumFileInvalid", (await LoggedAsync("updateDownloadFailed")).Data!["reason"]);
        AssertNothingLeft();
    }

    [Fact]
    public async Task A_package_without_the_exe_on_top_is_a_bad_package_and_leaves_nothing()
    {
        Serve(zip: ZipBytes(Next, withExe: false));

        Create().Download(new DownloadUpdate(7, Next));

        Assert.Equal(new CommandFailed(7, ErrorCode.UpdateDownloadFailed), await PostedAsync<CommandFailed>());
        Assert.Equal("badPackage", (await LoggedAsync("updateDownloadFailed")).Data!["reason"]);
        AssertNothingLeft();
    }

    [Fact]
    public async Task A_failed_download_posts_its_result_only_after_the_cleanup()
    {
        // The result is read by another thread the moment it is posted: nothing may be left on disk by then (a flaky read of the folders after the post was the defect).
        Serve(zip: ZipBytes(Next, withExe: false));
        string[]? leftAtPost = null;

        Create(onPost: _ => leftAtPost = Leftovers()).Download(new DownloadUpdate(7, Next));

        Assert.Equal(new CommandFailed(7, ErrorCode.UpdateDownloadFailed), await PostedAsync<CommandFailed>());
        Assert.NotNull(leftAtPost);
        Assert.Empty(leftAtPost);
    }

    [Fact]
    public async Task A_staged_download_posts_its_result_only_after_the_cleanup()
    {
        Serve();
        string[]? leftAtPost = null;

        Create(onPost: _ => leftAtPost = Leftovers()).Download(new DownloadUpdate(7, Next));

        await PostedAsync<UpdateStaged>();
        Assert.NotNull(leftAtPost);
        Assert.Empty(leftAtPost);
    }

    [Fact]
    public async Task A_file_that_is_not_a_zip_is_a_bad_package_and_leaves_nothing()
    {
        Serve(zip: Encoding.UTF8.GetBytes("this is not a zip"));

        Create().Download(new DownloadUpdate(7, Next));

        Assert.Equal(new CommandFailed(7, ErrorCode.UpdateDownloadFailed), await PostedAsync<CommandFailed>());
        Assert.Equal("badPackage", (await LoggedAsync("updateDownloadFailed")).Data!["reason"]);
        AssertNothingLeft();
    }

    [Fact]
    public async Task A_zip_with_an_entry_that_leaves_the_folder_is_refused_and_writes_nothing_outside()
    {
        using var stream = new MemoryStream();
        using (var archive = new ZipArchive(stream, ZipArchiveMode.Create, leaveOpen: true))
        {
            Write(archive, "MediaStation.exe", "exe");
            Write(archive, "../escaped.txt", "bad");
        }

        Serve(zip: stream.ToArray());

        Create().Download(new DownloadUpdate(7, Next));

        Assert.Equal(new CommandFailed(7, ErrorCode.UpdateDownloadFailed), await PostedAsync<CommandFailed>());
        Assert.False(File.Exists(Path.Combine(_root, "escaped.txt")));
        Assert.False(File.Exists(Path.Combine(InstallRoot, "escaped.txt")));
        AssertNothingLeft();
    }

    [Fact]
    public async Task An_existing_folder_of_that_version_is_replaced_and_the_old_one_is_gone()
    {
        Serve();
        var target = Path.Combine(InstallRoot, Next);
        Directory.CreateDirectory(target);
        File.WriteAllText(Path.Combine(target, "MediaStation.exe"), "old");
        File.WriteAllText(Path.Combine(target, "old-only.txt"), "old");

        Create().Download(new DownloadUpdate(7, Next));

        await PostedAsync<UpdateStaged>();
        Assert.Equal("exe 0.0.1", File.ReadAllText(Path.Combine(target, "MediaStation.exe")));
        Assert.False(File.Exists(Path.Combine(target, "old-only.txt")));
        Assert.Empty(Directory.GetDirectories(InstallRoot, ".*"));
    }

    [Fact]
    public async Task A_version_folder_that_cannot_be_moved_aside_fails_with_version_dir_busy_and_keeps_the_old_folder()
    {
        Serve();
        var target = Path.Combine(InstallRoot, Next);
        Directory.CreateDirectory(target);
        var held = Path.Combine(target, "MediaStation.exe");
        File.WriteAllText(held, "old");

        // An open file inside the folder makes the move of the folder fail on Windows, like a running exe of that version would.
        await using (new FileStream(held, FileMode.Open, FileAccess.Read, FileShare.Read))
        {
            Create().Download(new DownloadUpdate(7, Next));

            Assert.Equal(new CommandFailed(7, ErrorCode.UpdateDownloadFailed), await PostedAsync<CommandFailed>());
            Assert.Equal("versionDirBusy", (await LoggedAsync("updateDownloadFailed")).Data!["reason"]);
        }

        Assert.Equal("old", File.ReadAllText(held));
        Assert.Empty(Directory.GetDirectories(InstallRoot, ".*"));
        Assert.Empty(Directory.GetFiles(Staging));
        Assert.Equal("current", File.ReadAllText(Path.Combine(InstallRoot, Current, "MediaStation.exe")));
    }

    [Fact]
    public async Task A_release_that_changed_since_the_offer_fails_with_release_changed_and_downloads_nothing()
    {
        Serve("0.0.2");

        Create().Download(new DownloadUpdate(7, Next));

        Assert.Equal(new CommandFailed(7, ErrorCode.UpdateDownloadFailed), await PostedAsync<CommandFailed>());
        var entry = await LoggedAsync("updateDownloadFailed");
        Assert.Equal("releaseChanged", entry.Data!["reason"]);
        Assert.Equal("otherVersion", entry.Data["cause"]);
        Assert.Empty(_transport.Downloads);
        AssertNothingLeft("0.0.2");
    }

    [Fact]
    public async Task A_release_that_is_gone_fails_with_release_changed()
    {
        _transport.LatestStatus = 404;

        Create().Download(new DownloadUpdate(7, Next));

        Assert.Equal(new CommandFailed(7, ErrorCode.UpdateDownloadFailed), await PostedAsync<CommandFailed>());
        Assert.Equal("releaseChanged", (await LoggedAsync("updateDownloadFailed")).Data!["reason"]);
    }

    [Fact]
    public async Task A_version_on_the_rejected_list_is_not_downloaded()
    {
        Serve();
        _rejectedText = """{"schemaVersion":1,"versions":[{"version":"0.0.1","rejectedAt":"2026-11-25T10:00:00Z","reason":"notReady","failedStarts":3}]}""";

        Create().Download(new DownloadUpdate(7, Next));

        Assert.Equal(new CommandFailed(7, ErrorCode.UpdateDownloadFailed), await PostedAsync<CommandFailed>());
        var entry = await LoggedAsync("updateDownloadFailed");
        Assert.Equal("releaseChanged", entry.Data!["reason"]);
        Assert.Equal("rejected", entry.Data["cause"]);
        Assert.Empty(_transport.Downloads);
    }

    [Theory]
    [InlineData("0.0.0")]
    [InlineData("foo")]
    [InlineData("0.0.1/../../x")]
    public async Task The_running_version_and_a_bad_name_are_never_downloaded(string version)
    {
        Serve();

        Create().Download(new DownloadUpdate(7, version));

        Assert.Equal(new CommandFailed(7, ErrorCode.UpdateDownloadFailed), await PostedAsync<CommandFailed>());
        Assert.Equal("badVersion", (await LoggedAsync("updateDownloadFailed")).Data!["reason"]);
        Assert.Empty(_transport.Downloads);
        Assert.Equal("current", File.ReadAllText(Path.Combine(InstallRoot, Current, "MediaStation.exe")));
    }

    [Fact]
    public async Task A_missing_asset_on_the_server_fails_with_the_http_status()
    {
        Serve();
        _transport.Files.Remove(ZipName(Next));

        Create().Download(new DownloadUpdate(7, Next));

        Assert.Equal(new CommandFailed(7, ErrorCode.UpdateDownloadFailed), await PostedAsync<CommandFailed>());
        var entry = await LoggedAsync("updateDownloadFailed");
        Assert.Equal("httpStatus", entry.Data!["reason"]);
        Assert.Equal(404, entry.Data["status"]);
        AssertNothingLeft();
    }

    [Fact]
    public async Task A_package_over_the_limit_fails_with_too_large_and_leaves_no_partial_file()
    {
        Serve();
        _transport.ZipFails = new UpdateTransportException("tooLarge");

        Create().Download(new DownloadUpdate(7, Next));

        Assert.Equal(new CommandFailed(7, ErrorCode.UpdateDownloadFailed), await PostedAsync<CommandFailed>());
        Assert.Equal("tooLarge", (await LoggedAsync("updateDownloadFailed")).Data!["reason"]);
        AssertNothingLeft();
    }

    [Fact]
    public async Task A_download_that_runs_out_of_time_fails_with_a_timeout_and_leaves_nothing()
    {
        Serve();
        _transport.HoldZip = new TaskCompletionSource();

        Create(downloadTimeout: TimeSpan.FromMilliseconds(300)).Download(new DownloadUpdate(7, Next));

        Assert.Equal(new CommandFailed(7, ErrorCode.UpdateDownloadFailed), await PostedAsync<CommandFailed>());
        Assert.Equal("timeout", (await LoggedAsync("updateDownloadFailed")).Data!["reason"]);
        AssertNothingLeft();
    }

    [Fact]
    public async Task Dispose_cancels_a_download_in_progress_and_cleans_up_without_a_result()
    {
        Serve();
        _transport.HoldZip = new TaskCompletionSource();
        var updater = Create();
        updater.Download(new DownloadUpdate(7, Next));
        await _transport.ZipRequested.Task.WaitAsync(TestWait.HangGuard, TestContext.Current.CancellationToken);

        updater.Dispose();

        Assert.Empty(_posted);
        AssertNothingLeft();
    }

    [Fact]
    public async Task A_second_download_while_one_runs_is_refused_as_busy()
    {
        Serve();
        _transport.HoldZip = new TaskCompletionSource();
        var updater = Create();
        updater.Download(new DownloadUpdate(7, Next));
        await _transport.ZipRequested.Task.WaitAsync(TestWait.HangGuard, TestContext.Current.CancellationToken);

        updater.Download(new DownloadUpdate(8, Next));

        Assert.Equal(new CommandFailed(8, ErrorCode.UpdateDownloadFailed), await PostedAsync<CommandFailed>());
        Assert.Equal("busy", (await LoggedAsync("updateDownloadFailed")).Data!["reason"]);
        _transport.HoldZip.SetResult();
        Assert.Equal(Next, (await PostedAsync<UpdateStaged>()).Version);
    }

    [Fact]
    public async Task An_unexpected_exception_in_a_download_is_a_failed_command_not_an_exception()
    {
        Serve();
        _transport.ZipFails = new InvalidOperationException("boom");

        var updater = Create();
        var thrown = Record.Exception(() => updater.Download(new DownloadUpdate(7, Next)));

        Assert.Null(thrown);
        Assert.Equal(new CommandFailed(7, ErrorCode.UpdateDownloadFailed), await PostedAsync<CommandFailed>());
        Assert.Equal("unexpected", (await LoggedAsync("updateDownloadFailed")).Data!["reason"]);
        AssertNothingLeft();
    }

    [Fact]
    public async Task A_retry_after_a_failure_works_and_staging_holds_nothing_in_between()
    {
        var bytes = Serve();
        _transport.Files[ZipName(Next) + ".sha256"] = Encoding.UTF8.GetBytes($"{new string('0', 64)}  {ZipName(Next)}\n");
        var updater = Create();
        updater.Download(new DownloadUpdate(7, Next));
        await PostedAsync<CommandFailed>();
        AssertNothingLeft();

        _transport.Files[ZipName(Next) + ".sha256"] = Encoding.UTF8.GetBytes($"{Sum(bytes)}  {ZipName(Next)}\n");

        // The operation clears its busy flag a moment after it posts its result, so an early retry is refused as busy: try again.
        UpdateStaged? staged = null;
        var cmdId = 9;
        await TestWait.UntilAsync(
            () =>
            {
                staged = _posted.OfType<UpdateStaged>().FirstOrDefault();
                if (staged is null)
                {
                    updater.Download(new DownloadUpdate(cmdId++, Next));
                }

                return staged is not null;
            },
            () => "The retry was not staged.",
            pollMs: 250,
            ct: TestContext.Current.CancellationToken);

        Assert.Equal(Next, staged?.Version);
        Assert.Empty(Directory.GetFiles(Staging));
    }

    // ── Fake transport ──────────────────────────────────────────────────────────

    private sealed class FakeTransport : IUpdateTransport
    {
        public string LatestJson { get; set; } = "{}";

        /// <summary>The answer for a path that ends with <c>/releases</c> (the list of the <c>prerelease</c> channel).</summary>
        public string ListJson { get; set; } = "[]";

        public int ListStatus { get; set; } = 200;

        /// <summary>The address of every release request, in order.</summary>
        public ConcurrentQueue<string> Requested { get; } = new();

        public int LatestStatus { get; set; } = 200;

        public Exception? TextFails { get; set; }

        public bool TextHangs { get; set; }

        public Exception? ZipFails { get; set; }

        public TaskCompletionSource? HoldZip { get; set; }

        /// <summary>Holds the first release request only (a later one is served at once); it ends with the token unless <see cref="HoldFirstTextIgnoresToken"/>.</summary>
        public TaskCompletionSource? HoldFirstText { get; set; }

        public bool HoldFirstTextIgnoresToken { get; set; }

        private int _textCalls;

        public TaskCompletionSource ZipRequested { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);

        public TaskCompletionSource TextRequested { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);

        /// <summary>The name and the limit of every request, in order; the release JSON is named "latest" and the list "releases".</summary>
        public ConcurrentQueue<(string Name, long MaxBytes)> Limits { get; } = new();

        public Dictionary<string, byte[]> Files { get; } = [];

        public ConcurrentQueue<string> Downloads { get; } = new();

        public async Task<UpdateResponse> GetTextAsync(Uri uri, int maxBytes, CancellationToken cancellationToken)
        {
            var isList = uri.AbsolutePath.EndsWith("/releases", StringComparison.Ordinal);
            Limits.Enqueue((isList ? "releases" : "latest", maxBytes));
            Requested.Enqueue(uri.ToString());
            var first = Interlocked.Increment(ref _textCalls) == 1;
            TextRequested.TrySetResult();
            if (TextFails is not null)
            {
                throw TextFails;
            }

            if (first && HoldFirstText is { } holdFirst)
            {
                await (HoldFirstTextIgnoresToken ? holdFirst.Task : holdFirst.Task.WaitAsync(cancellationToken));
            }

            if (TextHangs)
            {
                await Task.Delay(Timeout.Infinite, cancellationToken);
            }

            var status = isList ? ListStatus : LatestStatus;
            return status is >= 200 and <= 299 ? new UpdateResponse(status, isList ? ListJson : LatestJson) : new UpdateResponse(status, null);
        }

        public async Task<int> DownloadToFileAsync(Uri uri, string path, long maxBytes, CancellationToken cancellationToken)
        {
            var name = Path.GetFileName(uri.LocalPath);
            Downloads.Enqueue(name);
            Limits.Enqueue((name, maxBytes));
            var isZip = name.EndsWith(".zip", StringComparison.Ordinal);
            if (isZip)
            {
                ZipRequested.TrySetResult();
                if (HoldZip is { } hold)
                {
                    await hold.Task.WaitAsync(cancellationToken);
                }

                if (ZipFails is not null)
                {
                    // A real transport may leave a half file behind; the Updater must remove it.
                    await File.WriteAllBytesAsync(path, [1, 2, 3], cancellationToken);
                    throw ZipFails;
                }
            }

            if (!Files.TryGetValue(name, out var bytes))
            {
                return 404;
            }

            await File.WriteAllBytesAsync(path, bytes, cancellationToken);
            return 200;
        }
    }
}
