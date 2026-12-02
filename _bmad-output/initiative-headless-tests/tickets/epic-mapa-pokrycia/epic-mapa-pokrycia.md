---
type: epic
tracker_id: "MED-19"
remote: "nimbalyst://MED-19"
tracker_status: backlog
title: "Mapa pokrycia żywych checków"
parent: initiative-headless-tests
covers: [R1]
after: [epic-bramka-i-ci]
assignee: ""
refined: false
risk: medium
---

# Mapa pokrycia żywych checków

## Description

AD-22 wprowadza `tools/coverage-map.json`: każda pozycja żywych checków (linie `STEP` z `$Steps`) ma status `covered` (z nazwą testu), `live-only` (z powodem, np. DRM, dźwięk, Moonlight) albo `gap` (z właścicielem). Pole `excluded` niesie znany czerwony krok z wpisem DW. Pole `needsPerson` kieruje pozycję do odbioru (L8). Test mapy jest bijekcją kroków checków i klas `Desktop` i biegnie jako ostatni krok bramki.

## Outcome

Autor widzi, co testy bez pulpitu pokrywają, a co zostaje żywym checkiem; sygnałem jest R1 inicjatywy.

## Done when

1. `tools/coverage-map.json` ma wpis dla każdej pozycji `STEP` i każdej klasy `Desktop`, bez pozycji bez statusu (R1).
2. Test mapy w bramce czerwienieje, gdy krok checku nie ma wpisu albo wpis nie ma kroku.
3. Każda `gap` ma właściciela (epikę tej inicjatywy albo epikę poza nią) i powód.
4. Pole `excluded` jest w schemacie i w teście mapy; reguła „znany czerwony krok” w `AGENTS.md` odsyła do niego (zmiana reguły: epic-zywy-bieg-raz-na-epike).

## Boundaries

Mapa, jej schemat i test. Nie: testy dla luk (epic-luki-mapy), werdykt żywego biegu (epic-zywy-bieg-raz-na-epike), zmiana kroków istniejących checków.

## References

- parent — `_bmad-output/initiative-headless-tests/initiative-headless-tests.md`, R1
- architecture — `_bmad-output/initiative-mediastation-mvp/architecture-mediastation/architecture-mediastation.md`, AD-22

## Notes

- Decision (2026-12-02 (auto), Sofia): pierwszy ticket to tracer: schemat mapy i test bijekcji na jednym checku; reszta pozycji idzie po nim.
