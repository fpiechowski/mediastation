---
title: 'Bramka: FAIL kroku przy rekordzie CASE FAIL i nagłówek zgodny z raportem'
type: bugfix
ticket: 29
created: '2026-12-05'
status: built
baseline_revision: '392aa434290c2cce29a7b546e90932851fa90899'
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

**Problem:** W `tools/run-gates.ps1` linia `CASE FAIL` nie daje porażki kroku `selftests` ani kroku czystego checku; porażkę daje tylko kod wyjścia, zła linia, powtórzona linia albo pominięcie (retro D1). Self-test, który zgubi licznik porażek i wyjdzie z kodem 0, daje więc `RUNNER selftest failed=1` i `GATE PASS`. Nagłówek skryptu (linie 9 i 102) mówi „exit 0 tylko, gdy żaden test nie był pominięty” i „`skipped=0`”, a zielona bramka drukuje `RUNNER check ... skipped=30` (retro D6).

**Approach:** Krok `selftests` i krok czystego checku dają FAIL, gdy rekordy `cases.jsonl` z tego kroku mają wynik `FAIL`, także przy kodzie wyjścia 0, tak jak Vitest i node (`Get-ResultProblems`). Self-test bramki dostaje jeden przypadek z `CASE FAIL` przy kodzie 0 w obu rodzajach kroków. Nagłówek opisuje warunek kodu 0 bez „żaden test nie był pominięty” i bez `skipped=0` oraz wymienia dozwolone pominięcia (`-NoDesktop`, `deferred DW-409`). Test tekstu bramki pilnuje nowego brzmienia.

## Boundaries & Constraints

**Always:**
- Reguła działa na rekordach, które krok sam zapisuje do `cases.jsonl` (wynik `Get-CaseRecords` dla tego kroku), nie na całym pliku: czyste checki dopisują do wspólnego pliku, a każdy krok ma oceniać tylko swoje rekordy.
- Problem idzie przez tę samą ścieżkę co inne problemy kroku (`$caseProblems`, `Join-Problems`): krok ma FAIL z powodem, inne kroki i bramka biegną dalej. Format powodu: `<miejsce>: the case "<przypadek>" failed`, gdzie `<miejsce>` to nazwa pliku `.out.txt` (krok `selftests`) albo nazwa kroku (czysty check), tak jak w istniejących komunikatach `is skipped`.
- Linia `CASE FAIL` przy kodzie różnym od 0 nadal daje FAIL (powód ma wtedy `exit code <n>` i nową linię problemu).
- `tools/run-gates.ps1` zostaje ASCII, CRLF, bez BOM. Kod i komentarze po angielsku, ASD-STE100. Pliki testów C# zostają ASCII, CRLF.
- Nowy przypadek self-testu jest czerwony na kodzie sprzed zmiany reguły (test najpierw). Plan zapisuje nazwę przypadku i komunikat asercji z tego biegu.

**Never:**
- Bez nowego kroku bramki i bez wiersza w `$stepTable` (brief: wpływ na czas bramki brak). Bez zmiany kodów wyjścia checków, formatu linii raportu (`RUNNER`, `CHECKS`, `GATE`) i warunku `GATE PASS` w ciele głównym.
- Bez zmiany liczby przypadków self-testu poza jednym nowym przypadkiem. Bez zmian w `tools/run-all-check-selftests.ps1`, w checkach i w `tools/MediaStation.Checks.psm1`.
- Bez zmian w architekturze (AD-20, AD-22), ADR, `AGENTS.md`, `_bmad/custom/`, `.github/`. Bez naprawy DW-429, DW-430, DW-431, DW-432, DW-433.
- Bez pól `tracker_id`/`remote` i bez narzędzi trackera; opis ticketu bez zmian; `hitl = false`.
- Bez żywego checku, aplikacji, Edge z oknem i konta Netflix; testy .NET tylko z `--filter "Category!=Desktop"`.

## I/O & Edge-Case Matrix

| Scenario | Input / State | Expected Output / Behavior | Error Handling |
|----------|--------------|---------------------------|----------------|
| zielona bramka | prawdziwa bramka; wszystkie rekordy `cases.jsonl` to `PASS` albo dozwolony `SKIP` (ALDER, 3.28: `RUNNER selftest failed=0`, `RUNNER check failed=0 skipped=30`) | bez zmiany: `GATE PASS`, kod 0 | — |
| `CASE FAIL` przy kodzie 0 (nowy przypadek `case-fail-exit-zero`) | zaślepka `selftests`: w `check-netflix-pause-7.out.txt` dodatkowa linia `CASE FAIL stub-selftest-fail`, kod 0; zaślepka `check-dpad-verdict [5.1]`: `CASE FAIL stub-case` w miejscu `CASE PASS stub-case`, kod 0 | `FAIL selftests ` z powodem `check-netflix-pause-7.out.txt: the case "stub-selftest-fail" failed`; `FAIL check-dpad-verdict [5.1] ` z powodem `check-dpad-verdict [5.1]: the case "stub-case" failed`; `RUNNER selftest passed=2 failed=1 skipped=0`; `RUNNER check passed=13 failed=1 skipped=30`; `CHECKS runs=14 failed=1 desktopExcluded=16 deferred=14`; `GATE FAIL`; kod różny od 0 | brak tekstu `exit code` (FAIL pochodzi z rekordu, nie z kodu); `PASS check-dpad-verdict [7] `; brak `FAIL dotnet-test` |
| `CASE FAIL` przy kodzie 1 (przypadek `pure-fail`, bez zmiany wejścia) | zaślepka `check-dpad-verdict [7]`: `CASE FAIL stub-case`, kod 1 | jak dziś: `FAIL check-dpad-verdict [7]`, `CHECKS ... failed=1`, `GATE FAIL`; powód ma teraz też linię `the case "stub-case" failed` | — |
| przed zmianą reguły (dowód czerwieni) | przypadek `case-fail-exit-zero` dodany, reguła jeszcze nie | `FAIL selftest case-fail-exit-zero: exit 0, ...` z problemami `expected an exit code other than 0`, `missing: FAIL selftests `, `missing: FAIL check-dpad-verdict [5.1] `, `missing: GATE FAIL`, `unexpected: GATE PASS`; `SELFTEST FAIL (49 cases)` | zapis w planie |

</intent-contract>

## Code Map

Numery linii na `392aa434290c2cce29a7b546e90932851fa90899`. Maszyna planu: ALDER (`ALDER`, płyta B760 Pro RS/D4, model B760 Pro RS/D4, Windows 11 Home).

- `tools/run-gates.ps1` (1396 linii, ASCII, CRLF, bez BOM):
  - `.SYNOPSIS` linia 9: „... exits 0 only when every step passes and no test was skipped.” — zastąpić (Design Notes).
  - `.DESCRIPTION`: akapit inwentarza, opis `cases.jsonl` 71–75 (dopisać zdanie o regule `CASE FAIL`, wzór: zdanie o złej i powtórzonej linii w 73–75); akapit „Skips of every runner” 86–91 (bez zmiany treści o pominięciach); akapit „Report:”, linia 102: „Exit code 0 = every step PASS, failed=0 and skipped=0; 1 = anything else.” — zastąpić (Design Notes).
  - `$casePassFailPattern` 179, `$caseSkipPattern` 180: bez zmian.
  - `Get-CaseRecords` 325–353: zwraca `Records`, `Problems`, `Skips`. Dodać `Fails` (lista nazw przypadków z wynikiem `FAIL`, w kolejności linii; przypadek powtórzony już jest problemem i nie wchodzi do rekordów, więc nie wchodzi też do `Fails`).
  - `Get-ResultProblems` 388–395: wzór reguły dla Vitest i node (bez zmian).
  - `Invoke-GateStep` 811: blok `selftests` 880–915 (pętla po `*.out.txt` 899–909: obok pętli `$found.Skips` w linii 906 dodać pętlę `$found.Fails` → `$caseProblems`); blok `if ($Step.Pure)` 936–956 (obok pętli `$found.Skips` 943–946 dodać pętlę `$found.Fails` → `$caseProblems`). `Write-StepVerdict` 781 drukuje powód pod linią `FAIL <krok>`.
  - `Get-StubScript` 557: gałąź `selftests` 609–627 (zmienna `$extra` 616: dodać wariant dla `case-fail-exit-zero` w edycji `7`: `, 'CASE FAIL stub-selftest-fail'`); gałąź czystego checku 653–676 (dodać `elseif` przed `else` w linii 660: `case-fail-exit-zero` i `check-dpad-verdict [5.1]` → `CASE FAIL stub-case`; kod zostaje 0).
  - `Invoke-SelfTest` 1120, tablica `$cases` 1124–1198 (48 przypadków): wzór `case-skip` 1171 i `pure-fail` 1140. Nowy przypadek po `no-deferred-line` (1175) albo na końcu. Asercje w 1240–1315 (`expected an exit code other than 0` w 1252, `SELFTEST` w 1315): `expected an exit code other than 0`, `missing: <tekst>`, `unexpected: <tekst>`, linia `FAIL selftest <case>: exit <n>, <ostatnia linia>`.
  - Ciało główne 1351–1388 (werdykt 1386–1388): bez zmian.
- `tests/MediaStation.Core.Tests/RunGatesScriptTests.cs` (397 linii): wzory `The_self_test_has_the_cases_of_the_DOTNET_SDK_line` 110–118 (`Assert.Single` na `Name = '<case>'`), `ReadScript` 376, `FunctionBody` 365. Nie ma dziś testu nagłówka.
- `tests/MediaStation.Core.Tests/RunGatesSelfTestTests.cs` (111 linii): `MinimumCases = 48` (linia 16) i komentarz z historią liczby przypadków (14–15).
- Konsumenci (tylko czytani): `_bmad/custom/fp-lead-core.toml` `merge_checks` (ostatnia linia `GATE PASS` i kod 0), `tools/test-coverage-map.ps1 -InventoryDir` (czyta `cases.jsonl`; format rekordów bez zmian).

## Tasks & Acceptance

**Execution:**
- [x] `tools/run-gates.ps1` (`Get-StubScript`, `Invoke-SelfTest`) -- NAJPIERW: zaślepki i przypadek `case-fail-exit-zero` wg I/O Matrix (`Exit = 'nonzero'`; `Has`: `FAIL selftests `, `the case "stub-selftest-fail" failed`, `FAIL check-dpad-verdict [5.1] `, `the case "stub-case" failed`, `PASS check-dpad-verdict [7] `, `RUNNER selftest passed=2 failed=1 skipped=0`, `RUNNER check passed=13 failed=1 skipped=30`, `CHECKS runs=14 failed=1 desktopExcluded=16 deferred=14`, `GATE FAIL`; `Not`: `exit code`, `FAIL dotnet-test`, `FAIL check-dpad-verdict [7]`, `GATE PASS`; `FileHas` rekordu `"runner":"check","check":"check-dpad-verdict","edition":"5.1","case":"stub-case","result":"FAIL"`), komentarz nad przypadkiem (ticket 3.29, retro D1). Potem jeden bieg `pwsh -NoProfile -File tools/run-gates.ps1 -SelfTest` na tym stanie: oczekiwany `FAIL selftest case-fail-exit-zero` i `SELFTEST FAIL (49 cases)`, reszta `PASS`; zapisać w planie nazwę przypadku i komunikaty asercji -- verify (1), czerwień przed zmianą.
- [x] `tools/run-gates.ps1` (`Get-CaseRecords`, `Invoke-GateStep`) -- `Fails` w `Get-CaseRecords`; w bloku `selftests` i w bloku `Pure` każdy element `Fails` to problem `<miejsce>: the case "<przypadek>" failed` w `$caseProblems`; komentarze (ticket 3.29, retro D1, „like Vitest and node”) -- verify (1), zieleń po zmianie.
- [x] `tools/run-gates.ps1` (nagłówek) -- linia 9 i 102 wg Design Notes; w opisie `cases.jsonl` (71–75) jedno zdanie: rekord `FAIL` kroku to FAIL tego kroku, także przy kodzie 0 -- verify (3).
- [x] `tests/MediaStation.Core.Tests/RunGatesScriptTests.cs` -- nowy test `The_header_names_the_allowed_skips_and_no_longer_asks_for_no_skip_at_all`: tekst bloku pomocy (od początku pliku do pierwszej linii `#>`) nie zawiera `no test was skipped` ani `skipped=0`; zawiera zdanie kodu wyjścia z Design Notes (literał od `Exit code 0 = every step PASS` do `1 = anything else.` jako jeden `Assert.Contains`, po złączeniu linii pomocy przez usunięcie `\r`, `\n` i wcięć: patrz Design Notes) oraz `-NoDesktop` i `deferred DW-409` w tym zdaniu. Nowy test `The_self_test_has_the_case_of_a_CASE_FAIL_line_with_exit_code_0`: `Assert.Single` na `Name = 'case-fail-exit-zero'` oraz literał `the case "{1}" failed` w skrypcie dokładnie 2 razy (blok `selftests` i blok `Pure`) -- verify (3).
- [x] `tests/MediaStation.Core.Tests/RunGatesSelfTestTests.cs` -- `MinimumCases = 49`, komentarz: „ticket 3.29: one new case (case-fail-exit-zero)” na początku historii -- dolna granica liczby przypadków.
- [x] Ten plan -- zapis poleceń, kodów wyjścia, commitów, liczby testów, czasu `-SelfTest` i ścieżek logów w `## Verification` -- verify (2), (4).

**Acceptance Criteria:**
- Given stan z przypadkiem `case-fail-exit-zero` i bez nowej reguły, when biegnie `pwsh -NoProfile -File tools/run-gates.ps1 -SelfTest`, then wyjście ma `FAIL selftest case-fail-exit-zero` i `SELFTEST FAIL (49 cases)`, a plan zapisuje nazwę przypadku i komunikaty asercji (co najmniej `expected an exit code other than 0` i `missing: FAIL selftests `).
- Given gałąź z całą zmianą, when biegnie `tools/run-gates.ps1 -SelfTest` w Windows PowerShell 5.1 i w `pwsh` 7, then każdy bieg kończy się kodem 0 i linią `SELFTEST PASS (49 cases)`, z liniami `PASS selftest case-fail-exit-zero`, `PASS selftest pure-fail`, `PASS selftest case-skip` i `PASS selftest all-pass`.
- Given ta sama gałąź, when czytać blok pomocy `tools/run-gates.ps1` (`Get-Help` albo plik), then nie ma w nim `no test was skipped` ani `skipped=0`, a zdanie kodu wyjścia wymienia dozwolone pominięcia `-NoDesktop` i `deferred DW-409` w `check-checks-module`; test `The_header_names_the_allowed_skips_and_no_longer_asks_for_no_skip_at_all` jest zielony.
- Given ta sama gałąź, when biegnie `dotnet test --filter "Category!=Desktop"` (cała solucja, raz), then kod 0, 0 czerwonych, 0 pominiętych, a dwa nowe testy `RunGatesScriptTests` są wśród wykonanych.
- Given ta sama gałąź na ostatnim commicie kodu, when bramka biegnie raz ze świeżym `-Ref`, then ostatnia linia to `GATE PASS`, kod 0, `RUNNER selftest ... failed=0`, `RUNNER check ... failed=0 skipped=30` (dozwolone pominięcia nadal nie dają FAIL).
- Given ta sama gałąź, when sprawdzić bajty i diff, then `tools/run-gates.ps1` i oba pliki testów tylko ASCII, bez BOM, CRLF; parser PowerShell bez błędów; `git diff 392aa434290c2cce29a7b546e90932851fa90899 --stat` pokazuje tylko `tools/run-gates.ps1`, dwa pliki testów i ten plan.

## Implementation Notes

Dev 3.29, 2026-12-05, maszyna ALDER (`ALDER`, płyta B760 Pro RS/D4, Windows 11 Home). Baza `392aa434290c2cce29a7b546e90932851fa90899`; `git merge-base --is-ancestor` kod 0.

- Kolejność: czerwień najpierw. Dodano zaślepki (`Get-StubScript`: gałąź `selftests`, edycja `7`, `CASE FAIL stub-selftest-fail`; gałąź czystego checku, `check-dpad-verdict [5.1]`, `CASE FAIL stub-case`, kod 0) i przypadek `case-fail-exit-zero` bez reguły. Potem `Get-CaseRecords` zwraca `Fails`, a bloki `selftests` i `Pure` w `Invoke-GateStep` dodają problem `<miejsce>: the case "<przypadek>" failed` do `$caseProblems`.
- Nagłówek: linia 9 i zdanie kodu wyjścia (dawna linia 102) wg Design Notes (dev użył dokładnie brzmienia z Design Notes, zdanie kodu wyjścia w jednej linii); w opisie `cases.jsonl` jedno nowe zdanie o rekordzie `FAIL`.
- Testy C#: `The_self_test_has_the_case_of_a_CASE_FAIL_line_with_exit_code_0` i `The_header_names_the_allowed_skips_and_no_longer_asks_for_no_skip_at_all` w `RunGatesScriptTests.cs`; `MinimumCases = 49` i komentarz w `RunGatesSelfTestTests.cs`.
- Niespodzianka (narzędzie): dwa razy `Edit` obciął końcową spację w tekście zamiennym (`$seen =New-Object`, `Seed =the state`). Przegląd (Blind Hunter, Edge Case Hunter, Verification Gap, Intent Alignment) znalazł to; poprawione w commicie `e4d143d`. Sprawdzono bajty po poprawce: ASCII, CRLF, bez BOM.
- Czerwień przed zmianą reguły: wyjście `RUNNER selftest passed=2 failed=1 skipped=0` było już w starym kodzie (rekord `FAIL` liczy się w `RUNNER`); brakowało tylko `FAIL <krok>` i `GATE FAIL`. To zgodne z retro D1 (`RUNNER selftest failed=1` i `GATE PASS`).
- Pełna bramka (`run-gates.ps1` bez `-SelfTest`) nie biegła: brief etapu tego zakazuje, Epic Lead uruchamia bramkę scalania. Brak nowego wpisu `deferred-work.md` (żaden `DW-NEW-3.29-<k>`).

## Plan Change Log

## Review Triage Log

### 2026-12-05 — Review pass
- verdicts: 19 findings — high 0, medium 0, low 15, false 4, maybe-false 0
- findings:
  - `[low]` `[patch]` Blind Hunter: `$seen =New-Object` i `Seed =the state` — przypadkowa zmiana białych znaków w dwóch istniejących liniach — Edit obciął końcową spację; przywrócone w `e4d143d`.
  - `[false]` `[reject]` Blind Hunter: powód „the case ... failed” pojawia się też przy kodzie różnym od 0 (`pure-fail`) — to jest wymaganie macierzy I/O (wiersz 3: „powód ma teraz też linię `the case "stub-case" failed`”); `pure-fail` biegnie i jest `PASS` w obu edycjach.
  - `[low]` `[reject]` Blind Hunter: brak pokrycia edycji 5.1 samego self-testu i edycji 7 czystego checku w jednym przypadku — plan wybrał jeden przypadek na oba rodzaje kroków (Design Notes, `(auto)`); dodatkowe przypadki zmieniają liczbę przypadków poza granicę „jeden nowy”.
  - `[low]` `[reject]` Blind Hunter: oczekiwane teksty z liczbami (`passed=13`, `skipped=30`) i testy tekstu skryptu są kruche — ten sam wzór mają sąsiednie przypadki (`no-deferred-line`); plan wprost każe użyć tych liczb.
  - `[low]` `[reject]` Blind Hunter: nowa reguła nie jest w zdaniach kodu wyjścia nagłówka — jest w akapicie `cases.jsonl` (plan, zadanie 3); zdanie kodu wyjścia mówi „every step PASS”, a krok z `CASE FAIL` nie jest PASS.
  - `[false]` `[reject]` Blind Hunter: test cytuje D6, a skrypt nie — D6 to poprawka brzmienia nagłówka; ta zmiana jest w liniach 9 i 102; `.github/` i `ci.yml` są poza zakresem (Never).
  - `[false]` `[reject]` Blind Hunter: `Fails` bez testu spójności z rekordami — `Fails` i `Records` powstają w tej samej pętli po `$seen.Add`; powtórzona nazwa idzie do `continue` przed obiema.
  - `[low]` `[patch]` Blind Hunter: niejasny komentarz „the code stays 0 in this branch” — zmieniony na „only the case pure-fail sets the code 1 in this branch” (`e4d143d`).
  - `[low]` `[patch]` Edge Case Hunter: `$seen =New-Object` — jak pierwszy wiersz, ta sama przyczyna; poprawione.
  - `[low]` `[patch]` Edge Case Hunter: `Seed =the state` — jak pierwszy wiersz, ta sama przyczyna; poprawione.
  - `[low]` `[reject]` Edge Case Hunter: `Join-Problems` pokazuje 5 problemów, więc przy ≥5 wcześniejszych powód `CASE FAIL` może zniknąć za „and N more” — krok i tak ma FAIL; kolejność problemów zmienia się tylko przy przeładowaniu, a poprawka (zmiana kolejności) dodaje złożoność.
  - `[low]` `[reject]` Edge Case Hunter: plik `*.out.txt` bez nazwy `<check>-<edition>.out.txt` jest pomijany bez komunikatu — stare zachowanie pętli (też dla pominięć i złych linii), nie ta zmiana; poprawka wymaga nowej reguły.
  - `[low]` `[patch]` Verification Gap: `$seen =New-Object` (Other findings) — ta sama przyczyna co wiersz 1; poprawione.
  - `[low]` `[patch]` Verification Gap: `Seed =the state` (Other findings) — ta sama przyczyna co wiersz 1; poprawione.
  - `[false]` `[reject]` Intent Alignment: reguła czyta rekordy z pamięci (z parsowania logu kroku), a nie z pliku `cases.jsonl` — to decyzja `(auto)` planu (Design Notes): rekordy kroku to dokładnie te, które krok zapisuje; plik jest wspólny.
  - `[low]` `[reject]` Intent Alignment: testy używają zaślepek, nie prawdziwych self-testów — plan wymaga testu bramki na zaślepkach (AC 1, 2); prawdziwe self-testy są w kroku `selftests` pełnej bramki (Epic Lead).
  - `[low]` `[reject]` Intent Alignment: test tekstu sprawdza napisy, nie zachowanie — plan wprost zleca testy tekstu (zadanie 4); zachowanie sprawdza przypadek self-testu.
  - `[low]` `[reject]` Intent Alignment: linia 9 nie ma twierdzenia przypiętego dodatnim testem, a oba zdania używają innych słów o dozwolonych pominięciach — plan przypina tylko zdanie kodu wyjścia; linia 9 ma te same słowa kluczowe (`-NoDesktop`, `deferred DW-409`); słowa różnią się tylko stylem.
  - `[low]` `[patch]` Intent Alignment: dwie przypadkowe zmiany białych znaków poza zakresem — ta sama przyczyna co wiersz 1; poprawione.

## Design Notes

- **Decyzja (2026-12-05 (auto), Plan 3.29): jeden przypadek self-testu na oba rodzaje kroków.** Ticket mówi o „nowym przypadku” (jednym) i o obu krokach (`selftests`, czysty check). Jeden przypadek z dwiema zaślepkami pokrywa obie ścieżki i dodaje jeden bieg dziecka (kilka sekund na edycję).
- **Decyzja (2026-12-05 (auto)): reguła na rekordach kroku, nie na pliku.** Brief i ticket mówią „plik `cases.jsonl` tego kroku”. Czyste checki dopisują do jednego pliku, więc odczyt pliku po kroku przypisałby rekord `FAIL` jednego checku wszystkim następnym. Rekordy, które krok zapisuje (`$found.Records`), są dokładnie rekordami tego kroku w pliku.
- **Decyzja (2026-12-05 (auto)): `Fails` z `Get-CaseRecords`, nie z ponownego parsowania JSON.** Funkcja już zbiera `Skips` tą samą drogą (ticket 3.6); `Fails` ma ten sam kształt (lista nazw).
- **Nagłówek — nowe brzmienie (ASCII, angielski, ASD-STE100):**
  - linia 9: `The script runs the build and test steps, prints one report and exits 0 only when every step passes and the dotnet tests have no failed and no skipped test. The only allowed skips are the cases that check-checks-module leaves out with -NoDesktop (the reasons -NoDesktop and deferred DW-409).`
  - linia 102 (koniec akapitu „Report:”): `Exit code 0 = every step PASS and the line DOTNET has no failed and no skipped test; the allowed skips of check-checks-module (the reasons -NoDesktop and deferred DW-409, counted in the line RUNNER check) do not change it; 1 = anything else.`
  - Test tekstu porównuje to zdanie po złączeniu linii bloku pomocy (`\r` i `\n` z wcięciem zamienione na jedną spację), bo dev może złamać je na dwie linie. Dev może zmienić słowa, gdy zachowa: brak `no test was skipped` i `skipped=0`, obecność `-NoDesktop` i `deferred DW-409` w zdaniu `Exit code 0 = ...`; test i nagłówek mają wtedy to samo brzmienie.
- **Szkic zmian w `Invoke-GateStep`** (obie pętle obok pętli `Skips`):

  ```powershell
  # Ticket 3.29 (retro D1): a CASE FAIL record is a FAIL of this step, also when the exit code is 0 (like Vitest and node).
  foreach ($failedCase in $found.Fails) { $caseProblems.Add(('{0}: the case "{1}" failed' -f $outFile.Name, $failedCase)) }
  # in the Pure block: -f $Step.Name, $failedCase
  ```

- **Czas:** bramka bez nowego kroku. `-SelfTest` +1 bieg dziecka (szacunek: 5–8 s na edycję); krok `dotnet-test` rośnie o ten czas przez `RunGatesSelfTestTests` (jeden bieg `pwsh`). Skrócenie tego testu to ticket 3.30. Plan zapisuje czas `-SelfTest` obu edycji po zmianie.

## Verification

**Commands:**
- `pwsh -NoProfile -File tools/run-gates.ps1 -SelfTest` na stanie z przypadkiem i bez reguły (całe wyjście do `%TEMP%\mediastation-briefs\3.29-dev-selftest-red.log`) -- expected: `FAIL selftest case-fail-exit-zero`, `SELFTEST FAIL (49 cases)`, kod różny od 0; zapisać komunikaty asercji.
- `powershell -NoProfile -ExecutionPolicy Bypass -File tools/run-gates.ps1 -SelfTest` i `pwsh -NoProfile -File tools/run-gates.ps1 -SelfTest` po zmianie (logi `%TEMP%\mediastation-briefs\3.29-dev-selftest-51-<k>.log` i `...-7-<k>.log`) -- expected: kod 0, `SELFTEST PASS (49 cases)` w każdej edycji; zapisać czas biegu.
- `dotnet test --project tests/MediaStation.Core.Tests/MediaStation.Core.Tests.csproj --filter "Category!=Desktop&FullyQualifiedName~RunGatesScriptTests"` (całe wyjście do `%TEMP%\mediastation-briefs\3.29-dev-test-<k>.log`) -- expected: kod 0, 0 czerwonych; zapisać liczbę testów i nazwy dwóch nowych.
- `dotnet test --filter "Category!=Desktop"` (cała solucja, raz; całe wyjście do `%TEMP%\mediastation-briefs\3.29-dev-test-<k>.log`) -- expected: kod 0, 0 czerwonych, 0 pominiętych; zapisać liczby i nazwy czerwonych, gdy są.
- `pwsh -NoProfile -File tools/run-gates.ps1 -Ref 3.29-dev-<k>` raz, na ostatnim commicie kodu, gdy brief etapu na to pozwala (inaczej zostaje dla Epic Leada); całe wyjście do `%TEMP%\mediastation-briefs\3.29-dev-gate-<k>.log`; świeży `-Ref` przy każdym biegu (DW-421); `FAIL gate-mutex` = could-not-run (nie czerwień), wtedy nowy `-Ref` -- expected: `GATE PASS`, kod 0, `RUNNER selftest ... failed=0`, `RUNNER check ... failed=0 skipped=30`.
- `pwsh -NoProfile -Command '$e=$null; [void][System.Management.Automation.Language.Parser]::ParseFile((Resolve-Path tools/run-gates.ps1), [ref]$null, [ref]$e); $e.Count'` -- expected: `0`.
- Bajty: trzy zmienione pliki kodu bez bajtu > 0x7F, bez BOM, każde `\n` po `\r`; `git diff 392aa434290c2cce29a7b546e90932851fa90899 --stat` -- expected: tylko `tools/run-gates.ps1`, `RunGatesScriptTests.cs`, `RunGatesSelfTestTests.cs` i ten plan.

**Zapis biegów (Dev 3.29, ALDER, 2026-12-05).** Commity kodu: `c46e01fb07fd740478f5474dc6445cc6c136406c` (zmiana + testy) i `e4d143d830fb3a8c14666d26d3f0374f7f779b7c` (poprawka z przeglądu: dwie spacje i jeden komentarz). Logi w `%TEMP%\mediastation-briefs\`.
- Czerwień przed zmianą reguły: `pwsh -NoProfile -File tools/run-gates.ps1 -SelfTest` na `a9462a87b3723983f6af77a0604b77d71a13f362` z niezatwierdzonymi zaślepkami i przypadkiem (bez reguły). Kod 1, 308 s, log `3.29-dev-selftest-red.log`. Czerwony przypadek: `case-fail-exit-zero`. Linia: `FAIL selftest case-fail-exit-zero: exit 0, GATE PASS`. Komunikaty asercji: `expected an exit code other than 0`; `missing: FAIL selftests `; `missing: the case "stub-selftest-fail" failed`; `missing: FAIL check-dpad-verdict [5.1] `; `missing: the case "stub-case" failed`; `missing: CHECKS runs=14 failed=1 desktopExcluded=16 deferred=14`; `missing: GATE FAIL`; `unexpected: GATE PASS`; ostatnia linia `RUNNER selftest passed=2 failed=1 skipped=0`. Reszta `PASS`, ostatnia linia `SELFTEST FAIL (49 cases)`. (`RUNNER selftest ... failed=1` było już w starym kodzie: to ten sam objaw co w retro D1.)
- Zieleń po zmianie, na `c46e01f`: `powershell -NoProfile -ExecutionPolicy Bypass -File tools/run-gates.ps1 -SelfTest` kod 0, 301 s, `SELFTEST PASS (49 cases)` (`3.29-dev-selftest-51-1.log`); `pwsh -NoProfile -File tools/run-gates.ps1 -SelfTest` kod 0, 308 s, `SELFTEST PASS (49 cases)` (`3.29-dev-selftest-7-1.log`). Linie `PASS selftest case-fail-exit-zero`, `pure-fail`, `case-skip`, `all-pass` są w obu logach.
- `dotnet test --project tests/MediaStation.Core.Tests/MediaStation.Core.Tests.csproj --filter "Category!=Desktop&FullyQualifiedName~RunGatesScriptTests"` na `c46e01f`: kod 0, total 28, failed 0, skipped 0 (`3.29-dev-test-1.log`). Dwa nowe testy osobno (`--no-build`, filtr po nazwach): kod 0, total 2, failed 0 (`3.29-dev-test-2.log`): `The_self_test_has_the_case_of_a_CASE_FAIL_line_with_exit_code_0`, `The_header_names_the_allowed_skips_and_no_longer_asks_for_no_skip_at_all`.
- `dotnet test --filter "Category!=Desktop"` (cała solucja) na `c46e01f`: kod 0, 324 s, total 6280, failed 0, skipped 0; 0 czerwonych testów (`3.29-dev-test-3.log`).
- Po poprawce z przeglądu, na `e4d143d`: `powershell ... -SelfTest` kod 0, 285 s, `SELFTEST PASS (49 cases)` (`3.29-dev-selftest-51-2.log`); `pwsh ... -SelfTest` kod 0, 305 s, `SELFTEST PASS (49 cases)` (`3.29-dev-selftest-7-2.log`); `dotnet test --filter "Category!=Desktop"` kod 0, 324 s, total 6280, failed 0, skipped 0 (`3.29-dev-test-4.log`). (Drugi pełny bieg tylko dlatego, że kod zmienił się po przeglądzie.)
- Parser PowerShell na `e4d143d`: `pwsh -NoProfile -Command '...ParseFile...; $e.Count'` wypisał `0`.
- Bajty na `e4d143d`: `tools/run-gates.ps1`, `RunGatesScriptTests.cs`, `RunGatesSelfTestTests.cs`: najwyższy bajt 125 (ASCII), bez BOM, 0 samotnych `\n`. `git diff 392aa434290c2cce29a7b546e90932851fa90899 --stat`: tylko te trzy pliki i ten plan.
- Pełna bramka (`tools/run-gates.ps1 -Ref ...`): nie biegła, brief etapu tego zakazuje (bramkę scalania uruchamia Epic Lead). AC 5 zostaje dla niego; reguła nie czerwieni zielonej bramki 3.28 (`RUNNER selftest failed=0`, `RUNNER check failed=0`: brak rekordów `FAIL`), a przypadek `all-pass` jest zielony.

**Live (not-applicable: live checks off):**
- Brak pozycji: ticket nie ma kryterium, które wymaga aplikacji, okna, zrzutu ekranu, logu działającej aplikacji ani żywego checku `tools/check-*.ps1`.

## Auto Run Result

**Plan 3.29 (2026-12-05, ALDER), status `ready-for-dev`** (halt po planowaniu, zgodnie z wywołaniem `3.29 full. Halt after planning.`).

- Trasa `full` (pinned), ryzyko `medium` (jak w tickecie; zmiana werdyktu kroków bramki, ale zielona bramka 3.28 ma `RUNNER selftest failed=0` i `RUNNER check failed=0`, więc nowa reguła jej nie czerwieni).
- Decyzje `(auto)` w Design Notes: jeden przypadek self-testu `case-fail-exit-zero` na oba rodzaje kroków; reguła na rekordach kroku (`Get-CaseRecords` zwraca `Fails`), nie na całym pliku `cases.jsonl`; nowe brzmienie nagłówka (linie 9 i 102).
- Testy: w etapie planu nie biegły (brak zmiany kodu). Baza `392aa434290c2cce29a7b546e90932851fa90899`, drzewo czyste, maszyna ALDER.
- Czas bramki: bez nowego kroku; `-SelfTest` +1 przypadek (szacunek 5–8 s na edycję).
- Bez nowego wpisu `deferred-work.md`. Otwarte DW-429..DW-433 bez zmian (brief).

**Dev 3.29 (2026-12-05, ALDER), status `built`.**

- Zmiana: rekord `CASE FAIL` kroku `selftests` i kroku czystego checku jest FAIL tego kroku także przy kodzie 0 (`Get-CaseRecords` zwraca `Fails`; powód `<miejsce>: the case "<przypadek>" failed`). Nagłówek `tools/run-gates.ps1` opisuje warunek kodu 0 bez „no test was skipped” i bez `skipped=0` i wymienia dozwolone pominięcia (`-NoDesktop`, `deferred DW-409`).
- Pliki: `tools/run-gates.ps1` (reguła, zaślepki, przypadek `case-fail-exit-zero`, nagłówek); `tests/MediaStation.Core.Tests/RunGatesScriptTests.cs` (dwa nowe testy); `tests/MediaStation.Core.Tests/RunGatesSelfTestTests.cs` (`MinimumCases = 49`). Commity: `c46e01fb07fd740478f5474dc6445cc6c136406c`, `e4d143d830fb3a8c14666d26d3f0374f7f779b7c`.
- Przegląd (thorough, 4 soczewki): 19 wyników — low 15, false 4. Łatki: 6 wierszy o jednej przyczynie (dwie spacje obcięte przez narzędzie) i jeden komentarz zaślepki, w `e4d143d`. Odrzucone: 12, z powodami w `## Review Triage Log`. Odroczone: 0.
- Audyt macierzy I/O: wiersz 1 pokrywa `all-pass` (zielony), wiersz 2 `case-fail-exit-zero`, wiersz 3 `pure-fail`, wiersz 4 zapis czerwieni wyżej; każdy przypadek biegł i przeszedł w obu edycjach.
- Wniosek o niezależny przegląd (`followup_review_recommended`): `false`. Łatki: 0 `high`, 0 `medium`, 7 `low` (6 wierszy tej samej przyczyny i komentarz).
- Weryfikacja: polecenia, kody wyjścia i commity w `## Verification`. Pozycje żywe: `not-applicable`, powód `live checks off` / `verification stage off`. Pełna bramka nie biegła (brief).
- Ryzyka: AC 5 (`GATE PASS` pełnej bramki) czeka na bramkę scalania Epic Leada. Powód `CASE FAIL` może zniknąć za „and N more” przy 5 lub więcej problemach kroku (wiersz odrzucony, `low`).
- Nie zmieniano: `deferred-work.md`, pól trackera, `AGENTS.md`, `_bmad/custom/`, `.github/`; DW-429..DW-433 otwarte.
