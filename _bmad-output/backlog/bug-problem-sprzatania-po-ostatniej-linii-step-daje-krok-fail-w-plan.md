---
title: 'Problem sprzątania po ostatniej linii STEP daje krok FAIL w checkach browserhosta i moonlight-host'
type: bugfix
ticket: '49'
created: '2026-12-23'
status: built
baseline_revision: 'fe10742c13ea6a1e2ec09dcf916fb426fa81969d'
route: 'full'
route_source: 'pinned'
risk: 'medium'
review: 'thorough'
review_source: 'pinned'
lenses_ran: ['blind-hunter', 'edge-case-hunter', 'verification-gap', 'intent-alignment']
review_loop_iteration: 0
followup_review_recommended: false
context:
  - tools/coverage-map.schema.md
  - tools/check-browserhost-adopt.ps1
  - tools/check-netflix-pause.ps1
warnings: []
deferred:
  - summary: >-
      DW-NEW-backlog-49-1: końcowa rama checków nie zgłasza części nieudanych zamknięć i usunięć jako problemu, więc krok `cleanup` może dać PASS, gdy proces albo plik został.
    evidence: |-
      `Stop-Profile` odrzuca wynik `Wait-For`; `Stop-Process` ma `-ErrorAction SilentlyContinue`; `check-browserhost-action.ps1` i `check-browserhost-reload.ps1` piszą o pozostawionej kopii instalacji tylko `Note`. Zachowanie istniało przed tym ticketem (kod wyjścia 0).
    location: >-
      tools/MediaStation.Checks.psm1:249-263
    severity: medium
  - summary: >-
      W `check-moonlight-host.ps1` rzut z `Add-Jsonl` po zapisie `M7` dodaje `run aborted` przed początkiem kroku `cleanup`, więc żaden krok nie jest FAIL.
    evidence: |-
      `Add-Jsonl` (linia 1774) stoi po `Save-StepResult -Id 'M7'`, jeszcze w `try`; `catch` dodaje problem przed `$cleanupAt`. Układ istniał przed tym ticketem i nie dotyczy sprzątania.
    location: >-
      tools/check-moonlight-host.ps1:1773-1778
    severity: low
---

<intent-contract>

## Intent

**Traces:** BUG-01, BUG-02, BUG-03, BUG-04, BUG-05 (kryteria ticketu backlog-49; ticket nie ma `covers`, `invariants` ani `okrs`)

**Problem:** `tools/live-run.ps1` ocenia pozycję tylko po liniach `STEP`. W dziewięciu żywych checkach wynik każdego kroku jest ustalony, zanim biegnie końcowa rama `Invoke-RunCleanup`, albo linie `STEP` nie czytają problemów ramy. Problem sprzątania daje wtedy kod 1 przy samych liniach `STEP ... PASS`, więc żywy bieg jest zielony, a plik użytkownika (np. `apps.json`) może zostać zmieniony.

**Approach:** Każdy z dziewięciu checków dostaje krok `cleanup` w `$Steps`. Okno tego kroku obejmuje końcową ramę, a jego linia `STEP` powstaje po ramie. Nowa reguła AST w `tools/check-checks-module.ps1` pilnuje tego na każdym żywym checku z końcową ramą. Mapa pokrycia dostaje pozycję `<check>#cleanup` dla każdego nowego kroku. Wpisy DW-562 i DW-433 są zamknięte.

## Boundaries & Constraints

**Always:**
- Wynik i linia `STEP` każdego kroku scenariusza zostają takie same jak przed zmianą w biegu bez problemu sprzątania (BUG-02).
- Żaden krok nie dostaje drugiej linii `STEP` (księga `-Ledger` zostaje w każdym wywołaniu `Write-StepResult`).
- Krok `cleanup` liczy tylko problemy, które doszły od początku końcowego `finally`. Problem `run aborted: ...` z `catch` należy do kroku, który był otwarty.
- Każdy nowy krok ma w pliku checku wywołanie `Write-StepResult -Id 'cleanup'` ze stałym id (wymóg testu mapy, `tools/coverage-map.schema.md`, „The STEP line”).
- Ścieżki „could not run” drukują linię kroku `cleanup` tak jak linie innych kroków (ten sam wynik i powód).
- Kod i komentarze po angielsku. Plan i wpisy DW po polsku.

**Never:**
- Nie zmieniaj tego, co kroki scenariuszy sprawdzają, kształtu linii `VERDICT`, kodów wyjścia ani `tools/live-run.ps1`.
- Nie zmieniaj zapisu kroków w module `tools/MediaStation.Checks.psm1` (backlog-50) ani filtra celu strony (backlog-59).
- Nie dotykaj plików innych buildów: `tools/check-supervise.ps1`, `tools/check-update.ps1`, `tools/check-osk-netflix.ps1`, `tools/check-home-s10.ps1`, `tools/check-run-entries.ps1`, `tools/fixtures/check-supervise.fixture.jsonl`, `src/MediaStation.Core/Logging/JsonLinesLog.cs` i jego testy, `SuperviseModeSourceTests.cs`, `LiveRunPlanScriptTests.cs`, `tools/cdp.*`, osk-overlay-probe, `web/page/edge/harness.ts`, `drift-probe-*`, `TestWait*.cs`. Gdy nowa reguła jest czerwona na jednym z nich, zatrzymaj build ze statusem `blocked` i podaj plik.
- Nie dodawaj nowego kroku bramki ani nowego czystego checku: reguła jest przypadkiem istniejącego `check-checks-module`.
- Nie uruchamiaj żywych checków, aplikacji, Edge z oknem ani pełnej bramki `tools/run-gates.ps1 -Ref ...`.
- Nie wpisuj wyjątków (listy zwolnionych checków) do nowej reguły.

## I/O & Edge-Case Matrix

| ID | Scenario | Input / State | Expected Output / Behavior | Error Handling |
|----|----------|--------------|---------------------------|----------------|
| BUG-01 | Akcja sprzątania rzuca po ostatnim kroku scenariusza | Każdy z 9 checków; pełny bieg; jedna akcja ramy rzuca | `STEP cleanup FAIL`; każdy krok scenariusza ma swój wynik sprzed ramy; jedna linia na krok; `VERDICT FAIL`, kod 1 | Następne akcje ramy biegną (`Invoke-RunCleanup`) |
| BUG-01 | Akcja ramy dodaje problem sama (`$problems.Add('cleanup: ...')`) | Checki z własnym `catch` w akcji (action, reload, restart, errors) | `STEP cleanup FAIL` | Bez wyjątku |
| BUG-02 | Czyste sprzątanie | Pełny bieg bez problemu ramy | Linie kroków scenariusza jak przed zmianą; dodatkowo `STEP cleanup PASS` | No error expected |
| BUG-02 | Bieg przerwany w kroku | `catch` dodaje `run aborted: ...`; rama czysta | Krok otwarty `FAIL`, dalsze kroki scenariusza `FAIL` (jak dziś); `STEP cleanup PASS` | Jak dziś |
| BUG-02 | „Could not run” przed `try` | Brak exe, lock, zajęty port | Każdy krok, także `cleanup`: wynik z powodu (np. `COULD-NOT-RUN no-build`) albo `FAIL`; kod 2 | Jak dziś |
| BUG-03 | Reguła na drzewie po zmianie | Każdy żywy check z końcową ramą | Przypadek `cleanup-frame-in-step`: PASS | Mniej niż 20 plików z końcową ramą to problem przypadku |
| BUG-03 | Reguła na starym kształcie | Tekst każdego z 9 checków z `ae2d4244` | Co najmniej 1 problem z nazwą checku i linią ramy | — |
| BUG-03 | Przypadki ujemne | Mutacje tekstu poprawionych checków (lista w Design Notes) | Każda mutacja: co najmniej 1 problem; tekst kontrolny: 0 problemów | Mutacja, która nie znajduje swojego tekstu, jest problemem przypadku |
| BUG-04 | Nowe kroki w mapie | `$Steps` 9 checków ma `cleanup` | `tools/coverage-map.json` ma 9 pozycji `<check>#cleanup`, `live-only`, z `run` jak reszta checku; test mapy nie daje linii `FAIL` dla tych checków | — |
| BUG-05 | Wpisy DW | DW-562, DW-433 | `status: done 2026-12-23`, linia `Update` z dowodem i odnośnikiem do backlog-49 | — |

</intent-contract>

## Code Map

Maszyna planu: ALDER (`B760 Pro RS/D4`). Fakty sprawdzone w drzewie na `ae2d4244`.

**Wynik sprawdzenia ticketu.** Ticket podaje 7 checków. Drzewo ma 9 checków z tą wadą: 7 z ticketu oraz `tools/check-moonlight-return.ps1` i `tools/check-browserhost-e2e.ps1`. BUG-03 wymaga zielonej reguły na każdym żywym checku z końcową ramą, więc plan naprawia wszystkie 9. Żaden z 2 dodatkowych plików nie jest na liście plików innych buildów.

Sześć checków browserhosta (ten sam kształt: `Write-StepResult` ostatniego kroku w `try`, rama w `finally`, potem `Write-MissingSteps -InProgress $stepRecord.Open`):
- `tools/check-browserhost-action.ps1` -- `$Steps` linia 71; `Write-MissingSteps` 131; krok `log` zapisany w 539; rama 545; `Write-MissingSteps` 577. Akcja 1 ramy ma własny `catch` z `$problems.Add('cleanup: ...')`.
- `tools/check-browserhost-reload.ps1` -- `$Steps` 65; `Write-MissingSteps` 126; `log` 511; rama 517; 546. Reguła `step-part-ids-rule` mutuje ten plik stałymi tekstami (`check-checks-module.ps1` 5307-5313): po zmianie każdy tekst `Old` ma nadal 1 wystąpienie.
- `tools/check-browserhost-reconnect.ps1` -- `$Steps` 77; `Write-MissingSteps` 159; `log` 383; rama 389; 406. Ma `-SelfTest` (`Invoke-SelfTest` 174: oczekiwane linie liczy z `$Steps`).
- `tools/check-browserhost-restart.ps1` -- `$Steps` 85; `Write-MissingSteps` 359; `log` 638; rama 644; 672. Ma `-SelfTest` (374).
- `tools/check-browserhost-tracer.ps1` -- `$Steps` 81; `Write-MissingSteps` 146; krok `runtime` przed `try` (243-248); `log` 402; rama 408; 425. Ma `-SelfTest` (161).
- `tools/check-browserhost-errors.ps1` -- `$Steps` 83; `Write-MissingSteps` 361; krok `E` 567; końcowa rama 573; 590. Ramy w funkcjach (202, 319, 354) i rama kroku `E` (566, wewnątrz zewnętrznego `try`) nie są końcową ramą. Ma `-SelfTest` (376).

Dwa checki Moonlight (wyniki z `Save-StepResult`, linie drukuje `Write-RunSteps` po ramie, ale okno ostatniego kroku zaczyna się po ramie):
- `tools/check-moonlight-host.ps1` -- `$Steps` 117; `Write-RunSteps` 550-587 (stałe id w `Write-StepResult`); self-test linii 835-884 (`Get-RunStepLines`, `Assert-StepLines`; przypadki „the stand-in did not build” 869 i „run aborted in M2” 873 wyliczają kroki); `M7` zapisany w 1769; rama 1776; `config` zaczyna się w 1801 (`$configAt` po ramie).
- `tools/check-moonlight-return.ps1` -- `$Steps` 100; `Write-RunSteps` 313-341; self-test linii przy 505; `log` zapisany w 999; rama 1005; `end` zaczyna się w 1046 (`$endAt` po ramie).

Zestaw browserhosta:
- `tools/check-browserhost-e2e.ps1` -- `$Steps` 116; `Write-SuiteSteps` 379-415 (nie dostaje `$runError`); `Get-Verdict` 350; `try` w gałęzi `else` (859), rama 881 z `-OnProblem`, który dopisuje tekst do `$script:runError`; wywołanie `Write-SuiteSteps` 917. Skutek dziś: problem ramy daje `verdict = fail` i kod 1, a linie `STEP` zostają `PASS`. `-SelfTest` ocenia `tools/fixtures/check-browserhost-e2e.fixture.jsonl`. Reguła `early-exit-step-lines-rule` mutuje ten plik stałymi tekstami (`check-checks-module.ps1` 4632-4655).

Wzory (nie zmieniaj): `tools/check-browserhost-adopt.ps1` 227-233 (`Write-MissingSteps -Except`), 1543-1546 (`Add-StepBegin -Id '10'` jako pierwsza instrukcja `finally`), 1604-1605 (linia kroku po `try`); `tools/check-netflix-pause.ps1` 3331-3363 (`$cleanupAt`, rama, `Save-StepResult -Id 'cleanup' -Since $cleanupAt`).

Moduł (nie zmieniaj): `tools/MediaStation.Checks.psm1` -- `Add-StepBegin` 2218 (znak `Marks`, nie zmienia `Open`), `Get-StepPartResult` 2271, `Save-StepResult` 2255, `Invoke-RunCleanup` 2281 (problem `cleanup: <tekst>` idzie do `-OnProblem`, inaczej do listy rekordu), `Write-UnfinishedSteps` 2150.

Reguły:
- `tools/check-checks-module.ps1` -- `$stopScopeFiles` 4913-4921 (każdy `tools/check-*.ps1` z `$Steps` na górnym poziomie, z gotowym AST); `Get-WiringRuleProblems` 4307 (mutacje `Old`/`New`/`Count`); `Get-StepSeamCopies` 5145 i jego przypadki 5233-5268 (wzór przypadku z progami zakresu i tekstem kontrolnym); `Get-StepPartIdProblems` 5272 (wymaga `Add-StepBegin` z tym samym id dla `Get-StepPartResult -Id`); nagłówek z opisem przypadków 216-220; licznik `NODESKTOP` na końcu. Bramka woła ten skrypt w obu edycjach (`tools/run-gates.ps1` 222, 637).
- `tools/coverage-map.json` -- pozycje checku to `{ id, status, reason, run }`; wzory: `check-browserhost-adopt#10` (376), `check-netflix-pause#cleanup` (1409). `run` każdego z 9 checków to `tools/<check>.ps1` (sprawdź w pozycjach tego checku).
- `tools/test-coverage-map.ps1` -- bijekcja `$Steps` ↔ pozycje `<check>#<step>` i wymóg wywołania `Write-StepResult -Id '<step>'` ze stałym id. Bez `-InventoryDir` pozycje `covered` dają `FAIL ... no inventory for runner`; pełną zieleń daje tylko bramka.
- `_bmad-output/initiative-mediastation-mvp/deferred-work.md` -- DW-433 (linia 4717), DW-562 (5889). Wzór zamknięcia: `status: done 2026-12-22` (5805) i linia `Update <data> (auto), <kto>, ran on ALDER (...)` (5951).

Żywe checki z końcową ramą, które są już dobre (reguła ma być na nich zielona bez zmiany pliku): `check-browserhost-adopt`, `check-shell-long-title` (kształt „znak”); `check-netflix-pause`, `-playback`, `-screens`, `check-audio-tiles`, `check-smoke` (kształt „licznik”); `check-install`, `check-hotfix-driver`, `check-supervise`, `check-update` (kształt „lista”); `check-native-tracer`, `check-foreground-report`, `check-home-s10`, `check-netflix-dpad`, `check-osk-netflix` (kształt „fakty”).

## Tasks & Acceptance

**Execution:**
- [x] `tools/check-checks-module.ps1` -- dodaj funkcję reguły `Get-CleanupFrameProblems -Ast -Label` i przypadki `cleanup-frame-in-step` (każdy plik `$stopScopeFiles`; próg: co najmniej 20 plików z końcową ramą) oraz `cleanup-frame-in-step-rule` (mutacje i tekst kontrolny z Design Notes, przez `Get-WiringRuleProblems`); dopisz oba przypadki do opisu w nagłówku -- najpierw reguła, żeby była czerwona na starym kształcie (BUG-03). Zapisz w `## Implementation Notes` wynik reguły na tekście każdego z 9 checków z `ae2d4244` (`git show ae2d4244:tools/<check>.ps1`, parsowanie w pamięci): liczba problemów i pierwszy tekst.
- [x] `tools/check-browserhost-action.ps1`, `tools/check-browserhost-reload.ps1`, `tools/check-browserhost-reconnect.ps1`, `tools/check-browserhost-restart.ps1`, `tools/check-browserhost-tracer.ps1`, `tools/check-browserhost-errors.ps1` -- dodaj `'cleanup'` na końcu `$Steps`; daj `Write-MissingSteps` parametr `-Except` jak w adopt; `Add-StepBegin -Id 'cleanup'` jako pierwsza instrukcja końcowego `finally`; po `try`: `Write-MissingSteps -InProgress $stepRecord.Open -Except 'cleanup'`, potem `Write-StepResult -Id 'cleanup' -Result (Get-StepPartResult -Id 'cleanup') -Ledger $stepLedger`; popraw opis `Steps (AD-22)` w nagłówku -- okno kroku obejmuje ramę (BUG-01, BUG-02).
- [x] `tools/check-moonlight-host.ps1` -- dodaj `'cleanup'` do `$Steps` przed `'config'`; w `finally`: `Add-StepBegin -Id 'cleanup'`, `$cleanupAt = $problems.Count`, rama, `Save-StepResult -Id 'cleanup' -Since $cleanupAt`; `Write-RunSteps` drukuje `cleanup` między `M12` a `config`; w `-SelfTest` popraw przypadki, które wyliczają kroki, i dodaj przypadek „steps: a problem of the cleanup” (`cleanup` `FAIL`, reszta `PASS`); popraw nagłówek -- BUG-01, BUG-02.
- [x] `tools/check-moonlight-return.ps1` -- to samo co w moonlight-host: `'cleanup'` w `$Steps` przed `'end'`, okno w `finally`, linia w `Write-RunSteps` między `log` a `end`, przypadek self-testu, nagłówek -- ósmy check z tą samą wadą.
- [x] `tools/check-browserhost-e2e.ps1` -- dodaj `'cleanup'` do `$Steps` przed `'isolation'`; `-OnProblem` ramy dopisuje problem także do osobnej listy problemów sprzątania (tekst `$runError` zostaje jak dziś); `Write-SuiteSteps` dostaje ten fakt w nowym parametrze i drukuje `cleanup`: `FAIL`, gdy lista ma pozycję, inaczej `PASS`; po nieudanym preflighcie wynik jak inne kroki; popraw `-SelfTest` (linie fixture z `STEP cleanup PASS`, nowy przypadek z problemem sprzątania) i nagłówek; gdy self-test wymaga zmiany `tools/fixtures/check-browserhost-e2e.fixture.jsonl`, zmień tylko to, co konieczne -- dziewiąty check z tą samą wadą.
- [x] `tools/coverage-map.json` -- dodaj 9 pozycji `<check>#cleanup` (`status: live-only`, `reason` o prawdziwym sprzątaniu procesów i plików użytkownika, `run` taki sam jak w innych pozycjach tego checku), każdą po ostatniej pozycji swojego checku -- BUG-04.
- [x] `tools/check-checks-module.ps1` -- sprawdź przypadki, które czytają zmienione checki stałymi tekstami albo liczbami (`step-part-ids-rule`, `early-exit-step-lines-rule`, `*-could-not-run`, progi `step-seam-copies`); popraw tylko te, które zmiana złamała -- zmiana `$Steps` i nowych wywołań nie może zostawić czerwonego przypadku.
- [x] `_bmad-output/initiative-mediastation-mvp/deferred-work.md` -- zamknij DW-562 i DW-433: `status: done 2026-12-23`, linia `Update 2026-12-23 (auto), Dev backlog-49, ran on ALDER (B760 Pro RS/D4, Windows 11 Home): ...` z dowodem (krok `cleanup` w 9 checkach, reguła `cleanup-frame-in-step`, commit) i odnośnikiem do backlog-49; w DW-433 zapisz też, że lista wpisu nie znała `tracer`, `reconnect`, `moonlight-host`, `moonlight-return` i `e2e` -- BUG-05.
- [x] `_bmad-output/backlog/bug-problem-sprzatania-po-ostatniej-linii-step-daje-krok-fail-w-plan.md` -- zapisz każdą komendę z `## Verification` tak, jak biegła, z kodem wyjścia i commitem; pozycję bramki zapisz jako „gate not run: lead queues it”.

**Acceptance Criteria:**
- BUG-01: WHEN akcja końcowej ramy rzuca albo dodaje problem po ostatnim kroku scenariusza w jednym z 9 checków, the check shall wydrukować `STEP cleanup FAIL` i dokładnie jedną linię `STEP` dla każdego kroku z `$Steps`.
- BUG-02: WHEN bieg jednego z 9 checków nie ma problemu sprzątania, the check shall wydrukować dla każdego kroku scenariusza ten sam wynik i powód co przed zmianą oraz `STEP cleanup PASS`.
- BUG-03: WHEN `tools/check-checks-module.ps1 -NoDesktop` biegnie na drzewie po zmianie, the check shall wydrukować `CASE PASS cleanup-frame-in-step` i `CASE PASS cleanup-frame-in-step-rule` w obu edycjach PowerShella.
- BUG-03: WHEN reguła czyta tekst jednego z 9 checków z `ae2d4244` albo jedną z mutacji, the rule shall podać co najmniej jeden problem z nazwą checku i linią ramy.
- BUG-04: WHEN `tools/test-coverage-map.ps1` biegnie, the test shall nie wydrukować linii `FAIL`, która nazywa krok `cleanup` albo bijekcję kroków jednego z 9 checków.
- BUG-05: WHEN ticket się kończy, the file `deferred-work.md` shall mieć w DW-562 i DW-433 `status: done 2026-12-23` i linię `Update` z dowodem i odnośnikiem do backlog-49.

## Implementation Notes

Dev (próba 2), ran on ALDER (`B760 Pro RS/D4`), 2026-12-23.

Decyzje Ticket Leada po planie (2026-12-23 (auto)):
- Szerszy zakres jest przyjęty: 9 checków, razem z `tools/check-moonlight-return.ps1` i `tools/check-browserhost-e2e.ps1` (oraz fixture e2e, gdy wymaga tego self-test). Powód: BUG-03 żąda zielonej reguły na każdym żywym checku z końcową ramą. Żaden trwający build nie zmienia tych plików.
- Pośredni dowód BUG-01 (reguła AST, przypadki modułu, self-testy) jest przyjęty; żywy bieg to `not-applicable`.
- `run-gates.ps1 -SelfTest` biegnie raz w każdej edycji (`powershell` i `pwsh`).
- Baza różnic to `81880cc1db08e8bb06ae3d25aea2de2bf59442e3`, nie `ae2d4244`. Komenda `git diff --stat` z `## Verification` biegnie względem `81880cc1`. Stare teksty checków do dowodu reguły pochodzą nadal z `ae2d4244`. `baseline_revision` to `fe10742c` (HEAD po scaleniu `master`), żeby przegląd nie objął zmian z `master`.

Implementacja (commit `fd224619`):
- Reguła: funkcje `Test-RunPathNode`, `Get-EndCleanupFrames`, `Get-CleanupFrameProblems` w `tools/check-checks-module.ps1`; przypadki `cleanup-frame-in-step` i `cleanup-frame-in-step-rule`. Mutacje F1 i F3 przenoszą linię, więc `Get-WiringRuleProblems` dostał opcjonalne pole `Also` (druga podmiana na wyniku pierwszej). Ujście kształtu „fakty” to zmienne z bloku `-OnProblem` i lista z `New-StepRecord -Problems`.
- Sześć checków browserhosta: kształt „znak”. Dwa checki Moonlight: kształt „licznik”, z `Save-StepResult` wewnątrz `finally`, po ramie. `check-browserhost-e2e`: kształt „fakty” (parametr `-CleanupProblems` funkcji `Write-SuiteSteps`).
- Mapa: 9 pozycji `<check>#cleanup`, `live-only`, każda po ostatniej pozycji swojego checku.
- Fixture `tools/fixtures/check-browserhost-e2e.fixture.jsonl` bez zmiany: nie ma linii `STEP`, a self-test dostaje fakt sprzątania przez parametr.
- Przypadki czytające zmienione checki stałymi tekstami (`step-part-ids-rule`, `early-exit-step-lines-rule`) i progi `step-seam-copies` nie wymagały zmiany.
- Inne pliki w drzewie nie czytają list kroków tych 9 checków (grep po nazwach w `*.ps1`, `*.psm1`, `*.cs`, `*.json`).

Wynik reguły na tekście 9 checków z `ae2d4244` (`git show`, parsowanie w pamięci): każdy ma 1 końcową ramę i 1 problem `<check>:<linia> the end frame of the cleanup is outside the window of every step`. Linie: `action` 545, `reload` 517, `reconnect` 389, `restart` 644, `tracer` 408, `errors` 573, `e2e` 881, `moonlight-host` 1776, `moonlight-return` 1005. Na drzewie po zmianie: 25 plików z końcową ramą, 0 problemów.

Poprawki z przeglądu (commit `df85b588`):
- Reguła, kształt „znak”: `Write-MissingSteps` między ramą a linią kroku ma `-Except '<id>'`. Nowa mutacja F6 (`check-browserhost-tracer.ps1`).
- Nagłówki: sześć checków browserhosta mówi, że po końcowym `finally` krok `cleanup` ma własny wynik; e2e i dwa checki Moonlight mówią, że krok po `cleanup` może dać FAIL z tej samej wady.

## Plan Change Log

## Review Triage Log

### 2026-12-24 — Review pass
- verdicts: 22 findings — high 0, medium 2, low 16, false 4, maybe-false 0
- findings:
  - `[medium]` `[defer]` (B1) Cichy błąd zamknięcia daje `cleanup PASS` -- `Stop-Profile` odrzuca wynik `Wait-For`, `Stop-Process` ma `SilentlyContinue`; zachowanie sprzed ticketu; DW-NEW-backlog-49-1.
  - `[low]` `[defer]` (B2) Pozostawiona kopia instalacji w `action` i `reload` daje tylko `Note`, więc `PASS` -- ta sama przyczyna co B1, sprzed ticketu; DW-NEW-backlog-49-1.
  - `[low]` `[patch]` (B3) Nagłówek e2e mówi „changes no other step”, a nieusunięty profil lub instalacja daje też `isolation FAIL` -- poprawiony tekst nagłówka w `e2e`; to samo dla `config` (moonlight-host) i `end` (moonlight-return).
  - `[false]` `[reject]` (B4) `cleanup` może mieć FAIL, choć blok sprzątania nie biegł -- intent żąda tego wprost: ścieżka „could not run” daje kroku `cleanup` ten sam wynik i powód co innym krokom.
  - `[low]` `[patch]` (B5) Zdania „A run ends early” w sześciu nagłówkach browserhosta nie znają wyjątku `cleanup` -- dopisany wyjątek w każdym nagłówku.
  - `[false]` `[reject]` (B6) Reguła przyjmuje dowolne okno (znak gdziekolwiek przed ramą, stary licznik) -- każdy z tych kształtów nadal daje FAIL kroku z problemem ramy; intent nie żąda osobnego kroku w tym samym `finally`.
  - `[low]` `[reject]` (B7) Brak mutacji dla kształtu „lista”, `Add-StepFailure` i `Start-StepPart` -- za mocne zawężenie rozpoznania czerwieni przypadek na drzewie; za słabe wymaga przyszłej zmiany reguły; naprawa to nowe mutacje, nie poprawka.
  - `[low]` `[reject]` (B8) Próg 20 przy 25 plikach; `try` w `try` cicho gubi ramę -- próg 20 ustala matryca intentu; żaden check nie ma dziś końcowej ramy w `try` wewnątrz `try`, a naprawa to nowa logika reguły.
  - `[low]` `[reject]` (B9) Brak testu zachowania nowego okablowania w checkach browserhosta -- `finally` nie biegnie bez aplikacji; Ticket Lead przyjął dowód pośredni, a plan nie chce osobnej uprzęży; naprawa to uprzęż.
  - `[low]` `[reject]` (B10) Ta sama zmiana skopiowana do sześciu skryptów -- intent zabrania zmiany zapisu kroków w module (backlog-50).
  - `[low]` `[reject]` (B11) Niezmiennik nie jest w `coverage-map.schema.md` ani w architekturze -- reguła go wymusza i jej komunikat podaje check i linię; architektura jest poza zakresem tego buildu.
  - `[low]` `[reject]` (E1) Zewnętrzny `try` wokół ścieżki biegu cicho pomija ramę -- żaden check nie ma dziś tego kształtu; naprawa to nowa logika reguły (ta sama obserwacja co B8).
  - `[low]` `[reject]` (E2) `Add-StepFailure -Since` po zapisanym wyniku kroku przechodzi przez regułę, a `STEP` zostaje PASS -- żaden check nie ma tego kształtu; naprawa wymaga śledzenia kolejności zapisów.
  - `[low]` `[defer]` (E3) Rzut z `Add-Jsonl` po `M7` daje kod 1 bez kroku FAIL -- prawdziwe, ale sprzed ticketu i poza sprzątaniem.
  - `[low]` `[reject]` (E4) Reguła pomija ramę w funkcji, np. `Invoke-ReleaseCheck` w `check-release-package.ps1` -- jedyna akcja tej ramy usuwa katalog tymczasowy z `SilentlyContinue`, więc problem jest mało prawdopodobny; naprawa to śledzenie funkcji i nowy krok.
  - `[medium]` `[patch]` (V1) Żaden test nie łapie zgubionego `-Except 'cleanup'` (bieg czysty drukuje wtedy `cleanup FAIL` i rzuca na drugiej linii) -- reguła żąda `-Except '<id>'` w kształcie „znak”; nowa mutacja F6 (tracer).
  - `[false]` `[reject]` (I1) Zmienionych jest 9 checków, a ticket wymienia 7 -- BUG-03 żąda zielonej reguły na każdym żywym checku z końcową ramą; Ticket Lead przyjął zakres.
  - `[low]` `[reject]` (I2) Ramy `check-release-package.ps1` w funkcji nie obejmuje reguła -- jak E4.
  - `[low]` `[reject]` (I3) Oczekiwanie intentu dotyczy zachowania, a testy sprawdzają strukturę -- jak B9.
  - `[low]` `[reject]` (I4) Reguła nie sprawdza, czy ujście problemu ramy to lista, którą liczy krok -- w dzisiejszych checkach jest to ta sama lista; naprawa to nowa analiza przepływu.
  - `[low]` `[patch]` (I5) Nagłówek e2e „changes no other step” -- jak B3, ten sam patch.
  - `[false]` `[reject]` (I6) Próg 20 jest niższy niż 25 znalezionych plików -- próg 20 ustala matryca intentu (BUG-03).

## Design Notes

**Krok `cleanup`, nie linie po ramie.** Ticket zaleca krok `cleanup`. Ten kształt nie zmienia wyniku żadnego kroku scenariusza (BUG-02) i ma dwa wzory w drzewie. Nazwa jest ta sama w 9 checkach. Powtórzenie 4 linii w sześciu checkach browserhosta zostaje: wspólny zapis kroków w module należy do backlog-50.

**Kolejność w `$Steps`:** `cleanup` stoi tam, gdzie biegnie: na końcu w checkach browserhosta, przed `config` (moonlight-host), przed `end` (moonlight-return), przed `isolation` (e2e). Self-testy porównują linie w kolejności `$Steps`.

**Reguła `cleanup-frame-in-step`.** Końcowa rama to wywołanie `Invoke-RunCleanup` poza każdą funkcją i poza blokiem `if ($SelfTest)`, w `finally` instrukcji `try`, nad którą nie ma innej instrukcji `try`. „Po ramie” i „przed ramą” znaczy: poza funkcjami, według pozycji w tekście. Ujście ramy to zmienne z bloku `-OnProblem` tej ramy (bez parametru bloku, np. `$Message`) oraz zmienna z `New-StepRecord -Problems`. Rama jest w oknie kroku, gdy zachodzi co najmniej jeden kształt:
- **licznik:** po ramie jest `Save-StepResult` albo `Add-StepFailure` z `-Since $v`, a ostatnie przypisanie `$v` przed tym wywołaniem stoi przed ramą;
- **lista:** po ramie jest `Save-StepResult -Found $f`, a `$f` jest w bloku `-OnProblem` ramy;
- **znak:** po ramie jest `Get-StepPartResult -Id '<id>'`, a `Add-StepBegin` albo `Start-StepPart` z tym id stoi przed ramą;
- **fakty:** po ramie jest wywołanie funkcji tego skryptu, której ciało woła `Write-StepResult`, z argumentem, który czyta zmienną ujścia.

Inaczej problem: `<check>:<linia ramy> the end frame of the cleanup is outside the window of every step`. Stary kształt jest czerwony z tych powodów: sześć checków browserhosta nie ma po ramie żadnego z czterech kształtów; `moonlight-host` i `moonlight-return` biorą `$configAt` i `$endAt` po ramie; `e2e` nie podaje ujścia (`$runError`) do `Write-SuiteSteps`. Po zmianie: sześć checków browserhosta to „znak”, dwa checki Moonlight to „licznik”, `e2e` to „fakty”.

**Mutacje przypadku `-rule`** (każda czerwona; teksty zbuduj z części, jak w `step-seam-copies-rule`):
1. reload: `Add-StepBegin -Id 'cleanup'` przeniesione za ramę;
2. reload: linia `Write-StepResult -Id 'cleanup' ...` usunięta;
3. moonlight-host: `$cleanupAt = $problems.Count` przeniesione za ramę;
4. moonlight-host: `Save-StepResult -Id 'cleanup' -Since $cleanupAt` bez `-Since $cleanupAt`;
5. e2e: wywołanie `Write-SuiteSteps` bez nowego parametru.

Tekst kontrolny (0 problemów): rama w funkcji i rama w wewnętrznym `try` (jak krok `E` w errors) bez własnego okna.

**Dowód BUG-01 bez żywego biegu.** Sześć checków browserhosta nie ma ścieżki, która dochodzi do `finally` bez aplikacji. Dowód składa się z trzech części: reguła AST na każdym checku (kształt jest na miejscu); przypadki modułu, które już są (`run-cleanup-*`, zapis problemu ramy do listy rekordu); self-testy `Write-RunSteps` i `Write-SuiteSteps` z nowym przypadkiem `cleanup FAIL` w trzech checkach, które drukują linie z faktów. Nie buduj osobnej uprzęży, która uruchamia `finally` prawdziwego checku.

## Verification

Maszyna: zapisz wynik komendy identyfikacji z `AGENTS.md` („Current machine”). Plan powstał na ALDER.

**Commands:**
- `npm run contracts` w `web/` -- expected: kod 0 (warunek self-testów; `npm ci` jest już zrobione).
- `dotnet build MediaStation.slnx` -- expected: kod 0, 0 błędów.
- `pwsh -NoProfile -File tools/check-checks-module.ps1 -NoDesktop` na regule przed zmianą checków -- expected: `CASE FAIL cleanup-frame-in-step` z nazwami 9 checków (dowód „czerwone na starej logice”; zapisz wynik raz).
- `pwsh -NoProfile -File tools/run-all-check-selftests.ps1` -- expected: kod 0, brak linii `CASE FAIL`.
- `pwsh -NoProfile -File tools/check-checks-module.ps1 -NoDesktop` -- expected: kod 0, `CASE PASS cleanup-frame-in-step`, `CASE PASS cleanup-frame-in-step-rule`, `All module cases passed.`
- `powershell -NoProfile -ExecutionPolicy Bypass -File tools/check-checks-module.ps1 -NoDesktop` -- expected: to samo w Windows PowerShell 5.1.
- `pwsh -NoProfile -File tools/test-coverage-map.ps1` -- expected: brak linii `FAIL` z `#cleanup` i z bijekcją kroków 9 checków. Linie `no inventory for runner` są oczekiwane bez `-InventoryDir`; pełną zieleń testu mapy daje bramka.
- `pwsh -NoProfile -File tools/test-coverage-map.ps1 -SelfTest` -- expected: kod 0.
- `pwsh -NoProfile -File tools/run-gates.ps1 -SelfTest` -- expected: kod 0 (ticket zmienia `tools/check-checks-module.ps1`, krok, który bramka woła).
- `dotnet test MediaStation.slnx --filter "Category!=Desktop"` -- expected: 0 nieudanych, 0 pominiętych; cały wynik do `C:\Users\fpiec\AppData\Local\Temp\mediastation-briefs\backlog-49-dev-test-<k>.log`.
- `git diff --stat ae2d42449fd5bcfafc2015e4c5095dfc9fce0ff6` -- expected: tylko pliki z `## Tasks & Acceptance`; w plikach CRLF zmienione tylko linie zmiany.
- `pwsh -NoProfile -File tools/run-gates.ps1 -Ref <ref>` -- gate not run: lead queues it.

**Wyniki (dev próba 2, ran on ALDER, `B760 Pro RS/D4`, 2026-12-23/24, commit `fd224619`):**
- `npm run contracts` w `web/` -- kod 0.
- `dotnet build MediaStation.slnx` -- kod 0, 0 błędów, 11 ostrzeżeń.
- Czerwone na starej logice: `pwsh -NoProfile -File <kopia>/tools/check-checks-module.ps1 -NoDesktop` na kopii `tools/` w `%TEMP%`, w której 9 checków ma tekst z `ae2d4244` -- kod 1; `CASE FAIL cleanup-frame-in-step` z nazwami 9 checków; `CASE FAIL cleanup-frame-in-step-rule`. Trzecia czerwień, `check-browser-arguments-match-source`, pochodzi z braku `src/` w kopii. Kopia zamiast kolejności „reguła przed checkami”, bo bramka Backlog Leada trzymała mutex w czasie edycji.
- `pwsh -NoProfile -File tools/run-all-check-selftests.ps1` -- kod 0; `SELFTESTS PASS: 27 checks x 2 editions + node --test (9 files), 2136.2 s (0 failed runs)`; 0 linii `CASE FAIL` i `CASE SKIP`.
- `pwsh -NoProfile -File tools/check-checks-module.ps1 -NoDesktop` -- kod 0, 125 s; `CASE PASS cleanup-frame-in-step`, `CASE PASS cleanup-frame-in-step-rule`, `All module cases passed.`
- `powershell -NoProfile -ExecutionPolicy Bypass -File tools/check-checks-module.ps1 -NoDesktop` -- kod 0, 167 s; te same trzy linie.
- `pwsh -NoProfile -File tools/test-coverage-map.ps1` -- kod 1, 58 linii `FAIL`, wszystkie `no inventory for runner` (oczekiwane bez `-InventoryDir`); żadnej linii o `#cleanup` ani o bijekcji kroków; `MAP covered=33 live-only=263 gap=0`.
- `pwsh -NoProfile -File tools/test-coverage-map.ps1 -SelfTest` -- kod 0, 28 s.
- `powershell -NoProfile -ExecutionPolicy Bypass -File tools/run-gates.ps1 -SelfTest` -- kod 0, 389 s, `SELFTEST PASS (55 cases)`.
- `pwsh -NoProfile -File tools/run-gates.ps1 -SelfTest` -- kod 0, 428 s, `SELFTEST PASS (55 cases)`.
- `dotnet test MediaStation.slnx --filter "Category!=Desktop"` -- kod 0; 6441 razem, 6441 udanych, 0 nieudanych, 0 pominiętych. Log: `C:\Users\fpiec\AppData\Local\Temp\mediastation-briefs\backlog-49-dev-2-test-1.log`. Czerwonych testów: brak.
- `git diff --stat 81880cc1db08e8bb06ae3d25aea2de2bf59442e3` -- kod 0; tylko pliki z `## Tasks & Acceptance` (13 plików razem z planem i `deferred-work.md`).
- `pwsh -NoProfile -File tools/run-gates.ps1 -Ref <ref>` -- gate not run: lead queues it.
- Żywe punkty: `not-applicable`, powód `live checks off`.

**Wyniki po poprawkach z przeglądu (ran on ALDER, `B760 Pro RS/D4`, 2026-12-24, commit `df85b588`; te biegi są wiążące):**
- `npm run contracts` w `web/` -- kod 0.
- `dotnet build MediaStation.slnx` -- kod 0, 0 błędów, 11 ostrzeżeń.
- `pwsh -NoProfile -File tools/run-all-check-selftests.ps1` -- kod 0; `SELFTESTS PASS: 27 checks x 2 editions + node --test (9 files), 1148.4 s (0 failed runs)`; 0 linii `CASE FAIL` i `CASE SKIP`.
- `pwsh -NoProfile -File tools/check-checks-module.ps1 -NoDesktop` -- kod 0, 101 s; `CASE PASS cleanup-frame-in-step`, `CASE PASS cleanup-frame-in-step-rule`, `All module cases passed.`
- `powershell -NoProfile -ExecutionPolicy Bypass -File tools/check-checks-module.ps1 -NoDesktop` -- kod 0, 134 s; te same trzy linie.
- `pwsh -NoProfile -File tools/test-coverage-map.ps1` -- kod 1, 58 linii `FAIL`, wszystkie `no inventory for runner` (oczekiwane bez `-InventoryDir`); `MAP covered=33 live-only=263 gap=0`.
- `pwsh -NoProfile -File tools/test-coverage-map.ps1 -SelfTest` -- kod 0, 26 s.
- `powershell -NoProfile -ExecutionPolicy Bypass -File tools/run-gates.ps1 -SelfTest` -- kod 0, 274 s, `SELFTEST PASS (55 cases)`.
- `pwsh -NoProfile -File tools/run-gates.ps1 -SelfTest` -- kod 0, 318 s, `SELFTEST PASS (55 cases)`.
- `dotnet test MediaStation.slnx --filter "Category!=Desktop"` -- kod 0, 136 s; 6441 razem, 6441 udanych, 0 nieudanych, 0 pominiętych. Log: `C:\Users\fpiec\AppData\Local\Temp\mediastation-briefs\backlog-49-dev-2-test-2.log`. Czerwonych testów: brak.
- `git diff --stat 81880cc1db08e8bb06ae3d25aea2de2bf59442e3` -- kod 0; 13 plików, tylko pliki z `## Tasks & Acceptance`.
- `pwsh -NoProfile -File tools/run-gates.ps1 -Ref <ref>` -- gate not run: lead queues it.

**Live (not-applicable: live checks off):**
- `pwsh -NoProfile -File tools/live-run.ps1` z każdym z 9 checków: pełny bieg drukuje `STEP cleanup PASS` i te same wyniki kroków scenariusza co przed zmianą (BUG-02).
- Ręcznie, `-Manual`: `tools/check-browserhost-reload.ps1 -Manual` z plikiem `apps.json.restore-bak`, którego `Move-Item` nie może przenieść (np. `apps.json` otwarty z blokadą): `STEP cleanup FAIL`, pozostałe kroki `PASS`, kod 1 (BUG-01).

## Auto Run Result

Status: built

Etap dev (próba 2), ran on ALDER (`B760 Pro RS/D4`), 2026-12-23/24.

**Zmiana.** Dziewięć żywych checków ma krok `cleanup`. Okno kroku obejmuje końcową ramę, więc problem sprzątania daje `STEP cleanup FAIL`. Reguła `cleanup-frame-in-step` pilnuje tego na każdym checku z końcową ramą. DW-562 i DW-433 są zamknięte.

**Pliki.**
- `tools/check-browserhost-action.ps1`, `-reload`, `-reconnect`, `-restart`, `-tracer`, `-errors` -- krok `cleanup` (kształt „znak”).
- `tools/check-moonlight-host.ps1`, `tools/check-moonlight-return.ps1` -- krok `cleanup` (kształt „licznik”) i przypadki self-testu.
- `tools/check-browserhost-e2e.ps1` -- krok `cleanup` z listy problemów ramy i przypadki self-testu.
- `tools/check-checks-module.ps1` -- reguła `cleanup-frame-in-step` i jej mutacje F1-F6.
- `tools/coverage-map.json` -- 9 pozycji `<check>#cleanup`.
- `_bmad-output/initiative-mediastation-mvp/deferred-work.md` -- DW-562 i DW-433 zamknięte, nowy DW-NEW-backlog-49-1.

**Commity.** `fd224619` (kod), `92814239` (weryfikacja i DW), `c2f901e4` (triage), `df85b588` (poprawki z przeglądu) i commit tego planu.

**Przegląd (thorough, 4 soczewki).** 22 znaleziska: high 0, medium 2, low 16, false 4.
- Poprawione: V1 (medium), B3 z I5 (low), B5 (low).
- Odłożone: B1 z B2 (medium, DW-NEW-backlog-49-1), E3 (low, tylko pole `deferred`).
- Odrzucone:
  - B4 (false): intent żąda, by ścieżka „could not run” drukowała `cleanup` jak inne kroki.
  - B6 (false): każdy przyjęty kształt nadal daje FAIL kroku.
  - B7 (low): naprawa to nowe mutacje; zbyt mocne zawężenie reguły czerwieni drzewo.
  - B8 (low): próg 20 pochodzi z intentu; dziś żaden check nie ma ramy w `try` wewnątrz `try`.
  - B9, I3 (low): test zachowania wymaga osobnej uprzęży; Ticket Lead przyjął dowód pośredni.
  - B10 (low): wspólny zapis kroków należy do backlog-50.
  - B11 (low): reguła sama wymusza niezmiennik; architektura jest poza zakresem.
  - E1 (low): dziś żaden check nie ma tego kształtu.
  - E2 (low): dziś żaden check nie ma tego kształtu; naprawa wymaga śledzenia kolejności zapisów.
  - E4, I2 (low): jedyna akcja ramy w `check-release-package.ps1` usuwa katalog tymczasowy; naprawa to śledzenie funkcji.
  - I1 (false): zakres 9 checków wynika z BUG-03 i jest przyjęty.
  - I4 (low): w dzisiejszych checkach ujście ramy i licznik kroku to ta sama lista.
  - I6 (false): próg 20 pochodzi z intentu.

**Ponowny przegląd.** `followup_review_recommended: false` (poprawione: medium 1, low 2).

**Weryfikacja.** Komendy i kody wyjścia są w `## Verification`. Po poprawkach wszystkie są zielone na `df85b588`; test mapy kończy się kodem 1 tylko z braku inwentarza. Pełna bramka: gate not run: lead queues it. Żywe punkty: `not-applicable`, powód `live checks off`.

**Ryzyka.**
- Żaden check nie biegł na żywo, więc BUG-01 ma dowód pośredni (reguła AST, przypadki modułu, self-testy).
- Cichy błąd zamknięcia nadal daje `cleanup PASS` (DW-NEW-backlog-49-1).
- `master` doszedł do `67ac4e72` po scaleniu w `fe10742c`; merge i pełna bramka należą do Leada.
