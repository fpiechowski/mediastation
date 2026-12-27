using System.Net;
using System.Net.Sockets;
using System.IO;
using System.Threading;
using System.Threading.Tasks;
using MediaStation.App.Update;
using MediaStation.Core.Tests;

namespace MediaStation.App.Tests;

/// <summary>The real transport of the Updater (AD-17, ticket 11.13) against a local <see cref="HttpListener"/>: the headers it sends, the limits it keeps, the redirects it follows.</summary>
public sealed class HttpUpdateTransportTests : IDisposable
{
    private readonly HttpListener _listener = new();
    private readonly string _origin;
    private readonly string _dir = Path.Combine(Path.GetTempPath(), "ms-transport-" + Guid.NewGuid().ToString("N"));
    private readonly List<(string Method, string Path, string? UserAgent, string? Accept, string? Api, string? Authorization)> _seen = [];
    private readonly Task _loop;
    private readonly HttpUpdateTransport _transport = new("0.0.0");

    public HttpUpdateTransportTests()
    {
        Directory.CreateDirectory(_dir);
        var probe = new TcpListener(IPAddress.Loopback, 0);
        probe.Start();
        var port = ((IPEndPoint)probe.LocalEndpoint).Port;
        probe.Stop();
        _origin = $"http://localhost:{port}";
        _listener.Prefixes.Add(_origin + "/");
        _listener.Start();
        _loop = Task.Run(Serve);
    }

    public void Dispose()
    {
        _transport.Dispose();
        _listener.Close();
        try
        {
            _loop.Wait(TestWait.HangGuard);
        }
        catch (AggregateException)
        {
            // The listener closed under the loop.
        }

        if (Directory.Exists(_dir))
        {
            Directory.Delete(_dir, recursive: true);
        }
    }

    private async Task Serve()
    {
        while (_listener.IsListening)
        {
            HttpListenerContext context;
            try
            {
                context = await _listener.GetContextAsync();
            }
            catch (Exception ex) when (ex is HttpListenerException or ObjectDisposedException or InvalidOperationException)
            {
                return;
            }

            lock (_seen)
            {
                var request = context.Request;
                _seen.Add((request.HttpMethod, request.Url!.AbsolutePath, request.Headers["User-Agent"], request.Headers["Accept"], request.Headers["X-GitHub-Api-Version"], request.Headers["Authorization"]));
            }

            try
            {
                await Handle(context);
            }
            finally
            {
                try
                {
                    context.Response.Close();
                }
                catch (Exception ex) when (ex is ObjectDisposedException or HttpListenerException)
                {
                    // The handler aborted the connection on purpose.
                }
            }
        }
    }

    private static async Task Handle(HttpListenerContext context)
    {
        var path = context.Request.Url!.AbsolutePath;
        switch (path)
        {
            case "/json":
                context.Response.ContentType = "application/json";
                await context.Response.OutputStream.WriteAsync("""{"tag_name":"v0.0.1"}"""u8.ToArray());
                break;
            case "/missing":
                context.Response.StatusCode = 404;
                break;
            case "/error":
                context.Response.StatusCode = 503;
                break;
            case "/big":
                await context.Response.OutputStream.WriteAsync(new byte[5000]);
                break;
            case "/bigchunked":
                context.Response.SendChunked = true;
                for (var i = 0; i < 6; i++)
                {
                    await context.Response.OutputStream.WriteAsync(new byte[1000]);
                }

                break;
            case "/broken":
                // Promises 10000 bytes, sends 100 and drops the connection.
                context.Response.ContentLength64 = 10000;
                await context.Response.OutputStream.WriteAsync(new byte[100]);
                await context.Response.OutputStream.FlushAsync();
                context.Response.Abort();
                break;
            case "/redirect":
                context.Response.StatusCode = 302;
                context.Response.RedirectLocation = "/json";
                break;
            case "/loop":
                context.Response.StatusCode = 302;
                context.Response.RedirectLocation = "/loop";
                break;
            default:
                await context.Response.OutputStream.WriteAsync(new byte[] { 1, 2, 3, 4 });
                break;
        }
    }

    private (string Method, string Path, string? UserAgent, string? Accept, string? Api, string? Authorization) Last()
    {
        lock (_seen)
        {
            return _seen[^1];
        }
    }

    [Fact]
    public async Task A_text_request_sends_the_headers_and_never_authorization()
    {
        var response = await _transport.GetTextAsync(new Uri(_origin + "/json"), 1024, TestContext.Current.CancellationToken);

        Assert.Equal(200, response.Status);
        Assert.Equal("""{"tag_name":"v0.0.1"}""", response.Text);
        var seen = Last();
        Assert.Equal("GET", seen.Method);
        Assert.Equal("MediaStation/0.0.0", seen.UserAgent);
        Assert.Equal("application/vnd.github+json", seen.Accept);
        Assert.Equal("2022-11-28", seen.Api);
        Assert.Null(seen.Authorization);
    }

    [Theory]
    [InlineData("/missing", 404)]
    [InlineData("/error", 503)]
    public async Task A_non_success_status_is_returned_with_no_text(string path, int status)
    {
        var response = await _transport.GetTextAsync(new Uri(_origin + path), 1024, TestContext.Current.CancellationToken);

        Assert.Equal(status, response.Status);
        Assert.Null(response.Text);
    }

    [Theory]
    [InlineData("/big")]
    [InlineData("/bigchunked")]
    public async Task A_text_over_the_limit_is_too_large(string path)
    {
        var thrown = await Assert.ThrowsAsync<UpdateTransportException>(() => _transport.GetTextAsync(new Uri(_origin + path), 4096, TestContext.Current.CancellationToken));

        Assert.Equal("tooLarge", thrown.Reason);
    }

    [Fact]
    public async Task A_redirect_is_followed_and_a_redirect_loop_ends_with_the_last_redirect_status()
    {
        var followed = await _transport.GetTextAsync(new Uri(_origin + "/redirect"), 1024, TestContext.Current.CancellationToken);
        Assert.Equal(200, followed.Status);

        // After 5 redirects the handler hands back the last 302, which is a non-success status for the Updater.
        var looped = await _transport.GetTextAsync(new Uri(_origin + "/loop"), 1024, TestContext.Current.CancellationToken);
        Assert.Equal(302, looped.Status);
        Assert.Null(looped.Text);
    }

    [Fact]
    public async Task A_closed_port_is_a_network_error()
    {
        var probe = new TcpListener(IPAddress.Loopback, 0);
        probe.Start();
        var port = ((IPEndPoint)probe.LocalEndpoint).Port;
        probe.Stop();

        var thrown = await Assert.ThrowsAsync<UpdateTransportException>(() => _transport.GetTextAsync(new Uri($"http://127.0.0.1:{port}/x"), 1024, TestContext.Current.CancellationToken));

        Assert.Equal("network", thrown.Reason);
    }

    [Fact]
    public async Task A_download_to_a_closed_port_is_a_network_error()
    {
        var probe = new TcpListener(IPAddress.Loopback, 0);
        probe.Start();
        var port = ((IPEndPoint)probe.LocalEndpoint).Port;
        probe.Stop();

        var thrown = await Assert.ThrowsAsync<UpdateTransportException>(() => _transport.DownloadToFileAsync(new Uri($"http://127.0.0.1:{port}/x"), Path.Combine(_dir, "closed.bin"), 1024, TestContext.Current.CancellationToken));

        Assert.Equal("network", thrown.Reason);
    }

    [Fact]
    public async Task A_connection_that_breaks_in_the_middle_of_a_body_is_a_network_error_for_text_and_for_a_download()
    {
        var text = await Assert.ThrowsAsync<UpdateTransportException>(() => _transport.GetTextAsync(new Uri(_origin + "/broken"), 100_000, TestContext.Current.CancellationToken));
        Assert.Equal("network", text.Reason);

        var download = await Assert.ThrowsAsync<UpdateTransportException>(() => _transport.DownloadToFileAsync(new Uri(_origin + "/broken"), Path.Combine(_dir, "broken.bin"), 100_000, TestContext.Current.CancellationToken));
        Assert.Equal("network", download.Reason);
    }

    [Fact]
    public async Task A_cancelled_token_is_a_cancellation_not_a_transport_error()
    {
        using var cancelled = new CancellationTokenSource();
        await cancelled.CancelAsync();

        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => _transport.GetTextAsync(new Uri(_origin + "/json"), 1024, cancelled.Token));
    }

    [Fact]
    public async Task A_download_writes_the_file_and_sends_the_headers_without_authorization()
    {
        var path = Path.Combine(_dir, "file.bin");

        var status = await _transport.DownloadToFileAsync(new Uri(_origin + "/file"), path, 1024, TestContext.Current.CancellationToken);

        Assert.Equal(200, status);
        Assert.Equal([1, 2, 3, 4], await File.ReadAllBytesAsync(path, TestContext.Current.CancellationToken));
        var seen = Last();
        Assert.Equal("MediaStation/0.0.0", seen.UserAgent);
        Assert.Equal("application/octet-stream", seen.Accept);
        Assert.Null(seen.Authorization);
    }

    [Fact]
    public async Task A_download_with_an_error_status_writes_no_file()
    {
        var path = Path.Combine(_dir, "none.bin");

        var status = await _transport.DownloadToFileAsync(new Uri(_origin + "/missing"), path, 1024, TestContext.Current.CancellationToken);

        Assert.Equal(404, status);
        Assert.False(File.Exists(path));
    }

    [Theory]
    [InlineData("/big")]
    [InlineData("/bigchunked")]
    public async Task A_download_over_the_limit_is_too_large(string route)
    {
        var path = Path.Combine(_dir, "big.bin");

        var thrown = await Assert.ThrowsAsync<UpdateTransportException>(() => _transport.DownloadToFileAsync(new Uri(_origin + route), path, 4096, TestContext.Current.CancellationToken));

        Assert.Equal("tooLarge", thrown.Reason);
    }
}
