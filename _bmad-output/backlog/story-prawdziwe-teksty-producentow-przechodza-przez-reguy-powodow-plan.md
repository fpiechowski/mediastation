---
title: 'Prawdziwe teksty producentów przechodzą przez reguły powodów dpad, pause, action i reload'
type: chore
ticket: '54'
created: '2026-12-24'
status: in-progress
baseline_revision: 'a702951b7257c2dac002229c2b26d69435eea229'
route: 'full'
route_source: 'pinned'
risk: 'low'
review: ''
review_source: ''
lenses_ran: []
review_loop_iteration: 0
followup_review_recommended: false
context: []
warnings: []
deferred: []
---

<intent-contract>

## Intent

**Traces:** REQ-01, REQ-02, REQ-03, REQ-04, REQ-05 (wymagania ticketu backlog-54; ticket nie ma `covers`, `invariants` ani `okrs`)

**Problem:** Powód kroków 14 i 15 dpad oraz części 9c2 i 5b pause wynika z dopasowania wolnego tekstu, a self-testy używają tekstów pisanych ręcznie. Gdy producent zmieni słowo, krok dostaje `FAIL` w miejsce `NOT-APPLICABLE no-content` i żaden test tego nie pokaże. Powrót gałęzi „brak trafienia” w action i reload do `COULD-NOT-RUN busy` też nie czerwieni testu.

**Approach:** Self-testy zbierają teksty producentów z AST prawdziwych skryptów, wstawiają próbki za zmienne i puszczają wynik przez prawdziwe reguły. Tabela w teście trzyma oczekiwany wynik i powód każdego tekstu; producent spoza tabeli i wiersz bez producenta są czerwone. Nowa reguła AST w `tools/check-checks-module.ps1` wymaga `FAIL` bez powodu w trzech gałęziach braku trafienia.

## Boundaries & Constraints

**Always:**
- Wyniki i powody kroków dla dzisiejszych tekstów zostają bez zmian. Teksty producentów i reguły zostają bez zmian.
- Tekst do reguły pochodzi z węzła AST producenta, nie z kopii w tabeli. Tabela trzyma szablon, próbki i oczekiwany wynik.
- Producent w formie, której kolektor nie zna (zmienna, konkatenacja, `AddRange`, `+=` na liście), jest problemem, a nie pominięciem.
- Zmienna szablonu bez próbki w wierszu jest problemem.
- Kod działa w Windows PowerShell 5.1 i w PowerShell 7. Zmieniaj tylko swoje linie; końce linii zostają (kopia robocza ma CRLF). Nowe linie są w ASCII.
- Kod, komentarze i nazwy przypadków po angielsku. Plan i wpis DW po polsku.

**Never:**
- Nie zmieniaj reszty DW-498 (`$h2Code`, catch instalacji audio-tiles, teksty `Stop-NotApplicable` i preflightu e2e) ani powodów AD-22 (DW-502). DW-588 i DW-589 też nie są w tym tickecie.
- Nie zmieniaj `Get-StopReason` ani innego kodu `tools/MediaStation.Checks.psm1`.
- Nie dodawaj kroku bramki ani nowego pliku w `tools/`.
- Nie dotykaj plików ticketów 1.1 (kod aplikacji, preferencje i ich testy) i 1.3 (nowa sonda w `tools/`).
- Nie uruchamiaj żywych checków, aplikacji, Edge z oknem, konta Netflix, testów `Category=Desktop` ani pełnej bramki.

## I/O & Edge-Case Matrix

| ID | Scenario | Input / State | Expected Output / Behavior | Error Handling |
|----|----------|--------------|---------------------------|----------------|
| REQ-01 | Krok 15, luki treści | 4 teksty: brak karty, tytuł nie jest serialem, brak intro, brak następnego odcinka | Każdy sam: powód `no-content`, wynik `NOT-APPLICABLE` | — |
| REQ-01 | Krok 15, fakty biegu | 3 teksty: brak API odtwarzacza, odcinek za krótki, nieznana długość | Każdy sam: powód `''`, wynik `FAIL` | — |
| REQ-01 | Krok 14 | `no progress-card`; tekst R5 z `player-skip-intro` i z `next-episode-seamless-button-draining`, z `t` liczbą i `unknown`, z notą R5 i bez niej | `no-content`, `NOT-APPLICABLE` | — |
| REQ-01 | Krok 14 na symulowanym odtwarzaczu | Każdy tekst `notApplicable` z `Invoke-Step` w `check-watch-keys-prompt.ps1` | `no-content` | Brak zebranych tekstów: przypadek czerwony |
| REQ-02 | Część 9c2, inny tytuł | 4 szablony `Get-TitleLengthGap` i prawdziwa ścieżka `Get-BrowseTitleGaps` z `length = 'other'` | `NOT-APPLICABLE:no-content` | — |
| REQ-02 | Część 9c2, fakty biegu | 6 tekstów `Get-BrowseTitleGaps` i 2 teksty `$browseGaps +=` | `FAIL` | — |
| REQ-02 | Część 5b | 3 teksty `$barHomeStep.reason` | Przycisk pominięcia: `NOT-APPLICABLE:no-content`; wideo nie gra i brak paska: `FAIL` | — |
| REQ-01, REQ-02 | Producent spoza tabeli | Dodany `$promptGaps.Add('x')`, `$promptGaps.Add($x)`, `$promptGaps += 'x'`, `$browseGaps += 'x'` albo nowe `$barHomeStep.reason` | Problem z plikiem, linią i tekstem | Przypadek czerwony |
| REQ-01, REQ-02 | Wiersz bez producenta | Producent usunięty ze skryptu | Problem nazywa wiersz | Przypadek czerwony |
| REQ-03 | Jedno słowo zmienione | Tekst w `steps-14`, `steps-15` i `check-netflix-pause.ps1` | Co najmniej jeden `CASE FAIL`, kod wyjścia 1 | — |
| REQ-03 | Słowo zmienione w producencie i w tabeli | Szablon zgodny z tabelą, reguła bez zmian | Problem: powód `''` w miejsce `no-content` | Przypadek czerwony |
| REQ-04 | Dzisiejszy kod | action krok 3, reload kroki 2 i 3 | Brak problemów | — |
| REQ-04 | Powrót do `busy` | Gałąź daje `COULD-NOT-RUN` z powodem `busy`, w obecnej formie albo w formie sprzed 6.23 | Problem z plikiem, linią i krokiem | Przypadek czerwony |

</intent-contract>

## Code Map

Maszyna planu: ALDER (`B760 Pro RS/D4`). Fakty sprawdzone w drzewie na `bb2c6cc8`. Prototyp kolektora czytał wszystkich producentów w 5.1 i w 7.

**Producenci dpad (tylko do odczytu):**
- `tools/check-netflix-dpad/steps-15-episode-prompts.ps1` 158, 174, 175, 203, 204, 205, 257 -- siedem `$promptGaps.Add(...)`; tylko 204 to `ExpandableStringExpressionAst` (zmienna `$scanLast`).
- `tools/check-netflix-dpad/steps-14-watch-keys.ps1` 223 (`$null`), 236 (`'no progress-card'`), 476 (tekst R5; zmienne `$seen`, `$seenT`, `$r5Note`) -- przypisania `$watchKeysNotApplicable`.
- `tools/check-netflix-dpad.ps1` 297 -- `$promptGaps = New-Object ...`; 523 i 525 -- `$promptGaps.ToArray()` (czytelnicy). Innych zapisów obu zmiennych nie ma.

**Reguły dpad (bez zmian):** `tools/check-netflix-dpad/verdict.ps1` -- `Get-PartialStepReason` 156-178; `Get-DpadStepResults` 180-238 daje `{ result; reason }` i woła tę regułę.

**`tools/check-dpad-verdict.ps1`:**
- `$extractAsts` 251 -- AST skryptu i wszystkich plików folderu; funkcje reguł są wczytane w 252-256. `$parsedFiles` 240 ma `name`, `text` i `ast`.
- `Report` 262; `New-StepFacts` 518; pętla `$stepCases` 575-587 -- nowe przypadki wstaw po niej. Ręczne przypadki 541-557 zostają.
- `$BreakCase` 1013 zna tylko `$cases` i `$stepCases`. Nie rozszerzaj.

**`tools/check-watch-keys-prompt.ps1`:** `Invoke-Step` 498-503 zwraca prawdziwy `notApplicable`; `$names` 1241; opis przypadków w nagłówku. Plik bierze z modułu tylko `Write-CaseResult`, a `Note`, `Problem` i inne to jego atrapy.

**`tools/check-netflix-pause.ps1`:**
- Producenci 9c2: `Get-TitleLengthGap` 505-532 (`return` 526, 527, 531 i `$text =` 529); `Get-BrowseTitleGaps` 649-663 (sześć stałych `$found.Add` i jedno wywołanie `Get-TitleLengthGap` w 656); `$browseGaps` 2477 (`@()`), 3242 (wywołanie `Get-BrowseTitleGaps`), 3243 i 3244 (`+=`).
- Producenci 5b: `$barHomeStep.reason =` 2692, 2693, 2700; `$barHomeStep =` 2479 (`$null`), 2689 i 2732 (`reason = ''`).
- Reguły (bez zmian): `Get-BrowseTitleResult` 665-677, `Get-BarHomeResult` 679-687.
- Self-test: `Invoke-SelfTest` 986; `$otherRun` 1040; `$goodRestore` 996; `$goodBrowseTitle` i `$with` 1123-1124; `$getAst` 1219; przypadki `part 9c2` i `part 5b` 1650-1670. Przypadek zwraca problemy, a `expect = 0` znaczy „bez problemów”.
- Nagłówek 104 mówi, że brak podglądu `<video>` w 9c2 to `no-content`. Kod daje `FAIL` od przeglądu 6.23.

**Gałęzie braku trafienia (tylko do odczytu):**
- `tools/check-browserhost-action.ps1:467` -- krok 3, `$minimizedHit`.
- `tools/check-browserhost-reload.ps1:430` i `:506` -- krok 2, `$hit`; krok 3, `$silentHit`.
- Wspólna forma: `Write-StepResult -Id '<id>' -Result (Get-StepPartResult -Id '<id>' -Result $(if ($v) { 'PASS' } else { 'FAIL' })) -Ledger $stepLedger`. Forma `elseif (-not $minimizedHit)` z DW-500 zniknęła w backlog-47.

**`tools/check-checks-module.ps1`:** `Get-CommandArgText` 4156; `Get-WiringRuleProblems` 4351 (mutacje, pole `Count` to liczba wystąpień `Old`); wzór reguły i jej mutacji 4747-4791; nową regułę wstaw po 4825; opis w nagłówku po 229. `stop-reason-copies` 4924 czyta pause: zabrania `.StartsWith('<prefiks z Get-StopReason>')`, więc nie używaj tej formy w nowym kodzie. Tekst w tabeli jest dozwolony.

**`_bmad-output/initiative-mediastation-mvp/deferred-work.md:5373`** -- wpis DW-500. Wzór zamkniętego wpisu: DW-564 (5968-5977).

## Tasks & Acceptance

**Execution:**
- [ ] `tools/check-dpad-verdict.ps1` -- dodaj kolektor producentów, tabelę tekstów i funkcję, która zwraca problemy; dodaj przypadki `producer-texts: step 14` i `producer-texts: step 15` -- REQ-01. Szczegóły: Design Notes.
- [ ] `tools/check-dpad-verdict.ps1` -- dodaj przypadek `producer-texts-rule`: mutacje tekstu `steps-14` i `steps-15` w pamięci, każda z co najmniej jednym problemem -- REQ-03 i wiersze „spoza tabeli”, „bez producenta”.
- [ ] `tools/check-watch-keys-prompt.ps1` -- zbieraj w `Invoke-Step` każdy niepusty `notApplicable`; dodaj na końcu przypadek `not-applicable-texts`, który puszcza różne teksty przez `Get-PartialStepReason -Step '14'` (funkcja z AST `verdict.ps1`); dopisz nazwę do `$names` i do nagłówka -- REQ-01.
- [ ] `tools/check-netflix-pause.ps1` -- dodaj w `Invoke-SelfTest` kolektor, tabelę i przypadki `producer texts: part 9c2`, `producer texts: part 5b`, `producer texts: another title through Get-BrowseTitleGaps` i `producer texts: the rule` -- REQ-02, REQ-03.
- [ ] `tools/check-netflix-pause.ps1` -- popraw nagłówek 104: brak podglądu to `FAIL` -- opis zgodny z kodem.
- [ ] `tools/check-checks-module.ps1` -- dodaj `Get-MissBranchProblems` i przypadki `miss-branch-fail` oraz `miss-branch-fail-rule` -- REQ-04.
- [ ] `tools/check-dpad-verdict.ps1`, `tools/check-checks-module.ps1` -- opisz nowe przypadki w nagłówkach.
- [ ] Commit, potem mutacje na plikach w drzewie z listy w `## Verification`; zapisz w `## Implementation Notes` mutację, komendę, kod wyjścia i czerwone przypadki; cofnij każdą przez `git checkout -- <plik>` -- dowód REQ-03 i REQ-04.
- [ ] `_bmad-output/initiative-mediastation-mvp/deferred-work.md` -- zamknij DW-500: `status: done <data>` i linia `Update <data> (auto), Dev backlog-54, ran on <maszyna>: ...` z SHA, nazwami przypadków i odnośnikiem do pliku ticketu -- REQ-05.

**Acceptance Criteria:**
- REQ-01: WHEN `tools/check-dpad-verdict.ps1` działa w 5.1 albo w 7, the self-test shall wydrukować `CASE PASS` dla `producer-texts: step 14` i `producer-texts: step 15`, z każdym producentem czytanym z AST.
- REQ-01: WHEN `tools/check-watch-keys-prompt.ps1` działa w 5.1 albo w 7, the self-test shall wydrukować `CASE PASS not-applicable-texts`.
- REQ-02: WHEN `tools/check-netflix-pause.ps1 -SelfTest` działa w 5.1 albo w 7, the self-test shall wydrukować `CASE PASS` dla każdego przypadku `producer texts:`.
- REQ-01, REQ-02: IF producent nie ma wiersza w tabeli, THEN the przypadek producenta shall być czerwony i podać plik, linię i tekst.
- REQ-03: WHEN jedno słowo tekstu z listy mutacji w `## Verification` jest zmienione w pliku producenta, the self-test tego producenta shall wydrukować co najmniej jeden `CASE FAIL` i skończyć z kodem 1.
- REQ-04: WHEN gałąź braku trafienia w action albo reload daje `COULD-NOT-RUN` z powodem `busy`, the `tools/check-checks-module.ps1 -NoDesktop` shall wydrukować `CASE FAIL miss-branch-fail` z plikiem i krokiem oraz skończyć z kodem 1.
- REQ-05: WHEN build się kończy, the wpis DW-500 shall mieć `status: done` z datą, linię `Update` z dowodem i odnośnik do backlog-54.
- REQ-01, REQ-02, REQ-04: WHEN build się kończy, the `git diff` względem baseline shall nie pokazać zmian w `verdict.ps1`, `steps-14-watch-keys.ps1`, `steps-15-episode-prompts.ps1`, `check-browserhost-action.ps1`, `check-browserhost-reload.ps1` ani w funkcjach reguł i w liniach producentów `check-netflix-pause.ps1`.

## Implementation Notes

## Plan Change Log

## Review Triage Log

## Design Notes

**Decyzje (2026-12-24 (auto)):**
- Teksty pochodzą z AST, nie z nowej wspólnej funkcji. Ticket dopuszcza obie drogi, a AST nie zmienia kodu żywych checków. Dlatego `verdict.ps1`, `steps-14` i `steps-15` z prognozy ticketu zostają bez zmian.
- Kolektor jest w dwóch self-testach osobno (dpad i pause), po kilkanaście linii. Wspólne miejsce to tylko moduł, którego ticket nie obejmuje, a źródła producentów są różne.
- Nota R5 (`$r5Note`) i ogon `$tail` w `Get-TitleLengthGap` nie są osobnymi producentami. Reguły ich nie czytają, więc zmiana słowa w nich nie zmienia wyniku kroku.
- Tekst `Stop-NotApplicable` w 5b (linia 2725) to tekst zatrzymania. Należy do DW-498, poza ticketem.

**Wiersz tabeli i sprawdzenie** (dpad; pause tak samo, z regułą i wynikiem jako jednym tekstem):

```powershell
@{ Step = '15'; Text = 'no intro button in the first $([math]::Max(0, $scanLast)) s of the episode'; Samples = @(@{ scanLast = 345 }, @{ scanLast = 0 }); Reason = 'no-content' }
```

- `Text` to `.Value` węzła AST w pojedynczych cudzysłowach (dla stałej: sam tekst). Porównanie jest `-ceq`.
- Dla każdej próbki ustaw zmienne w zakresie podrzędnym i wykonaj tekst węzła (`[scriptblock]::Create($node.Extent.Text)`). Węzeł to tylko `StringConstantExpressionAst` albo `ExpandableStringExpressionAst`.
- Każda `VariableExpressionAst` w węźle musi mieć klucz w próbce.
- Dla kroków 14 i 15 sprawdź powód z `Get-PartialStepReason` (krok 15 z `-EpisodePrompts $true` i jedną luką) oraz parę `result`, `reason` z `Get-DpadStepResults`.
- `[math]::Max(0, 280.5)` daje `280` w obu edycjach (przeciążenie całkowite), więc żywy tekst ma zawsze liczbę całkowitą. Ręczny przypadek z `280.5` zostaje.

**Dozwolone zapisy zmiennych.** Kolektor zgłasza każdy inny:
- `$promptGaps`: `.Add(<tekst>)`, `.ToArray()`, `= New-Object ...`.
- `$watchKeysNotApplicable`: `= $null`, `= <tekst>`.
- `$browseGaps`: `= @()`, `= @(Get-BrowseTitleGaps -Step $browseStep)`, `+= <tekst>`.
- `Get-BrowseTitleGaps`: `$found.Add(<tekst>)` i jedno `$found.Add((Get-TitleLengthGap ...))`.
- `Get-TitleLengthGap`: `return <tekst>` i `$text = <tekst>`; `$text +=` i `$tail` są pominięte.
- `$barHomeStep`: `= $null`, `= [ordered]@{ ... reason = '' ... }`; `$barHomeStep.reason = <tekst>`.

Nazwy porównuj bez wielkości liter i z prefiksem zakresu `script:`. Mutacje muszą przejść przez parser: zmień tekst pliku i parsuj go od nowa. W pause szukaj miejsca mutacji po `Extent` węzła, bo ten sam tekst jest też w tabeli self-testu.

**Prawdziwa ścieżka innego tytułu:** `Get-BrowseTitleGaps` z `length = 'other'` dla `other` równego `$null`, `kept`, `restore` udany, `restore` chybiony i `unknown`, z długościami i bez nich. Każdy wynik przez `Get-BrowseTitleResult` to `NOT-APPLICABLE:no-content`.

**Reguła `Get-MissBranchProblems`** dla trójek (plik, id, zmienna). Poza funkcjami jest dokładnie jedno `Write-StepResult` albo `Save-StepResult` z tym stałym `-Id`. Nie ma ono `-Reason`. Jego `-Result`, z białymi znakami zwiniętymi do jednej spacji, to dokładnie wspólna forma z Code Map. Mutacje na skrypt:
- `else { 'COULD-NOT-RUN' }` z `-Reason 'busy'` (dla każdej z trzech gałęzi);
- forma sprzed 6.23: osobne `if (-not $v) { Write-StepResult -Id '<id>' -Result 'COULD-NOT-RUN' -Reason 'busy' ... }`;
- `FAIL` z dodanym `-Reason`;
- gałąź usunięta (`-Result 'PASS'`).

## Verification

Przed testem sprawdź mutex `Local\MediaStation.Gate`; gdy jest zajęty, nie uruchamiaj testów. Najpierw `npm run contracts` w `web/` i `dotnet build MediaStation.slnx`. Zapisz nazwę maszyny.

**Commands:**
- `pwsh -NoProfile -File tools/check-dpad-verdict.ps1` i to samo w `powershell -NoProfile -ExecutionPolicy Bypass` -- expected: kod 0, `All verdict cases passed.`
- `pwsh -NoProfile -File tools/check-watch-keys-prompt.ps1` i to samo w 5.1 -- expected: kod 0
- `pwsh -NoProfile -File tools/check-netflix-pause.ps1 -SelfTest` i to samo w 5.1 -- expected: kod 0, `SELFTEST PASS`
- `pwsh -NoProfile -File tools/run-all-check-selftests.ps1` -- expected: `SELFTESTS PASS`; uruchom w tle
- `pwsh -NoProfile -File tools/check-checks-module.ps1 -NoDesktop` i to samo w 5.1 -- expected: kod 0, `All module cases passed.`; po poprzedniej komendzie
- `dotnet test --filter "Category!=Desktop&(FullyQualifiedName~CheckInventoryTests|FullyQualifiedName~RunGatesScriptTests|FullyQualifiedName~BrowserAutomationGuardTests)"` -- expected: zielone; te testy czytają zmienione skrypty
- `git diff --stat <baseline> -- tools` -- expected: tylko cztery self-testy z listy zadań
- `pwsh -NoProfile -File tools/run-gates.ps1 -Ref <ref>` -- gate not run: lead queues it

**Mutacje na plikach w drzewie (po commicie, każda cofnięta).** Numery linii są z baseline; w `check-netflix-pause.ps1` nowy kod je przesunie, więc szukaj tekstu poza tabelą self-testu:
- `steps-14-watch-keys.ps1:476`: `where OK goes to` na `where OK leads to` -- expected: `check-dpad-verdict.ps1` kod 1, `CASE FAIL producer-texts: step 14`; `check-watch-keys-prompt.ps1` kod 1, `CASE FAIL not-applicable-texts`
- `steps-15-episode-prompts.ps1:204`: `no intro button` na `no intro control` -- expected: `check-dpad-verdict.ps1` kod 1, `CASE FAIL producer-texts: step 15`
- `check-netflix-pause.ps1:527`: `another title than` na `another film than` -- expected: `-SelfTest` kod 1, `CASE FAIL producer texts: part 9c2`
- `check-netflix-pause.ps1:2692`: `button is showing` na `button is visible` -- expected: `-SelfTest` kod 1, `CASE FAIL producer texts: part 5b`
- `check-browserhost-action.ps1:467`, `check-browserhost-reload.ps1:430` i `:506`: `'FAIL'` na `'COULD-NOT-RUN'` z `-Reason 'busy'`, trzy razem w jednym biegu -- expected: `check-checks-module.ps1 -NoDesktop` kod 1, `CASE FAIL miss-branch-fail`, szczegół nazywa wszystkie trzy gałęzie

**Live (not-applicable: live checks off):**
- `tools/check-netflix-dpad.ps1 -EpisodePrompts -Manual`: kroki 14 i 15 drukują ten sam wynik i powód co przed ticketem -- `not-applicable`
- `tools/check-netflix-pause.ps1 -Manual`: części 5b i 9c2, jak wyżej -- `not-applicable`
- `tools/check-browserhost-action.ps1 -Manual` i `tools/check-browserhost-reload.ps1 -Manual`: brak trafienia daje `STEP <id> FAIL` bez powodu -- `not-applicable`

## Auto Run Result

Status: ready-for-dev

Etap planu, 2026-12-24, ALDER (`B760 Pro RS/D4`). Kod bez zmian. Testy, buildy i self-testy nie były uruchomione; kolektor był sprawdzony tylko prototypem AST w obu edycjach PowerShell. Brak luk w intencji i brak blokad.
