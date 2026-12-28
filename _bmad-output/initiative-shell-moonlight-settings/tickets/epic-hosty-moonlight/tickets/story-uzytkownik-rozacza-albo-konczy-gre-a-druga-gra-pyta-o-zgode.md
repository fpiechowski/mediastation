---
id: 7
type: story
title: "Użytkownik rozłącza albo kończy grę, a druga gra pyta o zgodę"
parent: epic-hosty-moonlight
covers: [E03-REQ-16, E03-REQ-22, E03-REQ-23]
okrs: [OKR-2]
invariants: [INV-8]
after: [6]
hitl: false
risk: high
refined: true
context:
  - _bmad-output/initiative-mediastation-mvp/architecture-mediastation/architecture-mediastation.md
  - _bmad-output/initiative-shell-moonlight-settings/ux-shell-moonlight-settings/EXPERIENCE.md
  - _bmad-output/initiative-shell-moonlight-settings/ux-shell-moonlight-settings/DESIGN.md
tracker_id: "MED-212"
remote: "nimbalyst://MED-212"
tracker_status: in-progress
---

# Użytkownik rozłącza albo kończy grę, a druga gra pyta o zgodę

## Description

„Rozłącz” i „Zakończ grę” to dwie różne akcje.

- **Rozłącz:** zamyka klienta; gra działa dalej.
- **Zakończ grę:** `quit` na komputerze, także dla gry z innego urządzenia.

## Requirements

- **E03-REQ-16 — Rozłącz:** WHEN użytkownik wybierze „Rozłącz”, MediaStation shall zamknąć klienta bez `quit` i bez komunikatu.
- **E03-REQ-16 — Potwierdzenie:** WHEN użytkownik wybierze „Zakończ grę”, Shell shall pokazać dialog o niezapisanym postępie z fokusem na „Anuluj”.
- **E03-REQ-16 — Zakończenie:** WHEN użytkownik potwierdzi, MediaStation shall wysłać `quit <host>` z terminem 30 s i sprawdzić stan komputera.
- **E03-REQ-16 — Nieudane zakończenie:** IF stan nie jest `none` i nie jest `unknown` ani `noneOwn` z kodem 0, THEN MediaStation shall pokazać „Nie udało się zakończyć gry” z nazwą komputera.
- **E03-REQ-16 — Inna gra:** IF na komputerze działa inna gra, THEN Shell shall pokazać dialog „Wróć do działającej gry”, „Zakończ i uruchom nową”, „Anuluj”.
- **E03-REQ-16 — Zamiana:** WHEN użytkownik wybierze „Zakończ i uruchom nową”, MediaStation shall uruchomić nową grę dopiero po udanym zakończeniu.
- **E03-REQ-22 — Okno quit (DW-307):** WHILE działa proces `quit`, ekran MediaStation shall zostawać na wierzchu najpóźniej 2 s po wyborze.
- **E03-REQ-16 — Bez gry na komputerze:** WHILE sesja ma `gameEnded`, pasek shall mieć [Rozłącz] i nie mieć [Zakończ grę].
- **E03-REQ-16 — Gra skończyła się wcześniej:** IF po `quit` stan to `none`, THEN MediaStation shall zamknąć klienta i uznać zakończenie za udane przy każdym kodzie wyjścia.

## Invariants & Boundaries

- Binding invariants: `INV-8`
- Klucz klienta, adresy i nazwy komputerów nie trafiają do logu ani do fixture'ów w repo (`E03-REQ-05`).
- Must not change: pliki techniczne `apps.json`, `input.json`, `settings.json`; MediaStation niczego nie zapisuje w danych Moonlight.

## Verification

| Case / ID | Input / Condition | Expected Observable Output | Check Method |
| --- | --- | --- | --- |
| E03-REQ-16 | `none`, `unknown` z kodem 0 i 1, inna gra, `noneOwn` z kodem 0 i 1 | sukces, sukces, komunikat, dialog, sukces, komunikat | Orchestrator |
| E03-REQ-16 | dialogi w `pl` i `en` | fokus na bezpiecznej odpowiedzi | L3 |
| DW-307 | `quit` z zastępczym oknem | shell na wierzchu | host z zaślepką okien |
| E03-REQ-16 | żywy klient, `none` i kod `quit` 1 | `ok: true`, klient zamknięty, bez komunikatu | Orchestrator |
| E03-REQ-16 | `startFailed`, ponowienie z wynikiem `conflict`, potem „Anuluj” | `lastOutcome` zostaje, a `otherGameTitle` ma nazwę działającej gry; pasek dalej pokazuje komunikat | Orchestrator, L3 |

Verify: Testy .NET bez `Desktop`, `npm test` i `npm run test:edge` przechodzą. Punkty żywe: `not-applicable`, powód `live checks off`. Best-effort na UM760: prawdziwy `quit` i okno Qt (DW-307).

## References

- parent — _bmad-output/initiative-shell-moonlight-settings/tickets/epic-hosty-moonlight/epic-hosty-moonlight.md, sekcja Requirements
- experience — _bmad-output/initiative-shell-moonlight-settings/ux-shell-moonlight-settings/EXPERIENCE.md#uruchomienie-powrót-i-koniec-gry
- experience — _bmad-output/initiative-shell-moonlight-settings/ux-shell-moonlight-settings/EXPERIENCE.md#ekran-komputera
- design — _bmad-output/initiative-shell-moonlight-settings/ux-shell-moonlight-settings/DESIGN.md#components
- architecture — _bmad-output/initiative-mediastation-mvp/architecture-mediastation/architecture-mediastation.md (AD-30, AD-29 „Różnice hostów”, AD-15)
- deferred work — _bmad-output/initiative-mediastation-mvp/deferred-work.md (DW-307)

## Notes

- Jedno sprawdzenie ponad kryteria (ryzyko high): test, że przed potwierdzeniem w dialogu żadna droga nie wysyła `quit`.
- AD, które bilet buduje: dopisz `[zbudowane, ticket <ref>, <data> (auto)]` przy zbudowanym punkcie reguły.
- Decision (2026-12-27 (auto), Sofia, ran on ALDER): arch-13, przy zakończeniu gry `noneOwn` działa jak `unknown`: sukces tylko przy kodzie 0 (AD-29 „Cudza gra na Vibepollo”).
- Decision (2026-12-27 (auto), Sofia, ran on ALDER): arch-14 i UX-47 dodały wiersz o `conflict` po nieudanym starcie (AD-30).
