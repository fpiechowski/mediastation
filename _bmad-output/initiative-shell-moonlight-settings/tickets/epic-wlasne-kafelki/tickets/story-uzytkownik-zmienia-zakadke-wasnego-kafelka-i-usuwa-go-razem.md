---
id: 4
type: story
title: "Użytkownik zmienia zakładkę własnego kafelka i usuwa go razem z profilem"
parent: epic-wlasne-kafelki
covers: [E02-REQ-12, E02-REQ-13, E02-REQ-14, E02-REQ-22]
okrs: [OKR-1]
invariants: [INV-1, INV-5]
context:
  - _bmad-output/initiative-mediastation-mvp/architecture-mediastation/architecture-mediastation.md
  - _bmad-output/initiative-shell-moonlight-settings/ux-shell-moonlight-settings/EXPERIENCE.md
  - _bmad-output/initiative-shell-moonlight-settings/ux-shell-moonlight-settings/DESIGN.md
  - _bmad-output/initiative-shell-moonlight-settings/ux-shell-moonlight-settings/mockups/key-settings-tiles.html
after: [3]
refined: true
hitl: false
risk: high
tracker_id: "MED-198"
remote: "nimbalyst://MED-198"
tracker_status: in-progress
---

# Użytkownik zmienia zakładkę własnego kafelka i usuwa go razem z profilem

## Description

Strona kafelka własnej strony i własnego programu dostaje wiersze „Zakładka” i „Usuń kafelek”.

- **Od razu:** kafelek znika albo zmienia zakładkę bez restartu.
- **Dane:** usunięta strona traci swój profil, Netflix nie.

## Requirements

- **E02-REQ-12 — Własny kafelek:** Komunikat `settings` shall mówić, czy kafelek jest własny (z `ownApps`), a Shell shall pokazywać wiersze „Zakładka” i „Usuń kafelek” tylko dla własnego.
- **E02-REQ-12 — Zakładka:** WHEN użytkownik wybierze inną zakładkę własnego kafelka, MediaStation shall przenieść go na koniec tej zakładki bez ponownego uruchomienia.
- **E02-REQ-13 — Dialog:** WHEN użytkownik wybierze „Usuń kafelek”, Shell shall pokazać dialog z fokusem na „Anuluj”; przy stronie WWW dialog shall mówić, że zniknie też zalogowanie.
- **E02-REQ-13 — Usunięcie:** WHEN użytkownik potwierdzi, MediaStation shall zamknąć działającą aplikację, usunąć kafelek i postawić fokus na sąsiednim wierszu.
- **E02-REQ-13 — Rejestr:** WHEN aplikacja się skończy, Orchestrator shall wysłać `SetAppRegistry` bez usuniętego wpisu (rejestr na żywo z ticketu 2).
- **E02-REQ-13 — Nieudane zamknięcie:** IF aplikacja się nie zamknie, THEN kafelek shall zostać, a Shell shall pokazać „Nie udało się zamknąć aplikacji <nazwa>. Spróbuj jeszcze raz.”
- **E02-REQ-14 — Zapis profilu:** WHEN MediaStation usuwa kafelek strony, shall dopisać jego `appId` do `removedProfiles` w tym samym zapisie.
- **E02-REQ-14 — Kasowanie:** WHEN procesy z profilem się skończą, Store shall usunąć `profiles\<appId>`, tylko dla nazw `site-<8 hex>` z listy.
- **E02-REQ-14 — Ponowienie:** IF usunięcie profilu się nie uda, THEN MediaStation shall ponowić je po gotowości przy następnym starcie.
- **E02-REQ-22 — Języki i ostrość:** Nowe teksty shall pochodzić ze słowników `pl` i `en`, a ekrany shall być ostre przy skali 1, 1,5 i 3.

## Invariants & Boundaries

- Binding invariants: `INV-1` (działa od razu), `INV-5` (profil Netflixa zostaje)
- Must not change: kafelki z `apps.json` nie mają wierszy „Zakładka” i „Usuń kafelek”.
- Poza biletem: „Odepnij” dla gier (epic-hosty-moonlight).

## Verification

| Case / ID | Input / Condition | Expected Observable Output | Check Method |
| --- | --- | --- | --- |
| E02-REQ-12 | strona z Video na Audio | koniec zakładki Audio | reducer, Core |
| E02-REQ-13 | działająca aplikacja, „Anuluj” i zgoda | nic; potem `StopApp`, `ProcessExited`, usunięcie | Orchestrator |
| E02-REQ-14 | `removedProfiles` z nazwą `netflix` i z `site-…` | usunięty tylko `site-…` | Store na folderze tymczasowym |
| E02-REQ-14 | plik profilu zablokowany, potem start | profil usunięty po gotowości | Store |
| E02-REQ-22 | dialog w `pl` i `en` | zrzuty w trzech skalach | `npm run test:edge` |

Verify: Testy .NET bez `Desktop`, `npm test` i `npm run test:edge` przechodzą. Punkty żywe: `not-applicable`, powód `live checks off`. Best-effort na UM760: usunięcie zalogowanej strony w akceptacji epiki.

## References

- parent — _bmad-output/initiative-shell-moonlight-settings/tickets/epic-wlasne-kafelki/epic-wlasne-kafelki.md, sekcja Requirements
- experience — _bmad-output/initiative-shell-moonlight-settings/ux-shell-moonlight-settings/EXPERIENCE.md#kafelki
- design — _bmad-output/initiative-shell-moonlight-settings/ux-shell-moonlight-settings/DESIGN.md#components
- mockup — _bmad-output/initiative-shell-moonlight-settings/ux-shell-moonlight-settings/mockups/key-settings-tiles.html (ekran 4)
- architecture — _bmad-output/initiative-mediastation-mvp/architecture-mediastation/architecture-mediastation.md (AD-25 „Usunięcie i ukrycie” i „Profil usuniętej strony”, AD-24 `removedProfiles`, AD-26)

## Notes

- Usuwanie własnego programu to ta sama ścieżka; na prawdziwym wpisie programu sprawdza ją ticket 6.
- Jedno sprawdzenie ponad kryteria (ryzyko high): test, że żadna wartość `removedProfiles` nie usuwa katalogu poza `profiles\site-<8 hex>` (nazwy z `..`, separatorami i dowiązaniem).
