# Walidacja (`bmad-architecture`, update, potem validate): D1 retro epic-daily-use i R2 retro epic-netflix-player

- Data: 2026-11-30 (auto). Winston, tryb headless.
- Maszyna: UM760 (MEDIASTATION, F7BSI, EliteMini Series). Sprawdziłem ją poleceniem z AGENTS.md.
- Bez aplikacji, Edge, testów i kontroli na żywo (`live_checks = false`).

## Zakres

- Spine `architecture-mediastation.md`: AD-2 (proces `--supervise`), AD-7 (fakt `ringRecovered` i wiersz tabeli komunikatów), AD-9 („Zmiana ekranu”), AD-13 („Hotfix drivera”, kierunek „Logi”: pole `pid` w kopercie), AD-15 („Zmiana ekranu”), AD-17 (`Prevents`, „Pobranie wyprzedza sprawdzenie”, główne zdanie handoffu, „Start poza jobem zadania”, nowy punkt „Łańcuch czekających supervisorów”, „Odczyt” pliku próby, reguła sprzątania), tabela Deferred.
- Rejestr `deferred-work.md` (CRLF zachowany): DW-40, DW-356, DW-392, DW-397, nowe DW-401 i DW-402.
- Wejścia: retro epic-daily-use (A4b, B10, B11, B16, B21, D1), wynik Q2 odbioru epic-daily-use (2026-11-30), retro epic-netflix-player (R2, A5c, A2a), `EXPERIENCE.md`.
- Recenzje: `review-rubric-d1.md`, `review-reality-d1.md`, `review-adversary-d1.md`. Lint: 56 ustaleń `placeholder`, wszystkie to notacja pól logu (`{showId}`, `{error}`), jak przed zmianą (53).

## Werdykt

Recenzje dały razem 0 krytycznych, 3 wysokie, 13 średnich i 26 niskich ustaleń (z powtórzeniami między soczewkami). Każde wysokie i średnie ma poprawkę w tekście albo właściciela w rejestrze. Decyzja zostaje: łańcuch czekających supervisorów jest regułą AD-17 bez zmiany kodu, a breakaway zostaje pierwszą próbą. Spine ratyfikuje kod: nazwy i pola wpisów sprawdziły dwie soczewki w kodzie.

## Decyzja D1 (DW-392, DW-397 B11)

- Droga z odmową breakaway to droga każdej aktualizacji z zadania na UM760 (Q2: `win32Error: 5`). Ogniwo czeka na następcę i kończy się jego kodem.
- Granica: koniec sesji Windows. W MVP nie ma limitu liczby ogniw (limit blokuje przycisk albo wymaga ekranu, którego EXPERIENCE nie zna).
- Przesłanka DW-356 (koniec procesu zadania kończy procesy joba) jest niesprawdzona. Łańcuch jest bezpieczny przy obu odpowiedziach. Pomiar i dalsza decyzja: DW-401 (`backlog po MVP`).
- DW-392: `low`, `backlog po MVP`. Gałąź `breakaway: true` w jobie nie ma dziś drogi. Warunek powrotu potrzebuje pola `inJob` (DW-401).

## Ustalenia i ich los

| Źródło | Ustalenie | Los |
| --- | --- | --- |
| reality H1, adversary H1 (wysokie) | Kontrole z zadania testowego są w jobie; `check-supervise.ps1` i `check-update.ps1` dzielą log po kolejności i od 14.2 mylą przebiegi | Poprawione zdanie „Breakaway zostaje pierwszą próbą”; nowy punkt „Kontrole i odbiór”; kierunek AD-13 (pole `pid` w kopercie); nowy DW-402 |
| adversary H2 (wysokie) | „Korzeń przejmuje czekanie” nie jest zgodne między wersjami; supervisor nie wie, czy jest korzeniem | „Dalszy krok (DW-401)”: potwierdzenie przejęcia przez korzeń, pid poprzednika, pomiar zabicia i zwykłego końca korzenia; wiersz Deferred |
| reality M1, rubric M4, adversary H3 | Rola ogniwa zapisana jako fakt; koniec sesji z kilkoma procesami `0x3FF` | Punkt „Przesłanka (niesprawdzona)”; punkt „Koniec sesji z łańcuchem” (ryzyko przyjęte, kierunek `0x100` w DW-401) |
| rubric M1 | `Prevents` obiecuje granicę | `Prevents`: „bez zapisanej granicy, kosztu i właściciela”; „Granica”: uśpienie nie kończy sesji, łańcuch może trwać dni; jak zmierzyć długość |
| rubric M2 | AD-2, główne zdanie handoffu i sprzątanie znają jednego supervisora | Poprawione AD-2, zdanie handoffu i reguła sprzątania |
| rubric M3 | Droga zmiany ekranu omija Orchestratora bez nazwanego wyjątku | AD-15 „Droga bez Orchestratora” (wyjątek od AD-3 z granicą); AD-9 odsyła do niego |
| rubric M5, adversary H11, reality L1 | `displayChanged` jako wyrocznia, „seria” bez definicji, powód warunku „zawiera” | AD-15 „Seria i odbiór” (odstęp < 5 s, najwyższy `seq`, porównanie z ekranem); nowy powód „zawiera” |
| rubric M6, adversary H7 | Warunek powrotu DW-392 niewidoczny w logu; `breakaway: true` także poza jobem | Zdanie w AD-17; pole `inJob` i flagi joba w DW-401; DW-392 Update |
| reality M2 | `shellDpi` nie pokazuje zmiany skali (`SYSTEM_AWARE`) | Definicja pola w AD-15; `monitorDpi` jako możliwa poprawka (DW-40) |
| reality M3 | Zdarzenie po wyłączeniu TV niezmierzone | AD-15: zapisane jako niezmierzone; DW-40: brak wpisu to też wynik |
| adversary H4 | Updater proponuje wersję z katalogu ogniwa (`versionDirBusy`) | AD-17 „Updater a katalog ogniwa” (ryzyko przyjęte); naprawa w DW-401 |
| adversary H5 | Błąd czekania kończy ogniwo; koniec czekania bez wpisu | AD-17 „Koniec czekania” opisuje stan; kierunek naprawy w DW-397 (B10) |
| adversary H6 | Wpisy bez `pid` procesu, który pisze | Kierunek w AD-13 „Logi”; buduje DW-402 |
| adversary H8, rubric L5 | Kody wyjścia łańcucha | „Koniec czekania”: kod pierwszego ogniwa, przy końcu sesji 0 z WPF |
| adversary H9, rubric L4, reality L5, L6 | Rollback i `--apply-version` też dodają ogniwo; sprzątanie zostawia poprzednią i wyższe | „Długość” i „Granica” |
| adversary H10 | `oskRepositioned` bez prostokąta i `seq` | AD-9: położenie OSK odbiór sprawdza na ekranie; poprawka w DW-40, gdy odbiór jej potrzebuje |
| rubric L1, L2, reality L2, L3 | Kształt `foreground`, `seq` jako numer wpisu, nienazwane porażki | AD-15 „Pola” i „Porażki”; AD-9 `oskCommandFailed` |
| rubric L3, reality L9 | AD-7: wiersz tabeli i powód w zdaniu „zbudowane, ticket 13.13” | Poprawione oba; zdanie powtórzone usunięte |
| rubric L6, reality L4 | Updater: brzmienie „naraz”; okno wyścigu przed `UpdateAvailable` | Poprawione brzmienie; okno wyścigu jako ryzyko przyjęte (plan 14.5) |
| rubric L7, adversary H12 | AD-13: „build z `master`” | Pakiet całego produktu z `master`, nigdy sam page bundle |
| reality L7, L8 | Źródła o Task Scheduler; droga `Win32_Process.Create` | Źródła (Mozilla, Chromium) w „Start poza jobem zadania”; `Win32_Process.Create` w „Odrzucone” |
| rubric L8 | Waga DW-401; pomiar zabicia korzenia na instalacji użytkownika | DW-401: uzasadnienie wagi; zabicie korzenia tylko w zadaniu testowym albo w odbiorze z użytkownikiem |
| rubric L9 | Przyszły protokół a wersje sprzed niego | Wiersz Deferred i „Dalszy krok” |
| rubric L10 | P6 i dwie propozycje rekordów decyzji z R2 | Poza tym briefem: Open w handoffie (Initiative Lead) |
| rubric L11 | Długie zdania | Punkty AD-15 jako lista pól; zdania łańcucha skrócone |

## Zgodność z EXPERIENCE i innymi AD

- EXPERIENCE: „żywe aplikacje zostają w tle” po aktualizacji to skutek drogi z odmową (Q2). Przycisk, copy „Nie udało się pobrać…” i linia po rollbacku bez zmian. „Updater a katalog ogniwa” to ryzyko przyjęte, w którym copy obiecuje skuteczne OK; naprawa w DW-401.
- AD-2: zna kilka procesów `--supervise`. AD-3: wyjątek zmiany ekranu nazwany i ograniczony w AD-15. AD-4: reporter to kod App, nie wykonawca. AD-10: adopcja bez zmian. AD-13: kierunek pola `pid` jest addytywny. AD-15: WindowManager zostaje jedynym właścicielem widoczności, Z-order i foreground. AD-16: `ringRecovered` i `repeat` tylko z wydaniem Core. AD-17: łańcuch zestawiony z „Kolejność zamykania”, „Anulowane zamknięcie”, plikiem próby, listą odrzuconych i sprzątaniem.

## Otwarte

1. Przesłanka DW-356 i koszt ogniwa: DW-401 (`backlog po MVP`).
2. Kontrole `check-supervise.ps1` i `check-update.ps1`: DW-402, przed pierwszym biegiem po `live_checks = true`.
3. Czy wyłączenie TV daje `DisplaySettingsChanged`: DW-40.
4. P6 i dwie propozycje rekordów decyzji z retro epic-netflix-player R2: decyzja Initiative Leada.
