---
title: 'Użytkownik rozłącza albo kończy grę, a druga gra pyta o zgodę'
type: feature
ticket: '7'
created: '2026-12-28'
status: built
baseline_revision: '29c8eaed5575d8a107175c986c25f76582e5dc86'
route: full
route_source: pinned
risk: high
review: thorough
review_source: pinned
lenses_ran: [blind-hunter, edge-case-hunter, verification-gap, intent-alignment]
review_loop_iteration: 0
followup_review_recommended: true
context:
  - _bmad-output/initiative-mediastation-mvp/architecture-mediastation/architecture-mediastation.md
  - _bmad-output/initiative-shell-moonlight-settings/ux-shell-moonlight-settings/EXPERIENCE.md
  - _bmad-output/initiative-shell-moonlight-settings/ux-shell-moonlight-settings/DESIGN.md
  - _bmad-output/initiative-shell-moonlight-settings/ux-shell-moonlight-settings/mockups/key-moonlight-game.html
warnings: []
deferred:
  - summary: >-
      DW-NEW-3.7-1: „Zakończ grę” sprawdza grę w ostatnim znanym stanie, a nie w świeżym odczycie.
    evidence: |-
      `OnEndGame` porównuje grę z odczytem sprzed najwyżej 20 s; `quit` nie niesie gry, więc może skończyć inną grę niż ta z dialogu.
    location: >-
      src/MediaStation.Core/Orchestrator/Orchestrator.MoonlightEnd.cs (OnEndGame)
    severity: medium
  - summary: >-
      DW-NEW-3.7-2: odmowa prośby o grę nie ma tekstu na ekranie komputera.
    evidence: |-
      `unknownGame` i `busy` nic nie pokazują; UX nie ma tekstu dla tych odmów.
    location: >-
      web/shell/src/focus.ts (applyGameResult)
    severity: low
  - summary: >-
      DW-NEW-3.7-3: sesja zamknięta jako drugi klient po restarcie nie zostawia pamięci własnej gry.
    evidence: |-
      `CloseSecondClient` zamyka sesję, zanim okno strumienia się liczy, więc `RememberOwnGame` nic nie zapisuje. Kod jest z 3.12.
    location: >-
      src/MediaStation.Core/Orchestrator/Orchestrator.MoonlightClient.cs (CloseSecondClient)
    severity: low
---

<intent-contract>

## Intent

**Traces:** E03-REQ-16, E03-REQ-22, E03-REQ-23, OKR-2, INV-8

**Problem:** Pasek sesji ma tylko drogę powrotu do gry. Użytkownik nie może rozłączyć ani zakończyć gry, a start drugiej gry kończy się cichym `conflict`. Okno Qt procesu `quit` zasłania ekran MediaStation (DW-307).

**Approach:** Core dostaje `endGame`, `disconnectGame` i `launchGame{ replaceRunning }`, komendę hosta `QuitGame` i jedną czystą funkcję wyniku zakończenia (AD-30). Shell dostaje dwa przyciski paska, stan „Zamykam…” i dwa dialogi. Host zgłasza okno procesu `quit`, a Core oddaje ekran MediaStation przez WindowManager.

## Boundaries & Constraints

**Always:**
- INV-8 (reszta kontraktu MVP). Obowiązują AD-4, AD-10, AD-15, AD-16, AD-26, AD-29 i AD-30.
- `quit` sesji ma tylko dwie drogi: potwierdzone „Zakończ grę” i „Zakończ i uruchom nową”. Żadna inna droga sesji go nie wysyła.
- O wyniku zakończenia decyduje Core z kodu `quit` i z odczytu, który zaczął się po końcu `quit`. Core nie pomija `quit` z powodu `none`.
- Okna podnosi i chowa tylko WindowManager (AD-15). Host tylko zgłasza okno.
- Fokus dialogu stoi na bezpiecznej odpowiedzi. Bezpieczna odpowiedź jest pierwsza. Back znaczy „Anuluj”. Kliknięcie obok nic nie robi.
- `lastOutcome` żyje do kroku, który wysyła `StartApp` następnej gry.
- Klucz klienta, adresy, nazwy komputerów i tytuły gier nie trafiają do logu, do `ToString()` ani do fixture'ów. Do logu mogą trafić `hostId` i `gameId`. Testy używają nazw `TEST-PC-<n>` i `TEST-GAME-<n>`.
- Pole bez wartości ma w kontrakcie jawne `null`. Teksty pochodzą ze słowników `pl` i `en`.

**Never:**
- Przypięte gry, ich menu („Rozłącz”, „Zakończ grę”, „Odepnij”) i linia błędu pod kafelkiem: 3.9.
- Czytnik magazynu: 3.10. Czytnik gier i właściwy argument hosta: 3.11. Tu argumentem `quit` jest ten sam uuid co w `stream`.
- Jeden klient poza sesją, adopcja po restarcie, obcy klient i DW-308: 3.12 (budowany równolegle).
- Zmiana reguł architektury, UX albo specu. Zmiana `apps.json`, `input.json`, `settings.json` i danych Moonlight.
- Zmiana dawnego wpisu z `host` i `app`: dalej kończy grę przy zamknięciu, a jego `quit` ginie po odpowiedzi hosta (AD-10). Dochodzi tylko zgłoszenie okna.
- Zabicie działającego `quit` sesji przed terminem 30 s. Timer w Shell.

## I/O & Edge-Case Matrix

| ID | Scenario | Input / State | Expected Output / Behavior | Error Handling |
|----|----------|--------------|---------------------------|----------------|
| E03-REQ-16 | Rozłącz | sesja w tle, `disconnectGame` | `StopApp` bez `QuitGame`; po końcu klienta `gameResult{disconnect, ok: true}`; brak `lastOutcome`; pasek „Działa: <gra>” | Termin `Stopping`: `appCloseFailed` i linia o nieudanym zamknięciu |
| E03-REQ-16 | Rozłącz obraz bez gry | sesja w tle, `gameEnded: true` | jak wyżej; potem brak paska i brak pamięci własnej gry | — |
| E03-REQ-16 | Prośba bez sensu | brak żywej sesji w tle na tym komputerze albo nieznany `hostId` | `unknownGame`, brak komend zamknięcia | Jeden `gameResult` na `requestId` |
| E03-REQ-16 | Zakończ: stan i kod | po `quit`: `none` z kodem 0, 1 i bez kodu; `unknown` z 0; `noneOwn` z 0 | `gameResult{end, ok: true}`, brak komunikatu | — |
| E03-REQ-16 | Zakończ: porażka | `unknown` albo `noneOwn` z kodem 1 albo bez kodu; ta sama gra; inna gra; brak odpowiedzi | `gameResult{end, ok: false, endFailed}` i komunikat; żywa sesja zostaje | Brak startu `quit`, `CommandFailed` i termin 30 s: brak kodu |
| E03-REQ-16 | Gra skończyła się wcześniej | żywy klient w tle, `none`, kod 1 | `ok: true`, `StopApp` klienta, brak `lastOutcome` i komunikatu | — |
| E03-REQ-16 | Klient kończy się w czasie `quit` | `ProcessExited` albo `StreamWindowLost` sesji tego komputera | koniec oczekiwany: brak `lastOutcome`, `lost` i `Failed` | Klient bez okna, który żyje: `StopApp` |
| E03-REQ-16 | Stary odczyt | odczyt zaczął się przed końcem `quit` | nie liczy się do wyniku | — |
| E03-REQ-16 | Zmiana gry przed potwierdzeniem | Core zna już inną grę niż `gameId` prośby | `unknownGame`, brak `quit` | Shell zamyka dialog, gdy pasek nie ma już tej gry |
| E03-REQ-16 | Druga prośba | `launchGame`, `endGame` albo `disconnectGame` w czasie zakończenia | `busy`, brak nowych komend | — |
| E03-REQ-16 | Inna gra | `launchGame`, świeży stan: inna gra | `conflict`; dialog z fokusem na „Wróć do działającej gry” | Tytuł nieznany: tytuł dialogu „W grze” |
| E03-REQ-16 | Wróć do działającej gry | wybór w dialogu | `launchGame` z `gameId` działającej gry, bez `replaceRunning`; powrót do okna albo `stream` | — |
| E03-REQ-16 | Zakończ i uruchom nową | `replaceRunning: true`, świeży stan: inna gra | `QuitGame`, odczyt, a po sukcesie koniec starego klienta i `StartApp` nowej gry | Porażka: `gameResult{launch, endFailed}`, brak `StartApp` i `StopApp` |
| E03-REQ-16 | Zamiana, a gry już nie ma | `replaceRunning: true`, świeży stan `none`, `noneOwn` albo `unknown` | `StartApp` bez `QuitGame` | Wyłączony albo bez pary: jak bez `replaceRunning` |
| E03-REQ-16 | Home w czasie zamiany | Home przed wynikiem zakończenia | `cancelled`, brak `StartApp`; `quit` biegnie do końca | Udany koniec dalej zamyka klienta tej gry |
| E03-REQ-16 | Ukrycie komputera w czasie zakończenia | „Ukryj kafelek” | ukrycie działa jak w 3.6, `quit` biegnie do końca | — |
| E03-REQ-16 | `startFailed`, ponowienie, „Anuluj” | `conflict` po ponowieniu | `lastOutcome` zostaje, `otherGameTitle` ma nazwę działającej gry, pasek dalej pokazuje komunikat | — |
| E03-REQ-16 | Przed potwierdzeniem | każdy przycisk, okładka, Back, Home, „Anuluj” i kliknięcie obok | żadna droga nie wysyła `endGame`, `replaceRunning` ani `QuitGame` | — |
| E03-REQ-22 | Okno `quit`, widać MediaStation | `QuitWindowShown`, żadna aplikacja nie jest na pierwszym planie | `MinimizeWindow` tego okna, potem `ShowShell` | Okna już nie ma: `ShowShell` i tak wychodzi |
| E03-REQ-22 | Okno `quit`, widać inną aplikację | aplikacja w `Foreground` albo `Starting` | tylko `MinimizeWindow` | — |
| INV-8 | Dawny wpis | zamknięcie wpisu z `host` i `app` | `quit` i koniec gry jak dziś; okno `quit` schodzi z ekranu | — |

</intent-contract>

## Code Map

**Core** (`src/MediaStation.Core/`)
- `Contracts/GameMessages.cs` -- `LaunchGame`, `GameAction`, `GameErrorCode`, `GameResult`, `StartingGame`. Rejestr: `MessageTypes.cs` (`All`), opis w `ContractJson.cs`. Komendy hosta: `AppCommands.cs`. Komunikat `moonlight`: `ShellMoonlight.cs`.
- `Moonlight/MoonlightSessionRules.cs` -- `DecideStart` i `Decide`; wiersz `ByChoice` nie ma dziś wywołującego.
- `Orchestrator/Orchestrator.MoonlightSession.cs` -- cała sesja:
  - `OnLaunchGame`, `OnStartAnswer` (gałąź `Conflict`; koniec metody: zamknięcie starego klienta albo `StartGame`), `FailRequest`, `GameRequest`;
  - `OnComputerRead` (dopasowanie po `AskCmdId`), `EndSession` (wzór: nowe `AskCmdId` unieważnia starszy odczyt), `Finish`;
  - `OnStreamWindowLost`, `OnSessionExited`, `CloseSession`, `RememberOwnGame` (pamięta grę tylko bez `_gameEnded`);
  - `HideAfterSession` i `SettleGame` (wzór odpowiedzi po końcu klienta), `StartingGameMessage`, `OtherGameName`, `AnotherAppIsActive`.
- `Orchestrator/Orchestrator.Moonlight.cs` -- `Computer` (`Game`, `OwnGame`, `AskCmdId`), `TakeMoonlight` (l. 438), `PlanRound` (nie pyta, gdy `AskCmdId != 0`), `RunningOf`.
- `Orchestrator/Orchestrator.cs` -- `Handle` (l. 369 `LaunchGame`, l. 390 `CommandFailed` sesji). `Orchestrator.Foreground.cs` -- obce okno nigdy nie zmienia trybu; nie zmieniaj tej reguły.
- `Orchestrator/Orchestrator.Leave.cs` l. 47 -- `AddMinimize`, a po nim `ShowShell`: ta para czeka na oddanie pierwszego planu.
- `Ports/Ports.cs` l. 17 -- `IAppHostPort`. Ma kilkanaście implementacji w testach, więc nowa metoda ma domyślną pustą treść.
- `Strings/strings.pl.json`, `strings.en.json`.

**App** (`src/MediaStation.App/`)
- `Hosts/Moonlight/MoonlightHost.cs` -- `QuitTimeout` 30 s, `StartQuit` (loguje `host` i `args`), `StopSessionWithQuitAsync` (dawny wpis), `WaitForRootExitAsync`, `KillQuit`, `TryGetFailureExitCode`, `ObserveWindowAsync` (wzór pętli z `HostTimes.Poll` 100 ms).
- `Hosts/Moonlight/MoonlightCli.cs` -- `BuildQuitLaunch(exe, host, env)`, `FindQtMainWindow(windows, tree)`, `ResolveExecutable`. `Hosts/ProcessAppHost.cs` l. 184 -- puste metody portu.
- `Orchestrator/CommandRouter.cs` -- `Dispatch`, `TryGetHost` (nieznany wpis daje `CommandFailed`). `Orchestrator/OrchestratorLoop.cs` l. 607 -- log `gameResult` i publikacja po `moonlight`.
- `Shell/ShellMessageGate.cs` l. 85 -- `launchGame`. `ShellOutbox` i `ShellBridge` niosą `GameResult` bez zmian.
- `Platform/Window/WindowCommandExecutor.cs` -- `MinimizeWindow` i `ShowShell`. Nie zmieniaj.

**Shell** (`web/shell/src/`)
- `sessionBarRules.ts` (`BarButton`, `sessionBar`), `SessionBar.tsx` (`ICONS`, `BUTTON_LABELS`, `Message`).
- `computerNav.ts` -- `ComputerNav`, `openComputer`, `keepBar`, `updateComputer`, `showState`, `launch`, `pressBar`, `computerAction`, `computerClick`, `BLOCK_MS`.
- `focus.ts` -- `applyGameResult`, `applyScreenAction` (Back i Home), `atComputer` (`requestId`), `ClickTarget` (l. 385), `applyClick` (l. 442).
- `Dialog.tsx` -- gotowy dialog; użyj go bez zmian. Wzór użycia: `SettingsScreen.tsx`. Cel `dialogButton` należy do ustawień, więc ekran komputera ma własny cel.
- `ComputerScreen.tsx` (linia `.page-status` z `closeFailed`), `bridge.ts` (`GAME_ACTIONS`, `GAME_ERRORS`, `isMoonlight`, `IntentPayloads`, `sendFocusIntent`), `tokens.css` (`.dialog*`, `.session-bar*`).

**Testy**
- `tests/MediaStation.Core.Tests/`: `OrchestratorGameSessionTests.cs` (pomocnicze `Ready`, `Launch`, `Ask`, `Reply`, `Attach`, `Home`, `Exit`), `MoonlightSessionRulesTests.cs`, `MoonlightHostTests.cs` (`Rig` z `QuitStarts`, `QuitProcesses`, `QuitExitCode`, `QuitReturnsNull`), `CommandRouterTests.cs`, `ShellMessageGateTests.cs`, `CoreMessageContractTests.cs`, `OrchestratorLoopTests.cs`.
- `web/shell/src/`: `computerNav.test.ts`, `App.test.tsx`, `ComputerScreen.test.tsx`, `bridge.test.ts`. L3: `web/page/edge/shell-session-bar.edge.test.ts` (`WORDS`, `bars`, `CUT`, trzy skale).

## Tasks & Acceptance

**Execution:**
- [x] `src/MediaStation.Core/Contracts/` (`GameMessages.cs`, `AppCommands.cs`, `ShellMoonlight.cs`, `MessageTypes.cs`, `ContractJson.cs`) -- dodaj typy i pola z Design Notes, „Kontrakt” -- kontrakt ma jedno źródło.
- [x] `src/MediaStation.Core/Moonlight/MoonlightSessionRules.cs` -- dodaj czystą funkcję wyniku zakończenia i `replaceRunning` w `DecideStart` -- tabele AD-30 mają jedno miejsce.
- [x] `tests/MediaStation.Core.Tests/MoonlightSessionRulesTests.cs` -- jeden przypadek na każdą parę stan i kod z macierzy, razem z brakiem kodu i brakiem odpowiedzi -- dowód tabeli.
- [x] `src/MediaStation.Core/Ports/Ports.cs`, `src/MediaStation.App/Hosts/ProcessAppHost.cs`, `src/MediaStation.App/Orchestrator/CommandRouter.cs` -- dodaj `QuitGame` do portu hosta i do routera -- komenda idzie do hosta wpisu sesji.
- [x] `src/MediaStation.Core/Orchestrator/Orchestrator.MoonlightSession.cs`, `Orchestrator.cs`, `Orchestrator.Moonlight.cs` -- obsłuż `endGame`, `disconnectGame`, `replaceRunning`, koniec `quit`, odczyt po nim, oczekiwany koniec klienta, `endingGame` i `QuitWindowShown` według Design Notes -- decyzje ma Core.
- [x] `src/MediaStation.App/Hosts/Moonlight/MoonlightHost.cs` -- `quit` sesji: termin 30 s, dokładnie jedna odpowiedź, zgłoszenie okna; to samo zgłoszenie w `StopSessionWithQuitAsync` -- E03-REQ-16 i DW-307.
- [x] `src/MediaStation.App/` (`Shell/ShellMessageGate.cs`, `Orchestrator/OrchestratorLoop.cs`) -- przepuść `endGame` i `disconnectGame`; dodaj `action` do logu `gameResult` i wpis `moonlightGameEnd` z `hostId`, `gameId`, kodem, stanem i wynikiem -- diagnoza bez nazw.
- [x] `src/MediaStation.Core/Strings/strings.pl.json`, `strings.en.json` -- dodaj teksty z Design Notes -- E03-REQ-23.
- [x] `tests/MediaStation.Core.Tests/OrchestratorGameSessionTests.cs` -- wszystkie wiersze macierzy dla Core. Osobny test: start z `conflict`, powrót, rozłączenie, ukrycie i każdy koniec sesji nie dają `QuitGame` -- ryzyko `high`.
- [x] `tests/MediaStation.Core.Tests/MoonlightHostTests.cs` -- `quit` sesji: argument uuid, kod 0 i 1, brak startu, wyjątek startu, termin 30 s z zabiciem, dokładnie jedna odpowiedź, brak zabicia przed terminem; widoczne zastępcze okno Qt daje jedno `QuitWindowShown` dla sesji i dla dawnego wpisu, a niewidoczne żadnego -- granica hosta.
- [x] `tests/MediaStation.Core.Tests/` (`CommandRouterTests.cs`, `ShellMessageGateTests.cs`, `CoreMessageContractTests.cs`, `OrchestratorLoopTests.cs`, `MoonlightQuitLoopTests.cs`) -- trasa `QuitGame`, nowe Intents z pustym `requestId` i `hostId`, jawne `null`, log bez tytułu i bez nazwy komputera, a w pętli z zastępczym oknem: `QuitWindowShown` daje `MinimizeWindow` i `ShowShell` przed upływem 2 s -- granice i DW-307.
- [x] `web/shell/src/bridge.ts`, `sessionBarRules.ts`, `computerNav.ts`, `focus.ts`, `App.tsx` -- nowe pola i Intents, przyciski i stan „Zamykam…”, stan dialogu, linia błędu zakończenia -- zachowanie ekranu.
- [x] `web/shell/src/SessionBar.tsx`, `ComputerScreen.tsx`, `tokens.css` -- nowe przyciski, „Zamykam…”, dwa dialogi i komunikat; długi tytuł dialogu zawija się i nie wychodzi z ekranu -- UX.
- [x] `web/shell/src/*.test.ts(x)` -- przyciski w każdym stanie paska, przejście fokusu z „Zakończ grę” na „Rozłącz”, oba dialogi, Back, Home, kliknięcie obok, blokada 500 ms, zamknięcie dialogu po zmianie gry, linia błędu. Osobny test: przed potwierdzeniem żadna droga nie wysyła `endGame` ani `replaceRunning` -- szybki dowód reguł Shell.
- [x] `web/page/edge/shell-session-bar.edge.test.ts` -- L3 w `pl` i `en` przy trzech skalach: nowe przyciski, „Zamykam…”, oba dialogi z fokusem na bezpiecznej odpowiedzi, długi tytuł, komunikat z nazwą komputera, wiersz `startFailed` → `conflict` → „Anuluj” -- E03-REQ-23.
- [x] `_bmad-output/initiative-mediastation-mvp/architecture-mediastation/architecture-mediastation.md` -- dopisz `[zbudowane, ticket 3.7, <data> (auto)]` przy zbudowanych punktach AD-26 i AD-30 oraz przy wierszu o zakończeniu w AD-29; nie zmieniaj reguł -- polecenie z Notes biletu.
- [x] `_bmad-output/initiative-mediastation-mvp/deferred-work.md` -- DW-307: `status: done <data>` i `resolution` z commitem i nazwami testów; zapisz, że próba z prawdziwym oknem Qt czeka na odbiór na UM760 -- E03-REQ-22.

**Acceptance Criteria:**

*Rozłącz*
- E03-REQ-16: WHILE sesja jest w tle, pasek shall mieć [Rozłącz] zaraz po przycisku powrotu.
- E03-REQ-16: WHEN użytkownik wybierze „Rozłącz”, MediaStation shall zamknąć klienta bez `quit` i bez komunikatu.
- E03-REQ-16: WHILE sesja ma `gameEnded`, pasek shall mieć [Rozłącz] i nie mieć [Zakończ grę].
- E03-REQ-16: WHEN „Zakończ grę” zniknie z fokusem, a pasek ma „Rozłącz”, fokus shall stanąć na „Rozłącz”.

*Zakończ grę*
- E03-REQ-16: WHILE pasek pokazuje „Działa: <gra>” albo „W grze”, pasek shall mieć [Zakończ grę] na końcu.
- E03-REQ-16: WHEN użytkownik wybierze „Zakończ grę”, Shell shall pokazać „Zakończyć grę? Niezapisany postęp przepadnie.” z fokusem na „Anuluj”.
- E03-REQ-16: WHEN użytkownik potwierdzi, MediaStation shall wysłać jeden `quit <uuid>` z terminem 30 s, a po jego końcu spytać komputer o stan.
- E03-REQ-16: WHILE trwa zakończenie, pasek shall pokazywać „Zamykam…” bez przycisków.
- E03-REQ-16: IF stan po `quit` nie jest `none` i nie jest `unknown` ani `noneOwn` z kodem 0, THEN ekran komputera shall pokazać „Nie udało się zakończyć gry. Zakończ ją na komputerze <nazwa>.”.
- E03-REQ-16: IF stan po `quit` to `none`, THEN MediaStation shall zamknąć klienta i dać `gameResult{ ok: true }` przy każdym kodzie wyjścia.
- E03-REQ-16: IF użytkownik nie potwierdził dialogu, THEN MediaStation shall nie wysłać `quit`.

*Druga gra*
- E03-REQ-16: IF na komputerze działa inna gra, THEN Shell shall pokazać „Na tym komputerze działa <gra>.” z odpowiedziami „Wróć do działającej gry” (fokus), „Zakończ i uruchom nową” i „Anuluj”.
- E03-REQ-16: WHEN ten dialog się otworzy, OK i kliknięcie shall nic nie robić przez 500 ms.
- E03-REQ-16: WHEN użytkownik wybierze „Zakończ i uruchom nową”, MediaStation shall wysłać `StartApp` nowej gry dopiero po udanym zakończeniu i po końcu poprzedniego klienta.
- E03-REQ-16: WHEN użytkownik wybierze „Anuluj” po ponowieniu nieudanego startu, pasek shall dalej pokazywać „Nie udało się połączyć z grą” i nazwę działającej gry.

*Okno `quit`, język i granice*
- E03-REQ-22 (DW-307): WHILE działa proces `quit`, a użytkownik jest w MediaStation, ekran MediaStation shall być na wierzchu najpóźniej 2 s po wyborze.
- E03-REQ-23: Nowe teksty shall pochodzić ze słowników `pl` i `en`, a pasek, dialogi i komunikat shall mieścić się i być ostre przy skali 1, 1,5 i 3.
- OKR-2: WHEN użytkownik jest na ekranie komputera, MediaStation shall pozwolić rozłączyć, zakończyć i zamienić grę samymi strzałkami, OK i Wstecz, bez okna Moonlight.
- INV-8: Dawny wpis `apps.json` z `host` i `app` shall kończyć grę przy zamknięciu jak przed tym biletem.

## Implementation Notes

Dev na **ALDER** (płyta `B760 Pro RS/D4`), 2026-12-28.

- Zakończenie, rozłączenie i okno `quit` stoją w nowym pliku `Orchestrator.MoonlightEnd.cs`, żeby scalenie z 3.12 było małe. `quit` sesji wysyła tylko `StartEnding`.
- `ContractJson.cs` nie wymagał zmiany: schematy biorą wszystkie typy z `MessageTypes.All`.
- Koniec klienta w czasie zakończenia idzie przez `EndExpected` (`StreamWindowLost` i `ProcessExited`). Zapamiętuje grę jak 3.6, a udane zakończenie ją kasuje.
- Shell: `ComputerNav` ma `dialog`, `requestedGame` i osobne `disconnecting`. `gameResult` rozłączenia nie zajmuje więc miejsca prośby, na którą ekran czeka, a `appCloseFailed` rozłączenia dalej daje linię.
- Shell: `closeFailed` ma dwa rodzaje, `client` i `game`. Opcja dialogu ma własny cel kliknięcia `gameDialog`.
- Pod otwartym dialogiem siatka i pasek nie rysują fokusu. Back zamyka dialog, a Home zamyka ekran komputera razem z dialogiem.
- `dialog__title` ma `overflow-wrap: anywhere`, żeby długi tytuł gry nie wyszedł z dialogu. Ustawienia używają tego samego stylu.
- Zrzuty L3 (`artifacts/l3-session-bar/`) sprawdzone wzrokiem: dialogi, linia błędu z nazwą komputera i długi tytuł w pasku z trzema przyciskami.
- Po przeglądzie: zgoda z dialogu dotyczy tylko gry, którą dialog nazwał. Core pamięta grę z ostatniego `conflict` (`_namedConflict`), a gdy świeży odczyt daje inną grę, odpowiada `conflict` jeszcze raz i nie wysyła `quit`. Kontrakt się nie zmienił. Tabela „Przed startem” w AD-30 i Design Notes tego planu nie mówią o tym przypadku.

note 9: endGame, disconnectGame, endingGame i errorCode endFailed są gotowe; przypięta gra używa ich w menu i w linii pod kafelkiem.

note 12: proces „Moonlight.exe quit” z 3.7 nie jest klientem; szukanie obcego klienta ma go pomijać.

## Plan Change Log

## Review Triage Log

### 2026-12-28 — Review pass
- verdicts: 31 findings — high 0, medium 5, low 20, false 6, maybe-false 0
- findings:
  - `[medium]` `[patch]` „Zakończ i uruchom nową” może zakończyć grę, której użytkownik nie potwierdził (Blind Hunter 1) — `launchGame{replaceRunning}` nie niesie `gameId` gry z dialogu, a `OnStartAnswer` kończy to, co da świeży odczyt. Poprawka: Core pamięta grę z ostatniego `conflict` i dla innej gry odpowiada `conflict` zamiast `quit`. Testy `Replace_after_the_running_game_changed_asks_again_and_ends_only_the_named_game` i `A_conflict_of_one_computer_does_not_hold_the_replace_on_another`.
  - `[low]` `[reject]` „Wróć do działającej gry” nic nie robi dla gry spoza listy komputera (Blind Hunter 2) — wymaga gry, której nie ma w liście; `GamesDue` czyta listę od nowa, a poprawka to nowa droga w Core.
  - `[low]` `[patch]` Zadanie DW-307 jest odhaczone, a wpis się nie zmienił (Blind Hunter 3) — `deferred-work.md` ma dalej `status: open`. Poprawka: DW-307 ma `status: done 2026-12-28` i `resolution`.
  - `[low]` `[patch]` Drugie „Rozłącz” nadpisuje `disconnecting` i gubi porażkę pierwszego (Blind Hunter 4) — druga prośba dostaje `busy`, a odpowiedź pierwszej nie pasuje już do `requestId`. Poprawka: `focus.ts` zapamiętuje `disconnecting` tylko wtedy, gdy jest puste; nowy test w `computerNav.test.ts`.
  - `[low]` `[reject]` Odmowa „Zakończ grę” albo „Rozłącz” nie ma komunikatu (Blind Hunter 5) — `busy` i `unknownGame` są tu tylko przy wyścigu, pasek pokazuje aktualny stan, a UX nie ma tekstu dla tej odmowy.
  - `[low]` `[reject]` Linia „Nie udało się zakończyć gry” może być nieaktualna (Blind Hunter 6) — znika w tych samych krokach co linia z 3.6; inna reguła to nowa praca poza planem.
  - `[low]` `[reject]` Porażka zakończenia ginie, gdy użytkownik wyjdzie z ekranu komputera (Blind Hunter 7) — wymaga porażki i wyjścia w czasie „Zamykam…”; po powrocie pasek dalej pokazuje grę i „Zakończ grę”, a poprawka wymaga nowego pola kontraktu.
  - `[false]` `[reject]` Nic nie ogranicza czasu `_ending` (Blind Hunter 8) — `MoonlightHost.QuitGameAsync` wysyła dokładnie jedno `GameQuitEnded` w `finally` z terminem 30 s, `KillTree` połyka odmowy, a `MissingHostPort` wysyła `CommandFailed`.
  - `[low]` `[reject]` Okno `quit` może zabrać użytkownika z pulpitu (Blind Hunter 9) — okno pojawia się do 1,5 s po wyborze w MediaStation; poprawka wymaga nowego faktu o pierwszym planie w Core.
  - `[low]` `[reject]` Host zgłasza tylko jedno okno `quit` i nie zgłasza go drugi raz (Blind Hunter 10) — drugiego okna ani powrotu okna nikt nie widział; próba z prawdziwym oknem czeka na UM760.
  - `[low]` `[patch]` Nowy test stoi między komentarzem `<summary>` a klasą `Fixture` (Blind Hunter 11) — `MoonlightQuitLoopTests.cs`. Poprawka: komentarz wrócił nad klasę `Fixture`.
  - `[false]` `[reject]` `endGame` w czasie „Rozłącz” albo ukrycia wysyła `quit` (Edge Case Hunter 1) — plan (lista odmów `endGame`) tego nie odrzuca, a ślad w kodzie nie ma złego wyniku: `CloseSession` wraca przy `Stopping`, `SettleDisconnect` daje swój wynik, `FinishEnding` swój.
  - `[false]` `[reject]` Back w czasie zamiany nie anuluje nowego startu (Edge Case Hunter 2) — tak mówi plan: „Back nie anuluje startu, jak w 3.6”; anuluje Home.
  - `[medium]` `[patch]` Zmiana gry po otwarciu dialogu, potem „Zakończ i uruchom nową” (Edge Case Hunter 3) — ta sama przyczyna co Blind Hunter 1. Poprawka jak w Blind Hunter 1.
  - `[low]` `[reject]` Gra bez nazwy: „Wróć do działającej gry” daje `unknownGame` (Edge Case Hunter 4) — ta sama przyczyna co Blind Hunter 2.
  - `[low]` `[patch]` DW-307 bez `resolution` (Edge Case Hunter 5) — ta sama przyczyna co Blind Hunter 3. Poprawka jak w Blind Hunter 3.
  - `[low]` `[reject]` Wynik `endFailed` po wyjściu z ekranu (Edge Case Hunter 6) — ta sama przyczyna co Blind Hunter 7.
  - `[low]` `[patch]` `MissingHostPort.QuitGame` nie ma testu (Verification Gap 1). Poprawka: nowy test w `MissingHostPortTests.cs`.
  - `[medium]` `[patch]` Brak testu `busy` przy starcie bez odpowiedzi i przy ocenie końca sesji (Verification Gap 2) — ten warunek pilnuje, żeby `quit` nie szedł w trakcie startu. Poprawka: testy `End_while_the_computer_is_asked_is_busy` i `Disconnect_while_a_start_is_asked_is_busy`.
  - `[low]` `[patch]` Brak testu komputera, który znika z listy w czasie zakończenia (Verification Gap 3). Poprawka: test `An_end_on_a_computer_that_leaves_the_list_gives_endFailed`.
  - `[medium]` `[patch]` Brak testu zakończenia na komputerze B przy żywej sesji na A (Verification Gap 4) — strażnik w `ClearEndedGame` pilnuje, żeby nie zamknąć obcego klienta. Poprawka: test `An_end_on_another_computer_keeps_the_client_of_the_live_session`.
  - `[low]` `[patch]` Test końca klienta w czasie `quit` nie sprawdza `ForgetProcessTree` (Verification Gap 5). Poprawka: asercja `ForgetProcessTree` w `A_client_that_ends_during_quit_is_expected`.
  - `[low]` `[patch]` Komentarz `Fixture` jest rozdzielony (Verification Gap 6) — ta sama przyczyna co Blind Hunter 11. Poprawka jak w Blind Hunter 11.
  - `[low]` `[patch]` Próg 2 s w pętli sprawdza tylko dawną drogę `CloseApp`, nie `QuitGame` (Intent Alignment 1) — droga `QuitGame` nie ma w teście granicy czasu. Poprawka: `A_visible_Qt_window_of_quit_goes_out_once_and_a_hidden_one_never` żąda zgłoszenia okna przed upływem 2 s od wyboru.
  - `[low]` `[patch]` DW-307 nie ma wpisu o zamknięciu (Intent Alignment 2) — ta sama przyczyna co Blind Hunter 3. Poprawka jak w Blind Hunter 3.
  - `[medium]` `[patch]` Zgoda z dialogu dotyczy nazwanej gry, a Core kończy każdą inną (Intent Alignment 3) — ta sama przyczyna co Blind Hunter 1. Poprawka jak w Blind Hunter 1.
  - `[false]` `[reject]` Zamiana przy `unknown` albo `noneOwn` startuje bez `quit` (Intent Alignment 4) — tak mówią tabela „Przed startem” (AD-30) i wiersz macierzy „Zamiana, a gry już nie ma”.
  - `[low]` `[reject]` Porażka zakończenia po wyjściu z ekranu (Intent Alignment 5) — ta sama przyczyna co Blind Hunter 7.
  - `[false]` `[reject]` Paski `startFailed`, `lost` i obraz nie mają „Zakończ grę” (Intent Alignment 6) — kryterium daje ten przycisk tylko paskom „Działa: <gra>” i „W grze”.
  - `[false]` `[reject]` Dawny wpis kończy grę bez dialogu (Intent Alignment 7) — tak ma zostać: INV-8 i AD-10.
  - `[low]` `[reject]` Test używa klasy `Qt673QWindowIcon`, a przywrócone okno nie jest zgłaszane drugi raz (Intent Alignment 8) — `MoonlightCli.IsQtMainWindowClass` przyjmuje każdą wersję `Qt…QWindowIcon`; powrót okna jak Blind Hunter 10.

## Design Notes

Plan powstał na **ALDER** (płyta `B760 Pro RS/D4`), 2026-12-28. Wszystkie decyzje niżej są `(auto)`.

**Kontrakt**
- Intents: `LaunchGame` dostaje `ReplaceRunning = false`. Nowe: `EndGame(RequestId, HostId, GameId?)` i `DisconnectGame(RequestId, HostId)`.
- `GameAction`: `End`, `Disconnect`. `GameErrorCode`: `EndFailed`. Wynik zamiany ma `action: launch`.
- `moonlight.endingGame: { hostId, gameId | null } | null`, obok `startingGame`. Stan ma Core, więc „Zamykam…” wraca po wyjściu z ekranu i powrocie, a 3.9 użyje tego samego pola.
- Komenda `QuitGame(CmdId, AppId, Host)`: `AppId` to wpis sesji, `Host` to uuid z `hostId`, jak w `StartGame`.
- Zdarzenia: `GameQuitEnded(CmdId, ExitCode?)` i `QuitWindowShown(Hwnd)`. Brak kodu (`null`) znaczy: brak startu, wyjątek albo termin.

**Wynik zakończenia** (jedna funkcja w `MoonlightSessionRules`)

| Odczyt po `quit` | Kod 0 | Inny kod albo brak kodu |
| --- | --- | --- |
| `none` | sukces | sukces |
| `unknown`, `noneOwn` | sukces | porażka |
| `game` (ta sama albo inna) | porażka | porażka |
| brak odpowiedzi albo komputera nie ma już na liście | porażka | porażka |

Brak odpowiedzi to nie `unknown`: AD-30 rozdziela te fakty także w tabeli końca sesji.

**Zakończenie w Core.** Jeden zapis `_ending{ requestId?, hostId, gameId, quitCmdId, askCmdId }` obok `_request`.
- `endGame` odmawia: `busy` (jest `_request`, `_ending`, `_end` albo sesja ma `Starting` lub `Foreground`), `unknownGame` (nieznany komputer albo Core zna inną grę niż `gameId`), `moonlightMissing`. Przy `none`, `noneOwn` i `unknown` droga idzie dalej, bo AD-30 nie pomija `quit`.
- `GameQuitEnded` albo `CommandFailed` z `quitCmdId` daje nowe pytanie. Nowe `AskCmdId` unieważnia starszy odczyt, jak w `EndSession`.
- Sukces kasuje `OwnGame`, ustawia `_gameEnded` sesji tego komputera i zamyka jej klienta. Bez `_gameEnded` metoda `RememberOwnGame` zapamiętałaby grę, której już nie ma.
- Wynik `end` wychodzi po odczycie i nie czeka na koniec klienta. Wynik `disconnect` czeka na koniec klienta w `SettleGame`, jak ukrycie komputera.
- Koniec klienta w czasie `_ending` na tym samym komputerze jest oczekiwany (`ByChoice`): nie ma pytania, `_end` ani `lastOutcome`.

**Zamiana.** `launchGame` z `replaceRunning` pyta komputer jak każdy start. Dopiero świeża inna gra daje `QuitGame`. Po sukcesie działa istniejąca droga: koniec starego klienta, potem `StartGame`. Prośba trzyma swoje `transitionId`, więc Home anuluje start, ale `_ending` zostaje do końca `quit`. Back nie anuluje startu, jak w 3.6.

**Host.** `quit` sesji działa poza sesją i poza jej blokadą. Kończy się sam, bo Core potrzebuje prawdziwego kodu. Dawny wpis dalej zabija `quit` po odpowiedzi hosta w logu. Odpowiedź wychodzi z `finally`, więc jest dokładnie jedna także po wyjątku. Wpis `moonlightQuit` sesji ma `cmdId`, `pid` i czas, bez argumentów. Host nie czyta logu klienta.

**Okno `quit` (DW-307).** Okno Qt pojawia się po 0,26–0,30 s i trzyma pierwszy plan do końca procesu (ok. 4,3 s). Host co 100 ms szuka okna w drzewie `quit` (`FindQtMainWindow`) i zgłasza każdy `hwnd` raz. Liczy się tylko okno widoczne, a ta funkcja zwraca też niewidoczne. Core wysyła `MinimizeWindow`, a `ShowShell` tylko wtedy, gdy żadna aplikacja nie ma `Foreground` ani `Starting`. Krok nie zmienia `transitionId`, więc nie anuluje zamiany. Odrzucone: `ShowWindow(SW_HIDE)` w hoście (AD-15) i samo `ShowShell` (okno zostaje pod spodem i może wrócić).

**Pasek** (pierwszy pasujący wiersz)

| Stan | Tekst | Przyciski |
| --- | --- | --- |
| `endingGame` tego komputera | „Zamykam…” | brak |
| `startFailed`, `lost` | jak w 3.6 | jak w 3.6 |
| sesja w tle z `gameEnded` | „Obraz z tego komputera jest w tle” | [Wróć do obrazu], [Rozłącz] |
| sesja w tle | „Działa: <gra>” | [Wróć do gry], [Rozłącz], [Zakończ grę] |
| gra bez sesji w tle | „Działa: <gra>” | [Wróć do gry], [Zakończ grę] |

„Zamykam…” stoi przed `startFailed`, bo zamiana może ruszyć z paska nieudanego startu. Po nieudanej zamianie wraca komunikat startu. Bez przycisków fokus przechodzi do siatki. Pasek niesie `gameId` gry do zakończenia także dla żywej sesji.

**Dialogi.** Stan stoi w `ComputerNav.dialog`, a nie w `FocusState`: dialog należy do ekranu komputera i znika razem z nim.
- Konflikt otwiera dialog tylko dla `requestId` tego ekranu. Ekran pamięta też grę tej prośby, bo `gameResult` jej nie niesie.
- Dialog zakończenia zamyka się, gdy pasek nie ma już „Zakończ grę” dla tej gry. Oba dialogi zamykają się, gdy siatka zmienia się w komunikat.
- `updateComputer` buduje ekran od nowa przy `entry`; dialog i linia błędu muszą to przetrwać.

**Linia błędu.** `closeFailed` staje się jednym polem z dwoma rodzajami (nieudane zamknięcie klienta, nieudane zakończenie). Znika przy tych samych krokach co dziś. Widać ją tylko na ekranie, z którego wyszła prośba, jak w 3.6.

**Teksty**

| Klucz | pl | en |
| --- | --- | --- |
| `computer.bar.disconnect` | Rozłącz | Disconnect |
| `computer.bar.endGame` | Zakończ grę | End the game |
| `computer.bar.ending` | Zamykam… | Closing… |
| `computer.endFailed` | Nie udało się zakończyć gry. Zakończ ją na komputerze {name}. | Could not end the game. End it on {name}. |
| `dialog.endGame.title` | Zakończyć grę? | End the game? |
| `dialog.endGame.body` | Niezapisany postęp przepadnie. | Unsaved progress will be lost. |
| `dialog.endGame.cancel` | Anuluj | Cancel |
| `dialog.endGame.confirm` | Zakończ grę | End the game |
| `dialog.otherGame.back` | Wróć do działającej gry | Back to the running game |
| `dialog.otherGame.replace` | Zakończ i uruchom nową | End it and start the new one |
| `dialog.otherGame.cancel` | Anuluj | Cancel |

Tytuł dialogu innej gry to istniejący `computer.bar.otherGame`. UX nie ma tekstu dla gry bez nazwy, więc tytułem jest wtedy istniejące „W grze” / „In game” (`tile.chip.gameRunning`).

**Styk z 3.12.** 3.12 zmienia te same pliki. Trzymaj nowy kod w osobnych metodach i nie przestawiaj istniejących. Proces `Moonlight.exe quit …` nie jest klientem Moonlight.

**Do zapisania przez dev** w Implementation Notes i pod `Open`:
- `note 9: endGame, disconnectGame, endingGame i errorCode endFailed są gotowe; przypięta gra używa ich w menu i w linii pod kafelkiem.`
- `note 12: proces „Moonlight.exe quit” z 3.7 nie jest klientem; szukanie obcego klienta ma go pomijać.`

**Ryzyka, których testy nie rozstrzygną:** `quit` z uuid, kod `quit` na komputerze bez gry i zachowanie prawdziwego okna Qt po minimalizacji. Sprawdza je odbiór na UM760.

## Verification

Przebieg testów trzyma muteks `Local\MediaStation.Gate`, jak mówi brief etapu. Pełna bramka biegnie tylko przy scaleniu biletu.

**Commands:**
- `dotnet test --filter "Category!=Desktop"` (korzeń repo) -- expected: kod 0, zero czerwonych testów
- `npm ci`, potem `npm run contracts` (w `web/`) -- expected: kod 0; nowe typy są w `web/contracts/generated/`
- `npm run typecheck` (w `web/`) -- expected: kod 0
- `npm test` (w `web/`) -- expected: kod 0, zero czerwonych testów
- `npm run build:shell`, potem `npm run test:edge` (w `web/`) -- expected: kod 0; zrzuty paska i dialogów w `artifacts/l3-session-bar/`
- `git diff --stat <baseline_revision> HEAD -- src/MediaStation.App/Platform/Window web/shell/src/Dialog.tsx` -- expected: brak zmian

**Wyniki (ALDER, 2026-12-28).** Ostatni przebieg każdej komendy biegł na drzewie commitu `bf3d9d82`. Logi są w `%TEMP%\mediastation-briefs\`.

| Komenda | Kod | Commit | Wynik |
| --- | --- | --- | --- |
| `dotnet test --filter "Category!=Desktop"` | 0 | `bf3d9d82` | 9038 z 9038, `3.7-dev-test-3.log` |
| `npm run contracts`, `npm run typecheck`, `npm test` | 0 | `bf3d9d82` | 82 pliki, 3077 z 3077, `3.7-dev-test-4.log` |
| `npm run build:shell`, `npm run test:edge` | 0 | `bf3d9d82` | 20 plików, 208 z 208, `3.7-dev-edge-2.log` |
| `git diff --stat 29c8eaed HEAD -- src/MediaStation.App/Platform/Window web/shell/src/Dialog.tsx` | 0 | `bf3d9d82` | brak zmian |
| `npm test` (przed przeglądem) | 0 | `94f8072b` | 3076 z 3076, `3.7-dev-test-1.log` |
| `dotnet test --filter "Category!=Desktop"` (przed przeglądem) | 0 | `94f8072b` | 9029 z 9029, `3.7-dev-test-2.log` |

`npm ci` nie biegło: `web/node_modules` było już zainstalowane, a lockfile się nie zmienił. W pełnych przebiegach `dotnet test` i `npm test` nie było czerwonych testów. Pierwszy przebieg `npm run test:edge` miał jeden czerwony test (`shell-session-bar.edge.test.ts`, zły oczekiwany tekst angielski linii błędu); po poprawce testu przebieg był zielony. Każdy punkt z listy **Live** niżej: `not-applicable`, powód `live checks off`.

**Live (not-applicable: live checks off)**
- Na UM760 uruchom grę z ekranu komputera, naciśnij Home, otwórz komputer i wybierz „Rozłącz”. Oczekiwane: klient się kończy, nie ma komunikatu, pasek mówi „Działa: <gra>”, a gra działa dalej na komputerze.
- Na UM760 wybierz „Zakończ grę” i potwierdź. Oczekiwane: `quit` z uuid kończy grę na komputerze, pasek pokazuje „Zamykam…” i znika, a log ma `moonlightGameEnd` z kodem 0 i wynikiem `ok: true`.
- Na UM760 w czasie tego `quit` patrz na ekran przez 5 s (DW-307). Oczekiwane: ekran MediaStation jest na wierzchu najpóźniej 2 s po wyborze i okno Qt nie wraca.
- Na UM760 uruchom drugą grę, gdy działa pierwsza, i wybierz „Zakończ i uruchom nową”. Oczekiwane: pierwsza gra się kończy, a potem rusza druga.
- Na UM760 zamknij grę na komputerze, a zaraz potem wybierz „Zakończ grę”, zanim pasek się zmieni. Oczekiwane: brak komunikatu o błędzie; zapisz kod `quit` z logu.

### Merge of master 2026-12-28

Sesja dev #2 na **ALDER** (płyta `B760 Pro RS/D4`, Windows 11 Home), 2026-12-28 (auto). `master` `34e5d716` (z ticketem 3.12) jest scalony do gałęzi biletu na `ab1c47a6`. Commit scalenia: `72d17ee1`. Poprawki po przeglądzie scalenia: `74a0b86d`.

**Pliki z konfliktem** (lista: `%TEMP%\mediastation-briefs\3.7-dev-2-conflicts.txt`):
- `src/MediaStation.Core/Orchestrator/Orchestrator.MoonlightSession.cs`: zostaje metoda `CloseThenStart` z 3.7, którą wołają `OnStartAnswer` i `FinishEnding`. Jej treść jest z 3.12: warunek `_apps.Exists(HasLiveClient)` i `CloseForGame`. „Zakończ i uruchom nową” czeka więc także na klienta spoza sesji.

**Proces `Moonlight.exe quit` nie jest klientem.** `ClientsOf` z 3.12 pomija linie `quit`, `list` i `pair`. `AdoptionRoots` i `AppModeAdoptionRoots` ich nie biorą. Proces `quit` z 3.7 nie jest sesją w `ProcessAppHost`. `MoonlightHost.cs` i `ProcessAppHost.cs` scaliły się poprawnie. Testy: `MoonlightHostTests.A_start_during_the_quit_of_an_end_leaves_the_quit_process` i `OrchestratorMoonlightClientTests.End_and_start_new_closes_the_program_tile_after_quit_and_starts_only_after_its_end`.

**`deferred-work.md`.** Wpisy z mastera są bez zmian. Gałąź zamyka DW-307 i dodaje `DW-NEW-3.7-1`, `DW-NEW-3.7-2` i `DW-NEW-3.7-3`.

**Przegląd scalenia** skillem `bmad-review` na `git show --remerge-diff 72d17ee1`: Adversarial (A, 10 uwag) i Edge-Case Hunter (E, 2 uwagi).

| Uwaga | Decyzja | Opis i powód |
| --- | --- | --- |
| A1, A3, E1 | `patch` | Kafelek albo restart klienta Moonlight startował obok `quit`, a `quit` mógł zakończyć nową grę. Teraz start czeka na wynik zakończenia w kolejce `_clientStart` z 3.12. Reguły AD-30 się nie zmieniają. |
| A2, E2 | `patch` | „Zakończ grę” przy czekającym starcie kafelka: kafelek czeka na koniec gry. Gdy klient kafelka właśnie startuje, „Zakończ grę” daje `busy`. |
| A10 | `patch` | Nowe testy: `A_moonlight_tile_starts_only_after_the_end_of_the_game` (4 przypadki) i `End_the_game_while_the_client_of_a_tile_starts_is_busy`. |
| A4 | `reject` | O starcie decyduje Core (AD-4). Po poprawce Core nie wysyła `StartApp` klienta w czasie `quit`, a `quit` kończy się najpóźniej po 30 s. Test hosta sprawdza tylko, że host nie zamyka procesu `quit`. |
| A5 | `reject` | Core nie wie, z którym komputerem łączy się kafelek (tryb aplikacji, `native`, dawny wpis z nazwą). Koniec takiego klienta idzie zwykłą drogą aplikacji. Scalenie tego nie zmienia. |
| A6 | `reject` | `CloseClients` ponawia `StopApp` klienta, który nie skończył się w terminie. Porażka wymaga procesu, którego nie da się zabić dwa razy. |
| A7 | `reject` | Jest już w 3.7. Home anuluje start, a `quit` biegnie do końca. Komputer dalej zgłasza grę. |
| A8 | `defer` (low) | DW-NEW-3.7-3. Kod jest z 3.12. |
| A9 | `reject` | Tak mówi wiersz „Druga prośba” macierzy (E03-REQ-16): `busy`. |

**Skutek poprawki A1.** Kafelek, który czeka na koniec gry, nie ma osobnego stanu na ekranie. Może czekać do 30 s na `quit`, a potem na odczyt komputera. Nowsza decyzja użytkownika anuluje start, jak w 3.12.

**Weryfikacja** (mutex `Local\MediaStation.Gate`; logi i podsumowanie `3.7-dev-2-verify-summary.txt` w `%TEMP%\mediastation-briefs\`).

| Komenda | Kod | Commit | Wynik |
| --- | --- | --- | --- |
| `git diff --name-only --diff-filter=U` | 0 | przed `72d17ee1` | pusty wynik |
| `git diff --check` | 0 | przed `72d17ee1` | pusty wynik |
| `git grep -n -E "^(<<<<<<<\|=======\|>>>>>>>)( \|$)"` (pliki z konfliktem) | 1 | przed `72d17ee1` | brak znaczników |
| `dotnet build -p:SkipWebBuild=true` | 0 | przed `72d17ee1` | 0 błędów |
| `dotnet test --filter "Category!=Desktop"` | 0 | `74a0b86d` | 9136 z 9136, `3.7-dev-2-test-1.log` |
| `npm run contracts` | 0 | `74a0b86d` | `3.7-dev-2-contracts.log` |
| `npm run typecheck` | 0 | `74a0b86d` | `3.7-dev-2-typecheck.log` |
| `npm test` | 0 | `74a0b86d` | 82 pliki, 3080 z 3080, `3.7-dev-2-test-2.log` |
| `npm run build:shell` | 0 | `74a0b86d` | `3.7-dev-2-build-shell.log` |
| `npm run test:edge` | 0 | `74a0b86d` | 20 plików, 208 z 208, `3.7-dev-2-test-3.log` |
| `git diff --stat 29c8eaed HEAD -- src/MediaStation.App/Platform/Window web/shell/src/Dialog.tsx` | 0 | `74a0b86d` | brak zmian |
| `git diff --name-only eb5f5a99 HEAD -- apps.json input.json settings.json` | 0 | `74a0b86d` | pusty wynik |
| `tools/check-moonlight-host.ps1 -SelfTest` | 0 | `74a0b86d` | `3.7-dev-2-moonlight-host.log` |
| `tools/check-home-s10.ps1 -SelfTest` | 0 | `74a0b86d` | `3.7-dev-2-home-s10.log` |
| `tools/test-coverage-map.ps1` | 1 | `74a0b86d` | tylko 64 linie `no inventory for runner`, bo bez `-InventoryDir`; `3.7-dev-2-coverage-map.log` |

Czerwonych testów nie było. `npm ci` nie biegło, bo lockfile się nie zmienił. Pełna bramka biegnie przy scaleniu. Testy `Desktop` i punkty **Live** nie biegły (`live checks off`).

## Independent review

Niezależny przegląd skillem `bmad-review` na **ALDER** (płyta `B760 Pro RS/D4`), 2026-12-28 (auto). Treść: diff `eb5f5a99..e9a44cb5` bez planu. Soczewki: Adversarial (A, 15 uwag), Edge-Case Hunter (E, 8 uwag), Verification Gap (V, 3 uwagi). Soczewki redakcyjne nie biegły, bo treścią jest kod.

Razem 26 uwag: 11 `patch`, 6 `defer`, 9 `reject`. A15 ma dwie części, obie `reject`.

**Strażnik `_namedConflict`.** Miał wadę: gdy żaden `conflict` nie nazwał gry na tym komputerze, `launchGame` z `replaceRunning` od razu wysyłał `quit`. Zgoda nigdy też nie wygasała. Obecny Shell tą drogą nie idzie, więc użytkownik nie mógł tego wywołać, ale Core nie pilnował reguły sam. Teraz `quit` po `replaceRunning` wychodzi tylko dla gry, którą nazwał ostatni `conflict` tego komputera, a zgoda liczy się dla jednej prośby.

**Drogi do `quit` przed potwierdzeniem.** `QuitGame` tworzy tylko `StartEnding`. Wywołują go `OnEndGame` (Intent z potwierdzonego dialogu) i `OnStartAnswer` (za strażnikiem). Innej drogi sesji nie ma. Zostaje jedno ryzyko: DW-NEW-3.7-1.

| Uwaga | Decyzja | Opis i powód |
| --- | --- | --- |
| A1, E2, E7, V2 | `patch` (medium) | Strażnik przepuszczał `quit` bez nazwanej gry. Poprawka: brak zgody na dokładnie tę grę daje `conflict`. Test `Replace_with_no_conflict_of_this_computer_asks_first`; dawny test, który utrwalał wadę, usunięty. |
| A2, E3 | `patch` (medium) | Zgoda nie wygasała. Poprawka: `TakeConfirmedEnd` zabiera ją przy następnej prośbie. Test `A_confirmation_counts_for_the_next_request_only`. Pole w Intencie nie jest potrzebne. |
| A5 | `patch` (medium) | „Zakończ i uruchom nową” dla gry bez nazwy kończyło działającą grę, a potem nowa nie ruszała. Poprawka: `unknownGame` przed `quit`. Test `Replace_with_a_game_that_cannot_start_ends_nothing`. |
| E4 | `patch` (low) | Dialog „Zakończyć grę?” otwarty nad komunikatem (np. stary Moonlight) zamykał się przy następnym `moonlight`. Poprawka: zamyka go zmiana siatki w komunikat, nie sam komunikat. Nowy test w `computerNav.test.ts`. |
| E5 | `patch` (low) | `conflict` nad komunikatem ginął bez dialogu. Poprawka: dialog otwiera się przy każdej treści ekranu. Nowy test w `computerNav.test.ts`. |
| A14 | `patch` (low) | Starszy błąd Moonlight zasłaniał linię o nieudanym „Rozłącz”. Poprawka: „Rozłącz” zapamiętuje ostatni błąd jak start gry. Nowy test w `computerNav.test.ts`. |
| V1 | `patch` (low) | Brak testu udanego zakończenia przy `unknown`, gdy klient skończył się w czasie `quit`. Test `A_successful_end_after_the_client_ended_forgets_the_game_on_a_computer_that_cannot_say`. |
| A3, E1, V3 | `defer` (medium) | „Zakończ grę” sprawdza grę bez świeżego odczytu: DW-NEW-3.7-1. Odczyt przed `quit` zmienia AD-30, więc decyduje Architekt. |
| A9, A11, E6 | `defer` (low) | Odmowa bez tekstu: DW-NEW-3.7-2. Potrzebna decyzja UX. |
| A4 | `reject` | `gameId` w `endGame` jest opcjonalne w kontrakcie architektury, a Shell zawsze je wysyła. |
| A6 | `reject` | Back nie anuluje zamiany: tak mówią Design Notes. Anuluje Home. |
| A7 | `reject` | `quit` sesji idzie tylko do `MoonlightHost`, który odpowiada z `finally` i ma termin 30 s; bez hosta wychodzi `CommandFailed`. Nie znaleziono drogi bez odpowiedzi. |
| A8 | `reject` | Jeden odczyt po `quit`, a brak odpowiedzi to porażka: tak mówi tabela wyniku w Design Notes. |
| A10 | `reject` | Teksty dialogów i tytuł „W grze” są z UX i z Design Notes. |
| A12 | `reject` | Okno `quit` pojawia się po 0,26–0,30 s od startu procesu i samo zabiera pierwszy plan. Przejście do obcego programu w tym czasie jest mało realne, a poprawka wymaga nowego faktu w Core. |
| A13 | `reject` | `KillTree` kończy własny proces potomny, a nowy start czeka jeszcze na odczyt komputera. Odmowy systemu nikt nie widział. |
| A15 | `reject` | Zamknięcie DW-307 z próbą na UM760 nakazuje plan. Droga `QuitGame` ma testy hosta, routera i Core, a krok po `QuitWindowShown` jest wspólny z testem pętli. |
| E8 | `reject` | Po nieudanym zakończeniu cudzej gry i stanie `unknown` pasek znika: tak działa `unknown` w AD-29. Zdanie „pasek dalej pokazuje grę” w triage dev jest prawdą tylko dla własnej gry i żywej sesji. |

**Ryzyka z `## Auto Run Result`.** `quit` z uuid, kod `quit` bez gry i prawdziwe okno Qt zostają do odbioru na UM760. Porażka „Zakończ grę” po wyjściu z ekranu komputera dalej się nie pokazuje.

**Weryfikacja** na commicie `eb4a7dc1`. Logi są w `%TEMP%\mediastation-briefs\`. Pełna bramka biegnie przy scaleniu.

| Komenda | Kod | Wynik |
| --- | --- | --- |
| `dotnet test --filter "Category!=Desktop"` | 0 | 9043 z 9043, `3.7-review-test-1.log` |
| `npm run contracts`, `npm run typecheck` | 0 | `3.7-review-contracts.log`, `3.7-review-typecheck.log` |
| `npm test` | 0 | 82 pliki, 3080 z 3080, `3.7-review-test-2.log` |
| `npm run build:shell`, `npm run test:edge` | 0 | 20 plików, 208 z 208, `3.7-review-test-3.log` |
| `git diff --stat 29c8eaed HEAD -- src/MediaStation.App/Platform/Window web/shell/src/Dialog.tsx` | 0 | brak zmian |

Czerwonych testów nie było. `npm ci` nie biegło, bo lockfile się nie zmienił.

Każdy punkt z listy **Live** w `## Verification`: `not-applicable`, powód `live checks off`.

## Auto Run Result

Status: built

Etap dev na **ALDER** (płyta `B760 Pro RS/D4`), 2026-12-28. Commity: `94f8072b` (implementacja), `0ca9a9d4` (triage przeglądu), `bf3d9d82` (poprawki po przeglądzie) i commit z tym wynikiem.

**Co jest zrobione.** Pasek sesji ma „Rozłącz” i „Zakończ grę” z dialogiem i stanem „Zamykam…”. Core obsługuje `endGame`, `disconnectGame` i `launchGame{replaceRunning}`, a `quit` wysyła dopiero po potwierdzeniu w dialogu. Druga gra otwiera dialog z trzema odpowiedziami. Okno Qt procesu `quit` jest minimalizowane, a MediaStation wraca na wierzch (DW-307 zamknięty).

**Zmienione pliki.**
- `src/MediaStation.Core/Orchestrator/Orchestrator.MoonlightEnd.cs` (nowy): zakończenie, rozłączenie, zgoda na nazwaną grę, okno `quit`.
- `src/MediaStation.Core/Orchestrator/Orchestrator.MoonlightSession.cs`, `Orchestrator.cs`, `Orchestrator.Moonlight.cs`: zamiana gry i koniec klienta w czasie zakończenia.
- `src/MediaStation.Core/Moonlight/MoonlightSessionRules.cs`: wynik zakończenia i `BeforeStart.Replace`.
- `src/MediaStation.Core/Contracts/`, `Ports/Ports.cs`, `Strings/strings.{pl,en}.json`: nowe komunikaty, `QuitGame`, teksty.
- `src/MediaStation.App/Hosts/`, `Orchestrator/`, `Shell/ShellMessageGate.cs`: `quit` sesji, zgłoszenie okna, trasy i log.
- `web/shell/src/`: przyciski paska, dialogi, fokus i testy. `web/page/edge/shell-session-bar.edge.test.ts`: L3 dialogów.
- `tests/MediaStation.Core.Tests/`: testy Core, hosta, routera, bramki, kontraktu i pętli.
- `architecture-mediastation.md`: znaczniki `[zbudowane, ticket 3.7]`. `deferred-work.md`: DW-307 `done`.

**Przegląd (thorough, cztery soczewki).** 31 uwag: 15 `patch`, 16 `reject`, 0 `defer`. Po zgrupowaniu 10 poprawek: 0 `high`, 3 `medium`, 7 `low`. Każdą uwagę i powód odrzucenia ma `## Review Triage Log`.

Poprawki:
- `medium`: Core kończy tylko grę, którą nazwał dialog; inna gra daje `conflict` jeszcze raz.
- `medium`: testy `busy` przy starcie bez odpowiedzi i przy ocenie końca sesji.
- `medium`: test zakończenia na komputerze B przy żywej sesji na A.
- `low`: DW-307; drugie „Rozłącz”; komentarz `Fixture`; testy `MissingHostPort.QuitGame`, komputera spoza listy, `ForgetProcessTree` i granicy 2 s dla `QuitGame`.

Odrzucone:
- Gra spoza listy komputera przy „Wróć do działającej gry” (BH2, EC4): wymaga gry, której nie ma w liście; poprawka to nowa droga w Core.
- Odmowa bez komunikatu (BH5): tylko przy wyścigu, a UX nie ma tekstu.
- Nieaktualna linia błędu (BH6): znika w tych samych krokach co linia z 3.6.
- Porażka zakończenia po wyjściu z ekranu (BH7, EC6, IA5): pasek dalej pokazuje grę; poprawka wymaga nowego pola kontraktu.
- `_ending` bez granicy czasu (BH8): fałszywe, host zawsze odpowiada.
- Okno `quit` a pulpit (BH9): okno pojawia się do 1,5 s po wyborze w MediaStation.
- Drugie okno `quit` albo powrót okna (BH10, IA8): nikt tego nie widział; próba czeka na UM760.
- `endGame` w czasie „Rozłącz” (EC1): fałszywe, oba wyniki wychodzą poprawnie.
- Back w czasie zamiany (EC2): tak mówi plan.
- Zamiana przy `unknown` i `noneOwn` bez `quit` (IA4): tak mówi AD-30.
- Brak „Zakończ grę” na paskach `startFailed`, `lost` i obraz (IA6): tak mówi kryterium.
- Dawny wpis bez dialogu (IA7): INV-8 i AD-10.

**Ponowny przegląd:** `followup_review_recommended: true` (trzy poprawki `medium`). Ryzyko niesprawdzone: strażnik `_namedConflict` w `OnStartAnswer` powstał po soczewkach, więc żadna go nie czytała. To on decyduje, czy `quit` może pójść po `replaceRunning`.

**Weryfikacja.** `dotnet test` 9038 z 9038, `npm test` 3077 z 3077, `test:edge` 208 z 208, `typecheck` z kodem 0. Macierz I/O: każdy z 21 wierszy ma przechodzący test. Komendy, kody i logi ma `## Verification`.

**Ryzyka zostające (odbiór na UM760).**
- `quit` z uuid na prawdziwym komputerze.
- Kod wyjścia `quit` na komputerze bez gry.
- Prawdziwe okno Qt po minimalizacji (DW-307).
- Porażka „Zakończ grę” nie pokazuje się, gdy użytkownik wyjdzie z ekranu komputera przed wynikiem.

`bmad-build-auto` is deprecated in favor of `bmad-agent-dev` (Amelia) in auto mode.
