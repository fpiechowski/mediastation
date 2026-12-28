---
title: 'Gra uruchomiona z ekranu komputera wraca na swoje miejsce i mówi, jak się skończyła'
type: feature
ticket: '6'
created: '2026-12-28'
status: built
baseline_revision: '640d03dc4be25067dc2eeaa2266498fdedf226e4'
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
deferred: []
---

<intent-contract>

## Intent

**Traces:** E03-REQ-13, E03-REQ-14, E03-REQ-15, E03-REQ-23, OKR-2, INV-4, INV-5, INV-8

**Problem:** OK na okładce gry nic nie robi. MediaStation nie ma sesji gry, nie wie, jak gra się skończyła, i nie ma miejsca, które o tym mówi.

**Approach:** Core dostaje jeden stały wpis `moonlight-session` ze zmiennym celem, regułę „Przed startem” i czystą funkcję wyniku końca (AD-30). Shell wysyła `launchGame` i pokazuje pasek sesji nad siatką. MoonlightHost zamyka klienta sesji bez `quit` i zgłasza brak okna strumienia.

## Boundaries & Constraints

**Always:**
- INV-4 (granie bez listy hostów), INV-5 (aktualizacja nie zmienia kafelków) i INV-8 (reszta kontraktu MVP). Obowiązują AD-4, AD-10, AD-15, AD-16, AD-25, AD-26, AD-29 i AD-30.
- Core ma decyzje, czas i korelację. Shell nie porównuje gier i nie liczy `gameEnded` ani `otherGameTitle`.
- Stan gry nigdy nie kończy sesji. Sesję kończy tylko zdarzenie klienta albo wybór użytkownika.
- Sesja nigdy nie wysyła `quit`, przy żadnym wyniku i przy żadnym stanie komputera.
- Klucz klienta, adresy, nazwy komputerów i tytuły gier nie trafiają do logu, do `ToString()` ani do fixture'ów. Do logu mogą trafić `hostId` i `gameId`. Testy używają nazw `TEST-PC-<n>` i `TEST-GAME-<n>`.
- Pole bez wartości ma w kontrakcie jawne `null`. Teksty pochodzą ze słowników `pl` i `en`.
- Dev zaczyna od gałęzi, która ma kod biletu 3.8 (zadanie 1). Kotwice niżej używają nazw z 3.8.

**Never:**
- „Rozłącz”, „Zakończ grę”, `endGame`, `disconnectGame`, `replaceRunning`, dialog o innej grze i DW-307: 3.7. Bilet 3.6 daje tylko `gameResult` z `conflict` i nie uruchamia gry.
- Przypięte gry i `otherGameTitle` w snapshocie: 3.9. Czytnik magazynu: 3.10. Czytnik gier: 3.11.
- Jeden klient poza sesją, adopcja po restarcie, obcy klient i DW-308: 3.12.
- Sekcja Moonlight, `openFailure` i znak `opened` są z 3.8. Bilet 3.6 ich używa i ich nie zmienia.
- Zmiana `apps.json`, `input.json`, `settings.json` i danych Moonlight. Zmiana dawnego wpisu z `host` i `app`: jego zamknięcie dalej kończy grę (AD-10).
- Odczyt stanu, gdy gra jest na pierwszym planie. Timer w Shell, który pyta komputer.

## I/O & Edge-Case Matrix

| ID | Scenario | Input / State | Expected Output / Behavior | Error Handling |
|----|----------|--------------|---------------------------|----------------|
| E03-REQ-13 | Start | OK na grze; świeży stan `none`, `noneOwn`, `unknown` albo ta sama gra | „Uruchamiam…” na okładce, `SetAppRegistry`, `StartApp`, `gameResult{ok: true}` | Moonlight brak: brak startu, `moonlightMissing` i linia z 3.8 |
| E03-REQ-13 | Komputer nie odpowiada | brak odpowiedzi w 2 s albo odpowiedź „nie działa” | brak procesu, `computerOff`, siatka zmienia się w komunikat | Późna odpowiedź ze starym `cmdId` nie uruchamia gry |
| E03-REQ-13 | Komputer bez pary | świeży stan `unpaired` | brak procesu, `computerUnpaired`, komunikat stanu | — |
| E03-REQ-13 | Inna gra | świeży stan: inna gra | brak startu i brak `StopApp`; `gameResult` z `conflict{ gameId, title }` | Tytuł nieznany: `title: null` |
| E03-REQ-13 | OK na grze żywej sesji | sesja w tle, `gameEnded: false` | powrót do okna, zero pytań, zero `StartApp` | — |
| E03-REQ-13 | „Wróć do obrazu” | sesja w tle, `gameEnded: true` | powrót do okna, zero pytań, zero `StartApp` | Sesji już nie ma: `unknownGame` |
| E03-REQ-13 | OK na grze z `gameEnded` | świeży stan `none` albo `noneOwn`; potem ta gra | nowy start po końcu klienta; przy tej grze powrót do okna | Inna gra: `conflict`, klient żyje dalej |
| E03-REQ-15 | Żywy klient sesji | start innej gry | `StopApp` bez `quit`, `StartApp` dopiero po `ProcessExited` | Termin `Stopping`: `Failed`, `appCloseFailed`, brak `StartApp` |
| E03-REQ-15 | Home w czasie czekania | Home przed odpowiedzią albo przed `ProcessExited` | brak `StartApp`, `gameResult{ok: false, cancelled}` | — |
| E03-REQ-14 | Wynik końca | każdy wiersz tabeli AD-30 | nazwany wynik; `Failed` tylko dla `lost` i `startFailed` | Odczyt sprzed wyzwalacza się nie liczy |
| E03-REQ-14 | Okno znika, proces żyje | brak okna strumienia przez 3 s | ekran MediaStation od razu, pytanie, wynik, zamknięcie klienta | Okno wraca przed 3 s: nic się nie dzieje |
| E03-REQ-14 | Koniec w tle | proces kończy się, sesja w tle | zmienia się kafelek i pasek; brak `focusRequest` | — |
| E03-REQ-14 | Znacznik | `none` sprzed startu, szybki Home; potem `none`, `unknown`, gra sesji | `gameEnded`: `false`, `true`, `true`, `false` | Brak odpowiedzi nic nie zmienia |
| E03-REQ-14 | Druga gra po `startFailed` | inna gra, `none`, `noneOwn`, `unknown`, brak odpowiedzi, ta sama gra, gra bez nazwy, inna gra | `otherGameTitle`: nazwa, sześć razy `null`, nazwa | `lost`: zawsze `null` |
| E03-REQ-13 | Własna gra | MediaStation rozłączyła swoją grę; stan `unknown`, potem `noneOwn` | „W grze” i pasek; potem bez nich | Każdy pewny odczyt kasuje pamięć |
| E03-REQ-13 | Ukrycie komputera | „Ukryj kafelek” przy sesji w tle | `StopApp` bez `quit`, potem zapis ukrycia | Klient się nie kończy: `appCloseFailed` w ustawieniach, kafelek zostaje |
| E03-REQ-13 | Prośba bez sensu | nieznany `hostId` albo `gameId`; druga prośba w czasie startu | `unknownGame` i nowy odczyt listy; `busy` | Jeden `gameResult` na `requestId` |
| INV-4 | Brak odczytu hostów | port katalogu nie daje komputerów | kafelek całej aplikacji Moonlight startuje jak dziś; wpis sesji go nie zasłania | — |

</intent-contract>

## Code Map

Nazwy z 3.8 są na gałęzi `ticket/3.8-sekcja-moonlight-pokazuje-program-komputery-i` (`git show <gałąź>:<plik>`).

**Core** (`src/MediaStation.Core/`)
- `Orchestrator/Orchestrator.cs` -- konstruktor, `Handle`, `Snapshot()`, `AppState`, `OrchestratorResult` (od 3.8 `partial`).
- `Orchestrator/Orchestrator.Moonlight.cs` -- `OnMoonlightComputerRead` (dopasowanie po `AskCmdId`), `PlanRound`, `PlanMoonlight`, `TakeMoonlight`, `Tiles()`, `TileSnapshot`, `ComputersShow` (`false`, gdy aplikacja jest `Foreground`), klasa `Computer` z `Project()`.
- `Orchestrator/Orchestrator.MoonlightProgram.cs` (3.8) -- wzorzec wewnętrznego wpisu `_link`: `app != _link` w `Tiles()`, ustawieniach i polach tekstu. `ApplyMoonlightAbsence` ustawia `Unavailable/MoonlightMissing` każdemu wpisowi `moonlight`, więc obejmie też sesję.
- `Orchestrator/Orchestrator.Launch.cs` -- `Launch`, `OnResume`, `_pendingStarts`. `Orchestrator.Stop.cs` -- `OnStop`, `PendingStop`. `Orchestrator.Attach.cs` -- `Starting` → `Foreground` albo kompensacja do `Background`.
- `Orchestrator/Orchestrator.Failures.cs` i `.Timers.cs` -- `OnProcessExited`, `OnCommandFailed`, `EnterNotRunning`, `EnterFailed`. Dwie ostatnie ustawiają `_focus` na `app.AppId`; dla sesji to błąd.
- `Orchestrator/Orchestrator.Home.cs` -- `OnHome` zawsze zwiększa `_transitionId`.
- `Orchestrator/Orchestrator.Settings.cs` -- `OnSetTileHidden` (l. 48), `AfterClose` (l. 132), `SettleCloses` (l. 279). Klucz `_closeWaits` to id kafelka.
- `Config/AppsConfig.cs` l. 73 -- `MoonlightApp`, `IsAppMode`. `Config/BuiltInConfig.cs`, `Config/AppRegistry.cs` -- wolny id z sufiksem `-2`.
- `Contracts/` -- `ShellMoonlight.cs`, `ShellSnapshot.cs` (`ComputerSnapshot`, `FocusRequest`), `MoonlightMessages.cs`, `AppCommands.cs` (`SetAppRegistry`), `MessageTypes.cs`, `Envelope.cs`, `ContractJson.cs`.
- `Moonlight/RunningGame.cs` -- stan gry. Nie zmieniaj. `Strings/strings.pl.json`, `strings.en.json`.

**App** (`src/MediaStation.App/`)
- `Hosts/Moonlight/MoonlightHost.cs` -- `StopSessionAsync` (strumień kończy się dziś przez `StopSessionWithQuitAsync`), `ObserveWindowAsync`, `StreamWindowMissing`, `ExitCodeOf`, `StartCoreAsync` (`appLaunch` loguje linię komend), `FailStartedProcess` (`moonlightLogHints`).
- `Hosts/Moonlight/MoonlightCli.cs` -- `BuildArguments`, `FindQtMainWindow`. `Hosts/ProcessAppHost.cs` -- `CloseAndKillAsync`, `TryReportWindowChange`, `AwaitExit`.
- `Hosts/Catalog/MoonlightCatalog.cs` -- `AskTimeout` 2 s, `ReadTimeout` 5 s, `AskOneAsync`, `OverHttpsAsync` (po terminie zostaje wartość z HTTP).
- `Orchestrator/OrchestratorLoop.cs` -- kolejność publikacji; log stanów powstaje tylko z kafelków snapshotu. `Shell/ShellOutbox.cs`, `ShellBridge.cs`, `ShellMessageGate.cs` -- wzór: `settingResult`. `CompositionRoot.cs` l. 419.

**Shell** (`web/shell/src/`)
- `computerNav.ts` -- `bodyOf`, `updateComputer`, `press`, `computerAction`, `computerClick`, `BLOCK_MS`; z 3.8 `opened`, `failedAfter`. `moonlightRows.ts` (3.8) -- `openFailureOf`.
- `focus.ts` -- `applyFocusRequest`, `keepsComputer`/`keepsScreen`, `applyMoonlight`, `atComputer`, menu kafelka (l. 177, 273).
- `ComputerScreen.tsx`, `tileView.ts` (`computerStatus`, `titled`), `bridge.ts` (`isMoonlight`, `isMoonlightComputer`), `App.tsx`, `tokens.css` (`--tabs-top`, `.cover*`), `settingsNav.ts` l. 748 (pytanie o ukrycie, gdy kafelek ma stan `background`), `SettingsScreen.tsx` l. 348.

**Testy** -- `tests/MediaStation.Core.Tests/`: `OrchestratorComputerScreenTests.cs` (pomocnicze `Start`, `Open`, `Answer`, `Elapse`), `MoonlightPrivacyTests.cs`, `CoreMessageContractTests.cs`, `ShellSnapshotContractTests.cs`, `MoonlightHostTests.cs`, `CommandRouterTests.cs`, `ShellOutboxTests.cs`, `ShellMessageGateTests.cs`, `CompositionRootStartupOrderTests.cs` (l. 56 sprawdza kolejność argumentów). `web/page/edge/shell-computer-screen.edge.test.ts` (trzy skale, `pl` i `en`, `CUT`). Oba projekty testów łączą pliki App po jednym w `.csproj`.

## Tasks & Acceptance

**Execution:**
- [x] `git` (gałąź biletu) -- scal `master`, gdy ma już 3.8; inaczej scal gałąź 3.8. Sprawdź, że jest `ShellOpenFailure` i `moonlightRows.ts` -- pasek używa drogi z 3.8.
- [x] `src/MediaStation.Core/Moonlight/MoonlightSessionRules.cs` -- dodaj dwie czyste funkcje: „Przed startem” i wynik końca, dokładnie według dwóch tabel AD-30 -- tabele AD-30 mają jedno miejsce.
- [x] `tests/MediaStation.Core.Tests/MoonlightSessionRulesTests.cs` -- jeden przypadek na wiersz obu tabel, razem z `noneOwn`, inną grą i brakiem odpowiedzi -- dowód tabel.
- [x] `src/MediaStation.Core/Config/AppsConfig.cs`, `BuiltInConfig.cs`, `AppRegistry.cs` -- dodaj wpis sesji z wolnym id i znakiem `[JsonIgnore]`; `IsAppMode` ma dla niego `false` także bez celu -- schemat `apps.json` się nie zmienia.
- [x] `src/MediaStation.Core/Contracts/` (`GameMessages.cs` nowy, `ShellMoonlight.cs`, `ShellSnapshot.cs`, `MoonlightMessages.cs`, `MessageTypes.cs`, `Envelope.cs`, `ContractJson.cs`) -- dodaj `launchGame`, `gameResult`, zdarzenie `StreamWindowLost`, znak pytania przed startem i pola z Design Notes -- kontrakt ma jedno źródło.
- [x] `src/MediaStation.Core/Orchestrator/Orchestrator.MoonlightSession.cs` -- nowy plik `partial`: prośba o start, wyzwalacze końca, ocena, `gameEnded`, `lastOutcome`, własna gra, `origin`, ślad w logu -- cała sesja stoi w jednym miejscu.
- [x] `src/MediaStation.Core/Orchestrator/` (`Orchestrator.cs`, `.Launch`, `.Stop`, `.Attach`, `.Failures`, `.Timers`, `.Home`, `.Startup`, `.Settings`, `.Moonlight`) -- podłącz sesję; wyłącz ją z `Tiles()`, ustawień, pól tekstu, `LaunchApp`, `CloseApp`, `RestartApp`, startowej sondy i wyboru wpisu całej aplikacji; ukrycie komputera zamyka najpierw klienta -- sesja nie jest kafelkiem.
- [x] `src/MediaStation.App/Hosts/Catalog/MoonlightCatalog.cs` -- pytanie przed startem ma na HTTP i HTTPS razem 1,8 s; po tym czasie zostaje wartość z HTTP -- wolny HTTPS nie robi z włączonego komputera wyłączonego.
- [x] `src/MediaStation.App/Hosts/Moonlight/MoonlightHost.cs`, `MoonlightCli.cs` -- sesja: zamknięcie bez `quit`, kod wyjścia w `ProcessExited`, obserwator okna z terminem 3 s, log bez tytułu i bez `moonlightLogHints` -- AD-30 i prywatność.
- [x] `src/MediaStation.App/` (`Shell/ShellMessageGate.cs`, `ShellOutbox.cs`, `ShellBridge.cs`, `Orchestrator/OrchestratorLoop.cs`, `CompositionRoot.cs`) -- przepuść `launchGame`; wyślij `gameResult` raz, po `moonlight`; przed `ready` odrzuć go z wpisem `warn` -- wzór `settingResult`.
- [x] `src/MediaStation.Core/Strings/strings.pl.json`, `strings.en.json` -- dodaj teksty z Design Notes -- E03-REQ-23.
- [x] `tests/MediaStation.Core.Tests/OrchestratorGameSessionTests.cs` -- nowy plik: wszystkie wiersze macierzy dla Core, INV-4, INV-5 i test „koniec sesji z `unknown` nigdy nie wysyła `quit`” -- ryzyko `high`.
- [x] `tests/MediaStation.Core.Tests/` (`MoonlightHostTests.cs`, `MoonlightPrivacyTests.cs`, `CoreMessageContractTests.cs`, `ShellSnapshotContractTests.cs`, `CommandRouterTests.cs`, `ShellOutboxTests.cs`, `ShellMessageGateTests.cs`, `OrchestratorLoopTests.cs`, `CompositionRootStartupOrderTests.cs`, testy katalogu) -- sprawdź host, log, jawne `null`, kolejkę i termin 1,8 s; host ma też test, że dawny wpis dalej wysyła `quit` -- granice zostają bez zmian.
- [x] `web/shell/src/bridge.ts`, `sessionBar.ts` (nowy), `computerNav.ts`, `focus.ts`, `App.tsx` -- przyjmij nowe pola, policz pasek czystą funkcją, dodaj wiersz paska do nawigacji, wyślij `launchGame`, obsłuż `gameResult` i `focusRequest` z `gameId` -- zachowanie paska.
- [x] `web/shell/src/SessionBar.tsx` (nowy), `ComputerScreen.tsx`, `tileView.ts`, `SettingsScreen.tsx`, `tokens.css` -- pokaż pasek, chip „Uruchamiam…”, linię kafelka w tle i tekst dialogu ukrycia komputera; menu kafelka nie otwiera się na komputerze -- UX.
- [x] `web/shell/src/*.test.ts(x)` -- testy priorytetu paska, fokusu, blokady 500 ms, `gameResult` i drugiego zdania -- szybki dowód reguł Shell.
- [x] `web/page/edge/shell-session-bar.edge.test.ts` (nowy), `shell-computers.edge.test.ts` -- L3 w `pl` i `en` przy skali 1, 1,5 i 3: wszystkie treści paska, długa nazwa, `nazwa → null → nazwa`, kafelek w tle -- E03-REQ-23.
- [x] `_bmad-output/initiative-mediastation-mvp/architecture-mediastation/architecture-mediastation.md` -- dopisz `[zbudowane, ticket 3.6, <data> (auto)]` przy zbudowanych punktach AD-25, AD-26, AD-29 i AD-30; nie zmieniaj reguł -- polecenie z Notes biletu.

**Acceptance Criteria:**

*Start i powrót*
- E03-REQ-13: WHEN użytkownik naciśnie OK na grze i nic nie działa, MediaStation shall pokazać „Uruchamiam…” na okładce i uruchomić `stream` na pełnym ekranie.
- E03-REQ-13: WHEN użytkownik uruchamia grę, Orchestrator shall czekać na świeży stan komputera najwyżej 2 s.
- E03-REQ-13: IF komputer jest wyłączony albo bez pary, THEN MediaStation shall nie uruchamiać klienta i pokazać komunikat tego stanu na ekranie komputera.
- E03-REQ-13: WHEN użytkownik wybierze grę, która już działa, albo „Wróć do gry”, MediaStation shall wrócić do niej bez dialogu.
- E03-REQ-13: WHEN użytkownik naciśnie Home w trakcie gry, MediaStation shall pokazać ekran główny z fokusem na kafelku komputera, z którego gra ruszyła, i wyciszyć grę.
- E03-REQ-13: WHEN użytkownik wybierze grę żywej sesji bez `gameEnded`, MediaStation shall wrócić do jej okna bez odczytu stanu i bez nowego klienta.
- E03-REQ-13: IF ta sesja ma `gameEnded`, THEN MediaStation shall uruchomić grę od nowa według tabeli „Przed startem”.
- E03-REQ-13: IF świeży stan przed tym startem to znowu gra tej sesji, THEN MediaStation shall wrócić do okna.

*Klient sesji*
- E03-REQ-15: WHEN użytkownik uruchamia grę, a klient sesji żyje i nie jest to powrót do jego gry, MediaStation shall najpierw zamknąć go bez `quit` i czekać na jego koniec.
- E03-REQ-15: IF zamknięcie przekroczy termin `Stopping`, THEN MediaStation shall nie uruchamiać nowego klienta, dać poprzedniemu wpisowi `Failed`, a grze `gameResult{ ok: false, errorCode: appCloseFailed }`.
- E03-REQ-15: WHEN użytkownik naciśnie Home przed `ProcessExited` poprzedniego klienta, Orchestrator shall anulować start.

*Koniec sesji*
- E03-REQ-14: WHEN klient się skończy albo okno strumienia zniknie na 3 s, MediaStation shall spytać komputer o stan i wybrać `ended`, `disconnected`, `lost` albo `startFailed` według tabeli AD-30.
- E03-REQ-14: IF odczyt stanu zaczął się przed tym zdarzeniem, THEN Core shall go nie używać do wyniku.
- E03-REQ-14: WHEN sesja na pierwszym planie się skończy, MediaStation shall wrócić na ekran i pozycję, z których gra ruszyła.
- E03-REQ-14: WHEN sesja dostanie wynik, host shall zamknąć klienta, który jeszcze żyje.
- E03-REQ-14: WHILE klient żyje i ma okno strumienia, także zminimalizowane, MediaStation shall utrzymać sesję przy każdym stanie komputera i nie zamykać klienta z powodu `none` ani `noneOwn`.
- E03-REQ-14: WHEN odczyt, który zaczął się po pokazaniu okna strumienia, poda `none`, `noneOwn` albo inną grę, Core shall ustawić `gameEnded` w `moonlight` i w snapshocie.
- E03-REQ-14: WHEN taki odczyt poda grę tej sesji, Core shall cofnąć `gameEnded`; `unknown` i brak odpowiedzi shall go nie zmieniać.
- E03-REQ-14: WHILE gra jest na pierwszym planie, Core shall nie czytać stanu komputera.
- E03-REQ-14: IF sesja kończy się przy stanie `unknown`, THEN MediaStation shall nie wysłać `quit`.

*Pasek sesji*
- E03-REQ-14: IF wynik to `lost` albo `startFailed`, THEN pasek sesji shall pokazać komunikat i przycisk ponowienia.
- E03-REQ-14: IF wynik to `startFailed`, THEN pasek shall mieć obok ponowienia „Otwórz Moonlight”.
- E03-REQ-13: WHILE na komputerze działa gra, a pasek nie pokazuje komunikatu nieudanego startu, ekran komputera shall pokazywać pasek z fokusem startowym na „Wróć do gry”.
- E03-REQ-13: WHILE sesja jest w tle i ma `gameEnded`, pasek shall pokazywać ikonę `computer`, „Obraz z tego komputera jest w tle” i [Wróć do obrazu] z fokusem startowym.
- E03-REQ-14: WHILE `lastOutcome` ma `hostId` tego komputera i `outcome` `startFailed`, pasek shall pokazywać „Nie udało się połączyć z grą”, [Spróbuj ponownie] z fokusem startowym i [Otwórz Moonlight] zamiast „Działa: <gra>”.
- E03-REQ-14: WHILE `outcome` to `startFailed`, ostatnia odpowiedź komputera to `game` innej gry, a jej nazwa jest znana, Core shall podawać tę nazwę w `lastOutcome.otherGameTitle`; w każdym innym razie pole shall mieć `null`.
- E03-REQ-14: WHILE pasek pokazuje ten komunikat, a `lastOutcome.otherGameTitle` nie jest `null`, pasek shall mieć pod komunikatem „Na tym komputerze działa <gra>.” z tą nazwą.
- E03-REQ-14: IF nazwa innej gry nie mieści się w drugim zdaniu, THEN pasek shall skrócić samą nazwę wielokropkiem i pokazać resztę zdania w całości.
- E03-REQ-14: WHEN `lastOutcome.otherGameTitle` zmieni się na `null`, Shell shall usunąć tylko drugie zdanie, a komunikat, przyciski, fokus i miejsce siatki shall zostać bez zmian.
- E03-REQ-14: WHEN Core wysyła `StartApp` następnej gry, Core shall usunąć `lastOutcome`; prośba bez tego startu shall go zostawić bez zmian.
- E03-REQ-14 (UX-49): IF okno Moonlight otwarte z paska się nie otworzy, THEN ekran komputera shall pokazać „Nie udało się otworzyć Moonlight. Spróbuj jeszcze raz.” pod nazwą i zostawić pasek i fokus.

*Kafelek, ukrycie i język*
- E03-REQ-13: WHILE gra z MediaStation jest w tle, kafelek komputera shall pokazywać „W tle · <gra>”, a przy `gameEnded` „W tle · wyciszony” bez nazwy gry.
- E03-REQ-13: WHILE MediaStation rozłączyła grę, którą sama uruchomiła, i stan to `unknown`, MediaStation shall pokazywać ją jako „W grze”; przy `noneOwn` shall jej nie pokazywać.
- E03-REQ-13: WHEN użytkownik potwierdzi w dialogu ukrycie komputera z grą w tle, MediaStation shall tylko ją rozłączyć.
- E03-REQ-23: Nowe teksty shall pochodzić ze słowników `pl` i `en`, a pasek sesji shall być ostry przy skali 1, 1,5 i 3.
- OKR-2: WHEN użytkownik jest na ekranie głównym, MediaStation shall pozwolić dojść samymi strzałkami i OK do gry na włączonym komputerze, bez okna Moonlight.
- E03-REQ-05: MediaStation shall nie zapisać tytułu gry, nazwy komputera, adresu ani klucza w logu w całym przebiegu sesji, także przy `startFailed` i `lost`.
- INV-4: IF MediaStation nie umie odczytać hostów z Moonlight, THEN kafelek całej aplikacji Moonlight shall nadal pozwalać grać.
- INV-5: WHEN MediaStation startuje po aktualizacji z istniejącym `apps.json` i `preferences.json`, MediaStation shall pokazać te same kafelki i nie dodać kafelka sesji.
- INV-8: Dawny wpis `apps.json` z `host` i `app` shall startować i kończyć grę przy zamknięciu jak przed tym biletem.

## Implementation Notes

Etap dev na **ALDER** (płyta `B760 Pro RS/D4`), 2026-12-28.

- Zadanie 1: `master` nie miał 3.8, więc dev scalił gałąź 3.8 (`fe34571c`). Scalenie to commit `640d03dc`. Jeden konflikt, w `tests/MediaStation.Core.Tests/HostSessionRaceTests.cs`: testy z przeglądu 2.12 zostały, a komentarz liczy już pięć testów (z 3.8).
- `baseline_revision` to commit scalenia `640d03dc`, a nie `2567fdae`: scalenie jest warunkiem startu i nie ma kodu 3.6 (auto).
- Kontrakt: nowe pola (`startingGame`, `session`, `lastOutcome`, `running`, `computer.session`, `focusRequest.gameId`) są opcjonalne z domyślnym `null` i idą w JSON jako jawne `null` (auto).
- Wynik końca `null` znaczy koniec oczekiwany. Komputer, który zniknął z listy, liczy się jak brak odpowiedzi (auto).
- Po wyniku z żywym klientem Core sam wysyła `StopApp` sesji; `lost` daje `Failed` po jego końcu. Nieudany start w czasie `Starting` też wysyła `focusRequest` (auto).
- Termin `Starting` z żywym procesem zamyka klienta i daje `startFailed`. Nowe `launchGame` w czasie oceny końca zamyka klienta (auto).
- Własna gra przy `unknown` nie ma nazwy, gdy lista jej nie ma; pasek pokazuje wtedy „W grze”. `requestId` z Shella to `g<n>` (auto).
- Linia o nieudanym zamknięciu (`appCloseFailed`) nazywa tytuł ostatniej sesji, a bez niego „Moonlight” (auto).
- Testy: `CommandRouterTests` i `MoonlightPrivacyTests` bez zmian. `CommandRouter` nie ma nowej komendy, a tytuł w logu i w `ToString()` sprawdza `OrchestratorGameSessionTests`. Test „koniec sesji z `unknown` nie wysyła `quit`” stoi w hoście (`MoonlightHostTests`), bo Core nie ma komendy `quit` (auto).

- Nazwa pliku: czysta funkcja paska stoi w `web/shell/src/sessionBarRules.ts`, a nie w `sessionBar.ts` z zadania. `sessionBar.ts` i komponent `SessionBar.tsx` różnią się tylko wielkością liter, więc na Windows import komponentu brał plik z funkcją (auto).
- Po ostatnim przebiegu dev scalił `master` z 6.2 (`2760d7ff`) i z 2.12 (`6db4dfb3`).

Czerwone testy z pierwszych przebiegów (logi w `%TEMP%\mediastation-briefs\`, wszystkie naprawione):

- `3.6-dev-test-1.log` (tylko `MediaStation.Core.Tests`, filtr), klasa `OrchestratorGameSessionTests` — błędy stanowiska testowego: `Without_computers_the_tile_of_the_whole_application_works_as_before`, `Only_a_certain_answer_of_a_question_after_the_window_changes_the_marker`, `An_ended_game_starts_again_after_its_client_ends` (`NoneOwn`, `None`), `Another_game_after_an_ended_one_keeps_the_client`, `An_answer_to_a_question_from_before_the_trigger_does_not_count`, `A_request_that_makes_no_sense_gives_one_answer_and_a_new_read`, `A_game_that_MediaStation_disconnected_shows_while_the_computer_cannot_say`, `A_client_that_disconnected_leaves_its_game_as_the_own_game`, `After_a_lost_connection_no_other_game_is_named`, `An_ended_game_that_the_computer_gives_again_comes_back_to_its_window`, `After_a_failed_start_another_game_of_the_computer_is_named`.
- `3.6-dev-test-2.log` (`dotnet test`), 9 testów w `tests/MediaStation.Core.Tests/`: `ShellSnapshotContractTests` (`Envelope_wraps_snapshot`, `Shell_osk_true_serializes_as_a_boolean_after_the_focus_request_and_round_trips`, `Placeholder_screen_serializes_apps_and_focus_request`), `MoonlightHomeRegressionTests.The_home_screen_of_a_home_without_computers_is_the_same_as_before` — nowe pole `focusRequest.gameId`; `CoreMessageContractTests` (`Registry_names_are_unique_camel_case_and_do_not_collide_with_bridge_types`, `Export_schemas_covers_shell_snapshot_registered_records_and_config_files_only`) — nowe komunikaty; `OrchestratorGameSessionTests` (`An_answer_to_a_question_from_before_the_trigger_does_not_count`, `A_client_closed_during_the_evaluation_for_another_computer_leaves_the_own_game`) i `MoonlightHostTests.A_session_stop_closes_the_stream_window_without_quit` — błędy ustawienia testu.
- `3.6-dev-test-3.log` (`npm test`), 28 testów w `web/shell/src/`: `App.test.tsx` (6), `ComputerScreen.test.tsx` (21), `moonlightSection.test.tsx` (1) — wszystkie od kolizji nazw `SessionBar`.
- `3.6-dev-test-4.log` (`npm run test:edge`) — przebieg przerwany: `build:shell` był czerwony, więc brakowało `web/shell/dist`.
- `3.6-dev-test-7.log` i `3.6-dev-test-8.log` (`npm run test:edge`), `web/page/edge/shell-session-bar.edge.test.ts` (`pl` i `en`): tytuł w teście był za krótki, żeby się uciąć, a miejsce siatki mierzyła okładka z fokusem.

Scalenie `master` z 4.1 (`baa15058`): 25 konfliktów, prawie wszystkie to nowe elementy obu biletów w tych samych miejscach, więc zostały oba. Sekcje ustawień idą w porządku z EXPERIENCE: Kafelki, Moonlight, Pilot, Ogólne. Testy 4.1 liczyły sekcje bez „Moonlight”, więc dev poprawił w nich liczbę kroków (auto). Czerwone po scaleniu, naprawione:

- `3.6-dev-test-10.log` (`npm test`), 29 testów w `web/shell/src/`: `App.test.tsx`, `bridge.test.ts`, `learningNav.test.ts`, `settingsNav.test.ts`, `moonlightSection.test.tsx`.
- `3.6-dev-test-13.log` (`npm run test:edge`), 8 testów: `web/page/edge/shell-remote.edge.test.ts` i `shell-settings.edge.test.ts`.

## Plan Change Log

## Review Triage Log

### 2026-12-28 — Review pass
- verdicts: 59 findings — high 0, medium 18, low 34, false 7, maybe-false 0
- findings:
  - `[medium]` `[patch]` BH1: drugie OK przed odpowiedzią gubiło odpowiedź na pierwsze — `focus.ts` trzyma `requestId` pierwszego pytania; test w `computerNav.test.ts`.
  - `[low]` `[reject]` BH2: ukryty komputer może jeszcze uruchomić czekającą grę — trzeba wejść w ustawienia w ciągu około 2 s; poprawka wymaga nowej straży.
  - `[low]` `[reject]` BH3: Back nie anuluje czekającego startu — plan i AD-30 anulują tylko przez Home i powrót z uśpienia; użytkownik sam poprosił o start.
  - `[low]` `[reject]` BH4: konflikt jest cichy — intencja sama wyklucza okno wyboru (3.7: „Bilet 3.6 daje tylko `gameResult` z `conflict`”).
  - `[medium]` `[patch]` BH5: w czasie sprawdzania końca pasek oferował sesję — `SessionMessage()` i `BackgroundSessionOf()` wymagają `_end is null`.
  - `[low]` `[patch]` BH6: gałąź `_end != null` startu gubiła własną grę — dodane `RememberOwnGame` przed `CloseSession`. Część o Finish/`lost` jest fałszywa: plan pamięta grę tylko wtedy, gdy MediaStation sama zamyka klienta.
  - `[low]` `[patch]` BH7: tytuł gry mógł wejść w `MoonlightApp.ToString()` — nadpisany `ToString()` (tylko `Id` i `IsSession`).
  - `[low]` `[patch]` BH8: brak testów nowych ścieżek — dodane testy (wiersze VG).
  - `[low]` `[reject]` BH9: wiersz `ByChoice` nie ma wywołującego — tabela reguł jest pełna, a użyje go 3.7.
  - `[low]` `[reject]` BH10: tekst okna ukrycia po `gameEnded` mówi o grze — rzadki przypadek; poprawka wymaga nowego tekstu i gałęzi.
  - `[low]` `[patch]` BH11: komentarz XML `LogUpdate` stał nad `LogGameSession` — `LogGameSession` przeniesiona.
  - `[false]` `[reject]` BH12: „[do zbudowania]” obok „[zbudowane]” w architekturze — to konwencja dokumentu (np. AD-29 ma oba znaczniki).
  - `[low]` `[patch]` BH13: brak pustych linii między testami — dodane w czterech plikach.
  - `[medium]` `[patch]` E1: koniec nad `Stopping` z czekającym drugim startem mógł dać dwóch klientów — ścieżka `Closing` w `OnStartAnswer` czyści `_end`.
  - `[medium]` `[patch]` E2: okno Qt na pierwszym planie w czasie oceny zostawiało klienta — Finish przy `Foreground` pokazuje Shell i zamyka sesję.
  - `[medium]` `[patch]` E3: `focusRequest` po Back użytkownika w czasie `Starting` — liczy się `_startViewChanges` z chwili prośby o start.
  - `[medium]` `[patch]` E4: to samo co BH5 — ta sama poprawka.
  - `[medium]` `[patch]` E5: to samo co BH1 — ta sama poprawka.
  - `[low]` `[reject]` E6: to samo co BH2.
  - `[medium]` `[patch]` E7: Finish zamyka tylko `Background` — grupa z E2; poprawione.
  - `[medium]` `[patch]` E8: powrót do gry odmawiany w czasie końca — grupa z BH5; pasek nie oferuje sesji w czasie oceny.
  - `[medium]` `[patch]` E9: komunikat po podwójnym OK nie przychodził — grupa z BH1.
  - `[medium]` `[patch]` VG1: brak testu życia `lastOutcome` — test dodany.
  - `[medium]` `[patch]` VG2: brak testu `gameEnded` — test dodany.
  - `[medium]` `[patch]` VG3: brak testu Home z gry z wyciszeniem — test dodany.
  - `[medium]` `[patch]` VG4: brak testu startu w czasie końca i `Stopping` — testy dodane.
  - `[medium]` `[patch]` VG5: brak testu wyjścia klienta w czasie pytania — test dodany.
  - `[medium]` `[patch]` VG6: brak testu użytkownika, który poszedł dalej — Theory dodana.
  - `[low]` `[patch]` VG7: brak testu pokazania i drugiego ukrycia — test dodany.
  - `[medium]` `[patch]` VG8: brak testów reguł własnej gry — testy dodane.
  - `[low]` `[patch]` VG9: brak testu, że start nie sonduje wpisu sesji — test dodany.
  - `[low]` `[patch]` VG10: brak testu logu `moonlightSession` — `OrchestratorLoopTests` rozszerzony.
  - `[low]` `[patch]` VG11: brak testu `gameResult` w `ShellBridge` — test dodany.
  - `[low]` `[patch]` VG12: brak testu powrotu okna w 3 s — test dodany.
  - `[low]` `[patch]` VG13: brak testu diagnostyki po przekroczeniu czasu — test dodany.
  - `[low]` `[patch]` VG14: brak testu kodu wyjścia — test dodany.
  - `[medium]` `[patch]` VG15: brak testu przekazania `gameResult` w `App.tsx` — test w `App.test.tsx`.
  - `[low]` `[patch]` VG16: brak testu Home z okna otwartego z paska — test w `computerNav.test.ts`.
  - `[low]` `[patch]` VG17: brak testu linii o braku Moonlight po starcie gry — test w `App.test.tsx`.
  - `[low]` `[patch]` VG18: brak testu przesunięcia siatki z fokusem na pasku — test w `ComputerScreen.test.tsx`.
  - `[low]` `[patch]` VG19: brak testu tytułu w linii `appCloseFailed` po końcu sesji — test w `computerNav.test.ts`.
  - `[low]` `[patch]` VG20: brak testu tekstu okna ukrycia komputera — test w `SettingsScreen.test.tsx`.
  - `[low]` `[patch]` VG (inne): komentarz XML `LogUpdate` — to samo co BH11.
  - `[low]` `[patch]` I1: życie `lastOutcome` bez testu — test z VG1.
  - `[low]` `[patch]` I2: ponowienie po `failed` bez testu — test `A_start_removes_the_last_result_and_a_refused_request_keeps_it`.
  - `[low]` `[patch]` I3: wyciszenie i fokus po Home bez testu — test z VG3.
  - `[low]` `[patch]` I4: powrót okna bez testu — test z VG12.
  - `[low]` `[patch]` I5: brak testu, że gra na pierwszym planie nie jest odpytywana — test dodany.
  - `[low]` `[patch]` I6: termin zamykania i `Failed` bez testu — test dodany (ponowienie zamyka znowu).
  - `[low]` `[patch]` I7: prywatność logu bez testu na poziomie pętli — testy z VG10 i VG13.
  - `[low]` `[patch]` I8: linia UX-49 przy pasku i okno ukrycia bez testu — testy z VG16, VG17 i VG20.
  - `[low]` `[reject]` I9: OKR i INV mają tylko zastępcze dowody — sprawdzenia na żywo są wyłączone; test INV-5 dodany.
  - `[false]` `[reject]` I10: po `lost` pasek ma etykietę „Wróć do gry” — tak mówi tabela UX w planie.
  - `[false]` `[reject]` I11: `startFailed` nie czeka na odpowiedź komputera — tak mówi plan (Design Notes, „Koniec”); odpowiedź daje później tylko `otherGameTitle`.
  - `[false]` `[reject]` I12: brak `focusRequest`, gdy użytkownik poszedł dalej — tak mówi plan (Design Notes, „Koniec”); test z VG6.
  - `[false]` `[reject]` I13: kafelek z sesją w tle bez tytułu pokazuje „W tle · wyciszony” — `tileView.ts` ma ten tekst właśnie dla braku tytułu i dla `gameEnded`.
  - `[false]` `[reject]` I14: pierwszeństwo paska w Shellu — wynika z intencji.
  - `[low]` `[patch]` I15: nazwy testowe poza wzorem `TEST-GAME-<n>` — zmienione w teście Edge.
  - `[false]` `[reject]` I16: znaczniki w architekturze — wymaga ich zadanie 18 planu.
- Kolejność: testy w tle czekały na mutex bramki w czasie, gdy trwały poprawki; uruchomienia widzą więc drzewo po poprawkach.

## Design Notes

Maszyna planu: **ALDER** (płyta `B760 Pro RS/D4`), 2026-12-28. Wszystkie wybory niżej to `(auto)`.

**Wpis sesji.** Jeden `AppState` typu `moonlight` stoi w `_apps` od startu, więc straż pierwszego planu, okna, dźwięk i Home działają bez zmian. Cel (`Host` to uuid, `App` to surowy tytuł) idzie do hosta nowym `SetAppRegistry` w tym samym kroku, tuż przed `StartApp`. `StartApp` się nie zmienia. Rejestr wysłany z innego powodu ma dalej aktualny cel.

**Kontrakty.**

```text
launchGame   { requestId, hostId, gameId|null }   null = powrót do okna żywej sesji
gameResult   { requestId, action: launch, ok, errorCode|null, conflict: { gameId, title|null }|null }
errorCode    computerOff | computerUnpaired | appCloseFailed | cancelled | busy | unknownGame | moonlightMissing
moonlight    + startingGame { hostId, gameId } | null
             + session { hostId, gameId, title, background, gameEnded } | null
             + lastOutcome { hostId, gameId, outcome, otherGameTitle|null } | null
             komputer: + running { gameId, title|null } | null
snapshot     computer: + session { title, gameEnded } | null (tylko sesja w tle)
focusRequest + gameId | null
```

- `session` jest w komunikacie, dopóki klient żyje po pokazaniu okna. `ComputerGame` zostaje bez `gameId` (AD-30).
- `gameResult{ok: true}` wychodzi w kroku ze `StartApp` albo z powrotem do okna. Późniejszy błąd niesie `lastOutcome`, więc wynik jest jeden.
- Kafelek komputera ma stan `Background`, gdy jego sesja jest w tle. Kropka zakładki, licznik i pytanie o ukrycie działają wtedy bez nowego kodu.

**Start.** Prośba trzyma `requestId`, cel, `transitionId`, `cmdId` pytania i timer 2 s.
1. Gra żywej sesji bez `gameEnded` albo `gameId: null`: `OnResume`, bez pytania.
2. Inaczej Core zawsze pyta od nowa. To pytanie i pytanie po końcu nie ustawiają `Checking`, więc kafelek, chip i pasek nie migają. Nowe pytanie zastępuje pytanie, które trwa, a odpowiedź ze starym `cmdId` się nie liczy.
3. Tabela „Przed startem”. Brak odpowiedzi w 2 s to `computerOff` (EXPERIENCE: „nie odpowiada”).
4. Żywy klient: `StopApp`, potem `ProcessExited`, potem `SetAppRegistry` i `StartApp`. Bez klienta start idzie od razu, także ze stanu `Failed`.
5. Nowszy `transitionId` w krokach 2–4 anuluje prośbę. Po `StartApp` Home działa jak dziś: kompensacja do `Background`.
6. Druga prośba w tym czasie dostaje `busy`. Po `Failed` z terminu `Stopping` następna próba zamyka klienta jeszcze raz.

**Koniec.** Fakty bierze chwila wyzwalacza: czy okno było, czy proces żyje, kod wyjścia (tylko do logu). Potem Core pyta komputer. To pytanie ma zwykłe terminy katalogu (2 s i 5 s), bo tu liczy się pewny wynik.

- Na wyzwalaczu sesja z pierwszego planu od razu oddaje ekran MediaStation. `focusRequest{ target: hostId, gameId }` wychodzi razem z wynikiem.
- Core nie wysyła `focusRequest`, gdy po wyzwalaczu zmienił się `viewChanged` albo `transitionId`: użytkownik jest już gdzie indziej.
- `startFailed` nie czeka na odpowiedź. Pytanie i tak wychodzi, bo daje `otherGameTitle`.
- Klient, który żyje, dostaje `StopApp` po wyniku. Stan końcowy to `Failed` dla `lost` i `startFailed`, a inaczej `NotRunning`.
- Komputer zniknął z listy: to brak odpowiedzi.
- Nowy `launchGame` w czasie oceny kończy ją bez wyniku. To pierwszy wiersz tabeli AD-30.
- `LateWindowExpected` nie dotyczy sesji, bo po `startFailed` klient się kończy.

**`gameEnded`.** Core zapamiętuje ostatni `cmdId` z chwili pokazania okna. Liczy się tylko odczyt z większym `cmdId`.

**Własna gra przy `unknown`.** Core pamięta `{ hostId, gameId }` tylko w pamięci i tylko wtedy, gdy to MediaStation zamknęła klienta (inna gra, ukrycie komputera). Kasuje ją pewny odczyt i `StartApp` na tym komputerze. Rozłączenie w oknie Moonlight jej nie ustawia: EXPERIENCE mówi wtedy „bez komunikatu”.

**Host.** Znak sesji na wpisie wybiera zamknięcie bez `quit`. `CloseTarget` to okno strumienia, a gdy go nie ma, okno Qt; potem zabicie procesu. Obserwator używa pętli `ObserveWindowAsync`. Inne okno `SDL_app` w drzewie to zmiana okna. Brak okna przez 3 s przy żywym procesie daje jeden `StreamWindowLost`. Zminimalizowane okno jest widoczne dla `IsWindowVisible`, więc sesja trwa. Drugiej pętli nie ma: ta sama reguła ma jeden kod.

**Log.** Snapshot nie ma sesji, więc pętla nie zapisze jej stanów. Core daje własny ślad: `moonlightSession{ state, hostId, gameId, outcome, exitCode }`, a dla `lost` i `startFailed` poziom `warn`.

**Pasek.** `sessionBar(moonlight, hostId)` bierze pierwszy pasujący wiersz:

| Warunek dla tego komputera | Ikona | Tekst | Przyciski |
|---|---|---|---|
| `lastOutcome` = `startFailed` | `error` | „Nie udało się połączyć z grą”, opcjonalnie drugie zdanie | [Spróbuj ponownie], [Otwórz Moonlight] |
| `lastOutcome` = `lost` | `error` | „Połączenie z grą zostało przerwane” | [Wróć do gry] |
| sesja w tle z `gameEnded` | `computer` | „Obraz z tego komputera jest w tle” | [Wróć do obrazu] |
| sesja w tle albo `running` | `sports_esports` | „Działa: <gra>” | [Wróć do gry] |
| inaczej | — | pusty pas 96 px | — |

- Gra bez znanej nazwy: pasek mówi „W grze” (słowo z chipa). Gdy gry nie ma na liście, Core odpowiada `unknownGame` i czyta listę od nowa. Użytkownik widzi „Odświeżam listę…”.
- „Spróbuj ponownie” i [Wróć do gry] bez żywej sesji wysyłają `launchGame` z `gameId`. Przy żywej sesji [Wróć do gry] i [Wróć do obrazu] wysyłają `gameId: null`, czyli powrót do okna bez pytania. AD-26 ma `gameId` jako pole opcjonalne. OK na okładce wysyła zawsze `gameId`, więc przy `gameEnded` zaczyna od nowa. Gdy sesji już nie ma, `null` daje `unknownGame`.
- Pasek stoi nad siatką i nad komunikatem stanu, na `tabs-top`, 96 px. Siatka się nie przesuwa. Pasek przewija się razem z siatką.
- Strzałki: Lewo i Prawo między przyciskami, Dół do treści, Góra z pierwszego rzędu na pasek.
- Fokus startowy ustawia wejście na ekran i `focusRequest` z `gameId`. Snapshot przychodzi przed `moonlight`, więc `focusRequest` zostawia znak „wejście”. Pierwszy `moonlight`, w którym ten komputer nie ma stanu `checking`, ustawia fokus i blokuje OK na 500 ms. Akcja użytkownika kasuje znak.
- Pasek, który pojawia się albo znika bez wejścia, nie rusza fokusu. Wyjątek: przycisk z fokusem znikł. Fokus staje wtedy na pierwszym przycisku paska, a bez paska na ostatnio wybranej grze, z tą samą blokadą.
- `computerOff` i `computerUnpaired` zamieniają otwartą siatkę w komunikat (`bodyOf` bez poprzedniego ciała). Fokus staje na pierwszym przycisku z blokadą 500 ms.
- `appCloseFailed`: linia pod nazwą używa tekstu `settings.closeFailed` z tytułem gry sesji. UX nie ma osobnego tekstu.
- `conflict` w 3.6: chip „Uruchamiam…” znika, a pasek nazywa działającą grę. Dialog dodaje 3.7.

**Nowe teksty** (inne są już w słownikach):

| Klucz | PL | EN |
|---|---|---|
| `computer.bar.backToGame` | Wróć do gry | Back to the game |
| `computer.bar.lost` | Połączenie z grą zostało przerwane | The connection to the game was lost |
| `computer.bar.picture` | Obraz z tego komputera jest w tle | The picture from this computer is in the background |
| `computer.bar.backToPicture` | Wróć do obrazu | Back to the picture |
| `computer.bar.startFailed` | Nie udało się połączyć z grą | Could not connect to the game |
| `computer.bar.otherGame` | Na tym komputerze działa {game}. | {game} is running on this computer. |
| `computer.starting` | Uruchamiam… | Starting… |
| `tile.chip.muted` | Wyciszony | Muted |
| `tile.line.inBackground` | W tle · {game} | In the background · {game} |
| `tile.line.backgroundMuted` | W tle · wyciszony | In the background · muted |
| `dialog.hide.computer` | Gra zostanie rozłączona i będzie działać dalej na komputerze. | The game is disconnected and keeps running on its computer. |

Dwie linie EN o tle nie mają wzoru w EXPERIENCE. Pozostałe kafelki w tle zostają przy tekstach z MVP.

**Ryzyka.**
- Do scalenia 3.12 okno całej aplikacji Moonlight i sesja mogą żyć naraz. Produkcja nie ma gier przed 3.10, a 3.10 czeka na 3.12.
- Czas 3 s, kody wyjścia i zachowanie prawdziwego klienta sprawdza dopiero odbiór na UM760. Test używa zastępczego procesu.
- Zmiana zamknięcia w MoonlightHost dotyka dawnego wpisu. Test pilnuje, że dawny wpis dalej wysyła `quit`.
- 2.12 i 3.8 zmieniają te same pliki (`HostSession`, `Orchestrator`). Dev rozwiązuje konflikty na swojej gałęzi.

## Verification

Każdy przebieg testów trzyma mutex `Local\MediaStation.Gate`, jak mówi brief etapu dev. Pełna bramka (`tools/run-gates.ps1`) biegnie tylko przy scaleniu i w CI. Ten plan jej nie uruchamia.

**Commands:**
- `dotnet test --filter "Category!=Desktop"` -- expected: kod 0; zielone `MoonlightSessionRulesTests`, `OrchestratorGameSessionTests`, `MoonlightPrivacyTests` i `CoreMessageContractTests`.
- `npm ci` (w `web/`, po scaleniu ze zmianą lockfile) -- expected: kod 0.
- `npm run contracts` (w `web/`) -- expected: kod 0; typy mają `launchGame` i `gameResult`.
- `npm run typecheck` (w `web/`) -- expected: kod 0.
- `npm test` (w `web/`) -- expected: kod 0.
- `npm run build:shell` (w `web/`) -- expected: kod 0.
- `npm run test:edge` (w `web/`) -- expected: kod 0; zrzuty paska i kafelka w `pl` i `en` przy skali 1, 1,5 i 3.
- `git diff --name-only <baza> HEAD -- apps.json input.json settings.json` -- expected: pusty wynik.

**Live (not-applicable: live checks off):**
- Gra na Vibepollo rusza na pełnym ekranie po OK na okładce; Home wycisza ją i stawia fokus na kafelku komputera; „Wróć do gry” wraca do okna. Best-effort na UM760, przy odbiorze epiki.
- Rozłączenie w Moonlight daje pasek „Działa: <gra>”, a koniec gry z jej menu daje cichy powrót na okładkę. Best-effort na UM760, przy odbiorze epiki.
- Po wyłączeniu sieci komputera okno Qt nie zostaje na ekranie, a pasek pokazuje „Połączenie z grą zostało przerwane”. Log ma `moonlightSession` z kodem wyjścia i bez tytułu. Best-effort na UM760, przy odbiorze epiki.

## Auto Run Result

Status: built

Etap dev na **ALDER**, 2026-12-28. Etap planu (ta sama maszyna) przeszedł bramkę gotowości.

**Zmiana.** Core ma jeden wpis sesji `moonlight-session`: regułę „Przed startem”, koniec sesji z czystą funkcją wyniku, znacznik `gameEnded`, własną grę i ukrycie komputera z sesją. Shell wysyła `launchGame`, obsługuje `gameResult` i `focusRequest` z grą i pokazuje pasek sesji nad siatką. MoonlightHost zamyka klienta sesji bez `quit` i zgłasza brak okna strumienia po 3 s.

**Pliki.**

- `src/MediaStation.Core/Contracts/GameMessages.cs` (nowy) i pozostałe kontrakty — nowe komunikaty i pola z jawnym `null`.
- `src/MediaStation.Core/Moonlight/MoonlightSessionRules.cs` (nowy) — tabele „Przed startem” i wyniku końca.
- `src/MediaStation.Core/Orchestrator/Orchestrator.MoonlightSession.cs` (nowy) i pozostałe partiale — sesja gry.
- `src/MediaStation.Core/Config/`, `src/MediaStation.Core/Strings/` — wpis sesji i teksty `pl`/`en`.
- `src/MediaStation.App/` — host Moonlight, katalog (termin 1,8 s), mosty Shella i ślad `moonlightSession` w logu.
- `web/shell/src/` — `sessionBarRules.ts`, `SessionBar.tsx`, ekran komputera, fokus, kafelek i okno ukrycia.
- `web/page/edge/shell-session-bar.edge.test.ts` (nowy), `shell-computers.edge.test.ts` — L3 w `pl` i `en` przy trzech skalach.
- `tests/MediaStation.Core.Tests/` i testy `web/` — testy sesji, kontraktów, hosta, pętli i Shella.
- Architektura: znaczniki `[zbudowane, ticket 3.6, 2026-12-28 (auto)]`.

**Przegląd** (thorough, 4 soczewki, 59 uwag; wiersze w `## Review Triage Log`):

- Poprawione uwagi: 45 (18 `medium`, 27 `low`). Odrzucone: 14 (7 `low`, 7 `false`). Wpisy `medium` po grupowaniu: drugie OK przed odpowiedzią, pasek w czasie oceny końca, koniec nad `Stopping` z czekającym startem, okno na pierwszym planie w czasie oceny, `focusRequest` po Back, luki testów `medium`.
- Odłożone: nic.
- Odrzucone `low`: BH2 i E6 (ukryty komputer a czekająca gra — poprawka wymaga nowej straży), BH3 (Back nie anuluje startu — plan i AD-30), BH4 (cichy konflikt — dialog robi 3.7), BH9 (wiersz tabeli dla 3.7), BH10 (tekst okna po `gameEnded` — rzadki przypadek), I9 (OKR i INV tylko pośrednio — sprawdzenia na żywo wyłączone).
- Odrzucone `false`: BH12, I10, I11, I12, I13, I14, I16 (powody w logu przeglądu).

**Dalszy przegląd:** `followup_review_recommended: true` (poprawione wpisy: kilka `medium`). Ryzyko niesprawdzone: kolejność zdarzeń między końcem starej sesji a nowym startem — poprawki z przeglądu w `Orchestrator.MoonlightSession.cs` mają testy, ale nikt ich nie czytał drugi raz.

**Sprawdzenia** (ALDER, pod mutexem `Local\MediaStation.Gate`; commit to drzewo, na którym sprawdzenie biegło):

- `dotnet test --filter "Category!=Desktop"` — kod 0, 8884 z 8884, na `baa15058` (`3.6-dev-test-9.log`). Późniejsze commity nie zmieniają `src/` ani `tests/`.
- `npm run contracts` — kod 0, na `baa15058`. `npm ci` niepotrzebne (lockfile bez zmian).
- `npm run typecheck` — kod 0, na `b9eeb131`.
- `npm test` — kod 0, 3035 z 3035, na `02eb8862` (`3.6-dev-test-12.log`).
- `npm run build:shell` — kod 0, na `02eb8862`.
- `npm run test:edge` — pełny przebieg na `02eb8862`: kod 1, 198 z 206, 8 czerwonych w dwóch plikach (`3.6-dev-test-13.log`). Po poprawce testów na `b9eeb131` te dwa pliki: kod 0, 23 z 23 (`npx vitest run --config vitest.edge.config.ts shell-remote shell-settings`, `3.6-dev-test-14.log`). Pełnego przebiegu po poprawce nie było.
- `git diff --name-only 2567fdae HEAD -- apps.json input.json settings.json` — pusto.
- Macierz I/O: każdy wiersz ma test w `OrchestratorGameSessionTests` albo `MoonlightSessionRulesTests`.
- Live: `not-applicable` (live checks off).
- Czerwone testy z wcześniejszych przebiegów: lista w `## Implementation Notes`.

**Ryzyka, które zostają:**

- Prawdziwy klient Moonlight (okno, czas 3 s, kody wyjścia) sprawdza dopiero odbiór na UM760.
- Do 3.12 okno całej aplikacji Moonlight i sesja mogą żyć naraz (bez skutku w produkcji przed 3.10).
- Zrzuty L3 pochodzą z Edge bez okna.

## Independent review

Etap przeglądu (`bmad-review`, sesja `f2db60c5-6ebf-4b87-8a0a-92eaebb4ab20`) na **ALDER** (płyta `B760 Pro RS/D4`), 2026-12-28.

**Zakres.** Różnica między automatycznym scaleniem `640d03dc` z `master` (`b1d46b75`) a `1ae24e9e`. Zawiera kod 3.6 i rozwiązania konfliktów z `cd79dda0`, `6c5c2dc2`, `02eb8862`, `b9eeb131` i `baa15058`. Bez planu i bez `deferred-work.md` (rozwiązanie konfliktu w tym pliku sprawdzone osobno, bez uwag).

**Soczewki:** `adversarial` (14 uwag), `edge-case-hunter` (13), `verification-gap` (11). Razem 38 uwag: 27 `patch`, 0 `defer`, 11 `reject`. Żadna soczewka nie znalazła straconego ani podwojonego kodu po scaleniach.

### Poprawione

- `[high]` ADV1, EC1: okno Qt bierze pierwszy plan w czasie oceny końca, a potem klient się kończy. Wejście zostawało w trybie `app` bez aplikacji, więc pilot nie działał w Shellu, a Home tego nie naprawiał. Teraz `OnSessionExited` pokazuje Shell i oddaje mu wejście. Test: `A_client_that_ends_in_the_foreground_during_the_evaluation_gives_the_input_back`.
- `[medium]` EC2, ADV9: drugie OK na okładce żywej gry, po powrocie do okna, pytało komputer, zamykało obraz i uruchamiało grę od nowa. `launchGame` przy sesji na pierwszym planie daje teraz `busy`. Test: `A_second_request_after_the_return_to_the_window_keeps_the_picture`.
- `[medium]` ADV2, EC3, EC4, EC12: klient bez okna, który przeżył termin `Starting` i termin `Stopping`, nie liczył się jako żywy (`RootPid` 0). Następny start nie czekał na jego koniec. `SessionClientAlive` liczy teraz też `StopFailed`. Test: `A_client_without_a_window_that_does_not_end_is_closed_again_before_the_next_start`.
- `[medium]` ADV7, EC5, VG2: ukrycie komputera nie anulowało czekającego startu, a w czasie ukrywania Core przyjmował nowy start. Gra ruszała na komputerze bez kafelka. Ukrycie daje teraz tej prośbie `cancelled`, a nowa prośba dostaje `busy`. To zmienia odrzucenie BH2 i E6 z etapu dev: okno czasu trwa do terminu `Stopping`, a nie 2 s. Testy: `Hiding_a_computer_cancels_its_waiting_start_and_takes_no_new_one`, `A_hide_that_waits_for_the_client_starts_no_game_on_that_computer`.
- `[medium]` ADV3: `launchGame` nie kończył czekającego opuszczenia aplikacji `web`, więc jej wyciszenie i minimalizacja szły po aktywacji okna gry. `EndLeavesBeforeDecision` zna teraz `LaunchGame`. Test: `A_return_to_the_game_ends_the_leave_of_a_web_application_first`.
- `[low]` EC6, ADV8 (część o braku Moonlight): Moonlight znika w czasie czekania na koniec klienta, a pasek mówił „Nie udało się połączyć z grą”. `StartGame` sprawdza to teraz drugi raz, a każde `moonlightMissing` pokazuje linię z 3.8. Test: `Moonlight_that_goes_away_while_the_client_of_before_ends_gives_moonlightMissing`.
- `[low]` EC8: linia o nieudanym zamknięciu zostawała po „Sprawdź ponownie”. Przycisk komunikatu teraz ją kasuje. Test w `computerNav.test.ts`.
- `[low]` ADV12: znacznik „Jeden klient naraz” w AD-30 nie wymieniał kafelka całej aplikacji. Dopisany do biletu 3.12, którego E03-REQ-15 mówi „cokolwiek z Moonlight”.
- `[medium]` ADV14, VG1: brak testów ryzykownych kolejności końca i startu — testy wyżej oraz `A_client_that_ends_while_a_start_waits_leaves_no_late_result`.
- `[medium]` VG3, VG4: brak testu hosta dla przejętego klienta sesji i dla zamknięcia przez okno Qt — dwa testy w `MoonlightHostTests`.
- `[medium]` VG5, VG6: brak testu odciszenia przed `StopApp` i zapomnienia reguły po końcu procesu — asercje w dwóch testach i `A_retry_after_a_client_that_ended_starts_at_once`.
- `[medium]` VG7, VG8, VG9: brak testu zmiany listy w czasie prośby, startu obok innej aplikacji i ukrycia w czasie `Starting` — trzy testy w `OrchestratorGameSessionTests`.
- `[low]` VG10, VG11: brak testu wolnego id wpisu sesji i kliknięcia okładki z fokusem na pasku — testy w `MoonlightProgramTests` i `computerNav.test.ts`.

### Odrzucone

- `[low]` ADV4: [Wróć do gry] przy grze spoza listy nic nie uruchamia — Design Notes opisują tę drogę: `unknownGame` i nowy odczyt listy.
- `[low]` ADV5: `conflict` bez komunikatu — intencja oddaje dialog biletowi 3.7.
- `[low]` ADV6: prośba w czasie oceny kasuje wynik także wtedy, gdy nic nie rusza — Design Notes mówią: „Nowy `launchGame` w czasie oceny kończy ją bez wyniku”. Gdy komputer nie odpowiada, ekran i tak pokazuje komunikat stanu.
- `[low]` ADV8 (część o drugiej aplikacji w `Starting`): restart sprzed prośby ma stare `transitionId`, więc jego okno i tak idzie w tło. Odmowa cofałaby nowszą decyzję użytkownika.
- `[low]` ADV10: brak terminu w Core dla pytania po końcu — plan zostawia tu terminy katalogu (2 s i 5 s).
- `[low]` ADV11: linia o nieudanym zamknięciu może nazwać starszą grę — tylko po dwóch przekroczonych terminach z rzędu; poprawka wymaga nowego pola w kontrakcie.
- `[false]` ADV13: „[do zbudowania]” obok „[zbudowane]” — konwencja dokumentu (jak BH12).
- `[low]` EC7: `computerOff`, gdy w tej samej chwili zniknęło okno poprzedniej gry, zostawia siatkę — pytanie po końcu ustawia stan komputera, a pasek mówi o utracie połączenia.
- `[false]` EC9: brak blokady 500 ms, gdy pasek zmienia grę — fokus się nie rusza, a przycisk prowadzi do gry, która naprawdę działa.
- `[low]` EC10: wyjście z ekranu i powrót przed odpowiedzią gubi jej komunikat — stan komputera pokazuje linia pod nazwą.
- `[low]` EC11: `CommandFailed` startu nie wysyła `StopApp` — host sam zabija klienta w `FailStartedProcess`, a Core czeka teraz na koniec poprzedniego. Zostaje wyjątek hosta po starcie procesu, taki sam dla każdego kafelka od MVP.
- `[low]` EC13: ponowienie tej samej gry nie zapamiętuje jej jako własnej — dotyczy tylko prośby w czasie oceny końca, która sama się nie uda. Pewny odczyt i tak pokazuje grę.

EC2 i ADV9, a także ADV8 i EC6 opisują te same miejsca. ADV8 ma jedną część poprawioną i jedną odrzuconą; w liczbach jest po stronie `patch`.

### Scalenie `master` (z 3.8)

Polecenie Epic Leada z 2026-12-28, po triage: scal `master` przed handoffem. Zmienia ono zdanie briefu „nie scalaj 3.8”. Scalony `master` to `ace5a5e6`, commit scalenia to `ec81c438`.

- Konflikty w 10 plikach. Obie strony miały już kod 3.8 i 4.1, więc różniły się głównie kolejnością i komentarzami. Wspólne miejsca mają teraz postać z `master`, a dodatki 3.6 zostają (`launchGame`, `gameResult`, `streamWindowLost`, pola sesji).
- `deferred-work.md`: zostają numerowane wpisy `DW-660` do `DW-663` z `master`. Kopie `DW-NEW-3.8-1` i `DW-NEW-3.8-2` usunięte.
- Git scalił bez konfliktu dwa podwojenia i oba są usunięte: drugie wywołanie `LogOverriddenLearned` w `ConfigLoader.cs` i trzecie `press('down')` w `App.test.tsx`.
- `master` przyniósł warunek `StopFailed` w `HasMoonlightClient` i `ApplyMoonlightAbsence`. Jest zgodny z `SessionClientAlive` po poprawce tego przeglądu.

### Sprawdzenia po przeglądzie

Na **ALDER**, 2026-12-28, pod mutexem `Local\MediaStation.Gate`. Pełny zestaw biegł raz, na `8146bd68` (po poprawkach i po scaleniu). Logi: `%TEMP%\mediastation-briefs\3.6-review-test-<k>.log`.

- `dotnet test --filter "Category!=Desktop"`: kod 0, 8903 z 8903 (log 5).
- `npm run contracts`: kod 0 (log 6). `npm ci` niepotrzebne, bo scalenie nie zmienia lockfile.
- `npm run typecheck`: kod 0 (log 7).
- `npm test`: kod 0, 3037 z 3037 (log 8).
- `npm run build:shell`: kod 0 (log 9).
- `npm run test:edge`, pełny przebieg: kod 0, 206 z 206 w 20 plikach (log 10). To jest pełny przebieg, którego brakowało w etapie dev.
- `git diff --name-only 2567fdae HEAD -- apps.json input.json settings.json`: pusto.
- Trzy punkty listy Live: `not-applicable`, powód `live checks off`.
- Pełna bramka nie biegła. Biegnie przy scaleniu biletu.

Krótkie przebiegi przed commitem `c8e49dbc`:

- Log 1, trzy klasy testów na poprawkach przed commitem: kod 2, 296 z 298. Czerwone były 2 przypadki nowego testu `A_computer_or_a_game_that_leaves_the_list_during_a_request_gives_one_answer`. Przyczyna: błąd w przygotowaniu testu, poprawiony.
- Log 2, `computerNav.test.ts`: kod 0.
- Log 3, `OrchestratorGameSession` po poprawce testu: kod 0, 80 z 80.
- Log 4, te same testy z kodem `src` z `1ae24e9e`: kod 2, 8 przypadków czerwonych, zgodnie z planem. Nowe testy wykrywają więc błędy, które poprawia ten przegląd.

Odstępstwo: przebieg z logami 3 i 4 ruszył bez nowego odczytu kolejki poleceń i `gate-priority.md`, a plik nazywał już wtedy backlog-67.
