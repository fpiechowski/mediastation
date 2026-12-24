---
id: 6
type: story
title: "Użytkownik przestawia kafelki w zakładce pilotem"
parent: epic-ustawienia-w-aplikacji
covers: [E01-REQ-10, E01-REQ-18]
okrs: [OKR-1]
invariants: [INV-1, INV-5]
context:
  - _bmad-output/initiative-mediastation-mvp/architecture-mediastation/architecture-mediastation.md
  - _bmad-output/initiative-shell-moonlight-settings/ux-shell-moonlight-settings/EXPERIENCE.md
  - _bmad-output/initiative-shell-moonlight-settings/ux-shell-moonlight-settings/DESIGN.md
  - _bmad-output/initiative-shell-moonlight-settings/ux-shell-moonlight-settings/mockups/key-settings-tiles.html
after: [5]
refined: true
hitl: false
risk: low
tracker_id: "MED-192"
remote: "nimbalyst://MED-192"
tracker_status: in-progress
---

# Użytkownik przestawia kafelki w zakładce pilotem

## Description

Na stronie kafelka użytkownik przesuwa kafelek w jego zakładce, a ekran główny pokazuje nową kolejność od razu.

## Requirements

- **E01-REQ-10 (OKR-1) — Przesuwanie:** WHEN użytkownik wybierze „Zmień kolejność”, Shell shall podnieść wiersz, przesuwać go Górą i Dołem w obrębie zakładki i odłożyć po OK.
- **E01-REQ-10 — Anulowanie:** WHEN użytkownik naciśnie Wstecz albo Home w trybie przesuwania, Shell shall przywrócić stare miejsce.
- **E01-REQ-10 — Zapis:** WHEN użytkownik odłoży wiersz, MediaStation shall zapisać `order` tej zakładki i pokazać ją na ekranie głównym.
- **E01-REQ-10 — Nowe wpisy:** Kafelek, którego nie ma w `order`, shall stać na końcu swojej zakładki.
- **E01-REQ-18 — Wynik:** IF zapis się nie uda, THEN Shell shall przywrócić starą kolejność i pokazać komunikat błędu.
- **E01-REQ-10 — Bez restartu:** WHEN użytkownik zatwierdzi zmianę przestawienia kafelka, MediaStation shall zastosować zmianę bez restartu MediaStation i bez widoku pulpitu (AD-25).

## Invariants & Boundaries

- Binding invariants: `INV-1` (działa od razu), `INV-5` (bez zmiany wyboru kolejność jak dziś)
- Must not change: kolejność w `apps.json`; kafelki w tle działają dalej.

## Verification

| Case / ID | Input / Condition | Expected Observable Output | Check Method |
| --- | --- | --- | --- |
| E01-REQ-10 | Góra, OK | nowa kolejność w `order` i w snapshocie; fokus na przesuniętym wierszu | reducer, Core |
| E01-REQ-10 | Góra, Wstecz; Góra, Home | stara kolejność, brak zapisu | reducer |
| E01-REQ-10 | nowy wpis w `apps.json` przy zapisanym `order` | wpis na końcu zakładki | L0 Core |

Verify: Testy .NET bez `Desktop`, `npm test` i `npm run test:edge` przechodzą. Punkty żywe: `not-applicable`, powód `live checks off`.

## References

- parent — _bmad-output/initiative-shell-moonlight-settings/tickets/epic-ustawienia-w-aplikacji/epic-ustawienia-w-aplikacji.md, sekcja Requirements
- experience — _bmad-output/initiative-shell-moonlight-settings/ux-shell-moonlight-settings/EXPERIENCE.md#kafelki
- design — _bmad-output/initiative-shell-moonlight-settings/ux-shell-moonlight-settings/DESIGN.md#components
- mockup — _bmad-output/initiative-shell-moonlight-settings/ux-shell-moonlight-settings/mockups/key-settings-tiles.html (ekran 5)
- architecture — _bmad-output/initiative-mediastation-mvp/architecture-mediastation/architecture-mediastation.md (AD-24 pole `order`, AD-25, AD-26)
