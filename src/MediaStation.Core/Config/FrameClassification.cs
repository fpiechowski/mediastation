namespace MediaStation.Core.Config;

/// <summary>What the main frame of a page shows, relative to a driver manifest (<see cref="DriverManifest.ClassifyFrame"/>).</summary>
public enum FrameKind
{
    /// <summary>A document of the app: its scheme and host match one of the manifest's <c>matches</c>.</summary>
    App,

    /// <summary>A known URL outside the app (<c>edge://newtab/</c>, <c>about:blank</c>, another origin, a network error page).</summary>
    Foreign,

    /// <summary>The URL is missing or unparsable, so the origin is unknown.</summary>
    Unknown,
}

/// <summary>Which address the one navigation back to the app goes to (the log field <c>target</c>).</summary>
public enum FrameTarget
{
    /// <summary>The manifest's <c>startUrl</c>.</summary>
    StartUrl,

    /// <summary>The <c>unreachableUrl</c> of a network error page that is itself a document of the app.</summary>
    UnreachableUrl,
}

/// <summary>
/// Result of <see cref="DriverManifest.ClassifyFrame"/>. <see cref="NavigateUrl"/> and <see cref="Target"/> are set only
/// for <see cref="FrameKind.Foreign"/>. <see cref="Origin"/> and <see cref="UnreachableOrigin"/> are in the form of
/// <see cref="MatchPattern.LogOrigin"/>, never with a path or a query; <see cref="UnreachableOrigin"/> is set only for a
/// network error page whose <c>unreachableUrl</c> is known.
/// </summary>
public sealed record FrameClassification(FrameKind Kind, string? NavigateUrl, FrameTarget? Target, string? Origin, string? UnreachableOrigin)
{
    /// <summary>The value of the log field <c>target</c>: <c>startUrl</c> or <c>unreachableUrl</c>; <c>null</c> when there is no navigation.</summary>
    public string? TargetName => Target switch
    {
        FrameTarget.StartUrl => "startUrl",
        FrameTarget.UnreachableUrl => "unreachableUrl",
        _ => null,
    };
}
