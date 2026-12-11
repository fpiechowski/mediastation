---
id: 24
type: story
title: "Teksty i workflow po epice: nagłówek bramki, schemat mapy, ADR, czas bramki, krok Edge w release.yml"
parent: epic-kontrakt-strony-headless
covers: [R9]
after: [15]
hitl: false
risk: low
tracker_id: "MED-108"
remote: "nimbalyst://MED-108"
tracker_status: backlog
---

# Teksty i workflow po epice: nagłówek bramki, schemat mapy, ADR, czas bramki, krok Edge w release.yml

## Description

Źródło: retro epic-kontrakt-strony-headless, R5; ustalenia D13, D14 i T2. Zakres: `tools/run-gates.ps1:106-107` (nagłówek mówi, że krok 9 uruchamia tylko `-SelfTest`; od 4.5 krok 9 startuje headless Edge przez `l3-mutation.test.mjs`); `tools/coverage-map.schema.md:59` (nie zna kroku `npm-test-edge`); ADR `tools/adr-gate-nodesktop-skips-headless-edge-cases.md` dostaje linię „Wykonanie” dla 4.6 i 4.7 i stan „warunek końcowy spełniony” (dziś `:10-17` opisuje listę odroczoną jako niepustą); `tools/cut-release.ps1:62` i `.github/workflows/ci.yml:17` podają ok. 19 min zamiast ok. 16 i 18 min; `.github/workflows/release.yml` dostaje krok „Show the Edge version” jak `ci.yml:39-53`.
Nie zmienia `_bmad/custom/fp-lead-core.toml` (to X2, Process Lead) ani AD-19 i AD-20 (W1, W2, Winston). Nie dotyka `check-checks-module.ps1`, więc biegnie obok 4.20 i 4.21; komentarz `cdp.mjs` robi 4.21.

## Requirements

Verify: (1) Teksty zgodne z kodem: `grep` na starych sformułowaniach („only -SelfTest”, „about 18 minutes”, „ok. 16 min” w `cut-release.ps1`) bez trafień w tych plikach. (2) `release.yml` ma krok „Show the Edge version” z tą samą treścią co `ci.yml` i pada bez `msedge.exe`; testy `CiWorkflowTests` i testy tekstu bramki zielone (nazwy w planie). (3) ADR ma linie „Wykonanie” 4.6 i 4.7. (4) `dotnet test --filter "Category!=Desktop"` i bramka `GATE PASS`. Żywe pozycje, w tym bieg `release.yml` na runnerze GitHub: `not-applicable`, powód `live checks off`.

## References

- parent — _bmad-output/initiative-headless-tests/tickets/epic-kontrakt-strony-headless/epic-kontrakt-strony-headless.md
