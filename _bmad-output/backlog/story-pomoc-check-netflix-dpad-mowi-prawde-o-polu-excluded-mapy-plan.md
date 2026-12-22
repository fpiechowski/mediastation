---
title: 'Pomoc `check-netflix-dpad` mówi prawdę o polu `excluded` mapy'
type: chore
ticket: '48'
created: '2026-12-22'
status: built
baseline_revision: '4fa49f3115a561cbc80ce710d59e64f4d7e38855'
route: full
route_source: pinned
risk: low
review: thorough
review_source: pinned
lenses_ran: [blind-hunter, edge-case-hunter, verification-gap, intent-alignment]
review_loop_iteration: 0
followup_review_recommended: false
context: []
warnings: []
deferred:
  - summary: >-
      DW-NEW-backlog-48-1: self-test live-run pada w swiezym worktree na przypadku l5-dotnet-real-command-runs-under-mtp, bo projekty testowe nie sa zbudowane.
    evidence: |-
      backlog-48-dev-test-2.log, FAIL live-run [5.1] i [7]: no build, MediaStation.App.Tests.csproj has no bin\Debug\*\MediaStation.App.Tests.dll. Po dotnet build MediaStation.slnx zielone (k=6).
    location: >-
      tools/live-run.ps1:3048, tools/live-run/l5.ps1:18, tools/run-all-check-selftests.ps1
    severity: low
  - summary: >-
      DW-NEW-backlog-48-2: node --test w run-all-check-selftests.ps1 pada w swiezym worktree, bo web/node_modules nie ma.
    evidence: |-
      backlog-48-dev-test-2.log, FAIL node --test: vitest not found, run npm ci in web/. Po npm ci i npm run contracts zielone (k=6).
    location: >-
      tools/l3-mutation.test.mjs:50, tools/run-all-check-selftests.ps1
    severity: low
---

<intent-contract>

## Intent

**Traces:** REQ-01, REQ-02, REQ-03, REQ-04

**Problem:** Pomoc (comment-based help) `tools/check-netflix-dpad.ps1` mówi w dwóch miejscach, że mapa nie ma pola `excluded` dla tego checku (linie 68-69: „No item has the field today: DW-94 and DW-96 are done (story 7.27), so a run counts all steps”; linie 88-89: „The map has no `excluded` field for this check: DW-94 and DW-96 are done since 7.27, so a run counts all steps 1-17”). Po backlog-40 pozycja `check-netflix-dpad#17` w `tools/coverage-map.json` ma `"excluded": "DW-540"`, więc oba zdania są fałszywe.

**Approach:** Tylko tekst bloku pomocy się zmienia. Zdanie w liniach 68-69 dostaje prawdziwy stan mapy z datą i ticketem (krok 17, DW-540, 2026-12-22, backlog-40) i zdanie, że mapa, nie pomoc, jest źródłem listy. Zdanie w liniach 88-89 znika. Kod, wynik checku i linie `STEP` zostają bez zmiany.

## Boundaries & Constraints

**Always:** Zmiana tylko między `<#` (linia 1) a pierwszym `#>` (linia 141) pliku `tools/check-netflix-dpad.ps1`. Plik zostaje ASCII bez BOM, z końcami linii CRLF w drzewie roboczym (indeks LF; dziś 557 CRLF = 557 LF). Pomoc wymienia każdą pozycję `check-netflix-dpad#<krok>` z polem `excluded` tak, jak w mapie (dziś tylko krok 17, `DW-540`). Tekst mówi, że `Get-MapExclusions` czyta wykluczenia z mapy przy starcie, a stan kroku 17 podaje z datą i ticketem. Tekst pomocy po angielsku (kod i komentarze: angielski, `_bmad/custom/languages.toml`), styl ASD-STE100.

**Never:** Zmiana kodu checku i jego komentarzy poza blokiem pomocy (np. linie 254 i 387), `tools/coverage-map.json`, `tools/coverage-map.schema.md`, `tools/test-coverage-map.ps1`, `tools/live-run.ps1`, `tools/live-run/*`, `tools/check-checks-module.ps1`, `tools/check-browserhost-cdp-reset.ps1`, plików `tools/check-netflix-dpad/*` (`Get-MapExclusions`, `Get-DpadVerdict`, kroki 1-17), innych checków. Wczesne wyjścia (backlog-42, już scalone). Nowy wpis DW. Żywy check, aplikacja, Edge z oknem, konto Netflix. Pełna bramka (`tools/run-gates.ps1` bez `-SelfTest`) i `dotnet test`.

## I/O & Edge-Case Matrix

| ID | Scenario | Input / State | Expected Output / Behavior | Error Handling |
|----|----------|--------------|---------------------------|----------------|
| REQ-01 | pomoc zgodna z mapą | mapa po backlog-40: jedyne `excluded` pozycji `check-netflix-dpad#*` to `DW-540` na `#17` | `Get-Help -Full` (pwsh 7) pokazuje krok 17 z `DW-540` i zdanie, że problem tego kroku idzie do dowodu, ale nie do kodu wyjścia | inny krok lub inny DW w tekście niż w mapie = błąd zmiany |
| REQ-02 | fałszywe zdania znikają | nowy plik | `Select-String -SimpleMatch` dla „The map has no `excluded` field for this check” i „No item has the field today” nie znajduje nic | trafienie = błąd zmiany |
| REQ-03 | stan z datą | wpis DW-540 kiedyś zamknięty, pole usunięte | tekst mówi, że lista jest w mapie (`Get-MapExclusions` przy starcie), a krok 17 i DW-540 to stan „on 2026-12-22 (backlog-40)” | brak |
| REQ-04 | kod bez zmiany | `git diff -U0 4fa49f31 -- tools/check-netflix-dpad.ps1` | każdy nagłówek `@@` dotyczy linii 1-141 (stara i nowa strona); brak bajtu > 127; CRLF = LF w drzewie roboczym | hunk poza blokiem pomocy = błąd zmiany |

</intent-contract>

## Code Map

- `tools/check-netflix-dpad.ps1:1-141` -- blok pomocy (`<#` ... `#>`); 557 linii, ASCII, bez BOM, drzewo robocze CRLF, indeks LF (`git ls-files --eol`: `i/lf w/crlf`).
- `tools/check-netflix-dpad.ps1:64-77` -- akapit „Known red steps”. Linie 64-67 i 69-77 są prawdziwe (pole `excluded` jako jedyny właściciel listy, `Get-MapExclusions` przy starcie, tylko numerowany krok, wiersze `excluded ...` w werdykcie, kod wyjścia). Linia 68 od „No item has the field today” do „steps.” na początku linii 69 jest fałszywa: zmienić (Design Notes).
- `tools/check-netflix-dpad.ps1:88-89` -- koniec linii 88 od „The map has no `excluded` field” i cała linia 89: usunąć. Reszta linii 88 („`foregroundSettleMs` of 300 ms, DW-293) and counts a `foregroundChanged owner=shell` of the show as a problem (DW-291).”) zostaje.
- `tools/check-netflix-dpad.ps1:101`, `:106`, `:118` -- „The line does not know `excluded`”, kod wyjścia, `-BreakStep` w kroku wykluczonym: prawdziwe, bez zmiany.
- `tools/check-netflix-dpad.ps1:254`, `:387` -- komentarze kodu o polu `excluded`: prawdziwe i poza blokiem pomocy, bez zmiany (REQ-04).
- `tools/coverage-map.json:1265-1271` -- `check-netflix-dpad#17`, `live-only`, `"excluded": "DW-540"`. Żadna inna pozycja `check-netflix-dpad#*` nie ma pola (sprawdzone grepem 2026-12-22; drugie pole w mapie to `check-osk-netflix#F5`, `DW-539`). Tylko do odczytu.
- `_bmad-output/initiative-mediastation-mvp/deferred-work.md:5738-5746` -- DW-540, `status: open`: krok 17 daje `FAIL`, bo po wyczyszczeniu ciasteczek kopii serwis pokazuje bramkę profili (DW-113). DW-503 (5340) jest `done` (backlog-40). Tylko do odczytu.
- `tools/check-netflix-dpad/verdict.ps1:112`, `:130` -- `Get-MapItemExclusion`, `Get-MapExclusions`. Tylko do odczytu.
- `tools/coverage-map.schema.md:29` -- wiersz `excluded`: ogólny opis i zdanie o `check-netflix-dpad` („reads the field at its start (`Get-MapExclusions`) and takes it only on a numbered step”). Prawdziwy, bez stanu mapy: bez zmiany.
- Żaden test ani skrypt w repo nie czyta tekstu tych zdań (grep po `tools/`, poza `_bmad-output`, 2026-12-22).

## Tasks & Acceptance

**Execution:**
- [x] `tools/check-netflix-dpad.ps1` -- w linii 68 zastąp „No item has the field today: DW-94 and DW-96 are done (story 7.27), so a run counts all” i „steps.” na początku linii 69 tekstem z Design Notes; usuń koniec linii 88 od „ The map has no `excluded` field” i linię 89; nic poza blokiem pomocy; zachowaj CRLF, ASCII, brak BOM -- REQ-01, REQ-02, REQ-03, REQ-04.
- [x] `_bmad-output/backlog/story-pomoc-check-netflix-dpad-mowi-prawde-o-polu-excluded-mapy-plan.md` -- zapisz stary i nowy akapit (wyjście pierwszej komendy `Get-Help` z `## Verification`), pole `excluded` pozycji `check-netflix-dpad#*` z mapy i każdą komendę z kodem wyjścia, commitem i logiem -- Verify ticketu.

**Acceptance Criteria:**
- REQ-01: WHEN `Get-Help ./tools/check-netflix-dpad.ps1 -Full` runs in PowerShell 7, the output shall name step 17 with `DW-540`, and no other step of this check as excluded.
- REQ-01: WHEN `Get-Help ./tools/check-netflix-dpad.ps1 -Full` runs in PowerShell 7, the output shall say that a problem of the excluded step goes to the evidence but not into the exit code.
- REQ-02: WHEN `Select-String -SimpleMatch` searches the file for „The map has no `excluded` field for this check” and for „No item has the field today”, it shall find no line.
- REQ-03: WHEN `Get-Help ./tools/check-netflix-dpad.ps1 -Full` runs in PowerShell 7, the output shall say that `Get-MapExclusions` reads the excluded steps from the map at the start, and shall give step 17 with `DW-540` as the state on 2026-12-22 (backlog-40).
- REQ-04: WHEN `git diff -U0 4fa49f3115a561cbc80ce710d59e64f4d7e38855 -- tools/check-netflix-dpad.ps1` runs, every hunk header shall start and end inside lines 1-141 on both sides.
- REQ-04: WHEN the changed file is read as bytes, it shall have no BOM, no byte above 127, and the same count of CRLF as of LF.
- REQ-04: WHEN `tools/check-dpad-verdict.ps1`, `tools/run-all-check-selftests.ps1`, `tools/check-checks-module.ps1 -NoDesktop` and `tools/run-gates.ps1 -SelfTest` (5.1 and 7) run, each shall exit 0.

## Implementation Notes

Dev, 2026-12-22, ALDER (B760 Pro RS/D4, Windows 11 Home). Baza `4fa49f31` jest przodkiem HEAD (`git merge-base --is-ancestor`, kod 0). Commit zmiany: `99bd7ad0`.

**Stary tekst (HEAD `4fa49f31`, linie 68-69 i 88-89):**

```
`map: ...` and ends the run with 1 before it starts. No item has the field today: DW-94 and DW-96 are done (story 7.27), so a run counts all
steps. To exclude a newly known red step, add `"excluded": "DW-<n>"` to its item ...
...(DW-291). The map has no `excluded` field
for this check: DW-94 and DW-96 are done since 7.27, so a run counts all steps 1-17.
```

**Nowy tekst (linie 68-71; linia 89 znika, plik ma 558 linii):**

```
`map: ...` and ends the run with 1 before it starts. The map, not this help, holds the list. On 2026-12-22 (backlog-40) one item
has the field: `check-netflix-dpad#17` with DW-540 (after the cookies of the copy are cleared, the service shows the profile gate,
DW-113). So a run counts every step but 17, and a problem of step 17 goes to the evidence but not into the exit code.
To exclude a newly known red step, add `"excluded": "DW-<n>"` to its item ...
```

Linia 88 kończy się teraz na `(DW-291).`.

**Pole `excluded` w `tools/coverage-map.json` (komenda z `## Verification`):** dokładnie `check-netflix-dpad#17 DW-540`.

**Pliki dotknięte:** `tools/check-netflix-dpad.ps1` (tylko blok pomocy, `99bd7ad0`), ten plan, `_bmad-output/initiative-mediastation-mvp/deferred-work.md` (DW-NEW-backlog-48-1 i -2, `bd946fe7`, poprawki po przeglądzie).

**Odstępstwo od planu (reguła briefu, 2026-12-22 (auto)):** plan mówi "bez nowego wpisu DW". Brief Dev każe zapisać wpis DW dla czerwonego kroku, którego ticket nie spowodował. Dwa takie kroki wystąpiły (patrz `## Verification`), więc są dwa wpisy.

**Zaskoczenia:** nowy worktree nie ma `web/node_modules` ani zbudowanych projektów testowych. `run-all-check-selftests.ps1` ich nie przygotowuje. Przed ponownym biegiem wykonałem `npm ci`, `npm run contracts` i `dotnet build MediaStation.slnx` (bez uruchamiania testów .NET).

## Plan Change Log

## Review Triage Log

### 2026-12-22 — Review pass
- verdicts: 12 findings — high 0, medium 0, low 6, false 6, maybe-false 0
- findings:
  - `[false]` `[reject]` (blind-hunter) Zdanie "The map, not this help, holds the list" przeczy dalszej liście stanu — REQ-03 wymaga stanu z datą i ticketem obok zdania, że mapa jest źródłem; tekst robi jedno i drugie, więc nic się nie przeczy.
  - `[false]` `[reject]` (blind-hunter) Linia 64 nadal cytuje "story 7.26, DW-96" — to pochodzenie reguły, prawdziwe historycznie; nie twierdzi, że DW-96 jest bieżącym źródłem listy.
  - `[low]` `[reject]` (blind-hunter) Nowe zdanie powtarza regułę z linii 75-76 — REQ-01 wymaga tego zdania dla kroku 17; usunięcie nie daje korzyści, a zmiana kosztuje pomoc czytelność.
  - `[low]` `[patch]` (blind-hunter) `deferred-work.md` kończy się bez znaku nowej linii — potwierdzone: ostatni bajt `n` (110). Poprawka: dodany `\n`; ten sam błąd co wiersz edge-case-hunter niżej.
  - `[low]` `[patch]` (blind-hunter) `source_spec` DW-NEW-backlog-48-1 cytuje regułę `npm`, a przypadek wymaga budowy .NET, a "Poprawka" daje dwie opcje — poprawka: `source_spec` wskazuje `tools/live-run/l5.ps1:18`, "Poprawka" wybiera jedną drogę (krok w `AGENTS.md` i `fp-lead-core`, właściciel Process Lead).
  - `[low]` `[reject]` (blind-hunter) Dowody wpisów DW wskazują pliki w `%TEMP%` i commit, które mogą zniknąć — oba wpisy cytują w treści komunikat błędu, więc czytelnik nie traci faktu; logi są tylko uzupełnieniem.
  - `[low]` `[reject]` (blind-hunter) DW-NEW-backlog-48-1 i -2 nie mają pola łączącego — wpis -2 w "Poprawka" nazywa -1 po identyfikatorze; pole łączące nie istnieje w formacie wpisu.
  - `[false]` `[reject]` (blind-hunter) Brak testu czytającego blok pomocy i brak biegu na czystej bazie — żaden test nie czyta tych zdań (grep po `tools/`), a przyczyny obu czerwonych kroków wynikają wprost z komunikatów (`no build`, `vitest not found`); bieg po przygotowaniu środowiska jest zielony.
  - `[false]` `[reject]` (edge-case-hunter) Dwa nowe wpisy DW łamią "Never: nowy wpis DW" planu — brief Dev (reguła "czerwony, którego ticket nie spowodował") nakazuje wpis przed ponownym biegiem; reguła briefu jest nowsza i dotyczy tych dwóch czerwonych kroków, nie pracy ticketu.
  - `[low]` `[patch]` (edge-case-hunter) Brak końcowego znaku nowej linii w `deferred-work.md` — jak wyżej; naprawione jednym `\n`.
  - `[false]` `[reject]` (intent-alignment) Diff dotyka drugiej powierzchni (`deferred-work.md`) — jak wiersz edge-case-hunter o DW; wpisy wynikają z reguły briefu, a powierzchnia pomocy (REQ-01..04) jest zmieniona dokładnie.
  - `[false]` `[reject]` (intent-alignment) Brak testu na zmienionej powierzchni — ticket nie wymaga testu bloku pomocy (Verify = `Get-Help`, `git diff`, bajty); sprawdzone komendami z `## Verification`.

## Design Notes

**Dwa fałszywe miejsca, nie jedno (2026-12-22 (auto), Plan).** Ticket i brief wskazują linie 88-89; brief mówi, że linie 65-77 są prawdziwe. Linia 68 („No item has the field today: DW-94 and DW-96 are done (story 7.27), so a run counts all steps.”) mówi to samo co 88-89 i też jest fałszywa po backlog-40. REQ-01 wymaga pomocy zgodnej z mapą, więc zmieniam oba miejsca. Prawdziwy stan idzie do akapitu „Known red steps” (64-77), bo tam pomoc opisuje pole; zdanie w 88-89 znika bez zastępstwa, żeby stan mapy był w pomocy jeden raz.

**`tools/coverage-map.schema.md` bez zmiany (2026-12-22 (auto), Plan).** Brief Backlog Leada pozwala go zmienić, Boundaries ticketu nie. Decyzja briefu Ticket Leada: zmienić tylko przy fałszywym zdaniu o tym checku. Wiersz `excluded` (linia 29) opisuje regułę, nie stan mapy, i jest prawdziwy. Zostaje.

**Bez nowego wpisu DW (2026-12-22 (auto)).** Notes ticketu; nic w planie go nie wymaga.

**Numer DW z mapy, nie z ticketu (2026-12-22 (auto)).** Ticket mówi „DW-503”: to wpis ticketu, który dodał pole (`done`). Pole w mapie cytuje `DW-540` (wpis kroku 17, `open`). Tekst cytuje `DW-540`.

Nowy tekst w linii 68-69 (wzór; Dev może zmienić podział linii, sens zostaje):

```
    `map: ...` and ends the run with 1 before it starts. The map, not this help, holds the list. On 2026-12-22 (backlog-40) one item
    has the field: `check-netflix-dpad#17` with DW-540 (after the cookies of the copy are cleared, the service shows the profile gate,
    DW-113). So a run counts every step but 17, and a problem of step 17 goes to the evidence but not into the exit code.
    To exclude a newly known red step, add `"excluded": "DW-<n>"` to its item and name the entry in the ticket's plan; remove it when the DW is done. Each step header is an
```

Linia 88 po zmianie kończy się na „... as a problem (DW-291).”; linia 89 znika. Plik ma wtedy 557 + 2 - 1 = 558 linii (wzór ma 4 linie w miejsce 2, minus linia 89).

Stary tekst (HEAD `4fa49f31`), do zapisu w planie: linie 68-69 i 88-89 jak w `## Intent`. Na bazie `Get-Help ... -Full` w pwsh 7 pokazuje oba fałszywe zdania (sprawdzone przez Plan, 2026-12-22, ALDER).

## Verification

Maszyna planu: ALDER (`COMPUTERNAME` ALDER, płyta B760 Pro RS/D4, model B760 Pro RS/D4, Windows 11 Home), 2026-12-22. Dev zapisuje swoją maszynę tak samo. Plan nie uruchomił testów (tylko odczyt i grep), więc nie ma logu `backlog-48-plan-test-<k>.log`. Pełne wyjście każdego biegu Dev do pliku logu z jego briefu; ścieżka i każdy czerwony test do planu. Przed każdym biegiem testów sprawdź, że nie biegnie prawdziwa bramka (proces `run-gates.ps1` bez `-SelfTest`; 2026-12-22 biegła bramka `-Ref backlog-41` z `dusky-star`): wtedy czekaj.

**Commands:**
- `pwsh -NoProfile -Command "Get-Help ./tools/check-netflix-dpad.ps1 -Full | Out-String -Width 400"` -- expected: exit 0; tekst zawiera „Get-MapExclusions”, „check-netflix-dpad#17”, „DW-540”, „2026-12-22 (backlog-40)”, „evidence but not into the exit code”; nie zawiera „No item has the field today” ani „The map has no”.
- `pwsh -NoProfile -Command "Select-String -Path tools/check-netflix-dpad.ps1 -SimpleMatch 'The map has no','No item has the field today'"` -- expected: brak wyniku.
- `pwsh -NoProfile -Command "(Get-Content tools/coverage-map.json -Raw | ConvertFrom-Json).items | ? { $_.id -like 'check-netflix-dpad#*' -and $_.excluded } | % { $_.id + ' ' + $_.excluded }"` -- expected: dokładnie `check-netflix-dpad#17 DW-540` (zapisz w planie; mapa ma klucze `schemaVersion` i `items`, sprawdzone 2026-12-22).
- `git diff -U0 4fa49f3115a561cbc80ce710d59e64f4d7e38855 -- tools/check-netflix-dpad.ps1 | Select-String '^@@'` -- expected: każdy hunk w liniach 1-141 po obu stronach; `git diff --stat` = 1 plik.
- bajty pliku (`[IO.File]::ReadAllBytes`) -- expected: brak BOM, 0 bajtów > 127, liczba CRLF = liczba LF.
- `pwsh -NoProfile -File tools/check-dpad-verdict.ps1` -- expected: exit 0.
- `pwsh -NoProfile -File tools/run-all-check-selftests.ps1`, potem `pwsh -NoProfile -File tools/check-checks-module.ps1 -NoDesktop` -- expected: oba exit 0.
- `pwsh -NoProfile -File tools/run-gates.ps1 -SelfTest` i `powershell -NoProfile -ExecutionPolicy Bypass -File tools/run-gates.ps1 -SelfTest` -- expected: oba exit 0.

**Live (not-applicable: live checks off):**
- `tools/check-netflix-dpad.ps1` w żywym biegu (`tools/live-run.ps1`): krok 17 `excluded DW-540`, inne kroki liczone -- not-applicable, powód `live checks off`.

**Wynik Dev (2026-12-22, ALDER: `COMPUTERNAME` ALDER, płyta B760 Pro RS/D4, model B760 Pro RS/D4, Windows 11 Home).** Kod zmiany: `99bd7ad0` (tylko `tools/check-netflix-dpad.ps1`, blok pomocy). Od tego commita w `tools/` nic się nie zmieniło; późniejsze commity (`bd946fe7`, `70e602cd`) dotyczą tylko `deferred-work.md` i tego planu. Logi w `%TEMP%\mediastation-briefs\`.

| Komenda | Kod | Commit | Log / wynik |
|---|---|---|---|
| `pwsh -NoProfile -Command "Get-Help ./tools/check-netflix-dpad.ps1 -Full \| Out-String -Width 400"` | 0 | `99bd7ad0` | `backlog-48-dev-help-after.txt` (przed zmianą: `backlog-48-dev-help-before.txt`); zawiera `Get-MapExclusions`, `check-netflix-dpad#17`, `DW-540`, `2026-12-22 (backlog-40)`, `evidence but not into the exit code`; nie zawiera `No item has the field today` ani `The map has no` |
| `Select-String -Path tools/check-netflix-dpad.ps1 -SimpleMatch 'The map has no','No item has the field today'` | 0 | `99bd7ad0` | brak wyniku |
| `pwsh -NoProfile -Command "(Get-Content tools/coverage-map.json -Raw \| ConvertFrom-Json).items \| ? { $_.id -like 'check-netflix-dpad#*' -and $_.excluded } ..."` | 0 | `99bd7ad0` | `check-netflix-dpad#17 DW-540` |
| `git diff -U0 4fa49f31 -- tools/check-netflix-dpad.ps1 \| Select-String '^@@'` | 0 | `99bd7ad0` | `@@ -68,2 +68,4 @@` i `@@ -88,2 +90 @@`; oba w liniach 1-141; `git diff --stat`: 1 plik, 5 wstawień, 4 usunięcia |
| bajty pliku (`ReadAllBytes`) | 0 | `99bd7ad0` | brak BOM, 0 bajtów > 127, CR = 558 = LF; `git ls-files --eol`: `i/lf w/crlf`; 558 linii |
| k=1 `pwsh -NoProfile -File tools/check-dpad-verdict.ps1` | 0 | `99bd7ad0` | `backlog-48-dev-test-1.log`: `All verdict cases passed.` |
| k=2 `pwsh -NoProfile -File tools/run-all-check-selftests.ps1` | 1 | `99bd7ad0` | `backlog-48-dev-test-2.log`: CZERWONE `live-run [5.1]` i `[7]` (1 z 239 przypadków: `l5-dotnet-real-command-runs-under-mtp`, `no build`) i `node --test` (`vitest not found`, brak `web/node_modules`). Przyczyna poza zmianą: DW-NEW-backlog-48-1 i DW-NEW-backlog-48-2 |
| k=3 `pwsh -NoProfile -File tools/check-checks-module.ps1 -NoDesktop` | 0 | `99bd7ad0` | `backlog-48-dev-test-3.log`: `All module cases passed.` |
| k=4 `pwsh -NoProfile -File tools/run-gates.ps1 -SelfTest` | 0 | `99bd7ad0` | `backlog-48-dev-test-4.log`: `SELFTEST PASS (55 cases)` |
| k=5 `powershell -NoProfile -ExecutionPolicy Bypass -File tools/run-gates.ps1 -SelfTest` | 0 | `99bd7ad0` | `backlog-48-dev-test-5.log`: `SELFTEST PASS (55 cases)` (w logu błąd `Get-Acl` o nieznanym module w 5.1, bez wpływu na wynik) |
| przygotowanie: `npm ci`, `npm run contracts` (w `web/`), `dotnet build MediaStation.slnx` | 0, 0, 0 | `bd946fe7` | `backlog-48-dev-prep-*.log` |
| k=6 `pwsh -NoProfile -File tools/run-all-check-selftests.ps1` (drugi bieg po DW) | 0 | `bd946fe7` | `backlog-48-dev-test-6.log`: `SELFTESTS PASS: 26 checks x 2 editions + node --test (8 files), 1516.9 s (0 failed runs)` |

Czerwone testy: k=2 `live-run [5.1]`, `live-run [7]`, `node --test` (wszystkie zielone w k=6 po przygotowaniu środowiska; wpisy DW-NEW-backlog-48-1 i -2 zostają otwarte, bo dotyczą kroku przygotowania w procesie).

Uwagi o oknie: bieg k=2 (17:15-17:36) zaczął się w oknie bez prawdziwej bramki, ale bramka `-Ref 7.5-merge` ruszyła o 17:26. Osobny bieg diagnostyczny `tools/live-run.ps1 -SelfTest` (`backlog-48-dev-liverun-selftest-diag.log`, kod 1, ten sam przypadek `l5-dotnet-real-command-runs-under-mtp`) uruchomiłem, gdy ta bramka już biegła: to było sprzeczne z regułą briefu i ten bieg nie służy za dowód. Bieg k=6 zaczął się bez bramki, a na jego końcu biegły 2 (ruszyły w trakcie); jest zielony. Pełna bramka `tools/run-gates.ps1`: gate not run: lead queues it. `dotnet test`: nie uruchomiony (nic w `src/` ani `tests/` się nie zmienia).

**Live (not-applicable: live checks off):** `tools/check-netflix-dpad.ps1` w żywym biegu: not-applicable, powód `live checks off`.

## Auto Run Result

Status: built

Dev, 2026-12-22, ALDER. Route `full`, przegląd `thorough` (4 soczewki).

**Zmiana:** w bloku pomocy `tools/check-netflix-dpad.ps1` dwa fałszywe zdania o braku pola `excluded` zniknęły (linie 68-69 i 88-89). Nowe zdanie mówi, że mapa trzyma listę, i podaje stan na 2026-12-22 (backlog-40): krok 17 z `DW-540`, a problem takiego kroku idzie do dowodu, ale nie do kodu wyjścia. Reszta pliku bez zmian (REQ-04 sprawdzone: 2 hunki w liniach 1-141, ASCII, CRLF = LF).

**Pliki:**
- `tools/check-netflix-dpad.ps1`: blok pomocy (`99bd7ad0`).
- `_bmad-output/initiative-mediastation-mvp/deferred-work.md`: DW-NEW-backlog-48-1 i -2 (`bd946fe7`, poprawki `70e602cd`).
- ten plan.

**Przegląd:** 12 uwag (high 0, medium 0, low 6, false 6). Poprawione (patch): 2 niskie (brak końcowej nowej linii w `deferred-work.md`; `source_spec` i "Poprawka" w DW-NEW-backlog-48-1). Odrzucone z powodem w `## Review Triage Log`: 4 niskie i 6 fałszywych. Odroczone: 0 (lista `deferred` pusta; wpisy DW-NEW dotyczą czerwonych kroków środowiska, nie uwag przeglądu).

**Zalecenie przeglądu dodatkowego:** `followup_review_recommended: false` (żadnej poprawki o wadze medium lub high).

**Weryfikacja:** komendy, kody wyjścia i commity w `## Verification`; k=2 był czerwony z przyczyn poza zmianą (DW-NEW-backlog-48-1, -2), po przygotowaniu środowiska k=6 zielony. Bramka pełna: gate not run: lead queues it. Żywe punkty: not-applicable, `live checks off`.

**Ryzyka:** wpisy DW-NEW-backlog-48-1 i -2 wskazują, że `run-all-check-selftests.ps1` w świeżym worktree wymaga wcześniejszego `npm ci`, `npm run contracts` i `dotnet build MediaStation.slnx`. Zmiana tego kroku należy do Process Leada (`AGENTS.md`, `fp-lead-core`). Bieg diagnostyczny `live-run -SelfTest` poszedł obok prawdziwej bramki wbrew briefowi; nie służy za dowód.