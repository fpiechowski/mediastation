---
title: '`--calibrate-input` zapisuje wybrany przycisk Klawiatura do input.json'
type: feature
ticket: 4
created: '2026-12-01'
status: ready-for-dev
baseline_revision: 'eaa283c1aa676474b0bfdcc5b8d6a831b62efbcb'
route: full
route_source: pinned
risk: medium
review: ''
review_source: ''
lenses_ran: []
review_loop_iteration: 0
followup_review_recommended: false
context: []
warnings: []
deferred: []
---

<intent-contract>

## Intent

**Problem:** Tryb `--calibrate-input` tylko loguje surowe kody przez 60 s. Czysta funkcja `KeyboardButtonMapping.Apply` (3.17) nie jest podpięta, więc przycisk Klawiatura (np. `0x000C:0x00CF`) wpisuje się do `input.json` ręcznie. Dodatkowo raport HID `usage == 0` robi globalny reset (`ReleaseAll`) i czyści deduplikację przycisku z VK, który pilot nadal trzyma (reszta DW-24).

**Approach:** Nowa flaga `--calibrate-input --pick-keyboard`. `InputCalibration` w tym trybie kończy się na pierwszym domkniętym naciśnięciu pilota, które ma usage HID Consumer. Core (`KeyboardPick`) robi z niego zapis przez `Apply` i port pliku `input.json`; App daje adapter pliku (atomowy zapis z kopią `.bak`) i wykonuje kod wyjścia. `usage == 0` zwalnia tylko usages i VK sparowane z nimi.

## Boundaries & Constraints

**Always:**
- `--calibrate-input` bez flagi działa jak dziś: 60 s logowania `rawInput`, bez zapisu, kod z `StartDecision.CalibrationExit`.
- Decyzje w Core (AD-1, AD-3), I/O tylko w App. Czas tylko przez `TimeProvider` (AD-14).
- Zapis tylko przez `KeyboardButtonMapping.Apply`: poprzedni przycisk Klawiatura w tej sekcji znika, wynik przechodzi walidację configu.
- Zapis atomowy: `<input.json>.tmp`, potem `File.Replace` z kopią `<input.json>.bak` (poprzednia wersja obok). Odmowa `Apply` albo błąd I/O nie zmienia `input.json`.
- Komunikat dla osoby przy pilocie to tylko wpisy logu (decyzja z Notes, 2026-12-01 (auto)): jeden na start, jeden na zapis, jeden na porażkę.
- Nowe kody wyjścia w `ExitCode` z testem; wartości `17` i `18`, nigdy `1` ani `4`.
- Testy .NET: `dotnet test --filter "Category!=Desktop"`, nigdy testy `Category=Desktop`.

**Never:**
- Nie zmieniać normalnej pracy InputHub ani `InputPolicy`; nie logować surowych kodów poza trybem kalibracji (AD-13).
- Nie dodawać trybu z jednoczesnym hookiem LL i rejestracją Raw Input klawiatury w jednym procesie (AD-8).
- Bez okna i bez dźwięku w trybie kalibracji; bez zapisu innych akcji niż Klawiatura.
- Nie zmieniać `KeyboardButtonMapping.Apply` ani `SupervisorBackoff.ShouldRestart`.
- Nie uruchamiać aplikacji, Edge ani `tools/check-*` (live checks off); bez prawdziwego pilota.

## I/O & Edge-Case Matrix

| Scenario | Input / State | Expected Output / Behavior | Error Handling |
|----------|--------------|---------------------------|----------------|
| Flaga | `--calibrate-input --pick-keyboard` | `CliMode.CalibrateInput { PickKeyboard: true }`, `StartDecision.CalibrateInput { PickKeyboard: true }` | brak |
| Bez flagi | `--calibrate-input` | `PickKeyboard: false`, przebieg jak dziś | brak |
| Zła kombinacja | `--pick-keyboard`; `--pick-keyboard --calibrate-input`; `--calibrate-input --pick-keyboard x`; `--calibrate-input --pick-keyboard --pick-keyboard`; `--calibrate-input x` | `CliParseResult.Invalid` → `ExitCode.InvalidArguments` | powód w `invalidArguments` |
| Przycisk z VK | tryb pick, HID usage `0x00B0` i `WM_INPUT` VK `0xB3` w oknie scalania | po domknięciu wpisu `Picked.HasVk`, `Completed`; `keys` ma `"0xB3": "keyboard"`; wpis `calibrationPickSaved {signature, section: keys, key: 0xB3}`; kod `Ok` | brak |
| Przycisk bez VK | tryb pick, tylko HID usage `0x00CF` | `hid` ma `"0x000C:0x00CF": "keyboard"`; `calibrationPickSaved {…, section: hid, key: 0x000C:0x00CF}`; kod `Ok` | brak |
| Poprzednia Klawiatura | `hid` ma już `"0x000C:0x00E9": "keyboard"` | stary klucz znika, nowy jest | brak |
| Naciśnięcie bez usage | tryb pick, tylko `WM_INPUT` VK pilota (OK, strzałki) | wpis `rawInput`, tryb czeka dalej | brak |
| Brak naciśnięcia | tryb pick, 60 s bez usage albo fizyczny Esc | `Picked == null`; plik bez zmian; kod `CalibrationNoPress` (17) | `calibrationPickFailed {reason}` (Warn) |
| Odmowa `Apply` | brak urządzenia `remote` o sygnaturze, konflikt klucza, wynik niezgodny ze schematem | plik bez zmian (bez `.tmp`, bez `.bak`); kod `CalibrationSaveFailed` (18) | `calibrationPickFailed {reason: <błąd Apply>}` (Error) |
| Błąd I/O | odczyt albo zapis pliku rzuca `IOException`/`UnauthorizedAccessException` | kod `CalibrationSaveFailed` (18) | `calibrationPickFailed {reason}` (Error) |
| Dedupe (DW-24) | pilot trzyma VK `0x27` (bez usage); przycisk usage `0x00CF` wciśnięty i puszczony (raport `usage 0`); powtórka `WM_INPUT` down `0x27` | brak drugiego wpisu dla `0x27` | brak |

</intent-contract>

## Code Map

- `src/MediaStation.Core/Cli/CliArgs.cs` -- `CliMode.CalibrateInput` (rekord bez pól, `LogName` `calibrateInput`) i `Parse` (gałąź `args[0] == CalibrateInputFlag`, l. 112–117). Dodać `PickKeyboardFlag = "--pick-keyboard"` i pole `bool PickKeyboard = false` (domyślna wartość: `new CliMode.CalibrateInput()` w testach się kompiluje). `LogName` bez zmian.
- `src/MediaStation.Core/Cli/StartDecision.cs` -- `StartDecision.CalibrateInput` (l. 25) i ramię `CliMode.CalibrateInput => new CalibrateInput()` (l. 107). `CalibrationExit` zostaje dla trybu bez flagi.
- `src/MediaStation.Core/Cli/ExitCode.cs` -- słownik kodów; ostatni `ApplyVersionFailed = 16`. Remarks mówią, że `1` i `4` są wolne na zawsze.
- `src/MediaStation.Core/Input/InputCalibration.cs` -- `Flush` (l. 352) daje każdy domknięty wpis do sinka; `Complete` (l. 535) zgłasza `Completed` raz; `ReleaseAll` (l. 525) to globalny reset przy `usage == 0` (l. 197–201); `Release` (l. 464) już zwalnia per VK→usage przez `_usageByVk`. Konstruktor `(InputConfig, TimeProvider, IRawInputSink)`.
- `src/MediaStation.Core/Input/KeyboardButtonMapping.cs` -- `Apply(string inputJson, RawInputEntry entry)` → `KeyboardMappingResult(Text, Error)`; tylko do użycia, bez zmian. Sekcja i klucz: `HasVk` → `keys`/`0x{vk:X2}`, inaczej `hid`/`0x{page:X4}:0x{usage:X4}`.
- `src/MediaStation.Core/Input/LogRawInputSink.cs` -- `Src = "input"`: źródło nowych wpisów logu.
- `src/MediaStation.Core/Ports/Ports.cs` -- `IRawInputSink` (l. 210); tu nowy port pliku.
- `src/MediaStation.Core/Logging/ILog.cs` -- rozszerzenia `Info`/`Warn`/`Error(src, msg, …)`.
- `src/MediaStation.App/CompositionRoot.cs` -- `Start` (l. 147–154) i `StartCalibration` (l. 226–279): config przez `LoadConfig`, hub, `completed.Wait(DurationSeconds + 10)`. `ConfigDir` (l. 63) i `ConfigPreflight.InputFile` dają ścieżkę `input.json`.
- `src/MediaStation.App/Supervise/AtomicFile.cs` -- wzorzec `.tmp` + przeniesienie (UTF-8 bez BOM); nie zmieniać, bo `ApplyVersionRequestWatcher` zależy od jego sufiksu.
- `tests/MediaStation.Core.Tests/InputCalibrationTests.cs` -- `Create()`, `Config()` (remote `VID_1915&PID_1025`, `keys {"0x0D": ok}`), `DonglePath`, `RecordingRawSink`; wzorce testów dedupe (l. 219–345).
- `tests/MediaStation.Core.Tests/KeyboardButtonMappingTests.cs` -- przykładowe teksty `input.json` do testów `KeyboardPick`.
- `tests/MediaStation.Core.Tests/CliArgsTests.cs`, `StartDecisionTests.cs` (teoria l. 308–316), `ExitCodeTests.cs` (lista przypięta), `SupervisorBackoffTests.cs` (`Every_exit_code_has_a_restart_decision`, l. 102–113), `RecordingLog.cs`.
- `tests/MediaStation.App.Tests/MediaStation.App.Tests.csproj` -- linkuje pliki App przez `<Compile Include=… Link=…>` (np. l. 84–90); nowy adapter dołączyć tak samo.

## Tasks & Acceptance

**Execution:** (kolejność pracy: najpierw krok czerwony z Design Notes, potem zadania w tej kolejności)
- [ ] `src/MediaStation.Core/Cli/ExitCode.cs` -- dodać `CalibrationNoPress = 17` (tryb pick bez naciśnięcia HID Consumer do końca trybu, także po Esc) i `CalibrationSaveFailed = 18` (odmowa `Apply` albo błąd I/O; `input.json` bez zmian), z dokumentacją po angielsku -- kryteria 3 i 4.
- [ ] `src/MediaStation.Core/Cli/CliArgs.cs` -- `PickKeyboardFlag`; `CalibrateInput(bool PickKeyboard = false)`; w `Parse`: 1 argument → bez flagi, 2 z `args[1] == PickKeyboardFlag` → z flagą, więcej po fladze → `ExtraArgumentReason(args, 2)`, inny drugi argument → `ExtraArgumentReason(args, 1)`; samo `--pick-keyboard` zostaje `nieznany argument`. Zaktualizować XML doc klasy -- kryterium 1.
- [ ] `src/MediaStation.Core/Cli/StartDecision.cs` -- `CalibrateInput(bool PickKeyboard = false)`; ramię `CliMode.CalibrateInput calibrate => new CalibrateInput(calibrate.PickKeyboard)` -- kryterium 1.
- [ ] `src/MediaStation.Core/Ports/Ports.cs` -- port `IInputConfigFile { string ReadText(); void ReplaceText(string text); }`; kontrakt: `ReplaceText` jest atomowy i zostawia poprzednią wersję jako kopię; oba mogą rzucić `IOException`/`UnauthorizedAccessException` -- szew dla testu z fałszywym zapisem.
- [ ] `src/MediaStation.Core/Input/InputCalibration.cs` -- (a) opcjonalny parametr konstruktora `bool pickKeyboard = false` i właściwość `RawInputEntry? Picked`; w `Flush`, po `_sink.Deliver`, w trybie pick: pierwszy wpis z `Usage is not null` → `Picked = entry`, `Complete()`. Wpis bez usage nie kończy trybu. (b) `usage == 0`: zamiast `ReleaseAll` zwolnić `_heldUsages` i dla każdej pary z `_usageByVk` jej VK z `_heldVks`, `_heldRemoteVks`, `_heldRawVks`, potem wyczyścić `_usageByVk`; VK bez pary zostają trzymane do własnego key-up. Zaktualizować XML doc -- kryteria 2 i 6.
- [ ] `src/MediaStation.Core/Input/KeyboardPick.cs` (nowy) -- statyczna klasa: `LogStart(ILog log)` → `calibrationPickStart {waitSeconds: InputCalibration.DurationSeconds}` (Info, src `input`); `Finish(RawInputEntry? picked, IInputConfigFile file, ILog log)` → `ExitCode`: `null` → `CalibrationNoPress` + `calibrationPickFailed {reason}` (Warn); inaczej `ReadText` → `Apply` → przy `Error` `CalibrationSaveFailed` + `calibrationPickFailed {reason: Error}` (Error) bez `ReplaceText`; przy `Text` `ReplaceText` → `calibrationPickSaved {signature, section, key}` (Info) i `Ok`. Wyjątek I/O z odczytu albo zapisu → `CalibrationSaveFailed` + `calibrationPickFailed {reason}`. Sekcję i klucz liczyć tą samą regułą co `Apply` -- kryteria 2, 3, 4, 5.
- [ ] `src/MediaStation.App/Calibration/InputConfigFile.cs` (nowy) -- adapter `IInputConfigFile` dla ścieżki: `ReadText` = `File.ReadAllText`; `ReplaceText` = zapis do `<path>.tmp` (UTF-8 bez BOM), potem `File.Replace(tmp, path, path + ".bak")`; po wyjątku usunąć `.tmp` i rzucić dalej -- kryterium 3.
- [ ] `src/MediaStation.App/CompositionRoot.cs` -- `Start`: `decision is StartDecision.CalibrateInput calibrate` → `StartCalibration(app, log, time, calibrate.PickKeyboard)`. `StartCalibration`: `new InputCalibration(config.Input, time, rawSink, pickKeyboard)`; w trybie pick `KeyboardPick.LogStart(log)` przed `hub.Start()`; po `completed` w trybie pick `KeyboardPick.Finish(calibration.Picked, new InputConfigFile(Path.Combine(ConfigDir, ConfigPreflight.InputFile)), log)`, inaczej `CalibrationExit` jak dziś. Ścieżki `InputHubFailed` bez zmian -- kryteria 2–5.
- [ ] `tests/MediaStation.Core.Tests/CliArgsTests.cs`, `StartDecisionTests.cs` -- flaga daje `PickKeyboard: true`, bez flagi `false`, każda zła kombinacja z macierzy daje `Invalid`/`InvalidArguments`; teorię l. 308–316 uzupełnić o `--calibrate-input --pick-keyboard` -- kryteria 1 i 7.
- [ ] `tests/MediaStation.Core.Tests/ExitCodeTests.cs`, `SupervisorBackoffTests.cs` -- przypięte `("CalibrationNoPress", 17)`, `("CalibrationSaveFailed", 18)`; oba kody na liście `failures` (tryb kalibracji nigdy nie biegnie pod supervisorem, a `ShouldRestart` zostaje bez zmian) -- decyzja z Notes.
- [ ] `tests/MediaStation.Core.Tests/InputCalibrationTests.cs` -- pick z VK, pick bez VK, naciśnięcie bez usage nie kończy, brak naciśnięcia → `Picked == null` po 60 s, Esc → `Picked == null`, tryb bez flagi nie kończy się na naciśnięciu; test dedupe z ostatniego wiersza macierzy (`Hid_release_keeps_a_held_unpaired_vk_deduplicated`) z komunikatem asercji -- kryteria 2, 4, 6, 7.
- [ ] `tests/MediaStation.Core.Tests/KeyboardPickTests.cs` (nowy) -- fałszywy `IInputConfigFile` (tekst w pamięci, licznik `ReplaceText`, opcjonalny wyjątek) i `RecordingLog`: wszystkie wiersze macierzy od „Przycisk z VK” do „Błąd I/O”, liczba i treść wpisów logu (kryterium 5); test end-to-end: `InputCalibration` w trybie pick + `RecordingRawSink` + `FakeTimeProvider`, wstrzyknięty `HidConsumerReport` `0x000C:0x00CF` → `Finish` → tekst fałszywego pliku ma `"0x000C:0x00CF": "keyboard"` w `hid`, kod `Ok` -- kryteria 2–5, 7.
- [ ] `tests/MediaStation.App.Tests/InputConfigFileTests.cs` (nowy) + csproj -- katalog tymczasowy: `ReplaceText` daje nowy tekst w `input.json`, stary w `input.json.bak`, brak `.tmp`; brak pliku docelowego → wyjątek, brak `.tmp`; end-to-end na prawdziwym pliku: `KeyboardPick.Finish` z wpisem bez VK i `InputConfigFile` → `input.json` ma `"0x000C:0x00CF": "keyboard"` w `hid`, `.bak` ma stary tekst; odmowa `Apply` → `input.json` bajt w bajt bez zmian, brak `.bak` i `.tmp`. Bez traitu `Desktop` (tylko pliki) -- kryterium 3.

**Acceptance Criteria:**
- Given argumenty `--calibrate-input --pick-keyboard`, when `StartDecision.Decide` je czyta, then wynik to `CalibrateInput { PickKeyboard: true }`; given każda zła kombinacja z macierzy, then wynik to `Exit` z `ExitCode.InvalidArguments`.
- Given `input.json` na dysku z urządzeniem `remote` i tryb pick z wstrzykniętym raportem HID Consumer bez VK, when tryb się kończy i biegnie zapis, then plik na dysku ma `"0x000C:0x00CF": "keyboard"` w `hid`, `input.json.bak` ma poprzedni tekst, nie ma `.tmp`, a kod to `0`.
- Given tryb pick, when startuje, zapisuje albo kończy się porażką, then log ma dokładnie jeden wpis na zdarzenie (`calibrationPickStart`, `calibrationPickSaved`, `calibrationPickFailed`) z polami z macierzy, a kod porażki to `17` albo `18`.
- Given gałąź po zmianie, when biegnie `dotnet test --filter "Category!=Desktop"` raz, then wszystkie testy przechodzą, a w planie jest ścieżka logu i liczba testów.
- Given baza `eaa283c` z minimalnymi stubami typów (krok czerwony niżej), when biegną nowe testy dedupe i zapisu, then padają asercją z komunikatem (nie błędem kompilacji), a plan ma ich nazwy i komunikaty.
- Given `dotnet build -c Release` w katalogu repo, when biegnie, then exit 0 bez nowych ostrzeżeń.
- Given prawdziwy pilot G20S Pro, when `--calibrate-input --pick-keyboard` i przycisk asystenta, then `input.json` ma `"hid": { "0x000C:0x00CF": "keyboard" }`, a następny start daje `action {kind: keyboard, source: remote}` -- `not-applicable` (live checks off, brak sprzętu na ALDER); krok idzie do odbioru na UM760 jako best-effort.

## Implementation Notes

## Plan Change Log

## Review Triage Log

## Design Notes

- Decyzja 2026-12-01 (auto): tryb pick kończy się na pierwszym **domkniętym** wpisie (`Flush`), nie na pierwszym raporcie. Dopiero po oknie `MergeWindowMs` wpis ma VK z `WM_INPUT` albo hooka, a od VK zależy sekcja (`keys` albo `hid`).
- Decyzja 2026-12-01 (auto): wybór liczy tylko wpis z usage HID Consumer. OK i strzałki pilota przychodzą jako VK bez usage, więc nie są kryterium (architektura, AD-8, decyzja 2026-10-25 wariant (a)); ich wpis zostaje w logu, a tryb czeka dalej.
- Decyzja 2026-12-01 (auto): Esc w trybie pick to „brak naciśnięcia” (`CalibrationNoPress`, ten sam wpis porażki). `InputCalibration` nie mówi, dlaczego się skończyła, a dla osoby przy pilocie wynik jest ten sam: plik bez zmian.
- Decyzja 2026-12-01 (auto): kopia poprzedniej wersji to `input.json.bak` obok pliku, nadpisywana przy każdym zapisie (`File.Replace` robi podmianę i kopię w jednym wywołaniu NTFS). `AtomicFile` zostaje bez zmian, bo nie robi kopii, a jego sufiks `.tmp` czyta watcher wersji.
- Decyzja 2026-12-01 (auto): kryterium 6. DW-24 ma `status: done` (sweep `b2a60e8`): `Release` zwalnia już per VK→usage, a test `Releasing_one_of_two_held_remote_buttons_keeps_the_other_deduplicated` to pokrywa. Zostaje jeden globalny reset: `usage == 0` → `ReleaseAll` czyści też VK przycisku bez usage, który pilot nadal trzyma. Tę ścieżkę naprawia ten bilet; VK sparowane z usage nadal się zwalniają przy `usage == 0`, więc zgubiony key-up przycisku Consumer dalej nie blokuje jego kolejnego naciśnięcia.
- Decyzja 2026-12-01 (auto): nowe kody na liście `failures` w teście supervisora, bo `ShouldRestart` nie zna ich jako zamierzonych, a tryb kalibracji nigdy nie biegnie pod supervisorem.
- Krok czerwony (kryterium 7): test dedupe biegnie przez istniejący interfejs i pada na bazie asercją liczby wpisów. Testy zapisu potrzebują nowych typów: najpierw minimalne stuby (`ExitCode` 17/18, `IInputConfigFile`, parametr `pickKeyboard` i `Picked => null`, `KeyboardPick.LogStart` pusty, `Finish` zwraca `Ok` bez zapisu, `CliMode`/`StartDecision` z polem `PickKeyboard` bez obsługi w `Parse`), potem jeden przebieg filtrowany samych nowych testów (`--filter "Category!=Desktop&(FullyQualifiedName~KeyboardPickTests|FullyQualifiedName~InputCalibrationTests|FullyQualifiedName~CliArgsTests)"`); nazwy czerwonych testów i komunikaty asercji idą do Implementation Notes.

## Verification

Maszyna planu: ALDER (`COMPUTERNAME` ALDER, płyta `B760 Pro RS/D4`). Dev zapisuje maszynę, na której biegnie, tak samo.

**Commands:**
- `dotnet build MediaStation.slnx -c Release` -- expected: exit 0.
- `dotnet test MediaStation.slnx --filter "Category!=Desktop"` raz, pełne wyjście do pliku logu, który daje brief etapu dev -- expected: exit 0; plan zapisuje ścieżkę logu, liczby testów i nazwę każdego czerwonego testu.
- Przebieg czerwony z Design Notes, raz, na stubach -- expected: nowe testy dedupe i zapisu padają asercją z komunikatem; plan zapisuje nazwy i komunikaty.
- Symulator: `KeyboardPickTests` (end-to-end) i testy pick w `InputCalibrationTests` wstrzykują `HidConsumerReport` z VK i bez VK do `InputCalibration`, bez prawdziwego pilota -- expected: zielone w przebiegu pełnym.

Każde polecenie: w planie polecenie jak uruchomione, kod wyjścia i SHA commita.

**Live (not-applicable: live checks off):**
- Prawdziwy pilot G20S Pro na donglu: `MediaStation.exe --calibrate-input --pick-keyboard`, przycisk asystenta → `input.json` ma `"hid": { "0x000C:0x00CF": "keyboard" }`, a log ma `calibrationPickSaved`; następny start aplikacji daje `action {kind: keyboard, source: remote}`. `not-applicable`, powód `live checks off` i brak sprzętu na ALDER; best-effort w odbiorze na UM760.

## Auto Run Result

Status: ready-for-dev. Etap plan (bmad-build-auto, route `full`, pinned) zatrzymany po planowaniu na polecenie `Halt after planning.` Ran on ALDER (B760 Pro RS/D4), 2026-12-01. Bez kodu i bez przebiegu testów w tym etapie. Bilet 8 (`story-calibrate-input-dedupe-usages`) ma `status: dropped`; kryterium 6 buduje ten plan.
