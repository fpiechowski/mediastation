---
title: 'Wczesne wyjścia check-netflix-dpad, check-browserhost-e2e i check-native-tracer drukują linie STEP'
type: bugfix
ticket: '42'
created: '2026-12-22'
status: built
baseline_revision: '3a52969e3f40ae99ac98534a05006a9ba992ea06'
route: full
route_source: pinned
risk: medium
review: thorough
review_source: pinned
lenses_ran: [blind-hunter, edge-case-hunter, verification-gap, intent-alignment]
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
- [x] `tools/check-dpad-verdict.ps1` -- dodać 4 przypadki `early-exit-split-file-missing`, `early-exit-split-file-parse-error`, `early-exit-map-wrong-excluded`, `early-exit-map-missing`: kopia `check-netflix-dpad.ps1`, `MediaStation.Checks.psm1`, folderu `check-netflix-dpad/` i `coverage-map.json` do `<temp>\tools\`, jedna zmiana, dziecko tej edycji z `-Manual -LogsDir <temp>\logs -MediaStation <temp>\missing.exe`, `LOCALAPPDATA` = temp; asercje: exit 1, linie `STEP` = `STEP <id> FAIL` dla każdego `$Steps` w kolejności, `Get-StepLineProblems` = 0, jedna linia komunikatu (`missing `, `parse errors in `, `map: `) po ostatniej linii `STEP`; zaktualizować pomoc (.DESCRIPTION) -- REQ-01, REQ-04.
- [x] `tools/check-browserhost-e2e.ps1` -- w `Invoke-SelfTest` dodać przypadki dziecka `early exit: unknown phase` (`-Phases bogus`) i `early exit: no phase selected` (`-Phases ','`), z tymi samymi asercjami (7 kroków) i tekstem błędu w wyjściu -- REQ-02, REQ-04.
- [x] `tools/check-native-tracer.ps1` -- w `Invoke-SelfTest` dodać przypadek dziecka `early exit: a top-level exception` (`-EvidenceDir 'msnodrive:\evidence'`), te same asercje i `msnodrive` w wyjściu -- REQ-03, REQ-04.
- [x] `_bmad-output/backlog/story-wczesne-wyjscia-check-netflix-dpad-check-browserhost-e2e-i-c-plan.md` -- uruchomić nowe przypadki na starej logice (przed zmianą trzech checków) w 5.1 i 7, zapisać w planie nazwy czerwonych `CASE FAIL` i ich szczegół (brak linii `STEP`, nie błąd składni) -- Verify ticketu.
- [x] `tools/check-netflix-dpad.ps1` -- przy `:378`, `:381`, `:388` przed `Write-Host` komunikatu dodać `Write-UnfinishedSteps -Steps $Steps -Ledger $stepLedger` (w tej samej linii bloku, bez nowych linii poza krótkim komentarzem); zaktualizować pomoc o te wyjścia -- REQ-01, REQ-05.
- [x] `tools/check-browserhost-e2e.ps1` -- zaraz po linii `$stepLedger = ...` dodać `trap { if (-not $SelfTest -and $null -ne $stepLedger) { Write-UnfinishedSteps -Steps $Steps -Ledger $stepLedger }; break }` z komentarzem (AD-22, DW-451); pomoc: zdanie o wyjątku przed krokiem -- REQ-02, REQ-05.
- [x] `tools/check-native-tracer.ps1` -- ta sama pułapka zaraz po `$stepLedger = ...`; pomoc -- REQ-03, REQ-05.
- [x] `tools/check-checks-module.ps1` -- reguła `early-exit-step-lines` i jej `early-exit-step-lines-rule` (Design Notes); pomoc pliku -- REQ-05.
- [x] `_bmad-output/initiative-mediastation-mvp/deferred-work.md` -- DW-451: `status: done` z datą dnia zmiany i `(backlog-42)` (wzór `status: done 2026-12-12 (backlog-37)`), oraz linia `Update` z tą datą, `(auto), Dev (ticket backlog-42)`, nazwą maszyny i dowodem (commit, nazwy przypadków) -- REQ-06.
- [x] `_bmad-output/backlog/story-wczesne-wyjscia-check-netflix-dpad-check-browserhost-e2e-i-c-plan.md` -- tabela wyjść przed i po (Design Notes, uzupełnić numery linii po zmianie) i zapis komend -- REQ-06.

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

Maszyna: ALDER (`COMPUTERNAME` ALDER, płyta `B760 Pro RS/D4`, model `B760 Pro RS/D4`). Baza `3a52969e3f40ae99ac98534a05006a9ba992ea06`; commit kodu `c85447b2`.

- Decyzja (auto) 2026-12-22 (Ticket Lead, brief): `tools/check-dpad-verdict.ps1` jest w zakresie tego ticketu (część `-SelfTest` dpad, żaden inny build go nie zmienia); tu idą 4 przypadki dziecka dpad.
- Zmienione pliki: `tools/check-netflix-dpad.ps1` (3 wywołania `Write-UnfinishedSteps -Steps $Steps -Ledger $stepLedger` przed `exit 1`, 1 komentarz, pomoc; 557 linii, limit 600), `tools/check-browserhost-e2e.ps1` i `tools/check-native-tracer.ps1` (jedna pułapka `trap` zaraz po `$stepLedger = ...`, przypadki dziecka w `Invoke-SelfTest`, pomoc), `tools/check-dpad-verdict.ps1` (4 przypadki `early-exit-*`, pomoc), `tools/check-checks-module.ps1` (`Get-UnfinishedCallArgs`, `Get-EarlyExitStepLineProblems`, przypadki `early-exit-step-lines` i `early-exit-step-lines-rule`, pomoc), `_bmad-output/initiative-mediastation-mvp/deferred-work.md` (DW-451 `status: done 2026-12-22 (backlog-42)` i linia `Update`). Moduł, `run-all-check-selftests.ps1`, `tools/live-run*`, `tools/coverage-map.json`, `$script:StepReasons` i AD-22 bez zmian.
- Poprawka w trakcie: `@($Ast.EndBlock.Traps)` daje `@($null)` (Count 1), gdy pułapki nie ma, i reguła rzucała na mutacji T1; teraz `| Where-Object { $null -ne $_ }`.
- Poprawka w tekście pomocy `check-native-tracer.ps1`: stare zdanie mówiło o siedmiu `STEP FAIL` przy braku `MediaStation.exe`; linie to `STEP COULD-NOT-RUN no-build` (przypadek `steps: no MediaStation.exe`). Zmienione przy okazji, bo ten sam akapit opisuje nowy przypadek.
- Poza ticketem, widziane w tym samym miejscu (pod `Open`): DW-431 (wyjątek poza `try` w dpad nadal bez linii `STEP`: pułapki tam nie dodano, zakres to trzy wyjścia `exit 1`).
- Bramka (`tools/run-gates.ps1 -Ref backlog-42`) NIE jest uruchomiona do końca: bieg czekał na mutex `Local\MediaStation.Gate` (trzymany przez gate innego builda) od 09:34 do 11:15, po czym Ticket Lead go zatrzymał rozkazem GATE HOLD (Program Lead przez Backlog Leada, 2026-12-22 11:33). Wynik: brak, nic nie zostało uruchomione (`GATE exit -1`, log `%TEMP%\mediastation-briefs\b42\gate.log`: tylko `waiting for Local\MediaStation.Gate`). Zostaje do wykonania: jeden bieg bramki po "gates frei" od Ticket Leada.

## Plan Change Log

## Review Triage Log

### 2026-12-22 — Review pass
- verdicts: 23 findings — high 0, medium 0, low 13, false 10, maybe-false 0
- findings:
  - Blind Hunter
  - `[false]` `[reject]` `$stepLedger` of `check-netflix-dpad.ps1` is not visible in the diff, so the new calls may get `$null` — `$stepLedger` is created at `tools/check-netflix-dpad.ps1:258`, before the exits at `:379`, `:382` and `:389`; the four dpad cases print 20 lines.
  - `[low]` `[reject]` The trap sits after `Test-UnderRunner`, so an exception before it prints no `STEP` line, and the help says "leaves the top level" — `$Steps` is defined only just before the gate, so no line can be printed earlier; the help names "before a step"; the fix would be a wording change with no reader harm.
  - `[false]` `[reject]` A late exception could print `STEP` lines after the `VERDICT` line — `Write-RunSteps` and `Write-SuiteSteps` print every step in one call, and `Stop-CouldNotRun` prints the steps before `VERDICT`; after that call the ledger is full, so the trap prints nothing.
  - `[low]` `[reject]` The e2e help names "a missing sample driver" and no case runs it — the path uses the same trap as the two cases that run; the help names a trigger, not a tested case.
  - `[low]` `[reject]` The tracer case depends on `Join-Path` on a missing drive and checks the error text only with `Contains('msnodrive')` — the dependence is recorded in the plan (`:149`); an order check on error text would be flaky, because the error record goes to stderr and the STEP lines to stdout.
  - `[false]` `[reject]` The dpad block uses `0..($out.Count - 1)`, script-scope variables, `$env:TEMP` and copies a folder for each case — an empty `$out` makes `$out[0]` and `$out[-1]` give `$null`, so the case fails on its own assertion; no later code of the file reads `$k`, `$i`, `$out`, `$code`, `$tools` or `$ok`; four small copies cost seconds.
  - `[low]` `[reject]` The AST rules check only `exit 1`, only `Write-Host "STEP ..."`, and not the `-not $SelfTest` guard — a different shape of exit or of local copy is not in this tree; a new shape would need a new rule, more than a direct correction.
  - `[low]` `[reject]` The mutations of `early-exit-step-lines-rule` do not remove the call before the parse-error exit, do not use a wrong `-Ledger`, do not remove the guard and do not add a local copy — the rule runs on every site, the mutations pin each kind of change in the rule; more mutations would add text for no named harm.
  - `[false]` `[reject]` The rules cover only three named files — the intent names these three checks and puts DW-431, DW-433, DW-435, DW-440 and DW-444 outside the ticket.
  - `[low]` `[reject]` The DW-451 `Update` line is long, and it does not say that the `check-native-tracer.ps1` help sentence was fixed in passing — the line follows the style of the `Update` lines above it; the help fix is recorded in `## Implementation Notes`.
  - Edge Case Hunter
  - `[low]` `[reject]` An exception in the middle of a run prints `STEP FAIL` for steps that ended well — both checks print all their lines in one call at the end (`Write-RunSteps`, `Write-SuiteSteps`), so no step has a line before it; REQ-04 asks for `FAIL` on an exception of the check; a fix would pass the facts of the run to the trap.
  - `[false]` `[reject]` `Write-UnfinishedSteps` can throw inside the trap and hide the first error — with no `-Reason` and the constant `$Steps` the function checks no field that can be wrong, and the guard keeps a `$null` ledger out; no input that reaches this was shown.
  - `[low]` `[reject]` The E2 rule does not check the guard `-not $SelfTest -and $null -ne $stepLedger` — same as the Blind Hunter finding on the rules; the guard only keeps the trap quiet in `-SelfTest`.
  - `[low]` `[reject]` No case runs the trap with a ledger that already has lines (matrix row "wyjątek po części linii") — the skip of a step with a line is the function's own behaviour and the module cases at `tools/check-checks-module.ps1:2797-2835` run it; a child case would need a hook in the check to stop half way.
  - `[false]` `[reject]` `Write-UnfinishedSteps` can throw before the `missing` or `parse errors` message of dpad — with no `-Reason` and the constant `$Steps` it does not throw; the four dpad cases print the message after the 20 lines.
  - Verification Gap Reviewer (no gap; "Other findings")
  - `[low]` `[reject]` The trap also catches later exceptions, and only exceptions before the first step are tested — same as the Edge Case Hunter finding on a mid-run exception.
  - `[low]` `[reject]` No case or mutation covers the `-not $SelfTest` guard — same as the finding on the E2 rule.
  - Intent Alignment Auditor (descriptive; each divergence is one row)
  - `[false]` `[reject]` The tests read the text of the check, not the scorer of `tools/live-run.ps1` — the scorer is outside the ticket (boundary); `Get-StepLineProblems` is the module's own check of the line shape, and no `-Reason` gives `FAIL` by the function.
  - `[false]` `[reject]` The dpad cases are in `tools/check-dpad-verdict.ps1`, not in `check-netflix-dpad.ps1 -SelfTest` — `-SelfTest` of dpad runs that file; decision (auto) 2026-12-22 of the Ticket Lead, in the brief and in `## Implementation Notes`.
  - `[low]` `[reject]` The trap is off in `-SelfTest` and one provoked exception covers each check — the cases run the check as a child in normal mode; the trap does not depend on the place of the exception.
  - `[low]` `[reject]` An exception before the trap, and a refusal of the runner gate (exit 2), are not covered — same as the finding on the place of the trap; exit 2 is not in the ticket.
  - `[false]` `[reject]` In REQ-06 the "odnośnik" is the ticket id in parentheses — that is the form of `status: done 2026-12-12 (backlog-37)`; the plan holds the exit table.
  - `[false]` `[reject]` "Kod wyjścia bez zmian" is asserted only as `exit 1` — the exit code before the ticket is 1 for each of these exits (table in `## Design Notes`); `break` keeps it.
- patches applied: none; deferred: none.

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
| `tools/check-netflix-dpad.ps1` | `:378` brak pliku podziału (po zmianie `:379`) | exit 1, bez `STEP` | exit 1, 20 × `STEP <id> FAIL`, potem `missing <path>` |
| `tools/check-netflix-dpad.ps1` | `:381` plik podziału nie parsuje się (po zmianie `:382`) | exit 1, bez `STEP` | exit 1, 20 × `FAIL`, potem `parse errors in ...` |
| `tools/check-netflix-dpad.ps1` | `:388` zła albo nieczytelna mapa (po zmianie `:389`) | exit 1, bez `STEP` | exit 1, 20 × `FAIL`, potem `map: ...` |
| `tools/check-browserhost-e2e.ps1` | `:144`, `:146`, `:148`, `:149`, `:153` wyjątek przed krokiem (po zmianie pułapka `:120`) | exit 1 (wyjątek), bez `STEP` | exit 1, 7 × `FAIL`, ten sam tekst błędu |
| `tools/check-native-tracer.ps1` | wyjątki najwyższego poziomu (np. `:149`, `:466-482`, `:801`; po zmianie pułapka `:113`) | exit 1 (wyjątek), bez `STEP` | exit 1, `FAIL` dla kroków bez linii, ten sam tekst błędu |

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

**Zapis komend (dev, ALDER; kod na commicie `c85447b2`, baza `3a52969e`; logi w `%TEMP%\mediastation-briefs\b42\`):**

| Komenda | Wynik | Przypadki |
|---|---|---|
| nowe przypadki na bazie (stara logika trzech checków), `powershell` 5.1 i `pwsh` 7: `tools/check-dpad-verdict.ps1`, `tools/check-browserhost-e2e.ps1 -SelfTest`, `tools/check-native-tracer.ps1 -SelfTest` | czerwone na asercji, nie na składni: `CASE FAIL early-exit-split-file-missing`, `early-exit-split-file-parse-error`, `early-exit-map-wrong-excluded`, `early-exit-map-missing` (`0 STEP lines (expected 20)`, exit 1, komunikat `missing` / `parse errors in` / `map: ...` obecny); `CASE FAIL early exit: unknown phase`, `early exit: no phase selected` (`0 STEP lines (expected 7)`); `CASE FAIL early exit: a top-level exception` (`STEP lines []`, `Join-Path : Cannot find drive ... msnodrive`). Reguła `early-exit-step-lines` na tekstach bazy: E1 ×3 dla dpad, E2 `0 traps` dla e2e i native-tracer | dpad 126 + 4 czerwone; e2e 69 + 2; native-tracer 45 + 1 |
| `powershell -NoProfile -ExecutionPolicy Bypass -File tools/check-dpad-verdict.ps1` i `pwsh -NoProfile -File tools/check-dpad-verdict.ps1` (po zmianie) | exit 0 w obu; 4 × `CASE PASS early-exit-*` | 130 (baza 126) |
| `... tools/check-browserhost-e2e.ps1 -SelfTest` (5.1 i 7) | exit 0; 2 × `CASE PASS early exit: ...` | 71 (baza 69) |
| `... tools/check-native-tracer.ps1 -SelfTest` (5.1 i 7) | exit 0; `CASE PASS early exit: a top-level exception` | 46 (baza 45) |
| `pwsh -NoProfile -File tools/check-checks-module.ps1 -NoDesktop` (commit `c85447b2`) | exit 0, `All module cases passed.`, `early-exit-step-lines` i `early-exit-step-lines-rule` PASS (log `module.log`) | 396 (baza 394, z różnicy; baza nie była biegana osobno) |
| `powershell -NoProfile -ExecutionPolicy Bypass -File tools/run-gates.ps1 -SelfTest` oraz `pwsh -NoProfile -File tools/run-gates.ps1 -SelfTest` (`c85447b2`) | exit 0 w obu, `SELFTEST PASS (55 cases)` | 55 |
| `pwsh -NoProfile -File tools/run-all-check-selftests.ps1` (`c85447b2`; log `runall.log`) | exit 1, `SELFTESTS FAIL ... (3 failed runs)`: `check-netflix-dpad`, `check-browserhost-e2e`, `check-native-tracer` i pozostałe 23 checki PASS w 5.1 i 7. Czerwone: `live-run [5.1]`, `live-run [7]` (1 z 232 przypadków: `l5-dotnet-real-command-runs-under-mtp`, `no build: MediaStation.App.Tests.csproj has no bin\Debug\*\MediaStation.App.Tests.dll; build the test projects first`) i `node --test` (`tools/l3-mutation.test.mjs:228`, `web/contracts/host/host-literals.json not found; run npm run contracts in web/`). Przyczyna poza kodem ticketu: świeży worktree bez zbudowanych projektów testowych i bez `npm run contracts`; krok bramki `dotnet-test` i kroki `web` je budują. Ani `tools/live-run*`, ani testy node nie są zmienione w tym tickecie. Nie uruchomiono dotnet ani npm (rozkaz GATE HOLD) | czerwone nie zmienia liczby przypadków dpad / e2e / tracer |
| `pwsh -NoProfile -File tools/live-run.ps1 -SelfTest` (dowód przyczyny) | exit 1, jedyny `CASE FAIL l5-dotnet-real-command-runs-under-mtp` z tym samym `no build` | 232 (1 czerwony) |
| `pwsh -NoProfile -File tools/run-gates.ps1 -Ref backlog-42` | **nie uruchomiona do końca**: bieg czekał na mutex `Local\MediaStation.Gate` od ok. 09:34 do 11:15 i nie uruchomił żadnego kroku (`GATE exit -1`, log `gate.log`: `waiting for Local\MediaStation.Gate: another gate run holds it`); zatrzymany przez Ticket Leada (GATE HOLD, 2026-12-22 11:33). Bez wpisu DW (could-not-run, nie czerwień). Zostaje: jeden bieg po "gates frei" | — |

Zasada liczby przypadków: każdy self-test ma po zmianie więcej przypadków niż baza (dpad +4, e2e +2, native-tracer +1, moduł +2).
**Live (not-applicable: live checks off):**
- `tools/check-netflix-dpad.ps1 -Manual` z brakującym plikiem podziału na prawdziwym drzewie pod `tools/live-run.ps1` -- not-applicable, live checks off.
- `tools/check-browserhost-e2e.ps1 -Manual -Phases bogus` pod `tools/live-run.ps1` -- skrypt biegu ocenia 7 kroków jako `fail`, nie `could-not-run no-step-line` -- not-applicable, live checks off.
- `tools/check-native-tracer.ps1 -Manual` z wyjątkiem w przebiegu pod `tools/live-run.ps1` -- not-applicable, live checks off.

## Earlier plan stage

Etap planu (`ready-for-dev`, commit `23acef19`) zakończył się bez zmiany kodu; jego opis jest w `git log`.

## Earlier dev attempt 1

Dev attempt 1 ended with the status partial (gate on hold); this section is kept as it was written.

Powód statusu `partial`: gate on hold. Dev (ALDER, `B760 Pro RS/D4`; baza `3a52969e`, commit kodu `c85447b2`). Wszystkie zadania wykonane: trzy checki drukują `STEP <id> FAIL` na każdy krok przez `Write-UnfinishedSteps` (dpad: trzy jawne wywołania przed `exit 1`; e2e i native-tracer: jedna pułapka `trap` z `break`), kod wyjścia 1 i tekst komunikatu bez zmian; 7 nowych przypadków dziecka (czerwone na bazie na asercji, zielone po zmianie w 5.1 i 7), reguła AST `early-exit-step-lines` z `early-exit-step-lines-rule` (moduł `-NoDesktop` 396 przypadków, exit 0); `run-gates.ps1 -SelfTest` zielony w 5.1 i 7 (55). DW-451 zamknięty (`status: done 2026-12-22 (backlog-42)`). Punkty żywe: not-applicable, live checks off.

Niedokończone: pełna bramka `tools/run-gates.ps1 -Ref backlog-42` nie została uruchomiona do końca (rozkaz GATE HOLD, bieg czekał tylko na mutex); `run-all-check-selftests.ps1` jest czerwone poza kodem ticketu (świeży worktree: brak build testów .NET i `npm run contracts`), do powtórzenia po bramce. Przegląd kodu (krok 4 `bmad-build-auto`) nie został uruchomiony: Ticket Lead zlecił handoff `partial` z powodem "gate on hold". `followup_review_recommended: false`; `deferred: []` (brak nowych wpisów DW; DW-431 poza ticketem).

## Auto Run Result

Status: built

Dev #2 (przegląd, krok 4; ALDER, `B760 Pro RS/D4`; baza `3a52969e`, commit kodu `c85447b2`, triage `8a0133a0`).

**Zmiana.** Trzy live checki drukują `STEP <id> FAIL` na każdy krok przez `Write-UnfinishedSteps` z modułu (bez `-Reason`) na wczesnych wyjściach, a kod wyjścia 1 i tekst komunikatu zostają: `check-netflix-dpad` (trzy jawne wywołania przed `exit 1`: brak pliku podziału, plik się nie parsuje, mapa zła albo nieczytelna), `check-browserhost-e2e` i `check-native-tracer` (jedna pułapka `trap` z `break` zaraz po `$stepLedger`). DW-451 jest zamknięty (`status: done 2026-12-22 (backlog-42)`). Lista wyjść przed i po jest w `## Design Notes`.

**Pliki.**
- `tools/check-netflix-dpad.ps1`: 3 wywołania modułu przed `exit 1`, pomoc (557 linii, limit 600).
- `tools/check-browserhost-e2e.ps1`, `tools/check-native-tracer.ps1`: pułapka, przypadki dziecka w `Invoke-SelfTest` (e2e +2, tracer +1), pomoc.
- `tools/check-dpad-verdict.ps1`: 4 przypadki `early-exit-*` (decyzja (auto) Ticket Leada).
- `tools/check-checks-module.ps1`: reguła AST `early-exit-step-lines` i `early-exit-step-lines-rule` (+2).
- `_bmad-output/initiative-mediastation-mvp/deferred-work.md`: DW-451 zamknięty, linia `Update`.
- Moduł, `run-all-check-selftests.ps1`, `tools/live-run*`, `tools/coverage-map.json`, `$script:StepReasons` i AD-22: bez zmian.

**Przegląd (thorough; soczewki: blind-hunter, edge-case-hunter, verification-gap, intent-alignment).** 23 ustalenia: high 0, medium 0, low 13, false 10, maybe-false 0. Poprawki: 0. Odroczone: 0 (brak nowych wpisów DW; `deferred: []`). Odrzucone: 23, każde z powodem w `## Review Triage Log`; główne: pułapka drukuje `FAIL` także po wyjątku w środku biegu, bo oba checki drukują wszystkie linie jednym wywołaniem na końcu (REQ-04); reguła AST nie sprawdza strażnika `-not $SelfTest`; ścieżka z częściowym ledgerem jest w przypadkach modułu (`tools/check-checks-module.ps1:2797-2835`).

**Rekomendacja przeglądu następczego:** `false` (żadna poprawka, więc żaden `high` ani dwa `medium`).

**Weryfikacja.** Dev #1 (ALDER, commit kodu `c85447b2`; tabela w `## Verification`): nowe przypadki czerwone na bazie na asercji i zielone po zmianie w 5.1 i 7 (dpad 130, e2e 71, tracer 46), moduł `-NoDesktop` 396 przypadków exit 0, `run-gates.ps1 -SelfTest` 55 exit 0. Dev #2: bez zmiany kodu, więc bez ponownego biegu komend. Bramka: gate not run: lead queues it (rozkaz GATE HOLD Backlog Leada 2026-12-22; Backlog Lead uruchamia `tools/run-gates.ps1 -Ref backlog-42` po scaleniu ticketów 40, 39 i 41); `run-all-check-selftests.ps1` czerwone z przyczyn poza kodem ticketu (świeży worktree bez build testów .NET i bez `npm run contracts`), do powtórzenia po bramce. Punkty żywe: not-applicable, live checks off.

**Ryzyka resztkowe.** Bramka tego ticketu nie biegła w tym worktree. DW-431 (wyjątek poza `try` w dpad nadal bez linii `STEP`) zostaje poza ticketem.