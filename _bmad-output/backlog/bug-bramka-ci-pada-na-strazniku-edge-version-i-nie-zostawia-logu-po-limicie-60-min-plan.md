---
title: 'Bramka CI pada na strażniku `EDGE version` i nie zostawia logu po limicie 60 min'
type: bugfix
ticket: '37'
created: '2026-12-12'
status: built
baseline_revision: '8b959e9a2bc9418862b3f58bf07d4c0e26d1eb32'
route: full
route_source: pinned
risk: medium
review: ''
review_source: ''
lenses_ran: []
review_loop_iteration: 0
followup_review_recommended: false
context: []
warnings: []
deferred:
  - summary: >-
      DW-NEW-backlog-37-1: dwa zawieszone kroki bramki (selftests i dotnet-test) kończą bramkę po ok. 62,1 min na runnerze GitHub, po limicie joba 60 min; bez budżetu całej bramki nie ma wtedy raportu ani GATE FAIL.
    evidence: |-
      Czasy kroków próby 2 biegu 48989339342: przed bramką 54 s, bramka 2206 s; zawieszony selftests dodaje 793 s, dotnet-test 642 s, plus ok. 15 s na zatrzymanie drzewa każdy: 3068 s (51,1 min) dla jednego kroku, 3725 s (62,1 min) dla dwóch. Test A_gate_with_one_hung_step_ends_before_the_timeout_of_the_job_on_the_runner_of_the_CI_run_48989339342 pilnuje przypadku jednego kroku.
    location: >-
      tools/run-gates.ps1 (LimitMinutes, -StepTimeoutMinutes), .github/workflows/ci.yml i release.yml (timeout-minutes: 60)
    severity: medium
  - summary: >-
      DW-NEW-backlog-37-2: TestWaitTests.AdvanceUntilAsync_fails_after_its_fake_time_limit_and_moves_the_clock_by_exactly_the_limit jest czerwony przy obciążonej maszynie, bo asercja ogranicza czas ścienny do 2 s.
    evidence: |-
      Bieg 1 bramki: took 00:00:02.3490946, 6438 z 6439 testów zielonych; bieg 2 na tym samym kodzie: 6439 z 6439. Ticket nie dotyka TestWait*. Zob. też DW-485 (low).
    location: >-
      tests/MediaStation.Core.Tests/TestWaitTests.cs:69 (i linie 36, 47, 84)
    severity: medium
---

Maszyna planu: ALDER (brief Ticket Leada, 2026-12-12). Dev zapisuje swoją maszynę według AGENTS.md („Current machine”).

<intent-contract>

## Intent

**Problem:** Na runnerze GitHub strażnik `EDGE version` kroku `npm-test-edge` pada przy 112 zielonych testach, bo reporter Vitest pisze kody ANSI przed linią `EDGE version=<x>`. Druga przyczyna: limit kroku bramki (60 min) jest równy limitowi joba, a CI nie zachowuje folderu logów, więc zawieszony krok kończy job anulowaniem bez śladu.

**Approach:** Strażnik usuwa sekwencje ANSI SGR z tekstu logu, zanim szuka linii (wzorzec linii zostaje). Każdy krok bramki dostaje własny limit (najwyżej 30 min), tak że bramka z jednym zawieszonym krokiem kończy się na runnerze przed 60 min. Domyślny `-LogDir` przy zmiennej `RUNNER_TEMP` idzie pod `runner.temp`, a `ci.yml` i `release.yml` wysyłają ten folder jako artefakt przy `failure() || cancelled()`.

## Boundaries & Constraints

**Always:**
- Strażnik dalej wymaga linii `EDGE version=<niepusta wersja bez spacji>` od początku linii (po usunięciu kodów SGR). Brak linii albo inny tekst przed nią (nie SGR) daje `FAIL npm-test-edge` z `no line "EDGE version=<x>" in the log`. Raport podaje wersję bez kodów ANSI.
- Limit każdego kroku: najwyżej 30 min (AD-20: `timeout-minutes` 60 minus 30). `-StepTimeoutMinutes` (domyślnie 30) jest górną granicą: limit kroku = min(limit kroku z tabeli, `-StepTimeoutMinutes`). Self-test z `-StepTimeoutMinutes 0.25` działa jak dziś.
- Krok po limicie: zatrzymane drzewo procesów, `FAIL <krok>` z powodem `timed out after <limit kroku> min, the process tree was stopped`, następne kroki biegną, raport i `GATE FAIL`.
- Log kroku powstaje w trakcie kroku: `<krok>.out.tmp` i `<krok>.err.tmp` w `-LogDir` (przekierowanie procesu pisze na bieżąco). Po końcu kroku, także po limicie, `Merge-StepLog` łączy je w `<krok>.log`. Artefakt bierze cały folder, więc przy anulowaniu w trakcie kroku ma pliki `.tmp`.
- Bez `RUNNER_TEMP` domyślny `-LogDir` zostaje `%TEMP%\mediastation-briefs\<Ref>-gate` (bramka na ALDER bez zmian). Jawny `-LogDir` zawsze wygrywa.
- Workflowy dalej wołają bramkę tylko z `-Ref` (`ci`, `release`).
- Komentarze i teksty w kodzie po angielsku, w stylu ASD-STE100.

**Never:**
- Nie zmieniać `timeout-minutes` w `ci.yml` ani `release.yml`; nie dodawać budżetu bramki (`-GateBudgetMinutes`, DW-410).
- Nie zmieniać architektury, UX ani specyfikacji (odejście `failure() || cancelled()` jest zdecydowane w Notes ticketu; aktualizacja AD-20 to Winston).
- Nie usuwać ani nie pomijać kroku `npm-test-edge` ani żadnego przypadku self-testu. Nie przyjmować w strażniku dowolnego tekstu przed `EDGE version=`.
- Nie ustawiać `NO_COLOR` ani `FORCE_COLOR` w bramce jako obejścia zamiast poprawki strażnika.
- Nie dotykać `web/`, `.nimbalyst/trackers/*`, plików spoza zakresu briefu (lista w Code Map).
- Nie uruchamiać live checków, aplikacji, Edge z oknem; testy Desktop nie biegną.

## I/O & Edge-Case Matrix

| Scenario | Input / State | Expected Output / Behavior | Error Handling |
|----------|--------------|---------------------------|----------------|
| Linia w postaci runnera | log `npm-test-edge` z `ESC[22mESC[39mEDGE version=158.0.4370.61` (opcjonalnie `ESC[0m` na końcu) | `PASS npm-test-edge`, raport `EDGE version=158.0.4370.61`, `GATE PASS` | — |
| Czysta linia (ALDER) | `EDGE version=158.0.0.0-stub` | `PASS npm-test-edge`, ta wersja w raporcie | — |
| Brak linii | log bez `EDGE version=` | `FAIL npm-test-edge` z `no line "EDGE version=<x>" in the log`, raport `EDGE version=n/a`, `GATE FAIL` | inwentarz `vitest-edge.jsonl` dalej zapisany |
| Inny tekst przed linią | `xEDGE version=158.0.4370.61` (bez SGR) | `FAIL npm-test-edge` z `no line ...`, `EDGE version=n/a` | strażnik nie słabszy |
| Krok ponad limit | stub `npm-test` pisze linię, potem śpi; `-StepTimeoutMinutes 0.25` | `FAIL npm-test` z `timed out after 0.25 min, the process tree was stopped`; `npm-test.log` ma linię sprzed snu; wnuk zatrzymany; `GATE FAIL` | inne kroki biegną |
| `RUNNER_TEMP` ustawiony, bez `-LogDir` | env `RUNNER_TEMP=<folder>` | logi w `<folder>\mediastation-gate\<Ref>\` | — |
| Bez `RUNNER_TEMP`, bez `-LogDir` | env bez zmiennej | logi w `%TEMP%\mediastation-briefs\<Ref>-gate\` | — |

</intent-contract>

## Code Map

- `tools/run-gates.ps1` -- jedyny skrypt bramki. Miejsca:
  - `:911-913` strażnik: `[regex]::Matches((Read-LogText -Path $logPath), '(?m)^EDGE version=(\S+)[ \t\r]*$')`. Poprawka: najpierw usunąć z tekstu sekwencje SGR (`\x1B\[[0-9;]*m`), potem ten sam wzorzec. Komentarz `:910` i opis kroku `:26`, `:101`, `:842` uaktualnić (linia „po usunięciu kodów ANSI SGR, które reporter Vitest pisze przy kolorach”).
  - `:185-196` `$stepTable` i `:215-223` `$pureCheckTable`: dodać kolumnę limitu w minutach (wartości w Design Notes). `Get-GateSteps` (`:745`) i `Get-PureCheckSteps` (`:719`, obiekt kroku w `:739`) przenoszą limit do obiektu kroku.
  - `:856` `Invoke-TimedChild ... -LimitMinutes $StepTimeoutMinutes` → limit kroku = min(limit z tabeli, `$StepTimeoutMinutes`); `:868` tekst powodu z tym limitem.
  - `:160` `[double]$StepTimeoutMinutes = 60` → 30; pomoc `:14`, `:123-124` (limit na krok, parametr jako górna granica, reguła AD-20).
  - `:1383` domyślny `$LogDir`: przy niepustym `$env:RUNNER_TEMP` → `Join-Path $env:RUNNER_TEMP ('mediastation-gate\' + $Ref)`, inaczej jak dziś; pomoc `:118-121` i opis `-LogDir` `:46`.
  - `:254-292` `Invoke-TimedChild`, `Read-LogText`, `Merge-StepLog`: bez zmiany logiki; pliki `.out.tmp`/`.err.tmp` już powstają w trakcie kroku. Dopisać to do pomocy (`:14`, akapit `-LogDir`).
  - Stub: `:656-661` (`npm-test-edge`: linia wersji zależnie od przypadku), `:670-676` (`step-timeout`: dopisać `Write-Output` linii przed `Start-Sleep`).
  - Self-test: tabela przypadków `:1164-1240`, uruchomienie dziecka `:1283-1284` (argumenty `-LogDir`), sprawdzenia `LogFile`/`LogHas` `:1326`, `Present` `:1336`. Nowy przypadek `logdir-runner-temp` potrzebuje opcji przypadku: dziecko bez `-LogDir`, z `RUNNER_TEMP` na folder przypadku; sprawdzenie pliku pod `<folder>\mediastation-gate\selftest-logdir-runner-temp\`.
  - Uwaga: inne buildy epiki 6 też zmieniają ten plik; zmiany trzymać lokalnie, bez przeformatowania.
- `tests/MediaStation.Core.Tests/RunGatesScriptTests.cs:61-80` -- fakt sprawdza dosłowny wzorzec `(?m)^EDGE version=(\S+)[ \t\r]*$` (`:74`): uaktualnić do nowej postaci strażnika (wzorzec linii plus usuwanie SGR, jedno miejsce). Nowy fakt: domyślny `-StepTimeoutMinutes` w skrypcie ≤ `timeout-minutes` z `ci.yml` i z `release.yml` minus 30, i każdy limit z tabel kroków jest w (0, 30].
- `tests/MediaStation.Core.Tests/RunGatesSelfTestTests.cs:20` -- `MinimumCases = 52` → 55 (trzy nowe przypadki: `edge-ansi-version-line`, `edge-version-not-at-line-start`, `logdir-runner-temp`; `step-timeout` już jest).
- `.github/workflows/ci.yml` -- po kroku „Run the gate” nowy ostatni krok (Design Notes). Komentarz `:17` przy `timeout-minutes` uaktualnić (czas runnera ok. 37 min, limity kroków); wartość 60 bez zmiany.
- `.github/workflows/release.yml` -- ten sam krok zaraz po „Run the gate”, przed „Package” (publikacja zostaje ostatnia: `ReleaseWorkflowTests` czyta `steps[^1]`).
- `tests/MediaStation.Core.Tests/CiWorkflowTests.cs` -- `AllowedActions` (`:15`) plus `actions/upload-artifact`; `ForbiddenText` (`:20`) bez `upload-artifact`; reguła `Steps` (dziś „exactly five steps”, brama ostatnia, żaden krok z `if`) → sześć kroków, ostatni to krok artefaktu; reguła `Expressions` (dziś zero `${{`) → tylko dwa wyrażenia z kroku artefaktu; `AllowedStepKeys` (`:27`) zostaje dla innych kroków, krok artefaktu ma dokładnie `name`, `if`, `uses`, `with`. Wiersze macierzy: `artifact` (`:111`, `:170`, `:212`) zmienia sens. Regułę kroku artefaktu napisać jako `internal static` funkcję z parametrem `-Ref` (`ci`/`release`), żeby `ReleaseWorkflowTests` jej użył (tak jak `EdgeProblems`).
- `tests/MediaStation.Core.Tests/ReleaseWorkflowTests.cs` -- `AllowedActions` (`:70`, `:131`); reguła `Order` (`:137`, kolejność kroków) dopuszcza krok artefaktu tylko zaraz po bramce; użycie wspólnej reguły kroku artefaktu z `-Ref release`; nowe wiersze macierzy (`:191-216`, `Break`, `Expect`).
- `docs/release.md:205-215` -- lista kroków `release.yml`: jedno zdanie o artefakcie logów bramki przy błędzie lub anulowaniu.
- `_bmad-output/initiative-mediastation-mvp/deferred-work.md` -- DW-416 (`:4532`) zamknięty przez backlog-37; DW-410 (`:4472`) zawężony (zawieszony krok daje `FAIL <krok>` i raport przed limitem joba), dalej `open` dla budżetu i `timeout-minutes`.
- Tylko do odczytu: `web/page/edge/harness.ts` (pisze czystą linię `EDGE version=<x>`), `web/vitest.edge.config.ts`, `web/node_modules/vitest/dist/chunks/tinyrainbow.*.js`, `cac.*.js`, `env.*.js` (mechanizm kolorów, Design Notes).

## Tasks & Acceptance

**Execution:**
- [x] `tools/run-gates.ps1` -- dodać przypadki self-testu `edge-ansi-version-line` i `edge-version-not-at-line-start` (stub `npm-test-edge` z `[char]27` w PowerShell 5.1) PRZED poprawką strażnika; uruchomić `-SelfTest` w pwsh i zapisać czerwoną asercję `edge-ansi-version-line` (nazwa i komunikat) w Implementation Notes -- dowód AC2 „pada na asercji na kodzie sprzed poprawki”.
- [x] `tools/run-gates.ps1` -- poprawka strażnika (usuwanie SGR przed wzorcem), komentarze i pomoc -- przyczyna 1.
- [x] `tools/run-gates.ps1` -- limity kroków w tabelach, min z `-StepTimeoutMinutes` (domyślnie 30), tekst powodu, pomoc; stub i przypadek `step-timeout` z linią przed snem i `LogFile = 'npm-test.log'` -- przyczyna 2, AC4.
- [x] `tools/run-gates.ps1` -- domyślny `-LogDir` pod `RUNNER_TEMP`, przypadek `logdir-runner-temp`, pomoc -- AC3 (ścieżka artefaktu).
- [x] `tests/MediaStation.Core.Tests/RunGatesScriptTests.cs`, `RunGatesSelfTestTests.cs` -- fakt strażnika, fakt limitów, `MinimumCases` -- AC4, AC6.
- [x] `.github/workflows/ci.yml`, `.github/workflows/release.yml` -- krok artefaktu, komentarze -- AC3.
- [x] `tests/MediaStation.Core.Tests/CiWorkflowTests.cs`, `ReleaseWorkflowTests.cs` -- reguły i wiersze macierzy z Design Notes -- AC3, AC6.
- [x] `docs/release.md` -- zdanie o artefakcie.
- [x] `_bmad-output/initiative-mediastation-mvp/deferred-work.md` -- DW-416 zamknięty, DW-410 zawężony.

**Acceptance Criteria:**
- Given plan, when czytelnik szuka przyczyny strażnika, then Design Notes cytują surowy log runnera (znaki 27 `[22m` 27 `[39m` przed `EDGE version=158.0.4370.61`) i mechanizm z kodu Vitest 5.0.5 (AC1 ticketu).
- Given self-test bramki w PowerShell 5.1 i 7, when biegnie, then `SELFTEST PASS` z przypadkami `edge-ansi-version-line` (`PASS npm-test-edge`, `EDGE version=158.0.4370.61`, `GATE PASS`), `edge-no-version-line`, `edge-version-not-at-line-start` (`FAIL npm-test-edge`, `no line "EDGE version=<x>" in the log`) i `step-timeout` (`FAIL npm-test `, `timed out after 0.25 min`, linia sprzed snu w `npm-test.log`, `GATE FAIL`), a Implementation Notes mają czerwoną asercję `edge-ansi-version-line` na strażniku sprzed poprawki (AC2, AC4).
- Given `ci.yml` i `release.yml`, when biegną testy workflowów, then każdy plik ma dokładnie jeden krok `actions/upload-artifact` zaraz po bramce, z `if: failure() || cancelled()`, `path: ${{ runner.temp }}/mediastation-gate/<ref>`, `if-no-files-found: error`, `retention-days` od 1 do 7, a mutacje (`always()`, samo `failure()`, inna ścieżka, `retention-days: 30`, `warn`, krok przed bramką, brak kroku, dodatkowy klucz) dają problem reguły; `timeout-minutes: 60` bez zmiany (AC3, AC6).
- Given czasy kroków z próby 2 biegu 48989339342 i limity z Design Notes, when czytelnik liczy najgorszy przypadek jednego zawieszonego kroku, then wynik w Design Notes jest poniżej 60 min (AC4).
- Given gałąź ticketu na ALDER, when `pwsh -NoProfile -File tools/run-gates.ps1 -Ref backlog-37` biegnie raz, then ostatnia linia to `GATE PASS`, a raport ma `EDGE version=<prawdziwa wersja Edge>` (AC5).
- Given diff ticketu, when przegląd, then krok `npm-test-edge` biegnie w obu workflowach przez bramkę, żaden krok ani przypadek nie jest usunięty ani pominięty, a `timeout-minutes` się nie zmienia (AC6).

## Implementation Notes

Maszyna dev: ALDER (płyta B760 Pro RS/D4, Windows 11 Home), 2026-12-12. Kod w commicie `b60f31dc485476502989b17d04e0e7190e2593a6` (baza `8b959e9a2bc9418862b3f58bf07d4c0e26d1eb32`). Pliki: `tools/run-gates.ps1`, `tests/MediaStation.Core.Tests/{CiWorkflowTests,ReleaseWorkflowTests,RunGatesScriptTests,RunGatesSelfTestTests}.cs`, `.github/workflows/{ci,release}.yml`, `docs/release.md`, `deferred-work.md`, ten plan.

**Czerwona asercja przed poprawką (AC2).** Przypadki `edge-ansi-version-line`, `edge-version-not-at-line-start` i stub dodane przed zmianą strażnika. `pwsh -NoProfile -File tools/run-gates.ps1 -SelfTest -SelfTestPart 34 -SelfTestParts 55` (log `%TEMP%\mediastation-briefs\backlog-37-dev-selftest-red-ansi.log`) na starym strażniku: `FAIL selftest edge-ansi-version-line: exit 1, GATE FAIL`, `expected exit 0`, `missing: PASS npm-test-edge `, `missing: GATE PASS`, `unexpected: FAIL `, `unexpected: no line "EDGE version=<x>"`, `unexpected: EDGE version=n/a`. To jest asercja, nie błąd składni. Pierwszy bieg całego self-testu przed tą poprawką stubu dał czerwień innego rodzaju: pwsh 7 wycina znak ESC z `Write-Output` przy przekierowaniu do pliku, więc stub pisze linię przez `[Console]::Out.WriteLine` (log `backlog-37-dev-selftest-red-pwsh.log`, także czerwony `logdir-runner-temp` z powodu pierwszej wersji kodu przypadku, naprawiony).

**Self-testy po poprawce.** pwsh 7: `SELFTEST PASS (55 cases)`, 354 s (`backlog-37-dev-selftest-green-pwsh.log`). Windows PowerShell 5.1: `SELFTEST PASS (55 cases)`, 315 s (`backlog-37-dev-selftest-green-ps51.log`, z czystym `PSModulePath` Machine+User; wcześniejsze dwa biegi 5.1 w tej powłoce agenta miały brak modułu `Microsoft.PowerShell.Security` (`Get-Acl`) i 48 z 55 `PASS`, co jest cechą środowiska powłoki, nie kodu; przypadek `logdir-runner-temp` osobno w 5.1: PASS, `backlog-37-dev-selftest-ps51-runner-temp.log`).

**Testy xUnit (szybka pętla).** `dotnet test ... --filter "Category!=Desktop&(FullyQualifiedName~CiWorkflowTests|FullyQualifiedName~ReleaseWorkflowTests|FullyQualifiedName~RunGatesScriptTests)"` na kodzie z commitu: 168 testów, 0 czerwonych, exit 0 (`backlog-37-dev-test-1.log`). Pierwszy bieg miał jedną czerwień własnego oczekiwania (`artifact-extra-key`, tekst komunikatu), poprawioną w teście przed commitem. Pełny `dotnet test --filter "Category!=Desktop"` to krok `dotnet-test` bramki (poniżej; logi `backlog-37-dev-test-1-gate-run1.log` i `backlog-37-gate\dotnet-test.log`).

**Bramka, bieg 1** (`pwsh -NoProfile -File tools/run-gates.ps1 -Ref backlog-37`, log `backlog-37-dev-gate.log`, kod roboczy ten sam co w `b60f31dc` poza plikiem `deferred-work.md` i tym planem): `FAIL dotnet-test 152.9 s`, jedyna czerwień: `TestWaitTests.AdvanceUntilAsync_fails_after_its_fake_time_limit_and_moves_the_clock_by_exactly_the_limit`, `took 00:00:02.3490946` (asercja czasu ściennego `< 2 s`, `TestWaitTests.cs:69`); `DOTNET passed=6438 failed=1`, wszystkie inne kroki PASS, `GATE FAIL`. Przyczyna poza kodem ticketu (ticket nie dotyka `TestWait*`; test przechodzi w szybkiej pętli i w biegu 2). Zgodnie z zasadą bramki: najpierw wpis `DW-NEW-backlog-37-2` (medium), commit po ścieżkach (`b60f31dc`), potem drugi bieg na tym samym kodzie.

**Bramka, bieg 2** (te same polecenie i kod, log `backlog-37-dev-gate-2.log`): `GATE PASS`, exit 0. `DOTNET passed=6439 failed=0 skipped=0 desktopExcluded=110`, `RUNNER dotnet passed=3812`, `vitest passed=2476`, `vitest-edge passed=112 failed=0`, `node passed=131`, `selftest passed=5138`, `check passed=1468 failed=0 skipped=16`, `CHECKS runs=14 failed=0`, `EDGE version=159.0.4402.55`, `MAP covered=33 live-only=252 gap=0`, `DOTNET-SDK version=10.0.402`. Czasy: `dotnet-test` 153 s, `npm-test-edge` 121,7 s, `selftests` 475 s; każdy czysty check do 120,2 s (`check-watch-keys-prompt [5.1]`), wszystko pod limitami kroków.

**Strażnik na logu z kolorami (AC1, AC5).** Przyczyna z Design Notes potwierdzona w kodzie; ALDER ma `NO_COLOR` i `CLAUDECODE`, więc log `npm-test-edge` z bramki ma 0 znaków ESC i bramka tego nie ćwiczy. Dowodem poprawki jest przypadek self-testu `edge-ansi-version-line` (kody `ESC[22m ESC[39m` przed linią i `ESC[0m` po niej): `PASS npm-test-edge`, `EDGE version=158.0.4370.61` bez kodów w raporcie. Osobnego biegu `npm run test:edge` z `FORCE_COLOR=1` (punkt `verify` ticketu) nie robiłem: diff nie dotyka `web/`, a to dotyczyło tylko diffu z `web/`.

**Ścieżka artefaktu (AC3).** `ci.yml`: `actions/upload-artifact@v7`, `name: gate-logs-ci-${{ github.run_attempt }}`, `path: ${{ runner.temp }}/mediastation-gate/ci`; `release.yml`: to samo z `release`; oba `if: failure() || cancelled()`, `if-no-files-found: error`, `retention-days: 7`, zaraz po kroku bramki. Domyślny `-LogDir` przy `RUNNER_TEMP` to `<RUNNER_TEMP>\mediastation-gate\<Ref>` (przypadek `logdir-runner-temp`). Reguła `Artifact` (`CiWorkflowTests.ArtifactProblems`, użyta też w `ReleaseWorkflowTests`) ma 9 wierszy macierzy w `ci.yml` i 8 w `release.yml` (mutacje: `always()`, samo `failure()`, inna ścieżka, `retention-days: 30`, `warn`, krok przed bramką lub po pakiecie, brak kroku, dodatkowy klucz).

**Limity (AC4).** Tabele `$stepTable` i `$pureCheckTable` mają kolumnę `LimitMinutes` (5 do 25 min), `-StepTimeoutMinutes` domyślnie 30 jako górna granica. Przypadek `step-timeout` (`-StepTimeoutMinutes 0.25`): `FAIL npm-test `, `timed out after 0.25 min, the process tree was stopped`, wnuk zatrzymany, linia sprzed snu w `npm-test.log`. Fakty `RunGatesScriptTests`: limity w (0, 30], granica domyślna ≤ `timeout-minutes` minus 30 w obu workflowach, najgorszy jeden zawieszony krok na runnerze próby 2 = 3068 s < 3600 s.

**Nie zrobiono.** Prawdziwy bieg CI i `release.yml` (poza ticketem: Program Lead po merge; release to sprawdzenie użytkownika przy następnym wydaniu). Żywe punkty: `not-applicable`, powód `live checks off`. `timeout-minutes` bez zmiany.
## Plan Change Log

## Review Triage Log

## Design Notes

**Przyczyna 1 (AC1).** Surowy log joba 150704529165 (`gh api repos/fpiechowski/mediastation/actions/jobs/150704529165/logs`, kopia `%TEMP%\mediastation-briefs\backlog-37-ci-job-150704529165.log`), ogon logu kroku w raporcie: `2026-12-12T16:38:20.4571276Z      <27>[22m<27>[39mEDGE version=158.0.4370.61` (znaki sterujące pokazane jako `<kod>`). Mechanizm (Vitest 5.0.5): `tinyrainbow` (`vitest/dist/chunks/tinyrainbow.Do8I1XRG.js:76`) włącza kolory dla każdego procesu na `win32`, chyba że jest `NO_COLOR`; `createCLI` (`cac.CLrZKo1g.js:2241`) wyłącza je tylko przy `isAgent` z `std-env` (np. `CLAUDECODE`, `AI_AGENT`) bez `FORCE_COLOR`. Nagłówek `stdout | <plik> > <test>` reportera to `$.gray(log.type + $.dim(...))` (`cli-api.De07GUeT.js:7899`), więc jego kody zamknięcia (`ESC[22m` dim, `ESC[39m` gray) lądują na początku następnej linii, czyli przed `EDGE version=`. Na runnerze GitHub nie ma `NO_COLOR` ani zmiennej agenta, więc kolory są włączone. Powłoki agentów na ALDER mają `NO_COLOR` i `CLAUDECODE`, dlatego log `npm-test-edge` na ALDER ma 0 znaków ESC (`6.2-gate\npm-test-edge.log`) i strażnik przechodzi. Poprawka w strażniku, nie w środowisku: log z kolorami (także człowieka bez `NO_COLOR`) musi przejść.

**Limity kroków (AC4, odpowiedź na pytanie z Notes).** Reguła: ok. 2× czas kroku na runnerze (próba 2), najmniej 5 min, najwyżej 30 min (AD-20). Wartości [min]: `dotnet-test` 20 (runner 558,3 s), `dotnet-list-desktop` 5 (4,1 s), `npm-ci` 5 (8,1 s), `npm-contracts` 5 (6,0 s), `npm-build-shell` 5 (7,1 s), `npm-typecheck` 5 (6,0 s), `npm-test` 5 (58,7 s), `npm-test-edge` 12 (302,2 s), `selftests` 25 (706,9 s), każdy czysty check w obu edycjach 5 (najdłuższy `check-watch-keys-prompt [5.1]` 123,4 s), `coverage-map` 5 (8,6 s). ALDER (bramka 6.1, `6.1-merge-gate.log`): `dotnet-test` 143 s, `npm-test-edge` 117 s, `selftests` 480 s, `check-watch-keys-prompt` 115 s; wszystko pod limitami.

Rachunek dla runnera (próba 2): przed bramką 54 s (16:21:33 → 16:22:27), bramka 2206 s (16:22:27 → 16:59:13, suma kroków 2202,5 s). Zawieszony krok dodaje (limit − czas kroku) plus ok. 15 s na zatrzymanie drzewa. Najgorszy jest `selftests`: 1500 − 706,9 = 793 s. Razem 54 + 2206 + 793 + 15 = 3068 s = 51,1 min; zapas 8,9 min na artefakt i kroki „Post”. Dla porównania jeden wspólny limit 30 min (dosłowna reguła AD-20) nie wystarcza: zawieszony krótki krok (`dotnet-list-desktop`, 4,1 s) daje 54 + 2206 − 4 + 1800 + 15 = 4071 s = 67,9 min. Dwa zawieszone kroki (`selftests` i `dotnet-test`) dają 3068 + 642 + 15 = 3725 s = 62,1 min: nie mieszczą się (Open dla DW-410, budżet bramki).

**Krok artefaktu.** Wersja akcji: `actions/upload-artifact@v7` (najnowsze wydanie `v7.0.2`, 2026-10-07, `gh api repos/actions/upload-artifact/releases/latest`); ta sama wersja w obu plikach (reguła `Actions` porównuje `ci.yml` z `release.yml`).

```yaml
      # The gate logs (the step logs, also a partial log of a step that still runs, and the report) for a red, cancelled or timed-out job (DW-416, AD-20).
      - name: Upload the gate logs
        if: failure() || cancelled()
        uses: actions/upload-artifact@v7
        with:
          name: gate-logs-ci-${{ github.run_attempt }}
          path: ${{ runner.temp }}/mediastation-gate/ci
          if-no-files-found: error
          retention-days: 7
```

W `release.yml` to samo z `release` w `name` i `path`, zaraz po bramce. `name` z `github.run_attempt`: ponowna próba (jak próba 2 tego incydentu) nie zderza się z artefaktem próby 1 (2026-12-12 (auto)). Plik znacznika `.gate-logdir` zaczyna się od kropki, więc akcja go pomija (domyślnie bez plików ukrytych); to bez znaczenia. `cancelled()` po przekroczeniu `timeout-minutes`: dokumentacja GitHub („Workflow cancellation”) opisuje ponowną ocenę warunków `if` przy anulowaniu i 5 min na kroki z `always()`/`cancelled()`, ale nie mówi wprost o limicie joba; źródła społeczności mówią, że kroki `always()` biegną po limicie. Gwarancją zostaje AC4: bramka kończy się sama (najwyżej ok. 51 min), job ma błąd, a krok z `failure()` wysyła artefakt (założenie z Notes ticketu, 2026-12-12 (auto)).

## Verification

**Commands:**
- `pwsh -NoProfile -File tools/run-gates.ps1 -SelfTest` na kodzie z nowymi przypadkami i strażnikiem sprzed poprawki -- expected: `FAIL selftest edge-ansi-version-line` z brakującym `PASS npm-test-edge ` (czerwona asercja; zapis w Implementation Notes).
- `powershell -NoProfile -ExecutionPolicy Bypass -File tools/run-gates.ps1 -SelfTest` -- expected: `SELFTEST PASS (55 cases)` lub więcej, exit 0.
- `pwsh -NoProfile -File tools/run-gates.ps1 -SelfTest` -- expected: `SELFTEST PASS`, exit 0.
- `dotnet test tests/MediaStation.Core.Tests/MediaStation.Core.Tests.csproj --filter "Category!=Desktop&(FullyQualifiedName~CiWorkflowTests|FullyQualifiedName~ReleaseWorkflowTests|FullyQualifiedName~RunGatesScriptTests)"` -- expected: 0 failed (szybka pętla dev; pełny `dotnet test --filter "Category!=Desktop"` to krok `dotnet-test` bramki).
- `pwsh -NoProfile -File tools/run-gates.ps1 -Ref backlog-37` w tle, limit co najmniej 45 min, czekać na ostatnią linię -- expected: `GATE PASS`, `EDGE version=<wersja Edge z ALDER>`, `RUNNER vitest-edge ... failed=0`.
- Po bramce (ta sama gałąź, `web/node_modules` i `web/shell/dist` już są): w `web/`, w jednym poleceniu PowerShell `Remove-Item Env:\NO_COLOR, Env:\CLAUDECODE, Env:\AI_AGENT -ErrorAction SilentlyContinue; $env:FORCE_COLOR='1'; npm run test:edge -- --reporter=default *> "$env:TEMP\mediastation-briefs\backlog-37-edge-color.log"` (headless Edge na fixturach, AD-18, AD-19) -- expected: log ma znak 27 przed `EDGE version=`, a strażnik z poprawką (ta sama funkcja i wzorzec co w skrypcie, np. krótki `pwsh -Command` z dot-source fragmentu albo przypadek self-testu na tym pliku) znajduje wersję. Wynik w Implementation Notes.
- Każdy pełny bieg testów: całe wyjście do `%TEMP%\mediastation-briefs\backlog-37-dev-test-<k>.log`, ścieżka i nazwy czerwonych testów w planie.

**Live (not-applicable: live checks off):**
- Prawdziwy bieg `ci.yml` po pushu (strażnik na runnerze, artefakt przy czerwonym lub anulowanym jobie) -- `not-applicable`, powód `live checks off`; robi go Program Lead po merge, a przy `release.yml` to sprawdzenie użytkownika przy następnym wydaniu.

**Manual checks (if no CLI):**
- `git diff --stat` po każdej edycji plików CRLF: zmienione tylko własne linie (AGENTS.md, „Known pitfalls”).

## Auto Run Result

Dev stage (bmad-build-auto `37 full. Halt after planning.` continued at step 3 on the `ready-for-dev` plan), ALDER, 2026-12-12. Status: built. Code commit `b60f31dc485476502989b17d04e0e7190e2593a6`, baseline `8b959e9a2bc9418862b3f58bf07d4c0e26d1eb32`.

- Gate run 1: FAIL, only `TestWaitTests.AdvanceUntilAsync_fails_after_its_fake_time_limit_and_moves_the_clock_by_exactly_the_limit` (wall-clock `< 2 s`, took 2.35 s), not caused by this ticket: `DW-NEW-backlog-37-2` written and committed first. Log `backlog-37-dev-gate.log`.
- Gate run 2, same code: `GATE PASS`, `DOTNET passed=6439 failed=0 skipped=0`, `RUNNER vitest-edge passed=112 failed=0`, `EDGE version=159.0.4402.55`. Log `backlog-37-dev-gate-2.log`.
- Self-tests 55 cases PASS in pwsh 7 and Windows PowerShell 5.1; red assertion of `edge-ansi-version-line` on the old guard recorded in Implementation Notes.
- Deferred (medium): `DW-NEW-backlog-37-1` (two hung steps = 62.1 min on the runner, above the 60 min job limit; DW-410 stays open), `DW-NEW-backlog-37-2` (the flaky wall-clock test). DW-416 closed, DW-410 narrowed in `deferred-work.md`.
- Open for others: AD-20 update (the `failure() || cancelled()` deviation) is Winston's. Real CI and release runs are Program Lead and user checks.
- Decisions (auto): per-step limits 5 to 25 min with `-StepTimeoutMinutes` 30 as the upper bound; artifact step right after the gate in both workflows, name with `github.run_attempt`, `actions/upload-artifact@v7`; stub writes ESC through `[Console]::Out`; no separate `FORCE_COLOR` Edge run (diff does not touch `web/`); `timeout-minutes` unchanged (DW-410).