using System;
using System.Threading;
using MediaStation.Core.Contracts;

namespace MediaStation.App.Hosts.Browser;

internal sealed partial class BrowserHost
{
    private sealed class Session(string appId, bool adopted = false)
    {
        private readonly CancellationTokenSource _stop = new();
        private readonly object _gate = new();

        /// <summary>Bieżący kanał CDP; <c>null</c> przed połączeniem, w trakcie zerwania i po porażce setupu.</summary>
        private CdpSession? _cdp;
        private volatile bool _stopping;
        private volatile string? _initScript;

        /// <summary>Sesja wysłała już <see cref="PageVersionRejected"/>; pod <see cref="_gate"/>.</summary>
        private bool _versionRejected;

        /// <summary>Watcher zgłosił wyjście procesu sesji (<see cref="ProcessExited"/>); ustawiane pod <see cref="_gate"/>.</summary>
        private volatile bool _exitReported;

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
                return true;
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
