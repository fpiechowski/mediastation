using System.Diagnostics;
using System.IO;
using MediaStation.App.Supervise;
using MediaStation.Core.Supervise;

namespace MediaStation.App.Tests;

/// <summary>
/// The guard of the cleanup on a real disk and a real process (AD-17, ticket 11.12): the adapter lists plain folders, names the folders a live process runs from,
/// deletes only a version folder directly in its install root, and writes the list of rejected versions atomically. Every test works in its own temporary folder.
/// </summary>
public sealed class VersionFolderStoreTests : IDisposable
{
    private readonly string _tmp = Path.Combine(Path.GetTempPath(), "ms-version-store-" + Guid.NewGuid().ToString("N"));

    public VersionFolderStoreTests() => Directory.CreateDirectory(_tmp);

    public void Dispose()
    {
        try
        {
            Directory.Delete(_tmp, recursive: true);
        }
        catch (IOException)
        {
            // A process that has just ended may hold the folder for a moment; the temporary folder is not a test result.
        }
    }

    private string Root => Path.Combine(_tmp, "install");

    private string Make(string name)
    {
        var dir = Path.Combine(Root, name);
        Directory.CreateDirectory(dir);
        File.WriteAllText(Path.Combine(dir, "marker.txt"), "x");
        return dir;
    }

    private static VersionFolderStore StoreWith(string? root, params KeyValuePair<int, string>[] processes) =>
        new(root, () => processes, () => []);

    // The time of the newest write in config\ (AD-17, ticket 14.4, DW-376).

    [Fact]
    public void ConfigFolderStamp_of_a_missing_folder_is_null()
    {
        Assert.Null(new ConfigFolderStamp(Path.Combine(_tmp, "config")).LatestWrite());
    }

    [Fact]
    public void ConfigFolderStamp_of_an_empty_folder_is_null()
    {
        var config = Path.Combine(_tmp, "config");
        Directory.CreateDirectory(config);

        Assert.Null(new ConfigFolderStamp(config).LatestWrite());
    }

    [Fact]
    public void ConfigFolderStamp_is_the_newest_write_of_the_technical_files_and_ignores_every_other_file()
    {
        var config = Path.Combine(_tmp, "config");
        Directory.CreateDirectory(Path.Combine(config, "sub"));
        var older = new DateTime(2026, 11, 1, 10, 0, 0, DateTimeKind.Utc);
        var newer = new DateTime(2026, 11, 20, 12, 30, 0, DateTimeKind.Utc);
        var newest = new DateTime(2026, 12, 25, 0, 0, 0, DateTimeKind.Utc);
        PutConfigFile(config, "apps.json", written: older, created: older);
        PutConfigFile(config, "settings.json", written: newer, created: older);
        PutConfigFile(Path.Combine(config, "sub"), "deep.json", written: newest, created: newest);
        foreach (var other in (string[])["preferences.json", "preferences.json.tmp", "preferences.json.bak"])
        {
            PutConfigFile(config, other, written: newest, created: newest);
        }

        PutConfigFile(Path.Combine(config, "last-good"), "apps.json", written: newest, created: newest);
        Directory.SetLastWriteTimeUtc(config, newest);

        var stamp = new ConfigFolderStamp(config).LatestWrite();

        Assert.Equal(new DateTimeOffset(newer), stamp);
        Assert.Equal(TimeSpan.Zero, stamp!.Value.Offset);
    }

    // DW-376 follow-up (ticket 14.15, retro B3): a file copied from another computer keeps its old write time, so the stamp also reads the creation time of the files. Since AD-24 (ticket 1.1) only the three technical files count, not the folder.

    private static readonly DateTime StampOld = new(2026, 11, 1, 10, 0, 0, DateTimeKind.Utc);
    private static readonly DateTime StampRejectedAt = new(2026, 11, 20, 12, 0, 0, DateTimeKind.Utc);
    private static readonly DateTime StampNew = new(2026, 11, 25, 9, 30, 0, DateTimeKind.Utc);

    private static void PutConfigFile(string directory, string name, DateTime written, DateTime created)
    {
        Directory.CreateDirectory(directory);
        var path = Path.Combine(directory, name);
        File.WriteAllText(path, "{}");
        File.SetCreationTimeUtc(path, created);
        File.SetLastWriteTimeUtc(path, written);
    }

    private static ClearedList ClearConfigErrors(DateTimeOffset? stamp) =>
        RejectedVersions.ClearOnReady([new RejectedVersion("1.2.4", new DateTimeOffset(StampRejectedAt), RejectedVersions.ConfigErrors, 1)], "1.2.3", stamp);

    [Fact]
    public void A_file_copied_with_an_old_write_time_and_a_new_creation_time_changes_the_stamp_and_clears_the_config_errors_entry()
    {
        var config = Path.Combine(_tmp, "config");
        PutConfigFile(config, "apps.json", written: StampOld, created: StampNew);
        Directory.SetLastWriteTimeUtc(config, StampOld);

        var stamp = new ConfigFolderStamp(config).LatestWrite();

        Assert.Equal(new DateTimeOffset(StampNew), stamp);
        var cleared = ClearConfigErrors(stamp);
        Assert.Empty(cleared.Kept);
        var removed = Assert.Single(cleared.Removed);
        Assert.Equal(RejectedVersions.ConfigChanged, removed.Reason);
    }

    [Fact]
    public void A_new_write_time_of_the_folder_does_not_change_the_stamp()
    {
        var config = Path.Combine(_tmp, "config");
        PutConfigFile(config, "apps.json", written: StampOld, created: StampOld);
        Directory.SetLastWriteTimeUtc(config, StampNew);

        var stamp = new ConfigFolderStamp(config).LatestWrite();

        Assert.Equal(new DateTimeOffset(StampOld), stamp);
        Assert.Empty(ClearConfigErrors(stamp).Removed);
    }

    [Fact]
    public void A_file_edited_in_place_changes_the_stamp_through_its_write_time()
    {
        var config = Path.Combine(_tmp, "config");
        PutConfigFile(config, "apps.json", written: StampNew, created: StampOld);
        Directory.SetLastWriteTimeUtc(config, StampOld);

        var stamp = new ConfigFolderStamp(config).LatestWrite();

        Assert.Equal(new DateTimeOffset(StampNew), stamp);
        var removed = Assert.Single(ClearConfigErrors(stamp).Removed);
        Assert.Equal(RejectedVersions.ConfigChanged, removed.Reason);
    }

    [Fact]
    public void A_config_folder_that_did_not_change_has_the_same_stamp_twice_and_keeps_the_config_errors_entry()
    {
        var config = Path.Combine(_tmp, "config");
        PutConfigFile(config, "apps.json", written: StampOld, created: StampOld);
        PutConfigFile(config, "settings.json", written: StampOld, created: StampOld);
        Directory.SetLastWriteTimeUtc(config, StampOld);
        var stamper = new ConfigFolderStamp(config);

        var first = stamper.LatestWrite();
        var second = stamper.LatestWrite();

        Assert.Equal(new DateTimeOffset(StampOld), first);
        Assert.Equal(first, second);
        var cleared = ClearConfigErrors(second);
        Assert.Single(cleared.Kept);
        Assert.Empty(cleared.Removed);
    }

    [Fact]
    public void A_new_write_time_of_the_folder_without_any_file_is_not_a_stamp()
    {
        var config = Path.Combine(_tmp, "config");
        Directory.CreateDirectory(Path.Combine(config, "sub"));
        PutConfigFile(Path.Combine(config, "sub"), "deep.json", written: StampNew, created: StampNew);
        Directory.SetLastWriteTimeUtc(config, StampNew);

        Assert.Null(new ConfigFolderStamp(config).LatestWrite());
    }

    [Fact]
    public void Delete_removes_only_the_named_folder_with_its_content()
    {
        var old = Make("0.9.0");
        Directory.CreateDirectory(Path.Combine(old, "sub"));
        File.WriteAllText(Path.Combine(old, "sub", "deep.txt"), "y");
        var current = Make("1.0.0");
        File.WriteAllText(Path.Combine(Root, "install.json"), "{}");

        StoreWith(Root).Delete(old);

        Assert.False(Directory.Exists(old));
        Assert.True(Directory.Exists(current));
        Assert.True(File.Exists(Path.Combine(current, "marker.txt")));
        Assert.True(File.Exists(Path.Combine(Root, "install.json")));
    }

    [Fact]
    public void Delete_of_a_folder_that_is_already_gone_does_nothing()
    {
        Directory.CreateDirectory(Root);

        StoreWith(Root).Delete(Path.Combine(Root, "0.9.0"));
    }

    [Theory]
    [InlineData(@"..\outside")]
    [InlineData(@"0.9.0\nested")]
    [InlineData("backup")]
    [InlineData(".0.9.0.partial-1")]
    public void Delete_refuses_a_folder_that_is_not_a_version_name_directly_in_the_install_root(string relative)
    {
        Make("0.9.0");
        var outside = Path.Combine(_tmp, "outside");
        Directory.CreateDirectory(outside);
        Directory.CreateDirectory(Path.Combine(Root, "backup"));
        Directory.CreateDirectory(Path.Combine(Root, ".0.9.0.partial-1"));
        Directory.CreateDirectory(Path.Combine(Root, "0.9.0", "nested"));

        Assert.Throws<InvalidOperationException>(() => StoreWith(Root).Delete(Path.Combine(Root, relative)));

        Assert.True(Directory.Exists(outside));
        Assert.True(Directory.Exists(Path.Combine(Root, "backup")));
        Assert.True(Directory.Exists(Path.Combine(Root, "0.9.0", "nested")));
    }

    [Fact]
    public void Delete_refuses_the_install_root_itself_a_folder_of_another_root_and_any_folder_without_an_install_root()
    {
        var other = Path.Combine(_tmp, "other", "0.9.0");
        Directory.CreateDirectory(other);
        Make("0.9.0");

        Assert.Throws<InvalidOperationException>(() => StoreWith(Root).Delete(Root));
        Assert.Throws<InvalidOperationException>(() => StoreWith(Root).Delete(other));
        Assert.Throws<InvalidOperationException>(() => StoreWith(null).Delete(Path.Combine(Root, "0.9.0")));

        Assert.True(Directory.Exists(Root));
        Assert.True(Directory.Exists(other));
        Assert.True(Directory.Exists(Path.Combine(Root, "0.9.0")));
    }

    [Fact]
    public void A_root_with_a_trailing_separator_and_slashes_still_matches_the_folder()
    {
        var old = Make("0.9.0");

        StoreWith(Root + "/").Delete(old.Replace('\\', '/'));

        Assert.False(Directory.Exists(old));
    }

    [Fact]
    public void A_junction_is_neither_listed_nor_deleted_and_its_target_stays()
    {
        var target = Path.Combine(_tmp, "target");
        Directory.CreateDirectory(target);
        File.WriteAllText(Path.Combine(target, "keep.txt"), "z");
        Make("1.0.0");
        var link = Path.Combine(Root, "0.9.0");
        CreateJunction(link, target);

        var store = StoreWith(Root);

        Assert.Equal(["1.0.0"], store.List(Root));
        Assert.Throws<InvalidOperationException>(() => store.Delete(link));
        Assert.True(File.Exists(Path.Combine(target, "keep.txt")));
        Assert.True(Directory.Exists(link));

        // A recursive delete of the temporary folder would trip over the junction: remove the link itself first (the target stays).
        Directory.Delete(link, recursive: false);
        Assert.True(File.Exists(Path.Combine(target, "keep.txt")));
    }

    [Fact]
    public void List_gives_the_names_of_the_folders_only_and_an_absent_root_gives_none()
    {
        Make("0.9.0");
        Make("1.0.0");
        Directory.CreateDirectory(Path.Combine(Root, ".1.0.1.partial-ab"));
        File.WriteAllText(Path.Combine(Root, "install.json"), "{}");

        var names = StoreWith(Root).List(Root);

        Assert.Equal([".1.0.1.partial-ab", "0.9.0", "1.0.0"], names.OrderBy(name => name, StringComparer.Ordinal));
        Assert.Empty(StoreWith(Root).List(Path.Combine(_tmp, "absent")));
    }

    [Fact]
    public void Busy_names_the_version_folders_that_hold_the_image_of_a_live_process_and_nothing_else()
    {
        Make("0.9.0");
        var store = StoreWith(
            Root,
            new KeyValuePair<int, string>(10, Path.Combine(Root, "0.9.0", "MediaStation.exe")),
            new KeyValuePair<int, string>(11, Path.Combine(Root, "0.9.0", "tools", "helper.exe").ToUpperInvariant()),
            new KeyValuePair<int, string>(12, Path.Combine(Root, "1.0.0-rc.1", "MediaStation.exe")),
            new KeyValuePair<int, string>(13, Path.Combine(Root, "backup", "MediaStation.exe")),
            new KeyValuePair<int, string>(14, Path.Combine(_tmp, "install2", "0.8.0", "MediaStation.exe")),
            new KeyValuePair<int, string>(15, Path.Combine(Root, "MediaStation.exe")));

        var busy = store.Busy(Root);

        Assert.Equal(["0.9.0", "1.0.0-rc.1"], busy.Versions.OrderBy(name => name, StringComparer.OrdinalIgnoreCase));
        Assert.False(busy.PathsUnknown);
    }

    [Fact]
    public void A_media_station_process_without_a_path_makes_the_answer_unknown()
    {
        var store = new VersionFolderStore(
            Root,
            () => [new KeyValuePair<int, string>(10, Path.Combine(Root, "0.9.0", "MediaStation.exe"))],
            () => [10, 99]);

        Assert.True(store.Busy(Root).PathsUnknown);
    }

    [Fact]
    public void A_media_station_process_with_a_path_does_not_make_the_answer_unknown()
    {
        var store = new VersionFolderStore(
            Root,
            () => [new KeyValuePair<int, string>(10, Path.Combine(Root, "0.9.0", "MediaStation.exe"))],
            () => [10]);

        Assert.False(store.Busy(Root).PathsUnknown);
    }

    [Fact]
    public void A_real_process_that_runs_from_a_version_folder_makes_that_folder_busy_and_the_others_not()
    {
        var busyDir = Make("1.0.0");
        var freeDir = Make("0.9.0");
        var exe = Path.Combine(busyDir, "ping.exe");
        File.Copy(Path.Combine(Environment.SystemDirectory, "PING.EXE"), exe);
        using var process = Process.Start(new ProcessStartInfo(exe, "-n 30 127.0.0.1")
        {
            CreateNoWindow = true,
            UseShellExecute = false,
            RedirectStandardOutput = true,
        })!;
        try
        {
            var store = new VersionFolderStore(Root);

            var busy = store.Busy(Root);

            Assert.Equal(["1.0.0"], busy.Versions);
            Assert.DoesNotContain("0.9.0", busy.Versions);
            Assert.True(Directory.Exists(freeDir));
        }
        finally
        {
            process.Kill(entireProcessTree: true);
            process.WaitForExit();
        }
    }

    [Fact]
    public void The_list_of_rejected_versions_is_absent_then_written_then_replaced_without_a_leftover_temporary_file()
    {
        var path = Path.Combine(_tmp, "data", "rejected-versions.json");
        var file = new RejectedVersionsFile(path);

        Assert.Null(file.Read());

        file.Write("{\"first\":1}");
        Assert.Equal("{\"first\":1}", file.Read());

        file.Write("{\"second\":2}");
        Assert.Equal("{\"second\":2}", file.Read());
        Assert.False(File.Exists(path + ".tmp"));
        Assert.Equal([path], Directory.GetFiles(Path.GetDirectoryName(path)!));
    }

    [Fact]
    public void The_probation_file_is_absent_then_written_in_a_new_directory_then_replaced_without_a_leftover_temporary_file()
    {
        var path = Path.Combine(_tmp, "root", "probation.json");
        var file = new ProbationFileStore(path);

        Assert.Null(file.Read());

        file.Write("{\"first\":1}");
        Assert.Equal("{\"first\":1}", file.Read());

        file.Write("{\"second\":2}");
        Assert.Equal("{\"second\":2}", file.Read());
        Assert.False(File.Exists(path + ".tmp"));
        Assert.Equal([path], Directory.GetFiles(Path.GetDirectoryName(path)!));
    }

    [Fact]
    public void Deleting_the_probation_file_removes_it_and_deleting_a_missing_one_does_not_throw()
    {
        var path = Path.Combine(_tmp, "probation.json");
        var file = new ProbationFileStore(path);

        file.Delete();
        file.Write("{}");
        Assert.True(File.Exists(path));

        file.Delete();
        Assert.False(File.Exists(path));
        Assert.Null(file.Read());
    }

    [Fact]
    public void Deleting_the_probation_file_in_a_folder_that_does_not_exist_does_not_throw()
    {
        var file = new ProbationFileStore(Path.Combine(_tmp, "no-such-root", "probation.json"));

        file.Delete();

        Assert.Null(file.Read());
    }

    [Fact]
    public void The_probation_file_has_no_byte_order_mark_and_keeps_the_text_of_the_record()
    {
        var path = Path.Combine(_tmp, "probation.json");
        var text = ProbationFile.Serialize(new ProbationRecord("1.2.4", "1.2.3", 2));

        new ProbationFileStore(path).Write(text);

        Assert.Equal((byte)'{', File.ReadAllBytes(path)[0]);
        Assert.Equal(new RequestParse<ProbationRecord>.Parsed(new ProbationRecord("1.2.4", "1.2.3", 2)), ProbationFile.Parse(File.ReadAllText(path)));
    }

    [Fact]
    public void The_list_file_has_no_byte_order_mark()
    {
        var path = Path.Combine(_tmp, "rejected-versions.json");

        new RejectedVersionsFile(path).Write("{}");

        Assert.Equal((byte)'{', File.ReadAllBytes(path)[0]);
    }

    [Fact]
    public void A_list_file_that_cannot_be_replaced_leaves_the_old_content()
    {
        var path = Path.Combine(_tmp, "rejected-versions.json");
        var file = new RejectedVersionsFile(path);
        file.Write("{\"old\":1}");
        using var lockHandle = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.None);

        Assert.ThrowsAny<Exception>(() => file.Write("{\"new\":2}"));

        lockHandle.Dispose();
        Assert.Equal("{\"old\":1}", file.Read());
    }

    private static void CreateJunction(string link, string target)
    {
        using var process = Process.Start(new ProcessStartInfo("cmd.exe", $"/c mklink /J \"{link}\" \"{target}\"")
        {
            CreateNoWindow = true,
            UseShellExecute = false,
            RedirectStandardOutput = true,
        })!;
        process.WaitForExit();
        Assert.Equal(0, process.ExitCode);
    }
}
