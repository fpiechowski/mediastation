---
title: 'Mapa: znane czerwone kroki osk F5 i dpad 17 mają pole `excluded` z otwartym wpisem DW'
type: chore
ticket: '40'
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
  - tools/coverage-map.schema.md
warnings: []
deferred:
  - id: DW-NEW-backlog-40-1
    severity: medium
    summary: 'Czesc F5 check-osk-netflix daje FAIL z projektu (managed=false, AD-8); pozycja check-osk-netflix#F5 ma pole excluded.'
  - id: DW-NEW-backlog-40-2
    severity: medium
    summary: 'Krok 17 check-netflix-dpad daje FAIL, bo serwis pokazuje bramke profili (DW-113); pozycja check-netflix-dpad#17 ma pole excluded.'
---

<intent-contract>

## Intent

**Traces:** REQ-01, REQ-02, REQ-03, REQ-04, REQ-05

**Problem:** Ticket 6.23 zmienił wynik części F5 `check-osk-netflix` i kroku 17 `check-netflix-dpad` na `FAIL`. Obie przyczyny są znane i produkt ich nie naprawi (F5: AD-8, `managed=false` z projektu; krok 17: bramka profili serwisu, DW-113). Po `live_run = true` każdy żywy bieg da więc fałszywy `fail` i ticket naprawczy (DW-503).

**Approach:** Dwa nowe otwarte wpisy DW nazywają przyczyny. Pozycje `check-osk-netflix#F5` i `check-netflix-dpad#17` w `tools/coverage-map.json` dostają pole `excluded`, które cytuje swój wpis. DW-503 dostaje `status: done`. Na gałęzi każdy cytat nowego wpisu to placeholder `DW-NEW-backlog-40-<k>`; Backlog Lead daje prawdziwe numery przy merge'u (`dw_number.py`). Kod reguły (`ConvertTo-LiveRunExcluded`, `Get-MapItemExclusion`) zostaje bez zmiany.

## Boundaries & Constraints

**Always:** Pole `excluded` tylko na tych dwóch pozycjach, obie `live-only`. Wpis F5 to `DW-NEW-backlog-40-1`, wpis kroku 17 to `DW-NEW-backlog-40-2`: placeholder na początku nagłówka (`### DW-NEW-backlog-40-<k>: <tytuł>`) i w każdym cytacie (pole `excluded`, zamknięcie DW-503, plan). Każdy nowy wpis ma `status: open`, `origin`, `location`, `severity`, `owner` i przyczynę, oraz mówi, co go zamknie i że ticket, który go zamyka, usuwa pole `excluded` w tym samym commicie (AD-22). Mapa zostaje ASCII bez BOM, z obecnymi końcami linii. Commit gałęzi nie ma prawdziwego numeru nowego wpisu.

**Never:** Zmiana `tools/live-run.ps1`, `tools/live-run/*`, `tools/MediaStation.Checks.psm1`, checków (`check-osk-netflix`, `check-netflix-dpad`, `check-dpad-verdict`), tekstu AD-8 i AD-22, AGENTS.md. Węższe wykluczenie (podkrok, prefiks problemu: DW-439, DW-453). Przełącznik `live_run` i każdy żywy bieg. Pole `excluded` na innej pozycji. Commit drzewa z numerami z `dw_number.py`. Tickety backlog-41 i backlog-46 też zmieniają mapę: nie ruszaj ich pozycji.

## I/O & Edge-Case Matrix

Wiersze REQ-03 i REQ-04 biegną na drzewie roboczym z numerami (`dw_number.py --no-base`, bez commitu); `<DW>` to numer, który skrypt dał wpisowi pozycji.

| ID | Scenario | Input / State | Expected Output / Behavior | Error Handling |
|----|----------|--------------|---------------------------|----------------|
| REQ-03 | czysty `FAIL` | `STEP F5 FAIL` / `STEP 17 FAIL` z `run` pozycji | `excluded <DW>`, dowód kończy się `(excluded <DW>)` | brak |
| REQ-03 | `FAIL` z powodem | `STEP F5 FAIL busy` / `STEP 17 FAIL busy` | `fail bad-step-line` (moduł odrzuca powód przy `FAIL`), bez zmiany | brak |
| REQ-03 | `COULD-NOT-RUN` z powodem | `STEP <krok> COULD-NOT-RUN busy` | `could-not-run busy`, bez zmiany | brak |
| REQ-03 | `NOT-APPLICABLE` z powodem | `STEP <krok> NOT-APPLICABLE no-content` | `not-applicable no-content`, bez zmiany | brak |
| REQ-04 | mapa czytana przez dpad | mapa z numerami, `Get-MapExclusions` | jeden wpis `17 check-netflix-dpad#17 <DW>`, brak problemu | problem = czerwony przypadek `map-list` w `check-dpad-verdict.ps1` |
| REQ-02 | stan commitu gałęzi | mapa z placeholderami | `test-coverage-map.ps1` exit 1, dokładnie dwie linie `FAIL`: te dwie pozycje, `excluded must be DW-<n>` | inna linia `FAIL` = błąd zmiany |

</intent-contract>

## Code Map

- `tools/coverage-map.json` -- pozycje `check-netflix-dpad#17` (linia 1266) i `check-osk-netflix#F5` (linia 1560), obie `live-only`, bez `excluded`. Dziś żadna pozycja nie ma `excluded`. Dodaj `"excluded": "DW-NEW-backlog-40-<k>"` po `run`. Plik: indeks LF, drzewo robocze CRLF; zachowaj to.
- `tools/coverage-map.schema.md` -- wiersz `excluded`: tylko `DW-<n>`, tylko pozycja `<check>#<step>` ze statusem `live-only` albo `gap`. Bez zmiany.
- `tools/test-coverage-map.ps1:199-205` -- `excluded` musi pasować do `^DW-[0-9]+\z`, inaczej `excluded must be DW-<n>`; dla `check-netflix-dpad` krok musi być numerem (17 jest). Bez zmiany.
- `tools/check-netflix-dpad/verdict.ps1:112-154` -- `Get-MapItemExclusion` (ten sam format, linia 121) i `Get-MapExclusions` (czyta pole przy starcie checku; problem mapy = `exit 1` checku). Tylko do odczytu.
- `tools/check-dpad-verdict.ps1:286-292` -- przypadek `map-list` czyta prawdziwą mapę przez `Get-MapExclusions`; bramka (`selftests`) go uruchamia. Tylko do odczytu.
- `tools/live-run/plan.ps1:148-202` -- `Get-LiveRunStepVerdict` i `ConvertTo-LiveRunExcluded`: tylko werdykt `State=line`, `Result=fail`, pusty `Reason` daje `excluded` z dowodem `<dowód> (excluded <DW>)`; pusty `-Dw` zwraca werdykt bez zmiany. Wywołanie w `:262`. Tylko do odczytu.
- `tools/check-osk-netflix/foreground.ps1:647-661` -- dwie gałęzie `FAIL` części F5 (z `managed=false` i bez). AD-22 wyklucza cały krok, więc obie dają `excluded` (przyjęte, DW-522).
- `_bmad-output/initiative-mediastation-mvp/deferred-work.md` -- DW-503 w linii 5338 (`status: open`); najwyższy numer na HEAD to DW-535; plik nie jest w porządku numerów. Brak nagłówków `### DW-NEW-`. Nowe wpisy dodaj na końcu pliku. LF.
- `.agents/skills/fp-lead-core/scripts/dw_number.py` -- numeruje zadeklarowane placeholdery; `--no-base` bierze każdą linię jako nową. Tylko do dowodu bramki (Design Notes).
- `tools/check-netflix-dpad.ps1:88-89` -- tekst pomocy mówi „The map has no `excluded` field for this check”. Po tym tickecie to nieprawda, ale checki są poza zakresem: tylko wpis w `Open` handoffu.

## Tasks & Acceptance

**Execution:**
- [x] `_bmad-output/initiative-mediastation-mvp/deferred-work.md` -- dodaj na końcu `### DW-NEW-backlog-40-1: ...` (F5: AD-8, `managed=false` z projektu, ticket 10.10; zamknie go nowy scenariusz F5 albo decyzja architektury) i `### DW-NEW-backlog-40-2: ...` (krok 17: bramka profili po wyczyszczeniu ciasteczek, zachowanie serwisu z DW-113; zamknie go krok 17, który rozpoznaje bramkę profili). Każdy: `origin: backlog-40`, `location`, `severity: medium`, `owner`, przyczyna, `status: open`, zdanie o usunięciu pola `excluded` w commicie, który zamyka wpis. Zamknij DW-503: `status: done 2026-12-22`, linia `Update` z backlog-40 (MED-153) i oboma placeholderami -- REQ-01, REQ-05.
- [x] `tools/coverage-map.json` -- `"excluded": "DW-NEW-backlog-40-1"` na `check-osk-netflix#F5`, `"excluded": "DW-NEW-backlog-40-2"` na `check-netflix-dpad#17`; nic więcej -- REQ-02.
- [x] commit gałęzi -- oba pliki i plan, po ścieżce, z placeholderami; zapisz SHA -- REQ-01, REQ-02, REQ-05.
- [x] dowód na drzewie z numerami -- kroki 1-6 z `## Verification` („Dowód z numerami”); wyniki i metoda do planu po przywróceniu plików -- REQ-03, REQ-04.

**Acceptance Criteria:**
- REQ-01: WHEN ticket dodaje wykluczenia, `deferred-work.md` shall mieć dwa nowe wpisy `status: open` z nagłówkiem `### DW-NEW-backlog-40-<k>: ...`, z `origin`, `location`, `severity`, `owner`, przyczyną i warunkiem zamknięcia.
- REQ-02: WHEN mapa jest zmieniona, `check-osk-netflix#F5` shall mieć `excluded` = `DW-NEW-backlog-40-1`, a `check-netflix-dpad#17` shall mieć `excluded` = `DW-NEW-backlog-40-2`.
- REQ-02: WHEN mapa jest zmieniona, żadna inna pozycja shall nie mieć `excluded`.
- REQ-02: WHEN `dw_number.py --no-base` numeruje drzewo robocze, pole `excluded` każdej z dwóch pozycji shall dostać ten sam `DW-<n>` co nagłówek jej wpisu.
- REQ-03: WHEN polecenie REQ-03 biegnie na mapie z numerami, czysta linia `FAIL` każdej pozycji shall dać `excluded <DW>` z `(excluded <DW>)` w dowodzie.
- REQ-03: WHEN polecenie REQ-03 biegnie na mapie z numerami, `FAIL busy`, `COULD-NOT-RUN busy` i `NOT-APPLICABLE no-content` shall dać wynik bez zmiany.
- REQ-04: WHEN biegną `tools/test-coverage-map.ps1` i `tools/live-run.ps1 -ShowPlan` na mapie z numerami, test mapy shall dać exit 0, a plan biegu shall nie mieć wywołań `bad`.
- REQ-04: WHEN bramka biegnie na drzewie z numerami, jej ostatnia linia shall być `GATE PASS`.
- REQ-04: WHEN dowód się kończy, `git diff -- tools/coverage-map.json _bmad-output/initiative-mediastation-mvp/deferred-work.md` shall być pusty.
- REQ-05: WHEN ticket się kończy, DW-503 shall mieć `status: done` z datą, odnośnikiem do backlog-40 i placeholderami obu nowych wpisów.

## Implementation Notes

Dev, 2026-12-22 (auto), maszyna ALDER (`COMPUTERNAME` ALDER, płyta B760 Pro RS/D4, model B760 Pro RS/D4). Baza `3a52969e` jest przodkiem HEAD (`git merge-base --is-ancestor`, exit 0); drzewo czyste na starcie (HEAD `8dcc3c4e`).

- `deferred-work.md` (LF, UTF-8 bez BOM): dodane na końcu `### DW-NEW-backlog-40-1` (F5) i `### DW-NEW-backlog-40-2` (krok 17), oba `status: open`, `origin`, `location`, `severity: medium`, `owner`, przyczyna, warunek zamknięcia i zdanie o usunięciu pola `excluded` w commicie zamykającym (AD-22). DW-503: `status: done 2026-12-22` i nowa linia `Update` z backlog-40 (MED-153) i oboma placeholderami. Numer DW-503 bez zmiany.
- `tools/coverage-map.json` (CRLF w drzewie roboczym, bez BOM, ASCII): `"excluded": "DW-NEW-backlog-40-1"` na `check-osk-netflix#F5`, `"excluded": "DW-NEW-backlog-40-2"` na `check-netflix-dpad#17`; `git diff --stat`: 4 wstawienia i 2 usunięcia, wynikają tylko z dopisanego przecinka po `run` i nowej linii `excluded`; CRLF 1811 = LF 1811 (przed zmianą 1809).
- Odchylenie planu, test mapy bez `-InventoryDir`: `pwsh -NoProfile -File tools/test-coverage-map.ps1` na stanie commitu daje exit 1 i 60 linii `FAIL`, nie 2. Dwie z nich to oczekiwane `excluded must be DW-<n>` (obie pozycje); pozostałe 58 to `no inventory for runner ...` (brak `cases.jsonl` i `vitest-edge.jsonl`: test mapy biegnie bez `-InventoryDir` biegu bramki), niezależne od tej zmiany. Pełny wynik biegu 1: `%TEMP%\mediastation-briefs\backlog-40-dev-test-1.log`. Bramka daje test mapy `-InventoryDir`, więc to ona jest dowodem REQ-04 (`GATE PASS`); kroki 2 dowodu z numerami oceniam po odjęciu linii `no inventory` i zapisuję to w `## Verification`.

## Review Triage Log

### 2026-12-22 — Review pass
- verdicts: 18 findings — high 0, medium 0, low 11, false 7, maybe-false 0
- findings:
  - `[false]` `[reject]` Blind: placeholder DW id in `excluded` can be rejected by the validators — placeholder on the branch is the decision of the brief and of Design Notes (opcja 3, 2026-12-22 (auto)); `dw_number.py` numbers the map at merge, proven with `--no-base` (kroki 1-4 w `## Dev Verification Record`).
  - `[false]` `[reject]` Blind: nothing shows the change was validated — `## Dev Verification Record` has the commands, exit codes and logs (map test, `-ShowPlan`, REQ-03, `Get-MapExclusions`, gate `GATE PASS`).
  - `[low]` `[reject]` Blind: `reason` text of the two map items does not say the step is known red — the DW entry carries the cause; the task says "nic więcej" in the map; rare, and the fix touches map text outside the ticket.
  - `[low]` `[reject]` Blind: asymmetric description of which side reads `excluded`, and line numbers go stale — the entries cite the same conventions as DW-503 and the neighbours (line ranges); `plan.ps1` is the reader for both checks and the F5 entry names it; no wrong claim.
  - `[low]` `[reject]` Blind: new entries have no ticket ref or re-check trigger — AD-22 asks for an open entry with the cause and the closing ticket; both entries state what closes them; other entries in the file use `owner: backlog`.
  - `[low]` `[reject]` Blind: DW-503 `done` hides that it was closed by exclusion — the new `Update` line says so and names both successor entries; cosmetic.
  - `[false]` `[reject]` Edge: merge numbering may skip the map — `dw_number.py` replaces each declared placeholder in every merged file; the run on `tools/coverage-map.json` numbered it (DW-536, DW-537), and the gate has the map test after the merge.
  - `[low]` `[patch]` Edge: DW entry of F5 names only the `managed=false` branches but the field excludes every clean `FAIL` of F5 (`foreground.ps1:625-631`, `:639-646`, the not-established branch of `:655`) — verified in the code; fix applied: `location` and `reason` of `DW-NEW-backlog-40-1` name those branches (commit `f38d7988`).
  - `[low]` `[reject]` Edge: a bare `FAIL` of step 17 from another cause becomes `excluded` — the accepted price of AD-22 (DW-522, `done`); the reason line of `DW-NEW-backlog-40-2` already says the field also hides a new regression in the step.
  - `[false]` `[reject]` Edge: DW-503 `done` while the fix is placeholder-only — the DW-503 closing and the map change are in the same branch and merge together; a revert takes both.
  - `[low]` `[reject]` Verification gap: no repo test pins `excluded` on the two real items; dropping it stays green — the ticket says the REQ-03 evidence is a command in the plan, not in the repo, and its scope excludes the check scripts and `live-run`; the dropped field would need a merge that loses a map line (a conflict on the same lines, backlog-41 and backlog-46 touch other items); the fix adds tests in files outside the scope.
  - `[low]` `[reject]` Verification gap, other: nothing checks that the DW a map item cites exists and is open — pre-existing for every `excluded` field (AD-22 rule, DW-522), not caused by this change; a fix adds a new gate rule.
  - `[low]` `[patch]` Verification gap, other: `Location` of the F5 entry lists only `:647-661` — same root cause as the Edge finding on F5; fixed with it (commit `f38d7988`).
  - `[low]` `[reject]` Verification gap, other: help text of `tools/check-netflix-dpad.ps1:88-89` says the map has no `excluded` field for this check — caused by this change but the checks are outside the intent (Never); reported under `Open` in the handoff.
  - `[false]` `[reject]` Verification gap, other: the committed state has no green gate — intended by the branch convention (placeholder); the gate and the map test ran on the numbered tree and the files were restored.
  - `[false]` `[reject]` Intent alignment: the map surface rejects the placeholder (`^DW-[0-9]+\z`) so REQ-04 does not hold on the branch — the decision of the brief and Design Notes; REQ-04 is proved on the numbered tree, and the committed state is expected to give the two `excluded must be DW-<n>` lines (REQ-02 row of the matrix).
  - `[low]` `[reject]` Intent alignment: REQ-03 and REQ-04 behaviours are not exercised by a repo test — same as the Verification gap finding: the ticket asks for a plan command; no new repo test in scope.
  - `[false]` `[reject]` Intent alignment: REQ-01 numbers and REQ-05 numbers are placeholders — the brief replaces "next number" with the placeholder and the Backlog Lead numbers it at the merge (Design Notes, "REQ-01 następny numer").
## Design Notes

**Placeholder w mapie, dowód bramki na drzewie z numerami (opcja 3; 2026-12-22 (auto), Ticket Lead, brief planu próby 2).** Reguła DW wymaga placeholdera `DW-NEW-backlog-40-<k>` w nagłówku wpisu i w każdym cytacie. Pole `excluded` cytuje wpis, ale format przyjmuje tylko `^DW-[0-9]+\z` (`tools/test-coverage-map.ps1:200`, `verdict.ps1:121`). Na commicie gałęzi mapa z placeholderami daje więc dwie linie `FAIL ... excluded must be DW-<n>` i czerwony `map-list`. Merge to naprawia: `dw_number.py` numeruje wpis i każdy jego cytat w plikach merge'a, także w mapie. Format numeru to jedyne, co sprawdza reguła, więc wynik bramki nie zależy od wartości numeru. Dlatego Dev dowodzi bramki i REQ-03/REQ-04 na drzewie roboczym z numerami, bez commitu, i potem przywraca pliki. Odrzucone: prawdziwe numery w commicie (kolizja z równoległymi ticketami, `dw_number.py` ich nie zmieni) i czerwona bramka gałęzi (zmiana Verify ticketu).

**REQ-01 „następny numer” (2026-12-22 (auto)).** Ticket mówi „numer: następny po najwyższym `DW-<n>` na HEAD”. Brief zastępuje to placeholderem; następny numer daje `dw_number.py` przy merge'u na `master`. Dowód z numerami pokazuje numery `--no-base` (oczekiwane DW-536 i DW-537 przy DW-535 na HEAD); to nie są numery z merge'a.

**Wznowienie planu (2026-12-22 (auto), sesja Plan próby 2).** Próba 1 zostawiła plan ze `status: blocked` (luka numeru wpisu w polu `excluded`). Brief próby 2 rozstrzyga lukę (opcja 3) i każe dokończyć plan do `ready-for-dev`, więc ta sesja nie zatrzymała się na „blocked plan supplied”: przyjęła decyzję jako odblokowanie i dokończyła plan. Z próby 1 zostają Intent, Code Map (fakty sprawdzone na drzewie 2026-12-22), macierz REQ-03 i polecenie REQ-03.

## Verification

Maszyna planu: ALDER (`COMPUTERNAME` ALDER, płyta B760 Pro RS/D4, model B760 Pro RS/D4, Windows 11 Home), 2026-12-22. Dev zapisuje swoją maszynę tak samo. Pełne wyjście każdego biegu testów do pliku logu z briefu Dev; ścieżka i każdy czerwony test do planu.

**Commands (stan commitu gałęzi, z placeholderami):**
- `pwsh -NoProfile -File tools/test-coverage-map.ps1` -- expected: exit 1, dokładnie dwie linie `FAIL`, dla `check-osk-netflix#F5` i `check-netflix-dpad#17`, obie `excluded must be DW-<n>`. Ten wynik jest oczekiwany (placeholder przed merge'em); inna linia `FAIL` to błąd zmiany.

**Dowód z numerami (drzewo robocze, bez commitu; po commicie gałęzi, na czystym drzewie):**
1. `uv run .agents/skills/fp-lead-core/scripts/dw_number.py --deferred _bmad-output/initiative-mediastation-mvp/deferred-work.md --no-base tools/coverage-map.json` -- expected: exit 0; `numbered` ma dokładnie `DW-NEW-backlog-40-1` i `DW-NEW-backlog-40-2`; `changed` to te dwa pliki; brak `undeclared`. Nie podawaj planu ani `--commit`. Zapisz JSON w planie.
2. `pwsh -NoProfile -File tools/test-coverage-map.ps1` -- expected: exit 0, brak linii `FAIL`.
3. `pwsh -NoProfile -File tools/live-run.ps1 -ShowPlan` -- expected: plan bez wywołań `bad` (nie startuje żadnego checku).
4. REQ-03 (polecenie tylko w planie, nie w repo):
   ```powershell
   pwsh -NoProfile -Command '
     Import-Module ./tools/MediaStation.Checks.psm1 -Force
     . ./tools/check-netflix-dpad/verdict.ps1
     . ./tools/live-run/plan.ps1
     $map = [IO.File]::ReadAllText("tools/coverage-map.json") | ConvertFrom-Json
     foreach ($id in "check-osk-netflix#F5", "check-netflix-dpad#17") {
       $item = @($map.items | Where-Object { $_.id -ceq $id })[0]
       $step = $id.Split("#")[1]; $key = [string]$item.run; $dw = (Get-MapItemExclusion -Item $item).Dw
       foreach ($line in "STEP $step FAIL", "STEP $step FAIL busy", "STEP $step COULD-NOT-RUN busy", "STEP $step NOT-APPLICABLE no-content") {
         $v = ConvertTo-LiveRunExcluded -Verdict (Get-LiveRunStepVerdict -Lines @($line) -Step $step -InItemRun $true -Key $key) -Dw $dw
         "{0} | {1} | {2} {3} | {4}" -f $id, $line, $v.Result, $v.Reason, $v.Evidence
       }
     }'
   ```
   -- expected: dla każdej pozycji linia `FAIL` daje `excluded <DW>` i dowód `... (excluded <DW>)`; `FAIL busy` daje `fail bad-step-line`; `COULD-NOT-RUN busy` daje `could-not-run busy`; `NOT-APPLICABLE no-content` daje `not-applicable no-content`.
5. `pwsh -NoProfile -File tools/run-gates.ps1 -Ref backlog-40` -- raz, w tle, limit co najmniej 45 min; czekaj na koniec w tej samej turze -- expected: ostatnia linia `GATE PASS`. Nie commituj nic w czasie bramki.
6. `git checkout -- tools/coverage-map.json _bmad-output/initiative-mediastation-mvp/deferred-work.md`, potem `git diff --exit-code -- tools/coverage-map.json _bmad-output/initiative-mediastation-mvp/deferred-work.md` -- expected: exit 0. Dopiero potem zapisz w planie wyniki kroków 1-6, metodę i commit, na którym biegły, i zrób commit planu po ścieżce.

**Live (not-applicable: live checks off):**
- `tools/check-osk-netflix.ps1 -Target foreground -Manual` (część F5 daje `STEP F5 FAIL`, a żywy bieg ocenia pozycję `excluded`) -- not-applicable, live checks off.
- `tools/check-netflix-dpad.ps1 -Manual` (start czyta mapę bez błędu; krok 17 wykluczony w werdykcie) -- not-applicable, live checks off.

## Dev Verification Record

Dev, 2026-12-22 (auto), maszyna ALDER (B760 Pro RS/D4, Windows 11 Home). Commit gałęzi: `3c84cda88958cb8c081e008ef67bf86b9d97e214` (placeholdery). Logi w `%TEMP%\mediastation-briefs\` (`backlog-40-dev-*`). Żaden test nie był czerwony poza tym, co opisano niżej.

| # | Polecenie (stan drzewa) | Exit | Czas | Wynik / log |
|---|-------------------------|------|------|-------------|
| B1 | `pwsh -NoProfile -File tools/test-coverage-map.ps1` (commit gałęzi, placeholdery) | 1 | 5 s | Oczekiwane dwie linie `FAIL ... excluded must be DW-<n>` (`check-netflix-dpad#17`, `check-osk-netflix#F5`) są. Poza nimi 58 linii `FAIL ... no inventory for runner ...` (test mapy biegnie bez `-InventoryDir` biegu bramki; brak `cases.jsonl` i `vitest-edge.jsonl`). Zero innych linii `FAIL`. Log: `backlog-40-dev-test-1.log`. Odchylenie planu: plan oczekiwał dokładnie 2 linii. |
| 1 | `dw_number.py --deferred ... --no-base tools/coverage-map.json` (drzewo z numerami, bez commitu) | 0 | 0 s | `numbered`: `DW-NEW-backlog-40-1` -> DW-536, `DW-NEW-backlog-40-2` -> DW-537; `changed`: `deferred-work.md` i `tools/coverage-map.json`; `next_free` DW-538. `kept` i `undeclared` nie są puste: 13 placeholderów `DW-NEW-retro-*` i `DW-NEW-retro-kontrakt-*` ze starych linii HEAD, bez związku z tym ticketem (nie są zadeklarowane nagłówkiem). W mapie `excluded` F5 = DW-536, krok 17 = DW-537; nagłówki `### DW-536` i `### DW-537` w `deferred-work.md`. Log: `backlog-40-dev-step1.json`. |
| 2 | `pwsh -NoProfile -File tools/test-coverage-map.ps1` (drzewo z numerami) | 1 | 4 s | 58 linii `FAIL`, wszystkie `no inventory ...` (jak w B1); zero linii `FAIL` o `excluded`; zero innych `FAIL`. Brak `excluded must be DW-<n>`. Odchylenie planu: plan oczekiwał exit 0; exit 1 z samego braku `-InventoryDir`. Pełny test mapy z inwentarzem biegnie w bramce (krok 5: `MAP covered=33 live-only=252 gap=0`, `PASS coverage-map`). Log: `backlog-40-dev-test-2.log`. |
| 3 | `pwsh -NoProfile -File tools/live-run.ps1 -ShowPlan` (drzewo z numerami) | 0 | 1 s | `PLAN invocations=34 run=33 skip=1 bad=0 l5=2`; `check-netflix-dpad.ps1` i `check-osk-netflix.ps1 -Target foreground` są `RUN`. Log: `backlog-40-dev-step3.log`. |
| 4 | REQ-03: polecenie z kroku 4 `## Verification`, zapisane w pliku poza repo `%TEMP%\mediastation-briefs\backlog-40-dev-req03.ps1` | 0 | 1 s | Patrz niżej. Log: `backlog-40-dev-step4.log`. |
| 4b | `Get-MapExclusions -MapText <mapa> -Steps 1..17` (REQ-04, odczyt przez dpad) | 0 | 2 s | `entries: 17 check-netflix-dpad#17 DW-537`, `problems: 0`. Log: `backlog-40-dev-step4b.log`. |
| 5 | `pwsh -NoProfile -File tools/run-gates.ps1 -Ref backlog-40` (drzewo z numerami, w tle, bez commitu w czasie biegu) | 0 | start 09:03:48, ok. 1 h 43 min z kolejką na mutex `Local\MediaStation.Gate` (inne biegi bramki), sam bieg ok. 31 min | Ostatnia linia `GATE PASS`. Kroki: dotnet-test 172,6 s, npm-test-edge 131,4 s, selftests 1407,5 s, check-checks-module [5.1] 137,9 s i [7] 100,6 s, coverage-map 8,3 s; `RUNNER selftest passed=5334 failed=0`, `RUNNER check passed=1836 failed=0 skipped=16`, `RUNNER node passed=254`. Log: `backlog-40-dev-gate.log`. |
| 6 | `git checkout -- tools/coverage-map.json _bmad-output/initiative-mediastation-mvp/deferred-work.md`, potem `git diff --exit-code -- <te same pliki>` | 0 | 0 s | Diff pusty; `tools/coverage-map.json` znowu z placeholderami (`DW-NEW-backlog-40-1`, `-2`), CRLF w drzewie roboczym. |
| S1 | `powershell -NoProfile -ExecutionPolicy Bypass -File tools/run-gates.ps1 -SelfTest` | 0 | 380 s | `SELFTEST PASS (55 cases)`. Log: `backlog-40-dev-test-3.log`. |
| S2 | `pwsh -NoProfile -File tools/run-gates.ps1 -SelfTest` | 0 | 359 s | `SELFTEST PASS (55 cases)`. Log: `backlog-40-dev-test-4.log`. |

Wynik REQ-03 (`backlog-40-dev-step4.log`, numery z `--no-base`):

```
check-osk-netflix#F5 | STEP F5 FAIL | excluded DW-536 | tools/check-osk-netflix.ps1 -Target foreground: STEP F5 FAIL (excluded DW-536)
check-osk-netflix#F5 | STEP F5 FAIL busy | fail bad-step-line | ... (the line 'STEP F5 FAIL busy': the result FAIL takes no reason, got 'busy')
check-osk-netflix#F5 | STEP F5 COULD-NOT-RUN busy | could-not-run busy | ...: STEP F5 COULD-NOT-RUN busy
check-osk-netflix#F5 | STEP F5 NOT-APPLICABLE no-content | not-applicable no-content | ...: STEP F5 NOT-APPLICABLE no-content
check-netflix-dpad#17 | STEP 17 FAIL | excluded DW-537 | tools/check-netflix-dpad.ps1: STEP 17 FAIL (excluded DW-537)
check-netflix-dpad#17 | STEP 17 FAIL busy | fail bad-step-line | ... (the line 'STEP 17 FAIL busy': the result FAIL takes no reason, got 'busy')
check-netflix-dpad#17 | STEP 17 COULD-NOT-RUN busy | could-not-run busy | ...: STEP 17 COULD-NOT-RUN busy
check-netflix-dpad#17 | STEP 17 NOT-APPLICABLE no-content | not-applicable no-content | ...: STEP 17 NOT-APPLICABLE no-content
```

Testów .NET i Desktop: osobno nie biegły; bramka biegnie `dotnet test --filter "Category!=Desktop"` (krok `dotnet-test`, PASS), a testy `Category=Desktop` nie biegły (żywe sprawdzenia wyłączone).

Live (not-applicable: live checks off): `tools/check-osk-netflix.ps1 -Target foreground -Manual` i `tools/check-netflix-dpad.ps1 -Manual`.
## Earlier plan attempt 1

Próba 1 (2026-12-22, ALDER, commit 2f140e89) zatrzymała się na luce: placeholder `DW-NEW-backlog-40-<k>` w polu `excluded` nie przechodzi reguły `^DW-[0-9]+\z`, więc bramka gałęzi nie da `GATE PASS`. Ticket Lead wybrał opcję 3 (Design Notes).

## Auto Run Result

Status: built
Machine: ALDER (B760 Pro RS/D4, Windows 11 Home), 2026-12-22.

Summary: dwa nowe otwarte wpisy DW (`DW-NEW-backlog-40-1` dla F5, `DW-NEW-backlog-40-2` dla kroku 17) w `deferred-work.md`, pole `excluded` na `check-osk-netflix#F5` i `check-netflix-dpad#17` w `tools/coverage-map.json` oraz DW-503 `status: done 2026-12-22`. Kod reguły i checki bez zmiany. Commit gałęzi ma placeholdery (opcja 3, 2026-12-22 (auto)); numery dał `dw_number.py --no-base` na drzewie bez commitu (DW-536, DW-537), potem pliki przywrócone.

Files changed:
- `_bmad-output/initiative-mediastation-mvp/deferred-work.md` -- dwa nowe wpisy na końcu, DW-503 zamknięty z linią `Update`.
- `tools/coverage-map.json` -- pole `excluded` na dwóch pozycjach `live-only`.
- plan (`...-plan.md`) -- ten plik: Implementation Notes, Dev Verification Record, Review Triage Log.

Commits: `3c84cda88958cb8c081e008ef67bf86b9d97e214` (zmiana), `26bf3d170abcb6024f2efe3ac07bbfade588d779` (rekord weryfikacji), `f38d79886263acddd50b6fc78ac0c1d117fd2fc2` (poprawka wpisu F5 z przeglądu); commit planu z finalizacją po nich.

Review (thorough, 4 lenses, 18 findings): patches applied 1 entry (low; wpis F5 nazywa wszystkie gałęzie `FAIL` objęte polem); items deferred 0; rejected 16 with reasons in `## Review Triage Log` (7 false, 9 low).

Follow-up review recommendation: false (patched: high 0, medium 0, low 1).

Verification performed (details, exit codes and logs in `## Dev Verification Record`): `dw_number.py --no-base` -> DW-536 i DW-537; `tools/test-coverage-map.ps1` na stanie commitu: dwie oczekiwane linie `excluded must be DW-<n>`; na drzewie z numerami zero linii o `excluded`; w obu biegach 58 linii `no inventory` (test mapy bez `-InventoryDir`), exit 1; `live-run.ps1 -ShowPlan`: `bad=0`; polecenie REQ-03 dla obu pozycji: czysty `FAIL` -> `excluded DW-536` i `DW-537`, reszta bez zmiany; `Get-MapExclusions`: wpis kroku 17, 0 problemów; `tools/run-gates.ps1 -Ref backlog-40` na drzewie z numerami: `GATE PASS`; self-test bramki `-SelfTest` w `powershell` 5.1 i `pwsh` 7: `SELFTEST PASS (55 cases)` oba. Po poprawce z przeglądu (tylko tekst `deferred-work.md`, którego żaden krok bramki nie czyta) powtórzono numerowanie i test mapy (0 linii `FAIL` poza `no inventory`); bramki nie powtórzono. Pliki przywrócone: `git diff --exit-code` na obu pustym. Live: `not-applicable`, `live checks off`.

Residual risks: (1) pole `excluded` wyklucza cały krok, więc nowa regresja w F5 albo w kroku 17 daje `excluded` aż do zamknięcia wpisu (DW-522, przyjęte). (2) Commit gałęzi jest czerwony w teście mapy do numerowania przy merge'u (placeholdery); Backlog Lead uruchamia `dw_number.py` na plikach merge'a (`deferred-work.md`, `tools/coverage-map.json`, ten plan i ticket). (3) Żaden test w repo nie przypina `excluded` na tych dwóch pozycjach (ticket: polecenie w planie, nie w repo). (4) `dw_number.py` zgłasza 13 starych placeholderów `DW-NEW-retro-*` jako `undeclared` (stare linie HEAD, bez związku).
Open: tekst pomocy `tools/check-netflix-dpad.ps1:88-89` ("The map has no `excluded` field for this check") jest nieprawdziwy po tym tickecie; checki poza zakresem.