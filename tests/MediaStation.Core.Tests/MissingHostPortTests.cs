using MediaStation.App.Hosts;
using MediaStation.Core.Contracts;
using MediaStation.Core.Logging;

namespace MediaStation.Core.Tests;

/// <summary>
/// Adapter „brak hosta”: <c>StartApp</c> i <c>StopApp</c> nie robią niczego, zostawiają
/// <c>startWithoutHost</c>/<c>stopWithoutHost</c> w logu i wkładają <c>CommandFailed{same cmdId, Unexpected}</c>
/// do kolejki bez wyjątku przez granicę portu. <c>ProbeExisting</c> i <c>RenewSession</c> milczą:
/// brak hosta to brak aplikacji do adopcji i brak sesji CDP do odświeżenia.
/// </summary>
public class MissingHostPortTests
{
    [Theory]
    [InlineData("netflix")]
    [InlineData("moonlight-pc")]
    public void Start_logs_and_posts_command_failed_with_same_cmd_id(string appId)
    {
        var log = new RecordingLog();
        var posted = new List<IOrchestratorMessage>();
        var port = new MissingHostPort(log, posted.Add);

        port.Start(new StartApp(7, appId));

        var failed = Assert.IsType<CommandFailed>(Assert.Single(posted));
        Assert.Equal(7, failed.CmdId);
        Assert.Equal(ErrorCode.Unexpected, failed.ErrorCode);
        var entry = Assert.Single(log.Entries);
        Assert.Equal(LogLevel.Warn, entry.Level);
        Assert.Equal(MissingHostPort.Src, entry.Src);
        Assert.Equal("startWithoutHost", entry.Msg);
        Assert.Equal(7L, entry.Data!["cmdId"]);
        Assert.Equal(appId, entry.Data["appId"]);
    }

    [Fact]
    public void Stop_logs_and_posts_command_failed_with_same_cmd_id()
    {
        var log = new RecordingLog();
        var posted = new List<IOrchestratorMessage>();
        var port = new MissingHostPort(log, posted.Add);

        port.Stop(new StopApp(9, "netflix"));

        var failed = Assert.IsType<CommandFailed>(Assert.Single(posted));
        Assert.Equal(9, failed.CmdId);
        Assert.Equal(ErrorCode.Unexpected, failed.ErrorCode);
        var entry = Assert.Single(log.Entries);
        Assert.Equal(LogLevel.Warn, entry.Level);
        Assert.Equal(MissingHostPort.Src, entry.Src);
        Assert.Equal("stopWithoutHost", entry.Msg);
        Assert.Equal(9L, entry.Data!["cmdId"]);
        Assert.Equal("netflix", entry.Data["appId"]);
    }

    [Fact]
    public void Quit_of_a_game_logs_and_posts_command_failed_with_same_cmd_id()
    {
        var log = new RecordingLog();
        var posted = new List<IOrchestratorMessage>();
        var port = new MissingHostPort(log, posted.Add);

        port.QuitGame(new QuitGame(11, "moonlight-pc", "00000000-0000-4000-8000-000000000001"));

        var failed = Assert.IsType<CommandFailed>(Assert.Single(posted));
        Assert.Equal(11, failed.CmdId);
        var entry = Assert.Single(log.Entries);
        Assert.Equal((LogLevel.Warn, "quitWithoutHost"), (entry.Level, entry.Msg));
        Assert.Equal(["appId", "cmdId"], entry.Data!.Keys.Order());
    }

    [Fact]
    public void Probe_publishes_nothing_and_logs_nothing()
    {
        var log = new RecordingLog();
        var posted = new List<IOrchestratorMessage>();
        var port = new MissingHostPort(log, posted.Add);

        var exception = Record.Exception(() => port.Probe(new ProbeExisting(3, "netflix")));

        Assert.Null(exception);
        Assert.Empty(posted);
        Assert.Empty(log.Entries);
    }

    [Fact]
    public void Renew_publishes_nothing_and_logs_nothing()
    {
        var log = new RecordingLog();
        var posted = new List<IOrchestratorMessage>();
        var port = new MissingHostPort(log, posted.Add);

        var exception = Record.Exception(() => port.Renew(new RenewSession(4, "netflix")));

        Assert.Null(exception);
        Assert.Empty(posted);
        Assert.Empty(log.Entries);
    }

    [Fact]
    public void Send_action_publishes_nothing_and_logs_nothing()
    {
        var log = new RecordingLog();
        var posted = new List<IOrchestratorMessage>();
        var port = new MissingHostPort(log, posted.Add);

        var exception = Record.Exception(() => port.SendAction(new SendPageAction(5, "netflix", PageActionKey.Ok, Repeat: false, AdoptionPending: false)));

        Assert.Null(exception);
        Assert.Empty(posted);
        Assert.Empty(log.Entries);
    }

    [Fact]
    public void Send_back_publishes_nothing_and_logs_nothing()
    {
        var log = new RecordingLog();
        var posted = new List<IOrchestratorMessage>();
        var port = new MissingHostPort(log, posted.Add);

        var exception = Record.Exception(() => port.SendBack(new SendPageBack(5, "netflix", AdoptionPending: false)));

        Assert.Null(exception);
        Assert.Empty(posted);
        Assert.Empty(log.Entries);
    }

    [Fact]
    public void Navigate_back_publishes_nothing_and_logs_nothing()
    {
        var log = new RecordingLog();
        var posted = new List<IOrchestratorMessage>();
        var port = new MissingHostPort(log, posted.Add);

        var exception = Record.Exception(() => port.NavigateBack(new NavigateBack(5, "site-0a1b2c3d")));

        Assert.Null(exception);
        Assert.Empty(posted);
        Assert.Empty(log.Entries);
    }

    [Fact]
    public void Send_pause_publishes_nothing_and_logs_nothing()
    {
        var log = new RecordingLog();
        var posted = new List<IOrchestratorMessage>();
        var port = new MissingHostPort(log, posted.Add);

        var exception = Record.Exception(() => port.SendPause(new SendPagePause(5, "netflix", AdoptionPending: false)));

        Assert.Null(exception);
        Assert.Empty(posted);
        Assert.Empty(log.Entries);
    }

    [Fact]
    public void Send_prepare_close_publishes_nothing_and_logs_nothing()
    {
        var log = new RecordingLog();
        var posted = new List<IOrchestratorMessage>();
        var port = new MissingHostPort(log, posted.Add);

        var exception = Record.Exception(() => port.SendPrepareClose(new SendPagePrepareClose(5, "netflix", AppFailed: false, AdoptionPending: false)));

        Assert.Null(exception);
        Assert.Empty(posted);
        Assert.Empty(log.Entries);
    }
}
