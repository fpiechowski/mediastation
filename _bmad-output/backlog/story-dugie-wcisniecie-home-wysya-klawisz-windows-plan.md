---
title: 'Długie wciśnięcie Home wysyła klawisz Windows'
type: feature
ticket: 29
created: '2026-12-03'
status: built
baseline_revision: '7ba30d70ab6be2f07024d72d56a906c7e465f4e0'
route: full
route_source: pinned
risk: medium
review: thorough
review_source: pinned
lenses_ran:
  - blind-hunter
  - edge-case-hunter
  - verification-gap
  - intent-alignment
review_loop_iteration: 0
followup_review_recommended: false
context:
  - '{project-root}/_bmad-output/backlog/story-dugie-wcisniecie-home-wysya-klawisz-windows.md'
warnings: []
deferred: []
---

<intent-contract>

## Intent

**Problem:** Home z hooka daje dziś `home` `press` na key-down i nie ma `long`. Użytkownik chce (2026-12-02), żeby długie wciśnięcie Home działało jak klawisz Windows, a krótkie dalej dawało ekran główny.

**Approach:** Według AD-8, punkt „Długi Home = klawisz Windows” (Winston, 2026-12-03 (auto), commit `6527203`). `InputPolicy` daje Home z hooka `press` na key-up przed progiem `timing.longPressMs` i `long` po progu, jak OK w `shell`. Orchestrator na `home` `long` wydaje tylko `SendKey{ Vk: 0x5B }` (VK_LWIN). Istniejąca `KeyInjectionPump` wysyła go wspólną kolejką `input-injection` ze znacznikiem `InjectionMarker.MediaStation`.

## Boundaries & Constraints

**Always:**
- AD-8 („Długi Home = klawisz Windows”, tabela bramki, tabela routingu) i nota AD-9 wiążą. Plan buduje ich tekst.
- Reguła `press` na key-up i `long` po progu dotyczy tylko Home z hooka (VK zmapowany na `home`, klawiatura i `remote`), w każdym trybie (`shell`, `app`, `osk`).
- Jeden termin `long` (`InputHolds._pending`). Gdy czeka `long` innego klawisza, Home dostaje `press` od razu na key-down i nie ma `long`. Gdy czeka `long` Home, OK dostaje `press` od razu.
- `HomeCoalesceMs` liczy od key-downu do key-downu. `_lastKeyHomeMs` zapisuje key-down, który zaczął naciśnięcie. Key-down Home w oknie jest połykany bez Action i bez terminu, a jego key-up nie daje Action.
- `SyncMode` nie kasuje terminu `long` Home z klawiatury. Terminy i siatki innych klawiszy kasuje jak dziś.
- `home` `long` w Orchestratorze daje dokładnie jedną komendę `SendKey` z `Vk` `0x5B`: bez `transitionId`, snapshotu, routingu, `HideOsk`, Action do Shell, `SendPageAction`, `SendOskAction` i bez końca czekającego wyjścia (`EndLeavesBeforeDecision`).
- Każde miejsce Orchestratora, które dziś sprawdza tylko `Kind == Home`, sprawdza też `Phase == Press`.
- Bramka foreground bez zmian: decyzja na key-down; Home z `remote` połykany nad każdym oknem w obu fazach; Home z klawiatury nad obcym oknem przechodzi bez Actions i bez połknięcia.
- Czas tylko przez `TimeProvider` (AD-14). Testy .NET: `dotnet test --filter "Category!=Desktop"`.
- Komentarze w kodzie i nazwy testów po angielsku.

**Never:**
- Nie zmieniać `gamepadHome`, `GamepadPolicy`, `InputPolicy.RequiresLongPress` (pad go woła; przycisk pada zmapowany na `home` nie dostaje `long`), tabeli połykania poza Home, `repeat` strzałek, `long` OK, `input.json`, `timing.longPressMs`.
- Bez nowego producenta, wątku, portu, komendy (np. `SendWindowsKey`), wpisu logu i bez zmiany `KeyInjector`, `KeyInjectionPump`, `InputInjectionQueue`.
- Bez wstrzyknięcia w InputHub ani w polityce (decyzja należy do Orchestratora, AD-4).
- Bez `repeat` dla Home i bez `ArmRepeatAfterLong` dla Home.
- Bez przełącznika aplikacji, bez zmian UX, architektury i specyfikacji.
- Bez zmian w `src/MediaStation.Core/Update`, `src/MediaStation.Core/Settings`, `src/MediaStation.App/Update`, `.github/workflows/release.yml` (backlog-31).
- Bez live checków, aplikacji, Edge z oknem i konta Netflix (live checks off).

## I/O & Edge-Case Matrix

Czas: `longPressMs` = 600 ms z configu testu; „+600” to przesunięcie `FakeTimeProvider`.

| Scenario | Input / State | Expected Output / Behavior | Error Handling |
|----------|--------------|---------------------------|----------------|
| Krótki Home | tryb `shell`; key-down 0x24 t=1000; key-up t=1150 przed progiem | down: `Swallow=true`, brak Actions; up: `Swallow=true`, jedno `home` `press` `keyboard` `tsMono`=1150 | brak |
| Długi Home | key-down 0x24 t=1000; +600; `OnTimer`; autorepeat key-down; key-up | timer: jedno `home` `long` `keyboard` `tsMono`=1600; autorepeat i key-up połknięte bez Actions; `NextDeadline` po `long` = `null` (brak `repeat`) | brak |
| Długi Home z pilota nad obcym oknem | sonda: obce okno; Consumer 0x0223, potem wstrzyknięty 0xAC w 50 ms; +600; key-up | down połknięty bez Actions; timer: `home` `long` `remote`; key-up połknięty bez Actions | brak |
| Krótki Home z pilota nad obcym oknem | jak wyżej, key-up przed progiem | key-up: `home` `press` `remote` | brak |
| Home z klawiatury nad obcym oknem | sonda: obce okno; key-down/key-up 0x24; +600 | `Swallow=false`, brak Actions na down, up i timerze | brak |
| Drugi VK Home w oknie scalania | down 0xAC t=1000; down 0x24 t=1100; up 0x24; up 0xAC przed progiem | down 0x24 i jego up: połknięte, bez Actions; up 0xAC: jedno `press` | brak |
| Echo po key-upie | down/up 0xAC t=1000/1050; down 0xAC t=1100 (< 1250) | trzeci key-down połknięty bez Actions i bez terminu; jego up bez Actions | brak |
| Nowe naciśnięcie po oknie | down 0xAC t=1000, up; down 0xAC t=1250 | drugie naciśnięcie uzbraja termin i daje swoje `press`/`long` | brak |
| OK czeka na `long`, potem Home | `shell`; down 0x0D; down 0x24 | Home: `press` od razu na key-down; key-up Home bez Actions; OK dalej dostaje swoje `long`/`press` | brak |
| Home czeka na `long`, potem OK | `shell`; down 0x24; down 0x0D | OK: `press` od razu na key-down | brak |
| Zmiana trybu w trakcie trzymania | down 0x24 w `shell`; routing → `app` `web`; key-up przed progiem (albo +600 i timer) | key-up: `home` `press` (albo timer: `home` `long`) | brak |
| Watchdog / stary wpis | down 0x24; `ResetHookState()`; key-up; albo key-down po `MaxRepeatHoldMs` bez key-upu | reset: brak Action; stary wpis: nowe naciśnięcie uzbraja termin, bez `press` na key-down | brak |
| `gamepadHome` | pełne złożenie Back+Start | jedno `home` `press` `gamepad` od razu; `NextDeadline` = `null` | brak |
| Orchestrator `home` `long` | `shell`; `app` + `web` (`Foreground`); `app` + `moonlight`; `osk` nad Netflixem; aplikacja w `Starting`; `web` w trakcie wyjścia (czeka `pause`) | `Commands` = `[SendKey(_, 0x5B)]`; `Snapshot` = `null`; `Actions` puste; `Osk` = `null`; tryb, stan aplikacji i OSK bez zmian; brak `CancelTimer` czekającego wyjścia | brak |
| Orchestrator `home` `press` | wszystkie przypadki z istniejących testów | jak dziś | brak |
| Własne VK_LWIN wraca z hooka | key-down/key-up 0x5B z `ExtraInfo` = `InjectionMarker.MediaStation` | `PassDecision`: bez Actions, bez połknięcia (0x5B nie jest zmapowany; znacznik i tak przepuszcza) | brak |

</intent-contract>

## Code Map

- `src/MediaStation.Core/Input/InputPolicy.cs` -- `OnKey` key-down (l. 243–274): dziś najpierw `RequiresLongPress` (tylko OK), potem gałąź Home ze scalaniem i `press` na key-down. Key-up (l. 277–282) już daje `press` z `pending.Source` i `tsMono` key-upu, gdy czekał `long` — używać bez zmian. `OnTimer` (l. 448–474) już emituje `long` z `pending.Kind` i `tsMono` = down + `LongPressMs`; `ArmRepeatAfterLong` tylko dla OK w `osk` — bez zmian. Bramka `swallow` (l. 247) bez zmian. Docstringi klasy (l. 53–77) i `HomeCoalesceMs` (l. 83–88) opisują stary Home.
- `src/MediaStation.Core/Input/InputHolds.cs` -- `TryArmLong` (jeden `_pending`), `Release` (zwraca czekający `long`), `SyncMode` (l. 245–278: dziś `_pending = null` bez warunku), `DropKeyboard` (watchdog). `PendingLong` ma `Kind` i `Id` (`Id.IsGamepad`).
- `src/MediaStation.Core/Input/GamepadPolicy.cs` -- woła `InputPolicy.RequiresLongPress` (l. 185) i `TryArmLong`; `gamepadHome` l. 137. Tylko do odczytu.
- `src/MediaStation.Core/Orchestrator/Orchestrator.Home.cs` -- `OnAction` (l. 22–59): gałąź `osk`, potem `Keyboard`, `Back`, strona, na końcu `OnHome` i `forward` (`action.Kind == ActionKind.Home`). `OnHome` (l. 184–217) sprawdza tylko `Kind`. `SendKey` budowany jak w `OnBackPress` (l. 101): `new SendKey(NextCmdId(), vk)`.
- `src/MediaStation.Core/Orchestrator/Orchestrator.Osk.cs` -- `OnOskAction` l. 177: `action.Kind == ActionKind.Home`.
- `src/MediaStation.Core/Orchestrator/Orchestrator.Leave.cs` -- `EndLeavesBeforeDecision` l. 67: `ActionMessage { Kind: ActionKind.Home }` kończy każde czekające wyjście; `Handle` (`Orchestrator.cs` l. 242) woła go przed `OnAction`.
- `src/MediaStation.Core/Contracts/SendKey.cs`, `Action.cs` -- `SendKey(CmdId, Vk)` i `ActionPhase.Long` istnieją; bez nowych typów.
- `src/MediaStation.App/Platform/Input/KeyInjectionPump.cs`, `KeyInjector.cs`, `InputInjectionQueue.cs`, `src/MediaStation.App/Orchestrator/CommandRouter.cs` (l. 157 `SendKey` → `IKeyInjectionPort`) -- droga wstrzyknięcia; tylko do odczytu. `KeyInjectionPump.cs` i `InputInjectionQueue.cs` są linkowane do `MediaStation.Core.Tests`.
- `tests/MediaStation.Core.Tests/KeyInjectionPumpTests.cs` -- wzorzec `InputInjectionQueue` + `KeyInjectionPump` + `RecordingInjector` (delegat `Func<int,bool>`, `WaitForAttempts`).
- Testy do dostosowania (zakładają `press` Home na key-down): `InputPolicyTests.cs` (`Home_is_swallowed_with_action_in_every_row`, `App_with_moonlight_or_native_swallows_back_home_and_keyboard` dla 0xAC, `Swallowed_home_with_missing_key_up_is_stale_after_max_hold_and_acts_again`); `InputClockTests.cs` (`Wrapped_hook_time_keeps_the_fifty_millisecond_correlation_window`: `press` na key-upie z `tsMono` = `upMs`, `source` `remote`); `HidKeyboardPolicyTests.cs` (`Home_after_consumer_0223_and_vk_0xAC_is_still_one_action_from_the_vk`); `InputPolicyTests.LongPressRepeat.cs` (`Held_non_arrow_key_never_repeats`, wiersz 0xAC); `InputPolicyTests.Source.cs` (testy Home z `Assert.Single(...OnKey(Down(0xAC|0x24...)).Actions)`, w tym scalanie l. 56–127, l. 182–192, l. 350–360, l. 396–401); `ForegroundGateTests.cs` (`Remote_home_over_foreign_window_is_swallowed_and_yields_home`, `Dwm_ghost_over_a_foreign_window_stays_foreign_and_home_follows_the_gate_table`); `tests/MediaStation.App.Tests/InputHubOskBackTests.cs` (`Keyboard_home_over_the_hung_shell_with_no_ghost_is_swallowed_and_gives_home`: dziś `Drain` po samym key-downie). Przypadki `Feed` z key-downem i key-upem dają `press` na key-upie i nie wymagają zmiany. Testy Orchestratora z `Action(Home, Press, ...)` i `Swallowing_row_gives_exactly_one_press_action_per_key_press` (sumuje Actions key-downu i key-upu) nie wymagają zmiany. Lista jest z przeglądu kodu bazy; pełny przebieg ją potwierdza, a każdy inny czerwony test Home dev zapisuje w Implementation Notes z powodem.

## Tasks & Acceptance

**Execution:**
- [ ] `tests/MediaStation.Core.Tests/InputPolicyTests.LongHome.cs` (nowy, `partial class InputPolicyTests` jak `.Source.cs`) -- testy polityki z macierzy (wiersze od „Krótki Home” do „`gamepadHome`” i „Własne VK_LWIN”), w tym czerwone kryteriów 1 i 2: `Short_home_gives_no_press_on_key_down_and_one_press_on_key_up`, `Held_home_gives_one_long_after_the_threshold_and_nothing_on_key_up` -- testy przed kodem (kryterium 7).
- [ ] `tests/MediaStation.Core.Tests/OrchestratorLongHomeTests.cs` (nowy) -- `Long_home_sends_only_the_windows_key` jako `[Theory]` po stanach z wiersza „Orchestrator `home` `long`” (na wzorcu `OrchestratorTestSupport`) -- czerwony kryterium 3 i 4.
- [ ] `tests/MediaStation.Core.Tests/LongHomeWindowsKeyTests.cs` (nowy) -- symulator od hooka do `SendInput`: `InputPolicy` (`FakeTimeProvider`) → key-down 0x24 → +600 → `OnTimer` → Actions do `Orchestrator.Handle` → każdy `SendKey` do `KeyInjectionPump.Execute` na wystartowanej `InputInjectionQueue` z delegatem rejestrującym. Test `Held_home_reaches_the_injection_queue_as_the_windows_key`: delegat dostaje dokładnie `[0x5B]`. Drugi test: krótki Home tą samą drogą daje `ShowShell` i delegat nie dostaje nic -- czerwony kryterium 3 przez istniejący interfejs.
- [ ] `src/MediaStation.Core/Input/InputPolicy.cs` -- w `OnKey` key-down: gałąź `kind == ActionKind.Home` przed `RequiresLongPress`: najpierw okno scalania (bez Action, bez terminu), potem `_lastKeyHomeMs = key.TimeMs`, potem `TryArmLong` → brak Actions, albo `press` od razu, gdy termin zajęty. Zaktualizować docstringi klasy i `HomeCoalesceMs` -- AD-8.
- [ ] `src/MediaStation.Core/Input/InputHolds.cs` -- `SyncMode`: zostawić `_pending`, gdy `Kind == ActionKind.Home` i `!Id.IsGamepad`; docstring -- AD-8 „Zmiana trybu w trakcie trzymania”.
- [ ] `src/MediaStation.Core/Orchestrator/Orchestrator.Home.cs` -- na początku `OnAction` (przed gałęzią `osk`): `home` `long` → `new OrchestratorResult([new SendKey(NextCmdId(), WindowsKeyVk)], null)`, stała `WindowsKeyVk = 0x5B`; `OnHome` i `forward` tylko dla `Phase == Press`; docstringi -- AD-8 „Skutek `long`”.
- [ ] `src/MediaStation.Core/Orchestrator/Orchestrator.Osk.cs` -- `OnOskAction`: Home tylko z `Phase == Press` -- spójność z AD-8.
- [ ] `src/MediaStation.Core/Orchestrator/Orchestrator.Leave.cs` -- `EndLeavesBeforeDecision`: `ActionMessage { Kind: ActionKind.Home, Phase: ActionPhase.Press }` -- `long` nie kończy czekającego wyjścia.
- [ ] `tests/MediaStation.Core.Tests/InputPolicyTests.cs`, `InputPolicyTests.LongPressRepeat.cs`, `InputPolicyTests.Source.cs`, `ForegroundGateTests.cs`, `InputClockTests.cs`, `HidKeyboardPolicyTests.cs`, `tests/MediaStation.App.Tests/InputHubOskBackTests.cs` (testy z listy „do dostosowania” w Code Map) -- przenieść oczekiwane `press` Home z key-downu na key-up (z `tsMono` key-upu), a w `Held_non_arrow_key_never_repeats` zostawić tylko Back i pokryć brak `repeat` Home w `InputPolicyTests.LongHome.cs`; nie zmieniać innych asercji -- kryterium 6.

**Acceptance Criteria:**
- Given polityka z mapowaniem `home` i okno MediaStation na wierzchu, when Home idzie key-down i key-up przed progiem, then na key-down nie ma Action, a key-up daje jedno `home` `press` (kryterium 1).
- Given Home trzymany ponad `timing.longPressMs`, when mija próg, then jest jedno `home` `long` ze `source` naciśnięcia, a autorepeat i key-up nie dają Actions (kryterium 2).
- Given trzymany Home, when Actions polityki idą przez Orchestrator i `KeyInjectionPump` na wspólnej `InputInjectionQueue`, then delegat wstrzyknięcia dostaje dokładnie VK 0x5B; key-down/key-up 0x5B ze znacznikiem dają w polityce `PassDecision` (kryterium 3).
- Given `home` `long` w każdym stanie z macierzy, when Orchestrator go obsługuje, then wynik to tylko `SendKey` 0x5B, bez snapshotu i bez Actions do Shell; `home` `press` działa jak dziś (kryterium 4).
- Given obce okno na wierzchu, when Home z `remote` jest trzymany, then jest `long` i (przez Orchestrator) `SendKey` 0x5B; Home z klawiatury przechodzi bez Actions i bez połknięcia (kryterium 5).
- Given `dotnet build MediaStation.slnx -c Release` i `dotnet test MediaStation.slnx --filter "Category!=Desktop"`, when biegną po zmianie, then exit 0; zmienione istniejące testy to tylko te z listy „do dostosowania”, a `gamepadHome` daje `press` bez terminu (kryterium 6).
- Given nowe testy i kod bazy `7ba30d7`, when biegnie przebieg czerwony, then każdy nowy test z kryteriów 1, 2 i 3 pada asercją z komunikatem, nie błędem kompilacji; plan zapisuje nazwy i komunikaty (kryterium 7).

## Implementation Notes

Etap dev (bmad-build-auto, route `full`), maszyna ALDER (`COMPUTERNAME` ALDER, płyta `B760 Pro RS/D4`), 2026-12-03, baza `7ba30d70ab6be2f07024d72d56a906c7e465f4e0`. Kod i testy w commicie `ed10b581d53e7749733a0e29f64c545805490207`.

**Zmienione pliki produkcyjne:**
- `src/MediaStation.Core/Input/InputPolicy.cs` -- w `OnKey` key-down gałąź `kind == Home` stoi przed `RequiresLongPress`: okno scalania (key-down do key-downu, bez Action i bez terminu), `_lastKeyHomeMs = key.TimeMs`, potem `TryArmLong` (brak Actions) albo `press` od razu, gdy termin zajęty. Key-up i `OnTimer` bez zmian: dają `press` z `tsMono` key-upu i `long` z `tsMono` down + `longPressMs`. Docstringi klasy i `HomeCoalesceMs` zaktualizowane. Bramka foreground, `RequiresLongPress` i `GamepadPolicy` bez zmian.
- `src/MediaStation.Core/Input/InputHolds.cs` -- `SyncMode` zostawia `_pending`, gdy `Kind == Home` i `!Id.IsGamepad`; siatki `repeat` kasuje jak dziś.
- `src/MediaStation.Core/Orchestrator/Orchestrator.Home.cs` -- stała `WindowsKeyVk = 0x5B`; na początku `OnAction` (przed gałęzią `osk`) `home` `long` daje `OrchestratorResult([SendKey(NextCmdId(), 0x5B)], null)`; `OnHome` i `forward` tylko dla `Phase == Press`.
- `src/MediaStation.Core/Orchestrator/Orchestrator.Osk.cs` -- `OnOskAction`: Home tylko z `Phase == Press`.
- `src/MediaStation.Core/Orchestrator/Orchestrator.Leave.cs` -- `EndLeavesBeforeDecision`: `Home` tylko z `Phase == Press` (`long` nie kończy czekającego wyjścia).

**Nowe testy:** `InputPolicyTests.LongHome.cs` (polityka: wszystkie wiersze macierzy od „Krótki Home” do „`gamepadHome`” i „Własne VK_LWIN”), `OrchestratorLongHomeTests.cs` (`Long_home_sends_only_the_windows_key` po 6 stanach, plus test, że `long` nie zmienia stanu), `LongHomeWindowsKeyTests.cs` (symulator polityka → Orchestrator → `KeyInjectionPump` → delegat na wspólnej `InputInjectionQueue`).

**Dostosowane istniejące testy (kryterium 6).** Lista z Code Map była niepełna: pełny przebieg 1 dał 31 czerwonych testów, wszystkie z założeniem „`press` Home na key-down” (przyczyna: AD-8, `press` Home przychodzi na key-up). Każdy dostał oczekiwane `press` na key-upie (z `tsMono` key-upu), bez zmiany innych asercji; w `Held_non_arrow_key_never_repeats` został tylko wiersz Back (Home bez `repeat` pokrywa `Held_home_gets_no_repeat_after_its_long`):
- z listy planu: `InputPolicyTests.Home_is_swallowed_with_action_in_every_row` (6 wierszy), `App_with_moonlight_or_native_swallows_back_home_and_keyboard` (0xAC, 2 wiersze), `Swallowed_home_with_missing_key_up_is_stale_after_max_hold_and_acts_again`, `Held_non_arrow_key_never_repeats` (wiersz 0xAC), `InputClockTests.Wrapped_hook_time_keeps_the_fifty_millisecond_correlation_window`, `HidKeyboardPolicyTests.Home_after_consumer_0223_and_vk_0xAC_is_still_one_action_from_the_vk`, `ForegroundGateTests.Remote_home_over_foreign_window_is_swallowed_and_yields_home`, `ForegroundGateTests.Dwm_ghost_over_a_foreign_window_stays_foreign_and_home_follows_the_gate_table`, `InputHubOskBackTests.Keyboard_home_over_the_hung_shell_with_no_ghost_is_swallowed_and_gives_home` (nowy helper `Rig.KeyboardHomeUp`);
- spoza listy, ta sama przyczyna (testy w `InputPolicyTests.Source.cs`, każdy dawał `Assert.Single(...OnKey(Down(0xAC...)).Actions)`): `Exact_remote_consumer_and_browser_vk_pair_is_remote` (wiersz Home), `Injected_home_without_consumer_report_or_raw_input_is_keyboard`, `Consumer_report_outside_the_window_is_ignored`, `Single_home_press_with_repeated_or_second_vk_gives_one_action`, `Second_vk_mapped_to_home_inside_the_window_gives_no_second_action`, `Remote_home_followed_by_keyboard_home_inside_the_window_gives_one_remote_action`, `Home_coalescing_window_ends_exactly_at_home_coalesce_ms`, `Home_coalescing_does_not_swallow_other_keys`, `Consumer_report_after_the_key_is_ignored`, `Consumer_report_from_wrong_device_page_or_usage_is_ignored` (3 wiersze), `A_consumer_usage_with_the_wrong_home_back_pair_falls_back_to_keyboard` (wiersz Home), `One_consumer_report_cannot_authorize_two_home_presses`, `Injected_without_marker_is_still_mapped_and_swallowed`, `Unrelated_consumer_device_does_not_match_remote_signature`.

**Decyzje (auto), 2026-12-03:**
- (auto) Okno scalania w `Home_coalescing_window_ends_exactly_at_home_coalesce_ms` liczy teraz od key-downu do key-downu (AD-8), więc test sprawdza nowe naciśnięcie w chwili down + `HomeCoalesceMs` i jego `press` na key-upie.
- (auto) Komentarze i dokumentacja kodu w nowych fragmentach po angielsku (reguła `code = English`); istniejące polskie docstringi zostają.

**Krok czerwony (kryterium 7).** Ran on ALDER, na HEAD `10fc702df4c714f8cb5b6f431d5ab9d5a4b2dc4d` (kod bazowy `7ba30d7` plus plan), przed zmianą kodu produkcyjnego, `dotnet test tests/MediaStation.Core.Tests/MediaStation.Core.Tests.csproj --filter "Category!=Desktop&(FullyQualifiedName~InputPolicyTests|FullyQualifiedName~OrchestratorLongHomeTests|FullyQualifiedName~LongHomeWindowsKeyTests)"`, exit 2 (wyjście: `%TEMP%\mediastation-briefs\backlog-29-dev-red.log`; 170 testów, 31 czerwonych, 0 błędów kompilacji; filtr zapisany w `backlog-29-dev-red-filter.txt`). Czerwone asercją: `Short_home_gives_no_press_on_key_down_and_one_press_on_key_up` (kryt. 1), `Held_home_gives_one_long_after_the_threshold_and_nothing_on_key_up` i `Held_home_gets_no_repeat_after_its_long` (kryt. 2), `Held_home_reaches_the_injection_queue_as_the_windows_key` (`Expected: [91] Actual: []`) i `Short_home_reaches_the_orchestrator_as_show_shell_and_injects_nothing` (kryt. 3), `Long_home_sends_only_the_windows_key` (6 wierszy: `Assert.IsType() Failure ... Expected: SendKey, Actual: ShowShell` albo `Assert.Single() Failure: The collection contained N items`), `Long_home_changes_no_state_...` (4 wiersze), `Two_long_homes_give_two_windows_keys_...`, oraz testy polityki: `Remote_home_over_a_foreign_window_gives_long_and_nothing_on_key_up`, `Remote_home_over_a_foreign_window_released_before_the_threshold_gives_press_on_key_up`, `A_mode_change_while_home_is_held_keeps_its_deadline` (2 wiersze), `A_stale_home_entry_is_replaced_by_a_new_press_that_arms_the_deadline`, `Second_vk_mapped_to_home_in_the_window_is_swallowed_and_the_first_gives_one_press`, `Home_gives_press_on_key_up_and_long_after_the_threshold_in_every_mode` (5 wierszy), `The_coalescing_window_counts_from_key_down_to_key_down`, `Ok_after_a_waiting_home_gives_press_at_once`, `A_hook_reset_while_home_is_held_gives_no_action_and_the_next_press_arms_again`, `Echo_key_down_after_a_key_up_in_the_window_is_swallowed_without_a_deadline`.

## Plan Change Log

## Review Triage Log

### 2026-12-03 — Review pass
- verdicts: 22 findings — high 0, medium 0, low 17, false 5, maybe-false 0
- findings:
  - `[low]` `[reject]` Blind: zgubiony key-up zamienia stuknięcie Home w klawisz Windows po progu — AD-8 przyjmuje to wprost („Zgubiony key-up i watchdog hooka … bez zmian”, „Ryzyka”); OK w `shell` zachowuje się tak samo; rzadkie (secure desktop), a poprawka (fallback `press`) zmienia regułę AD-8.
  - `[low]` `[reject]` Blind: brak testu na poziomie hubu, że termin `long` Home idzie przez timer hubu — hub bierze `NextDeadline` ogólnie, ścieżkę `long` OK pokrywają istniejące testy; test hubu z timerem wymaga okna (Win32).
  - `[low]` `[reject]` Blind: symulator nie sprawdza `KeyInjector` (para down/up, znacznik) — `KeyInjector.TrySendKey` bez zmian, jego kontrakt opisuje AD-8/AD-9; `SendInput` nie biegnie w testach bez Win32 (live checks off); `InjectionMarker` pokrywa test polityki „Własne VK_LWIN”.
  - `[low]` `[reject]` Blind: symulator tylko dla `source` keyboard i tylko z `shell` — źródło nie wpływa na Orchestrator ani pompę; `remote` `long` pokrywa `Remote_home_over_a_foreign_window_gives_long_and_nothing_on_key_up`, a stany Orchestratora `Long_home_sends_only_the_windows_key` (6 wierszy).
  - `[low]` `[reject]` Blind: test zmiany trybu tylko Shell → App+Web, klauzula `Id.IsGamepad: false` martwa — klauzula to tekst planu i AD-8 (pad nie uzbraja `long` Home), nieszkodliwa; zmiana trybu nie zależy od pary trybów w `SyncMode`; wycięcie wyjątku wywala oba wiersze testu.
  - `[low]` `[reject]` Blind: test „`long` nie zmienia stanu” porównuje tylko typy komend, snapshot, Actions i OSK — wynik `Long_home_sends_only_the_windows_key` sprawdza dokładnie jedną komendę, a porównanie z bliźniakiem łapie zmianę stanu w następnym `press`; mocniejsze porównanie to więcej kodu bez nazwanej szkody.
  - `[low]` `[reject]` Blind: `if (kind == Home)` w istniejących Theory — kosmetyka; podział Theory powiększa diff (kryterium 6: zmieniać tylko asercje z założeniem `press` na key-down).
  - `[low]` `[reject]` Blind: mieszane PL/EN w docstringach i powtórzony cytat AD-8 w komentarzach testów — kosmetyka; istniejące docstringi zostają po polsku, nowe fragmenty są po angielsku (AGENTS.md: nie przepisywać istniejącego tekstu).
  - `[low]` `[reject]` Blind: `0x5B` w kilku miejscach — stała Orchestratora jest prywatna, testy celowo sprawdzają literał jako specyfikację; wspólny typ `KeyCodes` to nowa powierzchnia publiczna.
  - `[false]` `[reject]` Blind: diff nie aktualizuje dokumentów — AD-8 i AD-9 zaktualizował Winston przed buildem (commit `6527203`), plan niesie dowody, status biletu należy do Ticket Lead; zmiana UX poza zakresem biletu.
  - `[low]` `[reject]` Edge: brak key-upu daje klawisz Windows po progu (jak wiersz 1 Blind) — ten sam powód; AD-8 „Ryzyka”: gdy key-up przychodzi razem z key-downem, długi Home z pilota nie powstaje, a decyzja wraca do Winstona po odbiorze na UM760.
  - `[low]` `[reject]` Edge: Home trzymany ponad `MaxRepeatHoldMs` uzbraja nowe `long` co 60 s — AD-8: „jedna Action na `MaxRepeatHoldMs`” dla każdego wpisu, OK w `shell` ma to samo; nikt nie trzyma Home minutę.
  - `[low]` `[reject]` Edge: drugi VK Home ≥ 250 ms po pierwszym, gdy pierwszy dalej trzymany, daje dwa `press` — jedno fizyczne naciśnięcie daje drugi VK w ms, nie po 250 ms; okno 250 ms to decyzja AD-8; poprawka dodaje gałąź i stan.
  - `[false]` `[reject]` Edge: `SyncMode` zachowuje `long` Home przy zmianie trybu na `osk`/`app`, klawisz Windows wychodzi nad innym oknem — AD-8 „Zmiana trybu w trakcie trzymania” stanowi to wprost, a OSK zostaje otwarta („Skutek `long`”).
  - `[false]` `[reject]` Edge: `Handle` dokłada komendy po `OnAction` (`ApplyForegroundPolicy`, `CloseOskAfterExit`), więc wynik to nie zawsze jedna komenda — to siatki bezpieczeństwa zależne od oczekującego stanu, wspólne dla każdej Action (np. Back z `SendKey`); „jedna komenda” dotyczy decyzji `OnAction`, a testy w 6 stanach dają `[SendKey]`.
  - `[low]` `[patch]` Verification-gap: komentarz nad `Swallowing_row_gives_exactly_one_press_action_per_key_press` mówił, że Home daje `press` na key-down — poprawiony komentarz (commit `7536d94bdfeed16743fb728a86a78948fcee7a29`).
  - `[low]` `[reject]` Intent: ścieżki `InputHub` (pętla timera), `CommandRouter` i `KeyInjector` nie biegną w testach — poza `MediaStation.Core.Tests` wymagają Win32 (live checks off); część, której diff nie zmienia.
  - `[low]` `[reject]` Intent: kryterium 3 — symulator zapisuje tylko VK, nie parę down/up ani znacznik — jak wiersz 3 Blind.
  - `[low]` `[reject]` Intent: rzeczywisty czas key-upu pilota (G20S Pro) tylko założony — AD-8 „Ryzyka i nie zmierzone”; sprawdza odbiór na UM760, a build nie zmienia reguły (wpis w `deferred` niepotrzebny: ryzyko jest w AD-8 i w `## Verification`).
  - `[false]` `[reject]` Intent: konsumenci Actions (tracing, kontrakty web, OSK) mogą nie przyjąć `home` `long` — `grep` po `ActionPhase.Long`: tylko `OskPanelModel` (`Ok`), a `LogActionSink` i kontrakt są ogólne; Orchestrator nie przekazuje `home` `long` do Shell.
  - `[low]` `[reject]` Intent: klucz Windows wstrzyknięty nad obcym oknem nie jest testowany w Orchestratorze — `SendKey` nie ma bramki foreground (AD-8, „Droga wstrzyknięcia”); bramkę nad obcym oknem pokrywają testy polityki.
  - `[false]` `[reject]` Intent: `gamepadHome` w Orchestratorze nie jest pokryty — `gamepadHome` daje zwykłe `home` `press`, a ścieżkę `press` pokrywają istniejące testy Orchestratora i `Home_press_in_shell_still_shows_the_shell_and_forwards_the_action`.

## Design Notes

- Decyzja 2026-12-03 (auto): gałąź Home w `OnKey` zamiast rozszerzenia `RequiresLongPress`. `GamepadPolicy` woła `RequiresLongPress`, więc zmiana dałaby `long` przyciskowi pada zmapowanemu na `home`; AD-8 mówi „Długiego Home z pada nie ma”.
- Decyzja 2026-12-03 (auto): `EndLeavesBeforeDecision` dostaje warunek `Phase == Press`. AD-8 wymienia `OnHome`, `OnAction` i `OnOskAction`, ale mówi też „każde miejsce Orchestratora, które dziś sprawdza tylko `Kind == Home`” i „niczym więcej” niż `SendKey`; bez warunku długi Home kończyłby czekające wyjście `web` (`CancelTimer`, wyciszenie, minimalizacja).
- Decyzja 2026-12-03 (auto): obsługa `long` na początku `OnAction`, przed gałęzią `osk`, bo skutek jest ten sam w każdym trybie, a OSK zostaje otwarta.
- Decyzja 2026-12-03 (auto): test od hooka do kolejki (`LongHomeWindowsKeyTests`) w `MediaStation.Core.Tests`, bo ten projekt już linkuje `KeyInjectionPump` i `InputInjectionQueue`. To najdalsza powierzchnia bez Win32: dalej jest tylko `KeyInjector.TrySendKey` (`SendInput`).
- Krok czerwony (kryterium 7): nowe testy nie potrzebują nowych typów (`SendKey`, `ActionPhase.Long`, `KeyInjectionPump` istnieją), więc bez stubów. Najpierw same testy, potem jeden przebieg filtrowany nowych klas na kodzie bazy: `dotnet test tests/MediaStation.Core.Tests/MediaStation.Core.Tests.csproj --filter "Category!=Desktop&(FullyQualifiedName~InputPolicyTests.LongHome|FullyQualifiedName~OrchestratorLongHomeTests|FullyQualifiedName~LongHomeWindowsKeyTests)"`. Testy wierszy, które już dziś zachowują się dobrze (np. Home z klawiatury nad obcym oknem), mogą być zielone; czerwone muszą być co najmniej testy kryteriów 1, 2 i 3.
- Szkic gałęzi Home w `OnKey` (po `if (!swallow) return PassDecision;`):

```csharp
if (kind == ActionKind.Home)
{
    if (_lastKeyHomeMs is { } last && key.TimeMs - last is >= 0 and < HomeCoalesceMs)
        return new InputDecision(true, NoActions);          // no deadline: key-up gives nothing
    _lastKeyHomeMs = key.TimeMs;
    return _holds.TryArmLong(id, kind, source, key.TimeMs)
        ? new InputDecision(true, NoActions)
        : new InputDecision(true, [new ActionMessage(kind, ActionPhase.Press, source, key.TimeMs)]);
}
```

- Ryzyko `medium` (z biletu, bez podniesienia): krótki Home, także wyjście awaryjne, przychodzi później o czas naciśnięcia. Nie zmierzono, czy G20S Pro przez dongle daje key-up przy fizycznym zwolnieniu (AD-8, „Ryzyka”); to sprawdza odbiór na UM760, a build nie zmienia reguły.
- UX: pytanie z Notes biletu (czy EXPERIENCE wymaga zmiany) nie blokuje buildu: EXPERIENCE ma przełącznik pod Home tylko w „Deferred”, a AD-8 i tabela „Deferred” architektury już to rozstrzygają. Build nie zmienia UX.

## Verification

Maszyna planu: ALDER (`COMPUTERNAME` ALDER, płyta `B760 Pro RS/D4`). Dev zapisuje maszynę, na której biegnie, tak samo.

**Commands:**
- Przebieg czerwony z Design Notes, raz, przed zmianą kodu produkcyjnego -- expected: testy kryteriów 1, 2 i 3 padają asercją z komunikatem; plan zapisuje nazwy, komunikaty, kod wyjścia i SHA.
- `dotnet build MediaStation.slnx -c Release` -- expected: exit 0, bez nowych ostrzeżeń w zmienionych plikach.
- `dotnet test MediaStation.slnx --filter "Category!=Desktop"` raz, pełne wyjście do pliku logu, który daje brief etapu dev -- expected: exit 0; plan zapisuje ścieżkę logu, liczbę testów i nazwę każdego czerwonego testu.
- Symulator: `LongHomeWindowsKeyTests` (polityka → Orchestrator → `KeyInjectionPump` → delegat) i testy `InputPolicyTests.LongHome` na `FakeTimeProvider` -- expected: zielone w przebiegu pełnym.

Każde polecenie: w planie polecenie jak uruchomione, kod wyjścia i SHA commita.

Etap planu nie uruchamiał testów ani buildu (brak zmian kodu).

**Zapis etapu dev** (maszyna ALDER, `B760 Pro RS/D4`, 2026-12-03; logi w `%TEMP%\mediastation-briefs\`):
- Przebieg czerwony: `dotnet test tests/MediaStation.Core.Tests/MediaStation.Core.Tests.csproj --filter "Category!=Desktop&(FullyQualifiedName~InputPolicyTests|FullyQualifiedName~OrchestratorLongHomeTests|FullyQualifiedName~LongHomeWindowsKeyTests)"` -- exit 2, 170 testów, 31 czerwonych asercją, 0 błędów kompilacji; HEAD `10fc702df4c714f8cb5b6f431d5ab9d5a4b2dc4d` (kod bazowy `7ba30d7`), nowe testy jeszcze niezacommitowane; nazwy i komunikaty w Implementation Notes; log `backlog-29-dev-red.log`.
- `dotnet build MediaStation.slnx -c Release` -- exit 0, 0 błędów, 18 ostrzeżeń (żadne w zmienionych plikach); trzy razy: na kodzie przed commitem (`backlog-29-dev-build.log`, HEAD `10fc702`, z zmianami produkcyjnymi), po dostosowaniu testów (`backlog-29-dev-build-2.log`, drzewo robocze przed commitem `ed10b58`), po łacie przeglądu (`backlog-29-dev-build-3.log`, commit `7536d94bdfeed16743fb728a86a78948fcee7a29`).
- `dotnet test MediaStation.slnx --filter "Category!=Desktop"`:
  - przebieg 1 (`backlog-29-dev-test-1.log`), kod produkcyjny gotowy, testy starej logiki jeszcze nie dostosowane, drzewo robocze nad HEAD `10fc702` -- exit 2, 5945 testów, 31 czerwonych (lista w Implementation Notes: wszystkie z założeniem `press` Home na key-down); żaden nowy test nie był czerwony;
  - przebieg 2 (`backlog-29-dev-test-2.log`), po dostosowaniu testów, drzewo robocze nad `10fc702`, zacommitowane jako `ed10b581d53e7749733a0e29f64c545805490207` -- exit 0, 5944 testów, 0 czerwonych (5945 - 1: wiersz Home usunięty z `Held_non_arrow_key_never_repeats`);
  - przebieg 3 (`backlog-29-dev-test-3.log`), po łacie przeglądu (zmiana komentarza), commit `7536d94bdfeed16743fb728a86a78948fcee7a29` -- exit 0, 5944 testów, 0 czerwonych, 0 pominiętych. Czerwone testy w końcowym przebiegu: brak.
- Symulator `LongHomeWindowsKeyTests` i `InputPolicyTests.LongHome` (w `InputPolicyTests.LongHome.cs`) zielone w przebiegu 3. Audyt macierzy I/O: każdy wiersz ma test, który biegł i przeszedł w przebiegu 3 (wiersze „Krótki Home” … „`gamepadHome`”, „Własne VK_LWIN” w `InputPolicyTests.LongHome.cs`; „Orchestrator `home` `long`” w `OrchestratorLongHomeTests`; „Orchestrator `home` `press`” w istniejących testach Orchestratora i `Home_press_in_shell_still_shows_the_shell_and_forwards_the_action`).
- Nie uruchomiono: `tools/check-*`, aplikacji, Edge, niczego na koncie Netflix, testów `Category=Desktop` (live checks off).

**Live (not-applicable: live checks off):**
- Odbiór na UM760 z prawdziwym G20S Pro: krótki Home 10 razy daje ekran główny; długi Home z pilota nad shellem, Netflixem, Moonlightem i pulpitem otwiera menu Start; log ma `action` `home` `long` i `keyInjection {cmdId}`. `not-applicable`, powód `live checks off`; best-effort i część odbioru.
- Pomiar, czy G20S Pro przez dongle daje key-up `VK_BROWSER_HOME` przy fizycznym zwolnieniu (AD-8, „Ryzyka”). `not-applicable`, powód `live checks off`.

## Auto Run Result

Status: built. Etap dev (bmad-build-auto, route `full`, review `thorough`), ran on ALDER (`B760 Pro RS/D4`), 2026-12-03, baza `7ba30d70ab6be2f07024d72d56a906c7e465f4e0`.

**Zmiana:** Home z hooka (klawiatura i `remote`, każdy tryb) daje `press` na key-up przed progiem `timing.longPressMs` i `long` po progu; `home` `long` w Orchestratorze daje dokładnie jedną komendę `SendKey` z `Vk` `0x5B` (VK_LWIN) przez istniejącą `KeyInjectionPump` i wspólną `InputInjectionQueue`, bez zmiany stanu, trybu, OSK i bez Action do Shell. `gamepadHome` bez zmian.

**Pliki:** `src/MediaStation.Core/Input/InputPolicy.cs` (gałąź Home w `OnKey`, okno scalania key-down do key-downu), `InputHolds.cs` (`SyncMode` zostawia `long` Home), `Orchestrator/Orchestrator.Home.cs` (`long` → `SendKey` 0x5B; `press` tylko dla `Phase == Press`), `Orchestrator.Osk.cs`, `Orchestrator.Leave.cs` (warunek `Phase == Press`); nowe testy `InputPolicyTests.LongHome.cs`, `OrchestratorLongHomeTests.cs`, `LongHomeWindowsKeyTests.cs`; dostosowane testy: 31 przypadków w `InputPolicyTests*.cs`, `ForegroundGateTests.cs`, `InputClockTests.cs`, `HidKeyboardPolicyTests.cs`, `MediaStation.App.Tests/InputHubOskBackTests.cs` (lista w Implementation Notes; lista z Code Map była niepełna). Commity: `ed10b581d53e7749733a0e29f64c545805490207` (kod i testy), `7536d94bdfeed16743fb728a86a78948fcee7a29` (łata komentarza), plan w osobnym commicie.

**Przegląd (4 soczewki: blind-hunter, edge-case-hunter, verification-gap, intent-alignment):** 22 ustalenia — high 0, medium 0, low 17, false 5. Łaty: 1 (low: komentarz testu). Odroczone: 0. Odrzucone: 21, każde z powodem w `## Review Triage Log`. Tematy odrzuceń: zgubiony key-up i okno 250 ms to decyzje AD-8; ścieżki Win32 (`KeyInjector`, pętla timera hubu) nie biegną bez live checks; kosmetyka. `followup_review_recommended: false` (zero łat `high` i `medium`).

**Weryfikacja:** build Release exit 0; `dotnet test --filter "Category!=Desktop"` w końcowym przebiegu 3: exit 0, 5944 testów, 0 czerwonych; krok czerwony: 31 czerwonych asercją, 0 błędów kompilacji. Szczegóły w `## Verification`. Live: `not-applicable`, `live checks off`.

**Ryzyka resztkowe:** (1) nie zmierzono, czy G20S Pro przez dongle daje key-up `VK_BROWSER_HOME` przy fizycznym zwolnieniu (AD-8, „Ryzyka”); gdy key-up przychodzi razem z key-downem, długi Home z pilota nie powstaje, a decyzja wraca do Winstona; sprawdza odbiór na UM760. (2) Krótki Home, także wyjście awaryjne, przychodzi o czas naciśnięcia później. (3) Utracony key-up Home po progu daje klawisz Windows. (4) `KeyInjector.TrySendKey(0x5B)` (`SendInput`) i pętla timera hubu nie biegły w testach (live checks off).

Poprzedni wpis (etap planu):

Status: ready-for-dev. Etap planu (bmad-build-auto, route `full`, `Halt after planning.`), ran on ALDER (B760 Pro RS/D4), 2026-12-03, baza `7ba30d70ab6be2f07024d72d56a906c7e465f4e0`.

Plan buduje AD-8 „Długi Home = klawisz Windows”: zmiana w `InputPolicy.OnKey` (gałąź Home), `InputHolds.SyncMode`, `Orchestrator.Home/Osk/Leave` (warunek `Phase == Press`, `home` `long` → `SendKey` 0x5B) i trzy nowe pliki testów (polityka, Orchestrator, symulator polityka → Orchestrator → `KeyInjectionPump`). Decyzje `(auto)` w Design Notes. Testy i build: nie uruchamiane w tym etapie (brak zmian kodu). Live: `not-applicable`, `live checks off`.
