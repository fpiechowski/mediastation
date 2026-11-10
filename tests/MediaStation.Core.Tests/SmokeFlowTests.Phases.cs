using MediaStation.Core.Contracts;
using MediaStation.Core.Smoke;

namespace MediaStation.Core.Tests;

/// <summary>Automat <c>--smoke</c> po starcie (story 7.23): nawigacja, bramka profilu, odtwarzanie, pauza, Back i <c>prepareClose</c>.</summary>
public partial class SmokeFlowTests
{
    // ── Navigating: OK z tiku ─────────────────────────────────────────────────

    [Fact]
    public void Ok_goes_only_on_the_tick_3_s_after_a_screen_change_and_every_3_s_after_it()
    {
        var run = ToNavigating();
        run.Advance(TimeSpan.FromSeconds(2));

        AssertNothing(run, run.Handle(Screen(PageScreenName.Profiles)));
        Assert.Equal(run.Now + SmokeFlow.ActionInterval, run.WakeAt);
        run.Advance(SmokeFlow.ActionInterval - Ms);
        AssertSent(run);
        run.Advance(Ms);
        AssertSent(run, Ok(4));
        Assert.Equal(run.Now + SmokeFlow.ActionInterval, run.WakeAt);

        // Zmiana ekranu liczy tik od nowa.
        run.Advance(TimeSpan.FromSeconds(2));
        run.Handle(Screen(PageScreenName.Modal));
        run.Advance(SmokeFlow.ActionInterval - Ms);
        AssertSent(run);
        run.Advance(Ms);
        AssertSent(run, Ok(5));
    }

    [Fact]
    public void The_same_screen_reported_again_does_not_restart_the_tick()
    {
        var run = ToNavigating();
        run.Handle(Screen(PageScreenName.Profiles));
        run.Advance(TimeSpan.FromSeconds(2));

        AssertNothing(run, run.Handle(Screen(PageScreenName.Profiles)));
        run.Advance(TimeSpan.FromSeconds(1));

        AssertSent(run, Ok(4));
    }

    [Theory]
    [InlineData(PageScreenName.Profiles)]
    [InlineData(PageScreenName.Browse)]
    [InlineData(PageScreenName.Modal)]
    [InlineData(PageScreenName.Title)]
    public void Screen_that_stays_after_six_oks_is_stuck(PageScreenName name)
    {
        var run = ToNavigating();
        long first = 4;
        if (name != PageScreenName.Profiles)
        {
            // Po bramce, jak w zwykłym przebiegu; bez bramki przebieg utyka tak samo (Browse_that_stays_after_six_oks_without_the_gate_is_stuck).
            run.Handle(Screen(PageScreenName.Profiles));
            run.Advance(SmokeFlow.ActionInterval);
            AssertSent(run, Ok(4));
            first = 5;
        }

        run.Handle(Screen(name));

        run.Advance(6 * SmokeFlow.ActionInterval);
        AssertSent(run, Ok(first), Ok(first + 1), Ok(first + 2), Ok(first + 3), Ok(first + 4), Ok(first + 5));
        run.Advance(SmokeFlow.ActionInterval - Ms);
        AssertSent(run);
        run.Advance(Ms);

        var report = FailedAndStopped(run, "navigationStuck");
        Assert.Equal(ProtocolName(name), report.LastScreen);
        Assert.Equal(6, SmokeFlow.MaxOksPerScreen);
    }

    // Ticket 12.1: on a slow Netflix the first OK finds no card, the second rings the card, the third clicks it, and the modal comes
    // only 7 s later, after the `/graphql` reply. Three OKs per screen ended in `navigationStuck` at 12 s; six let the run go on.
    [Fact]
    public void Modal_7_s_after_the_ok_on_a_card_still_comes_within_the_screen_budget()
    {
        var run = ToNavigating();
        run.Handle(Screen(PageScreenName.Browse));
        run.Advance(3 * SmokeFlow.ActionInterval);
        AssertSent(run, Ok(4), Ok(5), Ok(6));

        run.Advance(TimeSpan.FromSeconds(7));
        AssertSent(run, Ok(7), Ok(8));
        run.Handle(Screen(PageScreenName.Modal));
        run.Advance(SmokeFlow.ActionInterval);
        AssertSent(run, Ok(9));
        run.Handle(Screen(PageScreenName.Watch));

        Assert.DoesNotContain(run.Sent, command => command is StopApp);
        Assert.Null(run.Report);
        Assert.Equal(run.Now + SmokeFlow.PlaybackTimeout, run.WakeAt);
    }

    [Fact]
    public void Error_screen_and_no_screen_get_no_ok_and_the_deadline_names_the_error()
    {
        var run = ToNavigating();
        run.Advance(TimeSpan.FromSeconds(20));
        AssertSent(run);

        run.Handle(Screen(PageScreenName.Error));
        Assert.Equal(SmokeFlow.NavigateTimeout, run.WakeAt);
        run.Advance(SmokeFlow.NavigateTimeout - run.Now - Ms);
        AssertSent(run);
        run.Advance(Ms);

        var report = FailedAndStopped(run, "errorScreen");
        Assert.Equal("error", report.LastScreen);
        Assert.Equal(["window", "hello", "stop"], report.Steps);
    }

    [Fact]
    public void Missing_watch_fails_at_the_navigation_deadline_that_screen_changes_do_not_move()
    {
        var run = ToNavigating();

        // Zmiana co 2 s: tik nigdy nie przychodzi, a termin nawigacji stoi.
        var names = new[] { PageScreenName.Browse, PageScreenName.Modal };
        for (var i = 0; i < 30; i++)
        {
            if (i > 0)
            {
                run.Advance(TimeSpan.FromSeconds(2));
            }

            run.Handle(Screen(names[i % 2]));
        }

        Assert.Equal(TimeSpan.FromSeconds(58), run.Now);

        AssertSent(run);
        run.Advance(SmokeFlow.NavigateTimeout - run.Now - Ms);
        AssertSent(run);
        run.Advance(Ms);

        FailedAndStopped(run, "navigationTimeout");
    }

    [Fact]
    public void Search_screen_is_unexpected()
    {
        var run = ToNavigating();

        run.Handle(Screen(PageScreenName.Search));

        Assert.Equal("search", FailedAndStopped(run, "unexpectedScreen").LastScreen);
    }

    [Fact]
    public void Limit_screen_fails_at_once()
    {
        var run = ToNavigating();
        run.Handle(Screen(PageScreenName.Profiles));

        run.Handle(Screen(PageScreenName.Limit));

        Assert.Equal("limit", FailedAndStopped(run, "limit").LastScreen);
    }

    [Fact]
    public void Limit_screen_after_hello_before_the_start_confirmation_fails_the_run()
    {
        var run = new Run();
        run.Handle(Hello);
        run.Take();

        run.Handle(Screen(PageScreenName.Limit));

        FailedAndStopped(run, "limit");
    }

    [Fact]
    public void Limit_screen_on_the_watch_address_closes_the_page_first()
    {
        var run = ToWatching();
        run.Handle(Playback(PagePlaybackState.Playing));

        run.Handle(Screen(PageScreenName.Limit));

        Assert.Equal("limit", FailedAndClosed(run, "limit").LastScreen);
    }

    [Fact]
    public void Screen_reported_between_hello_and_the_start_confirmation_is_ticked_from_its_own_time()
    {
        var run = new Run();
        run.Handle(Hello);
        run.Handle(Screen(PageScreenName.Profiles));
        run.Advance(TimeSpan.FromSeconds(2));
        run.Take();

        run.Handle(StartDone);
        Assert.Equal(SmokeFlow.ActionInterval, run.WakeAt);
        run.Advance(TimeSpan.FromSeconds(1));

        AssertSent(run, Ok(4));
    }

    // ── Bramka profilu ────────────────────────────────────────────────────────

    [Fact]
    public void Error_after_the_gate_ok_is_not_the_profile_step_but_the_next_screen_is()
    {
        var run = ToNavigating();
        run.Handle(Screen(PageScreenName.Profiles));
        run.Advance(SmokeFlow.ActionInterval);
        run.Handle(Screen(PageScreenName.Error));
        run.Handle(Screen(PageScreenName.Watch));

        // Bramka przeszła po OK, a `error` po drodze tego nie zmienia: `watch` idzie dalej.
        Assert.Equal(run.Now + SmokeFlow.PlaybackTimeout, run.WakeAt);
        run.Take();
        run.Handle(new ProcessExited(AppId));
        Assert.Equal(["window", "hello", "profile", "stop"], FailedAndStopped(run, "processExited").Steps);
    }

    [Fact]
    public void Error_alone_after_the_gate_ok_does_not_count()
    {
        var run = ToNavigating();
        run.Handle(Screen(PageScreenName.Profiles));
        run.Advance(SmokeFlow.ActionInterval);
        run.Take();

        run.Handle(Screen(PageScreenName.Error));
        run.Advance(SmokeFlow.NavigateTimeout);

        Assert.Equal(["window", "hello", "stop"], FailedAndStopped(run, "errorScreen").Steps);
    }

    // ── Watching ──────────────────────────────────────────────────────────────

    [Fact]
    public void Missing_playback_fails_at_the_playback_deadline_and_closes_the_page()
    {
        var run = ToWatching();

        run.Advance(SmokeFlow.PlaybackTimeout - Ms);
        AssertSent(run);
        run.Advance(Ms);

        var report = FailedAndClosed(run, "playbackTimeout");
        Assert.DoesNotContain("play", report.Steps);
        Assert.Null(report.MaxHeight);
        Assert.Null(report.KeySystem);
    }

    [Fact]
    public void Low_resolution_fails_with_the_highest_height_seen()
    {
        var run = ToWatching();
        run.Handle(Playback(PagePlaybackState.Playing));
        run.Handle(Media(480));
        run.Handle(Media(720));
        run.Handle(Media(540));
        AssertSent(run);

        run.Advance(SmokeFlow.PlaybackTimeout);

        var report = FailedAndClosed(run, "resolutionTooLow");
        Assert.Equal(720, report.MaxHeight);
        Assert.Equal(PlayReady, report.KeySystem);
        Assert.Contains("play", report.Steps);
        Assert.DoesNotContain("quality", report.Steps);
    }

    [Fact]
    public void A_drop_from_1080_to_720_is_too_low_although_1080_was_seen()
    {
        var run = ToWatching();
        run.Handle(Playback(PagePlaybackState.Playing));
        run.Handle(Media(1080, keySystem: null));
        run.Handle(Media(720));
        AssertSent(run);

        run.Advance(SmokeFlow.PlaybackTimeout);

        // Powód z tych samych danych co bramka `quality`: ostatnia wysokość, a nie największa.
        var report = FailedAndClosed(run, "resolutionTooLow");
        Assert.Equal(1080, report.MaxHeight);
        Assert.Equal(PlayReady, report.KeySystem);
    }

    [Fact]
    public void Quality_reads_the_last_known_key_system_when_the_last_fact_has_none()
    {
        var run = ToWatching();
        run.Handle(Playback(PagePlaybackState.Playing));
        run.Handle(Media(720));
        AssertSent(run);

        run.Handle(Media(1080, keySystem: null));

        AssertSent(run, Ok(8));
    }

    [Fact]
    public void Media_without_a_frame_logs_the_key_system_but_is_not_quality()
    {
        var run = ToWatching();
        run.Handle(Playback(PagePlaybackState.Playing));
        run.Handle(Media(0));
        AssertSent(run);

        run.Advance(SmokeFlow.PlaybackTimeout);

        var report = FailedAndClosed(run, "resolutionTooLow");
        Assert.Equal(PlayReady, report.KeySystem);
        Assert.Equal(0, report.MaxHeight);
        Assert.DoesNotContain("quality", report.Steps);
    }

    [Fact]
    public void Unknown_key_system_fails_at_the_deadline()
    {
        var run = ToWatching();
        run.Handle(Playback(PagePlaybackState.Playing));
        run.Handle(Media(1080, keySystem: null));
        AssertSent(run);

        run.Advance(SmokeFlow.PlaybackTimeout);

        var report = FailedAndClosed(run, "keySystemUnknown");
        Assert.Equal(1080, report.MaxHeight);
        Assert.Null(report.KeySystem);
    }

    [Fact]
    public void Player_error_fails_at_once()
    {
        var run = ToWatching();
        run.Handle(Playback(PagePlaybackState.Playing));

        run.Handle(Playback(PagePlaybackState.Error));

        FailedAndClosed(run, "playbackError");
    }

    [Fact]
    public void Drm_error_reports_the_key_system_of_the_media_fact_sent_before_it()
    {
        var run = ToWatching();
        run.Handle(Media(0));

        run.Handle(Playback(PagePlaybackState.Error));

        var report = FailedAndClosed(run, "playbackError");
        Assert.Equal(PlayReady, report.KeySystem);
        Assert.DoesNotContain("play", report.Steps);
    }

    [Fact]
    public void Late_media_while_closing_and_stopping_fills_only_a_missing_key_system()
    {
        var run = ToWatching();
        run.Handle(Playback(PagePlaybackState.Error));
        var prepare = Assert.IsType<SendPagePrepareClose>(Assert.Single(run.Take()));

        AssertNothing(run, run.Handle(Media(2160, keySystem: null)));
        AssertNothing(run, run.Handle(Media(0, "com.widevine.alpha", appId: "plex")));
        AssertNothing(run, run.Handle(Media(0)));
        run.Handle(new PageCloseReady(AppId, prepare.CmdId));
        AssertSent(run, ExpectedStop);
        AssertNothing(run, run.Handle(Media(1080, "com.widevine.alpha")));

        // Wysokość i powód z chwili porażki; system kluczy z pierwszego późnego faktu, który go znał.
        var report = run.Finish();
        Assert.Equal("playbackError", report.Failure);
        Assert.Equal(PlayReady, report.KeySystem);
        Assert.Null(report.MaxHeight);
    }

    [Fact]
    public void Late_media_does_not_replace_a_known_key_system()
    {
        var run = ToWatching();
        run.Handle(Media(720, "com.widevine.alpha"));
        run.Handle(new CdpLost(AppId));
        AssertSent(run, ExpectedStop);

        AssertNothing(run, run.Handle(Media(720)));

        Assert.Equal("com.widevine.alpha", run.Finish().KeySystem);
    }

    [Fact]
    public void Error_screen_after_watch_keeps_the_watch_address_and_closes_the_page_first()
    {
        var run = ToWatching();
        run.Handle(Screen(PageScreenName.Error));

        run.Advance(SmokeFlow.PlaybackTimeout);

        Assert.Equal("error", FailedAndClosed(run, "playbackTimeout").LastScreen);
    }

    [Fact]
    public void Quality_needs_playing_and_the_last_media_fact()
    {
        var run = ToWatching();

        run.Handle(Media(1080));
        AssertSent(run);
        run.Handle(Playback(PagePlaybackState.Paused));
        AssertSent(run);
        run.Handle(Playback(PagePlaybackState.Playing));
        AssertSent(run, Ok(8));
        Assert.Equal(run.Now + SmokeFlow.PauseTimeout, run.WakeAt);
    }

    [Fact]
    public void A_drop_below_1080_before_playing_holds_the_quality_step()
    {
        var run = ToWatching();
        run.Handle(Media(1080));
        run.Handle(Media(720));

        run.Handle(Playback(PagePlaybackState.Playing));
        AssertSent(run);
        run.Handle(Media(1080));

        AssertSent(run, Ok(8));
    }

    [Fact]
    public void Media_and_playback_before_the_watch_screen_count_on_entry()
    {
        var run = ToNavigating();
        run.Handle(Screen(PageScreenName.Profiles));
        run.Advance(SmokeFlow.ActionInterval);
        run.Handle(Screen(PageScreenName.Modal));
        run.Handle(Media(2160, "com.widevine.alpha"));
        run.Handle(Playback(PagePlaybackState.Playing));
        run.Take();

        run.Handle(Screen(PageScreenName.Watch));

        AssertSent(run, Ok(5));
        run.Handle(new ProcessExited(AppId));
        var report = FailedAndStopped(run, "processExited");
        Assert.Equal(2160, report.MaxHeight);
        Assert.Equal("com.widevine.alpha", report.KeySystem);
    }

    [Fact]
    public void Report_keeps_the_last_known_key_system()
    {
        var run = ToWatching();
        run.Handle(Media(720, "com.widevine.alpha"));
        run.Handle(Media(720, keySystem: null));

        run.Handle(new CdpLost(AppId));

        Assert.Equal("com.widevine.alpha", FailedAndStopped(run, "cdpLost").KeySystem);
    }

    // ── Pausing ───────────────────────────────────────────────────────────────

    [Fact]
    public void Pause_retries_the_ok_and_fails_after_three_tries()
    {
        var run = ToPausing();

        run.Handle(Playback(PagePlaybackState.Playing));
        AssertSent(run);
        run.Advance(SmokeFlow.PauseTimeout - Ms);
        AssertSent(run);
        run.Advance(Ms);
        AssertSent(run, Ok(9));
        run.Advance(SmokeFlow.PauseTimeout);
        AssertSent(run, Ok(10));
        run.Advance(SmokeFlow.PauseTimeout);

        var report = FailedAndClosed(run, "pauseTimeout");
        Assert.Equal(3, SmokeFlow.PauseAttempts);
        Assert.Contains("quality", report.Steps);
        Assert.DoesNotContain("pause", report.Steps);
    }

    [Fact]
    public void Pause_on_the_second_try_backs_out()
    {
        var run = ToPausing();
        run.Advance(SmokeFlow.PauseTimeout);
        AssertSent(run, Ok(9));

        run.Handle(Playback(PagePlaybackState.Paused));

        AssertSent(run, new SendPageBack(10, AppId, AdoptionPending: false));
    }

    [Fact]
    public void Player_error_while_pausing_fails_at_once()
    {
        var run = ToPausing();

        run.Handle(Playback(PagePlaybackState.Error));

        FailedAndClosed(run, "playbackError");
    }

    // ── Backing ───────────────────────────────────────────────────────────────

    [Fact]
    public void Missing_back_answer_fails_after_500_ms()
    {
        var run = ToBacking();

        run.Advance(SmokeFlow.BackAnswerTimeout - Ms);
        AssertSent(run);
        run.Advance(Ms);

        FailedAndClosed(run, "backTimeout");
    }

    [Fact]
    public void Answer_to_another_back_is_ignored()
    {
        var run = ToBacking();

        AssertNothing(run, run.Handle(new PageBackAnswered(AppId, 8, Handled: true)));
        AssertNothing(run, run.Handle(new PageBackAnswered("plex", 9, Handled: true)));
        run.Advance(SmokeFlow.BackAnswerTimeout);

        FailedAndClosed(run, "backTimeout");
    }

    [Fact]
    public void Unhandled_back_on_a_screen_that_is_not_root_breaks_the_rule()
    {
        var run = ToBacking();

        run.Handle(new PageBackAnswered(AppId, 9, Handled: false));

        Assert.DoesNotContain("back", FailedAndClosed(run, "backRuleViolated").Steps);
    }

    [Fact]
    public void Handled_back_on_a_root_screen_breaks_the_rule()
    {
        var run = ToBacking();
        run.Handle(new PageBackAnswered(AppId, 9, Handled: true));
        run.Handle(Screen(PageScreenName.Browse));
        run.Advance(SmokeFlow.BackSettle);
        AssertSent(run, new SendPageBack(10, AppId, AdoptionPending: false));

        run.Handle(new PageBackAnswered(AppId, 10, Handled: true));

        Assert.Equal("browse", FailedAndStopped(run, "backRuleViolated").LastScreen);
    }

    [Fact]
    public void The_rule_reads_the_screen_at_the_time_of_sending()
    {
        var run = ToBacking();

        // Ekran zmienia się przed odpowiedzią: `handled` ocenia `watch` z chwili wysłania.
        run.Handle(Screen(PageScreenName.Browse));
        run.Handle(new PageBackAnswered(AppId, 9, Handled: true));
        AssertSent(run);
        run.Advance(SmokeFlow.BackSettle);

        AssertSent(run, new SendPageBack(10, AppId, AdoptionPending: false));
    }

    [Fact]
    public void Handled_back_that_leaves_the_screen_unchanged_fails_after_5_s()
    {
        var run = ToBacking();
        run.Handle(new PageBackAnswered(AppId, 9, Handled: true));

        run.Advance(SmokeFlow.BackLeaveTimeout - Ms);
        AssertSent(run);
        run.Advance(Ms);

        FailedAndClosed(run, "backDidNotLeave");
    }

    [Fact]
    public void Back_waits_until_the_screen_settles_for_1_s_but_at_most_5_s()
    {
        var run = ToBacking();
        run.Handle(new PageBackAnswered(AppId, 9, Handled: true));
        var answeredAt = run.Now;

        // Ekran zmienia się co 0,9 s, ostatni raz 0,5 s przed terminem opuszczenia: Back idzie na tym terminie, nie po 1 s spokoju.
        var settle = SmokeFlow.BackSettle - TimeSpan.FromMilliseconds(100);
        var names = new[] { PageScreenName.Modal, PageScreenName.Browse };
        for (var i = 0; i < 5; i++)
        {
            run.Handle(Screen(names[i % 2]));
            run.Advance(settle);
            AssertSent(run);
        }

        run.Handle(Screen(PageScreenName.Browse));
        run.Advance(answeredAt + SmokeFlow.BackLeaveTimeout - run.Now - Ms);
        AssertSent(run);
        run.Advance(Ms);
        AssertSent(run, new SendPageBack(10, AppId, AdoptionPending: false));
    }

    [Fact]
    public void Screen_that_comes_back_to_the_sent_one_is_not_a_leave()
    {
        var run = ToBacking();
        run.Handle(new PageBackAnswered(AppId, 9, Handled: true));
        run.Handle(Screen(PageScreenName.Modal));
        run.Handle(Screen(PageScreenName.Watch));

        run.Advance(SmokeFlow.BackLeaveTimeout);

        FailedAndClosed(run, "backDidNotLeave");
    }

    [Fact]
    public void Unhandled_back_on_an_error_screen_still_on_the_watch_address_closes_the_page_first()
    {
        var run = ToBacking();
        run.Handle(new PageBackAnswered(AppId, 9, Handled: true));
        run.Handle(Screen(PageScreenName.Error));
        run.Advance(SmokeFlow.BackSettle);
        AssertSent(run, new SendPageBack(10, AppId, AdoptionPending: false));

        run.Handle(new PageBackAnswered(AppId, 10, Handled: false));

        AssertSent(run, new SendPagePrepareClose(11, AppId, AppFailed: false, AdoptionPending: false));
        run.Handle(new PageCloseReady(AppId, 11));
        AssertSent(run, ExpectedStop);
        var report = run.Finish();
        Assert.True(report.Passed);
        Assert.Equal(["window", "hello", "profile", "play", "quality", "pause", "back", "stop"], report.Steps);
        Assert.Equal("error", report.LastScreen);
    }

    [Fact]
    public void Four_handled_backs_without_root_are_a_loop()
    {
        var run = ToBacking();
        var names = new[] { PageScreenName.Modal, PageScreenName.Title };
        for (long cmd = 9; cmd < 9 + SmokeFlow.MaxBacks; cmd++)
        {
            run.Handle(new PageBackAnswered(AppId, cmd, Handled: true));
            run.Handle(Screen(names[cmd % 2]));
            run.Advance(SmokeFlow.BackSettle);
            if (cmd < 8 + SmokeFlow.MaxBacks)
            {
                AssertSent(run, new SendPageBack(cmd + 1, AppId, AdoptionPending: false));
            }
        }

        Assert.Equal(4, SmokeFlow.MaxBacks);
        Assert.DoesNotContain("back", FailedAndStopped(run, "backLoop").Steps);
    }

    // ── Closing ───────────────────────────────────────────────────────────────

    [Fact]
    public void Dropped_prepare_close_stops_at_once()
    {
        var run = ToWatching();
        run.Advance(SmokeFlow.PlaybackTimeout);
        var prepare = Assert.IsType<SendPagePrepareClose>(Assert.Single(run.Take()));

        run.Handle(new PagePrepareCloseDropped(AppId, prepare.CmdId, "noChannel"));

        FailedAndStopped(run, "playbackTimeout");
    }

    [Fact]
    public void Silent_prepare_close_stops_after_3_s_and_keeps_the_reason()
    {
        var run = ToWatching();
        run.Advance(SmokeFlow.PlaybackTimeout);
        var prepare = Assert.IsType<SendPagePrepareClose>(Assert.Single(run.Take()));

        AssertNothing(run, run.Handle(new PageCloseReady(AppId, prepare.CmdId + 1)));
        AssertNothing(run, run.Handle(new PageCloseReady("plex", prepare.CmdId)));
        AssertNothing(run, run.Handle(Playback(PagePlaybackState.Error)));
        AssertNothing(run, run.Handle(Screen(PageScreenName.Browse)));
        run.Advance(SmokeFlow.PrepareCloseTimeout - Ms);
        AssertSent(run);
        run.Advance(Ms);

        Assert.Equal("watch", FailedAndStopped(run, "playbackTimeout").LastScreen);
    }

    [Theory]
    [MemberData(nameof(Crashes))]
    public void Crash_while_closing_stops_at_once_and_keeps_the_reason(IOrchestratorMessage crash, string failure)
    {
        _ = failure;
        var run = ToWatching();
        run.Advance(SmokeFlow.PlaybackTimeout);
        Assert.IsType<SendPagePrepareClose>(Assert.Single(run.Take()));

        run.Handle(crash);

        FailedAndStopped(run, "playbackTimeout");
    }
}
