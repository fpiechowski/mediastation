---
title: 'Skrypty smoke BrowserHost korzystają ze wspólnego modułu'
type: refactor
ticket: '21'
created: '2026-12-01'
status: ready-for-dev
baseline_revision: '7a145fb585e49960e9c69dd2d6a6ca02e0ec53a7'
route: full
route_source: pinned
risk: low
review: ''
review_source: ''
lenses_ran: []
review_loop_iteration: 0
followup_review_recommended: false
context: ['{project-root}/AGENTS.md']
warnings: []
deferred: []
---

<intent-contract>

## Intent

**Problem:** Ticket mówi o 9 funkcjach skopiowanych do 5 skryptów `tools/check-browserhost-*.ps1`. Story 7.30 (2026-11-06) przeniosła już 8 z nich (`Wait-For`, `Stop-Profile`, `Set-Front`, `Send-Key`, `Save-Evidence`, `Note`, `Get-RunEntries`, `Add-Jsonl`) do `tools/MediaStation.Checks.psm1`. Została `Get-ProfileProcesses`: 8 identycznych kopii, po jednej w `check-browserhost-{tracer,reconnect,errors,adopt,restart,action,reload,e2e}.ps1`; każda czyta zmienną skryptu `$profileDir`.

**Approach:** Jedna definicja `Get-ProfileProcesses -ProfileDir <dir>` w module, z tym samym dopasowaniem co kopie. Skrypty BrowserHost usuwają kopie i przekazują `$profileDir` jawnie w każdym wywołaniu. `tools/check-checks-module.ps1` dostaje przypadki, które pilnują kryteriów 1 i 3.

## Boundaries & Constraints

**Always:**
- Maszyna: plan na ALDER (`ALDER`, płyta `B760 Pro RS/D4`). Dev identyfikuje maszynę ponownie przed weryfikacją i zapisuje ją w planie.
- Moduł i każdy zmieniony skrypt działają w Windows PowerShell 5.1 i w pwsh 7 (bez `?:`, `??`, `-Parallel`).
- Moduł nie czyta zmiennych wywołującego niejawnie (reguła 7.30): katalog profilu przychodzi parametrem.
- Werdykty, kody wyjścia, id kroków, teksty PROBLEM, parametry (także `-Service`, `-EvidenceDir`) i miejsca dowodów każdego skryptu zostają takie same.
- Import modułu zostaje w obecnej postaci: `Import-Module (Join-Path $PSScriptRoot 'MediaStation.Checks.psm1') -Force -DisableNameChecking`, po `$ErrorActionPreference = 'Stop'`.
- Live checks off: bez aplikacji, Edge, konta Netflix i bez `tools/check-*` live. Testy .NET tylko `dotnet test --filter "Category!=Desktop"`.

**Never:**
- Bez zmian w `src/`, `tests/`, `web/` i w wierszach macierzy E2E (`check-browserhost-e2e.ps1`, `Get-Requirements`).
- Nie zmieniać kopii `Get-ProfileProcesses` w skryptach innych epik (`check-netflix-pause.ps1`, `check-netflix-playback.ps1`, `check-netflix-screens.ps1`, `bug23-monitor.ps1`, `check-netflix-dpad/helpers.ps1`) ani pozostałych 7 funkcji powtórzonych w 3 skryptach.
- Nie dodawać `Get-ProfileProcesses` do listy `$moved` w `check-checks-module.ps1` (reguła „żaden `tools/*.ps1` nie definiuje”) — skrypty innych epik ją definiują.
- Nie dzielić `BrowserHost.cs`. Nie zmieniać `.nimbalyst/trackers/*` ani innych plików w `_bmad-output/backlog/`.

## I/O & Edge-Case Matrix

| Scenario | Input / State | Expected Output / Behavior | Error Handling |
|----------|--------------|---------------------------|----------------|
| Ścieżka w cudzysłowie | `-Processes` z `CommandLine` `msedge.exe "--user-data-dir=C:\p\a" --x` i `-ProfileDir C:\p\a` | proces jest w wyniku | brak |
| Bez cudzysłowu | `--user-data-dir=C:\p\a --x` | proces jest w wyniku | brak |
| Inny profil | `--user-data-dir=C:\q\b`, `-ProfileDir C:\p\a` | wynik pusty, `.Count` = 0 | brak |
| Brak `CommandLine` | `CommandLine = $null` | proces pominięty | bez wyjątku |
| Domyślne źródło | bez `-Processes`, `-ProfileDir` = nowy, nieużywany katalog w `%TEMP%` | zapytanie CIM o `msedge.exe`/`chrome.exe`, `.Count` = 0 | brak |
| Pusty katalog | `-ProfileDir ''` | wyjątek wiązania parametru (Mandatory) | skrypt kończy się błędem, nie zwraca wszystkich Edge |
| Brak modułu | skrypt skopiowany sam do folderu tymczasowego, start z `%TEMP%` z `-SelfTest` | kod ≠ 0, wyjście zawiera ścieżkę `...\MediaStation.Checks.psm1` | błąd `Import-Module` (stan bazowy: 5.1 i 7 dają kod 1) |

</intent-contract>

## Code Map

- `tools/MediaStation.Checks.psm1` -- `Set-CheckContext` (l. 62, klucz `ProfileProcesses` = callback), `Stop-Profile` (l. 204, woła callback; bez zmian), `Export-ModuleMember` (l. 1595). Tu dochodzi `Get-ProfileProcesses`.
- Kopie do usunięcia (identyczne, 3 linie): `check-browserhost-action.ps1:144`, `-adopt.ps1:232`, `-e2e.ps1:458`, `-errors.ps1:152`, `-reconnect.ps1:106`, `-reload.ps1:131`, `-restart.ps1:162`, `-tracer.ps1:125`. Treść: `return @(Get-CimInstance Win32_Process -Filter "Name='msedge.exe' OR Name='chrome.exe'" | Where-Object { $_.CommandLine -and $_.CommandLine.Replace('"', '') -like "*--user-data-dir=$profileDir*" })`.
- Wywołania do zmiany na `Get-ProfileProcesses -ProfileDir $profileDir`: callbacki `-ProfileProcesses { ... }` w `Set-CheckContext` (action:102, adopt:202, e2e:111, errors:109, reconnect:94, reload:100, restart:115, tracer:101); oraz adopt:238 (`Get-ProfileRoots`), errors:344 (`Get-ProfilePids`), reconnect:195, restart:168, 462, 467, tracer:186, 268.
- `tools/check-browserhost-adopt.ps1:1342` -- krok 8 zmienia `$profileDir` na profil `$SlowAppId`. Callback i wywołania czytają `$profileDir` w chwili wywołania, więc jawny argument zachowuje to zachowanie. Nie przenosić katalogu do `Set-CheckContext`.
- `tools/check-checks-module.ps1` -- `$moved` (l. 114), reguła kopii `Get-ModuleCopies` (l. 141–175), sprawdzenie eksportów `import` (l. 628–633: `$expected = Set-CheckContext + $moved`), przypadki `Stop-Profile` (opis l. 100), nagłówek z listą przypadków (l. 1–110), `Report -Name ... -Ok ... -Detail`.
- `tools/check-self-test-stubs.psd1` -- bez zmian (żaden self-test nie definiuje stubu `Get-ProfileProcesses`).
- `tools/run-all-check-selftests.ps1` -- uruchamia `-SelfTest` każdego `check-*.ps1` przez `Start-Process` bez `WorkingDirectory`, czyli z katalogu wywołującego. Uruchomiony z korzenia repo pokrywa start skryptów spoza `tools/`.
- `tools/check-browserhost-e2e.ps1 -SelfTest` -- stan bazowy (pwsh, ALDER, 7a145fb): kod 0, `SELF-TEST PASS: every row passes on the fixture and each of 25 mutations fails exactly its own row.`
- `_bmad-output/initiative-mediastation-mvp/tickets/epic-netflix-dpad/tickets/story-skrypty-tools-check-dziela-jeden-modu-powershell-zamiast-kop-plan.md` -- plan 7.30: reguły scalania 8 funkcji (Design Notes) i decyzja, że `Get-ProfileProcesses` zostaje w skryptach.

## Tasks & Acceptance

**Execution:**
- [ ] `tools/MediaStation.Checks.psm1` -- dodać `Get-ProfileProcesses` z `[Parameter(Mandatory)][string]$ProfileDir` i opcjonalnym `[object[]]$Processes` (seam testu; gdy nie podany, `Get-CimInstance Win32_Process -Filter "Name='msedge.exe' OR Name='chrome.exe'"`); dopasowanie dokładnie jak w kopiach (`$_.CommandLine -and $_.CommandLine.Replace('"', '') -like "*--user-data-dir=$ProfileDir*"`), zwrot `@(...)`; dodać nazwę do `Export-ModuleMember`; komentarz: jedna definicja dla skryptów BrowserHost, skrypty innych epik mają własną kopię, która ją przesłania -- kryterium 1.
- [ ] 8 skryptów `tools/check-browserhost-{action,adopt,e2e,errors,reconnect,reload,restart,tracer}.ps1` -- usunąć kopię; każde wywołanie z Code Map zmienić na `Get-ProfileProcesses -ProfileDir $profileDir`; nic poza tym -- kryterium 1 i 2.
- [ ] `tools/check-checks-module.ps1` -- (a) zbiór oczekiwanych eksportów w `import` = `Set-CheckContext` + `$moved` + `Get-ProfileProcesses` (osobna zmienna, np. `$browserHostMoved`, nie w `$moved`); (b) nowy `Report 'browserhost-copies'`: AST każdego `tools/check-browserhost-*.ps1` nie definiuje żadnej z 9 nazw ticketu, a AST modułu definiuje każdą dokładnie raz; z próbą reguły na krótkich źródłach (kopia liczy się, inna nazwa nie); (c) `Report 'get-profile-processes'`: wiersze macierzy I/O (cudzysłów, bez cudzysłowu, inny profil, `$null`, domyślne źródło, pusty katalog); (d) `Report 'missing-module'`: każdy z 5 skryptów (tracer, reconnect, errors, adopt, restart) skopiowany sam do nowego folderu w `%TEMP%`, uruchomiony hostem bieżącej edycji (`(Get-Process -Id $PID).Path`) z `-NoProfile -ExecutionPolicy Bypass -File <kopia> -SelfTest` i katalogiem roboczym `%TEMP%`; oczekiwane: kod ≠ 0 i wyjście zawiera `MediaStation.Checks.psm1`; folder usunięty w `finally`; (e) nagłówek: opis nowych przypadków -- kryteria 1 i 3, regresja.
- [ ] `_bmad-output/backlog/story-wspolny-modul-skryptow-smoke-browserhost-plan.md` -- w Implementation Notes: komendy z `## Verification`, każda z kodem wyjścia, edycją i commitem; ścieżki logów pełnych przebiegów testów i nazwy czerwonych testów.

**Acceptance Criteria:**
- Given drzewo po zmianie, when `tools/check-checks-module.ps1` biegnie w Windows PowerShell 5.1 i w pwsh 7, then każdy bieg kończy się kodem 0, a wiersze `browserhost-copies`, `get-profile-processes`, `missing-module` i `import` mają PASS.
- Given drzewo po zmianie, when ktoś liczy definicje (`Select-String tools/check-browserhost-*.ps1 -Pattern '^\s*function\s+(Wait-For|Stop-Profile|Set-Front|Send-Key|Save-Evidence|Note|Get-RunEntries|Get-ProfileProcesses|Add-Jsonl)\b'`), then wynik ma 0 trafień, a w `tools/MediaStation.Checks.psm1` każda z 9 nazw ma 1 definicję.
- Given drzewo po zmianie, when `tools/check-browserhost-e2e.ps1 -SelfTest` biegnie z korzenia repo w 5.1 i w pwsh 7, then każdy bieg kończy się kodem 0 i wypisuje `each of 25 mutations fails exactly its own row`.
- Given drzewo po zmianie, when `tools/run-all-check-selftests.ps1` biegnie z korzenia repo (katalog inny niż `tools/`) w 5.1 i w pwsh 7, then każdy bieg kończy się `SELFTESTS PASS` i kodem 0, a każdy wiersz `check-browserhost-*` ma PASS w obu edycjach.
- Given drzewo po zmianie, when `tools/check-run-entries.ps1` biegnie w 5.1 i w pwsh 7, then każdy bieg kończy się kodem 0.
- Given drzewo po zmianie, when `git diff --stat 7a145fb585e49960e9c69dd2d6a6ca02e0ec53a7 -- src tests web` biegnie, then wynik jest pusty, a `dotnet test --filter "Category!=Desktop"` kończy się kodem 0.

## Implementation Notes

## Plan Change Log

## Review Triage Log

## Design Notes

**Różnice wersji (kryterium 1).**
- `Wait-For`, `Stop-Profile`, `Set-Front`, `Send-Key`, `Save-Evidence`, `Note`, `Get-RunEntries`, `Add-Jsonl`: kopie scaliła story 7.30 (2026-11-06) według reguł w Design Notes jej planu (Code Map, ostatni wiersz). Dziś każda ma jedną definicję w module i zero w `check-browserhost-*.ps1` (sprawdzone na 7a145fb). Ten ticket ich nie zmienia.
- `Get-ProfileProcesses`: 8 kopii w `check-browserhost-*.ps1` jest identycznych (porównane na 7a145fb). Wersja w module = ta treść, z `$profileDir` jako parametrem. 2026-12-01 (auto)
- Skrypty innych epik mają inną wersję: dokładne dopasowanie katalogu przez `Test-UsesProfile` (`(?i)--user-data-dir=<escaped>(\s|$)`) na `Get-BrowserProcesses`. Moduł bierze wersję BrowserHost, bo kryterium 2 wymaga tego samego zachowania skryptów, a skrypty innych epik są poza zakresem. Ich kopie zostają i w swoich skryptach przesłaniają funkcję z modułu (definicja w skrypcie po imporcie wygrywa). 2026-12-01 (auto)
- Znany, niezmieniony skutek wersji BrowserHost: `-like "*...\browserhost-check*"` pasuje też do `...\browserhost-check-slow` (adopt: `$AppId` i `$SlowAppId`), a `[`/`]` w ścieżce działają jak wildcard. Zachowanie sprzed zmiany; kandydat na osobny ticket.

**Inne decyzje.**
- Katalog profilu jako jawny parametr, nie klucz `Set-CheckContext`: `adopt` zmienia `$profileDir` w kroku 8, a reguła 7.30 zabrania niejawnego czytania zmiennych wywołującego. 2026-12-01 (auto)
- Kryterium 3: obecny import już działa z każdego katalogu (`$PSScriptRoot`) i przy braku modułu kończy skrypt błędem `Import-Module`, który podaje pełną ścieżkę `MediaStation.Checks.psm1`, z kodem 1 w 5.1 i 7 (próba na ALDER, 7a145fb, kopia `check-browserhost-tracer.ps1` w `%TEMP%`). Bez własnego komunikatu: ten błąd jest czytelny; ticket dostaje regresję `missing-module`. 2026-12-01 (auto)
- `-Processes` to seam testu w stylu callbacków 7.30; wywołania produkcyjne go nie podają.

Przykład wywołania:

```powershell
Set-CheckContext -LogsDir $LogsDir ... -ProfileProcesses { Get-ProfileProcesses -ProfileDir $profileDir }
if ((Get-ProfileProcesses -ProfileDir $profileDir).Count -gt 0) { ... }
```

## Verification

Każdą komendę dev uruchamia z korzenia worktree i zapisuje w Implementation Notes z kodem wyjścia i commitem. Pełne wyjście każdego pełnego biegu testów idzie do pliku logu, który podaje brief etapu (`%TEMP%\mediastation-briefs\backlog-21-<etap>-test-<k>.log`).

**Commands:**
- `powershell -NoProfile -ExecutionPolicy Bypass -File tools/check-checks-module.ps1` -- expected: kod 0, PASS dla `browserhost-copies`, `get-profile-processes`, `missing-module`, `import`
- `pwsh -NoProfile -File tools/check-checks-module.ps1` -- expected: jak wyżej
- `powershell -NoProfile -ExecutionPolicy Bypass -File tools/check-run-entries.ps1` -- expected: kod 0
- `pwsh -NoProfile -File tools/check-run-entries.ps1` -- expected: kod 0
- `powershell -NoProfile -ExecutionPolicy Bypass -File tools/check-browserhost-e2e.ps1 -SelfTest` -- expected: kod 0, `each of 25 mutations fails exactly its own row`
- `pwsh -NoProfile -File tools/check-browserhost-e2e.ps1 -SelfTest` -- expected: jak wyżej
- `powershell -NoProfile -ExecutionPolicy Bypass -File tools/run-all-check-selftests.ps1` -- expected: kod 0, `SELFTESTS PASS`, każdy `check-browserhost-*` PASS w 5.1 i 7 (ok. 7 min)
- `pwsh -NoProfile -File tools/run-all-check-selftests.ps1` -- expected: jak wyżej
- `Select-String -Path tools/check-browserhost-*.ps1 -Pattern '^\s*function\s+(Wait-For|Stop-Profile|Set-Front|Send-Key|Save-Evidence|Note|Get-RunEntries|Get-ProfileProcesses|Add-Jsonl)\b'` -- expected: 0 trafień
- `git diff --stat 7a145fb585e49960e9c69dd2d6a6ca02e0ec53a7 -- src tests web` -- expected: pusty wynik
- `dotnet test --filter "Category!=Desktop"` -- expected: kod 0 (merge check; pełne wyjście do logu)

**Live (not-applicable: live checks off):**
- Smoke na opublikowanym buildzie Release: `tools/check-browserhost-tracer.ps1`, `-reconnect.ps1`, `-errors.ps1`, `-adopt.ps1`, `-restart.ps1`, każdy z domyślnymi parametrami oraz z `-Service` i `-EvidenceDir`; oczekiwane: kod 0 i dowody w tych samych miejscach co przed zmianą. Status: `not-applicable`, powód `live checks off`; zostają w odbiorze backlogu (`fp-acceptance`).

## Auto Run Result

Status: ready-for-dev
Etap plan (`bmad-build-auto backlog-21 full. Halt after planning.`), 2026-12-01, ran on ALDER (`ALDER`, płyta `B760 Pro RS/D4`), worktree `misty-mesa`, gałąź `ticket/backlog-21-skrypty-smoke-browserhost-korzystaja-ze-wspolnego`, baza `7a145fb585e49960e9c69dd2d6a6ca02e0ec53a7`.
Przebiegi w etapie plan (próby, bez zmian kodu): `pwsh -NoProfile -File tools/check-browserhost-e2e.ps1 -SelfTest` kod 0 (25 mutacji); kopia `check-browserhost-tracer.ps1` bez modułu, `-SelfTest` z `%TEMP%`: kod 1 w 5.1 i w pwsh 7, błąd `Import-Module` z pełną ścieżką modułu. Pełnych biegów testów (`dotnet test`, `npm test`) nie było, więc nie ma logu testów.
Halt po planowaniu, zgodnie z wywołaniem.
