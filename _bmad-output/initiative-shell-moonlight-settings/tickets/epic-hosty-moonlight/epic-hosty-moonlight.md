---
type: epic
tracker_id: "MED-183"
remote: "nimbalyst://MED-183"
tracker_status: backlog
title: "Zakładka Game pokazuje hosty Moonlight i ich gry"
parent: initiative-shell-moonlight-settings
covers: [CAP-2]
okrs: [OKR-1, OKR-2]
invariants: [INV-1, INV-2, INV-4, INV-5, INV-8]
sources:
  - _bmad-output/initiative-shell-moonlight-settings/initiative-shell-moonlight-settings.md
  - _bmad-output/initiative-shell-moonlight-settings/scope-shell-moonlight-settings.md
companions:
  - _bmad-output/initiative-mediastation-mvp/architecture-mediastation/architecture-mediastation.md
  - _bmad-output/initiative-shell-moonlight-settings/ux-shell-moonlight-settings/EXPERIENCE.md
  - _bmad-output/initiative-shell-moonlight-settings/ux-shell-moonlight-settings/DESIGN.md
after: [epic-ustawienia-w-aplikacji, epic-wlasne-kafelki]
refined: false
risk: high
---

# Zakładka Game pokazuje hosty Moonlight i ich gry

## Description

Katalog Moonlight tylko do odczytu (AD-29), jedna sesja Moonlight z rozpoznaniem jej końca (AD-30), ekran komputera, przypięte gry, kafelek całej aplikacji i sekcja Moonlight w ustawieniach.

## Outcome

Autor dochodzi z ekranu głównego do gry na dowolnym włączonym hoście samym pilotem, bez listy hostów w oknie Moonlight.

## OKRs

| ID | Measure | Baseline | Passable | Good | Excellent | How Measured | Owning Stories |
| --- | --- | --- | --- | --- | --- | --- | --- |
| OKR-1 | Bez plików | Każda zmiana ustawień to edycja pliku | 0 otwarć pliku config przez 2 tygodnie codziennego używania | nie określono | nie określono | Relacja autora po 2 tygodniach | — (przed podziałem) |
| OKR-2 | Gra z pilota | Kafelek prowadzi do jednego hosta z `apps.json` albo do okna Moonlight | Autor dochodzi z ekranu głównego do gry na dowolnym włączonym hoście samym pilotem, bez listy hostów w oknie Moonlight | nie określono | nie określono | Próba na UM760 | — (przed podziałem) |

## Invariants

- **INV-1 — Zmiana działa od razu:** MediaStation shall zastosować zmianę ustawienia bez ponownego uruchomienia czegokolwiek przez użytkownika; krótki automatyczny restart ekranu MediaStation jest dozwolony, a otwarte aplikacje działają wtedy dalej.
- **INV-2 — Wspólne ekrany:** Kreator pierwszego uruchomienia shall używać tych samych ekranów co ustawienia.
- **INV-4 — Granie bez listy hostów:** IF MediaStation nie umie odczytać hostów z Moonlight, THEN kafelek całej aplikacji Moonlight shall nadal pozwalać grać.
- **INV-5 — Domownicy:** IF aplikacja się aktualizuje, THEN MediaStation shall zachować kafelki i logowanie do Netflixa bez zmian.
- **INV-8 — Reszta kontraktu MVP:** Każde dziecko tej inicjatywy shall spełniać linie Constraints specu MVP, których ta inicjatywa nie zmienia.

## Done when

1. Zakładka Game pokazuje każdy komputer znany Moonlight, także wyłączony z wyraźnym oznaczeniem (OKR-2).
2. Autor otwiera komputer, widzi gry z okładkami, uruchamia grę, wraca do niej i ją kończy samym pilotem, na hoście Vibepollo na UM760.
3. Autor przypina grę i uruchamia ją z zakładki Game.
4. Przy nieczytelnej liście komputerów kafelek całej aplikacji Moonlight nadal pozwala grać (INV-4).
5. Testy katalogu biegną na fixture'ach Vibepollo i Sunshine, a klucz klienta i adresy nie trafiają do logu.
6. W sekcji Moonlight autor wskazuje program Moonlight z listy, a „Otwórz Moonlight” na podstronie „Dodaj komputer” otwiera jego okno i wraca na tę podstronę.

## Boundaries

- Non-goal: parowanie hostów w MediaStation; hosta dodaje się w oknie Moonlight.
- Non-goal: instalowanie klienta Moonlight.
- Non-goal: funkcje Vibepollo, których Moonlight nie pokazuje.
- Touch point: kreator, krok Moonlight; owner: epic-kreator-pierwszego-uruchomienia.

## References

- parent — _bmad-output/initiative-shell-moonlight-settings/initiative-shell-moonlight-settings.md, sekcje Capabilities i Invariants
- companion — _bmad-output/initiative-shell-moonlight-settings/scope-shell-moonlight-settings.md
- architecture — _bmad-output/initiative-mediastation-mvp/architecture-mediastation/architecture-mediastation.md (AD-29, AD-30)
- experience — _bmad-output/initiative-shell-moonlight-settings/ux-shell-moonlight-settings/EXPERIENCE.md, sekcje Sekcja Moonlight, Moonlight
- design — _bmad-output/initiative-shell-moonlight-settings/ux-shell-moonlight-settings/DESIGN.md

## Notes

- Raport `tools/probe-moonlight.ps1` z UM760 (sonda z epic-ustawienia-w-aplikacji; użytkownik uruchamia ją i pięć startów gry, ok. 10 min) jest wejściem tej epiki. Bez raportu zespół buduje port, ekrany, sesję i pamięć na sztucznych danych; od raportu zależą tylko czytnik magazynu, parser CSV i argument hosta.
- Spike odczytu działającej gry przez HTTPS (klucz w SChannel) idzie przed biletem sesji (AD-29).
- Open question: czy MediaStation ma czytać certyfikat i klucz klienta Moonlight (AD-29, decyzja Winstona `(auto)`)? Cofnięcie usuwa na Vibepollo „W grze” dla gry z innego urządzenia. Właściciel: autor. Termin: przed biletem tej drogi.
- Open question: kto da dowód dla Sunshine: drugi komputer przy akceptacji albo jedna z 3 osób z OKR-4? Bez dowodu dokumentacja mówi „sprawdzone tylko w testach”. Właściciel: autor. Termin: przed akceptacją tej epiki.
- DW-304, DW-305, DW-307, DW-308, DW-320, DW-385, DW-387, DW-389 i DW-391 należą do tej epiki.
- Cięcie, gdy epika musi zmaleć (UX): skok po literach, zapamiętana lista gier.
