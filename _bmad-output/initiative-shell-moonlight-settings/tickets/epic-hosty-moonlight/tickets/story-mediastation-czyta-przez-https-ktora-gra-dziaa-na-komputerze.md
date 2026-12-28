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
tracker_status: done
---

# MediaStation czyta przez HTTPS, która gra działa na komputerze

## Description

Vibepollo po HTTP zawsze mówi, że nic nie działa. Prawdę daje tylko HTTPS sparowanemu klientowi.

- **Zakres:** odczyt `certificate` i `key` klienta, połączenie, pierwszeństwo HTTPS przed wartością z HTTP. Wartości `game`, `none`, `unknown` i chip są z biletu 3.2. Ten bilet dodaje `noneOwn` (AD-29 „Cudza gra na Vibepollo”).
- **Decyzja właściciela:** użytkownik zgodził się na czytanie klucza (2026-12-26, `Notes`). Gdy cofnie zgodę, ten bilet odpada albo jego odczyt klucza znika według AD-29 „Odmowa użytkownika”, a reszta działa z `unknown`.

## Requirements

- **E03-REQ-12 — Odczyt:** WHEN komputer jest włączony i sparowany, MediaStation shall czytać działającą grę z `GET https://<adres>:47984/serverinfo` z certyfikatem klienta Moonlight.
- **E03-REQ-12 — Certyfikat serwera:** IF certyfikat serwera różni się od `srvcert` komputera, THEN MediaStation shall zerwać połączenie i nie użyć odpowiedzi.
- **E03-REQ-12 — Zapas:** IF odczyt przez HTTPS się nie uda, THEN MediaStation shall użyć `currentgame` z HTTP, a gdy ono nie rozstrzyga, wartości `unknown`.
- **E03-REQ-12 — Termin:** Odczyt przez HTTPS shall mieścić się razem z odczytem HTTP w terminie 5 s na komputer; IF HTTPS nie zdąży, THEN MediaStation shall przerwać go i użyć zapasu.
- **E03-REQ-05 — Kontener klucza:** MediaStation shall trzymać klucz klienta w jednym kontenerze CNG `MediaStation.MoonlightClient` z wyłączonym eksportem i usuwać kontener po końcu ostatniego połączenia, także po błędzie, terminie i anulowaniu.
- **E03-REQ-05 — Klucz poza logiem i danymi:** MediaStation shall nie zapisywać klucza w logu ani w data root.
- **E03-REQ-05 — Sprzątanie przy starcie:** WHEN MediaStation startuje, MediaStation shall usunąć kontener po jego nazwie przed pierwszym połączeniem i nie przeglądać innych kluczy użytkownika.
- **E03-REQ-05 — Błąd sprzątania:** IF kontenera nie da się usunąć, THEN MediaStation shall zostawić wynik odczytu i start bez zmian, zapisać `warn moonlightKeySweepFailed` i spróbować przy następnym sprzątaniu.
- **E03-REQ-12 — Droga w logu:** WHEN pierwszy odczyt gry ze sparowanego komputera od startu się skończy albo zmieni się droga lub powód, MediaStation shall zapisać `info moonlightGameSource{ appId, source, reason }` bez nazwy i adresu komputera.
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
| E03-REQ-05 | udany odczyt i każdy `reason` z AD-29 | kontenera nie ma po odczycie | host na loopbacku |
| E03-REQ-05 | dwa odczyty naraz | koniec pierwszego nie psuje drugiego; kontener znika po drugim | host na loopbacku |
| E03-REQ-05 | proces zabity w trakcie połączenia, potem start | kontener znika przy starcie, a sąsiedni zostaje | test z procesem potomnym |
| E03-REQ-05 | Windows nie pozwala usunąć kontenera | wynik bez zmian, `moonlightKeySweepFailed`, następne sprzątanie usuwa kontener | test App |
| E03-REQ-12 | HTTPS działa, potem nie działa, potem trzy takie same rundy | dwa wpisy `moonlightGameSource`: `https`, potem `http` z `reason` | test logu |

Verify: Testy .NET bez `Desktop` przechodzą na obu zestawach fixture'ów. Punkty żywe: `not-applicable`, powód `live checks off`. Best-effort na UM760: gra uruchomiona z UM760 i rozłączona daje na Vibepollo chip „W grze”, a po końcu gry chip znika; gra z innego urządzenia chipa nie daje (po biletach 3.10). Kontener klucza znika po każdym odczycie i przy starcie po awarii, a log mówi, czy wartość przyszła z HTTPS.

## References

- parent — _bmad-output/initiative-shell-moonlight-settings/tickets/epic-hosty-moonlight/epic-hosty-moonlight.md, sekcja Requirements
- experience — _bmad-output/initiative-shell-moonlight-settings/ux-shell-moonlight-settings/EXPERIENCE.md#nieznany-stan-gry
- architecture — _bmad-output/initiative-mediastation-mvp/architecture-mediastation/architecture-mediastation.md (AD-29 „Stan, gdy widać komputery”, AD-29 „Działająca gra” i „Odczyt przez HTTPS”, AD-18)
- spike — bilet 3.1, sekcja Notes

## Notes

- Assumption: nazwy `certificate` i `key` w magazynie Moonlight pochodzą ze źródeł klienta, nie z raportu. Testy używają sztucznej pary kluczy. Kto porównuje je z raportem sondy, mówi linia „Kolejność” niżej.
- Decision (2026-12-26, użytkownik, przekazana przez Program Leada i Initiative Leada): TAK, MediaStation może czytać certyfikat i klucz klienta Moonlight i używać ich tylko do pytania o działającą grę (AD-29). Użytkownik wie, że klucz nie trafia do danych ani logów MediaStation, na czas połączenia stoi w nazwanym kontenerze CNG na jego koncie, a po awarii zostaje tam do następnego startu. Klucz nie uruchamia ani nie kończy gier. Szersze użycie wymaga nowej zgody. Zamyka to pytanie o klucz; ten bilet może ruszyć.
- Decision (2026-12-27, użytkownik, przekazana przez Program Leada 3af06777): TAK, zgoda na czytanie klucza zostaje po poprawionym opisie (`eaa15df5`). Użytkownik wie, że Vibepollo po HTTPS pokazuje tylko grę uruchomioną z tego urządzenia, i że Vibepollo może zamknąć cudzą grę bez pytania, gdy jego ochrona jest wyłączona. Zakres zgody się nie zmienia, a bilet 3.3 zostaje (AD-29 „Potwierdzenie zgody”).
- Kolejność (AD-29 „Kolejność”): bilet 3.6 nie czeka na ten bilet. Gdy bilet 3.10 jest już zbudowany, ten bilet porównuje nazwy i typy `certificate` i `key` z raportem sondy. Gdy `--unregister` jest już zbudowany, ten bilet dodaje do niego sprzątanie kontenera i test.
- Reguły kontenera, logu i testów: AD-29 „Reguły dla biletu 3.3” i „Testy biletu 3.3”. Budowa klucza, ustawienia połączenia i ocena odpowiedzi: Notes biletu 3.1. Prototyp do przeniesienia: `tests/MediaStation.App.Tests/TransientClientKey.cs`.
- AD, które bilet buduje: dopisz `[zbudowane, ticket <ref>, <data> (auto)]` przy zbudowanym punkcie reguły.
