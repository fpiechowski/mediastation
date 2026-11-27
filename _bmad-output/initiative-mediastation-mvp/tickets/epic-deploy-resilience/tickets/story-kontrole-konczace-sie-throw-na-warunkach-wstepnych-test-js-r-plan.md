---
title: 'Kontrole kończące się throw na warunkach wstępnych, test JS rejestratora klawiszy strony i stabilność testów z prawdziwym Notatnikiem'
type: 'chore'
ticket: 18
created: '2026-11-27'
status: 'built'
baseline_revision: '96335e393b0fe81e088f5d7fcf4b30345af11dd7'
route: 'full'
route_source: 'pinned'
risk: 'medium'
review: 'thorough'
review_source: 'pinned'
lenses_ran: [blind-hunter, edge-case-hunter, verification-gap, intent-alignment]
review_loop_iteration: 0
followup_review_recommended: true
context: []
warnings: [multiple-goals, oversized]
deferred: []
---

Maszyna planu: UM760 (`MEDIASTATION`, płyta `F7BSI`, model `EliteMini Series`), sprawdzone poleceniem z AGENTS.md 2026-11-27. Ticket z drzewa: `tickets.py find _bmad-output/initiative-mediastation-mvp/tickets/epic-deploy-resilience 11.18` (worktree nie ma `core.active_initiative`, więc folder jest podany jawnie).

Ryzyko `medium` (wpis: `low`): produkt się nie zmienia, ale zmiana dotyka trzech bramek scalenia: reguły `preconditions-could-not-run` w `tools/check-checks-module.ps1`, nowej kontroli scalenia w `workflow.merge_checks` i testów `ForegroundTextSinkNotepadTests`, w których porażka staje się pominięciem z powodem. Zła reguła daje fałszywą zieleń bramki.

Cztery niezależne cele w jednym wpisie (`multiple-goals`): A = DW-258, B = DW-270, C = DW-310 i DW-311, D = kontrola scalenia wszystkich `-SelfTest` (decyzja Orchestratora z 2026-11-26).

<intent-contract>

## Intent

**Problem:** (A) Pięć kontroli kończy się `throw` (kod 1, czytany jak FAIL) przy braku `MediaStation.exe`, zasobu publikacji albo `msedge.exe`, a reguła `preconditions-could-not-run` tego nie widzi. (B) Test `check-recorder.test.ts` nie sprawdza nazwy klawisza nazwanego, list `msKeyTimes` i `msKeyCodes` ani kodu 0 dla `other`. (C) Testy z prawdziwym Notatnikiem padają po 20 s, gdy inne okno (host agenta) odbierze foreground albo gdy foreground trzyma inny Notatnik. (D) Self-testy kontroli nie są w `workflow.merge_checks`, poza dwoma.

**Approach:** (A) Kod 2 i wiersz `VERDICT could not run: <powód>` w każdym z tych warunków, przypadek każdego warunku w `-SelfTest` kontroli i rozszerzona reguła. (B) Nowe przypadki tylko w pliku testu; rejestrator się nie zmienia. (C) Test ponownie przejmuje foreground przed każdym wysłaniem i ponawia tylko to, co sink upuścił; gdy foreground nie wraca, test kończy się `Assert.Skip` z powodem. (D) Jeden runner znajduje stałą regułą każdą kontrolę z `-SelfTest`, uruchamia ją w 5.1 i w pwsh 7 i mierzy czas; regułę przypina test.

## Boundaries & Constraints

**Always:**
- Zmiany tylko w `tools/`, `tests/MediaStation.App.Tests/ForegroundTextSinkNotepadTests.cs` (i jego `NativeMethods.txt`, jeśli potrzeba), `web/page/drivers/netflix/check-recorder.test.ts`, liście `merge_checks` w `_bmad/custom/fp-orchestrator.toml`, `deferred-work.md` i tym planie.
- Każdy przypadek `-SelfTest` z warunkiem wstępnym biegnie w procesie potomnym tej samej edycji, z `-MediaStation`, `-LogsDir` i `LOCALAPPDATA` w folderze tymczasowym. Kończy się przed `Wait-ForegroundLock`, więc nie uruchamia aplikacji ani Edge i nie czyta ani nie pisze `config\` użytkownika.
- Testy Notatnika piszą tylko do okna Notatnika z własnym plikiem testu. Klawisz (stuknięcie Alt) idzie tylko do okna, którego uchwyt należy do testu, nigdy do innego okna Notatnika.
- Porażka kolejności serii bez upuszczenia (`does not hold the burst in order`, DW-301) zostaje porażką.
- Runner zatrzymuje tylko procesy, które sam uruchomił.
- Komentarze, komunikaty i nazwy testów po angielsku; plan i `deferred-work.md` po polsku.

**Never:**
- Zmiany w `src/`, `web/page/` (poza plikiem testu), w rejestratorze w `tools/check-netflix-dpad/helpers.ps1` ani w poziomie logów `info`.
- Żywe przebiegi `check-browserhost-*` (DW-322) i `check-moonlight-return.ps1`; self-test z `-Elevate`.
- Ręczna lista kontrol w runnerze; zmiana innych kluczy `_bmad/custom/fp-orchestrator.toml` niż `merge_checks`; usunięcie istniejących wpisów `merge_checks`.
- Ponowne wysłanie elementu, który sink zalogował jako `foregroundTextSent` (mógł trafić do innego okna).

## I/O & Edge-Case Matrix

| Scenario | Input / State | Expected Output / Behavior | Error Handling |
|----------|--------------|---------------------------|----------------|
| A: brak exe | `-MediaStation <tmp>\missing.exe` w każdej z 5 kontroli (`check-moonlight-return` z `-StandIn`) | `VERDICT could not run: MediaStation.exe not found: ...`, kod 2 | przypadek `-SelfTest` FAIL przy kodzie ≠ 2 albo bez wiersza |
| A: brak zasobu | pusty `<tmp>\pub\MediaStation.exe`, bez `page\runtime.js`; drugi przypadek z `runtime.js`, bez `page\drivers\<Service>\manifest.json` (4 kontrole `browserhost`) | `VERDICT could not run: the publish has no <zasób> ...`, kod 2 | jw. |
| A: brak Edge | pełna fałszywa publikacja, `-EdgeRoots <tmp>\none` (`check-browserhost-errors`) | `VERDICT could not run: msedge.exe not found`, kod 2, przed blokadą | jw. |
| A: brak Moonlight / Sunshine | `LOCALAPPDATA=<tmp>`, `settings.json` z `moonlightExe` nieistniejącym; potem istniejący pusty plik i `-MoonlightHost 127.0.0.1 -SunshinePort <zamknięty>` | dzisiejsze wiersze `could not run`, kod 2 (przypięte) | jw. |
| C: kradzież przed wysłaniem | opt-in `MEDIASTATION_NOTEPAD_DISTURB=1` przenosi foreground na własne okno testu po przejęciu | sink upuszcza (`foregroundMismatch`), test przejmuje ponownie, wysyła raz jeszcze, przechodzi | ≤ 3 próby, potem `Assert.Skip` z powodem DW-310 |
| C: foreground nie wraca | host trzyma foreground po 3 próbach albo `Take` nie powiodło się | `Assert.Skip("inconclusive: ... (DW-310)")` z `Diagnose`, nie porażka po 20 s | – |
| C: obcy Notatnik trzyma foreground | okno Notatnika bez uchwytu testu | bez klawisza; minimalizacja i przywrócenie celu; potem `Assert.Skip(... DW-311)` | – |
| C: wysłane, nie doszło | `foregroundTextSent`, znaku brak w kontrolce | Notatnik nie jest foreground: `Assert.Skip` (`foregroundLostAfterSend`); jest foreground: porażka | – |
| D: wykrywanie | `tools/check-*.ps1` z `[switch]$SelfTest` w bloku `param` skryptu | na liście; `SelfTest` tylko w komentarzu, `[switch]$SelfTestOnly`, plik poza `check-*` albo w podfolderze: nie | – |
| D: przebieg | każda kontrola z listy, w `powershell.exe` i `pwsh.exe` | wiersz `PASS` albo `FAIL` z nazwą kontroli, edycją (5.1 albo 7) i czasem w s; suma czasu; kod 0 tylko gdy wszystkie 0 | brak `pwsh.exe`, pusta lista, przekroczony limit: kod 1 |

</intent-contract>

## Code Map

- `tools/check-browserhost-errors.ps1` -- `throw` l. 332 (exe), 333–335 (pętla zasobów), 350–355 (Edge z trzech korzeni, po blokadzie 338 i sprawdzeniu „already running”/portu); nagłówek kodów l. 28; strażnik l. 102 (`Refusing to use profile`) zostaje. Brak `-SelfTest`.
- `tools/check-browserhost-reconnect.ps1` -- l. 137 i 138–140; blokada 143; nagłówek l. 22.
- `tools/check-browserhost-restart.ps1` -- l. 351 i 352–354; blokada 357; nagłówek l. 37; strażnik l. 118 zostaje.
- `tools/check-browserhost-tracer.ps1` -- l. 124 i 125–127; l. 128–131 czytają `runtime.js` przed blokadą (przypadki muszą zatrzymać się wcześniej); nagłówek l. 23.
- `tools/check-moonlight-return.ps1` -- jedyny `throw` l. 677 (exe, po bloku Moonlight 670–675, przed blokadą 681); `-SelfTest` 310–453 (helper `Expect`, kończy `exit 0|1`); `-StandIn` pomija Moonlight/Sunshine; `configDir` = `%LOCALAPPDATA%\MediaStation\config` (645). Moonlight i Sunshine już mają kod 2 (wpis DW-258 jest tu nieaktualny).
- Wzór do skopiowania: `tools/check-browserhost-adopt.ps1` 955–965 (preflight przed blokadą: exe, pętla zasobów `the publish has no $asset next to MediaStation.exe`, Edge `msedge.exe not found`) i `Invoke-SelfTest` 735–951 (`Assert-Case`, `FAILED: n case(s)`/`All self-test cases passed.`).
- Wzór procesu potomnego: `tools/check-checks-module.ps1` 474–490 (`home-s10-inject-refusal`: `& (Get-Process -Id $PID).Path -NoProfile -ExecutionPolicy Bypass -File ...`, `LOCALAPPDATA` tymczasowe przywracane w `finally`, asercja `$LASTEXITCODE -eq 2` i wiersza).
- `tools/check-checks-module.ps1` -- reguła 426–458 (`$preconditionScripts`, `Get-PreconditionThrows`: tylko `if` najwyższego poziomu po pierwszym `Wait-ForegroundLock`, regex warunku l. 443), sondy 459–472 (sonda l. 464 `Test-Path ... throw` = 0 musi zmienić się na 1); `Report` 94–98; `Get-ToolScripts` 128–132 skanuje `tools\*.ps1` (obejmie nowy runner); nagłówek opisuje reguły.
- `tools/run-check-selftests.ps1` (11.17) -- runner skryptów testu jednej kontroli; zostaje bez zmian. Wzór `$ErrorActionPreference = 'Continue'` dla stderr dziecka w 5.1.
- Kontrole z `-SelfTest` dziś (19): `check-audio-tiles`, `-browserhost-adopt`, `-browserhost-cdp-reset` (bez `-Elevate`: tylko własne gniazdo loopback, bez UAC), `-browserhost-e2e`, `-foreground-report`, `-home-s10`, `-hotfix-driver`, `-install`, `-moonlight-host`, `-moonlight-return`, `-netflix-dpad` (> 10 min w 11.17), `-netflix-pause` (node), `-netflix-preflight` (`Read-Host` tylko poza `-SelfTest`), `-osk-netflix`, `-release-package`, `-shell-long-title`, `-smoke`, `-supervise`, `-update`. Po zmianie dojdą 4 kontrole `browserhost` z A. Poza regułą (nie `check-*`): `bug23-monitor`, `inject-power`, `pause-measure`, `probe-moonlight-quit`, `spike-3-11`.
- `tools/check-netflix-dpad/helpers.ps1` l. 266 -- rejestrator (tylko czytany przez test): nazwa = nawigacja (`' '`→`Space`) albo `e.key` dłuższy niż 1 znak, z wielką literą ASCII na początku, tylko `[A-Za-z0-9]`, nie `Dead`/`Process`/`Compose`; inaczej `other`. `msKeyTimes` = `Date.now()`, `msKeyCodes` = `n==='other'?0:(Number(e.keyCode)||0)`, trzy listy przesuwane razem powyżej 500; `Shift`/`Alt` poza listami. `Get-PageFacts` l. 271: `keys`/`keyTimes`/`keyCodes` = `slice(-msKeydown)`, `[]` przy liczniku 0.
- `web/page/drivers/netflix/check-recorder.test.ts` (134 l.) -- `expressionOf`, `evaluate`, `facts()`, `recorder()`, `press(target, key, init)`; typy `Facts` (35–40) i `recorder()` bez `keyTimes`/`keyCodes`/`msKeyTimes`/`msKeyCodes` (do rozszerzenia). jsdom przyjmuje `keyCode` w `KeyboardEventInit`. Każde `beforeEach` dokłada słuchacz `keydown`.
- `tests/MediaStation.App.Tests/ForegroundTextSinkNotepadTests.cs` (1459 l., xUnit v3 4.0.2, `Assert.Skip` dostępne) -- `Timeout` 20 s (l. 50); testy 56 (`Polish_letters_...`), 117 (surogat), 144 (seria; `Burst` 207, komunikat DW-310 l. 165, kolejność l. 168), 440 (bramka; asercje 452–453), 480 i 549 (obce okno WPF, `Take(foreignHwnd)` 509, 580); `Step` 777–784; `NotepadWindow.Open` 1021 (`Take` 1059, komunikat 1060), `_window` = uchwyt własny; `ForegroundHelper.Take` 1330, `ShouldTapAlt` 1378, `IsNotepadProcess` 1383 (tylko nazwa procesu: źródło DW-311), `TapAlt` 1409, `Diagnose` 1425; pomiar opt-in 232–437 (`MEDIASTATION_DW301_RUNS`, `ClassifyBurst` 297). Proces Notatnika może mieć okna osoby: rozpoznanie własnego okna tylko po uchwycie (`GetAncestor(GA_ROOT)` foreground = `_window`).
- `src/MediaStation.App/Platform/Input/ForegroundTextSink.cs`, `Win32ForegroundTarget.cs` -- tylko do odczytu: sink sprawdza `IsForeground(hwnd)` przed każdym `SendInput`, upuszczenie loguje `warn textInsertDropped {reason}`.
- `_bmad/custom/fp-orchestrator.toml` -- `merge_checks` l. 7–13; reszta pliku bez zmian.
- `_bmad-output/initiative-mediastation-mvp/deferred-work.md` -- DW-258 (2726), DW-270 (2853), DW-310 (3295), DW-311 (3305); wolne numery od DW-344.

## Tasks & Acceptance

**Execution:**
- [x] `tools/check-browserhost-errors.ps1`, `-reconnect.ps1`, `-restart.ps1`, `-tracer.ps1` -- zamienić `throw` exe i zasobów na `Write-Host "VERDICT could not run: <powód>"; exit 2` (brzmienie jak w `adopt`). W `errors` przenieść wyszukanie Edge przed `Wait-ForegroundLock`, z wewnętrznym parametrem `[string[]]$EdgeRoots` (domyślnie trzy dzisiejsze korzenie), i dać mu ten sam kod 2. Dodać `[switch]$SelfTest` (w `param`, `.PARAMETER`, `.EXAMPLE`): wywołanie przed preflightem, które uruchamia ten skrypt jako dziecko tej edycji dla każdego wiersza macierzy A, sprawdza kod 2 i wiersz `VERDICT could not run:` z powodem, drukuje `PASS <case>`/`FAIL <case>` i kończy `exit 0|1`. Poprawić w nagłówku zdanie o kodach wyjścia. -- DW-258.
- [x] `tools/check-moonlight-return.ps1` -- `throw` l. 677 na kod 2 z tym samym brzmieniem; w istniejącym `-SelfTest` dodać przypadki potomne: brak exe (`-StandIn`), brak Moonlight, brak Sunshine (macierz A). -- DW-258.
- [x] `tools/check-checks-module.ps1` -- rozszerzyć `preconditions-could-not-run`: dla warunków z `Test-Path|edgeExe|msedge|MoonlightExe|Test-TcpPort` sprawdzać każdy `if` najwyższego poziomu w całym skrypcie (także przed blokadą i w `foreach`), dla dzisiejszych warunków procesu/profilu/portu zostawić zakres „po blokadzie”. Sonda l. 464 = 1; nowe sondy z macierzy A (exe, pętla zasobów, `$null -eq $edgeExe`, `Test-TcpPort`) = 1; `if (Test-Path $b) { Move-Item ... }` i `if (-not (Test-Path x)) { Write-Host 'VERDICT could not run: x'; exit 2 }` = 0. Jeśli reguła zgłosi `check-audio-tiles.ps1`, poprawić tam warunek na kod 2 i zapisać to w Implementation Notes. Uzupełnić opis reguły w nagłówku. -- DW-258.
- [x] `tools/run-all-check-selftests.ps1` (nowy) -- parametry `-ToolsDir` (domyślnie `$PSScriptRoot`), `-List`, `-TimeoutMinutes` (30). Wykrywanie: pliki `check-*.ps1` w `-ToolsDir` (bez podfolderów), których `ScriptBlockAst.ParamBlock` ma parametr `SelfTest` typu `switch` (`Parser::ParseFile`), w porządku nazw. `-List` drukuje nazwy i kończy `exit 0`. Przebieg: każda kontrola `-NoProfile -NonInteractive -ExecutionPolicy Bypass -File <check> -SelfTest` w `powershell.exe` i w `pwsh.exe` (z `PATH`), kolejno, każde dziecko z limitem czasu (po nim zatrzymanie drzewa własnego dziecka i FAIL). Wynik: wiersz `PASS|FAIL <check> [5.1|7] <s> s` na przebieg, przy FAIL ostatnie 20 wierszy wyjścia, na końcu `SELFTESTS PASS|FAIL: <n> checks x 2 editions, <total> s` i trzy najwolniejsze. Kod 0 tylko gdy każdy przebieg ma kod 0; kod 1 przy porażce, braku `pwsh.exe` albo pustej liście. -- D.
- [x] `tools/check-checks-module.ps1` (przypadek `selftest-runner-discovery`) -- w folderze tymczasowym pliki: `check-a.ps1` (`param([switch]$SelfTest)`, przy `-SelfTest` `exit 0`), `check-b.ps1` (`SelfTest` tylko w komentarzu), `check-c.ps1` (`[switch]$SelfTestOnly`), `check-e.ps1` (`param([string]$X = 'y', [switch] $SelfTest)`), `other-d.ps1` i `sub\check-f.ps1` z `[switch]$SelfTest`, `check-g.ps1` (`[switch]$SelfTest`, przy nim `exit 1`). Asercje: `-List` = `check-a`, `check-e`, `check-g`; przebieg folderu kończy się kodem 1 z `FAIL check-g`; folder bez `check-g` daje kod 0; folder bez kontroli daje kod 1. Na prawdziwym `tools/`: `-List` zawiera `check-smoke.ps1`, `check-netflix-dpad.ps1` i `check-browserhost-errors.ps1`, a nie zawiera `check-dpad-verdict.ps1` ani `pause-measure.ps1`. -- przypina regułę D.
- [x] `web/page/drivers/netflix/check-recorder.test.ts` -- rozszerzyć typy i dodać przypadki: `AudioVolumeUp` (175), `F5` (116), `Unidentified` (nazwa, kod z `keyCode`); `q` z `keyCode: 81`, `ą`, `1`, `Dead`, `Process`, `ch` → `other` i kod 0; `Ch` → `Ch` (luka znana, komentarz z DW-270); `msKeyTimes` z `vi.spyOn(Date, 'now')`; po 501 klawiszach trzy listy po 500 bez pierwszego klawisza, `msKeydown` 501, `keys`/`keyTimes`/`keyCodes` w faktach po 500; po `msKeydown = 0` i dwóch klawiszach `keyTimes`/`keyCodes` mają po 2. Przywrócić `Date.now` w `afterEach`. -- DW-270.
- [x] `tests/MediaStation.App.Tests/ForegroundTextSinkNotepadTests.cs` -- (1) `Take` zwraca wynik z przyczyną (`Taken`, `HeldByOtherNotepad`, `NotTaken` z `Diagnose`) i przyjmuje uchwyty okien testu; Alt tylko gdy foreground nie jest oknem Notatnika albo jest oknem testu; przy obcym oknie Notatnika jedna minimalizacja i przywrócenie celu (`ShowWindowAsync`), bez klawisza. (2) Każde nieudane `Take` (w `Open`, w testach obcego okna, przed wysłaniem) daje `Assert.Skip` z powodem i DW-310 albo DW-311. (3) `Step`, `Burst` i test bramki: przed wysłaniem albo asercją ponowne `Take`; element upuszczony przez sink (`foregroundMismatch`) ponowić po ponownym `Take`, do 3 prób (seria: przywrócić stan bazowy i powtórzyć całą serię); po 3 próbach `Assert.Skip`. Wysłany element bez skutku: `Assert.Skip` tylko gdy Notatnik nie jest foreground, inaczej porażka. Asercje logu liczą jeden `foregroundTextSent` na element i pomijają upuszczenia ponowionych prób. (4) Opt-in `MEDIASTATION_NOTEPAD_DISTURB=1`: w stałych punktach (drugi `Step` testów 56 i 117, pierwsza próba serii 144, między `Take` a asercją testu 440) test kładzie na foreground własne okno WPF (helper testu obcego okna) i w tym trybie wymaga co najmniej jednego `textInsertDropped foregroundMismatch` w logu. -- DW-310, DW-311.
- [x] `_bmad/custom/fp-orchestrator.toml` -- dopisać do `merge_checks` jeden wpis: „When the branch changes anything under tools/: `powershell -NoProfile -ExecutionPolicy Bypass -File tools/run-all-check-selftests.ps1`, exit 0. It runs the `-SelfTest` of every tools/check-*.ps1 whose param block declares `[switch]$SelfTest`, in Windows PowerShell 5.1 and in pwsh 7 ” i na końcu zdanie z czasem pomiaru D w minutach, w postaci `(about 25 min on UM760, ticket 11.18)` z liczbą z pomiaru. Reszta pliku bez zmian. -- D.
- [x] `_bmad-output/initiative-mediastation-mvp/deferred-work.md` -- DW-258, DW-270, DW-310, DW-311: `status: done 2026-11-27`, `resolution:` z dowodem. W DW-258 zapisać, że Moonlight i Sunshine miały kod 2 już przed tą budową. W DW-270 zapisać, że listy dozwolonych nazw nie wprowadzono (decyzja 3). Nowy wpis DW tylko dla luki znalezionej w budowie (od DW-344).

**Acceptance Criteria:**
- Given czyste drzewo, when uruchamiam `-SelfTest` każdej z pięciu kontroli DW-258 w 5.1 i pwsh 7, then każdy kończy się kodem 0 i drukuje `PASS` dla każdego wiersza A macierzy tej kontroli, a `powershell -NoProfile -ExecutionPolicy Bypass -File tools/check-browserhost-tracer.ps1 -MediaStation C:\nonexistent\MediaStation.exe` drukuje `VERDICT could not run: MediaStation.exe not found` i kończy się kodem 2.
- Given jeden z `throw` DW-258 tymczasowo przywrócony, when uruchamiam `check-checks-module.ps1`, then wiersz `FAIL preconditions-could-not-run` wskazuje plik i linię, a po cofnięciu zmiany kod jest 0 w obu edycjach.
- Given `web/` po `npm ci` i `npm run contracts`, when uruchamiam `npm test` i `npm run typecheck`, then oba kończą się kodem 0, a przypadki DW-270 są w wyniku; po tymczasowym usunięciu `n==='other'?0:` w `tools/check-netflix-dpad/helpers.ps1` przypadek kodu `q` pada (zmiana cofnięta, `git diff` tego pliku pusty).
- Given pulpit z Nimbalystem, when trzy razy z rzędu uruchamiam `dotnet test tests/MediaStation.App.Tests --filter "FullyQualifiedName~ForegroundTextSinkNotepadTests"` i trzy razy to samo z `$env:MEDIASTATION_NOTEPAD_DISTURB = '1'`, then każdy przebieg ma kod 0, a każdy test kończy się zaliczeniem albo pominięciem z powodem z DW-310/DW-311; w żadnym nie ma porażki po 20 s; w trybie zakłóceń testy 56, 117, 144 i 440 przechodzą.
- Given drzewo po zmianie, when uruchamiam `powershell -NoProfile -ExecutionPolicy Bypass -File tools/run-all-check-selftests.ps1`, then wynik ma 2 przebiegi na każdą kontrolę z `-List` (co najmniej 23 kontrole, czyli 46 przebiegów), wszystkie `PASS`, sumę czasu, kod 0; to samo z `pwsh`.

## Implementation Notes

Dev 11.18, 2026-11-27 (auto), ran on UM760 (MEDIASTATION, F7BSI, EliteMini Series), Windows 11 Pro. Sesja wykonała plan w całości; dev nie uruchamiał żywych kontroli poza `-SelfTest`.

Pliki: `tools/check-browserhost-errors.ps1`, `-reconnect.ps1`, `-restart.ps1`, `-tracer.ps1` (kod 2 i wiersz `VERDICT could not run: <powód>` zamiast `throw`; `[switch]$SelfTest` z przypadkami procesu potomnego; w `errors` wyszukanie Edge przed blokadą i parametr `-EdgeRoots`), `tools/check-moonlight-return.ps1` (jedyny `throw` → kod 2; trzy przypadki potomne w `-SelfTest`), `tools/check-checks-module.ps1` (reguła `preconditions-could-not-run` rozszerzona o warunki plików, nowe sondy, przypadki `selftest-runner-*`), `tools/run-all-check-selftests.ps1` (nowy), `web/page/drivers/netflix/check-recorder.test.ts` (7 przypadków DW-270), `tests/MediaStation.App.Tests/ForegroundTextSinkNotepadTests.cs` (DW-310/DW-311), `_bmad/custom/fp-orchestrator.toml` (jeden wpis `merge_checks`), `deferred-work.md`.

Decyzje i odstępstwa od planu (2026-11-27 (auto), Dev 11.18):
1. Przypadki `-SelfTest` czterech kontroli `browserhost` są w skrypcie jako wewnętrzna funkcja `Invoke-SelfTest`, skopiowana do każdego (nie w module `MediaStation.Checks.psm1`): test `import` w `check-checks-module.ps1` przypina listę eksportów modułu, a wspólny skrypt dałby kolejny plik `tools/*.ps1` pod regułami skanu. Cztery kopie różnią się tylko nazwą i przypadkiem Edge.
2. Reguła `preconditions-could-not-run`: warunki plików (`Test-Path|edgeExe|msedge|MoonlightExe|Test-TcpPort`) są sądzone w całym skrypcie (także przed blokadą), warunki procesu, profilu i portu nadal tylko po pierwszym `Wait-ForegroundLock`. `check-audio-tiles.ps1` nie został zgłoszony, więc nie zmieniałem go. Dzisiejsza sonda `if (-not (Test-Path x)) { throw }` po blokadzie zmieniła oczekiwanie z 0 na 1, jak plan zakładał.
3. Runner uruchamia dzieci z `PSModulePath` z wartości Machine i User (jak `Set-ChecksPSModulePath`, DW-182). Bez tego przebieg z hosta pwsh 7 padał w 5.1 na `Import-PowerShellDataFile` w `check-run-entries.ps1` (dwa przebiegi: `check-netflix-dpad` i `check-osk-netflix` w 5.1), czego przebieg z hosta 5.1 nie pokazał. Przebieg z hosta pwsh po poprawce: 0 błędów.
4. Test 117 (`A_surrogate_pair_...`) ma jeden `Step`, nie dwa: opt-in zakłóca ten jeden (plan mówił „drugi `Step` testów 56 i 117”). W teście 56 zakłócany jest drugi klucz.
5. W trybie zakłóceń test 440 (bramka) nie ma `Log`: zamiast `textInsertDropped` wymaga, żeby okno zakłócające rzeczywiście odebrało foreground Notatnikowi (`!IsForeground(top)`) przed ponownym `EnsureForeground`.
6. `SkipWithoutDesktop` czeka do 3 s na foreground różny od zera, zanim uzna sesję za zablokowaną (zmiana poza planem, w duchu DW-310): przy kolejnych `dotnet test` foreground bywa na chwilę zerowy, co dawało 1–2 zbędne pominięcia.
7. Dodane testy bez pulpitu: `A_take_that_did_not_reach_the_foreground_is_inconclusive_with_the_reason_of_the_holder` (dwa przypadki) i `A_take_that_reached_the_foreground_asks_nothing_of_the_test`, na czystej funkcji `InconclusiveReason`. Pokrywają wiersze C macierzy: obcy Notatnik (DW-311) i foreground, który nie wraca (DW-310), w części, którą da się sprawdzić bez pulpitu.
8. Nowa luka: `SuperviseStartInfoTests.Kill_ends_the_process_of_the_child_...` padła raz w pełnym `dotnet test` (wyścig: pierwszy potomek `cmd.exe` to `conhost.exe`, który kończy się razem z powłoką), przeszła 3 z 3 osobno. To DW-344; nie jest to zmiana tego wpisu.

Pomiar D (runner na UM760, wszystkie wiersze PASS): host 5.1 → `SELFTESTS PASS: 23 checks x 2 editions, 418.4 s`, host pwsh 7 → `400.9 s` (po poprawce PSModulePath). Najwolniejsze: `check-netflix-dpad` 139.1 s (5.1) i 136.8 s (7), `check-osk-netflix` 22.7 s (5.1). Jeden pełny przebieg obu edycji trwa około 7 minut; wpis `merge_checks` mówi „about 7 min on UM760”. (11.17 podało „> 10 min” dla pojedynczego `check-netflix-dpad -SelfTest`; tu to 2,3 min na edycję.)

Dowody czerwieni (cofnięte): (a) `throw` przywrócony w `check-browserhost-tracer.ps1` → `FAIL preconditions-could-not-run: throw instead of could not run: check-browserhost-tracer.ps1:173`; po cofnięciu `check-checks-module.ps1` kod 0 w obu edycjach; (b) usunięte `n==='other'?0:` w `tools/check-netflix-dpad/helpers.ps1` → 3 przypadki `check-recorder.test.ts` padają (kod 0 dla `other`, czasy i kody, zerowanie licznika); `git diff` tego pliku pusty; (c) `check-g.ps1` z `exit 1` w folderze fixture → runner kod 1 i wiersze `FAIL check-g [5.1]` i `[7]` (przypadek `selftest-runner-failing-check`).

Pulpit: w trakcie sesji foreground bywał pusty (`GetForegroundWindow` = 0, bez `LogonUI`: pulpit zablokowany albo bez aktywnego okna), a wtedy testy z Notatnikiem pomijają się z powodem „There is no window in the foreground”. Przebiegi, w których pulpit był dostępny: `ForegroundTextSinkNotepadTests` bez zakłóceń 26 zaliczonych + 1 pominięty (opt-in DW-301), dwa razy; z `MEDIASTATION_NOTEPAD_DISTURB=1` 26 zaliczonych + 1 pominięty, raz. Trzy przebiegi z zakłóceniami z rzędu i dowód okna zakłócającego (`seen` obserwatora tytułu okna) zostają dla etapu E2E.

## Plan Change Log

## Review Triage Log

### 2026-11-27 — Review pass
- verdicts: 30 rows — high 0, medium 4, low 22, false 4, maybe-false 0 (29 findings reported by the lenses: blind-hunter 12, edge-case-hunter 9, verification-gap 3, intent-alignment 5; a row that names two lenses covers one root cause, and the blind-hunter bullets with several claims are split into rows; routes: 11 patch rows, 19 reject rows, 0 defer, 0 bad_plan, 0 intent_gap)
- findings:
  - `[low]` `[patch]` (blind-hunter 1, verification-gap 2) komentarz i dokumentacja `ShouldTapAlt` mówią „nigdy do żadnego Notatnika”, a od 11.18 Alt może iść do własnego okna Notatnika testu — poprawiono komentarz przy stuknięciu i opis `ShouldTapAlt` (teoria `The_alt_tap_...` testuje czystą funkcję i zostaje; wiązanie `IsOwnWindow` jest przeglądane, nie testowane)
  - `[low]` `[reject]` (blind-hunter 2) po 3 upuszczeniach `Assert.Skip` mógłby ukryć regresję sinka (zły uchwyt celu) — sink ma własne testy jednostkowe w `MediaStation.Core.Tests`, a plan (DW-310) wprost wybiera pominięcie z powodem; ochrona przed skipem po trzech próbach z Notatnikiem w foreground dodałaby gałąź bez dowodu, że ją ktoś spotka
  - `[low]` `[reject]` (blind-hunter 3, verification-gap 3) ścieżki ponowienia i zakłócenia biegną tylko z `MEDIASTATION_NOTEPAD_DISTURB=1`; zmienna nie jest w `merge_checks` — to założenie planu (opt-in, deterministyczny dowód na E2E), opisane w dokumentacji `DisturbMode` i w planie; `IsOwnWindow` bez testu to funkcja Win32 na prawdziwym oknie
  - `[low]` `[reject]` (blind-hunter 4a) `ParseFile` w `Get-SelfTestChecks` pomija błędy składni, więc kontrola z błędem znika z listy — te same pliki parsuje reguła „parse without errors” `check-checks-module.ps1`, która jest w tym samym wpisie `merge_checks`
  - `[low]` `[patch]` (blind-hunter 4b, edge-case-hunter 6) typ `[System.Management.Automation.SwitchParameter]$SelfTest` nie jest rozpoznany — dodano porównanie `TypeName.FullName` w runnerze
  - `[low]` `[reject]` (blind-hunter 4c) kontrola, która straci parametr `SelfTest`, zniknie z listy — pięć nazw przypina przypadek `selftest-runner-real-tools`; lista „ma mieć” każdej kontroli byłaby ręczną listą, której plan zabrania
  - `[low]` `[reject]` (blind-hunter 5) self-test, który wyszedł 0 po pominięciu przypadku (np. `check-netflix-pause` bez node), jest PASS w runnerze — decyzja 2 planu: ten wpis `merge_checks` (DW-217) zostaje osobno
  - `[low]` `[reject]` (blind-hunter 6) cztery kopie `Invoke-SelfTest` w skryptach `browserhost` — Implementation Notes 1: eksporty modułu są przypięte testem `import`, wspólny plik dodałby kolejny skrypt pod regułami skanu
  - `[low]` `[reject]` (blind-hunter 7) tylko `check-browserhost-errors` ma przypadek `msedge.exe`, a starsze wyjścia 2 (MediaStation działa, port) nie mają przypadków — macierz A planu wymienia te przypadki wprost, a trzy pozostałe kontrole nie szukają Edge
  - `[medium]` `[patch]` (blind-hunter 8, edge-case-hunter 3) wyjątek przy tworzeniu okna na wątku `ForegroundThief` kończy testhost, albo `Start` czeka 20 s — `Run` łapie wyjątek, zapisuje go jako powód `NotTaken` i zawsze ustawia `_ready`
  - `[low]` `[reject]` (blind-hunter 9) test przypina `Ch` → `Ch` jako znaną lukę zamiast `it.fails` — plan 11.18 i DW-270 wymagają tego wprost („luka znana, komentarz z DW-270”), a decyzja 3 odrzuca listę dozwolonych nazw
  - `[false]` `[reject]` (blind-hunter 10) zmiana testu rejestratora jest niezwiązana — jest zadaniem B planu (DW-270); słuchacze `window` z poprzednich przypadków już istnieją w pliku, a testy czasu ustawiają zegar przed każdym klawiszem, więc kolejność przypadków nie zmienia wyniku
  - `[low]` `[patch]` (blind-hunter 11a) zdanie wpisu `merge_checks` („also with pwsh”, „both editions”) da się czytać jako 7 albo 14 minut — przepisano: dwa uruchomienia skryptu, każde obejmuje obie edycje, jedno trwa około 7 minut
  - `[low]` `[reject]` (blind-hunter 11b, 11c, 11d) wpis dubluje starsze wpisy `check-netflix-pause` i `check-home-s10`; limit 30 min × przebiegi; kodowanie ANSI w wyciągu FAIL — dublowanie jest decyzją 2 planu, limit ma przypadek `selftest-runner-timeout` i dotyczy hanga, a kodowanie psuje tylko ostatnie 20 wierszy wyjścia przy FAIL
  - `[low]` `[patch]` (blind-hunter 12a) `ForegroundHelper.Take(HWND, Action)` został bez wywołań — usunięto
  - `[low]` `[reject]` (blind-hunter 12b, 12c, 12d) `SkipWithoutDesktop` czeka do 3 s w zablokowanej sesji; `RestoreBaseline` bierze foreground w każdej iteracji; `return []` po `Assert.Skip` — 3 s × 8 testów tylko w sesji zablokowanej; pętla `RestoreBaseline` kończy się teraz przy pierwszym nieudanym `Retake` (łączy się z wierszem edge-case 2); `return []` jest potrzebny kompilatorowi (`Assert.Skip` nie jest oznaczony jako niewracający)
  - `[medium]` `[patch]` (edge-case-hunter 1) po częściowo upuszczonej serii `RestoreBaseline` czytał tekst, zanim wysłane klawisze dotarły do kontrolki, i zostawiał znaki, więc ponowna seria dawała fałszywą porażkę kolejności (DW-301) — `RestoreBaseline` czeka najpierw, aż długość tekstu przestanie się zmieniać przez 400 ms (`SettleText`, najwyżej 3 s)
  - `[low]` `[patch]` (edge-case-hunter 2) `RestoreBaseline` ignorował wynik `Retake`, a każde nieudane kasowanie czekało 3 s — przy nieudanym `Retake` kończy bez wysyłania
  - `[medium]` `[patch]` (edge-case-hunter 3) — zob. wiersz blind-hunter 8 (ta sama przyczyna: wyjątek wątku `ForegroundThief`)
  - `[low]` `[patch]` (edge-case-hunter 4) upuszczenie z innego powodu niż foreground, gdy Notatnik nie jest już foreground, kończyło się `Assert.Skip` i ukrywało błąd sinka — `Step` robi `Assert.False` na każdym `textInsertDropped` przed sprawdzeniem foreground
  - `[low]` `[patch]` (edge-case-hunter 5) `Get-Command pwsh.exe` przy kilku plikach na PATH daje tablicę, `.Source` jest tablicą i `Start-Process` pada — runner bierze pierwszy wynik typu Application
  - `[low]` `[reject]` (edge-case-hunter 7) `RunBurst` wysyła ponownie także elementy już zalogowane jako `foregroundTextSent` — plan (zadanie 3: „przywrócić stan bazowy i powtórzyć całą serię”) wybiera to wprost; element wysłany z foreground sprawdzonym przez sink trafił do okna testu, a stan bazowy jest przywracany przed powtórzeniem
  - `[low]` `[reject]` (edge-case-hunter 8) Alt może trafiać częściej do innych aplikacji (host agenta), bo `Retake` biegnie przed każdym wysłaniem — Alt jest stukany dopiero od drugiej próby jednego `Take`, najwyżej 3 razy; zachowanie z DW-301 bez zmiany zasady, a częstość zależy od utraty foreground
  - `[false]` `[reject]` (edge-case-hunter 9) kod rodzica przed wywołaniem `-SelfTest` czyta lub pisze w prawdziwym `LOCALAPPDATA` — przed wywołaniem są tylko import modułu, `Add-Type`, ustalenie ścieżek i `Set-CheckContext`, które nic nie zapisują; zapis pliku jest dopiero po preflight
  - `[medium]` `[patch]` (verification-gap 1) ścieżka limitu czasu runnera (`Stop-OwnTree`, wiersz `timed out`) nie ma testu — `-TimeoutMinutes` przyjmuje ułamek (`[double]`, od 0,01), a przypadek `selftest-runner-timeout` uruchamia runner na kontroli, której self-test śpi 120 s: kod 1, wiersze `FAIL check-hang [5.1]` i `[7]`, `timed out after`, brak procesu zawieszonej kontroli i żywy proces postronny testu
  - `[low]` `[reject]` (intent-alignment 1) opis: `-EdgeRoots` jest parametrem produkcyjnym dodanym dla testu, a `check-audio-tiles.ps1` jest w regule, nie w diffie — plan wymienia `-EdgeRoots` (decyzja 5) i `check-audio-tiles` tylko „jeśli reguła zgłosi”; reguła go nie zgłosiła
  - `[false]` `[reject]` (intent-alignment 2) opis: test DW-270 czyta rejestrator z `helpers.ps1` jak istniejące testy — zgodne z intencją, bez rozbieżności
  - `[low]` `[reject]` (intent-alignment 3) opis: bez zakłóceń ścieżka ponowienia nie biegnie, a `Verify` dopuszcza zaliczenie albo pominięcie — „niepewny z powodem” jest w `Verify` wprost; deterministyczny dowód daje `MEDIASTATION_NOTEPAD_DISTURB=1`
  - `[low]` `[reject]` (intent-alignment 4) opis: gałąź minimalizacji i przywrócenia (DW-311) nie ma testu automatycznego — wymaga okna Notatnika osoby; plan zapisuje ją jako „nie wystąpiła na żywo”, a powód pominięcia ma test jednostkowy
  - `[false]` `[reject]` (intent-alignment 5) opis: zakres „każdej kontroli” obejmuje tylko `check-*.ps1` z `[switch]$SelfTest` — zgodne z decyzją 1 planu (narzędzia spoza `check-*` są poza regułą, test przypina `pause-measure` jako niewymieniony)

## Design Notes

Decyzje (2026-11-27 (auto), Plan 11.18, ran on UM760):
1. Reguła wykrywania D: tylko `tools/check-*.ps1` najwyższego poziomu z parametrem `[switch]$SelfTest` w bloku `param` skryptu (AST, nie tekst). Skrypty spoza `check-*` z `-SelfTest` to narzędzia, nie kontrole. `check-browserhost-cdp-reset.ps1` biegnie bez `-Elevate` (bez UAC). Self-testy biegną kolejno, nie równolegle: pliki tymczasowe niektórych z nich mogą mieć stałe nazwy.
2. Wyzwalacz nowej kontroli scalenia: zmiana czegokolwiek w `tools/`. Self-testy sprawdzają tylko kod i fixtures z `tools/`, a pełny przebieg trwa długo (`check-netflix-dpad` > 10 min na edycję w 11.17). Istniejące wpisy `merge_checks` zostają, także wpis `check-netflix-pause` z warunkiem node (DW-217), którego runner nie sprawdza.
3. DW-270: bez listy dozwolonych nazw UI Events. Rejestrator zostaje, bo jego zmiana zmienia kontrolę na żywo. `Ch` → `Ch` jest przypięte testem jako znana luka.
4. DW-310/311: pominięcie z powodem zamiast porażki. Dotyczy tylko utraty foreground (przyczyna środowiska). Upuszczony element można bezpiecznie ponowić, bo sink nic nie wysłał. Tryb zakłóceń daje deterministyczny dowód ścieżki ponowienia, a kradzież obejmuje tylko własne okno testu, jak w testach obcego okna.
5. DW-258 w `check-browserhost-errors.ps1`: Edge wyszukiwany przed blokadą (jak w `adopt`), więc przypadek brak Edge nie zależy od stanu maszyny. `-EdgeRoots` to parametr wewnętrzny dla `-SelfTest`.

Pomiar D: runner drukuje czas każdego przebiegu i sumę. Dev uruchamia go raz z 5.1 i raz z pwsh 7 (każdy przebieg obejmuje obie edycje), zapisuje w Verification sumę obu przebiegów, trzy najwolniejsze kontrole z czasem i wpisuje zaokrąglone minuty do wpisu `merge_checks`.

## Verification

**Commands:**
- `powershell -NoProfile -ExecutionPolicy Bypass -File tools/check-<x>.ps1 -SelfTest` i `pwsh -NoProfile -File tools/check-<x>.ps1 -SelfTest` dla `<x>` = `browserhost-errors`, `browserhost-reconnect`, `browserhost-restart`, `browserhost-tracer`, `moonlight-return` -- każde exit 0, `PASS` każdego przypadku A.
- `powershell -NoProfile -ExecutionPolicy Bypass -File tools/check-checks-module.ps1`, `... tools/check-run-entries.ps1`, `pwsh -NoProfile -File tools/check-checks-module.ps1`, `pwsh -NoProfile -File tools/check-run-entries.ps1` -- każde exit 0, w tym `preconditions-could-not-run`, `-rule` i `selftest-runner-discovery`.
- `powershell -NoProfile -ExecutionPolicy Bypass -File tools/run-all-check-selftests.ps1` i `pwsh -NoProfile -File tools/run-all-check-selftests.ps1` -- exit 0; zapisać czasy (pomiar D).
- Dowody czerwieni (cofnięte po sprawdzeniu): przywrócony `throw` daje FAIL reguły; usunięty w `helpers.ps1` warunek kodu 0 daje porażkę testu `q`; self-test z `exit 1` w folderze fixture daje runner kod 1 (przypadek `check-g`).
- W `web/`: `npm ci` (worktree nie ma `node_modules`), `npm run contracts`, `npm run typecheck`, `npm test` -- każde exit 0.
- `dotnet build MediaStation.slnx` i `dotnet test MediaStation.slnx` -- 0 błędów; raz `dotnet test tests/MediaStation.App.Tests --filter "FullyQualifiedName~ForegroundTextSinkNotepadTests"` i raz to samo z `$env:MEDIASTATION_NOTEPAD_DISTURB = '1'` -- exit 0 (pełne serie w E2E).
- Parser `[System.Management.Automation.Language.Parser]::ParseFile` pod 5.1 i 7 na każdym zmienionym `tools/*.ps1` -- 0 błędów.
- `git diff --stat 96335e393b0fe81e088f5d7fcf4b30345af11dd7 -- src/ web/page/runtime/ tools/check-netflix-dpad/` -- puste.

**Wyniki Dev 11.18 (UM760: MEDIASTATION, F7BSI, EliteMini Series; 2026-11-27, na końcowym drzewie po łatkach przeglądu):**
- `-SelfTest` pięciu kontroli DW-258 w 5.1 i pwsh 7: exit 0, `PASS` każdego przypadku A (`no MediaStation.exe`, `no page\runtime.js`, `no driver manifest`, w `errors` także `no msedge.exe`; w `moonlight-return` `no MediaStation.exe (-StandIn)`, `no Moonlight`, `no Sunshine`). `check-browserhost-tracer.ps1 -MediaStation C:\nonexistent\MediaStation.exe`: `VERDICT could not run: MediaStation.exe not found: ...`, kod 2.
- `check-checks-module.ps1` i `check-run-entries.ps1` w 5.1 i pwsh 7: 4 z 4 exit 0; w tym `preconditions-could-not-run`, `-rule`, `selftest-runner-discovery`, `-failing-check`, `-all-pass`, `-empty-folder`, `-timeout`, `-real-tools`.
- `run-all-check-selftests.ps1` (pomiar D): host 5.1 → `SELFTESTS PASS: 23 checks x 2 editions, 418.4 s`; host pwsh 7 → `400.9 s`; po łatkach przeglądu host 5.1 → `402.2 s`; 46 przebiegów `PASS`, 0 błędów. Trzy najwolniejsze: `check-netflix-dpad` 137.4 s (5.1) i 136.4 s (7), `check-osk-netflix` 22.5 s (5.1). Suma jednego przebiegu skryptu (obie edycje): około 7 min; ta liczba jest we wpisie `merge_checks`.
- Dowody czerwieni: `throw` przywrócony w `check-browserhost-tracer.ps1` → `FAIL preconditions-could-not-run: ... check-browserhost-tracer.ps1:173`, po cofnięciu exit 0 w obu edycjach; usunięte `n==='other'?0:` w `helpers.ps1` → 3 przypadki `check-recorder.test.ts` padły, `git diff` tego pliku pusty; `check-g` z `exit 1` → runner exit 1 i `FAIL check-g [5.1]`, `[7]`.
- `web/`: `npm ci`, `npm run contracts`, `npm run typecheck` (exit 0), `npm test`: 53 pliki, 2069 testów, 0 błędów, w tym 7 nowych przypadków DW-270.
- `dotnet build MediaStation.slnx`: 0 błędów (5 ostrzeżeń sprzed zmiany). `dotnet test MediaStation.slnx` na końcowym drzewie: 5384 testów, 0 porażek, 1 pominięty (opt-in DW-301). Wcześniejszy pełny przebieg (przed łatkami) miał jedną porażkę innego testu, `SuperviseStartInfoTests.Kill_ends_...` (wyścig `conhost.exe`, DW-344); osobno 3 z 3 zielone.
- `dotnet test --filter FullyQualifiedName~ForegroundTextSinkNotepadTests` na końcowym drzewie, pulpit dostępny: bez zakłóceń 2 przebiegi, z `MEDIASTATION_NOTEPAD_DISTURB=1` 3 przebiegi (+1 z obserwatorem okna: `seen 8` próbek okna zakłócającego); każdy 29 zaliczonych + 1 pominięty (opt-in DW-301), 0 porażek, 0 pominięć z powodu foreground. W środku sesji pulpit nie miał okna na foreground (sesja zablokowana, `GetForegroundWindow` = 0): wtedy testy z Notatnikiem pomijały się z powodem „There is no window in the foreground”, 0 porażek. Pełne trzy razy z rzędu na każdy tryb robi etap E2E.
- Parser `Parser::ParseFile` na każdym zmienionym `tools/*.ps1` (7 plików) w 5.1 i pwsh 7: 0 błędów. `git diff --stat 96335e393b0fe81e088f5d7fcf4b30345af11dd7 -- src/ web/page/runtime/ tools/check-netflix-dpad/`: puste.
- Matrix Test Audit: wiersze A pokrywają przypadki `-SelfTest` (uruchomione, PASS); wiersze D pokrywają `selftest-runner-*` (PASS); wiersz C „kradzież przed wysłaniem” pokrywa opt-in `MEDIASTATION_NOTEPAD_DISTURB=1` (PASS, 4 przebiegi); wiersze C „foreground nie wraca”, „obcy Notatnik” i „wysłane, nie doszło” pokrywa test powodu `A_take_that_did_not_reach_the_foreground_...` (PASS) w części decyzji, a same gałęzie (minimalizacja i przywrócenie, pominięcie po 3 próbach, pominięcie po wysłaniu) nie wystąpiły na żywo i są sprawdzone przeglądem kodu, jak plan zapisał w `E2E (fp-e2e stage)`.

**E2E (fp-e2e stage):**
- `dotnet test tests/MediaStation.App.Tests --filter "FullyQualifiedName~ForegroundTextSinkNotepadTests"` trzy razy z rzędu, przy Nimbalyście na pulpicie -- każdy exit 0; zapisać liczbę zaliczeń i pominięć i powody pominięć.
- To samo trzy razy z `$env:MEDIASTATION_NOTEPAD_DISTURB = '1'` (zmienną usunąć po serii) -- każdy exit 0; testy 56, 117, 144, 440 zaliczone, w logu co najmniej jeden `textInsertDropped foregroundMismatch` w każdym z nich.
- Przed i po przebiegach: brak nowych okien Notatnika osoby i brak plików `mediastation-notepad-*.txt` w `%TEMP%\MediaStation.App.Tests`.
- Gałęzie, które nie wystąpiły na żywo, zapisać jawnie: obcy Notatnik trzyma foreground (DW-311) i foreground nie wraca po 3 próbach (sprawdzone tylko przeglądem kodu).
- Kontrole `check-browserhost-*` i `check-moonlight-return.ps1` na żywo: nie dotyczy (DW-322; zmiana dotyczy tylko warunków wstępnych, pokrytych `-SelfTest`).
- Do zbiorczego odbioru na UM760: nic nowego; zmiana dotyczy kontroli i testów, nie produktu.

## Auto Run Result

Status: built (2026-11-27, Dev 11.18, ran on UM760: MEDIASTATION, F7BSI, EliteMini Series).

Zmiana: (A) cztery kontrole `browserhost` i `check-moonlight-return` kończą się `VERDICT could not run: <powód>` i kodem 2 na braku `MediaStation.exe`, zasobu publikacji i `msedge.exe`; każda ma przypadki w `-SelfTest` (proces potomny, folder tymczasowy); reguła `preconditions-could-not-run` sądzi warunki plików w całym skrypcie. (B) `check-recorder.test.ts` ma 7 przypadków DW-270. (C) `ForegroundTextSinkNotepadTests` biorą foreground ponownie przed wysłaniem, ponawiają element upuszczony przez sink (do 3 razy, serię po przywróceniu stanu bazowego), a gdy foreground nie wraca albo trzyma go Notatnik osoby, kończą się `Assert.Skip` z powodem; opt-in `MEDIASTATION_NOTEPAD_DISTURB=1` ćwiczy tę ścieżkę. (D) `tools/run-all-check-selftests.ps1` uruchamia `-SelfTest` każdej kontroli z `[switch]$SelfTest` w 5.1 i pwsh 7 (23 kontrole, 46 przebiegów, około 7 min) i ma wpis w `merge_checks`.

Pliki: `tools/check-browserhost-errors.ps1`, `-reconnect.ps1`, `-restart.ps1`, `-tracer.ps1`, `tools/check-moonlight-return.ps1`, `tools/check-checks-module.ps1`, `tools/run-all-check-selftests.ps1` (nowy), `web/page/drivers/netflix/check-recorder.test.ts`, `tests/MediaStation.App.Tests/ForegroundTextSinkNotepadTests.cs`, `_bmad/custom/fp-orchestrator.toml` (jeden wpis `merge_checks`), `_bmad-output/initiative-mediastation-mvp/deferred-work.md` (DW-258, DW-270, DW-310, DW-311 `done 2026-11-27`; nowy DW-344), ten plan.

Przegląd (thorough, 4 soczewki, zob. `## Review Triage Log`): 30 wierszy, 11 wierszy `patch` (pięć łatek: wyjątek wątku `ForegroundThief`, `SettleText` i wynik `Retake` w `RestoreBaseline`, upuszczenie z innego powodu w `Step`, `Get-Command` i `SwitchParameter` w runnerze, test limitu czasu runnera; plus komentarze `ShouldTapAlt`, usunięcie `Take(HWND, Action)`, zdanie wpisu `merge_checks`), 19 `reject` z powodem w logu, 0 `defer`. Odrzucone z największą wagą: pominięcie po 3 upuszczeniach mogłoby ukryć regresję sinka (pokrywają ją testy jednostkowe sinka, a plan wybiera pominięcie), runner nie widzi pominięć w self-teście (decyzja 2 planu), cztery kopie `Invoke-SelfTest` (decyzja 1 w Implementation Notes).

Patchowane wpisy według wagi: medium 3 (wyjątek wątku `ForegroundThief`; `RestoreBaseline` czytał tekst przed dojściem klawiszy; brak testu limitu czasu runnera), low 7. `followup_review_recommended: true`: wpisy `medium` zostały załatane trzy razy (próg: dwa), a nieuruchomione na żywo zostają ścieżka błędu `ForegroundThief` (wyjątek przy tworzeniu okna) i gałąź `Assert.Fail` w `Step` przy upuszczeniu z innego powodu niż foreground: oba są sprawdzone tylko kompilacją i przeglądem kodu. Po przeglądzie niezależnym albo po dev #2, który zmieni `tests/` albo `tools/check-*`, E2E trzeba powtórzyć na końcowym HEAD.

Weryfikacja: zob. `## Verification`, blok „Wyniki Dev 11.18”. Wszystkie polecenia dev przeszły; żywych kontroli poza `-SelfTest` nie uruchamiano. Pulpit bywał zablokowany w trakcie sesji (testy z Notatnikiem pomijały się z powodem); przebiegi na końcowym drzewie były z pulpitem dostępnym.

Ryzyka: (1) trzy przebiegi z rzędu z zakłóceniami i bez, przy Nimbalyście na pulpicie, są dla E2E; (2) gałęzie DW-311 (minimalizacja i przywrócenie) i „foreground nie wraca po 3 próbach” nie wystąpiły na żywo; (3) `SuperviseStartInfoTests.Kill_ends_...` może paść w pełnym `dotnet test` (DW-344, nie ta zmiana); (4) pełne `dotnet test` trzy razy przed scaleniem robi Build lead; (5) Build lead ma w `severity` DW-310 regułę ponowienia po komunikatach o foreground, która po tej zmianie jest zbędna, gdy E2E potwierdzi: jej usunięcie nie jest częścią tego planu.

## E2E checks

Maszyna: UM760 (`MEDIASTATION`, `F7BSI`, `EliteMini Series`). HEAD: `8bdfecffacd9c392e57f3409afdeafbcec28a08b`. Data: 2026-11-27. Etap E2E (fp-e2e), próba 1.

| Scenariusz | Polecenie | Wynik | Dowód |
|---|---|---|---|
| Testy Notatnika bez zakłóceń, 3 razy, przy Nimbalyście na pulpicie | `dotnet test tests/MediaStation.App.Tests --filter "FullyQualifiedName~ForegroundTextSinkNotepadTests"` | pass | 3 przebiegi exit 0; dodatkowy przebieg z podsumowaniem: 29 zaliczonych, 1 pominięty (`Dw301_burst_measurement_opt_in`, opt-in DW-301), 0 porażek, 0 pominięć z powodu foreground, 26 s |
| Testy Notatnika z `MEDIASTATION_NOTEPAD_DISTURB=1`, 3 razy | to samo z zmienną (usunięta po serii) | pass | 3 przebiegi exit 0, każdy 29 zaliczonych, 1 pominięty (opt-in DW-301), 0 porażek; testy 56, 117, 144, 440 zaliczone (w trybie zakłóceń same wymagają `textInsertDropped foregroundMismatch` albo utraty foreground przez Notatnik, test 440 wg Implementation Notes 5) |
| Brak nowych okien Notatnika osoby | `Get-Process notepad*` przed i po | pass | 0 procesów przed i po |
| Pliki `mediastation-notepad-*.txt` w `%TEMP%\MediaStation.App.Tests` | liczba przed i po | pass | 3 przed i 3 po; to te same trzy pliki z 2026-11-24 (poprzednie przebiegi), nowych brak |
| Runner self-testów, host 5.1 | `powershell -NoProfile -ExecutionPolicy Bypass -File tools/run-all-check-selftests.ps1` | pass | exit 0, `SELFTESTS PASS: 23 checks x 2 editions, 408.6 s`; najwolniejsze `check-netflix-dpad` 138.9 s (5.1), 136.7 s (7), `check-osk-netflix` 22.5 s |
| Runner self-testów, host pwsh 7 | `pwsh -NoProfile -File tools/run-all-check-selftests.ps1` | pass | exit 0, `SELFTESTS PASS: 23 checks x 2 editions, 401.0 s` |
| Gałąź DW-311: obcy Notatnik trzyma foreground | – | not-applicable | nie wystąpiła na żywo; sprawdzona tylko przeglądem kodu i testem funkcji `InconclusiveReason` |
| Gałąź DW-310: foreground nie wraca po 3 próbach | – | not-applicable | nie wystąpiła na żywo; jw. |
| `check-browserhost-*`, `check-moonlight-return` na żywo | – | not-applicable | DW-322; warunki wstępne pokrywa `-SelfTest`, uruchomiony przez runner (PASS) |

Zaobserwowanie `textInsertDropped foregroundMismatch` w logu nie było sprawdzane osobno poza asercjami samych testów w trybie zakłóceń (guess: wystarczające, bo test w tym trybie wymaga zakłócenia). Nic nie zainstalowano, Netflix i `config/` nietknięte.

Do zbiorczego odbioru na UM760: nic nowego.

E2E verdict: pass

### Attempt 2

Maszyna: UM760 (`MEDIASTATION`, `F7BSI`, `EliteMini Series`), sprawdzone poleceniem z AGENTS.md 2026-11-27. HEAD: `ed2a7fa05b72d966acbf127778d06297cf3247e2` (po przeglądzie niezależnym). Data: 2026-11-27, 03:33–04:00. Etap E2E (fp-e2e), próba 2, na końcowym HEAD.

| Scenariusz | Polecenie | Wynik | Dowód |
|---|---|---|---|
| Testy Notatnika bez zakłóceń, 3 razy, przy Nimbalyście na pulpicie | `dotnet test tests/MediaStation.App.Tests --no-build --filter "FullyQualifiedName~ForegroundTextSinkNotepadTests"` | pass | 3 przebiegi exit 0; każdy 35 zaliczonych, 1 pominięty (`Dw301_burst_measurement_opt_in`, opt-in DW-301), 0 porażek, 0 pominięć z powodu foreground |
| Testy Notatnika z `MEDIASTATION_NOTEPAD_DISTURB=1`, 3 razy | to samo ze zmienną (usunięta po serii, `$env:MEDIASTATION_NOTEPAD_DISTURB` puste) | pass | 3 przebiegi exit 0; każdy 35 zaliczonych, 1 pominięty (opt-in DW-301), 0 porażek; testy 56, 117, 144, 440 zaliczone (w tym trybie same wymagają zakłócenia: `textInsertDropped foregroundMismatch` albo odebranie foreground Notatnikowi) |
| Okna Notatnika osoby i pliki testu | `Get-Process notepad*`; liczba `mediastation-notepad-*.txt` w `%TEMP%\MediaStation.App.Tests` | pass | 0 procesów `notepad` przed i po; 3 pliki przed i po (te same z 2026-11-24, nowych brak) |
| Runner self-testów, host 5.1 | `powershell -NoProfile -ExecutionPolicy Bypass -File tools/run-all-check-selftests.ps1` | pass | exit 0; `SELFTESTS PASS: 23 checks x 2 editions, 403.4 s (0 failed runs)`; 46 wierszy `PASS`; najwolniejsze `check-netflix-dpad` 137.2 s (5.1), 136.5 s (7), `check-osk-netflix` 23.2 s |
| Runner self-testów, host pwsh 7 | `pwsh -NoProfile -File tools/run-all-check-selftests.ps1` | pass | exit 0; `SELFTESTS PASS: 23 checks x 2 editions, 407.9 s (0 failed runs)`; 46 wierszy `PASS` |
| Gałąź DW-311: obcy Notatnik trzyma foreground | – | not-applicable | nie wystąpiła na żywo; sprawdzona przeglądem kodu i teorią `IsForeignNotepad` (6 przypadków) |
| Gałąź DW-310: foreground nie wraca po 3 próbach; ścieżka błędu `ForegroundThief`; `Assert.Fail` w `Step` przy upuszczeniu z innego powodu | – | not-applicable | nie wystąpiły na żywo; sprawdzone kompilacją i przeglądem kodu |
| `check-browserhost-*`, `check-moonlight-return` na żywo | – | not-applicable | DW-322; warunki wstępne pokrywa `-SelfTest`, uruchomiony przez runner (PASS) |

Uwaga o przebiegu: pierwsza seria z zakłóceniami (4 przebiegi, 03:35–03:40) miała 4–8 testów pominiętych z powodem „There is no window in the foreground (a locked session)” (`GetForegroundWindow` = 0 przy 10 pomiarach co 2 s, sesja `console` aktywna, bez `LogonUI`), więc testy 56, 117, 144 i 440 nie biegły. To stan środowiska, nie porażka (exit 0, 0 porażek). Seria powtórzona po przebiegach runnera, gdy pulpit miał okno na foreground (04:00), jest tą z tabeli: 3 × 35 zaliczonych; trzy przebiegi bez zakłóceń w tym samym stanie też 35 + 1. Wcześniejszą serię bez zakłóceń (pulpit dostępny) dała 1 pominięty na przebieg. Osobne sprawdzenie `textInsertDropped foregroundMismatch` w logu nie było robione poza asercjami testów (guess: wystarczające). Nic nie zainstalowano, Netflix i `config/` nietknięte.

Dowód, że testy 56, 117, 144 i 440 biegły w serii z zakłóceniami: wyjście `dotnet test -v n` (`%TEMP%\e2e-11.18-d1.txt`, `-d2`, `-d3`) wymienia każdy test pominięty z nazwy; w każdym z trzech przebiegów jedyną pominiętą nazwą jest `Dw301_burst_measurement_opt_in`, przy 35 zaliczonych i 0 porażek. Cztery testy nie są więc na liście pominiętych i przeszły. Stan pulpitu przed serią: `GetForegroundWindow` = 2622624 (okno istnieje), po serii to samo. Asercję `textInsertDropped foregroundMismatch` wykonują same testy w trybie zakłóceń (bez niej test pada); osobnego sprawdzenia w logu nie robiłem (guess: testy mają własny log w pamięci, nie plik w `%LOCALAPPDATA%\MediaStation\logs`; nie sprawdzałem tego).

Dowód per test (przebieg dodatkowy 04:1x, bezpośrednio `MediaStation.App.Tests.exe -class MediaStation.App.Tests.ForegroundTextSinkNotepadTests -verbose` z `MEDIASTATION_NOTEPAD_DISTURB=1`, `Total: 36, Errors: 0, Failed: 0, Skipped: 1, Not Run: 0`, exit 0): `The_foreground_gate_...` 1,651 s, `A_surrogate_pair_...` 5,219 s, `A_burst_of_keys_queued_...` 5,671 s, `Polish_letters_...` 5,551 s: każdy `[STARTING]`/`[FINISHED]`, czas sekund, nie pominięty. Jedyny pominięty to `Dw301_burst_measurement_opt_in` (czas 0,001 s). Tego przebiegu `textInsertDropped` w logu nadal nie czytałem osobno (zob. wyżej).

Do zbiorczego odbioru na UM760: nic nowego.

E2E verdict: pass

## Independent review

Review 11.18, 2026-11-27 (auto), ran on UM760 (`MEDIASTATION`, `F7BSI`, `EliteMini Series`). `bmad-review` na diffie `master...ticket/11.18-kontrole-konczace-sie-throw-na-warunkach` (HEAD `4ce6f4f`), soczewki: adversarial (A, 18 uwag), edge-case-hunter (E, 14 uwag, plan jako `claims`), verification-gap (V, 3 uwagi). `also_consider`: ścieżka błędu `ForegroundThief` i gałąź `Assert.Fail` w `Step`. Soczewki redakcyjne nie biegły (treść to diff kodu). Wynik: 23 wiersze triage'u, 18 `patch`, 3 `defer` (DW-345, DW-346, DW-347), 2 `reject`.

Triage (wiersz łączy uwagi o jednej przyczynie):
1. `[patch]` (E1, E2, E13) Stuknięcie Alt z `TryTake` ma znacznik aplikacji, więc hak testu je liczy. Od 11.18 Alt może iść do własnego Notatnika testu, także przy żywym haku (ponowne `Take` w `Step` testu 56, `TryTake` w dwóch testach obcego okna). Wtedy `Assert.Equal(events, marked.Count)` i `Assert.Empty(hook.Marked())` padają. To nowa ścieżka porażki: przed 11.18 przy Notatniku na foreground Alt nie szedł. Łatka: `KeyHookProbe.Marked()` pomija `VK_MENU`, `VK_LMENU` i `VK_RMENU` (sink nigdy nie wysyła Alt).
2. `[patch]` (A1, E4, V2) Okno zakłócające, które się nie utworzyło albo nie wzięło foreground, dawało `Assert.Skip`, więc dowód opt-in mógł być pusty przy kodzie 0. Łatka: `ForegroundThief.Start` daje porażkę z diagnozą.
3. `[patch]` (A2, E5) Po przekroczeniu czasu `_ready.Wait` metoda `Dispose` mogła zwolnić `_ready` przed `Set()` wątku (`ObjectDisposedException` kończy testhost) i zostawić okno Topmost z `Dispatcher.Run()`. Łatka: flaga `_disposed` (volatile); `Run` zamyka okno sam, gdy `Dispose` był wcześniej; `_ready` jest zwalniane tylko po zakończeniu wątku.
4. `[patch]` (V1) W trybie zakłóceń klawisz wysłany bez upuszczenia, gdy foreground trzyma okno zakłócające, kończył się pominięciem `foregroundLostAfterSend`. Bramka foreground mogła więc paść bez porażki. Łatka: przy żywym oknie zakłócającym takie wysłanie jest porażką.
5. `[patch]` (A3) Pominięcie po wysłaniu obejmowało każdą długość tekstu, także klawisz podwojony. Łatka: pominięcie tylko wtedy, gdy tekst się nie zmienił (`== before`); każda inna długość jest porażką.
6. `[patch]` (A4, E7) `WaitFor` kończył się wcześnie tylko przy upuszczeniu `foregroundMismatch`, a upuszczenie z innego powodu obok niego było ponawiane bez sprawdzenia. Łatka: `WaitFor` kończy się na każdym `textInsertDropped`, a asercja „inny powód” biegnie w każdej próbie przed ponowieniem. Dopisanie `AssertOnlyRepeatedDrops` do każdego testu odrzucono: każdy `Step` sprawdza to teraz sam.
7. `[patch]` (A5) `RunBurst` po częściowym upuszczeniu wysyłał ponownie elementy zalogowane jako `foregroundTextSent`. To łamało granicę „Never” planu; wiersz edge-case 7 przeglądu dev odrzucił to z powołaniem na zadanie 3, więc plan był sprzeczny sam ze sobą. Rozstrzygnięcie (auto): granica wygrywa. Seria jest powtarzana tylko wtedy, gdy sink nie wysłał z niej nic, a seria przerwana w środku kończy się `Assert.Skip` z DW-310. W trybie zakłóceń okno zakłócające trzyma foreground przez całą pierwszą próbę, więc wszystkie 5 elementów jest upuszczonych i ścieżka powtórzenia zostaje.
8. `[patch]` (A6, E3) `RestoreBaseline` kończył się bez przywrócenia stanu (nieudane `Retake`, czas kasowania), a kolejna seria szła na pozostałych znakach, co dawało fałszywą porażkę kolejności (DW-301). Łatka: po `RestoreBaseline` tekst różny od stanu bazowego daje `Assert.Skip` z DW-310.
9. `[patch]` (A7) `MismatchDrops(log)` liczył od wpisu 0, więc upuszczenia sprzed zakłócenia spełniały asercję zakłócenia. Łatka: liczenie od wpisu próby z oknem zakłócającym (`disturbedFrom`) w `Step` i `RunBurst`.
10. `[patch]` (V3, A8) Rozpoznania „Notatnik osoby” (`IsNotepadProcess && !IsOwnWindow`) nie sprawdzał żaden test, a nazwa teorii Alt była nieaktualna. Łatka: czysta funkcja `ForegroundHelper.IsForeignNotepad(isNotepadProcess, root, ownWindows)` (`RootOf` = `GA_ROOT`) użyta w obu miejscach, teoria `A_notepad_window_is_someone_elses_only_when_it_is_not_one_of_the_windows_of_the_test` (6 przypadków), teoria Alt przemianowana na `..._never_goes_to_a_notepad_of_someone_else`. DW-311 mówi teraz wprost, że gałąź minimalizacji nie ma testu automatycznego.
11. `[patch]` (A17) Diagnoza nieudanego `TryTake` nie mówiła, czy był Alt i czy minimalizacja. Łatka: `altTaps=<n>, restored=yes|no` w `Diagnosis`.
12. `[patch]` (A10, E9) Runner pisał wyjście każdego przebiegu do tych samych `out.txt`/`err.txt`, a nieudany `Start-Process` dawał `$process = $null` i `Stop-OwnTree -RootPid 0`. Łatka: pliki osobne dla każdego przebiegu, `Start-Process -ErrorAction Stop` z wierszem FAIL („the process did not start”), `Stop-OwnTree` nic nie robi przy pidzie ≤ 4 albo nieznanym.
13. `[patch]` (E8, E12) `Stop-OwnTree` budował drzewo tylko po `ParentProcessId`, więc przy ponownym użyciu pidu mógł zatrzymać obcy proces (granica „tylko procesy, które sam uruchomił”). Łatka: do drzewa wchodzi tylko proces utworzony nie wcześniej niż jego rodzic (`CreationDate`).
14. `[patch]` (A13, E10) Przypadek `no Sunshine` zwalniał port przed uruchomieniem dziecka, więc mógł go zająć inny proces (rzadki fałszywy FAIL nowej kontroli scalenia). Łatka: gniazdo związane bez `Listen()` trzyma port przez cały przypadek.
15. `[patch]` + `[defer]` (A11, E11) Reguła `preconditions-could-not-run` nie widzi warunku w zmiennej, `if` w `try` ani błędu kończącego bez `throw`. Łatka: opis ograniczenia w nagłówku reguły. Zmiana filtra `$inside` wymaga sprawdzenia fałszywych trafień w dzisiejszych kontrolach: DW-345.
16. `[defer]` (A12) Przypadki `-SelfTest` DW-258 nie sprawdzają, że kontrola kończy się przed `Wait-ForegroundLock`: DW-346.
17. `[defer]` (A9, A15 część 2) `dotnet test` nie liczy pominięć z powodem DW-310/DW-311, a reguła ponowienia Build leada w `severity` DW-310 jest zbędna: DW-347 (zmiana procesu Build leada, nie tego wpisu).
18. `[patch]` (A15 część 1, A16) Rozwiązanie DW-310 podawało liczby sprzed łatek (26 + 1) i „zamiast porażki po 20 s”. Łatka: liczby końcowe (29 + 1, E2E 3 + 3) i zdanie, że `Open` nadal czeka do 20 s przed pominięciem.
19. `[patch]` (A18) `deferred-work.md` nie kończył się znakiem nowej linii. Łatka: nowe wpisy kończą się CRLF, plik ma same CRLF (0 samych LF).
20. `[reject]` (A14) Dwa uruchomienia runnera (z 5.1 i z pwsh) w `merge_checks` dublują się, a wyzwalacz to „cokolwiek w `tools/`”. Powód: Implementation Notes 3 pokazują błąd widoczny tylko z hosta pwsh (PSModulePath dziecka 5.1), a drugi przebieg pilnuje tej klasy; wyzwalacz to decyzja 2 planu.
21. `[reject]` (E6) Komunikat `Assert.Fail` przy chwilowo nieaktywnej karcie podaje 0 znaków zamiast przyczyny. Powód: `AssertOwnDocumentIsActive` biegnie przed każdym wysłaniem, a porażka zostaje porażką; zmienia się tylko treść komunikatu, a takiej porażki nie było w żadnym przebiegu.
22. `[reject]` (E14, claim) Alt może iść do okna innej aplikacji, które trzyma foreground (np. Nimbalyst), a granica „Always” mówi o „oknie, którego uchwyt należy do testu”. Powód: to zachowanie DW-301 (10.8) bez zmiany w 11.18. Odblokowanie wymaga stuknięcia przy właścicielu foreground. Alt nie daje znaku, a część granicy po przecinku (DW-311) dotyczy okien Notatnika. Brzmienie granicy jest szersze niż kod, zob. Open handoffu.
23. `[patch]` (ścieżki z `also_consider`) Ścieżki błędu `ForegroundThief` dotyczą wiersze 2 i 3. Gałąź `Assert.Fail` w `Step` (wiersze 4–6) jest teraz zawężona: brak zmiany tekstu bez upuszczenia przy Notatniku na foreground, albo inna długość. Obie gałęzie nadal nie wystąpiły na żywo; sprawdzono je kompilacją i przeglądem kodu.

Weryfikacja na końcowym drzewie (UM760, 2026-11-27):
- `dotnet build tests/MediaStation.App.Tests`: 0 błędów, 5 ostrzeżeń sprzed zmiany.
- `dotnet test tests/MediaStation.App.Tests --filter "FullyQualifiedName~ForegroundTextSinkNotepadTests"` 3 razy z rzędu: każdy exit 0, 35 zaliczonych (29 + 6 nowych przypadków `IsForeignNotepad`), 1 pominięty. To samo 3 razy z `MEDIASTATION_NOTEPAD_DISTURB=1` (zmienna usunięta po serii): każdy exit 0, 35 + 1. Pominięty test to `Dw301_burst_measurement_opt_in` (filtr na nim: 0 zaliczonych, 1 pominięty). Po seriach nie ma procesu `notepad`.
- `dotnet test MediaStation.slnx`: exit 0, 5389 zaliczonych, 1 pominięty, 0 porażek.
- `check-checks-module.ps1` i `check-run-entries.ps1` w 5.1 i pwsh 7: 4 z 4 exit 0, w tym `preconditions-could-not-run`, `-rule` i `selftest-runner-*` (z `-timeout`).
- `check-moonlight-return.ps1 -SelfTest` w 5.1 i pwsh 7: exit 0, `PASS precondition: no MediaStation.exe (-StandIn)`, `no Moonlight`, `no Sunshine`.
- `run-all-check-selftests.ps1`: host 5.1 `SELFTESTS PASS: 23 checks x 2 editions, 409.4 s (0 failed runs)`, exit 0; host pwsh 7 `402.2 s`, 0 nieudanych, exit 0.
- `web/`: `npm run contracts`, `npm run typecheck` (exit 0), `npm test`: 53 pliki, 2069 testów, exit 0 (gałąź zmienia `web/`; przegląd `web/` nie zmienił).
- Kontrola scalenia `check-netflix-dpad` i `check-netflix-pause`/`check-home-s10`: nie dotyczy, gałąź nie zmienia tych plików.

Zmienione w przeglądzie: `tests/MediaStation.App.Tests/ForegroundTextSinkNotepadTests.cs`, `tools/run-all-check-selftests.ps1`, `tools/check-moonlight-return.ps1`, `tools/check-checks-module.ps1` (tylko komentarz), `deferred-work.md`, ten plan. Bez zmian w `src/`. E2E trzeba powtórzyć na nowym HEAD, bo zmieniły się `tests/` i `tools/check-*`.
