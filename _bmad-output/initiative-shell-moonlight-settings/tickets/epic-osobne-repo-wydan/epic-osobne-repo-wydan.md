---
type: epic
tracker_id: "MED-181"
remote: "nimbalyst://MED-181"
tracker_status: backlog
title: "Aktualizacje przychodzą z publicznego repo, a kod jest prywatny"
parent: initiative-shell-moonlight-settings
covers: [CAP-7]
okrs: [OKR-5]
invariants: [INV-5, INV-6, INV-7, INV-8, INV-9]
sources:
  - _bmad-output/initiative-shell-moonlight-settings/initiative-shell-moonlight-settings.md
  - _bmad-output/initiative-shell-moonlight-settings/scope-shell-moonlight-settings.md
companions:
  - _bmad-output/initiative-mediastation-mvp/architecture-mediastation/architecture-mediastation.md
after: []
refined: false
risk: high
---

# Aktualizacje przychodzą z publicznego repo, a kod jest prywatny

## Description

Przejście na dwa repo w krokach z AD-33: `release.yml` publikuje do obu, aplikacja pyta nowe repo, wydanie pomostowe N i wydanie N+1 dowodzą nowego źródła, a CI mieści się w puli minut prywatnego repo.

## Outcome

Instalacje dostają aktualizacje po zmianie widoczności repo z kodem.

## OKRs

| ID | Measure | Baseline | Passable | Good | Excellent | How Measured | Owning Stories |
| --- | --- | --- | --- | --- | --- | --- | --- |
| OKR-5 | Domownicy | Kafelki i logowanie do Netflixa działają | Po aktualizacji w domu autora kafelki i logowanie do Netflixa zostają bez zmian | nie określono | nie określono | Próba aktualizacji w domu autora | — (przed podziałem) |

## Invariants

- **INV-5 — Domownicy:** IF aplikacja się aktualizuje, THEN MediaStation shall zachować kafelki i logowanie do Netflixa bez zmian.
- **INV-6 — Aktualizacje po zmianie repo:** IF wydania przechodzą do nowego publicznego repo, THEN instalacje z wydaniem pomostowym albo nowszym, a także starsze instalacje zaktualizowane przed zmianą widoczności obecnego repo, shall nadal dostawać aktualizacje. Instalacja starsza niż wydanie pomostowe, która nie zaktualizuje się przed tą zmianą, potrzebuje instalatora.
- **INV-7 — Wartości techniczne:** MediaStation shall nadal czytać wartości techniczne edytowane ręcznie w plikach.
- **INV-8 — Reszta kontraktu MVP:** Każde dziecko tej inicjatywy shall spełniać linie Constraints specu MVP, których ta inicjatywa nie zmienia.
- **INV-9 — Kolejność rozdzielenia repo:** IF Winston nie opisał przejścia albo wydanie z nowego źródła nie działa na zainstalowanych aplikacjach, THEN obecne repo shall zostać publiczne.

## Done when

1. Aplikacja w domu autora zaktualizowała się do N+1 z nowego publicznego repo, a kafelki i logowanie zostały bez zmian (OKR-5, INV-5, INV-6).
2. Publiczne repo ma wydania, zgłoszenia i README, bez kodu i historii.
3. Dopiero potem użytkownik zmienił repo z kodem na prywatne (INV-9), a prerelease z prywatnego repo dotarł do instalacji testowej.
4. `ci.yml` w regułach dla prywatnego repo ma zielony bieg, a czas bramki na 2 rdzeniach jest zmierzony.
5. Stabilne wydanie kopiuje `docs/user/**` do publicznego repo, a test paczki pilnuje zamkniętej listy publikowanych plików (AD-33).

## Boundaries

- Non-goal: tworzenie repo, tokenu, tagów i zmiana widoczności przez sesję agenta; robi to użytkownik.
- Non-goal: open source, podpis kodu, winget i Microsoft Store.
- Touch point: treść dokumentacji dla użytkownika; owner: epic-dokumentacja-uzytkownika.
- Touch point: plik instalatora w wydaniu; owner: epic-instalator.

## References

- parent — _bmad-output/initiative-shell-moonlight-settings/initiative-shell-moonlight-settings.md, sekcje Capabilities i Invariants
- companion — _bmad-output/initiative-shell-moonlight-settings/scope-shell-moonlight-settings.md
- architecture — _bmad-output/initiative-mediastation-mvp/architecture-mediastation/architecture-mediastation.md (AD-33, AD-17, AD-20)

## Notes

- Jawne czekanie na użytkownika (AD-33): kroki 2 i 3 (publiczne repo, token, sekret i zmienna) przed krokiem 4; kroki 5, 6 i 7 (tag N, aktualizacja UM760, tag N+1) przed krokiem 8 i 9; kroki 9 i 10 (prywatne repo, prerelease próbny) przed końcem epiki. Bilety zespołu mają `hitl = false`; żadna sesja nie robi kroków użytkownika.
- Kroki 1 i 8 zespołu nie czekają na użytkownika. Epika nie ma `after`, więc może ruszyć wcześniej niż wskazuje kolejność.
- Open question: nazwa publicznego repo (propozycja `fpiechowski/mediastation-releases`)? Właściciel: autor. Termin: przed krokiem 2.
- Open question: CI ponad pulę minut: plan Free bez płatności (domyślnie, biegi stoją do końca miesiąca) albo płatnie? Właściciel: autor. Termin: przed krokiem 9.
- Przed krokiem 9 trzeba zmienić `update_source` modułów `fp-*`, który wskazuje repo z kodem (handoff Winstona, `process:`). Właściciel: Process Lead. Zrobione (2026-12-25 (auto), Sofia): commit `fee12c2d`, źródło to `file:.agents/skills`.
