using System;
using System.Globalization;
using System.IO;
using System.Xml;
using System.Xml.Linq;

namespace MediaStation.Core.Moonlight;

/// <summary>
/// The part of a <c>serverinfo</c> answer of a computer that MediaStation reads (AD-29): who answered, what runs and where it answers over HTTPS. The pair
/// state is not here, because servers report it only over HTTPS; it comes from the store of Moonlight. <see cref="HidesOtherGames"/> is true when the
/// answer has the member <c>currentgameuuid</c>, also an empty one: Vibepollo always has it, Sunshine never, and Vibepollo gives a game only to the device
/// that started it.
/// </summary>
public sealed record ServerInfoReply(string UniqueId, int? CurrentGame, int? HttpsPort = null, bool HidesOtherGames = false)
{
    /// <summary>A longer answer is no answer.</summary>
    public const int MaxBytes = 64 * 1024;

    /// <summary>
    /// The answer in <paramref name="body"/>, or <c>null</c> when it is too long, is no XML, has a DTD, is not a <c>root</c> with <c>status_code</c> 200
    /// or names no computer.
    /// </summary>
    public static ServerInfoReply? Parse(byte[] body)
    {
        ArgumentNullException.ThrowIfNull(body);
        if (body.Length is 0 or > MaxBytes)
        {
            return null;
        }

        XElement? root;
        try
        {
            using var stream = new MemoryStream(body, writable: false);
            using var reader = XmlReader.Create(stream, new XmlReaderSettings { DtdProcessing = DtdProcessing.Prohibit, XmlResolver = null });
            root = XDocument.Load(reader).Root;
        }
        catch (XmlException)
        {
            return null;
        }

        if (root is null || root.Name.LocalName != "root" || (string?)root.Attribute("status_code") != "200")
        {
            return null;
        }

        var uniqueId = root.Element("uniqueid")?.Value.Trim();
        if (string.IsNullOrEmpty(uniqueId))
        {
            return null;
        }

        var port = Number(root, "HttpsPort");
        return new ServerInfoReply(
            uniqueId, Number(root, "currentgame"), port is > 0 and <= 65535 ? port : null, root.Element("currentgameuuid") is not null);
    }

    private static int? Number(XElement root, string name) =>
        int.TryParse(root.Element(name)?.Value.Trim(), NumberStyles.None, CultureInfo.InvariantCulture, out var number) ? number : null;
}
