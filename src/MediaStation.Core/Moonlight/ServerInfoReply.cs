using System;
using System.Globalization;
using System.IO;
using System.Xml;
using System.Xml.Linq;

namespace MediaStation.Core.Moonlight;

/// <summary>
/// The part of a <c>serverinfo</c> answer of a computer that MediaStation reads (AD-29): who answered and what runs. The pair state is not here, because
/// servers report it only over HTTPS; it comes from the store of Moonlight.
/// </summary>
public sealed record ServerInfoReply(string UniqueId, int? CurrentGame)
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

        var game = int.TryParse(root.Element("currentgame")?.Value.Trim(), NumberStyles.None, CultureInfo.InvariantCulture, out var id) ? id : (int?)null;
        return new ServerInfoReply(uniqueId, game);
    }
}
