---
title: 'Checki dpad, audio-tiles i smoke: tekst zatrzymania na powód przez Get-StopReason (DW-450, DW-452)'
type: refactor
ticket: 2
created: '2026-12-12'
status: built
baseline_revision: 'a6053c69e25fc021004246e98533aa6ea62dbe94'
route: full
route_source: pinned
risk: medium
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

**Problem:** Trzy checki mają własne kopie reguły „tekst zatrzymania → wynik i powód” (`Get-AudioStepReason`, `Get-SmokeStepReason`, linie `:164-166` w `Get-DpadStepResults`) i własny zapis kroków bez wyniku. Dlatego zatrzymanie po porażce produktu (brak `pageHello`, brak `cdpConnected`, brak kart) daje dziś linie `STEP <id> NOT-APPLICABLE` bez powodu, a nie `FAIL` (DW-450, DW-452, AD-22 „Powód obowiązkowy”).

**Approach:** Każdy z trzech checków bierze wynik i powód tekstu z `Get-StopReason` modułu, a krok bez wyniku drukuje przez `Write-UnfinishedSteps` modułu (oba z wpisu 6.1, `d544966a`). Zmieniają się tylko linie `STEP`; kod wyjścia, linia `VERDICT` i to, co check sprawdza, zostają. Self-testy dostają nowe przypadki i nowe oczekiwania.

## Boundaries & Constraints

**Always:**
- Maszyna planu: ALDER (`COMPUTERNAME` ALDER, płyta `B760 Pro RS/D4`, model `B760 Pro RS/D4`). Baza `a6053c69` (`git merge-base --is-ancestor`: exit 0).
- Kod wyjścia i tekst `VERDICT` każdego checku zostają bez zmian (`Get-DpadVerdict`, `Get-Verdict` audio, końcówka smoke `:1202-1231` nie czytają wyników kroków; nie zmieniaj ich).
- Każdy zadeklarowany krok ma dalej jedną linię `STEP`, w kolejności `$Steps` (asercje kolejności w self-testach zostają). Każdy krok ma dalej w checku wywołanie `Write-StepResult -Id '<krok>'` ze stałym tekstem (strażnik L0 w `tools/test-coverage-map.ps1:1124-1129`).
- Wynik kilku źródeł jednego kroku (dwie strony audio, kilka rekordów smoke) to wynik najgorszy: `FAIL`, potem `COULD-NOT-RUN`, potem `NOT-APPLICABLE`, potem `PASS` (AD-22, „Jeden bieg na wywołanie”).
- Pliki ASCII, CRLF, bez BOM (`check-dpad-verdict` case `split-files` sprawdza ASCII i ≤ 600 linii dla `check-netflix-dpad.ps1` i plików `check-netflix-dpad/`). Edycja przez narzędzie PowerShell albo skrypt; po każdej edycji `git diff --stat` (AGENTS.md, „Known pitfalls”).
- Komentarze po angielsku, styl ASD-STE100; opisy funkcji (nagłówki) zgodne z nowym zachowaniem.
- Testy nie startują aplikacji MediaStation, Edge z oknem ani niczego na koncie Netflix; nie piszą do prawdziwego `%LOCALAPPDATA%\MediaStation` (strażnik 5.10).

**Never:**
- Nie zmieniaj `tools/MediaStation.Checks.psm1`, `tools/check-checks-module.ps1`, `tools/run-gates.ps1`, `tools/coverage-map.json`, `tools/coverage-map.schema.md` (łańcuch 6.1/6.3/6.22/6.9; 6.5 pracuje na mapie). Brak nowego kroku bramki.
- Nie zmieniaj wywołań `Stop-CouldNotRun` ani ich `-StepReason` (dpad `:379-421`, audio `:1405-1463`, smoke `:1028-1066`), `Save-StepResult -Id 'install' ... -Result 'COULD-NOT-RUN'` w audio (`:1732`), ani tekstów `Write-Host "VERDICT ..."`: `audio-tiles-wiring` w `check-checks-module.ps1:2704-2811` liczy te wywołania i przypina tekst końcowego `Write-RunSteps` (mutacja A4) oraz `-Reason 'lock' -Ledger` (A3); `check-dpad-verdict` (`stop-step-reasons`) liczy 17 wywołań `Stop-CouldNotRun`.
- Nie dawaj powodu `not-selected` ani nowych powodów; nie ruszaj linii bez powodu, które należą do 6.22: kroki „częściowe” dpad (2, 14, 15, 17), kroki trybu, który nie biegnie, w audio (`$stepsNotApplicable`), strona audio na zastępniku, o który poprosiło wywołanie (`-NetflixStandIn`, `-MoonlightStandIn`), i `install` z `COULD-NOT-RUN` bez powodu (`:1732`).
- Nie zmieniaj nazw istniejących przypadków self-testów (mapa ich dziś nie wskazuje, ale nazwy zostają); nie zmieniaj tekstów zatrzymania w `steps-01-02-start-gate.ps1` (pasują już do wierszy 10 i 12 `Get-StopReason`).
- Bez żywego checku, aplikacji i konta (live checks off).

## I/O & Edge-Case Matrix

| Scenario | Input / State | Expected Output / Behavior | Error Handling |
|----------|--------------|---------------------------|----------------|
| dpad, porażka produktu | `StoppedIn '1'`, `NotApplicable 'no pageHello within 30s: ...'` | `STEP 1 FAIL`; kroki 2-17 bez wejścia: `FAIL`; `setup`, `cleanup`, `end`: `PASS` | exit i `VERDICT not applicable` bez zmian |
| dpad, ekran limitu | `StoppedIn '12'`, tekst limitu | 12-17: `COULD-NOT-RUN limit` (było `NOT-APPLICABLE limit`) | jw. |
| dpad, brak sesji | `StoppedIn '1'`, `no Netflix session ...` | 1-17: `COULD-NOT-RUN no-session` | jw. |
| dpad, tekst bez wiersza | `no card inside the screen within 60 s` w kroku 3 | 3-17: `FAIL` (było `NOT-APPLICABLE`) | jw. |
| dpad, przerwany bieg | problem `-Abort` w kroku 4, bez `NotApplicable` | 4 `FAIL`; 5-17 `FAIL` (było `COULD-NOT-RUN`) | jw. |
| dpad, przed biegiem | `CouldNotRun`, `Reason 'lock'` / `''` | 20 linii `COULD-NOT-RUN lock` / 20 linii `FAIL` | jw. |
| audio, strona Netflix | `-Done -Netflix <tekst limitu>` | `COULD-NOT-RUN limit` (było `NOT-APPLICABLE limit`) | brak |
| audio, produkt i host | `-Netflix 'the video does not play within 30 s' -Moonlight <host>` | `FAIL` (było `NOT-APPLICABLE no-hardware:moonlight-host`) | brak |
| audio, zastępnik na żądanie | `-Netflix 'stand-in requested' -NetflixRequested -Moonlight 'stand-in requested' -MoonlightRequested` | `NOT-APPLICABLE` bez powodu (bez zmian, 6.22) | brak |
| audio, część nieskończona | `Get-PassStepResult` bez `-Done` | `$null` (brak wyniku); `Write-RunSteps` daje `FAIL` (krok zaczęty) albo linię z `Write-UnfinishedSteps` | brak |
| audio/smoke, przed biegiem bez powodu | `Write-RunSteps -Reason ''` | kroki bez wyniku: `FAIL` (było `COULD-NOT-RUN`); `lock`/`busy`: `COULD-NOT-RUN <powód>` bez zmian | exit 2 bez zmian |
| smoke, rekord zasobu | `live run 2:notApplicable:<tekst limitu>` | `STEP 5 COULD-NOT-RUN limit` | brak |
| smoke, rekord bez wiersza | `error code 14 ...:notApplicable:msedge.exe not found, ...` | `STEP 3 FAIL` (było `NOT-APPLICABLE`) | `VERDICT not applicable or skipped` bez zmian |

</intent-contract>

## Code Map

Stan bramki na `master` (z handoffu 6.1, `d0eae84f`; ten etap jej nie uruchomił): `GATE PASS` ok. 21 min, `DOTNET passed=6417 failed=0`, `MAP covered=33 live-only=252 gap=0`, `check-checks-module -NoDesktop` 235 linii `CASE`. Etap dev mierzy na swojej bazie.

- `tools/MediaStation.Checks.psm1:1670-1700` `Get-StopReason -Text` → `{ Result; Reason; Message }` (15 wierszy, tekst spoza tabeli: `FAIL`, `''`); `:1702-1725` `Write-UnfinishedSteps -Steps -Ledger [-InProgress] [-Reason]` (pomija kroki z `-Ledger`; krok w toku `FAIL`; inne `COULD-NOT-RUN <Reason>`, a przy pustym `-Reason` `FAIL`; `-Ledger` obowiązkowy, nie `$null`). Tylko do odczytu.
- `tools/check-netflix-dpad/verdict.ps1:136-190` `Get-DpadStepResults` -- usuń `:164-166` (kopia reguły). Nowe reguły kroku, pierwsza pasująca: `-CouldNotRun` → brak wyniku; problem kroku albo problem bez kroku → `FAIL`; krok zatrzymania (`$stopped`, dziś `:178`) → `Result`/`Reason` z `Get-StopReason -Text $NotApplicable`; krok numerowany bez wejścia → brak wyniku; `$partial` → `NOT-APPLICABLE` bez powodu (bez zmian); inaczej `PASS`. „Brak wyniku” = brak klucza w słowniku. Zaktualizuj komentarz `:137-146` i nagłówek pliku `:5`.
- `tools/check-netflix-dpad.ps1:291-316` `Write-DpadSteps` -- powód kroków bez wyniku: `-CouldNotRun` → `[string]$Facts['Reason']`; inaczej `(Get-StopReason -Text ([string]$Facts['NotApplicable'])).Reason` (pusty tekst daje `''`). Gdy `-Ledger` jest `$null`, utwórz lokalny `HashSet[string]` (ordinal). Każda z 20 linii: `if ($r.ContainsKey('<id>')) { Write-StepResult -Id '<id>' -Result ... -Reason ... -Ledger $Ledger } else { Write-UnfinishedSteps -Steps @('<id>') -Ledger $Ledger -Reason $unfinishedReason }` (kolejność `$Steps` zostaje). Komentarz `:319` (`Stop-CouldNotRun`): bez `-StepReason` linie to `FAIL`. Plik ma 543 linie (limit 600).
- `tools/check-netflix-dpad/steps-01-02-start-gate.ps1:59-60` -- bez zmian (teksty `no pageHello within`, `no cdpConnected within` mają wiersze 10 i 12).
- `tools/check-dpad-verdict.ps1:417-439` `$stepCases` -- nowe oczekiwania (Design Notes) i nowy przypadek; `:680-721` `record-steps` (bieg przerwany w 6: 7-17 `FAIL`; bieg z limitem: 12-17 `COULD-NOT-RUN limit`); `:722-737` `record-steps-could-not-run` (lock) bez zmian. Opis `:24-29` zaktualizuj. Importuje moduł (`:68`), więc `Get-StopReason` i `Write-UnfinishedSteps` są dostępne funkcjom wyjętym z AST (`:189`).
- `tools/check-audio-tiles.ps1:446-459` `Get-AudioStepReason` -- usuń. `:461-472` `Get-PassStepResult` -- dodaj `[switch]$NetflixRequested`, `[switch]$MoonlightRequested`; bez `-Done` zwróć `$null`; strona z tekstem: strona na żądanie → `NOT-APPLICABLE`, `''`; inna → `Get-StopReason`; wynik najgorszy stron, powód: pierwszy niepusty wśród stron z tym wynikiem (Netflix przed Moonlight). `:1722-1726` (wywołanie) -- dodaj `-NetflixRequested:$NetflixStandIn -MoonlightRequested:$MoonlightStandIn`; zapisz wynik tylko gdy nie `$null`. Komentarz `:1722` i opis `:69-72` zaktualizuj.
- `tools/check-audio-tiles.ps1:474-509` `Write-RunSteps` -- gałąź `else` (`:497`) usuń: krok bez wyniku nie ma wpisu; powód z `Results` także dla `COULD-NOT-RUN` (już tak, `:493`); pusty `-Ledger` → lokalny; 10 linii jak w dpad (`Write-UnfinishedSteps -Steps @('<id>') -Ledger $Ledger -Reason $Reason`). Komentarz `:475-478` zaktualizuj. Nie zmieniaj wywołań `Write-RunSteps` (`:935-975`, `:1772`).
- `tools/check-audio-tiles.ps1:721-809` self-test (`Assert-PassStep`, `Get-RunStepLines`, `Assert-StepLines`) -- nowe oczekiwania i przypadki (Design Notes). `Assert-PassStep` z `$Got = $null` daje tekst `''`.
- `tools/check-smoke.ps1:739-749` `Get-SmokeStepReason` -- usuń. `:751-771` `Add-SmokeStepRecord` -- rekord `notApplicable`/`skipped` bierze `Result`/`Reason` z `Get-StopReason -Text $Reason`; `fail` → `FAIL`; `pass` → `PASS`; ranga jak w Always; powód zapisz, gdy ranga rośnie (przy równej zostaje powód pierwszego rekordu); zły status rzuca jak dziś. `:773-803` `Write-RunSteps` -- `else` (`:795`) usuń jak w audio; powód z `Reasons` dla `NOT-APPLICABLE` i `COULD-NOT-RUN` (`:793`); 6 linii jak w dpad. Opisy `:75-79`, `:145-146`, `:191`, `:774-777` zaktualizuj.
- `tools/check-smoke.ps1:898-970` self-test -- nowe oczekiwania i przypadki; pętla `step reason:` (`:960-970`) woła `Get-StopReason` i porównuje `Result` i `Reason`.
- Wzory: `Get-StepLineProblems -Lines -Steps` liczy linie; idiom `6>&1` odczytu linii; `Write-CaseResult -Ledger` (nowa nazwa przypadku musi być nowa).

## Tasks & Acceptance

**Execution:**
- [x] `tools/check-netflix-dpad/verdict.ps1` -- `Get-DpadStepResults` z `Get-StopReason` i bez wyniku dla kroków niedokończonych, jak w Code Map -- kopia reguły znika (DW-452), porażka produktu daje `FAIL` (DW-450).
- [x] `tools/check-netflix-dpad.ps1` -- `Write-DpadSteps`: 20 linii z `Write-UnfinishedSteps` dla kroku bez wyniku; komentarz `Stop-CouldNotRun` -- wspólny zapis kroków bez wyniku.
- [x] `tools/check-dpad-verdict.ps1` -- oczekiwania `steps:` i `record-steps` z Design Notes, nowy przypadek `steps: no pageHello in step 1`, opis skryptu -- verify (1).
- [x] `tools/check-audio-tiles.ps1` -- usuń `Get-AudioStepReason`; `Get-PassStepResult` i `Write-RunSteps` jak w Code Map; wywołanie `:1724` z przełącznikami żądania -- kopia reguły znika.
- [x] `tools/check-audio-tiles.ps1` (self-test) -- oczekiwania i nowe przypadki z Design Notes -- verify (1).
- [x] `tools/check-smoke.ps1` -- usuń `Get-SmokeStepReason`; `Add-SmokeStepRecord` i `Write-RunSteps` jak w Code Map -- kopia reguły znika.
- [x] `tools/check-smoke.ps1` (self-test) -- oczekiwania i nowe przypadki z Design Notes -- verify (1).
- [x] Mutacje z Manual checks przed commitem; cofnięte -- nowe przypadki są czerwone na starej logice.
- [x] Plan -- `## Implementation Notes`: każda komenda z `## Verification` z kodem wyjścia, commitem i ścieżką logu; nazwa każdego czerwonego testu; wynik `git grep` z verify (2) -- dowód builda.

**Acceptance Criteria:**
- Given gałąź, when biegną `tools/check-dpad-verdict.ps1`, `tools/check-audio-tiles.ps1 -SelfTest` i `tools/check-smoke.ps1 -SelfTest` w PowerShell 5.1 i 7, then każdy kończy się kodem 0, każdy przypadek z Design Notes ma `CASE PASS`, a lista nazw `CASE` bazy (`a6053c69`) jest podzbiorem listy gałęzi.
- Given gałąź, when `git grep -nE "Get-AudioStepReason|Get-SmokeStepReason|StartsWith\('(the Netflix limit screen is showing|no Netflix session|no profiles|there is no Netflix profile|foreground.lock still held|a browser already holds|the stream host)" -- tools/check-netflix-dpad.ps1 tools/check-netflix-dpad tools/check-audio-tiles.ps1 tools/check-smoke.ps1`, then wynik jest pusty (verify (2); plan wymienia zmienione miejsca).
- Given gałąź, when biegnie `tools/check-checks-module.ps1 -NoDesktop` w 5.1 i 7 oraz `tools/test-coverage-map.ps1` w bramce, then są zielone (m.in. `audio-tiles-wiring`, `audio-tiles-wiring-rule`, strażnik kroków).
- Given gałąź, when biegnie `tools/run-gates.ps1`, then ostatnia linia to `GATE PASS`, `DOTNET` ma 0 czerwonych, `MAP` ma `gap=0` i `covered` ≥ 33.
- Given `git diff --stat a6053c69 -- tools`, then zmienione są tylko `check-netflix-dpad/verdict.ps1`, `check-netflix-dpad.ps1`, `check-dpad-verdict.ps1`, `check-audio-tiles.ps1`, `check-smoke.ps1`.

## Implementation Notes

Etap dev, ALDER (`COMPUTERNAME` ALDER), 2026-12-12. Baza `a6053c69` (`git merge-base --is-ancestor` exit 0). Commity: `a86ea4fe` (kod i self-testy), `f144cf4d` (poprawki po przeglądzie i wpis Review Triage Log). Logi w `%TEMP%\mediastation-briefs\` (nazwy `6.2-dev-*`).

**Zmiany:**
- `tools/check-netflix-dpad/verdict.ps1` -- `Get-DpadStepResults`: kopia reguły `:164-166` usunięta; krok zatrzymania bierze `Result`/`Reason` z `Get-StopReason`; krok bez wyniku (`-CouldNotRun`, numerowany bez wejścia) nie ma klucza w słowniku.
- `tools/check-netflix-dpad.ps1` -- `Write-DpadSteps`: 20 linii `if ($r.ContainsKey) { Write-StepResult } else { Write-UnfinishedSteps }`; powód = `Facts.Reason` (z `-CouldNotRun`) albo `(Get-StopReason -Text NotApplicable).Reason`; lokalny `HashSet`, gdy `-Ledger` jest `$null`; opis nagłówka i komentarz `Stop-CouldNotRun` zaktualizowane.
- `tools/check-audio-tiles.ps1` -- `Get-AudioStepReason` usunięta; `Get-PassStepResult` z `-NetflixRequested`/`-MoonlightRequested`, wynik najgorszy stron przez `Get-StopReason`, `$null` bez `-Done`; `Write-RunSteps` bez gałęzi `else`, 10 linii z `Write-UnfinishedSteps`; wywołanie w biegu z przełącznikami żądania, wynik zapisany tylko gdy nie `$null`.
- `tools/check-smoke.ps1` -- `Get-SmokeStepReason` usunięta; `Add-SmokeStepRecord` (ranga FAIL > COULD-NOT-RUN > NOT-APPLICABLE > PASS, powód pierwszego rekordu o danej randze); `Write-RunSteps` jak w audio, 6 linii.
- `tools/check-dpad-verdict.ps1`, audio `-SelfTest`, smoke `-SelfTest` -- nowe oczekiwania z Design Notes i nowe przypadki: `steps: no pageHello in step 1`; `pass step: no pageHello on the Netflix side`, `no Moonlight client`, `a requested stand-in beside the host text`, `a stand-in text that the call did not request`, `the run passes the stand-in switches of the call` (AST, z przeglądu), `steps: could not run, no reason` (audio, smoke); `steps: a stop text with no row` (smoke). Nazwy `CASE` bazy są podzbiorem nazw gałęzi (dpad 107 -> 108, audio 140 -> 146, smoke 59 -> 61).
- Plik moduł, `check-checks-module.ps1`, `run-gates.ps1`, mapa, `steps-01-02-start-gate.ps1`, wywołania `Stop-CouldNotRun` -- bez zmian. `git diff --stat a6053c69 -- tools`: tylko pięć plików z kryterium 5.

**Decyzje (2026-12-12 (auto)):** kolejność etapu: kod, komendy `## Verification` (poza bramką), przegląd, poprawki, bramka raz na końcu (na `f144cf4d`), żeby nie biegła dwa razy. `dotnet test --filter "Category!=Desktop"` biegnie w bramce (`DOTNET passed=6417 failed=0`), osobnego biegu nie było; kod .NET nie zmienił się. Czerwonych testów nie było. Żadnego wpisu DW-NEW (brak `deferred` medium/high). Żywe checki: `not-applicable`, powód `live checks off` / `verification stage off`.

**Komendy i wyniki (kod wyjścia, commit):**
- dpad-verdict, PowerShell 7: exit 0, `a86ea4fe`, log `6.2-dev-dpad-pwsh.log` (108 `CASE PASS`). PowerShell 5.1: exit 0, `a86ea4fe`, `6.2-dev-dpad-ps51.log`.
- `check-audio-tiles.ps1 -SelfTest`, 7: exit 0, `self-test OK`, `a86ea4fe`, `6.2-dev-audio-pwsh.log`; po poprawkach (`f144cf4d`) 7 i 5.1: exit 0, `6.2-dev-audio-pwsh2.log`, `6.2-dev-audio-ps51-2.log`. 5.1 na `a86ea4fe`: exit 0, `6.2-dev-audio-ps51.log`.
- `check-smoke.ps1 -SelfTest`, 7 i 5.1: exit 0, `All self-test cases passed.`, `a86ea4fe`, `6.2-dev-smoke-pwsh.log`, `6.2-dev-smoke-ps51.log` (kod smoke nie zmienił się po `a86ea4fe`).
- Baza `a6053c69` w `git worktree` w `%TEMP%` (usunięty): trzy biegi 7, exit 0 (`6.2-dev-base-dpad.log`, `-audio.log`, `-smoke.log`); porównanie nazw `CASE`: brakujących 0.
- `check-checks-module.ps1 -NoDesktop`, 7 i 5.1: exit 0, 227 `CASE PASS` w każdym, `audio-tiles-wiring` i `audio-tiles-wiring-rule` `CASE PASS` (`6.2-dev-ccm-pwsh.log`, `6.2-dev-ccm-ps51.log`, `a86ea4fe`).
- `git grep` z kryterium 2: pusty wynik (exit 1) na `a86ea4fe`; zmienione miejsca: `Get-AudioStepReason`, `Get-SmokeStepReason`, blok `$code` w `verdict.ps1` -- wszystkie usunięte.
- Mutacje (log `6.2-dev-mutations.log`, po każdej `git checkout --` i `git status --short -- tools` pusty): (1) krok zatrzymania znów `NOT-APPLICABLE` w `Get-DpadStepResults` -> `CASE FAIL steps: no pageHello in step 1` (i cztery inne); (2) strona z tekstem znów `NOT-APPLICABLE` w `Get-PassStepResult` -> `CASE FAIL pass step: no pageHello on the Netflix side`; (3) rekord `notApplicable` znów `NOT-APPLICABLE` -> `CASE FAIL steps: a stop text with no row`; (4) krok bez wyniku z powodem `busy` zamiast `FAIL` -> `CASE FAIL steps: could not run, no reason`; (5, z przeglądu) usunięty `-NetflixRequested:$NetflixStandIn` -> `CASE FAIL pass step: the run passes the stand-in switches of the call`; cofnięta ręcznie (diff `+16/-0`).
- `tools/run-gates.ps1 -Ref 6.2` (tło, limit 60 min), commit `f144cf4d`, log `6.2-dev-gate-1.log`, exit 0: `GATE PASS`; `DOTNET passed=6417 failed=0 skipped=0 desktopExcluded=110`; `RUNNER selftest passed=5156 failed=0`, `check passed=1470 failed=0 skipped=16`; `MAP covered=33 live-only=252 gap=0`; `CHECKS runs=14 failed=0`.

**Matrix Test Audit:** każdy wiersz matrycy I/O ma przypadek, który biegł i przeszedł: dpad (`no pageHello in step 1`, `the limit screen in step 12`, `no session in step 1`, `another not applicable stop`, `run aborted in step 4`, `could not run, lock` i `no reason`); audio (`pass step: ...`, `steps: could not run, no reason`, `run aborted in K`); smoke (`one error code not applicable`, `the limit screen in the second live run`, `steps: could not run, no reason`).

## Plan Change Log

## Review Triage Log

### 2026-12-12 — Review pass
- verdicts: 23 findings — high 0, medium 2, low 15, false 6, maybe-false 0
- lenses: blind-hunter (10), edge-case-hunter (5), verification-gap (1 gap + 2 other), intent-alignment (5 rozbieżności powierzchni)
- findings:
  - `[false]` `[reject]` Blind 1: `Write-DpadSteps` może rzucić dla powodu `no-hardware:<kind>` — `Get-StepFieldProblems` (`tools/MediaStation.Checks.psm1:1616`) przyjmuje `no-hardware:<kind>` także dla `COULD-NOT-RUN`; dpad nie ma takiego tekstu zatrzymania.
  - `[false]` `[reject]` Blind 2: audio i `Write-RunSteps` drukują różne linie dla tego samego tekstu — oba kończą w `Write-StepResult`/`Write-UnfinishedSteps` z tą samą walidacją pól.
  - `[low]` `[reject]` Blind 3: linia `STEP` `FAIL` obok `VERDICT not applicable` — decyzja planu (Design Notes 5, AD-22: kod wyjścia jest dla człowieka); intent: `VERDICT` zostaje; poprawka byłaby zmianą kodu wyjścia.
  - `[low]` `[reject]` Blind 4: rekord `skipped` z nieznanym tekstem daje `FAIL` — `Complete-SmokeStep` nigdzie nie dostaje `-Status skipped`; `FAIL` dla tekstu bez wiersza to reguła 6.1 (Design Notes 4).
  - `[low]` `[patch]` Blind 5: nagłówek `check-netflix-dpad.ps1` (`Steps (AD-22)`) opisuje stare reguły — poprawiony opis (NOT-APPLICABLE/COULD-NOT-RUN/FAIL z `Get-StopReason` i `Write-UnfinishedSteps`). Nazwa przypadku `no browser has no reason` zostaje (plan: nazw nie zmieniamy); komentarz `Get-PassStepResult` i nagłówek smoke są już nowe.
  - `[low]` `[reject]` Blind 6: 10/6/20 długich linii `if ContainsKey ... else Write-UnfinishedSteps` — strażnik L0 (`tools/test-coverage-map.ps1:1124-1129`) wymaga stałych `Write-StepResult -Id '<krok>'` (Design Notes 1); pętla zepsułaby strażnika.
  - `[low]` `[reject]` Blind 7: `Write-UnfinishedSteps` po jednym kroku — decyzja planu (Design Notes 1: kolejność `$Steps`); `-InProgress` nie jest potrzebny, bo krok w toku ma wynik.
  - `[false]` `[reject]` Blind 8: brak migracji innych checków i mapy — Never planu (moduł, mapa, inne checki to 6.1/6.3/6.22/6.9); zmiana nie dotyka ich.
  - `[false]` `[reject]` Blind 9: `$rank[...]` lub `.Reason` pusty w trybie strict — `Get-StopReason` zwraca tylko `FAIL`/`COULD-NOT-RUN`/`NOT-APPLICABLE` i `Reason` jest zawsze napisem (moduł `:1697-1699`).
  - `[low]` `[reject]` Blind 10: brak przypadków dla lokalnego `-Ledger` i równej rangi w smoke — wywołania produkcyjne zawsze dają `$stepLedger`; równa ranga zachowuje powód pierwszego rekordu i nic nie zależy od drugiego; poprawka to testy bez błędu do znalezienia.
  - `[low]` `[reject]` Edge 11: tekst bez wiersza (`Moonlight.exe not found`, `msedge.exe not found`) daje `FAIL` obok `VERDICT not applicable` — Design Notes 4 i 5; powody dla tych tekstów to praca 6.22 (Open w handoffie planu).
  - `[low]` `[reject]` Edge 12: pass z tonem zatrzymany jako not applicable — części zaczęte, nieskończone, dają `FAIL`, a `VERDICT could not run` — wiersz matrycy „część nieskończona” (`Write-RunSteps` daje `FAIL` dla kroku zaczętego) i Design Notes 2; powód dla tego tekstu to 6.22.
  - `[low]` `[reject]` Edge 13: `Write-UnfinishedSteps` pomija krok już w księdze zamiast rzucić — każdy z trzech zapisów woła go raz na krok i nie drukuje wcześniej tego samego kroku; podwójne wywołanie zapisu kończy bieg (`exit`), więc nic się nie dubluje.
  - `[false]` `[reject]` Edge 14: kroki po `NOT-APPLICABLE no-hardware` drukują `COULD-NOT-RUN no-hardware` — dpad nie ma tekstu zatrzymania, którego wiersz daje `no-hardware:<kind>`; w audio taki tekst idzie przez `Get-PassStepResult`, który daje jeden wynik na część.
  - `[low]` `[reject]` Edge 15: pusty `-Reason` rekordu smoke daje `FAIL` — reguła 6.1 (tekst bez wiersza to `FAIL`); każde wywołanie `Complete-SmokeStep -Status notApplicable` dostaje tekst.
  - `[medium]` `[patch]` Gap 16: wywołanie `Get-PassStepResult` w biegu (`-NetflixRequested:$NetflixStandIn -MoonlightRequested:$MoonlightStandIn`) nie ma testu — usunięcie przełącznika dałoby `FAIL` na wszystkich częściach biegu na zastępniku, a self-testy by to przepuściły. Poprawka: przypadek `pass step: the run passes the stand-in switches of the call` czyta AST skryptu; mutacja 5 (usunięty `-NetflixRequested:$NetflixStandIn`) daje `CASE FAIL`.
  - `[low]` `[reject]` Gap 17 (Other 1): kroki `FAIL` obok `VERDICT not applicable` dla `Moonlight.exe not found` — jak Edge 11.
  - `[low]` `[reject]` Gap 18 (Other 2): `NOT-APPLICABLE` bez powodu (zastępnik na żądanie, kroki częściowe dpad) rzuci, gdy `$script:StepReasonRequired` zostanie włączone — to praca 6.22 (plan: „Linie bez powodu, które zostają”; 6.22 dodaje `not-selected` i włącza tryb).
  - `[medium]` `[patch]` Intent 19: pętla biegu audio z `-NetflixRequested:$NetflixStandIn` zmieniona, ale żaden self-test jej nie uruchamia — ta sama przyczyna co Gap 16; naprawia ten sam przypadek AST.
  - `[low]` `[reject]` Intent 20: smoke nie ma producenta tekstów `pageHello`/`cdpConnected`/`no cards` — to teksty dpad i audio; reguła tabeli jest w module i testowana w 6.1; smoke ma przypadki `a stop text with no row` i `msedge.exe not found`.
  - `[low]` `[reject]` Intent 21: brak przypadku `no cdpConnected within` — wiersz tabeli ma ten sam wynik i ścieżkę co `no pageHello within` (przypadek `no pageHello in step 1`); osobny przypadek nic nie sprawdza.
  - `[low]` `[reject]` Intent 22: realne teksty `Stop-NotApplicable` dpad poza tabelą dają `FAIL` przy `VERDICT not applicable`, a testy czytają tylko linie `STEP` — Design Notes 4-5; intent każe zostawić `VERDICT`.
  - `[false]` `[reject]` Intent 23: zakres szerszy niż trzy nazwane teksty — intent: „Każdy z trzech checków bierze wynik i powód tekstu z `Get-StopReason`”; tekst bez wiersza to `FAIL` (decyzja 6.1).
- patches applied: Blind 5 (nagłówek dpad, commit z tym wpisem); Gap 16 + Intent 19 (przypadek AST w `check-audio-tiles.ps1 -SelfTest`; mutacja 5 czerwona, cofnięta).

## Design Notes

**Decyzje (2026-12-12 (auto), etap planu, ALDER):**
1. Krok bez wyniku drukuje `Write-UnfinishedSteps -Steps @('<id>')` w miejscu swojej linii, a nie jedno wywołanie na końcu: kolejność `$Steps` i stałe `Write-StepResult -Id '<id>'` zostają (asercje kolejności, strażnik L0). `-InProgress` nie jest potrzebny: krok w toku ma już wynik (`FAIL` z problemu, z `Get-StopReason` albo z „zaczęty, nieskończony”).
2. Krok, w którym bieg się zatrzymał z tekstem, ma `Result`/`Reason` z `Get-StopReason` (np. `COULD-NOT-RUN limit`, nie `FAIL`): zasób to nie porażka produktu. Kroki po nim dostają powód tego tekstu przez `Write-UnfinishedSteps` (pusty → `FAIL`, AD-22 „albo FAIL”).
3. Zastępnik, o który poprosiło wywołanie, nie jest tekstem zatrzymania: audio rozpoznaje go po przełączniku, nie po tekście `stand-in requested`. Linia zostaje `NOT-APPLICABLE` bez powodu; `not-selected` daje 6.22.
4. Tekst bez wiersza daje `FAIL` (decyzja 6.1): także `Moonlight.exe not found`, `no moonlight entry in the real apps.json and no -MoonlightHost`, `msedge.exe not found, ...`, `the gate has N tile, ...`. To fakty o maszynie albo koncie; ich powód (np. `no-hardware:moonlight-client`, `no-hardware:edge`, `no-profile`) to praca 6.22 (Open w handoffie). Mapa uruchamia `check-audio-tiles.ps1` bez `-MoonlightStandIn`, więc maszyna bez klienta Moonlight da `FAIL` w żywym biegu (kierunek bezpieczny, AD-22).
5. Kod wyjścia i `VERDICT` bez zmian: linia `STEP` może teraz mówić `FAIL`, gdy `VERDICT` mówi „not applicable” (AD-22: kod wyjścia jest dla człowieka).

**Tabela „tekst → wynik i powód” (stare → nowe):**

| Check | Źródło | Tekst | Stare | Nowe |
|---|---|---|---|---|
| dpad | `helpers.ps1:205,229,242,508`, `steps-12-13:273`, `steps-16-17:41` | `the Netflix limit screen is showing` | `NOT-APPLICABLE limit` | `COULD-NOT-RUN limit` |
| dpad | `helpers.ps1:206,230,243` | `no Netflix session ...` | `NOT-APPLICABLE no-session` | `COULD-NOT-RUN no-session` |
| dpad | `steps-01-02:59-60`, `steps-16-17:118-119`, `helpers.ps1:220,248` | `no pageHello/cdpConnected within`, `restart: ...`, `no cards within`, `no gate and no cards within` | `NOT-APPLICABLE` | `FAIL` |
| dpad | `helpers.ps1:209`, `steps-01-02:98`, `steps-03-07:95,111`, `steps-11:194,298,300,465` | teksty bez wiersza | `NOT-APPLICABLE` | `FAIL` |
| dpad | catch (`:457-459`), bez tekstu | kroki bez wejścia | `COULD-NOT-RUN` | `FAIL` |
| dpad | `Stop-CouldNotRun` bez `-StepReason` (12) | wszystkie kroki | `COULD-NOT-RUN` | `FAIL` |
| audio | strona Netflix (`:1462`, pass `:1552-1576`, helpers) | limit / sesja / `no profiles\netflix to copy` | `NOT-APPLICABLE <powód>` | `COULD-NOT-RUN <powód>` |
| audio | strona Netflix | `no pageHello ...`, `the video does not play ...`, `no progress-card ...`, inne bez wiersza | `NOT-APPLICABLE` (powód hosta albo pusty) | `FAIL` |
| audio | strona Moonlight (`:1456-1458`) | `the stream host does not answer on port` / `Moonlight.exe not found`, `no moonlight entry ...` | `NOT-APPLICABLE no-hardware:moonlight-host` / `NOT-APPLICABLE` | bez zmian / `FAIL` |
| audio, smoke | `Write-RunSteps -Reason ''` | kroki bez wyniku | `COULD-NOT-RUN` | `FAIL` |
| smoke | `Get-CheckBlocker`, `Get-LiveBlocker`, `Test-LiveRun` | lock / port / przeglądarka / brak profilu / limit / sesja | `NOT-APPLICABLE <powód>` | `COULD-NOT-RUN <powód>` |
| smoke | `Test-ErrorCode` `:550`, `:1106-1108` | `msedge.exe not found ...`, `the browser of the check did not start: ...`, `the setup of the case failed: ...` | `NOT-APPLICABLE` | `FAIL` |

**Oczekiwania self-testów** (nazwy istniejące zostają):
- `check-dpad-verdict` `steps:` -- `run aborted in step 4`: 5-17 `FAIL`; `run aborted in setup`: 1-17 `FAIL`; `the limit screen in step 12`: 12-17 `COULD-NOT-RUN limit`; `no session in step 1`: 1-17 `COULD-NOT-RUN no-session`; `another not applicable stop`: 3-17 `FAIL`; `a problem before a limit in the same step`: 12 `FAIL`, 13-17 `COULD-NOT-RUN limit`; `could not run, no reason`: wszystkie `FAIL`. Nowy: `steps: no pageHello in step 1` (`Entered @('1')`, `StoppedIn '1'`, `NotApplicable 'no pageHello within 30s: the page state is unreadable'`): 1-17 `FAIL`, reszta `PASS`. `record-steps`: przerwany w 6 → 7-17 `FAIL`; limit → 12-17 `COULD-NOT-RUN limit`.
- `check-audio-tiles` -- `pass step: the Netflix limit screen` `COULD-NOT-RUN limit`; `no Netflix session` `COULD-NOT-RUN no-session`; `no Netflix profile` `COULD-NOT-RUN no-profile`; `stand-ins requested` (z `-NetflixRequested -MoonlightRequested`) `NOT-APPLICABLE`; `a Netflix reason without a code` `FAIL`; `the Netflix code comes first` `COULD-NOT-RUN limit`; `never completed` brak wyniku (`''`); `steps: run aborted in K`: D, T `FAIL`; `steps: the install could not run`: kroki pass `FAIL`, `install` `COULD-NOT-RUN` (z `Results`). Nowe: `pass step: no pageHello on the Netflix side` (`-Netflix 'no pageHello within 30s: ...' -Moonlight $hostText`) `FAIL`; `pass step: no Moonlight client` (`-Moonlight 'Moonlight.exe not found'`) `FAIL`; `pass step: a requested stand-in beside the host text` (`-Netflix 'stand-in requested' -NetflixRequested -Moonlight $hostText`) `NOT-APPLICABLE no-hardware:moonlight-host`; `pass step: a stand-in text that the call did not request` (tekst bez przełącznika) `FAIL`; `steps: could not run, no reason` (`-NotApplicable $crashSteps -Why ''`): pass i `install`, `isolation` `FAIL`, K, D, T `NOT-APPLICABLE`.
- `check-smoke` -- `one error code not applicable`: 3 `FAIL`; `the error codes blocked by a busy port`: 3 `COULD-NOT-RUN busy`; `the live steps blocked (no Netflix profile)`: 4, 5 `COULD-NOT-RUN no-profile`; `the limit screen in the second live run`: 5 `COULD-NOT-RUN limit`; `run aborted in step 4`: 5 `FAIL`; `step reason: <nazwa>`: `Result`+`Reason` z `Get-StopReason` (lock/port/przeglądarka/profil/limit/sesja: `COULD-NOT-RUN <powód>`; `no browser has no reason`: `FAIL`, `''`). Nowe: `steps: a stop text with no row` (`error code 14 (profileInUse):notApplicable:the browser of the check did not start: x`) 3 `FAIL`; `steps: could not run, no reason` (`-Reason ''`) wszystkie `FAIL`.

**Linie bez powodu, które zostają (praca 6.22):** dpad kroki 2/14/15/17 (`$partial`); audio kroki trybu, który nie biegnie, strona na zastępniku na żądanie, `install` `COULD-NOT-RUN` z `Stop-CouldNotRun` bez `-StepReason` (`:1732`).

## Verification

**Commands:** (pełne wyjście każdego biegu testów do logu w `%TEMP%\mediastation-briefs\`, nazwa z briefu etapu dev; w planie ścieżka, kod wyjścia, commit, nazwa każdego czerwonego testu)
- `pwsh -NoProfile -NonInteractive -ExecutionPolicy Bypass -File tools/check-dpad-verdict.ps1` i to samo przez `& "$env:SystemRoot\System32\WindowsPowerShell\v1.0\powershell.exe"` -- expected: exit 0, `CASE PASS` dla przypadków z Design Notes, brak `CASE FAIL`.
- `pwsh ... -File tools/check-audio-tiles.ps1 -SelfTest` i 5.1 -- expected: exit 0, `self-test OK`.
- `pwsh ... -File tools/check-smoke.ps1 -SelfTest` i 5.1 -- expected: exit 0, `All self-test cases passed.` (przypadek `held foreground.lock` startuje dziecko checku na fałszywym exe i locku w `%TEMP%`; to self-test, nie żywy check).
- Te same trzy biegi (PowerShell 7) na `a6053c69` w `git worktree add` w `%TEMP%` (usunięty po biegu) -- expected: nazwy `CASE` bazy ⊂ nazwy gałęzi; nowe tylko z Design Notes.
- `pwsh ... -File tools/check-checks-module.ps1 -NoDesktop` i 5.1 -- expected: exit 0 (plik bez zmian; `audio-tiles-wiring`, `audio-tiles-wiring-rule` zielone).
- `git grep` z kryterium 2 -- expected: pusty wynik.
- `dotnet test --filter "Category!=Desktop"` -- expected: 0 czerwonych.
- `tools/run-gates.ps1` w tle, limit ≥ 45 min, czekanie na koniec w tej samej turze -- expected: `GATE PASS`, `DOTNET` 0 czerwonych, `MAP covered=33 live-only=252 gap=0` (albo `covered` ≥ 33, `gap=0`).
- `git diff --stat a6053c69e25fc021004246e98533aa6ea62dbe94 -- tools` -- expected: tylko pięć plików z kryterium 5.

**Manual checks (if no CLI):**
- Mutacja 1: w `Get-DpadStepResults` krok zatrzymania znów `NOT-APPLICABLE` bez powodu → `CASE FAIL steps: no pageHello in step 1`; cofnij.
- Mutacja 2: w `Get-PassStepResult` strona z tekstem znów `NOT-APPLICABLE` → `CASE FAIL pass step: no pageHello on the Netflix side`; cofnij.
- Mutacja 3: w `Add-SmokeStepRecord` rekord `notApplicable` znów `NOT-APPLICABLE` → `CASE FAIL steps: a stop text with no row`; cofnij.
- Mutacja 4: w `Write-RunSteps` smoke krok bez wyniku znów `COULD-NOT-RUN` z `-Reason` → `CASE FAIL steps: could not run, no reason`; cofnij.
- Zapisz w Implementation Notes każdą mutację z wynikiem i potwierdzeniem cofnięcia (`git status` czysty w `tools/`).

**Live (not-applicable: live checks off):**
- Żywy bieg `tools/check-netflix-dpad.ps1`, `tools/check-audio-tiles.ps1` i `tools/check-smoke.ps1 -Publish` z liniami `STEP` z tabeli: `not-applicable`, powód `live checks off` (także `verification stage off`).

## Auto Run Result

Etap dev `bmad-build-auto` (`6.2 full`), maszyna ALDER, 2026-12-12. Status `built`. Baza `a6053c69`; commity `a86ea4fe` (kod i self-testy) i `f144cf4d` (poprawki po przeglądzie), plus commit zamykający z planem.

**Co zrobiono:** trzy checki (dpad, audio-tiles, smoke) biorą wynik i powód tekstu zatrzymania z `Get-StopReason`, a krok bez wyniku drukują przez `Write-UnfinishedSteps`; trzy kopie reguły (`Get-AudioStepReason`, `Get-SmokeStepReason`, `:164-166` w `verdict.ps1`) usunięte (DW-452). Zatrzymanie po porażce produktu (brak `pageHello`, `cdpConnected`, kart) daje `FAIL`, nie `NOT-APPLICABLE` bez powodu (DW-450). Kod wyjścia i `VERDICT` bez zmian. Wynik kilku źródeł jednego kroku to wynik najgorszy.

**Pliki:** `tools/check-netflix-dpad/verdict.ps1`, `tools/check-netflix-dpad.ps1`, `tools/check-dpad-verdict.ps1`, `tools/check-audio-tiles.ps1`, `tools/check-smoke.ps1` (dokładnie pięć; szczegóły w `## Implementation Notes`).

**Przegląd (thorough: blind-hunter, edge-case-hunter, verification-gap, intent-alignment):** 23 uwagi -- high 0, medium 2, low 15, false 6. Poprawki: 2 wpisy (medium: przypadek AST `pass step: the run passes the stand-in switches of the call`, gdy wywołanie biegu audio traci przełączniki żądania; low: opis nagłówka `check-netflix-dpad.ps1`). Odroczone: brak (`deferred: []`, żadnego `DW-NEW-6.2-<k>`). Odrzucone z powodem w `## Review Triage Log`: m.in. `STEP FAIL` obok `VERDICT not applicable` (Design Notes 4-5), 10/6/20 stałych linii `Write-StepResult` (strażnik L0), brak powodów dla tekstów bez wiersza (praca 6.22).

**Zalecenie przeglądu kontynuacyjnego:** `false` (poprawiono jeden wpis `medium` i jeden `low`, żadnego `high`).

**Weryfikacja:** `GATE PASS` na `f144cf4d` (`DOTNET passed=6417 failed=0`, `MAP covered=33 live-only=252 gap=0`, log `%TEMP%\mediastation-briefs\6.2-dev-gate-1.log`); self-testy trzech checków w 7 i 5.1, `check-checks-module.ps1 -NoDesktop` w 7 i 5.1, porównanie z bazą, pięć mutacji, `git grep` -- wszystko w `## Implementation Notes`. Żywe checki: `not-applicable`, powód `live checks off`.

**Ryzyka resztkowe i praca 6.22 (Open):** (1) Linia `STEP` może mówić `FAIL`, gdy `VERDICT` mówi „not applicable” (Design Notes 5). (2) Teksty faktów o maszynie bez wiersza (`Moonlight.exe not found`, `no moonlight entry ...`, `msedge.exe not found`, `the gate has N tile`) dają `FAIL`; propozycje powodów dla 6.22: `no-hardware:moonlight-client`, `no-hardware:edge`, `no-profile`. (3) Linie bez powodu zostają dla 6.22: kroki częściowe dpad 2/14/15/17, kroki trybu, który nie biegnie, zastępnik na żądanie w audio, `install` `COULD-NOT-RUN` z `Stop-CouldNotRun` bez `-StepReason`; `-RequireReason` włączone przez 6.22 rzuci na nich. (4) Zamknięcie DW-450 i update DW-452 zostają przy 6.3.
