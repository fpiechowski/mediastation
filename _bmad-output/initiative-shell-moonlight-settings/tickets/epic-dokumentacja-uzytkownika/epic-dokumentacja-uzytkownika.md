---
type: epic
tracker_id: "MED-186"
remote: "nimbalyst://MED-186"
tracker_status: backlog
title: "Obca osoba instaluje MediaStation tylko z dokumentacją"
parent: initiative-shell-moonlight-settings
covers: [CAP-6]
okrs: [OKR-4]
invariants: [INV-6, INV-8]
sources:
  - _bmad-output/initiative-shell-moonlight-settings/initiative-shell-moonlight-settings.md
  - _bmad-output/initiative-shell-moonlight-settings/scope-shell-moonlight-settings.md
companions:
  - _bmad-output/initiative-mediastation-mvp/architecture-mediastation/architecture-mediastation.md
  - _bmad-output/initiative-shell-moonlight-settings/ux-shell-moonlight-settings/EXPERIENCE.md
  - _bmad-output/initiative-shell-moonlight-settings/ux-shell-moonlight-settings/DESIGN.md
after: [epic-pilot-wersja-i-naprawa, epic-osobne-repo-wydan, epic-instalator, epic-kreator-pierwszego-uruchomienia, epic-wersja-angielska]
refined: false
risk: low
---

# Obca osoba instaluje MediaStation tylko z dokumentacją

## Description

Dokumentacja użytkownika w `docs/user`, kopiowana do publicznego repo przy stabilnym wydaniu (AD-33).

## Outcome

3 osoby, które nie znają MediaStation, instalują ją same, tylko z dokumentacją.

## OKRs

| ID | Measure | Baseline | Passable | Good | Excellent | How Measured | Owning Stories |
| --- | --- | --- | --- | --- | --- | --- | --- |
| OKR-4 | Obce osoby | Obca osoba nie uruchomi MediaStation bez pomocy | 3 osoby, które nie znają MediaStation, instalują ją same, tylko z dokumentacją, bez pytania do autora | nie określono | nie określono | 3 próby instalacji | — (przed podziałem) |

## Invariants

- **INV-6 — Aktualizacje po zmianie repo:** IF wydania przechodzą do nowego publicznego repo, THEN instalacje z wydaniem pomostowym albo nowszym, a także starsze instalacje zaktualizowane przed zmianą widoczności obecnego repo, shall nadal dostawać aktualizacje. Instalacja starsza niż wydanie pomostowe, która nie zaktualizuje się przed tą zmianą, potrzebuje instalatora.
- **INV-8 — Reszta kontraktu MVP:** Każde dziecko tej inicjatywy shall spełniać linie Constraints specu MVP, których ta inicjatywa nie zmienia.

## Done when

1. Publiczne repo pokazuje instalację, przejście przez ostrzeżenie Windows i Smart App Control, pierwsze kroki i znane ograniczenia w obu językach.
2. 3 osoby, które nie znają MediaStation, instalują ją same, tylko z dokumentacją, bez pytania do autora (OKR-4).
3. Dokumentacja mówi prawdę o Sunshine, programach z prawami administratora i instalacjach starszych niż wydanie pomostowe (INV-6).
4. Sekcja Wersja ma wiersze „Pomoc i zgłoszenia” (kod QR i adres publicznego repo) i „Licencje”.

## Boundaries

- Non-goal: obietnica terminu odpowiedzi na zgłoszenia.
- Non-goal: samo publiczne wydanie; to osobna decyzja autora.

## References

- parent — _bmad-output/initiative-shell-moonlight-settings/initiative-shell-moonlight-settings.md, sekcje Capabilities i Invariants
- companion — _bmad-output/initiative-shell-moonlight-settings/scope-shell-moonlight-settings.md
- architecture — _bmad-output/initiative-mediastation-mvp/architecture-mediastation/architecture-mediastation.md (AD-33, AD-32)
- experience — _bmad-output/initiative-shell-moonlight-settings/ux-shell-moonlight-settings/EXPERIENCE.md, sekcje Foundation
- design — _bmad-output/initiative-shell-moonlight-settings/ux-shell-moonlight-settings/DESIGN.md

## Notes

- Open question: czy regulaminy serwisów i prawa do ich nazw i ikon pozwalają na publiczną aplikację? Właściciel: autor. Termin: przed publicznym wydaniem.
- Próba 3 osób to krok użytkownika; bilety zespołu mają `hitl = false`.
- Decision (2026-12-24 (auto), Sofia): wiersze „Pomoc i zgłoszenia” i „Licencje” sekcji Wersja są w tej epice, bo potrzebują nazwy publicznego repo i tekstu licencji.
- Wskazówka dla dokumentacji (2026-12-27, UM760, Vibepollo): grę na komputerze dodaj przez `Command`, nie `Detached command`, żeby host śledził jej proces; wtedy po zamknięciu gry obraz kończy się sam (launcher, np. Steam Big Picture, go nie kończy).
- Dopisek do wskazówki (2026-12-27 (auto), Winston, AD-30 „Launcher i `Detached command`”): gdy po zamknięciu gry albo launchera obraz zostaje, naciśnij Home i wybierz „Rozłącz”. MediaStation sama takiego obrazu nie zamyka.
