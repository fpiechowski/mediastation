using System.IO;
using System.Security.Cryptography;
using MediaStation.App.Hosts.Catalog;
using MediaStation.Core.Logging;
using MediaStation.Core.Tests;

namespace MediaStation.App.Tests;

/// <summary>
/// The one owner of the key container of Moonlight (ticket 3.3, E03-REQ-05; AD-29): the count of the connections, the sweep at the start, a delete that
/// Windows refuses and the end of the application. Each test has its own container names and deletes each container that it makes; no test touches the
/// container of the product. The kill of a process is in <see cref="MoonlightHttpsSpikeTests"/>.
/// </summary>
public sealed class MoonlightClientKeyTests : IDisposable
{
    private readonly string _name = MoonlightHttpsSpikeTests.NewContainerName();
    private readonly RecordingLog _log = new();
    private readonly (string Certificate, string Key) _pair = MoonlightHttpsSpikeTests.NewPair(MoonlightHttpsSpikeTests.ClientSubject);

    public void Dispose() => TransientClientKey.Sweep(_name);

    [Fact]
    public void The_container_of_the_product_has_one_fixed_name()
    {
        Assert.Equal("MediaStation.MoonlightClient", MoonlightClientKey.ContainerName);
    }

    [Fact]
    public void The_container_stays_until_the_last_connection_ends_and_all_share_one_key()
    {
        using var owner = new MoonlightClientKey(_name, _log);
        var first = owner.Open(_pair.Certificate, _pair.Key)!;
        var other = MoonlightHttpsSpikeTests.NewPair(MoonlightHttpsSpikeTests.ClientSubject);
        var second = owner.Open(other.Certificate, other.Key)!;

        // A new pair comes in only after the last connection ended.
        Assert.Same(first.Certificate, second.Certificate);
        first.Dispose();
        first.Dispose(); // A second end of one connection does not count.
        Assert.True(CngKey.Exists(_name));
        second.Dispose();
        Assert.False(CngKey.Exists(_name));

        using var next = owner.Open(other.Certificate, other.Key)!;
        Assert.NotEqual(first.Certificate, next.Certificate);
    }

    [Fact]
    public void A_rejected_pair_gives_null_and_no_container()
    {
        using var owner = new MoonlightClientKey(_name, _log);

        Assert.Null(owner.Open(_pair.Certificate, "not a key"));

        Assert.False(CngKey.Exists(_name));
        using var connection = owner.Open(_pair.Certificate, _pair.Key);
        Assert.NotNull(connection);
    }

    [Fact]
    public void The_sweep_at_the_start_removes_what_an_earlier_run_left_and_nothing_else()
    {
        var neighbour = MoonlightHttpsSpikeTests.NewContainerName();
        using var other = MoonlightHttpsSpikeTests.NewKey(_pair, neighbour);
        var leftover = MoonlightHttpsSpikeTests.NewKey(_pair, _name);
        using var owner = new MoonlightClientKey(_name, _log);

        owner.SweepAtStart();

        Assert.False(CngKey.Exists(_name));
        Assert.True(CngKey.Exists(neighbour));
        owner.SweepAtStart();
        Assert.Empty(_log.Entries);
        leftover.Certificate.Dispose();
    }

    [Fact]
    public void A_sweep_at_the_start_that_fails_logs_the_code_and_the_next_one_deletes_the_container()
    {
        var leftover = MoonlightHttpsSpikeTests.NewKey(_pair, _name);
        using var owner = new MoonlightClientKey(_name, _log);

        using (new FileStream(MoonlightHttpsSpikeTests.ContainerFile(_name), FileMode.Open, FileAccess.Read, FileShare.Read))
        {
            owner.SweepAtStart();
            Assert.True(CngKey.Exists(_name));
        }

        var warning = Assert.Single(_log.Entries);
        Assert.Equal((LogLevel.Warn, "moonlightKeySweepFailed"), (warning.Level, warning.Msg));
        Assert.Equal(["at", "code"], warning.Data!.Keys);
        Assert.Equal(("start", "0x80070020"), (warning.Data["at"], warning.Data["code"]));

        owner.SweepAtStart();
        Assert.False(CngKey.Exists(_name));
        Assert.Single(_log.Entries);
        leftover.Certificate.Dispose();
    }

    [Fact]
    public void A_start_with_a_name_that_Windows_refuses_logs_the_code_and_goes_on()
    {
        using var owner = new MoonlightClientKey(_name + new string('x', 600), _log);

        owner.SweepAtStart();

        Assert.Equal("start", Assert.Single(_log.Entries).Data!["at"]);
    }

    [Fact]
    public void The_end_of_the_owner_tries_again_a_delete_that_failed()
    {
        var owner = new MoonlightClientKey(_name, _log);
        var connection = owner.Open(_pair.Certificate, _pair.Key)!;
        using (new FileStream(MoonlightHttpsSpikeTests.ContainerFile(_name), FileMode.Open, FileAccess.Read, FileShare.Read))
        {
            connection.Dispose();
            Assert.True(CngKey.Exists(_name));
        }

        owner.Dispose();

        Assert.False(CngKey.Exists(_name));
        Assert.Equal("read", Assert.Single(_log.Entries).Data!["at"]);
    }

    [Fact]
    public void The_end_of_the_owner_deletes_the_container_at_once_and_no_later_connection_makes_one()
    {
        var owner = new MoonlightClientKey(_name, _log);
        var connection = owner.Open(_pair.Certificate, _pair.Key)!;

        owner.Dispose();

        Assert.False(CngKey.Exists(_name));
        Assert.Throws<ObjectDisposedException>(() => owner.Open(_pair.Certificate, _pair.Key));
        connection.Dispose();
        owner.Dispose();
        Assert.False(CngKey.Exists(_name));
        Assert.Empty(_log.Entries);
    }
}
