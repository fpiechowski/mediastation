---
id: 3
type: story
title: "Sondy Node używają wspólnej reguły celu strony selectPageTarget (DW-468, część sond)"
parent: epic-nocna-sonda-dryfu
covers: [R6]
after: []
hitl: false
risk: low
tracker_id: "MED-138"
remote: "nimbalyst://MED-138"
tracker_status: in-progress
---

# Sondy Node używają wspólnej reguły celu strony selectPageTarget (DW-468, część sond)

## Description

AD-19 („jedna reguła narzędzi”); DW-468 (sondy pierwsze). `tools/cdp.mjs:51` nazywa `selectPageTarget` jedną regułą narzędzi, a dwa miejsca sond mają jeszcze stary filtr DW-409 (`type === 'page'` bez wyboru `about:blank`/`devtools://` wspólnego): `tools/netflix-probe-common.mjs:256` (`target = list?.find(entry => entry.type === 'page' && !entry.url.startsWith('devtools://'))`) i `tools/netflix-dump-screens.mjs:62`. Migracja obu na `selectPageTarget` z `tools/cdp.mjs`, bez zmiany tej funkcji i bez zmiany wspólnej tabeli `tools/fixtures/cdp-targets.json` (ticket 4.21). Test Node obu miejsc czyta tę samą tabelę przypadków co test `selectPageTarget` w `cdp.test.mjs` (jeden plik danych, trzy strony), a nie własną kopię. Stary filtr na Edge 158 daje czerwień (DW-409); sondę nocną buduje ta epika, więc pierwsze nie może go mieć. Zakres tylko sond Node: pięć `check-browserhost-*.ps1` i `Start-CheckBrowser` w `MediaStation.Checks.psm1` (DW-468, linie w DW) zostają przy migracji DW-404 i przy epice 6 (wpis 6.9 może zmieniać linię `type=page` w `Start-CheckBrowser`; wtedy zapisuje ją w DW-468). DW-468 zostaje `open` z linią Update: sondy zmigrowane, checki zostają z właścicielem „checki z migracją DW-404”.
Pliki: `tools/netflix-probe-common.mjs`, `tools/netflix-dump-screens.mjs`, `tools/netflix-probe-common.test.mjs`, w razie potrzeby test czytający `tools/fixtures/cdp-targets.json`, `deferred-work.md` (Update w DW-468).
Recheck przy epic 5: brak. Wpis 6.9 epiki 6 może zmieniać `Start-CheckBrowser`; ten wpis go nie dotyka.

## Requirements

Verify: (1) Test Node dla `netflix-probe-common.mjs` i `netflix-dump-screens.mjs` biegnie na tabeli `tools/fixtures/cdp-targets.json`: lista z `about:blank` i stroną serwisu wybiera tak samo jak `selectPageTarget`; lista z samym `devtools://` daje błąd. (2) Przypadek ujemny: powrót do starego filtru w jednym z dwóch miejsc czerwieni test tej strony. (3) `grep` w planie: w `tools/*.mjs` sond nie ma `entry.type === 'page'` poza `cdp.mjs`. (4) DW-468 ma Update (sondy zmigrowane, checki zostają). (5) Wspólny `verify` epiki.

## References

- parent — _bmad-output/initiative-headless-tests/tickets/epic-nocna-sonda-dryfu/epic-nocna-sonda-dryfu.md
