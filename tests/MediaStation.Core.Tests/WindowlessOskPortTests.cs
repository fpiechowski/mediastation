using MediaStation.App.Platform.Window;
using MediaStation.Core.Contracts;
using MediaStation.Core.Input;
using MediaStation.Core.Logging;
using static MediaStation.Core.Tests.OrchestratorTestSupport;

namespace MediaStation.Core.Tests;

/// <summary>
/// Ticket 11.16 (AD-9, DW-235): the keyboard port of an App whose window could not be created. It closes every show at once, so the <c>osk</c> mode is never
/// left open over no panel, and it reaches no text sink.
/// </summary>
public class WindowlessOskPortTests
{
    private static ShowOsk ShowOf(long showId) => new(100 + showId, OskTarget.Web("netflix"), showId);

    private static (WindowlessOskPort Port, RecordingLog Log, List<IOrchestratorMessage> Posted) NewPort()
    {
        var log = new RecordingLog();
        var posted = new List<IOrchestratorMessage>();
        return (new WindowlessOskPort(posted.Add, log), log, posted);
    }

    [Fact]
    public void Show_is_one_warn_and_one_back_request_for_that_show()
    {
        var (port, log, posted) = NewPort();

        port.Show(ShowOf(7));

        var entry = Assert.Single(log.Entries);
        Assert.Equal(LogLevel.Warn, entry.Level);
        Assert.Equal("osk", entry.Src);
        Assert.Equal("oskShowFailed", entry.Msg);
        Assert.Equal(7L, entry.Data!["showId"]);
        Assert.Equal(false, entry.Data["closed"]);
        Assert.Equal(2, entry.Data.Count);
        Assert.Equal(new OskCloseRequested(7, OskCloseKey.Back), Assert.Single(posted));
    }

    [Fact]
    public void The_other_commands_change_nothing_and_leave_no_entry()
    {
        var (port, log, posted) = NewPort();
        port.Show(ShowOf(7));
        var before = log.Entries.Count;

        port.SetTarget(new SetOskTarget(200, 7, OskTarget.Web("netflix")));
        port.Deliver(new SendOskAction(201, 7, new MediaStation.Core.Contracts.Action(ActionKind.Ok, ActionPhase.Press, ActionSource.Remote, 1)));
        port.Hide(new HideOsk(202, 7));

        Assert.Equal(before, log.Entries.Count);
        Assert.Single(posted);
    }

    [Fact]
    public void Every_show_is_closed_and_after_dispose_nothing_happens()
    {
        var (port, log, posted) = NewPort();

        port.Show(ShowOf(1));
        port.Show(ShowOf(2));
        port.Dispose();
        port.Show(ShowOf(3));

        Assert.Equal([new OskCloseRequested(1, OskCloseKey.Back), new OskCloseRequested(2, OskCloseKey.Back)], posted);
        Assert.Equal(2, log.Entries.Count);
    }

    [Fact]
    public void A_post_that_throws_does_not_cross_the_port()
    {
        var log = new RecordingLog();
        var port = new WindowlessOskPort(_ => throw new InvalidOperationException("loop gone"), log);

        port.Show(ShowOf(1));

        Assert.Equal(["oskShowFailed", "oskWindowlessCloseFailed"], log.Messages());
        var failure = log.Entries[1];
        Assert.Equal(LogLevel.Error, failure.Level);
        Assert.Equal(1L, failure.Data!["showId"]);
    }

    /// <summary>The whole chain with the real Orchestrator: the show it opened comes back as Back, and it routes the input back to the app.</summary>
    [Fact]
    public void The_orchestrator_leaves_the_osk_mode_after_the_windowless_port_closed_its_show()
    {
        var (orchestrator, _) = Started();
        Foreground(orchestrator, "netflix");
        var opened = orchestrator.Handle(new PageTextFocusReported("netflix", true));
        var show = Assert.Single(opened.Commands.OfType<ShowOsk>());
        var (port, _, posted) = NewPort();

        port.Show(show);
        var closed = orchestrator.Handle(Assert.IsType<OskCloseRequested>(Assert.Single(posted)));

        Assert.IsType<HideOsk>(closed.Commands[0]);
        var routing = Assert.IsType<SetInputRouting>(closed.Commands[^1]);
        Assert.Equal(InputMode.App, routing.Mode);
    }
}
