---
title: 'Refactor sweep'
type: 'refactor'
ticket: '11'
created: '2026-11-14'
status: 'built'
baseline_revision: 'cf5ab3089c3c30f9f8d1000b54dc6e637ea8e734'
route: 'full'
route_source: 'auto'
risk: 'medium'
review: 'thorough'
review_source: 'pinned'
lenses_ran: [blind-hunter, edge-case-hunter, verification-gap, intent-alignment]
review_loop_iteration: 0
followup_review_recommended: true
context:
  - '{project-root}/_bmad-output/initiative-mediastation-mvp/architecture-mediastation/architecture-mediastation.md'
warnings: [oversized]
deferred: [DW-256, DW-257, DW-258]
---

<intent-contract>

## Intent

**Problem:** Epika osk zostawiła w rejestrze (`deferred-work.md`) odroczone porządki z wpisów 1–10 i 12 oraz z epic-netflix-stabilization: szwy bez testów (`GamepadPoller`, `RawInputReader`, adapter hooka myszy, port okna OSK), komentarze o `adoptionPending` i o wpisach awarii, duplikacja i luki w `tools/`, driver Netflixa z podsystemem panelu w jednym module (`driver.ts`).

**Approach:** Zamknięta lista pozycji (tabela w Design Notes), każda z dowodem wykonania albo uzasadnieniem odrzucenia i `Update` w rejestrze. Sweep nie zmienia zachowania produktu ani werdyktów kontroli; co zmieniłoby zachowanie (`blocked` dla Winstona, nowe wpisy, żywy przebieg konta) zostaje poza sweepem z nowym właścicielem.

## Boundaries & Constraints

**Always:** Lista zamknięta na starcie (Design Notes, tabela); nic się do niej nie dopisuje w trakcie (DW-26). Zachowanie bez zmian: `dotnet test` i `npm test` zielone, te same logi i kody wyjścia kontroli. Komentarze i nazwy testów w kodzie po angielsku. Wydzielenie panelu z `driver.ts` trzyma reguły AD-6: bez niezaufanych zdarzeń klawiatury, ring `inset` tylko przez `focus.set`, bez nowej wartości `PageActionTarget`, każdy hak zostaje w tej samej grupie „Wyjątków haków”, `panelAction` przed `syncPrompt` w `onAction`, `syncPanel` przed `syncPrompt` w `onTick`. Zmiany `tools/*.ps1` przechodzą `merge_checks` z `_bmad/custom/fp-orchestrator.toml`. Nowe testy tylko w istniejących projektach testowych (linkowanie plików źródłowych jak dotąd).

**Never:** Zmiana zachowania produktu albo werdyktu kontroli na koncie. Żywy przebieg sondy `tools/osk-overlay-probe/run.mjs`, `probe-slow-netflix.mjs` i `netflix-watch-panel-probe.mjs`. Operacje zasilania i ekranu (`SC_MONITORPOWER`). DW-198, DW-219 (epika 13) i DW-175 (epic-deploy-resilience). Poziom wpisów logu (`failed`/`warn`/`info`) bez zmiany. Rozszerzanie listy; scope wypchnięty z innej story to nowy wpis DW od DW-256.

## I/O & Edge-Case Matrix

| Scenariusz | Stan / wejście | Oczekiwane zachowanie | Błąd |
|---|---|---|---|
| Szew `GamepadPoller` | odczyt XInput: błąd, sukces, `ERROR_DEVICE_NOT_CONNECTED` (1167), wyjątek | jeden raport na przejście w błąd, reset po sukcesie i po 1167, jedna migawka niedostępności | wyjątek odczytu raportowany jak dziś |
| Cache ścieżek `RawInputReader` | uchwyt zerowy, trafienie, błąd odczytu | zerowy: `null` bez raportu; trafienie bez ponownego odczytu; błąd raportowany i niecache'owany | bez wyjątku |
| Sekwencja zdarzenia myszy | klik w `osk` poza oknem, clip zdjęty przez inny proces | odczyt clipu systemu przed `SyncClip`; klik połknięty; jeden odczyt routingu na zdarzenie | bez wyjątku |
| Obcy foreground przy clipie | `IsForegroundManaged` = false | clip zwolniony, zdarzenie nie połknięte | bez wyjątku |
| `OskWindowExecutor.Show` | okno widoczne po kilku odpytaniach / nigdy | widoczność w ≤ 200 ms liczonych `Stopwatchem`; nigdy: `warn` jak dziś | `warn`, bez wyjątku |
| Wyścig `Hide(n)` z `OnShow(n)` na dwóch wątkach | `Show(n)` zablokowany w `Present`, `Hide(n)` i `ShowShell` z drugiego wątku | `SW_HIDE` przed przywróceniem shella, brak `SetWindowPos(SHOW)` dla `n` | bez wyjątku |
| `Update-FirstPlaying` | późniejsza próbka grająca; próbka `t = 0`; próbka niegrająca (paused, `onWatch` false, `view` false, `readyState` < 3, `d` null) | pierwsza grająca zostaje; `t = 0` zostaje; niegrająca nie zapisuje | zwraca `$null` dla niegrającej bez zapisu |
| `Test-LockOwnerAlive` bez źródła czasu startu | oba źródła dają `$null` | `$true` (zajęty) zgodnie z regułą z AGENTS.md; źródło z godziną wcześniej: `$false` | bez wyjątku |
| Warunek wstępny kontroli (already running, profil, port) w pięciu kontrolach | warunek spełniony | `VERDICT could not run`, kod 2 | zamiast `throw` (kod 1) |

</intent-contract>

## Code Map

Numery wierszy z rozpoznania na `cf5ab30`; część z rejestru jest nieaktualna, w nawiasie poprawny.

- `src/MediaStation.App/Platform/Input/GamepadPoller.cs` -- `TryReadGamepad` (l. 80-84) woła `PInvoke.XInputGetState`; `_gamepadFaulted`, `MarkGamepadUnavailable` (l. 141-151), ścieżka wyjątku (l. 55-66); `BuildGamepadButtons` używa `WIN32_ERROR` i `XINPUT_GAMEPAD_BUTTON_FLAGS`. Szew: delegat odczytu `(uint Result, ushort Buttons)`; typy Win32 zastąpić stałymi 0 i 1167 oraz maskami `ushort`, żeby plik dał się linkować do `MediaStation.Core.Tests` (jak `ClipCursorGate`).
- `src/MediaStation.App/Platform/Input/RawInputReader.cs` -- `DevicePath` (l. 181-231): cache ścieżek urządzeń. Wydzielić `DevicePathCache(Func<nint,(string? Path,int? Error)> read, Action<string,int?> report)` bez typów CsWin32; dwa `GetRawInputDeviceInfo` i blok `fixed` zostają w delegacie produkcyjnym. `OnRawInput` poza zakresem (wymaga CsWin32 i bajtów `RAWINPUTHEADER`).
- `src/MediaStation.App/Platform/Input/PointerInput.cs`, `InputHub.cs` (`MouseHookCallback`, l. 358-381) -- sekwencja: `PointerStrokeOf` (czyta `_routing.Current`, `GetClipCursor` przed przeliczeniem clipu: to daje poprawny punkt lądowania DW-220) → `SyncClip` (czyta routing drugi raz) → `OnPointer`. Dodać `PointerInput.Process(...)` (skalary zamiast `MSLLHOOKSTRUCT`, jeden odczyt routingu, przeciążenie `SyncClip(InputRouting)`), opcjonalne delegaty szwów w konstruktorze (`measure`, `readSystemClip`, `apply`, `isManaged`) z domyślnymi wartościami = dzisiejsze metody; hook woła `Process`. Trzeci odczyt w `InputPolicy.OnPointer` zostaje (zmiana `IInputTarget` poza zakresem). Testy: `tests/MediaStation.App.Tests` (CsWin32; linkować `PointerInput.cs`, dopisać symbole do `NativeMethods.txt`, jeśli trzeba); istniejące `PointerLandingTests`, `PointerPolicyTests` w Core.Tests dostają clip systemu jako stałą, więc zamiana kolejności linii przechodziłaby bez nowego testu.
- `src/MediaStation.App/Platform/Window/OskWindowExecutor.cs` -- `Show`: pętla `for (i<40 && !IsVisible) _delay(5 ms)` (l. 59-62), `started` w zasięgu (l. 51). Dodać `&& Stopwatch.GetElapsedTime(started) < 200 ms`, zostawić `VisiblePolls` jako limit pomocniczy (testy wstrzykują pusty `_delay`); poprawić komentarz. Testy: `OskWindowExecutorTests` (Core.Tests), `OskWindowHarnessTests` (`visibleMs`).
- `src/MediaStation.App/Platform/Window/Win32WindowManagerPort.cs` (l. 49-56) -- jedyny konstruktor tworzy `new Win32WindowApi()`; dodać `internal` przeciążenie z `IWindowApi`, publiczny łańcuchuje. `tests/MediaStation.App.Tests/OskWindowHarnessTests.cs` (l. ~252 buduje prawdziwy port): nowy test wyścigu `Hide(n)`/`OnShow(n)` z fałszywym `IWindowApi` bezpiecznym wątkowo (blokada wokół `Calls`; kopia `OskWindowExecutorTests.Api` albo plik linkowany jak `RecordingLog.cs`); `WindowOskPort.OnShow` sprawdza `closedThrough` pod `_gate` (l. 352-360).
- Komentarze DW-217 (poprawne lokalizacje): `src/MediaStation.Core/Orchestrator/Orchestrator.cs:379-380`, `src/MediaStation.App/Hosts/Browser/BrowserHost.cs:74-75`, `tests/**/OrchestratorAdoptionPendingTests.cs:10` -- wymienić wszystkie komendy `SendPage*`, które niosą `AdoptionPending` (w kodzie: `SendPageAction`, `SendPageBack`, `SendPagePause`, `SendPagePrepareClose`, `SendPageOsk`, `AppCommands.cs` l. 42-89; sprawdzić względem AD-14 „Okno adopcji” i nie przepisywać liczby z pamięci). `src/MediaStation.App/Hosts/Browser/BrowserHost.Transport.cs:352` i `src/MediaStation.App/Orchestrator/OrchestratorLoop.cs:210-211` -- przepisać nawias o `processExited` i `appStateChanged` według AD-14 („Ślad” `closeResolved`, `architecture-mediastation.md:619`, „Wejście w Failed”): własny wpis awarii to `cdpLost` albo `pageMessageRejected` na `warn`; `processExited` to `info` hosta; poziom wpisów bez zmiany. `src/MediaStation.App/Platform/Audio/AudioManagerCache.cs:72`: nie przenosić `item(index)` w strażnika (zmieniłoby zachowanie: wyjątek COM przestałby przerywać skan); poprawić tylko komentarz, jeśli jest niejasny.
- `src/MediaStation.App/Hosts/Browser/BrowserHost.Probe.cs` (`ProbeAdoptedDocumentAsync`, l. ~303-314), `BrowserHost.Reconnect.cs` (`CheckDocument`, l. ~288) -- DW-137: tylko komentarz „znany limit” (okno adopcja → odpowiedź strony); test `AdoptionProbe_answer_on_a_renewed_channel_is_no_channel_without_a_reload_and_the_reconnect_reports_ready` (`BrowserHostTests.AdoptionProbe.cs:286`) już pilnuje dzisiejszego zachowania.
- `src/MediaStation.App/Platform/Input/ForegroundTextSink.cs`, `KeyInjectionPump.cs` -- DW-25/DW-251/DW-247: tylko komentarz klasy: brak kontraktu kolejności między dwoma wątkami `SendInput`, odstęp 10 ms działa wewnątrz `ForegroundTextSink`; bez zmiany kodu wykonawczego.
- `web/page/drivers/netflix/driver.ts` (1179 linii) -- panel: funkcje `openPanel`..`resetPanel` (l. 487-770), stałe `PANEL`, `PANEL_BUTTON`, `PLAYER`, `CONTROL`, `PANEL_ITEM`, `PANEL_COLUMNS`, `PanelColumn`, `PANEL_WAIT_MS`, `PANEL_DISMISS_MS`, `WAKE_EVENTS`, `LEAVE_EVENTS` (l. 69-90), stan `panelOpening`, `panelClosing`, `panelRing`, `panelDismiss`, `watchingVisibility` (l. 323-336); wywołania w driverze: l. ~459, 909-910, 1021, 1061, 1078-1081, 1112-1115. Panel potrzebuje z drivera: `overlayButtons` (zależy od `BUTTON`, `CHROME`, `shownOnWatch`, `PROMPTS`), `withoutScroll`, `WATCH_VIEW`, typu `ActionTarget`. Nowe moduły: `watch-dom.ts` (liść: `WATCH_VIEW`, `PROMPTS`, `PANEL`, `CHROME`, `BUTTON`, `shownOnWatch`, `overlayButtons`, `overlayMain`, `withoutScroll`) i `watch-panel-controller.ts` (eksporty: `openPanel`, `panelAction`, `syncPanel`, `resetPanel`, `closePanel`, `giveUpOpening`, `dropPanelRing`, `PANEL_WAIT_MS`, `PANEL_DISMISS_MS`); bez importu `driver.ts` z modułu panelu (cykl). `onPause` zostaje przy bezpośrednim zapytaniu `${WATCH_VIEW} ${PANEL}` (nie przez `openPanel`). `if (panelRing !== null) dropPanelRing(focus)` można zostawić. `tsconfig`: `noUnusedLocals`, `verbatimModuleSyntax` (`import type`). Bundle: `web/scripts/build-page.mjs` (esbuild, jeden IIFE) bierze nowe pliki sam.
- `web/page/drivers/netflix/watch-panel.test.ts:21-23` -- usunąć lokalne kopie `PANEL_WAIT_MS`/`PANEL_DISMISS_MS`, zaimportować z modułu panelu (`OPEN_MS`, `CLOSE_MS` to czasy Netflixa w teście, zostają).
- `tools/MediaStation.Checks.psm1` (`Test-LockOwnerAlive` l. ~263-269, `Export-ModuleMember` na końcu), `tools/check-checks-module.ps1` (`$moved` l. 58, eksport l. 380, `Get-LockGaps`, `$requiredProbes` ~344-352, case samotestu ~422) -- DW-182 (helper `Set-ChecksPSModulePath`, wywołanie wprost po `Import-Module` w `check-browserhost-errors.ps1:54`, `-reconnect.ps1:54`, `-tracer.ps1:59`, `check-smoke.ps1:74`, `bug23-monitor.ps1:93`; kopia w `check-browserhost-e2e.ps1:622` ma inną kolejność, nie ruszać), DW-202 (`return $true` przy braku obu źródeł; parametr `[scriptblock]$StartSource` dla samotestu; komentarze w module i `check-checks-module.ps1:33-34`), DW-184 (reguła `Get-LockGaps`: dopasowanie `(-Name\s+)?['"]MediaStation['"]` i 2-3 próbki w `$requiredProbes`).
- `tools/check-smoke.ps1` -- DW-184: wywołanie `Wait-ForegroundLock` + `Stop-CouldNotRun` przed testem „already running” (~l. 464); `Get-LiveBlocker` (l. ~242) zostaje; DW-210: l. 286-288 zwraca `$null`, gdy `-LastScreen` nie ma w logu, w obu trybach (wołający l. ~405 dostaje własny komunikat); `tools/check-run-entries.ps1` case `targets-last-screen-unknown-keeps-last` (~l. 190) zmienia oczekiwanie na `null`.
- `tools/check-browserhost-errors.ps1:339-340`, `-reconnect.ps1:143-145`, `-restart.ps1:359-360`, `-tracer.ps1:135-137`, `check-moonlight-return.ps1:170` -- DW-185: `throw` zamienić na `VERDICT could not run: ...` i `exit 2` (przed każdym `try`, bez sprzątania); poprawić nagłówki o kodach wyjścia.
- `tools/check-netflix-pause.ps1` -- DW-214: `$firstPlaying`/`$playingNow` (l. 2315-2321), `Test-PlayingProbe` (czysta) i `Update-FirstPlaying -Kept -Probe` nad `Invoke-SelfTest`, przypadki samotestu w `$cases` (l. ~786); druga połowa (`Invoke-OtherTitleWayBack` l. 491-492 bez sprawdzenia `onWatch`/`view`) poza zakresem: grozi nowym czerwonym na koncie; DW-217: przypadek `title id` (l. 982-984) bez `node` → linia `info: ... not applicable: node is not available` i `return` (jak `check-checks-module.ps1:437`), tekst `merge_checks` w toml „must be on PATH” sprawdzić; odstępy `$PauseExpression =` (l. 1448) i `card = $chosenVisited` (l. 2300).
- `tools/probe-slow-netflix.mjs` (`call`, l. ~117) -- DW-186 (część bezpieczna): strażnik `if (method === 'Runtime.enable') throw new Error('AD-1')`; `tools/netflix-watch-panel-probe.mjs` (l. 459, 463, 464, 466) -- DW-213: lokalna `const PANEL` zamiast literałów.
- `tools/osk-overlay-probe/run.mjs`, `Program.cs` -- DW-225 (czyste utwardzenie, bez żywego przebiegu): `exStyle` w wyniku M1 (`visibility()` l. ~322); limit czasu w `Cdp.send` (l. ~82); pominięcie odpowiedzi z innym `cmd` w `Overlay.send` (l. ~191); `child.stdin.on('error')` (l. ~167); zabicie prototypu po timeoucie `ready` (l. 140-146); `unclip` M5 w `finally` (l. ~412); `cleanup()` (l. ~629) z `try/catch` na krok; zapis wyników (l. 724-725) nie nadpisuje dowodu po wczesnej porażce ani z `--skip-netflix`; start usuwa stare `osk-overlay-probe-*` w `tmpdir()` (l. ~612). Sprawdzenie: `node --check`.
- Nie zmieniać: `InputPolicy`, kontrakty, `AudioManagerCache.item`, pętle pomiarowe sond, `ForegroundTextSink` poza komentarzem, `check-netflix-playback.ps1`, `check-netflix-dpad/steps-14-watch-keys.ps1`.

## Tasks & Acceptance

Kolejność: A → B → C → D. Wykonane zadanie oznaczyć `[x]` w pliku.

**Execution:**
- [x] `src/MediaStation.App/Platform/Input/GamepadPoller.cs`, `tests/MediaStation.Core.Tests/*` (csproj: linkowanie) -- szew odczytu XInput + testy przejść w błąd i migawki -- DW-224
- [x] `src/MediaStation.App/Platform/Input/RawInputReader.cs` (+ nowy plik `DevicePathCache`), testy Core.Tests -- wydzielenie i test cache ścieżek -- DW-224
- [x] `src/MediaStation.App/Platform/Input/PointerInput.cs`, `InputHub.cs`, `tests/MediaStation.App.Tests/*` -- `Process` z szwami, jeden odczyt routingu, testy kolejności, clipu zdjętego i obcego foreground (w tym kontekst DPI szwu, gdy da się wstrzyknąć skalę ≠ 96) -- DW-244
- [x] `src/MediaStation.App/Platform/Window/OskWindowExecutor.cs`, `OskWindowExecutorTests` -- limit 200 ms przez `Stopwatch` -- DW-231
- [x] `src/MediaStation.App/Platform/Window/Win32WindowManagerPort.cs`, `tests/MediaStation.App.Tests/OskWindowHarnessTests.cs` -- `internal` konstruktor z `IWindowApi` i test wyścigu `Hide`/`OnShow` -- DW-253
- [x] komentarze: `Orchestrator.cs`, `BrowserHost.cs`, `OrchestratorAdoptionPendingTests.cs`, `BrowserHost.Transport.cs`, `OrchestratorLoop.cs`, `BrowserHost.Probe.cs`/`Reconnect.cs` (DW-137), `ForegroundTextSink.cs`/`KeyInjectionPump.cs` (DW-25, DW-251) -- tylko komentarze, angielskie -- DW-217, DW-137, DW-25
- [x] `web/page/drivers/netflix/{watch-dom.ts,watch-panel-controller.ts,driver.ts}`, `watch-panel.test.ts` -- wydzielenie panelu i import stałych w teście, bez zmiany zachowania -- DW-212, DW-217
- [x] `tools/MediaStation.Checks.psm1`, `tools/check-checks-module.ps1`, pięć skryptów z DW-182 -- helper `PSModulePath`, `Test-LockOwnerAlive` + `-StartSource`, reguła `lock-required`, próbki -- DW-182, DW-202, DW-184
- [x] `tools/check-smoke.ps1`, `tools/check-run-entries.ps1`, pięć skryptów z DW-185 -- blokada przed „already running”, `-LastScreen` bez fallbacku, `could not run` zamiast `throw` -- DW-184, DW-210, DW-185
- [x] `tools/check-netflix-pause.ps1` -- `Update-FirstPlaying` z samotestem, `title id` bez `node` = nie dotyczy, odstępy -- DW-214, DW-217
- [x] `tools/probe-slow-netflix.mjs`, `tools/netflix-watch-panel-probe.mjs`, `tools/osk-overlay-probe/run.mjs` -- strażnik AD-1, `const PANEL`, utwardzenie runnera -- DW-186, DW-213, DW-225
- [x] `_bmad-output/initiative-mediastation-mvp/deferred-work.md` -- `Update` przy każdym ID z tabeli (wynik albo powód odrzucenia i nowy właściciel), `status: done` tylko dla w pełni zamkniętych, według kolumny „Rozstrzygnięcie” -- cała lista

**Acceptance Criteria:**
- Given lista zamknięta z Design Notes, when sweep jest gotowy, then każda pozycja ma dowód (test, build, diff) albo uzasadnienie odrzucenia, a jej wpis rejestru ma `Update` z datą i `(auto)`.
- Given zmiany kodu C# i `web/`, when `dotnet build`, `dotnet test`, `npm test` biegną, then przechodzą bez zmiany asercji istniejących testów (poza dodanymi i trzema asercjami zmienionymi przez 8.10 już na `master`).
- Given nowe testy z macierzy I/O, when biegną, then każdy wiersz macierzy ma test, który przeszedł.
- Given `tools/*.ps1`, when biegną samotesty i kontrole modułu z `merge_checks` w Windows PowerShell 5.1 i pwsh 7, then kod 0.
- Given sweep bez zmiany zachowania, when `check-osk-netflix`, `check-netflix-dpad` (kroki 1–17) i `check-netflix-pause` biegną raz z gałęzi po ostatniej zmianie kodu, then kod 0, z wyłączeniem kroku 9b pauzy (DW-230, czerwony też na `master`).

## Implementation Notes

Trasa `full`: zmiana znacznie powyżej 100 linii w C#, TypeScript i PowerShell; implementacja przez subagenta w kilku kolejnych wywołaniach (zadania `[x]` zostają zaznaczone).

## Plan Change Log

## Review Triage Log

### 2026-11-14 — Review pass
- verdicts: 34 findings — high 0, medium 2, low 24, false 8, maybe-false 0 (soczewki zgłosiły 13 + 12 + 4 + 3 pozycji; kilka zbiorczych pozycji rozbito na osobne wiersze po twierdzeniu; patche: 2 medium, 6 low)
- findings:
  - `[low]` `[patch]` (blind) opis `Update` DW-202 mówi „źródło z godziną wcześniej → wolny”, a kod i test dają „zajęty” — poprawiony tekst w rejestrze.
  - `[medium]` `[patch]` (blind, gap) 11 z 14 masek XInput wpisanych ręcznie bez asercji — dodane `Theory` na każdą maskę i test wszystkich bitów (`GamepadPollerTests`).
  - `[low]` `[patch]` (blind) DW-244 zamknięty jako `done`, choć część naprawy (DPI, prawdziwa sonda foreground, krok z ruchem i `LEFTDOWN`) nie powstała — wpis wrócił do `open` z zawężonym zakresem; DW-25 `done` zostaje (ticket prosił o decyzję, zapisaną).
  - `[low]` `[reject]` (blind) dwanaście kopii `PSModulePath` obok nowego pomocnika — plan wymienia pięć skryptów DW-182; pozostałe kopie są poprawne i poza listą, ich scalenie rozszerzałoby listę (DW-26).
  - `[low]` `[reject]` (blind, edge) `Set-ChecksPSModulePath` nadpisuje bezwarunkowo / przy pustych wartościach daje pusty ciąg — identyczne z jedenastoma istniejącymi kopiami; zachowanie bez zmian.
  - `[low]` `[reject]` (blind) wyrażenie `Get-LockGaps` bez lewej granicy — pasuje tylko szerzej, więc reguła co najwyżej łagodnieje na hipotetycznym `-like`; żaden skrypt tego nie robi.
  - `[low]` `[reject]` (blind, edge) `Get-PreconditionThrows` bada tylko `Clauses[0]` i listy skryptów są jawne — reguła pilnuje pięciu nazwanych skryptów, jak `lock-required`; rozszerzenie jest nową pracą.
  - `[low]` `[reject]` (blind) `check-smoke` czeka na blokadę przed krokami 1–2, więc zatrzymuje też kroki offline — to zamierzony skutek DW-184, opisany w nagłówku i w `Update`.
  - `[low]` `[reject]` (blind) odrzuceni „nowi właściciele bez numeru epiki” — brief nakazuje brzmienie „następna epika” albo „odbiór epiki na UM760”.
  - `[low]` `[reject]` (blind) `Process` ma siedem pozycyjnych skalarów i mapowanie `MSLLHOOKSTRUCT` w `InputHub` nie ma testu (też gap 4) — żywa kontrola `check-osk-netflix` (kod 0) klika wstrzykniętą myszą i dowodzi mapowania pól `flags` i `pt` na prawdziwym haku; zmiana na nazwane argumenty dotknęłaby kodu po bramkach.
  - `[low]` `[reject]` (blind) `DevicePathCache` nie ma ujemnego cache i eksmisji — zachowanie sprzed refaktoru zachowane celowo (test to pinuje).
  - `[low]` `[reject]` (blind, edge) test 200 ms używa realnego zegara (granice 200–600 ms) — przeszedł w trzech pełnych przebiegach; refaktor zegara na `TimeProvider` zmieniałby kod produkcyjny.
  - `[low]` `[reject]` (blind, edge) `keepEvidence` w `run.mjs` nie sprawdza `errors.local`/`errors.netflix`, `Overlay.send` przyjmuje odpowiedź bez `cmd`, czyszczenie `tmpdir()` po prefiksie, wyjątek `readdirSync` — utwardzenie sondy, której plan zabrania uruchamiać; to pochodna punktów 4, 5, 7 DW-225 i dalszy dryf jest poza listą.
  - `[low]` `[reject]` (blind) przypadek `title id` bez `node` jest nieodróżnialny od zielonego w podsumowaniu — mechanizm `Report` sprzed sweepu, DW-217 prosił o „nie dotyczy” przez linię `info`.
  - `[false]` `[reject]` (blind) polskie komentarze w `watch-dom.ts` — przeniesione dosłownie; AGENTS.md pozwala zmieniać język przy innej edycji tylko, gdy zmiana jest mała, a to przeniesienie bez edycji tekstu.
  - `[low]` `[reject]` (blind) stała `PANEL` w sondzie `.mjs` to dubel selektora bez testu zgodności — plan DW-213 świadomie ogranicza się do lokalnej stałej w sondzie, reszta odrzucona z powodem w tabeli.
  - `[low]` `[patch]` (edge) `Get-LastScreenTargets` przy braku jakiegokolwiek `pageScreen` i podanym `-LastScreen` zwraca cele całego logu — dodany zwrot `$null` i przypadek `targets-last-screen-without-any-screen-is-null`.
  - `[false]` `[reject]` (edge) `Set-ChecksPSModulePath` pusty — patrz wyżej, to samo co w kopiach.
  - `[low]` `[reject]` (edge) `Get-PreconditionThrows` pomija `elseif`/zagnieżdżenia — patrz wyżej.
  - `[low]` `[patch]` (edge) `Cdp.send` wycieka timer, gdy `ws.send` rzuca synchronicznie — dodany `try/catch` z `clearTimeout` i usunięciem wpisu.
  - `[low]` `[reject]` (edge) późna odpowiedź bez `cmd` albo z tym samym `cmd` w `Overlay.send` — pomiar identyfikatora żądania wymaga zmiany prototypu `Program.cs`; poza listą (patrz zbiorczy wiersz wyżej).
  - `[low]` `[reject]` (edge) `keepEvidence` — zbiorczy wiersz wyżej.
  - `[low]` `[reject]` (edge) usuwanie starych `osk-overlay-probe-*` — zbiorczy wiersz wyżej.
  - `[false]` `[reject]` (edge) strażnik `Runtime.enable` w `probe-slow-netflix.mjs` rzuca w wykonawcy obietnicy — odrzucenie obietnicy przerywa przebieg tak samo (Node kończy proces przy nieobsłużonym odrzuceniu), a strażnik chroni przed regresją AD-1, nie przed trybem błędu.
  - `[false]` `[reject]` (edge) test 200 ms może być niestabilny — patrz wyżej (trzy zielone przebiegi).
  - `[low]` `[reject]` (edge) `Test-LockOwnerAlive` „zajęty” przy nieznanym czasie startu odtwarza DW-138 — to dokładnie reguła z AGENTS.md (nieznany czas startu nie dowodzi ponownego użycia); DW-202 przywraca ją, `Wait-ForegroundLock` ma limit 240 min i kod 2.
  - `[low]` `[patch]` (edge) nagłówki `check-browserhost-errors` i `-restart` wymieniają „przeglądarkę na profilu”, której te skrypty nie sprawdzają — usunięte z tych dwóch nagłówków.
  - `[false]` `[reject]` (edge) „sweep nie zmienia kodów wyjścia” — to nieścisłość tekstu planu, nie kodu: zmiany kodów (DW-185, DW-184, DW-202, DW-225) są zamierzone, opisane w `Update` rejestru i w Auto Run Result; zapis w Boundaries dotyczy produktu.
  - `[medium]` `[patch]` (gap) reguła `lock-required` nie pilnuje nowej kolejności w `check-smoke` (pierwsze wywołanie to to w `Get-LiveBlocker`) — `Get-LockGaps` ocenia kolejność po pierwszym wywołaniu na najwyższym poziomie, dwa nowe przypadki w `$requiredProbes`; obie powłoki, kod 0.
  - `[low]` `[patch]` (gap) `watch-panel.test.ts` przejmuje czasy z kodu produkcyjnego i nie pilnuje zmierzonych 2 s i 5 s — dodany test przypinający `PANEL_WAIT_MS` i `PANEL_DISMISS_MS`.
  - `[low]` `[reject]` (gap) mapowanie `MSLLHOOKSTRUCT` → `Process` bez testu — jak wyżej (dowód na żywo: `check-osk-netflix`).
  - `[false]` `[reject]` (intent-alignment) czytanie „B: zero zmian także w `tools/`” — ticket mówi „bez zmiany zachowania” dla produktu, a DW-184/185/202/210 z listy opisują zmiany kontroli; sweep jest zgodny z czytaniem C/E.
  - `[false]` `[reject]` (intent-alignment) DW-231, 244, 253 spoza dosłownej listy — brief Build lead (punkt 2) wpisuje je na listę przez właściciela „8.11”/„sweep”; `Update` rejestru to potwierdza.
  - `[false]` `[reject]` (intent-alignment) w diffie nie ma zapisu żywych przebiegów — dowody są w planie (Verification, Auto Run Result), nie w diffie kodu.

## Design Notes

**Maszyna:** UM760 (MEDIASTATION / F7BSI / EliteMini Series), sprawdzone 2026-11-14 komendą z AGENTS.md. Gałąź `ticket/8.11-refactor-sweep` od `master` `cf5ab30`. Port CDP kafelka `netflix` 9224.

**Lista zamknięta (decyzja 2026-11-14 (auto), Build lead + ten plan).** „W” = zadanie w tym sweepie, „R” = odrzucone z powodem i nowym właścicielem, „Z” = tylko decyzja i komentarz.

| ID | Rozstrzygnięcie |
|---|---|
| DW-137 | **R/Z**: naprawa wymaga nowego stanu sesji (zmiana zachowania, AD-10 jej nie opisuje); w sweepie komentarz „znany limit”. Właściciel: następna epika (host przeglądarki). Zostaje `open`. |
| DW-167 | **R**: trzy algorytmy powrotu pozycji różnią się i wymagają żywego przebiegu na koncie (DW-166); wpis warunkowy. Zamykany jako niepodjęty z powodem. |
| DW-180 | **R**: zmiana pomiaru `t0` wymaga żywego przebiegu na koncie. Właściciel: następna epika Netflix. |
| DW-182 | **W** |
| DW-184 | **W** (kolejność blokady w `check-smoke` + utwardzenie reguły; bez śledzenia funkcji do pierwszego wywołania: odrzucone jako zbyt duże dla niskiej wagi) |
| DW-185 | **W** |
| DW-186 | **W/R**: strażnik `Runtime.enable` (W); `Target.setAutoAttach` i podłączenie przez `/json/version` odrzucone (żywy przebieg `check-smoke` na koncie). |
| DW-202 | **W** (przywraca regułę z AGENTS.md: nieznany czas startu = zajęty) |
| DW-210 | **W** |
| DW-211 | **R**: wymaga żywego przebiegu, wpływa tylko na czas; naprawa osłabia ochronę DW-165. |
| DW-212 | **W** |
| DW-213 | **W/R**: strażnik (DW-186) i `const PANEL` w sondzie (W); wspólny klient CDP, jedna implementacja powrotu pozycji, jedno `Stop-CouldNotRun` (reguły `stop-functions` sprawdzają definicję w każdym skrypcie), reguła blokady w `.mjs` (ścisłsza niż AGENTS.md; konsolidacja zmieniłaby zachowanie) i selektory poza sondą (`driver.ts`, `page-expressions.ps1` uruchamia merge checks D-pada) odrzucone. |
| DW-214 | **W** (pierwsza połowa); druga (`onWatch`/`view` w drodze powrotnej) odrzucona: nowy czerwony na koncie. |
| DW-217 | **W** (komentarze, import stałych, `title id`, odstępy); `AudioManagerCache.item` **R** (przeniesienie zmienia zachowanie skanu), komentarz zostaje. |
| DW-224 | **W** (szew gamepada i cache ścieżek; `OnRawInput` odroczone: wymaga CsWin32 i bajtów nagłówka, nowy wpis jeśli sweep go odłoży) |
| DW-225 | **W/R**: utwardzenie (punkty 2, 4, 5, 7 z wpisu rejestru); punkty 1, 3, 6 (semantyka pomiaru) odrzucone: wymagają żywego przebiegu sondy. |
| DW-25 | **R/Z**: wspólny helper pompy w tle odrzucony: duplikacja ~55–60 linii w `KeyInjectionPump` i `ForegroundTextSink`, a trzecia „pompa” (gamepad) to `WM_TIMER` na wątku `InputHub`; `ActionPump` i `Win32AudioRouterPort` mają własne `AutoResetEvent` i raport `Join`, więc helper nie objąłby ich, a wyścigi `_stopping`/`Dispose` to ryzyko bez zysku. Decyzja zapisana w rejestrze. |
| DW-251 | **Z**: komentarz o braku kontraktu kolejności; wspólny budżet wyjścia i `warn` przy `Join` to nowe zachowanie: nowy właściciel „następna epika”. Zostaje `open`. |
| DW-247 | **Z**: scalanie wywołań to zmiana zachowania; zostaje przy odbiorze epiki na UM760 (szybkie klikanie nad `moonlight`). |
| DW-231 | **W** (limit `Stopwatch`); przeniesienie pomiaru poza wątek WindowManagera odrzucone (większa zmiana). Test kolejności zamknięty w 8.8. |
| DW-244 | **W** |
| DW-253 | **W** |
| DW-255 | **Z**: obserwacja z przebiegów bramek tego wpisu (czy krok 8e wróci); bez zmiany kodu. |
| DW-241 | **R**: decyzja UX (powtarzanie na „Usuń”) zmienia zachowanie. Właściciel: odbiór epiki na UM760 / UX (Sally). |
| DW-246 | **R**: poprawka `_pressed` zmienia semantykę kliku (bug, nie porządek). Właściciel: następna epika (`Shell/Osk`). |
| DW-249 | **R**: zmienia kształt portu AD-9 i dodaje powód `stale`; wymaga Winstona. Właściciel: następna epika. |
| DW-252 | **R**: decyzja AD-9 (wstrzymanie znaków przy zawieszonym rendererze) zmienia zachowanie. Właściciel: następna epika / Winston. |
| DW-198, DW-219, DW-175 | poza sweepem (zakaz z briefu). |

**Podział bramek:** subagent biegnie `dotnet build`, `dotnet test`, `npm ci`/`contracts`/`typecheck`/`test` i samotesty z `merge_checks`; kontrole na żywo (`check-osk-netflix`, `check-netflix-dpad`, `check-netflix-pause`) uruchamia sesja główna raz po ostatniej zmianie kodu. Przed `dotnet test`: `Get-Process notepad` bez wyników.

## Verification

**Commands:**
- `dotnet build` -- expected: 0 błędów
- `dotnet test` -- expected: wszystkie zielone (Notatnik zamknięty przed startem)
- `cd web; npm ci; npm run contracts; npm run typecheck; npm test` -- expected: kod 0
- `powershell -NoProfile -ExecutionPolicy Bypass -File tools/check-checks-module.ps1` i `pwsh -NoProfile -File tools/check-checks-module.ps1` -- expected: kod 0
- `powershell -NoProfile -ExecutionPolicy Bypass -File tools/check-run-entries.ps1` i `pwsh -NoProfile -File tools/check-run-entries.ps1` -- expected: kod 0
- `tools/check-netflix-pause.ps1 -SelfTest` i `tools/check-home-s10.ps1 -SelfTest`, każdy w Windows PowerShell 5.1 i pwsh 7 (`node` w PATH) -- expected: kod 0
- `node --check` na zmienionych `tools/**/*.mjs` -- expected: kod 0
- `tools/check-osk-netflix.ps1`; `tools/check-netflix-dpad.ps1` (kroki 1–17); `tools/check-netflix-pause.ps1` (raz, DW-166; krok 9b wyłączony z werdyktu: DW-230) -- expected: kod 0; obserwacje DW-126, 146, 147, 150–152, 154, 156, 165 odnotowane

## Auto Run Result

Status: built. Maszyna: UM760 (MEDIASTATION / F7BSI / EliteMini Series), 2026-11-14.

**Zmiana.** Zamknięta lista 27 wpisów rejestru (poprawione z 26 w niezależnym przeglądzie) (tabela w Design Notes): szwy i testy dla `GamepadPoller`, `RawInputReader` (`DevicePathCache`), adaptera hooka myszy (`PointerInput.Process`), `OskWindowExecutor` (limit 200 ms przez `Stopwatch`) i portu okna (`Win32WindowManagerPort` z `IWindowApi`, test wyścigu); komentarze DW-217/DW-137/DW-25/DW-251; panel z `driver.ts` w `watch-dom.ts` i `watch-panel-controller.ts` (1179 → 821 linii); w `tools/`: `Set-ChecksPSModulePath`, `Test-LockOwnerAlive` (`-StartSource`), reguły `lock-required`, `psmodulepath-callers` i `preconditions-could-not-run`, kolejność blokady w `check-smoke`, `Get-LastScreenTargets` bez fallbacku, `could not run` zamiast `throw` w pięciu kontrolach, `Update-FirstPlaying`, `title id` bez `node` jako nie dotyczy, strażnik AD-1 i `const PANEL` w sondach, utwardzenie runnera spike'a 8.1.

**Pliki.** Commity: `be48045` (implementacja, rejestr, plan) i commit poprawek z przeglądu (testy masek pada, test czasów panelu, reguła `lock-required`, `check-smoke`, `run.mjs`, nagłówki, rejestr). Nowe pliki: `DevicePathCache.cs`, `XInputGamepadReader.cs`, `PointerInputTests.cs`, `DevicePathCacheTests.cs`, `GamepadPollerTests.cs`, `watch-dom.ts`, `watch-panel-controller.ts`. Rejestr: `Update 2026-11-14 (auto)` przy każdym ID listy; `done`: DW-25, 167, 182, 184, 185, 202, 210, 212, 217, 224, 231, 253; `open` z nowym właścicielem: DW-137, 180, 186, 211, 213, 214, 225, 241, 244 (zawężony), 246, 247, 249, 251, 252, 255; nowy DW-256 (`OnRawInput` bez testu).

**Przegląd.** 4 soczewki, 34 wiersze: patche 8 (2 medium: maski XInput bez asercji, reguła `lock-required` nie pilnująca kolejności w `check-smoke`; 6 low), odrzucone 26 z uzasadnieniem w logu, `defer` 0.

**Weryfikacja (UM760).**
- `dotnet build` 0 błędów; `dotnet test` 3529/3529 (przed poprawkami przeglądu) i 21/21 `GamepadPollerTests` po nich; Notatnik zamknięty.
- `web/`: `npm run contracts` (wykonany pełny przez subagenta), `typecheck` 0, `npm test` 52 pliki, 1982 testy; po poprawkach `watch-panel.test.ts` 54/54.
- `check-checks-module.ps1`, `check-run-entries.ps1`, `check-netflix-pause.ps1 -SelfTest`, `check-home-s10.ps1 -SelfTest`: kod 0 w Windows PowerShell 5.1 i pwsh 7 (`node` w PATH); `check-checks-module` i `check-run-entries` ponownie po poprawkach przeglądu, kod 0 w obu; `node --check` na trzech `.mjs` kod 0.
- Kontrole na żywo, raz z gałęzi po ostatniej zmianie kodu produktu (poprawki przeglądu nie dotknęły `src/` ani `web/page`, tylko testy, `tools/` poza bramkami i rejestr), po `dotnet publish -c Release -r win-x64 --self-contained`: `tools/check-osk-netflix.ps1` kod 0, PASS (`logs\osk-netflix-evidence-20261114-085658`); `tools/check-netflix-dpad.ps1` kod 0, PASS, kroki 1–17 (`logs\netflix-dpad-evidence-20261114-090020`; `-EpisodePrompts` nie podano: nie dotyczy); `tools/check-netflix-pause.ps1` raz, kod 0, PASS (`logs\netflix-pause-evidence-20261114-090607`), krok 9b zielony, więc wyłączenie DW-230 nie było potrzebne.
- Obserwacje DW-126, 146, 147, 150–152, 154, 156, 165: w logach trzech kontroli nie wróciła żadna; `restore` bez problemu (83,04 s → 83,04 s). DW-255: krok 8e zielony w tym przebiegu (bez zmiany kodu między przebiegami 8.9), więc DW-255 dostaje tę obserwację jako kolejny przebieg, a wpis zostaje otwarty do wyjaśnienia przyczyny. Brak ekranu `limit`, bramki profilu i blokady foreground.

**Zmiany zachowania zamierzone (poza produktem).** `check-smoke` kończy kodem 2 przed krokami 1–2 przy zajętej blokadzie (DW-184); `Test-LockOwnerAlive` traktuje nieznany czas startu jako zajęty (DW-202, reguła z AGENTS.md); pięć kontroli daje kod 2 zamiast 1 przy warunkach wstępnych (DW-185); `Get-LastScreenTargets` zwraca `$null` (DW-210); `run.mjs` kończy kodem 1 przy błędzie `cleanup()` (DW-225). W produkcie: jedyna różnica to jeden odczyt wiersza routingu na zdarzenie hooka myszy (DW-244) i 200 ms wg zegara w `OskWindowExecutor.Show` (DW-231), oba z testami.

**Follow-up review: `true`.** Poprawiono 2 wpisy medium (maski pada, reguła `lock-required`), a zmiana reguły `Get-LockGaps` i nowe testy nie przeszły drugiego przeglądu. Nieweryfikowane ryzyko: mapowanie pól `MSLLHOOKSTRUCT` → `PointerInput.Process` w `InputHub` (pozycyjne skalary) ma dowód tylko z żywej kontroli OSK, bez testu jednostkowego, oraz `run.mjs` po utwardzeniu sprawdzony tylko `node --check`.

**Ryzyka.** DPI ≠ 96 dla `PointerInput` i `OnRawInput` bez testu (DW-244, DW-256); test 200 ms używa realnego zegara (granice 200–600 ms); zmiana zdania w `merge_checks` w `_bmad/custom/fp-orchestrator.toml` (jedno zdanie o `title id`). Dopisek niezależnego przeglądu: limit 200 ms to zmiana zachowania produktu, nie tylko czasu wątku: pokaz widoczny po 200–625 ms zamyka teraz klawiaturę (`notVisible` → `OskShowFailed` → `OskCloseRequested(Back)`); zmierzone maks. 30 ms, obserwacja w DW-257.

## Independent review

**2026-11-14 (auto), sesja „Review 8.11: Refactor sweep”, ran on UM760 (MEDIASTATION / F7BSI / EliteMini Series).** `bmad-review`, pełny przegląd (soczewki adversarial, edge-case-hunter z planem jako `claims`, verification-gap) diffu `ticket/8.11-refactor-sweep` względem `cf5ab30` (commity `be48045`, `ff6ef00`, 45 plików). Sekcji przeglądu wyżej nie przyjęto na wiarę. 33 pozycje soczewek (3 + 13 + 17) w 33 wierszach tabeli: duble między soczewkami stoją w jednym wierszu albo odsyłają do niego, wiersz 32 to sprawdzenie sesji z `also_consider`. Wiersze: patch 17, patch z defer 1, defer 5 (DW-257, DW-258, DW-225 punkty 8–9, `Open` w handoffie), reject 9 z powodem, bez znaleziska 1.

**Główna miara (bez zmiany zachowania, lista zamknięta).** Mapowanie pól `MSLLHOOKSTRUCT` było poprawne (kolejność zgodna z sygnaturą `Process`), wydzielenie panelu z `driver.ts` nie zmieniło zachowania (żadna soczewka nie znalazła rozjazdu; `npm test` i `check-netflix-dpad` zielone). Jedyna zmiana zachowania produktu to limit 200 ms w `OskWindowExecutor.Show` (DW-231, pozycja listy „W”): pokaz widoczny po 200–625 ms zamyka teraz klawiaturę. Limit zostaje, bo DW-231 o niego prosił, a cofnięcie anulowałoby pozycję listy; dowód: 169 pokazów w dzisiejszym logu UM760, `visibleMs` maks. 30 ms, zero `notVisible` i `oskShowFailed`; obserwacja w DW-257. Treść reguły `merge_checks` dla `check-netflix-pause` zmieniła się naprawdę (bez `node` samotest przechodzi zamiast padać), więc reguła dostała warunek, który to wyłapuje. Wyłączone DW-241, DW-246, DW-249, DW-252 mają `Update` z właścicielem; DW-249/252 wymagały decyzji Winstona przed budową, której sweep nie zlecił: to idzie do `Open`.

| # | Soczewka | Znalezisko | Decyzja | Powód / dowód |
|---|---|---|---|---|
| 1 | gap, adv | mapowanie `MSLLHOOKSTRUCT` → `Process` w `InputHub` (pozycyjne skalary, brak testu) | patch | przeciążenie `PointerInput.Process(uint, in MSLLHOOKSTRUCT)`, `InputHub` woła je ze strukturą; test `Every_field_of_the_hook_struct_maps_to_its_own_place_in_the_stroke` (inna wartość w każdym polu); IL wywołania bez zmiany semantyki |
| 2 | gap, adv | reguła `preconditions-could-not-run` łapie tylko `throw` w `Clauses[0]` | patch | flaguje też `exit` ≠ 2 i `return` oraz klauzule `elseif`; trzy nowe próbki; `if` w `try` dalej pominięte, bo warunki wstępne stoją przed każdym `try` (Code Map) |
| 3 | gap | logika `run.mjs` sprawdzona tylko `node --check` | defer | DW-225 punkt 9 (wydzielić czyste funkcje z testem); sondy nie wolno uruchamiać |
| 4 | edge, adv | 200 ms zamyka OSK widoczny po 200–625 ms | defer | DW-257 (obserwacja przy odbiorze, potem Winston/AD-9); patrz wyżej |
| 5 | edge | „tylko różnica czasu” zaniża zmianę | patch | Ryzyka w tym planie i `Update` DW-231 nazywają to zmianą zachowania |
| 6 | edge, adv | `measured()` przyjmuje M1 `error`/`notApplicable` | patch | `measuredM1` odrzuca oba |
| 7 | edge, adv | zapis do `probes/` mimo `errors.local`/`errors.netflix` | patch | bramka sprawdza `errors[results.scenario]` |
| 8 | edge, adv | spóźniona odpowiedź tej samej komendy przechodzi filtr `cmd` | defer | DW-225 punkt 8 (numer żądania w protokole `Program.cs`) |
| 9 | edge | `readdirSync(tmpdir())` rzuca przed głównym `try` | patch | `try/catch` z wpisem w logu |
| 10 | edge, adv | `merge_checks`: bez `node` bramka zielona | patch | toml: linia `info: title id not applicable: node is not available` nie może być w wyjściu żadnego przebiegu; decyzja 2026-11-14 (auto) |
| 11 | edge | przełącznik `-RequireNode` | reject | punkt 10 robi bramkę egzekwowalną bez zmiany skryptu i decyzji DW-217 („nie dotyczy” lokalnie) |
| 12 | edge | `Get-PreconditionThrows` oflaguje prawdziwy FAIL z `Get-Process -Id` | reject | hipotetyczne: na pięciu skryptach reguła jest zielona; fałszywy alarm byłby głośny w bramce, nie cichy |
| 13 | adv | regex `lock-required` bez lewej granicy (`OldMediaStation`, `-Id $MediaStation`) | patch | `(?<![\w$.-])`; próbki `OldMediaStation` i `-Id $MediaStation` = 0 |
| 14 | edge | aliasy `ps`/`gps`, nazwa w zmiennej, `Where-Object Name -eq` | reject | żadna kontrola z listy tak nie pisze; reguła pilnuje wymienionych skryptów, śledzenie tych form to nowy zakres |
| 15 | edge, adv | `Set-ChecksPSModulePath` pod pwsh 7 gubi `$PSHOME\Modules` | reject | ta sama linia co poprawka DW-108 w 11 skryptach; kontrole biegną jako `powershell -File` (Windows PowerShell), a linia naprawia właśnie dziecko 5.1 rodzica pwsh 7 |
| 16 | edge | `check-smoke` czeka na blokadę przed krokami offline | reject | zamierzony skutek DW-184 (jak w logu przeglądu wyżej) |
| 17 | edge, adv | `Update` DW-244 i DW-255 zepsute (`` `t ``, `` `n ``, zgubione backticki, brak pustej linii) | patch | przepisane dosłownie, `ran on UM760` i `[ticket 8.11]` w DW-244; w pliku 0 tabulatorów i 0 gołych LF |
| 18 | adv | frontmatter `deferred: []` | patch | `deferred: [DW-256, DW-257, DW-258]` |
| 19 | adv | właściciele „następna epika” bez numeru | reject | brzmienie z briefu Build leada (log przeglądu wyżej); epikę przypisuje Sofia przy zamknięciu epic-osk |
| 20 | adv | DW-249/252: brak zleconej decyzji Winstona | defer | `Open` w handoffie: decyzja AD-9 (showId/`stale`, zawieszony renderer) |
| 21 | adv | DW-167 `done`, choć „R” | reject | tabela Design Notes: „zamykany jako niepodjęty z powodem”; `resolution` zapisuje wyzwalacz |
| 22 | adv | DW-185 `done`, a inne warunki wstępne dalej `throw` | defer | DW-258 (brak publikacji, `msedge.exe`, Moonlight/Sunshine); DW-185 dotyczył trzech warunków z tytułu |
| 23 | adv | reguła warunków wstępnych: `elseif`, `exit 1`, zagnieżdżenia | patch | jak punkt 2 |
| 24 | adv | ta sama pozycja co 13: `-Name $appName` i `Get-Process \| Where-Object` poza zakresem polecenia | reject | jak punkt 14 |
| 25 | adv | mapowanie `MSLLHOOKSTRUCT` pozycyjne | patch | jak punkt 1 |
| 26 | adv | maski pada przepisane ręcznie, test z tą samą tabelą | patch | `GamepadMaskTests` w App.Tests: każda maska z `XINPUT_GAMEPAD_BUTTON_FLAGS` CsWin32 przez szew odczytu (`GamepadPoller.cs` linkowany, symbol w `NativeMethods.txt`), 14/14 |
| 27 | adv | `keepEvidence` i odpowiedzi `run.mjs` | patch + defer | jak punkty 6–8 |
| 28 | adv | `Update` DW-182 sugeruje scalenie wszystkich kopii | patch | `Update` wymienia 11 skryptów z własną linią (sprawdzone grepem), poza listą |
| 29 | adv | komunikat `Wait-ForegroundLock` przy nieznanym czasie startu | reject | tekst sprzed sweepu; rozróżnienie powodu to nowe zachowanie modułu spoza listy |
| 30 | adv | komentarz w `page-expressions.ps1` wskazuje `driver.ts` | patch | wskazuje `watch-dom.ts`; test zgodności selektorów odrzucony (DW-213 „R”: selektory poza sondą) |
| 31 | adv | pełne `dotnet test`/`npm test` nie po poprawkach, „26” zamiast 27 | patch | pełne zestawy na głowie gałęzi z tymi poprawkami (niżej); liczba poprawiona na 27 |
| 32 | sesja | `Test-LockOwnerAlive -StartSource` (`also_consider`) | — | bez znaleziska: zgodne z AGENTS.md (nieznany czas startu = zajęty) |
| 33 | edge | DW-255 tabulator w ścieżce | patch | jak punkt 17 |

**Zmienione pliki.** `src/MediaStation.App/Platform/Input/PointerInput.cs`, `InputHub.cs`; `tests/MediaStation.App.Tests/PointerInputTests.cs`, `GamepadMaskTests.cs` (nowy), `MediaStation.App.Tests.csproj`, `NativeMethods.txt`; `tools/check-checks-module.ps1`, `tools/osk-overlay-probe/run.mjs`, `tools/check-netflix-dpad/page-expressions.ps1`; `_bmad/custom/fp-orchestrator.toml`; `deferred-work.md` (DW-182, 225, 231, 244, 255 `Update`, nowe DW-257, DW-258); ten plan.

**Weryfikacja (UM760, po poprawkach).**
- `Get-Process notepad`: brak; `dotnet test`: 3559/3559 (Core.Tests i App.Tests), w tym nowe 14 `GamepadMaskTests` i 7 `PointerInputTests`.
- `web/`: lockfile bez zmian (bez `npm ci`), `npm run contracts` 0, `npm run typecheck` 0, `npm test` 52 pliki, 1983 testy, 0.
- `check-checks-module.ps1`, `check-run-entries.ps1`, `check-netflix-pause.ps1 -SelfTest`, `check-home-s10.ps1 -SelfTest`: kod 0 w Windows PowerShell 5.1 i pwsh 7 (`node` v24.20.0 w PATH, w wyjściu brak linii `title id not applicable`); skrypty werdyktu D-pada (`check-dpad-verdict`, `check-watch-keys-prompt`, `check-dpad-title-steps`, `check-dpad-login-step`): kod 0; `node --check` na trzech `.mjs`: 0.
- Poprawka dotknęła `src/`, więc po `dotnet publish -c Release -r win-x64 --self-contained`: `tools/check-osk-netflix.ps1` kod 0, PASS (`logs\osk-netflix-evidence-20261114-105345`); `tools/check-netflix-dpad.ps1` kod 0, PASS, kroki 1–17 (`logs\netflix-dpad-evidence-20261114-105722`; `-EpisodePrompts` nie podano: nie dotyczy). `check-netflix-pause.ps1` nie uruchomiony: poprawki nie dotykają ścieżki pauzy, kontroli pauzy ani `web/page` (DW-166). Brak ekranu `limit`, bramki profilu i blokady foreground.
