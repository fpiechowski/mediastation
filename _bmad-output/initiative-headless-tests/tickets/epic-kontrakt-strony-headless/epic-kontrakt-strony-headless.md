---
type: epic
tracker_id: "MED-20"
remote: "nimbalyst://MED-20"
tracker_status: backlog
title: "Kontrakt strony w headless Edge"
parent: initiative-headless-tests
covers: [R9]
after: [epic-granica-zywego-checku, epic-bramka-i-ci, epic-mapa-pokrycia]
assignee: ""
refined: true
risk: high
---

# Kontrakt strony w headless Edge

## Description

AD-19: warstwa L3 to Vitest z własnym klientem CDP w Node (`tools/cdp.mjs`, tryby `fixture`, `account-read`, `account-manual`), bez Playwrighta. Headless Edge (`--headless=new`, flagi AD-1 bez `--kiosk`, port 0) dostaje fixture'y przez `Fetch.enable` z `fulfillRequest` pod originem serwisu; reszta idzie do `failRequest`. Literały transportu pochodzą z `npm run contracts`. Per driver: `fixtures/layout.css` i `fixtures/screens.json`. `npm run test:edge` ma własną konfigurację i pliki `*.edge.test.ts`. Epika przywraca też do bramki 7 przypadków Edge headless z `check-checks-module.ps1` (L4, AD-20), które `-NoDesktop` pomija do tego czasu z powodu DW-409 (filtr celu w Edge 158 daje czerwień): `fetch-interceptor-live-holds-its-origin`, `-lets-another-origin-through`, `-holds-file`, `-stopped`, `-body-file-answers`, `fetch-interceptor-body-file-is-an-optional-parameter` i `fetch-interceptor-live-cleanup`. Wracają razem z poprawką DW-409 i z regułami AD-19: `--remote-debugging-port=0` i `DevToolsActivePort` zamiast stałego portu 9228, a każdy `SKIP` (brak `msedge.exe`, zajęty port) to FAIL kroku. Epika zamyka kontrakt drivera Netflixa na istniejących fixture'ach i dodaje do L0 strażnika, że lista 15 plików PowerShell z własnym `ClientWebSocket` (DW-404) nie rośnie.

## Outcome

Autor zmienia selektor drivera Netflixa i dostaje czerwony test na komputerze bez konta, bez foregroundu i bez żywego checku; sygnałem jest R9 inicjatywy.

## Done when

1. `npm run test:edge` biegnie w headless Edge na fixture'ach, bez konta i bez foregroundu, i jest krokiem bramki oraz `ci.yml` (R9).
2. Celowo zmieniony selektor w fixture'ze Netflixa daje czerwony wynik.
3. `tools/cdp.mjs` ma tryby `fixture` i `account-read`; strażnik L0 zabrania Playwrighta, Puppeteera i nowych klientów `ClientWebSocket` poza listą z DW-404.
4. Siedem przypadków Edge headless biegnie w bramce, lista odroczona `$deferredEdgeCases` jest pustym literałem `@()`, a linia `CHECKS … deferred=` ma 0; `deferred` większe od 0 daje FAIL, a test tekstu bramki (istnieje od 3.21) pada, gdy krok L3 jest w tabeli, a lista odroczona ma nazwę. DW-409 ma poprawkę i jest zamknięty. Linie `SKIP fetch-interceptor-live: …` znikają.
5. Port Edge headless to 0 w harnessie L3 i w tych przypadkach; reguła „`SKIP` = FAIL” obowiązuje oba; raport bramki ma linię `EDGE version=<x>` z logu kroku L3.
6. Luki mapy pokrycia, których właścicielem jest ta epika (16 pozycji w `tools/coverage-map.json` na 2026-12-06), mają test L3 albo zmieniony status w mapie; w mapie nie zostaje `gap` z właścicielem tej epiki.

## Boundaries

Harness L3, klient CDP, kontrakt Netflixa, strażnik, powrót 7 przypadków Edge headless do bramki (DW-409, port 0, `SKIP` = FAIL, linia `EDGE`, `deferred` = 0). Podziału list `-NoDesktop` nie robi ta epika: robi go epic-mapa-pokrycia, a ta epika tylko opróżnia listę odroczoną. Nie: sonda (epic-nocna-sonda-dryfu), pozostałe luki mapy (epic-luki-mapy), migracja 15 plików PowerShell poza tym, co robią inne tickety, drivery HBO Max i Disney+. Tryb `account-manual` istnieje tylko jako opis i strażnik; ręczne zrzuty zostają dzisiejsze.

## References

- parent — `_bmad-output/initiative-headless-tests/initiative-headless-tests.md`, R9, C4
- architecture — `_bmad-output/initiative-mediastation-mvp/architecture-mediastation/architecture-mediastation.md`, AD-1, AD-13, AD-18, AD-19
- research — `_bmad-output/research-headless-tests-nightly-smoke/research-headless-tests-nightly-smoke.md`, 5.2 (epic-kontrakt-strony-headless)
- register — DW-404 w `_bmad-output/initiative-mediastation-mvp/deferred-work.md`

## Notes

- Decision (2026-12-02 (auto), Sofia): tracer to jeden fixture Netflixa przez cały harness (start Edge, `Fetch`, wstrzyknięcie, jedna asercja); najmniej pewna część to zgodność wstrzyknięcia i transportu z hostem, stąd `risk: high`.
- Poza epiką: pytanie 3 badania (DRM w headless Edge); DRM jest wpisem live-only w mapie.
- Decision (2026-12-03 (auto), Sofia, po aktualizacji AD-19..AD-20 przez Winstona, commit 0f2e4f2): siedem przypadków Edge headless wraca w tej epice, bo to ona wprowadza reguły portu 0 i „`SKIP` = FAIL” (ADR `tools/adr-gate-nodesktop-skips-headless-edge-cases.md`). Przypadki nie dostają pozycji `desktop:` w mapie. Pierwszy ticket przypadków sprawdza, że lista odroczona istnieje (z epic-mapa-pokrycia); gdyby jej nie było, dzieli listę sam.
- Decision (2026-12-03 (auto), Sofia): ticket DW-409 idzie przed krokiem L3 w tabeli bramki albo razem z nim: bramka nie może mieć kroku L3 i niepustej listy odroczonej naraz.
- Decision (2026-12-03 (auto), Sofia, cięcie; maszyna ALDER): epika ma 15 wpisów w `tickets/tickets.toml`. Tracer bullet to tickety 1–4: literały transportu hosta w `npm run contracts`; `tools/cdp.mjs` z trybem `fixture`; harness Edge z portem 0 i `Fetch`; wstrzyknięcie bundla, transport hosta i jedna asercja na fixture'ze `browse`. Najmniej pewny jest ticket 3 (start Edge i `Fetch` w headless), `risk: high`. Dalej: 5 celowo zmieniony selektor daje czerwień (Done when 2); 6–7 powrót siedmiu przypadków Edge (DW-409, port 0, `SKIP` = FAIL, `deferred` = 0); 8 krok `npm-test-edge` w bramce i w `ci.yml`, linia `EDGE`, inwentarz `vitest-edge`; 9–11 kontrakt Netflixa na dziesięciu istniejących fixture'ach; 12 tryb `account-read`; 13 strażnik L0 (frameworki, lista 15 plików z `ClientWebSocket`, DW-404); 14 luki mapy tej epiki (Done when 6); 15 Refactor sweep.
- Decision (2026-12-03 (auto), Sofia): DW-409 idzie w dwóch ticketach przed krokiem L3: 6 (funkcja wyboru celu w module i poprawka przypadków) i 7 (lista odroczona znika, `SKIP` = FAIL, `deferred` = 0, DW-409 zamknięty). Krok `npm-test-edge` (ticket 8) jest po 7, więc bramka nie ma kroku L3 i niepustej listy odroczonej naraz. Funkcja wyboru celu w `tools/cdp.mjs` powstaje w tickecie 3, bo harness potrzebuje jej od pierwszego startu; moduł PowerShell dostaje tę samą regułę w tickecie 6.
- Decision (2026-12-03 (auto), Sofia): Done when 6 czytam tak: mapy pokrycia (`tools/coverage-map.json`) jeszcze nie ma, bo epic-mapa-pokrycia się buduje. Ticket 14 czyta mapę w momencie budowy i wybiera pozycje z `owner` równym tej epice; zamknięcie `gap` to test L3 albo zmiana statusu na `live-only` z powodem. Ticket stoi po wszystkich ticketach L3, żeby test mógł być wskazany z inwentarza.
- Decision (2026-12-03 (auto), Sofia): „Refactor sweep” przyjęty (epika ma więcej niż trzy wpisy). Zamykający test E2E odrzucony: `npm run test:edge` w bramce (ticket 8) i test mutacji (ticket 5) są zintegrowaną weryfikacją epiki.
- Decision (2026-12-03 (auto), Sofia): wszystkie wpisy mają `hitl = false`; `verify` bez żywych checków (żywe pozycje `not-applicable`, powód `live checks off`); headless Edge na fixture'ach jest dozwolony (AGENTS.md, AD-18). Tickety 1, 2 i 6 mogą biec obok siebie; reszta tworzy łańcuchy w tych samych plikach (harness 3, 4, 5, 9–11; bramka 7, 8; klient CDP 2, 12).
- Decision (2026-12-03 (auto), Sofia): DW-404 zostaje `open`: ticket 13 dodaje strażnika, że lista 15 plików nie rośnie, i linię `Update`; migracja plików nie jest w tej epice (Boundaries). Budżet bramki i limity (DW-410) zostają w epic-mapa-pokrycia (ticket 3.25, warunkowy); ticket 8 tylko mierzy czas nowego kroku, a o jego przyjęciu decyduje Epic Lead w Notes (AD-20, „Czas bramki”).
- Open question (Epic Lead; rozwiązane 2026-12-06, patrz Decision „doprecyzowanie po epic-mapa-pokrycia” niżej): epic-mapa-pokrycia jeszcze się buduje. Tickety 6 i 7 zależą od jego ticketu 3.21 (podział list `-NoDesktop`; ticket 7 dzieli listę sam, gdyby jej nie było), a tickety 8 i 14 od inwentarza i mapy (3.5, 3.6, 3.22). Epic Lead bierze tickety 1, 2 i 3 bez czekania.
- Decision (2026-12-03 (auto), Epic Lead, czas bramki, AD-20 „Czas bramki”): nowe kroki bramki są zatwierdzone: siedem przypadków Edge headless (ticket 7; kilka–kilkanaście sekund, jeden start Edge na przypadek) i `npm-test-edge` (ticket 8; Vitest z jednym Edge, rząd dziesiątek sekund). Plan ticketu podaje czas kroku z jednego biegu na ALDER. Czas bramki mierzę raz przed pierwszym scaleniem i raz po ostatnim; wzrost ponad 2 min wymaga osobnej decyzji.
- Decision (2026-12-06 (auto), Sofia, doprecyzowanie po epic-mapa-pokrycia; maszyna ALDER; master `ef3c2d2`): przegląd wszystkich ticketów wobec master. Epika 3 jest scalona, więc pytanie Epic Leada o 3.21, 3.5, 3.6 i 3.22 jest zamknięte: wszystko leży na master. Zmiany wpisów: 3, 4, 6, 7, 8, 9, 10, 11, 14, 15; nowe wpisy 16, 17 i 18. Wpisy 1, 2, 5, 12 i 13 są aktualne (klient `Cdp` w `tools/netflix-probe-common.mjs:149`, lista 15 plików z `ClientWebSocket` zgodna z `grep`, `tools/cdp.mjs` jeszcze nie istnieje). Tracer bullet (wpisy 1–4) bez zmian. Kolejność budowy: 1–10, 16, 11, 12, 13, 17, 18, 14, 15. Ticket 6 stoi po 3, więc obok wpisów 1 i 2 biegnie tylko 1 z 2; ticket 6 może biec obok 4 i 5.
- Decision (2026-12-06 (auto), Sofia): lista odroczona. Ticket 3.21 dał `$deferredEdgeCases`, linie `DEFERRED excluded=<n>`, pole `deferred=` w linii `CHECKS` i test potykacza w `RunGatesScriptTests`. Ticket 7 nie dzieli już list i nie pisze drugiego testu. Lista zostaje jako pusty literał `@()` (strażnik AST wymaga jednego przypisania, więc „lista znika” z pierwotnego opisu było błędne); powód `deferred DW-409` wychodzi z `$allowedSkipReasons`, `deferred` większe od 0 to FAIL, zaślepki self-testu bramki dostają 0.
- Decision (2026-12-06 (auto), Sofia): krok `npm-test-edge` (ticket 8). Mapa `$vitestStepRunners` i kolejność `$runnerOrder` z `vitest-edge` już są w `tools/run-gates.ps1` (3.6); ticket dodaje wiersz tabeli po `npm-test` i przed `selftests` i `coverage-map` (test mapy zostaje ostatnim krokiem i czyta `vitest-edge.jsonl`), usuwa `Invoke-EdgeStep` i odwraca dwa testy w `RunGatesScriptTests`, które zakładają stan sprzed L3. Baza czasu bramki do porównania: 1026 s (17,1 min) na master `ef3c2d2` (pomiar epiki 3, 2026-12-05). Zasada „przyrost ponad 2 min wymaga osobnej decyzji” z decyzji Epic Leada z 2026-12-03 zostaje.
- Decision (2026-12-06 (auto), Sofia): fixture'y Netflixa. Cięcie z 2026-12-03 liczyło 10 plików HTML; w `web/page/drivers/netflix/fixtures/` jest 19 (9 plików `watch*` dodały tickety 13.x, 2026-11-28/29). Ticket 4 (`screens.json`) i 11 (test pokrycia plików) liczą 19. Nowy ticket 16 obejmuje 9 plików `watch*` (po 10, przed 11); ticket 11 czeka na 16.
- Decision (2026-12-06 (auto), Sofia): luki mapy pokrycia. Mapa ma 31 `gap`; 16 ma właściciela `epic-kontrakt-strony-headless`: `check-shell-long-title#all`, `check-netflix-screens#1`–`#8`, `check-netflix-playback#2` i `#5`, `check-netflix-dpad#3`, `#4`, `#5`, `#7`, `#12` (pozostałe 15: `epic-luki-mapy`). Przypisanie: screens #1, #2, #5, #8 i dpad #3, #4, #5 do ticketu 9; screens #3, #4 i dpad #7 do 10; screens #7 i dpad #12 do 11; screens #6 do 16 i 10; playback #2 i #5 do nowego ticketu 17 (żaden z istniejących nie wstrzykuje modelu odtwarzacza); `check-shell-long-title#all` do nowego ticketu 18 (`risk: high`: AD-19 nie opisuje L3 na zbudowanym Shellu; wyjście: pozycja `live-only` z powodem). Ticket 14 jest jedynym autorem zmian w `tools/coverage-map.json` i czeka na 11, 13, 17 i 18.
- Decision (2026-12-06 (auto), Sofia): DW-454 (właściciel: ta epika). Część (b) (nieaktualny komentarz `Invoke-EdgeStep`) robi ticket 8, bo usuwa tę funkcję. Części (a) (zdublowane pomocniki w `run-gates.ps1`) i (c) (liczby w nazwach przypadków `check-dpad-verdict`) to sprzątanie: ticket 15 (Refactor sweep). Nowy ticket nie jest potrzebny.
- Decision (2026-12-06 (auto), Sofia): DW-463 (testy z czekaniem na zegarze ściany rosną 2–3 razy pod obciążeniem). Ticket 3 zapisuje regułę dla harnessu: czeka na zdarzenie albo stan, nie na stały czas; ticket 9 stosuje ją do przypadku 10 s (`check-netflix-screens#8`). Bramka może zrobić się czerwona pod równoległym obciążeniem; to znany efekt, nie błąd tej epiki.
- Decision (2026-12-06 (auto), Sofia): wpis DW-410 (budżet bramki i limity, ex 3.25) nie wchodzi do tej epiki w tym przeglądzie; czeka na decyzję użytkownika (Initiative Lead). Wpisy 5, 12 i 13 nie zmieniają się.
- Decision (2026-12-11 (auto), Epic Lead, czas bramki, AD-20 „Czas bramki”; maszyna ALDER): pomiar końcowy na `master` `87317203` w głównym checkoucie po ostatnim merge'u: GATE PASS, suma kroków 1155,6 s, czyli +129,6 s wobec 1026 s (koniec epic-mapa-pokrycia), ponad regułę 2 min. Przyrost zostaje. Powód: krok `npm-test-edge` (106 testów, jeden Edge na przypadek; 12 s przy 22 testach w 4.8, ok. 100 s teraz) i siedem przypadków Edge w `check-checks-module` (ok. +9 s na edycję PowerShella). To jest cena kontraktu strony w bramce (Done when 1 i 4). Wariant do rozważenia przy następnym teście L3: jeden Edge na suitę (ok. -14 s przy 44 testach, plan 4.9). Retro: E1.
- Done when 6 spełnione (2026-12-11 (auto), Epic Lead): 16 pozycji mapy z `owner` równym tej epice ma status `covered` z nazwami z inwentarza, 0 `live-only`; ticket 4.14, merge `ae7ec5e`; `MAP covered=18 live-only=252 gap=15`, pozostałe 15 `gap` ma `epic-luki-mapy`. Retro: E3.
