---
id: 21
type: story
title: "Jedna tabela przypadków wyboru celu strony dla cdp.mjs i modułu PowerShella"
parent: epic-kontrakt-strony-headless
covers: [R9]
after: [15, 20]
hitl: false
risk: low
tracker_id: "MED-109"
remote: "nimbalyst://MED-109"
tracker_status: backlog
---

# Jedna tabela przypadków wyboru celu strony dla cdp.mjs i modułu PowerShella

## Description

Źródło: retro epic-kontrakt-strony-headless, R2; ustalenia D7 i D13 (komentarz `cdp.mjs`). Brak testu zgodności `selectPageTarget` (JS, `tools/cdp.mjs:53-56`) i `Select-CdpPageTarget` (PS, `tools/MediaStation.Checks.psm1`): dwie tabele przypadków pisane ręcznie (`tools/cdp.test.mjs:561-581`, `tools/check-checks-module.ps1:1765-1810`) już się różnią dla `null`. Jedyna ochrona to komentarz „change both together”, a komentarz `cdp.mjs:53-55` mówi jeszcze o „tickecie 6” w czasie przyszłym.
Zakres: plik danych z przypadkami wejścia i wyniku (np. `tools/fixtures/cdp-targets.json`); `cdp.test.mjs` i przypadki `check-checks-module.ps1` czytają tę samą tabelę; rozbieżność dla `null` dostaje jedną odpowiedź (plan wybiera ją i zapisuje decyzję `(auto)`); komentarz `cdp.mjs:53-55` opisuje stan po 4.6.
Nie zmienia `Start-CheckBrowser` ani starego filtru DW-409 w żywych narzędziach (DW-NEW-retro-kontrakt-2). Plik `check-checks-module.ps1` dotyka też 4.20, więc ten ticket idzie po nim.

## Requirements

Verify: (1) Oba testy (`node --test tools/cdp.test.mjs` i przypadki PowerShella) zielone na tej samej tabeli. (2) Zmiana jednego wiersza tabeli bez zmiany kodu jednej strony daje czerwień tej strony (próba ujemna dla JS i dla PS). (3) Wiersz `null` ma jedną odpowiedź w obu językach. (4) Komentarz `cdp.mjs` zgodny z kodem. (5) Bieg `-NoDesktop` w 5.1 i 7, `dotnet test --filter "Category!=Desktop"` i bramka `GATE PASS`. Żywe pozycje: `not-applicable`, powód `live checks off`.

## References

- parent — _bmad-output/initiative-headless-tests/tickets/epic-kontrakt-strony-headless/epic-kontrakt-strony-headless.md
