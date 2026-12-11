---
id: 22
type: story
title: "Kontrola typów kodu L3 (web/page/edge) i typ Cdp w harnessie"
parent: epic-kontrakt-strony-headless
covers: [R9]
after: [15]
hitl: false
risk: medium
tracker_id: "MED-107"
remote: "nimbalyst://MED-107"
tracker_status: backlog
---

# Kontrola typów kodu L3 (web/page/edge) i typ Cdp w harnessie

## Description

Źródło: retro epic-kontrakt-strony-headless, R3; ustalenie D4. Kod L3 (`web/page/edge/**`, ok. 4600 linii) nie przechodzi kontroli typów: `web/tsconfig.json:20` wyklucza `page/edge` i `*.edge.test.ts` (decyzja `(auto)` 4.3, plan 4.3:165: brak typów Node). `tools/cdp.d.mts` ma jednego odbiorcę (`harness.ts`) i nikt go nie sprawdza; `EdgeRun.cdp` to `any` (`harness.ts:93`). Zmiana nazwy pola albo dryf `.d.mts` wobec `cdp.mjs` przechodzi `npm run typecheck`.
Zakres: osobny `tsconfig` dla `web/page/edge/**` i `*.edge.test.ts` z typami Node; `tools/cdp.d.mts` sprawdzany przez `harness.ts`; `EdgeRun.cdp` dostaje typ `Cdp` zamiast `any`; krok `npm-typecheck` (albo `npm run typecheck`) sprawdza też ten projekt. Decyzja `(auto)` 4.3 „`edge/` poza tsc” się zmienia; plan zapisuje to datą.
Nie zmienia zachowania harnessu. Zmiany poprawek typów w plikach `*.edge.test.ts` mają być minimalne. Harness dotyka też 4.23, więc 4.23 idzie po tym tickecie.

## Requirements

Verify: (1) Celowy błąd typu w `harness.ts` daje czerwony `npm run typecheck` (próba ujemna, wynik w planie); to samo dla dryfu `cdp.d.mts` względem `cdp.mjs` (zmieniona nazwa pola). (2) `EdgeRun.cdp` ma typ `Cdp`; w `web/page/edge/**` nie zostaje `any` na tym polu. (3) `npm ci`, `npm run contracts`, `npm run typecheck`, `npm test` i `npm run test:edge` zielone; liczba `passed` w `vitest-edge` nie spada. (4) `dotnet test --filter "Category!=Desktop"` i bramka `GATE PASS`. Żywe pozycje: `not-applicable`, powód `live checks off`.

## References

- parent — _bmad-output/initiative-headless-tests/tickets/epic-kontrakt-strony-headless/epic-kontrakt-strony-headless.md
