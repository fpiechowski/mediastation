---
title: 'Krótszy self-test skryptu biegu: co najmniej 200 s mniej czasu bramki'
type: refactor
ticket: '45'
created: '2026-12-23'
status: built
baseline_revision: '21a39e51e2aa9ff3730a496aac93ebfbc7893e89'
route: full
route_source: pinned
risk: medium
review: thorough
review_source: pinned
lenses_ran: [blind-hunter, edge-case-hunter, verification-gap, intent-alignment]
review_loop_iteration: 0
followup_review_recommended: false
context:
  - _bmad-output/initiative-mediastation-mvp/deferred-work.md
warnings: []
deferred:
  - summary: >-
      DW-552: skrócone limity i trzymania w self-teście `tools/live-run.ps1` mają mały margines pod obciążeniem bramki (unverified).
    evidence: |-
      Trzy lensy przeglądu wskazały mniejszy margines niż przed ticketem (limit 15 s i 9 s, trzymania 8 s i 6 s). Bieg `-SelfTest` na ALDER przeszedł 3 razy w każdej edycji, ale bramka z kilkoma ticketami naraz nie była mierzona. Rozstrzygnięcie: kolejne bramki z `live-run [5.1]` i `[7]`; przy pierwszym `CASE FAIL` jednego z tych przypadków podnieść limit do 0.15 min i trzymania o 2-4 s.
    location: >-
      tools/live-run.ps1 (start-call-limit-names-the-limit-in-evidence, process-runner-call-limit, gate-mutex-wait-then-taken, gate-mutex-user-returned-during-wait, gate-mutex-abandoned-while-waiting, gate-mutex-input-during-wait-stops-l5)
    severity: medium (unverified)
---

<intent-contract>

## Intent

**Traces:** REQ-01, REQ-02, REQ-03, REQ-04, REQ-05, REQ-06 (DW-525)

**Problem:** Self-test `tools/live-run.ps1 -SelfTest` trwa ok. 310 s w każdej edycji PowerShell i każdy ticket płaci ten czas w bramce (kroki `live-run [5.1]` i `[7]`). Główne koszty to 26 procesów potomnych `-SelfTest -BreakRule <reguła>`, dwa z nich po 33 s (sen 20 s fałszywego checku i 8 s `Test-ProcessGone`), oraz prawdziwe trzymania mutexu po 6-8 s w osobnych procesach.

**Approach:** Zmieniamy tylko self-test i jego szwy: mutacje reguł biegną w tym samym procesie (tylko grupa przypadków danej reguły), poza `gate-mutex-release`, która zostawia trzymany mutex i zostaje w procesie potomnym; fałszywy check śpi krócej, limity wywołań są krótsze, a trzymania mutexu krótsze i w wątku, poza `pipeline-gate-mutex-held`. Liczba i nazwy przypadków zostają.

## Boundaries & Constraints

**Always:**
- Reguły skryptu biegu i ich wyniki zostają bez zmiany: `tools/live-run/*.ps1` (`plan.ps1`, `report.ps1`, `idle.ps1`, `lock.ps1`, `mutex.ps1`, `start.ps1`, `l5.ps1`) bez zmiany; zmiana jest tylko w kodzie self-testu w `tools/live-run.ps1` (sekcja `# --- -SelfTest ---` i dalej) i w jego pomocy.
- Liczba linii `CASE` w każdej edycji po zmianie ≥ liczba przed zmianą (241 w pwsh 7 i 241 w 5.1 na bazie); każda nazwa przypadku `break-rule-<reguła>-is-red` (26 nazw) zostaje.
- Każda z 26 mutacji `-BreakRule` daje `CASE FAIL` przypadku, który ją łapie (mapa `$expected` w `Invoke-BreakRuleCases`, `tools/live-run.ps1:4108-4115`), jak przed ticketem.
- `pipeline-gate-mutex-held` (`tools/live-run.ps1:1183-1215`): mutex trzyma drugi proces (`Start-LiveRunMutexHolder`), a dziecko `-TestPipeline` czeka na niego, jak przed ticketem.
- Ścieżka CLI `-SelfTest -BreakRule <reguła>` zostaje sprawdzona przez co najmniej jeden proces potomny (`gate-mutex-release`).
- Żaden przypadek nie dostaje `CASE SKIP`: każdy `CASE SKIP` w self-teście to `FAIL` kroku `selftests` bramki.
- Na ALDER: tylko `-SelfTest`; żaden żywy check, żaden `tools/live-run.ps1` bez `-SelfTest`, żaden test `Category=Desktop`.

**Never:**
- Nie zmieniać `tools/run-gates.ps1` (limity kroków, tabela kroków) ani `tools/run-all-check-selftests.ps1`; nie zmieniać tekstu AD-20, `AGENTS.md`, `fp-lead-core`, `_bmad/custom`, przełącznika `live_run`.
- Nie ruszać plików backlog-47 (`tools/MediaStation.Checks.psm1`, `tools/check-*.ps1`, `tools/check-checks-module.ps1`); `Write-CaseResult` zostaje bez zmiany.
- Nie usuwać przypadków `break-rule-*` z jednej edycji (szew „BreakRule w jednej edycji” odrzucony, Design Notes D4).
- Nie uruchamiać pełnej bramki `tools/run-gates.ps1 -Ref ...` w tym buildzie: bramkę kolejkuje Backlog Lead.
- Ticket 7.7 (epic-nocna-sonda-dryfu) też zmienia `tools/live-run*`: nie robić zmian poza self-testem, żeby scalenie z `master` było małe.

## I/O & Edge-Case Matrix

| ID | Scenario | Input / State | Expected Output / Behavior | Error Handling |
|----|----------|--------------|---------------------------|----------------|
| REQ-01 | czas self-testu | `-SelfTest` w pwsh 7 i w 5.1 przed i po zmianie, ALDER, te same warunki | suma obu edycji spada o ≥ 271 s (baza bramki 625,0 s → ≤ 354,6 s); w bramce Backlog Leada `live-run [5.1]` + `[7]` ≤ 354,6 s; plan podaje czas każdej edycji przed i po | spadek mniejszy: dev nie kończy, sprawdza najwolniejsze przypadki |
| REQ-02 | liczba przypadków | linie `CASE` w każdej edycji | ≥ 241 w pwsh 7 i ≥ 241 w 5.1; lista usuniętych/połączonych pusta | mniej linii: `CASE` brak = błąd zmiany |
| REQ-03 | mutacja w procesie | `$script:LiveRunBrokenRule` i `$script:BreakRule` = reguła, uruchomiona tylko grupa reguły w trybie przechwytu | `CASE PASS break-rule-<reguła>-is-red` tylko gdy przechwycony przypadek reguły ma wynik FAIL; po regule obie zmienne wracają do `''` | wyjątek grupy = przypadek reguły bez FAIL → `CASE FAIL break-rule-<reguła>-is-red` ze szczegółem wyjątku |
| REQ-03 | mutacja w procesie potomnym | `gate-mutex-release`: dziecko `-SelfTest -BreakRule gate-mutex-release` | exit 1 i `CASE FAIL gate-mutex-released-after-exception` → `CASE PASS break-rule-gate-mutex-release-is-red` | inny exit albo brak linii → `CASE FAIL` z ostatnimi liniami |
| REQ-03 | harness nie daje fałszywej zieleni | tymczasowe wyłączenie gałęzi `no-reason` w `plan.ps1:191` (bez commitu) | `CASE FAIL break-rule-no-reason-is-red`, exit 1 | zmiana wraca przez `git checkout -- tools/live-run/plan.ps1` |
| REQ-03 | `call-limit`, `input-stop` | krótki sen fałszywego checku (`LIVE_RUN_FAKE_SLEEP_S`) | bez mutacji: zatrzymanie przed końcem checku (brak pliku końca); z mutacją: check kończy sam (plik końca jest) → przypadek FAIL | grandchild zostaje zabity w `Test-ProcessGone` |
| REQ-04 | drugi proces | `pipeline-gate-mutex-held` | trzymacz to proces potomny (`Start-LiveRunMutexHolder`), dziecko `-TestPipeline` pisze `waiting for <name>` i daje `could-not-run busy` | jak przed ticketem |
| REQ-04 | trzymacz w wątku | przypadki `gate-mutex-*` w `Invoke-GateMutexCases` i `gate-mutex-wait-in-slices` | mutex trzyma wątek tego procesu; sygnał, czas trzymania, oddanie albo porzucenie jak przed ticketem | wątek, który nie wziął mutexu w 30 s → problem przypadku `the holder did not take the mutex` |
| REQ-05, REQ-06 | koniec ticketu | bramka Backlog Leada | plan i DW-525 podają nowe czasy | bramka nie biegnie w tym buildzie |

</intent-contract>

## Code Map

- `tools/live-run.ps1:154-184` -- `param`, `$script:LiveRunBrokenRule = $BreakRule` (`:184`). `$BreakRule` to zmienna skryptu: `Test-GateMutexCaseWanted` (`:2379-2386`), `Test-StartCaseWanted` (`:3116-3129`), `Invoke-GateMutexCases` (`:2392`), `Invoke-StartCases` (`:3351`, `:3458`, `:3466`, `:3881`) i `Invoke-L5Cases` (`:2835`) czytają ją przez zakres skryptu.
- `tools/live-run.ps1:81-84`, `:109-117` -- pomoc `-SelfTest` i `-BreakRule`: zdanie „runs itself as a child with -BreakRule” trzeba zmienić (w procesie, poza `gate-mutex-release`).
- `tools/live-run.ps1:478-483` -- `Add-LiveRunCase`: jedyne miejsce, które drukuje `CASE` (`Write-CaseResult` z `-Ledger`). Tu tryb przechwytu.
- `tools/live-run.ps1:518-528` -- `Invoke-LiveRunChild` (reuse dla `gate-mutex-release`).
- `tools/live-run.ps1:1629-1636` -- `Add-IdleCase` (wyjątek ciała to problem przypadku).
- Grupy reguł (mapa reguła → grupa, sprawdzona w drzewie): `Invoke-RuleCases` `:536` (no-reason, worst-of-list, not-selected, excluded, verdict, verdict-excluded, retention, report, call-limit-evidence); `Invoke-IdleRuleCases` `:1715` (injected, between-threshold, idle-before-first, idle-between); `Invoke-LockSeamCases` `:2096` (lock-owner-env, lock-release; przywraca `MS_FOREGROUND_LOCK_OWNER` w `finally`, `:2102`, `:2325`); `Invoke-L5Cases` `:2800` (no-test, no-map-item, theory-row); `Invoke-GateMutexCases` `:2388` (gate-mutex; gate-mutex-release zostaje w dziecku); `Invoke-StartCases` `:3348` (live-run-key, worktree-check, build-stop, prepare-failed, call-limit, input-stop).
- `tools/live-run.ps1:2339-2362` -- `Start-LiveRunMutexHolder`/`Stop-LiveRunMutexHolder` (proces): zostają dla `pipeline-gate-mutex-held` (`:1190`). `Get-LiveRunMutexProbe` `:2364` (proces sondy) bez zmiany.
- `tools/live-run.ps1:2432-2731` -- trzymania: `:2466` 60 s (zatrzymany w `finally`, bez kosztu), `:2506` 8 s, `:2532` 8 s, `:2561` 1 s bez oddania, `:2629` 60 s, `:2650` 6 s bez oddania, `:2690` 60 s z `waitMinutes = 0.1`, `:2717` 8 s. Asercje zależne od czasu: `:2515` (`waitedS -lt 1`), `:2702` (`thresholdS -lt 4`), `:2727` (`thresholdS -lt 5`).
- `tools/live-run.ps1:3306-3331` -- `Write-StartScript -Kind slow`: grandchild 60 s, `STEP 1 PASS`, plik `LIVE_RUN_FAKE_MARKER`, `Start-Sleep -Seconds 20` (`:3317`).
- `tools/live-run.ps1:3333-3346` -- `Test-ProcessGone`: czeka 5 s na plik pid i 8 s na koniec procesu (`:3341`).
- `tools/live-run.ps1:3758-3796` -- `start-call-limit-names-the-limit-in-evidence` (limit 0.25 min, tekst `time limit of 0.25 min` w `:3791`), `:3801-3825` `process-runner-call-limit` (limit 0.15 min, tekst `0.15 min` w `:3819`, próg `-gt 25` w `:3822`), `:3829-3879` `process-runner-input-stop` (próg `-gt 19` w `:3876`), `:3883-3909` `gate-mutex-wait-in-slices` (trzymacze 60 s i 3 s).
- `tools/live-run.ps1:4106-4121` -- `Invoke-BreakRuleCases` (mapa `$expected`, pętla dzieci); `:4123-4147` `Invoke-LiveRunSelfTest`.
- `tools/live-run.ps1:1605-1627` -- `Get-Win32HookLayoutType`: wzór `Add-Type` raz na proces (typ `-as [type]`), do typu trzymacza w wątku.
- `tools/live-run/mutex.ps1:18-19`, `:125-130` -- `$script:LiveRunLeakedMutexes` (tylko do odczytu: powód, dla którego `gate-mutex-release` zostaje w dziecku).
- `tools/MediaStation.Checks.psm1` `Write-CaseResult` -- tylko do odczytu (plik backlog-47): `-Ledger` rzuca przy drugiej linii tej samej nazwy, więc tryb przechwytu nie woła go wcale.
- `_bmad-output/initiative-mediastation-mvp/deferred-work.md:5608` -- DW-525 (`status: open`).

## Tasks & Acceptance

**Execution:**
- [x] pomiar przed -- `dotnet build MediaStation.slnx`, potem `backlog-45-plan-measure.ps1 -Tag before2` na kodzie bazy, przed pierwszą edycją -- ten sam stan i obciążenie co pomiar „po” (REQ-01).
- [x] `tools/live-run.ps1` -- `Add-LiveRunCase`: tryb przechwytu. Gdy `$script:BreakRuleCapture` nie jest `$null` (lista), dopisać `{ Name; Ok; Detail }` i nie drukować, nie liczyć `caseCount`/`caseFailed`, nie dotykać ledgera. Inicjalizacja `$script:BreakRuleCapture = $null` w `Invoke-LiveRunSelfTest` -- jedno miejsce wydruku zostaje.
- [x] `tools/live-run.ps1` -- `Invoke-BreakRuleCases`: mapa reguła → grupa (Code Map). Dla każdej reguły w procesie: zapisać `$script:LiveRunBrokenRule` i `$script:BreakRule`, ustawić obie na regułę i pustą listę przechwytu, wywołać funkcję grupy (`Invoke-RuleCases`, `Invoke-IdleRuleCases`, `Invoke-LockSeamCases`, `Invoke-L5Cases`, `Invoke-GateMutexCases`, `Invoke-StartCases`) w `try`, w `finally` przywrócić obie zmienne i `$script:BreakRuleCapture = $null`. `Add-LiveRunCase "break-rule-<reguła>-is-red"` z Ok = przechwycony przypadek z `$expected[$rule]` istnieje i ma Ok `$false`; szczegół: wynik przypadku, liczba przechwyconych FAIL, wyjątek grupy. `gate-mutex-release`: dalej `Invoke-LiveRunChild -Arguments @('-SelfTest','-BreakRule','gate-mutex-release')` i obecny test (exit 1 i `CASE FAIL`). Kolejność przypadków zostaje kolejnością `$expected`.
- [x] `tools/live-run.ps1` -- `Write-StartScript -Kind slow`: sen z `LIVE_RUN_FAKE_SLEEP_S` (domyślnie 20, gdy zmienna jest pusta); po śnie zapis pliku `LIVE_RUN_FAKE_END` (gdy zmienna jest ustawiona). `Test-ProcessGone`: czekanie na koniec procesu 8 s → 3 s.
- [x] `tools/live-run.ps1` -- `process-runner-call-limit`: sen 6 s, limit 0.05 min (3 s); dowód zatrzymania przed końcem = brak pliku końca (w miejsce progu `-gt 25` z `:3822`), tekst `0.05 min` w `:3819` i w tekście problemu `:3822`. `process-runner-input-stop`: sen 6 s; dowód = brak pliku końca (w miejsce progu `-gt 19` z `:3876`). `start-call-limit-names-the-limit-in-evidence`: limit 0.1 min (6 s), sen 10 s, tekst `0.1 min` w `:3791`. Każda zmienna środowiska ustawiona w przypadku wraca w `finally` (wzór `:3768`, `:3779`).
- [x] `tools/live-run.ps1` -- trzymacz w wątku: typ C# (`Add-Type` raz na proces, wzór `Get-Win32HookLayoutType`), np. `MediaStationLiveRunSelfTest.MutexHolder` z `Start(name, holdMs, release)`: wątek tła bierze mutex, ustawia `ManualResetEvent`, trzyma `holdMs`, potem oddaje (`release`) albo kończy bez oddania (porzucony); `Stop()` kończy trzymanie wcześniej. Funkcje `Start-LiveRunThreadMutexHolder`/`Stop-LiveRunThreadMutexHolder` o tym samym kształcie co procesowe (`Signaled`, czekanie na sygnał do 30 s; `Stop` nigdy nie rzuca). Użyć we wszystkich trzymaczach `Invoke-GateMutexCases` i `gate-mutex-wait-in-slices`; `pipeline-gate-mutex-held` dalej `Start-LiveRunMutexHolder` (proces). Komentarz przy `pipeline-gate-mutex-held`: drugi proces z Done when 6 epiki, nie zmieniać na wątek.
- [x] `tools/live-run.ps1` -- krótsze trzymania (Design Notes D3): `:2506`, `:2532` 8 s → 3 s; `:2717` 8 s → 4 s i próg `:2727` `thresholdS -lt 5` → `-lt 3`; `:2650` 6 s → 3 s; `:2561` 1 s bez zmiany; `:2690` `waitMinutes = 0.1` bez zmiany (próg `:2702` związany z oknem wejścia 2 s); `:3898` 3 s → 2 s. Komentarz `:2505` z nowym czasem.
- [x] `tools/live-run.ps1` -- pomoc (`:81-84`, `:109-117`): mutacje biegną w procesie na grupie reguły, `gate-mutex-release` w procesie potomnym; `-BreakRule` z wiersza poleceń dalej działa.
- [x] `tools/live-run.ps1` -- test harnessu (bez commitu): tymczasowo usunąć warunek `no-reason` w `tools/live-run/plan.ps1:191`, jeden bieg `pwsh -SelfTest`: `CASE FAIL break-rule-no-reason-is-red`, exit 1; potem `git checkout -- tools/live-run/plan.ps1` i `git diff --stat` pusty dla `tools/live-run`.
- [x] `_bmad-output/initiative-mediastation-mvp/deferred-work.md` -- DW-525: `status: done`, linia `Update 2026-12-23 (auto)` z odnośnikiem do backlog-45 (plik ticketu i plan), czasami `-SelfTest` przed i po w obu edycjach (ALDER) i zdaniem, że czasy kroków bramki dopisze Backlog Lead przy scaleniu. Numer DW-525 zostaje.
- [x] plan -- `## Verification`: komendy, kody wyjścia, SHA; czasy przed/po; liczby `CASE`; `gate not run: lead queues it`.

**Acceptance Criteria:**
- REQ-01: WHEN `tools/live-run.ps1 -SelfTest` biegnie po zmianie w pwsh 7 i w Windows PowerShell 5.1 na ALDER, the self-test shall dać `SELFTEST PASS` w obu edycjach, a suma czasów obu biegów shall być o ≥ 271 s mniejsza niż pomiar przed zmianą w tych samych warunkach; plan podaje czas każdej edycji przed i po.
- REQ-01: WHEN bramka Backlog Leada skończy się, the sum of `live-run [5.1]` and `live-run [7]` shall być ≤ 354,6 s.
- REQ-02: WHEN plan liczy linie `CASE` biegu po zmianie, the count shall być ≥ 241 w każdej edycji, a 26 nazw `break-rule-*-is-red` shall być w wyjściu każdej edycji.
- REQ-03: WHEN self-test biegnie po zmianie, the output shall mieć `CASE PASS break-rule-<reguła>-is-red` dla każdej z 26 reguł; WHEN gałąź mutacji `no-reason` jest tymczasowo wyłączona, the self-test shall dać `CASE FAIL break-rule-no-reason-is-red` i exit 1.
- REQ-04: WHEN `pipeline-gate-mutex-held` biegnie, the mutex shall być trzymany przez proces potomny (`Start-LiveRunMutexHolder`) i the case shall dać `CASE PASS pipeline-gate-mutex-held`.
- REQ-05: WHEN bramka Backlog Leada skończy się, the plan shall podać sumę kroków i czas wall bramki na ALDER (wpisuje Backlog Lead), a handoff shall mieć pod `Open` zdanie dla Winstona (AD-20 „Czas bramki”, W1) i dla Process Leada (czas bramki w `AGENTS.md`).
- REQ-06: WHEN ticket się kończy, DW-525 shall mieć `status: done` z datą, odnośnikiem do backlog-45 i nowymi czasami `live-run`.

## Implementation Notes

Dev, ALDER (B760 Pro RS/D4), 2026-12-23 (auto), baza `21a39e51`. Kod: commity `96e7a4ac` (zmiana) i `a475a6f1` (poprawki przeglądu); `b49cd27e` (DW). Tylko `tools/live-run.ps1` i `deferred-work.md`; `tools/live-run/*`, `run-gates.ps1`, `Write-CaseResult` bez zmian (`git diff --stat 21a39e51 HEAD -- tools`: jeden plik).

- Tryb przechwytu: `$script:BreakRuleCapture` (lista) w `Add-LiveRunCase`; `Invoke-BreakRuleCases` ustawia `$script:LiveRunBrokenRule` i `$script:BreakRule` na regułę, woła grupę z mapy `$groupOf` i w `finally` przywraca obie zmienne. `gate-mutex-release` zostaje w dziecku. Uwaga: `@($script:BreakRuleCapture)` rzuca „Argument types do not match" w pwsh 7.7.1 i 5.1 (lista obiektów `pscustomobject`); kod używa `.ToArray()`.
- Sen fałszywego checku z `LIVE_RUN_FAKE_SLEEP_S` (domyślnie 20) i plik końca z `LIVE_RUN_FAKE_END`; dowód „zatrzymany przed końcem" to brak pliku końca. `Test-ProcessGone`: 5 s na koniec procesu.
- Trzymacz w wątku: typ C# `MediaStationLiveRunSelfTest.MutexHolder` (`Add-Type` raz na proces), `Start-`/`Stop-LiveRunThreadMutexHolder`; użyty w `Invoke-GateMutexCases` i `gate-mutex-wait-in-slices`. `pipeline-gate-mutex-held` dalej `Start-LiveRunMutexHolder` (proces), z komentarzem.
- Odchylenia od liczb planu (D3, margines pod obciążeniem; wpisane w Plan Change Log): limity wywołań 0.1 min (6 s) zamiast 0.05 min w `process-runner-call-limit`; sen 9 s (call-limit), 8 s (input-stop), 10 s (`start-call-limit-names-the-limit-in-evidence`); trzymania 4 s (wait-then-taken, user-returned, abandoned-while-waiting) i 5 s z progiem `-lt 3` (input-during-wait-stops-l5); `wait-in-slices` holder2 2 s; `Test-ProcessGone` 5 s zamiast 3 s.
- Zmienne środowiska fałszywego checku (`LIVE_RUN_FAKE_SLEEP_S`, `LIVE_RUN_FAKE_END`) wracają w `finally` każdego przypadku.

## Plan Change Log

- 2026-12-23 (auto), Dev: stałe czasowe D3 zmienione w kodzie z powodu marginesu pod obciążeniem bramki (patrz Implementation Notes). Spadek `-SelfTest` mierzony: 734,0 s → 342,5 s, więc margines względem progu (271 s) zostaje ponad 120 s. Intencja (`<intent-contract>`) bez zmian.

## Review Triage Log

### 2026-12-23 — Review pass
- verdicts: 26 findings — high 0, medium 0, low 20, false 2, maybe-false 4
- findings:
  - `[low]` `[reject]` BH: DW-525 `done` przed bramką — brief każe zamknąć wpis z czasami `-SelfTest`; czasy bramki dopisze Backlog Lead (REQ-06 w linii `Update`).
  - `[low]` `[reject]` BH: AD-20/W1 bez zmiany — poza zakresem ticketu (tekst AD-20); idzie pod `Open` handoffu dla Winstona.
  - `[low]` `[reject]` BH: różne bazy (554,6 / 625,0 / 734,0 s) — linia `Update` podaje oba pomiary i ich warunki; próg REQ-01 liczy Backlog Lead z kroków bramki.
  - `[maybe-false]` `[defer]` BH: skrócone limity i trzymania, mały margines pod obciążeniem — czego brakuje: bramki z kilkoma ticketami naraz; grupa z EC1, EC3, VG1 → DW-552 (medium, unverified).
  - `[low]` `[reject]` BH: słabsze asercje (`thresholdS` 5→3, brak górnej granicy czasu) — próg 3 s nadal jest większy niż `InputIdleS` 2 s, czyli rozróżnia wariant „od końca czekania"; brak pliku końca łapie każdy stop przed końcem checku, ostrzej niż stare 25 s i 19 s.
  - `[low]` `[reject]` BH: ścieżka CLI `-BreakRule` tylko dla jednej reguły — wymaga tego plan i REQ-03 (jedno dziecko); `ValidateSet` pilnuje nazw, bo `$script:BreakRule = $rule` waliduje atrybut.
  - `[low]` `[reject]` BH: brak własnych testów trybu przechwytu i mapy `$groupOf`, obejście `Write-CaseResult` — 26 przypadków `break-rule-*` ćwiczy tryb; brak grupy daje wyjątek, a po poprawce EC7 przypadek jest czerwony; jedyny wywołujący `Write-CaseResult` to `Add-LiveRunCase` (grep).
  - `[low]` `[patch]` BH: trzymacz w wątku ukrywa przyczynę błędu — `Start-LiveRunThreadMutexHolder` rzuca z tekstem błędu wątku (`a475a6f1`); brak limitu `WaitOne` odrzucony (nazwy z GUID, nikt inny nie trzyma).
  - `[false]` `[reject]` BH: stan współdzielony między grupami — grupy przywracają stan w `finally` (env właściciela lock, własne foldery temp), `LiveRunLeakedMutexes` tylko w dziecku; grupa reguł biegnie na końcu, a wszystkie 26 przypadków przechodzi w 3 biegach.
  - `[low]` `[reject]` BH: „czerwony" nie sprawdza przyczyny — tak samo robiło dziecko przed ticketem (nazwa przypadku z `CASE FAIL`); zmiana nie pogarsza.
  - `[low]` `[reject]` BH: dokumentacja `-BreakRule` w części — `.DESCRIPTION` zaktualizowany; `.PARAMETER BreakRule` opisuje reguły, nie sposób biegu.
  - `[low]` `[reject]` BH: język wpisu DW — nowy tekst po angielsku (dokumentacja po angielsku od 2026-11-07); wpis jest długi, ale spójny z sąsiednimi liniami `Update`.
  - `[maybe-false]` `[defer]` EC: trzymania 4-5 s zamiast 8 s, pipeline musi czekać w ok. 2 s — DW-552 (grupa z BH4).
  - `[low]` `[patch]` EC: `Test-ProcessGone` 3 s zamiast 8 s — podniesiony do 5 s (`a475a6f1`).
  - `[maybe-false]` `[defer]` EC: limit wywołania 6 s i `STEP 1 PASS` przed nim — DW-552.
  - `[low]` `[reject]` EC: późny stop (przed końcem checku) przechodzi — dowód to „nie doszedł do końca"; poprzedni próg 25 s też nie łapał stopu o 15 s.
  - `[low]` `[reject]` EC: `WaitOne()` bez limitu w wątku — nazwy z GUID, nikt inny nie trzyma; ten sam wniosek co w BH8.
  - `[low]` `[patch]` EC: `Error` wątku nigdy nie czytany — jak BH8 (`a475a6f1`).
  - `[low]` `[patch]` EC: wyjątek grupy po przechwyceniu FAIL daje PASS — `$red` wymaga pustego `$thrown` (`a475a6f1`).
  - `[false]` `[reject]` EC: sieroty i sześć pełnych przebiegów `StartCases` — `Test-StartCaseWanted` zostawia jeden przypadek na regułę, a wnuk (60 s) jest zabijany w `Test-ProcessGone`.
  - `[low]` `[patch]` EC: brak komentarza przy `pipeline-gate-mutex-held` (zadanie planu) — dodany (`a475a6f1`).
  - `[low]` `[patch]` EC: stałe w kodzie różnią się od planu — zapisane w Implementation Notes i Plan Change Log; kod bez zmian.
  - `[low]` `[reject]` EC: DW `done` przed bramką — jak BH1.
  - `[maybe-false]` `[defer]` VG (Other): mniejszy margines trzymań i limitów — DW-552.
  - `[low]` `[reject]` VG (Other): CLI `-BreakRule` tylko dla `gate-mutex-release` — jak BH6.
  - `[low]` `[reject]` IA: raport opisowy (3 bazy czasu, szwy mniej agresywne, asercje czasowe zastąpione plikiem końca, brak dowodów bramki w diffie) — nic poza już wpisanymi wierszami; dowód bramki dopisze Backlog Lead.

Patche (low): 6 wpisów (BH8, EC2, EC6, EC7, EC9, EC10). `followup_review_recommended: false` (żaden patch `high`, żadne dwa `medium`).

## Design Notes

**Maszyna:** ALDER (`ALDER`, płyta `B760 Pro RS/D4`, model `B760 Pro RS/D4`), komenda z `AGENTS.md`, 2026-12-23.

**Pomiar przed zmianą (baza `21a39e51`, ALDER):**
- Bramka integracji backlog 43–48 (`%TEMP%\mediastation-briefs\backlog-integration2-gate\selftests.log`, 2026-12-23, ta sama zawartość `tools/live-run*` co baza): `live-run [5.1]` 313,9 s, `live-run [7]` 311,1 s, suma 625,0 s; po 241 linii `CASE` w każdej edycji (`selftests\live-run-5.1.out.txt`, `live-run-7.out.txt`, `SELFTEST PASS: 241 cases`). Ticket podaje 554,6 s (bramka 6.21, 227 przypadków); próg REQ-01 zostaje 554,6 − 200 = 354,6 s (decyzja ticketu, Notes).
- `-SelfTest` tej sesji z czasem każdej linii (`backlog-45-plan-measure.ps1`, logi `%TEMP%\mediastation-briefs\backlog-45-plan-before-selftest-7.log` i `-5.1.log`; maszyna obciążona: 113 procesów `pwsh`/`powershell` innych sesji):
  - pwsh 7: 352,2 s, 241 linii `CASE`, exit 1: jeden `CASE FAIL l5-dotnet-real-command-runs-under-mtp` (brak `bin\Debug` projektów testów w świeżym worktree; ten sam stan co baza backlog-39; dev buduje `dotnet build MediaStation.slnx` przed pomiarem). Grupy: `Invoke-BreakRuleCases` 188,0 s (26 przypadków; `call-limit` 33,7 s, `input-stop` 33,1 s, reszta 4,7–6,8 s), `Invoke-StartCases` 50,1 s (`start-call-limit-names-the-limit-in-evidence` 15,8 s, `process-runner-call-limit` 9,3 s, `gate-mutex-wait-in-slices` 6,6 s), `Invoke-GateMutexCases` 47,0 s (trzymania 8 s: 9,0 / 8,6 / 8,6 s), `Invoke-ProcessCases` 46,3 s, `Invoke-StartChildCases` 13,9 s, grupy w pamięci razem 5,6 s.
  - Windows PowerShell 5.1: 329,8 s, 241 linii `CASE`, exit 1 z tym samym jednym `CASE FAIL l5-dotnet-real-command-runs-under-mtp`. Grupy: `Invoke-BreakRuleCases` 176,0 s (`call-limit` 33,0 s, `input-stop` 32,6 s, reszta 4,4–5,4 s), `Invoke-StartCases` 46,4 s, `Invoke-GateMutexCases` 45,3 s, `Invoke-ProcessCases` 44,2 s, `Invoke-StartChildCases` 12,2 s, grupy w pamięci razem 4,8 s.
  - Suma obu edycji w tej sesji: 682,0 s (obciążona maszyna); w bramce integracji: 625,0 s.

**D1 Mutacje w procesie (2026-12-23 (auto)).** Dziecko `-SelfTest -BreakRule` uruchamia dziś wszystkie grupy w pamięci i grupę reguły; przypadek sprawdza tylko exit 1 i `CASE FAIL` przypadku reguły. W procesie wystarczy grupa reguły: jej przypadek jest jedynym dowodem. Koszt reguły spada z ok. 5–7 s (start procesu, import modułu, parse 414 KB skryptu, wszystkie grupy) do czasu grupy (0,2–2 s w pamięci; Start: 1–3 s). Przechwyt w `Add-LiveRunCase`, bo `Write-CaseResult` z ledgerem rzuca przy drugiej linii tej samej nazwy (plik backlog-47, bez zmiany).

**D2 Co zostaje w procesie potomnym (2026-12-23 (auto)).** Tylko `gate-mutex-release`: zła reguła z założenia zostawia mutex trzymany przez wątek procesu (`$script:LiveRunLeakedMutexes`), a grupa tego nie przywraca. Pozostałe reguły zostawiają stan, który grupa przywraca w `finally` (`MS_FOREGROUND_LOCK_OWNER` w LockSeam, foldery temp, zmienne środowiska Start). Dziecko `gate-mutex-release` jest też dowodem ścieżki CLI `-BreakRule`.

**D3 Sen, limity i trzymania (2026-12-23 (auto)).** Ticket podaje sen 2–3 s i limit ok. 0,02 min (1,2 s). Plan bierze sen 6 s i limit 0,05 min (3 s): `STEP 1 PASS` musi przyjść przed limitem, a start `pwsh` pod obciążeniem bramki trwa do ok. 2 s (przegląd backlog-39, BH7/ECH4, podniósł limit z tego powodu). Dowód „zatrzymany przed końcem” to brak pliku końca checku, nie próg czasu ściany. Trzymania: margines ≥ 2 s między trzymaniem a czasem, od którego zależy asercja (`waitedS ≥ 1`, okno wejścia 2 s). `Test-ProcessGone` 3 s: po zatrzymaniu drzewa grandchild znika od razu; 8 s płaci tylko mutacja.

**D4 Szew „BreakRule w jednej edycji” odrzucony (2026-12-23 (auto)).** REQ-02 liczy przypadki w każdej edycji, a `CASE SKIP` to `FAIL` bramki; usunięcie 26 przypadków z jednej edycji łamie oba. Po D1 przypadki w procesie kosztują ok. 40 s na edycję, więc ten szew nie jest potrzebny do progu.

**Oszacowanie zysku na edycję (pwsh 7, z pomiaru):**

| Szew | Przed | Po (szac.) | Zysk |
|------|-------|-----------|------|
| D1 mutacje w procesie (24 reguły + `call-limit`/`input-stop` przez D3) | 188,0 s | ok. 40 s (dziecko `gate-mutex-release` 6,5 s; `call-limit`, `input-stop` po ok. 10 s; reszta 0,3–3 s) | ok. 148 s |
| D3 sen i limity (`process-runner-call-limit`, `start-call-limit-names-the-limit-in-evidence`) | 25,1 s | ok. 11 s | ok. 14 s |
| D3 trzymania i trzymacz w wątku (`Invoke-GateMutexCases`, `gate-mutex-wait-in-slices`) | 53,6 s | ok. 33 s | ok. 20 s |
| Razem | 352,2 s | ok. 170 s | ok. 182 s |

W 5.1 te same szwy dają ok. 175 s zysku (329,8 s → ok. 155 s). Razem ok. 357 s mniej na obie edycje. Na liczbach bramki (311,1 s i 313,9 s) daje to ok. 130 s i ok. 140 s, suma ok. 270 s, czyli ok. 85 s poniżej progu 354,6 s.

**Kryterium deva (2026-12-23 (auto)).** Dzisiejsza baza bramki to 625,0 s, więc próg 354,6 s wymaga spadku o ≥ 270,4 s. Maszyna jest obciążona przez inne sesje, więc czas bezwzględny pomiaru deva nie jest porównywalny z bramką. Dev porównuje pomiar „po” z pomiarem „przed” w tych samych warunkach (ten sam skrypt, ta sama sesja, po `dotnet build`): suma obu edycji spada o ≥ 271 s. Gdy spadek jest mniejszy, dev nie kończy i sprawdza najwolniejsze przypadki (`backlog-45-plan-analyse.ps1`). Ostateczny dowód REQ-01 to czasy kroków bramki Backlog Leada.

**Przykład trybu przechwytu (kształt, nie kod do kopiowania):**

```powershell
$script:BreakRuleCapture = New-Object System.Collections.Generic.List[object]
$savedRule = $script:LiveRunBrokenRule; $savedParam = $script:BreakRule
try { $script:LiveRunBrokenRule = $rule; $script:BreakRule = $rule; & $groups[$rule] }
catch { $error1 = $_.Exception.Message }
finally { $captured = $script:BreakRuleCapture; $script:BreakRuleCapture = $null; $script:LiveRunBrokenRule = $savedRule; $script:BreakRule = $savedParam }
$hit = @($captured | Where-Object { $_.Name -ceq $expected[$rule] })
Add-LiveRunCase "break-rule-$rule-is-red" ($hit.Count -eq 1 -and -not $hit[0].Ok) "..."
```

## Verification

**Commands:** (każdy z komendą, kodem wyjścia i SHA w `## Implementation Notes`; pełne wyjście biegów do `%TEMP%\mediastation-briefs\backlog-45-dev-test-<k>.log`)
- `dotnet build MediaStation.slnx` -- expected: exit 0 (projekty testów dla `l5-dotnet-real-command-runs-under-mtp`; bez tego przypadek jest czerwony także na bazie).
- `pwsh -NoProfile -File "$env:TEMP\mediastation-briefs\backlog-45-plan-measure.ps1" -Repo <worktree> -Tag after` -- expected: w obu logach `SELFTEST PASS: <n> cases`, n ≥ 241, `EXIT 0`; suma `TOTAL` obu o ≥ 271 s mniejsza niż pomiar „przed”. Dev powtarza pomiar „przed” (`-Tag before2`) po `dotnet build` i przed pierwszą edycją kodu, żeby oba pomiary miały ten sam stan projektów testów i podobne obciążenie maszyny.
- `pwsh -NoProfile -File "$env:TEMP\mediastation-briefs\backlog-45-plan-analyse.ps1" -Log <log>` -- expected: 26 przypadków `break-rule-*` PASS; czasy grup do tabeli przed/po.
- Test harnessu (Tasks, bez commitu): `pwsh -NoProfile -File tools/live-run.ps1 -SelfTest` z wyłączoną gałęzią `no-reason` -- expected: exit 1, `CASE FAIL break-rule-no-reason-is-red`; potem `git checkout -- tools/live-run/plan.ps1`.
- `pwsh -NoProfile -File tools/run-gates.ps1 -SelfTest` i `powershell -NoProfile -ExecutionPolicy Bypass -File tools/run-gates.ps1 -SelfTest` -- expected: `SELFTEST PASS` w obu (raz w każdej edycji; ticket nie zmienia `run-gates.ps1`).
- `git diff --stat 21a39e51e2aa9ff3730a496aac93ebfbc7893e89 -- tools` -- expected: tylko `tools/live-run.ps1`.
- `dotnet test --filter "Category!=Desktop"` -- nie biegnie: zmiana nie dotyka `src/` ani `tests/`.
- Pełna bramka `tools/run-gates.ps1 -Ref backlog-45` -- gate not run: lead queues it (Backlog Lead; jej czasy `live-run [5.1]`, `[7]`, suma kroków i czas wall idą do REQ-01, REQ-05 i DW-525).

**Live (not-applicable: live checks off):**
- Żaden: ticket zmienia tylko self-test; żywy bieg `tools/live-run.ps1` bez `-SelfTest` jest poza ticketem.

**Record (Dev backlog-45, ALDER, B760 Pro RS/D4, 2026-12-23; logi w `%TEMP%\mediastation-briefs\backlog-45-dev-test-<k>.log`):**
- Maszyna w pomiarach: 9-12 procesów PowerShell innych sesji, brak `_probe-dev` i brak działającej bramki (brak procesu `run-gates.ps1` bez `-SelfTest`); pomiar „przed" i „po" w tej samej sesji, po `dotnet build`.
- `npm ci`, `npm run contracts` w `web/` — exit 0; `dotnet build MediaStation.slnx` — exit 0 (log `-test-1.log`), na bazie `21a39e51`.
- `-SelfTest` przed (kod bazy, `backlog-45-plan-measure.ps1 -Tag before2`): pwsh 7 361,9 s, 5.1 372,1 s, suma 734,0 s; po 241 `CASE`, `SELFTEST PASS`, exit 0 w obu.
- `-SelfTest` po (kod `a475a6f1`, `-Tag after3`; logi `-test-7.log` pwsh 7, `-test-8.log` 5.1): pwsh 7 170,0 s, 5.1 172,5 s, suma 342,5 s; po 241 `CASE`, `SELFTEST PASS`, exit 0. Spadek 391,5 s ≥ 271 s. Wcześniejszy bieg na `96e7a4ac` (`-test-2.log`, `-test-3.log`): 166,5 s i 164,7 s, suma 331,2 s.
- Grupy przed → po (pwsh 7 / 5.1): `Invoke-BreakRuleCases` 197,9 → 41,4 s / 204,6 → 44,3 s; `Invoke-GateMutexCases` 46,5 → 31,2 / 45,9 → 30,6; `Invoke-StartCases` 51,1 → 33,8 / 46,6 → 33,5; `Invoke-ProcessCases` 45,4 → 42,9 / 50,9 → 44,5; `Invoke-StartChildCases` 12,1 → 12,7 / 15,7 → 12,0.
- `CASE`: 241 → 241 w każdej edycji, ta sama lista nazw w tej samej kolejności, lista usuniętych albo połączonych pusta, 26 × `CASE PASS break-rule-<reguła>-is-red`, zero `CASE SKIP` i `CASE FAIL`.
- Mutacja (REQ-03): wszystkie 26 `break-rule-*-is-red` PASS w obu edycjach (w tym `gate-mutex-release` przez dziecko `-SelfTest -BreakRule gate-mutex-release`). Test harnessu: `if ($false -and ... 'no-reason')` w `tools/live-run/plan.ps1:191`, `pwsh -File tools/live-run.ps1 -SelfTest` → exit 1, `CASE FAIL break-rule-no-reason-is-red`, `SELFTEST FAIL: 1 of 241 cases` (`-test-4.log`); `git checkout -- tools/live-run/plan.ps1`, `git diff --stat -- tools/live-run` pusty.
- `tools/run-gates.ps1 -SelfTest`: pwsh 7 exit 0, `SELFTEST PASS (55 cases)`, 338 s (`-test-5.log`); Windows PowerShell 5.1 exit 0, `SELFTEST PASS (55 cases)` (`-test-6.log`). Biegi na `96e7a4ac`; `run-gates.ps1` bez zmian w całym tickecie.
- `git diff --stat 21a39e51 HEAD -- tools`: tylko `tools/live-run.ps1`.
- `dotnet test --filter "Category!=Desktop"`: nie biegnie, zmiana nie dotyka `src/` ani `tests/`. Pełna bramka: gate not run: lead queues it.
- Żywe punkty: `not-applicable`, powód `live checks off`.
- Bramka Backlog Leada (`tools/run-gates.ps1 -Ref backlog-45`, ALDER, 2026-12-23 (auto), log `%TEMP%\mediastation-briefs\gate45.log`, kod `4e155bbf`/`cb9de7ed` na masterze `0d0b82e4`): `GATE PASS`. REQ-01: `live-run [5.1]` 168,6 s + `[7]` 161,0 s = 329,6 s (próg 354,6 s spełniony; baza 625,0 s, spadek 295,4 s). REQ-05: suma kroków 1891,7 s (z tego `selftests` 1061,1 s, `dotnet-test` 156,0 s, `npm-test-edge` 118,8 s, `check-watch-keys-prompt` 114,7 s + 111,4 s, `check-checks-module` 104,9 s + 91,4 s); czas wall bramki 2371,6 s (ok. 39,5 min, 01:34:43-02:14:14; ok. 480 s ponad sumę kroków: start, czekanie na mutex i narzut poza krokami, w tym obciążenie maszyny przez inne sesje). Liczby: DOTNET 6441, dotnet 3813, vitest 2476, vitest-edge 112, node 347, selftest 5364, check 1852, MAP covered=33 live-only=254 gap=0.

## Auto Run Result

Status: built
Etap: dev (bmad-build-auto, route `full`), ran on ALDER (B760 Pro RS/D4), 2026-12-23, baza `21a39e51`, kod `a475a6f1`.

Zmiana: self-test `tools/live-run.ps1` w procesie: 25 z 26 mutacji reguł biegnie w tym samym procesie (tryb przechwytu), `gate-mutex-release` w dziecku; fałszywy check śpi 8-10 s z krótszymi limitami; trzymacze mutexu to wątki (poza `pipeline-gate-mutex-held`, drugi proces). Wynik: `-SelfTest` 734,0 s → 342,5 s (pwsh 7 361,9 → 170,0 s, 5.1 372,1 → 172,5 s), 241 `CASE` w obu edycjach, ta sama lista, 26 mutacji czerwonych.

Pliki: `tools/live-run.ps1` (self-test, pomoc); `_bmad-output/initiative-mediastation-mvp/deferred-work.md` (DW-525 `done`, DW-552); plan.

Przegląd: 26 wpisów, patche 6 (low), odroczone 1 (DW-552, medium unverified), odrzucone 16 z powodami w `## Review Triage Log`. Follow-up review recommended: false (patche: 0 high, 0 medium).

Ryzyka: margines czasowy skróconych przypadków pod obciążeniem bramki (DW-552); ostateczny dowód REQ-01 to czasy `live-run [5.1]` + `[7]` z bramki Backlog Leada (≤ 354,6 s); REQ-05 (suma kroków i czas wall bramki) uzupełnia Backlog Lead.
Etap: plan (bmad-build-auto, route `full`, `Halt after planning.`), ran on ALDER (B760 Pro RS/D4), 2026-12-23. Baza `21a39e51e2aa9ff3730a496aac93ebfbc7893e89`. Pomiar przed zmianą: `-SelfTest` pwsh 7 352,2 s i 5.1 329,8 s (241 `CASE` w każdej, jeden znany `CASE FAIL l5-dotnet-real-command-runs-under-mtp` bez zbudowanych projektów testów); bramka integracji: `live-run [5.1]` 313,9 s, `[7]` 311,1 s. Bez zmian kodu w tym etapie.
