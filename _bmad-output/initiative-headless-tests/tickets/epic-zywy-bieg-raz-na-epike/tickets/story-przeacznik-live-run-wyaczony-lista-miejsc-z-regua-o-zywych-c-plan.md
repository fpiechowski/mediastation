---
title: 'Przełącznik live_run (wyłączony): lista miejsc z regułą o żywych checkach i zniknięcie starego znaczenia live_checks'
type: process
ticket: '18'
created: '2026-12-21'
status: built
baseline_revision: 'edd870a78372131fba8ea611147851fa46c03fd7'
route: process
branch: 'doc/process-live-run-switch'
change_commit: 'd121ebae'
---

# 6.18 (MED-130): przełącznik `live_run` (wyłączony)

Zbudował Smithy (`bmad-toolsmith`) na prośbę `process:` od Process Leada (`bb3a9211`), 2026-12-21, maszyna **ALDER** (`ALDER`, płyta `B760 Pro RS/D4`). Zgoda użytkownika z 2026-12-14 obejmuje zmianę przełącznika w `_bmad/custom/fp-lead-core.toml`. Przed zmianą: `git status` w worktree czysty; w głównym checkoucie brak niezacommitowanych zmian `AGENTS.md` i `_bmad/custom/fp-lead-core.toml` (`git status --short` pusty).

## Decyzje (auto)

- 2026-12-21 (auto), Smithy: linia `Live checks: on|off` w briefach **znika** (nie zostaje jako stała reguła). Powód: reguła „build ticketu nie ma żywych checków” jest stała, więc linia nic nie przełącza; każdy etap ma ją już z `AGENTS.md` i z nadpisań `bmad-build-auto` / `bmad-build`; a brief Leada z linią „no live check” kłóciłby się z wpisem 19 (Epic Lead woła `tools/live-run.ps1`).
- 2026-12-21 (auto), Smithy: klucz `live_checks` znika całkowicie (nie dostaje nowego znaczenia). Zostają tylko linie historii (data i powód).
- 2026-12-21 (auto), Smithy: etap weryfikacji (`fp-verification`, wyłączony od 2026-11-29) nie uruchamia już aplikacji ani żywych checków; jego reguły rzeczywistego procesu w `_bmad/custom/fp-verification.toml` i lista „With live checks on” w `_bmad/custom/bmad-build.toml` zostały usunięte, bo żaden build ticketu ich nie wykona (AD-21: skrypt biegu to jedyna droga do L5–L7).
- 2026-12-21 (auto), Smithy: powód żywych pozycji planu to zawsze `live checks off`; powód `verification stage off` dla żywych pozycji znika.
- `verification_stage`, `doc_only_review`, `program_queue`, `watchdog_hours` i `workflow.routes` bez zmian.

## Lista miejsc

| Plik | Co się zmieniło |
|---|---|
| `_bmad/custom/fp-lead-core.toml` | `live_checks = false` i jego komentarz zastąpione przez `live_run = false` z komentarzem AD-21 i linią historii; trzeci wpis `merge_checks` (`dotnet test --filter "Category=Desktop"` przy `live_checks` true) usunięty, więc `merge_checks` to tylko bramka i jej self-test; komentarz o `Category=Desktop` mówi, że biegną tylko w żywym biegu. |
| `.agents/skills/fp-lead-core/customize.toml` | Domyślne `live_checks = true` zastąpione przez `live_run = false` (czyta go tylko skrypt biegu); komentarze `merge_checks`, `verification_stage`, `program_queue` i trasy `build-verification` bez odwołań do `live_checks`. |
| `.agents/skills/fp-lead-core/SKILL.md` | Z listy kluczy do `bmad-customize` wypadły „whether sessions run live checks” i `workflow.live_checks`. |
| `.agents/skills/fp-lead-core/references/sessions.md` | Punkt briefu `Live checks: off` (z opisem reguły) usunięty. |
| `.agents/skills/fp-lead-core/references/ticket-builds.md` | Warunek „`{workflow.live_checks}` is false” w „How many at once” usunięty; brief Ticket Leada ma tylko linię `Verification stage:`; przy sprawdzaniu handoffu żywe pozycje mają powód `live checks off`; merge checks bez formy zależnej od `live_checks`. |
| `.agents/skills/fp-lead-core/references/review.md` | Brief przeglądu: merge checks wypisane bez formy dla `Live checks:`, reguła „bez żywych pozycji i testów pulpitu” stała. |
| `.agents/skills/fp-lead-core/scripts/tests/test_classify_merge.py` | Przełącznik w danych testu to `live_run`; nowy test `test_switch_replaced_needs_user` (usunięty klucz i dodany klucz to oba przełączniki, `needs_user`). |
| `.agents/skills/fp-ticket-lead/SKILL.md` | „The switches” → „The switch” (tylko `verification_stage`, jedna linia w briefach etapów) i akapit „No live checks” (stała reguła z odsyłaczem do `AGENTS.md`); tabela etapu weryfikacji, lista briefu, `dev built` i handoff bez `live checks`. |
| `.agents/skills/fp-ticket-lead/references/coached-build.md` | Build z użytkownikiem nie ma żywych checków; brief bez linii `Live checks:`; zdanie o trzymaniu żywej maszyny usunięte. |
| `.agents/skills/fp-verification/SKILL.md` | Opis i wstęp bez „running app and live checks”; wejście bez linii `Live checks:` i bez `resolve ... workflow.live_checks`; scenariusze z żywym systemem są `not-applicable` z powodem `live checks off`; punkt „With live checks on, build the app ... launch it” usunięty. |
| `_bmad/custom/fp-verification.toml` | Reguły rzeczywistego procesu (budowa i start aplikacji, zrzuty, `tools/check-*`, ekran `limit`) i fakty o żywej maszynie usunięte; zostaje zapis poleceń i kodów wyjścia; komentarz z datą i powodem. |
| `_bmad/custom/bmad-build-auto.toml` | Jedna linia briefu (`Verification stage:`) i stała reguła „no ticket build runs a live check”; `.NET` zawsze z `Category!=Desktop`; żywe pozycje planu zawsze pod nagłówkiem `Live (not-applicable: live checks off)`. |
| `_bmad/custom/bmad-build.toml` | Reguła stała zamiast linii `Live checks:`; lista „With live checks on, ...” usunięta; zdanie o regresji z porażki odbioru zostaje. |
| `.agents/skills/fp-program-lead/SKILL.md` | Backlog Lead biegnie obok Initiative Leada pod kolejką programu, bez gałęzi dla `live_checks` true. |
| `.agents/skills/fp-program-lead/references/program-queue.md` | Decyzja „(auto) While `{workflow.live_checks}` is true ...” usunięta; otwarcie kolejki bez `mode: serial` dla `live_checks`; przypięcie backlogu zawsze uruchamia Backlog Leada. Zachowanie jak dotąd przy `live_checks = false`. |
| `.agents/skills/bmod-fp/help/help.md` | `fp-verification` bez „runs the app and the live checks”; przełącznik `workflow.live_checks` zastąpiony przez `workflow.live_run` (użytkownika, czyta go skrypt biegu). |
| `.agents/skills/fp-process-lead/evals/triggers.json` | Zapytanie negatywne „Turn live checks back on ...” → „Switch live_run on in fp-lead-core.toml.” (`should_trigger: false` bez zmian). |
| `AGENTS.md` | „Orchestration”: wartości Leadów mają „the live run switch”; „Still the user's”: `live_run` zamiast `live_checks`, false do decyzji użytkownika; „Sessions”: żaden build ticketu nie steruje żywą maszyną; „Acceptance and verification”: dowód ticketu bez uruchomień aplikacji, akapit „Since 2026-11-29 live checks are off” zastąpiony regułą: żywe checki nie biegną w buildzie ticketu, biegną tylko przez `tools/live-run.ps1` z głównego checkoutu, który odmawia przy `live_run` false, człowiek uruchamia check z `-Manual`; testy `Desktop` i `-NoDesktop` bez „while live checks are off”; pułapka `__COMPAT_LAYER` zostaje (tylko „When live checks are on” → „When a person runs one of these checks with `-Manual`”). |
| `.agents/skills/fp-acceptance/SKILL.md` | Bez zmian: „no live checks” w linii trybu `quick` opisuje tryb odbioru, nie przełącznik. |

Poza zakresem (Open): `tools/live-run.ps1` (linie 70, 115, 3168) i `tools/live-run/start.ps1` (linia 16) mówią w komentarzach i tekstach pomocy, że `live_checks` „switches the live checks of the agents”; klucz już nie istnieje. Przypadki self-testu z `live_checks = true` zostają słuszne (klucz nie włącza biegu). Wpis 19 (`fp-epic-lead`, rozdział `fp-lead-core`) nie jest tu zmieniany.

## Verification

Maszyna: ALDER. Commit zmiany: `d121ebae` na `edd870a7` (master).

1. Grep (`git grep -n -E "live_checks" -- .agents/skills _bmad/custom AGENTS.md`): 3 linie, wszystkie historii — `.agents/skills/fp-lead-core/customize.toml:44` („Until 2026-12-21 the key `live_checks` ... ticket 6.18 replaced it”), `_bmad/custom/fp-lead-core.toml:26` („History: `live_checks` (false since 2026-11-29 ...) ... ticket 6.18 removed it on 2026-12-21”), `test_classify_merge.py:90` (komentarz testu „ticket 6.18: live_checks went, live_run came”). `{workflow.live_checks}`: 0 trafień. `Live checks: on|off`: 0 trafień. `live_run = false`: `_bmad/custom/fp-lead-core.toml:28`, `.agents/skills/fp-lead-core/customize.toml:46`. `uv run _bmad/scripts/resolve_customization.py --skill .agents/skills/fp-lead-core --project-root . --key workflow.live_run` → `"workflow.live_run": false`; `workflow.merge_checks` ma 2 wpisy (bramka i jej self-test). Czytnik skryptu: `. tools/live-run/start.ps1; Read-LiveRunSwitch -Path _bmad/custom/fp-lead-core.toml` → `On: False`, `live_run is false in ...`. — pass
2. `cd .agents/skills/fp-lead-core/scripts/tests; uv run --no-project python -m unittest discover -s . -p "test_*.py"` → `Ran 140 tests`, `OK` (exit 0). `classify_merge.py --repo . doc/process-live-run-switch` → `switches`: `live_checks` [false, null], `live_run` [null, false], `needs_user: true` (oczekiwane: zgoda użytkownika z 2026-12-14). — pass
3. `pwsh -NoProfile -File tools/live-run.ps1 -SelfTest` (log `%TEMP%\mediastation-briefs\6.18-live-run-selftest.log`) → exit 0, `SELFTEST PASS: 227 cases`; odmowa przy wyłączonym przełączniku: `CASE PASS start-live-run-off-is-refused`, `start-switch-reader-rules`, `start-live-checks-does-not-switch-on`, `start-child-live-run-off`, `break-rule-live-run-key-is-red`. Na pliku tego commitu czytnik skryptu daje `On: False` (punkt 1). Bez żywego biegu. — pass
4. Bramka z korzenia worktree na `d121ebae` (zawiera `master` `edd870a7`; `git merge master` → `Already up to date`). Pierwszy bieg `pwsh -NoProfile -File tools/run-gates.ps1 -Ref 6.18` przerwał koniec sesji agenta po kroku `PASS selftests 1223.2 s` (bez linii `GATE`, bez `FAIL`): `could-not-run`, nie czerwony; bez wpisu DW. Drugi bieg `pwsh -NoProfile -File tools/run-gates.ps1 -Ref 6.18b` (log `%TEMP%\mediastation-briefs\6.18b-merge-gate.log`) → exit 0, `DOTNET passed=6441 failed=0 skipped=0 desktopExcluded=110`, `RUNNER dotnet passed=3813`, `vitest passed=2476`, `vitest-edge passed=112`, `node passed=175`, `selftest passed=5334`, `check passed=1836 failed=0 skipped=16`, `MAP covered=33 live-only=252 gap=0`, `GATE PASS`. — pass

Żywe pozycje: brak w tym wpisie; bieg żywy nie był uruchamiany (`not-applicable`, powód `live checks off`).

## Soczewki

- **Architektura (AD-21 „Przełączniki”):** `live_run` czyta tylko skrypt biegu; bramka nie czyta przełącznika; `merge_checks` to tylko bramka; stare znaczenie `live_checks` znika w jednym commicie. Zgodne.
- **Determinizm:** jedno źródło wartości (`_bmad/custom/fp-lead-core.toml`), domyślne `false` w `customize.toml` i w czytniku skryptu (brak klucza = wyłączone); test klasyfikacji pokrywa zamianę klucza; brak linii briefu, która mogłaby różnić się od pliku.
- **Leanness:** 18 plików, +81/−108 linii; usunięte reguły, których nikt nie wykona (etap weryfikacji z aplikacją, lista rzeczywistego procesu w `bmad-build`, kolejka seryjna dla `live_checks` true).
- **Duplikacja reguł `fp-*`:** przed zmianą reguła „bez żywych checków” była w briefie (`sessions.md`), w `customize.toml`, w `fp-lead-core.toml`, w `fp-ticket-lead`, `fp-verification`, `review.md`, `bmad-build(-auto).toml` i `AGENTS.md`. Po zmianie: pełny tekst w `AGENTS.md` (źródło) i w nadpisaniach etapów, które go wykonują (`bmad-build-auto.toml`, `bmad-build.toml`, `fp-verification`); `fp-ticket-lead`, `review.md` i komentarze toml mają jedno zdanie z odsyłaczem. Wyjątek headless Edge zostaje w 4 miejscach (AGENTS.md, `fp-verification`, oba nadpisania build) — każde czyta inna sesja.
