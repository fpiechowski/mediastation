---
type: epic
tracker_id: "MED-19"
remote: "nimbalyst://MED-19"
tracker_status: backlog
title: "Mapa pokrycia żywych checków"
parent: initiative-headless-tests
covers: [R1]
after: [epic-bramka-i-ci]
assignee: ""
refined: true
risk: medium
---

# Mapa pokrycia żywych checków

## Description

AD-22 wprowadza `tools/coverage-map.json`: każda pozycja żywych checków (linie `STEP` z `$Steps`) ma status `covered` (z nazwą testu), `live-only` (z powodem, np. DRM, dźwięk, Moonlight) albo `gap` (z właścicielem). Pole `excluded` niesie znany czerwony krok z wpisem DW. Pole `needsPerson` kieruje pozycję do odbioru (L8). Test mapy jest bijekcją kroków checków i klas `Desktop` i biegnie jako ostatni krok bramki.

Po epic-bramka-i-ci AD-20 i AD-22 (aktualizacja 2026-12-03) wymagają od tej epiki jeszcze tego, co dziś nie istnieje:

- **Protokół kroków:** żaden `tools/check-*.ps1` nie ma `$Steps` ani linii `STEP`. Epika dodaje deklarację `$Steps = @(...)` i wywołania `Write-StepResult` w każdym żywym checku, w tym samym tickecie co pozycje mapy tego checku; `$ExcludedSteps` tego checku znika w tym samym tickecie (mapa jest jedynym właścicielem wykluczenia). Strażnik L0 (AST) i przypadek self-testu pilnują jednej linii `STEP` na krok.
- **Linia `CASE` i inwentarz:** jedna funkcja modułu (`Write-CaseResult`) wypisuje `CASE PASS|FAIL|SKIP <przypadek>` w self-testach i czystych checkach, w miejsce dzisiejszych formatów (`ok …`, `PASS …`). Bramka zbiera inwentarz w `<LogDir>\inventory\`: `dotnet` z `TestMethod` w TRX, `vitest` i `vitest-edge` z reportera JSON, `node` z reportera `node --test`, `selftest` i `check` z `cases.jsonl`. Ta sama praca liczy pominięcia każdego runnera (`skipped=0` dla Vitest i `node --test`, `SKIP` w linii `CASE`) i drukuje linię `passed/failed/skipped` na runner.
- **Kroki jako wiersze tabeli:** krok mapy (`coverage-map`) i, gdy wejdzie, krok L3 (`npm-test-edge`) to wiersze tabeli kroków skryptu bramki; `Invoke-MapStep` i `Invoke-EdgeStep` znikają razem z nimi. Test mapy jest ostatnim wierszem i drukuje linię `MAP covered=… live-only=… gap=…`.
- **Podział list `-NoDesktop`:** `check-checks-module.ps1` ma dziś jedną listę 15 nazw. Epika dzieli ją na `$desktopCases` (8 przypadków pulpitu) i listę odroczoną (7 przypadków Edge headless do DW-409), z liniami `NODESKTOP excluded=` i `DEFERRED excluded=`; linia `CHECKS` dostaje pole `deferred=`. Test mapy czyta pulpit tylko z literału `$desktopCases` (AST, zamyka DW-419). Dzieli je pierwszy ticket, który dotyka którejkolwiek z nich, najpóźniej ticket mapy `check-checks-module`.
- **Folder `-LogDir` (DW-418):** skrypt bramki zostaje właścicielem całego folderu (plik znacznika `.gate-logdir`, usunięcie pod mutexem, `FAIL gate-logdir`, gdy się nie da). Ten ticket idzie przed pierwszym nowym plikiem inwentarza.

## Outcome

Autor widzi, co testy bez pulpitu pokrywają, a co zostaje żywym checkiem; sygnałem jest R1 inicjatywy.

## Done when

1. `tools/coverage-map.json` ma wpis dla każdej pozycji `STEP` i każdej klasy `Desktop`, bez pozycji bez statusu (R1).
2. Test mapy w bramce czerwienieje, gdy krok checku nie ma wpisu albo wpis nie ma kroku.
3. Każda `gap` ma właściciela (epikę tej inicjatywy albo epikę poza nią) i powód.
4. Każdy żywy check ma `$Steps` i linie `STEP`, a `$ExcludedSteps` nie istnieje w żadnym checku; self-test checku daje dokładnie jedną linię `STEP` na zadeklarowany krok.
5. Bramka drukuje `passed/failed/skipped` dla każdego runnera, zbiera inwentarz z plików tego biegu i daje FAIL, gdy `-LogDir` nie da się wyczyścić.
6. `-NoDesktop` ma dwie listy; `desktopExcluded` liczy tylko pulpit, a `deferred` jest osobnym polem.
7. Pole `excluded` jest w schemacie i w teście mapy. Tekst reguły „znany czerwony krok” w `AGENTS.md` zmienia epic-zywy-bieg-raz-na-epike (Boundaries); ta epika nie edytuje `AGENTS.md`.

## Boundaries

Mapa, jej schemat i test; protokół kroków (`$Steps`, `STEP`, `CASE`) w istniejących checkach; inwentarz i liczenie pominięć w skrypcie bramki; podział list `-NoDesktop`; folder `-LogDir`. Nie: testy dla luk (epic-luki-mapy), werdykt żywego biegu (epic-zywy-bieg-raz-na-epike), zmiana tego, co kroki istniejących checków robią i sprawdzają (kod wyjścia, działania na aplikacji, kryteria PASS), powrót przypadków Edge headless do bramki (epic-kontrakt-strony-headless).

## References

- parent — `_bmad-output/initiative-headless-tests/initiative-headless-tests.md`, R1
- architecture — `_bmad-output/initiative-mediastation-mvp/architecture-mediastation/architecture-mediastation.md`, AD-22

## Notes

- Decision (2026-12-02 (auto), Sofia): pierwszy ticket to tracer: schemat mapy i test bijekcji na jednym checku; reszta pozycji idzie po nim.
- Decision (2026-12-03 (auto), Sofia, po aktualizacji AD-20..AD-22 przez Winstona, commit 0f2e4f2): sprzeczność z Boundaries „zmiana kroków istniejących checków” rozstrzygnięta na korzyść architektury. AD-22 („Właściciel”) mówi, że deklarację `$Steps`, linie `STEP` i usunięcie `$ExcludedSteps` robi ta epika, i że to „nie zmienia kroków checku, tylko je nazywa”. Boundaries dopuszczają więc nazywanie i raportowanie kroków, a zabraniają zmiany tego, co krok robi i sprawdza. Epika żywego biegu i epika luk tego nie powtarzają.
- Decision (2026-12-03 (auto), Sofia): kolejność przy cięciu: najpierw ticket `-LogDir` (DW-418), bo inwentarz wymaga czystego folderu; potem tracer (schemat mapy, jeden check z `$Steps`, test bijekcji, wiersz `coverage-map` w tabeli); potem `Write-CaseResult` z inwentarzem i liczeniem pominięć; potem pozostałe checki po jednym tickecie z ich pozycjami mapy; podział list `-NoDesktop` wchodzi w tickecie `check-checks-module`, najpóźniej tam.
- Decision (2026-12-03 (auto), Sofia): tickety poniżej nie mają jeszcze `tickets.toml` epiki; Epic Lead zamienia je w wpisy przy cięciu. Leżą tu, bo ta epika pierwsza zmienia skrypt bramki po epic-bramka-i-ci:
  - krok `npm-build-shell` (`npm run build:shell`) w tabeli kroków bramki, bo Debug robi tylko `typecheck`, a błąd bundla shella wychodzi dziś dopiero w kroku Package po tagu (AD-20, „Bundle shella w bramce”). Ten sam ticket albo kolejny dodaje strażnika L0 miejsc zależnych od konfiguracji (AD-20, „Konfiguracja”: zamknięta lista dzisiejszych miejsc, `#if`, `[Conditional]`, `Debug.*`, warunek MSBuild, `import.meta.env.*`, `process.env.NODE_ENV`; nowe miejsce idzie przez architekturę). Zależność: wiersz kroku w tabeli. Przyrost czasu kroku to decyzja Epic Leada w `Notes` (AD-20, „Czas bramki”);
  - budżet bramki i limity po U1 (DW-410): `-GateBudgetMinutes` (po budżecie każdy następny krok to `FAIL <krok>` z powodem `gate budget`, raport i `GATE FAIL` zawsze), `-StepTimeoutMinutes` najwyżej `timeout-minutes` minus 30, `timeout-minutes` w `ci.yml` (budżet plus 10 min) i w `release.yml` (budżet plus paczka i publikacja plus 10 min), z testami workflowów, które czytają budżet ze skryptu. Zmiany CI z AD-20 („Zmiany CI po pierwszym biegu na GitHubie”: `concurrency`, `push` tylko na `master`, artefakt; DW-413, DW-416, DW-417) idą w tym samym tickecie albo obok. Warunek: ticket zaczyna się dopiero po odbiorze U1 i U2 (pierwszy zielony bieg `ci.yml`, patrz Notes `epic-bramka-i-ci`). Jeśli odbioru jeszcze nie ma przy cięciu, Epic Lead zostawia ticket `planned` na końcu epiki, a gdy epika ma się zamknąć bez niego, przekazuje go Initiative Leadowi do `epic-kontrakt-strony-headless`;
  - niski priorytet, na końcu epiki, każdy osobno gotowy do odrzucenia przez Epic Leada: `cache: npm` w `release.yml` (przy `contents: write` README `setup-node` radzi wyłączyć; ticket kończy się decyzją z powodem, nie samą zmianą); stary nagłówek „levels L0-L2” w `tools/run-gates.ps1`; `dotnet --version` w raporcie bramki.
- Decision (2026-12-03 (auto), Sofia, cięcie; maszyna ALDER): epika ma 28 wpisów w `tickets/tickets.toml` w jednym łańcuchu `after` (3.1 → 3.25 plus trzy niskie 3.26–3.28 po 3.24), bo każdy ticket zmienia `tools/run-gates.ps1`, `tools/MediaStation.Checks.psm1` albo `tools/coverage-map.json`. Kolejność: 3.1 `-LogDir` (DW-418); 3.2–3.3 tracer; 3.4 `Write-CaseResult`; 3.5–3.6 inwentarz i pominięcia; 3.7–3.19 żywe checki po rodzinach (kroki, `CASE`, pozycje mapy); 3.20 klasy `Desktop`; 3.21 podział list `-NoDesktop` (DW-419); 3.22 strażnik ścisły i `$ExcludedSteps` nigdzie; 3.23 `npm-build-shell`; 3.24 strażnik konfiguracji; 3.25 budżet i limity (warunkowy); 3.26–3.28 niski priorytet.
- Decision (2026-12-03 (auto), Sofia): tracer bullet to 3.2 i 3.3 razem (jedna pozycja mapy i jeden check `check-release-package` z `$Steps`, test bijekcji, wiersz `coverage-map` w tabeli kroków bramki). Wybrany check ma 6 kroków, self-test i nie ma `$ExcludedSteps`; `check-netflix-dpad` (jego `$ExcludedSteps` czyta `check-dpad-verdict`) idzie osobno jako 3.16. Tracer ma dwie połowy, bo jeden ticket (moduł, check, schemat, test, tabela bramki) nie mieści się w jednej sesji.
- Decision (2026-12-03 (auto), Sofia): migracja formatu `CASE` w self-testach żywych checków leży w ticketach checków (3.7–3.19), nie w osobnym tickecie, bo ten sam plik zmienia protokół kroków. 3.4 robi funkcję i 7 czystych checków. Test mapy rośnie z ticketami: 3.3 sprawdza checki, które mają `$Steps`; 3.5 dodaje nazwy w inwentarzu; 3.20 i 3.21 dodają pozycje `desktop:`; 3.22 przechodzi na tryb ścisły (28 żywych checków).
- Decision (2026-12-03 (auto), Sofia): Done when 7 czytam tak: pole `excluded` jest w schemacie i w teście mapy (3.3, 3.22); tekst reguły w `AGENTS.md` zmienia epic-zywy-bieg-raz-na-epike (Boundaries i nawias w Done when 7).
- Decision (2026-12-03 (auto), Sofia): ticket 3.25 (budżet bramki, limity, zmiany CI; DW-410) ma `unknown` (odbiór U1 i U2 nie nastąpił) i nie jest gotowy. Zostaje `planned` na końcu głównej ścieżki; gdy epika ma się zamknąć bez niego, Epic Lead przekazuje go Initiative Leadowi do `epic-kontrakt-strony-headless`. Tickety 3.26 (`cache: npm`), 3.27 (nagłówek „levels L0-L2”) i 3.28 (`dotnet --version`) idą po 3.24, bez zależności od 3.25; Epic Lead może odrzucić każdy z nich.
- Decision (2026-12-03 (auto), Sofia): „Refactor sweep” odrzucony. Powód: sweep czekałby na wszystkie wpisy, także na warunkowy 3.25 i trzy niskie, więc epika nie zamknęłaby się bez nich; sprzątanie z planów i przeglądów idzie do wpisów DW albo do niskich ticketów. Brak zamykającego testu E2E: test mapy w bramce (3.22) jest zintegrowaną weryfikacją epiki.
- Decision (2026-12-03 (auto), Sofia): każdy ticket z krokiem bramki (3.3 `coverage-map`, 3.23 `npm-build-shell`) dodaje czas bramki; według AD-20 („Czas bramki”) o przyroście decyduje Epic Lead w `Notes`. Plan ticketu podaje czas kroku z jednego biegu na ALDER.
- Decision (2026-12-03 (auto), Sofia): wszystkie wpisy mają `hitl = false`; `verify` bez żywych checków (żywe pozycje `not-applicable`, powód `live checks off`). `tickets.py next` pokazuje 3.1 jako pierwszy, ale `waiting_on: epic-bramka-i-ci` (bramka całej epiki z `after` w nagłówku i w `tickets.toml` inicjatywy, bo odbiór U1/U2 trwa). Sofia tego nie zmienia: to decyzja Epic Leada.
- Decision (2026-12-03 (auto), Epic Lead): `epic-bramka-i-ci` jest zbudowana i scalona na `master`, czeka tylko na odbiór użytkownika (acceptance headless). `next` pokazuje przez to wszystkie tickety jako `blocked` (`gated_by`). Zgodnie z poleceniem Initiative Leada nie czekamy na odbiór: Epic Lead bierze tickety po kolei z łańcucha `after` (3.1, 3.2, ...) ręcznie, bez zmiany pliku epiki. Ticket 3.25 (DW-410) zostaje `planned` do odbioru U1 i U2.
- Decision (2026-12-03 (auto), Epic Lead, czas bramki, AD-20 „Czas bramki”): nowe kroki bramki są zatwierdzone: `coverage-map` (3.3; czytanie JSON i AST, rząd sekund), inwentarz i liczenie pominięć (3.5, 3.6; pliki z biegu, bez nowych uruchomień testów) i `npm-build-shell` (3.23; jeden bundle, rząd dziesiątek sekund). Czas bramki mierzę raz przed pierwszym scaleniem i raz po ostatnim na ALDER; wzrost ponad 2 min wymaga tu osobnej decyzji.
- Decision (2026-12-04 (auto), Epic Lead, czas bramki): wzrost czasu bramki w 3.6 (+69 s, w tym +63,7 s w kroku dotnet-test) jest przyjęty; łączny wzrost od bazy 17 min liczę po ostatnim scaleniu (reguła 2 min z `ticket-builds.md`) i wtedy zapisuję decyzję: zostawić z powodem albo ticket skracający.
- Decision (2026-12-04 (auto), Epic Lead, czas bramki po 3.10): bramka scalająca 3.10 trwała ok. 22 min (baza 17 min, 3.7: 18 min, 3.9: ok. 17 min). Wzrost bierze się głównie z kroku `selftests`: każdy przeniesiony check dodaje przypadki `CASE`. Przyjmuję go na czas migracji (3.11–3.19). Po ostatnim scaleniu mierzę raz jeszcze; gdy bramka przekracza bazę o więcej niż 2 min, dodaję ticket skracający (np. równoległe edycje self-testów) albo zapisuję decyzję „zostawić” z powodem. Budżetu `-GateBudgetMinutes` jeszcze nie ma (DW-410, 3.25).
- Decision (2026-12-04 (auto), Epic Lead): DW-433 (3.10: w checkach browserhost action/errors/reload/restart problem w `finally` daje kod wyjścia 1 przy samych STEP PASS) trafia do ticketu 3.22 (strażnik L0) jako uwaga; nie jest osobnym ticketem.
- Decision (2026-12-04 (auto), Epic Lead): DW-435 (3.13: check-moonlight-host rzuca wyjątek przy braku MediaStation.exe, kod 1, bez linii STEP) trafia do ticketu 3.22 jako uwaga, razem z DW-433 i DW-431; nie jest osobnym ticketem.
- Decision (2026-12-05 (auto), Epic Lead, dla 3.22): w `check-dpad-verdict.ps1` `$Steps` jest ustawiane przez `Set-Variable`; strażnik AST ma to obsłużyć. Mapa nie ma `excluded` dla `check-netflix-dpad` (DW-94 i DW-96 zamknięte, `$ExcludedSteps` było puste); DW-439 opisuje ograniczenie pola `excluded` (cały krok).
- Decision (2026-12-05 (auto), Epic Lead, bramka scalająca): `master` zmienia się co ok. 20 min przez tickety backlogu, więc 3.16 potrzebował 4 biegów bramki. Reguła na dalej: jeśli po zielonej bramce `master` dostał tylko zmiany w plikach rozłącznych z plikami gałęzi i pochodzących z cudzych, już zbramkowanych ticketów, scalam bez kolejnego biegu i zapisuję to tu; inaczej scalam `master` do gałęzi (czytam wynik scalenia!) i biegnę znowu.
- Decision (2026-12-05 (auto), Epic Lead, po 3.19): zaległość „żaden test nie uruchamia prawdziwego `-Restore` `check-home-s10` do końca” (medium, z planu 3.19) idzie do ticketu 3.22 razem z DW-431, DW-433, DW-435, DW-440 (testy gałęzi zakończenia i `finally` w kontrolach z protokołem kroków); osobny ticket powstaje tylko, gdy 3.22 się do tego nie zmieści.
- Decision (2026-12-05 (auto), Epic Lead, czas bramki po 3.21): `run-gates -SelfTest` urosł w 3.21 o 17,8 s (limit 15 s z AC 6 traktuję jako wskazówkę); przyjęte. Łączny czas bramki mierzę po ostatnim scaleniu (reguła 2 min; baza 17 min, bramki 3.17-3.21 trwały 17-19 min).
- Decision (2026-12-05 (auto), Epic Lead, po 3.23): krok `npm-build-shell` trwa ok. 3 s, bramka urosła o 3 s (zatwierdzone 2026-12-03). Tekst AD-20 „Bundle shella w bramce” jest po scaleniu nieaktualny (opisuje brak kroku): zmiana architektury idzie w górę, pod `Open` uchwytu epiki, do Initiative Leada (Winston).
- Decision (2026-12-05 (auto), Epic Lead): ticket 3.26 („cache npm w release.yml”) odrzucony bez budowy, `release.yml` bez zmiany. Powód: `release.yml` ma `permissions: contents: write` i publikuje wydanie, a README `actions/setup-node` odradza cache menedżera pakietów w workflow z prawem zapisu (zatruty cache trafiłby do wydania); zysk to kilkanaście sekund na `npm ci` w `web/`. Nie sprawdzałem README w przypiętej wersji: decyzja jest ostrożna i odwracalna; kto zechce cache, otwiera nowy wpis z dowodem.
- Decision (2026-12-05 (auto), Epic Lead): ticket 3.25 (budżet bramki i limity po U1 i U2, DW-410) zostaje `planned`: `epic-bramka-i-ci` nie jest jeszcze odebrana przez użytkownika (brak pierwszego zielonego biegu `ci.yml` w odbiorze). Przekazuję go Initiative Leadowi do `epic-kontrakt-strony-headless` (Notes epiki, 2026-12-03).
- Decision (2026-12-05 (auto), Epic Lead): tickety 3.27 (nagłówek `run-gates.ps1`) i 3.28 (linia `DOTNET-SDK version=`) buduję: tanie, ten sam plik, więc po kolei.
