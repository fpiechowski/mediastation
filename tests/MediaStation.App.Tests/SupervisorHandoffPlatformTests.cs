using System.IO;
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

    [Fact]
    public void The_new_supervisor_starts_from_the_new_exe_and_folder_with_a_list_of_arguments()
    {
        var info = SupervisorHandoffPlatform.CreateSupervisorStartInfo(
            @"C:\i\1.0.1\MediaStation.exe",
            @"C:\i\1.0.1",
            ["--supervise", "--rollback-to", "1.0.0"]);

        Assert.Equal(@"C:\i\1.0.1\MediaStation.exe", info.FileName);
        Assert.Equal(@"C:\i\1.0.1", info.WorkingDirectory);
        Assert.Equal(["--supervise", "--rollback-to", "1.0.0"], info.ArgumentList);
        Assert.False(info.UseShellExecute);
    }

    [Fact]
    public void The_new_supervisor_does_not_inherit_the_supervisor_variable()
    {
        var previous = Environment.GetEnvironmentVariable(SupervisedChild.EnvironmentVariable);
        Environment.SetEnvironmentVariable(SupervisedChild.EnvironmentVariable, "999");
        try
        {
            var info = SupervisorHandoffPlatform.CreateSupervisorStartInfo(@"C:\i\1.0.1\MediaStation.exe", @"C:\i\1.0.1", ["--supervise"]);

            Assert.False(info.Environment.ContainsKey(SupervisedChild.EnvironmentVariable));
        }
        finally
        {
            Environment.SetEnvironmentVariable(SupervisedChild.EnvironmentVariable, previous);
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
