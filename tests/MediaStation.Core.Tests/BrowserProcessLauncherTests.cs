using System.Diagnostics;
using MediaStation.App.Hosts.Browser;

namespace MediaStation.Core.Tests;

/// <summary>
/// The tests that set <c>__COMPAT_LAYER</c> in their own process run alone: no other test runs in parallel with them, so none of them
/// starts a child while the variable is set (ticket 5.4).
/// </summary>
[CollectionDefinition(CompatLayerCollection.Name, DisableParallelization = true)]
public sealed class CompatLayerCollection
{
    public const string Name = "CompatLayerEnvironment";
}

/// <summary>The real <see cref="ProcessBrowserLauncher"/> on a real child process (check-browserhost-errors, step A).</summary>
[Collection(CompatLayerCollection.Name)]
public class BrowserProcessLauncherTests
{
    private const string Variable = "__COMPAT_LAYER";

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    /// <summary>
    /// Step A of <c>check-browserhost-errors</c> without the live browser: the process of the test has <c>__COMPAT_LAYER=DetectorsAppHealth</c>
    /// and the real launcher starts a child that reports through its exit code whether it got the variable. The control child, started
    /// without the launcher, proves that the probe sees the variable. A real Edge that stays alive under the variable stays in the live check (AD-18).
    /// </summary>
    [Fact]
    public async Task The_launched_child_does_not_inherit_the_compat_layer_of_the_host_process()
    {
        var comSpec = Environment.GetEnvironmentVariable("ComSpec") ?? @"C:\Windows\System32\cmd.exe";
        string[] probe = ["/d", "/c", "if defined __COMPAT_LAYER (exit 3) else (exit 0)"];
        var previous = Environment.GetEnvironmentVariable(Variable);
        Process? control = null;
        MediaStation.App.Hosts.IHostProcess? launched = null;
        try
        {
            Environment.SetEnvironmentVariable(Variable, "DetectorsAppHealth");

            var info = new ProcessStartInfo(comSpec) { UseShellExecute = false, CreateNoWindow = true };
            foreach (var argument in probe)
            {
                info.ArgumentList.Add(argument);
            }

            control = Process.Start(info);
            Assert.NotNull(control);
            await control.WaitForExitAsync(Ct);
            Assert.Equal(3, control.ExitCode);

            launched = new ProcessBrowserLauncher().Start(comSpec, probe);
            Assert.NotNull(launched);
            await launched.WaitForExitAsync(Ct);
            Assert.Equal(0, launched.ExitCode);
        }
        finally
        {
            Environment.SetEnvironmentVariable(Variable, previous);
            if (control is { HasExited: false })
            {
                control.Kill(entireProcessTree: true);
            }

            control?.Dispose();
            if (launched is { HasExited: false })
            {
                launched.KillTree();
            }
        }

        Assert.Equal(previous, Environment.GetEnvironmentVariable(Variable));
    }
}
