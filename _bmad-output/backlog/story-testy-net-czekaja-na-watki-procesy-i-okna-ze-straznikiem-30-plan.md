---
title: 'backlog-64: testy .NET czekają na wątki, procesy i okna ze strażnikiem 30 s'
type: chore
ticket: 64
created: '2026-12-27'
status: built
baseline_revision: '224f086a7b303b6f152f9b55ad43b5d4980d0efd'
route: full
route_source: pinned
risk: low
review: thorough
review_source: pinned
lenses_ran: [blind-hunter, edge-case-hunter, verification-gap, intent-alignment]
review_loop_iteration: 0
followup_review_recommended: false
context:
  - tests/MediaStation.Core.Tests/adr-test-waits-hang-guard-or-fake-time.md
  - tests/MediaStation.Core.Tests/TestWait.cs
warnings: []
deferred:
  - summary: >-
      Test udanego przekazania w ApplyVersionModeTests dalej zależy od limitu 10 s, który runner dostaje od testu.
    evidence: |-
      A_receiver_that_takes_the_file_gives_exit_0_and_a_delivered_entry buduje runner z timeout 10 s na TimeProvider.System. Gdy test nie zabierze pliku w 10 s, runner usuwa plik i zwraca kod błędu. Wiersz jest z bazy. To wartość podana do kodu (REQ-02). Przegląd: blind-hunter, edge-case-hunter, intent-alignment.
    location: >-
      tests/MediaStation.App.Tests/ApplyVersionModeTests.cs:30
    severity: low
  - summary: >-
      Dwa testy UnmuteAllHandoffTests, które czekają na odpowiedź true, dalej mają w Ask limit 10 s.
    evidence: |-
      Ask(Long) w liniach 32 i 113 zwraca false, gdy wątek nie odpowie w 10 s, i wtedy test jest czerwony. Wiersze są z bazy. To wartość podana do kodu (REQ-02, wiersz REQ-02 macierzy). Przegląd: blind-hunter, edge-case-hunter, verification-gap, intent-alignment.
    location: >-
      tests/MediaStation.Core.Tests/UnmuteAllHandoffTests.cs:32
    severity: low
  - summary: >-
      Tekst błędu pomocnika WaitFor w OrchestratorLoopTests mówi o snapshocie także wtedy, gdy test czeka na wpis logu albo komendę.
    evidence: |-
      Tekst jest z bazy i jest po polsku. Ticket zmienił tylko sposób czekania w tym wierszu. Przegląd: blind-hunter.
    location: >-
      tests/MediaStation.Core.Tests/OrchestratorLoopTests.cs:2281
    severity: low
---

<intent-contract>

## Intent

**Traces:** REQ-01, REQ-02, REQ-03, REQ-04

**Problem:** Bramka obciąża wszystkie rdzenie. Test, który czeka na pracę wątków, procesu lub okna z limitem krótszym niż `TestWait.HangGuard` (30 s), bywa wtedy czerwony na poprawnym kodzie (DW-479).

**Approach:** Takie czekania w testach z bramki kończą się na `TestWait.HangGuard` (gotowe czekanie) albo w `TestWait.Until` / `TestWait.UntilAsync` (własna pętla). Plan zapisuje wyszukiwania i dwie listy miejsc, a DW-479 jest zamknięty.

## Boundaries & Constraints

**Always:**
- Test sprawdza to samo co przedtem. Asercja, której tematem jest czas, zostaje bez zmian.
- Zmieniają się tylko wiersze czekania. Bez formatowania i bez zmiany kolejności: gałęzie 2.7, 3.4, 4.4 i 5.1 zmieniają część tych samych plików i scalają się przed tym ticketem.
- Przed zmianą stałej przeczytaj każde jej użycie (REQ-02). Zmień tylko użycia, które są czekaniem.
- Czekanie, które ma się skończyć limitem, nie jest czekaniem na pracę i zostaje.
- Pliki `.cs` mają CRLF, `deferred-work.md` ma LF. Po każdej edycji `git diff --stat` pokazuje tylko linie ticketu.
- Kod, komentarze i nowe teksty błędów są po angielsku. Plan i wpis DW są po polsku.

**Never:**
- Bez zmiany `TestWait.cs`, `TestWaitTests.cs` i ADR. Bez nowego pomocnika, strażnika i lintu.
- Bez zmiany w `src/`, `tools/` i `web/`. Gdy jest potrzebna, zatrzymaj pracę jako `blocked` i nazwij plik.
- Bez zmiany `RemovedProfileTests.cs` i wpisu DW-610 (naprawa na gałęzi 4.4), czekań ujemnych bez bariery (DW-572) i testów `Category=Desktop`.
- Bez żywych checków, aplikacji, Edge z oknem, konta Netflix, biegu testów Desktop i pełnej bramki.

## I/O & Edge-Case Matrix

| ID | Scenario | Input / State | Expected Output / Behavior | Error Handling |
|----|----------|--------------|---------------------------|----------------|
| REQ-01 | Praca kończy się w 10–30 s | obciążona maszyna | czekanie trwa dalej, test jest zielony | brak błędu |
| REQ-01 | Praca nie kończy się nigdy | zawieszony kod | test jest czerwony po 30 s | asercja nazywa warunek |
| REQ-01 | Zwykły bieg | praca trwa milisekundy | czekanie kończy się od razu, czas biegu jest jak na bazie | brak błędu |
| REQ-02 | Stała o dwóch rolach | `Long` w `UnmuteAllHandoffTests` | `Ask(Long, ...)` dalej dostaje 10 s, czekania mają `HangGuard` | brak błędu |
| REQ-02 | Czekanie ujemne lub limit jako temat | `Assert.False(...Wait(300 ms))`, `CancelAfter(1 s)` | bez zmian, test nie trwa 30 s | brak błędu |

</intent-contract>

## Code Map

Numery wierszy są z bazy `62a652c9`. Po scaleniu innych gałęzi szukaj po nazwie. Listy to wynik przeglądu z 2026-12-27; `W1`–`W4` to wyszukiwania z `## Verification`.

- `tests/MediaStation.Core.Tests/TestWait.cs` -- `HangGuard`, `Until(condition, failure, wallClock, pollMs)`, `UntilAsync(..., pollMs, ct)`. Tylko do użycia. `MediaStation.App.Tests` linkuje ten plik; przestrzeń nazw to `MediaStation.Core.Tests`.
- `tests/MediaStation.Core.Tests/BrowserHostTests.cs:37` -- wzór stałej: `Wait = TestWait.HangGuard`.
- `tests/MediaStation.Core.Tests/MoonlightHostTests.cs:493` -- wzór: istniejący pomocnik testu woła `TestWait.Until`.

**Lista A: miejsca do zmiany** (30 plików; powód wspólny: czekanie na pracę wątku, procesu lub okna z limitem poniżej 30 s w teście z bramki). Lista jest w `## Tasks & Acceptance`, jedno zadanie na plik.

**Lista B: miejsca, które zostają:**

| Miejsce | Powód |
|---|---|
| `AutostartPortTests` 150, 168; `SystemEventsRegionSourceTests` 34, 39, 42, 47; `SystemEventsDisplayChangeSourceTests` 28, 34, 39 | asercja ujemna: czekanie ma się skończyć limitem |
| `ApplyVersionRequestWatcherTests` 113, 139; `Task.Delay` i `Thread.Sleep` 20–300 ms przed asercją ujemną (`BrowserHostTests.*`, `MoonlightHostTests`, `NativeApp*`, `HostSessionRaceTests`, `SupervisorRun*`, `ForegroundTextSinkTests` 554, `InputInjectionQueueTests` 234, `MoonlightHttpsCatalogTests` 368, 487) | czekanie ujemne bez bariery: DW-572 |
| `MessageOnlyWindow.Pump` i jego wywołania 300 i 500 ms w `PowerNotificationsHarnessTests` 72, 110, 241; `SupervisorKillTests` 86 (`QuietWindow`) | okno obserwacji, w którym nic nie może się stać |
| `UnmuteAllHandoffTests`: `Ask(Long, ...)` 32, 46, 56, 79, 98, 113 | wartość podana do kodu (REQ-02); 79 i 87 razem dowodzą, że `Close` nie czeka do limitu 10 s |
| `ApplyVersionModeTests` 30 (10 s); `UpdaterTests` 415, 1006; `NativeAdoptionProcessTests` 167, 168; `BrowserHostTests.Smoke` `SmokeStopTimeout` | wartość podana do kodu |
| `BrowserHostTests.Cdp` 221 (`CancelAfter` 1 s) | limit jest tematem testu: `ConnectAsync` ma oddać `null` po anulowaniu |
| `BrowserHostTests.Reconnect` 543 (`CancelAfter` 5 s) | token podany do kodu; po odmowie i po anulowaniu wynik jest ten sam (`null`), więc limit nie daje czerwieni |
| Asercje na zmierzonym czasie: `ForegroundTextSinkTests` 418, 506, 530; `InputInjectionQueueTests` 123, 162, 187, 188; `UnmuteAllHandoffTests` 69, 87, 103; `LastChanceUnmuteTests` 54, 61; `BrowserHostTests.Cdp` 227, `.Reconnect` 532; `MoonlightCatalogTests` 136, 153; `MoonlightHttpsCatalogTests` 382; `DebugHangUiTests` 67 | tematem asercji jest czas |
| Pętle na czasie sztucznym: `BrowserHostTests.Cdp` 339, `.WebsiteWindows` 636, `SmokeModeTests` 94; `SteppedTime`; `AdvanceLimit`; `ProcessTreeStopTests` (`Grace`, `KillWait`); `SmokeFlowTests` (`StopTimeout`) | limit czasu sztucznego (ADR) |
| `MoonlightHostTests` 1729 | pętla liczy rundy testu, nie czekanie |
| 30 s i więcej: `ActionQueueTests` 33, `NativeAppHostTests` 1168, 1173, `BrowserHostTests.LoopbackTransport` 52, `SuperviseStartInfoTests` 37, `SupervisorHandoffPlatformTests` 244, 277, 293, 318, `FakeScheduler` 39, `ReleaseWorkflowTests` 603, `CheckInventoryTests` 193, stałe `Limit` i `Guard` | limit nie jest krótszy niż strażnik |
| Czekania bez limitu (`Join()`, `WaitForExit()`, `ProcessTreeStopTests.WaitingAsync`, `AvailabilityPortTests` 136) i miejsca, które mają już `HangGuard` | nie ma krótkiego limitu |
| `ForegroundTextSinkNotepadTests`, `OskWindowHarnessTests` 341, 402, 419, 435, `OskWindowCornerHoverTests`, `WindowManagerProbeHarnessTests` 34, 68 | cała klasa ma `Category=Desktop`: bramka jej nie uruchamia, agent nie może jej sprawdzić |
| `RemovedProfileTests` (`Patience`) | DW-610, naprawa na gałęzi 4.4 |
| `BrowserProfileMatchTests` 117 | fałszywe trafienie `W1` (`string.Join`) |
| Stałe `TestWait.HangGuard` i `FakeStep`, `SupervisorKillTests.SampleInterval`, `SmokeFlowTests.Ms` | trafienia `W2`, które nie są limitem czekania |

## Tasks & Acceptance

„Stała” znaczy: zastąp wartość stałej przez `TestWait.HangGuard`. „Gotowe” znaczy: zastąp limit w wywołaniu przez `TestWait.HangGuard`. „Pętla” znaczy: zastąp własną pętlę przez `TestWait.Until` albo `TestWait.UntilAsync` z tym samym odstępem (`pollMs`) i z tokenem testu w `ct`. Usuń stałą, pole lub `using`, gdy po zmianie nic go nie używa.

**Execution (`tests/MediaStation.App.Tests/`):**
- [x] `ApplyVersionModeTests.cs` -- pętla 82–87 (`pollMs: 10`). Wiersz 30 zostaje -- REQ-01, REQ-02.
- [x] `ApplyVersionRequestWatcherTests.cs` -- pętla w pomocniku `Wait` 40–48 (`pollMs: 10`) -- REQ-01.
- [x] `AutostartPortTests.cs` -- stała `Wait` 12; używa jej tylko `Next` -- REQ-01.
- [x] `AvailabilityPortTests.cs` -- stała `Wait` 15; wszystkie użycia (29, 95, 112, 117, 143, 145) to czekania -- REQ-01.
- [x] `HttpUpdateTransportTests.cs` -- gotowe 39 (`_loop.Wait`), dodaj `using MediaStation.Core.Tests;`. Pętla serwera kończy się zaraz po `_listener.Close()` -- REQ-01.
- [x] `PowerNotificationsHarnessTests.cs` -- gotowe 222 (`SpinUntil`); pętla 285–291 według Design Notes -- REQ-01.
- [x] `ReadinessSignalTests.cs` -- gotowe 194, 211 -- REQ-01.
- [x] `SingleInstanceTests.cs` -- gotowe 87, 148; z tekstu błędu w 87 usuń „within 10 s” -- REQ-01.
- [x] `SuperviseStartInfoTests.cs` -- gotowe 54 (`WaitForExit(TimeSpan)`), dodaj `using MediaStation.Core.Tests;` -- REQ-01.
- [x] `SystemEventsDisplayChangeSourceTests.cs`, `SystemEventsRegionSourceTests.cs` -- stała `Wait` 16; pętle 54–58 i 61–65 (`pollMs: 20`). `Assert.Single` po pętli zostaje -- REQ-01.
- [x] `UpdaterTests.cs` -- gotowe 548, 564, 584, 586, 605, 712, 728, 1020, 1035; pętle w `PostedAsync` i `LoggedAsync` (`pollMs: 25`, ten sam tekst błędu z logiem); pętle ponowień 615 i 1074 (`pollMs: 250`) według Design Notes -- REQ-01.

**Execution (`tests/MediaStation.Core.Tests/`):**
- [x] `ActionPumpTests.cs` -- pętle `WaitFor` 164, `RecordingSink.WaitFor*` 231–249 i `RecordingErrorSink.WaitFor` 279 według Design Notes; usuń stałą `Timeout` i oba pola `_changed` -- REQ-01.
- [x] `DebugCrashTests.cs` -- gotowe 147, 169 -- REQ-01.
- [x] `ForegroundTextSinkTests.cs` -- stała `Timeout` 17 (użycia 383, 390, 494, 518, 523, 573 to czekania); `WaitForLog` 137 woła `TestWait.Until` (`pollMs: 10`) i zastępuje pomocnik `WaitFor` 121 -- REQ-01.
- [x] `InputInjectionQueueTests.cs` -- stała `Timeout` 14 (użycia 152, 177, 180 to czekania); pętla `WaitFor` 16 i jej 6 wywołań według Design Notes -- REQ-01.
- [x] `KeyInjectionPumpTests.cs` -- stała `Timeout` 16 (użycia 196, 199, 211 to czekania); pętle `WaitFor` 261 i `RecordingInjector.WaitFor*` 352–372 oraz ich wywołania według Design Notes -- REQ-01.
- [x] `LastChanceUnmuteTests.cs` -- gotowe 44 (wątek czeka na `release` testu; limit kodu to `Budget`) -- REQ-01.
- [x] `LongHomeWindowsKeyTests.cs` -- stała `Timeout` 18 -- REQ-01.
- [x] `MoonlightCatalogTests.cs` -- stała `Patience` 19 (20 s) -- REQ-01.
- [x] `MoonlightPrivacyTests.cs` -- gotowe 98 (`20_000` ms). Pliku nie ma na liście ticketu; znalazło go `W1` -- REQ-01.
- [x] `OrchestratorActionSinkTests.cs` -- pętla `WaitFor` 141 i wywołanie 62 według Design Notes -- REQ-01.
- [x] `OrchestratorLoopAdoptionWindowTests.cs` -- pętla `WaitFor` 19 (`pollMs: 5`); tekst błędu bez „in 10 s” -- REQ-01.
- [x] `OrchestratorLoopTests.cs` -- gotowe 75; pętla `WaitFor` 2281 (`pollMs: 10`) -- REQ-01.
- [x] `PreferencesStoreTests.cs`, `SettingsOnDiskTests.cs` -- stała `Patience` 22 i 17; wszystkie użycia to czekania -- REQ-01.
- [x] `SmokeModeTests.cs` -- gotowe 100, 393, 401. Pętla 94 zostaje -- REQ-01.
- [x] `SupervisorRunTests.cs` -- stała `Patience` 14 (używają jej wszystkie pliki `SupervisorRun*Tests`, tylko w `WaitAsync` i `WaitUntil`); pętla `WaitUntil` 520 (`pollMs: 5`). Innych plików `SupervisorRun*` nie zmieniaj -- REQ-01.
- [x] `TextFieldPrivacyTests.cs` -- pętla `WaitFor` 194 (`pollMs: 5`); usuń stałą `Patience` -- REQ-01.
- [x] `UnmuteAllHandoffTests.cs` -- gotowe 16, 81, 85, 115, 121 na `TestWait.HangGuard`. `Long` (10 s) zostaje tylko w `Ask(...)` -- REQ-02.

**Execution (zapis):**
- [x] Plan, `## Implementation Notes` -- zapisz wynik `W1`–`W4` po zmianie i każde odstępstwo od list A i B z powodem -- REQ-03.
- [x] `_bmad-output/initiative-mediastation-mvp/deferred-work.md`, tylko DW-479 -- `status: done <data>` i linia `Update <data> (auto), Dev backlog-64 (MED-228), ran on <maszyna>`: ścieżka ticketu, commit, wynik testów, oraz powód dla `OskWindowHarnessTests` i `WindowManagerProbeHarnessTests` (`Category=Desktop`: bramka ich nie uruchamia, agent nie może ich sprawdzić) i dla `MessageOnlyWindow` (okno obserwacji, nie czekanie) -- REQ-04.

**Acceptance Criteria:**
- REQ-01: WHEN `W1`–`W4` biegną po zmianie, the wynik shall pokazywać tylko miejsca z listy B.
- REQ-01: The bieg `dotnet test MediaStation.slnx --filter "Category!=Desktop"` shall być zielony i shall mieć co najmniej 7864 testy.
- REQ-01: The bieg shall mieć testy o czasie 25 s lub dłuższym tylko w `RunGatesSelfTestPart*Tests` i `CoverageMapTestScriptTests`.
- REQ-02: The `UnmuteAllHandoffTests` shall podawać `Long` tylko do `Ask`, a asercje na zmierzonym czasie shall być bez zmian w diffie.
- REQ-03: The plan shall zawierać wyszukiwania, listę A i listę B z powodami, zgodne z diffem.
- REQ-04: The wpis DW-479 shall mieć `status: done` z datą, linię `Update` z dowodem, odnośnik do backlog-64 i powód dla miejsc Desktop. The wpis DW-610 shall być bez zmian.
- The `git diff --stat <baseline_revision>` shall pokazywać tylko pliki listy A, plan, metryki i `deferred-work.md`.

## Implementation Notes

Etap dev, 2026-12-27, ran on ALDER (`B760 Pro RS/D4`, Windows 11 Home).

**Zmiana.** 30 plików z listy A, tylko w `tests/`. Zamiany z listy A zrobił jednorazowy skrypt z dokładnymi tekstami i liczbą trafień (70 zamian, poza repozytorium). Skrypt zachował CRLF i BOM. `git diff --stat` dla kodu pokazuje tylko te 30 plików.

**Wyszukiwania po zmianie (drzewo robocze nad `224f086a`).** Wszystkie trafienia są na liście B:

- `W1`, 29 trafień: czekania ujemne (`AutostartPortTests`, `SystemEvents*SourceTests`), limity 30 s i więcej (`FakeScheduler`, `ActionQueueTests`, `LoopbackTransport`, `SupervisorHandoffPlatformTests`, `NativeAppHostTests`, `CheckInventoryTests`, `ReleaseWorkflowTests`), limit jako temat lub wartość dla kodu (`BrowserHostTests.Cdp` i `.Reconnect`), klasy `Category=Desktop` (`ForegroundTextSinkNotepadTests`, `OskWindowHarnessTests`, `WindowManagerProbeHarnessTests`), fałszywe trafienie (`BrowserProfileMatchTests`).
- `W2`, 21 trafień: stałe `Guard`, `Limit`, `AdvanceLimit`, `StopTimeout`, `SmokeStopTimeout`, `Grace`, `KillWait`, `Ms`, `SampleInterval`, `HangGuard`, `FakeStep`, `Long` (tylko `Ask`), `Patience` w `RemovedProfileTests` (DW-610) i trzy stałe klasy Desktop.
- `W3`, 21 trafień: asercje na zmierzonym czasie (`ForegroundTextSinkTests`, `InputInjectionQueueTests`, `UnmuteAllHandoffTests`, `RemovedProfileTests` 437 w pliku z DW-610), `MessageOnlyWindow` (okno obserwacji), `NativeAdoptionProcessTests` (`HangGuard`), `SuperviseStartInfoTests` 38 (30 s), klasy Desktop.
- `W4`, 4 trafienia: pętle na czasie sztucznym (`BrowserHostTests.Cdp`, `.WebsiteWindows`, `SmokeModeTests`) i pętla rund w `MoonlightHostTests`.
- Dodatkowe wyszukiwanie `rg -n "(WaitAll|WaitAny)\(|WhenAny\([^\n]*Task\.Delay\(" tests -g "*.cs"`: jedno trafienie, `SmokeModeTests` 96, pętla na czasie sztucznym.

**Skutki poza samym limitem.**

- `UpdaterTests` (`PostedAsync`, `LoggedAsync`) i `OrchestratorLoopTests` (`WaitFor`): po limicie test daje teraz asercję, a nie `TimeoutException`. Żaden test nie łapie tego wyjątku.
- Tekst błędu w `PowerNotificationsHarnessTests` jest teraz po angielsku (Design Notes). Pętle w `SystemEvents*SourceTests` nie miały tekstu; dostały krótki tekst po angielsku.
- Listy A i B bez odstępstw.

## Plan Change Log

## Review Triage Log

### 2026-12-27 — Review pass

Plik przeglądu to diff od `224f086a` bez pliku planu (plan czytał tylko `edge-case-hunter`, według instrukcji).

- verdicts: 23 findings — high 0, medium 0, low 15, false 8, maybe-false 0
- findings:
  - `[low]` `[defer]` blind: runner w udanym teście `ApplyVersionModeTests` ma limit 10 s — prawda (wiersz 30, `TimeProvider.System`); wiersz z bazy, wartość podana do kodu (REQ-02).
  - `[low]` `[defer]` blind: `Ask(Long)` w liniach 32 i 113 `UnmuteAllHandoffTests` ma limit 10 s — prawda; wartość podana do kodu (REQ-02, macierz).
  - `[low]` `[reject]` blind: test `Closing_releases…` dalej ma granicę 5 s przez `watch.Elapsed` — prawda, ale to asercja na czasie; ticket zabrania ją zmieniać, a czerwień wymaga startu wątku dłuższego niż 5 s.
  - `[low]` `[patch]` blind: linia `Update` w DW-479 obiecuje więcej niż diff — prawda (`RemovedProfileTests` `Patience` 10 s i dwa limity z REQ-02); linia nazywa teraz te wyjątki.
  - `[low]` `[reject]` blind: ADR mówi dalej, że testy z limitem 5–10 s są w DW-479 — zdanie to zapis historii, a wpis istnieje ze `status: done`; ticket zabrania zmiany ADR (handoff, `Open`).
  - `[false]` `[reject]` blind: pętle ponowień w `UpdaterTests` tracą diagnostykę — na bazie kończyły się `Assert.Equal` bez logu, więc nic nie ginie; `staged?.Version` to niezmieniona asercja.
  - `[low]` `[defer]` blind: tekst błędu `OrchestratorLoopTests.WaitFor` jest mylący i po polsku — tekst z bazy, nie z tej zmiany.
  - `[false]` `[reject]` blind: `TestWait.Until` dodaje 5 ms snu między `Pump` w `PowerNotificationsHarnessTests` — komunikaty czekają w kolejce wątku, więc nic nie ginie; Design Notes pokazują ten kształt.
  - `[false]` `[reject]` blind: cztery takie same jednowierszowe `WaitFor` i teksty bez liczby — to istniejące pomocniki prywatne (Design Notes, bez nowych pomocników); na bazie te asercje nie miały tekstu albo miały ten sam.
  - `[false]` `[reject]` blind: wyszukiwania pomijają pętle w `BrowserHostTests.Restart` 360 i 521 — przeczytane: 360 to pętla na czasie sztucznym z `Eventually`, 521 liczy fakty hosta; żadna nie ma limitu zegara ściany.
  - `[low]` `[reject]` blind: plan nie ma jeszcze wyniku testów — uwaga o pliku planu, bez wady w kodzie; wynik zapisuje Finalize.
  - `[low]` `[defer]` edge: limit 10 s runnera `ApplyVersionModeTests` — ten sam defekt co pierwszy wiersz blind.
  - `[low]` `[defer]` edge: `Ask(Long)` 32 i 113 — ten sam defekt co drugi wiersz blind.
  - `[low]` `[patch]` edge: DW-479 nie nazywa `RemovedProfileTests` (DW-610) — ta sama poprawka linii `Update`.
  - `[low]` `[defer]` verification-gap: `Ask(Long)` 32 i 113 to czekanie, które REQ-01 obejmuje — REQ-02 i macierz intencji zostawiają wartość podaną do kodu, więc to nie zmiana tego ticketu.
  - `[low]` `[defer]` intent: limit 10 s runnera `ApplyVersionModeTests` za nowym czekaniem 30 s — jak w pierwszym wierszu.
  - `[low]` `[defer]` intent: `Ask(Long)` za czekaniami 30 s — jak w drugim wierszu.
  - `[low]` `[reject]` intent: `watch.Elapsed < 5 s` po `Join` 30 s — jak w trzecim wierszu.
  - `[false]` `[reject]` intent: `CancelAfter(5 s)` w `.Reconnect` 543 to limit poniżej 30 s — przeczytane: odmowa i anulowanie dają `null`, test sprawdza `null`, więc limit nie daje czerwieni.
  - `[false]` `[reject]` intent: zmiany wychodzą poza wiersze czekania — `bool` na `void`, usunięte pola i `try`/`finally` to skutek `TestWait.Until` z REQ-01 i Design Notes; asercje sprawdzają to samo.
  - `[low]` `[reject]` intent: plan nie ma wyniku testów i builda — jak wiersz blind o pliku planu; zapisuje Finalize.
  - `[false]` `[reject]` intent: „build bez ostrzeżeń” czytany jako brak nowych — tak stanowi decyzja Ticket Leada z 2026-12-27 w briefie.
  - `[false]` `[reject]` intent: wzorce `W1`–`W4` nie widzą limitów typu `?? TimeSpan.FromSeconds(10)` — szersze wyszukiwanie znalazło tylko wiersz 30 `ApplyVersionModeTests` (już na liście B) i limity na czasie sztucznym.

## Design Notes

**Pomocniki, które zwracają `bool` (2026-12-27 (auto)).** REQ-01 wymaga `TestWait.Until` dla własnej pętli. `Until` sam kończy się asercją, więc istniejący pomocnik zwraca teraz `void` i bierze tekst błędu, a wywołanie traci `Assert.True`. Pomocnik, który zawsze zwraca `true`, ukrywałby prawdziwy tekst. Te pięć plików nie zmienia żadna z czterech gałęzi (sprawdzone 2026-12-27). Wywołania bez tekstu dostają krótki tekst po angielsku.

```csharp
private static void WaitFor(Func<bool> condition, string failure) => TestWait.Until(condition, () => failure, pollMs: 10);
// before: Assert.True(WaitFor(() => runs.All.Count == 1), "the first item did not run");
WaitFor(() => runs.All.Count == 1, "the first item did not run");
```

Metody `WaitForDelivered`, `WaitForAttempts`, `WaitForSent` i `RecordingErrorSink.WaitFor` tracą parametr `timeout` i wołają `TestWait.Until` wprost. W `ActionPumpTests` pole `_changed` służy tylko starej pętli: usuń je razem z `Set()`, a w `RecordingSink.Deliver` także z pustym już `try`/`finally`.

**`PowerNotificationsHarnessTests` 285.** Pętla musi pompować komunikaty na wątku okna, więc `Pump` jest w warunku. `Assert.True(settingChanges >= 1, ...)` po pętli zastępuje tekst błędu.

```csharp
TestWait.Until(
    () =>
    {
        MessageOnlyWindow.Pump(TimeSpan.FromMilliseconds(20));
        return settingChanges >= 1;
    },
    () => "The system did not deliver the echo of the registration.");
```

**Ponowienia w `UpdaterTests` (615, 1074).** Warunek najpierw sprawdza wynik, a potem ponawia. Rytm 250 ms i asercje po pętli zostają. W 1074 numer komendy dalej rośnie od 9.

```csharp
await TestWait.UntilAsync(
    () =>
    {
        staged = _posted.OfType<UpdateStaged>().FirstOrDefault();
        if (staged is null)
        {
            updater.Download(new DownloadUpdate(cmdId++, Next));
        }

        return staged is not null;
    },
    () => "...", pollMs: 250, ct: TestContext.Current.CancellationToken);
```

**Trzymana praca (`release.Wait`) też dostaje `HangGuard` (2026-12-27 (auto)).** Wątek czeka tam na pracę testu. Krótki limit zwalnia go za wcześnie na wolnej maszynie. Tak robi już `MoonlightHttpsCatalogTests` 479. Każdy z tych testów woła `release.Set()` po pomiarze, więc zielony bieg nie jest dłuższy.

**Ostrzeżenia builda (2026-12-27 (auto)).** Baza ma 19 ostrzeżeń (0 błędów), większość poza wierszami ticketu (`PointerInputTests`, `InstallScriptTests`, `CdpMethodsTests`, `OrchestratorLoopTests` 2268–2277). „Build bez ostrzeżeń” z ticketu znaczy więc: żadnego nowego ostrzeżenia. Naprawa starych nie jest zmianą wierszy czekania.

**Metryka „krótszy niż strażnik” (2026-12-27 (auto)).** Literały 30 s zostają, bo ticket dotyczy limitów krótszych niż 30 s, a każda zbędna linia zwiększa ryzyko konfliktu z innymi gałęziami.

## Verification

Maszyna planu: ALDER (`B760 Pro RS/D4`, Windows 11 Home). Dev identyfikuje maszynę od nowa i zapisuje ją. Przy każdej komendzie zapisz exit code i commit.

**Liczby bazy.**
- Testy: 7864 zielone, 0 czerwonych, 0 pominiętych, 2 min 25 s (App 28,5 s, Core 2 min 25 s). Źródło: `%TEMP%\mediastation-briefs\3.3-merge-gate\dotnet-test.log`, bramka scalenia 3.3 na ALDER. `git diff --stat 50400e49 62a652c9 -- src tests tools web` jest pusty, więc kod jest ten sam co na bazie; bazy nie trzeba uruchamiać drugi raz. Gdy Lead scali nowszy `master` do gałęzi, weź liczby z bramki tego `master`.
- Najdłuższe testy bazy: sześć `RunGatesSelfTestPart*Tests` (68–138 s) i dwa `CoverageMapTestScriptTests` (68 s, 29 s). Następny test trwa poniżej 8 s. W klasach listy A najdłuższy trwa 5,2 s.
- Build: 19 ostrzeżeń, 0 błędów. Źródło: `%TEMP%\mediastation-briefs\backlog-64-plan-build-base.log` (`dotnet build MediaStation.slnx -p:SkipWebBuild=true --no-incremental` na `62a652c9`, exit 0).

**Commands** (build bez `SkipWebBuild` i testy trzymają mutex `Local\MediaStation.Gate`, w tle, według briefu):
- `npm run contracts` w `web/` -- expected: exit 0.
- `dotnet build MediaStation.slnx --no-incremental` -- expected: exit 0, 0 błędów, żadnego ostrzeżenia spoza listy bazy.
- `dotnet test MediaStation.slnx --filter "Category!=Desktop" --report-xunit-trx --results-directory <nowy katalog> --results-directory-layout per-module` raz po ostatniej zmianie kodu, cały wynik w pliku logu z briefu etapu dev -- expected: exit 0, co najmniej 7864 testy, 0 czerwonych. Zapisz czas całości i z plików TRX listę testów o czasie 25 s lub dłużej -- expected: tylko osiem testów z listy bazy. Inny test na tej liście znaczy, że czekanie, które ma się skończyć limitem, trwa teraz 30 s.
- `W1`: `rg -n "(WaitAsync|\.Wait|WaitOne|\.Join|WaitForExit|TryTake|SpinUntil|CancelAfter|CancellationTokenSource)\(.*(TimeSpan\.From|\b\d[\d_]{2,}\b)" tests -g "*.cs"` -- limit wpisany w wywołanie; expected: tylko lista B.
- `W2`: `rg -n "static readonly TimeSpan \w+ = TimeSpan\." tests -g "*.cs"` -- stałe czasu; expected: tylko lista B.
- `W3`: `rg -n "DateTime\.UtcNow( \+|\.Add| <| >)|\.Elapsed <" tests -g "*.cs"` -- własne pętle i asercje czasu; expected: tylko lista B.
- `W4`: `rg -nU "for \(var \w+ = 0; \w+ < \d+[^\n]*\n(?:[^\n]*\n){0,12}?[^\n]*(?:Task\.Delay|Thread\.Sleep)\(" tests -g "*.cs"` -- pętle z liczbą obrotów; expected: tylko lista B.
- `git diff --stat <baseline_revision> -- src tools web` -- expected: pusty wynik.
- `git diff <baseline_revision> -- _bmad-output/initiative-mediastation-mvp/deferred-work.md` -- expected: tylko wpis DW-479.
- `pwsh -NoProfile -File tools/run-gates.ps1 -Ref <ref>` -- gate not run: lead queues it.

**Live (not-applicable: live checks off):**
- Brak żywych punktów: ticket zmienia tylko testy z bramki. Testy `Category=Desktop` nie biegną: `not-applicable`, powód `live checks off`.

**Wykonane w etapie dev** (2026-12-27, ALDER `B760 Pro RS/D4`, Windows 11 Home). Build i testy biegły w jednym trzymaniu mutexu `Local\MediaStation.Gate` (13:30:18–13:33:06) na drzewie roboczym nad `224f086a`. `git diff --stat b1f76566 -- tests` jest pusty, więc to jest kod commita `b1f76566`. Logi są w `%TEMP%\mediastation-briefs\`.

| Komenda | Exit | Commit | Wynik |
|---|---|---|---|
| `npm run contracts` w `web/` | 0 | `224f086a` + zmiana | log `backlog-64-dev-run-1.log` |
| `dotnet build MediaStation.slnx --no-incremental` | 0 | `224f086a` + zmiana (= `b1f76566`) | 0 błędów, 19 ostrzeżeń, ten sam zbiór plik i kod co na bazie; log `backlog-64-dev-build-1.log` |
| `dotnet test MediaStation.slnx --filter "Category!=Desktop" --report-xunit-trx --results-directory …\backlog-64-dev-trx-1 --results-directory-layout per-module` | 0 | `224f086a` + zmiana (= `b1f76566`) | 7864 z 7864 zielonych, 0 pominiętych (baza 7864); 2 min 26 s (baza 2 min 25 s), App 27 s, cała komenda 148 s; czerwonych testów brak; log `backlog-64-dev-test-1.log` |
| lista testów o czasie 25 s lub dłużej z plików TRX | 0 | jw. | tylko osiem testów z listy bazy (sześć `RunGatesSelfTestPart*Tests`, dwa `CoverageMapTestScriptTests`); najdłuższy test w klasach listy A trwa 5,5 s (baza 5,2 s) |
| `W1`–`W4` | 0 | `224f086a` + zmiana (= `b1f76566`) | tylko lista B (`## Implementation Notes`) |
| `git diff --stat 224f086a -- src tools web` | 0 | `b1f76566` | pusto |
| `git diff 224f086a -- …/deferred-work.md` | 0 | po `aa785430` | tylko wpis DW-479; `git diff --name-only 224f086a` poza `tests/` (30 plików) daje plan i `deferred-work.md` |
| `tools/run-gates.ps1 -Ref …` | — | — | gate not run: lead queues it |

## Auto Run Result

Status: built

Etap dev (`bmad-build-auto`, route `full`), 2026-12-27, ran on ALDER (`B760 Pro RS/D4`, Windows 11 Home), baza `224f086a`.

**Zmiana.** Czekania testów z bramki na wątki, procesy i okna z limitem poniżej 30 s kończą się teraz na `TestWait.HangGuard`: stałe, gotowe czekania i własne pętle (przez `TestWait.Until` / `UntilAsync`). DW-479 ma `status: done 2026-12-27`.

**Pliki.**

- `tests/MediaStation.App.Tests/`, 12 plików: stałe, gotowe czekania i pętle na strażniku (`UpdaterTests` także pętle w `PostedAsync`, `LoggedAsync` i dwie pętle ponowień).
- `tests/MediaStation.Core.Tests/`, 18 plików: to samo; w pięciu plikach pomocniki `bool` zwracają teraz `void` (Design Notes).
- `_bmad-output/initiative-mediastation-mvp/deferred-work.md`: zamknięcie DW-479.
- Ten plan: zapis przeglądu i wyników.

Commity: `b1f76566` (testy), `f5af729e` (DW-479), `aa785430` (triage) i commit tego zapisu.

**Przegląd (thorough: blind-hunter, edge-case-hunter, verification-gap, intent-alignment).** 23 uwagi: high 0, medium 0, low 15, false 8.

- Patche (1 wpis, low): linia `Update` w DW-479 nazywa krótsze limity, które zostają (dwa wiersze przeglądu).
- Odroczone (3 wpisy, low, bez wpisu DW): limit 10 s runnera w `ApplyVersionModeTests` 30; `Ask(Long)` 10 s w `UnmuteAllHandoffTests` 32 i 113; mylący tekst błędu w `OrchestratorLoopTests.WaitFor`.
- Odrzucone low: `watch.Elapsed < 5 s` w teście `Closing_releases…` (asercja na czasie, ticket zabrania zmiany); zdanie ADR o DW-479 (zapis historii, ADR poza zakresem); brak wyników testów w planie w chwili przeglądu (uwaga o pliku planu, dwa wiersze).
- Odrzucone false, z powodem w `## Review Triage Log`: diagnostyka pętli ponowień; 5 ms snu między `Pump`; powtórzone jednowierszowe `WaitFor`; pętle w `BrowserHostTests.Restart`; `CancelAfter(5 s)` w `.Reconnect`; zmiany poza wierszami czekania; „build bez ostrzeżeń”; limity niewidoczne dla `W1`–`W4`.

**Follow-up review:** `false`. Patche: high 0, medium 0, low 1. Gałąź limitu nowych czekań sprawdzają `TestWaitTests` (13 zielonych).

**Weryfikacja.** Tabela w `## Verification`. Żywe punkty: `not-applicable`, `live checks off`.

**Ryzyka.**

- Pełna bramka nie biegła (gate not run: lead queues it).
- Zielony bieg nie pokazuje zachowania pod obciążeniem. Dwa limity 10 s z listy odroczonych mogą dalej dać czerwony test na bardzo obciążonej maszynie.
- Gałęzie 2.7, 3.4, 4.4 i 5.1 zmieniają część tych samych plików: przy scaleniu możliwe są konflikty w wierszach czekania. Po scaleniu powtórz `W1`–`W4`, bo te gałęzie mogą dodać nowe krótkie limity.
- `bmad-build-auto` jest przestarzały; zastępuje go `bmad-agent-dev` (Amelia) w trybie auto.
