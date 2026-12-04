---
id: 13
type: story
title: "Strażnik L0: zakazane frameworki i lista 15 plików z ClientWebSocket (DW-404)"
parent: epic-kontrakt-strony-headless
covers: [R9]
after: [12]
hitl: false
risk: low
tracker_id: "MED-85"
remote: "nimbalyst://MED-85"
tracker_status: backlog
---

# Strażnik L0: zakazane frameworki i lista 15 plików z ClientWebSocket (DW-404)

## Description

Done when 3 (AD-19, „Strażnik zakazu” i „CDP w PowerShell”). Test źródeł w `tests/MediaStation.Core.Tests` (wzór: `No_playwright_package_in_any_project_or_web_package`, bez cechy `Desktop`) szuka `playwright`, `puppeteer`, `webdriverio`, `selenium` i `@vitest/browser` w każdym `*.csproj`, w każdym `package.json` poza `spike/` i w importach `tools/**/*.mjs` i `web/**/*.ts`; nie czyta `web/package-lock.json` (Vitest ma tam opcjonalnego peera `@vitest/browser-playwright`). Dziś test sprawdza tylko pierwsze słowo. Drugi test liczy pliki w `tools/` z `ClientWebSocket` (dziś 15; lista z DW-404: `bug23-monitor.ps1`, `check-browserhost-action.ps1`, `check-browserhost-adopt.ps1`, `check-browserhost-cdp-reset.ps1`, `check-browserhost-reconnect.ps1`, `check-browserhost-reload.ps1`, `check-checks-module.ps1`, `check-netflix-dpad/helpers.ps1`, `check-netflix-pause.ps1`, `check-netflix-playback.ps1`, `check-netflix-screens.ps1`, `check-shell-long-title.ps1`, `check-supervise.ps1`, `check-update.ps1`, `pause-measure.ps1`) i odrzuca każdy nowy plik spoza listy, z nazwą pliku w komunikacie. Plik z listy, który przeszedł na klienta wspólnego, może z niej zniknąć; lista nie rośnie. Plan potwierdza listę poleceniem `grep -rl ClientWebSocket tools` (plus `MediaStation.Checks.psm1`, który ma klienta w module: wchodzi do reguły jako wyjątek nazwany, bo to wspólny klient).
Wpis DW-404 w `deferred-work.md` dostaje linię `Update` z datą i odsyłaczem do tego ticketu: strażnik pilnuje, że lista nie rośnie; migracja plików odbywa się przy okazji zmian innych ticketów (status `open`, właściciel bez zmian).
Nie migruje żadnego z 15 plików.

## Requirements

Verify: (1) Przypadki ujemne na źródle w pamięci: nowy `*.csproj` z `Playwright`, `package.json` z `puppeteer`, import `selenium-webdriver` w `tools/x.mjs` i `@vitest/browser` w `web/x.ts` dają porażkę z nazwą pliku; `spike/package.json` z `playwright` nie daje. (2) Przypadek ujemny: 16. plik z `ClientWebSocket` w `tools/` daje porażkę z jego nazwą; usunięcie jednego z 15 z listy nie jest błędem. (3) Na repo oba testy zielone; lista z planu zgadza się z `grep`. (4) `dotnet test --filter "Category!=Desktop"` zielone, oba testy wśród wykonanych (nazwy w planie); bramka zielona. DW-404 ma linię `Update`.

## References

- parent — _bmad-output/initiative-headless-tests/tickets/epic-kontrakt-strony-headless/epic-kontrakt-strony-headless.md
