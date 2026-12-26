using System.IO;

namespace MediaStation.App;

/// <summary>
/// The folders under the data root (AD-17): config, icons, logs, profiles and the shell's WebView2 data. The root itself
/// comes from <see cref="MediaStation.Core.Install.DataRootResolution"/>; this type only joins names.
/// </summary>
public sealed class DataPaths(string root)
{
    public string Root { get; } = root;

    public string Config { get; } = Path.Combine(root, "config");

    /// <summary>Tile icons (<c>icon</c> in <c>apps.json</c> is a file name here); the shell reads them through <c>ShellOrigin.IconsHost</c>.</summary>
    public string Icons { get; } = Path.Combine(root, "config", "icons");

    /// <summary>The icons of the program list (AD-26), written by MediaStation; the shell reads them through <c>ShellOrigin.ImagesHost</c>.</summary>
    public string Images { get; } = Path.Combine(root, "data", "images");

    /// <summary>The memory of the computers that Moonlight knows (AD-29): the last good read, with no key and no certificate.</summary>
    public string MoonlightCatalog { get; } = Path.Combine(root, "data", "moonlight-catalog.json");

    public string Logs { get; } = Path.Combine(root, "logs");

    public string Profiles { get; } = Path.Combine(root, "profiles");

    /// <summary>
    /// Hand-over files between the processes of one installation (AD-17, ticket 11.11): <c>apply-version.request.json</c> (from <c>--apply-version</c>
    /// to the child) and <c>handoff-&lt;supervisorPid&gt;.json</c> (from the child to its supervisor).
    /// </summary>
    public string Staging { get; } = Path.Combine(root, "staging");

    public string WebView2 { get; } = Path.Combine(root, "webview2");

    /// <summary>
    /// The journal of the sessions the AudioRouter muted (AD-5, AD-13): Windows remembers a mute per exe path, so after a crash the next start reads this file and
    /// clears what is left. Not under <c>config\</c>: the user does not edit it.
    /// </summary>
    public string AudioMuteJournal { get; } = Path.Combine(root, "audio-muted.json");

    /// <summary>
    /// The versions the supervisor rolled back from (AD-17, ticket 11.12): the Updater does not propose them again. In the data root, so it is outside the version folders
    /// (the cleanup deletes those) and outside <c>config\</c>, <c>data\</c>, <c>profiles\</c> and <c>logs\</c>.
    /// </summary>
    public string RejectedVersions { get; } = Path.Combine(root, MediaStation.Core.Supervise.RejectedVersions.FileName);

    /// <summary>
    /// The probation of the version after an update (AD-17, ticket 14.3, DW-328): it keeps the probation across a restart of Windows and a logoff. In the data root for the same reasons
    /// as <see cref="RejectedVersions"/>.
    /// </summary>
    public string Probation { get; } = Path.Combine(root, MediaStation.Core.Supervise.ProbationFile.FileName);
}
