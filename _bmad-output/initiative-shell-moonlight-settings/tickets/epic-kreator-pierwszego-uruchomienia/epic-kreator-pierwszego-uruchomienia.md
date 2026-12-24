---
type: epic
tracker_id: "MED-184"
remote: "nimbalyst://MED-184"
tracker_status: backlog
title: "Kreator prowadzi nową osobę do działającego ekranu głównego"
parent: initiative-shell-moonlight-settings
covers: [CAP-4]
okrs: [OKR-3, OKR-4]
invariants: [INV-2, INV-3, INV-8]
sources:
  - _bmad-output/initiative-shell-moonlight-settings/initiative-shell-moonlight-settings.md
  - _bmad-output/initiative-shell-moonlight-settings/scope-shell-moonlight-settings.md
companions:
  - _bmad-output/initiative-mediastation-mvp/architecture-mediastation/architecture-mediastation.md
  - _bmad-output/initiative-shell-moonlight-settings/ux-shell-moonlight-settings/EXPERIENCE.md
  - _bmad-output/initiative-shell-moonlight-settings/ux-shell-moonlight-settings/DESIGN.md
after: [epic-ustawienia-w-aplikacji, epic-wlasne-kafelki, epic-hosty-moonlight, epic-pilot-wersja-i-naprawa, epic-instalator]
refined: false
risk: medium
---

# Kreator prowadzi nową osobę do działającego ekranu głównego

## Description

Kreator na tych samych panelach co ustawienia (AD-26), z pamięcią kroku i nauką nieznanego pilota na powitaniu (AD-28).

## Outcome

Nowa osoba dochodzi od instalacji do ekranu głównego bez edycji plików.

## OKRs

| ID | Measure | Baseline | Passable | Good | Excellent | How Measured | Owning Stories |
| --- | --- | --- | --- | --- | --- | --- | --- |
| OKR-3 | Czysty komputer | Po instalacji ekran „Coś nie gra w konfiguracji” | Na czystym Windows 11 instalator i kreator dają działający ekran główny, bez edycji pliku i bez PowerShell; ostrzeżenie o nieznanym wydawcy jest dozwolone | nie określono | nie określono | Próba na czystej instalacji | — (przed podziałem) |
| OKR-4 | Obce osoby | Obca osoba nie uruchomi MediaStation bez pomocy | 3 osoby, które nie znają MediaStation, instalują ją same, tylko z dokumentacją, bez pytania do autora | nie określono | nie określono | 3 próby instalacji | — (przed podziałem) |

## Invariants

- **INV-2 — Wspólne ekrany:** Kreator pierwszego uruchomienia shall używać tych samych ekranów co ustawienia.
- **INV-3 — Kreator bez Moonlight:** IF użytkownik nie używa Moonlight, THEN kreator shall doprowadzić go do działającego ekranu głównego.
- **INV-8 — Reszta kontraktu MVP:** Każde dziecko tej inicjatywy shall spełniać linie Constraints specu MVP, których ta inicjatywa nie zmienia.

## Done when

1. Na pustym data root kreator startuje sam i samym pilotem prowadzi do ekranu głównego (OKR-3).
2. Osoba bez Moonlight pomija krok 4 i ma działający ekran główny (INV-3).
3. Przerwany kreator wraca do kroku, na którym stanął.
4. Dom z konfiguracją nigdy nie pokazuje kreatora sam z siebie (INV-5).
5. Na czystym Windows 11 instalator i kreator prowadzą do działającego ekranu głównego (OKR-3).
6. Trzy nieznane przyciski na powitaniu uruchamiają naukę pilota (AD-28).

## Boundaries

- Non-goal: logowanie do Netflixa w kreatorze.
- Non-goal: nowe panele, których nie ma w ustawieniach (INV-2).

## References

- parent — _bmad-output/initiative-shell-moonlight-settings/initiative-shell-moonlight-settings.md, sekcje Capabilities i Invariants
- companion — _bmad-output/initiative-shell-moonlight-settings/scope-shell-moonlight-settings.md
- architecture — _bmad-output/initiative-mediastation-mvp/architecture-mediastation/architecture-mediastation.md (AD-24, AD-26, AD-28)
- experience — _bmad-output/initiative-shell-moonlight-settings/ux-shell-moonlight-settings/EXPERIENCE.md, sekcje Kreator pierwszego uruchomienia
- design — _bmad-output/initiative-shell-moonlight-settings/ux-shell-moonlight-settings/DESIGN.md
