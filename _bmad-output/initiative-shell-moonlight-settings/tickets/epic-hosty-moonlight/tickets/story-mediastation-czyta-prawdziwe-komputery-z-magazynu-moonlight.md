---
id: 10
type: story
title: "MediaStation czyta prawdziwe komputery z magazynu Moonlight"
parent: epic-hosty-moonlight
covers: [E03-REQ-19, E03-REQ-03, E03-REQ-05, E03-REQ-06]
okrs: [OKR-2]
invariants: [INV-4, INV-5, INV-8]
after: [8, 6, 12]
hitl: false
risk: high
refined: true
context:
  - _bmad-output/initiative-mediastation-mvp/architecture-mediastation/architecture-mediastation.md
tracker_id: "MED-214"
remote: "nimbalyst://MED-214"
tracker_status: in-progress
---

# MediaStation czyta prawdziwe komputery z magazynu Moonlight

## Description

Czytnik magazynu Moonlight (`IMoonlightStoreReader`) daje prawdziwe komputery. Format pochodzi z raportu sondy z UM760: `_bmad-output/initiative-shell-moonlight-settings/tickets/epic-hosty-moonlight/um760-moonlight-probe-report.json`.

## Requirements

- **E03-REQ-19 — Magazyn:** WHEN magazyn w `HKCU\Software\Moonlight Game Streaming Project\Moonlight` da się przeczytać, adapter shall podać nazwę (`hostname`), `uuid`, każdy niepusty adres z jego portem, znak pary i `srvcert` każdego komputera z tablicy `hosts`.
- **E03-REQ-19 — Typy wartości:** Adapter shall czytać licznik tablicy (`size`) jako `QWord` albo `DWord`, porty jako `DWord` i `srvcert` z opakowania `@ByteArray(...)`.
- **E03-REQ-19 — Gry z magazynu:** WHEN komputer ma tablicę `apps`, adapter shall podać z niej id, nazwę i ukrycie każdej gry.
- **E03-REQ-19 — Klucz klienta:** Adapter shall czytać `certificate` i `key` jako `String` i oddać je tylko w pamięci procesu.
- **E03-REQ-19 — Start produkcji:** MediaStation shall używać tego czytnika w produkcji w miejsce braku czytnika.
- **E03-REQ-19 — Nazwa produktu:** Rozpoznanie Moonlight shall uznawać za Moonlight plik z `ProductName` = `Moonlight`, a wersję z raportu, `6.2.0.0`, za aktualną (próg 6.2.0, AD-29).
- **E03-REQ-19 — Chwila zapisu:** MediaStation shall pokazać komputer dodany w oknie Moonlight po powrocie przez Home, gdy okno działa dalej; to stoi na założeniu z AD-29 „Stan, gdy widać komputery”, że Moonlight zapisuje komputer w magazynie przed zamknięciem okna.
- **E03-REQ-03 — Nieczytelny:** IF magazyn ma nieznany kształt, THEN adapter shall zgłosić nieczytelny magazyn i nie rzucić wyjątku.
- **E03-REQ-06 — Tylko odczyt:** Adapter shall otwierać magazyn tylko do odczytu.
- **E03-REQ-05 — Fixture:** Fixture magazynu shall mieć nazwy i typy wartości z raportu i sztuczne wartości zamiast nazw, adresów, uuid, certyfikatów i klucza.

## Invariants & Boundaries

- Binding invariants: `INV-4`, `INV-5`, `INV-8`
- Klucz klienta, adresy i nazwy komputerów nie trafiają do logu ani do fixture'ów w repo (`E03-REQ-05`).
- Must not change: pliki techniczne `apps.json`, `input.json`, `settings.json`; MediaStation niczego nie zapisuje w danych Moonlight.

## Verification

| Case / ID | Input / Condition | Expected Observable Output | Check Method |
| --- | --- | --- | --- |
| E03-REQ-19 | fixture w kształcie z raportu: `size` jako `QWord`, puste `manualaddress` i `ipv6address`, sześć gier | komputery z polami i grami; pusty adres pominięty | L1 |
| E03-REQ-19 | fixture z `certificate` i `key` | para klienta w pamięci; brak w logu i w plikach | L1 |
| E03-REQ-03 | brakujące i obce wartości | nieczytelny magazyn, bez wyjątku | L1 |
| E03-REQ-05 | przegląd fixture i logu | brak danych osobowych | test |
| E03-REQ-19 | użytkownik na UM760 dodaje komputer i naciska Home przy otwartym oknie | komputer na liście; inaczej wynik do Initiative Leada | próba użytkownika w akceptacji epiki |

Verify: Testy L1 czytnika na fixture z raportu, na magazynie nieczytelnym i pustym; test logu i fixture bez nazw, adresów i kluczy. Testy .NET bez `Desktop` przechodzą. Punkty żywe: `not-applicable`, powód `live checks off`. Best-effort na UM760: komputery autora na zakładce Game; log ma `moonlightGameSource` z `source: https` dla komputera z Vibepollo (sam wpis nie mówi, jaka była wartość); gra uruchomiona z UM760 i rozłączona daje chip „W grze”.

## References

- parent — _bmad-output/initiative-shell-moonlight-settings/tickets/epic-hosty-moonlight/epic-hosty-moonlight.md, sekcja Requirements
- architecture — _bmad-output/initiative-mediastation-mvp/architecture-mediastation/architecture-mediastation.md (AD-29 „Źródła”, „Nieczytelny magazyn”, „Pierwszy bilet”, „Stan, gdy widać komputery”)
- raport sondy — _bmad-output/initiative-shell-moonlight-settings/tickets/epic-hosty-moonlight/um760-moonlight-probe-report.json
- instrukcja sondy — _bmad-output/initiative-shell-moonlight-settings/tickets/epic-ustawienia-w-aplikacji/sonda-moonlight-um760.md

## Notes

- Gdy magazyn okaże się inny, zmienia się tylko adapter. Gdy nie da się go czytać wcale, potrzebna jest nowa decyzja w AD-29 (Winston).
- Bilet 3.3 jest zbudowany, więc ten bilet porównuje `certificate` i `key` z raportem (AD-29 „Kolejność”): raport ma obie nazwy jako `String` w korzeniu magazynu. Sprawdź, że czytnik daje je tak, jak oczekuje kod z 3.3.
- AD, które bilet buduje: dopisz `[zbudowane, ticket <ref>, <data> (auto)]` przy zbudowanym punkcie reguły.
- Założenie o chwili zapisu (AD-29 „Stan, gdy widać komputery”): raport nie mierzy chwili zapisu, bo sonda nie dodaje komputera. Raport potwierdza tylko miejsce i kształt magazynu.
- Próba użytkownika na UM760, w akceptacji epiki: w sekcji Moonlight wybierz „Dodaj komputer” i „Otwórz Moonlight”, dodaj komputer, naciśnij Home bez zamykania okna i sprawdź listę. Potem zamknij okno i sprawdź listę jeszcze raz. Gdy komputer pojawia się dopiero po zamknięciu, założenie jest fałszywe i AD-29 zmienia Winston.
- Reguły końca sesji ten bilet nie zmienia (próba z konkretną grą: `Notes` epiki, 2026-12-27).
- Raport (2026-12-27 (auto), Sofia, ran on ALDER): `serverinfo` z Vibepollo po HTTP ma pole `currentgameuuid`, a `currentgame` to 0 także w trakcie streamu. `PairStatus` po HTTP to 0, więc nie jest znakiem pary.
- Decision (2026-12-27 (auto), Sofia, ran on ALDER): arch-13 dodał sprawdzenie pola `currentgameuuid` i próbę chipa na UM760.
- Assumption: znak pary to niepusty `srvcert`, a `hostname` to nazwa pokazywana w Moonlight (także po zmianie nazwy, `customname`). Raport nie ma osobnego pola pary i nie mówi nic o nazwie po zmianie. Sprawdza to próba na UM760.
- Decision (2026-12-27 (auto), Sofia, ran on ALDER): bilet uszczegółowiony po raporcie sondy (typy wartości, gry z magazynu, klucz klienta, nazwa produktu).
