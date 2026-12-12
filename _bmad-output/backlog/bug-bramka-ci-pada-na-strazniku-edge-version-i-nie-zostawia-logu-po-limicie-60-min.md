---
id: 37
type: bug
title: "Bramka CI pada na strażniku `EDGE version` i nie zostawia logu po limicie 60 min"
parent: backlog
covers: []
after: []
assignee: ""
refined: true
hitl: false
risk: medium
severity: P1
tracker_id: "MED-148"
remote: "nimbalyst://MED-148"
tracker_status: in-progress
---

# Bramka CI pada na strażniku `EDGE version` i nie zostawia logu po limicie 60 min

## Description

**Priorytet wysoki.** Bramka `ci.yml` na `origin/master` jest czerwona z dwóch przyczyn. Obie blokują każde wydanie, bo `release.yml` biegnie tą samą bramką (`tools/run-gates.ps1`).

1. **Strażnik `EDGE version`.** Na runnerze krok `npm-test-edge` ma wszystkie 112 testów zielonych, a mimo to jest `FAIL` z problemem `no line "EDGE version=<x>" in the log`. Linia jest w logu kroku, ale strażnik (ticket 4.8, AD-20) jej nie znajduje. Na ALDER strażnik przechodzi. Po poprawce strażnik znajduje linię w postaci, którą pisze runner, dalej pada, gdy linii nie ma, i dalej podaje wersję w raporcie.
2. **Limit 60 min joba.** Próba 1 biegu została anulowana na limicie `timeout-minutes: 60` w kroku „Run the gate”. GitHub nie zachował logu kroku, więc nie wiadomo, który krok bramki wisiał. Po poprawce następne zawieszenie jest diagnozowalne: CI zachowuje logi bramki także po błędzie, anulowaniu i przekroczeniu limitu, a krok bramki, który biegnie dużo dłużej niż zwykle, jest zatrzymany i zgłoszony jako `FAIL` ze swoją nazwą, zanim job dojdzie do limitu.

Ticket jest gotowy w chwili merge do `master`. Dowód na runnerze to bieg CI po pushu, który Program Lead robi po merge; ten bieg nie jest warunkiem zamknięcia ticketu. Kolejność: zmiana tego ticketu i poprawka `login.html` z backlog-36 (MED-146, już na `master`) muszą być obie w commicie S, który Program Lead pushuje.

## Reproduction

1. Bieg CI: https://github.com/fpiechowski/mediastation/actions/runs/48989339342, commit S = `4b4a6a85c6f3b33364d20a1955e13a3e56a5f113` (master po backlog-36), job `gate`, krok „Run the gate” (`./tools/run-gates.ps1 -Ref ci`). Runner: Edge 158.0.4370.61 (krok „Show the Edge version”).
2. **Próba 2** (job 150704529165, 16:21–16:59 UTC, `gh run view 48989339342 --log --job 150704529165`): `vitest-edge` 112 passed / 0 failed (także `login.html` i `watch-skip-intro.html`), każdy inny krok `PASS`. Jedyny czerwony krok:

   ```
   FAIL npm-test-edge 302.2 s
        no line "EDGE version=<x>" in the log
        EDGE version=158.0.4370.61
   ```

   Raport na końcu: `EDGE version=n/a`, `GATE FAIL`.
3. Surowy log runnera (bajty, nie widok GitHuba) ma przed tekstem linii dwie sekwencje ANSI SGR: `ESC[22m ESC[39m EDGE version=158.0.4370.61` (znaki 27, `[22m`, 27, `[39m`). Widok logu w GitHubie ukrywa te kody, więc linia wygląda na czystą. Ta sama wada była w obu próbach pierwszego S (`b6d169c7`, bieg 48968758560): tekst błędu kończył się tym samym `; no line "EDGE version=<x>" in the log`, ukryty za czerwonymi przypadkami `login.html`.
4. **Próba 1** (job 150680014483): start 15:06Z, anulowana 16:11Z, „The job has exceeded the maximum execution time of 1h0m0s”, w kroku „Run the gate”. `gh run view --log`: „log not found”; API `jobs/<id>/logs`: BlobNotFound. Który krok bramki wisiał: nieznane.
5. Czasy kroków na runnerze w próbie 2: `dotnet-test` 558 s, `npm-test-edge` 302 s, `selftests` 707 s, każdy inny krok poniżej 125 s; cała bramka około 37 min. Na ALDER bramka trwa około 19–23 min.
6. Actual: strażnik pada na runnerze przy zielonych testach; zawieszony krok kończy się anulowaniem joba bez śladu. Expected: strażnik przechodzi, gdy harness wypisał wersję, i pada, gdy jej nie wypisał; zawieszony krok jest zgłoszony z nazwą, a logi bramki są dostępne jako artefakt.

## Cause Hypothesis

- **Strażnik (przyczyna potwierdzona w logu, mechanizm do ustalenia).** Harness (`web/page/edge/harness.ts`, `console.log` linii `EDGE version=<x>` przy każdym starcie Edge) pisze czystą linię. Reporter `default` Vitest na runnerze pisze kolory (CI ma zmienne środowiska, przy których biblioteka kolorów Vitest włącza ANSI; na ALDER wyjście idzie do pliku bez TTY i bez kolorów). Kody resetu koloru z nagłówka `stdout | <plik> > <test>` trafiają na początek następnej linii, czyli przed `EDGE version=`. Wzorzec strażnika w `tools/run-gates.ps1` (`(?m)^EDGE version=(\S+)[ \t\r]*$`) wymaga tekstu linii od jej początku, więc nic nie znajduje. Builder potwierdza, która zmienna środowiska włącza kolory i gdzie dokładnie lądują kody (log kroku w folderze bramki z wymuszonymi kolorami na ALDER).
- **Limit 60 min (DW-410, DW-416).** Bramka ma już limit jednego kroku (`-StepTimeoutMinutes`, domyślnie 60 min, ten sam dla każdego kroku). Jest równy limitowi joba, więc na CI nigdy nie zadziała przed anulowaniem. Log kroku powstaje dopiero po jego końcu (stdout i stderr idą do plików `.out.tmp` i `.err.tmp`, potem do `<krok>.log`). CI nie wysyła folderu bramki jako artefaktu, a `CiWorkflowTests` dziś zabrania `upload-artifact`. Domyślny folder logów na runnerze to dziś `%TEMP%\mediastation-briefs\ci-gate` (ścieżka raportu JSON w logu próby 2), a nie `${{ runner.temp }}/mediastation-gate/ci` z AD-20. Kandydat na zawieszenie: przypadek Edge (DW-492, `cdp timeout: Page.navigate`), ale dowodu nie ma.

## Acceptance Criteria

1. **Przyczyna niedopasowania jest nazwana z dowodem**
   **Given** log próby 2 biegu 48989339342 (job `gate`, krok „Run the gate”) i kod strażnika, harnessu i reportera
   **When** builder pisze plan
   **Then** plan nazywa przyczynę z cytatem z surowego logu runnera (znaki przed `EDGE version=`) i mechanizm, który je tam wstawia (np. zmienna środowiska włączająca kolory Vitest)
2. **Strażnik przechodzi na logu w postaci runnera i pada bez linii**
   **Given** fixture logu kroku `npm-test-edge` w postaci runnera (linia `EDGE version=<x>` poprzedzona kodami ANSI, jak w reprodukcji) oraz fixture bez tej linii
   **When** biegną self-testy bramki
   **Then** na logu w postaci runnera krok jest `PASS`, a raport ma `EDGE version=<x>` z prawdziwą wersją; na logu bez linii krok jest `FAIL` z `no line "EDGE version=<x>" in the log`; przypadek runnera pada na asercji na kodzie sprzed poprawki (nie na błędzie kompilacji ani składni)
3. **CI zachowuje logi bramki przy błędzie, anulowaniu i przekroczeniu limitu**
   **Given** `ci.yml` i `release.yml`
   **When** job kończy się błędem bramki, anulowaniem albo przekroczeniem limitu joba
   **Then** folder logów bramki (logi kroków, także częściowy log kroku, który jeszcze biegnie, i raport) jest wysłany jako artefakt joba według AD-20 („Zmiany CI po pierwszym biegu na GitHubie”, artefakt DW-416: `path` na domyślnym folderze bramki pod `runner.temp` przy `-Ref` danego workflow (`ci`, `release`), `if-no-files-found: error`, `retention-days` najwyżej 7), z jednym odejściem: warunek kroku obejmuje też anulowanie (`failure() || cancelled()`, Notes); logi kroków są pisane w trakcie kroku, nie tylko po jego końcu; testy workflowów (`CiWorkflowTests`, `ReleaseWorkflowTests`) dopuszczają tylko ten krok i ten warunek
4. **Zawieszony krok jest zgłoszony z nazwą przed limitem joba**
   **Given** krok bramki, który biegnie dłużej niż jego limit
   **When** biegnie bramka
   **Then** bramka zatrzymuje drzewo procesów kroku, drukuje `FAIL <nazwa kroku>` z powodem przekroczenia limitu, idzie dalej i pisze raport z `GATE FAIL`; limity spełniają regułę AD-20 („Czas bramki”: do budżetu bramki domyślny limit kroku to najwyżej `timeout-minutes` minus 30), a plan pokazuje z czasami kroków z próby 2, że bramka z jednym zawieszonym krokiem kończy się przed 60 min; dowodzi tego przypadek self-testu bramki z nazwą kroku
5. **Bramka przechodzi na ALDER**
   **Given** gałąź ticketu
   **When** `pwsh -NoProfile -File tools/run-gates.ps1 -Ref <ref>` biegnie raz na ALDER
   **Then** wynik to `GATE PASS`, z self-testami bramki w wersjach 5.1 i 7 oraz `EDGE version=<x>` z prawdziwą wersją w raporcie
6. **Bramka nie jest słabsza**
   **Given** diff ticketu
   **When** go przeglądamy
   **Then** strażnik dalej wymaga linii `EDGE version=<wersja>` z niepustą wersją i nie przyjmuje dowolnego tekstu; brak linii dalej daje `FAIL`; krok `npm-test-edge` dalej biegnie w `ci.yml` i `release.yml`; żaden krok ani przypadek nie jest pominięty; `timeout-minutes` w `ci.yml` i `release.yml` się nie zmienia

## Verification

- `verify`: na bieżącej maszynie (zapisz jej nazwę w planie) self-testy bramki z nowymi przypadkami (log w postaci runnera, log bez linii, krok ponad limit) w PowerShell 5.1 i 7; czerwona asercja przypadku runnera na kodzie sprzed poprawki (nazwa przypadku i komunikat w planie). Gdy diff dotyka `web/`: w `web/` `npm run contracts`, `npm run build:page`, `npm run build:shell`, potem `npm run test:edge` raz, także z wymuszonymi kolorami (np. `FORCE_COLOR=1`), i sprawdzenie, że strażnik znajduje linię. Raz `dotnet test --filter "Category!=Desktop"` (diff zmienia testy workflowów `CiWorkflowTests` i `ReleaseWorkflowTests`, bo `CiWorkflowTests` dziś zabrania `upload-artifact`). Bramka: `pwsh -NoProfile -File tools/run-gates.ps1 -Ref <ref>` raz, w tle, z limitem co najmniej 45 min, `GATE PASS`. Edge tylko `--headless=new` na fixturach (AD-18, AD-19).
- Artefakt przy anulowaniu i przekroczeniu limitu: sprawdzenie na tekście workflow (test lub self-test na `ci.yml` i `release.yml`); prawdziwy bieg CI jest poza ticketem (Program Lead po merge).
- Żywe punkty planu: `not-applicable`, powód `live checks off`.

## References

- parent — brak (backlog)
- ci — https://github.com/fpiechowski/mediastation/actions/runs/48989339342 (commit `4b4a6a85`, job `gate`, krok „Run the gate”; próba 1: job 150680014483, próba 2: job 150704529165)
- ci — https://github.com/fpiechowski/mediastation/actions/runs/48968758560 (commit `b6d169c7`, ten sam błąd strażnika w obu próbach)
- ticket — _bmad-output/backlog/bug-testy-l3-edge-login-html-sa-czerwone-na-runnerze-ci.md (backlog-36, MED-146: poprawka `login.html`, już na S)
- architecture — _bmad-output/initiative-mediastation-mvp/architecture-mediastation/architecture-mediastation.md, AD-19 („Kontrakt strony w headless Edge (L3) i jeden klient CDP narzędzi”), AD-20 („Bramka bez pulpitu: cecha `Desktop`, jeden skrypt bramki, self-testy i CI”, punkty „Czas bramki”, „Jedna bramka naraz”, „Zmiany CI po pierwszym biegu na GitHubie”)
- deferred — _bmad-output/initiative-mediastation-mvp/deferred-work.md, DW-410 (limit joba równy limitowi kroku), DW-416 (brak artefaktów CI)
- test — tests/MediaStation.Core.Tests/CiWorkflowTests.cs, tests/MediaStation.Core.Tests/ReleaseWorkflowTests.cs
- tool — tools/run-gates.ps1 (strażnik `EDGE version` kroku `npm-test-edge`, `Read-LogText`, `Merge-StepLog`, `-StepTimeoutMinutes`, przypadki `edge-no-version-line` i `step-timeout` self-testu)
- harness — web/page/edge/harness.ts (linia `EDGE version=<x>`), web/vitest.edge.config.ts (reportery)
- workflow — .github/workflows/ci.yml, .github/workflows/release.yml (`timeout-minutes: 60`, krok „Run the gate”)
- deferred — _bmad-output/initiative-mediastation-mvp/deferred-work.md, DW-492

## Notes

- Decision: numer `backlog-37` i nowy element trackera, nie `backlog-36 / MED-146` z briefu: backlog-36 / MED-146 to już zrobiona poprawka `login.html` (`tracker_status: done`); brief wymienia ją też jako lekturę, więc „backlog-36 / MED-146” uznaję za pozostałość wzoru briefu (2026-12-12 (auto)).
- Decision: priorytet wysoki, `severity: P1`: czerwona bramka na `origin/master` blokuje każde wydanie (`v0.4.0-dev.3`), a ponowny bieg nie pomaga (2026-12-12 (auto), polecenie Program Lead).
- Decision: ryzyko `medium`: zmiana w narzędziach bramki i w CI, nie w produkcie; błędna poprawka osłabia bramkę (strażnik przyjmuje dowolny tekst) albo zostawia ją czerwoną (2026-12-12 (auto)).
- Decision: obie przyczyny w jednym tickecie: obie są w kroku „Run the gate” tego samego joba i obie blokują każde wydanie (2026-12-12 (auto), polecenie Program Lead).
- Decision: bez kryterium „lub: zmiana nie jest potrzebna”: surowy log runnera pokazuje wadę strażnika (kody ANSI przed linią), a brak logu po anulowaniu jest faktem (2026-12-12 (auto)).
- Decision: artefakt i limity kroków idą według AD-20 („Zmiany CI po pierwszym biegu na GitHubie”, artefakt DW-416; „Czas bramki”, reguła do budżetu: domyślny limit kroku najwyżej `timeout-minutes` minus 30). AD-20 zostawiła decyzję „czy dodać” Epic Leadowi epic-bramka-i-ci po odbiorze U1 i U2; tę decyzję podjął teraz Program Lead w briefie tego ticketu. Ticket zamyka DW-416. Budżet całej bramki (`-GateBudgetMinutes`) i `timeout-minutes` = budżet plus 10 (DW-410) nie są w tym tickecie: zmiana `timeout-minutes` w `ci.yml` lub `release.yml` to decyzja Program Lead. Builder zawęża DW-410 (zawieszony krok daje już `FAIL <krok>` i raport), a wpis zostaje otwarty dla budżetu. Gdy plan pokaże, że bramka na runnerze potrzebuje więcej niż 60 min (z liczbami z biegów CI), Backlog Lead zgłasza to Program Lead pod `Open` (2026-12-12 (auto), polecenie Program Lead).
- Decision: jedno odejście od AD-20: warunek kroku artefaktu to `failure() || cancelled()`, a nie samo `failure()`. Powód: brief Program Lead wymaga artefaktu także po anulowaniu i po przekroczeniu limitu joba, a GitHub przy anulowaniu nie uruchamia kroku z `failure()`. Bez wysyłki przy zielonym biegu (inaczej niż `always()`), bo zielony bieg nie potrzebuje diagnozy. Aktualizację tego punktu AD-20 robi Winston na polecenie Program Lead (Open handoffu); build nie czeka na nią, bo zmiana jest w jednym wyrażeniu, a ticket je podaje (2026-12-12 (auto)).
- Decision: domyślny folder logów bramki przy `-Ref ci` przechodzi na `runner.temp` według AD-20 („Folder `-LogDir`”), tak jak mówi decyzja DW-416 („zmiana skryptu w tym samym tickecie”); bramka lokalna na ALDER bez zmian (2026-12-12 (auto)).
- Decision: ticket jest gotowy przy merge; bieg CI po pushu robi Program Lead i nie jest kryterium (2026-12-12 (auto), polecenie Program Lead).
- Decision: `hitl: false`; żywe punkty `not-applicable`, powód `live checks off`; headless Edge na fixturach jest dozwolony (2026-12-12 (auto)).
- Assumption: krok z `cancelled()` biegnie po anulowaniu joba na limicie `timeout-minutes`. Builder sprawdza to w dokumentacji GitHub i zapisuje w planie. Gdy GitHub tego nie gwarantuje, gwarancją zostaje kryterium 4: bramka kończy się sama przed limitem joba, job kończy się błędem, a krok z `failure()` wysyła artefakt (2026-12-12 (auto)).
- Open question: jakie limity kroków (np. wielokrotność czasu kroku na runnerze z próby 2, w granicy reguły AD-20); odpowiedź idzie do planu z liczbami.
- Open question: czy zawieszenie z próby 1 to przypadek Edge (DW-492, `Page.navigate`); odpowiedź przyjdzie z artefaktu następnego zawieszenia, nie z tego ticketu.
