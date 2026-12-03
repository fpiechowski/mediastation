---
title: 'Długie wciśnięcie Home wysyła klawisz Windows'
type: feature
ticket: 29
created: '2026-12-03'
status: ready-for-dev
baseline_revision: '7ba30d70ab6be2f07024d72d56a906c7e465f4e0'
route: full
route_source: pinned
risk: medium
review: ''
review_source: ''
lenses_ran: []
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

## Plan Change Log

## Review Triage Log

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

**Live (not-applicable: live checks off):**
- Odbiór na UM760 z prawdziwym G20S Pro: krótki Home 10 razy daje ekran główny; długi Home z pilota nad shellem, Netflixem, Moonlightem i pulpitem otwiera menu Start; log ma `action` `home` `long` i `keyInjection {cmdId}`. `not-applicable`, powód `live checks off`; best-effort i część odbioru.
- Pomiar, czy G20S Pro przez dongle daje key-up `VK_BROWSER_HOME` przy fizycznym zwolnieniu (AD-8, „Ryzyka”). `not-applicable`, powód `live checks off`.

## Auto Run Result

Status: ready-for-dev. Etap planu (bmad-build-auto, route `full`, `Halt after planning.`), ran on ALDER (B760 Pro RS/D4), 2026-12-03, baza `7ba30d70ab6be2f07024d72d56a906c7e465f4e0`.

Plan buduje AD-8 „Długi Home = klawisz Windows”: zmiana w `InputPolicy.OnKey` (gałąź Home), `InputHolds.SyncMode`, `Orchestrator.Home/Osk/Leave` (warunek `Phase == Press`, `home` `long` → `SendKey` 0x5B) i trzy nowe pliki testów (polityka, Orchestrator, symulator polityka → Orchestrator → `KeyInjectionPump`). Decyzje `(auto)` w Design Notes. Testy i build: nie uruchamiane w tym etapie (brak zmian kodu). Live: `not-applicable`, `live checks off`.
