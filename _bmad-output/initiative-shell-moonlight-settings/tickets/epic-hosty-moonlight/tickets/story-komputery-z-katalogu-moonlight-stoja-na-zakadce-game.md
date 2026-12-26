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
tracker_status: in-progress
---

# Komputery z katalogu Moonlight stoją na zakładce Game

## Description

Zakładka Game pokazuje komputery, które zna Moonlight. To pierwsza pełna droga: port, pamięć, stan komputera, rejestr, snapshot, Shell.

- **Dane:** sztuczny katalog. Adapter produkcyjny nie ma jeszcze czytnika magazynu, więc u domowników ekran się nie zmienia (INV-5).

## Requirements

- **E03-REQ-01 — Kafelek komputera:** WHEN katalog poda komputer, MediaStation shall pokazać na zakładce Game kafelek `host-<uuid>` z jego nazwą.
- **E03-REQ-01 — Kolejność i ukrycie:** MediaStation shall stawiać nowy komputer na końcu zakładki i pozwalać go ukryć i przestawić w sekcji Kafelki.
- **E03-REQ-01 — Usunięty komputer:** WHEN komputer zniknie z katalogu, MediaStation shall usunąć kafelek i zostawić jego wpis `tiles`.
- **E03-REQ-02 — Warunek odczytu:** WHILE ostatni `viewChanged` mówi o widoku z komputerami, żadna aplikacja nie ma stanu `Foreground` i ekran nie jest wygaszony, MediaStation shall pytać `serverinfo` po HTTP wszystkie komputery naraz co 20 s od początku poprzedniej rundy, z terminem HTTP 2 s.
- **E03-REQ-02 — Termin komputera:** MediaStation shall kończyć odczyt jednego komputera, HTTP i HTTPS razem, w 5 s i nie wysyłać drugiego zapytania do komputera, który ma zapytanie w toku.
- **E03-REQ-02 — Koniec odczytu:** WHEN aplikacja wejdzie na wierzch, ekran zgaśnie albo widok zmieni się na inny, MediaStation shall anulować timer rundy w tym samym kroku; zapytanie w toku kończy się w swoim terminie, a katalog zapisuje jego wynik.
- **E03-REQ-02 — Powrót do odczytu:** WHEN warunek zaczyna być spełniony, MediaStation shall zacząć rundę od razu, gdy od początku ostatniej minęło co najmniej 20 s albo rundy nie było, a wcześniej 20 s po początku ostatniej.
- **E03-REQ-02 — „Sprawdzam…”:** MediaStation shall pokazywać „Sprawdzam…” tylko w rundzie po przerwie co najmniej 20 s, w pierwszej rundzie, po odświeżeniu listy, dla nowego komputera i po „Sprawdź ponownie” z biletu 3.4, wtedy tylko dla tego jednego komputera; w trwającym cyklu i przy wcześniejszym powrocie shall zostawiać ostatni stan.
- **E03-REQ-02 — Wygaszenie:** App shall zgłaszać nowy Event `DisplayStateChanged{ on }` z `GUID_CONSOLE_DISPLAY_STATE`: 0 daje `false`, a 1 i 2 dają `true`; notyfikacja po rejestracji podaje stan i nie jest wybudzeniem, a bez notyfikacji ekran jest włączony.
- **E03-REQ-02 — Widok:** Shell shall wysyłać `viewChanged` po każdej zmianie widoku i raz po `ready`.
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
- **E03-REQ-01 — Kiedy czytać magazyn:** MediaStation shall czytać magazyn przy starcie i po każdym końcu Moonlight, także gdy żaden widok nie pokazuje komputerów; odczyt magazynu nie pyta sieci.
- **E03-REQ-02 — Nowy komputer:** WHEN magazyn poda nowy komputer, gdy warunek odczytu jest spełniony, MediaStation shall od razu zapytać tylko ten komputer.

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
| E03-REQ-02 | sztuczny czas; aplikacja na wierzchu; wygaszenie; powrót przed 20 s i po 20 s | rundy w 0, 20 i 40 s; brak rundy; ostatni stan, potem `checking` | Orchestrator |
| E03-REQ-02 | 60 s sztucznego czasu poza widokiem; trzy komputery bez odpowiedzi | zero zapytań; trzy stany „Wyłączony” po jednej rundzie | host na loopbacku |
| E03-REQ-02 | stany ekranu 0, 1, 2 i notyfikacja po rejestracji | `false`, `true`, `true`; brak wybudzenia | `PowerSignalRouterTests` |
| E03-REQ-02 | start Shella | jeden `viewChanged` po `ready` | test Shella |
| E03-REQ-01 | start MediaStation; koniec kafelka całej aplikacji poza widokiem z komputerami; nowy komputer przy widocznej zakładce | magazyn przeczytany, zero zapytań poza widokiem; jedno zapytanie do nowego | Orchestrator |

Verify: Testy .NET bez `Desktop`, `npm test` i `npm run test:edge` przechodzą. Punkty żywe: `not-applicable`, powód `live checks off`. Best-effort na UM760: nic przed biletem 3.10.

## References

- parent — _bmad-output/initiative-shell-moonlight-settings/tickets/epic-hosty-moonlight/epic-hosty-moonlight.md, sekcja Requirements
- experience — _bmad-output/initiative-shell-moonlight-settings/ux-shell-moonlight-settings/EXPERIENCE.md#zakładka-game
- experience — _bmad-output/initiative-shell-moonlight-settings/ux-shell-moonlight-settings/EXPERIENCE.md#stany-kafelka-komputera
- experience — _bmad-output/initiative-shell-moonlight-settings/ux-shell-moonlight-settings/EXPERIENCE.md#pozostałe-stany
- design — _bmad-output/initiative-shell-moonlight-settings/ux-shell-moonlight-settings/DESIGN.md#components
- architecture — _bmad-output/initiative-mediastation-mvp/architecture-mediastation/architecture-mediastation.md (AD-29, AD-29 „Stan, gdy widać komputery”, AD-14, AD-25 „Wpisy wewnętrzne”, AD-26 „Komunikaty”, AD-24, AD-5, AD-18)

## Notes

- Jedno sprawdzenie ponad kryteria (ryzyko high): test, że dom z dzisiejszym `apps.json` i bez czytnika ma snapshot taki sam jak przed biletem (INV-5).
- AD, które bilet buduje: dopisz `[zbudowane, ticket <ref>, <data> (auto)]` przy zbudowanym punkcie reguły.
- Decision (2026-12-25 (auto), Sofia): reguły odczytu z AD-29 „Stan, gdy widać komputery” zostają w tym bilecie, bo to jedna droga odczytu. Gdy plan jej nie zmieści, odcina `DisplayStateChanged` i koniec odczytu przy wygaszeniu do nowego biletu przed biletem 3.8 i zgłasza to Epic Leadowi.
