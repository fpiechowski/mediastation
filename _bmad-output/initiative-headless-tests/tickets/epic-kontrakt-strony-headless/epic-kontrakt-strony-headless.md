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
refined: false
risk: high
---

# Kontrakt strony w headless Edge

## Description

AD-19: warstwa L3 to Vitest z własnym klientem CDP w Node (`tools/cdp.mjs`, tryby `fixture`, `account-read`, `account-manual`), bez Playwrighta. Headless Edge (`--headless=new`, flagi AD-1 bez `--kiosk`, port 0) dostaje fixture'y przez `Fetch.enable` z `fulfillRequest` pod originem serwisu; reszta idzie do `failRequest`. Literały transportu pochodzą z `npm run contracts`. Per driver: `fixtures/layout.css` i `fixtures/screens.json`. `npm run test:edge` ma własną konfigurację i pliki `*.edge.test.ts`. Epika zamyka kontrakt drivera Netflixa na istniejących fixture'ach i dodaje do L0 strażnika, że lista 15 plików PowerShell z własnym `ClientWebSocket` (DW-404) nie rośnie.

## Outcome

Autor zmienia selektor drivera Netflixa i dostaje czerwony test na komputerze bez konta, bez foregroundu i bez żywego checku; sygnałem jest R9 inicjatywy.

## Done when

1. `npm run test:edge` biegnie w headless Edge na fixture'ach, bez konta i bez foregroundu, i jest krokiem bramki oraz `ci.yml` (R9).
2. Celowo zmieniony selektor w fixture'ze Netflixa daje czerwony wynik.
3. `tools/cdp.mjs` ma tryby `fixture` i `account-read`; strażnik L0 zabrania Playwrighta, Puppeteera i nowych klientów `ClientWebSocket` poza listą z DW-404.
4. Luki mapy pokrycia, których właścicielem jest ta epika, mają test L3 albo zmieniony status w mapie.

## Boundaries

Harness L3, klient CDP, kontrakt Netflixa, strażnik. Nie: sonda (epic-nocna-sonda-dryfu), pozostałe luki mapy (epic-luki-mapy), migracja 15 plików PowerShell poza tym, co robią inne tickety, drivery HBO Max i Disney+. Tryb `account-manual` istnieje tylko jako opis i strażnik; ręczne zrzuty zostają dzisiejsze.

## References

- parent — `_bmad-output/initiative-headless-tests/initiative-headless-tests.md`, R9, C4
- architecture — `_bmad-output/initiative-mediastation-mvp/architecture-mediastation/architecture-mediastation.md`, AD-1, AD-13, AD-18, AD-19
- research — `_bmad-output/research-headless-tests-nightly-smoke/research-headless-tests-nightly-smoke.md`, 5.2 (epic-kontrakt-strony-headless)
- register — DW-404 w `_bmad-output/initiative-mediastation-mvp/deferred-work.md`

## Notes

- Decision (2026-12-02 (auto), Sofia): tracer to jeden fixture Netflixa przez cały harness (start Edge, `Fetch`, wstrzyknięcie, jedna asercja); najmniej pewna część to zgodność wstrzyknięcia i transportu z hostem, stąd `risk: high`.
- Poza epiką: pytanie 3 badania (DRM w headless Edge); DRM jest wpisem live-only w mapie.
