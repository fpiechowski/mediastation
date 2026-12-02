using System.Xml.Linq;

namespace MediaStation.Core.Tests;

/// <summary>
/// Ticket backlog-27 (AD-2, AD-8): the process is PerMonitorV2, and only the application manifest says so. The test reads the files, so it needs no desktop and
/// no type of the app: on a tree without <c>app.manifest</c> it fails on the first assertion, with a message, not with an exception.
/// </summary>
public class AppManifestSourceTests
{
    private static readonly XNamespace Asm = "urn:schemas-microsoft-com:asm.v1";

    private static readonly XNamespace Dpi2005 = "http://schemas.microsoft.com/SMI/2005/WindowsSettings";

    private static readonly XNamespace Dpi2016 = "http://schemas.microsoft.com/SMI/2016/WindowsSettings";

    private static string RepoRoot()
    {
        for (var dir = new DirectoryInfo(AppContext.BaseDirectory); dir is not null; dir = dir.Parent)
        {
            if (File.Exists(Path.Combine(dir.FullName, "MediaStation.slnx")))
            {
                return dir.FullName;
            }
        }

        throw new InvalidOperationException("MediaStation.slnx not found.");
    }

    private static string AppDir() => Path.Combine(RepoRoot(), "src", "MediaStation.App");

    private static XElement LoadManifest()
    {
        var path = Path.Combine(AppDir(), "app.manifest");
        Assert.True(File.Exists(path), "brak src/MediaStation.App/app.manifest");
        return XDocument.Load(path).Root!;
    }

    private static string WindowsSetting(XElement manifest, XNamespace ns, string name)
    {
        var settings = manifest.Descendants().FirstOrDefault(e => e.Name.LocalName == "windowsSettings");
        Assert.True(settings is not null, "app.manifest has no windowsSettings element");
        var element = settings!.Element(ns + name);
        Assert.True(element is not null, $"app.manifest has no {name} in {ns.NamespaceName}");
        return element!.Value.Trim();
    }

    [Fact]
    public void Manifest_DeclaresPerMonitorV2()
    {
        var manifest = LoadManifest();

        Assert.Equal("PerMonitorV2, PerMonitor", WindowsSetting(manifest, Dpi2016, "dpiAwareness"));
    }

    [Fact]
    public void Manifest_DeclaresPerMonitorForOlderWindows()
    {
        var manifest = LoadManifest();

        Assert.Equal("true/pm", WindowsSetting(manifest, Dpi2005, "dpiAware"));
    }

    [Fact]
    public void Manifest_RunsAsInvoker()
    {
        var manifest = LoadManifest();

        var level = manifest.Descendants().FirstOrDefault(e => e.Name.LocalName == "requestedExecutionLevel");
        Assert.True(level is not null, "app.manifest has no requestedExecutionLevel");
        Assert.Equal("asInvoker", (string?)level!.Attribute("level"));
        Assert.Equal(Asm + "assembly", manifest.Name);
    }

    [Fact]
    public void Csproj_EmbedsTheManifest()
    {
        Assert.True(File.Exists(Path.Combine(AppDir(), "app.manifest")), "brak src/MediaStation.App/app.manifest");
        var project = XDocument.Load(Path.Combine(AppDir(), "MediaStation.App.csproj")).Root!;

        var value = project.Descendants("ApplicationManifest").Select(e => e.Value.Trim()).SingleOrDefault();

        Assert.Equal("app.manifest", value);
    }

    [Fact]
    public void Source_NeverSetsTheAwarenessInCode()
    {
        var offenders = Directory
            .EnumerateFiles(AppDir(), "*", SearchOption.AllDirectories)
            .Where(f => !f.Split(Path.DirectorySeparatorChar).Any(p => p is "bin" or "obj"))
            .Where(f => File.ReadAllText(f).Contains("SetProcessDpiAware", StringComparison.OrdinalIgnoreCase))
            .Select(f => Path.GetRelativePath(RepoRoot(), f))
            .ToList();

        // Also finds the older SetProcessDPIAware, and SetProcessDpiAwarenessContext, by their common start.
        Assert.True(offenders.Count == 0, "SetProcessDpiAware* in src: " + string.Join(", ", offenders));
    }
}
