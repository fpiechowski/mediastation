using System.Diagnostics;
using MediaStation.App.Platform.Window;
using MediaStation.Core.Contracts;
using MediaStation.Core.Logging;

namespace MediaStation.Core.Tests;

/// <summary><c>quit</c> of "End the game" (ticket 3.7, AD-30): one answer with the exit code, and the window of each <c>quit</c> (DW-307).</summary>
public partial class MoonlightHostTests
{
    private const string Uuid = "00000000-0000-4000-8000-000000000001";
    private const string QtWindow = "Qt673QWindowIcon";

    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    public async Task QuitGame_runs_quit_with_the_uuid_and_answers_its_exit_code_once(int exitCode)
    {
        var rig = new Rig(entry: PcSession) { QuitRootExitsAfter = null, QuitExitCode = exitCode };

        rig.Port.QuitGame(new QuitGame(7, AppId, Uuid));
        await rig.Settled(1);

        Assert.Equal(new GameQuitEnded(7, exitCode), Assert.Single(rig.Posted));
        var info = Assert.Single(rig.QuitStarts);
        Assert.Equal(["quit", Uuid], info.ArgumentList);
        Assert.Equal(ProcessWindowStyle.Hidden, info.WindowStyle);
        Assert.False(info.UseShellExecute);
        var entry = Assert.Single(rig.Log.Entries, e => e.Msg == "moonlightQuit");
        Assert.Equal(["appId", "cmdId", "pid"], entry.Data!.Keys.Order());
        Assert.DoesNotContain(rig.Log.Entries.SelectMany(e => e.Data!.Values), value => value?.ToString()?.Contains(Uuid, StringComparison.Ordinal) == true);
        Assert.Equal(1, Assert.Single(rig.QuitProcesses).DisposeCalls);
        Assert.Empty(rig.Starts);
    }

    [Theory]
    [InlineData("null", "startFailed")]
    [InlineData("throws", "error")]
    [InlineData("noClient", "clientNotFound")]
    public async Task A_quit_that_does_not_start_answers_once_with_no_code(string failure, string reason)
    {
        var rig = new Rig(entry: PcSession, fileExists: failure == "noClient" ? _ => false : null) { QuitRootExitsAfter = null };
        rig.QuitReturnsNull = failure == "null";
        rig.QuitThrows = failure == "throws";

        rig.Port.QuitGame(new QuitGame(7, AppId, Uuid));
        await rig.Settled(1);

        Assert.Equal(new GameQuitEnded(7, null), Assert.Single(rig.Posted));
        var warning = Assert.Single(rig.Log.Entries, e => e.Level >= LogLevel.Warn);
        Assert.Equal("moonlightQuitFailed", warning.Msg);
        Assert.Equal(reason, warning.Data!["reason"]);
    }

    [Fact]
    public async Task A_quit_that_runs_30_s_is_killed_and_answers_once_with_no_code()
    {
        var rig = new Rig(entry: PcSession) { QuitRootExitsAfter = null, QuitExitCode = null };
        var started = rig.Time.GetUtcNow();

        rig.Port.QuitGame(new QuitGame(7, AppId, Uuid));
        await rig.AdvanceFor(TimeSpan.FromSeconds(29));
        await Task.Delay(50, Ct);

        Assert.Empty(rig.Posted);
        Assert.Equal(0, Assert.Single(rig.QuitProcesses).KillCalls);

        await rig.AdvanceUntil(() => rig.Posted.Count >= 1);
        await rig.Settled(1);

        Assert.True(rig.Time.GetUtcNow() - started >= TimeSpan.FromSeconds(30));
        Assert.Equal(new GameQuitEnded(7, null), Assert.Single(rig.Posted));
        Assert.Equal(1, Assert.Single(rig.QuitProcesses).KillCalls);
        Assert.Single(rig.Log.Entries, e => e.Msg == "moonlightQuitTimedOut");
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task A_visible_Qt_window_of_quit_goes_out_once_and_a_hidden_one_never(bool visible)
    {
        var rig = new Rig(entry: PcSession) { QuitRootExitsAfter = null, QuitExitCode = null };
        var chosen = rig.Time.GetUtcNow();
        rig.Port.QuitGame(new QuitGame(7, AppId, Uuid));
        await rig.AdvanceUntil(() => rig.QuitProcesses.Count == 1);
        var quit = Assert.Single(rig.QuitProcesses);
        rig.Windows.Add(new WindowInfo(901, quit.Id, QtWindow, Visible: visible, HasOwner: false));

        if (visible)
        {
            // MediaStation must be on top again within 2 s of the choice (E03-REQ-22), so the report cannot be later.
            await rig.AdvanceUntil(() => rig.Posted.OfType<QuitWindowShown>().Any());
            Assert.True(rig.Time.GetUtcNow() - chosen < TimeSpan.FromSeconds(2));
        }

        await rig.AdvanceFor(TimeSpan.FromSeconds(2));
        quit.Exit();
        await rig.AdvanceUntil(() => rig.Posted.OfType<GameQuitEnded>().Any());

        Assert.Equal(visible ? [new QuitWindowShown(901)] : [], rig.Posted.OfType<QuitWindowShown>());
    }

    // The process of `quit` has the client file, but it is no client: the search for a foreign client before a start skips it (AD-30).
    [Fact]
    public async Task A_start_during_the_quit_of_an_end_leaves_the_quit_process()
    {
        var rig = new Rig(entry: PcSession) { QuitRootExitsAfter = null, QuitExitCode = null };
        rig.Port.QuitGame(new QuitGame(7, AppId, Uuid));
        await rig.AdvanceUntil(() => rig.QuitProcesses.Count == 1);
        var info = Assert.Single(rig.QuitStarts);
        var quit = rig.Client(rig.QuitProcesses[0].Id, info.FileName, $"\"{info.FileName}\" {string.Join(' ', info.ArgumentList)}", window: false);

        await rig.StartAttached(8);

        Assert.False(quit.HasExited);
        Assert.Equal(0, Assert.Single(rig.QuitProcesses).KillCalls);
        Assert.Single(rig.Starts);
        Assert.Empty(rig.PostedCloses);
        Assert.DoesNotContain(rig.Log.Entries, e => e.Msg == "moonlightForeignClientClosed");

        rig.QuitProcesses[0].Exit();
        await rig.AdvanceUntil(() => rig.Posted.OfType<GameQuitEnded>().Any());
    }

    // The old entry with `host` and `app` keeps its `quit` (AD-10); only the report of its window is new (DW-307).
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task The_quit_of_a_stop_reports_its_visible_window_once(bool visible)
    {
        var rig = new Rig { QuitRootExitsAfter = null, QuitExitCode = null };
        var process = await rig.StartAttached(1);

        rig.Port.Stop(new StopApp(2, AppId));
        await rig.AdvanceUntil(() => rig.QuitProcesses.Count == 1);
        rig.Windows.Add(new WindowInfo(901, rig.QuitProcesses[0].Id, QtWindow, Visible: visible, HasOwner: false));
        await rig.AdvanceFor(TimeSpan.FromSeconds(2));
        process.Exit();
        await rig.AdvanceUntil(() => rig.Posted.OfType<CommandCompleted>().Count() >= 2);

        Assert.Equal(visible ? [new QuitWindowShown(901)] : [], rig.Posted.OfType<QuitWindowShown>());
    }
}
