---
title: 'Odroczenia medium z planów 3.2, 3.8, 3.11 i 3.14: test albo wpis DW (DW-455)'
type: chore
ticket: '7'
created: '2026-12-12'
status: built
baseline_revision: '12e118bcb00c8b368c7322b6740139b10d3dfa09'
route: full
route_source: pinned
risk: low
review: thorough
review_source: pinned
lenses_ran: [blind-hunter, edge-case-hunter, verification-gap, intent-alignment]
review_loop_iteration: 0
followup_review_recommended: false
context: []
warnings: []
deferred: []
---

<intent-contract>

## Intent

**Problem:** Plany 3.2, 3.8, 3.11 i 3.14 (epic-mapa-pokrycia) mają pięć odroczeń `medium` tylko w swoim front matter `deferred`. Żaden test ich nie pilnuje i żaden wpis DW ich nie zbiera, poza jednym (DW-455). Odroczenia: D1 (3.2) brak przypadków FAIL kroków 4-6 `check-release-package` i brak sprawdzenia `-Pids`/`-Since`; D2 (3.8) ścieżka could-not-run checków `action` i `reload` bez stałego testu; D3 (3.8) ścieżka wczesnego przerwania (`run aborted`, `lock`) czterech checków browserhosta bez testu; D4 (3.11) okablowanie kroków `check-install`, `-hotfix-driver`, `-update` sprawdzone tylko skryptem AST spoza repo; D5 (3.14) okablowanie kroków `check-audio-tiles` bez testu w repo.

**Approach:** Cztery odroczenia dostają test bez pulpitu: D1 przypadki self-testu `check-release-package` na szwie `-Io`; D2, D4 i D5 przypadki czystego checku `tools/check-checks-module.ps1` (bieg dziecka do wyjścia could-not-run i lint AST okablowania, każdy z przypadkiem reguły). D3 idzie do istniejącego DW-431 (ten sam powód: brak szwu `-Io`, koszt przypadku `lock`), z linią `Update`. DW-455 dostaje `status: closed`. Mapa się nie zmienia.

## Boundaries & Constraints

**Always:**
- Zmieniane pliki: `tools/check-release-package.ps1` (tylko `Invoke-SelfTest` i tekst `.DESCRIPTION` o liczbie przypadków), `tools/check-checks-module.ps1` (sześć nowych przypadków i ich funkcje), `_bmad-output/initiative-mediastation-mvp/deferred-work.md` (linia `Update` w DW-431, zamknięcie DW-455), ten plan.
- Nazwy nowych przypadków (dokładnie): self-test `check-release-package`: `steps: step 4 fails on a wrong ProductVersion`, `steps: step 4 fails on a FileVersion that is not a number`, `steps: step 4 fails on a FileVersion of another version`, `steps: no exe after unpacking fails steps 4 and 5`, `steps: step 5 fails on a --version timeout`, `steps: step 5 fails on a --version exit code`, `steps: step 5 fails on a wrong --version output`, `steps: step 6 fails on a log problem`, `steps: step 6 reads the log for the pid of --version since the run began`; `check-checks-module`: `browserhost-action-could-not-run`, `browserhost-reload-could-not-run`, `step-wiring`, `step-wiring-rule`, `audio-tiles-wiring`, `audio-tiles-wiring-rule`.
- Każdy przypadek działa w Windows PowerShell 5.1 i w pwsh 7 (bramka biegnie oba). Pliki `.ps1`: ASCII, bez BOM, CRLF w kopii roboczej jak dziś; kod, komentarze i wyjście po angielsku (ASD-STE100). Po każdej edycji `git diff --stat` (tylko twoje linie).
- Lint AST czyta prawdziwe pliki checków (`Parser::ParseFile`) i `$Steps` z ich literału; listę powodów kroków bierze z modułu (`& (Get-Module MediaStation.Checks) { $script:StepReasons }`), nie z kopii.
- Przypadki reguły (`*-rule`) zmieniają w pamięci tekst prawdziwego checku (zamiana ciągu, `Parser::ParseInput`) i oczekują co najmniej jednego problemu dla każdej mutacji oraz zera problemów dla tekstu bez zmiany. Mutacja, która nie zmienia tekstu (ciąg nie znaleziony), to `FAIL` przypadku reguły z nazwą mutacji.
- Bieg dziecka (D2): wzór przypadku `home-s10-inject-refusal` (`check-checks-module.ps1:1187-1203`): dziecko tej samej edycji, `LOCALAPPDATA` w folderze tymczasowym przywrócone w `finally`, `-MediaStation <tmp>\missing.exe -LogsDir <tmp>\logs`, folder usunięty na końcu.
- Wpisy DW: nowy wpis dostaje nagłówek `### DW-NEW-5.7-<k>: <title>` (k od 1), nigdy prawdziwy numer (reguła DW briefu; zastępuje „następny po najwyższym `DW-<n>`” z `verify` ticketu). Ten plan nie przewiduje nowego wpisu.

**Never:**
- Nie zmieniać żywej ścieżki żadnego checku (`Invoke-ReleaseCheck`, `New-ReleaseCheckIo`, `Assert-Steps` tylko z nowym parametrem opcjonalnym), ani plików `check-browserhost-*.ps1`, `check-install.ps1`, `check-hotfix-driver.ps1`, `check-update.ps1`, `check-audio-tiles.ps1` (mutacje z Tasks tylko w kopii roboczej i wracają przed commitem).
- Nie zmieniać `tools/coverage-map.json`, `tools/test-coverage-map.ps1`, `tools/run-gates.ps1`, `src/`, `tests/`, architektury, listy LiveOnly (`CheckInventoryTests.cs:17`), front matter `deferred` planów 3.2, 3.8, 3.11, 3.14. Nic dla DW-410.
- Nie dodawać przypadku `lock` (czeka 60-75 s na check i edycję) ani przypadku do `$desktopCases`. Nie uruchamiać aplikacji, Edge z oknem, żywych checków, testów `Category=Desktop`.

## I/O & Edge-Case Matrix

| Scenario | Input / State | Expected Output / Behavior | Error Handling |
|----------|--------------|---------------------------|----------------|
| D1 krok 4 | `New-FakeIo` z `GetVersionInfo`: `ProductVersion '1.2.4'`; potem `FileVersion 'abc'`; potem `FileVersion '1.3.3.0'` | kod 1, `STEP` = PASS,PASS,PASS,FAIL,PASS,PASS, `VERDICT FAIL`, dokładnie jedna linia `  PROBLEM:` z tekstem kroku 4 (`ProductVersion '1.2.4'`, `is not a version number`, `does not start with 1.2.3`) | `CASE FAIL` z wierszami szczegółu |
| D1 brak exe | `FileExists` = `$false` tylko dla ścieżki kończącej się na `MediaStation.exe` | kod 1, PASS,PASS,PASS,FAIL,FAIL,PASS; `GetLogProblems` nie wywołany (licznik wywołań 0) | jak wyżej |
| D1 krok 5 | `RunVersion`: `TimedOut $true`; potem `ExitCode 3`; potem `Stdout '1.2.4'` | kod 1, PASS,PASS,PASS,PASS,FAIL,PASS; linia problemu kroku 5 (`did not end within 30 s`, `exit code 3`, `printed '1.2.4'`) | jak wyżej |
| D1 krok 6 | `GetLogProblems` zwraca `@('a start entry of pid 4242')` | kod 1, PASS,PASS,PASS,PASS,PASS,FAIL | jak wyżej |
| D1 `-Pids`/`-Since` | `RunVersion` z `Pid 5151`; `GetLogProblems` zapisuje argumenty do tablicy z domknięcia | wszystkie PASS, kod 0; jedno wywołanie; `Pids` = dokładnie `@(5151)`; `LogsDir` = `C:\fake\logs`; `Since` to `DateTimeOffset` w `[t0 - 6 s, t0]`, gdzie `t0` = czas tuż przed biegiem | jak wyżej |
| D2 action / reload | dziecko `check-browserhost-action.ps1` (potem `-reload.ps1`) bez exe | kod 2; linie `STEP` = każdy id z `$Steps` (AST skryptu) w kolejności, każdy `COULD-NOT-RUN`; `Get-StepLineProblems` puste; dokładnie jedna linia `VERDICT could not run: MediaStation.exe not found:` po ostatniej linii `STEP` | `CASE FAIL` z kodem i wyjściem |
| D4 `step-wiring` | `check-install`, `check-hotfix-driver`, `check-update` na HEAD | 0 problemów (reguły w Design Notes) | `CASE FAIL`, szczegół `<plik>: <problem>` |
| D4 `step-wiring-rule` | tekst `check-install.ps1` z mutacjami W1-W5 (Design Notes) | każda mutacja ≥ 1 problem; tekst bez zmiany 0 | `CASE FAIL` z listą źle ocenionych mutacji |
| D5 `audio-tiles-wiring` | `check-audio-tiles.ps1` na HEAD | 0 problemów (reguły skryptu `3.14-wiring.ps1`) | `CASE FAIL`, szczegół problemów |
| D5 `audio-tiles-wiring-rule` | tekst `check-audio-tiles.ps1` z mutacjami A1-A4 (Design Notes) | każda mutacja ≥ 1 problem; tekst bez zmiany 0 | `CASE FAIL` z listą |

</intent-contract>

## Code Map

Maszyna planu: ALDER (host `ALDER`, płyta `B760 Pro RS/D4`), baza `12e118bcb00c8b368c7322b6740139b10d3dfa09`.

- `tools/check-release-package.ps1` -- `Invoke-SelfTest` (`:314-433`): `New-FakeIo -Override` (`:358-383`; klucze muszą być kluczami `New-ReleaseCheckIo`, blok dostaje `.GetNewClosure()`, więc zapis argumentów przez tablicę/`List` utworzoną przed `New-FakeIo`), `Invoke-FakeRun` (`:384-393`, `-LogsDir 'C:\fake\logs'`), `Assert-Steps` (`:394-404`; można dodać parametr opcjonalny `-Problem` = fragment jednej linii `  PROBLEM:`), `$allPass`/`$noRun` (`:405-406`). Nowe przypadki po `steps: bad version` (`:417`), przed licznikiem (`:419`). Logika kroków 4-6 (tylko do odczytu): `:249-297`; tekst problemu z `Add-Step`. `.DESCRIPTION` `:30-37`: „The nine cases `steps: ...`” → „The eighteen cases”. Dziś `SELFTEST PASS: 27 cases`, po zmianie 36; żaden plik poza planami nie pilnuje tej liczby.
- `tools/check-checks-module.ps1` -- `Report` (`:214-218`, `Write-CaseResult` z jednym ledgerem); wzór lintu z przypadkiem reguły: `lock-required` / `lock-required-rule` (`:963-998`), `preconditions-could-not-run` (`:1024-1056`); wzór biegu dziecka: `home-s10-inject-refusal` (`:1187-1203`). Moduł ładowany w całości dopiero w sekcji `--- Import. ---` (`:1205-1208`); nowe przypadki stoją po niej albo importują `Get-StepLineProblems` przez `-Function`. Nie dodawać ich do `$desktopCases` (`:196-199`).
- `tools/check-browserhost-action.ps1`, `tools/check-browserhost-reload.ps1` -- tylko do odczytu; brak exe = pierwsze wyjście could-not-run (`action.ps1:321`, `reload.ps1:308`), przed `Wait-ForegroundLock`, bez procesu i bez zapisu pliku; `Write-MissingSteps` (`action:124`, `reload:123`). Plan 3.8 (AC 3, `## Verification`) uruchomił to samo ręcznie: 5 linii `STEP` (action), 4 (reload).
- `tools/check-install.ps1` (`$Steps = @('0'..'7')`, `:84`; pary `:496-697`), `tools/check-hotfix-driver.ps1` (`'0'..'8'`, `:78`; `:505-690`), `tools/check-update.ps1` (12 kroków, `:104`; `:1110-1389`, krok `G` w `if ($GitHub)`, `Z` w `finally`) -- tylko do odczytu. Wzór kroku: `[void]$stepsBegun.Add('<id>')` … `Complete-Step -Failures $failures -Name '<id> <opis>' -Found <zmienna>` i zaraz po nim `Save-StepResult -Id '<id>' -Found <ta sama zmienna>`. Krok `0` nie ma znacznika ani `Save-StepResult`. `Stop-CouldNotRun` z `-StepReason`: `$lockReason` → `'lock'`, `$preflight` → `'busy'`; hotfix-driver `:481`, `:484` bez powodu (zamierzone).
- `tools/check-audio-tiles.ps1` -- tylko do odczytu; `$Steps` 10 kroków (`:126`), `Start-PassPart`/`Complete-PassPart` (`:901-912`), `Stop-CouldNotRun` (`:921`).
- `C:\Users\fpiec\AppData\Local\Temp\mediastation-briefs\3.14-wiring.ps1` (86 linii, spoza repo) -- źródło reguł D5; przenieść do repo jako funkcję w `check-checks-module.ps1` (`Write-Host`/`exit` → lista problemów). `3.11-wiring.ps1` (ten sam folder) -- źródło D4, ale słabsze (tylko sąsiad `Complete-Step` daje błąd). Oba skrypty na bazie: `WIRING PASS` i `wiring problems: 0` (bieg planu, niżej).
- `tools/MediaStation.Checks.psm1` -- tylko do odczytu; `$script:StepReasons` (`:1601`), `Get-StepLineProblems`, `Write-CaseResult` (`:1681-1697`).
- `tools/run-gates.ps1` -- tylko do odczytu; self-testy → `inventory\cases.jsonl` z `runner: selftest`; `check-checks-module -NoDesktop` jako czysty check → `runner: check` (`:216`, `:73-75`), obie edycje.
- `_bmad-output/initiative-mediastation-mvp/deferred-work.md` -- DW-431 (`:4688-4696`, low, open, właściciel `epic-zywy-bieg-raz-na-epike`), DW-455 (`:4920-4928`).

## Tasks & Acceptance

**Execution:**
- [x] `tools/check-release-package.ps1` -- 9 przypadków D1 z Boundaries i matrycy, w `Invoke-SelfTest`; `.DESCRIPTION` z nową liczbą -- zamyka D1.
- [x] `tools/check-checks-module.ps1` -- przypadki `browserhost-action-could-not-run` i `browserhost-reload-could-not-run` (wiersz D2) -- zamyka D2.
- [x] `tools/check-checks-module.ps1` -- funkcja `Get-StepWiringProblems -Ast -Label` (reguły R1-R5), przypadki `step-wiring` (trzy checki) i `step-wiring-rule` (W1-W5) -- zamyka D4.
- [x] `tools/check-checks-module.ps1` -- funkcja `Get-AudioTilesWiringProblems -Ast` (port `3.14-wiring.ps1`), przypadki `audio-tiles-wiring` i `audio-tiles-wiring-rule` (A1-A4) -- zamyka D5.
- [x] Mutacje M1-M4 (Verification) tylko w kopii roboczej; po każdej bieg i zapis; potem `git restore` i `git diff --stat` bez mutacji.
- [x] `_bmad-output/initiative-mediastation-mvp/deferred-work.md` -- DW-431: linia `Update 2026-12-12 (auto), Dev 5.7, ran on <maszyna>:` (zakres obejmuje odroczenie D3 planu 3.8, ocenione tam `medium`; ścieżka could-not-run `action`/`reload` ma od 5.7 przypadki D2; status i severity bez zmian). DW-455: `status: closed` i linia `Update` z tabelą decyzji w skrócie, odnośnikiem do tego planu i SHA commitu.
- [x] ten plan -- `## Verification`: każda komenda, kod wyjścia, commit, ścieżka logu, nazwy czerwonych testów.

**Acceptance Criteria:**
- Given gałąź, when `pwsh -NoProfile -File tools/check-release-package.ps1 -SelfTest` i `powershell -NoProfile -File tools/check-release-package.ps1 -SelfTest`, then oba kody 0, `SELFTEST PASS: 36 cases`, linia `CASE PASS` dla każdej z 9 nowych nazw.
- Given gałąź, when `pwsh -NoProfile -File tools/check-checks-module.ps1 -NoDesktop` i to samo w `powershell`, then oba kody 0 i `CASE PASS` dla każdej z 6 nowych nazw.
- Given mutacja M1-M4 w kopii roboczej, when komenda z Verification, then kod różny od 0 i `CASE FAIL` przypadku z tabeli M; po `git restore` kod 0.
- Given gałąź, when bramka (Verification), then `GATE PASS`, kod 0, `MAP covered=33 live-only=252 gap=0`, `MAPTEST PASS`; `cases.jsonl` ma `PASS` w edycjach `5.1` i `7` dla 9 nazw `runner: selftest` (`check: check-release-package`) i 6 nazw `runner: check` (`check: check-checks-module`).
- Given gałąź, when `git diff --stat 12e118bcb00c8b368c7322b6740139b10d3dfa09 -- src tests tools/coverage-map.json tools/run-gates.ps1 tools/test-coverage-map.ps1 tools/check-browserhost-*.ps1 tools/check-install.ps1 tools/check-hotfix-driver.ps1 tools/check-update.ps1 tools/check-audio-tiles.ps1`, then wynik pusty; `git diff 12e118bc… -- tools/check-release-package.ps1` zmienia tylko `Invoke-SelfTest` i `.DESCRIPTION`.
- Given `deferred-work.md`, when czytam DW-455 i DW-431, then DW-455 ma `status: closed` i odnośnik do tego planu; DW-431 ma nową linię `Update` z D3.

## Implementation Notes

Dev 5.7, 2026-12-12, ALDER (`B760 Pro RS/D4`). Commit testów `514e42980e750d7f968570e95b43c81f6c10144c`; zmiana `deferred-work.md` w commicie końcowym.

- `tools/check-release-package.ps1` (tylko `Invoke-SelfTest` i `.DESCRIPTION`): 9 nowych przypadków `steps: ...` (36 razem). `Assert-Steps` dostał trzy parametry opcjonalne: `-Problem` (fragment dla każdej linii `  PROBLEM:`, po kolei i bez nadmiarowych), `-Extra` i `-ExtraDetail` (jeden dodatkowy fakt przypadku: licznik wywołań `GetLogProblems` w przypadku „no exe”, argumenty `GetLogProblems` w przypadku `-Pids`/`-Since`). Dzięki `-Extra` nie ma dziesiątego i jedenastego przypadku, więc liczba to dokładnie 36.
- Decyzja: `New-FakeIo` nie zamyka drugi raz bloków z `-Override`. Powód: `GetNewClosure()` wołane z `New-FakeIo` zastępuje zmienne wołającego i blok z własnym `.GetNewClosure()` gubił `$logArgs` (`null-valued expression`; zmienna `$script:` też nie pomagała). Bloki domyślne dalej są zamykane. Skutek uboczny: przypadek `steps: step 2 fails` ma teraz naprawdę `$upper` (wielkie litery hex), a nie pustą wartość; dalej kończy się `FAIL` kroku 2 z tego samego powodu co zamierzony.
- `tools/check-checks-module.ps1`: 6 nowych przypadków po sekcji importu, przed liniami `NODESKTOP`/`DEFERRED`. `Invoke-NoExeChild` (dziecko tej samej edycji, `LOCALAPPDATA` w folderze tymczasowym przywrócone w `finally`, `-MediaStation <tmp>\missing.exe -LogsDir <tmp>\logs`) i `Get-NoExeProblems` dla D2: oprócz wiersza matrycy przypadek sprawdza, że dziecko nie zostawiło żadnego pliku w `LOCALAPPDATA`. `Get-StepWiringProblems` (R1-R5; powody z `$script:StepReasons` modułu), `Get-AudioTilesWiringProblems` (port `3.14-wiring.ps1`), `Get-WiringRuleProblems` (mutacja w pamięci: pierwsze wystąpienie ciągu, oczekiwana liczba wystąpień, tekst bez zmiany daje 0 problemów).
- Mutacje reguły: W1-W5 na `check-install.ps1`, A1-A4 na `check-audio-tiles.ps1`. A2 trafia w dwa wystąpienia `Complete-PassPart -Id 'home'` i usuwa pierwsze (plan: „jedno”). A4 to wariant „usunięte”, bez wariantu „przeniesione” (plan dopuszcza jedno z dwóch).
- Mutacje M1-M4 (Verification) w kopii roboczej po commicie testów, każda cofnięta przez `git restore`. Pierwszy bieg M1 cofnięto przed commitem i stracił niezatwierdzone zmiany `check-release-package.ps1`; zostały odtworzone i zatwierdzone, a M1-M4 powtórzono po commicie. Pierwszy bieg M2 zmienił `exit 2` w komentarzu, nie w funkcji, więc nic nie zmienił; powtórzony na właściwej linii. Wynik: `_logs`: `C:\Users\fpiec\AppData\Local\Temp\mediastation-briefs\5.7-dev-mutations.log`.
- Zaobserwowano raz, w pierwszym biegu M3, czerwony `edge-only-runs-the-seven-cases` (`fetch-interceptor-live-cleanup`: „a process of the live case is still alive”); powtórzony bieg M3 go nie pokazał. Nie jest to zmiana tego ticketu (bez zmian w `src/`, `web/`, `MediaStation.Checks.psm1`).

## Plan Change Log

## Review Triage Log

### 2026-12-12 — Review pass
- verdicts: 29 findings — high 0, medium 0, low 20, false 9, maybe-false 0
- findings (kolejność: Blind Hunter, Edge Case Hunter, Verification Gap, Intent Alignment):
  - `[low]` `[reject]` Blind 1: dziecko `Invoke-NoExeChild` bez limitu czasu — dziecko czeka (240 min) albo uruchamia aplikację tylko po regresji kolejności preflight; naprawa (Start-Process z zabiciem) to nowa złożoność, a wzór `home-s10-inject-refusal` jej nie ma.
  - `[false]` `[reject]` Blind 2: „no file made” sprawdza tylko `LOCALAPPDATA`, parametry `-LogsDir` mogą nie istnieć — oba skrypty budują ścieżki z `$env:LOCALAPPDATA` (action:102-110, reload) i mają `-MediaStation` i `-LogsDir`; przypadki przechodzą.
  - `[low]` `[patch]` Blind 3: `Get-NoExeProblems` rzuca przy pustym wyjściu dziecka (`0..-1`) — poprawione pętlą `for` (commit `17a7fdf0711f8106c62e51faf11c152cd21d6b76`).
  - `[false]` `[reject]` Blind 4: R4 nie wymaga `-StepReason` w każdym `Stop-CouldNotRun` — `check-hotfix-driver.ps1:481,484` świadomie nie mają powodu (plan, Code Map); wymóg zepsułby czysty tekst.
  - `[low]` `[reject]` Blind 5: lista powodów modułu bez straży — moduł jest zaimportowany wcześniej, a przypadek `import` kończy bieg przy błędzie; pusta lista dałaby czerwone `step-wiring`.
  - `[low]` `[reject]` Blind 6: mutacje W1-W5 tylko na `check-install`, bez R2, `-Found` i nie-literału — plan wylicza W1-W5 i A1-A4 (Design Notes); dalsze mutacje to dodatkowy zakres.
  - `[low]` `[reject]` Blind 7: `Get-AudioTilesWiringProblems` ma liczby wpisane na sztywno — to port reguł `3.14-wiring.ps1` (plan: „te same reguły”); zmiana skryptu ma wtedy czerwony przypadek z liczbą w komunikacie.
  - `[low]` `[reject]` Blind 8: pomocnik AST nie obsługuje `-Id:'x'`, napisu rozwijanego, `$script:Steps` — checki używają prostej postaci; regresja daje czerwony przypadek, nie fałszywe zielone.
  - `[low]` `[reject]` Blind 9: okno `Since` w `[t0-6 s, t0]` jest kruche — to okno z planu (matryca); margines to 5 s, a przypadek trwa milisekundy.
  - `[false]` `[reject]` Blind 10: mapa pokrycia i bramka mogą pinować liczby przypadków — `coverage-map.json` nie ma pozycji dla nowych nazw (plan, Design Notes); testy `.cs` czytają liczbę tylko jako minimum (`MinimumCases`) i z listy; bramka tego biegu potwierdza.
  - `[low]` `[reject]` Blind 11: `New-FakeIo` traktuje bloki `-Override` inaczej niż domyślne — komentarz w kodzie opisuje umowę; dotychczasowe bloki nie przechwytują zmiennych.
  - `[low]` `[patch]` Blind 12: DW-431 bez powodu severity `low` dla D3 (ocenionego `medium` w 3.8) — dopisany powód i właściciel w linii `Update` (commit `17a7fdf0711f8106c62e51faf11c152cd21d6b76`); reszta zarzutów tego punktu (DW-455 bez odsyłacza do DW-431, „eighteen” a 36, styl) nieprawdziwa: linia DW-455 wskazuje DW-431, 18 to przypadki `steps:` a 36 to wszystkie.
  - `[low]` `[reject]` Blind 13: `-Problem` porównuje podciąg i kolejność — fragmenty są długie i odróżniają przypadki; ścisły tekst to kruchość bez zysku.
  - `[low]` `[patch]` Edge 1: ten sam błąd co Blind 3 (`0..-1`) — ta sama poprawka.
  - `[low]` `[reject]` Edge 2: brak limitu czasu dziecka — jak Blind 1.
  - `[low]` `[reject]` Edge 3: moduł niezaładowany lub załadowany dwa razy — jak Blind 5.
  - `[low]` `[reject]` Edge 4: `Get-CommandArgText` i `-Id:'x'` — jak Blind 8.
  - `[low]` `[reject]` Edge 5: `Get-StepsLiteral` zbiera też zagnieżdżone napisy — jak Blind 8; `$Steps` tych checków to płaskie listy napisów.
  - `[low]` `[reject]` Edge 6: powtórzony id w `$Steps` — hipotetyczne; `Write-StepResult` z ledgerem rzuca na drugą linię kroku.
  - `[low]` `[reject]` Edge 7: brak `-Reason` przy oczekiwanym `''` daje problem — port reguły skryptu; wszystkie sześć bloków ma `-Reason` jawnie.
  - `[low]` `[reject]` Edge 8: okno `Since` — jak Blind 9.
  - `[low]` `[reject]` Edge 9: `New-FakeIo` bez zamknięcia override — jak Blind 11.
  - `[low]` `[patch]` Verification Gap 1 (Other findings): `0..-1` w `Get-NoExeProblems` — ta sama poprawka.
  - `[false]` `[reject]` Intent 1: D4 i D5 sprawdzają tekst skryptu, nie jego bieg — intencja mówi o okablowaniu „sprawdzonym tylko skryptem AST”; diff przenosi ten skrypt do repo.
  - `[false]` `[reject]` Intent 2: D2 pokrywa tylko wyjście przy braku exe — taki jest zakres D2; `run aborted` i `lock` to D3 w DW-431.
  - `[false]` `[reject]` Intent 3: D1 działa na faktach z `-Io` — taki jest zakres D1; kroki 4-6 zostają `live-only` w mapie (Design Notes).
  - `[false]` `[reject]` Intent 4: `Assert-Steps` dostał trzy parametry opcjonalne (nie jeden), `New-FakeIo` nie zamyka bloków `-Override` — oba w `Invoke-SelfTest`, bez zmiany żywej ścieżki; opisane w Implementation Notes.
  - `[false]` `[reject]` Intent 5: odstępstwa A2 (dwa wystąpienia, usunięte pierwsze), A4 (tylko „usunięte”), W1-W5 tylko na `check-install` — plan dopuszcza „albo” w A4, A2 zapisane w Notes, W1-W5 wyliczone w planie.
  - `[false]` `[reject]` Intent 6: nie potwierdzono przez oględziny, że port zgadza się z `3.14-wiring.ps1` i że skrypty drukują jedną linię VERDICT — oba skrypty dały `WIRING PASS` na bazie (plan, Record), a przypadki D2 liczą linie na prawdziwym biegu.

## Design Notes

**Tabela decyzji (verify 1 ticketu; 2026-12-12 (auto), plan 5.7):**

| Odroczenie | Decyzja | Powód |
|---|---|---|
| D1 (3.2): brak FAIL kroków 4-6 `check-release-package`, `-Pids`, `-Since` | test: 9 przypadków `steps: ...` self-testu `check-release-package` (nazwy w Boundaries) | Szew `-Io` już jest; przypadek kosztuje milisekundy. Liczby przypadków nie pilnuje żaden test (tylko plany). |
| D2 (3.8): could-not-run `action` i `reload` bez stałego testu | test: `check-checks-module#browserhost-action-could-not-run`, `#browserhost-reload-could-not-run` | Wyjście przed blokadą, bez aplikacji, Edge i zapisu pliku (wzór `home-s10-inject-refusal`); oba checki zostają na liście LiveOnly, bo przypadek nie jest ich `-SelfTest`. |
| D3 (3.8): wczesne przerwanie (`run aborted`, `lock`) czterech checków | DW: DW-431 (linia `Update`) | Ta sama przyczyna i zakres, co DW-431 („Dotyczy też checków 3.8-3.19”). Część `lock` kosztuje 60-75 s na check i edycję (ok. 8 min bramki dla 4 checków w 2 edycjach); przyrost ponad 2 min wymaga decyzji Epic Leada (Notes epiki, „czas bramki”). Część `run aborted` potrzebuje prawdziwego exe (a `action` także sieci) — żywy bieg. Właściciel DW-431: `epic-zywy-bieg-raz-na-epike`. |
| D4 (3.11): okablowanie `check-install`, `-hotfix-driver`, `-update` tylko skryptem spoza repo | test: `check-checks-module#step-wiring`, `#step-wiring-rule` | Wzór jest regularny (pary `Complete-Step`/`Save-StepResult`), lint AST w czystym checku nie zmienia liczb self-testów 3.11 (powód odrzucenia w 3.11). |
| D5 (3.14): okablowanie `check-audio-tiles` bez testu | test: `check-checks-module#audio-tiles-wiring`, `#audio-tiles-wiring-rule` | Skrypt `3.14-wiring.ps1` już opisuje oczekiwane liczby; przeniesiony do repo staje się testem bramki. |

Mapa: bez zmian. Pozycje `check-release-package#4`-`#6` zostają `live-only`: nowe przypadki sprawdzają werdykt checku na fałszywych faktach, a wartość kroków to fakty prawdziwego publish (wersja wpisana przez build, `--version` i log prawdziwego exe). Zmiana `#4` na `covered` łamie też 17 przypadków self-testu `tools/test-coverage-map.ps1`, który używa jej jako przykładu `live-only`. Przypadki D2, D4, D5 to testy checków, nie kroków; mapa nie ma dla nich pozycji (tylko pozycje `desktop:` dla `$desktopCases`). Nowych wpisów DW brak, więc `deferred: []`.

**Reguły `Get-StepWiringProblems` (D4)**, dla każdego pliku: R1 każdy id `$Steps` poza `'0'` ma dokładnie jedno `$stepsBegun.Add('<id>')`, jedno `Save-StepResult -Id '<id>'` i jedno `Complete-Step` z `-Name` zaczynającym się od `'<id> '`; R2 żaden znacznik ani `Save-StepResult` nie ma id spoza `$Steps` ani id `'0'`; R3 instrukcja zaraz po każdym `Complete-Step` (ten sam blok) to `Save-StepResult` z `-Id` = pierwsze słowo `-Name` i z tym samym tekstem `-Found`; R4 każde `-StepReason` w `Stop-CouldNotRun` to literał z listy modułu; R5 wywołanie z pierwszym argumentem `$lockReason` ma `-StepReason 'lock'`, a z `$preflight` ma `'busy'`. Mutacje reguły na tekście `check-install.ps1`: W1 usunięta linia `[void]$stepsBegun.Add('3')`; W2 `Save-StepResult -Id '4' -Found $found` → `-Id '5'`; W3 między `Complete-Step ... '2 install' ...` a jego `Save-StepResult` wstawiona instrukcja `$null = 0`; W4 `-StepReason 'busy'` → `-StepReason 'busier'`; W5 `$lockReason -StepReason 'lock'` → `$lockReason -StepReason 'busy'`.

**Reguły `Get-AudioTilesWiringProblems` (D5):** te same, co `3.14-wiring.ps1` (znaczniki install, K, D, T, isolation po jednym; `Save-StepResult` install 2, reszta 1; `Start-PassPart`/`Complete-PassPart` start 1/1, home 2/2, moonlight 1/1, web 1/1, end 3/2; każde `Complete-PassPart 'end'` w `try`; 6 bloków `VERDICT could not run` najwyższego poziomu, każdy z jednym `Write-RunSteps` przed linią VERDICT, z powodem z tabeli skryptu i z własnym `exit 2`; jedno końcowe `Write-RunSteps -Results $stepResults` na najwyższym poziomie przed pierwszą końcową linią VERDICT). Mutacje: A1 usunięte `Save-StepResult -Id 'K'` (cała instrukcja); A2 usunięte jedno `Complete-PassPart -Id 'home'`; A3 w bloku `$lockReason` powód `'lock'` → `''`; A4 końcowe `Write-RunSteps -Results $stepResults` przeniesione za pierwszą końcową linię VERDICT albo usunięte. Dokładne ciągi mutacji A1-A4 dev bierze z pliku; każdy musi trafić dokładnie raz.

Uruchomienie checków `action` i `reload` jako dziecka (D2) nie jest żywym checkiem w sensie `live_checks`: skrypt kończy się na braku exe, przed blokadą, aplikacją, Edge i siecią (plan 3.8, AC 3; ten sam wzór biegnie w bramce w `home-s10-inject-refusal`).

## Verification

Każdy pełny bieg testów: całe wyjście do `C:\Users\fpiec\AppData\Local\Temp\mediastation-briefs\5.7-<etap>-test-<k>.log`; w planie ścieżka, kod wyjścia, commit i nazwa każdego czerwonego testu.

**Commands:**
- `pwsh -NoProfile -File tools/check-release-package.ps1 -SelfTest` i `powershell -NoProfile -File tools/check-release-package.ps1 -SelfTest` -- expected: AC 1.
- `pwsh -NoProfile -File tools/check-checks-module.ps1 -NoDesktop` i `powershell -NoProfile -File tools/check-checks-module.ps1 -NoDesktop` -- expected: AC 2.
- Mutacje (tylko kopia robocza, każda osobno, po niej `git restore <plik>`): M1 `check-release-package.ps1:295` `-Pids @($versionPid)` → `-Pids @()` → czerwony `steps: step 6 reads the log for the pid of --version since the run began`; M2 `check-browserhost-reload.ps1`: w `Stop-CouldNotRun` `exit 2` → `exit 1` → czerwony `browserhost-reload-could-not-run`; M3 `check-update.ps1:1282` usunięte `[void]$stepsBegun.Add('R')` → czerwony `step-wiring`; M4 `check-audio-tiles.ps1`: usunięte `Save-StepResult -Id 'K' ...` → czerwony `audio-tiles-wiring`. Komenda: self-test (M1) albo `check-checks-module.ps1 -NoDesktop` w pwsh (M2-M4) -- expected: AC 3.
- `pwsh -NoProfile -File tools/run-gates.ps1 -Ref 5.7 -LogDir %TEMP%\mediastation-briefs\5.7-gate` w tle, limit ≥ 45 min (około 20-27 min); czekaj w tej samej turze na `GATE PASS`/`GATE FAIL` -- expected: AC 4. Krok `dotnet-test` bramki biegnie `dotnet test --filter "Category!=Desktop"`, więc osobny pełny bieg nie jest potrzebny. `FAIL gate-mutex` = could-not-run, nie czerwień.
- `Select-String` na `<LogDir>\inventory\cases.jsonl` dla 15 nowych nazw -- expected: 30 rekordów `PASS` (2 edycje).
- `git diff --stat` z AC 5 -- expected: AC 5.

**Live (not-applicable: live checks off):**
- Żywy bieg `tools/check-release-package.ps1 -Version ...` (prawdziwy publish, kroki 4-6) i żywe biegi `check-browserhost-restart`, `-errors`, `-action`, `-reload` (ścieżki `run aborted` i `lock`), `check-install`, `check-hotfix-driver`, `check-update`, `check-audio-tiles` (okablowanie w biegu): `not-applicable`, powód `live checks off`; etap weryfikacji też jest wyłączony (`Verification stage: off`).

**Record (dev, ALDER `B760 Pro RS/D4`, 2026-12-12, baza `12e118bcb00c8b368c7322b6740139b10d3dfa09`; polecenia po przeglądzie na `17a7fdf0711f8106c62e51faf11c152cd21d6b76`, bramka na `c631f657242306b17e6de7e7f2e6ae6d2d6d0871`, drzewo czyste):**
- Maszyna: `ALDER`, płyta `B760 Pro RS/D4`, model `B760 Pro RS/D4`. `git merge-base --is-ancestor 12e118bc… HEAD`: kod 0.
- `pwsh -NoProfile -File tools/check-release-package.ps1 -SelfTest` i `powershell -NoProfile -File ...`: kod 0 i 0, `SELFTEST PASS: 36 cases`, 9 linii `CASE PASS` dla nowych nazw w obu edycjach (log: `C:\Users\fpiec\AppData\Local\Temp\mediastation-briefs\5.7-dev-verify-after-review.log`).
- `pwsh -NoProfile -File tools/check-checks-module.ps1 -NoDesktop` i `powershell -NoProfile -File ...`: kod 0 i 0, `All module cases passed.`, `CASE PASS` dla 6 nowych nazw w obu edycjach, `CASE FAIL` 0 (ten sam log).
- Mutacje M1-M4 (kopia robocza, po commicie testów `514e42980e750d7f968570e95b43c81f6c10144c`, każda cofnięta `git restore`; log `...\5.7-dev-mutations.log`): M1 kod 1, `CASE FAIL steps: step 6 reads the log for the pid of --version since the run began`; M2 (`exit 2` → `exit 1` w `Stop-CouldNotRun` `check-browserhost-reload.ps1`) kod 1, `CASE FAIL browserhost-reload-could-not-run` (także `lock-required`, które czyta ten sam `exit 2`); M3 kod 1, `CASE FAIL step-wiring`; M4 (bieg wcześniejszy) kod 1, `CASE FAIL audio-tiles-wiring` i `audio-tiles-wiring-rule` (reguła czyta ten sam plik). Po `git restore` drzewo bez mutacji (`git status` czyste); kod 0 potwierdza bieg po przeglądzie.
- Bramka: `pwsh -NoProfile -File tools/run-gates.ps1 -Ref 5.7 -LogDir ...\5.7-gate` w tle, bez `__COMPAT_LAYER`, kod 0, 1211 s. Ostatnia linia `GATE PASS`. `DOTNET passed=6406 failed=0 skipped=0 desktopExcluded=110`; `RUNNER dotnet passed=3803 failed=0`, `vitest passed=2476 failed=0`, `vitest-edge passed=111 failed=0`, `node passed=131 failed=0`, `selftest passed=5138 failed=0`, `check passed=1454 failed=0 skipped=16`; `MAP covered=33 live-only=252 gap=0`; `MAPTEST PASS`. Wyjście: `...\5.7-dev-gate-output.log`; bramka biegnie `dotnet test --filter "Category!=Desktop"`, osobnego pełnego biegu testów nie było (brak logów `5.7-dev-test-<k>.log`). Czerwonych testów: 0.
- `inventory\cases.jsonl` bramki: 30 rekordów `PASS` dla 15 nowych nazw: 9 × `selftest` `check-release-package` i 6 × `check` `check-checks-module`, każde w edycjach `5.1` i `7`.
- AC 5: `git diff --stat 12e118bc… -- src tests tools/coverage-map.json tools/run-gates.ps1 tools/test-coverage-map.ps1 tools/check-browserhost-*.ps1 tools/check-install.ps1 tools/check-hotfix-driver.ps1 tools/check-update.ps1 tools/check-audio-tiles.ps1`: pusty. `check-release-package.ps1`: zmiany tylko w `Invoke-SelfTest` i `.DESCRIPTION`.
- `deferred-work.md`: DW-455 `status: closed` z odnośnikiem do planu; DW-431 ma nową linię `Update` z D3. Nowych wpisów DW brak (`deferred: []`).
- Live (not-applicable: live checks off): żywe biegi z sekcji powyżej `not-applicable`, powód `live checks off`; etap weryfikacji wyłączony.
## Auto Run Result

Dev 5.7, 2026-12-12, ALDER (`B760 Pro RS/D4`), route `full`, risk `low`. Status: `built`.

- Podsumowanie: cztery odroczenia `medium` dostały testy bez pulpitu, piąte (D3) idzie do DW-431. D1: 9 przypadków `steps: ...` w self-teście `check-release-package` (36 razem). D2: `browserhost-action-could-not-run` i `browserhost-reload-could-not-run` (dziecko bez exe). D4: `step-wiring` i `step-wiring-rule` (reguły R1-R5, mutacje W1-W5). D5: `audio-tiles-wiring` i `audio-tiles-wiring-rule` (port `3.14-wiring.ps1`, mutacje A1-A4). DW-455 zamknięte, DW-431 z linią `Update` o D3.
- Pliki: `tools/check-release-package.ps1` (przypadki w `Invoke-SelfTest`, trzy parametry opcjonalne `Assert-Steps`, `New-FakeIo` bez ponownego zamykania bloków `-Override`, `.DESCRIPTION`); `tools/check-checks-module.ps1` (6 przypadków i funkcje pomocnicze); `_bmad-output/initiative-mediastation-mvp/deferred-work.md` (DW-455, DW-431); ten plan. Commity: `514e42980e750d7f968570e95b43c81f6c10144c` (testy), `17a7fdf0711f8106c62e51faf11c152cd21d6b76` (poprawka po przeglądzie, DW), `c631f657242306b17e6de7e7f2e6ae6d2d6d0871` (log przeglądu); końcowy commit planu w handoffie.
- Przegląd (thorough, 4 soczewki, 29 znalezisk): high 0, medium 0, low 20, false 9. Poprawki (patch): 3 wiersze o jednym błędzie `0..-1` w `Get-NoExeProblems` (pętla `for`) i 1 uzupełnienie linii DW-431 (powód severity `low`, właściciel). Odroczone: 0. Odrzucone: pozostałe, każde z powodem w `## Review Triage Log`.
- Zalecenie przeglądu uzupełniającego: `followup_review_recommended: false` (poprawionych: 4 wiersze low, 0 high, 0 medium).
- Weryfikacja: patrz `## Verification` (obie edycje PowerShell, mutacje M1-M4 czerwone, bramka `GATE PASS`, `MAP covered=33 live-only=252 gap=0`, `MAPTEST PASS`). Czerwonych testów: 0.
- Ryzyka resztkowe: raz w pierwszym biegu M3 czerwony `edge-only-runs-the-seven-cases` (`fetch-interceptor-live-cleanup`, „a process of the live case is still alive”), niepowtórzony w bramce i drugim biegu; poza zakresem tego ticketu. D3 zostaje w DW-431 (`low`), więc ścieżki `run aborted` i `lock` czterech checków browserhosta nadal nie mają testu. Plan zmienił `New-FakeIo` (bloki `-Override` zamyka wołający), co jest umową opisaną komentarzem w kodzie.
- Otwarte: brak.