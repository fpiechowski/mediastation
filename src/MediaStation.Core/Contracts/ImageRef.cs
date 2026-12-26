namespace MediaStation.Core.Contracts;

/// <summary>
/// The virtual host of the Shell that serves a picture (AD-26): <see cref="Icons"/> is <c>config\icons\</c>, which a person fills, and <see cref="Images"/> is
/// <c>data\images\</c>, which App fills.
/// </summary>
public enum ImageHost
{
    Icons,
    Images,
}

/// <summary>
/// A picture in a message to the Shell (AD-26): the host and the name of the file, never a path or an address. Core picks the host from the source of the
/// entry; the Shell never guesses it.
/// </summary>
public sealed record ImageRef(ImageHost Host, string File);
