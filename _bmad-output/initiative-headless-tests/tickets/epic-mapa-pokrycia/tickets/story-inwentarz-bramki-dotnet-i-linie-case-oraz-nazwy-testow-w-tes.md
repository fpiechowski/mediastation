---
id: 5
type: story
title: "Inwentarz bramki: dotnet i linie CASE oraz nazwy testów w teście mapy"
parent: epic-mapa-pokrycia
covers: [R1]
after: [4]
hitl: false
risk: medium
tracker_id: "MED-49"
remote: "nimbalyst://MED-49"
tracker_status: done
---

# Inwentarz bramki: dotnet i linie CASE oraz nazwy testów w teście mapy

## Description

Bramka zbiera inwentarz wykonanych testów w `<LogDir>\inventory\` z plików tego biegu (AD-22, „Inwentarz bramki”): `dotnet.jsonl` z TRX (nazwa z elementu `TestMethod`: `className` + `.` + `name`; test z teorią jest zaliczony, gdy każdy wiersz ma `Passed`) i `cases.jsonl` z linii `CASE` kroku `selftests` i czystych checków, z polami `runner` (`selftest` albo `check`), `check`, `edition`, `case`, `result`; przypadek jest zaliczony, gdy ma `PASS` w obu edycjach. Test mapy (ticket 3) dostaje regułę: każda nazwa z `tests` pozycji `covered` jest w inwentarzu jako wykonana i zaliczona; runner bez pliku inwentarza (jeszcze `vitest`, `vitest-edge`, `node`) daje FAIL z powodem „no inventory for runner”. Format nazw: `<runner>:<id>` z zamkniętej listy runnerów. Testy tekstu bramki są dopasowane. Pominięcia: linia `DOTNET ... skipped=<n>` zostaje bez zmian; liczenie innych runnerów to ticket 6.
Nie dodaje reporterów Vitest i `node --test`.

## Requirements

Verify: (1) Po biegu bramki `<LogDir>\inventory\dotnet.jsonl` ma wpis dla znanego testu (np. test strażnika `DesktopTraitGuardTests`) z nazwą `Namespace.Class.Method`, a `cases.jsonl` ma przypadek znanego self-testu z `PASS` w 5.1 i w 7. (2) Test teorii z jednym wierszem `Failed` nie jest w inwentarzu jako zaliczony (przypadek na TRX w pliku tymczasowym). (3) Przypadki ujemne testu mapy na kopii mapy: nazwa nieistniejącego testu daje FAIL; nazwa testu `Skipped` daje FAIL; nazwa runnera bez inwentarza daje FAIL. (4) Dwa biegi bramki z rzędu: inwentarz drugiego nie ma plików z pierwszego (ticket 1). (5) `dotnet test --filter "Category!=Desktop"` i bramka zielone.

## References

- parent — _bmad-output/initiative-headless-tests/tickets/epic-mapa-pokrycia/epic-mapa-pokrycia.md
