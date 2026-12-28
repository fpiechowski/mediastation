using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.Http;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using MediaStation.Core.Contracts;
using MediaStation.Core.Logging;
using MediaStation.Core.Moonlight;
using MediaStation.Core.Ports;

namespace MediaStation.App.Hosts.Catalog;

/// <summary>
/// The adapter of the Moonlight catalog port (AD-29). Only it knows the store reader, the memory, the addresses and the protocol of a computer. It reads the
/// store off the caller's thread and asks each computer with one HTTP GET of <c>serverinfo</c>; it never writes to Moonlight and never pairs. A computer
/// gets 2 seconds over HTTP; all its addresses are asked at once, and the first good answer wins. A paired computer that answered is asked a second time,
/// over HTTPS with the client key of Moonlight (<see cref="IMoonlightHttps"/>); a good answer of it wins, and each failure keeps the value of HTTP. Both
/// questions of one computer end within 5 seconds. No log entry and no message carries an address, a certificate or a key.
/// The games of one computer come from <see cref="IMoonlightGamesReader"/> within 30 seconds; their covers go to <c>data\images\</c>. The list is merged with
/// the known games: it says nothing about the games that Moonlight hides, gives them in the order of the computer and can lose a character of a title. No log
/// entry carries a title or a name of a computer.
/// </summary>
internal sealed class MoonlightCatalog : IMoonlightCatalog, IDisposable
{
    /// <summary>The time of one question over HTTP to one computer, with all its addresses (E03-REQ-02).</summary>
    public static readonly TimeSpan AskTimeout = TimeSpan.FromSeconds(2);

    /// <summary>The time of one read of one computer, over HTTP and HTTPS together (E03-REQ-12).</summary>
    public static readonly TimeSpan ReadTimeout = TimeSpan.FromSeconds(5);

    /// <summary>The time of the question before the start of a game, over HTTP and HTTPS together (AD-30): Core waits 2 seconds for it.</summary>
    public static readonly TimeSpan BeforeStartTimeout = TimeSpan.FromMilliseconds(1800);

    /// <summary>The time of one read of the games of one computer, covers included (AD-29).</summary>
    public static readonly TimeSpan GamesTimeout = TimeSpan.FromSeconds(30);

    /// <summary>The time of one read of the store (DW-618).</summary>
    public static readonly TimeSpan StoreTimeout = TimeSpan.FromSeconds(5);

    /// <summary>The HTTPS port of a computer whose HTTP answer gives none.</summary>
    public const int DefaultHttpsPort = 47984;

    private readonly IMoonlightStoreReader? _reader;
    private readonly string _memoryPath;
    private readonly Action<IOrchestratorMessage> _post;
    private readonly ILog _log;
    private readonly IMoonlightHttps _https;
    private readonly TimeProvider _time;
    private readonly IMoonlightGamesReader? _games;
    private readonly string? _images;
    private readonly HttpClient _http;

    // The code page of the output of `list`, for the titles that it changes.
    private readonly Encoding _ansi = MoonlightListCsv.AnsiEncoding();
    private readonly CancellationTokenSource _closing = new();
    private readonly Lock _gate = new();
    private readonly Dictionary<string, (bool Https, MoonlightHttpsFailure? Failure)> _sources = [];
    private CatalogMemory _memory;

    // Whether the last write of the memory failed, so the next read of the store writes it again.
    private bool _unsaved;

    // The last read of the store that started; a question over HTTPS waits for it.
    private Task _storeRead = Task.CompletedTask;

    // The keys of the last good read of the store: only in the memory of the process, in no file.
    private StoredClient? _client;
    private Dictionary<string, string?> _serverCertificates = [];

    /// <param name="reader">The reader of the store, or <c>null</c> in a build without one.</param>
    /// <param name="memoryPath">The file of <see cref="MoonlightCatalogFile"/>.</param>
    /// <param name="memory">What <see cref="MoonlightCatalogFile.Load"/> gave before the first snapshot.</param>
    /// <param name="https">The question over HTTPS; <see cref="Dispose"/> disposes it.</param>
    /// <param name="time">The clock of the time limits.</param>
    /// <param name="games">The reader of the games, or <c>null</c> in a build without one.</param>
    /// <param name="images">The folder of the covers, <c>data\images\</c>; without it no cover goes to Core.</param>
    public MoonlightCatalog(
        IMoonlightStoreReader? reader,
        string memoryPath,
        CatalogMemory memory,
        Action<IOrchestratorMessage> post,
        ILog log,
        IMoonlightHttps https,
        TimeProvider? time = null,
        IMoonlightGamesReader? games = null,
        string? images = null)
    {
        ArgumentNullException.ThrowIfNull(memoryPath);
        ArgumentNullException.ThrowIfNull(memory);
        ArgumentNullException.ThrowIfNull(post);
        ArgumentNullException.ThrowIfNull(log);
        ArgumentNullException.ThrowIfNull(https);

        _reader = reader;
        _memoryPath = memoryPath;
        _memory = memory;
        _post = post;
        _log = log;
        _https = https;
        _time = time ?? TimeProvider.System;
        _games = games;
        _images = images;

        // A computer is on the home network: no proxy, no redirect and no cookie. Each question has its own limit.
        _http = new HttpClient(new SocketsHttpHandler { UseProxy = false, AllowAutoRedirect = false, UseCookies = false }, disposeHandler: true)
        {
            Timeout = Timeout.InfiniteTimeSpan,
        };
    }

    public void ReadStore(ReadMoonlightStore command)
    {
        ArgumentNullException.ThrowIfNull(command);
        lock (_gate)
        {
            _storeRead = Task.Run(() => ReadStoreAsync(command.CmdId));
        }
    }

    public void Ask(AskMoonlightComputers command)
    {
        ArgumentNullException.ThrowIfNull(command);
        foreach (var hostId in command.HostIds)
        {
            _ = Task.Run(() => AskOneAsync(command.CmdId, hostId, command.BeforeStart ? BeforeStartTimeout : ReadTimeout));
        }
    }

    public void ReadGames(ReadMoonlightGames command)
    {
        ArgumentNullException.ThrowIfNull(command);
        _ = Task.Run(() => ReadGamesAsync(command.CmdId, command.HostId));
    }

    /// <summary>
    /// Stops the running questions; their answers come to a loop that no longer reads them. When it returns, the key of Moonlight is in no container,
    /// unless Windows refuses the delete; then the sweep at the next start removes it.
    /// </summary>
    public void Dispose()
    {
        if (_closing.IsCancellationRequested)
        {
            return;
        }

        _closing.Cancel();
        _http.Dispose();
        _https.Dispose();
    }

    private async Task ReadStoreAsync(long cmdId)
    {
        var answer = new MoonlightStoreRead(cmdId, MoonlightStoreStatus.Unreadable, MoonlightStoreError.ReadFailed, []);
        var posted = false;
        try
        {
            // A read of the registry cannot be stopped. After the limit its result is dropped, so it changes neither the memory nor the keys.
            var read = _reader is { } reader ? await Task.Run(reader.Read).WaitAsync(StoreTimeout, _time).ConfigureAwait(false) : null;
            if (read is null)
            {
                answer = new MoonlightStoreRead(cmdId, MoonlightStoreStatus.NoReader, null, []);
            }
            else if (read.Status == MoonlightStoreStatus.Ok && (NoneUsable(read) || LostItsArray(read)))
            {
                // Entries, but none with a uuid, or no array at all while the memory has computers: the format is not the known one. An empty list would
                // drop every remembered computer.
                answer = new MoonlightStoreRead(cmdId, MoonlightStoreStatus.Unreadable, MoonlightStoreError.UnknownFormat, []);
            }
            else if (read.Status == MoonlightStoreStatus.Ok)
            {
                KeepKeys(read);
                lock (_gate)
                {
                    answer = new MoonlightStoreRead(cmdId, MoonlightStoreStatus.Ok, null, Remember(read.Computers));
                    posted = true;
                    _post(answer);
                }
            }
            else
            {
                answer = new MoonlightStoreRead(cmdId, read.Status, read.Error, []);
            }
        }
        catch (Exception ex) when (ex is not OutOfMemoryException)
        {
            // The text of the exception can hold a path, a name or an address.
            _log.Warn(MoonlightCatalogFile.Src, "moonlightStoreReadFailed", new Dictionary<string, object?> { ["reason"] = ex.GetType().Name });
        }
        finally
        {
            if (!posted)
            {
                _post(answer);
            }
        }
    }

    private static bool IsUsable(StoredComputer computer) => computer.Uuid.Length > 0;

    private static bool NoneUsable(StoreRead read) => read.Computers.Count > 0 && !read.Computers.Any(IsUsable);

    // A new Moonlight has no array of computers, and then the memory is empty too (INV-4).
    private bool LostItsArray(StoreRead read)
    {
        lock (_gate)
        {
            return !read.HasList && _memory.Computers.Count > 0;
        }
    }

    // Only a good read changes the keys: a good read without a key drops the old one, and a failed read keeps them.
    private void KeepKeys(StoreRead read)
    {
        var certificates = new Dictionary<string, string?>(StringComparer.OrdinalIgnoreCase);
        foreach (var computer in read.Computers.Where(IsUsable))
        {
            certificates.TryAdd(computer.Uuid, computer.ServerCertificatePem);
        }

        lock (_gate)
        {
            _client = read.Client;
            _serverCertificates = certificates;
        }
    }

    // A known computer keeps its place and its flags, a new one goes to the end, and a missing one leaves. The file is written only on a change.
    private MoonlightComputer[] Remember(IReadOnlyList<StoredComputer> stored)
    {
        lock (_gate)
        {
            var byId = new Dictionary<string, StoredComputer>(StringComparer.OrdinalIgnoreCase);
            // The memory takes only entries that <see cref="MoonlightCatalogFile.Load"/> accepts: one bad entry would drop the whole file.
            foreach (var computer in stored.Where(IsUsable))
            {
                byId.TryAdd(computer.Uuid, computer);
            }

            var next = new List<RememberedComputer>(byId.Count);
            foreach (var known in _memory.Computers)
            {
                if (byId.Remove(known.Uuid, out var found))
                {
                    next.Add(Remembered(found, known.Leading, known.SawRunningGame, known.Games));
                }
            }

            foreach (var computer in stored)
            {
                if (byId.Remove(computer.Uuid, out var added))
                {
                    next.Add(Remembered(added, leading: !_memory.EverListed, sawRunningGame: false, known: []));
                }
            }

            var memory = _memory with { EverListed = _memory.EverListed || next.Count > 0, Computers = next };
            if (_unsaved || !Same(_memory, memory))
            {
                _memory = memory;
                _unsaved = !MoonlightCatalogFile.Save(_memoryPath, memory, _log);
            }

            return [.. next.Select(computer => computer.ToComputer(_images))];
        }
    }

    private static RememberedComputer Remembered(StoredComputer computer, bool leading, bool sawRunningGame, IReadOnlyList<MoonlightGame> known) =>
        new(
            computer.Uuid,
            computer.Name,
            computer.Paired,
            leading,
            sawRunningGame,
            [.. computer.Addresses.Where(static address => address is { Host.Length: > 0, Port: > 0 and <= 65535 })],
            GamesOfStore(computer.Games, known));

    // A list of the store wins and takes the known covers by id; an empty one keeps the known games. The false entry of Vibepollo comes from no source.
    private static IReadOnlyList<MoonlightGame> GamesOfStore(IReadOnlyList<MoonlightGame> stored, IReadOnlyList<MoonlightGame> known)
    {
        var games = MoonlightGameList.Accept(stored).Games;
        if (games.Count == 0)
        {
            return known;
        }

        var covers = CoversOf(known);
        return [.. games.Select(game => game.Cover is null ? game with { Cover = covers.GetValueOrDefault(game.Id) } : game)];
    }

    private static Dictionary<int, string?> CoversOf(IReadOnlyList<MoonlightGame> games)
    {
        var covers = new Dictionary<int, string?>();
        foreach (var game in games)
        {
            covers.TryAdd(game.Id, game.Cover);
        }

        return covers;
    }

    private static bool Same(CatalogMemory left, CatalogMemory right) =>
        left.EverListed == right.EverListed
        && left.Computers.Count == right.Computers.Count
        && left.Computers.Zip(right.Computers).All(static pair =>
            pair.First.ToComputer().Equals(pair.Second.ToComputer())
            && pair.First.SawRunningGame == pair.Second.SawRunningGame
            && pair.First.Addresses.SequenceEqual(pair.Second.Addresses));

    private RememberedComputer? Find(string hostId)
    {
        lock (_gate)
        {
            return _memory.Computers.FirstOrDefault(computer => MoonlightComputer.HostIdOf(computer.Uuid) == hostId);
        }
    }

    // Exactly one answer, also after an error. The limit is one for the list and its covers: a cover that does not come in it is no cover.
    private async Task ReadGamesAsync(long cmdId, string hostId)
    {
        var answer = new MoonlightGamesRead(cmdId, hostId, MoonlightGamesStatus.Failed, []);
        var posted = false;
        using var term = new CancellationTokenSource(GamesTimeout, _time);
        try
        {
            if (_games is not { } reader)
            {
                answer = answer with { Status = MoonlightGamesStatus.NoReader };
                return;
            }

            if (Find(hostId) is not { } computer)
            {
                return;
            }

            using var limit = CancellationTokenSource.CreateLinkedTokenSource(_closing.Token, term.Token);
            var token = limit.Token;

            // The same argument as of `stream` and `quit`: the uuid of the tile id, in small letters (AD-29, "Argument hosta").
            var uuid = hostId[MoonlightComputer.IdPrefix.Length..];
            var listed = await Task.Run(() => reader.ReadAsync(uuid, token), token).WaitAsync(token).ConfigureAwait(false);
            if (listed.Any(static game => game.Id == MoonlightGameList.DeniedEntryId))
            {
                answer = answer with { Status = MoonlightGamesStatus.Denied };
                return;
            }

            var games = new List<MoonlightGame>(listed.Count);
            var ids = new HashSet<int>();
            var missing = 0;
            var added = 0;
            var addedBytes = 0L;
            foreach (var game in listed.Where(game => ids.Add(game.Id)))
            {
                string? cover = null;
                var image = await CoverOfAsync(game, token).ConfigureAwait(false);

                // The end of MediaStation is no result: the memory stays as it is.
                _closing.Token.ThrowIfCancellationRequested();
                if (image is { Length: > 0 } && _images is not null)
                {
                    var (name, isNew) = MoonlightCovers.Save(_images, image);
                    cover = name;
                    if (isNew)
                    {
                        added++;
                        addedBytes += image.Length;
                    }
                }

                if (cover is null)
                {
                    missing++;
                }

                games.Add(new MoonlightGame(game.Id, game.Title, game.Hidden, cover));
            }

            lock (_gate)
            {
                if (KeepGames(computer.Uuid, games) is { } kept)
                {
                    posted = true;
                    _post(answer with { Status = MoonlightGamesStatus.Ok, Games = kept.ToComputer(_images).Games });
                }
            }

            if (added > 0)
            {
                _log.Info(MoonlightCatalogFile.Src, "moonlightCoversSaved", new Dictionary<string, object?>
                {
                    ["appId"] = hostId,
                    ["count"] = added,
                    ["averageBytes"] = addedBytes / added,
                });
            }

            if (missing > 0)
            {
                _log.Info(MoonlightCatalogFile.Src, "moonlightCoversMissing", new Dictionary<string, object?> { ["appId"] = hostId, ["count"] = missing });
            }
        }
        catch (Exception ex) when (ex is not OutOfMemoryException)
        {
            if (!_closing.IsCancellationRequested)
            {
                // Only a code or the type: the text of the exception can hold a name, a title, a path or an address.
                var failure = term.IsCancellationRequested ? null : ex as MoonlightListException;
                var data = new Dictionary<string, object?>
                {
                    ["appId"] = hostId,
                    ["reason"] = term.IsCancellationRequested ? "timeout" : failure?.Reason ?? ex.GetType().Name,
                };
                if (failure?.ExitCode is { } exitCode)
                {
                    data["exitCode"] = exitCode;
                }

                _log.Warn(MoonlightCatalogFile.Src, "moonlightGamesReadFailed", data);
            }
        }
        finally
        {
            if (!posted)
            {
                _post(answer);
            }
        }
    }

    // A cover that fails is no failed list.
    private static async Task<byte[]?> CoverOfAsync(ListedGame game, CancellationToken limit)
    {
        if (game.Cover is not { } cover)
        {
            return null;
        }

        try
        {
            return await Task.Run(() => cover(limit), limit).WaitAsync(limit).ConfigureAwait(false);
        }
        catch (Exception ex) when (ex is not OutOfMemoryException)
        {
            return null;
        }
    }

    // The new list in the memory, under the gate; null when the computer left during the read. The file is written only on a change.
    private RememberedComputer? KeepGames(string uuid, IReadOnlyList<MoonlightGame> read)
    {
        var computers = _memory.Computers.ToList();
        var index = computers.FindIndex(computer => computer.Uuid == uuid);
        if (index < 0)
        {
            return null;
        }

        // Moonlight sorts its window and its store by the name in small letters, without culture; the order of the reply is the order of the computer.
        var known = new Dictionary<int, MoonlightGame>();
        foreach (var game in computers[index].Games)
        {
            known.TryAdd(game.Id, game);
        }

        IReadOnlyList<MoonlightGame> games =
        [
            .. read.Select(game => known.TryGetValue(game.Id, out var before) ? Merged(game, before) : game)
                .OrderBy(game => game.Title.ToLowerInvariant(), StringComparer.Ordinal),
        ];
        var kept = computers[index] with { Games = games };
        var changed = !computers[index].Games.SequenceEqual(games);
        computers[index] = kept;
        if (changed || _unsaved)
        {
            _memory = _memory with { Computers = computers };
            _unsaved = !MoonlightCatalogFile.Save(_memoryPath, _memory, _log);
        }

        return kept;
    }

    // The list knows no hidden game, so the mark of the store stays; the store also removes it. A cover that did not come keeps the known one: its file is
    // still there.
    private MoonlightGame Merged(MoonlightGame listed, MoonlightGame known) => listed with
    {
        Title = MoonlightListCsv.IsSameInAnsi(known.Title, listed.Title, _ansi) ? known.Title : listed.Title,
        Hidden = listed.Hidden || known.Hidden,
        Cover = listed.Cover ?? known.Cover,
    };

    // Exactly one answer for each asked computer, also after an error.
    private async Task AskOneAsync(long cmdId, string hostId, TimeSpan timeout)
    {
        var answer = new MoonlightComputerRead(cmdId, hostId, false, RunningGame.Unknown);
        try
        {
            if (Find(hostId) is { } computer)
            {
                using var term = new CancellationTokenSource(timeout, _time);
                using var limit = CancellationTokenSource.CreateLinkedTokenSource(_closing.Token, term.Token);
                if (await ReplyOfAsync(computer, limit.Token).ConfigureAwait(false) is { } found)
                {
                    var (reply, address) = found;
                    var game = RunningGame.FromServerInfo(reply.CurrentGame, SawRunningGame(computer.Uuid, reply));
                    answer = answer with { Answered = true, Game = game };

                    // A build without a reader has no key, so it opens no HTTPS connection and logs no source.
                    if (computer.Paired && _reader is not null)
                    {
                        var port = reply.HttpsPort ?? DefaultHttpsPort;
                        answer = answer with { Game = await OverHttpsAsync(computer.Uuid, address.Host, port, game, limit.Token).ConfigureAwait(false) };
                    }
                }
            }
        }
        catch (Exception ex) when (ex is not OutOfMemoryException)
        {
            // Not answered. The text of the exception holds the address, so nothing is logged.
        }
        finally
        {
            _post(answer);
        }
    }

    // The value of HTTPS, or the given value of HTTP after any failure; the log tells which of the two it was.
    private async Task<RunningGame> OverHttpsAsync(string uuid, string host, int port, RunningGame fallback, CancellationToken limit)
    {
        MoonlightHttpsAnswer answer;
        try
        {
            Task storeRead;
            lock (_gate)
            {
                storeRead = _storeRead;
            }

            // Without the wait the first question after the start would find no key.
            await storeRead.WaitAsync(limit).ConfigureAwait(false);

            StoredClient? client;
            string? serverCertificate;
            lock (_gate)
            {
                client = _client;
                serverCertificate = _serverCertificates.GetValueOrDefault(uuid);
            }

            answer = client is { CertificatePem.Length: > 0, KeyPem.Length: > 0 }
                ? await _https.AskAsync(new MoonlightHttpsQuestion(host, port, uuid, serverCertificate, client), limit).ConfigureAwait(false)
                : MoonlightHttpsAnswer.Failed(MoonlightHttpsFailure.NoKey);
        }
        catch (Exception ex) when (ex is not OutOfMemoryException)
        {
            // Only the code goes to the log: the text of the exception can hold the address.
            answer = MoonlightHttpsAnswer.Failed(limit.IsCancellationRequested ? MoonlightHttpsFailure.Timeout : MoonlightHttpsFailure.Connect);
        }

        LogSource(MoonlightComputer.HostIdOf(uuid), answer);
        return answer.CurrentGame is { } game ? RunningGame.FromHttpsServerInfo(game, answer.HidesOtherGames) : fallback;
    }

    // One entry for the first read of a computer and one for each change of the way or of the reason; none at the end of the application.
    private void LogSource(string appId, MoonlightHttpsAnswer answer)
    {
        var source = (Https: answer.CurrentGame is not null, answer.Failure);
        lock (_gate)
        {
            if (_closing.IsCancellationRequested || (_sources.TryGetValue(appId, out var last) && last == source))
            {
                return;
            }

            _sources[appId] = source;
        }

        var data = new Dictionary<string, object?> { ["appId"] = appId, ["source"] = source.Https ? "https" : "http" };
        if (answer.Failure is { } failure)
        {
            data["reason"] = CodeOf(failure);
        }

        _log.Info(MoonlightCatalogFile.Src, "moonlightGameSource", data);
    }

    private static string CodeOf(MoonlightHttpsFailure failure) => failure switch
    {
        MoonlightHttpsFailure.NoKey => "noKey",
        MoonlightHttpsFailure.KeyRejected => "keyRejected",
        MoonlightHttpsFailure.KeyStore => "keyStore",
        MoonlightHttpsFailure.ServerCertificate => "serverCertificate",
        MoonlightHttpsFailure.Timeout => "timeout",
        MoonlightHttpsFailure.Response => "response",
        _ => "connect",
    };

    // Whether the computer ever reported a running game, this answer included; the first time goes to the memory.
    private bool SawRunningGame(string uuid, ServerInfoReply reply)
    {
        lock (_gate)
        {
            var index = _memory.Computers.ToList().FindIndex(computer => computer.Uuid == uuid);
            if (index < 0)
            {
                return false;
            }

            var computer = _memory.Computers[index];
            if (computer.SawRunningGame || reply.CurrentGame is not > 0)
            {
                return computer.SawRunningGame;
            }

            var computers = _memory.Computers.ToList();
            computers[index] = computer with { SawRunningGame = true };
            _memory = _memory with { Computers = computers };
            _unsaved = !MoonlightCatalogFile.Save(_memoryPath, _memory, _log);
            return true;
        }
    }

    // The first good answer of any address within the limit of HTTP, with that address, or null. The answer of another computer at the same address is no
    // answer.
    private async Task<(ServerInfoReply Reply, StoredAddress Address)?> ReplyOfAsync(RememberedComputer computer, CancellationToken read)
    {
        using var term = new CancellationTokenSource(AskTimeout, _time);
        using var limit = CancellationTokenSource.CreateLinkedTokenSource(read, term.Token);
        var questions = computer.Addresses.Select(address => GetAsync(address, computer.Uuid, limit.Token)).ToList();
        while (questions.Count > 0)
        {
            var done = await Task.WhenAny(questions).ConfigureAwait(false);
            questions.Remove(done);
            if (await done.ConfigureAwait(false) is { } answer)
            {
                await limit.CancelAsync().ConfigureAwait(false);
                return answer;
            }
        }

        return null;
    }

    private async Task<(ServerInfoReply Reply, StoredAddress Address)?> GetAsync(StoredAddress address, string uuid, CancellationToken limit)
    {
        try
        {
            var url = new UriBuilder(Uri.UriSchemeHttp, address.Host, address.Port, "serverinfo").Uri;
            return await RequestAsync(_http, url, uuid, limit).ConfigureAwait(false) is { } reply ? (reply, address) : null;
        }
        catch (Exception ex) when (ex is HttpRequestException or OperationCanceledException or IOException or UriFormatException or ObjectDisposedException)
        {
            return null;
        }
    }

    /// <summary>
    /// The one request of this adapter, <c>GET serverinfo</c>, over HTTP and over HTTPS. Returns <c>null</c> for a status other than 200, a longer or bad
    /// body and the answer of another computer. Throws when the connection fails.
    /// </summary>
    internal static async Task<ServerInfoReply?> RequestAsync(HttpClient http, Uri url, string uuid, CancellationToken limit)
    {
        using var response = await http.GetAsync(url, HttpCompletionOption.ResponseHeadersRead, limit).ConfigureAwait(false);
        if (response.StatusCode != HttpStatusCode.OK)
        {
            return null;
        }

        var stream = await response.Content.ReadAsStreamAsync(limit).ConfigureAwait(false);
        var body = new byte[ServerInfoReply.MaxBytes + 1];
        var length = await stream.ReadAtLeastAsync(body, body.Length, throwOnEndOfStream: false, limit).ConfigureAwait(false);
        var reply = ServerInfoReply.Parse(body[..length]);
        return reply is not null && string.Equals(reply.UniqueId, uuid, StringComparison.OrdinalIgnoreCase) ? reply : null;
    }
}
