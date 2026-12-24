# Sonda kafelków na UM760: instrukcja

Skrypt `tools/probe-tiles.ps1` zbiera fakty o oknach strony WWW i programu ze Sklepu, których potrzebuje zespół. Uruchamiasz go Ty, raz, na UM760. Zajmuje to 1–2 minuty.

Skrypt otwiera stronę testową z dysku w Edge z nowym, pustym profilem i jeden program ze Sklepu (domyślnie Kalkulator). Nie używa konta Netflix ani profili MediaStation. Nie czyta tytułów okien. Zatrzymuje tylko procesy, które sam uruchomił, i usuwa tylko swój folder tymczasowy.

## 1. Warunki

- Na UM760 jest cały folder `tools` z repo.
- Jest Node 22 lub nowszy. Sprawdź to komendą `node --version`.
- Przy UM760 jest klawiatura.
- Używasz zwykłej konsoli PowerShell, nie konsoli administratora.
- Kalkulator jest zamknięty.

Najlepiej uruchom tę sondę zaraz po sondzie Moonlight. MediaStation jest wtedy już zamknięta. Edge, którego używasz sam, może działać.

## 2. Zamknij MediaStation

W konsoli wpisz po kolei:

```powershell
Stop-ScheduledTask -TaskName MediaStation
taskkill /IM MediaStation.exe
```

Gdy proces MediaStation dalej działa, wpisz:

```powershell
Stop-Process -Name MediaStation
```

## 3. Uruchom sondę

Przejdź do folderu, w którym jest folder `tools`, i wpisz:

```powershell
powershell -NoProfile -ExecutionPolicy Bypass -File tools/probe-tiles.ps1 -Manual
```

Bez `-Manual` skrypt nic nie robi i kończy się linią `not-under-runner`. Skrypt nie zadaje pytań.

## 4. Co widać na ekranie

Po kolei:

1. Strona testowa na pełnym ekranie (`MediaStation probe page, document 1`).
2. Druga strona (`document 2`) i powrót do pierwszej.
3. Nowa karta (`document 3`).
4. Małe okno (`document 4`), które robi się duże.
5. Nowe strony zamykają się.
6. Kalkulator.

Wszystko zamyka się samo po 1–2 minutach. Nie dotykaj w tym czasie klawiatury ani myszy. Konsola pokazuje, który krok biegnie.

Coś z tej listy może się nie pokazać. To też jest wynik: nie uruchamiaj sondy jeszcze raz z tego powodu.

## 5. Przerwanie

Naciśnij Alt+Tab, żeby wrócić do konsoli, i Ctrl+C. Sonda wtedy sprząta, ale nie zapisuje raportu.

Nie zamykaj okna konsoli w trakcie: sprzątanie wtedy nie biegnie. Gdy tak się stanie, zamknij stronę testową przez Alt+F4, zamknij Kalkulator (albo program z `-StoreApp`) i usuń folder `%TEMP%\probe-tiles-*`.

## 6. Gdy nie ma Kalkulatora

Wybierz inny program ze Sklepu. Listę z identyfikatorami pokazuje komenda:

```powershell
Get-StartApps | Where-Object AppID -like '*!*'
```

Podaj identyfikator z kolumny `AppID`, na przykład:

```powershell
powershell -NoProfile -ExecutionPolicy Bypass -File tools/probe-tiles.ps1 -Manual -StoreApp 'Microsoft.WindowsCalculator_8wekyb3d8bbwe!App'
```

Identyfikator programu trafia do raportu dosłownie.

## 7. Raport

Na końcu skrypt pisze osiem linii `STEP` i linię `VERDICT`. W linii `VERDICT` jest ścieżka raportu. Domyślnie to:

```
%LOCALAPPDATA%\MediaStation\logs\tiles-probe-<data>\tiles-probe-report.json
```

## 8. Co oddać zespołowi

- Oddaj tylko plik `tiles-probe-report.json`.
- Nie oddawaj tekstu z konsoli. Konsola pokazuje ścieżkę z Twoją nazwą użytkownika.
- Przed oddaniem otwórz plik i przejrzyj go. Zamiast identyfikatorów okien i stron są w nim znaczniki, na przykład `<window-1>` albo `<target-1>`.

## 9. Wróć do MediaStation

```powershell
Start-ScheduledTask -TaskName MediaStation
```

## Kody zakończenia

| Kod | Znaczenie | Co zrobić |
| --- | --- | --- |
| 0 | Wszystkie fakty są zebrane (8 linii `STEP ... PASS`). | Oddaj raport. |
| 1 | Część faktów nie jest zebrana (linie `STEP ... FAIL`) albo raport miałby dane osobowe (`PROBLEM leak at ...`). | Gdy jest raport, oddaj go. Gdy jest `PROBLEM leak`, raport nie powstał: napisz zespołowi linie `PROBLEM leak`. Gdy jest `VERDICT no report.`, raportu nie ma: napisz zespołowi linie `PROBLEM`. |
| 2 | Sonda nie mogła biec. Powód jest w linii `VERDICT`. | Usuń powód i uruchom sondę jeszcze raz. |

Gdy jest `STEP cleanup FAIL`, sprawdź ekran: zamknij stronę testową przez Alt+F4 i program ze Sklepu, gdy są otwarte. Gdy jest linia `PROBLEM the temporary folder stays`, usuń folder `%TEMP%\probe-tiles-*`.

Powody przy kodzie 2:

- `not-under-runner`: w komendzie brakuje `-Manual`.
- `busy`: działa MediaStation (punkt 2) albo program ze Sklepu jest już otwarty. Zamknij je.
- `no-hardware:edge`: nie ma Microsoft Edge.
- `no-hardware:node`: nie ma Node 22 lub nowszego.
- `lock`: trwa żywy bieg testów na tym komputerze. Poczekaj, aż się skończy.

Gdy trwa żywy bieg, konsola pokazuje `foreground.lock is held by the live run; waiting`. Sonda czeka wtedy do 4 godzin i nic nie otwiera. Możesz ją przerwać przez Ctrl+C i uruchomić później.
