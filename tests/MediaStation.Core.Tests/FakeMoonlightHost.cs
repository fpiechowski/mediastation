using System.Collections.Concurrent;
using System.IO;
using System.Net;
using System.Net.Sockets;
using System.Text;

namespace MediaStation.Core.Tests;

/// <summary>
/// A computer of Moonlight on the loopback: it answers each HTTP request with <see cref="Status"/>, <see cref="Location"/> and <see cref="Body"/>, or, when
/// <see cref="Silent"/>, accepts the connection and says nothing. It counts the connections.
/// </summary>
internal sealed class FakeMoonlightHost : IDisposable
{
    private readonly TcpListener _listener;
    private readonly ConcurrentBag<TcpClient> _clients = [];
    private int _connections;
    private volatile bool _disposed;

    /// <param name="address">The loopback address, IPv4 without it.</param>
    public FakeMoonlightHost(IPAddress? address = null)
    {
        _listener = new(address ?? IPAddress.Loopback, 0);
        _listener.Start();
        _ = Task.Run(AcceptAsync);
    }

    public int Port => ((IPEndPoint)_listener.LocalEndpoint).Port;

    public int Connections => Volatile.Read(ref _connections);

    public ConcurrentQueue<string> RequestLines { get; } = new();

    public int Status { get; set; } = 200;

    public string? Location { get; set; }

    public byte[] Body { get; set; } = [];

    public bool Silent { get; set; }

    /// <summary>While this is set and not complete, a request gets no answer; its completion releases the answer.</summary>
    public TaskCompletionSource? Hold { get; set; }

    /// <summary>The reply of a fixture set, for the computer with <paramref name="uuid"/>.</summary>
    public static byte[] Fixture(string set, string reply, string uuid = "00000000-0000-4000-8000-000000000001") =>
        Encoding.UTF8.GetBytes(File
            .ReadAllText(Path.Combine(RepoRoot(), "tests", "fixtures", "moonlight", set, $"serverinfo-{reply}.xml"))
            .Replace("00000000-0000-4000-8000-000000000001", uuid, StringComparison.Ordinal));

    // Its own search, so that the App tests can link this file alone.
    private static string RepoRoot()
    {
        for (var dir = new DirectoryInfo(AppContext.BaseDirectory); dir is not null; dir = dir.Parent)
        {
            if (File.Exists(Path.Combine(dir.FullName, "MediaStation.slnx")))
            {
                return dir.FullName;
            }
        }

        throw new InvalidOperationException("MediaStation.slnx not found.");
    }

    public void Dispose()
    {
        _disposed = true;
        Hold?.TrySetResult(); // A test that fails before its release leaves no waiting answer.
        _listener.Stop();
        foreach (var client in _clients)
        {
            client.Dispose();
        }
    }

    private async Task AcceptAsync()
    {
        while (!_disposed)
        {
            TcpClient client;
            try
            {
                client = await _listener.AcceptTcpClientAsync();
            }
            catch (Exception ex) when (ex is SocketException or ObjectDisposedException)
            {
                return;
            }

            _clients.Add(client);
            Interlocked.Increment(ref _connections);
            _ = Task.Run(() => AnswerAsync(client));
        }
    }

    private async Task AnswerAsync(TcpClient client)
    {
        try
        {
            var stream = client.GetStream();
            var reader = new StreamReader(stream, Encoding.ASCII, leaveOpen: true);
            var first = await reader.ReadLineAsync();
            while (await reader.ReadLineAsync() is { Length: > 0 })
            {
            }

            if (first is not null)
            {
                RequestLines.Enqueue(first);
            }

            if (Silent)
            {
                return;
            }

            if (Hold is { } hold)
            {
                await hold.Task;
            }

            var location = Location is null ? "" : $"Location: {Location}\r\n";
            var head = $"HTTP/1.1 {Status} Reply\r\nContent-Type: text/xml\r\nContent-Length: {Body.Length}\r\n{location}Connection: close\r\n\r\n";
            await stream.WriteAsync(Encoding.ASCII.GetBytes(head));
            await stream.WriteAsync(Body);
            await stream.FlushAsync();
            client.Client.Shutdown(SocketShutdown.Send);
        }
        catch (Exception ex) when (ex is IOException or SocketException or ObjectDisposedException)
        {
        }
    }
}
