---
title: "Kafelek bez hosta (`moonlight-pc`) kończy się `warn` i `unexpected`, a „Zamknij” wisi 45 s w „Zamykanie”"
type: 'bugfix'
ticket: 17
created: '2026-11-15'
status: 'built'
baseline_revision: 'a9f2c5af960f90019b4583a07be44810d7080deb'
route: 'full'
route_source: 'pinned'
risk: 'medium'
review: 'thorough'
review_source: 'pinned'
lenses_ran: [blind-hunter, edge-case-hunter, verification-gap, intent-alignment]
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

Dev 8.17 #2, 2026-11-15, ran on UM760 (MEDIASTATION / F7BSI / EliteMini Series). Plan zrealizowany jak napisany; `baseline_revision` zostaje `a9f2c5a` (HEAD gałęzi to dalej commit dokumentacji planu).

- Core: `AppLifecycleState.Unavailable` na końcu enumu (`ShellSnapshot.cs`); `Orchestrator` dostał opcjonalny `IReadOnlySet<AppType>? hostedTypes` i `HasHost(AppState)`; `OnLaunchApp` — gałąź `Unavailable` → `None`, potem `NotRunning` spoza zbioru → `Unavailable` + snapshot, przed strażnikiem „inna aplikacja jest aktywna”; `OnStop` — `Unavailable`: close → `NotRunning` + snapshot, restart → `None`, przed sprawdzeniem `Background or Failed`.
- App: `HostSelection.HostedTypes(harnessValue)` przez `For != Missing`; `CompositionRoot` czyta `MEDIASTATION_DEV_HARNESS` raz do `harnessValue` i podaje ją i do `HostedTypes`, i do `BuildHosts`.
- Web: `tileView.ts` gałąź `unavailable` (chip `block` „Niedostępne”, linia „Jeszcze nie w tej wersji”, bez kropki). `focus.ts`, `web/page` bez zmian (`git diff a9f2c5a -- web/page` puste).
- Testy: nowy plik `OrchestratorUnavailableTests.cs` zamiast dopisków do `OrchestratorLaunchTests.cs` i `OrchestratorStopTests.cs` (wszystkie wiersze macierzy dla `moonlight` i `native`, plus `moonlight` z harnessem i `web`, plus brak zbioru); `OrchestratorLoopTests` — test pętli z mapą `MissingHostPort` dla obu typów (dwa kafelki, więc cztery wpisy `appStateChanged`, nie dwa); `HostSelectionTests`, `ShellSnapshotContractTests`, `CompositionRootStartupOrderTests` (zmieniony literał konstruktora Orchestratora, nowy test „zmienna czytana raz”); `tileView.test.ts`, `Tile.test.tsx`, `focus.test.ts`, `Placeholder.test.tsx` (kropka zakładki).
- Nowe testy kryteriów 1 i 2 na `baseline_revision` nie przechodzą (brak enumu i parametru; kompilacja pada).
- `npm ci` w `web/` wykonane (świeży worktree, lockfile bez zmian); generowane `shell-snapshot.ts` ma `unavailable`.

## Plan Change Log

## Review Triage Log

### 2026-11-15 — Review pass
- verdicts: 16 findings — high 0, medium 0, low 3, false 13, maybe-false 0
- findings:
  - `[false]` `[reject]` (Blind) kafelek `Unavailable` bez wyjścia z poziomu UI — to zdecydowany projekt (AD-10, EXPERIENCE → Unavailable: stan spoczynkowy, OK i long OK nic nie wysyłają; `CloseApp`/`RestartApp` docierają tylko jako Intent spoza Shella), odbicie ścieżki w testach to wiersze macierzy z planu; plan zakazuje ponownego otwierania decyzji.
  - `[false]` `[reject]` (Blind) wykrycie braku hosta dopiero po OK — AD-14 „Wejście w `Unavailable`” definiuje wejście przez `LaunchApp`; start z `NotRunning` jest zamierzony i w intencie.
  - `[low]` `[reject]` (Blind) `HostedTypes` zwraca zmienny `HashSet` jako `IReadOnlySet` — nikt w kodzie nie rzutuje go z powrotem; naprawa (`ToFrozenSet`/kopia) to dodatkowa złożoność bez realnego szkodnika.
  - `[false]` `[reject]` (Blind) domyślne `hostedTypes = null` wyłącza funkcję po cichu — domyślne `null` = „każdy typ ma host” jest wymogiem intencji (zachowanie sprzed zmiany, wszystkie istniejące testy); wiązanie w `CompositionRoot` pilnuje test zmiennej czytanej raz.
  - `[low]` `[reject]` (Blind) słabe/kruche testy (powielenie `For` w teście, `Assert.Equal` tablicy ze zbiorem jednoelementowym, regex na układ źródła) — jednoelementowy zbiór nie zależy od kolejności, a testy przeszły; regex jest konwencją tego pliku (`CompositionRootStartupOrderTests`); poprawki nie dają realnej ochrony.
  - `[false]` `[reject]` (Blind) niepełne pokrycie faktów w `Unavailable` — plan wymienia dokładnie pięć faktów w macierzy i wszystkie są w teście; pozostałe handlery same filtrują po stanie (Code Map).
  - `[false]` `[reject]` (Blind) brak weryfikacji ikony `block` i CSS dla `unavailable` — Code Map potwierdza ligaturę `block` w foncie, chip i linia używają istniejących klas, a zrzut kafelka jest w E2E (ostatnie AC).
  - `[false]` `[reject]` (Blind) brak logu przy powtórnym `LaunchApp`/`RestartApp` w `Unavailable` — intencja: `OrchestratorResult.None` bez `IgnoredIntent` i bez wpisu w logu.
  - `[false]` `[reject]` (Blind) brak dokumentacji w diffie — AD-10/AD-14/AD-16, EXPERIENCE i DESIGN są już zapisane i zacommitowane (4159e10, 8adc57c, 2026-11-15 (auto)).
  - `[low]` `[reject]` (Edge) fakt `PageTextFocusReported` dla `web` w `Unavailable` — wymaga zbioru bez `Web`, a `For` zawsze daje `Web` → `Browser`; nieosiągalne w produkcji, naprawa to nowe strażniki.
  - `[false]` `[reject]` (Edge) jedyne wyjście z `Unavailable` to `CloseApp` z testów — jak pierwszy wiersz; zamierzone.
  - `[false]` `[reject]` (Edge) `Assert.Equal([AppType.Web], …)` może się nie skompilować — zbudowało się i przeszło (`dotnet test`, 3822 testy).
  - `[low]` `[reject]` (Gap) wiązanie `CompositionRoot` sprawdzone tylko tekstem źródła — AD-10 (architektura) zapisuje tę lukę świadomie, a ostatnie AC (E2E na opublikowanym produkcie) sprawdza wiązanie na żywo; wydzielenie pomocnika to refaktoryzacja większa niż poprawka.
  - `[false]` `[reject]` (Intent) „Bez zbioru” testowane tylko po stronie Orchestratora — `Missing_host_start_failure_returns_to_the_queue_as_failed` (bez zmian) dowodzi całej ścieżki `Starting → Failed` z `warn`.
  - `[false]` `[reject]` (Intent) rozbieżność słów restartu (EXPERIENCE „nowa próba” vs AD-10 „nic się nie zmienia”) — rozstrzygnięta w Design Notes planu: budowa idzie za AD-10.
  - `[false]` `[reject]` (Intent) Shell sprawdzony tylko jako widok (ręcznie zbudowany snapshot) — `bridge.ts` przepuszcza każdy `string` w `state`, a wiązanie snapshotu `unavailable` do Shella pokrywa E2E (zrzut).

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

### Dev 8.17 #2 (bmad-build-auto 8.17 full, 2026-11-15, ran on UM760)

Status: `built`. Stan `Unavailable` zbudowany jak w planie; `Starting → Failed` z `warn` zostaje tylko dla typu, który ma host, albo dla Orchestratora bez zbioru.

- Zmienione pliki: `src/MediaStation.Core/Contracts/ShellSnapshot.cs` (enum), `src/MediaStation.Core/Orchestrator/Orchestrator.cs`, `Orchestrator.Launch.cs`, `Orchestrator.Stop.cs` (zbiór, gałęzie `Unavailable`), `src/MediaStation.App/Hosts/HostSelection.cs` (`HostedTypes`), `src/MediaStation.App/CompositionRoot.cs` (jedna zmienna, zbiór do Orchestratora), `web/shell/src/tileView.ts` (chip i linia); testy: `OrchestratorUnavailableTests.cs` (nowy), `OrchestratorLoopTests.cs`, `HostSelectionTests.cs`, `ShellSnapshotContractTests.cs`, `CompositionRootStartupOrderTests.cs`, `OrchestratorTestSupport.cs`, `tileView.test.ts`, `Tile.test.tsx`, `focus.test.ts`, `Placeholder.test.tsx`.
- Przegląd (thorough, 4 soczewki): 16 uwag, 0 poprawek, 0 odroczonych; 13 `false` i 3 `low` odrzucone z powodami w `## Review Triage Log`.
- Weryfikacja: `dotnet test` — 3822 zielone (App.Tests i Core.Tests), 0 pominiętych; `npm ci` (lockfile bez zmian), `npm run contracts` (`shell-snapshot.ts` ma `unavailable`), `npm run typecheck` kod 0, `npm test` — 1990 zielone w 52 plikach; `git diff --stat a9f2c5a -- web/page` puste. Kontrola pauzy nie biegła (DW-166, DW-230).
- `followup_review_recommended: true` (zostawione z planu, niezależny przegląd wymagany przez brief, ścieżka zamknięcia A6). Nazwane niezweryfikowane ryzyko: wiązanie `CompositionRoot` (zbiór z tej samej zmiennej co `BuildHosts`) pilnują tylko testy tekstu źródła; działanie na opublikowanym produkcie sprawdza dopiero etap E2E (ostatnie AC i bramka `check-osk-netflix`/`check-netflix-dpad`). Patche tego przebiegu: 0.
- Ryzyka resztkowe: stan `Unavailable` nie ma wyjścia z poziomu Shella (zamierzone, AD-10); etap E2E (`fp-e2e`) jeszcze nie biegł, więc zrzuty chipa „Niedostępne” i log od znacznika są do zebrania.

## E2E checks

- Maszyna: UM760 (MEDIASTATION / F7BSI / EliteMini Series). HEAD `6546fdf224a96fdbcb716755abbeba0c1480fab3`. Czas: 2026-11-15, 06:40–06:52 UTC.
- Build: `dotnet publish src/MediaStation.App -c Release -r win-x64 --self-contained true` — kod 0; pierwszy `start` w logu ma `version` `1.0.0+6546fdf…` (potwierdza build z HEAD).

| # | Co dowodzi | Polecenie / akcja | Wynik | Dowód |
|---|-----------|-------------------|-------|-------|
| 1 | Ścieżka Orchestratora wspólna z `web` nie ma regresji (kroki 1–17) | `powershell -NoProfile -ExecutionPolicy Bypass -File tools/check-osk-netflix.ps1`, kod 0 | pass | `VERDICT PASS`; `C:\Users\Użytkownik\AppData\Local\MediaStation\logs\osk-netflix-evidence-20261115-064133`; ostrzeżenia w przebiegu: tylko `appIconMissing` x1 |
| 2 | j.w. | `... tools/check-netflix-dpad.ps1`, kod 0 | pass | `VERDICT PASS` (krok 15 „episode prompts”: nie dotyczy, bez `-EpisodePrompts`, jak zawsze); `C:\Users\Użytkownik\AppData\Local\MediaStation\logs\netflix-dpad-evidence-20261115-064506` |
| 3 | AC 6: kafelek bez hosta w opublikowanym produkcie, `apps.json` bez zmian (`moonlight-pc`, host `alder`), bez `MEDIASTATION_DEV_HARNESS` | `MediaStation.exe` z publish, wstrzyknięte klawisze: Up, Right x2, Down, OK, zrzut, long OK (1200 ms > `longPressMs` 600), zrzut; skrypt poza repo (`%TEMP%\e2e-817-script\run.ps1`, na `MediaStation.Checks.psm1`) | pass | log od znacznika (9 wpisów): dokładnie jeden `appStateChanged` `moonlight-pc` `notRunning→unavailable` `cause: LaunchApp` (info, 06:51:04.914Z, 10 ms po `action ok press`), potem `snapshotPublished` rev 2; `action ok phase long` bez żadnego wpisu Orchestratora; zero `warn`/`error`, `startWithoutHost`, `commandFailed`, `intentIgnored`; brak `starting`/`stopping` dla `moonlight-pc`; `C:\Users\Użytkownik\AppData\Local\MediaStation\logs\e2e-8.17-20261115-065055` (`log-since-marker.jsonl`, `log-run.jsonl`) |
| 4 | AC 6, widok: chip „Niedostępne” i linia, bez AppMenu | zrzuty obejrzane | pass | `after-ok.png`: chip `block` „Niedostępne”, linia „Jeszcze nie w tej wersji” bez kropki, pierścień na kafelku; `after-long-ok.png`: ten sam obraz, bez AppMenu (te same ścieżki w `C:\Users\Użytkownik\AppData\Local\MediaStation\logs\e2e-8.17-20261115-065055`) |
| 5 | „Zamknij” wraca od razu | w produkcie nie ma drogi do `CloseApp` z Shella na `unavailable` (AD-10: OK i long OK nic nie wysyłają; `CloseApp` to Intent spoza Shella) | not-applicable | przyczyna w projekcie, nie w kodzie; pokrywają to testy jednostkowe i pętli z planu (`unavailable→notRunning`, 0 komend, bez `stopping`). Zamknięcie aplikacji po scenariuszu: `exit 0` |

Uwagi: `appIconMissing` x3 przy starcie (`netflix.png`, `pc.png` w konfiguracji ALDER/UM760) to znane ostrzeżenia konfiguracji sprzed znacznika, bez związku ze zmianą. Kontrola pauzy nie biegła (DW-166, DW-230). Konfiguracji kafelka nie ruszano; na kafelek Netflix nie wciskano OK; żadnych operacji zasilania i ekranu.

E2E verdict: pass

## Independent review

Review 8.17 (`bmad-review`, pełny: soczewki adversarial, edge-case-hunter, verification-gap; structure/prose nie dotyczą diffu kodu), 2026-11-15 (auto), ran on UM760 (MEDIASTATION / F7BSI / EliteMini Series). Diff `ticket/8.17-…-2` względem `master` (merge base `4159e10`, HEAD przeglądu `c994af8`). Triage niezależny od `## Review Triage Log`; decyzje AD-10/AD-14/AD-16, EXPERIENCE i DESIGN nie otwierane.

**Triage (19 uwag: 2 patch, 3 defer, 14 reject):**

- `[patch]` (Gap 1) `focus.test.ts` „zmiana stanu kafelka pod fokusem nie przenosi fokusu” nie miał `unavailable`, a to dokładnie przepływ OK na kafelku PC — dopisane do listy (test).
- `[patch]` (Adv 11) `Tile.test.tsx` sprawdzał `block` podciągiem HTML — asercja na cały element chipa z ikoną `block` i etykietą (test).
- `[defer]` DW-281 (Edge 1) `Orchestrator.TextFocus.cs` odrzuca stany listą zakazanych bez `Unavailable`; dziś nieosiągalne (`For(Web)` zawsze `Browser`), więc bez zmiany kodu produktu.
- `[defer]` DW-282 (Gap 2, Adv 6, Adv 7) wiązanie zbioru w `CompositionRoot` tylko testem tekstu źródła; potwierdzone E2E na opublikowanym produkcie, fabryka z testem zachowania to refaktoryzacja poza poprawką.
- `[defer]` DW-283 (Adv 13) brzmienie `RestartApp` w EXPERIENCE vs AD-10 — dokument Sally, nie tej gałęzi.
- `[reject]` (Adv 1) brak `CloseApp` z Shella na `unavailable` — decyzja AD-10/EXPERIENCE (stan spoczynkowy do restartu aplikacji), nie otwieram.
- `[reject]` (Adv 2) wejście w `Unavailable` dopiero po OK — AD-14 „Wejście w `Unavailable`”, decyzja.
- `[reject]` (Adv 3) brak wpisu w logu dla ponownego `LaunchApp`/`RestartApp` — AD-14 i plan („log nie dostaje wpisu”); zmiana poziomów AD-14 to sprawa Winstona, a nie jest potrzebna.
- `[reject]` (Adv 4, Edge 3) typ bez hosta w `Background`/`Failed` — nieosiągalne: `MissingHostPort` nie daje `AppWindowAttached`, adopcja wymaga hosta, a zbiór jest stały przez cały proces.
- `[reject]` (Adv 5) zmienny `HashSet` jako `IReadOnlySet` — `HostedTypes` tworzy nowy zbiór na wywołanie, nikt poza Orchestratorem nie trzyma referencji.
- `[reject]` (Adv 8) `default` w `tileView` bez sprawdzenia wyczerpania i `bridge.ts` bez walidacji `state` — wzorzec sprzed zmiany; Shell i host są publikowane razem, typy generowane ze schematu.
- `[reject]` (Adv 9) brak sygnału po OK — chip „Niedostępne” i linia pojawiają się w tym samym kroku (DESIGN → Stany kafelka), to jest sygnał.
- `[reject]` (Adv 10, Edge 2) `CommandFailed(99)`/`TimerElapsed(99)` bez korelacji — w `Unavailable` nie ma żadnej komendy ani terminu, więc innych identyfikatorów być nie może; fakty po `appId` (`AppWindowAttached`, `ProcessExited`, `CdpLost`) są w teście; `PageTextFocusReported` filtruje typ (`moonlight`/`native` ≠ `web`), patrz DW-281.
- `[reject]` (Adv 12) licznik 5 snapshotów w teście pętli — pętla jest szeregowa, `CloseApp` po `RestartApp`/`LaunchApp` jest barierą; brak snapshotu dla tych dwóch przypina też test jednostkowy `Restart_or_second_launch_in_unavailable_changes_nothing`.
- `[reject]` (Adv 14) skrypty `tools/` z listą wszystkich stanów — przeszukane: żaden nie waliduje pełnej listy, sprawdzają konkretne przejścia.

**Weryfikacja (UM760, 2026-11-15):**
- `dotnet test` na HEAD `c994af8` (kod C# patche nie ruszają): 3822 zielone, 0 pominiętych (Core.Tests i App.Tests).
- `web/`: lockfile bez zmian względem `master` (bez `npm ci`); `npm run contracts` kod 0; `npm run typecheck` kod 0; `npm test` — 1990 zielonych w 52 plikach (po patchach).
- `git diff --stat 4159e10 -- web/page` puste.
- Patche zmieniają tylko testy; kod produktu bez zmian, więc E2E (`## E2E checks`, HEAD `6546fdf`) i kontrole na żywo zostają ważne.
