---
id: 8
type: story
title: "Użytkownik zmienia język i start z Windows w sekcji Ogólne"
parent: epic-ustawienia-w-aplikacji
covers: [E01-REQ-11, E01-REQ-13, E01-REQ-18]
okrs: [OKR-1]
invariants: [INV-1, INV-2, INV-8]
context:
  - _bmad-output/initiative-mediastation-mvp/architecture-mediastation/architecture-mediastation.md
  - _bmad-output/initiative-shell-moonlight-settings/ux-shell-moonlight-settings/EXPERIENCE.md
  - _bmad-output/initiative-shell-moonlight-settings/ux-shell-moonlight-settings/DESIGN.md
after: [7]
refined: true
hitl: false
risk: medium
tracker_id: "MED-194"
remote: "nimbalyst://MED-194"
tracker_status: in-progress
---

# Użytkownik zmienia język i start z Windows w sekcji Ogólne

## Description

Sekcja Ogólne dostaje dwa ostatnie wiersze: język i start z Windows. Oba działają od razu.

## Requirements

- **E01-REQ-11 (OKR-1) — Język:** MediaStation shall pozwalać wybrać w dialogu „Jak w Windows” (z nazwą w nawiasie), „Polski” albo „English”.
- **E01-REQ-13 — Od razu:** WHEN język się zmieni, ekrany ze słowników i klawiatura ekranowa shall przejść na ten język bez zamykania ustawień.
- **E01-REQ-13 — auto:** WHERE język to `auto`, MediaStation shall przyjąć `pl` na polskim Windows i `en` na każdym innym.
- **E01-REQ-13 — Zegar:** Shell shall pokazywać zegar w formacie 12 albo 24 godzin z ustawień Windows, niezależnie od języka.
- **E01-REQ-11 — Start z Windows:** WHEN użytkownik przełączy „Uruchamiaj razem z Windows”, MediaStation shall włączyć albo wyłączyć wyzwalacz „at logon” zadania `MediaStation` i pokazać stan odczytany z zadania.
- **E01-REQ-11 — Brak zadania:** IF zadania nie ma albo nie da się go zmienić, THEN wiersz shall pokazać prawdziwy stan i powód, bez „Zapisano”.
- **E01-REQ-11 — Aktualizacja:** WHEN aktualizacja przepina akcję zadania, MediaStation shall zachować stan wyzwalacza.
- **E01-REQ-18 — Wynik:** IF zapis się nie uda, THEN Shell shall przywrócić poprzednią wartość i pokazać komunikat błędu.
- **E01-REQ-11 — Bez restartu:** WHEN użytkownik zatwierdzi zmianę języka albo startu z Windows, MediaStation shall zastosować zmianę bez restartu MediaStation i bez widoku pulpitu (AD-25).

## Invariants & Boundaries

- Binding invariants: `INV-1` (działa od razu), `INV-2`, `INV-8`
- Must not change: teksty starych ekranów (tłumaczy je epic-wersja-angielska); akcja zadania i `--supervise`.

## Verification

| Case / ID | Input / Condition | Expected Observable Output | Check Method |
| --- | --- | --- | --- |
| E01-REQ-13 | `setLanguage en` przy otwartych ustawieniach | nowe teksty po angielsku, OSK dostaje `SetLanguage` | Orchestrator, reducer, L3 |
| E01-REQ-13 | zaślepka Windows: 12 h i 24 h, w obu językach | zegar w formacie z Windows | test hosta i Shella |
| E01-REQ-11 | przełączenie na zaślepce zadania | wyzwalacz wyłączony, snapshot ustawień to pokazuje | L1 adaptera |
| E01-REQ-11 | brak zadania | stan „Wyłączone” i powód, bez „Zapisano” | L1, reducer |
| E01-REQ-11 | przepięcie akcji przy wyłączonym wyzwalaczu | wyzwalacz dalej wyłączony | test `ScheduledTaskAction` |

Verify: Testy .NET bez `Desktop`, `npm test` i `npm run test:edge` przechodzą. Punkty żywe: `not-applicable`, powód `live checks off`. Best-effort na UM760: prawdziwe zadanie i restart Windows w akceptacji epiki.

## References

- parent — _bmad-output/initiative-shell-moonlight-settings/tickets/epic-ustawienia-w-aplikacji/epic-ustawienia-w-aplikacji.md, sekcja Requirements
- experience — _bmad-output/initiative-shell-moonlight-settings/ux-shell-moonlight-settings/EXPERIENCE.md#sekcja-ogólne
- experience — _bmad-output/initiative-shell-moonlight-settings/ux-shell-moonlight-settings/EXPERIENCE.md#voice-and-tone
- design — _bmad-output/initiative-shell-moonlight-settings/ux-shell-moonlight-settings/DESIGN.md#components
- architecture — _bmad-output/initiative-mediastation-mvp/architecture-mediastation/architecture-mediastation.md (AD-25, AD-26 „Język”, AD-32 „Start z Windows”)

## Notes

- Decision (2026-12-24 (auto), Sofia): bilet znaczy zbudowane punkty AD-32 „Start z Windows” w części ustawień; instalator i kreator dochodzą później.
