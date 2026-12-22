---
title: 'Mapa: znane czerwone kroki osk F5 i dpad 17 mają pole `excluded` z otwartym wpisem DW'
type: chore
ticket: '40'
created: '2026-12-22'
status: blocked
baseline_revision: '3a52969e3f40ae99ac98534a05006a9ba992ea06'
route: full
route_source: pinned
risk: medium
review: ''
review_source: ''
lenses_ran: []
review_loop_iteration: 0
followup_review_recommended: false
context:
  - tools/coverage-map.schema.md
warnings: []
deferred: []
blocked_at: "2026-12-22"
blocked_reason: "intent gap: excluded field of the map takes only DW-<n>; the brief's DW-NEW placeholder there makes the branch gate red (GATE FAIL), the ticket needs GATE PASS; options 1-3 in the plan's Design Notes, recommendation 3"
---

<intent-contract>

## Intent

**Traces:** REQ-01, REQ-02, REQ-03, REQ-04, REQ-05

**Problem:** Ticket 6.23 zmienił wynik części F5 `check-osk-netflix` i kroku 17 `check-netflix-dpad` na `FAIL`. Obie przyczyny są znane i produkt ich nie naprawi (F5: AD-8, `managed=false` z projektu; krok 17: bramka profili serwisu, DW-113). Po `live_run = true` każdy żywy bieg da więc fałszywy `fail` i ticket naprawczy (DW-503).

**Approach:** Dwa nowe otwarte wpisy DW nazywają przyczyny. Pozycje `check-osk-netflix#F5` i `check-netflix-dpad#17` w `tools/coverage-map.json` dostają pole `excluded` z numerem swojego wpisu. DW-503 dostaje `status: done`. Kod reguły (`ConvertTo-LiveRunExcluded`, `Get-MapItemExclusion`) zostaje bez zmiany.

## Boundaries & Constraints

**Always:** Pole `excluded` tylko na tych dwóch pozycjach, obie `live-only`. Każdy nowy wpis DW ma `status: open`, `origin`, `location`, `severity`, `owner` i przyczynę, oraz mówi, co go zamknie. Mapa zostaje ASCII bez BOM. Ticket, który zamknie nowy wpis, usuwa pole w tym samym commicie (warunek AD-22; zapisz go w obu wpisach).

**Never:** Zmiana `tools/live-run.ps1`, `tools/live-run/*`, `tools/MediaStation.Checks.psm1`, checków (`check-osk-netflix`, `check-netflix-dpad`, `check-dpad-verdict`), tekstu AD-8 i AD-22, AGENTS.md. Węższe wykluczenie (podkrok, prefiks problemu: DW-439, DW-453). Przełącznik `live_run` i każdy żywy bieg. Pole `excluded` na innej pozycji. Tickety backlog-41 i backlog-46 też zmieniają mapę: nie ruszaj ich pozycji.

## I/O & Edge-Case Matrix

| ID | Scenario | Input / State | Expected Output / Behavior | Error Handling |
|----|----------|--------------|---------------------------|----------------|
| REQ-03 | czysty `FAIL` | `STEP F5 FAIL` / `STEP 17 FAIL` z `run` pozycji | `excluded`, powód = numer wpisu, dowód kończy się `(excluded <numer>)` | brak |
| REQ-03 | `FAIL` z powodem | `STEP F5 FAIL busy` / `STEP 17 FAIL busy` | `fail bad-step-line` (moduł odrzuca powód przy `FAIL`), bez zmiany | brak |
| REQ-03 | `COULD-NOT-RUN` z powodem | `STEP <krok> COULD-NOT-RUN busy` | `could-not-run busy`, bez zmiany | brak |
| REQ-03 | `NOT-APPLICABLE` z powodem | `STEP <krok> NOT-APPLICABLE no-content` | `not-applicable no-content`, bez zmiany | brak |
| REQ-04 | mapa czytana przez dpad | prawdziwa mapa, `Get-MapExclusions` | jeden wpis `17 check-netflix-dpad#17 <numer>`, brak problemu | problem = czerwony przypadek `map-list` w `check-dpad-verdict.ps1` |

</intent-contract>

## Code Map

- `tools/coverage-map.json` -- pozycje `check-netflix-dpad#17` (ok. linia 1266) i `check-osk-netflix#F5` (ok. linia 1560), obie `live-only`, bez `excluded`. Dziś żadna pozycja mapy nie ma `excluded`. Dodaj pole `"excluded": "<numer>"` po `run`.
- `tools/coverage-map.schema.md` -- wiersz `excluded`: tylko `DW-<n>`, tylko pozycja `<check>#<step>` ze statusem `live-only` albo `gap`. Bez zmiany.
- `tools/test-coverage-map.ps1:199-207` -- test mapy: `excluded` musi pasować do `^DW-[0-9]+\z`, inaczej `excluded must be DW-<n>`; dla `check-netflix-dpad` krok musi być numerem (17 jest). Bez zmiany.
- `tools/check-netflix-dpad/verdict.ps1:112-154` -- `Get-MapItemExclusion` (ta sama reguła formatu `^DW-[0-9]+\z`) i `Get-MapExclusions` (czyta pole przy starcie checku, `tools/check-netflix-dpad.ps1:387-389`: problem mapy = `exit 1`). Tylko do odczytu.
- `tools/check-dpad-verdict.ps1:286-292` -- przypadek `map-list` czyta prawdziwą mapę przez `Get-MapExclusions`; po zmianie pokaże `1 entries: 17 check-netflix-dpad#17 <numer>`. Bramka (`selftests`) go uruchamia.
- `tools/live-run/plan.ps1:194-202` -- `ConvertTo-LiveRunExcluded`: tylko werdykt `State=line`, `Result=fail`, pusty `Reason` daje `excluded` z dowodem `<dowód> (excluded <DW>)`. `:148-181` `Get-LiveRunStepVerdict`. `:252,262` wywołanie w `Get-LiveRunItemResults`. Tylko do odczytu; plik ma strażnika dot-source (`:1`).
- `tools/check-osk-netflix/foreground.ps1:647-661` -- dwie gałęzie `FAIL` części F5 (z `managed=false` i bez). AD-22 wyklucza cały krok, więc obie dają `excluded` (przyjęte, DW-522).
- `_bmad-output/initiative-mediastation-mvp/deferred-work.md` -- DW-503 (ok. linia 5338, `status: open`); najwyższy numer na HEAD to DW-535; plik nie jest w porządku numerów (DW-526..530 są na końcu). Nowe wpisy dodaj na końcu pliku.
- `tools/check-netflix-dpad.ps1:88-89` -- tekst pomocy mówi „The map has no `excluded` field for this check”. Po tym tickecie to nieprawda, ale checki są poza zakresem (brief): tylko wpis w `Open` handoffu.

## Tasks & Acceptance

**Execution:**
- [ ] `_bmad-output/initiative-mediastation-mvp/deferred-work.md` -- dodaj dwa wpisy na końcu: F5 (przyczyna AD-8, `managed=false` z projektu, ticket 10.10; zamknie go nowy scenariusz F5 albo decyzja architektury) i krok 17 (bramka profili po wyczyszczeniu ciasteczek, zachowanie serwisu z DW-113; zamknie go krok 17, który rozpoznaje bramkę profili). Każdy: `origin: backlog-40`, `location`, `severity: medium`, `owner`, `reason`, `status: open`, zdanie o usunięciu pola `excluded` w commicie, który zamyka wpis. Zamknij DW-503: `status: done 2026-12-22` i linia `Update` z backlog-40 (MED-153) i numerami obu wpisów -- REQ-01, REQ-05.
- [ ] `tools/coverage-map.json` -- dodaj `excluded` do `check-osk-netflix#F5` (numer wpisu F5) i `check-netflix-dpad#17` (numer wpisu kroku 17); nic więcej -- REQ-02.
- [ ] plan -- zapisz polecenie REQ-03 z `## Verification`, jego wyjście i kod wyjścia dla obu pozycji -- REQ-03.

**Acceptance Criteria:**
- REQ-01: WHEN ticket dodaje wykluczenia, `deferred-work.md` shall mieć dwa nowe wpisy `status: open` z `origin`, `location`, `severity`, `owner`, przyczyną i warunkiem zamknięcia.
- REQ-02: WHEN mapa jest zmieniona, `check-osk-netflix#F5` i `check-netflix-dpad#17` shall mieć `excluded` z numerem swojego wpisu, a żadna inna pozycja shall nie mieć `excluded`.
- REQ-03: WHEN polecenie REQ-03 biegnie na prawdziwej mapie, czysta linia `FAIL` każdej pozycji shall dać `excluded` z numerem wpisu i `(excluded <numer>)` w dowodzie, a `FAIL busy`, `COULD-NOT-RUN busy` i `NOT-APPLICABLE no-content` shall zostać bez zmiany.
- REQ-04: WHEN biegną `tools/test-coverage-map.ps1` i `tools/live-run.ps1 -ShowPlan`, test mapy shall być zielony, a plan biegu shall nie mieć wywołań `bad`.
- REQ-05: WHEN ticket się kończy, DW-503 shall mieć `status: done` z datą, odnośnikiem do backlog-40 i numerami dwóch nowych wpisów.

## Implementation Notes

## Plan Change Log

## Review Triage Log

## Design Notes

**Sprzeczność numeru wpisu (otwarta, powód HALT `blocked`).** Brief wymaga placeholdera `DW-NEW-backlog-40-<k>` w nagłówku nowego wpisu i wszędzie, gdzie jest cytowany. Pole `excluded` mapy cytuje wpis, ale reguła formatu przyjmuje tylko `^DW-[0-9]+\z` (`tools/test-coverage-map.ps1:200`, `Get-MapItemExclusion` w `tools/check-netflix-dpad/verdict.ps1:121`). Placeholder w mapie daje na gałęzi: `FAIL check-...: excluded must be DW-<n>` w kroku `coverage-map` bramki i problem w przypadku `map-list` (`check-dpad-verdict.ps1`), czyli `GATE FAIL`; ticket (Verify, REQ-04) wymaga `GATE PASS`. `dw_number.py` zamienia placeholder w każdym pliku merge'a, więc po merge'u mapa byłaby dobra, ale bramka gałęzi nie. Pliki reguły i checki są poza zakresem. Możliwe drogi (decyzja Ticket Leada):

1. Placeholder w `deferred-work.md` i w planie, a w mapie prawdziwe numery DW-536 i DW-537 (następne po DW-535 na HEAD). Bramka gałęzi zielona. Ryzyko: inna gałąź zajmie te numery przed merge'em, a `dw_number.py` nie zmieni numerów w mapie.
2. Placeholder wszędzie, także w mapie. Bramka gałęzi czerwona na znanych liniach mapy; `GATE PASS` dopiero po numeracji na `master` (zmiana Verify ticketu).
3. Placeholder wszędzie, także w mapie (commit gałęzi). Dowód bramki: Dev uruchamia `dw_number.py --no-base` w drzewie roboczym bez commitu, biegnie bramka i REQ-03, potem przywraca pliki (`git checkout -- <pliki>`). Format numeru jest jedynym, co sprawdza reguła, więc wynik bramki nie zależy od numeru. Merge numeruje mapę i wpisy razem.

Rekomendacja planu: 3 (zgodna z regułą DW briefu i z `GATE PASS` ticketu, bez ryzyka kolizji numerów).

## Verification

**Commands:**
- `pwsh -NoProfile -File tools/test-coverage-map.ps1` -- expected: exit 0, brak linii `FAIL`.
- `pwsh -NoProfile -File tools/live-run.ps1 -ShowPlan` -- expected: plan bez wywołań `bad` (nie startuje żadnego checku).
- REQ-03 (polecenie tylko w planie, nie w repo; `<k>` z `-ceq`, porównania porządkowe):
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
  -- expected: dla każdej pozycji linia `FAIL` daje `excluded <numer>` i dowód `... (excluded <numer>)`; `FAIL busy` daje `fail bad-step-line`; `COULD-NOT-RUN busy` daje `could-not-run busy`; `NOT-APPLICABLE no-content` daje `not-applicable no-content`.
- `pwsh -NoProfile -File tools/run-gates.ps1 -Ref backlog-40` -- raz, w tle, limit co najmniej 45 min; pełne wyjście do `%TEMP%\mediastation-briefs\backlog-40-plan-test-<k>.log` -- expected: ostatnia linia `GATE PASS`.

**Live (not-applicable: live checks off):**
- `tools/check-osk-netflix.ps1 -Target foreground -Manual` (część F5 daje `STEP F5 FAIL`, a żywy bieg ocenia pozycję `excluded`) -- not-applicable, live checks off.
- `tools/check-netflix-dpad.ps1 -Manual` (start czyta mapę bez błędu; krok 17 wykluczony w werdykcie) -- not-applicable, live checks off.

## Auto Run Result

Status: blocked
Blocking condition: intent gap -- numer wpisu w polu `excluded` mapy: placeholder `DW-NEW-backlog-40-<k>` (brief) nie przechodzi reguły `^DW-[0-9]+\z`, więc bramka gałęzi nie da `GATE PASS` (ticket). Drogi 1-3 w `## Design Notes`; rekomendacja 3.
Machine: ALDER (B760 Pro RS/D4, Windows 11 Home), 2026-12-22.
