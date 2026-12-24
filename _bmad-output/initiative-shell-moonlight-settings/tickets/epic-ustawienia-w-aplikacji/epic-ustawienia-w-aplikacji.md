---
type: epic
tracker_id: "MED-178"
remote: "nimbalyst://MED-178"
tracker_status: backlog
title: "Kafelki i ogólne ustawienia zmienia się w aplikacji"
parent: initiative-shell-moonlight-settings
covers: [CAP-1]
okrs: [OKR-1, OKR-5]
invariants: [INV-1, INV-2, INV-5, INV-7, INV-8]
sources:
  - _bmad-output/initiative-shell-moonlight-settings/initiative-shell-moonlight-settings.md
  - _bmad-output/initiative-shell-moonlight-settings/scope-shell-moonlight-settings.md
companions:
  - _bmad-output/initiative-mediastation-mvp/architecture-mediastation/architecture-mediastation.md
  - _bmad-output/initiative-shell-moonlight-settings/ux-shell-moonlight-settings/EXPERIENCE.md
  - _bmad-output/initiative-shell-moonlight-settings/ux-shell-moonlight-settings/DESIGN.md
after: []
refined: false
risk: high
---

# Kafelki i ogólne ustawienia zmienia się w aplikacji

## Description

Pierwsza z trzech epik CAP-1. Daje fundament, na którym stoją wszystkie następne: plik `preferences.json` z migracją domu autora (AD-24), rejestr aplikacji zmieniany na żywo (AD-25), ekrany ustawień i słowniki tekstów w dwóch językach (AD-26), pole tekstowe z klawiaturą ekranową (AD-27) i mapę bazową jako wartość wbudowaną (AD-28, bez nauki). Użytkownik widzi przycisk „Ustawienia” oraz sekcje Kafelki i Ogólne. Epika zawiera też dwie sondy, które użytkownik uruchamia na UM760.

## Outcome

Autor zmienia kafelki, imię, język i start z Windows samym pilotem, a jego dom po aktualizacji wygląda jak przed nią.

## OKRs

| ID | Measure | Baseline | Passable | Good | Excellent | How Measured | Owning Stories |
| --- | --- | --- | --- | --- | --- | --- | --- |
| OKR-1 | Bez plików | Każda zmiana ustawień to edycja pliku | 0 otwarć pliku config przez 2 tygodnie codziennego używania | nie określono | nie określono | Relacja autora po 2 tygodniach | — (przed podziałem) |
| OKR-5 | Domownicy | Kafelki i logowanie do Netflixa działają | Po aktualizacji w domu autora kafelki i logowanie do Netflixa zostają bez zmian | nie określono | nie określono | Próba aktualizacji w domu autora | — (przed podziałem) |

## Invariants

- **INV-1 — Zmiana działa od razu:** MediaStation shall zastosować zmianę ustawienia bez ponownego uruchomienia czegokolwiek przez użytkownika; krótki automatyczny restart ekranu MediaStation jest dozwolony, a otwarte aplikacje działają wtedy dalej.
- **INV-2 — Wspólne ekrany:** Kreator pierwszego uruchomienia shall używać tych samych ekranów co ustawienia.
- **INV-5 — Domownicy:** IF aplikacja się aktualizuje, THEN MediaStation shall zachować kafelki i logowanie do Netflixa bez zmian.
- **INV-7 — Wartości techniczne:** MediaStation shall nadal czytać wartości techniczne edytowane ręcznie w plikach.
- **INV-8 — Reszta kontraktu MVP:** Każde dziecko tej inicjatywy shall spełniać linie Constraints specu MVP, których ta inicjatywa nie zmienia.

## Done when

1. Z ekranu głównego autor wchodzi w „Ustawienia” i pilotem ukrywa, przestawia i nazywa kafelek; zmiana jest widoczna od razu, bez restartu (INV-1, OKR-1).
2. Autor zmienia imię, język i start z Windows; puste imię daje powitanie bez imienia.
3. Po aktualizacji konfiguracji z `v0.3.0` imię „Eliza”, język polski, kafelki i logowanie do Netflixa zostają bez zmian, a pliki techniczne mają tę samą treść (INV-5, INV-7).
4. Nieudany start nowej wersji nie zmienia niczego w `config\`, więc rollback zastaje znaną konfigurację.
5. `tools/probe-moonlight.ps1` i `tools/probe-tiles.ps1` są gotowe, a użytkownik ma instrukcję ich uruchomienia na UM760.
6. Ekrany ustawień i klawiatura ekranowa są ostre przy skali 1, 1,5 i 3 (zrzuty w testach, AD-26); telewizor 4K sprawdza użytkownik na UM760 (D20). Następne epiki z ekranami dają ten sam dowód.

## Boundaries

- Non-goal: własne kafelki i usuwanie kafelków; owner: epic-wlasne-kafelki.
- Non-goal: hosty i gry Moonlight; owner: epic-hosty-moonlight.
- Non-goal: nauka pilota, sekcja Wersja i akcje na ekranie błędu konfiguracji; owner: epic-pilot-wersja-i-naprawa.
- Non-goal: tłumaczenie starych ekranów; owner: epic-wersja-angielska.

## References

- parent — _bmad-output/initiative-shell-moonlight-settings/initiative-shell-moonlight-settings.md, sekcje Capabilities i Invariants
- companion — _bmad-output/initiative-shell-moonlight-settings/scope-shell-moonlight-settings.md
- architecture — _bmad-output/initiative-mediastation-mvp/architecture-mediastation/architecture-mediastation.md (AD-24, AD-25, AD-26, AD-27, AD-28 (tylko mapa bazowa))
- experience — _bmad-output/initiative-shell-moonlight-settings/ux-shell-moonlight-settings/EXPERIENCE.md, sekcje Information Architecture, Home, Ustawienia, Wpisywanie tekstu
- design — _bmad-output/initiative-shell-moonlight-settings/ux-shell-moonlight-settings/DESIGN.md

## Notes

- Decision (2026-12-24 (auto), Sofia): CAP-1 to trzy epiki, bo jedna jest za duża na jedną akceptację: ta (fundament, Kafelki, Ogólne), epic-wlasne-kafelki i epic-pilot-wersja-i-naprawa.
- Decision (2026-12-24 (auto), Sofia): obie sondy to bilety tej epiki bez zależności (`after = []`), żeby użytkownik uruchomił je na UM760, zanim zacznie się epic-hosty-moonlight. Sondę Moonlight opisuje AD-29, a sondę kafelków AD-31. Epika nie czeka na wynik, a bilet sondy jest skończony, gdy skrypt i jego self-test są gotowe.
- Decision (2026-12-24 (auto), Sofia): pierwszy bilet fundamentu to `preferences.json` z migracją domu autora. Pierwszy bilet ekranów tworzy słowniki `strings.pl.json` i `strings.en.json`; każdy następny bilet dopisuje oba języki.
- Żaden pierwszy bilet tej epiki nie potrzebuje kroku użytkownika.
- Cięcie, gdy epika musi zmaleć (UX): klik jako OK (H-6). Kopii ostatniej dobrej konfiguracji nie wolno ciąć.
- DW-576 (`AtomicFile` bez flush na dysk) należy do tej epiki.
