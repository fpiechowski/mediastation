using System.Text.Json.Nodes;
using MediaStation.Core.Config;
using MediaStation.Core.Contracts;
using MediaStation.Core.Orchestrator;
using Microsoft.Extensions.Time.Testing;
using CoreOrchestrator = MediaStation.Core.Orchestrator.Orchestrator;
using static MediaStation.Core.Tests.OrchestratorTestSupport;

namespace MediaStation.Core.Tests;

/// <summary>Ticket 2.6: the program list, a tile of a program added and changed without a restart (E02-REQ-12, E02-REQ-15, E02-REQ-16; AD-26, AD-31).</summary>
public sealed class OrchestratorProgramsTests
{
    private const string Own = "program-0000abcd";
    private const string Exe = @"C:\Program Files\Kodi\kodi.exe";

    private static readonly string Picture = new string('a', 64) + ".png";
    private static readonly string Other = new string('b', 64) + ".png";

    private static readonly Preferences Named = new(UiLanguage.Pl, "Eliza", new WizardPreference(WizardState.Done, null));

    private sealed class Lookup : IForegroundLookup
    {
        public long ShellHwnd => 0x1111;

        public long OskHwnd => 0x7777;
    }

    /// <summary>An Orchestrator with a <c>preferences.json</c> in memory: the answer to a write is the file after the change, as the store gives it.</summary>
    private sealed class Run
    {
        private int _lists;

        public Run(JsonArray? ownApps = null, IReadOnlySet<string>? missingIcons = null, params string[] ids)
        {
            File = new JsonObject
            {
                ["language"] = "pl",
                ["userName"] = "Eliza",
                ["wizard"] = new JsonObject { ["state"] = "done" },
                ["ownApps"] = ownApps ?? [],
            };
            var preferences = PreferencesReader.Read(File, hasTechnicalFile: true).Preferences!;
            var registry = AppRegistry.Compose(
                new AppsConfig([
                    new WebApp("netflix", AppCategory.Video, "Netflix", "netflix.png", "netflix", BrowserKind.Edge, 9222),
                    new NativeApp("plex", AppCategory.Video, "Plex", Picture, @"C:\Apps\Plex\Plex.exe") { Args = ["--tv"] },
                    new NativeApp("note", AppCategory.Video, "Notatnik", "note.png", "notepad.exe"),
                ]),
                preferences.OwnApps).Registry;
            var next = new Queue<string>(ids.Length > 0 ? ids : ["program-00000001", "program-00000002"]);
            Orchestrator = new CoreOrchestrator(
                new LoadedConfig(registry, new InputConfig([], []), new Settings())
                {
                    Preferences = preferences,
                    MissingIcons = missingIcons ?? new HashSet<string>(),
                },
                new FakeTimeProvider(T0),
                new Lookup(),
                windowsLanguage: "pl-PL",
                newProgramId: next.Dequeue);
            Started = Orchestrator.Handle(new OrchestratorStarted());
        }

        public CoreOrchestrator Orchestrator { get; }

        public OrchestratorResult Started { get; }

        public JsonObject File { get; private set; }

        public OrchestratorResult Handle(IOrchestratorMessage message) => Orchestrator.Handle(message);

        public OrchestratorResult Change(SettingChange change, string changeId = "s1") => Handle(new ChangeSetting(changeId, change));

        /// <summary>A request for the list and the answer of the port with <paramref name="programs"/>.</summary>
        public ShellPrograms List(params ProgramEntry[] programs)
        {
            _lists++;
            var read = Assert.Single(Handle(new RequestPrograms()).Commands.OfType<ReadPrograms>());
            return Handle(new ProgramsRead(read.CmdId) { Programs = programs }).Programs!;
        }

        /// <summary>The answer of the store to the one write of <paramref name="step"/>.</summary>
        public OrchestratorResult Stored(OrchestratorResult step)
        {
            var write = Write(step);
            File = SettingsReducer.Apply(File, write.Change);
            return Handle(new PreferencesChanged(write.CmdId, PreferencesReader.Read(File, hasTechnicalFile: true).Preferences!));
        }
    }

    private static ApplyPreferenceChange Write(OrchestratorResult step) => Assert.Single(step.Commands.OfType<ApplyPreferenceChange>());

    private static ProgramEntry Program(string key, string name, string exe = Exe, string[]? args = null, string? icon = null) =>
        new(key, name, exe, args ?? [], icon);

    private static JsonArray OwnEntry(string id = Own, string title = "Kodi", string exe = Exe, string? icon = null, params string[] args)
    {
        var entry = new JsonObject
        {
            ["id"] = id,
            ["type"] = "native",
            ["category"] = "video",
            ["title"] = title,
            ["program"] = new JsonObject { ["exe"] = exe, ["args"] = new JsonArray([.. args.Select(arg => (JsonNode)arg)]) },
        };
        if (icon is not null)
        {
            entry["icon"] = icon;
        }

        return [entry];
    }

    private static void AssertError(OrchestratorResult result, SettingErrorCode error)
    {
        var answer = Assert.Single(result.SettingResults);
        Assert.Equal((false, error), (answer.Ok, answer.ErrorCode!.Value));
    }

    // ── the list (E02-REQ-15) ─────────────────────────────────────────────────

    [Fact]
    public void A_second_request_during_a_read_gets_the_answer_of_that_read()
    {
        var run = new Run();

        var read = Assert.Single(run.Handle(new RequestPrograms()).Commands.OfType<ReadPrograms>());

        Assert.Empty(run.Handle(new RequestPrograms()).Commands);
        Assert.Null(run.Handle(new ProgramsRead(read.CmdId + 100)).Programs);
        Assert.NotNull(run.Handle(new ProgramsRead(read.CmdId)).Programs);
        Assert.Null(run.Handle(new ProgramsRead(read.CmdId)).Programs);
        Assert.Single(run.Handle(new RequestPrograms()).Commands.OfType<ReadPrograms>());
    }

    [Fact]
    public void A_config_error_screen_reads_no_list()
    {
        var orchestrator = new CoreOrchestrator(
            new LoadedConfig(new AppsConfig([]), new InputConfig([], []), new Settings()),
            new FakeTimeProvider(T0),
            configErrors: [new ConfigError("apps.json", "$", "bad")]);
        orchestrator.Handle(new OrchestratorStarted());

        Assert.Empty(orchestrator.Handle(new RequestPrograms()).Commands);
    }

    [Theory]
    [InlineData("pl", new[] { "Czat", "Ćma", "Lato", "łuk", "Zoom", "Żabka" })]
    [InlineData("en", new[] { "Ćma", "Czat", "Lato", "łuk", "Żabka", "Zoom" })]
    public void The_list_has_the_order_of_the_language_of_the_texts(string language, string[] expected)
    {
        var run = new Run();
        if (language == "en")
        {
            run.Stored(run.Change(new SetLanguageChoice(UiLanguage.En)));
        }

        var list = run.List([.. new[] { "Żabka", "Zoom", "łuk", "Lato", "Ćma", "Czat" }.Select(name => Program(name, name))]);

        Assert.Equal(expected, list.Programs.Select(program => program.Name));
    }

    [Fact]
    public void Equal_names_have_the_order_of_their_keys()
    {
        var run = new Run();

        var list = run.List(Program("b", "kodi"), Program("a", "Kodi"));

        Assert.Equal(["a", "b"], list.Programs.Select(program => program.ProgramKey));
    }

    [Fact]
    public void The_tile_of_a_program_is_the_one_with_the_same_exe_and_args()
    {
        var run = new Run(OwnEntry(args: "--tv"));

        var list = run.List(
            Program("own", "1", args: ["--tv"]),
            Program("case", "2", exe: @"c:/program files/KODI/Kodi.EXE", args: ["--tv"]),
            Program("config", "3", exe: @"C:\Apps\Plex\Plex.exe", args: ["--tv"]),
            Program("args", "4", args: ["--TV"]),
            Program("bare", "5", exe: @"C:\Windows\System32\notepad.exe"));

        Assert.Equal([Own, Own, "plex", null, null], list.Programs.Select(program => program.TileAppId));
    }

    [Fact]
    public void A_hidden_tile_is_the_tile_of_its_program()
    {
        var run = new Run(OwnEntry());
        run.Stored(run.Change(new SetTileHidden(Own, true)));

        var list = run.List(Program("k", "Kodi"));

        Assert.Equal(Own, Assert.Single(list.Programs).TileAppId);
    }

    [Fact]
    public void The_first_tile_in_the_effective_order_wins()
    {
        var run = new Run(OwnEntry(exe: @"C:\Apps\Plex\Plex.exe", args: "--tv"));
        var program = Program("p", "Plex", exe: @"C:\Apps\Plex\Plex.exe", args: ["--tv"]);
        Assert.Equal("plex", Assert.Single(run.List(program).Programs).TileAppId);

        run.Stored(run.Change(new SetTileOrder(AppCategory.Video, [Own, "netflix", "plex", "note"])));

        Assert.Equal(Own, Assert.Single(run.List(program).Programs).TileAppId);
    }

    [Fact]
    public void A_path_with_spaces_or_quotes_around_it_is_the_same_program()
    {
        var run = new Run(OwnEntry(exe: $" \"{Exe}\" "));

        var list = run.List(Program("k", "Kodi"));

        Assert.Equal(Own, Assert.Single(list.Programs).TileAppId);
    }

    [Fact]
    public void A_failed_read_gives_an_empty_list_and_forgets_the_keys()
    {
        var run = new Run();
        run.List(Program("k", "Kodi"));

        var list = run.List();

        Assert.Empty(list.Programs);
        AssertError(run.Change(new AddProgram("k")), SettingErrorCode.UnknownProgram);
    }

    // ── add (E02-REQ-16) ──────────────────────────────────────────────────────

    [Fact]
    public void A_program_is_written_and_then_known_to_the_hosts_and_the_screens()
    {
        var run = new Run();
        run.List(Program("k", "Kodi", args: ["--fs", "two words"], icon: Picture));

        var step = run.Change(new AddProgram("k"));

        Assert.Equal(
            new OwnProgramPreference("program-00000001", AppCategory.Video, "Kodi", Exe, ["--fs", "two words"], Picture),
            Write(step).Change);
        Assert.Single(step.Commands);
        Assert.Empty(step.SettingResults);
        Assert.Null(step.Snapshot);

        var stored = run.Stored(step);

        var registry = Assert.IsType<SetAppRegistry>(stored.Commands[0]);
        var entry = Assert.IsType<NativeApp>(registry.Entries[^1]);
        Assert.Equal(new NativeApp("program-00000001", AppCategory.Video, "Kodi", Picture, Exe) { Args = ["--fs", "two words"] }, entry);
        var app = stored.Snapshot!.Apps[^1];
        Assert.Equal(("program-00000001", AppType.Native, "Kodi", new ImageRef(ImageHost.Images, Picture)), (app.AppId, app.Type, app.Title, app.Icon));
        var tile = stored.Settings!.Tiles.Single(tile => tile.AppId == "program-00000001");
        Assert.Equal((SettingsTileKind.Program, "Kodi", false), (tile.Kind, tile.ProgramName, tile.Hidden));
        Assert.True(tile.Own);
        Assert.All(stored.Settings.Tiles.Where(tile => tile.AppId != "program-00000001"), tile => Assert.Null(tile.ProgramName));
        var answer = Assert.Single(stored.SettingResults);
        Assert.Equal(("s1", true, "program-00000001"), (answer.ChangeId, answer.Ok, answer.Args!["appId"]));
        Assert.Contains(run.Handle(new LaunchApp("program-00000001")).Commands, command => command is StartApp { AppId: "program-00000001" });
    }

    [Fact]
    public void A_taken_id_is_not_used_again()
    {
        var run = new Run(OwnEntry(), ids: [Own, "program-00000009"]);
        run.List(Program("k", "Kodi 2", args: ["--x"]));

        var step = run.Change(new AddProgram("k"));

        Assert.Equal("program-00000009", Assert.IsType<OwnProgramPreference>(Write(step).Change).AppId);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void A_key_that_is_not_in_the_list_is_refused_without_a_write(bool add)
    {
        var run = new Run(OwnEntry());
        run.List(Program("k", "Kodi"));

        var result = run.Change(add ? new AddProgram("gone") : new SetProgram(Own, "gone"));

        Assert.Empty(result.Commands);
        AssertError(result, SettingErrorCode.UnknownProgram);
    }

    [Fact]
    public void A_failed_write_adds_no_tile()
    {
        var run = new Run();
        run.List(Program("k", "Kodi"));
        var step = run.Change(new AddProgram("k"));

        var failed = run.Handle(new CommandFailed(Write(step).CmdId, ErrorCode.PreferencesWriteFailed));

        Assert.Empty(failed.Commands.OfType<SetAppRegistry>());
        var answer = Assert.Single(failed.SettingResults);
        Assert.Equal((false, SettingErrorCode.PreferencesWriteFailed), (answer.Ok, answer.ErrorCode!.Value));
        Assert.Null(answer.Args);
    }

    // ── change (E02-REQ-12) ───────────────────────────────────────────────────

    [Fact]
    public void A_new_program_of_a_running_tile_is_written_once_and_the_window_stays()
    {
        var run = new Run(OwnEntry(icon: Picture));
        run.List(Program("v", "VLC", exe: @"C:\Apps\VLC\vlc.exe", args: ["-f"], icon: Other));
        var start = Assert.Single(run.Handle(new LaunchApp(Own)).Commands.OfType<StartApp>());
        run.Handle(new CommandCompleted(start.CmdId));

        var step = run.Change(new SetProgram(Own, "v"));

        Assert.Equal(new ProgramPreference(Own, "VLC", @"C:\Apps\VLC\vlc.exe", ["-f"], Other), Write(step).Change);
        // The write is the only command: nothing stops the running program.
        Assert.Single(step.Commands);
        var stored = run.Stored(step);

        Assert.Empty(stored.Commands.OfType<StopApp>());
        var entry = Assert.IsType<SetAppRegistry>(stored.Commands[0]).Entries.OfType<NativeApp>().Single(app => app.Id == Own);
        Assert.Equal((@"C:\Apps\VLC\vlc.exe", "VLC", Other), (entry.Exe, entry.Title, entry.Icon));
        var app = stored.Snapshot!.Apps.Single(app => app.AppId == Own);
        Assert.Equal(("VLC", new ImageRef(ImageHost.Images, Other)), (app.Title, app.Icon));
        Assert.Equal("VLC", stored.Settings!.Tiles.Single(tile => tile.AppId == Own).ProgramName);
        Assert.True(Assert.Single(stored.SettingResults).Ok);
        var written = run.File["ownApps"]![0]!.AsObject();
        Assert.Equal(("VLC", Other), ((string)written["title"]!, (string)written["icon"]!));
    }

    [Fact]
    public void A_new_program_without_a_picture_takes_the_old_picture_away()
    {
        var run = new Run(OwnEntry(icon: Picture));
        run.List(Program("v", "VLC", exe: @"C:\Apps\VLC\vlc.exe"));

        var stored = run.Stored(run.Change(new SetProgram(Own, "v")));

        Assert.Null(stored.Snapshot!.Apps.Single(app => app.AppId == Own).Icon);
    }

    [Fact]
    public void The_program_that_the_tile_has_is_not_written_again()
    {
        var run = new Run(OwnEntry(args: "--tv"));
        run.List(Program("k", "Kodi", args: ["--tv"]));

        var result = run.Change(new SetProgram(Own, "k"));

        Assert.Empty(result.Commands);
        Assert.True(Assert.Single(result.SettingResults).Ok);
    }

    [Fact]
    public void While_a_new_program_is_written_the_old_one_is_written_again()
    {
        var run = new Run(OwnEntry());
        run.List(Program("k", "Kodi"), Program("v", "VLC", exe: @"C:\Apps\VLC\vlc.exe"));
        run.Change(new SetProgram(Own, "v"));

        var second = run.Change(new SetProgram(Own, "k"), "s2");

        Assert.Equal(new ProgramPreference(Own, "Kodi", Exe, [], null), Write(second).Change);
        Assert.Empty(second.SettingResults);
    }

    // A person removed the entry from the file while the app runs: nothing was saved.
    [Theory]
    [InlineData(true, SettingErrorCode.PreferencesWriteFailed)]
    [InlineData(false, SettingErrorCode.UnknownTile)]
    public void A_write_that_the_file_does_not_hold_is_no_success(bool add, SettingErrorCode error)
    {
        var run = new Run(OwnEntry());
        run.List(Program("v", "VLC", exe: @"C:\Apps\VLC\vlc.exe"));
        var step = run.Change(add ? new AddProgram("v") : new SetProgram(Own, "v"));
        var file = (JsonObject)run.File.DeepClone();
        file["ownApps"] = new JsonArray();

        var result = run.Handle(new PreferencesChanged(Write(step).CmdId, PreferencesReader.Read(file, hasTechnicalFile: true).Preferences!));

        AssertError(result, error);
        Assert.Null(result.SettingResults[0].Args);
    }

    [Fact]
    public void A_program_tile_moves_to_another_tab()
    {
        var run = new Run(OwnEntry());

        var stored = run.Stored(run.Change(new SetTileCategory(Own, AppCategory.Game)));

        Assert.Equal(AppCategory.Game, stored.Snapshot!.Apps.Single(app => app.AppId == Own).Category);
        Assert.Equal(AppCategory.Game, stored.Settings!.Tiles.Single(tile => tile.AppId == Own).Category);
    }

    [Fact]
    public void The_name_of_the_user_does_not_change_the_name_of_the_program()
    {
        var run = new Run(OwnEntry());
        run.File["tiles"] = new JsonObject { [Own] = new JsonObject { ["title"] = "Moje kino" } };

        var stored = run.Stored(run.Change(new SetTileHidden(Own, true)));

        var tile = stored.Settings!.Tiles.Single(tile => tile.AppId == Own);
        Assert.Equal(("Moje kino", "Kodi"), (tile.Title, tile.ProgramName));
    }

    [Theory]
    [InlineData("plex")]
    [InlineData("netflix")]
    [InlineData("program-ffffffff")]
    [InlineData("site-0000abcd")]
    public void Only_an_own_program_can_get_another_program(string appId)
    {
        var own = OwnEntry();
        own.Add((JsonNode)new JsonObject { ["id"] = "site-0000abcd", ["type"] = "website", ["category"] = "video", ["title"] = "Kino", ["url"] = "https://kino.example/" });
        var run = new Run(own);
        run.List(Program("k", "Kodi"));

        var result = run.Change(new SetProgram(appId, "k"));

        Assert.Empty(result.Commands);
        AssertError(result, SettingErrorCode.UnknownTile);
    }

    [Fact]
    public void A_tile_on_its_way_out_gets_no_program()
    {
        var run = new Run(OwnEntry());
        run.List(Program("v", "VLC", exe: @"C:\Apps\VLC\vlc.exe"));
        run.Change(new RemoveTile(Own), "r1");

        AssertError(run.Change(new SetProgram(Own, "v")), SettingErrorCode.UnknownTile);
    }

    [Fact]
    public void A_removed_program_tile_leaves_no_profile_to_remove()
    {
        var run = new Run(OwnEntry(icon: Picture));

        var stored = run.Stored(run.Change(new RemoveTile(Own)));

        Assert.DoesNotContain(stored.Snapshot!.Apps, app => app.AppId == Own);
        Assert.Empty(run.File["ownApps"]!.AsArray());
        Assert.Null(run.File["removedProfiles"]);
    }

    // ── programs of the Store (ticket 2.7, E02-REQ-17) ────────────────────────

    private const string Aumid = "Contoso.App_0123456789abc!App";

    private static ProgramEntry StoreProgram(string key, string name, string aumid = Aumid, string? icon = null) =>
        new(key, name, string.Empty, [], icon) { Aumid = aumid };

    private static JsonArray StoreEntry(string aumid = Aumid, string title = "Contoso") =>
    [
        new JsonObject
        {
            ["id"] = Own,
            ["type"] = "native",
            ["category"] = "video",
            ["title"] = title,
            ["program"] = new JsonObject { ["aumid"] = aumid },
        },
    ];

    [Fact]
    public void A_program_of_the_Store_is_written_as_its_aumid_and_starts_as_a_program()
    {
        var run = new Run();
        run.List(StoreProgram("s", "Contoso", icon: Picture));

        var step = run.Change(new AddProgram("s"));
        var stored = run.Stored(step);

        Assert.Equal(
            new OwnProgramPreference("program-00000001", AppCategory.Video, "Contoso", string.Empty, [], Picture) { Aumid = Aumid },
            Write(step).Change);
        var written = Assert.Single(run.File["ownApps"]!.AsArray())!.AsObject();
        Assert.Equal("native", (string)written["type"]!);
        Assert.True(JsonNode.DeepEquals(new JsonObject { ["aumid"] = Aumid }, written["program"]), written.ToJsonString());
        var entry = Assert.IsType<StoreApp>(Assert.IsType<SetAppRegistry>(stored.Commands[0]).Entries[^1]);
        Assert.Equal(Aumid, entry.Aumid);
        var tile = stored.Settings!.Tiles.Single(tile => tile.AppId == "program-00000001");
        Assert.Equal((SettingsTileKind.Program, "Contoso"), (tile.Kind, tile.ProgramName));
        Assert.Equal("program-00000001", Assert.Single(stored.SettingResults).Args!["appId"]);
        Assert.Contains(run.Handle(new LaunchApp("program-00000001")).Commands, command => command is StartApp { AppId: "program-00000001" });
    }

    [Fact]
    public void A_tile_goes_from_a_program_file_to_a_program_of_the_Store_and_back()
    {
        var run = new Run(OwnEntry(icon: Picture));
        run.List(StoreProgram("s", "Contoso", icon: Other), Program("v", "VLC", exe: @"C:\Apps\VLC\vlc.exe", icon: Picture));

        var store = run.Stored(run.Change(new SetProgram(Own, "s")));

        Assert.True(Assert.Single(store.SettingResults).Ok);
        var written = run.File["ownApps"]![0]!.AsObject();
        Assert.True(JsonNode.DeepEquals(new JsonObject { ["aumid"] = Aumid }, written["program"]), written.ToJsonString());
        Assert.Equal(("Contoso", Other), ((string)written["title"]!, (string)written["icon"]!));
        Assert.IsType<StoreApp>(Assert.IsType<SetAppRegistry>(store.Commands[0]).Entries[^1]);

        var file = run.Stored(run.Change(new SetProgram(Own, "v"), "s2"));

        Assert.True(Assert.Single(file.SettingResults).Ok);
        var back = run.File["ownApps"]![0]!.AsObject();
        var expected = new JsonObject { ["exe"] = @"C:\Apps\VLC\vlc.exe", ["args"] = new JsonArray() };
        Assert.True(JsonNode.DeepEquals(expected, back["program"]), back.ToJsonString());
        Assert.IsNotType<StoreApp>(Assert.IsType<SetAppRegistry>(file.Commands[0]).Entries[^1]);
    }

    [Fact]
    public void Another_program_of_the_Store_for_a_tile_reaches_the_hosts()
    {
        const string Other = "Contoso.Other_0123456789abc!App";
        var run = new Run(StoreEntry());
        run.List(StoreProgram("o", "Contoso", Other));

        var stored = run.Stored(run.Change(new SetProgram(Own, "o")));

        Assert.True(Assert.Single(stored.SettingResults).Ok);
        var entries = Assert.IsType<SetAppRegistry>(stored.Commands[0]).Entries;
        Assert.Equal(Other, Assert.IsType<StoreApp>(entries[^1]).Aumid);
    }

    [Fact]
    public void The_program_of_the_Store_that_the_tile_has_is_not_written_again_in_any_case_of_letters()
    {
        var run = new Run(StoreEntry());
        run.List(StoreProgram("s", "Contoso", Aumid.ToUpperInvariant()));

        var result = run.Change(new SetProgram(Own, "s"));

        Assert.Empty(result.Commands);
        Assert.True(Assert.Single(result.SettingResults).Ok);
    }

    [Fact]
    public void A_program_of_the_Store_is_of_the_tile_with_its_aumid_and_never_of_a_program_file()
    {
        var run = new Run(StoreEntry(Aumid.ToUpperInvariant()));

        var list = run.List(
            StoreProgram("s", "Contoso"),
            StoreProgram("o", "Other", "Contoso.Other_0123456789abc!App"),
            Program("k", "Kodi"));

        var tiles = list.Programs.ToDictionary(program => program.Name, program => program.TileAppId);
        Assert.Equal(Own, tiles["Contoso"]);
        Assert.Null(tiles["Other"]);
        Assert.Null(tiles["Kodi"]);
        // A tile with an exe, also one of apps.json, never has a program of the Store.
        Assert.Null(Assert.Single(new Run(OwnEntry()).List(StoreProgram("s", "Contoso")).Programs).TileAppId);
    }

    // ── pictures (E02-REQ-16) ─────────────────────────────────────────────────

    [Fact]
    public void The_source_of_an_entry_gives_the_host_of_its_picture()
    {
        var run = new Run(OwnEntry(icon: Picture));

        var icons = run.Started.Snapshot!.Apps.ToDictionary(app => app.AppId, app => app.Icon);

        Assert.Equal(new ImageRef(ImageHost.Icons, Picture), icons["plex"]);
        Assert.Equal(new ImageRef(ImageHost.Images, Picture), icons[Own]);
        Assert.Equal(new ImageRef(ImageHost.Images, Picture), Assert.Single(run.List(Program("k", "Kodi", icon: Picture)).Programs).Icon);
    }

    [Fact]
    public void Another_program_of_the_Store_with_the_same_picture_brings_a_missing_picture_back()
    {
        var own = StoreEntry();
        own[0]!["icon"] = Picture;
        var run = new Run(own, missingIcons: new HashSet<string> { Own });
        Assert.Null(run.Started.Snapshot!.Apps.Single(app => app.AppId == Own).Icon);
        run.List(StoreProgram("o", "Contoso", "Contoso.Other_0123456789abc!App", Picture));

        var stored = run.Stored(run.Change(new SetProgram(Own, "o")));

        Assert.Equal(new ImageRef(ImageHost.Images, Picture), stored.Snapshot!.Apps.Single(app => app.AppId == Own).Icon);
    }

    [Fact]
    public void A_missing_picture_does_not_come_back_with_a_write_of_another_tile()
    {
        var run = new Run(OwnEntry(icon: Picture), missingIcons: new HashSet<string> { Own });
        Assert.Null(run.Started.Snapshot!.Apps.Single(app => app.AppId == Own).Icon);
        run.List(Program("v", "VLC", exe: @"C:\Apps\VLC\vlc.exe"));

        var stored = run.Stored(run.Change(new AddProgram("v")));

        Assert.Null(stored.Snapshot!.Apps.Single(app => app.AppId == Own).Icon);
    }
}
