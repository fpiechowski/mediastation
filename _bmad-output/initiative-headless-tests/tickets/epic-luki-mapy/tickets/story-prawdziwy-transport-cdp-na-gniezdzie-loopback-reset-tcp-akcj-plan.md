---
title: 'Prawdziwy transport CDP na gnieździe loopback: reset TCP, akcja evaluate, port bez celu'
type: feature
ticket: '1'
created: '2026-12-12'
status: built
baseline_revision: '1fd894e07ce6fff4533a58ff02a00b6450831c69'
route: full
route_source: pinned
risk: medium
review: thorough
review_source: pinned
lenses_ran: [blind-hunter, edge-case-hunter, verification-gap, intent-alignment]
review_loop_iteration: 0
followup_review_recommended: false
context: []
warnings: []
deferred: []
---

<intent-contract>

## Intent

**Problem:** Trzy pozycje mapy pokrycia mają status `gap`: `check-browserhost-cdp-reset#4` (reset TCP daje `cdpClosed`, potem `cdpReconnected {trigger: cdpClosed}`), `check-browserhost-action#2` (akcja dociera do strony przez `Runtime.evaluate` i wraca `handled`) i `check-browserhost-reconnect#4` (port słucha, celu nie ma: `cdpLost`, brak `cdpReconnected`). Testy `BrowserHostTests` sprawdzają te ścieżki tylko na `FakeTransport` w pamięci; prawdziwy `WebSocketCdpTransport` i prawdziwy `CdpConnector` nie biegną w żadnym teście hosta.

**Approach:** Nowy pomocnik testów `LoopbackCdpServer` (`TcpListener` na `127.0.0.1:0`, ręczny handshake RFC 6455, `GET /json/list`, odpowiedź inna niż 101 bez celu, reset przez `LingerState(true, 0)`) przekazuje każdą wiadomość WebSocket do `ICdpTransport` testu (`FakeTransport`) i odsyła jego odpowiedzi. Trzy nowe testy `BrowserHostTests` uruchamiają prawdziwy `BrowserHost` z prawdziwym `CdpConnector.ConnectAsync`/`ReconnectAsync` (jak `CompositionRoot.cs:661-663`) na tym serwerze. Trzy pozycje mapy dostają `covered` z nazwami tych testów i `reason` o części żywej. Kod produktu bez zmian.

## Boundaries & Constraints

**Always:**
- Tylko pliki testów w `tests/MediaStation.Core.Tests/` i `tools/coverage-map.json` (plus ten plan i, przy odroczeniu `medium`/`high`, `deferred-work.md`).
- Testy bez pulpitu, bez Edge, bez okna, bez podniesienia uprawnień; bez cechy `Desktop`. Gniazdo tylko na `IPAddress.Loopback`, port 0.
- Host w testach dostaje te same funkcje łączenia co w `CompositionRoot.cs:661-663`: `CdpConnector.ConnectAsync` i `(endpoint, token) => CdpConnector.ReconnectAsync(endpoint, endpoint.Port, token)`, oraz aplikację `Netflix with { CdpPort = server.Port }` (host porównuje port adresu celu z `app.CdpPort`, `BrowserHost.Cdp.cs:39`).
- Czekanie: `Eventually`, `h.WaitLog`, `h.WaitPosted`, `StepToAttempt` (wszystkie na `TestWait`, strażnik 30 s); czas hosta tylko przez `h.Time` (sztuczny zegar). Żadnych nowych limitów zegara ściany poniżej `TestWait.HangGuard`.
- Każdy serwer i każde połączenie zamknięte w `finally`/`Dispose` (listener `Stop`, połączenia `Abort`, pompy zakończone).
- Pliki nowe: UTF-8 bez BOM, CRLF (jak sąsiednie pliki testów). Mapa: ASCII bez BOM, CRLF, wcięcie 2 spacje, kolejność pól `id`, `status`, `tests`, `reason`; pozycja `covered` bez `owner` i `run` (schemat: `tools/coverage-map.schema.md:26-31`).

**Never:**
- Nie zmieniać `src/`, checków `tools/check-*.ps1`, `tools/run-gates.ps1`, `tools/test-coverage-map.ps1`, architektury ani niczego dla DW-410.
- Nie zmieniać nazw istniejących testów ani istniejących pomocników `BrowserHostTests` (`Harness`, `FakeTransport`, `Drop`, `StepToAttempt`, `ServeOneWebSocketEchoAsync`); nowe pomocniki mają nowe nazwy.
- Nie uruchamiać żywych checków, aplikacji, Edge (także headless: ten ticket go nie potrzebuje) ani testów `Category=Desktop`.

## I/O & Edge-Case Matrix

| Scenario | Input / State | Expected Output / Behavior | Error Handling |
|----------|--------------|---------------------------|----------------|
| (a) reset TCP | sesja gotowa przez prawdziwe gniazdo; serwer resetuje połączenie WebSocket (`LingerState(true, 0)`, `Close`); cel zostaje | `cdpClosed` (info, `timeoutSeconds` 30); w tabeli TCP nie ma wiersza pary (port serwera, port klienta) w żadnym stanie; po kroku 250 ms jedna prawdziwa próba na ścieżkę `/devtools/page/<id>` daje `cdpReconnected` z `trigger: cdpClosed`, `attempts` 1; nowy kanał dostaje `ReconnectSetup`; brak `CdpLost` | komunikat asercji z wpisami logu |
| (a') grzeczne zamknięcie (przypadek ujemny pomocnika) | to samo połączenie zamknięte bez resetu | wiersz pary zostaje w tabeli TCP (`TimeWait` po stronie serwera) | test pomocnika dowodzi, że świadek rozróżnia reset |
| (b) akcja | sesja gotowa przez prawdziwe gniazdo; `SendAction` dla `up`, `down`, `left`, `right`, `ok`, potem `right` z `Repeat: true` | serwer odbiera 6 ramek tekstowych `Runtime.evaluate` w kolejności komend, każda z wyrażeniem `BrowserHost.DeliverExpression(...)` i parametrami `expression`, `returnByValue`, `silent`; 6 wpisów `pageActionDelivered` (host loguje je tylko po odpowiedzi `handled`, `BrowserHost.Transport.cs:218-220`); żadnej ramki `Runtime.enable` | brak `pageActionDropped` |
| (c) port bez celu | sesja gotowa; serwer usuwa cel i zamyka połączenie ramką zamknięcia WebSocket; port dalej słucha | `cdpClosed`; 17 prób w chwilach `NeverBackScheduleMs`, każda to prawdziwe żądanie upgrade na tę samą ścieżkę z odpowiedzią inną niż 101; `CdpLost` dokładnie po 30 s, wpis `cdpLost` (warn, `attempts` 17, `trigger: cdpClosed`); brak `cdpReconnected`; `KillCalls` 0 | `ReconnectAsync` zwraca `null` (wyjątek `WebSocketException`, sonda planu) |

</intent-contract>

## Code Map

Maszyna inwentarza: ALDER (`B760 Pro RS/D4`), baza `1fd894e07ce6fff4533a58ff02a00b6450831c69`.

- `src/MediaStation.App/Hosts/Browser/CdpSession.cs` -- tylko do odczytu. `WebSocketCdpTransport` (`:238-313`): `ConnectAsync` bez proxy i deflate, `ReceiveAsync` zwraca `null` dla ramki zamknięcia (`:284-287`) i dla `WebSocketException` (`:296-299`; reset TCP idzie tą gałęzią, grzeczne zamknięcie ramką tamtą). `CdpConnector.ConnectAsync` (`:326-356`): `GET http://127.0.0.1:<port>/json/list` co 250 ms, `HttpClient` bez proxy, limit żądania 2 s. `CdpConnector.ReconnectAsync` (`:364-381`): jedna próba na ten sam adres, `WebSocketException` → `null`.
- `src/MediaStation.App/Hosts/Browser/CdpTargets.cs` -- tylko do odczytu. Pierwszy cel `type: page` bez `devtools://`; `webSocketDebuggerUrl` musi być `ws://127.0.0.1:<port>/...` tego samego portu.
- `src/MediaStation.App/Hosts/Browser/BrowserHost.Reconnect.cs` -- tylko do odczytu. `OnCdpClosed` (`:77-107`, wpis `cdpClosed`), `ReconnectAsync` (`:124-240`, backoff 250/500/1000/2000 ms, `cdpReconnected` z `attempts`, `elapsedMs`, `trigger`; `cdpLost` + `CdpLost` po terminie).
- `src/MediaStation.App/Hosts/Browser/BrowserHost.Cdp.cs:25`, `:39` -- `_connect(app.CdpPort)` i `session.Endpoint = CdpTargets.LoopbackWebSocket(transport.Endpoint, app.CdpPort)`: dlatego `CdpPort` aplikacji testu = port serwera.
- `src/MediaStation.App/CompositionRoot.cs:661-663` -- wzór okablowania łączenia (tylko do odczytu).
- `src/MediaStation.App/Hosts/Browser/BrowserHost.Transport.cs:211-220` -- `DeliverActionAsync`: `pageActionDelivered` tylko dla wyniku `handled`.
- `tests/MediaStation.Core.Tests/BrowserHostTests.Support.cs` -- `Harness(connect:, reconnect:, app:)` (`:50-125`; reconnect liczy próbę przed wywołaniem funkcji, `:88-93`), `TimerRecordingTime.HasTimerDueAt`, `FakeTransport` (`:516-678`, `private` w częściowej klasie `BrowserHostTests`: używać tylko z plików `BrowserHostTests.*.cs`; `ICdpTransport`, sam odpowiada na żądania, `Push`, `PushBinding`, `Close`, `Methods()`).
- `tests/MediaStation.Core.Tests/BrowserHostTests.cs` -- `Netflix` (`:31`, `WebApp` z `CdpPort` 9222), `Wait` = `TestWait.HangGuard`, `NeverBackScheduleMs` (`:58`), `Drop` (`:64`, tylko dla `FakeTransport`), `StepToAttempt` (`:77-87`), `ReconnectSetup` (`:117`), `StartSetup` (`:45`), `Eventually` (`:165`).
- `tests/MediaStation.Core.Tests/BrowserHostTests.Transport.cs` -- wzory: `Started` (`:22`), `Evaluates`, `EnvelopeOf`, `KeyOf` (`:28-43`), `Healthy_session_sends_one_evaluate_with_exact_params_and_logs_delivered` (`:93-125`).
- `tests/MediaStation.Core.Tests/BrowserHostTests.Reconnect.cs` -- wzory: `Drop_with_quick_recovery_reinstalls_on_the_same_target_without_navigate` (`:30`), `Drop_without_recovery_posts_cdp_lost_exactly_at_the_reconnect_timeout` (`:70-106`), `ServeOneWebSocketEchoAsync` (`:578-609`, handshake RFC 6455: wzór dla pomocnika, nie zmieniać).
- `tests/MediaStation.Core.Tests/TestWait.cs` -- `HangGuard` 30 s, `UntilAsync`.
- `tests/MediaStation.Core.Tests/MediaStation.Core.Tests.csproj` -- `CdpSession.cs`, `CdpTargets.cs` i pliki `BrowserHost*.cs` już linkowane (`:79-93`); nowe pliki testów wchodzą same (bez zmiany `.csproj`).
- `tools/coverage-map.json` -- pozycje `check-browserhost-cdp-reset#4` (`:118-123`), `check-browserhost-reconnect#4` (`:155-160`), `check-browserhost-action#2` (`:261-266`): `gap`, `owner: epic-luki-mapy`, `run`. Dziś `MAP covered=24 live-only=252 gap=9`; po zmianie `covered=27 live-only=252 gap=6`.
- `tools/test-coverage-map.ps1` -- `-MapPath`, `-InventoryDir`; przypadek ujemny na kopii mapy.
- `tools/run-gates.ps1` -- bramka; inwentarz `<LogDir>\inventory\dotnet.jsonl` z rekordami `{"runner":"dotnet","test":"MediaStation.Core.Tests.BrowserHostTests.<Metoda>","result":"PASS",...}`.
- `tools/check-browserhost-cdp-reset.ps1:9-20`, `tools/check-browserhost-action.ps1:18-37`, `tools/check-browserhost-reconnect.ps1:9-25` -- treść kroków (tylko do odczytu), źródło `reason`.

## Tasks & Acceptance

**Execution:**
- [x] `tests/MediaStation.Core.Tests/LoopbackCdpServer.cs` (nowy) -- `internal sealed class LoopbackCdpServer : IAsyncDisposable` (forma w Design Notes): listener `127.0.0.1:0`, `Port`, `TargetId`, `PageEndpoint`, przełącznik celu (`RemoveTarget()`), pętla akceptacji; dla `GET /json/list` lista z jednym celem `page` (albo `[]` bez celu) i `Connection: close`; dla upgrade na ścieżkę celu handshake 101 i `LoopbackCdpConnection`; dla upgrade bez celu odpowiedź `HTTP/1.1 500` z treścią `No such target id: <id>`; licznik i ścieżki odrzuconych upgrade. `LoopbackCdpConnection`: `ClientPort`, `ServerPort`, lista odebranych ramek tekstowych, przekaźnik do `ICdpTransport` z fabryki serwera, `Reset()`, `CloseWithFrameAsync()`, `CloseGracefully()` (FIN bez ramki, dla testu pomocnika). Statyczny świadek `TcpTableHasConnection(int serverPort, int clientPort)` (`IPGlobalProperties.GetActiveTcpConnections()`, oba kierunki, każdy stan) -- pomocnik, który ticket 3 może użyć.
- [x] `tests/MediaStation.Core.Tests/LoopbackCdpServerTests.cs` (nowy) -- dwa testy świadka na surowym `ClientWebSocket` i serwerze: `A_reset_of_a_loopback_connection_leaves_no_row_of_it_in_the_tcp_table` i `A_graceful_close_of_a_loopback_connection_leaves_a_row_of_it_in_the_tcp_table` -- przypadek ujemny z wymagania (2): świadek z testu (a) rozróżnia reset od grzecznego zamknięcia.
- [x] `tests/MediaStation.Core.Tests/BrowserHostTests.LoopbackTransport.cs` (nowy, `public partial class BrowserHostTests`) -- trzy testy z macierzy I/O: (a) `A_tcp_reset_of_the_real_cdp_socket_is_reported_as_cdp_closed_and_the_host_reconnects_to_the_same_target`, (b) `An_action_evaluate_goes_over_the_real_websocket_to_the_loopback_server_and_its_handled_reply_comes_back`, (c) `A_port_that_listens_without_the_target_gives_cdp_lost_and_no_cdp_reconnected`; prywatny pomocnik startu na serwerze (Harness z prawdziwym łączeniem, `Started`, czekanie na połączenie serwera) i pomocnik czekania na `cdpClosed` bez `FakeTransport.Close` -- zamyka trzy luki.
- [x] `tools/coverage-map.json` -- trzy pozycje: `status` `covered`, `tests` z jedną nazwą `dotnet:MediaStation.Core.Tests.BrowserHostTests.<metoda>` (a, b, c), nowy `reason` (Design Notes), bez `owner` i `run`.
- [x] Przypadek ujemny na starej logice (wymaganie (2)): w kopii roboczej zamień w `LoopbackCdpConnection.Reset()` reset na grzeczne zamknięcie (`Close()` bez `LingerState`), uruchom test (a): czerwony na asercji tabeli TCP; przywróć, test zielony. Wynik (komenda, kod, komunikat asercji) w `## Verification`; zmiana nie trafia do commitu (`git diff --stat` pusty dla pomocnika po przywróceniu).
- [x] `## Verification` tego planu -- zapis każdej komendy: komenda, kod wyjścia, commit, ścieżka logu, nazwy czerwonych testów.

**Acceptance Criteria:**
- Given gałąź z nowymi testami, when biegnie `dotnet test --project tests/MediaStation.Core.Tests --filter "(FullyQualifiedName~BrowserHostTests.A_tcp_reset_of_the_real_cdp_socket|FullyQualifiedName~BrowserHostTests.An_action_evaluate_goes_over_the_real_websocket|FullyQualifiedName~BrowserHostTests.A_port_that_listens_without_the_target|FullyQualifiedName~LoopbackCdpServerTests)&Category!=Desktop"`, then kod 0, 5 passed, 0 skipped.
- Given test (a) z resetem zamienionym na grzeczne zamknięcie (kopia robocza), when biegnie ten sam filtr dla (a), then test jest czerwony z komunikatem o wierszu pary w tabeli TCP.
- Given gałąź, when `pwsh -NoProfile -File tools/run-gates.ps1 -Ref 5.1` biegnie w tle (limit ≥ 45 min), then `GATE PASS`, kod 0, krok `coverage-map` ma `MAP covered=27 live-only=252 gap=6` i `MAPTEST PASS`, a `dotnet.jsonl` ma rekord `PASS` dla każdej z trzech nowych nazw `BrowserHostTests` i dwóch nazw `LoopbackCdpServerTests`.
- Given kopia mapy w `%TEMP%`, w której nazwa testu (a) jest zmieniona na `dotnet:MediaStation.Core.Tests.BrowserHostTests.No_such_test`, when `tools/test-coverage-map.ps1 -MapPath <kopia> -InventoryDir <LogDir bramki>\inventory`, then kod 1 i linia `FAIL check-browserhost-cdp-reset#4: ... is not in the inventory`.
- Given gałąź, when `git diff --stat 1fd894e07ce6fff4533a58ff02a00b6450831c69 -- src tools/check-*.ps1 tools/run-gates.ps1 tools/test-coverage-map.ps1`, then wynik pusty.

## Implementation Notes

Maszyna: ALDER (`B760 Pro RS/D4`). Dev 2026-12-12, baza `1fd894e07ce6fff4533a58ff02a00b6450831c69`.

- `LoopbackCdpServer.cs` (nowy): serwer na `127.0.0.1:0`, ręczny handshake RFC 6455, `WebSocket.CreateFromStream(isServer: true)` zamiast ręcznych ramek (jak `ServeOneWebSocketEchoAsync`). Fabryka `peers` jest opcjonalna: bez niej serwer tylko zapisuje ramki (testy świadka). `LoopbackCdpConnection`: `Reset()` (`LingerState(true, 0)` + `Close`), `CloseGracefully()`, `CloseWithFrameAsync()`, `Abort()`.
- Powierzchnia: pomocnik jest `internal`, bo `ICdpTransport` jest `internal` (plik linkowany z `src/`).
- Odkrycie: samo `Socket.Close()` bez `LingerState`, gdy po stronie serwera czeka odbiór, daje w praktyce reset (brak wiersza w tabeli TCP). Przypadek ujemny z planu w brzmieniu "`Close()` bez `LingerState`" jest więc zielony (log `5.1-dev-test-3-negative-plain-close.log`). Dlatego `CloseGracefully()` robi `Shutdown(Both)` przed `Close()`: wtedy wiersz zostaje (`TimeWait`) i test (a) jest czerwony. Przypadek ujemny wykonano z tym wariantem (zob. Verification).
- Test (a) czeka na zniknięcie wiersza przez `TestWait.UntilAsync` z własnym komunikatem (bez niego `Eventually` daje ogólny komunikat).
- `tools/coverage-map.json`: trzy pozycje `covered`, pola `id`, `status`, `tests`, `reason`, bez `owner` i `run`; teksty `reason` z Design Notes bez zmian.
- Nie zmieniono: `src/`, checków, `run-gates.ps1`, `test-coverage-map.ps1`, architektury. Brak wpisów DW.

## Plan Change Log

## Review Triage Log

### 2026-12-12 — Review pass
- verdicts: 20 findings — high 0, medium 0, low 14, false 6, maybe-false 0
- findings:
  - `[false]` `[reject]` (blind) Plan nie ma wyników biegów, przypadku ujemnego i bramki — wyniki trafiają do planu w Finalize, po przeglądzie; poprawka to edycja planu.
  - `[false]` `[reject]` (blind) `ticket: '1'` w planie i ucięta nazwa pliku — `ticket` ma być `id` wpisu (1), nie `ref` (krok 1, Ticket resolution); nazwę pliku nadaje `tickets.py`.
  - `[low]` `[reject]` (blind) `CloseWithFrameAsync` zamyka gniazdo zaraz po ramce, więc RST mógłby ją zgubić — RST wymaga nieodczytanych danych po stronie serwera, a klient po handshake nic nie wysyła; obie gałęzie `ReceiveAsync` dają ten sam `cdpClosed` i ten sam dalszy przebieg testu (c); poprawka dodaje kod bez wykazanego skutku.
  - `[low]` `[reject]` (blind) Żadna gałąź prawdziwego transportu nie jest obserwowana wprost — plan (Design Notes) ustala, że host widzi obie tak samo; świadek tabeli TCP rozróżnia reset od grzecznego zamknięcia.
  - `[low]` `[patch]` (blind) `DisposeAsync`: połączenie po pętli `Abort()` nie jest zamykane i czeka 30 s — grupa z dwoma następnymi wierszami; łatka: token połączenia jest powiązany z tokenem serwera, a po dodaniu do listy połączenie jest zamykane, gdy serwer już stoi (`LoopbackCdpServer.cs`). Test 5/5 po łatce.
  - `[low]` `[reject]` (blind) `Task.Delay(100)` i liczba 17 w teście (c) — ten sam wzór ma `Drop_without_recovery_posts_cdp_lost_exactly_at_the_reconnect_timeout`; 17 to wartość z planu i z tamtego testu.
  - `[low]` `[reject]` (blind) Brak testów treści 500, `[]` po `RemoveTarget`, 404 i złego żądania — tylko pomocnik testów; plan żąda dwóch testów świadka, a żaden test hosta nie wysyła takich żądań.
  - `[low]` `[reject]` (blind) Test (b) tylko `handled` i kruche parsowanie — zakres planu to droga `handled` (macierz (b)); ramki serwera to zawsze żądania CDP z `method`.
  - `[false]` `[reject]` (blind) Mapa przecenia `covered` — decyzja Sofii z 2026-12-06 i schemat (`reason` nazywa część żywą) dopuszczają `covered` z `reason`.
  - `[low]` `[reject]` (blind) `TcpTableHasConnection` kruchy (IPv6, koszt, `TimeWait`) — sprawdza oba adresy loopback i parę portów; koszt jest pomijalny; `TimeWait` wiersza testu grzecznego zamknięcia jest krótkotrwały.
  - `[low]` `[reject]` (blind) Połykanie wyjątków w pomocniku — wąskie listy typów z komentarzem; błąd serwera widać jako timeout z komunikatem testu.
  - `[low]` `[reject]` (blind) Styl: nazwa `WaitCdpClosed` i kolejność dwóch asercji — jak `Drop` i `StepToAttempt`; różnica nieistotna.
  - `[low]` `[patch]` (edge) `DisposeAsync` z późnym połączeniem — ta sama przyczyna co wiersz wyżej; ta sama łatka.
  - `[low]` `[reject]` (edge) Wyjątek poza filtrem `HandleAsync` (zły wiersz żądania, fabryka `peers`) — tylko złe żądanie klienta; klienci testów (`HttpClient`, `ClientWebSocket`) wysyłają poprawne.
  - `[low]` `[reject]` (edge) `CloseWithFrameAsync` bez gwarancji ramki — jak wiersz 3.
  - `[low]` `[reject]` (edge) `Reset()` po końcu połączenia daje `ObjectDisposedException` — połączenie kończy się tylko po zamknięciu przez host, a testy wołają `Reset()` zaraz po `Started`.
  - `[low]` `[patch]` (verification-gap, Other findings) `DisposeAsync` z późnym połączeniem — ta sama przyczyna; ta sama łatka.
  - `[false]` `[reject]` (intent-alignment) Test (c) sprawdza czas `cdpLost`, choć ticket mówi, że to robią inne testy — wiersz (c) macierzy planu żąda tych asercji; intencja ich nie wyklucza, a koszt jest zerowy.
  - `[false]` `[reject]` (intent-alignment) Asercja czerwona przy grzecznym zamknięciu leży w pomocniku, nie w produkcie — wymaganie (2) pozwala na przypadek ujemny w teście; host widzi reset i zamknięcie tak samo.
  - `[false]` `[reject]` (intent-alignment) Plan nie ma wyników biegów — jak wiersz 1.
## Design Notes

Decyzja (2026-12-12 (auto), plan 5.1): testy biegną na poziomie hosta (log i fakty `BrowserHost`), nie tylko transportu, bo kroki checków mówią o `cdpClosed`/`cdpReconnected`, `pageActionDelivered` i `cdpLost`. Odpowiedzi CDP daje `FakeTransport` przez przekaźnik serwera: ten sam skrypt odpowiedzi co w innych testach `BrowserHostTests`, a bajty idą przez prawdziwe gniazdo.

Decyzja (2026-12-12 (auto), plan 5.1): świadkiem resetu jest tabela TCP, jak w kroku 3 checku (`the old connection must disappear from the TCP table`). Host widzi reset i grzeczne zamknięcie tak samo (`cdpClosed`), więc tylko świadek daje czerwień testu (a), gdy serwer zamyka grzecznie. Sonda planu (niżej) pokazała: reset → brak wiersza pary; grzeczne zamknięcie → wiersz `TimeWait` po stronie serwera.

Decyzja (2026-12-12 (auto), plan 5.1): w (c) połączenie zamyka ramka zamknięcia WebSocket (druga gałąź `ReceiveAsync`, `:284-287`), w (a) reset (gałąź wyjątku). Upgrade bez celu dostaje 500 z `No such target id: <id>`; test sprawdza tylko, że odpowiedź nie jest 101 i że host nie łączy się ponownie.

Forma pomocnika (szkic, nazwy do wyboru Deva poza nazwami testów):

```csharp
internal sealed class LoopbackCdpServer(Func<ICdpTransport> peers, string targetId = "5F1C0A") : IAsyncDisposable
{
    public int Port { get; }                       // z TcpListener(IPAddress.Loopback, 0)
    public Uri PageEndpoint => new($"ws://127.0.0.1:{Port}/devtools/page/{targetId}");
    public IReadOnlyList<LoopbackCdpConnection> Connections { get; }
    public IReadOnlyList<string> RejectedUpgradePaths { get; }
    public void RemoveTarget();                    // /json/list => [], upgrade => 500
    public static bool TcpTableHasConnection(int serverPort, int clientPort);
}
// Połączenie: pętla odbioru (ramka tekstowa -> Received + peer.SendAsync), pompa (peer.ReceiveAsync -> SendAsync pod SemaphoreSlim),
// Reset(): Socket.LingerState = new LingerOption(true, 0); Socket.Close(); CloseWithFrameAsync(): CloseOutputAsync(NormalClosure), potem Close().
```

Wiersz `/json/list` (jeden cel): `[{"id":"<id>","type":"page","url":"https://www.netflix.com/browse","webSocketDebuggerUrl":"ws://127.0.0.1:<port>/devtools/page/<id>"}]`, nagłówki `Content-Type: application/json`, `Content-Length`, `Connection: close`. Każde połączenie HTTP po odpowiedzi zamyka serwer (wiersz `TimeWait` tego połączenia ma inny port klienta niż połączenie WebSocket, więc świadek go nie liczy).

Nowe `reason` w mapie (angielski, ASCII; prefiks nazw `dotnet:MediaStation.Core.Tests.BrowserHostTests.`):
- `check-browserhost-cdp-reset#4`, test (a): `the test resets the real CDP WebSocket of the host on a loopback socket (linger 0, no row of the connection left in the TCP table) and sees cdpClosed, then cdpReconnected with trigger cdpClosed on the same target; the elevated SetTcpEntry reset of the connection of a live Edge stays in the live check (AD-18)`.
- `check-browserhost-action#2`, test (b): `the test sends the actions up, down, left, right, ok and a repeat over the real CDP WebSocket to a loopback server, which gets each Runtime.evaluate and answers handled (pageActionDelivered); keys through the real hook and the page entries of a real Edge stay in the live check (native input, AD-18)`.
- `check-browserhost-reconnect#4`, test (c): `the test closes the CDP WebSocket of the host on a loopback port that still listens but has no target (each reconnect gets status 500) and sees cdpLost at cdpReconnectTimeout and no cdpReconnected; Home to the shell, the live Edge root and the close of a real target stay in the live check (AD-18)`.

Kolejność kroków testu (c): start na serwerze → `RemoveTarget()` → `CloseWithFrameAsync()` → czekaj na `cdpClosed` i weź `closedAt = h.Time.GetUtcNow()` → 17 × `StepToAttempt(h, closedAt, NeverBackScheduleMs[i], i + 1)` i po każdym `Eventually(() => server.RejectedUpgradePaths.Count == i + 1)` → przesuń do `closedAt + 30 s` → `CdpLost`. Wzór asercji: `Drop_without_recovery_posts_cdp_lost_exactly_at_the_reconnect_timeout`.

## Verification

Maszyna: ALDER (host `ALDER`, płyta `B760 Pro RS/D4`, model `B760 Pro RS/D4`), sprawdzona 2026-12-12 w sesji planu. Każdy pełny bieg testów: całe wyjście do `C:\Users\fpiec\AppData\Local\Temp\mediastation-briefs\5.1-dev-test-<k>.log` (albo ścieżki z briefu Deva); w planie ścieżka, kod wyjścia, commit i nazwa każdego czerwonego testu.

**Commands:**
- `dotnet build MediaStation.slnx` -- expected: kod 0, bez nowych ostrzeżeń w nowych plikach.
- `dotnet test --project tests/MediaStation.Core.Tests --filter "(FullyQualifiedName~BrowserHostTests.A_tcp_reset_of_the_real_cdp_socket|FullyQualifiedName~BrowserHostTests.An_action_evaluate_goes_over_the_real_websocket|FullyQualifiedName~BrowserHostTests.A_port_that_listens_without_the_target|FullyQualifiedName~LoopbackCdpServerTests)&Category!=Desktop"` -- expected: kod 0, 5 passed, 0 skipped; zapisać czas.
- Przypadek ujemny resetu (Tasks, piąty punkt): ten sam filtr tylko dla (a) na kopii roboczej z grzecznym zamknięciem -- expected: kod różny od 0, czerwony test (a) z komunikatem o wierszu w tabeli TCP; po przywróceniu kod 0.
- `dotnet test --project tests/MediaStation.Core.Tests --filter "FullyQualifiedName~BrowserHostTests&Category!=Desktop"` -- expected: kod 0 (cała rodzina, nowe testy nie psują starych).
- `pwsh -NoProfile -File tools/run-gates.ps1 -Ref 5.1` w tle, limit ≥ 45 min (około 20-27 min) -- expected: `GATE PASS`, kod 0; `MAP covered=27 live-only=252 gap=6`, `MAPTEST PASS`. `dotnet test --filter "Category!=Desktop"` biegnie w kroku `dotnet-test` bramki, więc osobny pełny bieg nie jest potrzebny. `FAIL gate-mutex` = could-not-run, nie czerwień.
- `Select-String` na `<LogDir>\inventory\dotnet.jsonl` dla pięciu nowych nazw -- expected: 5 rekordów `PASS`.
- Przypadek ujemny mapy (AC 4) na inwentarzu tej bramki -- expected: kod 1, `FAIL check-browserhost-cdp-reset#4: ... is not in the inventory`.
- `git diff --stat 1fd894e07ce6fff4533a58ff02a00b6450831c69 -- src tools/check-*.ps1 tools/run-gates.ps1 tools/test-coverage-map.ps1` -- expected: pusto.

**Live (not-applicable: live checks off):**
- `tools/check-browserhost-cdp-reset.ps1` krok 4 (reset `SetTcpEntry` z UAC na żywym Edge), `tools/check-browserhost-action.ps1` krok 2 (klawisze przez `keybd_event` do żywego Edge), `tools/check-browserhost-reconnect.ps1` krok 4 (zamknięcie żywego celu, Home do shella): `not-applicable`, powód `live checks off`.

**Record (plan, ALDER B760 Pro RS/D4, 2026-12-12, baza `1fd894e07ce6fff4533a58ff02a00b6450831c69`):**
- `git merge-base --is-ancestor 1fd894e07ce6fff4533a58ff02a00b6450831c69 HEAD`: kod 0.
- Sonda wykonalności (nie test, poza repo): `pwsh -NoProfile -ExecutionPolicy Bypass -File %TEMP%\mediastation-briefs\5.1-plan-probe\probe.ps1 -Runs 3`, kod 0, log `C:\Users\fpiec\AppData\Local\Temp\mediastation-briefs\5.1-plan-probe\probe-1.log`. `ClientWebSocket` na `TcpListener` loopback z ręcznym handshake: reset (`LingerState(true, 0)`, `Close`) 3/3 → odbiór klienta kończy się `WebSocketException`, po 200 ms brak wiersza pary w `GetActiveTcpConnections()`; grzeczne `Close` 3/3 → ten sam wyjątek odbioru, wiersz `<serwer>-><klient>:TimeWait` zostaje. Upgrade z odpowiedzią `HTTP/1.1 500` → `ConnectAsync` rzuca `WebSocketException` („status code '500' when status code '101' was expected”), który `CdpConnector.ReconnectAsync` zamienia na `null`.
- `tools/coverage-map.json` na bazie: `covered=24 gap=9 live-only=252`; dziewięć luk: `check-browserhost-cdp-reset#4`, `-reconnect#4`, `-restart#P3`, `-restart#P7`, `-errors#A`, `-action#2`, `-reload#3`, `check-install#6`, `check-moonlight-host#M3`.
- Pełnych biegów testów w planie nie było.

**Record (dev, ALDER B760 Pro RS/D4, 2026-12-12, baza `1fd894e07ce6fff4533a58ff02a00b6450831c69`; logi w `C:\Users\fpiec\AppData\Local\Temp\mediastation-briefs\`):**
- `git merge-base --is-ancestor 1fd894e0… HEAD`: kod 0.
- `dotnet build MediaStation.slnx` (na `a1531e32`): kod 0, 0 błędów; 16 ostrzeżeń, żadne w nowych plikach.
- Pięć nowych testów, filtr z AC 1: `5.1-dev-test-1.log`, kod 2, czerwony `LoopbackCdpServerTests.A_graceful_close_of_a_loopback_connection_leaves_a_row_of_it_in_the_tcp_table` (zwykłe `Close()` z odbiorem w toku dało reset, brak wiersza); poprawka `Shutdown(Both)` przed `Close()` w `CloseGracefully()`. `5.1-dev-test-2.log`: kod 0, 5 passed, 0 skipped, 2,4 s. Powtórzone 5 razy (`--no-build`): 5 × kod 0. `5.1-dev-test-6.log` (po przywróceniu `Reset()`): kod 0, 5 passed. `5.1-dev-test-8.log` (na `46f0765a`, po łatce przeglądu): kod 0, 5 passed.
- Przypadek ujemny resetu (test (a), ten sam filtr tylko dla (a)): `Reset()` zamienione na samo `Close()` bez `LingerState` (brzmienie z Tasks): `5.1-dev-test-3-negative-plain-close.log`, kod 0, zielony (gniazdo z odbiorem w toku kończy się resetem). `Reset()` zamienione na `Shutdown(Both)` + `Close()`: `5.1-dev-test-4-negative-shutdown-close.log` i `5.1-dev-test-5-negative-shutdown-close.log`, kod 2, test (a) czerwony po 30 s z komunikatem `A row of the CDP connection (server port 60383, client port 60385) is still in the TCP table: the server closed it, but did not reset it.`. Po przywróceniu: `5.1-dev-test-6.log`, kod 0. `Reset()` w drzewie jest z `LingerState(true, 0)`; `git diff --stat` pomocnika pusty względem commitu.
- `dotnet test --filter "FullyQualifiedName~BrowserHostTests&Category!=Desktop"` (na `a1531e32`): `5.1-dev-test-7.log`, kod 0, 986 passed, 0 failed, 0 skipped, 1 min 26 s.
- Bramka `pwsh -NoProfile -File tools/run-gates.ps1 -Ref 5.1`, w tle: (1) na `a1531e32`: `5.1-dev-gate-1.log`, kod 0, `GATE PASS`, `DOTNET passed=6400 failed=0`, `MAP covered=27 live-only=252 gap=6`; (2) na `46f0765a` (po łatce przeglądu, ostateczny kod): `5.1-dev-gate-2.log`, kod 0, `GATE PASS`, te same liczby. Katalog bramki: `5.1-gate\` (inwentarz `5.1-gate\inventory\dotnet.jsonl`).
- Inwentarz: pięć rekordów `PASS` (trzy `BrowserHostTests`, dwa `LoopbackCdpServerTests`). `tools/test-coverage-map.ps1 -InventoryDir <inwentarz>`: `MAP covered=27 live-only=252 gap=6`, `MAPTEST PASS`, kod 0.
- Przypadek ujemny mapy (AC 4): kopia mapy z nazwą testu (a) `BrowserHostTests.No_such_test`: kod 1, `FAIL check-browserhost-cdp-reset#4: the test "dotnet:MediaStation.Core.Tests.BrowserHostTests.No_such_test" is not in the inventory`, `MAPTEST FAIL: 1 problems`.
- `git diff --stat 1fd894e0… -- src tools/check-*.ps1 tools/run-gates.ps1 tools/test-coverage-map.ps1`: pusto.
- Czerwone testy w pełnych biegach: żaden (czerwony był tylko `A_graceful_close…` w biegu 1 i przypadki ujemne wyżej).
- Pozycje żywe: `not-applicable`, powód `live checks off`.
## Auto Run Result

Status: built. Maszyna: ALDER (`B760 Pro RS/D4`). Dev 2026-12-12. Route `full`, review `thorough` (4 lenses). Commity: `a1531e32` (testy i mapa), `46f0765a` (łatka przeglądu i plan).

**Zmiana.** Trzy luki mapy (`check-browserhost-cdp-reset#4`, `check-browserhost-action#2`, `check-browserhost-reconnect#4`) zamknięte testami na prawdziwym `WebSocketCdpTransport` i `CdpConnector` pod prawdziwym `BrowserHost`, na gnieździe loopback. Kod produktu bez zmian.

**Pliki.**
- `tests/MediaStation.Core.Tests/LoopbackCdpServer.cs` (nowy): serwer CDP na `127.0.0.1:0` (`/json/list`, handshake RFC 6455, 500 bez celu, przekaźnik do `ICdpTransport`, `Reset`, `CloseGracefully`, `CloseWithFrameAsync`, świadek `TcpTableHasConnection`).
- `tests/MediaStation.Core.Tests/LoopbackCdpServerTests.cs` (nowy): dwa testy świadka (reset bez wiersza w tabeli TCP, grzeczne zamknięcie z wierszem).
- `tests/MediaStation.Core.Tests/BrowserHostTests.LoopbackTransport.cs` (nowy): testy (a) reset, (b) akcja evaluate, (c) port bez celu.
- `tools/coverage-map.json`: trzy pozycje `covered`; `MAP covered=27 live-only=252 gap=6`.
- Ten plan.

**Przegląd.** 20 zgłoszeń z czterech lup: high 0, medium 0, low 14, false 6, maybe-false 0. Łatki: 1 grupa (3 zgłoszenia, `low`): późne połączenie nie było zamykane przy `DisposeAsync` (możliwe 30 s oczekiwania); token połączenia powiązany z tokenem serwera, połączenie zamykane, gdy serwer już stoi. Odroczone: 0 (brak wpisów DW). Odrzucone z powodami: w `## Review Triage Log`.

**Zalecenie przeglądu dodatkowego.** `followup_review_recommended: false`: spatchowano tylko jeden wpis `low`; brak `high` i brak dwóch `medium`.

**Weryfikacja.** Rekord w `## Verification` (Record, dev): pięć testów 5/5 (także 5 powtórzeń), rodzina `BrowserHostTests` 986/986, dwie bramki `GATE PASS` (druga na ostatecznym kodzie), `MAPTEST PASS`, przypadek ujemny resetu czerwony, przypadek ujemny mapy kod 1, `git diff --stat` produktu pusty. Pozycje żywe: `not-applicable`, powód `live checks off`.

**Ryzyka i uwagi.**
- Zwykłe `Socket.Close()` bez `LingerState`, gdy odbiór jest w toku, daje w praktyce reset. Przypadek ujemny z planu w tym brzmieniu jest zielony; ujemny z `Shutdown(Both)` + `Close()` jest czerwony. Świadek (tabela TCP) działa na Windows i na gnieździe z odbiorem w toku; zmiana tych warunków wymaga ponownego sprawdzenia testu świadka.
- Test (a) przy zmutowanym serwerze czeka 30 s (`TestWait.HangGuard`) do czerwieni.
- Pomocnik jest `internal`, bo `ICdpTransport` jest `internal`; ticket 3 może go użyć w tym samym zespole testów.
- Treść AD dla Open: test z gniazdem loopback w `dotnet test` (poziom testu wg AD-18/AD-19): `covered` z `reason` o części żywej wystarcza (zob. handoff).