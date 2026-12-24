---
title: 'Wczesne wyjścia check-osk-netflix drukują linie STEP'
type: bugfix
ticket: '51'
created: '2026-12-23'
status: built
baseline_revision: '828cd76119c23f7d1c1a9b4a095d06ebb4f4c8f1'
route: full
route_source: pinned
risk: low
review: 'thorough'
review_source: 'pinned'
lenses_ran: ['blind-hunter', 'edge-case-hunter', 'verification-gap', 'intent-alignment']
review_loop_iteration: 0
followup_review_recommended: false
context:
  - '_bmad-output/initiative-mediastation-mvp/architecture-mediastation/architecture-mediastation.md'
warnings: []
deferred: []
---

<intent-contract>

## Intent

**Traces:** BUG-01, BUG-02, BUG-03, BUG-04

**Problem:** `tools/check-osk-netflix.ps1` ma dwa wczesne wyjścia bez linii `STEP`: bramkę `-ForegroundApp` z `-Target web` (kod 2) i brak pliku pomocniczego z `check-netflix-dpad/` (kod 1). AD-22 chce jednej linii `STEP` na każdy krok w każdym wyjściu żywego checku (DW-440).

**Approach:** Bramka przechodzi za `$Steps`, odmowę `Test-UnderRunner` i `$stepLedger`, i drukuje `NOT-APPLICABLE not-selected` dla każdego kroku. Pętla dot-source drukuje `FAIL` dla każdego kroku przez `Write-UnfinishedSteps`. Kody wyjścia i teksty zostają.

## Boundaries & Constraints

**Always:**
- Kody wyjścia (2 i 1) i teksty `VERDICT not applicable: -ForegroundApp applies to -Target foreground only` i `missing <ścieżka>` zostają co do znaku.
- Linie `STEP` drukuje tylko moduł (`Write-StepResult`, `Write-UnfinishedSteps`) z ledgerem `$stepLedger`, w kolejności `$Steps`, przed linią `VERDICT` albo `missing`.
- `if (-not (Test-UnderRunner ...)) { exit 2 }` zostaje instrukcją zaraz po `$Steps` (reguła R4 `runner-gate-wiring`, AD-21).
- Bramka stoi przed `Add-Type`, `Set-CheckContext`, preflightem i każdą inną akcją checku.
- Przypadek dziecka działa z `-Manual` i z nieistniejącą ścieżką `MediaStation.exe`. Gdy oczekiwane wyjście nie zadziała, dziecko kończy się na pierwszym sprawdzeniu preflightu. Folder tymczasowy znika w `finally`.
- Oba skrypty mają CRLF i UTF-8 bez BOM (check ma 4 znaki spoza ASCII); `deferred-work.md` ma LF. Po każdej edycji sprawdź `git diff --stat`.

**Never:**
- Zmiana `tools/check-checks-module.ps1`, `tools/MediaStation.Checks.psm1`, `tools/coverage-map.json`, `tools/live-run*`, tekstu AD-21 albo AD-22 (backlog-49, backlog-50 i inne buildy).
- Zmiana kroków scenariuszy OSK, `Get-OskStepResults`, `Write-OskSteps`, `Stop-CouldNotRun` albo oczekiwań innych przypadków niż bramka.
- Lokalne `Write-Host "STEP ..."`; pułapka `trap`; wyjątki przed `try` i brak pliku z `check-osk-netflix/` (kształt DW-431, poza ticketem).
- Żywy check, `tools/live-run.ps1` bez `-SelfTest` albo `-ShowPlan`, aplikacja, Edge z oknem, konto Netflix.

## I/O & Edge-Case Matrix

| ID | Scenario | Input / State | Expected Output / Behavior | Error Handling |
|----|----------|--------------|---------------------------|----------------|
| BUG-01 | bramka | `-Target web -ForegroundApp moonlight -Manual` | 38 × `STEP <id> NOT-APPLICABLE not-selected`, potem `VERDICT not applicable: -ForegroundApp applies to -Target foreground only`; exit 2 | nic innego nie startuje |
| BUG-01 | bramka poza skryptem biegu | te same parametry bez `-Manual` i bez `MS_FOREGROUND_LOCK_OWNER` | zwykła odmowa: 38 × `STEP <id> COULD-NOT-RUN not-under-runner` i jej `VERDICT`; exit 2 (Design Notes) | — |
| BUG-02 | brak pierwszego pliku pętli | kopia `tools/` bez `check-netflix-dpad/helpers.ps1`, `-Target web -Manual` | 38 × `STEP <id> FAIL`, potem `missing ...\check-netflix-dpad\helpers.ps1`; exit 1 | brak `VERDICT`, jak dotąd |
| BUG-02 | brak drugiego pliku pętli | kopia bez `check-netflix-dpad/page-expressions.ps1` | to samo z `page-expressions.ps1` | jak wyżej |
| BUG-03 | inne wejścia | `osk-entry-<powłoka>-web`, `-foreground`, `-foreground-moonlight` | bez zmian: exit 2, własne kroki `COULD-NOT-RUN no-build`, reszta `not-selected` | — |

</intent-contract>

## Code Map

- `tools/check-osk-netflix.ps1:253-257` -- bramka `-ForegroundApp`; stoi przed importem modułu (`:261`) i `$Steps` (`:266`).
- `tools/check-osk-netflix.ps1:266-269` -- `$Steps` (38 kroków), `Test-UnderRunner`, `$OskScenario`, `$stepLedger`. Nowe miejsce bramki: zaraz po `:269`.
- `tools/check-osk-netflix.ps1:543-548` -- pętla dot-source (`helpers.ps1`, `page-expressions.ps1`), `exit 1` w `:546`. Biegnie tylko w `-Target web`.
- `tools/check-osk-netflix.ps1:180-192` -- pomoc „Steps (AD-22)”; zdanie w `:191-192` mówi, że oba wyjścia nie mają linii `STEP` (DW-440).
- `tools/MediaStation.Checks.psm1:2056` `Write-StepResult`, `:2150` `Write-UnfinishedSteps` -- tylko do użycia. Bez `-Reason` druga funkcja daje `FAIL`. Dla `not-selected` rzuca wyjątek (`:2168`): tę linię drukuje wywołujący.
- `tools/check-run-entries.ps1:979-1042` -- `Invoke-EntryWithMissingExe`, `Get-EntrySteps`, `$entryCases`, linia `SKIP` bez `pwsh`, pętla po powłokach. Oczekiwanie bramki z `steps=[]` jest w `:1033`, a komentarz o DW-440 w `:988`.
- `tools/check-run-entries.ps1:45-52` -- pomoc o przypadkach `entry/`.
- `tools/check-run-entries.ps1:919-977` -- przypadki `wiring:` liczą 4 wywołania `Write-OskSteps` i 28 wywołań `Stop-CouldNotRun`. Nie dodawaj żadnego z nich.
- `tools/check-dpad-verdict.ps1:959-1011` -- wzór kopii `tools/` w `%TEMP%` (check, `MediaStation.Checks.psm1`, folder `check-netflix-dpad`) z backlog-42; tylko do odczytu.
- `tools/check-checks-module.ps1:4487-4544` -- reguły R1–R6 `runner-gate-wiring`; tylko do odczytu.
- `_bmad-output/initiative-mediastation-mvp/deferred-work.md:4784-4795` -- wpis DW-440 (`status: open`); wzór zamknięcia: DW-451 (`:4922`, `:4926`).

## Tasks & Acceptance

**Execution:**
- [x] `tools/check-run-entries.ps1` -- zmienić oczekiwanie `web-foregroundapp-gate` na 38 kroków `NOT-APPLICABLE:not-selected` (`Get-EntrySteps @()`); dodać do `$entryCases` przypadki `web-missing-helpers` i `web-missing-page-expressions` na kopii `tools/` bez jednego pliku (Design Notes); poprawić komentarz w `:986-988` i pomoc w `:50-51` -- BUG-01, BUG-02, BUG-03.
- [x] ten plan -- uruchomić `check-run-entries.ps1` na starym checku, zanim check się zmieni; zapisać nazwy czerwonych `CASE FAIL` i ich `got=` -- dowód, że przypadki łapią błąd.
- [x] `tools/check-osk-netflix.ps1` -- przenieść bramkę za `$stepLedger` i wydrukować w niej kroki `not-selected`; w `:546` dodać `Write-UnfinishedSteps -Steps $Steps -Ledger $stepLedger` przed `Write-Host`; poprawić komentarz bramki i zdanie pomocy w `:191-192` -- BUG-01, BUG-02.
- [x] `_bmad-output/initiative-mediastation-mvp/deferred-work.md` -- DW-440: `status: done <data> (backlog-51)` i na końcu wpisu linia `Update <data> (auto), Dev (ticket backlog-51), ran on <maszyna>: ...` z dowodem (commit, nazwy przypadków, czerwone na bazie) -- BUG-04.

**Acceptance Criteria:**
- BUG-01: WHEN `check-osk-netflix.ps1` gets `-Target web -ForegroundApp moonlight` and may run (`-Manual` or the live-run script), the check shall print one line `STEP <id> NOT-APPLICABLE not-selected` for each id of `$Steps`, in its order, before its `VERDICT` line, and exit with 2.
- BUG-02: WHEN one file of the dot-source loop is missing, the check shall print one line `STEP <id> FAIL` for each id of `$Steps`, in its order, before the line `missing <path>`, and exit with 1.
- BUG-03: WHEN `check-run-entries.ps1` runs, every `osk-entry-*` case other than the gate case shall pass with the expected text it has on the base.
- BUG-04: WHEN the ticket ends, DW-440 shall have `status: done` with the date and `backlog-51`, and an `Update` line with the evidence.
- WHEN the changed and new cases run on the check of the base, each shall be `CASE FAIL` because `steps=[]`, not because of a parse error or a timeout.

## Implementation Notes

Dev, ALDER (płyta `B760 Pro RS/D4`), 2026-12-23. Baza builda: `828cd761`. Commit implementacji: `80915437`.

- `tools/check-osk-netflix.ps1`: bramka `-ForegroundApp` stoi za `$stepLedger`, pętla dot-source woła `Write-UnfinishedSteps` przed `missing`. Poprawione zdanie pomocy o obu wyjściach.
- `tools/check-run-entries.ps1`: `Invoke-EntryWithMissingExe` ma parametry `-MissingFile` i `-NoRunner`. Nowe przypadki: `web-missing-helpers`, `web-missing-page-expressions`, `web-foregroundapp-gate-not-under-runner`. Zmienione oczekiwanie: `web-foregroundapp-gate`.
- `deferred-work.md`: DW-440 `done`, linia `Update`.
- Architektura z `context:`: przeczytane AD-21 i AD-22, a nie cały plik (592 KB).
- Czerwony bieg przed zmianą checku (stary check, `828cd761`, obie edycje): exit 1, 6 `CASE FAIL` (`-web-foregroundapp-gate`, `-web-missing-helpers`, `-web-missing-page-expressions`, każdy dla `powershell` i `pwsh`), każdy z `steps=[]`. Po dodaniu przypadku `-not-under-runner` drugi czerwony bieg na checku bazy: exit 1, 8 `CASE FAIL` (też `-web-foregroundapp-gate-not-under-runner`), każdy z `steps=[]`. Logi: `%TEMP%\mediastation-briefs\backlog-51-red-powershell.log`, `backlog-51-red-pwsh.log`.

## Plan Change Log

- 2026-12-23 (auto), Dev: dodany przypadek `web-foregroundapp-gate-not-under-runner`. Powód: wiersz macierzy I/O „bramka poza skryptem biegu” nie miał przypadku. Skutek: self-test ma o 6 przypadków `entry/` więcej niż na bazie, a nie o 4.
- 2026-12-23 (auto), Dev: `test-coverage-map.ps1` bez `-InventoryDir` daje exit 1 i tylko linie `no inventory for runner` (tak działa ten test poza bramką). Dowód `MAPTEST PASS` to drugi bieg z inwentarzem ostatniej bramki bazy.

## Review Triage Log

### 2026-12-23 — Review pass

Diff dla soczewek: `tools/` i `deferred-work.md` od `828cd761`, bez tego planu. Soczewki w kolejności: blind-hunter (1–8), edge-case-hunter (9–10), verification-gap (11–12), intent-alignment (13–18).

- verdicts: 18 findings — high 0, medium 0, low 16, false 2, maybe-false 0
- findings:
  - `[low]` `[reject]` 1. Plik pomocniczy, który się nie parsuje albo rzuca przy ładowaniu, kończy check bez linii `STEP`. — Prawda (`. $borrowedPath` bez ochrony), ale tak było przed zmianą, a ticket nazywa tylko brak pliku (kształt DW-431). To zepsuty checkout; poprawka dodaje `try` i przypadek.
  - `[low]` `[reject]` 2. Brak `check-osk-netflix/foreground.ps1` albo `moonlight-ui.ps1` dalej nie daje linii `STEP` i nie ma wpisu DW. — Prawda, sprzed zmiany, poza ticketem (plan, `Never`). To zepsuty checkout; poprawka dodaje strażników.
  - `[low]` `[patch]` 3. Brak pliku dpad daje `FAIL` także krokom F i M, a pomoc mówi, że kroki scenariusza, który nie biegnie, są NOT-APPLICABLE. — Zachowanie jest wprost z BUG-02; zdanie pomocy dostało wyjątek.
  - `[low]` `[patch]` 4. Komentarze o przypadkach `entry/` są nieaktualne. — Poprawione w obu plikach. Nazwa `Invoke-EntryWithMissingExe` zostaje: każde wywołanie dalej podaje brakujący plik exe.
  - `[low]` `[reject]` 5. Żaden przypadek nie uruchamia bramki z `MS_FOREGROUND_LOCK_OWNER` bez `-Manual`. — Bramka nie czyta, jak check przeszedł odmowę, a regułę zmiennej sprawdzają przypadki `runner-refusal` modułu. Nowy przypadek to więcej niż prosta poprawka.
  - `[low]` `[reject]` 6. Blok `Exit code` nie wymienia złej pary parametrów, odmowy i braku pliku. — Kody i teksty są bez zmian, a blok jest sprzed zmiany; exit 2 „not applicable” i exit 1 `FAIL` pasują, odmowę opisuje `.PARAMETER Manual`.
  - `[low]` `[reject]` 7. Po limicie 120 s kopia drzewa może zostać w `%TEMP%`. — Tylko przy zawieszonym dziecku (przypadek jest wtedy czerwony); poprawka dodaje kod.
  - `[low]` `[patch]` 8. Brak spacji `a =@(` w wierszu `web-missing-helpers`. — Dodana.
  - `[low]` `[reject]` 9. Plik pomocniczy istnieje, ale nie ładuje się. — Jak wiersz 1.
  - `[low]` `[reject]` 10. Brak `foreground.ps1` albo `moonlight-ui.ps1` w `-Target foreground`. — Jak wiersz 2.
  - `[low]` `[reject]` 11. Brak plików `check-osk-netflix/` rzuca błąd bez linii `STEP`. — Jak wiersz 2.
  - `[low]` `[patch]` 12. Komentarz, że bramka stoi przed każdą inną akcją, jest już nieprawdziwy. — Poprawiony.
  - `[low]` `[patch]` 13. Poza skryptem biegu zła para parametrów daje odmowę zamiast `VERDICT` bramki, a zdanie pomocy nie ma tego warunku. — Zachowanie przyjęte decyzją (auto) z 2026-12-23 (AD-21, reguła R4); warunek dopisany w pomocy.
  - `[low]` `[patch]` 14. Dwa wczesne wyjścia inaczej traktują scenariusze niewybrane. — Jak wiersz 3.
  - `[low]` `[reject]` 15. Dozwolona ścieżka przez `MS_FOREGROUND_LOCK_OWNER` nie ma przypadku. — Jak wiersz 5.
  - `[false]` `[reject]` 16. Wspólny helper przypadków `entry/` się zmienił (BUG-03). — Trzy inne przypadki mają ten sam oczekiwany tekst i są PASS w obu edycjach.
  - `[low]` `[reject]` 17. Brak plików poza pętlą dot-source nie jest objęty. — Jak wiersz 2.
  - `[false]` `[reject]` 18. DW-440 ma `done` przed bramką, a plan miał stary `Auto Run Result`. — Bramkę uruchamia Backlog Lead przed scaleniem, więc przy czerwonej bramce wpis nie trafia na `master`; `Auto Run Result` zastępuje Finalize.
- patche: 4 wpisy `low` (wiersze 3 i 14; 4 i 12; 8; 13), zastosowane w tej sesji. Żadnego `defer`.

## Design Notes

**Miejsce bramki.** Reguła R4 nie pozwala na instrukcję między `$Steps` a `Test-UnderRunner`, a `check-checks-module.ps1` jest poza ticketem. Dlatego bramka stoi za odmową. Skutek: wywołanie ze złą parą parametrów, bez `-Manual` i bez skryptu biegu, dostaje teraz odmowę `not-under-runner` zamiast `VERDICT` bramki. Kod to dalej 2. Tak mówi AD-21 („Tylko przez skrypt”) i tak działa każdy inny żywy check. Sama odmowa się nie zmienia. Decyzja (auto), 2026-12-23, Plan.

```powershell
# Ticket 10.10: -ForegroundApp picks the window of the foreground scenario; the web scenario has no such choice, so nothing is started for it.
# AD-22 (DW-440, backlog-51): the call selects no scenario, so each step is not-selected. The gate stands after Test-UnderRunner (AD-21).
if ($ForegroundApp -ne 'notepad' -and $Target -ne 'foreground') {
    foreach ($step in $Steps) { Write-StepResult -Id $step -Result 'NOT-APPLICABLE' -Reason 'not-selected' -Ledger $stepLedger }
    Write-Host 'VERDICT not applicable: -ForegroundApp applies to -Target foreground only'
    exit 2
}
```

**Brak pliku: `FAIL` także dla kroków F i M.** BUG-02 chce `FAIL` dla każdego kroku, więc wywołanie to `Write-UnfinishedSteps`, a nie `Write-OskSteps` (ono dałoby krokom innych scenariuszy `not-selected`). Ocena w żywym biegu się nie zmienia: skrypt bierze linie kroku tylko z wywołania w `run` jego pozycji (AD-22, „Jeden bieg na wywołanie”).

**Przypadki brakującego pliku.** Rozszerz `Invoke-EntryWithMissingExe` o opcjonalny parametr z nazwą brakującego pliku; nie pisz drugiej funkcji, bo odczyt wyjścia jest ten sam. Z tym parametrem funkcja kopiuje do `<temp>\tools\` check, `MediaStation.Checks.psm1` i folder `check-netflix-dpad`, usuwa z kopii jeden plik i uruchamia kopię. Ścieżkę w pierwszej linii skraca do `missing <tools>\check-netflix-dpad\<plik>`, bo folder jest losowy. Dzięki wspólnej liście `$entryCases` linie `SKIP` bez `pwsh` powstają same. Oczekiwanie:

`exit=1 first-line=[missing <tools>\check-netflix-dpad\helpers.ps1] steps=[setup:FAIL 1:FAIL ... M-end:FAIL] order=True`

Listę kroków buduj z tablic testu (`$webSteps + $fgSteps + $mlSteps`), nie z checku.

## Verification

Maszyna planu: ALDER (`COMPUTERNAME` ALDER, płyta `B760 Pro RS/D4`, model `B760 Pro RS/D4`, odczyt 2026-12-23). Dev zapisuje swoją maszynę, a dla każdej komendy kod wyjścia i commit. Etap planu nie uruchomił żadnego testu.

Przed self-testami: `npm run contracts` w `web/` i `dotnet build MediaStation.slnx`. Nie zaczynaj biegu testów, gdy trwa prawdziwa bramka (mutex `Local\MediaStation.Gate`); poczekaj na jej koniec.

**Commands:**
- `powershell -NoProfile -ExecutionPolicy Bypass -File tools/check-run-entries.ps1` i `pwsh -NoProfile -File tools/check-run-entries.ps1`, nowe przypadki na starym checku -- expected: exit 1; czerwone tylko `entry/osk-entry-<powłoka>-web-foregroundapp-gate`, `-web-missing-helpers` i `-web-missing-page-expressions`, każdy z `steps=[]`.
- te same dwie komendy po zmianie -- expected: exit 0, wszystkie przypadki `osk-entry-*` PASS, o 4 przypadki więcej niż na bazie.
- `powershell -NoProfile -ExecutionPolicy Bypass -File tools/check-osk-netflix.ps1 -SelfTest` i `pwsh -NoProfile -File tools/check-osk-netflix.ps1 -SelfTest` -- expected: exit 0.
- `pwsh -NoProfile -File tools/run-all-check-selftests.ps1`, potem `pwsh -NoProfile -File tools/check-checks-module.ps1 -NoDesktop`, w tle -- expected: `SELFTESTS PASS`, potem exit 0 z `runner-gate-wiring` i `stop-reason-copies` PASS.
- `pwsh -NoProfile -File tools/test-coverage-map.ps1` -- expected: `MAPTEST PASS` (strażnik kroków czyta AST checku).
- `git diff --stat 81880cc1db08e8bb06ae3d25aea2de2bf59442e3` -- expected: tylko dwa skrypty, `deferred-work.md` i ten plan; bez zmian całych plików przez końce linii.
- `pwsh -NoProfile -File tools/run-gates.ps1 -Ref backlog-51` -- gate not run: lead queues it (brief: bramkę uruchamia Backlog Lead).

**Live (not-applicable: live checks off):**
- `tools/check-osk-netflix.ps1 -Target web` pod `tools/live-run.ps1`: jedna linia `STEP` na krok w prawdziwym biegu -- not-applicable, live checks off.

**Zapis komend (Dev, ALDER, 2026-12-23 i 2026-12-24).** Ostatni bieg każdej komendy jest na `edf4d8b2`. Po tym commicie zmienia się tylko ten plan.

| Komenda | Exit na `80915437` | Exit na `edf4d8b2` | Wynik na `edf4d8b2` |
|---|---|---|---|
| `powershell -NoProfile -ExecutionPolicy Bypass -File tools/check-run-entries.ps1` | 0 | 0 | wszystkie przypadki PASS |
| `pwsh -NoProfile -File tools/check-run-entries.ps1` | 0 | 0 | wszystkie przypadki PASS |
| `powershell -NoProfile -ExecutionPolicy Bypass -File tools/check-osk-netflix.ps1 -SelfTest` | 0 | 0 | `SELFTEST PASS`, 326 przypadków |
| `pwsh -NoProfile -File tools/check-osk-netflix.ps1 -SelfTest` | 0 | 0 | `SELFTEST PASS`, 326 przypadków |
| `pwsh -NoProfile -File tools/test-coverage-map.ps1` | 1 | 1 | 58 linii, każda `no inventory for runner` |
| `pwsh -NoProfile -File tools/test-coverage-map.ps1 -InventoryDir <inwentarz backlog-run2-base2-gate>` | 0 | 0 | `MAPTEST PASS` |
| `pwsh -NoProfile -File tools/run-all-check-selftests.ps1` | 0 | 0 | `SELFTESTS PASS`, 27 checków x 2 edycje i node |
| `pwsh -NoProfile -File tools/check-checks-module.ps1 -NoDesktop` | 0 | 0 | `All module cases passed`, w tym `runner-gate-wiring` i `stop-reason-copies` |

- Przed self-testami: `npm run contracts` w `web/` (exit 0) i `dotnet build MediaStation.slnx` (exit 0, 0 błędów), na `828cd761` z nowymi przypadkami w drzewie.
- Czerwony bieg obu komend `check-run-entries.ps1` na checku bazy (`828cd761`): exit 1, opis w `## Implementation Notes`.
- `git diff --stat 81880cc1db08e8bb06ae3d25aea2de2bf59442e3` (exit 0, na `edf4d8b2`): dwa skrypty, `deferred-work.md` i ten plan. Zmienione są tylko linie ticketu.
- `pwsh -NoProfile -File tools/run-gates.ps1 -Ref backlog-51`: gate not run: lead queues it.
- `dotnet test` i `npm test`: nie biegły, bo plan ich nie wymaga (zmiana jest tylko w skryptach w `tools/`).
- Logi: `%TEMP%\mediastation-briefs\backlog-51-verify-*.log`; podsumowanie pierwszego biegu w `backlog-51-verify-summary-80915437.log`.

## Auto Run Result

Status: built

**Zmiana (ALDER, 2026-12-23 i 2026-12-24).** Dwa wczesne wyjścia `tools/check-osk-netflix.ps1` drukują teraz linie `STEP`. Bramka `-ForegroundApp` daje `NOT-APPLICABLE not-selected` dla każdego z 38 kroków i stoi za `Test-UnderRunner`. Brak pliku z pętli dot-source daje `FAIL` dla każdego kroku. Kody wyjścia i teksty zostały. Poza skryptem biegu i bez `-Manual` zła para parametrów daje teraz odmowę `not-under-runner`.

**Pliki:**
- `tools/check-osk-netflix.ps1` -- przeniesiona bramka, `Write-UnfinishedSteps` w pętli dot-source, poprawiona pomoc.
- `tools/check-run-entries.ps1` -- zmienione oczekiwanie bramki, trzy nowe przypadki `entry/` na powłokę, parametry `-MissingFile` i `-NoRunner`.
- `_bmad-output/initiative-mediastation-mvp/deferred-work.md` -- DW-440 `done 2026-12-23 (backlog-51)` z linią `Update`.

**Review (thorough, 4 soczewki):** 18 findings: `high` 0, `medium` 0, `low` 16, `false` 2.
- Patche: 4 wpisy `low` (wiersze 3 i 14; 4 i 12; 8; 13). Zmieniają tylko pomoc, komentarze i jedną spację.
- `defer`: brak.
- Odrzucone, powody w `## Review Triage Log`: plik pomocniczy, który się nie ładuje (1, 9); brak plików `check-osk-netflix/` (2, 10, 11, 17); brak przypadku z `MS_FOREGROUND_LOCK_OWNER` (5, 15); blok `Exit code` (6); kopia drzewa w `%TEMP%` po limicie (7); zmieniony helper (16); `done` przed bramką (18).

**Follow-up review:** `false` (żadnego `high` ani `medium`).

**Weryfikacja:** tabela w `## Verification`. Żywe punkty: `not-applicable`, powód `live checks off`.

**Ryzyka, które zostają:**
- Pełna bramka jeszcze nie biegła; uruchamia ją Backlog Lead.
- Plik pomocniczy, który jest, ale się nie ładuje, oraz brak `check-osk-netflix/foreground.ps1` albo `moonlight-ui.ps1` dalej kończą check bez linii `STEP` (sprzed zmiany, poza ticketem, bez wpisu DW).
- `tools/test-coverage-map.ps1` bez `-InventoryDir` zawsze daje exit 1, więc oczekiwanie `MAPTEST PASS` z planu spełnia dopiero bieg z inwentarzem.
