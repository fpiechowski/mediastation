---
title: '`--calibrate-input` zapisuje wybrany przycisk Klawiatura do input.json'
type: feature
ticket: 4
created: '2026-12-01'
status: built
baseline_revision: 'eaa283c1aa676474b0bfdcc5b8d6a831b62efbcb'
route: full
route_source: pinned
risk: medium
review: thorough
review_source: pinned
lenses_ran: [blind-hunter, edge-case-hunter, verification-gap, intent-alignment]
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
- [x] `src/MediaStation.Core/Cli/ExitCode.cs` -- dodać `CalibrationNoPress = 17` (tryb pick bez naciśnięcia HID Consumer do końca trybu, także po Esc) i `CalibrationSaveFailed = 18` (odmowa `Apply` albo błąd I/O; `input.json` bez zmian), z dokumentacją po angielsku -- kryteria 3 i 4.
- [x] `src/MediaStation.Core/Cli/CliArgs.cs` -- `PickKeyboardFlag`; `CalibrateInput(bool PickKeyboard = false)`; w `Parse`: 1 argument → bez flagi, 2 z `args[1] == PickKeyboardFlag` → z flagą, więcej po fladze → `ExtraArgumentReason(args, 2)`, inny drugi argument → `ExtraArgumentReason(args, 1)`; samo `--pick-keyboard` zostaje `nieznany argument`. Zaktualizować XML doc klasy -- kryterium 1.
- [x] `src/MediaStation.Core/Cli/StartDecision.cs` -- `CalibrateInput(bool PickKeyboard = false)`; ramię `CliMode.CalibrateInput calibrate => new CalibrateInput(calibrate.PickKeyboard)` -- kryterium 1.
- [x] `src/MediaStation.Core/Ports/Ports.cs` -- port `IInputConfigFile { string ReadText(); void ReplaceText(string text); }`; kontrakt: `ReplaceText` jest atomowy i zostawia poprzednią wersję jako kopię; oba mogą rzucić `IOException`/`UnauthorizedAccessException` -- szew dla testu z fałszywym zapisem.
- [x] `src/MediaStation.Core/Input/InputCalibration.cs` -- (a) opcjonalny parametr konstruktora `bool pickKeyboard = false` i właściwość `RawInputEntry? Picked`; w `Flush`, po `_sink.Deliver`, w trybie pick: pierwszy wpis z `Usage is not null` → `Picked = entry`, `Complete()`. Wpis bez usage nie kończy trybu. (b) `usage == 0`: zamiast `ReleaseAll` zwolnić `_heldUsages` i dla każdej pary z `_usageByVk` jej VK z `_heldVks`, `_heldRemoteVks`, `_heldRawVks`, potem wyczyścić `_usageByVk`; VK bez pary zostają trzymane do własnego key-up. Zaktualizować XML doc -- kryteria 2 i 6.
- [x] `src/MediaStation.Core/Input/KeyboardPick.cs` (nowy) -- statyczna klasa: `LogStart(ILog log)` → `calibrationPickStart {waitSeconds: InputCalibration.DurationSeconds}` (Info, src `input`); `Finish(RawInputEntry? picked, IInputConfigFile file, ILog log)` → `ExitCode`: `null` → `CalibrationNoPress` + `calibrationPickFailed {reason}` (Warn); inaczej `ReadText` → `Apply` → przy `Error` `CalibrationSaveFailed` + `calibrationPickFailed {reason: Error}` (Error) bez `ReplaceText`; przy `Text` `ReplaceText` → `calibrationPickSaved {signature, section, key}` (Info) i `Ok`. Wyjątek I/O z odczytu albo zapisu → `CalibrationSaveFailed` + `calibrationPickFailed {reason}`. Sekcję i klucz liczyć tą samą regułą co `Apply` -- kryteria 2, 3, 4, 5.
- [x] `src/MediaStation.App/Calibration/InputConfigFile.cs` (nowy) -- adapter `IInputConfigFile` dla ścieżki: `ReadText` = `File.ReadAllText`; `ReplaceText` = zapis do `<path>.tmp` (UTF-8 bez BOM), potem `File.Replace(tmp, path, path + ".bak")`; po wyjątku usunąć `.tmp` i rzucić dalej -- kryterium 3.
- [x] `src/MediaStation.App/CompositionRoot.cs` -- `Start`: `decision is StartDecision.CalibrateInput calibrate` → `StartCalibration(app, log, time, calibrate.PickKeyboard)`. `StartCalibration`: `new InputCalibration(config.Input, time, rawSink, pickKeyboard)`; w trybie pick `KeyboardPick.LogStart(log)` przed `hub.Start()`; po `completed` w trybie pick `KeyboardPick.Finish(calibration.Picked, new InputConfigFile(Path.Combine(ConfigDir, ConfigPreflight.InputFile)), log)`, inaczej `CalibrationExit` jak dziś. Ścieżki `InputHubFailed` bez zmian -- kryteria 2–5.
- [x] `tests/MediaStation.Core.Tests/CliArgsTests.cs`, `StartDecisionTests.cs` -- flaga daje `PickKeyboard: true`, bez flagi `false`, każda zła kombinacja z macierzy daje `Invalid`/`InvalidArguments`; teorię l. 308–316 uzupełnić o `--calibrate-input --pick-keyboard` -- kryteria 1 i 7.
- [x] `tests/MediaStation.Core.Tests/ExitCodeTests.cs`, `SupervisorBackoffTests.cs` -- przypięte `("CalibrationNoPress", 17)`, `("CalibrationSaveFailed", 18)`; oba kody na liście `failures` (tryb kalibracji nigdy nie biegnie pod supervisorem, a `ShouldRestart` zostaje bez zmian) -- decyzja z Notes.
- [x] `tests/MediaStation.Core.Tests/InputCalibrationTests.cs` -- pick z VK, pick bez VK, naciśnięcie bez usage nie kończy, brak naciśnięcia → `Picked == null` po 60 s, Esc → `Picked == null`, tryb bez flagi nie kończy się na naciśnięciu; test dedupe z ostatniego wiersza macierzy (`Hid_release_keeps_a_held_unpaired_vk_deduplicated`) z komunikatem asercji -- kryteria 2, 4, 6, 7.
- [x] `tests/MediaStation.Core.Tests/KeyboardPickTests.cs` (nowy) -- fałszywy `IInputConfigFile` (tekst w pamięci, licznik `ReplaceText`, opcjonalny wyjątek) i `RecordingLog`: wszystkie wiersze macierzy od „Przycisk z VK” do „Błąd I/O”, liczba i treść wpisów logu (kryterium 5); test end-to-end: `InputCalibration` w trybie pick + `RecordingRawSink` + `FakeTimeProvider`, wstrzyknięty `HidConsumerReport` `0x000C:0x00CF` → `Finish` → tekst fałszywego pliku ma `"0x000C:0x00CF": "keyboard"` w `hid`, kod `Ok` -- kryteria 2–5, 7.
- [x] `tests/MediaStation.App.Tests/InputConfigFileTests.cs` (nowy) + csproj -- katalog tymczasowy: `ReplaceText` daje nowy tekst w `input.json`, stary w `input.json.bak`, brak `.tmp`; brak pliku docelowego → wyjątek, brak `.tmp`; end-to-end na prawdziwym pliku: `KeyboardPick.Finish` z wpisem bez VK i `InputConfigFile` → `input.json` ma `"0x000C:0x00CF": "keyboard"` w `hid`, `.bak` ma stary tekst; odmowa `Apply` → `input.json` bajt w bajt bez zmian, brak `.bak` i `.tmp`. Bez traitu `Desktop` (tylko pliki) -- kryterium 3.

**Acceptance Criteria:**
- Given argumenty `--calibrate-input --pick-keyboard`, when `StartDecision.Decide` je czyta, then wynik to `CalibrateInput { PickKeyboard: true }`; given każda zła kombinacja z macierzy, then wynik to `Exit` z `ExitCode.InvalidArguments`.
- Given `input.json` na dysku z urządzeniem `remote` i tryb pick z wstrzykniętym raportem HID Consumer bez VK, when tryb się kończy i biegnie zapis, then plik na dysku ma `"0x000C:0x00CF": "keyboard"` w `hid`, `input.json.bak` ma poprzedni tekst, nie ma `.tmp`, a kod to `0`.
- Given tryb pick, when startuje, zapisuje albo kończy się porażką, then log ma dokładnie jeden wpis na zdarzenie (`calibrationPickStart`, `calibrationPickSaved`, `calibrationPickFailed`) z polami z macierzy, a kod porażki to `17` albo `18`.
- Given gałąź po zmianie, when biegnie `dotnet test --filter "Category!=Desktop"` raz, then wszystkie testy przechodzą, a w planie jest ścieżka logu i liczba testów.
- Given baza `eaa283c` z minimalnymi stubami typów (krok czerwony niżej), when biegną nowe testy dedupe i zapisu, then padają asercją z komunikatem (nie błędem kompilacji), a plan ma ich nazwy i komunikaty.
- Given `dotnet build -c Release` w katalogu repo, when biegnie, then exit 0 bez nowych ostrzeżeń.
- Given prawdziwy pilot G20S Pro, when `--calibrate-input --pick-keyboard` i przycisk asystenta, then `input.json` ma `"hid": { "0x000C:0x00CF": "keyboard" }`, a następny start daje `action {kind: keyboard, source: remote}` -- `not-applicable` (live checks off, brak sprzętu na ALDER); krok idzie do odbioru na UM760 jako best-effort.

## Implementation Notes

Maszyna: ALDER (`COMPUTERNAME` ALDER, płyta `B760 Pro RS/D4`), 2026-12-01. Etap dev, `bmad-build-auto` route `full`, bez subagenta implementacji.

**Pliki:**
- `src/MediaStation.Core/Cli/ExitCode.cs` -- `CalibrationNoPress = 17`, `CalibrationSaveFailed = 18`.
- `src/MediaStation.Core/Cli/CliArgs.cs` -- `PickKeyboardFlag`, `CalibrateInput(bool PickKeyboard = false)`, gałąź `Parse`.
- `src/MediaStation.Core/Cli/StartDecision.cs` -- `CalibrateInput(bool PickKeyboard = false)` i ramię z polem.
- `src/MediaStation.Core/Ports/Ports.cs` -- port `IInputConfigFile`.
- `src/MediaStation.Core/Input/InputCalibration.cs` -- parametr `pickKeyboard`, `Picked`, koniec trybu w `Flush`, `ReleaseUsages` zamiast `ReleaseAll`.
- `src/MediaStation.Core/Input/KeyboardPick.cs` (nowy) -- `LogStart` i `Finish`.
- `src/MediaStation.App/Calibration/InputConfigFile.cs` (nowy) -- adapter: `<path>.tmp` + `File.Replace` z `<path>.bak`.
- `src/MediaStation.App/CompositionRoot.cs` -- flaga do `StartCalibration`, `LogStart` przed `hub.Start()`, `Finish` w trybie pick.
- Testy: `CliArgsTests`, `StartDecisionTests`, `ExitCodeTests`, `SupervisorBackoffTests`, `InputCalibrationTests`, `KeyboardPickTests` (nowy), `CompositionRootStartupOrderTests` (jeden test źródła), `InputConfigFileTests` (nowy, App) i linia w `MediaStation.App.Tests.csproj`.

**Decyzje (auto), 2026-12-01:**
- Powtórzona flaga (`--calibrate-input --pick-keyboard --pick-keyboard`) daje `nadmiarowy argument: --pick-keyboard` (`ExtraArgumentReason(args, 2)`, jak w zadaniu planu). Flaga nie jest trybem, więc komunikat „tryb podano więcej niż raz" byłby mylący.
- `KeyboardPick.Finish` zamienia każdy wyjątek odczytu, `Apply` i zapisu (poza `OutOfMemoryException`) na `CalibrationSaveFailed` z powodem w logu. Wyjątek spoza I/O nie trafia więc do ogólnego `catch` trybu jako błąd huba (kod 7).
- Nowe komentarze i nowy tekst powodu porażki są po angielsku (`AGENTS.md`, „Languages": kod i komentarze po angielsku od 2026-11-07). Istniejące polskie komentarze zostały bez zmian.
- Okablowanie `CompositionRoot` nie da się wykonać w teście, więc pilnuje go jeden test źródła (precedens DW-60 w `CompositionRootStartupOrderTests`). Parametr `pickKeyboard` jest opcjonalny, więc jego zgubienie przy refaktorze kompilowałoby się po cichu.
- `Merge` może zawołać `Flush(previous)`, który woła `Complete()`, a potem i tak tworzy nowy wpis `_pending`. Ten wpis nigdy nie jest domykany (`OnTimer` i obsługa zdarzeń wracają od razu po `Complete`), więc nic nie trafia do sinka. Komentarz w `Flush` opisuje to dokładnie.

**Krok czerwony (kryterium 7), 2026-12-01.** Stuby: `ExitCode` 17/18, `IInputConfigFile`, `pickKeyboard` z `Picked => null`, `KeyboardPick` pusty (`Finish` zwraca `Ok`), `CliMode`/`StartDecision` z polem bez obsługi w `Parse`. Polecenie: `dotnet test tests/MediaStation.Core.Tests/MediaStation.Core.Tests.csproj --filter 'Category!=Desktop&(FullyQualifiedName~KeyboardPickTests|FullyQualifiedName~InputCalibrationTests|FullyQualifiedName~CliArgsTests)'`. Wynik: exit 2, 124 testy, 21 czerwonych, 103 zielone. Log: `%TEMP%\mediastation-briefs\backlog-4-dev-red.log`. Baza: `5bed7a9` plus stuby (bez commita). Każdy test padł asercją, nie błędem kompilacji.
- `InputCalibrationTests.Hid_release_keeps_a_held_unpaired_vk_deduplicated` (dedupe, kryterium 6): `usage 0 must not release a held VK without a usage pair; expected 2 entries, got 3`.
- `InputCalibrationTests.Pick_with_vk_ends_on_the_first_hid_consumer_press_and_keeps_the_vk`: `Assert.NotNull() Failure: Value is null`.
- `InputCalibrationTests.Pick_without_vk_ends_on_a_hid_consumer_press_with_the_usage_only`: `Assert.NotNull() Failure: Value is null`.
- `InputCalibrationTests.Pick_ignores_a_press_without_a_usage_and_waits_for_a_hid_consumer_press`: `Assert.Equal() Failure: Values differ, Expected: 207, Actual: null`.
- `KeyboardPickTests` (14 testów): `Start_logs_one_entry_with_the_wait_time` (`Assert.Single() Failure: The collection was empty`); `Button_with_vk_is_saved_to_keys_and_logged_once` i `Button_without_vk_is_saved_to_hid_and_logged_once` (`Expected: 1, Actual: 0` zapisów); `Previous_keyboard_button_in_the_section_is_replaced` (`Assert.DoesNotContain() Failure: Sub-string found`); `Injected_hid_consumer_report_with_vk_ends_in_a_saved_keys_mapping` i `Injected_hid_consumer_report_without_vk_ends_in_a_saved_hid_mapping` (`Assert.Contains() Failure: Sub-string not found`); `No_press_leaves_the_file_alone_and_returns_the_no_press_code_with_a_warning` i `Calibration_without_a_press_ends_in_the_no_press_code` (`Expected: CalibrationNoPress, Actual: Ok`); `Missing_remote_device_is_refused_with_the_reason_and_the_file_is_not_written`, `Key_that_already_holds_another_action_is_refused_and_the_file_is_not_written`, `Result_that_fails_the_schema_is_refused_and_the_file_is_not_written`, `Unreadable_file_returns_the_save_failed_code` i `Failing_write_returns_the_save_failed_code_and_logs_no_saved_entry` (IOException i UnauthorizedAccessException) (`Expected: CalibrationSaveFailed, Actual: Ok`).
- `CliArgsTests`: `Calibrate_input_with_pick_keyboard_is_calibrate_mode_with_the_pick` (`Assert.IsType() Failure: Expected Parsed, Actual Invalid`); `Calibrate_input_with_pick_keyboard_and_an_extra_argument_is_invalid` (`Expected: "nadmiarowy argument: x", Actual: "nadmiarowy argument: --pick-keyboard"`); `Calibrate_input_with_a_repeated_pick_keyboard_is_invalid` (na stubach: oczekiwano `tryb podano więcej niż raz`; po review oczekiwanie to `nadmiarowy argument: --pick-keyboard`).

**Audyt macierzy I/O** (każdy wiersz ma test, który biegł i przeszedł w przebiegu 2):
- Flaga, Bez flagi, Zła kombinacja: `CliArgsTests` (`Calibrate_input_is_calibrate_mode`, `Calibrate_input_with_pick_keyboard_is_calibrate_mode_with_the_pick`, `Pick_keyboard_alone_is_an_unknown_argument`, `Pick_keyboard_before_calibrate_input_is_an_unknown_argument`, `Calibrate_input_with_pick_keyboard_and_an_extra_argument_is_invalid`, `Calibrate_input_with_a_repeated_pick_keyboard_is_invalid`, `Calibrate_input_with_another_argument_is_invalid`) i `StartDecisionTests` (`Free_instance_in_calibrate_mode_*`, `Wrong_pick_keyboard_combination_exits_with_invalid_arguments_before_the_mutex`).
- Przycisk z VK i bez VK: `InputCalibrationTests.Pick_with_vk_*`, `Pick_without_vk_*`; `KeyboardPickTests.Button_with_vk_*`, `Button_without_vk_*`, `Injected_hid_consumer_report_*`; na dysku `InputConfigFileTests.A_picked_button_without_vk_is_saved_to_hid_on_a_real_file_with_the_old_text_in_the_backup`.
- Poprzednia Klawiatura: `KeyboardPickTests.Previous_keyboard_button_in_the_section_is_replaced`.
- Naciśnięcie bez usage: `InputCalibrationTests.Pick_ignores_a_press_without_a_usage_and_waits_for_a_hid_consumer_press`.
- Brak naciśnięcia i Esc: `InputCalibrationTests.Pick_without_a_press_ends_after_the_duration_with_nothing_picked`, `Pick_ends_with_nothing_picked_on_a_physical_escape`; `KeyboardPickTests.No_press_leaves_the_file_alone_*`, `Calibration_without_a_press_ends_in_the_no_press_code`.
- Odmowa `Apply`: `KeyboardPickTests.Missing_remote_device_is_refused_*`, `Key_that_already_holds_another_action_is_refused_*`, `Result_that_fails_the_schema_is_refused_*`; na dysku `InputConfigFileTests.A_refused_result_leaves_the_file_byte_for_byte_*`.
- Błąd I/O: `KeyboardPickTests.Unreadable_file_returns_the_save_failed_code`, `Failing_write_returns_the_save_failed_code_and_logs_no_saved_entry` (IO, UnauthorizedAccess, NotSupported); `InputConfigFileTests.A_missing_input_file_ends_in_the_save_failed_code_and_creates_nothing`, `Replace_without_a_target_file_throws_and_leaves_no_temporary_file`.
- Dedupe (DW-24): `InputCalibrationTests.Hid_release_keeps_a_held_unpaired_vk_deduplicated`, `Hid_release_frees_the_vk_paired_with_a_usage_so_its_next_press_is_logged`.

## Plan Change Log

Brak: żaden wpis review nie dał `bad_plan`.

## Review Triage Log

### 2026-12-01 — Review pass
- verdicts: 30 findings — high 0, medium 3, low 19, false 7, maybe-false 1
- findings:
  - `[low]` `[patch]` Blind: powtórzona `--pick-keyboard` daje komunikat „tryb podano więcej niż raz", choć flaga nie jest trybem — komunikat mylący; naprawione: `ExtraArgumentReason(args, 2)`, test zmieniony (grupa z Edge 7).
  - `[low]` `[patch]` Blind: nowe komentarze i pliki po polsku, a `AGENTS.md` każe angielski — naprawione: komentarze nowego i zmienionego tekstu oraz powód `calibrationPickFailed` po angielsku.
  - `[low]` `[reject]` Blind: `KeyboardPick.SectionAndKey` kopiuje regułę z `Apply` — `Apply` nie wolno zmieniać (Never), a `KeyboardPickTests` przypinają sekcję i klucz w logu i w zapisanym tekście dla obu wierszy; rozjazd wykryje test.
  - `[false]` `[reject]` Blind: kody 17 i 18 na liście `failures` supervisora — decyzja planu (Design Notes, auto); tryb nigdy nie biegnie pod supervisorem, a test wymaga, by każdy kod był na jednej z list.
  - `[medium]` `[patch]` Blind: okablowanie `StartCalibration` bez testu — dodany test źródła w `CompositionRootStartupOrderTests` (grupa z Verification-gap 1 i Intent 1); część o braku wpisu porażki przy timeoucie huba: patrz Edge 2.
  - `[false]` `[reject]` Blind: jedna kopia `.bak` jest nadpisywana — decyzja planu (Design Notes, auto): kopia obok, nadpisywana; kryterium 3 mówi „kopia obok".
  - `[low]` `[reject]` Blind: `ReleaseUsages` zostawia VK bez pary do key-up, a zgubiony key-up blokuje go do końca trybu — taki jest wymóg kryterium 6 i Design Notes; skutek to jeden przycisk, który nie wchodzi do logu przez najwyżej 60 s w trybie tylko-log; poprawka wymaga zegarów (więcej niż prosta korekta).
  - `[false]` `[reject]` Blind: brak sygnału dla osoby przy pilocie — intencja go wyklucza (kryterium 5, „Poza zakresem: okno lub dźwięk"); komunikat to log.
  - `[false]` `[reject]` Blind: `Picked` przyjmuje wpis `Injected` — dla pilota `injected: true` jest normą (AD-8); wpisy powstają tylko dla sygnatur `remote`.
  - `[low]` `[patch]` Blind: `Finish` łapie tylko `IOException` i `UnauthorizedAccessException` — inny wyjątek wychodziłby jako błąd huba (kod 7); naprawione: każdy wyjątek poza `OutOfMemoryException` daje kod 18; dodany `NotSupportedException` do teorii (grupa z Edge 1 i Verification-gap 2).
  - `[low]` `[reject]` Blind: `Dispose` testu łapie tylko `IOException` — higiena testu; testy nie tworzą plików tylko do odczytu, a katalog tymczasowy nie jest wynikiem.
  - `[low]` `[reject]` Blind: brak testu na zostawiony `.tmp` i plik tylko do odczytu — `File.WriteAllText` nadpisuje zostawiony `.tmp`; cel tylko do odczytu rzuca `UnauthorizedAccessException`, a `catch` adaptera sprząta `.tmp`, więc obie ścieżki są obsłużone.
  - `[false]` `[reject]` Blind: naciśnięcia w trakcie zapisu trafiają do logu — po `Complete` każda obsługa zdarzeń i `OnTimer` wracają od razu (`_completed`), więc do sinka nic nie trafia.
  - `[low]` `[patch]` Edge 1: wyjątek spoza I/O w `ReadText`/`Apply` ucieka do `catch` trybu jako `inputHubStartFailed` i kod 7 — jak wyżej (grupa z Blind 10).
  - `[low]` `[reject]` Edge 2: przy timeoucie huba (`completed.Wait` false) po `calibrationPickStart` nie ma wpisu porażki — plan trzyma ścieżki `InputHubFailed` bez zmian; dotyczy tylko martwego huba, a kod 7 nadal jest zwrócony; poprawka dodaje publiczną metodę (więcej niż prosta korekta). Ryzyko resztkowe w wyniku.
  - `[low]` `[patch]` Edge 3: `Merge` tworzy nowy `_pending` po `Complete` z `Flush` — nic się nie domyka i nie wchodzi do sinka; naprawione: komentarz w `Flush` opisuje to dokładnie (grupa z Edge 9).
  - `[low]` `[reject]` Edge 4: VK bez usage scalony z raportem Consumer w oknie 50 ms trafiłby do `keys` — to dotychczasowe scalanie jednego naciśnięcia (`MergeWindowMs`); dwa różne przyciski w 50 ms przez człowieka są nierealne; nie jest to skutek tej zmiany.
  - `[low]` `[reject]` Edge 5: `ReleaseUsages` zostawia zgubiony key-up VK bez pary — jak Blind 7.
  - `[maybe-false]` `[reject]` Edge 6: `File.Replace` mógłby zostawić brak `input.json` po błędzie między przeniesieniem a podmianą — dokumentacja Win32 mówi, że przy podanej kopii plik zastępowany zachowuje nazwę, a przypadek `ERROR_UNABLE_TO_MOVE_REPLACEMENT_2` jest niejasny; rozstrzygnąłby test na uszkodzonym dysku, którego tu nie ma; gdyby to było prawdą, skutek jest niski (kopia `.bak` leży obok), więc odrzucone.
  - `[low]` `[patch]` Edge 7: powtórzona flaga, zły komunikat — jak Blind 1 (grupa).
  - `[low]` `[reject]` Edge 8: usunięty `ReleaseAll` leczył zgubiony key-up — jak Blind 7.
  - `[low]` `[patch]` Edge 9: komentarz „po Complete żadne zdarzenie nie otwiera wpisu" nieścisły — jak Edge 3 (grupa).
  - `[low]` `[reject]` Edge 10: kod porażki to 17 albo 18, a hub i config dają 7 i 6 bez wpisu porażki trybu — kody 6 i 7 mają własne wpisy (`configError`, `inputHubStartFailed`) i plan je zostawia; jak Edge 2.
  - `[medium]` `[patch]` Verification-gap 1: żaden test nie sprawdza, że flaga dociera do `InputCalibration` i że `Finish` daje kod trybu — dodany test źródła (grupa z Blind 5 i Intent 1).
  - `[low]` `[patch]` Verification-gap 2: `Finish` łapie za wąsko — jak Blind 10 (grupa).
  - `[medium]` `[patch]` Intent 1: powierzchnia procesu (A) kontra komponentów (B), `CompositionRoot` bez testu — jak Verification-gap 1; reszta (rzeczywisty proces z pilotem) jest `not-applicable` z powodem `live checks off`.
  - `[low]` `[reject]` Intent 2: ścieżki porażki poza `KeyboardPick` bez wpisu `calibrationPickFailed` — jak Edge 2.
  - `[false]` `[reject]` Intent 3: Esc i VK-only dają kod 17 z jednym powodem — decyzja planu (Design Notes, auto, Esc = brak naciśnięcia) i Notes biletu (pierwszy przycisk z raportu HID Consumer).
  - `[low]` `[reject]` Intent 4: `usage == 0` czyści wszystkie usages naraz — raport `usage 0` nie wskazuje usage; zwolnienie jednego przycisku przez key-up idzie dalej per VK→usage (test `Releasing_one_of_two_held_remote_buttons_keeps_the_other_deduplicated`); Design Notes opisują ten wybór.
  - `[false]` `[reject]` Intent 5: nowe typy nie kompilowałyby się na bazie — krok czerwony użył stubów typów, a nazwy czerwonych testów i komunikaty są w Implementation Notes.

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

**Rekord poleceń** (maszyna ALDER, 2026-12-01; logi w `%TEMP%\mediastation-briefs\`):
- Przebieg czerwony: `dotnet test tests/MediaStation.Core.Tests/MediaStation.Core.Tests.csproj --filter 'Category!=Desktop&(FullyQualifiedName~KeyboardPickTests|FullyQualifiedName~InputCalibrationTests|FullyQualifiedName~CliArgsTests)'` -- exit 2 (zamierzony: 21 czerwonych, 103 zielone), na `5bed7a9` plus stuby bez commita. Log `backlog-4-dev-red.log`. Nazwy i komunikaty w Implementation Notes.
- Przebieg 1: `dotnet build MediaStation.slnx -c Release` -- exit 0; `dotnet test MediaStation.slnx --filter "Category!=Desktop"` -- exit 0, 5712 testów, 0 czerwonych, 0 pominiętych (1 min 36 s). Log `backlog-4-dev-test-1.log`. Drzewo: `5bed7a9` plus zmiany bez commita (przed poprawkami z review).
- Celowane przebiegi tego samego drzewa: `dotnet test tests/MediaStation.App.Tests/MediaStation.App.Tests.csproj --filter "Category!=Desktop&FullyQualifiedName~InputConfigFileTests"` -- exit 0, 9 testów; `dotnet test tests/MediaStation.Core.Tests/MediaStation.Core.Tests.csproj --filter "Category!=Desktop&(…KeyboardPickTests|…InputCalibrationTests|…CliArgsTests|…ExitCodeTests|…SupervisorBackoffTests|…StartDecisionTests)"` -- exit 0, 201 testów.
- Przebieg 2, po poprawkach z review (kod się zmienił, więc polecenia biegną jeszcze raz): `dotnet build MediaStation.slnx -c Release` -- exit 0, log `backlog-4-dev-build-2.log`; `dotnet test MediaStation.slnx --filter "Category!=Desktop"` -- exit 0, 5714 testów, 0 czerwonych, 0 pominiętych (1 min 36 s). Log `backlog-4-dev-test-2.log`. Commit `4edf002d1eeead35e2ec7f4eb7657bf9463861e0` (drzewo przebiegu 2 jest równe temu commitowi).
- Ostrzeżenia buildu: 14, wszystkie w plikach, których ten bilet nie dotyka (`ApplyVersionRequestWatcherTests`, `PointerInputTests`, `ReadinessSignalTests`, `SystemEventsDisplayChangeSourceTests`, `OrchestratorLoopTests`); żadne nie wskazuje pliku zmienionego tutaj. Nie porównywałem ich z buildem bazy.
- Czerwone testy w przebiegach pełnych: brak.
- Symulator: `KeyboardPickTests.Injected_hid_consumer_report_with_vk_ends_in_a_saved_keys_mapping` i `…without_vk_ends_in_a_saved_hid_mapping` oraz testy `Pick_*` w `InputCalibrationTests` wstrzykują `HidConsumerReport` (z VK i bez VK) do `InputCalibration` na `FakeTimeProvider`, a `InputConfigFileTests` biegną na prawdziwym katalogu tymczasowym -- zielone w przebiegu 2.

**Live (not-applicable: live checks off):**
- Prawdziwy pilot G20S Pro na donglu: `MediaStation.exe --calibrate-input --pick-keyboard`, przycisk asystenta → `input.json` ma `"hid": { "0x000C:0x00CF": "keyboard" }`, a log ma `calibrationPickSaved`; następny start aplikacji daje `action {kind: keyboard, source: remote}`. `not-applicable`, powód `live checks off` i brak sprzętu na ALDER; best-effort w odbiorze na UM760.

## Auto Run Result

Status: built. Etap dev (bmad-build-auto, route `full`, review `thorough`), ran on ALDER (B760 Pro RS/D4), 2026-12-01.

**Zmiana:** `--calibrate-input --pick-keyboard` kończy się na pierwszym przycisku pilota z raportu HID Consumer. `KeyboardPick` zapisuje go jako Klawiaturę przez `KeyboardButtonMapping.Apply` i port `IInputConfigFile`. Adapter App zapisuje `<path>.tmp`, podmienia plik przez `File.Replace` i zostawia `<path>.bak`. Nowe kody wyjścia: `CalibrationNoPress` (17) i `CalibrationSaveFailed` (18). Raport `usage == 0` zwalnia tylko usages i sparowane z nimi VK, więc VK trzymany bez usage zostaje zdeduplikowany (kryterium 6; bilet 8 jest `dropped`).

**Pliki:** zob. Implementation Notes. Commit `4edf002d1eeead35e2ec7f4eb7657bf9463861e0` (kod i testy); plan w osobnym commicie.

**Review (4 soczewki, 30 wpisów):** 11 wpisów w 5 grupach `patch` (1 grupa `medium`, 4 `low`): komunikat powtórzonej flagi, język komentarzy, szerszy `catch` w `Finish`, komentarz w `Flush`, test źródła okablowania `CompositionRoot`. Odrzucone: 19 wpisów z powodem każdego w Review Triage Log (7 `false`, 1 `maybe-false`, 11 `low`). Odroczone: brak.

**Follow-up review: `false`.** Poprawiono 1 wpis `medium` i 4 `low`, żaden `high`; próg „dwa `medium`" nie jest przekroczony.

**Weryfikacja:** przebieg 2 po poprawkach — `dotnet build MediaStation.slnx -c Release` exit 0; `dotnet test MediaStation.slnx --filter "Category!=Desktop"` exit 0, 5714 testów, 0 czerwonych. Log `%TEMP%\mediastation-briefs\backlog-4-dev-test-2.log`. Krok czerwony i audyt macierzy: Implementation Notes. Krok z prawdziwym pilotem: `not-applicable`, `live checks off`.

**Ryzyka resztkowe:**
- Brak wpisu `calibrationPickFailed`, gdy hub nie domknie trybu w 70 s albo nie wystartuje (kod 7, jak dotąd). Osoba przy pilocie widzi wtedy `calibrationPickStart` i kod 7 bez wpisu porażki trybu.
- Zgubiony key-up VK bez pary blokuje powtórki tego przycisku w logu do końca trybu (60 s); to skutek wymaganej deduplikacji (kryterium 6).
- Okablowanie `CompositionRoot` pilnuje tylko test źródła; prawdziwy przebieg z pilotem G20S Pro idzie do odbioru na UM760 jako best-effort.
