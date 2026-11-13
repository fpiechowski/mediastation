---
title: '8.2 InputHub i InputPolicy są podzielone na części tematyczne bez zmiany zachowania'
type: 'refactor'
ticket: '2'
created: '2026-11-13'
status: 'built'
baseline_revision: '5dee169883426a1a3c8a91de931c403bf6e30a0b'
route: 'full'
route_source: 'auto'
risk: 'medium'
review: 'thorough'
review_source: 'pinned'
lenses_ran: ['blind-hunter', 'edge-case-hunter', 'verification-gap', 'intent-alignment']
review_loop_iteration: 0
followup_review_recommended: false
context: []
warnings: ['oversized']
deferred:
  - summary: >-
      Reguła „jeden termin long” i domykanie czekającego long są zapisane dwa razy (InputPolicy.OnKey i GamepadPolicy.PressGamepadButtons/ReleaseGamepadButtons), a InputHolds wystawia mutowalne Held i Pending.
    evidence: |-
      Stan sprzed 8.2 (ten sam podział w OnKey i PressGamepadButtons), przeniesiony bez zmian, bo ticket wymaga braku zmiany zachowania. Kandydat do sweepu 8.11 albo do 8.10 (DW-6), który i tak zmienia oczekujący long.
    location: >-
      src/MediaStation.Core/Input/InputHolds.cs; src/MediaStation.Core/Input/GamepadPolicy.cs; src/MediaStation.Core/Input/InputPolicy.cs
    severity: low
  - summary: >-
      GamepadPoller i RawInputReader wołają XInputGetState i GetRawInputData bez szwu, więc ich maszyny stanów (raport raz na przejście w błąd, cache ścieżek) nie mają testów.
    evidence: |-
      InputHub nie miał testów przed 8.2 (nie jest linkowany do MediaStation.Core.Tests); ticket zabrania zmiany listy testów. Szew w stylu ClipCursorGate pozwoliłby je pokryć.
    location: >-
      src/MediaStation.App/Platform/Input/GamepadPoller.cs; src/MediaStation.App/Platform/Input/RawInputReader.cs
    severity: low
---

<intent-contract>

## Intent

**Problem:** `InputHub` (935 linii) i `InputPolicy` (927 linii) przerosły rolę cienkiego adaptera i czystej polityki (DW-25, retro epic-input A11); epic-osk ma je dalej rozszerzać (tryb `osk`, DW-6).

**Approach:** Czysty refactor bez zmiany zachowania i logów: z `InputHub` wychodzą do osobnych klas polling XInput, wskaźnik z clipem i odczyt Raw Input; z `InputPolicy` mapowanie pada i wspólna siatka trzymań (`repeat`/`long`). Testy InputPolicy dzielone na pliki tej samej klasy `partial`, więc nazwy testów zostają.

## Boundaries & Constraints

**Always:** ta sama kolejność wywołań celu, sondy foreground (`IsManaged`), `TimeProvider`, `InputClock.Normalize`, `Report`, `Enqueue`, `ArmTimer` co dziś; jeden wspólny `InputClock` hooka, myszy i Raw Input; te same instancje `PassDecision`/`NoActions`; publiczne API Core (`InputPolicy`, `InputPolicy.MaxRepeatHoldMs`, `CorrelationWindowMs`, `HomeCoalesceMs`, rekordy zdarzeń) bez zmian; nowe typy `internal sealed`; nowe komentarze po angielsku, istniejące przenoszone bez przepisywania; Release 0 ostrzeżeń.

**Never:** zmiana logiki, nazw testów, wpisów logu, `Orchestrator`, AD-2/AD-9 i innych AD; nowe testy, które zmieniają listę testów; `git add -A`.

## I/O & Edge-Case Matrix

| Scenario | Input / State | Expected Output / Behavior | Error Handling |
|----------|--------------|---------------------------|----------------|
| Lista testów | `dotnet test --list-tests` przed i po | identyczne listy (2938 Core, 17 App) | różnica = HALT |
| Rozmiar plików | `InputHub*`, `InputPolicy*` w repo | każdy ≤ 600 linii | — |
| Home nad zawieszonym shellem | `check-home-s10.ps1 -InjectHome -Targets shell-hung` | kod 0 | `could not run` z powodem = nie dotyczy |

</intent-contract>

## Code Map

- `src/MediaStation.App/Platform/Input/InputHub.cs` -- wątek Input: okno, hooki, timery. Zostaje: cykl życia, `Run`, `CreateMessageWindow`, `InstallHook`, `PumpMessages`, `WindowProc`, `HookCallback`, `MouseHookCallback` (deref `MSLLHOOKSTRUCT` zostaje tu), `OnRoutingChanged`, `OnTimer`, `Enqueue`, `ArmTimer`, `ArmGamepadPoll`, `ReleaseNativeResources`, `Report`.
- Nowy `GamepadPoller.cs` -- `PollGamepad`, `TryReadGamepad`, `BuildGamepadButtons`, `AddGamepadButton`, `MarkGamepadUnavailable` i stan `_gamepadState/_gamepadPolled/_gamepadFaulted/_gamepadButtons`; dostarczanie migawki (`DeliverGamepad`: try/catch, `OnGamepad`, `Enqueue`, `ArmTimer`) przez wywołanie zwrotne huba, raport przez delegat `Report`. `Environment.TickCount64` brany w tym samym miejscu co dziś.
- Nowy `PointerHook.cs` (nazwa wolna; `PointerClip` już jest w Core) -- `PointerStrokeOf`, `SyncClip`, `MeasureClipWindow`, `ApplyClipCursor`, `_clipGate`, `_clipErrorCode`, zwolnienie clipu z `ReleaseNativeResources` (`ForceRelease` + raport).
- Nowy `RawInputReader.cs` -- `RegisterRawInput` (log `rawInputRegistration` bez zmian), `OnRawInput`, `DevicePath`, `CurrentTimeMs`, `_rawBuffer`, `_devicePaths`, `HidConsumerUsagePage`.
- `src/MediaStation.Core/Input/InputPolicy.cs` -- zostaje: klawiatura (`OnKey`), `OnHidConsumer`, `OnPointer`, `OnRawKeyboard`, `OnTimer`, `IsForeign`, `ShouldSwallow`, `RequiresLongPress` (→ `internal static`), korelacja źródła, dopasowanie urządzeń, parsowanie kluczy, rekordy zdarzeń, `RemoteEvidence`, `HidHeld`.
- Nowy `src/MediaStation.Core/Input/InputHolds.cs` -- `_held`, `_pendingLong`, `NextDeadline`, `NewHeldKey`, `IsRepeatable`, `CollectRepeats`, typy `HeldId`, `PendingLong`, `HeldKey` (z prywatnych zagnieżdżonych na `internal`).
- Nowy `src/MediaStation.Core/Input/GamepadPolicy.cs` -- mapowanie pada: `OnGamepad` → `Decide(snapshot)`, `DropGamepadState`, `AdoptGamepadBaseline`, `EmitGamepadHome`, `ReleaseGamepadButtons`, `PressGamepadButtons`, `GamepadProducesActions`, stan `_gamepadMappings/_gamepadHome/_pressed/_gamepadBaseline/_homeEmitted/_gamepadBaselinePending`; `IsForeign` jako `Func<bool>`, żeby sonda była wołana w tej samej chwili.
- `tests/MediaStation.Core.Tests/InputPolicyTests.cs` (1211 linii) -- `public partial class`; sekcje „Long-press OK” i „Repeat” do `InputPolicyTests.LongPressRepeat.cs`, „Korelacja source”, „Własne wstrzyknięcia”, „Wildcard” do `InputPolicyTests.Source.cs`.
- Czytać tylko: `ClipCursorGate.cs`, `InputClock.cs`, `InputTarget.cs`; App kompiluje się w `MediaStation.App` (nowe pliki App z Win32 nie są linkowane do testów, bo `InputHub.cs` też nie jest).

## Tasks & Acceptance

**Execution:**
- [x] `src/MediaStation.App/Platform/Input/GamepadPoller.cs`, `PointerHook.cs`, `RawInputReader.cs`, `InputHub.cs` -- wydzielić trzy klasy i zostawić hub jako właściciela okna, hooków i timerów -- DW-25, ≤ 600 linii
- [x] `src/MediaStation.Core/Input/InputHolds.cs`, `GamepadPolicy.cs`, `InputPolicy.cs` -- wydzielić siatkę trzymań i mapowanie pada; `InputPolicy` deleguje -- DW-25
- [x] `tests/MediaStation.Core.Tests/InputPolicyTests*.cs` -- podział na pliki `partial` bez zmiany treści testów -- dosłowne „żaden plik `InputPolicy*` > 600”

**Acceptance Criteria:**
- Given baseline `5dee169`, when `dotnet test MediaStation.slnx -c Release` po zmianie, then wszystkie testy przechodzą, a posortowana lista `--list-tests` obu projektów jest identyczna z listą przed zmianą.
- Given gałąź ticketu, when `dotnet build MediaStation.slnx -c Release`, then 0 ostrzeżeń i 0 błędów.
- Given repo, when liczę linie plików `InputHub*` i `InputPolicy*`, then każdy ≤ 600.
- Given opublikowany Release na bieżącej maszynie, when `tools/check-home-s10.ps1 -InjectHome -Targets shell-hung`, then kod 0 albo nie dotyczy z nazwanym powodem.

## Implementation Notes

- `InputHub` (513 linii) tworzy w konstruktorze `GamepadPoller(Report, DeliverGamepad)`, `PointerInput(_clock, routing, Report)` i `RawInputReader(target, _clock, registrationTraceLog, Report, Enqueue, ArmTimer)`; jeden `InputClock` huba idzie do hooka klawiatury, `PointerInput` i `RawInputReader`. `DeliverGamepad`, `ArmGamepadPoll`, timery, okno i hooki zostają w hubie; zwolnienie clipu w `ReleaseNativeResources` to `_pointer.ReleaseClip()` w tym samym miejscu kolejności.
- `GamepadPoller` (154), `PointerInput` (153), `RawInputReader` (232): `internal sealed`, istniejące komentarze przeniesione bez zmian; delegaty jako `global::System.Action<...>`, bo w App `Action` jest aliasem kontraktu, a `System` przesłania `MediaStation.App.Platform.System`.
- Core: `InputHolds` (192) trzyma `Held`, `Pending`, `LongPressMs`, `NextDeadline`, `NewHeldKey`, `NewPendingLong` (ten sam `_time.GetUtcNow().AddMilliseconds(longPressMs)` co dwa dotychczasowe miejsca), `IsRepeatable`, `CollectRepeats`; `HeldId`, `PendingLong`, `HeldKey` są `internal` na poziomie przestrzeni nazw (cref `MaxRepeatHoldMs` → `InputPolicy.MaxRepeatHoldMs`). `GamepadPolicy` (253) dostaje `IsForeign` jako `Func<bool>` i zwraca `InputPolicy.PassDecision` (pole `internal`, ta sama instancja); `RequiresLongPress` jest `internal static`. `InputPolicy` (547) zachowuje `ArgumentNullException.ThrowIfNull(snapshot)` i deleguje do `_gamepad.Decide`.
- Testy: `InputPolicyTests.cs` (467), `InputPolicyTests.LongPressRepeat.cs` (370), `InputPolicyTests.Source.cs` (392), klasa `public partial`; treść testów przeniesiona liniami bez zmian (posortowana suma linii różni się od oryginału tylko nagłówkami plików).

- Po przeglądzie (2026-11-13): `PointerHook.cs` przemianowany na `PointerInput.cs` (klasa `PointerInput`), bo klasa nie trzyma hooka; Code Map i Tasks wyżej zostają przy starej nazwie. Dwa przeniesione komentarze poprawione o jedno słowo (`SyncClip`: „ta klasa”, `CollectRepeats`: `Held`).
- Decision (2026-11-13 (auto)): z `InputPolicy` wychodzi też siatka trzymań (`InputHolds`), bo samo mapowanie pada zostawiało ok. 700 linii, a mapowanie pada i klawiatura dzielą `Held` i jeden `Pending`; bez wspólnej klasy `GamepadPolicy` musiałby sięgać do prywatnego stanu `InputPolicy`.

## Plan Change Log

## Review Triage Log

### 2026-11-13 — Review pass
- verdicts: 15 findings — high 0, medium 0, low 13, false 2, maybe-false 0
- findings:
  - `[low]` `[reject]` (blind-hunter) Żywa kontrola nie wykonuje przeniesionego kodu App (pad, clip, Raw Input pilota), a plan nie nazywa tych ścieżek jako niesprawdzonych — prawda: `check-home-s10` idzie przez `HookCallback`; przeniesienie sprawdzone linia po linii w diffie, a poprawka to edycja planu; ryzyko zapisane w Auto Run Result i w `Open` handoffu (odbiór UM760).
  - `[low]` `[patch]` (blind-hunter) Nieaktualne przeniesione komentarze: „ten hub” w `SyncClip`, `_held` w `CollectRepeats` — poprawione jednym słowem („ta klasa”, `Held`).
  - `[low]` `[reject]` (blind-hunter) `GamepadPolicy` i `InputHolds` zależą od `InputPolicy` (`PassDecision`, `RequiresLongPress`, `MaxRepeatHoldMs`) — wszystko `internal` w jednym assembly, żadna reguła nie pęka; poprawka to nowy typ, nie bezpośrednia korekta.
  - `[low]` `[defer]` (blind-hunter) `InputHolds` wystawia mutowalny stan, a reguła „jeden termin long” i domykanie `long` są w dwóch miejscach — tak było przed podziałem (`OnKey` i `PressGamepadButtons`); scalenie zmienia strukturę logiki, poza refactorem bez zmiany zachowania; do `deferred`.
  - `[low]` `[reject]` (blind-hunter) `HeldId`, `PendingLong`, `HeldKey` na poziomie przestrzeni nazw grożą kolizją nazw — dziś brak kolizji (build 0 ostrzeżeń); zagnieżdżenie to zmiana kilku plików, a kolizję zgłosi kompilator.
  - `[low]` `[patch]` (blind-hunter) Nazwa `PointerHook` sugeruje właściciela hooka — przemianowane na `PointerInput` (plik, klasa, użycia w `InputHub`).
  - `[low]` `[reject]` (blind-hunter) Powtórzone typy delegatów `global::System.Action<...>` i pozycyjny `bool` w `_deliver` — kosmetyka; interfejs huba to nowa powierzchnia, nie korekta.
  - `[low]` `[defer]` (blind-hunter) `GamepadPoller` i `RawInputReader` nie mają szwu do testów — `InputHub` nie miał testów przed zmianą, a ticket zabrania nowych testów; do `deferred`.
  - `[false]` `[reject]` (blind-hunter) DW-25 w `deferred-work.md` nie jest domknięty — wpisy zamyka właściciel (`owner: epic-osk`) przy zamknięciu epiki; część o helperze pompy zostaje otwarta i idzie do `Open` handoffu.
  - `[low]` `[reject]` (blind-hunter) Luki dowodów planu (pusty triage log w chwili przeglądu, `oversized`, 3016 vs 2955, listy w `%TEMP%`, opis klasy testów) — 3016 to przypadki `Theory` liczone w przebiegu; pozostałe to edycje planu albo stan sprzed tego wpisu.
  - `[low]` `[reject]` (intent-alignment) Dla App „bez zmiany zachowania” stoi na inspekcji i kompilacji, nie na testach — ten sam stan co pierwszy wiersz; ta sama decyzja.
  - `[low]` `[reject]` (intent-alignment) Plan nazywa tylko zastrzeżenie DW-75, nie pad, pointer z clipem i Raw Input — ta sama grupa co pierwszy wiersz; zapis w Auto Run Result.
  - `[low]` `[reject]` (intent-alignment) Wydzielenie `InputHolds` bez datowanej decyzji `(auto)` — poprawka to edycja planu; decyzja dopisana w Implementation Notes i Auto Run Result.
  - `[low]` `[patch]` (intent-alignment) Komentarz `CollectRepeats` mówi o `_held` — ta sama poprawka co drugi wiersz.
  - `[false]` `[reject]` (intent-alignment) Bramka 600 linii nie obejmuje nowych klas — nowe pliki mają 153–253 linie, a `verify` nazywa tylko `InputHub*`/`InputPolicy*`.
- edge-case-hunter: 0 znalezisk; verification-gap: 0 znalezisk.

## Design Notes

- Decision (2026-11-13 (auto)): z `InputHub` wychodzi też odczyt Raw Input, bo sam pad i wskaźnik zostawiają ok. 680 linii, a `verify` wymaga ≤ 600; ten sam podział tematyczny co DW-25.
- Decision (2026-11-13 (auto)): osobne klasy, nie `partial`, bo DW-25 i A11 mówią „wydzielić”; tylko testy są `partial`, bo ich nazwy (klasa + metoda) muszą zostać.
- Decision (2026-11-13 (auto)): `InputPolicyTests.cs` (1211 linii) liczy się do „plików `InputPolicy*`” w dosłownym czytaniu `verify`; podział `partial` jest tani i nie zmienia nazw.
- Kod 0 `check-home-s10 -Targets shell-hung` dowodzi tylko Home nad zawieszonym shellem (DW-187); Home nad obcym oknem (`edge`, `moonlight`, `desktop`) nie da się wstrzyknąć z klawiatury (DW-75) i sprawdza go odbiór epiki na UM760 pilotem.

## Verification

Maszyna: UM760 (`MEDIASTATION`, płyta `F7BSI`, `EliteMini Series`), sprawdzone 2026-11-13.

Baseline (`5dee169`): Release 0 ostrzeżeń; `dotnet test`: 3016 przeszło, 0 nie; `--list-tests`: 2938 (Core) i 17 (App), listy w `%TEMP%\b82\before-*.txt` (poza repo).

**Commands:**
- `dotnet build MediaStation.slnx -c Release` -- expected: 0 ostrzeżeń, 0 błędów
- `dotnet test MediaStation.slnx -c Release` -- expected: 0 niepowodzeń
- `dotnet test <projekt> -c Release --no-build --list-tests` dla obu projektów, sort, diff z baseline -- expected: brak różnic
- `git ls-files | grep -E "InputHub|InputPolicy" | xargs wc -l` -- expected: każdy ≤ 600
- `dotnet publish src/MediaStation.App -c Release` i `powershell -NoProfile -ExecutionPolicy Bypass -File tools/check-home-s10.ps1 -InjectHome -Targets shell-hung` -- expected: kod 0 (albo nie dotyczy z powodem)

**Wyniki (2026-11-13, ran on UM760):**
- `dotnet build MediaStation.slnx -c Release`: 0 ostrzeżeń, 0 błędów.
- `dotnet test MediaStation.slnx -c Release`: 3016 przeszło, 0 nie (jak baseline).
- `--list-tests` po zmianie: 2938 (Core) i 17 (App); posortowane listy identyczne z `%TEMP%\b82\before-*.txt` (`diff` pusty; listy po zmianie w `%TEMP%\b82\after-*.txt`).
- Linie plików `InputHub*`/`InputPolicy*`: `InputHub.cs` 513, `InputHubRoutingPort.cs` 103, `InputHubError.cs` 38, `InputPolicy.cs` 547, `InputHubRoutingPortTests.cs` 167, `InputPolicyTests.cs` 467, `InputPolicyTests.LongPressRepeat.cs` 370, `InputPolicyTests.Source.cs` 392 — każdy ≤ 600.
- `check-home-s10.ps1` szuka exe w `win-x64\publish`, więc publikacja to `dotnet publish src/MediaStation.App -c Release -r win-x64 --self-contained` (sam `-c Release` daje `publish\` bez RID). Dwa przebiegi `-InjectHome -Targets shell-hung`: shell hung 4/4, shell on top 4/4, `OK`, kod 0; log aplikacji z dnia: 16 `action` (2 × 8), 0 `inputHubError`.

**Wyniki po poprawkach przeglądu (2026-11-13, ran on UM760):**
- `dotnet build MediaStation.slnx -c Release`: 0 ostrzeżeń, 0 błędów.
- `dotnet test MediaStation.slnx -c Release`: 3016 przeszło, 0 nie (2938 + 17 w `--list-tests`; różnica to przypadki `Theory` liczone w przebiegu).
- `--list-tests`: posortowane listy obu projektów identyczne z baseline (`diff -q` bez różnic).
- Linie plików `InputHub*`/`InputPolicy*` bez zmian względem wyników wyżej, każdy ≤ 600 (największy `InputPolicy.cs`, 547).
- `dotnet publish src/MediaStation.App -c Release -r win-x64 --self-contained`, potem dwa przebiegi `tools/check-home-s10.ps1 -InjectHome -Targets shell-hung`: shell hung 4/4, shell on top 4/4, `OK`, kod 0 (`check-home-s10-20261113-152024.log` w katalogu logów); log aplikacji z dnia: 0 `inputHubError`.
- Kod 0 dowodzi tylko Home nad zawieszonym shellem (DW-187); Home nad obcym oknem sprawdza odbiór epiki na UM760 pilotem (DW-75).

## Auto Run Result

- Status: `built` (2026-11-13, ran on UM760 `MEDIASTATION` / `F7BSI` / `EliteMini Series`).
- Zmiana: czysty refactor DW-25. `InputHub` 935 → 513 linii: polling XInput (`GamepadPoller`), wskaźnik z clipem (`PointerInput`) i odczyt Raw Input (`RawInputReader`) w osobnych klasach `internal sealed`; hub zostaje właścicielem okna, hooków, timerów i raportu błędów. `InputPolicy` 927 → 547 linii: mapowanie pada (`GamepadPolicy`) i wspólna siatka trzymań `repeat`/`long` (`InputHolds`). Publiczne API Core, logi i kolejność wywołań bez zmian. `InputPolicyTests` podzielone na trzy pliki `partial`, nazwy testów te same.
- Pliki:
  - `src/MediaStation.App/Platform/Input/InputHub.cs` — hub deleguje do trzech nowych klas.
  - `src/MediaStation.App/Platform/Input/GamepadPoller.cs` — nowy: odczyt XInput i migawki pada.
  - `src/MediaStation.App/Platform/Input/PointerInput.cs` — nowy: `MSLLHOOKSTRUCT` → `PointerStroke` i clip kursora.
  - `src/MediaStation.App/Platform/Input/RawInputReader.cs` — nowy: rejestracja HID Consumer i `WM_INPUT`.
  - `src/MediaStation.Core/Input/InputPolicy.cs` — klawiatura, HID, wskaźnik, timer; deleguje pad i siatkę.
  - `src/MediaStation.Core/Input/InputHolds.cs` — nowy: `Held`, `Pending`, `NextDeadline`, siatka `repeat`, typy `HeldId`/`PendingLong`/`HeldKey`.
  - `src/MediaStation.Core/Input/GamepadPolicy.cs` — nowy: mapowanie pada.
  - `tests/MediaStation.Core.Tests/InputPolicyTests.cs`, `InputPolicyTests.LongPressRepeat.cs`, `InputPolicyTests.Source.cs` — ta sama klasa `partial`, treść testów przeniesiona dosłownie.
- Decyzje `(auto)` z 2026-11-13: Raw Input wychodzi z `InputHub` (budżet 600 linii); osobne klasy zamiast `partial` w kodzie produkcyjnym; `InputPolicyTests.cs` dzielony, bo w dosłownym czytaniu `verify` jest plikiem `InputPolicy*`; `InputHolds` wydzielony, bo pad i klawiatura dzielą stan trzymań; `PointerHook` → `PointerInput` po przeglądzie.
- Przegląd (thorough; blind-hunter, edge-case-hunter, verification-gap, intent-alignment): 15 znalezisk; poprawki: 2 wpisy (`low`: nieaktualne komentarze, nazwa `PointerInput`); odroczone: 2 (`low`, w `deferred`); odrzucone: 11 (powody w Review Triage Log), z tego 2 `false`.
- Follow-up review: `false` — poprawione tylko wpisy `low` (0 `high`, 0 `medium`).
- Weryfikacja: build Release 0 ostrzeżeń; `dotnet test` 3016/3016; listy testów identyczne z baseline; pliki `InputHub*`/`InputPolicy*` ≤ 600; `check-home-s10 -InjectHome -Targets shell-hung` kod 0 (dwa razy przed przeglądem, dwa razy po poprawkach).
- Ryzyka resztkowe: przeniesiony kod App (pad XInput, `ClipCursor` w trybie `osk`, `WM_INPUT` pilota) nie ma testów automatycznych i nie jest wykonywany przez `check-home-s10`; przeniesienie sprawdzone inspekcją diffu linia po linii i kompilacją. Pad, clip i Home/Back pilota przez HID Consumer sprawdza odbiór epiki na UM760.
- Rejestr: oba odroczenia (low) wpisane jako DW-223 (reguła `long` w dwóch miejscach) i DW-224 (brak szwu testów `GamepadPoller`/`RawInputReader`) w `deferred-work.md`.
