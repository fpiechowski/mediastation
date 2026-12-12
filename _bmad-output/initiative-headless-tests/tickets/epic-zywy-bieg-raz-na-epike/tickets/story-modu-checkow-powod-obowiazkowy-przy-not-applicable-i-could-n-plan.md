---
title: 'Moduł checków: powód obowiązkowy przy NOT-APPLICABLE i COULD-NOT-RUN oraz wspólny Get-StopReason'
type: feature
ticket: 1
created: '2026-12-12'
status: built
baseline_revision: '463cdf1780ad7b6e15fa824f058fa2ffedb70789'
route: full
route_source: pinned
risk: high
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

**Problem:** Moduł `tools/MediaStation.Checks.psm1` przyjmuje pusty powód przy `NOT-APPLICABLE` i `COULD-NOT-RUN`, a regułę „tekst zatrzymania → wynik i powód” i zapis brakujących kroków ma siedem i dziewięć kopii w checkach (DW-450, DW-452). AD-22 chce jednej reguły w module i powodu zawsze z zamkniętej listy.

**Approach:** Moduł dostaje trzy rzeczy: (a) tryb „powód obowiązkowy”, domyślnie WYŁĄCZONY (`$script:StepReasonRequired = $false` i przełącznik `-RequireReason`); (b) `Get-StopReason`, czysta funkcja z tabelą „tekst → wynik i powód”; (c) `Write-UnfinishedSteps`, wspólny zapis kroków bez linii po przerwanym biegu. Nowe przypadki w `tools/check-checks-module.ps1` sprawdzają oba tryby, każdy wiersz tabeli i funkcję (c). Żaden check się nie zmienia.

## Boundaries & Constraints

**Always:**
- Tryb wyłączony daje dokładnie dzisiejsze zachowanie `Write-StepResult`, `Get-StepFieldProblems` i `Get-StepLineProblems` (pusty powód przyjęty; powód spoza listy odrzucony w obu trybach).
- Tryb włączony = `-RequireReason` ALBO `$script:StepReasonRequired -eq $true`. Wtedy pusty powód przy `NOT-APPLICABLE` i `COULD-NOT-RUN` to problem pola: `Write-StepResult` rzuca (prefiks `Write-StepResult:`) i nic nie drukuje; `Get-StepLineProblems` zgłasza problem linii.
- `Get-StopReason` i `Write-UnfinishedSteps` nigdy nie dają `NOT-APPLICABLE` ani `COULD-NOT-RUN` bez powodu, w obu trybach.
- Moduł nie czyta zmiennych wywołującego (nagłówek `psm1:8-9`): `Write-UnfinishedSteps` dostaje `-Steps` i `-Ledger` jako parametry.
- Obie nowe funkcje są w `Export-ModuleMember` (`psm1:1731`) i w `$moved` (`check-checks-module.ps1:184`), bo przypadek `import` (`:1207-1217`) porównuje eksport z tą listą.
- Każdy przypadek, który zmienia `$script:StepReasonRequired`, przywraca `$false` w `finally`; moduł jest zaimportowany raz (`:1208`), więc stan przechodzi między przypadkami.
- Pliki mają CRLF bez BOM: edycja przez narzędzie PowerShell albo skrypt; po każdej edycji `git diff --stat` i sprawdzenie, że zmieniły się tylko twoje linie (AGENTS.md, „Known pitfalls”).
- Testy nie startują aplikacji MediaStation i nie piszą do prawdziwego `%LOCALAPPDATA%\MediaStation` (strażnik 5.10).

**Never:**
- Nie zmieniaj żadnego checku (`tools/check-*.ps1` poza `check-checks-module.ps1`, `tools/check-netflix-dpad/*`), żadnej kopii `Write-MissingSteps`, `Stop-CouldNotRun` ani reguł tekstu w checkach (wpisy 2, 3 i 22).
- Nie nazywaj nowej funkcji `Write-MissingSteps`: dziewięć kopii zostaje, a reguła `single-source` (`Get-ModuleCopies`, `:708-716`) dałaby czerwień.
- Nie zmieniaj listy `$script:StepReasons` (`psm1:1601`) ani literału `$listedReasons` (`:1647`); `not-selected` dodaje wpis 22.
- Nie zmieniaj nazw ani liczby istniejących przypadków `check-checks-module.ps1` (Recheck we wpisie); nowe przypadki dopisz obok.
- Nie zmieniaj `tools/coverage-map.schema.md`, `tools/coverage-map.json`, `tools/run-gates.ps1` (wpis 4 i inne); brak nowego kroku bramki.
- Nie włączaj trybu domyślnie (robi to wpis 22).
- Bez żywego checku, aplikacji, Edge z oknem i konta Netflix (live checks off).

## I/O & Edge-Case Matrix

| Scenario | Input / State | Expected Output / Behavior | Error Handling |
|----------|--------------|---------------------------|----------------|
| Tryb domyślny, pusty powód | `Write-StepResult -Id 5 -Result COULD-NOT-RUN` (i `NOT-APPLICABLE`) | drukuje `STEP 5 COULD-NOT-RUN` / `STEP 5 NOT-APPLICABLE`; `Get-StepLineProblems` bez problemu | brak |
| Tryb włączony przełącznikiem, pusty powód | `Write-StepResult ... -RequireReason` z `NOT-APPLICABLE` albo `COULD-NOT-RUN`, bez `-Reason` | wyjątek z prefiksem `Write-StepResult:`, zero linii | wyjątek |
| Tryb włączony ustawieniem | `$script:StepReasonRequired = $true`, wywołanie bez przełącznika | jak wiersz wyżej; `Get-StepLineProblems` bez przełącznika zgłasza linię bez powodu | wyjątek / problem |
| Tryb włączony, powód z listy | `-RequireReason -Result NOT-APPLICABLE -Reason needs-person` | `STEP <id> NOT-APPLICABLE needs-person`; `Get-StepLineProblems -RequireReason` bez problemu | brak |
| Tryb włączony, PASS/FAIL | `-RequireReason -Result PASS` bez powodu | `STEP <id> PASS` (PASS i FAIL nie mają powodu) | brak |
| Powód spoza listy, oba tryby | `-Reason dark` z i bez `-RequireReason` | wyjątek, zero linii | wyjątek |
| Domyślna wartość trybu | odczyt `$script:StepReasonRequired` modułu | `$false` | brak |
| `Get-StopReason`, wiersz tabeli | każdy tekst z tabeli w Design Notes | para z tabeli; `Message` = `''` | brak |
| `Get-StopReason`, tekst produktu | `no pageHello within 30s: the page state is unreadable` | `FAIL`, powód `''`, nie `NOT-APPLICABLE` | brak |
| `Get-StopReason`, nieznany tekst | `stand-in requested`, `''`, `$null`, `The Netflix limit screen is showing` (wielka litera) | `FAIL`, powód `''`, `Message` niepusty z tekstem | brak |
| `Write-UnfinishedSteps`, krok w toku i powód | `-Steps a,b,c,d`, ledger ma `a`, `-InProgress b -Reason limit` | `STEP b FAIL`, `STEP c COULD-NOT-RUN limit`, `STEP d COULD-NOT-RUN limit`; brak linii `a`; ledger ma 4 kroki | brak |
| `Write-UnfinishedSteps`, bez kroku w toku | `-InProgress '' -Reason busy` | każdy krok bez linii: `COULD-NOT-RUN busy` | brak |
| `Write-UnfinishedSteps`, bez powodu | `-InProgress b -Reason ''` | `STEP b FAIL`, kroki bez linii po nim i przed nim: `FAIL` (AD-22 „albo FAIL”), nigdy `COULD-NOT-RUN` bez powodu | brak |
| `Write-UnfinishedSteps`, zły powód | `-Reason dark` | wyjątek z prefiksem `Write-UnfinishedSteps:` przed pierwszą linią | wyjątek, zero linii |
| `Write-UnfinishedSteps`, krok w toku spoza listy | `-InProgress z` przy `-Steps a,b` | wyjątek przed pierwszą linią | wyjątek, zero linii |
| `Write-UnfinishedSteps` w trybie włączonym | ustawienie `$true`, `-Reason limit` | te same linie, bez wyjątku | brak |

</intent-contract>

## Code Map

Maszyna planu: ALDER (`COMPUTERNAME` ALDER, płyta `B760 Pro RS/D4`, model `B760 Pro RS/D4`). Baza `211cf37fd5f587bb8d29effd720d075797fa8acf` (`git merge-base --is-ancestor`: exit 0); HEAD `463cdf1780ad7b6e15fa824f058fa2ffedb70789` (commit metryk). Stan bramki na `master` według briefu: `GATE PASS` ok. 20 min, `DOTNET 6417/0/0`, `MAP covered=33 live-only=252 gap=0`; ten etap jej nie uruchomił.

- `tools/MediaStation.Checks.psm1:1596-1601` -- komentarz o linii `STEP`, `$script:StepResults`, `$script:StepReasons`. Dodaj tu `$script:StepReasonRequired = $false` z komentarzem: domyślnie wyłączony, wpis 22 go włącza. Popraw zdanie komentarza o powodzie (pusty powód przyjęty tylko przy wyłączonym trybie).
- `tools/MediaStation.Checks.psm1:1603-1617` `Get-StepFieldProblems` -- dodaj `[switch]$RequireReason`; przy `$Reason.Length -eq 0`, wyniku `NOT-APPLICABLE` albo `COULD-NOT-RUN` i włączonym przełączniku dodaj problem w stylu sąsiednich, np. `the result COULD-NOT-RUN needs a reason (no-hardware:<kind>, limit, ...)`. Funkcja nie czyta ustawienia: decyduje wywołujący (jedno miejsce reguły trybu niżej).
- `tools/MediaStation.Checks.psm1:1619-1632` `Write-StepResult` -- dodaj `[switch]$RequireReason`; wywołaj `Get-StepFieldProblems ... -RequireReason:($RequireReason.IsPresent -or $script:StepReasonRequired)`. Reszta bez zmian (wyjątek, ledger, forma linii).
- `tools/MediaStation.Checks.psm1:1634-1657` `Get-StepLineProblems` -- dodaj `[switch]$RequireReason`, przekaż tak samo do `Get-StepFieldProblems` (`:1647`). Ok. 35 wywołań w checkach (lista w raporcie badania: m.in. `check-dpad-verdict:447`, `check-run-entries:787`) nie podaje przełącznika, więc przy wyłączonym ustawieniu działa jak dziś.
- `tools/MediaStation.Checks.psm1` po `Get-StepLineProblems` -- nowe `Get-StopReason` i `Write-UnfinishedSteps` (Design Notes). Wzór komentarza nagłówka funkcji jak `Complete-Step` (`:1585-1588`): co robi, skąd przeniesione (DW-452, siedem kopii z listy wpisu).
- `tools/MediaStation.Checks.psm1:1731` `Export-ModuleMember` -- dopisz `Get-StopReason`, `Write-UnfinishedSteps`.
- `tools/check-checks-module.ps1:184` `$moved` -- dopisz obie nazwy (przypadek `import` `:1207-1217` wymaga równości eksportu z `Set-CheckContext` + `$moved` + `$browserHostMoved`). Żaden plik `tools/*.ps1` nie definiuje tych nazw, więc `single-source` (`:708-716`, `:746`) zostaje zielony.
- `tools/check-checks-module.ps1:214` `Report`, `:240` `Get-HostText` -- idiom przypadku: `Get-HostText -Output @(<wywołanie> 6>&1)`, `try { ... } catch { $threw = $true }`, `Report -Name ... -Ok ... -Detail ...`. `Report` ma ledger: nazwa przypadku musi być nowa.
- `tools/check-checks-module.ps1:1639-1766` -- przypadki `write-step-result-forms`, `-bad-reason`, `-bad-id`, `-ledger`, `step-line-problems` (bez zmian). Nowe przypadki wstaw po `:1766` (przed `$checkLogFolder`, `:1768`), w tym samym `try` (`:1256-2416`).
- `tools/check-checks-module.ps1:2497` -- idiom odczytu stanu modułu: `& (Get-Module MediaStation.Checks) { $script:StepReasons }`. Tak samo czytaj i ustawiaj `$script:StepReasonRequired` (`& (Get-Module MediaStation.Checks) { $script:StepReasonRequired = $true }`).
- `tools/check-checks-module.ps1:180`, `:196-199`, `:505-507` -- `-NoDesktop` i `$desktopCases`. Nowe przypadki są czyste (bez okna), więc nie wchodzą do `$desktopCases` i nie potrzebują pozycji mapy.
- `tools/run-gates.ps1:216`, `:712-737` -- bramka uruchamia `check-checks-module.ps1 -NoDesktop` w PowerShell 5.1 i 7 (`check-checks-module [5.1]`, `[7]`). Bez zmian.
- Tylko do odczytu (źródło tabeli, nie zmieniać): `check-audio-tiles.ps1:447` (`Get-AudioStepReason`), `check-netflix-dpad/verdict.ps1:165-166`, `check-osk-netflix.ps1:402-403`, `check-netflix-pause.ps1:900`, `check-netflix-playback.ps1:170`, `check-netflix-screens.ps1:474` (`Get-NetflixStepReason`), `check-smoke.ps1:739` (`Get-SmokeStepReason`); kopie `Write-MissingSteps`: `check-browserhost-action.ps1:124` (wzór pętli), `-adopt:223` (`-Except`), `-cdp-reset:233` (bez kroku w toku), `check-release-package.ps1:181`; tekst locka modułu `psm1:354` (`foreground.lock still held after {N} minutes`).

## Tasks & Acceptance

**Execution:**
- [x] `tools/MediaStation.Checks.psm1` -- dodaj `$script:StepReasonRequired = $false` i przełącznik `-RequireReason` w `Get-StepFieldProblems`, `Write-StepResult`, `Get-StepLineProblems`, jak w Code Map -- praca (a), tryb do włączenia, bramka zostaje zielona.
- [x] `tools/MediaStation.Checks.psm1` -- dodaj `Get-StopReason` z tabelą z Design Notes (kolejność wierszy jak w tabeli, dopasowanie porządkowe z rozróżnieniem wielkości liter) -- praca (b).
- [x] `tools/MediaStation.Checks.psm1` -- dodaj `Write-UnfinishedSteps` (Design Notes) i dopisz obie funkcje do `Export-ModuleMember` -- praca (c).
- [x] `tools/check-checks-module.ps1` -- dopisz obie nazwy do `$moved` (`:184`) -- przypadek `import` zostaje zielony.
- [x] `tools/check-checks-module.ps1` -- po `:1766` dopisz przypadki z sekcji „Przypadki bramki” w Design Notes; każdy ma przypadek ujemny w sobie; ustawienie modułu przywracane w `finally` -- verify (1)-(3).
- [x] `tools/check-checks-module.ps1` -- dowód mutacji (Manual checks) przed commitem; mutacje cofnięte -- przypadki łapią błąd po właściwej stronie.
- [x] Plan -- zapisz w `## Implementation Notes` każdą komendę z `## Verification` z kodem wyjścia, commitem i ścieżką logu; czerwone testy z nazwą -- zapis dowodu builda.

**Acceptance Criteria:**
- Given gałąź z tą zmianą, when biegnie `tools/check-checks-module.ps1 -NoDesktop` w PowerShell 5.1 i w 7, then oba biegi kończą się kodem 0, każdy nowy przypadek z Design Notes ma linię `CASE PASS <nazwa>`, a każdy istniejący przypadek ma tę samą nazwę i wynik co na bazie (porównanie listy linii `CASE` z biegiem na `463cdf17`).
- Given moduł zaimportowany bez żadnego ustawienia, when check, który dziś drukuje `STEP <id> NOT-APPLICABLE` bez powodu, woła `Write-StepResult`, then linia jest ta sama co dziś (żaden check nie zmienia wyniku; dowód: `git diff --stat 463cdf17 -- tools` pokazuje tylko `MediaStation.Checks.psm1` i `check-checks-module.ps1`, a bramka jest zielona).
- Given cała gałąź, when biegnie `tools/run-gates.ps1`, then ostatnia linia to `GATE PASS`, `DOTNET` ma 0 czerwonych, a linia `MAP` ma `gap=0` i `covered` ≥ 33.
- Given przypadek `step-reason-mode-default`, when w module ustawić domyślnie `$script:StepReasonRequired = $true` (mutacja), then ten przypadek daje `CASE FAIL` (wpis 22 musi go świadomie zmienić).

## Implementation Notes

Machine: ALDER (`COMPUTERNAME` ALDER). Dev stage of the re-drive, 2026-12-12. Base `211cf37f` is an ancestor of HEAD (`git merge-base --is-ancestor`: exit 0). Live checks off, verification stage off: no live check, no app, no Edge with a window.

**Files touched**
- `tools/MediaStation.Checks.psm1`: `$script:StepReasonRequired = $false`; `-RequireReason` on `Get-StepFieldProblems`, `Write-StepResult`, `Get-StepLineProblems` (the two callers pass `-RequireReason:($RequireReason.IsPresent -or $script:StepReasonRequired)`; `Get-StepFieldProblems` does not read the setting); new `Get-StopReason` (15 rows of the Design Notes, ordinal prefix match, row 7 as regex) and `Write-UnfinishedSteps`; both in `Export-ModuleMember`.
- `tools/check-checks-module.ps1`: both names in `$moved`; seven new cases after `step-line-problems`, with two helpers `Get-StepAttempt` and `Set-StepReasonRequired`.

**Decisions and surprises**
- `Write-UnfinishedSteps`: `-Ledger` needs `[AllowEmptyCollection()]` beside `Mandatory`. Without it an empty `HashSet` is refused ("empty collection"); the case `write-unfinished-steps` found it on its first run (log 1) and the fix is in commit `fcfee88e`.
- `step-reason-mode-default` runs before the STEP cases of ticket 3.2 (not after `step-line-problems`, as the plan said). Reason: with mutation 1 (mode on by default) the existing case `write-step-result-forms` throws outside a `try` and stops the script, so a case after it never runs; acceptance criterion 4 asks for `CASE FAIL step-reason-mode-default`. Commit `ebe36a3d`. The other six cases are where the plan put them.
- No `deferred` entry: no finding of the review routed to `defer` (see the Review Triage Log).

**Verification record** (every full run to a log in `%TEMP%\mediastation-briefs\`; `<L>` is that folder)
| # | Command | Exit | Commit | Log | Red tests |
|---|---|---|---|---|---|
| 1 | `pwsh ... tools/check-checks-module.ps1 -NoDesktop` | 1 | working tree before `fcfee88e` | `<L>\6.1-dev-test-1.log` | `write-unfinished-steps` (the `Ledger` bug above) |
| 2 | same, PowerShell 7, after the fix | 0 | working tree before `fcfee88e` | `<L>\6.1-dev-test-2.log` | none |
| 3 | `powershell.exe ... tools/check-checks-module.ps1 -NoDesktop` (5.1) | 0 | working tree before `fcfee88e` | `<L>\6.1-dev-test-3.log` | none |
| 4 | same as 2 on `463cdf17` in a temporary worktree (removed) | 0 | `463cdf17` | `<L>\6.1-dev-test-4.log` | none |
| 5 | `dotnet test --filter "Category!=Desktop"` | 0 | `ebe36a3d` | `<L>\6.1-dev-test-5.log` | none (6417 passed, 0 failed, 0 skipped) |
| 6 | `pwsh ... tools/run-gates.ps1` (background; waited ~20 min for the gate mutex of another session, then ~21 min) | 0 | `70ee3e3b` (the code is that of `ebe36a3d`; later commits changed the plan only) | `<L>\6.1-dev-gate-1.log` | none |
| 7 | `git diff --stat 463cdf17 -- tools` | 0 | `ebe36a3d` | - | two files: `MediaStation.Checks.psm1`, `check-checks-module.ps1` |

Case lists: base 228 `CASE` lines (test-4), branch 235 in both PowerShell 5.1 and 7 (test-2, test-3). Nothing of the base is missing; the 7 new lines are `CASE PASS` of `step-reason-mode-default`, `write-step-result-reason-optional`, `write-step-result-require-reason`, `write-step-result-require-reason-setting`, `write-step-result-bad-reason-required`, `get-stop-reason-table`, `write-unfinished-steps`. `import` and `single-source` pass.

Gate last lines: `DOTNET passed=6417 failed=0 skipped=0 desktopExcluded=110`, `CHECKS runs=14 failed=0`, `MAP covered=33 live-only=252 gap=0`, `GATE PASS`. Both `check-checks-module` steps ([5.1], [7]) are `PASS`.

**Mutations** (PowerShell 7, each reverted with `git checkout -- tools/MediaStation.Checks.psm1`; `git status` of `tools/` clean after each; logs `<L>\6.1-dev-mut-*.log`)
1. Default `$script:StepReasonRequired = $true`: exit 1; `CASE FAIL step-reason-mode-default` (also `home-s10-inject-refusal`; the first run, `mut-1`, aborted at `write-step-result-forms` before the case ran, which led to the move above; the second, `mut-1b`, shows the `CASE FAIL`). Reverted.
2. Row 1 of the table with `NOT-APPLICABLE`: exit 1; `CASE FAIL get-stop-reason-table`. Reverted.
3. `Write-UnfinishedSteps` prints `COULD-NOT-RUN` with no reason (`-or $Reason.Length -eq 0` removed): exit 1; `CASE FAIL write-unfinished-steps`. Reverted.

**Matrix audit.** Every row of the I/O matrix has a covering case that ran and passed: default empty reason (`write-step-result-reason-optional`), `-RequireReason` (`...-require-reason`), the setting (`...-require-reason-setting`), a reason from the list and PASS/FAIL (`...-require-reason`), a bad reason in both modes (`...-bad-reason-required` and the existing `write-step-result-bad-reason`), the default value (`step-reason-mode-default`), `Get-StopReason` rows, product text and unknown text (`get-stop-reason-table`), and the six rows of `Write-UnfinishedSteps` plus the mode-on row (`write-unfinished-steps`).

**Live (not-applicable: live checks off):** none; this entry changes no check and no live step.
## Plan Change Log

## Review Triage Log

### 2026-12-12 — Review pass
- verdicts: 21 findings — high 0, medium 0, low 12, false 9, maybe-false 0
- findings:
  - Blind Hunter
    - `[low]` `[reject]` The setting `$script:StepReasonRequired` has no exported setter, so a check cannot turn the mode on except with `-RequireReason` — the plan's Design Notes decide this (no public setter; entry 22 changes the literal default; tests use `& (Get-Module ...)`); the comments say "turns it on by default", which entry 22 does by editing the literal. A setter would add public surface the plan excludes.
    - `[false]` `[reject]` `Get-StopReason` and `Write-UnfinishedSteps` have no callers — the ticket says "Ten wpis nie zmienia żadnego checku"; entries 2, 3 and 22 move the callers. `git diff --stat 463cdf17 -- tools` shows two files only, as the intent requires.
    - `[low]` `[reject]` An unknown stop text gives the same Result and Reason as an explicit FAIL row; only `Message` tells them apart — the intent fixes this: "tekst spoza tabeli … daje FAIL z komunikatem"; the case `get-stop-reason-table` checks `Message` is empty for the 15 rows and non-empty for the others. An extra field is more surface for a cosmetic gain.
    - `[low]` `[reject]` Some prefixes (`limit was seen`, `a browser already holds `, `no Netflix session`) are loose and no case tests two overlapping rows — the prefixes are the ones of the seven copies (ordinal, as there); rows that overlap have the same result, so an order test pins nothing; anchoring them would change what the copies match.
    - `[false]` `[reject]` With an empty `-Reason` the steps that were not reached get FAIL, which may hide the first failure — the first failure is the step in progress (its own FAIL line, printed first among the new lines); AD-22 says "COULD-NOT-RUN z powodem z listy albo FAIL", and the plan's matrix row "bez powodu" pins it (decision (auto) of the plan stage). The function comment states that it never prints COULD-NOT-RUN with no reason.
    - `[low]` `[reject]` Test gaps: no case with `-Steps @()`, with a `no-hardware:` reason, and no `try` guard before `Set-StepReasonRequired` — the first statement of each `try` is the set call and the `finally` restores `$false`; an empty `-Steps` prints nothing by construction; `no-hardware:<kind>` goes through the same `Get-StepFieldProblems` path that `write-step-result-require-reason` covers.
    - `[low]` `[reject]` The test scriptblocks read caller variables by dynamic scope — the helper's locals (`$collected`, `$attempt`, `$Call`) are not used as names in those blocks; a wrong read would make the cases red (every case has a positive expectation), not silently green. Closures would add complexity for a hypothetical edit.
  - Edge Case Hunter
    - `[false]` `[reject]` `-InProgress` that is in the ledger prints no FAIL and the later steps get COULD-NOT-RUN — a step in the ledger has its line already (the caller printed it), so it is not unfinished; the one-line-per-step rule holds.
    - `[low]` `[reject]` A bad `-Reason` throws even when every step has a line — a wrong reason is a call error of the check, and failing loudly at the call is the plan's rule ("najpierw sprawdza wszystko"); a check passes a constant reason.
    - `[false]` `[reject]` A `Write-StepResult` may throw after some lines are printed — the validation before printing uses the same `Get-StepFieldProblems` (COULD-NOT-RUN with `-Reason`, or FAIL with none), a duplicate id is skipped through the ledger, so no call in the print loop can throw; `write-unfinished-steps` checks zero lines and an unchanged ledger for the three refusals.
    - `[low]` `[reject]` The helper's locals could shadow a caller variable — same as the Blind Hunter row on dynamic scope.
    - `[low]` `[reject]` A stop text with a leading space or a wrapper prefix falls to the unknown FAIL — the seven copies match the same prefixes without trimming; a trim would change the match of the rule that moves here.
    - `[false]` `[reject]` Claim: row 7 is `-cmatch` in the plan and `[regex]::IsMatch` in the code — both are case-sensitive and the same rule; no behavior difference (the finding says so).
    - `[false]` `[reject]` Claim: `step-reason-mode-default` is before the STEP cases, not after `:1766` — intended: with the mutation the existing STEP cases throw and stop the script before a later case runs, so only an earlier case gives `CASE FAIL` (acceptance criterion 4); the comment says it.
  - Verification Gap Reviewer
    - `[false]` `[reject]` No caller of the new functions, the old copies stay — the intent excludes any change of a check.
    - `[low]` `[reject]` The `$moved` guard sees function names only — a limit of the existing rule `single-source`, not caused by this change; the new names do not exist in any check.
    - `[low]` `[reject]` Some checks print NOT-APPLICABLE for `no cdpConnected within`, where the table gives FAIL — the table follows the ticket's entry (b) ("brak `cdpConnected` … daje FAIL"); entries 2 and 3 change those checks and carry the Update note.
  - Intent Alignment Auditor (descriptive; each stated divergence is one row)
    - `[false]` `[reject]` Setting and `Get-StepFieldProblems` are reached only through the module internals and its callers — the intent names no test surface for the switch; `write-step-result-require-reason*` and `step-line-problems` exercise it through its two exported callers.
    - `[false]` `[reject]` The 15 rows are checked against texts written in the case, not against what the checks print — the intent says the table is derived from the seven copies and the case holds one real text per row (taken from those copies); the checks are read-only in this ticket.
    - `[low]` `[reject]` `Write-UnfinishedSteps` picks the steps by the ledger, not by position after the step in progress — a step before it that has no line gets the same result; the matrix row with `a` in the ledger shows it; a missing line before the failing step cannot be told from one after it by the function, and the copies do the same loop.
    - `[low]` `[reject]` The cases cross the modes with the results only in pairs — each result and each mode is covered; the full cross adds no new path (`Get-StepFieldProblems` tests the reason before the result).

## Design Notes

**Nazwy (wybór buildera, 2026-12-12 (auto), etap planu):** ustawienie modułu `$script:StepReasonRequired` (domyślnie `$false`), przełącznik `-RequireReason`, funkcje `Get-StopReason` i `Write-UnfinishedSteps`. Bez publicznej funkcji ustawiającej: wpis 22 zmienia literał domyślny, a testy ustawiają stan przez `& (Get-Module MediaStation.Checks) { ... }` (idiom `:2497`). Dzięki temu eksport rośnie tylko o dwie funkcje.

**`Get-StopReason -Text <string>`** zwraca `[pscustomobject]@{ Result; Reason; Message }`. Pierwszy pasujący wiersz wygrywa. Dopasowanie: prefiks `StartsWith(..., [StringComparison]::Ordinal)`, wiersz 7 przez `-cmatch` (jak w kopiach). Tabela (wyprowadzona z siedmiu kopii reguły, plus wiersze produktu z wpisu (b)):

| # | Tekst zatrzymania (dopasowanie) | Wynik | Powód | Źródło |
|---|---|---|---|---|
| 1 | prefiks `the Netflix limit screen is showing` | `COULD-NOT-RUN` | `limit` | 7 kopii (dziś `NOT-APPLICABLE`) |
| 2 | prefiks `limit was seen` | `COULD-NOT-RUN` | `limit` | pause, playback, screens |
| 3 | prefiks `no Netflix session` | `COULD-NOT-RUN` | `no-session` | 7 kopii (audio: dłuższy prefiks, ten sam tekst) |
| 4 | prefiks `no profiles\netflix to copy` | `COULD-NOT-RUN` | `no-profile` | audio-tiles |
| 5 | prefiks `there is no Netflix profile to copy` | `COULD-NOT-RUN` | `no-profile` | smoke |
| 6 | prefiks `foreground.lock still held` | `COULD-NOT-RUN` | `lock` | smoke (tekst modułu `psm1:354`) |
| 7 | `-cmatch '^port [0-9]+ is already listening'` | `COULD-NOT-RUN` | `busy` | smoke |
| 8 | prefiks `a browser already holds ` | `COULD-NOT-RUN` | `busy` | smoke |
| 9 | prefiks `the stream host does not answer on port` | `NOT-APPLICABLE` | `no-hardware:moonlight-host` | audio-tiles |
| 10 | prefiks `no pageHello within` | `FAIL` | `''` | wpis (b); dziś `NOT-APPLICABLE` w audio, dpad, osk |
| 11 | prefiks `restart: no pageHello within` | `FAIL` | `''` | dpad `steps-16-17:118` |
| 12 | prefiks `no cdpConnected within` | `FAIL` | `''` | wpis (b) |
| 13 | prefiks `restart: no cdpConnected within` | `FAIL` | `''` | dpad `steps-16-17:119` |
| 14 | prefiks `no cards within` | `FAIL` | `''` | wpis (b); helpers, pause, playback, screens |
| 15 | prefiks `no gate and no cards within` | `FAIL` | `''` | helpers `:248` |
| – | każdy inny tekst, `''`, `$null` | `FAIL` | `''` | wpis (b): bez domyślnego powodu |

`Message` jest `''` dla wierszy 1-15. Dla tekstu spoza tabeli: `the stop text is not in the table of Get-StopReason: '<text>'` (pusty i `$null` dają `''` w cudzysłowie). Wiersze 1-8 mają wynik `COULD-NOT-RUN`, bo to zasób, którego zabrakło (wpis (b), AD-21: Lead ponawia `limit`, `no-session`, `no-profile`, `busy`). Teksty bez powodu w kopiach (m.in. `stand-in requested`, `the gate has {N} tile(s)...`, `a skip or next-episode button is showing...`, `no title with {N} s left...`, `F1/F4/F5/M1: ... (foreground lock)`, `Moonlight.exe not found`, `no moonlight entry ...`, `the profile gate is still showing...`, `no progress-card...`) nie dostają wiersza: dają `FAIL` jako nieznane, a ich powód rozstrzyga wpis 22 (decyzja z 2026-12-12 we wpisie). Teksty, które checki dziś podają z jawnym powodem przez `Stop-CouldNotRun -StepReason` (`no profile to copy: ...`, `{profile} is in use; ...`, `MediaStation is already running; ...`), nie są w kopiach reguły, więc nie dostają wiersza; wiersz 7 i tak pasuje do `port {N} is already listening; free it and retry`. Uwaga dla wpisów 2 i 3: tekst bez wiersza po przejściu na `Get-StopReason` daje `FAIL`, nie dzisiejsze `NOT-APPLICABLE`.

**`Write-UnfinishedSteps -Steps <string[]> -Ledger <HashSet[string]> [-InProgress <string>] [-Reason <string>]`** (`-Steps` i `-Ledger` obowiązkowe). Najpierw sprawdza wszystko, potem drukuje: `-InProgress` niepusty spoza `-Steps` rzuca; dla każdego kroku `Get-StepFieldProblems -Id <krok> -Result COULD-NOT-RUN -Reason <Reason>` (zły id kroku albo niepusty powód spoza listy) z problemem rzuca; wszystkie z prefiksem `Write-UnfinishedSteps:` i bez żadnej linii. Potem dla każdego kroku z `-Steps` w kolejności, którego nie ma w `-Ledger`: krok `-InProgress` dostaje `FAIL`; każdy inny `COULD-NOT-RUN -Reason <Reason>`, a przy pustym `-Reason` dostaje `FAIL` (AD-22: „kroki po nim to `COULD-NOT-RUN` z powodem z listy albo `FAIL`”; decyzja (auto), etap planu, 2026-12-12: funkcja nigdy nie drukuje `COULD-NOT-RUN` bez powodu). Każda linia przez `Write-StepResult ... -Ledger $Ledger`. `-InProgress` nazywa krok, który nie dostał tego, na co czekał (porażka produktu); przy zasobie, którego zabrakło, wywołujący daje `''` (jak `Stop-CouldNotRun` w kopiach). Krok `NOT-APPLICABLE` po zatrzymaniu (np. `no-hardware`) wywołujący drukuje sam `Write-StepResult`; funkcja tego nie robi (wpis (c) mówi tylko o `FAIL` i `COULD-NOT-RUN`).

**Przypadki bramki** (nowe nazwy, po `:1766`):
- `step-reason-mode-default`: `& (Get-Module MediaStation.Checks) { $script:StepReasonRequired }` jest `$false` (typ bool). Ujemny: mutacja w Manual checks.
- `write-step-result-reason-optional`: tryb domyślny; pusty powód przy `NOT-APPLICABLE` i `COULD-NOT-RUN` drukuje `STEP 1 NOT-APPLICABLE` i `STEP 2 COULD-NOT-RUN`; `Get-StepLineProblems -Lines <te linie> -Steps 1,2` daje 0 problemów; ta sama para z `-RequireReason` daje 2 problemy (ujemny).
- `write-step-result-require-reason`: z `-RequireReason`: pusty powód przy `NOT-APPLICABLE` i `COULD-NOT-RUN` rzuca z prefiksem `Write-StepResult:` i drukuje 0 linii; `-Reason dark` rzuca; `-Reason limit` i `-Reason no-hardware:hdcp` drukują linię, którą `Get-StepLineProblems -RequireReason` przyjmuje; `PASS` i `FAIL` bez powodu drukują linię (ujemny: tryb nie psuje PASS i FAIL).
- `write-step-result-require-reason-setting`: w `try` ustaw `$script:StepReasonRequired = $true`, w `finally` przywróć `$false`; `Write-StepResult` bez przełącznika z pustym powodem rzuca; `Get-StepLineProblems` bez przełącznika na `STEP 1 NOT-APPLICABLE` daje 1 problem; po `finally` ten sam `Write-StepResult` drukuje linię (ujemny: przywrócenie działa).
- `write-step-result-bad-reason-required`: `-Reason dark`, `no-hardware:`, `No-Hardware:hdcp` przy `-RequireReason` rzucają i nic nie drukują (powód spoza listy w obu trybach; tryb domyślny pokrywa `write-step-result-bad-reason`).
- `get-stop-reason-table`: tablica par (tekst przykładowy, wynik, powód) z jednym wpisem na każdy wiersz 1-15, z realnym tekstem z checków (np. `the Netflix limit screen is showing: too many screens in use`, `limit was seen at the start: too many screens in use`, `no Netflix session in profiles\netflix: the copy shows the login page`, `foreground.lock still held after 30 minutes`, `port 9222 is already listening; free it and retry`, `no pageHello within 30s: the page state is unreadable`, `no gate and no cards within 20s (last screen: gate)`); każdy wynik i powód równe (`-ceq`), `Message` pusty; każda para `NOT-APPLICABLE`/`COULD-NOT-RUN` przechodzi `Write-StepResult -RequireReason` bez wyjątku. Ujemne: `no pageHello ...` daje `FAIL`, nie `NOT-APPLICABLE`; `stand-in requested`, `''`, `$null` i `The Netflix limit screen is showing` (wielka litera) dają `FAIL`, powód `''`, `Message` niepusty i zawiera tekst.
- `write-unfinished-steps`: wiersze I/O z prefiksem `Write-UnfinishedSteps` (krok w toku i powód; bez kroku w toku; bez powodu; zły powód; krok w toku spoza listy; tryb włączony ustawieniem z `finally`). Dla wiersza „krok w toku i powód” linie z ledgera (wcześniejsza `STEP a PASS` plus nowe) przechodzą `Get-StepLineProblems -RequireReason -Steps a,b,c,d` z 0 problemów.

## Verification

**Commands:**
- `& "$env:SystemRoot\System32\WindowsPowerShell\v1.0\powershell.exe" -NoProfile -NonInteractive -ExecutionPolicy Bypass -File tools/check-checks-module.ps1 -NoDesktop` -- expected: exit 0; `CASE PASS` dla `import`, `single-source` i siedmiu nowych przypadków; żaden `CASE FAIL`.
- `pwsh -NoProfile -NonInteractive -ExecutionPolicy Bypass -File tools/check-checks-module.ps1 -NoDesktop` -- expected: jak wyżej w PowerShell 7.
- Ten sam bieg (PowerShell 7) na `463cdf17` w osobnym folderze (`git worktree add` w `%TEMP%`, usunięty po biegu) i porównanie zbiorów nazw `CASE` -- expected: lista bazy ⊂ lista gałęzi, te same wyniki; nowe tylko siedem nazw.
- `dotnet test --filter "Category!=Desktop"` -- expected: 0 czerwonych (zmiana nie dotyka .NET; baza `DOTNET 6417/0/0`).
- `tools/run-gates.ps1` w tle, limit czasu ≥ 45 min, czekanie na koniec w tej samej turze -- expected: `GATE PASS`, `DOTNET` z 0 czerwonych, `MAP covered=33 live-only=252 gap=0` (albo `covered` ≥ 33, `gap=0`).
- `git diff --stat 463cdf1780ad7b6e15fa824f058fa2ffedb70789 -- tools` -- expected: tylko `tools/MediaStation.Checks.psm1` i `tools/check-checks-module.ps1`.
- Pełne wyjście każdego biegu testów do logu w `%TEMP%\mediastation-briefs\` (nazwa z briefu etapu dev); w planie: ścieżka, kod wyjścia, commit, nazwa każdego czerwonego testu.

**Manual checks (if no CLI):**
- Mutacja 1: domyślnie `$script:StepReasonRequired = $true` w module → bieg `check-checks-module.ps1 -NoDesktop` (PowerShell 7) daje `CASE FAIL step-reason-mode-default` (i czerwień istniejących przypadków z pustym powodem); cofnij, `git diff` czysty w tej linii.
- Mutacja 2: wiersz 1 tabeli z wynikiem `NOT-APPLICABLE` → `CASE FAIL get-stop-reason-table`; cofnij.
- Mutacja 3: `Write-UnfinishedSteps` przy pustym `-Reason` drukuje `COULD-NOT-RUN` bez powodu → `CASE FAIL write-unfinished-steps`; cofnij.
- Zapisz w Implementation Notes każdą mutację z wynikiem i potwierdzeniem cofnięcia.

**Live (not-applicable: live checks off):**
- Brak pozycji żywych: wpis nie zmienia żadnego checku ani kroku żywego checku; `not-applicable`, powód `live checks off`.

## Auto Run Result

Dev stage of `bmad-build-auto` (`6.1 full`), re-drive, machine ALDER, 2026-12-12. Final status `built`. Base `211cf37f` is an ancestor of HEAD.

**Summary.** The checks module has the mode "reason required" (off by default: `$script:StepReasonRequired = $false` and `-RequireReason`), `Get-StopReason` (the 15-row table "stop text → result and reason") and `Write-UnfinishedSteps` (the shared write of the steps with no line after a stopped run). No check changed.

**Files changed**
- `tools/MediaStation.Checks.psm1`: the setting, the switch on three functions, the two new functions and their export.
- `tools/check-checks-module.ps1`: the two names in `$moved`; seven new cases and two test helpers.
- This plan.
Commits: `fcfee88e` (module and first cases), `ebe36a3d` (case `step-reason-mode-default` moved before the STEP cases), `70ee3e3b` and `7222f5be` (plan: review state and triage log), and the Finalize commit of this plan.

**Review (thorough, four lenses: blind-hunter, edge-case-hunter, verification-gap, intent-alignment).** 21 findings: high 0, medium 0, low 12, false 9, maybe-false 0. Patches applied: 0. Deferred: 0 (no DW entry). Rejected: all 21, each with its reason in the Review Triage Log (the `low` ones are cosmetic or are the plan's own decisions: no public setter, FAIL with no reason, ordinal prefixes as in the copies; the `false` ones are refuted there).

**Follow-up review recommendation:** `false` (no patched entry).

**Verification.** `tools/run-gates.ps1`: `GATE PASS`; `DOTNET passed=6417 failed=0 skipped=0`; `MAP covered=33 live-only=252 gap=0`. `check-checks-module.ps1 -NoDesktop` exit 0 in PowerShell 5.1 and 7; 235 `CASE` lines against 228 on `463cdf17`, none lost, 7 new `CASE PASS`. `dotnet test --filter "Category!=Desktop"` exit 0. Three mutations each turned the intended case red and were reverted. Commands, exit codes, commits and log paths are in the Implementation Notes. Live items: `not-applicable`, reason `live checks off` (and `verification stage off`).

**Residual risks.** (1) The 15 rows of `Get-StopReason` come from the seven copies and the ticket's text, and no check calls the function yet: entries 2, 3 and 22 move the callers, and a text without a row gives `FAIL` there, not today's `NOT-APPLICABLE` (the note is in Design Notes). (2) The mode is off by default; entry 22 turns it on. (3) The gate run waited about 20 min for the gate mutex of another session; this is not a failure of the change.