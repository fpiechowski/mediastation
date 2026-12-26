---
id: 2
type: story
title: "„Naucz pilota” przechodzi przez wszystkie osiem funkcji"
parent: epic-pilot-wersja-i-naprawa
covers: [E04-REQ-08, E04-REQ-02, E04-REQ-03, E04-REQ-09]
okrs: [OKR-1]
invariants: [INV-2, INV-8]
context:
  - _bmad-output/initiative-mediastation-mvp/architecture-mediastation/architecture-mediastation.md
  - _bmad-output/initiative-shell-moonlight-settings/ux-shell-moonlight-settings/EXPERIENCE.md
  - _bmad-output/initiative-shell-moonlight-settings/ux-shell-moonlight-settings/DESIGN.md
after: [1]
refined: true
hitl: false
risk: medium
tracker_id: "MED-219"
remote: "nimbalyst://MED-219"
tracker_status: backlog
---

# „Naucz pilota” przechodzi przez wszystkie osiem funkcji

## Description

Sekcja Pilot dostaje wiersz „Naucz pilota”. MediaStation pyta po kolei o wszystkie funkcje i na końcu daje jedną próbę. Bilet rozszerza maszynę i ekran z biletu 4.1.

## Requirements

- **E04-REQ-08 — Kolejność:** WHEN użytkownik wybierze „Naucz pilota”, MediaStation shall pytać po kolei o OK, Wstecz, Home, Klawiaturę, Górę, Dół, Lewo i Prawo.
- **E04-REQ-08 — Postęp:** WHILE trwa krok, MediaStation shall pokazywać numer kroku i czas do końca.
- **E04-REQ-08 — Nowy przycisk:** WHEN przyjdzie nowy przycisk, MediaStation shall przejść do następnego kroku.
- **E04-REQ-02 — Ten sam przycisk:** IF przycisk ma już uczoną funkcję, THEN MediaStation shall pokazać „Ten już działa” i przejść do następnego kroku.
- **E04-REQ-02 — Krok bez naciśnięcia:** IF przez 10 s nie przyjdzie żaden przycisk, THEN MediaStation shall zostawić funkcję bez zmiany i przejść do następnego kroku.
- **E04-REQ-02 — Zajęty w tej nauce:** IF przycisk dostał już funkcję w tej nauce, THEN MediaStation shall odpowiedzieć jak przy przycisku innej funkcji.
- **E04-REQ-08 — Trzy puste kroki:** IF trzy kroki z rzędu miną bez naciśnięcia, THEN MediaStation shall skończyć pytania i zachować nauczone przyciski.
- **E04-REQ-08 — Próba:** WHEN pytania się skończą i coś się zmieniło, MediaStation shall dać jedną próbę dla wszystkich nowych przycisków.
- **E04-REQ-08 — Bez zmian:** IF nauka nic nie zmieniła, THEN MediaStation shall nie dać próby i pokazać „Przyciski bez zmian”.
- **E04-REQ-08 — Drugi pilot:** WHEN użytkownik nauczy drugiego pilota i wybierze „Zostaw”, MediaStation shall zachować przyciski pierwszego.
- **E04-REQ-03 — Przerwanie:** IF użytkownik przytrzyma Wstecz albo shell straci pierwszy plan, THEN MediaStation shall skończyć całą naukę bez żadnej zmiany.
- **E04-REQ-09 — Log:** MediaStation shall zapisać `learningStep` dla każdego kroku i jeden `learningFinished`, bez kodów.

## Invariants & Boundaries

- Binding invariants: `INV-2` (ten sam ekran w kreatorze), `INV-8` (kontrakt MVP)
- Must not change: nauka jednej funkcji i próba z biletu 4.1.
- Non-goal: kreator, „nieznany pilot”.

## Verification

| Case / ID | Input / Condition | Expected Observable Output | Check Method |
| --- | --- | --- | --- |
| E04-REQ-08 | 8 nowych przycisków | 8 kroków w podanej kolejności, jedna próba | Test maszyny ze sztucznym czasem |
| E04-REQ-08 | Trzy puste kroki po dwóch nauczonych | Próba z dwoma przyciskami | Test maszyny |
| E04-REQ-08 | Same puste kroki albo „Ten już działa” | „Przyciski bez zmian”, bez próby | Test maszyny |
| E04-REQ-03 | Przytrzymane Wstecz w kroku 5 | Stara mapa | Test maszyny |
| E04-REQ-08 | Druga nauka z innym urządzeniem | Wpisy obu pilotów w `preferences.json` | Test reducera |

Verify: L3 przechodzi osiem kroków na sztucznych zdarzeniach, próbę i „Zostaw” w obu językach.

## References

- parent — _bmad-output/initiative-shell-moonlight-settings/tickets/epic-pilot-wersja-i-naprawa/epic-pilot-wersja-i-naprawa.md, sekcja Requirements
- experience — _bmad-output/initiative-shell-moonlight-settings/ux-shell-moonlight-settings/EXPERIENCE.md#nauka-pilota
- experience — _bmad-output/initiative-shell-moonlight-settings/ux-shell-moonlight-settings/EXPERIENCE.md#voice-and-tone
- design — _bmad-output/initiative-shell-moonlight-settings/ux-shell-moonlight-settings/DESIGN.md#components
- architecture — _bmad-output/initiative-mediastation-mvp/architecture-mediastation/architecture-mediastation.md (AD-28)
