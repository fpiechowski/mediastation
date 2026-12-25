using System;
using System.Globalization;
using MediaStation.Core.Contracts;

namespace MediaStation.Core.Config;

/// <summary>
/// The one rule of a value that the user types (AD-27, step 5): the read of <c>preferences.json</c> and <c>commitText</c> use it. A length is counted in
/// text elements, and a value of spaces only is empty.
/// </summary>
public static class TextFieldRules
{
    public const int MaxUserNameElements = 20;

    public const int MaxTileTitleElements = 40;

    public static int Limit(OskTextField field) => field switch
    {
        OskTextField.UserName => MaxUserNameElements,
        OskTextField.TileTitle => MaxTileTitleElements,

        // The address rule counts UTF-16 characters (WebsiteAddress); the panel and the contract ask for a limit of each field.
        OskTextField.SiteAddress => WebsiteAddress.MaxLength,
        _ => throw new ArgumentOutOfRangeException(nameof(field), field, null),
    };

    public static int Length(string value) => new StringInfo(value).LengthInTextElements;

    /// <returns>The value as it is kept (empty for spaces only), or <c>null</c> when it is longer than the limit of the field.</returns>
    public static string? Accept(OskTextField field, string value)
    {
        ArgumentNullException.ThrowIfNull(value);

        if (Length(value) > Limit(field))
        {
            return null;
        }

        return string.IsNullOrWhiteSpace(value) ? string.Empty : value;
    }
}
