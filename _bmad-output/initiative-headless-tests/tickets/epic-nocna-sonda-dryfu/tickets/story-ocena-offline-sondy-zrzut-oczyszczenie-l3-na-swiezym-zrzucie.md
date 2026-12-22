---
id: 1
type: story
title: "Ocena offline sondy: zrzut, oczyszczenie, L3 na świeżym zrzucie i sygnał KEPT_UIA daje pass, drift albo error"
parent: epic-nocna-sonda-dryfu
covers: [R6]
after: []
hitl: false
risk: high
tracker_id: "MED-136"
remote: "nimbalyst://MED-136"
tracker_status: in-progress
---

# Ocena offline sondy: zrzut, oczyszczenie, L3 na świeżym zrzucie i sygnał KEPT_UIA daje pass, drift albo error

## Description

Tracer epiki (Decision 2026-12-12 (auto)); AD-23 („Ocena offline”, „Wynik”), AD-19 („Świeży zrzut”); R6. Nowe narzędzie Node (seed: `tools/drift-probe-assess.mjs`) oceniające katalog surowych zrzutów bez konta i bez Edge z oknem. Wejście: katalog surowych HTML (nazwy plików jak w `web/page/drivers/netflix/fixtures/screens.json`, tylko wpisy z `probe: true`), katalog roboczy, katalog repo (worktree biegu, AD-21). Kroki: (1) `web/scripts/sanitize-fixture.mjs` (`--in`, `--out`, `--screen`, `--date`) zapisuje pliki pod nazwami z `screens.json` do katalogu roboczego; (2) L3 (`npm run test:edge` w `web/`, headless Edge na fixture'ach, dozwolony przy wyłączonych żywych checkach) biegnie z `MS_FIXTURE_DIR` ustawionym na katalog roboczy; przypadki na pliku czyta się z reportera JSON Vitest (liczba wykonanych przypadków na plik, AD-19); (3) sygnał struktury: wartość `data-uia` z `KEPT_UIA` sanitizera, która jest w fixture'ze repo, a nie ma jej w surowym świeżym zrzucie tego ekranu, daje `drift`; `manifest.json` zostaje przy polach AD-6. Wynik jednym obiektem JSON na stdout (`pass`, `drift`, `error` z powodem i listą ekranów oraz wartości `data-uia`; bez tytułów, nazw profili i adresów, jak `netflix-dump-screens.mjs`) i kodem wyjścia 0 dla `pass`, 1 dla `drift`, 2 dla `error`. Reguły wyniku (AD-23): brak pliku `probe: true` w katalogu albo zero przypadków L3 na nim daje `drift`, gdy część żywa weszła na `/browse` (parametr wejścia: czy `/browse` został przechwycony; wpis 5 go dostarcza), inaczej `error`; padnięty L3 (przypadek czerwony) daje `drift` z nazwą przypadku; błąd samego narzędzia (sanitizer rzuca, brak `web/node_modules`) daje `error`, nigdy `pass`. `could-not-run` nie należy do tego narzędzia: przechwycenie (wpis 5) kończy bieg wcześniej. Narzędzie nie commituje, nie zmienia fixture'ów repo i nie pisze w `web/page/drivers/netflix/fixtures/`; katalog roboczy jest tymczasowy. Zakres L3: tylko pliki z `probe: true`; builder sprawdza w `web/page/edge/` (`harness.ts`, `fixture-coverage.edge.test.ts`, `collect-fixture-cases.mjs`), jak `MS_FIXTURE_DIR` zmienia katalog i czy brak pliku `probe: false` daje „nie dotyczy”, i zapisuje to w planie.
Pliki: nowe `tools/drift-probe-assess.mjs` (+ `.d.mts` jeśli sąsiednie narzędzia je mają) i `tools/drift-probe-assess.test.mjs`; w razie potrzeby cienka zmiana `web/page/edge/harness.ts` tylko jeśli `MS_FIXTURE_DIR` nie działa tak, jak mówi AD-19 (zapisz w planie).
Recheck przy epic 5: epika zmienia mapę i bramkę, nie fixture'y ani `screens.json`; czytaj `screens.json` na swoim `master`.

## Requirements

Verify: (1) Test na fixture'ach repo skopiowanych jako „świeży zrzut” (surowy zrzut = HTML fixture'u): wynik `pass`; kod 0. (2) Celowo zepsuty fixture (zmieniony selektor, który czyta driver, albo usunięta wartość `data-uia` z `KEPT_UIA`) daje `drift`, kod 1, z nazwą ekranu (R6); przypadek ujemny: ten sam test na niezepsutym wejściu jest zielony. (3) Katalog bez żadnego pliku `probe: true` daje `drift` przy `/browse` przechwyconym i `error` przy nieprzechwyconym; zero przypadków L3 na pliku daje `drift`. (4) Awaria narzędzia (zły argument, brak katalogu `web/node_modules`) daje `error`, nie `pass`. (5) Narzędzie nie zmienia żadnego pliku w repo (`git status` czysty po teście). (6) Wspólny `verify` epiki.

## References

- parent — _bmad-output/initiative-headless-tests/tickets/epic-nocna-sonda-dryfu/epic-nocna-sonda-dryfu.md
