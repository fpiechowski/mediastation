---
id: 34
type: story
title: "Build `rc` sprawdza prawdziwy `config\\` urządzenia bez uruchamiania aplikacji (`--check-config`)"
parent: backlog
after: []
refined: true
hitl: false
risk: medium
tracker_id: "MED-90"
remote: "nimbalyst://MED-90"
tracker_status: backlog
---

# Build `rc` sprawdza prawdziwy `config\` urządzenia bez uruchamiania aplikacji (`--check-config`)

## Description

Decyzja użytkownika (2026-12-05): strategia wydań to opcja a1 z `_bmad-output/research-release-strategy/research-release-strategy.md`, z regułą P7: build `rc` czyta prawdziwy `config\` urządzenia (`apps.json`, `input.json`, `settings.json`) bez błędu, zanim powstanie tag stabilny. Powód (P6, P7): config jest czytany ściśle, więc pole funkcji wyciętej z wydania jest dla tej wersji nieznane i daje błąd konfiguracji. Wtedy Orchestrator nie startuje, a supervisor zapisuje wersję jako odrzuconą.

Sprawdzone przy refine: istniejące tryby nie wystarczają. `--smoke <appId>` czyta config z katalogu zainstalowanej wersji (nie z wybranego), bierze mutex instancji, pisze log, startuje przeglądarkę i okno aplikacji; to sprawdzenie żywe, a jego wynik zależy od aplikacji, nie tylko od configu. `--calibrate-input` startuje InputHub. `ConfigPreflight` i `ConfigValidation.Validate` to czyste funkcje w Core, ale żaden tryb exe nie wystawia ich na plik z urządzenia. Ticket dodaje najmniejszy tryb: `MediaStation.exe --check-config [<katalog>]`, bez UI, z kodem wyjścia 0 albo 6 (`ConfigInvalid`, istniejący) i listą błędów na stdout.

## Requirements

1. **Parser rozpoznaje tryb**
   **Given** argumenty CLI
   **When** `CliArgs.Parse` je czyta
   **Then** `--check-config` daje tryb `CheckConfig` bez katalogu, a `--check-config <katalog>` z katalogiem
   **And** katalog pusty, zaczynający się od `-` albo będący flagą innego trybu, dodatkowy argument i druga flaga trybu dają `Invalid` z powodem, jak dla `--apply-version`
2. **Tryb nie uruchamia aplikacji**
   **Given** `MediaStation.exe --check-config`
   **When** proces startuje
   **Then** nie bierze mutexu instancji, nie czyta `install.json`, nie pisze wpisu logu, nie otwiera okna, WebView2, przeglądarki ani InputHub, jak `--version`; działa więc także, gdy MediaStation chodzi
   **And** nie zapisuje niczego w sprawdzanym katalogu
3. **Katalog**
   **Given** `--check-config <katalog>`
   **When** tryb czyta config
   **Then** czyta `apps.json`, `input.json` i `settings.json` z tego katalogu
   **And** bez katalogu czyta `config\` zainstalowanej aplikacji (ten sam katalog co zwykły start)
4. **Wynik i kod wyjścia**
   **Given** katalog z trzema poprawnymi plikami
   **When** tryb się kończy
   **Then** kod wyjścia to `0` (`Ok`), a stdout ma jedną linię potwierdzenia
   **And** dla configu z błędem kod to `6` (`ConfigInvalid`), a stdout ma po jednej linii na błąd z plikiem, ścieżką JSON (gdy jest) i powodem, w tej samej kolejności i z tymi samymi błędami co `ConfigValidation.Validate`; brakujący, nieczytelny i niepoprawny JSON też dają kod 6
5. **Fixtury**
   **Given** `tools/samples/config/` (poprawny) i `tools/samples/config/invalid/` (pliki z jednym błędem)
   **When** testy budują katalog z poprawnych próbek, a w nim podmieniają jeden plik na plik z `invalid/` albo go kasują
   **Then** próbka bazowa daje 0, a każdy plik z `invalid/` daje 6 z błędem wskazującym właściwy plik; test z polem nieznanym starszej wersji (`settings-unknown-field.json`) jest tym, który dowodzi P6
6. **Dokumentacja kroku**
   **Given** `docs/release.md`
   **When** czytamy ją po zmianie
   **Then** jest sekcja po angielsku o sprawdzeniu configu kandydata wydania: kiedy (po tagu `-rc.N`, przed tagiem stabilnym), jak (kopia `config\` urządzenia do katalogu poza repo albo wskazanie jej wprost, `MediaStation.exe --check-config "<katalog>"`, wynik przez przekierowanie, bo exe jest `WinExe`), co znaczy kod 0 i 6, i że config urządzenia nie jest czytany na maszynie deweloperskiej
   **And** słowniczek kodów wyjścia w `ExitCode.cs` (komentarz `ConfigInvalid`) wymienia nowy tryb
7. **Testy padają na asercji**
   **Given** nowe testy parsera, trybu i fixtur
   **When** biegną na bazie ze stubem (patrz `Verify`)
   **Then** padają na asercji z komunikatem, nie błędem kompilacji, a po zmianie przechodzą

## Verify

- Na bieżącej maszynie (zapisz jej nazwę w planie): `dotnet build -c Release` bez błędów i raz `dotnet test --filter "Category!=Desktop"`, przez bramkę `pwsh -NoProfile -File tools/run-gates.ps1 -Ref <ref>` (`GATE PASS`).
- Czerwona asercja: test potrzebuje nowego typu (`CliMode.CheckConfig`) i metody trybu, więc plan najpierw dodaje na bazie minimalny zalążek: rekord `CliMode.CheckConfig(string? Directory)`, parser zwracający `Invalid`, a runner trybu zwracający `ExitCode.Ok` bez sprawdzania. Testy parsera (kryterium 1) i fixtur (kryterium 5: każdy plik z `invalid/` ma dać 6) padają wtedy na asercji. Plan zapisuje nazwy czerwonych testów i komunikaty. Logika trybu leży w funkcji, którą test woła bez procesu (Core albo App, jak `SmokeMode` z seamami), a `CompositionRoot` tylko ją wywołuje.
- Test kryterium 2 w stylu `CompositionRootStartupOrderTests`: gałąź `--check-config` stoi przed mutexem, logiem i `install.json`, jak `--version`.
- Brak żywego uruchomienia exe z prawdziwym configiem urządzenia: config urządzenia nie leży na tej maszynie i nie wolno go tu czytać. Punkt „build `rc` czyta config urządzenia (UM760)”: `not-applicable`, powód `live checks off`; wykonuje go użytkownik albo agent odbioru przy następnym wydaniu według `docs/release.md`.

## Boundaries

- Must not change: `ConfigValidation`, `ConfigPreflight`, schematy configu i kody wyjścia o istniejących wartościach (nowy tryb używa `Ok` i `ConfigInvalid`; nowa wartość `ExitCode` jest zbędna), tryb `--smoke`, `--version`, zwykły start i supervisor.
- Poza zakresem: naprawa albo migracja configu urządzenia, odczyt `config\` prawdziwego urządzenia na maszynie deweloperskiej, automatyczne uruchamianie sprawdzenia przez Updater albo supervisor, `release-manifest`.

## References

- parent — _bmad-output/backlog/backlog.md
- research — _bmad-output/research-release-strategy/research-release-strategy.md, §5 (ścisła konfiguracja), §6 (P6, P7)
- source — src/MediaStation.Core/Cli/CliArgs.cs
- source — src/MediaStation.Core/Cli/StartDecision.cs
- source — src/MediaStation.Core/Cli/ExitCode.cs
- source — src/MediaStation.Core/Config/ConfigPreflight.cs
- source — src/MediaStation.App/Config/ConfigFileReader.cs
- fixtures — tools/samples/config/, tools/samples/config/invalid/
- doc — docs/release.md

## Notes

- Decision: dwa bilety z decyzji użytkownika o strategii wydań (a1, P3; 2026-12-05 (auto)); ten bilet realizuje P7. Bez pierwszeństwa, ale przed następnym wydaniem.
- Decision: istniejący `--smoke` i `ConfigPreflight`/`ConfigValidation` nie wystarczają, więc jest nowy tryb `--check-config [<katalog>]`. Powody: `--smoke` czyta tylko `config\` zainstalowanej wersji, bierze mutex, pisze log i startuje przeglądarkę; żaden tryb nie czyta config z wybranego katalogu bez UI (2026-12-05 (auto)).
- Decision: kod wyjścia: istniejące `ConfigInvalid` (6), bez nowej wartości w `ExitCode`. Wartość 6 już znaczy „config nie przeszedł walidacji w trybie bez ekranu błędu” (komentarz w `ExitCode.cs`), a nowy kod nie dodaje informacji (2026-12-05 (auto)). Test kodu istnieje w trybach, które go używają; nowy test sprawdza, że `--check-config` zwraca 6 dla każdego pliku `invalid/`.
- Decision: katalog jest opcjonalny; bez niego tryb czyta `config\` zainstalowanej aplikacji, co jest krokiem na urządzeniu. Katalog jawny umożliwia testy na fixturach i sprawdzenie kopii (2026-12-05 (auto)).
- Decision: bez wpisu logu: tryb jest sprawdzeniem w terminalu, jak `--version`, i działa przy chodzącej aplikacji. Wynik idzie na stdout (2026-12-05 (auto)).
- Decision: ryzyko `medium`: tryb jest tylko do odczytu, ale fałszywe „0” dałoby tag stabilny z configiem, który odrzuci supervisor (P6). Sprawdzenie ponad kryteria: test kryterium 5 z `settings-unknown-field.json` (pole nieznane wydaniu daje 6) (2026-12-05 (auto)).
- Decision: bez zmian w architekturze i UX. Tryb dodaje flagę CLI obok `--version` i `--smoke` (AD-13 opisuje tryby CLI); jeśli build uzna, że AD-13 ma wymieniać `--check-config`, to jest osobne zadanie Winstona, nie edycja w tym bilecie (2026-12-05 (auto)).
