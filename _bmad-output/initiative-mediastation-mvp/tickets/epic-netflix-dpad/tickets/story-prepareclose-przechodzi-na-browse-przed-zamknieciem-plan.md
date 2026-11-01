---
title: '`prepareClose` przechodzi na `/browse` przed zamknięciem'
type: 'feature'
ticket: '19'
created: '2026-11-01'
status: done
baseline_revision: '76a9d189bbb03354f0c09b162cf7180fce94c501'
route: 'full'
route_source: 'auto'
risk: 'medium'
review: 'thorough'
review_source: 'pinned'
lenses_ran: ['blind-hunter','edge-case-hunter','verification-gap','intent-alignment']
review_loop_iteration: 0
followup_review_recommended: false
context: ['{project-root}/AGENTS.md']
warnings: ['oversized']
deferred:
  - summary: >-
      Odbiór epiki na UM760 ma sprawdzić, czy zamknięcie z `/watch` zwalnia slot planu od razu, bez kilkuminutowego trzymania ekranu.
    evidence: |-
      S2 i S4 to kilka obserwacji, a pomiar wymagałby trzeciego strumienia na prawdziwym koncie, czego plan zabrania.
      Żywa kontrola dowodzi kolejności i czasu po stronie MediaStation, a nie stanu slotu po stronie Netflixa.
    location: >-
      tools/check-netflix-pause.ps1; _bmad-output/initiative-mediastation-mvp/tickets/epic-netflix-dpad/epic-netflix-dpad.md
    severity: low
  - summary: >-
      Odbiór epiki na UM760 ma sprawdzić ze słuchu, czy podgląd `/browse` po `unmute` słychać w krótkiej chwili przed zamknięciem.
    evidence: |-
      `unmute` idzie przed `prepareClose` (AD-5), więc drzewo jest odciszone, gdy `/browse` się ładuje, około 2 s przed końcem procesu. Kontrola bez nadzoru tego nie słyszy.
    location: >-
      src/MediaStation.Core/Orchestrator/Orchestrator.Stop.cs
    severity: low
  - summary: >-
      Margines zamknięcia z `/watch` jest wąski: sam pierwszy bajt serwera na `/browse` zajmuje 1,7-2,3 s z 3 s, więc wolniejsza sieć daje `closeResolved {timeout}` zamiast `ready`.
    evidence: |-
      Pięć próbek, UM760: pierwszy bajt 1662-2315 ms. Dwa pełne przebiegi: `ready` po 2112 i 1964 ms. To dwie próbki z jednej maszyny i jednej sieci.
      Termin nie psuje zamknięcia: to ostrzeżenie i zwykły stop, ale przeglądarka może zginąć przed zatwierdzeniem nowego dokumentu, czyli bez zejścia z `/watch`, jak przed tym wpisem.
    location: >-
      src/MediaStation.Core/Orchestrator/Orchestrator.Close.cs; web/page/runtime/screen.ts
    severity: low
  - summary: >-
      `tools/check-browserhost-restart.ps1` uruchomiony z PowerShell 7 pada na `Get-FileHash`, bo Windows PowerShell dziedziczy `PSModulePath`, więc polecenie z planu nie odtwarza przebiegu bez czyszczenia tej zmiennej.
    evidence: |-
      Problem istniał przed tym wpisem, a nie powstał przez niego. Przebieg z tego wpisu przeszedł dopiero z czystym `PSModulePath`, tak samo jak `tools/check-browserhost-reload.ps1`.
    location: >-
      tools/check-browserhost-restart.ps1
    severity: low
---

<intent-contract>

## Intent

**Problem:** „Zamknij” i „Uruchom ponownie” aplikacji `web` wysyłają od razu `StopApp`, więc zamknięcie na `/watch` trzyma ekran planu przez 1-2 min (S2, S4), a plan ma 2 ekrany. `prepareClose` i `closeReady` są w AD-7, ale nie ma ich w kodzie, a zapis „host zamyka mimo to” przeczy AD-14.

**Approach:** Orchestrator przy zatrzymaniu `web` wysyła `prepareClose` i planuje termin 3 s, a `StopApp` wypuszcza po pierwszym z wyników: `closeReady`, nieudane dostarczenie, `CdpLost` albo `TimerElapsed`. Driver mówi, dokąd przejść, a runtime zapisuje `id` w `sessionStorage` i przechodzi: stary dokument ginie, więc `closeReady` z tym `id` wysyła nowy dokument przy pierwszym `screen`.

## Boundaries & Constraints

**Always:** `Ran on UM760` z identyfikacją maszyny w Verification. Stan `Stopping` i snapshot od razu w chwili decyzji, jak dziś. Orchestrator bez `await`, czas tylko przez `TimeProvider`, termin to `TimerElapsed` (AD-14). `unmute` przed `prepareClose` (AD-5). Selektory i ścieżka w driverze, znacznik w runtime, driver bez CDP i `__ms*` (AD-6). Żywa kontrola czeka na `foreground.lock`, na kafelku 1, pozycja na koncie wraca przed zamknięciem (`netflix-live-probes-account-safety`).

**Never:** Nowa metoda CDP, `Runtime.enable`, `Page.navigate` z hosta, `SW_HIDE`. Czekanie w `BrowserHost` na stronę albo własny termin hosta. Blokada Home albo shella przez czekanie. `prepareClose` do `moonlight` i `native`. Nowa wartość w `settings.json`. Treść strony, adres albo tytuł w logu. Zmiana `GracefulCloseTimeout` i `KillExitTimeout`. Dotykanie `profiles\netflix`. Mierzenie zwolnienia slotu przez trzeci strumień na prawdziwym koncie.

## I/O & Edge-Case Matrix

| Scenario | Input / State | Expected Output / Behavior | Error Handling |
|----------|--------------|---------------------------|----------------|
| Zamknięcie na `/watch` | `CloseApp`, `web`, `Background` | Kolejność: `unmute`, `SendPagePrepareClose`, termin 3 s, timeout `Stopping`; stan `Stopping`, bez `StopApp`. Strona: znacznik, przejście na `/browse`, nowy dokument: `hello`, pierwszy `screen`, `closeReady` z tym samym `id`. Potem `StopApp` i `CancelTimer`, `closeResolved {ready}` | Brak |
| Restart | `RestartApp`, jak wyżej | To samo; `transitionId` z chwili decyzji, po stopie `StartApp` | Home w czekaniu wygrywa jak dziś |
| Już na `/browse` | `closePath` daje `null` | Odpowiedź od razu z tego dokumentu, bez przejścia | Brak |
| Usługa bez drivera albo bez `closePath` | Handler `prepareClose` | `closeReady` od razu | Brak |
| Inny ekran Netflixa | `/title`, `/search`, `/watch` z `error` lub `limit`, adres logowania | Przejście na `/browse`; rozpoznany `screen` daje `closeReady`, a brak rozpoznania termin | `timeout` to tylko ostrzeżenie |
| Przekierowanie | Nowy dokument to bramka profili | Pierwszy `screen` (`profiles`) daje `closeReady`; profil nie jest wybierany | Brak |
| Zawieszona strona | `Runtime.evaluate` bez odpowiedzi | Po 3 s `StopApp` i `closeResolved {timeout}`, bez `CancelTimer` | Późny wynik: `staleAnswer`, bez komend |
| Przerwa CDP przy wysyłce | `noSession`, `noChannel`, `sendFailed`, `noRuntime`, inny wynik niż `handled` | `PagePrepareCloseDropped`, od razu `StopApp`, `CancelTimer`, `closeResolved {dropped, reason}` | Treść błędu poza logiem |
| Przerwa CDP w czekaniu | `CdpLost` albo `PageVersionRejected`, `Stopping` z czekaniem | Od razu `StopApp`, `CancelTimer`, `closeResolved {dropped, reason: cdpLost}`; bez `Failed` | Brak |
| Proces zniknął w czekaniu | `ProcessExited`, `Stopping` z czekaniem | Stop domknięty jak dziś, `CancelTimer`, bez `StopApp` | Późny wynik: `staleAnswer` |
| Timeout `Stopping` w czekaniu | `stoppingTimeout` ≤ 3 s | `Failed`, czekanie skasowane, `CancelTimer`, bez `StopApp` | Późny termin bez komend |
| `Failed` bez sesji | `CloseApp` na `Failed` | Ta sama ścieżka: `noSession` daje od razu `StopApp`, proces zabity jak dziś | Brak |
| `moonlight`, `native` | `CloseApp`, `RestartApp` | Bez zmian: `StopApp` w tym samym kroku | Brak |
| Obcy `id` | `closeReady` z innym prefiksem, bez liczby po `-c`, z `id: null` | `pageMessageRejected {reason: id}`, bez Eventu | Brak |
| Zły payload | `closeReady` z `payload` różnym od `null` | `pageMessageRejected {reason: payload}` | Brak |
| Stary znacznik | Znacznik zużywa pierwszy dokument | Następny dokument nie wysyła `closeReady` | Zły JSON lub brak `sessionStorage` to brak znacznika |
| Brak zapisu znacznika | `setItem` rzuca | Przejście i tak, a zamknięcie daje termin | Wyjątek nie wychodzi na stronę |
| Wyjątek drivera | `closePath` rzuca | Wynik `error`, więc `dropped` i od razu `StopApp` | Jak `back` |

</intent-contract>

## Code Map

- `src/MediaStation.Core/Orchestrator/Orchestrator.Stop.cs:21` -- `OnStop`. Dla `AppType.Web` `StopApp` powstaje tu, ale wychodzi po wyniku, jak `Tail` w `PendingLeave`. `_pendingStops` dostaje jego `cmdId` od razu, więc `FindPendingStop`, `OnProcessExited` i `OnCommandCompleted` działają bez zmian.
- `src/MediaStation.Core/Orchestrator/Orchestrator.Leave.cs` -- wzór: `BeginLeave`, `ResolveWaiting`, `OnPauseDeadline`. Nowy plik `Orchestrator.Close.cs`: `PendingClose(AppId, PrepareCmdId, TimerId, StopApp Stop)`, stała `PrepareCloseTimeout = 3 s` (jak `BackPolicy.PageAnswerTimeout`), `OnCloseReady`, `OnPrepareCloseDropped`, `OnPrepareCloseDeadline`.
- `Orchestrator.cs:164-187` -- gałęzie Eventów; `:43` wynik `CloseResolved` i enum `CloseOutcome` (`Ready`, `Dropped`, `Timeout`, `StaleAnswer`), obok `PauseOutcome`.
- `Orchestrator.Timers.cs:33` -- termin przed starymi mapami. `Orchestrator.Failures.cs:43` (`ProcessExited`), `:76` (`OnLiveFailure`), `:100` (`EnterFailed`) -- domknięcia z macierzy. `OnLiveFailure` w `Stopping` z czekaniem wypuszcza stop.
- `src/MediaStation.Core/Contracts/AppCommands.cs:51`, `Messages.cs:112-120`, `MessageTypes.cs:29,:48`, `Ports/Ports.cs:55` -- `SendPagePrepareClose(CmdId, AppId)`, `PageCloseReady(AppId, CmdId)`, `PagePrepareCloseDropped(AppId, CmdId, Reason)`, `SendPrepareClose`; komentarze list wyjątków w `Ports.cs:12`, `Messages.cs:18`, `CommandRouter.cs:11`, `MissingHostPort.cs:15`.
- `Contracts/PageMessages.cs:34-43,:101-120,:411` -- `PrepareCloseType`, `CloseReadyType`, `PageMessageResult.CloseReady`; `payload` musi być `null`, więc nie ma rekordu ani typu TS. Doc-komentarz `Parse` do uzupełnienia.
- `src/MediaStation.App/Orchestrator/CommandRouter.cs:110`, `OrchestratorLoop.cs:179,:324` -- routing i `LogCloseResolved`; `dropped` i `timeout` to `warn`.
- `src/MediaStation.App/Hosts/Browser/BrowserHost.Transport.cs:187` -- wzór `DeliverPauseAsync`, infiks `-c`, `pagePrepareCloseDelivered`, `pagePrepareCloseDropped`. `BrowserHost.PageMessages.cs:124,:205` -- `OnCloseReady`, wpis `pageCloseReady`, bez `PageAnswered`. `MissingHostPort.cs:94`, `DevHarnessHostPort.cs:152` -- milczą, termin domyka. `BrowserHost.cs:78` -- opis story.
- `BrowserHost.Stop.cs` -- bez zmian.
- `web/page/runtime/bridge.ts:26,:98` -- `PageBridge.answer(type, id, payload?)`: odpowiedź dokumentu, który nie dostał żądania, ta sama kolejka co `send`.
- `web/page/runtime/driver.ts:29` -- `closePath?(context): string | null`. `web/page/runtime/close.ts` (nowy, wzór `paused-reload.ts`) -- klucz `ms-close-ready`, `markClose`, `takeClose`. `runtime.ts:89,:140,:153` -- odczyt znacznika przed `hello`, handler `prepareClose`, `closeReady` po pierwszym `bridge.send('screen', …)`.
- `web/page/drivers/netflix/driver.ts:52,:504` -- `closePath`: `BROWSE_PATH` daje `null`, reszta `'/browse'`; komentarz nagłówka.
- `web/page/runtime/screen.test.ts:43`, `runtime.test.ts`, `paused-reload.test.ts`, `drivers/netflix/page-error.test.ts`, `bridge.test.ts:153` -- wzorce: dwa `start` z tym samym `sessionStorage`, fałszywe okno.
- `tests/MediaStation.Core.Tests/OrchestratorLeaveTests.cs` -- wzór. 15 plików ma `CloseApp`/`RestartApp`: te na `web` przechodzą przez `PageCloseReady` w helperze, a asercje o kolejności i stanie końcowym zostają. `BrowserHostTests.Transport.cs`, `.Restart.cs`, `CoreMessageContractTests.cs`, `CommandRouterTests.cs`, `MissingHostPortTests.cs`, `DevHarnessHostPortTests.cs`.
- `tools/check-netflix-pause.ps1:47-49,:82,:274` -- kroki po „The way back”; `web/shell/src/focus.ts:43,:153` -- AppMenu z `long`, pozycja „Zamknij”; `tools/check-browserhost-restart.ps1:293,:381` -- klawisze w AppMenu; `Invoke-Cdp`, `Invoke-PageEvaluate`.
- `_bmad-output/initiative-mediastation-mvp/architecture-mediastation/architecture-mediastation.md:209,:252,:359,:458` -- AD-7, AD-10, AD-14; AD-6 przy `reloadPaused` (`:158`, `:173`); `.memlog.md`.

## Tasks & Acceptance

**Execution:**
- [x] `src/MediaStation.Core/Contracts/*`, `Ports/Ports.cs` -- komenda, Eventy, typy protokołu, `Parse` -- Kontrakt przed logiką.
- [x] `Orchestrator.Close.cs` (nowy), `Orchestrator.Stop.cs`, `.cs`, `.Timers.cs`, `.Failures.cs` -- czekanie z macierzy; ścieżka `moonlight` i `native` bez zmian -- Termin liczy Orchestrator (AD-14).
- [x] `CommandRouter.cs`, `OrchestratorLoop.cs`, `BrowserHost.Transport.cs`, `BrowserHost.PageMessages.cs`, `BrowserHost.cs`, `MissingHostPort.cs`, `DevHarnessHostPort.cs` -- dostarczenie, odpowiedź, log -- Host bez terminu.
- [x] `web/page/runtime/bridge.ts`, `close.ts` (nowy), `driver.ts`, `runtime.ts`, `drivers/netflix/driver.ts`, komentarze nagłówków -- przejście i `closeReady` z nowego dokumentu -- Stary dokument nie zdąży przez binding (pomiar w AD-7, `pagehide`).
- [x] `tests/MediaStation.Core.Tests/OrchestratorCloseTests.cs` (nowy), `BrowserHostTests.Transport.cs`, kontrakty, routing, istniejące testy stopu -- każdy wiersz macierzy strony C#; timeout na `FakeTimeProvider`, `TimerElapsed` przed 3 s nic nie daje -- `verify`.
- [x] `web/page/runtime/close.test.ts` (nowy), `runtime.test.ts`, `bridge.test.ts`, `screen.test.ts`, `web/page/drivers/netflix/close.test.ts` (nowy) -- wiersze macierzy strony na fixture'ach -- `verify`.
- [x] `tools/check-netflix-pause.ps1` -- kroki z Design Notes, `Get-CloseProblems`, przypadki `-SelfTest`, opis, `summary`, werdykt; dozwolone ostrzeżenie `closeResolved {timeout}` tylko z kroku zawieszonej strony -- Żywy dowód z `verify`.
- [x] `architecture-mediastation.md`, `.memlog.md` -- tabela i `:252` AD-7: termin liczy Orchestrator; akapit `prepareClose [story 7.19]`; AD-10 `:359`; AD-6: `closePath`; AD-14: kontrakt i ślad `closeResolved` -- Spine zgodny z kodem.

**Acceptance Criteria:**
- Given odcinek zapauzowany w tle na `/watch`, when użytkownik wybierze „Zamknij” w AppMenu, then log ma po kolei `pagePrepareCloseDelivered`, nowy `pageHello`, `pageScreen`, `pageCloseReady`, `closeResolved {ready}` i `stopping>notRunning`, a procesów profilu nie ma.
- Given ta sama droga, when mierzymy czas od `failed|background>stopping` do `closeResolved`, then jest poniżej 3 s, a shell reaguje na klawisze przez cały ten czas.
- Given strona z wątkiem zajętym ponad 3 s, when „Zamknij”, then `closeResolved {timeout}` pada 3 s (+ margines kontroli) po decyzji, a proces znika.
- Given aplikacja na `/browse`, when „Uruchom ponownie”, then `closeReady` przychodzi bez nowego `pageHello`, a aplikacja wraca przez `stopping>starting>foreground`.
- Given przebieg kontroli, when się kończy, then wyjście 0, bez błędów i ostrzeżeń poza oczekiwanymi w dowodach, a pozycja na koncie wróciła przed krokami zamknięcia.

## Implementation Notes

Sondy planowania (ran on UM760: `MEDIASTATION`, `F7BSI`, `EliteMini Series`, 2026-11-01): `MediaStation-PauseMeasure` w stanie `Ready`, `foreground.lock` nie istnieje. W `src` i `web` nie ma `prepareClose` poza `bridge.test.ts:153`, a `OnStop` wysyła `StopApp` od razu.

Implementacja (ran on UM760: `MEDIASTATION`, `F7BSI`, `EliteMini Series`, 2026-11-01): `MediaStation-PauseMeasure` w stanie `Ready`, `foreground.lock` nie istniał przed żadną żywą kontrolą.

- `CloseOutcome`, `CloseResolved` i `PendingClose` są zgodne z Code Map. `cmdId` w kroku decyzji: `unmute`, `StopApp`, `SendPagePrepareClose`, termin, timeout `Stopping`, więc `StopApp` ma niższy numer niż komenda, która idzie przed nim.
- `PageVersionRejected` w czekaniu daje `reason: cdpLost`, dosłownie za wierszem macierzy, choć to nie jest przerwa CDP.
- `J4Pump` odpowiada `PageCloseReady` na `SendPagePrepareClose` we własnym kroku i zbiera wysłane stopy w `Stops`, zgodnie z Code Map: asercje o kolejności i stanie końcowym zostały.

## Plan Change Log

Odchylenia od planu i uzupełnienia, każde wymuszone pomiarem albo kryterium:

- **`web/page/runtime/screen.ts`, `watchScreens(..., urgent)`: dokument winny `closeReady` sprawdza ekran przy każdej mutacji, bez timera.** Code Map tego nie wymienia. Pierwszy żywy przebieg (`netflix-pause-evidence-20261101-100942`) skończył krok 9b na `closeResolved {timeout}` po 3001 ms, bez `pageHello`, choć dokument był już na `/browse`, więc kryteria 1 i 2 nie mogły przejść. Sonda poza repo (`/watch` → `/browse`, bez zatrzymywania aplikacji, `netflix-pause-evidence-20261101-102047`) dała: widoczne okno `hello` 1904 ms przy pierwszym bajcie 1822 ms; ukryte `hello` 3072, 2899, 4833 i 3863 ms przy pierwszym bajcie 2315, 2161, 1821 i 1662 ms, z `hello` i pierwszym `screen` w tej samej milisekundzie i na stałej fazie zegara (…,19-…,20 s). Wniosek: timery ukrytej strony, które budzą się raz na sekundę, trzymają wysyłkę po zatwierdzeniu dokumentu; przyczyna jest wnioskiem z tej fazy, a nie odczytem z przeglądarki. Sonda z odpytywaniem CDP dała to samo, więc to nie wpływ kontroli. Zakazy planu (nowa metoda CDP, czekanie w hoście, inna wartość 3 s) zostawiają poprawkę po stronie strony, a obserwator mutacji nie jest dławiony. Dotyczy tylko dokumentu ze znacznikiem, do pierwszego `screen`, a mutant 5 oblewa testy.
- **`tools/check-browserhost-restart.ps1`: dozwolone `pagePrepareCloseDropped` i `closeResolved {dropped}` z `reason: version`.** Plan wymaga kodu 0, a tasks nie wymieniają tego pliku. Strona z v:2 odrzuca też `prepareClose`, więc ścieżka `Failed` daje teraz te dwa ostrzeżenia, zgodnie z wierszem „Przerwa CDP przy wysyłce”.
- **`tools/check-netflix-pause.ps1`: dozwolone też późne `pagePrepareCloseDropped {sendFailed}`, najwyżej jedno i tylko z kroku 9d.** Plan dopuszcza samo `closeResolved {timeout}`, ale wiszące dostarczenie kończy dopiero stop po terminie, co opisuje wiersz „Zawieszona strona” (późny wynik: `staleAnswer`). Wpis hosta jest taki sam jak przy `pause`.
- **Krok 9 biegnie w głównym przebiegu, a nie tylko w `finally`,** bo Design Notes każą zamykać dopiero z pozycją z powrotem na koncie. Nieudany powrót przerywa przebieg przed krokami zamknięcia, a `finally` wraca tylko po przerwaniu wcześniejszym.
- **Krok 9d czeka na załadowaną stronę przed Home.** Home 405 ms po `hello` dał `pauseResolved {timeout}`, bo strona wykonywała jeszcze bundle, a ten krok nie jest o tym terminie.
- **Dodatkowe `Handler(payload, reply, id)`.** Code Map wymienia tylko `PageBridge.answer`, ale handler `prepareClose` musi znać `id`, żeby zapisać znacznik. Test `bridge.test.ts` sprawdzający argumenty handlera dostał trzeci argument.
- `OrchestratorTimerTests`: `Stop_result_after_stop_timeout_is_ignored` używał `cmdId` 18 (`unmute`), a teraz używa 19, czyli rzeczywistego stopu, bo cały plik i tak dostał nowe numery.

## Review Triage Log

### 2026-11-01 — Review pass
- verdicts: 28 findings — high 0, medium 3, low 25, false 0, maybe-false 0
- findings:
  - `[medium]` `[patch]` Blind: `tools/check-browserhost-reload.ps1` odrzuca nowe ostrzeżenia z J4 — `Assert-Levels` przyjmuje oba wpisy tylko z `reason: noChannel` i tylko od kroku 3, J4 wymaga `closeResolved {dropped, noChannel}` między `failed>stopping` a `starting>foreground`; żywy przebieg `browserhost-reload-evidence-20261101-105818` PASS.
  - `[low]` `[reject]` Blind: `stoppingTimeout` ≤ 3 s może nie zamknąć przeglądarki — prawdziwe, ale macierz to opisuje, domyślnie jest 45 s, a sam stop hosta potrzebuje do 8 s; walidacja to nowa reguła.
  - `[low]` `[reject]` Blind: `unmute` przy decyzji daje do 3 s dźwięku, gdy wideo gra — wymaga pauzy niepotwierdzonej przy zamknięciu, a AD-5 wprost każe `unmute` przed `prepareClose`; odciszony stop istniał już wcześniej przez 3 s `GracefulCloseTimeout`.
  - `[low]` `[reject]` Blind: `check-netflix-pause.ps1` oblewa przy wolnym serwerze — tego wymaga kryterium 2 planu, a FAIL pokazuje realny wąski margines z `deferred`.
  - `[low]` `[reject]` Blind: krok 9d nie ocenia `late`, `changes` i `closed` — prawdziwe, tabela dowodów mówi więcej niż werdykt skryptu, ale późny wynik przypina `Late_answer_after_the_deadline_is_a_stale_answer_with_no_second_stop`, a stan końcowy `gone`; poprawka to edycja planu albo nowa asercja rzadkiego przebiegu.
  - `[low]` `[reject]` Blind: pozycje odbioru nie trafiają do pliku epiki — workflow zabrania pisać do plików ticketów; pozycje są w `deferred` i w handoffie.
  - `[low]` `[reject]` Blind: uzasadnienie „pierwszy `screen`, a nie `hello`” jest nieaktualne po `urgent` — prawdziwe co do czasu, ale poprawka to edycja planu; odstęp do stopu to ok. 330 ms, a slot sprawdza odbiór.
  - `[low]` `[reject]` Blind: `PageVersionRejected` w czekaniu loguje `reason: cdpLost` — tak każe wiersz macierzy, a sytuacja jest rzadka; wpis jest w Implementation Notes.
  - `[low]` `[reject]` Blind: nieprzewidziany wyjątek dostarczenia czeka pełne 3 s i wygląda jak `timeout` — tylko wyjątek spoza `CdpException` i anulowania, a stop i tak idzie; ślad zostaje w `browserCommandFailed`.
  - `[low]` `[defer]` Blind: `check-browserhost-restart.ps1` z PowerShell 7 pada na `Get-FileHash` — problem sprzed tego wpisu; pozycja w `deferred`.
  - `[low]` `[patch]` Blind: AD-7 łączy próbki ukryte i widoczne — sprawdzone w linii 256 i Plan Change Log; tekst podaje teraz pięć próbek pierwszego bajtu, cztery ukryte `hello` i jedną widoczną z oboma czasami.
  - `[low]` `[reject]` Blind: brak testu restartu po `CdpLost` albo `Dropped` — obie drogi wypuszczają ten sam `StopApp`, a korelację restartu przypina `Restart_uses_the_stop_cmd_id_from_the_decision_and_starts_after_the_released_stop`.
  - `[medium]` `[patch]` Edge: `check-browserhost-reload.ps1:86` — ta sama poprawka co pierwszy wiersz.
  - `[low]` `[reject]` Edge: błąd na `/watch` w czasie przejścia daje `reloadPaused`, a następny `/watch` odpowiada `closeReady` — potwierdzone w kodzie, ale wymaga pojawienia się błędu w ok. 2 s czekania; skutek to zamknięcie na `/watch`, jak przed tym wpisem. Flaga to nowy stan, zostaje jako ryzyko.
  - `[low]` `[reject]` Edge: `unmute` przy niepotwierdzonej pauzie — ten sam wniosek co wiersz Blind.
  - `[low]` `[reject]` Edge: `stoppingTimeout` 8-11 s traci 3 s budżetu — wartość odbiega od domyślnych 45 s, a skutek to `Failed` z istniejącym wyjściem przez AppMenu.
  - `[low]` `[reject]` Edge: `closeReady` tego samego dokumentu może wyprzedzić odpowiedź `evaluate`, co daje fałszywe `pagePrepareCloseDropped {sendFailed}` — wyścig w obrębie milisekund, nie wystąpił w 9c (dwa przebiegi); skutek to ostrzeżenie i `staleAnswer`, bez zmiany stopu.
  - `[medium]` `[patch]` Verification (gap): J4 w `check-browserhost-reload.ps1` — ta sama poprawka co pierwszy wiersz; `DocumentReload` przez `J4Pump` nie daje `noChannel`, więc dowodem jest żywy przebieg.
  - `[low]` `[reject]` Verification (Other): `late` nie wpływa na werdykt kroku 9d — ten sam wniosek co wiersz Blind.
  - `[low]` `[reject]` Intent: slot Netflixa nie jest mierzony — plan tego zabrania, a pozycja jest już w `deferred`.
  - `[low]` `[reject]` Intent: termin może zamknąć na `/watch`, a żywy przebieg końcowego kodu tego nie pokrywa — dopuszcza to ticket („mimo to”), a pozycja o marginesie jest już w `deferred`.
  - `[low]` `[reject]` Intent: przejście w `npm test` idzie przez atrapę `assign` — jsdom nie nawiguje, a prawdziwe przejście daje żywy krok 9b.
  - `[low]` `[reject]` Intent: `closeReady` znaczy „następny dokument”, a nie „na `/browse`” — decyzja z planu: zejście odtwarzacza daje commit, a bramka profili też jest bezpieczna.
  - `[low]` `[reject]` Intent: `/latest`, `/games` i `/browse/my-list` nie przechodzą — AD-7 mówi o bezpiecznej stronie, a to te same ekrany `browse` bez odtwarzacza.
  - `[low]` `[reject]` Intent: przerwa CDP pokryta warstwami, bez połączenia w `dotnet test` — `verify` tego nie wymaga, a połączenie host i Orchestrator z `noChannel` daje teraz żywy J4.
  - `[low]` `[reject]` Intent: timeout `Stopping` nie wysyła zamknięcia — ten sam wniosek co wiersz Blind o `stoppingTimeout`.
  - `[low]` `[reject]` Intent: zachowania spoza ticketu (`urgent`, `Handler` z `id`, `answer`, cisza portów bez strony, `reason: cdpLost`) — każde wynika z planu albo Plan Change Log, a porty bez strony nie obsługują dziś `web`.
  - `[low]` `[reject]` Intent: drobne („~3 s” jako 3 s, S8 w `covers` zamiast S2 i S4, wyjście samej MediaStation) — ticket mówi o aplikacji `web`, a AD-14 wymaga jednej wartości terminu.

Weryfikacja po poprawkach (ran on UM760: `MEDIASTATION`, `F7BSI`, `EliteMini Series`, 2026-11-01), na końcowym drzewie: `dotnet build` 0 ostrzeżeń, `dotnet test` 2332 przechodzi i 0 pominiętych, `npm run typecheck`, `npm test` 1376 testów w 36 plikach, `npm run build:page` i `-SelfTest` 117 przypadków, wszystko kod 0; `dotnet publish` kod 0; `tools/check-browserhost-reload.ps1` kod 0, PASS, `browserhost-reload-evidence-20261101-105818`. `tools/check-netflix-pause.ps1`, `tools/check-browserhost-restart.ps1` i `tools/check-browserhost-action.ps1` nie były powtórzone po poprawkach, bo te zmieniły tylko `check-browserhost-reload.ps1` i AD-7; ich wyniki są z końcowego kodu produktu, w sekcji Verification.

## Design Notes

**Dlaczego `closeReady` z nowego dokumentu.** Handler ginie z dokumentem, a AD-7 notuje, że `pagehide` nie zdążył przez binding. Odpowiedź przed przejściem zamknęłaby przeglądarkę, zanim odtwarzacz zejdzie. Host ani Orchestrator nie mogą wziąć tego z `hello`, bo `hello` idzie po każdej nawigacji, także cudzej.

**Dlaczego pierwszy `screen`, a nie `hello`.** Commit dokumentu to zejście odtwarzacza, ale rozpoznany ekran daje odtwarzaczowi chwilę na wyjście ze strony (pierwszy `pageScreen` 168-231 ms po `pageHello`, AD-7), a AD-7 mówi „gdy driver przejdzie”. Bez rozpoznania zamyka termin, a kontrola zapisuje czas w ukrytym oknie.

**Dlaczego `StopApp` z `cmdId` już w decyzji.** `_pendingStops` zna stop od początku, więc `ProcessExited` i timeout `Stopping` idą dzisiejszą ścieżką, a jedyny nowy stan to mapa czekań z terminem.

```csharp
// OnStop, web
var stop = new StopApp(NextCmdId(), app.AppId);
_pendingStops.Add(stop.CmdId, new PendingStop(app.AppId, restart, transitionId));
var prepare = new SendPagePrepareClose(NextCmdId(), app.AppId);
var timerId = ++_timerId;
_closes[app.AppId] = new PendingClose(app.AppId, prepare.CmdId, timerId, stop);
```

**Kroki kontroli, w `tools/check-netflix-pause.ps1`, po „The way back”, kiedy odcinek stoi w tle na pozycji startowej:**

- 9b, zamknięcie z `/watch`: AppMenu na kafelku (`long` OK), „Zamknij”. Asercje z pierwszego kryterium, czas do `closeResolved`, dokument po przejściu ma ścieżkę `/browse` (porównanie w skrypcie), brak procesów profilu.
- 9c, restart na `/browse`: OK na kafelku, bramka, `/browse`, Home, AppMenu, „Uruchom ponownie”. Bez nowego `pageHello` przed stopem, `stopping>starting>foreground`. Bez `/watch`.
- 9d, zawieszona strona: Home, wątek zajęty 6 s przez `Runtime.evaluate` bez czekania na wynik, AppMenu, „Zamknij”. `closeResolved {timeout}` 3 s po decyzji, z marginesem ±1 s, i brak procesów.

Bez sesji, przy `limit` albo zajętej blokadzie: kod 2 z powodem, jak w reszcie narzędzia. Przerwy CDP nie zrywamy na żywo, bo wymaga to podniesienia uprawnień (opis narzędzia); pokrywają ją testy.

**Czego ten ticket nie mierzy.** Że slot zwalnia się od razu: to S2, S4 z kilku obserwacji, a pomiar wymagałby trzeciego strumienia na prawdziwym koncie. Dźwięk podglądu `/browse` po `unmute` w krótkim czasie przed zamknięciem. Oba należą do odbioru epiki i trafiają do `deferred`.

## Verification

Przed pierwszym uruchomieniem: `powershell -NoProfile -Command "$env:COMPUTERNAME; (Get-CimInstance Win32_BaseBoard).Product; (Get-CimInstance Win32_ComputerSystem).Model"`; wynik w planie.

**Commands:**
- `cd web; npm ci; npm run contracts:export; npm run contracts:generate` -- expected: exit 0.
- `cd web; npm run typecheck; npm test; npm run build:page` -- expected: exit 0.
- `dotnet build MediaStation.slnx -c Release` -- expected: exit 0, 0 ostrzeżeń.
- `dotnet test MediaStation.slnx -c Release` -- expected: exit 0; skipy bez zmian.
- `powershell -NoProfile -ExecutionPolicy Bypass -File tools/check-netflix-pause.ps1 -SelfTest` -- expected: exit 0.
- `dotnet publish src/MediaStation.App -c Release -r win-x64 --self-contained` -- expected: exit 0.
- `powershell -NoProfile -ExecutionPolicy Bypass -File tools/check-netflix-pause.ps1` -- expected: exit 0; kod 2 tylko z zapisanym powodem „nie dotyczy”.
- `powershell -NoProfile -ExecutionPolicy Bypass -File tools/check-browserhost-restart.ps1` -- expected: exit 0, bo ścieżka „Zamknij” i „Uruchom ponownie” na `Failed` przechodzi teraz przez `prepareClose`.
- `powershell -NoProfile -ExecutionPolicy Bypass -File tools/check-browserhost-action.ps1` -- expected: exit 0.

**Manual checks (if no CLI):**
- Mutanty: (1) `closeReady` z handlera starego dokumentu oblewa test strony; (2) bez `CancelTimer` albo bez terminu oblewa test Orchestratora; (3) bez `PagePrepareCloseDropped` oblewa test przerwy CDP; (4) `StopApp` w kroku decyzji oblewa test kolejności. Każdy plik przywrócony, wyniki w planie.
- Zrzuty AppMenu z dowodów obejrzane; ścieżki w planie. Zwolnienie slotu, dźwięk i TV: nie dotyczy tutaj, należą do odbioru epiki na UM760.

**Wyniki (ran on UM760: `MEDIASTATION`, `F7BSI`, `EliteMini Series`, 2026-11-01, Edge 156, publikacja z końcowego kodu produktu).** `foreground.lock` nie istniał przed żywymi kontrolami, a `MediaStation-PauseMeasure` było w stanie `Ready`. Dowody leżą w `%LOCALAPPDATA%\MediaStation\logs`.

| Polecenie | Wynik |
|---|---|
| `cd web; npm ci; npm run contracts:export; npm run contracts:generate` | kod 0 |
| `cd web; npm run typecheck; npm test; npm run build:page` | kod 0; 36 plików, 1376 testów |
| `dotnet build MediaStation.slnx -c Release` | kod 0, 0 ostrzeżeń, 0 błędów |
| `dotnet test MediaStation.slnx -c Release` | kod 0; 2332 przechodzi, 0 pominiętych |
| `tools/check-netflix-pause.ps1 -SelfTest` | kod 0, 117 przypadków |
| `dotnet publish src/MediaStation.App -c Release -r win-x64 --self-contained` | kod 0 |
| `tools/check-netflix-pause.ps1` | kod 0, PASS, dwa razy z rzędu na końcowym kodzie: `netflix-pause-evidence-20261101-102444`, `netflix-pause-evidence-20261101-103702`, kafelek 1. Wcześniejszy przebieg sprzed poprawki `urgent`: kod 1, `netflix-pause-evidence-20261101-100942` (Plan Change Log) |
| `tools/check-browserhost-restart.ps1` | kod 0, PASS, `browserhost-restart-evidence-20261101-103035`. Uruchomiony z oczyszczonym `PSModulePath`, bo z PowerShella 7 `Get-FileHash` nie istnieje w Windows PowerShell; ten plik nie ma obejścia, które ma `check-netflix-pause.ps1` |
| `tools/check-browserhost-action.ps1` | kod 0, PASS, `browserhost-action-evidence-20261101-103000` |

Kryteria w dwóch przebiegach końcowych:

| Kryterium | 102444 | 103702 |
|---|---|---|
| Zamknięcie z `/watch`: kolejność `pagePrepareCloseDelivered`, `pageHello`, `pageScreen`, `pageCloseReady`, `closeResolved {ready}`, `stopping>notRunning`; ścieżka `/browse`; brak procesów profilu | tak | tak |
| Czas od `background>stopping` do `closeResolved` (poniżej 3 s), klawisz w tym czasie w logu, shell na wierzchu | 2112 ms, tak | 1964 ms, tak |
| Zawieszona strona: `closeResolved {timeout}` 3 s ±1 s po decyzji, brak procesów, późny wynik `staleAnswer` | 3002 ms, tak | 3015 ms, tak |
| Restart na `/browse`: `closeResolved {ready}`, 0 nowych `pageHello` przed stopem, `stopping>starting>foreground` | 3 ms, tak | 2 ms, tak |
| Powrót pozycji przed krokami zamknięcia; wyjście 0; ostrzeżenia tylko oczekiwane | 0 s od startu, tak | 0 s od startu, tak |

Ograniczenia tego dowodu: „shell reaguje przez cały czas” sprawdza jeden klawisz w czasie czekania, jego wpis `action` i okno na wierzchu, a nie reakcję widoku. Dwa przebiegi to dwie próbki marginesu z jednej maszyny i sieci (`deferred`). Przerwa CDP w czekaniu i `stoppingTimeout` ≤ 3 s nie mają żywego kroku; pokrywają je `OrchestratorCloseTests` i `BrowserHostTests.Transport`, bo zerwanie gniazda wymaga podniesienia uprawnień.

Mutanty, każdy plik przywrócony, a `git diff` po przywróceniu identyczny:

| Mutant | Wynik |
|---|---|
| (1) `closeReady` z handlera starego dokumentu | oblewa 11 testów strony, m.in. `runtime.test.ts` „przejście: znacznik przed `assign`, a stary dokument nic nie wysyła” |
| (2) bez `CancelTimer` | oblewa 21 testów, m.in. `OrchestratorCloseTests` |
| (2) bez terminu | oblewa 2 testy: `Deadline_on_the_clock_gives_nothing_before_three_seconds_and_then_releases_the_stop`, `Late_answer_after_the_deadline_is_a_stale_answer_with_no_second_stop` |
| (3) bez `PagePrepareCloseDropped` | oblewa 9 testów `BrowserHostTests`, w tym przerwę CDP |
| (4) `StopApp` w kroku decyzji | oblewa 20 testów, m.in. `Close_app_in_background_moves_to_stopping_and_prepares_the_page_with_stop_timeout` |
| (5, spoza planu) bez sprawdzenia przy mutacji | oblewa 3 testy strony |

Zrzuty AppMenu obejrzane, w `netflix-pause-evidence-20261101-102444`: `close-appmenu.png` i `hung-close-appmenu.png` (fokus na „Zamknij”), `restart-appmenu.png` (fokus na „Uruchom ponownie”).

Nie dotyczy tutaj, bo przebieg jest bez nadzoru, i należy do odbioru epiki na UM760: zwolnienie slotu planu, dźwięk podglądu `/browse` przed zamknięciem, TV (`deferred`).

## Auto Run Result

Status: built

**Podsumowanie.** „Zamknij” i „Uruchom ponownie” aplikacji `web` wysyłają teraz `prepareClose`, a `StopApp` wychodzi po `closeReady`, nieudanym dostarczeniu, `CdpLost` albo po 3 s terminu w Orchestratorze. Netflix przechodzi na `/browse`, a `closeReady` wysyła nowy dokument przy pierwszym `screen`. Na `/browse` strona odpowiada od razu. `moonlight` i `native` działają bez zmian, a zapis w AD-7 jest wyrównany z AD-14.

**Zmienione pliki.**
- `src/MediaStation.Core/Orchestrator/Orchestrator.Close.cs` (nowy) -- czekanie, termin, `CloseOutcome` w logu.
- `src/MediaStation.Core/Orchestrator/Orchestrator{,.Stop,.Timers,.Failures}.cs` -- `StopApp` po wyniku, domknięcia przy `ProcessExited`, `CdpLost` i timeoucie `Stopping`.
- `src/MediaStation.Core/Contracts/*`, `Ports/Ports.cs` -- `SendPagePrepareClose`, `PageCloseReady`, `PagePrepareCloseDropped`, odczyt `closeReady`.
- `src/MediaStation.App/Hosts/Browser/BrowserHost.{Transport,PageMessages}.cs`, `BrowserHost.cs` -- dostarczenie i odpowiedź, bez terminu w hoście.
- `src/MediaStation.App/Orchestrator/{CommandRouter,OrchestratorLoop}.cs`, `Hosts/{MissingHostPort,DevHarness/DevHarnessHostPort}.cs` -- routing, wpis `closeResolved`, milczące porty.
- `web/page/runtime/close.ts` (nowy), `{bridge,driver,runtime,screen}.ts` -- znacznik, `answer`, handler, sprawdzenie ekranu przy mutacji.
- `web/page/drivers/netflix/driver.ts` -- `closePath`.
- `tests/MediaStation.Core.Tests/OrchestratorCloseTests.cs` (nowy) i pozostałe testy stopu, hosta i kontraktów; `web/page/runtime/close.test.ts`, `web/page/drivers/netflix/close.test.ts` (nowe) i testy runtime.
- `tools/check-netflix-pause.ps1` -- kroki 9b-9d i przypadki `-SelfTest`; `tools/check-browserhost-{restart,reload}.ps1` -- nowe ostrzeżenia, tylko z właściwym powodem.
- `architecture-mediastation.md`, `.memlog.md` -- AD-6, AD-7, AD-10, AD-14.

**Przegląd.** 28 uwag z czterech soczewek: 4 wiersze poprawione (2 pozycje po grupowaniu), 1 odroczony, 23 odrzucone.

Odrzucone, z powodem z Review Triage Log:
- `stoppingTimeout` ≤ 3 s albo 8-11 s, trzy wiersze: macierz to opisuje, a domyślnie jest 45 s.
- `unmute` przy decyzji, dwa wiersze: tak każe AD-5, a wideo stoi zwykle już od pauzy.
- FAIL kontroli przy wolnym serwerze: tego wymaga kryterium 2.
- `late`, `changes`, `closed` poza werdyktem 9d, dwa wiersze: pokrywają je test i `gone`.
- Pozycje odbioru poza plikiem epiki: workflow zabrania tam pisać.
- Uzasadnienie „pierwszy `screen`” po `urgent`: poprawka to edycja planu.
- `reason: cdpLost` przy `PageVersionRejected`: tak mówi macierz.
- Nieprzewidziany wyjątek dostarczenia: stop i tak idzie po terminie.
- Brak testu restartu po `Dropped`: ta sama droga co przypięta testem.
- `reloadPaused` w czasie przejścia: wymaga błędu w ok. 2 s, skutek jak przed wpisem.
- Fałszywe `sendFailed` po szybkim `closeReady`: tylko ostrzeżenie, bez zmiany stopu.
- Slot i margines terminu, dwa wiersze: są już w `deferred`.
- Atrapa `assign`: prawdziwe przejście daje krok 9b.
- `closeReady` bez sprawdzenia `/browse`, `/latest` i `/games` bez przejścia, dwa wiersze: decyzja o bezpiecznej stronie.
- CDP pokryte warstwami: `verify` tego nie wymaga, a połączenie daje żywy J4.
- Zachowania spoza ticketu i drobne, dwa wiersze: wynikają z planu.

**Rekomendacja kolejnego przeglądu: nie.** Poprawione pozycje po grupowaniu: 0 wysokich, 1 średnia, 1 niska.

**Weryfikacja.** Ran on UM760. `dotnet test` 2332, `npm test` 1376, `-SelfTest` 117, wszystko kod 0 na końcowym drzewie. Żywo: `check-browserhost-reload.ps1` PASS po poprawkach; `check-netflix-pause.ps1` PASS dwa razy, `check-browserhost-restart.ps1` i `check-browserhost-action.ps1` PASS na tym samym kodzie produktu, przed poprawkami przeglądu, które dotknęły tylko jednego narzędzia i AD-7. Zamknięcie z `/watch` dało `closeResolved {ready}` po 2112 i 1964 ms.

**Ryzyka.**
- Zwolnienie slotu Netflixa nie jest zmierzone, więc cel ticketu potwierdzi dopiero odbiór epiki.
- Margines jest wąski: pierwszy bajt `/browse` zajmuje 1,7-2,3 s z 3 s, a termin przed zatwierdzeniem dokumentu zamyka na `/watch`, jak przed tym wpisem.
- Żywej przerwy CDP w czekaniu i `stoppingTimeout` ≤ 3 s nie było; pokrywają je testy.
- Błąd na `/watch` w czasie przejścia może zamknąć na `/watch` z wynikiem `ready`.
- Podgląd `/browse` może być słyszalny przez chwilę po `unmute`.
