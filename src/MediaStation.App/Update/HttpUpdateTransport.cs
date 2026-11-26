using System;
using System.IO;
using System.Net.Http;
using System.Net.Http.Headers;
using System.Text;
using System.Threading;
using System.Threading.Tasks;

namespace MediaStation.App.Update;

/// <summary>
/// The real transport (AD-17, ticket 11.13): one <see cref="HttpClient"/> with the system proxy (loopback bypasses it) and up to 5 redirects. The time limits belong to the Updater (it
/// passes a token), so the client has none of its own. Requests carry <c>User-Agent</c>, <c>Accept</c> and <c>X-GitHub-Api-Version</c>, and never <c>Authorization</c>.
/// </summary>
public sealed class HttpUpdateTransport : IUpdateTransport, IDisposable
{
    private readonly HttpClient _http;
    private readonly string _userAgent;

    public HttpUpdateTransport(string version)
    {
        ArgumentException.ThrowIfNullOrEmpty(version);

        _userAgent = "MediaStation/" + version;
        _http = new HttpClient(new SocketsHttpHandler { AllowAutoRedirect = true, MaxAutomaticRedirections = 5 })
        {
            Timeout = Timeout.InfiniteTimeSpan,
        };
    }

    public async Task<UpdateResponse> GetTextAsync(Uri uri, int maxBytes, CancellationToken cancellationToken)
    {
        try
        {
            using var request = NewRequest(uri, "application/vnd.github+json");
            using var response = await _http.SendAsync(request, HttpCompletionOption.ResponseHeadersRead, cancellationToken).ConfigureAwait(false);
            var status = (int)response.StatusCode;
            if (!response.IsSuccessStatusCode)
            {
                return new UpdateResponse(status, null);
            }

            if (response.Content.Headers.ContentLength > maxBytes)
            {
                throw new UpdateTransportException("tooLarge");
            }

            await using var body = await response.Content.ReadAsStreamAsync(cancellationToken).ConfigureAwait(false);
            using var buffer = new MemoryStream();
            await CopyLimitedAsync(body, buffer, maxBytes, cancellationToken).ConfigureAwait(false);
            return new UpdateResponse(status, new UTF8Encoding(false).GetString(buffer.GetBuffer(), 0, (int)buffer.Length));
        }
        catch (Exception ex) when (ex is HttpRequestException or IOException)
        {
            throw new UpdateTransportException("network", ex);
        }
    }

    public async Task<int> DownloadToFileAsync(Uri uri, string path, long maxBytes, CancellationToken cancellationToken)
    {
        try
        {
            using var request = NewRequest(uri, "application/octet-stream");
            using var response = await _http.SendAsync(request, HttpCompletionOption.ResponseHeadersRead, cancellationToken).ConfigureAwait(false);
            var status = (int)response.StatusCode;
            if (!response.IsSuccessStatusCode)
            {
                return status;
            }

            if (response.Content.Headers.ContentLength > maxBytes)
            {
                throw new UpdateTransportException("tooLarge");
            }

            await using var body = await response.Content.ReadAsStreamAsync(cancellationToken).ConfigureAwait(false);
            await using var file = new FileStream(path, FileMode.Create, FileAccess.Write, FileShare.None, 81920, useAsync: true);
            await CopyLimitedAsync(body, file, maxBytes, cancellationToken).ConfigureAwait(false);
            return status;
        }
        catch (HttpRequestException ex)
        {
            throw new UpdateTransportException("network", ex);
        }
    }

    public void Dispose() => _http.Dispose();

    private HttpRequestMessage NewRequest(Uri uri, string accept)
    {
        var request = new HttpRequestMessage(HttpMethod.Get, uri);
        request.Headers.TryAddWithoutValidation("User-Agent", _userAgent);
        request.Headers.Accept.Add(MediaTypeWithQualityHeaderValue.Parse(accept));
        request.Headers.TryAddWithoutValidation("X-GitHub-Api-Version", "2022-11-28");
        return request;
    }

    private static async Task CopyLimitedAsync(Stream source, Stream destination, long maxBytes, CancellationToken cancellationToken)
    {
        var buffer = new byte[81920];
        long total = 0;
        while (true)
        {
            int read;
            try
            {
                read = await source.ReadAsync(buffer, cancellationToken).ConfigureAwait(false);
            }
            catch (IOException ex)
            {
                // A broken connection in the middle of the body. A failed write to the destination stays an IOException: that is the disk.
                throw new UpdateTransportException("network", ex);
            }

            if (read <= 0)
            {
                break;
            }

            total += read;
            if (total > maxBytes)
            {
                throw new UpdateTransportException("tooLarge");
            }

            await destination.WriteAsync(buffer.AsMemory(0, read), cancellationToken).ConfigureAwait(false);
        }
    }
}
