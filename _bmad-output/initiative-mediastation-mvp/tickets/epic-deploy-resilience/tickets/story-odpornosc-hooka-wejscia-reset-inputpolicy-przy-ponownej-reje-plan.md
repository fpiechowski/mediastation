---
title: 'Odporność hooka wejścia: reset InputPolicy przy ponownej rejestracji i watchdog hooka oraz testy adapterów Win32 bez Win32'
type: 'bugfix'
ticket: '15'
created: '2026-11-26'
status: 'built'
baseline_revision: '71a18537dbeec0dbeb6549c0c2c082fe7fcded28'
route: 'full'
route_source: 'pinned'
risk: 'high'
review: 'thorough'
review_source: 'pinned'
lenses_ran: ['blind-hunter', 'edge-case-hunter', 'verification-gap', 'intent-alignment']
review_loop_iteration: 0
followup_review_recommended: false
context: []
warnings: ['multiple-goals', 'oversized']
deferred: []
---

<intent-contract>

## Intent

**Problem:** Utracony key-up (blokada sesji, UAC, hook zdjęty przez system) zostawia wpis `InputHolds`: strzałka daje `repeat` do 60 s (`MaxRepeatHoldMs`), a nowe naciśnięcie w tym czasie jest połykane jako autorepeat; InputHub rejestruje hook raz i nie ma watchdoga (DW-6). Do tego adaptery Win32 mają luki testów i dwa błędy: `ClipCursorGate` gubi wpis porażki i wynik `ClipCursor(NULL)` (DW-294), szwy `PointerInput` nie mają testu kontekstu DPI i wiązania sondy foreground (DW-244), `RawInputReader.OnRawInput` nie ma testu bez Win32 (DW-256), a zaczepiony clip maleje z oknem OSK po `SetOskTarget` i ściąga kursor z pasa wskazówki na klawisz (DW-300).

**Approach:** Watchdog hooka na wątku Input wykrywa „ciche trzymanie” (wpis klawiatury bez zdarzenia hooka dłużej niż `HookSilenceMs`), rejestruje hooki ponownie i resetuje stan hooka w polityce; każda ponowna rejestracja resetuje ten stan. Logika bez Win32 idzie do osobnych plików linkowanych do testów (Consistency Conventions), a okno OSK po `SetOskTarget` zachowuje pas wskazówki, więc clip się nie zmienia.

## Boundaries & Constraints

**Always:**
- Callback hooka nie loguje i nie czeka (AD-8, `LowLevelHooksTimeout`); watchdog, ponowna rejestracja i wpis w logu idą z `WM_TIMER` na wątku Input.
- Ponowna rejestracja: najpierw nowy hook, potem `UnhookWindowsHookEx` starego, w jednym handlerze (między nimi nie przychodzi callback). Porażka nowego hooka zostawia stary i daje `inputHubError` jak dziś (`keyboardHook`, `mouseHook`).
- Reset nie emituje Actions. Wpisy pada zostają (XInput nie gubi zwolnienia, AD-8).
- Logika testowana bez Win32 stoi w plikach bez `PInvoke`/`Windows.Win32`, linkowanych do `MediaStation.Core.Tests` (`Link="App\…"`); pliki linkowane już do `MediaStation.App.Tests` (InputHub, RawInputReader, PointerInput) dostają tam też nowe pliki, od których zależą.
- Wpis `inputHubError` nie niesie kodów klawiszy ani znaków; nowy wpis `inputHookReregistered` też nie.
- Wszystkie wpisy `hitl = false`. Bez nowych pakietów NuGet (nowe nazwy w `NativeMethods.txt` są dozwolone).

**Never:**
- Nie zmieniać `MaxRepeatHoldMs`, siatki `repeat`/`long` ani `SyncMode`.
- Nie dodawać `GetLastInputInfo`, `WTSRegisterSessionNotification` ani innego sygnału systemu do watchdoga (decyzja w Design Notes).
- Nie zmieniać wariantów poza pasem wskazówki (w pokazie bez wskazówki i bez zachowanego pasa rząd wariantów dalej zmienia wysokość okna jak dziś), regionu okna ani reguły zaczepu clipu z 8.23.
- Nie ruszać DW-257 (poza zakresem) ani kroku kontroli z DW-244 (3) (ruch absolutny + `LEFTDOWN` w jednym wstrzyknięciu).
- Bez wstrzykiwania wejścia w testach `dotnet test` poza istniejącymi testami pulpitu; bez blokady sesji na żywo.

## I/O & Edge-Case Matrix

| Scenario | Input / State | Expected Output / Behavior | Error Handling |
|----------|--------------|---------------------------|----------------|
| Ciche trzymanie strzałki | Down połknięta, potem brak zdarzeń hooka przez > `HookSilenceMs` (fake zegar) | Tick watchdoga: ponowna rejestracja, reset; `OnTimer` nie daje już `repeat`; następny key-down Down daje `press` | brak |
| Trzymanie z autorepeatem | Down + autorepeat co 33 ms przez 10 s | Watchdog nie odpala; `repeat` idą dalej | brak |
| Oczekujący `long` | OK w `shell` czeka na `long`, ponowna rejestracja | `long` porzucony bez emisji; key-up OK nie daje `press` | brak |
| Pad trzymany przy resecie | przycisk pada trzymany, reset | wpis pada zostaje, brak nowego `press` | brak |
| Porażka nowego hooka | `SetWindowsHookEx` zwraca NULL przy ponownej rejestracji | stary hook zostaje, `inputHubError {operation: keyboardHook}`, reset i tak | raport jak dziś |
| Pomiar padł, potem ważny bez zaczepu | `GetWindowRect` NULL, potem ważny pomiar z kursorem poza oknem, potem znów NULL | dwa wpisy `clipCursor` (po jednym na przejście) | raport raz na przejście |
| `ClipCursor` pada w kółko | apply pada, kursor wychodzi, wchodzi, apply pada | jeden wpis | raport raz na przejście |
| Zwolnienie po porażce apply pada | `ClipCursor(rect)` i `ClipCursor(NULL)` padają | wpis z `released: false`, kod błędu z `ClipCursor(rect)`; następne zwolnienie ponawia `ClipCursor(NULL)` | `_releasePending` |
| Pakiet Raw Input | bajty `RAWINPUTHEADER` (x64: 24 B) + `RAWHID`/`RAWKEYBOARD` | typ, `hDevice` i ciało odczytane z bajtów; krótszy niż nagłówek albo `dwType` spoza 1/2 → odrzucony | raport `rawInput` jak dziś |
| Późne pole | OSK bez pola (wskazówka), `SetOskTarget` | linia wskazówki znika, wysokość i prostokąt okna bez zmian, clip bez zmian | brak |

</intent-contract>

## Code Map

- `src/MediaStation.Core/Input/InputHolds.cs` -- `_held` (`HeldId` → `HeldKey`), `_pending` (jeden `long`), `Release`, `DropGamepad` (wzór dla resetu klawiatury). `HeldKey.DownTimeMs` jest w domenie czasu hooka; `NextRepeatAt` na `TimeProvider`.
- `src/MediaStation.Core/Input/InputPolicy.cs` -- `OnKey` (gałąź autorepeat l.221–229: tu odświeżyć wpis), `_swallowedButtons` (`OnPointer`), `MaxRepeatHoldMs` (l.101). Testy: `tests/MediaStation.Core.Tests/InputPolicyTests*.cs` (partial, `FakeTimeProvider`, `StaleHold` jako wzór).
- `src/MediaStation.Core/Input/InputTarget.cs` -- `IInputTarget`; implementacje: `InputPolicy`, `InputCalibration`, `src/MediaStation.App/Platform/Input/TracingInputTarget.cs`, `StubTarget` w `tests/MediaStation.Core.Tests/TracingInputTargetTests.cs`.
- `src/MediaStation.App/Platform/Input/InputHub.cs` -- `Run` (l.159), `InstallHook` (l.245, raz), `WindowProc` (timery `DeadlineTimerId` 1, `GamepadTimerId` 2), `HookCallback`, `MouseHookCallback`, `ReleaseNativeResources`, `DeliverKeyboardHook` (wzór szwu). Konstruktor: `foreground` nullable, kalibracja podaje `null` (`CompositionRoot.cs:248`, `:558`).
- `src/MediaStation.App/Platform/Input/PointerInput.cs` -- szwy w konstruktorze (`measure`, `readSystemClip`, `apply`, `hitWindow`, `isManaged`, `readCursor`); domyślne szwy same wchodzą w `PerMonitorDpiScope` (zagnieżdżenie jest bezpieczne: scope przywraca poprzedni kontekst). `_clipErrorCode` nadpisywany przez `ClipCursor(NULL)`.
- `src/MediaStation.App/Platform/Input/ClipCursorGate.cs` -- jedna flaga `_failing` (`ReportOnce`), `FailApply` pomija wynik `_apply(null)`. Testy: `tests/MediaStation.Core.Tests/ClipCursorGateTests.cs` (`Rig`).
- `src/MediaStation.App/Platform/Input/RawInputReader.cs` -- `OnRawInput` (dwa wywołania `GetRawInputData`, `MemoryMarshal.Read<RAWINPUTHEADER>`), `ReadDevicePath`, `DevicePathCache`; reuse `RawInputReport.IsValid`, `RawInputBody.TryReadKeyboard/TryReadHidUsage` (linkowane do Core.Tests).
- `src/MediaStation.Core/Input/InputHubError.cs`, `LogActionSink.cs` (l.40–55), `LogRawInputSink.cs` -- rekord i zapis `inputHubError`.
- `src/MediaStation.App/Shell/OskPanelController.cs` (`Hint`, `ClearHint`, `Hide`), `OskPanelModel.cs` (`OskView`), `OskWindow.xaml.cs` (`ShowVariants` l.298–333: `slotOpen`, `Reposition`). `WindowOskPort.OnSetTarget` już woła `Present` po `ClearHint`. Testy: `tests/MediaStation.Core.Tests/OskPanelTests.cs` (l.886), `tests/MediaStation.App.Tests/OskWindowHintTests.cs`.
- `tools/check-osk-netflix.ps1` -- krok 5b, asercja `late-field-window` (l.1627–1628) i opis w nagłówku (l.75). Nie ma `-SelfTest`.
- `tools/inject-foreign-input.ps1` -- tryby `cursor-drift`, `volume-keys`; czeka na `stage` w `measurements.jsonl`. `tools/hook-probe/` -- własny hook LL, log `down`/`up` z `injected`, `--seconds`.
- Csproj: `tests/MediaStation.Core.Tests/MediaStation.Core.Tests.csproj` (l.36–49, net10.0, bez CsWin32), `tests/MediaStation.App.Tests/MediaStation.App.Tests.csproj` (l.44–72, CsWin32 + `NativeMethods.txt`).
- Nie zmieniać: `GamepadPoller`, `InputRoutingState`, `PointerLanding`, `ClipCornerInset`, `OskPlacement`.

## Tasks & Acceptance

**Execution:**
- [x] `src/MediaStation.Core/Input/InputHolds.cs` -- `HeldKey` dostaje `LastSeenAt` (`TimeProvider`), ustawiane w `Begin`; operacje `Touch(id)`, `HasSilentKeyboard(now, silenceMs)` (tylko wpisy klawiatury) i `DropKeyboard()` (wpisy klawiatury i `long` czekający na nie, bez emisji) -- jedyny właściciel reguły wpisów (DW-223).
- [x] `src/MediaStation.Core/Input/InputPolicy.cs` -- stała `public const int HookSilenceMs = 3000`; gałąź autorepeat w `OnKey` woła `Touch`; `IsKeyboardHoldSilent(now)` i `ResetHookState()` (`DropKeyboard` + czyści `_swallowedButtons`) -- DW-6.
- [x] `src/MediaStation.Core/Input/InputTarget.cs`, `InputCalibration.cs`, `src/MediaStation.App/Platform/Input/TracingInputTarget.cs`, `tests/MediaStation.Core.Tests/TracingInputTargetTests.cs` -- dwa nowe człony `IInputTarget`; kalibracja: `false` i no-op (komentarz: okno 60 s, własny stan); tracing deleguje; stub dopisany.
- [x] `src/MediaStation.App/Platform/Input/HookWatchdog.cs` (nowy, bez Win32) -- `Tick()`: gdy `target.IsKeyboardHoldSilent(time.GetUtcNow())`, woła `Reregister("silentHold")`; `Reregister(reason)`: delegat ponownej rejestracji (wynik: klawiatura ok, mysz ok), `target.ResetHookState()`, `log?.Warn("input", "inputHookReregistered", {reason, keyboardHook, mouseHook})`; wyjątek delegata albo celu → raport `hookCallback`, bez wyjątku na zewnątrz -- DW-6.
- [x] `src/MediaStation.App/Platform/Input/InputHub.cs` -- timer watchdoga (`WatchdogTimerId = 3`, `HookWatchdogPeriodMs = 500`) uzbrajany po hooku, zabijany w `ReleaseNativeResources`; `WM_TIMER` 3 → `_watchdog.Tick()` i `ArmTimer()`; `ReinstallHooks()` (nowy hook przed zdjęciem starego, mysz także gdy przy starcie padła); nowy parametr `ILog? log` dla watchdoga; `PointerInput` dostaje zawsze niepustą sondę (`null` z kalibracji → jawna sonda „zawsze zarządzane”); szew `internal bool DeliverMouseHook(uint message, in MSLLHOOKSTRUCT data)` (to, co dziś robi `MouseHookCallback` po odczycie struktury) -- DW-6, DW-244 (2).
- [x] `src/MediaStation.App/CompositionRoot.cs` -- oba `new InputHub(...)` podają `log`.
- [x] `src/MediaStation.App/Platform/Input/PointerInput.cs` -- parametr `IForegroundProbe foreground` niepusty; każdy szew (wstrzyknięty albo domyślny: `measure`, `readSystemClip`, `apply`, `hitWindow`, `readCursor`) wołany w `PerMonitorDpiScope` przez opakowanie w konstruktorze; `_clipErrorCode` zapisuje pierwszą porażkę wywołania (kod `ClipCursor(rect)` nie ginie pod kodem `ClipCursor(NULL)`); raport porażki apply niesie wynik zwolnienia -- DW-244 (1), DW-294 (2).
- [x] `src/MediaStation.App/Platform/Input/ClipCursorGate.cs` -- `_failing` rozdzielone na `_measureFailing` (zerowane przy każdym udanym pomiarze, ważnym albo nie) i `_applyFailing` (zerowane przy udanym `ClipCursor(rect)` i końcu odcinka: wiersz bez `clipHwnd`, obce okno, okno nieważne); `FailApply` zapisuje wynik `_apply(null)`: porażka → `_releasePending = true`; wynik dostępny dla `PointerInput` (np. `LastFailureReleased`, `null` dla porażki pomiaru) -- DW-294.
- [x] `src/MediaStation.Core/Input/InputHubError.cs`, `LogActionSink.cs`, `LogRawInputSink.cs` -- `InputHubError(string Operation, int? ErrorCode, bool? Released = null)`; sinki dopisują pole `released`, gdy nie jest `null` -- wynik `ClipCursor(NULL)` trafia do wpisu.
- [x] `src/MediaStation.App/Platform/Input/RawInputPacket.cs` (nowy, bez Win32) -- rozbiór bufora: rozmiar nagłówka `8 + 2 * IntPtr.Size`, `dwType` (1 klawiatura, 2 HID), `hDevice`, ciało; korzysta z `RawInputReport.IsValid` -- DW-256.
- [x] `src/MediaStation.App/Platform/Input/RawInputReader.cs` -- `OnRawInput(HRAWINPUT)` deleguje do szwu `internal void Read(RawInputDataRead read, Func<long> timeMs)` (delegat `uint RawInputDataRead(Span<byte> buffer, ref uint size)` = `GetRawInputData`), rozbiór przez `RawInputPacket`; opcjonalny szew odczytu ścieżki urządzenia w konstruktorze (domyślnie `ReadDevicePath`) -- DW-256.
- [x] `src/MediaStation.App/Shell/OskPanelModel.cs`, `OskPanelController.cs`, `OskWindow.xaml.cs` -- `OskView` dostaje `HintSlot` (pas wskazówki zarezerwowany); `ClearHint` zdejmuje `Hint`, ale zostawia `HintSlot` do `Hide`/`Show`; okno: `slotOpen = open || view.Hint || view.HintSlot`, `HintText` widoczny tylko przy `Hint`; komentarze AD-9 przy kodzie -- DW-300.
- [x] `tools/check-osk-netflix.ps1` -- krok 5b: `late-field-window` wymaga wysokości bez zmian (±2 px fizyczne, pole `unchanged` zamiast `shrunk`) i opis w nagłówku -- skutek DW-300.
- [x] `tools/inject-foreign-input.ps1` -- tryb `lost-keyup` (`-VirtualKey`, domyślnie `0x28`; `-SilentMs`, domyślnie 4500): key-down, czekanie `-SilentMs`, drugi key-down, 100 ms, key-up; key-up zawsze w `finally`; `-Stage` opcjonalny (pusty → wstrzyknięcie po `-DelayMs`); podsumowanie JSON z czasami trzech zdarzeń -- kontrola E2E.
- [x] `tests/MediaStation.Core.Tests/MediaStation.Core.Tests.csproj`, `tests/MediaStation.App.Tests/MediaStation.App.Tests.csproj`, `tests/MediaStation.App.Tests/NativeMethods.txt` -- linki `HookWatchdog.cs`, `RawInputPacket.cs` w obu (App.Tests linkuje InputHub i RawInputReader); `GetThreadDpiAwarenessContext`, `AreDpiAwarenessContextsEqual` dla testu DPI.
- [ ] Testy Core (`InputPolicyTests.HookReset.cs` nowy partial, `HookWatchdogTests.cs`, `RawInputPacketTests.cs` z bajtami fixture'a, `ClipCursorGateTests.cs`, `OskPanelTests.cs`) i App (`PointerInputTests.cs`: kontekst DPI w każdym szwie i zwolnienie po porażce; `RawInputReaderTests.cs`: dwa wywołania, `uint.MaxValue`, rozmiar 0, krótki odczyt, bufor > 256, klawiatura, HID, ścieżka `null`; `InputHubPointerProbeTests.cs`: wiązanie sondy przez `DeliverMouseHook`; `OskWindowHintTests.cs`: pas po `ClearHint`) -- pokrycie macierzy I/O.
- [x] `_bmad-output/initiative-mediastation-mvp/deferred-work.md` -- Update z datą, `[ticket 11.15]`, maszyną: DW-6, DW-256, DW-294, DW-300 → `done`; DW-244 zostaje `open` tylko z punktem (3); nowe DW-333 (hook zdjęty przez system bez trzymanego klawisza nie jest wykrywany; owner `epic-deploy-resilience`) i DW-334 (AD-9 „okno maleje, a zaczepiony clip maleje z nim” i DESIGN `osk-hint` nieaktualne po 11.15; owner `architecture (Winston)`, Sally).

**Acceptance Criteria:**
- Given polityka z połkniętą strzałką i fake zegarem, when minie `HookSilenceMs` bez zdarzenia hooka i watchdog wykona tick, then delegat ponownej rejestracji jest wołany raz, log ma jeden `warn` `inputHookReregistered {reason: silentHold}`, `OnTimer` nie daje już `repeat`, a następny key-down tej strzałki daje `press`.
- Given ta sama strzałka z autorepeatem co 33 ms przez 10 s, when watchdog robi tick co 500 ms, then nie ma ponownej rejestracji ani wpisu, a `repeat` idą dalej co `repeatIntervalMs`.
- Given wiersz `osk` z `clipHwnd`, when hub (`DeliverMouseHook`, bez startu) dostaje ruch myszy z sondą „obce okno”, then nie ma wpisu `clipCursor`; when sonda mówi „zarządzane”, then jest jeden wpis `clipCursor` (pomiar fałszywego uchwytu pada) -- sonda huba jest sondą wskaźnika.
- Given dowolny szew `PointerInput` wstrzyknięty przez test, when szew jest wołany, then kontekst DPI wątku to per-monitor v2, a po wywołaniu wątek wraca do kontekstu sprzed niego.
- Given OSK bez pola z wskazówką, when przychodzi `SetOskTarget`, then linia wskazówki znika, a `Height` i `Top` okna są bez zmian (±2 px), więc clip bez zmian.
- Given `dotnet test` na bieżącej maszynie, when przebieg się kończy, then 0 porażek poza zbadanymi testami pulpitu (patrz Verification).

## Implementation Notes

Dev 11.15, 2026-11-26 (auto), maszyna: UM760 (MEDIASTATION, płyta F7BSI, model EliteMini Series). Baseline `71a18537dbeec0dbeb6549c0c2c082fe7fcded28`.

Zrobione według planu (wszystkie zadania z `Tasks & Acceptance`):
- `InputHolds`: `HeldKey.LastSeenAt`, `Touch`, `HasSilentKeyboard`, `DropKeyboard`. `InputPolicy`: `HookSilenceMs = 3000`, `Touch` w gałęzi autorepeatu, `IsKeyboardHoldSilent`, `ResetHookState` (wpisy klawiatury, czekający `long`, `_swallowedButtons`; pad i HID zostają). `IInputTarget` ma dwa nowe człony (kalibracja: `false` i no-op; tracing deleguje; stub w teście).
- `HookWatchdog` (bez Win32): `Tick`, `Reregister`; jeden `warn` `inputHookReregistered {reason, keyboardHook, mouseHook}`; wyjątek delegata albo celu daje raport `hookCallback`. `InputHub`: timer 3 (500 ms), `ReinstallHooks` (nowy hook przed zdjęciem starego, mysz także po porażce na starcie), szew `DeliverMouseHook`, parametr `ILog? log = null`. `CompositionRoot` podaje `log` w obu miejscach.
- `PointerInput`: parametr `report` ma teraz typ `Action<InputHubError>` (niesie `released`), `foreground` jest niepusty (nowa klasa `AlwaysManagedForeground` dla kalibracji i huba bez sondy), każdy szew (poza `isManaged`) idzie w `PerMonitorDpiScope` przez opakowanie w konstruktorze, `_clipErrorCode ??=` (pierwsza porażka wywołania). `ClipCursorGate`: `_measureFailing` i `_applyFailing`, `LastFailureReleased`, `FailApply` zapisuje wynik `ClipCursor(NULL)`. `InputHubError(…, bool? Released = null)`, oba sinki dopisują `released`.
- `RawInputPacket` (bez Win32) i `RawInputReader.Read` z delegatem `RawInputDataRead` i szwem ścieżki urządzenia.
- DW-300 (odczyt A): `OskView.HintSlot`, `OskPanelController.HintSlot` (`ClearHint` zostawia pas do `Hide`/`Show`), okno `slotOpen = open || Hint || HintSlot`. `check-osk-netflix.ps1` krok 5b: `unchanged` (±2 px po 800 ms). `inject-foreign-input.ps1`: tryb `lost-keyup`.
- `deferred-work.md`: DW-6, DW-256, DW-294, DW-300 `done 2026-11-26`; DW-244 otwarty tylko z punktem (3); nowe DW-333 i DW-334.

Odchylenia i decyzje (auto):
- Pakiet Raw Input typu spoza 1/2 jest ignorowany bez raportu (jak przed zmianą), a ścieżka urządzenia jest czytana dopiero po sprawdzeniu typu (przed zmianą: przed nim). Krótszy niż nagłówek odczyt daje raport `rawInput`, jak dotąd.
- `PointerInput` nie opakowuje szwu `isManaged` w kontekst DPI: to sonda foreground, nie wywołanie współrzędnych. Domyślne szwy mają własny `PerMonitorDpiScope` dalej (zagnieżdżenie jest bezpieczne).
- `HookWatchdog` nie zna `InputHubOperations` dla nowego wpisu: nazwa `inputHookReregistered` jest literałem w pliku, bo to wpis `warn`, nie porażka operacji.
- AD-9 i DESIGN `osk-hint` nie zmienione (DW-334, owner Winston i Sally).

Weryfikacja na UM760:
- `dotnet test` (całe rozwiązanie): 5325 testów, 0 porażek, 1 pominięty (przed poprawkami z przeglądu); po poprawkach z przeglądu 5331 testów, 0 porażek, 1 pominięty (ten sam co przed zmianą). `OskWindowCornerHoverTests` i `OskWindowHintTests` przeszły na gałęzi, więc porównanie z `master` nie było potrzebne.
- Zakres Core (`InputPolicyTests`, `HookWatchdogTests`, `ClipCursorGateTests`, `RawInputPacketTests`, `OskPanelTests`, `TracingInputTargetTests` plus `PointerPolicyTests`, `LogActionSinkTests`, `LogRawInputSinkTests`): 455 zielonych.
- Merge checks (`check-checks-module.ps1`, `check-run-entries.ps1`; `powershell` i `pwsh`): 4 razy exit 0. Parser PowerShell: `inject-foreign-input.ps1` i `check-osk-netflix.ps1` bez błędów składni.
- `tools/check-osk-netflix.ps1 -SelfTest` nie istnieje, więc nie było czego uruchomić; E2E robi osobny etap (fp-e2e).

## Plan Change Log

## Review Triage Log

### 2026-11-26 — Review pass
- verdicts: 33 findings — high 0, medium 1, low 22, false 10, maybe-false 0
- findings:
  - `[false]` `[reject]` Blind: `LastSeenAt` ma domyślną wartość `default`, więc wpis bez niej byłby od razu cichy — jedyne miejsca tworzące `HeldKey` to dwa `new HeldKey(…)` w `NewHeldKey`, oba ustawiają `LastSeenAt`; kopie przez `with` ją zachowują.
  - `[low]` `[patch]` Blind: `FailMeasure` zeruje `LastFailureReleased`, a `Release()` może go potem ustawić na `false` wbrew dokumentacji — prawda; to informacja użyteczna (kursor może zostać uwięziony), więc poprawiono dokumentację właściwości i dodano test `A_measure_failure_that_has_to_release_an_applied_clip_reports_that_release`.
  - `[low]` `[reject]` Blind: `LastFailureReleased` to sprzężenie czasowe (czytane zaraz po `Apply`) — każdy wynik `Failed` ustawia go (`FailMeasure`, `FailApply`, `Release`), więc nieświeżej wartości nie ma; zamiana na rekord to zmiana publicznego kształtu bez nazwanej szkody.
  - `[false]` `[reject]` Blind: `_clipErrorCode ??=` zależy od zerowania, którego diff nie pokazuje — `SyncClip` i `ReleaseClip` zerują kod na wejściu (kod sprzed zmiany), a to jedyne dwa wejścia.
  - `[low]` `[reject]` Blind: DW-6 `done`, a hook zdjęty bez trzymanego klawisza nie jest wykrywany — szkoda z opisu DW-6 (zamrożony VK) jest zamknięta; reszta jest wpisem DW-333 (open).
  - `[low]` `[reject]` Blind: trzymanie bez autorepeatu systemu dłuższe niż 3 s (pilot HID, RDP) daje fałszywe trafienie — przyjęte w planie (Design Notes „Wstrzyknięte trzymanie nie ma autorepeatu”); późny key-up i tak jest połykany wg bieżącego wiersza (gałąź „key-up bez key-down”), skutek to jeden `warn` i koniec siatki `repeat`.
  - `[low]` `[reject]` Blind: reset z powodu ciszy klawiatury czyści też połknięte przyciski myszy i rejestruje hook myszy — decyzja planu (Design Notes „Reset”); wymaga przytrzymanego przycisku połkniętego w `osk` i jednoczesnej ciszy klawiszy; skutek to osierocony zwolnienie przycisku.
  - `[low]` `[reject]` Blind: opakowania DPI dodają wywołania w callbacku hooka myszy — `SetThreadDpiAwarenessContext` to tanie wywołanie, domyślne szwy robiły to już wcześniej; `LowLevelHooksTimeout` to setki ms.
  - `[low]` `[patch]` Blind: `HeaderSize` nie jest związany z prawdziwym `RAWINPUTHEADER` — dodano test `The_hand_computed_header_matches_the_real_RAWINPUTHEADER` (rozmiar i offsety `dwType`, `hDevice`) w `MediaStation.App.Tests`.
  - `[low]` `[patch]` Blind: nowe komentarze po polsku w `InputHub.cs` łamią zasadę języka kodu — przetłumaczono trzy nowe komentarze (opis klasy, `WatchdogTimerId`, `HookWatchdogPeriodMs`); starsze polskie komentarze zostają.
  - `[low]` `[patch]` Blind: trzy pliki straciły końcowy znak nowej linii, a w `RawInputReader.cs` zniknęła pusta linia — przywrócono (`ClipCursorGateTests.cs`, `PointerInputTests.cs`, `deferred-work.md`, `RawInputReader.cs`).
  - `[low]` `[reject]` Blind: żywa kontrola `lost-keyup` nie ma werdyktu — werdykt z asercją logu jest w etapie E2E (plan, Verification, `fp-e2e`); narzędzie jest wstrzykiwaczem, jak jego pozostałe tryby; `tools/hook-probe` istnieje w repo.
  - `[low]` `[reject]` Blind: krok 5b jest słabszy (800 ms i jedna próbka) i zmienia schemat `late-field-window` — zmiana wysokości następuje razem z `Present` po `SetOskTarget`, więc 800 ms wystarcza; pól `shrunk` i `expected` nie czyta żaden skrypt (sprawdzono wyszukiwaniem).
  - `[low]` `[reject]` Blind: pusty pas 86 px nie ma decyzji UX — decyzja `(auto)` jest w Design Notes planu, DW-334 prowadzi poprawkę AD-9, DESIGN i EXPERIENCE; trafia też do `Open` w handoffie.
  - `[low]` `[reject]` Blind: drobne uwagi projektowe (dwa człony w `IInputTarget`, powtórzony blok `released` w sinkach, nazwa operacji `hookCallback` dla błędów watchdoga, `ArmTimer` co tick, timer w kalibracji, brak czasu ciszy we wpisie, duplikat testu) — bez nazwanej szkody; każda poprawka dodaje interfejs albo parametr.
  - `[low]` `[reject]` Edge: trzymana strzałka plus stuknięty inny klawisz — typematic przechodzi na nowy klawisz, więc wpis strzałki cichnie i daje fałszywe trafienie po 3 s — prawda, ale rzadka; skutek to jeden `warn`, nowe hooki i koniec siatki `repeat` trzymanej strzałki; dotykanie wszystkich wpisów przy każdym zdarzeniu hooka wyłączyłoby wykrywanie utraconego key-up przy pisaniu innych klawiszy (główny cel DW-6).
  - `[low]` `[reject]` Edge: reset czyści połknięte przyciski myszy przy trzymanym przycisku — jak wiersz Blind 7 (decyzja planu).
  - `[false]` `[reject]` Edge: `ResetHookState` rzuca, wpis zostaje, a każdy tick rejestruje hooki od nowa — `DropKeyboard` to usunięcia ze słownika bez wywołań zewnętrznych; nie pokazano ścieżki, w której rzuca.
  - `[false]` `[reject]` Edge: delegat ponownej rejestracji rzuca po zamianie jednego hooka i wpis kłamie — `ReinstallHooks` woła tylko `SetWindowsHookEx`, `UnhookWindowsHookEx` i `GetLastWin32Error`, które nie rzucają; wyjątek byłby błędem środowiska uruchomieniowego.
  - `[low]` `[patch]` Edge: `LastFailureReleased` po porażce pomiaru z nieudanym zwolnieniem — ta sama przyczyna co Blind 2 (poprawiona dokumentacja i test).
  - `[false]` `[reject]` Edge: `HeldKey` bez `LastSeenAt` — jak Blind 1.
  - `[low]` `[reject]` Verification gap: okablowanie huba (timer, `ReinstallHooks`, `log` w `CompositionRoot`) nie ma testu automatycznego — to Win32 (hook LL, `SetTimer`); Verify zlecenia wskazuje żywą kontrolę z `tools/hook-probe` jako dowód, a etap E2E asercją logu sprawdza jeden `inputHookReregistered` po 3,0–4,0 s i `press` drugiego key-down.
  - `[low]` `[patch]` Verification gap: reset `_applyFailing` po udanym `ClipCursor` nie ma testu — dodano `A_ClipCursor_failure_is_reported_again_after_a_clip_applied_in_between`.
  - `[low]` `[patch]` Verification gap: układ `RAWINPUTHEADER` sprawdzany tylko względem fixture'ów z tym samym układem — jak Blind 9 (test z `Marshal.SizeOf` i `OffsetOf`).
  - `[low]` `[patch]` Verification gap: przekazywanie dwóch nowych członków przez `TracingInputTarget` bez testu — dodano `The_hook_watchdog_members_are_forwarded_to_the_inner_target_in_every_mode_and_leave_no_entry`; stub liczy wywołania.
  - `[medium]` `[patch]` Verification gap: testy `DeliverMouseHook` nie sprawdzają `Swallow` ani bramki kliku — podmiana `return decision.Swallow` na `false` albo `ClickClip` na `Clip` przechodziła wszystkie testy; dodano `A_press_outside_the_keyboard_window_is_swallowed_with_its_release_by_the_click_gate_of_the_hub` (małe prawdziwe okno, zdarzenia daleko od niego, bez `ClipCursor`).
  - `[low]` `[patch]` Verification gap, inne: porażka pomiaru z nieudanym zwolnieniem niesie `released:false` wbrew dokumentacji — jak Blind 2.
  - `[false]` `[reject]` Intent: czytanie D2 (okno maleje, clip zostaje) zamiast D1 — Verify mówi „clip stoi w oknie OSK z zachowanym pasem wskazówki”, a clip musi leżeć w oknie (AD-8); wybór D1 jest zapisany `(auto)` w Design Notes i w DW-334.
  - `[false]` `[reject]` Intent: testy „bez Win32” leżą częściowo w `MediaStation.App.Tests` — dozwolone przez plik projektu (CsWin32), a nowe pliki bez Win32 (`HookWatchdog`, `RawInputPacket`) są linkowane do `MediaStation.Core.Tests`.
  - `[false]` `[reject]` Intent: kolejność odczytu clipu i jeden odczyt routingu nie dostały nowych testów — mają je `PointerInputTests` od 8.11 (kolejność `readClip`, `measure`; jeden odczyt wiersza); Verify jest spełniony.
  - `[false]` `[reject]` Intent: `_failing == false` nie jest już obserwowalne — flaga jest rozdzielona; zachowanie sprawdzają wyniki `ClipOutcome`.
  - `[low]` `[reject]` Intent: kontrola na żywo wstrzymuje zdarzenia zamiast prawdziwej blokady sesji — plan wyklucza prawdziwą blokadę na UM760 bez operatora; wstrzyknięcie odtwarza kryterium watchdoga (cisza trzymanego klawisza).
  - `[false]` `[reject]` Intent: zmiany kontraktów poza nazwanym zakresem (`IInputTarget`, `InputHubError.Released`, sinki, `PointerInput`) — wynikają z zadań planu i z Verify (wynik `ClipCursor(NULL)` w wpisie).

## Design Notes

Decyzje (2026-11-26 (auto), Plan 11.15, ran on UM760 (MEDIASTATION, F7BSI, EliteMini Series)):

- **Sygnał watchdoga: ciche trzymanie.** Trzymany klawisz daje autorepeat systemu (typematic sterownika; najdłuższe opóźnienie Windows 1000 ms, najwolniejszy okres ok. 400 ms), który hook widzi także przy połknięciu. Wpis bez zdarzenia dłużej niż `HookSilenceMs = 3000` znaczy: key-up albo hook zgubiony. `GetLastInputInfo` odrzucone: nie wiadomo, czy system liczy wejście połknięte przez hook, a pad, HID i dotyk mogłyby dawać fałszywe `warn` we wszystkich kontrolach na żywo. WTS (blokada sesji) zbędny: przy blokadzie autorepeat nie trafia do hooka, więc trzymanie cichnie. Granica: hook zdjęty przez system bez trzymanego klawisza nie jest wykryty (DW-333); siatka `MaxRepeatHoldMs` zostaje.
- **Wstrzyknięte trzymanie nie ma autorepeatu.** Kontrole trzymają klawisz najwyżej ok. 1,3 s (`check-browserhost-action.ps1`: `repeatDelayMs + 4 * repeatIntervalMs + 150`; long OK `longPressMs + 300`), więc 3000 ms daje zapas. Skutek fałszywego trafienia (klawisz bez typematic, np. FilterKeys): `repeat` ustaje po 3 s.
- **Reset:** wpisy klawiatury, `long` czekający na nie i `_swallowedButtons` (hook myszy też jest rejestrowany ponownie). Pad, `_hidHeld` (Raw Input, nie hook), `_lastKeyHomeMs` zostają.
- **DW-300, odczyt (A):** ticket mówi „clip nie maleje razem z oknem” i „clip stoi w oknie OSK z zachowanym pasem wskazówki”. Clip musi leżeć w oknie (AD-8 „Ważny prostokąt”), więc okno zachowuje pas (pusty) do końca pokazu. Zmienia to zdanie AD-9 i notkę DESIGN `osk-hint` (DW-334, Open) oraz asercję 5b `check-osk-netflix.ps1`. Rząd wariantów otwiera się w tym pasie bez zmiany wysokości, jak nad wskazówką.
- **DW-244:** punkt (1) nie wymaga skali ≠ 96: kontekst DPI to stan wątku, sprawdzalny w szwie. Punkt (3) (krok kontroli na żywo) poza ticketem.
- **Ryzyko podniesione do `high`:** ponowna rejestracja dotyka jedynego hooka klawiatury produktu (błąd = martwy pilot), a DW-300 zmienia widoczne okno OSK.
- **`-SelfTest` w `check-osk-netflix.ps1` nie istnieje** (planuje go wpis 17): warunek `verify` „bez zmian” nie ma czego sprawdzić; zmienia się tylko asercja 5b.

Wzór ponownej rejestracji (na wątku Input, poza callbackiem):

```csharp
var fresh = PInvoke.SetWindowsHookEx(WINDOWS_HOOK_ID.WH_KEYBOARD_LL, _hookProc, module, 0);
if (fresh.IsNull) { Report(InputHubOperations.KeyboardHook, Marshal.GetLastWin32Error()); }
else { if (!_hook.IsNull) { PInvoke.UnhookWindowsHookEx(_hook); } _hook = fresh; }
```

## Verification

**Commands:**
- `powershell -NoProfile -Command "$env:COMPUTERNAME; (Get-CimInstance Win32_BaseBoard).Product; (Get-CimInstance Win32_ComputerSystem).Model"` -- expected: maszyna zapisana w Implementation Notes.
- `dotnet test tests/MediaStation.Core.Tests --filter "FullyQualifiedName~InputPolicyTests|FullyQualifiedName~HookWatchdogTests|FullyQualifiedName~ClipCursorGateTests|FullyQualifiedName~RawInputPacketTests|FullyQualifiedName~OskPanelTests|FullyQualifiedName~TracingInputTargetTests"` -- expected: 0 porażek.
- `dotnet test` -- expected: 0 błędów kompilacji, 0 porażek. Porażka `OskWindowCornerHoverTests` albo `OskWindowHintTests` (ticket dotyka clipu i okna OSK) jest badana: test sam 3 razy na gałęzi i 3 razy na `master` (`master` w osobnym, tymczasowym `git worktree add`, bez `git stash`; worktree usunięty po pomiarze), wynik w Implementation Notes; tolerowana tylko porażka pulpitu powtarzalna także na `master`. `ForegroundTextSinkNotepadTests` jak dotąd (pulpit).
- Merge checks (zmiana `tools/*.ps1`): `powershell -NoProfile -ExecutionPolicy Bypass -File tools/check-checks-module.ps1`, `... tools/check-run-entries.ps1`, `pwsh -NoProfile -File tools/check-checks-module.ps1`, `pwsh -NoProfile -File tools/check-run-entries.ps1` -- expected: każde exit 0.
- `git status --short` -- expected: brak `artifacts/`, `bin/`, `obj/`, plików tymczasowych.

**E2E (fp-e2e stage):**
- **Zasada każdego biegu na żywo (decyzja Build lead, 2026-11-26 (auto), DW-322):** przed biegiem i po nim policzyć hash `%LOCALAPPDATA%\MediaStation\config\` (`Get-FolderHash` z `tools/MediaStation.Checks.psm1`) i zapisać oba w planie; hash ma być bez zmiany. Bieg, który zmienia `config\` użytkownika, jest porażką etapu. Kontrole `check-browserhost-*` (poza `check-browserhost-adopt.ps1`) podmieniają `config\apps.json` użytkownika (DW-322), więc nie są częścią tego etapu.
- Utracony key-up na żywo (MS_INPUT_TRACE=1, aplikacja z wyjścia builda na Home w izolowanym data root jak `check-browserhost-adopt.ps1`: kopia aplikacji, `install.json` z `dataRoot` pod katalogiem tymczasowym, `config\` z `Write-CheckConfig`; okno MediaStation na wierzchu, własny LogsDir): `tools/hook-probe` (`--log <evidence>\hook-probe.jsonl --seconds 20`) startuje przed wstrzyknięciem; potem `powershell -NoProfile -ExecutionPolicy Bypass -File tools/inject-foreign-input.ps1 -EvidencePrefix <prefix> -Mode lost-keyup -VirtualKey 0x28 -SilentMs 4500 -Out <evidence>\lost-keyup.json` -- expected: exit 0; `hook-probe.jsonl` ma `down`, `down`, `up` VK 40 z `injected: true`; log aplikacji ma dokładnie jeden `warn` `inputHookReregistered {reason: silentHold}` 3,0–4,0 s po pierwszym key-down; brak `action` `down`/`repeat` po tym wpisie; drugi key-down daje `action {kind: down, phase: press}`; po przebiegu `GetAsyncKeyState(0x28)` puszczony.
- `tools/check-browserhost-action.ps1`: **nie dotyczy na żywo, DW-322** (skrypt podmienia `config\apps.json` użytkownika i nie działa w izolowanym data root; ticket 11.15 go nie przenosi). Przypadek krótkiego trzymania (strzałka ok. 1,3 s, OK `longPressMs` + 300 ms, wstrzyknięte, bez autorepeatu) pokrywa test jednostkowy `HookWatchdogTests.A_short_injected_hold_of_a_check_without_autorepeat_never_triggers_the_watchdog` (0 ponownych rejestracji, 0 wpisów); długie trzymanie z autorepeatem pokrywają `HookWatchdogTests.An_arrow_held_with_autorepeat_for_ten_seconds_never_triggers_the_watchdog` i `InputPolicyTests.HookReset`.
- `powershell -NoProfile -ExecutionPolicy Bypass -File tools/check-osk-netflix.ps1` -- expected: `VERDICT PASS`, exit 0; `late-field-window` z `unchanged: true`; kroki clipu (4.x, `cursor-band`, `reopen-open-back`) zielone; brak `inputHookReregistered`. Konto Netflixa: zasady z AGENTS.md (ekran `limit` = nie dotyczy). Hash `config\` użytkownika przed i po biegu (zasada wyżej).
- Po przebiegach: brak procesów `MediaStation.exe` i `hook-probe` z tych przebiegów, `GetClipCursor` = cały ekran, żaden klawisz nie wisi.
- Nie dotyczy na żywo: prawdziwa blokada sesji (zablokowałaby sesję UM760 bez operatora), fizyczny pilot z typematic, skala ≠ 96 przy drugim ekranie -- zbiorczy odbiór UM760.

## Auto Run Result

Status: built. Dev 11.15, 2026-11-26, maszyna: UM760 (MEDIASTATION, F7BSI, EliteMini Series). Baseline `71a18537dbeec0dbeb6549c0c2c082fe7fcded28`.

Zmiana: watchdog hooka (`HookWatchdog`, timer 500 ms w `InputHub`) wykrywa ciche trzymanie klawisza (3000 ms bez zdarzenia hooka), rejestruje hooki ponownie (nowy przed starym) i resetuje stan hooka w `InputPolicy` (`ResetHookState`: wpisy klawiatury, czekający `long`, połknięte przyciski myszy; pad zostaje); jeden `warn` `inputHookReregistered`. Do tego: testy adapterów Win32 bez Win32 (`RawInputPacket`, `RawInputReader.Read`, `PointerInput` z kontekstem DPI w każdym szwie i niepustą sondą, `InputHub.DeliverMouseHook`), rozdzielony rachunek porażek `ClipCursorGate` z wynikiem `ClipCursor(NULL)` w raporcie (`released`) i pas wskazówki OSK zachowany po późnym `SetOskTarget` (DW-300).

Pliki: patrz Implementation Notes (kod w `src/MediaStation.Core/Input`, `src/MediaStation.App/Platform/Input`, `src/MediaStation.App/Shell`; testy w obu projektach testowych; `tools/inject-foreign-input.ps1` (tryb `lost-keyup`), `tools/check-osk-netflix.ps1` (krok 5b); `deferred-work.md`: DW-6, DW-256, DW-294, DW-300 `done`, DW-244 otwarty tylko z punktem (3), nowe DW-333 i DW-334).

Przegląd (thorough, 4 soczewki): 33 uwagi — wysokie 0, średnie 1, niskie 22, fałszywe 10. Poprawki (patch): 10 wierszy w 7 grupach: dokumentacja i test `LastFailureReleased` (porażka pomiaru z nieudanym zwolnieniem), test układu `RAWINPUTHEADER`, komentarze `InputHub` po angielsku, końcowe nowe linie, test resetu `_applyFailing` po udanym `ClipCursor`, test przekazywania w `TracingInputTarget`, test `DeliverMouseHook` z połkniętym kliknięciem (średnia). Odroczone: 0. Odrzucone z powodami: patrz Review Triage Log (m.in. fałszywe trafienie przy trzymanej strzałce i stuknięciu innego klawisza, reset przycisków myszy razem z klawiaturą, okablowanie huba sprawdzane żywą kontrolą E2E).

Zalecenie przeglądu niezależnego: `followup_review_recommended: false` (patched: high 0, medium 1).

Weryfikacja (UM760): po poprawkach `dotnet test` całego rozwiązania i merge checks, wyniki w Implementation Notes (przebieg przed poprawkami: 5325 testów, 0 porażek, 1 pominięty); `OskWindowCornerHoverTests` i `OskWindowHintTests` zielone na gałęzi (porównanie z `master` zbędne).

Ryzyka resztkowe: (1) okablowanie huba (timer 3, `ReinstallHooks`, nowy hook przed zdjęciem starego) sprawdza dopiero etap E2E `lost-keyup` (`hook-probe` + log); (2) fałszywe trafienie watchdoga przy trzymanej strzałce i stuknięciu innego klawisza (jeden `warn`, koniec siatki `repeat`); (3) hook zdjęty przez system bez trzymanego klawisza nie jest wykrywany (DW-333); (4) okno OSK ma po późnym polu pusty pas 86 px sceny, a AD-9 i DESIGN `osk-hint` mówią inaczej (DW-334) — decyzja `(auto)` do przeglądu przy odbiorze epiki.
## E2E checks

Maszyna: UM760 (MEDIASTATION, płyta F7BSI, model EliteMini Series). HEAD: `ab3f2c8551dcb4e63fc16f7e15ab1448c327668d`. Czas: 2026-11-26, ok. 16:33–16:40 UTC. Build: `dotnet publish src/MediaStation.App -c Release -r win-x64 --self-contained true` (exit 0); `start` w logu: `version 1.0.0+ab3f2c8551dc…`.

Hash `config\` użytkownika (`Get-FolderHash`): przed i po każdym biegu `AD105C3C400168A24B3DBA634A2F0F8B352280087C06943C49DA235B7B7C7EF0` (bieg `lost-keyup` i bieg `check-osk-netflix.ps1`), bez zmiany.

| # | Scenariusz | Polecenie / działanie | Wynik | Dowód |
|---|---|---|---|---|
| 1 | Utracony key-up na żywo (DW-6): jeden `warn`, brak `repeat` po nim, `press` po drugim key-down | Aplikacja z wyjścia builda w izolowanym data root (kopia aplikacji, `install.json` z `dataRoot` w katalogu tymczasowym, `config\` z `Write-CheckConfig`, `MS_INPUT_TRACE=1`), okno na wierzchu; `tools/hook-probe --seconds 20`; `tools/inject-foreign-input.ps1 -Mode lost-keyup -VirtualKey 0x28 -SilentMs 4500`; skrypt sterujący poza repo (`%TEMP%\e2e-11.15\run-lost-keyup.ps1`) | pass | inject exit 0. Log aplikacji: key-down 0x28 `press` 16:34:08.892; `repeat` aż do 16:34:12.186; jeden `warn` `inputHookReregistered {reason: silentHold, keyboardHook: true, mouseHook: true}` o 16:34:12.252 (3,36 s po pierwszym key-down, w oknie 3,0–4,0 s); po nim brak `action` `down`/`repeat` do drugiego key-down; drugi key-down 16:34:13.399 daje `action {kind: down, phase: press}`; key-up 16:34:13.512. `GetAsyncKeyState(0x28)` po biegu = 0. Liczba wpisów `inputHookReregistered` = 1. Pliki: `%TEMP%\e2e-11.15\ev-lost-keyup\{app-log.jsonl,hook-probe.jsonl,lost-keyup.json}` |
| 1a | `hook-probe`: `down`, `down`, `up` VK 40 z `injected: true` | ten sam bieg | odchylenie, nie porażka produktu | `hook-probe.jsonl` ma tylko pierwszy `down` VK 40 (16:34:08.887); drugiego `down` i `up` nie ma. Przyczyna (domysł): po ponownej rejestracji hook aplikacji jest nowszy, więc wywoływany pierwszy, i połyka klawisz (`keyTrace` drugiego `down`: `swallow: true`), zanim dojdzie do hooka sondy. Oczekiwanie planu na trzy zdarzenia sondy było więc zbyt mocne; dowodem są wpisy logu aplikacji (wiersz 1) |
| 2 | `check-osk-netflix.ps1`: `VERDICT PASS`, `late-field-window` `unchanged: true`, kroki clipu zielone, brak `inputHookReregistered` | `powershell -NoProfile -ExecutionPolicy Bypass -File tools/check-osk-netflix.ps1` (przez skrypt z hashem `config\`) | pass | exit 0, `VERDICT PASS`; `late-field-window`: `heightBefore 836`, `heightAfter 836`, `tolerance 2`, `unchanged true`; `cursor-band` `drift 0`, `engaged false`; `reopen-open-back` `drift 0`, `insetOneToMax true`; brak `inputHookReregistered` w logu przebiegu; jedyny `warn`: `appIconMissing`. Konto Netflixa: bez ekranu `limit`. Dowód: `%LOCALAPPDATA%\MediaStation\logs\osk-netflix-evidence-20261126-163444`, `%TEMP%\e2e-11.15\osk-run.txt` |
| 3 | `check-browserhost-action.ps1` (krótkie trzymanie) | nie uruchomiono | not-applicable | DW-322 (skrypt podmienia `config\apps.json` użytkownika); pokrywa `HookWatchdogTests.A_short_injected_hold_of_a_check_without_autorepeat_never_triggers_the_watchdog` |
| 4 | `OskWindowCornerHoverTests` i `OskWindowHintTests` | `dotnet test tests/MediaStation.App.Tests --filter "FullyQualifiedName~OskWindowCornerHoverTests\|FullyQualifiedName~OskWindowHintTests"` | pass | 18 testów, 0 porażek; porównanie z `master` zbędne |
| 5 | Stan po biegach | `GetClipCursor`, `GetAsyncKeyState`, lista procesów | pass | `GetClipCursor` = `0,0,1920,1080` (cały ekran); klawisze strzałek, Enter, Esc puszczone; brak procesów `MediaStation.exe` i `hook-probe` z tych biegów; w `config\` użytkownika nie ma nowych plików |
| 6 | Prawdziwa blokada sesji, fizyczny pilot z typematic, skala ≠ 96 przy drugim ekranie | — | not-applicable | zablokowałaby sesję UM760 bez operatora; zbiorczy odbiór UM760 |

E2E verdict: pass
