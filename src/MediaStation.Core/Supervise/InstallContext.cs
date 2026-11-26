namespace MediaStation.Core.Supervise;

/// <summary>
/// What a running exe knows about its installation (AD-17): the install root (the folder that holds the version folders
/// and <c>install.json</c>), the name of its own version folder and the name of the scheduled task from <c>install.json</c>.
/// <see cref="TaskName"/> is null when <c>install.json</c> names none; an exe without <c>install.json</c> has no context at all.
/// </summary>
public sealed record InstallContext(string InstallRoot, string CurrentVersion, string? TaskName);
