using System.Collections.Concurrent;
using System.IO;
using System.Security.AccessControl;
using System.Security.Principal;
using MediaStation.App.Hosts.Moonlight;
using MediaStation.Core.Contracts;
using MediaStation.Core.Tests;
using Microsoft.Win32;

namespace MediaStation.App.Tests;

/// <summary>
/// The Moonlight program port (AD-29) on recorded data: the order of the search, the versions, the errors and the one answer of each request. All paths are
/// made up. The reads of Windows have their own cases: the version resource of this assembly and a temporary key under <c>HKCU</c>.
/// </summary>
public sealed class MoonlightProgramPortTests : IDisposable
{
    private const string Chosen = @"C:\Test\Chosen\Moonlight.exe";
    private const string Configured = @"C:\Test\Configured\Moonlight.exe";
    private const string Apps = @"C:\Test\Apps\Moonlight.exe";
    private const string Default = @"C:\Test\Default\Moonlight.exe";

    private readonly Files _files = new();
    private readonly BlockingCollection<IOrchestratorMessage> _posted = [];
    private readonly RecordingLog _log = new();
    private MoonlightProgramPort? _port;

    public void Dispose()
    {
        _files.Gate.Set();
        _port?.Dispose();
    }

    [Fact]
    public void Without_a_file_Moonlight_is_missing()
    {
        var read = Find(Chosen);

        Assert.Equal((MoonlightProgramState.Missing, (string?)null, (MoonlightProgramSource?)null, (string?)null), (read.State, read.Version, read.Source, read.Exe));
    }

    [Theory]
    [InlineData("6.1.0", MoonlightProgramState.Outdated, "6.1.0")]
    [InlineData("6.2.0.0", MoonlightProgramState.Found, "6.2.0")]
    [InlineData(null, MoonlightProgramState.Found, null)]
    public void The_version_gives_the_state(string? version, MoonlightProgramState state, string? shown)
    {
        _files.Add(Default, "Moonlight", version);

        var read = Find(null);

        Assert.Equal((state, shown, MoonlightProgramSource.Default), (read.State, read.Version, read.Source!.Value));
    }

    [Theory]
    [InlineData(MoonlightProgramSource.Choice, Chosen)]
    [InlineData(MoonlightProgramSource.Settings, Configured)]
    [InlineData(MoonlightProgramSource.Apps, Apps)]
    [InlineData(MoonlightProgramSource.Default, Default)]
    public void The_first_place_of_the_order_that_is_Moonlight_wins(MoonlightProgramSource first, string expected)
    {
        foreach (var (source, path) in new[] { (MoonlightProgramSource.Choice, Chosen), (MoonlightProgramSource.Settings, Configured), (MoonlightProgramSource.Apps, Apps), (MoonlightProgramSource.Default, Default) })
        {
            // The places before the expected one have a foreign program.
            _files.Add(path, source < first ? "Test" : "Moonlight", "6.2.0");
        }

        _files.InApps.Add(Apps);

        var read = Find(Chosen);

        Assert.Equal((first, expected), (read.Source!.Value, read.Exe));
    }

    [Fact]
    public void A_file_that_cannot_be_read_and_a_broken_list_of_apps_are_left_out()
    {
        _files.Broken.Add(Chosen);
        _files.AppsBroken = true;
        _files.Add(Default, "Moonlight", "6.2.0");

        var read = Find(Chosen);

        Assert.Equal((MoonlightProgramState.Found, Default), (read.State, read.Exe));
        Assert.Equal(["moonlightAppsReadFailed", "moonlightFileReadFailed"], _log.Messages());
        Assert.All(_log.Entries, entry => Assert.Equal(["IOException"], entry.Data!.Values.Cast<string>()));
        Assert.False(_posted.TryTake(out _, TimeSpan.FromMilliseconds(100)));
    }

    [Theory]
    [InlineData("Moonlight", true, "6.3.0")]
    [InlineData("Test", false, null)]
    [InlineData(null, false, null)]
    public void A_picked_program_is_read_once(string? product, bool moonlight, string? version)
    {
        if (product is not null)
        {
            _files.Add(Chosen, product, "6.3.0");
        }

        Port().Inspect(new InspectMoonlightProgram(7) { Exe = Chosen });

        Assert.Equal(new MoonlightProgramInspected(7, moonlight, version), Next());
    }

    [Fact]
    public void The_program_of_the_hosts_is_the_one_of_the_last_command()
    {
        var port = Port();
        Assert.Null(port.Effective);

        port.Use(new UseMoonlightProgram(1) { Exe = Chosen });
        Assert.Equal(Chosen, port.Effective);

        port.Use(new UseMoonlightProgram(2));
        Assert.Null(port.Effective);
    }

    [Fact]
    public void The_first_search_gives_its_answer_only_in_time()
    {
        _files.Add(Default, "Moonlight", "6.2.0");

        var read = MoonlightProgramPort.FindNow(_files, Configured, Default, null, _log, TimeSpan.FromSeconds(10));
        _files.Gate.Reset();
        var late = MoonlightProgramPort.FindNow(_files, Configured, Default, null, _log, TimeSpan.FromMilliseconds(50));
        _files.Gate.Set();

        Assert.Equal(Default, read!.Exe);
        Assert.Null(late);
        Assert.False(_posted.TryTake(out _, TimeSpan.FromMilliseconds(100)));
    }

    private MoonlightProgramPort Port() => _port ??= new MoonlightProgramPort(_files, Configured, Default, _posted.Add, _log);

    private IOrchestratorMessage Next()
    {
        Assert.True(_posted.TryTake(out var message, TimeSpan.FromSeconds(10)), "no answer");
        return message;
    }

    private MoonlightProgramRead Find(string? chosen)
    {
        Port().Find(new FindMoonlightProgram(3) { Chosen = chosen });
        var read = Assert.IsType<MoonlightProgramRead>(Next());
        Assert.Equal(3, read.CmdId);
        return read;
    }

    private sealed class Files : IMoonlightFiles
    {
        private readonly Dictionary<string, MoonlightFile> _files = new(StringComparer.OrdinalIgnoreCase);

        public List<string> InApps { get; } = [];

        public HashSet<string> Broken { get; } = new(StringComparer.OrdinalIgnoreCase);

        public bool AppsBroken { get; set; }

        /// <summary>Closed: a read does not end.</summary>
        public ManualResetEventSlim Gate { get; } = new(true);

        public void Add(string path, string product, string? version) => _files[path] = new MoonlightFile(product, version is null ? null : Version.Parse(version));

        public IReadOnlyList<string> AppsCandidates() => AppsBroken ? throw new IOException("test") : InApps;

        public MoonlightFile? Read(string path)
        {
            Gate.Wait();
            return Broken.Contains(path) ? throw new IOException("test") : _files.GetValueOrDefault(path);
        }
    }

    // The forms of an entry of "Apps": the folder of the installation, and the icon when it is the program itself.
    [Theory]
    [InlineData(@"C:\Test\A", null, @"C:\Test\A\Moonlight.exe")]
    [InlineData(null, "\"C:\\Test\\B\\Moonlight.exe\",0", @"C:\Test\B\Moonlight.exe")]
    [InlineData(null, @"C:\Test\B\moonlight.exe", @"C:\Test\B\moonlight.exe")]
    [InlineData(null, @"C:\Test\B\unins000.exe,0", null)]
    [InlineData(null, null, null)]
    [InlineData("\"\"", null, null)]
    [InlineData("Test", "Moonlight.exe,0", null)]
    [InlineData("C:Test", null, null)]
    public void An_entry_of_Apps_names_the_program(string? installLocation, string? displayIcon, string? expected) =>
        Assert.Equal(expected is null ? [] : new[] { expected }, WindowsMoonlightFiles.Candidates(installLocation, displayIcon));

    [Fact]
    public void The_entries_of_Apps_are_read_from_the_registry_and_one_that_is_denied_is_left_out()
    {
        var path = @"Software\MediaStation.Tests\" + Guid.NewGuid().ToString("N");
        using var apps = Registry.CurrentUser.CreateSubKey(path);
        using var denied = apps.CreateSubKey("1-denied");
        var open = denied.GetAccessControl();
        try
        {
            denied.SetValue("InstallLocation", @"C:\Test\Denied");
            Entry("0-folder", "InstallLocation", @"C:\Test\A");
            Entry("2-icon", "DisplayIcon", @"C:\Test\B\Moonlight.exe,0");
            Entry("3-other", "DisplayName", "Test");
            var closed = denied.GetAccessControl();
            closed.AddAccessRule(new RegistryAccessRule(WindowsIdentity.GetCurrent().User!, RegistryRights.QueryValues, AccessControlType.Deny));
            denied.SetAccessControl(closed);

            Assert.Equal([@"C:\Test\A\Moonlight.exe", @"C:\Test\B\Moonlight.exe"], WindowsMoonlightFiles.Entries(apps));
        }
        finally
        {
            open.SetAccessRuleProtection(false, false);
            denied.SetAccessControl(open);
            Registry.CurrentUser.DeleteSubKeyTree(path);
        }

        void Entry(string name, string value, string data)
        {
            using var key = apps.CreateSubKey(name);
            key.SetValue(value, data);
        }
    }

    [Fact]
    public void The_product_and_the_version_come_from_the_version_resource_of_the_file()
    {
        var file = new WindowsMoonlightFiles().Read(typeof(MoonlightProgramPortTests).Assembly.Location);

        Assert.Equal(new MoonlightFile("Test product", new Version(6, 1, 2)), file);
    }

    [Fact]
    public void A_file_without_a_version_resource_has_no_version_and_no_product()
    {
        var path = Path.GetTempFileName();
        try
        {
            var files = new WindowsMoonlightFiles();
            var file = Assert.IsType<MoonlightFile>(files.Read(path));

            Assert.Null(file.Version);
            Assert.Null(file.ProductName);
            Assert.Null(files.Read(path + ".none"));
        }
        finally
        {
            File.Delete(path);
        }
    }
}
