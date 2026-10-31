---
title: 'Action z pilota dociera do strony transportem host → strona'
type: 'feature'
ticket: '6'
created: '2026-10-31'
status: done
baseline_revision: '643b71fed76b958884447b2b23dbb2967027f20c'
route: 'full'
route_source: 'auto'
risk: 'high'
review: 'thorough'
review_source: 'pinned'
lenses_ran: ['blind-hunter','edge-case-hunter','verification-gap','intent-alignment']
review_loop_iteration: 0
followup_review_recommended: false
context: []
warnings: ['oversized']
deferred:
  - summary: >-
      Po zastoju wątku strony wszystkie czekające `Runtime.evaluate` wykonują się naraz, więc trzymana strzałka może po wpisie 7 przeskoczyć fokus.
    evidence: |-
      Żywa kontrola dała ok. 6 powtórzeń na sekundę, host nie ogranicza akcji w locie, a `PageAction` nie ma czasu, po którym strona odrzuciłaby starą akcję. Dziś handler tylko loguje, więc nikt tego nie zobaczy. Nie wiadomo, czy Netflix zatrzymuje wątek na tyle długo: zastój 2 s zmierzono tylko lokalnie, na stronie testowej. Rozstrzyga pomiar RTT `evaluate` przy trzymanej strzałce na `/browse` i `/watch` we wpisie 7 oraz obserwacja, czy fokus przeskakuje po puszczeniu klawisza.
    location: >-
      src/MediaStation.App/Hosts/Browser/BrowserHost.Transport.cs (DeliverActionAsync); wpis 7
    severity: medium (unverified)
  - summary: >-
      `console.info('[MediaStation] action <key>')` pokazuje skryptom strony nazwę produktu i każde naciśnięcie, a żaden wpis nie każe tego usunąć.
    evidence: |-
      AD-1 i AD-7 ograniczają ślad na stronie, a skrypt owijający `console.info` zobaczy ten wiersz; sama kontrola tej story właśnie tak go czyta. Wiersz wynika z logującego handlera z ticketu i z macierzy planu. Wpis 7 przekazuje `action` driverowi, ale jego tekst nie mówi o usunięciu wiersza, a od tego wiersza zależą asercje `tools/check-browserhost-action.ps1`. Nie wiadomo, czy Netflix zbiera konsolę. Rozstrzyga decyzja we wpisie 7: usunąć wiersz i dać kontroli inny dowód albo sprawdzić, czy strona owija `console.info`.
    location: >-
      web/page/runtime/runtime.ts (handler action); wpis 7
    severity: medium (unverified)
  - summary: >-
      Edge na świeżym profilu pokazuje w kiosku dymek „Przetłumacz stronę”, który zasłania róg strony.
    evidence: |-
      Widać go na `visible.png` z `browserhost-action-evidence-20261031-111140`, na wielojęzycznej stronie `example.com`, bez wpływu na dostarczenie `action`. Dotyczy flag i profilu przeglądarki, nie tej zmiany; znalezione przy ocenie zrzutu, nie przez soczewkę. Nie sprawdzono, czy dymek może pojawić się na Netfliksie i czy pilot może go wtedy zamknąć. Sprawdza to odbiór epiki.
    location: >-
      src/MediaStation.App/Hosts/Browser/BrowserLaunch.cs (flagi AD-1)
    severity: low
---

<intent-contract>

## Intent

**Problem:** W `app` + `web` strzałki i OK kończą się w Orchestratorze, a `deliver` PageRuntime nie ma transportu, więc pilot nie steruje stroną. Spike wpis 4 rozstrzygnął mechanizm (T1, AD-1, AD-7), ale kodu produktu nie zbudował.

**Approach:** Orchestrator zamienia strzałki (`press`, `repeat`) i OK (`press`) aplikacji `web` na pierwszym planie na fire-and-forget `SendPageAction`, a BrowserHost dostarcza kopertę `action` jednym `Runtime.evaluate` ze zdarzeniem `__msDeliver` do logującego handlera PageRuntime. Maszyna planowania: UM760 (`MEDIASTATION`, `F7BSI`, `EliteMini Series`).

## Boundaries & Constraints

**Always:**
- Parametry `Runtime.evaluate`: dokładnie `expression`, `returnByValue: true`, `silent: true` (AD-1). Literał `"Runtime.evaluate"` jest w `src` raz, w `BrowserHost.Transport.cs`.
- Wyrażenie i wejście strony dokładnie jak w AD-7, a `json` to literał stringu JS z tekstem koperty. `id` jest unikatowe między uruchomieniami MediaStation (losowy prefiks procesu i licznik).
- Metoda portu nie czeka na `evaluate`, nie rzuca i nie blokuje pętli Orchestratora. Kolejność wysłania jest kolejnością komend, więc bez `Task.Run` przed wysyłką.
- Wynik inny niż `handled`, `null` z `evaluate`, błąd CDP i brak kanału dają wpis w logu. W logu nie ma treści strony: wynik spoza znanego zbioru to `unexpected`.
- Rekordy `PageAction`, `PageActionKey` i `SendPageAction` są w Core i mają wyeksportowany schemat, a handler bierze typ z `web/contracts/generated` (AD-16).
- Żywa kontrola czeka na zwolnienie `foreground.lock` i przywraca `apps.json` w `finally`.

**Never:**
- `Runtime.enable`, także w narzędziach. `userGesture`, `includeCommandLineAPI`, nowy global na stronie, `SW_HIDE`.
- Buforowanie albo ponawianie akcji po przerwie CDP.
- `Home`, `Back` i `Keyboard` na stronie. Bramka `Keyboard` (epic-osk, DW-17), komunikat `back`, `pause`, `probe`, pytanie przy adopcji (DW-72), driver i `main.ts` z driverem (wpis 7), zmiana `PageProtocol.Parse` (wpis 8).
- Nowy typ page → host: handler loguje na stronie, bo AD-7 nie ma takiego wiersza, a `Parse` przyjmuje dziś tylko `hello`.
- Zmiany w `InputPolicy` i w plikach ticketów. Oznaczanie ticketu jako `done`.

## I/O & Edge-Case Matrix

| Scenariusz | Stan / wejście | Oczekiwane | Obsługa błędów |
|---|---|---|---|
| Strzałka | `app` + `web` `Foreground`, `press` lub `repeat` | Jedno `SendPageAction{appId, key}`, bez Actions do Shell, bez snapshotu | Brak |
| OK | Jak wyżej, `press` | `key: ok` | `long` i `repeat` OK nie dają komendy |
| Home, Back, Keyboard | `app` + `web` | Żadnego `SendPageAction`; Home działa jak dotąd | Brak |
| Inny tryb lub typ | `shell`, `moonlight`, `native`, `web` w `Background` lub `Starting` | Żadnego `SendPageAction`; Shell dostaje to co dziś | Brak |
| Zdrowa sesja | Kanał bieżący, `value: handled` | Jedno `Runtime.evaluate`, wpis `pageActionDelivered {appId, cmdId, key}` | Brak |
| Przerwa CDP | Sesja bez kanału | Bez `Runtime.evaluate`, `pageActionDropped {reason: noChannel}`, a po reconnekcie nic nie idzie | Brak `CdpLost` i `Failed` |
| Brak sesji lub zamykanie | Brak wpisu, `Stopping` | `pageActionDropped {reason: noSession}` albo `noChannel` | Bez wyjątku |
| Kanał pada w locie | Odpowiedź nie przyszła, sesja się zamyka; błąd CDP | `pageActionDropped {reason: sendFailed}` | Bez ponowienia |
| Dokument bez PageRuntime | `value: null` | `pageActionDropped {reason: noRuntime}`, bez reloadu | Brak |
| Inny wynik strony | `unhandled`, `duplicate`, `invalid`, `version`, `error` | `pageActionDropped {reason: <wynik>}` | Wartość spoza zbioru: `unexpected`; `exceptionDetails`: `exception` |
| Zajęty wątek strony | Odpowiedź wstrzymana | Metoda portu wraca od razu, kolejna akcja też idzie | Brak |
| Po reconnekcie | Nowy kanał | Akcja idzie nowym kanałem z nowym `id` | Brak |
| Handler | Poprawny `payload` | `console.info('[MediaStation] action <key>')`, wynik `handled` | Zły `payload`: rzut, wynik `error`, brak wpisu |
| Listener | Zdarzenie bez `detail` | Nic nie robi i nie rzuca | Brak |

</intent-contract>

## Code Map

- `src/MediaStation.Core/Orchestrator/Orchestrator.Home.cs:18-32` -- `OnAction`, `IsShellAction`. Tu dochodzi gałąź; `_mode` i stan `Foreground` wystarczą, bo `Route(App)` i wejście w `Foreground` idą razem (`Attach:65-68`, `Launch:68`, `Foreground:261`).
- `src/MediaStation.Core/Contracts/AppCommands.cs`, `Contracts/PageMessages.cs` (`PageProtocol`, `PageEnvelope`), `Contracts/MessageTypes.cs:14-46`, `Contracts/ContractJson.cs:121` (lista eksportu z `PageHello`) -- nowe rekordy i stałe. `PageProtocol.Parse` zostaje bez zmian.
- `src/MediaStation.Core/Ports/Ports.cs:16-37` -- `IAppHostPort`; `Renew` to precedens komendy tylko dla `web` na wspólnym porcie.
- Implementacje portu: `BrowserHost.cs`, `Hosts/MissingHostPort.cs:75` (milczy), `Hosts/DevHarness/DevHarnessHostPort.cs:134`, fałszywki `tests/.../CommandRouterTests.cs:321-329`, `OrchestratorLoopTests.cs:1229-1268`.
- `src/MediaStation.App/Orchestrator/CommandRouter.cs:89-95` -- wzorzec `RenewSession` przez `TryGetHost`; zaktualizować doc klasy.
- `src/MediaStation.App/Hosts/Browser/BrowserHost.Session.cs:59-84` -- wzorzec `HasChannel`; dodać `Channel`: pod `_gate`, `null` przy `_stopping`.
- `src/MediaStation.App/Hosts/Browser/CdpSession.cs:76-128` -- `SendAsync`: synchronicznie do pierwszego `await`, rzuca `CdpException`, a przy zamknięciu czekające dostają wyjątek. FIFO zapewnia `_sendGate`.
- `src/MediaStation.App/Hosts/Browser/BrowserLaunch.cs:205-218`, `BrowserHost.Launch.cs:174` -- `BuildInitScript`: config dostaje `deliverEvent`. Testy: `BrowserHostTests.Launch.cs:35,46,59`.
- `web/page/runtime/runtime.ts`, `bridge.ts:111` (`deliver`, `receive`, nie zmieniać), `envelope.ts` (`parseInbound`), `runtime.test.ts:7-26`, `bundle.test.ts:37-46` -- fałszywe okna i config do rozszerzenia. `main.ts` bez zmian.
- `tests/MediaStation.Core.Tests/BrowserHostTests.Cdp.cs:462-477` -- strażnik literału do zawężenia; `RepoRoot()` jest w tych testach.
- `tests/MediaStation.Core.Tests/BrowserHostTests.Support.cs:430-500` -- `FakeTransport`: dodać `EvaluateResult` (domyślnie `{"result":{"type":"string","value":"handled"}}`). Wzorce przerwy: `BrowserHostTests.Reconnect.cs`, `BrowserHostTests.DocumentReload.cs` (`Reconnect(h, ...)`), `HoldMethod`.
- `tests/MediaStation.Core.Tests/MediaStation.Core.Tests.csproj:59-68` -- link nowego pliku hosta.
- `tests/MediaStation.Core.Tests/OrchestratorActionTests.cs` (`Started`, `Foreground`), `CoreMessageContractTests.cs:610-640,775-790`, `CommandRouterTests.cs:72-95`, `MissingHostPortTests.cs:72`.
- `tools/check-browserhost-reload.ps1` -- wzór całego skryptu: preflight, `Wait-ForegroundLock`, kopia instalacji ze sterownikiem `browserhost-sample`, `Get-RunEntries`, `Invoke-PageEvaluate`, `Save-Evidence`, `finally`, kody 0/1/2.
- `architecture-mediastation/architecture-mediastation.md` -- AD-1 linia 84, AD-7 linie 172-181, AD-8 linia 251; `architecture-mediastation/.memlog.md`.

## Tasks & Acceptance

**Execution:**
- [x] `src/MediaStation.Core/Contracts/PageMessages.cs` -- `enum PageActionKey { Up, Down, Left, Right, Ok }`, `record PageAction(PageActionKey Key)`, stałe `ActionType = "action"` i `DeliverEventName = "__msDeliver"`, czyste `PageProtocol.InboundEnvelope(type, id, payload)` zwracające tekst koperty przez `ContractJson` -- kontrakt AD-7 i AD-16.
- [x] `src/MediaStation.Core/Contracts/AppCommands.cs`, `MessageTypes.cs`, `ContractJson.cs` -- `record SendPageAction(long CmdId, string AppId, PageActionKey Key) : Command(CmdId)` w rejestrze, `PageAction` na liście eksportu.
- [x] `src/MediaStation.Core/Ports/Ports.cs` -- `IAppHostPort.SendAction(SendPageAction)`, fire-and-forget, bez `CommandCompleted`.
- [x] `src/MediaStation.Core/Orchestrator/Orchestrator.Home.cs` -- gałąź według macierzy, `Commands = [send]`, bez Actions; zaktualizować doc `OnAction`.
- [x] `src/MediaStation.App/Orchestrator/CommandRouter.cs` -- `case SendPageAction` przez `TryGetHost`.
- [x] `src/MediaStation.App/Hosts/MissingHostPort.cs`, `Hosts/DevHarness/DevHarnessHostPort.cs` -- `SendAction` milczy jak `Renew`: Orchestrator nie wysyła jej do tych hostów.
- [x] `src/MediaStation.App/Hosts/Browser/BrowserHost.Session.cs` -- `Channel`.
- [x] `src/MediaStation.App/Hosts/Browser/BrowserHost.Transport.cs` (nowy) -- według Design Notes.
- [x] `src/MediaStation.App/Hosts/Browser/BrowserLaunch.cs`, `BrowserHost.Launch.cs`, `BrowserHost.cs` -- parametr `deliverEvent`, akapit „Story 7.6” w doc klasy.
- [x] `web/page/runtime/runtime.ts` -- `deliverEvent` w `PageConfig`, listener według AD-7 ze strażnikiem `detail`, `bridge.receive('action', …)`, `console.info` czytane w chwili wywołania z `win.console`, typ `PageAction` z generated; zaktualizować nagłówek `bridge.ts`, jeśli mówi o braku transportu.
- [x] `tools/fixtures/page-deliver-expression.txt` (nowy) -- dokładne wyrażenie dla `id: t-1`, `key: up`, czytane przez oba zestawy testów -- jeden dowód zgodności C# i TS.
- [x] `web/page/runtime/runtime.test.ts`, `bundle.test.ts` -- macierz handlera i listenera; bundle na prawdziwym `EventTarget` i `CustomEvent` wykonuje wyrażenie z fixture'u, daje `handled` i wpis, nie dodaje kluczy do `window`, a drugi raz daje `duplicate`.
- [x] `tests/MediaStation.Core.Tests/BrowserHostTests.Transport.cs` (nowy), `BrowserHostTests.Support.cs`, `MediaStation.Core.Tests.csproj` -- każdy wiersz macierzy hosta, dokładne `params`, wyrażenie równe fixture'owi, `id` różne między dwoma hostami, kolejność wysłania, brak `Runtime.enable`.
- [x] `tests/MediaStation.Core.Tests/OrchestratorActionTests.cs` -- wiersze macierzy Orchestratora, w tym brak `Home`, `Back`, `Keyboard`; `CommandRouterTests.cs`, `MissingHostPortTests.cs`, `OrchestratorLoopTests.cs`, `CoreMessageContractTests.cs`, `BrowserHostTests.Launch.cs` -- nowy port, schematy, koperta, config.
- [x] `tests/MediaStation.Core.Tests/BrowserHostTests.Cdp.cs` -- `"Runtime.evaluate"` schodzi z `Forbidden_cdp_literal_is_absent_from_app_sources`; nowy test: literał jest w dokładnie jednym pliku `src`, `BrowserHost.Transport.cs`, dokładnie raz.
- [x] `tools/check-browserhost-action.ps1` (nowy) -- żywa kontrola według Design Notes.
- [x] `architecture-mediastation.md`, `.memlog.md` -- AD-1 nazywa plik; AD-7 mówi o `console.info` handlera tego wpisu i `deliverEvent` w configu; AD-8 linia 251 opisuje nową gałąź; `(decision)` i `(event)` w memlogu.
- [x] Mutacje według Verification, oblane testy w Implementation Notes.

**Acceptance Criteria:**
- Given opublikowana aplikacja na tym komputerze i widoczne okno aplikacji `web`, when pada strzałka, trzymana strzałka i OK, then strona zapisuje `action` z właściwym `key`, log ma `pageActionDelivered`, a `pageHello.webdriver` i `navigator.webdriver` są `false`.
- Given to samo przy oknie zminimalizowanym (`IsIconic`, `visibilityState: hidden`), when pada strzałka, then strona zapisuje `action`. Gdy tego stanu nie da się osiągnąć żywym wejściem, kontrola kończy się kodem 2, a plan nazywa powód.
- Given aplikacja `web` na pierwszym planie, when padają Back, Keyboard i Home, then strona nie zapisuje nowego `action`, a Home przenosi aplikację do `Background`.
- Given przerwa CDP, when pada Action, then log ma wpis odrzucenia, a po reconnekcie strona jej nie dostaje.
- Given strażnik literału, when ktoś doda `"Runtime.evaluate"` w innym pliku `src`, then `dotnet test` pada.
- Given `git diff <baseline_revision>`, when czytelnik go przegląda, then `InputPolicy.cs`, `PageProtocol.Parse` i pliki ticketów poza tym planem są bez zmian.

## Implementation Notes

Maszyna: UM760 (`MEDIASTATION`, `F7BSI`, `EliteMini Series`), odczyt poleceniem z `AGENTS.md` 2026-10-31.

**Odstępstwa od planu (każde wymuszone zmianą zachowania, bez zmiany zakresu).**
- `OrchestratorHomeTests.Action_other_than_home_is_ignored` nie było w Code Map, a jego wiersz `Ok` mówił, że OK na `web` nie daje komend. Wiersz zastąpiony przez `Keyboard`; OK pokrywa `OrchestratorActionTests`.
- `FakeTransport._held` to teraz kolejka: dwie wstrzymane odpowiedzi nie nadpisują się, co jest potrzebne w wierszu „Zajęty wątek strony”. Pozostałe testy `HoldMethod` przechodzą bez zmian.
- Rejestr kontroli nie dodaje globala: tablica i licznik `keydown` są właściwościami opakowania `console.info`. Licznik pomija `Alt`, bo to własne stuknięcie `Set-Front` kontroli, a `Set-Front` nie stuka, gdy okno już jest na wierzchu.
- Design Notes mówią, że domyślny enkoder daje `"`. W rzeczywistości zapisuje cudzysłów jako sekwencję ucieczki Unicode (`\` `u0022`) i taką postać ma fixture. Wykonanie go w `bundle.test.ts` potwierdza, że to poprawny literał JS.

**Decyzje w ramach planu.** `pageActionDropped` ma poziom `warn`, a `pageActionDelivered` `info`. Prefiks `id` to losowy GUID instancji hosta (w produkcie jeden host na proces). `catch (CdpException)` nie loguje treści błędu CDP, bo pochodzi z przeglądarki.

**Offline (UM760, 2026-10-31).** `npm ci`: kod 0. `dotnet build MediaStation.slnx -c Release`: 0 ostrzeżeń, 0 błędów, schematy `page-action` i `send-page-action` wyeksportowane. `dotnet test MediaStation.slnx -c Release --no-build`: 1800 przechodzi, 0 pominiętych. `npm test`: 204 przechodzą. `npm run typecheck`: kod 0. `dotnet publish src/MediaStation.App -c Release -r win-x64 --self-contained`: kod 0; `page\runtime.js` ma `config.deliverEvent` i handler `action`.

**Żywa kontrola, UM760, Edge ze strony `example.com`.** `tools/check-browserhost-action.ps1`: kod 0, `VERDICT PASS`, `apps.json` przywrócony (ten sam hash). Dowody: `%LOCALAPPDATA%\MediaStation\logs\browserhost-action-evidence-20261031-104710` (`measurements.jsonl`, `visible.png`, `minimized.png`).
- Start: `pageHello.webdriver` i `navigator.webdriver` są `false`, `__msDeliver` nie ma w `window`.
- Widoczne: `up`, `down`, `left`, `right`, `ok`, każdy po jednym wpisie strony i jednym `pageActionDelivered`. Strzałka trzymana 1030 ms: 6 `action {phase: repeat}`, 7 wpisów strony, 7 `pageActionDelivered`. `keydown` na stronie 0.
- Zminimalizowane: wystarczył pierwszy wariant, `SW_SHOWMINIMIZED`. `IsIconic: true`, `visibilityState: hidden`, pierwszy plan nadal na oknie aplikacji, wpisy strony 12 -> 13. Wariant z `SW_MINIMIZE` nie był potrzebny, więc nie został uruchomiony na żywo.
- Back, Keyboard, Home: wszystkie trzy `action` są w logu, wpisy strony 13 -> 13, `pageActionDelivered` 13 -> 13, `keydown` 0, po Home `foreground>background`.

`tools/check-browserhost-e2e.ps1`: kod 0, 5 faz, 11 pass, 0 fail, 0 skipped, raport `%LOCALAPPDATA%\MediaStation\logs\browserhost-e2e-20261031-104734\report.jsonl`. `git diff --stat <baseline_revision> -- src/MediaStation.Core/Input tools/check-browserhost-e2e.ps1`: pusto. `PageProtocol.Parse` i pliki ticketów poza tym planem bez zmian.

**Mutacje (10 z 10 oblanych, kod przywrócony).** C#: pełny `dotnet test --project tests/MediaStation.Core.Tests -c Release`. TS: `npx vitest run`.

| Mutacja | Oblane testy |
|---|---|
| Gałąź Orchestratora bez `AppType.Web` | `Native_foreground_gets_no_page_action`, `Moonlight_foreground_gets_no_page_action` |
| `Back` w mapie klawiszy | `Web_foreground_sends_nothing_for_other_actions`, `Action_other_than_home_is_ignored` |
| OK `long` przepuszczony | `Web_foreground_sends_nothing_for_other_actions` |
| `Task.Run` przed wysyłką | `Each_evaluate_is_written_before_the_port_returns_in_command_order`, `Held_reply_does_not_block_the_port_and_the_next_action_still_goes`, `Channel_closing_with_the_reply_outstanding_drops_with_send_failed_and_does_not_retry` |
| Buforowanie zamiast `noChannel` | `Cdp_outage_drops_with_no_channel_and_nothing_goes_after_reconnect` |
| `silent` usunięte | `Healthy_session_sends_one_evaluate_with_exact_params_and_logs_delivered` |
| Literał skopiowany do `BrowserHost.Renew.cs` | `Runtime_evaluate_literal_is_in_exactly_one_app_source_file_exactly_once` |
| `id` bez prefiksu | `Id_differs_between_hosts_and_between_actions_of_one_host` |
| Handler bez sprawdzenia `payload` | `runtime.test.ts`: `zły payload ...` (6 wierszy) |
| Listener bez strażnika `detail` | `runtime.test.ts`: `zdarzenie ... nic nie robi i nie rzuca` (4 wiersze) |

Test kolejności determinuje przeplot: sprawdza po każdym ze 200 wywołań portu, że wiadomość jest już w transporcie, więc `Task.Run` go oblewa.

**Niezweryfikowane żywo, zgodnie z planem.** Przerwa CDP (tylko test jednostkowy, patrz Design Notes), Netflix, TV i fizyczny pilot: należą do wpisu 7 i odbioru epiki. Wejście szło przez `keybd_event` z kodami wiersza `*` z `input.json`, więc ścieżka `source: remote` nie została tu użyta.

**Po przeglądzie.** Poprawki z przeglądu zmieniły `tools/check-browserhost-action.ps1` (`-Browser`, `webdriver` po krokach 2, 3 i 4, werdykt z klawiszy, które poszły, sprzątanie w `finally`) i komentarz w `tools/check-browserhost-reload.ps1`. Przebieg opisany wyżej dotyczy wersji sprzed tych zmian; nową wersję uruchamia na żywo koordynator, także z `-Browser chrome`.

**Weryfikacja końcowa koordynatora, po poprawkach z przeglądu (ran on UM760: `MEDIASTATION`, `F7BSI`, `EliteMini Series`, 2026-10-31, świeża publikacja).** Ta tabela zastępuje wcześniejsze liczby. `foreground.lock` nie istniał przed przebiegami.

| Polecenie | Wynik |
|---|---|
| `dotnet build MediaStation.slnx -c Release` | 0 ostrzeżeń, 0 błędów |
| `dotnet test MediaStation.slnx -c Release --no-build` | 1802 przechodzi, 0 pominiętych |
| `npm test`, `npm run typecheck` w `web/` | 208 przechodzi; kod 0 |
| `dotnet publish src/MediaStation.App -c Release -r win-x64 --self-contained` | kod 0 |
| `tools/check-browserhost-action.ps1` (Edge 156.0.4314.50) | kod 0, PASS; `browserhost-action-evidence-20261031-111140` |
| `tools/check-browserhost-action.ps1 -Browser chrome` (Chrome 156.0.8078.74) | kod 0, PASS; `browserhost-action-evidence-20261031-111157` |
| `tools/check-browserhost-e2e.ps1` | kod 0, 5 faz, 11 pass, 0 fail, 0 skipped; `browserhost-e2e-20261031-111224` |
| `git diff --stat <baseline_revision> -- src/MediaStation.Core/Input tools/check-browserhost-e2e.ps1` | pusto |

Oba przebiegi `action` dały to samo: trzymana strzałka 1030 ms to 6 `repeat`, 7 wpisów strony i 7 `pageActionDelivered`; okno zminimalizowane (`IsIconic`, `hidden`) to wpisy strony 12 -> 13; Back, Keyboard i Home to 13 -> 13; `keydown` 0, `webdriver` `false` po każdym kroku. Po przebiegach `apps.json` ma ten sam hash, nie ma `apps.json.restore-bak` ani działającego MediaStation. Dowody leżą w `%LOCALAPPDATA%\MediaStation\logs\`.

Zrzuty obejrzane. `visible.png` pokazuje stronę na całym ekranie, z dymkiem tłumaczenia Edge (`deferred`). `minimized.png` pokazuje shell, bo okno przeglądarki jest zminimalizowane, a pierwszy plan zostaje na nim, więc tryb to nadal `app`: to stan syntetyczny kontroli. Poprawek z przeglądu nie sprawdzano osobnymi mutacjami; pokrywają je testy z Triage Log.

## Plan Change Log

## Review Triage Log

### 2026-10-31 — Review pass
- verdicts: 36 findings — high 0, medium 0, low 28, false 6, maybe-false 2
- findings:
  - `[low]` `[patch]` Blind: doc `Command` w `Messages.cs:17` nie wymienia `SendPageAction` — potwierdzone; doc poprawiony.
  - `[low]` `[reject]` Blind: odpowiedź `evaluate`, która nie przychodzi, nie daje wpisu ani terminu — prawda przy zawieszonym rendererze, ale to rzadkie, wpisy kończą się przy zamknięciu kanału, a termin to nowa gałąź. Zapisane w ryzykach.
  - `[maybe-false]` `[defer]` Blind: po zastoju strony akcje wykonują się naraz — skutek dla użytkownika zależy od zastojów na Netfliksie i od drivera z wpisu 7; rozstrzyga pomiar w pozycji `deferred`, medium (unverified).
  - `[low]` `[patch]` Blind: `webdriver` sprawdzany tylko w kroku 1, a werdykt mówi „stayed false” — potwierdzone w skrypcie; asercja po krokach 2, 3 i 4.
  - `[low]` `[patch]` Blind: werdykt wymienia Keyboard także po pominięciu klawisza — potwierdzone; werdykt powstaje z klawiszy, które poszły.
  - `[low]` `[patch]` Blind: Chrome pominięty mimo pytania w memlogu — `apps.json` użytkownika ma kafelek Chrome; dodany `-Browser`, przebieg na Chrome 156.0.8078.74 przeszedł, memlog ma wynik. Netflix na Chrome zostaje niezmierzony.
  - `[maybe-false]` `[defer]` Blind: `console.info` z nazwą produktu widzą skrypty strony — wiersz wynika z macierzy intencji, a zbieranie konsoli przez Netflixa jest nieznane; pozycja `deferred`, medium (unverified), do decyzji we wpisie 7.
  - `[low]` `[patch]` Blind: nic nie pilnuje, że nazwy zdarzenia nie ma w bundlu — dodana asercja w `bundle.test.ts`.
  - `[low]` `[reject]` Blind: test kolejności nie obejmuje zajętego `_sendGate` — asynchroniczni czekający `SemaphoreSlim` są obsługiwani po kolei, a nowy nie wyprzedza ich przy zwolnieniu, więc złej kolejności tu nie wykazano; test wymagałby nowego seamu transportu.
  - `[low]` `[patch]` Blind: ogólny `catch` gubi `appId` i `key` — potwierdzone; `_log.Error` dostaje `ActionData`, a test pokrywa gałąź.
  - `[low]` `[patch]` Blind: `Stopped_session_*` przyjmuje dwa powody — `Stop` wyrejestrowuje sesję wcześniej; asercja to teraz dokładnie `noSession`. Gałąź `_stopping` w `Channel` nie ma własnego testu (ryzyka).
  - `[low]` `[patch]` Blind: wyjątek w `finally` kontroli omija przywrócenie `apps.json` — potwierdzone; sprzątanie w `try`/`catch`, przywrócenie w wewnętrznym `finally`.
  - `[low]` `[patch]` Blind: fałszywy komentarz w `check-browserhost-reload.ps1:280` bez wpisu — komentarz poprawiony.
  - `[low]` `[patch]` Blind: tekst projektu rozjechany z kodem — poprawione: wiersz „Punkt wejścia” w AD-7 i komentarz o OK w kontroli. Część o Design Notes i Change Logu tego planu to edycja planu tej budowy, więc odrzucona.
  - `[low]` `[patch]` Blind: `ACTION_KEYS` nie pilnuje brakującego klawisza — `Record<PageAction['key'], true>`, a typecheck pada przy nowym kluczu kontraktu.
  - `[low]` `[reject]` Edge: odpowiedź `evaluate`, która nie przychodzi — ten sam przypadek co wiersz Blind; rzadkie, a termin to nowa gałąź.
  - `[low]` `[patch]` Edge: `OperationCanceledException` z przerwanej wysyłki daje `browserCommandFailed` — łapane razem z `CdpException` jako `sendFailed`, z testem.
  - `[low]` `[reject]` Edge: rzucający `console.info` daje `error` — wymaga podmiany przez stronę, handler jest tymczasowy (wpis 7), a poprawka to nowy strażnik. Część o wrapperze jest w pozycji `deferred`.
  - `[low]` `[patch]` Edge: `CloseMainWindow` w `finally` — ten sam defekt co wiersz Blind; ta sama poprawka.
  - `[low]` `[reject]` Edge: ścieżka 8.3 w `StartsWith` — dotyczy tylko drugiego przejścia sprzątania, bo śledzony proces zamyka pierwsze, a poprawka to dodatkowa logika w narzędziu.
  - `[low]` `[reject]` Edge: przebieg przez północ UTC — kontrola trwa ok. 1 min, ponowne uruchomienie to rozstrzyga, a poprawka to dodatkowa logika.
  - `[low]` `[reject]` Edge: zły `input.json` daje kod 1 zamiast 2 — aplikacja i tak waliduje ten plik, kontrola kończy się głośno, a poprawka to nowy strażnik.
  - `[low]` `[patch]` Gap: `sendFailed` bez kontroli, że tekst błędu CDP nie trafia do logu — dodana asercja na `nope`.
  - `[low]` `[patch]` Gap: gałąź innego wyjątku bez testu — dodany test z `FormatException` i wpisem `browserCommandFailed`.
  - `[low]` `[patch]` Gap: komentarz w `check-browserhost-reload.ps1:280` — ta sama poprawka co wiersz Blind.
  - `[false]` `[reject]` Intent: brak `Home`, `Back`, `Keyboard` na stronie dowodzony pośrednio — `verify` przypisuje to `dotnet test`, Orchestrator to jedyna droga do strony, `PageActionKey` nie ma takich wartości, a żywa kontrola patrzy na samą stronę.
  - `[low]` `[reject]` Intent: przerwa CDP tylko na fałszywym transporcie, a `sendFailed` przy odpowiedzi w locie nie mówi, czy strona ją wykonała — `verify` wskazuje `dotnet test`, reset gniazda wymaga UAC, a różnica dotyczy tylko nazwy wpisu w logu.
  - `[low]` `[reject]` Intent: stan zminimalizowany jest syntetyczny (`SW_SHOWMINIMIZED`) — prawda, ale AD-8 nie wysyła `action` z `Background`, więc ścieżka produktu z tym stanem nie istnieje, a `verify` wymaga logu strony w tym stanie. `pause` w `hidden` buduje wpis 17. Zapisane w ryzykach.
  - `[low]` `[reject]` Intent: log strony widać tylko przez narzędzie kontroli — ticket prosi o logujący handler, a trwały zapis po stronie hosta to `pageActionDelivered`.
  - `[false]` `[reject]` Intent: „z pilota” bez ścieżki `remote` — `AGENTS.md` przypisuje fizyczne wejście odbiorowi epiki, a gałąź Orchestratora celowo nie patrzy na `source` (AD-8).
  - `[false]` `[reject]` Intent: całość sprawdza tylko niezatwierdzony dowód — skrypt kontroli jest w tym diffie, a wyniki są w tym planie; test kolejności to wiersz Blind wyżej.
  - `[low]` `[reject]` Intent: AD przepisane w tej samej zmianie, z `deliverEvent` — wyrażenie i nazwa zdarzenia są bez zmian, dochodzi tylko droga nazwy do bundla, zapisana w memlogu.
  - `[false]` `[reject]` Intent: brak obsługi starego `id` — `verify` wpisu 12 w `tickets.toml:142` obejmuje odpowiedź ze starym `id`, a `action` nie ma odpowiedzi.
  - `[false]` `[reject]` Intent: strażnik ostrzejszy niż ticket — AD-1 mówi o jednym wyrażeniu w jednym pliku, więc złego skutku nie ma.
  - `[low]` `[patch]` Intent: `ACTION_KEYS` trzymane ręcznie — ta sama poprawka co wiersz Blind.
  - `[false]` `[reject]` Intent: zmieniony wiersz `Action_other_than_home_is_ignored` — wynika wprost z zamierzonej zmiany OK i jest zapisany w planie.

## Design Notes

**`BrowserHost.Transport.cs`.** Metoda portu woła `_ = DeliverActionAsync(command)` w `try`, bez `Task.Run`, więc wysyłka startuje na wątku pętli w kolejności komend.

```csharp
private async Task DeliverActionAsync(SendPageAction command)
{
    // sesja z _sessions pod _gate; brak => Drop("noSession"); session.Channel null => Drop("noChannel")
    var id = $"{_messagePrefix}-{Interlocked.Increment(ref _messageSeq)}";
    var json = PageProtocol.InboundEnvelope(PageProtocol.ActionType, id, new PageAction(command.Key));
    try
    {
        var reply = await cdp.SendAsync("Runtime.evaluate", new Dictionary<string, object?>
        {
            ["expression"] = DeliverExpression(json), ["returnByValue"] = true, ["silent"] = true,
        }).ConfigureAwait(false);
        // ReadResult: exceptionDetails => exception; result.value null => noRuntime; znany string => on; inaczej unexpected
    }
    catch (CdpException) { /* sendFailed */ }
    catch (Exception ex) when (ex is not OutOfMemoryException) { /* _log.Error, bez wyjątku przez port */ }
}
```

`DeliverExpression` to tekst z AD-7 z `JsonSerializer.Serialize(json)` jako literałem stringu. Domyślny enkoder daje `"`, a to poprawny literał JS. Dlatego fixture ma właśnie tę postać.

**Handler wpisu 6 loguje na stronie, przez `console.info`.** Ticket mówi o logującym handlerze, a AD-7 nie ma komunikatu page → host dla logu. Wpis 7 przekaże `action` driverowi, a dowodem po stronie hosta jest `pageActionDelivered` (wynik `handled`).

**Żywa kontrola `tools/check-browserhost-action.ps1`.** Kopia instalacji, kafelek `browserhost-check` na `browserhost-sample`, port 9237, profil usuwany przed i po, harness wyłączony. Windows PowerShell, bez elewacji. Jest ściśle osobna od produktu: krótkie połączenia CDP z `Runtime.evaluate`, bez `Runtime.enable`, a `runtime.js` kopii nie jest zmieniany.

1. Start przez OK na kafelku, `pageHello {webdriver: false}`. Evaluate instaluje rejestr na tej stronie: owija `console.info` do tablicy i zlicza `keydown`. Sprawdza `navigator.webdriver === false` i `'__msDeliver' in window === false`.
2. Widoczne (`visibilityState: visible`): `up`, `down`, `left`, `right`, `ok` kodami z `input.json` użytkownika. Każdy daje jeden wpis `[MediaStation] action <key>` i jeden `pageActionDelivered`. Potem trzymana strzałka dłużej niż `repeatDelayMs`: `action {phase: repeat}` w logu i odpowiednio więcej wpisów. `keydown` na stronie zostaje 0.
3. Zminimalizowane: `ShowWindow(hwnd, 2)` (`SW_SHOWMINIMIZED`, okno zostaje aktywne), `IsIconic`, `visibilityState: hidden`, strzałka, nowy wpis. Gdy Windows odda pierwszy plan innemu oknu, naciśnięcie idzie natychmiast po `SW_MINIMIZE`, w oknie `foregroundSettleMs`, kiedy tryb jest jeszcze `app`, o ile pierwszy plan jest wtedy zarządzany. Gdy żaden wariant nie daje `action`, kod 2 z powodem, a transport w tym stanie ma tylko dowód sondy spike'a.
4. Przywrócone okno: `Back`, `Keyboard` (jeśli `input.json` ma klawisz), `Home`. Wpisy `action` w logu są, nowych wpisów strony i `pageActionDelivered` brak. Po Home `foreground>background`.

Dowody: `logs\browserhost-action-evidence-<ts>` (`measurements.jsonl`, zrzuty po krokach 2 i 3). Przerwa CDP nie ma kroku żywego: wybudzenie pokazuje shell, więc Action nie idzie wtedy do strony, a reset gniazda wymaga UAC. Pokrywa ją test jednostkowy.

**R10, „odpowiedź ze starym `id`”.** `action` nie ma odpowiedzi. Stronę pokrywa `bridge.test.ts` (`latestIdByType`), a host odrzuca dziś każdą kopertę poza `hello`; przyjęcie odpowiedzi budują wpisy `back` i `pause`.

## Verification

Ran on UM760 (`MEDIASTATION`, `F7BSI`, `EliteMini Series`), zidentyfikowane 2026-10-31. `web/node_modules` i `publish` nie istnieją w tym worktree.

**Commands:**
- `npm ci` w `web/` -- kod 0.
- `dotnet build MediaStation.slnx -c Release` -- 0 ostrzeżeń, 0 błędów; eksport schematów daje `page-action` i `send-page-action`.
- `dotnet test MediaStation.slnx -c Release --no-build` -- wszystko przechodzi, 0 pominiętych.
- `npm test` i `npm run typecheck` w `web/` -- kod 0.
- `dotnet publish src/MediaStation.App -c Release -r win-x64 --self-contained` -- kod 0, `page\runtime.js` ma `__msDeliver` przez config i handler `action`.
- `powershell -NoProfile -ExecutionPolicy Bypass -File tools/check-browserhost-action.ps1` -- kod 0, albo 2 z powodem w planie.
- `powershell -NoProfile -ExecutionPolicy Bypass -File tools/check-browserhost-e2e.ps1` -- kod 0: dotychczasowa ścieżka bez regresji, bo `BuildInitScript` się zmienił.
- `git diff --stat <baseline_revision> -- src/MediaStation.Core/Input tools/check-browserhost-e2e.ps1` -- pusto.

**Mutacje (każda ma oblać właściwy test, kod przywrócony):** gałąź Orchestratora bez warunku `AppType.Web`; `Back` dodany do mapy klawiszy; OK `long` przepuszczony; `Task.Run` przed wysyłką (test kolejności, o ile determinuje przeplot, inaczej zapisać w notatkach); buforowanie zamiast `noChannel`; `silent` usunięte; literał `"Runtime.evaluate"` skopiowany do innego pliku `src`; `id` bez prefiksu; handler bez sprawdzenia `payload`; listener bez strażnika `detail`.

**Manual checks (if no CLI):**
- Zrzuty i `measurements.jsonl` z żywej kontroli, ścieżki w Implementation Notes. TV i fizyczny pilot sprawdza odbiór epiki. Netflix nie jest wymagany: powtórka z sesją i ruch fokusu należą do wpisu 7.

## Auto Run Result

Status: built. Maszyna: UM760 (`MEDIASTATION`, `F7BSI`, `EliteMini Series`). Ticket nie jest oznaczony jako `done`: robi to orkiestrator.

**Podsumowanie.** W `app` + `web` strzałki (`press`, `repeat`) i OK (`press`) idą jako fire-and-forget `SendPageAction` do BrowserHost, a ten dostarcza `action` jednym `Runtime.evaluate` do logującego handlera PageRuntime. `Home`, `Back` i `Keyboard` tą drogą nie idą. Akcja w przerwie CDP daje `pageActionDropped` i nie jest buforowana. Literał `"Runtime.evaluate"` jest w `src` w jednym pliku.

**Pliki:**
- `src/MediaStation.App/Hosts/Browser/BrowserHost.Transport.cs` -- nowy transport: wyrażenie, `id`, wynik dostarczenia, wpisy w logu.
- `src/MediaStation.App/Hosts/Browser/BrowserHost.Session.cs`, `BrowserHost.cs`, `BrowserHost.Launch.cs`, `BrowserLaunch.cs` -- `Channel`, opis klasy, `deliverEvent` w configu skryptu.
- `src/MediaStation.App/Hosts/MissingHostPort.cs`, `Hosts/DevHarness/DevHarnessHostPort.cs` -- `SendAction` milczy jak `Renew`.
- `src/MediaStation.App/Orchestrator/CommandRouter.cs` -- kieruje `SendPageAction` do hosta.
- `src/MediaStation.Core/Contracts/PageMessages.cs`, `AppCommands.cs`, `MessageTypes.cs`, `ContractJson.cs`, `Messages.cs` -- rekordy, koperta, eksport schematów, doc `Command`.
- `src/MediaStation.Core/Orchestrator/Orchestrator.Home.cs` -- gałąź `app` + `web`.
- `src/MediaStation.Core/Ports/Ports.cs` -- `IAppHostPort.SendAction`.
- `web/page/runtime/runtime.ts`, `bridge.ts` -- listener `deliverEvent`, handler `action`, nagłówek mostu.
- `web/page/runtime/runtime.test.ts`, `bundle.test.ts` -- handler, listener, bundle z wyrażeniem hosta.
- `tests/MediaStation.Core.Tests/BrowserHostTests.Transport.cs` -- nowe testy transportu.
- `tests/MediaStation.Core.Tests/BrowserHostTests.{Cdp,Launch,Support}.cs`, `CommandRouterTests.cs`, `CoreMessageContractTests.cs`, `MissingHostPortTests.cs`, `OrchestratorActionTests.cs`, `OrchestratorHomeTests.cs`, `OrchestratorLoopTests.cs`, `MediaStation.Core.Tests.csproj` -- strażnik, config, fałszywki, kontrakty, gałąź Orchestratora, link pliku.
- `tools/check-browserhost-action.ps1` -- nowa żywa kontrola, z `-Browser`.
- `tools/fixtures/page-deliver-expression.txt` -- wyrażenie wspólne dla testów C# i TS.
- `tools/check-browserhost-reload.ps1` -- poprawiony komentarz.
- `architecture-mediastation/architecture-mediastation.md`, `.memlog.md` -- AD-1, AD-7, AD-8, decyzje i wynik na Chrome.

**Wyniki przeglądu.** 36 zgłoszeń: 0 high, 0 medium, 28 low, 6 false, 2 maybe-false.

- Poprawione: 17 wierszy, po grupowaniu 12 wpisów `low`, opisane w Triage Log.
- Odroczone: 2 pozycje medium (unverified), czyli akcje po zastoju strony i `console.info` widoczne dla strony. Trzecia pozycja, low, to dymek tłumaczenia ze zrzutu, spoza soczewek.
- Odrzucone jako `low` (11):
  - odpowiedź `evaluate`, która nie przychodzi (2 wiersze): rzadkie, a termin to nowa gałąź;
  - zajęty `_sendGate`: złej kolejności nie wykazano;
  - rzucający `console.info`: wymaga podmiany przez stronę, handler jest tymczasowy;
  - ścieżka 8.3, północ UTC i zły `input.json`: rzadkie przypadki narzędzia, poprawka to nowa logika;
  - przerwa CDP bez przebiegu żywego: `verify` wskazuje `dotnet test`, a reset wymaga UAC;
  - stan zminimalizowany syntetyczny: AD-8 nie wysyła `action` z `Background`;
  - log strony widoczny tylko przez narzędzie: tego chce ticket, a host ma `pageActionDelivered`;
  - `deliverEvent` w AD: wyrażenie i nazwa bez zmian.
- Odrzucone jako `false` (6): dowód braku `Home`, `Back`, `Keyboard`; ścieżka `remote`; „niezatwierdzony dowód”; stary `id` (wpis 12); ostrzejszy strażnik; zmieniony wiersz testu Home.

**Follow-up review: nie.** Pierwszy przegląd poprawił 0 high i 0 medium, 12 wpisów low.

**Weryfikacja.** Tabela końcowa w Implementation Notes: build 0/0, 1802 testy .NET, 208 testów `web`, typecheck, publikacja, żywa kontrola `action` na Edge i Chrome, e2e 11/11. Audyt macierzy: każdy wiersz ma test, który się wykonał i przeszedł.

**Ryzyka, które zostają:**
- Netflix, TV i fizyczny pilot nie były częścią tej kontroli: strona to `example.com`, wejście to `keybd_event`. Sprawdza to wpis 7 i odbiór epiki.
- Przerwa CDP ma tylko test na fałszywym transporcie.
- Stan zminimalizowany to `SW_SHOWMINIMIZED`, z pierwszym planem na oknie aplikacji. Wariant zapasowy z `SW_MINIMIZE` w skrypcie nigdy się nie wykonał.
- Zawieszony renderer: akcja nie ma wpisu do zamknięcia kanału, a oczekujące odpowiedzi rosną z każdym naciśnięciem.
- Gałąź `_stopping` w `Session.Channel` nie ma własnego testu.
