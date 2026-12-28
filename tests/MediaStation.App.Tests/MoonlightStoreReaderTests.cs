using System.IO;
using System.Security.AccessControl;
using System.Security.Principal;
using System.Text.Json;
using System.Text.RegularExpressions;
using MediaStation.App.Hosts.Catalog;
using MediaStation.Core.Contracts;
using MediaStation.Core.Moonlight;
using MediaStation.Core.Tests;
using Microsoft.Win32;

namespace MediaStation.App.Tests;

/// <summary>
/// The reader of the store of Moonlight (ticket 3.10; AD-29) on the fixture of the shape of the probe report, in a private registry hive. No test reads or
/// writes the key of Moonlight of the user. All certificates and keys are made at run time, and no test data is of a real computer.
/// </summary>
public sealed class MoonlightStoreReaderTests : IDisposable
{
    private const string Host1 = @"hosts\1";
    private const string App1 = @"hosts\1\apps\1";

    private readonly string _folder = Directory.CreateTempSubdirectory("ms-store-").FullName;
    private readonly SetupHive _hive;
    private readonly RecordingLog _log = new();
    private readonly PauseTime _time = new();
    private readonly (string Certificate, string Key) _client = MoonlightHttpsSpikeTests.NewPair(MoonlightHttpsSpikeTests.ClientSubject);
    private readonly (string Certificate, string Key) _server = MoonlightHttpsSpikeTests.NewPair(MoonlightHttpsSpikeTests.ServerSubject);

    public MoonlightStoreReaderTests()
    {
        _hive = new SetupHive(Path.Combine(_folder, "hive.dat"));
        MoonlightStoreFixture.Write(Root, _client, _server.Certificate);
    }

    private RegistryKey Root => _hive.Root;

    public void Dispose()
    {
        _hive.Dispose();
        Directory.Delete(_folder, recursive: true);
    }

    // R1
    [Fact]
    public void The_shape_of_the_report_gives_the_computer_with_its_addresses_its_certificate_and_six_games()
    {
        var read = Read();

        AssertFixtureComputer(read);
        Assert.Empty(_log.Entries);
        Assert.Empty(_time.Pauses);
    }

    // The tests write the fixture under the constant of the reader, so only this test holds the real path (AD-29).
    [Fact]
    public void The_store_is_the_key_of_moonlight() =>
        Assert.Equal(@"Software\Moonlight Game Streaming Project\Moonlight", MoonlightStoreReader.KeyPath);

    [Fact]
    public void Two_computers_come_in_their_order_each_with_its_own_values()
    {
        const string Host2 = @"hosts\2";
        Set("hosts", "size", 2L, RegistryValueKind.QWord);
        CopyComputer(Host1, Host2);
        Set(Host2, "uuid", "00000000-0000-4000-8000-000000000002");
        Set(Host2, "hostname", "TEST-PC-2");
        Set(Host2, "localaddress", "192.0.2.2");
        Set(Host2, "remoteaddress", "");
        Set(Host2, "srvcert", "@ByteArray()");
        Set(Host2 + @"\apps", "size", 1L, RegistryValueKind.QWord);
        Set(Host2 + @"\apps\1", "id", 2001, RegistryValueKind.DWord);
        Set(Host2 + @"\apps\1", "name", "TEST-GAME-7");
        Set(Host2 + @"\apps\1", "hidden", "false");

        var read = Read();

        Assert.Equal(MoonlightStoreStatus.Ok, read.Status);
        Assert.Equal([(MoonlightStoreFixture.Uuid, MoonlightStoreFixture.Name, true), ("00000000-0000-4000-8000-000000000002", "TEST-PC-2", false)],
            read.Computers.Select(computer => (computer.Uuid, computer.Name, computer.Paired)));
        Assert.Equal(6, read.Computers[0].Games.Count);
        Assert.Equal([new StoredAddress("192.0.2.2", 47989)], read.Computers[1].Addresses);
        Assert.Equal([new MoonlightGame(2001, "TEST-GAME-7", false)], read.Computers[1].Games);
        Assert.Null(read.Computers[1].ServerCertificatePem);
    }

    // R2
    [Fact]
    public void A_size_as_a_dword_gives_the_same_result()
    {
        Set("hosts", "size", 1, RegistryValueKind.DWord);
        Set(@"hosts\1\apps", "size", 6, RegistryValueKind.DWord);

        AssertFixtureComputer(Read());
    }

    // R3
    [Theory]
    [InlineData("@ByteArray({0})")]
    [InlineData("{0}")]
    public void A_certificate_with_or_without_the_wrapper_of_qt_is_the_pem_text(string form)
    {
        Set(Host1, "srvcert", string.Format(System.Globalization.CultureInfo.InvariantCulture, form, _server.Certificate));

        Assert.Equal(_server.Certificate, Assert.Single(Read().Computers).ServerCertificatePem);
    }

    // R3
    [Theory]
    [InlineData("@@TEST-PC-1", "@TEST-PC-1")]
    [InlineData("@String(TEST-PC-1)", "TEST-PC-1")]
    [InlineData("@ByteArray(TEST-PC-1)", "TEST-PC-1")]
    [InlineData("TEST-PC-1", "TEST-PC-1")]
    public void A_text_of_qt_loses_its_wrapper(string stored, string expected)
    {
        Set(Host1, "hostname", stored);
        Set(App1, "name", stored);

        var computer = Assert.Single(Read().Computers);

        Assert.Equal(expected, computer.Name);
        Assert.Equal(expected, computer.Games[0].Title);
    }

    // R4
    [Theory]
    [InlineData("")]
    [InlineData("@ByteArray()")]
    public void An_empty_certificate_of_the_computer_is_no_pairing(string certificate)
    {
        Set(Host1, "srvcert", certificate);

        var computer = Assert.Single(Read().Computers);

        Assert.False(computer.Paired);
        Assert.Null(computer.ServerCertificatePem);
    }

    // R5
    [Theory]
    [InlineData(null)]
    [InlineData(0)]
    public void An_address_with_no_port_or_port_0_gets_the_default_port(int? port)
    {
        if (port is { } value)
        {
            Set(Host1, "localport", value, RegistryValueKind.DWord);
        }
        else
        {
            Delete(Host1, "localport");
        }

        Assert.Equal(new StoredAddress(MoonlightStoreFixture.LocalAddress, 47989), Assert.Single(Read().Computers).Addresses[0]);
    }

    // R6
    [Theory]
    [InlineData("localaddress", "not an address", 47989)]
    [InlineData("localaddress", "192.0.2.1", 65536)]
    [InlineData("localaddress", "192.0.2.1", -1)]
    public void An_address_that_cannot_be_used_is_left_out_with_its_count_and_the_computer_stays(string name, string address, int port)
    {
        Set(Host1, name, address);
        Set(Host1, "localport", port, RegistryValueKind.DWord);

        var read = Read();

        Assert.Equal(MoonlightStoreStatus.Ok, read.Status);
        Assert.Equal([new StoredAddress(MoonlightStoreFixture.RemoteAddress, 47989)], Assert.Single(read.Computers).Addresses);
        var entry = Assert.Single(_log.Entries);
        Assert.Equal("moonlightStoreAddressSkipped", entry.Msg);
        Assert.Equal(["count"], entry.Data!.Keys);
        Assert.Equal(1, entry.Data["count"]);
    }

    [Theory]
    [InlineData("fe80::1")]
    [InlineData("my_pc.local")]
    public void A_name_or_an_ipv6_address_is_an_address(string address)
    {
        Set(Host1, "ipv6address", address);
        Set(Host1, "ipv6port", 47989, RegistryValueKind.DWord);

        Assert.Contains(new StoredAddress(address, 47989), Assert.Single(Read().Computers).Addresses);
        Assert.Empty(_log.Entries);
    }

    // R7
    [Fact]
    public void One_address_twice_is_one_address()
    {
        Set(Host1, "remoteaddress", MoonlightStoreFixture.LocalAddress);
        Set(Host1, "manualaddress", MoonlightStoreFixture.LocalAddress);
        Set(Host1, "manualport", 1234, RegistryValueKind.DWord);

        Assert.Equal(
            [new StoredAddress(MoonlightStoreFixture.LocalAddress, 47989), new StoredAddress(MoonlightStoreFixture.LocalAddress, 1234)],
            Assert.Single(Read().Computers).Addresses);
    }

    // R8
    [Fact]
    public void A_computer_with_no_array_of_games_has_no_games()
    {
        Root.DeleteSubKeyTree(Full(@"hosts\1\apps"));

        var read = Read();

        Assert.Equal(MoonlightStoreStatus.Ok, read.Status);
        Assert.Empty(Assert.Single(read.Computers).Games);
    }

    // R9
    [Theory]
    [InlineData("idAsText")]
    [InlineData("noId")]
    [InlineData("noName")]
    [InlineData("noHidden")]
    [InlineData("hiddenOther")]
    [InlineData("noGameKey")]
    [InlineData("sizeAsText")]
    public void Games_of_another_shape_are_no_games_and_the_store_stays_readable(string kind)
    {
        switch (kind)
        {
            case "idAsText":
                Set(App1, "id", "1001");
                break;
            case "noId":
                Delete(App1, "id");
                break;
            case "noName":
                Delete(App1, "name");
                break;
            case "noHidden":
                Delete(App1, "hidden");
                break;
            case "hiddenOther":
                Set(App1, "hidden", "1");
                break;
            case "noGameKey":
                Root.DeleteSubKeyTree(Full(App1));
                break;
            default:
                Set(@"hosts\1\apps", "size", "6");
                break;
        }

        var read = Read();

        Assert.Equal(MoonlightStoreStatus.Ok, read.Status);
        Assert.Empty(Assert.Single(read.Computers).Games);
        AssertOnlyEntry("moonlightStoreGamesIgnored", "count", 1);
    }

    // R10: the two texts are what the code of ticket 3.3 accepts.
    [Fact]
    public void The_client_pair_of_the_store_makes_a_key_container()
    {
        var client = Read().Client!;
        var name = MoonlightHttpsSpikeTests.NewContainerName();
        try
        {
            using var key = TransientClientKey.Create(client.CertificatePem, client.KeyPem, name);

            Assert.NotNull(key);
        }
        finally
        {
            TransientClientKey.Sweep(name);
        }
    }

    // R11
    [Theory]
    [InlineData("certificate", "missing")]
    [InlineData("key", "missing")]
    [InlineData("certificate", "empty")]
    [InlineData("key", "emptyWrapper")]
    [InlineData("certificate", "dword")]
    [InlineData("key", "dword")]
    public void Without_a_whole_client_pair_the_computers_stay_and_there_is_no_client(string name, string kind)
    {
        switch (kind)
        {
            case "missing":
                Delete("", name);
                break;
            case "empty":
                Set("", name, "");
                break;
            case "emptyWrapper":
                Set("", name, "@ByteArray()");
                break;
            default:
                Set("", name, 1, RegistryValueKind.DWord);
                break;
        }

        var read = Read();

        Assert.Equal(MoonlightStoreStatus.Ok, read.Status);
        Assert.Single(read.Computers);
        Assert.Null(read.Client);
    }

    // U1
    [Fact]
    public void Without_the_key_of_moonlight_the_store_is_unreadable()
    {
        Root.DeleteSubKeyTree(MoonlightStoreReader.KeyPath);

        AssertUnreadable(MoonlightStoreError.UnknownFormat, Read());
        AssertOnlyEntry("moonlightStoreUnknownShape", "part", "store");
        using var after = Root.OpenSubKey(MoonlightStoreReader.KeyPath);
        Assert.Null(after);
    }

    // U2
    [Theory]
    [InlineData("missing")]
    [InlineData("text")]
    [InlineData("negativeDword")]
    [InlineData("negativeQword")]
    public void A_bad_size_of_the_computers_is_unreadable(string kind)
    {
        switch (kind)
        {
            case "missing":
                Delete("hosts", "size");
                break;
            case "text":
                Set("hosts", "size", "1");
                break;
            case "negativeDword":
                Set("hosts", "size", -1, RegistryValueKind.DWord);
                break;
            default:
                Set("hosts", "size", -1L, RegistryValueKind.QWord);
                break;
        }

        AssertUnreadable(MoonlightStoreError.UnknownFormat, Read());
        AssertOnlyEntry("moonlightStoreUnknownShape", "part", "size");
    }

    // U3
    [Theory]
    [InlineData("noKey", "")]
    [InlineData("missing", "uuid")]
    [InlineData("empty", "uuid")]
    [InlineData("dword", "uuid")]
    [InlineData("missing", "hostname")]
    [InlineData("empty", "hostname")]
    [InlineData("dword", "hostname")]
    [InlineData("missing", "localaddress")]
    [InlineData("dword", "manualaddress")]
    [InlineData("missing", "remoteaddress")]
    [InlineData("missing", "ipv6address")]
    [InlineData("missing", "srvcert")]
    [InlineData("dword", "srvcert")]
    [InlineData("text", "localport")]
    [InlineData("text", "ipv6port")]
    public void One_computer_of_another_shape_makes_the_whole_store_unreadable(string kind, string name)
    {
        // A second good computer, so that one bad one is not the whole list.
        Set("hosts", "size", 2, RegistryValueKind.DWord);
        CopyComputer(Host1, @"hosts\2");
        switch (kind)
        {
            case "noKey":
                Root.DeleteSubKeyTree(Full(@"hosts\2"));
                break;
            case "missing":
                Delete(@"hosts\2", name);
                break;
            case "empty":
                Set(@"hosts\2", name, "");
                break;
            case "dword":
                Set(@"hosts\2", name, 1, RegistryValueKind.DWord);
                break;
            default:
                Set(@"hosts\2", name, "47989");
                break;
        }

        AssertUnreadable(MoonlightStoreError.UnknownFormat, Read());
        Assert.Equal([TimeSpan.FromMilliseconds(200), TimeSpan.FromMilliseconds(200)], _time.Pauses);
        AssertOnlyEntry("moonlightStoreUnknownShape", "part", kind == "noKey" ? "computer" : name);
    }

    // U4
    [Theory]
    [InlineData("")]
    [InlineData(Host1)]
    public void A_key_that_cannot_be_read_is_access_denied_with_no_new_attempt(string path)
    {
        using var test = new TestKey();
        MoonlightStoreFixture.Write(test.Root, _client, _server.Certificate);
        using var denied = test.Root.CreateSubKey(Full(path));
        var open = denied.GetAccessControl();
        try
        {
            var closed = denied.GetAccessControl();
            closed.AddAccessRule(new RegistryAccessRule(
                WindowsIdentity.GetCurrent().User!, RegistryRights.QueryValues | RegistryRights.EnumerateSubKeys, AccessControlType.Deny));
            denied.SetAccessControl(closed);

            AssertUnreadable(MoonlightStoreError.AccessDenied, Read(test.Root));
            Assert.Empty(_time.Pauses);
        }
        finally
        {
            open.SetAccessRuleProtection(false, false);
            denied.SetAccessControl(open);
        }
    }

    // U5
    [Fact]
    public void Any_other_error_is_read_failed_after_three_attempts()
    {
        var closed = Root.CreateSubKey("closed");
        closed.Dispose();

        AssertUnreadable(MoonlightStoreError.ReadFailed, Read(closed));
        Assert.Equal(2, _time.Pauses.Count);
        AssertOnlyEntry("moonlightStoreReadFailed", "reason", nameof(ObjectDisposedException));
    }

    // E1
    [Fact]
    public void An_empty_array_is_an_empty_list()
    {
        Set("hosts", "size", 0L, RegistryValueKind.QWord);
        Root.DeleteSubKeyTree(Full(Host1));

        var read = Read();

        Assert.Equal((MoonlightStoreStatus.Ok, true), (read.Status, read.HasList));
        Assert.Empty(read.Computers);
        Assert.Empty(_time.Pauses);
    }

    // E2
    [Fact]
    public void A_store_with_no_array_is_an_empty_list_that_says_so()
    {
        Root.DeleteSubKeyTree(Full("hosts"));

        var read = Read();

        Assert.Equal((MoonlightStoreStatus.Ok, false), (read.Status, read.HasList));
        Assert.Empty(read.Computers);
        Assert.NotNull(read.Client);
        Assert.Equal(2, _time.Pauses.Count);
    }

    // A save that has removed the array and has not yet written the size of the backup.
    [Fact]
    public void A_backup_with_no_size_and_no_array_is_unreadable()
    {
        Root.DeleteSubKeyTree(Full("hosts"));
        using (Root.CreateSubKey(Full("hostsbackup")))
        {
        }

        AssertUnreadable(MoonlightStoreError.UnknownFormat, Read());
    }

    // S1: Moonlight removes the array and writes it again, with its size last.
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void While_moonlight_saves_the_computers_come_from_the_backup_without_games(bool removed)
    {
        Set("hostsbackup", "size", 1L, RegistryValueKind.QWord);
        CopyComputer(Host1, @"hostsbackup\1");
        if (removed)
        {
            Root.DeleteSubKeyTree(Full("hosts"));
        }
        else
        {
            Delete("hosts", "size");
        }

        var read = Read();

        Assert.Equal(MoonlightStoreStatus.Ok, read.Status);
        var computer = Assert.Single(read.Computers);
        Assert.Equal((MoonlightStoreFixture.Uuid, MoonlightStoreFixture.Name), (computer.Uuid, computer.Name));
        Assert.Empty(computer.Games);
        Assert.Empty(_time.Pauses);
    }

    // A backup with no computers never wins over the array: an empty list would drop every remembered computer.
    [Fact]
    public void A_backup_of_size_0_leaves_the_array()
    {
        Set("hostsbackup", "size", 0L, RegistryValueKind.QWord);

        AssertFixtureComputer(Read());
    }

    // Moonlight writes the backup before it removes the array, and it can stop there.
    [Fact]
    public void A_backup_with_no_size_leaves_the_array()
    {
        CopyComputer(Host1, @"hostsbackup\1");

        AssertFixtureComputer(Read());
        Assert.Empty(_time.Pauses);
    }

    // S2
    [Fact]
    public void A_store_that_is_incomplete_for_a_moment_is_read_again()
    {
        Delete("hosts", "size");
        var time = new PauseTime(_ => Set("hosts", "size", 1L, RegistryValueKind.QWord));

        var read = new MoonlightStoreReader(Root, _log, time).Read();

        AssertFixtureComputer(read);
        Assert.Equal([TimeSpan.FromMilliseconds(200)], time.Pauses);
    }

    // E03-REQ-06: with only the right to read, a writable open would fail.
    [Fact]
    public void With_only_the_right_to_read_the_store_is_read_and_stays_as_it_was()
    {
        using var test = new TestKey();
        MoonlightStoreFixture.Write(test.Root, _client, _server.Certificate);
        using var store = test.Root.CreateSubKey(MoonlightStoreReader.KeyPath);
        var open = store.GetAccessControl();
        var before = Dump(store);
        try
        {
            // Each key under the store gets this one rule too.
            var only = new RegistrySecurity();
            only.SetAccessRuleProtection(true, false);
            only.AddAccessRule(new RegistryAccessRule(
                WindowsIdentity.GetCurrent().User!, RegistryRights.ReadKey, InheritanceFlags.ContainerInherit, PropagationFlags.None, AccessControlType.Allow));
            store.SetAccessControl(only);
            Assert.Throws<System.Security.SecurityException>(() => test.Root.OpenSubKey(Full(""), writable: true));
            Assert.Throws<System.Security.SecurityException>(() => test.Root.OpenSubKey(Full(App1), writable: true));

            var read = Read(test.Root);

            Assert.Equal(MoonlightStoreStatus.Ok, read.Status);
            Assert.Equal(6, Assert.Single(read.Computers).Games.Count);
            Assert.NotNull(read.Client);
            Assert.Equal(before, Dump(store));
        }
        finally
        {
            open.SetAccessRuleProtection(false, false);
            store.SetAccessControl(open);
        }
    }

    // E03-REQ-05
    [Fact]
    public void No_log_entry_and_no_text_of_a_result_holds_a_name_an_address_a_certificate_or_a_key()
    {
        Set(Host1, "localaddress", "not an address of " + MoonlightStoreFixture.Name);

        var read = Read();

        var computer = Assert.Single(read.Computers);
        var texts = _log.Entries.Select(entry => entry.Msg + " " + JsonSerializer.Serialize(entry.Data))
            .Append(read.ToString())
            .Append(computer.ToString())
            .Append(computer.Addresses[0].ToString())
            .Append(read.Client!.ToString())
            .ToList();
        string[] secrets =
        [
            MoonlightStoreFixture.Name, MoonlightStoreFixture.RemoteAddress, MoonlightStoreFixture.Uuid, "TEST-GAME", "BEGIN", "not an address",
            Line(_client.Certificate), Line(_client.Key), Line(_server.Certificate),
        ];
        Assert.NotEmpty(_log.Entries);

        // JSON writes "+" of a PEM line as an escape.
        foreach (var secret in secrets.Concat(secrets.Select(secret => secret.Replace("+", "\\u002B", StringComparison.Ordinal))))
        {
            Assert.All(texts, text => Assert.DoesNotContain(secret, text, StringComparison.OrdinalIgnoreCase));
        }

        static string Line(string pem) => pem.Split('\n')[3].Trim();
    }

    // E03-REQ-05: each text of the fixture is one of the made-up forms.
    [Fact]
    public void The_fixture_has_only_made_up_values_and_no_certificate_or_key()
    {
        var json = MoonlightStoreFixture.Json();
        Assert.DoesNotContain("-----BEGIN", json, StringComparison.Ordinal);

        var allowed = new Regex(
            @"^(|true|false|6\.2\.0|0123456789ABCDEF|TEST-PC-1|TEST-GAME-[1-9]|00000000-0000-4000-8000-00000000000[1-9]|127\.0\.0\.1|203\.0\.113\.\d{1,3}"
            + @"|@ByteArray\(\{\{(clientCertificate|clientKey|serverCertificate)\}\}\))$");
        using var document = JsonDocument.Parse(json);
        var values = document.RootElement.GetProperty("keys").EnumerateArray().SelectMany(key => key.GetProperty("values").EnumerateArray()).ToList();
        Assert.All(values.Where(value => value.GetProperty("kind").GetString() == "String"), value => Assert.Matches(allowed, value.GetProperty("value").GetString()!));
        Assert.All(values.Where(value => value.GetProperty("kind").GetString() == "Binary"), value => Assert.All(value.GetProperty("value").GetBytesFromBase64(), part => Assert.Equal(0, part)));
    }

    private void AssertFixtureComputer(StoreRead read)
    {
        Assert.Equal((MoonlightStoreStatus.Ok, (MoonlightStoreError?)null, true), (read.Status, read.Error, read.HasList));
        var computer = Assert.Single(read.Computers);
        Assert.Equal((MoonlightStoreFixture.Uuid, MoonlightStoreFixture.Name, true), (computer.Uuid, computer.Name, computer.Paired));
        Assert.Equal(
            [new StoredAddress(MoonlightStoreFixture.LocalAddress, 47989), new StoredAddress(MoonlightStoreFixture.RemoteAddress, 47989)],
            computer.Addresses);
        Assert.Equal(_server.Certificate, computer.ServerCertificatePem);
        Assert.Equal(Enumerable.Range(1, 6).Select(n => new MoonlightGame(1000 + n, $"TEST-GAME-{n}", n == 6)), computer.Games);
        Assert.Equal(new StoredClient(_client.Certificate, _client.Key), read.Client);
    }

    // The entry has one code or count and no value of the store.
    private void AssertOnlyEntry(string msg, string name, object value)
    {
        var entry = Assert.Single(_log.Entries);
        Assert.Equal(msg, entry.Msg);
        Assert.Equal([name], entry.Data!.Keys);
        Assert.Equal(value, entry.Data[name]);
    }

    private static void AssertUnreadable(MoonlightStoreError error, StoreRead read)
    {
        Assert.Equal((MoonlightStoreStatus.Unreadable, (MoonlightStoreError?)error), (read.Status, read.Error));
        Assert.Empty(read.Computers);
        Assert.Null(read.Client);
    }

    private StoreRead Read(RegistryKey? root = null) => new MoonlightStoreReader(root ?? Root, _log, _time).Read();

    private static string Full(string path) => path.Length == 0 ? MoonlightStoreReader.KeyPath : MoonlightStoreReader.KeyPath + "\\" + path;

    private void Set(string path, string name, object value, RegistryValueKind kind = RegistryValueKind.String)
    {
        using var key = Root.CreateSubKey(Full(path));
        key.SetValue(name, value, kind);
    }

    private void Delete(string path, string name)
    {
        using var key = Root.CreateSubKey(Full(path));
        key.DeleteValue(name);
    }

    // The values of one computer, without its games.
    private void CopyComputer(string from, string to)
    {
        using var source = Root.CreateSubKey(Full(from));
        using var target = Root.CreateSubKey(Full(to));
        foreach (var name in source.GetValueNames())
        {
            target.SetValue(name, source.GetValue(name)!, source.GetValueKind(name));
        }
    }

    // Each value of a key and of its sub keys with its kind.
    private static List<string> Dump(RegistryKey key, string path = "")
    {
        var lines = key.GetValueNames().Order(StringComparer.Ordinal)
            .Select(name => $"{path}|{name}|{key.GetValueKind(name)}|{Convert.ToString(key.GetValue(name) is byte[] bytes ? Convert.ToBase64String(bytes) : key.GetValue(name), System.Globalization.CultureInfo.InvariantCulture)}")
            .ToList();
        foreach (var name in key.GetSubKeyNames().Order(StringComparer.Ordinal))
        {
            using var child = key.OpenSubKey(name)!;
            lines.AddRange(Dump(child, path + "\\" + name));
        }

        return lines;
    }

    // A key of a test under HKCU: the hive of a file has one access list for all its keys, so a test of the rights needs a real key.
    private sealed class TestKey : IDisposable
    {
        private readonly string _path = @"Software\MediaStation.Tests\" + Guid.NewGuid().ToString("N");

        public TestKey() => Root = Registry.CurrentUser.CreateSubKey(_path);

        public RegistryKey Root { get; }

        public void Dispose()
        {
            Root.Dispose();
            Registry.CurrentUser.DeleteSubKeyTree(_path);
        }
    }

    // The pauses of the reader, with no wait; a test can change the store in one.
    private sealed class PauseTime(System.Action<int>? onPause = null) : TimeProvider
    {
        public List<TimeSpan> Pauses { get; } = [];

        public override ITimer CreateTimer(TimerCallback callback, object? state, TimeSpan dueTime, TimeSpan period)
        {
            Pauses.Add(dueTime);
            onPause?.Invoke(Pauses.Count);
            return base.CreateTimer(callback, state, TimeSpan.Zero, period);
        }
    }
}
