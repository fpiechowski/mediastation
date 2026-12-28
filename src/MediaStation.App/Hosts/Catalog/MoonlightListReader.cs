using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using MediaStation.App.Hosts.Moonlight;
using MediaStation.Core.Logging;
using MediaStation.Core.Moonlight;

namespace MediaStation.App.Hosts.Catalog;

/// <summary>
/// The reader of the games of one computer (AD-29): it runs <c>Moonlight.exe list &lt;uuid&gt; --csv</c> with the program of the hosts, reads the output and
/// gives each game a function that reads its cover from a local file. It writes nothing. A failed read throws; a line that is no game gives
/// <c>warn moonlightListRowsSkipped</c>. No log entry and no message carries a title, a path, a line of the output or the text of the error stream.
/// </summary>
internal sealed class MoonlightListReader : IMoonlightGamesReader
{
    private readonly Func<string?> _program;
    private readonly ILog _log;
    private readonly Func<MoonlightCli.MoonlightLaunch, CancellationToken, Task<MoonlightListProcess.Output>> _run;
    private readonly Func<string, bool> _exists;
    private readonly Encoding _encoding;

    /// <param name="program">The effective program of the Moonlight hosts, or <c>null</c> for the default installation.</param>
    /// <param name="log">The log of the skipped lines.</param>
    /// <param name="run">The run of the process; without it <see cref="MoonlightListProcess.RunAsync"/>.</param>
    /// <param name="exists">Whether the program is there; without it <see cref="File.Exists"/>.</param>
    /// <param name="encoding">The code page of the output; without it the ANSI page of the system.</param>
    public MoonlightListReader(
        Func<string?> program,
        ILog log,
        Func<MoonlightCli.MoonlightLaunch, CancellationToken, Task<MoonlightListProcess.Output>>? run = null,
        Func<string, bool>? exists = null,
        Encoding? encoding = null)
    {
        ArgumentNullException.ThrowIfNull(program);
        ArgumentNullException.ThrowIfNull(log);

        _program = program;
        _log = log;
        _run = run ?? MoonlightListProcess.RunAsync;
        _exists = exists ?? File.Exists;
        _encoding = encoding ?? MoonlightListCsv.AnsiEncoding();
    }

    public async Task<IReadOnlyList<ListedGame>> ReadAsync(string uuid, CancellationToken cancel)
    {
        var programFiles = Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles);
        if (MoonlightCli.ResolveExecutable(_program(), programFiles, _exists) is not { } exe)
        {
            throw new MoonlightListException("clientNotFound");
        }

        var environment = ((IDictionary)Environment.GetEnvironmentVariables()).Keys.Cast<string>();
        var output = await _run(MoonlightCli.BuildListLaunch(exe, uuid, environment), cancel).ConfigureAwait(false);
        if (output.ExitCode != 0)
        {
            throw new MoonlightListException("exitCode", output.ExitCode);
        }

        var listing = MoonlightListCsv.Parse(output.Bytes, _encoding);
        if (listing.Error is { } error)
        {
            throw new MoonlightListException(error);
        }

        if (listing.Skipped > 0)
        {
            _log.Warn(MoonlightCatalogFile.Src, "moonlightListRowsSkipped", new Dictionary<string, object?>
            {
                ["appId"] = MoonlightComputer.HostIdOf(uuid),
                ["count"] = listing.Skipped,
            });
        }

        return [.. listing.Rows.Select(row => new ListedGame(row.Id, row.Title, row.Hidden, CoverOf(row.BoxartUrl)))];
    }

    // Only a local file: an address of the network, a share or a resource of the client gives no cover (AD-29).
    private static Func<CancellationToken, Task<byte[]?>>? CoverOf(string url)
    {
        if (!url.StartsWith("file:", StringComparison.OrdinalIgnoreCase)
            || !Uri.TryCreate(url, UriKind.Absolute, out var uri)
            || !uri.IsFile
            || uri.IsUnc
            || uri.Host.Length > 0)
        {
            return null;
        }

        var path = uri.LocalPath;
        return path.StartsWith(@"\\", StringComparison.Ordinal) ? null : cancel => ReadCoverAsync(path, cancel);
    }

    // The client can still write the file, or delete it; a file over the limit is not read.
    private static async Task<byte[]?> ReadCoverAsync(string path, CancellationToken cancel)
    {
        await using var file = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete, 4096, FileOptions.Asynchronous);
        if (file.Length > MoonlightCovers.MaxBytes)
        {
            return null;
        }

        var bytes = new byte[file.Length];
        await file.ReadExactlyAsync(bytes, cancel).ConfigureAwait(false);
        return bytes;
    }
}
