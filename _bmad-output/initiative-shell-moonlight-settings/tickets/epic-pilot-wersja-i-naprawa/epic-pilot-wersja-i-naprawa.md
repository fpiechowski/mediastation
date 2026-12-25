---
type: epic
tracker_id: "MED-180"
remote: "nimbalyst://MED-180"
tracker_status: backlog
title: "Użytkownik uczy pilota, zmienia kanał i naprawia konfigurację bez plików"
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

# Użytkownik uczy pilota, zmienia kanał i naprawia konfigurację bez plików

## Description

Trzecia epika CAP-1. Sekcja Pilot z nauką i próbą (AD-28), sekcja Wersja z kanałem i ręcznym sprawdzeniem (AD-25) i ekran błędu konfiguracji z akcjami z ostatniej dobrej kopii (AD-24).

## Outcome

Autor i obca osoba naprawiają pilota, kanał i zepsutą konfigurację bez edycji pliku.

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

1. Autor uczy przycisk pilota, potwierdza go w próbie; bez potwierdzenia w 20 s wraca poprzednia mapa, także po awarii ekranu.
2. Autor zmienia kanał aktualizacji z ostrzeżeniem i sprawdza wersję bez restartu (OKR-1).
3. Przy zepsutym pliku konfiguracji pilot działa, a jeden przycisk przywraca ostatnią dobrą kopię i aplikacja startuje.
4. Fizyczny pilot autora działa z nauczonym przyciskiem na UM760.

## Boundaries

- Touch point: wiersze „Pomoc i zgłoszenia” i „Licencje” sekcji Wersja; owner: epic-dokumentacja-uzytkownika.
- Non-goal: mapa przycisków pada, limity czasu i inne wartości techniczne w UI.
- Touch point: krok Pilot kreatora i „Zacznij od nowa”; owner: epic-kreator-pierwszego-uruchomienia.

## References

- parent — _bmad-output/initiative-shell-moonlight-settings/initiative-shell-moonlight-settings.md, sekcje Capabilities i Invariants
- companion — _bmad-output/initiative-shell-moonlight-settings/scope-shell-moonlight-settings.md
- architecture — _bmad-output/initiative-mediastation-mvp/architecture-mediastation/architecture-mediastation.md (AD-28, AD-24 (ekran błędu), AD-25)
- experience — _bmad-output/initiative-shell-moonlight-settings/ux-shell-moonlight-settings/EXPERIENCE.md, sekcje Sekcja Pilot, Sekcja Wersja, Nauka pilota, State Patterns
- design — _bmad-output/initiative-shell-moonlight-settings/ux-shell-moonlight-settings/DESIGN.md

## Notes

- Do czasu kreatora akcja `startOver` z ekranu błędu otwiera ekran główny na wartościach wbudowanych; kreator dochodzi w epic-kreator-pierwszego-uruchomienia. Inception sprawdza to z AD-24.
- DW-573 (stała ścieżka na ekranie błędu) należy do tej epiki.
- Cięcie, gdy epika musi zmaleć (UX): drugi pilot. Próby po nauce nie wolno ciąć.
- Decision (2026-12-25 (auto), Sofia; retro, D2): DW-594 należy do tej epiki. Naprawa z ekranu błędu konfiguracji czyści listę odrzuconych wersji według AD-17, „Po naprawie z ekranu błędu”. `restore` i `startOver` idą według AD-24, „Podmiana jednym przeniesieniem”.
