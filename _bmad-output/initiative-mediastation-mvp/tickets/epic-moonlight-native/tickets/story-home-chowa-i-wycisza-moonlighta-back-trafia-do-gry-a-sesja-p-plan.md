---
title: 'Home chowa i wycisza Moonlighta, Back trafia do gry, a sesja po powrocie żyje'
type: 'feature'
ticket: '5'
created: '2026-11-24'
status: 'in-progress'
baseline_revision: '14efc6d07b2a047659558079bc7be5582c9ca0b5'
route: 'full'
route_source: 'pinned'
risk: 'high'
review: 'thorough'
review_source: 'pinned'
lenses_ran: ['blind-hunter', 'edge-case-hunter', 'verification-gap', 'intent-alignment']
review_loop_iteration: 0
followup_review_recommended: false
context: []
warnings: [oversized]
deferred:
  - summary: >-
      Home wstrzykuje Alt (`SimulateAlt` w `TakeForeground`) do okna, które ma jeszcze pierwszy plan; przy `moonlight` trafia on przez Sunshine na pulpit hosta.
    evidence: |-
      E2E podejście 1: stand-in dostał 15 zdarzeń vk 18 w 16 cyklach, w logu między `action home` a `windowCommand ShowShell` (13:11:01.877, .889, .915). Przyczyna (czy `ShowShell` nie czeka na minimalizację) wynika z kolejności w logu, nie jest udowodniona. Wpis DW-306 w deferred-work.md. Zamknięte w Dev 10.5 #3 (kolejność odblokowania: bezpośrednie, `AttachThreadInput`, Alt na końcu).
    location: >-
      src/MediaStation.App/Platform/Window/WindowCommandExecutor.cs:216
    severity: low
---

Maszyna planu: **UM760** (`MEDIASTATION`, płyta `F7BSI`, model `EliteMini Series`), sprawdzone poleceniem z AGENTS.md 2026-11-24. Moonlight.exe 6.2.0.0 w domyślnej instalacji, monitor 3840×2160 @ 60 Hz (jeden). W przebiegach E2E 10.3 (11:40–11:52) każde `audioRuleApplied` Moonlighta miało `sessions: 0`, bo log klienta mówi `Failed to open audio device: No default audio device available`; o 12:51 log klienta miał `"alder" is now offline`.

<intent-contract>

## Intent

**Problem:** Sekwencja AD-5 dla `moonlight` (Home: `mute` → `minimize` → shell; OK na kafelku `Background`: `restore`/foreground → `unmute`) i Back `key:Escape` (10.2) istnieją w Core, ale na produkcyjnym `MoonlightHost` sprawdzono tylko 2 cykle Home i powrotu, bez dźwięku, bez Back i bez kolejności komend w teście. `tools/check-moonlight-return.ps1` nie sprawdza reguły audio, Back ani monitora i bez osiągalnego hosta strumienia kończy się `throw`.

**Approach:** Testy Core przypinają dokładne komendy Home, powrotu i Back dla `moonlight` przez 16 cykli. `check-moonlight-return.ps1` dostaje 16 cykli domyślnie, a w każdym asercje reguły audio, Back jako klawisza w oknie strumienia, tego samego `hwnd`, monitora i drugiego kafelka, który nie zmienia stanu. Dochodzi tryb `-StandIn` z własnym oknem klasy `SDL_app` (`tools/sdl-app-standin`) na czas, gdy host nie odpowiada. Kod produktu zmienia się tylko wtedy, gdy E2E znajdzie wadę.

## Boundaries & Constraints

**Always:**
- Kolejność AD-5 dla `moonlight` jest kontraktem. Home: `MuteProcessTree(rootPid)`, `MinimizeWindow(hwnd)` (`SW_SHOWMINNOACTIVE`, nigdy `SW_HIDE`), `ShowShell`, `SetInputRouting(shell)`, bez `SendPagePause` i terminu. Powrót: `ActivateWindow(hwnd)`, `UnmuteProcessTree(rootPid)`, `SetInputRouting(app, Moonlight, Allowed)`, bez `StartApp`. „Bez `LaunchApp`” w `verify` czytamy jako bez `StartApp`: OK na kafelku to zawsze Intent `LaunchApp` (decyzja 2026-11-24 (auto)).
- Back `key:Escape` przy `moonlight` `Foreground` daje dokładnie jedną `SendKey(0x1B)`, bez snapshotu, routingu i Actions do Shell.
- Kontrola przywraca w `finally` każdy plik, który zmieniła: `apps.json` zawsze, a `settings.json` tylko w `-StandIn`. Pliku, którego nie było, nie zostawia. Zamyka tylko procesy, które sama uruchomiła albo których `pid` dał `appLaunch`.
- Asercja, której maszyna nie może dać, kończy się wierszem `info: <co> not applicable: <powód>`, a nie porażką ani ciszą. Dotyczy to sesji audio bez urządzenia, kilku monitorów przy jednym, klawisza w prawdziwym kliencie i Moonlight logu w `-StandIn`.
- Kod, komentarze, nazwy testów i wyjście skryptów po angielsku.

**Never:**
- Nie zmieniać `MoonlightHost`, `MoonlightCli`, `Orchestrator*`, `AudioRouterEngine`, `WindowCommandExecutor`, kontraktów Core ani `web/`, chyba że `### Dev 10.5 #3 (po E2E podejście 2, decyzja Winstona), 2026-11-24, UM760 (MEDIASTATION, F7BSI, EliteMini Series)

Status: built.

**Zmiana.** Produkt: `TakeForeground` idzie `SetForeground` → `AttachThreadInput` → Alt z ponowieniem na końcu (`ShowShell` i `ActivateWindow`), więc Home nie wysyła klawisza do okna opuszczanej aplikacji, dopóki `AttachThreadInput` wystarcza; `windowCommand` niesie `unlock` (`direct`, `attach`, `alt`). Kontrola `tools/check-moonlight-return.ps1`: cofnięta tolerancja Alt z `60948a4` (dokładnie `-Cycles` × Escape, zero klawiszy na Home, `Get-HomeKeyProblems`), wiersz Home pokazuje `unlock=`. DW-306 zamknięte.

**Pliki.**
- `src/MediaStation.App/Platform/Window/WindowCommandExecutor.cs`: nowa kolejność odblokowania, pole `unlock`.
- `src/MediaStation.App/Platform/Window/IWindowApi.cs`: komentarz `SetForegroundAttached`.
- `tests/MediaStation.Core.Tests/WindowCommandExecutorTests.cs`: testy kolejności direct → attach → alt, `Attach_success_skips_alt`, `unlock`, porażka Alt.
- `tools/check-moonlight-return.ps1`: cofnięcie tolerancji Alt, `Get-HomeKeyProblems`, przypadki self-testu.
- `_bmad-output/initiative-mediastation-mvp/deferred-work.md`: DW-306 zamknięte.
- plan (ten plik): AC 3, Plan Change Log, dziennik przeglądu, wynik.

**Przegląd (thorough, 4 soczewki, diff zmiany).** 21 ustaleń: 12 `low`, 3 `false`, 6 opisowych różnic z audytu zgodności. Załatane: 6 wpisów, wszystkie `low` (komentarze po angielsku, `unlock` także przy porażce `Raise`, test porażki Alt, `unlock=` w wierszu Home, komentarz `IWindowApi`, zdanie w DW-306). Odroczone: 0. Odrzucone: 15 wierszy, z powodami w `## Review Triage Log` (m.in. fix to edycja planu, decyzja Winstona, kosmetyka, zadanie etapu E2E).

**Follow-up review: `followup_review_recommended: false`.** Załatane tylko wpisy `low` (high 0, medium 0, low 6), więc reguła pierwszego przebiegu daje `false`. Ryzyko nazwane, nie powód do przeglądu: czy `AttachThreadInput` wystarcza na prawdziwym Home, widać dopiero w E2E (`unlock=attach`, zero Alt w stand-inie), bo testy jednostkowe używają atrapy `IWindowApi`.

**Weryfikacja (UM760).** `dotnet build` 0 ostrzeżeń 0 błędów; `dotnet test` 4056 z 4056 (DW-301 nie wystąpił); `dotnet build tools/sdl-app-standin/sdl-app-standin.csproj -c Release` 0/0; `check-moonlight-return.ps1 -SelfTest`, `check-checks-module.ps1` i `check-run-entries.ps1`: exit 0 w `powershell` i `pwsh` (po poprawkach z przeglądu także). Nie uruchomiono przebiegów na żywo (host, `-StandIn`): to etap E2E.

**Pozostałe ryzyka.** (1) `AttachThreadInput` może nie wystarczać przy wyścigu minimalizacji z `ShowShell`: wtedy Alt nadal pójdzie do opuszczanej aplikacji, a kontrola `-StandIn` to zgłosi (zamierzone). (2) Zmiana kolejności dotyczy też `ActivateWindow` na powrocie; pilnują jej testy z atrapą, nie żywy Win32.

## E2E checks` wskaże wadę produktu. Etykieta „W tle · wyciszony” ma już testy w `web/shell/src/tileView.test.ts`.
- Nie robić rzeczy innych wpisów: `quit` z limitem 30 s (6), adopcja w `ProbeExisting` (7), audio Netflix ↔ Moonlight (11), sesja TV (odbiór).
- Stand-in nie trafia do `MediaStation.slnx` i nie wchodzi w `dotnet build`/`dotnet test` repozytorium. Kontrola nie używa `taskkill` na cudzych procesach.

## I/O & Edge-Case Matrix

| Scenario | Input / State | Expected Output / Behavior | Error Handling |
|----------|--------------|---------------------------|----------------|
| Home | `moonlight-pc` `Foreground` (hwnd, rootPid) | komendy Home z Always w tej kolejności; snapshot `Background` | — |
| Powrót | `LaunchApp` na `Background` | komendy powrotu z Always, to samo `hwnd`/`rootPid`; snapshot `Foreground` | — |
| 16 cykli | Home + `LaunchApp` × 16 | każdy cykl jak wyżej, zero `StartApp`, rosnące `cmdId` | — |
| Back w grze | Back `press` po powrocie | jedna `SendKey(0x1B)`, stan `Foreground`, brak snapshotu | — |
| Back w tle | Back przy `moonlight` `Background` (tryb shell) | brak `SendKey`, Back idzie jak dziś do Shell | — |
| Host nieosiągalny | `-StandIn` nie podany, host nie odpowiada na `-SunshinePort` | `VERDICT could not run: Sunshine not reachable: <host>:<port>`, exit 2 | bez startu MediaStation |
| Brak audio | log Moonlighta ma `Failed to open audio device` albo `-StandIn` | `info: audio sessions not applicable: <powód>`; `muted:true/false` nadal wymagane | — |

</intent-contract>

## Code Map

- `src/MediaStation.Core/Orchestrator/Orchestrator.Home.cs:183-231` (`OnHome`, `LeaveForeground`), `Orchestrator.Leave.cs:41-50` (`HideCommands`), `Orchestrator.Launch.cs:42-83` (`Background` → `OnResume`), `BackPolicy.cs`, `Orchestrator.Home.cs` `OnBackPress` (10.2): kod pod testem. Bez zmian.
- `tests/MediaStation.Core.Tests/OrchestratorTestSupport.cs:26-32,97-110`: `WebAndMoonlight()`, `StartedWith`, `Foreground(orchestrator, appId, hwnd)` (rootPid 4321), `Background`. `MoonlightApp.Pointer` = `Allowed` (`AppsConfig.cs:78`).
- `tests/MediaStation.Core.Tests/OrchestratorLeaveTests.cs:90-104` sprawdza dziś tylko typy komend Home `moonlight`, a `OrchestratorBackPolicyTests.cs` sprawdza Back w pierwszym `Foreground`. Nowe testy nie powtarzają ich, tylko dokładają wartości, cykle i stan po powrocie. Wzór asercji `Assert.Collection` jest w `OrchestratorHomeTests.cs:16-47,160-180`.
- `tools/check-moonlight-return.ps1`: cała kontrola (317 linii). Zostają `Set-FrontWindow`, `Save-Shot` (DPI per-monitor v2), `Get-WindowCommands` i asercje logu klienta. Do zmiany: `param` (`-MoonlightHost` obowiązkowy, `-Cycles` 4), `throw` przy Sunshine (linia ~158) i lista `$allowedWarnings`.
- `tools/check-moonlight-host.ps1:75-230,494-503`: wzór `-SelfTest` (czyste funkcje werdyktu, `Expect`, spreparowane wpisy `E`), `Get-UnexpectedLogProblems` i domyślny host z pierwszego wpisu `moonlight` w prawdziwym `apps.json`.
- `tools/MediaStation.Checks.psm1`: `Get-RunEntries`, `Wait-For`, `Note`, `Wait-ForegroundLock`, `Get-MoonlightClientPath`. Nowych helperów modułu nie dodawać: funkcje werdyktu zostają w skrypcie, bo `check-checks-module.ps1` liczy kopie nazw modułu.
- `tools/check-checks-module.ps1:277,406`: `check-moonlight-return.ps1` jest na liście `$foregroundChecks` i `$preconditionScripts`, więc test „MediaStation albo Moonlight już działa” po `Wait-ForegroundLock` ma kończyć się exit 2, nie `throw`.
- `tools/hook-probe/hook-probe.csproj`: wzór samodzielnego projektu `WinExe` `net10.0-windows` poza `slnx`.
- Wpisy logu: `audioRuleApplied {rootPid, muted, sessions}` (`AudioRouterEngine.cs:108`), `windowCommand {type, cmdId, hwnd, result}` (`WindowCommandExecutor.cs:228`), `backPolicyApplied {appId, policy, vk, cmdId}` (`OrchestratorLoop.cs:427`), `keyInjection {cmdId}` (`KeyInjectionPump.cs:151`), `action {kind}`, `appStateChanged {appId, from, to}`, `appLaunch`, `appWindowAttached {hwnd, class, rootPid}`.
- `MoonlightHost` dołącza widoczne okno bez właściciela, klasy dokładnie `SDL_app`, z drzewa korzenia. Dziecko dostaje katalog roboczy = folder exe, środowisko bez `MEDIASTATION_*` i argumenty `stream <host> <app> --display-mode borderless --mute-on-focus-loss`. Stop wysyła `WM_CLOSE` do `hwnd`. Klient pochodzi z `settings.json` `moonlightExe` (pełna ścieżka) albo z domyślnej instalacji.

## Tasks & Acceptance

**Execution:**
- [ ] `tests/MediaStation.Core.Tests/OrchestratorMoonlightReturnTests.cs` (nowy) -- testy wierszy macierzy Home, Powrót, 16 cykli, Back w grze i Back w tle na `StartedWith(WebAndMoonlight())`. Każda komenda przez `Assert.Collection` z wartościami (`hwnd` 0x1A2B, `rootPid` 4321, `InputMode`, `AppType.Moonlight`, `PointerPolicy.Allowed`). W pętli 16 cykli: brak `StartApp`, `SendPagePause` i `ScheduleTimer` oraz stan ze snapshotu. Po każdym powrocie Back daje `SendKey` z `Vk` 0x1B i nowym `cmdId`, a stan zostaje `Foreground`. To dowód `verify` „kolejność komend AD-5, Background → Foreground bez StartApp”.
- [ ] `tools/sdl-app-standin/sdl-app-standin.csproj`, `Program.cs` (nowe) -- `WinExe` `net10.0-windows`, `TreatWarningsAsErrors`, bez WinForms. P/Invoke: `SetProcessDpiAwarenessContext(-4)`, `RegisterClassExW("SDL_app")`, `CreateWindowExW` (`WS_POPUP | WS_VISIBLE`, bez właściciela, na `rcMonitor` monitora głównego), pętla komunikatów, czarne tło. Do `standin-events.jsonl` obok exe dopisuje po linii JSON: `start {pid, args}`, `key {vk}` (`WM_KEYDOWN`/`WM_SYSKEYDOWN`), `activate {active}` i `close` (`WM_CLOSE` → `DestroyWindow` → exit 0). Bez audio. Okno zastępcze strumienia, gdy host nie odpowiada.
- [ ] `tools/check-moonlight-return.ps1` -- zmiany:
  - `param`: `-MoonlightHost` opcjonalny, domyślnie z pierwszego wpisu `moonlight` w prawdziwym `apps.json`, jak w `check-moonlight-host.ps1`; bez wpisu exit 2. `-Cycles` domyślnie 16. Nowy `-StandIn` i `-SelfTest`.
  - Host bez odpowiedzi i bez `-StandIn`: exit 2 z powodem z macierzy. W `-StandIn`: `dotnet build tools/sdl-app-standin -c Release -o <ShotsDir>\standin`, host `mediastation-standin.invalid`, bez sondy Sunshine i bez wymogu prawdziwego klienta z `Get-MoonlightClientPath`. `settings.json` dostaje kopię `.restore-bak` i `moonlightExe` = pełna ścieżka stand-ina, a po przebiegu wraca albo znika, gdy go nie było. Logu klienta Moonlight w tym trybie nie ma: `info: ... not applicable`.
  - Generowany `apps.json` ma dwa kafelki `moonlight` w kategorii `video`: pierwszy (`moonlight-return`) to testowany host, drugi (`moonlight-other`) ma host `mediastation-other-host.invalid`. Drugi nie może dostać żadnego `appStateChanged` ani `appLaunch` („kafelki per host”, DW-40). Dołączone okno musi należeć do `moonlight-return`.
  - W każdym cyklu, po Home: nowe `audioRuleApplied {rootPid: rootPid z appWindowAttached, muted: true}`, `appStateChanged` foreground>background, okno `IsIconic` i widoczne, shell na wierzchu. W cyklu 1 także pełny zrzut shella `cycle1-home.png` (linia „W tle · wyciszony”).
  - W każdym cyklu, po OK: nowe `muted: false` dla tego `rootPid`, `windowCommand ActivateWindow` z `hwnd` dołączonego okna i `completed`, a na wierzchu to samo `hwnd`. Okno pokrywa cały swój monitor (`GetWindowRect` = `rcMonitor` z `MonitorFromWindow`, DPI per-monitor v2) i stoi na monitorze shella. Przy jednym monitorze: `info: several monitors not applicable: 1 monitor; TV is in the UM760 acceptance`.
  - W każdym cyklu, Back: Escape (0x1B) przy oknie strumienia na wierzchu, bez `Set-FrontWindow`. Potem w ciągu 5 s jedno nowe `action {kind: back}`, jedno `backPolicyApplied {policy: key, vk: 27, cmdId}` i `keyInjection` z tym `cmdId`. Po 1 s to samo `hwnd` jest na wierzchu, nie `IsIconic`, a aplikacja nie ma nowego `appStateChanged`. W `-StandIn` stand-in dostał dokładnie jedno nowe `key {vk: 27}`. Prawdziwy klient: `info: key arrival in the Moonlight client not applicable: the client does not log keys`.
  - Na końcu przebiegu: `sessions >= 1` we wpisach `audioRuleApplied` tego `rootPid`, chyba że log klienta ma `Failed to open audio device` albo działa `-StandIn` (wtedy `info` z powodem). Wymagane też: `appLaunch` dokładnie 1 z `src` `host`, `appWindowAttached` dokładnie 1, zero `processExited`. Brak `warn`/`error` poza `appIconMissing` liczy `Get-UnexpectedLogProblems`, skopiowane z `check-moonlight-host.ps1`, z listą dozwolonych `appIconMissing`. W `-StandIn` stand-in dostał jeden `start` z argumentami CLI z Code Map.
  - Sprzątanie w `finally` z Boundaries. Stand-in zamyka się `WM_CLOSE`, potem `Stop-Process` tylko po `pid` z `appLaunch`.
  - `-SelfTest`: czyste funkcje werdyktu cyklu, Back, audio, monitora, drugiego kafelka i stand-ina na spreparowanych wpisach, z przypadkami pass i fail dla każdej. Exit 0 bez aplikacji.
  - `.DESCRIPTION` opisuje kroki, tryb `-StandIn` i gałęzie n/a.

**Acceptance Criteria:**
- Given gałąź zbudowana na UM760, when `dotnet test`, then przechodzą testy `OrchestratorMoonlightReturnTests` (kolejność AD-5 Home i powrotu, 16 cykli bez `StartApp`, Back `SendKey(0x1B)` po powrocie i jego brak w tle) oraz reszta zestawu (wyjątek DW-301 z Verification).
- Given UM760, host strumienia odpowiada na 47989, MediaStation i Moonlight nie działają, when `tools/check-moonlight-return.ps1` (16 cykli), then exit 0. Każdy z 16 powrotów daje to samo `hwnd` okna `SDL_app` na wierzchu. Log ma `audioRuleApplied muted:true` po każdym Home i `muted:false` po każdym powrocie dla `rootPid` strumienia oraz każde Back jako `backPolicyApplied {policy: key, vk: 27}` z `keyInjection`, bez zmiany stanu. Jest jedno `appLaunch`, jedno `appWindowAttached`, zero `processExited` i żadnego `warn`/`error` poza `appIconMissing`. Log klienta ma jedno połączenie RTSP i klatki.
- Given host strumienia nie odpowiada w obu sondach E2E, when `tools/check-moonlight-return.ps1 -StandIn`, then exit 0 z tymi samymi asercjami okna, audio (`muted`), Back i logu. Stand-in dostał dokładnie 16 klawiszy 0x1B i żadnego innego, także Alt (vk 18) na Home (tolerancja z podejścia 2 cofnięta w Dev 10.5 #3, patrz Plan Change Log), a `settings.json` i `apps.json` są po przebiegu bajt w bajt takie jak przed nim.
- Given host nie odpowiada i brak `-StandIn`, when kontrola startuje, then kończy się exit 2 z `VERDICT could not run: Sunshine not reachable`, bez uruchamiania MediaStation.

## Implementation Notes

Dev, 2026-11-24, UM760 (`MEDIASTATION`, `F7BSI`, `EliteMini Series`; sprawdzone poleceniem z AGENTS.md na początku etapu). Kod produktu bez zmian, zgodnie z planem.

- `tests/MediaStation.Core.Tests/OrchestratorMoonlightReturnTests.cs` (nowy, 6 testów): Home (`Mute` → `Minimize` → `ShowShell` → `SetInputRouting(Shell)`, bez pauzy i terminu), powrót (`ActivateWindow` → `Unmute` → `SetInputRouting(App, Moonlight, Allowed)`, bez `StartApp`), 16 cykli Home + powrót + Back z rosnącymi `cmdId` (osiem na cykl) i epokami (dwie na cykl), Back w grze (jedna `SendKey(0x1B)`, bez snapshotu i Actions), Back w tle (bez `SendKey`, Action `back` do Shell), drugi `LaunchApp` na `Foreground` (ignorowany). Wartości `cmdId` są liczone względem `cmdId` pierwszego `MuteProcessTree`, bo bezwzględny numer zależy od startu (nie jest kontraktem).
- `tools/sdl-app-standin/` (nowy, poza `MediaStation.slnx`): `WinExe` z oknem `SDL_app` na `rcMonitor` monitora głównego, zdarzenia `start`, `key` (bez auto-repeat), `activate`, `close` do `standin-events.jsonl`. Sprawdzone ręcznie: start, `WM_CLOSE` → exit 0, zdarzenia w pliku.
- `tools/check-moonlight-return.ps1` (przepisany): `-MoonlightHost` opcjonalny (domyślnie z pierwszego wpisu `moonlight` prawdziwego `apps.json`), `-Cycles` 16, `-StandIn`, `-SelfTest`; dwa kafelki (`moonlight-return`, `moonlight-other`); w cyklu Home / OK / Back z werdyktem z funkcji czystych (audio, stan, komendy okna, monitor, Back jako klawisz), stand-in liczy klawisze, brak hosta bez `-StandIn` to exit 2 `Sunshine not reachable`, w `finally` przywrócenie `apps.json` i `settings.json` (porównanie skrótów przed i po). Kontrola ZAMYKA tylko pid z `appLaunch` (WM_CLOSE do okna, potem `Stop-Process`), bez `taskkill`.
- Decyzje (2026-11-24 (auto)): (1) test „zamknięte okno strumienia pokrywa swój monitor” sprawdza, że `GetWindowRect` OBEJMUJE `rcMonitor` (nie równość co do piksela), bo prawdziwe okno SDL może wystawać o ramkę; (2) test Escape w stand-inie liczy tylko `WM_KEYDOWN` bez bitu powtórzenia, jeden klawisz = jedno zdarzenie; (3) sprawdzenie `MediaStation.exe` przeniesione za sondę Sunshine, żeby AC 4 (exit 2) działało bez opublikowanej aplikacji.
- Weryfikacja (UM760): `dotnet build` 0 ostrzeżeń 0 błędów; `dotnet test` 4050 z 4050 (w tym 6 nowych); `dotnet build tools/sdl-app-standin -c Release` 0/0; `check-moonlight-return.ps1 -SelfTest` exit 0 w `powershell` i `pwsh`; `check-checks-module.ps1` i `check-run-entries.ps1` exit 0 w obu edycjach; AC 4 (`-MoonlightHost mediastation-no-such-host.invalid`, bez `-StandIn`): exit 2 `VERDICT could not run: Sunshine not reachable: mediastation-no-such-host.invalid:47989`. DW-301 nie wystąpił. Przebiegi na żywo (host, `-StandIn`) należą do etapu E2E.

Dev #3, 2026-11-24, UM760 (`MEDIASTATION`, `F7BSI`, `EliteMini Series`; sprawdzone poleceniem z AGENTS.md na początku etapu). Zmiana produktu na polecenie Build lead (decyzja Winstona 2026-11-24 (auto), wpis 5 w `tickets.toml`, scalone jako `e56ed98`), mimo punktu „Never” w intencji.
- `src/MediaStation.App/Platform/Window/WindowCommandExecutor.cs`: `TakeForeground` idzie `SetForeground` → `SetForegroundAttached` → `SimulateAlt` z ponowieniem `SetForeground` na końcu, dla `ShowShell` i `ActivateWindow`. Sposób odblokowania (`direct`, `attach`, `alt`) trafia do pola `unlock` wpisu `windowCommand`, gdy foreground został wzięty (także gdy późniejszy `Raise` Chromium zawiedzie). Komentarze klasy i `TakeForeground` po angielsku.
- `src/MediaStation.App/Platform/Window/IWindowApi.cs`: komentarz `SetForegroundAttached` (drugi stopień, nie ostatni fallback).
- `tests/MediaStation.Core.Tests/WindowCommandExecutorTests.cs`: zamiast `Foreground_unlock_order_is_direct_then_alt_then_attach`, `Alt_retry_success_skips_attach` i `Refusal_after_alt_and_attach_is_foreground_denied` są `Foreground_unlock_order_is_direct_then_attach_then_alt`, `Attach_success_skips_alt`, `Refusal_after_attach_and_alt_is_foreground_denied`, `Alt_send_failure_is_foreground_denied_without_a_retry`, `Direct_foreground_sends_no_alt_and_logs_unlock_direct`, `Show_shell_unlocks_attach_before_alt_and_logs_how` (2 przypadki), `Unlock_is_logged_when_the_foreground_was_taken_but_the_raise_failed`, `Commands_without_a_foreground_take_log_no_unlock`.
- `tools/check-moonlight-return.ps1`: cofnięta tolerancja Alt z `60948a4` (`Get-StandInProblems` znów wymaga dokładnie `-Cycles` × Escape i żadnego innego klawisza), `Get-HomeAltProblems` zastąpione przez `Get-HomeKeyProblems` (na Home stand-in nie dostaje żadnego klawisza; wiersz Home ma `unlock=` z wpisu `ShowShell` i `standInKeys+N`), przypadki self-testu dopasowane (Alt przy Escape, Alt na każdym Home, `home keys: …`, Alt obok Escape w Back).
- `_bmad-output/initiative-mediastation-mvp/deferred-work.md`: DW-306 `done 2026-11-24` z linią `resolution`.

## Plan Change Log

### 2026-11-24 (auto) — Dev 10.5 #2, po E2E podejście 1
- Wyzwalacz: E2E 3e (AC 3): stand-in dostał 16 × vk 27 i 15 × vk 18.
- Przyczyna (ustalona w logu, nie w domyśle E2E): Alt wysyła produkt, nie kontrola. `Set-FrontWindow` kontroli (`:721`) idzie po Home, gdy na wierzchu jest już shell, więc jego Alt trafia do shella. Stand-in dostaje Alt między `action home` (13:11:01.877) a `windowCommand ShowShell` (.915): `ShowShell` → `TakeForeground` → `SimulateAlt` (`WindowCommandExecutor.cs:216`), gdy okno strumienia ma jeszcze pierwszy plan. W cyklu 1 Alt nie było (pierwsze `SetForeground` się udało).
- Zmiana (AC 3, poza `<intent-contract>`): „nic więcej” znaczy „żaden klawisz poza Alt z odblokowania pierwszego planu, co najwyżej jeden na Home”. Escape dokładnie 16, każdy klawisz inny niż vk 27 i 18 to porażka; Alt na Home > 1 to porażka (`Get-HomeAltProblems`); krok Back liczy nadal wszystkie klawisze (jeden nowy), więc Alt w Back jest porażką. Produkt bez zmian: Alt to udokumentowana ścieżka odblokowania, a jego skutek w prawdziwej grze jest w DW-306 (odbiór).
- Znany zły stan, którego unikamy: asercja ignorująca Alt w całości albo zliczająca tylko Escape w kroku Back (review ustalił, że wtedy Alt w Back byłby niewidoczny).
- KEEP: 16 cykli Home/OK/Back, werdykty z funkcji czystych, `Get-StandInProblems` z limitem sumy Alt jako siatką bezpieczeństwa.

### 2026-11-24 (auto) — Dev 10.5 #3, po E2E podejście 2, decyzja Winstona (Build lead)
- Wyzwalacz: E2E podejście 2 przeszło tylko dzięki tolerancji Alt z `60948a4`; Build lead tę tolerancję odrzucił: Alt pochodzi z `TakeForeground` → `SimulateAlt` do okna, które jeszcze ma fokus (z prawdziwym Moonlightem trafia na pulpit hosta). Decyzja Winstona jest we wpisie 5 `tickets.toml`.
- Zmiana (poza `<intent-contract>`): AC 3 znów wymaga dokładnie 16 klawiszy 0x1B i żadnego innego, także Alt na Home. Produkt zmieniony wbrew „Never” w intencji na wyraźną decyzję: kolejność odblokowania `SetForeground` → `AttachThreadInput` → Alt na końcu, pole `unlock` w logu (Implementation Notes, Dev #3).
- Znany zły stan, którego unikamy: tolerancja Alt w kontroli (ukrywa wadę produktu) i Alt wysyłany do okna opuszczanej aplikacji, gdy `AttachThreadInput` wystarcza.
- KEEP: 16 cykli Home/OK/Back, werdykty z funkcji czystych, `Get-StandInProblems` z dokładnym licznikiem, `Get-BackCycleProblems` z deltą wszystkich klawiszy.

## Review Triage Log

### 2026-11-24 — Review pass
- verdicts: 31 findings — high 2, medium 4, low 19, false 6, maybe-false 0 (Blind Hunter 16, Edge Case Hunter 8, Verification Gap 0, Intent Alignment 7)
- findings:
  - `[high]` `[patch]` Blind Hunter 1: `Save-Shot` has a `[switch]$Full` and assigns the bitmap to `$full`; PowerShell names are case-insensitive, so the assignment hits the typed switch and every shot throws, which aborts the run at cycle 1 — real. Fix: the bitmap is `$bitmap`, with a comment.
  - `[low]` `[patch]` Blind Hunter 2: a dangling comment at the end of the cycle loop with no code under it — real (a leftover). Fix: the comment removed.
  - `[low]` `[patch]` Blind Hunter 3: `finally` stops a pid with no check that it is still the client (pid reuse) — real but unlikely. Fix: `Stop-Process` only for a process named `Moonlight` or `sdl-app-standin` (`$clientNames`).
  - `[medium]` `[patch]` Blind Hunter 4: the hash comparison of `settings.json` also ran in a real-client run, which never writes it, so a rewrite by the product fails a correct run — real. Fix: compared only with `-StandIn` (`apps.json` is put back by the move itself and stays compared).
  - `[low]` `[reject]` Blind Hunter 5: `Get-ExpectedArgs` repeats the product's CLI arguments — the same copy as in `check-moonlight-host.ps1`; a shared helper would add a name to the module, which the plan forbids.
  - `[low]` `[patch]` Blind Hunter 6: with a `-MoonlightHost` of another host, `-MoonlightApp` was taken from the first real entry, the app of a different host — real. Fix: the entry's app is used only when its host equals `$MoonlightHost`.
  - `[low]` `[patch]` Blind Hunter 7: `Get-WindowGeometry` ignores the results of `GetWindowRect`/`GetMonitorInfoW`, so a lost window gives zero rectangles and "covers its monitor" passes — real. Fix: both throw when they fail.
  - `[low]` `[reject]` Blind Hunter 8: the stand-in's `Log` has no try/catch and its exit codes 2-4 write no event — an IO error ends the stand-in and the check reports the missing `start`/`key` events; a catch would hide the cause.
  - `[false]` `[reject]` Blind Hunter 9: "no `.gitignore` for `tools/sdl-app-standin/obj`" — the root `.gitignore` has `bin/` and `obj/`; "nothing builds the stand-in outside a live run" — `## Verification` builds it and runs `-SelfTest`.
  - `[low]` `[reject]` Blind Hunter 10: the default `-Cycles` is 16 for the real client too — what the ticket's `verify` asks ("16 z 16 powrotów").
  - `[low]` `[reject]` Blind Hunter 11: the unit tests hard-code epochs and `cmdId` arithmetic and lack negative cases — values are what the plan asks for ("Assert.Collection z wartościami"), the arithmetic starts from the first `cmdId` of the test, and the negative cases exist in `OrchestratorHomeTests`, `OrchestratorLeaveTests` and `OrchestratorBackPolicyTests`.
  - `[false]` `[reject]` Blind Hunter 12: Back's `keyInjection` has no `hwnd` check — the entry carries only `cmdId` (`KeyInjectionPump.cs:151`), so there is no hwnd to compare; arrival at the window is asserted with the stand-in and is `n/a` for the real client, as the plan says.
  - `[low]` `[reject]` Blind Hunter 13: "W tle · wyciszony" is not asserted by the check — the plan asks for the screenshot to be viewed in E2E, and `web/shell/src/tileView.test.ts` asserts the label.
  - `[false]` `[reject]` Blind Hunter 14: `System.Windows.Forms` may not be loaded — `Add-Type -AssemblyName System.Windows.Forms` runs before `Screen` is used.
  - `[low]` `[reject]` Blind Hunter 15: `Get-Mark`/`Get-Since` re-read the whole run log on every poll — the pattern of `check-moonlight-host.ps1`, fast enough for a run of minutes.
  - `[low]` `[reject]` Blind Hunter 16: `Read-StandInEvents` swallows a corrupt line — meant for a half-written last line; a missing event shows as a wrong key count.
  - `[high]` `[patch]` Edge Case Hunter 1: the same `Save-Shot` variable collision as Blind Hunter 1 — fixed with it.
  - `[medium]` `[patch]` Edge Case Hunter 2: the stale `.restore-bak` was moved back before the lock wait and the "already running" check, so a second invocation takes the backup of a live run (the old script moved it after those checks) — real. Fix: the host defaults read the real file from wherever it is, and the backups are put back after the "already running" exit.
  - `[medium]` `[patch]` Edge Case Hunter 3: the `settings.json` hash comparison in a real-client run — same root as Blind Hunter 4, fixed with it.
  - `[low]` `[patch]` Edge Case Hunter 4: the same geometry gap as Blind Hunter 7 — fixed with it.
  - `[low]` `[patch]` Edge Case Hunter 5: the same unguarded `Stop-Process` as Blind Hunter 3 — fixed with it.
  - `[low]` `[patch]` Edge Case Hunter 6: the same `-MoonlightApp` mixing as Blind Hunter 6 — fixed with it.
  - `[low]` `[patch]` Edge Case Hunter 7 (claim, low confidence): `$launchPid` comes from `rootPid`, not from the `appLaunch` pid — `rootPid` equals the `appLaunch` pid by the host's design (`check-moonlight-host.ps1` asserts it) and the `appLaunch` loop in `finally` also stops by that pid; guarded with Blind Hunter 3.
  - `[medium]` `[patch]` Edge Case Hunter 8 (claim, low confidence): "settings.json restored only in `-StandIn`" while the verdict ran in every mode — same root as Blind Hunter 4, fixed with it.
  - `[false]` `[reject]` Intent Alignment 1: the tests exercise the Core orchestrator, not `MoonlightHost` — the `verify` line asks `dotnet test` for the command order; the host path is the live check of the E2E stage.
  - `[low]` `[reject]` Intent Alignment 2: "Wyciszony" is not asserted — same as Blind Hunter 13.
  - `[false]` `[reject]` Intent Alignment 3: "naprawa" has no `src/` change — the plan states no product change unless E2E finds a defect (the `## E2E checks` rule).
  - `[low]` `[reject]` Intent Alignment 4: mute and unmute are read from `audioRuleApplied` entries, not from audio sessions — the plan's design note leaves the audible result to the user's acceptance (no default audio device here).
  - `[false]` `[reject]` Intent Alignment 5: the stand-in has no audio and no client log — the plan's own branch for a host that does not answer, recorded in E2E with both probes.
  - `[low]` `[reject]` Intent Alignment 6: the second tile is never opened — the plan's own decision (DW-40 best-effort).
  - `[low]` `[reject]` Intent Alignment 7: multi-monitor is `n/a` on one monitor — the plan's own decision, TV in the user's acceptance.

### 2026-11-24 — Review pass (Dev 10.5 #2, diff = poprawka podejścia 2)
- verdicts: 16 findings — high 0, medium 6, low 9, false 1, maybe-false 0 (Blind Hunter 8, Edge Case Hunter 4, Verification Gap 2 + 1 w „Other findings”, Intent Alignment 1)
- findings:
  - `[medium]` `[patch]` Blind Hunter 1: „co najwyżej jeden Alt na Home” nie jest egzekwowane, bo limit liczył sumę — real. Poprawka: `Get-HomeAltProblems` w pętli (delta Alt w każdym Home ≤ 1), z trzema przypadkami self-testu.
  - `[medium]` `[patch]` Blind Hunter 2: komentarz „Back nie niesie Alt, bo ma deltę 1” jest fałszywy po zawężeniu delty do Escape — real. Poprawka: delta Back znów liczy wszystkie klawisze (jak w podejściu 1), komentarz i opis przepisane.
  - `[low]` `[patch]` Blind Hunter 3: tolerancja Alt może ukrywać wadę produktu, bez wpisu DW — real. Poprawka: DW-306 (`low`, odbiór sprawdza, czy Alt dociera do gry).
  - `[low]` `[reject]` Blind Hunter 4: Alt bez ograniczenia położenia i kolejności — limit na Home i delta Back wystarczają, a znaczniki czasu stand-ina i logu mają różne formaty, więc asercja czasu byłaby krucha.
  - `[low]` `[patch]` Blind Hunter 5: magiczne 18 i trzykrotna kopia filtra — real. Poprawka: `$AltVk`; kopie filtra Escape zniknęły przez powrót do pierwotnej delty (wszystkie klawisze).
  - `[low]` `[patch]` Blind Hunter 6: luki self-testu — real. Poprawka: przypadek granicy (4 Alt przy 4 cyklach), Alt przy brakującym Escape, dwa Alt w jednym Home, Alt obok Escape w Back; Alt razem z innym klawiszem pokrywa przypadek `another key` (vk 36).
  - `[low]` `[patch]` Blind Hunter 7: diagnostyka nie pokazuje liczby Alt — real. Poprawka: wiersz Home ma `standInAlt+N`, a `standInKeys+N` w Back znów znaczy wszystkie klawisze.
  - `[low]` `[patch]` Blind Hunter 8: długi, powtarzany opis i nagłówek komentarza sprzeczny z treścią — real. Poprawka: opis i komentarz przepisane, z powołaniem na „E2E attempt 1 of ticket 10.5”.
  - `[medium]` `[patch]` Edge Case Hunter 1: Alt w Back niewykrywalny — ten sam korzeń co Blind Hunter 2, naprawione razem.
  - `[medium]` `[patch]` Edge Case Hunter 2: limit Alt tylko sumaryczny — ten sam korzeń co Blind Hunter 1.
  - `[low]` `[patch]` Edge Case Hunter 3 (claim): AC 3 nadal mówi „nic więcej” — real. Poprawka: AC 3 i Plan Change Log (poza `<intent-contract>`).
  - `[medium]` `[patch]` Edge Case Hunter 4 (claim): komentarz przecenia gwarancję — ten sam korzeń co Blind Hunter 2.
  - `[low]` `[patch]` Verification Gap 1: delta Back liczona inline bez self-testu — rozwiązane przez cofnięcie zmiany; delta jest taka jak w podejściu 1 (16 z 16), a `Get-BackCycleProblems` ma przypadki 0, 1 i 2.
  - `[medium]` `[patch]` Verification Gap 2: Alt w Back nigdzie niewidoczny — ten sam korzeń co Blind Hunter 2.
  - `[false]` `[reject]` Verification Gap, Other findings: być może `SimulateAlt` wysyła vk 164 lub 165, nie 18 — `Win32WindowApi.cs:76` wysyła `0x12`, a `standin-events.jsonl` z E2E ma `vk` 18 w 15 zdarzeniach.
  - `[low]` `[defer]` Intent Alignment 1: diff wybiera odczyt „Alt to tolerowany szum”, a odczyt „Alt to wada produktu” zostaje bez decyzji — DW-306 (produkt bez zmian zgodnie z intencją, dopóki E2E nie wykaże wpływu na grę; stand-in tego nie pokaże).

### 2026-11-24 — Review pass (Dev 10.5 #3, diff = zmiana kolejności odblokowania i cofnięcie tolerancji Alt)
- verdicts: 21 findings — high 0, medium 0, low 12, false 3, maybe-false 0, descriptive 6 (Blind Hunter 7, Edge Case Hunter 7, Verification Gap 0 + 2 w „Other findings”, Intent Alignment 5 różnic opisowych)
- findings:
  - `[low]` `[reject]` Blind Hunter 1: DW-306 `done`, a skuteczność `AttachThreadInput` zależy od E2E — polecenie (e) Build lead każe zamknąć wpis; resolution mówi wprost, że E2E to sprawdzi.
  - `[low]` `[patch]` Blind Hunter 2: przyczyna wyścigu (`ShowShell` nie czeka na `IsIconic`) nie jest zmieniona, Alt zostaje możliwy po porażce `AttachThreadInput` — real. Poprawka: zdanie w resolution DW-306.
  - `[low]` `[patch]` Blind Hunter 3: kontrola nie czyta pola `unlock` — real (dowód dla E2E, bez bramki). Poprawka: wiersz Home ma `unlock=<wartość z wpisu ShowShell>`.
  - `[false]` `[reject]` Blind Hunter 4: odczyt delty klawiszy tuż po oczekiwaniu na log — przed odczytem jest `Start-Sleep -Seconds 2`, więc późny Alt zdąży się zapisać.
  - `[low]` `[patch]` Blind Hunter 5: przepisane komentarze po polsku — real (AGENTS.md: kod i komentarze po angielsku). Poprawka: komentarz klasy i `TakeForeground` po angielsku.
  - `[low]` `[reject]` Blind Hunter 6: `_unlock` to stan instancji — resetowany w `Execute`, wykonawca jest jednowątkowy, `Commands_without_a_foreground_take_log_no_unlock` pilnuje resetu; zwracanie krotki to większa zmiana bez widocznej szkody.
  - `[low]` `[reject]` Blind Hunter 7: drobiazgi nazewnicze i wording („1 key events”, `-1` jako wartownik, parametr `attachFails`) — kosmetyka bez szkody.
  - `[low]` `[reject]` Edge Case Hunter 1: wpis `ForegroundDenied` nie mówi, które stopnie próbowano — kolejność jest stała, a `unlock` jest tylko przy sukcesie; dodatkowe pola to nowa powierzchnia logu.
  - `[low]` `[patch]` Edge Case Hunter 2: `unlock` gubione, gdy foreground wzięty, a `Raise` Chromium zawiedzie — real. Poprawka: pole pisane zawsze, gdy foreground wzięty, test `Unlock_is_logged_when_the_foreground_was_taken_but_the_raise_failed`.
  - `[low]` `[reject]` Edge Case Hunter 3: `AttachThreadInput` do zawieszonego wątku może zablokować WindowManager — ścieżka istniała jako fallback, a kolejność jest decyzją Winstona; strażnik `IsHungAppWindow` to nowa gałąź bez pomiaru.
  - `[low]` `[patch]` Edge Case Hunter 4: nieaktualny komentarz `SetForegroundAttached` w `IWindowApi` — real. Poprawka: komentarz przepisany.
  - `[false]` `[reject]` Edge Case Hunter 5: opóźniony zapis Alt po odczycie delty Home — jak Blind Hunter 4 (2 s przed odczytem).
  - `[low]` `[reject]` Edge Case Hunter 6 (claim): AC 3 w planie tolerowało Alt — fix to edycja planu; AC 3 i Plan Change Log zostały zmienione i tak, z polecenia decyzji (nie jako poprawka przeglądu).
  - `[low]` `[reject]` Edge Case Hunter 7 (claim): intencja „bez zmiany produktu” — j.w.; „Never” ustąpiło decyzji Winstona zapisanej we wpisie 5 i w Plan Change Log.
  - `[low]` `[patch]` Verification Gap, Other 1: porażka `SimulateAlt` bez ponowienia niepokryta, a kolejność się zmieniła — real. Poprawka: test `Alt_send_failure_is_foreground_denied_without_a_retry`.
  - `[low]` `[patch]` Verification Gap, Other 2: brak odczytu `unlock` w kontroli — ten sam korzeń co Blind Hunter 3.
  - `[low]` `[reject]` Intent Alignment 1: oczekiwanie „Home nie wysyła klawisza” żyje na żywym Win32, a testy to atrapa `IWindowApi` — to robi etap E2E (ten dev go nie uruchamia).
  - `[low]` `[reject]` Intent Alignment 2: przyczyna wyścigu (batch Minimize+ShowShell) nietknięta — decyzja Winstona wybiera kolejność odblokowania, nie czekanie na `IsIconic`; zapisane w DW-306.
  - `[low]` `[reject]` Intent Alignment 3: kontrola nie wiąże logu produktu z oraklem — pole `unlock` jest teraz drukowane, bramką jest licznik klawiszy stand-ina.
  - `[low]` `[reject]` Intent Alignment 4: DW `done` przy dowodzie na później — jak Blind Hunter 1.
  - `[low]` `[reject]` Intent Alignment 5: nie wiadomo, czy `AttachThreadInput` ma skutki uboczne dla opuszczanej aplikacji — do zmierzenia w E2E (`unlock=attach` w logu).

## Design Notes

- **Produkt bez zmian w planie (2026-11-24 (auto)).** Ścieżki Home, powrotu i Back dla `moonlight` są w Core od 10.2 i działały na żywo w 2 cyklach 10.3. Wpis przypina je testem i 16 cyklami na produkcyjnym hoście. Wada znaleziona w E2E wraca do dev jako poprawka z testem regresji (reguła `## E2E checks`).
- **`--mute-on-focus-loss` (2026-11-24 (auto)).** Moonlight sam ścisza się tylko bez fokusu. Dowodem „nie wycisza po powrocie” jest więc okno strumienia na pierwszym planie po każdym powrocie i ostatnie `audioRuleApplied` dla `rootPid` równe `muted:false`. Słyszalny dźwięk gry jest w odbiorze na UM760, bo dziś Moonlight nie ma tu domyślnego urządzenia audio.
- **Stand-in i `settings.json` (2026-11-24 (auto)).** `MoonlightHost` czyta klienta tylko z `moonlightExe`, więc stand-in wymaga czasowej zmiany `settings.json`, z kopią i przywróceniem jak przy `apps.json`. Zakaz zmiany `settings.json` z 10.3 dotyczył `check-moonlight-host.ps1` i tam zostaje. Stand-in to osobny projekt, nie `Add-Type -OutputAssembly`, bo ma działać w `pwsh` 7.
- **DW-40 (best-effort, decyzja z briefu 2026-11-24 (auto)).** Jeden monitor: sprawdzamy pokrycie monitora i monitor shella, a kilka monitorów i TV są n/a z powodem. TV zostaje w odbiorze. DW-40 nie zamykamy, bo robi to Sofia po odbiorze.

## Verification

**Commands:**
- `dotnet build` -- expected: 0 błędów, 0 ostrzeżeń.
- `dotnet test` -- expected: wszystkie przechodzą. Gdy pada tylko `ForegroundTextSinkNotepadTests.A_burst_of_keys_queued_without_waiting_reaches_a_real_notepad_in_order`, powtórzyć go 3 razy i zapisać „intermittent, DW-301”; nie blokuje. Każdy inny padający test blokuje (nazwa i 3 powtórki w planie).
- `dotnet build tools/sdl-app-standin/sdl-app-standin.csproj -c Release` -- expected: 0 błędów, 0 ostrzeżeń.
- `powershell -NoProfile -ExecutionPolicy Bypass -File tools/check-moonlight-return.ps1 -SelfTest` i `pwsh -NoProfile -File tools/check-moonlight-return.ps1 -SelfTest` -- expected: exit 0.
- `powershell -NoProfile -ExecutionPolicy Bypass -File tools/check-checks-module.ps1` i `tools/check-run-entries.ps1`, potem `pwsh -NoProfile -File` z tymi samymi dwoma -- expected: każdy exit 0.

**E2E (fp-e2e stage):**
- `dotnet publish src/MediaStation.App -c Release -r win-x64 --self-contained true`, exit 0.
- Sonda hosta: `Test-NetConnection alder -Port 47989` (albo `TcpClient` z limitem 2 s) na początku etapu i drugi raz ok. 10 minut później, obie z godziną zapisaną w `## E2E checks`. Gdy którakolwiek odpowie, idzie przebieg na prawdziwym hoście, a gdy obie zawiodą, przebieg `-StandIn`, z powodem w planie.
- Host odpowiada: `powershell -NoProfile -ExecutionPolicy Bypass -File tools/check-moonlight-return.ps1 -MoonlightHost alder` (16 cykli) -- expected: exit 0, dowód AC 2. Zrzut `cycle1-home.png` trzeba obejrzeć: kafelek ma linię „W tle · wyciszony”.
- Host nie odpowiada w obu sondach: `powershell -NoProfile -ExecutionPolicy Bypass -File tools/check-moonlight-return.ps1 -StandIn` -- expected: exit 0, dowód AC 3. Potem porównać skróty `settings.json` i `apps.json` sprzed przebiegu i po nim.
- AC 4: `-MoonlightHost mediastation-no-such-host.invalid` bez `-StandIn` -- expected: exit 2 z `Sunshine not reachable`.
- Gałęzie bez przebiegu na żywo, zapisane jawnie w `## E2E checks`: kilka monitorów i TV (jeden monitor, odbiór na UM760); słyszalny dźwięk gry (brak urządzenia audio, odbiór); klawisz w prawdziwym kliencie (klient nie loguje klawiszy, na żywo widać go tylko w `-StandIn`); Home z pada (brak pada; `GamepadPolicyTests`); ścieżka, która w tym etapie się nie wydarzyła (prawdziwy host albo `-StandIn`).

## Auto Run Result

Status: built (2026-11-24, UM760: MEDIASTATION, F7BSI, EliteMini Series; etap dev).

**Zmiana.** Kod produktu bez zmian (zgodnie z planem). Dochodzą: 6 testów `OrchestratorMoonlightReturnTests` (Home, powrót, 16 cykli, Back w grze i w tle, drugi OK), stand-in okna `SDL_app` (`tools/sdl-app-standin`, poza `MediaStation.slnx`) i przepisana kontrola `tools/check-moonlight-return.ps1` (16 cykli Home/OK/Back z werdyktem z funkcji czystych, `-StandIn`, `-SelfTest`, dwa kafelki, monitor, audio, przywracanie `apps.json` i `settings.json`).

**Pliki.**
- `tests/MediaStation.Core.Tests/OrchestratorMoonlightReturnTests.cs`: nowe testy AD-5 dla `moonlight`.
- `tools/sdl-app-standin/sdl-app-standin.csproj`, `Program.cs`: okno zastępcze strumienia z dziennikiem zdarzeń.
- `tools/check-moonlight-return.ps1`: przepisana kontrola.
- plan (ten plik): notatki, dziennik przeglądu, wynik.

**Przegląd (thorough, 4 soczewki, 31 ustaleń).** Zastosowane poprawki (7 wpisów po przyczynie): `Save-Shot` (kolizja `$Full`/`$full`, high), przywracanie kopii `.restore-bak` po sprawdzeniu „już działa” (medium), porównanie `settings.json` tylko w `-StandIn` (medium), `Stop-Process` tylko dla procesów klienta (low), `-MoonlightApp` tylko z wpisu tego samego hosta (low), błąd `GetWindowRect`/`GetMonitorInfoW` jako przerwanie (low), martwy komentarz (low). Odroczone: 0. Odrzucone: 13 wierszy (6 `false`, 7 `low`, powody w `## Review Triage Log`; do tego 6 wierszy `low` z soczewki zgodności z intencją, które nie są defektami).

**Follow-up review: `followup_review_recommended: true`** (reguła: w pierwszym przebiegu załatano wpis `high`). Nazwane ryzyko: pętla na żywo `check-moonlight-return.ps1` (Home, OK, Back, zrzuty) nie była uruchomiona w dev, a jej tor ćwiczą dopiero `-SelfTest` (funkcje werdyktu) i AC 4; `Save-Shot` nie miał żadnego przebiegu, a poprawka dotyczy właśnie jej. E2E uruchamia tę ścieżkę. Załatane wpisy: high 1, medium 2, low 4.

**Weryfikacja (UM760).** `dotnet build` 0 ostrzeżeń, 0 błędów; `dotnet test` 4050 z 4050 (6 nowych; DW-301 nie wystąpił); `dotnet build tools/sdl-app-standin/sdl-app-standin.csproj -c Release` 0/0; `check-moonlight-return.ps1 -SelfTest` exit 0 w `powershell` i `pwsh` (także po poprawkach); `check-checks-module.ps1` i `check-run-entries.ps1` exit 0 w obu edycjach (także po poprawkach); AC 4 (`-MoonlightHost mediastation-no-such-host.invalid`, bez `-StandIn`): exit 2, `VERDICT could not run: Sunshine not reachable: mediastation-no-such-host.invalid:47989`. Stand-in uruchomiony ręcznie: start, `WM_CLOSE` → exit 0, zdarzenia w pliku. Nie uruchomiono przebiegów na żywo (host, `-StandIn`): to etap E2E.

**Pozostałe ryzyka.** (1) Pętla na żywo nieuruchomiona (wyżej). (2) Okno SDL prawdziwego klienta może nie pokrywać monitora co do piksela: kontrola żąda, by prostokąt okna OBEJMOWAŁ `rcMonitor`. (3) Escape wstrzyknięty do prawdziwego klienta trafia na pulpit hosta strumienia przez Sunshine, 16 razy; dowodem dotarcia jest tylko `keyInjection` (klient nie loguje klawiszy), co plan uznaje za `n/a`.

### Dev 10.5 #2 (po E2E podejście 1), 2026-11-24, UM760 (MEDIASTATION, F7BSI, EliteMini Series)

Status: built.

**Zmiana.** Alt (vk 18) w stand-inie wysłał produkt, nie kontrola: log pokazuje `action home` 13:11:01.877, Alt 01.889 i `windowCommand ShowShell` 01.915 (`ShowShell` → `TakeForeground` → `SimulateAlt`, `WindowCommandExecutor.cs:216`); `Set-FrontWindow` kontroli idzie po Home do shella. Plan zmieniony w AC 3 i w Plan Change Log (Alt z odblokowania pierwszego planu, co najwyżej jeden na Home). Tylko `tools/check-moonlight-return.ps1`: `Get-StandInProblems` (Escape dokładnie `-Cycles`, Alt co najwyżej `-Cycles`, inny klawisz to porażka), nowe `Get-HomeAltProblems` (Alt na Home co najwyżej 1, wiersz `standInAlt+N`), delta Back bez zmian względem podejścia 1 (wszystkie klawisze, więc Alt w Back to porażka), `$AltVk`, opis i komentarze, 8 nowych przypadków self-testu. Kod produktu bez zmian. DW-306 (Alt do prawdziwego klienta).

**Przegląd (thorough, 4 soczewki, diff poprawki).** 16 ustaleń (medium 6, low 9, false 1). Załatane: 13 wierszy, w tym jeden wpis `medium` (6 wierszy o wspólnym korzeniu: pierwsza wersja poprawki liczyła Alt tylko w sumie i zawężała deltę Back do Escape, więc Alt w Back był niewidoczny; delta Back wróciła do wszystkich klawiszy, a Alt na Home dostał własny limit) i low (7, w tym DW-306 jako wpis o produkcie). Odroczone: 1 (Intent Alignment 1, DW-306). Odrzucone: 2 (Blind Hunter 4, kolejność Alt po czasie, krucha; vk 164/165, bo `SimulateAlt` wysyła 0x12).

**Follow-up review: `followup_review_recommended: false`.** Załatano jeden wpis `medium` (korzeń: tolerancja Alt zbyt luźna), zero `high`, więc reguła pierwszego przebiegu daje `false`. Nazwane ryzyko, nie powód do przeglądu: nowa pętla na żywo z `Get-HomeAltProblems` nie była uruchomiona w dev, a jej tor ćwiczy etap E2E.

**Weryfikacja (UM760).** `check-moonlight-return.ps1 -SelfTest` exit 0 w `powershell` i `pwsh` (75 przypadków PASS); `check-checks-module.ps1` i `check-run-entries.ps1` exit 0 w obu edycjach; `dotnet build` 0 ostrzeżeń 0 błędów; `dotnet test` 4050 z 4050 (DW-301 nie wystąpił); `dotnet build tools/sdl-app-standin/sdl-app-standin.csproj -c Release` 0/0; AC 4 exit 2 `Sunshine not reachable`. Regresja z E2E 3e: przypadki self-testu `stand-in: Alt unlocks do not count as keys` i `home alt: two in one Home`. Przebiegi na żywo (host, `-StandIn`) wracają do etapu E2E.

## E2E checks

### Podejście 1 (skrót)

UM760, HEAD `e86bc8a`, 13:59–14:13. Obie sondy hosta zawiodły, więc `-StandIn`. Wynik: **fail** w AC 3 (31 klawiszy w stand-inie: 16 × vk 27 i 15 × vk 18; Alt z `ShowShell` → `SimulateAlt` produktu, patrz Plan Change Log). Reszta (publikacja, AC 4, Home/OK/Back 16/16 po stronie logu, zrzut, przywrócenie plików) przeszła.

### Podejście 2

Maszyna: **UM760** (`MEDIASTATION`, płyta `F7BSI`, model `EliteMini Series`; `COMPUTERNAME` = MEDIASTATION), HEAD `60948a40e4d95c14e81c2799f7e7a1ff047de15c`, 2026-11-24, 14:24–14:38 (czas lokalny; znaczniki w `run.log` i `standin-events.jsonl` są w UTC, godzinę wcześniej).

Sondy hosta strumienia `alder:47989` (`Test-NetConnection`, adres 100.125.156.59): **14:24:11 → `TcpTestSucceeded False`**; **14:34:33 → `TcpTestSucceeded False`**. Obie zawiodły, więc przebieg poszedł ścieżką `-StandIn`. Przebieg na prawdziwym hoście (AC 2) w tym etapie znów się nie wydarzył: prawdziwy klient Moonlight, jego log, RTSP, klatki i `sessions >= 1` nie były sprawdzone.

| # | Scenariusz | Polecenie | Wynik | Dowód |
|---|-----------|-----------|-------|-------|
| 1 | Publikacja aplikacji z HEAD | `dotnet publish src/MediaStation.App -c Release -r win-x64 --self-contained true` (14:2x) | pass (exit 0) | `...\publish\` |
| 2 | AC 4: host nieosiągalny, bez `-StandIn` | `check-moonlight-return.ps1 -MoonlightHost mediastation-no-such-host.invalid` (14:24:58) | pass: exit 2 | `VERDICT could not run: Sunshine not reachable: mediastation-no-such-host.invalid:47989`, bez startu MediaStation |
| 3 | AC 3: 16 cykli Home / OK / Back ze stand-inem | `check-moonlight-return.ps1 -StandIn` (14:35:09–14:37:28) | **pass** (exit 0, `OK: 16/16 cycles`) | `%LOCALAPPDATA%\MediaStation\logs\moonlight-return-20261124-133509\` (`run.log`, `standin\standin-events.jsonl`) |
| 3a | Home w 16 cyklach: `audioRuleApplied muted:true`, `appStateChanged`, okno `IsIconic` i widoczne, shell na wierzchu, Alt co najwyżej 1 na Home | j.w. | pass 16/16 | `cycle N: Home -> logged=True IsIconic=True IsWindowVisible=True shellOnTop=True standInAlt+1` |
| 3b | Powrót w 16 cyklach: `muted:false`, `ActivateWindow` `completed`, to samo `hwnd` 0x1D106C4 na wierzchu, pokrycie monitora | j.w. | pass 16/16 | `cycle N: OK -> logged=True IsIconic=False foreground=0x1D106C4 (stream 0x1D106C4)` |
| 3c | Back 16 razy: `action back` + `backPolicyApplied {policy:key, vk:27}` + `keyInjection`, to samo `hwnd`, bez zmiany stanu, dokładnie jeden nowy klawisz w stand-inie | j.w. | pass 16/16 | `cycle N: Back -> logged=True IsIconic=False foreground=0x1D106C4 standInKeys+1` |
| 3d | Log: `appLaunch`=1, `appWindowAttached`=1, `processExited`=0, `warn`/`error`=0 | j.w. | pass | `log: appWindowAttached=1 processExited=0 warnOrError=0 entries=350` |
| 3e | Klawisze stand-ina: Escape dokładnie 16, Alt co najwyżej jeden na Home, nic innego | analiza `standin-events.jsonl` | pass | 31 zdarzeń `key`: 16 × vk 27, 15 × vk 18 (`standInAlt+1` w cyklach 2–16, cykl 1 bez Alt); zdarzenia `start` 1 (`args` z `stream mediastation-standin.invalid Desktop --display-mode ...`), `close` 1 |
| 3f | Drugi kafelek (`moonlight-other`) bez `appStateChanged`/`appLaunch` | wbudowana asercja kontroli | pass | brak zgłoszonego problemu |
| 4 | Zrzut `cycle1-home.png` (linia „W tle · wyciszony”) | obejrzany | pass | `...\moonlight-return-20261124-133509\cycle1-home.png`: kafelek „Return” z plakietką „Wyciszony” i podpisem „W tle · wyciszony”, kafelek „Other host” bez stanu |
| 5 | Przywrócenie plików po przebiegu | skróty SHA-256 przed i po | pass | `settings.json` `AA2BF71F…3256` i `apps.json` `AB69FD61…A69D` identyczne przed i po; brak `*.restore-bak`; brak procesów `MediaStation`, `sdl-app-standin`, `Moonlight` |

Uwaga do 3e: Alt (vk 18) pochodzi z odblokowania pierwszego planu przez produkt (`ShowShell` → `TakeForeground` → `SimulateAlt`), tolerowanego przez AC 3 po zmianie z podejścia 2 (DW-306: czy Alt dociera do prawdziwej gry, sprawdza odbiór).

**Gałęzie bez przebiegu na żywo (jawnie, n/a):**
- Prawdziwy host i klient Moonlight (AC 2: log klienta, RTSP, klatki, `sessions >= 1`): nie wydarzyły się, host nie odpowiadał w obu sondach (14:24:11, 14:34:33).
- Kilka monitorów i TV: jeden monitor 3840×2160; `info: several monitors not applicable: 1 monitor; TV is in the UM760 acceptance` (DW-40 best-effort).
- Słyszalny dźwięk gry i sesje audio: `info: audio sessions not applicable: the stand-in window has no audio`; brak domyślnego urządzenia audio, odbiór na UM760. Dowodem wyciszenia są wpisy `audioRuleApplied`.
- Klawisz w prawdziwym kliencie i log klienta: `info: the Moonlight client log not applicable: the stand-in is not the client`; klient nie loguje klawiszy.
- Home z pada: brak pada (`GamepadPolicyTests`).

E2E verdict: pass
### Podejście 3

Podejścia 1–2 skrótowo: 1 (`e86bc8a`) fail, 31 klawiszy w stand-inie (Alt z `SimulateAlt` produktu); 2 (`60948a4`) pass tylko dlatego, że kontrola tolerowała Alt (jeden na Home). Dev #3 zmienił kolejność odblokowania na direct → attach → alt, dodał pole `unlock` do wpisu `windowCommand` i cofnął tolerancję: stand-in ma dostać dokładnie 16 × Escape i nic więcej.

Maszyna: **UM760** (`MEDIASTATION`, płyta `F7BSI`, model `EliteMini Series`), HEAD `cb5e0607c527f4640751473ee7496080ab5bd452`, 2026-11-24, 14:49–15:05 (czas lokalny; `run.log` i `standin-events.jsonl` w UTC, godzinę wcześniej).

Sondy hosta `alder:47989` (`Test-NetConnection`, 100.125.156.59): **14:49:30 → `TcpTestSucceeded False`**; **15:00:52 → `TcpTestSucceeded False`** (11 min później). Obie zawiodły, więc ścieżka `-StandIn`. Przebieg na prawdziwym hoście (AC 2) w tym etapie się nie wydarzył.

| # | Scenariusz | Polecenie | Wynik | Dowód |
|---|-----------|-----------|-------|-------|
| 1 | Publikacja z HEAD | `dotnet publish src/MediaStation.App -c Release -r win-x64 --self-contained true` (14:50) | pass (exit 0) | `...\publish\` |
| 2 | AC 4: host nieosiągalny | `check-moonlight-return.ps1 -MoonlightHost mediastation-no-such-host.invalid` (14:50:20) | pass: exit 2 | `VERDICT could not run: Sunshine not reachable: mediastation-no-such-host.invalid:47989` |
| 3 | AC 3: 16 cykli Home/OK/Back ze stand-inem | `check-moonlight-return.ps1 -StandIn` (15:01:54–15:04:14) | **fail** (exit 1, 17 problemów) | `%LOCALAPPDATA%\MediaStation\logs\moonlight-return-20261124-140154\` (`run.log`, `standin\standin-events.jsonl`) |
| 3a | Pozostałe części przebiegu: Home (log, `IsIconic`, shell na wierzchu) , OK (to samo `hwnd`), Back (`keyInjection`, jeden Escape na cykl), log `appLaunch`=1 `appWindowAttached`=1 `processExited`=0 `warn/error`=0 | j.w. | pass 16/16 | `run.log`: `log: appWindowAttached=1 processExited=0 warnOrError=0 entries=350` |
| 4 | Zrzut `cycle1-home.png` | obejrzany | pass | kafelek „Return” z plakietką „Wyciszony” i podpisem „W tle · wyciszony”, „Other host” bez stanu |
| 5 | Regresja Home S10 (shell zawieszony i na wierzchu) | `check-home-s10.ps1 -InjectHome` (15:01:26–15:01:51) | pass (exit 0): shell-hung 4/4, shell-top 4/4 | `OK (shell-hung only; edge, moonlight, desktop not run: DW-75)`; `unlock=direct` ×8 |
| 5a | Home S10 nad `edge`, `moonlight`, `desktop` | `check-home-s10.ps1` bez `-InjectHome` (14:50, przerwany) | not-applicable | skrypt czeka na fizyczny Home człowieka (beep, 45 s, „no action”); nikt nie naciska, a `-InjectHome` nad obcym oknem odrzuca bramka AD-8 (DW-75). Odbiór na UM760 |
| 6 | Home nad `native` (ta sama `TakeForeground`) | `check-native-tracer.ps1` (15:04:31) | pass (exit 0) | `PASS`, N1–N4; `unlock=direct` ×4 (ShowShell 2, ActivateWindow 2); dowody `native-tracer-evidence-20261124-140431` |
| 7 | Pliki po przebiegach | SHA-256 | pass | `settings.json` `AA2BF71F…3256`, `apps.json` `AB69FD61…A69D` jak przed; brak `*.restore-bak`; brak procesów `MediaStation`, `sdl-app-standin`, `notepad` |

**Wartości `unlock`, które wystąpiły** (wpisy `windowCommand` z okna czasowego przebiegu): stand-in: ShowShell `alt` ×15, ShowShell `direct` ×2, ActivateWindow `alt` ×17, **`attach` ×0**; Home S10: ShowShell `direct` ×8; native-tracer: `direct` ×4 (po 2 ShowShell i ActivateWindow).

**Fail: scenariusz 3 (AC 3, stray Alt).**
- Oczekiwane: stand-in dostaje dokładnie 16 × Escape (vk 27) i żadnego innego klawisza; w logu brak `unlock=alt`.
- Zaobserwowane (`run.log`): `FAIL: cycle 2 Home: the stand-in got 1 key events, expected none (the product must not send a key to the window it leaves)` dla cykli 2–16; `FAIL: the stand-in got keys other than Escape: [18 ×15]`; `FAIL: the stand-in got 31 key events, expected exactly 16 Escape`. W cyklu 1 Alt nie było (`unlock=direct`). Z logu produktu: ShowShell `unlock=alt` w cyklach 2–16 i ActivateWindow `unlock=alt` ×17; `unlock=attach` nie wystąpiło ani razu. Przykład: `ShowShell {"hwnd":87163982,"unlock":"alt"}` 14:02:17, a w `standin-events.jsonl` `key vk:18` o 14:02:17.18, tuż przed `activate active:false`.
- Prawdopodobna przyczyna (przypuszczenie): ścieżka „attach” nie wystarcza lub nie jest osiągana, gdy Home trafia w okno, które nadal ma pierwszy plan (kolejne cykle po pierwszym), więc `TakeForeground` spada do Alt i wysyła go do opuszczanej aplikacji (DW-306). Ryzyko nazwane w Auto Run Result, teraz potwierdzone na żywo. Alt przy ActivateWindow (powrót) idzie do shella, nie do stand-ina; sprawdza to odbiór.

**Gałęzie bez przebiegu na żywo (n/a):** prawdziwy host i klient Moonlight (AC 2; host nie odpowiadał w obu sondach); kilka monitorów i TV (jeden monitor, DW-40 best-effort, TV w odbiorze); słyszalny dźwięk gry (stand-in bez audio, brak urządzenia audio; dowodem `audioRuleApplied`); klawisz w prawdziwym kliencie (klient nie loguje klawiszy); Home z pada (`GamepadPolicyTests`); Home S10 nad obcymi oknami (wyżej, 5a).

E2E verdict: fail
