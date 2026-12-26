using System.IO;
using MediaStation.Core.Config;

namespace MediaStation.App.Config;

/// <summary>
/// Sprawdza pliki ikon z <c>apps.json</c> w <c>config/icons/</c>. Core nie dotyka dysku (AD-3), więc App podaje
/// wynik jako zbiór <c>appId</c> bez pliku; test istnienia jest wstrzykiwany.
/// </summary>
public static class AppIcons
{
    /// <summary>
    /// Wpisy, dla których <paramref name="exists"/> nie widzi pliku <c>icon</c> w folderze jego źródła, w kolejności configu: <paramref name="imagesDir"/> dla
    /// wpisu, o którym <paramref name="isOwn"/> mówi prawdę, a <paramref name="iconsDir"/> dla innych (AD-26). Wpis bez <c>icon</c> nie ma czego zgubić.
    /// </summary>
    public static IReadOnlyList<AppEntry> FindMissing(
        IEnumerable<AppEntry> apps, string iconsDir, Func<string, bool> exists, string? imagesDir = null, Func<AppEntry, bool>? isOwn = null)
    {
        ArgumentNullException.ThrowIfNull(apps);
        ArgumentNullException.ThrowIfNull(iconsDir);
        ArgumentNullException.ThrowIfNull(exists);

        var missing = new List<AppEntry>();
        foreach (var app in apps)
        {
            // A website has no picture file and an own program can have none, so there is nothing to miss.
            if (app is WebsiteApp || app.Icon.Length == 0)
            {
                continue;
            }

            var folder = isOwn?.Invoke(app) == true ? imagesDir : iconsDir;
            if (folder is not null && !exists(Path.Combine(folder, app.Icon)))
            {
                missing.Add(app);
            }
        }

        return missing;
    }
}
