---
id: 4
type: story
title: "Ekran komputera pokazuje gry z okładkami"
parent: epic-hosty-moonlight
covers: [E03-REQ-02, E03-REQ-07, E03-REQ-08, E03-REQ-09, E03-REQ-04, E03-REQ-23]
okrs: [OKR-2]
invariants: [INV-1, INV-4, INV-8]
after: [2, '2.6']
hitl: false
risk: medium
refined: true
context:
  - _bmad-output/initiative-mediastation-mvp/architecture-mediastation/architecture-mediastation.md
  - _bmad-output/initiative-shell-moonlight-settings/ux-shell-moonlight-settings/EXPERIENCE.md
  - _bmad-output/initiative-shell-moonlight-settings/ux-shell-moonlight-settings/DESIGN.md
tracker_id: "MED-209"
remote: "nimbalyst://MED-209"
tracker_status: in-progress
---

# Ekran komputera pokazuje gry z okładkami

## Description

Ekran komputera zastępuje listę hostów w oknie Moonlight.

- **Siatka:** okładki w kolejności z Moonlight, bez pozycji ukrytych.
- **Bez startu gry:** OK na okładce uruchamia grę dopiero od biletu 3.6.

## Requirements

- **E03-REQ-02 — Ekran komputera w drodze odczytu:** WHILE ekran komputera jest widoczny, żadna aplikacja nie ma stanu `Foreground` i ekran nie jest wygaszony, MediaStation shall czytać stan drogą z biletu 3.2, z tym samym warunkiem, timerem, portem, terminami i regułą „Sprawdzam…”.
- **E03-REQ-02 — Widok komputera:** Shell shall wysyłać `viewChanged` z widokiem ekranu komputera i `hostId`.
- **E03-REQ-07 — Wejście:** WHEN użytkownik naciśnie OK na kafelku komputera, Shell shall otworzyć ekran komputera, a Wstecz shall wrócić na ten kafelek.
- **E03-REQ-07 — Siatka:** Ekran shall pokazywać gry z okładkami w kolejności z katalogu, bez ukrytych, z nazwą oczyszczoną z niewidocznych znaków.
- **E03-REQ-07 — Brak okładki:** IF gra nie ma okładki, THEN Shell shall pokazać tytuł na gradiencie.
- **E03-REQ-04 — Zapamiętane gry:** WHEN użytkownik otworzy ekran komputera z zapamiętaną listą, Shell shall pokazać ją od razu i linię „Odświeżam listę…”.
- **E03-REQ-08 — Stany listy:** Ekran shall pokazywać pierwsze wczytanie, błąd odczytu, brak zgody na listę i pustą listę tekstami z EXPERIENCE.
- **E03-REQ-08 — Komputer bez odpowiedzi:** IF komputer jest wyłączony albo niesparowany, THEN ekran shall pokazać komunikat tego stanu z przyciskami.
- **E03-REQ-08 — Wpis 114514:** IF Vibepollo zwróci sztuczny wpis o id `114514`, THEN MediaStation shall odrzucić go i dać stan `listDenied`.
- **E03-REQ-09 — Okno Moonlight:** WHEN użytkownik wybierze „Otwórz Moonlight”, MediaStation shall uruchomić wpis całej aplikacji także wtedy, gdy jego kafelek jest ukryty.
- **E03-REQ-09 — Powrót:** WHEN użytkownik naciśnie Home w tym oknie albo je zamknie, MediaStation shall wrócić na ekran komputera.
- **E03-REQ-23 — Języki i ostrość:** Nowe teksty shall pochodzić ze słowników `pl` i `en`, a okładki shall być ostre przy skali 1, 1,5 i 3.
- **E03-REQ-08 — Zmiana stanu na otwartym ekranie:** WHEN komputer odpowie, ekran shall zastąpić komunikat siatką z fokusem na pierwszej okładce.
- **E03-REQ-08 — Utrata odpowiedzi:** WHEN komputer przestanie odpowiadać przy otwartej siatce, ekran shall zmienić tylko linię pod nazwą.
- **E03-REQ-08 — Sprawdź ponownie:** WHEN użytkownik wybierze „Sprawdź ponownie”, Shell shall wysłać `refreshHosts` z `hostId` tego komputera, a MediaStation shall zapytać tylko ten komputer, bez odczytu magazynu i bez przesuwania następnej rundy.
- **E03-REQ-08 — Zapytanie w toku:** IF komputer ma już zapytanie w toku, THEN MediaStation shall nie wysłać drugiego i poczekać na jego wynik.
- **E03-REQ-08 — Czekanie na wynik:** WHILE MediaStation czeka na wynik po „Sprawdź ponownie”, linia pod nazwą shall mówić „Sprawdzam…”, a przyciski shall zostawać.
- **E03-REQ-07 — Gry przy otwarciu:** WHEN użytkownik otworzy ekran komputera, MediaStation shall przeczytać jego gry z katalogu.
- **E03-REQ-07 — Znikający fokus:** WHEN element z fokusem zniknie, Shell shall przenieść fokus według EXPERIENCE i pomijać OK przez 500 ms.
- **E03-REQ-07 — Okładka jako obrazek:** Komunikat `moonlight` shall nieść okładkę jako `ImageRef` z hostem `images` albo `null`, a na dysku shall być sama nazwa pliku.
- **E03-REQ-07 — Plik okładki:** App shall podać nazwę okładki tylko wtedy, gdy plik jest na dysku; IF plik zniknie później, THEN Shell shall pokazać tytuł na gradiencie i nie prosić o ten adres drugi raz.
- **E03-REQ-04 — Zapis okładek:** MediaStation shall zapisywać okładki z katalogu w `data\images\`, a ten sam obrazek shall mieć zawsze tę samą nazwę.
- **E03-REQ-04 — Bez sprzątania:** MediaStation shall nie usuwać żadnego pliku z `data\images\`.
- **E03-REQ-04 — Rozmiar okładek:** WHEN MediaStation zapisze okładki, log shall podać ich liczbę i średni rozmiar w bajtach.

## Invariants & Boundaries

- Binding invariants: `INV-1`, `INV-4`, `INV-8`
- Klucz klienta, adresy i nazwy komputerów nie trafiają do logu ani do fixture'ów w repo (`E03-REQ-05`).
- Must not change: pliki techniczne `apps.json`, `input.json`, `settings.json`; MediaStation niczego nie zapisuje w danych Moonlight.

## Verification

| Case / ID | Input / Condition | Expected Observable Output | Check Method |
| --- | --- | --- | --- |
| E03-REQ-07 | lista z pozycją ukrytą i bez okładki | siatka bez ukrytej, tytuł na gradiencie | reducer, L3 |
| E03-REQ-08 | błąd, pusta, `114514`, wyłączony | właściwy stan i przyciski | Core, L3 |
| E03-REQ-08 | „Sprawdź ponownie” wolny, przy zapytaniu w toku i dwa razy pod rząd | `refreshHosts` z `hostId`; jedno zapytanie w toku; „Sprawdzam…” i te same przyciski; runda w swoim czasie | Orchestrator, L3 |
| E03-REQ-09 | „Otwórz Moonlight”, potem Home i zamknięcie | powrót na ekran komputera | Orchestrator |
| E03-REQ-04 | drugi odczyt tej samej listy gier; usunięta gra | zero plików dodanych i usuniętych | test App na folderze tymczasowym |
| E03-REQ-07 | okładka z pliku, brak pliku, obrazek bez hosta i z nieznanym hostem | okładka, tytuł na gradiencie, odrzucony komunikat | `bridge.test.ts`, L3 z CSP |
| E03-REQ-02 | ekran komputera; sztuczny czas; wyjście z widoku; aplikacja na wierzchu; wygaszenie; powrót przed 20 s i po 20 s | rundy w 0, 20 i 40 s; brak rundy; ostatni stan, potem `checking` | Orchestrator, te same testy co dla zakładki Game |

Verify: Drugi odczyt tej samej listy gier nie dodaje ani nie usuwa pliku w `data\images`; log podaje średni rozmiar okładki. Testy .NET bez `Desktop`, `npm test` i `npm run test:edge` przechodzą; plan podaje ścieżki zrzutów. Punkty żywe: `not-applicable`, powód `live checks off`. Best-effort na UM760: prawdziwe okładki po biletach 3.10 i 3.11.

## References

- parent — _bmad-output/initiative-shell-moonlight-settings/tickets/epic-hosty-moonlight/epic-hosty-moonlight.md, sekcja Requirements
- experience — _bmad-output/initiative-shell-moonlight-settings/ux-shell-moonlight-settings/EXPERIENCE.md#ekran-komputera
- experience — _bmad-output/initiative-shell-moonlight-settings/ux-shell-moonlight-settings/EXPERIENCE.md#stany-kafelka-komputera
- experience — _bmad-output/initiative-shell-moonlight-settings/ux-shell-moonlight-settings/EXPERIENCE.md#stany-komputera-z-grami
- design — _bmad-output/initiative-shell-moonlight-settings/ux-shell-moonlight-settings/DESIGN.md#components
- architecture — _bmad-output/initiative-mediastation-mvp/architecture-mediastation/architecture-mediastation.md (AD-29, AD-29 „Stan, gdy widać komputery”, AD-14, AD-26 „Komunikaty” i „Obrazki”, AD-25 „Wpisy wewnętrzne”, AD-30 „Okno Moonlight”)

## Notes

- Obrazki idą przez `data\images\` i virtual host z biletu 2.6 (AD-26).
- Zbudowane w 2.6: `ImageRef`, host `images` i zapis pliku o nazwie z jego treści (`Hosts/Programs/ProgramImages.cs`). Okładki używają tej samej reguły, bez drugiej kopii kodu.
- To pierwszy bilet, który zapisuje okładki. Na sztucznym katalogu średnia nic nie mówi o prawdziwych okładkach; prawdziwą liczbę daje bilet 3.11 i akceptacja na UM760. Średni rozmiar okładki ponad 2 MB zwraca decyzję „Bez sprzątania data\images” (AD-26) do Initiative Leada: zgłoś to w handoffie pod `Open`.
- Kształt obrazka i host `images` ma AD-26 „Host obrazka”; host buduje bilet 2.6.
- AD, które bilet buduje: dopisz `[zbudowane, ticket <ref>, <data> (auto)]` przy zbudowanym punkcie reguły.
