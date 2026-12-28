using System.IO;
using System.Runtime.InteropServices;
using Microsoft.Win32;
using Microsoft.Win32.SafeHandles;

namespace MediaStation.App.Tests;

/// <summary>The root of a registry hive in a file of a test (<c>RegLoadAppKey</c>), in place of <c>HKCU</c>. Only this process sees it.</summary>
internal sealed class SetupHive : IDisposable
{
    private const int KeyAllAccess = 0xF003F;

    public SetupHive(string file)
    {
        var error = RegLoadAppKey(file, out var handle, KeyAllAccess, 0, 0);
        Assert.Equal(0, error);
        Root = RegistryKey.FromHandle(handle);
    }

    public RegistryKey Root { get; }

    public void Dispose() => Root.Dispose();

    [DllImport("advapi32.dll", EntryPoint = "RegLoadAppKeyW", CharSet = CharSet.Unicode, ExactSpelling = true)]
    private static extern int RegLoadAppKey(string file, out SafeRegistryHandle result, int samDesired, int options, int reserved);
}

/// <summary>
/// The folders and the registry of one test of the setup modes (ticket 6.2): a temporary folder that stands for the account. No test reads or
/// writes the Start menu, the "Apps" key, the data or the task of the user.
/// </summary>
internal sealed class SetupSandbox : IDisposable
{
    private SetupHive? _hive;

    public SetupSandbox()
    {
        Root = Directory.CreateTempSubdirectory("ms-setup-").FullName;
        LocalAppData = Path.Combine(Root, "local");
        Programs = Path.Combine(Root, "menu");
        Directory.CreateDirectory(LocalAppData);
    }

    public string Root { get; }

    public string LocalAppData { get; }

    /// <summary>The Programs folder of the Start menu; it is not there until something makes it.</summary>
    public string Programs { get; }

    public string DefaultInstallRoot => Path.Combine(LocalAppData, "Programs", "MediaStation");

    public string DefaultDataRoot => Path.Combine(LocalAppData, "MediaStation");

    /// <summary>The root of a registry hive in a file of the sandbox, in place of <c>HKCU</c>.</summary>
    public RegistryKey Registry => (_hive ??= new SetupHive(Path.Combine(Root, "hive.dat"))).Root;

    /// <summary>Makes a version folder with a file named as the program.</summary>
    public static string Version(string installRoot, string version)
    {
        var folder = Path.Combine(installRoot, version);
        Directory.CreateDirectory(folder);
        File.WriteAllText(Path.Combine(folder, "MediaStation.exe"), string.Empty);
        return folder;
    }

    /// <summary>Every file of the sandbox with its bytes, without the files of the registry hive.</summary>
    public Dictionary<string, string> Snapshot() =>
        Directory.EnumerateFileSystemEntries(Root, "*", SearchOption.AllDirectories)
            .Where(path => !Path.GetFileName(path).StartsWith("hive.dat", StringComparison.OrdinalIgnoreCase))
            .ToDictionary(
                path => Path.GetRelativePath(Root, path),
                path => Directory.Exists(path) ? "<folder>" : Convert.ToBase64String(File.ReadAllBytes(path)));

    public void Dispose()
    {
        _hive?.Dispose();
        foreach (var file in Directory.EnumerateFiles(Root, "*", SearchOption.AllDirectories))
        {
            File.SetAttributes(file, FileAttributes.Normal);
        }

        Directory.Delete(Root, recursive: true);
    }
}
