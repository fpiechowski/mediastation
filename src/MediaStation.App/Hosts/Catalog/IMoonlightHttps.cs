using System;
using System.Threading;
using System.Threading.Tasks;

namespace MediaStation.App.Hosts.Catalog;

/// <summary>Why a question over HTTPS gave no running game (AD-29). The log takes only this code.</summary>
internal enum MoonlightHttpsFailure
{
    /// <summary>The store gave no certificate or no key of the client.</summary>
    NoKey,

    /// <summary>The key is not RSA, a PEM text is bad or the key does not fit the certificate.</summary>
    KeyRejected,

    /// <summary>Windows cannot store the key.</summary>
    KeyStore,

    /// <summary>The certificate of the server is not the one of the store, or the store has none that can be read.</summary>
    ServerCertificate,

    /// <summary>No connection, a broken one or an error that no other code names.</summary>
    Connect,

    /// <summary>The time limit of the computer passed.</summary>
    Timeout,

    /// <summary>The server answered, but not with a <c>serverinfo</c> of this computer that has a current game.</summary>
    Response,
}

/// <summary>One question: where the computer answers, who it is and the keys of the store. It stays inside the adapter.</summary>
internal sealed record MoonlightHttpsQuestion(string Host, int Port, string Uuid, string? ServerCertificatePem, StoredClient Client)
{
    // No address, no certificate and no key is in a log or in a ToString().
    public override string ToString() => $"MoonlightHttpsQuestion {{ Port = {Port} }}";
}

/// <summary>
/// The answer of one question: the number of the running game (0 for none), or why there is none. <see cref="HidesOtherGames"/> is what the same answer says
/// about the server (<c>ServerInfoReply.HidesOtherGames</c>).
/// </summary>
internal sealed record MoonlightHttpsAnswer(int? CurrentGame, MoonlightHttpsFailure? Failure, bool HidesOtherGames = false)
{
    public static MoonlightHttpsAnswer Of(int currentGame, bool hidesOtherGames = false) => new(currentGame, null, hidesOtherGames);

    public static MoonlightHttpsAnswer Failed(MoonlightHttpsFailure failure) => new(null, failure);
}

/// <summary>
/// One question over HTTPS with the client key of Moonlight (AD-29). <see cref="IDisposable.Dispose"/> ends all use of the key. The interface exists so that
/// the catalog compiles without the key containers of Windows.
/// </summary>
internal interface IMoonlightHttps : IDisposable
{
    Task<MoonlightHttpsAnswer> AskAsync(MoonlightHttpsQuestion question, CancellationToken limit);
}
