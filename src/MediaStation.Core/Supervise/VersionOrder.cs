using System;

namespace MediaStation.Core.Supervise;

/// <summary>
/// The one rule for "older version" among version folder names (AD-17, ticket 11.12): the precedence of SemVer 2.0 for the names that
/// <see cref="VersionFolder.IsValidName"/> accepts. The cleanup after a start and the update proposal (ticket 13) use it. Pure.
/// </summary>
public static class VersionOrder
{
    /// <summary>Negative when <paramref name="a"/> is older than <paramref name="b"/>, zero when equal in precedence, positive when newer.</summary>
    /// <exception cref="ArgumentException">A name that <see cref="VersionFolder.IsValidName"/> refuses.</exception>
    public static int Compare(string a, string b)
    {
        Check(a);
        Check(b);

        var (coreA, preA) = Split(a);
        var (coreB, preB) = Split(b);

        var partsA = coreA.Split('.');
        var partsB = coreB.Split('.');
        for (var i = 0; i < 3; i++)
        {
            var compared = CompareNumbers(partsA[i], partsB[i]);
            if (compared != 0)
            {
                return compared;
            }
        }

        // A version without a prerelease is newer than the same core with one.
        if (preA is null || preB is null)
        {
            return preA is null ? (preB is null ? 0 : 1) : -1;
        }

        var identifiersA = preA.Split('.');
        var identifiersB = preB.Split('.');
        var shared = Math.Min(identifiersA.Length, identifiersB.Length);
        for (var i = 0; i < shared; i++)
        {
            var compared = CompareIdentifiers(identifiersA[i], identifiersB[i]);
            if (compared != 0)
            {
                return compared;
            }
        }

        // The shorter list of identifiers is older when all shared ones are equal.
        return identifiersA.Length.CompareTo(identifiersB.Length);
    }

    private static void Check(string name)
    {
        if (!VersionFolder.IsValidName(name))
        {
            throw new ArgumentException("Not a version folder name.", nameof(name));
        }
    }

    private static (string Core, string? Prerelease) Split(string name)
    {
        var dash = name.IndexOf('-', StringComparison.Ordinal);
        return dash < 0 ? (name, null) : (name[..dash], name[(dash + 1)..]);
    }

    private static int CompareIdentifiers(string a, string b)
    {
        var numericA = IsNumeric(a);
        var numericB = IsNumeric(b);
        if (numericA && numericB)
        {
            return CompareNumbers(a, b);
        }

        // A numeric identifier is older than an alphanumeric one.
        if (numericA != numericB)
        {
            return numericA ? -1 : 1;
        }

        return Math.Sign(string.CompareOrdinal(a, b));
    }

    // Digit strings of any length: longer (without leading zeros) is bigger, then character by character, so nothing overflows.
    private static int CompareNumbers(string a, string b)
    {
        var trimmedA = a.TrimStart('0');
        var trimmedB = b.TrimStart('0');
        return trimmedA.Length != trimmedB.Length
            ? trimmedA.Length.CompareTo(trimmedB.Length)
            : Math.Sign(string.CompareOrdinal(trimmedA, trimmedB));
    }

    private static bool IsNumeric(string identifier)
    {
        if (identifier.Length == 0)
        {
            return false;
        }

        foreach (var ch in identifier)
        {
            if (ch is < '0' or > '9')
            {
                return false;
            }
        }

        return true;
    }
}
