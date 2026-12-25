---
epic: release-0.4.0-dev.4
type: acceptance-plan
machine: UM760
base_head: e3d56852
created: 2026-12-25
status: planned
mode: quick
---

# Odbiór wersji 0.4.0-dev.4 na UM760

Jedno posiedzenie dla całej kolejki dowozów od `v0.3.0` do commita `e3d56852`: 25 merge'y produktu, 33 tickety. Czas: ok. **45–55 minut** (aktualizacja ok. 10 min, punkty Q ok. 35–40 min). Sondy na końcu to dodatkowe 15 minut, a powrót do 0.3.0 to 5 minut.

Przygotowano 2026-12-25 na ALDER. Nikt nie uruchomił tej wersji na żywo: dowodem agentów są tylko testy.

Jak odpowiadasz: napisz, które punkty Q działają, a które nie (i co widzisz). Napisz też, czy przyjmujesz sekcję M i czy decyzje „(auto)” zostają.

## Co przyjmujesz

- Ekran „Ustawienia” obsługiwany samym pilotem: ukrywanie, pokazywanie, kolejność i nazwy kafelków.
- Imię w powitaniu, język i start z Windows zmieniane w aplikacji, bez edycji plików.
- Aktualizacja z 0.3.0 nie zmienia twojego domu: imię, język, kafelki i logowanie do Netflixa zostają.
- MediaStation startuje także bez plików technicznych.
- Netflix i Moonlight działają jak przedtem.

## Instalacja

Wersja `0.4.0-dev.4` to prerelease na GitHubie (tag `v0.4.0-dev.4` na `e3d56852`). Aktualizujesz ją przyciskiem w aplikacji. Nic nie kopiujesz z ALDER.

Druga droga: pobierz `MediaStation-0.4.0-dev.4-win-x64.zip` z GitHub Release i przy zatrzymanej aplikacji uruchom `install.ps1 -Package <zip>`.

Zanim zaczniesz, sprawdź na stronie GitHub Releases, że `v0.4.0-dev.4` istnieje i ma dwa pliki: zip i `.sha256`.

Wszystkie polecenia uruchamiasz w zwykłej konsoli PowerShell, nie jako administrator.

### 1. Kopia i pliki na powrót

Zrób kopię ustawień **przed** jakąkolwiek zmianą. Folder `C:\odbior\config-0.3.0` nie może jeszcze istnieć. Pobierz też od razu pliki na powrót do 0.3.0.

```powershell
New-Item -ItemType Directory -Force C:\odbior | Out-Null
Copy-Item -Recurse "$env:LOCALAPPDATA\MediaStation\config" C:\odbior\config-0.3.0
Get-ChildItem C:\odbior\config-0.3.0
$ProgressPreference = 'SilentlyContinue'
Invoke-WebRequest https://raw.githubusercontent.com/fpiechowski/mediastation/v0.3.0/tools/install.ps1 -OutFile C:\odbior\install.ps1
Invoke-WebRequest https://github.com/fpiechowski/mediastation/releases/download/v0.3.0/MediaStation-0.3.0-win-x64.zip -OutFile C:\odbior\MediaStation-0.3.0-win-x64.zip
```

### 2. Włącz kanał `prerelease`

```powershell
notepad "$env:LOCALAPPDATA\MediaStation\config\settings.json"
```

W sekcji `"update"` zmień `"channel": "release"` na `"channel": "prerelease"`. Gdy sekcji `"update"` nie ma, dodaj po pierwszym znaku `{` linię `"update": { "channel": "prerelease" },`. Zapisz plik.

Zrób kopię zmienionego pliku i uruchom aplikację od nowa (kanał czyta się przy starcie):

```powershell
Copy-Item "$env:LOCALAPPDATA\MediaStation\config\settings.json" C:\odbior\settings-prerelease.json
Stop-ScheduledTask -TaskName MediaStation
Get-Process MediaStation -ErrorAction SilentlyContinue | Stop-Process -Force
Start-ScheduledTask -TaskName MediaStation
```

### 3. Zaktualizuj przyciskiem

Na ekranie głównym idź Górą do przycisku „Zaktualizuj” i naciśnij OK. Aplikacja pokazuje „Pobieram aktualizację…”, potem „Uruchamiam nową wersję…” i sama startuje od nowa.

Sprawdź wersję:

```powershell
(Get-Process MediaStation).Path | Sort-Object -Unique
```

Oczekiwane: ścieżka z folderem `\0.4.0-dev.4\`.

- Gdy przycisku nie ma: sprawdź, czy Release istnieje i czy plik `settings.json` ma `prerelease`. Potem uruchom aplikację od nowa albo użyj drugiej drogi.
- Gdy po aktualizacji wraca wersja 0.3.0, to automatyczny powrót po nieudanym starcie. Przerwij odbiór i podaj mi to. Aplikacja nie zaproponuje już tej wersji.

Sprawdź ustawienia nową wersją (punkt **Q1**):

```powershell
$exe = "$env:LOCALAPPDATA\Programs\MediaStation\0.4.0-dev.4\MediaStation.exe"
(& $exe --version | Out-String).Trim()
& $exe --check-config | Out-String
$LASTEXITCODE
```

Potem zrób Q2. Polecenie P1 na końcu przywraca kanał `release`.

### Powrót do 0.3.0

Zrób to po odbiorze, gdy nie chcesz zostać na wersji dev, albo od razu, gdy coś jest zepsute. Aktualizacja w aplikacji nie cofa wersji sama.

```powershell
Stop-ScheduledTask -TaskName MediaStation
Get-Process MediaStation -ErrorAction SilentlyContinue | Stop-Process -Force
Move-Item "$env:LOCALAPPDATA\MediaStation\config" C:\odbior\config-po-0.4
Copy-Item -Recurse C:\odbior\config-0.3.0 "$env:LOCALAPPDATA\MediaStation\config"
powershell -NoProfile -ExecutionPolicy Bypass -File C:\odbior\install.ps1 -Package C:\odbior\MediaStation-0.3.0-win-x64.zip
Start-ScheduledTask -TaskName MediaStation
```

Oczekiwane: `install: version 0.3.0 already installed ...` i działająca wersja 0.3.0. Twoje zmiany z 0.4.0 znikają razem z kopią. Gdy zostajesz na 0.4.0-dev.4, nie rób nic: na kanale `release` aplikacja zaproponuje dopiero wyższe wydanie.

## Czego nie licz jako błąd

- Stare ekrany i powitanie zostają po polsku także po wybraniu English. Tłumaczy je późniejsza epika.
- Menu aplikacji zamykasz tylko wyborem pozycji albo przyciskiem Wstecz. Naprawa jest już po `e3d56852`, więc nie ma jej w tej wersji.
- Ponowna instalacja przez `install.ps1` włącza z powrotem start z Windows (DW-597).
- Gdy ustawienia są już zamknięte, nieudany zapis nie pokazuje komunikatu.

## Szybki odbiór 2026-12-25, `e3d56852`, UM760

Idź po kolei.

| # | Funkcja | Jak ma działać | Jak sprawdzić | Done when |
|---|---|---|---|---|
| Q1 | Sprawdzenie ustawień bez uruchamiania (backlog-34) | Nowa wersja czyta twoje pliki i mówi, czy są dobre. Nie otwiera okna. | Polecenie `--check-config` z instalacji (krok 3). Oczekiwane: pierwsza linia `config ok: <folder>`, potem `0`. Linie `warning:` możesz mi podać. | Kod 0 |
| Q2 | Dom po aktualizacji jak przedtem (1.1) | Powitanie ma imię „Eliza”, teksty są po polsku, kafelki stoją jak przedtem, Netflix jest zalogowany. Twoje pliki techniczne mają tę samą treść. | Spójrz na ekran główny i otwórz Netflix. Wróć przyciskiem Home. Potem uruchom polecenia P1 i P1b. Oczekiwane: trzy razy `True`; jest `preferences.json` i folder `last-good`; P1b nic nie drukuje. | Dom bez zmian |
| Q3 | Ekran „Ustawienia” pilotem (1.5) | W prawym górnym rogu jest przycisk „Ustawienia”. Po lewej są sekcje „Kafelki” i „Ogólne” oraz pozycja „Ekran główny”. Strzałki, OK, Wstecz i Home wystarczą. Zawsze widać jeden fokus. | Na ekranie głównym idź Górą do „Ustawienia” i naciśnij OK. Przejdź po sekcjach i wejdź w kafelek. Wróć Wstecz po jednym poziomie. Wejdź jeszcze raz i naciśnij Home. Popatrz z kanapy, czy tekst na telewizorze jest ostry i nieucięty. | Wejście i wyjście samym pilotem |
| Q4 | Ukrywanie i pokazywanie kafelka (1.5) | Ukryty kafelek znika od razu, bez restartu. Gdy aplikacja działa w tle, dialog pyta o zamknięcie. Pulpit Windows nie miga. | Otwórz Netflix i wróć przyciskiem Home. Ustawienia → Kafelki → Netflix → „Pokazuj na ekranie głównym”. W dialogu „Ukryć kafelek?” wybierz „Anuluj”, potem powtórz i wybierz „Ukryj kafelek”. Sprawdź ekran główny. Pokaż kafelek z powrotem. | Kafelek znika i wraca; Netflix się zamyka |
| Q5 | Kolejność kafelków (1.6) | Kafelek przesuwasz Górą i Dołem w jego zakładce. OK odkłada, Wstecz cofa. Ekran główny ma nową kolejność od razu. | Weź zakładkę z co najmniej dwoma kafelkami (gdy takiej nie ma, napisz `n/a`). Ustawienia → Kafelki → kafelek → „Zmień kolejność”. Przesuń i naciśnij Wstecz: kolejność jest stara. Przesuń i naciśnij OK: „Zapisano” i nowa kolejność na ekranie głównym. | Nowa kolejność bez restartu |
| Q6 | Pisanie z pilota: imię i nazwa kafelka (1.7) | Otwiera się klawiatura ekranowa. „Gotowe” zapisuje, Wstecz cofa. Puste imię daje samą porę dnia, bez kółka z literą. Fizyczna klawiatura też pisze w polu. | Ustawienia → Ogólne → „Imię w powitaniu”. Wpisz inne imię pilotem, „Gotowe”. Potem zacznij zmianę i naciśnij Wstecz. Usuń imię całkiem i sprawdź powitanie. Wpisz „Eliza” fizyczną klawiaturą. Na koniec: Kafelki → kafelek → „Nazwa”, zmień i przywróć. | Zmiany widać od razu; klawiatura nie zasłania edytowanego wiersza i jest ostra |
| Q7 | Język (1.8) | Masz wybór „Jak w Windows”, „Polski” i „English”. Ustawienia i klawiatura zmieniają język od razu. | Ustawienia → Ogólne → „Język” → „English”. Otwórz klawiaturę ekranową na dowolnym polu i wyjdź Wstecz. Wróć do „Polski”. | Zmiana bez zamykania ustawień |
| Q8 | Zegar 12/24 h (1.9) | Zegar MediaStation przechodzi na format z Windows bez restartu. | Na klawiaturze: Win+R, `intl.cpl`, zmień „Godzina krótka” na `h:mm tt`, „Zastosuj”. Wróć do MediaStation i spójrz na zegar. Oczekiwane: `AM` albo `PM`. Przywróć `HH:mm` i sprawdź jeszcze raz. | Zegar zmienia się w obie strony |
| Q9 | Start z Windows (1.8) i trwałość zmian | Po wyłączeniu MediaStation nie startuje z komputerem. Po włączeniu startuje. Zmiany z Q5 i Q6 zostają po restarcie. | Ustawienia → Ogólne → wyłącz „Uruchamiaj razem z Windows”. Uruchom komputer ponownie: aplikacja nie startuje. Uruchom ją poleceniem `Start-ScheduledTask -TaskName MediaStation`. Włącz przełącznik i uruchom komputer jeszcze raz: aplikacja startuje sama. Nie uruchamiaj w tym czasie `install.ps1`. | Oba restarty zgodne z przełącznikiem |
| Q10 | Klik jak OK (1.5) | Lewy klik na kafelku, przełączniku albo klawiszu ekranowym robi to samo co OK. Sam ruch wskaźnika nie przesuwa fokusu. Kursor znika po ok. 3 s. | Myszą (albo kursorem pilota) kliknij kafelek, wróć Home, kliknij przełącznik w Ustawieniach (i przywróć go) oraz kilka klawiszy klawiatury ekranowej. | Klik działa; kursor znika |
| Q11 | Netflix jak przedtem (regresja po 1.7) | Chodzisz po wierszach, otwierasz tytuł, odtwarzasz i pauzujesz pilotem. Wstecz i Home działają. Klawiatura w wyszukiwarce wygląda i działa jak w 0.3.0. | Otwórz Netflix, przejdź po wierszach, włącz tytuł, pauza, Wstecz, Home, wróć do Netflixa. Otwórz wyszukiwarkę i wpisz dwie litery klawiaturą ekranową. | Bez różnic wobec 0.3.0 |
| Q12 | Moonlight jak przedtem | Kafelek otwiera Moonlight, a Home wraca do ekranu głównego. | Otwórz kafelek Moonlight (w Game) i wróć Home. Gdy host jest wyłączony, wystarczy okno Moonlight. | Otwiera się i wraca |
| Q13 | Start bez plików technicznych (1.4) | Pusty folder ustawień daje ekran główny z kafelkami Netflix i Moonlight, powitanie bez imienia i działający pilot. Netflix zostaje zalogowany. | Polecenie P2. Po sprawdzeniu przejdź pilotem po kafelkach i otwórz Netflix. Potem **koniecznie** polecenie P3. | Działa; po P3 wraca twój dom |

**P1** (po Q2):

```powershell
$now = "$env:LOCALAPPDATA\MediaStation\config"
foreach ($f in 'apps.json','input.json') { (Get-FileHash "$now\$f").Hash -eq (Get-FileHash "C:\odbior\config-0.3.0\$f").Hash }
(Get-FileHash "$now\settings.json").Hash -eq (Get-FileHash C:\odbior\settings-prerelease.json).Hash
Get-ChildItem $now
Copy-Item C:\odbior\config-0.3.0\settings.json "$now\settings.json"
```

Potem polecenie P1b. Uruchom je jeszcze raz po Q8:

```powershell
Get-ChildItem "$env:LOCALAPPDATA\MediaStation\logs\mediastation-*.jsonl" | Select-String 'preferencesWritesHeld|preferencesWriteFailed|regionChangeHandlerFailed'
```

P1b nic nie drukuje. Gdy drukuje, przekaż mi te linie.

**P2** (przed Q13):

```powershell
Stop-ScheduledTask -TaskName MediaStation
Get-Process MediaStation -ErrorAction SilentlyContinue | Stop-Process -Force
Rename-Item "$env:LOCALAPPDATA\MediaStation\config" config-z-odbioru
New-Item -ItemType Directory "$env:LOCALAPPDATA\MediaStation\config" | Out-Null
Start-ScheduledTask -TaskName MediaStation
```

**P3** (po Q13, przywraca twoje ustawienia). Uruchom tylko, gdy P2 przeszło bez błędu:

```powershell
if (Test-Path "$env:LOCALAPPDATA\MediaStation\config-z-odbioru") {
  Stop-ScheduledTask -TaskName MediaStation
  Get-Process MediaStation -ErrorAction SilentlyContinue | Stop-Process -Force
  Remove-Item -Recurse "$env:LOCALAPPDATA\MediaStation\config"
  Rename-Item "$env:LOCALAPPDATA\MediaStation\config-z-odbioru" config
  Start-ScheduledTask -TaskName MediaStation
}
```

## M: tickety bez nic do klikania

Te tickety zmieniają testy, narzędzia albo wnętrze kodu. Nie widać ich w aplikacji. Odpowiedz jednym zdaniem: „przyjmuję M”.

Dowód maszynowy: bramka ostatniego merge'a (ticket 1.9, ALDER, 2026-12-25) ma `GATE PASS`, `DOTNET passed=6874 failed=0` (110 testów pulpitu pominiętych z założenia), `MAP covered=33 live-only=263 gap=0`. Po tym merge'u do `e3d56852` zmieniły się tylko pliki w `_bmad-output`. Na GitHubie bieg CI `51779111288` sprawdza `e3d56852` (przy pisaniu planu jeszcze trwał). Wynik: `gh run view 51779111288` albo zakładka Actions.

| Grupa | Tickety | Co to jest |
|---|---|---|
| Testy stron Netflixa w Edge bez okna | 4.1, 4.3, 4.4, 4.5, 4.9, 4.11, 4.15, 4.18, 4.22, 4.23, 4.25, 4.26 | Testy i ich narzędzia. 4.1 przenosi też stałe komunikacji hosta ze stroną w jedno miejsce, bez zmiany zachowania (pilnuje tego także Q11). |
| Testy nadzorcy i Moonlight | 5.6, 5.9 | Kod aplikacji dostał tylko miejsce, w które wchodzi test. Wpis logu jest taki sam (Moonlight pilnuje także Q12). |
| Testy i narzędzia backlogu | 36, 49, 50, 51, 52, 53, 55, 56, 57, 58, 60 | Stabilność testów i skryptów sprawdzających. Jedyna zmiana w aplikacji: każda linia logu ma pole `pid`. |

## Decyzje (auto), które możesz cofnąć

Odpowiedz „zostają” albo podaj numer i co ma być inaczej.

| Nr | Decyzja (epika ustawień) |
|---|---|
| D1 | Nowy dom z choć jednym ręcznym plikiem technicznym dostaje „Eliza”, polski i zakończony kreator. |
| D2 | Gdy ustawienia są zamknięte, nieudany zapis nie daje komunikatu. |
| D3 | Zmiana żadnego ustawienia nie restartuje ekranu, choć cel inicjatywy na to pozwala. |
| D4 | Ekran błędu konfiguracji nie ma na razie przycisków. |
| D5 | Ticket 1.1 nie wychodzi w wydaniu bez 1.4. Gdy odrzucisz Q13, zatrzymujesz też 1.1. |

## Przy okazji (nieobowiązkowe): dwie sondy

Sondy zbierają fakty dla następnych epik. Nie zależą od wersji aplikacji i nie zmieniają werdyktów. Instrukcje: [sonda Moonlight](../initiative-shell-moonlight-settings/tickets/epic-ustawienia-w-aplikacji/sonda-moonlight-um760.md) (ok. 10 min, komputer z Vibepollo włączony) i [sonda kafelków](../initiative-shell-moonlight-settings/tickets/epic-ustawienia-w-aplikacji/sonda-kafelkow-um760.md) (1–2 min, Node 22 lub nowszy, Kalkulator zamknięty).

```powershell
Stop-ScheduledTask -TaskName MediaStation
Get-Process MediaStation -ErrorAction SilentlyContinue | Stop-Process -Force
Set-Location C:\odbior
powershell -NoProfile -ExecutionPolicy Bypass -File tools/probe-moonlight.ps1 -Manual
powershell -NoProfile -ExecutionPolicy Bypass -File tools/probe-tiles.ps1 -Manual
Start-ScheduledTask -TaskName MediaStation
```

Przed sondami skopiuj cały folder `tools` z repo na ALDER do `C:\odbior`.

Oddaj tylko dwa pliki raportów (`*-probe-report.json`).

## Stare plany odbioru: co nie jest potrzebne do tego wydania

Plany z [indeksu inicjatywy testów](../initiative-headless-tests/initiative-headless-tests-acceptance-index.md) i plan backlogu zostają bez zmian. **Żaden ich punkt nie jest potrzebny do wydania 0.4.0.** Zmiany tylko w testach i narzędziach wchodzą do wydania bez odbioru, a tickety produktu z tych planów mają wiersze w tym pliku. Stare plany dalej służą do zamknięcia tych epik.

| Plan | Tickety produktu w tym zakresie | Punkty |
|---|---|---|
| Epika 2 (bramka i CI), epika 3 (mapa pokrycia), epika 6 (żywy bieg), epika 7 (sonda dryfu) | żadnych | żaden punkt niepotrzebny |
| Epika 4 (kontrakt strony headless), Q1–Q9 | 12 ticketów z grupy M | żaden punkt niepotrzebny |
| Epika 5 (luki mapy), Q1–Q7 | 5.6, 5.9 (grupa M) | żaden punkt niepotrzebny |
| [Backlog 2026-12-23](../backlog/backlog-2026-12-23-acceptance.md), Q1–Q12 (tickety 29–48) | 34 (tu Q1), 36 (grupa M) | Q1–Q3 (29–31) to funkcje, które są już w wersji 0.3.0; Q4 pokrywa tu Q1; Q5–Q11 to testy i narzędzia |

Punkty o CI na GitHubie (epika 2 Q1, epika 4 Q6, epika 5 Q4) mają teraz bieg na `e3d56852`: `51779111288`. Te plany zostają bez zmian.

Uwaga: gdy później wypełnisz stary plan i dasz tam inny werdykt dla tego samego ticketu, liczy się nowszy wpis.

## Wyniki

| # | Wynik | Dowód |
|---|---|---|
| Q1 | | |
| Q2 | | |
| Q3 | | |
| Q4 | | |
| Q5 | | |
| Q6 | | |
| Q7 | | |
| Q8 | | |
| Q9 | | |
| Q10 | | |
| Q11 | | |
| Q12 | | |
| Q13 | | |

## Werdykty

Dwa ostatnie wiersze łączą merge zbiorczy dla `tools/release-manifest.ps1`. Wiersz łączący ma `accepted` tylko wtedy, gdy wszystkie jego tickety mają `accepted`.

| Tracker | Ticket | Werdykt | Podstawa |
|---|---|---|---|
| MED-187 | initiative-shell-moonlight-settings/epic-ustawienia-w-aplikacji/1.1 | not-tested | Q2 |
| MED-190 | initiative-shell-moonlight-settings/epic-ustawienia-w-aplikacji/1.4 | not-tested | Q13 |
| MED-191 | initiative-shell-moonlight-settings/epic-ustawienia-w-aplikacji/1.5 | not-tested | Q3, Q4, Q10 |
| MED-192 | initiative-shell-moonlight-settings/epic-ustawienia-w-aplikacji/1.6 | not-tested | Q5 |
| MED-193 | initiative-shell-moonlight-settings/epic-ustawienia-w-aplikacji/1.7 | not-tested | Q6, Q11 |
| MED-194 | initiative-shell-moonlight-settings/epic-ustawienia-w-aplikacji/1.8 | not-tested | Q7, Q9 |
| MED-203 | initiative-shell-moonlight-settings/epic-ustawienia-w-aplikacji/1.9 | not-tested | Q8 |
| MED-90 | backlog/backlog-34 | not-tested | Q1 |
| MED-73 | initiative-headless-tests/epic-kontrakt-strony-headless/4.1 | not-tested | M |
| MED-75 | initiative-headless-tests/epic-kontrakt-strony-headless/4.3 | not-tested | M |
| MED-76 | initiative-headless-tests/epic-kontrakt-strony-headless/4.4 | not-tested | M |
| MED-77 | initiative-headless-tests/epic-kontrakt-strony-headless/4.5 | not-tested | M |
| MED-81 | initiative-headless-tests/epic-kontrakt-strony-headless/4.9 | not-tested | M |
| MED-83 | initiative-headless-tests/epic-kontrakt-strony-headless/4.11 | not-tested | M |
| MED-87 | initiative-headless-tests/epic-kontrakt-strony-headless/4.15 | not-tested | M |
| MED-104 | initiative-headless-tests/epic-kontrakt-strony-headless/4.18 | not-tested | M |
| MED-107 | initiative-headless-tests/epic-kontrakt-strony-headless/4.22 | not-tested | M |
| MED-110 | initiative-headless-tests/epic-kontrakt-strony-headless/4.23 | not-tested | M |
| MED-111 | initiative-headless-tests/epic-kontrakt-strony-headless/4.25 | not-tested | M |
| MED-112 | initiative-headless-tests/epic-kontrakt-strony-headless/4.26 | not-tested | M |
| MED-99 | initiative-headless-tests/epic-luki-mapy/5.6 | not-tested | M |
| MED-134 | initiative-headless-tests/epic-luki-mapy/5.9 | not-tested | M |
| MED-146 | backlog/backlog-36 | not-tested | M |
| MED-164 | backlog/backlog-49 | not-tested | M |
| MED-172 | backlog/backlog-50 | not-tested | M |
| MED-165 | backlog/backlog-51 | not-tested | M |
| MED-166 | backlog/backlog-52 | not-tested | M |
| MED-167 | backlog/backlog-53 | not-tested | M |
| MED-168 | backlog/backlog-55 | not-tested | M |
| MED-169 | backlog/backlog-56 | not-tested | M |
| MED-173 | backlog/backlog-57 | not-tested | M |
| MED-170 | backlog/backlog-58 | not-tested | M |
| MED-171 | backlog/backlog-60 | not-tested | M |
| MED-164,MED-165,MED-166,MED-167,MED-168,MED-169,MED-170 | backlog/backlog-49,backlog/backlog-51,backlog/backlog-52,backlog/backlog-53,backlog/backlog-55,backlog/backlog-56,backlog/backlog-58 | not-tested | wiersz łączący: M |
| MED-172,MED-173,MED-171 | backlog/backlog-50,backlog/backlog-57,backlog/backlog-60 | not-tested | wiersz łączący: M |
