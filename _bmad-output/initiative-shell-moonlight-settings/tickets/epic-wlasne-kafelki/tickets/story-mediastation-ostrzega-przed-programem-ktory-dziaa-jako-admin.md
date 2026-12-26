---
id: 10
type: story
title: "MediaStation ostrzega przed programem, który działa jako administrator"
parent: epic-wlasne-kafelki
covers: [E02-REQ-20, E02-REQ-22]
invariants: [INV-1, INV-5, INV-8]
context:
  - _bmad-output/initiative-mediastation-mvp/architecture-mediastation/architecture-mediastation.md
  - _bmad-output/initiative-shell-moonlight-settings/ux-shell-moonlight-settings/EXPERIENCE.md
  - _bmad-output/initiative-shell-moonlight-settings/ux-shell-moonlight-settings/DESIGN.md
after: [6]
refined: true
hitl: false
risk: medium
tracker_id: "MED-216"
remote: "nimbalyst://MED-216"
tracker_status: in-progress
---

# MediaStation ostrzega przed programem, który działa jako administrator

## Description

Home nie działa nad programem, który działa jako administrator. MediaStation mówi to przed wyborem programu i po jego uruchomieniu (UX-22). Ten bilet to część wycięta z ticketu 6.

## Requirements

- **E02-REQ-20 — Nad listą:** Shell shall zawsze pokazywać zdanie o programie administratora nad listą w „Dodaj kafelek” i w wierszu „Program”, poza przewijaną częścią.
- **E02-REQ-20 — Odczyt:** WHEN program ma okno po uruchomieniu albo adopcji, NativeAppHost shall podać `elevated` z tokenu procesu w `AppWindowAttached`; odmowa dostępu shall znaczyć `true`, a inny błąd shall nic nie zmieniać.
- **E02-REQ-20 — Kolejne okno:** NativeAppHost shall zmieniać `elevated` w jednym uruchomieniu tylko z `false` na `true`.
- **E02-REQ-20 — Pamięć:** WHILE `tiles.<appId>.elevated` jest `true`, strona kafelka `native` shall pokazywać ostrzeżenie, także po restarcie i także dla wpisu z `apps.json`.
- **E02-REQ-20 — Koniec ostrzeżenia:** WHEN program uruchomi się bez praw, użytkownik zmieni program albo usunie kafelek, MediaStation shall usunąć `elevated`.
- **E02-REQ-20 — Stare okno:** WHILE działa okno programu sprzed zmiany programu, MediaStation shall nie ustawiać z niego `elevated`.
- **E02-REQ-20 — Log:** WHEN `elevated` jest `true`, MediaStation shall zapisać `warn programElevated`.
- **E02-REQ-22 — Języki i ostrość:** Nowe teksty shall pochodzić ze słowników `pl` i `en`, a ekrany shall być ostre przy skali 1, 1,5 i 3.

## Invariants & Boundaries

- Binding invariants: `INV-1`, `INV-5`, `INV-8`
- Must not change: Shell nie może wysłać `elevated`; nie ma go w unii `change`.
- MediaStation nie blokuje takiego kafelka i nie ukrywa go. Program, który bez praw administratora nie rusza, kończy się stanem `Failed` jak dziś, bez osobnego tekstu.
- Poza biletem: lista w sekcji Moonlight nie ma tego zdania (UX-38; epic-hosty-moonlight).

## Verification

| Case / ID | Input / Condition | Expected Observable Output | Check Method |
| --- | --- | --- | --- |
| E02-REQ-20 | token: `true`, odmowa, inny błąd; potem restart | ostrzeżenie, ostrzeżenie, bez zmiany; wartość zostaje | host ze szwem, Orchestrator |
| E02-REQ-20 | drugie okno `false` potem `true` i odwrotnie; stare okno po `setProgram` | `true` zostaje; brak ostrzeżenia; wpis `warn programElevated` | host ze szwem, Orchestrator, test logu |
| E02-REQ-20 | program bez praw, `setProgram`, `removeTile` | brak `elevated` | Orchestrator |
| E02-REQ-20 | obie listy i strona kafelka z `elevated` i bez | zdanie zawsze nad listą; ostrzeżenie tylko przy `true` | reducer, L3 |
| E02-REQ-22 | lista i strona kafelka w `pl` i `en` | zrzuty w trzech skalach | `npm run test:edge` |

Verify: Testy .NET bez `Desktop`, `npm test` i `npm run test:edge` przechodzą; plan podaje ścieżki zrzutów. Punkty żywe: `not-applicable`, powód `live checks off`. Best-effort na UM760: prawdziwy program administratora w akceptacji epiki.

## References

- parent — _bmad-output/initiative-shell-moonlight-settings/tickets/epic-wlasne-kafelki/epic-wlasne-kafelki.md, sekcja Requirements
- experience — _bmad-output/initiative-shell-moonlight-settings/ux-shell-moonlight-settings/EXPERIENCE.md#dodawanie-kafelka
- experience — _bmad-output/initiative-shell-moonlight-settings/ux-shell-moonlight-settings/EXPERIENCE.md#voice-and-tone
- design — _bmad-output/initiative-shell-moonlight-settings/ux-shell-moonlight-settings/DESIGN.md#components
- architecture — _bmad-output/initiative-mediastation-mvp/architecture-mediastation/architecture-mediastation.md (AD-26 „Program administratora (UX-22)”, AD-31, AD-15, AD-24)

## Notes

- Decision (2026-12-25 (auto), Sofia, ran on ALDER): bilet powstał z podziału ticketu 6. Ticket 6 buduje listę i kafelek programu, a ten bilet dodaje ostrzeżenie.
- Jedno sprawdzenie ponad kryteria: test, że `preferences.json` z `elevated` dla nieznanego `appId` nie psuje startu.
