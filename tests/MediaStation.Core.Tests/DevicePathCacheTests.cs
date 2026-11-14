using MediaStation.App.Platform.Input;
using MediaStation.Core.Input;

namespace MediaStation.Core.Tests;

/// <summary>The Raw Input device path cache (DW-224): a zero handle, a hit, and a read that fails (reported, not cached).</summary>
public class DevicePathCacheTests
{
    private sealed class Rig
    {
        public Rig()
        {
            Cache = new DevicePathCache(
                handle =>
                {
                    Reads.Add(handle);
                    return Answer;
                },
                (operation, code) => Reports.Add((operation, code)));
        }

        public DevicePathCache Cache { get; }

        public (string? Path, int? Error) Answer { get; set; } = (@"\?\HID#VID_1234", null);

        public List<nint> Reads { get; } = [];

        public List<(string Operation, int? Code)> Reports { get; } = [];
    }

    [Fact]
    public void A_zero_handle_is_null_without_a_read_and_without_a_report()
    {
        var rig = new Rig();

        Assert.Null(rig.Cache.Get(0));

        Assert.Empty(rig.Reads);
        Assert.Empty(rig.Reports);
    }

    [Fact]
    public void A_hit_is_served_without_another_read()
    {
        var rig = new Rig();

        Assert.Equal(@"\?\HID#VID_1234", rig.Cache.Get(0x10));
        rig.Answer = ("other", null);
        Assert.Equal(@"\?\HID#VID_1234", rig.Cache.Get(0x10));

        Assert.Equal([(nint)0x10], rig.Reads);
        Assert.Empty(rig.Reports);
    }

    [Fact]
    public void A_failed_read_is_reported_with_its_code_and_not_cached_so_the_next_call_reads_again()
    {
        var rig = new Rig { Answer = (null, 5) };

        Assert.Null(rig.Cache.Get(0x10));
        rig.Answer = (string.Empty, null);
        Assert.Null(rig.Cache.Get(0x10));
        rig.Answer = ("path", null);
        Assert.Equal("path", rig.Cache.Get(0x10));

        Assert.Equal(3, rig.Reads.Count);
        Assert.Equal([(InputHubOperations.RawInput, (int?)5), (InputHubOperations.RawInput, (int?)null)], rig.Reports);
    }

    [Fact]
    public void Two_devices_have_their_own_paths()
    {
        var rig = new Rig();

        rig.Cache.Get(0x10);
        rig.Answer = ("second", null);

        Assert.Equal("second", rig.Cache.Get(0x20));
        Assert.Equal(2, rig.Reads.Count);
    }
}
