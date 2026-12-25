---
id: 3
type: story
title: "MediaStation czyta przez HTTPS, która gra działa na komputerze"
parent: epic-hosty-moonlight
covers: [E03-REQ-12, E03-REQ-05, E03-REQ-21]
okrs: [OKR-2]
invariants: [INV-4, INV-8]
after: [1, 2]
hitl: false
risk: high
refined: true
context:
  - _bmad-output/initiative-mediastation-mvp/architecture-mediastation/architecture-mediastation.md
  - _bmad-output/initiative-shell-moonlight-settings/ux-shell-moonlight-settings/EXPERIENCE.md
  - _bmad-output/initiative-shell-moonlight-settings/ux-shell-moonlight-settings/DESIGN.md
tracker_id: "MED-208"
remote: "nimbalyst://MED-208"
tracker_status: backlog
---

# MediaStation czyta przez HTTPS, która gra działa na komputerze

## Description

Vibepollo po HTTP zawsze mówi, że nic nie działa. Prawdę daje tylko HTTPS sparowanemu klientowi.

- **Zakres:** odczyt `certificate` i `key` klienta, połączenie, pierwszeństwo HTTPS przed wartością z HTTP. Wartości `game`, `none`, `unknown` i chip są z biletu 3.2.
- **Decyzja właściciela:** użytkownik może cofnąć czytanie klucza. Wtedy ten bilet odpada, a reszta działa z `unknown`.

## Requirements

- **E03-REQ-12 — Odczyt:** WHEN komputer jest włączony i sparowany, MediaStation shall czytać działającą grę z `GET https://<adres>:47984/serverinfo` z certyfikatem klienta Moonlight.
- **E03-REQ-12 — Certyfikat serwera:** IF certyfikat serwera różni się od `srvcert` komputera, THEN MediaStation shall zerwać połączenie i nie użyć odpowiedzi.
- **E03-REQ-12 — Zapas:** IF odczyt przez HTTPS się nie uda, THEN MediaStation shall użyć `currentgame` z HTTP, a gdy ono nie rozstrzyga, wartości `unknown`.
- **E03-REQ-12 — Termin:** Odczyt przez HTTPS shall mieścić się razem z odczytem HTTP w terminie 5 s na komputer; IF HTTPS nie zdąży, THEN MediaStation shall przerwać go i użyć zapasu.
- **E03-REQ-05 — Klucz:** MediaStation shall trzymać klucz tylko na czas połączenia i nie zapisywać go w logu ani w swoich plikach.
- **E03-REQ-05 — Tylko serverinfo:** MediaStation shall nie używać klucza do `launch`, `resume`, `cancel` ani parowania.

## Invariants & Boundaries

- Binding invariants: `INV-4`, `INV-8`
- Klucz klienta, adresy i nazwy komputerów nie trafiają do logu ani do fixture'ów w repo (`E03-REQ-05`).
- Must not change: pliki techniczne `apps.json`, `input.json`, `settings.json`; MediaStation niczego nie zapisuje w danych Moonlight.

## Verification

| Case / ID | Input / Condition | Expected Observable Output | Check Method |
| --- | --- | --- | --- |
| E03-REQ-12 | Vibepollo: HTTP 0, HTTPS gra 7 | `game(7)` i chip | host na loopbacku |
| E03-REQ-12 | zły certyfikat; brak klucza; HTTP 0 po raz pierwszy | `unknown` | host na loopbacku |
| E03-REQ-05 | udany i nieudany odczyt | brak klucza w logu i w plikach | test logu i folderu |
| E03-REQ-12 | HTTPS nie odpowiada, HTTP odpowiada wolno; sztuczny czas | wynik z zapasu najpóźniej po 5 s od początku odczytu | host na loopbacku |

Verify: Testy .NET bez `Desktop` przechodzą na obu zestawach fixture'ów. Punkty żywe: `not-applicable`, powód `live checks off`. Best-effort na UM760: gra uruchomiona z innego urządzenia na Vibepollo daje chip „W grze” (po biletach 3.10).

## References

- parent — _bmad-output/initiative-shell-moonlight-settings/tickets/epic-hosty-moonlight/epic-hosty-moonlight.md, sekcja Requirements
- experience — _bmad-output/initiative-shell-moonlight-settings/ux-shell-moonlight-settings/EXPERIENCE.md#nieznany-stan-gry
- architecture — _bmad-output/initiative-mediastation-mvp/architecture-mediastation/architecture-mediastation.md (AD-29 „Stan, gdy widać komputery”, AD-29 „Działająca gra” i „Odczyt przez HTTPS”, AD-18)
- spike — bilet 3.1, sekcja Notes

## Notes

- Assumption: nazwy `certificate` i `key` w magazynie Moonlight pochodzą ze źródeł klienta, nie z raportu. Testy używają sztucznej pary kluczy. Bilet 3.10 porównuje nazwy i typy z raportem sondy.
- Open question: czy MediaStation ma czytać certyfikat i klucz klienta Moonlight (AD-29)? Właściciel: autor. Obowiązuje decyzja (auto) Winstona. Cofnięcie: porzuć ten bilet, usuń `3` z `after` biletu 3.6, a zmianę AD-29 zrobi Winston.
- Jedno sprawdzenie ponad kryteria (ryzyko high): sprzątanie magazynu kluczy Windows po zabitym procesie, gdy spike pokaże, że SChannel go używa.
- AD, które bilet buduje: dopisz `[zbudowane, ticket <ref>, <data> (auto)]` przy zbudowanym punkcie reguły.
