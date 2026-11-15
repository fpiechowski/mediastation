---
title: 'Back pilota przy otwartej klawiaturze w Netflixie zamyka klawiaturę i cofa do MediaStation Home'
type: 'bugfix'
ticket: '21'
created: '2026-11-15'
status: 'ready-for-dev'
baseline_revision: '742907b1f964e1b49fe5a86731ee6cade98d57e6'
route: 'full'
route_source: 'pinned'
risk: 'high'
review: ''
review_source: ''
lenses_ran: []
review_loop_iteration: 0
followup_review_recommended: false
context: []
warnings: [oversized]
deferred: []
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
- [ ] `InputHub.cs`, `RawInputReader.cs` -- szwy bez zmiany zachowania -- AC1
- [ ] `MediaStation.App.Tests.csproj`, `NativeMethods.txt`, `InputHubOskBackTests.cs` -- test tabeli z macierzy na stanie z zadania 1, czyli przed zmianą `OskTrace`. Asercje `action` dochodzą w zadaniu 4. Plik ma też strażnika: każdy klucz `back`/`home` w `keys` i `gamepad` pliku `input.json` ma przypadek w teście. Wynik idzie do Implementation Notes: test przechodzi, a `git diff --stat 7c4f632 -- src/` pokazuje tylko szwy (dowód kryterium 3) -- AC1, AC4
- [ ] `OrchestratorLoopTests.cs` -- test wpisów `oskClosed` z `action` przed zmianą. Zapisać FAIL w Implementation Notes -- AC2
- [ ] `Orchestrator.Osk.cs`, `OrchestratorLoop.cs` i istniejące oczekiwania z Code Map. Do testów z zadania 2 dochodzą asercje `action`. Mutacje, każda ma dać FAIL i wrócić: (A) Home bez `Action`; (B) `Action` przy `CloseOskAfterExit` -- AC2
- [ ] `check-osk-netflix.ps1`, `steps-11-search.ps1`, `check-run-entries.ps1` -- według Code Map -- AC2, AC5
- [ ] `architecture-mediastation.md`, `.memlog.md`, `deferred-work.md` -- według Code Map i Design Notes -- AC6
- [ ] Verification -- uruchomić polecenia i zapisać wyniki w Implementation Notes -- AC3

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

## Plan Change Log

## Review Triage Log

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
