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
refined: true
context:
  - _bmad-output/initiative-mediastation-mvp/architecture-mediastation/architecture-mediastation.md
tracker_id: "MED-215"
remote: "nimbalyst://MED-215"
tracker_status: in-progress
---

# Prawdziwa lista gier i właściwy argument hosta w poleceniach klienta

## Description

Czytnik gier (`IMoonlightGamesReader`) daje prawdziwą listę z `list --csv`, a klient dostaje uuid. Fakty pochodzą z raportu sondy z UM760: `_bmad-output/initiative-shell-moonlight-settings/tickets/epic-hosty-moonlight/um760-moonlight-probe-report.json`.

## Requirements

- **E03-REQ-20 — Lista:** WHEN ekran komputera prosi o gry, adapter shall wywołać `list <host> --csv` z terminem 30 s.
- **E03-REQ-20 — Kolumny:** Parser shall czytać kolumny po nazwie z nagłówka, bez spacji wokół nazwy, i pomijać nieznane.
- **E03-REQ-20 — Cudzysłów w nazwie:** IF nazwa gry ma cudzysłów albo przecinek, THEN parser shall zachować ją całą, bo klient 6.2.0 nie koduje cudzysłowu.
- **E03-REQ-20 — Kodowanie:** Parser shall czytać bajty wyjścia w stronie kodowej ANSI systemu, a polskie litery w nazwie gry i w ścieżce okładki shall zostać bez zmian.
- **E03-REQ-20 — Zły wiersz:** IF wiersza nie da się rozebrać, THEN parser shall go pominąć z wpisem i zostawić resztę listy.
- **E03-REQ-20 — Zła odpowiedź:** IF kod wyjścia nie jest 0, wynik jest pusty albo brak nagłówka, THEN MediaStation shall zostawić poprzednią listę.
- **E03-REQ-20 — Argument hosta:** `list`, `stream` i `quit` shall dostawać uuid.
- **E03-REQ-20 — Adopcja:** Adopcja sesji shall rozpoznawać linię `stream` z tym samym argumentem.
- **E03-REQ-20 — Okładki:** WHEN lista poda w `Boxart URL` plik lokalny, adapter shall przeczytać go i zapisać w `data\images\` dla siatki i przypiętej gry.
- **E03-REQ-20 — Okładka bez pliku (DW-637):** IF `Boxart URL` nie jest plikiem lokalnym albo pliku nie da się przeczytać, THEN gra shall zostać bez okładki, a lista i okładki następnych gier shall przyjść bez czekania na nią.
- **E03-REQ-20 — Zła okładka (DW-638):** IF treść nie ma sygnatury PNG ani JPEG albo ma więcej niż 10 MB, THEN adapter shall jej nie zapisać i liczyć jak niepobraną, a znana okładka w pamięci shall zostać.
- **E03-REQ-20 — Start produkcji:** MediaStation shall używać tego czytnika w produkcji w miejsce braku czytnika.
- **E03-REQ-20 — Ukryte:** Adapter shall oznaczać jako ukryte pozycje, które Moonlight ma ukryte.
- **E03-REQ-20 — Zapas z magazynu:** IF `list` zawiedzie i nie ma zapamiętanej listy z tego odczytu, THEN adapter shall użyć gier z magazynu przed listą z ostatniego odczytu (AD-29 „Źródła”).

## Invariants & Boundaries

- Binding invariants: `INV-4`, `INV-8`
- Klucz klienta, adresy i nazwy komputerów nie trafiają do logu ani do fixture'ów w repo (`E03-REQ-05`).
- Must not change: pliki techniczne `apps.json`, `input.json`, `settings.json`; MediaStation niczego nie zapisuje w danych Moonlight.

## Verification

| Case / ID | Input / Condition | Expected Observable Output | Check Method |
| --- | --- | --- | --- |
| E03-REQ-20 | CSV w kształcie z raportu (spacje w nagłówku), zły wiersz, cudzysłów i przecinek w nazwie, pusty wynik | gry; pominięty wiersz; cała nazwa; stara lista | L1 |
| E03-REQ-20 | bajty ANSI z polskimi literami w nazwie gry i w `Boxart URL` | nazwa bez zmian; okładka przeczytana | L1 |
| E03-REQ-20 (DW-637) | `qrc:/res/no_app_image.png`, brak pliku, dalej gry z okładkami | gra bez okładki; następne z okładką | L1 |
| E03-REQ-20 (DW-638) | strona błędu i plik ponad 10 MB jako okładka | brak zapisu; znana okładka zostaje | L1 |
| E03-REQ-20 | linie `list`, `stream`, `quit`, adopcja | ten sam argument | Core |
| E03-REQ-20 | drugi odczyt tej samej listy z okładkami z Moonlight | zero plików dodanych i usuniętych; średni rozmiar w logu | L1 i test App |

Verify: Drugi odczyt nie dodaje ani nie usuwa pliku w `data\images`; plan zapisuje średni rozmiar prawdziwych okładek albo to, że zmierzy go akceptacja na UM760. Testy .NET bez `Desktop` przechodzą. Punkty żywe: `not-applicable`, powód `live checks off`. Best-effort na UM760: Done when 2 epiki na hoście Vibepollo.

## References

- parent — _bmad-output/initiative-shell-moonlight-settings/tickets/epic-hosty-moonlight/epic-hosty-moonlight.md, sekcja Requirements
- architecture — _bmad-output/initiative-mediastation-mvp/architecture-mediastation/architecture-mediastation.md (AD-29 „Źródła”, „Tolerancja CSV”, „Argument hosta”, AD-30)
- raport sondy — _bmad-output/initiative-shell-moonlight-settings/tickets/epic-hosty-moonlight/um760-moonlight-probe-report.json
- deferred work — _bmad-output/initiative-mediastation-mvp/deferred-work.md (DW-637, DW-638)

## Notes

- Zgłoszenie #2039 (start streamu w 6.2.0): pięć startów sondy skończyło się kodem 0, błąd się nie powtórzył.
- Średni rozmiar okładki ponad 2 MB zwraca decyzję „Bez sprzątania data\images” (AD-26) do Initiative Leada: zgłoś to w handoffie pod `Open`. Best-effort na UM760: odczytaj liczbę i średni rozmiar okładek z logu i wpisz do planu odbioru.
- AD, które bilet buduje: dopisz `[zbudowane, ticket <ref>, <data> (auto)]` przy zbudowanym punkcie reguły.
- Koniec sesji (AD-30, „Co zmieniłoby regułę”): oceniony. Konkretna gra dodana przez `Command`, starty 3 i 5: po zamknięciu gry stream kończy się sam (użytkownik, 2026-12-27). Pasuje pierwszy wiersz: reguła zostaje, a ten bilet nie buduje zmiany (2026-12-27 (auto), Sofia, ran on ALDER).
- Decision (2026-12-27 (auto), Sofia, ran on ALDER): arch-13, ocena końca sesji obejmuje `noneOwn` i liczy tylko grę uruchomioną z UM760.
- Raport: `list` i `stream` przyjmują uuid, `list` trwa ok. 0,3 s, kody wyjścia 0. `quit` z uuid nie był próbowany. Assumption: `quit` przyjmuje uuid jak `list` i `stream`; sprawdza to odbiór na UM760.
- Kodowanie: raport podaje `ansi`. To pomiar, nie wartość domyślna: sonda pisze `ansi` tylko, gdy wyjście ma bajty powyżej 127, które nie są poprawnym UTF-8. Żadna nazwa gry w raporcie nie miała takich znaków (`nonAscii` 0), więc te bajty są prawdopodobnie w ścieżce okładki. Assumption: nazwy gier idą w tej samej stronie kodowej. Znak spoza niej klient może oddać jako `?`; sprawdź to w odbiorze na grze z taką nazwą, gdy jest.
- Okładki z dysku: `Boxart URL` wskazuje pamięć Moonlight w `%LOCALAPPDATA%`. Best-effort na UM760: płynność siatki z prawdziwymi okładkami; gdy siatka się zacina, dodaj leniwe ładowanie obrazków (DW-638).
- Decision (2026-12-27 (auto), Sofia, ran on ALDER): bilet uszczegółowiony po raporcie sondy. Limit okładki 10 MB i sygnatura PNG/JPEG zamykają DW-638; czytanie okładek z plików lokalnych zamyka DW-637.
- Raport nie pokazuje dosłownego adresu z `Boxart URL`: sonda zamienia `%20` na spację, a początek ścieżki na znacznik. Adapter przyjmuje spację w obu postaciach, a test L1 ma oba przypadki (AD-29, „Fakty z sondy”).
- Gdy `quit` nie przyjmie uuid, sam `quit` dostaje nazwę, a przy dwóch komputerach o tej samej nazwie adres (AD-29, „Argument hosta”). Sprawdza to odbiór na UM760.
