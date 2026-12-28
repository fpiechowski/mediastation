using System.Buffers.Binary;
using MediaStation.App.Platform.Input;
using MediaStation.Core.Config;
using MediaStation.Core.Input;
using Windows.Win32.UI.Input;
using ActionMessage = MediaStation.Core.Contracts.Action;

namespace MediaStation.App.Tests;

/// <summary>
/// <c>RawInputReader.Read</c> (DW-256, ticket 11.15): the <c>WM_INPUT</c> sequence over the bytes of a packet, without Win32. <c>GetRawInputData</c> is called twice (the
/// size, then the data), a failed or short read is a <c>rawInput</c> report, a packet of a type the product does not read is ignored, and the keyboard and HID bodies
/// reach the target with the device path of the cache and the time of the hub.
/// </summary>
public class RawInputReaderTests
{
    private const string Path = @"\\?\HID#VID_1915&PID_1025&MI_01#7&2a3b4c5d&0&0000#{4d1e55b2-f16f-11cf-88cb-001111000030}";

    private static readonly int Header = RawInputPacket.HeaderSize;

    /// <summary>A <c>RAWKEYBOARD</c> body: <c>MakeCode</c> 0x48, <c>Flags</c> 0 (a key-down), <c>VKey</c> 0x26.</summary>
    private static readonly byte[] KeyboardBody = [0x48, 0x00, 0x00, 0x00, 0x00, 0x00, 0x26, 0x00, 0x00, 0x01, 0x00, 0x00, 0x00, 0x00, 0x00, 0x00];

    /// <summary>A <c>RAWHID</c> body: one report of two bytes, the usage 0x0223 (Consumer, AC Home).</summary>
    private static readonly byte[] HidBody = [0x02, 0x00, 0x00, 0x00, 0x01, 0x00, 0x00, 0x00, 0x23, 0x02];

    private static readonly InputDecision Pass = new(false, []);

    private sealed class Target : IInputTarget
    {
        public List<RawKeyboardInput> Keyboard { get; } = [];

        public List<HidConsumerReport> Hid { get; } = [];

        public DateTimeOffset? NextDeadline => null;

        public InputDecision OnKey(KeyStroke key) => Pass;

        public InputDecision OnGamepad(GamepadSnapshot snapshot) => Pass;

        public InputDecision OnHidConsumer(HidConsumerReport report)
        {
            Hid.Add(report);
            return Pass;
        }

        public InputDecision OnPointer(PointerStroke pointer, ScreenRectangle? clip) => Pass;

        public void OnRawKeyboard(RawKeyboardInput input) => Keyboard.Add(input);

        public InputDecision OnTimer(DateTimeOffset now) => Pass;

        public bool IsKeyboardHoldSilent(DateTimeOffset now) => false;

        public void ResetHookState()
        {
        }
    }

    private sealed class Rig
    {
        public Rig(Func<nint, (string? Path, int? Error)>? readDevicePath = null)
        {
            Reader = new RawInputReader(
                Target,
                new InputClock(),
                registrationTraceLog: null,
                (operation, code) => Reports.Add((operation, code)),
                decision => Enqueued += decision.Actions.Count,
                () => Armed++,
                readDevicePath ?? (handle =>
                {
                    PathReads.Add(handle);
                    return (Path, null);
                }));
        }

        public RawInputReader Reader { get; }

        public Target Target { get; } = new();

        public List<(string Operation, int? Code)> Reports { get; } = [];

        public List<nint> PathReads { get; } = [];

        public int Enqueued { get; private set; }

        public int Armed { get; private set; }

        /// <summary>The buffer length of each call of the fake <c>GetRawInputData</c>, in order.</summary>
        public List<int> Calls { get; } = [];

        public void Read(byte[] packet, long time = 12345, uint? firstResult = null, uint? secondResult = null) =>
            Reader.Read(
                (Span<byte> buffer, ref uint size) =>
                {
                    Calls.Add(buffer.Length);
                    if (buffer.IsEmpty)
                    {
                        size = (uint)packet.Length;
                        return firstResult ?? 0;
                    }

                    packet.CopyTo(buffer);
                    return secondResult ?? (uint)packet.Length;
                },
                () => time);
    }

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
    public void The_hand_computed_header_matches_the_real_RAWINPUTHEADER()
    {
        // GetRawInputData needs the real size of the header, and the packet reads dwType and hDevice at fixed offsets: the layout the parser assumes is the one CsWin32 generates.
        Assert.Equal(System.Runtime.InteropServices.Marshal.SizeOf<RAWINPUTHEADER>(), RawInputPacket.HeaderSize);
        Assert.Equal(0, (int)System.Runtime.InteropServices.Marshal.OffsetOf<RAWINPUTHEADER>(nameof(RAWINPUTHEADER.dwType)));
        Assert.Equal(8, (int)System.Runtime.InteropServices.Marshal.OffsetOf<RAWINPUTHEADER>(nameof(RAWINPUTHEADER.hDevice)));
    }

    [Fact]
    public void A_keyboard_packet_reaches_the_target_with_the_device_path_the_time_and_the_key_and_the_timer_is_armed()
    {
        var rig = new Rig();

        rig.Read(Packet(1, 0x55, KeyboardBody));

        var input = Assert.Single(rig.Target.Keyboard);
        Assert.Equal(new RawKeyboardInput(Path, 12345, 0x26, 0x48, true), input);
        Assert.Equal([(nint)0x55], rig.PathReads);
        Assert.Equal(1, rig.Armed);
        Assert.Empty(rig.Reports);
    }

    [Fact]
    public void GetRawInputData_is_called_twice_first_with_no_buffer_for_the_size_then_with_a_buffer_of_that_size()
    {
        var rig = new Rig();

        rig.Read(Packet(1, 0x55, KeyboardBody));

        Assert.Equal(2, rig.Calls.Count);
        Assert.Equal(0, rig.Calls[0]);
        Assert.True(rig.Calls[1] >= Header + KeyboardBody.Length);
    }

    [Fact]
    public void A_hid_packet_reaches_the_target_as_a_consumer_report_and_its_actions_are_queued()
    {
        var rig = new Rig();

        rig.Read(Packet(2, 0x66, HidBody));

        var report = Assert.Single(rig.Target.Hid);
        Assert.Equal(new HidConsumerReport(Path, 12345, 0x0C, 0x0223), report);
        Assert.Equal(1, rig.Armed);
        Assert.Empty(rig.Reports);
    }

    [Fact]
    public void A_packet_bigger_than_the_start_buffer_grows_the_buffer_and_is_read_whole()
    {
        var rig = new Rig();
        var body = new byte[600];
        KeyboardBody.CopyTo(body, 0);

        rig.Read(Packet(1, 0x55, body));

        Assert.Equal(2, rig.Calls.Count);
        Assert.True(rig.Calls[1] >= Header + body.Length);
        Assert.Equal(0x26, Assert.Single(rig.Target.Keyboard).VirtualKey);
        Assert.Empty(rig.Reports);
    }

    [Fact]
    public void A_failed_size_query_is_a_rawInput_report_and_no_second_call_follows()
    {
        var rig = new Rig();

        rig.Read(Packet(1, 0x55, KeyboardBody), firstResult: uint.MaxValue);

        Assert.Equal(InputHubOperations.RawInput, Assert.Single(rig.Reports).Operation);
        Assert.Single(rig.Calls);
        Assert.Empty(rig.Target.Keyboard);
    }

    [Fact]
    public void A_size_of_zero_is_not_a_report_and_reads_nothing_more()
    {
        var rig = new Rig();

        rig.Reader.Read(
            (Span<byte> buffer, ref uint size) =>
            {
                rig.Calls.Add(buffer.Length);
                size = 0;
                return 0;
            },
            () => 1);

        Assert.Single(rig.Calls);
        Assert.Empty(rig.Reports);
        Assert.Empty(rig.Target.Keyboard);
    }

    [Fact]
    public void A_read_shorter_than_the_header_is_a_rawInput_report_without_a_code()
    {
        var rig = new Rig();

        rig.Read(Packet(1, 0x55, KeyboardBody), secondResult: (uint)Header - 1);

        Assert.Equal([(InputHubOperations.RawInput, (int?)null)], rig.Reports);
        Assert.Empty(rig.Target.Keyboard);
        Assert.Empty(rig.PathReads);
    }

    [Fact]
    public void A_failed_data_read_is_a_rawInput_report_and_the_packet_is_dropped()
    {
        var rig = new Rig();

        rig.Read(Packet(1, 0x55, KeyboardBody), secondResult: uint.MaxValue);

        Assert.Equal(InputHubOperations.RawInput, Assert.Single(rig.Reports).Operation);
        Assert.Empty(rig.Target.Keyboard);
    }

    [Theory]
    [InlineData(0u)]
    [InlineData(3u)]
    public void A_packet_of_a_type_the_product_does_not_read_is_ignored_without_a_report_or_a_path_read(uint type)
    {
        var rig = new Rig();

        rig.Read(Packet(type, 0x55, KeyboardBody));

        Assert.Empty(rig.Reports);
        Assert.Empty(rig.Target.Keyboard);
        Assert.Empty(rig.Target.Hid);
        Assert.Empty(rig.PathReads);
        Assert.Equal(0, rig.Armed);
    }

    [Fact]
    public void A_device_path_that_cannot_be_read_is_one_rawInput_report_with_its_code_and_the_packet_is_dropped()
    {
        var rig = new Rig(_ => (null, 5));

        rig.Read(Packet(1, 0x55, KeyboardBody));

        Assert.Equal([(InputHubOperations.RawInput, (int?)5)], rig.Reports);
        Assert.Empty(rig.Target.Keyboard);
    }

    [Fact]
    public void A_packet_of_input_that_came_from_no_device_is_dropped_without_a_report()
    {
        var rig = new Rig();

        rig.Read(Packet(1, 0, KeyboardBody));

        Assert.Empty(rig.Reports);
        Assert.Empty(rig.Target.Keyboard);
        Assert.Empty(rig.PathReads);
    }

    [Fact]
    public void A_keyboard_body_that_is_too_short_still_reaches_the_target_with_the_device_and_the_time_but_no_key()
    {
        var rig = new Rig();

        rig.Read(Packet(1, 0x55, [0x48, 0x00]));

        Assert.Equal(new RawKeyboardInput(Path, 12345, 0, 0, false), Assert.Single(rig.Target.Keyboard));
        Assert.Empty(rig.Reports);
    }

    [Fact]
    public void A_hid_body_that_cannot_be_read_gives_the_target_nothing()
    {
        var rig = new Rig();

        rig.Read(Packet(2, 0x66, [0x02, 0x00]));

        Assert.Empty(rig.Target.Hid);
        Assert.Empty(rig.Reports);
    }

    [Fact]
    public void A_seam_that_throws_is_a_rawInput_report_and_no_exception()
    {
        var rig = new Rig();

        rig.Reader.Read((Span<byte> buffer, ref uint size) => throw new InvalidOperationException("boom"), () => 1);

        Assert.Equal([(InputHubOperations.RawInput, (int?)null)], rig.Reports);
    }

    [Fact]
    public void The_device_path_is_read_once_per_device_and_served_from_the_cache_after_that()
    {
        var rig = new Rig();

        rig.Read(Packet(1, 0x55, KeyboardBody));
        rig.Read(Packet(1, 0x55, KeyboardBody));
        rig.Read(Packet(1, 0x56, KeyboardBody));

        Assert.Equal([(nint)0x55, 0x56], rig.PathReads);
        Assert.Equal(3, rig.Target.Keyboard.Count);
    }
}
