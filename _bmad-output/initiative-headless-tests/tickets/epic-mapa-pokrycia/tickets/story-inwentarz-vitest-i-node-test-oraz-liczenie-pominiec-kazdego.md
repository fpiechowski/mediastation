---
id: 6
type: story
title: "Inwentarz Vitest i node --test oraz liczenie pominięć każdego runnera"
parent: epic-mapa-pokrycia
covers: [R1]
after: [5]
hitl: false
risk: medium
tracker_id: "MED-50"
remote: "nimbalyst://MED-50"
tracker_status: backlog
---

# Inwentarz Vitest i node --test oraz liczenie pominięć każdego runnera

## Description

Dokłada reportery inwentarza (AD-22): `vitest` i, gdy krok L3 wejdzie (epic-kontrakt-strony-headless), `vitest-edge` z reportera JSON Vitest (nazwa `<ścieżka od web/>#<describe > it>`), `node` z reportera `node --test` (`<ścieżka od repo>#<nazwa>`). Ta sama praca liczy pominięcia każdego runnera (AD-20, „Pominięcia każdego runnera”): `skipped`, `pending`, `todo` Vitest, `skip` i `todo` `node --test`, `SKIP` w linii `CASE`; `skipped` większe od 0 to FAIL kroku, z wyjątkiem `SKIP <przypadek>: -NoDesktop` i `SKIP <przypadek>: deferred DW-409`. Raport bramki drukuje linię `passed/failed/skipped` dla każdego runnera (`dotnet`, `vitest`, `node`, `selftest`, `check`; `vitest-edge` po wejściu L3). Linia `DOTNET ...` zostaje. Testy tekstu bramki i jej self-test (przypadek: jeden pominięty test Vitest daje `GATE FAIL`) są dopasowane.
Nie dodaje kroku `npm-test-edge` (epic-kontrakt-strony-headless): tylko miejsce na `vitest-edge`, gdy krok powstanie.

## Requirements

Verify: (1) Po biegu bramki `<LogDir>\inventory\` ma pliki `vitest` i `node` z wpisem znanego testu. (2) Self-test bramki: zaślepka z jednym `skipped` Vitest, jednym `todo` `node --test` i jednym `SKIP` w linii `CASE` daje `FAIL` kroku i `GATE FAIL`; `SKIP ...: -NoDesktop` nie daje. (3) Raport ma po jednej linii `passed/failed/skipped` na runner i liczby zgadzają się z plikami inwentarza. (4) Przypadek ujemny testu mapy: nazwa z `vitest:` i `node:` bez wykonanego testu daje FAIL, a z wykonanym przechodzi. (5) `npm test` i `node --test tools/*.test.mjs` zielone; `dotnet test --filter "Category!=Desktop"` i bramka zielone.

## References

- parent — _bmad-output/initiative-headless-tests/tickets/epic-mapa-pokrycia/epic-mapa-pokrycia.md
