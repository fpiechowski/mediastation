---
title: 'Home chowa i wycisza Moonlighta, Back trafia do gry, a sesja po powrocie żyje'
type: 'feature'
ticket: '5'
created: '2026-11-24'
status: 'built'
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
      E2E podejście 1: stand-in dostał 15 zdarzeń vk 18 w 16 cyklach, w logu między `action home` a `windowCommand ShowShell` (13:11:01.877, .889, .915). Przyczyna (czy `ShowShell` nie czeka na minimalizację) wynika z kolejności w logu, nie jest udowodniona. Wpis DW-306 w deferred-work.md. Zamknięte w Dev 10.5 #3 (kolejność odblokowania: bezpośrednie, `AttachThreadInput`, Alt na końcu), obalone w E2E podejście 3 (`attach` 0/32, `unlock=alt` ×32); re-drive #2 wdraża K1 (przekazanie przez `SW_MINIMIZE`, `unlock=handoff`) i przepisuje `resolution` DW-306.
    location: >-
      src/MediaStation.App/Platform/Window/WindowCommandExecutor.cs:216
    severity: low
---

Maszyna planu: **UM760** (`MEDIASTATION`, płyta `F7BSI`, model `EliteMini Series`), sprawdzone poleceniem z AGENTS.md 2026-11-24. Moonlight.exe 6.2.0.0 w domyślnej instalacji, monitor 3840×2160 @ 60 Hz (jeden). W przebiegach E2E 10.3 (11:40–11:52) każde `audioRuleApplied` Moonlighta miało `sessions: 0`, bo log klienta mówi `Failed to open audio device: No default audio device available`; o 12:51 log klienta miał `"alder" is now offline`.

Re-drive #2 (Plan 10.5 #2, 2026-11-24): maszyna **UM760** (`MEDIASTATION`, `F7BSI`, `EliteMini Series`), sprawdzone poleceniem z AGENTS.md; kod czytany na `ca3cfb8e68c44657da6d666bb21a039e4b91f74e`.

<intent-contract>

## Intent

**Problem:** Sekwencja AD-5 dla `moonlight` (Home: `mute` → `minimize` → shell; OK na kafelku `Background`: `restore`/foreground → `unmute`) i Back `key:Escape` (10.2) istnieją w Core, ale na produkcyjnym `MoonlightHost` sprawdzono tylko 2 cykle Home i powrotu, bez dźwięku, bez Back i bez kolejności komend w teście. `tools/check-moonlight-return.ps1` nie sprawdza reguły audio, Back ani monitora i bez osiągalnego hosta strumienia kończy się `throw`.

**Approach:** Testy Core przypinają dokładne komendy Home, powrotu i Back dla `moonlight` przez 16 cykli. `check-moonlight-return.ps1` dostaje 16 cykli domyślnie, a w każdym asercje reguły audio, Back jako klawisza w oknie strumienia, tego samego `hwnd`, monitora i drugiego kafelka, który nie zmienia stanu. Dochodzi tryb `-StandIn` z własnym oknem klasy `SDL_app` (`tools/sdl-app-standin`) na czas, gdy host nie odpowiada. Kod produktu zmienia się tylko wtedy, gdy E2E znajdzie wadę.

## Boundaries & Constraints

**Always:**
- Kolejność AD-5 dla `moonlight` jest kontraktem. Home: `MuteProcessTree(rootPid)`, `MinimizeWindow(hwnd)` (okno, które jest na pierwszym planie, dostaje `SW_MINIMIZE`, każde inne `SW_SHOWMINNOACTIVE`; nigdy `SW_HIDE`; K1, decyzja Winstona #2 2026-11-24 (auto)), `ShowShell`, `SetInputRouting(shell)`, bez `SendPagePause` i terminu. Powrót: `ActivateWindow(hwnd)`, `UnmuteProcessTree(rootPid)`, `SetInputRouting(app, Moonlight, Allowed)`, bez `StartApp`. „Bez `LaunchApp`” w `verify` czytamy jako bez `StartApp`: OK na kafelku to zawsze Intent `LaunchApp` (decyzja 2026-11-24 (auto)).
- Back `key:Escape` przy `moonlight` `Foreground` daje dokładnie jedną `SendKey(0x1B)`, bez snapshotu, routingu i Actions do Shell.
- Home nie wysyła żadnego klawisza do okna opuszczanej aplikacji; do gry trafia tylko Back (decyzja 2026-11-24 (auto), wpis 5). Mechanizm K1: okno na pierwszym planie samo oddaje foreground przy `SW_MINIMIZE`, `ShowShell` czeka na to najwyżej 10 × 50 ms, a gdy shell jest już na wierzchu, nie odblokowuje (`unlock=handoff`). Łańcuch `direct` → `attach` → Alt zostaje rezerwą dla shella, który nie jest na wierzchu.
- Kontrola przywraca w `finally` każdy plik, który zmieniła: `apps.json` zawsze, a `settings.json` tylko w `-StandIn`. Pliku, którego nie było, nie zostawia. Zamyka tylko procesy, które sama uruchomiła albo których `pid` dał `appLaunch`.
- Asercja, której maszyna nie może dać, kończy się wierszem `info: <co> not applicable: <powód>`, a nie porażką ani ciszą. Dotyczy to sesji audio bez urządzenia, kilku monitorów przy jednym, klawisza w prawdziwym kliencie i Moonlight logu w `-StandIn`.
- Kod, komentarze, nazwy testów i wyjście skryptów po angielsku.

**Never:**
- Nie zmieniać `MoonlightHost`, `MoonlightCli`, `Orchestrator*`, `AudioRouterEngine`, `WindowCommandExecutor`, kontraktów Core ani `web/`, chyba że `## E2E checks` wskaże wadę produktu, a zmianę wybierze decyzja zapisana we wpisie 5 `tickets.toml` (2026-11-24 (auto): Winston e4c4c39c, potem Winston #2 6be93e35; zakres: `WindowCommandExecutor`, `IWindowApi`, `Win32WindowApi`). Etykieta „W tle · wyciszony” ma już testy w `web/shell/src/tileView.test.ts`.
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
| Minimalizacja okna na wierzchu | `MinimizeWindow(hwnd)`, `GetForeground().Hwnd == hwnd` | `ShowAsync(hwnd, Minimize)` (`SW_MINIMIZE`), wpis `windowCommand` z `show: minimize` | okno martwe: `WindowNotFound` jak dziś |
| Minimalizacja okna w tle | `MinimizeWindow(hwnd)`, na wierzchu inne okno (np. shell po `ShowShell` przy `web`) | `ShowAsync(hwnd, MinimizeNoActivate)`, `show: minimizeNoActivate` | — |
| Przekazanie do shella | `ShowShell` zaraz po minimalizacji `SW_MINIMIZE`; okno staje się `iconic`, foreground = shell | czekanie przed show i raise, potem `unlock: handoff`, zero `SetForeground`, `SetForegroundAttached`, `SimulateAlt` | — |
| Przekazanie do trzeciego okna | j.w., ale foreground po minimalizacji ma inne okno niż shell | po czekaniu show, raise i łańcuch `direct` → `attach` → Alt; `unlock` z łańcucha | odmowa: `ForegroundDenied` jak dziś |
| Minimalizacja po terminie | okno nie staje się `iconic` (albo zostaje na wierzchu) w 10 × 50 ms | dokładnie 10 opóźnień po 50 ms, potem show, raise, sprawdzenie shella na wierzchu (`handoff`) i inaczej łańcuch | — |
| Shell już na wierzchu | `ShowShell` bez wcześniejszej minimalizacji, `GetForeground().Hwnd == shell` (np. Home w trybie shell) | show i raise jak dziś, `unlock: handoff`, bez czekania i bez odblokowania | — |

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
- Wpisy logu: `audioRuleApplied {rootPid, muted, sessions}` (`AudioRouterEngine.cs:108`), `windowCommand {type, cmdId, hwnd, result, unlock?, show?}` (`WindowCommandExecutor.cs:247-276`; `show` dochodzi w re-drive #2), `backPolicyApplied {appId, policy, vk, cmdId}` (`OrchestratorLoop.cs:427`), `keyInjection {cmdId}` (`KeyInjectionPump.cs:151`), `action {kind}`, `appStateChanged {appId, from, to}`, `appLaunch`, `appWindowAttached {hwnd, class, rootPid}`.
- `MoonlightHost` dołącza widoczne okno bez właściciela, klasy dokładnie `SDL_app`, z drzewa korzenia. Dziecko dostaje katalog roboczy = folder exe, środowisko bez `MEDIASTATION_*` i argumenty `stream <host> <app> --display-mode borderless --mute-on-focus-loss`. Stop wysyła `WM_CLOSE` do `hwnd`. Klient pochodzi z `settings.json` `moonlightExe` (pełna ścieżka) albo z domyślnej instalacji.

**Re-drive #2, K1 (Plan 10.5 #2, 2026-11-24, UM760, kod na `ca3cfb8`):**
- `src/MediaStation.App/Platform/Window/WindowCommandExecutor.cs` (277 linii). `Minimize` (`:123-137`) woła dziś zawsze `ShowAsync(hwnd, MinimizeNoActivate)` i ustawia `_minimizePosted`. `WaitForPostedMinimize` (`:143-155`) czeka 10 × 50 ms (`RestorePolls`, `RestorePollInterval`, `_delay`) przy `ActivateWindow` tej samej partii; zostaje bez zmian i działa też po `SW_MINIMIZE`. `ShowShellWindow` (`:198-213`) robi show (`Restore`/`Show`) + `RaiseAsync`, potem `TakeForeground`. `TakeForeground` (`:220-245`) to łańcuch `direct` → `attach` → Alt z polem `_unlock`; zostaje bez zmian. `Report` (`:247-276`) pisze `unlock`, gdy `_unlock` niepuste; pole `show` dochodzi tak samo (`_show`, zerowane w `Execute` obok `_unlock`, `:72`). Stałe `Unlock*` (`:24-26`) dostają `UnlockHandoff = "handoff"`.
- `src/MediaStation.App/Platform/Window/IWindowApi.cs:6-22`: `enum WindowShow` dostaje `Minimize` (`SW_MINIMIZE`, okno na pierwszym planie, które samo oddaje foreground); komentarz `MinimizeNoActivate` mówi, że dotyczy każdego innego okna. `GetForeground()` (`:64`) już jest i daje `GA_ROOT`.
- `src/MediaStation.App/Platform/Window/Win32WindowApi.cs:33-46`: mapowanie `WindowShow.Minimize => SHOW_WINDOW_CMD.SW_MINIMIZE` (nadal `ShowWindowAsync`, bo okno jest cudze), komentarz „Minimalizacja to zawsze SW_SHOWMINNOACTIVE” (`:35`) do przepisania po angielsku.
- Kolejność komend okna: Home nad `moonlight` i `native` to `MinimizeWindow`, potem `ShowShell` w tej samej partii (`Orchestrator.Home.cs:221-231`, `Orchestrator.Leave.cs:41-50`); przy `web` `ShowShell` idzie pierwszy, a `MinimizeWindow` po wyniku `pause`, więc okno Edge nie jest wtedy na wierzchu i dostaje `MinimizeNoActivate`. `MinimizeWindow` bez `ShowShell` wysyłają też `Orchestrator.Attach.cs:55` (spóźnione okno w `Background`) i `Orchestrator.Startup.cs:79`; dlatego oczekujące przekazanie zużywa następna komenda okna, jakakolwiek by była (Design Notes).
- `tests/MediaStation.Core.Tests/WindowCommandExecutorTests.cs`: atrapa `FakeWindowApi` (`:10-128`) ma `Foreground` domyślnie `(100, 4242)`, czyli okno, które testy minimalizują (100), a shell to 200. `PollsUntilMinimized` działa dziś tylko dla `MinimizeNoActivate` (`:74`), a `GetForeground` jest stałe i nie trafia do `Calls`. Testy, które minimalizują okno 100 i oczekują `show:MinimizeNoActivate` (`Minimize_uses_show_min_no_active_and_never_hides` `:169`, `:215`, `:229`, `:244`), po K1 dostaną `SW_MINIMIZE`: dev zachowuje ich intencję (np. `Foreground` na inne okno dla ścieżki „w tle” i osobny test ścieżki „na wierzchu”), bez osłabiania asercji.
- `tools/check-moonlight-return.ps1` (873 linie): `Set-FrontWindow` (`:465-476`, Alt `keybd_event` + `SetForegroundWindow`) jest wołane przed pierwszym OK (`:691`) i po każdym Home przed OK (`:741`); jego Alt trafia do shella i odbiera produktowi prawo do `direct` przy `ActivateWindow` (analiza Winstona #2: `ActivateWindow unlock=alt` ×17 w E2E #3). Wiersz Home (`:734-736`) ma już `unlock=` z `ShowShell`; `Get-HomeKeyProblems` (`:255-262`), `Get-StandInProblems` (`:242-253`), `Get-HomeCycleProblems` (`:110-127`), `Get-ReturnCycleProblems` (`:129-146`) i przypadki `-SelfTest` (`:279-384`, pomocnik `WindowCommand` `:298` buduje wpis bez `unlock`/`show`) to miejsca nowych asercji G2/G3.
- `tools/check-native-tracer.ps1` i `tools/check-home-s10.ps1` nie czytają `unlock`; wartości z ich przebiegów odczytuje etap E2E z logu (`windowCommand`). `check-home-s10.ps1:961` ma własny Alt w swoim `Set-FrontWindow`; poza zakresem.
- `_bmad-output/initiative-mediastation-mvp/deferred-work.md:3174-3182`: DW-306 (`status: done 2026-11-24`, `resolution` opisuje kolejność direct → attach → alt, którą E2E #3 obaliło). Wolne numery DW od DW-307.

## Tasks & Acceptance

**Execution:**

Zadania 1-3 zrobione w Dev 10.5 (#1-#3); re-drive #2 robi zadania 4-9 (K1).

- [x] `tests/MediaStation.Core.Tests/OrchestratorMoonlightReturnTests.cs` (nowy) -- testy wierszy macierzy Home, Powrót, 16 cykli, Back w grze i Back w tle na `StartedWith(WebAndMoonlight())`. Każda komenda przez `Assert.Collection` z wartościami (`hwnd` 0x1A2B, `rootPid` 4321, `InputMode`, `AppType.Moonlight`, `PointerPolicy.Allowed`). W pętli 16 cykli: brak `StartApp`, `SendPagePause` i `ScheduleTimer` oraz stan ze snapshotu. Po każdym powrocie Back daje `SendKey` z `Vk` 0x1B i nowym `cmdId`, a stan zostaje `Foreground`. To dowód `verify` „kolejność komend AD-5, Background → Foreground bez StartApp”.
- [x] `tools/sdl-app-standin/sdl-app-standin.csproj`, `Program.cs` (nowe) -- `WinExe` `net10.0-windows`, `TreatWarningsAsErrors`, bez WinForms. P/Invoke: `SetProcessDpiAwarenessContext(-4)`, `RegisterClassExW("SDL_app")`, `CreateWindowExW` (`WS_POPUP | WS_VISIBLE`, bez właściciela, na `rcMonitor` monitora głównego), pętla komunikatów, czarne tło. Do `standin-events.jsonl` obok exe dopisuje po linii JSON: `start {pid, args}`, `key {vk}` (`WM_KEYDOWN`/`WM_SYSKEYDOWN`), `activate {active}` i `close` (`WM_CLOSE` → `DestroyWindow` → exit 0). Bez audio. Okno zastępcze strumienia, gdy host nie odpowiada.
- [x] `tools/check-moonlight-return.ps1` -- zmiany:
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
- [x] Pomiar K1 przed zmianą produktu (sonda jednorazowa, poza repozytorium: `%TEMP%\k1-handoff-probe.ps1`, nie commitowana) -- zbudować stand-in (`dotnet build tools/sdl-app-standin/sdl-app-standin.csproj -c Release -o %TEMP%\k1-probe\standin`). Sonda w swoim procesie pokazuje zwykłe okno WinForms („shell zastępczy”, pełny ekran, nie topmost) i stawia je na pierwszym planie, potem uruchamia stand-in (on wychodzi nad formę i bierze foreground). 16 razy: `SendInput` Escape (stand-in na wierzchu dostaje klawisz, jak po Back w E2E #3), 300 ms, `ShowWindowAsync(standin, SW_MINIMIZE)` (6), czekanie ≤ 10 × 50 ms na `IsIconic(standin)` i `GetForegroundWindow() != standin`, zapis: `iconic`, okno na wierzchu (forma, stand-in, inne), liczba poll; potem forma (proces na pierwszym planie; sonda pompuje jej komunikaty `Application.DoEvents()` w każdym czekaniu) robi `ShowWindow(standin, SW_RESTORE)` i `SetForegroundWindow(standin)`. Na końcu `standin-events.jsonl`: dokładnie 16 × vk 27, nic więcej. Wynik (tabela 16 wierszy w skrócie, liczby) do Implementation Notes. Rozstrzygnięcie: (a) w 16 z 16 stand-in jest `iconic`, a foreground ma forma → dalej K1 jak w zadaniach 5-9; (b) stand-in `iconic` i bez foreground w 16 z 16, ale foreground choć raz ma inne okno niż forma → dalej K1 (G1 jest możliwe, łańcuch zostaje rezerwą), zapis w Implementation Notes jako ryzyko G2, K2 rozstrzyga Ticket lead po E2E; (c) choć raz stand-in nie jest `iconic` albo ma foreground po 500 ms, albo dostał klawisz inny niż Escape → HALT `blocked` z wynikiem sondy (ścieżka „G1 nie przechodzi” decyzji: idzie do Sofii przez Ticket lead), bez zmiany produktu.
- [x] `src/MediaStation.App/Platform/Window/IWindowApi.cs`, `Win32WindowApi.cs` -- `WindowShow.Minimize` z komentarzem (`SW_MINIMIZE`: okno na pierwszym planie samo oddaje foreground następnemu oknu w Z-order, bez zdarzenia wejścia; nigdy `SW_HIDE`, AD-5); komentarz `MinimizeNoActivate` („każde inne okno”); mapowanie na `SW_MINIMIZE` przez `ShowWindowAsync`; komentarz `:35` po angielsku.
- [x] `src/MediaStation.App/Platform/Window/WindowCommandExecutor.cs` -- K1:
  - `Minimize(hwnd)`: po `IsWindow`, gdy `_api.GetForeground().Hwnd == hwnd`, to `ShowAsync(hwnd, WindowShow.Minimize)`, `_show = "minimize"` i `_handoffFrom = hwnd`; inaczej `ShowAsync(hwnd, MinimizeNoActivate)` i `_show = "minimizeNoActivate"`. `_minimizePosted = hwnd` w obu gałęziach (bez zmian). `_show` zerowane w `Execute` jak `_unlock`, pisane przez `Report` jako `show`, także przy porażce `ShowAsync`.
  - Oczekujące przekazanie zużywa następna wykonana komenda okna: na początku `Execute` odczytać `_handoffFrom` do zmiennej lokalnej i wyzerować pole (po odczycie, przed `Run`; komenda `MinimizeWindow` ustawia je od nowa). Tylko `ShowShell` z tą wartością czeka.
  - `ShowShellWindow`: po sprawdzeniu uchwytu shella, gdy jest oczekujące przekazanie z okna `left`, czekanie `for (i < RestorePolls && !(IsIconic(left) && GetForeground().Hwnd != left)) _delay(RestorePollInterval)` przed show i raise (najwyżej 10 opóźnień, potem dalej bez błędu). Po show i `RaiseAsync`: gdy `_api.GetForeground().Hwnd == handle`, to `_unlock = "handoff"` i wynik bez wywołania `TakeForeground`; inaczej `TakeForeground(handle)` jak dziś. Sprawdzenie „shell już na wierzchu” obowiązuje każdy `ShowShell`, także bez wcześniejszej minimalizacji (Design Notes).
  - `ActivateWindow` i `TakeForeground` bez zmian (G3 zależy od wierności kontroli, nie od produktu). Komentarz klasy i nowych metod po angielsku: kolejność `handoff` → `direct` → `attach` → Alt, lista `unlock` (`handoff`, `direct`, `attach`, `alt`) i pole `show`.
- [x] `tests/MediaStation.Core.Tests/WindowCommandExecutorTests.cs` -- atrapa: `GetForeground` może zmienić wartość po minimalizacji `Minimize` (np. `ForegroundAfterMinimize` ustawiane, gdy `PollsUntilMinimized` dobiegnie zera, albo od razu), `PollsUntilMinimized` działa dla obu trybów minimalizacji, liczba `_delay` jest liczona. Nowe testy (po jednym na wiersz macierzy K1): `Minimize_of_the_foreground_window_uses_sw_minimize_and_logs_show_minimize`; `Minimize_of_a_background_window_uses_show_min_no_active_and_logs_show_minimize_no_activate`; `Show_shell_after_a_handoff_minimize_waits_then_logs_unlock_handoff_without_unlocking` (kolejność w `Calls`: show:Minimize, potem show shella i raise dopiero po minimalizacji, brak `foreground`, `attach`, `alt`); `Show_shell_after_a_handoff_to_a_third_window_falls_back_to_the_unlock_chain`; `Show_shell_after_a_minimize_that_never_lands_waits_ten_polls_then_unlocks`; `Show_shell_with_the_shell_already_on_top_logs_handoff_and_does_not_wait`; `A_pending_handoff_is_dropped_by_the_next_window_command` (np. `MinimizeWindow` na wierzchu, `ReportForeground`, potem `ShowShell` bez czekania); `Activate_right_after_a_foreground_minimize_still_waits_for_it`. Istniejące testy z oknem 100 na wierzchu dopasować wg Code Map, bez osłabiania asercji (`Minimize_uses_show_min_no_active_and_never_hides` zostaje dla okna w tle i dochodzi „never `HideOsk`” dla obu trybów).
- [x] `tools/check-moonlight-return.ps1` -- wierność i bramka:
  - `Set-FrontWindow` w obu miejscach (`:691`, `:741`) tylko, gdy `GetForegroundWindow() != $shell`; inaczej `Note '<label>: shell already on top, no Set-FrontWindow'`, a gdy jest wołane, `Note` z powodem (okno na wierzchu). Alt kontroli nie może poprzedzać OK, gdy shell jest na wierzchu.
  - Wiersz Home pokazuje `show=` z wpisu `MinimizeWindow` okna strumienia (obok `unlock=`).
  - Nowe funkcje czyste: `Get-HomeUnlockProblems -Entries -Hwnd -Label` (G2: dokładnie jeden `MinimizeWindow` tego `hwnd` z `show = minimize`; każdy `ShowShell` z `unlock` w `handoff`, `direct`, `attach`; `alt` albo brak `unlock` to problem z nazwą wartości) i `Get-ReturnUnlockProblems -Entries -Hwnd -Label` (G3: `ActivateWindow` tego `hwnd` bez `unlock = alt`). Wywołane w każdym cyklu, w obu trybach (stand-in i prawdziwy klient). Porażka G2/G3 to porażka przebiegu (exit 1), nie `info`.
  - `-SelfTest`: pomocnik `WindowCommand` przyjmuje `unlock` i `show`; przypadki pass (`handoff`; `direct`; `attach`; powrót `direct`) i fail (`ShowShell unlock=alt`; brak `unlock`; `MinimizeWindow show=minimizeNoActivate`; brak `MinimizeWindow`; `ActivateWindow unlock=alt`).
  - Komentarz przy `Get-HomeKeyProblems` i `.DESCRIPTION`: Home oddaje foreground przez `SW_MINIMIZE` (K1), bramki G1-G3, `Set-FrontWindow` tylko przy shellu nie na wierzchu.
- [x] `_bmad-output/initiative-mediastation-mvp/deferred-work.md` -- DW-306: `resolution` przepisana na K1 (E2E #3 na `cb5e060`: `attach` 0/32, `unlock=alt` ×32; decyzja Winstona #2 6be93e35, przekazanie przez `SW_MINIMIZE`, pola `show` i `unlock=handoff`, bramka G1-G3), z datą i `(auto)`; `status` zostaje `done 2026-11-24`. Zdanie, że wariant, który wygra w E2E (K1 albo K2), dopisze etap, który go potwierdzi.

**Acceptance Criteria:**
- Given gałąź zbudowana na UM760, when `dotnet test`, then przechodzą testy `OrchestratorMoonlightReturnTests` (kolejność AD-5 Home i powrotu, 16 cykli bez `StartApp`, Back `SendKey(0x1B)` po powrocie i jego brak w tle), nowe testy K1 w `WindowCommandExecutorTests` (każdy wiersz macierzy K1: `SW_MINIMIZE` tylko dla okna na wierzchu, czekanie przed show i raise, `unlock=handoff` bez wywołań odblokowania, rezerwa łańcucha, termin 10 × 50 ms, zużycie przekazania przez następną komendę) oraz reszta zestawu (wyjątek DW-301 z Verification).
- Given UM760, host strumienia odpowiada na 47989, MediaStation i Moonlight nie działają, when `tools/check-moonlight-return.ps1` (16 cykli), then exit 0. Każdy z 16 powrotów daje to samo `hwnd` okna `SDL_app` na wierzchu. Log ma `audioRuleApplied muted:true` po każdym Home i `muted:false` po każdym powrocie dla `rootPid` strumienia oraz każde Back jako `backPolicyApplied {policy: key, vk: 27}` z `keyInjection`, bez zmiany stanu. Jest jedno `appLaunch`, jedno `appWindowAttached`, zero `processExited` i żadnego `warn`/`error` poza `appIconMissing`. Log klienta ma jedno połączenie RTSP i klatki. Każde Home ma `MinimizeWindow show=minimize` i `ShowShell unlock` równe `handoff` (dopuszczalne `direct`, `attach`), nigdy `alt` (G2), a żaden `ActivateWindow` nie ma `unlock=alt` (G3).
- Given host strumienia nie odpowiada w obu sondach E2E, when `tools/check-moonlight-return.ps1 -StandIn`, then exit 0 z tymi samymi asercjami okna, audio (`muted`), Back i logu. Stand-in dostał dokładnie 16 klawiszy 0x1B i żadnego innego, także Alt (vk 18) na Home (G1; tolerancja z podejścia 2 cofnięta w Dev 10.5 #3, patrz Plan Change Log). Każdy z 16 wierszy Home ma `show=minimize` i `unlock=handoff` (dopuszczalne `direct`, `attach`), nigdy `alt` (G2), żaden `ActivateWindow` nie ma `unlock=alt` (G3), a `settings.json` i `apps.json` są po przebiegu bajt w bajt takie jak przed nim.
- Given host nie odpowiada i brak `-StandIn`, when kontrola startuje, then kończy się exit 2 z `VERDICT could not run: Sunshine not reachable`, bez uruchamiania MediaStation.
- Given UM760 po zmianie K1, when `tools/check-home-s10.ps1 -InjectHome` i `tools/check-native-tracer.ps1`, then oba exit 0; w logu `check-native-tracer.ps1` każdy `ShowShell` po Home nad Notatnikiem ma `unlock=handoff` (albo `direct`/`attach`, z wartością zapisaną), a żaden `windowCommand` obu przebiegów nie ma `unlock=alt`; wartości `show` i `unlock` są zapisane w `## E2E checks`.
- Given UM760 przed zmianą produktu, when sonda K1 z zadania 4 (16 cykli Escape → `SW_MINIMIZE`), then wynik (a) albo (b) z zadania 4 jest zapisany w Implementation Notes z liczbami; przy (c) przebieg kończy się `blocked` bez zmiany produktu.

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

Dev 10.5 #2 (re-drive #2, K1), 2026-11-24, UM760 (`MEDIASTATION`, `F7BSI`, `EliteMini Series`; sprawdzone poleceniem z AGENTS.md na początku etapu). Baza etapu: `dd04e34`; diff przeglądu to zmiana K1 od `dd04e34`.
- **Sonda K1 (zadanie 4), wynik (a).** `%TEMP%\k1-handoff-probe.ps1` (poza repozytorium; stand-in zbudowany do `%TEMP%\k1-probe\standin`; pierwsze podejście padło na `FindWindowW(..., $null)`, bo PowerShell przekazał pusty napis zamiast null, poprawione `[NullString]::Value`). Okno zastępcze shella (WinForms, pełny ekran, nie topmost) pod stand-inem na pierwszym planie; 16 razy: `keybd_event` Escape (stand-in na wierzchu), 300 ms, `ShowWindowAsync(standin, SW_MINIMIZE)`, czekanie ≤ 10 × 50 ms na `IsIconic(standin)` i foreground ≠ stand-in, potem `SW_RESTORE` i `SetForegroundWindow(standin)` przez proces okna zastępczego. Wynik: `iconic` 16/16 po 1 odczycie (`polls` = 1 w każdym cyklu), foreground = okno zastępcze shella 16/16 zaraz po minimalizacji i 16/16 po dalszych 450 ms, `iconic` nadal 16/16 po 450 ms; `standin-events.jsonl`: 16 × vk 27 i żadnego innego klawisza (`total=16 esc=16 other=0`). Linia „summary” sondy pokazała `iconic ...=False` przez błąd w warunku skryptu (`-not iconic -or iconic500` zamiast `-not iconic500`); tabela 16 wierszy (wszystkie `True`/`True`/`form`) jest dowodem. Rozstrzygnięcie: (a), dalej K1; sonda nie wchodzi do repozytorium.
- **`WindowShow.Minimize`** (`IWindowApi.cs`, `Win32WindowApi.cs`): `SW_MINIMIZE` przez `ShowWindowAsync`; komentarze po angielsku.
- **`WindowCommandExecutor`**: `Minimize` wybiera `Minimize` (okno na wierzchu wg `GetForeground().Hwnd`) albo `MinimizeNoActivate`, zapisuje `_show` (`minimize`/`minimizeNoActivate`, także przy porażce `ShowAsync`) i `_handoffFrom`; `Execute` odczytuje i zeruje `_handoffFrom` przed `Run` (przekazanie zużywa następna komenda), zeruje `_show` i `_unlock`; `ShowShellWindow(handoffFrom)` czeka ≤ 10 × 50 ms na `IsIconic(left) && GetForeground() != left`, robi show i raise, a gdy shell jest na wierzchu, loguje `unlock=handoff` bez `SetForeground`/attach/Alt, inaczej `TakeForeground`; `Report` pisze `show`. `ActivateWindow` i `TakeForeground` bez zmian poza komentarzem.
- **Testy** (`WindowCommandExecutorTests`, 41 w klasie): atrapa `FakeWindowApi` dostała `MinimizeHandsOverTo` i `HandoffExtraPolls` (foreground przechodzi przy lądowaniu minimalizacji albo kilka odczytów później, wpis `handoff` w `Calls`), `PollsUntilMinimized` działa dla obu trybów. Nowe: `Minimize_of_the_foreground_window_uses_sw_minimize_and_logs_show_minimize`, `Minimize_of_a_background_window_uses_show_min_no_active_and_logs_show_minimize_no_activate`, `A_minimize_the_system_refuses_still_logs_how_it_was_requested`, `Show_shell_after_a_handoff_minimize_waits_then_logs_unlock_handoff_without_unlocking`, `Show_shell_keeps_waiting_after_the_minimize_landed_until_the_foreground_moved` (z przeglądu; mutacja bez warunku `GetForeground() != left` ją wywala), `Show_shell_after_a_handoff_to_a_third_window_falls_back_to_the_unlock_chain`, `Show_shell_after_a_minimize_that_never_lands_waits_ten_polls_then_unlocks`, `Show_shell_with_the_shell_already_on_top_logs_handoff_and_does_not_wait`, `A_pending_handoff_is_dropped_by_the_next_window_command`, `Activate_right_after_a_foreground_minimize_still_waits_for_it`; `Minimize_uses_show_min_no_active_and_never_hides` stał się teorią (okno w tle / na wierzchu) z asercją „nigdy `HideOsk`”; dwa istniejące testy z oknem 100 na wierzchu dostały `show:Minimize`, asercje bez osłabienia.
- **Kontrola** (`tools/check-moonlight-return.ps1`): `Get-HomeUnlockProblems` (G2) i `Get-ReturnUnlockProblems` (G3) wołane w każdym cyklu w obu trybach; `Set-FrontWindowIfNeeded` zamiast `Set-FrontWindow` (przed pierwszym OK i przed OK w cyklu), z `Note` o powodzie; wiersz Home pokazuje `show=` i `unlock=`, po OK wiersz `unlock=` powrotu; 13 nowych przypadków self-testu (pass: `handoff`, `direct`, `attach`, powrót `direct`; fail: `ShowShell unlock=alt`, brak `unlock`, `show=minimizeNoActivate`, brak `show`, brak `MinimizeWindow` strumienia, dwa `MinimizeWindow`, `ActivateWindow unlock=alt`, `alt` dla innego okna ignorowany); `.DESCRIPTION` i komentarz przy `Get-HomeKeyProblems` opisują K1 i bramki.
- **DW-306**: `resolution` przepisana na K1 (data i `(auto)`), `status` bez zmian (`done 2026-11-24`). Nowych DW nie dopisano (K2 i rezerwa „G1 przechodzi, G2 nie” to decyzje Ticket lead po E2E).
- **Decyzje (2026-11-24 (auto))**: przegląd dotyczy zmiany od `dd04e34` (baza etapu), nie od `baseline_revision` całego zgłoszenia, jak w poprzednich przebiegach; zapisy G2 w kontroli przyjmują `handoff`/`direct`/`attach` zgodnie z bramką decyzji, bez rozróżniania, czy `handoff` poprzedziła minimalizacja (wiersz macierzy „Shell już na wierzchu”).
- **Weryfikacja (UM760)**: `dotnet build` 0 ostrzeżeń 0 błędów; `dotnet test` 4067 z 4067 (DW-301 nie wystąpił); `dotnet build tools/sdl-app-standin -c Release` 0/0; `check-moonlight-return.ps1 -SelfTest` exit 0 w `powershell` i `pwsh`; `check-checks-module.ps1` i `check-run-entries.ps1` exit 0 w obu edycjach; AC 4 (`-MoonlightHost mediastation-no-such-host.invalid`, bez `-StandIn`): exit 2 `Sunshine not reachable`. Przebiegi na żywo (host, `-StandIn`, `check-home-s10.ps1 -InjectHome`, `check-native-tracer.ps1`) należą do etapu E2E.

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

### 2026-11-24 (auto) — Plan 10.5 #2, po E2E podejście 3, decyzja Winstona #2 (re-drive #2)
- Wyzwalacz: E2E podejście 3 na `cb5e060` (fail AC 3): stand-in dostał 15 × Alt na Home, `unlock=attach` 0/32, `unlock=alt` ×32 (ShowShell 15, ActivateWindow 17). Winston #2 (sesja 6be93e35, ran on UM760): prawo do foreground zależy od historii wejścia i builda Windows, więc żaden sposób odblokowania nie jest pewny; decyzja „Home nie wysyła klawisza” bez zmian, mechanizm K1 (wpis 5 na `e47607d`).
- Zmiana: zadania 4-9 (sonda K1, `WindowShow.Minimize`, `show` i `unlock=handoff` w wykonawcy, testy K1, `Set-FrontWindow` tylko przy shellu nie na wierzchu i asercje G2/G3 w kontroli, DW-306), wiersze macierzy K1, AC 1-3 i nowe AC 5 (regresja Home S10 i native-tracer) i AC 6 (sonda K1), Code Map, Design Notes, Verification. W `<intent-contract>`: punkt Always o `MinimizeWindow` (`SW_MINIMIZE` dla okna na wierzchu), nowy punkt Always „Home nie wysyła klawisza”, wyjątek decyzji w punkcie Never.
- Naprawa: blok wyniku Dev 10.5 #3 był wklejony w środek punktu Never w `<intent-contract>` (punkt urwany po „chyba że”). Blok przeniesiony bez zmian do `## Auto Run Result`, punkt Never przywrócony.
- Trasa (2026-11-24 (auto)): plan miał status `in-progress`, co w `bmad-build-auto` prowadzi do implementacji; wywołanie kazało zaplanować i zatrzymać się („Halt after planning.”), więc plan przeszedł krok planu i bramkę gotowości, a status to `ready-for-dev`.
- Znany zły stan, którego unikamy: Alt kontroli przed OK przy shellu na wierzchu (fałszuje `unlock` powrotu), tolerancja `alt` w kontroli, czekanie przekazania na stare okno w późniejszym Home.
- KEEP: łańcuch `direct` → `attach` → Alt jako rezerwa, `WaitForPostedMinimize` przy powrocie, 16 cykli i funkcje czyste kontroli, G1 z dokładnym licznikiem klawiszy.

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

### 2026-11-24 — Review pass (Dev 10.5 #2 re-drive, diff = zmiana K1 od `dd04e34`)
- verdicts: 21 findings — high 0, medium 1, low 18, false 2, maybe-false 0 (Blind Hunter 9, Edge Case Hunter 9, Verification Gap 1 + 2 w „Other findings”); Intent Alignment: 6 różnic opisowych, bez wierszy
- findings:
  - `[low]` `[reject]` Blind Hunter 1: DW-306 `done`, a K1 potwierdzi dopiero E2E — plan (zadanie 9) każe zostawić `done 2026-11-24` i dopisać zdanie, że wygraną potwierdzi etap, który ją zobaczy; naprawa to zmiana planu.
  - `[low]` `[reject]` Blind Hunter 2: długa `resolution` DW-306 — kosmetyka; historia (E2E #3, `attach` 0/32) jest w tekście.
  - `[low]` `[reject]` Blind Hunter 3: G2 przyjmuje `direct`/`attach` i „ShowShell has no unlock” przy nieudanym `ShowShell` — bramka G2 to decyzja Winstona #2; nieudany `ShowShell` zgłasza też `Get-HomeCycleProblems` (`not completed`), a brak wpisu `ShowShell` zgłasza `no ShowShell in the log`.
  - `[low]` `[reject]` Blind Hunter 4: `unlock=handoff` także gdy shell był na wierzchu bez minimalizacji — wiersz macierzy „Shell już na wierzchu” i Design Notes (2026-11-24 (auto)); w kontroli G2 wiąże `handoff` z minimalizacją przez `show=minimize`.
  - `[low]` `[reject]` Blind Hunter 5: `SW_MINIMIZE` dla każdego typu aplikacji bez testu na innych — tak mówi macierz (okno na wierzchu); regresję Netflix/native pilnują `check-home-s10.ps1` i `check-native-tracer.ps1` w E2E (AC 5).
  - `[low]` `[reject]` Blind Hunter 6: `GetForeground().Hwnd == hwnd` kruchy dla okien właścicielskich — `MoonlightHost` dołącza tylko okno bez właściciela, a pomyłka kończy się `show=minimizeNoActivate` i łańcuchem, który G2 zgłosi głośno; dodatkowa gałąź bez dowodu potrzeby.
  - `[low]` `[reject]` Blind Hunter 7: brakujące testy (mapowanie `Win32WindowApi`, dwa `MinimizeWindow` z rzędu, `_handoffFrom` po porażce show, wartość `show` w teorii) — drobne; przypadek istotny (iconic, a foreground jeszcze nie przeszedł) zgłosił Verification Gap 1 i jest załatany; mapowanie to jedna linia sprawdzana na żywo przez G2.
  - `[low]` `[reject]` Blind Hunter 8: pola stanu `_unlock`/`_show`/`_handoffFrom` ad hoc i do 500 ms blokady wątku — refaktoryzacja bez udowodnionej szkody; granica 10 × 50 ms jest decyzją Winstona i wierszem macierzy.
  - `[low]` `[patch]` Blind Hunter 9 (część): komentarze `WindowShow.Minimize` w `IWindowApi.cs` po polsku — real (kod i komentarze po angielsku, AGENTS.md); poprawka: tekst angielski (razem z Intent Alignment). Reszta wiersza (brak self-testu `Set-FrontWindowIfNeeded`, brak strażnika null w `[int64]$_.data.hwnd`) odrzucona: funkcja woła Win32 i jest sprawdzana na żywo, a `ActivateWindow` zawsze niesie `hwnd`.
  - `[low]` `[reject]` Edge Case Hunter 1: okno `left` zniszczone w czasie czekania — czekanie do 500 ms bez szkody, a zdarzenie jest rzadkie (koniec strumienia w tej samej chwili co Home).
  - `[low]` `[reject]` Edge Case Hunter 2: handle shella nieświeży po czekaniu — shell nie jest odtwarzany w ciągu 500 ms; efekt to `Unexpected` jak dziś.
  - `[low]` `[reject]` Edge Case Hunter 3: nieużyte przekazanie po minimalizacji bez `ShowShell` (`Orchestrator.Attach.cs`, `Startup.cs`) — dla Home nad `moonlight` i `native` następną komendą jest `MinimizeWindow` nowej partii, który zużywa stare przekazanie; skutek ograniczony do `web` i do jednego czekania ≤ 500 ms, opisany w Design Notes („Przekazanie zużywa następna komenda okna”).
  - `[low]` `[reject]` Edge Case Hunter 4: okno właścicielskie na wierzchu — jak Blind Hunter 6.
  - `[low]` `[reject]` Edge Case Hunter 5: zminimalizowany shell przywracany asynchronicznie, a foreground czytany od razu — shell jest pod oknem aplikacji, nie zminimalizowany; w skrajnym przypadku daje to łańcuch `direct`, jak przed K1.
  - `[false]` `[reject]` Edge Case Hunter 6: `GetForegroundWindow` zero i `Get-WindowClass` w `Note` — `GetClassNameW` na pustym uchwycie zwraca 0 (pusta klasa), nie rzuca; wynik funkcji jest `[void]`.
  - `[false]` `[reject]` Edge Case Hunter 7: G2 przechodzi bez wpisu `ShowShell` — `Get-HomeCycleProblems` (`:118-122`) zgłasza `no ShowShell in the log` w tym samym cyklu.
  - `[low]` `[reject]` Edge Case Hunter 8 (claim): „nieaktualne przekazanie nie opóźni Home” — to samo co Edge Case Hunter 3, opóźnienie ≤ 500 ms w wąskim przypadku jest świadomie przyjęte w Design Notes.
  - `[low]` `[reject]` Edge Case Hunter 9 (claim): w diffie nie ma sondy ani Implementation Notes — sonda jest poza repozytorium z założenia (Design Notes), a wynik jest w Implementation Notes tego przebiegu.
  - `[medium]` `[patch]` Verification Gap 1: brak testu „okno już `iconic`, a foreground jeszcze nie przeszedł” — real: po usunięciu warunku `GetForeground() != left` wszystkie testy zostają zielone, a Home mógłby wysłać Alt (DW-306). Poprawka: atrapa `HandoffExtraPolls` i test `Show_shell_keeps_waiting_after_the_minimize_landed_until_the_foreground_moved`; mutacja bez warunku wywala ten test.
  - `[low]` `[reject]` Verification Gap, Other 1: mapowanie `WindowShow.Minimize` → `SW_MINIMIZE` bez testu — sam lens nie zgłasza luki; jedna linia, na żywo sprawdza ją G2 (`show=minimize`, `unlock` ≠ `alt`).
  - `[low]` `[reject]` Verification Gap, Other 2: skompensowane minimalizacje (`Attach.cs:55`, `Startup.cs:79`, `Failures.cs:130`) dostają `SW_MINIMIZE`, gdy okno jest na wierzchu — tak mówi macierz i Code Map planu; foreground idzie do następnego okna w Z-order, a spóźnione okno w tle ma zwykle pod sobą shell.
  - Intent Alignment (opisowo, bez wierszy): (1) diff realizuje gałąź „wada produktu” K1 (wiersze macierzy 66-71), reszta intencji jest w poprzednich commitach; (2) testy wykonawcy używają atrapy `IWindowApi`, a prawdziwe zachowanie `SW_MINIMIZE` pokazuje sonda K1 i G1-G3 w E2E; (3) G2 w kontroli jest ostrzejsze niż wiersz macierzy (odrzuca `minimizeNoActivate` i `alt` dla okna strumienia) z decyzji Winstona #2; (4) `unlock=handoff` bywa też etykietą „shell już na wierzchu” (wiersz macierzy); (5) test „Activate ... still waits for it” opiera się na `_minimizePosted`, a nie na `_handoffFrom` (przekazanie zużywa tylko `ShowShell`); (6) komentarze `IWindowApi.cs` po polsku — załatane.

## Design Notes

- **Produkt bez zmian w planie (2026-11-24 (auto)).** Ścieżki Home, powrotu i Back dla `moonlight` są w Core od 10.2 i działały na żywo w 2 cyklach 10.3. Wpis przypina je testem i 16 cyklami na produkcyjnym hoście. Wada znaleziona w E2E wraca do dev jako poprawka z testem regresji (reguła `## E2E checks`).
- **`--mute-on-focus-loss` (2026-11-24 (auto)).** Moonlight sam ścisza się tylko bez fokusu. Dowodem „nie wycisza po powrocie” jest więc okno strumienia na pierwszym planie po każdym powrocie i ostatnie `audioRuleApplied` dla `rootPid` równe `muted:false`. Słyszalny dźwięk gry jest w odbiorze na UM760, bo dziś Moonlight nie ma tu domyślnego urządzenia audio.
- **Stand-in i `settings.json` (2026-11-24 (auto)).** `MoonlightHost` czyta klienta tylko z `moonlightExe`, więc stand-in wymaga czasowej zmiany `settings.json`, z kopią i przywróceniem jak przy `apps.json`. Zakaz zmiany `settings.json` z 10.3 dotyczył `check-moonlight-host.ps1` i tam zostaje. Stand-in to osobny projekt, nie `Add-Type -OutputAssembly`, bo ma działać w `pwsh` 7.
- **DW-40 (best-effort, decyzja z briefu 2026-11-24 (auto)).** Jeden monitor: sprawdzamy pokrycie monitora i monitor shella, a kilka monitorów i TV są n/a z powodem. TV zostaje w odbiorze. DW-40 nie zamykamy, bo robi to Sofia po odbiorze.
- **K1, przekazanie przez minimalizację (decyzja Winstona #2, 2026-11-24 (auto), sesja 6be93e35, wpis 5 na `e47607d`).** Prawo do foreground zależy od historii wejścia i builda Windows (E2E #3: `attach` 0/32). `SW_MINIMIZE` okna na wierzchu wykonuje wątek tego okna, więc foreground przechodzi na następne okno w Z-order (shell pod nim) bez zdarzenia wejścia i bez prawa MediaStation do foreground. Każde inne okno dostaje `SW_SHOWMINNOACTIVE`, więc minimalizacja nie kradnie okna wybranego przez użytkownika (L2 z przeglądu 2026-10-27 zostaje). K2 (ruch myszy 0,0 przed Alt, `unlock=pointer`) nie wchodzi do tego planu: rusza tylko wtedy, gdy E2E pokaże porażkę G2, i to decyzja Ticket lead po E2E.
- **`handoff` przy każdym `ShowShell` z shellem na wierzchu (2026-11-24 (auto), Plan 10.5 #2).** Brzmienie Winstona („gdy shell jest już na wierzchu, `unlock=handoff` bez `SetForeground`”) nie wiąże tego z minimalizacją. Shell na wierzchu nie potrzebuje odblokowania także w Home w trybie shell i w `check-home-s10.ps1` (shell-top), więc te wpisy zmienią się z `direct` na `handoff`. To zmienia tylko log; żadna kontrola nie wymaga dziś `direct`.
- **Przekazanie zużywa następna komenda okna (2026-11-24 (auto), Plan 10.5 #2).** `MinimizeWindow` bez `ShowShell` wysyłają też spóźnione okno w `Background` i start. Gdyby przekazanie czekało na pierwszy `ShowShell`, Home kilka minut później czekałby na stare okno, które mogło już wrócić (do 500 ms opóźnienia Home). Dlatego czeka tylko `ShowShell`, który przychodzi zaraz po tej minimalizacji, a w Home nad `moonlight` i `native` jest to kolejna komenda partii.
- **Sonda K1 poza repozytorium (2026-11-24 (auto), Plan 10.5 #2).** Decyzja wymaga pomiaru K1 na stand-inie przed oparciem się na nim, a etap dev nie uruchamia aplikacji ani kontroli na żywo. Sonda sprawdza tylko mechanizm (wątek okna oddaje foreground oknu pod nim, bez klawisza) bez MediaStation; bramką produktu zostaje E2E. Sonda nie trafia do `tools/`, bo `check-checks-module.ps1` przegląda skrypty kontroli, a pomiar jest jednorazowy; jej wynik jest w Implementation Notes.
- **Kontrola egzekwuje G2 i G3 (2026-11-24 (auto), Plan 10.5 #2).** Bramka decyzji to G1-G3, więc kod wyjścia kontroli niesie wszystkie trzy, w obu trybach, a etap E2E nie porównuje logów ręcznie. Rezerwa decyzji („G1 przechodzi, G2 nie: decyzja zachowana, `unlock=alt` jako nowy DW”) to decyzja Ticket lead po E2E, który wtedy wyłącza krok jawnie z nazwą DW (reguła AGENTS.md o znanym czerwonym kroku); kontrola nie toleruje `alt` z góry.
- **Wierność kontroli.** `Set-FrontWindow` kontroli wysyła Alt (`keybd_event`) do shella przed każdym OK i odbiera produktowi prawo do `direct` przy powrocie (`ActivateWindow unlock=alt` ×17 w E2E #3, analiza Winstona #2). Prawdziwy pilot nie robi tego, więc kontrola woła go tylko, gdy shell nie jest na wierzchu.

## Verification

**Commands:**
- `dotnet build` -- expected: 0 błędów, 0 ostrzeżeń.
- `dotnet test` -- expected: wszystkie przechodzą. Gdy pada tylko `ForegroundTextSinkNotepadTests.A_burst_of_keys_queued_without_waiting_reaches_a_real_notepad_in_order`, powtórzyć go 3 razy i zapisać „intermittent, DW-301”; nie blokuje. Każdy inny padający test blokuje (nazwa i 3 powtórki w planie).
- `dotnet build tools/sdl-app-standin/sdl-app-standin.csproj -c Release` -- expected: 0 błędów, 0 ostrzeżeń.
- `powershell -NoProfile -ExecutionPolicy Bypass -File tools/check-moonlight-return.ps1 -SelfTest` i `pwsh -NoProfile -File tools/check-moonlight-return.ps1 -SelfTest` -- expected: exit 0.
- `powershell -NoProfile -ExecutionPolicy Bypass -File tools/check-checks-module.ps1` i `tools/check-run-entries.ps1`, potem `pwsh -NoProfile -File` z tymi samymi dwoma -- expected: każdy exit 0.
- Sonda K1 z zadania 4 (`powershell -NoProfile -ExecutionPolicy Bypass -File %TEMP%\k1-handoff-probe.ps1`), przed zmianą produktu -- expected: wynik (a) albo (b) z zadania 4; (c) to HALT `blocked`.
- `dotnet test --filter FullyQualifiedName~WindowCommandExecutorTests` -- expected: wszystkie przechodzą, w tym nowe testy K1 (każdy wiersz macierzy K1 ma test, który się wykonał).

**E2E (fp-e2e stage):**
- `dotnet publish src/MediaStation.App -c Release -r win-x64 --self-contained true`, exit 0.
- Sonda hosta: `Test-NetConnection alder -Port 47989` (albo `TcpClient` z limitem 2 s) na początku etapu i drugi raz ok. 10 minut później, obie z godziną zapisaną w `## E2E checks`. Gdy którakolwiek odpowie, idzie przebieg na prawdziwym hoście, a gdy obie zawiodą, przebieg `-StandIn`, z powodem w planie.
- Host odpowiada: `powershell -NoProfile -ExecutionPolicy Bypass -File tools/check-moonlight-return.ps1 -MoonlightHost alder` (16 cykli) -- expected: exit 0, dowód AC 2. Zrzut `cycle1-home.png` trzeba obejrzeć: kafelek ma linię „W tle · wyciszony”.
- Host nie odpowiada w obu sondach: `powershell -NoProfile -ExecutionPolicy Bypass -File tools/check-moonlight-return.ps1 -StandIn` -- expected: exit 0, dowód AC 3 (bramka G1-G3: 16 × vk 27 i nic więcej, każde Home `show=minimize` i `unlock=handoff`/`direct`/`attach`, żaden `alt` przy `ShowShell` ani `ActivateWindow`). Potem porównać skróty `settings.json` i `apps.json` sprzed przebiegu i po nim. W `## E2E checks` zapisać liczby wartości `show` i `unlock` (`ShowShell`, `ActivateWindow`) z okna czasowego przebiegu.
- Regresja K1 (AC 5): `powershell -NoProfile -ExecutionPolicy Bypass -File tools/check-home-s10.ps1 -InjectHome` -- expected: exit 0; `powershell -NoProfile -ExecutionPolicy Bypass -File tools/check-native-tracer.ps1` -- expected: exit 0, w logu `ShowShell` po Home nad Notatnikiem z `unlock=handoff` (albo `direct`/`attach`, wartość zapisana), zero `unlock=alt` w obu przebiegach.
- Porażka bramki: G1 przechodzi, a G2 nie → werdykt `fail` z wartościami `unlock` i wpisami `foregroundChanged` między `MinimizeWindow` a `ShowShell` (dane dla decyzji K2 Ticket lead); G1 nie przechodzi → `fail` z klawiszami stand-ina (decyzja idzie do Sofii).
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

### Dev 10.5 #3 (po E2E podejście 2, decyzja Winstona), 2026-11-24, UM760 (MEDIASTATION, F7BSI, EliteMini Series)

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

### Plan 10.5 #2 (re-drive #2, po E2E podejście 3), 2026-11-24, UM760 (MEDIASTATION, F7BSI, EliteMini Series)

Status: ready-for-dev (HALT po planowaniu, zgodnie z wywołaniem).

**Zmiana planu.** Mechanizm K1 z decyzji Winstona #2 (sesja 6be93e35, wpis 5 na `e47607d`): zadania 4-9 (sonda K1 przed zmianą produktu, `WindowShow.Minimize`, `show` i `unlock=handoff` w `WindowCommandExecutor`, testy K1, `Set-FrontWindow` tylko przy shellu nie na wierzchu i asercje G2/G3 w `check-moonlight-return.ps1`, `resolution` DW-306), wiersze macierzy K1, AC 1-3 z G1-G3, nowe AC 5 (regresja `check-home-s10.ps1 -InjectHome`, `check-native-tracer.ps1`) i AC 6 (sonda), Code Map, Design Notes z decyzjami `(auto)`, Verification. Naprawiony `<intent-contract>` (wklejony w niego blok wyniku Dev #3 przeniesiony tutaj). Kod produktu i kontrole bez zmian w tym etapie.

**Decyzje (auto), 2026-11-24.** `handoff` przy każdym `ShowShell` z shellem na wierzchu; przekazanie zużywa następna komenda okna; sonda K1 poza repozytorium, z rozstrzygnięciem (a)/(b)/(c); kontrola egzekwuje G2 i G3 w obu trybach, rezerwa „`unlock=alt` jako DW” należy do Ticket lead po E2E; trasa: plan `in-progress` przeszedł krok planu, bo wywołanie kazało zatrzymać się po planowaniu.

**Weryfikacja.** Brak poleceń w tym etapie (tylko plan); kod czytany na `ca3cfb8e68c44657da6d666bb21a039e4b91f74e`.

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

### Dev 10.5 #2 (re-drive #2, K1), 2026-11-24, UM760 (MEDIASTATION, F7BSI, EliteMini Series)

Status: built.

**Zmiana.** Mechanizm K1 (decyzja Winstona #2, 2026-11-24 (auto)): Home oddaje foreground przez `SW_MINIMIZE` okna, które jest na wierzchu, więc nie wysyła klawisza do opuszczanej aplikacji. Sonda K1 przed zmianą (wynik (a)): `iconic` 16/16, foreground ma okno zastępcze shella 16/16, stand-in dostał 16 × vk 27 i nic więcej (szczegóły w Implementation Notes). Produkt: `WindowShow.Minimize`, `show` w wpisie `windowCommand`, `unlock=handoff` w `ShowShell`, czekanie ≤ 10 × 50 ms. Kontrola: bramki G2 i G3 w obu trybach, `Set-FrontWindow` tylko przy shellu nie na wierzchu.

**Pliki.**
- `src/MediaStation.App/Platform/Window/IWindowApi.cs`, `Win32WindowApi.cs`: `WindowShow.Minimize` → `SW_MINIMIZE`.
- `src/MediaStation.App/Platform/Window/WindowCommandExecutor.cs`: wybór `SW_MINIMIZE` / `SW_SHOWMINNOACTIVE`, przekazanie, `unlock=handoff`, pole `show`.
- `tests/MediaStation.Core.Tests/WindowCommandExecutorTests.cs`: testy K1 (10 nowych, 1 teoria z przerobionego testu) i rozbudowana atrapa.
- `tools/check-moonlight-return.ps1`: `Get-HomeUnlockProblems`, `Get-ReturnUnlockProblems`, `Set-FrontWindowIfNeeded`, wiersze `show=`/`unlock=`, przypadki self-testu.
- `_bmad-output/initiative-mediastation-mvp/deferred-work.md`: `resolution` DW-306.
- plan (ten plik): zadania 4-9, Implementation Notes, dziennik przeglądu, wynik.

**Przegląd (thorough, 4 soczewki, diff K1 od `dd04e34`).** 21 ustaleń: medium 1, low 18, false 2; Intent Alignment: 6 różnic opisowych. Załatane: 2 wpisy (medium 1: brak testu „iconic, ale foreground jeszcze nie przeszedł”, low 1: komentarze po angielsku). Odroczone: 0. Odrzucone: 19 wierszy (2 `false`, 17 `low`), z powodami w `## Review Triage Log`.

**Follow-up review: `followup_review_recommended: false`.** Załatano jeden wpis `medium` i jeden `low` (high 0), więc reguła pierwszego przebiegu daje `false`. Ryzyko nazwane, nie powód do przeglądu: czy `SW_MINIMIZE` oddaje foreground shellowi na prawdziwym Home z prawdziwym klientem (stand-in to potwierdził w sondzie, ale 16 cykli przez produkt pokaże dopiero E2E: `show=minimize`, `unlock=handoff`, 16 × vk 27).

**Weryfikacja (UM760).** `dotnet build` 0 ostrzeżeń, 0 błędów; `dotnet test` 4067 z 4067 (DW-301 nie wystąpił); `dotnet build tools/sdl-app-standin/sdl-app-standin.csproj -c Release` 0/0; `check-moonlight-return.ps1 -SelfTest` exit 0 w `powershell` i `pwsh` (85 wierszy w `pwsh`); `check-checks-module.ps1` i `check-run-entries.ps1` exit 0 w obu edycjach; AC 4 exit 2 `Sunshine not reachable`; sonda K1 wynik (a). Nie uruchomiono przebiegów na żywo (host, `-StandIn`, `check-home-s10.ps1 -InjectHome`, `check-native-tracer.ps1`): to etap E2E.

**Pozostałe ryzyka.** (1) `SW_MINIMIZE` w prawdziwym kliencie Moonlight (fullscreen SDL) może inaczej oddać foreground niż stand-in; G2 to zgłosi (`unlock=alt`/`direct`/`attach` zamiast `handoff`), a decyzja K2 należy do Ticket lead po E2E. (2) Przekazanie niezużyte (minimalizacja bez `ShowShell`) może raz opóźnić następny `ShowShell` o ≤ 500 ms w trybie `web`. (3) `check-home-s10.ps1` i `check-native-tracer.ps1` mogą pokazać `unlock=handoff` w miejscach, gdzie wcześniej było `direct` (Design Notes): zmiana tylko w logu.
### Podejście 4

Podejścia 1–3 skrótowo: 1 (`e86bc8a`) fail, 31 klawiszy w stand-inie; 2 (`60948a4`) pass dzięki tolerancji Alt; 3 (`cb5e060`) fail, Alt ×15 na Home (`unlock=alt` ×32, `attach` 0). Re-drive #2 wdrożył K1 (przekazanie foreground przez `SW_MINIMIZE`, `unlock=handoff`, bramka G1–G3).

Maszyna: **UM760** (`MEDIASTATION`, płyta `F7BSI`, model `EliteMini Series`), HEAD `e72d73379d033e62af458a2379f683ee359bc5e7`, 2026-11-24, 18:01–18:15 (czas lokalny; `run.log` i logi aplikacji w UTC, godzinę wcześniej).

Sondy hosta `alder:47989` (`Test-NetConnection`, 100.125.156.59): **18:01:31 → `TcpTestSucceeded False`**; **18:11:47 → `TcpTestSucceeded False`** (10 min 16 s później). Obie zawiodły, więc ścieżka `-StandIn`. Przebieg na prawdziwym hoście (AC 2) w tym etapie się nie wydarzył: prawdziwy klient Moonlight, log klienta, RTSP, klatki i `sessions >= 1` nie były sprawdzone.

| # | Scenariusz | Polecenie | Wynik | Dowód |
|---|-----------|-----------|-------|-------|
| 1 | Publikacja z HEAD | `dotnet publish src/MediaStation.App -c Release -r win-x64 --self-contained true` (18:02) | pass (exit 0) | `...\publish\` |
| 2 | `dotnet test` | `dotnet test` (18:02–18:03) | pass (exit 0) | 4067 z 4067, 0 niepowodzeń; DW-301 nie wystąpił |
| 3 | `-SelfTest` kontroli | `check-moonlight-return.ps1 -SelfTest` w `powershell` 5.1 i `pwsh` | pass (exit 0 w obu) | „All self-test cases passed.” |
| 4 | AC 4: host nieosiągalny, bez `-StandIn` | `check-moonlight-return.ps1 -MoonlightHost mediastation-no-such-host.invalid` (18:02) | pass: exit 2 | `VERDICT could not run: Sunshine not reachable: mediastation-no-such-host.invalid:47989` |
| 5 | AC 5: regresja Home S10 | `check-home-s10.ps1 -InjectHome` (18:03:42–18:04:09) | pass (exit 0): shell-hung 4/4, shell-top 4/4 | `OK (shell-hung only; edge, moonlight, desktop not run: DW-75)`; `windowCommand` z okna przebiegu: `ShowShell unlock=handoff` ×8, zero `alt` |
| 5a | Home S10 nad `edge`, `moonlight`, `desktop` | — | not-applicable | czeka na fizyczny Home człowieka; `-InjectHome` nad obcym oknem odrzuca bramka AD-8 (DW-75); odbiór na UM760 |
| 6 | AC 5: Home nad `native` | `check-native-tracer.ps1` (18:04:21–18:04:39) | pass (exit 0): N1–N4 | `native-tracer-evidence-20261124-170421`; `MinimizeWindow show=minimize` ×2, `ShowShell unlock=handoff` ×2, `ActivateWindow unlock=direct` ×2, zero `alt` |
| 7 | AC 3 / bramka G1–G3: 16 cykli Home/OK/Back ze stand-inem | `check-moonlight-return.ps1 -StandIn` (18:12:22–18:14:40) | **pass** (exit 0, `OK: 16/16 cycles`) | `%LOCALAPPDATA%\MediaStation\logs\moonlight-return-20261124-171222\` (`run.log`, `standin\standin-events.jsonl`) |
| 7a | **G1**: klawisze w stand-inie | analiza `standin-events.jsonl` | pass | `key`: 16 × vk 27 i nic więcej (zero vk 18); `start` 1 (`stream mediastation-standin.invalid Desktop --display-mode borderless --mute-on-focus-loss`), `close` 1; w każdym cyklu Home `standInKeys+0`, w każdym Back `standInKeys+1` |
| 7b | **G2**: Home | wpisy `windowCommand` z okna przebiegu | pass | `MinimizeWindow show=minimize` ×16; `ShowShell unlock=handoff` ×17 (16 Home + 1 przy starcie lub zamknięciu); `direct`/`attach`/`alt` = 0; w wierszach cykli `show=minimize unlock=handoff` 16/16 |
| 7c | **G3**: powrót | j.w. | pass | `ActivateWindow unlock=direct` ×17, zero `alt`; kontrola: `shell already on top, no Set-FrontWindow` w 16 cyklach, więc Alt kontroli nie poprzedza OK |
| 7d | Home: `audioRuleApplied muted:true`, `IsIconic`, shell na wierzchu; powrót: `muted:false`, to samo `hwnd` 0xE60174 na wierzchu; Back: `backPolicyApplied key vk 27` + `keyInjection`, to samo `hwnd`, bez zmiany stanu | j.w. | pass 16/16 | `cycle N: Home -> logged=True IsIconic=True ... shellOnTop=True`, `OK -> ... foreground=0xE60174 (stream 0xE60174)`, `Back -> logged=True IsIconic=False foreground=0xE60174 standInKeys+1` |
| 7e | Log: `appLaunch`=1, `appWindowAttached`=1, `processExited`=0, `warn`/`error`=0; drugi kafelek bez zmian | j.w. | pass | `log: appWindowAttached=1 processExited=0 warnOrError=0 entries=348` |
| 8 | Zrzut `cycle1-home.png` | obejrzany | pass | `...\moonlight-return-20261124-171222\cycle1-home.png`: kafelek „Return” z plakietką „Wyciszony” i podpisem „W tle · wyciszony”, „Other host” bez stanu |
| 9 | Pliki po przebiegu | stan przed i po | pass | `settings.json` i `apps.json` nie istniały przed ani po; brak `*.restore-bak`; brak procesów `MediaStation`, `sdl-app-standin`, `Moonlight`, `notepad` |

**Wartości `show` i `unlock`, które wystąpiły** (wpisy `windowCommand` z okien czasowych przebiegów): stand-in: `MinimizeWindow show=minimize` ×16, `ShowShell unlock=handoff` ×17, `ActivateWindow unlock=direct` ×17, `alt` ×0, `attach` ×0; Home S10: `ShowShell unlock=handoff` ×8; native-tracer: `MinimizeWindow show=minimize` ×2, `ShowShell handoff` ×2, `ActivateWindow direct` ×2. Gałąź, która w tym etapie wystąpiła na żywo: `handoff` przy `show=minimize`. Nie wystąpiły: rezerwa łańcucha (`attach`, `alt`) i `minimizeNoActivate`.

**Gałęzie bez przebiegu na żywo (n/a):** prawdziwy host i klient Moonlight (AC 2; host nie odpowiadał w obu sondach, 18:01:31 i 18:11:47), więc zachowanie `SW_MINIMIZE` na prawdziwym oknie SDL klienta nie było sprawdzone, tylko na stand-inie; kilka monitorów i TV (jeden monitor 3840×2160, `info: several monitors not applicable: 1 monitor; TV is in the UM760 acceptance`, DW-40 best-effort); słyszalny dźwięk gry i sesje audio (stand-in bez audio; dowodem `audioRuleApplied`); klawisz w prawdziwym kliencie (klient nie loguje klawiszy); Home z pada (`GamepadPolicyTests`); Home S10 nad obcymi oknami (5a).

E2E verdict: pass
