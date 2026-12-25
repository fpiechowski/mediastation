---
id: 2
type: story
title: "Komputery z katalogu Moonlight stoją na zakładce Game"
parent: epic-hosty-moonlight
covers: [E03-REQ-01, E03-REQ-02, E03-REQ-03, E03-REQ-04, E03-REQ-05, E03-REQ-06, E03-REQ-12, E03-REQ-21, E03-REQ-23]
okrs: [OKR-2]
invariants: [INV-1, INV-4, INV-5, INV-8]
after: ['1.1', '1.4', '1.5', '1.6', '1.7', '2.2', '2.5']
hitl: false
risk: high
refined: true
context:
  - _bmad-output/initiative-mediastation-mvp/architecture-mediastation/architecture-mediastation.md
  - _bmad-output/initiative-shell-moonlight-settings/ux-shell-moonlight-settings/EXPERIENCE.md
  - _bmad-output/initiative-shell-moonlight-settings/ux-shell-moonlight-settings/DESIGN.md
tracker_id: "MED-206"
remote: "nimbalyst://MED-206"
tracker_status: backlog
---

# Komputery z katalogu Moonlight stoją na zakładce Game

## Description

Zakładka Game pokazuje komputery, które zna Moonlight. To pierwsza pełna droga: port, pamięć, stan komputera, rejestr, snapshot, Shell.

- **Dane:** sztuczny katalog. Adapter produkcyjny nie ma jeszcze czytnika magazynu, więc u domowników ekran się nie zmienia (INV-5).

## Requirements

- **E03-REQ-01 — Kafelek komputera:** WHEN katalog poda komputer, MediaStation shall pokazać na zakładce Game kafelek `host-<uuid>` z jego nazwą.
- **E03-REQ-01 — Kolejność i ukrycie:** MediaStation shall stawiać nowy komputer na końcu zakładki i pozwalać go ukryć i przestawić w sekcji Kafelki.
- **E03-REQ-01 — Usunięty komputer:** WHEN komputer zniknie z katalogu, MediaStation shall usunąć kafelek i zostawić jego wpis `tiles`.
- **E03-REQ-02 — Stan:** WHILE zakładka Game jest widoczna, MediaStation shall pytać `serverinfo` po HTTP co 20 s z terminem 2 s.
- **E03-REQ-02 — Stany na kafelku:** Kafelek komputera shall pokazywać „Sprawdzam…”, „Włączony”, „Wyłączony” albo „Niesparowany” według EXPERIENCE.
- **E03-REQ-02 — Spokój w sieci:** WHILE żaden widok nie pokazuje komputerów, MediaStation shall nie wysyłać zapytań do komputerów.
- **E03-REQ-03 — Nieczytelna lista (INV-4):** IF czytnik zgłosi nieczytelny magazyn, THEN MediaStation shall zostawić zapamiętane komputery, pokazać kafelek całej aplikacji Moonlight także po ukryciu i zapisać `warn moonlightStoreUnreadable`.
- **E03-REQ-03 — Jeden wpis aplikacji:** Rejestr shall mieć dokładnie jeden wpis całej aplikacji Moonlight, a `moonlight-app` z istniejącym `apps.json` shall być domyślnie ukryty.
- **E03-REQ-04 — Pamięć:** MediaStation shall zapisywać ostatni dobry odczyt atomowo w `data\moonlight-catalog.json` i pokazywać go od razu po starcie.
- **E03-REQ-05 — Log:** MediaStation shall nie zapisywać w logu adresu, nazwy komputera ani klucza.
- **E03-REQ-06 — Tylko odczyt:** `IMoonlightCatalog` shall nie mieć operacji zapisu ani parowania.
- **E03-REQ-12 — HTTP:** MediaStation shall czytać działającą grę z `currentgame` po HTTP jako `game`, `none` albo `unknown`.
- **E03-REQ-12 — Zero po HTTP:** MediaStation shall czytać zero po HTTP jako `none` tylko na komputerze, który już kiedyś podał po HTTP wartość różną od 0.
- **E03-REQ-12 — Chip:** WHEN działająca gra to `game`, kafelek komputera shall pokazywać chip „W grze” i linię „Działa: <gra>”.
- **E03-REQ-21 — Dwa zestawy:** Każdy test katalogu shall biec na fixture'ach Vibepollo i Sunshine z przypiętych commitów ich źródeł.
- **E03-REQ-23 — Języki i ostrość:** Nowe teksty shall pochodzić ze słowników `pl` i `en`, a kafelki shall być ostre przy skali 1, 1,5 i 3.
- **E03-REQ-03 — Pusta i nieczytelna:** IF lista jest nieczytelna i nie ma zapamiętanych komputerów, THEN zakładka Game shall pokazać „Nie widzę listy komputerów. Wybierz grę w Moonlight.”
- **E03-REQ-01 — Strona kafelka komputera:** Strona kafelka komputera shall nie mieć wiersza „Nazwa”.

## Invariants & Boundaries

- Binding invariants: `INV-1`, `INV-4`, `INV-5`, `INV-8`
- Klucz klienta, adresy i nazwy komputerów nie trafiają do logu ani do fixture'ów w repo (`E03-REQ-05`).
- Must not change: pliki techniczne `apps.json`, `input.json`, `settings.json`; MediaStation niczego nie zapisuje w danych Moonlight.

## Verification

| Case / ID | Input / Condition | Expected Observable Output | Check Method |
| --- | --- | --- | --- |
| E03-REQ-01 | katalog: dwa komputery, potem jeden | dwa kafelki, potem jeden; wpis `tiles` zostaje | Core, Orchestrator |
| E03-REQ-02 | odpowiedź, brak odpowiedzi, brak pary; zakładka niewidoczna | trzy stany; zero zapytań | host na loopbacku, sztuczny czas |
| E03-REQ-03 | nieczytelny magazyn, kafelek aplikacji ukryty | komputery zostają, kafelek widoczny, wpis w logu | Orchestrator |
| E03-REQ-05 | przebieg z nazwą i adresem testowym | brak obu w logu | test logu |

Verify: Testy .NET bez `Desktop`, `npm test` i `npm run test:edge` przechodzą. Punkty żywe: `not-applicable`, powód `live checks off`. Best-effort na UM760: nic przed biletem 3.10.

## References

- parent — _bmad-output/initiative-shell-moonlight-settings/tickets/epic-hosty-moonlight/epic-hosty-moonlight.md, sekcja Requirements
- experience — _bmad-output/initiative-shell-moonlight-settings/ux-shell-moonlight-settings/EXPERIENCE.md#zakładka-game
- experience — _bmad-output/initiative-shell-moonlight-settings/ux-shell-moonlight-settings/EXPERIENCE.md#stany-kafelka-komputera
- experience — _bmad-output/initiative-shell-moonlight-settings/ux-shell-moonlight-settings/EXPERIENCE.md#pozostałe-stany
- design — _bmad-output/initiative-shell-moonlight-settings/ux-shell-moonlight-settings/DESIGN.md#components
- architecture — _bmad-output/initiative-mediastation-mvp/architecture-mediastation/architecture-mediastation.md (AD-29, AD-25 „Wpisy wewnętrzne”, AD-26 „Komunikaty”, AD-24, AD-5, AD-18)

## Notes

- Jedno sprawdzenie ponad kryteria (ryzyko high): test, że dom z dzisiejszym `apps.json` i bez czytnika ma snapshot taki sam jak przed biletem (INV-5).
- AD, które bilet buduje: dopisz `[zbudowane, ticket <ref>, <data> (auto)]` przy zbudowanym punkcie reguły.
