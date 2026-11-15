---
title: "Kafelek bez hosta (`moonlight-pc`) kończy się `warn` i `unexpected`, a „Zamknij” wisi 45 s w „Zamykanie”"
type: 'bugfix'
ticket: 17
created: '2026-11-15'
status: 'ready-for-dev'
baseline_revision: 'a9f2c5af960f90019b4583a07be44810d7080deb'
route: 'full'
route_source: 'pinned'
risk: 'medium'
review: ''
review_source: ''
lenses_ran: []
review_loop_iteration: 0
followup_review_recommended: true
context: []
warnings: [oversized]
deferred: []
---

<intent-contract>

## Intent

**Problem:** Kafelek typu bez hosta (`moonlight` bez `MEDIASTATION_DEV_HARNESS=1`, `native`) po OK idzie `Starting → Failed` przez `MissingHostPort` (`warn startWithoutHost`, `warn commandFailed unexpected`), wygląda jak awaria („Nie odpowiada”), a „Zamknij” trzyma `Stopping` do `stoppingTimeout` (45 s). Ran on UM760, odbiór S30, DW-36, DW-266.

**Approach:** Nowy stan `AppLifecycleState.Unavailable` (decyzje 2026-11-15 (auto): Sally — EXPERIENCE → State Patterns → Unavailable, DESIGN → Stany kafelka; Winston — AD-10 „Typ bez hosta”, AD-14 „Wejście w `Unavailable`”, AD-16 `state`). Orchestrator zna z konstruktora zbiór typów z hostem, liczony przez `HostSelection`; `LaunchApp` typu spoza zbioru daje `Unavailable` w tym samym kroku bez komend, a Shell rysuje chip `block` „Niedostępne” i linię „Jeszcze nie w tej wersji”.

## Boundaries & Constraints

**Always:**
- `Unavailable` dopisane na końcu enumu (`unavailable` w JSON); `AppSnapshot` bez nowego pola; lista `ErrorCode` (AD-4) bez zmian.
- Nowy opcjonalny parametr konstruktora Orchestratora `IReadOnlySet<AppType>? hostedTypes`; `null` = każdy typ ma host (zachowanie sprzed zmiany, wszystkie istniejące testy).
- `HostSelection` liczy zbiór tą samą funkcją `For` (typ jest w zbiorze, gdy `For` nie daje `Missing`); `CompositionRoot` czyta `MEDIASTATION_DEV_HARNESS` raz do zmiennej i podaje ją i do zbioru, i do `BuildHosts`.
- `LaunchApp` w `NotRunning` spoza zbioru: `Unavailable` + snapshot, bez `StartApp`, terminu, `transitionId`, routingu (tryb `shell`); gałąź przed strażnikiem „inna aplikacja jest aktywna”.
- W `Unavailable`: `CloseApp` → `NotRunning` + snapshot bez komend (bez `StopApp`, `UnmuteProcessTree`, `Stopping`, terminu); `LaunchApp` i `RestartApp` → `OrchestratorResult.None` bez `IgnoredIntent`; fakty hostów ignorowane (dzisiejsze handlery i tak działają tylko na jawnie wymienionych stanach — testy to przypinają).
- Log próby: tylko `appStateChanged` `info` (`notRunning→unavailable`, `cause: LaunchApp`; `unavailable→notRunning`, `cause: CloseApp`). Zero `warn`/`error`, `startWithoutHost`, `commandFailed`, `intentIgnored`.
- Nowe komentarze i nazwy testów po angielsku.

**Never:**
- Zmiana `MissingHostPort` (zostaje siatką; jego `warn` znaczy rozjazd zbioru z mapą), dev harnessu, ścieżek BrowserHost, ścieżki prawdziwego hosta (`Failed`, `warn`, `stoppingTimeout`).
- Zmiana reguły AD-8 albo poziomów AD-14 — gdyby była potrzebna, HALT `blocked` dla Winstona.
- Zmiana `web/page` (wtedy HALT `blocked`; kontrola pauzy nie biegnie, DW-166, DW-230), `focus.ts` (już nic nie robi na `unavailable`), konfiguracji kafelka `moonlight-pc` (host `alder`) w `apps.json`, `.agents/skills/`, `AGENTS.md`, `_bmad/custom/fp-orchestrator.toml`.
- Ręczna edycja generowanych `web/contracts/schema/shell-snapshot.schema.json` i `web/contracts/generated/shell-snapshot.ts` (poza git).
- Operacje zasilania i ekranu.

## I/O & Edge-Case Matrix

| Scenario | Input / State | Expected Output / Behavior | Error Handling |
|----------|--------------|---------------------------|----------------|
| Start bez hosta | `LaunchApp` na `moonlight` (bez harnessu) / `native` w `NotRunning` | `Unavailable`, snapshot, 0 komend | brak `IgnoredIntent` |
| Start bez hosta przy aktywnej innej | jak wyżej, inna aplikacja `Foreground`/`Starting` | `Unavailable` (gałąź przed strażnikiem) | brak `IgnoredIntent` |
| Zamknij | `CloseApp` w `Unavailable` | `NotRunning`, snapshot, 0 komend | — |
| Restart / ponowne OK | `RestartApp` / `LaunchApp` w `Unavailable` | brak komend i snapshotu, stan bez zmian | brak `IgnoredIntent` |
| Fakty hostów | `AppWindowAttached`, `ProcessExited`, `CdpLost`, `CommandFailed`, `TimerElapsed` w `Unavailable` | stan bez zmian, brak komend i snapshotu | — |
| Typ z hostem | `LaunchApp` na `web` / `moonlight` z harnessem | `Starting` + `StartApp` + termin jak dziś | — |
| Bez zbioru | Orchestrator bez `hostedTypes` + `MissingHostPort` | dzisiejsze `Starting → Failed`, `warn` | siatka bez zmian |

</intent-contract>

## Code Map

- `src/MediaStation.Core/Contracts/ShellSnapshot.cs:13-21` -- enum `AppLifecycleState`; dopisać `Unavailable` na końcu z komentarzem XML (AD-10).
- `src/MediaStation.Core/Orchestrator/Orchestrator.cs:162-183` -- konstruktor `(LoadedConfig, TimeProvider, IForegroundLookup?)`; dodać `IReadOnlySet<AppType>? hostedTypes = null` i pole `_hostedTypes`. `AnotherAppIsActive` (251) liczy tylko `Foreground`/`Starting` — bez zmian.
- `src/MediaStation.Core/Orchestrator/Orchestrator.Launch.cs:20-48` -- `OnLaunchApp`: po „nieznany appId” dodać `Unavailable` → `None`, potem `NotRunning` spoza zbioru → `Unavailable` + `Snapshot()`; dopiero dalej strażnik.
- `src/MediaStation.Core/Orchestrator/Orchestrator.Stop.cs:23-34` -- `OnStop`: przed sprawdzeniem `Background or Failed` gałąź `Unavailable` (close → `NotRunning` + snapshot; restart → `None`).
- Handlery bez zmian, ignorują `Unavailable` same: `Orchestrator.Attach.cs:32-45`, `Orchestrator.Failures.cs:18-28,37-71,80-94`, `Orchestrator.Timers.cs:50,62`, `Orchestrator.TextFocus.cs:30-33` (filtr `Type != Web`), `Orchestrator.ContentTitle.cs:15`, `Orchestrator.Foreground.cs`, `Orchestrator.Home.cs`, `Orchestrator.Startup.cs:67-90`, `Orchestrator.ManagedWindows.cs` (brak `Hwnd`).
- `src/MediaStation.App/Hosts/HostSelection.cs:33-63` -- dodać `HostedTypes(string? harnessValue)` → `IReadOnlySet<AppType>` z `For` po `Enum.GetValues<AppType>()`.
- `src/MediaStation.App/CompositionRoot.cs:285-304` -- `new CoreOrchestrator(config, time, foregroundLookup)` i `BuildHosts(Environment.GetEnvironmentVariable(...))`; zmienna `harnessValue` czytana raz przed konstrukcją pętli, zbiór do Orchestratora.
- `src/MediaStation.App/Orchestrator/OrchestratorLoop.cs:149-177` -- `LogStateChanges` daje `info appStateChanged` z `cause` = typ komunikatu; bez zmian.
- `src/MediaStation.App/Hosts/MissingHostPort.cs` -- bez zmian (siatka).
- `web/shell/src/tileView.ts:36-58` -- `switch (app.state)`: dodać `case 'unavailable'` → chip `{ icon: 'block', label: 'Niedostępne' }`, linia `{ text: 'Jeszcze nie w tej wersji', dot: false }`. Font `@fontsource/material-symbols-rounded` ma pełne ligatury (`block` jest).
- `web/shell/src/focus.ts:91-97,124-165` -- OK/long na `unavailable` nic nie daje, `reconcileMenu` zamyka menu poza `background`/`failed`, kropka tylko `background`; bez zmian, tylko testy.
- Testy: `tests/MediaStation.Core.Tests/OrchestratorLaunchTests.cs`, `OrchestratorStopTests.cs`, `OrchestratorLoopTests.cs:936-990` (wzorzec pętli z mapą `MissingHostPort` i `RecordingLog`; istniejący test `Missing_host_start_failure_returns_to_the_queue_as_failed` zostaje bez zmian jako dowód siatki), `HostSelectionTests.cs`, `ShellSnapshotContractTests.cs:223-227`, `OrchestratorTestSupport.cs` (`WebAndMoonlight()`, `TwoApps()` z `plex` `native`); `web/shell/src/tileView.test.ts`, `Tile.test.tsx:80-95`, `focus.test.ts:120-130,300-340`.

## Tasks & Acceptance

**Execution:**
- [ ] `src/MediaStation.Core/Contracts/ShellSnapshot.cs` -- dopisać `Unavailable` na końcu enumu -- kontrakt AD-16.
- [ ] `src/MediaStation.Core/Orchestrator/Orchestrator.cs` -- parametr i pole `hostedTypes`, helper `HasHost(AppState)` (`_hostedTypes is null || contains`) -- AD-10 „Skąd Orchestrator wie”.
- [ ] `src/MediaStation.Core/Orchestrator/Orchestrator.Launch.cs` -- gałęzie `Unavailable` jak w macierzy -- kryterium 1.
- [ ] `src/MediaStation.Core/Orchestrator/Orchestrator.Stop.cs` -- gałąź `Unavailable` w `OnStop` -- kryterium 2.
- [ ] `src/MediaStation.App/Hosts/HostSelection.cs` -- `HostedTypes(harnessValue)` -- zbiór i mapa z jednej funkcji.
- [ ] `src/MediaStation.App/CompositionRoot.cs` -- jedno odczytanie zmiennej, zbiór do `CoreOrchestrator`, ta sama wartość do `BuildHosts` -- ryzyko „produkcja bez zbioru”.
- [ ] `tests/MediaStation.Core.Tests/OrchestratorLaunchTests.cs`, `OrchestratorStopTests.cs` -- każdy wiersz macierzy dla `moonlight` i `native` (zbiór = `HostSelection.HostedTypes(null)`), plus `moonlight` z harnessem (`"1"`) idzie w `Starting` -- kryteria 1–3.
- [ ] `tests/MediaStation.Core.Tests/OrchestratorLoopTests.cs` -- nowy test pętli: mapa z `MissingHostPort` dla `moonlight` i `native`, zbiór z `HostSelection`, `LaunchApp` → snapshot `unavailable`, `CloseApp` → `notRunning`, `RestartApp` w `Unavailable` bez wpisów; log: dokładnie dwa `appStateChanged` `Info` z `from`/`to`/`cause` z AD-14, zero wpisów `>= Warn`, zero `startWithoutHost`/`stopWithoutHost`/`commandFailed`/`intentIgnored`, żadnego snapshotu `starting`/`stopping` -- kryteria 1, 2, 4.
- [ ] `tests/MediaStation.Core.Tests/HostSelectionTests.cs` -- zbiór = typy, dla których `For` ≠ `Missing`, dla `null`, `"0"`, `"1"`; zgodność z kluczami `BuildHosts` innymi niż `missing` -- AD-10.
- [ ] `tests/MediaStation.Core.Tests/ShellSnapshotContractTests.cs` -- lista wartości `state` z `unavailable` na końcu -- AD-16.
- [ ] `web/shell/src/tileView.ts` -- gałąź `unavailable` -- DESIGN → Stany kafelka.
- [ ] `web/shell/src/tileView.test.ts`, `Tile.test.tsx`, `focus.test.ts` -- chip `block` „Niedostępne”, linia bez kropki, render kafelka; OK `press` i `long` na `unavailable` bez Intentu i bez menu; `reconcileMenu` zamyka menu dla `unavailable`; brak kropki zakładki -- EXPERIENCE → Unavailable.

**Acceptance Criteria:**
- Given Orchestrator ze zbiorem z `HostSelection.HostedTypes(null)` i kafelkiem `moonlight` albo `native` w `NotRunning`, when przychodzi `LaunchApp`, then snapshot tego kroku ma stan `unavailable`, wynik nie ma komend ani `IgnoredIntent`, a log pętli ma jeden wpis `appStateChanged` `info` `notRunning→unavailable` `cause: LaunchApp` i nic na `warn`/`error`.
- Given kafelek w `Unavailable`, when przychodzi `CloseApp`, then ten sam krok daje `notRunning` bez `StopApp` i bez snapshotu `stopping`; when przychodzi `RestartApp` albo `LaunchApp`, then nic się nie zmienia i log nie dostaje wpisu.
- Given host jest (`web`, `moonlight` z harnessem) albo Orchestrator bez zbioru, when start albo stop pada (`CommandFailed`), then istniejące testy (`OrchestratorLaunchTests`, `OrchestratorStopTests`, `OrchestratorFailureTests`, `Missing_host_start_failure_returns_to_the_queue_as_failed`, `MissingHostPortTests`) przechodzą bez zmian.
- Given nowe testy kryteriów 1 i 2, when uruchomione na `baseline_revision`, then nie przechodzą (brak `Unavailable` i parametru), a po zmianie przechodzą.
- Given snapshot z aplikacją `unavailable`, when Shell rysuje kafelek, then widać chip `block` „Niedostępne” i linię „Jeszcze nie w tej wersji” bez kropki, a OK i long OK na nim nie wysyłają Intentu i nie otwierają AppMenu.
- Given opublikowany produkt na bieżącej maszynie z niezmienionym `apps.json` (kafelek `moonlight-pc`, host `alder`), bez `MEDIASTATION_DEV_HARNESS`, when OK na kafelku PC, a potem long OK na nim, then log od znacznika ma dokładnie jeden `appStateChanged` `moonlight-pc` `notRunning→unavailable` `cause: LaunchApp`, zero `warn`/`error`, `startWithoutHost`, `commandFailed`, żadnego `starting`/`stopping` dla `moonlight-pc`, a zrzut pokazuje chip „Niedostępne” bez AppMenu (E2E; nie wymaga działającego hosta `alder`).

## Implementation Notes

## Plan Change Log

## Review Triage Log

## Design Notes

Decyzje są już zapisane (Winston, Sally, 2026-11-15 (auto)); budowa ich nie otwiera. Odrzucone tam: `ErrorCode.HostMissing`, powód w `Failed`, ukrycie kafelka. Rozbieżność słów EXPERIENCE („`RestartApp` → nowa próba → Unavailable”) i AD-10 („`RestartApp` nic nie zmienia”) daje ten sam obserwowalny wynik (stan zostaje `unavailable`); budowa idzie za AD-10: bez snapshotu i bez wpisu. Kolejność w `OnLaunchApp`:

```csharp
if (app.State == AppLifecycleState.Unavailable) return OrchestratorResult.None;
if (app.State == AppLifecycleState.NotRunning && !HasHost(app))
{
    app.State = AppLifecycleState.Unavailable;
    return new OrchestratorResult(Array.Empty<Command>(), Snapshot());
}
if (AnotherAppIsActive(app)) ...
```

Generowane typy TS biorą `unavailable` dopiero z `dotnet test` (eksport schematu) i `npm run contracts`, więc kolejność komend w Verification jest wiążąca.

## Verification

**Commands:**
- `dotnet test` (z katalogu repo) -- expected: wszystkie testy zielone, w tym nowe; eksportuje schemat.
- `cd web && npm ci` -- tylko gdy zmienił się `package-lock.json` (nie powinien).
- `cd web && npm run contracts && npm run typecheck && npm test` -- expected: kod 0; `shell-snapshot.ts` ma `"unavailable"`.
- `git diff --stat a9f2c5af960f90019b4583a07be44810d7080deb -- web/page` -- expected: puste.

**E2E (fp-e2e stage):**
- Kryterium 5 (ostatnie AC): opublikowany `MediaStation.exe` (Release, `win-x64` publish), `apps.json` bez zmian, bez `MEDIASTATION_DEV_HARNESS`; nawigacja wstrzykniętymi klawiszami z fokusu domyślnego: Up (zakładki), Right ×2 (Gry), Down (kafelek PC), OK, zrzut, potem long OK (przytrzymanie Enter ponad próg `long` z `input.json`), zrzut. Werdykt z logu według ostatniego AC; zrzuty kafelka w planie. Na kafelek Netflix nie wciskać OK.
- Bramka regresji ścieżki Orchestratora wspólnej z `web`: `tools/check-osk-netflix.ps1` i `tools/check-netflix-dpad.ps1` raz, kod 0 (kroki 1–17); „nie dotyczy” tylko z przyczyny spoza kodu (AGENTS.md). `tools/check-netflix-pause.ps1` nie biegnie (DW-166, DW-230: zmiana nie dotyka `web/page`).

## Auto Run Result

Status: `ready-for-dev` (etap planu, `bmad-build-auto 8.17 full`, halt po planowaniu; próba 2). Ran on UM760 (MEDIASTATION / F7BSI / EliteMini Series), 2026-11-15, gałąź `ticket/8.17-kafelek-bez-hosta-moonlight-pc-konczy-sie-warn-i-unexpected-2`, HEAD `a9f2c5af960f90019b4583a07be44810d7080deb`. Kodu nie zmieniono. Plan próby 1 (`blocked`, intent gap) zastąpiony; luka rozstrzygnięta przez Sally i Winstona 2026-11-15 (auto). `followup_review_recommended: true`: ścieżka zamknięcia Orchestratora (A6), niezależny przegląd wymagany przez brief.
