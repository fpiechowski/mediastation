---
id: 6
type: story
title: "Gra uruchomiona z ekranu komputera wraca na swoje miejsce i mówi, jak się skończyła"
parent: epic-hosty-moonlight
covers: [E03-REQ-13, E03-REQ-14, E03-REQ-15, E03-REQ-23]
okrs: [OKR-2]
invariants: [INV-4, INV-5, INV-8]
after: [3, 4, 5, '1.5']
hitl: false
risk: high
refined: true
context:
  - _bmad-output/initiative-mediastation-mvp/architecture-mediastation/architecture-mediastation.md
  - _bmad-output/initiative-shell-moonlight-settings/ux-shell-moonlight-settings/EXPERIENCE.md
  - _bmad-output/initiative-shell-moonlight-settings/ux-shell-moonlight-settings/DESIGN.md
tracker_id: "MED-210"
remote: "nimbalyst://MED-210"
tracker_status: backlog
---

# Gra uruchomiona z ekranu komputera wraca na swoje miejsce i mówi, jak się skończyła

## Description

To serce drogi z pilota do gry.

- **Sesja:** jeden stały wpis `moonlight-session` ze zmiennym celem.
- **Koniec:** czysta funkcja w Core ocenia kod wyjścia, okno strumienia i stan komputera.

## Requirements

- **E03-REQ-13 (OKR-2) — Start:** WHEN użytkownik naciśnie OK na grze i nic nie działa, MediaStation shall pokazać „Uruchamiam…” i uruchomić `stream` na pełnym ekranie.
- **E03-REQ-13 — Świeży stan:** WHEN użytkownik uruchamia grę, Orchestrator shall czekać na stan komputera najwyżej 2 s; IF komputer jest wyłączony albo bez pary, THEN shall nie uruchamiać klienta i pokazać komunikat.
- **E03-REQ-13 — Powrót do gry:** WHEN użytkownik wybierze grę, która już działa, albo „Wróć do gry”, MediaStation shall wrócić do niej bez dialogu.
- **E03-REQ-13 — Home:** WHEN użytkownik naciśnie Home w trakcie gry, MediaStation shall pokazać ekran główny z fokusem na kafelku, z którego gra ruszyła, i wyciszyć grę.
- **E03-REQ-14 — Wynik końca:** WHEN klient się skończy albo okno strumienia zniknie na 3 s, MediaStation shall wybrać `ended`, `disconnected`, `lost` albo `startFailed` według tabeli AD-30.
- **E03-REQ-14 — Miejsce powrotu:** WHEN sesja na pierwszym planie się skończy, MediaStation shall wrócić na ekran i pozycję, z których gra ruszyła.
- **E03-REQ-14 — Zerwanie i nieudany start:** IF wynik to `lost` albo `startFailed`, THEN pasek sesji shall pokazać komunikat i przycisk ponowienia.
- **E03-REQ-14 — Bez okna Qt:** WHEN sesja dostanie wynik, host shall zamknąć klienta, który jeszcze żyje.
- **E03-REQ-15 — Jeden klient:** WHEN użytkownik uruchamia cokolwiek z Moonlight, MediaStation shall najpierw zamknąć poprzedniego klienta bez `quit` i czekać na jego koniec.
- **E03-REQ-15 — Po restarcie (DW-308):** WHEN MediaStation startuje, a działa klient z linią `stream <uuid> <gra>`, MediaStation shall przejąć go jako sesję i nie uruchomić drugiego.
- **E03-REQ-15 — Obcy klient (DW-308):** IF działa klient bez znanej linii albo bez okna strumienia, THEN następny start shall go zamknąć.
- **E03-REQ-15 — Dawny wpis:** Wpis `apps.json` z `host` i `app` shall działać i kończyć grę przy zamknięciu jak dziś.
- **E03-REQ-23 — Języki i ostrość:** Nowe teksty shall pochodzić ze słowników `pl` i `en`, a pasek sesji shall być ostry przy skali 1, 1,5 i 3.
- **E03-REQ-14 — Otwórz Moonlight:** IF wynik to `startFailed`, THEN pasek shall mieć obok ponowienia „Otwórz Moonlight”.
- **E03-REQ-13 — Pasek sesji:** WHILE na komputerze działa gra, ekran komputera shall pokazywać pasek z fokusem na „Wróć do gry”.
- **E03-REQ-13 — Gra w tle:** WHILE gra z MediaStation jest w tle, kafelek komputera shall pokazywać „W tle · <gra>”.
- **E03-REQ-13 — Własna gra przy `unknown`:** WHILE MediaStation rozłączyła grę, którą sama uruchomiła, i stan to `unknown`, MediaStation shall pokazywać ją jako „W grze”.
- **E03-REQ-13 — Ukrycie komputera:** WHEN użytkownik potwierdzi w dialogu ukrycie komputera z grą w tle, MediaStation shall tylko ją rozłączyć.

## Invariants & Boundaries

- Binding invariants: `INV-4`, `INV-5`, `INV-8`
- Klucz klienta, adresy i nazwy komputerów nie trafiają do logu ani do fixture'ów w repo (`E03-REQ-05`).
- Must not change: pliki techniczne `apps.json`, `input.json`, `settings.json`; MediaStation niczego nie zapisuje w danych Moonlight.

## Verification

| Case / ID | Input / Condition | Expected Observable Output | Check Method |
| --- | --- | --- | --- |
| E03-REQ-14 | każdy wiersz tabeli AD-30 | nazwany wynik i skutek | test tabel |
| E03-REQ-13 | start, Home, powrót; komputer wyłączony | fokus i wyciszenie; brak procesu | Orchestrator |
| E03-REQ-15 | drugi start; adopcja; klient obcy | jeden klient | host z zastępczym exe |
| E03-REQ-14 | `lost` i `startFailed` | komunikat i przycisk | L3 |

Verify: Testy .NET bez `Desktop`, `npm test` i `npm run test:edge` przechodzą. Punkty żywe: `not-applicable`, powód `live checks off`. Best-effort na UM760: start, rozłączenie i koniec gry na Vibepollo; kody wyjścia klienta i czas 3 s.

## References

- parent — _bmad-output/initiative-shell-moonlight-settings/tickets/epic-hosty-moonlight/epic-hosty-moonlight.md, sekcja Requirements
- experience — _bmad-output/initiative-shell-moonlight-settings/ux-shell-moonlight-settings/EXPERIENCE.md#uruchomienie-powrót-i-koniec-gry
- experience — _bmad-output/initiative-shell-moonlight-settings/ux-shell-moonlight-settings/EXPERIENCE.md#nieznany-stan-gry
- design — _bmad-output/initiative-shell-moonlight-settings/ux-shell-moonlight-settings/DESIGN.md#components
- architecture — _bmad-output/initiative-mediastation-mvp/architecture-mediastation/architecture-mediastation.md (AD-30, AD-10, AD-15, AD-26)
- deferred work — _bmad-output/initiative-mediastation-mvp/deferred-work.md (DW-308)

## Notes

- Assumption: klient po rozłączeniu przez użytkownika kończy się kodem 0 (AD-30); sprawdza to raport sondy i odbiór.
- Argument hosta to uuid (założenie AD-29). Bilet 3.11 poprawia go po raporcie.
- Jedno sprawdzenie ponad kryteria (ryzyko high): test, że koniec sesji z `unknown` nigdy nie wysyła `quit`.
- Bilet jest duży. Gdy plan go nie zmieści, odcina adopcję (`E03-REQ-15 — Po restarcie`) do nowego biletu i zgłasza to Epic Leadowi.
- AD, które bilet buduje: dopisz `[zbudowane, ticket <ref>, <data> (auto)]` przy zbudowanym punkcie reguły.
