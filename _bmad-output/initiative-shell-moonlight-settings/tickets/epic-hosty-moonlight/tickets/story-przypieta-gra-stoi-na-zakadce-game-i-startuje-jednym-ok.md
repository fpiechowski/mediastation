---
id: 9
type: story
title: "Przypięta gra stoi na zakładce Game i startuje jednym OK"
parent: epic-hosty-moonlight
covers: [E03-REQ-17, E03-REQ-18, E03-REQ-23]
okrs: [OKR-1, OKR-2]
invariants: [INV-1, INV-5]
after: [7, 8, '1.5', '1.6', '1.7', '2.2', '2.9']
hitl: false
risk: medium
refined: true
context:
  - _bmad-output/initiative-mediastation-mvp/architecture-mediastation/architecture-mediastation.md
  - _bmad-output/initiative-shell-moonlight-settings/ux-shell-moonlight-settings/EXPERIENCE.md
  - _bmad-output/initiative-shell-moonlight-settings/ux-shell-moonlight-settings/DESIGN.md
tracker_id: "MED-213"
remote: "nimbalyst://MED-213"
tracker_status: backlog
---

# Przypięta gra stoi na zakładce Game i startuje jednym OK

## Description

Ulubiona gra jest o jedno OK od ekranu głównego.

- **Przypinanie:** przytrzymane OK na okładce albo „Dodaj kafelek” i „Gra z Moonlight”.

## Requirements

- **E03-REQ-17 — Przypięcie z okładki:** WHEN użytkownik przytrzyma OK na okładce i wybierze „Przypnij do zakładki Game”, MediaStation shall dodać kafelek `game-<8 hex>` na końcu zakładki.
- **E03-REQ-17 — Przypięcie z ustawień:** WHEN użytkownik wybierze w „Dodaj kafelek” grę z Moonlight, MediaStation shall przypiąć ją tak samo.
- **E03-REQ-17 — Bez Moonlight:** IF brakuje Moonlight albo komputerów, THEN wiersz „Gra z Moonlight” shall być nieaktywny i podawać powód.
- **E03-REQ-17 — Odpięcie:** WHEN użytkownik wybierze „Odepnij”, MediaStation shall usunąć kafelek od razu i nie kończyć gry.
- **E03-REQ-18 — Start:** WHEN użytkownik naciśnie OK na przypiętej grze w stanie „Nie działa”, MediaStation shall uruchomić ją od razu.
- **E03-REQ-18 — Stany i menu:** Kafelek shall mieć OK i menu według tabeli przypiętej gry z EXPERIENCE dla każdego stanu.
- **E03-REQ-18 — Zniknął komputer:** IF komputera gry nie ma już w katalogu, THEN kafelek shall mieć „Niedostępne” z linią „Nie ma tego komputera w Moonlight”.
- **E03-REQ-23 — Języki i ostrość:** Nowe teksty shall pochodzić ze słowników `pl` i `en`, a kafelek shall być ostry przy skali 1, 1,5 i 3.
- **E03-REQ-17 — Odpięcie w tle:** WHEN użytkownik odepnie grę, która jest w tle, MediaStation shall ją rozłączyć bez `quit`.
- **E03-REQ-17 — Strona kafelka:** Przypięta gra shall mieć stronę kafelka z nazwą, widocznością, kolejnością i „Odepnij”.
- **E03-REQ-17 — Ukrycie:** WHEN użytkownik potwierdzi ukrycie przypiętej gry w tle, MediaStation shall tylko ją rozłączyć.
- **E03-REQ-18 — Klik poza menu:** WHEN użytkownik kliknie poza menu gry, Shell shall je zamknąć.
- **E03-REQ-18 — Moonlight zniknął:** IF Moonlight był i zniknął, THEN kafelek shall mieć „Niedostępne” z powodem `moonlightMissing`.
- **E03-REQ-18 — Okładka kafelka:** Snapshot shall nieść okładkę przypiętej gry w `icon` jako `ImageRef` z hostem `images`, a bez pliku `null` i Shell shall pokazać tytuł na gradiencie.
- **E03-REQ-18 — Bez gry na komputerze:** WHILE przypięta gra jest w tle i ma `gameEnded`, menu shall mieć „Rozłącz” i „Odepnij” bez „Zakończ grę”, a OK shall uruchomić grę od nowa (AD-30).

## Invariants & Boundaries

- Binding invariants: `INV-1`, `INV-5`
- Klucz klienta, adresy i nazwy komputerów nie trafiają do logu ani do fixture'ów w repo (`E03-REQ-05`).
- Must not change: pliki techniczne `apps.json`, `input.json`, `settings.json`; MediaStation niczego nie zapisuje w danych Moonlight.

## Verification

| Case / ID | Input / Condition | Expected Observable Output | Check Method |
| --- | --- | --- | --- |
| E03-REQ-17 | przypięcie, restart, odpięcie | kafelek zostaje po restarcie, potem znika | reducer, Orchestrator |
| E03-REQ-18 | każdy stan z tabeli | właściwe OK i menu | Orchestrator, reducer |
| E03-REQ-18 | menu przytrzymanym OK i myszą | menu i zamknięcie | L3 |
| E03-REQ-18 | przypięta gra z okładką i bez pliku | host `images`; tytuł na gradiencie | `ShellSnapshotContractTests`, L3 |

Verify: Testy .NET bez `Desktop`, `npm test` i `npm run test:edge` przechodzą. Punkty żywe: `not-applicable`, powód `live checks off`. Best-effort na UM760: Done when 3 epiki.

## References

- parent — _bmad-output/initiative-shell-moonlight-settings/tickets/epic-hosty-moonlight/epic-hosty-moonlight.md, sekcja Requirements
- experience — _bmad-output/initiative-shell-moonlight-settings/ux-shell-moonlight-settings/EXPERIENCE.md#zakładka-game
- experience — _bmad-output/initiative-shell-moonlight-settings/ux-shell-moonlight-settings/EXPERIENCE.md#dodawanie-kafelka
- design — _bmad-output/initiative-shell-moonlight-settings/ux-shell-moonlight-settings/DESIGN.md#components
- architecture — _bmad-output/initiative-mediastation-mvp/architecture-mediastation/architecture-mediastation.md (AD-24 `pinnedGames`, AD-26 `pinGame`, AD-29, AD-30)

## Notes

- Log ma tylko `appId` kafelka `game-…`, bez tytułu gry i nazwy komputera.
- Kształt obrazka ma AD-26 „Host obrazka”. Odpięcie nie usuwa pliku okładki (AD-26, „Bez sprzątania data\images”).
- AD, które bilet buduje: dopisz `[zbudowane, ticket <ref>, <data> (auto)]` przy zbudowanym punkcie reguły.
