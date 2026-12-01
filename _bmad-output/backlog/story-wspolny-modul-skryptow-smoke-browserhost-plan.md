---
title: 'Skrypty smoke BrowserHost korzystają ze wspólnego modułu'
type: refactor
ticket: '21'
created: '2026-12-01'
status: built
baseline_revision: '7a145fb585e49960e9c69dd2d6a6ca02e0ec53a7'
route: full
route_source: pinned
risk: low
review: thorough
review_source: pinned
lenses_ran: [blind-hunter, edge-case-hunter, verification-gap, intent-alignment]
review_loop_iteration: 0
followup_review_recommended: true
context: ['{project-root}/AGENTS.md']
warnings: []
deferred:
  - summary: >-
      Get-ProfileProcesses matches a profile directory by a loose wildcard, so a sibling folder with a shared prefix and a path with [ ] match wrongly.
    evidence: |-
      The match is `-like "*--user-data-dir=$ProfileDir*"` on the command line with quotes removed, as in the eight copies it replaced (verified identical at 7a145fb).
      `...\browserhost-check` also matches `...\browserhost-check-slow` (adopt: AppId and SlowAppId). Known and unchanged by this ticket (Design Notes).
    location: >-
      tools/MediaStation.Checks.psm1 (Get-ProfileProcesses)
    severity: low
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

Etap dev, 2026-12-01, maszyna ALDER (`ALDER`, płyta `B760 Pro RS/D4`, ustalona poleceniem z `AGENTS.md`). Baza `7a145fb585e49960e9c69dd2d6a6ca02e0ec53a7` jest przodkiem HEAD (`git merge-base --is-ancestor`, kod 0). Commit kodu: `68d44a2e42fd47597e7ba69e6594907f6e1858e2`.

**Zmiany.**
- `tools/MediaStation.Checks.psm1`: nowa `Get-ProfileProcesses -ProfileDir <dir> [-Processes <obiekty>]` (`ProfileDir` Mandatory, bez `AllowEmptyString`; dopasowanie i zwrot `@(...)` jak w kopiach); nazwa w `Export-ModuleMember`.
- 8 skryptów `tools/check-browserhost-{action,adopt,e2e,errors,reconnect,reload,restart,tracer}.ps1`: usunięta kopia; 16 miejsc wywołania przechodzi na `Get-ProfileProcesses -ProfileDir $profileDir` (action 1, adopt 2, e2e 1, errors 2, reconnect 2, reload 1, restart 4, tracer 3). Zmienne skryptów i import modułu bez zmian.
- `tools/check-checks-module.ps1`: `$browserHostMoved` (poza `$moved`), `import` oczekuje `Set-CheckContext` + `$moved` + `$browserHostMoved`; nowe wiersze `browserhost-copies`, `browserhost-copies-rule`, `get-profile-processes` (6 wierszy macierzy I/O: cudzysłów, bez cudzysłowu, inny profil, `$null`, domyślne źródło CIM dla nieużywanego profilu, pusty katalog), `missing-module` (5 skryptów); opis w nagłówku.

**Decyzje (auto), 2026-12-01.**
- Test "jedna zwrotka `.Count`" na pojedynczym `[pscustomobject]` pominięty: w Windows PowerShell 5.1 `.Count` takiego obiektu jest `$null`, w pwsh 7 jest 1. Kopie miały to samo zachowanie (`return @(...)` rozwija jeden element), a prawdziwe wiersze to `CimInstance`; zachowanie wywołujących bez zmian. Test sprawdza liczbę przez `@(...)` i `.Count` dla pustego wyniku.
- Czerwony wiersz `fetch-interceptor-live` w `tools/check-checks-module.ps1` nie wynika z tej zmiany: ten sam wiersz jest czerwony na bazie `7a145fb` (archiwum `tools/` z `git archive`, 5.1 i pwsh 7, ALDER). Test uruchamia headless Edge na porcie 9228 i Edge kończy się od razu (`ready True, exited True`). Dev go nie naprawia ani nie omija (poza zakresem; test sam uruchamia Edge, a przy `Live checks: off` żaden agent tego nie robi). Kryterium 1 ze skryptu (kod 0 `check-checks-module.ps1`) dlatego nie jest spełnione na tej maszynie z powodu stanu bazowego, a nie zmiany. Decyzja o tym wierszu należy do Ticket Lead. W Windows PowerShell 5.1 przy jednym przebiegu (log `b21-ccm-51-r2.log`; poprawione w niezależnym przeglądzie, wcześniej tu stało „pwsh 7”) zaszły dodatkowo czerwone `fetch-interceptor-live-holds-its-origin` i `-holds-file` (ten sam test Edge, niestabilny); w pozostałych przebiegach nie wystąpiły.

**Kryterium 1, różnice wersji.** Bez nowych różnic: 8 kopii `Get-ProfileProcesses` było identycznych (porównane na 7a145fb, patrz Design Notes); pozostałe 8 funkcji miały już jedną definicję (story 7.30).

**Verification record** (każde polecenie z korzenia worktree, ALDER). Pierwszy komplet biegł na `68d44a2e42fd47597e7ba69e6594907f6e1858e2` (kod). Po poprawkach z przeglądu (commit `ce148568c2ed715f685c0623e7909ad1d50372e1`, tylko `tools/MediaStation.Checks.psm1` w komentarzu i `tools/check-checks-module.ps1`) cały komplet biegł ponownie na `ce148568c2ed715f685c0623e7909ad1d50372e1`; tabela podaje ten bieg. Kody i wyniki biegu na `68d44a2` były takie same (z wierszami sprzed poprawek).

| Polecenie | Kod | Wynik |
|---|---|---|
| `powershell -NoProfile -ExecutionPolicy Bypass -File tools/check-checks-module.ps1` | 1 | PASS `import`, `browserhost-copies`, `browserhost-copies-rule`, `browserhost-profile-calls`, `browserhost-profile-calls-rule`, `get-profile-processes`, `get-profile-processes-cim`, `missing-module`; jedyny FAIL: `fetch-interceptor-live` (też na bazie 7a145fb) |
| `pwsh -NoProfile -File tools/check-checks-module.ps1` | 1 | jak wyżej (jedyny FAIL: `fetch-interceptor-live`, też na bazie) |
| te dwa polecenia na bazie `7a145fb` (archiwum `tools/`, `%TEMP%\b21-baseline`) | 1 i 1 | FAIL `fetch-interceptor-live` w 5.1 i 7 (+ `check-browser-arguments-match-source`: artefakt archiwum bez `src/`) |
| `powershell ... tools/check-run-entries.ps1` | 0 | — |
| `pwsh ... tools/check-run-entries.ps1` | 0 | — |
| `powershell ... tools/check-browserhost-e2e.ps1 -SelfTest` | 0 | `SELF-TEST PASS: ... each of 25 mutations fails exactly its own row.` |
| `pwsh ... tools/check-browserhost-e2e.ps1 -SelfTest` | 0 | jak wyżej |
| `powershell ... tools/run-all-check-selftests.ps1` (z korzenia repo) | 0 | `SELFTESTS PASS: 25 checks x 2 editions + node --test (2 files)`; `check-browserhost-{adopt,cdp-reset,e2e,errors,reconnect,restart,tracer}` PASS w 5.1 i 7 |
| `pwsh ... tools/run-all-check-selftests.ps1` (z korzenia repo) | 0 | jak wyżej |
| `Select-String -Path tools/check-browserhost-*.ps1 -Pattern '^\s*function\s+(...9 nazw...)\b'` | 0 | 0 trafień; w module 9 definicji (`browserhost-copies` PASS: każda dokładnie raz) |
| `git diff --stat 7a145fb585e49960e9c69dd2d6a6ca02e0ec53a7 -- src tests web` | 0 | pusty |
| `dotnet test --filter "Category!=Desktop"` | 0 | 5714 testów, 0 czerwonych; log `%TEMP%\mediastation-briefs\backlog-21-dev-test-2.log` (bieg 1 na `68d44a2`: `backlog-21-dev-test-1.log`, też 5714 / 0). Czerwonych testów brak. |

Logi przebiegów skryptów: `%TEMP%\mediastation-briefs\b21-*.log`. `check-browserhost-{action,reload}.ps1` nie mają `-SelfTest`, więc `run-all-check-selftests.ps1` ich nie uruchamia; pokrywa je `browserhost-copies` (AST) i parsowanie w `check-checks-module.ps1` (`parse` PASS).

**Live (not-applicable: live checks off).** Smoke'i tracer, reconnect, errors, adopt i restart na opublikowanym buildzie (domyślne parametry, `-Service`, `-EvidenceDir`): `not-applicable`, powód `live checks off`.

**Audyt macierzy I/O.** Wiersze 1–6: `get-profile-processes` (PASS w 5.1 i 7; domyślne źródło dodatkowo `get-profile-processes-cim`); wiersz 7 (brak modułu): `missing-module` (PASS w 5.1 i 7).

## Plan Change Log

## Review Triage Log

### 2026-12-01 — Review pass
- verdicts: 24 findings — high 0, medium 4, low 12, false 8, maybe-false 0
- findings:
  - `[low]` `[reject]` (Blind) pusty `-ProfileDir` odrzuca tylko wiązanie `Mandatory`; spacje przechodzą — spacje dają wzorzec `*--user-data-dir=  *`, który nic nie dopasowuje, więc nikt nie dostaje "wszystkich Edge"; skrypty zawsze podają prawdziwy katalog; poprawka to dodatkowy strażnik.
  - `[medium]` `[patch]` (Blind) nic nie pilnuje, że każde wywołanie podaje `-ProfileDir` — gołe `Get-ProfileProcesses` w skrypcie BrowserHost padłoby (Mandatory) dopiero w środku biegu na żywo, a `-SelfTest` tam nie sięga; dodane `browserhost-profile-calls` (AST) i `browserhost-profile-calls-rule`. Wspólna przyczyna z wierszem 19.
  - `[low]` `[defer]` (Blind) brak sondy dla katalogu-siostry o wspólnym prefiksie (`C:\p\a` i `C:\p\ab`), znaków wildcard (`[`, `]`), wielkości liter — zachowanie sprzed zmiany, opisane w Design Notes jako kandydat na osobny ticket; test przypięłby decyzję, której nikt nie podjął. Patrz `deferred`.
  - `[low]` `[reject]` (Blind) `missing-module` sprawdza tylko kod ≠ 0 i nazwę modułu, bez limitu czasu — to zakres kryterium 3 (kod ≠ 0 i czytelny błąd); proces dziecka kończy się na `Import-Module` w sekundę (próba na bazie i na ALDER); limit czasu to nowa złożoność (`Start-Process` + `WaitForExit`) za mało prawdopodobny przypadek.
  - `[low]` `[reject]` (Blind) `missing-module` obejmuje 5 skryptów z 8 — ticket i kryterium 2 wymieniają te pięć smoke'ów; `action` i `reload` nie mają `-SelfTest`, a `e2e` ma ten sam wiersz importu co reszta; lista z planu jest decyzją planu.
  - `[medium]` `[patch]` (Blind) `-Processes` jest parametrem publicznym, a ścieżka domyślna (CIM) sprawdzona tylko dla katalogu, którego nikt nie używa — zepsuty filtr zwracałby 0 i test by przechodził; dodane `get-profile-processes-cim` (kopia `cmd.exe` jako `msedge.exe` z katalogiem w wierszu poleceń; 1 trafienie dla katalogu, 0 dla innego). Wspólna przyczyna z wierszem 18.
  - `[low]` `[reject]` (Blind) ten sam callback `{ Get-ProfileProcesses -ProfileDir $profileDir }` w ośmiu skryptach; lepiej `-ProfileDir` w `Set-CheckContext` — decyzja planu (Design Notes, 2026-12-01 (auto)): `adopt` zmienia `$profileDir` w kroku 8, a reguła 7.30 zabrania niejawnego czytania zmiennych; zmiana projektu poza zakresem.
  - `[false]` `[reject]` (Blind) dwie definicje nie są opisane — Design Notes i komentarz w module podają, że skrypty innych epik mają własną, ściślejszą kopię (`Test-UsesProfile`), wymieniają je (Boundaries: `check-netflix-pause`, `-playback`, `-screens`, `bug23-monitor`, `check-netflix-dpad/helpers.ps1`) i wyjaśniają przesłanianie.
  - `[low]` `[patch]` (Blind) nazwa wiersza `browserhost-copies (N scripts)` zmienia się z liczbą skryptów, a kryterium wymaga wiersza `browserhost-copies` — nazwa bez liczby, liczba w `Detail`.
  - `[low]` `[patch]` (Blind) opisy błędów "1 of 0" czytają się odwrotnie — zmienione na "found N, expected M".
  - `[low]` `[reject]` (Blind) nagłówek bez własnej listy 9 funkcji; `$oneRow` daleko od użycia — nagłówek podaje je teraz w całości; kosmetyka.
  - `[false]` `[reject]` (Edge) `check-audio-tiles.ps1:727` i `check-osk-netflix.ps1:373` wołają `{ Get-ProfileProcesses }` bez własnej definicji — oba pożyczają `check-netflix-dpad/helpers.ps1` (`foreach ($borrowed ...)`), a ten definiuje `Get-ProfileProcesses` w zakresie skryptu po imporcie modułu, więc przesłania moduł; `Stop-Profile` nie biegnie przed pożyczeniem (recenzent sam pisze, że nic w diffie tak nie wywołuje).
  - `[low]` `[patch]` (Edge) przykład w nagłówku modułu pokazuje `-ProfileProcesses { Get-ProfileProcesses }` bez `-ProfileDir` — zmieniony na `{ Get-ProfileProcesses -ProfileDir $profileDir }`.
  - `[low]` `[defer]` (Edge) brak sondy dla siostry o wspólnym prefiksie i dla wildcardów w `-ProfileDir` — jak wiersz 3 (wspólna przyczyna, jedna pozycja w `deferred`).
  - `[false]` `[reject]` (Edge) `ParseFile` z `[ref]$null` ukrywa błędy składni, więc częściowe AST mogłoby ukryć kopię — wiersz `parse` w tym samym skrypcie parsuje każdy `tools/*.ps1` z listą błędów i jest PASS; skrypt z błędem składni nie przechodzi.
  - `[low]` `[reject]` (Edge) proces dziecka `missing-module` bez limitu czasu — jak wiersz 4.
  - `[false]` `[reject]` (Edge) twierdzenie planu "skrypty innych epik przesłaniają funkcję" nie dotyczy `check-audio-tiles` i `check-osk-netflix` — dotyczy: oba dostają własną kopię z `helpers.ps1` (patrz wiersz 12).
  - `[medium]` `[patch]` (Verification gap) domyślne źródło CIM sprawdzone tylko dla nieużywanego katalogu — jak wiersz 6; poprawka: `get-profile-processes-cim`.
  - `[medium]` `[patch]` (Verification gap) nic nie przypina, że wywołania w skryptach BrowserHost podają `-ProfileDir` — jak wiersz 2; poprawka: `browserhost-profile-calls` i `-rule`.
  - `[false]` `[reject]` (Verification gap, other) `check-osk-netflix.ps1` w gałęzi `-Target foreground` kończy się przed pożyczeniem `helpers.ps1` — recenzent: "nothing in the diff calls it on that path, so this is not a regression today"; `Stop-Profile` tam nie biegnie.
  - `[false]` `[reject]` (Intent) wymaganie 2 (biegi na żywo na buildzie Release) nie ma testu w diffie — nie ma być: `Live checks: off`, każda pozycja na żywo jest `not-applicable` (brief, `AGENTS.md`), a dowodem są samotesty i `-SelfTest` e2e z 25 mutacjami; odbiór w `fp-acceptance`.
  - `[false]` `[reject]` (Intent) wymaganie 3 sprawdzane w jednej edycji na bieg — `check-checks-module.ps1` biegnie w obu edycjach i każdy bieg uruchamia dziecko własną edycją; oba biegi PASS `missing-module`.
  - `[low]` `[reject]` (Intent) brak testu strony "znajduje moduł z innego katalogu" — pokrywa go `run-all-check-selftests.ps1` z korzenia repo (kryterium 4: katalog inny niż `tools/`, obie edycje, PASS); osobny test dublowałby go.
  - `[false]` `[reject]` (Intent) czytanie B (opis ticketu przestarzały: 8 z 9 funkcji już w module) — to czytanie planu (Intent, Problem); rozbieżności z diffem nie ma.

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

Etap dev (`bmad-build-auto backlog-21 full`), 2026-12-01, ALDER (`B760 Pro RS/D4`), gałąź `ticket/backlog-21-skrypty-smoke-browserhost-korzystaja-ze-wspolnego`, baza `7a145fb585e49960e9c69dd2d6a6ca02e0ec53a7`. Status końcowy: `built`.

**Zmiana.** `Get-ProfileProcesses -ProfileDir <dir> [-Processes <wiersze>]` ma jedną definicję w `tools/MediaStation.Checks.psm1` (eksport dodany); osiem skryptów `tools/check-browserhost-{action,adopt,e2e,errors,reconnect,reload,restart,tracer}.ps1` straciło kopię i podaje `-ProfileDir $profileDir` w 16 wywołaniach. Pozostałe 8 funkcji miało już jedną definicję (story 7.30). `tools/check-checks-module.ps1` ma nowe wiersze `browserhost-copies`, `browserhost-copies-rule`, `browserhost-profile-calls`, `browserhost-profile-calls-rule`, `get-profile-processes`, `get-profile-processes-cim`, `missing-module`.

**Commity.** `68d44a2e42fd47597e7ba69e6594907f6e1858e2` (kod), `ce148568c2ed715f685c0623e7909ad1d50372e1` (poprawki z przeglądu); plan w commicie z tym wpisem.

**Przegląd.** 24 uwagi (high 0, medium 4, low 12, false 8). Poprawione (`patch`): 2 wpisy medium (4 uwagi): wywołania bez `-ProfileDir` (AST `browserhost-profile-calls`) i domyślne źródło CIM (`get-profile-processes-cim`); 3 wpisy low (nazwa wiersza bez liczby, opis błędów, przykład w nagłówku modułu). Odłożone (`defer`): 1 pozycja low (dopasowanie katalogu przez wildcard, sprzed zmiany). Odrzucone: 12 uwag low/false z powodami w Review Triage Log.

**Weryfikacja.** Komplet poleceń z `## Verification` na `ce14856` (tabela w Implementation Notes): `check-run-entries`, `check-browserhost-e2e -SelfTest` (25 mutacji), `run-all-check-selftests` (5.1 i 7: `SELFTESTS PASS`), grep (0 definicji w skryptach, 9 w module), `git diff` `src tests web` pusty, `dotnet test --filter "Category!=Desktop"` 5714 / 0 czerwonych: wszystko kod 0. **Wyjątek:** `check-checks-module.ps1` kończy się kodem 1 w 5.1 i w pwsh 7 przez jeden wiersz `fetch-interceptor-live` (headless Edge na porcie 9228 kończy się od razu); ten sam wiersz jest czerwony na bazie `7a145fb`, więc to nie skutek zmiany. Wszystkie wiersze tej zmiany (`import` i siedem nowych) mają PASS. Kryterium 1 z listy AC (kod 0 tego skryptu) nie jest spełnione na ALDER z tego powodu; decyzję o wierszu podejmuje Ticket Lead (zob. Implementation Notes). Pozycje na żywo: `not-applicable`, powód `live checks off`.

**Follow-up review recommended: true.** Ryzyko bez niezależnego sprawdzenia: dwa wpisy medium poprawiono po przeglądzie nowym kodem testowym (reguła AST `browserhost-profile-calls` i test `get-profile-processes-cim` z kopią `cmd.exe` pod nazwą `msedge.exe`), który nie przeszedł osobnego przeglądu; test CIM zależy od czasu pojawienia się procesu w zapytaniu CIM (czeka do 10 s). Poprawki wg wpisów medium: 2 patched.

**Ryzyka resztkowe.** (1) `fetch-interceptor-live` jest niestabilny na ALDER (w jednym biegu 5.1 padły też `-holds-its-origin` i `-holds-file`); (2) smoke'i na buildzie Release (wymaganie 2) nie biegły: `live checks off`; (3) skrypty `check-audio-tiles` i `check-osk-netflix` wołają `Get-ProfileProcesses` bez argumentu i polegają na kopii z pożyczonego `helpers.ps1`, która przesłania moduł.

## Independent review

Etap review (`bmad-review`, pełny przegląd, bez wybranych soczewek), 2026-12-01, ran on ALDER (`ALDER`, płyta `B760 Pro RS/D4`, model `B760 Pro RS/D4`; ustalone poleceniem z `AGENTS.md`). Baza `7a145fb585e49960e9c69dd2d6a6ca02e0ec53a7` jest przodkiem HEAD (kod 0). Przegląd objął diff gałęzi do `master` (commity `68d44a2`, `ce14856`, `75fc679`); plan był `claims` tylko dla soczewki edge-case. Soczewki: adversarial (14 uwag), edge-case-hunter (10), verification-gap (3); razem 27 uwag. Najpierw sprawdzony kod dodany po przeglądzie dev: reguła AST `browserhost-profile-calls` i test `get-profile-processes-cim`.

**Triage.** Uwagi o tej samej przyczynie są w jednym wierszu (soczewki w nawiasie).

| # | Uwaga | Decyzja | Uzasadnienie / poprawka |
|---|---|---|---|
| 1 | `get-profile-processes-cim`: błąd `Copy-Item`, `Start-Process` lub CIM (AV, AppLocker, WMI) przerywa cały skrypt (zewnętrzny `try` nie ma `catch`), więc `missing-module` i podsumowanie nie biegną (edge, adv) | patch | Własny `catch`: błąd daje wiersz FAIL `could not run: ...`, kolejne przypadki biegną. |
| 2 | `taskkill` wraca przed zwolnieniem obrazu, `Remove-Item` z `SilentlyContinue` zostawia kopię `msedge.exe` w `%TEMP%` (edge, adv) | patch | `WaitForExit(5000)` po `taskkill`; folder, który zostaje, daje FAIL `left behind`. |
| 3 | Fałszywy `msedge.exe` żyje do 30 s; inne narzędzia, które listują `msedge.exe`, mogą go zobaczyć (edge, adv) | patch (część) / reject (reszta) | Kopia ginie zaraz po policzeniu (ok. 1 s). Reszta: przy `live checks off` nic nie liczy Edge równolegle, a `run-all-check-selftests.ps1` uruchamia skrypty po kolei. |
| 4 | Gałąź `chrome.exe` filtra CIM nie ma testu (verification-gap, adv) | patch | Drugi proces: kopia `cmd.exe` jako `chrome.exe` z własnym folderem; oba muszą dać 1 trafienie, inny folder 0. |
| 5 | `browserhost-profile-calls` przechodzi przy 0 znalezionych skryptów (edge) | patch | Warunek `$bhScripts.Count -gt 0`, liczba w `Detail`. |
| 6 | Wywołanie z modułem w nazwie (`MediaStation.Checks\Get-ProfileProcesses`) omija regułę (edge, adv) | patch | Nazwa bez kwalifikatora modułu; sondy reguły. |
| 7 | Reguła sprawdza tylko obecność `-ProfileDir`, nie argument: `$profilDir` (literówka), `$profilesRoot` (folder nadrzędny, pasuje do każdego profilu, także `netflix`), `''`, brak wartości przechodzą (edge, verification-gap, adv) | patch | Argument (`-ProfileDir $x` lub `-ProfileDir:$x`) musi być zmienną `$profileDir`; 9 nowych sond reguły (m.in. `$profilesRoot`, `$profilDir`, `''`, brak wartości). |
| 8 | Reguła zgłasza poprawne wywołania pozycyjne, splat i skrót `-Prof` (edge, adv) | reject | Forma nazwana jest wymagana celowo: jeden kształt wywołania łatwo sprawdzić, a FAIL podaje plik i linię. Sonda przypina, że wywołanie pozycyjne jest zgłaszane. |
| 9 | `[Parameter(Mandatory)]`: gołe wywołanie w hoście konsoli bez `-NonInteractive` czeka na wpisanie wartości, a nie rzuca wyjątku; twierdzenie z triage dev („padłoby”) jest nieścisłe (edge, adv) | patch | `ProfileDir` bez `Mandatory`; funkcja rzuca `Get-ProfileProcesses: -ProfileDir is required and must not be empty.` dla braku, pustej i białej wartości. Sondy: pusta, biała, brak. Wiersz macierzy I/O „Pusty katalog” daje teraz ten wyjątek, nie błąd wiązania parametru. |
| 10 | Wiersz „brak `CommandLine`” testuje `''`, nie `$null`: `New-ProcessRow` ma `[string]`, który zmienia `$null` w `''` (edge, claim) | patch | `New-ProcessRow` z `[object]`; osobne sondy `$null` i `''`. |
| 11 | `Get-NamedDefinitions` nie widzi `function script:Note` (prefiks zakresu), więc kopia z prefiksem omija `browserhost-copies` (adv) | patch | Prefiks `global:`/`script:`/`local:`/`private:` usunięty przed porównaniem; 2 sondy. |
| 12 | `-Processes $null` podany jawnie uruchamia zapytanie CIM (adv) | patch | Źródło CIM tylko gdy `-Processes` nie jest podany (`$PSBoundParameters`); sonda `-Processes $null` = 0. |
| 13 | `missing-module` sprawdza tylko nazwę pliku `MediaStation.Checks.psm1`, którą pokazuje też echo linii importu (adv) | patch | Wyjście musi zawierać pełną ścieżkę brakującego modułu obok kopii (białe znaki i `\|` usunięte, bo 5.1 łamie linię w środku ścieżki, a 7 dodaje margines `\|`; sprawdzone w obu edycjach). |
| 14 | `missing-module`: `Copy-Item` przy zmienionej nazwie skryptu przerywa cały skrypt; lista 5 skryptów na sztywno, bez `e2e` (adv) | patch (część) / reject (reszta) | `catch` dla każdego skryptu (FAIL z powodem). Lista: decyzja planu (kryterium 3 i ticket wymieniają te 5 smoke'ów). |
| 15 | Skrypty innych epik (`check-audio-tiles.ps1:727`, `check-osk-netflix.ps1:373`) wołają gołe `Get-ProfileProcesses` i polegają na kopii z pożyczonego `check-netflix-dpad/helpers.ps1`; nic tego nie pilnuje (verification-gap) | defer | Plan zabrania zmian w skryptach innych epik (Never). Dziś nie ma regresji: kopia z `helpers.ps1` przesłania moduł przed pierwszym wywołaniem. Po poprawce 9 brak tej kopii da wyjątek, nie czekanie na wpis. Kandydat na osobny ticket: reguła AST dla wszystkich `tools/*.ps1` (gołe wywołanie tylko gdy skrypt ma własną albo pożyczoną definicję). |
| 16 | `fetch-interceptor-live` w `check-checks-module.ps1` uruchamia headless Edge, a `live checks off` tego zabrania; kryterium 1 (kod 0) dlatego nie przechodzi (adv) | defer | Stan sprzed zmiany (czerwony na `7a145fb`). Decyzja Ticket Lead (auto, 2026-12-01): wiersz wyłączony z werdyktu, bez naprawy. Kandydat na osobny ticket: przełącznik, który pomija przypadki z Edge, gdy `live_checks` jest off. |
| 17 | Edycja niestabilnych `-holds-its-origin`/`-holds-file`: Implementation Notes mówiły „pwsh 7”, Ryzyka resztkowe „5.1” (adv) | patch | Log `b21-ccm-51-r2.log` pokazuje 5.1; Implementation Notes poprawione. |
| 18 | `## Auto Run Result` zaczyna się od `Status: ready-for-dev` przy `status: built` we frontmatter (adv) | reject | Sekcja to datowany zapis etapów; pierwszy wpis to stan etapu plan i jest prawdziwy dla tego etapu. Stan ticketu podaje frontmatter (`status: built`) i wpis etapu dev. |

Odłożone wcześniej przez dev (dopasowanie przez wildcard, siostra z tym samym prefiksem) zostaje w `deferred` bez zmian.

**Poprawki.** `tools/MediaStation.Checks.psm1` (`Get-ProfileProcesses`: wyjątek zamiast `Mandatory`, `-Processes` przez `$PSBoundParameters`) i `tools/check-checks-module.ps1` (wiersze `browserhost-copies-rule`, `browserhost-profile-calls`, `-rule`, `get-profile-processes`, `get-profile-processes-cim`, `missing-module` i nagłówek). Skrypty `check-browserhost-*.ps1` bez zmian. Commit: ten z tym wpisem.

**Weryfikacja** (ALDER, z korzenia worktree, na drzewie z poprawkami; logi w `%TEMP%\mediastation-briefs\`).

| Polecenie | Kod | Wynik |
|---|---|---|
| `dotnet test --filter "Category!=Desktop"` | 0 | 5714 testów, 0 czerwonych; log `backlog-21-review-test-1.log` |
| `powershell -NoProfile -ExecutionPolicy Bypass -File tools/check-checks-module.ps1` | 1 | PASS `import`, `browserhost-copies`, `-rule`, `browserhost-profile-calls`, `-rule`, `get-profile-processes`, `get-profile-processes-cim`, `missing-module` i każdy inny wiersz; jedyny FAIL: `fetch-interceptor-live` (wyłączony z werdyktu, stan bazowy, niestabilny); log `b21-review-ccm-51.log` |
| `pwsh -NoProfile -File tools/check-checks-module.ps1` | 1 | jak wyżej, jedyny FAIL `fetch-interceptor-live`; log `b21-review-ccm-7.log` |
| `powershell ... tools/check-run-entries.ps1` / `pwsh ...` | 0 / 0 | logi `b21-review-cre-51.log`, `-7.log` |
| `powershell ... tools/check-browserhost-e2e.ps1 -SelfTest` / `pwsh ...` | 0 / 0 | `SELF-TEST PASS: ... each of 25 mutations fails exactly its own row.` w obu |
| `powershell ... tools/run-all-check-selftests.ps1` / `pwsh ...` (z korzenia repo) | 0 / 0 | `SELFTESTS PASS: 25 checks x 2 editions + node --test (2 files) ... (0 failed runs)` w obu; logi `b21-review-selftests-51.log`, `-7.log` |
| `Select-String tools/check-browserhost-*.ps1` (9 nazw) | — | 0 definicji w skryptach, 9 w module |
| `git diff --stat 7a145fb… -- src tests web` | 0 | pusty |

Po biegach w `%TEMP%` nie ma folderów `check-checks-module-*` ani procesów `msedge.exe`/`chrome.exe` z `%TEMP%`.

**Live (not-applicable: live checks off).** Smoke'i tracer, reconnect, errors, adopt i restart na opublikowanym buildzie: `not-applicable`, powód `live checks off`.
