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

    /// <summary>Ticket 8.4 (DW-226): the keyboard window exists, and its handle is in the lookup, before the Orchestrator can take its first step.</summary>
    [Fact]
    public void The_osk_window_handle_is_known_before_the_loop_exists()
    {
        var source = ReadCompositionRoot();

        var window = source.IndexOf("new OskWindow(", StringComparison.Ordinal);
        var handle = source.IndexOf("oskWindow.CreateHandle()", StringComparison.Ordinal);
        var known = source.IndexOf("foregroundLookup.SetOskHwnd(", StringComparison.Ordinal);
        var show = source.IndexOf("oskWindow.Show();", StringComparison.Ordinal);
        var orchestrator = source.IndexOf("new CoreOrchestrator(config, time, foregroundLookup)", StringComparison.Ordinal);

        Assert.True(window >= 0 && handle > window, "okno OSK powstaje, potem dostaje uchwyt");
        Assert.True(known > handle, "uchwyt trafia do lookupu zaraz po utworzeniu");
        Assert.True(show > known, "jedyny Show() po wpisaniu uchwytu");
        Assert.True(orchestrator > show, "Orchestrator dostaje lookup z uchwytem okna");
    }

    /// <summary>The keyboard port goes after the loop (it posts <c>OskCloseRequested</c> to it) and the window manager (visibility is its job), and the router gets the real one.</summary>
    [Fact]
    public void The_real_osk_port_replaces_the_log_adapter_and_comes_after_the_loop_and_the_window_manager()
    {
        var source = ReadCompositionRoot();

        var loop = source.IndexOf("new OrchestratorLoop(", StringComparison.Ordinal);
        var manager = source.IndexOf("windowManager.Start();", StringComparison.Ordinal);
        var hide = source.IndexOf("windowManager.HideOsk(oskHwnd, 0);", StringComparison.Ordinal);
        var port = source.IndexOf("new WindowOskPort(", StringComparison.Ordinal);
        var router = source.IndexOf("router = new CommandRouter(", StringComparison.Ordinal);

        Assert.True(loop >= 0 && manager > loop, "WindowManager po pętli");
        Assert.True(hide > manager, "okno OSK jest chowane przez WindowManagera po jego starcie");
        Assert.True(port > hide && port < router, "port OSK po schowaniu okna, przed routerem");
        Assert.Contains("loop.Post,", source[port..router], StringComparison.Ordinal);
        Assert.Contains("            oskPort,", source[router..], StringComparison.Ordinal);
        Assert.DoesNotContain("LogOskPort", source, StringComparison.Ordinal);
        Assert.Matches(@"oskPort,\s+foregroundText\)\.Dispose\(\);", source);
    }

    /// <summary>Ticket 8.7: the foreground text sink is built and started before the keyboard port that feeds it, and the port gets it.</summary>
    [Fact]
    public void The_foreground_text_sink_is_started_before_the_osk_port_and_given_to_it()
    {
        var source = ReadCompositionRoot();

        var sink = source.IndexOf("new ForegroundTextSink(", StringComparison.Ordinal);
        var start = source.IndexOf("foregroundText.Start();", StringComparison.Ordinal);
        var port = source.IndexOf("new WindowOskPort(", StringComparison.Ordinal);
        var router = source.IndexOf("router = new CommandRouter(", StringComparison.Ordinal);

        Assert.True(sink >= 0 && start > sink, "the sink starts right after it is built");
        Assert.True(port > start, "the port comes after the started sink");
        Assert.Contains("foregroundText,", source[port..router], StringComparison.Ordinal);
        Assert.Contains("Win32ForegroundTarget.IsForeground, KeyInjector.TrySendUnicode, KeyInjector.TrySendKey", source[sink..start], StringComparison.Ordinal);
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
