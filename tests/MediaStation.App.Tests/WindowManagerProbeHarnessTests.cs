using MediaStation.App.Platform.Window;
using MediaStation.Core.Contracts;
using MediaStation.Core.Tests;
using Windows.Win32;

namespace MediaStation.App.Tests;

/// <summary>
/// Harness obserwacji foreground (DW-60, DW-61): prawdziwy <see cref="Win32WindowManagerPort"/> z prawdziwym <c>SetTimer</c>
/// i pętlą komunikatów. Decyzje pokrywa <c>ForegroundReporterTests</c>; tu sprawdzamy, że <c>WM_TIMER</c> i raport startowy
/// przechodzą przez wątek portu.
/// </summary>
[Collection("ForegroundHarness")]
[Trait("Category", "Desktop")]
public class WindowManagerProbeHarnessTests
{
    /// <summary>
    /// <c>post</c> zawsze rzuca, więc ostatni raport zostaje pusty, a <c>foregroundProbeDetected</c> pisze tylko sonda:
    /// raport startowy i zdarzenia haka idą inną drogą i tego wpisu nie dają. Drugi wpis sondy pokazuje, że wątek przeżył
    /// padnięty raport, a drugi <c>foregroundReportFailed</c> (po raporcie startowym), że sonda doszła do <c>post</c>.
    /// </summary>
    [Fact]
    public void Timer_message_reaches_the_probe_and_a_failed_report_does_not_stop_the_thread()
    {
        if (PInvoke.GetForegroundWindow().IsNull)
        {
            Assert.Skip("Brak okna na wierzchu (np. zablokowana sesja), a sonda bez okna nic nie zgłasza.");
        }

        var log = new RecordingLog();
        using var port = new Win32WindowManagerPort(log, static _ => throw new InvalidOperationException("post"));
        port.Start();

        var deadline = DateTime.UtcNow.AddSeconds(5);
        while (DateTime.UtcNow < deadline && Count(log, "foregroundProbeDetected") < 2)
        {
            Thread.Sleep(20);
        }

        Assert.True(Count(log, "foregroundProbeDetected") >= 2, string.Join(", ", log.Messages()));
        Assert.True(Count(log, "foregroundReportFailed") >= 2, string.Join(", ", log.Messages()));
    }

    /// <summary>
    /// Bez raportu startowego to samo okno zgłosiłaby sonda po 500 ms i żaden wynik by tego nie pokazał (DW-60). Sonda pisze
    /// swój wpis przed raportem, więc log z chwili pierwszego komunikatu odróżnia te dwie drogi bez zależności od czasu.
    /// Pusty foreground też jest raportem startowym, więc test nie wymaga okna na wierzchu.
    /// </summary>
    [Fact]
    public void First_message_of_the_port_is_the_startup_report_and_not_the_probe()
    {
        var log = new RecordingLog();
        using var firstPost = new ManualResetEventSlim();
        IOrchestratorMessage? first = null;
        string[] logAtFirstPost = [];

        using var port = new Win32WindowManagerPort(log, message =>
        {
            if (first is null)
            {
                first = message;
                logAtFirstPost = log.Messages();
                firstPost.Set();
            }
        });
        port.Start();

        Assert.True(firstPost.Wait(TimeSpan.FromSeconds(5), TestContext.Current.CancellationToken), string.Join(", ", log.Messages()));
        Assert.IsType<ForegroundChanged>(first);
        Assert.DoesNotContain("foregroundProbeDetected", logAtFirstPost);
    }

    private static int Count(RecordingLog log, string message) => log.Messages().Count(entry => entry == message);
}
