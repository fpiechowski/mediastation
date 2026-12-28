using System.Text;
using MediaStation.App.Hosts.Catalog;
using MediaStation.App.Hosts.Moonlight;

namespace MediaStation.Core.Tests;

/// <summary>
/// The run of <c>list</c> (AD-29), ticket 3.11, on a real process of <c>cmd.exe</c> without a window: the bytes of the output, the exit code, the error
/// stream and the kill of the process tree (matrix rows L8 and L9).
/// </summary>
public sealed class MoonlightListProcessTests : IDisposable
{
    private readonly string _folder = Directory.CreateTempSubdirectory("ms-list-").FullName;

    public void Dispose() => Directory.Delete(_folder, recursive: true);

    [Fact]
    public async Task The_bytes_above_127_come_as_they_are_with_the_exit_code_0()
    {
        byte[] bytes = [0x22, 0xB9, 0x9C, 0x9F, 0xE6, 0xF3, 0xFF, 0x80, 0x22, 0x0D, 0x0A];
        File.WriteAllBytes(Path.Combine(_folder, "out.bin"), bytes);

        var output = await Run("type \"%~dp0out.bin\"");

        Assert.Equal(0, output.ExitCode);
        Assert.Equal(bytes, output.Bytes);
    }

    [Fact]
    public async Task An_exit_code_other_than_0_comes_back()
    {
        var output = await Run("echo x\r\nexit /b 7");

        Assert.Equal(7, output.ExitCode);
        Assert.Equal("x\r\n", Encoding.ASCII.GetString(output.Bytes));
    }

    // A pipe holds a few kilobytes: without a reader of the error stream the process would block.
    [Fact]
    public async Task A_large_error_stream_does_not_block_the_output()
    {
        File.WriteAllText(Path.Combine(_folder, "big.txt"), new string('e', 2 * 1024 * 1024));

        var output = await Run("type \"%~dp0big.txt\" 1>&2\r\necho done").WaitAsync(TestWait.HangGuard, TestContext.Current.CancellationToken);

        Assert.Equal("done\r\n", Encoding.ASCII.GetString(output.Bytes));
    }

    // The child of cmd holds the file of its output: it can be opened alone only when the whole tree is dead.
    [Fact]
    public async Task A_cancel_kills_the_process_tree()
    {
        var alive = Path.Combine(_folder, "alive.txt");
        using var cancel = new CancellationTokenSource();
        var run = Run("ping -n 300 127.0.0.1 > \"%~dp0alive.txt\"", cancel.Token);
        await TestWait.UntilAsync(() => new FileInfo(alive) is { Exists: true, Length: > 0 }, () => "ping did not start.", ct: TestContext.Current.CancellationToken);
        Assert.False(OpensAlone(alive));

        await cancel.CancelAsync();

        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => run.WaitAsync(TestWait.HangGuard, TestContext.Current.CancellationToken));
        await TestWait.UntilAsync(() => OpensAlone(alive), () => "A process of the tree still holds its file.", ct: TestContext.Current.CancellationToken);
    }

    [Fact]
    public async Task A_cancel_before_the_start_starts_no_process()
    {
        using var cancel = new CancellationTokenSource();
        await cancel.CancelAsync();

        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => Run("echo x > \"%~dp0started.txt\"", cancel.Token));

        Assert.False(File.Exists(Path.Combine(_folder, "started.txt")));
    }

    private static bool OpensAlone(string path)
    {
        try
        {
            using var file = new FileStream(path, FileMode.Open, FileAccess.ReadWrite, FileShare.None);
            return true;
        }
        catch (IOException)
        {
            return false;
        }
    }

    private Task<MoonlightListProcess.Output> Run(string body, CancellationToken? cancel = null)
    {
        var script = Path.Combine(_folder, "run.cmd");
        File.WriteAllText(script, "@echo off\r\n" + body + "\r\n");
        var cmd = Path.Combine(Environment.SystemDirectory, "cmd.exe");
        return MoonlightListProcess.RunAsync(new MoonlightCli.MoonlightLaunch(cmd, ["/d", "/c", script], _folder, []), cancel ?? TestContext.Current.CancellationToken);
    }
}
