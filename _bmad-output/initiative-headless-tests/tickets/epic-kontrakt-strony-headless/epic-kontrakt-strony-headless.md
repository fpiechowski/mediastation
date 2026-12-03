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
4. Siedem przypadków Edge headless biegnie w bramce, nie ma ich na liście odroczonej `-NoDesktop`, a linia `CHECKS … deferred=` ma 0; `deferred` większe od 0 daje FAIL, a test tekstu bramki pada, gdy krok L3 jest w tabeli, a lista odroczona ma nazwę. DW-409 ma poprawkę i jest zamknięty. Linie `SKIP fetch-interceptor-live: …` znikają.
5. Port Edge headless to 0 w harnessie L3 i w tych przypadkach; reguła „`SKIP` = FAIL” obowiązuje oba; raport bramki ma linię `EDGE version=<x>` z logu kroku L3.
6. Luki mapy pokrycia, których właścicielem jest ta epika, mają test L3 albo zmieniony status w mapie.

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
- Open question (Epic Lead): epic-mapa-pokrycia jeszcze się buduje. Tickety 6 i 7 zależą od jego ticketu 3.21 (podział list `-NoDesktop`; ticket 7 dzieli listę sam, gdyby jej nie było), a tickety 8 i 14 od inwentarza i mapy (3.5, 3.6, 3.22). Epic Lead bierze tickety 1, 2 i 3 bez czekania.
- Decision (2026-12-03 (auto), Epic Lead, czas bramki, AD-20 „Czas bramki”): nowe kroki bramki są zatwierdzone: siedem przypadków Edge headless (ticket 7; kilka–kilkanaście sekund, jeden start Edge na przypadek) i `npm-test-edge` (ticket 8; Vitest z jednym Edge, rząd dziesiątek sekund). Plan ticketu podaje czas kroku z jednego biegu na ALDER. Czas bramki mierzę raz przed pierwszym scaleniem i raz po ostatnim; wzrost ponad 2 min wymaga osobnej decyzji.
