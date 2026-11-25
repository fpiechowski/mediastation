using System.Runtime.InteropServices;
using System.Text.Json;

namespace AudioProbe;

/// <summary>
/// Ticket 10.11: a read-only view of the Windows mixer and a tone source for <c>tools/check-audio-tiles.ps1</c>.
/// <list type="bullet">
/// <item><c>sessions [--roots pid,pid,...]</c>: JSON <c>{defaultRenderDevice, sessions:[{pid, root, state, muteFlag, channels, muted, method}]}</c> for every active render device.
/// <c>root</c> is the nearest of the given roots in the parent chain of the session's process (itself first, up to 64 levels, as the AudioRouter's ProcessTreeMatcher does), or null.
/// <c>muted</c> is the mute flag or every channel at 0 (the product mutes by the flag and falls back to the channel volumes when a session does not answer ISimpleAudioVolume).</item>
/// <item><c>tone [--seconds N]</c>: a 440 Hz sine (as tools/fixtures/harness-audio.html), looped, no window; ends after N seconds (default 10) or when it is killed.</item>
/// <item><c>selftest</c>: starts a tone child, mutes its session through the mixer, checks that the reading follows the write (muted, then unmuted) and prints <c>{ok, steps}</c>; exit 1 when it does not (a wrong COM interface id once made every session read as unmuted, ticket 10.11).</item>
/// <item><c>spawn-tone --parent pid [--seconds N]</c>: starts this exe as <c>tone</c> with the given process as its parent (PROC_THREAD_ATTRIBUTE_PARENT_PROCESS) and prints <c>{pid}</c>.</item>
/// <item><c>set-mute --pid N --mute true|false</c>: sets the mute flag of the sessions of process N and prints <c>{pid, mute, sessions}</c>; exit 1 when no session of N answers
/// ISimpleAudioVolume. The check uses it only on its own tone processes, to unmute one before it is killed: Windows keeps the mute of a session that ends muted.</item>
/// </list>
/// Output is JSON on stdout. Exit code 0, or 1 with <c>{error}</c>. Only <c>selftest</c> and <c>set-mute</c> write a session's state.
/// </summary>
internal static class Program
{
    private const int MaxChainDepth = 64;

    private static readonly JsonSerializerOptions Json = new() { PropertyNamingPolicy = JsonNamingPolicy.CamelCase };

    private static int Main(string[] args)
    {
        try
        {
            if (args.Length == 0)
            {
                return Fail("usage: audio-probe sessions [--roots pid,pid] | tone [--seconds N] | spawn-tone --parent pid [--seconds N] | set-mute --pid N --mute true|false | selftest");
            }

            var options = ParseOptions(args.Skip(1).ToArray());
            switch (args[0])
            {
                case "sessions":
                    return Sessions(options);
                case "tone":
                    return Tone(options);
                case "spawn-tone":
                    return SpawnTone(options);
                case "selftest":
                    return SelfTest();
                case "set-mute":
                    return SetMuteCommand(options);
                default:
                    return Fail($"unknown command '{args[0]}'");
            }
        }
        catch (Exception ex)
        {
            return Fail($"{ex.GetType().Name}: {ex.Message}");
        }
    }

    private static int Fail(string message)
    {
        Console.WriteLine(JsonSerializer.Serialize(new { error = message }, Json));
        return 1;
    }

    private static Dictionary<string, string> ParseOptions(string[] args)
    {
        var options = new Dictionary<string, string>(StringComparer.Ordinal);
        for (var i = 0; i < args.Length; i++)
        {
            if (!args[i].StartsWith("--", StringComparison.Ordinal))
            {
                throw new ArgumentException($"unexpected argument '{args[i]}'");
            }

            var name = args[i][2..];
            options[name] = i + 1 < args.Length ? args[++i] : throw new ArgumentException($"--{name} needs a value");
        }

        return options;
    }

    private static int Seconds(Dictionary<string, string> options, int fallback)
        => options.TryGetValue("seconds", out var text) && int.TryParse(text, out var value) && value > 0 ? value : fallback;

    // ---- sessions ----

    private sealed record SessionRow(uint Pid, uint? Root, string State, bool? MuteFlag, float[] Channels, bool Muted, string Method);

    private static int Sessions(Dictionary<string, string> options)
    {
        var roots = new HashSet<uint>();
        if (options.TryGetValue("roots", out var rootsText))
        {
            foreach (var part in rootsText.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
            {
                roots.Add(uint.Parse(part));
            }
        }

        var parents = ParentMap();
        var rows = new List<SessionRow>();
        var defaultDevice = false;
        Exception? error = null;

        // Core Audio objects are used on this MTA thread only; the rows are plain data.
        var worker = new Thread(() =>
        {
            try
            {
                var enumerator = (IMMDeviceEnumerator)Activator.CreateInstance(Type.GetTypeFromCLSID(new Guid("BCDE0395-E52F-467C-8E3D-C4579291692E"))!)!;
                defaultDevice = enumerator.GetDefaultAudioEndpoint(ERender, EMultimedia, out var defaultEndpoint) == 0 && defaultEndpoint is not null;
                enumerator.EnumAudioEndpoints(ERender, DeviceStateActive, out var devices);
                devices.GetCount(out var deviceCount);
                for (uint i = 0; i < deviceCount; i++)
                {
                    devices.Item(i, out var device);
                    var iid = typeof(IAudioSessionManager2).GUID;
                    device.Activate(ref iid, ClsctxAll, IntPtr.Zero, out var manager);
                    ((IAudioSessionManager2)manager).GetSessionEnumerator(out var sessions);
                    sessions.GetCount(out var count);
                    for (var j = 0; j < count; j++)
                    {
                        // A session whose process ends between the enumeration and the read throws; it is gone, so it is skipped, not an error of the whole reading.
                        try
                        {
                            sessions.GetSession(j, out var control);
                            rows.Add(ReadSession(control, parents, roots));
                        }
                        catch (COMException)
                        {
                        }
                    }
                }
            }
            catch (Exception ex)
            {
                error = ex;
            }
        });
        worker.SetApartmentState(ApartmentState.MTA);
        worker.Start();
        worker.Join();
        if (error is not null)
        {
            return Fail($"{error.GetType().Name}: {error.Message}");
        }

        Console.WriteLine(JsonSerializer.Serialize(new
        {
            defaultRenderDevice = defaultDevice,
            sessions = rows.Select(r => new { pid = r.Pid, root = r.Root, state = r.State, muteFlag = r.MuteFlag, channels = r.Channels, muted = r.Muted, method = r.Method }),
        }, Json));
        return 0;
    }

    private static SessionRow ReadSession(IAudioSessionControl2 control, Dictionary<uint, uint> parents, HashSet<uint> roots)
    {
        control.GetProcessId(out var pid);
        control.GetState(out var state);
        bool? muteFlag = null;
        var method = "channel";
        if (control is ISimpleAudioVolume simple)
        {
            method = "simple";
            simple.GetMute(out var flag);
            muteFlag = flag;
        }

        var channels = Array.Empty<float>();
        if (control is IChannelAudioVolume volume)
        {
            volume.GetChannelCount(out var count);
            channels = new float[count];
            if (count > 0)
            {
                volume.GetAllVolumes(count, channels);
            }
        }

        var allZero = channels.Length > 0 && channels.All(level => level == 0f);
        var stateName = state switch { 0 => "inactive", 1 => "active", 2 => "expired", _ => "unknown" };
        return new SessionRow(pid, NearestRoot(pid, parents, roots), stateName, muteFlag, channels, muteFlag == true || allZero, method);
    }

    private static uint? NearestRoot(uint pid, Dictionary<uint, uint> parents, HashSet<uint> roots)
    {
        var current = pid;
        for (var depth = 0; depth < MaxChainDepth; depth++)
        {
            if (roots.Contains(current))
            {
                return current;
            }

            if (!parents.TryGetValue(current, out var parent) || parent == 0 || parent == current)
            {
                return null;
            }

            current = parent;
        }

        return null;
    }

    private static Dictionary<uint, uint> ParentMap()
    {
        var map = new Dictionary<uint, uint>();
        var snapshot = CreateToolhelp32Snapshot(Th32csSnapProcess, 0);
        if (snapshot == new IntPtr(-1))
        {
            return map;
        }

        try
        {
            var entry = new ProcessEntry32 { dwSize = (uint)Marshal.SizeOf<ProcessEntry32>(), szExeFile = string.Empty };
            for (var ok = Process32FirstW(snapshot, ref entry); ok; ok = Process32NextW(snapshot, ref entry))
            {
                map[entry.th32ProcessID] = entry.th32ParentProcessID;
            }
        }
        finally
        {
            _ = CloseHandle(snapshot);
        }

        return map;
    }

    // ---- tone ----

    private static int Tone(Dictionary<string, string> options)
    {
        const int sampleRate = 44100;
        const double frequency = 440.0;
        const double amplitude = 0.05 * 32767; // gain 0.05, as tools/fixtures/harness-audio.html
        var samples = new short[sampleRate]; // one second holds a whole number of 440 Hz cycles, so the loop has no click
        for (var i = 0; i < samples.Length; i++)
        {
            samples[i] = (short)(amplitude * Math.Sin(2 * Math.PI * frequency * i / sampleRate));
        }

        var dataBytes = samples.Length * 2;
        var wav = new byte[44 + dataBytes];
        using (var stream = new MemoryStream(wav))
        using (var writer = new BinaryWriter(stream))
        {
            writer.Write("RIFF"u8);
            writer.Write(36 + dataBytes);
            writer.Write("WAVEfmt "u8);
            writer.Write(16);
            writer.Write((short)1); // PCM
            writer.Write((short)1); // mono
            writer.Write(sampleRate);
            writer.Write(sampleRate * 2);
            writer.Write((short)2);
            writer.Write((short)16);
            writer.Write("data"u8);
            writer.Write(dataBytes);
            foreach (var sample in samples)
            {
                writer.Write(sample);
            }
        }

        var pinned = GCHandle.Alloc(wav, GCHandleType.Pinned); // SND_ASYNC plays from this memory after PlaySound returns
        try
        {
            if (!PlaySoundW(pinned.AddrOfPinnedObject(), IntPtr.Zero, SndMemory | SndAsync | SndLoop | SndNoDefault))
            {
                return Fail($"PlaySound failed: {Marshal.GetLastWin32Error()}");
            }

            Thread.Sleep(TimeSpan.FromSeconds(Seconds(options, 10)));
            _ = PlaySoundW(IntPtr.Zero, IntPtr.Zero, 0);
        }
        finally
        {
            pinned.Free();
        }

        return 0;
    }

    // ---- selftest ----

    private static readonly Guid SelfTestContext = new("5E1F7A62-3B1C-4C3D-9E0A-0A10B10C0A11");

    private static int SelfTest()
    {
        var exe = Environment.ProcessPath ?? throw new InvalidOperationException("no process path");
        // The child outlives every wait below (4 s + 2 x 2 s plus the reads); its output is discarded so it cannot mix into the JSON of this command.
        using var child = System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo(exe, "tone --seconds 20") { CreateNoWindow = true, UseShellExecute = false, RedirectStandardOutput = true, RedirectStandardError = true })
            ?? throw new InvalidOperationException("could not start the tone child");
        try
        {
            var steps = new List<string>();
            if (!WaitFor(() => ReadChild(child.Id) is not null, TimeSpan.FromSeconds(4)))
            {
                return Fail($"selftest: the tone child {child.Id} has no session in the mixer after 4 s");
            }

            // Windows remembers a mute per application, and every tone child is this exe: a tone left muted by an earlier run starts muted. The test starts from unmuted.
            if (!WriteChild(child.Id, false, out _) || !WaitFor(() => ReadChild(child.Id) is { Muted: false }, TimeSpan.FromSeconds(2)))
            {
                return Fail($"selftest: the session of {child.Id} could not be set unmuted before the test (no ISimpleAudioVolume on it, the call failed, or the reading does not follow)");
            }

            foreach (var mute in new[] { true, false })
            {
                if (!WriteChild(child.Id, mute, out var how))
                {
                    return Fail($"selftest: the mute flag of the session of {child.Id} could not be set: it does not answer ISimpleAudioVolume or the call failed ({string.Join("; ", steps)})");
                }

                var followed = WaitFor(() => ReadChild(child.Id) is { } row && row.Muted == mute, TimeSpan.FromSeconds(2));
                var after = ReadChild(child.Id);
                if (after is null)
                {
                    return Fail($"selftest: the session of {child.Id} vanished from the mixer ({string.Join("; ", steps)})");
                }

                steps.Add($"set mute={mute} by {how}: read muteFlag={after.MuteFlag?.ToString() ?? "null"} channels=[{string.Join(",", after.Channels)}] muted={after.Muted}");
                if (!followed)
                {
                    return Fail($"selftest: sessions does not read muted={mute} after it was set by {how} ({string.Join("; ", steps)})");
                }
            }

            Console.WriteLine(JsonSerializer.Serialize(new { ok = true, steps }, Json));
            return 0;
        }
        finally
        {
            try
            {
                // A failed step may leave the child muted, and Windows would carry that mute to the next tone of this exe.
                _ = WriteChild(child.Id, false, out _);
                child.Kill();
            }
            catch (Exception ex) when (ex is InvalidOperationException or COMException or System.ComponentModel.Win32Exception)
            {
                _ = ex;
            }
        }
    }

    private static int SetMuteCommand(Dictionary<string, string> options)
    {
        if (!options.TryGetValue("pid", out var pidText) || !int.TryParse(pidText, out var pid) || pid <= 0)
        {
            return Fail("set-mute: --pid <process id> is required");
        }

        if (!options.TryGetValue("mute", out var muteText) || !bool.TryParse(muteText, out var mute))
        {
            return Fail("set-mute: --mute true|false is required");
        }

        var sessions = 0;
        OnMta(control =>
        {
            control.GetProcessId(out var sessionPid);
            if (sessionPid == (uint)pid && control is ISimpleAudioVolume simple)
            {
                var context = SelfTestContext;
                simple.SetMute(mute, ref context);
                sessions++;
            }
        });
        if (sessions == 0)
        {
            return Fail($"set-mute: no session of {pid} answers ISimpleAudioVolume");
        }

        Console.WriteLine(JsonSerializer.Serialize(new { pid, mute, sessions }, Json));
        return 0;
    }

    private static bool WaitFor(Func<bool> condition, TimeSpan timeout)
    {
        var deadline = DateTime.UtcNow + timeout;
        while (true)
        {
            if (condition())
            {
                return true;
            }

            if (DateTime.UtcNow >= deadline)
            {
                return false;
            }

            Thread.Sleep(150);
        }
    }

    private static SessionRow? ReadChild(int pid)
    {
        SessionRow? found = null;
        var parents = ParentMap();
        OnMta(control =>
        {
            control.GetProcessId(out var sessionPid);
            if (sessionPid == (uint)pid)
            {
                found = ReadSession(control, parents, new HashSet<uint>());
            }
        });
        return found;
    }

    private static bool WriteChild(int pid, bool mute, out string how)
    {
        var done = false;
        var method = "none";
        OnMta(control =>
        {
            control.GetProcessId(out var sessionPid);
            if (sessionPid != (uint)pid)
            {
                return;
            }

            // Only the mute flag: it is what the product writes (CoreAudioSessionBackend.TrySetMute) when the session answers ISimpleAudioVolume, and every Windows 11
            // build seen answers it (26300 included). A session that does not answer it fails the selftest by name, so a wrong interface id here cannot hide behind the
            // channel-volume reading.
            var context = SelfTestContext;
            if (control is ISimpleAudioVolume simple)
            {
                simple.SetMute(mute, ref context);
                method = "flag";
                done = true;
            }
        });
        how = method;
        return done;
    }

    /// <summary>Runs <paramref name="visit"/> for every session of every active render device on an MTA thread; an error of the enumeration is rethrown here.</summary>
    private static void OnMta(Action<IAudioSessionControl2> visit)
    {
        Exception? error = null;
        var worker = new Thread(() =>
        {
            try
            {
                var enumerator = (IMMDeviceEnumerator)Activator.CreateInstance(Type.GetTypeFromCLSID(new Guid("BCDE0395-E52F-467C-8E3D-C4579291692E"))!)!;
                enumerator.EnumAudioEndpoints(ERender, DeviceStateActive, out var devices);
                devices.GetCount(out var deviceCount);
                for (uint i = 0; i < deviceCount; i++)
                {
                    devices.Item(i, out var device);
                    var iid = typeof(IAudioSessionManager2).GUID;
                    device.Activate(ref iid, ClsctxAll, IntPtr.Zero, out var manager);
                    ((IAudioSessionManager2)manager).GetSessionEnumerator(out var sessions);
                    sessions.GetCount(out var count);
                    for (var j = 0; j < count; j++)
                    {
                        // A session that ends between the enumeration and the read is skipped.
                        try
                        {
                            sessions.GetSession(j, out var control);
                            visit(control);
                        }
                        catch (COMException)
                        {
                        }
                    }
                }
            }
            catch (Exception ex)
            {
                error = ex;
            }
        });
        worker.SetApartmentState(ApartmentState.MTA);
        worker.Start();
        worker.Join();
        if (error is not null)
        {
            throw error;
        }
    }

    // ---- spawn-tone ----

    private static int SpawnTone(Dictionary<string, string> options)
    {
        if (!options.TryGetValue("parent", out var parentText) || !uint.TryParse(parentText, out var parentPid))
        {
            return Fail("spawn-tone needs --parent <pid>");
        }

        var exe = Environment.ProcessPath ?? throw new InvalidOperationException("no process path");
        var parent = OpenProcess(ProcessCreateProcess, false, parentPid);
        if (parent == IntPtr.Zero)
        {
            return Fail($"OpenProcess({parentPid}) failed: {Win32Message(Marshal.GetLastWin32Error())}");
        }

        var attributeList = IntPtr.Zero;
        var parentBox = IntPtr.Zero;
        try
        {
            var size = IntPtr.Zero;
            _ = InitializeProcThreadAttributeList(IntPtr.Zero, 1, 0, ref size);
            attributeList = Marshal.AllocHGlobal(size);
            if (!InitializeProcThreadAttributeList(attributeList, 1, 0, ref size))
            {
                return Fail($"InitializeProcThreadAttributeList failed: {Win32Message(Marshal.GetLastWin32Error())}");
            }

            parentBox = Marshal.AllocHGlobal(IntPtr.Size);
            Marshal.WriteIntPtr(parentBox, parent);
            if (!UpdateProcThreadAttribute(attributeList, 0, new IntPtr(ProcThreadAttributeParentProcess), parentBox, new IntPtr(IntPtr.Size), IntPtr.Zero, IntPtr.Zero))
            {
                return Fail($"UpdateProcThreadAttribute failed: {Win32Message(Marshal.GetLastWin32Error())}");
            }

            var startup = new StartupInfoEx { lpAttributeList = attributeList };
            startup.StartupInfo.cb = (uint)Marshal.SizeOf<StartupInfoEx>();
            var commandLine = new System.Text.StringBuilder($"\"{exe}\" tone --seconds {Seconds(options, 10)}");
            if (!CreateProcessW(exe, commandLine, IntPtr.Zero, IntPtr.Zero, false, ExtendedStartupInfoPresent | CreateNoWindow, IntPtr.Zero, null, ref startup, out var info))
            {
                return Fail($"CreateProcess under {parentPid} failed: {Win32Message(Marshal.GetLastWin32Error())}");
            }

            _ = CloseHandle(info.hThread);
            _ = CloseHandle(info.hProcess);
            Console.WriteLine(JsonSerializer.Serialize(new { pid = info.dwProcessId }, Json));
            return 0;
        }
        finally
        {
            if (attributeList != IntPtr.Zero)
            {
                DeleteProcThreadAttributeList(attributeList);
                Marshal.FreeHGlobal(attributeList);
            }

            if (parentBox != IntPtr.Zero)
            {
                Marshal.FreeHGlobal(parentBox);
            }

            _ = CloseHandle(parent);
        }
    }

    private static string Win32Message(int code) => $"{code} {new System.ComponentModel.Win32Exception(code).Message}";

    // ---- Core Audio COM (the layout follows spike/win/AudioMute.cs; nothing here writes) ----

    private const int ERender = 0;
    private const int EMultimedia = 1;
    private const int DeviceStateActive = 1;
    private const int ClsctxAll = 23;

    [ComImport, Guid("A95664D2-9614-4F35-A746-DE8DB63617E6"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    private interface IMMDeviceEnumerator
    {
        void EnumAudioEndpoints(int dataFlow, int stateMask, out IMMDeviceCollection devices);

        [PreserveSig]
        int GetDefaultAudioEndpoint(int dataFlow, int role, out IMMDevice? endpoint);
    }

    [ComImport, Guid("0BD7A1BE-7A1A-44DB-8397-CC5392387B5E"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    private interface IMMDeviceCollection
    {
        void GetCount(out uint count);

        void Item(uint index, out IMMDevice device);
    }

    [ComImport, Guid("D666063F-1587-4E43-81F1-B948E807363F"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    private interface IMMDevice
    {
        void Activate(ref Guid iid, int clsCtx, IntPtr activationParams, [MarshalAs(UnmanagedType.IUnknown)] out object iface);
    }

    [ComImport, Guid("77AA99A0-1BD6-484F-8BC7-2C654C9A9B6F"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    private interface IAudioSessionManager2
    {
        void GetAudioSessionControl(IntPtr sessionGuid, int flags, out IntPtr control);

        void GetSimpleAudioVolume(IntPtr sessionGuid, int flags, out IntPtr volume);

        void GetSessionEnumerator(out IAudioSessionEnumerator sessions);
    }

    [ComImport, Guid("E2F5BB11-0570-40CA-ACDD-3AA01277DEE8"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    private interface IAudioSessionEnumerator
    {
        void GetCount(out int count);

        void GetSession(int index, out IAudioSessionControl2 session);
    }

    [ComImport, Guid("BFB7FF88-7239-4FC9-8FA2-07C950BE9C6D"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    private interface IAudioSessionControl2
    {
        void GetState(out int state);

        void GetDisplayName([MarshalAs(UnmanagedType.LPWStr)] out string name);

        void SetDisplayName([MarshalAs(UnmanagedType.LPWStr)] string name, ref Guid context);

        void GetIconPath([MarshalAs(UnmanagedType.LPWStr)] out string path);

        void SetIconPath([MarshalAs(UnmanagedType.LPWStr)] string path, ref Guid context);

        void GetGroupingParam(out Guid param);

        void SetGroupingParam(ref Guid param, ref Guid context);

        void RegisterAudioSessionNotification(IntPtr client);

        void UnregisterAudioSessionNotification(IntPtr client);

        void GetSessionIdentifier([MarshalAs(UnmanagedType.LPWStr)] out string id);

        void GetSessionInstanceIdentifier([MarshalAs(UnmanagedType.LPWStr)] out string id);

        void GetProcessId(out uint pid);
    }

    // IID of ISimpleAudioVolume (audioclient.h). Ticket 10.11: this probe and spike/win/AudioMute.cs once carried 6F187E86F7F2 here (a mistyped tail), so the
    // session never answered the QueryInterface and every session read as unmuted whatever the product had set.
    [ComImport, Guid("87CE5498-68D6-44E5-9215-6DA47EF883D8"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    private interface ISimpleAudioVolume
    {
        void SetMasterVolume(float level, ref Guid context);

        void GetMasterVolume(out float level);

        void SetMute([MarshalAs(UnmanagedType.Bool)] bool mute, ref Guid context);

        void GetMute([MarshalAs(UnmanagedType.Bool)] out bool mute);
    }

    [ComImport, Guid("1C158861-B533-4B30-B1CF-E853E51C59B8"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    private interface IChannelAudioVolume
    {
        void GetChannelCount(out uint count);

        void SetChannelVolume(uint index, float level, ref Guid context);

        void GetChannelVolume(uint index, out float level);

        void SetAllVolumes(uint count, [MarshalAs(UnmanagedType.LPArray)] float[] levels, ref Guid context);

        void GetAllVolumes(uint count, [MarshalAs(UnmanagedType.LPArray), Out] float[] levels);
    }

    // ---- Win32 ----

    private const uint Th32csSnapProcess = 2;
    private const uint SndAsync = 0x1;
    private const uint SndNoDefault = 0x2;
    private const uint SndMemory = 0x4;
    private const uint SndLoop = 0x8;
    private const uint ProcessCreateProcess = 0x0080;
    private const uint ExtendedStartupInfoPresent = 0x00080000;
    private const uint CreateNoWindow = 0x08000000;
    private const long ProcThreadAttributeParentProcess = 0x00020000;

    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    private struct ProcessEntry32
    {
        public uint dwSize;
        public uint cntUsage;
        public uint th32ProcessID;
        public IntPtr th32DefaultHeapID;
        public uint th32ModuleID;
        public uint cntThreads;
        public uint th32ParentProcessID;
        public int pcPriClassBase;
        public uint dwFlags;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 260)]
        public string szExeFile;
    }

    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    private struct StartupInfo
    {
        public uint cb;
        public string? lpReserved;
        public string? lpDesktop;
        public string? lpTitle;
        public uint dwX;
        public uint dwY;
        public uint dwXSize;
        public uint dwYSize;
        public uint dwXCountChars;
        public uint dwYCountChars;
        public uint dwFillAttribute;
        public uint dwFlags;
        public ushort wShowWindow;
        public ushort cbReserved2;
        public IntPtr lpReserved2;
        public IntPtr hStdInput;
        public IntPtr hStdOutput;
        public IntPtr hStdError;
    }

    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    private struct StartupInfoEx
    {
        public StartupInfo StartupInfo;
        public IntPtr lpAttributeList;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct ProcessInformation
    {
        public IntPtr hProcess;
        public IntPtr hThread;
        public uint dwProcessId;
        public uint dwThreadId;
    }

    [DllImport("kernel32.dll", SetLastError = true)]
    private static extern IntPtr CreateToolhelp32Snapshot(uint flags, uint processId);

    [DllImport("kernel32.dll", CharSet = CharSet.Unicode)]
    private static extern bool Process32FirstW(IntPtr snapshot, ref ProcessEntry32 entry);

    [DllImport("kernel32.dll", CharSet = CharSet.Unicode)]
    private static extern bool Process32NextW(IntPtr snapshot, ref ProcessEntry32 entry);

    [DllImport("kernel32.dll")]
    private static extern bool CloseHandle(IntPtr handle);

    [DllImport("kernel32.dll", SetLastError = true)]
    private static extern IntPtr OpenProcess(uint access, bool inherit, uint processId);

    [DllImport("kernel32.dll", SetLastError = true)]
    private static extern bool InitializeProcThreadAttributeList(IntPtr list, int count, int flags, ref IntPtr size);

    [DllImport("kernel32.dll", SetLastError = true)]
    private static extern bool UpdateProcThreadAttribute(IntPtr list, uint flags, IntPtr attribute, IntPtr value, IntPtr size, IntPtr previous, IntPtr returnSize);

    [DllImport("kernel32.dll")]
    private static extern void DeleteProcThreadAttributeList(IntPtr list);

    [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
    private static extern bool CreateProcessW(
        string applicationName,
        System.Text.StringBuilder commandLine,
        IntPtr processAttributes,
        IntPtr threadAttributes,
        bool inheritHandles,
        uint creationFlags,
        IntPtr environment,
        string? currentDirectory,
        ref StartupInfoEx startupInfo,
        out ProcessInformation processInformation);

    [DllImport("winmm.dll", EntryPoint = "PlaySoundW", SetLastError = true)]
    private static extern bool PlaySoundW(IntPtr sound, IntPtr module, uint flags);
}
