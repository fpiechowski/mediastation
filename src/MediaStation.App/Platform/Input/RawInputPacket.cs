using System;
using System.Buffers.Binary;

namespace MediaStation.App.Platform.Input;

/// <summary>The kind of a Raw Input packet by its <c>RAWINPUTHEADER.dwType</c>.</summary>
internal enum RawInputPacketKind
{
    /// <summary><c>RIM_TYPEKEYBOARD</c> (1): the body is a <c>RAWKEYBOARD</c>.</summary>
    Keyboard,

    /// <summary><c>RIM_TYPEHID</c> (2): the body is a <c>RAWHID</c>.</summary>
    Hid,

    /// <summary>Any other type (the mouse, 0, or one the product does not read): the packet is ignored without a report.</summary>
    Other,
}

/// <summary>
/// One Raw Input packet taken apart without Win32 (DW-256): the bytes <c>GetRawInputData</c> wrote are a <c>RAWINPUTHEADER</c> (<c>dwType</c>, <c>dwSize</c>,
/// <c>hDevice</c>, <c>wParam</c>: <see cref="HeaderSize"/> = 8 + 2 · pointer size, 24 on x64) and the body that follows it. The file has no <c>PInvoke</c>,
/// so the parsing links into <c>MediaStation.Core.Tests</c> and runs there on the bytes of a fixture. The device handle is the key of the path cache of
/// <see cref="RawInputReader"/>.
/// </summary>
internal readonly ref struct RawInputPacket
{
    private const uint KeyboardType = 1;
    private const uint HidType = 2;
    private const int DeviceOffset = 8;

    private RawInputPacket(RawInputPacketKind kind, nint device, ReadOnlySpan<byte> body)
    {
        Kind = kind;
        Device = device;
        Body = body;
    }

    /// <summary>The size of <c>RAWINPUTHEADER</c> on this process: <c>dwType</c> and <c>dwSize</c> (8 bytes), then <c>hDevice</c> and <c>wParam</c> (a pointer each).</summary>
    internal static int HeaderSize => 8 + (2 * IntPtr.Size);

    /// <summary>The kind from <c>dwType</c>.</summary>
    internal RawInputPacketKind Kind { get; }

    /// <summary>The <c>hDevice</c> of the header: zero for input that did not come from a device (the app's own <c>SendInput</c>).</summary>
    internal nint Device { get; }

    /// <summary>The bytes after the header, up to what <c>GetRawInputData</c> read.</summary>
    internal ReadOnlySpan<byte> Body { get; }

    /// <summary>
    /// Takes the first <paramref name="bytesRead"/> bytes of <paramref name="buffer"/> apart. <c>false</c> when the read is not a whole packet: it failed
    /// (<c>uint.MaxValue</c>), it is shorter than the header (<see cref="RawInputReport.IsValid"/>), or it claims more bytes than the buffer holds.
    /// A packet of a type other than keyboard and HID is a packet (<see cref="RawInputPacketKind.Other"/>), not a failure.
    /// </summary>
    internal static bool TryParse(ReadOnlySpan<byte> buffer, uint bytesRead, out RawInputPacket packet)
    {
        packet = default;
        var headerSize = (uint)HeaderSize;
        if (!RawInputReport.IsValid(bytesRead, headerSize) || bytesRead > buffer.Length)
        {
            return false;
        }

        var type = BinaryPrimitives.ReadUInt32LittleEndian(buffer);
        var device = IntPtr.Size == 8
            ? (nint)BinaryPrimitives.ReadInt64LittleEndian(buffer[DeviceOffset..])
            : BinaryPrimitives.ReadInt32LittleEndian(buffer[DeviceOffset..]);
        var kind = type switch
        {
            KeyboardType => RawInputPacketKind.Keyboard,
            HidType => RawInputPacketKind.Hid,
            _ => RawInputPacketKind.Other,
        };

        packet = new RawInputPacket(kind, device, buffer.Slice(HeaderSize, (int)(bytesRead - headerSize)));
        return true;
    }
}
