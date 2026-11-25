using System.Collections.Concurrent;
using MediaStation.App.Hosts.Browser;
using MediaStation.App.Platform.Window;
using MediaStation.Core.Config;
using MediaStation.Core.Contracts;
using MediaStation.Core.Logging;
using Microsoft.Extensions.Time.Testing;

namespace MediaStation.Core.Tests;

/// <summary>
/// BrowserHost (story 6.2) na fake'ach procesu, okna i transportu CDP: kolejność Events, dokładne argumenty AD-1,
/// metody CDP bez <c>Runtime.enable</c>, <c>hello</c> i odrzucane komunikaty strony, binding po nawigacji głównej
/// ramki, termin CDP na <see cref="FakeTimeProvider"/>, porażki startu i Stop. Story 6.3: reconnect do tego samego
/// celu z backoffem, termin <c>cdpReconnectTimeout</c>, <see cref="CdpLost"/> i Home na prawdziwym Orchestratorze.
/// Story 6.5: adopcja żywego korzenia przez sondę (bez drugiego procesu), CDP po adopcji albo <see cref="CdpLost"/>,
/// Start w trakcie sondy, odświeżenie sesji po wybudzeniu i spóźnione fakty na prawdziwym Orchestratorze.
/// Story 6.7: J4 (restart kafelka <c>Failed</c> jednym OK) na prawdziwym Orchestratorze i prawdziwym hoście (<see cref="J4Pump"/>).
/// Story 6.8: DW-3 (jeden <see cref="ProcessExited"/> na proces) i DW-4 (spóźnione okno po timeoucie <c>Starting</c>).
/// </summary>
public partial class BrowserHostTests
{
    private const string AppId = "netflix";
    private const string Exe = @"C:\Edge\msedge.exe";
    private const string StartUrl = "https://www.netflix.com/browse";
    private static readonly string ProfilesDir = @"C:\data\profiles";
    private static readonly string PageDir = @"C:\app\page";
    private static readonly string RuntimePath = Path.Combine(PageDir, "runtime.js");
    private static readonly string ManifestPath = Path.Combine(PageDir, "drivers", "netflix", "manifest.json");
    private static readonly WindowInfo Window = new(0x1234, 4242, "Chrome_WidgetWin_1", Visible: true, HasOwner: false);
    private static readonly WebApp Netflix = new(AppId, AppCategory.Video, "Netflix", "netflix.png", "netflix", BrowserKind.Edge, 9222);

    private const string ManifestJson =
        """{ "service": "netflix", "matches": ["https://www.netflix.com/*"], "startUrl": "https://www.netflix.com/browse", "driverVersion": "0.0.0" }""";

    private static readonly TimeSpan Wait = TimeSpan.FromSeconds(10);

    /// <summary>Wersja Edge na UM760 w chwili story 6.4: <c>FileVersion</c> binarki i <c>product</c> z CDP.</summary>
    private const string CurrentVersion = "156.0.4314.50";

    private static readonly string ProfileDir = Path.Combine(ProfilesDir, AppId);
    private static readonly string LastVersionPath = Path.Combine(ProfileDir, "Last Version");

    /// <summary>Metody CDP pierwszego setupu w kolejności (start); reconnect i adopcja wysyłają <see cref="ReconnectSetup"/>.</summary>
    private static readonly string[] StartSetup =
        ["Runtime.addBinding", "Page.enable", "Page.addScriptToEvaluateOnNewDocument", "Browser.getVersion", "Page.navigate"];

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    /// <summary>Plik <c>runtime.js</c> harnessu (<see cref="Harness"/>) owinięty przez <see cref="BrowserLaunch.BuildInitScript"/>.</summary>
    private const string WrappedRuntime = "(function (__msPageConfig) {\n(config) => {}\n})(";

    // ── Pomocnicze ────────────────────────────────────────────────────────────

    private const string HelloV2 = """{"v":2,"type":"hello","id":null,"payload":{"service":"netflix","driverVersion":"0","webdriver":false}}""";

    /// <summary>Chwile prób (ms od zamknięcia) celu, który nie wraca: 250, 750, 1750, potem co 2 s do 29 750 (17 prób).</summary>
    private static readonly int[] NeverBackScheduleMs = [250, 750, 1750, .. Enumerable.Range(0, 14).Select(i => 3750 + (i * 2000))];

    /// <summary>Ten sam port co <see cref="FakeTransport.Endpoint"/>, inny cel strony.</summary>
    private static readonly Uri OtherTarget = new("ws://127.0.0.1:9222/devtools/page/0THER0");

    /// <summary>Zamyka transport i czeka na kolejny wpis <c>cdpClosed</c>; zwraca chwilę zamknięcia na zegarze testu.</summary>
    private static async Task<DateTimeOffset> Drop(Harness h, FakeTransport transport)
    {
        var before = h.Log.Entries.Count(e => e.Msg == "cdpClosed");
        transport.Close();
        await Eventually(() => h.Log.Entries.Count(e => e.Msg == "cdpClosed") == before + 1);
        return h.Time.GetUtcNow();
    }

    /// <summary>
    /// Czeka, aż pętla zarejestruje timer na <paramref name="offsetMs"/> od zamknięcia, bo wcześniejszy krok zegara opóźniłby
    /// ten timer (DW-68). Potem przesuwa zegar tuż przed tę chwilę (próba jeszcze nie może paść), dokładnie na nią i czeka
    /// na próbę numer <paramref name="attempt"/>.
    /// </summary>
    private static async Task StepToAttempt(Harness h, DateTimeOffset closedAt, int offsetMs, int attempt)
    {
        var target = closedAt.AddMilliseconds(offsetMs);
        await Eventually(() => h.Time.HasTimerDueAt(target));
        h.Time.Advance(target - TimeSpan.FromMilliseconds(1) - h.Time.GetUtcNow());
        await Task.Delay(30, Ct);
        Assert.Equal(attempt - 1, h.ReconnectAttempts);

        h.Time.Advance(TimeSpan.FromMilliseconds(1));
        await Eventually(() => h.ReconnectAttempts == attempt);
    }

    private static void AssertSetupFailed(Harness h)
    {
        Assert.Equal([new AppWindowAttached(AppId, 0x1234, 4242, Adopted: false), new CommandFailed(7, ErrorCode.CdpUnavailable)], h.Posted);
        var warn = h.Log.Entries.Single(e => e.Msg == "cdpUnavailable");
        Assert.Equal(LogLevel.Warn, warn.Level);
        Assert.Equal("setupFailed", warn.Data!["reason"]);
        Assert.True(h.Transport.Disposed);
        Assert.Equal(0, h.Process.KillCalls);
        Assert.False(h.Process.HasExited);
    }

    private static void AssertStoppedDuringStart(Harness h, int expectedPosted)
    {
        var posted = h.Posted;
        Assert.Equal(expectedPosted, posted.Count);
        Assert.Contains(new CommandFailed(7, ErrorCode.Unexpected), posted);
        Assert.Contains(new ProcessExited(AppId), posted);
        Assert.Contains(new CommandCompleted(8), posted);
        Assert.Equal("stoppedDuringStart", StartFailure(h).Data!["reason"]);
        Assert.DoesNotContain(h.Log.Entries, e => e.Msg is "cdpUnavailable" or "processExited");
        Assert.True(h.Process.KillCalls >= 1);
        Assert.True(h.Process.HasExited);
    }

    /// <summary>Wspólna instalacja bindingu i skryptu (<c>InstallAsync</c>).</summary>
    private static readonly string[] InstallSetup = ["Runtime.addBinding", "Page.enable", "Page.addScriptToEvaluateOnNewDocument"];

    /// <summary>Jedyne wywołania CDP na odświeżonej albo odzyskanej sesji, gdy dokument się nie zmienił.</summary>
    private static readonly string[] ReconnectSetup = [.. InstallSetup, "Page.getFrameTree"];

    /// <summary>Wywołania CDP adopcji ze zdrowym dokumentem: setup jak przy reconnekcie i pytanie strony (story 7.32).</summary>
    private static readonly string[] AdoptSetup = [.. ReconnectSetup, "Runtime.evaluate"];

    private const string HelloPayload = """{"v":1,"type":"hello","id":null,"payload":{"service":"netflix","driverVersion":"0.0.0","webdriver":false}}""";

    private const string MainFrameNavigated = """{"method":"Page.frameNavigated","params":{"frame":{"id":"main","url":"https://www.netflix.com/browse"}}}""";

    /// <summary>Nawigacja głównej ramki, która zatwierdziła dokument <paramref name="loaderId"/>.</summary>
    private static string NavigatedTo(string loaderId) =>
        """{"method":"Page.frameNavigated","params":{"frame":{"id":"main","loaderId":"LOADER","url":"https://www.netflix.com/browse"}}}""".Replace("LOADER", loaderId, StringComparison.Ordinal);

    private static readonly AppWindowAttached OrphanAttached = new(AppId, Harness.OrphanHwnd, Harness.OrphanPid, Adopted: true);

    /// <summary>
    /// Sonda z osieroconym korzeniem (profil i port aplikacji, okno); czeka na wpis końca sondy, a po udanym CDP także na
    /// wynik pytania adopcji (<c>adoptionProbed</c>), które biegnie poza zadaniem sondy.
    /// </summary>
    private static async Task<FakeProcess> Adopt(Harness h)
    {
        var orphan = h.AddOrphan();
        h.Host.Probe(new ProbeExisting(1, AppId));
        await h.WaitLog("probeExisting");
        if (h.Log.Entries.Any(e => e.Msg == "cdpConnected"))
        {
            await h.WaitLog("adoptionProbed");
        }

        return orphan;
    }

    /// <summary>Connector, który przy każdym łączeniu daje świeży transport (sesja restartu ma własny kanał CDP).</summary>
    private static Func<int, CancellationToken, Task<ICdpTransport?>> FreshTransports(ConcurrentQueue<FakeTransport> transports) =>
        (_, _) =>
        {
            var transport = new FakeTransport();
            transports.Enqueue(transport);
            return Task.FromResult<ICdpTransport?>(transport);
        };

    private static LogEntry StartFailure(Harness h)
    {
        var entry = h.Log.Entries.Single(e => e.Msg == "browserStartFailed");
        Assert.Equal(LogLevel.Warn, entry.Level);
        return entry;
    }

    private static async Task Eventually(Func<bool> condition)
    {
        var deadline = DateTime.UtcNow + Wait;
        while (!condition())
        {
            if (DateTime.UtcNow > deadline)
            {
                Assert.Fail("Warunek nie spełnił się w czasie.");
            }

            await Task.Delay(10, Ct);
        }
    }

    private static string RepoRoot()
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
