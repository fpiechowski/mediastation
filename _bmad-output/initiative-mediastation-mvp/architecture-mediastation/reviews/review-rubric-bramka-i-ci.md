---
title: 'Review: aktualizacja spine po epic-bramka-i-ci (AD-13, AD-18 do AD-23)'
target: ../architecture-mediastation.md
decision-log: ../.memlog.md
date: 2026-12-03
lenses: [rubric-walker]
machine: ALDER (B760 Pro RS/D4, Windows 11 Home)
inputs:
  - git diff spine (stan roboczy 2026-12-03)
  - ../../../initiative-headless-tests/tickets/epic-bramka-i-ci/epic-bramka-i-ci-retrospective.md
  - tools/adr-gate-fails-on-any-skipped-test-including-explicit.md
  - tools/adr-gate-nodesktop-skips-headless-edge-cases.md
  - tools/adr-release-tests-in-default-configuration.md
  - tools/run-gates.ps1, tools/check-checks-module.ps1, tools/run-all-check-selftests.ps1
  - .github/workflows/ci.yml, .github/workflows/release.yml, _bmad/custom/fp-lead-core.toml
  - tests/MediaStation.Core.Tests/{CiWorkflowTests,ReleaseWorkflowTests,RunGatesScriptTests,RunGatesSelfTestTests,CheckInventoryTests,DesktopTraitGuardTests}.cs
---

# Review (rubric walker): aktualizacja spine po epic-bramka-i-ci

Bieg: ALDER, 2026-12-03, tylko odczyt. Nie uruchomiłem żadnego `tools/check-*`, aplikacji ani Edge. Jedyne polecenie poza odczytem plików: `run-all-check-selftests.ps1 -List` (wypisuje nazwy, nic nie uruchamia).

**Werdykt:** aktualizacja jest wierna kodowi i zamyka każdy punkt retro (a)–(e), D14, pytanie 4 i trzy ADR, ale zostawia otwarte kilka punktów rozbieżności dla epic-mapa-pokrycia i epic-kontrakt-strony-headless (inwentarz `selftest:`, zbiór i ścieżki `SKIP` przypadków Edge headless, kto wykrywa i loguje Edge) oraz kilka zdań nieaktualnych albo sprzecznych; przyjąć po poprawkach z sekcji high i medium, bez blokady krytycznej.

## Podsumowanie

| # | Severity | Miejsce | Ustalenie | Poprawka (skrót) |
| --- | --- | --- | --- | --- |
| H1 | high | AD-20 „Raport bramki”, AD-22 „Plik mapy”, „Test mapy” | Inwentarz dla runnera `selftest:` (i przypadków czystych checków) nie ma źródła ani formatu linii | AD-20 ustala protokół linii przypadku i plik inwentarza self-testów |
| M1 | medium | AD-18, linia 982 | Zdanie „merge_checks uruchamia Edge headless” jest dziś nieprawdziwe | Przepisać zdanie na stan po 2.6 |
| M2 | medium | AD-20 `-NoDesktop`, R8, AD-22, ADR 2 | Wzorzec `fetch-interceptor-live*` łapie 6 z 7 przypadków; `CHECKS desktopExcluded=30` liczy 14 pominięć Edge jako pulpit; kontrakt rozdziału listy nie jest ustalony | Nazwać 7 przypadków, ustalić linię i licznik po rozdziale |
| M3 | medium | AD-19 „Przeglądarka L3”, AD-20 `-NoDesktop` | Poza „msedge.exe not found” check ma drugą ścieżkę `SKIP` (port 9228 zajęty) i stały port | W bramce każdy `SKIP` przypadku Edge to FAIL; port 0 albo wolny port |
| M4 | medium | AD-20 „CI”, AD-19 | „Bramka loguje wersję Edge” wobec testu, który zabrania `msedge` w `run-gates.ps1` | Przypisać wykrycie i log wersji do harnessu L3, z jedną linią |
| M5 | medium | AD-18 „`-SelfTest` to L4” i „Słowa w AGENTS.md” | Zamknięta lista plików reguły pomija `bmad-build.toml`, `bmad-build-auto.toml`, `fp-lead-core.toml`; dwa z nich zakazują Edge bez wyjątku headless | Rozszerzyć listę; poprawka przed pierwszym ticketem L3 |
| M6 | medium | AD-20 „Raport bramki” | Reguła „liczby tylko z plików tego biegu” podana jak fakt; kod jej dziś nie spełnia (DW-418) | Dopisać „dziś nie (DW-418)” i związać z nią nowe pliki inwentarza epiki mapy |
| M7 | medium | AD-20 Prevents i „Zmiany CI” | „Zawieszony krok bez raportu” jest w Prevents, ale żadna reguła tego nie wymusza: oba joby mają 60 min = limit kroku | Nierówność limitów jako reguła z testem |
| M8 | medium | AD-20 „Zmiany CI”, 2. punkt | `cancel-in-progress` jest sprzeczne z „każdy commit na `master` ma pełny bieg”; grupa per ref wymaga wyrażenia, którego `CiWorkflowTests` zabrania | Ograniczyć anulowanie do gałęzi poza `master` i PR; dopuścić jedno wyrażenie |
| M9 | medium | AD-20 `-NoDesktop`, ADR 2, pliki epik | Wyjątek przejściowy nie ma „potykacza”, a pliki epik 3 i 4 nie znają swoich zadań | Open do Initiative Leada → Sofia; test, który pada po dodaniu L3 przy starym liczniku |
| M10 | medium | AD-20 „Self-testy”, AD-18 „`-SelfTest` to L4” | Reguła self-testu nie zabrania okna, foregroundu ani wejścia, a AD-18 nazywa każdy `-SelfTest` L4 z nazwy | Dopisać zasoby pulpitu do reguły self-testu |
| L1 | low | AD-20 „Jeden skrypt bramki” | „zawsze tylko z `-Ref`” wobec `-SelfTest` w `merge_checks`; `merge_checks` nie ma strażnika | Poprawić zdanie; opcjonalnie test tekstu `merge_checks` |
| L2 | low | AD-20 „Każdy check… jednym z trzech”, AD-18 | „Test L4 `CheckInventoryTests`” to xUnit w `Core.Tests` (L0/L1 wg tabeli) | Zmienić etykietę na „strażnik L0” |
| L3 | low | AD-18 „`-SelfTest` to L4”, memlog | „tymi samymi słowami” bez wzorca zdania; memlog: poprawka `fp-verification` „Open”, a `d005a21` już ją zrobił | Zacytować jedno zdanie EN; poprawić memlog |
| L4 | low | AD-20 „Konfiguracja”, Deferred | Reguła bez strażnika; Debug nie buduje `build:shell`, więc błąd bundla shella widać dopiero na tagu | Strażnik L0 z listą dozwolonych warunków; zapis w wierszu Deferred |
| L5 | low | AD-20 „Raport bramki” | Brak linii `MAP` i nazw kroków L3 i mapy; miejsca `Invoke-*Step` są poza `$results`; pominięte testy bez nazw | Dopisać linie i regułę wejścia do werdyktu |
| L6 | low | AD-20 „Czas bramki” | Reguła procesu dla Leadów bez nośnika w `fp-lead-core` | Open dla Smithy (L1 retro) |
| L7 | low | ADR 1 tytuł; AD-19 „CDP w PowerShell” | Tytuł ADR 1 mówi „każdy niewykonany test”; reguła wyboru celu nie mówi, co z 13 skryptami listy zastanej | Zawęzić tytuł; związać migrację z wierszem Deferred |

Krytycznych ustaleń brak.

## Co sprawdziłem i co się zgadza

**Punkty wejścia retro.** Każdy wylądował:

- (a) `-NoDesktop` i Edge headless: AD-20 linia 1066, AD-18 tabela L4/L5 (973–974), AD-22 linia 1163, ADR 2. Pytanie 4 retro ma odpowiedź: przypadki wracają do bramki w `check-checks-module.ps1` z poprawką DW-409, a nie do `test:edge`.
- (b) czas bramki: AD-20 „Czas bramki” (1076), wiersz Deferred (1414). Liczba 16,4 min pochodzi z biegu `retro2` i jest nowsza niż „ok. 15 min” retro.
- (c) `NotRunnable` w `skipped`: AD-20 1070, 1052, ADR 1.
- (d) Debug wobec `Release`: AD-20 „Konfiguracja” (1075), AD-13 (696), wiersz Deferred (1415), ADR 3.
- (e) nieaktualne zdanie AD-13 o „`dotnet test` Core i testach web”: usunięte (696).
- D14: AD-18 linia 993. Uwaga: `fp-verification/SKILL.md:20` ma już wyjątek (`d005a21`, 2026-12-03 16:18), więc reguła jest dziś spełniona (patrz L3).
- Trzy ADR: pliki są w `tools/`, status „przyjęta (auto)”, każdy wiąże właściwe AD.

**Fakty AD-20 wobec kodu.** Zgodne:

- nazwy kroków `dotnet-test`, `dotnet-list-desktop`, `npm-ci`, `npm-contracts`, `npm-typecheck`, `npm-test`, `selftests` (`run-gates.ps1:103-111`, `RunGatesScriptTests.cs:12`);
- 25 checków z `-SelfTest` (`run-all-check-selftests.ps1 -List` dał 25; 35 plików `check-*.ps1` = 25 + 7 czystych + 3 `LiveOnly`);
- 7 czystych checków i 14 kroków, tylko pierwszy z `-NoDesktop` (`run-gates.ps1:115-123`);
- 15 przypadków `$desktopCases` = 8 pulpitu + 7 Edge (`check-checks-module.ps1:149-153`), linia `NODESKTOP excluded=15` (`:1644`), więc `CHECKS … desktopExcluded=30`;
- 10 klas `Desktop` w `MediaStation.App.Tests`, 110 testów (retro, bieg `retro2`);
- mapowanie wyników TRX (`run-gates.ps1:205-210`), `n/a` dla nieznanej wartości (`:661-665`), 20 linii logu i `failed: <test>` (`:376-381`, `:455-457`), `GATE PASS|FAIL` na końcu (`:673-674`);
- wartości domyślne 60 i 120 min, nazwa mutexu `Local\MediaStation.Gate`, `FAIL gate-mutex` (`run-gates.ps1:85-87`, `:646-649`);
- 23 przypadki self-testu bramki (`run-gates.ps1:530-557`), `RunGatesSelfTestTests` w `pwsh`, bez cechy, minimum 23 (`RunGatesSelfTestTests.cs:15`, `:23`);
- `merge_checks`: bramka raz i self-test bramki raz w każdej edycji (`fp-lead-core.toml:52-53`);
- `LiveOnly` = `check-browserhost-action`, `check-browserhost-reload`, `check-netflix-playback` (`CheckInventoryTests.cs:17`);
- strażnik: dwie listy API, wyjątek nigdy nie zwalnia z API pulpitu, 4 wpisy z datą i `(auto)` (`DesktopTraitGuardTests.cs:25-57`, `:229`);
- `ci.yml`: wyzwalacze, `windows-latest`, `contents: read`, trzy akcje, pięć kroków w podanej kolejności, krok Edge z `exit 1` bez `msedge.exe` (`ci.yml:6-59`, `CiWorkflowTests.cs:428`);
- `release.yml` woła bramkę tylko z `-Ref release`; `package.ps1` publikuje `-c Release` (`release.yml:53`, `package.ps1:63`, `ReleaseWorkflowTests.cs:175`);
- jedyna różnica Debug/`Release` w `src/` to `MediaStationShellFromDevServer` i symbol `SHELL_DEV_SERVER` (`MediaStation.App.csproj:72-73`, `ShellOrigin.cs:17,23`, `ShellWindow.xaml.cs:55`); brak `#if DEBUG`;
- DW-381 `done`, DW-411 `done 2026-12-03`.

**Spójność z innymi AD.** AD-21 („bramka nie czyta żadnego przełącznika”) zgadza się z kodem i z AD-20. AD-22 dostał właściwe zawężenie pozycji `desktop:`. Sprzeczności opisuję w M1, M5 i L1.

**Deferred.** Dwa wiersze o bramce nie pozwalają dwóm jednostkom rozejść się: wybór kroków po ścieżkach jest odrzucony z progiem, a testy w `Release` wracają tylko z nową różnicą zachowania, którą „Konfiguracja” i tak kieruje do architektury.

---

## High

### H1. Inwentarz runnera `selftest:` nie ma źródła ani formatu

- **Miejsce:** AD-20 „Raport bramki” (linia 1074), AD-22 „Plik mapy” (1148) i „Test mapy” (1164).
- **Dowód:** AD-22 dopuszcza `tests` z runnerem `selftest` (`<check>#<przypadek>`) i wymaga, żeby każda nazwa była „w inwentarzu bramki jako wykonana i zaliczona”. AD-20 mówi: „Dziś inwentarz to TRX; reporter JSON Vitest i reporter `node --test` dochodzą z epiką mapy”. Źródła dla `selftest` brak. Runner self-testów drukuje tylko `PASS|FAIL <check> [5.1|7]` (`run-all-check-selftests.ps1:15`), a pliki `<check>-<edycja>.out.txt` mają formaty checków. Grep 25 checków za literałem linii przypadku (`'PASS {0}`, `"PASS `, `'PASS `): 5 checków nie ma żadnego (np. `check-browserhost-cdp-reset.ps1`, `check-home-s10.ps1`, `check-netflix-preflight.ps1`), inne mają 1–4 różne formy. Format linii przypadku nie jest więc wspólny. Czyste checki (np. przypadki `check-run-entries`, a po epice 4 przypadki Edge headless) nie mają żadnego runnera na zamkniętej liście.
- **Skutek:** tracer epic-mapa-pokrycia („schemat mapy i test bijekcji na jednym checku”) musi wymyślić parser. Każdy następny ticket dopisze własny parser albo zmieni format checku. Pozycji `covered` z `selftest:` nie da się sprawdzić jednolicie.
- **Poprawka:** w AD-20 „Raport bramki” dopisać:
  - linię przypadku self-testu i czystego checku, jedną dla wszystkich checków (np. `CASE <przypadek> PASS|FAIL` albo istniejące `PASS|FAIL <przypadek>` z `Report`), wypisywaną przez funkcję modułu;
  - plik inwentarza: `<LogDir>\selftests\<check>-<edycja>.out.txt` (już jest) i `<LogDir>\<check>-<edycja>.log` dla czystych checków;
  - regułę: przypadek jest „wykonany i zaliczony”, gdy ma PASS w obu edycjach;
  - w AD-22 runner dla przypadku czystego checku (np. `check:<check>#<przypadek>`) albo zdanie, że `selftest:` obejmuje też czyste checki.
  Kolejność: przed tracerem epiki mapy.

## Medium

### M1. AD-18: zdanie o `merge_checks` i Edge headless jest nieaktualne

- **Miejsce:** AD-18 „Bramka bez pulpitu”, linia 982.
- **Dowód:** „Dzisiejsze `merge_checks` już tak działają: `check-checks-module.ps1` uruchamia Edge headless przy `live_checks = false`.” Od ticketu 2.6 `merge_checks` woła bramkę, a bramka woła `check-checks-module` z `-NoDesktop` (`run-gates.ps1:116`), który pomija przypadki Edge (`check-checks-module.ps1:1329`). AD-20 linia 1066 mówi to samo. Zaktualizowany AD-18 przeczy więc AD-20 i kodowi.
- **Poprawka:** „Edge headless warstw L3 i L4 nie jest żywym biegiem. Do epic-kontrakt-strony-headless bramka nie uruchamia Edge headless (AD-20, `-NoDesktop`); potem uruchamia go L3 i przypadki `check-checks-module.ps1`.”

### M2. Zbiór przypadków Edge headless jest podany wzorcem, który łapie 6 z 7; licznik R8 miesza Edge z pulpitem

- **Miejsce:** AD-20 linia 1066 i 1071, AD-18 tabela L4 (973), AD-22 linia 1163, R8 (1378), ADR 2.
- **Dowód:** spine i ADR mówią „przypadki Edge headless `fetch-interceptor-live*` (dziś 7)”. Siódmy przypadek to `fetch-interceptor-body-file-is-an-optional-parameter` (`check-checks-module.ps1:153`, `:1397`): leży w bloku Edge, ale wzorzec go nie łapie. Epika mapy ma „rozdzielić listę” według tego opisu; wzorzec da temu przypadkowi pozycję `desktop:`, a usunięte `id` nie wraca (AD-22). Dalej: `CHECKS … desktopExcluded=30` liczy 14 pominięć Edge jako „desktop”, a R8 to „liczba pominiętych testów `Desktop`”. Spine nie mówi, jaką linię i jaki licznik dostaje pominięty przypadek Edge po rozdziale i przed epiką 4.
- **Poprawka:**
  - nazwać 7 przypadków wprost albo wymagać osobnej listy w checku (np. `$edgeHeadlessCases`) i wtedy mówić o liście, nie o wzorcu;
  - ustalić kontrakt po rozdziale: `NODESKTOP excluded=<n>` liczy tylko pulpit (dziś 8), a przypadki Edge do epiki 4 mają osobną linię (np. `SKIP <przypadek>: edge-deferred DW-409`) i osobny licznik w raporcie;
  - R8 i `CHECKS desktopExcluded` liczą tylko pulpit.
  To samo w ADR 2.

### M3. Po powrocie do bramki przypadki Edge mają drugą ścieżkę `SKIP`

- **Miejsce:** AD-19 linia 1020, AD-20 linia 1066, ADR 2.
- **Dowód:** reguła zamienia na FAIL tylko `SKIP fetch-interceptor-live: msedge.exe not found`. Check ma też `SKIP fetch-interceptor-live: port 9228 is busy` (`check-checks-module.ps1:1331`) i stały port 9228 (`:82`). AD-19 dla L3 wymaga `--remote-debugging-port=0` i `DevToolsActivePort`. Zajęty port da zieloną bramkę bez biegu przypadków: to ta sama klasa wady co DW-347.
- **Poprawka:** w AD-19 albo AD-20: „W bramce każdy `SKIP` przypadku Edge headless to FAIL kroku. Przypadki Edge headless w `check-checks-module.ps1` biorą port tak jak L3 (port 0 i `DevToolsActivePort`).” Dopisać to do zakresu poprawki DW-409 w epice 4.

### M4. Kto wykrywa Edge i loguje jego wersję w bramce

- **Miejsce:** AD-20 „CI” (1084), AD-19 „Przeglądarka L3” (1020).
- **Dowód:** spine: „Gdy przyjdzie krok L3, bramka loguje wersję Edge” i „brak `msedge.exe` to FAIL bramki”. `RunGatesScriptTests.The_script_starts_no_app_no_browser_and_no_live_check` zabrania tekstu `msedge` w `run-gates.ps1` (`RunGatesScriptTests.cs:86-89`). Epika 4 może więc dodać wykrycie do skryptu (i zmienić test) albo do harnessu. Dwa tickety mogą zrobić to w dwóch miejscach.
- **Poprawka:** „Harness L3 (`tools/cdp.mjs`, konfiguracja `vitest.edge.config.ts`) znajduje `msedge.exe`, wypisuje jedną linię `EDGE <wersja> <ścieżka>` i daje FAIL bez Edge. `run-gates.ps1` nie nazywa Edge; linię przenosi z logu kroku do raportu.”

### M5. Lista plików reguły granicy żywego checku jest niepełna

- **Miejsce:** AD-18 „`-SelfTest` to L4” (993) i „Słowa w AGENTS.md” (992).
- **Dowód:** zamknięta lista: AGENTS.md, `sessions.md`, `fp-ticket-lead`, `fp-verification`. Regułę niosą też pliki z Binds AD-18: `_bmad/custom/bmad-build.toml:6`, `_bmad/custom/bmad-build-auto.toml:19` i komentarz `live_checks` w `_bmad/custom/fp-lead-core.toml:23-34`. `bmad-build.toml` i `bmad-build-auto.toml` mówią „launch no app, no Edge” / „Do not launch the app, Edge” bez wyjątku Edge headless. Etap dev epiki 4 (`bmad-build-auto`) dostanie więc zakaz Edge, a jego ticket buduje L3 i uruchamia bramkę z `test:edge`.
- **Poprawka:** rozszerzyć listę w obu punktach na każdy plik z Binds AD-18, który niesie regułę (dopisać trzy pliki powyżej). Dopisać, że poprawka wyjątku Edge headless w `bmad-build.toml` i `bmad-build-auto.toml` idzie przed pierwszym ticketem L3, tak jak dla AGENTS.md. Właściciel: Smithy przez Program Leada.

### M6. Reguła „liczby tylko z plików tego biegu” jest podana jak stan dzisiejszy

- **Miejsce:** AD-20 linia 1074.
- **Dowód:** „Liczby pochodzą tylko z plików tego biegu: folder, którego skrypt nie wyczyści, daje FAIL kroku, albo bieg pisze do świeżego podfolderu (DW-418).” Kod: czyszczenie z `ErrorActionPreference = Continue` (`run-gates.ps1:93`, `:653-654`) i rekursywne czytanie TRX (`:198`); DW-418 jest `open`. Punkt `-NoDesktop` w tym samym AD robi to dobrze („dziś test sprawdza tylko nazwę (DW-419)”). Epika mapy dopisze nowe pliki inwentarza (Vitest JSON, `node --test`); stary plik spełni „wykonana i zaliczona”.
- **Poprawka:** dopisać „Dziś skrypt tego nie robi (DW-418, open).” i „Każdy nowy plik inwentarza (epika mapy, epika 4) spełnia tę regułę od pierwszego ticketu.”

### M7. Prevents „zawieszony krok bez raportu” nie ma reguły, która go wymusza

- **Miejsce:** AD-20 Prevents (1044) i „Zmiany CI”, punkt 1 (1088).
- **Dowód:** `ci.yml:18` i `release.yml:17` mają `timeout-minutes: 60`, a `-StepTimeoutMinutes` ma domyślnie 60 (`run-gates.ps1:85`). Punkt „Zmiany CI” tylko pozwala na zmianę po U1 („może zmienić”). `CiWorkflowTests` sprawdza tylko zakres 30–120 (`CiWorkflowTests.cs:326-328`); `ReleaseWorkflowTests` nie sprawdza limitu. Dla `release.yml` nierówność musi też liczyć pakiet, sprawdzenie i publikację.
- **Poprawka:** przenieść nierówność do Rule jako wymóg: „`timeout-minutes` każdego workflowu > czas bramki na runnerze + domyślny `-StepTimeoutMinutes` (+ kroki po bramce w `release.yml`). Do U1 obowiązuje `-StepTimeoutMinutes` ≤ `timeout-minutes` − 30.” Test workflowów czyta oba numery (domyślną wartość parametru z `run-gates.ps1`) i pada, gdy nierówność nie zachodzi.

### M8. Granice zmian `concurrency` są wewnętrznie sprzeczne

- **Miejsce:** AD-20 „Zmiany CI”, punkt 2 (1089).
- **Dowód:** „każdy commit na `master` i każdy PR ma jeden pełny bieg bramki. `ci.yml` może dostać `concurrency` z `cancel-in-progress`”. Dwa szybkie pushe na `master` z `cancel-in-progress` anulują bieg pierwszego. Grupa na ref wymaga `${{ github.ref }}`, a `CiWorkflowTests.The_file_holds_no_expression` zabrania wyrażeń; grupa bez wyrażenia jest jedna dla wszystkich gałęzi, więc push gałęzi anuluje bieg `master`. „Każdy commit” jest też za mocne: push kilku commitów daje jeden bieg dla głowy.
- **Poprawka:** „każda głowa pushu na `master` i każda głowa PR ma jeden pełny bieg. `concurrency` ma grupę na ref (jedyne dozwolone wyrażenie, test wyrażeń dostaje wyjątek), a `cancel-in-progress` nie dotyczy `master`.”

### M9. Wyjątek przejściowy nie ma potykacza, a pliki epik nie znają swoich zadań

- **Miejsce:** AD-20 linia 1066, ADR 2, `epic-mapa-pokrycia.md`, `epic-kontrakt-strony-headless.md`.
- **Dowód:** Prevents mówi „przypadek Edge headless, który na stałe zostaje poza bramką”. Jedyna kotwica to właściciel DW-409. `epic-kontrakt-strony-headless.md` (Done when 1–4) nie ma powrotu 7 przypadków, DW-409 ani wspólnego wyboru celu. `epic-mapa-pokrycia.md` nie ma rozdziału `$desktopCases`, a jej Boundaries mówią „Nie: … zmiana kroków istniejących checków”. Żaden test nie pada, gdy L3 wejdzie do bramki, a 7 przypadków nadal jest pominiętych.
- **Poprawka:** w handoffie aktualizacji dopisać pod `Open` zlecenie dla Initiative Leada → Sofia: linia `Notes` albo Done when w obu epikach. Dodać potykacz: test (np. w `RunGatesScriptTests`), który pada, gdy `Invoke-EdgeStep` nie jest pusty, a lista pomijana przez `-NoDesktop` nadal ma przypadki Edge.

### M10. Reguła self-testu nie zabrania zasobów pulpitu

- **Miejsce:** AD-20 „Self-testy” (1078), AD-18 „`-SelfTest` to L4” (993).
- **Dowód:** AD-20: „Self-test nie uruchamia aplikacji, Edge z oknem ani konta.” Nie ma tam okna, foregroundu, wejścia systemowego ani dźwięku. AD-18 wyznacza warstwę po zasobie, ale nowy punkt nazywa każdy bieg `-SelfTest` L4 z nazwy. Self-test, który otworzy okno, będzie więc „L4” i wejdzie do bramki, a w CI albo przy użytkowniku na ALDER weźmie pulpit.
- **Poprawka:** AD-20: „Self-test nie uruchamia aplikacji, Edge z oknem ani konta i nie używa pulpitu (okno, foreground, wejście systemowe, dźwięk; AD-18).” AD-18: „`-SelfTest` to L4, bo reguła self-testu (AD-20) zabrania zasobów pulpitu i konta.”

## Low

### L1. „zawsze tylko z `-Ref`” wobec `-SelfTest` w `merge_checks`

- **Miejsce:** AD-20 linia 1054 wobec 1078.
- **Dowód:** `merge_checks` woła też `run-gates.ps1 -SelfTest` w obu edycjach (`fp-lead-core.toml:53`). AD-21 (1110) mówi „`merge_checks` to tylko skrypt bramki”. Tekst `merge_checks` nie ma testu, tylko workflowy mają.
- **Poprawka:** „Bieg bramki wołają zawsze tylko z `-Ref`; `merge_checks` woła osobno `-SelfTest` (punkt „Self-testy”).” Opcjonalnie test Core, który czyta `merge_checks` i wymaga wywołania `run-gates.ps1 -Ref <ref>` bez innych parametrów.

### L2. Etykiety warstw testów w Core

- **Miejsce:** AD-20 linia 1063; AD-18 linia 993.
- **Dowód:** „Test L4 `CheckInventoryTests`” to klasa xUnit w `MediaStation.Core.Tests` (`CheckInventoryTests.cs:13`); wg tabeli AD-18 to L0 (strażnik źródeł) albo L1. Self-test bramki („to L4”) biegnie przez `RunGatesSelfTestTests` w kroku `dotnet-test`.
- **Poprawka:** „strażnik L0 `CheckInventoryTests`”; przy self-teście bramki dopisać, że biegnie w kroku `dotnet-test` jako test xUnit.

### L3. „tymi samymi słowami” bez wzorca; nieaktualny wpis memlogu

- **Miejsce:** AD-18 linia 993; `.memlog.md` (wpis „D14 po stronie architektury”).
- **Dowód:** pliki mówią „a `-SelfTest` run is a self-test, not a live check” (AGENTS.md:49, `sessions.md:35`, `fp-ticket-lead/SKILL.md:21`), ale `fp-verification/SKILL.md:20` mówi „A `-SelfTest` run of a check is a self-test”, a `bmad-build-auto.toml:19` „its `-SelfTest` run”. Memlog mówi, że poprawka `fp-verification` to Smithy (Open), a `d005a21` już ją zrobił.
- **Poprawka:** zacytować w AD-18 jedno zdanie EN jako wzorzec. Dopisać do memlogu, że D14 jest zamknięte przez `d005a21`.

### L4. „Konfiguracja”: reguła bez strażnika i luka `build:shell`

- **Miejsce:** AD-20 linia 1075, Deferred 1415, ADR 3.
- **Dowód:** reguła „nowa różnica zależna od konfiguracji idzie przez architekturę” nie ma testu. Wzór `#if DEBUG` nie łapie nowego `#if SHELL_DEV_SERVER`. W Debug cel `BuildWeb` uruchamia `npm run typecheck`, a nie `npm run build:shell` (`MediaStation.App.csproj:98-100`), więc bramka nigdy nie buduje bundla shella; błąd bundla widać dopiero w `package.ps1` na tagu.
- **Poprawka:** strażnik L0 z listą dozwolonych warunków konfiguracji w `src/` (dziś `MediaStationShellFromDevServer`, `SHELL_DEV_SERVER`). W wierszu Deferred dopisać, że `build:shell` pierwszy raz biegnie przy wydaniu.

### L5. Raport bramki nie opisuje kroków L3 i mapy

- **Miejsce:** AD-20 „Raport bramki” (1068-1074).
- **Dowód:** lista linii nie ma `MAP covered=… live-only=… gap=…` (AD-22, 1165) ani jej miejsca wobec `DOTNET` i `CHECKS`. `Invoke-EdgeStep` i `Invoke-MapStep` są wołane poza listą `$results` (`run-gates.ps1:657-658`), a werdykt czyta tylko `$results` (`:672`). Przy `skipped>0` raport nie podaje nazw testów (`:455-457` drukuje tylko `failed:`).
- **Poprawka:** dopisać nazwy kroków (np. `npm-test-edge`, `coverage-map`), regułę „każdy krok, także L3 i mapy, wchodzi do werdyktu jak inne”, miejsce linii `MAP` przed `GATE` i linię `skipped: <test>` dla każdego pominiętego testu.

### L6. „Czas bramki” bez nośnika w procesie Leadów

- **Miejsce:** AD-20 linia 1076.
- **Dowód:** reguła wiąże Epic Leada i Ticket Leada, ale `fp-lead-core` (`references/ticket-builds.md`) jej nie ma. Retro (L1) daje ją Smithy; memlog mówi, że architektura bierze z L1 tylko budżet.
- **Poprawka:** pod `Open` handoffu: Smithy dopisuje regułę do `fp-lead-core` (przez Program Leada).

### L7. Drobne w ADR 1 i AD-19

- **ADR 1, tytuł:** „liczy każdy niewykonany test jako pominięty” obejmuje też testy wycięte filtrem `Category!=Desktop`, których bramka nie liczy. Poprawka: „każdy test, który bieg wybrał, a nie wykonał”.
- **AD-19 „CDP w PowerShell” (1016):** reguła wyboru celu nie ma strażnika i nie mówi, co z filtrem w 13 skryptach (DW-409); Boundaries epiki 4 wykluczają migrację 15 plików. Poprawka: „Skrypty z listy zastanej przechodzą na funkcję wyboru celu razem z klientem (wiersz Deferred „15 plików”); nowy kod i moduł od epiki 4.”
- **ADR, język:** ADR są po polsku w `tools/`; to zgodne z dwoma istniejącymi ADR w `src/`, a `languages.toml` zalicza architekturę do artefaktów BMad. Bez zmiany.
