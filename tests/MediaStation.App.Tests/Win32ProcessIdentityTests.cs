using System.Diagnostics;
using MediaStation.App.Platform.System;

namespace MediaStation.App.Tests;

/// <summary>The identity of a process by pid (AD-15): the creation time and the image path the journal of the muted sessions keeps (AD-5, AD-13).</summary>
public class Win32ProcessIdentityTests
{
    [Fact]
    public void The_current_process_has_its_own_start_time_and_image_path()
    {
        using var current = Process.GetCurrentProcess();

        var identity = new Win32ProcessIdentity().TryGet(Environment.ProcessId);

        Assert.NotNull(identity);
        Assert.Equal(Environment.ProcessPath, identity.Exe, ignoreCase: true);
        Assert.InRange(Math.Abs((identity.StartTime - new DateTimeOffset(current.StartTime)).TotalMilliseconds), 0, 1);
        Assert.Equal(TimeSpan.Zero, identity.StartTime.Offset);
    }

    [Fact]
    public void A_child_process_is_identified_while_it_lives_and_gone_after_it_ends()
    {
        using var child = Process.Start(new ProcessStartInfo("cmd.exe", "/c ping -n 30 127.0.0.1 > nul")
        {
            CreateNoWindow = true,
            UseShellExecute = false,
        })!;
        var source = new Win32ProcessIdentity();
        try
        {
            var identity = source.TryGet(child.Id);

            Assert.NotNull(identity);
            Assert.EndsWith("cmd.exe", identity.Exe, StringComparison.OrdinalIgnoreCase);
            Assert.InRange(Math.Abs((identity.StartTime - new DateTimeOffset(child.StartTime)).TotalMilliseconds), 0, 1);
        }
        finally
        {
            child.Kill(entireProcessTree: true);
            child.WaitForExit();
        }

        Assert.Null(source.TryGet(child.Id));
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-1)]
    [InlineData(int.MaxValue)]
    public void A_pid_that_does_not_exist_gives_null_and_no_exception(int pid)
    {
        Assert.Null(new Win32ProcessIdentity().TryGet(pid));
    }
}
