---
type: epic
tracker_id: "MED-185"
remote: "nimbalyst://MED-185"
tracker_status: backlog
title: "MediaStation mówi po angielsku na angielskim Windows"
parent: initiative-shell-moonlight-settings
covers: [CAP-5]
okrs: [OKR-4]
invariants: [INV-5, INV-8]
sources:
  - _bmad-output/initiative-shell-moonlight-settings/initiative-shell-moonlight-settings.md
  - _bmad-output/initiative-shell-moonlight-settings/scope-shell-moonlight-settings.md
companions:
  - _bmad-output/initiative-mediastation-mvp/architecture-mediastation/architecture-mediastation.md
  - _bmad-output/initiative-shell-moonlight-settings/ux-shell-moonlight-settings/EXPERIENCE.md
  - _bmad-output/initiative-shell-moonlight-settings/ux-shell-moonlight-settings/DESIGN.md
after: [epic-kreator-pierwszego-uruchomienia]
refined: false
risk: medium
---

# MediaStation mówi po angielsku na angielskim Windows

## Description

Komplet angielskich tekstów dla starych ekranów MVP, błędy z kodem i parametrami oraz strażnik literałów (AD-26). Nowe ekrany mają oba języki już od swoich biletów, a instalator ma je z epic-instalator.

## Outcome

Obca osoba bez znajomości polskiego używa MediaStation po angielsku.

## OKRs

| ID | Measure | Baseline | Passable | Good | Excellent | How Measured | Owning Stories |
| --- | --- | --- | --- | --- | --- | --- | --- |
| OKR-4 | Obce osoby | Obca osoba nie uruchomi MediaStation bez pomocy | 3 osoby, które nie znają MediaStation, instalują ją same, tylko z dokumentacją, bez pytania do autora | nie określono | nie określono | 3 próby instalacji | — (przed podziałem) |

## Invariants

- **INV-5 — Domownicy:** IF aplikacja się aktualizuje, THEN MediaStation shall zachować kafelki i logowanie do Netflixa bez zmian.
- **INV-8 — Reszta kontraktu MVP:** Każde dziecko tej inicjatywy shall spełniać linie Constraints specu MVP, których ta inicjatywa nie zmienia.

## Done when

1. Na angielskim Windows żaden ekran MediaStation ani klawiatura ekranowa nie pokazuje polskiego tekstu poza nazwami własnymi (OKR-4).
2. Bramka zatrzymuje polski literał w kodzie ekranów i klucz, którego brakuje w jednym języku.
3. Instalacja sprzed zmiany zostaje po polsku po aktualizacji (INV-5).

## Boundaries

- Non-goal: trzeci język.
- Touch point: język instalatora; owner: epic-instalator.
- Touch point: dokumentacja w dwóch językach; owner: epic-dokumentacja-uzytkownika.

## References

- parent — _bmad-output/initiative-shell-moonlight-settings/initiative-shell-moonlight-settings.md, sekcje Capabilities i Invariants
- companion — _bmad-output/initiative-shell-moonlight-settings/scope-shell-moonlight-settings.md
- architecture — _bmad-output/initiative-mediastation-mvp/architecture-mediastation/architecture-mediastation.md (AD-26)
- experience — _bmad-output/initiative-shell-moonlight-settings/ux-shell-moonlight-settings/EXPERIENCE.md, sekcje Voice and Tone
- design — _bmad-output/initiative-shell-moonlight-settings/ux-shell-moonlight-settings/DESIGN.md

## Notes

- Open question: co pokazuje wiersz „Do oceny” po angielsku? Filmweb jest polski. Właściciel: Sofia. Termin: inception tej epiki.
- Decision (2026-12-25 (auto), Sofia; retro epic-ustawienia-w-aplikacji, W3): napisy klawiatury ekranowej nie należą do zakresu tej epiki. Od biletu 1.8 są w obu językach: „Usuń” (Delete), „Spacja” (Space), „Gotowe” (Done) i wskazówka „Tu nie ma pola do pisania. Gotowe zamyka klawiaturę.” (klucze `osk.*`). „Done when” 1 nadal je sprawdza.
- Note (2026-12-25 (auto), Sofia): do końca tej epiki nowa instalacja na angielskim Windows pokazuje stare teksty po polsku, a nowe po angielsku.
