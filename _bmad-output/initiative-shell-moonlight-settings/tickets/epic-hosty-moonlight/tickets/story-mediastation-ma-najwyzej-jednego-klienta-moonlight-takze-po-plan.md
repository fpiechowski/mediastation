---
title: 'MediaStation ma najwyżej jednego klienta Moonlight, także po restarcie'
type: feature
ticket: '12'
created: '2026-12-28'
status: built
baseline_revision: '3ca6f0cf3aa6b2d72d7aa222aa706d2d9704b38d'
route: full
route_source: pinned
risk: high
review: thorough
review_source: pinned
lenses_ran: [blind-hunter, edge-case-hunter, verification-gap, intent-alignment]
review_loop_iteration: 0
followup_review_recommended: false
context:
  - _bmad-output/initiative-mediastation-mvp/architecture-mediastation/architecture-mediastation.md
warnings: []
deferred:
  - summary: >-
      Start kafelka programu z `Moonlight.exe` po restarcie nie zamyka klienta, którego nie przejął żaden wpis.
    evidence: |-
      Obcego klienta zamyka tylko MoonlightHost przy swoim `StartApp`; kafelek programu startuje przez NativeAppHost. Dotyczy klienta z linią spoza
      katalogu, z komputera ukrytego albo bez okna strumienia. Intencja i macierz (H1) mówią o `StartApp` wpisu `moonlight`.
    location: >-
      src/MediaStation.Core/Orchestrator/Orchestrator.MoonlightClient.cs
    severity: low
  - summary: >-
      Ogólne bloki `catch` hostów zapisują w logu cały wyjątek, nie tylko jego typ.
    evidence: |-
      `LogSearchFailed`, `moonlightProbeFailed`, `moonlightWatchFailed` i `Fail(command, ex)` były przed 3.12. Nie znaleziono drogi, którą tekst takiego
      wyjątku ma ścieżkę programu; wyjątek startu procesu ma już tylko typ.
    location: >-
      src/MediaStation.App/Hosts/ProcessAppHost.cs
    severity: low
  - summary: >-
      Druga gra wybrana, gdy pierwsza czeka na koniec klienta, dostaje `Busy` zamiast ją zastąpić.
    evidence: |-
      Reguła z 3.6 (`_request is not null` daje `Busy`) jest bez zmian; nowsza decyzja o kafelku anuluje czekającą grę.
    location: >-
      src/MediaStation.Core/Orchestrator/Orchestrator.MoonlightSession.cs
    severity: low
  - summary: >-
      Host `native` zapisuje w logu pełną ścieżkę programu, także kafelka programu Moonlight.
    evidence: |-
      DW-NEW-3.12-1 w `deferred-work.md`; reguła DW-660 obejmuje w 3.12 tylko MoonlightHost.
    location: >-
      src/MediaStation.App/Hosts/Native
    severity: low
---

<intent-contract>

## Intent

**Traces:** E03-REQ-15, OKR-2, INV-4, INV-5, INV-8

**Problem:** Od 3.6 tylko start gry zamyka klienta sesji. Kafelek całej aplikacji, dawny wpis, kafelek programu z `Moonlight.exe` i klient sprzed restartu mogą działać obok siebie, a po restarcie MediaStation nie odzyskuje gry (DW-308). MoonlightHost zapisuje też w logu pełną ścieżkę programu (DW-660).

**Approach:** Orchestrator zna każdy wpis z klientem Moonlight, zamyka go bez `quit` i wysyła `StartApp` dopiero po jego `ProcessExited`. Po restarcie MoonlightHost przejmuje klienta `stream <uuid> <gra>` jako sesję, a klienta spoza wpisów zamyka przy najbliższym `StartApp`.

## Boundaries & Constraints

**Always:**
- INV-4, INV-5, INV-8.
- Zamyka Orchestrator. Host zamyka tylko swoją sesję, a przy `StartApp` także klienta, którego nie ma żaden wpis (AD-30).
- Zamknięcie poprzedniego klienta przed nowym startem nigdy nie wysyła `quit`. Dotyczy to każdej drogi, także dawnego wpisu.
- Obowiązuje najnowsza decyzja o pierwszym planie: `transitionId` rozstrzyga, czy czekający start jest aktualny.
- Tytuł gry, nazwa i adres komputera, klucz i ścieżka programu Moonlight nie trafiają do logu, do `ToString()` ani do fixture'ów. Dane w testach są zmyślone.
- Sonda przy starcie niczego nie zamyka.

**Never:**
- Zmiana `apps.json`, `input.json`, `settings.json` albo zapis w danych Moonlight.
- „Zakończ grę” i `replaceRunning` (3.7), przypięta gra i jej chip „W tle” (3.9), odczyt `list --csv` (3.11).
- Zmiana zamykania przez użytkownika: „Zamknij” i „Uruchom ponownie” na dawnym wpisie dalej wysyłają `quit`.
- Adopcja klienta przez host `native` (AD-10).
- Rozpoznanie innego pliku Moonlight albo samej nazwy pliku (ryzyko przyjęte w AD-30). Naprawa DW-662 i DW-663 (backlog).
- Uruchomienie aplikacji, Moonlight, żywego checku albo sondy.

## I/O & Edge-Case Matrix

Wiersze M, K i T sprawdza Orchestrator z fałszywymi portami, a wiersze A i H host z zastępczym procesem. Każdy wiersz ma ID E03-REQ-15.

| ID | Scenario | Input / State | Expected Output / Behavior | Error Handling |
|----|----------|--------------|---------------------------|----------------|
| M1 | Gra po kafelku programu | Kafelek w `Background`, wynik `stream` | `StopApp` kafelka po odpowiedzi komputera; `SetAppRegistry` i `StartApp` sesji dopiero po `ProcessExited`; kafelek `NotRunning` | -- |
| M2 | Gra bez startu | Kafelek w `Background`; `conflict`, komputer wyłączony, bez pary albo brak odpowiedzi w 2 s | Brak `StopApp` i `StartApp`; kafelek dalej w `Background` | `gameResult` jak w 3.6 |
| M3 | Kafelek programu po grze | Sesja w `Background`, `launchApp` kafelka | `StopApp` sesji, potem `StartApp` kafelka; koniec oczekiwany, bez komunikatu i bez oceny końca | -- |
| M4 | Cała aplikacja, „Otwórz Moonlight”, dawny wpis | Klienta ma kafelek programu, sesja albo inny z tych wpisów; każda para w obie strony | Jeden `StopApp`, potem `StartApp`; nowy kafelek ma do tego czasu `NotRunning` | -- |
| M5 | Zamykany dawny wpis | Dawny wpis w `Background`, start innego klienta | `StopApp` z `Disconnect: true` | -- |
| M6 | Restart nieudanego wpisu | Wpis `Failed`, `RestartApp` albo „Otwórz Moonlight”, a klienta ma inny wpis | `StartApp` dopiero po końcu obu klientów | jak T1 |
| K1 | Kto jest klientem | `native`: ta sama ścieżka, inna wielkość liter, z argumentami | Klient | -- |
| K2 | Kto nie jest klientem | `native` z innym plikiem, z samą nazwą pliku, program ze Sklepu, `web` | Brak `StopApp`; start od razu jak dziś | -- |
| K3 | Zmiana wpisu w czasie działania | Kafelek ruszył z `Moonlight.exe`, potem `setProgram` albo inny program Moonlight | Działający proces dalej jest klientem do swojego końca | -- |
| T1 | Nieudane zamknięcie | Minie termin `Stopping` | Brak `StartApp` teraz i po spóźnionym `ProcessExited`; poprzedni wpis `Failed` | Gra: `gameResult{appCloseFailed}`; „Otwórz Moonlight”: linia `openFailure` |
| T2 | Home w czasie czekania | Home przed `ProcessExited` | Start anulowany; poprzedni klient kończy się | Gra: `cancelled`; kafelek: `IgnoredIntent` w logu |
| T3 | Nowsza decyzja | W czasie czekania `launchApp` innego kafelka albo `launchGame` | Rusza tylko ostatni wybór | -- |
| T4 | Ukrycie albo usunięcie czekającego kafelka | `setTileHidden` albo `removeTile` przed `ProcessExited` | Brak `StartApp` | -- |
| T5 | Klient pojawia się w czasie czekania | `AppWindowAttached` innego wpisu z klientem | Ten klient też dostaje `StopApp`; `StartApp` po końcu wszystkich | -- |
| A1 | Adopcja sesji | Start MediaStation; żyje `stream <uuid> <gra>` z oknem `SDL_app`; grę zna katalog | `AppWindowAttached` sesji z celem; sesja `Background`; `launchGame` tej gry wraca do okna bez `StartApp` | -- |
| A2 | Linia spoza katalogu | Nieznany uuid albo tytuł, ukryty komputer, brak okna strumienia | Brak adopcji; proces żyje do następnego startu | bez okna: wpis `moonlightAdoptionSkipped` jak dziś, bez tytułu; inne przypadki: bez wpisu |
| A3 | Powrót po adopcji | Home z przejętej gry albo jej koniec | Fokus na kafelku komputera na ekranie głównym, bez otwarcia ekranu komputera | -- |
| A4 | Dwaj klienci po restarcie | Drugi wpis zgłasza adopcję innego procesu, gdy klient już działa | Drugi dostaje `StopApp` z `Disconnect: true` | ten sam `rootPid`: jak dziś |
| A5 | Start przed końcem sondy | `launchGame` innej gry, a sonda przejmuje starego klienta | Core w `Starting` pomija okno z innym celem; host zamyka starego klienta i uruchamia nowego | -- |
| H1 | Obcy klient | `StartApp` dowolnego wpisu `moonlight`; żyje klient bez znanej linii albo bez okna strumienia | Host zamyka go bez `quit`, czeka na koniec, potem jeden nowy proces | -- |
| H2 | Obcy klient się nie kończy | Proces żyje po zamknięciu i zabiciu | Brak nowego procesu | `CommandFailed`, `moonlightStartFailed{previousStillRuns}` |
| H3 | Pomocnicze procesy | Żyje `Moonlight.exe quit`, `list` albo `pair`, albo inny plik | Host ich nie rusza | -- |
| H4 | Lista procesów nieczytelna | WMI rzuca wyjątek | Start idzie jak dziś | wpis `moonlightAdoptionSearchFailed` jak dziś |
| L1 | Log (DW-660) | Udany start, brak pliku, wyjątek startu, `quit` | Sama nazwa pliku z argumentami, typ wyjątku, źródło programu; żadnej ścieżki | -- |

</intent-contract>

## Code Map

Core, `src/MediaStation.Core/`:
- `Contracts/AppCommands.cs` -- `StopApp(CmdId, AppId)`, `ProbeExisting(CmdId, AppId)`. Wzór pola poza kontraktem i logiem: `[JsonIgnore] … { get; init; }` w `FindMoonlightProgram` (`Contracts/MoonlightProgramMessages.cs`).
- `Contracts/Messages.cs` -- `AppWindowAttached`; opcjonalne pole dodaj jak `OtherHwnds`.
- `Orchestrator/Orchestrator.MoonlightSession.cs` -- `_session`, `_target`, `_request`, `SessionClientAlive`, `OnStartAnswer`, `StartGame`, `FailRequest`, `RememberOwnGame`, `CloseSession`, `HideAfterSession` (wzór oczekiwanego końca: `RememberOwnGame("", 0)`, `_end = null`, `CloseSession`), `SettleGame` (wzór czekania i anulowania), `Finish`, `ReturnIdOf`.
- `Orchestrator/Orchestrator.Launch.cs` -- `Launch` (gałąź `NotRunning`), `OnOpenMoonlight`; `AnotherAppIsActive` odrzuca start, gdy inna aplikacja jest w `Starting` albo `Foreground`, i to zostaje.
- `Orchestrator/Orchestrator.Stop.cs` -- `OnStop`, `OnStopped` (gałąź `Restart` wysyła `StartApp` z `TransitionId` decyzji), `PendingStop`.
- `Orchestrator/Orchestrator.Attach.cs` -- `OnAppWindowAttached`, `OnAdopt`, `OnLateWindow`. `Orchestrator.Startup.cs` -- `OnOrchestratorStarted` pomija dziś `_session` przy sondach.
- `Orchestrator/Orchestrator.Timers.cs` -- termin `Stopping`: `EnterFailed`, potem `StopFailed`. `Orchestrator.Failures.cs` -- `OnProcessExited`, `EnterFailed`, `EnterNotRunning`.
- `Orchestrator/Orchestrator.MoonlightProgram.cs` -- `_program?.Exe`, `_inUse` (ścieżka dana portowi), `_openFailure`. `Moonlight/MoonlightProgram.cs` -- `MoonlightProgramRules.SamePath` i `IsProgramPath`: użyj ich, nie pisz drugiego porównania.
- `Orchestrator/Orchestrator.cs` -- `Handle`: kolejność kroków `Settle…`; `_computers` ma zapamiętane gry już w konstruktorze.
- `Config/AppsConfig.cs` -- `MoonlightApp` (`IsAppMode`, `IsSession`), `NativeApp`, `StoreApp`.

App, `src/MediaStation.App/`:
- `Hosts/Moonlight/MoonlightHost.cs` -- `StartCoreAsync`, `ProbeCore`, `TryAdopt`, `StopSessionAsync` (gałąź bez `quit`), `CloseTarget`, `StartQuit`, `FailWith`, `Session`, `RedactedGame`.
- `Hosts/Moonlight/MoonlightCli.cs` -- `SplitCommandLine`, `IsStreamOf`, `AdoptionRoots`, `AppModeAdoptionRoots`, `HostEnabledFields`.
- `Hosts/ProcessAppHost.cs` -- `TryReportExisting`, `ReportAdoptedSession` (zgłasza każdą przejętą sesję wpisu, bez sprawdzenia celu), `RegisterForStartAsync`, `OpenCandidate`, `TryPostWindow`. `Hosts/ProcessTreeStop.cs` -- `CloseThenKillAsync`.
- `CompositionRoot.cs` -- `moonlightExe` (l. 474), `CreateMoonlightHost`.
- Tylko do odczytu: `Hosts/Native/NativeAppHost.cs` i `NativeAdoption.cs` (stop bez `quit`, odmowa adopcji klienta Moonlight), `web/shell/src/focus.ts` (`applyFocusRequest`: `gameId: null` stawia fokus na kafelku komputera).

Testy, `tests/MediaStation.Core.Tests/`: `OrchestratorGameSessionTests.cs` (rig `Ready`, `Launch`, `Ask`, `Reply`, `Attach`), `OrchestratorMoonlightAppModeTests.cs`, `OrchestratorMoonlightAdoptionTests.cs`, `OrchestratorMoonlightProgramTests.cs`, `MoonlightHostTests.cs` (rig `Client(pid, exe, commandLine, window)`, `QuitStarts`, `Starts`), `MoonlightCliTests.cs`, `MoonlightPrivacyTests.cs`, `CoreMessageContractTests.cs`.

Narzędzia: `tools/check-moonlight-host.ps1` (`Get-NoClientProblems` i jego self-testy, opis M3), `tools/check-home-s10.ps1` (l. 1017, fixture `clientExe`), `tools/coverage-map.json` (`check-moonlight-host#M3` nazywa test i pole `clientExe`).

## Tasks & Acceptance

**Execution:**
- [x] `src/MediaStation.Core/Contracts/AppCommands.cs`, `Messages.cs` -- dodaj `StopApp.Disconnect` (domyślnie `false`), `ProbeExisting.Games` (`[JsonIgnore]`, `hostId`, `gameId`, uuid, tytuł; `ToString()` bez tytułu) i `AppWindowAttached.Game` (`{ hostId, gameId }`, domyślnie `null`) -- host nie zna katalogu, a Core nie zna procesów.
- [x] `src/MediaStation.Core/Orchestrator/Orchestrator.MoonlightClient.cs` (nowy) -- jedno miejsce reguły: kto jest klientem, kto ma żywego klienta, zamknięcie pozostałych, czekający start kafelka i jego krok `Settle` -- wszystkie drogi startu mają jedną regułę.
- [x] `src/MediaStation.Core/Orchestrator/Orchestrator.Launch.cs`, `Orchestrator.Stop.cs`, `Orchestrator.cs`, `Orchestrator.Settings.cs`, `Orchestrator.MoonlightProgram.cs` -- start kafelka i restart idą przez tę regułę; ukrycie i usunięcie anulują czekający start; nieudane „Otwórz Moonlight” ustawia `_openFailure` -- M3–M6, T1–T5.
- [x] `src/MediaStation.Core/Orchestrator/Orchestrator.MoonlightSession.cs` -- `OnStartAnswer` i `SettleGame` czekają na koniec wszystkich klientów, nie tylko sesji -- M1, M2, T1.
- [x] `src/MediaStation.Core/Orchestrator/Orchestrator.Startup.cs`, `Orchestrator.Attach.cs` -- sonda sesji z grami nieukrytych komputerów (bez gier brak sondy), cel sesji z `Game`, wyrównanie `_entries`, powrót bez `origin`, druga adopcja zamykana -- A1–A5.
- [x] `src/MediaStation.App/Hosts/Moonlight/MoonlightCli.cs`, `MoonlightHost.cs`, `src/MediaStation.App/Hosts/ProcessAppHost.cs` -- adopcja sesji po grach z sondy, sprawdzenie celu przejętej sesji przy starcie, zamknięcie obcych klientów przed startem, `Disconnect` bez `quit` -- A1, A2, A5, H1–H4, M5.
- [x] `src/MediaStation.App/Hosts/Moonlight/MoonlightHost.cs`, `MoonlightCli.cs`, `src/MediaStation.App/CompositionRoot.cs` -- log bez ścieżki programu (tabela w Design Notes) -- DW-660.
- [x] `tests/MediaStation.Core.Tests/OrchestratorMoonlightClientTests.cs` (nowy) i istniejące testy Orchestratora -- każdy wiersz M, K, T i A po stronie Core; w tym test „kafelek programu z tym plikiem i gra” (note 12 z 3.8).
- [x] `tests/MediaStation.Core.Tests/MoonlightHostTests.cs`, `MoonlightCliTests.cs`, `MoonlightPrivacyTests.cs`, `CoreMessageContractTests.cs` -- wiersze A, H i L; test, że żadna droga zamknięcia poprzedniego klienta nie daje `QuitStarts`; nowe pola w obie strony. Testy, które dziś wymagają drugiego `stream` obok klienta bez okna, pełnej ścieżki albo braku drugiego odczytu procesów, opisują nową regułę.
- [x] `tools/check-moonlight-host.ps1`, `tools/check-home-s10.ps1`, `tools/coverage-map.json` -- pola logu po DW-660 i nowa nazwa testu M3 -- check nie może czytać pola, którego nie ma.
- [x] `_bmad-output/initiative-mediastation-mvp/architecture-mediastation/architecture-mediastation.md` -- dopisz `[zbudowane, ticket 3.12, <data> (auto)]` w AD-30 („Po restarcie MediaStation”, „Jeden klient naraz”, „Kafelek programu z `Moonlight.exe`”) i w AD-5 („Zmiana w initiative-shell-moonlight-settings”) -- tylko znaczniki, bez zmiany reguł.
- [x] `_bmad-output/initiative-mediastation-mvp/deferred-work.md` -- DW-308 i DW-660: rozstrzygnięcie i `status: done <data>`; nowy `DW-NEW-3.12-1` (low, owner `backlog`): host `native` zapisuje pełną ścieżkę programu.

**Acceptance Criteria:**
- E03-REQ-15: WHEN użytkownik uruchamia dowolny wpis z klientem Moonlight, a inny wpis ma żywego klienta, Orchestrator shall wysłać `StartApp` dopiero po `ProcessExited` każdego takiego wpisu.
- E03-REQ-15: WHILE poprzedni klient się zamyka, the system shall nie uruchomić procesu `Moonlight.exe quit` w żadnej drodze z macierzy.
- E03-REQ-15: WHEN użytkownik zamyka albo restartuje dawny wpis, MoonlightHost shall wysłać `quit <host>` jak dziś.
- E03-REQ-15: WHEN MediaStation startuje, a działa klient z linią znanej gry, the system shall pokazać tę grę jako sesję w tle i mieć jeden proces klienta po następnym starcie.
- INV-4, INV-5, INV-8: the system shall zostawić `apps.json`, `input.json`, `settings.json` i dane Moonlight bez zmian.
- DW-660: WHEN MoonlightHost pisze do logu, the system shall nie zapisać folderu programu, tekstu wyjątku, tytułu gry ani nazwy komputera z katalogu.
- OKR-2: WHEN biegną testy .NET bez `Desktop`, `npm test` i `npm run test:edge`, the system shall przejść je z kodem 0.

## Implementation Notes

Etap dev na ALDER (`B760 Pro RS/D4`), 2026-12-28, bez subagentów implementacji (bieg `full`).

**Pliki.** Nowe: `Orchestrator.MoonlightClient.cs`, `tests/MediaStation.Core.Tests/OrchestratorMoonlightClientTests.cs`. Zmienione w Core: `AppCommands.cs`, `Messages.cs`, `Orchestrator.cs`, `Orchestrator.Launch.cs`, `Orchestrator.Stop.cs`, `Orchestrator.MoonlightSession.cs`, `Orchestrator.Attach.cs`, `Orchestrator.Startup.cs`. W App: `ProcessAppHost.cs`, `MoonlightHost.cs`, `MoonlightCli.cs`, `CompositionRoot.cs`.

**Decyzje (auto).**
- `Orchestrator.Settings.cs` i `Orchestrator.MoonlightProgram.cs` zostają bez zmian. Czekający start ocenia jeden krok `SettleClientStart` po każdym komunikacie, więc widzi też ukrycie, usunięcie i zmianę programu.
- Core pomija adopcję sesji bez `Game` albo z grą, której nie ma w katalogu: bez celu sesji nie ma czego pokazać.
- `restartApp` wpisu z klientem czeka na innego klienta tak jak `launchApp`; nowsza decyzja albo nowy restart go zastępuje.
- `MoonlightCli.HostEnabledFields` dostaje wybór użytkownika i `moonlightExe` osobno, bo `programSource` je rozróżnia.
- `appLaunch.commandLine` ma samą nazwę pliku z argumentami; `workingDirectory` znika z `appLaunch` i `moonlightQuit`.
- Dawny wpis dalej zapisuje `host` z `apps.json` w logu jak dziś.

**Zaskoczenia.** `appWindowAttached` ma w JSON nowe pole `game`; test kontraktu z dokładnym JSON opisuje teraz ten kształt. `stopApp` pisze `disconnect` tylko przy `true`, więc test regresji stron zostaje bez zmian. Host czyta okna przed zamknięciem obcego klienta tylko wtedy, gdy jest co przejąć albo zamknąć, bo inaczej odczyt okien przy przejęciu przestaje być pierwszy (testy `HostSessionRaceTests`).

**Po przeglądzie.** Sonda może przejąć klienta w czasie, gdy start zamyka obcych. Host czyta więc sesję wpisu przed procesami sesji i nie zabija klienta, który w międzyczasie stał się sesją. `moonlightStartFailed` z `previousStillRuns` ma `pid`.


## Plan Change Log

## Review Triage Log

### 2026-12-28 — Review pass
- verdicts: 50 findings — high 0, medium 2, low 44, false 4, maybe-false 0
- findings:
  - `[medium]` `[patch]` B1: wolna sonda przejmuje starego klienta w czasie jego zamykania przez start i start nowej gry pada — potwierdził to czerwony `A_probe_racing_a_start_gives_one_session_and_no_process_start`; host czyta sesję wpisu przed procesami sesji i nie zabija klienta, który w międzyczasie stał się sesją
  - `[low]` `[reject]` B2: dwie gry o tym samym tytule, start drugiej przed faktem adopcji kończy się terminem — dwie gry o tym samym tytule na jednym komputerze są rzadkie i sam Moonlight ich nie rozróżnia; naprawa wymaga porównania tytułów w Core
  - `[low]` `[defer]` B3: kafelek programu po restarcie działa obok klienta, którego nikt nie przejął — wpis 1 w `deferred`
  - `[low]` `[reject]` B4: przed pierwszym wyszukiwaniem Core nie zna folderu domyślnego — tylko sekundy po starcie, bez `moonlightExe` i wyboru; decyzja planu; naprawa dodaje Core drugą drogę do ścieżki
  - `[low]` `[reject]` B5: klient, którego nie da się otworzyć, jest pomijany bez wpisu — WMI nie zwraca linii procesu bez praw, więc żywy klient z listy otwiera się; naprawa wymaga drugiego odczytu procesów
  - `[low]` `[patch]` B6: obcy klient, który przeżył zabicie, nie ma diagnozy — `moonlightStartFailed` z `previousStillRuns` ma teraz `pid`; test H2 go sprawdza
  - `[low]` `[reject]` B7: powód `unknownLine` myli przy klientach ze znaną linią — tylko etykieta w logu; nowe wartości to nowe gałęzie
  - `[low]` `[reject]` B8: który klient zostaje po restarcie, zależy od kolejności sond — dwóch klientów przy restarcie jest tylko po ręcznym starcie; plan A4 mówi, że drugi dostaje `StopApp`
  - `[low]` `[reject]` B9: adopcja zależy od gier w pamięci przy starcie — plan A1: grę zna katalog, a jego pamięć trwa między uruchomieniami
  - `[low]` `[reject]` B10: czekający start kafelka nie ma sygnału na ekranie — decyzja planu: kafelek zostaje `NotRunning`, aby termin `Starting` nie biegł; czekanie trwa zwykle około sekundy
  - `[low]` `[reject]` B11: restart znika bez `IgnoredIntent`; restart dawnego wpisu wysyła `quit` — nowsza decyzja wygrywa; `quit` przy „Uruchom ponownie” to intencja („Never”)
  - `[low]` `[reject]` B12: każdy start płaci odczyt procesów i dzieli termin okna — decyzja planu: jeden odczyt na `StartApp`; zamknięcie mieści się w `HostStopBudget`
  - `[low]` `[defer]` B13: tekst wyjątku dalej trafia do logu w ogólnych blokach — wpis 2 w `deferred`
  - `[low]` `[patch]` B14: kontrola ścieżki w M3 rozróżnia wielkość liter — `IndexOf` z `OrdinalIgnoreCase`
  - `[low]` `[patch]` B15: podwójny znacznik w AD-30; nowe pola kontraktów poza architekturą — znacznik scalony; pola kontraktów idą w `Open` handoffu, bo plan pozwala tylko na znaczniki
  - `[low]` `[reject]` B16: plan nie pokazuje weryfikacji — dotyczy pliku planu w trakcie biegu, bez wady w kodzie
  - `[medium]` `[patch]` E1: sonda sesji rejestruje starego klienta w czasie zamykania — jak B1
  - `[low]` `[reject]` E2: `OpenCandidate` zwraca `null` dla żywego klienta — jak B5
  - `[low]` `[reject]` E3: Core odrzuca przejętą sesję, a host ją trzyma — tylko gdy katalog zmieni się w sekundach między startem a sondą; `StopApp` z sondy łamie A2
  - `[low]` `[reject]` E4: komputer ukryty między sondą a faktem adopcji — okno to sekundy po starcie, bez użytkownika w ustawieniach
  - `[low]` `[reject]` E5: brak folderu domyślnego przed wyszukiwaniem — jak B4
  - `[low]` `[reject]` E6: dwie gry o tym samym tytule, adopcja bierze pierwszą — jak B2; plan mówi „pierwsza z listy”
  - `[low]` `[defer]` E7: kafelek programu nie zamyka obcego klienta — jak B3
  - `[low]` `[defer]` E8: `launchGame` w czasie czekania gry dostaje `Busy` — wpis 3 w `deferred`
  - `[low]` `[defer]` E9: tekst wyjątku w ogólnych blokach — jak B13
  - `[low]` `[patch]` V1: brak testu „Otwórz Moonlight” z ukrytym kafelkiem — test `Open_Moonlight_works_while_the_tile_of_the_whole_app_is_hidden`
  - `[low]` `[patch]` V2: brak testu restartu zastąpionego nowszym wyborem — test `A_newer_choice_during_a_restart_takes_the_place_of_the_restart`
  - `[low]` `[patch]` V3: brak testu adopcji w drugiej kolejności — test `A_second_client_that_is_adopted_after_the_session_is_disconnected`
  - `[low]` `[patch]` V4: brak asercji `UnmuteProcessTree` przed zamknięciem — asercja kolejności w `Every_client_closes_before_the_next_one_starts_with_no_quit`
  - `[low]` `[patch]` V5: brak testu klienta `Failed` z żywym procesem — test `A_failed_client_with_a_live_process_ends_before_the_next_start`
  - `[low]` `[patch]` V6: brak testu ponownej próby po nieudanym zamknięciu — test `A_new_choice_after_a_failed_close_tries_the_close_again`
  - `[low]` `[patch]` V7: brak testu startu kafelka w czasie oceny końca sesji — test `A_tile_start_while_the_end_of_the_session_is_asked_about_waits_for_its_exit_and_gives_no_outcome`
  - `[low]` `[patch]` V8: brak testu fokusu po grze otwartej po adopcji — test `After_a_game_that_the_user_opened_the_focus_goes_to_that_game_again`
  - `[low]` `[patch]` V9: brak testu klienta z programu znalezionego przez wyszukiwanie — test `The_program_that_the_search_found_makes_its_tile_a_client`
  - `[low]` `[patch]` V10: brak testu tego samego tytułu na innym komputerze — trzeci wiersz `A_session_start_takes_over_the_adopted_client_of_its_own_game_only`
  - `[low]` `[patch]` V11: A5 sprawdzone tylko w połowie — test `A_start_takes_the_adopted_window_of_its_own_game_only`
  - `[low]` `[patch]` V12: brak testu dwóch klientów jednego wpisu — test `A_start_takes_over_one_of_two_clients_of_the_entry_and_closes_the_other`
  - `[low]` `[defer]` I1: host `native` zapisuje ścieżkę programu Moonlight — wpis 4 w `deferred`, DW-NEW-3.12-1
  - `[false]` `[reject]` I2: log dawnego wpisu ma `host` i tytuł — pochodzą z `apps.json`, nie z katalogu, a kryterium DW-660 mówi o katalogu; tytuł sesji jest dalej ukryty
  - `[low]` `[defer]` I3: tekst wyjątku w ogólnych blokach — jak B13
  - `[low]` `[reject]` I4: test prywatności sprawdza tylko folder — ukrycie tytułu sesji sprawdzają testy z 3.6, a nowy kod nie zapisuje nazw komputerów
  - `[false]` `[reject]` I5: sonda przy starcie prowadzi do zamknięcia — sonda niczego nie zamyka; zamyka Orchestrator według A4
  - `[low]` `[reject]` I6: zależność od kolejności sond — jak B8
  - `[false]` `[reject]` I7: host zamyka więcej niż „klienta spoza wpisów” — klient, którego nie trzyma żadna sesja i którego ten start nie przejmuje, nie jest klientem żadnego wpisu; znane zamyka wcześniej Orchestrator
  - `[low]` `[defer]` I8: obcy klient między restartem a startem kafelka programu — jak B3
  - `[low]` `[reject]` I9: adopcja zależy od pamięci katalogu — jak B9
  - `[low]` `[reject]` I10: `alder` w fixture'ach — zastępcza nazwa istniejącego riga sprzed 3.12
  - `[low]` `[reject]` I11: czekający kafelek bez migawki — jak B10
  - `[false]` `[reject]` I12: DW-660 zamknięte mimo hosta `native` — `resolution` mówi, że `native` nie jest objęty, i wskazuje DW-NEW-3.12-1
  - `[low]` `[reject]` I13: brak testu od restartu do liczby procesów — wymaga żywego Moonlight; punkt żywy przy odbiorze epiki na UM760

## Design Notes

Decyzje planu, 2026-12-28 (auto):

- **Kto jest klientem.** Wpis `moonlight`, albo `native` z pełną ścieżką równą programowi, który Core daje hostom: `_inUse`, a bez niego wybór z preferencji, a bez niego `settings.json`. Dopóki pierwsze wyszukiwanie nie da odpowiedzi, a żadnej z tych ścieżek nie ma, Core nie zna folderu domyślnego i `native` nie jest klientem. Przy każdym `StartApp` wpisu `native` zapamiętaj wynik dla tego uruchomienia (K3).
- **Żywy klient.** `Starting`, `Foreground`, `Background`, `Stopping` albo `Failed` ze znanym procesem, `StopFailed` lub `LateWindowExpected`.
- **Czekający start.** Najwyżej jeden: `{ appId, transition, tried }`. Nowy kafelek zostaje `NotRunning`, więc termin `Starting` nie biegnie w czasie zamykania. Krok po każdym komunikacie:

  ```text
  inny transitionId, brak wpisu, usuwany albo ukrywany → anuluj (IgnoredIntent)
  klient z `tried` ma Failed i StopFailed              → porzuć start
  jest żywy klient, który nie jest Stopping            → StopApp(Disconnect), dodaj do `tried`
  jest klient Stopping                                 → czekaj
  brak klienta, wpis NotRunning, nic nie jest aktywne  → StartApp z tym transitionId
  ```

  Gra używa tej samej pętli zamykania, a jej czekanie zostaje w `_request`. Spóźniony `ProcessExited` po porzuceniu niczego nie uruchamia. Ponowne OK to nowa decyzja z pustym `tried`, więc próbuje zamknąć jeszcze raz.
- **`Disconnect`.** Bez pola host nie odróżni zastąpienia klienta od „Zamknij”, a dawny wpis wysłałby `quit`. Host prowadzi taki stop gałęzią sesji: `WM_CLOSE` do okna strumienia albo okna Qt, potem zabicie drzewa. Host `native` pomija pole.
- **Adopcja sesji.** Host porównuje `uuid` i cały tytuł z grami z sondy i pomija linię, którą ma dawny wpis. Dwie gry z tym samym tytułem na jednym komputerze: pierwsza z listy. Po adopcji sesji Core nie wysyła `ActivateWindow` i nie zmienia pierwszego planu; obowiązuje dzisiejszy `OnAdopt`. `focusRequest` ma `gameId: null`, dopóki użytkownik nie uruchomi gry z ekranu.
- **Obcy klient.** Jeden odczyt procesów na `StartApp`, użyty też do adopcji. Kandydat to korzeń z plikiem programu, który nie jest sesją tego hosta, nie jest klientem do przejęcia przez ten start i nie ma komendy `quit`, `list` ani `pair`. Host zamyka go przez `CloseThenKillAsync` w pozostałym czasie na okno. Log: `moonlightForeignClientClosed { appId, pid, reason, graceful }`, `reason` to `unknownLine` albo `noStreamWindow`, bez linii poleceń.
- **DW-660.**

  | Wpis | Dziś | Po zmianie |
  | --- | --- | --- |
  | `appLaunch` | `commandLine` z pełną ścieżką, `workingDirectory` | `commandLine` = `Moonlight.exe` i argumenty; bez `workingDirectory` |
  | `moonlightQuit` | `workingDirectory` | bez tego pola |
  | `moonlightStartFailed` | `path`; `error` = tekst wyjątku | `programSource: given` albo `default`; `error` = nazwa typu wyjątku |
  | `moonlightHostEnabled` | `clientExe` | `programSource: choice`, `settings`, `default` albo `null`, w kolejności `moonlightExe` z `CompositionRoot` |

  Reguła nie obejmuje hosta `native`: jego ścieżka to diagnoza dowolnego programu, a checki i fixture'y ją czytają. Ryzyko nazwy konta zapisuje `DW-NEW-3.12-1`.
- **Granice bez zmian.** Proces, którego ścieżki WMI nie podaje (podwyższone uprawnienia), nie jest widoczny. Klient starego programu po zmianie programu i restarcie to DW-663.

## Verification

Każdy przebieg testów (także `npm run contracts` i self-testy) trzyma mutex `Local\MediaStation.Gate` od początku do końca, w jednym procesie PowerShell w tle, z limitem 90 min. Gdy mutex jest zajęty, uruchom tę samą komendę ponownie; po trzeciej próbie status `blocked`. Przed każdym przebiegiem sprawdź `list_queued_prompts` i `C:\Users\fpiec\mediastation\.leads\gate-priority.md`. Pełny wynik zapisz do logu, który podaje brief. Pełna bramka (`tools/run-gates.ps1`) biegnie tylko przy scaleniu i w CI; ten plan jej nie uruchamia.

**Commands:**
- `dotnet test --filter "Category!=Desktop"` -- expected: kod 0; zielone `OrchestratorMoonlightClientTests`, `OrchestratorGameSessionTests`, `OrchestratorMoonlightAdoptionTests`, `MoonlightHostTests`, `MoonlightCliTests`, `MoonlightPrivacyTests` i `CoreMessageContractTests`.
- `npm ci` (w `web/`, gdy brak `node_modules` albo zmienił się lockfile) -- expected: kod 0.
- `npm run contracts` (w `web/`) -- expected: kod 0; typy mają nowe pola opcjonalne i nie mają `Games`.
- `npm run typecheck` (w `web/`) -- expected: kod 0.
- `npm test` (w `web/`) -- expected: kod 0.
- `npm run build:shell` (w `web/`) -- expected: kod 0.
- `npm run test:edge` (w `web/`) -- expected: kod 0.
- `powershell -NoProfile -ExecutionPolicy Bypass -File tools/check-moonlight-host.ps1 -SelfTest` -- expected: kod 0.
- `powershell -NoProfile -ExecutionPolicy Bypass -File tools/check-home-s10.ps1 -SelfTest` -- expected: kod 0.
- `powershell -NoProfile -ExecutionPolicy Bypass -File tools/test-coverage-map.ps1` -- expected: bez `-InventoryDir` tylko linie o braku inwentarza (`no inventory for runner …`), bez innego `FAIL`; istnienie i wynik testu z nową nazwą sprawdza bramka scalenia.
- `git diff --name-only <baza> HEAD -- apps.json input.json settings.json` -- expected: pusty wynik.

**Live (not-applicable: live checks off):**
- Restart MediaStation w trakcie gry: po starcie gra jest w tle, OK wraca do jej okna, a w systemie jest jeden proces klienta. Best-effort na UM760, przy odbiorze epiki.
- Kafelek programu Moonlight w tle, potem start gry i odwrotnie: poprzednie okno znika przed nowym, a gra na komputerze działa dalej. Best-effort na UM760, przy odbiorze epiki.
- `tools/check-moonlight-host.ps1` z nowymi polami logu (M3). Tylko żywy bieg.

## Auto Run Result

Status: built

Etap dev na ALDER (płyta `B760 Pro RS/D4`, Windows 11 Home), 2026-12-28, baza `3ca6f0cf3aa6b2d72d7aa222aa706d2d9704b38d`.

**Zmiana.** MediaStation ma najwyżej jednego klienta Moonlight. Orchestrator zamyka poprzedniego klienta bez `quit` i wysyła `StartApp` dopiero po jego `ProcessExited`. Po restarcie przejmuje klienta `stream <uuid> <gra>` jako sesję w tle, a MoonlightHost zamyka obcego klienta przed startem. Log hosta nie ma ścieżki programu (DW-660).

**Pliki.**
- `Orchestrator.MoonlightClient.cs` (nowy) -- reguła jednego klienta i czekający start.
- `AppCommands.cs`, `Messages.cs` -- `StopApp.Disconnect`, `ProbeExisting.Games`, `AppWindowAttached.Game`.
- `Orchestrator.cs`, `Orchestrator.Launch.cs`, `Orchestrator.Stop.cs`, `Orchestrator.MoonlightSession.cs`, `Orchestrator.Attach.cs`, `Orchestrator.Startup.cs` -- wszystkie drogi startu, adopcja sesji i drugiej kopii.
- `MoonlightHost.cs`, `MoonlightCli.cs`, `ProcessAppHost.cs`, `CompositionRoot.cs` -- adopcja po grach, obcy klient, `Disconnect`, log bez ścieżki.
- `OrchestratorMoonlightClientTests.cs` (nowy), `MoonlightHostTests.cs`, `MoonlightCliTests.cs`, `MoonlightPrivacyTests.cs`, `CoreMessageContractTests.cs` -- macierz M, K, T, A, H, L.
- `check-moonlight-host.ps1`, `check-home-s10.ps1`, `coverage-map.json` -- pola logu po DW-660.
- `architecture-mediastation.md` (tylko znaczniki), `deferred-work.md` (DW-308 i DW-660 zamknięte, nowy DW-NEW-3.12-1).

**Przegląd (thorough, 4 soczewki, 50 znalezisk).**
- Poprawione: 1 `medium` (wyścig sondy i startu, B1 i E1), 15 `low` (`pid` w `previousStillRuns`, kontrola ścieżki w M3, podwójny znacznik w AD-30, 12 luk w testach).
- Odłożone: 4 wpisy `low` w `deferred` (kafelek programu i obcy klient; całe wyjątki w ogólnych blokach `catch`; `Busy` dla drugiej gry w czasie czekania; ścieżka w logu hosta `native`).
- Odrzucone: pozostałe znaleziska; powód każdego jest w `## Review Triage Log`.

**Przegląd uzupełniający:** `followup_review_recommended: false` (poprawki: `high` 0, `medium` 1, `low` 15).

**Weryfikacja** (mutex `Local\MediaStation.Gate`; logi w `%TEMP%\mediastation-briefs\`).
- `3.12-dev-test-1.log`: błąd kompilacji (`CS7036`, `MoonlightHostTests.cs` 942 i 949); żaden test nie ruszył.
- `3.12-dev-test-2.log`: 8 czerwonych z 8300 (projekt Core): `Start_after_an_adoption_whose_window_is_gone_starts_a_new_stream_and_closes_the_old_client`, `A_stop_during_a_start_that_adopts_fails_the_start_and_starts_nothing(moonlight)`, `A_stop_during_a_start_that_adopts_starts_nothing_when_the_window_read_fails(moonlight)`, `Without_own_websites_the_netflix_session_is_the_one_from_before_ticket_2_1` (2 warianty), `Start_after_an_adopting_probe_reports_the_same_window_without_a_second_search`, `A_probe_racing_a_start_gives_one_session_and_no_process_start`, `Start_whose_reuse_of_an_adopted_session_throws_logs_the_error_and_starts_a_new_stream`.
- `3.12-dev-test-3.log`: 1 czerwony z 9006: `A_probe_racing_a_start_gives_one_session_and_no_process_start` (wyścig, poprawiony).
- `3.12-dev-test-4.log` (`npm test`): 3043 z 3043. `3.12-dev-test-5.log` (`npm run test:edge`): 206 z 206.
- `3.12-dev-test-6.log`: 1 czerwony z 9021: `A_failed_client_with_a_live_process_ends_before_the_next_start` (błąd ustawienia nowego testu, poprawiony).
- `3.12-dev-test-7.log`: `dotnet test --filter "Category!=Desktop"` 9021 z 9021, kod 0.
- `npm ci`, `npm run contracts`, `npm run typecheck`, `npm run build:shell`: kod 0.
- `check-moonlight-host.ps1 -SelfTest`, `check-home-s10.ps1 -SelfTest`: kod 0.
- `test-coverage-map.ps1` bez `-InventoryDir`: kod 1, tylko 64 linie `no inventory for runner`, jak w planie.
- `git diff --name-only` dla `apps.json`, `input.json`, `settings.json`: pusty.
- Punkty żywe: `not-applicable` (`live checks off`).

**Ryzyka.**
- Prawdziwego klienta Moonlight i restartu nie sprawdza żaden test; zostaje odbiór na UM760.
- Sonda, która przejmie klienta w trakcie jego zabijania (po ostatnim sprawdzeniu), dalej może dać błąd startu. Okno jest małe i tylko w pierwszych sekundach po starcie MediaStation.
- Wyjątek WMI przy starcie dalej pozwala na drugiego klienta (H4, jak dziś).
