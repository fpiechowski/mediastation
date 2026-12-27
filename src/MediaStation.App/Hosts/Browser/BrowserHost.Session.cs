using System;
using System.Threading;
using System.Threading.Tasks;
using MediaStation.Core.Config;
using MediaStation.Core.Contracts;

namespace MediaStation.App.Hosts.Browser;

internal sealed partial class BrowserHost
{
    /// <summary>
    /// Result of <see cref="Session.DecideAdoptionNull"/> for a <c>null</c> answer to the adoption question and of <see cref="Session.SettleAdoptionAnswer"/> for
    /// any other answer. <see cref="Stopped"/>: the session is closing, nothing follows. <see cref="Carried"/>: another channel is current (a Renew or a drop
    /// replaced it), the question is still open and goes to the next channel (DW-137).
    /// </summary>
    private enum AdoptionNullDecision
    {
        Stopped,
        Carried,
        Answered,
        LateNull,
        Reload,
    }

    private sealed class Session(string appId, bool adopted = false)
    {
        /// <summary>The session of a website tile: its small script and binding, its own CDP methods (AD-31). Fixed at the start.</summary>
        public bool Website { get; init; }

        /// <summary>The windows of a website tile (<c>BrowserHost.Windows.cs</c>); used under the host's <c>_gate</c>, not the session's.</summary>
        public SiteWindows Windows { get; } = new();

        /// <summary>
        /// The adopted website tile has not shown a new document yet (AD-31): the host adds no binding and rejects every call of it,
        /// because the script of an earlier MediaStation may still run in the page. It survives a reconnect; under <see cref="_gate"/>.
        /// </summary>
        private bool _awaitsDocument;

        private readonly CancellationTokenSource _stop = new();

        /// <summary>
        /// <c>_gate</c> sesji, osobny od <c>_gate</c> hosta (<see cref="BrowserHost._gate"/>). Kolejność blokad jest zawsze
        /// <c>_gate</c> hosta → <c>_gate</c> sesji: host może wołać metody sesji pod swoim zamkiem (watcher wyjścia woła
        /// <see cref="TryMarkExited"/>), a sesja nie trzyma odniesienia do hosta, więc pod tym zamkiem nie bierze zamka hosta.
        /// </summary>
        private readonly object _gate = new();

        /// <summary>Bieżący kanał CDP; <c>null</c> przed połączeniem, w trakcie zerwania i po porażce setupu.</summary>
        private CdpSession? _cdp;
        private volatile bool _stopping;
        private volatile string? _initScript;
        private volatile bool _ready;

        /// <summary>Sesja wysłała już <see cref="PageVersionRejected"/>; pod <see cref="_gate"/>.</summary>
        private bool _versionRejected;

        /// <summary>Watcher zgłosił wyjście procesu sesji (<see cref="ProcessExited"/>); ustawiane pod <see cref="_gate"/>.</summary>
        private volatile bool _exitReported;

        /// <summary>
        /// Odniesienie: <c>loaderId</c> ostatniego dokumentu, o którym wiadomo, że ma skrypt PageRuntime; pod
        /// <see cref="_gate"/>. Przesuwa je tylko <see cref="NoteNavigated"/>, a odczyt drzewa ramek zapisuje je tylko przy
        /// <c>null</c>, więc po wykryciu podmiany stoi aż do <c>Page.frameNavigated</c> z reloadu.
        /// </summary>
        private string? _documentLoaderId;

        /// <summary>Skrypt jest zarejestrowany na bieżącym kanale; pod <see cref="_gate"/>, zerowane w <see cref="TryAttach"/>.</summary>
        private bool _scriptInstalled;

        /// <summary>
        /// Od <see cref="MarkInstalled"/> na bieżącym kanale był dokument ze skryptem PageRuntime (nawigacja głównej ramki albo
        /// przyjęte <c>hello</c>); pod <see cref="_gate"/>, zerowane w <see cref="TryAttach"/>. Spóźniony <c>null</c> z pytania
        /// adopcji nie przeładowuje wtedy strony (AD-10).
        /// </summary>
        private bool _scriptDocumentSeen;

        /// <summary>Pytanie adopcji już przeładowało stronę; pod <see cref="_gate"/>. Najwyżej jeden reload na adopcję.</summary>
        private bool _adoptionReloaded;

        /// <summary>
        /// The adoption question is open (DW-137): it was sent and the current channel has not answered it, no <c>hello</c> was accepted and the session
        /// is not stopped. It survives <see cref="TryAttach"/>, so a reconnect or Renew that finds the same document asks it again on the new channel
        /// instead of reporting a session that never got its answer; under <see cref="_gate"/>.
        /// </summary>
        private bool _adoptionQuestionOpen;

        /// <summary>Trwające czekanie na odpowiedź strony po reloadzie; pod <see cref="_gate"/>.</summary>
        private TaskCompletionSource? _pageAnswer;

        /// <summary>
        /// The manifest whose <c>matches</c> and <c>startUrl</c> every reconnect and Renew uses to tell a document outside the
        /// app (AD-10, "Dokument spoza aplikacji"); set by <see cref="MarkReady"/> for a started and for an adopted session and
        /// kept to the end; under <see cref="_gate"/>.
        /// </summary>
        private DriverManifest? _manifest;

        /// <summary>
        /// The adoption found a document outside the app and no <c>hello</c> has been accepted since (DW-205): only the
        /// <c>trigger</c> of the one navigation back is <c>adoption</c> in this window (12.3). <see cref="TryAttach"/> keeps it,
        /// so it crosses channels; only <see cref="NoteHello"/> clears it; under <see cref="_gate"/>.
        /// </summary>
        private bool _foreignWindow;

        public string AppId { get; } = appId;

        /// <summary>Sesja żywej przeglądarki przejętej przez sondę po restarcie (story 6.5), nie uruchomionej przez host.</summary>
        public bool Adopted { get; } = adopted;

        /// <summary>Okno adoptowanej przeglądarki (powtarzane przez Start, który ją ponownie używa); 0 dla startu.</summary>
        public long Hwnd { get; init; }

        /// <summary>
        /// Skrypt PageRuntime zainstalowanej sesji, a dla strony WWW jej mały skrypt (AD-31); <c>null</c> do końca startu albo udanego CDP po adopcji.
        /// </summary>
        public string? InitScript => _initScript;

        /// <summary>Start zakończony (albo CDP po adopcji gotowe): sesję można odświeżyć i ponownie użyć.</summary>
        public bool Ready => _ready;

        /// <summary>
        /// The CDP port: the one of <c>apps.json</c> for a <c>web</c> app, the one the host picked for a website tile
        /// (<see cref="PickWebsitePort"/>), 0 before the pick. Written and read under the host's <c>_gate</c>.
        /// </summary>
        public int CdpPort { get; set; }

        /// <summary>Trwa pętla reconnectu (po zamknięciu socketu albo odświeżeniu); ustawiana przed jej startem.</summary>
        public volatile bool Reconnecting;

        /// <summary>The session is ready (start or adoption done); it keeps the manifest to the end, for the origin check of every reconnect and Renew (DW-205).</summary>
        public void MarkReady(string initScript, DriverManifest manifest)
        {
            lock (_gate)
            {
                _manifest = manifest;
            }

            _initScript = initScript;
            _ready = true;
        }

        /// <summary>The session of a website tile is ready: it has its script and no manifest (AD-31).</summary>
        public void MarkReady(string websiteScript)
        {
            _initScript = websiteScript;
            _ready = true;
        }

        /// <summary>See <see cref="_awaitsDocument"/>.</summary>
        public bool AwaitsDocument
        {
            get
            {
                lock (_gate)
                {
                    return _awaitsDocument;
                }
            }
        }

        /// <summary>The adoption of a website tile: the browser runs a document that this host did not load (AD-31).</summary>
        public void AwaitDocument()
        {
            lock (_gate)
            {
                _awaitsDocument = true;
            }
        }

        /// <summary>A navigation of the main frame on the current channel: the page has a new document.</summary>
        public void NoteDocument(CdpSession cdp)
        {
            lock (_gate)
            {
                if (ReferenceEquals(_cdp, cdp))
                {
                    _awaitsDocument = false;
                }
            }
        }

        /// <summary>The manifest of <see cref="MarkReady"/>; <c>null</c> before the session is ready.</summary>
        public DriverManifest? Manifest
        {
            get
            {
                lock (_gate)
                {
                    return _manifest;
                }
            }
        }

        /// <summary>Sesja ma bieżący kanał CDP i nie jest zamykana.</summary>
        public bool HasChannel
        {
            get
            {
                lock (_gate)
                {
                    return !_stopping && _cdp is not null;
                }
            }
        }

        /// <summary>Bieżący kanał CDP do wysyłki; <c>null</c>, gdy go nie ma albo sesja jest zamykana.</summary>
        public CdpSession? Channel
        {
            get
            {
                lock (_gate)
                {
                    return _stopping ? null : _cdp;
                }
            }
        }

        /// <summary>Zdejmuje i zwraca bieżący kanał (atomowo); <c>null</c>, gdy go nie ma albo sesja jest zamykana.</summary>
        public CdpSession? DetachCurrent()
        {
            lock (_gate)
            {
                if (_stopping)
                {
                    return null;
                }

                var cdp = _cdp;
                _cdp = null;
                return cdp;
            }
        }

        public volatile IHostProcess? Process;

        /// <summary>Adres WebSocket celu strony z pierwszego połączenia; reconnect wraca tylko do niego.</summary>
        public volatile Uri? Endpoint;

        /// <summary><c>FileVersion</c> binarki sprzed startu (AD-13) albo <c>null</c>, gdy nieznana.</summary>
        public volatile Version? BrowserVersion;

        /// <summary>Sesja jest zamykana (Stop, ponowny start, timeout okna albo wyjście procesu): watcher milczy.</summary>
        public bool Stopping => _stopping;

        /// <summary>
        /// Zaznacza pierwsze odrzucenie wersji strony w sesji; <c>false</c>, gdy już było albo sesja jest zamykana
        /// (atomowo z <see cref="MarkStopping"/>), więc <see cref="PageVersionRejected"/> idzie najwyżej raz.
        /// </summary>
        public bool TryMarkVersionRejected()
        {
            lock (_gate)
            {
                if (_stopping || _versionRejected)
                {
                    return false;
                }

                _versionRejected = true;
                return true;
            }
        }

        /// <summary>Watcher zgłosił już <see cref="ProcessExited"/> tej sesji (DW-3); Stop wysyła wtedy tylko wynik komendy.</summary>
        public bool ExitReported => _exitReported;

        /// <summary>
        /// Watcher zajmuje wyjście procesu (DW-3): atomowo oznacza sesję jako zamykaną i zgłoszoną oraz zwraca bieżący kanał
        /// CDP; <c>false</c>, gdy sesja jest już zamykana (Stop, ponowny start), więc <see cref="ProcessExited"/> idzie
        /// najwyżej raz na proces.
        /// </summary>
        public bool TryMarkExited(out CdpSession? cdp)
        {
            lock (_gate)
            {
                if (_stopping)
                {
                    cdp = null;
                    return false;
                }

                _stopping = true;
                _exitReported = true;
                cdp = _cdp;
                return true;
            }
        }

        /// <summary>Oznacza sesję jako zamykaną i zwraca bieżący kanał CDP do zamknięcia (atomowo z <see cref="TryAttach"/>).</summary>
        public CdpSession? MarkStopping()
        {
            lock (_gate)
            {
                _stopping = true;
                return _cdp;
            }
        }

        /// <summary>Ustawia bieżący kanał CDP; <c>false</c>, gdy sesja jest już zamykana (kanał trzeba zwolnić).</summary>
        public bool TryAttach(CdpSession cdp)
        {
            lock (_gate)
            {
                if (_stopping)
                {
                    return false;
                }

                _cdp = cdp;
                _scriptInstalled = false;
                _scriptDocumentSeen = false;
                return true;
            }
        }

        /// <summary>Skrypt zarejestrowany na <paramref name="cdp"/>: od teraz jego nawigacje dają dokumenty ze skryptem.</summary>
        public void MarkInstalled(CdpSession cdp)
        {
            lock (_gate)
            {
                if (ReferenceEquals(_cdp, cdp))
                {
                    _scriptInstalled = true;
                }
            }
        }

        /// <summary>
        /// Nawigacja głównej ramki przesuwa odniesienie tylko na bieżącym kanale po <see cref="MarkInstalled"/>: dokument
        /// zatwierdzony przed rejestracją skryptu nie ma PageRuntime. Taka nawigacja jest też dowodem dokumentu ze skryptem
        /// (<see cref="DecideAdoptionNull"/>), również bez <c>loaderId</c>.
        /// </summary>
        public void NoteNavigated(CdpSession cdp, string? loaderId)
        {
            lock (_gate)
            {
                if (!ReferenceEquals(_cdp, cdp) || !_scriptInstalled)
                {
                    return;
                }

                _scriptDocumentSeen = true;
                if (!string.IsNullOrEmpty(loaderId))
                {
                    _documentLoaderId = loaderId;
                }
            }
        }

        /// <summary>
        /// Przyjęte <c>hello</c> na <paramref name="cdp"/> po <see cref="MarkInstalled"/>: dokument ma PageRuntime. It also
        /// ends the window of a foreign adoption (<see cref="ForeignWindow"/>).
        /// </summary>
        public void NoteHello(CdpSession cdp)
        {
            lock (_gate)
            {
                if (ReferenceEquals(_cdp, cdp) && _scriptInstalled)
                {
                    _scriptDocumentSeen = true;
                    _foreignWindow = false;
                    _adoptionQuestionOpen = false;
                }
            }
        }

        /// <summary>The adoption question goes out on the current channel (<see cref="AdoptCdpAsync"/>).</summary>
        public void OpenAdoptionQuestion()
        {
            lock (_gate)
            {
                _adoptionQuestionOpen = !_stopping;
            }
        }

        /// <summary>Whether the adoption question is open (<see cref="_adoptionQuestionOpen"/>).</summary>
        public bool AdoptionQuestionOpen
        {
            get
            {
                lock (_gate)
                {
                    return _adoptionQuestionOpen && !_stopping;
                }
            }
        }

        /// <summary>The reload or navigation of a reconnect takes the document over, so the question has nothing left to settle.</summary>
        public void CloseAdoptionQuestion()
        {
            lock (_gate)
            {
                _adoptionQuestionOpen = false;
            }
        }

        /// <summary>
        /// An answer other than <c>null</c> to the adoption question (a live page answered or the delivery failed): on the current channel it settles the
        /// question (<see cref="AdoptionNullDecision.Answered"/>), on another channel it is carried and the question stays open, after a Stop nothing follows.
        /// </summary>
        public AdoptionNullDecision SettleAdoptionAnswer(CdpSession cdp, bool channelGone = false)
        {
            lock (_gate)
            {
                if (_stopping)
                {
                    return AdoptionNullDecision.Stopped;
                }

                // A delivery that failed because the channel itself closed is not an answer of the page: the reconnect that follows asks again,
                // even when the watcher has not detached the channel yet (DW-137).
                if (channelGone || !ReferenceEquals(_cdp, cdp))
                {
                    return AdoptionNullDecision.Carried;
                }

                _adoptionQuestionOpen = false;
                return AdoptionNullDecision.Answered;
            }
        }

        /// <summary>The adoption found a document outside the app: until the first accepted <c>hello</c> the navigation back has <c>trigger: adoption</c>.</summary>
        public void MarkForeign()
        {
            lock (_gate)
            {
                _foreignWindow = true;
            }
        }

        /// <summary>Whether <see cref="MarkForeign"/> was called and no <c>hello</c> has been accepted since.</summary>
        public bool ForeignWindow
        {
            get
            {
                lock (_gate)
                {
                    return _foreignWindow;
                }
            }
        }

        /// <summary>
        /// Rozstrzyga <c>null</c> z pytania adopcji pod jednym <see cref="_gate"/>, więc nawigacja, <c>hello</c>, Stop ani
        /// Renew nie wejdą między sprawdzenia: zamykana sesja to <see cref="AdoptionNullDecision.Stopped"/>, inny kanał to
        /// <see cref="AdoptionNullDecision.Carried"/> (pytanie zostaje otwarte i idzie na następny kanał, DW-137),
        /// dokument ze skryptem od <see cref="MarkInstalled"/> (albo reload już był) to <see cref="AdoptionNullDecision.LateNull"/>,
        /// a w przeciwnym razie zajmuje jedyny reload adopcji (<see cref="AdoptionNullDecision.Reload"/>). The last two settle the question.
        /// </summary>
        public AdoptionNullDecision DecideAdoptionNull(CdpSession cdp)
        {
            lock (_gate)
            {
                if (_stopping)
                {
                    return AdoptionNullDecision.Stopped;
                }

                if (!ReferenceEquals(_cdp, cdp))
                {
                    return AdoptionNullDecision.Carried;
                }

                _adoptionQuestionOpen = false;
                if (_scriptDocumentSeen || _adoptionReloaded)
                {
                    return AdoptionNullDecision.LateNull;
                }

                _adoptionReloaded = true;
                return AdoptionNullDecision.Reload;
            }
        }

        /// <summary>
        /// Porównuje dokument z drzewa ramek z odniesieniem; <c>true</c>, gdy to inny dokument. Bez odniesienia (adopcja,
        /// pierwszy reconnect bez znanego dokumentu) zapisuje je i zwraca <c>false</c>.
        /// </summary>
        public bool CheckDocument(string loaderId)
        {
            lock (_gate)
            {
                if (_documentLoaderId is null)
                {
                    _documentLoaderId = loaderId;
                    return false;
                }

                return !string.Equals(_documentLoaderId, loaderId, StringComparison.Ordinal);
            }
        }

        /// <summary>Uzbraja czekanie na odpowiedź strony; zadanie kończy <see cref="PageAnswered"/>.</summary>
        public Task ExpectHello()
        {
            lock (_gate)
            {
                _pageAnswer = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
                return _pageAnswer.Task;
            }
        }

        /// <summary>Strona odpowiedziała na bieżącym kanale (<c>hello</c> albo koperta z innym major <c>v</c>): koniec czekania.</summary>
        public void PageAnswered()
        {
            lock (_gate)
            {
                _pageAnswer?.TrySetResult();
                _pageAnswer = null;
            }
        }

        /// <summary>Zdejmuje <paramref name="cdp"/>, jeśli to nadal bieżący kanał; <c>false</c>, gdy już go podmieniono.</summary>
        public bool Detach(CdpSession cdp)
        {
            lock (_gate)
            {
                if (!ReferenceEquals(_cdp, cdp))
                {
                    return false;
                }

                _cdp = null;
                return true;
            }
        }

        /// <summary>Kanał jest bieżący, a sesja nie jest zamykana: tylko jego zdarzenia mają skutek.</summary>
        public bool IsCurrent(CdpSession cdp)
        {
            lock (_gate)
            {
                return !_stopping && ReferenceEquals(_cdp, cdp);
            }
        }

        /// <summary>Zamknięcie zażądane z zewnątrz (Stop albo ponowny start).</summary>
        public volatile bool StopRequested;

        public CancellationToken StopToken => _stop.Token;

        public void CancelStart()
        {
            try
            {
                _stop.Cancel();
            }
            catch (ObjectDisposedException)
            {
                // Token już zwolniony: start i tak się skończył.
            }
        }
    }
}
