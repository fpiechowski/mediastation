---
id: 8
type: story
title: "Sekcja Moonlight pokazuje program, komputery i drogę do dodania komputera"
parent: epic-hosty-moonlight
covers: [E03-REQ-09, E03-REQ-10, E03-REQ-11, E03-REQ-23]
okrs: [OKR-1, OKR-2]
invariants: [INV-1, INV-2, INV-4, INV-5, INV-7]
after: [4, '1.1', '1.5', '2.1', '2.6', '2.10']
hitl: false
risk: medium
refined: true
context:
  - _bmad-output/initiative-mediastation-mvp/architecture-mediastation/architecture-mediastation.md
  - _bmad-output/initiative-shell-moonlight-settings/ux-shell-moonlight-settings/EXPERIENCE.md
  - _bmad-output/initiative-shell-moonlight-settings/ux-shell-moonlight-settings/DESIGN.md
tracker_id: "MED-211"
remote: "nimbalyst://MED-211"
tracker_status: in-progress
---

# Sekcja Moonlight pokazuje program, komputery i drogę do dodania komputera

## Description

Sekcja Moonlight to panel, którego użyje też kreator (INV-2).

- **Program:** wykrycie, wersja, wybór z listy programów z biletu 2.6.
- **Komputery:** lista, „Dodaj komputer”, „Odśwież listę”.

## Requirements

- **E03-REQ-10 — Rozpoznanie:** MediaStation shall szukać Moonlight kolejno: wybór użytkownika, `settings.json`, „Aplikacje” w `HKLM` i `HKCU`, folder domyślny.
- **E03-REQ-10 — Wskazanie:** WHEN użytkownik wybierze program z listy, MediaStation shall zapisać `moonlight.program` i użyć go od następnego startu klienta.
- **E03-REQ-10 — Nie Moonlight:** IF wybrany program nie jest Moonlight, THEN MediaStation shall pokazać „To nie jest Moonlight. Wybierz inny program.” i zostawić poprzedni wybór.
- **E03-REQ-10 — Stara wersja:** IF wersja jest niższa niż 6.2.0, THEN sekcja i ekran komputera shall prosić o aktualizację, a MediaStation shall nie wołać `list`.
- **E03-REQ-10 — Brak:** IF MediaStation nigdy nie widziała Moonlight, THEN snapshot shall nie mieć kafelków komputerów ani wbudowanego kafelka całej aplikacji.
- **E03-REQ-10 — Zniknął:** IF Moonlight był i zniknął, THEN jego kafelki shall mieć stan „Niedostępne” z powodem `moonlightMissing`.
- **E03-REQ-11 — Lista:** Sekcja shall pokazywać komputery ze stanem, a OK shall otwierać stronę kafelka komputera.
- **E03-REQ-11 — Dodaj komputer:** Podstrona shall pokazywać trzy kroki i „Otwórz Moonlight”, a Home i zamknięcie okna shall wracać na nią.
- **E03-REQ-11 — Odświeżenie:** WHEN użytkownik wybierze „Odśwież listę”, Shell shall wysłać `refreshHosts` bez `hostId`, a MediaStation shall przeczytać magazyn, zacząć rundę od razu i pokazać „Sprawdzam…”.
- **E03-REQ-10 — Jeden program dla obu hostów:** MediaStation shall uznawać za klienta Moonlight w hoście programów `native` ten sam plik, który uruchamia MoonlightHost, także po zmianie wyboru, więc kafelek programu go nie przejmuje (reguła biletu 2.11); tę samą ścieżkę shall brać reguła jednego klienta (E03-REQ-15, AD-30).
- **E03-REQ-11 — Link:** WHEN użytkownik wybierze „Otwórz stronę Moonlight”, MediaStation shall otworzyć stałą stronę `moonlightDownload` jako wpis `link` z kursorem.
- **E03-REQ-23 — Języki i ostrość:** Nowe teksty shall pochodzić ze słowników `pl` i `en`, a sekcja shall być ostra przy skali 1, 1,5 i 3.
- **E03-REQ-10 — Sekcja bez Moonlight:** IF brakuje Moonlight, THEN sekcja shall pokazać informację, „Otwórz stronę Moonlight” i „Wskaż program Moonlight”.
- **E03-REQ-10 — Wiersz starej wersji:** IF wersja jest stara, THEN sekcja shall mieć wiersz „Moonlight wymaga aktualizacji” z linkiem.
- **E03-REQ-11 — Stan w sekcji:** WHILE lista komputerów w sekcji jest widoczna, MediaStation shall trzymać ich stan nie starszy niż 30 s drogą odczytu z biletu 3.2.
- **E03-REQ-11 — Widok sekcji:** Shell shall wysyłać `viewChanged` z `view: moonlightSection`, gdy na ekranie jest panel Moonlight z listą komputerów, z fokusem na liście sekcji albo w panelu; dialog nad panelem nie zmienia widoku, a „Dodaj komputer”, lista programów, strona kafelka i panel bez Moonlight to inne widoki.
- **E03-REQ-11 — Powrót przez Home:** WHEN użytkownik wróci z okna Moonlight przez Home, MediaStation shall przeczytać sam magazyn, bez sieci, także gdy okno działa dalej w tle.
- **E03-REQ-10 — Lista wyboru (UX-36):** Lista programów w sekcji Moonlight shall mieć tylko podpis „Obecny program”, fokus startowy na nim i OK, które wraca bez zapisu.
- **E03-REQ-10 — Komunikat na liście (UX-37):** IF wybrany program nie jest Moonlight, THEN lista shall zostać otwarta z fokusem na nim, a komunikat shall stać w nagłówku.
- **E03-REQ-10 — Bez zdania o administratorze (UX-38):** Lista w sekcji Moonlight shall nie mieć zdania o programie administratora.
- **E03-REQ-10 — Obecny program na liście:** Komunikat `programs` shall mieć wymagane pole `moonlightProgramKey`: `programKey` obecnego programu Moonlight albo jawne `null`.
- **E03-REQ-10 — Która pozycja:** Core shall porównywać samo `exe` bez różnicy wielkości liter i z kilku pasujących pozycji brać tę bez `args`, a bez niej pierwszą.
- **E03-REQ-10 — Świeżość:** Core shall liczyć to pole przy każdej odpowiedzi, a nieudane `setMoonlightProgram` shall go nie zmieniać.
- **E03-REQ-10 — Null:** WHEN pole jest `null`, lista shall nie mieć podpisu, a fokus startowy shall stać na pierwszym wierszu.
- **E03-REQ-10 — Program bez ikony (UX-40):** IF program na liście w sekcji Moonlight nie ma ikony, THEN Shell shall pokazać w jego wierszu symbol `web_asset`.
- **E03-REQ-09 — Nieudany start okna (UX-49):** IF „Otwórz Moonlight” na ekranie komputera nie otworzy okna, THEN linia pod nazwą komputera shall mówić „Nie udało się otworzyć Moonlight. Spróbuj jeszcze raz.” z klucza `computer.openMoonlightFailed`.
- **E03-REQ-09 — Nieudany start bez Moonlight (UX-49):** IF powodem jest `moonlightMissing`, THEN linia shall mówić „Nie ma tu Moonlight. Zainstaluj go, a MediaStation znajdzie go sama.” z jednego klucza wspólnego z sekcją Moonlight.
- **E03-REQ-09 — Ekran po nieudanym starcie (UX-49):** WHEN linia pokazuje ten tekst, Shell shall zostawić ekran, komunikat, przyciski i fokus, a następne OK na „Otwórz Moonlight” shall próbować znowu.
- **E03-REQ-09 — Koniec linii (UX-49):** WHEN użytkownik naciśnie następny raz OK na przycisku albo wyjdzie z ekranu, linia shall wrócić do stanu komputera.
- **E03-REQ-09 — Dodaj komputer (UX-49):** IF „Otwórz Moonlight” na podstronie „Dodaj komputer” nie otworzy okna, THEN nagłówek shall pokazać te same teksty z tych samych kluczy w miejscu „Zapisano”.
- **E03-REQ-09 — Wpis o nieudanym starcie:** IF wpis całej aplikacji jest `Unavailable` i start z tych przycisków nie rusza, THEN MediaStation shall zapisać to w logu bez nazwy i adresu komputera.

## Invariants & Boundaries

- Binding invariants: `INV-1`, `INV-2`, `INV-4`, `INV-5`, `INV-7`
- Klucz klienta, adresy i nazwy komputerów nie trafiają do logu ani do fixture'ów w repo (`E03-REQ-05`).
- Must not change: pliki techniczne `apps.json`, `input.json`, `settings.json`; MediaStation niczego nie zapisuje w danych Moonlight.

## Verification

| Case / ID | Input / Condition | Expected Observable Output | Check Method |
| --- | --- | --- | --- |
| E03-REQ-10 | zapisane dane: brak, 6.1.0, 6.2.0, obcy program | właściwy stan i tekst | Core, App na zapisanych danych |
| E03-REQ-10 | Moonlight nigdy i zniknął | brak kafelków; „Niedostępne” | Orchestrator |
| E03-REQ-11 | „Otwórz Moonlight” i Home; link | powrót na podstronę; wpis `link` | Orchestrator, L3 |
| E03-REQ-10 | znaleziony i wskazany; inna wielkość liter; dwie pozycje z tym `exe`; brak na liście; brak Moonlight | właściwy klucz albo `null` | Orchestrator, `CoreMessageContractTests`, `bridge.test.ts`, `settingsNav.test.ts` |
| E03-REQ-10 | program na liście bez ikony | wiersz z symbolem `web_asset` | L3 |
| E03-REQ-09 (UX-49) | start `Failed` i wpis `Unavailable` z `moonlightMissing`, z ekranu komputera i z „Dodaj komputer”, `pl` i `en`; potem OK i wyjście | właściwy tekst w linii albo nagłówku; fokus bez ruchu; linia wraca do stanu; wpis w logu | Orchestrator, L3, `CoreMessageContractTests` |
| E03-REQ-10 | wskazany Moonlight inny niż w `settings.json`; kafelek programu z tym plikiem | brak adopcji przez host `native` | `NativeAppHostTests` |
| E03-REQ-10 | wskazany Moonlight inny niż w `settings.json`; kafelek programu z tym plikiem i gra | kafelek jest klientem: `StartApp` gry dopiero po `ProcessExited` kafelka | Orchestrator |
| Stan w sekcji (E03-REQ-11) | sztuczny czas; fokus na liście sekcji i w panelu; podstrony; aplikacja na wierzchu; wygaszenie | rundy w 0, 20 i 40 s; `moonlightSection` tylko przy widocznej liście; po wyjściu zero zapytań przez 60 s | Orchestrator, host na loopbacku, `settingsNav.test.ts` |
| E03-REQ-11 | wiersz ze stanem `checking` | nazwa komputera i „Sprawdzam…” | `SettingsScreen.test.tsx` |
| E03-REQ-11 | „Otwórz Moonlight”, nowy komputer w katalogu, Home | magazyn przeczytany, komputer na liście, na „Dodaj komputer” bez rundy | Orchestrator |

Verify: Testy .NET bez `Desktop`, `npm test` i `npm run test:edge` przechodzą. Punkty żywe: `not-applicable`, powód `live checks off`. Best-effort na UM760: Done when 6 epiki w akceptacji.

## References

- parent — _bmad-output/initiative-shell-moonlight-settings/tickets/epic-hosty-moonlight/epic-hosty-moonlight.md, sekcja Requirements
- experience — _bmad-output/initiative-shell-moonlight-settings/ux-shell-moonlight-settings/EXPERIENCE.md#sekcja-moonlight
- experience — _bmad-output/initiative-shell-moonlight-settings/ux-shell-moonlight-settings/EXPERIENCE.md#pozostałe-stany
- experience — _bmad-output/initiative-shell-moonlight-settings/ux-shell-moonlight-settings/EXPERIENCE.md#voice-and-tone
- design — _bmad-output/initiative-shell-moonlight-settings/ux-shell-moonlight-settings/DESIGN.md#components
- architecture — _bmad-output/initiative-mediastation-mvp/architecture-mediastation/architecture-mediastation.md (AD-29 „Stan, gdy widać komputery”, AD-29 „Rozpoznanie Moonlight” i „Brak Moonlight”, AD-26, AD-31, AD-24, AD-25)

## Notes

- Fakt (2026-12-27 (auto), Sofia, ran on ALDER): raport sondy z UM760 (`_bmad-output/initiative-shell-moonlight-settings/tickets/epic-hosty-moonlight/um760-moonlight-probe-report.json`) podaje `ProductName` = `Moonlight` i wersję `6.2.0.0`. Program jest Moonlight po `ProductName` (AD-29); `FileDescription` to „Moonlight Game Streaming Client”.
- Gdy bilet 3.2 lub 3.4 pokazuje brak Moonlight jeszcze po staremu, ten bilet to zmienia.
- Pole `moonlightProgramKey` opisuje AD-26 „Obecny program Moonlight”. Bilet 2.6 go nie buduje.
- Zbudowane w 2.11: `CompositionRoot` podaje hostowi `native` klienta Moonlight raz, przy starcie, z `settings.json` albo z folderu domyślnego (`ForeignProcesses.MoonlightClient`). Ten bilet zmienia to na skuteczny program.
- Regułę jednego klienta buduje bilet 3.12. Ten z biletów 3.12 i 3.8, który powstaje później, sprawdza ją testem Orchestratora z wybranym programem.
- Odczyt listy programów nie ma limitu czasu (DW-605, backlog); ta sekcja go nie zmienia.
- Listę bez zdania o administratorze (UX-38) opisuje AD-26 „Program administratora”. Ikonę i symbol bez ikony (UX-40) opisuje AD-26 „Host obrazka”.
- AD, które bilet buduje: dopisz `[zbudowane, ticket <ref>, <data> (auto)]` przy zbudowanym punkcie reguły.
- DW-636 (`deferred-work.md`): ten bilet go zamyka. „Otwórz Moonlight” z paska po nieudanym starcie (bilet 3.6) podlega tym samym kryteriom; ten z biletów 3.6 i 3.8, który powstaje później, sprawdza to testem.
- Decision (2026-12-27 (auto), Sofia, ran on ALDER): dodane kryteria `E03-REQ-09` z UX-49. Wpis w logu przy `Unavailable` pochodzi z DW-636.
