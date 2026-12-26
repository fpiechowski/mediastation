using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.Http;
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
/// gets 2 seconds; all its addresses are asked at once, and the first good answer wins. No log entry and no message carries an address.
/// </summary>
internal sealed class MoonlightCatalog : IMoonlightCatalog, IDisposable
{
    /// <summary>The time of one question to one computer, with all its addresses (E03-REQ-02).</summary>
    public static readonly TimeSpan AskTimeout = TimeSpan.FromSeconds(2);

    private readonly IMoonlightStoreReader? _reader;
    private readonly string _memoryPath;
    private readonly Action<IOrchestratorMessage> _post;
    private readonly ILog _log;
    private readonly HttpClient _http;
    private readonly CancellationTokenSource _closing = new();
    private readonly Lock _gate = new();
    private CatalogMemory _memory;

    // Whether the last write of the memory failed, so the next read of the store writes it again.
    private bool _unsaved;

    /// <param name="reader">The reader of the store, or <c>null</c> in a build without one.</param>
    /// <param name="memoryPath">The file of <see cref="MoonlightCatalogFile"/>.</param>
    /// <param name="memory">What <see cref="MoonlightCatalogFile.Load"/> gave before the first snapshot.</param>
    public MoonlightCatalog(IMoonlightStoreReader? reader, string memoryPath, CatalogMemory memory, Action<IOrchestratorMessage> post, ILog log)
    {
        ArgumentNullException.ThrowIfNull(memoryPath);
        ArgumentNullException.ThrowIfNull(memory);
        ArgumentNullException.ThrowIfNull(post);
        ArgumentNullException.ThrowIfNull(log);

        _reader = reader;
        _memoryPath = memoryPath;
        _memory = memory;
        _post = post;
        _log = log;

        // A computer is on the home network: no proxy, no redirect and no cookie. Each question has its own limit.
        _http = new HttpClient(new SocketsHttpHandler { UseProxy = false, AllowAutoRedirect = false, UseCookies = false }, disposeHandler: true)
        {
            Timeout = Timeout.InfiniteTimeSpan,
        };
    }

    public void ReadStore(ReadMoonlightStore command)
    {
        ArgumentNullException.ThrowIfNull(command);
        _ = Task.Run(() => Read(command.CmdId));
    }

    public void Ask(AskMoonlightComputers command)
    {
        ArgumentNullException.ThrowIfNull(command);
        foreach (var hostId in command.HostIds)
        {
            _ = Task.Run(() => AskOneAsync(command.CmdId, hostId));
        }
    }

    /// <summary>Stops the running questions; their answers come to a loop that no longer reads them.</summary>
    public void Dispose()
    {
        if (_closing.IsCancellationRequested)
        {
            return;
        }

        _closing.Cancel();
        _http.Dispose();
    }

    private void Read(long cmdId)
    {
        var answer = new MoonlightStoreRead(cmdId, MoonlightStoreStatus.Unreadable, MoonlightStoreError.ReadFailed, []);
        try
        {
            var read = _reader?.Read();
            if (read is null)
            {
                answer = new MoonlightStoreRead(cmdId, MoonlightStoreStatus.NoReader, null, []);
            }
            else if (read.Status == MoonlightStoreStatus.Ok && read.Computers.Count > 0 && !read.Computers.Any(IsUsable))
            {
                // Entries, but none with a uuid: the format is not the known one. An empty list would drop every remembered computer.
                answer = new MoonlightStoreRead(cmdId, MoonlightStoreStatus.Unreadable, MoonlightStoreError.UnknownFormat, []);
            }
            else if (read.Status == MoonlightStoreStatus.Ok)
            {
                answer = new MoonlightStoreRead(cmdId, MoonlightStoreStatus.Ok, null, Remember(read.Computers));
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
            _post(answer);
        }
    }

    private static bool IsUsable(StoredComputer computer) => computer.Uuid.Length > 0;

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
                    next.Add(Remembered(found, known.Leading, known.SawRunningGame));
                }
            }

            foreach (var computer in stored)
            {
                if (byId.Remove(computer.Uuid, out var added))
                {
                    next.Add(Remembered(added, leading: !_memory.EverListed, sawRunningGame: false));
                }
            }

            var memory = _memory with { EverListed = _memory.EverListed || next.Count > 0, Computers = next };
            if (_unsaved || !Same(_memory, memory))
            {
                _memory = memory;
                _unsaved = !MoonlightCatalogFile.Save(_memoryPath, memory, _log);
            }

            return [.. next.Select(static computer => computer.ToComputer())];
        }
    }

    private static RememberedComputer Remembered(StoredComputer computer, bool leading, bool sawRunningGame) =>
        new(
            computer.Uuid,
            computer.Name,
            computer.Paired,
            leading,
            sawRunningGame,
            [.. computer.Addresses.Where(static address => address is { Host.Length: > 0, Port: > 0 and <= 65535 })],
            computer.Games);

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

    // Exactly one answer for each asked computer, also after an error.
    private async Task AskOneAsync(long cmdId, string hostId)
    {
        var answer = new MoonlightComputerRead(cmdId, hostId, false, RunningGame.Unknown);
        try
        {
            if (Find(hostId) is { } computer && await ReplyOfAsync(computer).ConfigureAwait(false) is { } reply)
            {
                answer = answer with { Answered = true, Game = RunningGame.FromServerInfo(reply.CurrentGame, SawRunningGame(computer.Uuid, reply)) };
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

    // The first good answer of any address within the limit, or null. The answer of another computer at the same address is no answer.
    private async Task<ServerInfoReply?> ReplyOfAsync(RememberedComputer computer)
    {
        using var limit = CancellationTokenSource.CreateLinkedTokenSource(_closing.Token);
        limit.CancelAfter(AskTimeout);
        var questions = computer.Addresses.Select(address => GetAsync(address, computer.Uuid, limit.Token)).ToList();
        while (questions.Count > 0)
        {
            var done = await Task.WhenAny(questions).ConfigureAwait(false);
            questions.Remove(done);
            if (await done.ConfigureAwait(false) is { } reply)
            {
                await limit.CancelAsync().ConfigureAwait(false);
                return reply;
            }
        }

        return null;
    }

    private async Task<ServerInfoReply?> GetAsync(StoredAddress address, string uuid, CancellationToken limit)
    {
        try
        {
            var url = new UriBuilder(Uri.UriSchemeHttp, address.Host, address.Port, "serverinfo").Uri;
            using var response = await _http.GetAsync(url, HttpCompletionOption.ResponseHeadersRead, limit).ConfigureAwait(false);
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
        catch (Exception ex) when (ex is HttpRequestException or OperationCanceledException or IOException or UriFormatException or ObjectDisposedException)
        {
            return null;
        }
    }
}
