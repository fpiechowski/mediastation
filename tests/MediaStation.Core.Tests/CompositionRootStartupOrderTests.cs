namespace MediaStation.Core.Tests;

/// <summary>
/// Strażnik kolejności startu (DW-60). Composition root tworzy WPF i Win32, więc nie jest wykonywalny w teście, a
/// zgubiony raport startowy wraca, gdy adapter znów powstanie przed pętlą albo dostanie leniwy delegat.
/// </summary>
public class CompositionRootStartupOrderTests
{
    [Fact]
    public void The_loop_exists_before_the_window_manager_starts_reporting()
    {
        var source = ReadCompositionRoot();

        var loop = source.IndexOf("new OrchestratorLoop(", StringComparison.Ordinal);
        var windowManager = source.IndexOf("new Win32WindowManagerPort(", StringComparison.Ordinal);

        Assert.True(loop >= 0, "brak new OrchestratorLoop(");
        Assert.True(windowManager >= 0, "brak new Win32WindowManagerPort(");
        Assert.True(loop < windowManager, "pętla musi powstać przed WindowManagerem");
    }

    [Fact]
    public void The_window_manager_posts_directly_to_the_loop()
    {
        Assert.Contains("new Win32WindowManagerPort(log, loop.Post)", ReadCompositionRoot(), StringComparison.Ordinal);
    }

    [Fact]
    public void Only_the_shell_bridge_reads_the_loop_lazily()
    {
        var source = ReadCompositionRoot();

        var first = source.IndexOf("postsTo?.Post", StringComparison.Ordinal);

        Assert.True(first >= 0, "brak leniwego delegata ShellBridge");
        Assert.Equal(-1, source.IndexOf("postsTo?.Post", first + 1, StringComparison.Ordinal));
    }

    [Fact]
    public void The_router_is_assigned_before_the_loop_starts()
    {
        var source = ReadCompositionRoot();

        // Dispatch czyta router przez `router!`, a null przy pierwszym komunikacie gubi pierwszy snapshot.
        var router = source.IndexOf("router = new CommandRouter(", StringComparison.Ordinal);

        // Ze średnikiem, bo komentarz nad pętlą też wspomina to wywołanie.
        var start = source.IndexOf("loop.Start();", StringComparison.Ordinal);

        Assert.True(router >= 0, "brak router = new CommandRouter(");
        Assert.True(start >= 0, "brak loop.Start();");
        Assert.True(router < start, "router musi być przypisany przed loop.Start()");
    }

    private static string ReadCompositionRoot() =>
        File.ReadAllText(Path.Combine(FindRepoRoot(), "src", "MediaStation.App", "CompositionRoot.cs"));

    private static string FindRepoRoot()
    {
        for (var dir = new DirectoryInfo(AppContext.BaseDirectory); dir is not null; dir = dir.Parent)
        {
            if (File.Exists(Path.Combine(dir.FullName, "MediaStation.slnx")))
            {
                return dir.FullName;
            }
        }

        throw new InvalidOperationException("Nie znaleziono MediaStation.slnx.");
    }
}
