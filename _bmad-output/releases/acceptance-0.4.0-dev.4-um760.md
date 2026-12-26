---
epic: release-0.4.0-dev.4
type: acceptance-plan
machine: UM760
base_head: e3d56852
created: 2026-12-25
status: executed
mode: quick
verdict: accepted
---

# Odbiór zbiorczy na UM760: wszystko nieodebrane, wersja 0.4.0-dev.4

Jedno posiedzenie dla wszystkiego, co jest dowiezione do commita `e3d56852` i nie ma twojego „accepted”. Czas: ok. **75 minut** (instalacja ok. 10 min, punkty Q ok. 60 min, odpowiedź ok. 5 min). Sondy na końcu są nieobowiązkowe: ok. 15 minut.

Ten plik zastępuje wszystkie wcześniejsze plany odbioru. Nie otwieraj ich.

Zakres:

- epiki 2–7 inicjatywy „testy bez człowieka”,
- epika „ustawienia w aplikacji”,
- wszystkie zrobione tickety backlogu (1–4, 15, 21, 25–61).

Poza zakresem: epika „własne kafelki” nie jest skończona. Epika 1 testów i cała inicjatywa MVP mają już odbiór.

Przygotowano 2026-12-25 na ALDER. Nikt nie uruchomił tej wersji na żywo.

## Jak odpowiadasz

Jedna wiadomość wystarczy. Wzór:

> Q: wszystkie działają (albo: Q5 nie działa, bo …). M: przyjmuję (albo: bez M4). A: przyjmuję. D: zostają.

- **Q** to punkty do kliknięcia. Gdy punktu nie możesz zrobić (brak pilota albo hosta), napisz `n/a` i czy przyjmujesz go bez próby.
- **M** to grupy ticketów, których nie widać w aplikacji: M2, M3, M4, M5, M6, M7, MB.
- **A** to rzeczy przyjmowane bez próby na żywo: A1–A10.
- **D** to decyzje „(auto)”, które możesz cofnąć.

## Co przyjmujesz

| Zakres | Co musisz przyjąć |
|---|---|
| Ustawienia w aplikacji | Q2–Q10, Q15, Q16, MB (tylko 1.2, 1.3) |
| Zachowanie z backlogu | Q1, Q3, Q10–Q14 |
| Epika 2: bramka i CI | M2, A1, A2, A3 |
| Epika 3: mapa pokrycia | M3, A2 |
| Epika 4: testy stron Netflixa | M4, A2 |
| Epika 5: luki mapy | M5, A2 |
| Epika 6: żywy bieg | M6, A3, A4, A5, A6 |
| Epika 7: sonda dryfu | M7, A7, A8 |
| Reszta backlogu | MB, A9, A10 |

## Czerwone i niesprawdzone (przeczytaj przed odpowiedzią)

Żaden test, który agent uruchomił, nie jest czerwony. To są znane wady i braki w tej wersji:

- **DW-597 (medium):** ponowne uruchomienie `install.ps1` włącza z powrotem start z Windows.
- **DW-539 i DW-540 (medium):** dwa kroki żywych checków są znane jako czerwone i wyłączone z oceny (`check-osk-netflix` część F5, `check-netflix-dpad` krok 17).
- **DW-473 (medium):** nie wiadomo, czy w oknie tytułu Netflixa ramka może stanąć na złym przycisku. Sprawdzasz to w Q10.
- **DW-515 (medium):** haka klawiatury i myszy w skrypcie żywego biegu nikt nie sprawdził na pulpicie (A6).
- Menu aplikacji zamykasz tylko wyborem pozycji albo przyciskiem Wstecz. Naprawa jest już po `e3d56852`, więc nie ma jej w tej wersji.
- Otwarte wpisy o niskiej wadze, tylko w testach i narzędziach: DW-404, DW-408, DW-431, DW-477, DW-484, DW-557.
- 110 testów pulpitu i 8 przypadków pulpitu modułu checków nie biegło (A3).

## Przyjmujesz bez próby na żywo

| Nr | Czego nikt nie sprawdził | Dowód, który jest |
|---|---|---|
| A1 | Nikt nie sprawdził, że czerwony bieg na GitHubie zapisuje logi bramki jako artefakt. | Dwa biegi z 2026-12-12 miały `GATE FAIL` i były czerwone. Artefakt żyje 7 dni i już wygasł. |
| A2 | Nikt nie uruchomił bramki na UM760. | Bramka biegnie na ALDER i na GitHubie. |
| A3 | Nikt nie uruchomił testów pulpitu (otwierają okna i biorą fokus). | Testy bez pulpitu są zielone. |
| A4 | Żaden żywy bieg nigdy nie wystartował (`live_run = false`), więc żywe checki Netflixa nie mają wyniku dla tej wersji. | Self-testy skryptu biegu w bramce. |
| A5 | Nikt nie sprawdził, że tuż po naciśnięciu klawisza maszyna liczy się jako zajęta. | Testy reguły bezczynności. |
| A6 | Nikt nie sprawdził haka klawiatury i myszy skryptu biegu na pulpicie (DW-515). | Testy offsetów i flag bez pulpitu. |
| A7 | Nikt nie zmierzył ekranów Netflixa dla sondy dryfu. | Ocena na zapisanych stronach: 2 przypadki `PASS`. |
| A8 | Nikt nie zarejestrował nocnego zadania i nie przeszła żadna noc sondy. | Rejestracja bez okna godzin odmawia. Self-testy są zielone. |
| A9 | Nikt nie sprawdził układu ekranu przy skali 150% i 100% (backlog-27). | Ty sprawdzasz tylko 300% w Q3. |
| A10 | Nikt nie wypchnął złego tagu, żeby zobaczyć, że `release.yml` go zatrzyma (backlog-33). | Testy tekstu workflow w bramce. |

## Instalacja

Wersja `0.4.0-dev.4` to prerelease na GitHubie (tag `v0.4.0-dev.4` na `e3d56852`). Aktualizujesz ją przyciskiem w aplikacji. Nic nie kopiujesz z ALDER.

Druga droga: pobierz `MediaStation-0.4.0-dev.4-win-x64.zip` z GitHub Release i przy zatrzymanej aplikacji uruchom `install.ps1 -Package <zip>`.

Zanim zaczniesz, sprawdź na stronie GitHub Releases, że `v0.4.0-dev.4` istnieje i ma dwa pliki: zip i `.sha256`. Przy pisaniu planu (12:34 UTC) bieg `release` `51785812459` jeszcze trwał, więc wydania nie było.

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

Potem zrób Q2. Polecenie P1 pod tabelą przywraca kanał `release`.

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
- Krótki Home działa dopiero po puszczeniu przycisku (decyzja D6).
- Gdy ustawienia są już zamknięte, nieudany zapis nie pokazuje komunikatu (decyzja D2).

## Szybki odbiór 2026-12-25, `e3d56852`, UM760

Idź po kolei.

| # | Funkcja | Jak ma działać | Jak sprawdzić | Done when |
|---|---|---|---|---|
| Q1 | Aktualizacja i sprawdzenie ustawień (backlog-31, 34) | Aplikacja proponuje prerelease i instaluje je. Nowa wersja czyta twoje pliki i mówi, czy są dobre. | Kroki 1–3 instalacji i `--check-config`. Oczekiwane: pierwsza linia `config ok: <folder>`, potem `0`. Linie `warning:` możesz mi podać. | Wersja 0.4.0-dev.4, kod 0 |
| Q2 | Dom po aktualizacji jak przedtem (1.1) | Powitanie ma imię „Eliza”, teksty są po polsku, kafelki stoją jak przedtem, Netflix jest zalogowany. Twoje pliki techniczne mają tę samą treść. | Spójrz na ekran główny i otwórz Netflix. Wróć przyciskiem Home. Potem polecenia P1 i P1b. Oczekiwane: trzy razy `True`; jest `preferences.json` i folder `last-good`; P1b nic nie drukuje. | Dom bez zmian |
| Q3 | Ekran „Ustawienia” pilotem i ostrość (1.5, backlog-27) | W prawym górnym rogu jest „Ustawienia”. Po lewej są sekcje „Kafelki” i „Ogólne” oraz „Ekran główny”. Strzałki, OK, Wstecz i Home wystarczą. Zawsze widać jeden fokus. Na TV 4K przy 300% tekst jest ostry. | Idź Górą do „Ustawienia”, OK. Przejdź po sekcjach, wejdź w kafelek, wróć Wstecz po jednym poziomie. Wejdź jeszcze raz i naciśnij Home. Z kanapy popatrz na ekran główny i ustawienia. | Wejście i wyjście pilotem; tekst ostry i nieucięty |
| Q4 | Ukrywanie i pokazywanie kafelka (1.5) | Ukryty kafelek znika od razu. Gdy aplikacja działa w tle, dialog pyta o zamknięcie. Pulpit Windows nie miga. | Otwórz Netflix, wróć Home. Ustawienia → Kafelki → Netflix → „Pokazuj na ekranie głównym”. W dialogu „Ukryć kafelek?” wybierz „Anuluj”, powtórz i wybierz „Ukryj kafelek”. Potem pokaż kafelek z powrotem. | Kafelek znika i wraca; Netflix się zamyka |
| Q5 | Kolejność kafelków (1.6) | Kafelek przesuwasz Górą i Dołem w jego zakładce. OK odkłada, Wstecz cofa. | W zakładce z dwoma kafelkami (gdy takiej nie ma, `n/a`): Ustawienia → Kafelki → kafelek → „Zmień kolejność”. Przesuń, Wstecz: stara kolejność. Przesuń, OK: „Zapisano”. | Nowa kolejność bez restartu |
| Q6 | Pisanie z pilota (1.7) | Otwiera się klawiatura ekranowa. „Gotowe” zapisuje, Wstecz cofa. Puste imię daje samą porę dnia. Fizyczna klawiatura też pisze. | Ustawienia → Ogólne → „Imię w powitaniu”. Wpisz imię pilotem, „Gotowe”. Zacznij zmianę i naciśnij Wstecz. Usuń imię całkiem i sprawdź powitanie. Wpisz „Eliza” fizyczną klawiaturą. Zmień i przywróć „Nazwa” jednego kafelka. | Zmiany widać od razu; klawiatura nie zasłania wiersza |
| Q7 | Język (1.8) | Jest wybór „Jak w Windows”, „Polski”, „English”. Ustawienia i klawiatura zmieniają język od razu. | Ustawienia → Ogólne → „Język” → „English”. Otwórz klawiaturę na polu i wyjdź Wstecz. Wróć do „Polski”. | Zmiana bez zamykania ustawień |
| Q8 | Zegar 12/24 h (1.9) | Zegar przechodzi na format z Windows bez restartu. | Win+R, `intl.cpl`, „Godzina krótka” na `h:mm tt`, „Zastosuj”. Spójrz na zegar. Przywróć `HH:mm` i spójrz jeszcze raz. | Zegar zmienia się w obie strony |
| Q9 | Klik jak OK (1.5) | Lewy klik na kafelku, przełączniku i klawiszu ekranowym robi to co OK. Sam ruch wskaźnika nie przesuwa fokusu. Kursor znika po ok. 3 s. | Kliknij kafelek, wróć Home, kliknij przełącznik w Ustawieniach (i przywróć go) oraz kilka klawiszy klawiatury ekranowej. | Klik działa; kursor znika |
| Q10 | Netflix pilotem (1.7, backlog-25, 28) | Chodzisz po wierszach, otwierasz, odtwarzasz i pauzujesz. W oknie tytułu ramka stoi na „Odtwórz”. Nie ma paska przewijania. W pasku odtwarzacza są też −10 s i +10 s. | Otwórz Netflix, przejdź po wierszach, OK na tytule i bez innego klawisza zobacz ramkę (DW-473). Włącz film, ↓, → po kolei, OK na −10 s i +10 s, przytrzymaj OK na +10 s ok. 2 s. Spójrz na prawą krawędź. Wstecz, wyszukiwarka, dwie litery klawiaturą ekranową, Home, wróć do Netflixa. | Wszystko działa; powiedz, czy powtarzanie przy trzymanym OK ma zostać |
| Q11 | Zmiana profilu (backlog-26) | Ostatni cel paska Netflixa to ikona profilu. OK otwiera „Kto ogląda?”. Wstecz stamtąd wraca do MediaStation. | Na stronie głównej Netflixa: ↑, → aż na ikonę profilu, OK, wybierz profil. Potem jeszcze raz otwórz „Kto ogląda?” i naciśnij Wstecz. | Zmiana profilu samym pilotem |
| Q12 | Krótki i długi Home (backlog-29) | Krótki Home wraca do ekranu głównego. Home trzymany ok. 1 s otwiera menu Start Windows i nie wraca do MediaStation. | Pilot: krótki Home z Netflixa i z pulpitu. Potem przytrzymaj Home nad ekranem głównym i nad Netflixem. Bez pilota: `n/a`. | Oba zachowania |
| Q13 | Moonlight i kafelek „PC” (backlog-30) | Stary kafelek Moonlight działa jak przedtem. Kafelek „PC” (bez hosta i gry) otwiera listę hostów Moonlight. Home i powrót działają. | Otwórz swój kafelek Moonlight i wróć Home. Gdy nie masz kafelka „PC”, dodaj go poleceniem P2. Otwórz „PC”, uruchom stream, Home, wróć, zamknij stream, zamknij okno Moonlight. Potem P2b. Bez hosta wystarczy samo okno Moonlight. | Otwiera się i wraca |
| Q14 | Kalibracja przycisku Klawiatura (backlog-4) | Kalibracja z flagą zapisuje naciśnięty przycisk (z kopią `input.json.bak`). Bez naciśnięcia przez 60 s plik zostaje bez zmian. | Polecenie P3. Najpierw naciśnij przycisk, który ma być „Klawiatura”, potem nie naciskaj nic. Oczekiwane: `0`, potem `17`. | Kody 0 i 17 |
| Q15 | Start z Windows (1.8) | Po wyłączeniu MediaStation nie startuje z komputerem. Po włączeniu startuje. Zmiany z Q5 i Q6 zostają po restarcie. | Ustawienia → Ogólne → wyłącz „Uruchamiaj razem z Windows”, uruchom komputer ponownie. Potem `Start-ScheduledTask -TaskName MediaStation`, włącz przełącznik i uruchom komputer jeszcze raz. | Oba restarty zgodne z przełącznikiem |
| Q16 | Start bez plików technicznych (1.4) | Pusty folder ustawień daje ekran główny z Netflix i Moonlight, powitanie bez imienia i działający pilot. Netflix zostaje zalogowany. | Polecenie P4. Przejdź po kafelkach i otwórz Netflix. Potem **koniecznie** P4b. | Działa; po P4b wraca twój dom |

**P1** (w Q2):

```powershell
$now = "$env:LOCALAPPDATA\MediaStation\config"
foreach ($f in 'apps.json','input.json') { (Get-FileHash "$now\$f").Hash -eq (Get-FileHash "C:\odbior\config-0.3.0\$f").Hash }
(Get-FileHash "$now\settings.json").Hash -eq (Get-FileHash C:\odbior\settings-prerelease.json).Hash
Get-ChildItem $now
Copy-Item C:\odbior\config-0.3.0\settings.json "$now\settings.json"
```

**P1b** (w Q2 i jeszcze raz po Q8). Nic nie drukuje. Gdy drukuje, przekaż mi te linie:

```powershell
Get-ChildItem "$env:LOCALAPPDATA\MediaStation\logs\mediastation-*.jsonl" | Select-String 'preferencesWritesHeld|preferencesWriteFailed|regionChangeHandlerFailed'
```

**P2** (Q13, tylko gdy nie masz kafelka „PC”). W Notatniku dodaj na liście `apps` po przecinku wpis `{"type":"moonlight","id":"moonlight-pc","category":"game","title":"PC","icon":"pc.png"}` i zapisz. Potem uruchom aplikację od nowa trzema ostatnimi liniami z kroku 2.

```powershell
Copy-Item "$env:LOCALAPPDATA\MediaStation\config\apps.json" C:\odbior\apps-przed-pc.json
notepad "$env:LOCALAPPDATA\MediaStation\config\apps.json"
```

**P2b** (po Q13, tylko gdy było P2):

```powershell
Copy-Item C:\odbior\apps-przed-pc.json "$env:LOCALAPPDATA\MediaStation\config\apps.json"
```

**P3** (Q14):

```powershell
$exe = "$env:LOCALAPPDATA\Programs\MediaStation\0.4.0-dev.4\MediaStation.exe"
$in = "$env:LOCALAPPDATA\MediaStation\config\input.json"
Copy-Item $in C:\odbior\input-przed-kalibracja.json
Stop-ScheduledTask -TaskName MediaStation
Get-Process MediaStation -ErrorAction SilentlyContinue | Stop-Process -Force
foreach ($próba in 'naciśnij przycisk', 'nie naciskaj nic (60 s)') {
  Write-Host $próba
  $p = Start-Process $exe -ArgumentList '--calibrate-input', '--pick-keyboard' -PassThru
  $p.WaitForExit(); $p.ExitCode
}
Test-Path "$in.bak"
Copy-Item C:\odbior\input-przed-kalibracja.json $in
Start-ScheduledTask -TaskName MediaStation
```

**P4** (przed Q16):

```powershell
Stop-ScheduledTask -TaskName MediaStation
Get-Process MediaStation -ErrorAction SilentlyContinue | Stop-Process -Force
Rename-Item "$env:LOCALAPPDATA\MediaStation\config" config-z-odbioru
New-Item -ItemType Directory "$env:LOCALAPPDATA\MediaStation\config" | Out-Null
Start-ScheduledTask -TaskName MediaStation
```

**P4b** (po Q16, przywraca twoje ustawienia). Uruchom tylko, gdy P4 przeszło bez błędu:

```powershell
if (Test-Path "$env:LOCALAPPDATA\MediaStation\config-z-odbioru") {
  Stop-ScheduledTask -TaskName MediaStation
  Get-Process MediaStation -ErrorAction SilentlyContinue | Stop-Process -Force
  Remove-Item -Recurse "$env:LOCALAPPDATA\MediaStation\config"
  Rename-Item "$env:LOCALAPPDATA\MediaStation\config-z-odbioru" config
  Start-ScheduledTask -TaskName MediaStation
}
```

## M: grupy bez nic do klikania

Te tickety zmieniają testy, narzędzia albo wnętrze kodu. Nie widać ich w aplikacji. Nie musisz nic uruchamiać.

### Dowód maszynowy (wspólny)

- Bramka ostatniego merge'a (ticket 1.9, ALDER, 2026-12-25): `GATE PASS`. Testy .NET: 6874 zielonych, 0 czerwonych, 110 testów pulpitu poza biegiem. Testy w Edge bez okna: 144 zielone. Vitest: 2618. Node: 394. Self-testy: 5572. Mapa pokrycia: `covered=33 live-only=263 gap=0`. Po tym merge'u do `e3d56852` zmieniły się tylko pliki w `_bmad-output`.
- Bieg CI `51779111288` na GitHubie, commit `e3d56852`: **success** (12:33 UTC). Te same liczby: .NET 6874 i 0 czerwonych, Edge 144, Vitest 2618, Node 394, self-testy 5572, mapa `gap=0`.
- Sprawdzone dziś na ALDER na commicie `e3d56852`, przy `live_run = false`:
  - `live-run.ps1 -Trigger epic` i `-Trigger measure`: `REFUSED live-run-off`, kod 2, nie powstał folder raportów.
  - `live-run.ps1 -ShowPlan`: `PLAN invocations=35 run=33 skip=2 bad=0 l5=2`.
  - `register-drift-probe-task.ps1`: `REFUSED no-window`, kod 2, zadania `MediaStation-DriftProbe` nie ma.
  - Sonda Node uruchomiona bez skryptu biegu: `not-under-runner`, kod 2.
  - `live-run.ps1 -ProbeAssessCases`: 2 przypadki `PASS`.
  - `deferred-work.md` ma w repo końce linii LF.

### Grupy

| Grupa | Tickety | Co to jest |
|---|---|---|
| M2 | epika 2: 2.1–2.17 | Jedna bramka dla ALDER i GitHuba (`ci.yml`, `release.yml`), stabilne testy. |
| M3 | epika 3: 3.1–3.30 (bez porzuconych 3.25 i 3.26) | Mapa pokrycia i jej test; checki drukują kroki. |
| M4 | epika 4: 4.1–4.26 | Testy stron Netflixa w Edge bez okna. |
| M5 | epika 5: 5.1–5.10 | Testy w miejscach, których mapa nie miała. |
| M6 | epika 6: 6.1–6.24 | Skrypt żywego biegu, reguła bezczynności, przełącznik `live_run`. |
| M7 | epika 7: 7.1–7.12 | Sonda dryfu: ocena, skrypt rejestracji zadania, alarm. |
| MB | backlog 1–3, 15, 21, 32, 33, 35–61; ustawienia 1.2, 1.3 | Stabilność testów i skryptów, drobne poprawki wewnętrzne. Jedyna widoczna zmiana: każda linia logu ma pole `pid`. 1.2 i 1.3 to sondy. |

## Decyzje (auto), które możesz cofnąć

Odpowiedz „zostają” albo podaj numer i co ma być inaczej.

| Nr | Decyzja | Skąd |
|---|---|---|
| D1 | Nowy dom z choć jednym ręcznym plikiem technicznym dostaje „Eliza”, polski i zakończony kreator. | ustawienia |
| D2 | Gdy ustawienia są zamknięte, nieudany zapis nie daje komunikatu. | ustawienia |
| D3 | Zmiana żadnego ustawienia nie restartuje ekranu, choć cel inicjatywy na to pozwala. | ustawienia |
| D4 | Ekran błędu konfiguracji nie ma na razie przycisków. | ustawienia |
| D5 | Ticket 1.1 nie wychodzi w wydaniu bez 1.4. Gdy odrzucisz Q16, zatrzymujesz też 1.1. | ustawienia |
| D6 | Dwa naciśnięcia Home w mniej niż 250 ms to jedno. Krótki Home działa po puszczeniu. Home pada nie otwiera menu Start. | backlog-29 |
| D7 | Kafelek „PC” to wpis bez `host` i `app`. Po zamknięciu streamu zostaje okno Moonlight. | backlog-30 |
| D8 | Kanał aktualizacji zmieniasz tylko w pliku; nie ma przełącznika w aplikacji. | backlog-31 |
| D9 | Alarm sondy to plik i powiadomienie Windows. Nie ma e-maila ani telefonu. | epika 7 |
| D10 | Pomiar ekranów dla sondy biegnie raz. Powtórzenie wymaga usunięcia `measure.done`. | epika 7 |
| D11 | Żywy bieg uruchamia `check-netflix-dpad` dwa razy na twoim prawdziwym koncie Netflix. | backlog-48 i wcześniej |
| D12 | Bramka trwa dziś ok. 35 min na ALDER (było ok. 9 min). Przyjęto to bez ticketu na skrócenie. | epiki 2, 4, 6 |

## Przy okazji (nieobowiązkowe): dwie sondy

Sondy zbierają fakty dla następnych epik. Nie zmieniają werdyktów. Instrukcje: [sonda Moonlight](../initiative-shell-moonlight-settings/tickets/epic-ustawienia-w-aplikacji/sonda-moonlight-um760.md) (ok. 10 min, komputer z Vibepollo włączony) i [sonda kafelków](../initiative-shell-moonlight-settings/tickets/epic-ustawienia-w-aplikacji/sonda-kafelkow-um760.md) (1–2 min, Node 22 lub nowszy, Kalkulator zamknięty).

Przed sondami skopiuj cały folder `tools` z repo na ALDER do `C:\odbior`.

```powershell
Stop-ScheduledTask -TaskName MediaStation
Get-Process MediaStation -ErrorAction SilentlyContinue | Stop-Process -Force
Set-Location C:\odbior
powershell -NoProfile -ExecutionPolicy Bypass -File tools/probe-moonlight.ps1 -Manual
powershell -NoProfile -ExecutionPolicy Bypass -File tools/probe-tiles.ps1 -Manual
Start-ScheduledTask -TaskName MediaStation
```

Oddaj tylko dwa pliki raportów (`*-probe-report.json`).

## Po odbiorze (dla sesji, która wpisuje wyniki)

1. Wpisz `## Wyniki` i kolumnę „Werdykt” w `## Werdykty`. Kolumna „Podstawa” mówi, które odpowiedzi decydują o tickecie. `accepted` tylko gdy wszystkie są przyjęte.
2. Dla każdej epiki, której wszystkie wiersze mają `accepted` (i przyjęto jej pozycje A z tabeli „Co przyjmujesz”), wpisz w jej starym planie `verdict: accepted`. Dla epiki „ustawienia w aplikacji” utwórz w jej folderze `epic-ustawienia-w-aplikacji-um760-acceptance.md` z `verdict: accepted` i odnośnikiem tutaj.
3. Dla backlogu wpisz `verdict` w dwóch starych planach backlogu, a dla ticketów 1–3 i 49–61 utwórz `backlog-2026-12-25-acceptance.md` z listą `tickets:`.
4. W tych plikach nie dodawaj tabeli `## Werdykty`. Skrypt wydania bierze werdykt z pliku o nowszym commicie.

## Wyniki

| # | Wynik | Dowód |
|---|---|---|
| Q1 | pass (2026-12-26, HEAD e3d56852) user: Działa | user: „Działa” |
| Q2 | pass (2026-12-26, HEAD e3d56852) user: Działa | user: „Działa” |
| Q3 | pass (2026-12-26, HEAD e3d56852) user: Działa | user: „Działa” |
| Q4 | pass (2026-12-26, HEAD e3d56852) user: Działa | user: „Działa” |
| Q5 | pass (2026-12-26, HEAD e3d56852) user: Działa | user: „Działa” |
| Q6 | pass (2026-12-26, HEAD e3d56852) user: Działa | user: „Działa” |
| Q7 | pass (2026-12-26, HEAD e3d56852) user: Działa | user: „Działa” |
| Q8 | pass (2026-12-26, HEAD e3d56852) user: Działa | user: „Działa” |
| Q9 | pass (2026-12-26, HEAD e3d56852) user: Działa | user: „Działa” |
| Q10 | pass (2026-12-26, HEAD e3d56852) user: Działa | user: „Działa”. Uwaga: „powtarzanie przy przytrzymanym OK nie działa - przewija tylko raz o 10s, nie powtarza przewijania podczas trzymania OK. Nie pamietam czy to właściwe zachowanie.” Ocena: to zachowanie zgodne z projektem, nie błąd. Architektura, AD-7: „`ok` idzie tylko z `press`”; trzymana strzałka daje `press` i `repeat`. Kod: `Orchestrator.Home.cs`, `PageKeyOf` wysyła do strony OK tylko dla `press`. Ryzyko (2) z planu ticketu 28 (klik przy każdym `repeat`) nie występuje. To samo pytanie stawiały S48 i S49 planu `backlog-2026-12-01-acceptance.md`. Werdykt bez zmian |
| Q11 | pass (2026-12-26, HEAD e3d56852) user: Działa | user: „Działa” |
| Q12 | pass (2026-12-26, HEAD e3d56852) user: Działa | user: „Działa” |
| Q13 | pass (2026-12-26, HEAD e3d56852) user: Działa | user: „Działa”. Uwaga: „na samym początku miałem tylko swój stary kafelek PC który otwierał od razu stream Desktop na hoście alder. Dodałem nowy wpis bez wskazania hosta i aplikacji moonlight - MediaStation pokazywało błąd że są 2 kafelki o id moonlight-pc. Zmieniłem id na unikalny. Miałem 2 kafelki - alder otwierająćy stream na tym hoście oraz PC otwierający samą aplikację Moonlight. Moim zdaniem działa poprawnie.” Ocena: błąd o podwójnym id jest poprawny. Kolizję dała instrukcja P2 tego planu (to samo id co stary kafelek). To nie błąd produktu |
| Q14 | pass (2026-12-26, HEAD e3d56852) user: Działa | user: „Działa” |
| Q15 | pass (2026-12-26, HEAD e3d56852) user: Działa | user: „Działa” |
| Q16 | pass (2026-12-26, HEAD e3d56852) user: Działa | user: „Działa” |

| Grupa | Odpowiedź | Uwaga |
|---|---|---|
| M2, M3, M4, M5, M6, M7, MB | user: „Przyjmuję” | bez uwag |
| A1–A10 | user: „Przyjmuję” | pole „Bez których” puste |
| D1–D12 | user: „Zostają” | pole „Które i co inaczej” puste |

**Werdykt użytkownika (2026-12-26, UM760, 0.4.0-dev.4, `e3d56852`):** „Odbiór zakończony.” Razem z odpowiedziami wyżej: `accepted`.

Odpowiedzi pochodzą z dokumentu claude.ai użytkownika (pola wyboru i uwagi). Odczytał je Program Lead. Słowa „Odbiór zakończony.” użytkownik napisał w czacie. Sesja zapisu biegła na ALDER.

Sondy (nie zmieniają werdyktów): sonda kafelków zrobiona na UM760 (płyta `F7BSI` w raporcie), wszystkie 8 kroków `PASS`; raport `%TEMP%\mediastation-briefs\tiles-probe-report.json` (poza repo). Sonda Moonlight niezrobiona.

## Werdykty

Dwa ostatnie wiersze łączą merge zbiorczy dla `tools/release-manifest.ps1`. Wiersz łączący ma `accepted` tylko wtedy, gdy wszystkie jego tickety mają `accepted`. Werdykty wpisane 2026-12-26 z odpowiedzi użytkownika (`## Wyniki`).

| Tracker | Ticket | Werdykt | Podstawa |
|---|---|---|---|
| MED-187 | initiative-shell-moonlight-settings/epic-ustawienia-w-aplikacji/1.1 | accepted | Q2 |
| MED-188 | initiative-shell-moonlight-settings/epic-ustawienia-w-aplikacji/1.2 | accepted | MB |
| MED-189 | initiative-shell-moonlight-settings/epic-ustawienia-w-aplikacji/1.3 | accepted | MB |
| MED-190 | initiative-shell-moonlight-settings/epic-ustawienia-w-aplikacji/1.4 | accepted | Q16 |
| MED-191 | initiative-shell-moonlight-settings/epic-ustawienia-w-aplikacji/1.5 | accepted | Q3, Q4, Q9 |
| MED-192 | initiative-shell-moonlight-settings/epic-ustawienia-w-aplikacji/1.6 | accepted | Q5 |
| MED-193 | initiative-shell-moonlight-settings/epic-ustawienia-w-aplikacji/1.7 | accepted | Q6, Q10 |
| MED-194 | initiative-shell-moonlight-settings/epic-ustawienia-w-aplikacji/1.8 | accepted | Q7, Q15 |
| MED-203 | initiative-shell-moonlight-settings/epic-ustawienia-w-aplikacji/1.9 | accepted | Q8 |
| MED-26 | initiative-headless-tests/epic-bramka-i-ci/2.1 | accepted | M2, A1, A2, A3 |
| MED-27 | initiative-headless-tests/epic-bramka-i-ci/2.2 | accepted | M2, A1, A2, A3 |
| MED-28 | initiative-headless-tests/epic-bramka-i-ci/2.3 | accepted | M2, A1, A2, A3 |
| MED-29 | initiative-headless-tests/epic-bramka-i-ci/2.4 | accepted | M2, A1, A2, A3 |
| MED-30 | initiative-headless-tests/epic-bramka-i-ci/2.5 | accepted | M2, A1, A2, A3 |
| MED-31 | initiative-headless-tests/epic-bramka-i-ci/2.6 | accepted | M2, A1, A2, A3 |
| MED-32 | initiative-headless-tests/epic-bramka-i-ci/2.7 | accepted | M2, A1, A2, A3 |
| MED-33 | initiative-headless-tests/epic-bramka-i-ci/2.8 | accepted | M2, A1, A2, A3 |
| MED-34 | initiative-headless-tests/epic-bramka-i-ci/2.9 | accepted | M2, A1, A2, A3 |
| MED-35 | initiative-headless-tests/epic-bramka-i-ci/2.10 | accepted | M2, A1, A2, A3 |
| MED-36 | initiative-headless-tests/epic-bramka-i-ci/2.11 | accepted | M2, A1, A2, A3 |
| MED-37 | initiative-headless-tests/epic-bramka-i-ci/2.12 | accepted | M2, A1, A2, A3 |
| MED-38 | initiative-headless-tests/epic-bramka-i-ci/2.13 | accepted | M2, A1, A2, A3 |
| MED-39 | initiative-headless-tests/epic-bramka-i-ci/2.14 | accepted | M2, A1, A2, A3 |
| MED-40 | initiative-headless-tests/epic-bramka-i-ci/2.15 | accepted | M2, A1, A2, A3 |
| MED-41 | initiative-headless-tests/epic-bramka-i-ci/2.16 | accepted | M2, A1, A2, A3 |
| MED-42 | initiative-headless-tests/epic-bramka-i-ci/2.17 | accepted | M2, A1, A2, A3 |
| MED-45 | initiative-headless-tests/epic-mapa-pokrycia/3.1 | accepted | M3, A2 |
| MED-46 | initiative-headless-tests/epic-mapa-pokrycia/3.2 | accepted | M3, A2 |
| MED-47 | initiative-headless-tests/epic-mapa-pokrycia/3.3 | accepted | M3, A2 |
| MED-48 | initiative-headless-tests/epic-mapa-pokrycia/3.4 | accepted | M3, A2 |
| MED-49 | initiative-headless-tests/epic-mapa-pokrycia/3.5 | accepted | M3, A2 |
| MED-50 | initiative-headless-tests/epic-mapa-pokrycia/3.6 | accepted | M3, A2 |
| MED-51 | initiative-headless-tests/epic-mapa-pokrycia/3.7 | accepted | M3, A2 |
| MED-52 | initiative-headless-tests/epic-mapa-pokrycia/3.8 | accepted | M3, A2 |
| MED-53 | initiative-headless-tests/epic-mapa-pokrycia/3.9 | accepted | M3, A2 |
| MED-54 | initiative-headless-tests/epic-mapa-pokrycia/3.10 | accepted | M3, A2 |
| MED-55 | initiative-headless-tests/epic-mapa-pokrycia/3.11 | accepted | M3, A2 |
| MED-56 | initiative-headless-tests/epic-mapa-pokrycia/3.12 | accepted | M3, A2 |
| MED-57 | initiative-headless-tests/epic-mapa-pokrycia/3.13 | accepted | M3, A2 |
| MED-58 | initiative-headless-tests/epic-mapa-pokrycia/3.14 | accepted | M3, A2 |
| MED-59 | initiative-headless-tests/epic-mapa-pokrycia/3.15 | accepted | M3, A2 |
| MED-60 | initiative-headless-tests/epic-mapa-pokrycia/3.16 | accepted | M3, A2 |
| MED-61 | initiative-headless-tests/epic-mapa-pokrycia/3.17 | accepted | M3, A2 |
| MED-62 | initiative-headless-tests/epic-mapa-pokrycia/3.18 | accepted | M3, A2 |
| MED-63 | initiative-headless-tests/epic-mapa-pokrycia/3.19 | accepted | M3, A2 |
| MED-64 | initiative-headless-tests/epic-mapa-pokrycia/3.20 | accepted | M3, A2 |
| MED-65 | initiative-headless-tests/epic-mapa-pokrycia/3.21 | accepted | M3, A2 |
| MED-66 | initiative-headless-tests/epic-mapa-pokrycia/3.22 | accepted | M3, A2 |
| MED-67 | initiative-headless-tests/epic-mapa-pokrycia/3.23 | accepted | M3, A2 |
| MED-68 | initiative-headless-tests/epic-mapa-pokrycia/3.24 | accepted | M3, A2 |
| MED-71 | initiative-headless-tests/epic-mapa-pokrycia/3.27 | accepted | M3, A2 |
| MED-72 | initiative-headless-tests/epic-mapa-pokrycia/3.28 | accepted | M3, A2 |
| MED-92 | initiative-headless-tests/epic-mapa-pokrycia/3.29 | accepted | M3, A2 |
| MED-93 | initiative-headless-tests/epic-mapa-pokrycia/3.30 | accepted | M3, A2 |
| MED-73 | initiative-headless-tests/epic-kontrakt-strony-headless/4.1 | accepted | M4, A2 |
| MED-74 | initiative-headless-tests/epic-kontrakt-strony-headless/4.2 | accepted | M4, A2 |
| MED-75 | initiative-headless-tests/epic-kontrakt-strony-headless/4.3 | accepted | M4, A2 |
| MED-76 | initiative-headless-tests/epic-kontrakt-strony-headless/4.4 | accepted | M4, A2 |
| MED-77 | initiative-headless-tests/epic-kontrakt-strony-headless/4.5 | accepted | M4, A2 |
| MED-78 | initiative-headless-tests/epic-kontrakt-strony-headless/4.6 | accepted | M4, A2 |
| MED-79 | initiative-headless-tests/epic-kontrakt-strony-headless/4.7 | accepted | M4, A2 |
| MED-80 | initiative-headless-tests/epic-kontrakt-strony-headless/4.8 | accepted | M4, A2 |
| MED-81 | initiative-headless-tests/epic-kontrakt-strony-headless/4.9 | accepted | M4, A2 |
| MED-82 | initiative-headless-tests/epic-kontrakt-strony-headless/4.10 | accepted | M4, A2 |
| MED-83 | initiative-headless-tests/epic-kontrakt-strony-headless/4.11 | accepted | M4, A2 |
| MED-84 | initiative-headless-tests/epic-kontrakt-strony-headless/4.12 | accepted | M4, A2 |
| MED-85 | initiative-headless-tests/epic-kontrakt-strony-headless/4.13 | accepted | M4, A2 |
| MED-86 | initiative-headless-tests/epic-kontrakt-strony-headless/4.14 | accepted | M4, A2 |
| MED-87 | initiative-headless-tests/epic-kontrakt-strony-headless/4.15 | accepted | M4, A2 |
| MED-102 | initiative-headless-tests/epic-kontrakt-strony-headless/4.16 | accepted | M4, A2 |
| MED-103 | initiative-headless-tests/epic-kontrakt-strony-headless/4.17 | accepted | M4, A2 |
| MED-104 | initiative-headless-tests/epic-kontrakt-strony-headless/4.18 | accepted | M4, A2 |
| MED-105 | initiative-headless-tests/epic-kontrakt-strony-headless/4.19 | accepted | M4, A2 |
| MED-106 | initiative-headless-tests/epic-kontrakt-strony-headless/4.20 | accepted | M4, A2 |
| MED-109 | initiative-headless-tests/epic-kontrakt-strony-headless/4.21 | accepted | M4, A2 |
| MED-107 | initiative-headless-tests/epic-kontrakt-strony-headless/4.22 | accepted | M4, A2 |
| MED-110 | initiative-headless-tests/epic-kontrakt-strony-headless/4.23 | accepted | M4, A2 |
| MED-108 | initiative-headless-tests/epic-kontrakt-strony-headless/4.24 | accepted | M4, A2 |
| MED-111 | initiative-headless-tests/epic-kontrakt-strony-headless/4.25 | accepted | M4, A2 |
| MED-112 | initiative-headless-tests/epic-kontrakt-strony-headless/4.26 | accepted | M4, A2 |
| MED-94 | initiative-headless-tests/epic-luki-mapy/5.1 | accepted | M5, A2 |
| MED-95 | initiative-headless-tests/epic-luki-mapy/5.2 | accepted | M5, A2 |
| MED-96 | initiative-headless-tests/epic-luki-mapy/5.3 | accepted | M5, A2 |
| MED-97 | initiative-headless-tests/epic-luki-mapy/5.4 | accepted | M5, A2 |
| MED-98 | initiative-headless-tests/epic-luki-mapy/5.5 | accepted | M5, A2 |
| MED-99 | initiative-headless-tests/epic-luki-mapy/5.6 | accepted | M5, A2 |
| MED-100 | initiative-headless-tests/epic-luki-mapy/5.7 | accepted | M5, A2 |
| MED-101 | initiative-headless-tests/epic-luki-mapy/5.8 | accepted | M5, A2 |
| MED-134 | initiative-headless-tests/epic-luki-mapy/5.9 | accepted | M5, A2 |
| MED-135 | initiative-headless-tests/epic-luki-mapy/5.10 | accepted | M5, A2 |
| MED-113 | initiative-headless-tests/epic-zywy-bieg-raz-na-epike/6.1 | accepted | M6, A3, A4, A5, A6 |
| MED-115 | initiative-headless-tests/epic-zywy-bieg-raz-na-epike/6.2 | accepted | M6, A3, A4, A5, A6 |
| MED-117 | initiative-headless-tests/epic-zywy-bieg-raz-na-epike/6.3 | accepted | M6, A3, A4, A5, A6 |
| MED-114 | initiative-headless-tests/epic-zywy-bieg-raz-na-epike/6.4 | accepted | M6, A3, A4, A5, A6 |
| MED-116 | initiative-headless-tests/epic-zywy-bieg-raz-na-epike/6.5 | accepted | M6, A3, A4, A5, A6 |
| MED-118 | initiative-headless-tests/epic-zywy-bieg-raz-na-epike/6.6 | accepted | M6, A3, A4, A5, A6 |
| MED-119 | initiative-headless-tests/epic-zywy-bieg-raz-na-epike/6.7 | accepted | M6, A3, A4, A5, A6 |
| MED-120 | initiative-headless-tests/epic-zywy-bieg-raz-na-epike/6.8 | accepted | M6, A3, A4, A5, A6 |
| MED-121 | initiative-headless-tests/epic-zywy-bieg-raz-na-epike/6.9 | accepted | M6, A3, A4, A5, A6 |
| MED-122 | initiative-headless-tests/epic-zywy-bieg-raz-na-epike/6.10 | accepted | M6, A3, A4, A5, A6 |
| MED-123 | initiative-headless-tests/epic-zywy-bieg-raz-na-epike/6.11 | accepted | M6, A3, A4, A5, A6 |
| MED-124 | initiative-headless-tests/epic-zywy-bieg-raz-na-epike/6.12 | accepted | M6, A3, A4, A5, A6 |
| MED-125 | initiative-headless-tests/epic-zywy-bieg-raz-na-epike/6.13 | accepted | M6, A3, A4, A5, A6 |
| MED-126 | initiative-headless-tests/epic-zywy-bieg-raz-na-epike/6.14 | accepted | M6, A3, A4, A5, A6 |
| MED-127 | initiative-headless-tests/epic-zywy-bieg-raz-na-epike/6.15 | accepted | M6, A3, A4, A5, A6 |
| MED-128 | initiative-headless-tests/epic-zywy-bieg-raz-na-epike/6.16 | accepted | M6, A3, A4, A5, A6 |
| MED-129 | initiative-headless-tests/epic-zywy-bieg-raz-na-epike/6.17 | accepted | M6, A3, A4, A5, A6 |
| MED-130 | initiative-headless-tests/epic-zywy-bieg-raz-na-epike/6.18 | accepted | M6, A3, A4, A5, A6 |
| MED-131 | initiative-headless-tests/epic-zywy-bieg-raz-na-epike/6.19 | accepted | M6, A3, A4, A5, A6 |
| MED-132 | initiative-headless-tests/epic-zywy-bieg-raz-na-epike/6.20 | accepted | M6, A3, A4, A5, A6 |
| MED-133 | initiative-headless-tests/epic-zywy-bieg-raz-na-epike/6.21 | accepted | M6, A3, A4, A5, A6 |
| MED-147 | initiative-headless-tests/epic-zywy-bieg-raz-na-epike/6.22 | accepted | M6, A3, A4, A5, A6 |
| MED-149 | initiative-headless-tests/epic-zywy-bieg-raz-na-epike/6.23 | accepted | M6, A3, A4, A5, A6 |
| MED-151 | initiative-headless-tests/epic-zywy-bieg-raz-na-epike/6.24 | accepted | M6, A3, A4, A5, A6 |
| MED-136 | initiative-headless-tests/epic-nocna-sonda-dryfu/7.1 | accepted | M7, A7, A8 |
| MED-137 | initiative-headless-tests/epic-nocna-sonda-dryfu/7.2 | accepted | M7, A7, A8 |
| MED-138 | initiative-headless-tests/epic-nocna-sonda-dryfu/7.3 | accepted | M7, A7, A8 |
| MED-139 | initiative-headless-tests/epic-nocna-sonda-dryfu/7.4 | accepted | M7, A7, A8 |
| MED-140 | initiative-headless-tests/epic-nocna-sonda-dryfu/7.5 | accepted | M7, A7, A8 |
| MED-141 | initiative-headless-tests/epic-nocna-sonda-dryfu/7.6 | accepted | M7, A7, A8 |
| MED-142 | initiative-headless-tests/epic-nocna-sonda-dryfu/7.7 | accepted | M7, A7, A8 |
| MED-143 | initiative-headless-tests/epic-nocna-sonda-dryfu/7.8 | accepted | M7, A7, A8 |
| MED-144 | initiative-headless-tests/epic-nocna-sonda-dryfu/7.9 | accepted | M7, A7, A8 |
| MED-145 | initiative-headless-tests/epic-nocna-sonda-dryfu/7.10 | accepted | M7, A7, A8 |
| MED-162 | initiative-headless-tests/epic-nocna-sonda-dryfu/7.11 | accepted | M7, A7, A8 |
| MED-163 | initiative-headless-tests/epic-nocna-sonda-dryfu/7.12 | accepted | M7, A7, A8 |
| — | backlog/backlog-1 | accepted | MB |
| — | backlog/backlog-2 | accepted | MB |
| — | backlog/backlog-3 | accepted | MB |
| MED-8 | backlog/backlog-4 | accepted | Q14 |
| MED-9 | backlog/backlog-15 | accepted | MB |
| MED-10 | backlog/backlog-21 | accepted | MB |
| — | backlog/backlog-25 | accepted | Q10 |
| MED-11 | backlog/backlog-26 | accepted | Q11 |
| MED-12 | backlog/backlog-27 | accepted | Q3, A9 |
| MED-13 | backlog/backlog-28 | accepted | Q10 |
| MED-14 | backlog/backlog-29 | accepted | Q12 |
| MED-43 | backlog/backlog-30 | accepted | Q13 |
| MED-44 | backlog/backlog-31 | accepted | Q1 |
| MED-88 | backlog/backlog-32 | accepted | MB |
| MED-89 | backlog/backlog-33 | accepted | MB, A10 |
| MED-90 | backlog/backlog-34 | accepted | Q1 |
| MED-91 | backlog/backlog-35 | accepted | MB |
| MED-146 | backlog/backlog-36 | accepted | MB |
| MED-148 | backlog/backlog-37 | accepted | MB |
| MED-150 | backlog/backlog-38 | accepted | MB |
| MED-152 | backlog/backlog-39 | accepted | MB |
| MED-153 | backlog/backlog-40 | accepted | MB |
| MED-154 | backlog/backlog-41 | accepted | MB |
| MED-155 | backlog/backlog-42 | accepted | MB |
| MED-156 | backlog/backlog-43 | accepted | MB |
| MED-157 | backlog/backlog-44 | accepted | MB |
| MED-159 | backlog/backlog-45 | accepted | MB |
| MED-158 | backlog/backlog-46 | accepted | MB |
| MED-160 | backlog/backlog-47 | accepted | MB |
| MED-161 | backlog/backlog-48 | accepted | MB |
| MED-164 | backlog/backlog-49 | accepted | MB |
| MED-172 | backlog/backlog-50 | accepted | MB |
| MED-165 | backlog/backlog-51 | accepted | MB |
| MED-166 | backlog/backlog-52 | accepted | MB |
| MED-167 | backlog/backlog-53 | accepted | MB |
| MED-174 | backlog/backlog-54 | accepted | MB |
| MED-168 | backlog/backlog-55 | accepted | MB |
| MED-169 | backlog/backlog-56 | accepted | MB |
| MED-173 | backlog/backlog-57 | accepted | MB |
| MED-170 | backlog/backlog-58 | accepted | MB |
| MED-175 | backlog/backlog-59 | accepted | MB |
| MED-171 | backlog/backlog-60 | accepted | MB |
| MED-176 | backlog/backlog-61 | accepted | MB |
| MED-164,MED-165,MED-166,MED-167,MED-168,MED-169,MED-170 | backlog/backlog-49,backlog/backlog-51,backlog/backlog-52,backlog/backlog-53,backlog/backlog-55,backlog/backlog-56,backlog/backlog-58 | accepted | wiersz łączący: MB |
| MED-172,MED-173,MED-171 | backlog/backlog-50,backlog/backlog-57,backlog/backlog-60 | accepted | wiersz łączący: MB |
