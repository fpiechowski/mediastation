---
title: 'Back pilota przy otwartej klawiaturze w Netflixie zamyka klawiaturę i cofa do MediaStation Home'
type: 'bugfix'
ticket: '21'
created: '2026-11-15'
status: 'in-progress'
baseline_revision: '742907b1f964e1b49fe5a86731ee6cade98d57e6'
route: 'full'
route_source: 'pinned'
risk: 'high'
review: 'thorough'
review_source: 'pinned'
lenses_ran: [blind-hunter, edge-case-hunter, verification-gap, intent-alignment]
review_loop_iteration: 0
followup_review_recommended: true
context: []
warnings: [oversized]
deferred:
  - summary: >-
      Szybki podwójny Back (dwa key-down 0xA6) zamyka klawiaturę, a drugi Back w trybie app + web idzie do strony, która może wyjść do shella; Back nie ma okna zlewania, które ma Home (HomeCoalesceMs).
    evidence: |-
      Nie zmierzone na żywo. InputPolicy.OnKey zlewa tylko Home (HomeCoalesceMs 250); test InputHubOskBackTests podaje całe naciśnięcie przed obsługą Orchestratora, więc wyścigu nie odtwarza. W B11 (DW-285) tego nie było: tam była jedna Action home/remote. Rozstrzygnięcie: zmiana reguły AD-8 o Back należy do Winstona.
    location: >-
      src/MediaStation.Core/Input/InputPolicy.cs (HomeCoalesceMs, OnKey); DW-290
    severity: low (unverified)
---

<intent-contract>

## Intent

**Problem:** W B11 (UM760, 10:55:08Z) Back pilota przy otwartej OSK miał zamknąć samą klawiaturę, a skończył się `oskClosed reason=exit` i `ShowShell`. Log nie mówił wprost, który przycisk to był. Ticket podał trzy hipotezy: (a) kod przycisku, (b) dwie Action z jednego naciśnięcia, (c) wyścig `source=remote`.

**Ustalone (plan, z logu i kodu):** wiersz 20867 `mediastation-2026-11-15.jsonl` to jedna Action `{"kind":"home","phase":"press","source":"remote"}` o 10:55:08.450Z, wciąż w trybie `osk`. Przed nią nie ma `oskActionApplied` z `close` ani `staleShowId`, a zaraz po niej idą `appStateChanged cause=Action`, `oskClosed exit` i `ShowShell`. Kod daje `home`+`remote` tylko z pary VK 0xAC + Consumer 0x0223 do 50 ms i z flagą `injected` (`InputPolicy.ResolveSource`, l. 482-507). Żadna droga nie zamienia 0xA6 ani 0x0224 w `home`. Produkt zrobił więc to, co R6 każe zrobić przy Home. Hipotezy (b) i (c) odpadają; zostaje (a): pilot wysłał AC Home. Nie wiadomo, czy użytkownik nacisnął Home, czy przycisk Back pilota wysłał Home. Hipoteza: ticket mówi, że w `osk` wpis `action` nie powstaje. To nieprawda dla Home i `Keyboard`, bo AD-13 (8.13) je zostawia.

**Approach:** Ticket rozstrzyga kryterium 3: zachowanie się nie zmienia, a plan zapisuje dowód. Do tego trzy rzeczy:
- **Kryterium 2:** `oskClosed` dostaje pole `action` (`back`, `home`, `keyboard`, `done`).
- **Kryteria 1 i 4:** test na prawdziwych `InputHub` i `InputPolicy`. Dostaje każdy kod `back` i `home` z `input.json` i sprawdza jego wynik w prawdziwym `Orchestrator`.
- **Kontrola na żywo:** `check-osk-netflix.ps1` sprawdza `action` i przy Back to, że shell się nie pokazał.

## Boundaries & Constraints

**Always:**
- Home zamyka OSK z `reason=exit` i pokazuje shell (R6, Done when 4).
- `reason` zostaje bez zmian dla każdego wyzwalacza.
- `action` to zamknięta lista. Nigdy nie niesie znaku i nie nazywa się `kind`, bo `Get-OskShowLeaks` liczy `kind` panelu jako wyciek.
- W `osk` dalej nie ma wpisu `action` dla strzałek, OK i Back (AD-13, R7).
- Szwy w `InputHub` i `RawInputReader` nie zmieniają zachowania. Callback hooka nadal woła `SyncClip()` przed decyzją.
- Komentarze, nazwy testów i komunikaty kontroli piszemy po angielsku, plan i rejestr po polsku.
- Commity po ścieżkach, nigdy `git add -A`. Bez push, tagu i scalania.

**Never:**
- Zmiana mapowania kodów, okna korelacji, reguły `source`, `HomeCoalesceMs`, routingu `osk`, kolejności komend `CloseOsk` ani reguły AD-8 o Back.
- Zmiana `web/`. Gdyby była potrzebna, budowa kończy się `blocked`, a kontrola pauzy nie biegnie (DW-166, DW-230).
- Nowy Command, Event albo rekord kontraktu (AD-16). `OskCloseRequested` i `SendOskAction` zostają bez zmian.
- Pole `source` w `oskClosed`.
- Zmiana asercji istniejących testów. Jedyny wyjątek: oczekiwany `OskTrace` dla zamknięć przez Home, Back, „Gotowe” i `Keyboard` dostaje samo `Action`, a słownik `oskClosed` w `OrchestratorLoopTests` dostaje samo `action`.
- Operacje zasilania i ekranu. Wpisywanie w okna użytkownika. `SendInput` z testów `dotnet test`.
- Zmiany w `.agents/skills/`, `AGENTS.md`, `epic-do-oceny`, `%TEMP%\ms-ctrl` i worktree `nimbalyst-trackers-integration`.

## I/O & Edge-Case Matrix

Tabela kodów z `tools/samples/config/input.json`. Plik na UM760 w `%LOCALAPPDATA%\MediaStation\config` ma tę samą treść. Stan każdego wiersza: OSK otwarta nad `netflix` (`web`, `Foreground`), tryb `osk`.

| Kod | Wejście w teście | Action | Oczekiwane |
|---|---|---|---|
| remote VK 0xA6 + Consumer 0x0224 ≤ 50 ms, `injected` | hub: HID, potem hook | back/press/remote | `SendOskAction{Back}`, po `OskCloseRequested{Back}`: `reason=back`, `action=back`, bez `ShowShell`, `netflix` `Foreground`, routing `app`/`web` |
| remote VK 0xA6 bez dowodu Consumer | hub: hook | back/press/keyboard | jak wyżej |
| remote VK 0xAC + Consumer 0x0223 | hub | home/press/remote | `reason=exit`, `action=home`, `HideOsk` przed `ShowShell`, `netflix` `Background`, routing `shell` |
| keyboard VK 0x1B | hub: hook | back/press/keyboard | jak Back |
| keyboard VK 0x24 | hub: hook | home/press/keyboard | jak Home |
| remote 0xA6: trzy key-down, potem key-up | hub: hook | jedna back | jedno zamknięcie, autorepeat bez Action |
| Consumer 0x0223 bez VK | hub: HID | brak | OSK otwarta, bez komend |
| pad `b` | `InputPolicy.OnGamepad` | back/press/gamepad | jak Back |
| pad `gamepadHome` (`back`+`start`) | `InputPolicy.OnGamepad` | home/press/gamepad | jak Home |
| `Keyboard` press, „Gotowe” (`OskCloseRequested{Done}`) | Orchestrator | — | `keyboard`/`keyboard`, `done`/`done` |
| `textFocusLost`, siatka `CloseOskAfterExit` | Orchestrator | — | `oskClosed` bez `action` |

</intent-contract>

## Code Map

- `src/MediaStation.App/Platform/Input/InputHub.cs`:
  - `HookCallback` (l. 333-367): po `_pointer.SyncClip()` zostaje tylko wywołanie nowej metody `internal bool DeliverKeyboardHook(uint message, in KBDLLHOOKSTRUCT data)`. Ta metoda robi to, co dziś robią l. 342-357: `KeyStroke`, `OnKey`, `Enqueue`, `ArmTimer`, a zwraca `Swallow`.
  - Nowa metoda `internal void DeliverHidConsumer(string devicePath, uint messageTime, ushort usage)` deleguje do `RawInputReader`.
  - `ArmTimer` (l. 471): przy `_window.IsNull` nic nie robi. Hook i Raw Input istnieją tylko po oknie (`Run`), więc produkcja się nie zmienia.
- `src/MediaStation.App/Platform/Input/RawInputReader.cs`: l. 161-163 (`OnHidConsumer`, `_enqueue`, `_armTimer`) przechodzą do `internal void DeliverHidUsage(string devicePath, long timeMs, ushort usage)`, wołanej przez `OnRawInput`. Czas w szwie huba to `_clock.Normalize(messageTime)`, ten sam zegar co hook.
- `src/MediaStation.Core/Orchestrator/Orchestrator.Osk.cs`:
  - nowy `public enum OskCloseAction { Back, Home, Keyboard, Done }`;
  - `OskTrace` (l. 20) dostaje `public OskCloseAction? Action { get; init; }` jako właściwość `init`, nie pole pozycyjne, z komentarzem;
  - `CloseOsk` (l. 160) przyjmuje akcję, a ustawiają ją l. 125 (Home), 132 (Keyboard) i 150 (Back/Done);
  - `CloseOskAfterExit` (l. 203) i `textFocusLost` (`Orchestrator.TextFocus.cs:60`) zostają bez `Action`.
- `src/MediaStation.App/Orchestrator/OrchestratorLoop.cs` `LogOsk` (l. 239-259): przy `Action` wpisuje `data["action"]` małymi literami.
- Testy:
  - `tests/MediaStation.App.Tests/MediaStation.App.Tests.csproj`: link `InputHub.cs`, `RawInputReader.cs`, `DevicePathCache.cs`, `RawInputBody.cs`, `RawInputReport.cs`, `XInputGamepadReader.cs`, `InputTimerDelay.cs` i każdego brakującego pliku, którego wymaga kompilacja. Brakujące symbole idą do `NativeMethods.txt`.
  - Nowy `tests/MediaStation.App.Tests/InputHubOskBackTests.cs`:
    - rig to `InputHub` bez `Start()`, prawdziwe `InputPolicy` z konfigiem wczytanym z `tools/samples/config/input.json` drogą produkcyjną `ConfigValidation` (`Load<InputConfig>`, `ConfigValidation.cs:63`; wzór odczytu `ConfigValidationTests.cs:1440-1460`) i `ActionQueue`;
    - Actions z kolejki idą do prawdziwego `Orchestrator` z otwartą OSK, wzór fixture to `tests/MediaStation.Core.Tests/OrchestratorOskTests.cs`;
    - routing testu bez `clipHwnd`;
    - wzory wejścia: `InputPolicyTests.cs:18-108` (`DonglePath`, `RemoteDevice`) i `HidKeyboardPolicyTests.cs:171-199`.
  - `tests/MediaStation.Core.Tests/OrchestratorLoopTests.cs` (wzór l. 1250-1305): nowy test wpisów `oskClosed` z `action` dla Back, Home, `Keyboard` i „Gotowe” oraz bez `action` dla `textFocusLost` i wyjścia przez `ProcessExited`. Przy Back dodatkowo bez `windowCommand ShowShell` i bez `appStateChanged`.
  - Oczekiwania, które dostają `with { Action = … }`, i nic więcej:
    - `tests/MediaStation.Core.Tests/OrchestratorOskTests.cs` l. 222 (`Keyboard`), 418 (Home) i 533 (teoria Back/Done, akcja według `reason`);
    - `OrchestratorOskClosingTests.cs` l. 329 (Home).
  - Bez zmian zostają `TextFocusLost` w `OrchestratorOskClosingTests.cs` l. 125 i wyjścia bez Home: `cdpLost`, `processExited`, `versionRejected`, `resumed` oraz przełączenia z zewnątrz (`OrchestratorOskClosingTests.cs` l. 357, 377, 411; `OrchestratorOskTests.cs` l. 630, 662). Mają `Action` `null`, co sprawdza decyzję o siatce.
  - Test `Osk_trace_has_no_text_property_besides_reason_and_app_id` (l. 830) przechodzi bez zmiany, bo `Action` to enum.
  - `LogActionSinkTests.cs:78-106` tylko do odczytu, ma przejść bez zmian.
- `tools/check-osk-netflix.ps1`:
  - `Wait-OskClosed` (l. 568) dostaje `[string]$Action`. Domyślnie: `back`→`back`, `done`→`done`, `keyboard`→`keyboard`; krok 6 (l. 1267) podaje `home`.
  - Przy `reason=back` funkcja sprawdza, że przez 1,5 s nie przyszło nowe `appStateChanged` `netflix` `foreground>background` ani `windowCommand` `ShowShell`.
  - Opis kroków na górze pliku dostaje zdanie o tym.
- `tools/check-netflix-dpad/steps-11-search.ps1` `Close-OskByBack` (l. 66-76): sprawdza `action back`.
- `tools/check-run-entries.ps1` (l. 264-282): nowy przypadek: `oskClosed` z `"action":"back"` daje `shows=1 action=0 applied=0 other=0 fields=0 marker=False`.
- `architecture-mediastation.md`:
  - AD-8 l. 394: `oskClosed` niesie `action?` (`back`, `home`, `keyboard`, `done`; brak przy `exit` bez Home i przy `textFocusLost`);
  - AD-13 l. 599: jedno zdanie, że `action` w `oskClosed` to rodzaj zamknięcia, jeden na pokaz, bez znaku;
  - oba ze znacznikiem `[ticket 8.21, 2026-11-15 (auto)]`; `.memlog.md` obok dostaje wpis `event`.
- `_bmad-output/initiative-mediastation-mvp/deferred-work.md`: `Update` w DW-285 (l. 2872) i nowy DW-290 (Design Notes, decyzja 4).

## Tasks & Acceptance

Kolejność 1 → 7. Wykonane zadanie oznaczyć `[x]`.

**Execution:**
- [x] `InputHub.cs`, `RawInputReader.cs` -- szwy bez zmiany zachowania -- AC1
- [x] `MediaStation.App.Tests.csproj`, `NativeMethods.txt`, `InputHubOskBackTests.cs` -- test tabeli z macierzy na stanie z zadania 1, czyli przed zmianą `OskTrace`. Asercje `action` dochodzą w zadaniu 4. Plik ma też strażnika: każdy klucz `back`/`home` w `keys` i `gamepad` pliku `input.json` ma przypadek w teście. Wynik idzie do Implementation Notes: test przechodzi, a `git diff --stat 7c4f632 -- src/` pokazuje tylko szwy (dowód kryterium 3) -- AC1, AC4
- [x] `OrchestratorLoopTests.cs` -- test wpisów `oskClosed` z `action` przed zmianą. Zapisać FAIL w Implementation Notes -- AC2
- [x] `Orchestrator.Osk.cs`, `OrchestratorLoop.cs` i istniejące oczekiwania z Code Map. Do testów z zadania 2 dochodzą asercje `action`. Mutacje, każda ma dać FAIL i wrócić: (A) Home bez `Action`; (B) `Action` przy `CloseOskAfterExit` -- AC2
- [x] `check-osk-netflix.ps1`, `steps-11-search.ps1`, `check-run-entries.ps1` -- według Code Map -- AC2, AC5
- [x] `architecture-mediastation.md`, `.memlog.md`, `deferred-work.md` -- według Code Map i Design Notes -- AC6
- [x] Verification -- uruchomić polecenia i zapisać wyniki w Implementation Notes -- AC3

**Acceptance Criteria:**
- AC1: Given test `InputHubOskBackTests` na prawdziwych `InputHub` (szwy) i `InputPolicy` z sample `input.json` oraz prawdziwym `Orchestrator`, when biegnie każdy wiersz macierzy, then:
  - każdy kod `back` daje jedno zamknięcie z `reason=back`, bez `ShowShell` i z `netflix` w `Foreground`;
  - każdy kod `home` daje `reason=exit`, shell i `Background`;
  - test przechodzi także na stanie z zadania 1 (kryterium 3).
- AC2: Given `dotnet test`, when zamykają Back, Home, `Keyboard` i „Gotowe”, then `oskClosed` ma `action` odpowiednio `back`, `home`, `keyboard`, `done`. Przy `textFocusLost` i wyjściu bez Home pola nie ma. W `osk` nie powstaje wpis `action` z klawiszem panelu. Test z zadania 3 pada przed zmianą, a mutacje A i B padają.
- AC3: Given pełne `dotnet test MediaStation.slnx` i `dotnet build -c Release`, when biegną, then oba kończą się kodem 0, bez nowych ostrzeżeń i bez zmian asercji poza wyjątkiem z Never.
- AC4: Given plan, when czyta się macierz, then każdy kod `back` i `home` z `input.json` (0xA6, 0xAC, 0x1B, 0x24, pad `b`, `gamepadHome`) ma swój wiersz, a strażnik z zadania 2 to wymusza.
- AC5: Given opublikowana gałąź, when E2E uruchamia raz `tools/check-osk-netflix.ps1` i raz `tools/check-netflix-dpad.ps1`, then:
  - obie kończą się kodem 0, `check-netflix-dpad.ps1` na krokach 1-17;
  - każde `oskClosed` ma oczekiwane `action`;
  - po każdym Back nie ma `ShowShell` ani `appStateChanged` `foreground>background` Netflixa;
  - Home (krok 6) daje `exit`/`home` i shell;
  - licznik `oskWindowActivated` to zero.
- AC6: Given architektura i rejestr, when czyta się AD-8 l. 394, AD-13, `.memlog.md`, DW-285 i DW-290, then:
  - AD-8 i AD-13 mają `action` ze znacznikiem `[ticket 8.21, 2026-11-15 (auto)]`;
  - `.memlog.md` ma wpis `event`;
  - DW-285 ma `Update` z dowodem z logu, hipotezą (a) i punktem odbioru;
  - DW-290 istnieje.

## Implementation Notes

**Maszyna:** UM760 (MEDIASTATION / F7BSI / EliteMini Series), sprawdzone komendą z AGENTS.md 2026-11-15 w sesji Dev 8.21. `baseline_revision` zostaje `742907b1f964e1b49fe5a86731ee6cade98d57e6`.

**Zadanie 1, szwy.** `InputHub.DeliverKeyboardHook(uint message, in KBDLLHOOKSTRUCT data)` przejął to, co callback robił po `SyncClip()` (`KeyStroke`, `OnKey`, `Enqueue`, `ArmTimer`, wynik to `Swallow`); `HookCallback` czyta strukturę i woła szew. `InputHub.DeliverHidConsumer(string, uint, int)` normalizuje czas zegarem huba i woła `RawInputReader.DeliverHidUsage(string, long, int)`, które robi to, co `OnRawInput` robił po odczycie raportu (`OnHidConsumer`, `_enqueue`, `_armTimer`). Typ `usage` to `int`, jak w `HidConsumerReport` (plan mówił `ushort`). **Odchylenie od Code Map:** `ArmTimer` przy `_window.IsNull` nie milczał, tylko wołał `KillTimer`/`SetTimer` na pustym oknie (z `SetTimer` powstałby timer wątku testu), więc dostał wczesny `return` przy braku okna. Produkcja bez zmiany: hook i Raw Input istnieją dopiero po oknie (`Run`), a po `ReleaseNativeResources` hook jest już zdjęty.

**Zadanie 2, dowód kryterium 3.** `InputHubOskBackTests` (12 przypadków) przechodzi na stanie z zadania 1, przed zmianą `OskTrace`: 12/12 zielone. `git diff --stat 7c4f632 -- src/` w tym stanie: tylko `InputHub.cs` i `RawInputReader.cs` (49 dodań, 18 usunięć, same szwy i wczesny `return`). Projekt testów linkuje `InputHub.cs`, `RawInputReader.cs`, `DevicePathCache.cs`, `RawInputBody.cs`, `RawInputReport.cs`, `XInputGamepadReader.cs` i `InputTimerDelay.cs`; do `NativeMethods.txt` doszło 22 symboli (okno, Raw Input, XInput, `KBDLLHOOKSTRUCT_FLAGS`). Rig: prawdziwy `InputHub` bez `Start()` (bez okna i hooków), `InputPolicy` z `tools/samples/config/input.json` przez `ConfigValidation.Validate`, prawdziwy `Orchestrator` z `netflix` w `Foreground` i otwartą OSK (`PageTextFocusReported`). Pętla testu robi to, co produkcyjna: stosuje `SetInputRouting` do `InputRoutingState`, odpowiada `PagePauseAnswered` na `SendPagePause` i, dla `SendOskAction` z Back, symuluje jedyną regułę panelu (Back zamyka pokaz: `OskCloseRequested{Back}`); osobny test pokazuje Back, którego panel nie zamienia w zamknięcie (rząd wariantów). Pad nie idzie przez hub (jego odpytywanie wymaga okna): `InputPolicy.OnGamepad`, a Actions do kolejki huba, jak w macierzy. Strażnik `Every_back_and_home_code_of_input_json_has_a_case` czyta klucze `back`/`home` z `devices[].keys`, `gamepad` i `gamepadHome` pliku i porównuje je z listą pokrytych kodów (0xA6, 0xAC, 0x1B, 0x24, `pad:b`, `pad:gamepadHome`).

**Zadanie 3, FAIL przed zmianą.** `OrchestratorLoopTests.Osk_closed_entries_name_the_closing_action_and_a_back_does_not_show_the_shell` na stanie bez `action`: `KeyNotFoundException: The given key 'action' was not present in the dictionary` przy pierwszej asercji `back["action"]` (reason `back` przeszedł, więc rig działa). Test prowadzi jedną pętlę przez Back, „Gotowe”, `Keyboard`, `textFocusLost`, Home i `ProcessExited`; przy Back sprawdza brak `windowCommand ShowShell` i brak nowego `appStateChanged`.

**Zadanie 4, `action`.** `OskCloseAction` (`Back`, `Home`, `Keyboard`, `Done`) i właściwość `init` `OskTrace.Action`; `CloseOsk(reason, restoreRouting, OskCloseAction? action = null)`; ustawiają ją Home, `Keyboard` i `OskCloseRequested` (Back, Done). `CloseOskAfterExit` i `textFocusLost` bez `Action`. `LogOsk` pisze `data["action"]` małymi literami. Oczekiwania z `with { Action = … }` i nic więcej: `OrchestratorOskTests` (`Keyboard`, Home, teoria Back/Done) i `OrchestratorOskClosingTests` (Home); test `Osk_trace_has_no_text_property_besides_reason_and_app_id` i `LogActionSinkTests` bez zmian i zielone. Mutacje: **(A)** Home bez `Action` daje 3 FAIL (`Home_in_osk_over_web_app_hides_first_then_leaves_the_app_with_one_routing`, `Home_closes_with_hide_osk_then_page_osk_before_the_pause_and_the_window_commands`, nowy test pętli); **(B)** `Action = Home` w `CloseOskAfterExit` daje FAIL w co najmniej 10 testach (m.in. `Every_exit_hides_the_keyboard_first_and_leaves_the_routing_to_the_exit` i `Every_exit_orders_hide_osk_then_page_osk_before_everything_else` dla `cdpLost`, `processExited`, `versionRejected`, `resumed`, oba `Switch_from_outside_*`). Obie cofnięte, kod bez mutacji.

**Zadanie 5, kontrole.** `Wait-OskClosed` dostaje `-Action` (domyślnie `back`→`back`, `done`→`done`, `keyboard`→`keyboard`; przy `exit` pusty znaczy „bez pola `action`”); krok 6 (Home) podaje `home`. Nowa funkcja `Assert-NoShellAfterBack` czeka 1,5 s po `oskClosed` i szuka w następnych wpisach `windowCommand ShowShell` i `appStateChanged` aplikacji `foreground>background`; woła ją `Wait-OskClosed` po każdym Back (dotyczy też kroków kursora). `Close-OskByBack` w `steps-11-search.ps1` sprawdza `action back`. `check-run-entries.ps1`: przypadek `leaks-oskClosed-with-an-action-name-is-not-a-panel-key`, wynik `shows=1 action=0 applied=0 other=0 fields=0 marker=False`. Opis kroków 5 i 6 na górze `check-osk-netflix.ps1` ma zdanie o tym. Żywe kontrole biegną w etapie E2E, tu tylko parsowanie i testy sondy.

**Zadanie 6, dokumenty.** AD-8 (ślad logu OSK) i AD-13 (wpis `action` panelu) ze znacznikiem `[ticket 8.21, 2026-11-15 (auto)]`, wpis `event` w `.memlog.md`, `Update` w DW-285 (dowód z logu, hipoteza (a), punkt odbioru) i nowy DW-290 (Back bez okna zlewania, severity low (unverified), owner Winston).

**Zadanie 7, weryfikacja (UM760).**
- `dotnet build MediaStation.slnx -c Release`: kod 0, 0 ostrzeżeń, 0 błędów.
- `dotnet test MediaStation.slnx`: pierwszy przebieg 3852/3854; padły `ForegroundTextSinkNotepadTests.The_foreground_gate_accepts_a_child_of_the_target_and_rejects_zero_and_a_closed_window` (20,9 s) i `ForegroundTextSinkNotepadTests.Polish_letters_a_space_and_one_erase_land_in_a_real_notepad_and_the_hook_gives_no_action` (24,8 s), oba z prawdziwym Notatnikiem w przebiegu równoległym z `MediaStation.Core.Tests`. Trzy powtórzenia samej klasy `ForegroundTextSinkNotepadTests`: 5/5, 5/5, 5/5. Cały `MediaStation.App.Tests`: 104/104. Drugi pełny przebieg `MediaStation.slnx`: 3854/3854, kod 0. Te testy nie dotykają zmienionego kodu (bramka foreground i wpisywanie do Notatnika), więc to niestabilność pod obciążeniem, nie skutek zmiany; zapisane jako obserwacja, bez DW.
- `tools/check-run-entries.ps1` i `tools/check-checks-module.ps1`: kod 0 w `powershell` i w `pwsh`.
- Parser AST `tools/check-osk-netflix.ps1` i `tools/check-netflix-dpad/steps-11-search.ps1`: 0 błędów w `powershell` i w `pwsh`.
- `git diff --stat 742907b -- web/`: puste, więc kontrola pauzy nie biegnie (DW-166, DW-230).
- Audyt macierzy: wiersze z OSK nad `netflix` mają testy w `InputHubOskBackTests` (Back: `remote-0xA6+consumer-0x0224`, `remote-0xA6-no-consumer`, `keyboard-0x1B`, `pad-b`; autorepeat: `remote-0xA6-autorepeat` i `A_remote_back_key_held_down_gives_one_close_and_no_action_from_autorepeat`; Home: `remote-0xAC+consumer-0x0223`, `keyboard-0x24`, `pad-gamepadHome`; sam Consumer 0x0223: `Consumer_home_alone_gives_no_action_and_leaves_the_keyboard_open`). Wiersze `Keyboard`/„Gotowe” pokrywają `OrchestratorOskTests` (teoria Back/Done, `Keyboard`) i test pętli; `textFocusLost` i siatka `CloseOskAfterExit`: `OrchestratorOskClosingTests` (`Action` `null`) i test pętli (`textFocusLost`, `ProcessExited`). Wszystkie uruchomione i zielone w pełnym przebiegu.
- E2E (fp-e2e): nie biegło w tym etapie (aplikacja, `check-osk-netflix.ps1`, `check-netflix-dpad.ps1`).

## Plan Change Log

## Review Triage Log

### 2026-11-15 — Review pass
- verdicts: 20 findings — high 0, medium 5, low 9, false 6, maybe-false 0
- findings:
  - `[low]` `[defer]` Blind: tabela nie odtwarza wyścigu dwóch Back (DW-290), bo `Rig.Feed` dostarcza całe naciśnięcie przed `Pump` — prawdziwe, ale to znany wpis DW-290 (Back bez okna zlewania, owner Winston, zmiana reguły AD-8 poza zakresem); liczbę Action przy autorepeat sprawdza przypadek `remote-0xA6-autorepeat` teorii (`Assert.Single(actions)`), więc część o autorepeat jest `false`; trafia do `deferred`.
  - `[medium]` `[patch]` Blind: strażnik `Every_back_and_home_code_of_input_json_has_a_case` porównuje `input.json` z ręczną listą `CoveredCodes`, a nie z przypadkami — usunięty przypadek nie wywala strażnika. Poprawka: jedna mapa przypadek→kod (`BackCaseCodes`, `HomeCaseCodes`) zasila teorie i strażnika, a strażnik sprawdza też liczbę przypadków.
  - `[low]` `[reject]` Blind: strażnik czyta tylko `tools/samples/config/input.json`, nie plik wdrożony na UM760 — plan zapisuje, że plik w `%LOCALAPPDATA%\MediaStation\config` ma tę samą treść, a kod kafelka `0xA6`→`home` nie istnieje w żadnym z nich; łatanie wymagałoby czytania konfiguracji użytkownika w teście.
  - `[false]` `[reject]` Blind: nowe pole tylko powtarza to, co log już pokazał, brak opt-in śladu surowego zdarzenia — `TracingInputTarget` (`MS_INPUT_TRACE=1`) milczy w trybie `osk` z założenia AD-13, więc nie złapałby tego zdarzenia, a ticket prosi o rodzaj Action w `oskClosed`, nie o ślad klawisza.
  - `[low]` `[reject]` Blind: DW-285 `Update` powołuje się na wiersz logu, którego nie ma w repo — `Update` podaje numer wiersza, czas, treść Action i następujące wpisy; kopiowanie logu do repo to dane użytkownika (R7), nie warto.
  - `[low]` `[patch]` Blind: DW-290 ma `low (unverified)`, brak wyzwalacza i punktu odbioru dla dwóch szybkich Back — severity zostaje (decyzja 4 planu), do `reason` dopisany punkt odbioru z dwoma szybkimi Back i oczekiwanym logiem.
  - `[low]` `[patch]` Blind: asercje negatywne testu pętli bez czekania mogą przejść pustą — krok Back kończy się routingiem `app`, a `ShowShell` mógłby wyjść tylko z późniejszego kroku; na końcu testu doszła asercja na cały przebieg (po wszystkich krokach: `ShowShell` tylko z Home i wyjścia procesu, jedno `foreground>background`).
  - `[false]` `[reject]` Blind: `Assert-NoShellAfterBack` ma nieokreślone `$AppId`, liczy wpisy od początku logu i porównuje `-eq` — `$AppId` jest zdefiniowane w `check-osk-netflix.ps1:119` w zakresie skryptu, `Get-Count` i `Get-RunEntries -ProcessId` liczą wpisy tego samego przebiegu (ten sam strumień), a `-eq` vs `-ceq` na `appId` jest bez skutku; 1,5 s snu na każdy Back to koszt wymagany przez plan (AC5).
  - `[false]` `[reject]` Blind: ostrzejszy kontrakt `Wait-OskClosed` fałszywie czerwieni inne wywołania z `exit` — jedyne wywołanie z `-Reason 'exit'` to krok 6 (Home), który dostał `-Action 'home'` (grep po pliku).
  - `[medium]` `[patch]` Blind: `check-netflix-dpad/steps-11-search.ps1` sprawdza `action back`, ale nie brak `ShowShell` po Back, a AC5 tego wymaga w obu kontrolach — `Close-OskByBack` szuka teraz po zamknięciu `windowCommand ShowShell` i `appStateChanged` `foreground>background`.
  - `[false]` `[reject]` Blind: produkcja zmieniona pod testy (`ArmTimer`, sprzężenie projektu testów, `Dispose` bez `Start`, pad poza hubem) — wczesny `return` w `ArmTimer` jest opisany w Implementation Notes i nie zmienia produkcji (okno istnieje przed hookiem); `Dispose` bez `Start` kończy się na `!_started` i biegnie w każdym teście; pad idzie przez `InputPolicy.OnGamepad` zgodnie z macierzą planu.
  - `[low]` `[patch]` Blind: `OskCloseAction` opiera się na konwencji (parametr opcjonalny, `ToLowerInvariant`), doc zbitka — doc enuma poprawiony; parametr opcjonalny to świadomy wybór dla `textFocusLost` i siatki, a cztery napisy przypina test pętli.
  - `[low]` `[patch]` Edge: `WindowOskPort` prosi o zamknięcie `OskCloseKey.Back` także po nieudanym pokazaniu okna, więc `action=back` nie zawsze oznacza klawisz — `reason` już dziś miał to samo znaczenie; doc `OskCloseAction.Back` mówi o tym wprost.
  - `[medium]` `[patch]` Edge: strażnik porównuje `input.json` z ręczną tablicą, nie z przypadkami — ten sam korzeń co drugi wiersz, ta sama poprawka.
  - `[medium]` `[patch]` Edge: `Close-OskByBack` nie sprawdza braku `ShowShell` po Back — ten sam korzeń co wiersz o `check-netflix-dpad`, ta sama poprawka.
  - `[low]` `[reject]` Edge: jawne odwzorowanie `switch` zamiast `ToString().ToLowerInvariant()` — zmiana nazwy członka enuma wywali test pętli, który pinuje wszystkie cztery napisy; dodatkowy kod bez nowej ochrony.
  - `[medium]` `[patch]` Verification-gap: strażnik nie wiąże list przypadków z kodami — ten sam korzeń co drugi wiersz, ta sama poprawka.
  - `[false]` `[reject]` Intent: kryteria 3 i 4 każą testowi przechodzić na `7c4f632`, a nowy test się tam nie skompiluje — szwy są jedyną zmianą w `src/` poza polem logu; plan (decyzja 2 i zadanie 2) zapisuje dowód jako przejście testu na stanie z samymi szwami, a `git diff --stat 7c4f632 -- src/` w tym stanie pokazuje tylko `InputHub.cs` i `RawInputReader.cs`.
  - `[false]` `[reject]` Intent: oczekiwanie leży na sprzęcie (przycisk pilota), a test na modelu programowym — plan wprost zostawia kod przycisku (hipoteza (a)) następnemu odbiorowi UM760 (decyzja 5, kryterium 3 ticketu); kontrola na żywo wstrzykuje `source=keyboard`.
  - `[low]` `[defer]` Intent: szybki podwójny Back (hipoteza (b)) nie ma przypadku — to samo co pierwszy wiersz: DW-290, Winston; w B11 tego nie było.

## Design Notes

**Maszyna:** UM760 (MEDIASTATION / F7BSI / EliteMini Series), sprawdzone komendą z AGENTS.md 2026-11-15. Gałąź `ticket/8.21-back-pilota-przy-otwartej-klawiaturze-w-netflixie-zamyka-klawiat`, HEAD `742907b`; `git diff --stat 7c4f632 HEAD -- src tests tools web` jest puste. Plan powstał bez żywych przebiegów, z odczytu logu odbioru (bez tekstu wpisów).

**Decyzje (2026-11-15 (auto), plan 8.21):**
1. **Kryterium 3, nie poprawka.** Log nazywa Action (`home`, `remote`) i zamknięcie przez Home jest poprawne (R6), więc bez dowodu wady nie ma czego zmieniać. Odrzucone: zlewanie Home i Back albo opóźnianie Home w `osk`. Odwróciłoby to AD-8 (Home zawsze wychodzi) i należy do Winstona.
2. **Test na prawdziwym `InputHub` przez szwy.** Hub nie był dotąd linkowany do testów (8.20: tylko test tekstu źródła). Szwy obejmują to, co robi hub: flagę `LLKHF_INJECTED`, wspólny zegar hooka i `WM_INPUT` oraz kolejkę. Bez szwów nie da się podać mu zdarzeń bez sprzętu. `SendInput` z testu odrzucone: Consumer HID nie da się wstrzyknąć, a klawisz trafiłby do okna użytkownika.
3. **`action` jako enum na `OskTrace`.** Ma to pokazać w logu, co zamknęło OSK przy `exit`, czego `reason` nie rozróżnia. Odrzucone: nowe `reason` dla Home, bo kryterium 1 każe Home dawać `exit`; pole `source`, bo wymagałoby zmiany kontraktu `SendOskAction`/`OskCloseRequested` (AD-16). Pole wpisu logu to „Zmiana AD w budowie” (Notes epiki, 2026-11-11).
4. **DW-290 (obserwacja, severity low (unverified), owner Winston, AD-8):** Back nie ma okna zlewania, które Home ma (`HomeCoalesceMs` 250). Dwa szybkie key-down/key-up 0xA6 zamkną OSK, a drugi Back w `app` + `web` pójdzie do strony, która może wyjść do shella (`ExitBackToHome`). Objaw byłby jak w B11, ale z innym logiem (`reason=back`, potem `PageBackAnswered`/`TimerElapsed`). W B11 tego nie było. `status: open`.
5. **DW-285 `Update`:** zapisuje dowód z wierszy 20862-20875 i poprawia zdanie „log nie nazywa klawisza”. Punkt następnego odbioru na UM760: Back pilota przy otwartej OSK kilka razy. Oczekiwane `oskClosed back/back`. Każde `action home remote` w trakcie pokazu z zamiarem Back to sprzęt (przycisk wysyła AC Home) albo pomyłka przycisku; rozstrzyga to użytkownik. `status: open` do odbioru.
6. **`followup_review_recommended: false`** na etapie planu. Notes ticketu wymagają niezależnego przeglądu przed scaleniem, a zleca go Ticket lead.

## Verification

**Commands:**
- `dotnet build MediaStation.slnx -c Release` -- expected: kod 0, bez nowych ostrzeżeń
- `dotnet test MediaStation.slnx` -- expected: kod 0. W Implementation Notes: przejście AC1 na stanie z zadania 1, FAIL z zadania 3, mutacje A i B. Gdy test pada przy scalaniu: nazwa testu i 3 powtórzenia
- `powershell -NoProfile -ExecutionPolicy Bypass -File tools/check-run-entries.ps1` i `tools/check-checks-module.ps1`, to samo przez `pwsh -NoProfile -File` -- expected: kod 0
- parser AST `tools/check-osk-netflix.ps1` i `tools/check-netflix-dpad/steps-11-search.ps1` w `powershell -NoProfile` i `pwsh -NoProfile` -- expected: 0 błędów
- `git diff --stat 742907b -- web/` -- expected: puste (inaczej `blocked`)
- E2E (fp-e2e stage):
  - `dotnet publish src/MediaStation.App -c Release -r win-x64 --self-contained true`, potem raz `powershell -NoProfile -ExecutionPolicy Bypass -File tools/check-osk-netflix.ps1`. Expected: kod 0, `action` i brak shella po Back jak w AC5, zero `oskWindowActivated`. Pilot odłożony, mysz w spoczynku (A9, DW-268).
  - Raz `powershell -NoProfile -ExecutionPolicy Bypass -File tools/check-netflix-dpad.ps1`. Expected: kod 0 (kroki 1-17). „Nie dotyczy” tylko z przyczyn spoza kodu: bramka profilu, `limit`, blokada foreground, brak sesji Netflixa. Krok 13 tylko jako DW-262 z nazwą.
  - Gałąź `source=remote` (Consumer HID pilota) na żywo nie biegnie, bo kontrola wstrzykuje `source=keyboard`. Pokrywa ją AC1 w `dotnet test`, a odbiór UM760 ją powtarza (DW-285). E2E zapisuje to jawnie.
  - `tools/check-netflix-pause.ps1` nie biegnie (DW-166, DW-230; bez zmian `web/`).
  - Bez operacji zasilania i ekranu. Port CDP Netflixa to 9224. Bez dodatkowych OK na koncie.

## Auto Run Result

Etap planowania (2026-11-15): status `ready-for-dev` (halt after planning). Maszyna: UM760 (MEDIASTATION / F7BSI / EliteMini Series), HEAD `742907b1f964e1b49fe5a86731ee6cade98d57e6`. Kod `src/`, `tests/`, `tools/` i `web/` taki sam jak na `7c4f632`.

**Przyczyna (z logu i kodu).** W B11 pilot wysłał jedną Action `home`/`remote`. Wiersz 20867 `mediastation-2026-11-15.jsonl`, 10:55:08.450Z, w trybie `osk`, bez wcześniejszego zamknięcia przez Back. Kod przypisuje `home` i `remote` tylko parze AC Home 0x0223 + VK 0xAC, a zamknięcie poszło zgodnie z R6. Hipotezy (b) i (c) odpadają. Zostaje (a), kod przycisku pilota, do sprawdzenia w następnym odbiorze (decyzja 5).

**Droga.** Kryterium 3 ticketu: zachowanie Back i Home się nie zmienia. Budowa robi cztery rzeczy:
- pole `action` w `oskClosed` (kryterium 2, decyzja 3);
- test tabeli kodów na prawdziwych `InputHub` przez szwy, `InputPolicy` i `Orchestrator` (kryteria 1 i 4, decyzja 2);
- asercje `action` i braku shella po Back w `check-osk-netflix.ps1`;
- zapis w AD-8 i AD-13 („Zmiana AD w budowie”), `Update` DW-285 oraz nowy DW-290 (Back bez okna zlewania, właściciel Winston).

Bez zmian `web/`, więc kontrola pauzy nie biegnie. Ten etap nie biegł na żywo i nie zmienił kodu. `followup_review_recommended: false` (decyzja 6); niezależny przegląd z Notes ticketu zleca Ticket lead.

### Etap budowy (Dev 8.21, 2026-11-15, UM760 (MEDIASTATION / F7BSI / EliteMini Series))

Status: `built`. Przegląd `thorough` (cztery soczewki: Blind Hunter, Edge Case Hunter, Verification Gap, Intent Alignment) wykonany w tej sesji; niezależny przegląd w osobnej sesji z Notes ticketu zleca Ticket lead.

**Zmiana.** Ticket rozstrzygnięty według kryterium 3 (bez zmiany zachowania Back i Home) plus kryteria 2 i 4:
- `oskClosed` niesie `action` (`back`, `home`, `keyboard`, `done`; brak przy `textFocusLost` i wyjściu bez Home);
- test `InputHubOskBackTests` jedzie przez prawdziwy `InputHub` (szwy), `InputPolicy` z `input.json` i `Orchestrator` dla każdego kodu `back` i `home` (0xA6, 0xAC, 0x1B, 0x24, pad `b`, `gamepadHome`) i przechodzi też na stanie z samymi szwami;
- kontrole `check-osk-netflix.ps1` i `check-netflix-dpad` sprawdzają `action` i brak `ShowShell` po Back;
- AD-8, AD-13, `.memlog.md`, DW-285 `Update` (przyczyna: jedna Action `home`/`remote`, hipoteza (a)) i nowy DW-290.

**Pliki.**
- `src/MediaStation.App/Platform/Input/InputHub.cs`, `RawInputReader.cs`: szwy `DeliverKeyboardHook`, `DeliverHidConsumer`, `DeliverHidUsage`, wczesny `return` w `ArmTimer` bez okna.
- `src/MediaStation.Core/Orchestrator/Orchestrator.Osk.cs`: `OskCloseAction`, `OskTrace.Action`, `CloseOsk` z akcją.
- `src/MediaStation.App/Orchestrator/OrchestratorLoop.cs`: `action` w wpisie `oskClosed`.
- `tests/MediaStation.App.Tests/` (`InputHubOskBackTests.cs`, `MediaStation.App.Tests.csproj`, `NativeMethods.txt`), `tests/MediaStation.Core.Tests/` (`OrchestratorLoopTests.cs`, `OrchestratorOskTests.cs`, `OrchestratorOskClosingTests.cs`).
- `tools/check-osk-netflix.ps1`, `tools/check-netflix-dpad/steps-11-search.ps1`, `tools/check-run-entries.ps1`.
- `architecture-mediastation.md`, `.memlog.md`, `deferred-work.md`.

**Przegląd (20 findings: medium 5, low 9, false 6).**
- Patche (5 wpisów po zgrupowaniu): strażnik wiązany z przypadkami (3 soczewki), brak `ShowShell` po Back w `check-netflix-dpad` (2 soczewki), asercja na cały przebieg w teście pętli, punkt odbioru w DW-290, doc `OskCloseAction` (w tym Back z portu OSK).
- Odroczone: szybki podwójny Back (DW-290, `deferred` we frontmatterze).
- Odrzucone: wszystkie wiersze `reject` w Review Triage Log, każdy z powodem.

**Weryfikacja (UM760, po poprawkach przeglądu).** `dotnet build MediaStation.slnx -c Release`: kod 0, 0 ostrzeżeń. `dotnet test MediaStation.slnx`: 3854/3854 (pierwszy przebieg przed przeglądem 3852/3854 z dwiema niestabilnymi próbami z prawdziwym Notatnikiem w `ForegroundTextSinkNotepadTests`, 3x5/5 w izolacji, dalsze dwa pełne przebiegi zielone). `check-run-entries.ps1`, `check-checks-module.ps1`: kod 0; parser AST obu zmienionych skryptów: 0 błędów w `powershell` i `pwsh`; `git diff --stat 742907b -- web/`: puste. Mutacje A i B padają, test pętli padał przed zmianą (Implementation Notes). Żywe kontrole (E2E) nie biegły.

**`followup_review_recommended: true`.** Dwa wpisy `medium` zostały załatane. Niezweryfikowane ryzyko: poprawka przeglądu w `Close-OskByBack` (`check-netflix-dpad/steps-11-search.ps1`) i `Assert-NoShellAfterBack` (`check-osk-netflix.ps1`) szukają `ShowShell` i `foreground>background` po zamknięciu liczonym porządkowo w logu przebiegu; biegły tylko testy parsera i `check-run-entries`, żywo dopiero w etapie E2E.

**Ryzyka resztkowe.** Przyczyna B11 (kod przycisku Back pilota, hipoteza (a)) zostaje do odbioru UM760 (DW-285 `Update`); gałąź `source=remote` na żywo nie biegnie, bo kontrola wstrzykuje `source=keyboard`, pokrywa ją `InputHubOskBackTests`. Dwa testy `ForegroundTextSinkNotepadTests` wolniejsze pod obciążeniem (przebieg równoległy z `MediaStation.Core.Tests`).

## E2E checks

Maszyna: UM760 (MEDIASTATION / F7BSI / EliteMini Series). HEAD `311e3175a7b4590da26d3fb42fce4e006e75467d`. Czas: 2026-11-15 ok. 13:25-13:35 (czas lokalny). Sesja E2E 8.21, próba 1.

Build: `dotnet publish src/MediaStation.App -c Release -r win-x64 --self-contained true` kod 0.

| Scenariusz | Co dowodzi | Polecenie | Wynik | Dowód |
|---|---|---|---|---|
| S1 | AC5: `oskClosed` z `action`, brak `ShowShell` po Back, Home `exit`/`home`, `oskWindowActivated` 0 | `powershell -NoProfile -ExecutionPolicy Bypass -File tools/check-osk-netflix.ps1` | could-not-run | kod 2, `VERDICT not applicable: ...\MediaStation\profiles\netflix is in use; close its browser and retry`; skrypt nie wystartował żadnego kroku |
| S2 | AC5: `check-netflix-dpad.ps1` kroki 1-17 (`Close-OskByBack` z `action back` i brakiem shella) | `powershell -NoProfile -ExecutionPolicy Bypass -File tools/check-netflix-dpad.ps1` | could-not-run | kod 2, ten sam komunikat, żaden krok nie biegł |
| S3 | gałąź `source=remote` na żywo | nie biegnie z założenia (kontrola wstrzykuje `source=keyboard`) | not-applicable | pokrywa ją `InputHubOskBackTests` (AC1) i odbiór UM760 (DW-285) |
| S4 | kontrola pauzy | nie biegnie (DW-166, DW-230; bez zmian `web/`) | not-applicable | `git diff --stat 742907b -- web/` puste |

Przyczyna S1/S2 (spoza zmiany): proces `msedge.exe` PID 54464 (start 2026-11-15 11:43:03, `--user-data-dir=...\MediaStation\profiles\netflix --remote-debugging-port=9224`) z dziećmi trzyma profil `netflix`; jego proces rodzica (PID 30652) już nie istnieje, nie ma procesu `MediaStation.exe`. Wygląda na osierocony Edge po wcześniejszej sesji odbioru (domysł). Nie zamykałem go: to okno konta użytkownika i decyzja Ticket lead; po jego zamknięciu wystarczy powtórzyć oba polecenia.

E2E verdict: could-not-run

### Attempt 2

Maszyna: UM760 (MEDIASTATION / F7BSI / EliteMini Series). HEAD `f1a626707491ed9f9d3e736cbda2ac2cbeb52702` (kod z `311e317`). Czas: 2026-11-15, przebiegi 12:27-12:37Z. Sesja E2E 8.21 #2. Profil `netflix` wolny (żaden `msedge.exe` z `profiles\netflix`, port 9224 wolny, `MediaStation.exe` nie biegł); pilot odłożony, mysz w spoczynku.

Build: `dotnet publish src/MediaStation.App -c Release -r win-x64 --self-contained true` kod 0.

| Scenariusz | Co dowodzi | Polecenie | Wynik | Dowód |
|---|---|---|---|---|
| S1 | AC5: `oskClosed` z `action`, brak `ShowShell` po Back, Home `exit`/`home`, `oskWindowActivated` 0 | `powershell -NoProfile -ExecutionPolicy Bypass -File tools/check-osk-netflix.ps1` | pass | kod 0, `VERDICT PASS`; dowody `%LOCALAPPDATA%\MediaStation\logs\osk-netflix-evidence-20261115-122703`; log `mediastation-2026-11-15.jsonl`, appId `netflix-osk-check`, 13 pokazów: `back/back` (pokazy 1, 5, 6, 8, 9, 11, 12, 13: osiem), `exit/home` (2, 3, 4, 7), `done/done` (10); `oskWindowActivated` 0; 0 wpisów `action` z klawiszem panelu |
| S2 | AC5: `check-netflix-dpad.ps1` kroki 1-17, `Close-OskByBack` z `action back` i brakiem shella | `powershell -NoProfile -ExecutionPolicy Bypass -File tools/check-netflix-dpad.ps1` | pass | kod 0, `VERDICT PASS`, kroki 1-17 (15 „nie dotyczy”: brak `-EpisodePrompts`, jak w poleceniu); krok 13 przeszedł, bez wyłączenia DW-262; dowody `...\logs\netflix-dpad-evidence-20261115-123117`; `oskClosed` appId `netflix-dpad-check`, pokazy 1-4: `reason=back action=back` |
| S3 | gałąź `source=remote` (Consumer HID) na żywo | nie biegnie z założenia (kontrola wstrzykuje `source=keyboard`) | not-applicable | pokrywa ją `InputHubOskBackTests` (AC1), odbiór UM760 (DW-285) |
| S4 | kontrola pauzy | nie biegnie (DW-166, DW-230; bez zmian `web/`) | not-applicable | `git diff --stat 742907b -- web/` puste |

Gałąź, która na żywo nie wystąpiła: `source=remote` z Consumer 0x0223 (S3). `action=home` w logu żywym pochodzi z kroku 6 `check-osk-netflix` (Home wstrzyknięty jako klawiatura). Brak `ShowShell` po Back sprawdziły same kontrole (`Assert-NoShellAfterBack` w S1, `Close-OskByBack` w S2); oba przeszły, więc po żadnym Back nie było `ShowShell` ani `foreground>background` Netflixa. Obserwacja: w logu S1 `ShowShell` występuje po Home (`exit/home`), jak w R6; żaden nie następuje po `back`.

E2E verdict: pass

### Attempt 3

Maszyna: UM760 (MEDIASTATION / F7BSI / EliteMini Series). HEAD `6ab9bb7cecabba7916ad129aefbca558c930061c` (końcowy, po niezależnym przeglądzie). Czas: 2026-11-15, przebiegi 12:52-13:03Z. Sesja E2E 8.21 #3. Przed startem: żaden `msedge.exe` z `profiles\netflix`, port 9224 wolny, `MediaStation.exe` nie biegł; pilot odłożony, mysz w spoczynku.

Build: `dotnet publish src/MediaStation.App -c Release -r win-x64 --self-contained true` kod 0.

| Scenariusz | Co dowodzi | Polecenie | Wynik | Dowód |
|---|---|---|---|---|
| S1 | AC5 + nowy `Get-ShellAfterOskClose` na żywo: `action` w `oskClosed`, brak `ShowShell` i `foreground>background` po Back, Home `exit`/`home`, `oskWindowActivated` 0 | `powershell -NoProfile -ExecutionPolicy Bypass -File tools/check-osk-netflix.ps1` | pass | kod 0, `VERDICT PASS`; dowody `%LOCALAPPDATA%\MediaStation\logs\osk-netflix-evidence-20261115-125300`; appId `netflix-osk-check`, 13 pokazów; 0 wpisów `action` z klawiszem panelu; `oskWindowActivated` 0 w logu; krok 7 zapisał jawnie, że ścieżka odroczonego przywrócenia kursora nie biegła na żywo (pokrywa ją `dotnet test`, 8.20) |
| S2 | AC5: `check-netflix-dpad.ps1` kroki 1-17 | `powershell -NoProfile -ExecutionPolicy Bypass -File tools/check-netflix-dpad.ps1` | fail | kod 1, `VERDICT FAIL (1 problems)`: krok 14 `watch-keys-held`; dowody `...\logs\netflix-dpad-evidence-20261115-125709`; `Close-OskByBack` (kroki z OSK) bez uwag: 4 pokazy `netflix-dpad-check`, każdy `reason=back action=back`, bez problemu o shellu |
| S3 | gałąź `source=remote` (Consumer HID) na żywo | nie biegnie z założenia (kontrola wstrzykuje `source=keyboard`) | not-applicable | pokrywa ją `InputHubOskBackTests` (AC1), odbiór UM760 (DW-285) |
| S4 | kontrola pauzy | nie biegnie (DW-166, DW-230; bez zmian `web/`) | not-applicable | `git diff --stat 742907b -- web/` puste |

Wpisy `oskClosed` z logu `mediastation-2026-11-15.jsonl` z przebiegów tej próby (12:52-13:03Z): `back/back` x11 (7 w S1 + 4 w S2), `done/done` x1, `exit/home` x4; każdy ma oczekiwane `action`. Skan `Get-ShellAfterOskClose` w S1 (`Assert-NoShellAfterBack`) i w S2 (`Close-OskByBack`) nie zgłosił `ShowShell` ani `foreground>background` po żadnym Back; `ShowShell` występuje tylko po Home (kroki 2-4 i 7 w S1). Gałąź, która na żywo nie wystąpiła: `source=remote` z Consumer 0x0223 (S3).

**fail S2, krok 14:**
- Oczekiwane: `check-netflix-dpad.ps1` kod 0, kroki 1-17 (jedyne dopuszczone wyłączenie: krok 13, DW-262; ten przeszedł).
- Zaobserwowane: `13:02:03.471   PROBLEM: watch-keys-held: 10.04 s from t0 after 0 presses, expected within 10`; końcowo `VERDICT FAIL (1 problems)` i `- [14] watch-keys-held: 10.04 s from t0 after 0 presses, expected within 10`. Kroki 1-13 i 15-17 bez problemów.
- Gdzie prawdopodobnie przyczyna (domysł): niestabilny pomiar czasu kroku 14 w odtwarzaczu (granica 10 s przekroczona o 0,04 s), ta sama rodzina co `watch-keys-held` i `watch-keys-paused-left` z DW (Update 2026-11-14, budowa 8.9: raz czerwony, w powtórzeniu zielony). Zmiana 8.21 nie dotyka `web/`, `InputPolicy` ani odtwarzacza, a krok 14 nie otwiera OSK; w próbie 2 na `f1a6267` ten sam krok przeszedł. Nie powtarzałem przebiegu (brief: raz każda kontrola), więc to nie jest rozstrzygnięte; to decyzja Ticket lead, czy powtórzyć S2 bez zmiany kodu.

E2E verdict: fail

### Attempt 4

Maszyna: UM760 (MEDIASTATION / F7BSI / EliteMini Series). HEAD `21bdb2216f0b309997be78849ffc1e1383e88de5` (kod bez zmian względem `6ab9bb7`: `git diff 6ab9bb7 --stat` tylko plan i `build-metrics.jsonl`). Czas: 2026-11-15, przebiegi 13:05-13:15Z. Sesja E2E 8.21 #4. Przed startem: żaden `msedge.exe` z `profiles\netflix`, port 9224 wolny, `MediaStation.exe` nie biegł; pilot odłożony, mysz w spoczynku.

Build: `dotnet publish src/MediaStation.App -c Release -r win-x64 --self-contained true` kod 0.

| Scenariusz | Co dowodzi | Polecenie | Wynik | Dowód |
|---|---|---|---|---|
| S1 | AC5 + `Get-ShellAfterOskClose` na żywo: `action` w `oskClosed`, brak `ShowShell` po Back, Home `exit`/`home`, `oskWindowActivated` 0 | `powershell -NoProfile -ExecutionPolicy Bypass -File tools/check-osk-netflix.ps1` | pass | kod 0, `VERDICT PASS`; dowody `%LOCALAPPDATA%\MediaStation\logs\osk-netflix-evidence-20261115-130516`; 13 pokazów, 0 wpisów `action` z klawiszem panelu; krok 7 zapisał jawnie, że ścieżka odroczonego przywrócenia kursora nie biegła na żywo (pokrywa ją `dotnet test`, 8.20) |
| S2 | AC5: `check-netflix-dpad.ps1` kroki 1-17 | `powershell -NoProfile -ExecutionPolicy Bypass -File tools/check-netflix-dpad.ps1` | pass | kod 0, `VERDICT PASS`, kroki 1-17 (15 „nie dotyczy”: brak `-EpisodePrompts`); krok 14 `watch-keys-held` przeszedł (`back in 0 presses, 9,35 s from t0`, limit 10 s), więc czerwony krok 14 z próby 3 (10,04 s) był niestabilnym pomiarem czasu, nie skutkiem zmiany 8.21; dowody `...\logs\netflix-dpad-evidence-20261115-130925` |
| S3 | gałąź `source=remote` (Consumer HID) na żywo | nie biegnie z założenia (kontrola wstrzykuje `source=keyboard`) | not-applicable | pokrywa ją `InputHubOskBackTests` (AC1), odbiór UM760 (DW-285) |
| S4 | kontrola pauzy | nie biegnie (DW-166, DW-230; bez zmian `web/`) | not-applicable | `git diff --stat 742907b -- web/` puste |

Wpisy `oskClosed` z `mediastation-2026-11-15.jsonl` z obu przebiegów (13:05-13:15Z): 17 wpisów, `back/back` x12, `exit/home` x4, `done/done` x1; ani jeden bez `action`; `oskWindowActivated` 0. Skany `Get-ShellAfterOskClose` w S1 i `Close-OskByBack` w S2 nie zgłosiły `ShowShell` ani `foreground>background` po żadnym Back. Gałąź, która na żywo nie wystąpiła: `source=remote` z Consumer 0x0223 (S3); `action=home` pochodzi z Home wstrzykniętego jako klawiatura.

E2E verdict: pass

## Independent review

Sesja Review 8.21 (`bmad-review`, pełny przegląd), 2026-11-15, ran on UM760 (MEDIASTATION / F7BSI / EliteMini Series). Treść: diff gałęzi względem `742907b` (bez planu), `claims` = ten plan, `also_consider` = ryzyko z `## Auto Run Result` (skan `ShowShell` i `foreground>background` po zamknięciu liczonym porządkowo). Soczewki: adversarial, edge-case-hunter, verification-gap (structure i prose nie dotyczą diffu kodu). Przegląd z planu bez zaufania; żywe kontrole nie biegły (E2E próba 2 przeszła na `f1a6267`).

**Wynik: 26 findings (adversarial 16, edge-case 8, verification-gap 2): patch 16 (w 10 grupach niżej, bo kilka ma wspólny korzeń), defer 4 (DW-291 1, DW-292 1, DW-293 2), reject 6.**

**Patche:**
1. **Skan „bez shella po Back” nie widział zmiany stanu z kroku zamknięcia** (wszystkie trzy soczewki: adv 1, edge 1 i claim AC5, vg 1). `OrchestratorLoop` pisze `appStateChanged` (l. 332) przed `oskClosed` (l. 414), a oba helpery patrzyły tylko na wpisy po `oskClosed`. Poprawka: nowa czysta funkcja `Get-ShellAfterOskClose` w `tools/MediaStation.Checks.psm1`; skan od `oskOpened` pokazu (bez niego od wpisu po poprzednim `oskClosed`) do zamknięcia i 1,5 s po nim według `ts`, nigdy dalej niż do następnego `oskOpened`.
2. **Kotwica porządkowa i dwie kopie kodu** (adv 2, 6; edge 4; vg 2). Pokaz znajduje się po `showId` z wpisu `oskClosed`, a nie po liczeniu zamknięć. `Assert-NoShellAfterBack` i `Close-OskByBack` wołają tę samą funkcję z tym samym filtrem `appId` (dpad: `netflix-dpad-check`, wcześniej bez filtra).
3. **Okno bez granicy** (adv 3). Po zamknięciu skan biegnie najwyżej `-WindowMs` 1500 według `ts`. Ślad: odtworzenie bez granicy na prawdziwym logu E2E fałszywie czerwieniło pokaz 8 `check-osk-netflix` i pokaz 4 `check-netflix-dpad` (późniejsze kroki), a z granicą już nie.
4. **Sen 1,5 s przesuwał budżety i pomiary** (adv 8, edge 3). `Wait-OskClosed` sprawdza shell po czekaniu na `pageOskDelivered` i ukrycie okna, i śpi tylko resztę z 1,5 s od zauważenia zamknięcia. Krok 5 (blur pola po 800 ms) i krok kursora („2,5 s po zamknięciu”) odkładają sprawdzenie (`-DeferShellCheck`, `Complete-BackShellCheck`) na po swoim pomiarze.
5. **Brak testu offline helperów** (vg 1, 2). `tools/check-run-entries.ps1` dostał 11 przypadków `shell-*`: czysty Back, zmiana stanu przed zamknięciem, Home innego pokazu, sam Home, inna aplikacja, shell po zamknięciu, następny pokaz kończy skan, brak `oskOpened`, nieznany `showId`, w oknie i poza oknem czasu.
6. **Strażnik pomijał mapy `hid`** (adv 9, edge 5 i claim AC4). Strażnik czyta też `devices[].hid` (`back`/`home` jako `hid:<klucz>`) i bierze `keys` przez `TryGetProperty`. W sample nie ma takiego wpisu, więc lista kodów się nie zmienia.
7. **Tautologiczna asercja strażnika** (adv 13): usunięta, a komentarz mówi, co naprawdę wiąże mapy z teoriami.
8. **Teza „prawdziwy hub” w summary klasy** (adv 11). Summary `InputHubOskBackTests` mówi teraz, że pad idzie do `InputPolicy.OnGamepad`, a Actions z terminów (long, repeat, okno zlewania Home) są poza tabelą, bo hub bez okna nie uzbraja timera.
9. **Lista eksportów modułu**: `check-checks-module.ps1` zna nową funkcję (`$moved`), a opis nie podaje już nieaktualnej liczby „12 helpers”.
10. **Komentarze kroków** `Wait-OskClosed`, `Assert-NoShellAfterBack` i `Close-OskByBack` opisują nowy zakres skanu.

**Odroczone (rejestr):**
- **DW-291:** brak licznika `foregroundChanged owner=shell` (adv 5). Bez żywego przebiegu nie da się wykluczyć fałszywej czerwieni.
- **DW-292:** `action=back` także przy samozamknięciu `WindowOskPort` po błędzie (adv 15). Rozróżnienie zmienia kontrakt (AD-16), a decyzja należy do Winstona.
- **DW-293:** budżet 1,5 s krótszy od najdłuższej drogi `ShowShell` (adv 4, edge 2). AC5 ustala 1,5 s.
- Szybki podwójny Back zostaje w DW-290 bez zmian (wcześniejszy przegląd; ta sesja nie dała o nim nowego findingu).

**Odrzucone (z powodem):**
- **Adv 7, parsowanie całego logu przy każdym Back:** E2E próba 2 przeszła w normalnym czasie (S1 12:27-12:31Z z 13 pokazami). Zła linia JSON nie przesuwa już kotwicy, bo kotwicą jest `showId`.
- **Adv 10, DW-285 oparty na sample zamiast na wdrożonym `input.json`:** sprawdzone na UM760. `%LOCALAPPDATA%\MediaStation\config\input.json` (993 B, 2026-10-26) i `tools/samples/config/input.json` mają ten sam SHA-256 `11b305b3…a5c577`, a `diff` jest pusty.
- **Adv 12, panel symulowany zawsze zamyka na Back:** przypadek `A_back_the_panel_does_not_turn_into_a_close_leaves_the_keyboard_and_the_app_alone` pokrywa Back bez zamknięcia. Reguły panelu ma `OskPanelModel` z własnymi testami, a ticket dotyczy Orchestratora.
- **Adv 14, test pętli bez czasu na ustalenie:** `LogWindowManagerPort` w teście loguje synchronicznie, a na końcu testu jest asercja na cały przebieg (wcześniejszy przegląd).
- **Adv 16, brak testu `Action == null` dla każdego wyjścia:** vg potwierdza, że równość rekordów w `OrchestratorOskClosingTests` i `OrchestratorOskTests` przypina `Action` `null` dla `cdpLost`, `processExited`, `versionRejected`, `resumed` i przełączeń z zewnątrz. Mutacja B z Implementation Notes dała FAIL w co najmniej 10 z tych testów.
- **Edge 6, `ArmTimer` bez okna po `ReleaseNativeResources` gubi termin bez błędu:** przed zmianą to samo wywołanie szło do `KillTimer`/`SetTimer` z pustym oknem, też bez zgłoszenia. Hook jest wtedy zdjęty, więc nowe zdarzenia nie przychodzą.

**Weryfikacja (UM760, po patchach):**
- `dotnet build MediaStation.slnx -c Release`: kod 0, 0 ostrzeżeń, 0 błędów.
- `dotnet test MediaStation.slnx`: kod 0, 3854/3854.
- `tools/check-run-entries.ps1`: kod 0 w `powershell` i `pwsh`, 99 PASS, w tym 11 nowych `shell-*`.
- `tools/check-checks-module.ps1`: kod 0 w `powershell` i `pwsh`.
- `tools/check-dpad-verdict.ps1`, `check-watch-keys-prompt.ps1`, `check-dpad-title-steps.ps1` i `check-dpad-login-step.ps1` (merge check dla `tools/check-netflix-dpad/`): każdy kod 0, 0 FAIL. W `web/` `npm run contracts` kod 0, a `npm test` 52 pliki i 1990/1990.
- Parser AST pięciu zmienionych skryptów: 0 błędów w obu edycjach.
- `git diff --stat 742907b -- web/`: puste.
- **Odtworzenie offline na prawdziwym logu** `mediastation-2026-11-15.jsonl`, tylko odczyt, bez aplikacji. `Get-ShellAfterOskClose` dla każdego `oskClosed`:
  - E2E S1 (pid 38836): 8 zamknięć Back i jedno `done`, każde `shell=0 left=0`; 4 zamknięcia Home, każde `shell=1 left=1`.
  - E2E S2 (pid 6320): 4 zamknięcia Back, każde `0/0`.
  - B11 (pid 30652): każde zamknięcie `back` daje `0/0`, a każde `exit` daje `shell≥1 left=1`.

  Nowy skan daje więc zero na zielonych przebiegach i liczy `foreground>background` z kroku zamknięcia przez Home. Stary skan, który patrzył tylko na wpisy po `oskClosed`, tego by nie zobaczył.
- Żywe kontrole nie biegły ponownie (brief). Zmiana w `check-osk-netflix.ps1` i `steps-11-search.ps1` dotyczy tylko asercji po Back i kolejności czekania. Kolejny żywy przebieg obu kontroli (E2E albo odbiór) potwierdzi ją na żywo.

**Zmienione pliki:**
- `tools/MediaStation.Checks.psm1`, `tools/check-checks-module.ps1`, `tools/check-run-entries.ps1`;
- `tools/check-osk-netflix.ps1`, `tools/check-netflix-dpad/steps-11-search.ps1`;
- `tests/MediaStation.App.Tests/InputHubOskBackTests.cs`;
- `deferred-work.md` (DW-291, DW-292, DW-293) i ten plan.

Bez zmian w `src/`.
