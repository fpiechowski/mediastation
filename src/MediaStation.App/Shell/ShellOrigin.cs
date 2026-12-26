namespace MediaStation.App.Shell;

/// <summary>
/// Origin strony shella (AD-13, AD-16): jedyne źródło, z którego most przyjmuje wiadomości. Okno nawiguje
/// pod ten sam <see cref="Uri"/>, a <see cref="ShellMessageGate"/> porównuje z nim <c>e.Source</c> (scheme, host, port).
/// </summary>
internal static class ShellOrigin
{
    /// <summary>
    /// Wirtualny host ikon kafelków (<c>config/icons/</c>), osobny od origin shella i mostu; mapowany w Debug i Release,
    /// bo dev server Vite nie serwuje ikon z configu. CSP shella przepuszcza <c>img-src</c> tylko z tego hosta i z <see cref="ImagesHost"/>.
    /// </summary>
    internal const string IconsHost = "icons.mediastation.example";

    /// <summary>
    /// The virtual host of the icons that MediaStation writes (<c>data/images/</c>, AD-26), with the same rules as <see cref="IconsHost"/>: mapped in Debug
    /// and Release, and only <c>img-src</c> of the shell lets it through.
    /// </summary>
    internal const string ImagesHost = "images.mediastation.example";

    /// <summary>True in a build that loads the shell from the Vite dev server: the Updater never runs there (AD-17, ticket 11.13).</summary>
    internal const bool IsDevServer =
#if SHELL_DEV_SERVER
        true;
#else
        false;
#endif

#if SHELL_DEV_SERVER
    // Debug: shell z Vite dev servera (AD-13), z HMR.
    internal static Uri Uri { get; } = new("http://localhost:5173/");
#else
    // Release: shell z plików lokalnych <exe>/shell przez wirtualny host.
    internal const string Host = "shell.mediastation.example";

    internal static Uri Uri { get; } = new($"https://{Host}/index.html");
#endif
}
