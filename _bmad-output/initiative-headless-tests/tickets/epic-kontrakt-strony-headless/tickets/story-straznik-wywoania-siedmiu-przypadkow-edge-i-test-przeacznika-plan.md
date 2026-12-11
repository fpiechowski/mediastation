---
title: 'Strażnik wywołania siedmiu przypadków Edge i test przełącznika -EdgeOnly'
type: feature
ticket: '20'
created: '2026-12-11'
status: built
baseline_revision: 'b8f12691b5aae5af1683a8bdf4c6a1e90935c3c4'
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

**Problem:** Nic nie sprawdza, że 7 przypadków Edge headless naprawdę biegnie. W normalnym biegu `Invoke-EdgeHeadlessCases` ma jedno wywołanie (`tools/check-checks-module.ps1:1910`, w ciele `try` z `:1097`). Reguła `edge-cases-never-skip` czyta tylko ciało funkcji. Gdy ktoś usunie wywołanie albo owinie je w `if (-not $NoDesktop)`, bieg z `-NoDesktop` nie drukuje żadnej linii tych przypadków, a bramka zostaje zielona (retro epiki, D1). Przełącznik `-EdgeOnly` (`:442-448`) z prawdziwym Edge nie biegnie w żadnym teście ani kroku bramki (D15).

**Approach:** Nowy przypadek AST `edge-cases-called` w `check-checks-module.ps1` sprawdza, że skrypt ma dokładnie jedno wywołanie `Invoke-EdgeHeadlessCases` na najwyższym poziomie bloku głównego i dokładnie jedno w gałęzi `if ($EdgeOnly)`, a żadnego innego. Próby ujemne biegną na źródle w pamięci: na krótkich źródłach i na kopii własnego źródła z usuniętym albo owiniętym wywołaniem. Nowy przypadek `edge-only-runs-the-seven-cases` uruchamia skrypt jako dziecko z `-EdgeOnly` i prawdziwym headless Edge i wymaga 7 linii `CASE PASS`.

## Boundaries & Constraints

**Always:**
- Reguła `edge-cases-called` (nowa funkcja, np. `Get-EdgeCallProblems -Ast <ScriptBlockAst>`, zwraca listę tekstów problemów; pusta lista = dobrze). Szuka każdego `CommandAst` z `GetCommandName()` równym `Invoke-EdgeHeadlessCases` (bez wielkości liter) w całym AST, także w funkcjach i blokach skryptu.
  - Wywołanie główne: między wywołaniem a `EndBlock` korzenia stoją tylko `PipelineAst` i `StatementBlockAst` będące ciałem (`Body`) `TryStatementAst`; nie blok `catch` ani `finally`, nie `if`, pętla, `switch`, funkcja ani blok skryptu. Musi być dokładnie jedno.
  - Wywołanie `-EdgeOnly`: w ciele `if` na najwyższym poziomie `EndBlock`, z jedną klauzulą, bez `else`, z warunkiem `$EdgeOnly` (sama zmienna). Musi być dokładnie jedno.
  - Każde inne wywołanie i każdy brak to problem. Tekst problemu ma nazwę `Invoke-EdgeHeadlessCases`, numer linii wywołania (gdy jest) i powód. Gdy warunek `if` nad wywołaniem czyta `$NoDesktop` (zmienna z zakresem albo bez, jak w `Get-EdgeFunctionSkipProblems`), tekst ma `$NoDesktop`.
- Przypadek `edge-cases-called` biegnie zawsze (zwykły bieg i `-NoDesktop`; w `-EdgeOnly` nie, bo ta gałąź kończy się przed regułami AST). Stoi obok `edge-cases-never-skip`, poza `try`. `Report -Name 'edge-cases-called'` jest PASS tylko gdy: plik bez błędów parsowania i 0 problemów reguły na własnym AST; każda próba ma oczekiwany wynik i 0 błędów składni. Szczegół FAIL listuje problemy i źle ocenione próby (wzór: `edge-cases-never-skip`, `:487-504`).
- Próby na krótkich źródłach (minimum): `clean` (wywołanie w `if ($EdgeOnly) { ...; exit 0 }` i w ciele `try`) → 0; `removed` (tylko gałąź `-EdgeOnly`) → 1 lub więcej; `in-not-nodesktop` (`try { if (-not $NoDesktop) { Invoke-EdgeHeadlessCases } }`) → 1 lub więcej z `$NoDesktop`; `two-calls` → 1 lub więcej; `in-catch` → 1 lub więcej; `in-function` → 1 lub więcej; `no-edge-only-call` → 1 lub więcej.
- Próby na własnym źródle w pamięci: tekst `$PSCommandPath`, w którym wywołanie główne (położenie z `Extent` AST) jest (a) usunięte, (b) zastąpione przez `if (-not $NoDesktop) { Invoke-EdgeHeadlessCases }`. Każda kopia parsuje się bez błędu i daje 1 lub więcej problemów; (b) z `$NoDesktop`. Plik na dysku się nie zmienia.
- Przypadek `edge-only-runs-the-seven-cases`: dziecko tej samej edycji (`$edgeOnlyHost`, wzór `:1831-1836`) z `-NoProfile -ExecutionPolicy Bypass -File $PSCommandPath -EdgeOnly`, ze zwykłym środowiskiem (Edge jest). PASS tylko gdy: kod 0; dokładnie 7 linii `CASE *`; dla każdej nazwy z `$edgeHeadlessCases` linia `CASE PASS <nazwa>`; jedna linia `All module cases passed.`. Szczegół FAIL: kod, brakujące nazwy i całe wyjście (wzór `:1858-1859`). Brak `msedge.exe` daje FAIL tego przypadku, nie SKIP (AD-19). Stoi w bloku przypadków `-EdgeOnly` (`:1828-1859`), w `try`.
- Komentarz `:1828-1830` („The run with an Edge is the command of the plan … not a case of the gate”) i pomoc (`.DESCRIPTION`: opis przypadków Edge `:85-87`, opis `-EdgeOnly` `:130-134`) zgadzają się z kodem: nazywają oba nowe przypadki i mówią, że bieg `-EdgeOnly` z Edge jest teraz przypadkiem bramki.
- Lista `$edgeHeadlessCases`, `$deferredEdgeCases = @()`, `Invoke-EdgeHeadlessCases` (ciało), gałąź `-EdgeOnly` (`:437-448`), `Get-NoDesktopBranchProblems`, `Get-EdgeFunctionSkipProblems` i ich próby zostają bez zmian. Wywołanie `:1910` zostaje tam, gdzie jest.
- Plik `.ps1` zostaje ASCII, CRLF, bez BOM (pierwsze bajty `3c 23 0d`). Edycje przez narzędzie PowerShell albo skrypt w pliku poza repo (np. `%TEMP%\mediastation-briefs\4.20-edit-*.py`); po każdej edycji `git diff --stat` i sprawdzenie, że zmieniły się tylko moje linie (AGENTS.md, „Known pitfalls”).

**Never:**
- Pliki 4.22 (`web/tsconfig*.json`, typy harnessu), 4.24 (komentarze `run-gates.ps1`, ADR, `ci.yml`, `release.yml`, `cut-release.ps1`, `coverage-map.schema.md`), reguła wyboru celu (4.21: `Select-CdpPageTarget`, `selectPageTarget`, przypadki `select-cdp-page-target-*`).
- `tools/run-gates.ps1` (nowy próg „7 × `CASE PASS`” w bramce), `tools/MediaStation.Checks.psm1`, `tools/coverage-map.json`, testy C#, architektura. Wpis DW-410. Tekst starszych wpisów DW.
- Zmiana treści 7 przypadków Edge albo ich nazw.
- Edge z oknem, konto Netflix, żywy check `tools/check-*`, aplikacja MediaStation, bieg `check-checks-module.ps1` bez `-NoDesktop` i bez `-EdgeOnly` (przypadki pulpitu), testy `Category=Desktop`.

## I/O & Edge-Case Matrix

| Scenario | Input / State | Expected Output / Behavior | Error Handling |
|----------|--------------|---------------------------|----------------|
| Plik bez zmian | `check-checks-module.ps1 -NoDesktop`, 5.1 i 7, ALDER z Edge 158 | `CASE PASS edge-cases-called`, `CASE PASS edge-only-runs-the-seven-cases`, 7 × `CASE PASS` nazw `$edgeHeadlessCases`, 8 × `CASE SKIP …: -NoDesktop`, `NODESKTOP excluded=8`, `DEFERRED excluded=0`, kod 0; `CASE PASS` 200 (było 198) | — |
| Wywołanie usunięte | kopia źródła w pamięci bez `:1910` | reguła: 1 lub więcej problemów (brak wywołania głównego) | próba w przypadku `edge-cases-called` |
| Wywołanie w `if (-not $NoDesktop)` | kopia źródła w pamięci, wywołanie owinięte | reguła: 1 lub więcej problemów z `$NoDesktop` i linią | jw. |
| Drugie wywołanie, w `catch`, w funkcji | krótkie źródła | 1 lub więcej problemów każde | jw. |
| Brak wywołania `-EdgeOnly` | krótkie źródło bez `if ($EdgeOnly)` | 1 lub więcej problemów | jw. |
| Mutacja na dysku | `:1910` owinięte w `if (-not $NoDesktop) { … }` w pliku roboczym, bieg `-NoDesktop` | `CASE FAIL edge-cases-called` z `$NoDesktop` w szczególe, 0 linii 7 nazw Edge poza dzieckiem, `FAILED: 1 problem(s)`, kod 1 | jednorazowy bieg dev, plik przywrócony |
| `-EdgeOnly` z Edge | dziecko `-EdgeOnly` tej edycji | kod 0, 7 × `CASE PASS`, `All module cases passed.` | brak linii albo kod ≠ 0 → `CASE FAIL edge-only-runs-the-seven-cases` |
| Brak Edge | proces z `ProgramFiles`, `ProgramFiles(x86)`, `LOCALAPPDATA` na pustym katalogu, `-NoDesktop` | 7 × `CASE FAIL` z `msedge.exe not found` i `CASE FAIL edge-only-runs-the-seven-cases`; 0 `CASE SKIP` z innym powodem niż `-NoDesktop`; kod 1 | FAIL, nigdy SKIP (AD-19) |

</intent-contract>

## Code Map

- `tools/check-checks-module.ps1` (2152 linie, 197131 bajtów, ASCII, CRLF, bez BOM) -- jedyny plik kodu tej zmiany.
  - Pomoc: przypadki Edge i `edge-cases-never-skip` `:82-87`; `edge-cases-list` `:90-91`; opis `-EdgeOnly` `:130-134`; `.PARAMETER EdgeOnly` `:157-158`.
  - `param([switch]$NoDesktop, [switch]$EdgeOnly)` `:166`; `$deferredEdgeCases = @()` `:189`; `$edgeHeadlessCases` `:193-196`; `Report` `:200-204` (przez `Write-CaseResult` z `$caseLedger`: drugi `CASE` o tej samej nazwie rzuca, więc nowe nazwy muszą być nowe).
  - `Get-NoDesktopCondition` `:212-221` (wzór rozpoznania warunku `if`; do odczytu, nie zmieniać).
  - `Invoke-EdgeHeadlessCases` `:348-435` (bez zmian).
  - Gałąź `-EdgeOnly` `:437-448` (bez zmian; tu drugie dozwolone wywołanie `:444`).
  - Reguły AST, biegną zawsze: `nodesktop-cases-in-branch` `:453-457` (`$ownAst` z `ParseFile($PSCommandPath, …)` — do użycia też dla nowej reguły), `edge-cases-list` `:459-472`, `edge-cases-never-skip` `:474-504` (wzór funkcji, prób i `Report`), `nodesktop-branch-rule` `:506-538`. Nowy przypadek: po `:504`.
  - Blok `try` przypadków `:1097-2138`, `finally` `:2139-2143`. Przypadki `-EdgeOnly` jako dziecko: `:1828-1859` (`edge-only-refuses-nodesktop`, `edge-only-without-edge-fails`; komentarz `:1828-1830` do zmiany). Nowy przypadek: po `:1859`.
  - Wywołanie główne `:1909-1910` (bez zmian).
  - Linie końcowe `NODESKTOP`/`DEFERRED` `:2145-2149`, werdykt `:2150-2152`.
- `tools/run-gates.ps1` (do odczytu) -- krok 10 biegnie `check-checks-module` z `-NoDesktop` w 5.1 i 7 (`:216`); każdy `CASE` trafia do `cases.jsonl` (`:980`); dozwolony SKIP tylko `-NoDesktop`. Bramka nie zna nazw przypadków, więc nowe przypadki nie wymagają zmian w bramce ani w mapie (`tools/test-coverage-map.ps1` wymaga pozycji mapy tylko dla `$desktopCases`).
- `tests/MediaStation.Core.Tests/BrowserAutomationGuardTests.cs:35` (do odczytu) -- `check-checks-module.ps1` jest na liście DW-404 (własny `ClientWebSocket`); zmiana nie dodaje klienta WebSocket.
- Kontynuacja: plan 4.7 (`story-siedem-przypadkow-edge-wraca-do-bramki-lista-odroczona-znika-plan.md`), ryzyko resztkowe (1) i Review Triage Log (wiersz „nic nie sprawdza, że `Invoke-EdgeHeadlessCases` jest wywołana”); plan 4.15 N3 („nowy sprawdzian, osobny ticket”).

## Tasks & Acceptance

**Execution:**
- [x] `tools/check-checks-module.ps1` -- funkcja reguły wywołań (np. `Get-EdgeCallProblems`) i przypadek `edge-cases-called` po `:504`: reguła na `$ownAst`, próby na krótkich źródłach, dwie próby na własnym źródle w pamięci (usunięte, owinięte w `if (-not $NoDesktop)`) -- D1, verify (1).
- [x] `tools/check-checks-module.ps1` -- przypadek `edge-only-runs-the-seven-cases` po `:1859` (dziecko `-EdgeOnly` z Edge, 7 × `CASE PASS`, kod 0) i nowy komentarz `:1828-1830` -- D15, verify (2).
- [x] `tools/check-checks-module.ps1` -- pomoc `.DESCRIPTION` (`:82-91`, `:130-134`) opisuje oba przypadki; `git diff --stat` tylko ten plik i plan -- spójność tekstu z kodem.
- [x] `_bmad-output/initiative-headless-tests/tickets/epic-kontrakt-strony-headless/tickets/story-straznik-wywoania-siedmiu-przypadkow-edge-i-test-przeacznika-plan.md` (ten plan) -- zapis komend, kodów, commitu, czasów, logów i biegu mutacji w `## Verification` -- dowód (AD-20, „Czas bramki”).

**Acceptance Criteria:**
- Given gałąź z całą zmianą na ALDER, when biegnie `powershell -NoProfile -ExecutionPolicy Bypass -File tools/check-checks-module.ps1 -NoDesktop` i to samo w `pwsh`, then w obu kod 0, `CASE PASS edge-cases-called`, `CASE PASS edge-only-runs-the-seven-cases`, 7 × `CASE PASS` nazw `$edgeHeadlessCases`, 8 × `CASE SKIP …: -NoDesktop` i żadnego innego `SKIP`, `NODESKTOP excluded=8`, `DEFERRED excluded=0`, a liczba `CASE PASS` jest co najmniej 200 (baza 198).
- Given plik roboczy, w którym wywołanie `:1910` jest owinięte w `if (-not $NoDesktop) { … }`, when biegnie `pwsh -NoProfile -File tools/check-checks-module.ps1 -NoDesktop`, then kod 1, linia `CASE FAIL edge-cases-called` z `$NoDesktop` w szczególe; to samo z wywołaniem usuniętym daje `CASE FAIL edge-cases-called`; po obu biegach plik jest przywrócony (`git status` czysty dla `tools/`).
- Given gałąź z całą zmianą, when biegnie `pwsh -NoProfile -File tools/check-checks-module.ps1 -EdgeOnly` i to samo w `powershell`, then kod 0, 7 × `CASE PASS`, 0 `SKIP`, 0 `FAIL` (kontrakt `-EdgeOnly` bez zmian).
- Given proces `pwsh` z `ProgramFiles`, `ProgramFiles(x86)` i `LOCALAPPDATA` na pustym katalogu, when biegnie w nim `tools/check-checks-module.ps1 -NoDesktop`, then kod 1, 7 × `CASE FAIL <nazwa Edge>` z `msedge.exe not found`, `CASE FAIL edge-only-runs-the-seven-cases` i 0 linii `CASE SKIP` z powodem innym niż `-NoDesktop`.
- Given gałąź z całą zmianą na ALDER, when biegnie `pwsh -NoProfile -File tools/run-gates.ps1 -Ref 4.20`, then `GATE PASS`, kod 0, linia `CHECKS runs=14 failed=0 desktopExcluded=16 deferred=0`, linia `DOTNET … failed=0 skipped=0`, a logi `check-checks-module-5.1.log` i `-7.log` mają `CASE PASS edge-cases-called` i `CASE PASS edge-only-runs-the-seven-cases`.

## Implementation Notes

Dev 4.20, ALDER, 2026-12-11. Kod: commit `e8a1f1ff` (tylko `tools/check-checks-module.ps1`, +115/-2, ASCII, CRLF, bez BOM, pierwsze bajty `3c 23 0d`).

- `Get-EdgeCallProblems -Ast` (po `edge-cases-never-skip`): idzie od każdego `CommandAst` `Invoke-EdgeHeadlessCases` w górę przez `PipelineAst`, `TryStatementAst` i ciało `try`; dojście do `EndBlock` korzenia = wywołanie główne. Ciało `if` na najwyższym poziomie, jedna klauzula, bez `else`, warunek `$EdgeOnly` = wywołanie `-EdgeOnly`. Wszystko inne (`catch`, `finally`, `if`, pętla, funkcja, blok skryptu) to problem z linią i powodem; gdy któryś `if` nad wywołaniem czyta `$NoDesktop`, tekst ma `$NoDesktop`. Dokładnie jedno wywołanie każdego rodzaju, inaczej problem z liczbą.
- Przypadek `edge-cases-called`: reguła na `$ownAst`; 15 prób na krótkich źródłach (`clean`, `clean-bare-top-level`, `clean-lower-case`, `removed`, `in-not-nodesktop`, `in-nodesktop-else`, `two-calls`, `in-catch`, `in-finally`, `in-function`, `in-script-block`, `in-loop`, `no-edge-only-call`, `edge-only-with-else`, `edge-only-other-condition`); dwie kopie własnego źródła w pamięci (wywołanie główne = ostatnie wywołanie w tekście; usunięte i owinięte w `if (-not $NoDesktop)`), każda parsuje się bez błędu i daje problem (owinięta z `$NoDesktop`).
- Przypadek `edge-only-runs-the-seven-cases` po `edge-only-without-edge-fails`: dziecko `-EdgeOnly` z prawdziwym Edge; kod 0, 7 linii `CASE PASS <nazwa>`, dokładnie 7 linii `CASE *`, jedna linia `All module cases passed.`. Komentarz i pomoc zaktualizowane.
- Niespodzianka 1: pierwsza wersja prób `in-not-nodesktop` i `in-nodesktop-else` miała `try { ... }` bez `catch` i `finally` (błąd składni); bieg 1 był czerwony (`CASE FAIL edge-cases-called`, `4.20-dev-test-1.log`); naprawione `finally { }`, bieg 2 zielony.
- Niespodzianka 2: bieg `-NoDesktop` trwa 72-78 s (baza planu 46-51 s): ok. +7-10 s to nowe dziecko `-EdgeOnly`, reszta to obciążenie maszyny przez równoległe tickety (nie mierzone osobno).

## Plan Change Log

## Review Triage Log

### 2026-12-11 — Review pass
- verdicts: 20 findings — high 0, medium 0, low 13, false 7, maybe-false 0
- findings:
  - `[low]` `[reject]` (blind-hunter 1) Reachability not checked: an `exit`, `return` or `throw` before the main call keeps the call "present" but it never runs — prawdziwe, ale mało prawdopodobne; poprawka to analiza przepływu sterowania (więcej niż bezpośrednia poprawka), a decyzja planu (Design Notes) to reguła ścisła bez analizy przepływu. Ograniczenie opisane w pomocy (patrz wiersz o pomocy).
  - `[low]` `[patch]` (blind-hunter 2) `$EdgeOnly` condition match ignores `script:`/`global:`/`local:` prefixes, unlike the `$NoDesktop` match — fałszywa czerwień dla `$script:EdgeOnly`; poprawka: ten sam `-replace '^(script|global|local):'` i próba `clean-scoped-edge-only` (commit `ad4404b1`).
  - `[low]` `[patch]` (blind-hunter 3a) Probes `removed`, `two-calls`, `own-source-removed` match on the rule name, which every problem text has — poprawka: dopasowanie `the main block has 0 call(s)` / `has 2 call(s)`; to samo w `no-edge-only-call` (`the branch if ($EdgeOnly) has 0 call(s)`) (commit `ad4404b1`).
  - `[low]` `[patch]` (blind-hunter 3b) `Get-EdgeCallProblems` is called twice per probe — poprawka: jeden wynik użyty do tekstu i liczby (commit `ad4404b1`).
  - `[low]` `[patch]` (blind-hunter 4) Probe coverage incomplete (switch, two calls in the `-EdgeOnly` branch, negated condition) — dodane próby `in-switch`, `two-edge-only-calls`, `edge-only-negated`, `clean-scoped-edge-only`; pętla `while` i `elseif` nie dodane (ta sama gałąź kodu co `in-loop` i `edge-only-with-else`) (commit `ad4404b1`).
  - `[low]` `[patch]` (blind-hunter 5) The own-source mutation assumes the main call is the last call in the text — poprawka: mutacja `own-source-removed` wymaga tekstu `the main block has 0 call(s)`, więc usunięcie wywołania `-EdgeOnly` zamiast głównego dałoby czerwień (commit `ad4404b1`).
  - `[low]` `[reject]` (blind-hunter 6) The child run of `-EdgeOnly` has no timeout of its own, and Edge now runs twice per run — brak limitu to wzór wszystkich dzieci tego pliku; zawieszenie ogranicza limit kroku bramki (`-StepTimeoutMinutes`); koszt drugiego biegu Edge jest decyzją `(auto)` w Design Notes (ok. +8 s).
  - `[false]` `[reject]` (blind-hunter 7) `All module cases passed.` compared without `Trim()` — bieg 5.1 i 7 daje linię dokładnie bez białych znaków (zielone biegi 2, 3, 8); `Trim()` w sąsiednim przypadku dotyczy wciętej linii `msedge.exe not found`.
  - `[false]` `[reject]` (blind-hunter 8) The no-Edge environment may not be restored before the real-Edge child — blok `finally` przywraca `ProgramFiles`, `ProgramFiles(x86)` i `LOCALAPPDATA` przed nowym przypadkiem; dowód: zielony `edge-only-runs-the-seven-cases` z prawdziwym Edge.
  - `[low]` `[patch]` (blind-hunter 9) Header docs incomplete: no statement of what the rule cannot find — dopisane zdanie: reguła czyta położenie wywołań, nie przepływ sterowania; `exit`, `return` i `throw` przed wywołaniem głównym nie są wykrywane (commit `ad4404b1`). Reszta uwagi (akapit `-NoDesktop`) bez zmian: akapit już mówi, że 7 przypadków Edge biegnie jak inne, a nowy przypadek ma własny opis.
  - `[low]` `[reject]` (edge-case-hunter 1) `exit`/`return`/`throw` before the main call — duplikat wiersza blind-hunter 1, ta sama decyzja.
  - `[low]` `[reject]` (edge-case-hunter 2) A second function named `Invoke-EdgeHeadlessCases` could shadow the real one — mało prawdopodobne; wymaga celowego dodania drugiej definicji, a poprawka to nowa reguła o definicjach (więcej niż bezpośrednia poprawka).
  - `[low]` `[reject]` (edge-case-hunter 3) The `-EdgeOnly` child has no timeout — duplikat wiersza blind-hunter 6.
  - `[low]` `[patch]` (edge-case-hunter 4) `$script:EdgeOnly` classified as other — duplikat wiersza blind-hunter 2, ta sama poprawka.
  - `[false]` `[reject]` (intent-alignment a) "Top level of the main block" is widened to the body of a `try` — to decyzja `(auto)` planu (Design Notes) i prawdziwe wywołanie stoi w ciele `try`; ścisłe odczytanie odrzuciłoby plik w obecnym kształcie.
  - `[false]` `[reject]` (intent-alignment b) The guard checks the AST, not what the run prints — zakres ticketu mówi "nowy przypadek AST"; mutacja na dysku (AC 2) pokazuje czerwień na poziomie linii `CASE` i kodu wyjścia.
  - `[false]` `[reject]` (intent-alignment c) The `-EdgeOnly` test needs a real Edge and Edge runs twice per run — decyzja `(auto)` w Design Notes (AD-18, AD-19, koszt ok. +8 s); brak Edge to `CASE FAIL`, nie SKIP, zgodnie z AD-19.
  - `[false]` `[reject]` (intent-alignment d) The rule for the `-EdgeOnly` branch is stricter than the scope text — to ten sam wybór ścisłej reguły (Design Notes); poluzowanie daje drogę do ukrycia wywołania.
  - `[false]` `[reject]` (intent-alignment e) Verify (3) and (4) concern the whole gate, outside this one file — granica `Never` zakazuje zmian `run-gates.ps1` i map; bramka nie zna nazw przypadków; dowód: gate exit 0 i logi kroków (Verification).
  - `[low]` `[patch]` (intent-alignment f) The main call is the last call by offset, a layout assumption — ta sama poprawka co blind-hunter 5 (commit `ad4404b1`).
## Design Notes

- Decision (2026-12-11 (auto), Plan 4.20): „najwyższy poziom bloku głównego” to `EndBlock` skryptu albo ciało `try` na tym poziomie (także zagnieżdżone ciała `try`). Powód: dzisiejsze wywołanie `:1910` stoi w ciele `try` z `:1097`, a ciało `try` biegnie zawsze. `catch` i `finally` się nie liczą: `catch` biegnie tylko po błędzie, a w `finally` wywołanie biegłoby po sprzątaniu.
- Decision (2026-12-11 (auto), Plan 4.20): reguła jest ścisła (każde `if`, pętla, `switch`, funkcja, blok skryptu nad wywołaniem to problem), a nie tylko „nie w gałęzi `$NoDesktop`”. Powód: warunek z innej zmiennej (np. `$skipEdge = $NoDesktop`) też wyłącza przypadki, a ścisła reguła nie potrzebuje analizy przepływu. Tekst problemu nazywa `$NoDesktop`, gdy warunek czyta tę zmienną, bo verify (1) chce czerwieni z nazwą reguły i powodem.
- Decision (2026-12-11 (auto), Plan 4.20): `-EdgeOnly` z Edge jest przypadkiem w zwykłym biegu (nie self-testem bramki), bo od 4.7 bieg `-NoDesktop` i tak startuje headless Edge (L4, AD-18, AD-19). Koszt: bieg `-EdgeOnly` trwa 7,4 s w każdej edycji (Record, plan), więc krok `check-checks-module` rośnie o ok. 8 s w każdej edycji, bramka o ok. 15–17 s. Nowe kroki i przypadki Edge mają zgodę `(auto)` w Notes epiki (2026-12-03, 2026-12-11).
- Decision (2026-12-11 (auto), Plan 4.20): bieg z mutacją na dysku (AC 2) to jednorazowy dowód w planie, nie stały przypadek. Stały dowód to próby w pamięci (verify (1)); bieg na dysku pokazuje, że czerwień wychodzi na poziom linii `CASE` i kodu wyjścia. Dev robi go po commicie kodu i przywraca plik przez `git restore tools/check-checks-module.ps1`; potem `git status` czysty.
- Szkic klasyfikacji (szczegóły należą do dev):
  ```powershell
  $p = $call.Parent  # PipelineAst
  while ($p -ne $root.EndBlock) {
      if ($p -is [StatementBlockAst] -and $p.Parent -is [TryStatementAst] -and $p.Parent.Body -eq $p) { $p = $p.Parent.Parent; continue }
      if ($p -is [PipelineAst]) { $p = $p.Parent; continue }
      return 'nested'   # if / loop / catch / function ...
  }
  ```

## Verification

**Commands:**
- `powershell -NoProfile -ExecutionPolicy Bypass -File tools/check-checks-module.ps1 -NoDesktop` i `pwsh -NoProfile -File tools/check-checks-module.ps1 -NoDesktop` -- expected: jak AC 1; zapisać czas każdej edycji i liczby `CASE PASS`/`SKIP`/`FAIL`.
- `powershell -NoProfile -ExecutionPolicy Bypass -File tools/check-checks-module.ps1 -EdgeOnly` i to samo w `pwsh` -- expected: kod 0, 7 × `CASE PASS`, 0 `SKIP`/`FAIL`.
- Mutacja na dysku (po commicie kodu; skrypt edycji poza repo): (a) `:1910` owinięte w `if (-not $NoDesktop) { … }`, (b) wywołanie usunięte; po każdej `pwsh -NoProfile -File tools/check-checks-module.ps1 -NoDesktop`, potem `git restore tools/check-checks-module.ps1` -- expected: jak AC 2; `git status --short` pusty po przywróceniu.
- Bieg bez Edge: `pwsh -NoProfile -Command "$e = Join-Path $env:TEMP ('no-edge-' + [guid]::NewGuid()); New-Item -ItemType Directory $e | Out-Null; $env:ProgramFiles = $e; ${env:ProgramFiles(x86)} = $e; $env:LOCALAPPDATA = $e; & ./tools/check-checks-module.ps1 -NoDesktop; exit $LASTEXITCODE"` -- expected: jak AC 4. Inne `CASE FAIL` przez zmienione `LOCALAPPDATA` (w 4.7: `start-test-task-missing`) zapisać, ale nie są celem.
- Po biegach z Edge: `@(Get-CimInstance Win32_Process -Filter "Name='msedge.exe'" | Where-Object CommandLine -like '*check-fetch-live-*').Count` -- expected: `0`.
- Bajty i zakres: `git diff --stat b8f12691b5aae5af1683a8bdf4c6a1e90935c3c4` -- expected: tylko `tools/check-checks-module.ps1` i ten plan; plik `.ps1` ASCII, CRLF, pierwsze bajty `3c 23 0d`.
- Bramka: `pwsh -NoProfile -File tools/run-gates.ps1 -Ref 4.20` -- expected: jak AC 5; zapisać czas kroków `check-checks-module [5.1]` i `[7]` (baza z logu bramki końcowej epiki: ok. 50 s i 45 s) i sumę kroków (baza 1155,6 s). Bramka biegnie `dotnet test MediaStation.slnx --filter "Category!=Desktop"` raz (krok `dotnet-test`); to jest bieg `dotnet test` z verify (4), osobnego nie ma. Bramka trwa ok. 1155 s plus czekanie na mutex bramki (trzy równoległe tickety): Dev uruchamia ją w tle z limitem co najmniej 45 min (nie 600 s narzędzia) i uruchamia pełną bramkę najwyżej dwa razy. `FAIL gate-mutex` to could-not-run: uruchomić później z nowym `-Ref` (np. `4.20-b`), bez wpisu DW.
- Każdy pełny bieg testów: całe wyjście do `C:\Users\fpiec\AppData\Local\Temp\mediastation-briefs\4.20-dev-test-<k>.log`; ścieżkę, kod wyjścia, commit i nazwę każdego czerwonego testu zapisać w planie.

**Record (plan, ALDER: `COMPUTERNAME` ALDER, płyta B760 Pro RS/D4, Windows 11 Home; 2026-12-11; commit `b8f12691b5aae5af1683a8bdf4c6a1e90935c3c4`, stan bazowy bez zmian kodu; logi w `C:\Users\fpiec\AppData\Local\Temp\mediastation-briefs\`):**
- `powershell -NoProfile -ExecutionPolicy Bypass -File tools/check-checks-module.ps1 -NoDesktop` (PowerShell 5.1.26100.10248): kod 0, 50,6 s; 198 `CASE PASS`, 8 `CASE SKIP` (wszystkie `-NoDesktop`), 0 `CASE FAIL`; `NODESKTOP excluded=8`, `DEFERRED excluded=0`; `4.20-plan-test-1.log`. Brak czerwonych testów.
- `pwsh -NoProfile -File tools/check-checks-module.ps1 -NoDesktop` (PowerShell 7.7.1): kod 0, 45,7 s; te same liczby; `4.20-plan-test-2.log`. Brak czerwonych testów.
- `-EdgeOnly`: 5.1 kod 0, 7,4 s; pwsh kod 0, 7,4 s; w obu 7 `CASE PASS`, 0 `SKIP`, 0 `FAIL`, `All module cases passed.`; `4.20-plan-test-3.log`, `4.20-plan-test-4.log`. Brak czerwonych testów.
- Po biegach z Edge: 0 procesów `msedge.exe` z `check-fetch-live-` w linii poleceń.
- AST pliku bazowego: 0 błędów parsowania; dwa wywołania `Invoke-EdgeHeadlessCases`: `:444` (ciało `if ($EdgeOnly)` w `EndBlock`) i `:1910` (ciało `try` `:1097-2143` w `EndBlock`). Reguła z tego planu daje więc 0 problemów na pliku bazowym.
- `dotnet test` i bramka: nie uruchomione w etapie plan (kod bez zmian; pełny bieg należy do dev).

**Record (dev, ALDER: `COMPUTERNAME` ALDER; 2026-12-11; logi w `C:\Users\fpiec\AppData\Local\Temp\mediastation-briefs\`):**
- Kod: commit `e8a1f1ff` (`tools/check-checks-module.ps1`, +115/-2; ASCII, CRLF, bez BOM, pierwsze bajty `3c 23 0d`). `git diff --stat b8f12691b5aae5af1683a8bdf4c6a1e90935c3c4`: tylko ten plik i ten plan.
- Bieg 1: `powershell -NoProfile -ExecutionPolicy Bypass -File tools/check-checks-module.ps1 -NoDesktop` (5.1), przed poprawką prób: kod 1, 76,3 s, `CASE FAIL edge-cases-called` (próby `in-not-nodesktop` i `in-nodesktop-else` z błędem składni: `try` bez `finally`); `4.20-dev-test-1.log`. Czerwony test: `edge-cases-called` (naprawiony przed commitem).
- Bieg 2 (5.1, po poprawce): kod 0, 77,9 s; 200 `CASE PASS`, 8 `CASE SKIP` (wszystkie `-NoDesktop`), 0 `CASE FAIL`; `CASE PASS edge-cases-called`, `CASE PASS edge-only-runs-the-seven-cases`, 7 × `CASE PASS` nazw Edge, `NODESKTOP excluded=8`, `DEFERRED excluded=0`; `4.20-dev-test-2.log`.
- Bieg 3 (`pwsh -NoProfile -File tools/check-checks-module.ps1 -NoDesktop`, 7.7.1; commit `e8a1f1ff`): kod 0, 71,6 s; te same liczby (200/8/0); `4.20-dev-test-3.log`.
- `-EdgeOnly`: 5.1 kod 0, 9,9 s; pwsh kod 0, 12,8 s; w obu 7 `CASE PASS`, 0 `SKIP`, 0 `FAIL`, `All module cases passed.`; `4.20-dev-test-4.log`, `4.20-dev-test-5.log`.
- Po biegach z Edge: 0 procesów `msedge.exe` z `check-fetch-live-` w linii poleceń.
- Mutacja na dysku (AC 2; `pwsh -NoProfile -File tools/check-checks-module.ps1 -NoDesktop`, po commicie `e8a1f1ff`, plik przywrócony przez `git restore`): (a) `:2023` owinięte w `if (-not $NoDesktop) { ... }`: kod 1, `CASE FAIL edge-cases-called` ze szczegółem `Invoke-EdgeHeadlessCases is called at line 2023, but it is in the body of a IfStatementAst and an if above it reads $NoDesktop`, `FAILED: 1 problem(s)`, 0 linii 7 nazw Edge (`4.20-dev-mutation-wrap.log`); (b) wywołanie usunięte: kod 1, `CASE FAIL edge-cases-called` (`the main block has 0 call(s) of Invoke-EdgeHeadlessCases, expected 1`), `FAILED: 1 problem(s)`, 0 linii 7 nazw Edge (`4.20-dev-mutation-remove.log`). Po obu: `git status` czysty dla `tools/`.
- Bieg bez Edge (AC 4; `ProgramFiles`, `ProgramFiles(x86)`, `LOCALAPPDATA` na pustym katalogu, `pwsh`, `-NoDesktop`): kod 1; 7 × `CASE FAIL <nazwa Edge>` z `msedge.exe not found`, `CASE FAIL edge-only-runs-the-seven-cases`, 0 `CASE SKIP` z powodem innym niż `-NoDesktop`. Inny `CASE FAIL` przez zmienione `LOCALAPPDATA`: `start-test-task-missing` (jak w 4.7, nie cel). `4.20-dev-noedge.log`.
- `dotnet test --filter "Category!=Desktop"`: bieg bramki (krok `dotnet-test`, raz): 6367 testów, 0 nieudanych, 0 pominiętych, 2 min 14 s (`4.20-gate\dotnet-test.log`). Czerwone testy: brak.
- Bramka: `pwsh -NoProfile -File tools/run-gates.ps1 -Ref 4.20` na commicie `48ff6172` (kod z `e8a1f1ff`), jeden pełny bieg: kod wyjścia 0 (= każdy krok PASS i brak nieudanych i pominiętych testów, wg opisu `run-gates.ps1`); ok. 20 min od startu kroków do końca (06:08 do 06:28). Przekierowanie wyjścia bramki do `4.20-dev-test-6.log` dało plik pusty (0 bajtów), więc linii `GATE PASS`, `CHECKS ...` i `DOTNET ...` nie widziałem w wyjściu; dowód zastępczy to kod 0 i logi kroków w `C:\Users\fpiec\AppData\Local\Temp\mediastation-briefs\4.20-gate\`: `selftests.log` (`SELFTESTS PASS: 25 checks x 2 editions + node --test (5 files)`), `coverage-map.log` (`MAPTEST PASS`), `check-checks-module-5.1.log` i `-7.log` (po 200 `CASE PASS`, 8 `CASE SKIP`, 0 `CASE FAIL`, `CASE PASS edge-cases-called`, `CASE PASS edge-only-runs-the-seven-cases`, `NODESKTOP excluded=8`, `DEFERRED excluded=0`); czas kroków `check-checks-module` ok. 57 s [5.1] i 51 s [7] (baza ok. 50 s i 45 s). Brak czerwonych kroków i testów. Epic Lead uruchamia bramkę scalającą i ma własne wyjście.
- Po przeglądzie (poprawki prób, commit `ad4404b1`, kod reguły bez zmiany poza prefiksem zakresu `$EdgeOnly`): `check-checks-module.ps1 -NoDesktop` 5.1 kod 0, 60,2 s, 200 `CASE PASS`, 8 `SKIP` (`-NoDesktop`), 0 `FAIL` (`4.20-dev-test-7.log`); pwsh kod 0, 52,7 s, te same liczby (`4.20-dev-test-8.log`); `-EdgeOnly` 5.1 kod 0, 7,4 s i pwsh kod 0, 7,1 s, w obu 7 `CASE PASS` (`4.20-dev-test-9.log`, `-10.log`); 0 procesów `msedge.exe` z `check-fetch-live-`. Mutacja na dysku powtórzona: owinięcie `:2028` w `if (-not $NoDesktop)` kod 1, `CASE FAIL edge-cases-called` ze szczegółem z `$NoDesktop`; usunięcie wywołania kod 1, `CASE FAIL edge-cases-called` (`the main block has 0 call(s)`); w obu 0 linii 7 nazw Edge; plik przywrócony, `git status` czysty (`4.20-dev-mutation2-wrap.log`, `-remove.log`). Czerwonych testów brak.
- Bramka 2 (ostatni bieg, ostateczny dowód): `pwsh -NoProfile -File tools/run-gates.ps1 -Ref 4.20-b` (przekierowanie przez `cmd /c`), commit `6934ca7d` (kod z `ad4404b1`), kod 0, ostatnia linia `GATE PASS`; `CHECKS runs=14 failed=0 desktopExcluded=16 deferred=0`; `DOTNET passed=6367 failed=0 skipped=0 desktopExcluded=110`; `EDGE version=158.0.4370.61`; `MAP covered=18 live-only=252 gap=15`. Czasy kroków: `check-checks-module` 57,3 s [5.1] i 51,9 s [7] (baza ok. 50 s i 45 s), `dotnet-test` 147,3 s, `selftests` 481,9 s; suma kroków ok. 1179 s (baza 1155,6 s). Logi kroków `4.20-b-gate\check-checks-module-5.1.log` i `-7.log`: po 200 `CASE PASS`, `CASE PASS edge-cases-called`, `CASE PASS edge-only-runs-the-seven-cases`, 8 `SKIP` (`-NoDesktop`), 0 `FAIL`. Wyjście bramki: `4.20-dev-test-11.log`. Czerwonych kroków i testów brak. Bramka 1 (`-Ref 4.20`, commit `48ff6172`) też dała kod 0, ale jej wyjście było puste (patrz wyżej): ostateczny dowód to bramka 2.
**Live (not-applicable: live checks off):**
- Przypadki pulpitu `check-checks-module.ps1` (bieg bez `-NoDesktop` i bez `-EdgeOnly`): `not-applicable`, powód `live checks off`. Headless Edge w przypadkach Edge i w dziecku `-EdgeOnly` to L4 na profilu tymczasowym, nie żywy check (AD-18, AD-19).
- Bramka na UM760: `not-applicable`, powód `live checks off` (odbiór epiki użytkownika).

## Auto Run Result

Status: ready-for-dev. Etap plan (bmad-build-auto, route `full`, `Halt after planning.`), ran on ALDER (B760 Pro RS/D4, Windows 11 Home), baza `b8f12691b5aae5af1683a8bdf4c6a1e90935c3c4`, 2026-12-11.

- Plan sprawdzony wobec standardu „Ready for Development”: każde zadanie ma plik i akcję; kolejność: reguła, przypadek `-EdgeOnly`, pomoc, zapis; AC w Given/When/Then na liniach `CASE`, kodach wyjścia i wyjściu bramki; bez TBD. Jedna naprawa: zadanie zapisu dostało ścieżkę pliku planu.
- Źródło sprawdzone wobec retro (R1, D1, D15): jedyne wywołanie w zwykłym biegu `:1910` w ciele `try` `:1097`; wywołanie `-EdgeOnly` `:444`; `edge-cases-never-skip` czyta tylko ciało funkcji (`:474-504`); bieg `-EdgeOnly` z Edge nie jest przypadkiem (komentarz `:1828-1830`).
- Testy bazowe: `check-checks-module.ps1 -NoDesktop` kod 0 w 5.1 (50,6 s) i 7 (45,7 s), 198 `CASE PASS`, 8 `SKIP` `-NoDesktop`; `-EdgeOnly` kod 0 w 5.1 i 7 (7,4 s), 7 `CASE PASS`; logi `4.20-plan-test-1.log` do `-4.log`. Kod produktu bez zmian.
- `tickets.py find` przeszedł z folderem epiki (bez kopii `config.user.toml`). Render skilla: `[WinError 5]`, potem `tools/render-skill-retry.py` przeszedł.
- `followup_review_recommended: false` (ustawia go tylko Finalize kroku 4). `warnings`: brak. `deferred`: brak. Nowych wpisów DW: brak.
### Dev 4.20 (bmad-build-auto, krok 3)

Dev na ALDER, 2026-12-11: kod `e8a1f1ff`, zapis `## Verification` powyżej. Zadania 1-3 odhaczone; zadanie zapisu dowodu zrobione w tym zapisie.

### Wynik dev + review (bmad-build-auto, kroki 3-4, `review: thorough`)

Ran on ALDER, 2026-12-11. Status końcowy: `built`. Baza `b8f12691b5aae5af1683a8bdf4c6a1e90935c3c4`.

- Zmiana: `tools/check-checks-module.ps1` (commity `e8a1f1ff`, `ad4404b1`): funkcja `Get-EdgeCallProblems`, przypadek `edge-cases-called` (reguła na własnym AST, 19 prób na krótkich źródłach, 2 próby na kopiach własnego źródła w pamięci), przypadek `edge-only-runs-the-seven-cases` (dziecko `-EdgeOnly` z prawdziwym headless Edge), komentarz i pomoc. Pliki planu: ten plan. Nowych wpisów DW: brak.
- Przegląd (4 soczewki: blind-hunter, edge-case-hunter, verification-gap, intent-alignment): 20 wierszy, high 0, medium 0, low 13, false 7. Poprawki (patch): 8 wierszy low (prefiks zakresu `$EdgeOnly`, dokładniejsze próby, dodatkowe próby, jedno wywołanie reguły na próbę, zdanie w pomocy o braku analizy przepływu). Odroczone: 0. Odrzucone: 5 wierszy low (analiza przepływu, brak limitu czasu dziecka, druga definicja funkcji; powody w logu) i 7 false.
- `followup_review_recommended: false` (żaden patch o poziomie high, mniej niż dwa medium).
- Weryfikacja: `## Verification` (Record, dev): 3 biegi `-NoDesktop` na każdej edycji zielone, `-EdgeOnly` zielone w obu edycjach, mutacje na dysku czerwone jak w AC 2, bieg bez Edge jak w AC 4, bramka 2 `GATE PASS`.
- Ryzyka resztkowe: reguła czyta położenie wywołań, nie przepływ sterowania (`exit`, `return`, `throw` przed wywołaniem głównym nie są wykrywane; opisane w pomocy); bieg `-NoDesktop` jest o ok. 7-10 s dłuższy przez nowe dziecko `-EdgeOnly`; bramka ok. 1179 s.