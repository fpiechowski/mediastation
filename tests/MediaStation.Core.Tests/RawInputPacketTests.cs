using System.Buffers.Binary;
using MediaStation.App.Platform.Input;

namespace MediaStation.Core.Tests;

/// <summary>
/// The taking apart of a Raw Input packet from bytes, without Win32 (DW-256, ticket 11.15): <c>RAWINPUTHEADER</c> is <c>dwType</c>, <c>dwSize</c>, <c>hDevice</c>,
/// <c>wParam</c> (24 bytes on x64) and the body follows it. The fixture below is built with the pointer size of the process, so the test holds on x64 and on x86.
/// </summary>
public class RawInputPacketTests
{
    private static readonly int Header = 8 + (2 * IntPtr.Size);

    /// <summary>A <c>RAWKEYBOARD</c> body: <c>MakeCode</c> 0x48, <c>Flags</c> 0, <c>Reserved</c>, <c>VKey</c> 0x26, <c>Message</c> WM_KEYDOWN (0x100), <c>ExtraInformation</c> 0.</summary>
    private static readonly byte[] KeyboardBody =
    [
        0x48, 0x00, 0x00, 0x00, 0x00, 0x00, 0x26, 0x00, 0x00, 0x01, 0x00, 0x00, 0x00, 0x00, 0x00, 0x00,
    ];

    private static byte[] Packet(uint type, long device, byte[] body)
    {
        var bytes = new byte[Header + body.Length];
        BinaryPrimitives.WriteUInt32LittleEndian(bytes, type);
        BinaryPrimitives.WriteUInt32LittleEndian(bytes.AsSpan(4), (uint)bytes.Length);
        if (IntPtr.Size == 8)
        {
            BinaryPrimitives.WriteInt64LittleEndian(bytes.AsSpan(8), device);
        }
        else
        {
            BinaryPrimitives.WriteInt32LittleEndian(bytes.AsSpan(8), (int)device);
        }

        body.CopyTo(bytes, Header);
        return bytes;
    }

    [Fact]
    public void The_header_is_eight_bytes_and_two_pointers()
    {
        Assert.Equal(8 + (2 * IntPtr.Size), RawInputPacket.HeaderSize);
        if (IntPtr.Size == 8)
        {
            Assert.Equal(24, RawInputPacket.HeaderSize);
        }
    }

    [Fact]
    public void A_keyboard_packet_gives_its_type_its_device_and_its_body_from_the_bytes()
    {
        var bytes = Packet(1, 0x1234ABCD, KeyboardBody);

        Assert.True(RawInputPacket.TryParse(bytes, (uint)bytes.Length, out var packet));

        Assert.Equal(RawInputPacketKind.Keyboard, packet.Kind);
        Assert.Equal((nint)0x1234ABCD, packet.Device);
        Assert.Equal(KeyboardBody, packet.Body.ToArray());
        Assert.True(RawInputBody.TryReadKeyboard(packet.Body, out var virtualKey, out var scan, out var down));
        Assert.Equal((0x26, 0x48, true), (virtualKey, scan, down));
    }

    [Fact]
    public void A_hid_packet_gives_its_body_after_the_header()
    {
        // RAWHID: dwSizeHid 2, dwCount 1, then one report of two bytes: the usage 0x0223 (Consumer, AC Home) as LE16.
        byte[] hid = [0x02, 0x00, 0x00, 0x00, 0x01, 0x00, 0x00, 0x00, 0x23, 0x02];
        var bytes = Packet(2, 0x77, hid);

        Assert.True(RawInputPacket.TryParse(bytes, (uint)bytes.Length, out var packet));

        Assert.Equal(RawInputPacketKind.Hid, packet.Kind);
        Assert.Equal((nint)0x77, packet.Device);
        Assert.Equal(hid, packet.Body.ToArray());
        Assert.True(RawInputBody.TryReadHidUsage(packet.Body, out var usage));
        Assert.Equal(0x0223, usage);
    }

    [Theory]
    [InlineData(0u)]
    [InlineData(3u)]
    [InlineData(0xFFFFu)]
    public void A_packet_of_another_type_is_a_packet_of_the_kind_other(uint type)
    {
        var bytes = Packet(type, 1, KeyboardBody);

        Assert.True(RawInputPacket.TryParse(bytes, (uint)bytes.Length, out var packet));
        Assert.Equal(RawInputPacketKind.Other, packet.Kind);
    }

    [Fact]
    public void A_read_shorter_than_the_header_is_rejected()
    {
        var bytes = Packet(1, 1, KeyboardBody);

        Assert.False(RawInputPacket.TryParse(bytes, (uint)Header - 1, out _));
        Assert.False(RawInputPacket.TryParse(bytes, 0, out _));
        Assert.False(RawInputPacket.TryParse([], 0, out _));
    }

    [Fact]
    public void A_failed_read_and_a_read_longer_than_the_buffer_are_rejected()
    {
        var bytes = Packet(1, 1, KeyboardBody);

        Assert.False(RawInputPacket.TryParse(bytes, uint.MaxValue, out _));
        Assert.False(RawInputPacket.TryParse(bytes, (uint)bytes.Length + 1, out _));
    }

    [Fact]
    public void A_packet_with_only_a_header_has_an_empty_body_and_the_body_stops_at_what_was_read()
    {
        var bytes = Packet(1, 1, KeyboardBody);

        Assert.True(RawInputPacket.TryParse(bytes, (uint)Header, out var headerOnly));
        Assert.True(headerOnly.Body.IsEmpty);

        // The buffer is bigger than the read (the reader keeps one buffer): the body is what was read, not what lies after it.
        var big = new byte[256];
        bytes.CopyTo(big, 0);
        Assert.True(RawInputPacket.TryParse(big, (uint)bytes.Length, out var packet));
        Assert.Equal(KeyboardBody.Length, packet.Body.Length);
    }
}
