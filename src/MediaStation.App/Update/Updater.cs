using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Security.Cryptography;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
using MediaStation.Core.Config;
using MediaStation.Core.Contracts;
using MediaStation.Core.Logging;
using MediaStation.Core.Ports;
using MediaStation.Core.Supervise;
using MediaStation.Core.Update;

namespace MediaStation.App.Update;

/// <summary>
/// The Updater (AD-4, AD-17, ticket 11.13): the executor of <see cref="CheckForUpdate"/> and <see cref="DownloadUpdate"/>. It asks <c>releases/latest</c> of the repo with no token (on the <c>prerelease</c> channel of <c>update.channel</c>, backlog-31: the list <c>releases?per_page=30</c>, and it
/// offers the highest version, see <see cref="UpdateOffer.Choose"/>), offers a newer
/// version that is not on the rejected list, and downloads, verifies (sha256) and unpacks a package into a version folder next to the running one. It never switches the version (ticket 11.14) and never touches
/// the folder of the running version. Work runs off the loop thread; nothing is thrown across the port, and a network error goes to the log only. One check and one download run at a time, but a download has
/// priority (DW-380): it cancels a check in progress, because it asks for a fresh answer from the source of the channel itself (<c>releases/latest</c> or the list), and that check then posts no offer.
/// </summary>
public sealed class Updater : IUpdaterPort, IDisposable
{
    public const string Src = "update";

    public const int ReleaseJsonLimit = 1024 * 1024;
    public const int ReleaseListLimit = 4 * 1024 * 1024;
    public const int ChecksumFileLimit = 4 * 1024;
    public const long PackageLimit = 1024L * 1024 * 1024;

    public static readonly TimeSpan DefaultCheckTimeout = TimeSpan.FromSeconds(30);
    public static readonly TimeSpan DefaultDownloadTimeout = TimeSpan.FromMinutes(15);

    private readonly UpdateEndpoint _endpoint;
    private readonly UpdateChannel _channel;
    private readonly string _currentVersion;
    private readonly string _installRoot;
    private readonly string _stagingDir;
    private readonly Func<string?> _readRejected;
    private readonly IUpdateTransport _transport;
    private readonly Action<IOrchestratorMessage> _post;
    private readonly ILog _log;
    private readonly TimeSpan _checkTimeout;
    private readonly TimeSpan _downloadTimeout;
    private readonly CancellationTokenSource _disposed = new();
    private readonly object _gate = new();
    private bool _downloading;
    private CancellationTokenSource? _check;
    private Task _checkTask = Task.CompletedTask;
    private Task _downloadTask = Task.CompletedTask;

    /// <param name="readRejected">The text of <c>rejected-versions.json</c>, or <c>null</c> when there is no file; an exception means the list is unreadable.</param>
    public Updater(
        UpdateEndpoint endpoint,
        string currentVersion,
        string installRoot,
        string stagingDir,
        Func<string?> readRejected,
        IUpdateTransport transport,
        Action<IOrchestratorMessage> post,
        ILog log,
        TimeSpan? checkTimeout = null,
        TimeSpan? downloadTimeout = null,
        UpdateChannel channel = UpdateChannel.Release)
    {
        ArgumentNullException.ThrowIfNull(endpoint);
        ArgumentException.ThrowIfNullOrEmpty(currentVersion);
        ArgumentException.ThrowIfNullOrEmpty(installRoot);
        ArgumentException.ThrowIfNullOrEmpty(stagingDir);
        ArgumentNullException.ThrowIfNull(readRejected);
        ArgumentNullException.ThrowIfNull(transport);
        ArgumentNullException.ThrowIfNull(post);
        ArgumentNullException.ThrowIfNull(log);

        _endpoint = endpoint;
        _channel = channel;
        _currentVersion = currentVersion;
        _installRoot = installRoot;
        _stagingDir = stagingDir;
        _readRejected = readRejected;
        _transport = transport;
        _post = post;
        _log = log;
        _checkTimeout = checkTimeout ?? DefaultCheckTimeout;
        _downloadTimeout = downloadTimeout ?? DefaultDownloadTimeout;
    }

    public void Check(CheckForUpdate command)
    {
        ArgumentNullException.ThrowIfNull(command);

        lock (_gate)
        {
            if (!_disposed.IsCancellationRequested && !_downloading && _check is null)
            {
                var source = CancellationTokenSource.CreateLinkedTokenSource(_disposed.Token);
                _check = source;
                _checkTask = Start(
                    async () =>
                    {
                        try
                        {
                            await CheckCoreAsync(source.Token).ConfigureAwait(false);
                        }
                        catch (Exception ex) when (ex is not OutOfMemoryException)
                        {
                            _log.Warn(Src, "updateCheckFailed", new Dictionary<string, object?> { ["reason"] = "unexpected" }, ex);
                        }
                        finally
                        {
                            EndCheck(source);
                        }
                    },
                    () => EndCheck(source));
                return;
            }
        }

        Info("updateCheckSkipped", new Dictionary<string, object?> { ["reason"] = "busy" });
    }

    public void Download(DownloadUpdate command)
    {
        ArgumentNullException.ThrowIfNull(command);

        var cancelledCheck = false;
        bool started;
        lock (_gate)
        {
            // Refused during a download and also after Dispose: a request that comes during the shutdown is refused the same way.
            started = !_disposed.IsCancellationRequested && !_downloading;
            if (started)
            {
                _downloading = true;

                // The download asks for a fresh release itself, so the answer of a check in progress is of no use: end it. The check ends under the same lock, so this never cancels a disposed source.
                if (_check is { } check)
                {
                    cancelledCheck = true;
                    try
                    {
                        check.Cancel();
                    }
                    catch (Exception ex) when (ex is AggregateException or ObjectDisposedException)
                    {
                        _log.Warn(Src, "updateCheckCancelFailed", error: ex);
                    }
                }

                _downloadTask = Start(
                    async () =>
                    {
                        try
                        {
                            await DownloadCoreAsync(command).ConfigureAwait(false);
                        }
                        catch (OperationCanceledException) when (_disposed.IsCancellationRequested)
                        {
                            // The app is closing: no result, the cleanup ran in the finally blocks of the operation.
                        }
                        catch (Exception ex) when (ex is not OutOfMemoryException)
                        {
                            Fail(command, ErrorCode.UpdateDownloadFailed, "unexpected", ex);
                        }
                        finally
                        {
                            EndDownload();
                        }
                    },
                    EndDownload);
            }
        }

        if (!started)
        {
            Fail(command, ErrorCode.UpdateDownloadFailed, "busy");
            return;
        }

        if (cancelledCheck)
        {
            Info("updateCheckCancelled", new Dictionary<string, object?> { ["reason"] = "download" });
        }
    }

    /// <summary>Cancels the operations in progress and waits a few seconds for them to clean up their files.</summary>
    public void Dispose()
    {
        Task[] tasks;
        lock (_gate)
        {
            if (_disposed.IsCancellationRequested)
            {
                return;
            }

            _disposed.Cancel();
            tasks = [_checkTask, _downloadTask];
        }

        try
        {
            Task.WaitAll(tasks, TimeSpan.FromSeconds(5));
        }
        catch (Exception ex) when (ex is AggregateException or ObjectDisposedException)
        {
            // The operation logged its own failure.
        }

        _disposed.Dispose();
    }

    private void EndCheck(CancellationTokenSource source)
    {
        lock (_gate)
        {
            if (ReferenceEquals(_check, source))
            {
                _check = null;
            }
        }

        source.Dispose();
    }

    private void EndDownload()
    {
        lock (_gate)
        {
            _downloading = false;
        }
    }

    // Called under `_gate`: the task is stored before the operation can end, because its end takes the same lock.
    private Task Start(Func<Task> work, System.Action release)
    {
        try
        {
            return Task.Run(work);
        }
        catch (Exception ex) when (ex is not OutOfMemoryException)
        {
            release();
            _log.Warn(Src, "updateWorkNotStarted", error: ex);
            return Task.CompletedTask;
        }
    }

    // ── Check ──────────────────────────────────────────────────────────────────

    private async Task CheckCoreAsync(CancellationToken token)
    {
        Info("updateCheck", new Dictionary<string, object?>
        {
            ["api"] = SourceUrl,
            ["current"] = _currentVersion,
            ["channel"] = _channel == UpdateChannel.Prerelease ? "prerelease" : "release",
        });

        var fetched = await FetchReleaseAsync(token).ConfigureAwait(false);
        if (fetched.Failure is { } failure)
        {
            if (failure.Reason == "noRelease")
            {
                Info("updateCheckNoRelease", null);
                return;
            }

            if (failure.Reason != "cancelled")
            {
                var data = new Dictionary<string, object?> { ["reason"] = failure.Reason };
                if (failure.Status is { } status)
                {
                    data["status"] = status;
                }

                _log.Warn(Src, "updateCheckFailed", data);
            }

            return;
        }

        var decision = Decide(fetched.Releases!);
        if (decision is RequestParse<UpdateOffer>.Invalid invalid)
        {
            Info("updateCheckNoUpdate", new Dictionary<string, object?> { ["reason"] = invalid.Reason });
            return;
        }

        var offer = ((RequestParse<UpdateOffer>.Parsed)decision).Value;

        // A download took over (or the app closes) while the answer was on its way: the offer is stale, so it goes nowhere.
        if (token.IsCancellationRequested)
        {
            Info("updateCheckDropped", new Dictionary<string, object?> { ["version"] = offer.Version, ["reason"] = _disposed.IsCancellationRequested ? "disposed" : "download" });
            return;
        }

        Info("updateAvailable", new Dictionary<string, object?> { ["version"] = offer.Version, ["current"] = _currentVersion });
        _post(new UpdateAvailable(offer.Version));
    }

    /// <summary>The answer of the source: the releases it holds (one for <c>releases/latest</c>, the list for the <c>prerelease</c> channel), or why there is none.</summary>
    private sealed record Fetch(IReadOnlyList<GitHubRelease>? Releases, FetchFailure? Failure);

    private sealed record FetchFailure(string Reason, int? Status);

    /// <summary>The address the channel asks: <c>releases/latest</c> or, on the <c>prerelease</c> channel, the list of releases.</summary>
    private string SourceUrl => _channel == UpdateChannel.Prerelease ? _endpoint.ReleasesUrl : _endpoint.LatestUrl;

    /// <summary>The decision of the channel, for a check and for a download alike: <see cref="UpdateOffer.Decide"/> on <c>release</c>, <see cref="UpdateOffer.Choose"/> on <c>prerelease</c>. The rejected list is read once per decision.</summary>
    private RequestParse<UpdateOffer> Decide(IReadOnlyList<GitHubRelease> releases)
    {
        var rejected = ReadRejected();
        return _channel == UpdateChannel.Prerelease
            ? UpdateOffer.Choose(_currentVersion, releases, rejected, _endpoint)
            : UpdateOffer.Decide(_currentVersion, releases[0], rejected, _endpoint);
    }

    /// <summary>One <c>GET</c> of the channel source within the check timeout: the releases, or why there is none (<c>noRelease</c> for a 404 and, on the <c>prerelease</c> channel, for an empty list). When <paramref name="owner"/> ends it, the failure is <c>cancelled</c>, not <c>timeout</c>.</summary>
    private async Task<Fetch> FetchReleaseAsync(CancellationToken owner)
    {
        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(owner);
        timeout.CancelAfter(_checkTimeout);
        try
        {
            var list = _channel == UpdateChannel.Prerelease;
            var response = await _transport.GetTextAsync(new Uri(SourceUrl), list ? ReleaseListLimit : ReleaseJsonLimit, timeout.Token).ConfigureAwait(false);
            if (response.Status == 404)
            {
                return new Fetch(null, new FetchFailure("noRelease", 404));
            }

            if (response.Status is < 200 or > 299 || response.Text is null)
            {
                return new Fetch(null, new FetchFailure("httpStatus", response.Status));
            }

            if (list)
            {
                if (GitHubRelease.ParseList(response.Text) is not RequestParse<IReadOnlyList<GitHubRelease>>.Parsed { Value: var releases })
                {
                    return new Fetch(null, new FetchFailure(GitHubRelease.InvalidRelease, null));
                }

                return releases.Count == 0
                    ? new Fetch(null, new FetchFailure("noRelease", null))
                    : new Fetch(releases, null);
            }

            return GitHubRelease.Parse(response.Text) is RequestParse<GitHubRelease>.Parsed parsed
                ? new Fetch([parsed.Value], null)
                : new Fetch(null, new FetchFailure(GitHubRelease.InvalidRelease, null));
        }
        catch (OperationCanceledException)
        {
            return new Fetch(null, new FetchFailure(owner.IsCancellationRequested ? "cancelled" : "timeout", null));
        }
        catch (UpdateTransportException ex)
        {
            return new Fetch(null, new FetchFailure(ex.Reason, null));
        }
    }

    /// <summary>The rejected versions, an empty list when there is no file, <c>null</c> (with a warning) when the file cannot be read.</summary>
    private IReadOnlyList<RejectedVersion>? ReadRejected()
    {
        string? text;
        try
        {
            text = _readRejected();
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            _log.Warn(Src, "rejectedVersionsUnreadable", new Dictionary<string, object?> { ["reason"] = "readFailed" }, ex);
            return null;
        }

        if (text is null)
        {
            return [];
        }

        var parse = RejectedVersions.Parse(text);
        if (parse is RequestParse<IReadOnlyList<RejectedVersion>>.Parsed parsed)
        {
            return parsed.Value;
        }

        _log.Warn(Src, "rejectedVersionsUnreadable", new Dictionary<string, object?> { ["reason"] = ((RequestParse<IReadOnlyList<RejectedVersion>>.Invalid)parse).Reason });
        return null;
    }

    // ── Download ───────────────────────────────────────────────────────────────

    private async Task DownloadCoreAsync(DownloadUpdate command)
    {
        Info("updateDownload", new Dictionary<string, object?> { ["version"] = command.Version, ["cmdId"] = command.CmdId });

        if (!VersionFolder.IsValidName(command.Version)
            || string.Equals(command.Version, _currentVersion, StringComparison.Ordinal))
        {
            Fail(command, ErrorCode.UpdateDownloadFailed, "badVersion");
            return;
        }

        // Nothing to clean up before this point, so the answers above go out at once.
        var outcome = new Outcome();
        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(_disposed.Token);
        timeout.CancelAfter(_downloadTimeout);
        var token = timeout.Token;

        var zipName = UpdateOffer.ZipNameOf(command.Version);
        var zipPath = Path.Combine(_stagingDir, zipName);
        var shaPath = zipPath + ".sha256";
        var partials = new[] { zipPath + ".partial", shaPath + ".partial" };
        string? extracting = null;
        try
        {
            // The same decision as the check, on a fresh answer: the version the user chose must still be the offer.
            var fetched = await FetchReleaseAsync(_disposed.Token).ConfigureAwait(false);
            if (fetched.Failure is { } failure)
            {
                // Dispose cancelled the request: the app is closing and nobody waits for a result.
                if (failure.Reason == "cancelled")
                {
                    return;
                }

                Fail(command, ErrorCode.UpdateDownloadFailed, failure.Reason == "noRelease" ? "releaseChanged" : failure.Reason, status: failure.Status, outcome: outcome);
                return;
            }

            var decision = Decide(fetched.Releases!);
            if (decision is not RequestParse<UpdateOffer>.Parsed { Value: var offer } || !string.Equals(offer.Version, command.Version, StringComparison.Ordinal))
            {
                // `cause` says why the chosen version is no longer the offer (a draft, a rejected version, an unreadable list...), so the log can tell them apart.
                var cause = decision is RequestParse<UpdateOffer>.Invalid invalid ? invalid.Reason : "otherVersion";
                Fail(command, ErrorCode.UpdateDownloadFailed, "releaseChanged", cause: cause, outcome: outcome);
                return;
            }

            Directory.CreateDirectory(_stagingDir);
            SweepLeftovers();
            DeleteQuietly(zipPath);
            DeleteQuietly(shaPath);

            // The sum first: a bad file stops before the large download.
            if (await DownloadAsync(command, new Uri(offer.ShaUrl), shaPath, ChecksumFileLimit, outcome, token).ConfigureAwait(false) is false)
            {
                return;
            }

            var expected = Sha256File.Parse(await File.ReadAllTextAsync(shaPath, token).ConfigureAwait(false), offer.ZipName);
            if (expected is not RequestParse<string>.Parsed { Value: var expectedSum })
            {
                Fail(command, ErrorCode.UpdateDownloadFailed, Sha256File.ChecksumFileInvalid, outcome: outcome);
                return;
            }

            if (await DownloadAsync(command, new Uri(offer.ZipUrl), zipPath, PackageLimit, outcome, token).ConfigureAwait(false) is false)
            {
                return;
            }

            var actual = await HashAsync(zipPath, token).ConfigureAwait(false);
            if (!string.Equals(actual, expectedSum, StringComparison.Ordinal))
            {
                _log.Warn(Src, "updateChecksumMismatch", new Dictionary<string, object?>
                {
                    ["version"] = command.Version,
                    ["expected"] = expectedSum,
                    ["actual"] = actual,
                });
                Report(new CommandFailed(command.CmdId, ErrorCode.UpdateChecksumMismatch), outcome);
                return;
            }

            extracting = Path.Combine(_installRoot, LeftoverFolderName(PartialKind, command.Version));
            ZipFile.ExtractToDirectory(zipPath, extracting);
            if (!File.Exists(Path.Combine(extracting, VersionFolder.ExeName)))
            {
                Fail(command, ErrorCode.UpdateDownloadFailed, "badPackage", outcome: outcome);
                return;
            }

            var target = Path.Combine(_installRoot, command.Version);
            if (!Place(command, extracting, target, outcome))
            {
                return;
            }

            extracting = null;
            Info("updateStaged", new Dictionary<string, object?> { ["version"] = command.Version, ["path"] = target });
            Report(new UpdateStaged(command.Version, target), outcome);
        }
        catch (OperationCanceledException) when (!_disposed.IsCancellationRequested)
        {
            Fail(command, ErrorCode.UpdateDownloadFailed, "timeout", outcome: outcome);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or InvalidDataException or NotSupportedException or ArgumentException)
        {
            // A zip with an entry name that Windows refuses (a colon, a reserved name) is a bad package, not a disk problem.
            var badPackage = ex is InvalidDataException or NotSupportedException or ArgumentException;
            Fail(command, ErrorCode.UpdateDownloadFailed, badPackage ? "badPackage" : "fileError", ex, outcome: outcome);
        }
        finally
        {
            foreach (var partial in partials)
            {
                DeleteQuietly(partial);
            }

            if (extracting is not null)
            {
                DeleteDirectoryQuietly(extracting);
            }

            // Success or failure, the zip and the sum are of no use now: a retry downloads them again.
            DeleteQuietly(zipPath);
            DeleteQuietly(shaPath);

            if (outcome.Message is { } message)
            {
                _post(message);
            }
        }
    }

    /// <summary>One file to <paramref name="path"/> through a <c>.partial</c> name; <c>false</c> after it answered <see cref="CommandFailed"/>.</summary>
    private async Task<bool> DownloadAsync(DownloadUpdate command, Uri uri, string path, long limit, Outcome outcome, CancellationToken token)
    {
        var partial = path + ".partial";
        int status;
        try
        {
            status = await _transport.DownloadToFileAsync(uri, partial, limit, token).ConfigureAwait(false);
        }
        catch (UpdateTransportException ex)
        {
            Fail(command, ErrorCode.UpdateDownloadFailed, ex.Reason, outcome: outcome);
            return false;
        }

        if (status is < 200 or > 299)
        {
            Fail(command, ErrorCode.UpdateDownloadFailed, "httpStatus", status: status, outcome: outcome);
            return false;
        }

        File.Move(partial, path, overwrite: true);
        return true;
    }

    /// <summary>
    /// Puts the unpacked folder at <paramref name="target"/>. An existing folder of that version (an earlier download that was not applied) is moved aside first and deleted after the move,
    /// so the target is never half old and half new. A failed move answers <c>versionDirBusy</c> and brings the old folder back when it can.
    /// </summary>
    private bool Place(DownloadUpdate command, string unpacked, string target, Outcome outcome)
    {
        string? stale = null;
        try
        {
            if (Directory.Exists(target))
            {
                stale = Path.Combine(_installRoot, LeftoverFolderName(StaleKind, command.Version));
                Directory.Move(target, stale);
            }

            Directory.Move(unpacked, target);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            if (stale is not null && !Directory.Exists(target))
            {
                try
                {
                    Directory.Move(stale, target);
                }
                catch (Exception restore) when (restore is IOException or UnauthorizedAccessException)
                {
                    _log.Warn(Src, "updateStaleDirLeft", new Dictionary<string, object?> { ["path"] = stale }, restore);
                }
            }

            Fail(command, ErrorCode.UpdateDownloadFailed, "versionDirBusy", ex, outcome: outcome);
            return false;
        }

        if (stale is not null)
        {
            try
            {
                Directory.Delete(stale, recursive: true);
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
            {
                _log.Warn(Src, "updateStaleDirLeft", new Dictionary<string, object?> { ["path"] = stale }, ex);
            }
        }

        return true;
    }

    // ── Helpers ────────────────────────────────────────────────────────────────

    // `.<version>.partial-<guid>` and `.<version>.stale-<guid>`: what a run leaves in the install root when the process ends during an unpack or a swap (a kill, a crash, a power cut).
    private const string PartialKind = "partial";
    private const string StaleKind = "stale";

    private static readonly Regex LeftoverName = new($@"^\.[0-9A-Za-z.-]+\.({PartialKind}|{StaleKind})-[0-9a-f]{{32}}\z", RegexOptions.CultureInvariant);

    private static string LeftoverFolderName(string kind, string version) => $".{version}.{kind}-{Guid.NewGuid():N}";

    /// <summary>Removes such folders of earlier runs before this run makes its own, so a crash does not leave a package-sized folder behind for good. Best effort.</summary>
    private void SweepLeftovers()
    {
        try
        {
            foreach (var directory in Directory.EnumerateDirectories(_installRoot))
            {
                if (LeftoverName.IsMatch(Path.GetFileName(directory)))
                {
                    DeleteDirectoryQuietly(directory);
                }
            }
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            _log.Warn(Src, "updateSweepFailed", error: ex);
        }
    }

    private static async Task<string> HashAsync(string path, CancellationToken token)
    {
        await using var stream = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read, 81920, useAsync: true);
        return Convert.ToHexStringLower(await SHA256.HashDataAsync(stream, token).ConfigureAwait(false));
    }

    private void Fail(DownloadUpdate command, ErrorCode code, string reason, Exception? error = null, int? status = null, string? cause = null, Outcome? outcome = null)
    {
        var data = new Dictionary<string, object?> { ["cmdId"] = command.CmdId, ["version"] = command.Version, ["reason"] = reason };
        if (status is { } value)
        {
            data["status"] = value;
        }

        if (cause is not null)
        {
            data["cause"] = cause;
        }

        _log.Warn(Src, "updateDownloadFailed", data, error);
        Report(new CommandFailed(command.CmdId, code), outcome);
    }

    /// <summary>
    /// A download answers only after its files are cleaned up: whoever reads the result (the Orchestrator, a test) then finds no staging file and no unpack folder.
    /// With an <paramref name="outcome"/> the answer waits for the <c>finally</c> of the download, which posts it after the cleanup; without one it goes out at once.
    /// </summary>
    private void Report(IOrchestratorMessage message, Outcome? outcome)
    {
        if (outcome is null)
        {
            _post(message);
        }
        else
        {
            outcome.Message = message;
        }
    }

    /// <summary>The one answer of a download, held until its cleanup is done.</summary>
    private sealed class Outcome
    {
        public IOrchestratorMessage? Message { get; set; }
    }

    private void Info(string msg, IReadOnlyDictionary<string, object?>? data) => _log.Info(Src, msg, data);

    private static void DeleteQuietly(string path)
    {
        try
        {
            File.Delete(path);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            // A file that cannot be deleted now is overwritten by the next download.
        }
    }

    private static void DeleteDirectoryQuietly(string path)
    {
        try
        {
            Directory.Delete(path, recursive: true);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            // Left behind only when the disk refuses; the next download of this version uses a new folder name.
        }
    }
}
