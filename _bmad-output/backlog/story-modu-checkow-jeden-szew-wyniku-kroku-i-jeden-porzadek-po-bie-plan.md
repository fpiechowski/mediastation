---
title: 'Moduł checków: jeden szew wyniku kroku i jeden porządek po biegu w miejsce kopii w checkach'
type: refactor
ticket: '47'
created: '2026-12-22'
status: built
baseline_revision: '81b628560b39c8c513ee713fd04a306a0b723408'
route: full
route_source: pinned
risk: high
review: thorough
review_source: pinned
lenses_ran:
  - blind-hunter
  - edge-case-hunter
  - verification-gap
  - intent-alignment
review_loop_iteration: 0
followup_review_recommended: true
context:
  - '_bmad-output/initiative-mediastation-mvp/architecture-mediastation/architecture-mediastation.md'
warnings: []
deferred:
  - summary: >-
      DW-NEW-backlog-47-1: kopie drukowania i oceny wyniku kroku zostają w checkach (`Write-RunSteps`, `Stop-CouldNotRun`, `Stop-NotApplicable` i pokrewne); ticket zmienił zapis kroku, nie drukowanie.
    evidence: >-
      Pętla reguły `Write-RunSteps` jest identyczna w pause, playback i screens; `Stop-CouldNotRun` ma kopie w 24 checkach, `Stop-NotApplicable` w 5. Linie `STEP` nie mogły się zmienić (REQ-05).
    location: >-
      tools/check-netflix-pause.ps1:940-961, check-netflix-playback.ps1:185-206, check-netflix-screens.ps1:489-510 i `Write-*Steps` w innych checkach
    severity: low
  - summary: >-
      DW-NEW-backlog-47-2: kopie ciał akcji sprzątania zostają w checkach (usunięcie profilu testowego, zamknięcie aplikacji, przywrócenie `apps.json`); `Invoke-RunCleanup` daje ramę, nie ciała.
    evidence: >-
      `Remove-TestProfile` w 6 checkach browserhost, zamknięcie aplikacji w 8, przywrócenie `apps.json` w 6, zabicie MediaStation pod folderem w 8. Ticket owinął ciała w ramę bez zmiany ich treści.
    location: >-
      tools/check-browserhost-*.ps1 i inne checki (lista w DW-NEW-backlog-47-2)
    severity: low
  - summary: >-
      DW-NEW-backlog-47-3: problem sprzątania po ostatniej linii `STEP` nie daje kroku `FAIL`, więc żywy bieg go nie widzi (`tools/live-run.ps1` czyta tylko linie `STEP`).
    evidence: >-
      Końcowe `finally` z `Invoke-RunCleanup` w browserhost action, reload, reconnect, restart, tracer i moonlight-host biegnie po wydrukowanych liniach `STEP`; rzucone sprzątanie daje `VERDICT FAIL` i exit 1, a każdy `STEP` zostaje `PASS`. Tak samo było przed ticketem; review (A3).
    location: >-
      tools/check-browserhost-{action,reload,reconnect,restart,tracer}.ps1, tools/check-moonlight-host.ps1
    severity: medium
  - summary: >-
      DW-NEW-backlog-47-4: reguła K5 `step-seam-copies` zna sprzątanie tylko z zamkniętej listy nazw; część `finally` sprząta poza ramą.
    evidence: >-
      `finally` poza ramą: dpad `Restore-EpisodePosition`, `Send-KeyUp`, osk `mouse_event`, pause `SetEnvironmentVariable`, `Dispose`/`Close`/`Stop` na gniazdach. Pliki dpad są też w zakresie ticketu 48. Review (A6).
    location: >-
      tools/check-checks-module.ps1 (`Get-StepSeamCopies`, `$removers`, `$methods`) i `finally` w check-netflix-dpad/, check-osk-netflix.ps1, check-netflix-pause.ps1
    severity: low
  - summary: >-
      DW-NEW-backlog-47-5: rama bez `-OnProblem` omija funkcję `Problem` checku (brak linii `PROBLEM:`); w dpad zapas wpisuje tekst do listy rekordów.
    evidence: >-
      Bez handlera rama dodaje `cleanup: ...` wprost do listy zapisu; gdy handler dpad rzuci, zapas wpisuje zwykły tekst do listy rekordów `{step, message, abort}`. Żaden self-test nie biegnie tych ścieżek błędu. Review (A8, E7, E8).
    location: >-
      tools/MediaStation.Checks.psm1 (`Invoke-RunCleanup`), tools/check-netflix-dpad.ps1
    severity: low
  - summary: >-
      DW-NEW-backlog-47-6: `Save-StepResult` zostawia starszy powód, gdy krok zapisano drugi raz bez powodu.
    evidence: >-
      Przy drugim zapisie tego samego kroku (np. `NOT-APPLICABLE` z powodem, potem `FAIL`) zostaje stary `Reasons[Id]`; AD-22 chce powodu należnego swojemu wynikowi. Na ścieżkach self-testów żaden krok nie jest zapisany dwa razy z różnymi wynikami. Review (A13).
    location: >-
      tools/MediaStation.Checks.psm1 (`Save-StepResult`)
    severity: low
---

<intent-contract>

## Intent

**Traces:** REQ-01, REQ-02, REQ-03, REQ-04, REQ-05, REQ-06

**Problem:** Checki `tools/check-*.ps1` zapisują wynik kroku na 7 sposobów (lokalne `Save-StepResult`, `Start-/Complete-StepPart`, `Start-/Complete-PassPart`, `Update-StepFailure`, znaczniki `$stepMarks`, bezpośrednie `.Add` na zbiorach, licznik `$problemsBefore` w każdej linii `STEP`) i sprzątają po biegu na 3 sposoby, każdy jako kopia w checku. Część sprzątania nie jest chroniona: wyjątek w `finally` pomija resztę sprzątania i linie `STEP` (DW-452, AD-22).

**Approach:** Moduł `tools/MediaStation.Checks.psm1` dostaje jeden zapis kroku (`New-StepRecord` i pięć funkcji, które go zmieniają, oraz `Get-StepPartResult`) i jedną ramę sprzątania (`Invoke-RunCleanup`). Checki usuwają lokalne kopie i wołają moduł; funkcje drukujące i oceniające (`Write-RunSteps`, `Write-*Steps`, `Get-*StepResults`) zostają bez zmiany reguły, więc linie `STEP` się nie zmieniają. Nowa reguła AST `step-seam-copies` (z przypadkiem ujemnym `step-seam-copies-rule`) pilnuje, że kopia nie wróci.

## Boundaries & Constraints

**Always:**
- Linie `STEP` i `CASE` self-testów checków, ich kolejność i kody wyjścia są takie same przed i po (porównanie z REQ-05); liczba przypadków żadnego self-testu nie spada.
- Reguła wyniku kroku zostaje: krok jest `FAIL`, gdy lista problemów checku urosła między jego początkiem a końcem; w innym razie ma wynik podany przez check (domyślnie `PASS`). Moduł nie czyta zmiennej checku: lista problemów i dane kroku przychodzą raz przez `New-StepRecord` (jak `Set-CheckContext`); akcje sprzątania przychodzą jako bloki skryptu checku (callback).
- Każdy check zachowuje swoje nazwy danych (`$stepResults`, `$stepReasons`, `$stepsBegun`, `$stepsDone`, `$stepsFailed`, `$stepMarks`) jako aliasy pól zapisu (`$stepResults = $stepRecord.Results`), więc wywołania funkcji drukujących i `-Facts` zostają; jedyne zmiany tekstu to `.ToArray()` na zbiorze `HashSet` → `@(...)` i `Entered` osk (Mapa zamian).
- Sprzątanie biegnie w `finally` także po wyjątku i po `exit`/`return` w `try`; jedna akcja, która rzuca, nie pomija następnych.
- Moduł nie woła `exit` (reguła `module-has-no-exit`). Pliki CRLF zostają CRLF; `tools/check-netflix-dpad.ps1` zostaje ASCII bez BOM, najwyżej 600 linii. Edycje narzędziem PowerShell albo skryptem; po każdej edycji `git diff --stat` (AGENTS.md, „Known pitfalls”).
- Bez aplikacji, Edge z oknem, konta Netflix, live checków i testów `Category=Desktop`; `tools/check-checks-module.ps1` tylko z `-NoDesktop`.

**Never:**
- Zmiana `tools/live-run.ps1`, `tools/live-run/*`, `tools/coverage-map.json`, `$script:StepReasons`, `Get-StopReason`, `Write-UnfinishedSteps`, tekstu AD-22, AGENTS.md, `_bmad/custom/*`.
- Zmiana reguły funkcji drukujących i oceniających (`Write-RunSteps`, `Write-DpadSteps`, `Write-OskSteps`, `Write-HomeSteps`, `Write-SuiteSteps`, `Write-PreflightSteps`, `Get-DpadStepResults`, `Get-OskStepResults`, `Get-HomeStepResults`, `Get-PassStepResult`, `Add-SmokeStepRecord`), kopii `Stop-CouldNotRun`/`Stop-NotApplicable` i ciał akcji sprzątania (tylko owinięcie w `Invoke-RunCleanup`): to wpisy DW-NEW-backlog-47-1 i DW-NEW-backlog-47-2.
- Podział modułu i duplikaty wokół skryptu biegu (DW-524); pliki ticketu 45 poza `tools/check-checks-module.ps1`, a w nim tylko reguły wymienione w Tasks.
- Pełna bramka (`tools/run-gates.ps1 -Ref ...`) w tym buildzie: kolejkuje ją Backlog Lead. Żaden bieg testów, gdy biegnie prawdziwa bramka (proces `run-gates.ps1` bez `-SelfTest`, DW-494).

## I/O & Edge-Case Matrix

| ID | Scenario | Input / State | Expected Output / Behavior | Error Handling |
|----|----------|--------------|---------------------------|----------------|
| REQ-02 | część kroku bez problemu | `Start-StepPart -Id 1`, brak nowego problemu, `Complete-StepPart -Id 1` | `Done` ma `1`, `Failed` nie ma `1`, `Open` = `''` | — |
| REQ-02 | część kroku z problemem | jak wyżej, jeden problem między start i complete | `Failed` ma `1` | — |
| REQ-02 | `Save-StepResult`, kolejność reguł | `-Since` z przyrostem; `Id` w `Failed`; `-Result` podany; `-Found` z elementem; nic | kolejno `FAIL`, `FAIL`, podany wynik (i `Reasons[Id]` tylko z niepustym `-Reason`), `FAIL`, `PASS` | — |
| REQ-02 | supervise: `-Found` z elementem i `-Result 'NOT-APPLICABLE'` | jak `check-supervise.ps1:2536` | `NOT-APPLICABLE` z powodem (reguła 3 przed 4, jak dziś) | — |
| REQ-02 | audio: `-Since` z przyrostem i `-Result` | jak `check-audio-tiles.ps1:1762` | `FAIL` (reguła 1 przed 3, jak dziś) | — |
| REQ-02 | `Get-StepPartResult` | część otwarta z przyrostem / bez / z `-Result 'FAIL'` | `FAIL` / `PASS` / `FAIL` | krok nieotwarty i bez znacznika: rzuca z prefiksem `Get-StepPartResult:` |
| REQ-02 | brak zapisu | funkcja zapisu przed `New-StepRecord` | — | rzuca `<funkcja>: no step record; call New-StepRecord first` |
| REQ-03 | akcja rzuca | `Invoke-RunCleanup -Actions @({ throw 'x' }, { <znacznik> })` | druga akcja biegnie; problem `cleanup: x` w liście zapisu albo przez `-OnProblem` | wyjątek nie wychodzi z funkcji |
| REQ-03 | `exit 2` w `try` | dziecko pwsh: `try { exit 2 } finally { Invoke-RunCleanup -Actions @({ <plik znacznika> }) }` | plik znacznika jest, kod wyjścia 2 | — |
| REQ-03 | wyjątek w `try` | dziecko: `try { throw 'x' } finally { Invoke-RunCleanup ... }` | plik znacznika jest, kod wyjścia 1 | — |
| REQ-04 | reguła na kopii | mutacje C1-C5 tekstu `tools/check-netflix-screens.ps1` (Design Notes) | każda daje co najmniej jeden problem | — |
| REQ-05 | self-testy przed i po | `run-all-check-selftests.ps1 -OutputDir` na bazie i po zmianie | linie `STEP`/`CASE` każdego pliku wyjścia równe, kody wyjścia równe | różnica = czerwień ticketu |

</intent-contract>

## Code Map

- `tools/MediaStation.Checks.psm1:1-23` -- nagłówek modułu (zasady: stan przez `Set-CheckContext`, callbacki, bez `exit`); dopisać akapit o zapisie kroku i `Invoke-RunCleanup`.
- `tools/MediaStation.Checks.psm1:1993-2002` -- `Complete-Step` (zapis do dowodów; zostaje, S2 woła go jak dziś). `:2004-2176` -- sekcja linii `STEP`: nowe funkcje idą za `Write-UnfinishedSteps` (`:2147-2176`, bez zmiany), przed `Get-RunnerRefusal` (`:2178`). `:2279` -- `Export-ModuleMember`: dopisać 8 nazw.
- Checki ze spisu (miejsca w tabelach Design Notes): `tools/check-{audio-tiles,foreground-report,home-s10,hotfix-driver,install,moonlight-host,moonlight-return,native-tracer,netflix-dpad,netflix-pause,netflix-playback,netflix-screens,osk-netflix,release-package,shell-long-title,smoke,supervise,update}.ps1`, `tools/check-browserhost-{action,adopt,cdp-reset,e2e,errors,reconnect,reload,restart,tracer}.ps1`, `tools/check-osk-netflix/{foreground,moonlight-ui}.ps1`. `tools/check-netflix-preflight.ps1` zostaje bez zmiany (S6, brak sprzątania).
- `tools/check-checks-module.ps1:3899-3956` -- `Get-StepWiringProblems` (R1 liczy `$stepsBegun.Add('<id>')`, R2 listy id) i `:4045-4053` mutacja W1 (`[void]$stepsBegun.Add('3')`): po zmianie liczy `Add-StepBegin -Id '<id>'`. `:3958-4016` -- `Get-AudioTilesWiringProblems` (liczy `$stepsBegun.Add`, `Start-PassPart`/`Complete-PassPart`) i `:4487-4495` mutacje A1-A4: po zmianie `Add-StepBegin`, `Start-StepPart`/`Complete-StepPart` (A2 `Complete-StepPart -Id 'home'`). `:4018-4036` -- `Get-WiringRuleProblems` (wzór przypadku `-rule`). `:4578-4646` -- `stop-reason-copies` i jego `-rule` (wzór nowej reguły; zbiór plików `$stopScopeFiles` `:4620-4631` do ponownego użycia). `:4647-4654` -- koniec pliku: nowe przypadki idą przed `if ($NoDesktop)`. `:238` -- `$moved` (bez zmiany; kopie nazw łapie reguła K1).
- Self-testy, które przypinają stary tekst i trzeba je przepiąć bez zmiany nazwy i wyniku `CASE`: `tools/check-home-s10.ps1:1184-1209` (przypadek `wiring: each step begins and ends`, teksty `[void]$stepBegun.Add(...)`, `-Facts` z `.ToArray()`); `tools/check-netflix-pause.ps1` przypadki `wiring:` (sekwencja `Start-/Complete-StepPart`, bezpośrednie `$stepResults` dla 5b, 7, 8, 8b, 9c2); `tools/check-netflix-screens.ps1:633-650` (ta sama logika); `tools/check-dpad-verdict.ps1` przypadki `record-*` (wyciągają `Enter-Step` z AST); `tools/check-run-entries.ps1:749-769`, `:865-973` (osk: `Write-OskSteps` i jego `-Facts` w `foreground.ps1`, `moonlight-ui.ps1`).
- `tools/run-all-check-selftests.ps1:41-43` -- `-OutputDir` zostawia pełne wyjście każdego biegu (`<check>-<edycja>.out.txt`, `.err.txt`): źródło porównania REQ-05.
- `_bmad-output/initiative-mediastation-mvp/deferred-work.md:4924-4937` -- DW-452 (`status: open`, LF); wzór zamknięcia: DW-451 `:4918`, `:4922`.

## Tasks & Acceptance

**Execution:**
- [x] Przygotowanie (bez commitu): `dotnet build MediaStation.slnx`; w `web/` `npm ci` i `npm run contracts` (świeży worktree: bez nich `live-run -SelfTest` i `node --test` są czerwone, plany backlog-42 i backlog-46). Potem, **przed pierwszą edycją**, zapis bazy REQ-05 (Verification, krok 1) -- REQ-05.
- [x] `tools/MediaStation.Checks.psm1` -- `New-StepRecord`, `Add-StepBegin`, `Start-StepPart`, `Complete-StepPart`, `Add-StepFailure`, `Save-StepResult`, `Get-StepPartResult`, `Invoke-RunCleanup` (Design Notes, „API”); eksport; akapit w nagłówku -- REQ-02, REQ-03.
- [x] `tools/check-checks-module.ps1` -- przypadki modułu: `step-record`, `step-begin`, `step-part`, `step-failure`, `save-step-result` (tabela kolejności, w tym wiersze supervise i audio z macierzy), `step-part-result`, `step-record-missing`, `run-cleanup`, `run-cleanup-on-problem`, `run-cleanup-exit` i `run-cleanup-throw` (dzieci tej samej edycji, plik znacznika w folderze tymczasowym usuwanym w `finally`) -- REQ-02, REQ-03.
- [x] Checki S1-S4, S7 i znaczniki S5 (tabela „Szew”) -- usunąć lokalne funkcje zapisu, utworzyć `$stepRecord = New-StepRecord -Problems <lista problemów checku>` z aliasami, zamienić każdy zapis na funkcję modułu według tabeli „Mapa zamian”; w S7 `Write-MissingSteps -InProgress $currentStep` → `-InProgress $stepRecord.Open` -- REQ-02.
- [x] Checki z tabeli „Porządek” -- każde `finally`, które sprząta, woła `Invoke-RunCleanup` z akcjami checku; sprzątanie po `finally` (e2e: przywrócenie `apps.json` `:891-897`) idzie do akcji; krok sprzątania (P2) to `Add-StepBegin`/`Start-StepPart` przed i `Save-StepResult` po wywołaniu, jak dziś; zasoby tworzone przed `try`: sprawdzić, że żadne `exit`/`Stop-CouldNotRun` po nich nie omija sprzątania, a gdy omija, przenieść je do `try` -- REQ-03.
- [x] Self-testy z Code Map, które przypinają stary tekst -- przepiąć na nowe wywołania; nazwa i wynik `CASE` bez zmiany; `tools/check-dpad-verdict.ps1` i `tools/check-run-entries.ps1` tworzą zapis (`New-StepRecord`) przed wywołaniem wyciągniętego `Enter-Step` -- REQ-05.
- [x] `tools/check-checks-module.ps1` -- `step-wiring`/W1 i `audio-tiles-wiring`/A1-A4 na nowe nazwy; nowa reguła `Get-StepSeamCopies` z przypadkami `step-seam-copies` i `step-seam-copies-rule` (Design Notes, „Reguła”); pomoc pliku wymienia nowe przypadki -- REQ-04.
- [x] `tools/check-checks-module.ps1` -- przed zmianą checków puścić samą regułę na drzewie bazy i zapisać w planie jej listę problemów (spis z narzędzia; porównać z tabelami Design Notes, różnicę opisać) -- REQ-01.
- [x] `_bmad-output/initiative-mediastation-mvp/deferred-work.md` -- DW-452: `status: done <data> (backlog-47)` i linia `Update` (wzór DW-451) z maszyną, commitem, nazwami nowych przypadków i odnośnikiem do `_bmad-output/backlog/story-modu-checkow-jeden-szew-wyniku-kroku-i-jeden-porzadek-po-bie.md`; nowe wpisy `### DW-NEW-backlog-47-1:` (kopie drukowania i oceny, Design Notes, „Poza ticketem”) i `### DW-NEW-backlog-47-2:` (kopie ciał akcji sprzątania), oba `severity: low`, `owner: backlog` -- REQ-06.
- [x] Ten plan -- rekord komend (komenda, exit code, commit, maszyna), wynik porównania REQ-05 (liczby `CASE` na plik przed i po), spis z reguły -- REQ-01, REQ-05.

**Acceptance Criteria:**
- REQ-01: WHEN plan jest gotowy, the plan shall mieć spis wzorów szwu (7) i porządku (3) z checkiem, plikiem, miejscem i wzorem, z powodem różnicy względem 6 i 3 z DW-452.
- REQ-02: WHEN reguła `step-seam-copies` czyta checki po zmianie, it shall nie znaleźć lokalnej funkcji zapisu, kopii reguły licznika ani zapisu danych kroku poza modułem.
- REQ-03: WHEN akcja sprzątania rzuca, albo `try` kończy się wyjątkiem albo `exit`, the cleanup frame shall uruchomić każdą akcję (przypadki `run-cleanup*`).
- REQ-03: WHEN reguła `step-seam-copies` czyta checki po zmianie, it shall nie znaleźć bloku `finally`, który sprząta poza `Invoke-RunCleanup`, ani wywołania `Invoke-RunCleanup` poza `finally`.
- REQ-04: WHEN `tools/check-checks-module.ps1 -NoDesktop` biegnie, the case `step-seam-copies` shall być PASS, a `step-seam-copies-rule` PASS (każda mutacja C1-C5 daje problem).
- REQ-05: WHEN porównanie biegnie na wyjściu przed i po, each plik wyjścia shall mieć te same linie `STEP` i `CASE` w tej samej kolejności i ten sam wynik `PASS`/`FAIL` biegu; `check-checks-module.ps1 -NoDesktop` po zmianie shall mieć każdy przypadek bazy z tym samym wynikiem i tylko nowe przypadki ponad nie.
- REQ-06: WHEN ticket się kończy, DW-452 shall mieć `status: done <data> (backlog-47)` i linię `Update` z odnośnikiem do backlog-47.

## Implementation Notes

Dev (bmad-build-auto, route `full`, bez subagenta implementacji), 2026-12-23 (auto), ran on ALDER (`B760 Pro RS/D4`), baza `81b628560b39c8c513ee713fd04a306a0b723408`. Commity: `35dd9b91` moduł, `b5bdcf1c`..`1e82ac7f` checki (po jednym commicie na grupę), `5a435bce` przypadki pinujące stary tekst w `check-checks-module.ps1`, `4f247715` nowe przypadki i reguła, `b8fcded8` DW.

**Co zrobiono.** Moduł ma `New-StepRecord`, `Add-StepBegin`, `Start-StepPart`, `Complete-StepPart`, `Add-StepFailure`, `Save-StepResult`, `Get-StepPartResult` i `Invoke-RunCleanup` (API jak w Design Notes; dopisane do `Export-ModuleMember`, do `$moved` w `check-checks-module.ps1` i do nagłówka modułu). 29 skryptów checków (27 + 2 skrypty `check-osk-netflix/`) bierze zapis z `New-StepRecord -Problems <lista>`; nazwy danych zostały jako aliasy pól (`$stepResults = $stepRecord.Results` itd.). Każde `finally`, które sprząta, jest owinięte w `Invoke-RunCleanup -Actions @(...)`; instrukcje `-Lead N`/`-Tail M` (zmienne używane po akcji, `$isolationAt`, `exit`) zostały poza akcjami. `check-netflix-preflight.ps1` bez zmiany (S6, brak sprzątania).

**Decyzje (auto) 2026-12-23.**
- Zmiana zachowania, jedyna oczekiwana (jak w Design Notes): wyjątek w ciele akcji sprzątania daje problem `cleanup: <tekst>` i następne akcje biegną; dziś wychodził z `finally` bez linii `STEP`. Żaden self-test nie biegnie tej ścieżki; sprawdzają ją przypadki `run-cleanup*`.
- Wartość z akcji dla dalszego kodu: `$script:` (e2e `$script:profileRemoved`, `$script:installRemoved`; update `$script:entriesA`; audio `$script:clientLines`; smoke `$script:checkStartPids`) albo tabela `$cleanupState = @{ CheckPids = @() }` (install, hotfix-driver, update, supervise, audio-tiles). Sprawdzone w obu edycjach, że blok akcji i `-OnProblem` widzą zmienne funkcji wołającej, a przypisanie `$script:` z akcji działa.
- `-OnProblem` tam, gdzie lista zapisu nie jest właściwym odbiorcą: install/hotfix-driver/update/supervise `$stepFound.Add($Message)`; dpad `Add-ProblemRecord -Message $Message`; osk `$problems.Add('[cleanup] ' + $Message)`; home-s10 `$problems.Add($Message)` i `$result.Problems += $Message`; e2e dopisuje do `$script:runError`.
- pause: krok `10` kończy `Complete-StepPart -Id '10' -Since $logAt` (zamiast `$stepsFailed.Add`); krok `9` `Add-StepFailure -Id '9' -Since $wayBackAt`; wyniki `NOT-APPLICABLE:no-content` przez `Save-StepResult -Result`.
- home-s10 nie ma jednej listy problemów jak reszta (każdy wynik ma swoje): `New-StepRecord` dostaje listę zastępczą, a użyte są tylko `Begun` i `Done`; `Begun = @($stepBegun)`.
- Przypadki pinujące stary tekst przepięte bez zmiany nazwy i wyniku `CASE`: pause (`wiring: the parts of the run follow $Steps`, czyta teraz `Save-StepResult -Result`), home-s10 (`wiring: each step begins and ends`, liczy `Add-StepBegin`/`Complete-StepPart`), `check-dpad-verdict.ps1` (`Reset-Recording` tworzy `$script:stepRecord`, `$script:enteredSteps`), `check-run-entries.ps1` (`$wantFacts`), w module `step-wiring` (+W6 „wynik kroku 0 usunięty”), `audio-tiles-wiring` (A2), `result-string-wiring` (S1-S3).
- `tools/check-netflix-dpad.ps1`: 564 linie (≤ 600), ASCII bez BOM.
- Brak self-testu: `check-browserhost-action`, `-reload`, `check-netflix-playback`. Sprawdzone parsowaniem (0 błędów), regułą `step-seam-copies` i przeglądem diffu.
- Zakres reguły `step-seam-copies`: pliki `$stopScopeFiles` (43). Minima (z drzewa po zmianie, odrobinę niżej niż zmierzone 43 pliki / 188 wywołań `Start-StepPart`+`Add-StepBegin` / 28 plików z `Invoke-RunCleanup` / 26 plików z `New-StepRecord`): przypadek żąda co najmniej 43 plików, 188 wywołań, 28 plików z `Invoke-RunCleanup` i 26 plików z `New-StepRecord`. (Plan mówił 20/20/20; wybrano dokładne wartości z drzewa, bo wtedy spadek zakresu o jeden plik od razu jest widoczny. Cena: dodanie checku z dużą liczbą kroków nie psuje reguły, usunięcie pliku tak.)
- Pułapka PowerShell 5.1: w przypadku `run-cleanup-exit`/`-throw` dziecko pisze na stderr, a `$ErrorActionPreference = 'Stop'` rodzica robi z tego wyjątek; wywołanie dziecka ma lokalnie `Continue`.

**Pliki.** `tools/MediaStation.Checks.psm1`; 27 `tools/check-*.ps1` ze spisu; `tools/check-osk-netflix/{foreground,moonlight-ui}.ps1`; `tools/check-dpad-verdict.ps1`, `tools/check-run-entries.ps1`; `tools/check-checks-module.ps1`; `_bmad-output/initiative-mediastation-mvp/deferred-work.md`; ten plan.
## Plan Change Log

## Review Triage Log

### 2026-12-23 — Review pass
- verdicts: 32 findings — high 0, medium 9, low 17, false 6, maybe-false 0
- lenses: blind-hunter (14), edge-case-hunter (7), verification-gap (2 gaps + 2 other findings), intent-alignment (7 rozbieżności z opisu); wszystkie cztery biegły na diffie `81b6285..HEAD` (poza `_bmad-output`), plik `%TEMP%\mediastation-briefs\backlog-47-dev-review.diff`.
- findings:
  - `[medium]` `[patch]` blind-1 / edge-6 / edge-7 / gap-1 (jedna przyczyna): reguła K5 widzi tylko listę komend, a `finally` z `Stop-Run` (browserhost-errors ×3), `Stop-MediaStation`/`Stop-RunClients`/`Close-LeftoverMoonlight` (moonlight-host ×3), `Restore-AppsJson` (home-s10), `Restore-Position` (playback; pause krok 9), `Remove-CheckProfile` (smoke) zostało poza ramą — plan P1 je wymieniał. Zweryfikowane czytaniem plików. Poprawka: owinięte w `Invoke-RunCleanup`, lista K5 rozszerzona o te nazwy, mutacje C6 (`Stop-Run`) i C7 (`.Kill()`).
  - `[low]` `[patch]` blind-2 smoke: `$userDataProblemsBefore` brany po ramie, więc problem sprzątania nie należy do kroku `user-data`. Poprawka: licznik przed `Add-StepBegin`.
  - `[false]` `[reject]` blind-3 przypisania w akcjach giną: audio-tiles czyta `$entries`, `$roots`, `$closed`, `$beforeClose`, `$trees` tylko w tej samej akcji (`check-audio-tiles.ps1:1664-1709`); home-s10 `$app = $null` w akcji nie jest czytane po `finally`.
  - `[low]` `[patch]` blind-4 przypadek zakresu czytał tylko zmienną skryptu. Dodany `run-cleanup-scope` (lokalna funkcji wołającej widoczna w akcji i w `-OnProblem`, zapis `$script:` zostaje, zapis lokalny nie).
  - `[low]` `[reject]` blind-5 jeden zapis modułu w zmiennej modułu: decyzja planu (jak `Set-CheckContext`), brak zapisu daje wyjątek (`step-record-missing`).
  - `[low]` `[reject]` blind-6, edge-4, gap-O1, align-4 `Begun` jako `HashSet` zamiast listy: `Write-HomeSteps`, `Write-DpadSteps`, `Write-OskSteps` używają `-ccontains` i pętli po krokach z `$Steps`, nie kolejności ani powtórzeń (`check-home-s10.ps1:749`, `:774`); linie `STEP` równe w 106 plikach wyjścia przed i po.
  - `[low]` `[reject]` blind-7 `Save-StepResult` a stare kopie (powód tylko niepusty, `Failed` przed `-Result`, typ `-Found`): reguły z planu (Design Notes, „API”), wiersze `save-step-result` je pinują, wynik `STEP` równy.
  - `[medium]` `[patch]` blind-8 pause krok 10: `Complete-StepPart` dawał `Done` także przy problemie (stare: `Failed` albo `Done`). Poprawka: dokładnie stara alternatywa (`Add-StepFailure -Since`, albo `Complete-StepPart`).
  - `[false]` `[reject]` blind-9 `Add-StepBegin` trzyma pierwszy znacznik: kroki z `Get-StepPartResult` idą przez `Start-StepPart` (`At`) albo zaczynają się raz.
  - `[medium]` `[patch]` blind-10 (część `-OnProblem` rzuca) i gap-O2: wyjątek procedury `-OnProblem` wychodził z ramy. Poprawka w module: problem do zapisu, a bez zapisu wyjątek po wszystkich akcjach; przypadek `run-cleanup-handler-throws`. Część „diagnostyka słabsza (brak numeru akcji)” — `[low]` `[reject]`, kosmetyka, tekst `cleanup: <wyjątek>` jest pinowany przypadkami.
  - `[low]` `[reject]` blind-11 minima reguły z drzewa: decyzja (auto) w Implementation Notes; spadek zakresu ma być widoczny.
  - `[low]` `[patch]` blind-12 mutacje reguły za wąskie, brak kontroli ujemnej: dodane C6-C11 (K5 pomocnik i metoda, K3 `.Add`, `$stepRecord.Results[...]`, `$script:stepOpen`, K2 na `$found`) i tekst kontrolny bez problemu.
  - `[low]` `[reject]` blind-13 jednolinijkowe ramy: wymaga ich reguła K4/K5 (jeden sposób sprzątania); pomocnik na zmienną środowiska to nowa funkcja poza zakresem.
  - `[low]` `[reject]` blind-14 dokumentacja: tekst AD jest poza zakresem („Never”); nagłówki modułu i `check-checks-module.ps1` opisują ramę i przypadki.
  - `[medium]` `[patch]` edge-1: problem akcji sprzątania był doręczany po wszystkich akcjach, więc `Complete-StepPart -Id end` (ostatnia akcja audio) nie widział przyrostu. Poprawka: doręczenie od razu po rzuceniu akcji; przypadek `run-cleanup-step-part`.
  - `[low]` `[reject]` edge-2 update/supervise/smoke bez `-OnProblem` w ramie poza krokiem: problem trafia do listy zapisu i werdykt jest FAIL; krok bez własnych faktów nie zmienia wyniku (decyzja (auto) o zmianie zachowania).
  - `[low]` `[patch]` edge-3 e2e: `$profileRemoved`/`$installRemoved` zostawały `$true` po wyjątku akcji. Poprawka: `$false` przed akcją.
  - `[low]` `[patch]` edge-5 K3 nie łapał `$stepRecord.Results[...]`, `$script:stepResults[...]`, `.Remove`/`.Clear`. Poprawka: rozszerzone (mutacje C8-C10).
  - `[medium]` `[patch]` gap-2: `Get-StepPartResult -Id` w skryptach bez self-testu (browserhost-action, -reload) nie ma przypadku ani reguły: literówka daje wyjątek w żywym biegu. Poprawka: reguła `step-part-ids` (id literalne ma `Start-StepPart`/`Add-StepBegin` i miejsce w `$Steps`) i `step-part-ids-rule` (I1-I3 na `check-browserhost-reload.ps1`).
  - `[low]` `[reject]` align-1 zachowanie `finally` w 29 skryptach: opis, nie defekt; dowód to REQ-05 i reguły AST.
  - `[false]` `[reject]` align-2 przypisania w akcjach: jak blind-3.
  - `[false]` `[reject]` align-3 e2e `apps.json`: przywrócenie po `finally` jest w bazie poza `finally`; rama nie rzuca, więc kod po niej biegnie po każdej ścieżce.
  - `[low]` `[reject]` align-4: jak blind-6.
  - `[low]` `[patch]` align-5 czułość reguły: jak blind-1 (K5), edge-5 (K3) i blind-12 (mutacje).
  - `[false]` `[reject]` align-6 dwie lektury „wyjątek nie wychodzi z funkcji”: macierz i `step-record-missing` (rzut tylko bez żadnego odbiorcy) to jedno założenie planu.
  - `[false]` `[reject]` align-7 zakres `check-checks-module.ps1`: przepięcie przypadków `step-wiring`, `audio-tiles-wiring`, `result-string-wiring` jest w zadaniach planu; W6 i reguła kroku 0 wynikają z zamiany `$stepResults['0'] = 'PASS'`.
## Design Notes

**Maszyna planu:** ALDER (`COMPUTERNAME` ALDER, płyta `B760 Pro RS/D4`, model `B760 Pro RS/D4`). Baza `81b628560b39c8c513ee713fd04a306a0b723408`.

### Spis wzorów (REQ-01)

Źródło: odczyt drzewa bazy (2026-12-22, ALDER), numery linii z bazy. DW-452 liczy 6 wzorów szwu z ticketów 3.10-3.19 i 3 wzory porządku. Drzewo ma **7 wzorów szwu**: sześć z DW-452 (S1-S6) i S7, licznik `$problemsBefore` w każdej linii `STEP` (checki browserhost z 3.7 i 3.8 oraz `release-package` i `shell-long-title`); DW-452 go nie liczył, bo spis retro obejmował tylko 3.10-3.19. **Porządek ma 3 wzory** (P1-P3), jak w DW-452; różnią się dodatkowo tym, czy akcje są chronione (kolumna „ochrona”).

**Szew wyniku kroku**

| Wzór | Check | Plik, miejsce | Wzór w kodzie |
|---|---|---|---|
| S1 znaczniki okna | foreground-report | `tools/check-foreground-report.ps1:73-75`, znaczniki `:632`, `:652`, `:673`, gotowe `:649`, `:670`, `:687` | `$stepMarks['<id>'] = $problems.Count`, `$stepsDone.Add('<id>')`; ocena okna w `Write-RunSteps` `:111-147` |
| S1 | native-tracer | `tools/check-native-tracer.ps1:109-111`, 7 znaczników (`:521`-`:746`), 7 × `$stepsDone.Add` | jak wyżej; `Write-RunSteps` `:161-198` |
| S2 początek + `Save-StepResult -Found` | install | `tools/check-install.ps1:92-94`, `Save-StepResult` `:101-105` (7 wywołań), 7 × `$stepsBegun.Add` | `[void]$stepsBegun.Add('<id>')` … `Complete-Step` → `Save-StepResult -Id '<id>' -Found $found` |
| S2 | hotfix-driver | `tools/check-hotfix-driver.ps1:86-88`, `:98-102` (8), `$stepResults['0'] = 'PASS'` `:504` | jak wyżej (ciało `Save-StepResult` identyczne z install i update) |
| S2 | update | `tools/check-update.ps1:123-127` (11), `:1109` | jak wyżej |
| S2 | supervise | `tools/check-supervise.ps1:192-195`, `:1221-1227` (23, w tym 7 z `-Result`), `:2095` | jak wyżej, z `-Result`/`-Reason` (wynik podany wygrywa z `-Found`) |
| S3 licznik `-Since` | moonlight-host | `tools/check-moonlight-host.ps1:121-124`, `:948-951` (13), 13 × `$stepsBegun.Add`, NA M1/M10 `:1501-1504` | `$mxAt = $problems.Count` … `Save-StepResult -Id 'Mx' -Since $mxAt` |
| S3 | moonlight-return | `tools/check-moonlight-return.ps1:104-107`, `Update-StepFailure`/`Save-StepResult` `:665-672` (6/6) | porażka do `$stepsFailed` przez `-Since`, zapis czyta zbiór |
| S3 | audio-tiles | `tools/check-audio-tiles.ps1:137-146`, `Save-StepResult` `:917` (6), `$stepsBegun.Add` `:1420`, `:1506`, `:1510`, `:1514`, `:1765` | `-Since` z `-Result`/`-Reason` (przyrost wygrywa) |
| S4 części | audio-tiles | `Start-PassPart`/`Complete-PassPart` `:928-939` (8/7), `$stepsFailed.Add($script:stepOpen)` `:1666`, `:1670` | `$script:stepOpen`, `$script:partAt` |
| S4 | netflix-pause | `tools/check-netflix-pause.ps1:1806-1811`, `:1865-1875` (19/19); bezpośrednio `$stepResults` `:2765`, `:2850`, `:2888`, `:2932`, `:3262`, `:3367`; `$stepsFailed.Add` `:3306`, `:3321`, `:3339`, `:3383`; `$stepsDone.Add` `:3339`, `:3388` | `Start-StepPart`/`Complete-StepPart` (ciało identyczne w pause, playback, screens) |
| S4 | netflix-playback | `tools/check-netflix-playback.ps1:116-121`, `:166-176`; `$stepResults` `:804`, `:805`, `:869`; `$stepsFailed.Add` `:839`, `:885` | jak wyżej |
| S4 | netflix-screens | `tools/check-netflix-screens.ps1:124-127`, `:173-183`; `$stepResults` `:765`, `:884`, `:1006` | jak wyżej |
| S5 początek/koniec + czysta ocena | home-s10 | `tools/check-home-s10.ps1:136-137`, 6 × `.Add` (`:1916`/`:1918`, `:2068`/`:2082`, `:2093`/`:2143`); ocena `Get-HomeStepResults` `:706-778` | `$stepBegun` (List), `$stepEnded` |
| S5 | smoke | `tools/check-smoke.ps1:154-158`, 7 × `$stepsBegun.Add`, 8 × `$stepsEnded.Add`, `$stepResults['user-data']` `:1201`; rekordy `Complete-SmokeStep` `:205-216` → `Add-SmokeStepRecord` `:746-766` | znaczniki + rekordy |
| S5 | netflix-dpad | `tools/check-netflix-dpad.ps1:260-267`, `Enter-Step` `:359-370` (`$enteredSteps.Add` `:363`), `Add-ProblemRecord` `:346`; ocena `tools/check-netflix-dpad/verdict.ps1:180-238` | znacznik wejścia + problem oznaczony krokiem |
| S5 | osk-netflix | `tools/check-osk-netflix.ps1:342-350`, `Enter-Step` `:521-525` (+ 9 wywołań w `check-osk-netflix/foreground.ps1`, 9 w `moonlight-ui.ps1`), `Problem` `:505`; ocena `Get-OskStepResults` `:372-440`; `Entered` z `$stepStarts` `:2941` | jak dpad, problem jako tekst `[krok] ...` |
| S6 tekst | netflix-preflight | `tools/check-netflix-preflight.ps1:130-172` | `Write-PreflightSteps` z tekstów powodów, bez zapisu w biegu |
| S7 licznik w linii `STEP` | browserhost-action, -adopt, -cdp-reset, -errors, -reconnect, -reload, -restart, -tracer | 4, 10, 6, 6, 5, 2 (+ 2 kroki trójgałęziowe `:431-433`, `:510-512`), 8, 7 wystąpień; trójgałęziowy krok 3 action `:469-471` | `$currentStep = '<id>'; $problemsBefore = $problems.Count` … `Write-StepResult -Id '<id>' -Result $(if ($problems.Count -gt $problemsBefore) { 'FAIL' } else { 'PASS' }) -Ledger $stepLedger` |
| S7 | release-package | `tools/check-release-package.ps1:173-311` (6 × `$failures.Count -gt $before`) | jak wyżej, w `Invoke-ReleaseCheck` |
| S7 | shell-long-title | `tools/check-shell-long-title.ps1:340` | jeden krok `all`, `$problems.Count -gt 0` |
| — | browserhost-e2e | `tools/check-browserhost-e2e.ps1:379-415` | brak szwu: `Write-SuiteSteps` liczy wynik z rekordów faz na końcu |

**Porządek po biegu**

| Wzór | Check, miejsce (`try` / `finally`) | Ochrona akcji |
|---|---|---|
| P1 kroki w `try`, `finally` sprząta, problem `cleanup:` liczy się do werdyktu albo okna ostatniego kroku | browserhost-action `:363`/`:551-575`; -errors `:470`/`:578-583` (+ `try`/`finally` scenariuszy `:257`/`:318`, `:325`/`:353`, `:529`/`:572`); -reconnect `:253`/`:393-400`; -reload `:334`/`:524-539`; -restart `:459`/`:651-665`; -tracer `:252`/`:414-421`; foreground-report `:631`/`:692-708`; native-tracer `:520`/`:786-811`; moonlight-host `:1520`/`:1738-1747` (+ 5 scenariuszy `:1079`/`:1129`, `:1180`/`:1197`, `:1315`/`:1353`, `:1365`/`:1393`, `:1404`/`:1429`); moonlight-return `:847`/`:1015-1042`; home-s10 `:2035`/`:2149-2155`, `Invoke-RestoreRun` `:1906`/`:1924`, `Invoke-RestoreTarget` `:1873-1890`; release-package `:208`/`:307-309`; shell-long-title `:250`/`:324-337`; osk `foreground.ps1:375`/`:778-792`, `moonlight-ui.ps1:224`/`:424-449` | częściowa: reconnect, tracer (bh) i część action/errors bez ochrony |
| P2 `finally` jako krok | browserhost-adopt krok `10` `:1051`/`:1552-1590`; install `7` `:500`/`:677-706`; hotfix-driver `8` `:510`/`:660-700`; update `Z` `:1114`/`:1371-1398`; supervise `16` `:2117`/`:3049-3105`; audio-tiles `isolation` `:1422`/`:1764-1795` (+ część `end` w `finally` przebiegu `:1548`/`:1673-1734`); smoke `user-data` `:1069`/`:1184-1194`; netflix-pause `cleanup` `:2492`/`:3310-3368`; netflix-playback `cleanup` `:684`/`:844-870`; netflix-screens `cleanup` `:709`/`:981-1007` | częściowa: adopt zamyka aplikacje i przechwytywacz bez ochrony |
| P3 wynik liczony na końcu z faktów sprzątania | netflix-dpad `:446`/`:475-501` (problemy oznaczone `cleanup`); osk-netflix `:1481`/`:2873-2899` (`[cleanup]`); browserhost-e2e `:859`/`:880-888` plus przywrócenie `apps.json` po `finally` `:891-897` (fakty kroku `isolation`) | e2e: przywrócenie po `finally` nie biegnie po wyjątku (pułapka robi `break`) |

Bez sprzątania po biegu: browserhost-cdp-reset (tylko `Remove-Item $resultPath` w kroku `:426`), netflix-preflight.

Wczesne wyjścia: każde `Stop-CouldNotRun`/`exit` jest przed głównym `try` (nic jeszcze nie stworzone) albo w `try` (`release-package` `return` `:213`, `:225`; audio `Stop-CouldNotRun` rzuca), więc `finally` je obejmuje. Dev sprawdza to dla każdego checku przy zmianie (zadanie „Porządek”).

### API (moduł)

Jeden zapis na bieg checku; `New-StepRecord` ustawia go jako bieżący zapis modułu (`$script:StepRecord`) i zwraca go. Funkcje zapisu bez zapisu rzucają `<funkcja>: no step record; call New-StepRecord first`.

```powershell
$stepRecord = New-StepRecord -Problems $problems   # Problems: lista checku (czytana tylko .Count; List[string] albo List[object])
# Pola: Problems; Results, Reasons (Dictionary[string,string], Ordinal); Begun, Done, Failed (HashSet[string], Ordinal); Marks ([ordered]@{}); Open (''); At (0)
Add-StepBegin -Id '3'        # Begun.Add; Marks[Id] = Problems.Count, gdy Id nie ma jeszcze znacznika. Open i At bez zmiany (S2, S3, S5).
Start-StepPart -Id '3'       # Add-StepBegin; Open = Id; At = Problems.Count (S1, S4, S7, Enter-Step dpad/osk).
Complete-StepPart -Id '3' [-Since <int>]   # baza = -Since, albo At gdy Open -ceq Id, albo Problems.Count; przyrost → Failed.Add; Done.Add; Open = '' gdy Open -ceq Id.
Add-StepFailure -Id '3' [-Since <int>]     # bez -Since: Failed.Add; z -Since: tylko przy przyroście; puste Id nic nie robi (dziś Add('') bez skutku).
Save-StepResult -Id '3' [-Found <lista>] [-Since <int>] [-Result <s>] [-Reason <s>]
#   Results[Id] = pierwsza pasująca reguła: (1) -Since i przyrost → FAIL; (2) Failed ma Id → FAIL; (3) -Result niepusty → -Result
#   (i Reasons[Id] = -Reason, gdy niepusty); (4) -Found ma element → FAIL; (5) PASS. Wartość -Result zapisana jak jest ('NOT-APPLICABLE:no-content' w pause).
Get-StepPartResult -Id '3' [-Result 'PASS']   # FAIL przy przyroście od At (Open -ceq Id) albo od Marks[Id]; inaczej -Result. Bez obu: rzuca.
Invoke-RunCleanup -Actions @({ ... }, { ... }) [-OnProblem { param($Message) ... }]
#   Każda akcja po kolei (& $action); wyjątek akcji → 'cleanup: <tekst wyjątku>' przez -OnProblem, a bez niego do Problems bieżącego zapisu
#   (bez zapisu: rzuca po wszystkich akcjach). Nie woła exit, niczego nie zwraca.
```

Reguła (2) w `Save-StepResult` daje ten sam wynik co dziś: w pause zbiór `Failed` wygrywa w `Write-RunSteps` przed `Results`, a w audio identyfikatory części (`start`, `home`, `moonlight`, `web`, `end`) i zapisów (`install`, `K`, `D`, `T`, `isolation`) są rozłączne. Decyzja (auto) 2026-12-22: dwie funkcje początku (`Add-StepBegin`, `Start-StepPart`), bo w S2/S3 kroki się przeplatają (moonlight-host zapisuje M4, M5, M6, M11, M12, M8, M9, M7), a otwarta część w audio (`$script:stepOpen`) trafia do `Failed` w `catch`; `Start-StepPart` dla takich znaczników zmieniłby ten zbiór.

Akcja `Invoke-RunCleanup` biegnie w zakresie potomnym (`&`): wartość dla dalszego kodu zapisuje do tabeli albo listy checku (`$cleanupState.ProfileRemoved = ...`), nigdy przez zwykłe przypisanie (e2e: `$profileRemoved`, `$installRemoved`). Akcja zachowuje swoją dzisiejszą ochronę (np. `catch` tylko z `Note`, tekst `cleanup runtime:` w restart); rama dodaje ochronę tylko tam, gdzie dziś wyjątek wychodził z `finally`. Decyzja (auto) 2026-12-22: to jedyna zmiana zachowania (ścieżka błędu, której żaden self-test nie biegnie): zamiast wyjątku bez linii `STEP` check daje problem `cleanup:` i swoje linie `STEP`.

### Mapa zamian (REQ-02)

| Dziś | Po zmianie |
|---|---|
| `New-Object` danych kroku (`$stepResults`, `$stepReasons`, `$stepsBegun`, `$stepsDone`, `$stepsFailed`, `$stepMarks`, `$stepBegun`/`$stepEnded` home, `$stepsEnded` smoke, `$enteredSteps` dpad) | `$stepRecord = New-StepRecord -Problems <lista>` i aliasy (`$stepsEnded`/`$stepEnded` = `Done`, `$stepBegun`/`$enteredSteps` = `Begun`); `.ToArray()` na zbiorze → `@(...)` |
| `[void]$stepsBegun.Add('<id>')` (S2, S3, audio, smoke) / `$stepBegun.Add` (home) | `Add-StepBegin -Id '<id>'` |
| `$stepMarks['<id>'] = $problems.Count` (S1) / `$currentStep = '<id>'; $problemsBefore = $problems.Count` (S7) / `Start-StepPart`, `Start-PassPart` (S4) / `$enteredSteps.Add($Id)` w `Enter-Step` (dpad; osk dodaje wywołanie) | `Start-StepPart -Id '<id>'` |
| `$stepsDone.Add` / `$stepsEnded.Add` / `$stepEnded.Add` / `Complete-StepPart`, `Complete-PassPart` | `Complete-StepPart -Id '<id>'` (z `-Since`, gdy dziś baza jest inna niż otwarta część) |
| `$stepsFailed.Add(<id>)`, `Update-StepFailure -Id -Since` | `Add-StepFailure -Id <id> [-Since]` |
| lokalne `Save-StepResult`, `$stepResults['<id>'] = <wynik>` (i `$stepReasons[...]`) | `Save-StepResult -Id '<id>' ...` z modułu |
| `-Result $(if ($problems.Count -gt $problemsBefore) { 'FAIL' } else { 'PASS' })` (S7; trójgałęziowe kroki: `-Result $(if (<hit>) { 'PASS' } else { 'FAIL' })` jako `-Result` funkcji) | `-Result (Get-StepPartResult -Id '<id>')` |
| osk `Entered = @($stepStarts | ForEach-Object { [string]$_.id })` (`:2941`, `foreground.ps1`, `moonlight-ui.ps1`) | `Entered = @($stepsBegun)` (`Enter-Step` woła `Start-StepPart` w tej samej chwili co `$stepStarts.Add`) |

Zostają (decyzja (auto) 2026-12-22): oznaczanie problemu krokiem (`$script:currentStep` dpad/osk, `Add-ProblemRecord`, `Problem`) i czyste funkcje oceny S5 (jedna reguła na check, testowana przez wyciąganie z AST w `check-dpad-verdict.ps1`, `check-run-entries.ps1` i w self-testach); S6 (jeden check, tabela tekstów, brak zapisu w biegu); `$stepStarts` (dowody czasu). Nie są kopią jednej reguły; idą do DW-NEW-backlog-47-1 razem z kopiami drukowania.

### Reguła `step-seam-copies` (REQ-04)

`Get-StepSeamCopies -Ast -Label` na plikach `$stopScopeFiles` (każdy `tools/check-*.ps1` z `$Steps` na najwyższym poziomie i skrypty folderów `check-netflix-dpad/`, `check-osk-netflix/`). Kod self-testu się nie liczy: funkcja `Invoke-SelfTest`, blok `if ($SelfTest)` i funkcje pomocnicze self-testu z jawnej listy reguły (plik, nazwa; dev dopisuje te, które reguła wskaże na drzewie bazy, z powodem w komentarzu). Problem to `<plik>:<linia> <co>`:
- K1: definicja funkcji o nazwie z modułu (`New-StepRecord`, `Add-StepBegin`, `Start-StepPart`, `Complete-StepPart`, `Add-StepFailure`, `Save-StepResult`, `Get-StepPartResult`, `Invoke-RunCleanup`) albo starej kopii (`Start-PassPart`, `Complete-PassPart`, `Update-StepFailure`).
- K2: kopia reguły licznika: `if` albo podwyrażenie z warunkiem `<$problems|$failures|$found>.Count -gt <x>` i gałęziami będącymi stałymi `'FAIL'` i `'PASS'`.
- K3: zapis danych kroku poza modułem: `.Add(` na `$stepsBegun`, `$stepBegun`, `$stepsDone`, `$stepsEnded`, `$stepEnded`, `$stepsFailed`, `$enteredSteps`; przypisanie do indeksu `$stepResults`, `$stepReasons`, `$stepMarks`; przypisanie `$script:stepOpen` albo `$script:partAt`.
- K4: wywołanie `Invoke-RunCleanup` poza blokiem `finally`.
- K5: blok `finally`, którego własne instrukcje (poza blokami skryptu argumentu `Invoke-RunCleanup`) wołają `Stop-Process`, `Stop-Profile`, `Stop-ProcessesUnder`, `Remove-TestProfile`, `Remove-Item`, `Move-Item`, `Unregister-ScheduledTask`, `Stop-FetchInterceptor` albo metodę `CloseMainWindow` lub `Kill`.
- Kontrola zakresu: co najmniej 20 plików, co najmniej 20 wywołań `Start-StepPart`/`Add-StepBegin` i co najmniej 20 plików z `Invoke-RunCleanup` (dev ustala dokładne minima z drzewa po zmianie i zapisuje je w planie).

`step-seam-copies-rule` przez `Get-WiringRuleProblems` na `check-netflix-screens.ps1`, `Old = 'function Write-RunSteps {'`, `Count = 1`, każda mutacja wstawia przed nim jedną funkcję (teksty składane z części, jak w `stop-reason-copies-rule`): C1 `function Start-StepPart { param([string]$Id) }`; C2 `function Get-PartWhy { if ($problems.Count -gt 0) { 'FAIL' } else { 'PASS' } }`; C3 `function Set-PartWhy { $stepResults['1'] = 'PASS' }`; C4 `function Clear-Late { try { } finally { Remove-Item -LiteralPath $installRoot -Recurse -Force } }`; C5 `function Clear-Early { Invoke-RunCleanup -Actions @({ }) }`.

### Poza ticketem (wpisy DW)

- DW-NEW-backlog-47-1 (low): kopie drukowania i oceny: pętla reguły `Write-RunSteps` identyczna w pause `:940-961`, playback `:185-206`, screens `:489-510`; prawie identyczne `Write-RunSteps` install, hotfix-driver, update, supervise, moonlight-host, moonlight-return, foreground-report, native-tracer; `Stop-CouldNotRun` (24 checki) i `Stop-NotApplicable` (5); linia `$unfinishedReason` dpad `:307` = osk `:449`; oznaczanie problemu krokiem w dpad i osk. Powód: drukowanie nie jest szwem zapisu, a linie `STEP` nie mogą się zmienić w tym tickecie.
- DW-NEW-backlog-47-2 (low): kopie ciał akcji sprzątania: `Remove-TestProfile` (action `:177`, adopt `:269`, errors `:169`, reload `:161`, restart `:183`, e2e `:662` z bool), zamknięcie aplikacji (`CloseMainWindow` + `WaitForExit(8000)` + `Stop-Process`, 8 checków), przywrócenie kopii `apps.json` (6), zabicie MediaStation pod folderem (8), usunięcie `$installRoot` przez `Wait-For`. Rama jest w module; ciała zostają w akcjach.

### Ryzyko

`risk: high` (ticket: `medium`; podniesione 2026-12-22 (auto)): zmiana dotyka 29 skryptów checków (27 `tools/check-*.ps1` i 2 skrypty `tools/check-osk-netflix/`) oraz 2 pliki testów (`check-dpad-verdict.ps1`, `check-run-entries.ps1`); `check-browserhost-action`, `check-browserhost-reload` i `check-netflix-playback` nie mają self-testu (playback ma przypadki `playback-steps` w `check-checks-module.ps1`), a ścieżek wyjątku w `finally` nie biegnie żaden self-test. Te ścieżki sprawdza tylko reguła AST i przegląd diffu.

## Verification

Maszyna planu: ALDER. Dev identyfikuje maszynę poleceniem z AGENTS.md i przy każdej komendzie zapisuje: komendę, exit code, commit, maszynę. Przed każdym biegiem testów: brak procesu `run-gates.ps1` bez `-SelfTest` (DW-494). Logi w `%TEMP%\mediastation-briefs\backlog-47-*`.

**Commands:**
1. Baza REQ-05 (przed pierwszą edycją, po przygotowaniu): `pwsh -NoProfile -File tools/run-all-check-selftests.ps1 -OutputDir %TEMP%\mediastation-briefs\backlog-47-before` i `pwsh -NoProfile -File tools/check-checks-module.ps1 -NoDesktop > %TEMP%\mediastation-briefs\backlog-47-before\module.out.txt` -- expected: zapisany wynik (`SELFTESTS PASS`; czerwień bazy zapisać jako bazę, nie naprawiać).
2. `pwsh -NoProfile -File tools/check-checks-module.ps1 -NoDesktop` -- expected: exit 0, `All module cases passed.`, nowe przypadki `step-record` … `run-cleanup-throw`, `step-seam-copies`, `step-seam-copies-rule`, a także `step-wiring`, `step-wiring-rule`, `audio-tiles-wiring`, `audio-tiles-wiring-rule`, `stop-reason-copies`, `early-exit-step-lines` PASS. To samo w `powershell -NoProfile -ExecutionPolicy Bypass -File ...`.
3. Po zmianie: `pwsh -NoProfile -File tools/run-all-check-selftests.ps1 -OutputDir %TEMP%\mediastation-briefs\backlog-47-after` i moduł do `...-after\module.out.txt` -- expected: `SELFTESTS PASS` (5.1 i 7, w tym `live-run` i `node --test`).
4. Porównanie (skrypt w `%TEMP%`, nie w repo): dla każdego `<check>-<edycja>.out.txt` i `.err.txt` lista linii pasujących do `^\s*(STEP|CASE) ` (ścieżki `%TEMP%` → `<temp>`, czas `\d+(\.\d+)? ?m?s` → `<time>`) przed = po, w tej samej kolejności; linie `PASS|FAIL <check> [<edycja>]` przed = po; moduł: każda linia `CASE` bazy jest po zmianie bez zmiany, nowe linie tylko ponad nie -- expected: 0 różnic; w planie liczby `CASE` na plik przed i po.
5. `pwsh -NoProfile -File tools/run-gates.ps1 -SelfTest` i `powershell -NoProfile -ExecutionPolicy Bypass -File tools/run-gates.ps1 -SelfTest` -- expected: exit 0, raz na edycję.
6. `git diff --stat 81b628560b39c8c513ee713fd04a306a0b723408 -- tools/live-run.ps1 tools/live-run tools/coverage-map.json AGENTS.md _bmad/custom` -- expected: pusto; `(Get-Content tools/check-netflix-dpad.ps1).Count` ≤ 600.
7. `dotnet test --filter "Category!=Desktop"` -- nie w tym buildzie: zmiana nie dotyka `src/` ani `tests/`. Gdy jednak dotknie: raz, pełne wyjście do `%TEMP%\mediastation-briefs\backlog-47-plan-test-<k>.log`, ścieżka i czerwone testy w planie.
8. Pełna bramka `tools/run-gates.ps1 -Ref backlog-47`: gate not run: lead queues it.

**Rekord uruchomień (Dev backlog-47, ALDER `B760 Pro RS/D4`, 2026-12-23; pełne wyjścia w `%TEMP%\mediastation-briefs\`):**

| # | Komenda | Commit | Exit | Wynik |
|---|---|---|---|---|
| 0 | `dotnet build MediaStation.slnx`; w `web/` `npm ci`, `npm run contracts` | `5b4de14c` (baza) | 0, 0, 0 | przygotowanie |
| 1 | `pwsh -NoProfile -File tools/run-all-check-selftests.ps1 -OutputDir ...\backlog-47-before` | `5b4de14c` | 0 | `SELFTESTS PASS: 26 checks x 2 editions + node --test (9 files), 1438.2 s (0 failed runs)` |
| 1 | `pwsh -NoProfile -File tools/check-checks-module.ps1 -NoDesktop` (baza) | `5b4de14c` | 0 | 396 linii `CASE`, `All module cases passed.` |
| 2 | `check-checks-module.ps1 -NoDesktop`, `pwsh` i `powershell -NoProfile -ExecutionPolicy Bypass` | `4f247715` | 0, 0 | 409 `CASE`, `All module cases passed.` |
| 3 | `run-all-check-selftests.ps1 -OutputDir ...\backlog-47-after` | `4f247715` | 0 | `SELFTESTS PASS ... 1426.4 s (0 failed runs)`; log `backlog-47-dev-test-2.log` |
| 4 | po review: `check-checks-module.ps1 -NoDesktop` w `pwsh` i `powershell` | `33bfc149` | 0, 0 | 414 `CASE`, `All module cases passed.` |
| 5 | po review: `run-all-check-selftests.ps1 -OutputDir ...\backlog-47-after2` | `33bfc149` | 0 | `SELFTESTS PASS: 26 checks x 2 editions + node --test (9 files), 1345.7 s (0 failed runs)`; log `backlog-47-dev-test-4.log` |
| 6 | `check-checks-module.ps1 -NoDesktop` do `...\backlog-47-after2\module.out.txt` | `33bfc149` | 0 | 414 `CASE` |
| 7 | porównanie (`%TEMP%\mediastation-briefs\b47\compare-all.ps1`) `backlog-47-before` z `backlog-47-after2` | `33bfc149` | 0 | 106 plików wyjścia (`.out`/`.err`), 0 różnic w liniach `STEP`, `CASE`, `PASS|FAIL`; moduł 396 → 414: 0 przypadków bazy zmienionych, 18 nowych |
| 8 | `powershell -NoProfile -ExecutionPolicy Bypass -File tools/run-gates.ps1 -SelfTest` i `pwsh -NoProfile -File tools/run-gates.ps1 -SelfTest` | `33bfc149` | 0 (5.1), 0 (7) | `SELFTEST PASS (55 cases)` w obu edycjach (5.1 w oknie, w którym zaczynała biec bramka `7.8-merge` innego Epic Leada; wynik zielony); log `backlog-47-dev-test-5.log`; wcześniejszy bieg na `4f247715`: obie edycje exit 0, `SELFTEST PASS (55 cases)` (`backlog-47-dev-test-3.log`) |
| 9 | `git diff --stat 81b628560b39c8c513ee713fd04a306a0b723408 -- tools/live-run.ps1 tools/live-run tools/coverage-map.json AGENTS.md _bmad/custom` | `33bfc149` | 0 | pusto; `tools/check-netflix-dpad.ps1` 564 linie (≤ 600), ASCII bez BOM |
| 10 | `dotnet test --filter "Category!=Desktop"` | — | — | nie biegło: zmiana nie dotyka `src/` ani `tests/` |
| 11 | pełna bramka `tools/run-gates.ps1 -Ref backlog-47` | — | — | gate not run: lead queues it |

Liczba linii `STEP`+`CASE`+`PASS|FAIL` na plik, taka sama przed i po, w każdej z dwóch edycji: audio-tiles 147, browserhost-adopt 84, -cdp-reset 15, -e2e 71, -errors 8, -reconnect 6, -restart 6, -tracer 6, foreground-report 27, home-s10 126, hotfix-driver 52, install 54, moonlight-host 172, moonlight-return 99, native-tracer 46, netflix-dpad 540, -pause 312, -preflight 10, -screens 38, osk-netflix 322, release-package 36, shell-long-title 18, smoke 62, supervise 330, update 95, live-run 239. `check-browserhost-action`, `-reload` i `check-netflix-playback` nie mają self-testu (brak baz); sprawdzone parsowaniem, regułami `step-seam-copies` i `step-part-ids` oraz przeglądem diffu.

Uwaga o bramce: gdy poprawiałem po review sześć checków, odpaliłem ich self-testy (`browserhost-errors`, `moonlight-host`, `home-s10`, `smoke`, `browserhost-e2e`, `netflix-pause`) ok. 6 minut, gdy w innym worktree biegła bramka `7.7-merge` (sprawdziłem proces dopiero po starcie). Wyniki moje są zielone; jeśli bramka `7.7-merge` miała czerwień w tym oknie (02:27-03:00), może to być powód.

**Spis z reguły (REQ-01).** `Get-StepSeamCopies` na drzewie bazy dała 420 problemów w 29 z 43 plików zakresu (K1 16, K2 64, K3 181, K4 0, K5 159); po zmianie 0 (przypadek `step-seam-copies`). 29 plików to dokładnie skrypty ze spisu (tabele S1-S5, S7 i P1-P3 w Design Notes: 27 `tools/check-*.ps1` + 2 skrypty `check-osk-netflix/`); `check-netflix-preflight.ps1` (S6) i pliki bez kopii mają 0 na bazie. Różnica względem tabel: tabele opisują wzory i miejsca (wzór na check), reguła liczy każde wystąpienie, więc liczby się nie porównują jeden do jednego; K4 jest 0 na bazie, bo `Invoke-RunCleanup` jeszcze nie istniał. Spis wzorów: 7 szwu (DW-452 liczył 6; siódmy to licznik `$problemsBefore` w S7) i 3 porządku.

**Punkty żywe:** każdy check pod `tools/live-run.ps1`, wyjątek w akcji sprzątania w prawdziwym biegu i brak procesów po żywym biegu: `not-applicable`, powód `live checks off`.
**Live (not-applicable: live checks off):**
- Każdy check ze spisu pod `tools/live-run.ps1` (`live_run = true`): linie `STEP` i kody wyjścia takie jak przed ticketem -- `not-applicable`, powód `live checks off`.
- Wyjątek w akcji sprzątania w prawdziwym biegu (np. zablokowany profil Edge): problem `cleanup: ...`, kolejne akcje biegną, linie `STEP` są -- `not-applicable`, powód `live checks off`.
- Po żywym biegu brak procesów MediaStation i Edge pod folderem testu i przywrócony `apps.json` -- `not-applicable`, powód `live checks off`.

## Auto Run Result

Status: built

Dev (bmad-build-auto, route `full`, review `thorough`), 2026-12-23 (auto), ran on ALDER (`B760 Pro RS/D4`), baza `81b628560b39c8c513ee713fd04a306a0b723408`, commit kodu `33bfc149`.

**Zmiana.** Moduł `tools/MediaStation.Checks.psm1` ma jeden zapis kroku (`New-StepRecord`, `Add-StepBegin`, `Start-StepPart`, `Complete-StepPart`, `Add-StepFailure`, `Save-StepResult`, `Get-StepPartResult`) i jedną ramę sprzątania `Invoke-RunCleanup` (każda akcja w swoim `try`, problem `cleanup: <tekst>` doręczany od razu do `-OnProblem` albo do listy zapisu, wyjątek procedury nie wychodzi z ramy, bez `exit`). 29 skryptów checków (27 `tools/check-*.ps1`, 2 skrypty `check-osk-netflix/`) używa ich zamiast lokalnych kopii; `finally`, które sprzątają, idą przez ramę. Nowe przypadki w `tools/check-checks-module.ps1` (18): `step-record`, `step-begin`, `step-part`, `step-failure`, `save-step-result`, `step-part-result`, `step-record-missing`, `run-cleanup`, `run-cleanup-on-problem`, `run-cleanup-handler-throws`, `run-cleanup-step-part`, `run-cleanup-scope`, `run-cleanup-exit`, `run-cleanup-throw`, `step-seam-copies`, `step-seam-copies-rule` (C1-C11 i tekst kontrolny), `step-part-ids`, `step-part-ids-rule` (I1-I3). Przypadki `step-wiring`, `audio-tiles-wiring`, `result-string-wiring` i self-testy pinujące stary tekst są przepięte bez zmiany nazwy i wyniku.

**Pliki.** `tools/MediaStation.Checks.psm1`; `tools/check-{audio-tiles,browserhost-action,browserhost-adopt,browserhost-cdp-reset,browserhost-e2e,browserhost-errors,browserhost-reconnect,browserhost-reload,browserhost-restart,browserhost-tracer,foreground-report,home-s10,hotfix-driver,install,moonlight-host,moonlight-return,native-tracer,netflix-dpad,netflix-pause,netflix-playback,netflix-screens,osk-netflix,release-package,shell-long-title,smoke,supervise,update}.ps1`; `tools/check-osk-netflix/{foreground,moonlight-ui}.ps1`; `tools/check-dpad-verdict.ps1`, `tools/check-run-entries.ps1`; `tools/check-checks-module.ps1`; `_bmad-output/initiative-mediastation-mvp/deferred-work.md` (DW-452 `status: done 2026-12-23 (backlog-47)`, nowe `DW-NEW-backlog-47-1` i `-2`, oba `severity: low`, `owner: backlog`); ten plan.

**Review (thorough, 4 soczewki, 32 wyniki):** patche zastosowane: 9 `medium` (K5 widział tylko listę komend, a 3+3+1+1+1 `finally` zostało poza ramą; pause krok 10; wyjątek `-OnProblem`; doręczanie problemu po wszystkich akcjach; brak reguły dla id kroków) i 8 `low` (mutacje i kontrola reguły, K3, przypadek zakresu, e2e, smoke `user-data`); odrzucone: 6 `false` i 9 `low` z powodami w `## Review Triage Log`. Odroczone: 0 (lista `deferred` jest pusta, bo nowe wpisy DW są `low`, nie `medium` ani `high`). Wpisy `DW-NEW-backlog-47-1` i `-2` (kopie drukowania i oceny, kopie ciał akcji sprzątania) zostały w `deferred-work.md` jako zakres poza ticketem.

**Follow-up review recommended: true.** Patchowano więcej niż dwa wpisy `medium`. Nieweryfikowane ryzyko: ścieżki wyjątku w `finally` i skrypty bez self-testu (`check-browserhost-action`, `-reload`, `check-netflix-playback`) sprawdza tylko reguła AST (`step-seam-copies`, `step-part-ids`) i przegląd diffu, a nie żywy bieg; zmiany po review (owinięcie 9 dalszych `finally`, doręczanie problemów od razu) przeszły self-testy i porównanie REQ-05, ale żaden self-test nie biegnie ich ścieżek błędu.

**Weryfikacja.** `SELFTESTS PASS` przed i po (106 plików wyjścia, 0 różnic w liniach `STEP`/`CASE`/`PASS|FAIL`); `check-checks-module.ps1 -NoDesktop` 396 → 414 przypadków, w `pwsh` i `powershell`, exit 0, 0 przypadków bazy zmienionych; `run-gates.ps1 -SelfTest` exit 0 w obu edycjach (`SELFTEST PASS (55 cases)`); `git diff` po plikach zakazanych pusty; `check-netflix-dpad.ps1` 564 linie. Bramka: gate not run: lead queues it. `dotnet test`: nie biegło (brak zmian w `src/` i `tests/`). Punkty żywe: `not-applicable`, powód `live checks off`. Szczegóły w `## Verification`.

**Ryzyka resztkowe.** Zmiana zachowania (wyjątek akcji sprzątania daje problem `cleanup:` zamiast przerwania biegu) nie ma żywego dowodu; K5 rozpoznaje sprzątanie po liście nazw (nowe pomocniki sprzątania wymagają dopisania nazwy); minima reguły to wartości z drzewa po zmianie (43 pliki, 188 begin/start, 28 plików z ramą, 26 z `New-StepRecord`, 20 `Get-StepPartResult`).

## Independent review

Review (bmad-review, pełny przegląd: soczewki adversarial, edge-case-hunter, verification-gap; plan jako `claims` tylko dla edge-case), 2026-12-23 (auto), ran on ALDER (`ALDER`, płyta `B760 Pro RS/D4`, model `B760 Pro RS/D4`), diff gałęzi `ticket/backlog-47-modu-checkow-jeden-szew-wyniku-kroku-i-jeden-porzadek-po-bie` od `81b628560b39c8c513ee713fd04a306a0b723408` do `13ba9948`. Wpisy `## Review Triage Log` i `## Auto Run Result` nie były brane na wiarę. Soczewki: adversarial 17 wyników (A1-A17), edge-case 12 (E1-E12, w tym 2 o `claims`), verification-gap 4 (V1-V4). Te same wady z kilku soczewek mają jeden wiersz.

**Ważne ustalenie.** `tools/live-run.ps1` ocenia pozycję tylko po liniach `STEP` (kodu wyjścia nie czyta, `live-run.ps1:12`). Problem sprzątania, który nie zmienia linii `STEP`, żywy bieg więc pomija. Stąd patche P2 i wpis DW-NEW-backlog-47-3.

**Triage.**

| # | Wynik (soczewki) | Decyzja | Uzasadnienie / zmiana |
|---|---|---|---|
| P1 | Ramka `Invoke-RestoreRun` w home-s10 bez `-OnProblem`: problem idzie do listy zastępczej zapisu, bieg może dać PASS bez przywróconego `apps.json` (A1, E1, E11) | patch | `tools/check-home-s10.ps1`: `-OnProblem { param($Message) $problems.Add($Message) }` (lista problemów biegu restore). |
| P2 | Ramy wewnątrz kroków ocenianych przez `$found` (update `Start-CheckedApp`, `Invoke-Run`, bieg A, R; supervise krok 15; smoke `Test-ErrorCode`) dają problem do `$failures`, a nie do `$found` kroku: `STEP` PASS przy `VERDICT FAIL`; przed zmianą wyjątek zostawiał krok bez wyniku (A2, A14 część 2, E3, E12) | patch | update i supervise: `-OnProblem { param($Message) $found.Add($Message) }` (`$found` kroku, który woła funkcję; gdy go nie ma, handler rzuca i rama oddaje problem do zapisu jak dotąd). smoke: handler dopisuje rekord `fail` tego samego przypadku (`Complete-SmokeStep -Name $name`), więc krok 3 jest FAIL. |
| P3 | Wewnętrzny `catch` ramy woła `Problems.Add` bez ochrony: lista, która odrzuca `Add` (tablica), wypuszcza wyjątek z ramy i pomija resztę akcji (E6) | patch | `tools/MediaStation.Checks.psm1`: `Add` w `try`, przy błędzie problem idzie do niezgłoszonych (rama rzuca po wszystkich akcjach). Przypadek `run-cleanup-fixed-list`. |
| P4 | `break`/`continue` w akcji bez własnej pętli wychodzi z `foreach` ramy (PowerShell szuka pętli w górę stosu): reszta akcji nie biegnie i nie ma problemu; sprawdzone sondą (A10) | patch | Rama woła akcję w pętli jednego przejścia (`do { } while ($false)`). Dziś żadna akcja nie ma gołego `break` (jedyny, `check-shell-long-title.ps1:346`, jest we własnej pętli). Przypadek `run-cleanup-break`. |
| P5 | `step-part-ids` nie sprawdza, że id `Get-StepPartResult` to id kroku, którego wynik podaje (`Write-StepResult -Id '1' -Result (Get-StepPartResult -Id '3')` przechodzi) (V1, E10, A12 część) | patch | `tools/check-checks-module.ps1`: id musi równać się literalnemu `-Id` komendy wokół; mutacja I4. Dziś 58 wywołań się zgadza. |
| P6 | K5 nie zna pomocników sprzątania, które ticket owinął w ramę (`Restore-Runtime`, `Close-Client`, `Stop-Main`, `Close-CheckedApp`...) (V2, E9, A6 część) | patch | Lista `$removers` uzupełniona o 9 nazw; mutacja C13. Na drzewie: 0 problemów. |
| P7 | K3 pilnuje `$script:stepOpen`, ale nie pól `$stepRecord.Open`/`.At` (V3) | patch | K3 łapie przypisanie do `$stepRecord.Open`/`.At`; mutacja C12. |
| P8 | Linia `Update` DW-452 podaje stan z `4f247715` (11 przypadków, C1-C5) (A15) | patch | Nowa linia `Update` review przy DW-452 ze stanem końcowym; linia Dev zostaje. |
| D1 | Problem sprzątania po ostatniej linii `STEP` (końcowe `finally` browserhost action/reload/reconnect/restart/tracer, moonlight-host) nie zmienia `STEP`, żywy bieg jest zielony (A3) | defer | DW-NEW-backlog-47-3 (medium). Nie regresja: na bazie linie `STEP` też były wydrukowane przed `finally`. |
| D2 | K5 to zamknięta lista; `finally` poza ramą zostają (dpad `Restore-EpisodePosition`, `Send-KeyUp`, osk `mouse_event`, pause `SetEnvironmentVariable`, `Dispose`) (A6) | defer | DW-NEW-backlog-47-4 (low). Pliki dpad są też w zakresie ticketu 48. |
| D3 | Rama bez `-OnProblem` omija `Problem` checku (brak linii `PROBLEM:`), a zapas w dpad wpisuje tekst do listy rekordów (A8, E7, E8) | defer | DW-NEW-backlog-47-5 (low). Problem jest w liczbie i w liście przy `VERDICT` (np. `check-install.ps1:736`). |
| D4 | `Save-StepResult` zostawia starszy `Reasons[Id]` przy drugim zapisie bez powodu (A13) | defer | DW-NEW-backlog-47-6 (low). Stare kopie się różniły; porównanie REQ-05 równe. |
| R1 | smoke `$userDataProblemsBefore` przed ramą: problem sprzątania liczy się w `user-data` (A4) | reject | Zmiana z review Dev (zamierzona): żywy bieg czyta tylko `STEP`, więc problem sprzątania musi dać FAIL jakiegoś kroku; okno `user-data` obejmuje ramę. Linie `STEP` na ścieżkach self-testów bez zmian. |
| R2 | smoke: następne przypadki kroku 3 na nieusuniętym profilu (A5) | reject | Każdy przypadek zaczyna od `Remove-CheckProfile` w swoim `try` (`check-smoke.ps1:555`); po P2 krok 3 jest FAIL. |
| R3 | e2e: przywrócenie `apps.json` nadal po `finally`, a plan mówi, że w akcji (A7) | reject | Ramka ma `-OnProblem`, które nie rzuca (łączenie tekstów), więc rama nie rzuca i linia `:905` biegnie po każdym błędzie akcji. Rozbieżność tekstu planu z kodem bez skutku. |
| R4 | Rekord modułu wspólny (`$script:StepRecord`): rama bez handlera może pisać do starego zapisu (A9) | reject | Każdy bieg checku tworzy zapis przed swoimi ramami; `RunProcess` release-package biegnie po `New-StepRecord` biegu. Jeden zapis na proces z założenia (Design Notes, API). |
| R5 | Jedna akcja z całą sekwencją (zamknięcie aplikacji + procesy + profil) (A11) | reject | Plan, Never: ciała akcji bez zmiany; kopie ciał to DW-NEW-backlog-47-2. |
| R6 | Stałe minima `step-seam-copies` (A16) | reject | Decyzja (auto) Dev zapisana w Implementation Notes (spadek zakresu widoczny od razu). |
| R7 | dpad/osk: `$script:currentStep` i `$stepRecord.Open` mogą się różnić (A17) | reject | Nic w dpad ani osk nie czyta `$stepRecord.Open`; problem oznacza krokiem `$script:currentStep` jak przed zmianą. |
| R8 | Ramy w środku biegu (playback `Restore-Position`, errors `Stop-Run`) już nie przerywają biegu (V4) | reject | Jedyna zmiana zachowania zapisana jako decyzja (auto) 2026-12-22 (Design Notes, API); problem trafia do listy, więc otwarty krok jest FAIL, a bieg `VERDICT FAIL`. |
| R9 | Handler home-s10 `$result.Problems += ...` może rzucić (E2) | reject | Przypisanie do pola obiektu nie rzuca w praktyce; po P1 lista zastępcza nie dostaje problemów biegu restore. |
| R10 | smoke `$script:checkStartPids` niezdefiniowane, gdy akcja rzuci (E4) | reject | `Get-UserLogStartProblems -Pids` nie jest obowiązkowy, `$null` nie rzuca; problem akcji i tak daje FAIL `user-data`. |
| R11 | update `$entriesA` niezdefiniowane, gdy akcja rzuci (E5, A14 część 1) | reject | `$entriesA = @()` jest ustawione wcześniej (`check-update.ps1:1193`). |

Odroczone: 4 (DW-NEW-backlog-47-3 medium, -4, -5, -6 low) w `_bmad-output/initiative-mediastation-mvp/deferred-work.md`. Odrzucone: 11. Patche: 8.

**Weryfikacja (ALDER, po patchach; pełne wyjścia w `%TEMP%\mediastation-briefs\`).** Przed każdym biegiem sprawdzone, że nie biegnie prawdziwa bramka; biegi czekały na koniec bramki `7.8-merge` innego Epic Leada.

| # | Komenda | Exit | Wynik | Log |
|---|---|---|---|---|
| 0 | `npm run contracts` (w `web/`), `dotnet build MediaStation.slnx` | 0, 0 | przygotowanie | `backlog-47-review-contracts.log`, `backlog-47-review-build.log` |
| 1 | `pwsh -NoProfile -File tools/check-checks-module.ps1 -NoDesktop` | 0 | 416 `CASE` (414 + `run-cleanup-break`, `run-cleanup-fixed-list`), `All module cases passed.` | `backlog-47-review-test-1.log` |
| 2 | `pwsh -NoProfile -File tools/run-all-check-selftests.ps1 -OutputDir ...\backlog-47-review-after` | 0 | `SELFTESTS PASS: 26 checks x 2 editions + node --test (9 files), 1358.0 s (0 failed runs)` | `backlog-47-review-test-2.log` |
| 3 | porównanie REQ-05 (`%TEMP%\mediastation-briefs\b47\compare-all.ps1`) `backlog-47-before` z `backlog-47-review-after` | 0 | 106 plików wyjścia, 0 różnic w liniach `STEP`/`CASE`/`PASS|FAIL`; moduł 396 → 416: 0 przypadków bazy zmienionych, 20 nowych | — |
| 4 | `pwsh -NoProfile -File tools/run-gates.ps1 -SelfTest` | 0 | `SELFTEST PASS (55 cases)` | `backlog-47-review-test-3.log` |
| 5 | `powershell -NoProfile -ExecutionPolicy Bypass -File tools/run-gates.ps1 -SelfTest` | 0 | `SELFTEST PASS (55 cases)` | `backlog-47-review-test-4.log` |
| 6 | `powershell -NoProfile -ExecutionPolicy Bypass -File tools/check-checks-module.ps1 -NoDesktop` | 0 | 416 `CASE`, 0 `CASE FAIL`, `All module cases passed.` | `backlog-47-review-test-5.log` |
| 7 | `dotnet test --filter "Category!=Desktop"` | — | nie biegło: brak zmian w `src/` i `tests/` | — |
| 8 | pełna bramka `tools/run-gates.ps1 -Ref ...` | — | gate not run: lead queues it | — |

Czerwone przypadki: brak. Punkty żywe: `not-applicable`, powód `live checks off`.
