---
title: 'Refactor sweep (epic-netflix-stabilization, wpis 10)'
type: 'refactor'
ticket: '10'
created: '2026-11-10'
status: done
baseline_revision: 'bfaa4d6bd72fe4a4c6d2ccf664fb21b43725e0cb'
route: 'full'
route_source: 'auto'
risk: 'low'
review: 'thorough'
review_source: 'pinned'
lenses_ran: ['blind-hunter', 'edge-case-hunter', 'verification-gap', 'intent-alignment']
review_loop_iteration: 0
followup_review_recommended: true
context: []
warnings: ['oversized', 'multiple-goals']
deferred:
  - summary: >-
      `check-browserhost-errors`, `-reconnect`, `-tracer`, `check-smoke` i `bug23-monitor` nie ustawiają `PSModulePath`, więc uruchomione z PowerShell 7 mogą paść na `Get-NetTCPConnection` albo `Get-FileHash` jak `check-browserhost-restart` przed DW-108. (DW-182)
    evidence: |-
      Wpis rejestru `deferred-work.md` DW-182 z tej budowy; dopisany do frontmattera przy zamknięciu epiki (retro A4, R2-P1, DW-218), Sofia 2026-11-11 (auto).
    location: >-
      tools/check-browserhost-errors.ps1, tools/check-browserhost-reconnect.ps1, tools/check-browserhost-tracer.ps1, tools/check-smoke.ps1, tools/bug23-monitor.ps1
    severity: low
  - summary: >-
      Kontrola pauzy jest czerwona, gdy karta postępu serialu z kroku 2 gra przez `/watch/<karta>` w 9c2 inny odcinek niż w kroku 2, bo DW-169 zgłasza to jako problem. (DW-183)
    evidence: |-
      Wpis rejestru `deferred-work.md` DW-183 z tej budowy; dopisany do frontmattera przy zamknięciu epiki (retro A4, R2-P1, DW-218), Sofia 2026-11-11 (auto).
    location: >-
      tools/check-netflix-pause.ps1 (9c2, `Get-TitleLengthMatch`, `Get-TitleLengthProblems`, `Test-BrowseTitleSeek`)
    severity: medium
  - summary: >-
      `check-smoke.ps1` czeka na `foreground.lock` dopiero po sprawdzeniu „MediaStation już działa”, a reguła `lock-required` tego nie widzi, bo nie śledzi wywołania wewnątrz funkcji. (DW-184)
    evidence: |-
      Wpis rejestru `deferred-work.md` DW-184 z tej budowy; dopisany do frontmattera przy zamknięciu epiki (retro A4, R2-P1, DW-218), Sofia 2026-11-11 (auto).
    location: >-
      tools/check-smoke.ps1 (`Get-LiveBlocker` l. ~237, sprawdzenie „already running” l. ~462, wywołania l. ~506, ~543); tools/check-checks-module.ps1 (`Get-LockGaps`)
    severity: low
  - summary: >-
      Pięć kontrol z DW-143 kończy się kodem 1 (jak FAIL) przy „MediaStation już działa”, zajętym profilu albo porcie, a reszta kontroli pierwszego planu kodem 2. (DW-185)
    evidence: |-
      Wpis rejestru `deferred-work.md` DW-185 z tej budowy; dopisany do frontmattera przy zamknięciu epiki (retro A4, R2-P1, DW-218), Sofia 2026-11-11 (auto).
    location: >-
      tools/check-browserhost-errors.ps1, tools/check-browserhost-reconnect.ps1, tools/check-browserhost-restart.ps1, tools/check-browserhost-tracer.ps1, tools/check-moonlight-return.ps1 (warunki wstępne po `Wait-ForegroundLock`)
    severity: low
  - summary: >-
      `tools/probe-slow-netflix.mjs` nie biegł na dzisiejszym Netfliksie, podłącza się dopiero, gdy strona jest na `/json/list`, i nie wstrzymuje żądań workerów. (DW-186)
    evidence: |-
      Wpis rejestru `deferred-work.md` DW-186 z tej budowy; dopisany do frontmattera przy zamknięciu epiki (retro A4, R2-P1, DW-218), Sofia 2026-11-11 (auto).
    location: >-
      tools/probe-slow-netflix.mjs (`DEFAULT_PATTERN`, pętla `/json/list`, `attach`)
    severity: low
  - summary: >-
      `verify` wpisu 2 epic-osk czyta kod 0 `tools/check-home-s10.ps1 -InjectHome` jak całe S10, a od 12.10 (DW-75) bez `-Targets` biegnie tylko `shell-hung`. (DW-187)
    evidence: |-
      Wpis rejestru `deferred-work.md` DW-187 z tej budowy; dopisany do frontmattera przy zamknięciu epiki (retro A4, R2-P1, DW-218), Sofia 2026-11-11 (auto).
    location: >-
      _bmad-output/initiative-mediastation-mvp/tickets/epic-osk/tickets/tickets.toml (wpis 2, `verify`)
    severity: low
---

<intent-contract>

## Intent

**Problem:** Rejestr `_bmad-output/initiative-mediastation-mvp/deferred-work.md` ma 22 otwarte wpisy przypisane sweepowi (wpis 10): drobny dług kontroli `tools/`, testów, komentarzy i stylów. Część jest już naprawiona w kodzie (story 7.3, 7.8, 7.25), ale wpisy nie zostały zamknięte.

**Approach:** Porządki bez zmiany zachowania produktu (poza tym, co wpis wprost dopuszcza): zamknąć wpisy już naprawione z commitem w `resolution`, naprawić tanie i pewne, a DW-167 i DW-175 zostawić z powodem w planie. Maszyna: ran on UM760 (`MEDIASTATION`, `F7BSI`, `EliteMini Series`, sprawdzone 2026-11-10).

## Boundaries & Constraints

**Always:**
- Zakres: tylko DW-66, 68, 71, 75, 80, 82, 83, 108, 117, 138, 139, 141, 143, 155, 163, 164, 167, 169, 173, 174, 175, 179. Każdy podjęty dostaje w rejestrze `status: done 2026-11-10` i `resolution:` (co, gdzie, jaki test), linię `owner:` zostawić.
- Kod, komentarze, wyjście skryptów po angielsku; komentarze C# w plikach, które są po polsku, po polsku jak reszta pliku. Rejestr i plan po polsku.
- Nowy pomocnik PowerShell w `tools/MediaStation.Checks.psm1` = eksport + wpis w liście eksportów `tools/check-checks-module.ps1`.
- Implementujący nie uruchamia żywych kontroli (MediaStation, Edge na 9224, konto Netflix): robi je sesja główna w Verify.

**Never:**
- Nie zmieniać AD w architekturze, UX ani innych wpisów epiki/innych epik; nie podejmować wpisów spoza listy (nowe znaleziska jako DW-182 i dalej).
- Bez `Runtime.enable`, bez nowych metod CDP w hoście (AD-1). Narzędzie `tools/` może używać `Fetch.*` (DW-164: AD-1 dotyczy hosta).
- Bez zmiany poziomu logu `processExited`/`appStateChanged` (DW-175 niepodjęty) i bez przenoszenia drogi powrotnej kontroli playback (DW-167 niepodjęty).
- Bez `SC_MONITORPOWER`, usypiania, zmian konfiguracji kafelków.

## I/O & Edge-Case Matrix

| Scenario | Input / State | Expected Output / Behavior | Error Handling |
|----------|--------------|---------------------------|----------------|
| DW-138 pid niedostępny | lock z `pid` procesu, którego `StartTime` rzuca (np. pid 4) | porównanie z `Win32_Process.CreationDate`: start przed `startedAt` → `held`, po → `free` | brak też CIM → `free` (pid ponownie użyty) |
| DW-141 Note | `Note` z `NoteFile` w PS 5.1 i 7 | plik bez BOM (pierwsze bajty ≠ EF BB BF) | — |
| DW-75 | `-InjectHome` bez `-Restore`, `-Targets` zawiera `edge`/`moonlight`/`desktop` (lub inny cel nad obcym oknem) | odmowa przed zajęciem pierwszego planu, kod „could not run” skryptu, komunikat nazywa cele i DW-75 | `-InjectHome` bez `-Targets` → tylko `shell-hung` z notą |
| DW-163 | `failure` = `unexpectedScreen` albo `errorScreen` | wypisane cele OK wizyty ekranu poprzedniego | brak poprzedniej wizyty → brak linii celów |
| DW-169 | 9c2: `/watch/<karta>` gra tytuł o innej długości niż `$chosenDuration` (różnica > 1 s) | problem bez seeka i bez seeka w `finally` | `d` nieznane → zachowanie jak dziś |
| DW-179 | panel się nie otwiera / zamyka w przejściu / nie zamyka po Back | problemy kroku 14 zostają, krok 14 schodzi z odtwarzacza adresem, przebieg biegnie dalej (bez `run aborted`) | po zatrzymaniu żadnego Back ani OK do strony |
| DW-155 | test smoke wysyła nowy ekran, potem `AdvanceTo` | `AdvanceTo` dopiero po obsłużeniu faktu przez runner | — |
| DW-174 | enumeracja sesji jednego urządzenia rzuca | menedżer tego urządzenia wyrejestrowany i zwolniony; następny skan tworzy nowy | inne urządzenia bez zmian |
| DW-173 | `*.fixture.ts` z UUID nie z zer, tytułem spoza listy zastępczej albo kluczem `profile`/`guid`/`esn` | test strażnika czerwony | — |

</intent-contract>

## Code Map

Wpisy już naprawione (tylko rejestr, kod bez zmian):
- DW-66 — `8d28305` (7.25): docs obu `_gate` (`src/MediaStation.App/Hosts/Browser/BrowserHost.cs:120-123`, `BrowserHost.Session.cs:24-26`) podają kolejność host → sesja; jedyne zagnieżdżenie `WatchExit` → `TryMarkExited`.
- DW-68 — `e44b7dc` (7.3): `StepToAttempt` (`tests/MediaStation.Core.Tests/BrowserHostTests.cs:77-87`) czeka na `HasTimerDueAt(target)`; stress w 7.25 0/960.
- DW-80 — `8d28305`: `web/package.json:35` i lock `vitest` 5.0.5 = Stack (`architecture-mediastation.md:637`).
- DW-82, DW-83 — `e75a180` (7.8): `web/page/drivers/netflix/fixture-guard.ts` ma zamknięte listy `class`, `id`, `data-uia`, `role`, `type`, `lang`, `tabindex`, `aria-*`, wzorzec `href` (odrzuca `/tytul-filmu`, test l.206) i komentarze tylko w całości (test l.105-107).
- DW-108 — `8d28305`: `tools/check-browserhost-restart.ps1:60-62` resetuje `PSModulePath`.

Do zmiany:
- `src/MediaStation.Core/Contracts/Messages.cs:81-87` — `CdpLost`: przypadek 2 mówi tylko o reloadzie po reconnecie. Nadawcy: `BrowserHost.Reconnect.cs:180` (timeout reconnectu), `BrowserHost.Document.cs:180` `SendAndAwaitHelloAsync` (reload albo nawigacja na `startUrl`, po reconnecie lub po adopcji: `Reconnect.cs:140,148`, `Probe.cs:298,345`; brak `hello` w `cdpReconnectTimeout` od wysłania), `BrowserHost.Probe.cs:422` (adopcja bez CDP).
- `src/MediaStation.App/Smoke/SmokeRunner.cs` (~l.46-66) — pętla `ReadAsync` → `flow.Handle`; brak punktu „fakt obsłużony”. Projekt testów linkuje plik (`tests/MediaStation.Core.Tests/MediaStation.Core.Tests.csproj:81`), więc `internal` widać.
- `tests/MediaStation.Core.Tests/BrowserHostTests.Smoke.cs` — `AdvanceTo` (l.44-48); wyścig w l.154, 159 (`Smoke_picks_the_profile_…`) i l.219 (`Smoke_without_the_gate_…`). Przyczyna: nowy ekran daje ten sam `_nextTick` (`SmokeFlow.cs:439` vs `:483`), więc `HasTimerDueAt` jest prawdą przed odczytem ekranu.
- `src/MediaStation.App/Platform/Audio/CoreAudioSessionBackend.cs` — `Enumerate` try l.70-76 (`ReadDeviceId`, `active.Add(id)`, `ManagerFor`, `AddSessions`), catch l.77-82, `DropManagersExcept(active)` l.94 (zwalnia: `UnregisterSessionNotification` + `Marshal.ReleaseComObject`, l.178-200). Bez testów (COM, nielinkowany).
- `tools/MediaStation.Checks.psm1` — `Note` l.73 (`Add-Content -Encoding UTF8`); `Test-LockOwnerAlive` l.250-257 (catch → `$true`); `Save-Evidence` l.206-248 (wzór DPI: `[MediaStationChecks.Native]::SetThreadDpiAwarenessContext([IntPtr](-4))`, przywrócenie w `finally`, `GetSystemMetrics`).
- `tools/check-checks-module.ps1` — lock l.278-308 (`$lockOf` l.292, przypadek `owner-alive` l.304, martwy `cmd /c exit`, żywy `ping -n 600`); `note-file` l.375-381; wzór sprawdzenia BOM w `add-jsonl` l.367; reguła wywołań `Wait-ForegroundLock` l.145-206 (przypisanie + od razu `if ($r) { throw|return|exit|Stop-CouldNotRun|Stop-NotStarted }`); lista eksportów l.54.
- `tools/check-home-s10.ps1` — `Targets` l.80 (`shell-hung, edge, moonlight, desktop`), `$script:TargetsBound` l.102, `Get-InjectHomeWarning` l.616-635 (dziś tylko nota, wywołanie l.1623-1626, samotest l.781-786), `.NOTES` l.53; `Set-Content … -Encoding UTF8` l.1514, l.1621 (BOM, DW-141). Nie ma sposobu wstrzyknąć Home jako urządzenie `remote` (`InputPolicy.cs` wymaga raportu HID Consumer ze ścieżki pilota).
- `tools/spike-3-11.ps1:429` — `Set-Content … -Encoding UTF8` (DW-141).
- Sześć kontroli bez blokady (DW-143); wzór `tools/check-browserhost-reload.ps1`: param `[ValidateRange(1, 1440)][int]$LockWaitMinutes = 240` (l.47), `Set-CheckContext … -LockPath $lockPath -LockWaitMinutes $LockWaitMinutes` (l.96-97), `$lockReason = Wait-ForegroundLock` + `if ($lockReason) { Stop-CouldNotRun $lockReason }` (l.286-287), przed sprawdzeniem „już działa”/portu. Miejsca: `check-browserhost-errors.ps1` (param l.40-46, context l.87, przed l.329), `-reconnect` (l.36-46, l.79, przed l.133), `-restart` (l.49-55, l.102, przed l.349), `-tracer` (l.42-51, l.87, przed l.125), `check-moonlight-return.ps1` (l.23-32, l.36, przed l.161), `check-home-s10.ps1` (l.79-97, l.116, przed `if ($Restore)` l.1609, po wyjściu `-SelfTest` l.1574). Skrypty bez `Stop-CouldNotRun` stopują zwykłym sposobem skryptu (`throw` albo jego istniejący stop).
- `tools/check-smoke.ps1` — `Save-Screenshot` l.205-216 (WinForms `PrimaryScreen.Bounds`, bez DPI; moduł zaimportowany l.72); `Get-LastScreenTargets` l.255-275, `Test-LiveRun` l.375-380 (cele tylko dla `navigationStuck`/`navigationTimeout`). Samotest offline: `tools/check-run-entries.ps1:168-195` wyjmuje funkcję z AST i ma wiersze tabeli (l.187-188).
- `tools/check-netflix-pause.ps1` — 9c2: `$openProbe = Get-Probe` l.1947-1950, `Restore-Position … -Stage 'browse title'` l.1968, l.1988, seek w `finally` l.2078 (tylko gdy `$startPosition`), `$chosenDuration` z kroku 2 l.1489; `-SelfTest` (symulowany odtwarzacz l.475-508, `Get-RestoreNext` l.512 i przypadki).
- `tools/check-netflix-dpad/steps-14-watch-keys.ps1` — `Test-WatchPanel` `throw` l.167, 195, 233 (po `Problem`); catch kroku 14 l.402-432 (obsługa `$script:watchPrompt` + `watch-prompt:`, rekord, przywrócenie pozycji, `msKeydown` = 0, `Open-BrowseWithCards -Step 'watch-keys-end'`, `$watchKeysRan = $false`); znacznik `watch-prompt:` l.94. Samotest `tools/check-watch-keys-prompt.ps1`: `Invoke-Step` l.242-245, przypadki `panel-not-opened` l.343-350, `panel-stays-open` l.352-359, `panel-closed-in-walk` l.387-394 (dziś oczekują `thrown`).
- `web/page/drivers/netflix/player-model.fixture.ts` — jedyny `*.fixture.*` w `web/`; UUID `…-4000-8000-0000000000NN`, id `81000001`, `82000000`, `820001xx/820002xx`, tytuły `Film z modelu`, `Serial z modelu`, `Odcinek jeden|dwa|trzy|cztery`. Strażnik `web/page/drivers/netflix/fixture-guard.test.ts:9-18` zbiera tylko `.html` i `fixtures/`; test z `node:fs` trzeba dodać do `exclude` w `web/tsconfig.json:19`.
- `web/shell/src/tokens.css` (566 l.; `:root` l.4-82, potem style komponentów; `.tile__name` l.398-402 bez ucięcia) i `_bmad-output/initiative-mediastation-mvp/ux-mediastation/DESIGN.md` frontmatter (l.14-366: `colors`, `typography.<n>.{fontSize,fontWeight,letterSpacing,lineHeight}`, `rounded`, `spacing`, `components`). Wzór czytania `DESIGN.md?raw` z CRLF: `web/page/runtime/focus.test.ts:3`; `tokens.css?raw` + `rule(selector)`: `web/shell/src/Tile.test.tsx:5,20-25`. `vitest.config.ts` ma już `fs.allow` dla ux-mediastation i `css.include` tokens.css.
- DW-164: sonda poza repo `%LOCALAPPDATA%\MediaStation\logs\probe-12.1-20261109\` (`observe-hold2.mjs`: drugi surowy klient CDP na porcie kiosku, `Fetch.enable` na `*://www.netflix.com/graphql*` albo skrypty przy `PAT=script`, `Fetch.requestPaused` → czekanie `HOLD` ms → `Fetch.continueRequest`; `observe.mjs`: `Runtime.evaluate` co 250 ms; `hold-run.sh`: twarde ścieżki exe i logu). Bez danych konta. Wzór repo: `tools/netflix-watch-panel-probe.mjs` (nagłówek, tylko `node:` + globalne `fetch`/`WebSocket`).

## Tasks & Acceptance

**Execution:**
- [x] `src/MediaStation.Core/Contracts/Messages.cs` -- przepisać przypadek 2 `CdpLost`: po reloadzie albo nawigacji na `startUrl` (po udanym reconnecie albo po adopcji) strona nie wysłała `hello` w `cdpReconnectTimeout` od wysłania -- DW-71.
- [x] `src/MediaStation.App/Smoke/SmokeRunner.cs` -- `internal int Handled` (`Volatile.Read`), `Interlocked.Increment` po `flow.Handle(...)`; bez zmiany zachowania -- DW-155.
- [x] `tests/MediaStation.Core.Tests/BrowserHostTests.Smoke.cs` -- w obu testach po wysłaniu ekranu czekać (`Eventually`) aż `runner.Handled` = liczba wysłanych faktów, dopiero potem `AdvanceTo` -- DW-155.
- [x] `src/MediaStation.App/Platform/Audio/CoreAudioSessionBackend.cs` -- w catch urządzenia usunąć jego `id` z `active` (id deklarowane przed `try`), żeby `DropManagersExcept` zwolnił menedżer -- DW-174. (Od Verify: pamięć menedżerów w `AudioManagerCache`, `Failed(id)` w catch zamiast `active`/`DropManagersExcept`; Implementation Notes.)
- [x] `tools/MediaStation.Checks.psm1` -- `Note`: `[IO.File]::AppendAllText(..., UTF8Encoding($false))`; `Test-LockOwnerAlive`: w catch `Win32_Process.CreationDate` przez `Get-CimInstance`, porównanie jak `StartTime`, brak → `$false` (komentarz: właściciel to ten sam użytkownik, `pause-measure.ps1`) -- DW-141, DW-138.
- [x] `tools/check-checks-module.ps1` -- `note-file`: brak BOM w 5.1 i 7; lock: pid 4 z `startedAt` = teraz → `held`, z `startedAt` przed startem systemu → `free` -- DW-141, DW-138.
- [x] `tools/check-home-s10.ps1` -- `-InjectHome` bez `-Restore`: `-Targets` jawne z celami nad obcym oknem → odmowa (kod „could not run”, DW-75 w komunikacie), bez `-Targets` → tylko `shell-hung` z notą; samotest l.781-786 i `.NOTES` l.53 zgodnie; `Set-Content` bez BOM; `Wait-ForegroundLock` -- DW-75, DW-141, DW-143.
- [x] `tools/spike-3-11.ps1` -- zapis pustego pliku bez BOM -- DW-141.
- [x] `tools/check-browserhost-errors.ps1`, `-reconnect.ps1`, `-restart.ps1`, `-tracer.ps1`, `tools/check-moonlight-return.ps1` -- `-LockWaitMinutes`, `Set-CheckContext -LockPath -LockWaitMinutes`, `Wait-ForegroundLock` przed zajęciem pierwszego planu, stop na powodzie -- DW-143.
- [x] `tools/check-smoke.ps1` -- `Save-Screenshot` w kontekście DPI -4 z rozmiarem z `GetSystemMetrics(0/1)`; `Get-LastScreenTargets -PreviousVisit` i gałąź dla `unexpectedScreen`/`errorScreen` w `Test-LiveRun` ("OK targets on the screen before '<lastScreen>'") -- DW-139, DW-163.
- [x] `tools/check-run-entries.ps1` -- wiersze `-PreviousVisit` (jest poprzednia wizyta, powtórzenia tego samego ekranu zwinięte, brak poprzedniej) -- DW-163.
- [x] `tools/check-netflix-pause.ps1` -- czysta funkcja porównania długości (`d` sondy vs `$chosenDuration`, tolerancja 1 s, `d` null → „nieznane”); w 9c2 przy różnicy problem bez nazwy tytułu, bez obu `Restore-Position` i bez seeka w `finally`; przypadki w `-SelfTest` -- DW-169.
- [x] `tools/check-netflix-dpad/steps-14-watch-keys.ps1` -- trzy `throw` → znacznik `watch-panel:` (`$script:watchPanel`); catch kroku 14 łapie go przed `watch-prompt:`: problemy zostają, bez Back i OK, przywrócenie pozycji jak w `watch-prompt:` tylko jeśli nie wysyła klawisza do strony, `msKeydown` = 0, `Open-BrowseWithCards`, `$watchKeysRan = $false`, dalsze podkroki 14 pominięte osobną flagą -- DW-179.
- [x] `tools/check-watch-keys-prompt.ps1` -- trzy przypadki panelu: bez `thrown`, jedno otwarcie `/browse` (`watch-keys-end`), `keydownAtBrowse` 0, brak Back/OK po zatrzymaniu, problem dalej zgłoszony -- DW-179.
- [x] `web/page/drivers/fixture-ts-guard.test.ts` (nowy) + `web/tsconfig.json` exclude -- dla każdego `*.fixture.ts` pod `page/drivers`: lista niepusta, UUID tylko `00000000-0000-4000-8000-0000000000NN`, `title:` z listy zastępczej, brak `profile|guid|\besn\b`, liczby 8-cyfrowe `^8[12]000\d{3}$` -- DW-173.
- [x] `web/shell/src/tokens.test.ts` (nowy) -- frontmatter `DESIGN.md` (czytnik regexowy, CRLF) vs custom properties `tokens.css` przez jawną tablicę: kolory, typografia (`size/weight/line/tracking`), `--space-*`, układ (`--gutter`… `--meta-gap-focused`), `--tile-radius`, `components.tile/tab/logo/avatar/elevation-*`, `--header-separator-gap` = `spacing.7`; normalizacja (wielkość liter hex, spacje i zera w `rgba`); `--font-family` zawiera `Roboto Flex` -- DW-117.
- [x] `web/shell/src/tokens.css` + `web/shell/src/Tile.test.tsx` -- `.tile__name`: `overflow: hidden; white-space: nowrap; text-overflow: ellipsis; min-width: 0`; asercja `rule('.tile__name')` -- DW-117. Podział pliku na tokeny i komponenty niepodjęty (powód w Implementation Notes).
- [x] `tools/probe-slow-netflix.mjs` (nowy) -- port `observe-hold2.mjs` + `observe.mjs`: argumenty `--port` (domyślnie 9224), `--pattern` (domyślnie `*://www.netflix.com/graphql*`, `--scripts` = skrypty), `--hold-ms`, `--seconds`, `--out`; tylko `Fetch.enable/requestPaused/continueRequest/disable` i `Runtime.evaluate` (odczyt); nagłówek jak `netflix-watch-panel-probe.mjs` (co robi, że nie zmienia konta, jak użyć ze `check-smoke.ps1`, AC 2 wpisu 12.1); `Fetch.disable` w `finally`; bez twardych ścieżek; ścieżki `/watch/<id>` maskowane -- DW-164.
- [x] `_bmad-output/initiative-mediastation-mvp/deferred-work.md` -- `status: done 2026-11-10` + `resolution:` dla DW-66, 68, 71, 75, 80, 82, 83, 108, 117, 138, 139, 141, 143, 155, 163, 164, 169, 173, 174, 179 (już naprawione: commit z Code Map); DW-167 i DW-175 bez zmiany statusu, `Update 2026-11-10 (auto), budowa 12.10:` z powodem z Design Notes; nowe znaleziska jako DW-182+ (np. brak resetu `PSModulePath` w `check-browserhost-tracer/-errors/-reconnect` i `check-smoke.ps1`).

**Acceptance Criteria:**
- Given gałąź po zmianach, when `dotnet test` i w `web/` `npm ci`, `npm run contracts`, `npm run typecheck`, `npm test`, then wszystkie zielone, w tym nowe `tokens.test.ts` i `fixture-ts-guard.test.ts`.
- Given zmiany `tools/`, when samotesty z merge checks (`check-checks-module.ps1`, `check-run-entries.ps1` w 5.1 i 7; `check-dpad-verdict.ps1`, `check-watch-keys-prompt.ps1`, `check-dpad-title-steps.ps1`, `check-dpad-login-step.ps1`) oraz `check-netflix-pause.ps1 -SelfTest` i `check-home-s10.ps1 -SelfTest`, then każdy kod 0.
- Given `tools/check-home-s10.ps1 -InjectHome -Targets edge` na żywej maszynie, when uruchomiony, then odmawia przed zajęciem pierwszego planu z komunikatem nazywającym DW-75.
- Given `tools/check-smoke.ps1 -Publish` na UM760 (200%), when przebieg, then zrzut ma 3840x2160 i kod 0 (albo powód „nie dotyczy” zapisany w planie).
- Given rejestr, when czytany, then każdy podjęty wpis ma `status: done` z `resolution`, a DW-167 i DW-175 mają `Update` z powodem.
- Given długa nazwa kafelka, when shell renderowany w Edge, then nazwa kończy się wielokropkiem w jednej linii w szerokości kafelka (zrzut w Verification).

## Implementation Notes

Maszyna: ran on UM760 (`MEDIASTATION`, `F7BSI`, `EliteMini Series`, sprawdzone 2026-11-10 na starcie budowy). Implementujący nie uruchamiał MediaStation, Edge na 9224 ani konta Netflix.

Decyzje (auto) budowy, 2026-11-10:
- DW-117: podział `tokens.css` na plik tokenów i plik stylów komponentów niepodjęty. Zmienia import w `main.tsx`/`index.html`, `css.include` w `vitest.config.ts` i regułę `rule()` w `Tile.test.tsx`, a ryzyko z wpisu (rozjazd z `DESIGN.md`) zamyka już `tokens.test.ts`; ok. 60 wartości wpisanych na stałe w stylach komponentów to wartości `components.*` bez osobnej custom property, a ich wyniesienie byłoby zmianą stylu bez objawu.
- DW-155: `WaitScreenHandled` czeka na fakt ekranu w `PostedAll` i na `runner.Handled >= PostedAll.Count` (kanał to kolejka, a `PostedAll` dostaje fakt dopiero po `Post`), więc nie trzeba liczyć faktów w teście. Dodane też przed `AdvanceTo` po `profiles` (ten sam wzór, pierwszy tik).
- DW-174: `DropManagersExcept(active)` przeniesione przed rzut „padły wszystkie urządzenia”, żeby także wtedy menedżery były zwolnione, a następny skan zaczynał od nowa (wiersz macierzy: menedżer wyrejestrowany i zwolniony).
- DW-138: żywy pid z nieczytelnym `startedAt` (konwersja rzuca) zostaje „zajęty” jak dotąd; „wolny” daje tylko brak czasu startu z obu źródeł.
- DW-141: `Note` rozwiązuje ścieżkę względną `NoteFile` względem lokalizacji PowerShell (`GetUnresolvedProviderPathFromPSPath`), bo `[System.IO.File]` liczy ją od katalogu procesu, a `Add-Content` liczył od lokalizacji; to samo w `check-home-s10.ps1` (`$Out`) i `spike-3-11.ps1`.
- DW-75: „cel nad obcym oknem” = każdy cel poza `shell-hung`. Odmowa idzie przed czekaniem na blokadę, bo przebieg i tak nie może przejść.
- DW-143: pięć skryptów bez `Stop-CouldNotRun` stopuje `throw "could not run: <powód>"` (ich zwykły stop, reguła `lock-callers` uznaje `throw`); `check-home-s10.ps1` dostał `Stop-CouldNotRun` (kod 2), bo odmowa DW-75 też potrzebuje kodu „could not run”. Sprostowanie (niezależny przegląd 12.10): od łatki przeglądu budowy (blind 6) te pięć skryptów stopuje `Write-Host "VERDICT could not run: <powód>"; exit 2`, a reguła `lock-required` przypina kod 2.
- DW-169: przy innej długości krok 9c2 pauzuje odcinek i wraca na `/browse` gałęzią „bez użytecznego startu” (`usable` false, luka `no usable start`), więc Home i Back z 9c2 nie idą. Od niezależnego przeglądu 12.10 (DW-183, Plan Change Log) inny odcinek to luka z kartą i długościami, a nie problem.
- DW-179: „przywrócenie pozycji tylko jeśli nie wysyła klawisza do strony” czytane jako: strzałki drogi powrotnej idą tylko przy zamkniętym panelu (wtedy to te same klawisze odtwarzacza co po przycisku `PROMPTS`); przy otwartym panelu strzałka ruszałaby ring, więc bez drogi powrotnej (`returnSkipped`, `exitOffset`, problem ponad 10 s). Powód zatrzymania idzie do `summary.watchKeysStopped` i do werdyktu, a `trustedKeyRejected` oczekiwane 0 (g pominięte), jak przy „nie dotyczy”.
- DW-164: osobne narzędzie zamiast opcji `check-smoke.ps1`: kontrola zostaje bez `Fetch.*`, a sonda działa z każdą kontrolą na porcie kiosku. Strona docelowa: pierwsza strona Netflixa, inaczej pierwsza strona poza DevTools (kiosk ma jedną).

- DW-174 (sesja główna, Verify, audyt macierzy): wiersz macierzy DW-174 nie miał testu (COM, plik nielinkowany). Pamięć menedżerów wydzielona do `src/MediaStation.App/Platform/Audio/AudioManagerCache.cs` (`BeginScan`/`Use`/`Failed`/`EndScan`/`Clear`, zwolnienie przez callback `ReleaseManager` z wyrejestrowaniem i `Marshal.ReleaseComObject`); `CoreAudioSessionBackend` zachowuje to samo zachowanie co po zmianie implementującego. Test `tests/MediaStation.Core.Tests/AudioManagerCacheTests.cs` (3 przypadki), plik zlinkowany w `MediaStation.Core.Tests.csproj`.

Nowe znalezisko: DW-182 (brak ustawienia `PSModulePath` w `check-browserhost-errors`, `-reconnect`, `-tracer`, `check-smoke`, `bug23-monitor`), niepodjęte.

## Plan Change Log

- 2026-11-10 (auto), niezależny przegląd 12.10, decyzja Build leada DW-183 (`description` wpisu 10 na `master`, `6b3e2e9`): w 9c2 inny odcinek niż w kroku 2 (strażnik DW-169) nie jest już problemem, tylko luką kroku tytułu z `/browse` z powodem: `Get-TitleLengthGap` (karta i obie długości, bez tytułu) zamiast `Get-TitleLengthProblems`, `browseTitleRan` false, kod wyjścia bez zmian, bez seeka jak dotąd; porównanie długości tylko, gdy coś zagrało. Prawdziwe chybienie przywrócenia na tym samym odcinku zostaje problemem (`Get-RestoreProblems`). `$browseStep` niesie `card`, `chosenLength`, `openLength`. Samotest: luka z długościami, luka bez długości, obie drogi DW-183 (inny odcinek: jedna luka, zero problemów, bez seeka; ten sam odcinek z chybionym przywróceniem: problem). Wiersz macierzy DW-169 („problem bez seeka”) czytać odtąd jako „luka bez seeka”.

## Review Triage Log

### 2026-11-10 — Review pass
- verdicts: 50 findings — high 0, medium 9, low 30, false 10, maybe-false 1
- findings:
  - `[low]` `[patch]` blind 1: DW-169 zamknięty bez żywego przebiegu — od tego czasu jeden przebieg `check-netflix-pause.ps1` (`netflix-pause-evidence-20261110-133137`) przeszedł ścieżkę `other` na żywo; rezolucja DW-169 dostała ten dowód i powód jednego przebiegu zamiast dwóch (brief), czerwony skutek jako DW-183.
  - `[low]` `[patch]` blind 2: rejestr bez wyników żywych przebiegów (DW-139, DW-143, DW-117) — rezolucje uzupełnione o foldery dowodów, kody i zrzut.
  - `[low]` `[reject]` blind 3: nieaktualne sekcje planu po zmianie DW-174 — poprawka to edycja planu budowy; zmianę opisują Implementation Notes i Evidence.
  - `[false]` `[reject]` blind 4: niespójny frontmatter (pusty triaż, `deferred: []`) — przegląd był w toku; triaż jest tutaj, a żadne zgłoszenie nie poszło do `defer`, więc `deferred` zostaje pusty (nowe sprawy to DW-182 i DW-183 w rejestrze).
  - `[low]` `[patch]` blind 5: polskie komentarze w nowych plikach C# wbrew `languages.toml` — przetłumaczone na angielski (`AudioManagerCache.cs`, `AudioManagerCacheTests.cs`).
  - `[medium]` `[patch]` blind 6: „could not run” w pięciu kontrolach dawało kod 1 jak FAIL — teraz `VERDICT could not run: …` i kod 2.
  - `[medium]` `[patch]` blind 7: `lock-callers` nie wymaga wywołania `Wait-ForegroundLock` w kontrolach pierwszego planu — nowa reguła z jawną listą kontroli (wywołanie przed sprawdzeniem „już działa”) w `check-checks-module.ps1`.
  - `[low]` `[patch]` blind 8: `state-protected-pid` nie sprawdza warunku wstępnego (pid 4 nieczytelny) — sonda warunku, przy czytelnym `StartTime` przypadek „nie dotyczy”; gałąź „brak obu źródeł” bez wstrzykiwanego czytnika odrzucona (wymaga nowego szwu).
  - `[low]` `[patch]` blind 9: `owner` DW-182 sam sobie przeczy — owner: decyzja Build leada w epice.
  - `[medium]` `[patch]` blind 10: wzorzec tytułu strażnika `*.fixture.ts` nie łapie cytowanych kluczy JSON ani `episodeTitle` — szerszy wzorzec i trzy nowe przypadki reguły.
  - `[low]` `[reject]` blind 11: `ACCOUNT_KEY` sprawdza też komentarze — porażka idzie w bezpieczną stronę (CI czerwone, nic nie wycieka), a zawężenie dodaje regułę; nieczęste.
  - `[low]` `[reject]` blind 12: `process.cwd()` w teście — ten sam wzór co istniejący `fixture-guard.test.ts:9`; `npm test` biegnie z `web/`.
  - `[low]` `[reject]` blind 13: `tokens.test.ts` w jedną stronę, wartości na stałe bez porównania — część DW-117 świadomie niepodjęta z powodem (Implementation Notes, rezolucja DW-117 mówi to wprost).
  - `[medium]` `[patch]` blind 14: sonda kończy się kodem 0 bez wstrzymania żądań — kod 1 i linia stderr, gdy `Fetch.enable` padł na każdym podłączeniu albo `paused === 0`.
  - `[low]` `[patch]` blind 15: sonda: `new URL` bez try (łatka); `querySelectorAll('*')` co 250 ms i kolor ringu na stałe odrzucone (przeniesione z sondy 12.1, bez objawu); brak testów offline odrzucony (`node --check` i przebieg na bezgłowym Edge).
  - `[low]` `[reject]` blind 16: gałąź DW-163 w `Test-LiveRun` bez testu — funkcja celów ma 4 przypadki; harness dla `Test-LiveRun` to nowy szew dla kilku linii.
  - `[low]` `[reject]` blind 17: zdanie werdyktu D-pada z `watchKeysStopped` bez testu — tekst werdyktu, nie wpływa na kod wyjścia.
  - `[low]` `[patch]` blind 18: inny tytuł w 9c2 raportowany jako luka `no usable start` — nowa luka `another title than step 2 (DW-169)` przed nią.
  - `[false]` `[reject]` blind 19: `WaitScreenHandled` zakłada, że każdy fakt runnera jest w `PostedAll` — jedyną drogą do `SmokeRunner.Post` jest `h.BeforePost` (`BrowserHostTests.Support.cs:63-64`), wołany przed dopisaniem do `PostedAll`, a kanał jest FIFO.
  - `[false]` `[reject]` blind 20: `EndScan` przed rzutem zmienia zachowanie przy awarii wszystkich urządzeń — rzut i tak kończy się `DropBackend` w `AudioRouterEngine.SweepCore`, który zwalnia backend z menedżerami; zachowanie obserwowalne bez zmiany.
  - `[low]` `[patch]` edge 1: notatki czekania na blokadę w `check-home-s10.ps1` kasowane późniejszym obcięciem `$Out`, brak `LogsDir` daje kod 1 — katalog i obcięcie raz, przed czekaniem.
  - `[medium]` `[patch]` edge 2: = blind 10.
  - `[low]` `[patch]` edge 3: `Get-WatchProbe` bez try w catch `watch-panel:`, nieznany `panel` traktowany jak zamknięty — try i gałąź „otwarty” poza `panel -eq $false`.
  - `[low]` `[reject]` edge 4: otwarty panel i brak `t` bez problemu — rzadkie, a krok już zgłosił problem panelu.
  - `[low]` `[patch]` edge 5: `fetch(/json/list)` bez limitu czasu — `AbortSignal.timeout(2000)`.
  - `[medium]` `[patch]` edge 6: = blind 14.
  - `[low]` `[reject]` edge 7: `--hold-ms` > 2^31, ułamkowy port — narzędzie z jawnymi argumentami, nieprawdopodobne.
  - `[low]` `[reject]` edge 8: `Fetch.continueRequest` bez odpowiedzi w 2 s — `Fetch.disable` na końcu puszcza żądanie; ponawianie to nowa gałąź.
  - `[false]` `[reject]` edge 9: menedżer odnawiany przy każdym skanie, gdy rzuca tylko `AddSessions` — tego żąda DW-174 („w catch urządzenia usunąć i zwolnić jego menedżer”).
  - `[low]` `[patch]` edge 10: `-Chosen` NaN daje `other` — `unknown` dla NaN/Infinity, przypadek w `-SelfTest`.
  - `[low]` `[patch]` edge 11: czytnik frontmattera bierze `- x:` i `#` za klucze — takie linie pomijane.
  - `[maybe-false]` `[reject]` edge 12: `pageActionResult` OK zalogowany po nowym `pageScreen` wypada z celów poprzedniej wizyty — rozstrzygnąłby log przebiegu z `unexpectedScreen`; nawet wtedy tylko `low` (cele są w logu `pageActionResult`).
  - `[false]` `[reject]` edge 13: komentarz o `startedAt` w `Test-LockOwnerAlive` niezgodny z działaniem (`[DateTimeOffset]$null` = MinValue) — sprawdzone w 5.1 i 7: `[DateTimeOffset]$null` rzuca, więc brak `startedAt` trafia do `catch` i żywy pid trzyma blokadę, jak mówi komentarz; komentarz doprecyzowany, kod bez zmian.
  - `[medium]` `[patch]` verification 1: = blind 7.
  - `[low]` `[patch]` verification 2: decyzja o seeku w 9c2 bez testu — czysta `Test-BrowseTitleSeek` w obu miejscach, przypadki w `-SelfTest`; żywy przebieg przeszedł ścieżkę `other` (`restore` null).
  - `[low]` `[patch]` verification 3: = blind 8.
  - `[medium]` `[patch]` verification 4: = blind 10.
  - `[low]` `[patch]` intent 1: DW-169 bez żywych przebiegów — jak blind 1.
  - `[low]` `[reject]` intent 2: gałąź DW-163 bez testu — jak blind 16.
  - `[false]` `[reject]` intent 3: okablowanie DW-174 bez testu i rozszerzenie na awarię wszystkich urządzeń — logika w `AudioManagerCacheTests`, okablowanie na prawdziwym COM w przebiegu tracera; rozszerzenie bez skutku jak blind 20.
  - `[medium]` `[patch]` intent 4: kod 1 zamiast 2 przy blokadzie — jak blind 6.
  - `[low]` `[patch]` intent 5: DW-117 `done`, choć wartości na stałe i podział niepodjęte — rezolucja mówi to wprost.
  - `[false]` `[reject]` intent 6: DW-179 bez żywego przebiegu — brief: przebiegi na koncie tylko tam, gdzie zmiana kontroli tego wymaga; ścieżki porażki panelu nie da się wywołać na zdrowym Netfliksie.
  - `[false]` `[reject]` intent 7: DW-164 bez przebiegu na domyślnym wzorcu Netflixa — ten sam limit briefu; potrzebny byłby drugi przebieg smoke na koncie.
  - `[low]` `[patch]` intent 8: gałąź DW-138 bez testu — jak blind 8.
  - `[false]` `[reject]` intent 9: DW-75 zmienia domyślne cele kontroli — to decyzja (auto) sweepu, której wpis żądał (usunięcie albo `remote`).
  - `[false]` `[reject]` intent 10: DW-175 odrzucony mimo dopuszczenia wpisu w AD-14 — powód w Design Notes (nierozróżnialne zamknięcie przez użytkownika i zmiana dozwolonych `warn`); decyzja idzie do Build leada pod `Open`.
  - `[low]` `[patch]` intent 11: DW-167 i DW-175 z `owner` „wpis 10” po zamknięciu wpisu — owner na decyzję przy zamknięciu epiki.
  - `[low]` `[patch]` intent 12: DW-68 zamknięty bez nowego dowodu — przebieg obciążeniowy obu testów DW-68 na kodzie 12.10 (Evidence).
  - `[low]` `[reject]` intent 13: `type: refactor` i `deferred: []` w planie — edycja planu budowy; `deferred` pusty, bo nic nie poszło do `defer`.

## Design Notes

**Niepodjęte:**
- DW-175: warunek wpisu to test i wpis w AD-14 (`architecture-mediastation.md:539` mówi, że `processExited` i `appStateChanged` do `failed` to wpisy awarii). Budowa nie zmienia architektury, którą inne sesje czytają (AGENTS.md „Sessions”, precedens DW-176). Do tego `ProcessExited` nie odróżnia awarii od zamknięcia Edge przez użytkownika (S42: kod 0), a `warn` zmienia dozwolone `warn` kontroli `check-browserhost-restart.ps1` (krok P7) i R4 odbioru — to wybór poziomu dla Winstona, nie porządek.
- DW-167: wpis jest warunkowy („gdyby zaczęła chybiać”), a powrót kontroli playback trafia (12.4: −0,23 s). Przeniesienie `Restore-Position` do modułu wymaga callbacków zamiast zmiennych skryptu i żywego przebiegu na koncie (DW-166) bez objawu do naprawy.

**DW-75:** pilota nie da się wstrzyknąć (`SendInput` nie ma urządzenia HID), więc decyzja (auto) sweepu: odmowa celów nad obcym oknem przy `-InjectHome`, a Home z pilota nad obcym oknem zostaje w odbiorze na UM760.

**DW-155:** licznik w `Post` nie działa (kolejka pusta także między zdjęciem a `Handle`), stąd licznik po `Handle`.

## Verification

**Commands:**
- `dotnet test` -- expected: wszystkie testy zielone.
- w `web/`: `npm ci`, `npm run contracts`, `npm run typecheck`, `npm test` -- expected: kod 0.
- `powershell -NoProfile -ExecutionPolicy Bypass -File tools/check-checks-module.ps1`, to samo `tools/check-run-entries.ps1`; `pwsh -NoProfile -File` dla obu -- expected: kod 0 każdy.
- `powershell -NoProfile -ExecutionPolicy Bypass -File` dla `tools/check-dpad-verdict.ps1`, `tools/check-watch-keys-prompt.ps1`, `tools/check-dpad-title-steps.ps1`, `tools/check-dpad-login-step.ps1` -- expected: kod 0.
- `tools/check-netflix-pause.ps1 -SelfTest`, `tools/check-home-s10.ps1 -SelfTest` (5.1) -- expected: kod 0.
- `node --check tools/probe-slow-netflix.mjs` i przebieg na bezgłowym Edge z tymczasowym profilem i lokalnym serwerem (`--port` inny niż 9224, `--pattern` na lokalny adres): żądanie trzymane co najmniej `--hold-ms` -- expected: zmierzone opóźnienie ≥ hold.

**Manual checks (sesja główna, żywa maszyna):**
- `check-home-s10.ps1 -InjectHome -Targets edge` (odmowa), jeden `check-browserhost-tracer.ps1` (profil kontroli, DW-143), jeden `check-smoke.ps1 -Publish` (DW-139, DW-163; zrzut 3840x2160; log aplikacji: `audioRuleApplied` bez `audioSessionFailed` dla DW-174), jeden `check-netflix-pause.ps1` (DW-169, ścieżka 9c2 bez problemu). `check-netflix-dpad.ps1` bez przebiegu: DW-179 zmienia tylko ścieżkę porażki panelu, którą pokrywa samotest. Przed przebiegami: osierocony kiosk `netflix` na 9224.
- Zrzut bezgłowego Edge z `tokens.css` i kafelkiem o długiej nazwie: wielokropek.

**Evidence (implementacja, ran on UM760, 2026-11-10):**
- `dotnet test`: kod 0, 2908/2908 (Core 1m05s, App). 15 powtórzeń `--filter FullyQualifiedName~BrowserHostTests.Smoke_` (8 testów): 0 porażek.
- `web/`: `npm ci`, `npm run contracts`, `npm run typecheck` kod 0; `npm test` kod 0, 51 plików, 1939 testów (w tym `tokens.test.ts`, `fixture-ts-guard.test.ts`, nowa asercja `.tile__name` w `Tile.test.tsx`).
- `tools/check-checks-module.ps1`: kod 0 w Windows PowerShell 5.1.26100 i pwsh 7 (`state-protected-pid`, `note-file` z brakiem BOM, `lock-callers`, `stop-functions` PASS). `tools/check-run-entries.ps1`: kod 0 w 5.1 i 7 (4 nowe przypadki `previous-visit-*`).
- `tools/check-watch-keys-prompt.ps1`, `check-dpad-verdict.ps1`, `check-dpad-title-steps.ps1`, `check-dpad-login-step.ps1`: kod 0 (5.1); `check-watch-keys-prompt.ps1 -BreakCase panel-stays-open`: kod 1.
- `tools/check-netflix-pause.ps1 -SelfTest`: kod 0, 177 przypadków. `tools/check-home-s10.ps1 -SelfTest`: kod 0.
- `tools/check-home-s10.ps1 -InjectHome -Targets edge -Out <temp>` (odmowa przed blokadą i pierwszym planem, bez MediaStation): `VERDICT could not run: -InjectHome over edge: … (DW-75) …`, kod 2.
- `Save-Screenshot` z `check-smoke.ps1` wyjęty z AST i uruchomiony offline: PNG 3840x2160.
- `node --check tools/probe-slow-netflix.mjs` kod 0; zły argument kod 1. Przebieg na bezgłowym Edge (`--remote-debugging-port=9333`, tymczasowy profil) z lokalnym serwerem i `--pattern '*127.0.0.1:18765/api/*' --hold-ms 2000 --seconds 12`: 1 attach, 5 wstrzymanych, 4 puszczone po 2002–2016 ms (piąte puścił `Fetch.disable` na końcu), strona zmierzyła 2005, 2016, 2019, 2021 ms, przed i po sondzie 2–5 ms.
- Zrzut bezgłowego Edge (1920x1080) z `tokens.css` i dwoma kafelkami o długich nazwach (z fokusem i bez): obie nazwy w jednej linii w szerokości kafelka, zakończone wielokropkiem; `%LOCALAPPDATA%\MediaStation\logs\tile-name-ellipsis-20261110.png` (poza repo).
**Evidence (sesja główna, ran on UM760, 2026-11-10):**
- Przed przebiegami: MediaStation nie działa, port 9224 wolny (bez osieroconego kiosku `netflix`), `foreground.lock` brak; port 9222 trzyma obcy proces (pid 1752), poza kontrolami.
- Po `AudioManagerCache`: `dotnet build` 0 ostrzeżeń, `AudioManagerCacheTests` 3/3.
- `tools/check-smoke.ps1 -Publish`: kod 0, `VERDICT PASS` (`smoke-evidence-20261110-132920`; bramka profilu w przebiegu 1, pominięta w 2); `watching-1.png` i `watching-2.png` 3840x2160 (DW-139). DW-163 nie wystąpił na żywo (bez `unexpectedScreen`/`errorScreen`); pokrywa go `check-run-entries.ps1`. `--smoke` nie uruchamia AudioRoutera (0 wpisów `audio*`), więc DW-174 sprawdza tracer.
- `tools/check-browserhost-tracer.ps1` (profil kontroli, 9224): kod 0, PASS (`browserhost-tracer-evidence-20261110-133047`), przeszedł przez `Wait-ForegroundLock` (DW-143). Log aplikacji w oknie przebiegu: `audioRuleApplied` x8, `audioSessionMuted` x4, bez `audioSessionFailed`/`audioUnavailable`, jedyny `warn` `appIconMissing` (DW-174 na prawdziwym COM).
- `tools/check-home-s10.ps1 -InjectHome -Targets edge`: kod 2, `VERDICT could not run: -InjectHome over edge: … (DW-75) …`, MediaStation nie wystartował.
- `tools/check-netflix-pause.ps1` (jeden przebieg na koncie, brief): kod 1, `VERDICT FAIL (1 problems)` (`netflix-pause-evidence-20261110-133137`). Jedyny problem to wykrycie DW-169 w 9c2: krok 2 wybrał kartę 2 (tytuł 2150 s, start 5 s, powrót na 5 s w kroku 9, `restore` offset 0), a `/watch/<karta 2>` w 9c2 zagrał tytuł 2003,29 s, więc kontrola zgłosiła problem i nie przewinęła obcego odcinka (`restore` null, `browseTitleRan` false). Wykluczony z werdyktu z nazwą (AGENTS.md): problem `browse title: … (DW-169)` kroku 9c2, DW-183. Poza nim kroki 1–10 bez problemów (`pageMessageRejected` 0, `errors` []), zamknięcie na zawieszonej stronie `closeResolved {timeout}` po 3008 ms, aplikacja kod 0.
- Po łatkach przeglądu (bez nowych przebiegów na koncie, brief): `dotnet test` 2911/2911; `web/` `npm run contracts`, `npm run typecheck` kod 0, `npm test` 51 plików, 1940 testów; `check-checks-module.ps1` i `check-run-entries.ps1` kod 0 w 5.1 i 7 (nowe `lock-required`, `lock-required-rule`); `check-dpad-verdict.ps1`, `check-watch-keys-prompt.ps1`, `check-dpad-title-steps.ps1`, `check-dpad-login-step.ps1` kod 0; `check-netflix-pause.ps1 -SelfTest` (183) i `check-home-s10.ps1 -SelfTest` kod 0; `node --check tools/probe-slow-netflix.mjs` kod 0 (implementujący: sonda na bezgłowym Edge kod 0 przy pasującym wzorcu, kod 1 przy wzorcu bez dopasowania).
- DW-68: 20 kolejnych przebiegów `dotnet test --project tests/MediaStation.Core.Tests --no-build --filter-method` dla `Stale_session_traffic_after_replacement_is_ignored` i `Setup_failure_on_reconnect_disposes_the_transport_and_keeps_trying` (5 przypadków na przebieg): 0 porażek.
- `tools/check-netflix-dpad.ps1` bez przebiegu: DW-179 zmienia tylko ścieżkę porażki panelu, pokrytą samotestem; DW-156 i inne obserwacje D-pada z Notes epiki bez nowego dowodu w tej budowie.

## Auto Run Result

Status: built (ran on UM760, 2026-11-10).

**Zmiana:** sweep wpisu 10 z 22 wpisów rejestru: 20 `done` (z tego DW-66, DW-68, DW-80, DW-82, DW-83, DW-108 już naprawione w `8d28305`, `e44b7dc`, `e75a180` i tylko zamknięte), DW-167 i DW-175 niepodjęte z powodem (Design Notes), nowe DW-182 (brak resetu `PSModulePath` w kilku kontrolach) i DW-183 (kontrola pauzy czerwona, gdy 9c2 trafi na inny odcinek).

**Pliki:**
- `src/MediaStation.Core/Contracts/Messages.cs` — dokumentacja `CdpLost` (DW-71).
- `src/MediaStation.App/Smoke/SmokeRunner.cs`, `tests/MediaStation.Core.Tests/BrowserHostTests.Smoke.cs` — licznik `Handled` i czekanie na obsłużony ekran przed `AdvanceTo` (DW-155).
- `src/MediaStation.App/Platform/Audio/AudioManagerCache.cs` (nowy), `CoreAudioSessionBackend.cs`, `tests/MediaStation.Core.Tests/AudioManagerCacheTests.cs` (nowy), `MediaStation.Core.Tests.csproj` — menedżer urządzenia, którego skan rzucił, zwalniany (DW-174).
- `tools/MediaStation.Checks.psm1` — `Note` bez BOM (DW-141), `Test-LockOwnerAlive` z `Win32_Process.CreationDate` (DW-138).
- `tools/check-browserhost-errors.ps1`, `-reconnect.ps1`, `-restart.ps1`, `-tracer.ps1`, `tools/check-moonlight-return.ps1`, `tools/check-home-s10.ps1` — `Wait-ForegroundLock`, przy zajętej blokadzie `VERDICT could not run`, kod 2 (DW-143).
- `tools/check-home-s10.ps1` — odmowa celów nad obcym oknem przy `-InjectHome` (DW-75), pliki bez BOM (DW-141).
- `tools/check-checks-module.ps1` — reguły `lock-required`, `state-protected-pid`, brak BOM w `note-file`.
- `tools/check-smoke.ps1`, `tools/check-run-entries.ps1` — zrzut w pikselach fizycznych (DW-139), cele OK ekranu poprzedniego (DW-163).
- `tools/check-netflix-pause.ps1` — porównanie długości tytułu w 9c2, `Test-BrowseTitleSeek`, luka `another title` (DW-169).
- `tools/check-netflix-dpad/steps-14-watch-keys.ps1`, `steps-16-17-home-restart.ps1`, `tools/check-netflix-dpad.ps1`, `tools/check-watch-keys-prompt.ps1` — znacznik `watch-panel:` zamiast `run aborted` (DW-179).
- `tools/probe-slow-netflix.mjs` (nowy) — sonda wolnego Netflixa (DW-164).
- `tools/spike-3-11.ps1` — plik bez BOM (DW-141).
- `web/page/drivers/fixture-ts-guard.test.ts` (nowy), `web/tsconfig.json` — strażnik `*.fixture.ts` (DW-173).
- `web/shell/src/tokens.test.ts` (nowy), `tokens.css`, `Tile.test.tsx` — tokeny wobec `DESIGN.md`, wielokropek `.tile__name` (DW-117).
- `_bmad-output/initiative-mediastation-mvp/deferred-work.md` — statusy, rezolucje, DW-182, DW-183.

**Przegląd:** 50 zgłoszeń (medium 9, low 30, false 10, maybe-false 1, high 0). Łatki: 28 wierszy (w tym 4 różne wpisy `medium`: kod 2 przy blokadzie, reguła `lock-required`, wzorzec tytułu strażnika `*.fixture.ts`, kod 1 sondy bez wstrzymania). Do `defer`: nic. Odrzucone z powodem w Review Triage Log: blind 3, 4, 11, 12, 13, 16, 17, 19, 20; edge 4, 7, 8, 9, 12, 13; intent 2, 3, 6, 7, 9, 10, 13.

**Follow-up review:** `true` — pierwsze przejście załatało dwa i więcej wpisów `medium`. Niezweryfikowane ryzyko: ścieżka zajętej blokady (`VERDICT could not run`, kod 2) w pięciu kontrolach i nowa reguła `lock-required` nie miały żywego przebiegu z trzymanym `foreground.lock` (pomiar pauzy nie jest zainstalowany), a nowe wyjście z kodem 1 sondy `probe-slow-netflix.mjs` nie biegło na Netfliksie.

**Weryfikacja:** Evidence wyżej: `dotnet test` 2911/2911, web zielony, wszystkie samotesty kontroli scalenia kod 0 w 5.1 i 7; żywo `check-smoke.ps1 -Publish` PASS (zrzuty 3840x2160), `check-browserhost-tracer.ps1` PASS (AudioRouter na prawdziwym COM bez `audioSessionFailed`), `check-home-s10.ps1 -InjectHome -Targets edge` kod 2 z DW-75, `check-netflix-pause.ps1` kod 1 wyłącznie przez wykrycie DW-169 (wykluczone z nazwą, DW-183).

**Ryzyka rezydualne:** DW-183 (Done when 1 epiki wymaga dwóch przebiegów kontroli pauzy z kodem 0, a karta 2 na koncie gra dziś w 9c2 inny odcinek); DW-175 i DW-167 otwarte; DW-174 na prawdziwym COM sprawdzony tylko na ścieżce bez porażki urządzenia. (Po niezależnym przeglądzie: DW-183 zamknięty, patrz niżej.)

## Independent review

Sesja „Review 12.10: Refactor sweep”, 2026-11-10, ran on UM760 (`MEDIASTATION`, `F7BSI`, `EliteMini Series`, sprawdzone na starcie). `bmad-review`, pełny przegląd diffu `bfaa4d6..affe304` (kod): adversarial (16), edge-case-hunter (13), verification-gap (6); structure i prose nie dotyczą (diff kodu). Niezależny od triażu budowy wyżej. Do tego zakres DW-183 z decyzji Build leada (Plan Change Log).

**Triaż** (A = adversarial, E = edge-case-hunter, V = verification-gap; nakładki zaznaczone `=`):
- A1 `[patch]` = E7: werdykt odmowy DW-75 i blokady nie trafiał do logu `$Out` — `Stop-CouldNotRun` w `check-home-s10.ps1` dopisuje go do `$Out`.
- A2 `[defer]` = E1: `lock-required` liczy wywołanie wewnątrz funkcji, a `check-smoke.ps1` czeka po teście „już działa” — DW-184 (zmiana żywej kontroli smoke; skutek dziś to kod 2 od razu, nie odebrany pierwszy plan).
- A3 `[defer]`: jawna lista kontroli w `lock-required` — w DW-184 (nowa kontrola wchodzi na listę w przeglądzie; budowa listy z AST to nowa heurystyka).
- A4 `[defer]`: pięć kontroli daje kod 1 przy „już działa”/profilu/porcie — DW-185 (zachowanie sprzed 12.10, poza DW-143).
- A5 `[patch]`: ścieżka zajętej blokady bez przebiegu — żywy przebieg z trzymanym lockiem (niżej) i reguła przypinająca kod 2 (V2). Część `ValidateRange(0, …)` `[reject]`: 1 min wystarczył do przebiegu, a 0 zmienia interfejs sześciu kontroli bez potrzeby.
- A6 `[patch]` = E6: notatka „started after the lock” przy braku czasu startu — tekst nazywa obie przyczyny. Zmiana zachowania na „zajęta” `[reject]`: decyzja (auto) budowy DW-138; prawdziwy właściciel (`pause-measure.ps1`, ten sam użytkownik) ma czytelne `StartTime`, więc do CIM nie dochodzi.
- A7 `[reject]`: `state-protected-pid` „przechodzi” w sesji z podwyższonymi uprawnieniami — kontrole scalenia biegną bez podwyższenia (tu: pid 4 nieczytelny, przypadek wykonany), a przypadek wypisuje linię „nie dotyczy”; osobny status to nowy kształt raportu dla jednego przypadku.
- A8 `[patch]`: `-InjectHome` bez `-Targets` kończy się samym `OK` — `Get-PassLine`: `OK (shell-hung only; edge, moonlight, desktop not run: DW-75)`. Brama `verify` wpisu 2 epic-osk `[defer]` — DW-187 (inny epik).
- A9 `[patch]`: teksty DW-169/DW-183 niezgodne z kodem — Update DW-169, DW-183 zamknięty z `resolution`, plan zgodnie.
- A10 `[patch]`: Implementation Notes DW-143 (`throw`) i Tasks DW-174 nieaktualne — sprostowania w miejscu.
- A11 `[patch]`: nagłówek sondy twierdził wynik na Netfliksie — tekst mówi, skąd był wynik (sonda 12.1), i nazywa ograniczenia; przebieg na Netfliksie `[defer]` DW-186.
- A12 `[defer]`: sonda nie łapie pierwszych żądań nowej przeglądarki — DW-186 (`Target.setAutoAttach`, nowa droga podłączenia).
- A13 `[patch]` = E9: kod 0 bez żądania puszczonego po `--hold-ms` — kod 1 przy `continued` 0. Porównanie `minHeldMs < holdMs` `[reject]`: `continued` liczy tylko żądania puszczone po odczekaniu `--hold-ms`, więc jest zawsze ≥ hold.
- A14 `[patch]` = E4: `-PreviousVisit` przy `lastScreen` spoza logu dawał cele o ekran za wcześnie — `$null`; przypadek `previous-visit-last-screen-not-logged`.
- A15 `[patch]`: cicha porażka DPI w `Save-Screenshot` — zero z `SetThreadDpiAwarenessContext` rzuca (`shotError`).
- A16 `[patch]`: strażnik `*.fixture.ts` — klucze `*name`, `*synopsis`, `*description` z listą zastępczą, 4 próbki. Tytuł w stałej i id innej długości `[reject]`: stała to łańcuch bez klucza tytułu, a reguła „każdy łańcuch” dałaby fałszywe trafienia na typach i id; zapisane w Update DW-173.
- E2 `[patch]` = V6: e2e zabijało fazę po 15 min przy zajętym locku — fazy dostają `-LockWaitMinutes` = 13.
- E3 `[patch]`: długość porównywana także, gdy nic nie zagrało — tylko po odtworzeniu (zmiana DW-183).
- E5 `[reject]`: sonda, która nie widzi panelu po down, mogłaby też uznać go za zamknięty — to ta sama sonda, której brak panelu krok już zgłasza problemem; zgadywanie stanu z pierścieni bez pomiaru zmienionego DOM; nieprawdopodobne.
- E8 `[patch]`: wyciek menedżera, gdy `RegisterSessionNotification` rzuci — `Activate` zwalnia go przed rzutem (Update DW-174).
- E10 `[reject]`: gałąź `watchKeysStopped` w zdaniu PASS D-pada jest praktycznie nieosiągalna — tylko tekst werdyktu, bez wpływu na kod wyjścia; zostaje dla przebiegu z wykluczonym krokiem 14 jako opis.
- E11 `[patch]`: komentarze kroku 14 mówiły o wykluczeniu `14c` — mówią o id `14` (14c nie ma `Enter-Step`).
- E12 `[patch]`: rezolucja DW-143 przeceniała `lock-required` — Update DW-143 nazywa ograniczenia i DW-184.
- E13 `[patch]`: DW-141 „dwa miejsca” — Update DW-141.
- V1 `[patch]`: wejście `check-home-s10.ps1` bez testu — `home-s10-inject-refusal` w `check-checks-module.ps1` (proces potomny, `LOCALAPPDATA` tymczasowy): kod 2, DW-75 na konsoli i w logu, bez katalogu blokady.
- V2 `[patch]`: kod 2 stopu blokady nieprzypięty — `lock-required` wymaga `exit 2` albo funkcji stopu kończącej się `exit 2`; 7 nowych sond (w tym `throw` i `exit 1` łapane).
- V3 `[patch]`: panel bez przypadków daleko od t0 i nieznanego stanu — `panel-stays-open-far`, `panel-state-unknown`, liczba problemów w `panel-stays-open`.
- V4 `[reject]`: automatyczny test kodu 1 sondy — repo nie uruchamia `tools/*.mjs` w testach, a harness to nowe narzędzie; kod 1 sprawdzony offline (niżej), przebieg na koncie w DW-186.
- V5 `[patch]`: względny `NoteFile` bez przypadku — `note-file-relative`.

`also_consider`: (1) blokada — żywy przebieg, kod 2 przypięty, e2e; (2) kod 1 sondy — offline tak, na Netfliksie nie (DW-186); (3) zachowanie produktu: `SmokeRunner.Handled` (DW-155) to tylko licznik po `Handle`, `AudioManagerCache` (DW-174) zmienia tylko zwalnianie menedżerów urządzenia, którego skan rzucił, plus łatka E8 — nic poza tym, co wpisy dopuszczają; (4) rezolucje DW zgodne z kodem po Update (DW-138, 139, 141, 143, 163, 164, 169, 173, 174, 179); (5) `-InjectHome` (DW-75) nie odbiera kontroli celu, której wpis wymagał: Home nad obcym oknem nie dało się wstrzyknąć przed 12.10 (przebieg był z założenia czerwony), zostaje w odbiorze na UM760, a kod 0 mówi teraz wprost, czego nie było (A8, DW-187).

**Verification (ran on UM760, 2026-11-10):**
- `dotnet test`: kod 0, 2911/2911. `dotnet publish src/MediaStation.App -c Release -r win-x64 --self-contained`: kod 0 (przed przebiegiem pauzy, ze zmianą E8).
- `web/` (lockfile bez zmian, więc bez `npm ci`): `npm run contracts`, `npm run typecheck` kod 0; `npm test` kod 0, 51 plików, 1941 testów.
- `tools/check-checks-module.ps1` i `tools/check-run-entries.ps1`: kod 0 w Windows PowerShell 5.1 i pwsh 7 (`lock-required`, `lock-required-rule`, `home-s10-inject-refusal`, `note-file-relative`, `previous-visit-last-screen-not-logged` PASS).
- `tools/check-dpad-verdict.ps1`, `check-watch-keys-prompt.ps1`, `check-dpad-title-steps.ps1`, `check-dpad-login-step.ps1`: kod 0 w 5.1 i 7; `check-watch-keys-prompt.ps1 -BreakCase` dla `panel-stays-open`, `panel-stays-open-far`, `panel-state-unknown`: kod 1 każdy.
- `tools/check-netflix-pause.ps1 -SelfTest` (186 przypadków) i `tools/check-home-s10.ps1 -SelfTest`: kod 0 w 5.1 i 7.
- `node --check tools/probe-slow-netflix.mjs` kod 0; `--port 9399 --seconds 2` (wolny port): kod 1, `no page on port 9399 within 2 s`; `--hold-ms -1`: kod 1.
- Zajęta blokada na żywo (bez konta Netflix): `foreground.lock` z pid własnego `ping -n 600`, `tools/check-browserhost-tracer.ps1 -LockWaitMinutes 1`: po 61 s `foreground.lock is held by the pause measurement; waiting`, `VERDICT could not run: foreground.lock still held after 1 minutes`, kod 2, MediaStation nie wystartował (0 procesów przed i po), folder dowodów nie powstał (stop przed nim); lock i proces usunięte.
- Jedyny żywy przebieg na koncie (DW-166): `tools/check-netflix-pause.ps1`, kod 0, `VERDICT PASS` po 5 min, `problems []` (`netflix-pause-evidence-20261110-152127`). 9c2: karta 1, 1009 s w kroku 2 i 1008,71 s w 9c2 (`length same`), przywrócenie z przesunięciem 0 (pozycja konta bez zmiany, DW-168), `browseTitleRan` true, luk brak. Droga „inny odcinek” nie zaszła (Netflix wybrał ten sam odcinek); pokrywa ją samotest. Przed przebiegiem: MediaStation nie działał, 9224 wolny, `foreground.lock` brak; brak ekranu `limit`.
- Innych żywych kontroli nie uruchamiano: łatki `check-smoke.ps1` (A14, A15) zmieniają tylko ścieżki porażki pokryte `check-run-entries.ps1`, a e2e i S10 sprawdzono offline i przebiegiem tracera z trzymaną blokadą.

**Nowe wpisy rejestru:** DW-184 (kolejność blokady w `check-smoke.ps1`, granice `lock-required`), DW-185 (kod 1 przy warunkach wstępnych pięciu kontroli), DW-186 (sonda wolnego Netflixa: przebieg na koncie, zimny start, workery), DW-187 (`verify` wpisu 2 epic-osk). Zamknięty: DW-183.
