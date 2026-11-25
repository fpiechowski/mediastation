using MediaStation.Core.Contracts;
using MediaStation.Core.Orchestrator;
using static MediaStation.Core.Tests.OrchestratorTestSupport;
using CoreOrchestrator = MediaStation.Core.Orchestrator.Orchestrator;

namespace MediaStation.Core.Tests;

/// <summary>
/// Ticket 8.4 (AD-7, AD-9, AD-14, DW-112): with every <c>ShowOsk</c> and <c>HideOsk</c> over a <c>web</c> app the Orchestrator sends
/// <see cref="SendPageOsk"/> to that app, with the app's own adoption flag set explicitly; a <c>native</c> app gets none.
/// </summary>
public class OrchestratorOskPageTests
{
    private const string Netflix = "netflix";
    private const string Plex = "plex";

    private static Action Act(ActionKind kind) => new(kind, ActionPhase.Press, ActionSource.Remote, 5);

    private static SendPageOsk PageOskOf(OrchestratorResult result) => Assert.Single(result.Commands.OfType<SendPageOsk>());

    [Fact]
    public void Show_over_a_web_app_tells_the_page_the_keyboard_is_active()
    {
        var (orchestrator, _) = Started();
        Foreground(orchestrator, Netflix);

        var shown = orchestrator.Handle(new PageTextFocusReported(Netflix, true));

        var page = PageOskOf(shown);
        Assert.Equal(new SendPageOsk(page.CmdId, Netflix, Active: true, AdoptionPending: false), page);
        Assert.True(shown.Commands.OfType<ShowOsk>().Single().CmdId < page.CmdId);
        Assert.True(page.CmdId < shown.Commands.OfType<SetInputRouting>().Single().CmdId);
    }

    [Fact]
    public void Every_close_of_the_keyboard_tells_the_page_it_is_inactive()
    {
        var (orchestrator, _) = Started();
        Foreground(orchestrator, Netflix);
        orchestrator.Handle(new PageTextFocusReported(Netflix, true));

        var viaBack = orchestrator.Handle(new OskCloseRequested(1, OskCloseKey.Back));
        orchestrator.Handle(Act(ActionKind.Keyboard));
        var viaDone = orchestrator.Handle(new OskCloseRequested(2, OskCloseKey.Done));
        orchestrator.Handle(Act(ActionKind.Keyboard));
        var viaKeyboard = orchestrator.Handle(Act(ActionKind.Keyboard));

        foreach (var closed in new[] { viaBack, viaDone, viaKeyboard })
        {
            Assert.False(PageOskOf(closed).Active);
            Assert.Equal(Netflix, PageOskOf(closed).AppId);
            Assert.IsType<HideOsk>(closed.Commands[0]);
            Assert.IsType<SendPageOsk>(closed.Commands[1]);
        }
    }

    [Fact]
    public void Home_over_the_open_keyboard_tells_the_page_before_it_leaves()
    {
        var (orchestrator, _) = Started();
        Foreground(orchestrator, Netflix);
        orchestrator.Handle(new PageTextFocusReported(Netflix, true));

        var home = orchestrator.Handle(Act(ActionKind.Home));

        Assert.Equal([typeof(HideOsk), typeof(SendPageOsk)], home.Commands.Take(2).Select(command => command.GetType()));
        Assert.False(PageOskOf(home).Active);
        Assert.Contains(home.Commands, command => command is SendPagePause);
    }

    [Fact]
    public void Switch_from_outside_hides_the_keyboard_and_tells_the_page_that_is_still_alive()
    {
        var (orchestrator, _) = Started();
        Foreground(orchestrator, Netflix);
        orchestrator.Handle(new PageTextFocusReported(Netflix, true));

        // A resume leaves the app in Background: the page lives on, so it gets its field back.
        var resumed = orchestrator.Handle(new SystemResumed("PBT_APMRESUMEAUTOMATIC"));

        Assert.Equal(AppLifecycleState.Background, StateOf(resumed.Snapshot!, Netflix));
        Assert.IsType<HideOsk>(resumed.Commands[0]);
        Assert.False(PageOskOf(resumed).Active);
    }

    [Fact]
    public void Exit_of_a_failed_app_hides_the_keyboard_without_a_page_to_tell()
    {
        var (orchestrator, _) = Started();
        Foreground(orchestrator, Netflix);
        orchestrator.Handle(new PageTextFocusReported(Netflix, true));

        var lost = orchestrator.Handle(new CdpLost(Netflix));

        Assert.IsType<HideOsk>(lost.Commands[0]);
        Assert.Empty(lost.Commands.OfType<SendPageOsk>());
    }

    [Fact]
    public void Show_after_adoption_before_the_session_is_ready_carries_adoption_pending()
    {
        var (orchestrator, _) = Started();
        orchestrator.Handle(new AppWindowAttached(Netflix, 0x1A2B, 4321, Adopted: true));
        var launch = orchestrator.Handle(new LaunchApp(Netflix));
        foreach (var window in launch.Commands.OfType<WindowCommand>())
        {
            orchestrator.Handle(new CommandCompleted(window.CmdId));
        }

        var shown = orchestrator.Handle(new PageTextFocusReported(Netflix, true));
        Assert.True(PageOskOf(shown).AdoptionPending);

        var closed = orchestrator.Handle(new OskCloseRequested(1, OskCloseKey.Done));
        Assert.True(PageOskOf(closed).AdoptionPending);

        // A new session forgets the field, so the page reports it again.
        orchestrator.Handle(new PageSessionReady(Netflix));
        var shownAgain = orchestrator.Handle(new PageTextFocusReported(Netflix, true));
        Assert.True(PageOskOf(shownAgain).Active);
        Assert.False(PageOskOf(shownAgain).AdoptionPending);
    }

    [Fact]
    public void Keyboard_over_a_native_app_sends_no_page_message()
    {
        var (orchestrator, _) = Started();
        Foreground(orchestrator, Plex, 0x3C4D);

        var shown = orchestrator.Handle(Act(ActionKind.Keyboard));
        var hidden = orchestrator.Handle(Act(ActionKind.Keyboard));

        Assert.IsType<ShowOsk>(shown.Commands[0]);
        Assert.IsType<HideOsk>(hidden.Commands[0]);
        Assert.Empty(shown.Commands.OfType<SendPageOsk>());
        Assert.Empty(hidden.Commands.OfType<SendPageOsk>());
    }
}
