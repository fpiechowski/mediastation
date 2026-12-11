---
id: 23
type: story
title: "Harness L3: pokrycie z plików otwartych i zdjęcie metryk po openShell"
parent: epic-kontrakt-strony-headless
covers: [R9]
after: [15, 22]
hitl: false
risk: medium
tracker_id: "MED-110"
remote: "nimbalyst://MED-110"
tracker_status: backlog
---

# Harness L3: pokrycie z plików otwartych i zdjęcie metryk po openShell

## Description

Źródło: retro epic-kontrakt-strony-headless, R4; ustalenia D8 i D9. D8: test pokrycia plików ufa plikom zadeklarowanym, nie otwartym: `fixtureCase` zapisuje `meta.fixtures` z argumentu `files` (`web/page/edge/fixture-cases.ts:24-29`), a ciało przypadku otwiera to, co poda `start('<plik>')`; przypadek z deklaracją `['watch-volume.html']`, który otwiera `watch.html`, liczy się jako pokrycie `watch-volume.html`. D9: `openShell` ustawia `Emulation.setDeviceMetricsOverride` (1920×1080, `harness.ts:678`), a `openFixture` go nie zdejmuje, choć komentarz mówi, że zdejmuje stan poprzedniego otwarcia (`:608-628`); dziś każdy przypadek ma własny Edge, więc nic tego nie wyzwala.
Zakres: harness zapisuje pliki fixture'ów, które podał przez `Fetch`; `fixtureCase` daje FAIL, gdy zadeklarowany plik nie był podany; `openFixture` zdejmuje `setDeviceMetricsOverride` po `openShell` (albo `openShell` przywraca stan).
Nie zmienia liczby Edge na przypadek ani nie przenosi L3 na jeden Edge na suitę. Harness dotyka też 4.22, więc ten ticket idzie po nim.

## Requirements

Verify: (1) Przypadek z deklaracją innego pliku niż otwarty jest czerwony (próba ujemna na kopii przypadku w pamięci albo w folderze tymczasowym); wynik z nazwą pliku. (2) `openShell`, potem `openFixture` na jednym biegu Edge mierzy fixture w rozmiarze strony, nie 1920×1080 (test w `harness.edge.test.ts`). (3) `npm run test:edge` zielone; liczba `passed` nie spada, `skipped=0`. (4) `npm run typecheck`, `npm test`, `dotnet test --filter "Category!=Desktop"` i bramka `GATE PASS`. Żywe pozycje: `not-applicable`, powód `live checks off`.

## References

- parent — _bmad-output/initiative-headless-tests/tickets/epic-kontrakt-strony-headless/epic-kontrakt-strony-headless.md
