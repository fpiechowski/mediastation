---
id: 13
type: bug
title: "Pole tekstowe w shadow DOM otwiera klawiaturę i jej nie zamyka"
parent: epic-wlasne-kafelki
covers: [E02-REQ-07]
invariants: [INV-5, INV-8]
context:
  - _bmad-output/initiative-mediastation-mvp/architecture-mediastation/architecture-mediastation.md
  - _bmad-output/initiative-mediastation-mvp/deferred-work.md
  - web/page/runtime/text-focus.ts
  - web/page/runtime/text-focus.test.ts
  - web/page/website/main.ts
  - web/page/edge/website.edge.test.ts
  - web/page/drivers/netflix/text-focus.test.ts
after: [3, 8]
refined: true
hitl: false
risk: medium
severity: P2
tracker_id: "MED-230"
remote: "nimbalyst://MED-230"
tracker_status: in-progress
---

# Pole tekstowe w shadow DOM otwiera klawiaturę i jej nie zamyka

## Description

Pole tekstowe w shadow DOM strony nie otwiera klawiatury, a przejście do niego zamyka klawiaturę, która jest już otwarta. Skrypt strony widzi element, który zawiera pole, a nie pole (DW-600). Skrypt strony shall rozpoznawać prawdziwe pole w otwartym shadow DOM głównej ramki.

## Reproduction

Wniosek z kodu na `master` `9c918463` (2026-12-27, ran on ALDER). Nikt nie uruchomił strony.

1. Na stronie testowej dodaj element z otwartym shadow root i polem `input` w środku.
2. Ustaw fokus na tym polu z pustej strony.
3. Wynik: skrypt nie wysyła `textFocus{active:true}`.
4. Ustaw fokus na zwykłym polu, a potem na polu w shadow root.
5. Wynik: skrypt wysyła `textFocus{active:false}`. Oczekiwane: fakt dalej jest `true`.

## Cause Hypothesis

`web/page/runtime/text-focus.ts` czyta `target` i `relatedTarget` zdarzeń na `window` oraz `document.activeElement`. Dla pola w shadow root wszystkie trzy wskazują element, który zawiera shadow root. Fokus, który zmienia się wewnątrz jednego shadow root, może w ogóle nie dojść do `window`.

## Acceptance Criteria

- **BUG-01 — Wejście:** WHEN fokus staje na polu tekstowym w otwartym shadow root głównej ramki, skrypt strony shall wysłać `textFocus{active:true}`.
- **BUG-02 — Przejście:** WHEN fokus przechodzi między zwykłym polem i polem w otwartym shadow root, skrypt strony shall nie wysłać `textFocus{active:false}`.
- **BUG-03 — Zejście z pola:** WHEN fokus schodzi z pola w otwartym shadow root na element, który nie jest polem, skrypt strony shall wysłać `textFocus{active:false}`, także wewnątrz jednego shadow root.
- **BUG-04 — Powrót na pole:** WHEN fokus przechodzi z elementu, który nie jest polem, na pole w tym samym shadow root, skrypt strony shall wysłać `textFocus{active:true}`.
- **BUG-05 — Zagnieżdżenie:** WHEN pole leży w otwartym shadow root wewnątrz innego otwartego shadow root, skrypt strony shall spełniać BUG-01 do BUG-04.
- **BUG-06 — Otwarta klawiatura:** WHILE klawiatura jest otwarta, skrypt strony shall nadawać styl `input-active` polu w shadow root i przywracać jego styl po zejściu z pola albo zamknięciu klawiatury.
- **BUG-07 — Netflix:** WHEN strona ma driver Netflixa, skrypt strony shall obsługiwać zwykłe pola jak dotąd.
- **BUG-08 — Testy regresji:** WHEN biegnie zestaw testów, nowe testy shall padać asercją bez poprawki i przechodzić z poprawką. Przypadki minimum: L3 wejścia z pustej strony i przejścia ze zwykłego pola; zmiana fokusu wewnątrz jednego shadow root; zagnieżdżony shadow root; styl `input-active`.

Weryfikacja:

- `npm test` i `npm run test:edge` przechodzą, także testy `text-focus` Netflixa.
- Testy czerwone idą przez istniejący `watchTextFocus` i istniejący skrypt strony. Plan zapisuje nazwy czerwonych testów i komunikaty asercji.
- Żywe punkty: `not-applicable`, powód `live checks off`. Próba na stronie z polem w shadow DOM (np. reddit.com) na UM760 należy do akceptacji epiki.

## Invariants & Boundaries

- Binding invariants: `INV-5`, `INV-8`
- Must not change: strona nie dostaje wartości pola ani nowych komunikatów, utrata aktywacji okna nie jest faktem (AD-7), styl `input-active` nie zmienia układu strony.
- Poza zakresem: zamknięte shadow DOM i pole w `iframe`. Tam działa przycisk „Klawiatura”, a zachowanie zostaje jak dziś (architektura, „Deferred”).

## References

- parent — _bmad-output/initiative-shell-moonlight-settings/tickets/epic-wlasne-kafelki/epic-wlasne-kafelki.md, `E02-REQ-07`
- architecture — _bmad-output/initiative-mediastation-mvp/architecture-mediastation/architecture-mediastation.md, AD-7, AD-9 i AD-31
- experience — _bmad-output/initiative-shell-moonlight-settings/ux-shell-moonlight-settings/EXPERIENCE.md, sekcja Strona WWW
- deferred work — _bmad-output/initiative-mediastation-mvp/deferred-work.md, DW-600

## Notes

- Decision (2026-12-27 (auto), Sofia): ticket bierze źródło w retrospektywie epiki (A2, F2) i należy do tej epiki, nie do backlogu.
- Decision (2026-12-27 (auto), Sofia): zakres to otwarte shadow DOM, jak w A2. Przejście ze zwykłego pola do `iframe` dalej zamyka klawiaturę; ta część DW-600 zostaje poza ticketem.
