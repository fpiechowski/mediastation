using MediaStation.Core.Input;

namespace MediaStation.Core.Tests;

/// <summary>The closed list of the buttons that Windows or a text field needs (AD-28, E04-REQ-02).</summary>
public class SystemButtonsTests
{
    [Fact]
    public void The_keys_of_windows_and_of_a_text_field_are_on_the_list_and_no_other()
    {
        int[] expected =
        [
            0x08, 0x09, 0x10, 0x11, 0x12, 0x20, 0x2E, 0x5B, 0x5C, 0x5F, 0xE2, 0xE7,
            .. Range(0x30, 0x39), .. Range(0x41, 0x5A), .. Range(0x60, 0x6F), .. Range(0xA0, 0xA5), .. Range(0xAD, 0xAF), .. Range(0xBA, 0xC0), .. Range(0xDB, 0xDF),
        ];

        var actual = Enumerable.Range(0, 256).Where(SystemButtons.IsSystemKey);

        Assert.Equal(expected.Order(), actual);
    }

    [Fact]
    public void The_usages_of_power_and_volume_are_on_the_list_and_no_other()
    {
        Assert.Equal([0x30, 0x32, 0xE2, 0xE9, 0xEA], Enumerable.Range(0, 0x400).Where(SystemButtons.IsSystemUsage));
    }

    [Fact]
    public void The_usages_of_home_and_back_of_a_remote_collide_with_a_key()
    {
        Assert.Equal([0x223, 0x224], Enumerable.Range(0, 0x400).Where(SystemButtons.IsCollidingUsage));
    }

    private static int[] Range(int first, int last) => [.. Enumerable.Range(first, last - first + 1)];
}
