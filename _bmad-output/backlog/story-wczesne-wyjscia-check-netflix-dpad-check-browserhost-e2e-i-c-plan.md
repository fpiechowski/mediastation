---
title: 'Wczesne wyjścia check-netflix-dpad, check-browserhost-e2e i check-native-tracer drukują linie STEP'
type: bugfix
ticket: '42'
created: '2026-12-22'
status: ready-for-dev
baseline_revision: '3a52969e3f40ae99ac98534a05006a9ba992ea06'
route: full
route_source: pinned
risk: medium
review: ''
review_source: ''
lenses_ran: []
review_loop_iteration: 0
followup_review_recommended: false
context:
  - '_bmad-output/initiative-mediastation-mvp/architecture-mediastation/architecture-mediastation.md'
warnings: []
deferred: []
---

<intent-contract>

## Intent

**Traces:** REQ-01, REQ-02, REQ-03, REQ-04, REQ-05, REQ-06

**Problem:** Trzy live checki kończą bieg bez linii `STEP`: `check-netflix-dpad` przy brakującym albo niepoprawnym pliku podziału i przy złej mapie (`exit 1`), `check-browserhost-e2e` przy wyjątku przed pierwszym krokiem, `check-native-tracer` przy wyjątku na najwyższym poziomie. AD-22 ocenia to jako `could-not-run no-step-line`, a Lead ponawia bieg, choć ponowienie nie naprawi zepsutego pliku ani mapy (DW-451).

**Approach:** Każde z tych wyjść drukuje przed końcem jedną linię `STEP <id> FAIL` na każdy krok `$Steps` bez linii, przez funkcję modułu `Write-UnfinishedSteps` (bez `-Reason`, więc `FAIL`). `check-netflix-dpad` wywołuje ją jawnie przy trzech wyjściach `exit 1`; `check-browserhost-e2e` i `check-native-tracer` dostają jedną pułapkę `trap` na najwyższym poziomie, która ją wywołuje i oddaje błąd dalej (`break`). Kody wyjścia i komunikaty zostają.

## Boundaries & Constraints

**Always:**
- Kod wyjścia każdego wyjścia jest taki sam jak przed ticketem (1); tekst istniejącego komunikatu (`missing ...`, `parse errors in ...`, `map: ...`, tekst wyjątku) zostaje.
- Linie drukuje `Write-UnfinishedSteps -Steps $Steps -Ledger $stepLedger` z modułu, bez `-Reason`: wynik `FAIL` dla każdego kroku bez linii, w kolejności `$Steps`; krok, który już ma linię w `$stepLedger`, nie dostaje drugiej.
- `check-netflix-dpad.ps1` zostaje ASCII bez BOM i ma najwyżej 600 linii (sprawdzenie `split-files` w `tools/check-dpad-verdict.ps1`).
- Przypadek dziecka uruchamia check jako proces potomny tej samej edycji, z `-Manual`, z `LOCALAPPDATA` w folderze tymczasowym i ze ścieżkami tymczasowymi; dziecko kończy się przed blokadą, aplikacją, Edge i kontem (wzór: `Invoke-NoExeChild` w `tools/check-checks-module.ps1`, przypadek `no MediaStation.exe` w `tools/check-native-tracer.ps1`). Folder tymczasowy jest usuwany w `finally`.
- Pliki CRLF: edycje narzędziem PowerShell albo skryptem; po każdej edycji `git diff --stat` (AGENTS.md, „Known pitfalls”).

**Never:**
- Zmiana `tools/live-run.ps1`, `tools/live-run/*` (backlog-39), `tools/coverage-map.json` (backlog-40), `$script:StepReasons`, `$script:NotApplicableReasons`, tekstu AD-22 ani testów BrowserHost w `tests/MediaStation.Core.Tests` (backlog-44).
- Nowa lokalna funkcja albo pętla, która sama drukuje tekst `STEP ...` w tych trzech checkach.
- Wspólny szew wyniku kroku i porządek po biegu w module (backlog-47); DW-431, DW-433, DW-435, DW-440, DW-444 (poza ticketem; tylko pod `Open`, gdy builder je widzi w tym samym miejscu).
- Zmiana kodu wyjścia albo tego, co kroki sprawdzają; `-Reason` przy tych wyjściach; prawdziwy live check, aplikacja, Edge z oknem, konto Netflix.

## I/O & Edge-Case Matrix

| ID | Scenario | Input / State | Expected Output / Behavior | Error Handling |
|----|----------|--------------|---------------------------|----------------|
| REQ-01 | dpad: brak pliku podziału | kopia checku z usuniętym `check-netflix-dpad/steps-11-search.ps1`, `-Manual` | 20 linii `STEP <id> FAIL` w kolejności `$Steps`, potem `missing <path>`; exit 1 | `Get-StepLineProblems` = 0 |
| REQ-01 | dpad: plik podziału nie parsuje się | kopia z błędem składni w `steps-12-13-errors-back.ps1` | 20 × `STEP <id> FAIL`, potem `parse errors in ...`; exit 1 | jak wyżej |
| REQ-01 | dpad: złe pole `excluded` | kopia z `coverage-map.json` = jedna pozycja `check-netflix-dpad#1`, `status` `live-only`, `excluded` `bogus` | 20 × `STEP <id> FAIL`, potem `map: ... excluded must be DW-<n>`; exit 1 | jak wyżej |
| REQ-01 | dpad: brak mapy | kopia bez `coverage-map.json` | 20 × `STEP <id> FAIL`, potem `map: the map cannot be read: ...`; exit 1 | jak wyżej |
| REQ-02 | e2e: nieznana faza | `-Manual -Phases bogus` | 7 × `STEP <id> FAIL`, potem błąd `Unknown phase(s): bogus...`; exit 1 | jak wyżej |
| REQ-02 | e2e: pusta lista faz | `-Manual -Phases ','` | 7 × `STEP <id> FAIL`, błąd `No phase selected.`; exit 1 | jak wyżej |
| REQ-03 | native-tracer: wyjątek na najwyższym poziomie | `-Manual -EvidenceDir 'msnodrive:\evidence' -MediaStation <temp>\missing.exe` (Join-Path w linii `Set-CheckContext` rzuca DriveNotFound przed preflightem) | 7 × `STEP <id> FAIL`, błąd z `msnodrive`; exit 1 | jak wyżej |
| REQ-03 | native-tracer: wyjątek po części linii | wyjątek, gdy `$stepLedger` ma już linie | pułapka drukuje tylko kroki bez linii | `Write-StepResult` nie rzuca na duplikat |
| REQ-04 | wynik linii | każda linia powyżej | `FAIL` bez powodu; nigdy `NOT-APPLICABLE` ani `COULD-NOT-RUN`; lista powodów modułu bez zmian | — |
| REQ-05 | reguła AST na mutacji | tekst checku z usuniętym wywołaniem albo z lokalną pętlą `Write-Host "STEP ..."` | reguła zgłasza co najmniej jeden problem | — |

</intent-contract>

## Code Map

- `tools/MediaStation.Checks.psm1:2147-2176` -- `Write-UnfinishedSteps` (bez `-Reason` = `FAIL` dla kroków bez linii, ledger pomija wydrukowane); `:2070` `Get-StepLineProblems` do asercji. Bez zmian (nie trzeba nowej funkcji).
- `tools/check-netflix-dpad.ps1:256-258` -- `$Steps` (20 kroków), `$stepLedger`; `:376-382` pętla `$dpadFiles` z `exit 1` (brak pliku `:378`, błąd składni `:381`); `:387-388` mapa (`exit 1`). `verdict.ps1` jest wczytany dopiero w `:385`, więc przy plikach podziału nie ma `Write-DpadSteps`: wywołanie modułu jest jedyną drogą. Plik ma 557 linii (limit 600).
- `tools/check-netflix-dpad.ps1:159-165` -- `-SelfTest` uruchamia `tools/run-check-selftests.ps1` z listą skryptów; `check-dpad-verdict.ps1` jest na niej.
- `tools/check-dpad-verdict.ps1:300-337` -- przypadki `split-files-*` na kopii checku w `%TEMP%` (wzór kopii i sprzątania); `:258` `Report`; `:391-392` `New-MapText`, `New-MapItem`. Tu idą nowe przypadki dziecka dpad.
- `tools/check-browserhost-e2e.ps1:111-153` -- import modułu, `$Steps` (7), `$stepLedger`, wyjątki przed pierwszym krokiem (`:144`, `:146`, `:148`, `:149`, `:153`); `:455-614` `Invoke-SelfTest` (`Add-Case`, `$stepsCase`); `:616` `exit (Invoke-SelfTest)`. Przebieg główny (`:789-901`) ma własne try/catch i `Write-SuiteSteps` (`:884`).
- `tools/check-native-tracer.ps1:100-110` -- import, `$Steps` (7), `$stepLedger`; `:149` `Set-CheckContext ... (Join-Path $evidenceDir ...)`; `:306-448` `Invoke-SelfTest` z przypadkiem dziecka `no MediaStation.exe` (`:415-444`, wzór); `:466-482` wyjątki na najwyższym poziomie po preflighcie; `:507-798` try/catch/finally przebiegu; `:801` `Write-RunSteps`.
- `tools/check-checks-module.ps1:4015-4033` -- `Get-WiringRuleProblems` (tekst prawdziwy bez problemu, każda mutacja z problemem); `:4197-4269` reguła `runner-gate-wiring` i jej `-rule` (wzór); `:4549-4557` koniec pliku. Pomoc pliku (góra) wymienia przypadki.
- `tools/run-all-check-selftests.ps1` -- uruchamia `-SelfTest` każdego checku w 5.1 i 7; bez zmian.
- `_bmad-output/initiative-mediastation-mvp/deferred-work.md:4911-4921` -- DW-451 (`status: open`).

## Tasks & Acceptance

**Execution:**
- [ ] `tools/check-dpad-verdict.ps1` -- dodać 4 przypadki `early-exit-split-file-missing`, `early-exit-split-file-parse-error`, `early-exit-map-wrong-excluded`, `early-exit-map-missing`: kopia `check-netflix-dpad.ps1`, `MediaStation.Checks.psm1`, folderu `check-netflix-dpad/` i `coverage-map.json` do `<temp>\tools\`, jedna zmiana, dziecko tej edycji z `-Manual -LogsDir <temp>\logs -MediaStation <temp>\missing.exe`, `LOCALAPPDATA` = temp; asercje: exit 1, linie `STEP` = `STEP <id> FAIL` dla każdego `$Steps` w kolejności, `Get-StepLineProblems` = 0, jedna linia komunikatu (`missing `, `parse errors in `, `map: `) po ostatniej linii `STEP`; zaktualizować pomoc (.DESCRIPTION) -- REQ-01, REQ-04.
- [ ] `tools/check-browserhost-e2e.ps1` -- w `Invoke-SelfTest` dodać przypadki dziecka `early exit: unknown phase` (`-Phases bogus`) i `early exit: no phase selected` (`-Phases ','`), z tymi samymi asercjami (7 kroków) i tekstem błędu w wyjściu -- REQ-02, REQ-04.
- [ ] `tools/check-native-tracer.ps1` -- w `Invoke-SelfTest` dodać przypadek dziecka `early exit: a top-level exception` (`-EvidenceDir 'msnodrive:\evidence'`), te same asercje i `msnodrive` w wyjściu -- REQ-03, REQ-04.
- [ ] `_bmad-output/backlog/story-wczesne-wyjscia-check-netflix-dpad-check-browserhost-e2e-i-c-plan.md` -- uruchomić nowe przypadki na starej logice (przed zmianą trzech checków) w 5.1 i 7, zapisać w planie nazwy czerwonych `CASE FAIL` i ich szczegół (brak linii `STEP`, nie błąd składni) -- Verify ticketu.
- [ ] `tools/check-netflix-dpad.ps1` -- przy `:378`, `:381`, `:388` przed `Write-Host` komunikatu dodać `Write-UnfinishedSteps -Steps $Steps -Ledger $stepLedger` (w tej samej linii bloku, bez nowych linii poza krótkim komentarzem); zaktualizować pomoc o te wyjścia -- REQ-01, REQ-05.
- [ ] `tools/check-browserhost-e2e.ps1` -- zaraz po linii `$stepLedger = ...` dodać `trap { if (-not $SelfTest -and $null -ne $stepLedger) { Write-UnfinishedSteps -Steps $Steps -Ledger $stepLedger }; break }` z komentarzem (AD-22, DW-451); pomoc: zdanie o wyjątku przed krokiem -- REQ-02, REQ-05.
- [ ] `tools/check-native-tracer.ps1` -- ta sama pułapka zaraz po `$stepLedger = ...`; pomoc -- REQ-03, REQ-05.
- [ ] `tools/check-checks-module.ps1` -- reguła `early-exit-step-lines` i jej `early-exit-step-lines-rule` (Design Notes); pomoc pliku -- REQ-05.
- [ ] `_bmad-output/initiative-mediastation-mvp/deferred-work.md` -- DW-451: `status: done` z datą dnia zmiany i `(backlog-42)` (wzór `status: done 2026-12-12 (backlog-37)`), oraz linia `Update` z tą datą, `(auto), Dev (ticket backlog-42)`, nazwą maszyny i dowodem (commit, nazwy przypadków) -- REQ-06.
- [ ] `_bmad-output/backlog/story-wczesne-wyjscia-check-netflix-dpad-check-browserhost-e2e-i-c-plan.md` -- tabela wyjść przed i po (Design Notes, uzupełnić numery linii po zmianie) i zapis komend -- REQ-06.

**Acceptance Criteria:**
- REQ-01: WHEN `check-netflix-dpad` stops on a missing split file, a split file that does not parse, a wrong `excluded` field or a map that cannot be read, the check shall print one `STEP <id> FAIL` line for each id of `$Steps`, in its order, before its message, and exit with 1.
- REQ-02: WHEN `check-browserhost-e2e` throws before its first step, the check shall print one `STEP <id> FAIL` line for each id of `$Steps` and exit with 1 with the same error text.
- REQ-03: WHEN `check-native-tracer` throws at its top level, the check shall print one `STEP <id> FAIL` line for each id of `$Steps` that has no line yet and exit with 1 with the same error text.
- REQ-04: WHEN `Get-StepLineProblems` reads the output of each case above with the `$Steps` of the check, it shall find no problem, and no line shall be `NOT-APPLICABLE` or `COULD-NOT-RUN`; `$script:StepReasons` shall be unchanged.
- REQ-05: WHEN `check-checks-module.ps1` runs, the case `early-exit-step-lines` shall pass on the tree and the case `early-exit-step-lines-rule` shall find a problem in each mutation.
- REQ-06: WHEN the ticket ends, DW-451 shall have `status: done` with the date and `backlog-42`, and the plan shall list each exit (file, place, code) before and after.
- WHEN the new cases run on the base logic, each shall be `CASE FAIL` on its own assertion (no `STEP` line), not on a parse error.
- WHEN the self-tests and `check-checks-module.ps1 -NoDesktop` run after the change, the count of cases of each shall not be lower than on the base.

## Implementation Notes

## Plan Change Log

## Review Triage Log

## Design Notes

**Pułapka zamiast try/catch (e2e, native-tracer).** `trap` na poziomie skryptu łapie każdy wyjątek, który wychodzi poza ten poziom, także z funkcji i z `finally`, bez przenoszenia setek linii do bloku `try` (mniejszy diff; backlog-47 zmienia te same pliki). `break` oddaje błąd dalej: sprawdzone na ALDER w 5.1 i 7 -- skrypt z `trap { Write-Host 'STEP a FAIL'; break }` i rzucającym `Join-Path` daje linię, potem tekst błędu, exit 1; samo `throw` też daje exit 1. Pułapka obejmuje cały zakres skryptu, także linie przed `$Steps`, dlatego warunek `$null -ne $stepLedger`; w `-SelfTest` nie drukuje (`-not $SelfTest`). Wzór:

```powershell
# AD-22 (DW-451, backlog-42): an exception that leaves the top level still prints a STEP line for each step with none (FAIL); break keeps the error and exit code 1.
trap { if (-not $SelfTest -and $null -ne $stepLedger) { Write-UnfinishedSteps -Steps $Steps -Ledger $stepLedger }; break }
```

**dpad: jawne wywołania.** Te wyjścia to `exit 1`, nie wyjątki, więc pułapka ich nie widzi. Kolejność: linie `STEP`, potem istniejący komunikat, potem `exit 1` (jak `Stop-CouldNotRun`: linie przed werdyktem). Przykład: `if (-not (Test-Path -LiteralPath $dpadPath)) { Write-UnfinishedSteps -Steps $Steps -Ledger $stepLedger; Write-Host "missing $dpadPath"; exit 1 }`.

**Reguła `early-exit-step-lines` (check-checks-module).** (E1) W `check-netflix-dpad.ps1` każde `exit 1` poza funkcją, blokiem skryptu i blokiem `if ($SelfTest)` ma wcześniej w tym samym bloku instrukcji wywołanie `Write-UnfinishedSteps` z dokładnie `-Steps $Steps -Ledger $stepLedger`; takich `exit 1` jest co najmniej 3. (E2) `check-browserhost-e2e.ps1` i `check-native-tracer.ps1` mają dokładnie jedną pułapkę na najwyższym poziomie (`EndBlock.Traps`), jej ciało wywołuje `Write-UnfinishedSteps` z dokładnie tymi argumentami (bez `-Reason`), a ostatnia instrukcja to `break`. (E3) W tych trzech plikach żadna instrukcja poza `Invoke-SelfTest` nie wywołuje `Write-Host` z tekstem zaczynającym się od `STEP ` (lokalna kopia). Przypadek `-rule` przez `Get-WiringRuleProblems`: dla dpad mutacje (D1 wywołanie przy `missing` usunięte, D2 zastąpione pętlą `foreach ($s in $Steps) { Write-Host "STEP $s FAIL" }`, D3 dodane `-Reason 'lock'`), dla native-tracer (T1 pułapka usunięta, T2 wywołanie zastąpione pętlą `Write-Host`, T3 `break` na `continue`).

**Dlaczego przypadki dpad w `check-dpad-verdict.ps1`.** `-SelfTest` dpad to lista skryptów testowych; `check-dpad-verdict.ps1` jest na niej i ma już wzór kopii checku w `%TEMP%`, więc nowe przypadki są w self-teście dpad (REQ-01) bez nowego pliku. Plik nie był na liście briefu; nie zmienia go inny build. Moduł (`MediaStation.Checks.psm1`) i `run-all-check-selftests.ps1` zostają bez zmian.

**Wyjścia przed i po (REQ-06; numery linii z bazy `3a52969e`, dev dopisuje nowe).**

| Plik | Miejsce | Przed | Po |
|---|---|---|---|
| `tools/check-netflix-dpad.ps1` | `:378` brak pliku podziału | exit 1, bez `STEP` | exit 1, 20 × `STEP <id> FAIL` |
| `tools/check-netflix-dpad.ps1` | `:381` plik podziału nie parsuje się | exit 1, bez `STEP` | exit 1, 20 × `FAIL` |
| `tools/check-netflix-dpad.ps1` | `:388` zła albo nieczytelna mapa | exit 1, bez `STEP` | exit 1, 20 × `FAIL` |
| `tools/check-browserhost-e2e.ps1` | `:144`, `:146`, `:148`, `:149`, `:153` wyjątek przed krokiem | exit 1 (wyjątek), bez `STEP` | exit 1, 7 × `FAIL` |
| `tools/check-native-tracer.ps1` | wyjątki najwyższego poziomu (np. `:149`, `:466-482`, `:801`) | exit 1 (wyjątek), bez `STEP` | exit 1, `FAIL` dla kroków bez linii |

## Verification

Maszyna planu: ALDER (`COMPUTERNAME` ALDER, płyta `B760 Pro RS/D4`, model `B760 Pro RS/D4`). Dev zapisuje swoją maszynę, komendę, exit code i commit każdej komendy.

**Commands:**
- `powershell -NoProfile -ExecutionPolicy Bypass -File tools/check-dpad-verdict.ps1` i `pwsh -NoProfile -File tools/check-dpad-verdict.ps1` -- expected: exit 0, 4 nowe `CASE PASS early-exit-*` (na bazie: 4 × `CASE FAIL`).
- `powershell -NoProfile -ExecutionPolicy Bypass -File tools/check-browserhost-e2e.ps1 -SelfTest` i to samo w `pwsh` -- expected: exit 0, 2 nowe `CASE PASS early exit: ...`.
- `powershell -NoProfile -ExecutionPolicy Bypass -File tools/check-native-tracer.ps1 -SelfTest` i to samo w `pwsh` -- expected: exit 0, nowy przypadek `early exit: a top-level exception` PASS.
- `pwsh -NoProfile -File tools/run-all-check-selftests.ps1` -- expected: `SELFTESTS PASS`.
- `pwsh -NoProfile -File tools/check-checks-module.ps1 -NoDesktop` -- expected: exit 0, `early-exit-step-lines` i `early-exit-step-lines-rule` PASS.
- Liczba przypadków: policzyć linie `CASE ` (albo przypadki `Report`) w wyjściu każdej z komend wyżej na bazie i po zmianie -- expected: po ≥ przed.
- `pwsh -NoProfile -File tools/run-gates.ps1 -Ref backlog-42` -- raz, w tle, limit ≥ 45 min, czekać do końca w tej samej turze -- expected: `GATE PASS`; ścieżkę logu, linię `DOTNET` i nazwy czerwonych testów zapisać w planie (zasada logów briefu: pełne wyjście każdego pełnego biegu testów do `%TEMP%\mediastation-briefs\backlog-42-plan-test-<k>.log` albo ścieżka logu bramki).

**Live (not-applicable: live checks off):**
- `tools/check-netflix-dpad.ps1 -Manual` z brakującym plikiem podziału na prawdziwym drzewie pod `tools/live-run.ps1` -- not-applicable, live checks off.
- `tools/check-browserhost-e2e.ps1 -Manual -Phases bogus` pod `tools/live-run.ps1` -- skrypt biegu ocenia 7 kroków jako `fail`, nie `could-not-run no-step-line` -- not-applicable, live checks off.
- `tools/check-native-tracer.ps1 -Manual` z wyjątkiem w przebiegu pod `tools/live-run.ps1` -- not-applicable, live checks off.

## Auto Run Result

Status: ready-for-dev

Etap planu `bmad-build-auto` (route `full`, pinned) zatrzymany po planowaniu, jak każe brief. Maszyna: ALDER (`COMPUTERNAME` ALDER, płyta `B760 Pro RS/D4`), baza `3a52969e3f40ae99ac98534a05006a9ba992ea06`. Ten etap nie zmienił kodu i nie uruchomił testów; jedyna komenda poza odczytem to próba `trap`/`break` i `throw` w skrypcie tymczasowym (5.1 i 7: exit 1). Punkty żywe: not-applicable, live checks off.
