---
title: 'technical research: hosty Moonlight, ustawienia w aplikacji, instalator'
type: 'technical'
topic: 'shell moonlight settings'
decision: 'Setup inicjatywy initiative-shell-moonlight-settings: lista hostów i aplikacji Moonlight, ustawienia i kreator pierwszego uruchomienia, graficzny instalator i podpis kodu, przełącznik kanału aktualizacji; podział na epiki i pytania do użytkownika'
source: 'native run (web fan-out) + codebase at commit 6437203c'
status: complete
preset: 'standard'
validation: 'normal (independent verification pass not run: usage limit)'
claims_total: 52
claims_verified: 20
claims_unverified: 32
claims_disputed: 0
claims_overturned: 0
created: '2026-12-23'
updated: '2026-12-23'
---

# Research techniczny: hosty Moonlight, ustawienia w aplikacji, instalator

**Decyzja, której służy ten dokument:** setup inicjatywy `initiative-shell-moonlight-settings`. Dokument mówi, jak pokazać hosty i aplikacje Moonlight, jak zbudować ustawienia i kreator pierwszego uruchomienia w obecnym stacku, który instalator graficzny wybrać i jak podpisać kod, oraz jak dodać przełącznik kanału aktualizacji. Na końcu są rekomendacje, podział na epiki i pytania do użytkownika.

## Streszczenie

**Wynik w jednym zdaniu:** inicjatywa jest wykonalna w obecnym stacku, ale zaczyna się od hosta, nie od ekranów: aplikacja musi najpierw umieć bezpiecznie zapisać własny config i wystartować bez niego.

**Odpowiedzi na cztery pytania briefu**

1. **Moonlight.** Klient nie ma polecenia, które wypisuje hosty. Jedyny interfejs z wyjściem dla maszyny to `moonlight list <host> --csv` (od wersji 4.2.0, na żywo od 6.2.0). Hosty są tylko w wewnętrznym magazynie ustawień klienta. Start strumienia po nazwie aplikacji już działa w MediaStation. Parowanie da się poprowadzić padem, ale PIN trzeba wpisać na hoście. Rekomendacja: własna lista hostów w MediaStation, aplikacje przez `list --csv`, parowanie w oknie klienta, wynik jako zwykły wpis w `apps.json`. Własna implementacja protokołu odpada: protokół parowania właśnie się zmienia, a znane implementacje mają licencję GPL-3.0 albo AGPL-3.0. Szczegóły: rozdziały 2, 3 i rekomendacja R7.
2. **Ustawienia i kreator.** Config to trzy pliki JSON, czytane raz przy starcie, ze ścisłą walidacją. Aplikacja zapisuje dziś tylko `input.json`, w trybie CLI. Świeża instalacja nie ma configu i pokazuje ekran błędu bez wejścia. Strona shella ma dwa ekrany, pięć typów wiadomości do hosta i nie ma drogi dla tekstu. Walidację da się użyć bez zmian. Główne ryzyko: ścisła walidacja koliduje z rollbackiem, gdy nowa wersja dopisze nowy klucz. Szczegóły: rozdziały 1 i 4, rekomendacje R1–R6.
3. **Instalator.** Wybór: Inno Setup 7 jako cienka powłoka nad logiką instalacji w produkcie; drugi jest NSIS 3. MSIX i Velopack odpadają na bramkach (własny updater, instalacja bez administratora, kreator). WiX zostaje trzeci: naprawa MSI jest ryzykiem dla własnego updatera, a binaria wymagają przyjęcia EULA. Żadna opcja podpisu nie usuwa ostrzeżenia SmartScreen od pierwszego dnia. Tanie opcje podpisu (SignPath Foundation, Certum Open Source) zależą od decyzji o open source; Azure Artifact Signing wymaga organizacji. Podpis musi obejmować też paczki aktualizacji. Szczegóły: rozdziały 5 i 6, rekomendacje R8–R10.
4. **Przełącznik kanału.** Klucz `update.channel` jest w drzewie (bilet `backlog/31`, status `done`). Brakuje drogi zapisu, zastosowania (restart dziecka) i pól w snapshocie dla strony. Szczegóły: rozdział 7, rekomendacja R11.

**Proponowane epiki** (rozdział 12): E1 config pisany przez aplikację; E2 ekrany ustawień z przełącznikiem kanału; E3 hosty i aplikacje Moonlight; E4 kreator pierwszego uruchomienia; E5 instalator i wydanie dla innych. Kolejność: E1, potem E2; E3 i E4 po E2; E5 po E1.

**Co musi rozstrzygnąć użytkownik w setupie** (18 pytań w rozdziale 13). Najważniejsze: kim są „inne osoby”, czy projekt staje się open source i na jakiej licencji, tożsamość i budżet podpisu, język UI, zakres Moonlight.

**Co musi rozstrzygnąć architektura** (rozdział 11): sześć decyzji `AD-NEW-recon-1` do `-6`. Dwie są pilne: pisarz configu z regułą zastosowania zmian oraz zgodność configu z rollbackiem.

**Jak mocne są dowody**

- Kod: 20 twierdzeń, na których stoją rekomendacje, sprawdził prowadzący na commicie `6437203c`.
- Sieć: 32 twierdzenia w rejestrze mają status `unverified`. Każde ma źródło, ale runda niezależnej weryfikacji nie odbyła się (limit użycia).
- Dwa wymiary nie były badane: licencja i wsparcie oraz wzorce UI ustawień. Nic nie było uruchamiane na maszynie, więc zachowanie klienta Moonlight 6.2.0 i Inno Setup pochodzi tylko ze źródeł. Lista braków jest w rozdziale 14.

## Jak czytać ten dokument

- Maszyna: ALDER. Data biegu: 2026-12-23. Bieg nie uruchomił aplikacji, Moonlight, checków ani okna Edge.
- `[n]` to źródło z sieci. Tabela źródeł jest w rozdziale 15.
- Cytat kodu podaje: ścieżkę, linie, symbol w nawiasie i skrót commita po znaku `@`. Kod jest czytany z commita `6437203c`, nie z drzewa roboczego.
- Każde twierdzenie z sieci ma jedno źródło i status `unverified`, chyba że tekst mówi inaczej. Bieg nie zrobił niezależnego sprawdzenia (limit użycia).
- Twierdzenia o kodzie, na których stoją rekomendacje, sprawdził prowadzący: przeczytał cytowane linie przez `git show`.
- „Wniosek” znaczy: zdanie wynika z twierdzeń obok, a nie z jednego źródła.

## 1. Stan repozytorium (commit `6437203c`)

### 1.1 Konfiguracja: ładowanie, walidacja, reakcja na błąd

- Aplikacja czyta `apps.json`, `input.json` i `settings.json` raz, przy starcie procesu. `src/MediaStation.App/CompositionRoot.cs:201-234 (LoadConfig) @ 6437203c`
- Wszystkie trzy pliki są wymagane. `src/MediaStation.Core/Config/ConfigPreflight.cs:50-55 (ConfigPreflight) @ 6437203c` Brak pliku daje błąd „brak pliku”. `src/MediaStation.Core/Config/ConfigPreflight.cs:77-83 (CheckFile) @ 6437203c`
- Kod nie czyta configu ponownie i nie obserwuje folderu `config\`. Jedyny `FileSystemWatcher` patrzy na `staging\`. `src/MediaStation.App/Supervise/ApplyVersionRequestWatcher.cs:58 (ApplyVersionRequestWatcher) @ 6437203c`
- Walidacja pliku ma trzy kroki: preflight, ścisła deserializacja (tylko pierwszy błąd), reguły semantyczne (wszystkie błędy). `src/MediaStation.Core/Config/ConfigValidation.cs:85-129 (Load) @ 6437203c`
- Nieznane pole i zduplikowany klucz to błąd. `src/MediaStation.Core/Config/ConfigValidation.cs:688-697 (CreateOptions) @ 6437203c`
- Walidacja działa na tekście, nie na pliku. Kod produkcyjny już sprawdza tekst z pamięci przed zapisem. `src/MediaStation.Core/Input/KeyboardButtonMapping.cs:105-113 (ApplyCore) @ 6437203c`
- Każdy błąd to rekord: plik, ścieżka JSON, powód po polsku. Aplikacja loguje go jako `configError`. `src/MediaStation.App/CompositionRoot.cs:205-211 (LoadConfig) @ 6437203c`
- W trybie głównym błąd configu nie kończy procesu. Okno shella pokazuje ekran błędu, a Orchestrator nie startuje. `src/MediaStation.App/CompositionRoot.cs:351-355 (StartRun) @ 6437203c` Kod po tym `return` nie powstaje, także `InputHub` (digest analizatora 1).
- Ekran błędu nie ma fokusu ani akcji. Jego tekst ma stałą ścieżkę `%LOCALAPPDATA%\MediaStation\config`, także gdy data root jest inny. `web/shell/src/ConfigErrorScreen.tsx:5-15 (ConfigErrorScreen) @ 6437203c`
- Pod supervisorem w okresie próbnym błąd configu to nieudany start, a trzeci nieudany start daje rollback. `src/MediaStation.Core/Supervise/SupervisorRun.cs:380-459 (WaitForChildAsync) @ 6437203c`
- Supervisor czyta czas zapisu plików w `config\`, gdy lista odrzuconych wersji ma wpis `configErrors`. Zapis nowszy od odrzucenia usuwa taki wpis. `src/MediaStation.Core/Supervise/SupervisorRun.cs:729-750 (ClearRejected) @ 6437203c`
- `tools/install.ps1` tworzy pusty folder `config\` i nie pisze do niego plików. `tools/install.ps1:120-132 (3. Data root folders) @ 6437203c`
- `--check-config [folder]` sprawdza config tymi samymi regułami, bez okna i bez logu. `src/MediaStation.App/Config/CheckConfigMode.cs:21-71 (Run) @ 6437203c`

**Wniosek:** świeża instalacja pokazuje ekran błędu z trzema wpisami „brak pliku”, dopóki człowiek nie skopiuje plików ręcznie. Pilot i pad wtedy nie działają, bo `InputHub` nie powstał. Kreator pierwszego uruchomienia nie ma dziś ani danych, ani wejścia.

### 1.2 Klucze trzech plików

Definicje to rekordy C# w `src/MediaStation.Core/Config/`. Drzewo nie ma pliku schematu ani drugiej definicji. Żaden z trzech plików nie ma pola `schemaVersion` (`git grep -i schemaVersion 6437203c -- src/MediaStation.Core/Config` nie daje wyniku).

**`settings.json`** (każdy klucz jest opcjonalny, `{}` jest poprawne). `src/MediaStation.Core/Config/Settings.cs:8-58 (Settings) @ 6437203c`, reguły: `src/MediaStation.Core/Config/ConfigValidation.cs:583-638 (CheckSettings) @ 6437203c`

| Klucz | Typ, domyślnie | Zakres |
| --- | --- | --- |
| `ratingPendingDays` | int, 7 dni | > 0; **żaden kod nie czyta tej wartości** |
| `startingTimeout` | int, 30 s | 1–600, większy od `cdpConnectTimeout` |
| `stoppingTimeout` | int, 45 s | 1–600 |
| `cdpConnectTimeout` | int, 15 s | > 0 i mniejszy od `startingTimeout` |
| `cdpReconnectTimeout` | int, 30 s | 1–600 |
| `foregroundSettleMs` | int, 300 | 100–2000 |
| `pauseConfirmMs` | int, 500 | 100–2000 |
| `windowResultTimeout` | int, 5 s | 1–600 |
| `moonlightExe` | tekst albo brak | pełna ścieżka Windows; brak znaczy `%ProgramFiles%\Moonlight Game Streaming\Moonlight.exe` |
| `update.repo` | tekst, repo autora | `owner/name` |
| `update.channel` | enum, `release` | `release`, `prerelease` |

**`input.json`**. `src/MediaStation.Core/Config/InputConfig.cs:10-149 (InputConfig) @ 6437203c`, reguły: `src/MediaStation.Core/Config/ConfigValidation.cs:386-494 (CheckInput) @ 6437203c`

- `devices` (wymagane, może być puste): `signature`, `source` (`remote`, `keyboard`, `gamepad`), `keys` (kod VK → akcja), `hid` (tylko pilot, tylko akcja `keyboard`).
- `gamepadHome` (wymagane): co najmniej 2 różne przyciski. Przycisk z tej listy nie może mieć mapowania.
- `gamepad` (domyślne w kodzie): d-pad → kierunki, `a` → `ok`, `b` → `back`, `y` → `keyboard`, reszta wyłączona.
- `timing`: `longPressMs` 600, `repeatDelayMs` 400, `repeatIntervalMs` 120.

**`apps.json`**. `src/MediaStation.Core/Config/AppsConfig.cs:11-105 (AppsConfig) @ 6437203c`, reguły: `src/MediaStation.Core/Config/ConfigValidation.cs:251-365 (CheckApps) @ 6437203c`

- Każdy wpis: `type` (`web`, `moonlight`, `native`), `id` (kebab-case, unikalny), `category` (`video`, `audio`, `game`), `title`, `icon` (nazwa pliku w `config/icons`).
- `web`: `service`, `browser`, `cdpPort` (9220–9239, unikalny), `pointer`.
- `moonlight`: `host` i `app` razem albo wcale (brak obu to tryb aplikacji), `back`, `pointer`. Najwyżej jeden wpis w trybie aplikacji.
- `native`: `exe`, `args`, `back`, `pointer`.
- Kolejność wpisów to kolejność kafelków w zakładce.

Poza plikami: imię w powitaniu to stała w kodzie strony. `web/shell/src/headerInfo.ts:3-4 (USER_NAME) @ 6437203c`

### 1.3 Strona shella: ekrany, fokus, most

- Strona wybiera ekran z jednego pola hosta, `snapshot.screen`. Są dwa ekrany: `placeholder` (ekran główny) i `configError`. `web/shell/src/App.tsx:43-53 (App) @ 6437203c`
- Fokus to własny reduktor strony, bez fokusu DOM. Strefy: `tabs`, `tiles`, `update` oraz modalne menu aplikacji. `web/shell/src/focus.ts:23-48 (FocusState) @ 6437203c` Logika ruchu: `web/shell/src/focus.ts:137-186 (applyAction) @ 6437203c`
- Strona nie słucha klawiszy. Kierunki przychodzą tylko jako wiadomość `action` z hosta (digest analizatora 3).
- Strona → host, pięć typów: `ready`, `launchApp`, `restartApp`, `closeApp`, `installUpdate`. Host odrzuca każdy inny typ. `src/MediaStation.App/Shell/ShellMessageGate.cs:62-74 (Evaluate) @ 6437203c`
- Host → strona, dwa typy: `snapshot` i `action`. `src/MediaStation.App/Shell/ShellBridge.cs:173-196 (Flush) @ 6437203c`
- Snapshot niesie: `rev`, `screen`, `configErrors`, `apps`, `focusRequest`, `shellOsk`, `update`. `src/MediaStation.Core/Contracts/ShellSnapshot.cs:76-83 (ShellSnapshot) @ 6437203c`
- Stan strony żyje tylko w pamięci i nie wraca do hosta. `web/shell/src/focus.ts:1-2 (focus) @ 6437203c`
- Zależności w czasie działania: `react`, `react-dom` i dwie paczki fontów. Nie ma routera, biblioteki stanu ani biblioteki fokusu. `web/package.json:21-26 (dependencies) @ 6437203c`

### 1.4 Tekst od użytkownika

- Klawiatura ekranowa to natywne okno WPF, nie część strony shella (digest lokatora App).
- Cel tekstu ma trzy rodzaje: `Web` (pole strony serwisu, przez CDP), `Foreground` (okno na pierwszym planie, przez `SendInput`), `None`. `src/MediaStation.Core/Orchestrator/Orchestrator.Osk.cs:120-128 (OnKeyboardInApp) @ 6437203c`
- Na ekranie głównym klawiatura otwiera się z celem `None`, więc tekst nie trafia nigdzie. `src/MediaStation.Core/Orchestrator/Orchestrator.Home.cs:46-49 (OnAction) @ 6437203c`

**Wniosek:** strona shella nie ma dziś drogi, którą dostaje tekst. Pole tekstowe w ustawieniach (adres hosta, ścieżka exe, imię) wymaga nowego celu klawiatury albo projektu bez wpisywania tekstu.

### 1.5 Aktualizacja i kanał

- Klucz `update.channel` jest w drzewie: enum `UpdateChannel` z wartościami `release` i `prerelease`, domyślnie `release`. `src/MediaStation.Core/Config/Settings.cs:44-58 (UpdateSettings) @ 6437203c` Bilet `backlog/31` ma w drzewie status `done`.
- Updater dostaje kanał raz, przy konstrukcji, z configu wczytanego przy starcie. `src/MediaStation.App/CompositionRoot.cs:525-529 (StartRun) @ 6437203c`
- Kanał wybiera adres zapytania i funkcję decyzji. `src/MediaStation.App/Update/Updater.cs:312-320 (Decide) @ 6437203c`
- Strona shella nie zna kanału. Snapshot niesie tylko `available`, `version` i `phase`. `src/MediaStation.Core/Contracts/ShellSnapshot.cs:65-69 (UpdateSnapshot) @ 6437203c`
- Updater sprawdza przy starcie i co 24 h. Jest wyłączony bez `install.json` i na serwerze deweloperskim (digest lokatora Core, `docs/release.md`).

### 1.6 Instalacja, naprawa, usunięcie, wydanie

- `tools/install.ps1` ma parametry `-Package`, `-InstallRoot` (domyślnie `%LOCALAPPDATA%\Programs\MediaStation`), `-DataRoot`, `-TaskName`. `tools/install.ps1:47-62 (param) @ 6437203c`
- Kroki: (1) sprawdza zip, (2) rozpakowuje do folderu wersji, (3) tworzy foldery data root, (4) pisze `install.json`, (5) rejestruje zadanie „przy logowaniu”. `tools/install.ps1:64-162 (1. Validate the package) @ 6437203c`
- Zadanie działa jako bieżący użytkownik, bez podniesienia uprawnień (`RunLevel Limited`), i uruchamia `<wersja>\MediaStation.exe --supervise`. `tools/install.ps1:152-162 (5. The at logon task) @ 6437203c`
- Naprawa to ponowne uruchomienie skryptu. Skrypt pisze wtedy `install.json` i zadanie od nowa, ale nie wymienia plików zainstalowanej wersji (digesty lokatorów).
- Usunięcie produktu nie istnieje: `git grep -i -E "uninstall|Unregister-ScheduledTask" 6437203c -- tools/install.ps1 docs .github` nie daje wyniku.
- Wydanie publikuje dwa zasoby: zip i jego `.sha256`. Tag z `-` to prerelease. `.github/workflows/release.yml:117-126 (Publish the GitHub Release) @ 6437203c`
- Paczka to publikacja self-contained dla win-x64 (digest lokatora web, `tools/package.ps1`).
- Skrypt instalacji nie sprawdza i nie instaluje: WebView2 Runtime, Microsoft Edge, klienta Moonlight, plików configu.

### 1.7 Wpisy `moonlight`

- Start strumienia: `stream <host> <app> --display-mode borderless --mute-on-focus-loss`. `src/MediaStation.App/Hosts/Moonlight/MoonlightCli.cs:230-236 (BuildArguments) @ 6437203c`
- Tryb aplikacji (od `backlog/30`, status `done`): `Moonlight.exe` bez argumentów. `src/MediaStation.App/Hosts/Moonlight/MoonlightCli.cs:259-267 (BuildLaunch) @ 6437203c`
- Stop strumienia: `quit <host>`, z limitem 30 s. `src/MediaStation.App/Hosts/Moonlight/MoonlightCli.cs:282-286 (BuildQuitArguments) @ 6437203c`
- Aplikacja czyta z klienta tylko: klasy okien, kod wyjścia (tryb aplikacji) i pliki `%TEMP%\Moonlight-*.log`. `src/MediaStation.App/Hosts/Moonlight/MoonlightCli.cs:138-206 (ReadClientLogLines) @ 6437203c`
- Aplikacja nie czyta listy hostów ani listy aplikacji klienta i nie woła `list` ani `pair` (digest lokatora App).

### 1.8 Kto pisze do data root (bez logów)

| Plik | Kto i kiedy | Ochrona przed częściowym zapisem |
| --- | --- | --- |
| `config\input.json` (+ `.bak`) | `--calibrate-input --pick-keyboard` | plik `.tmp`, potem `File.Replace` z kopią |
| `audio-muted.json` | zmiana zbioru wyciszonych procesów | `.tmp`, flush, przeniesienie |
| `rejected-versions.json`, `probation.json` | supervisor | `AtomicFile` |
| `staging\handoff-<pid>.json`, prośba `--apply-version` | dziecko, CLI | `AtomicFile` |
| `staging\` zip i `.sha256` | Updater | `.partial`, potem przeniesienie |

- `AtomicFile` pisze `.tmp` i przenosi go na miejsce, bez flush na dysk. `src/MediaStation.App/Supervise/AtomicFile.cs:13-18 (WriteAllText) @ 6437203c`
- Jedyny dzisiejszy zapis pliku configu przez aplikację zostawia kopię `.bak`. `src/MediaStation.App/Calibration/InputConfigFile.cs:26-35 (ReplaceText) @ 6437203c`
- Żaden kod aplikacji nie pisze `apps.json` ani `settings.json`.

### 1.9 Testy

- Walidacja configu: `tests/MediaStation.Core.Tests/ConfigValidationTests.cs`, `ConfigPreflightTests.cs`, `CheckConfigModeTests.cs`; próbki w `tools/samples/config/` (digest lokatora Core).
- Fokus strony shella: `web/shell/src/focus.test.ts` i 13 innych plików testów w `web/shell/src`; komenda `npm test` w `web/` (digest lokatora web).
- Kontrakty host–strona: eksport schematów z rekordów Core (`Category=SchemaExport`), `npm run contracts`, potem `npm run typecheck`.
- Całość: `tools/run-gates.ps1`. Skrypt instalacji ma testy w `tests/MediaStation.Core.Tests/InstallScriptTests.cs`.
- Klasy `ShellBridge`, `ShellMessageGate` i `ShellOutbox` mają testy w projekcie Core (`ShellMessageGateTests`, `ShellBridgeTests`, `ShellOutboxTests`).

## 2. Moonlight: klient PC (`moonlight-qt`)

Źródło: repozytorium upstream na commicie `552bc3b5` (2026-12-22) i tagu `v6.2.0` (2026-10-03), czytane przez git, oraz 8 stron. Nic nie było budowane ani uruchamiane.

### 2.1 Linia poleceń

- Parser ma cztery akcje: `stream`, `quit`, `pair`, `list`. Bez argumentów startuje zwykłe GUI. **Żadna akcja nie wypisuje hostów.** [1]
- Składnia: `moonlight stream <host> "<app>" [opcje]`, `moonlight quit <host>`, `moonlight pair <host> [--pin <4 cyfry>]`, `moonlight list <host> [--csv] [--verbose]`. `<host>` to nazwa, UUID albo adres IP. [1]
- `list` wypisuje jedną nazwę aplikacji na linię. Z `--csv` wypisuje nagłówek `Name, ID, HDR Support, App Collection Game, Hidden, Direct Launch, Boxart URL` i wiersze. Format nie zmienił się od v4.2.0 do v6.2.0. [2]
- Od v6.2.0 `list` pyta hosta na żywo, więc host musi być włączony. Wcześniej wypisywał stan z pamięci, który bywał nieaktualny. [2] [11]
- Kody wyjścia `list`: 0 przy sukcesie, 1 przy błędzie zapytania, -1 gdy host nie odpowiada w 30 s albo nie jest sparowany. [2]
- Wada v6.2.0: CSV nie zabezpiecza cudzysłowu w nazwie aplikacji. Poprawka jest tylko na gałęzi master (2026-12-20). [2]
- `stream` wybiera aplikację tylko po nazwie (dokładne dopasowanie, bez wielkości liter). Nie przyjmuje id. Czeka do 30 s na hosta i do 10 s na aplikację. [3]
- `stream` i `pair` pokazują błąd w oknie dialogowym Qt i kończą się po jego zamknięciu. Wynik nie idzie na stdout ani w osobnym kodzie wyjścia (pewność: średnia). [4]
- Gdy na hoście działa inna aplikacja, `stream` pyta Tak/Nie, czy ją zakończyć. [4]
- Klient nie ma strażnika jednej instancji. Każde wywołanie CLI to osobny proces obok GUI i na tym samym magazynie ustawień (ostatnia część to wniosek badacza; pewność: średnia). [18]

### 2.2 Zapisane ustawienia

- Cały trwały stan idzie przez Qt `QSettings` z organizacją „Moonlight Game Streaming Project” i aplikacją „Moonlight”. [8] Wzorzec Qt dla Windows daje wtedy klucz rejestru `HKEY_CURRENT_USER\Software\Moonlight Game Streaming Project\Moonlight`. To jest wyprowadzone z dokumentacji Qt, nie odczytane z maszyny (pewność: średnia). [9]
- Hosty to tablica `hosts`: `hostname`, `customname`, `uuid`, `mac`, adresy i porty (lokalny, zdalny, IPv6, ręczny), `srvcert`, `nvidiasw`. [5]
- Każdy host ma zagnieżdżoną tablicę `apps`: `name`, `id`, `hdr`, `appcollector`, `hidden`, `directlaunch`. [6]
- Stan parowania nie jest zapisany. Tablica `hosts` to „znane hosty”, a nie „sparowane hosty”. Klient sprawdza parowanie na żywym hoście. [5]
- Tożsamość klienta to trzy klucze w tym samym magazynie: `uniqueid`, `certificate` (PEM) i `key` (klucz prywatny PEM, zapisany jawnie). [7]
- Zapis hostów usuwa i pisze od nowa całą tablicę `hosts`, z kopią `hostsbackup` na czas zapisu. [17]
- Nazwy kluczy hostów, aplikacji i tożsamości są identyczne w tagach v5.0.1, v6.1.0 i v6.2.0. [5]
- **Gałąź master zmieniła tożsamość hosta dzień przed tym biegiem:** commit `b9dd054b` (2026-12-22) dodaje klucz `serverid` i migruje zapisane hosty przy starcie. Zmiana nie jest w żadnym wydaniu. [10]
- Tryb portable włącza plik `portable.dat` w bieżącym katalogu procesu. Ustawienia są wtedy w pliku INI w tym katalogu. [8]
- Magazyn i linia poleceń nie mają oficjalnej dokumentacji poza `--help` i kodem. [14]

### 2.3 Parowanie

- Klient tworzy i pokazuje PIN. Człowiek wpisuje go na hoście (w Sunshine: w web UI). [14] [15]
- `pair <host> [--pin NNNN]` otwiera okno z PIN-em, czeka 10 s na hosta i kończy się dialogiem sukcesu albo błędu. [15]
- Po stronie klienta parowanie nie wymaga wpisywania tekstu, a dialogi obsługuje pad (pewność: średnia). [4] PIN i tak trzeba wpisać na hoście.
- Host, którego klient nie znalazł sam, człowiek dodaje w GUI przez wpisanie adresu IP. [14]

### 2.4 Okładki aplikacji

- Klient trzyma okładki jako `<cache>/boxart/<uuid hosta>/<id aplikacji>.png` i pobiera je tylko na żądanie. [13]
- Kolumna `Boxart URL` z `list --csv` to adres `file:` gotowego pliku albo placeholder. `list` kończy się, zanim pobranie w tle się skończy. [13]

### 2.5 Wydania i stabilność

- Ostatnie wydanie to v6.2.0 z 2026-10-03. Poprzednie to v6.1.0 z 2024-09-16. To jedno wydanie w dwa lata, przy aktywnej gałęzi master. [11]
- Zachowanie CLI zmieniało się w każdym wydaniu 6.x (gdzie idzie log, przekierowanie stdout, czas na wybudzenie hosta, dialog zamiast konsoli). [11]
- Zgłoszenie #2039: `stream` w 6.2.0 czasem kończy się „Failed to connect” po 30 s dla sparowanego hosta online (5 z 8 prób; 0 z 6 w 6.1.0). To jeden zgłaszający na macOS, ale kod jest wspólny. Po 6.2.0 nie ma wydania (pewność: średnia). [12]
- Wersje do 6.1.0 mają wadę: klient uruchomiony z CLI zostaje bez okna po nagłej utracie połączenia. v6.2.0 to naprawia. [19]
- Zgłoszenie #728 z 2022 r. prosi o listę hostów w CLI. Jest otwarte i bez odpowiedzi maintainera. [16]
- Bieg nie znalazł deklaracji maintainera, że CLI albo magazyn ustawień to stabilny interfejs dla innych programów.

### 2.6 Co jest stabilne między wersjami

| Interfejs | Od kiedy | Ocena |
| --- | --- | --- |
| `stream <host> <app>` | v0.6.0 (2018) [11] | Składnia stała. Zachowanie i błędy zmienne, wynik tylko w oknie. |
| `quit <host>` | v0.7.0 (2018) [11] | Składnia stała. |
| `list <host> --csv` | v4.2.0 (2022) [11] | Format stały. Od 6.2.0 na żywo. Jedyny interfejs z kodem wyjścia i wyjściem dla maszyny. |
| `pair <host> --pin` | v4.2.0 (2022) [11] | Składnia stała. Wynik tylko w oknie. |
| Klucze `QSettings` | te same w 5.0.1–6.2.0 [5] | Wewnętrzne, bez dokumentacji. Zmiana (`serverid`) czeka na wydanie. |

## 3. Moonlight: strona hosta (Sunshine i GameStream)

Źródło: Sunshine na commicie `63ef8c9f` (2026-12-22), moonlight-common-c na commicie `b9260364`, Apollo na commicie `adc5c5a0`, czytane przez git, oraz API GitHuba. Nic nie było budowane ani uruchamiane. Badacz dostał po wznowieniu mały budżet, więc ten rozdział ma jedną rundę.

### 3.1 Protokół GameStream na hoście Sunshine

- Sunshine ma dwa serwery GameStream. HTTP na porcie 47989 ma tylko `/serverinfo` i `/pair`. HTTPS na porcie 47984 ma `/serverinfo`, `/pair`, `/applist`, `/appasset`, `/launch`, `/resume` i `/cancel`. Web UI i API konfiguracji są na porcie 47990. [32]
- Każdy punkt HTTPS wymaga certyfikatu klienta, który host zna jako sparowany i włączony. Inny certyfikat dostaje XML ze `status_code="401"`. Przed parowaniem działają tylko `/serverinfo` i `/pair` przez HTTP. [32]
- `/serverinfo` przez HTTP zwraca między innymi `hostname`, `uniqueid`, `appversion`, `state` i `currentgame`. Nie wymaga parowania. `PairStatus` ma wartość 1 tylko przez HTTPS. [32]
- `/applist` zwraca dla każdej aplikacji `AppTitle`, `ID` i `IsHdrSupported`. `/appasset?appid=N` zwraca okładkę jako PNG. [32]
- `/launch` tylko przygotowuje sesję i zwraca adres RTSP. Strumień wymaga potem całego stosu RTSP i mediów, czyli klienta Moonlight. [32]
- Host ogłasza się przez mDNS jako `_nvstream._tcp` z portem 47989. Rekord TXT jest pusty, więc reszta danych pochodzi z `/serverinfo`. [42]

### 3.2 Parowanie w protokole

- Klient liczy klucz AES z soli i PIN-u, wysyła `/pair?phrase=getservercert` i czeka, aż człowiek wpisze PIN na hoście. Potem są trzy wymiany wyzwań przez HTTP i ostatnie wywołanie przez HTTPS. [33]
- W Sunshine PIN ma dokładnie 4 cyfry. PIN wpisuje człowiek w web UI albo skrypt przez `POST /api/pin`. [32]
- Od zmiany z 2026-09-02 `POST /api/pin` wymaga pola `pairing_id`, które daje `GET /api/pin`. Ta zmiana jest w ostatnim stabilnym wydaniu Sunshine. [40]
- Biblioteka moonlight-common-c dostała 2026-12-09 maszynę stanów parowania. Opis commita zaleca migrację klientów, żeby obsługiwały „crypto-agility for PQC and other future pairing protocol changes”. [34] Gałąź master klienta `moonlight-qt` już jej używa, a wydanie v6.2.0 jest starsze. [52]
- Nowy domyślny klucz klienta w bibliotece to RSA-4096. Nagłówek biblioteki mówi, że GeForce Experience paruje tylko z certyfikatem RSA-2048. [35]

**Wniosek:** protokół parowania właśnie się zmienia. Własna implementacja parowania w MediaStation musiałaby gonić tę zmianę.

### 3.3 Implementacje i licencje

- `moonlight-qt`, moonlight-common-c i pozostałe aktywne klienty organizacji moonlight-stream mają licencję GPL-3.0. [36] Sunshine ma licencję GPL w wersji 3. [44]
- Bieg nie znalazł biblioteki .NET ani Python dla warstwy HTTP i parowania (trzy wyszukiwania repozytoriów i jedno w sieci). Każda znaleziona implementacja klienta ma licencję GPL-3.0 albo AGPL-3.0 (pewność: średnia). [37]
- Najbliższy precedens w .NET to wtyczka Playnite `MoonlightAppImport` (C#, AGPL-3.0). Jej opis mówi, że importuje gry z serwera Sunshine albo Apollo i otwiera je przez Moonlight. Bieg zna ją tylko z opisu repozytorium. [37]

### 3.4 Drugi program na tożsamości Moonlight

- Sunshine autoryzuje żądanie tylko po certyfikacie klienta. Parametr `uniqueid` zmienia tylko pole `PairStatus`. Program, który pokaże ten sam certyfikat i klucz prywatny co Moonlight, dostanie więc `/applist`. [32]
- Jeden mały projekt tak robi: `moonlight-audio-cli` (macOS, 10 commitów) czyta `certificate`, `key` i `uniqueid` z ustawień Moonlight w trybie tylko do odczytu i woła `/serverinfo`, `/applist` i `/launch`. Jego README ostrzega, że jednoczesne użycie trzeba przetestować. [49]
- Klient zapisuje nową tożsamość, gdy nie umie odczytać zapisanej (rozdział 2.2). Drugi program może więc tylko czytać. [7]
- Zgłoszenie #1576 z 2025-04-12 prosi o eksport tożsamości i opcję `--token`. Jest otwarte i bez odpowiedzi. [50]
- Bieg nie znalazł wypowiedzi maintainera o takim użyciu tożsamości.

### 3.5 API konfiguracji Sunshine

- API działa przez HTTPS na porcie 47990, z certyfikatem hosta. Każde wywołanie wymaga HTTP Basic z jednym loginem i hasłem administratora. Adres spoza ustawienia `origin_web_ui_allowed` dostaje 403. Ścieżki nie mają numeru wersji. [38]
- `GET /api/apps` zwraca listę aplikacji jako JSON. Są też trasy dla PIN-u, klientów, configu, okładek, logów i restartu. Żadna trasa nie startuje strumienia. [38]
- Wywołania POST i DELETE wymagają tokenu CSRF. Żądanie bez nagłówków `Origin` i `Referer` jest z tego zwolnione. [39]
- Pliki API zmieniały się co najmniej 9 razy w dwa lata: kody błędów, kształt JSON, CSRF, wylogowanie, ścieżka bazowa. Basic auth zostało bez zmian. [41]

**Wniosek:** to API daje listę aplikacji bez parowania, ale MediaStation musiałaby trzymać hasło administratora hosta, a kształt API zmienia się często. Nie nadaje się na źródło listy.

### 3.6 Hosty w ekosystemie

- **Sunshine.** Ostatnie stabilne wydanie to v2026.914.233613 z 2026-09-15. Najnowsze prerelease jest z 2026-12-22. Noty stabilnego wydania nie wymieniają zmiany protokołu ani API. [43] Repozytorium ma pięć tagów z 2025 r. i sześć z 2026 r.; bieg potwierdził rodzaj wydania tylko dla dwóch (pewność: średnia). [51]
- **Apollo** (fork Sunshine). Ostatni tag jest z 2025-09-27, a ostatni push z 2026-05-21. [45] Apollo ma te same porty i siedem tras HTTPS oraz dodaje uprawnienia per klient, sprawdzane w `/applist` i `/launch`. [46] Jego API konfiguracji różni się od Sunshine: logowanie przez cookie, inne trasy, brak tokenu CSRF. [47]
- **GameStream NVIDII.** NVIDIA ogłosiła w grudniu 2022 r. koniec GameStream na SHIELD TV. To źródło wtórne i stare. [48] Bieg nie ustalił stanu hosta GeForce Experience w 2026 r.

### 3.7 Drogi do listy hostów i aplikacji

| Droga | Co daje | Ryzyko |
| --- | --- | --- |
| A. CLI klienta: `list <host> --csv` | Aplikacje hosta z id i okładką, kod wyjścia. Bez kodu GPL i bez kluczy w MediaStation. | Nie daje listy hostów. Do 30 s na odpowiedź. Na żywo dopiero od 6.2.0. Wada cudzysłowu w CSV. |
| B. Odczyt `QSettings` klienta (rejestr) | Lista znanych hostów z nazwą i adresami. | Format wewnętrzny, bez dokumentacji. Zmiana `serverid` czeka na wydanie. Ścieżka rejestru nie była sprawdzona na maszynie. |
| C. `/serverinfo` przez HTTP (port 47989) | Nazwa hosta, `uniqueid`, stan. Bez parowania i bez certyfikatu. | Jedno żądanie GET i XML. Nie daje listy aplikacji. |
| D. Własny klient HTTPS na tożsamości Moonlight | `/applist` i `/appasset` szybko, bez okna. | Czytanie klucza prywatnego innego programu. Brak wypowiedzi maintainera. Tylko jeden mały precedens. |
| E. Własne parowanie i własna tożsamość | Pełna niezależność od klienta. | Protokół w trakcie zmiany. Znane implementacje tylko na GPL-3.0 albo AGPL-3.0. |
| F. API konfiguracji Sunshine | Lista aplikacji jako JSON. | Hasło administratora hosta. Częste zmiany. Tylko Sunshine. |

Rekomendacja jest w rozdziale 10: drogi A i C, droga B jako import za jednym szwem, drogi D, E i F nie w tej inicjatywie.

## 4. Ustawienia i kreator w obecnym stacku

Ten rozdział łączy fakty z rozdziału 1. Wymiar „wzorce UI ustawień w sieci” (biblioteki fokusu, wytyczne 10-foot) nie był badany (limit użycia); patrz rozdział 14.

### 4.1 Co jest dziś w JSON i co musi mieć UI

| Ustawienie | Dziś | Propozycja |
| --- | --- | --- |
| Kafelki (`apps.json`) | ręczna edycja | UI: dodaj, usuń, zmień kolejność. Typ `web` z listy serwisów, które mają sterownik. Typ `moonlight` z listy hostów i aplikacji. |
| `update.channel` | `settings.json` | UI: przełącznik (rozdział 7). |
| `moonlightExe` | `settings.json` | Wykrycie automatyczne. UI pokazuje tylko „znaleziono” albo „brak klienta”. |
| Pilot i klawiatura (`input.json`, `devices`) | tryb CLI `--calibrate-input` | Krok kreatora „naucz pilota”, na logice kalibracji z Core. |
| `gamepadHome`, `gamepad.*`, `timing.*` | `input.json` | Zostają w JSON. Domyślne wartości są w kodzie. |
| Timeouty (`startingTimeout` i 6 innych) | `settings.json` | Zostają w JSON. Domyślne wartości są w kodzie. |
| `update.repo` | `settings.json` | Nie w UI. |
| `ratingPendingDays` | `settings.json`, nieużywany | Nie w UI. |
| Imię w powitaniu | stała `Eliza` w kodzie | Nowe ustawienie i pole w kreatorze, gdy instalują inne osoby. |
| Język UI | brak; teksty polskie w kodzie | Pytanie do użytkownika (rozdział 13). |

### 4.2 Jak walidować

- Użyć tej samej funkcji co start: `ConfigValidation.Validate` na tekście z pamięci, przed zapisem. Wzór już jest w `KeyboardButtonMapping` (rozdział 1.1).
- Błąd ma ścieżkę JSON (na przykład `$.update.channel`), więc UI może go przypisać do pola.
- Powody są dziś polskimi zdaniami. UI w dwóch językach wymaga kodów powodów.
- `Validate` nie ma wejścia dla jednego pliku: wywołanie z jednym kluczem zgłasza dwa pozostałe pliki jako „brak pliku”, więc wołający filtruje wynik (digest analizatora 1).

### 4.3 Jak zapisywać i stosować

- Zapis: jeden pisarz w App, wzór z `InputConfigFile` (plik `.tmp`, zamiana, kopia `.bak`). Edycja jako drzewo JSON, żeby zachować klucze, których UI nie zna.
- Zastosowanie: config jest czytany raz, przy starcie. Zmiana działa więc po restarcie procesu dziecka albo wymaga nowej drogi „zastosuj na żywo” dla wybranych kluczy.
- Restart jest tani dla użytkownika: aplikacje (przeglądarki, Moonlight) żyją dalej, a nowe dziecko je adoptuje (AD-10 w architekturze). Supervisor nie ma dziś kodu wyjścia „uruchom mnie ponownie”: kody 3, 6 i 10 nie dają restartu, a inne idą z backoffem jak awaria.
- Każdy zapis w `config\` zmienia czas zapisu, który czyta supervisor. Wpis `configErrors` z listy odrzuconych wersji wtedy znika i Updater znów oferuje tę wersję (rozdział 1.1).

### 4.4 Jak migrować

- Pliki configu nie mają wersji schematu.
- Walidacja odrzuca nieznane pola. To koliduje z rollbackiem: wersja N+1 zapisuje nowy klucz, potem trzy nieudane starty cofają instalację do wersji N, a wersja N odrzuca config z kluczem, którego nie zna. Użytkownik widzi wtedy ekran błędu bez wejścia (wniosek z rozdziałów 1.1 i AD-17).
- `install.json` ma już inną regułę: zmiany tylko addytywne, a starszy exe pomija nieznane pole (AD-17).
- Drogi wyjścia: (a) nowe klucze idą do nowego pliku, którego starsze wersje nie czytają; (b) od wybranej wersji config toleruje nieznane pola z ostrzeżeniem, a ta wersja jest dolną granicą rollbacku; (c) pisarz dodaje nowy klucz dopiero po końcu okresu próbnego. Wybór należy do architektury (AD-NEW-recon-2).

### 4.5 Kreator pierwszego uruchomienia

Decyzja użytkownika z 2026-11-29: kreator używa tych samych ekranów co ustawienia. Z kodu wynikają trzy warunki wstępne:

1. **Config startowy.** Dziś brak pliku to błąd. Kreator potrzebuje trybu „brak configu = pierwsze uruchomienie” albo plików domyślnych, które pisze instalator lub aplikacja.
2. **Wejście bez configu.** `InputHub` powstaje dopiero po poprawnym configu. Kreator potrzebuje wbudowanej mapy wejścia (pad ma już wartości domyślne w kodzie; pilot nie ma).
3. **Nowe ekrany i wiadomości.** Strona ma dwa ekrany i pięć typów wiadomości do hosta. Ustawienia wymagają nowych wartości `ShellScreen`, nowych intencji (odczyt i zapis ustawień) i nowych stref fokusu. Kontrakty generuje się z rekordów Core (AD-16), a `App.tsx` nie skompiluje się bez obsługi nowego ekranu.

## 5. Instalator graficzny (kształt: wybór)

### 5.1 Wymagania

Wymagania pochodzą z architektury (AD-17, AD-11) i z notatek inicjatywy, nie z sieci.

Bramki: G1 kreator graficzny dla osoby innej niż autor; G2 instalacja per użytkownik, bez praw administratora; G3 zgodność z własnym updaterem (foldery wersji obok siebie, przepinane zadanie, sprzątanie starych wersji), a deinstalator usuwa też foldery, których instalator nie zapisał; G4 budowa bez człowieka na GitHub Actions; G5 licencja pozwala na darmowe użycie w projekcie open source albo prywatnym; G6 wynik da się podpisać Authenticode.

Preferencje z wagami: koszt (3), zdrowie narzędzia (3), własne kroki (zadanie, plik JSON, WebView2, wykrycie Edge i Moonlight) (3), czysta deinstalacja i naprawa przez ponowne uruchomienie (2), winget (1), polski i angielski (1), krzywa nauki (1).

### 5.2 Przesiew kandydatów

| Kandydat | Wynik | Powód |
| --- | --- | --- |
| Inno Setup 7 | zostaje | Kreator, instalacje bez administratora, skrypty i podpis są w dokumentacji. [21] |
| NSIS 3 | zostaje, z lukami | Kreator, skrypty, „completely free for any use”. [26] Tryb per użytkownik (G2) i podpis (G6) nie mają dowodu w przeczytanych stronach. |
| WiX 7 (MSI + Burn) | zostaje, z ryzykiem G3 i warunkiem G5 | Windows Installer umie przywrócić brakujący albo zamieniony komponent. [30] Binaria wymagają przyjęcia OSMF EULA. [23] [24] |
| Velopack | odpada: G1 i G3 | `Setup.exe` jest „one-click” i nie pokazuje kreatora. Instaluje własny układ (`current`, `Update.exe`) i sam prowadzi aktualizację. [27] Jego ścieżka MSI zmieniała się w wydaniach z 2026 r. [28] |
| MSIX + App Installer | odpada: G3 i G2 | Pliki pakietu są tylko do odczytu w `C:\Program Files\WindowsApps`, a Windows blokuje start po ich zmianie. [29] |
| Squirrel.Windows i forki | odpada bez dowodu | Tylko streszczenie z wyszukiwarki mówi, że projekt przeszedł do Velopack. Nie sprawdzone. |
| Advanced Installer | nie oceniony | Strona cennika zwróciła HTTP 403. To nie jest dowód na niespełnienie bramki. |

### 5.3 Dowody dla finalistów

- **Inno Setup.** Stabilna wersja to 7.1.1 z 2026-10-28; podgląd 7.2.0 z 2026-11-23; linia 6.x dalej dostaje wydania. [22] Lista funkcji: instalacje administracyjne i nieadministracyjne, kreator, silnik skryptów Pascal, uruchamianie programów przed, w trakcie i po instalacji, wiele języków, tryb cichy, pełna deinstalacja, podpis instalatora i deinstalatora. [21]
- **Licencja Inno Setup.** Użytkownik komercyjny jest proszony o zakup licencji, ale zakup „nie jest ściśle wymagany”. Komercyjny to organizacja nastawiona na zysk albo osoba z przychodem ponad 5000 USD rocznie. Darowizny dla projektu open source liczą się do tego progu. Strona nie pokazała cen. [20]
- **NSIS.** Wersja 3.13 z 2026-09-27. [25] Strona funkcji (ostatnia edycja 2022, starsza niż próg świeżości): darmowy do każdego użytku, język skryptów, wtyczki, kreator, ponad 40 tłumaczeń, tryb cichy, generowany deinstalator. [26]
- **WiX.** Wersja 7.0.1 z 2026-10-26, po 7.0.0 z 2026-04-06. [23] v7 przyjmuje Open Source Maintenance Fee v1.1 z progiem przychodu 10 000 USD rocznie; narzędzia CLI wymagają potwierdzenia EULA, a sposób potwierdzenia w CI nie był czytany. [24] Każda główna wersja niosła zmiany łamiące. [24]
- **Kto jest właścicielem plików (G3).** Windows Installer z założenia naprawia instalację, gdy komponent zniknął albo został zamieniony. [30] Wniosek: pliki z MSI, które potem usuwa albo zamienia własny updater, mogą wrócić przy naprawie; ryzyko zależy od sposobu budowy pakietu. Dla Inno Setup i NSIS bieg nie ma pozytywnego dowodu, że takiego mechanizmu nie ma; lista funkcji go nie wymienia. [21] [26]
- **winget.** Manifest zna typy `inno`, `nullsoft`, `wix`, `msi`. Dla `inno` i `nullsoft` klient sam ustawia przełączniki trybu cichego. [31] winget łączy manifest z programem przez wpis w „Dodaj lub usuń programy”. Wniosek: aplikacja, która aktualizuje się sama, musi aktualizować wersję w tym wpisie, inaczej winget proponuje zbędną aktualizację. [31]

### 5.4 Macierz decyzji

Skala: 2 = jest dowód, że spełnia; 1 = brak dowodu w tym biegu albo spełnia z warunkiem; 0 = dowód ryzyka. Wiele komórek ma wartość 1 z powodu braku dowodu, więc wynik jest wskazaniem, nie pomiarem. Wagi można zmienić i policzyć od nowa.

| Preferencja (waga) | Inno Setup 7 | NSIS 3 | WiX 7 |
| --- | --- | --- | --- |
| Koszt (3) | 2: bez opłaty poniżej progu [20] | 2: darmowy [26] | 1: bez opłaty poniżej progu, EULA [24] |
| Zdrowie narzędzia (3) | 2: wydania 10 i 11/2026 [22] | 1: wydanie 09/2026, rytm nieczytany [25] | 1: jedna poprawka od 04/2026, zmiany łamiące [23] [24] |
| Własne kroki (3) | 2: Pascal i uruchamianie programów [21] | 2: skrypty i wtyczki [26] | 1: brak dowodu |
| Deinstalacja i naprawa (2) | 1: pełna deinstalacja; naprawa bez dowodu [21] | 1: generowany deinstalator; naprawa bez dowodu [26] | 1: naprawa jest, ale to ryzyko G3 [30] |
| winget (1) | 2 [31] | 2 [31] | 2 [31] |
| Polski i angielski (1) | 1: wiele języków, polski bez dowodu [21] | 1: 40+ tłumaczeń, polski bez dowodu [26] | 1: brak dowodu |
| Krzywa nauki (1) | 1: brak dowodu | 1: brak dowodu | 1: brak dowodu |
| **Suma ważona (maks. 28)** | **24** | **21** | **15** |

### 5.5 Werdykt

- **Wybór: Inno Setup 7.** Ma dowód dla G1, G2 i G6 z własnej dokumentacji, aktywne wydania i licencję bez opłaty dla projektu poniżej progu. Dla G3 nie ma mechanizmu naprawy na liście funkcji.
- **Drugi: NSIS 3.** Wygrywa, gdy licencja Inno Setup staje się problemem (przychód albo darowizny ponad 5000 USD rocznie bez chęci zakupu licencji) albo gdy test pokaże wadę Inno Setup w instalacji per użytkownik.
- **Najmocniejszy argument przeciw wyborowi:** każda komórka, która dzieli dwóch pierwszych, stoi na jednym źródle wydawcy narzędzia. Bramki G3 i G4 dla Inno Setup nie mają pozytywnego dowodu, a zachowanie deinstalatora wobec folderów, których instalator nie zapisał, nie było czytane.
- **Najtańsze zabezpieczenie odwrotu:** logika instalacji zostaje w produkcie, a nie w skrypcie instalatora. Instalator jest cienką powłoką: pokazuje kreator, rozpakowuje paczkę i woła produkt (na przykład `MediaStation.exe --install` i `--uninstall`), który robi to, co dziś `install.ps1`. Wymiana Inno Setup na NSIS to wtedy jeden bilet, a testy logiki zostają w bramce.
- **Świeżość:** ten wybór trzeba odświeżyć, gdy ktoś działa na nim po dwóch kwartałach.

## 6. Podpis kodu i SmartScreen

Źródło: 12 stron otwartych w tym biegu. Cztery strony Microsoft Learn przyszły jako pełny tekst. Pozostałe strony przyszły przez model streszczający narzędzia pobierania, więc ich cytaty są przekazane, a nie przeczytane wprost. Badacz nie dotarł do pytania o fałszywe alarmy antywirusów.

### 6.1 Co pokazuje Windows 11

- Plik bez podpisu dostaje ostrzeżenie „Windows protected your PC”, a użytkownik musi wybrać „Run anyway”. [53]
- Plik z ważnym podpisem, ale bez reputacji, też dostaje ostrzeżenie. Różnica: okno pokazuje sprawdzoną nazwę wydawcy. [53]
- SmartScreen ma dwa sygnały: reputację certyfikatu wydawcy i reputację skrótu pliku. Ostrzeżenie znika po „kilku tygodniach i setkach czystych instalacji”; Microsoft nie podaje progu. [53]
- Plik bez podpisu zaczyna od zera w każdej wersji. Plik podpisany tym samym certyfikatem może dziedziczyć reputację wydawcy. [53]
- Certyfikat EV nie daje już natychmiastowej reputacji. Microsoft pisze, że to zachowanie usunięto w 2024 r. i że dopłata do EV tylko z powodu SmartScreen „is no longer justified”. [54]
- Smart App Control pyta najpierw usługę w chmurze o reputację. Gdy usługa nie ma pewnej oceny, aplikacja działa tylko z ważnym podpisem. Plik bez podpisu jest blokowany i nie ma obejścia dla jednej aplikacji. [55]
- Smart App Control nie działa na każdym urządzeniu: bywa wyłączony na urządzeniu zarządzanym, w trybie dewelopera, w trybie S i bez opcjonalnych danych diagnostycznych. [55]
- SmartScreen w powłoce sprawdza przy otwarciu plik, który ma znacznik Mark of the Web. To źródło jest starsze niż próg świeżości. [63]
- Microsoft nie ma dla zwykłych użytkowników zgłoszenia pliku do przeglądu reputacji. Reputacja rośnie tylko z liczbą pobrań. [53]

### 6.2 Pliki, które pobiera własny updater

- Smart App Control sprawdza podpis każdego pliku wykonywalnego, nie tylko pobranego z internetu, i blokuje plik bez podpisu, który nie ma dobrej reputacji. [53]
- Dla SmartScreen strony Microsoft mówią tylko o plikach „pobranych” i o plikach ze znacznikiem Mark of the Web. Żadna przeczytana strona nie mówi, że plik bez znacznika jest pomijany (pewność: niska). [53] [63]

**Wniosek:** podpis samego instalatora nie wystarcza na urządzeniu z Smart App Control. Pliki każdej aktualizacji, które rozpakowuje Updater, też potrzebują podpisu albo reputacji. Podpis musi więc być krokiem workflow wydania (zip i instalator), a nie tylko krokiem budowy instalatora.

### 6.3 Opcje podpisu

| Opcja | Kto może (osoba fizyczna w UE) | Koszt roczny | GitHub Actions | Skutek w SmartScreen |
| --- | --- | --- | --- | --- |
| Bez podpisu | każdy | brak | brak kroku | Ostrzeżenie w każdej wersji; Smart App Control blokuje bez reputacji. [53] [55] |
| Azure Artifact Signing | Nie jako osoba: osoby tylko z USA i Kanady. Organizacje z UE tak. [56] [54] | około 9,99 USD miesięcznie (pewność: średnia) [54] | Oficjalna akcja, runner Windows, OIDC albo sekret, bez tokenu. [62] | Na początku ostrzeżenie; reputacja wydawcy rośnie. [53] |
| Certum Open Source, chmura | Tak: certyfikat na osobę z prefiksem „Open Source Developer”. Wymagane dokumenty nie są potwierdzone. [58] | 49 EUR za certyfikat; okres ważności nie jest potwierdzony [57] | Opisany tylko przepływ interaktywny z aplikacją mobilną; brak słowa o CI. [58] | Jak każdy ważny certyfikat: na początku ostrzeżenie. [53] |
| Certum Open Source, karta | Tak, jak wyżej. [58] | 69 EUR za zestaw; 25 EUR za certyfikat na posiadaną kartę [57] | Fizyczna karta i czytnik; na runnerze hostowanym nie zadziała (wniosek badacza). [58] | Jak wyżej. [53] |
| SignPath Foundation | Projekt z licencją OSI, bez części zamkniętych; przyjęcie nie jest gwarantowane. [59] | darmowe [59] | Wymaga automatycznej, weryfikowalnej budowy i ręcznej zgody na każde wydanie. [59] | Wydawcą w oknie jest SignPath Foundation, nie autor. [59] |
| Certyfikat komercyjny OV albo IV | IV dla osób co najmniej w jednym CA. [61] | 150–300 USD; Certum Standard od 139 EUR [54] [57] | Token USB blokuje runner hostowany; HSM w chmurze albo usługa podpisu działa. [60] [61] | Na początku ostrzeżenie; reputacja rośnie. [53] |
| Certyfikat komercyjny EV | nie badane dla osób | od 400 USD; Certum EV od 329 EUR [54] [57] | Jak OV. [60] | Jak OV od 2024 r. [54] |
| Microsoft Store, pakiet MSIX | Tak, konto darmowe, cały świat. [54] | darmowe [54] | nie badane | Bez ostrzeżenia: Microsoft podpisuje pakiet. [54] |

### 6.4 Reguły wspólne dla każdego certyfikatu

- Certyfikat wydany od 2026-03-01 jest ważny najwyżej 460 dni. Każdy publicznie zaufany certyfikat odnawia się więc mniej więcej co rok. [60]
- Od 2023-06-01 klucz prywatny musi być w module sprzętowym: własny token, rozwiązanie w chmurze albo usługa podpisu. [60] Wniosek: plik certyfikatu z kluczem, trzymany jako sekret repozytorium, nie jest już drogą.
- Rady Microsoft: podpisuj każde wydanie, nie zmieniaj podpisanych plików i trzymaj jedną tożsamość podpisu, bo zmiana certyfikatu wpływa na sygnał zaufania do wydawcy. [53]
- Azure Artifact Signing dla organizacji wymaga podmiotu prawnego, identyfikatora firmy, strony i adresu e-mail w domenie podmiotu. Weryfikacja trwa od 1 do 30 dni roboczych. [56]

### 6.5 Wnioski dla tej inicjatywy

- Żadna opcja nie usuwa ostrzeżenia SmartScreen od pierwszego dnia, poza pakietem MSIX ze Store. MSIX odpadł jednak w rozdziale 5.2 (bramki G2 i G3).
- Podpis daje od pierwszego dnia trzy rzeczy: nazwę wydawcy w oknie, start na urządzeniu z Smart App Control i reputację, która przechodzi między wersjami.
- Dwie tanie opcje (Certum Open Source i SignPath Foundation) zależą od decyzji o open source. Decyzja o licencji jest więc przed decyzją o podpisie.
- Azure Artifact Signing ma najlepsze dopasowanie do CI, ale wymaga organizacji. To pytanie do użytkownika (rozdział 13).
- SignPath Foundation i Certum w chmurze mają krok ręczny przy każdym wydaniu. Dzisiejszy workflow publikuje wydanie sam, zaraz po tagu (rozdział 1.6). Podpis zmieni więc przebieg wydania.

## 7. Przełącznik kanału aktualizacji

### 7.1 Co już jest

- Klucz `update.channel` jest w drzewie od biletu `backlog/31` (status `done`): enum `release` albo `prerelease`, domyślnie `release` (rozdział 1.5).
- Updater dostaje kanał raz, przy konstrukcji. Zmiana klucza działa więc po restarcie procesu dziecka. AD-17 mówi to samo i zostawia przełącznik w UI tej inicjatywie.
- Snapshot dla strony nie niesie kanału (rozdział 1.5). Strona nie umie dziś pokazać bieżącej wartości.
- Workflow wydania oznacza tag z `-` jako prerelease, a każdy inny jako latest (rozdział 1.6).
- AD-17: powrót na `release` nie cofa wersji. Użytkownik zostaje na prerelease, aż wyjdzie nowsze wydanie stabilne.
- Updater jest wyłączony bez `install.json` i na serwerze deweloperskim (rozdział 1.5).

### 7.2 Czego brakuje

1. **Droga zapisu.** Przełącznik zapisuje `settings.json`. To ten sam pisarz configu co dla reszty ustawień (rozdział 4.3).
2. **Droga zastosowania.** Do wyboru: restart dziecka po zapisie albo wymiana kanału w działającym Updaterze. Restart jest zgodny z AD-17 i działa dla każdego klucza. Po restarcie Updater sprawdza wydania od razu, bo sprawdza przy starcie.
3. **Stan dla strony.** Strona musi dostać bieżący kanał, bieżącą wersję i informację „aktualizacje wyłączone”. To nowe pola kontraktu (AD-16).
4. **Tekst dla człowieka.** Ekran musi mówić dwie rzeczy: wersja testowa może mieć błędy, a powrót na kanał stabilny nie cofa wersji.

### 7.3 Skutki uboczne

- Zapis `settings.json` zmienia czas zapisu w `config\`. Supervisor usuwa wtedy z listy odrzuconych wersji wpisy z powodem `configErrors`, a Updater znów oferuje taką wersję (rozdział 1.1). Dla przełącznika kanału to zachowanie jest do przyjęcia, ale architektura musi je znać.
- Rollback po trzech nieudanych startach chroni użytkownika kanału `prerelease` (AD-17). Klucz `update.channel` zna każda wersja od `backlog/31`, więc rollback nie odrzuci configu z tym kluczem. Wersje starsze niż `backlog/31` odrzucą go jako nieznane pole; to granica rollbacku do sprawdzenia w architekturze.

## 8. Wnioski z połączenia wymiarów

1. **Pisarz configu jest fundamentem.** Ustawienia, kreator, przełącznik kanału i kafelki Moonlight zapisują pliki w `config\`. Dziś aplikacja zapisuje tylko `input.json` w trybie CLI. Pierwszy epik musi dać jedną drogę: walidacja tekstu, zapis atomowy, kopia, zastosowanie.
2. **Ścisła walidacja koliduje z rollbackiem.** Każdy nowy klucz w trzech istniejących plikach może po rollbacku dać ekran błędu bez wejścia (rozdział 4.4). Tę regułę trzeba ustalić przed pierwszym biletem, który dodaje klucz.
3. **Kafelek Moonlight nie potrzebuje nowego klucza.** `apps.json` zna już wpis `moonlight` z polami `host` i `app`, a start strumienia po nazwie aplikacji już działa (rozdział 1.7). Lista hostów i aplikacji może więc służyć tylko do wyboru w ustawieniach, a wynik to zwykły wpis w `apps.json`. Taki zapis jest bezpieczny przy rollbacku.
4. **Jedyny interfejs Moonlight z wyjściem dla maszyny to `list <host> --csv`.** Lista hostów nie ma polecenia. Start i parowanie pokazują wynik tylko w oknie. MediaStation powinna więc trzymać własną listę hostów, a parowanie oddać oknu klienta.
5. **Parowanie da się zrobić padem, ale nie bez drugiego urządzenia.** Klient pokazuje PIN, a człowiek wpisuje go w web UI hosta (rozdziały 2.3 i 3.2). MediaStation może tylko poprowadzić człowieka; nie usunie tego kroku bez hasła administratora hosta.
6. **Kreator ma trzy warunki wstępne w hoście, nie w UI:** start bez configu, wejście bez configu i droga tekstu do strony (rozdziały 1.1, 1.4, 4.5). Bez nich ekrany kreatora nie mają jak działać.
7. **Instalator i kreator dzielą pracę.** Gdy aplikacja sama tworzy config startowy, instalator nie pisze configu i zostaje cienki. To wzmacnia zabezpieczenie odwrotu z rozdziału 5.5.
8. **Podpis obejmuje aktualizacje, nie tylko instalator** (rozdział 6.2). Krok podpisu należy do workflow wydania, przed liczeniem skrótu `.sha256`, bo Updater sprawdza skrót paczki.
9. **Licencja jest bramką dla trzech tematów:** tanich opcji podpisu (rozdział 6.5), dokumentacji dla innych osób i pytania, czy instalator może nieść klienta Moonlight (GPL-3.0). Bieg nie badał obowiązków GPL przy dystrybucji (rozdział 14).
10. **Język jest kosztem przekrojowym.** Teksty strony i powody błędów walidacji są polskimi zdaniami w kodzie (rozdziały 1.2 i 4.2). Drugi język dotyka strony, Core, instalatora i dokumentacji.
11. **Wersja klienta Moonlight ma dolną granicę 6.2.0.** Tylko ta wersja pyta hosta na żywo w `list` i naprawia okno po utracie połączenia. Ta sama wersja ma zgłoszenie #2039 o zawodnym `stream` (rozdział 2.5). Nowszego wydania nie ma.

## 9. Dowody przeciwne i słabe miejsca

Tryb red team nie działał w tym biegu (ustawienie `red_team: off`), a runda niezależnej weryfikacji nie odbyła się (limit użycia). Ten rozdział zbiera dowody przeciwne, które badacze znaleźli sami.

- **Moonlight jako zależność.** Jedno wydanie w dwa lata, zachowanie CLI zmienne w każdym wydaniu 6.x, zgłoszenie #2039 bez poprawki w wydaniu (rozdział 2.5). Magazyn ustawień jest wewnętrzny, a zmiana `serverid` czeka na wydanie (rozdział 2.2). Bieg nie znalazł deklaracji stabilności CLI.
- **Ścieżka rejestru klienta** jest wyprowadzona z dokumentacji Qt, a nie odczytana z maszyny (rozdział 2.2).
- **Protokół parowania się zmienia** (rozdział 3.2). To argument przeciw własnej implementacji, ale też ryzyko dla `pair` w przyszłych wersjach klienta.
- **Inno Setup.** Bramki G3 i G4 nie mają pozytywnego dowodu. Każda komórka macierzy, która dzieli Inno Setup i NSIS, stoi na stronie wydawcy narzędzia (rozdział 5.5).
- **Podpis nie usuwa ostrzeżenia** przy pierwszych wydaniach (rozdział 6.1). Koszt podpisu może więc nie dać efektu, którego użytkownik oczekuje.
- **Ceny Certum** mają jedno źródło (wydawcę). Okres ważności i wymagane dokumenty nie są potwierdzone (rozdział 6.3).
- **Sprzeczności w źródłach Microsoft:** ta sama strona FAQ mówi, że Smart App Control da się włączyć bez czystej instalacji i że wymaga resetu. Streszczenie wyszukiwarki mówi o wstrzymaniu przyjęć osób do Artifact Signing; strony Learn są nowsze i mówią, że osoby z USA i Kanady są przyjmowane (digest A4).
- **Sprzeczność Sunshine:** dokumentacja API pomija część tras, które są w kodzie (digest A2). Kod jest źródłem prawdy.
- **Apollo** nie ma zmian od maja 2026 r. (rozdział 3.6). Wsparcie drugiego hosta może być wsparciem martwego projektu.
- **Wymiary bez badania:** wzorce UI ustawień dla ekranu TV (A6) oraz licencja i wsparcie projektu open source (A5). Rekomendacje dla nich stoją tylko na kodzie repozytorium.

## 10. Rekomendacje

Każda rekomendacja ma oznaczenie, skąd wynika, i wskazuje epik z rozdziału 12.

**R1. Jeden pisarz configu w App, z walidacją z Core (E1).** Edycja jako drzewo JSON, walidacja tekstu funkcją `ConfigValidation.Validate`, zapis przez `.tmp` i zamianę z kopią `.bak`, potem restart dziecka. Wynika z rozdziałów 1.1, 1.8 i 4.3. Wymaga decyzji AD-NEW-recon-1.

**R2. Zastosowanie przez restart dziecka, jedna droga dla każdego klucza (E1).** Supervisor dostaje kod wyjścia „uruchom ponownie”, bez backoffu i bez liczenia jako nieudany start. Wynika z rozdziałów 4.3 i 7.2.

**R3. Nowe ustawienia idą do nowego pliku, czytanego tolerancyjnie (E1).** Trzy istniejące pliki zostają ścisłe i nie dostają nowych kluczy w tej inicjatywie. Nowy plik (na przykład preferencje użytkownika: imię, język) pomija nieznane pola od pierwszej wersji, tak jak `install.json`. Starsza wersja nie czyta tego pliku, więc rollback jest bezpieczny. Wynika z rozdziału 4.4. Wymaga decyzji AD-NEW-recon-2.

**R4. Brak wszystkich trzech plików configu to pierwsze uruchomienie, nie błąd (E1, E4).** Aplikacja zapisuje wtedy config domyślny własnym pisarzem i otwiera kreator. Wejście w tym trybie daje mapa wbudowana: pad ma już wartości domyślne w kodzie. Instalator nie pisze configu. Wynika z rozdziałów 1.1 i 4.5. Wymaga decyzji AD-NEW-recon-5.

**R5. Ekrany ustawień w obecnym stacku, bez nowej zależności (E2).** Nowe wartości `ShellScreen`, nowe intencje strony i nowe strefy własnego reduktora fokusu. Wynika z rozdziału 1.3. Zastrzeżenie: wzorce z sieci nie były badane. Wymaga decyzji AD-NEW-recon-6.

**R6. Tekst przez istniejącą klawiaturę ekranową z nowym celem „pole strony shella” (E2).** Projekt ekranów ogranicza pola tekstowe do koniecznych: adres hosta (gdy import i wykrycie zawiodą) i imię. Wynika z rozdziału 1.4. Zmienia AD-9.

**R7. Moonlight: własna lista hostów, aplikacje przez `list --csv`, parowanie w oknie klienta (E3).**

- MediaStation trzyma własną listę hostów. Źródła wpisu: import znanych hostów klienta (droga B, tylko odczyt, błąd odczytu nie jest błędem aplikacji) i ręczne dodanie adresu.
- Stan hosta i jego nazwę daje `/serverinfo` przez HTTP (droga C).
- Listę aplikacji daje `moonlight list <host> --csv` w tle, z limitem czasu i z pamięcią wyniku. Parser toleruje wadę cudzysłowu z 6.2.0.
- Wybrana aplikacja staje się zwykłym wpisem `moonlight` w `apps.json`. Start zostaje bez zmian.
- Parowanie: MediaStation uruchamia `moonlight pair <host>`, a ekran mówi człowiekowi, gdzie wpisać PIN. MediaStation nie implementuje parowania.
- Drogi D, E i F nie wchodzą do tej inicjatywy.
- Całość stoi za jednym szwem (katalog hostów i aplikacji), żeby źródło dało się wymienić. Dolna granica wersji klienta to 6.2.0.

Wynika z rozdziałów 2, 3 i 8. Wymaga decyzji AD-NEW-recon-3.

**R8. Instalator: Inno Setup 7 jako cienka powłoka (E5).** Logika instalacji i usunięcia przechodzi z `install.ps1` do produktu. Instalator pokazuje kreator, rozpakowuje paczkę, sprawdza WebView2 Runtime, Edge i klienta Moonlight, woła produkt i rejestruje wpis w „Dodaj lub usuń programy”. Updater aktualizuje wersję w tym wpisie przy każdej zmianie wersji. Pierwszy bilet epiku to spike trzech niepotwierdzonych punktów: instalacja bez administratora, usunięcie folderów, których instalator nie zapisał, budowa na GitHub Actions. Wynika z rozdziału 5. Wymaga decyzji AD-NEW-recon-4.

**R9. Wydanie publikuje trzy zasoby (E5).** Zip i `.sha256` zostają dla Updatera. Instalator jest trzecim zasobem, dla człowieka. Updater nie pobiera instalatora. Wynika z rozdziałów 1.6 i 5.5.

**R10. Podpis: decyzja po decyzji o licencji; krok podpisu w workflow od początku jako opcjonalny (E5).** Kolejność wyboru, gdy projekt jest open source i autor nie ma organizacji: SignPath Foundation (darmowe, wydawcą jest fundacja), potem Certum Open Source w chmurze (49 EUR, wydawcą jest autor, podpis z krokiem ręcznym). Gdy autor ma organizację w UE: Azure Artifact Signing. Do czasu decyzji wydanie jest bez podpisu, a dokumentacja pokazuje krok „Run anyway”. Wynika z rozdziału 6.

**R11. Przełącznik kanału na ekranie „Aktualizacje” w ustawieniach (E2).** Zapis przez pisarza z R1, zastosowanie przez restart z R2, nowe pola snapshotu: kanał, bieżąca wersja, stan „wyłączone”. Ekran mówi, że powrót na kanał stabilny nie cofa wersji. Wynika z rozdziału 7.

**R12. Setup zmienia zapisy MVP, zanim powstanie pierwszy epik.** Do zmiany: nie-cele „Kafelki Moonlight per host i per gra” i „Wydanie open source (licencja, społeczność, wsparcie)”, ograniczenie „Konfiguracja to ręcznie edytowany JSON, bez UI ustawień”, AD-11 (kto pisze config), AD-17 (usunięcie produktu, wpis programu, trzeci zasób wydania), AD-9 (cel klawiatury), AD-16 (nowe ekrany i intencje). Wynika z notatek inicjatywy i z rozdziałów 1 i 4.

**R13. Język: decyzja w setupie, przed E2.** Gdy odpowiedź to polski i angielski, powody błędów walidacji dostają kody, a teksty strony tabelę tłumaczeń. Koszt rośnie z każdym ekranem, który powstanie przed tą decyzją. Wynika z rozdziału 8.

## 11. Proponowane decyzje architektury i wpisy deferred work

Ten bieg nie zmienił architektury ani pliku `deferred-work.md`. Poniższe wpisy to propozycje dla Winstona i Sofii.

### 11.1 Decyzje architektury

| Id | Temat | Co trzeba rozstrzygnąć |
| --- | --- | --- |
| AD-NEW-recon-1 | Pisarz configu i zastosowanie zmian | Kto pisze `config\` (jedna klasa w App), jak waliduje (Core, tekst z pamięci), jak chroni przed częściowym zapisem, jak stosuje zmianę (restart dziecka i kod wyjścia „uruchom ponownie” albo zmiana na żywo), co robi z czasem zapisu, który czyta supervisor. Zmienia AD-11. |
| AD-NEW-recon-2 | Zgodność configu z rollbackiem | Reguła dla nowych kluczy: nowy plik czytany tolerancyjnie, tolerancja od wybranej wersji albo zapis po okresie próbnym (rozdział 4.4). Dolna granica rollbacku. Czy pliki dostają `schemaVersion`. |
| AD-NEW-recon-3 | Katalog hostów i aplikacji Moonlight | Szew w Core, implementacja przez CLI klienta, miejsce własnej listy hostów, import z ustawień klienta (tylko odczyt), limity czasu, pamięć wyniku, dolna granica wersji klienta, okładki. |
| AD-NEW-recon-4 | Instalator jako cienka powłoka | Podział pracy między instalator i produkt (`--install`, `--uninstall`), usunięcie produktu, wpis w „Dodaj lub usuń programy” i jego wersja po aktualizacji, trzeci zasób wydania, miejsce kroku podpisu. Zmienia AD-17. |
| AD-NEW-recon-5 | Pierwsze uruchomienie bez configu | Kiedy brak plików to pierwsze uruchomienie, a kiedy błąd. Config domyślny. Mapa wejścia wbudowana. Zachowanie supervisora w okresie próbnym, gdy configu nie ma. |
| AD-NEW-recon-6 | Ekrany, intencje i tekst w stronie shella | Nowe wartości `ShellScreen`, nowe typy wiadomości strony, dane ustawień w snapshocie albo osobna wiadomość, strefy fokusu, cel klawiatury ekranowej dla pola strony. Zmienia AD-16 i AD-9. |

### 11.2 Wpisy deferred work

| Id | Wpis | Dowód |
| --- | --- | --- |
| DW-NEW-recon-1 | Ekran błędu configu pokazuje stałą ścieżkę `%LOCALAPPDATA%\MediaStation\config`, także gdy data root jest inny. | `web/shell/src/ConfigErrorScreen.tsx:5-15 (ConfigErrorScreen) @ 6437203c` |
| DW-NEW-recon-2 | Klucz `ratingPendingDays` jest walidowany, ale żaden kod go nie czyta. | `src/MediaStation.Core/Config/Settings.cs:11 (Settings) @ 6437203c` |
| DW-NEW-recon-3 | Imię w powitaniu to stała w kodzie strony. | `web/shell/src/headerInfo.ts:3-4 (USER_NAME) @ 6437203c` |
| DW-NEW-recon-4 | Komentarz rekordu `Settings` wymienia trzy klucze z limitem 600 s, a walidacja ogranicza cztery (także `cdpReconnectTimeout`). | `src/MediaStation.Core/Config/Settings.cs:3-8 (Settings) @ 6437203c`, `src/MediaStation.Core/Config/ConfigValidation.cs:591-594 (CheckSettings) @ 6437203c` |
| DW-NEW-recon-5 | `AtomicFile` nie robi flush na dysk przed przeniesieniem pliku; zapis `audio-muted.json` robi. | `src/MediaStation.App/Supervise/AtomicFile.cs:13-18 (WriteAllText) @ 6437203c` |
| DW-NEW-recon-6 | Produkt nie ma drogi usunięcia: zadanie, foldery wersji i data root zostają. | rozdział 1.6 |

## 12. Proponowany podział na epiki

Nazwy są robocze; slugi nadaje Sofia. Każdy bilet ma `hitl = false`. Kroki, które wymagają prawdziwego klienta Moonlight, hosta albo czystego Windows, idą do akceptacji użytkownika na UM760, a w bilecie mają dowód z testów i podstawionych programów.

```mermaid
flowchart LR
  E1[E1 Config pisany przez aplikację] --> E2[E2 Ekrany ustawień]
  E1 --> E5[E5 Instalator i wydanie dla innych]
  E2 --> E3[E3 Hosty i aplikacje Moonlight]
  E2 --> E4[E4 Kreator pierwszego uruchomienia]
  E3 -. krok Moonlight .-> E4
  E4 -. pierwsze uruchomienie po instalacji .-> E5
```

### E1. Config pisany przez aplikację

- **Cel:** aplikacja umie bezpiecznie zmienić własny config i zastosować zmianę, także gdy configu jeszcze nie ma.
- **Zakres:** pisarz configu (R1), restart dziecka z nowym kodem wyjścia (R2), reguła zgodności z rollbackiem i nowy plik preferencji (R3), tryb pierwszego uruchomienia z configiem domyślnym i mapą wejścia wbudowaną (R4), poprawka stałej ścieżki na ekranie błędu.
- **Poza zakresem:** ekrany. Epik kończy się na intencjach i testach hosta.
- **Zależności:** AD-NEW-recon-1, -2 i -5 przed slicingiem.
- **Ryzyko:** zmiana zachowania supervisora w okresie próbnym. Wymaga testów scenariusza rollbacku z configiem nowszej wersji.
- **Dowód na UM760:** zmiana ustawienia z poziomu testowej intencji przeżywa restart; rollback po zmianie nie daje ekranu błędu.

### E2. Ekrany ustawień

- **Cel:** użytkownik zmienia ustawienia pilotem albo padem, bez edycji plików.
- **Zakres:** wejście do ustawień z ekranu głównego, ekrany i fokus (R5), tekst przez klawiaturę ekranową (R6), zarządzanie kafelkami (dodaj, usuń, kolejność), ekran „Aktualizacje” z przełącznikiem kanału (R11), ustawienie imienia, błędy walidacji przy polach.
- **Zależności:** E1; AD-NEW-recon-6; decyzja o języku (R13) i projekt UX od Sally.
- **Ryzyko:** wymiar wzorców UI nie był badany. Zakres rośnie z liczbą typów pól.
- **Dowód na UM760:** zmiana kanału i kolejności kafelków samym pilotem; restart stosuje zmianę.

### E3. Hosty i aplikacje Moonlight

- **Cel:** użytkownik wybiera hosta i aplikację Moonlight w MediaStation i dostaje kafelek, który ją startuje.
- **Zakres:** katalog hostów i aplikacji (R7), ekran hostów (import, dodanie, stan), parowanie przez okno klienta z instrukcją, lista aplikacji, przypięcie aplikacji jako kafelka, okładki jako ikony, obsługa błędów (`list` z kodem -1, host wyłączony, brak klienta).
- **Zależności:** E1 i E2; AD-NEW-recon-3; odpowiedzi użytkownika o zakresie Moonlight (rozdział 13).
- **Ryzyko:** najwyższe w inicjatywie. Zachowanie klienta 6.2.0 nie było sprawdzone na maszynie, a zgłoszenie #2039 dotyczy startu strumienia. Pierwszy bilet powinien być sondą: odczyt rejestru i `list --csv` na prawdziwym kliencie, uruchomiony przez człowieka.
- **Dowód na UM760:** sparowanie nowego hosta, przypięcie gry i start strumienia samym padem.

### E4. Kreator pierwszego uruchomienia

- **Cel:** nowa osoba po instalacji dochodzi do działającego ekranu głównego bez edycji plików.
- **Zakres:** kolejność kroków na ekranach z E2 (decyzja użytkownika z 2026-11-29), krok „naucz pilota” na logice kalibracji, wybór aplikacji, krok Moonlight (gdy klient jest), imię, sprawdzenie zależności (Edge, klient Moonlight), zakończenie i ponowne uruchomienie kreatora z ustawień.
- **Zależności:** E1 (tryb pierwszego uruchomienia) i E2; krok Moonlight po E3.
- **Ryzyko:** pilot bez mapy wbudowanej. Pierwszy krok musi działać na urządzeniu, którego aplikacja jeszcze nie zna.
- **Dowód na UM760:** czysty data root, start, przejście kreatora samym pilotem.

### E5. Instalator i wydanie dla innych

- **Cel:** inna osoba instaluje, aktualizuje i usuwa MediaStation bez PowerShell.
- **Zakres:** logika instalacji i usunięcia w produkcie, instalator Inno Setup (R8), trzeci zasób wydania (R9), wpis programu i jego wersja po aktualizacji, krok podpisu (R10), dokumentacja dla użytkownika, licencja w repozytorium, decyzja o `install.ps1` (zostaje dla dewelopera albo znika).
- **Zależności:** E1 dla configu startowego; AD-NEW-recon-4; odpowiedzi użytkownika o licencji, podpisie i odbiorcach.
- **Ryzyko:** trzy niepotwierdzone punkty Inno Setup (spike jako pierwszy bilet). Podpis zmienia przebieg wydania.
- **Dowód na UM760:** instalacja na koncie bez praw administratora, aktualizacja przez Updater, usunięcie, ponowna instalacja.

**Kolejność:** E1, potem E2. E3 i E4 mogą iść obok siebie po E2. E5 może ruszyć po E1, obok E2; jego akceptacja na czystej instalacji jest pełna dopiero z kreatorem z E4. Spike Inno Setup i sonda Moonlight nie zależą od niczego i mogą dać dane już w setupie.

## 13. Pytania do użytkownika na setup (brief)

Kolumna „Domyślnie” to odpowiedź, którą ten dokument rekomenduje, gdy setup działa bez użytkownika. Pytania 2 i 3 nie mają odpowiedzi domyślnej: należą do użytkownika.

| Nr | Pytanie | Od czego zależy | Domyślnie |
| --- | --- | --- | --- |
| 1 | Kim są „inne osoby”: rodzina i znajomi, czy każdy z internetu? | podpis, dokumentacja, wsparcie, język | znajomi oraz publiczne repozytorium bez obietnicy wsparcia |
| 2 | Czy projekt staje się open source i na jakiej licencji? | nie-cel MVP, tanie opcje podpisu (rozdział 6.5), dokumentacja | brak: decyzja użytkownika |
| 3 | Podpis kodu: czy jest organizacja w UE, jaki budżet roczny, czy wydawcą w oknie może być fundacja zamiast autora? | wybór opcji z rozdziału 6.3 | brak: decyzja użytkownika; do tego czasu wydanie bez podpisu |
| 4 | Czy ostrzeżenie SmartScreen przy pierwszych wydaniach jest do przyjęcia? | sens kosztu podpisu (rozdział 6.1) | tak, z opisem kroku w dokumentacji |
| 5 | Język UI i instalatora: tylko polski, czy polski i angielski? | koszt E2, E4, E5 (R13) | polski i angielski, gdy odpowiedź 1 to „każdy”; inaczej polski |
| 6 | Moonlight: kafelek dla każdej przypiętej aplikacji, czy jeden ekran z hostami i aplikacjami? Czy kafelek „PC” (cały klient) zostaje? | zakres E3, nie-cel MVP „Kafelki Moonlight per host i per gra” | przypinanie aplikacji jako kafelków; kafelek „PC” zostaje |
| 7 | Parowanie: czy wystarczy okno klienta Moonlight z PIN-em i instrukcja w MediaStation? | zakres E3 (rozdział 8, wniosek 5) | tak |
| 8 | Które hosty wspieramy: tylko Sunshine, czy też Apollo i GeForce Experience? | testy i akceptacja E3 | Sunshine; inne bez obietnicy |
| 9 | Klient Moonlight: instalator tylko wykrywa i daje link, czy instaluje klienta? Czy wersja 6.2.0 jako minimum jest do przyjęcia? | E5, licencja GPL-3.0 klienta | wykrywa i daje link; minimum 6.2.0 |
| 10 | Które ustawienia muszą być w UI w pierwszej wersji? | zakres E2 | tabela z rozdziału 4.1 |
| 11 | Kafelki `web`: tylko serwisy ze sterownikiem (lista), czy dowolny adres? Czy UI dodaje kafelki `native`? | zakres E2, potrzeba pól tekstowych | tylko lista; `native` zostaje w JSON |
| 12 | Kroki kreatora: język, imię, pilot, aplikacje, Moonlight. Czy kreator prowadzi logowanie do serwisów (Netflix)? | zakres E4 | bez logowania; kreator kończy na ekranie głównym |
| 13 | Imię w powitaniu: ustawienie, czy powitanie bez imienia? | E2, E4, nowy plik preferencji | ustawienie; puste pole to powitanie bez imienia |
| 14 | Instalacja: tylko dla bieżącego użytkownika i bez administratora (jak AD-17)? Czy start przy logowaniu jest opcją w instalatorze? | E5, AD-17 | tak; start przy logowaniu domyślnie włączony, z polem wyboru |
| 15 | Usunięcie produktu: zostawia, czy usuwa dane użytkownika (config, profile przeglądarek z logowaniem)? | E5 | pyta; domyślnie zostawia |
| 16 | Przełącznik kanału: widoczny dla każdego, czy w części zaawansowanej? | E2 (rozdział 7) | widoczny na ekranie „Aktualizacje”, z ostrzeżeniem |
| 17 | winget i Microsoft Store: w zakresie tej inicjatywy? | E5 | nie; wpis programu gotowy pod winget |
| 18 | Wsparcie i dokumentacja dla użytkownika: gdzie i w jakim języku? | E5, odpowiedź 1 | README i `docs/` w repozytorium, zgłoszenia przez Issues |

## 14. Pytania otwarte researchu

Bieg nie odpowiedział na te pytania. Powód jest przy każdym.

1. **Klient Moonlight na maszynie.** Ścieżka rejestru w wersji 6.2.0, kształt tablicy `hosts`, czas i kody wyjścia `list <host> --csv`, zachowanie okna `pair` z padem. Powód: bieg nie mógł uruchomić klienta.
2. **Inno Setup w praktyce.** Instalacja bez administratora, usunięcie folderów, których instalator nie zapisał, budowa na GitHub Actions, polskie tłumaczenie, wykrycie WebView2 Runtime. Powód: jedna runda, tylko strony wydawcy. Nazwy dyrektyw Inno Setup nie pochodzą ze źródeł tego biegu i wymagają sprawdzenia w dokumentacji.
3. **WebView2 Runtime.** Czy instalator może go nieść albo pobierać i na jakich warunkach. Powód: nie badane.
4. **Licencja i wsparcie (wymiar A5).** Wybór licencji, zgodność z zależnościami, obowiązki GPL-3.0 przy dołączeniu klienta Moonlight do instalatora, model wsparcia. Powód: badacz nie wystartował (limit użycia).
5. **Wzorce UI ustawień na ekran TV (wymiar A6).** Biblioteki fokusu, wytyczne dla sterowania kierunkowego, formularze na pada. Powód: badacz nie wystartował (limit użycia).
6. **Certum Open Source.** Okres ważności, wymagane dokumenty, warunki dla osoby z projektem open source, podpis w CI. Powód: strony nie zostały otwarte; są tylko tropy w digeście A4.
7. **SignPath Foundation.** Integracja z GitHub Actions, czas i kryteria przyjęcia, reputacja wspólnego certyfikatu. Powód: jak wyżej.
8. **Azure Artifact Signing.** Czy jednoosobowa działalność w Polsce liczy się jako organizacja. Powód: tylko trop z wyszukiwarki.
9. **Smart App Control i aktualizacje.** Które pliki publikacji self-contained wymagają podpisu, czy plik rozpakowany przez Updater dostaje znacznik Mark of the Web, fałszywe alarmy antywirusów. Powód: badacz A4 nie dotarł do tego pytania.
10. **Wersja klienta Moonlight.** Jak ją odczytać bez uruchomienia klienta. Powód: nie badane.
11. **Wykrywanie hostów przez mDNS w .NET.** Powód: nie badane; droga C z rozdziału 3.7 nie wymaga wykrywania.
12. **Host GeForce Experience w 2026 r.** Powód: strona NVIDII zwróciła HTTP 403.
13. **Advanced Installer i Squirrel.** Powód: brak dowodu w rundzie 1 (rozdział 5.2).
14. **Niezależna weryfikacja.** Każde twierdzenie z sieci ma status `unverified`. Powód: runda weryfikacji nie odbyła się (limit użycia).

## 15. Źródła

Dostęp do każdego źródła: 2026-12-23. Pewność: ocena badacza.

| Nr | Ustalenie | Źródło | Data publikacji | Dostęp | Pewność |
| --- | --- | --- | --- | --- | --- |
| [1] | Akcje i składnia CLI klienta | [moonlight-qt: commandlineparser.cpp](https://github.com/moonlight-stream/moonlight-qt/blob/552bc3b59a2c9afd863a13d564da19d5f2827192/app/cli/commandlineparser.cpp) | 2026-12-22 | 2026-12-23 | wysoka |
| [2] | Wyjście `list`, CSV, kody wyjścia | [moonlight-qt: listapps.cpp](https://github.com/moonlight-stream/moonlight-qt/blob/552bc3b59a2c9afd863a13d564da19d5f2827192/app/cli/listapps.cpp) | 2026-12-22 | 2026-12-23 | wysoka |
| [3] | `stream`: aplikacja po nazwie, limity czasu | [moonlight-qt: startstream.cpp](https://github.com/moonlight-stream/moonlight-qt/blob/552bc3b59a2c9afd863a13d564da19d5f2827192/app/cli/startstream.cpp) | 2026-12-22 | 2026-12-23 | wysoka |
| [4] | Błędy i pytania w oknach dialogowych | [moonlight-qt: CliStartStreamSegue.qml](https://github.com/moonlight-stream/moonlight-qt/blob/552bc3b59a2c9afd863a13d564da19d5f2827192/app/gui/CliStartStreamSegue.qml) | 2026-12-22 | 2026-12-23 | średnia |
| [5] | Klucze hostów; te same w 5.0.1–6.2.0 | [moonlight-qt v6.2.0: nvcomputer.cpp](https://github.com/moonlight-stream/moonlight-qt/blob/v6.2.0/app/backend/nvcomputer.cpp) | 2026-10-03 | 2026-12-23 | wysoka |
| [6] | Klucze aplikacji | [moonlight-qt v6.2.0: nvapp.cpp](https://github.com/moonlight-stream/moonlight-qt/blob/v6.2.0/app/backend/nvapp.cpp) | 2026-10-03 | 2026-12-23 | wysoka |
| [7] | Tożsamość klienta: `uniqueid`, `certificate`, `key` | [moonlight-qt: identitymanager.cpp](https://github.com/moonlight-stream/moonlight-qt/blob/552bc3b59a2c9afd863a13d564da19d5f2827192/app/backend/identitymanager.cpp) | 2026-12-22 | 2026-12-23 | wysoka |
| [8] | Organizacja i aplikacja `QSettings`, tryb portable | [moonlight-qt v6.2.0: main.cpp](https://github.com/moonlight-stream/moonlight-qt/blob/v6.2.0/app/main.cpp) | 2026-10-03 | 2026-12-23 | wysoka |
| [9] | Miejsce `QSettings` w Windows | [Qt: QSettings](https://doc.qt.io/qt-6/qsettings.html) | nieznana | 2026-12-23 | średnia |
| [10] | Klucz `serverid` i migracja hostów na master | [moonlight-qt: commit b9dd054b](https://github.com/moonlight-stream/moonlight-qt/commit/b9dd054b3abefec5afa0e13d0d99a3d2b10ccf58) | 2026-12-22 | 2026-12-23 | wysoka |
| [11] | Wydania, noty, pierwsze wersje poleceń | [moonlight-qt: releases](https://github.com/moonlight-stream/moonlight-qt/releases) | 2026-10-03 | 2026-12-23 | wysoka |
| [12] | Zawodny `stream` w 6.2.0 | [moonlight-qt: issue 2039](https://github.com/moonlight-stream/moonlight-qt/issues/2039) | 2026-10-09 | 2026-12-23 | średnia |
| [13] | Okładki: miejsce i pobieranie | [moonlight-qt: boxartmanager.cpp](https://github.com/moonlight-stream/moonlight-qt/blob/552bc3b59a2c9afd863a13d564da19d5f2827192/app/backend/boxartmanager.cpp) | 2026-12-22 | 2026-12-23 | wysoka |
| [14] | Parowanie i dodanie hosta dla człowieka | [moonlight-docs: Setup Guide](https://github.com/moonlight-stream/moonlight-docs/wiki/Setup-Guide) | 2025-02-27 | 2026-12-23 | średnia |
| [15] | Polecenie `pair` | [moonlight-qt: pair.cpp](https://github.com/moonlight-stream/moonlight-qt/blob/552bc3b59a2c9afd863a13d564da19d5f2827192/app/cli/pair.cpp) | 2026-12-22 | 2026-12-23 | wysoka |
| [16] | Prośba o listę hostów w CLI | [moonlight-qt: issue 728](https://github.com/moonlight-stream/moonlight-qt/issues/728) | 2022-01-31 | 2026-12-23 | wysoka |
| [17] | Zapis tablicy `hosts` z kopią | [moonlight-qt: computermanager.cpp](https://github.com/moonlight-stream/moonlight-qt/blob/552bc3b59a2c9afd863a13d564da19d5f2827192/app/backend/computermanager.cpp) | 2026-12-22 | 2026-12-23 | wysoka |
| [18] | Brak strażnika jednej instancji | [moonlight-qt: drzewo app](https://github.com/moonlight-stream/moonlight-qt/tree/552bc3b59a2c9afd863a13d564da19d5f2827192/app) | 2026-12-22 | 2026-12-23 | średnia |
| [19] | Klient bez okna po utracie połączenia | [moonlight-qt: issue 939](https://github.com/moonlight-stream/moonlight-qt/issues/939) | 2025-12-27 | 2026-12-23 | wysoka |
| [20] | Licencja Inno Setup | [jrsoftware.org: isorder](https://jrsoftware.org/isorder.php) | nieznana | 2026-12-23 | wysoka |
| [21] | Funkcje Inno Setup | [jrsoftware.org: isinfo](https://jrsoftware.org/isinfo.php) | nieznana | 2026-12-23 | wysoka |
| [22] | Wersje Inno Setup | [jrsoftware.org: isdl](https://jrsoftware.org/isdl.php) | 2026-11 | 2026-12-23 | średnia |
| [23] | Wydania WiX, EULA | [WiX Toolset: releases](https://github.com/wixtoolset/wix/releases) | 2026-10-26 | 2026-12-23 | średnia |
| [24] | Opłata OSMF i zmiany łamiące w WiX 7 | [FireGiant: WiX v7 RC1](https://www.firegiant.com/blog/2026/2/6/wix-v700-rc1-is-here/) | 2026-02-06 | 2026-12-23 | średnia |
| [25] | Wersja NSIS | [NSIS: Download](https://nsis.sourceforge.io/Download) | 2026-09 | 2026-12-23 | średnia |
| [26] | Funkcje i licencja NSIS | [NSIS: Features](https://nsis.sourceforge.io/Features) | 2022-07-30 | 2026-12-23 | średnia |
| [27] | Instalator Velopack | [Velopack: installer](https://docs.velopack.io/packaging/installer) | nieznana | 2026-12-23 | wysoka |
| [28] | Zmiany ścieżki MSI w Velopack | [Velopack: releases](https://github.com/velopack/velopack/releases) | 2026-10 | 2026-12-23 | średnia |
| [29] | Pliki pakietu MSIX | [Microsoft Learn: MSIX behind the scenes](https://learn.microsoft.com/en-us/windows/msix/desktop/desktop-to-uwp-behind-the-scenes) | 2026-10-12 | 2026-12-23 | wysoka |
| [30] | Naprawa w Windows Installer | [Microsoft Learn: Resiliency](https://learn.microsoft.com/en-us/windows/win32/msi/resiliency) | 2025-03-11 | 2026-12-23 | średnia |
| [31] | Manifest winget | [Microsoft Learn: manifest](https://learn.microsoft.com/en-us/windows/package-manager/package/manifest) | 2026-12-18 | 2026-12-23 | wysoka |
| [32] | Punkty GameStream, porty, certyfikat klienta | [Sunshine: nvhttp.cpp](https://github.com/LizardByte/Sunshine/blob/63ef8c9f4de307356b39a5df3fe466fffc7e6d31/src/nvhttp.cpp) | 2026-12-22 | 2026-12-23 | wysoka |
| [33] | Kroki parowania | [moonlight-common-c: Pairing.c](https://github.com/moonlight-stream/moonlight-common-c/blob/b9260364ceec3cdf41cd617aab11a7a0bdbdbc6c/src/Pairing.c) | 2026-12-22 | 2026-12-23 | wysoka |
| [34] | Maszyna stanów parowania | [moonlight-common-c: commit 81cdfa0](https://github.com/moonlight-stream/moonlight-common-c/commit/81cdfa0) | 2026-12-09 | 2026-12-23 | wysoka |
| [35] | Domyślny klucz klienta | [moonlight-common-c: Limelight.h](https://github.com/moonlight-stream/moonlight-common-c/blob/b9260364ceec3cdf41cd617aab11a7a0bdbdbc6c/src/Limelight.h) | 2026-12-22 | 2026-12-23 | wysoka |
| [36] | Licencje klientów moonlight-stream | [GitHub API: repozytoria organizacji](https://api.github.com/orgs/moonlight-stream/repos?per_page=100&sort=pushed) | 2026-12-23 | 2026-12-23 | wysoka |
| [37] | Inne klienty; brak biblioteki .NET | [GitHub API: wyszukiwanie repozytoriów](https://api.github.com/search/repositories) | 2026-12-23 | 2026-12-23 | średnia |
| [38] | API konfiguracji Sunshine | [Sunshine: confighttp.cpp](https://github.com/LizardByte/Sunshine/blob/63ef8c9f4de307356b39a5df3fe466fffc7e6d31/src/confighttp.cpp) | 2026-12-22 | 2026-12-23 | wysoka |
| [39] | Token CSRF | [Sunshine: docs/api.md](https://github.com/LizardByte/Sunshine/blob/63ef8c9f4de307356b39a5df3fe466fffc7e6d31/docs/api.md) | 2026-12-22 | 2026-12-23 | wysoka |
| [40] | Pole `pairing_id` | [Sunshine: commit ccf97e38](https://github.com/LizardByte/Sunshine/commit/ccf97e38796be6cfcbff0ef248a684d39e181eba) | 2026-09-02 | 2026-12-23 | wysoka |
| [41] | Historia zmian API | [Sunshine: historia confighttp.cpp](https://github.com/LizardByte/Sunshine/commits/63ef8c9f4de307356b39a5df3fe466fffc7e6d31/src/confighttp.cpp) | 2026-12-22 | 2026-12-23 | wysoka |
| [42] | Ogłoszenie mDNS | [Sunshine: publish.cpp](https://github.com/LizardByte/Sunshine/blob/63ef8c9f4de307356b39a5df3fe466fffc7e6d31/src/platform/windows/publish.cpp) | 2026-12-22 | 2026-12-23 | wysoka |
| [43] | Ostatnie stabilne wydanie Sunshine | [GitHub API: Sunshine latest](https://api.github.com/repos/LizardByte/Sunshine/releases/latest) | 2026-09-15 | 2026-12-23 | wysoka |
| [44] | Licencja Sunshine | [Sunshine: LICENSE](https://github.com/LizardByte/Sunshine/blob/63ef8c9f4de307356b39a5df3fe466fffc7e6d31/LICENSE) | 2026-12-22 | 2026-12-23 | wysoka |
| [45] | Aktywność Apollo | [GitHub API: Apollo](https://api.github.com/repos/ClassicOldSong/Apollo) | 2026-12-23 | 2026-12-23 | wysoka |
| [46] | Trasy GameStream w Apollo | [Apollo: nvhttp.cpp](https://github.com/ClassicOldSong/Apollo/blob/adc5c5a0bd80831ce495434bb16aee2cd4175fb8/src/nvhttp.cpp) | 2026-05-21 | 2026-12-23 | wysoka |
| [47] | API konfiguracji Apollo | [Apollo: confighttp.cpp](https://github.com/ClassicOldSong/Apollo/blob/adc5c5a0bd80831ce495434bb16aee2cd4175fb8/src/confighttp.cpp) | 2026-05-21 | 2026-12-23 | wysoka |
| [48] | Koniec GameStream na SHIELD | [PCWorld](https://www.pcworld.com/article/1439096/nvidia-shield-tv-gamestream-shutdown.html) | 2022-12-19 | 2026-12-23 | średnia |
| [49] | Drugi program na tożsamości Moonlight | [moonlight-audio-cli](https://github.com/DrSkunk/moonlight-audio-cli) | nieznana | 2026-12-23 | średnia |
| [50] | Prośba o eksport tożsamości | [moonlight-qt: issue 1576](https://github.com/moonlight-stream/moonlight-qt/issues/1576) | 2025-04-12 | 2026-12-23 | średnia |
| [51] | Rytm tagów Sunshine | [Sunshine: tags](https://github.com/LizardByte/Sunshine/tags) | 2026-12-22 | 2026-12-23 | średnia |
| [52] | Klient na master używa nowego API parowania | [moonlight-qt: nvpairingmanager.cpp](https://github.com/moonlight-stream/moonlight-qt/blob/552bc3b59a2c9afd863a13d564da19d5f2827192/app/backend/nvpairingmanager.cpp) | 2026-12-22 | 2026-12-23 | wysoka |
| [53] | Reputacja SmartScreen, Smart App Control | [Microsoft Learn: SmartScreen reputation](https://learn.microsoft.com/en-us/windows/apps/package-and-deploy/smartscreen-reputation) | 2026-08-17 | 2026-12-23 | wysoka |
| [54] | Opcje podpisu, EV, Store | [Microsoft Learn: code signing options](https://learn.microsoft.com/en-us/windows/apps/package-and-deploy/code-signing-options) | 2026-11-10 | 2026-12-23 | wysoka |
| [55] | Smart App Control | [Microsoft Support: Smart App Control FAQ](https://support.microsoft.com/windows/smart-app-control-faq-285ea03d-fa88-4d56-882e-6698afdb7003) | nieznana | 2026-12-23 | wysoka |
| [56] | Kto może użyć Artifact Signing | [Microsoft Learn: Artifact Signing quickstart](https://learn.microsoft.com/en-us/azure/artifact-signing/quickstart) | 2026-11-20 | 2026-12-23 | wysoka |
| [57] | Ceny Certum | [Certum: code signing](https://shop.certum.eu/code-signing.html) | nieznana | 2026-12-23 | średnia |
| [58] | Certum Open Source w chmurze | [Certum: Open Source Code Signing](https://shop.certum.eu/open-source-code-signing-on-simplysign.html) | nieznana | 2026-12-23 | średnia |
| [59] | Warunki SignPath Foundation | [SignPath Foundation: terms](https://signpath.org/terms) | nieznana | 2026-12-23 | średnia |
| [60] | Ważność certyfikatu i ochrona klucza | [CA/Browser Forum: Code Signing Requirements](https://cabforum.org/working-groups/code-signing/requirements/) | 2026-12-15 | 2026-12-23 | wysoka |
| [61] | Certyfikat IV i HSM w chmurze | [SSL.com: code signing](https://www.ssl.com/certificates/code-signing/) | nieznana | 2026-12-23 | średnia |
| [62] | Akcja GitHub dla Artifact Signing | [Azure: artifact-signing-action](https://github.com/Azure/artifact-signing-action) | nieznana | 2026-12-23 | wysoka |
| [63] | SmartScreen i Mark of the Web | [Microsoft Support: SmartScreen](https://support.microsoft.com/en-US/servicing/os/windows/docs/2025/10/smartscreen-deprecation-in-internet-explorer-and-ie-mode-in-windows-11) | 2025-11-04 | 2026-12-23 | średnia |

## 16. Mapa starzenia

Daty policzył skrypt `recon_kit.py staleness` z 32 twierdzeń z sieci w `claims.md`. Okno liczy się od daty publikacji źródła. Okna: wersje i zgodność 1 miesiąc, ceny 3 miesiące, sygnały ekosystemu i warunki przyjęcia 6 miesięcy, zachowanie, protokół i licencje 12 miesięcy. Okna wersji, zgodności i ekosystemu pochodzą z paczki typu `technical`. Okno 12 miesięcy to jej próg dla obrazu rynku; prowadzący użył go dla zachowania, protokołu i licencji. Okna cen i warunków przyjęcia ustawił prowadzący.

| Kiedy sprawdzić | Co | Źródła |
| --- | --- | --- |
| już po terminie (okno 1 miesiąc od publikacji) | wersje Moonlight, Inno Setup, WiX, NSIS i Sunshine; klucze `QSettings` w wydaniach; zgłoszenie #2039; pole `pairing_id` | [11] [22] [23] [25] [43] [5] [12] [40] |
| już po terminie (źródło z 2025-03) | naprawa w Windows Installer | [30] |
| 2027-01-01 | migracja `serverid` w kliencie; reguły certyfikatów; akcja Artifact Signing | [10] [60] [62] |
| 2027-02-01 | opłata OSMF w WiX | [24] |
| 2027-03-01 | ceny Certum | [57] |
| 2027-05-01 do 2027-06-01 | kto może użyć Artifact Signing; warunki SignPath Foundation; zmiana parowania w moonlight-common-c; aktywność Apollo | [56] [59] [34] [45] |
| 2027-08-01 do 2027-12-01 | zachowanie SmartScreen i Smart App Control, CLI klienta, protokół Sunshine, licencje | [53] [54] [55] [1] [2] [4] [8] [21] [27] [29] [32] [38] [20] [37] |

- Dziewięć twierdzeń ma termin w przeszłości. Bieg odczytał każde z nich 2026-12-23, więc tekst pokazuje stan z tego dnia. Okno 1 miesiąc znaczy: sprawdź je przed pierwszym biletem, który na nich stoi.
- Najwcześniejszy przyszły termin to 2027-01-01.
- Wybór instalatora (rozdział 5) wymaga odświeżenia po dwóch kwartałach.
- Zdarzenia, które unieważniają część dokumentu przed terminem: nowe wydanie `moonlight-qt` (rozdziały 2 i 3) i decyzja użytkownika o licencji (rozdziały 6 i 10).
