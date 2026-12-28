---
id: 1
type: story
title: "Użytkownik uczy jeden przycisk pilota i potwierdza go w próbie"
parent: epic-pilot-wersja-i-naprawa
covers: [E04-REQ-01, E04-REQ-02, E04-REQ-03, E04-REQ-04, E04-REQ-05, E04-REQ-06, E04-REQ-07, E04-REQ-09]
okrs: [OKR-1]
invariants: [INV-1, INV-2, INV-5, INV-7, INV-8]
context:
  - _bmad-output/initiative-mediastation-mvp/architecture-mediastation/architecture-mediastation.md
  - _bmad-output/initiative-shell-moonlight-settings/ux-shell-moonlight-settings/EXPERIENCE.md
  - _bmad-output/initiative-shell-moonlight-settings/ux-shell-moonlight-settings/DESIGN.md
after: ['1.4', '1.5', '1.8']
refined: true
hitl: false
risk: high
tracker_id: "MED-218"
remote: "nimbalyst://MED-218"
tracker_status: in-progress
---

# Użytkownik uczy jeden przycisk pilota i potwierdza go w próbie

## Description

W ustawieniach dochodzi sekcja Pilot. Użytkownik wybiera jedną z 8 funkcji, naciska nowy przycisk, wypróbowuje go przez 20 s i zostawia albo cofa. To pierwsza droga przez całą naukę: wejście, maszynę w Core, próbę, zapis i ekran. Następny bilet dodaje pytanie o wszystkie funkcje po kolei.

## Requirements

- **E04-REQ-07 — Lista:** WHEN użytkownik otworzy sekcję Pilot, MediaStation shall pokazać 8 funkcji z opisem „Standardowy” albo „Nauczony”.
- **E04-REQ-01 — Nauka:** WHEN użytkownik naciśnie OK na funkcji, MediaStation shall pokazać „Naciśnij na pilocie” z nazwą funkcji na 10 s.
- **E04-REQ-01 — Nowy przycisk:** WHEN w tym kroku przyjdzie nowy przycisk, MediaStation shall dać go tej funkcji i zacząć próbę.
- **E04-REQ-01 — Przycisk HID:** WHEN przycisk HID bez klawisza przyjdzie w kroku, MediaStation shall przyjąć go jako zwykły przycisk, który daje tylko fazę `press`.
- **E04-REQ-02 — Ta sama funkcja:** IF przycisk ma już uczoną funkcję, THEN MediaStation shall pokazać „Ten już działa” i skończyć naukę bez zmian.
- **E04-REQ-02 — Inna funkcja:** IF przycisk ma inną funkcję, THEN MediaStation shall pokazać „Ten przycisk ma już funkcję: <funkcja>. Naciśnij inny.” i liczyć czas od nowa.
- **E04-REQ-02 — Przycisk Windows:** IF przycisk jest na liście systemowej AD-28, THEN MediaStation shall przepuścić go do Windows, pokazać „Tego przycisku używa Windows. Naciśnij inny.” i liczyć czas od nowa.
- **E04-REQ-02 — Cisza:** IF przez 10 s nie przyjdzie żaden przycisk, THEN MediaStation shall pokazać „Przyciski bez zmian”.
- **E04-REQ-03 — Przerwanie:** IF użytkownik przytrzyma Wstecz, Esc albo B pada przez 600 ms, THEN MediaStation shall skończyć naukę bez zmian.
- **E04-REQ-03 — Utrata pierwszego planu:** IF shell straci pierwszy plan w czasie kroku, THEN MediaStation shall skończyć naukę bez zmian.
- **E04-REQ-03 — Pad w kroku:** WHILE trwa krok nauki, MediaStation shall ignorować przyciski pada poza przytrzymanym B.
- **E04-REQ-02 — Wstecz i Home jako odpowiedź:** WHILE trwa krok nauki, MediaStation shall traktować krótkie Wstecz i Home jako naciśnięty przycisk, a nie jako wyjście.
- **E04-REQ-04 — Próba:** WHEN próba się zaczyna, MediaStation shall zastosować nową mapę tylko w pamięci i postawić fokus na „Cofnij” obok „Zostaw”.
- **E04-REQ-04 — Ekran próby:** WHILE trwa próba, MediaStation shall pokazywać tytuł, instrukcję i liczbę sekund do cofnięcia, zmienianą co sekundę.
- **E04-REQ-04 — Pierwszy plan w próbie:** IF shell straci pierwszy plan w czasie próby, THEN MediaStation shall przywrócić poprzednią mapę.
- **E04-REQ-04 — Zostaw:** WHEN użytkownik wybierze „Zostaw”, MediaStation shall zapisać przycisk w `preferences.json`, a przy nieudanym zapisie wrócić do poprzedniej mapy z komunikatem nieudanego zapisu.
- **E04-REQ-04 — Cofnięcie:** IF przez 20 s nie ma „Zostaw” albo użytkownik wybierze „Cofnij”, THEN MediaStation shall przywrócić poprzednią mapę i pokazać „Wróciły poprzednie przyciski”.
- **E04-REQ-04 — Awaria:** IF strona shella nie odpowiada albo App padnie w próbie, THEN MediaStation shall przywrócić poprzednią mapę.
- **E04-REQ-04 — Wyjścia w próbie:** WHILE trwa próba, MediaStation shall na Wstecz, Home i Klawiaturę pokazać „Działa: <funkcja>” i niczego nie zamykać.
- **E04-REQ-05 — Mapa bazowa:** MediaStation shall obsługiwać mapę bazową i pada tak samo po każdej nauce.
- **E04-REQ-06 — Po restarcie:** WHEN MediaStation startuje z nauczonym przyciskiem w `preferences.json`, MediaStation shall stosować go od pierwszego ekranu, także na ekranie błędu konfiguracji, gdy ten plik da się odczytać.
- **E04-REQ-06 — Nad aplikacjami:** WHEN nauczone Home, Wstecz albo Klawiatura przyjdzie nad aplikacją, MediaStation shall zrobić to samo co przy przycisku standardowym.
- **E04-REQ-06 — Strzałki i OK:** WHEN nauczone strzałki albo OK przyjdą na ekranie MediaStation, w klawiaturze ekranowej albo w serwisie ze sterownikiem, MediaStation shall działać jak na przycisk standardowy.
- **E04-REQ-06 — Inne aplikacje:** WHEN nauczone strzałki albo OK przyjdą w Moonlight, programie Windows albo na stronie WWW, MediaStation shall przekazać je bez zmian.
- **E04-REQ-06 — Przykryty plik:** WHEN nauczony przycisk zmienia to, co dla jego kodu mówi `input.json`, MediaStation shall zapisać `info settingOverridden {key}` bez wartości i bez kodu.
- **E04-REQ-07 — Przywróć:** WHEN użytkownik wybierze „Przywróć standardowe przyciski” i potwierdzi dialog z fokusem na „Anuluj”, MediaStation shall usunąć nauczone przyciski i zastosować mapę od razu.
- **E04-REQ-09 — Log:** MediaStation shall zapisać `learningStep{function, outcome}` i `learningFinished{added, kept}` bez kodu klawisza i usage.

## Invariants & Boundaries

- Binding invariants: `INV-1` (działa od razu), `INV-2` (wspólne ekrany: krok Pilot kreatora użyje tego panelu), `INV-5` (domownicy), `INV-7` (wartości techniczne), `INV-8` (kontrakt MVP)
- Must not change: `input.json`, `--calibrate-input`, mapa pada i przyciski standardowe.
- Non-goal: nauka 8 funkcji po kolei (bilet 4.2), kreator i `reportUnmapped`.

## Verification

| Case / ID | Input / Condition | Expected Observable Output | Check Method |
| --- | --- | --- | --- |
| E04-REQ-01, -02 | Nowy, ten sam, obcy, systemowy, żaden przycisk; przytrzymane Wstecz | Stan i tekst z tabeli „Nauka pilota” | Testy maszyny ze sztucznym czasem |
| E04-REQ-01 | Zdarzenie HID Consumer Page | Funkcja nauczona, tylko `press` | Test InputHub na sztucznym zdarzeniu |
| E04-REQ-04 | 20 s bez „Zostaw”; strona shella milczy; App startuje po awarii | Poprzednia mapa; `preferences.json` bez próby | Testy Orchestratora i startu |
| E04-REQ-05 | `learned` próbuje dać kod funkcji bazowej innej funkcji | Kod zachowuje funkcję bazową | Test mapy |
| E04-REQ-06 | Restart; ekran błędu konfiguracji; drugie urządzenie | Nauczony przycisk działa | Testy Orchestratora i InputHub |
| E04-REQ-07 | Dialog przywracania, „Anuluj” i potwierdzenie | Bez zmian albo wszystko „Standardowy” | L3 w `pl` i `en` |
| E04-REQ-09 | Cała nauka z kodem, który łatwo znaleźć | Log nie ma tego kodu | Test logu |

Verify: L3 przechodzi sekcję Pilot, krok, próbę z „Zostaw” i próbę bez potwierdzenia w obu językach na sztucznych zdarzeniach; a test startu i Orchestratora dowodzi, że po restarcie nauczony przycisk działa.

## References

- parent — _bmad-output/initiative-shell-moonlight-settings/tickets/epic-pilot-wersja-i-naprawa/epic-pilot-wersja-i-naprawa.md, sekcja Requirements
- experience — _bmad-output/initiative-shell-moonlight-settings/ux-shell-moonlight-settings/EXPERIENCE.md#sekcja-pilot
- experience — _bmad-output/initiative-shell-moonlight-settings/ux-shell-moonlight-settings/EXPERIENCE.md#nauka-pilota
- experience — _bmad-output/initiative-shell-moonlight-settings/ux-shell-moonlight-settings/EXPERIENCE.md#voice-and-tone
- design — _bmad-output/initiative-shell-moonlight-settings/ux-shell-moonlight-settings/DESIGN.md#components
- architecture — _bmad-output/initiative-mediastation-mvp/architecture-mediastation/architecture-mediastation.md (AD-28, AD-24, AD-25, AD-26, AD-8)

## Notes

- Decision (2026-12-26 (auto), Sofia): przy nauce jednej funkcji „Ten już działa” i cisza kończą naukę, bo nie ma następnego kroku (UX-43). Po „Ten już działa” nie ma tekstu „Przyciski bez zmian”.
- Decision (2026-12-26 (auto), Sofia): dialog przywracania mówi „Przywrócić standardowe przyciski? Nauczone przyciski przestaną działać.” [Anuluj] [Przywróć]; po angielsku „Restore the standard buttons? Learned buttons will stop working.” [Cancel] [Restore] (UX-41).
- Ryzyko wysokie: zła mapa może odciąć sterowanie. Dodatkowe sprawdzenie: test, który po każdej ścieżce nauki (także przerwanej) przechodzi ekran ustawień samą mapą bazową.
- Drugi pilot działa bez osobnego kodu (AD-28). Gdy epika musi zmaleć, odpada tylko dowód z drugim urządzeniem.
