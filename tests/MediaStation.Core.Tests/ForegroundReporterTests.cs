using MediaStation.App.Platform.Window;
using MediaStation.Core.Contracts;
using MediaStation.Core.Logging;

namespace MediaStation.Core.Tests;

/// <summary>
/// <see cref="ForegroundReporter"/>: co staje się obserwacją foreground (AD-15, DW-61). Zdarzenie haka jest sygnałem,
/// treścią jest okno z <c>current</c>, a sonda zgłasza tylko różnicę względem ostatniego raportu.
/// </summary>
public class ForegroundReporterTests
{
    private static readonly ForegroundWindow A = new(0xA, 10);
    private static readonly ForegroundWindow Switcher = new(0xB, 20);
    private static readonly ForegroundWindow Target = new(0xC, 30);
    private static readonly ForegroundWindow NoWindow = new(0, 0);

    public static TheoryData<string> Methods => new() { "ReportCurrent", "OnEvent", "Reconcile" };

    [Fact]
    public void Event_matching_the_foreground_reports_it_once()
    {
        var fixture = new Fixture(A);

        fixture.Reporter.OnEvent(A);

        Assert.Equal([new ForegroundChanged(A.Hwnd, A.Pid)], fixture.Posted);
    }

    [Fact]
    public void Late_event_reports_the_foreground_and_not_the_task_switcher()
    {
        var fixture = new Fixture(Target);

        fixture.Reporter.OnEvent(Switcher);

        Assert.Equal([new ForegroundChanged(Target.Hwnd, Target.Pid)], fixture.Posted);
    }

    [Fact]
    public void Event_with_an_empty_foreground_reports_the_event_window()
    {
        var fixture = new Fixture(NoWindow);

        fixture.Reporter.OnEvent(A);

        Assert.Equal([new ForegroundChanged(A.Hwnd, A.Pid)], fixture.Posted);
    }

    [Fact]
    public void Repeated_events_are_not_deduplicated()
    {
        var fixture = new Fixture(A);

        fixture.Reporter.OnEvent(A);
        fixture.Reporter.OnEvent(A);

        Assert.Equal([new ForegroundChanged(A.Hwnd, A.Pid), new ForegroundChanged(A.Hwnd, A.Pid)], fixture.Posted);
    }

    [Fact]
    public void Silent_change_is_reported_once_by_the_probe()
    {
        var fixture = new Fixture(A);
        fixture.Reporter.ReportCurrent();
        fixture.Posted.Clear();

        fixture.Current = Target;
        fixture.Reporter.Reconcile();
        fixture.Reporter.Reconcile();

        Assert.Equal([new ForegroundChanged(Target.Hwnd, Target.Pid)], fixture.Posted);
    }

    [Fact]
    public void Silent_change_leaves_one_probe_entry_with_the_window()
    {
        var fixture = new Fixture(A);
        fixture.Reporter.ReportCurrent();

        fixture.Current = Target;
        fixture.Reporter.Reconcile();
        fixture.Reporter.Reconcile();

        var entry = Assert.Single(fixture.Log.Entries, candidate => candidate.Msg == "foregroundProbeDetected");
        Assert.Equal(LogLevel.Info, entry.Level);
        Assert.Equal("window", entry.Src);
        Assert.Equal(Target.Hwnd, entry.Data!["hwnd"]);
        Assert.Equal(Target.Pid, entry.Data["pid"]);
    }

    [Fact]
    public void Probe_entry_is_written_when_the_post_then_fails()
    {
        var fixture = new Fixture(A) { PostFailure = new InvalidOperationException() };

        fixture.Reporter.Reconcile();

        Assert.Equal(["foregroundProbeDetected", "foregroundReportFailed"], fixture.Log.Messages());
    }

    [Fact]
    public void Probe_without_a_change_posts_nothing()
    {
        var fixture = new Fixture(A);
        fixture.Reporter.OnEvent(A);
        fixture.Posted.Clear();

        fixture.Reporter.Reconcile();

        Assert.Empty(fixture.Posted);
        Assert.DoesNotContain("foregroundProbeDetected", fixture.Log.Messages());
    }

    [Fact]
    public void Probe_after_a_late_event_compares_with_the_reported_window_and_not_the_event_window()
    {
        var fixture = new Fixture(Target);
        fixture.Reporter.OnEvent(Switcher);
        fixture.Posted.Clear();

        fixture.Reporter.Reconcile();

        Assert.Empty(fixture.Posted);
        Assert.DoesNotContain("foregroundProbeDetected", fixture.Log.Messages());
    }

    [Fact]
    public void Probe_after_an_event_fallback_compares_with_the_event_window()
    {
        var fixture = new Fixture(NoWindow);
        fixture.Reporter.OnEvent(A);
        fixture.Posted.Clear();

        fixture.Current = A;
        fixture.Reporter.Reconcile();

        Assert.Empty(fixture.Posted);
    }

    [Fact]
    public void Probe_without_a_window_posts_nothing_and_keeps_the_last_report()
    {
        var fixture = new Fixture(A);
        fixture.Reporter.ReportCurrent();
        fixture.Posted.Clear();

        fixture.Current = NoWindow;
        fixture.Reporter.Reconcile();
        Assert.Empty(fixture.Posted);

        // Ten sam foreground po przejściu to nie zmiana, więc pusty odczyt nie nadpisał ostatniego raportu.
        fixture.Current = A;
        fixture.Reporter.Reconcile();
        Assert.Empty(fixture.Posted);
    }

    [Fact]
    public void Startup_report_without_a_window_posts_the_empty_observation()
    {
        var fixture = new Fixture(NoWindow);

        fixture.Reporter.ReportCurrent();

        Assert.Equal([new ForegroundChanged(0, 0)], fixture.Posted);
    }

    [Fact]
    public void Probe_after_an_empty_startup_report_reports_the_first_window()
    {
        var fixture = new Fixture(NoWindow);
        fixture.Reporter.ReportCurrent();
        fixture.Posted.Clear();

        fixture.Current = A;
        fixture.Reporter.Reconcile();

        Assert.Equal([new ForegroundChanged(A.Hwnd, A.Pid)], fixture.Posted);
    }

    [Fact]
    public void Probe_before_the_first_report_reports_the_foreground()
    {
        var fixture = new Fixture(A);

        fixture.Reporter.Reconcile();

        Assert.Equal([new ForegroundChanged(A.Hwnd, A.Pid)], fixture.Posted);
    }

    [Theory]
    [MemberData(nameof(Methods))]
    public void Failed_read_is_logged_and_keeps_the_last_report(string method)
    {
        var fixture = new Fixture(A);
        fixture.Reporter.ReportCurrent();
        fixture.Posted.Clear();

        fixture.ReadFailure = new InvalidOperationException();
        var thrown = Record.Exception(() => Invoke(fixture.Reporter, method));
        fixture.ReadFailure = null;

        Assert.Null(thrown);
        Assert.Empty(fixture.Posted);
        AssertFailureLogged(fixture.Log);

        // Ostatni raport to nadal A: sonda po awarii nie zgłasza go drugi raz.
        fixture.Reporter.Reconcile();
        Assert.Empty(fixture.Posted);
    }

    [Theory]
    [MemberData(nameof(Methods))]
    public void Failed_post_is_logged_and_the_probe_retries_it(string method)
    {
        var fixture = new Fixture(A);

        fixture.PostFailure = new InvalidOperationException();
        var thrown = Record.Exception(() => Invoke(fixture.Reporter, method));
        fixture.PostFailure = null;

        Assert.Null(thrown);
        Assert.Empty(fixture.Posted);
        AssertFailureLogged(fixture.Log);

        // Niewysłany raport nie liczy się jako ostatni, więc kolejna sonda go ponawia.
        fixture.Reporter.Reconcile();
        Assert.Equal([new ForegroundChanged(A.Hwnd, A.Pid)], fixture.Posted);
    }

    [Theory]
    [MemberData(nameof(Methods))]
    public void Out_of_memory_is_not_caught(string method)
    {
        var fixture = new Fixture(A) { ReadFailure = new OutOfMemoryException() };

        Assert.Throws<OutOfMemoryException>(() => Invoke(fixture.Reporter, method));

        Assert.Empty(fixture.Log.Entries);
    }

    private static void Invoke(ForegroundReporter reporter, string method)
    {
        switch (method)
        {
            case "ReportCurrent":
                reporter.ReportCurrent();
                break;
            case "OnEvent":
                reporter.OnEvent(A);
                break;
            default:
                reporter.Reconcile();
                break;
        }
    }

    private static void AssertFailureLogged(RecordingLog log)
    {
        var entry = Assert.Single(log.Entries, candidate => candidate.Msg == "foregroundReportFailed");
        Assert.Equal(LogLevel.Error, entry.Level);
        Assert.Equal("window", entry.Src);
    }

    private sealed class Fixture
    {
        public Fixture(ForegroundWindow current)
        {
            Current = current;
            Reporter = new ForegroundReporter(Log, Read, Post);
        }

        public RecordingLog Log { get; } = new();

        public List<IOrchestratorMessage> Posted { get; } = [];

        public ForegroundReporter Reporter { get; }

        public ForegroundWindow Current { get; set; }

        public Exception? ReadFailure { get; set; }

        public Exception? PostFailure { get; set; }

        private ForegroundWindow Read() => ReadFailure is { } failure ? throw failure : Current;

        private void Post(IOrchestratorMessage message)
        {
            if (PostFailure is { } failure)
            {
                throw failure;
            }

            Posted.Add(message);
        }
    }
}
