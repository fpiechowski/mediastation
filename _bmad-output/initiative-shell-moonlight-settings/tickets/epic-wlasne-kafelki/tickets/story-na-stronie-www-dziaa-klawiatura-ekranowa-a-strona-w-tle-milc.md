---
id: 3
type: story
title: "Na stronie WWW działa klawiatura ekranowa, a strona w tle milczy i przetrwa restart"
parent: epic-wlasne-kafelki
covers: [E02-REQ-07, E02-REQ-08, E02-REQ-09]
invariants: [INV-5, INV-8]
context:
  - _bmad-output/initiative-mediastation-mvp/architecture-mediastation/architecture-mediastation.md
  - _bmad-output/initiative-shell-moonlight-settings/ux-shell-moonlight-settings/EXPERIENCE.md
after: [2]
refined: true
hitl: false
risk: medium
tracker_id: "MED-197"
remote: "nimbalyst://MED-197"
tracker_status: in-progress
---

# Na stronie WWW działa klawiatura ekranowa, a strona w tle milczy i przetrwa restart

## Description

Strona działa na telewizorze jak aplikacja: można na niej pisać, w tle milczy, a restart MediaStation jej nie przeładowuje.

- **Klawiatura:** na polu tekstowym i przyciskiem.
- **Tło i restart:** wyciszenie, minimalizacja, adopcja.

## Requirements

- **E02-REQ-07 — Fokus pola:** WHEN fokus staje na polu tekstowym głównej ramki, MediaStation shall otworzyć klawiaturę ekranową z celem `foreground` okna strony.
- **E02-REQ-07 — Przycisk:** WHEN użytkownik naciśnie „Klawiatura” nad stroną, MediaStation shall otworzyć tę samą klawiaturę, także dla pola w osadzonej części strony.
- **E02-REQ-07 — Mały skrypt:** Skrypt strony `website` shall działać w izolowanym świecie i wysyłać tylko `hello` i `textFocus`.
- **E02-REQ-08 — Tło:** WHILE strona jest w tle, MediaStation shall ją wyciszyć i zminimalizować i pokazać chip „Wyciszony”.
- **E02-REQ-09 — Adopcja:** WHEN MediaStation startuje, a Edge z profilem strony działa, BrowserHost shall przejąć go z portem z linii poleceń, bez przeładowania i nawigacji.
- **E02-REQ-09 — Do pierwszej nawigacji:** WHILE przejęta strona nie przeszła do nowego dokumentu, MediaStation shall otwierać klawiaturę tylko przyciskiem.

## Invariants & Boundaries

- Binding invariants: `INV-5`, `INV-8` (reszta kontraktu MVP)
- Must not change: klawiatura i pauza w Netfliksie; adopcja typu `web`.
- Poza biletem: MediaStation nie obiecuje pauzy strony.

## Verification

| Case / ID | Input / Condition | Expected Observable Output | Check Method |
| --- | --- | --- | --- |
| E02-REQ-07 | fixture: fokus pola tekstowego, potem przycisku | klawiatura tylko dla pola | L3, host |
| E02-REQ-07 | przycisk „Klawiatura” | cel `foreground(hwnd)` strony | Orchestrator |
| E02-REQ-08 | Home nad stroną | wyciszenie i minimalizacja, bez pauzy | Orchestrator z fałszywymi portami |
| E02-REQ-09 | działający proces z profilem i portem | przejęty, zero poleceń nawigacji | host z fałszywym CDP |
| E02-REQ-08 | strona w tle | chip „Wyciszony” | Orchestrator, reducer |
| E02-REQ-09 | przejęta strona: fokus pola przed nawigacją, potem przycisk | klawiatura tylko po przycisku | host z fałszywym CDP |

Verify: Testy .NET bez `Desktop`, `npm test` i `npm run test:edge` przechodzą. Punkty żywe: `not-applicable`, powód `live checks off`. Best-effort na UM760: pole szukania na prawdziwej stronie w akceptacji epiki.

## References

- parent — _bmad-output/initiative-shell-moonlight-settings/tickets/epic-wlasne-kafelki/epic-wlasne-kafelki.md, sekcja Requirements
- architecture — _bmad-output/initiative-mediastation-mvp/architecture-mediastation/architecture-mediastation.md (AD-31 „Różnice typów” i „Adopcja”, AD-9)
- experience — _bmad-output/initiative-shell-moonlight-settings/ux-shell-moonlight-settings/EXPERIENCE.md#strona-www

## Notes

- Decision (2026-12-24 (auto), Sofia): sprawdzenie DW-248 nie należy tutaj; Plex to program (ticket 6).
