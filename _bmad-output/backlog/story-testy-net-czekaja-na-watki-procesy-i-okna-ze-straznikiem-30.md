---
id: 64
type: story
title: "Testy .NET czekają na wątki, procesy i okna ze strażnikiem 30 s, nie z krótkim limitem"
parent: backlog
covers: []
after: []
assignee: ""
refined: true
hitl: false
risk: low
tracker_id: "MED-228"
remote: "nimbalyst://MED-228"
tracker_status: in-progress
---

# Testy .NET czekają na wątki, procesy i okna ze strażnikiem 30 s, nie z krótkim limitem

## Description

Priorytet średni (P2), 2026-12-27 (auto). Zamyka DW-479.

Bramka obciąża wszystkie rdzenie. Test, który czeka na pracę wątków, procesu lub okna z limitem krótszym niż `TestWait.HangGuard` (30 s), bywa wtedy czerwony na poprawnym kodzie. Ticket przenosi takie czekania w testach .NET na strażnik zawieszenia z ADR o czekaniu w testach. Zmienia tylko `tests/`.

Ryzyko niskie: zmiany są tylko w testach i tylko w wierszach czekania.

## Requirements

- **REQ-01 — Strażnik zamiast krótkiego limitu:** test, który biegnie w bramce i czeka na pracę wątków, procesu lub okna, shall kończyć to czekanie na `TestWait.HangGuard` (gotowe czekanie, np. `WaitAsync`, `Wait`, `Join`, `WaitForExit`) albo na `TestWait.Until` lub `TestWait.UntilAsync` (własna pętla).
- **REQ-02 — Stałe o dwóch rolach:** IF jedna stała służy czekaniu i także asercji ujemnej albo wartości podanej do kodu, THEN builder shall zmienić tylko użycia, które są czekaniem.
- **REQ-03 — Zapis przeglądu:** plan shall zawierać wzorce własnego wyszukiwania, listę miejsc zmienionych i listę miejsc zostawionych, każde miejsce z powodem.
- **REQ-04 — Zamknięcie wpisu:** builder shall zamknąć DW-479 na gałęzi ticketu: `status: done` z datą, linia `Update` z dowodem, odnośnik do backlog-64, i powód, dla którego miejsca `Category=Desktop` z wpisu zostają bez zmian.

## Invariants & Boundaries

- Must not change: to, co testy sprawdzają; asercje, których tematem jest czas; `TestWait` i ADR.
- Zmiany są małe i tylko w wierszach czekania. Bez nowych pomocników, strażnika i lintu.
- Poza zakresem: `RemovedProfileTests.cs` (DW-610, naprawa na gałęzi 4.4), czekania ujemne bez bariery (DW-572), testy z `[Trait("Category", "Desktop")]` (bramka ich nie uruchamia, agent nie może ich sprawdzić), `src/`, `tools/`, `web/`.

## Verification

| Case / ID | Input / Condition | Expected Observable Output | Check Method |
| --- | --- | --- | --- |
| REQ-01 | wyszukiwanie z planu powtórzone na wyniku | pokazuje tylko miejsca z listy zostawionych | polecenie i wynik w planie |
| REQ-01, REQ-02 | `dotnet test MediaStation.slnx --filter "Category!=Desktop"` raz | zielony; liczba testów nie mniejsza niż na bazie | wynik w planie |
| REQ-03 | plan | dwie listy miejsc z powodami | przegląd |
| REQ-04 | `deferred-work.md` | DW-479 `status: done` | `git diff` |

Verify: Na bieżącej maszynie (zapisz jej nazwę w planie) build bez ostrzeżeń i testy jak w tabeli; `git diff --stat` tylko w `tests/` (poza planem, metrykami i `deferred-work.md`). Pełną bramkę uruchamia Backlog Lead przed scaleniem. Żywe punkty: `not-applicable`, `live checks off`.

## References

- parent — brak (backlog)
- deferred — _bmad-output/initiative-mediastation-mvp/deferred-work.md, DW-479 (źródło; numery wierszy we wpisie są stare), DW-610, DW-572
- architecture — tests/MediaStation.Core.Tests/adr-test-waits-hang-guard-or-fake-time.md
- context — tests/MediaStation.Core.Tests/TestWait.cs (`MediaStation.App.Tests` linkuje ten plik)

## Notes

Lista kandydatów z `master` `0cff1566` (2026-12-27, ALDER). To nie jest wynik przeglądu: builder robi własne wyszukiwanie.

- `App.Tests`: `ApplyVersionModeTests` (pętla 10 s), `ApplyVersionRequestWatcherTests` (pętla 10 s), `AutostartPortTests`, `AvailabilityPortTests`, `SystemEventsDisplayChangeSourceTests`, `SystemEventsRegionSourceTests` (stała `Wait`), `HttpUpdateTransportTests` (5 s), `PowerNotificationsHarnessTests` (`SpinUntil` 5 s i pętla 5 s), `ReadinessSignalTests`, `SingleInstanceTests`, `SuperviseStartInfoTests` (`WaitForExit` 10 s), `UpdaterTests` (`WaitAsync` 10 s).
- `Core.Tests`: `ActionPumpTests`, `BrowserHostTests.Cdp.cs` i `.Reconnect.cs` (`CancelAfter`), `DebugCrashTests`, `ForegroundTextSinkTests`, `InputInjectionQueueTests`, `KeyInjectionPumpTests`, `LastChanceUnmuteTests`, `LongHomeWindowsKeyTests`, `MoonlightCatalogTests` (20 s), `OrchestratorActionSinkTests` (pętla 10 s), `OrchestratorLoopAdoptionWindowTests`, `OrchestratorLoopTests`, `PreferencesStoreTests`, `SettingsOnDiskTests`, `SmokeModeTests`, `SupervisorRunTests` (`Patience`; używają jej też inne pliki `SupervisorRun*Tests`), `TextFieldPrivacyTests`, `UnmuteAllHandoffTests` (stała `Long`, `Join` 5 s).
- Prawdopodobnie zostają: asercje ujemne (`Assert.False(...Wait(...))`, `TryTake` 200 ms), okna obserwacji (`MessageOnlyWindow.Pump`), limity na czasie sztucznym, asercje na zmierzonym czasie, `ProcessTreeStopTests` (`Grace`, `KillWait`), `TestWaitTests`. `NativeAdoptionProcessTests` używa już `HangGuard`.
- Gałęzie 2.7, 3.4, 4.4 i 5.1 zmieniają część tych plików i scalają się przed tym ticketem.

- Decision: jeden ticket, tylko `tests/`; zakres od Program Leada (2026-12-27 (auto)).
- Decision: `hitl: false`; żywe punkty `not-applicable`, powód `live checks off` (2026-12-27 (auto)).
