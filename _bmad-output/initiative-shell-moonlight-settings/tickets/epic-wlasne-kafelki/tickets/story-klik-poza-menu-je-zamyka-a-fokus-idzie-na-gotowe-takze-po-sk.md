---
id: 9
type: story
title: "Klik poza menu je zamyka, a fokus idzie na „Gotowe” także po skasowanym znaku"
parent: epic-wlasne-kafelki
covers: [E02-REQ-23]
invariants: [INV-8]
context:
  - _bmad-output/initiative-mediastation-mvp/architecture-mediastation/architecture-mediastation.md
  - _bmad-output/initiative-shell-moonlight-settings/ux-shell-moonlight-settings/EXPERIENCE.md
after: ['1.5', '1.7']
refined: true
hitl: false
risk: low
tracker_id: "MED-204"
remote: "nimbalyst://MED-204"
tracker_status: in-progress
---

# Klik poza menu je zamyka, a fokus idzie na „Gotowe” także po skasowanym znaku

## Description

Dwie małe luki z epiki ustawień. Zmienia się tylko Shell.

- **Mysz:** menu aplikacji da się zamknąć bez pilota (UX-24).
- **Fizyczna klawiatura:** Enter kończy pisanie także po kasowaniu i po pełnym polu (UX-25).

## Requirements

- **E02-REQ-23 — Klik w tło menu:** WHEN użytkownik kliknie lewym przyciskiem poza otwartym menu aplikacji, Shell shall zamknąć menu i zostawić fokus na kafelku, z którego się otworzyło.
- **E02-REQ-23 — Bez skutku pod menu:** WHEN ten klik zamyka menu, Shell shall nie wysłać Intentu ani nie zrobić niczego z elementem pod klikiem.
- **E02-REQ-23 — Dialog:** WHEN użytkownik kliknie poza dialogiem, Shell shall niczego nie zmienić.
- **E02-REQ-23 — Klawiatura ekranowa:** WHILE działa klawiatura ekranowa nad Shellem, Shell shall ignorować klik w menu i w jego tło.
- **E02-REQ-23 — Pierwszy znak:** WHEN fizyczna klawiatura wpisze albo skasuje znak, albo pełne pole go nie przyjmie, Shell shall wysłać `textTyped` raz na `showId`.
- **E02-REQ-23 — Przed `textOpen`:** WHEN takie zdarzenie przyjdzie przed `textOpen`, Shell shall wysłać `textTyped` zaraz po nim.
- **E02-REQ-23 — Bez znaku:** WHEN kasowanie nie zmienia pustego pola albo znak przychodzi z panelu (`textInsert`, `textDelete`), Shell shall nie wysłać `textTyped`.

## Invariants & Boundaries

- Binding invariants: `INV-8` (reszta kontraktu MVP)
- Must not change: Core, nazwy komunikatów i `FocusOskDone`; wygląd i zachowanie dialogu, który dzieli `.scrim` z menu.
- Poza biletem: menu gry (bilet, który je buduje).

## Verification

| Case / ID | Input / Condition | Expected Observable Output | Check Method |
| --- | --- | --- | --- |
| E02-REQ-23 | otwarte menu, klik w tło | menu zamknięte, fokus na kafelku, brak Intentu | reducer, L3 |
| E02-REQ-23 | dialog, klik w tło; menu przy `shellOsk`, klik | bez zmiany | reducer, L3 |
| E02-REQ-23 | pierwszy znak: wpisany; skasowany; odrzucony przez pełne pole | jeden `textTyped` w każdym przypadku | reducer |
| E02-REQ-23 | te same trzy przypadki przed `textOpen` | `textTyped` po `textOpen` | reducer |
| E02-REQ-23 | drugi znak; kasowanie w pustym polu; `textInsert`, `textDelete` | brak `textTyped` | reducer |

Verify: `npm test` i `npm run test:edge` przechodzą. Testy kliku w tło menu, skasowanego znaku i odrzuconego znaku padają przed poprawką asercją; plan podaje ich nazwy i komunikaty. Punkty żywe: `not-applicable`, powód `live checks off`. Best-effort na UM760: akceptacja epiki.

## References

- parent — _bmad-output/initiative-shell-moonlight-settings/tickets/epic-wlasne-kafelki/epic-wlasne-kafelki.md, sekcja Requirements
- experience — _bmad-output/initiative-shell-moonlight-settings/ux-shell-moonlight-settings/EXPERIENCE.md#wpisywanie-tekstu
- experience — _bmad-output/initiative-shell-moonlight-settings/ux-shell-moonlight-settings/EXPERIENCE.md#interaction-primitives
- architecture — _bmad-output/initiative-mediastation-mvp/architecture-mediastation/architecture-mediastation.md (AD-26 „Klik poza otwartym menu (UX-24)”, AD-27 „Także skasowany i odrzucony znak (UX-25)”, AD-8)

## Notes

- Miejsca w kodzie: tło menu w `web/shell/src/AppMenu.tsx` bez obsługi kliku; `applyClick` w `focus.ts`; podłączenie w `Placeholder.tsx`; `applyTextInput` w `settingsNav.ts`.
- `settingsNav.test.ts` ma dziś asercję odwrotnej reguły („A delete is not a typed character”); bilet ją zmienia.
- Risk `low`: błąd kosztuje jedno dodatkowe naciśnięcie, a dane się nie zmieniają.
