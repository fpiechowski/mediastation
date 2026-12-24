---
title: 'Prawdziwe teksty producentów przechodzą przez reguły powodów dpad, pause, action i reload'
type: chore
ticket: '54'
created: '2026-12-24'
status: built
baseline_revision: 'a702951b7257c2dac002229c2b26d69435eea229'
route: 'full'
route_source: 'pinned'
risk: 'low'
review: 'thorough'
review_source: 'pinned'
lenses_ran: ['blind-hunter', 'edge-case-hunter', 'verification-gap', 'intent-alignment']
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
- [x] `tools/check-dpad-verdict.ps1` -- dodaj kolektor producentów, tabelę tekstów i funkcję, która zwraca problemy; dodaj przypadki `producer-texts: step 14` i `producer-texts: step 15` -- REQ-01. Szczegóły: Design Notes.
- [x] `tools/check-dpad-verdict.ps1` -- dodaj przypadek `producer-texts-rule`: mutacje tekstu `steps-14` i `steps-15` w pamięci, każda z co najmniej jednym problemem -- REQ-03 i wiersze „spoza tabeli”, „bez producenta”.
- [x] `tools/check-watch-keys-prompt.ps1` -- zbieraj w `Invoke-Step` każdy niepusty `notApplicable`; dodaj na końcu przypadek `not-applicable-texts`, który puszcza różne teksty przez `Get-PartialStepReason -Step '14'` (funkcja z AST `verdict.ps1`); dopisz nazwę do `$names` i do nagłówka -- REQ-01.
- [x] `tools/check-netflix-pause.ps1` -- dodaj w `Invoke-SelfTest` kolektor, tabelę i przypadki `producer texts: part 9c2`, `producer texts: part 5b`, `producer texts: another title through Get-BrowseTitleGaps` i `producer texts: the rule` -- REQ-02, REQ-03.
- [x] `tools/check-netflix-pause.ps1` -- popraw nagłówek 104: brak podglądu to `FAIL` -- opis zgodny z kodem.
- [x] `tools/check-checks-module.ps1` -- dodaj `Get-MissBranchProblems` i przypadki `miss-branch-fail` oraz `miss-branch-fail-rule` -- REQ-04.
- [x] `tools/check-dpad-verdict.ps1`, `tools/check-checks-module.ps1` -- opisz nowe przypadki w nagłówkach.
- [x] Commit, potem mutacje na plikach w drzewie z listy w `## Verification`; zapisz w `## Implementation Notes` mutację, komendę, kod wyjścia i czerwone przypadki; cofnij każdą przez `git checkout -- <plik>` -- dowód REQ-03 i REQ-04.
- [x] `_bmad-output/initiative-mediastation-mvp/deferred-work.md` -- zamknij DW-500: `status: done <data>` i linia `Update <data> (auto), Dev backlog-54, ran on <maszyna>: ...` z SHA, nazwami przypadków i odnośnikiem do pliku ticketu -- REQ-05.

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

Etap dev, 2026-12-24, ALDER (`B760 Pro RS/D4`). Commity: `778e2954` (cztery self-testy i plan), `25070819` (przenosi spację w liście przypadków `check-watch-keys-prompt.ps1`; jej brak po pierwszym przecinku naprawia `97ff08cc`), `cc4b54a2` (wyniki, DW-500, triage), `97ff08cc` (poprawki z przeglądu: `Stop-CouldNotRun`/`Stop-NotApplicable` zależny od trafienia czerwieni `miss-branch-fail`, dwie nowe mutacje na gałąź w `miss-branch-fail-rule`; problemy pause podają nazwę pliku). Względem `a702951b` w `tools/` zmieniły się tylko `check-dpad-verdict.ps1`, `check-watch-keys-prompt.ps1`, `check-netflix-pause.ps1` (kod self-testu i nagłówek) i `check-checks-module.ps1`.

**Fakt z weryfikacji:** `dotnet test --filter` z trzema klasami na całym rozwiązaniu kończy się kodem 8, bo w `MediaStation.App.Tests` filtr nie trafia żadnego testu („Zero tests ran”). Żaden test nie jest czerwony. Ten sam filtr z `--project tests/MediaStation.Core.Tests` daje kod 0 i 73/73.

**Mutacje na plikach w drzewie** (na `25070819`, `pwsh`, 14:32-14:37; każda cofnięta przez `git checkout`, drzewo potem czyste):

| Nr | Mutacja | Komenda | Kod | s | Czerwone przypadki |
|----|---------|---------|-----|---|--------------------|
| M1 | `steps-14`: `where OK goes to` na `where OK leads to` | `tools/check-dpad-verdict.ps1` | 1 | 19 | `producer-texts: step 14`, `producer-texts-rule` |
| M1 | jak wyżej | `tools/check-watch-keys-prompt.ps1` | 1 | 112 | `not-applicable-texts` |
| M2 | `steps-15`: `no intro button` na `no intro control` | `tools/check-dpad-verdict.ps1` | 1 | 16 | `producer-texts: step 15`, `producer-texts-rule` |
| M3 | pause 9c2: `another title than` na `another film than` | `tools/check-netflix-pause.ps1 -SelfTest` | 1 | 11 | 5 z 316: `producer texts: part 9c2`, `producer texts: another title through Get-BrowseTitleGaps`, `producer texts: the rule`, `title length: another title with no length read is a gap with no lengths`, `browse title: another title is the gap, not no usable start` |
| M4 | pause 5b: `button is showing` na `button is visible` | `tools/check-netflix-pause.ps1 -SelfTest` | 1 | 11 | 2 z 316: `producer texts: part 5b`, `producer texts: the rule` |
| M5 | action krok 3 i reload kroki 2, 3: `'FAIL'` na `'COULD-NOT-RUN'` z `-Reason 'busy'` | `tools/check-checks-module.ps1 -NoDesktop` | 1 | 104 | `miss-branch-fail` (nazywa `check-browserhost-action.ps1:467` krok 3, `check-browserhost-reload.ps1:430` krok 2 i `:506` krok 3), `miss-branch-fail-rule` |

Przypadki reguł (`producer-texts-rule`, `the rule`, `miss-branch-fail-rule`) są też czerwone, bo mutacja w drzewie usuwa miejsce, które ich mutacje w pamięci zmieniają.

## Plan Change Log

## Review Triage Log

### 2026-12-24 — Review pass

- verdicts: 26 findings — high 0, medium 2, low 20, false 4, maybe-false 0
- findings (BH: Blind Hunter, EC: Edge Case Hunter, VG: Verification Gap, IA: Intent Alignment):
  - `[low]` `[patch]` BH1: brak spacji po pierwszym przecinku w `$names` (`check-watch-keys-prompt.ps1`) — potwierdzone, `25070819` przeniósł lukę. Poprawka: przywrócona spacja.
  - `[low]` `[reject]` BH2: `## Auto Run Result` mówi `ready-for-dev` — dotyczy pliku planu, bez wady w kodzie; Finalize zastępuje blok.
  - `[low]` `[reject]` BH3: tekst `Stop-NotApplicable` w 5b nie ma testu — ticket wymienia producentów 5b imiennie (`$barHomeStep.reason`); teksty stopów należą do otwartego DW-498 (poza ticketem).
  - `[low]` `[reject]` BH4: kolektor pause nie widzi wyjścia niejawnego funkcji luk — dziś żadna taka forma nie istnieje i jest mało prawdopodobna; poprawka to nowy strażnik.
  - `[low]` `[reject]` BH5: kolektor dpad nie widzi aliasu, `[ref]`, `Set-Variable`, `$global:`/`$local:` — żaden skrypt tak nie pisze tych zmiennych; poprawka to nowe strażniki.
  - `[medium]` `[patch]` BH6: `Stop-CouldNotRun` w gałęzi braku trafienia przed zapisem kroku omija `miss-branch-fail` — potwierdzone. Poprawka: reguła zgłasza `Stop-CouldNotRun`/`Stop-NotApplicable`, który zależy od zmiennej trafienia (poza gałęzią `if ($v)`); dwie nowe mutacje na gałąź.
  - `[low]` `[reject]` BH7: próbka sprawdza nazwy zmiennych, nie pola i komendy w szablonie — zmiana pola nie zmienia powodu, a komendy w tych tekstach nie ma; poprawka to nowe strażniki.
  - `[low]` `[reject]` BH8: część strażników kolektora pause nie ma mutacji — dotyczy tylko osłabienia samego testu; poprawka to kilka nowych mutacji.
  - `[low]` `[reject]` BH9: `not-applicable-texts` zbiera tylko tekst R5 — `no progress-card` pilnuje `producer-texts: step 14` (z tabeli, z AST); gdy R5 zniknie, przypadek jest czerwony (`no reason was collected`).
  - `[low]` `[reject]` EC1: prefiksy `$local:`/`$global:` i `Set-Variable` w dpad — jak BH5.
  - `[low]` `[reject]` EC2: to samo w pause — jak BH5.
  - `[low]` `[reject]` EC3: wyjście niejawne funkcji luk — jak BH4.
  - `[low]` `[reject]` EC4: wiersz dpad z `Samples = @()` przechodzi bez sprawdzenia — tabela jest w tym samym pliku, każdy wiersz ma próbkę; poprawka to nowy strażnik.
  - `[low]` `[reject]` EC5: to samo w pause — jak EC4.
  - `[low]` `[reject]` EC6: przypadek watch-keys nie żąda obu tekstów — jak BH9.
  - `[low]` `[reject]` EC7: zapis kroku w funkcji albo ze zmiennym `-Id` omija regułę — takiej formy nie ma w skryptach; poprawka to nowe strażniki.
  - `[low]` `[patch]` EC8: problemy pause podają linię bez nazwy pliku — potwierdzone, kryterium REQ-01/02 żąda pliku. Poprawka: prefiks `check-netflix-pause.ps1 line N`.
  - `[low]` `[reject]` VG1: tekst `Stop-NotApplicable` w 5b — jak BH3.
  - `[medium]` `[patch]` VG2: miss jako `busy` przez `Stop-CouldNotRun` — jak BH6, ta sama poprawka.
  - `[low]` `[patch]` VG3: spacja w `$names` — jak BH1.
  - `[false]` `[reject]` IA1: reguła nie czyta gałęzi `VERDICT undecided` — REQ-04 dotyczy wyniku kroku (`FAIL`), a werdykt przy braku trafienia zostaje bez zmian („Must not change”).
  - `[low]` `[reject]` IA2: kolektory znają tylko znane formy zapisu — jak BH5.
  - `[false]` `[reject]` IA3: słowa `$tail` i tekstów `Note` mogą się zmienić bez czerwieni — żadna reguła powodu ich nie czyta.
  - `[false]` `[reject]` IA4: próbki `scanLast` są całkowite — `[math]::Max(0, 280.5)` daje `Int32` 280 w obu edycjach (sprawdzone), więc żywy tekst nie ma ułamka.
  - `[false]` `[reject]` IA5: brak `GATE PASS`, DW-500 zamknięty, zmiany bez commitu — bramkę uruchamia Lead, DW-500 zamyka zadanie planu, commit jest w Finalize.
  - `[low]` `[patch]` IA6: notatka o `25070819` jest fałszywa — poprawka razem z BH1.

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

**Wyniki etapu dev (2026-12-24, ALDER, `B760 Pro RS/D4`, Windows 11 Home).** Przed każdą grupą testów mutex bramki był wolny (czekanie przed biegiem oficjalnym: 1680 s, 1320 s i 2040 s).

| Komenda | Kod | Commit | s | Uwagi |
|---------|-----|--------|---|-------|
| `npm run contracts` (w `web/`) | 0 | `a702951b` | 12 | |
| `dotnet build MediaStation.slnx` | 0 | `a702951b` | 10 | 0 błędów, 11 wcześniejszych ostrzeżeń |
| `pwsh -File tools/check-dpad-verdict.ps1` | 0 | `25070819` | 17 | `All verdict cases passed.` |
| `powershell -File tools/check-dpad-verdict.ps1` | 0 | `25070819` | 19 | |
| `pwsh -File tools/check-watch-keys-prompt.ps1` | 0 | `25070819` | 112 | `CASE PASS not-applicable-texts` |
| `powershell -File tools/check-watch-keys-prompt.ps1` | 0 | `25070819` | 115 | |
| `pwsh -File tools/check-netflix-pause.ps1 -SelfTest` | 0 | `25070819` | 11 | `SELFTEST PASS: 316 cases` |
| `powershell -File tools/check-netflix-pause.ps1 -SelfTest` | 0 | `25070819` | 18 | 316 |
| `pwsh -File tools/run-all-check-selftests.ps1` | 0 | `25070819` | 1232 | `SELFTESTS PASS: 28 checks x 2 editions + node --test (9 files)` |
| `pwsh -File tools/check-checks-module.ps1 -NoDesktop` | 0 | `25070819` | 155 | `All module cases passed.`, `NODESKTOP excluded=10` |
| `powershell -File tools/check-checks-module.ps1 -NoDesktop` | 0 | `25070819` | 161 | |
| `dotnet test --filter "Category!=Desktop&(...CheckInventoryTests\|...RunGatesScriptTests\|...BrowserAutomationGuardTests)"` | 8 | `25070819` | 9 | App.Tests „Zero tests ran”; Core 73/73. Log: `%TEMP%\mediastation-briefs\backlog-54-dev-test-1.log` |
| `dotnet test --project tests/MediaStation.Core.Tests --filter (jak wyżej)` | 0 | `25070819` | 5 | 73/73. Log: `%TEMP%\mediastation-briefs\backlog-54-dev-test-2.log` |
| `git diff --stat a702951b -- tools` | 0 | `25070819` | <1 | tylko cztery self-testy (476 linii dodanych, 4 usunięte) |
| `tools/run-gates.ps1 -Ref` | - | - | - | gate not run: lead queues it |

**Po poprawkach z przeglądu (commit `97ff08cc`; czekanie na mutex: 1920 s):**

| Komenda | Kod | s | Uwagi |
|---------|-----|---|-------|
| `pwsh -File tools/check-netflix-pause.ps1 -SelfTest` | 0 | 11 | 316 |
| `powershell -File tools/check-netflix-pause.ps1 -SelfTest` | 0 | 16 | 316 |
| `pwsh -File tools/check-checks-module.ps1 -NoDesktop` | 0 | 135 | `miss-branch-fail`, `miss-branch-fail-rule` PASS |
| `powershell -File tools/check-checks-module.ps1 -NoDesktop` | 0 | 174 | |
| `pwsh -File tools/check-watch-keys-prompt.ps1` | 0 | 112 | `CASE PASS not-applicable-texts` |
| `powershell -File tools/check-watch-keys-prompt.ps1` | 0 | 116 | |
| `pwsh -File tools/run-all-check-selftests.ps1` | 0 | 1120 | `SELFTESTS PASS: 28 checks x 2 editions + node --test (9 files)` |
| `dotnet test --project tests/MediaStation.Core.Tests --filter (jak wyżej)` | 0 | 12 | 73/73. Log: `%TEMP%\mediastation-briefs\backlog-54-dev-test-3.log` |

**Trzy klasy testów na końcowym commicie** (`181ce975`, kod jak w `97ff08cc`; czekanie na mutex: 2040 s): `dotnet test --project tests/MediaStation.Core.Tests --output Detailed --filter "Category!=Desktop&(FullyQualifiedName~CheckInventoryTests|FullyQualifiedName~RunGatesScriptTests|FullyQualifiedName~BrowserAutomationGuardTests)"`, kod 0, 11 s. Przeszły 73 testy z 73: `CheckInventoryTests` 7, `RunGatesScriptTests` 37, `BrowserAutomationGuardTests` 29. Log: `%TEMP%\mediastation-briefs\backlog-54-dev-test-4.log`. Bieg na całym rozwiązaniu (kod 8, `backlog-54-dev-test-1.log`) nie jest dowodem dla App.Tests: te trzy klasy są tylko w Core.

`check-dpad-verdict.ps1` nie zmienił się po `25070819`; jego wyniki wyżej obowiązują.

Czerwonych testów w biegach `dotnet test`: brak. Biegi robocze przed commitem (kod na dysku, HEAD `a702951b`): `check-dpad-verdict.ps1` 25 s i 19 s, `check-watch-keys-prompt.ps1` 113 s i 117 s, `check-netflix-pause.ps1 -SelfTest` 12 s i 16 s, wszystkie kod 0.

## Auto Run Result

Status: built

Etap dev, 2026-12-24, ALDER (`B760 Pro RS/D4`, Windows 11 Home).

**Zmiana:** self-testy czytają teksty producentów powodów z AST prawdziwych skryptów i puszczają je przez prawdziwe reguły. Producent spoza tabeli i wiersz bez producenta są czerwone. Nowa reguła AST wymaga `FAIL` bez powodu w trzech gałęziach braku trafienia. Teksty producentów, reguły i wyniki kroków bez zmian. DW-500 zamknięty.

**Pliki:**
- `tools/check-dpad-verdict.ps1` — kolektor producentów kroków 14 i 15, tabela tekstów, trzy przypadki.
- `tools/check-watch-keys-prompt.ps1` — przypadek `not-applicable-texts`.
- `tools/check-netflix-pause.ps1` — kolektor i tabela części 9c2 i 5b, cztery przypadki, poprawiony nagłówek.
- `tools/check-checks-module.ps1` — `miss-branch-fail` i `miss-branch-fail-rule`.
- `_bmad-output/initiative-mediastation-mvp/deferred-work.md` — DW-500 `done`.

**Przegląd (26 zgłoszeń):** poprawione trzy przyczyny (BH6+VG2 medium; EC8 low; BH1+VG3+IA6 low). Odrzucone z powodem w `## Review Triage Log`: BH2, BH3, BH4, BH5, BH7, BH8, BH9, EC1-EC7, VG1, IA1-IA5. Odroczonych brak; nowych wpisów DW brak.

**Ponowny przegląd:** nie (`followup_review_recommended: false`); poprawione: medium 1, low 2.

**Weryfikacja:** tabele w `## Verification`; po poprawkach wszystko kod 0 na `97ff08cc`. Pełna bramka: gate not run: lead queues it. Żywe punkty: `not-applicable`, `live checks off`.

**Ryzyka:** kolektory znają tylko znane formy zapisu (alias, `Set-Variable`, wyjście niejawne przechodzą). Teksty `Stop-NotApplicable` części 5b nie mają testu na prawdziwym tekście; to otwarty DW-498.
