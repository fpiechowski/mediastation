---
title: 'Adversarial review: bramka, CI i mapa po epic-bramka-i-ci (AD-18–AD-22, aktualizacja 2026-12-03)'
target: ../architecture-mediastation.md
scope: 'AD-18, AD-19, AD-20, AD-21, AD-22 po aktualizacji 2026-12-03 (git diff spine’u) i trzy ADR: tools/adr-gate-fails-on-any-skipped-test-including-explicit.md, tools/adr-gate-nodesktop-skips-headless-edge-cases.md, tools/adr-release-tests-in-default-configuration.md'
context: [tools/run-gates.ps1, tools/check-checks-module.ps1, tools/run-all-check-selftests.ps1, tools/check-netflix-pause.ps1, tools/check-smoke.ps1, .github/workflows/ci.yml, .github/workflows/release.yml, _bmad/custom/fp-lead-core.toml, .agents/skills/fp-lead-core/references/ticket-builds.md, src/MediaStation.App/MediaStation.App.csproj, web/package.json, tests/MediaStation.Core.Tests/RunGatesScriptTests.cs, tests/MediaStation.Core.Tests/RunGatesSelfTestTests.cs, tests/MediaStation.Core.Tests/CiWorkflowTests.cs, tests/MediaStation.Core.Tests/ReleaseWorkflowTests.cs, tests/MediaStation.Core.Tests/CheckInventoryTests.cs, _bmad-output/initiative-headless-tests/tickets/*/epic-*.md, _bmad-output/initiative-mediastation-mvp/deferred-work.md (DW-407, DW-409, DW-410, DW-413, DW-416–DW-419)]
date: '2026-12-03'
lens: 'Przeciwnik: dwie jednostki o poziom niżej, każda zgodna z każdym AD co do litery, a mimo to niezgodne ze sobą (kształt wspólnych danych, dwóch właścicieli jednej encji, sprzeczne ścieżki zmiany stanu)'
---

# Adversarial review: bramka, CI i mapa po epic-bramka-i-ci

Maszyna: ran on ALDER (`COMPUTERNAME` `ALDER`, płyta `B760 Pro RS/D4`). Recenzja tylko czyta. Nie uruchomiła bramki, aplikacji, Edge ani żadnego `tools/check-*`. Jedyny zapis to ten plik.

Jednostki o poziom niżej to prace, które zmienią bramkę niezależnie, często w równoległych worktree (od 2026-12-02 nic nie ogranicza liczby buildów naraz):

- **MAP**: epic-mapa-pokrycia (test mapy jako ostatni krok, pozycje `desktop:`, inwentarz w `-LogDir`);
- **L3**: epic-kontrakt-strony-headless (`npm run test:edge`, wspólny wybór celu CDP z DW-409, powrót 7 przypadków `fetch-interceptor-live*`);
- **CI**: ticket po odbiorze U1 i U2 (DW-410 limit joba, DW-413 kolejność `npm ci`, DW-416 artefakt, DW-417 `concurrency`);
- **DW418**: ticket starych plików;
- **DW407** i **DW419**: tickety strażników (`DesktopTraitGuardTests`, lista `-NoDesktop`);
- **LIVE**: epic-zywy-bieg-raz-na-epike (`tools/live-run.ps1`, L5);
- **LUKI**: epic-luki-mapy.

## Werdykt

**Spine po aktualizacji jest spójny dla dzisiejszej bramki, ale nie dla prac, które ją zmienią: jedna dziura critical (nikt nie dodaje protokołu `STEP` do checków) i trzy high (scalenie bez bramki na wyniku, pominięcia poza xUnit, inwentarz bez źródła dla self-testów i czystych checków) trzeba zamknąć przed inception MAP.** Razem: 1 critical, 3 high, 7 medium, 3 low.

## Podsumowanie

| # | Tier | Para jednostek | Dziura | Reguła zamknięcia (skrót) |
| --- | --- | --- | --- | --- |
| K1 | critical | MAP × LIVE × LUKI | Żaden z 35 checków nie ma `$Steps` ani linii `STEP`; trzy epiki wykluczają zmianę checków | Właściciel protokołu kroków: MAP, w tym samym tickecie co pozycje; test L4 deklaracja = linie |
| H1 | high | dowolne dwa tickety równolegle (np. DW407 × MAP) | `merge_checks` biegną na gałęzi, scalenie `--no-ff` bez bramki na wyniku | Bramka na drzewie, które zawiera bieżący `master` |
| H2 | high | L3 × skrypt bramki; L3 × port 9228 | `skipped=0` liczy tylko TRX; Vitest, `node --test`, linie `SKIP` checków dają zieleń | Linia liczb z `skipped` dla każdego runnera; port zajęty = FAIL |
| H3 | high | MAP × L3 × autorzy self-testów | Runner `selftest:` nie ma inwentarza, formaty przypadków są różne, czysty check nie ma runnera | Jedna linia przypadku `CASE …`, plik `inventory\cases.jsonl`, runner `check` |
| M1 | medium | MAP × L3 × DW419 | `$desktopCases` ma trzech czytelników i dwóch pisarzy; licznik liczy Edge jako pulpit | Dwie listy, dwa liczniki, test mapy czyta tylko listę pulpitu |
| M2 | medium | CI × L3 × każdy nowy check z `-SelfTest` | Limit joba liczy jeden zawieszony krok; bramka rośnie po < 1 min bez zapisu | Budżet całej bramki w skrypcie; limit joba z niego; przyrost na epikę |
| M3 | medium | L3 × MAP × `RunGatesScriptTests` | `Invoke-EdgeStep` i `Invoke-MapStep` są poza mechaniką kroku; test zabrania `msedge` w skrypcie | Oba kroki jako wiersze tabeli; wersję Edge pisze harness |
| M4 | medium | CI (DW-417) × CI (DW-413) × `CiWorkflowTests` | `cancel-in-progress` łamie „każdy commit na `master`”; grupa per ref wymaga zakazanego `${{` | Grupa `ci-${{ github.ref }}`, anulowanie poza `master` |
| M5 | medium | CI (DW-416) × DW418 × MAP | Artefakt z `-LogDir` przy „tylko `-Ref`” i bez wyrażeń; dwie dozwolone formy DW-418 | Jeden układ `-LogDir`, ścieżka w `RUNNER_TEMP`, `if-no-files-found: error` |
| M6 | medium | LIVE × MAP × bramka nocą | L5 nie daje linii `STEP`; żywy bieg nie bierze mutexu, port 9228 wspólny | Źródło wyniku L5 z TRX i linii przypadku; mutex dla L5; port 0 |
| M7 | medium | ticket shella × `release.yml` | Lista form zależności od konfiguracji za wąska; bramka nie buduje shella `Release` | Szersza lista, strażnik L0, krok `npm-build-shell` |
| L1 | low | Epic Lead bez limitu × `-MutexWaitMinutes 120` | `FAIL gate-mutex` jako czerwień ticketu | `gate-mutex` = `could-not-run` |
| L2 | low | CI (czerwień U1) × MAP × `live_run = false` | Cecha `Desktop` usuwa klasę z każdego biegu bez decyzji | Lista `ForcedDesktop`, decyzja epiki |
| L3x | low | MAP × ticket z `[Theory]` albo `DisplayName` | Id `dotnet` kontra `testName` TRX | Nazwa z `TestMethod`, teoria = wszystkie wiersze |

## K1 (critical): nikt nie dodaje `$Steps` i linii `STEP` do żywych checków

**Jednostki.** MAP („Boundaries: Nie: zmiana kroków istniejących checków”) × LIVE (Boundaries: skrypt biegu, flow, AGENTS.md, toml) × LUKI („Nie: zmiana samych checków”).

**Zderzenie.** Dziś żaden z 35 plików `tools/check-*.ps1` nie ma literału `$Steps` ani linii `STEP` (grep na `master`). AD-22 mówi: „Check bez kroków ma jeden krok `all`”. MAP spełnia AD-22 co do litery: każdy żywy check dostaje pozycję `<check>#all` ze statusem `live-only` i powodem. Test mapy jest zielony, `MAP gap=0`, a Done when 1 inicjatywy wygląda na spełnione. LIVE też spełnia AD-22: skrypt czyta tylko linie `STEP`, a check bez linii daje `could-not-run` z powodem `no-step-line`. Każda pozycja L7 każdego biegu ma więc `could-not-run`. AD-21 daje 3 próby, potem `needs-user`. Od `live_run = true` żadna epika nie idzie do odbioru (AD-22: odbiór po zielonym biegu). Do tego jedno `id` `check-netflix-dpad#all` łączy 17 kroków, więc C5 (powrót tego samego `id`) traci rozdzielczość. `$ExcludedSteps` stoi dziś w `check-audio-tiles`, `check-dpad-verdict` i `check-netflix-dpad`; AD-22 mówi, że znika, a LIVE (Done when 4) zmienia tylko regułę w AGENTS.md. Właściciela nie ma.

**Tekst AD (AD-22, „Protokół kroków”):**

> - **Właściciel protokołu:** deklarację `$Steps` i linie `STEP` w istniejącym żywym checku dodaje epic-mapa-pokrycia, w tym samym tickecie co pozycje mapy tego checku. `$ExcludedSteps` tego checku znika w tym samym tickecie.
> - Krok `all` wolno tylko checkowi, który nie ma osobnych kroków w swoim wyniku. Check z numerowanymi krokami (np. `check-netflix-dpad`) deklaruje je.
> - Test L4 sprawdza każdy check z `$Steps`: na biegu `-SelfTest` z fałszywymi faktami check wypisuje dokładnie jedną linię `STEP` na każdy zadeklarowany krok i żadnej innej.

## H1 (high): scalenie bez bramki na scalonym drzewie

**Jednostki.** Dowolne dwa tickety w równoległych worktree. Przykłady: DW407 albo ticket po czerwieni U1 (AD-20: „czerwień tam daje wpis DW i cechę `Desktop`”) dodaje cechę klasie, a ticket MAP w tym samym czasie dodaje pozycje `desktop:` dla dzisiejszych 10 klas. Albo: ticket z nowym checkiem `-SelfTest` (reguła AST wciąga go do kroku `selftests`) i ticket MAP z regułą inwentarza dla self-testów.

**Zderzenie.** `merge_checks` biegną „in the worktree” na gałęzi, a potem Lead robi `git merge --no-ff` w głównym checkoutcie (`fp-lead-core`, `references/ticket-builds.md`). Konflikt tekstowy daje re-drive. Brak konfliktu tekstowego daje scalenie, którego wyniku żadna bramka nie widziała. Każda gałąź jest zielona, a `master` po obu scaleniach jest czerwony (klasa `Desktop` bez pozycji `desktop:`). Czerwień widzi dopiero bramka następnego, niewinnego ticketu albo CI po pushu użytkownika. AD-22 („zielony bieg na SHA, który zawiera ostatnie scalenie”) wymaga tego SHA tylko od żywego biegu, a nie od L0–L4.

**Tekst AD (AD-20, nowy punkt „Bramka na wyniku scalenia”):**

> - Lead scala gałąź tylko wtedy, gdy jej bramka biegła na drzewie, które zawiera bieżący `master`.
> - Gdy `master` ma commit spoza gałęzi, Lead scala `master` do gałęzi w worktree i uruchamia bramkę jeszcze raz. To zmiana kodu, a nie ponowny bieg dla ukrycia flaky testu.
> - Dopiero zielona bramka na tym drzewie daje `git merge --no-ff`.

## H2 (high): pominięcie poza xUnit daje zieloną bramkę

**Jednostki.** L3 (harness w Vitest) × skrypt bramki (AD-20: kod 0 przy `skipped=0`, liczby tylko z TRX). Druga para: L3 (7 przypadków Edge wraca do bramki) × każdy inny proces na porcie 9228 (żywy bieg L5, Edge człowieka).

**Zderzenie.** AD-19 sam każe: „Brak pliku `probe: false` daje „nie dotyczy”.” W Vitest to `it.skip`/`ctx.skip()`, a `vitest run` kończy się kodem 0. To samo `it.todo`, `describe.skipIf` i w `node --test` `{ skip }` i `t.todo()`. Krok `npm-test` albo `npm-test-edge` to PASS, a `GATE PASS` stoi przy niewykonanych testach. To klasa wady DW-347, którą ADR „fails on any skipped test” zamknął tylko dla xUnit. MAP sprawdza w inwentarzu tylko nazwy z pola `tests`, więc pominięty test spoza mapy jest niewidoczny. W `check-checks-module.ps1` zostaje gałąź `SKIP fetch-interceptor-live: port 9228 is busy` (linia 1331); AD-19 zamienia na FAIL tylko brak `msedge.exe`. Po powrocie przypadków port zajęty przez żywy bieg daje 7 cichych pominięć i `PASS check-checks-module [7]`.

**Tekst AD (AD-20, „Raport bramki”):**

> - Bramka liczy pominięcia każdego runnera z jego pliku wyników: xUnit (TRX), Vitest i Vitest edge (reporter JSON: `skipped`, `pending`, `todo`), `node --test` (reporter: `skip`, `todo`), self-testy i czyste checki (linia przypadku `SKIP`, H3).
> - Raport ma dla każdego runnera linię `<RUNNER> passed=<n> failed=<n> skipped=<n>`. Kod 0 tylko przy `skipped=0` w każdej linii.
> - Jedyny dozwolony skip to `SKIP <przypadek>: -NoDesktop`; liczy się w `desktopExcluded`. „Nie dotyczy” pliku `probe: false` obowiązuje tylko w biegu sondy (`MS_FIXTURE_DIR`), nie w bramce.
> - Zajęty port przypadku Edge to FAIL, tak jak brak `msedge.exe` (AD-19).

## H3 (high): inwentarz nie ma źródła dla `selftest:` i nie ma runnera dla czystych checków

**Jednostki.** MAP (inwentarz: TRX, reporter JSON Vitest, reporter `node --test`; AD-20) × L3 (przypadki `fetch-interceptor-live*` wracają jako L4 w czystym checku) × autorzy self-testów.

**Zderzenie.** AD-22 ma zamkniętą listę runnerów: `dotnet`, `vitest`, `vitest-edge`, `node`, `selftest` (`<check>#<przypadek>`). Ale:

- `run-all-check-selftests.ps1` daje werdykt na check i edycję (`PASS|FAIL <check> [5.1|7]`), nie na przypadek. Przypadki stoją tylko w `<check>-<edycja>.out.txt`, w różnych formatach: `check-netflix-pause` pisze `ok   <case>` i `FAIL <case>: [...]`, `check-smoke` pisze `PASS <name>` i `FAIL <name>: <detail>`. AD-20 nie wymienia inwentarza self-testów. MAP napisze parser formatu A; następny check dostanie format B, a test mapy go nie zobaczy albo dopasuje fałszywie;
- czysty check (`check-checks-module`) nie ma runnera. Przypadek Edge po powrocie to test L4, który pokrywa krok żywego checku, ale pole `tests` nie umie go nazwać. MAP może użyć `selftest:check-checks-module#…` (zła semantyka: to nie self-test), LUKI może dopisać runner `check:` (zmiana zamkniętej listy). Dwie jednostki wybiorą różnie.

**Tekst AD (AD-20 i AD-22):**

> - Każdy self-test i każdy czysty check wypisuje dla każdego przypadku jedną linię `CASE PASS|FAIL|SKIP <przypadek>` przez jedną funkcję modułu (seed: `Write-CaseResult`).
> - Runner self-testów i skrypt bramki zbierają te linie z obu edycji do `<LogDir>\inventory\cases.jsonl` z polami `runner`, `check`, `edition`, `case`, `result`.
> - Lista runnerów mapy dostaje `check` (`<check>#<przypadek>`, czysty check). Przypadek jest wykonany i zaliczony, gdy ma `PASS` w obu edycjach.

## M1 (medium): `$desktopCases` ma trzech czytelników i dwóch pisarzy

**Jednostki.** MAP (ADR: „epika mapy rozdziela listę `$desktopCases` na pulpit i Edge headless”) × L3 (AD-20: przypadki Edge „wracają do bramki z poprawką DW-409”) × DW419 (strażnik AST: wywołanie przypadku z listy leży w gałęzi, którą `-NoDesktop` omija).

**Zderzenie.** Literał ma 15 nazw i trzech czytelników: przełącznik `-NoDesktop`, licznik `NODESKTOP excluded=<n>` (z niego `CHECKS desktopExcluded`, R8) i, po MAP, test mapy (źródło przypadków pulpitu). AD-22 nie mówi, skąd test mapy bierze przypadki pulpitu. Gdy MAP czyta linie `SKIP … -NoDesktop` z logu, żąda pozycji `desktop:` dla 7 przypadków Edge, a takie `id` po usunięciu „nie wraca” (dokładnie to, czego ADR chce uniknąć). Gdy MAP czyta literał przez AST, zależy od nazwy zmiennej, którą L3 może zmienić. DW419 napisany na nazwę `$desktopCases` nie pilnuje drugiej listy po podziale. R8 i `CHECKS desktopExcluded=30` liczą 7 przypadków L4 jako pulpit, wbrew AD-18. Po powrocie liczba spada do 16 i nikt nie widzi, czy spadek to powrót Edge, czy wycięty przypadek pulpitu.

**Tekst AD (AD-20, „`-NoDesktop`”):**

> - `check-checks-module.ps1` ma dwie listy. `$desktopCases`: tylko okno i zrzut (dziś 8). `$deferredEdgeCases`: 7 przypadków Edge headless do poprawki DW-409.
> - Pod `-NoDesktop` pierwsza daje `SKIP <przypadek>: -NoDesktop` i `NODESKTOP excluded=<n>`; druga daje `SKIP <przypadek>: deferred DW-409` i `DEFERRED excluded=<n>`.
> - Bramka raportuje `CHECKS runs=<n> failed=<n> desktopExcluded=<n> deferred=<n>`. Po epic-kontrakt-strony-headless `deferred` większe od 0 to FAIL.
> - Test mapy czyta tylko literał `$desktopCases` (AST). Strażnik DW-419 obejmuje obie listy.
> - Podział robi pierwszy ticket, który dotyka którejkolwiek listy.

## M2 (medium): limit joba nie nadąża za bramką

**Jednostki.** CI (DW-410: `timeout-minutes` > czas na runnerze + limit kroku) × L3 (krok L3, 7 przypadków Edge w obu edycjach) × każdy ticket, który dodaje check z `-SelfTest` (AST wciąga go do `selftests` bez nowego kroku) × MAP (krok mapy).

**Zderzenie.**

- Reguła DW-410 liczy jeden zawieszony krok. Skrypt biegnie dalej po każdym limicie („Każdy krok biegnie bez względu na wynik”). Wspólna przyczyna (zawieszony Edge, rejestr npm, zablokowany plik) wiesza kilka kroków: L3, `check-checks-module [5.1]` i `[7]` to do 3 × 60 min. Job kończy się anulowaniem bez raportu, czyli DW-410 wraca.
- Ticket z nowym checkiem nie dodaje kroku i wydłuża bramkę o mniej niż 1 min na ALDER, więc nie zapisuje przyrostu („Czas bramki”). Dziesięć takich ticketów to ponad 10 min na ALDER i więcej na runnerze. Nikt nie liczy nierówności DW-410 jeszcze raz.
- Próg 1 min przy biegu 16,4 min (sam `selftests` ok. 427 s) leży w szumie jednego pomiaru.
- `release.yml` ma ten sam `timeout-minutes: 60` na bramkę, paczkę, kontrolę paczki i publikację. `CiWorkflowTests` przypina zakres 30–120: przy czasie runnera ponad 60 min nie ma wartości zgodnej z regułą i z domyślnym limitem kroku 60.

**Tekst AD (AD-20, „Czas bramki” i „Zmiany CI”):**

> - Skrypt bramki ma jeden budżet całego biegu (seed: `-GateBudgetMinutes`, wartość domyślna w skrypcie). Po budżecie każdy następny krok to `FAIL <krok>` z powodem `gate budget`. Raport i `GATE FAIL` skrypt pisze zawsze.
> - `timeout-minutes` joba `ci.yml` to budżet plus 10 min. W `release.yml` to budżet plus czas paczki i publikacji plus 10 min. Testy workflowów czytają budżet ze skryptu i sprawdzają obie wartości.
> - Przyrost czasu mierzy Epic Lead raz na epikę: bramka na `master` przed pierwszym i po ostatnim scaleniu, na tej samej maszynie. Przyrost ponad 2 min albo czas powyżej 80% budżetu to decyzja epiki.

## M3 (medium): miejsca `Invoke-EdgeStep` i `Invoke-MapStep` leżą poza mechaniką kroku

**Jednostki.** L3 (AD-20: `npm run test:edge` „w miejscu `Invoke-EdgeStep`”) × MAP („w miejscu `Invoke-MapStep`”) × `RunGatesScriptTests`.

**Zderzenie.** Obie funkcje stoją poza `$stepTable` i poza `$results` (`run-gates.ps1:461-467`, `:657-658`). Ich wynik nie wchodzi do `$allPass`. Nie mają `-StepTimeoutMinutes`, logu kroku ani zaślepki `-StubCase`. L3 spełni AD co do litery i wpisze `npm run test:edge` w ciało funkcji: krok bez limitu, a zawieszony Edge wiesza całą bramkę. MAP zbuduje swoją mechanikę inaczej. `RunGatesScriptTests` przypina dokładnie 7 wierszy tabeli i wywołanie funkcji jako osobnej linii, więc wiersz tabeli łamie test. AD-20 („CI”) mówi, że bramka loguje wersję Edge, a test `The_script_starts_no_app_no_browser_and_no_live_check` zabrania słowa `msedge` w `run-gates.ps1`. AD-20 („Kolejność kroków poza ostatnim wybiera skrypt”) nie wymienia zależności danych: `dotnet-list-desktop` używa `--no-build` po `dotnet-test`, a L3 potrzebuje `host-literals.json` z `npm-contracts`.

**Tekst AD (AD-20, „Jeden skrypt bramki”):**

> - Krok L3 i krok mapy to wiersze tabeli kroków (`npm-test-edge`, `coverage-map`). Mają ten sam limit, log, linię `PASS|FAIL`, udział w `GATE` i zaślepkę self-testu co inne kroki. `Invoke-EdgeStep` i `Invoke-MapStep` znikają razem z nimi.
> - Wersję Edge wypisuje harness L3 do logu kroku jako `EDGE version=<x>`. Skrypt bramki przepisuje tę linię do raportu i sam nie nazywa `msedge`.
> - Zależności kolejności: `dotnet-list-desktop` po `dotnet-test`; `npm-contracts` po `npm-ci`; `npm-typecheck`, `npm-test` i `npm-test-edge` po `npm-contracts`; `coverage-map` ostatni.

## M4 (medium): reguła `concurrency` przeczy sama sobie

**Jednostki.** CI wariant DW-417 (`concurrency` z `cancel-in-progress`) × CI wariant DW-413/DW-417 (węższy `push`) × `CiWorkflowTests` (`ExpressionProblems`: każde `${{` to problem).

**Zderzenie.** AD-20 mówi naraz: „każdy commit na `master` i każdy PR ma jeden pełny bieg” i „`ci.yml` może dostać `concurrency` z `cancel-in-progress`”. Przy `cancel-in-progress` push commitu B na `master` przerywa bieg commitu A, więc A nie ma pełnego biegu. Grupa na ref wymaga `${{ github.ref }}`, a test zabrania każdego wyrażenia. Ticket, który zostawi zakaz, da grupę stałą (`group: ci`): push gałęzi PR anuluje bieg `master`. Do tego użytkownik pushuje kilka scaleń naraz, a GitHub uruchamia bieg tylko na głowie pushu; „każdy commit” jest więc niewykonalne bez H1.

**Tekst AD (AD-20, „Zmiany CI po pierwszym biegu”):**

> - Grupa `concurrency` w `ci.yml` to `ci-${{ github.ref }}`. `cancel-in-progress` to `${{ github.ref != 'refs/heads/master' }}`. Test workflowu dopuszcza tylko te dwa wyrażenia.
> - „Każdy commit na `master`” znaczy: każdy commit, który jest głową pushu na `master`. Commity w środku pushu pokrywa bramka na wyniku scalenia (H1).

## M5 (medium): artefakt CI i układ `-LogDir` nie mają jednego kształtu

**Jednostki.** CI wariant DW-416 (artefakt z folderu `-LogDir`) × DW418 (FAIL czyszczenia albo świeży podfolder; AD-20 dopuszcza oba) × MAP (pliki inwentarza w `-LogDir`).

**Zderzenie.**

- Domyślny `-LogDir` to `[IO.Path]::GetTempPath()\mediastation-briefs\ci-gate\`, czyli temp profilu `runneradmin`, a nie `runner.temp`. `upload-artifact` nie rozwija `%TEMP%` w `path`. Wyrażenie jest zakazane, `-LogDir` w workflow łamie „tylko `-Ref`”, a `if: failure()` łamie listę kluczy kroku w `CiWorkflowTests`. Ticket CI wpisze ścieżkę na sztywno.
- DW418 wybierze świeży podfolder na bieg. Artefakt bierze wtedy stary albo pusty folder, a domyślne `if-no-files-found: warn` daje zielony krok bez plików. MAP czyta `<LogDir>\inventory\…`, a bieg pisze do `<LogDir>\<runId>\…`: mapa nie widzi nic albo widzi stary bieg.
- Dziś skrypt czyści tylko `trx` i `selftests` (`run-gates.ps1:653-654`). Plik, który doda MAP (reporter JSON Vitest), zostaje z poprzedniego biegu, gdy krok padnie przed zapisem. Test mapy liczy wtedy stary wynik jako „wykonany i zaliczony”. Wariant DW418 „czyść znane podfoldery” tego nie widzi.

**Tekst AD (AD-20, „Raport bramki” i „Zmiany CI”):**

> - Skrypt pod mutexem usuwa cały folder `-LogDir` na starcie biegu, ale tylko folder ze swoim plikiem znacznika `.gate-logdir`. Gdy nie może, bieg to `FAIL gate-logdir` i żaden krok nie biegnie.
> - Pliki inwentarza leżą w `<LogDir>\inventory\`.
> - Gdy istnieje zmienna `RUNNER_TEMP`, domyślny `-LogDir` to `$env:RUNNER_TEMP\mediastation-gate\<Ref>`.
> - Krok artefaktu ma `if: failure()`, `path: ${{ runner.temp }}/mediastation-gate/ci`, `if-no-files-found: error` i `retention-days` najwyżej 7. Test workflowu dopuszcza tylko te klucze i to wyrażenie.

## M6 (medium): wynik L5 nie ma źródła, a żywy bieg i bramka dzielą port 9228

**Jednostki.** LIVE (AD-22: „skrypt żywego biegu czyta tylko linie `STEP`”) × MAP (pozycje `desktop:<klasa>` i `desktop:check-checks-module#<przypadek>`) × bramka w worktree (Lead pracuje także nocą).

**Zderzenie.** Testy `Desktop` dają TRX. Przypadki pulpitu `check-checks-module` dają `PASS <przypadek>`. Żadne nie daje `STEP`. LIVE albo doda `$Steps` do `check-checks-module` (wtedy AD-22 widzi żywy check i żąda pozycji `check-checks-module#<krok>` obok `desktop:check-checks-module#<przypadek>`: dwa `id` jednej encji), albo czyta TRX i `PASS` (łamie „tylko linie `STEP`”). `check-checks-module` nie ma przełącznika „tylko pulpit”, więc L5 biegnie cały skrypt z przypadkami Edge na stałym porcie 9228 (`check-checks-module.ps1:1327`). Sprawdzenie bezczynności (AD-21) widzi człowieka, a nie agenta, więc bramka Leada może biec obok żywego biegu. Skrypt żywego biegu nie bierze `Local\MediaStation.Gate`, choć mutex istnieje z powodu stałych plików i portów. Port zajęty daje dziś `SKIP` i zieleń (H2).

**Tekst AD (AD-21 i AD-22):**

> - Pozycję `desktop:<klasa>` skrypt żywego biegu ocenia z TRX biegu `--filter Category=Desktop`: każdy test klasy ma `Passed`.
> - Pozycję `desktop:check-checks-module#<przypadek>` ocenia z linii przypadku (H3) biegu `check-checks-module.ps1 -DesktopOnly`.
> - Reguła „tylko linie `STEP`” dotyczy L7. `check-checks-module.ps1` nie deklaruje `$Steps`.
> - Skrypt żywego biegu bierze `Local\MediaStation.Gate` na czas pozycji L5.
> - Przypadek Edge w checkach bierze `--remote-debugging-port=0` i `DevToolsActivePort` (AD-19), a nie stały port.

## M7 (medium): Debug kontra Release — lista form za wąska, a bramka nie buduje shella `Release`

**Jednostki.** Ticket shella web albo App × `release.yml` (pierwszy build `Release`) × reguła AD-20 „Konfiguracja”.

**Zderzenie.** Reguła wymienia tylko `#if DEBUG` i warunek MSBuild na `Configuration`. Symbol `SHELL_DEV_SERVER` zależy od `Configuration` przez właściwość (`MediaStation.App.csproj:72-73`) i już stoi w `ShellOrigin.cs` i `ShellWindow.xaml.cs`. Nowy `#if SHELL_DEV_SERVER` w innym pliku nie jest „`#if DEBUG`”, więc przechodzi bez architektury. To samo dotyczy `import.meta.env.DEV`/`PROD`, `[Conditional("DEBUG")]` i `Debug.Assert`. Strażnika L0 nie ma. Do tego bramka w Debug nie uruchamia `npm run build:shell` (`vite build shell`): `BuildWeb` woła go tylko poza Debug, a `npm-typecheck` to sam `tsc`. Ticket, który psuje build produkcyjny shella, przechodzi każdą bramkę i CI. Wydanie pada w kroku Package, długo po scaleniu, gdy użytkownik już zdecydował o tagu.

**Tekst AD (AD-20, „Konfiguracja”):**

> - Zależność od konfiguracji to każde z: `#if` na symbolu, który zależy od `Configuration` (`DEBUG`, `SHELL_DEV_SERVER`); `[Conditional]`; `Debug.*`; warunek MSBuild na `Configuration` albo na właściwości od niej zależnej; `import.meta.env.*`; `process.env.NODE_ENV`.
> - Strażnik L0 ma zamkniętą listę dzisiejszych miejsc. Nowe miejsce idzie przez architekturę.
> - Bramka ma krok `npm-build-shell` (`npm run build:shell`), bo to jedyny kod, który dziś buduje tylko `Release`.

## L1 (low): `FAIL gate-mutex` przy buildach bez limitu

**Jednostki.** Epic Lead (od 2026-12-02 bez limitu buildów naraz) × skrypt bramki (`-MutexWaitMinutes` 120, bramka ok. 16,4 min na ALDER).

**Zderzenie.** Ósma bramka w kolejce czeka ponad 115 min i dostaje `FAIL gate-mutex`. `merge_checks` czytają to jak czerwień, a ticket idzie do DW albo re-drive bez wady w kodzie.

**Tekst AD (AD-20, „Jedna bramka naraz”):**

> - `FAIL gate-mutex` to `could-not-run`, a nie czerwień ticketu. Lead uruchamia bramkę jeszcze raz i nie pisze wpisu DW.

## L2 (low): cecha `Desktop` jako wyjście z czerwieni CI

**Jednostki.** CI (AD-20: czerwień klasy z `DesktopTraitExceptions` na runnerze „daje wpis DW i cechę `Desktop`”) × MAP (pozycja `desktop:` dla nowej klasy) × `live_run = false`.

**Zderzenie.** Nowa cecha usuwa klasę z bramki. Przy `live_run = false` L5 nie biegnie nigdzie, więc klasa nie biegnie wcale. Strażnik pilnuje kierunku „API → cecha”, a nie „cecha bez API”. `desktopExcluded` rośnie bez decyzji, a test mapy przyjmie każdą nową pozycję `desktop:`.

**Tekst AD (AD-20, „Cecha `Desktop`”):**

> - Cecha `Desktop` na klasie bez API z pierwszej listy strażnika wymaga wpisu na liście `ForcedDesktop` strażnika, z powodem i wpisem DW.
> - Wzrost `desktopExcluded` to decyzja Epic Leada w `Notes` epiki.

## L3x (low): id `dotnet` w mapie kontra `testName` w TRX

**Jednostki.** MAP (AD-22: `dotnet:Namespace.Class.Method`) × dowolny ticket, który zmienia `[Fact]` na `[Theory]` albo dodaje `DisplayName`.

**Zderzenie.** W TRX bramki `testName` teorii ma argumenty (np. `MediaStation.Core.Tests.BackPolicyTests.On_deadline_only_a_live_one_exits(…)`), a `DisplayName` zmienia go całkiem. Element `TestMethod` ma osobno `className` i `name`. MAP dopasuje `testName` dokładnie (zmiana w innym tickecie daje czerwień mapy) albo po prefiksie (jeden zielony wiersz teorii zalicza całość).

**Tekst AD (AD-22, „Plik mapy”):**

> - Inwentarz `dotnet` bierze nazwę z `TestMethod` (`className` + `.` + `name`), a nie z `testName`.
> - Pozycja z teorią jest wykonana i zaliczona, gdy każdy jej wiersz ma `Passed`.

## Co trzyma

- Jedno wejście bramki z tylko `-Ref` w trzech miejscach i testy workflowów jako listy dozwolonych elementów: dwie jednostki nie zrobią dwóch zestawów kroków.
- Liczby `DOTNET` z TRX, `Explicit` jako pominięcie, `NODESKTOP` jako strażnik, który bez linii daje FAIL.
- Granica konta (AD-18, ADR-B): żadna para jednostek nie wprowadza konta do CI bez złamania testu workflowu.
- ADR o `-NoDesktop` ma warunek końca i właściciela; brakuje tylko kształtu podziału (M1).
