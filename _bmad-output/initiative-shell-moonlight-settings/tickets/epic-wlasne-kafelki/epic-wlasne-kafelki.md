---
type: epic
tracker_id: "MED-179"
remote: "nimbalyst://MED-179"
tracker_status: backlog
title: "Użytkownik dodaje własną stronę i program jako kafelek"
parent: initiative-shell-moonlight-settings
covers: [CAP-1]
okrs: [OKR-1]
invariants: [INV-1, INV-2, INV-5, INV-7, INV-8]
sources:
  - _bmad-output/initiative-shell-moonlight-settings/initiative-shell-moonlight-settings.md
  - _bmad-output/initiative-shell-moonlight-settings/scope-shell-moonlight-settings.md
companions:
  - _bmad-output/initiative-mediastation-mvp/architecture-mediastation/architecture-mediastation.md
  - _bmad-output/initiative-shell-moonlight-settings/ux-shell-moonlight-settings/EXPERIENCE.md
  - _bmad-output/initiative-shell-moonlight-settings/ux-shell-moonlight-settings/DESIGN.md
after: [epic-ustawienia-w-aplikacji]
refined: false
risk: medium
---

# Użytkownik dodaje własną stronę i program jako kafelek

## Description

Druga epika CAP-1. „Dodaj kafelek” tworzy kafelek strony WWW (typ `website`) albo programu z listy zainstalowanych programów (AD-31). Strona działa w Edge z kursorem i klawiaturą ekranową. Kafelek można usunąć razem z profilem przeglądarki.

## Outcome

Autor dodaje nową aplikację z kanapy, bez edycji pliku.

## OKRs

| ID | Measure | Baseline | Passable | Good | Excellent | How Measured | Owning Stories |
| --- | --- | --- | --- | --- | --- | --- | --- |
| OKR-1 | Bez plików | Każda zmiana ustawień to edycja pliku | 0 otwarć pliku config przez 2 tygodnie codziennego używania | nie określono | nie określono | Relacja autora po 2 tygodniach | — (przed podziałem) |

## Invariants

- **INV-1 — Zmiana działa od razu:** MediaStation shall zastosować zmianę ustawienia bez ponownego uruchomienia czegokolwiek przez użytkownika; krótki automatyczny restart ekranu MediaStation jest dozwolony, a otwarte aplikacje działają wtedy dalej.
- **INV-2 — Wspólne ekrany:** Kreator pierwszego uruchomienia shall używać tych samych ekranów co ustawienia.
- **INV-5 — Domownicy:** IF aplikacja się aktualizuje, THEN MediaStation shall zachować kafelki i logowanie do Netflixa bez zmian.
- **INV-7 — Wartości techniczne:** MediaStation shall nadal czytać wartości techniczne edytowane ręcznie w plikach.
- **INV-8 — Reszta kontraktu MVP:** Każde dziecko tej inicjatywy shall spełniać linie Constraints specu MVP, których ta inicjatywa nie zmienia.

## Done when

1. Autor dodaje stronę WWW z adresem wpisanym pilotem, obsługuje ją kursorem, a Home i Wstecz działają (OKR-1).
2. Autor dodaje program Windows z listy, uruchamia go i wraca przez Home; zwykłe zamknięcie programu nie daje stanu awarii.
3. Usunięty kafelek znika od razu, a profil usuniętej strony jest skasowany; profil Netflixa zostaje (INV-5).
4. Strona typu `website` nie dostaje dróg zaufanych klawiszy ani stanu odtwarzania, co dowodzą testy kontraktu w headless Edge.

## Boundaries

- Non-goal: strzałki pilota na dowolnej stronie WWW.
- Non-goal: przypięte gry; owner: epic-hosty-moonlight.
- Non-goal: własna ikona kafelka wybrana przez użytkownika.

## References

- parent — _bmad-output/initiative-shell-moonlight-settings/initiative-shell-moonlight-settings.md, sekcje Capabilities i Invariants
- companion — _bmad-output/initiative-shell-moonlight-settings/scope-shell-moonlight-settings.md
- architecture — _bmad-output/initiative-mediastation-mvp/architecture-mediastation/architecture-mediastation.md (AD-31, AD-25)
- experience — _bmad-output/initiative-shell-moonlight-settings/ux-shell-moonlight-settings/EXPERIENCE.md, sekcje Dodawanie kafelka, Strona WWW, Kafelki
- design — _bmad-output/initiative-shell-moonlight-settings/ux-shell-moonlight-settings/DESIGN.md

## Notes

- Bilety nowych okien strony i programów ze Sklepu czekają na raport `tools/probe-tiles.ps1`, który użytkownik uruchamia na UM760 (sonda z epic-ustawienia-w-aplikacji). Pozostałe bilety nie czekają.
- Ta epika buduje typ `website`, z którego korzysta też link „Otwórz stronę Moonlight” w epic-hosty-moonlight.
- DW-248 (tekst z klawiatury w Plexie), DW-386 i DW-390 należą do tej epiki: dotyczą aplikacji `native`.
