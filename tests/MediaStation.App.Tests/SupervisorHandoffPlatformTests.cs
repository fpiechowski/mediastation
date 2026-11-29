using System.ComponentModel;
using System.IO;
using System.Security.AccessControl;
using System.Security.Principal;
using System.Threading;
using MediaStation.App.Supervise;
using MediaStation.Core.Supervise;

namespace MediaStation.App.Tests;

/// <summary>The platform side of the handoff that needs no Task Scheduler (ticket 11.11): the start info of the new supervisor and the request file.</summary>
public sealed class SupervisorHandoffPlatformTests : IDisposable
{
    private readonly string _staging = Path.Combine(Path.GetTempPath(), "ms-plat-" + Guid.NewGuid().ToString("N"));

    public void Dispose()
    {
        if (Directory.Exists(_staging))
        {
            Directory.Delete(_staging, recursive: true);
        }
    }

    private const uint CreateNoWindow = 0x08000000;

    private static readonly KeyValuePair<string, string>[] SomeEnvironment =
    [
        new("PATH", @"C:\Windows"),
        new("MEDIASTATION_SUPERVISOR_PID", "999"),
        new("Zed", "z"),
        new("alpha", "a"),
    ];

    [Fact]
    public void The_start_with_a_breakaway_has_the_flag_and_the_unicode_environment_and_no_inherited_handles()
    {
        var spec = SupervisorStart.CreateSpec(@"C:\i\1.0.1\MediaStation.exe", @"C:\i\1.0.1", ["--supervise", "--rollback-to", "1.0.0"], SomeEnvironment, breakaway: true);

        Assert.Equal(@"C:\i\1.0.1\MediaStation.exe", spec.ExePath);
        Assert.Equal(@"C:\i\1.0.1", spec.WorkingDirectory);
        Assert.Equal(@"C:\i\1.0.1\MediaStation.exe --supervise --rollback-to 1.0.0", spec.CommandLine);
        Assert.Equal(SupervisorStart.CreateBreakawayFromJob | SupervisorStart.CreateUnicodeEnvironment, spec.CreationFlags);
        Assert.Equal(0x01000000u | 0x00000400u, spec.CreationFlags);
        Assert.False(spec.InheritHandles);
        Assert.True(spec.Breakaway);
    }

    [Fact]
    public void The_plain_start_has_no_breakaway_flag()
    {
        var spec = SupervisorStart.CreateSpec(@"C:\i\1.0.1\MediaStation.exe", @"C:\i\1.0.1", ["--supervise"], SomeEnvironment, breakaway: false);

        Assert.Equal(SupervisorStart.CreateUnicodeEnvironment, spec.CreationFlags);
        Assert.Equal(0u, spec.CreationFlags & SupervisorStart.CreateBreakawayFromJob);
        Assert.False(spec.InheritHandles);
        Assert.False(spec.Breakaway);
    }

    [Fact]
    public void The_new_supervisor_does_not_inherit_the_supervisor_variable_and_keeps_the_other_variables()
    {
        var spec = SupervisorStart.CreateSpec(@"C:\i\1.0.1\MediaStation.exe", @"C:\i\1.0.1", ["--supervise"], SomeEnvironment, breakaway: true);

        Assert.False(spec.Environment.ContainsKey(SupervisedChild.EnvironmentVariable));
        Assert.False(spec.Environment.ContainsKey("mediastation_supervisor_pid"));
        Assert.Equal(@"C:\Windows", spec.Environment["PATH"]);
        Assert.Equal("z", spec.Environment["Zed"]);
        Assert.Equal("a", spec.Environment["alpha"]);
        Assert.Equal(3, spec.Environment.Count);
    }

    [Fact]
    public void The_environment_of_this_process_is_the_source_of_the_start_and_loses_only_the_supervisor_variable()
    {
        var previous = Environment.GetEnvironmentVariable(SupervisedChild.EnvironmentVariable);
        Environment.SetEnvironmentVariable(SupervisedChild.EnvironmentVariable, "999");
        try
        {
            var spec = SupervisorStart.CreateSpec(@"C:\i\1.0.1\MediaStation.exe", @"C:\i\1.0.1", ["--supervise"], SupervisorStart.CurrentEnvironment(), breakaway: true);

            Assert.False(spec.Environment.ContainsKey(SupervisedChild.EnvironmentVariable));
            Assert.True(spec.Environment.ContainsKey("PATH"));
        }
        finally
        {
            Environment.SetEnvironmentVariable(SupervisedChild.EnvironmentVariable, previous);
        }
    }

    [Fact]
    public void The_environment_block_is_sorted_by_name_and_ends_with_two_nul_characters()
    {
        var spec = SupervisorStart.CreateSpec(@"C:\i\1.0.1\MediaStation.exe", @"C:\i\1.0.1", [], SomeEnvironment, breakaway: false);

        Assert.Equal("alpha=a\0PATH=C:\\Windows\0Zed=z\0\0", SupervisorStart.EnvironmentBlock(spec.Environment));
        Assert.Equal("\0\0", SupervisorStart.EnvironmentBlock(new Dictionary<string, string>()));
    }

    [Theory]
    [InlineData(@"C:\i\M.exe", new string[0], @"C:\i\M.exe")]
    [InlineData(@"C:\Program Files\MS\M.exe", new string[0], @"""C:\Program Files\MS\M.exe""")]
    [InlineData(@"C:\i\M.exe", new[] { "--supervise", "--rollback-to", "1.0.0" }, @"C:\i\M.exe --supervise --rollback-to 1.0.0")]
    [InlineData(@"C:\i\M.exe", new[] { "" }, @"C:\i\M.exe """"")]
    [InlineData(@"C:\i\M.exe", new[] { "a b" }, @"C:\i\M.exe ""a b""")]
    [InlineData(@"C:\i\M.exe", new[] { "a\"b" }, @"C:\i\M.exe ""a\""b""")]
    [InlineData(@"C:\i\M.exe", new[] { @"C:\dir with space\" }, @"C:\i\M.exe ""C:\dir with space\\""")]
    [InlineData(@"C:\i\M.exe", new[] { @"a\""b" }, @"C:\i\M.exe ""a\\\""b""")]
    [InlineData(@"C:\i\M.exe", new[] { @"C:\no\space\" }, @"C:\i\M.exe C:\no\space\")]
    public void The_command_line_is_quoted_as_the_argument_list_of_a_process_start_is(string exe, string[] arguments, string expected)
    {
        var spec = SupervisorStart.CreateSpec(exe, @"C:\i", arguments, [], breakaway: false);

        Assert.Equal(expected, spec.CommandLine);
    }

    [Fact]
    public void The_first_try_to_start_the_new_supervisor_has_the_breakaway_and_a_success_keeps_it()
    {
        var specs = new List<SupervisorStartSpec>();
        var platform = new SupervisorHandoffPlatform(_staging, spec =>
        {
            specs.Add(spec);
            return new FakeNewSupervisor(spec.Breakaway);
        });

        using var next = platform.StartSupervisor(@"C:\i\1.0.1\MediaStation.exe", @"C:\i\1.0.1", ["--supervise", "--rollback-to", "1.0.0"]);

        var spec = Assert.Single(specs);
        Assert.True(spec.Breakaway);
        Assert.NotEqual(0u, spec.CreationFlags & SupervisorStart.CreateBreakawayFromJob);
        Assert.False(spec.Environment.ContainsKey(SupervisedChild.EnvironmentVariable));
        Assert.Equal(@"C:\i\1.0.1\MediaStation.exe --supervise --rollback-to 1.0.0", spec.CommandLine);
        Assert.True(next.Breakaway);
        Assert.Null(next.BreakawayRefusedError);
    }

    [Fact]
    public void A_refused_breakaway_gets_exactly_one_plain_start_and_says_so()
    {
        var specs = new List<SupervisorStartSpec>();
        var platform = new SupervisorHandoffPlatform(_staging, spec =>
        {
            specs.Add(spec);
            return spec.Breakaway ? throw new Win32Exception(5) : new FakeNewSupervisor(false);
        });

        using var next = platform.StartSupervisor(@"C:\i\1.0.1\MediaStation.exe", @"C:\i\1.0.1", ["--supervise"]);

        Assert.Equal([true, false], specs.Select(spec => spec.Breakaway));
        Assert.Equal(0u, specs[1].CreationFlags & SupervisorStart.CreateBreakawayFromJob);
        Assert.False(specs[1].Environment.ContainsKey(SupervisedChild.EnvironmentVariable));
        Assert.Equal(specs[0].CommandLine, specs[1].CommandLine);
        Assert.Equal(specs[0].WorkingDirectory, specs[1].WorkingDirectory);
        Assert.False(next.Breakaway);
        Assert.Equal(5, next.BreakawayRefusedError);
        Assert.Equal(4242, next.Id);
    }

    [Fact]
    public void Another_error_than_access_denied_gets_no_second_try()
    {
        var calls = 0;
        var platform = new SupervisorHandoffPlatform(_staging, _ =>
        {
            calls++;
            throw new Win32Exception(2);
        });

        var error = Assert.Throws<Win32Exception>(() => platform.StartSupervisor(@"C:\i\1.0.1\MediaStation.exe", @"C:\i\1.0.1", ["--supervise"]));

        Assert.Equal(2, error.NativeErrorCode);
        Assert.Equal(1, calls);
    }

    [Fact]
    public void A_plain_start_that_fails_after_a_refusal_goes_on_as_the_exception()
    {
        var calls = 0;
        var platform = new SupervisorHandoffPlatform(_staging, spec =>
        {
            calls++;
            throw new Win32Exception(spec.Breakaway ? 5 : 193);
        });

        var error = Assert.Throws<Win32Exception>(() => platform.StartSupervisor(@"C:\i\1.0.1\MediaStation.exe", @"C:\i\1.0.1", ["--supervise"]));

        Assert.Equal(193, error.NativeErrorCode);
        Assert.Equal(2, calls);
    }

    [Fact]
    public void A_named_readiness_event_made_from_a_name_is_the_event_of_that_name()
    {
        var pid = 1_000_000_000 + Random.Shared.Next(1, 100_000_000);
        var name = SupervisedChild.ConfigBlockedEventName(pid);
        using var wrapper = new NamedReadinessEvent(name);

        Assert.True(EventWaitHandle.TryOpenExisting(name, out var opened));
        using (opened)
        {
            opened.Set();
        }

        Assert.True(wrapper.IsSet);
        // The readiness event of the same supervisor is another object.
        Assert.False(new SupervisorHandoffPlatform(_staging).ReadyEventExists(pid));
    }

    [Fact]
    public void The_readiness_event_of_a_supervisor_is_found_by_its_name_and_not_kept_alive_by_the_look()
    {
        var pid = 1_000_000_000 + Random.Shared.Next(1, 100_000_000);
        var platform = new SupervisorHandoffPlatform(_staging);
        Assert.False(platform.ReadyEventExists(pid));

        var created = new EventWaitHandle(false, EventResetMode.ManualReset, SupervisedChild.ReadyEventName(pid));
        Assert.True(platform.ReadyEventExists(pid));
        Assert.False(platform.ReadyEventExists(pid + 1));

        created.Dispose();
        Assert.False(platform.ReadyEventExists(pid));
    }

    [Fact]
    public void A_readiness_event_whose_acl_refuses_the_open_still_counts_as_there()
    {
        // Review 14.2: the event exists, so the new supervisor lives; an ACL that grants only Synchronize must not turn the proof of life into a timeout and a kill.
        var pid = 1_000_000_000 + Random.Shared.Next(1, 100_000_000);
        var security = new EventWaitHandleSecurity();
        security.AddAccessRule(new EventWaitHandleAccessRule(WindowsIdentity.GetCurrent().User!, EventWaitHandleRights.Synchronize, AccessControlType.Allow));
        using var created = EventWaitHandleAcl.Create(false, EventResetMode.ManualReset, SupervisedChild.ReadyEventName(pid), out var createdNew, security);
        Assert.True(createdNew);
        Assert.Throws<UnauthorizedAccessException>(() => EventWaitHandle.TryOpenExisting(SupervisedChild.ReadyEventName(pid), out _));

        Assert.True(new SupervisorHandoffPlatform(_staging).ReadyEventExists(pid));
    }

    [Fact]
    public async Task CreateProcess_starts_the_process_of_the_spec_and_the_handle_gives_its_exit_code()
    {
        var spec = CmdExit(7, breakaway: false);

        using var process = SupervisorStart.Start(spec);
        var code = await process.WaitForExitAsync(CancellationToken.None).WaitAsync(TimeSpan.FromSeconds(30), TestContext.Current.CancellationToken);

        Assert.Equal(7, code);
        Assert.True(process.HasExited);
        Assert.Equal(7, process.ExitCode);
        Assert.True(process.Id > 0);
        Assert.False(process.Breakaway);
    }

    [Fact]
    public async Task The_new_process_gets_the_environment_the_folder_and_the_arguments_of_the_spec_and_not_the_supervisor_variable()
    {
        // A batch file in the working folder tells what the process saw: the folder it runs in, an added variable, the variable of the supervisor that must be gone, and its first argument.
        var folder = Path.Combine(_staging, "probe folder");
        Directory.CreateDirectory(folder);
        File.WriteAllLines(
            Path.Combine(folder, "probe.cmd"),
            [
                "@echo off",
                "for %%I in (.) do if /i not \"%%~nxI\"==\"probe folder\" exit 9",
                "if defined MEDIASTATION_SUPERVISOR_PID exit 5",
                "if not \"%MS_PROBE%\"==\"x\" exit 8",
                "if not \"%~1\"==\"a b\" exit 6",
                "exit 7",
            ]);
        var environment = SupervisorStart.CurrentEnvironment()
            .Where(pair => !string.Equals(pair.Key, "MS_PROBE", StringComparison.OrdinalIgnoreCase))
            .Append(new KeyValuePair<string, string>("MS_PROBE", "x"))
            .Append(new KeyValuePair<string, string>(SupervisedChild.EnvironmentVariable, "999"));
        var cmd = Environment.GetEnvironmentVariable("ComSpec") ?? @"C:\Windows\System32\cmd.exe";
        var spec = SupervisorStart.CreateSpec(cmd, folder, ["/c", @".\probe.cmd", "a b"], environment, breakaway: false);

        using var process = SupervisorStart.Start(spec with { CreationFlags = spec.CreationFlags | CreateNoWindow });
        var code = await process.WaitForExitAsync(CancellationToken.None).WaitAsync(TimeSpan.FromSeconds(30), TestContext.Current.CancellationToken);

        Assert.Equal(7, code);
    }

    [Fact]
    public async Task Kill_ends_only_the_process_of_the_handle_and_the_handle_gives_its_exit_code()
    {
        // ping.exe itself, not through cmd.exe: the killed process has no child left behind (review 14.2).
        var ping = Path.Combine(Environment.SystemDirectory, "PING.EXE");
        var spec = SupervisorStart.CreateSpec(ping, Path.GetTempPath(), ["-n", "8", "127.0.0.1"], SupervisorStart.CurrentEnvironment(), breakaway: false);

        using var process = SupervisorStart.Start(spec with { CreationFlags = spec.CreationFlags | CreateNoWindow });
        Assert.False(process.HasExited);

        process.Kill();
        var code = await process.WaitForExitAsync(CancellationToken.None).WaitAsync(TimeSpan.FromSeconds(30), TestContext.Current.CancellationToken);

        Assert.Equal(1, code);
        Assert.True(process.HasExited);
    }

    [Fact]
    public async Task A_start_with_a_breakaway_either_starts_or_is_refused_with_access_denied()
    {
        // The job of the test host may forbid the breakaway; both outcomes are a correct answer of CreateProcess, and the platform handles the second one.
        var spec = CmdExit(7, breakaway: true);

        INewSupervisor process;
        try
        {
            process = SupervisorStart.Start(spec);
        }
        catch (Win32Exception ex)
        {
            Assert.Equal(SupervisorStart.ErrorAccessDenied, ex.NativeErrorCode);
            return;
        }

        using (process)
        {
            var code = await process.WaitForExitAsync(CancellationToken.None).WaitAsync(TimeSpan.FromSeconds(30), TestContext.Current.CancellationToken);

            Assert.Equal(7, code);
            Assert.True(process.Breakaway);
        }
    }

    [Fact]
    public void A_process_that_cannot_be_started_is_a_win32_exception_with_its_error()
    {
        var spec = SupervisorStart.CreateSpec(Path.Combine(_staging, "missing", "none.exe"), Path.GetTempPath(), [], SupervisorStart.CurrentEnvironment(), breakaway: false);

        var error = Assert.Throws<Win32Exception>(() => SupervisorStart.Start(spec));

        Assert.Equal(3, error.NativeErrorCode);
    }

    private static SupervisorStartSpec CmdExit(int code, bool breakaway)
    {
        var cmd = Environment.GetEnvironmentVariable("ComSpec") ?? @"C:\Windows\System32\cmd.exe";
        var spec = SupervisorStart.CreateSpec(cmd, Path.GetTempPath(), ["/c", "exit", code.ToString(System.Globalization.CultureInfo.InvariantCulture)], SupervisorStart.CurrentEnvironment(), breakaway);
        return spec with { CreationFlags = spec.CreationFlags | CreateNoWindow };
    }

    private sealed class FakeNewSupervisor(bool breakaway) : INewSupervisor
    {
        public int Id => 4242;

        public bool Breakaway => breakaway;

        public int? BreakawayRefusedError => null;

        public bool HasExited => false;

        public int ExitCode => 0;

        public Task<int> WaitForExitAsync(CancellationToken cancellationToken) => Task.FromResult(0);

        public void Kill()
        {
        }

        public void Dispose()
        {
        }
    }

    [Fact]
    public void The_request_file_is_read_and_deleted_and_a_missing_one_is_null()
    {
        var platform = new SupervisorHandoffPlatform(_staging);
        Assert.Null(platform.ReadRequest(4242));

        Directory.CreateDirectory(_staging);
        var file = Path.Combine(_staging, HandoffRequest.FileName(4242));
        File.WriteAllText(file, HandoffRequest.Serialize("1.0.1"));
        File.WriteAllText(Path.Combine(_staging, HandoffRequest.FileName(4243)), HandoffRequest.Serialize("1.0.2"));

        Assert.Equal(HandoffRequest.Serialize("1.0.1"), platform.ReadRequest(4242));
        Assert.False(File.Exists(file));
        Assert.True(File.Exists(Path.Combine(_staging, HandoffRequest.FileName(4243))), "the request of another supervisor must stay");
        Assert.Null(platform.ReadRequest(4242));
    }

    [Fact]
    public void File_exists_asks_the_file_system()
    {
        Directory.CreateDirectory(_staging);
        var file = Path.Combine(_staging, "x.exe");
        var platform = new SupervisorHandoffPlatform(_staging);

        Assert.False(platform.FileExists(file));
        File.WriteAllText(file, "x");
        Assert.True(platform.FileExists(file));
    }
}
