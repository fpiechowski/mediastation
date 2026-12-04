---
id: 5
type: story
title: "Celowo zmieniony selektor w fixture'ze daje czerwony wynik (MS_FIXTURE_DIR)"
parent: epic-kontrakt-strony-headless
covers: [R9]
after: [4]
hitl: false
risk: medium
tracker_id: "MED-77"
remote: "nimbalyst://MED-77"
tracker_status: backlog
---

# Celowo zmieniony selektor w fixture'ze daje czerwony wynik (MS_FIXTURE_DIR)

## Description

Zamyka Done when 2 (R9). Zmienna `MS_FIXTURE_DIR` podmienia katalog fixture'ów Netflixa w harnessie L3 (AD-19, „Świeży zrzut”; ta sama zmienna posłuży sondzie dryfu). Brak zmiennej: fixture'y z repo. L3 raportuje liczbę wykonanych przypadków na plik (reporter JSON Vitest). Brak pliku z `probe: false` daje „nie dotyczy” tylko w biegu na świeżym zrzucie (nie w bramce); brak pliku z `probe: true` albo zero wykonanych przypadków na nim ocenia sonda dryfu (epic-nocna-sonda-dryfu), więc ten ticket tylko wypisuje liczby.
Test mutacji (L4, `node --test`, `tools/`): kopiuje fixture `browse.html` do folderu tymczasowego, zmienia w nim selektor, który zna driver (np. atrybut `data-uia`, od którego driver wybiera ekran; plan wybiera selektor i podaje jego źródło w `web/page/drivers/netflix/driver.ts`), ustawia `MS_FIXTURE_DIR` i uruchamia przypadek L3 z ticketu 4 jako proces potomny. Oczekuje kodu wyjścia różnego od 0 i nazwy przypadku w raporcie JSON. Ten sam przebieg na kopii bez zmiany daje kod 0 (kontrola).
Nie zmienia fixture'ów z repo.

## Requirements

Verify: (1) Test mutacji: selektor zmieniony w kopii daje czerwony przypadek L3 (kod wyjścia ≠ 0, przypadek ze nazwą w raporcie); ta sama kopia bez zmiany daje zielony. (2) `MS_FIXTURE_DIR` ustawione na folder bez pliku z `probe: true`: raport ma liczbę 0 wykonanych przypadków na tym pliku, a bieg bramki (bez zmiennej) nie zmienia się. (3) `node --test tools/*.test.mjs`, `npm run test:edge` i `dotnet test --filter "Category!=Desktop"` zielone; bramka zielona. Plan zapisuje, który selektor zmieniono, i dowód czerwieni (komunikat asercji).

## References

- parent — _bmad-output/initiative-headless-tests/tickets/epic-kontrakt-strony-headless/epic-kontrakt-strony-headless.md
