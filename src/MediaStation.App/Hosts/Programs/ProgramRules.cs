using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using MediaStation.Core.Config;

namespace MediaStation.App.Hosts.Programs;

/// <summary>
/// One item of <c>shell:AppsFolder</c> as Windows gives it: the display name, the link target, the link arguments already split, and the read of the icon
/// as PNG bytes. <c>ToString()</c> has no value of the item (E02-REQ-12).
/// </summary>
internal sealed record RawProgram(string? Name, string? Exe, IReadOnlyList<string> Args, Func<byte[]?> ReadIcon)
{
    /// <summary>The name of the item inside <c>shell:AppsFolder</c>: for a program of the Store its AUMID.</summary>
    public string? ParsingName { get; init; }

    public override string ToString() => nameof(RawProgram);
}

/// <summary>A program that stays in the list, with its key.</summary>
internal sealed record ListedProgram(string Key, string Name, string Exe, IReadOnlyList<string> Args, Func<byte[]?> ReadIcon)
{
    /// <summary>The AUMID of a program of the Store, or <c>null</c>. With it <see cref="Exe"/> is empty and there are no arguments.</summary>
    public string? Aumid { get; init; }

    public override string ToString() => nameof(ListedProgram);
}

/// <summary>
/// The rule of the program list (AD-31, E02-REQ-15, E02-REQ-17). It keeps an item with a name and with a full path to an <c>.exe</c> file that exists, and
/// an item without a link target whose parsing name has the shape of a package AUMID (<see cref="PackageAppId"/>): a program of the Store. It leaves out
/// an uninstaller. Help files and addresses fall out, because they are not <c>.exe</c> files. Two items with the same program and arguments, or with the
/// same AUMID, give one.
/// </summary>
internal static class ProgramRules
{
    private static readonly string[] UninstallArguments = ["/x", "/uninstall", "-uninstall", "--uninstall"];
    private static readonly string[] UninstallNames = ["Uninstall", "Odinstaluj", "Deinstall"];

    /// <param name="isFile">Whether the path is a file.</param>
    public static IReadOnlyList<ListedProgram> Select(IEnumerable<RawProgram> items, Func<string, bool> isFile)
    {
        ArgumentNullException.ThrowIfNull(items);
        ArgumentNullException.ThrowIfNull(isFile);

        var keys = new HashSet<string>(StringComparer.Ordinal);
        var listed = new List<ListedProgram>();
        foreach (var item in items)
        {
            var name = item.Name?.Trim();
            if (string.IsNullOrEmpty(name))
            {
                continue;
            }

            if (item.Exe is { } exe
                && Path.IsPathFullyQualified(exe)
                && exe.EndsWith(".exe", StringComparison.OrdinalIgnoreCase)
                && !IsUninstaller(name, exe, item.Args)
                && isFile(exe))
            {
                // A program with an exe stays a program with an exe, also when its name has the shape of an AUMID.
                var key = Key(exe, item.Args);
                if (keys.Add(key))
                {
                    listed.Add(new ListedProgram(key, name, exe, item.Args, item.ReadIcon));
                }
            }
            else if (string.IsNullOrEmpty(item.Exe) && item.ParsingName is { } aumid && PackageAppId.IsValid(aumid) && !IsUninstallName(name))
            {
                var key = StoreKey(aumid);
                if (keys.Add(key))
                {
                    listed.Add(new ListedProgram(key, name, string.Empty, [], item.ReadIcon) { Aumid = aumid });
                }
            }
        }

        return listed;
    }

    /// <summary>
    /// The key of a program: SHA-256 of the path without letter case and of each argument as it is. NUL separates the parts, because no path and no argument
    /// has it.
    /// </summary>
    public static string Key(string exe, IReadOnlyList<string> args)
    {
        ArgumentNullException.ThrowIfNull(exe);
        ArgumentNullException.ThrowIfNull(args);

        var parts = new StringBuilder(exe.ToUpperInvariant());
        foreach (var arg in args)
        {
            parts.Append('\0').Append(arg);
        }

        return Hex(Encoding.UTF8.GetBytes(parts.ToString()));
    }

    /// <summary>
    /// The key of a program of the Store: SHA-256 of its AUMID without letter case. No path of a program has the shape of an AUMID, so the two kinds of
    /// keys do not meet.
    /// </summary>
    public static string StoreKey(string aumid)
    {
        ArgumentNullException.ThrowIfNull(aumid);
        return Hex(Encoding.UTF8.GetBytes(aumid.ToUpperInvariant()));
    }

    /// <summary>The file name of an icon: SHA-256 of its content, so the same picture has the same name in each read.</summary>
    public static string IconFile(byte[] png)
    {
        ArgumentNullException.ThrowIfNull(png);
        return Hex(png) + ".png";
    }

    private static bool IsUninstaller(string name, string exe, IReadOnlyList<string> args)
    {
        var file = Path.GetFileName(exe);
        return file.StartsWith("unins", StringComparison.OrdinalIgnoreCase)
            || file.Equals("msiexec.exe", StringComparison.OrdinalIgnoreCase)
            || args.Any(arg => UninstallArguments.Contains(arg, StringComparer.OrdinalIgnoreCase))
            || IsUninstallName(name);
    }

    private static bool IsUninstallName(string name) => UninstallNames.Any(prefix => name.StartsWith(prefix, StringComparison.OrdinalIgnoreCase));

    private static string Hex(byte[] content) => Convert.ToHexStringLower(SHA256.HashData(content));
}
