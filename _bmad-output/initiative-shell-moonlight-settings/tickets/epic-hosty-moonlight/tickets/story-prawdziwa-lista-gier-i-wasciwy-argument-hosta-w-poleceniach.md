---
id: 11
type: story
title: "Prawdziwa lista gier i właściwy argument hosta w poleceniach klienta"
parent: epic-hosty-moonlight
covers: [E03-REQ-20, E03-REQ-21]
okrs: [OKR-2]
invariants: [INV-4, INV-8]
after: [7, 10]
hitl: false
risk: high
refined: false
context:
  - _bmad-output/initiative-mediastation-mvp/architecture-mediastation/architecture-mediastation.md
tracker_id: "MED-215"
remote: "nimbalyst://MED-215"
tracker_status: backlog
---

# Prawdziwa lista gier i właściwy argument hosta w poleceniach klienta

## Description

**Ten bilet czeka na raport `tools/probe-moonlight.ps1` z UM760.** Do tego czasu lista gier i argument hosta to założenia.

## Requirements

- **E03-REQ-20 — Lista:** WHEN ekran komputera prosi o gry, adapter shall wywołać `list <host> --csv` z terminem 30 s.
- **E03-REQ-20 — Kolumny:** Parser shall czytać kolumny po nazwie z nagłówka i pomijać nieznane.
- **E03-REQ-20 — Zły wiersz:** IF wiersza nie da się rozebrać, THEN parser shall go pominąć z wpisem i zostawić resztę listy.
- **E03-REQ-20 — Zła odpowiedź:** IF kod wyjścia nie jest 0, wynik jest pusty albo brak nagłówka, THEN MediaStation shall zostawić poprzednią listę.
- **E03-REQ-20 — Argument hosta:** `list`, `stream` i `quit` shall dostawać uuid, a gdy raport mówi, że klient go nie przyjmuje, nazwę albo adres dla dwóch takich samych nazw.
- **E03-REQ-20 — Adopcja:** Adopcja sesji shall rozpoznawać linię `stream` z tym samym argumentem.
- **E03-REQ-20 — Okładki:** WHEN lista poda okładkę, adapter shall zapisać ją w `data\images\` dla siatki i przypiętej gry.
- **E03-REQ-20 — Ukryte:** Adapter shall oznaczać jako ukryte pozycje, które Moonlight ma ukryte.
- **E03-REQ-20 — Zapas z magazynu:** IF `list` zawiedzie i nie ma zapamiętanej listy z tego odczytu, THEN adapter shall użyć gier z magazynu przed listą z ostatniego odczytu (AD-29 „Źródła”).

## Invariants & Boundaries

- Binding invariants: `INV-4`, `INV-8`
- Klucz klienta, adresy i nazwy komputerów nie trafiają do logu ani do fixture'ów w repo (`E03-REQ-05`).
- Must not change: pliki techniczne `apps.json`, `input.json`, `settings.json`; MediaStation niczego nie zapisuje w danych Moonlight.

## Verification

| Case / ID | Input / Condition | Expected Observable Output | Check Method |
| --- | --- | --- | --- |
| E03-REQ-20 | CSV z raportu, zły wiersz, pusty wynik | gry; pominięty wiersz; stara lista | L1 |
| E03-REQ-20 | linie `list`, `stream`, `quit`, adopcja | ten sam argument | Core |
| E03-REQ-20 | drugi odczyt tej samej listy z okładkami z Moonlight | zero plików dodanych i usuniętych; średni rozmiar w logu | L1 i test App |
| E03-REQ-14 | raport sondy (starty 3 i 5) i odpowiedź użytkownika | `Notes` mówią, który wiersz tabeli AD-30 pasuje | przegląd raportu |

Verify: Drugi odczyt nie dodaje ani nie usuwa pliku w `data\images`; plan zapisuje średni rozmiar prawdziwych okładek albo to, że zmierzy go akceptacja na UM760. Testy .NET bez `Desktop` przechodzą. Punkty żywe: `not-applicable`, powód `live checks off`. Best-effort na UM760: Done when 2 epiki na hoście Vibepollo.

## References

- parent — _bmad-output/initiative-shell-moonlight-settings/tickets/epic-hosty-moonlight/epic-hosty-moonlight.md, sekcja Requirements
- architecture — _bmad-output/initiative-mediastation-mvp/architecture-mediastation/architecture-mediastation.md (AD-29 „Źródła”, „Tolerancja CSV”, „Argument hosta”, AD-30)

## Notes

- Zgłoszenie #2039 (start streamu w 6.2.0) ocenia raport z pięciu startów sondy. Gdy się powtarza, zgłoś to Epic Leadowi.
- Średni rozmiar okładki ponad 2 MB zwraca decyzję „Bez sprzątania data\images” (AD-26) do Initiative Leada: zgłoś to w handoffie pod `Open`. Best-effort na UM760: odczytaj liczbę i średni rozmiar okładek z logu i wpisz do planu odbioru.
- AD, które bilet buduje: dopisz `[zbudowane, ticket <ref>, <data> (auto)]` przy zbudowanym punkcie reguły.
- Fakt (2026-12-26, UM760, host Vibepollo, relacja użytkownika): przy aplikacji Steam Big Picture zamknięcie aplikacji na hoście (krok 3 sondy) NIE zakończyło streamu. To jedna obserwacja, dla aplikacji-launchera. Użytkownik doda na hoście konkretną grę, sprawdzi to samo i ponowi sondę. Sonda nie jest jeszcze zrobiona; bilety 3.10 i 3.11 czekają dalej.
- Koniec sesji (AD-30, „Co zmieniłoby regułę”): przed planem oceń próbę użytkownika z konkretną grą. Gdy obraz znika sam albo komputer dalej podaje grę, reguła zostaje. Gdy obraz zostaje, a komputer podaje po HTTPS `none` albo `noneOwn`, zatrzymaj bilet i zgłoś to Epic Leadowi: AD-30 zmienia Winston, a potem ten bilet buduje zmianę i dostaje `E03-REQ-14` w `covers`. Liczy się tylko gra uruchomiona z UM760, bo gry z innego urządzenia Vibepollo nie podaje.
- Gdy bilet 3.3 nie jest jeszcze zbudowany albo jest porzucony, ostatniego wiersza tabeli „Co zmieniłoby regułę” nie da się ocenić, bo nie ma odczytu przez HTTPS. Reguła zostaje, a bilet się nie zatrzymuje. Ocena tego wiersza wraca po 3.3.
- Stan z raportu sondy nie wystarcza do tej oceny. Sonda pyta tylko po HTTP, a Vibepollo podaje tam zawsze 0.
- Decision (2026-12-27 (auto), Sofia, ran on ALDER): arch-13, ocena końca sesji obejmuje `noneOwn` i liczy tylko grę uruchomioną z UM760.
