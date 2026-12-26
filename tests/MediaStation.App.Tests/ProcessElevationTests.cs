using System.Security.Principal;
using MediaStation.App.Platform.System;

namespace MediaStation.App.Tests;

/// <summary>Whether a process runs as administrator, read from its token (ticket 2.10, AD-26). No test raises the rights of a process.</summary>
public class ProcessElevationTests
{
    [Fact]
    public void The_current_process_has_the_value_of_its_own_token()
    {
        using var identity = WindowsIdentity.GetCurrent();
        var administrator = new WindowsPrincipal(identity).IsInRole(WindowsBuiltInRole.Administrator);

        Assert.Equal(administrator, ProcessElevation.Read(Environment.ProcessId));
    }

    // The System process (pid 4). Without administrator rights Windows refuses its token, and the refusal means true; with them the token says true.
    [Fact]
    public void The_system_process_reads_as_administrator()
    {
        Assert.True(ProcessElevation.Read(4));
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-1)]
    [InlineData(int.MaxValue)]
    public void A_pid_that_does_not_exist_gives_null(int pid)
    {
        Assert.Null(ProcessElevation.Read(pid));
    }

    // 5 is ERROR_ACCESS_DENIED; 87 is ERROR_INVALID_PARAMETER, the code of an open of a process that is gone.
    [Theory]
    [InlineData(5, true)]
    [InlineData(87, null)]
    [InlineData(0, null)]
    public void Only_a_refused_open_means_administrator(int error, bool? elevated)
    {
        Assert.Equal(elevated, ProcessElevation.FromOpenError(error));
    }
}
