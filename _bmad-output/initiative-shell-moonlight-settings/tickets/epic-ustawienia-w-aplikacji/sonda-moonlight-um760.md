# Sonda Moonlight na UM760: instrukcja

Skrypt `tools/probe-moonlight.ps1` zbiera fakty o kliencie Moonlight, których potrzebuje zespół. Uruchamiasz go Ty, raz, na UM760. Zajmuje to ok. 10 minut.

Skrypt tylko czyta. Nie zapisuje niczego w danych Moonlight i nie paruje. Klienta uruchamia tylko komendami `list` i `stream`. Zatrzymuje tylko procesy, które sam uruchomił. Nie czyta danych Twojego klucza klienta.

## 1. Warunki

- Komputer z Vibepollo jest włączony i sparowany z Moonlight na UM760.
- Na tym komputerze jest gra, którą możesz włączać i zamykać.
- Przed pierwszym startem na tym komputerze nie działa żadna gra uruchomiona przez Vibepollo.
- Przy UM760 jest klawiatura.
- Używasz zwykłej konsoli PowerShell, nie konsoli administratora.
- Pliki `tools/probe-moonlight.ps1` i `tools/MediaStation.Checks.psm1` leżą w jednym folderze `tools`. Weź je z repo na UM760 albo skopiuj oba. Nic więcej nie potrzeba.

## 2. Zamknij MediaStation i Moonlight

W konsoli wpisz po kolei:

```powershell
Stop-ScheduledTask -TaskName MediaStation
taskkill /IM MediaStation.exe
```

Gdy proces MediaStation dalej działa, wpisz:

```powershell
Stop-Process -Name MediaStation
```

Zamknij też okno Moonlight, jeśli jest otwarte.

## 3. Uruchom sondę

Przejdź do folderu, w którym jest folder `tools`, i wpisz:

```powershell
powershell -NoProfile -ExecutionPolicy Bypass -File tools/probe-moonlight.ps1 -Manual
```

Bez `-Manual` skrypt nic nie robi i kończy się linią `not-under-runner`.

## 4. Pytania skryptu

Skrypt pisze po angielsku. Na każde pytanie odpowiadasz i naciskasz Enter. Część pytań pojawia się tylko czasem.

| Pytanie na ekranie | Kiedy | Co odpowiedzieć |
| --- | --- | --- |
| `Host number` | Moonlight zna więcej niż jeden komputer. | Numer komputera z Vibepollo z listy powyżej. |
| `Host name or IP address (empty to stop)` | Sonda nie znalazła komputerów w Moonlight. | Nazwę albo adres IP komputera z Vibepollo. Sam Enter kończy sondę. |
| `Game number` | Lista ma więcej niż jedną grę. | Numer gry, którą będziesz uruchamiać. |
| `Game name exactly as in Moonlight (empty to stop)` | Moonlight nie oddał listy gier. | Nazwę gry dokładnie tak, jak pokazuje ją Moonlight. Sam Enter pomija starty. |
| `Press Enter to start, or type q to stop` | Przed każdym startem. | Sam Enter, gdy chcesz zacząć. `q`, gdy chcesz przerwać serię. |
| `What happened? 1 = I disconnected, 2 = I quit the game, 3 = the game never appeared, 4 = something else` | Po każdym starcie. | `1`: rozłączyłaś lub rozłączyłeś się skrótem. `2`: zamknęłaś lub zamknąłeś grę w grze. `3`: gra się nie pokazała. `4`: coś innego. |

## 5. Pięć startów

Przed każdym startem skrypt pisze, co zrobić. Graj ok. 30 sekund.

| Start | Co zrobić w grze | Typowa odpowiedź |
| --- | --- | --- |
| 1 | Rozłącz skrótem Ctrl+Alt+Shift+Q. Gra na komputerze działa dalej. | `1` |
| 2 | Wracasz do gry. Rozłącz skrótem Ctrl+Alt+Shift+Q. | `1` |
| 3 | Wracasz do gry. Zamknij grę z jej menu. | `2` |
| 4 | Gra startuje od nowa. Rozłącz skrótem Ctrl+Alt+Shift+Q. | `1` |
| 5 | Wracasz do gry. Zamknij grę z jej menu. | `2` |

Po starcie 5 gra na komputerze nie działa.

Żeby przerwać serię, wpisz `q` przed następnym startem. Nie używaj Ctrl+C: skrypt nie zapisze wtedy raportu.

Gdy po zamknięciu gry okno Moonlight zostaje otwarte, na przykład z komunikatem, zamknij je.

Gdy gra się nie pokaże, skrypt po 45 sekundach napisze `No stream window after 45 s. If Moonlight shows a message, close it. Waiting for the client to end.` Zamknij komunikat Moonlight i odpowiedz `3`. To ważny wynik, bo sprawdza znany błąd Moonlight (#2039). Nie powtarzaj startu.

Gdy klient nie skończy się przez 10 minut, skrypt sam go zatrzyma.

## 6. Raport

Na końcu skrypt pisze linie `STEP` i linię `VERDICT`. W linii `VERDICT` jest ścieżka raportu. Domyślnie to:

```
%LOCALAPPDATA%\MediaStation\logs\moonlight-probe-<data>\moonlight-probe-report.json
```

## 7. Co oddać zespołowi

- Oddaj tylko plik `moonlight-probe-report.json`.
- Nie oddawaj tekstu z konsoli. Konsola pokazuje nazwy komputerów i gier.
- Przed oddaniem otwórz plik i przejrzyj go. Zamiast nazw, adresów, uuid i certyfikatów są w nim znaczniki, na przykład `<host-1>` albo `<game-1>`.

## 8. Wróć do MediaStation

```powershell
Start-ScheduledTask -TaskName MediaStation
```

## Kody zakończenia

| Kod | Znaczenie | Co zrobić |
| --- | --- | --- |
| 0 | Wszystkie fakty są zebrane. | Oddaj raport. |
| 1 | Część faktów nie jest zebrana (linie `STEP ... FAIL`) albo raport miałby dane osobowe (`PROBLEM leak at ...`). | Gdy jest raport, oddaj go. Gdy jest `PROBLEM leak`, raport nie powstał: napisz zespołowi linie `PROBLEM leak`. Gdy jest `VERDICT no report.`, raportu nie ma: napisz zespołowi linie `PROBLEM`. |
| 2 | Sonda nie mogła biec. Powód jest w linii `VERDICT`. | Usuń powód i uruchom sondę jeszcze raz. |

Powody przy kodzie 2:

- `not-under-runner`: w komendzie brakuje `-Manual`.
- `busy`: działa MediaStation albo Moonlight. Zamknij je (punkt 2).
- `no-hardware:moonlight-client`: nie ma `Moonlight.exe`.
- `no-hardware:moonlight-host`: komputer z Vibepollo nie odpowiada. Włącz go i sprawdź sieć.
- `lock`: trwa żywy bieg testów na tym komputerze. Poczekaj, aż się skończy.
