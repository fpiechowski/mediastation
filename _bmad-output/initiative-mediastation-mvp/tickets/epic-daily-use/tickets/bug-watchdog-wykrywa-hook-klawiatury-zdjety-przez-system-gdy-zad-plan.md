---
title: 'Watchdog wykrywa hook klawiatury zdjęty przez system, gdy żaden klawisz nie jest trzymany (DW-333)'
type: bugfix
ticket: '6'
created: '2026-11-29'
status: built
baseline_revision: 'aad4f37281d27ff82fe9f5e32ce264003d17fce7'
route: full
route_source: pinned
risk: medium
review: thorough
review_source: pinned
lenses_ran: [blind-hunter, edge-case-hunter, verification-gap, intent-alignment]
review_loop_iteration: 0
followup_review_recommended: false
context: []
warnings: [oversized]
deferred: []
---

<intent-contract>

## Intent

**Problem:** `HookWatchdog.Tick` rejestruje hooki ponownie tylko przy cichym trzymaniu (`silentHold`). System zdejmuje hook LL po cichu, gdy callback przekroczy `LowLevelHooksTimeout`; gdy wtedy żaden klawisz nie jest trzymany, nic nie ciszeje i pilot nie daje Actions do końca procesu (DW-333).

**Approach:** Decyzja (5) wpisu 14.1 w AD-8 („Watchdog hooka”, „Odświeżenie”), wiążąca: watchdog rejestruje oba hooki ponownie bez warunku, gdy od ostatniej rejestracji minęło `HookRefreshMs` = 10 000 ms, tą samą `ReinstallHooks` (nowy hook przed zdjęciem starego), bez `ResetHookState` i bez wpisu logu przy sukcesie. Porażka nowego hooka daje `inputHubError` raz na przejście w porażkę. Ciche trzymanie działa jak dziś.

## Boundaries & Constraints

**Always:** `ReinstallHooks` jest jedyną drogą ponownej rejestracji; nowy hook stoi przed zdjęciem starego, w jednym handlerze `WM_TIMER` na wątku Input, nigdy w callbacku. Odświeżenie biegnie także przy trzymanym klawiszu albo przycisku myszy i nie zmienia stanu wejścia (bez `ResetHookState`). `silentHold` dalej woła `ResetHookState` i pisze jeden `warn` `inputHookReregistered {reason: silentHold, keyboardHook, mouseHook}`. Watchdog nie emituje Actions i nie rzuca wyjątków. Testy na prawdziwym `InputPolicy`, `FakeTimeProvider` i fałszywej rejestracji. Kod i komentarze po angielsku. CRLF w każdym zmienianym pliku, który go ma.

**Never:** Bez zmian w supervisorze (`src/MediaStation.Core/Supervise/`, `src/MediaStation.App/Supervise/`) i w `CompositionRoot.cs` (biegnie równolegle 14.3). Bez zmian `InputPolicy`, `InputHolds`, `IInputTarget` i `HookSilenceMs`. Bez testu żywotności przez `SendInput`, bez `GetLastInputInfo`, bez wykrycia zastoju wątku z odstępu ticków (odrzucone w AD-8). Bez wpisu logu przy udanym odświeżeniu. Bez zmian architektury. Bez uruchamiania aplikacji, Edge i żywych kontroli; bez testów `Category=Desktop`.

## I/O & Edge-Case Matrix

| Scenario | Input / State | Expected Output / Behavior | Error Handling |
|----------|--------------|---------------------------|----------------|
| Hook zdjęty, nic nie trzymane | brak trzymanego klawisza; od ostatniej rejestracji 10 000 ms | `Tick` woła rejestrację raz; bez `ResetHookState`, bez wpisu logu; następny klawisz daje `press` | brak |
| Przed terminem | od ostatniej rejestracji 9 999 ms | `Tick` nic nie robi | brak |
| Kolejne okresy | 30 s ticków co 500 ms, nic nie trzymane | 3 rejestracje, każda 10 000 ms po poprzedniej | brak |
| Trzymana strzałka przy odświeżeniu | strzałka wciśnięta 1 s przed terminem, autorepeat | rejestracja w terminie; wpis klawisza zostaje: `OnTimer` dalej daje `repeat`, key-up bez dodatkowego `press` | brak |
| Ciche trzymanie | wpis klawisza bez zdarzenia hooka > `HookSilenceMs` | jak dziś: rejestracja, `ResetHookState`, jeden `warn` z `reason: silentHold`; termin odświeżenia liczy się od tej rejestracji | brak |
| Ciche trzymanie i termin w tym samym ticku | oba warunki naraz | jedna rejestracja (`silentHold`), nie dwie | brak |
| Nowy hook zawodzi co okres | rejestracja daje `keyboardHook: false` z kodem Win32 przy każdej próbie | jeden raport `inputHubError {keyboardHook, kod}` przy pierwszej porażce; kolejne porażki bez raportu; próba co 10 s, nie co tick | po sukcesie następna porażka znów daje jeden raport |
| Hook myszy zawiódł przy starcie | `InstallHook` zgłosił `mouseHook`; odświeżenie dalej zawodzi | bez drugiego raportu `mouseHook` | gdy odświeżenie się uda, hook myszy działa |
| Rejestracja rzuca wyjątek | delegat rzuca | raport `hookCallback` jak dziś; bez wyjątku z `Tick` | następna próba po 10 000 ms |

</intent-contract>

## Code Map

- `src/MediaStation.App/Platform/Input/HookWatchdog.cs` -- `HookReregistration(bool KeyboardHook, bool MouseHook)` (l. 11), `SilentHoldReason` (l. 24), `Tick` (l. 57–73: dziś tylko `IsKeyboardHoldSilent`), `Reregister(reason)` (l. 79–113: rejestracja, `ResetHookState`, `warn`). Tu: stała `HookRefreshMs`, czas ostatniej rejestracji z `_time`, stan porażki każdego hooka i raport na przejście. Plik linkowany do `tests/MediaStation.Core.Tests` (csproj l. 51) i `tests/MediaStation.App.Tests` (csproj l. 76), bez Win32.
- `src/MediaStation.App/Platform/Input/InputHub.cs` -- `ReinstallHooks` (l. 262–301) dziś sam woła `Report(KeyboardHook|MouseHook, GetLastWin32Error())` przy każdej porażce; `InstallHook` (l. 303–325) raportuje porażkę hooka myszy przy starcie; `Run` (l. 186–195) uzbraja watchdog po hooku; `WindowProc` (l. 365–370) woła `_watchdog.Tick()` i `ArmTimer()`; komentarz klasy (l. 27–28) i `HookWatchdogPeriodMs` (l. 52–53) opisują tylko DW-6.
- `src/MediaStation.Core/Input/InputHubError.cs` -- `InputHubOperations.KeyboardHook`, `MouseHook`, `HookCallback`; tylko do odczytu.
- `src/MediaStation.Core/Input/InputPolicy.cs:101,108,289-292` -- `MaxRepeatHoldMs` = 60 000, `HookSilenceMs` = 3000, `IsKeyboardHoldSilent`; tylko do odczytu.
- `src/MediaStation.Core/Input/InputTarget.cs:49-58` -- `IInputTarget.IsKeyboardHoldSilent`, `ResetHookState`; bez zmian.
- `tests/MediaStation.Core.Tests/HookWatchdogTests.cs` -- `Rig` (prawdziwy `InputPolicy`, `FakeTimeProvider` od `T0`, licznik `Calls`, `RecordingLog`, `Reports`), `Config()` (tylko `0x28` → `Down`), `Down`/`Up`. Test `An_arrow_held_with_autorepeat_for_ten_seconds_...` tyka do ok. 9 900 ms od `T0` i sprawdza `Calls == 0`: po zmianie ma sprawdzać brak wpisu `silentHold` (rejestracja w terminie jest poprawna).
- `tools/inject-foreign-input.ps1:26` -- żywa kontrola oczekuje `inputHookReregistered {reason: silentHold}`; odświeżenie nie pisze wpisu, więc bez zmian.
- `_bmad-output/initiative-mediastation-mvp/deferred-work.md:3673-3684` -- DW-333 (CRLF).

## Tasks & Acceptance

**Execution:**
- [x] `src/MediaStation.App/Platform/Input/HookWatchdog.cs` -- (a) `HookReregistration` dostaje opcjonalne kody Win32 porażki (`KeyboardError`, `MouseError`, domyślnie `null`), żeby istniejące `new HookReregistration(true, true)` się kompilowały; (b) `internal const int HookRefreshMs = 10_000` z komentarzem AD-8/DW-333; (c) `Installed(HookReregistration)` woła hub po `InstallHook`: zapisuje czas rejestracji i stan porażki (bez raportu, start raportuje `InstallHook`); bez wywołania czas startowy to chwila konstrukcji; (d) `Tick`: najpierw ciche trzymanie jak dziś; inaczej, gdy `now - ostatnia rejestracja >= HookRefreshMs`, odświeżenie: rejestracja bez `ResetHookState` i bez wpisu; (e) każda próba (sukces, porażka, wyjątek) przesuwa czas ostatniej rejestracji; (f) raport `KeyboardHook`/`MouseHook` z kodem tylko przy przejściu z „działa” w „zawodzi”, dla obu powodów -- jedno miejsce reguły, testowalne bez Win32.
- [x] `src/MediaStation.App/Platform/Input/InputHub.cs` -- `ReinstallHooks` nie raportuje, tylko zwraca kody z `Marshal.GetLastWin32Error()` w `HookReregistration`; `Run` po udanym `InstallHook` woła `_watchdog.Installed(new HookReregistration(true, !_mouseHook.IsNull))`; komentarz klasy i `HookWatchdogPeriodMs` mówią o odświeżeniu (DW-333) -- kolejność „nowy przed starym” bez zmian.
- [x] `tests/MediaStation.Core.Tests/HookWatchdogTests.cs` -- nowe testy wierszy macierzy: hook zdjęty bez trzymanego klawisza → rejestracja po `HookRefreshMs`, nie wcześniej, bez wpisu, `press` na następnym key-down (pada przed poprawką: `Calls == 0`); kolejne okresy; trzymana strzałka przez odświeżenie zachowuje `repeat`; `silentHold` daje powód `silentHold` i przesuwa termin; jedna rejestracja przy obu warunkach; porażka co okres → jeden raport, po sukcesie znów jeden; `Installed` z `mouseHook: false` → bez drugiego raportu; wyjątek → `hookCallback` i próba dopiero po 10 000 ms. Popraw test autorepeatu z Code Map.
- [x] `_bmad-output/initiative-mediastation-mvp/deferred-work.md` -- DW-333: `status: done 2026-11-29`, `resolution:` (droga AD-8, commit), linia `Update 2026-11-29 (auto)` (maszyna; żywy hook zdjęty przez system sprawdza odbiór epiki na UM760); tylko CRLF, `git diff --stat` pokazuje kilka linii.

**Acceptance Criteria:**
- Given system zdjął hook, a żaden klawisz nie jest trzymany, when mija `HookRefreshMs` + jeden okres watchdoga (500 ms), then watchdog zarejestrował hooki przez `ReinstallHooks` i następny klawisz daje Action; test pada na kodzie przed poprawką.
- Given ciche trzymanie > `HookSilenceMs`, when watchdog tyka, then wpis `inputHookReregistered` ma `reason: silentHold`, a stan jest zresetowany jak dziś (istniejące testy zielone).
- Given odświeżenie przy trzymanym klawiszu, when przychodzi key-up, then wejście zachowuje się jak bez odświeżenia (bez zgubionego `repeat`, bez dodatkowego `press`); po `silentHold` nie zostaje trzymany klawisz ani czekający `long`.
- Given nowy hook zawodzi przy każdej próbie, when mija 60 s, then log ma jeden `inputHubError` tej operacji, nie po jednym na próbę.
- Given `dotnet test --filter "Category!=Desktop"`, when biegnie raz, then wszystko zielone (znany flake DW-348 porównaj z `master`).

## Implementation Notes

- Zrobione 2026-11-29 (auto), Dev 14.6, na UM760 (MEDIASTATION, F7BSI, EliteMini Series). Baza `aad4f37281d27ff82fe9f5e32ce264003d17fce7`.
- `HookWatchdog.cs`: `HookReregistration` dostał opcjonalne `KeyboardError` i `MouseError`; stała `HookRefreshMs` = 10 000; `Installed(HookReregistration)` zapisuje czas startowej rejestracji i stan porażki; `Tick` robi najpierw ciche trzymanie (`Reregister("silentHold")`, jedna rejestracja), inaczej odświeżenie, gdy od ostatniej próby minęło `HookRefreshMs`; jedna prywatna `RegisterHooks()` obsługuje oba powody (czas próby, wyjątek delegata jako `hookCallback`, raport `KeyboardHook`/`MouseHook` z kodem tylko przy przejściu w porażkę).
- `InputHub.cs`: `ReinstallHooks` nie raportuje, tylko zwraca kody Win32 w `HookReregistration` (nowy hook nadal przed zdjęciem starego); `Run` woła `_watchdog.Installed(new HookReregistration(true, !_mouseHook.IsNull))` po udanym `InstallHook`; komentarze klasy i `HookWatchdogPeriodMs` opisują odświeżenie.
- `HookWatchdogTests.cs`: `Rig` dostał `RegistrationTimes` i `RunTicks`; test autorepeatu przez 10 s sprawdza brak wpisu `inputHookReregistered` i brak raportów (rejestracja w terminie jest poprawna); 10 nowych testów (wiersze macierzy plus trzy z przeglądu, niżej).
- Decyzja (2026-11-29 (auto), Dev 14.6): poprawki z przeglądu (trzy, wszystkie `low`) w drugim commicie: odświeżenie nie zależy od celu (wyjątek `IsKeyboardHoldSilent` jest raportem `hookCallback`, a `Tick` idzie dalej do odświeżenia); krok zegara wstecz (różnica ujemna) liczy się jak termin, więc okres nie czeka, aż zegar nadgoni; test raportu „raz na przejście” także na drodze `silentHold`.
- Bez zmian: supervisor, `CompositionRoot.cs`, `InputPolicy`, `InputHolds`, `IInputTarget`, `HookSilenceMs`. Rejestr `deferred-work.md` (DW-333) zapisany z CRLF, `git diff --stat`: 3 wstawienia, 1 usunięcie.

## Plan Change Log

## Review Triage Log

### 2026-11-29 — Review pass
- verdicts: 18 findings (rows; a finding that two or three lenses reported shares one row) — high 0, medium 0, low 14, false 4, maybe-false 0
- lenses: blind-hunter, edge-case-hunter, verification-gap, intent-alignment; 3 rows routed `patch`, 15 rejected with a reason, none deferred
- findings:
  - `[low]` `patch` blind: refresh deadline uses wall-clock time, a backward clock step stalls the refresh — `Tick` read `now - last` as negative until the clock caught up; fixed: a negative difference counts as due (`sinceLast < 0`), test `A_clock_that_stepped_back_...`.
  - `[low]` `patch` blind, edge, gap: a throwing target starves the refresh — `Tick` returned from the catch before the refresh check; fixed: the catch reports and `Tick` goes on to the refresh, test `A_target_that_throws_does_not_stop_the_refresh`.
  - `[low]` `patch` blind: untested path, silent-hold registration with a failing new hook — added `A_silent_hold_registration_with_a_failing_new_hook_reports_once_per_change_to_failing`. The other untested paths blind lists (both hooks failing at once, `Installed` with `KeyboardHook=false`, a null code) run the same `ReportTransition` code that the new tests already cover.
  - `[false]` `reject` edge, edge-claim: `_report` throws inside the refresh and `Tick` throws — the only `_report` in production is `InputHub.Report`, which catches everything in `ReportError`; the silent-hold path and the old `Tick` catch call `_report` the same way.
  - `[low]` `reject` edge: `hookCallback` report of a throwing delegate every 10 s, not once — the plan's matrix row and Design Notes keep this report on every try "jak dziś"; a P/Invoke delegate does not throw, so it is a program-error path.
  - `[false]` `reject` edge: a changed Win32 code is not reported again — the matrix row says consecutive failures give no report (once per change to failing).
  - `[low]` `reject` edge: `UnhookWindowsHookEx` result ignored for an old hook the system removed — the call is unchanged from before this ticket and a `false` for a dropped hook is expected.
  - `[false]` `reject` edge (claim), blind: DW-333 register not in the diff — the register is a separate task of the plan, done in the finalization commit, after the reviewed `src` and `tests` diff.
  - `[low]` `reject` blind: a failed new hook counts as failing while the old one may still work — by AD-8 the report is once per change to failing; the next try (every 10 s) clears the state when the new hook is in place.
  - `[low]` `reject` blind: no diagnostic trace of the refresh — AD-8 decision (5) says no log entry on success (10 s noise); the plan's Design Notes say so.
  - `[low]` `reject` blind: tests hard-code the 500 ms period and `elapsed % 495 < 33` — test-only, the period is private to the hub, a fix adds surface.
  - `[low]` `reject` blind, intent-alignment: the autorepeat test lost `Calls == 0` — the plan's task says to change it to "no `silentHold` entry"; a registration at the refresh is correct.
  - `[low]` `reject` blind: no documentation update (AD-8, DW-333, ticket notes) — AD-8 was written by 14.1; the DW-333 and plan updates are in this build's finalization.
  - `[low]` `reject` gap, intent-alignment: nothing tests the `InputHub` wiring (`Installed`, `ReinstallHooks` codes, `WM_TIMER` to `Tick`) — it needs real Win32 hooks, which the Desktop trait and `live checks off` exclude; the live hook goes to the epic acceptance on UM760. The keyboard value `true` passed to `Installed` is right: a keyboard hook failure ends the Input thread before that line.
  - `[false]` `reject` intent-alignment: the refresh writes no `inputHookReregistered` entry and adds no new reason, against the ticket text of criterion 1 — the AD-8 rule is binding and the ticket lead accepted this in the plan's Design Notes and in the brief (2026-11-29 (auto)).
  - `[low]` `reject` intent-alignment: the test "next key gives a press" does not depend on the registration (the policy is separate) — the proof of the refresh is the fake registration call counter; the live case is `not-applicable` (`live checks off`).
  - `[low]` `reject` intent-alignment: the new refresh tests fail on the old code at compile time (`HookRefreshMs`, `RegistrationTimes`) — a red test either way; the behaviour "the old code did nothing here" is in the test comment.
  - `[low]` `reject` intent-alignment: failure reporting on the silent-hold path is once per change, not on every try — it follows decision (5) of AD-8; now covered by the new silent-hold test.


## Design Notes

- Decision (2026-11-29 (auto), Plan 14.6, ran on UM760 (MEDIASTATION, F7BSI, EliteMini Series)): udane odświeżenie nie pisze `inputHookReregistered`. Kryterium 1 i `verify` ticketu żądają wpisu „z nowym powodem”, ale decyzja (5) w AD-8 i plan 14.1 mówią „bez wpisu przy sukcesie” (wpis co 10 s to szum w logu), a brief nazywa tę decyzję wiążącą. Dowód odświeżenia to licznik wywołań fałszywej rejestracji w `HookWatchdogTests`. Reguła architektury się nie zmienia, więc to nie jest `blocked`.
- Decision (2026-11-29 (auto), Plan 14.6): kryterium 3 ticketu (test żywotności ze znacznikiem `InjectionMarker`) nie dotyczy: decyzja (5) wybrała okresową ponowną rejestrację, a test żywotności przez `SendInput` AD-8 odrzuca.
- Decision (2026-11-29 (auto), Plan 14.6): „raz na przejście w porażkę” (AD-8) należy do watchdoga, nie do `ReinstallHooks`: przy próbie co 10 s raport z huba przy każdej porażce dawałby wpis co 10 s, a watchdog jest testowalny bez Win32. Stan startowy podaje hub przez `Installed`, więc porażka hooka myszy przy starcie nie daje drugiego raportu przy pierwszym odświeżeniu. Wyjątek delegata zostaje raportem `hookCallback` przy każdej próbie jak dziś (P/Invoke nie rzuca; to ścieżka błędu programu).
- Decision (2026-11-29 (auto), Plan 14.6): termin liczy się od ostatniej próby rejestracji z dowolnego powodu (start, `silentHold`, odświeżenie), także nieudanej. Zawodzący hook dostaje więc próbę co 10 s, a nie co 500 ms. Najpóźniej po `HookRefreshMs` + 500 ms hook działa znów, jak mówi AD-8.

## Verification

**Commands:**
- `dotnet build MediaStation.slnx` -- expected: kod 0.
- `dotnet test MediaStation.slnx --filter "Category!=Desktop"` -- expected: kod 0, raz, wynik do pliku logu; nowe testy w `HookWatchdogTests` zielone; każdy czerwony test nazwany tu.
- `git diff --stat -- _bmad-output/initiative-mediastation-mvp/deferred-work.md` -- expected: kilka linii, nie cały plik (CRLF).

**Live (not-applicable: live checks off):**
- Żywy hook zdjęty przez system (callback dłuższy niż `LowLevelHooksTimeout`) i pilot po 10 s na UM760 -- `not-applicable`, powód `live checks off`; idzie do odbioru epiki na UM760.
- `tools/inject-foreign-input.ps1` (ciche trzymanie na żywo) -- `not-applicable`, powód `live checks off`.

Dev zapisuje tu każde polecenie z kodem wyjścia i commitem.

**Zapis przebiegu (Dev 14.6, 2026-11-29 (auto), UM760: MEDIASTATION, F7BSI, EliteMini Series):**
- `git merge-base --is-ancestor aad4f37281d27ff82fe9f5e32ce264003d17fce7 HEAD` -- kod 0 (HEAD `3af070e2`).
- `dotnet build MediaStation.slnx` -- kod 0, 0 błędów, 10 ostrzeżeń (żadne w `HookWatchdog.cs`, `InputHub.cs` ani `HookWatchdogTests.cs`); na drzewie z zatwierdzoną zmianą `bef725ed` i na `6e41a377` (po poprawkach z przeglądu). Log: `%TEMP%\14.6-build.log`, `%TEMP%\14.6-build2.log`.
- `dotnet test MediaStation.slnx --filter "Category!=Desktop"` -- kod 0, 5463 testy zielone na drzewie `bef725ed`; po poprawkach z przeglądu ponownie, jeden raz: kod 0, 5466 testów zielonych, 0 czerwonych, 0 pominiętych, na `6e41a377`. Logi: `%TEMP%\14.6-test.log`, `%TEMP%\14.6-test2.log`. Czerwonych testów brak (DW-348 się nie pojawił).
- `dotnet test tests/MediaStation.Core.Tests --filter "FullyQualifiedName~HookWatchdogTests"` -- kod 0, 21 testów zielonych na `6e41a377` (przebiegi pośrednie przy pracy).
- `git diff --stat -- _bmad-output/initiative-mediastation-mvp/deferred-work.md` -- 3 wstawienia, 1 usunięcie (CRLF zachowane), na drzewie po `6e41a377`.
- Audyt macierzy: każdy wiersz ma test, który się wykonał i przeszedł: hook zdjęty (`A_hook_the_system_removed_...`), przed terminem (ta sama metoda, 9 999 ms), kolejne okresy (`An_idle_half_minute_...`), trzymana strzałka (`A_held_arrow_through_the_refresh_...`), ciche trzymanie (`A_silent_hold_registers_with_the_silentHold_reason_...`), oba warunki w jednym ticku (`A_silent_hold_that_is_due_for_the_refresh_too_...`), nowy hook zawodzi co okres (`A_new_hook_that_fails_every_period_...`), hook myszy z porażką przy starcie (`A_mouse_hook_that_failed_at_the_start_...`), rejestracja rzuca wyjątek (`A_refresh_that_throws_...`).
- Live (not-applicable: live checks off): żywy hook zdjęty przez system i `tools/inject-foreign-input.ps1` -- `not-applicable`, powód `live checks off`; idą do odbioru epiki na UM760.

## Auto Run Result

- Status: `ready-for-dev` (HALT po planowaniu, zgodnie z wywołaniem `14.6 full. Halt after planning.`). Ran on UM760 (MEDIASTATION, F7BSI, EliteMini Series), 2026-11-29.
- Baza: `git merge-base --is-ancestor aad4f37281d27ff82fe9f5e32ce264003d17fce7 HEAD` → kod 0; gałąź `ticket/14.6-watchdog-wykrywa-hook-klawiatury-zdjety-przez`, drzewo czyste przed planem.
- Render skilla: `_bmad/scripts/render_skill.py` → `[WinError 5]` przy rename; powtórzony przez `tools/render-skill-retry.py` (AGENTS.md) → kod 0.
- `tickets.py find 14.6` bez folderu → „no active initiative”; z folderem `epic-daily-use` → kod 0.
- Planowanie bez buildów i testów; bez subagentów.

### Wynik budowy (Dev 14.6, 2026-11-29 (auto), UM760: MEDIASTATION, F7BSI, EliteMini Series)

- Status: `built`.
- Zmiana: watchdog rejestruje oba hooki ponownie co `HookRefreshMs` = 10 000 ms przez `ReinstallHooks` (nowy hook przed zdjęciem starego), bez warunku, bez `ResetHookState` i bez wpisu logu przy sukcesie. Ciche trzymanie działa jak dziś. Porażka nowego hooka daje jeden raport na przejście w porażkę.
- Pliki: `src/MediaStation.App/Platform/Input/HookWatchdog.cs` (odświeżenie, stan porażki, `Installed`); `src/MediaStation.App/Platform/Input/InputHub.cs` (`ReinstallHooks` zwraca kody Win32, `Run` woła `Installed`, komentarze); `tests/MediaStation.Core.Tests/HookWatchdogTests.cs` (testy macierzy i poprawek); `deferred-work.md` (DW-333 `done`, `resolution`, `Update`).
- Commity: `bef725ed51509ab48f9bd59a97cd393de3aaff3d` (zmiana i testy), `6e41a37776595f0313e467d902a189f1f5d8adc4` (poprawki z przeglądu); rejestr i plan w commicie końcowym tego etapu.
- Przegląd (4 soczewki, `thorough`): 3 poprawki (wszystkie `low`): odświeżenie nie zależy od celu, który rzuca; krok zegara wstecz; test raportu na drodze `silentHold`. Odroczone: brak. Odrzucone: wszystkie pozostałe wiersze `Review Triage Log` z zapisanym powodem.
- Zalecenie przeglądu uzupełniającego: `false` (3 poprawki `low`, brak `high`, brak dwóch `medium`).
- Weryfikacja: build kod 0; `dotnet test --filter "Category!=Desktop"` kod 0, 5466 zielonych; live `not-applicable` (`live checks off`). Szczegóły w `## Verification`.
- Ryzyka resztkowe: (1) hak zdjęty przez system działa tylko na żywo: sprawdza go odbiór epiki na UM760. (2) Opakowanie Win32 (`InputHub.ReinstallHooks`, `Installed`, `WM_TIMER` do `Tick`) nie ma testu bez prawdziwych hooków. (3) Nowy hook jest zakładany co 10 s, więc przez ułamek ms oba hooki żyją naraz; kolejność „nowy przed starym” jest bez zmian, a callback tylko kolejkuje Actions.
- Odchylenia od wpisu (decyzje (auto) w `## Design Notes`): udane odświeżenie nie pisze `inputHookReregistered`; kryterium 3 (test żywotności) nie dotyczy.
