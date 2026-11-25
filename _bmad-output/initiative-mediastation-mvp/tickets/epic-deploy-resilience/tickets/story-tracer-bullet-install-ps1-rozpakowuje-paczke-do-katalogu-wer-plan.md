---
title: "Tracer bullet: install.ps1 rozpakowuje paczkę do katalogu wersji, zadanie at logon uruchamia --supervise, a dziecko pokazuje ekran główny"
ticket: 1
status: blocked
blocked_at: "2026-11-25"
blocked_reason: "intent gap: gdzie zainstalowana wersja czyta config/ data/ profiles/ logs/ (obok katalogu wersji w <root> wg verify, czy %LOCALAPPDATA%\\MediaStation wg AD-13 i Consistency Conventions) i jak test z katalogiem tymczasowym izoluje log dziecka; wybór zmienia kontrole innych wpisów, więc idzie przez Winstona"
---

## Auto Run Result

Status: blocked (etap plan, `bmad-build-auto`, route `full`, pinned). Ran on UM760 (MEDIASTATION, F7BSI, EliteMini Series), 2026-11-25, baseline master `427c5f8a9a8c8a39b8ec972fad52643a8354387a`, gałąź `ticket/11.1-tracer-bullet-install-ps1-rozpakowuje-paczke-do`. Kodu nie zmieniono; plan nie został napisany, bo intencja ma lukę.

Blocking condition: intent gap.

### Luka

`verify` wpisu 1 zakłada, że `config/`, `data/`, `profiles/` i `logs/` leżą obok katalogu wersji w katalogu docelowym instalacji („`config/` `data/` `profiles/` `logs/` leżą obok”, „w logu `logs/` jest `appStart` dziecka”), a skrypt przyjmuje katalog docelowy parametrem, żeby test działał w katalogu tymczasowym. Architektura i kod mówią co innego:

- `src/MediaStation.App/CompositionRoot.cs:48-58`: `DataRoot` jest stały, `%LOCALAPPDATA%\MediaStation`; z niego `ConfigDir`, `IconsDir`, `LogsDir`, `WebView2UserDataDir`, a `profiles` w `CreateWebHost` (linia 454). Nie ma nadpisania (flagi, zmiennej środowiskowej, wyprowadzenia z położenia exe).
- Consistency Conventions, wiersz „Pliki”: `%LOCALAPPDATA%\MediaStation\{config,data,profiles\<appId>,logs}`; AD-13 „Logi”: `%LOCALAPPDATA%\MediaStation\logs`; AD-17: staging w `%LOCALAPPDATA%\MediaStation\staging\`, wersje w `Programs\MediaStation\<wersja>\`, katalogi danych „poza katalogami wersji”.
- 33 skrypty `tools/` (m.in. `MediaStation.Checks.psm1`, `check-smoke.ps1`, `check-netflix-dpad.ps1`) czytają `%LOCALAPPDATA%\MediaStation`; tam jest też prawdziwy config użytkownika (`config/`, `profiles/`, `logs/`, `webview2/`).

Dwa odczytania dają różny produkt:

- **(A)** data root zainstalowanej wersji to katalog nad katalogiem wersji (`%LOCALAPPDATA%\Programs\MediaStation\{config,data,profiles,logs}`), wyprowadzony z położenia exe. Tak czyta `verify`, a test izoluje się sam (log dziecka w `<tmp>\logs`). Łamie wiersz „Pliki” i AD-13 „Logi”, zmienia kontrole innych wpisów i wymaga przeniesienia albo zasiania configu użytkownika przy pierwszej instalacji.
- **(B)** dane zostają w `%LOCALAPPDATA%\MediaStation` (zgodne z AD-13, AD-17 i Conventions); `install.ps1` tylko zapewnia te katalogi. Wtedy test z katalogiem tymczasowym nie sprawdzi „leżą obok” ani logu dziecka w `<tmp>\logs`. Albo kontrola czyta prawdziwy log użytkownika, jak dziś inne kontrole, albo produkt dostaje nadpisanie data root (np. `--data-root` przekazywane przez supervisora dziecku), którego ticket nie opisuje i którego akcja zadania „`<wersja>\MediaStation.exe --supervise`” nie zawiera.

Według reguły „Zmiana AD w budowie” (sprzeczność z innym AD, wybór zmieniający kontrole innych wpisów) wybór należy do Winstona, nie do planu.

### Rekomendacja planu (do decyzji)

(B) bez nowego mechanizmu: `install.ps1 -InstallRoot <katalog> -TaskName <nazwa>` (domyślnie `%LOCALAPPDATA%\Programs\MediaStation` i nazwa produkcyjna) rozpakowuje do `<InstallRoot>\<wersja>\` i zapewnia `config/ data/ profiles/ logs/` w `%LOCALAPPDATA%\MediaStation`. Kontrola instaluje do katalogu tymczasowego z testową nazwą zadania, sprawdza katalogi w data root i czyta log dziecka z `%LOCALAPPDATA%\MediaStation\logs` od znacznika czasu, jak inne kontrole. Działająca instancja MediaStation (mutex `Local\MediaStation.SingleInstance`) robi część na żywo not-applicable z tym powodem. `verify` dostaje zdanie „leżą poza katalogiem wersji, w `%LOCALAPPDATA%\MediaStation`” zamiast „leżą obok”.

### Inne ustalenia ze śledztwa (dla ponownego planu)

- Wpis logu startu to dziś `start` (`version`, `pid`, `args`), nie `appStart`, i nie ma `parentPid`; snapshot ekranu głównego to `snapshotPublished` (`src/MediaStation.App/Shell/ShellBridge.cs:114`).
- `CliArgs.Parse` (`src/MediaStation.Core/Cli/CliArgs.cs`) zna trzy kształty; `StartDecision.Decide` (`src/MediaStation.Core/Cli/StartDecision.cs`) bierze mutex po parse dla każdego trybu, więc `--supervise` potrzebuje ramienia przed mutexem.
- W chwili śledztwa na UM760 nie działał żaden proces `MediaStation`, nie było `%LOCALAPPDATA%\Programs\MediaStation` ani zadania z `MediaStation` w nazwie.
