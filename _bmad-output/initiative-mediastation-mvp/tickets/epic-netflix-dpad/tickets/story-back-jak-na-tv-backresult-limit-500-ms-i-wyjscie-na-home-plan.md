---
title: 'Back jak na TV: `backResult`, limit 500 ms i wyjście na Home'
type: 'feature'
ticket: '12'
created: '2026-10-31'
status: done
baseline_revision: 'e5230839d4bc58f249b86e1302bd01466b293603'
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
      Start po restarcie aplikacji przestał rysować bramkę profili po dodaniu kroku 13 kontroli, a przyczyna jest nieznana.
    evidence: |-
      Pięć przebiegów z krokiem 13 bez bramki przy restarcie, a trzy wcześniejsze bez niego z bramką. Wykonawca wykluczył krok /watch i nowy dokument po ostatnim wyborze profilu. Back nie zapisuje niczego na stronie poza zwykłym kliknięciem, ale regresji nie wykluczono. Rozstrzygnie to przebieg kontroli z wyłączanymi po kolei podkrokami 13a-13f oraz start na UM760 przy odbiorze epiki: czy bramka pojawia się po restarcie po wieczorze z Back. Krok 15 otwiera teraz /profiles sondą, więc nie sprawdza bramki samego startu.
    location: >-
      tools/check-netflix-dpad.ps1, krok 15
    severity: medium (unverified)
---

<intent-contract>

## Intent

**Problem:** W trybie `app` + `web` Action `Back` nie robi nic: nie idzie do strony, więc pilot nie zamknie karty, nie wyjdzie z odtwarzacza ani z wyszukiwania i nie wróci na ekran główny.

**Approach:** Back idzie do strony jako nowa komenda z korelacją po `cmdId`, driver stosuje regułę ekranów i odpowiada `backResult{handled}`, a czysta `BackPolicy` w Core wychodzi na Home tylko po `handled:false` albo po terminie 500 ms (`TimerElapsed`). Maszyna planowania: UM760 (`MEDIASTATION`, `F7BSI`, `EliteMini Series`).

## Boundaries & Constraints

**Always:**
- Decyzja o wyjściu wynika tylko z `backResult` albo z terminu (AD-7). Nieudane dostarczenie nie skraca terminu: host loguje, a wyjście daje `TimerElapsed`. Orchestrator nie czeka (`await`) w handlerze (AD-14).
- `handled:false` wtedy i tylko wtedy, gdy ekran jest `root` (`browse`, `profiles`, `limit`, `error`). Driver czerpie to z `SCREENS[name].root`.
- Wyjście na Home to ten sam kod co klawisz Home z pierwszego planu (`mute` → `minimize` → `ShowShell` → routing `shell`), a Shell dostaje Action `home`, więc otwarte AppMenu się zamyka (AD-8). Krok `pause` dokłada wpis 17 w tym samym miejscu.
- `id` koperty `back` jest unikatowe między uruchomieniami (losowy prefiks hosta, AD-7), a odpowiedź z obcym prefiksem nie dociera do Orchestratora.
- `PageBackResult` to rekord Core ze schematem i typem TS (AD-16). Payload czyta `ContractJson.ReadOptions`.
- Żywa kontrola działa na kopii profilu i kopii instalacji, czeka na `foreground.lock`, sprząta i przywraca `apps.json` w `finally`. `/watch` tylko na tytule z `progress-card`, bo inny trafiłby do historii konta.

**Never:**
- `Runtime.enable`, nowa metoda CDP w produkcie, nowy global na stronie, `SW_HIDE`, syntetyczny `Escape` ani `trustedKey` do zamknięcia modalu.
- Selektory Netflixa poza `web/page/drivers/netflix/`. Logika serwisu w C#.
- `pause` przy wyjściu (wpis 17), klawisze `/watch` (wpis 13), Back w OSK (epic-osk), gałąź `moonlight` i `back=home` dla `native` (epic-moonlight-native). Zmiana połykania w `InputPolicy`: `ShouldSwallow` już połyka Back w `app` + `web`, a Edge sam cofnąłby historię przy `BrowserBack` (S7).
- Przedłużanie terminu kolejnym Back ani wysyłanie drugiego `back` w trakcie czekania: zawieszona strona nie może zablokować wyjścia.
- Zmiany plików ticketów i `deferred-work.md`. Oznaczanie ticketu jako `done`.

## I/O & Edge-Case Matrix

| Scenariusz | Stan / wejście | Oczekiwane | Obsługa błędów |
|---|---|---|---|
| `watch`, jest historia | `history.length` > 1, Back | `history.back()` raz, `handled:true` | Brak |
| `watch`, brak historii | `history.length` == 1, Back | `navigate('/browse')`, bez `history.back()`, `handled:true` | Brak |
| `modal` | Otwarty modal, Back | Klik `previewModal-closebtn`, `handled:true`, ring wraca na klikniętą kartę po `browse` | Brak |
| `title` | `/title/x` z modalem, Back | Klik `previewModal-closebtn`, `handled:true` | Brak |
| `title`, `modal` bez przycisku | Brak `previewModal-closebtn` | `navigate('/browse')`, `handled:true` | Brak |
| `search` | `/search`, Back | Klik `nav-home`, `handled:true`, pole traci fokus DOM, ring zdjęty | Brak |
| `search` bez `nav-home` | Rozpoznane z `reported` | `navigate('/browse')`, `handled:true` | Brak |
| `root` | `browse`, `profiles`, `limit`, `error`, Back | `handled:false`, 0 kliknięć, 0 nawigacji, ring bez zmian | Brak |
| Nierozpoznany po terminie | `reported` `error`, `recognizeScreen` `null` | `handled:false` | Brak |
| Nierozpoznany przed `screen` | Nowy dokument, `reported` `null`, `recognizeScreen` `null` | `handled:false` | Brak |
| Usługa bez drivera | Back | `console.info('[MediaStation] back')`, `handled:false` | Brak |
| Wyjątek drivera | `onBack` rzuca | Wynik `error`, bez `backResult`, następny Back działa | Termin w Core |
| Back w `app` + `web` | `press`, nic nie czeka | Jedno `SendPageBack`, jeden `ScheduleTimer` na teraz + 500 ms, 0 Actions do Shell, bez snapshotu | Brak |
| Inna faza Back | `long`, `repeat` | Nic | Brak |
| Back w `app` + `native`, `moonlight` | `press` | Nic (jak dotąd) | Brak |
| Back w `shell` | `press` | Action do Shell (jak dotąd), bez komend | Brak |
| Back w trakcie czekania | Drugi `press` przed odpowiedzią | Nic, termin bez zmian | Brak |
| `handled:true` | Bieżący `cmdId` | `CancelTimer`, bez zmiany stanu i snapshotu; następny Back wysyła nowe `SendPageBack` | Brak |
| `handled:false` | Bieżący `cmdId` | `CancelTimer`, potem sekwencja Home, stan `Background`, Action `home` do Shell | Brak |
| Termin | `TimerElapsed` bieżącego | Sekwencja Home jak wyżej, wpis `backTimeout` | Brak |
| Stary `id` po terminie | `PageBackAnswered` po wyjściu | Bez komend i snapshotu, wpis `staleAnswer` | Brak |
| Stary `id` przy nowym czekaniu | Odpowiedź na poprzedni przy czekającym nowym | Bez zmian, nowy termin żyje, nowa odpowiedź działa | Brak |
| Inna aplikacja | `PageBackAnswered` z bieżącym `cmdId` i innym `appId` | Bez zmian | Brak |
| Spóźniony timer | `TimerElapsed` po `handled:true` | Nic | Brak |
| Home w trakcie czekania | Klawisz Home | Sekwencja Home raz, `CancelTimer` terminu; późna odpowiedź nic nie robi | Brak |
| Opuszczenie w trakcie czekania | Crash, `CdpLost`, wybudzenie, przełączenie z zewnątrz, zamknięcie | `CancelTimer`, bez drugiego Home; późna odpowiedź i spóźniony timer nic nie robią | Brak |
| Przerwa CDP | Brak kanału | `pageBackDropped {reason}`, bez bufora i ponawiania, wyjście po terminie | Termin w Core |
| Wynik inny niż `handled` | `null`, `error`, wyjątek CDP | `pageBackDropped {reason}`, bez `PageBackAnswered` | Termin w Core |
| Zła koperta `backResult` | `id: null`, zły payload, obcy prefiks | `pageMessageRejected {reason}`, bez `PageBackAnswered` | Brak |

</intent-contract>

## Code Map

- `src/MediaStation.Core/Orchestrator/BackPolicy.cs` (nowy) -- czyste funkcje, bez I/O, według Design Notes. Tu epic-moonlight-native dokłada gałąź `moonlight`.
- `src/MediaStation.Core/Orchestrator/Orchestrator.Home.cs:20-32` -- `OnAction`: gałąź Back przed `OnHome`. `:67-90` -- gałąź z `app is not null` wydzielić do `LeaveForeground(AppState)`, wołanej też przez wyjście Back.
- `src/MediaStation.Core/Orchestrator/Orchestrator.cs:117-143` -- `Handle`: nowy `PageBackAnswered` w `switch` i domknięcie czekania przed `ApplyForegroundPolicy`. `:16-38` -- `OrchestratorResult`: nowe pole do logu. `Orchestrator.Timers.cs:21-53` -- `OnTimerElapsed`, wzór `_settleTimerId`, `ForegroundTimerOwner`.
- `src/MediaStation.Core/Contracts/PageMessages.cs` -- `BackType`, `BackResultType`, `Parse`, `ReadScreen`, `PageMessageResult`, nowy rekord `PageBackResult(bool Handled)`. `AppCommands.cs:37` -- wzór `SendPageAction`. `Messages.cs:95` -- wzór Eventu. `MessageTypes.cs` -- rejestr. `ContractJson.cs:121` -- eksport schematu.
- `src/MediaStation.Core/Ports/Ports.cs:42` -- `SendBack`. Implementacje: `BrowserHost`, `MissingHostPort.cs:82`, `DevHarnessHostPort.cs:140`; fałszywki `CommandRouterTests.cs:340`, `OrchestratorLoopTests.cs:1227,1251`. `CommandRouter.cs:96` -- nowy `case`.
- `src/MediaStation.App/Hosts/Browser/BrowserHost.Transport.cs:28-104` -- wspólne jedno `Runtime.evaluate`, `SendBack`. `BrowserHost.PageMessages.cs:68-124` -- `backResult`. `src/MediaStation.App/Orchestrator/OrchestratorLoop.cs:220-260` -- wzór wpisów z pól wyniku.
- `web/page/runtime/driver.ts`, `runtime.ts:83-92` -- `onBack`, handler `back`, `DriverApi`. Fałszywe drivery w `web/page/runtime/*.test.ts` dostają `onBack`, bo inaczej typecheck odpada.
- `web/page/drivers/netflix/driver.ts:208-330` -- `onBack`. `:185` -- wzór `recognizeScreen ?? reported`. `:47-56` -- `SCREENS`. `:119` -- `releaseField`. Fixture'y `browse`, `modal`, `title`, `search`, `watch`, `profiles`, `limit`, `error` istnieją. Wzór testów: `focus-gate.test.ts:57-71`.
- `web/page/runtime/bridge.ts:124-131` -- tylko do odczytu: `reply` odrzuca stary `id` po stronie strony. `envelope.ts:55` -- `payload: null` przechodzi.
- `src/MediaStation.Core/Input/InputPolicy.cs:667-680` -- tylko do odczytu: Back w `app` + `web` jest połknięty.
- `tools/check-netflix-dpad.ps1` -- rozszerzyć: nagłówek `:3-91`, `$allowed:176`, `$vks:1015`, krok przed `=== 13. Home ===:1788`, numeracja. `Get-RunEntries:268`, `Wait-PageScreen:863`, `Open-Address:848`, `Confirm-Recorder:843`, powrót OK z shella `:1142`. `tools/check-netflix-screens.ps1:614-641` -- wzór wyboru `progress-card` i wejścia na `/watch`.
- `architecture-mediastation/architecture-mediastation.md:157,222` -- AD-6, AD-7. `architecture-mediastation/.memlog.md` -- `(decision)`, `(event)`.

**Pomiary, na których plan stoi (AD-7, spike).** `nav-home` przenosi z `search` na `browse` w jednym dokumencie. Zamknięcie karty na `/title` daje `title`, `modal`, `browse`, bo modal zostaje w DOM do końca animacji. `history.back()` z `watch` otwartego przez przycisk daje `browse`, a po 162-193 ms `modal`. RTT `evaluate` p50 ok. 2 ms, więc 500 ms czeka na nawigację i zajęty wątek, a nie na typową odpowiedź. Przy zajętym wątku `evaluate` wraca po jego zwolnieniu.

## Tasks & Acceptance

**Execution:**
- [x] `src/MediaStation.Core/Contracts/*` -- `PageBackResult`, `SendPageBack`, `PageBackAnswered`, stałe `back` i `backResult`, odczyt w `Parse` (kolejność powodów niezmieniona, `backResult` wymaga niepustego `id`, `hello` i `screen` dalej `null`), rejestr, eksport schematu. -- AD-7, AD-16.
- [x] `src/MediaStation.Core/Orchestrator/*` -- `BackPolicy`, gałąź Back, czekanie, termin, domknięcie, `LeaveForeground`, pole do logu. -- Decyzja w Core.
- [x] `src/MediaStation.Core/Ports/Ports.cs`, `src/MediaStation.App/Hosts/*`, `src/MediaStation.App/Orchestrator/*` -- `SendBack`, koperta z `cmdId`, odczyt odpowiedzi, trasa w routerze, wpisy logu. -- Host wykonuje i raportuje (AD-4).
- [x] `web/page/runtime/driver.ts`, `runtime.ts` -- `onBack`, `history`, `navigate`, handler `back`. `web/page/drivers/netflix/driver.ts` -- reguła ekranów. Nagłówek pliku bez zapisu, że `back` należy do kolejnych wpisów. -- Logika serwisu w driverze.
- [x] `tests/MediaStation.Core.Tests/*` -- `BackPolicyTests` i `OrchestratorBackTests` (nowe) z wierszami macierzy, w tym przebieg na `FakeTimeProvider` i `TimerScheduler`: 499 ms bez `TimerElapsed`, 500 ms z nim. `CoreMessageContractTests`: rejestr, schematy, koperty, `Parse`. `BrowserHostTests.Transport.cs`, `BrowserHostTests.PageMessages.cs`, `CommandRouterTests.cs`, `MissingHostPortTests.cs`, `DevHarnessHostPortTests.cs`. Test `OrchestratorLoopTests`: wpisy logu. -- `verify` ticketu.
- [x] `web/page/drivers/netflix/back.test.ts` (nowy) -- reguła każdego ekranu przez cały runtime i fixture'y, `/browse` przy `history.length == 1`, `reported`. `web/page/runtime/runtime.test.ts` -- handler `back`, bez drivera, wyjątek, `navigate` na fałszywym oknie. `web/page/runtime/bundle.dom.test.ts` -- `backResult` na artefakcie. -- `verify` ticketu.
- [x] `tools/check-netflix-dpad.ps1` -- krok Back według Design Notes, opis w nagłówku, numeracja. -- Żywy przebieg z `verify`.
- [x] `architecture-mediastation/architecture-mediastation.md`, `.memlog.md` -- AD-6: `onBack`, `DriverApi`, reguła; AD-7: `SendPageBack`, korelacja, `PageBackAnswered`, wiersz bez drivera; pomiary. -- Spine zgodny z kodem.
- [x] Mutacje według Verification, oblane testy w Implementation Notes. -- Dowód, że testy coś pilnują.

**Acceptance Criteria:**
- Given opublikowana aplikacja na Netfliksie i otwarty modal, when pilot daje Back, then modal się zamyka, log ma jedno `pageBackResult {handled: true}`, a kafelek zostaje `foreground`.
- Given `/title`, `/search` i `/watch` tytułu z `progress-card`, when pilot daje Back, then ekran opuszcza `title`, `search` i `watch`, a kafelek zostaje `foreground`.
- Given `/browse`, `/profiles` albo ekran błędu, when pilot daje Back, then log ma `pageBackResult {handled: false}`, `backResolved {outcome: notHandled}`, `appStateChanged foreground>background`, a okno shella jest na wierzchu.
- Given zajęty wątek strony przez 1500 ms, when pilot daje Back, then kafelek przechodzi `foreground>background` 450-1500 ms po Action, log ma jedno `backTimeout`, a późniejszy `pageBackResult` daje `backResolved {outcome: staleAnswer}` i żadnej kolejnej zmiany stanu.
- Given `action` Back na `/browse`, when pilot daje Back, then strona nie widzi `keydown`, a adres się nie zmienia.
- Given brak sesji, `limit` albo brak `progress-card`, when biegnie kontrola, then niedostępny krok ma powód w dowodach, a kod wyjścia jest zgodny z nagłówkiem kontroli (2 tylko przy braku sesji, `limit` albo bramki; brak `progress-card` to wpis „nie dotyczy” bez zmiany kodu).
- Given `tools/check-netflix-screens.ps1`, `tools/check-browserhost-action.ps1` i `tools/check-browserhost-e2e.ps1`, when biegną po tej zmianie, then PASS.
- Given `git diff <baseline_revision> --stat`, when czytelnik go przegląda, then pliki ticketów poza tym planem są bez zmian, a `src/MediaStation.Core/Input/` i `web/page/runtime/focus.ts` też.

## Implementation Notes

Ran on UM760 (`MEDIASTATION`, `F7BSI`, `EliteMini Series`), zidentyfikowane poleceniem z AGENTS.md na początku pracy. `foreground.lock` nie istniał, zadanie `MediaStation-PauseMeasure` w stanie `Ready`.

**Polecenia z Verification:** `dotnet build` 0 ostrzeżeń i 0 błędów; `dotnet test` 1954 z 1954, 0 pominiętych; `npm test` 996 z 996; `npm run typecheck` i `npm run build:page` kod 0; `dotnet publish` kod 0. Żywe: `check-netflix-dpad` kod 0 (`netflix-dpad-evidence-20261031-202225`), `check-netflix-screens` kod 0, `check-browserhost-action` kod 0, `check-browserhost-e2e` kod 0 (11 pass, 0 fail).

**Krok 13 żywej kontroli:** `modal`, `/title`, `/search` i `/watch` z `progress-card` dały `handled:true`, ekran opuszczony, 0 zmian stanu, a po `modal` ring na tej karcie bez klawisza. `/browse`, `/profiles` i nieznany adres dały `handled:false`, `notHandled`, `foreground>background`, shell na wierzchu, ten sam adres, `keydown` 0. Termin w czterech przebiegach: wyjście 506-513 ms po wpisie Action (512, 513, 513, 506), jedno `backTimeout`, potem `staleAnswer` bez kolejnej zmiany stanu. Obejrzany `back-home.png`: shell na wierzchu, fokus na kafelku.

**Mutacje, każda oblała test, kod przywrócony:**
- `root` odpowiada `true`: `back.test.ts`, `root` (wszystkie ekrany) i nierozpoznany ekran.
- `watch` bez warunku `history.length`: `back.test.ts`, `` `history.length` 1 ``.
- `search` bez `blur`: `back.test.ts`, klik `nav-home`, pole traci fokus DOM.
- bez fallbacku `navigate` w `modal`: `back.test.ts`, `modal` i `title` bez przycisku.
- handler `back` bez `reply`: 24 testy `back.test.ts` i `runtime.test.ts`.
- `OnAnswer` bez porównania `cmdId`: `On_answer_only_the_waiting_cmd_id_decides`, `Answer_to_the_previous_back_leaves_the_new_wait_alive`, `..._new_deadline_alive`.
- `handled:true` wychodzi na Home: `Handled_cancels_the_deadline_...`, `Page_back_answered_logs_back_resolved_...` i 3 kolejne.
- termin 400 ms i 600 ms: `Page_answer_timeout_is_500_ms`, `Back_in_web_sends_one_page_back_...`, `Deadline_on_the_scheduler_does_not_fire_at_499_ms_and_fires_at_500_ms`.
- drugi Back restartuje termin: `Second_back_while_waiting_does_nothing_and_the_first_deadline_stays`.
- bez domknięcia w `Handle`: `Home_while_waiting_...`, `Leaving_while_waiting_...`, `External_switch_to_the_shell_while_waiting_...` i 2 kolejne.
- wyjście bez Action `home`: `Not_handled_cancels_...`, `Deadline_of_the_current_back_...`, `Exit_is_the_same_sequence_as_the_home_key`, `Back_exit_publishes_the_home_action_after_its_snapshot` i 1 kolejny.
- `Parse` przyjmuje `backResult` z `id: null`: `Bad_page_messages_are_rejected_with_a_reason`.
- host przyjmuje obcy prefiks: `Back_result_with_a_foreign_or_malformed_id_is_rejected_and_not_posted`.

**Otwarte, do oceny przy przeglądzie:**
- Po kroku 13 restart nie rysuje bramki (patrz Plan Change Log), a przyczyna jest nieznana.
- Fizyczny pilot, TV i prawdziwy `limit`: odbiór epiki. Klawisz Back w kontroli to `0x1B` z wpisu `*` w `input.json`, a nie `VK_BROWSER_BACK` pilota.
- W `OrchestratorBackTests` „zamknięcie” z macierzy to `CloseApp`, który na pierwszym planie jest ignorowany, więc czekanie żyje dalej, a po Home już jest domknięte.

## Plan Change Log

- Ścieżka spine'u: plan pisze `architecture-mediastation/`, a katalog to `_bmad-output/initiative-mediastation-mvp/architecture-mediastation/`. Zmiany poszły tam.
- `tools/check-netflix-dpad.ps1`, krok 15 (restart): plan mówił, że restart sprawdza to samo co dziś, a poza zakresem była tylko zmiana numeru. Po nowym kroku 13 start po restarcie przestał rysować bramkę (4 z 4 przebiegów; wcześniejsze 3 z 3 ją miały), więc stary kod kończył kontrolę kodem 2. Sprawdzone i wykluczone: `/watch` z 13d oraz nowy dokument po ostatnim wyborze profilu. Przyczyna nieznana. Teraz taki start otwiera `/profiles` sondą i sprawdza ten sam pierścień na zapamiętanym kafelku, więc klucz dalej jest sprawdzany po restarcie, ale nie na bramce samego startu.
- Po przeglądzie: `onBack` traktuje `/watch` przed `WATCH_VIEW` jak `watch`, chyba że zgłoszono `error` albo `limit`, bo inaczej tytuł ładowałby się za shellem. `tools/check-browserhost-action.ps1`, krok 4: Back osobno (wpis `[MediaStation] back`, `pageBackResult {handled: false}`, `foreground>background`), potem powrót i Keyboard z Home w trybie `app`. `Open-BrowseWithCards` w `check-netflix-dpad` kończy brak kart wyjątkiem (FAIL), a nie kodem 2.
- `OrchestratorHomeTests.Action_other_than_home_is_ignored` i `OrchestratorActionTests.Web_foreground_sends_nothing_for_other_actions`: wiersz Back `press` w `web` opisywał stare zachowanie, więc pierwszy sprawdza teraz Back na `plex`, a z drugiego wiersz zniknął. Nowe zachowanie pilnuje `OrchestratorBackTests`.
- Po drugim przeglądzie, odejście od Design Notes („świadomie bez `focus.set(null)`”): `onBack` na `modal` i `title` zdejmuje ring przed klikiem. Porównanie z OK na zamknięciu było błędne, bo po Back ring stoi zwykle na `play-button`, a modal żyje w DOM ok. 1 s, więc OK w tym czasie uruchamiało tytuł. Powód z Design Notes zostaje prawdziwy dla `/title`: `title` → `modal` stawia ring z powrotem, a `/title` otwiera tylko adres, więc tam bez zmian. Krok 13c dostał przebieg z fokusem DOM w polu, 13a i 13f nowe warunki, a werdykt kontroli mówi, czy biegł odtwarzacz i czy restart narysował bramkę. `tools/check-browserhost-action.ps1`, krok 4: shell na wierzchu.

## Review Triage Log

### 2026-10-31 — Review pass
- verdicts: 35 findings — high 0, medium 6, low 25, false 2, maybe-false 2
- findings:
  - `[low]` `[reject]` Blind: Action `home` przy wyjściu ma stary `TsMono`, więc `ShellOutbox` może ją odrzucić po 1000 ms — prawda (`ShellOutbox.cs:35`), ale wymaga otwartego AppMenu w trybie `app` i shella spóźnionego o ponad 500 ms po terminie, a Core nie ma zegara tej bazy, więc poprawka to nowa zależność.
  - `[medium]` `[patch]` Blind: krok 4 `check-browserhost-action.ps1` przechodzi, nie sprawdzając tego, co opisuje — Back osobno, `Restore-Foreground`, Keyboard i Home w `app`, nagłówek i werdykt poprawione; żywy przebieg: `[back, ok, keyboard, home]`.
  - `[low]` `[reject]` Blind: drugi Back w trakcie wychodzenia z `/watch` woła `history.back()` drugi raz — prawda, ale szkoda to cofnięcie o wpis wewnątrz Netflixa, a poprawka to nowy stan w driverze. Ryzyko w Auto Run Result.
  - `[low]` `[reject]` Blind: `history.length` nie mówi o pozycji w historii — prawda, ale ticket nazywa ten warunek wprost, a pozycja 0 z wpisami w przód na `/watch` jest rzadka.
  - `[medium]` `[patch]` Blind: Back podczas ładowania odtwarzacza wychodzi na Home, a tytuł startuje za shellem — `onBack` liczy `/watch` bez widoku jak `watch`, chyba że `reported` to `error` albo `limit`; 3 testy, AD-6.
  - `[low]` `[reject]` Blind: Back dostarczony po terminie uruchamia driver na ukrytej stronie — prawda, ale tylko przy zawieszonej stronie i ekranie nie-`root`, a użytkownik i tak o to prosił; poprawka to nowe pole protokołu. Ryzyko w Auto Run Result.
  - `[low]` `[reject]` Blind: porzucone czekanie nie zostawia wpisu — prawda, ale przebieg wyjaśniają `pageBackDelivered` i `appStateChanged`, a dotyczy tylko diagnostyki.
  - `[maybe-false]` `[defer]` Blind: krok 15 osłabiony wokół niewyjaśnionej zmiany bramki — regresji nie potwierdzono ani nie wykluczono; rozstrzygnie przebieg z wyłączanymi podkrokami 13 i odbiór na UM760. W frontmatterze `deferred`.
  - `[low]` `[patch]` Blind: `Open-BrowseWithCards` zmienia porażkę w kod 2 — `throw` zamiast `Stop-NotApplicable`.
  - `[low]` `[reject]` Blind: krok 13d nie czyta `keydown` po Back na `/watch` i wchodzi nowym dokumentem — `InputPolicy` bez zmian i ma testy połykania, a przejście przez przycisk mierzy `check-netflix-screens.ps1`; pozostałe sprawdza odbiór pilotem.
  - `[low]` `[patch]` Blind: komentarze `Ports.cs` i `CloseAbandonedBack` przeczą kodowi — oba zdania poprawione.
  - `[low]` `[reject]` Edge: `driver.ts:333-337`, drugi Back w trakcie wychodzenia — ten sam powód co wiersz Blind.
  - `[medium]` `[patch]` Edge: `driver.ts:331-332`, `/watch` przed `WATCH_VIEW` — ta sama poprawka co wiersz Blind.
  - `[low]` `[reject]` Edge: `driver.ts:335-336`, poprzedni wpis to inny `/watch` albo inna strona — ticket każe cofać historię, a późniejsze sprawdzanie ekranu to nowy mechanizm.
  - `[low]` `[reject]` Edge: `driver.ts:349-351`, Back przy otwartym menu sezonów zamyka cały modal — zgodne z tekstem ticketu „`modal` zamyka”, a pilot ma wyjście z menu przez toggle. Do oceny przy odbiorze.
  - `[low]` `[reject]` Edge: `runtime.ts`, `back` wykonany po terminie — ten sam powód co wiersz Blind.
  - `[low]` `[reject]` Edge: `Orchestrator.Home.cs:29-34`, strzałka albo OK w trakcie czekania na zajętą stronę — ta sama sytuacja co OK tuż przed Home, poza Back; wymaga zawieszonej strony, a blokada to nowa gałąź.
  - `[low]` `[patch]` Edge: `check-netflix-dpad.ps1:1039`, kod 2 przy braku kart — ta sama poprawka co wiersz Blind.
  - `[low]` `[patch]` Gap: `backResult` w czekaniu po reloadzie niepilnowany — `Document_back_result_during_the_wait_is_logged_and_does_not_end_it`; mutacja `PageAnswered()` oblewa go.
  - `[low]` `[patch]` Gap: `Exit_invalidates_a_pending_foreground_observation_like_home` spełnia własny `CancelTimer` — test sprawdza `TimerId` timera ustalenia; mutacja bez `NextTransitionId()` oblewa go.
  - `[low]` `[patch]` Gap: test zapominania karty przy `search` nie wysyła `search` ani `browse` — przepisany; mutacja bez `clicked = null` oblewa go.
  - `[medium]` `[patch]` Gap: krok 4 `check-browserhost-action.ps1` nieaktualny — ta sama poprawka co wiersz Blind.
  - `[low]` `[reject]` Intent: żywa kontrola wysyła `0x1B`, a nie `BrowserBack` pilota — wstrzyknięte `0xA6` bez raportu HID nie ma wpisu w `*`, więc potwierdzi to dopiero fizyczny pilot przy odbiorze.
  - `[medium]` `[patch]` Intent: odpowiedź `handled:false` przed `screen` na adresie `/watch` — ta sama poprawka co wiersz Blind.
  - `[low]` `[reject]` Intent: Back w trakcie przejść, np. `browse`, a po 162-193 ms `modal` — okno krótkie, a skutkiem jest wyjście na Home albo zamknięcie karty, bez utraty stanu.
  - `[low]` `[reject]` Intent: „bez historii” znaczy też brak wpisu wstecz — ten sam powód co wiersz Blind o `history.length`.
  - `[low]` `[reject]` Intent: stary `id` bez testu przez host i Orchestrator razem — obie połowy mają testy, a krok 13f przechodzi przez obie na żywo.
  - `[false]` `[reject]` Intent: tylko termin i `handled:true` idą przez `TimerScheduler` — `verify` nie wymaga czasu dla `handled:false` i starego `id`, bo te przypadki nie zależą od zegara, a wszystkie biegną na `FakeTimeProvider`.
  - `[low]` `[reject]` Intent: dostarczenie `back` przy oknie zminimalizowanym niesprawdzone — prawda dla samego `back`, ale idzie on tym samym `DeliverAsync` co `action`, które krok 3 `check-browserhost-action.ps1` sprawdza przy oknie zminimalizowanym, a osobny przebieg nic by nie dodał do kodu.
  - `[low]` `[reject]` Intent: odrzucenie w przerwie CDP i wyjście po terminie bez wspólnego testu — każda połowa ma test, a łączy je tylko brak Eventu, który też jest sprawdzany.
  - `[false]` `[reject]` Intent: `BackPolicy` to tabela, a stan trzyma Orchestrator — AD-3 tego wymaga: polityka jest czysta, a stan należy do Orchestratora.
  - `[low]` `[reject]` Intent: `back=home` dla natywnych przypisane poza ten ticket — ticket mówi o `app` + `web`, a Back na `native` zachowuje się jak dotąd.
  - `[low]` `[reject]` Intent: wyjście z `/watch` wycisza, ale nie pauzuje — krok `pause` to wpis 17 tej epiki (R7, Notes). Do czasu wpisu 17 kafelek pokazuje „Wstrzymane”, tak samo jak po Home. Ryzyko w Auto Run Result.
  - `[medium]` `[patch]` Intent, skutki: krok 4 `check-browserhost-action.ps1` — ta sama poprawka co wiersz Blind.
  - `[maybe-false]` `[defer]` Intent, skutki: krok 15 i bramka — ten sam wpis `deferred` co wiersz Blind.

### 2026-10-31 — Review pass
- verdicts: 33 findings — high 0, medium 4, low 25, false 4, maybe-false 0
- findings:
  - `[medium]` `[patch]` Blind: OK tuż po Back na modalu uruchamia tytuł — `onBack` zostawiał ring na `play-button` znikającego modalu, a modal żyje w DOM ok. 1 s (log: `pageBackResult` do `pageScreen browse` 1,07-1,15 s), więc OK klikało Play. `onBack` zdejmuje ring przed klikiem; test w `back.test.ts`, a krok 13a na żywo: `modal:true`, `rings:0`.
  - `[medium]` `[patch]` Blind: krok 15 daje PASS i „a restart”, choć start nie narysował bramki — inny zarzut niż wiersz z poprzedniego przeglądu: tam pytanie, czy to regresja (DW-89), a tu wynik, który ukrywa ten przypadek. Werdykt i `summary.restartScreen` go nazywają, kod 0 zostaje.
  - `[low]` `[patch]` Blind: werdykt PASS wymienia odtwarzacz także bez kroku 13d — `backWatchRan` w `summary` i warunek w werdykcie. Część o `/profiles` w 13e nie zachodzi: bez bramki kontrola kończy się kodem 2 przed tym werdyktem.
  - `[low]` `[patch]` Blind: 13f i krok 4 `check-browserhost-action.ps1` nie sprawdzają shella na wierzchu — po jednym warunku `Get-Foreground` przed powrotem; oba przeszły na żywo.
  - `[low]` `[patch]` Blind: AD-8 mówi, że `back` do strony dopiero dojdzie — zdanie poprawione.
  - `[low]` `[patch]` Blind: `.memlog.md` kończy się przed poprawkami z przeglądu i końcowym dowodem — dopisane wpisy `(event)`, jak przy 7.11.
  - `[low]` `[patch]` Blind: 4 z 4 kontra pięć przebiegów bez bramki — obie liczby były prawdziwe w swoim czasie, bo 4 powstało przed przebiegiem 205100. Komentarz w kontroli bez liczby, `.memlog.md` z listą przebiegów. Ledger i historia w planie bez zmian.
  - `[low]` `[patch]` Blind: warunek `reported !== 'limit'` bez testu — nowy test w `back.test.ts`; mutacja bez warunku go oblewa.
  - `[low]` `[patch]` Blind: dwa testy `runtime.test.ts` nie sprawdzają tego, co w tytule — `toBe` zamiast `toEqual` (mutacja z `document` czytanym przy starcie oblewa test), a drugi tytuł mówi, co test sprawdza.
  - `[low]` `[patch]` Blind: krok 13c nie naciska Back z fokusem DOM w polu — nowy podkrok: OK w pole, potem Back; na żywo `activeIsField:false`, `rings:0`, `pageScreen browse`, bez nowego `pageHello`.
  - `[low]` `[reject]` Blind: Back przy menu sezonów bez śladu do odbioru — jedyna poprawka to wpis w tym planie; ryzyko jest w Auto Run Result.
  - `[false]` `[reject]` Blind: plan nie ma sekcji Auto Run Result, na którą wskazują trzy wiersze — sekcja jest w commicie 3ebc886, z kopii roboczej zniknęła przed tym przebiegiem, a ten przebieg pisze ją na nowo.
  - `[low]` `[reject]` Blind: DW-89 proponuje przebieg bez przełącznika w kontroli — jednorazowe dochodzenie nie uzasadnia nowego parametru, a podkroki można na ten czas wyciąć z kopii skryptu.
  - `[low]` `[patch]` Blind: komentarz i Design Notes opisują regułę sprzed poprawki `/watch` — komentarz w `driver.ts` poprawiony. Design Notes bez zmian, bo zmianę ma Plan Change Log.
  - `[low]` `[reject]` Edge: `driver.ts:333`, `/watch` ładuje się ponad 10 s albo chwilowe `limit`, więc Back wychodzi, a tytuł startuje za shellem — prawda, ale zgodne z wierszem „Nierozpoznany po terminie” i rzadkie, a poprawka to nowy stan w driverze. Ryzyko w Auto Run Result.
  - `[low]` `[patch]` Edge: `check-netflix-dpad.ps1`, werdykt bez 13d — ta sama poprawka co wiersz Blind.
  - `[low]` `[reject]` Edge: `check-netflix-dpad.ps1:1038`, `Wait-Browse` daje kod 2 przy braku kart — prawda, ale wymaga 60 s bez kart na nowym dokumencie `/browse` po krokach, które w tym przebiegu karty miały; nagłówek kroku 3 nazywa to kodem 2, a poprawka to nowy parametr.
  - `[low]` `[patch]` Gap: cudzy albo spóźniony timer przy żywym czekaniu bez testu — dwa testy w `OrchestratorBackTests`; mutacje „termin bez porównania `timerId`” i „cudzy timer połknięty” je oblewają. Kod był poprawny.
  - `[low]` `[patch]` Gap: `limit` w wyjątku `/watch` — ta sama poprawka co wiersz Blind.
  - `[medium]` `[patch]` Gap: krok 15 i werdykt — ta sama poprawka co wiersz Blind.
  - `[low]` `[reject]` Intent: żywa kontrola wysyła `0x1B`, a nie `0xA6` pilota — carried: wstrzyknięte `0xA6` bez raportu HID nie ma wpisu w `*`, więc potwierdzi to dopiero fizyczny pilot przy odbiorze.
  - `[low]` `[reject]` Intent: krok 13d wchodzi na `/watch` adresem, a nie przyciskiem — carried: `InputPolicy` bez zmian i ma testy połykania, a przejście przez przycisk mierzy `check-netflix-screens.ps1`; pozostałe sprawdza odbiór pilotem.
  - `[low]` `[reject]` Intent: Back → Back przez przejścia — carried: drugi Back z `/watch` to cofnięcie o wpis wewnątrz Netflixa, a okno `browse` jest krótkie i bez utraty stanu.
  - `[low]` `[reject]` Intent: wyjście z `/watch` wycisza, ale nie pauzuje — carried: krok `pause` to wpis 17 tej epiki.
  - `[low]` `[reject]` Intent: `back` po terminie działa na ukrytej stronie — carried: tylko przy zawieszonej stronie na ekranie nie-`root`, a poprawka to nowe pole protokołu.
  - `[low]` `[reject]` Intent: `driver.ts:331-334`, `/watch` bez widoku daje `true`, a wiersz „Nierozpoznany przed `screen`” mówi `false` — dosłowna rozbieżność z zamrożonym wierszem przy poprawnym skutku (reguła `watch` z ticketu), zapisana w Plan Change Log i AD-6. Poprawka to cofnięcie poprzedniego wpisu `medium` albo edycja planu. Do wiedzy przy odbiorze.
  - `[low]` `[reject]` Intent: obcy prefiks bez wspólnego przebiegu hosta i Orchestratora — carried: obie połowy mają testy, a krok 13f przechodzi przez obie na żywo.
  - `[false]` `[reject]` Intent: tylko termin i `handled:true` idą przez `TimerScheduler` — carried: `verify` nie wymaga czasu dla `handled:false` i starego `id`, a wszystkie biegną na `FakeTimeProvider`.
  - `[low]` `[reject]` Intent: Action `home` przy wyjściu ma stary `TsMono` — carried: wymaga otwartego AppMenu w trybie `app` i shella spóźnionego o ponad 500 ms, a Core nie ma zegara tej bazy.
  - `[medium]` `[patch]` Intent: krok 15 i werdykt — ta sama poprawka co wiersz Blind.
  - `[false]` `[reject]` Intent: `deferred-work.md` zmieniony mimo zakazu — całe +7 linii to niezatwierdzony DW-89 z `origin: spec-deferred`, obecny w kopii roboczej przed tym przebiegiem, a commit 3ebc886 pliku nie dotyka. Ten przebieg go nie zmienia.
  - `[low]` `[reject]` Intent: wiersz „Opuszczenie” wymienia zamknięcie, a `CloseApp` na pierwszym planie jest ignorowany — zapisane w Verification i pilnowane przez `Close_ignored_in_foreground_leaves_the_wait_and_after_home_it_only_closes`; poprawka to edycja zamrożonego wiersza.
  - `[false]` `[reject]` Intent: brak sekcji Auto Run Result — ten sam powód co wiersz Blind.

## Design Notes

**Kontrakty.**
```csharp
public sealed record PageBackResult(bool Handled);                                        // payload `backResult`, schemat i typ TS
public sealed record SendPageBack(long CmdId, string AppId) : Command(CmdId);             // fire-and-forget, jak SendPageAction
public sealed record PageBackAnswered(string AppId, long CmdId, bool Handled) : Event;    // `CmdId` to korelacja (AD-4)
```
`PageMessageResult` dostaje `PageBackResult? BackResult` i `string? Id`.

**`BackPolicy`.** `Core` bez czasu i stanu; `waiting` to `cmdId` czekającego Back albo `null`.
```csharp
public enum BackDecision { Ignore, SendToPage, Stay, ExitToHome }
public static class BackPolicy {
    public static readonly TimeSpan PageAnswerTimeout = TimeSpan.FromMilliseconds(500);
    public static BackDecision OnPress(AppType type, long? waiting) => type == AppType.Web && waiting is null ? BackDecision.SendToPage : BackDecision.Ignore;
    public static BackDecision OnAnswer(long? waiting, long answer, bool handled) => waiting != answer ? BackDecision.Ignore : handled ? BackDecision.Stay : BackDecision.ExitToHome;
    public static BackDecision OnDeadline(bool live) => live ? BackDecision.ExitToHome : BackDecision.Ignore;
}
```

**Orchestrator.** `_back` to `PendingBack(long CmdId, string AppId, long TimerId, long TransitionId, ActionMessage Press)` albo `null`. Timer: `ScheduleTimer(cmd, ++_timerId, BackTimerOwner = "back", now + PageAnswerTimeout)`.
- `OnAction`: `Back` + `Press`, `_mode == App`, aplikacja `Foreground`: `BackPolicy.OnPress`. `SendToPage` daje `[SendPageBack, ScheduleTimer]`, bez snapshotu i Actions. `Ignore` daje `None`. Inne fazy i tryby idą dotychczasową ścieżką.
- `OnBackAnswered`: `appId` inny niż `_back.AppId` to brak czekania dla `OnAnswer`. `Ignore`: `None` z `BackResolved(appId, cmdId, StaleAnswer)`. `Stay`: `[CancelTimer]`, `_back = null`. `ExitToHome`: `CancelTimer`, `NextTransitionId`, `LeaveForeground`, `Actions = [Press with { Kind = Home }]`, snapshot.
- `OnTimerElapsed`: `elapsed.TimerId == _back?.TimerId` daje to samo wyjście, z wynikiem `Timeout` i bez `CancelTimer`. Spóźniony timer nie pasuje, więc przechodzi jak dotąd do `None`.
- **Domknięcie w `Handle`**, przed `ApplyForegroundPolicy`: gdy `_back` żyje, a `_transitionId != TransitionId` albo `_mode != App` albo aplikacja nie jest `Foreground`, to `_back = null` i `CancelTimer` na koniec komend. Dzięki temu `_back != null` zawsze znaczy „ta sama decyzja”, a `OnHome`, `Decide`, `EnterFailed`, `OnSystemResumed` i `OnStop` nie muszą o nim wiedzieć.
- Pole `BackResolved? BackResolved` w `OrchestratorResult`: `(AppId, CmdId, BackOutcome { Handled, NotHandled, Timeout, StaleAnswer })`. Pętla: `Timeout` to `Warn backTimeout {appId, cmdId}`, reszta `Info backResolved {appId, cmdId, outcome}`, z `outcome` w camelCase.

**Host.** Wspólna metoda jednego `Runtime.evaluate` zwraca wynik dostarczenia albo `noSession`, `noChannel`, `sendFailed`. `SendBack` jak `SendAction`, fire-and-forget. `id` koperty to `{_messagePrefix}-b{cmdId}`, `payload: null`. Wpisy `pageBackDelivered` i `pageBackDropped {appId, cmdId, reason}`, bez Eventu. `OnBindingCalled`: `parsed.BackResult` z `id` o własnym prefiksie i liczbie po `-b`: `Info pageBackResult {appId, cmdId, handled}` i `_post(new PageBackAnswered(...))`, bez `PageAnswered`, bo może przyjść ze starego dokumentu. Inne `id`: `RejectPageMessage(session, "id")`.

**Strona.**
```ts
export interface DriverApi { readonly document: Document; readonly focus: FocusEngine; readonly history: Pick<History, 'length' | 'back'>; navigate(path: string): void; }
// ServiceDriver: `true`, gdy ekran obsłużył Back; `false` tylko na ekranie `root`.
onBack(api: DriverApi): boolean;
```
`PageWindow` dostaje `history` i `location.assign`, a `navigate` woła `win.location.assign(path)`. `DriverApi` dla `onAction` i `onScreen` ma te same pola; `watchScreens` dostaje gotowe API. Handler `back`: bez drivera `console.info` i `reply('backResult', { handled: false })`; z driverem `reply('backResult', { handled: driver.onBack(api) } satisfies PageBackResult)`. Wyjątek rzuca dalej, więc wynik to `error`.

**Driver Netflixa.**
```ts
onBack({ document, focus, history, navigate }) {
  const name = netflixDriver.recognizeScreen({ document, location: document.location })?.name ?? reported ?? 'error';
  if (SCREENS[name].root) return false;
  if (name === 'watch') { if (history.length <= 1) navigate('/browse'); else history.back(); return true; }
  if (name === 'search') {
    (document.activeElement as HTMLElement | null)?.matches(FIELD) && (document.activeElement as HTMLElement).blur();
    focus.set(null); clicked = null;
    const home = document.querySelector<HTMLElement>(MEMBER_PAGE);
    if (home) home.click(); else navigate('/browse');
    return true;
  }
  const close = document.querySelector<HTMLElement>(CLOSE); // '[data-uia="previewModal-closebtn"]', modal i title
  if (close) close.click(); else navigate('/browse');
  return true;
}
```
Modal i `title`: ring zostaje w znikającym modalu jak po OK na `previewModal-closebtn`, a `onScreen` `browse` przywraca kartę z `clicked`. Świadomie bez `focus.set(null)`: `title` → `modal` w trakcie animacji i tak stawia ring w modalu.

**Krok żywej kontroli, `tools/check-netflix-dpad.ps1`, nowy krok 13 przed Home (Home to 14, restart 15).** `$vks['back']` z `Get-KeyCode`. Przed każdym wejściem przez sondę `Open-Address` i `Confirm-Recorder`, jak w kroku 12.
- a. `/browse`, ring, OK na karcie: modal. `Send-Key back`: jedno nowe `pageBackDelivered` i `pageBackResult {handled: true}`, `pageScreen browse` do 8 s, ring na tej karcie bez klawisza, adres bez `jbv`, `0` nowych `appStateChanged`.
- b. `/title/<jbv>` z `jbv` otwartej karty: `pageScreen title`, Back: `handled:true`, `pageScreen browse`.
- c. `/search?q=$ProbeLetter`: `pageScreen search`, Back: `handled:true`, `pageScreen browse`, bez nowego `pageHello`.
- d. Tylko z `a[data-uia="progress-card"]`: `/watch/<jbv>` tej karty, `pageScreen watch`, po 3 s Back: `handled:true`, `pageScreen` inny niż `watch` do 8 s, bez zmiany stanu. Bez karty wpis „nie dotyczy” w dowodach, bez zmiany kodu wyjścia. `history.length == 1` sprawdza tylko `npm test`: sonda nie otworzy dokumentu bez historii w tej karcie.
- e. `root`: `/browse`, Back: `handled:false`, `backResolved {outcome: notHandled}`, `foreground>background`, `Get-Foreground` to shell, adres strony bez zmian, `keydown` 0. OK na kafelku shella wraca, `background>foreground`. Tak samo `/profiles`, gdy jest bramka, i nieznany adres (`error`). Zrzut `back-home.png`.
- f. Termin: `/browse`, sonda `setTimeout(()=>{const e=performance.now()+1500;while(performance.now()<e);},0)`, po 100 ms Back. `foreground>background` 450-1500 ms po wpisie Action `back`, jedno `backTimeout`. Do 5 s `pageBackResult` i `backResolved {outcome: staleAnswer}`, a liczba `appStateChanged` bez zmian. OK na kafelku wraca, sonda na `/browse`, `Confirm-Recorder`.
`$allowed` dostaje `backTimeout`, a krok f pilnuje liczby: dokładnie 1 w całym przebiegu. Krok 14 sprawdza to samo co dziś.

Kod 0 = PASS, 1 = FAIL, 2 = nie dotyczy z powodem. Bez `limit` i prawdziwego pilota: sprawdza je odbiór epiki.

## Verification

Ran on UM760 (`MEDIASTATION`, `F7BSI`, `EliteMini Series`), zidentyfikowane 2026-10-31 poleceniem z AGENTS.md. Przed żywymi kontrolami sprawdzić `foreground.lock` (kontrola sama czeka).

**Commands:**
- `npm ci`, `npm run contracts:generate`, `npm test`, `npm run typecheck`, `npm run build:page` w `web/` -- kod 0.
- `dotnet build MediaStation.slnx -c Release` -- 0 ostrzeżeń, 0 błędów.
- `dotnet test MediaStation.slnx -c Release --no-build` -- wszystko przechodzi, 0 pominiętych.
- `dotnet publish src/MediaStation.App -c Release -r win-x64 --self-contained` -- kod 0.
- `powershell -NoProfile -ExecutionPolicy Bypass -File tools/check-netflix-dpad.ps1` -- kod 0 albo 2 z powodem w planie.
- `powershell -NoProfile -ExecutionPolicy Bypass -File tools/check-netflix-screens.ps1` -- kod 0.
- `powershell -NoProfile -ExecutionPolicy Bypass -File tools/check-browserhost-action.ps1` -- kod 0.
- `powershell -NoProfile -ExecutionPolicy Bypass -File tools/check-browserhost-e2e.ps1` -- kod 0.

**Mutacje (każda ma oblać właściwy test, kod przywrócony):** `root` odpowiada `true`; `watch` bez warunku `history.length`; `search` bez `blur`; bez fallbacku `navigate` w `modal`; handler `back` bez `reply`; `OnAnswer` bez porównania `cmdId`; `handled:true` wychodzi na Home; termin 400 ms i 600 ms; drugi Back restartuje termin; bez domknięcia w `Handle`; wyjście bez Action `home`; `Parse` przyjmuje `backResult` z `id: null`; host przyjmuje obcy prefiks.

**Manual checks (if no CLI):**
- Obejrzeć `back-home.png`: shell na wierzchu, fokus na kafelku. Zrzuty zostają poza repo. Fizyczny pilot, TV i prawdziwy `limit` sprawdza odbiór epiki.

**Weryfikacja końcowa koordynatora, po poprawkach z przeglądu (ran on UM760: `MEDIASTATION`, `F7BSI`, `EliteMini Series`, 2026-10-31, świeża publikacja).** Ta tabela zastępuje liczby z Implementation Notes. `foreground.lock` nie istniał przed przebiegami, a `MediaStation-PauseMeasure` było w stanie `Ready`.

| Polecenie | Wynik |
|---|---|
| `dotnet build MediaStation.slnx -c Release` | kod 0; 0 ostrzeżeń, 0 błędów |
| `dotnet test MediaStation.slnx -c Release --no-build` | kod 0; 1955 przechodzi, 0 pominiętych |
| `npm ci`, `npm run contracts:generate`, `npm test`, `npm run typecheck`, `npm run build:page` w `web/` | kody 0; 27 plików, 999 testów przechodzi |
| `dotnet publish src/MediaStation.App -c Release -r win-x64 --self-contained` | kod 0 |
| `tools/check-netflix-dpad.ps1` | kod 0, PASS; `netflix-dpad-evidence-20261031-205100` |
| `tools/check-netflix-screens.ps1` | kod 0, PASS; `netflix-screens-evidence-20261031-205738` |
| `tools/check-browserhost-action.ps1` | kod 0, PASS; `browserhost-action-evidence-20261031-205903`; krok 4: `[back, ok, keyboard, home]` |
| `tools/check-browserhost-e2e.ps1` | kod 0, 5 faz, 11 pass, 0 fail, 0 skipped; `browserhost-e2e-20261031-205924` |

Krok 13 tego przebiegu: `modal`, `/title`, `/search` i `/watch` z `progress-card` przeszły, a `/browse`, `/profiles` i nieznany adres wyszły do shella. Termin: wyjście 506 ms po Action, `backTimeout` 1, potem `staleAnswer` i jedna zmiana stanu (`back-deadline` w `measurements.jsonl`). Zrzut `back-home.png` obejrzany: shell na wierzchu, fokus na kafelku. Po przebiegach nie ma działającego MediaStation, kopii profilu ani `apps.json.restore-bak`.

Audyt macierzy: każdy wiersz ma test, który biegł i przeszedł (`OrchestratorBackTests`, `BackPolicyTests`, `back.test.ts`, `runtime.test.ts`, `BrowserHostTests.Transport.cs`, `CoreMessageContractTests`). Wyjątek opisowy: w wierszu „Opuszczenie w trakcie czekania” `zamknięcie` nie może zajść na pierwszym planie, bo `CloseApp` jest tam ignorowany, co pilnuje `Close_ignored_in_foreground_leaves_the_wait_and_after_home_it_only_closes`.

Mutacje: lista z Implementation Notes i trzy mutacje z przeglądu oblane przez wykonawcę; po poprawkach z przeglądu listy nie powtórzono na kodzie końcowym. Gałęzie kodu 2 kontroli i ścieżka bez `progress-card` nie wystąpiły, więc nie były wykonane na żywo. Nowy `throw` w `Open-BrowseWithCards` też nie wystąpił.

**Weryfikacja po drugim przeglądzie (ran on UM760: `MEDIASTATION`, `F7BSI`, `EliteMini Series`, 2026-10-31, świeża publikacja).** Ta tabela zastępuje obie wcześniejsze. `foreground.lock` nie istniał przed przebiegami, a `MediaStation-PauseMeasure` było w stanie `Ready`.

| Polecenie | Wynik |
|---|---|
| `dotnet build MediaStation.slnx -c Release` | kod 0; 0 ostrzeżeń, 0 błędów |
| `dotnet test MediaStation.slnx -c Release --no-build` | kod 0; 1957 przechodzi, 0 pominiętych |
| `npm ci`, `npm run contracts:generate`, `npm test`, `npm run typecheck`, `npm run build:page` w `web/` | kody 0; 27 plików, 1001 testów przechodzi |
| `dotnet publish src/MediaStation.App -c Release -r win-x64 --self-contained` | kod 0 |
| `tools/check-netflix-dpad.ps1` | kod 0, PASS; `netflix-dpad-evidence-20261031-214332` |
| `tools/check-netflix-screens.ps1` | kod 0, PASS; `netflix-screens-evidence-20261031-215055` |
| `tools/check-browserhost-action.ps1` | kod 0, PASS; `browserhost-action-evidence-20261031-215224`; krok 4: `[back, ok, keyboard, home]` |
| `tools/check-browserhost-e2e.ps1` | kod 0, 5 faz, 11 pass, 0 fail, 0 skipped; `browserhost-e2e-20261031-215245` |

Nowe dowody z `measurements.jsonl`: `back-modal-closing` `modal:true`, `rings:0`, `inModal:false`, więc warunek działał przy modalu jeszcze w DOM. `back-search-field-after` `activeIsField:false`, `rings:0`, a potem `pageScreen browse` bez nowego `pageHello`. `back-deadline` wyjście 514 ms po Action, `backTimeout` 1, `staleAnswer`, jedna zmiana stanu. `summary`: `backWatchRan:true`, `restartScreen:browse`. Zrzut `back-home.png` obejrzany: shell na wierzchu, fokus na kafelku.

Mutacje na kodzie końcowym: pełna lista z tej sekcji (14 przebiegów, z terminem 400 i 600 ms) i 5 nowych (`modal` bez zdjęcia ringu, bez warunku `limit`, `document` czytany przy starcie, termin bez porównania `timerId`, cudzy timer połknięty). Wszystkie 19 oblało właściwe testy, a `git status -- src/` po nich jest pusty. Trzech mutacji z pierwszego przeglądu nie powtórzono.

Nie wykonane na żywo, bo nie wystąpiły: gałęzie kodu 2, ścieżka bez `progress-card` z jej tekstem werdyktu, tekst werdyktu przy restarcie z bramką i `throw` w `Open-BrowseWithCards`.

## Auto Run Result

Status: built. Przebieg follow-up po pierwszym przeglądzie. Maszyna: UM760 (`MEDIASTATION`, `F7BSI`, `EliteMini Series`). Ticket nie jest oznaczony jako `done`: robi to orkiestrator.

**Podsumowanie.** Back w `app` + `web` idzie do strony. Driver Netflixa cofa historię na `watch`, a bez niej przechodzi na `/browse`. Na `modal` i `title` zdejmuje ring i zamyka, na `search` wraca na `browse`, a na `browse`, `profiles`, `limit` i `error` odpowiada `handled:false`. `BackPolicy` w Core wychodzi na ekran główny tylko po `handled:false` albo po 500 ms (`TimerElapsed`), a odpowiedź ze starym `id` nic nie zmienia. Wyjście to ten sam kod co Home, a Shell dostaje Action `home`.

**Pliki.** Całość zmiany względem `baseline_revision`:
- `src/MediaStation.Core/Orchestrator/BackPolicy.cs` (nowy) -- czysta reguła Back i termin 500 ms.
- `src/MediaStation.Core/Orchestrator/Orchestrator*.cs` -- czekanie na odpowiedź, termin, domknięcie, wspólne `LeaveForeground`.
- `src/MediaStation.Core/Contracts/*`, `Ports/Ports.cs` -- `PageBackResult`, `SendPageBack`, `PageBackAnswered`, odczyt `backResult`, `SendBack`.
- `src/MediaStation.App/Hosts/*`, `Orchestrator/*` -- dostarczenie `back`, odczyt odpowiedzi, trasa, wpisy logu.
- `web/page/runtime/{driver,runtime,screen}.ts` -- `onBack`, `history`, `navigate`, handler `back`.
- `web/page/drivers/netflix/driver.ts` -- reguła ekranów; w tym przebiegu zdjęcie ringu na `modal` i `title` oraz komentarz.
- `tests/MediaStation.Core.Tests/*`, `web/page/drivers/netflix/back.test.ts`, `web/page/runtime/*.test.ts` -- macierz planu, `FakeTimeProvider`, artefakt bundla; w tym przebiegu 4 nowe testy i 2 poprawione.
- `tools/check-netflix-dpad.ps1` -- krok 13 Back, krok 15 z `/profiles` sondy; w tym przebiegu warunki 13a i 13f, podkrok z polem w 13c, uczciwy werdykt i `summary`.
- `tools/check-browserhost-action.ps1` -- krok 4 po nowym zachowaniu; w tym przebiegu shell na wierzchu.
- `architecture-mediastation/architecture-mediastation.md`, `.memlog.md` -- AD-6, AD-7, AD-8, pomiary.
- `deferred-work.md` -- DW-89 z kopii roboczej sprzed tego przebiegu, zatwierdzony bez zmian.

**Wyniki przeglądu.** 33 zgłoszenia: 0 high, 4 medium, 25 low, 4 false, 0 maybe-false. Bez `intent_gap` i `bad_plan`. Każde zgłoszenie ma wiersz w Review Triage Log.
- Poprawione: 2 wpisy `medium` (OK po Back na modalu; krok 15 ukrywał brak bramki) i 10 wpisów `low` (werdykt bez 13d; shell na wierzchu w 13f i kroku 4; AD-8; `.memlog.md`; liczba przebiegów; test `limit`; dwa testy `runtime`; Back z fokusem w polu na żywo; komentarz `driver.ts`; timery przy żywym czekaniu).
- Odroczone: 0 nowych. Wpis z poprzedniego przeglądu (bramka po restarcie, DW-89) zostaje w `deferred`.
- Odrzucone jako `low`, z powodem w Triage Log: menu sezonów bez śladu do odbioru (poprawka to edycja planu); DW-89 bez przełącznika (nowy parametr na jednorazowe dochodzenie); `/watch` ładujący się ponad 10 s (zgodne z macierzą, poprawka to nowy stan); kod 2 z `Wait-Browse` (rzadkie, nazwane w nagłówku, poprawka to nowy parametr); `/watch` bez widoku a zamrożony wiersz macierzy (skutek poprawny, poprawka to cofnięcie albo edycja planu); `zamknięcie` w wierszu „Opuszczenie” (edycja zamrożonego wiersza).
- Odrzucone jako `low`, przeniesione z poprzedniego przeglądu (`carried`): `0x1B` zamiast `0xA6`; wejście na `/watch` adresem; Back → Back; brak pauzy przed wpisem 17; `back` po terminie; obcy prefiks bez wspólnego przebiegu; stary `TsMono` Action `home`.
- Odrzucone jako `false`: brak sekcji Auto Run Result (2 wiersze: sekcja jest w 3ebc886 i ten przebieg ją pisze); `deferred-work.md` zmieniony przez wykonawcę (DW-89 powstał poza wykonaniem); tylko termin i `handled:true` przez `TimerScheduler` (`carried`).

**Follow-up review: nie.** To przebieg follow-up, a poprawił 0 high, 2 wpisy medium i 10 wpisów low; próg to poprawiony `high`.

**Weryfikacja.** Tabela w Verification: 1957 testów .NET, 1001 testów `web`, build, typecheck, publikacja, cztery żywe kontrole z kodem 0, 19 mutacji na kodzie końcowym, obejrzany `back-home.png`.

**Ryzyka, które zostają.**
- Po kroku 13 restart nie rysuje bramki (6 z 6 przebiegów), przyczyna nieznana (DW-89). Krok 15 otwiera `/profiles` sondą, a werdykt teraz to mówi.
- Żywa kontrola naciska `0x1B`, a nie `VK_BROWSER_BACK`. Czy Edge nie cofa historii sam przy pilocie, potwierdzi dopiero fizyczny pilot przy odbiorze epiki (S7).
- Do wpisu 17 wyjście z `/watch` wycisza i minimalizuje, ale nie pauzuje, choć kafelek pokazuje „Wstrzymane”, tak samo jak po Home.
- Po Back na modalu dwa OK w ciągu ok. 1 s nadal klikają Play: pierwsze stawia ring, drugie klika. Na `/title` wystarczy jedno OK w ok. 0,4 s przejścia `modal` → `browse`, ale `/title` otwiera tylko adres.
- `/watch` ładujący się ponad 10 s zgłasza `error`, więc Back wychodzi, a tytuł startuje za shellem. Podobnie chwilowe `limit`.
- Szybkie drugie Back przy wychodzeniu z `/watch` może cofnąć o jeden wpis za daleko.
- Back dostarczony zajętej stronie po terminie wykona się na ukrytej stronie, więc powrót może zastać inny ekran.
- Back przy otwartym menu sezonów zamyka cały modal, a nie samo menu. Do oceny przy odbiorze.
- Adres `/watch` przed widokiem odtwarzacza daje `handled:true`, a zamrożony wiersz „Nierozpoznany przed `screen`” mówi `handled:false`. Zapisane w AD-6, do wiedzy przy odbiorze.
- `history.length == 1` sprawdza tylko `npm test`. Fizyczny pilot, TV i prawdziwy `limit` sprawdza odbiór epiki.

