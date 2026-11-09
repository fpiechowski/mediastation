using System;
using System.Threading;
using System.Threading.Tasks;
using MediaStation.Core.Config;
using MediaStation.Core.Contracts;

namespace MediaStation.App.Hosts.Browser;

internal sealed partial class BrowserHost
{
    /// <summary>Wynik <see cref="Session.DecideAdoptionNull"/> dla odpowiedzi <c>null</c> na pytanie adopcji.</summary>
    private enum AdoptionNullDecision
    {
        NotCurrent,
        LateNull,
        Reload,
    }

    private sealed class Session(string appId, bool adopted = false)
    {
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

        /// <summary>Trwające czekanie na odpowiedź strony po reloadzie; pod <see cref="_gate"/>.</summary>
        private TaskCompletionSource? _pageAnswer;

        /// <summary>
        /// The adoption found a document outside the app (AD-10, "Dokument spoza aplikacji"): the manifest whose
        /// <c>matches</c> and <c>startUrl</c> a reconnect or Renew uses before the first accepted <c>hello</c>; under
        /// <see cref="_gate"/>. <see cref="TryAttach"/> keeps it, so it crosses channels; only <see cref="NoteHello"/> clears it.
        /// </summary>
        private DriverManifest? _foreignManifest;

        public string AppId { get; } = appId;

        /// <summary>Sesja żywej przeglądarki przejętej przez sondę po restarcie (story 6.5), nie uruchomionej przez host.</summary>
        public bool Adopted { get; } = adopted;

        /// <summary>Okno adoptowanej przeglądarki (powtarzane przez Start, który ją ponownie używa); 0 dla startu.</summary>
        public long Hwnd { get; init; }

        /// <summary>Skrypt PageRuntime zainstalowanej sesji; <c>null</c> do końca startu albo udanego CDP po adopcji.</summary>
        public string? InitScript => _initScript;

        /// <summary>Start zakończony (albo CDP po adopcji gotowe): sesję można odświeżyć i ponownie użyć.</summary>
        public bool Ready => _initScript is not null;

        /// <summary>Trwa pętla reconnectu (po zamknięciu socketu albo odświeżeniu); ustawiana przed jej startem.</summary>
        public volatile bool Reconnecting;

        public void MarkReady(string initScript) => _initScript = initScript;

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

        public volatile IBrowserProcess? Process;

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
        /// ends the window in which a reconnect checks the origin (<see cref="ForeignManifest"/>).
        /// </summary>
        public void NoteHello(CdpSession cdp)
        {
            lock (_gate)
            {
                if (ReferenceEquals(_cdp, cdp) && _scriptInstalled)
                {
                    _scriptDocumentSeen = true;
                    _foreignManifest = null;
                }
            }
        }

        /// <summary>The adoption found a document outside the app: until the first accepted <c>hello</c> a reconnect checks the origin.</summary>
        public void MarkForeign(DriverManifest manifest)
        {
            lock (_gate)
            {
                _foreignManifest = manifest;
            }
        }

        /// <summary>The manifest of <see cref="MarkForeign"/> while no <c>hello</c> has been accepted since; otherwise <c>null</c>.</summary>
        public DriverManifest? ForeignManifest
        {
            get
            {
                lock (_gate)
                {
                    return _foreignManifest;
                }
            }
        }

        /// <summary>
        /// Rozstrzyga <c>null</c> z pytania adopcji pod jednym <see cref="_gate"/>, więc nawigacja, <c>hello</c>, Stop ani
        /// Renew nie wejdą między sprawdzenia: inny kanał albo zamykana sesja to <see cref="AdoptionNullDecision.NotCurrent"/>,
        /// dokument ze skryptem od <see cref="MarkInstalled"/> (albo reload już był) to <see cref="AdoptionNullDecision.LateNull"/>,
        /// a w przeciwnym razie zajmuje jedyny reload adopcji (<see cref="AdoptionNullDecision.Reload"/>).
        /// </summary>
        public AdoptionNullDecision DecideAdoptionNull(CdpSession cdp)
        {
            lock (_gate)
            {
                if (_stopping || !ReferenceEquals(_cdp, cdp))
                {
                    return AdoptionNullDecision.NotCurrent;
                }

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
