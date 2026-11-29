---
title: 'Home działa przy zawieszonym shellu i oknie-duchu dwm'
type: bugfix
ticket: '10'
created: '2026-11-29'
status: ready-for-dev
baseline_revision: 'e1bf57dfb447fddb8cf00abdbbc6737b37e30293'
route: full
route_source: pinned
risk: medium
review: ''
review_source: ''
lenses_ran: []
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

## Plan Change Log

## Review Triage Log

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

## Auto Run Result

- Status: `ready-for-dev` (HALT po planowaniu, zgodnie z wywołaniem `14.10 full. Halt after planning.`). Ran on UM760 (MEDIASTATION, F7BSI, EliteMini Series), 2026-11-29.
- Baza: `git merge-base --is-ancestor e1bf57dfb447fddb8cf00abdbbc6737b37e30293 HEAD` → kod 0; gałąź `ticket/14.10-home-dziala-przy-zawieszonym-shellu-i-oknie-duchu`, drzewo czyste przed planem.
- Render skilla: `_bmad/scripts/render_skill.py` → `[WinError 5]` przy rename; powtórzony przez `tools/render-skill-retry.py` (AGENTS.md) → kod 0.
- Planowanie bez uruchomienia buildów i testów; bez subagentów.
