using System;
using System.Collections.Generic;
using System.Text.Json;
using MediaStation.Core.Supervise;

namespace MediaStation.Core.Update;

/// <summary>An asset of a release: its file name and the address it is downloaded from.</summary>
public sealed record ReleaseAsset(string Name, string Url);

/// <summary>
/// The part of the answer of <c>GET /repos/&lt;repo&gt;/releases/latest</c> that the Updater uses (AD-17, ticket 11.13): the tag, the <c>draft</c> and
/// <c>prerelease</c> flags and the assets. Pure: text in, record out.
/// </summary>
public sealed record GitHubRelease(string Tag, bool Draft, bool Prerelease, IReadOnlyList<ReleaseAsset> Assets)
{
    public const string InvalidRelease = "invalidRelease";

    /// <summary>The release in the text, or <c>invalidRelease</c> when the text is not JSON, not an object, or has no string <c>tag_name</c>.</summary>
    public static RequestParse<GitHubRelease> Parse(string text)
    {
        ArgumentNullException.ThrowIfNull(text);

        try
        {
            using var document = JsonDocument.Parse(text);
            var root = document.RootElement;
            if (root.ValueKind != JsonValueKind.Object
                || !root.TryGetProperty("tag_name", out var tag) || tag.ValueKind != JsonValueKind.String
                || string.IsNullOrEmpty(tag.GetString()))
            {
                return new RequestParse<GitHubRelease>.Invalid(InvalidRelease);
            }

            var assets = new List<ReleaseAsset>();
            if (root.TryGetProperty("assets", out var list) && list.ValueKind == JsonValueKind.Array)
            {
                foreach (var item in list.EnumerateArray())
                {
                    if (item.ValueKind == JsonValueKind.Object
                        && item.TryGetProperty("name", out var name) && name.ValueKind == JsonValueKind.String
                        && item.TryGetProperty("browser_download_url", out var url) && url.ValueKind == JsonValueKind.String)
                    {
                        assets.Add(new ReleaseAsset(name.GetString()!, url.GetString()!));
                    }
                }
            }

            return new RequestParse<GitHubRelease>.Parsed(new GitHubRelease(tag.GetString()!, Flag(root, "draft"), Flag(root, "prerelease"), assets));
        }
        catch (JsonException)
        {
            return new RequestParse<GitHubRelease>.Invalid(InvalidRelease);
        }
    }

    /// <summary>
    /// The releases of the answer of <c>GET /repos/&lt;repo&gt;/releases</c> (AD-17, backlog-31): a JSON array in which every element passes <see cref="Parse"/>, in the order of the text.
    /// <c>[]</c> is an empty list. Anything else (not JSON, not an array, an element that is no release) is <c>invalidRelease</c>.
    /// </summary>
    public static RequestParse<IReadOnlyList<GitHubRelease>> ParseList(string text)
    {
        ArgumentNullException.ThrowIfNull(text);

        try
        {
            using var document = JsonDocument.Parse(text);
            if (document.RootElement.ValueKind != JsonValueKind.Array)
            {
                return new RequestParse<IReadOnlyList<GitHubRelease>>.Invalid(InvalidRelease);
            }

            var releases = new List<GitHubRelease>();
            foreach (var element in document.RootElement.EnumerateArray())
            {
                if (Parse(element.GetRawText()) is not RequestParse<GitHubRelease>.Parsed parsed)
                {
                    return new RequestParse<IReadOnlyList<GitHubRelease>>.Invalid(InvalidRelease);
                }

                releases.Add(parsed.Value);
            }

            return new RequestParse<IReadOnlyList<GitHubRelease>>.Parsed(releases);
        }
        catch (JsonException)
        {
            return new RequestParse<IReadOnlyList<GitHubRelease>>.Invalid(InvalidRelease);
        }
    }

    private static bool Flag(JsonElement root, string name) =>
        root.TryGetProperty(name, out var value) && value.ValueKind == JsonValueKind.True;
}
