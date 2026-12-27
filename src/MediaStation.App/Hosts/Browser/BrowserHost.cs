using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using MediaStation.App.Platform.Window;
using MediaStation.Core.Config;
using MediaStation.Core.Contracts;
using MediaStation.Core.Logging;
using MediaStation.Core.Ports;

namespace MediaStation.App.Hosts.Browser;

/// <summary>Start procesu przeglądarki z plikiem wykonywalnym i argumentami (seam dla testów).</summary>
internal interface IBrowserProcessLauncher
{
    /// <summary>Zwraca proces albo <c>null</c>, gdy system go nie uruchomił.</summary>
    IHostProcess? Start(string executable, IReadOnlyList<string> arguments);
}

/// <summary>
/// BrowserHost (AD-1, AD-4, AD-10, AD-13): uruchamia Edge/Chrome z wpisu <c>apps.json</c> z profilem
/// <c>profiles\&lt;appId&gt;</c>, flagami AD-1 i <c>--kiosk</c>; raportuje <see cref="AppWindowAttached"/>, gdy tylko okno
/// istnieje (attach nie czeka na CDP), potem łączy surowy klient CDP na <c>127.0.0.1:&lt;cdpPort&gt;</c>, instaluje
/// binding i PageRuntime, nawiguje na start URL z manifestu drivera i loguje <c>hello</c> strony.
/// Story 6.3: binding wraca po każdej nawigacji głównej ramki, a zerwane CDP żywej sesji host łączy ponownie z tym
/// samym celem strony (backoff, termin <c>cdpReconnectTimeout</c>) i instaluje binding, <c>Page.enable</c> i skrypt na
/// nowej sesji; bez sukcesu w terminie wysyła <see cref="CdpLost"/>. W trakcie zerwania sesja nie ma kanału CDP i nic
/// nie jest buforowane ani powtarzane po powrocie.
/// Story 6.4 (AD-13): przed każdym startem sprawdza profil (<c>lockfile</c>) i port CDP i przy zajętym odpowiada
/// <see cref="ErrorCode.ProfileInUse"/> albo <see cref="ErrorCode.PortInUse"/> bez startu; loguje <c>FileVersion</c>
/// binarki i <c>Last Version</c> profilu (<c>browserVersion</c>, <c>browserVersionChanged</c> przed <c>appLaunch</c>),
/// a po podpięciu potwierdza wersję przez <c>Browser.getVersion</c>. Stop czeka do 5 s na wyjście korzenia po zabiciu
/// drzewa, więc kontrola ponownego startu nie widzi starej przeglądarki. <see cref="ProcessExited"/> idzie najwyżej raz
/// na uruchomiony albo adoptowany proces (DW-3): Stop po wyjściu zgłoszonym już przez watcher loguje
/// <c>exitAlreadyReported</c> i wysyła tylko <see cref="CommandCompleted"/>.
/// Story 6.5 (AD-10, AD-13): sonda <see cref="ProbeExisting"/> szuka w liniach poleceń procesów żywego korzenia
/// z profilem aplikacji i oknem, adoptuje go bez drugiego startu (<see cref="AppWindowAttached"/>, watcher wyjścia),
/// a potem łączy CDP na porcie aplikacji i instaluje tylko binding, <c>Page.enable</c> i skrypt. Adoptowana sesja
/// działa jak uruchomiona (reconnect, Stop, odświeżenie); bez CDP daje <c>cdpUnavailable</c> i <see cref="CdpLost"/>,
/// a zostaje zarejestrowana, żeby Close/Restart zabiły osierocone drzewo. Start w trakcie sondy czeka na nią i
/// używa gotowej adoptowanej sesji zamiast startu. <see cref="RenewSession"/> po wybudzeniu zdejmuje bieżący kanał
/// CDP i uruchamia pętlę reconnectu 6.3 do tego samego celu.
/// Story 6.6 (AD-6, AD-7): wstrzykuje bundle IIFE PageRuntime z <c>page\runtime.js</c> owinięty w funkcję z configiem
/// (<see cref="BrowserLaunch.BuildInitScript"/>). Kopertę strony z innym major <c>v</c> loguje jako
/// <c>pageMessageRejected</c> z <c>reason: version</c> i raportuje <see cref="PageVersionRejected"/> najwyżej raz na
/// sesję (tylko bieżącą i niezamykaną), a Orchestrator oznacza kafelek stanem <c>Failed</c> jak po <see cref="CdpLost"/>.
/// Story 7.3 (AD-1, AD-10, DW-56): po reconnekcie i przy adopcji host czyta <c>Page.getFrameTree</c> po rejestracji
/// skryptu i pamięta <c>loaderId</c> ostatniego dokumentu ze skryptem. Inny dokument po reconnekcie dostaje jeden
/// <c>Page.reload</c> bez UI, a brak <c>hello</c> w <c>cdpReconnectTimeout</c> od reloadu daje <c>cdpLost</c> i
/// <see cref="CdpLost"/>, czyli <c>Failed</c> i J4. Ten sam dokument nie jest ruszany, a adopcja i pierwszy reconnect bez
/// znanego dokumentu tylko zapisują odniesienie.
/// Story 7.6 (AD-1, AD-7): <see cref="SendPageAction"/> idzie do strony jednym <c>Runtime.evaluate</c> ze zdarzeniem
/// <c>__msDeliver</c>. Host nie czeka na stronę, niczego nie buforuje ani nie ponawia po przerwie CDP, a wynik zostaje w
/// logu: <c>pageActionDelivered</c> albo <c>pageActionDropped</c> z powodem. Kod jest w <c>BrowserHost.Transport.cs</c>.
/// Ticket 12.12 (AD-14): with <c>adoptionPending</c> in any <c>SendPage*</c> command (<see cref="SendPageAction"/>, <see cref="SendPageBack"/>,
/// <see cref="SendPagePause"/>, <see cref="SendPagePrepareClose"/>, <see cref="SendPageOsk"/>; the adoption still waits for the page), a page that
/// was not reached is <c>info</c> with <c>reason: adoptionPending</c> instead of a warning.
/// Story 7.12 (AD-7): <see cref="SendPageBack"/> idzie tą samą drogą z <c>id</c> <c>{prefiks}-b{cmdId}</c>, a <c>backResult</c> z tym
/// prefiksem wraca do Orchestratora jako <see cref="PageBackAnswered"/>; o wyjściu na ekran główny decyduje Orchestrator.
/// Story 7.15 (AD-7): <c>playback</c> ze strony to wpis <c>pagePlayback</c> i Event <see cref="PagePlaybackReported"/>, bez kończenia
/// czekania po reloadzie, bo fakt może przyjść ze starego dokumentu.
/// Story 7.17 (AD-5, AD-7, AD-10): <see cref="SendPagePause"/> idzie tą samą drogą z <c>id</c> <c>{prefiks}-p{cmdId}</c>. <c>pauseResult</c> wraca jako <see cref="PagePauseAnswered"/>,
/// nieudane dostarczenie jako <see cref="PagePauseDropped"/>, a gotowość strony po reconnekcie do tego samego dokumentu, po każdym przyjętym <c>hello</c> i po adopcji jako <see cref="PageSessionReady"/>.
/// Story 7.19 (AD-7, AD-14): <see cref="SendPagePrepareClose"/> idzie tą samą drogą z <c>id</c> <c>{prefiks}-c{cmdId}</c>. <c>closeReady</c>, zwykle z nowego dokumentu, wraca jako <see cref="PageCloseReady"/>,
/// a nieudane dostarczenie jako <see cref="PagePrepareCloseDropped"/>. Host nie ma tu terminu i nie czeka na stronę: <see cref="StopApp"/> przychodzi od Orchestratora.
/// Story 7.20 (AD-7, AD-9): <c>textFocus</c> ze strony to wpis <c>pageTextFocus</c> z samym <c>active</c> i Event <see cref="PageTextFocusReported"/>, bez kończenia czekania po reloadzie. Ticket 8.4 (AD-7, AD-9): <see cref="SendPageOsk"/> idzie tą samą drogą z <c>id</c> <c>{prefiks}-o{cmdId}</c>, a znak z OSK to <see cref="IWebTextSink.InsertText"/> przez <c>Input.insertText</c> (<c>BrowserHost.TextSink.cs</c>), bez logu treści.
/// Story 7.23 (AD-7, AD-13): <c>screen</c> daje po wpisie <c>pageScreen</c> Event <see cref="PageScreenReported"/>, a <c>media</c> wpis <c>pageMedia</c> i Event <see cref="PageMediaReported"/>;
/// oba czyta tryb <c>--smoke</c>, Orchestrator je ignoruje, a żaden nie kończy czekania po reloadzie.
/// Ticket 2.1 (AD-31): an own website tile uses the same start, stop and reconnect without the page assets, on a port that
/// the host picks; its code is in <c>BrowserHost.Website.cs</c>.
/// Ticket 2.3 (AD-31): the tile has its small script <c>page\website.js</c> and the binding in an isolated world, which send only
/// <c>hello</c> and <c>textFocus</c>, and the probe adopts its running browser with the port of the command line, without a
/// navigation; until the first new document of an adopted tile the host adds no binding.
/// Ticket 2.8 (AD-31): the pages that a website tile opens are part of it, with full screen, Back and the keyboard; the code is in
/// <c>BrowserHost.Windows.cs</c>.
/// Sam nigdy nie pokazuje, nie wynosi i nie minimalizuje okien (AD-14, AD-15). Metody portu tylko zlecają pracę
/// w tle i nie rzucają przez granicę portu (AD-4).
/// </summary>
internal sealed partial class BrowserHost : IAppHostPort, IWebTextSink
{
    /// <summary>Źródło wpisów logu hosta.</summary>
    public const string Src = "browser";

    /// <summary>Plik PageRuntime w katalogu <c>page</c> obok exe.</summary>
    public const string RuntimeFileName = "runtime.js";

    /// <summary>The script of a website tile in the <c>page</c> folder next to the exe (AD-31).</summary>
    public const string WebsiteScriptFileName = "website.js";

    /// <summary>
    /// The name of the isolated world of the script and the binding of a website tile (AD-31): the page cannot see either of them.
    /// </summary>
    public const string WebsiteWorldName = "__msWebsite";

    /// <summary>Plik w katalogu głównym <c>user-data-dir</c> z wersją przeglądarki z jej poprzedniego startu (AD-13).</summary>
    public const string LastVersionFileName = "Last Version";

    private readonly ILog _log;
    private readonly Action<IOrchestratorMessage> _post;
    /// <summary>The <c>web</c> apps and the own website tiles of the last <see cref="SetRegistry"/>; replaced as a whole, never changed.</summary>
    private volatile IReadOnlyDictionary<string, AppEntry> _apps = new Dictionary<string, AppEntry>(StringComparer.Ordinal);
    private readonly string _profilesDir;
    private readonly string _pageDir;
    private readonly TimeSpan _cdpConnectTimeout;
    private readonly TimeSpan _cdpReconnectTimeout;
    private readonly Func<BrowserKind, string?> _resolveBrowser;
    private readonly IBrowserProcessLauncher _launcher;
    private readonly Func<int, WindowInfo?> _findWindow;
    private readonly Func<int, bool, CancellationToken, Task<ICdpTransport?>> _connect;
    private readonly Func<Uri, CancellationToken, Task<ICdpTransport?>> _reconnect;
    private readonly Func<int, CancellationToken, Task<IReadOnlyList<Uri>?>> _listPages;
    private readonly Func<int, IReadOnlyList<long>> _listWindows;
    private readonly Func<long, bool> _closeWindow;
    private readonly Func<string, string?> _readFile;
    private readonly Func<string, string?> _readFileVersion;
    private readonly Func<string, bool> _isProfileInUse;
    private readonly Func<int, bool> _isPortInUse;
    private readonly Func<IReadOnlyList<KeyValuePair<int, string>>> _commandLines;
    private readonly Func<int, IHostProcess?> _openProcess;
    private readonly TimeProvider _time;

    /// <summary>
    /// <c>_gate</c> hosta: <see cref="_sessions"/>, <see cref="_exitsReported"/> i sondy. Kolejność blokad jest zawsze
    /// <c>_gate</c> hosta → <c>_gate</c> sesji (<see cref="Session"/>): <see cref="WatchExit"/> woła
    /// <see cref="Session.TryMarkExited"/> pod tym zamkiem, a sesja nie trzyma odniesienia do hosta, więc nigdy nie bierze
    /// go pod swoim. Nie wołaj kodu hosta pod <c>_gate</c> sesji.
    /// </summary>
    private readonly object _gate = new();
    private readonly Dictionary<string, Session> _sessions = new(StringComparer.Ordinal);

    /// <summary>
    /// Aplikacje, których watcher zgłosił już <see cref="ProcessExited"/> i wyrejestrował bieżącą sesję (DW-3): Stop bez
    /// sesji nie wysyła drugiego faktu. Rejestracja nowej sesji (start, adopcja) i Stop zdejmują wpis; pod <see cref="_gate"/>.
    /// </summary>
    private readonly HashSet<string> _exitsReported = new(StringComparer.Ordinal);

    /// <summary>Ostatnia sonda każdej aplikacji (nigdy nie kończy się wyjątkiem); Start czeka na nią przed swoją ścieżką.</summary>
    private readonly Dictionary<string, Task> _probes = new(StringComparer.Ordinal);

    internal BrowserHost(
        ILog log,
        Action<IOrchestratorMessage> post,
        string profilesDir,
        string pageDir,
        TimeSpan cdpConnectTimeout,
        TimeSpan cdpReconnectTimeout,
        Func<BrowserKind, string?> resolveBrowser,
        IBrowserProcessLauncher launcher,
        Func<int, WindowInfo?> findWindow,
        Func<int, bool, CancellationToken, Task<ICdpTransport?>> connect,
        Func<Uri, CancellationToken, Task<ICdpTransport?>> reconnect,
        Func<int, CancellationToken, Task<IReadOnlyList<Uri>?>> listPages,
        Func<int, IReadOnlyList<long>> listWindows,
        Func<long, bool> closeWindow,
        Func<string, string?> readFile,
        Func<string, string?> readFileVersion,
        Func<string, bool> isProfileInUse,
        Func<int, bool> isPortInUse,
        Func<IReadOnlyList<KeyValuePair<int, string>>> commandLines,
        Func<int, IHostProcess?> openProcess,
        TimeProvider time)
    {
        ArgumentNullException.ThrowIfNull(log);
        ArgumentNullException.ThrowIfNull(post);
        ArgumentException.ThrowIfNullOrWhiteSpace(profilesDir);
        ArgumentException.ThrowIfNullOrWhiteSpace(pageDir);
        ArgumentOutOfRangeException.ThrowIfLessThanOrEqual(cdpConnectTimeout, TimeSpan.Zero);
        ArgumentOutOfRangeException.ThrowIfLessThanOrEqual(cdpReconnectTimeout, TimeSpan.Zero);
        ArgumentNullException.ThrowIfNull(resolveBrowser);
        ArgumentNullException.ThrowIfNull(launcher);
        ArgumentNullException.ThrowIfNull(findWindow);
        ArgumentNullException.ThrowIfNull(connect);
        ArgumentNullException.ThrowIfNull(reconnect);
        ArgumentNullException.ThrowIfNull(listPages);
        ArgumentNullException.ThrowIfNull(listWindows);
        ArgumentNullException.ThrowIfNull(closeWindow);
        ArgumentNullException.ThrowIfNull(readFile);
        ArgumentNullException.ThrowIfNull(readFileVersion);
        ArgumentNullException.ThrowIfNull(isProfileInUse);
        ArgumentNullException.ThrowIfNull(isPortInUse);
        ArgumentNullException.ThrowIfNull(commandLines);
        ArgumentNullException.ThrowIfNull(openProcess);
        ArgumentNullException.ThrowIfNull(time);

        _log = log;
        _post = post;
        _profilesDir = profilesDir;
        _pageDir = pageDir;
        _cdpConnectTimeout = cdpConnectTimeout;
        _cdpReconnectTimeout = cdpReconnectTimeout;
        _resolveBrowser = resolveBrowser;
        _launcher = launcher;
        _findWindow = findWindow;
        _connect = connect;
        _reconnect = reconnect;
        _listPages = listPages;
        _listWindows = listWindows;
        _closeWindow = closeWindow;
        _readFile = readFile;
        _readFileVersion = readFileVersion;
        _isProfileInUse = isProfileInUse;
        _isPortInUse = isPortInUse;
        _commandLines = commandLines;
        _openProcess = openProcess;
        _time = time;
    }

    /// <summary>Takes the <c>web</c> and <c>website</c> entries of the registry (AD-25). A running session keeps its own type.</summary>
    public void SetRegistry(SetAppRegistry command)
    {
        ArgumentNullException.ThrowIfNull(command);
        _apps = command.Entries.Where(static app => app is WebApp or WebsiteApp).ToDictionary(static app => app.Id, StringComparer.Ordinal);
    }

    /// <summary>Zleca start w tle; wynik wraca jako Events z tym samym <c>cmdId</c>.</summary>
    public void Start(StartApp command)
    {
        ArgumentNullException.ThrowIfNull(command);

        try
        {
            _ = Task.Run(() => StartCoreAsync(command));
        }
        catch (Exception ex) when (ex is not OutOfMemoryException)
        {
            Fail(command, ex);
        }
    }

    /// <summary>
    /// Zamyka sesję w tle (CDP, okno do 3 s, drzewo procesów) i potwierdza <see cref="ProcessExited"/> oraz
    /// <see cref="CommandCompleted"/>; brak sesji to też sukces (idempotentny stop).
    /// </summary>
    public void Stop(StopApp command)
    {
        ArgumentNullException.ThrowIfNull(command);

        try
        {
            _ = Task.Run(() => StopCoreAsync(command));
        }
        catch (Exception ex) when (ex is not OutOfMemoryException)
        {
            Fail(command, ex);
        }
    }

    /// <summary>
    /// Sonda w tle (story 6.5, AD-10): żywy korzeń z profilem aplikacji i oknem jest adoptowany bez startu, potem host
    /// łączy CDP. Brak korzenia albo okna to cisza (tylko wpis <c>probeExisting</c>). Zadanie sondy nigdy nie kończy się
    /// wyjątkiem, a Start tej samej aplikacji czeka na nie; sonda nie jest ponawiana.
    /// </summary>
    public void Probe(ProbeExisting command)
    {
        ArgumentNullException.ThrowIfNull(command);

        try
        {
            // Rejestracja przed powrotem z metody portu: StartApp wysłany po sondzie zawsze ją zobaczy.
            lock (_gate)
            {
                _probes[command.AppId] = Task.Run(() => ProbeCoreAsync(command));
            }
        }
        catch (Exception ex) when (ex is not OutOfMemoryException)
        {
            _log.Error(Src, "browserCommandFailed", ex, new Dictionary<string, object?> { ["cmdId"] = command.CmdId });
        }
    }

    /// <summary>
    /// Odświeżenie sesji po wybudzeniu (story 6.5, AD-10) w tle: gotowa sesja z bieżącym kanałem CDP traci go, a pętla
    /// reconnectu 6.3 łączy się z tym samym celem; porażka kończy się <see cref="CdpLost"/>. W pozostałych przypadkach
    /// tylko wpis <c>renewSession</c> z powodem.
    /// </summary>
    public void Renew(RenewSession command)
    {
        ArgumentNullException.ThrowIfNull(command);

        try
        {
            _ = Task.Run(() => RenewCore(command));
        }
        catch (Exception ex) when (ex is not OutOfMemoryException)
        {
            _log.Error(Src, "browserCommandFailed", ex, new Dictionary<string, object?> { ["cmdId"] = command.CmdId });
        }
    }

    private void Fail(Command command, Exception ex)
    {
        _log.Error(Src, "browserCommandFailed", ex, new Dictionary<string, object?> { ["cmdId"] = command.CmdId });
        _post(new CommandFailed(command.CmdId, ErrorCode.Unexpected));
    }
}
