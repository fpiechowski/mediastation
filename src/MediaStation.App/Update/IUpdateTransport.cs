using System;
using System.Threading;
using System.Threading.Tasks;

namespace MediaStation.App.Update;

/// <summary>The answer of a text request: the HTTP status, and the body only for a 2xx status.</summary>
public sealed record UpdateResponse(int Status, string? Text);

/// <summary>
/// The transport failed in a way the Updater logs by <see cref="Reason"/>: <c>network</c> (no connection, a broken stream) or <c>tooLarge</c> (a body over the limit).
/// A time limit or a cancel is an <see cref="OperationCanceledException"/>, not this.
/// </summary>
public sealed class UpdateTransportException(string reason, Exception? inner = null) : Exception(reason, inner)
{
    public string Reason { get; } = reason;
}

/// <summary>
/// The HTTP port of the Updater (AD-17, ticket 11.13): tests run the Updater on a fake, the app on <see cref="HttpUpdateTransport"/>. It sends no
/// <c>Authorization</c> header and follows a few redirects (GitHub serves assets from another host).
/// </summary>
public interface IUpdateTransport
{
    /// <summary>GET of a small text; a body over <paramref name="maxBytes"/> is a <see cref="UpdateTransportException"/> with <c>tooLarge</c>.</summary>
    Task<UpdateResponse> GetTextAsync(Uri uri, int maxBytes, CancellationToken cancellationToken);

    /// <summary>GET into the file <paramref name="path"/> (created or overwritten, only for a 2xx status); returns the HTTP status. A body over <paramref name="maxBytes"/> is a <see cref="UpdateTransportException"/> with <c>tooLarge</c>; the caller deletes the file.</summary>
    Task<int> DownloadToFileAsync(Uri uri, string path, long maxBytes, CancellationToken cancellationToken);
}
