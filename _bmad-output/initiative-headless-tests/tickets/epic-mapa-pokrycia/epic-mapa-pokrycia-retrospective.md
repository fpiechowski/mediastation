---
epic: epic-mapa-pokrycia
date: 2026-12-05
verdict: accepted-with-open-items
criteria: declared
headless: true
updated: 2026-12-06
tickets_commit: f53f309
---

# Retrospektywa: epic-mapa-pokrycia

Bieg: `bmad-retrospective -H`, maszyna ALDER (brief Epic Leada: ALDER; worktree `humming-moon`, gałąź `doc/epic-mapa-pokrycia-retro`), 2026-12-05, HEAD `7be8eb6` (`master` po scaleniu 3.28, `56fb4df`). Żywe checki wyłączone. Retro czyta pliki, git, logi bramek i metryki. Retro nie uruchamia aplikacji, Edge z oknem, żadnego `tools/check-*` w trybie żywym ani niczego na koncie Netflix. Retro nie uruchamia bramki: logi 26 bramek scalających wystarczają (brief, „Limits”).

## Epic summary

Epika: `_bmad-output/initiative-headless-tests/tickets/epic-mapa-pokrycia/` (MED-19), 28 wpisów w `tickets/tickets.toml`.

`tickets.py status <folder>` (stan na retro, zob. Domknięcie: dziś 30 wpisów, 28 `done`, 2 `dropped`, `pending_tickets` puste):

- 26 ticketów ze `status` `done`: 3.1–3.24, 3.27, 3.28.
- 3.26 ze `status` `dropped` (decyzja Epic Leada, plik epiki, Notes, linia 80).
- **3.25 bez `status`** (pusty), `state` `backlog`, pole `unknown`: „Czy użytkownik odebrał już U1 i U2 z epic-bramka-i-ci?” (`tickets.toml:305`). To jedyny niedokończony ticket. `pending_tickets` = [3.25].
- Żaden ticket nie stoi na `built`.
- Pole `state` (lustro trackera) pokazuje `backlog` dla 3.6–3.28, także dla ticketów `done` (patrz P1).

Koszt i czas z `build-metrics.jsonl` (26 linii; 3.25 i 3.26 bez linii, bo nie miały budowy; `build_metrics.py summary`):

| Etap | Biegi | Wall | USD (API-equiv.) | Limit 5 h pp | Limit tygodniowy pp |
|---|---|---|---|---|---|
| ticket | 26 | 2156 min | 16,19 | – | – |
| plan | 26 | 479 min | 141,90 | +67 | +8 |
| dev | 26 | 1494 min | 134,04 | +274 | +32 |
| review | 2 (3.1, 3.3) | 165 min | 12,28 | +12 | +3 |

Suma 304,41 USD. Limit tygodniowy w czasie budów: +54 pp, w całym oknie 2026-12-03 15:54 do 2026-12-05 18:39 UTC: +67 pp. Najdłuższe tickety (wall etapu `ticket`): 3.13 233 min, 3.11 212 min, 3.3 210 min; wszystkie trzy czekały na reset limitu albo na wybudzenie bezczynnego Ticket Leada (plik stanu Epic Leada `%TEMP%\mediastation-briefs\epic-epic-mapa-pokrycia-state.md:18, 38, 43`).

**Zakresy.** Buildy szły jeden po drugim (jeden łańcuch `after`), ale `master` zmieniał się też przez tickety backlogu i dokumenty. Retro nie liczy zakresów „baseline do baseline”: każdy z nich zawiera cudze merge'e. Retro liczy zmianę każdego ticketu jako diff jego merge'a `Merge ticket 3.<n>` wobec pierwszego rodzica na osi `master` (`git log --merges --first-parent e7a3762..56fb4df`, 26 merge'ów; `e7a3762` to baseline planu 3.1). Zawężenie zapisane w Assumptions. Suma: od 3.1 (+510/−31) do 3.24 (+1125/−2); każdy ticket zmienia 3–15 plików.

**Inwentarz ewidencji.** Dostępne: plik epiki z Notes, `tickets.toml`, 28 plików ticketów, 26 planów (plan 3.26 to zaślepka `status: dropped`, 3.25 bez planu), `build-metrics.jsonl`, 26 logów bramki scalającej `%TEMP%\mediastation-briefs\3.<n>-merge-gate.log` z folderami TRX i inwentarza, plik stanu Epic Leada, pliki stanu Ticket Leadów, `deferred-work.md` (DW-421–DW-448), poprzednie retro `epic-bramka-i-ci-retrospective.md`, git. Brak: zapisów rozmów sesji (lekcje procesu biorą się z planów, pliku stanu, logów i gita, nie z transkryptów); pomiaru bramki na `master` w głównym checkoucie po ostatnim scaleniu (patrz G1).

## Findings

Dyspozycja: **fix now** (ticket remediacji tej epiki albo akcja Epic Leada), **defer** (wpis DW albo odbiór), **accept** (zapisane odstępstwo).

### Przegląd diffu (soczewki adversarial, edge-case, verification-gap)

Przegląd poszedł do jednego subagenta, nie do skilla `bmad-review`: diff epiki ma 26 merge'ów i ok. 20 tys. linii, więc retro zawęziło go do granic między ticketami (moduł, `run-gates.ps1`, test mapy, wspólne wzory checków). Zakres i luki są w Assumptions. Ustalenia D1–D2 retro sprawdziło w źródle samo; D3–D10 pochodzą z przeglądu z odnośnikami do linii.

| # | Ustalenie | Źródło | Granica | Dyspozycja |
|---|---|---|---|---|
| D1 | Linia `CASE FAIL` nie daje porażki kroku bramki; daje ją tylko kod wyjścia. Bloki `selftests` i czystych checków dają FAIL tylko za złą linię, powtórzoną linię albo pominięcie. Werdykt pomija liczby `RUNNER`. Self-test bramki nie ma przypadku „`CASE FAIL` przy kodzie 0”. Skutek: self-test, który zgubi licznik porażek i wyjdzie z kodem 0, da `RUNNER selftest failed=1` i `GATE PASS`. | `tools/run-gates.ps1:896-911`, `:936-956`, `:1386-1387`; Vitest i node mają regułę (`:874`, `:889`) | 3.4/3.5 ↔ 3.6 | fix now: R1 |
| D2 | Każdy zatrzymany bieg z tekstem „not applicable” (np. „no pageHello”, „no cdpConnected”, „no cards within Ns”) daje kroki `NOT-APPLICABLE` bez powodu. AD-22 chce powodu z zamkniętej listy modułu; moduł przyjmuje pusty powód. Regresja shella, która zatrzyma stronę przed `pageHello`, da w żywym biegu kroki `NOT-APPLICABLE`, nie FAIL. Zachowanie jest wierne staremu kodowi wyjścia 2 (Boundaries zabraniają zmiany), ale znaczenie rozstrzyga skrypt żywego biegu. | `tools/check-netflix-dpad/verdict.ps1:164-166`; `check-netflix-dpad/steps-01-02-start-gate.ps1:59-60`; `check-netflix-playback.ps1:398`; `check-netflix-pause.ps1:2032`; `check-netflix-screens.ps1:367`; `check-osk-netflix.ps1:1498-1499`; AD-22 (`architecture-mediastation.md:1232`); plan 3.2:183-184 | 3.2 ↔ 3.9, 3.15–3.18 | defer: `DW-NEW-retro-2` (epic-zywy-bieg-raz-na-epike); Above the epic (AD-22) |
| D3 | Regułę „tekst zatrzymania → powód `STEP`” ma 7 kopii w checkach, nie moduł. Tylko 3 kopie znają tekst „limit was seen”. | `check-audio-tiles.ps1:450-451`, `check-netflix-dpad/verdict.ps1:165-166`, `check-osk-netflix.ps1:402-403`, `check-netflix-pause.ps1:900-907`, `check-netflix-playback.ps1:170-177`, `check-netflix-screens.ps1:474-481`, `check-smoke.ps1:746-747` | 3.12–3.18 ↔ 3.2 (AD-22: lista w module) | defer: `DW-NEW-retro-4` |
| D4 | Więcej wczesnych wyjść bez linii `STEP`, niż mówią DW-435 i DW-440: brak lub błąd pliku podziału i zła mapa w `check-netflix-dpad` (`exit 1`), wyjątek przed krokiem w `check-browserhost-e2e`, wyjątek na najwyższym poziomie w `check-native-tracer`. AD-22 daje wtedy `could-not-run no-step-line`, więc to nie łamie Done when 4. | `check-netflix-dpad.ps1:365`, `:368`, `:375`; `check-browserhost-e2e.ps1:138-147`; `check-native-tracer.ps1:455`; AD-22 (`:1233`) | 3.9, 3.10, 3.16 ↔ AD-22 | defer: `DW-NEW-retro-3` (razem z DW-433, DW-435, DW-440) |
| D5 | Dwa czytniki AST `$Steps` się różnią: `check-dpad-verdict` czyta tylko dokładny tekst `$Steps` w EndBlock; test mapy czyta też `[string[]]$Steps`, `$script:Steps`, begin i process. `Get-MapExclusions` przyjmuje `excluded` tylko na numerowanym kroku; schemat i test mapy na każdym. Pola `excluded` i `needsPerson` przechodzą przy każdym statusie (także `covered` i `desktop:`). | `check-dpad-verdict.ps1:181-183`; `test-coverage-map.ps1:174-175`, `:193-199`; `check-netflix-dpad/verdict.ps1:127` | 3.16 ↔ 3.3/3.22 | defer: `DW-NEW-retro-5` |
| D6 | Nagłówek bramki mówi „exit 0 tylko, gdy żaden test nie był pominięty” i „`skipped=0`”, a zielony bieg drukuje `RUNNER check ... skipped=30` (dozwolone pominięcia `-NoDesktop` i DW-409). | `run-gates.ps1:9`, `:102`; `3.28-merge-gate.log` | 3.6/3.21 ↔ 3.27 | fix now: R1 (tekst) |
| D7 | `Invoke-EdgeStep` zostaje z nieaktualnym komentarzem „L3 dodaje tu `npm run test:edge`”; epika i AD-20 mówią, że L3 to wiersz tabeli. `Invoke-MapStep` zniknął zgodnie z planem. | `run-gates.ps1:964-966`, `:1353`; `RunGatesScriptTests.cs:41-53` | 3.3 ↔ L3 (epic-kontrakt-strony-headless) | defer: `DW-NEW-retro-6` |
| D8 | Zdublowane pomocniki w bramce: `Get-NoDesktopCount` robi to samo co `Get-CountLine -Name NODESKTOP`; grupowanie PASS/FAIL/SKIP w `Get-TrxCounts` powtarza `Get-RunnerRecords`. | `run-gates.ps1:305-321`, `:364-386`, `:510-524` | 3.5 ↔ 3.6 | defer: `DW-NEW-retro-6` |
| D9 | Dwie nazwy przypadków `check-dpad-verdict` zawierają liczbę i listę (`map-list (<n> entries: …)`, `split-files (<n> files: …)`). Nazwa przypadku to id inwentarza, więc pierwsze `excluded` w mapie zmieni nazwę. | `check-dpad-verdict.ps1:231`, `:237` | 3.4/3.5 ↔ 3.16 | defer: `DW-NEW-retro-6` |
| D10 | Mapa nie ma dziś żadnego `excluded`: listy `$ExcludedSteps` były puste (`@()`) już w `e7a3762`. Brief 3.16 kazał dodać `excluded` dla kroku 5 (DW-96); plan zdecydował `(auto)` inaczej, bo DW-94 i DW-96 są zamknięte. | plan 3.16:238; `git show e7a3762:tools/check-netflix-dpad.ps1`; plik epiki, Notes, linia 75 | 3.16 | accept (lista odbioru U3) |

### Widoki zbiorcze

**G1. Czas bramki (reguła 2 min z `fp-lead-core`, `references/ticket-builds.md:41`, „The gate's time”).** Reguła: pomiar na `master` w głównym checkoucie raz przed pierwszym scaleniem i raz po ostatnim; wzrost ponad 2 min wymaga decyzji w Notes (zostawić z powodem albo ticket skracający).

- Baza: ok. 17 min, `GATE PASS` (plik stanu Epic Leada, linia 10, 2026-12-03 16:53–17:10).
- Pomiar po ostatnim scaleniu na `master`: **brak** w pliku stanu i w Notes. Retro bierze sumy kroków z logów bramek scalających (te same kroki, ten sam ALDER, worktree):

| Bramka scalająca | Suma kroków | `dotnet-test` | `selftests` | `coverage-map` | `npm-build-shell` |
|---|---|---|---|---|---|
| 3.1 (pierwsza) | 17,6 min | 176,8 s | 454,1 s | – | – |
| 3.6 | 18,9 min | 289,0 s | 439,8 s | 3,1 s | – |
| 3.20 | 19,1 min | 261,4 s | 469,4 s | – | – |
| 3.28 (ostatnia) | 19,8 min | 307,9 s | 467,1 s | 6,0 s | 2,8 s |

- Wzrost sumy kroków: **+2,2 min** (+13 %). Epic Lead podaje ok. +3 min (17 → 20 min) w czasie zegarowym z narzutem. Obie liczby są **powyżej 2 min**.
- Dwa odstające biegi (3.13: 26,9 min, 3.21: 33,0 min) mają wolniejsze wszystkie kroki naraz, także czyste checki bez zmian w kodzie (np. `check-dpad-verdict` 47,6 s wobec 5,8 s). To obciążenie maszyny, nie kod.
- **Przyczyna:** prawie cały wzrost to jeden test xUnit, `RunGatesSelfTestTests.The_self_test_of_the_gate_exits_0_and_prints_SELFTEST_PASS`. Biegnie szeregowo i wyznacza czas kroku `dotnet-test`: 167 s (3.1) → 200 s (3.5) → 278 s (3.6) → 301 s (3.28), czyli +134 s. Self-test bramki urósł z 23 do 48 przypadków (plany 3.1–3.28). Pozostałe: `selftests` +13 s, `coverage-map` +6 s, `npm-build-shell` +3 s, `CoverageMapTestScriptTests` ok. 23 s i 17 s (dwa hosty, równolegle). Źródło: TRX w `%TEMP%\mediastation-briefs\3.<n>-merge-gate\trx\MediaStation.Core.Tests\`.
- **Werdykt (stan na retro, zob. Domknięcie: po 3.30 reguła spełniona, 17,1 min):** reguła 2 min jest przekroczona, a decyzji w Notes jeszcze nie ma (Notes, linie 71, 72 i 78 odkładają ją „po ostatnim scaleniu”). Bramka jest daleko od progu ok. 30 min z AD-20 (`architecture-mediastation.md:1491`) i od limitu joba 60 min, ale wzrost leży w jednym teście, który łatwo podzielić. Retro proponuje ticket skracający R2 i decyzję „zostawić do R2” w Notes (akcja E1).

**G2. Architecture delta.** Nowe zależności: `run-gates.ps1` → `test-coverage-map.ps1` → `coverage-map.json`, `coverage-map.schema.md`, AST wszystkich `tools/check-*.ps1`, `$pureCheckTable` w `run-gates.ps1` (AST) i inwentarz biegu. `check-netflix-dpad` czyta `coverage-map.json` w czasie biegu (3.16). Testy Core uruchamiają skrypty PowerShell (`RunGatesSelfTestTests`, `CoverageMapTestScriptTests`) i lekser C# (`ConfigurationPlaceGuardTests` dzieli lekser z `DesktopTraitGuardTests`, członkowie `internal`, plan 3.24:154). Cykli brak. Sprzężenie do obserwacji: reguły strażnika 3.22 zależą od kształtu AST tabeli czystych checków; zmiana kształtu wyłącza je jedną linią `FAIL map` (plan 3.22:200).

**G3. Duplication map.**
- (a) Szew „wynik kroku” jest napisany na 6 sposobów, każdy jako lokalna kopia w checku, bo moduł był na liście „Never” każdego briefu: znaczniki plus `Write-RunSteps` (3.10), `Save-StepResult` (3.11, 3.12), licznik problemów `-Since` (3.13), `Start-/Complete-PassPart` (3.14), `Start-/Complete-StepPart` (3.15, 3.17), `Get-*StepResults` plus `Write-*Steps` (3.16, 3.18, 3.19), tekstowy `Write-PreflightSteps` (3.15). `Write-MissingSteps` i `Stop-CouldNotRun` są skopiowane do 8 checków (plany 3.7:118, 3.8:146).
- (b) Mapowanie tekstu zatrzymania na powód: 7 kopii (D3).
- (c) Przerwany krok ma dwie oceny: 3.10 daje `COULD-NOT-RUN`, 3.11–3.14 dają FAIL (plany 3.10:54, 3.11:53).
- (d) Porządek po biegu na trzy sposoby: kroki w `try` (3.7, 3.8: problem w `finally` daje kod 1 przy samych PASS, DW-433), `finally` jako krok 10 (3.9), wyniki liczone na końcu (3.10).
- (e) Lekser C# klas `Desktop` żyje w dwóch językach: C# w `DesktopTraitGuardTests` i port PowerShell w teście mapy (Roslyn nie działa w 5.1); brak testu zgodności (plan 3.20:151, 185; DW-442).
- Dyspozycja: (a), (b), (c) i (d) defer: `DW-NEW-retro-4`; (e) już w DW-442. Lekcja procesu X6: przy cięciu epiki, która powtarza jeden wzór w wielu plikach, pierwszy ticket daje wzór w module.

**G4. God-class / wzrost rozmiaru.**
- `tools/run-gates.ps1`: 634 → 1396 linii (×2,2), zmieniany przez 3.1, 3.3, 3.5, 3.6, 3.21, 3.23, 3.27, 3.28. Ma zdublowane pomocniki (D8) i nieaktualny nagłówek (D6). Nie jest jeszcze klasą-bogiem: kroki są w tabeli, ale następne epiki (L3, budżet 3.25) dopiszą do niego dalej. Obserwować.
- `tools/test-coverage-map.ps1`: nowy, 1525 linii (schemat, bijekcja, inwentarz, czytnik `Desktop`, strażnik ścisły, cache analizy). Spójny w zakresie; największy nowy plik epiki.
- `tests/MediaStation.Core.Tests/ConfigurationPlaceGuardTests.cs`: nowy, 895 linii (3.24).
- `tools/coverage-map.json`: 1767 linii, 285 pozycji. Dane, nie kod.
- `tools/MediaStation.Checks.psm1`: 1495 → 1711 linii (`Write-StepResult`, `Write-CaseResult`, `Get-StepLineProblems`).
- Dyspozycja: accept; R2 i `DW-NEW-retro-6` zmniejszają ryzyko w `run-gates.ps1`.

**G5. Pattern divergence.**
- (a) Szew `-Io` (3.2) odrzucony od 3.7 (plan 3.7:148); stąd DW-431. Dwa wzory testu żywej ścieżki w jednej epice.
- (b) Wartości `run` w mapie: bez parametrów (3.10, 3.13, 3.15–3.17), jeden przełącznik (3.11, 3.12), dwie (DW-436) i trzy (DW-441). `check-osk-netflix` ma trzy scenariusze (`-Target web`, `-Target foreground`, `-Target foreground -ForegroundApp moonlight`), a wszystkie 38 pozycji ma `run` bez parametrów; żywy bieg z tej wartości nie dojdzie do dwóch scenariuszy. Brak wpisu DW (plan 3.18:51, :214; `coverage-map.json`). To przeczy też AD-22 „każdy check biegnie najwyżej raz na bieg, ze wszystkimi krokami” (`architecture-mediastation.md:1234`). Defer: `DW-NEW-retro-1`; Above the epic (AD-22).
- (c) Definicja `gap` dryfowała: 3.9 zawęża ją (brak testu własnej logiki oceny nie daje `gap`), 3.7 i 3.8 nie (plany 3.7:150, 3.8:175, 3.9:178). Wynik: `covered=2`, `live-only=252`, `gap=31`. Accept; lista odbioru U1.
- (d) Kryteria z dokładną liczbą przypadków („43”, „86”, „30”) blokowały poprawki z review w 6 planach (plany 3.2:129, 3.3:126, 3.4:138, 3.6:135, 3.8:160, 3.9:154). Lekcja X7.
- (e) Higiena planów: wszystkie zadania `[ ]` przy `status: done` w 8 planach (3.3, 3.4, 3.6, 3.12, 3.17, 3.18, 3.20, 3.23); `deferred: []` mimo wpisów DW (3.1, 3.3, 3.6, 3.28); odroczenia tylko w front matter, bez wpisu DW (3.2, 3.8, 3.9, 3.11, 3.14; patrz `DW-NEW-retro-7`). To samo co P7 poprzedniego retro. Lekcja X5.

**G6. Spec-to-implementation reconciliation.**

| Done when | Stan | Dowód |
|---|---|---|
| 1. Wpis dla każdej pozycji `STEP` i klasy `Desktop`, bez pozycji bez statusu | spełnione | `MAP covered=2 live-only=252 gap=31` w `3.28-merge-gate.log`; 285 pozycji, 0 bez statusu (ten bieg); 28 żywych checków w mapie plus 18 pozycji `desktop:`; `MAPTEST PASS` na inwentarzu 3.28 (przegląd) |
| 2. Test mapy czerwienieje przy kroku bez wpisu i wpisie bez kroku | spełnione | self-test mapy 141 przypadków w obu edycjach, 6 mutacji AC 3 z kodem 1 (plan 3.22:290-292); 31 z 31 mutantów zabitych w 3.3 (plan 3.3:246-252) |
| 3. Każda `gap` ma właściciela i powód | spełnione | 31 `gap`, 0 bez `owner` albo `reason` (ten bieg); właściciele: epic-kontrakt-strony-headless 16, epic-luki-mapy 15 |
| 4. Każdy żywy check ma `$Steps` i `STEP`, `$ExcludedSteps` nigdzie, self-test daje jedną linię `STEP` na krok | spełnione, z zastrzeżeniem | 35 plików `check-*`: 28 żywych z `$Steps`, 7 czystych; `git grep ExcludedSteps -- tools`: tylko komentarz `check-dpad-verdict.ps1:195` i tekst `coverage-map.schema.md:143`; strażnik 3.22 wymaga `Get-StepLineProblems` w każdym self-teście (plan 3.22:44). Zastrzeżenie: wczesne wyjścia bez `STEP` (DW-435, DW-440, D4); AD-22 ocenia je jako `could-not-run no-step-line` |
| 5. `passed/failed/skipped` na runner, inwentarz z plików biegu, FAIL przy brudnym `-LogDir` | spełnione, z luką | 5 linii `RUNNER` w każdej bramce od 3.6; pliki `<LogDir>\inventory\*.jsonl`; przypadki `logdir-*` self-testu (plan 3.1:220). Luka: D1 |
| 6. Dwie listy `-NoDesktop`; `desktopExcluded` tylko pulpit, `deferred` osobno | spełnione | `CHECKS runs=14 failed=0 desktopExcluded=16 deferred=14`; `NODESKTOP excluded=8`, `DEFERRED excluded=7` (plan 3.21:316, 331) |
| 7. Pole `excluded` w schemacie i w teście mapy; epika nie edytuje `AGENTS.md` | spełnione | `coverage-map.schema.md`; przypadki 3.3 i 3.22; 0 zmian `AGENTS.md` w 26 merge'ach (ten bieg) |

Odstępstwa od ticketów (accept, `(auto)`, do listy odbioru U3): 3.1 czyści zawartość folderu ze znacznikiem, nie usuwa folderu (plan 3.1:214); 3.4 powód `SKIP` jako wolny tekst (plan 3.4:175); 3.5 przeniósł self-test `check-release-package` na `CASE` przed 3.7 (plan 3.5:176); 3.6 bramka pada na maszynie bez Edge albo pwsh (zamknięcie DW-428, plan 3.6:183); 3.12 AC 6 niespełnione w devie (`dotnet test` kod 8 przy zerze testów App, plan 3.12:153), pokryte bramką scalającą; 3.13 bez rodzaju HDCP (plan 3.13:178); 3.15 bez właścicieli `epic-luki-mapy` dla luk poza stronami Netflixa (plan 3.15:251); 3.16 bez `excluded` (D10); 3.19 AC 2 niespełnione dosłownie (mutacja `NeedsPerson` czerwieni też przypadek `entry:`, plan 3.19:163); 3.21 `-SelfTest` bramki +17,8 s przy progu 15 s (Notes, linia 78); 3.27 AC 3 (bramka) tylko w bramce scalającej Epic Leada (`3.27-merge-gate.log`: `GATE PASS`).

### Proces (z planów, pliku stanu, logów i gita; bez transkryptów)

| # | Ustalenie | Źródło | Dyspozycja |
|---|---|---|---|
| P1 | Push `in-progress` do trackera pominięty dla wszystkich 26 ticketów; reguła istnieje (`ticket-builds.md:33`, `tickets.md:31`). Lustro `tracker_status` w plikach ticketów 3.6–3.28 to nadal `backlog`, także po `done` (pliki ticketów, front matter); `tickets.py status` pokazuje więc `state: backlog`, a `phase.py` stary stan. Ten sam objaw co P2/L3 poprzedniego retro. | plik stanu Epic Leada:78-79; front matter `story-*.md` (22 z `backlog`) | process: X1 |
| P2 | Scalenie `master` do gałęzi 3.16 zostawiło niedokończony konflikt w `deferred-work.md`; bieg bramki 2 z 4 biegł na drzewie z konfliktem. Log `3.16-merge2` ma kod 127 i 215 bajtów; bieg zaczął się 05:37, przed commitem scalenia `0b59206` (05:38:39). Epic Lead to wykrył i powtórzył. | plik stanu:52-53; plan 3.16 (przegląd planów) | process: X2 |
| P3 | `master` zmieniał się co ok. 20 min przez tickety backlogu. 3.13 miał 2 bramki scalające, 3.16 cztery. Epic Lead przyjął `(auto)` regułę: scalać bez nowego biegu, gdy `master` dostał tylko zmiany w plikach rozłącznych z gałęzią i z cudzych, już zbramkowanych ticketów. To odchodzi od `ticket-builds.md:45` (bramka tylko na drzewie z bieżącym `master`, AD-20 „Bramka na wyniku scalenia”). | plik epiki, Notes, linia 76; plik stanu:11, 16, 44, 52 | process: X3 |
| P4 | Nieaktualne fakty w briefach: 3.16 (`$ExcludedSteps` było już puste, D10); brief 3.22 zapisany po starcie sesji (plik stanu:65); brief tego retro: DW-431, 433, 435, 440, 444 mają w pliku właściciela `epic-mapa-pokrycia`, nie `epic-zywy-bieg-raz-na-epike`, a luki mają dwóch właścicieli (16 epic-kontrakt-strony-headless, 15 epic-luki-mapy), nie jednego. | `deferred-work.md:4684-4794`; `coverage-map.json`; plik stanu:65, 67 | process: X4 |
| P5 | Decyzje o DW przypisanych do 3.22 nie mają zapisu. Notes (linie 73, 74, 77) dają DW-431, 433, 435, 440 i test `-Restore` do 3.22; plan 3.22 zbudował tylko część DW-431, nie zbudował 433, 435 i 440 (zmiana kodu wyjścia łamie Boundaries) i założył DW-444 (plan 3.22:208-240). Plik stanu:67 mówi „idą do epic-zywy-bieg-raz-na-epike”, ale pola `owner` w `deferred-work.md` i Notes epiki tego nie mają. Notes, linia 77, mówiła „osobny ticket, gdy 3.22 się nie zmieści”; ticketu nie ma i nie ma decyzji „bez ticketu”. | `deferred-work.md:4690`, `:4709`, `:4719`, `:4765`, `:4787-4794`; plik stanu:67; plan 3.22:344 | fix now: akcja E2 |
| P6 | Przypadki pulpitu biegły w devie 3.4: błąd w skrypcie pętli uruchomił `check-checks-module.ps1` bez `-NoDesktop` w pwsh (okno WinForms, zrzut ekranu, Edge `--headless=new`); 2 przypadki padły, wynik odrzucony, bieg powtórzony z `-NoDesktop`. To łamie `AGENTS.md` („never the Desktop tests” przy wyłączonych żywych checkach). Konto Netflix nietknięte. | plan 3.4:114, :227 | process: X8 |
| P7 | Narzędzia powłoki niszczą tekst: Bash odmawia długich poleceń (plik stanu:72, 75, 77); edycje gubią CR albo łamią ukośniki: `sed -i` (3.21), heredoc (3.22), narzędzie Edit przy wieloliniowym CRLF (3.10, 3.23), skrypt łatki z prawdziwymi znakami nowej linii w literale C# (3.28, CS1010), `*>` jako glob w Bash (3.18). Sesje obchodzą to skryptami Python i PowerShell w `%TEMP%`. | plany 3.8:133, 3.10:163, 3.18:180, 3.21:191, 3.22:157, 3.23:99, 3.28:101; plik stanu:72-77 | process: X9 |
| P8 | Odroczenia zostają tylko w front matter planu, bez wpisu DW, także `medium`: 3.2 (brak przypadków FAIL kroków 4–6), 3.8 (dwie ścieżki bez testu), 3.11 (żywe okablowanie sprawdzone tylko skryptem AST spoza repo), 3.14 (okablowanie bez testu). Nikt ich nie zbierze. | plany 3.2:18-25, 3.8:18-40, 3.11:19-32, 3.14:18-25 | defer: `DW-NEW-retro-7`; process: X5 |
| P9 | Ticket Lead bez handoffu czekał po resecie limitu 5 h albo stał na etapie (3.3, 3.11, 3.13; wall 210–233 min). Watchdog Epic Leada go wybudził. | plik stanu:18, 38, 43; `build-metrics.jsonl` | accept (watchdog działa) |
| P10 | Wiadomość scalenia z trailerami `Ticket:` i `Tracker:` od 3.15; 3.1–3.14 scalone przed regułą, bez trailerów. | plik stanu:48-49; `git log --merges` | accept; informacja dla skryptów wydania (Epic Lead podaje to w handoffie) |

## Behavior verification

Epika zmienia skrypty bramki, checki (tylko nazywanie i raportowanie kroków), mapę i testy. Nie zmienia produktu (`src/`). Żywe checki są wyłączone, więc nic nie biegło na aplikacji ani na koncie Netflix.

Ewidencja z biegów (ALDER):

1. 26 bramek scalających (`%TEMP%\mediastation-briefs\3.<n>-merge-gate.log`): wszystkie `GATE PASS`. Ostatnia (3.28, drzewo równe `master` `56fb4df` w plikach kodu): wszystkie 23 kroki `PASS`, `DOTNET passed=6278 failed=0 skipped=0 desktopExcluded=110`, 5 linii `RUNNER` (dotnet 3725, vitest 2452, node 44, selftest 5120, check 1348 z `skipped=30`), `CHECKS runs=14 failed=0 desktopExcluded=16 deferred=14`, `MAP covered=2 live-only=252 gap=31`, `DOTNET-SDK version=10.0.402`.
2. Przegląd uruchomił `pwsh -NoProfile -File tools/test-coverage-map.ps1 -InventoryDir <3.28-merge-gate>\inventory`: `MAP covered=2 live-only=252 gap=31`, `MAPTEST PASS`.
3. Retro nie uruchomiło bramki: brief mówi, że nowa liczba nie jest potrzebna. Pomiar bramki na `master` w głównym checkoucie po ostatnim scaleniu robi Epic Lead (E1). Stan na retro, zob. Domknięcie: pomiar na `6af391c` jest zrobiony.

## Domknięcie po 3.29 i 3.30

Aktualizacja 2026-12-06, ALDER, `bmad-retrospective -H` (krótkie domknięcie). Źródła: `tickets.py status`, Notes epiki (linie 83–89), `deferred-work.md`, git. Bieg nie uruchomił testów ani bramki; liczby pochodzą z pomiaru Epic Leada.

`tickets.py status`: 30 wpisów, 28 `done`, 2 `dropped` (3.25, 3.26), `pending_tickets` puste, żaden na `built`. Lustro trackera `f53f309`: `state` równe `status` we wszystkich wpisach (P1 dla tej epiki usunięte).

**1. Tickety remediacji.**

| Ref | Ticket (z retro) | Co zbudowano | Merge | Bramka scalająca |
|---|---|---|---|---|
| 3.29 | R1 (D1, D6) | Krok daje FAIL przy rekordzie `CASE FAIL` także przy kodzie wyjścia 0; nagłówek `run-gates.ps1` mówi o dozwolonych pominięciach. | `43977e5` | `GATE PASS` (21:35) |
| 3.30 | R2 (G1) | `RunGatesSelfTestTests` w 6 częściach, najwyżej 3 naraz (`SemaphoreSlim(3)`). | `f50c2cb` | bieg 1 czerwony: `BrowserHostTests.Bad_page_message_is_logged_as_rejected_and_the_session_continues` pod obciążeniem 6 części równoległych; re-drive z `SemaphoreSlim(3)`; bieg 2 `GATE PASS`, 1034 s, `dotnet-test` 133 s |

Nowy wpis z 3.30: DW-463 (testy z czekaniem na zegar ściany wydłużają się 2–3 razy pod obciążeniem CPU z równoległych części self-testu).

**2. Bramka końcowa na `master`** (`6af391c`, Ref `3.30-master`, główny checkout, Epic Lead, Notes linia 89): **GATE PASS**, 1026 s (17,1 min), `dotnet-test` 133 s, `selftests` 469 s, `DOTNET passed=6287`, `MAP covered=2 live-only=252 gap=31`, `DOTNET-SDK version=10.0.402`.

Reguła 2 min: **spełniona**. Baza 17 min, wynik 17,1 min. Decyzja z 2026-12-05 jest w Notes epiki (linie 84 i 89). G1 jest zamknięte.

**3. Akcje retro.**

| # | Stan | Dowód |
|---|---|---|
| R1 | zamknięte | 3.29, `43977e5` |
| R2 | zamknięte | 3.30, `f50c2cb`; bramka 17,1 min |
| E1 | zamknięte | pomiar i decyzja w Notes (linie 84, 89) |
| E2 | zamknięte | decyzja w Notes (linia 83); właściciele DW przeniesieni |
| E3 | zamknięte | Sofia zapisała `DW-NEW-retro-1..7` jako DW-449..DW-455 (`72b1f31`; Notes linia 88) |
| E4 | zamknięte | 3.25 `dropped` w tej epice (MED-69 `wont-do`), przeniesiony do `epic-kontrakt-strony-headless` przez Initiative Leada (Notes linia 85) |

**4. Werdykt końcowy: accepted-with-open-items.** Werdykt maszyny był `rejected` tylko z powodu 3.25. Teraz każdy ticket jest `done` albo `dropped`, a Done when 1–7 są spełnione (G6). Luka D1 jest zamknięta (3.29).

Pozycje otwarte (mają właścicieli, nie blokują werdyktu maszyny):

- wpisy DW z właścicielami: DW-421–DW-423, DW-426, DW-427, DW-429–DW-431, DW-433, DW-435, DW-440, DW-444–DW-447, DW-449–DW-455, DW-463;
- linie `process:` X1–X9 (do Process Leada przez Program Leada);
- zmiany architektury z „Above the epic” (AD-20, AD-22; Winston przez Initiative Leada) i trzy propozycje ADR.

Lista odbioru dla użytkownika bez zmiany: U1–U3 z sekcji „(b) Do odbioru użytkownika”, przepisane niżej.

1. **U1: mapa pokrycia.** Przeczytać `tools/coverage-map.json` i linię `MAP covered=2 live-only=252 gap=31`. Sprawdzić, czy podział jest wiarygodny: 252 pozycje `live-only` z powodem, 31 `gap` z właścicielem (16 epic-kontrakt-strony-headless, 15 epic-luki-mapy), 5 `needsPerson`, 0 `excluded`. Sygnał R1 inicjatywy to ta linia.
2. **U2: bramka na UM760 (nie żywy check).** Jeden bieg `tools/run-gates.ps1` na UM760: `GATE PASS`, te same linie `MAP`, `RUNNER`, `CHECKS` i `DOTNET-SDK version=`; czas bramki zapisany wobec ok. 20 min na ALDER. Bramka pada bez Edge albo pwsh (3.6, DW-428), więc bieg sprawdza też tę zależność. Bieg na runnerze GitHub zostaje w U1 i U2 `epic-bramka-i-ci` (od tego zależy 3.25).
3. **U3: decyzje `(auto)` do ewentualnego cofnięcia:** lista z sekcji „(b) Do odbioru użytkownika”, punkt 3, bez zmiany.

Werdykt maszyny nie jest odbiorem użytkownika. Tylko jego „accepted” pozwala Sofii zamknąć epikę.

Nie sprawdzono: żywe ścieżki checków (wyłączone), linie `STEP` w żywym biegu (należy do epic-zywy-bieg-raz-na-epike), bramka na UM760 i na runnerze GitHub (lista odbioru U2).

## Previous-retro follow-through

Poprzednie retro: `epic-bramka-i-ci/epic-bramka-i-ci-retrospective.md`, sekcje Action items i Wynik napraw.

| Akcja (właściciel) | Wylądowała? | Dowód |
|---|---|---|
| T1–T5: tickety remediacji 2.13–2.17 (Epic Lead) | tak | tamto retro, sekcja Wynik napraw; merge'e `4fd920a`, `dfc0047`, `ea12f45`, `308ab6c`, `99c7404` |
| A7: nowe DW-416–DW-419 i poprawka DW-410 (Sofia) | tak | `42a3b03`; DW-418 zamknięte przez 3.1, DW-419 przez 3.21 (`deferred-work.md:4569-4571`) |
| A8: log bramki scalającej przy każdym merge'u (Epic Lead) | tak | 26 z 26 plików `3.<n>-merge-gate.log` |
| L1: decyzja o czasie bramki należy do Epic Leada | tak | `ticket-builds.md:41` („retro of epic-bramka-i-ci, P3 and L1”); Notes epiki, linie 67, 70–72, 78, 79 |
| L2: sesja równoległa nie nadaje numeru DW (`DW-NEW`) | tak | `sessions.md:57`, `fp-lead-core/scripts/dw_number.py`; plik stanu:8, 19 (numery nadane przy merge'u) |
| L3: lustro trackera nie cofa `tracker_status` liścia `done` (Above the epic) | no evidence found | brak reguły w `fp-lead-core`; ten sam objaw w tej epice (P1) |
| L4: ticket bez etapów dostaje linię metryk | no evidence found | brak reguły; nieużyte w tej epice (3.26 odrzucony bez budowy) |
| D14: wyjątek `-SelfTest` w `fp-verification` | tak | `.agents/skills/fp-verification/SKILL.md:20` |
| Above the epic: AD-20 (a)–(e) (Winston) | tak | `architecture-mediastation.md:1108`, `:1125`, `:1140`, `:1141` (z dopiskami „retro D7”, „retro P3 i L1”) |
| Trzy ADR (propozycje) | tak | `tools/adr-gate-fails-on-any-skipped-test-including-explicit.md`, `tools/adr-gate-nodesktop-skips-headless-edge-cases.md`, `tools/adr-release-tests-in-default-configuration.md` |
| U1, U2: odbiór `ci.yml` na GitHubie (użytkownik) | nie (czeka) | 3.25 ma `unknown` z tego powodu (`tickets.toml:305`) |

## Action items

Stan na retro, zob. Domknięcie: R1, R2 i E1–E4 są zamknięte.

Wszystkie pozycje to propozycje. Retro nic nie stosuje: nowe tickety dopisuje Sofia przez Epic Leada, linie `process:` idą przez Program Leada do Process Leada, zmiany architektury idą do Initiative Leada (Winston).

### (a) Remediacja: nowe tickety tej epiki (proponowane)

Sofia (`bmad-agent-po`) dopisuje je do `tickets/tickets.toml` jako 3.29 i 3.30, `hitl = false`, `after` 3.28. Żaden nie wymaga żywego biegu.

| # | Ticket | Zakres i verify | Źródło |
|---|---|---|---|
| **R1** | **Bramka daje FAIL kroku przy rekordzie `CASE FAIL`; nagłówek zgodny z raportem** | Krok `selftests` i krok czystego checku dają FAIL, gdy plik `cases.jsonl` tego kroku ma rekord `FAIL`, także przy kodzie wyjścia 0 (jak Vitest i node, `run-gates.ps1:874`, `:889`). Nowy przypadek self-testu bramki: zaślepka drukuje `CASE FAIL x` i wychodzi z kodem 0. Nagłówek `run-gates.ps1:9` i `:102` mówi o dozwolonych pominięciach (`-NoDesktop`, DW-409). Verify: nowy przypadek czerwony bez zmiany, zielony po zmianie; `run-gates -SelfTest` w 5.1 i pwsh; pełna bramka `GATE PASS`. | D1, D6 |
| **R2** | **Ticket skracający bramkę: `RunGatesSelfTestTests` w częściach równoległych** | Test xUnit `RunGatesSelfTestTests` (301 s, najdłuższy test kroku `dotnet-test`) dzieli self-test bramki na kilka przypadków xUnit (np. `[Theory]` po grupach przypadków przez przełącznik self-testu), które xUnit uruchamia równolegle. Liczba i nazwy przypadków self-testu bez zmian. Verify: suma przypadków ta sama co dziś (48); krok `dotnet-test` w pełnej bramce na ALDER ≤ 200 s albo plan podaje powód; suma kroków bramki ≤ baza + 2 min (≤ 19 min); zapis czasu w planie. | G1 |

### Akcje dla Epic Leada (bez ticketu)

| # | Akcja | Źródło |
|---|---|---|
| E1 | Zmierzyć bramkę raz na `master` w głównym checkoucie (reguła „po ostatnim scaleniu”) i zapisać w Notes decyzję `(auto)`: wzrost +2,2 do +3 min zostaje do R2, powód: jeden test szeregowy (G1). | G1; `ticket-builds.md:41` |
| E2 | Zapisać w Notes decyzję o DW-431, DW-433, DW-435, DW-440 i DW-444 (bez ticketu w tej epice, powód: poprawka zmienia kod wyjścia albo wynik kroku, Boundaries) i przez Sofię zmienić ich pola `owner` na `epic-zywy-bieg-raz-na-epike` (tak mówi plik stanu:67). | P5 |
| E3 | Przez Sofię dopisać wpisy `DW-NEW-retro-1` do `DW-NEW-retro-7` (niżej) i nadać im numery przy merge'u tego retro. | D2–D9, G3, G5, P8 |
| E4 | Przekazać 3.25 Initiative Leadowi do `epic-kontrakt-strony-headless` i usunąć go z tej epiki (Sofia). Dopiero wtedy `pending_tickets` jest puste i retro może dać werdykt bez `rejected` (patrz Acceptance verdict). | Notes, linia 81 |

### Nowe wpisy `deferred-work.md` (proponowane; numer nadaje Epic Lead)

| Wpis | Treść | Właściciel | Źródło |
|---|---|---|---|
| `DW-NEW-retro-1` | `check-osk-netflix.ps1` ma trzy scenariusze (`-Target`), a 38 pozycji mapy ma `run` bez parametrów: żywy bieg z tej wartości nie dojdzie do scenariuszy `foreground` i `foreground -ForegroundApp moonlight`. Ten sam kształt co DW-436 i DW-441. | epic-zywy-bieg-raz-na-epike | G5 (b); plan 3.18:51, :214 |
| `DW-NEW-retro-2` | Zatrzymanie z tekstem „not applicable” po porażce produktu (no pageHello, no cdpConnected, no cards) daje kroki `NOT-APPLICABLE` bez powodu; moduł przyjmuje pusty powód. Żywy bieg musi rozstrzygnąć, czy `NOT-APPLICABLE` bez powodu jest zielone. | epic-zywy-bieg-raz-na-epike | D2 |
| `DW-NEW-retro-3` | Wczesne wyjścia bez linii `STEP` poza DW-435 i DW-440: `check-netflix-dpad.ps1:365`, `:368`, `:375`; `check-browserhost-e2e.ps1:138-147`; `check-native-tracer.ps1:455`. | epic-zywy-bieg-raz-na-epike | D4 |
| `DW-NEW-retro-4` | Szew wyniku kroku (6 wzorów), mapowanie tekstu zatrzymania na powód (7 kopii), dwie oceny przerwanego kroku i trzy wzory porządku po biegu żyją w checkach, nie w module; AD-22 chce powodów z zamkniętej listy modułu. | epic-zywy-bieg-raz-na-epike | D3, G3 |
| `DW-NEW-retro-5` | Dwa czytniki AST `$Steps` (test mapy i `check-dpad-verdict`) i dwie reguły `excluded` się różnią; `excluded` i `needsPerson` przechodzą przy każdym statusie. | epic-zywy-bieg-raz-na-epike (wynik `excluded`) | D5 |
| `DW-NEW-retro-6` | `run-gates.ps1`: zdublowane pomocniki (`Get-NoDesktopCount`, grupowanie TRX) i nieaktualny komentarz `Invoke-EdgeStep`; nazwy przypadków `check-dpad-verdict` z liczbami (`map-list`, `split-files`). | epic-kontrakt-strony-headless (L3 zmienia `run-gates.ps1`) | D7, D8, D9 |
| `DW-NEW-retro-7` | Odroczenia `medium` tylko w front matter planów: 3.2 (brak przypadków FAIL kroków 4–6 `check-release-package`, `-Pids`, `-Since`), 3.8 (dwie ścieżki bez testu), 3.11 (żywe okablowanie tylko skryptem AST spoza repo), 3.14 (okablowanie bez testu). | epic-luki-mapy | P8 |

### (b) Do odbioru użytkownika (lista odbioru)

Plan odbioru pisze Initiative Lead (`fp-acceptance`). Te pozycje idą do niego.

1. **U1: mapa pokrycia.** Przeczytać `tools/coverage-map.json` i linię `MAP covered=2 live-only=252 gap=31`. Sprawdzić, czy podział jest wiarygodny: 252 pozycje `live-only` z powodem, 31 `gap` z właścicielem (16 epic-kontrakt-strony-headless, 15 epic-luki-mapy), 5 `needsPerson`, 0 `excluded`. Sygnał R1 inicjatywy to ta linia.
2. **U2: bramka na UM760 (nie żywy check).** Jeden bieg `tools/run-gates.ps1` na UM760: `GATE PASS`, te same linie `MAP`, `RUNNER`, `CHECKS` i `DOTNET-SDK version=`; czas bramki zapisany wobec ok. 20 min na ALDER. Bramka pada bez Edge albo pwsh (3.6, DW-428), więc bieg sprawdza też tę zależność. Bieg na runnerze GitHub zostaje w U1 i U2 `epic-bramka-i-ci` (od tego zależy 3.25).
3. **U3: decyzje `(auto)` do ewentualnego cofnięcia:**
   - 3.25 (budżet bramki, DW-410) nie zbudowany, przekazany do `epic-kontrakt-strony-headless`;
   - 3.26 (`cache: npm` w `release.yml`) odrzucony bez sprawdzenia README w przypiętej wersji (Notes, linia 80);
   - wzrost bramki: 3.6 +69 s, 3.10 ok. +5 min w bramce scalającej (obciążenie), 3.21 `-SelfTest` +17,8 s; łącznie +2,2 do +3 min (G1, R2);
   - reguła scalania bez nowej bramki przy ruchomym `master` (Notes, linia 76; P3);
   - DW-433, DW-435, DW-440 bez poprawki: kody wyjścia zostają (Boundaries; P5);
   - 3.16: brak `excluded` w mapie (D10);
   - 3.1: folder `-LogDir` ze znacznikiem jest czyszczony, nie usuwany; stare foldery `<ref>-gate` bez znacznika dają raz `FAIL gate-logdir` (plan 3.1:157, 208);
   - 3.7: brak szwu `-Io` w żywych checkach (DW-431);
   - 3.18: jedna wartość `run` dla trzech scenariuszy `check-osk-netflix` (`DW-NEW-retro-1`);
   - odstępstwa z G6 (3.4, 3.5, 3.12, 3.13, 3.15, 3.19, 3.27).

### (c) Proces (linie `process:`; dowód to id pozycji retro)

| # | Linia |
|---|---|
| X1 | `process: fp-lead-core — przy merge'u ticketu Lead odświeża też lustro tracker_status liścia w pliku ticketu (albo phase.py i tickets.py status czytają status z tickets.toml), a przed launchem Ticket Leada sprawdza, że push in-progress poszedł; dziś 22 liście done mają tracker_status backlog (retro epic-mapa-pokrycia P1; ten sam objaw co L3 retro epic-bramka-i-ci)` |
| X2 | `process: fp-lead-core references/ticket-builds.md — po git merge master w worktree Lead sprawdza git diff --name-only --diff-filter=U i znaczniki konfliktu przed bramką; bramka na drzewie z konfliktem nie jest dowodem (retro epic-mapa-pokrycia P2)` |
| X3 | `process: fp-lead-core references/ticket-builds.md — rozstrzygnąć regułę Epic Leada „scalać bez nowej bramki, gdy master zmienił tylko pliki rozłączne z gałęzią i z cudzych, zbramkowanych ticketów”: przyjąć ją do skilla (z AD-20 „Bramka na wyniku scalenia”, Winston) albo jej zabronić (retro epic-mapa-pokrycia P3)` |
| X4 | `process: fp-lead-core references/sessions.md — fakty w briefie (stan pliku, właściciel DW, liczby) Lead bierze z drzewa w chwili pisania briefu i podaje plik i linię; brief jest gotowy przed spawn_session (retro epic-mapa-pokrycia P4)` |
| X5 | `process: fp-ticket-lead Finishing (albo override bmad-build-auto) — odroczenie medium lub wyżej z front matter planu ma wpis DW-NEW-<ref>-<k>; pole deferred zgadza się z wpisami DW gałęzi; zadania [x] przy status done (retro epic-mapa-pokrycia P8, G5 e; P7 retro epic-bramka-i-ci)` |
| X6 | `process: override bmad-agent-po (cięcie epiki) — gdy wiele ticketów powtarza jeden wzór w wielu plikach, pierwszy ticket daje ten wzór w module, a briefy nie zabraniają modułu tylko z przyzwyczajenia (retro epic-mapa-pokrycia G3)` |
| X7 | `process: override bmad-agent-po (kryteria ticketu) — kryterium liczby przypadków podaje minimum albo nazwy przypadków, nie dokładną liczbę; dokładna liczba blokowała poprawki review w 6 planach (retro epic-mapa-pokrycia G5 d)` |
| X8 | `process: Lead tool lub AGENTS.md — przy live_checks off pętle self-testów i ręczne biegi check-checks-module dostają -NoDesktop z jednego miejsca (wrapper albo zmienna środowiska, którą check sprawdza), bo błąd skryptu pętli uruchomił przypadki pulpitu (retro epic-mapa-pokrycia P6)` |
| X9 | `process: AGENTS.md Known pitfalls — na tej maszynie Bash odmawia długich poleceń, a edycje plików CRLF gubią CR albo ukośniki (sed -i, heredoc, Edit wieloliniowy, *> w Bash); używać narzędzia PowerShell albo skryptu w pliku i sprawdzać git diff --stat po edycji (retro epic-mapa-pokrycia P7)` |

### Above the epic (architektura; nie edytuje tego retro)

| Dokument | Zmiana | Skill |
|---|---|---|
| `architecture-mediastation.md`, AD-20 „Bundle shella w bramce” (`:1120`) | tekst opisuje brak kroku; krok `npm-build-shell` jest od 3.23 (2,8–3,0 s) | Winston, `bmad-architecture` (przez Initiative Leada) |
| AD-20 „Konfiguracja” (`:1140`) i ADR | nadal mówi, że strażnika nie ma (jest od 3.24); wtyczka Vite `devCsp` (`apply: 'serve'`) to miejsce konfiguracji spoza rodzajów AD-20 (DW-447) | Winston, `bmad-architecture` |
| AD-20 „Raport bramki” (`:1129-1138`) | brak linii `DOTNET-SDK version=` (3.28) i formatu linii `RUNNER <runner> passed= failed= skipped=` (3.6) | Winston, `bmad-architecture` |
| AD-20 „Czas bramki” (`:1141`) i tabela alternatyw (`:1491`) | podaje ok. 16,4 min; dziś ok. 19,8 min sumy kroków na ALDER (G1) | Winston, `bmad-architecture` |
| AD-22 „Protokół kroków” (`:1232-1234`) | (a) czy `NOT-APPLICABLE` wymaga powodu i czy bez powodu jest zielone (D2); (b) „każdy check biegnie najwyżej raz na bieg, ze wszystkimi krokami” przeczy trzem checkom z kilkoma trybami (DW-436, DW-441, `DW-NEW-retro-1`); (c) „powód z zamkniętej listy w module” nie jest wymuszony (D3) | Winston, `bmad-architecture` |

## Decision records

Bieg headless: retro tylko proponuje, nic nie zapisuje. W repo jest 5 ADR (`src/MediaStation.App/Hosts/Browser/adr-*.md`, `tools/adr-*.md`); żaden nie mówi o mapie ani o protokole kroków.

| Propozycja | Plan i commit | Test (trudno odwrócić, zaskakuje, kompromis) | Stan |
|---|---|---|---|
| `tools/adr-live-checks-have-no-io-seam.md`: żywe checki nie dostają szwu `-Io` (jak 3.2); bieg na fałszywych faktach to bieg dziecka, które kończy się „could not run”. Powód z planu: koszt i zakres zmiany każdego checku. | plan 3.7:148; merge `963fc46` | tak: dotyczy 28 checków, przeczy tracerowi 3.2, daje DW-431 | proponowany, niezapisany |
| `tools/adr-steps-guard-lives-in-the-map-test.md`: strażnik L0 kroków żyje w teście mapy (PowerShell), nie w xUnit; listę czystych checków czyta z AST `$pureCheckTable` w `run-gates.ps1`. Powód z planu: test mapy już ma AST checków i biegnie w bramce. | plan 3.22:199-200; merge `165ad0c` | tak: zmiana kształtu tabeli wyłącza reguły; inne miejsce niż strażnik `Desktop` (xUnit) | proponowany, niezapisany |
| `tools/adr-check-reads-the-coverage-map-at-run-time.md`: `check-netflix-dpad` czyta `coverage-map.json` przy starcie (wykluczenia), a zła mapa to `exit 1`. Powód z planu: mapa jest jedynym właścicielem wykluczenia (AD-22). | plan 3.16:239, :257; merge `8862f5a` | tak: nowa zależność checku od pliku danych i nowa ścieżka wyjścia bez `STEP` (D4) | proponowany, niezapisany |

Decyzje 3.1 (znacznik `.gate-logdir`), 3.6 (dozwolone pominięcia) i 3.21 (dwie listy `-NoDesktop`) są już zapisane w AD-20 (`:1123-1139`) i w ADR `tools/adr-gate-nodesktop-skips-headless-edge-cases.md`; nie przechodzą testu „brak zapisu”.

## Acceptance verdict

Aktualizacja 2026-12-06 (close-out): werdykt **accepted-with-open-items**, zob. Domknięcie, punkt 4. Tekst niżej to stan na retro.

**rejected** (werdykt maszyny; kryteria zadeklarowane w pliku epiki, Done when 1–7).

- Jedyny powód: `pending_tickets` = [3.25]. Ticket 3.25 nie ma `status` i ma `unknown` (odbiór U1 i U2 `epic-bramka-i-ci`). Reguła skilla: niedokończony ticket epiki daje `rejected`, także headless. Epic Lead zostawił go świadomie (Notes, linie 65, 81).
- Kryteria: Done when 1–7 są spełnione w ewidencji (G6). Zastrzeżenia: D1 (luka w regule `CASE FAIL`, R1) i wczesne wyjścia bez `STEP` (DW-435, DW-440, D4; AD-22 je obsługuje).
- Bramka: 26 z 26 bramek scalających `GATE PASS`; ostatnia na drzewie `master` po 3.28.
- Reguła czasu bramki: przekroczona (+2,2 do +3 min), bez decyzji w Notes (G1, E1, R2).
- Gdy Sofia przeniesie 3.25 do `epic-kontrakt-strony-headless` (E4), a R1 i R2 wejdą do epiki, werdykt maszyny po ich budowie to najwyżej **accepted-with-open-items**: kryteria spełnione, otwarte DW-421–DW-423, DW-426, DW-427, DW-429–DW-431, DW-433, DW-435, DW-440, DW-444–DW-447 i `DW-NEW-retro-1` do `-7` mają właścicieli.
- Werdykt maszyny nie jest odbiorem użytkownika. Tylko jego „accepted” pozwala Sofii zamknąć epikę.

## Open questions

1. Czy `NOT-APPLICABLE` bez powodu ma być zielone w żywym biegu (D2)? Od tego zależy, czy 3.15–3.18 trzeba poprawić, zanim epic-zywy-bieg-raz-na-epike oceni pierwszy bieg. Decyduje AD-22 (Winston).
2. Czy reguła „scalać bez nowej bramki” (P3) zostaje? Decyduje Process Lead z Winstonem (X3).
3. Czy U1 i U2 `epic-bramka-i-ci` będą odebrane przed `epic-kontrakt-strony-headless`? Od tego zależy 3.25 i DW-410.
4. Ile trwa bramka na UM760 i na runnerze GitHub? Na ALDER ok. 20 min (U2).

## Assumptions

- Epika z argumentu `-H _bmad-output/initiative-headless-tests/tickets/epic-mapa-pokrycia/` (folder); `tickets.py status` bez błędu.
- `status` `done` w `tickets.toml` czytam jako „finished” (stan dalszy niż `built`), choć lustro `state` pokazuje `backlog` (P1). `dropped` (3.26) to finished. `pending_tickets` = [3.25]; wynik `status` nie ma tego pola, więc lista jest wyliczona z reguły skilla.
- Werdykt maszyny `rejected` wynika tylko z 3.25 i nie ma decyzji człowieka.
- Zakresy: diff każdego merge'a `Merge ticket 3.<n>` wobec pierwszego rodzica zamiast zakresów planów, bo `master` dostawał między ticketami cudze merge'e; `git_evidence.py` nie biegł.
- Przegląd diffu: jeden subagent ogólny zamiast `bmad-review`, trzy soczewki (adversarial, edge-case, verification-gap) na granicach ticketów. Nie przeczytał: `ConfigurationPlaceGuardTests.cs`, większości `CoverageMapTestScriptTests.cs` i `RunGatesScriptTests.cs`, portu leksera C# (`Get-DesktopClassNames`), pełnych żywych ścieżek `check-home-s10`, `check-audio-tiles`, `check-supervise`, `check-update`, workflowów. Retro sprawdziło D1, D2, G5 (b) i P6 w źródle przed użyciem.
- Plany czytały trzy subagenty (3.1–3.9, 3.10–3.19, 3.20–3.28) z odnośnikami do linii; retro sprawdziło w źródle P5 (plan 3.22 i `deferred-work.md`), P6 (plan 3.4:114, :227) i G5 (b) (plan 3.18:51, :214).
- Czas bramki: sumy kroków z logów bramek scalających (worktree), nie pomiar na `master` w głównym checkoucie; tego pomiaru brak (E1). Długość testów z TRX tych biegów.
- Brak transkryptów sesji: lekcje procesu z planów, pliku stanu Epic Leada, metryk, logów i gita.
- Wszystkie pozycje R1, R2, E1–E4, `DW-NEW-retro-1` do `-7`, U1–U3, X1–X9, Above the epic i trzy ADR to propozycje; żadna nie jest zastosowana. Retro zmienia tylko ten plik.
- Domknięcie 2026-12-06 (`bmad-retrospective -H`, ALDER, `master` `216307b`): brief Epic Leada zawęża bieg do jednej sekcji (3.29, 3.30, bramka końcowa, akcje, werdykt). Liczby bramek pochodzą z briefu i z Notes epiki (linia 89); bieg nie uruchomił bramki ani testów. Diff 3.29 i 3.30 nie dostał drugiego przeglądu w tym biegu. Werdykt `accepted-with-open-items` nie ma decyzji człowieka.
