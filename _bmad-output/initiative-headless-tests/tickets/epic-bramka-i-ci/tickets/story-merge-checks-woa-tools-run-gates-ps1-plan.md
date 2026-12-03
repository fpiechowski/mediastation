---
title: 'merge_checks woła tools/run-gates.ps1'
type: chore
ticket: '7'
created: '2026-12-03'
status: built
baseline_revision: 'a374e0ab0b6d31c64543834b544875bbbf11d37e'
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
deferred:
  - summary: >-
      With live_checks true, no merge check runs the 15 desktop cases of the module check (the gate runs it with -NoDesktop).
    evidence: |-
      The old entry 32 ran the module check in full. The gate runs it with -NoDesktop (30 runs excluded in the gate log). Verify 2 forbids a separate check entry. Known in Design Notes; the user decides with the live-run epic (AD-21).
    location: >-
      _bmad/custom/fp-lead-core.toml, merge_checks
    severity: low
  - summary: >-
      The comment at tools/run-all-check-selftests.ps1:4 still says the script is a merge check of tools/ branches; the gate calls it now.
    evidence: |-
      Plan-stage open item. The file is out of scope (Verify 4: only fp-lead-core.toml changes).
    location: >-
      tools/run-all-check-selftests.ps1:4
    severity: low
---

<intent-contract>

## Intent

**Problem:** `merge_checks` w `_bmad/custom/fp-lead-core.toml` ma dziś własną listę sześciu wpisów (dotnet, web, skrypty d-pad, moduł checków, self-testy pauzy i s10, runner self-testów), inną niż `ci.yml`. AD-20 każe, żeby `merge_checks`, `ci.yml` i `release.yml` wołały jeden zestaw: `tools/run-gates.ps1` (R10, Done when 2 epiki).

**Approach:** Zastąp sześć wpisów trzema: (1) bramka raz, w `pwsh`, z pełnym wynikiem w `%TEMP%\mediastation-briefs\<ref>-merge-gate.log` i nazwaniem czerwonych kroków i testów; (2) `tools/run-gates.ps1 -SelfTest` w Windows PowerShell 5.1 i w pwsh 7; (3) tylko przy `live_checks = true`: testy xUnit z cechą `Category=Desktop`, raz, osobno (AD-21). Zmieniasz tylko listę `merge_checks`; komentarze pliku zostają.

## Boundaries & Constraints

**Always:**
- Przed edycją zapisz w planie wynik `git status --short _bmad/custom/fp-lead-core.toml` i `git diff _bmad/custom/fp-lead-core.toml` w worktree. Na etapie planu (ALDER, `a374e0a`): oba puste.
- Edytujesz tylko kopię w worktree (z HEAD). Główny checkout (`C:\Users\fpiec\mediastation`) ma w tym pliku niezacommitowane zmiany użytkownika: nie czytasz ich do kopiowania, nie kopiujesz, nie dotykasz.
- Diff ma być mały i lokalny: tylko linie 27–35 (komentarz nad listą i lista `merge_checks = [ ... ]`). Zmiany użytkownika w głównym checkoucie to dwa hunki: wstawka po linii 7 i usunięcie linii 47–57 (`git -C C:\Users\fpiec\mediastation diff -U0`, 2026-12-03). Edycja w liniach 27–35 nie dzieli z nimi kontekstu, więc merge zostaje prosty. Nie zmieniaj żadnej innej linii, nie zmieniaj kolejności kluczy ani wcięć.
- Wpisy po angielsku, w STE, w tym samym stylu co dziś (jedno zdanie warunku i polecenia, potem powód). Ścieżki w łańcuchach TOML z `\\` jak dziś.
- Wpis bramki: polecenie `pwsh -NoProfile -File tools/run-gates.ps1 -Ref <ref>` z katalogu głównego worktree (to samo co `ci.yml`, linia 63); pełny wynik `*>` do `%TEMP%\mediastation-briefs\<ref>-merge-gate.log`; logi kroków w `%TEMP%\mediastation-briefs\<ref>-gate\`; zaliczenie = exit 0 i ostatnia linia `GATE PASS`; przy innym wyniku nazwij czerwone kroki z linii `FAIL <step>` i czerwone testy z linii `failed: <test>` raportu (to te same testy co linie `Failed <test>` w `dotnet-test.log`) w DW albo w handoffie (retro epic-daily-use, C3); bramka biegnie zawsze w całości, bez warunku na zmienione ścieżki; około 15 min na ALDER. Wpis nazywa filtr `Category!=Desktop` (bramka nigdy nie biega testów `Category=Desktop`; DW-344), bo `fp-lead-core` każe brać filtr testów pulpitu z `merge_checks` (`customize.toml`, komentarz `live_checks`).
- Wpis self-testu: `powershell -NoProfile -ExecutionPolicy Bypass -File tools/run-gates.ps1 -SelfTest` i `pwsh -NoProfile -File tools/run-gates.ps1 -SelfTest`, każde exit 0 i ostatnia linia `SELFTEST PASS (<n> cases)`; około 1,5 min na bieg; kroki zastępcze, bez dotnet, npm i aplikacji.
- Wpis `Desktop`: tylko przy `live_checks = true`, po bramce, raz: `dotnet test MediaStation.slnx --filter \"Category=Desktop\"`, pełny wynik do `%TEMP%\mediastation-briefs\<ref>-merge-desktop.log`, przy kodzie różnym od 0 nazwij testy z linii `Failed <test>`. Powód: bramka ich nie biega (AD-21, żywy bieg); do epiki żywego biegu wpis zostawia je w `merge_checks`. Przy `live_checks = false` żadna sesja ich nie biega.
- Zostaje reguła „każdy check biegnie raz” (komentarz linii 27).
- Commit tylko po ścieżce, w worktree.

**Never:**
- Żaden wpis nie wymienia osobno `dotnet test --filter`, `npm`, `run-all-check-selftests.ps1` ani pojedynczego skryptu `check-<nazwa>` (Verify 2). Wpis bramki opisuje, co bramka biega, słowami („the web tests”, „the self-tests of the live checks”, „the pure checks”), bez tych nazw.
- Brak osobnego wpisu `check-run-entries.ps1`: bramka go biega (decyzja niżej, Design Notes).
- Żadna zmiana poza `_bmad/custom/fp-lead-core.toml` i tym planem: nie `tools/run-all-check-selftests.ps1` (jego nieaktualny komentarz linii 4 idzie do `Open`), nie skille `.agents/skills/*`, nie `AGENTS.md`, nie nowy test xUnit (Verify 4: `git diff --stat` pokazuje tylko ten plik).
- Nie kopiuj zmian użytkownika z głównego checkoutu; nie uruchamiaj `git add -A`.
- Nie uruchamiaj testów `Category=Desktop`, aplikacji, Edge z oknem ani żywych `tools/check-*`.

## I/O & Edge-Case Matrix

| Scenario | Input / State | Expected Output / Behavior | Error Handling |
|----------|--------------|---------------------------|----------------|
| Merge, live checks off | Epic Lead czyta `merge_checks` przy `live_checks = false` | Biegnie wpis 1 (bramka) i wpis 2 (`-SelfTest` w 5.1 i 7); wpis 3 nie biegnie | Brak |
| Merge, live checks on | `live_checks = true` | Wpisy 1 i 2, potem wpis 3 (`Category=Desktop`, raz) | Czerwony test `Desktop`: nazwa z `Failed <test>` w DW albo handoffie |
| Bramka czerwona | Krok bramki pada albo test pada albo `skipped>0` | Exit 1, ostatnia linia `GATE FAIL`, log w `<ref>-merge-gate.log` | Wpis każe nazwać każdy `FAIL <step>` i każdy `failed: <test>`; brak ponownego biegu (flaky = wpis DW) |
| Gałąź bez zmian w `web/` ani `tools/` | Dowolna gałąź | Bramka i tak biega cały zestaw (AD-20: bez warunku na ścieżki) | Brak |
| Mutex bramki zajęty | Inny bieg bramki trzyma `Local\MediaStation.Gate` | Linia `waiting for ...`, potem bieg; po 120 min `FAIL gate-mutex`, `GATE FAIL` | Jak bramka czerwona |
| Self-test bramki czerwony | `-SelfTest` w jednej edycji exit 1 | Ostatnia linia `SELFTEST FAIL`, merge check nie przechodzi | Nazwij przypadki z linii `FAIL selftest <case>` |
| Plik TOML zepsuty | Błąd składni po edycji | `tomllib.load` rzuca błąd | Verify 1 łapie go przed commitem |

</intent-contract>

## Code Map

- `_bmad/custom/fp-lead-core.toml:27-35` -- jedyne miejsce zmiany: komentarz „Each check runs once…” (linia 27, zostaje) i lista `merge_checks` (sześć wpisów, linie 28–35) do zastąpienia trzema. Linie 1–26 i 36–71 bez zmian.
- `tools/run-gates.ps1` -- bramka, tylko do odczytu. Kroki: `$stepTable` (linie 103–111: `dotnet-test` z `--filter "Category!=Desktop"`, `dotnet-list-desktop`, `npm-ci`, `npm-contracts`, `npm-typecheck`, `npm-test`, `selftests` = `run-all-check-selftests.ps1`), `$pureCheckTable` (linie 115–123: `check-checks-module -NoDesktop`, `check-run-entries`, `check-dpad-verdict`, `check-watch-keys-prompt`, `check-dpad-title-steps`, `check-dpad-login-step`, `check-log-append`, każdy w 5.1 i w 7, linie 333–348), strażnik DW-217 (linie 366–380, 423–425). Raport: `PASS|FAIL <step> <s> s`, `failed: <test>` (linia 437), `DOTNET ...`, `CHECKS ...`, `GATE PASS|FAIL` (linie 594–602). Domyślny `LogDir` `%TEMP%\mediastation-briefs\<Ref>-gate` (linia 560). `-SelfTest`: 17 przypadków, `SELFTEST PASS|FAIL (<n> cases)` (linia 554).
- `.github/workflows/ci.yml:63` -- wzór wywołania: `./tools/run-gates.ps1 -Ref ci` w `pwsh`. Wpis `merge_checks` woła to samo w `pwsh`.
- `.agents/skills/fp-lead-core/customize.toml:26-30, 38-52` -- znaczenie `merge_checks` (Epic Lead biega każdy wpis raz w worktree przed merge) i reguła: filtr testów pulpitu bierze się z `merge_checks`. Tylko do odczytu.
- `.agents/skills/fp-lead-core/references/ticket-builds.md:40` -- jak Epic Lead używa `{workflow.merge_checks}` i `{workflow.live_checks}`. Tylko do odczytu.
- `tools/run-all-check-selftests.ps1:4` -- komentarz mówi, że skrypt jest merge checkiem gałęzi z `tools/`; po tym tickecie woła go bramka. Nie zmieniasz (Verify 4); idzie do `Open`.
- `tests/MediaStation.Core.Tests/RunGatesScriptTests.cs`, `CiWorkflowTests.cs`, `CheckInventoryTests.cs` -- czytają `run-gates.ps1` i `ci.yml`; żaden test nie czyta `fp-lead-core.toml` i żaden nie biega `run-gates.ps1 -SelfTest` (sprawdzone `grep run-gates *.cs`, 2026-12-03). Bez zmian.

## Tasks & Acceptance

**Execution:**
- [x] `_bmad/custom/fp-lead-core.toml` -- przed edycją zapisz w planie wynik `git status --short` i `git diff` tego pliku; potem zastąp sześć wpisów `merge_checks` trzema wpisami z sekcji Always (bramka; `-SelfTest` w 5.1 i 7; `Category=Desktop` tylko przy `live_checks = true`). Możesz dodać nad listą najwyżej trzy linie komentarza (ticket 2.7, AD-20: jedna bramka dla `merge_checks`, `ci.yml`, `release.yml`) zaraz po linii 27; nic poza liniami 27–35 -- R10 i AD-20 przy małym diffie, który nie koliduje ze zmianami użytkownika.
- [x] `_bmad-output/initiative-headless-tests/tickets/epic-bramka-i-ci/tickets/story-merge-checks-woa-tools-run-gates-ps1-plan.md` -- zapisz polecenia z sekcji Verification z kodem wyjścia, pełnym SHA commitu i ścieżką logu -- dowód dla Epic Leada.

**Acceptance Criteria:**
- Given plik po edycji, when `tomllib.load` go czyta, then nie ma błędu, a `workflow.merge_checks` ma dokładnie 3 wpisy.
- Given lista `merge_checks`, when sprawdzasz każdy wpis, then żaden nie zawiera `dotnet test --filter`, `npm`, `run-all-check-selftests` ani dopasowania `check-[a-z0-9]`; wpis 1 zawiera `tools/run-gates.ps1 -Ref <ref>`, `merge-gate.log`, `*>`, `FAIL <step>`, `GATE PASS` i `Category!=Desktop`; wpis 2 zawiera `run-gates.ps1 -SelfTest` dwa razy (5.1 i 7); wpis 3 zaczyna się warunkiem `live_checks` true i zawiera `Category=Desktop` i `merge-desktop.log`.
- Given commit tego ticketu, when `git diff --stat a374e0ab0b6d31c64543834b544875bbbf11d37e -- ':(exclude)_bmad-output'`, then pokazuje tylko `_bmad/custom/fp-lead-core.toml`, a `git diff -U0` tej bazy ma hunki tylko w liniach 27–40 pliku.
- Given ALDER, when polecenie wpisu 1 biega z `<ref>` = `2.7`, then kończy się exit 0 i ostatnią linią `GATE PASS`.
- Given ALDER, when oba polecenia wpisu 2 biegają, then każde kończy się exit 0 i `SELFTEST PASS (17 cases)`.

## Implementation Notes

- Maszyna: ALDER. Baza `a374e0ab0b6d31c64543834b544875bbbf11d37e` jest przodkiem HEAD (`git merge-base --is-ancestor` exit 0). `_bmad/custom/config.user.toml` był w worktree.
- Przed edycją (worktree, HEAD `ffcd4aced6bad20447c4960d5c2e8b9db3ba270f`): `git status --short _bmad/custom/fp-lead-core.toml` pusty, `git diff _bmad/custom/fp-lead-core.toml` pusty. Główny checkout nie był czytany ani kopiowany.
- Zmiana: tylko linie 28–34 pliku (trzy linie komentarza po linii 27, `merge_checks` z trzema wpisami); `merge_checks = [` i `]` bez zmian; CRLF zachowane. Diff do bazy: 2 hunki, `@@ -27,0 +28,3 @@` i `@@ -29,6 +32,3 @@`.
- Decyzja: wpisy 1–3 wg sekcji Always; komentarz ma 3 linie (ticket 2.7, AD-20, AD-21). Decyzja `check-run-entries`: bramka go biega (Design Notes), więc brak osobnego wpisu.
- Zamiana wpisu bramki po przeglądzie (patch, commit `4456a88ef2d6765b8f7381b97e422526112f4a92`): dopisano zdanie o linii `DOTNET` (`skipped` powyżej 0 też kończy bramkę czerwono, bez linii `FAIL`) i zasadę ponownego biegu (tylko po zmianie kodu).
- Żaden test xUnit nie biega `run-gates.ps1 -SelfTest` (odłożone, jak w planie).

## Plan Change Log

## Review Triage Log

### 2026-12-03 — Review pass
- verdicts: 20 findings — high 0, medium 2, low 5, false 13, maybe-false 0
- findings:
  - `[low]` `[defer]` Blind 1: the dropped rules (DW-217, d-pad scripts, DW-140 callers) are not named — the gate covers them (`run-gates.ps1`: `$pureCheckTable`, DW-217 guard lines 366–380); the entry names the groups in words by Verify 2. Dropped 15 desktop cases: see Edge row 5.
  - `[false]` `[reject]` Blind 2: the web steps are not defined — `run-gates.ps1` lines 105–108 define `npm-ci`, `npm-contracts`, `npm-typecheck`, `npm-test`; Verify 2 forbids naming `npm` in the entry.
  - `[false]` `[reject]` Blind 3: the change is not complete (other files, `ci.yml`, `release.yml`) — those are tickets 2.4–2.6 and 2.8 (merged) and 2.9; the intent limits this ticket to `merge_checks`.
  - `[false]` `[reject]` Blind 4: fixed cost of the full gate for each merge — AD-20 and the intent: "bramka biegnie zawsze w całości, bez warunku na zmienione ścieżki".
  - `[false]` `[reject]` Blind 5: no note about the 10-minute foreground limit — the entry names the 15 min; running it in the background is how the Epic Lead runs every long command; no harm shown in the diff.
  - `[medium]` `[patch]` Blind 6: "do not run the gate again" conflicts with a code fix — fixed with the same patch as the next row: the entry now allows a rerun after a code change (commit `4456a88`).
  - `[medium]` `[patch]` Edge 1: `skipped>0` gives `GATE FAIL` with no `FAIL` or `failed:` line (`run-gates.ps1` lines 484–485, 592–594: `PASS dotnet-test`, `skipped=1`, `GATE FAIL`) — fixed: the entry now says to read the `DOTNET` line (commit `4456a88`).
  - `[false]` `[reject]` Blind 7: the two filters and two scopes can drift — both name `MediaStation.slnx` and the gate's step `dotnet-list-desktop` lists the same `Category=Desktop` set; one live machine driver is already AGENTS.md "Sessions".
  - `[false]` `[reject]` Blind 8: the gate self-test should run only on a change of the gate — Verify 2 and the plan decide: always, about 3 min; `<n> cases` is pinned to 17 in the plan's Verify and AC 5.
  - `[false]` `[reject]` Blind 9: no UM760 timing — the entry names ALDER as the measured machine; a time limit is not part of the intent.
  - `[low]` `[reject]` Edge 2: `FAIL gate-mutex` or a missing host reads as a red branch — the entry says to name each `FAIL <step>`, so `gate-mutex` is named; a rerun after a mutex timeout is not a flaky-test rerun, but the case is rare (120 min wait) and the Epic Lead can judge it; a guard would add a sentence for a case nobody met.
  - `[false]` `[reject]` Edge 3: exit code 8 on the Desktop run — `dotnet-list-desktop` shows 110 Desktop tests exist (`desktopExcluded=110` in the gate log), so exit 8 does not occur; the entry runs only with `live_checks` true.
  - `[false]` `[reject]` Edge 4: the Desktop run beside another gate — with `live_checks` true only one session drives the live machine (AGENTS.md "Sessions"); the Desktop run is a live item.
  - `[low]` `[defer]` Edge 5: the 15 desktop cases of the module check have no merge check with `live_checks` true — known in Design Notes; moved to `deferred` and `Open`.
  - `[low]` `[reject]` Edge 6: `npm ci` on every gate run — the gate's design (R10, AD-20); the whole run took 15 min on ALDER.
  - `[low]` `[reject]` Edge 7: STE style of entry 1 — the old entries had the same length and shape (one condition and command, then the reason); sentence length is not a defect in this file.
  - `[false]` `[reject]` Intent R4: Verify 2 versus entry 3 — Design Notes decide it: `dotnet test MediaStation.slnx --filter ...` is not the string `dotnet test --filter`, and the intent asks for the entry.
  - `[false]` `[reject]` Intent: the three added comment lines go beyond "only the list" — the plan allows up to three comment lines after line 27 inside lines 27–35.
  - `[false]` `[reject]` Intent: DW-217 rule is gone — the gate enforces it (`run-gates.ps1` lines 366–380, case `dw217` at line 492).
  - `[false]` `[reject]` Intent: `Failed <test>` equals `failed: <test>` and mutex text missing — a detail of the report that the entry does not need; the matrix row for the mutex is a gate behavior, not an entry text.

## Design Notes

Decyzja (2026-12-03 (auto), Plan 2.7): osobny wpis `check-run-entries.ps1` nie zostaje, bo bramka go biega. Dowód: `tools/run-gates.ps1:117` (`$pureCheckTable`, wiersz `check-run-entries`) i linie 333–348 (każdy wiersz tabeli jako dwa kroki, `check-run-entries [5.1]` i `check-run-entries [7]`, w Windows PowerShell 5.1 i w pwsh 7). To ten sam zakres co dzisiejszy wpis (5.1 i 7).

Pokrycie dzisiejszych wpisów przez bramkę:

| Dzisiejszy wpis (linia) | Krok bramki |
|---|---|
| .NET `--filter "Category!=Desktop"`, log, `Failed <test>` (29) | `dotnet-test` (TRX, `failed: <test>`), `dotnet-list-desktop` |
| `web/`: `npm ci`, contracts, typecheck, test (30) | `npm-ci`, `npm-contracts`, `npm-typecheck`, `npm-test` (zawsze, bez warunku) |
| Skrypty d-pad + `npm` contracts/test (31) | czyste checki `check-dpad-verdict`, `check-watch-keys-prompt`, `check-dpad-title-steps`, `check-dpad-login-step` (5.1 i 7) + kroki `npm` |
| `check-checks-module`, `check-run-entries` w 5.1 i 7 (32) | czyste checki, `check-checks-module` z `-NoDesktop` |
| `-SelfTest` pauzy i s10 w 5.1 i 7, node / DW-217 (33) | `selftests` (runner biega `-SelfTest` każdego checku w 5.1 i 7) + strażnik DW-217 |
| `run-all-check-selftests.ps1` w 5.1 i w 7 (34) | `selftests`, raz: każdy bieg runnera już pokrywa obie edycje |

Różnica: `check-checks-module` biega teraz z `-NoDesktop` (15 przypadków pulpitu poza bramką). Dziś wpis 32 biegał je zawsze, także przy `live_checks = false`. Przy `live_checks = true` nie wracają do `merge_checks`, bo Verify 2 zabrania osobnego `check-*`; należą do żywego biegu (AD-21). Idzie do `Open` dla Epic Leada.

Decyzja (2026-12-03 (auto), Plan 2.7): bramka w `pwsh`, bo tak woła ją `ci.yml`; jej krok `selftests` i czyste checki i tak biegną w obu edycjach. `-SelfTest` bramki w obu edycjach, bo jej kod ma obejścia 5.1 (linie 92–93, 169–170, 360–361); oba biegi razem ok. 3 min wobec ok. 15 min bramki.

Decyzja (2026-12-03 (auto), Plan 2.7): wpis `Desktop` przy `live_checks = true` biega tylko testy `Category=Desktop` (nie pełny `dotnet test`), bo bramka już biegała resztę raz; reguła „każdy check raz”. Polecenie `dotnet test MediaStation.slnx --filter ...` nie zawiera ciągu `dotnet test --filter` z Verify 2, a opis ticketu wprost każe ten bieg dopisać osobno.

Żaden test xUnit nie biega `run-gates.ps1 -SelfTest` (odłożone; Verify 4 nie pozwala na nowy plik w tym tickecie). Dowodem są dwa biegi wpisu 2.

Szkic wpisu 1 (do dopracowania w STE, nie dosłownie):

```toml
  "The gate, once, in pwsh 7, from the root of the worktree: `pwsh -NoProfile -File tools/run-gates.ps1 -Ref <ref>`. Its whole output goes to `%TEMP%\\mediastation-briefs\\<ref>-merge-gate.log` (`*>` in PowerShell) ... It passes only with exit 0 and the last line `GATE PASS`. On any other result, name each red step from its `FAIL <step>` lines and each red test from its `failed: <test>` lines ...",
```

## Verification

**Commands:**
- `git status --short _bmad/custom/fp-lead-core.toml` i `git diff _bmad/custom/fp-lead-core.toml` przed edycją -- expected: puste wyjście; zapisz w planie.
- `uv run --no-project python -c "import tomllib; tomllib.load(open('_bmad/custom/fp-lead-core.toml','rb'))"` -- expected: exit 0 (Verify 1; `python` nie ma w PATH na ALDER, stąd `uv run`).
- Sprawdzenie listy przez `uv run --no-project python -c ...` (tomllib, potem warunki drugiego AC: 3 wpisy, zakazane ciągi i `check-[a-z0-9]`, wymagane ciągi w wpisach 1–3) -- expected: exit 0, wydrukowana lista problemów pusta.
- `grep -n "run-gates" _bmad/custom/fp-lead-core.toml` -- expected: trafienia w wpisach 1 i 2 (Verify 2).
- `git diff --stat a374e0ab0b6d31c64543834b544875bbbf11d37e -- ':(exclude)_bmad-output'` i `git diff -U0 a374e0ab0b6d31c64543834b544875bbbf11d37e -- _bmad/custom/fp-lead-core.toml` -- expected: jeden plik; hunki tylko w liniach 27–40 (Verify 4).
- `powershell -NoProfile -ExecutionPolicy Bypass -File tools/run-gates.ps1 -SelfTest` i `pwsh -NoProfile -File tools/run-gates.ps1 -SelfTest` -- expected: każde exit 0, `SELFTEST PASS (17 cases)`. Na etapie planu (ALDER, `a374e0ab0b6d31c64543834b544875bbbf11d37e`): pwsh 7 exit 0, 100,7 s, log `%TEMP%\mediastation-briefs\2.7-plan-selftest-7.log`; 5.1 exit 0, 91,4 s, log `%TEMP%\mediastation-briefs\2.7-plan-selftest-5.1.log`. Plik bramki się nie zmienia, więc dev może przytoczyć te biegi albo powtórzyć je raz na commicie ticketu.
- `pwsh -NoProfile -File tools/run-gates.ps1 -Ref 2.7 *> <ścieżka logu testów z briefu dev>` (polecenie wpisu 1, raz, ok. 15 min) -- expected: exit 0, `DOTNET ... failed=0 skipped=0`, `CHECKS runs=14 failed=0`, ostatnia linia `GATE PASS` (Verify 5). Krok `dotnet-test` to jedyny bieg `dotnet test --filter "Category!=Desktop"` w tym tickecie. Zapisz polecenie, exit, pełny SHA commitu, linie `DOTNET`/`CHECKS`/`GATE`, ścieżkę logu i nazwę każdego czerwonego kroku i testu.

**Manual checks (if no CLI):**
- Przeczytaj trzy wpisy po edycji: każdy to zdania STE po angielsku; każda linia pliku poza listą `merge_checks` (i najwyżej trzema nowymi liniami komentarza nad nią) jest taka sama jak w `a374e0a`.

**Live (not-applicable: live checks off):**
- Wpis 3 (testy `Category=Desktop` przy `live_checks = true`): `not-applicable`, powód `live checks off`; ticket go nie biega.
- Brak innych pozycji żywych: ticket nie uruchamia aplikacji, Edge ani konta.

## Auto Run Result

### Dev 2.7 (ALDER, 2026-12-03), status `built`

Podsumowanie: `merge_checks` w `_bmad/custom/fp-lead-core.toml` ma trzy wpisy zamiast sześciu: (1) bramka `pwsh -NoProfile -File tools/run-gates.ps1 -Ref <ref>` z logiem `<ref>-merge-gate.log`; (2) `run-gates.ps1 -SelfTest` w 5.1 i 7; (3) tylko przy `live_checks = true` testy `Category=Desktop`. Trzy linie komentarza nad listą (ticket 2.7, AD-20, AD-21). Diff jest mały i lokalny (linie 28–34), więc merge po commicie zmian użytkownika w głównym checkoucie (wstawka po linii 7 i usunięcie linii 47–57) zostaje prosty: edycja nie dzieli z nimi kontekstu.

Pliki: `_bmad/custom/fp-lead-core.toml` (lista `merge_checks`), ten plan. Commity: `70db84bdadd952746d3463698744b6a035b0f75c` (zmiana), `4456a88ef2d6765b8f7381b97e422526112f4a92` (patch z przeglądu).

Przegląd (thorough, 4 soczewki): 20 znalezisk — high 0, medium 2, low 5, false 13. Patch: 2 wpisy `medium` (jedna zmiana tekstu wpisu 1: linia `DOTNET`, ponowny bieg po zmianie kodu); defer: 2 (`low`: 15 przypadków pulpitu modułu checków przy `live_checks = true`; nieaktualny komentarz `tools/run-all-check-selftests.ps1:4`); odrzucone: reszta, każde z powodem w Triage Log. `followup_review_recommended: false` (dwa wpisy `medium` w jednej zmianie, żaden `high`).

Weryfikacja (ALDER, wszystko ok):
- `git status --short` i `git diff` pliku przed edycją: puste (HEAD `ffcd4ac`).
- `tomllib.load` plik: exit 0; kontrola AC 2 (3 wpisy, brak `dotnet test --filter`, `npm`, `run-all-check-selftests`, `check-[a-z0-9]`; wymagane ciągi w wpisach 1–3): lista problemów pusta, na `70db84b` i na `4456a88`.
- `git diff --stat a374e0a -- ':(exclude)_bmad-output'`: jeden plik, `_bmad/custom/fp-lead-core.toml`; hunki `-27,0 +28,3` i `-29,6 +32,3` (tylko linie 28–34).
- Bramka (wpis 1, raz) na `70db84bdadd952746d3463698744b6a035b0f75c`: `pwsh -NoProfile -File tools/run-gates.ps1 -Ref 2.7 *> %TEMP%\mediastation-briefs\2.7-dev-test-1.log` → exit 0; `DOTNET passed=5869 failed=0 skipped=0 desktopExcluded=110`; `CHECKS runs=14 failed=0 desktopExcluded=30`; ostatnia linia `GATE PASS`. Czerwone kroki i testy: brak. Patch z przeglądu zmienia tylko tekst wpisu w TOML, którego bramka i testy nie czytają (plan: żaden test nie czyta `fp-lead-core.toml`), więc nie biegła drugi raz.
- `-SelfTest` bramki na `70db84b`: Windows PowerShell 5.1 exit 0, 86 s, `SELFTEST PASS (17 cases)` (`2.7-dev-selftest-5.1.log`); pwsh 7 exit 0, 100 s, `SELFTEST PASS (17 cases)` (`2.7-dev-selftest-7.log`).
- Wpis 3 (`Category=Desktop`) i pozycje żywe: `not-applicable`, powód `live checks off`.

Ryzyka: wpis 3 nie ma testu (tylko opis); żaden test xUnit nie biega `run-gates.ps1 -SelfTest` (odłożone). Przy `live_checks = true` nie biega nic dla 15 przypadków pulpitu modułu checków (deferred).

### Plan 2.7

Status: ready-for-dev (Plan 2.7, ALDER, 2026-12-03). Halt po planowaniu, zgodnie z briefem (`2.7 full. Halt after planning.`).
Baza `a374e0ab0b6d31c64543834b544875bbbf11d37e`: `git merge-base --is-ancestor` exit 0. Maszyna: ALDER (`B760 Pro RS/D4`).
Przed edycją (etap planu): `git status --short _bmad/custom/fp-lead-core.toml` i `git diff` tego pliku w worktree puste. Główny checkout ma w tym pliku niezacommitowane zmiany użytkownika (hunki po linii 7 i w liniach 47–57); plan ich nie dotyka.
Pełnych biegów testów na etapie planu: brak. Biegi `-SelfTest` bramki: logi `%TEMP%\mediastation-briefs\2.7-plan-selftest-7.log` i `2.7-plan-selftest-5.1.log`, oba exit 0, czerwonych przypadków brak.
