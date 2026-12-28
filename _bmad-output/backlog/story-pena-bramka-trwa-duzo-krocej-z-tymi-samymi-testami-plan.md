---
title: 'Pełna bramka trwa dużo krócej, z tymi samymi testami'
type: refactor
ticket: '67'
created: '2026-12-28'
status: built
baseline_revision: 'bdefa502d3cc0194f1c7b9b8448785f8f152ac4a'
route: full
route_source: pinned
risk: medium
review: thorough
review_source: pinned
lenses_ran: [blind-hunter, edge-case-hunter, verification-gap, intent-alignment, adversarial]
review_loop_iteration: 0
followup_review_recommended: false
context:
  - _bmad-output/backlog/story-pena-bramka-trwa-duzo-krocej-z-tymi-samymi-testami.md
  - _bmad-output/initiative-mediastation-mvp/architecture-mediastation/architecture-mediastation.md
warnings: []
deferred:
  - summary: >-
      DW-NEW-backlog-67-1: Dev i review nie mają reguły na zmianę tools/process-pool.ps1, a czas bramki w AGENTS.md jest nieaktualny.
    evidence: |-
      Reguła tools/ w _bmad/custom/bmad-build-auto.toml nie wymienia process-pool.ps1 ani run-pure-checks.ps1. AGENTS.md podaje czas bramki sprzed puli. To pliki kontekstu agentów (Process Lead).
  - summary: >-
      DW-552: Krótkie limity i trzymania self-testu live-run (4-6 s) biegną teraz obok innych biegów w puli (unverified).
    evidence: |-
      Lens intent-alignment przeglądu backlog-67. Biegi tego etapu są w ## Verification; przypadki z wpisu nie były czerwone w żadnym biegu, który skończył się przed handoffem.
  - summary: >-
      DW-NEW-backlog-67-2: Progi zegarowe ring-back (1250 ms) i fetch-interceptor (check-checks-module) biegną teraz pod obciążeniem puli (unverified).
    evidence: |-
      Niezależny review backlog-67 (A9, A10). Trzy biegi czystych checków i trzy biegi self-testów w puli były zielone.
  - summary: >-
      DW-NEW-backlog-67-3: Self-test run-gates.ps1 wypisuje SELFTEST PASS, gdy błąd przerywa pętlę przypadków.
    evidence: |-
      Zdarzenie w biegu starego kodu REQ-10 (backlog-67-dev-test-19.log): 3 linie przypadków zamiast 10 i PASS z kodem 0. Klasa xUnit self-testu liczy linie, więc bramka to łapie.
  - summary: >-
      DW-NEW-backlog-67-4: Przypadki limitu czasu całej bramki biegną automatycznie tylko w pwsh 7.
    evidence: |-
      Niezależny review backlog-67 (V2). Klasy xUnit uruchamiają self-test bramki tylko przez pwsh; w 5.1 dowodzi go ręczny -SelfTest (backlog-67-dev-test-2..5.log, obie edycje zielone).
---

<intent-contract>

## Intent

**Traces:** REQ-01, REQ-02, REQ-03, REQ-04, REQ-05, REQ-06, REQ-07, REQ-08, REQ-09, REQ-10

**Problem:** Pełna bramka trwa ok. 42 min na ALDER, bo jej kroki i biegi w krokach idą jeden po drugim. Gdy krok przekroczy limit czasu, a osierocony proces trzyma plik wyjścia, skrypt kończy się wyjątkiem i nie daje raportu.

**Approach:** Wspólna pula procesów uruchamia równolegle self-testy checków i czyste checki, z limitem według liczby procesorów i z raportem w stałej kolejności. Vitest uruchamia pliki L3 w kilku workerach, a jeden self-test dostaje zegar symulowany zamiast czekania na prawdziwy zegar. Limit czasu zatrzymuje całe drzewo procesów przez Job Object, a odczyt wyjścia nie zależy od tego, czy ktoś trzyma plik.

## Boundaries & Constraints

**Always:**
- Każdy przypadek, który biegł przed zmianą, biegnie po niej w tej samej edycji PowerShella i pod tą samą nazwą.
- Kolejność i format linii raportu, kody wyjścia, mutex, parametry `tools/run-gates.ps1` i `merge_checks` zostają. Kroki tabeli biegną w tej samej kolejności; `coverage-map` jest ostatni.
- Błąd nigdy nie znika: krok, którego wyjścia nie da się przeczytać, biegu bez wyniku i liczba wyników inna niż liczba biegów dają `FAIL`.
- Skrypty działają w Windows PowerShell 5.1 i w pwsh 7. Nowe pliki `.ps1` są w ASCII.

**Never:**
- Bez ponowienia, wyciszenia, `skip`, słabszej asercji, usuniętej edycji i wyboru kroków po zmienionych ścieżkach.
- Bez dłuższego limitu zegara ściany w teście bez pomiaru.
- Bez zmiany `src/`, `LimitMinutes`, wartości domyślnej `-StepTimeoutMinutes`, limitu joba CI i `tests/MediaStation.Core.Tests/RunGatesScriptTests.cs` (ticket 5.2). Wiersze `$stepTable` i `$pureCheckTable` zostają bajt w bajt.
- Bez zmiany plików `*.edge.test.ts` i `shell-steps.ts` (tickety 2.13, 3.8, 4.1) oraz `tools/cdp.mjs` i `tools/drift-probe-capture.mjs` (backlog-65).
- Bez zmiany `tools/probe-moonlight.ps1` (DW-639): pomiar pokazał, że pula jej nie wymaga.
- Bez zmiany architektury, `AGENTS.md`, skilli `fp-*`, `_bmad/custom` i `deferred-work.md` poza wpisami `DW-NEW-backlog-67-<k>`.
- Żaden etap nie uruchamia pełnej bramki (`tools/run-gates.ps1` bez `-SelfTest`).

## I/O & Edge-Case Matrix

| ID | Scenario | Input / State | Expected Output / Behavior | Error Handling |
|----|----------|--------------|---------------------------|----------------|
| REQ-04 | Limit z procesorów | 20 / 4 / 2 / 1 procesory | limit puli 10 / 2 / 1 / 1; workery L3 6 / 1 / 1 / 1 | limit 1 = biegi po kolei, jak dziś |
| REQ-04 | Mniejszy limit wymuszony | `MS_GATE_PARALLEL=2` na 20 procesorach | limit 2 | wartość większa od wyliczonej, zła lub pusta: limit wyliczony |
| REQ-05 | Wspólny zasób | dwa biegi z tą samą grupą | nigdy nie biegną razem | inne biegi idą dalej |
| REQ-06 | Czerwony bieg w puli | jeden z 14 czystych checków kończy się kodem 1 | `FAIL <check> [<edycja>]` z powodem i końcem logu, pozostałe `PASS`, `GATE FAIL` | wszystkie biegi kończą się mimo czerwonego |
| REQ-07 | Wyjścia równoległe | każdy bieg pisze własny znacznik | w logu biegu jest tylko jego znacznik | — |
| REQ-08 | Kolejność raportu | pierwszy bieg tabeli kończy się ostatni | linie są w kolejności tabeli | — |
| REQ-10 | Sierota | krok przekracza limit; pośrednik nie żyje, wnuk trzyma stdout kroku | `FAIL <krok>`, `timed out after ...`, wnuk nie żyje, następne kroki biegną, `GATE FAIL` | — |
| REQ-10 | Proces spoza drzewa | obcy proces trzyma plik wyjścia otwarty do zapisu | jak wyżej; log kroku ma tekst sprzed limitu | brak odczytu daje powód w linii `FAIL`, nie wyjątek |
| REQ-10 | Limit w puli | jeden czysty check wisi | `FAIL` tylko dla niego, limit liczony od startu jego procesu | — |
| REQ-10 | Wyjątek w ocenie kroku | kod oceny rzuca błąd | `FAIL <krok>` z treścią błędu, bramka idzie dalej | `GATE FAIL` |

</intent-contract>

## Code Map

Wiersze dotyczą `bdefa502`.

- `tools/run-gates.ps1` -- bramka. `Stop-OwnTree` :240, `Invoke-TimedChild` :260, `Read-LogText` :286, `Merge-StepLog` :292, `Get-VitestInventory` (odczyt :429), `Get-InventoryCounts` (odczyt :492), stuby kroków `Get-StubScript` :581, `Get-PureCheckSteps` :731, `Get-GateSteps` :757, `Invoke-GateStep` :853-1023, `Stop-LeftoverGrandchild` :1106, tabela przypadków self-testu od :1170, start dziecka przypadku :1309-1323, pętla kroków :1445.
- `tools/run-all-check-selftests.ps1` -- runner self-testów: własne kopie `Stop-OwnTree` :108 i `Invoke-TimedChild` :128, pętla :210-233, podsumowanie po niej. Nagłówek mówi, że biegi idą po kolei z powodu plików o stałych nazwach; takich plików już nie ma.
- `tools/check-netflix-dpad/steps-14-watch-keys.ps1` :370 -- prawdziwy `Stopwatch` w kroku 14f (przytrzymanie 1200 ms, odczyty do 4000 ms).
- `tools/check-netflix-dpad/helpers.ps1` -- 596 wierszy przy limicie 600; ASCII, bez BOM.
- `tools/check-watch-keys-prompt.ps1` -- ok. 25 przypadków z zaślepionym `Start-Sleep`, które czekają aktywnie na prawdziwy zegar: ok. 4 s na przypadek. Check biegnie w bramce 4 razy: 2 razy jako czysty check i 2 razy w `check-netflix-dpad -SelfTest`. Plik ładuje panel, poziomy i krok 14 od nowa w każdym przypadku (:504), więc nowa funkcja musi być w `helpers.ps1`.
- `web/vitest.edge.config.ts` -- `fileParallelism: false`. Czytają go też `tools/l3-mutation.test.mjs`, `tools/drift-probe-assess.mjs` i `web/page/edge/collect-fixture-cases.mjs`.
- `web/page/edge/harness.ts` -- tylko do odczytu. Każdy test ma własny Edge, port 0 i własny folder profilu, a lista procesów jest filtrowana po tym folderze. Pliki mogą więc biec obok siebie.
- `tests/MediaStation.Core.Tests/RunGatesSelfTestTests.cs` -- `MinimumCases = 55`; 6 części, najwyżej 3 naraz (DW-463).
- `tools/check-checks-module.ps1` :1731-1868 -- przypadki `selftest-runner-*`; kontrakt runnera, bez zmian.

Strażnicy tekstu, które muszą zostać zielone bez edycji:

- W `run-gates.ps1` zostają dosłownie: `$limitMinutes = [Math]::Min([double]$Step.LimitMinutes, $StepTimeoutMinutes)`, `'{0} {1} {2} s'`, dwa razy `the case "{1}" failed` oraz wiersz z `if ($row.Name -eq 'selftests')` i `Get-PureCheckSteps -TrxDir`.
- Obie tabele są literałami w `run-gates.ps1`; `tools/test-coverage-map.ps1` czyta je przez AST, a `CheckInventoryTests` jako tekst. `Get-GateMutex` też tam zostaje.
- W `run-gates.ps1` nie ma tekstu `check-<x>.ps1` ani `msedge`, nazwy funkcji lub zmiennej z `edge` ani `Remove-Item` w głównym ciele.
- `ConfigurationPlaceGuardTests` odrzuca w `vitest.edge.config.ts` (także w komentarzach) `mode:`, `apply:`, `command` i `import.meta.hot`.

## Tasks & Acceptance

**Execution:**
- [x] `tools/process-pool.ps1` -- nowy plik samych funkcji, ładowany przez `.` z obu skryptów: `Get-ParallelLimit`, `Invoke-ProcessPool`, `Stop-OwnTree`, `Read-SharedText` i typ Job Object (D1, D2) -- jedna kopia kodu zamiast dwóch; pulę można wywołać bez bramki
- [x] `tools/run-gates.ps1` -- użyć funkcji puli i usunąć własne kopie; `Merge-StepLog` i każdy odczyt `ReadAllText` pliku kroku przez odczyt współdzielony; ocena kroku w `try/catch`, który daje `FAIL`; `Invoke-GateStep` przyjmuje gotowy bieg; nowa `Invoke-PureSteps` uruchamia 14 czystych checków w puli i raportuje w kolejności tabeli; mapa grup w osobnej tabeli `$pureCheckGroups`; nagłówek opisuje nowy przebieg (D3) -- REQ-01, REQ-05..REQ-08, REQ-10
- [x] `tools/run-gates.ps1` (self-test) -- dodać przypadki `step-timeout-orphan`, `step-output-held`, `pure-report-order`, `pure-fail-among-parallel` (z kontrolą, że logi się nie mieszają) i `pure-timeout`; dzieci self-testu dostają `MS_GATE_PARALLEL=2` -- pokrycie macierzy w 5.1 i 7
- [x] `tests/MediaStation.Core.Tests/RunGatesSelfTestTests.cs` -- `MinimumCases` z 55 na 60 -- strażnik liczby przypadków
- [x] `tools/run-all-check-selftests.ps1` -- użyć puli i usunąć własne kopie; start od końca tabeli, raport w kolejności tabeli; `FAIL`, gdy liczba wyników różni się od liczby biegów; nagłówek opisuje nowy przebieg (D4) -- REQ-01, REQ-02, REQ-07
- [x] `tools/run-pure-checks.ps1` -- nowy skrypt dla dev: ładuje funkcje i tabele z `run-gates.ps1` przez AST i uruchamia zawsze całe 14 czystych checków przez `Invoke-PureSteps` do `-OutputDir`; bez filtra; nagłówek mówi, że nie zastępuje bramki scalenia ani CI -- dowód REQ-02 i REQ-05 bez pełnej bramki
- [x] `tests/MediaStation.Core.Tests/ProcessPoolScriptTests.cs` -- nowa klasa, każdy przypadek w 5.1 i 7: wyliczenie limitu, najwyżej N biegów naraz, grupa nigdy razem, kolejność wyników przy odwróconym starcie, wyjścia osobno, limit czasu z sierotą, bieg, który nie startuje, kolejność linii `run-all-check-selftests.ps1` na folderze z atrapami oraz wyjątek w ocenie kroku (`Invoke-GateStep` wczytana przez AST, z podstawioną `Get-CaseRecords`, która rzuca błąd) -- testy jednostkowe puli i ostatni wiersz macierzy
- [x] `tools/check-netflix-dpad/helpers.ps1` -- dodać `New-HoldClock`, która zwraca `[System.Diagnostics.Stopwatch]::StartNew()` -- punkt podmiany zegara
- [x] `tools/check-netflix-dpad/steps-14-watch-keys.ps1` -- w :370 użyć `New-HoldClock`; wartości 1200 i 4000 ms zostają -- żywy krok działa jak dziś
- [x] `tools/check-watch-keys-prompt.ps1` -- zegar symulowany: `Start-Sleep` dodaje swój czas, a każdy odczyt `ElapsedMilliseconds` dodaje 1 ms -- ok. 100 s mniej w każdym z 4 biegów
- [x] `web/vitest.edge.config.ts` -- zamiast `fileParallelism: false` dać `maxWorkers: Math.max(1, Math.min(6, Math.floor(availableParallelism() / 3)))`; poprawić komentarz -- REQ-01, REQ-04
- [x] `_bmad-output/backlog/story-pena-bramka-trwa-duzo-krocej-z-tymi-samymi-testami-plan.md` -- wpisać do `## Implementation Notes` zmierzone czasy obok oczekiwanych, wynik porównania nazw i dowód „czerwony na starym kodzie” dla obu przypadków REQ-10 (`step-timeout-orphan`: nie pokazany, patrz `## Implementation Notes`) -- REQ-09

**Acceptance Criteria:**
- REQ-01: WHEN pełna bramka biegnie na ALDER bez innej bramki, `run-gates.ps1` shall skończyć najwyżej po 20 min od startu do linii `GATE` (dowodzi bramka scalenia).
- REQ-02: WHEN zmieniony krok skończy bieg, zbiór nazw przypadków z bramki backlog-66 shall zawierać się w zbiorze po zmianie dla każdego runnera i każdej edycji, razem z `live-run`, `register-drift-probe-task`, `probe-moonlight` i `probe-tiles`, których inwentarz nie obejmuje.
- REQ-03: Diff ticketu shall nie zawierać ponowienia, `skip`, słabszej asercji, dłuższego limitu w teście ani wyboru kroków.
- REQ-04: WHEN maszyna ma 2 procesory, pula i Vitest shall uruchamiać jeden bieg naraz.
- REQ-05: WHILE bieg `check-log-append [5.1]` trwa, bramka shall nie uruchomić `check-log-append [7]`.
- REQ-06: IF bieg w puli jest czerwony, THEN raport shall podać check, edycję, powód i nazwę czerwonego przypadku.
- REQ-07: Plik wyjścia i log każdego biegu shall zawierać tylko wyjście tego biegu.
- REQ-08: WHEN `run-gates.ps1 -SelfTest` biegnie w 5.1 i w 7, wszystkie dotychczasowe 55 przypadków shall przejść bez zmiany ich oczekiwań.
- REQ-09: WHEN dev kończy pracę, plan shall podać zmierzony czas każdego zmienionego kroku obok oczekiwanego.
- REQ-10: IF krok bramki przekroczy limit czasu, THEN skrypt shall zatrzymać całe drzewo procesów kroku, dać `FAIL <krok>` z `timed out after ...`, uruchomić następne kroki i skończyć linią `GATE FAIL`, także gdy inny proces dalej trzyma plik wyjścia.

## Implementation Notes

Poprawki z niezależnego review, część 1 (`%TEMP%\mediastation-briefs\backlog-67-review-findings.md`, 2026-12-28 (auto); ran on ALDER). Wszystkie P1-P11 były zasadne; żadna nie jest odrzucona.

- P1: uchwyt procesu jest czytany zaraz po `Start-Process`, w tym samym `try` (w 5.1 późny odczyt gubił kod wyjścia).
- P2: błąd samej puli daje `FAIL` z jego treścią w każdym kroku bez wyniku; bramka kończy się raportem.
- P3: odczyt listy procesów ma limit 10 s; po nieudanym zatrzymaniu drzewa dziecko dostaje `Kill()`.
- P4: `finally` puli zatrzymuje i zamyka Job Object każdego żywego wpisu, także po końcu samego dziecka.
- P5: pliki `.out.tmp` i `.err.tmp` zostają, gdy log nie powstał w całości.
- P6: w `pure-report-order` marker pisze drugi bieg, a pierwszy czeka potem jeszcze 1 s.
- P7: dwa testy z limitem mają większy zapas (30 s zamiast 15 s). Wspólnego semafora z częściami self-testu nie ma, bo test czekałby na część, która trwa do 180 s. Testy czekające na limit są w klasie zagnieżdżonej `Limits`, żeby biegły równolegle i nie wydłużały `dotnet-test`.
- P8-P11: nowe testy `run-pure-checks.ps1` i drogi bez Job Object; linia `ended` ma wynik `PASS|FAIL` i test sprawdza jej moment; przypadek `no-host` sprawdza kolejność linii.
- Decyzje Leada: D1 limity zmienia tylko 5.2, który wchodzi przed tym ticketem; D2 i D3 to defer, jeżeli biegi są zielone; D4 przyjęte.

### Zmierzone czasy i wynik (2026-12-28, ALDER)

Czas biegu to czas trzymania mutexu przez jeden proces. „Przed” to bramka scalenia backlog-65.

| Krok | Przed [s] | Po [s] | Bieg |
| --- | --- | --- | --- |
| `dotnet-test` | 185 | 223 | 1 pełny bieg, 8309/8309 |
| `npm-test-edge` | 406 | 130, 125, 131 | 3 razy, 198/198 |
| `selftests` | 1345 | 277, 275, 280 | 3 razy, `SELFTESTS PASS` |
| 14 czystych checków (czas ściany) | ok. 656 | 201, 191, 210 | 3 razy, `PURE PASS` |

Szacunek całej bramki z tych czasów i z pozostałych kroków (ok. 40 s): ok. 870 s, czyli ok. 15 min zamiast ok. 42 min. Czas całej bramki i `GATE PASS` dowodzi bramka scalenia. `dotnet-test` jest dłuższy o ok. 40 s, bo ma nowe testy.

Mały limit (`MS_GATE_PARALLEL=2`, `VITEST_MAX_WORKERS=1` dla L3): self-testy 552 s, czyste checki 258 s, L3 496 s; wszystko zielone. Czas runnera CI będzie znany dopiero po wypchnięciu.

### REQ-10: co pokazał stary kod

Kopia `run-gates.ps1` i `process-pool.ps1` ze starymi `Stop-OwnTree`, `Read-LogText` i `Merge-StepLog` (`%TEMP%\mediastation-briefs\backlog-67-dev-work\oldcode\`).

- `step-output-held`: **czerwony** w obu edycjach (kod wyjścia 1; `backlog-67-dev-test-20.log` w 5.1, `-22.log` w 7). Stary odczyt rzuca `IOException`, a w raporcie nie ma `FAIL npm-test` ani `GATE FAIL`. Na nowym kodzie przypadek jest zielony w obu edycjach.
- `step-timeout-orphan`: **nie jest pokazany jako czerwony na starym kodzie**. W pierwszym biegu (`-19.log`, `-21.log`) kopia miała też stary `Read-LogText`, którego używa sam harness self-testu. Harness nie mógł odczytać pliku wyjścia swojego dziecka, bo trzymał go inny proces, przerwał pętlę na tym przypadku i mimo to wypisał `SELFTEST PASS` z kodem 0. To nie jest dowód. Powtórka z nowym odczytem w harnessie (logi 40 i 41) czekała na mutex i została zatrzymana na polecenie Leada (16:32) przed startem. Osobna sonda planu (`backlog-67-plan-work\job-probe.ps1`, D2) pokazała w obu edycjach, że sam odczyt drzewa nie zatrzymuje sieroty; to nie jest bieg tego przypadku. Na nowym kodzie przypadek jest zielony w obu edycjach.

### Porównanie nazw przypadków z bramką backlog-65

`names.mjs`; zbiór „po” w `backlog-67-dev-work\after\`.

| Runner | Przed | Po | Brakuje |
| --- | --- | --- | --- |
| selftest 5.1 / 7 | 2794 / 2794 | 2795 / 2795 | 0 |
| check 5.1 / 7 | 1042 / 1042 | 1043 / 1043 | 0 |
| node | 427 | 427 | 0 |
| vitest | 2869 | 2935 | 0 |
| vitest-edge | 187 | 198 | 0 |
| cztery skrypty spoza inwentarza, 5.1 / 7 | 561 / 561 | 561 / 561 | 0 |
| dotnet | 4868 | 4893 | 7 |

Siedem brakujących nazw `dotnet` (`RunGatesScriptTests` 4, `CiWorkflowTests` 2, `ReleaseWorkflowTests` 1) nie ma też na `master`: usunął je lub przemianował ticket 5.2. Ten ticket nie usuwa żadnego testu.

### Odstępstwa i zdarzenia

- Czasy biegów w puli bywały ujemne (`ExitTime` równe 1601, gdy proces nie skończył się jeszcze w pełni). Dotyczyło to sum w biegach `backlog-67-dev-test-6/7/8.log` i 4 wpisów w logach czystych checków; werdykty i kody wyjścia były dobre. Naprawione w `fd70bee1` z testem; po poprawce żaden log nie ma ujemnego czasu. Tych biegów nie powtarzano (decyzja Leada, 13:31).
- Ok. 08:39 dev uruchomił przez pomyłkę pełną bramkę (`-SelfTestList` bez `-SelfTest`). Czekała tylko na mutex i została zatrzymana po ok. 5 min; żaden krok nie biegł.
- Dodane testy poza planem: `web/page/edge/edge-workers.test.ts` (liczba workerów L3), testy z obu review w `ProcessPoolScriptTests.cs`, przypadek `hold-clock-of-the-helpers`.

## Plan Change Log

## Review Triage Log

### 2026-12-28 — Review pass

- verdicts: 29 findings — high 0, medium 8, low 18, false 2, maybe-false 1
- `[medium]` `[patch]` Runner self-testów nie drukował nic do końca puli — dodana linia `ended <check> [ed] <s> s` po każdym biegu (`OnEnd` puli); test klasy `ProcessPoolScriptTests` sprawdza te linie.
- `[medium]` `[reject]` `check-checks-module [5.1]` ma w puli 219 s przy limicie 300 s — limity należą do ticketu 5.2; sprawdzić po scaleniu `master` z 5.2 (zapisane pod `Open` w handoffie).
- `[low]` `[reject]` `run-pure-checks.ps1` nie ma testu — narzędzie dla dev; zmiana funkcji lub tabel bramki daje w nim głośny błąd, a test to więcej niż prosta poprawka.
- `[medium]` `[defer]` Dev i review nie mają reguły, która prowadzi do `run-pure-checks.ps1`; zmiana samego `process-pool.ps1` nie wymaga żadnego checku w `_bmad/custom/bmad-build-auto.toml`; czas bramki w `AGENTS.md` jest nieaktualny — to pliki kontekstu agentów (Process Lead); DW-NEW-backlog-67-1.
- `[low]` `[reject]` Po limicie CIM jest czytany przed zatrzymaniem Job Object — błędy CIM nie przerywają skryptu, więc zatrzymanie i tak następuje; odwrócenie kolejności psuje drogę zapasową.
- `[low]` `[reject]` Błąd Job Object jest cichy — zostaje raport dzięki odczytowi współdzielonemu; linia ostrzeżenia zmieniałaby format raportu (REQ-08).
- `[low]` `[reject]` Zabicie bramki z zewnątrz zostawia więcej dzieci — brak `KILL_ON_JOB_CLOSE` jest celowy (serwery kompilacji żyją dalej, D2).
- `[low]` `[patch]` Czas biegu rósł o czas oceny innych biegów w pętli puli — czas to teraz `ExitTime - StartTime` procesu (po limicie: zegar biegu).
- `[low]` `[reject]` Błędy niekończące w ocenie kroku nie dają `FAIL` — zachowanie sprzed ticketu.
- `[low]` `[patch]` Nagłówek runnera nie mówił, że self-testy biegną obok siebie i nie mogą dzielić folderów, portów ani nazw — dodane zdanie w nagłówku.
- `[low]` `[patch]` `MS_GATE_PARALLEL` nie ogranicza workerów L3 — nagłówek `run-gates.ps1` mówi teraz, że liczbę zmienia `VITEST_MAX_WORKERS`.
- `[low]` `[reject]` Raport nie ma czasu ściany bloków równoległych — REQ-08 zachowuje format raportu; `run-pure-checks.ps1` drukuje czas ściany.
- `[low]` `[patch]` Uchwyt procesu mógł być pusty przy przypisaniu do Job Object — dodany warunek `$null -ne $handle`.
- `[low]` `[patch]` Czas biegu obejmował czas czekania na ocenę (ta sama przyczyna co wyżej w lensie blind) — poprawione razem z nią.
- `[low]` `[patch]` `node --test` ma w puli własną równoległość, a komentarz mówił inaczej — poprawiony komentarz; zachowanie zostaje, bo pomiar planu był z nim.
- `[medium]` `[patch]` Równoległość runnera self-testów nie miała testu — nowy test `The_self_test_runner_runs_its_runs_at_once_and_the_lines_under_a_fail_are_those_of_that_run`.
- `[medium]` `[patch]` Ogon wyjścia pod `FAIL` w runnerze nie miał testu — ten sam nowy test sprawdza linie pod `FAIL`.
- `[medium]` `[patch]` Grupa `log-append-build` i `-ModulePath` czystego checku nie miały testu — nowy test `The_two_log_append_checks_of_the_gate_share_a_group_and_a_pure_check_gets_its_module_path`.
- `[low]` `[patch]` Zmienne środowiska biegu puli nie miały testu — sprawdzone w tym samym zestawie testów.
- `[medium]` `[patch]` Nieczytelny plik wyjścia (`FAIL` kroku) nie miał testu — nowy test `An_output_file_that_cannot_be_read_is_a_fail_of_the_step`.
- `[low]` `[reject]` `run-pure-checks.ps1` nie ma testu (to samo co w lensie blind).
- `[medium]` `[patch]` Prawdziwa `New-HoldClock` z `helpers.ps1` nie była wykonywana przez żaden test — nowy przypadek `hold-clock-of-the-helpers` w `tools/check-watch-keys-prompt.ps1`.
- `[false]` `[reject]` REQ-02 tylko częściowo, bo `tools/live-run.ps1` nie jest skrócony — sposób skrócenia wybiera plan; wymaganie dotyczy kompletu biegów, a ten jest zachowany.
- `[low]` `[patch]` `node --test` w puli ma własną równoległość — komentarz poprawiony (to samo co w lensie edge case).
- `[low]` `[patch]` Dwa osobne limity (`MS_GATE_PARALLEL` i `VITEST_MAX_WORKERS`) — opisane w nagłówku (to samo co w lensie blind).
- `[maybe-false]` `[defer]` Progi zegarowe self-testu `live-run` (4-6 s) biegną teraz obok innych biegów i mogą dać losową czerwień (średnia, jeśli prawda) — istniejący wpis DW-552; biegi tego etapu w `## Verification`.
- `[low]` `[reject]` `idle-facts-stream-session` widzi w puli więcej powłok — opisane w DW-512; znikający pid daje `NotFound`, który kod obsługuje.
- `[low]` `[reject]` `dotnet-test` jest wolniejszy (222 s zamiast 185 s) — to nowe wymagane testy; pula oszczędza dużo więcej.
- `[false]` `[reject]` `run-pure-checks.ps1` nie był żądany — `## Verification` wymaga biegów kroków czystych checków bez pełnej bramki.

## Independent review

Sesja `bmad-review` na ALDER (B760 Pro RS/D4), 2026-12-28 (auto). Część 1: diff `197dde1e..7a32bd47`, soczewki adversarial (16 ustaleń), verification-gap (7) i edge-case-hunter (10), razem 33. Część 2: `7a32bd47..fd70bee1` w `tools`, `tests` i `web`, bez nowego biegu soczewek. Commit `fdd94f4b` zmienia tylko dokumenty. Review nie uruchomił testów i nie zmienił kodu. Werdykt: żadna dalsza poprawka nie jest konieczna.

**Patch (P1-P11, w kodzie i sprawdzone).** Opis poprawek jest w `## Implementation Notes`.

| # | Ustalenia | Problem |
| --- | --- | --- |
| P1 | A1 | W 5.1 późny odczyt uchwytu gubił kod wyjścia. |
| P2 | A2 | Wyjątek puli kończył bramkę bez raportu. |
| P3 | A4, E1, E2 | Bez Job Object i bez listy procesów dziecko żyło dalej; zawieszone WMI blokowało pulę. |
| P4 | A16 | `finally` puli nie zamykał Job Object i pomijał potomków. |
| P5 | A3 | Pliki wyjścia były usuwane także po błędzie odczytu lub zapisu logu. |
| P6 | A12, E3 | `pure-report-order` czekał 60 s na 13 powłok. |
| P7 | A11, V7, E4, E5, E6 | Limity 15 s w nowych testach puli były za krótkie pod obciążeniem. |
| P8 | V1, A15 | `run-pure-checks.ps1` nie miał testu. |
| P9 | V3 | Droga bez Job Object nie miała testu. |
| P10 | V4, E10 | Linia `ended` nie miała wyniku, a test nie sprawdzał jej momentu. |
| P11 | V5 | `no-host` nie sprawdzał kolejności linii. |

Poprawka ujemnego czasu biegu (`fd70bee1`) jest prawidłowa.

**Zamknięte przez ticket 5.2.** D1 (A13, V6, E7): `check-checks-module` ma teraz limit 20 min, a w puli trwa w 5.1 190-209 s.

**Defer.**
- D2 (A8, E8): limit 6 s w `process-runner-call-limit` self-testu `live-run`; DW-552.
- D3 (A9, A10): progi 9 s i 1250 ms w czystych checkach; DW-NEW-backlog-67-2.
- D4 (V2): przypadki limitu całej bramki biegną automatycznie tylko w pwsh 7; DW-NEW-backlog-67-4.
- Z części 2: self-test bramki wypisuje `SELFTEST PASS`, gdy wyjątek przerywa pętlę przypadków. Wada jest starsza niż ticket; DW-NEW-backlog-67-3.

**Reject.**
- A5: brak Job Object jest cichy. Plan zostawia wtedy listę procesów, a P3 i P9 zamykają skutek.
- A6: bieg, który sam skończył się tuż po limicie, może dać `PASS`. Limit chroni przed zawieszeniem i nie mierzy czasu.
- A7: runner i krok `selftests` miały ten sam limit 30 min. Było tak przed ticketem, a po 5.2 krok ma 125 min.
- A14: `run-pure-checks.ps1` nie bierze mutexu. To decyzja planu: mutex trzyma wywołujący.
- E9: obie edycje mogą trafić na ten sam zwolniony port. Ten wyścig istniał już z każdym procesem maszyny, a grupa kosztowałaby ok. 95 s bramki.

**Dowody.**
- Nazwy przypadków, porównanie z backlog-66: `selftest`, `check`, `vitest`, `vitest-edge` i cztery skrypty spoza inwentarza mają 0 brakujących. Brakuje 7 nazw `dotnet` i 1 nazwy `node`. Nie ma ich też w scalonym `master` (`cfabc55f`), a gałąź nie zmienia tych plików. Ten ticket nie usuwa żadnego przypadku.
- Ręczne biegi `-SelfTest` (logi 2-5) mają po 30 linii `PASS selftest` na 30 przypadków części, więc wada DW-NEW-backlog-67-3 ich nie dotyczy.
- REQ-10 na starym kodzie: `step-output-held` jest czerwony w obu edycjach. `step-timeout-orphan` nie jest pokazany jako czerwony; logi 19 i 21 pokazują tylko wyjątek odczytu w harnessie.

**Decyzja (Ticket Lead, 2026-12-28 (auto)).** Trzy zielone biegi self-testów i czystych checków są na `2fc0e1eb`. Po poprawce czasu `fd70bee1` każdy z tych kroków ma jeden zielony bieg z `MS_GATE_PARALLEL=2`, a klasa `ProcessPoolScriptTests` ma 32/32. Pełny `dotnet test` i `run-gates.ps1 -SelfTest` nie biegły po tej poprawce. Lead przyjmuje ten stan: poprawka zmienia tylko pomiar czasu i czekanie na koniec procesu, a całość uruchamia bramka scalenia.

Żywe punkty: `not-applicable`, powód `live checks off`.

## Design Notes

### Pomiar na planie

Maszyna: ALDER (płyta B760 Pro RS/D4, i7-12700F, 20 wątków, 32 GB). „Przed” to bramka scalenia backlog-66 na `874bd92b`. Pomiary planu szły pod mutexem bramki 2026-12-28 na `687ae71f`; od tego commita do `bdefa502` zmieniły się tylko dokumenty.

| Bieg | Wynik | Log w `%TEMP%\mediastation-briefs\` |
| --- | --- | --- |
| self-testy i `node --test`, dzisiejszy kod, prototyp puli 10 | wszystkie zielone; 289,6 s (po kolei 1221 s) | `backlog-67-plan-test-1.log` |
| 14 czystych checków, dzisiejszy kod, pula 10 | wszystkie zielone; 219,3 s (po kolei 656 s) | ten sam |
| `check-watch-keys-prompt` z zegarem symulowanym | 73 przypadki zielone w każdej edycji; 13 s (5.1) i 9 s (7) zamiast 115 s i 111 s | `backlog-67-plan-test-2.log` |
| całe L3 z 6 workerami | 16 plików, 184 testy zielone; 140,3 s (po kolei 416 s) | `backlog-67-plan-test-3.log` |

Żaden bieg planu nie dał czerwonego testu. Jest to jeden bieg na wariant; trzy biegi z rzędu robi dev. Biegu wszystkich zmian razem nie ma: Ticket Lead zatrzymał go w kolejce do mutexu (07:35), zanim wystartował. Wiersze „szacunek” poniżej nie są więc zmierzone.

### Oczekiwany czas (REQ-09)

| Krok | Przed [s] | Po [s] | Podstawa |
| --- | --- | --- | --- |
| `dotnet-test` | 179 | ok. 200 | szacunek: 5 nowych przypadków self-testu i nowa klasa testów |
| `dotnet-list-desktop`, `npm-ci`, `npm-contracts`, `npm-build-shell`, `npm-typecheck`, `npm-test` | 34 | 34 | bez zmiany |
| `npm-test-edge` | 416 | ok. 140 | pomiar; dół wyznacza `shell-settings` (140 s pod obciążeniem) |
| `selftests` | 1221 | ok. 290 | pomiar; dół wyznacza `live-run [5.1]` (289,5 s w puli) |
| czyste checki (czas ściany) | 656 | ok. 200-220 | pomiar 219 s; dół wyznacza `check-checks-module [5.1]` |
| `coverage-map` | 7 | 7 | bez zmiany |
| **Cała bramka** | **ok. 2520** | **ok. 890, czyli 15 min** | suma |

Liczby prowadzą do progu 20 min. Przy maszynie wolniejszej o 30% wychodzi ok. 19,3 min, więc zapas jest, ale nie na drugi ciężki proces obok.

Runner z 2 procesorami ma limit 1, więc nie zyskuje na równoległości i nie traci. Zyskuje na zegarze symulowanym: ok. 4 × 105 s, czyli ok. 7 min. Czasy zielonego biegu 51861799793: `dotnet-test` 463 s, `npm-test-edge` 487 s, `selftests` 1597 s. W czerwonym biegu 52231283453 runner był wolniejszy: 711 s, 632 s, a 58 biegów self-testów zajęło 1535 s, zanim `node --test` trafił na limit 1800 s. Po zmianie te 58 biegów to ok. 1325 s, a `selftests` ok. 1650 s (szacunek). To dalej blisko limitu 1800 s, więc limit z ticketu 5.2 jest potrzebny.

### D1. Pula procesów

- `Get-ParallelLimit` = `max(1, floor(procesory / 2))`. `MS_GATE_PARALLEL` może limit tylko obniżyć. To jest sposób wymuszenia małego limitu z REQ-04, bez nowego parametru bramki.
- `Invoke-ProcessPool` przyjmuje listę biegów w kolejności raportu (program, argumenty, folder, pliki wyjścia i błędów, limit czasu, grupa) i limit. Oddaje wynik do potoku, gdy tylko wszystkie wcześniejsze biegi listy są gotowe. Wywołujący drukuje więc na bieżąco i w stałej kolejności.
- Limit czasu biegu liczy się od startu jego procesu, nie od wejścia do kolejki.
- Biegi w puli nie tworzą własnej równoległości: dzieci puli z więcej niż jednym biegiem dostają `MS_GATE_PARALLEL=1` i `VITEST_MAX_WORKERS=1`. Pomiar `selftests` też miał L3 z jednym workerem w `node --test`. Samodzielny krok `selftests` bramka uruchamia bez tych zmiennych.
- `PSModulePath` jest zmieniany tylko na czas startu dziecka, jak dziś (DW-182). `finally` zatrzymuje dzieci, które jeszcze żyją.
- Pojedynczy krok bramki to ta sama funkcja z jednym biegiem.

### D2. Limit czasu i osierocone procesy (REQ-10)

Sonda planu odtworzyła błąd z CI w obu edycjach (`%TEMP%\mediastation-briefs\backlog-67-plan-work\job-probe.ps1`; kilka sekund, bez testów repozytorium, więc bez mutexu). Dziecko uruchamia pośrednika, pośrednik uruchamia wnuka i kończy się. Dzisiejszy odczyt drzewa nie widzi wnuka, wnuk żyje i trzyma odziedziczony stdout, a `ReadAllText` rzuca `being used by another process`. Dwie poprawki działają niezależnie i są potrzebne obie:

1. **Zatrzymanie drzewa.** Zaraz po starcie dziecko trafia do Job Object, a potomkowie wchodzą do niego sami. Po limicie `TerminateJobObject` zatrzymuje też sieroty (sonda: wnuk nie żyje w 5.1 i 7). `Add-Type` kosztuje 0,1-0,35 s i jest wykonywany raz, przed pierwszym startem. Lista procesów zostaje jako druga droga dla dziecka uruchomionego przed przypisaniem: odczyt powtarza się, aż nie ma nowych potomków, najwyżej 5 s. Błąd utworzenia Job Object nie przerywa kroku; zostaje wtedy sama lista.
2. **Odczyt.** Pliki wyjścia są czytane przez `FileStream` z `FileShare.ReadWrite | Delete` (sonda: tekst odczytany mimo trzymanego pliku). `Merge-StepLog` nie rzuca wyjątku; nieudany odczyt trafia do powodu linii `FAIL`.

Job Object ma flagę `JOB_OBJECT_LIMIT_BREAKAWAY_OK`, bo `NewSupervisorProcess` startuje z `CREATE_BREAKAWAY_FROM_JOB` i bez tej flagi dostałby odmowę. Nie ma `KILL_ON_JOB_CLOSE`: po zwykłym końcu kroku serwery kompilacji żyją dalej, jak dziś.

Dowód „czerwony na starym kodzie”: dev uruchamia przypadki `step-timeout-orphan` i `step-output-held` na starych `Stop-OwnTree`, `Read-LogText` i `Merge-StepLog` (tymczasowo przywróconych) i zapisuje czerwony wynik w obu edycjach. W `step-output-held` plik trzyma osobny proces uruchomiony przez self-test, więc zatrzymanie drzewa go nie usuwa. Ten przypadek sprawdza sam odczyt.

### D3. Czyste checki w bramce

Nazwy kroków, limity, logi i linie raportu zostają. Pula startuje w kolejności tabeli, więc najdłuższy `check-checks-module` rusza pierwszy. Ocena, zapis do `cases.jsonl` i wydruk biegną w procesie bramki, po jednym kroku. Czas w linii to czas własny biegu, dlatego suma linii jest teraz większa od czasu ściany.

### D4. Runner self-testów

Najdłuższe biegi (`node --test`, `probe-tiles`, `live-run`) stoją na końcu tabeli. Start od końca puszcza je pierwsze i nie wymaga ręcznej listy czasów. Nowy check wchodzi sam, jak dziś. Liczba sekund w `SELFTESTS` zostaje sumą czasów biegów.

### Wspólne zasoby (REQ-05)

| Zasób | Kto | Decyzja |
| --- | --- | --- |
| `bin`/`obj` konfiguracji Release | `check-log-append` w 5.1 i 7 buduje ten sam projekt | grupa `log-append-build`: po kolei |
| `bin\Debug` | `live-run` czyta (`dotnet test --no-build`), `dotnet-test` pisze | osobne kroki, które nie biegną razem; bez grupy |
| `web/page/dist` | L3 w `node --test` buduje pakiet strony (DW-533) | jeden bieg `node --test` w kroku i brak innego pisarza w puli; bez grupy |
| powłoki całej maszyny | `idle-facts-stream-session` (DW-512) | nie da się go oddzielić grupą od obcych sesji; znikający pid jest obsłużony; zielony w puli |
| progi 4-6 s | `live-run` (DW-552) | zielony w puli 10 w obu edycjach; bez zmiany |
| procesy atrapy | `probe-moonlight` (DW-639) | liczy dzieci własnej atrapy; zielony w puli; bez zmiany |
| pliki o stałych nazwach, porty, mutexy, `%LOCALAPPDATA%\MediaStation` | self-testy i czyste checki | foldery z GUID, port 0 albo nazwy własne biegu; bez grupy |
| profil, port i procesy Edge | pliki L3 | własne na test (`harness.ts`); bez grupy |

Jeżeli dev dostanie czerwień tylko w puli, nie podnosi limitu w teście. Najpierw szuka wspólnego zasobu i daje grupę z powodem w tej tabeli. Gdy przyczyną jest samo obciążenie, obniża dzielnik limitu i zapisuje nowy czas kroku.

### Odrzucone

- Czyste checki obok `selftests`: razem dają większe obciążenie `live-run`, a próg jest osiągnięty bez tego.
- Podział `live-run` lub `check-checks-module`: duży diff, próg jest osiągnięty bez tego.
- Usunięcie powtórzonych biegów `check-watch-keys-prompt`: łamie REQ-02.
- Jeden Edge na wiele testów: osłabia izolację.
- Zmiana zamykania Edge w `harness.ts`. W `website` 6 z 7 zamknięć czekało ok. 6,5 s na koniec procesu Edge; przyczyny plan nie ustalił. Z 6 workerami ten plik trwa 53 s i nie wyznacza czasu kroku (140 s), więc zmiana nie skróciłaby bramki.

### Decyzje (2026-12-28 (auto))

- Limit puli to połowa procesorów, a L3 najwyżej 6 workerów. Pomiar obu wariantów jest zielony.
- `MS_GATE_PARALLEL` tylko obniża limit. Bramka scalenia i CI go nie ustawiają.
- `run-pure-checks.ps1` uruchamia zawsze komplet, więc nie jest sposobem wyboru części bramki (AD-20).
- Krok `npm-test-edge` ma limit w konfiguracji Vitest, nie w argumentach kroku, bo wiersze tabeli się nie zmieniają.
- REQ-10 używa Job Object, bo sama lista procesów nie widzi sieroty.

### Ryzyka

- **Cicha utrata testu.** Chroni przed nią porównanie nazw, a nie liczb, strażnik liczby wyników i `MinimumCases`.
- **Losowa czerwień pod obciążeniem.** Chronią przed nią trzy zielone biegi z rzędu na jednym commicie. Pomiar na planie był jeden.
- **`check-checks-module [5.1]`** trwał w puli 219 s przy limicie 300 s. Ticket 5.2 podnosi ten limit do 20 min, dlatego powinien wejść przed bramką scalenia tego ticketu albo Lead decyduje inaczej.
- **Runner CI.** Jego czas będzie znany dopiero po wypchnięciu. Limit 1 jest dowiedziony przez wyliczenie limitu, biegi z `MS_GATE_PARALLEL=2` i L3 z jednym workerem.

## Verification

Zasady biegów: mutex `Local\MediaStation.Gate` trzyma jeden proces PowerShella w tle przez jeden bieg, ok. 10 min lub krócej, i zwalnia go między biegami. Przed każdym biegiem dev czyta kolejkę swojej sesji i `.leads/gate-priority.md`. Wszystkie biegi oznaczone „3 razy” idą z rzędu na tym samym commicie; czerwień zaczyna liczenie od nowa.

**Commands:**
- `dotnet test --filter "Category!=Desktop"` -- expected: kod 0; nowe testy puli są zielone; nazwy z `dotnet.jsonl` backlog-66 są w wyniku
- `powershell -NoProfile -ExecutionPolicy Bypass -File tools/run-gates.ps1 -SelfTest` -- expected: `SELFTEST PASS (60 cases)`
- `pwsh -NoProfile -File tools/run-gates.ps1 -SelfTest` -- expected: `SELFTEST PASS (60 cases)`
- `pwsh -NoProfile -File tools/run-all-check-selftests.ps1 -OutputDir <folder>` (3 razy) -- expected: `SELFTESTS PASS`, ok. 290 s czasu ściany
- `pwsh -NoProfile -File tools/run-pure-checks.ps1 -OutputDir <folder>` (3 razy; `check-checks-module` z `-NoDesktop` z tabeli) -- expected: 14 linii `PASS`, ok. 200-220 s
- te same dwa skrypty z `MS_GATE_PARALLEL=2` (po 1 razie) -- expected: wszystko zielone; szacunek ok. 9 min i ok. 4 min
- w `web/`: `npm run contracts`, `npm run typecheck`, `npm test` -- expected: kod 0
- w `web/`: `npm run build:shell`, potem `npm run test:edge` (3 razy) -- expected: 184 testy zielone, ok. 140 s
- w `web/`: `npm run test:edge` z `VITEST_MAX_WORKERS=1` (1 raz) -- expected: 184 testy zielone, ok. 7 min
- `node <names.mjs> <folder bramki backlog-66> <folder po zmianie>` -- expected: `missing 0` w każdym wierszu, który dotyczy zmienionego kroku. Skrypt: `%TEMP%\mediastation-briefs\backlog-67-plan-work\names.mjs`; „przed”: `%TEMP%\mediastation-briefs\backlog-66-merge-gate\`

Zbiory „przed” (liczba nazw): dotnet 4868, vitest 2869, vitest-edge 184, node 394, selftest 2794 w każdej edycji, check 1042 w każdej edycji, cztery skrypty spoza inwentarza razem 561 w każdej edycji.

**Dowodzi bramka scalenia (Backlog Lead), nie dev:**
- czas ściany najwyżej 20 min i `GATE PASS`
- `coverage-map` zielony
- porównanie całego `<LogDir>\inventory` z backlog-66 tym samym skryptem: `missing 0`

**Live (not-applicable: live checks off):**
- krok 14f `tools/check-netflix-dpad.ps1` na prawdziwym odtwarzaniu: przytrzymanie prawej trwa 1200 ms, a seria odczytów kończy się po 4000 ms, jak przed zmianą -- `not-applicable`, powód `live checks off`

### Biegi (maszyna ALDER)

Komenda każdego biegu jest w `%TEMP%\mediastation-briefs\backlog-67-dev-work\runs.txt`; logi w `%TEMP%\mediastation-briefs\`. Bieg przed scaleniem `master`: `dotnet test` na `1fc9dd60`, 09:11, kod 0, 222 s, 8222/8222 (`backlog-67-dev-test-1.log`). Czerwone biegi w tabeli to tylko stary kod (REQ-10); żaden test na nowym kodzie nie był czerwony. Live: `not-applicable`, `live checks off`.

| Start | Commit | Kod | s | Bieg | Log |
| --- | --- | --- | --- | --- | --- |
| 11:25:05 | 2fc0e1eb | 0 | 186 | run-gates -SelfTest [5.1] 1/2 | `backlog-67-dev-test-2.log` |
| 11:28:11 | 2fc0e1eb | 0 | 166 | run-gates -SelfTest [5.1] 2/2 | `backlog-67-dev-test-3.log` |
| 11:30:57 | 2fc0e1eb | 0 | 211 | run-gates -SelfTest [7] 1/2 | `backlog-67-dev-test-4.log` |
| 11:34:28 | 2fc0e1eb | 0 | 183 | run-gates -SelfTest [7] 2/2 | `backlog-67-dev-test-5.log` |
| 11:37:31 | 2fc0e1eb | 0 | 237 | dotnet test (after review patches) | `backlog-67-dev-test-23.log` |
| 12:24:54 | 2fc0e1eb | 0 | 277 | run-all-check-selftests 1/3 | `backlog-67-dev-test-6.log` |
| 12:29:31 | 2fc0e1eb | 0 | 275 | run-all-check-selftests 2/3 | `backlog-67-dev-test-7.log` |
| 12:34:06 | 2fc0e1eb | 0 | 280 | run-all-check-selftests 3/3 | `backlog-67-dev-test-8.log` |
| 12:38:46 | 2fc0e1eb | 0 | 201 | run-pure-checks 1/3 | `backlog-67-dev-test-9.log` |
| 12:42:07 | 2fc0e1eb | 0 | 191 | run-pure-checks 2/3 | `backlog-67-dev-test-10.log` |
| 13:28:45 | 2fc0e1eb | 0 | 210 | run-pure-checks 3/3 | `backlog-67-dev-test-11.log` |
| 13:48:39 | fd70bee1 | 0 | 201 | dotnet test ProcessPoolScriptTests (time repair) | `backlog-67-dev-test-31.log` |
| 14:48:30 | fd70bee1 | 0 | 552 | run-all-check-selftests MS_GATE_PARALLEL=2 | `backlog-67-dev-test-12.log` |
| 14:57:57 | fd70bee1 | 0 | 258 | run-pure-checks MS_GATE_PARALLEL=2 | `backlog-67-dev-test-13.log` |
| 15:02:15 | fd70bee1 | 0 | 26 | web contracts, typecheck, test | `backlog-67-dev-test-14.log` |
| 15:14:02 | fd70bee1 | 0 | 130 | npm run test:edge 1/3 | `backlog-67-dev-test-15.log` |
| 15:26:46 | fd70bee1 | 0 | 125 | npm run test:edge 2/3 | `backlog-67-dev-test-16.log` |
| 15:38:27 | fd70bee1 | 0 | 131 | npm run test:edge 3/3 | `backlog-67-dev-test-17.log` |
| 15:42:50 | fd70bee1 | 0 | 496 | npm run test:edge VITEST_MAX_WORKERS=1 | `backlog-67-dev-test-18.log` |
| 15:51:06 | fd70bee1 | 0 | 35 | old code of REQ-10 [5.1] part 5 | `backlog-67-dev-test-19.log` |
| 15:51:42 | fd70bee1 | 1 | 62 | old code of REQ-10 [5.1] part 6 | `backlog-67-dev-test-20.log` |
| 15:52:43 | fd70bee1 | 0 | 37 | old code of REQ-10 [7] part 5 | `backlog-67-dev-test-21.log` |
| 15:53:20 | fd70bee1 | 1 | 71 | old code of REQ-10 [7] part 6 | `backlog-67-dev-test-22.log` |

## Auto Run Result

Status: built

**Zmiana.** Bramka i runner self-testów uruchamiają swoje dzieci w puli (`tools/process-pool.ps1`), 14 czystych checków i self-testy biegną równolegle, L3 ma do 6 workerów, a limit czasu kroku zawsze kończy się raportem (Job Object, odczyt współdzielony). Gałąź ma `master` do `cfabc55f` (z 5.2: jego limity i testy).

**Pliki.**
- `tools/process-pool.ps1` — nowy: pula, zatrzymanie drzewa, odczyt współdzielony.
- `tools/run-gates.ps1` — pula, `Invoke-PureSteps`, nowe przypadki self-testu.
- `tools/run-all-check-selftests.ps1` — pula, linie `ended`.
- `tools/run-pure-checks.ps1` — nowy: czyste checki bez pełnej bramki.
- `tools/check-watch-keys-prompt.ps1`, `tools/check-netflix-dpad/helpers.ps1`, `steps-14-watch-keys.ps1` — zegar podmienialny w teście.
- `web/vitest.edge.config.ts`, `web/page/edge/edge-workers.test.ts` — workery L3.
- `tests/MediaStation.Core.Tests/ProcessPoolScriptTests.cs`, `RunGatesSelfTestTests.cs` — testy.

**Review.** Review w przebiegu: 29 ustaleń, 15 patch, 2 defer, 12 reject (`## Review Triage Log`). Niezależny review, część 1: P1-P11 zastosowane (`## Implementation Notes`). Część 2 sprawdziła te poprawki i nie wymaga dalszych (`## Independent review`), więc `followup_review_recommended: false`.

**Ryzyka pozostałe.** Czas całej bramki i runner CI nie są zmierzone. `step-timeout-orphan` nie jest pokazany jako czerwony na starym kodzie. Progi zegarowe pod obciążeniem puli (DW-552, DW-NEW-backlog-67-2).

`bmad-build-auto` jest przestarzały na rzecz `bmad-agent-dev` w trybie auto.
