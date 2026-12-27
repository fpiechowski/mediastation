using MediaStation.App.Config;
using MediaStation.Core.Config;

namespace MediaStation.Core.Tests;

/// <summary>
/// A temporary data root for the tests of the config error screen: <c>config\</c> with the sample technical files and <c>preferences.json</c>, the same
/// files in <c>config\last-good\</c>, and one file in <c>profiles\</c> and in <c>data\</c>.
/// </summary>
internal sealed class ConfigHome : IDisposable
{
    public const string Preferences = """{"schemaVersion":1,"language":"en","userName":"Ola","wizard":{"state":"done"}}""";

    private ConfigHome(string root) => Root = root;

    public ConfigHome()
        : this(Directory.CreateTempSubdirectory("ms-config-repair-").FullName)
    {
        Directory.CreateDirectory(System.IO.Path.Combine(Config, LastGoodCopy.FolderName));
        var samples = System.IO.Path.Combine(EffectiveInputMapTests.RepoRoot(), "tools", "samples", "config");
        foreach (var name in ConfigPreflight.RequiredFiles)
        {
            File.Copy(System.IO.Path.Combine(samples, name), Path(name));
            File.Copy(System.IO.Path.Combine(samples, name), CopyPath(name));
        }

        File.WriteAllText(Path(MediaStation.Core.Config.Preferences.FileName), Preferences);
        File.WriteAllText(CopyPath(MediaStation.Core.Config.Preferences.FileName), Preferences);
        foreach (var folder in new[] { "profiles", "data" })
        {
            Directory.CreateDirectory(System.IO.Path.Combine(Root, folder));
            File.WriteAllText(System.IO.Path.Combine(Root, folder, "kept.txt"), folder);
        }
    }

    public string Root { get; }

    public string Config => System.IO.Path.Combine(Root, "config");

    public string Path(string name) => System.IO.Path.Combine(Config, name);

    public string CopyPath(string name) => System.IO.Path.Combine(Config, LastGoodCopy.FolderName, name);

    public void Break(string name) => File.WriteAllText(Path(name), "{");

    public void DeleteCopy(string name) => File.Delete(CopyPath(name));

    public ConfigLoad Load() => ConfigLoader.Load(Config, new RecordingLog());

    public ConfigRecoveryStart Recovery(string? installedVersion = null, Func<string?>? probation = null, string windowsLanguage = "pl-PL")
    {
        var load = Load();
        Assert.NotEmpty(load.Result.Errors);
        return ConfigRecoverySource.Read(Config, load, installedVersion, probation ?? (static () => null), windowsLanguage);
    }

    /// <summary>Each file of the data root, by its path from the root, with its bytes.</summary>
    public Dictionary<string, string> Files() => Directory.EnumerateFiles(Root, "*", SearchOption.AllDirectories)
        .ToDictionary(path => System.IO.Path.GetRelativePath(Root, path), path => Convert.ToBase64String(File.ReadAllBytes(path)));

    /// <summary>A copy of the data root as it is now.</summary>
    public ConfigHome Clone()
    {
        var clone = new ConfigHome(Directory.CreateTempSubdirectory("ms-config-stop-").FullName);
        foreach (var path in Directory.EnumerateFiles(Root, "*", SearchOption.AllDirectories))
        {
            var target = System.IO.Path.Combine(clone.Root, System.IO.Path.GetRelativePath(Root, path));
            Directory.CreateDirectory(System.IO.Path.GetDirectoryName(target)!);
            File.Copy(path, target);
        }

        return clone;
    }

    public void Dispose() => Directory.Delete(Root, recursive: true);
}
