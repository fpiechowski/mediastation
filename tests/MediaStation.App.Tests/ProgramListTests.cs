using System.Buffers.Binary;
using System.Collections.Concurrent;
using System.IO;
using MediaStation.App.Hosts.Native;
using MediaStation.App.Hosts.Programs;
using MediaStation.Core.Contracts;
using MediaStation.Core.Logging;
using MediaStation.Core.Tests;
using Windows.Win32.Foundation;
using Windows.Win32.System.Com;
using Windows.Win32.System.SystemServices;
using Windows.Win32.UI.Shell;

namespace MediaStation.App.Tests;

/// <summary>Ticket 2.6: the rule of the program list, the folder of the icons, the port and the read of the Start menu (E02-REQ-15, E02-REQ-16; AD-31).</summary>
public sealed class ProgramListTests : IDisposable
{
    private readonly string _images = Path.Combine(Path.GetTempPath(), "ms-images-" + Guid.NewGuid().ToString("N"));

    public void Dispose()
    {
        if (Directory.Exists(_images))
        {
            Directory.Delete(_images, recursive: true);
        }
    }

    private static RawProgram Raw(string? name, string? exe, params string[] args) => new(name, exe, args, static () => null);

    [Fact]
    public void Only_a_program_with_a_name_and_an_existing_exe_stays()
    {
        RawProgram[] saved =
        [
            Raw("Kodi", @"C:\Kodi\kodi.exe"),
            Raw(" VLC ", @"C:\VLC\VLC.EXE", "--fullscreen"),
            Raw("Remove Kodi", @"C:\Kodi\unins000.exe"),
            Raw("Setup", @"C:\Windows\System32\msiexec.exe", "/i"),
            Raw("Tool", @"C:\Tool\tool.exe", "--UNINSTALL"),
            Raw("Tool 2", @"C:\Tool\tool.exe", "/x"),
            Raw("Odinstaluj grę", @"C:\Game\setup.exe"),
            Raw("Deinstall game", @"C:\Game\remove.exe"),
            Raw("Uninstall game", @"C:\Game\clean.exe"),
            Raw("Tool 3", @"C:\Tool\tool.exe", "/uninstall"),
            Raw("Tool 4", @"C:\Tool\tool.exe", "-uninstall"),
            Raw("Shop", @"C:\Shop\shop.url"),
            Raw("Help", @"C:\Help\help.chm"),
            Raw("  ", @"C:\NoName\a.exe"),
            Raw(null, @"C:\NoName\b.exe"),
            Raw("Store app", null),
            Raw("Relative", "relative.exe"),
            Raw("Gone", @"C:\Gone\gone.exe"),
        ];

        var listed = ProgramRules.Select(saved, static path => !path.Contains("gone", StringComparison.Ordinal));

        Assert.Equal(["Kodi", "VLC"], listed.Select(program => program.Name));
    }

    [Fact]
    public void Two_links_to_the_same_program_give_the_first_one()
    {
        var listed = ProgramRules.Select(
            [Raw("Kodi", @"C:\Kodi\kodi.exe", "-fs"), Raw("Kodi again", @"c:\kodi\KODI.exe", "-fs"), Raw("Kodi TV", @"C:\Kodi\kodi.exe", "-FS")],
            static _ => true);

        Assert.Equal(["Kodi", "Kodi TV"], listed.Select(program => program.Name));
    }

    [Fact]
    public void The_key_is_the_same_in_two_reads_and_differs_with_the_args()
    {
        var key = ProgramRules.Key(@"C:\Kodi\kodi.exe", ["a b"]);

        Assert.Equal(key, ProgramRules.Key(@"C:\Kodi\kodi.exe", ["a b"]));
        Assert.NotEqual(key, ProgramRules.Key(@"C:\Kodi\kodi.exe", ["a", "b"]));
        Assert.NotEqual(ProgramRules.Key(@"C:\Kodi\kodi.exe", []), ProgramRules.Key(@"C:\Kodi\kodi.exe", [""]));
        Assert.Matches("^[0-9a-f]{64}$", key);
    }

    // Ticket 2.7 (E02-REQ-17). The AUMIDs of these tests are made up.
    private const string Aumid = "Contoso.App_0123456789abc!App";

    private static RawProgram Store(string? name, string? parsingName, string? exe = null) => Raw(name, exe) with { ParsingName = parsingName };

    [Fact]
    public void A_program_of_the_Store_stays_without_a_link_target_and_with_a_package_aumid()
    {
        RawProgram[] saved =
        [
            Store(" Contoso ", Aumid),
            Store("Kodi", "Contoso.Kodi_0123456789abc!App", @"C:\Kodi\kodi.exe"),
            Store("Contoso site", "https://contoso.example/"),
            Store("Uninstall Contoso", "Contoso.Setup_0123456789abc!App"),
            Store("No mark", "Contoso.App_0123456789abc"),
            Store("Desktop", "{1AC14E77-02E7-4E5D-B744-2EB1AE5198B7}\\tool.msc"),
            Store("Short", "Contoso.App!App"),
            Store(null, "Contoso.Nameless_0123456789abc!App"),
            Store("No parsing name", null),
            Store("Link to a help file", "Contoso.Help_0123456789abc!App", @"C:\Help\help.chm"),
        ];

        var listed = ProgramRules.Select(saved, static _ => true);

        Assert.Equal(["Contoso", "Kodi"], listed.Select(program => program.Name));
        var store = listed[0];
        Assert.Equal((Aumid, string.Empty, ProgramRules.StoreKey(Aumid)), (store.Aumid, store.Exe, store.Key));
        Assert.Empty(store.Args);
        Assert.Matches("^[0-9a-f]{64}$", store.Key);
        var file = listed[1];
        Assert.Equal((null, @"C:\Kodi\kodi.exe", ProgramRules.Key(@"C:\Kodi\kodi.exe", [])), (file.Aumid, file.Exe, file.Key));
    }

    [Fact]
    public void The_key_of_a_program_of_the_Store_is_its_aumid_without_letter_case_and_the_first_item_stays()
    {
        var listed = ProgramRules.Select(
            [Store("Contoso", Aumid), Store("Contoso again", Aumid.ToUpperInvariant()), Store("Contoso Two", "Contoso.Two_0123456789abc!App")],
            static _ => true);

        Assert.Equal(["Contoso", "Contoso Two"], listed.Select(program => program.Name));
        Assert.Equal(ProgramRules.StoreKey(Aumid), ProgramRules.StoreKey(Aumid.ToUpperInvariant()));
        Assert.NotEqual(listed[0].Key, listed[1].Key);
    }

    [Fact]
    public void The_port_gives_the_aumid_of_a_program_of_the_Store_and_its_icon()
    {
        var posted = new BlockingCollection<IOrchestratorMessage>();
        using var port = new ProgramListPort(
            static () =>
            [
                Store("Contoso", Aumid) with { ReadIcon = static () => [1, 2] },
                Store("Contoso Two", "Contoso.Two_0123456789abc!App"),
            ],
            static _ => false,
            _images,
            posted.Add,
            new RecordingLog());

        port.Read(new ReadPrograms(1));
        var programs = Assert.IsType<ProgramsRead>(Take(posted)).Programs;

        Assert.Equal(
            new ProgramEntry(ProgramRules.StoreKey(Aumid), "Contoso", string.Empty, [], ProgramRules.IconFile([1, 2])) { Aumid = Aumid },
            programs[0]);
        Assert.True(File.Exists(Path.Combine(_images, programs[0].Icon!)));
        Assert.Null(programs[1].Icon);
    }

    [Fact]
    public void An_icon_has_the_name_of_its_content_and_is_written_once()
    {
        var first = ProgramImages.Save(_images, [1, 2, 3]);
        var path = Path.Combine(_images, first!);
        var written = File.GetLastWriteTimeUtc(path).AddDays(-1);
        File.SetLastWriteTimeUtc(path, written);

        var second = ProgramImages.Save(_images, [1, 2, 3]);

        Assert.Equal(first, second);
        Assert.Matches("^[0-9a-f]{64}\\.png$", first);
        Assert.Equal(written, File.GetLastWriteTimeUtc(path));
        Assert.Equal([path], Directory.GetFiles(_images));
    }

    [Fact]
    public void An_icon_that_cannot_be_written_gives_no_name()
    {
        // A file where the folder should be.
        File.WriteAllText(_images, "x");
        try
        {
            Assert.Null(ProgramImages.Save(_images, [1]));
        }
        finally
        {
            File.Delete(_images);
        }
    }

    [Fact]
    public void The_port_answers_on_its_own_thread_with_the_list_and_its_icons()
    {
        var log = new RecordingLog();
        var posted = new BlockingCollection<IOrchestratorMessage>();
        var apartment = ApartmentState.Unknown;
        using var port = new ProgramListPort(
            () =>
            {
                apartment = Thread.CurrentThread.GetApartmentState();
                return
                [
                    new RawProgram("Kodi", @"C:\Kodi\kodi.exe", ["-fs"], static () => [1, 2]),
                    new RawProgram("VLC", @"C:\VLC\vlc.exe", [], static () => null),
                    new RawProgram("Plex", @"C:\Plex\plex.exe", [], static () => throw new InvalidOperationException()),
                ];
            },
            static _ => true,
            _images,
            posted.Add,
            log);

        port.Read(new ReadPrograms(7));
        var answer = Assert.IsType<ProgramsRead>(Take(posted));

        Assert.Equal(ApartmentState.STA, apartment);
        Assert.Equal(7, answer.CmdId);
        Assert.Equal(["Kodi", "VLC", "Plex"], answer.Programs.Select(program => program.Name));
        Assert.Equal(
            new ProgramEntry(ProgramRules.Key(@"C:\Kodi\kodi.exe", ["-fs"]), "Kodi", @"C:\Kodi\kodi.exe", ["-fs"], ProgramRules.IconFile([1, 2])),
            answer.Programs[0]);
        Assert.Equal([ProgramRules.IconFile([1, 2]), null, null], answer.Programs.Select(program => program.Icon));
        Assert.True(File.Exists(Path.Combine(_images, answer.Programs[0].Icon!)));
        var entry = Assert.Single(log.Entries);
        Assert.Equal((LogLevel.Info, "programListRead", 3), (entry.Level, entry.Msg, (int)entry.Data!["count"]!));
        Assert.Equal(["count", "ms"], entry.Data!.Keys.Order(StringComparer.Ordinal));
    }

    [Fact]
    public void A_read_that_fails_gives_an_empty_list_and_one_warning_without_a_path()
    {
        var log = new RecordingLog();
        var posted = new BlockingCollection<IOrchestratorMessage>();
        using var port = new ProgramListPort(
            static () => throw new IOException(@"C:\Secret\path.exe"), static _ => true, _images, posted.Add, log);

        port.Read(new ReadPrograms(1));
        port.Read(new ReadPrograms(2));

        Assert.Empty(Assert.IsType<ProgramsRead>(Take(posted)).Programs);
        Assert.Empty(Assert.IsType<ProgramsRead>(Take(posted)).Programs);
        Assert.All(log.Entries, entry =>
        {
            Assert.Equal((LogLevel.Warn, "programListFailed"), (entry.Level, entry.Msg));
            Assert.DoesNotContain(entry.Data!.Values, value => value?.ToString()?.Contains("Secret", StringComparison.Ordinal) == true);
        });
        Assert.Equal(2, log.Entries.Count);
    }

    [Fact]
    public void The_arguments_of_a_link_are_split_as_windows_splits_them()
    {
        Assert.Equal(
            ["one", "two words", @"--path=C:\a b\", "say \"hi\""],
            AppsFolderReader.SplitArguments("""one "two words" "--path=C:\a b\\" "say \"hi\"" """));
        Assert.Empty(AppsFolderReader.SplitArguments("  "));
        Assert.Empty(AppsFolderReader.SplitArguments(null));
    }

    /// <summary>An item that Windows cannot describe: it has no <c>IShellItem2</c>, so the reader cannot ask for its link.</summary>
    private sealed class BrokenItem : IShellItem
    {
        public unsafe void BindToHandler(IBindCtx pbc, Guid* bhid, Guid* riid, out void* ppv) => throw new NotSupportedException();

        public void GetParent(out IShellItem ppsi) => throw new NotSupportedException();

        public unsafe void GetDisplayName(SIGDN sigdnName, PWSTR* ppszName) => throw new NotSupportedException();

        public unsafe void GetAttributes(SFGAO_FLAGS sfgaoMask, SFGAO_FLAGS* psfgaoAttribs) => throw new NotSupportedException();

        public void Compare(IShellItem psi, uint hint, out int piOrder) => throw new NotSupportedException();
    }

    private sealed class Items(params IShellItem[] items) : IEnumShellItems
    {
        private int _next;

        public unsafe void Next(uint celt, IShellItem[] rgelt, uint* pceltFetched)
        {
            *pceltFetched = _next < items.Length ? 1u : 0u;
            if (_next < items.Length)
            {
                rgelt[0] = items[_next++];
            }
        }

        public void Skip(uint celt) => throw new NotSupportedException();

        public void Reset() => throw new NotSupportedException();

        public void Clone(out IEnumShellItems ppenum) => throw new NotSupportedException();
    }

    [Fact]
    public void An_item_that_windows_cannot_describe_does_not_empty_the_list()
    {
        StaThread.Run(() =>
        {
            var good = AppsFolderReader.Item("shell:AppsFolder");

            var programs = AppsFolderReader.Programs(new Items(good, new BrokenItem(), good));

            Assert.Equal(2, programs.Count);
            Assert.All(programs, program => Assert.False(string.IsNullOrEmpty(program.Name)));
        });
    }

    // .NET gives E_OUTOFMEMORY of the shell as an OutOfMemoryException.
    [Fact]
    public void No_memory_for_a_picture_or_for_the_read_still_gives_an_answer()
    {
        var log = new RecordingLog();
        var posted = new BlockingCollection<IOrchestratorMessage>();
        var reads = 0;
        using var port = new ProgramListPort(
            () => reads++ == 0
                ? [new RawProgram("Kodi", @"C:\Kodi\kodi.exe", [], static () => throw new OutOfMemoryException())]
                : throw new OutOfMemoryException(),
            static _ => true,
            _images,
            posted.Add,
            log);

        port.Read(new ReadPrograms(1));
        port.Read(new ReadPrograms(2));

        Assert.Null(Assert.Single(Assert.IsType<ProgramsRead>(Take(posted)).Programs).Icon);
        Assert.Empty(Assert.IsType<ProgramsRead>(Take(posted)).Programs);
        Assert.Equal(["programListRead", "programListFailed"], log.Entries.Select(entry => entry.Msg));
    }

    // A read of the real Start menu of this machine. It opens no window. The messages hold no name and no path of a program.
    [Fact]
    public void The_start_menu_of_this_machine_gives_programs_with_icons()
    {
        StaThread.Run(() =>
        {
            var items = AppsFolderReader.Read();
            var listed = ProgramRules.Select(items, File.Exists);

            Assert.True(listed.Count > 0, $"no program among {items.Count} items");
            // Most links have no arguments: a link without that property is still a program.
            Assert.Contains(listed, program => program.Aumid is null && program.Args.Count == 0);
            // Ticket 2.7: the read gives the AUMID of the programs of the Store, and Windows knows an installed one. The messages hold no AUMID.
            var store = listed.FirstOrDefault(program => program.Aumid is not null);
            Assert.True(store is not null, $"no program of the Store among {items.Count} items");
            Assert.False(StoreApps.IsMissing(store.Aumid!), "an installed program of the Store counts as missing");
            var png = listed.Select(program => program.ReadIcon()).FirstOrDefault(bytes => bytes is not null);
            Assert.True(png is [0x89, 0x50, 0x4E, 0x47, ..], "no PNG icon");
            // E02-REQ-22: 256 px, two source px for each px of the scene. The width and the height stand in the header of the PNG.
            Assert.Equal((256, 256), (BinaryPrimitives.ReadInt32BigEndian(png.AsSpan(16)), BinaryPrimitives.ReadInt32BigEndian(png.AsSpan(20))));
        });
    }

    private static IOrchestratorMessage Take(BlockingCollection<IOrchestratorMessage> posted)
    {
        Assert.True(posted.TryTake(out var message, TestWait.HangGuard));
        return message;
    }
}
