---
title: 'Home działa przy zawieszonym shellu i oknie-duchu dwm'
type: bugfix
ticket: '10'
created: '2026-11-29'
status: built
baseline_revision: 'e1bf57dfb447fddb8cf00abdbbc6737b37e30293'
route: full
route_source: pinned
risk: medium
review: thorough
review_source: pinned
lenses_ran: [blind-hunter, edge-case-hunter, verification-gap, intent-alignment]
review_loop_iteration: 0
followup_review_recommended: false
context: []
warnings: [oversized]
deferred: []
---

<intent-contract>

## Intent

**Problem:** Gdy shell nie odpowiada ok. 5 s, Windows kładzie nad nim okno-ducha procesu `dwm` (klasa `Ghost`). Hook LL nie dostaje wtedy klawiszy, więc Home nie daje Action `home` i otwiera przeglądarkę domyślną (DW-31).

**Approach:** Decyzja (6) wpisu 14.1 w AD-8 („Zawieszony shell bez okna-ducha”) i AD-15, wiążąca: proces trybu głównego woła `DisableProcessWindowsGhosting` raz, przez port platformy, przed pierwszym oknem (shell, OSK, okno błędu startu). Duch nie powstaje, shell zostaje oknem na wierzchu, a bramka foreground bez zmian rozpoznaje shell po `hwnd`.

## Boundaries & Constraints

**Always:** Decyzja „czy wyłączyć ducha” jest czystą funkcją w Core (AD-3), z argumentów CLI: tylko `CliMode.Run` (dziecko pod supervisorem i start bez supervisora; dziecko nie dostaje argumentów). Wywołanie jest przed `CompositionRoot.Start`, więc przed każdym oknem procesu. Testy używają fałszywego portu, bez prawdziwych okien. Kod i komentarze po angielsku. CRLF w `deferred-work.md`.

**Never:** Bez zmian w `CompositionRoot.cs`, `Orchestrator.Startup.cs`, supervisorze (`src/MediaStation.Core/Supervise/`, `src/MediaStation.App/Supervise/`) — biegnie równolegle 14.2. Bez zmian bramki (`InputPolicy`, `ManagedWindows`, `ManagedForegroundProbe`): duch nie jest oknem zarządzanym, bez `uiAccess`, bez `IsHungAppWindow` (odrzucone w AD-8). Bez zmian `tools/check-home-s10.ps1` i architektury. Bez uruchamiania aplikacji, Edge i żywych kontroli. Bez testów `Category=Desktop`.

## I/O & Edge-Case Matrix

| Scenario | Input / State | Expected Output / Behavior | Error Handling |
|----------|--------------|---------------------------|----------------|
| Tryb główny | argumenty `[]` | port woła wyłączenie ducha raz, przed startem kompozycji | brak |
| Inne tryby | `--supervise`, `--supervise --rollback-to 1.2.3`, `--version`, `--calibrate-input`, `--smoke netflix`, `--apply-version <path>` | port nie jest wołany; start kompozycji jak dziś | brak |
| Złe argumenty | np. `--bogus` | port nie jest wołany; `invalidArguments` jak dziś | brak |
| Port zgłasza błąd | fałszywy port rzuca wyjątek | start kompozycji biegnie dalej (duch to nie powód, by nie wystartować) | wyjątek połknięty w seam; bez logu (log powstaje dopiero w `CompositionRoot.Start`) |
| Duch nad obcym oknem | foreground `(900, pid dwm)`, shell `100`, aplikacja `(300, 4321)` | sonda: obce; Home z klawiatury przechodzi bez Action; Home z `remote` połknięty i daje `home` | brak |
| Shell zawieszony bez ducha | foreground = `hwnd` shella | Home z klawiatury (`0x24`) przez `InputHub.DeliverKeyboardHook` połknięty, kolejka ma `home` | brak |

</intent-contract>

## Code Map

- `src/MediaStation.App/App.xaml.cs` -- `OnStartup`: dziś `base.OnStartup(e); CompositionRoot.Start(this, e.Args);`. Tu idzie wywołanie seamu przed `base.OnStartup` i `CompositionRoot.Start`.
- `src/MediaStation.Core/Cli/StartDecision.cs:117-122` -- wzór `IsVersionRequest` (`CliArgs.Parse(args) is CliParseResult.Parsed { Mode: CliMode.X }`); obok nowa czysta funkcja dla `CliMode.Run`.
- `src/MediaStation.Core/Cli/CliArgs.cs:79,109` -- brak argumentów to `CliMode.Run`.
- `src/MediaStation.App/Platform/System/NativeMethods.txt` -- lista CsWin32 aplikacji; dodaj `DisableProcessWindowsGhosting`. `BannedSymbols.txt` go nie zakazuje.
- `src/MediaStation.App/Platform/Window/` -- miejsce portu: interfejs + seam startu (plik linkowany do testów) i osobny adapter Win32 (nie linkowany, bo `tests/MediaStation.App.Tests/NativeMethods.txt` ma własną listę).
- `tests/MediaStation.App.Tests/MediaStation.App.Tests.csproj:36-104` -- testy linkują pliki App przez `<Compile Include=... Link=...>`; dodaj link pliku seamu.
- `tests/MediaStation.Core.Tests/StartDecisionTests.cs` -- testy decyzji startu; tu testy nowej funkcji.
- `tests/MediaStation.Core.Tests/ForegroundGateTests.cs:304-319` -- `Probe_treats_unknown_foreground_as_foreign_...`, `FakeForegroundWindow`, `Create(mode, appType, managed)`; wzór testu ducha nad obcym oknem.
- `tests/MediaStation.App.Tests/InputHubOskBackTests.cs:250-271,390-417` -- `Rig` (`new InputPolicy(config, _time, Routing)` bez sondy), `Key(...)` przez `Hub.DeliverKeyboardHook`; Rig dostaje opcjonalną sondę dla polityki.
- `src/MediaStation.Core/Input/ManagedWindows.cs:7-16,111-143` -- `ForegroundWindowInfo(Hwnd, Pid)`, `IForegroundWindow`, `ManagedForegroundProbe`; tylko do odczytu.
- `tests/MediaStation.Core.Tests/OrchestratorHomeTests.cs`, `OrchestratorActionTests.cs` -- dzisiejsze komendy Home (`MinimizeWindow`, `ShowShell`); bez zmian, dowód kryterium 2 ticketu.
- `src/MediaStation.App/Platform/Window/Win32WindowApi.cs:10-14` -- `ShowWindowAsync` i `SWP_ASYNCWINDOWPOS`; tylko do odczytu.
- `_bmad-output/initiative-mediastation-mvp/deferred-work.md:307-319` -- DW-31 (CRLF).

## Tasks & Acceptance

**Execution:**
- [ ] `src/MediaStation.Core/Cli/StartDecision.cs` -- dodaj czystą funkcję (np. `DisablesWindowGhosting(args)`): `true` tylko dla `CliMode.Run`, z komentarzem AD-8/DW-31 -- decyzja w Core.
- [ ] `src/MediaStation.App/Platform/Window/WindowGhosting.cs` (nowy) -- port `IWindowGhosting` (`DisableForProcess()`) i statyczny seam (np. `WindowGhostingStartup.Run(args, ghosting, start)`): gdy funkcja z Core daje `true`, woła port, potem zawsze `start`; wyjątek portu nie zatrzymuje `start` -- testowalna kolejność bez WPF.
- [ ] `src/MediaStation.App/Platform/Window/Win32WindowGhosting.cs` (nowy) + `Platform/System/NativeMethods.txt` -- adapter na `PInvoke.DisableProcessWindowsGhosting()` -- jedyne P/Invoke tej zmiany.
- [ ] `src/MediaStation.App/App.xaml.cs` -- `OnStartup` woła seam z `e.Args`, `Win32WindowGhosting` i startem `base.OnStartup(e)` + `CompositionRoot.Start(this, e.Args)` -- wywołanie przed pierwszym oknem bez zmiany `CompositionRoot.cs`.
- [ ] `tests/MediaStation.Core.Tests/StartDecisionTests.cs` -- teoria wierszy macierzy (tryb główny, inne tryby, złe argumenty).
- [ ] `tests/MediaStation.App.Tests/WindowGhostingStartupTests.cs` (nowy) + link w `.csproj` -- fałszywy port i start zapisują kolejność: tryb główny → `[disable, start]`; inne tryby → `[start]`; port rzuca → `start` biegnie; test źródła: `App.xaml.cs` woła seam, a `CompositionRoot.Start` jest tylko wewnątrz niego.
- [ ] `tests/MediaStation.Core.Tests/ForegroundGateTests.cs` -- test regresji: duch `dwm` nad obcym oknem zostaje obcy (sonda `false`, Home z klawiatury przechodzi, Home z `remote` daje `home`).
- [ ] `tests/MediaStation.App.Tests/InputHubOskBackTests.cs` -- `Rig` z opcjonalną sondą polityki; test: foreground = shell → Home `0x24` połknięty i `home` w kolejce; foreground = duch `(900, pid dwm)` → nie połknięty, bez Action (stan sprzed poprawki, którego duch już nie tworzy nad shellem).
- [ ] `_bmad-output/initiative-mediastation-mvp/deferred-work.md` -- DW-31: `status: done 2026-11-29`, `resolution:` z commitem, linia `Update 2026-11-29 (auto)` (maszyna, droga AD-8, skutek na Windows 11 i Home z pilota sprawdza odbiór epiki na UM760; powód S10 „target not foreground (DWM ghost over the shell)” znaczy teraz, że droga zawiodła → kryterium 5, decyzja wraca do Winstona); tylko CRLF, `git diff --stat` pokazuje kilka linii.

**Acceptance Criteria:**
- Given argumenty trybu głównego, when startuje proces, then port wyłącza ducha raz i przed startem kompozycji (przed shellem, OSK i oknem błędu); test pada na kodzie przed poprawką (brak seamu i funkcji).
- Given argumenty innego trybu albo złe, when startuje proces, then port nie jest wołany, a start biegnie jak dziś.
- Given shell na wierzchu (zawieszony, bez ducha), when Home z klawiatury albo wstrzyknięcie bez `InjectionMarker` przez `DeliverKeyboardHook`, then klawisz jest połknięty i daje `home`; Home z pilota nad obcym oknem, inne klawisze nad obcym oknem i wstrzyknięcia ze znacznikiem działają jak dziś (testy istniejące zielone).
- Given Action `home` w trybie `shell` albo `app`, when Orchestrator ją obsługuje, then komendy są jak dziś (`OrchestratorHomeTests` zielone, bez zmian).
- Given `dotnet test --filter "Category!=Desktop"`, when biegnie raz, then wszystko zielone (znany flake DW-348 porównaj z `master`).

## Implementation Notes

- Dev 14.10, 2026-11-29, ran on UM760 (MEDIASTATION, F7BSI, EliteMini Series). Baza `e1bf57df` jest przodkiem HEAD (kod 0).
- `StartDecision.DisablesWindowGhosting(args)` (Core): `true` tylko dla `CliMode.Run`. Seam `WindowGhostingStartup.Run(args, ghosting, start)` i port `IWindowGhosting` w `src/MediaStation.App/Platform/Window/WindowGhosting.cs`; adapter `Win32WindowGhosting` na `PInvoke.DisableProcessWindowsGhosting()`; symbol dodany do `Platform/System/NativeMethods.txt`. `App.OnStartup` woła seam, a `base.OnStartup(e)` i `CompositionRoot.Start` są tylko w jego callbacku.
- W pliku seamu typ `Action` to `global::System.Action`: w projekcie testów `Action` znaczy `MediaStation.Core.Contracts.Action`, a przestrzeń `MediaStation.App.Platform.System` przesłania `System`.
- Testy: `StartDecisionTests` (macierz trybów), `WindowGhostingStartupTests` (nowy: kolejność, inne tryby, wyjątek portu, wyjątek startu, test źródła `App.xaml.cs`), `ForegroundGateTests` (duch `dwm` nad obcym oknem), `InputHubOskBackTests` (`Rig` z opcjonalną sondą; shell na wierzchu → `home`; duch → bez Action).
- DW-31 w rejestrze: `status: done 2026-11-29`, `resolution`, linia `Update` (CRLF zachowane, `git diff --stat`: 3 wstawienia, 1 usunięcie).
- Bez zmian: `CompositionRoot.cs`, `Orchestrator.Startup.cs`, supervisor, bramka (`InputPolicy`, `ManagedWindows`, `ManagedForegroundProbe`), `tools/check-home-s10.ps1`, architektura.

## Plan Change Log

## Review Triage Log

### 2026-11-29 — Review pass
- verdicts: 14 findings — high 0, medium 0, low 8, false 6, maybe-false 0
- findings:
  - `[low]` `[reject]` Blind 1: a port failure leaves no log trace — the plan's Design Notes decide it: the log exists only after `CompositionRoot.Start`, and `CompositionRoot.cs` is banned for this entry (14.2 runs in parallel); a deferred replay needs a change there and extra state. The UM760 acceptance sees the effect (no ghost over a hung shell).
  - `[low]` `[patch]` Blind 2: the source test compares `IndexOf` positions only and passes when the start calls sit outside the callback — test-only fix, commit `a2df024b`: the test cuts the `Run(...)` call, asserts `e.Args`, `new Win32WindowGhosting()`, `base.OnStartup(e);` and `CompositionRoot.Start(this, e.Args);` inside it, and each start call once in the whole file (comment lines skipped).
  - `[false]` `[reject]` Blind 3: `DisablesWindowGhosting` parses a second time and can drift from `Decide` — it uses the same `CliArgs.Parse` as `IsVersionRequest`; the busy-mutex case is decided in the plan's Design Notes (the process calls the API and ends with no window); the theory covers each mode.
  - `[false]` `[reject]` Blind 4: DW-31 `status: done` and the commit in `resolution` claim too much — the plan's task orders this status, the Update line says the UM760 acceptance checks the effect, and the Epic Lead merges with merge commits, so the SHA stays valid.
  - `[false]` `[reject]` Blind 5: the gate and hub ghost tests restate old behaviour and do not test the fix — decided in the plan's Design Notes: they are regression tests, green before the fix because AD-8 leaves the gate unchanged; `StartDecisionTests` and `WindowGhostingStartupTests` are the tests that fail before the fix.
  - `[low]` `[reject]` Blind 6: the port doc does not enforce "before the first window" and `catch (Exception)` is wide — any failure of an optional call must not stop the start, and a narrower list could let an unlisted exception stop the product; the order is tested through the seam and the source test.
  - `[false]` `[reject]` Blind 7: invalid arguments are said to open no shell without evidence — `CompositionRoot.Start` takes the `StartDecision.Exit` path with a log entry and `app.Shutdown`, no window (`CompositionRoot.cs:115-120`).
  - `[low]` `[reject]` Edge 1: the same as Blind 1 (a swallowed exception with no trace) — same reason.
  - `[low]` `[patch]` Edge 2: the same as Blind 2 — same fix.
  - `[low]` `[patch]` Edge 3: the real adapter could be replaced by a no-op in `App.xaml.cs` with every test green — same fix: the test now requires `new Win32WindowGhosting()` inside the seam call; the adapter implements the port by compilation.
  - `[low]` `[patch]` Gap 1: `App.OnStartup` wiring (`e.Args`, adapter, callback) is checked only by source text — same fix; a WPF `Application` cannot start without a window in a test, so the text check stays and is now strict.
  - `[low]` `[reject]` Gap other 1: the same as Blind 1 — same reason.
  - `[false]` `[reject]` Gap other 2: `Win32WindowGhosting` has no test — one P/Invoke; the CsWin32 build checks the symbol in `NativeMethods.txt`, and the source test checks that `App.OnStartup` passes it.
  - `[false]` `[reject]` Intent: the diff implements the route of decision 6 (reading A) with regression tests at the gate and hub; the live effect is not covered — the route is binding (AD-8, AD-15); the live effect is `not-applicable` (live checks off) and goes to the UM760 acceptance; criterion 4 does not apply (the plan's Design Notes).

## Design Notes

- Decision (2026-11-29 (auto), Plan 14.10, ran on UM760 (MEDIASTATION, F7BSI, EliteMini Series)): miejsce wywołania to `App.OnStartup`, nie `CompositionRoot.StartRun`: brief zakazuje zmiany `CompositionRoot.cs` (14.2 równolegle), a `OnStartup` jest przed każdym oknem. Tryb główny wybiera czysta funkcja Core z `CliArgs`, więc supervisor, kalibracja, smoke, `--version` i `--apply-version` nie wołają API. Tryb główny przy zajętym mutexie też woła (proces kończy się bez okna, skutek żaden).
- Decision (2026-11-29 (auto), Plan 14.10): bez wpisu logu: log powstaje dopiero w `CompositionRoot.Start`, a ten plik jest zablokowany. Skutek sprawdza odbiór na UM760 (brak ducha nad zawieszonym shellem).
- Decision (2026-11-29 (auto), Plan 14.10): kryterium 3 ticketu dla drogi `DisableProcessWindowsGhosting` to test portu i seamu; on pada przed poprawką. Testy bramki i huba to testy regresji, zielone też przed poprawką, bo AD-8 każe zostawić bramkę bez zmian; fałszywe źródło okien z klasą i „nie odpowiada” należy do odrzuconej drogi (duch jako okno zarządzane).
- Decision (2026-11-29 (auto), Plan 14.10): kryterium 4 ticketu nie dotyczy: `tools/check-home-s10.ps1` już dziś liczy ducha nad shellem jako porażkę (`Test-TargetForeground`, `Get-NotForegroundReason`), a shell na wierzchu z jednym `action home` jako pass; reguła oceny się nie zmienia. Kryterium 5 nie dotyczy: droga z decyzji (6) daje klawisz produktowi według AD-8; gdy odbiór na UM760 pokaże ducha, decyzja wraca do Winstona.

## Verification

**Commands:**
- `dotnet build MediaStation.slnx` -- expected: kod 0, bez ostrzeżeń jako błędów.
- `dotnet test MediaStation.slnx --filter "Category!=Desktop"` -- expected: kod 0, raz; nowe testy w `StartDecisionTests`, `WindowGhostingStartupTests`, `ForegroundGateTests`, `InputHubOskBackTests` zielone.
- `git diff --stat -- _bmad-output/initiative-mediastation-mvp/deferred-work.md` -- expected: kilka linii, nie cały plik (CRLF).

**Live (not-applicable: live checks off):**
- `tools/check-home-s10.ps1` na żywo (zawieszony shell przez `MEDIASTATION_DEBUG_HANG_UI`, Home, brak ducha i brak nowego okna przeglądarki) -- `not-applicable`, powód `live checks off`; idzie do odbioru epiki na UM760.
- Fizyczny pilot przy zawieszonym shellu na UM760 (Windows 11 build 26300, skutek `DisableProcessWindowsGhosting`) -- `not-applicable`, powód `live checks off`; odbiór epiki na UM760.

Każde polecenie dev zapisuje tu z kodem wyjścia i commitem.

**Zapis dev (2026-11-29, UM760):**
- `dotnet build MediaStation.slnx` -- kod 0 (0 błędów), commit `f50e41e7` (pierwszy przebieg) i `a2df024b` (po łatce przeglądu).
- `dotnet test MediaStation.slnx --filter "Category!=Desktop"` -- przebieg 1, commit `f50e41e7`: kod 2, 5408 testów, 5407 zielonych, 1 czerwony: `SingleInstanceTests.An_abandoned_mutex_is_taken_with_a_warning` (znany flake DW-348; `SingleInstance.cs` poza diffem). Przebieg 2, po łatce testu z przeglądu, commit `a2df024b`: kod 0, 5408 testów, 5408 zielonych (flake zielony); nowe testy w `StartDecisionTests`, `WindowGhostingStartupTests`, `ForegroundGateTests` i `InputHubOskBackTests` zielone.
- `git diff --stat -- _bmad-output/initiative-mediastation-mvp/deferred-work.md` -- kod 0: 3 wstawienia, 1 usunięcie (CRLF zachowane).
- Macierz I/O: wiersze trybu głównego, innych trybów, złych argumentów, portu rzucającego, ducha nad obcym oknem i shella bez ducha pokrywają testy z listy wyżej; wszystkie biegły.

## Auto Run Result

### Dev 14.10 (2026-11-29, ran on UM760: MEDIASTATION, F7BSI, EliteMini Series)

- Status: `built`. `followup_review_recommended: false` (patched: 0 high, 0 medium, 4 low in one group).
- Summary: `App.OnStartup` calls `WindowGhostingStartup.Run` first; in main mode (`StartDecision.DisablesWindowGhosting`) it calls `IWindowGhosting.DisableForProcess()` (`Win32WindowGhosting` → `DisableProcessWindowsGhosting`) once, before `base.OnStartup` and `CompositionRoot.Start`; a failing port never stops the start. DW-31 is `done 2026-11-29`.
- Files: `src/MediaStation.Core/Cli/StartDecision.cs` (pure decision), `src/MediaStation.App/Platform/Window/WindowGhosting.cs` (port and seam), `Win32WindowGhosting.cs` (adapter), `Platform/System/NativeMethods.txt` (symbol), `src/MediaStation.App/App.xaml.cs` (call); tests `StartDecisionTests`, `WindowGhostingStartupTests` (new), `ForegroundGateTests`, `InputHubOskBackTests`, `MediaStation.App.Tests.csproj` (link); `deferred-work.md` (DW-31, CRLF).
- Review (4 lenses, 14 findings): patches applied 4 (one group: the source test of `App.xaml.cs` made strict, `a2df024b`); deferred 0; rejected 10 with the reasons in `## Review Triage Log`.
- Verification: see `## Verification` (build 0, tests 0 on `a2df024b`). Live items: `not-applicable`, `live checks off`.
- Residual risk: the effect of `DisableProcessWindowsGhosting` on Windows 11 and Home from the physical remote over a hung shell is not observed here; the UM760 acceptance checks it. A failure of the call leaves no log entry (decided in Design Notes).

- Status: `ready-for-dev` (HALT po planowaniu, zgodnie z wywołaniem `14.10 full. Halt after planning.`). Ran on UM760 (MEDIASTATION, F7BSI, EliteMini Series), 2026-11-29.
- Baza: `git merge-base --is-ancestor e1bf57dfb447fddb8cf00abdbbc6737b37e30293 HEAD` → kod 0; gałąź `ticket/14.10-home-dziala-przy-zawieszonym-shellu-i-oknie-duchu`, drzewo czyste przed planem.
- Render skilla: `_bmad/scripts/render_skill.py` → `[WinError 5]` przy rename; powtórzony przez `tools/render-skill-retry.py` (AGENTS.md) → kod 0.
- Planowanie bez uruchomienia buildów i testów; bez subagentów.
