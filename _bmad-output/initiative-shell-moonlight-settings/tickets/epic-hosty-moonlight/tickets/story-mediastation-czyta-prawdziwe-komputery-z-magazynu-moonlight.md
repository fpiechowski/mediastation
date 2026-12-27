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
refined: false
context:
  - _bmad-output/initiative-mediastation-mvp/architecture-mediastation/architecture-mediastation.md
tracker_id: "MED-214"
remote: "nimbalyst://MED-214"
tracker_status: backlog
---

# MediaStation czyta prawdziwe komputery z magazynu Moonlight

## Description

**Ten bilet czeka na raport `tools/probe-moonlight.ps1` z UM760.** Do tego czasu nikt nie zgaduje formatu.

## Requirements

- **E03-REQ-19 — Magazyn:** WHEN magazyn da się przeczytać, adapter shall podać nazwę, uuid, adresy, port, znak pary i `srvcert` każdego komputera.
- **E03-REQ-19 — Nazwa produktu:** Rozpoznanie Moonlight shall używać pola i wartości zasobu wersji z raportu.
- **E03-REQ-19 — Chwila zapisu:** MediaStation shall pokazać komputer dodany w oknie Moonlight po powrocie przez Home, gdy okno działa dalej; to stoi na założeniu z AD-29 „Stan, gdy widać komputery”, że Moonlight zapisuje komputer w magazynie przed zamknięciem okna.
- **E03-REQ-03 — Nieczytelny:** IF magazyn ma nieznany kształt, THEN adapter shall zgłosić nieczytelny magazyn i nie rzucić wyjątku.
- **E03-REQ-06 — Tylko odczyt:** Adapter shall otwierać magazyn tylko do odczytu.
- **E03-REQ-05 — Fixture:** Fixture z raportu shall mieć znaczniki zamiast nazw, adresów, uuid i certyfikatów.

## Invariants & Boundaries

- Binding invariants: `INV-4`, `INV-5`, `INV-8`
- Klucz klienta, adresy i nazwy komputerów nie trafiają do logu ani do fixture'ów w repo (`E03-REQ-05`).
- Must not change: pliki techniczne `apps.json`, `input.json`, `settings.json`; MediaStation niczego nie zapisuje w danych Moonlight.

## Verification

| Case / ID | Input / Condition | Expected Observable Output | Check Method |
| --- | --- | --- | --- |
| E03-REQ-19 | fixture z raportu | komputery z polami | L1 |
| E03-REQ-03 | brakujące i obce wartości | nieczytelny magazyn, bez wyjątku | L1 |
| E03-REQ-05 | przegląd fixture i logu | brak danych osobowych | test |
| E03-REQ-19 | raport sondy: miejsce i kształt magazynu | Notes mówią, czy założenie o chwili zapisu ma dowód | przegląd raportu |
| E03-REQ-19 | użytkownik na UM760 dodaje komputer i naciska Home przy otwartym oknie | komputer na liście; inaczej wynik do Initiative Leada | próba użytkownika w akceptacji epiki |

Verify: Testy .NET bez `Desktop` przechodzą. Punkty żywe: `not-applicable`, powód `live checks off`. Best-effort na UM760: komputery autora na zakładce Game. Gdy bilet 3.3 jest już zbudowany, best-effort na UM760: log ma `moonlightGameSource` z `source: https` dla komputera z Vibepollo. Best-effort na UM760: gra uruchomiona z UM760 i rozłączona daje chip „W grze”. Sam wpis `source: https` nie mówi, jaka była wartość.

## References

- parent — _bmad-output/initiative-shell-moonlight-settings/tickets/epic-hosty-moonlight/epic-hosty-moonlight.md, sekcja Requirements
- architecture — _bmad-output/initiative-mediastation-mvp/architecture-mediastation/architecture-mediastation.md (AD-29 „Źródła”, „Nieczytelny magazyn”, „Pierwszy bilet”, „Stan, gdy widać komputery”)
- instrukcja sondy — _bmad-output/initiative-shell-moonlight-settings/tickets/epic-ustawienia-w-aplikacji/sonda-moonlight-um760.md

## Notes

- Gdy magazyn okaże się inny, zmienia się tylko adapter. Gdy nie da się go czytać wcale, potrzebna jest nowa decyzja w AD-29 (Winston).
- Gdy bilet 3.3 jest już zbudowany: porównaj nazwy i typy `certificate` i `key` z raportem i popraw odczyt. Gdy go jeszcze nie ma, zrobi to 3.3. Sprawdź też, że magazyn leży w `HKCU` (założenie z AD-29 „Gdzie leży klucz”). Fixture nie ma wartości `key`.
- AD, które bilet buduje: dopisz `[zbudowane, ticket <ref>, <data> (auto)]` przy zbudowanym punkcie reguły.
- Założenie o chwili zapisu (AD-29 „Stan, gdy widać komputery”). W raporcie sondy szukaj: gdzie leży magazyn i jak wygląda wpis sparowanego komputera. Raport nie mierzy chwili zapisu, bo sonda nie dodaje komputera, więc sam nie potwierdza założenia.
- Próba użytkownika na UM760, w akceptacji epiki: w sekcji Moonlight wybierz „Dodaj komputer” i „Otwórz Moonlight”, dodaj komputer, naciśnij Home bez zamykania okna i sprawdź listę. Potem zamknij okno i sprawdź listę jeszcze raz. Gdy komputer pojawia się dopiero po zamknięciu, założenie jest fałszywe i AD-29 zmienia Winston.
- Fakt (2026-12-26, UM760, host Vibepollo, relacja użytkownika): przy aplikacji Steam Big Picture zamknięcie aplikacji na hoście (krok 3 sondy) NIE zakończyło streamu. To jedna obserwacja, dla aplikacji-launchera. Użytkownik doda na hoście konkretną grę, sprawdzi to samo i ponowi sondę. Sonda nie jest jeszcze zrobiona; bilety 3.10 i 3.11 czekają dalej.
- Reguły końca sesji ten bilet nie zmienia. Wynik próby z konkretną grą ocenia bilet 3.11 (AD-30, „Co zmieniłoby regułę”).
- Sprawdź w raporcie sondy, czy odpowiedź `serverinfo` z Vibepollo ma pole `currentgameuuid` (AD-29 „Cudza gra na Vibepollo”). Gdy go nie ma, zero po HTTPS dałoby fałszywe `none`: zgłoś to Epic Leadowi, a regułę zmieni Winston.
- Decision (2026-12-27 (auto), Sofia, ran on ALDER): arch-13 dodał sprawdzenie pola `currentgameuuid` i próbę chipa na UM760.
