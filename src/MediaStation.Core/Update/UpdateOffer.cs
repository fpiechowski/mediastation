using System;
using System.Collections.Generic;
using System.Linq;
using MediaStation.Core.Supervise;

namespace MediaStation.Core.Update;

/// <summary>What the Updater offers: the version (a version folder name), the zip and its <c>.sha256</c> with their addresses.</summary>
public sealed record UpdateOffer(string Version, string ZipName, string ZipUrl, string ShaUrl)
{
    public const string Draft = "draft";
    public const string Prerelease = "prerelease";
    public const string BadTag = "badTag";
    public const string NotNewer = "notNewer";
    public const string Rejected = "rejected";
    public const string RejectedUnreadable = "rejectedUnreadable";
    public const string NoAssets = "noAssets";
    public const string AssetUrlRejected = "assetUrlRejected";

    /// <summary>The name of the zip of a version, as <c>tools/package.ps1</c> writes it.</summary>
    public static string ZipNameOf(string version) => $"MediaStation-{version}-win-x64.zip";

    /// <summary>
    /// The offer for <paramref name="release"/>, or the reason there is none (AD-17, ticket 11.13). A release is offered when it is no draft and no prerelease, its tag is <c>v</c> and a version
    /// folder name, the version is higher than <paramref name="current"/>, it is not on the rejected list and both assets exist at an address <paramref name="endpoint"/> allows.
    /// <paramref name="rejected"/> is <c>null</c> when the list is unreadable: no offer then, because the Updater cannot tell a version that was already rolled back.
    /// </summary>
    public static RequestParse<UpdateOffer> Decide(string current, GitHubRelease release, IReadOnlyList<RejectedVersion>? rejected, UpdateEndpoint endpoint)
    {
        ArgumentNullException.ThrowIfNull(release);
        ArgumentNullException.ThrowIfNull(endpoint);

        if (release.Draft)
        {
            return No(Draft);
        }

        if (release.Prerelease)
        {
            return No(Prerelease);
        }

        if (!release.Tag.StartsWith('v') || !VersionFolder.IsValidName(release.Tag[1..]))
        {
            return No(BadTag);
        }

        var version = release.Tag[1..];
        if (VersionOrder.Compare(version, current) <= 0)
        {
            return No(NotNewer);
        }

        if (rejected is null)
        {
            return No(RejectedUnreadable);
        }

        if (rejected.Any(entry => string.Equals(entry.Version, version, StringComparison.Ordinal)))
        {
            return No(Rejected);
        }

        var zipName = ZipNameOf(version);
        var zip = release.Assets.FirstOrDefault(asset => string.Equals(asset.Name, zipName, StringComparison.Ordinal));
        var sha = release.Assets.FirstOrDefault(asset => string.Equals(asset.Name, zipName + ".sha256", StringComparison.Ordinal));
        if (zip is null || sha is null)
        {
            return No(NoAssets);
        }

        if (!endpoint.IsAllowedAsset(zip.Url) || !endpoint.IsAllowedAsset(sha.Url))
        {
            return No(AssetUrlRejected);
        }

        return new RequestParse<UpdateOffer>.Parsed(new UpdateOffer(version, zipName, zip.Url, sha.Url));
    }

    private static RequestParse<UpdateOffer> No(string reason) => new RequestParse<UpdateOffer>.Invalid(reason);
}
