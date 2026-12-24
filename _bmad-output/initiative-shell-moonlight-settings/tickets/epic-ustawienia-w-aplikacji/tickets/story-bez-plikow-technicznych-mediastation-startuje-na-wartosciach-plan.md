---
title: 'Bez plików technicznych MediaStation startuje na wartościach wbudowanych'
type: 'feature'
ticket: '4'
created: '2026-12-24'
status: built
baseline_revision: 'db692579267ea0e543b2e4c9f3d65da61b58229a'
route: 'full'
route_source: 'pinned'
risk: 'medium'
review: thorough
review_source: 'pinned'
lenses_ran: [blind-hunter, edge-case-hunter, verification-gap, intent-alignment]
review_loop_iteration: 0
followup_review_recommended: false
context:
  - _bmad-output/initiative-mediastation-mvp/architecture-mediastation/architecture-mediastation.md
warnings: []
deferred:
  - summary: >-
      Usunięcie zepsutego pliku technicznego naprawia config, ale nie czyści listy odrzuconych wersji (DW-NEW-1.4-1).
    evidence: |-
      `ConfigFolderStamp` (`VersionFolderStore.cs`) liczy tylko czasy istniejących plików. Przed tym biletem usunięcie pliku
      nie naprawiało configu, więc skutek pojawia się razem z E01-REQ-05. Zmiana reguły to decyzja o AD-17 i AD-24 (INV-8).
    location: >-
      src/MediaStation.App/Supervise/VersionFolderStore.cs (ConfigFolderStamp)
    severity: medium
---

<intent-contract>

## Intent

**Traces:** E01-REQ-05, E01-REQ-15; INV-5, INV-7, INV-8

**Problem:** Brak `apps.json`, `input.json` albo `settings.json` jest dziś błędem configu. Pusta instalacja nie ma więc ani ekranu głównego, ani sterowania, a na ekranie błędu nie działa pilot, klawiatura ani pad.

**Approach:** Za brakujący plik MediaStation bierze wartość wbudowaną, czyli rekord w Core, który przechodzi tę samą walidację. Mapa bazowa w kodzie działa zawsze, pod `input.json`. Na ekranie błędu configu Orchestrator i InputHub działają na wartościach wbudowanych, ale bez żadnej aplikacji.

## Boundaries & Constraints

**Always:**
- INV-5: dom z trzema plikami technicznymi ma po zmianie te same kafelki, te same Actions i ten sam profil Netflixa.
- INV-7: trzy pliki techniczne zachowują schemat i ścisłą walidację. App nie zmienia ich treści i nie tworzy brakujących plików.
- INV-8: reszta kontraktu MVP zostaje bez zmian. Core nie robi I/O (AD-3).
- Kolejność warstw wejścia: `input.json`, a pod nim mapa bazowa. Klawisze bazowe mają jedno źródło w kodzie.
- Wartość wbudowaną daje tylko stan „brak pliku”. Plik nieczytelny albo niepoprawny zostaje błędem.
- Na ekranie błędu configu nic nie startuje, nic nie jest sondowane i nic nie pisze w `config\`.
- `--calibrate-input` działa jak dziś: brak pliku to dalej `configError` i kod 6.

**Never:**
- Nauczone przyciski, tryb `learning`, `SetInputMap`, przyciski ekranu błędu, `configRecovery` i kod 19 (epic-pilot-wersja-i-naprawa).
- Ukryty wpis `moonlight-app` przy istniejącym `apps.json` i lista hostów (epic-hosty-moonlight).
- Ekran ustawień i ukrywanie kafelków (1.5), kolejność kafelków (1.6), pole tekstowe i nazwy (1.7), język i autostart (1.8).
- Kreator przy `wizard.state = pending`: w tym bilecie nowa instalacja pokazuje ekran główny.
- Zmiana reguły `ClearRejected` i blokady gotowości (AD-17, AD-24, DW-591). Te decyzje należą do Winstona.
- Zmiana protokołu Shella i kodu w `web/`, poza nowym testem.

## I/O & Edge-Case Matrix

| ID | Scenario | Input / State | Expected Output / Behavior | Error Handling |
|----|----------|--------------|---------------------------|----------------|
| E01-REQ-05 | Pusta instalacja | `config\` pusty albo bez folderu | ekran główny, kafelki `netflix` i `moonlight-app`, trzy wpisy `info configFileDefaulted` z `file` | brak ikon: `appIconMissing`, kafelek z samym tytułem |
| E01-REQ-05 | Brak jednego pliku | bez `settings.json`, dwa pliki poprawne | dwa pliki z dysku, `settings` wbudowane, jeden wpis `configFileDefaulted` | brak błędu |
| E01-REQ-05 | Zły plik | `apps.json` = `{` | ekran błędu configu z `apps.json` jak dziś | wpis `configError` |
| E01-REQ-05 | Zły plik i brak innego | `apps.json` = `{`, bez `input.json` | ekran błędu tylko z `apps.json`; `configFileDefaulted` dla `input.json` | brakujący plik nie jest na liście błędów |
| E01-REQ-05 | Plik nieczytelny | `input.json` zablokowany | ekran błędu | plik nie dostaje wartości wbudowanej |
| E01-REQ-05 | `--check-config`, brak pliku | folder istnieje, bez `input.json` | kod 0, `config ok: …`, potem `warning: input.json: brak pliku, obowiązuje wartość wbudowana` | — |
| E01-REQ-05 | `--check-config`, zły argument | podany folder nie istnieje | kod 6 i jedna linia `<folder>: brak folderu` | literówka w ścieżce nie daje `config ok` |
| E01-REQ-15 | Bez `input.json` | każdy klawisz mapy bazowej i przycisk pada | te same `kind` jak z przykładowym `input.json` | — |
| E01-REQ-15 | `input.json` autora | przykład z repo, VK `0x01`–`0xFE` i 14 przycisków pada | mapa skuteczna równa zapisowi sprzed zmiany | — |
| E01-REQ-15 | `input.json` bez Esc | tylko pilot, klawisz `0x1B` | `back` z mapy bazowej | — |
| E01-REQ-15 | Inne przypisanie | `input.json`: `0x71` = `home` | `home` | wygrywa `input.json` |
| E01-REQ-15 | Ekran błędu | zły `apps.json`; Home, strzałka, OK, Wstecz, Klawiatura | Action dochodzi do Orchestratora albo Shella; snapshot dalej ma `configError` i puste `apps` | brak Intent, brak komendy do aplikacji |
| INV-5 | Config `v0.3.0` | `tests/fixtures/config-v0.3.0` | config równy dzisiejszemu, zero `configFileDefaulted` | — |

</intent-contract>

## Code Map

Core:
- `src/MediaStation.Core/Config/ConfigValidation.cs` -- `Validate(files)` i `Load<T>`; `ConfigResult` ma config tylko bez błędów. Ścisłe `Validate(files)` zostaje domyślne: używają go kalibracja i `Input/KeyboardButtonMapping.cs`.
- `src/MediaStation.Core/Config/ConfigPreflight.cs` -- `RequiredFiles`, `CheckFile`, tekst „brak pliku”. Bez zmian.
- `src/MediaStation.Core/Config/{AppsConfig,InputConfig,Settings}.cs` -- rekordy. Domyślne `InputGamepad` to już dzisiejsza mapa pada, a `new Settings()` to domyślne ustawienia. Komentarz w `Settings.cs` mówi, że plik jest wymagany.
- `src/MediaStation.Core/Config/ShellSnapshotFactory.cs` -- pierwszy snapshot (`rev` 0), także z błędami. Bez zmian.
- `src/MediaStation.Core/Config/StartupPreferences.cs` -- tabela startu i `HasTechnicalFile`. Bez zmian.
- `src/MediaStation.Core/Input/InputPolicy.cs` -- konstruktor scala klawisze urządzeń do `_kinds` przez `TryAdd`, więc pierwsze wygrywa.
- `src/MediaStation.Core/Input/{GamepadPolicy,InputCalibration}.cs` -- bez zmian. Kalibracja nie używa `InputPolicy`.
- `src/MediaStation.Core/Orchestrator/Orchestrator.cs` -- konstruktor; `Snapshot()` (ok. 333) wpisuje na stałe `Placeholder` i pustą listę błędów.
- `src/MediaStation.Core/Orchestrator/Orchestrator.Startup.cs` -- `OnOrchestratorStarted`: routing, sondy, czyszczenie starych wyciszeń, start sprawdzania aktualizacji.
- `src/MediaStation.Core/Cli/{ConfigCheck,ExitCode}.cs` -- linie i kody `--check-config`; komentarz `ConfigInvalid` wymienia brak pliku.

App:
- `src/MediaStation.App/Config/ConfigLoader.cs` -- jedno wejście dla startu, `--smoke` i kalibracji. `Loaded` ma tylko przeczytane bajty, więc wartości wbudowane nie trafią do `last-good\`.
- `src/MediaStation.App/Config/CheckConfigMode.cs` -- czyta folder i woła `ConfigCheck`.
- `src/MediaStation.App/CompositionRoot.cs` -- `LoadConfig` (199), kalibracja (219), smoke (290), `StartRun` (296) z `return` przy błędzie configu, `UpdaterSetup.Resolve` (372), `ApplyVersionRequestWatcher` (539), `InputPolicy` (608).
- `src/MediaStation.App/Hosts/HostSelection.cs` -- `CreateOrchestrator` (63).
- `src/MediaStation.App/Shell/ShellBridge.cs` -- `onHomeScreen` tylko dla snapshotu bez błędów, `onConfigBlocked` raz dla snapshotu z błędami. Bez zmian.
- `BrowserHost`, `MoonlightHost`, `NativeAppHost` -- przyjmują config bez aplikacji; konstruktor `BrowserHost` nie sprawdza ich liczby.

Testy, które pilnują dzisiejszej reguły i zmieniają się razem z nią (`tests/MediaStation.Core.Tests/`):
- `CheckConfigModeTests.cs` (55, 116, 141, 241), `PreferencesSourceTests.cs` (48, 57), `PreferencesStoreTests.cs` (452), `CompositionRootStartupOrderTests.cs` (94 i test fabryki Orchestratora).
- Bez zmian zostają `ConfigValidationTests.cs`, `ConfigPreflightTests.cs` i `SmokeModeTests.cs`.
- Do użycia ponownie: `ReadinessGateTests`, `SupervisorRunPreferencesTests`, `RecordingLog`. Plik App bez WPF trzeba dołączyć w `MediaStation.Core.Tests.csproj`.

Web (tylko odczyt): `ConfigErrorScreen.tsx` nie ma fokusu ani akcji, a `focus.ts` działa z `apps: []`.

## Tasks & Acceptance

**Execution:**
- [x] `tests/fixtures/input-before-1.4/effective-map.json`, `tests/MediaStation.Core.Tests/EffectiveInputMapTests.cs` -- zapisz mapę skuteczną dzisiejszej `InputPolicy` i `GamepadPolicy` dla `tools/samples/config/input.json`: VK `0x01`–`0xFE`, 14 przycisków pada, `gamepadHome`. Zrób osobny commit przed każdą zmianą w `src` -- zapis sprzed zmiany nie może powstać z nowego kodu.
- [x] `src/MediaStation.Core/Input/BaseInputMap.cs` -- dodaj dziesięć klawiszy bazowych (`0x25` left, `0x26` up, `0x27` right, `0x28` down, `0x0D` ok, `0x1B` i `0xA6` back, `0x24` i `0xAC` home, `0x71` keyboard) i czystą funkcję mapy skutecznej -- jedno źródło klawiszy.
- [x] `src/MediaStation.Core/Input/InputPolicy.cs` -- weź mapę klawiszy z tej funkcji: najpierw urządzenia z configu, potem mapa bazowa -- E01-REQ-15.
- [x] `src/MediaStation.Core/Config/BuiltInConfig.cs` -- dodaj rekordy wbudowane `Apps`, `Input`, `Settings` i config ekranu błędu (Design Notes) -- E01-REQ-05.
- [x] `src/MediaStation.Core/Config/ConfigValidation.cs` -- dodaj tryb, który za stan `Missing` bierze rekord wbudowany i sprawdza go tymi samymi regułami. Dodaj do `ConfigResult` listę `Defaulted`, pełną także przy błędzie innego pliku -- jedna walidacja.
- [x] `src/MediaStation.Core/Config/Settings.cs`, `src/MediaStation.Core/Cli/ExitCode.cs` -- popraw komentarze o brakującym pliku.
- [x] `src/MediaStation.Core/Cli/ConfigCheck.cs`, `src/MediaStation.App/Config/CheckConfigMode.cs` -- brak pliku daje linię `warning:` i kod 0; podany folder, którego nie ma, daje kod 6.
- [x] `src/MediaStation.App/Config/ConfigLoader.cs` -- start i `--smoke` biorą wartości wbudowane i piszą `info configFileDefaulted {file}`. Zamień parametr `readPreferences` na `calibration`: bez `preferences.json` i ze ścisłą walidacją.
- [x] `src/MediaStation.Core/Orchestrator/Orchestrator.cs`, `Orchestrator.Startup.cs` -- przyjmij listę `ConfigError`. Gdy nie jest pusta, każdy snapshot ma ekran `configError`, te błędy i puste `apps`, a start daje tylko routing `shell` i snapshot.
- [x] `src/MediaStation.App/Hosts/HostSelection.cs` -- przekaż listę błędów do Orchestratora.
- [x] `src/MediaStation.App/CompositionRoot.cs` -- usuń `return` przy błędzie configu i idź dalej z configiem ekranu błędu. Nie wołaj wtedy `UpdaterSetup.Resolve` i nie startuj `ApplyVersionRequestWatcher`. Kalibracja woła `LoadConfig(log, calibration: true)`.
- [x] `tests/MediaStation.Core.Tests/` -- pokryj każdy wiersz macierzy: `BuiltInConfigTests` (rekordy zapisane do JSON przechodzą walidację plików), `EffectiveInputMapTests`, `ConfigLoaderDefaultsTests` (L1 na folderze tymczasowym), `OrchestratorConfigErrorTests`. Popraw testy wymienione w Code Map.
- [x] `tests/MediaStation.Core.Tests/ConfigErrorStartTests.cs` -- przepuść snapshoty Orchestratora z błędem przez prawdziwy `ShellBridge`, `ReadinessGate` i `PreferencesStore`: gotowość nie powstaje, `onConfigBlocked` idzie raz, `config\` jest bajt w bajt taki sam.
- [x] `web/shell/src/ConfigErrorScreen.test.tsx` -- dodaj test całego `App`: ekran błędu po każdej Action zostaje i nie wysyła Intent.
- [x] `docs/release.md` -- popraw tabelę kodów i opis `--check-config` (po angielsku).
- [x] `_bmad-output/initiative-mediastation-mvp/architecture-mediastation/architecture-mediastation.md`, `.memlog.md` obok niego -- oznacz zbudowane punkty i popraw stare AD (lista w Design Notes).

**Acceptance Criteria:**
- E01-REQ-05: WHEN MediaStation startuje z pustym `config\`, the system shall pokazać w pierwszym snapshocie Orchestratora ekran główny z dokładnie dwoma kafelkami: Netflix i Moonlight.
- E01-REQ-05: WHEN MediaStation startuje bez pliku technicznego, the system shall zapisać jeden wpis `info configFileDefaulted` z nazwą tego pliku.
- E01-REQ-05: WHEN rekordy wbudowane są zapisane jako trzy pliki JSON, the system shall przyjąć je w ścisłej walidacji bez błędu.
- E01-REQ-05: IF plik techniczny istnieje i jest niepoprawny, THEN the system shall pokazać ten sam ekran błędu i te same wpisy `configError` co przed zmianą.
- E01-REQ-05: WHEN nowa instalacja z pustym `config\` zgłosi gotowość, the system shall zapisać tylko `preferences.json` i jego kopie, bez żadnego pliku technicznego.
- E01-REQ-15: WHILE `input.json` nie istnieje, the system shall dać dla każdego klawisza mapy bazowej i przycisku pada ten sam `kind` co z przykładowym `input.json`.
- E01-REQ-15: WHERE `input.json` przypisuje klawisz bazowy inaczej, the system shall użyć przypisania z `input.json`.
- E01-REQ-15: WHILE widać ekran błędu configu, the system shall dostarczyć Action z mapy bazowej do Orchestratora i wykonać Home jako `ShowShell`.
- E01-REQ-15: WHILE widać ekran błędu configu, the system shall nie wysłać żadnej komendy startu, sondy ani zatrzymania aplikacji.
- INV-5: WHEN config to `tests/fixtures/config-v0.3.0`, the system shall dać tę samą listę kafelków i tę samą mapę skuteczną co przed zmianą.
- INV-7: WHEN MediaStation startuje z dowolnym zestawem plików technicznych, the system shall zostawić te pliki bajt w bajt takie same.
- INV-8: WHEN działa `--calibrate-input` i brakuje pliku technicznego, the system shall zakończyć proces kodem 6 z wpisem `configError`.
- INV-8: IF config ma błąd w okresie próbnym, THEN the system shall raz zgłosić supervisorowi zablokowany config, jak przed zmianą.

## Implementation Notes

- Dev, bieg bez człowieka, na ALDER (płyta `B760 Pro RS/D4`).
- Zapis mapy sprzed zmiany powstał ze starego kodu: `git archive HEAD` (`db692579`) do folderu poza repo i tam jednorazowy test zapisujący. W gałęzi commit zapisu `77b045cb` stoi przed commitem `src` `baf00dad`.
- Nowe pliki: `Core/Input/BaseInputMap.cs`, `Core/Config/BuiltInConfig.cs`; testy `EffectiveInputMapTests`, `BuiltInConfigTests`, `ConfigLoaderDefaultsTests`, `OrchestratorConfigErrorTests`, `ConfigErrorStartTests`; zapis `tests/fixtures/input-before-1.4/effective-map.json`.
- `ConfigValidation.Validate(files, builtInForMissing)`: domyślnie ścisłe jak dotąd, więc kalibracja i `KeyboardButtonMapping` się nie zmieniają.
- Brak podanego folderu w `--check-config` sprawdza App (`CheckConfigMode`), bo Core nie robi I/O; linię daje `ConfigCheck.FolderMissing`.
- `InputPolicy` bierze mapę klawiszy z `BaseInputMap.Effective`; parser `0xNN` przeszedł tam z `InputPolicy`.
- Test `InputPolicyTests.Unknown_vk_is_not_swallowed_and_gives_no_action` brał F2 jako klawisz bez funkcji. F2 jest w mapie bazowej, więc test bierze F1.
- Zadanie planu mówiło o teście całego `App`. Wymagał DOM, a AD-13 i `web/vitest.config.ts` mówią, że Shell nie ma DOM. Po przeglądzie (BH-11) test działa bez DOM na `applySnapshot` i `applyAction`.
- Pełne `dotnet build` daje 11 ostrzeżeń (`NU1903` `YamlDotNet` 18.1.0, `CA1416`, `xUnit1031`, `xUnit1051`, `xUnit2031`). Żadne nie jest w pliku tego biletu, a plan oczekiwał zera.
- `master` poszedł dalej po bazie (decyzje AD-24 i AD-27 w architekturze). Gałąź ich nie ma; scala Lead.

## Plan Change Log

## Review Triage Log

### 2026-12-24 — Review pass
- verdicts: 22 findings — high 0, medium 4, low 18, false 0, maybe-false 0
- patches: cztery wpisy w commicie `f5104cc3` (`docs/release.md` dwa zdania; `ConfigErrorScreen.test.tsx` bez DOM; `CompositionRootStartupOrderTests` z wycinkiem okablowania). Po poprawkach: `dotnet build` kod 0, `dotnet test` 6571/6571, web `contracts`, `typecheck`, `test` 2482/2482, `build:shell`, `test:edge` 135/135.
- findings:
  - `[low]` `[patch]` BH-1: `--check-config` z istniejącym, ale złym folderem daje `config ok` i kod 0 — prawda; pusty folder to poprawny config (E01-REQ-05, nowa instalacja), więc kod zostaje. Poprawka: zdanie w `docs/release.md` o liniach `warning:`.
  - `[low]` `[patch]` BH-2: kontrola P7 przepuszcza plik zgubiony albo źle nazwany — ta sama przyczyna co BH-1, ta sama poprawka.
  - `[low]` `[patch]` BH-3: `docs/release.md` („Release day”, rule P7) mówi, że przy błędzie configu Orchestrator nie startuje — od tej zmiany to nieprawda. Poprawka: zdanie mówi o ekranie błędu.
  - `[low]` `[reject]` BH-4: nowa instalacja z jednym ręcznie dodanym plikiem dostaje „Eliza” — prawda, ale to wprost wiersz tabeli startu AD-24 („co najmniej jeden plik techniczny”, zbudowany w 1.1). Wymaga ręcznego pliku przed pierwszym startem; zmiana to nowy warunek i decyzja Winstona.
  - `[low]` `[reject]` BH-5: klawisza z mapy bazowej nie da się wyłączyć — tak każe E01-REQ-15 („zawsze mapować”, `input.json` tylko zmienia funkcję). Dom autora to przykład z repo, który ma wszystkie dziesięć klawiszy, więc INV-5 zachodzi.
  - `[low]` `[reject]` BH-6: F2 albo Y na ekranie błędu otwiera klawiaturę ekranową bez pola — tak samo jak na ekranie głównym (AD-8 „Klawiatura bez pola”, wiersz macierzy „Ekran błędu”). Wstecz, Home i Klawiatura ją zamykają (`OnOskAction`). Ignorowanie to nowy warunek dla rzadkiego ekranu.
  - `[low]` `[reject]` BH-7: wbudowane wejście nie ma sygnatury pilota ani HID, a ekran błędu pomija poprawny `input.json` — AD-24 mówi, że ekran błędu i brak pliku biorą wartości wbudowane, a HID nie jest w mapie bazowej E01-REQ-15. Przyciski nauczone są poza biletem. Przed zmianą ekran błędu nie miał żadnego sterowania.
  - `[low]` `[reject]` BH-8: `--calibrate-input` wymaga trzech plików — intencja wyłącza to z biletu („Must not change: `--calibrate-input`”).
  - `[medium]` `[defer]` BH-9: usunięcie zepsutego pliku nie czyści listy odrzuconych wersji — prawda (`ConfigFolderStamp`). Zmiana reguły to AD-17 i AD-24, a intencja wiąże resztę kontraktu MVP (INV-8). `DW-NEW-1.4-1`.
  - `[low]` `[reject]` BH-10: brak ryzyka cofnięcia wersji w AD-24 — rollback supervisora wraca tylko do wersji, która startowała z tym samym configiem. Zostaje ręczne cofnięcie przez `install.ps1` po usunięciu pliku; rzadkie, a ekran błędu nazywa brakujący plik.
  - `[low]` `[patch]` BH-11: test całego `App` w jsdom łamie AD-13 („Shell dalej nie ma DOM”; to samo mówi `web/vitest.config.ts`) — poprawka: test bez DOM na `applySnapshot` i `applyAction` z `focus.ts` (żadna Action nie daje Intent; ekran bierze się tylko ze snapshotu). Zadanie planu mówiło o całym `App`; obserwowalny wynik wiersza macierzy zostaje.
  - `[medium]` `[patch]` BH-12: asercja o braku wczesnego `return` niczego nie pilnuje — poprawka w teście okablowania (razem z VG-1).
  - `[low]` `[reject]` BH-13: `--smoke` z brakującym plikiem nie ma testu trybu — `SmokeMode` dostaje gotowy `ConfigResult`; wartości wbudowane pokrywa `ConfigLoaderDefaultsTests`, a oba wyniki trybu `SmokeModeTests`.
  - `[low]` `[patch]` ECH-1: podany folder bez żadnego pliku technicznego daje kod 0 — ta sama przyczyna co BH-1.
  - `[medium]` `[patch]` VG-1: okablowanie pętli i wejścia na ekranie błędu ma tylko test tekstu, który przepuszcza nowe wczesne wyjście — poprawka: wycinek od `var configError` do `inputHub.Start();` bez `return;`, z `loop.Start();` i z jedynym warunkiem `!configError` przy `--apply-version`.
  - `[low]` `[reject]` IA-1: na ekranie błędu poprawny `input.json` nie działa (przypisania, HID, Home z pilota nad obcym oknem) — ta sama rzecz co BH-7 (AD-24).
  - `[low]` `[reject]` IA-2: bez `input.json` nie działa przycisk HID klawiatury pilota — ta sama rzecz co BH-7.
  - `[low]` `[reject]` IA-3: F2 na ekranie błędu otwiera klawiaturę ekranową bez celu — ta sama rzecz co BH-6.
  - `[low]` `[reject]` IA-4: `input.json` bez klawisza bazowego dostaje go po zmianie — tak każe E01-REQ-15 (BH-5).
  - `[low]` `[reject]` IA-5: pusta instalacja ma kafelki bez ikon i `appIconMissing` — tak mówi wiersz macierzy „Pusta instalacja”.
  - `[medium]` `[patch]` IA-6: testy kończą się na snapshocie i polityce, a `CompositionRoot` sprawdza tylko tekst źródła — ta sama luka co VG-1; kroki żywe są `not-applicable`.
  - `[low]` `[patch]` IA-7: kod 6 dla brakującego folderu to nowa reguła, a zły istniejący folder daje kod 0 — ta sama przyczyna co BH-1.

## Design Notes

**Rekordy wbudowane (auto):**

```csharp
new WebApp("netflix", Video, "Netflix", "netflix.png", "netflix", Edge, 9224)
new MoonlightApp("moonlight-app", Game, "Moonlight", "moonlight.png") // bez Host i App: cała aplikacja
new InputConfig([urządzenie "*" z BaseInputMap], [Back, Start])
new Settings()
```

- `netflix` i port 9224 są takie jak w przykładzie z repo. Gdy ktoś usunie `apps.json`, profil `profiles\netflix` i logowanie zostają. `moonlight-app` to id z AD-25.
- Wbudowane wejście nie ma sygnatury pilota. Home z pilota działa wtedy nad oknami MediaStation, ale nad obcym oknem nie jest rozpoznany jako `remote`. AD-24 mówi, że wbudowane wejście to mapa bazowa, więc plan tego nie rozszerza.
- Mapa pada: domyślne wartości rekordu są warstwą bazową. Jawne `null` w `input.json` dalej wyłącza przycisk (INV-7).

**Ekran błędu (auto):** config tego ekranu to wbudowane wejście i ustawienia oraz pusty rejestr. Obowiązuje także wtedy, gdy zepsuty jest tylko `preferences.json` (AD-24). Pusty rejestr sprawia, że Orchestrator nie ma czego uruchomić, więc nie trzeba warunku w każdej ścieżce. Aktualizacje zostają wyłączone jak dziś. Bez tego warunku `UpdaterSetup` wziąłby wbudowane repo zamiast repo użytkownika. `InitialPreferences` jest puste, więc nie ma zapisu migracji.

**Kod 6 dla brakującego folderu (auto):** brak pliku to dziś poprawny stan, więc literówka w ścieżce dałaby `config ok`. Dlatego podany folder musi istnieć. Bez argumentu brak `config\` to nowa instalacja i kod 0.

**Architektura do poprawienia w tej gałęzi** (reguła „Zmiana AD w budowie”, znacznik `[zbudowane, ticket 1.4, <data> (auto)]`):
- AD-24: punkt „Brak pliku technicznego nie jest błędem”; znacznik tabeli startu (usuń zdanie o wierszu „pusty”); w „Ekranie błędu configu” tylko zdania o wartościach wbudowanych i o tym, że nic nie startuje; w `--check-config` linia ostrzeżenia i brak folderu.
- AD-28: tylko zdanie o mapie bazowej. Nagłówki AD-24 i AD-28 zostają `[do zbudowania]`.
- AD-8 (ok. 539) i AD-11 (ok. 716–717): usuń zdania „dziś” i „do tej pory”.
- `.memlog.md`: jeden wpis `event`.

**Ryzyko przyjęte:** `ConfigFolderStamp` nie widzi usunięcia pliku. Gdy użytkownik naprawi config przez usunięcie zepsutego pliku, odrzucona wersja zostaje na liście do następnego zapisu pliku technicznego. Zmiana wymaga decyzji o AD-24 i AD-17, więc jest poza biletem.

## Verification

Plan powstał na ALDER (płyta `B760 Pro RS/D4`), na commicie `810a240c5897318dd3e7f6a54abe16ff597d3106`. Etap planu nie uruchamiał budowania ani testów.

**Commands:**
- `dotnet build MediaStation.slnx` -- expected: kod 0, bez ostrzeżeń.
- `dotnet test MediaStation.slnx --filter "Category!=Desktop"` -- expected: kod 0. Całe wyjście zapisz do `%TEMP%\mediastation-briefs\1.4-dev-test-<k>.log`, a ścieżkę i każdy czerwony test wpisz do planu.
- w `web/`: `npm ci`, `npm run contracts`, `npm run typecheck`, `npm test`, `npm run build:shell`, `npm run test:edge` -- expected: kod 0 dla każdej komendy.
- `git diff --exit-code v0.3.0 -- tools/samples/config` -- expected: kod 0, przykładowy config bez zmian.
- `git log --format=%H -- tests/fixtures/input-before-1.4` -- expected: commit zapisu jest przed pierwszym commitem, który zmienia `src`, i nikt go potem nie zmienił.
- `tools/run-gates.ps1 -Ref 1.4` -- expected: ostatnia linia `GATE PASS`. Uruchom w tle, z limitem co najmniej 60 min.

**Live (not-applicable: live checks off):**
- Start App z pustym `config\`: ekran główny z dwoma kafelkami i trzy wpisy `configFileDefaulted` w logu -- `not-applicable`, powód `live checks off`.
- Start App z `apps.json` = `{`: ekran błędu, a Home z klawiatury daje wpis Action w logu -- `not-applicable`, powód `live checks off`.
- Fizyczny pilot i pad bez `input.json` -- `not-applicable`, powód `live checks off`; best-effort w akceptacji epiki na UM760.

### Merge of master 2026-12-24

Etap dev #2, maszyna ALDER (płyta `B760 Pro RS/D4`). Merge commit: `cc67b986` (rodzice: gałąź `eb1cc884`, `master` `2b74f611`). Ten merge załatwia zdanie o `master` w „Ryzykach” niżej.

**Konflikty** (trzy pliki w `_bmad-output/initiative-mediastation-mvp/`):

| Plik | Rozwiązanie |
| --- | --- |
| `architecture-mediastation/.memlog.md` | Zostały obie strony: najpierw wpis ticketu 1.4, potem wpisy z `master`. |
| `architecture-mediastation/architecture-mediastation.md` | Zostały nowe reguły AD-24 z `master` („Nieudany sygnał gotowości”). Nagłówek „Tabela startu” ma znacznik z gałęzi, bez dopisku o ticketcie 1.4. |
| `deferred-work.md` | Wpisy z `master` bez zmian (ostatni: DW-593). Za nimi stoi `DW-NEW-1.4-1`. |

**Przegląd merge:** nie biegł. Konflikty dotyczą tylko plików w `_bmad-output/`.

**Wpływ na ticket 1.4:** nowy tekst AD-24 i AD-27 z `master` nie zmienia zachowania, które buduje ten ticket. Nowe reguły należą do ticketów 1.5 i 1.7 oraz do epic-pilot-wersja-i-naprawa.

**Komendy.** Pełne testy i bramka nie biegły (polecenie Epic Leada: bramka merge biegnie zaraz po tym etapie).

| Komenda | Kod | Commit | Wynik |
| --- | --- | --- | --- |
| `git merge --no-edit master` | 1 | `eb1cc884` | trzy konflikty |
| `git diff --name-only --diff-filter=U` | 0 | przed `cc67b986` | pusto |
| `git diff --check` i `git diff --cached --check` | 0 | przed `cc67b986` | pusto |
| `git grep -n -E "^(<<<<<<<\|=======\|>>>>>>>)( \|$)" -- <trzy pliki>` | 1 | przed `cc67b986` | pusto (brak znaczników) |
| `dotnet build MediaStation.slnx` | 0 | `cc67b986` | 0 błędów, 18 ostrzeżeń; merge nie zmienia plików kodu |

## Auto Run Result

Status: built

Etap: dev, bieg bez człowieka. Maszyna: ALDER (płyta `B760 Pro RS/D4`, Windows 11 Home). `bmad-build-auto` jest wycofywany na rzecz `bmad-agent-dev` (Amelia) w trybie auto.

**Zmiana.** Brak `apps.json`, `input.json` albo `settings.json` nie jest błędem: start i `--smoke` biorą wartość wbudowaną i piszą `configFileDefaulted`. Mapa bazowa leży pod `input.json`. Na ekranie błędu configu Orchestrator i wejście działają na wartościach wbudowanych, bez żadnej aplikacji. `--check-config` daje przy brakującym pliku linię `warning:` i kod 0, a przy brakującym podanym folderze kod 6. `--calibrate-input` działa jak przedtem.

**Pliki.**
- `src/MediaStation.Core/Input/BaseInputMap.cs` (nowy) — dziesięć klawiszy bazowych i mapa skuteczna.
- `src/MediaStation.Core/Config/BuiltInConfig.cs` (nowy) — rekordy wbudowane i config ekranu błędu.
- `src/MediaStation.Core/Config/ConfigValidation.cs` — wartość wbudowana za brakujący plik, lista `Defaulted`.
- `src/MediaStation.Core/Config/Settings.cs`, `src/MediaStation.Core/Cli/ExitCode.cs` — komentarze.
- `src/MediaStation.Core/Input/InputPolicy.cs` — mapa klawiszy z `BaseInputMap.Effective`.
- `src/MediaStation.Core/Orchestrator/Orchestrator.cs`, `Orchestrator.Startup.cs` — ekran błędu w snapshotach, start bez sond.
- `src/MediaStation.Core/Cli/ConfigCheck.cs`, `src/MediaStation.App/Config/CheckConfigMode.cs` — `warning:` i brak folderu.
- `src/MediaStation.App/Config/ConfigLoader.cs` — parametr `calibration`, wpis `configFileDefaulted`.
- `src/MediaStation.App/CompositionRoot.cs`, `src/MediaStation.App/Hosts/HostSelection.cs` — przy błędzie configu bieg idzie dalej, bez aktualizacji.
- `tests/MediaStation.Core.Tests/` — nowe `BuiltInConfigTests`, `ConfigLoaderDefaultsTests`, `EffectiveInputMapTests`, `OrchestratorConfigErrorTests`, `ConfigErrorStartTests`; poprawione testy starej reguły; `tests/fixtures/input-before-1.4/effective-map.json`.
- `web/shell/src/ConfigErrorScreen.test.tsx` — żadna Action nie daje Intent.
- `docs/release.md` — kody i opis `--check-config`, zdanie w regule P7.
- `architecture-mediastation.md`, `.memlog.md` — znaczniki zbudowanych punktów AD-8, AD-11, AD-24, AD-28.

**Commity.** `77b045cb` (zapis mapy sprzed zmiany), `baf00dad` (zmiana), `49bc25a4` (test), `64f715df` (triage), `f5104cc3` (poprawki), `04f45b04` (log poprawek).

**Przegląd** (`thorough`, cztery soczewki, 22 uwagi: medium 4, low 18).
- Poprawki (wpisy): medium 1, low 3. Słaby test okablowania ekranu błędu (medium); zdanie o liniach `warning:` w `--check-config`, zdanie w regule P7, test Shella bez DOM (low).
- Odroczone: 1 — lista odrzuconych wersji po usunięciu pliku (`DW-NEW-1.4-1`, medium).
- Odrzucone: BH-4 („Eliza” przy ręcznym pliku: wiersz tabeli startu AD-24); BH-5, IA-4 (klawisza bazowego nie da się wyłączyć: E01-REQ-15); BH-6, IA-3 (klawiatura ekranowa na ekranie błędu: AD-8, zamyka ją Wstecz); BH-7, IA-1, IA-2 (bez sygnatury pilota i HID: AD-24, nauczone przyciski poza biletem); BH-8 (kalibracja wymaga plików: intencja wyłącza zmianę); BH-10 (cofnięcie wersji: rollback wraca do wersji z tym samym configiem); BH-13 (`--smoke`: pokrywają testy loadera i trybu); IA-5 (kafelki bez ikon: wiersz macierzy).
- Ponowny przegląd: nie (`followup_review_recommended: false`).

**Weryfikacja** (logi w `%TEMP%\mediastation-briefs\`).

| Komenda | Kod | Commit | Wynik |
| --- | --- | --- | --- |
| `dotnet build MediaStation.slnx` | 0 | `f5104cc3` | 0 błędów, 11 ostrzeżeń spoza biletu |
| `dotnet test MediaStation.slnx --filter "Category!=Desktop"` | 2 | `77b045cb` + zmiany | `1.4-dev-test-1.log`: czerwony `InputPolicyTests.Unknown_vk_is_not_swallowed_and_gives_no_action` (brał F2); poprawiony w `49bc25a4` |
| `dotnet test MediaStation.slnx --filter "Category!=Desktop"` | 0 | `baf00dad` + poprawka testu | `1.4-dev-test-2.log`: 6571/6571 |
| `dotnet test MediaStation.slnx --filter "Category!=Desktop"` | 0 | `f5104cc3` | `1.4-dev-test-3.log`: 6571/6571 |
| `npm ci` (w `web/`) | 0 | `49bc25a4` | lockfile bez zmian |
| `npm run contracts`, `npm run typecheck`, `npm test`, `npm run build:shell`, `npm run test:edge` | 0 | `f5104cc3` | 2482/2482 i 135/135 |
| `git diff --exit-code v0.3.0 -- tools/samples/config` | 0 | `04f45b04` | przykładowy config bez zmian |
| `git log --format=%H -- tests/fixtures/input-before-1.4` | 0 | `04f45b04` | tylko `77b045cb`, przed pierwszym commitem `src` |
| `pwsh -NoProfile -File tools/run-gates.ps1 -Ref 1.4` | 0 | `04f45b04` | `GATE PASS` (`1.4-dev-gate-1.log`), 1994 s kroków, `CHECKS runs=14 failed=0`, `MAP gap=0` |

**Żywe punkty.** Start z pustym `config\`, ekran błędu z klawiatury oraz fizyczny pilot i pad: `not-applicable`, powód `live checks off`. Pilot i pad: best-effort w akceptacji epiki na UM760.

**Ryzyka.** `DW-NEW-1.4-1`. Zachowanie `CompositionRoot` przy błędzie configu pilnuje test tekstu źródła, nie bieg aplikacji. `master` ma nowsze decyzje AD-24 i AD-27, których gałąź nie ma; scala Lead.
