using System;
using System.Text.RegularExpressions;
using MediaStation.Core.Config;
using MediaStation.Core.Supervise;

namespace MediaStation.Core.Update;

/// <summary>
/// Where the Updater asks and from which addresses it takes assets (AD-17, ticket 11.13). Without an override the API is <c>https://api.github.com</c> and an asset must sit under
/// <c>https://github.com/&lt;repo&gt;/releases/download/</c>. A check may point the API at a loopback origin with <c>MEDIASTATION_UPDATE_API</c>; assets must then
/// come from that same origin. Any other override value gives no endpoint, so a test never reaches GitHub by accident and a product never talks to a stranger.
/// </summary>
/// <param name="IsOverride">True when the API is a loopback override (the check's own server).</param>
public sealed record UpdateEndpoint(string Repo, string LatestUrl, string AssetPrefix, bool IsOverride = false)
{
    public const string OverrideVariable = "MEDIASTATION_UPDATE_API";

    /// <summary>
    /// The list of the last 30 releases (<c>releases?per_page=30</c>), on the same origin as <see cref="LatestUrl"/>; the source of the <see cref="UpdateChannel.Prerelease"/> channel
    /// (AD-17, backlog-31). An <c>init</c> property outside the positional parameters, so the record keeps its shape; <see cref="Resolve"/> sets it, and it is the seam of the tests.
    /// </summary>
    public string ReleasesUrl { get; init; } = string.Empty;

    public const string ApiOverrideInvalid = "apiOverrideInvalid";

    public const string RepoInvalid = "repoInvalid";

    // \z, not $. A port is required, so the override is always an origin of a local test server.
    private static readonly Regex LoopbackOrigin = new(@"^http://(?:localhost|127\.0\.0\.1|\[::1\]):[0-9]{1,5}/?\z", RegexOptions.CultureInvariant);

    /// <summary>The endpoint for <paramref name="repo"/> and the value of <see cref="OverrideVariable"/> (<c>null</c> or empty when unset), or the reason there is none.</summary>
    public static RequestParse<UpdateEndpoint> Resolve(string? repo, string? apiOverride)
    {
        if (!ConfigValidation.IsGitHubRepo(repo))
        {
            return new RequestParse<UpdateEndpoint>.Invalid(RepoInvalid);
        }

        if (string.IsNullOrEmpty(apiOverride))
        {
            return new RequestParse<UpdateEndpoint>.Parsed(new UpdateEndpoint(
                repo!,
                $"https://api.github.com/repos/{repo}/releases/latest",
                $"https://github.com/{repo}/releases/download/")
            {
                ReleasesUrl = $"https://api.github.com/repos/{repo}/releases?per_page=30",
            });
        }

        if (!LoopbackOrigin.IsMatch(apiOverride))
        {
            return new RequestParse<UpdateEndpoint>.Invalid(ApiOverrideInvalid);
        }

        // The origin as Uri writes it (`:80` and leading zeros of a port are gone), because assets are compared with the normalised form of their address.
        if (!Uri.TryCreate(apiOverride, UriKind.Absolute, out var uri))
        {
            return new RequestParse<UpdateEndpoint>.Invalid(ApiOverrideInvalid);
        }

        var origin = uri.GetLeftPart(UriPartial.Authority);
        return new RequestParse<UpdateEndpoint>.Parsed(new UpdateEndpoint(repo!, $"{origin}/repos/{repo}/releases/latest", origin + "/", IsOverride: true)
        {
            ReleasesUrl = $"{origin}/repos/{repo}/releases?per_page=30",
        });
    }

    /// <summary>
    /// Whether <paramref name="url"/> may be downloaded: an absolute address that, after the normalisation of <see cref="Uri"/> (so <c>..</c> segments are gone), sits under
    /// <see cref="AssetPrefix"/>, with no user info. The comparison ignores case, because GitHub writes the repo in its own case.
    /// </summary>
    public bool IsAllowedAsset(string? url)
    {
        if (string.IsNullOrEmpty(url) || !Uri.TryCreate(url, UriKind.Absolute, out var uri) || uri.UserInfo.Length > 0)
        {
            return false;
        }

        return uri.AbsoluteUri.StartsWith(AssetPrefix, StringComparison.OrdinalIgnoreCase);
    }
}
