---
title: 'Audio przez kafelki: po przełączeniu Netflix ↔ Moonlight słychać tylko pierwszy plan'
type: 'feature'
ticket: '11'
created: '2026-11-25'
status: 'built'
baseline_revision: 'e19989f25b67ab8cdcdd4d04f706bfd20bcef580'
route: 'full'
route_source: 'pinned'
risk: 'medium'
review: 'thorough'
review_source: 'pinned'
lenses_ran: [blind-hunter, edge-case-hunter, verification-gap, intent-alignment]
review_loop_iteration: 0
followup_review_recommended: true
context: []
warnings: [oversized]
deferred: []
---

Maszyna planu: **UM760** (`MEDIASTATION`, płyta `F7BSI`, model `EliteMini Series`), sprawdzone poleceniem z AGENTS.md 2026-11-25; kod czytany na `e19989f25b67ab8cdcdd4d04f706bfd20bcef580`. Stan maszyny przy planowaniu (informacja, nie dowód): `GetDefaultAudioEndpoint(eRender, eMultimedia)` = `S_OK` (domyślne urządzenie odtwarzania jest, w 10.3 go nie było), `alder:47989` odpowiadał o 03:03:19 (TCP, 2 s).

<intent-contract>

## Intent

**Problem:** Reguła audio AD-5 (słychać tylko pierwszy plan, nowe sesje w tle wyciszone w ok. 1 s) jest sprawdzona tylko na dev harness epic-windows-audio (program poza repo) i wpisami `audioRuleApplied` w kontrolach Moonlighta. Żadna kontrola nie przełącza Netflixa i Moonlighta kafelkami w jednym przebiegu i żadna nie czyta miksera Windows (czytnik jest tylko w `spike/win/AudioMute.cs`).

**Approach:** Nowa kontrola `tools/check-audio-tiles.ps1` w jednym przebiegu MediaStation przełącza kafelki Netflix i Moonlight przez Home (co najmniej 8 przełączeń) i po każdym porównuje log AudioRoutera z odczytem miksera z nowego narzędzia `tools/audio-probe` (sesje z drzewem, ton, ton pod wskazanym rodzicem). Nowa sesja w tle to proces tonu uruchomiony z rodzicem = `rootPid` aplikacji w tle. Gdy prawdziwej strony nie ma (host strumienia nieosiągalny, brak grającej sesji Netflixa), zastępuje ją stand-in z tonem, a werdykt to „nie dotyczy” z powodem. Kod produktu zmienia się tylko wtedy, gdy E2E znajdzie wadę.

## Boundaries & Constraints

**Always:**
- Netflix tylko tak, jak robią to istniejące kontrole: kopia `profiles\netflix` robocopy do `profiles\netflix-audio-check` (`Copy-Profile`), własny kafelek `netflix-audio-check` (service `netflix`, `edge`, `cdpPort` 9230), bramka profilu przez `Wait-Browse`, odcinek z pierwszego `progress-card` przez `Open-Address -Path "/watch/<jbv>"` (nie `play-button`), pozycja przywrócona na końcu. Bez nowych akcji konta, zmian profilu, nowych tytułów i wyszukiwania. Prawdziwy kafelek `netflix` (`cdpPort` 9224) i prawdziwy `profiles\netflix` (poza odczytem do kopii) są nietknięte. Tytuł, `jbv` i nazwa profilu nie trafiają na konsolę ani do dowodów.
- Wznowienie Netflixa po powrocie robi produkt: OK pilota na zapauzowanym `/watch` (`action ok` → `video.play()`), nie CDP. Ścieżka pauzy (`SendPagePause` → `pauseResolved` → `MuteProcessTree` → `MinimizeWindow`) biegnie, jak ją daje produkt.
- Asercja miksera dotyczy każdej sesji nie-`Expired`, której proces należy do drzewa `rootPid` aplikacji (najbliższy korzeń w łańcuchu rodziców, jak w AD-5). „Wyciszona” = flaga mute albo wszystkie kanały 0 (fallback `IChannelAudioVolume`, build 26300). Sesje spoza drzew z regułą (shell, system, obce) nie są oceniane.
- Kafelek na pierwszym planie: każda jego sesja niewyciszona. Każda aplikacja w tle: każda sesja wyciszona. Na Home żadne drzewo z regułą nie ma niewyciszonej sesji. Ostatnie `audioRuleApplied.muted` drzewa równa się stanowi jego sesji w mikserze.
- Kolejność sprzątania: najpierw MediaStation zamykane przez `CloseMainWindow` (zamknięcie odcisza każde drzewo z regułą, AD-5), odczyt miksera, potem klienci i Edge kopii. Windows pamięta wyciszenie aplikacji, więc prawdziwy `Moonlight.exe` nie może zostać zabity wyciszony.
- Kontrola przywraca w `finally` `apps.json` zawsze i `settings.json`, gdy go zmieniła (stand-in Moonlighta), bajt w bajt; plik, którego nie było, nie zostaje. Zamyka tylko procesy, które sama uruchomiła albo których `pid` dał `appLaunch`, bez `taskkill` cudzych procesów.
- Asercja, której maszyna nie może dać, kończy się wierszem `info: <co> not applicable: <powód>`, a nie porażką ani ciszą.
- Kod, komentarze, wyjście skryptów i narzędzi po angielsku. Wszystkie wpisy `hitl = false`.

**Never:**
- Nie zmieniać `src/`, `web/` ani kontraktów Core, chyba że `## E2E checks` wskaże wadę produktu; wtedy poprawka z testem regresji wraca do dev.
- Nie zmieniać `tools/check-netflix-dpad/`, `check-netflix-playback.ps1`, `check-netflix-pause.ps1`, `check-moonlight-return.ps1`, `check-moonlight-host.ps1` ani `MediaStation.Checks.psm1` (helpery dot-source albo kopia funkcji skryptu z komentarzem źródła; nazw modułu nie definiować w skrypcie).
- Nie robić rzeczy innych wpisów: Zamknij przez `quit` (6, 13; DW-309), adopcja (7), słyszalność na UM760 (odbiór, Done when 4). Kontrola nie używa „Zamknij”.
- `tools/audio-probe` i stand-in nie trafiają do `MediaStation.slnx` ani do `dotnet build`/`dotnet test` repozytorium.

## I/O & Edge-Case Matrix

| Scenario | Input / State | Expected Output / Behavior | Error Handling |
|----------|--------------|---------------------------|----------------|
| Przełączenie na aplikację | OK na kafelku X, Y w tle albo bez Y | nowe `audioRuleApplied {rootPid X, muted:false}`, Y `muted:true`; w mikserze sesje X niewyciszone, sesje Y wyciszone, w ≤ 3 s po wpisie | porażka z listą `pid`/stanów |
| Home | Home nad X | nowe `audioRuleApplied {X, muted:true}` (przy Netflixie po `pauseResolved`); wszystkie sesje obu drzew wyciszone | j.w. |
| Nowa sesja w tle | `audio-probe spawn-tone --parent <rootPid Y>` po każdym przełączeniu, Y w tle | sesja procesu tonu pojawia się w ≤ 3 s i jest wyciszona w ≤ 2 s od pojawienia się; w logu `audioSessionMuted {rootPid Y, pid}` | brak sesji w 3 s albo brak wyciszenia w 2 s: porażka z czasem |
| Nowa sesja na pierwszym planie | j.w. pod `rootPid` X na pierwszym planie | sesja niewyciszona w ≤ 2 s od pojawienia się, bez `audioSessionMuted` dla tego `pid` | porażka |
| Start procesu tonu odmówiony | `OpenProcess`/`CreateProcess` z `PROC_THREAD_ATTRIBUTE_PARENT_PROCESS` zwraca błąd | porażka `new session: could not start a tone under <rootPid>: <win32 error>` | exit 1 |
| Host strumienia nieosiągalny | `Test-TcpPort <host> 47989` zawodzi albo `-MoonlightStandIn` | stand-in `sdl-app-standin` z tonem (`SDL_APP_STANDIN_TONE`), `info: real Moonlight not applicable: <powód>` | werdykt n/a, exit 2 po zielonych asercjach |
| Brak grającej sesji Netflixa | brak `profiles\netflix`, ekran logowania, ekran `limit`, brak `progress-card`, wideo nie gra w 30 s, albo `-NetflixStandIn` | ten przebieg kończy się (pozycja przywrócona, sprzątanie), drugi przebieg z kafelkiem `audio-tone-check` (ton z `tools/fixtures/harness-audio.html`), `info: real Netflix not applicable: <powód>` | j.w. |
| Netflix nie wznawia się po OK | `/watch` zapauzowany, OK pilota, 10 s bez postępu | porażka (ścieżka produktu), chyba że strona pokazuje `limit`/logowanie (wtedy n/a jak wyżej) | exit 1 |
| Brak urządzenia audio | `audio-probe sessions` daje `defaultRenderDevice:false` | `VERDICT could not run: no default audio render device` przed startem MediaStation | exit 2 |
| Zamknięcie MediaStation | `CloseMainWindow` na końcu | w ≤ 3 s każda sesja obu drzew niewyciszona | porażka |
| Blokada, MediaStation albo Moonlight już działa | `Wait-ForegroundLock` daje powód, procesy działają | `VERDICT could not run: <powód>` | exit 2 |

</intent-contract>

## Code Map

- `tools/check-moonlight-return.ps1` (948 linii) -- wzór całej kontroli Moonlighta: `param` (`:67-78`), `$allowedWarnings` (`:87`), funkcje czyste werdyktu (`:91-308`: `Get-LastRule` `:99`, `Get-UnexpectedLogProblems` `:223`, `Get-FileState` `:297`, `Get-RestoreProblems` `:304`), `-SelfTest` z `Expect` i `E` (`:310-453`), `Test-TcpPort` (`:620`), kopie `.restore-bak` `apps.json`/`settings.json` (`:645-687`), wpis `moonlight` w `apps.json` (`:713-716`), `settings.json` `moonlightExe` dla stand-ina (`:734-744`), budowa stand-ina (`:698-742`), start i `managedShell` (`:748-756`), SendInput OK `0x0D`/Home `0x24` extended (`:491-516`), `Set-FrontWindowIfNeeded` (`:533`, bez Alt, gdy shell na wierzchu), `Get-Mark`/`Get-Since` (`:555-565`), `appWindowAttached` → `hwnd`/`rootPid` (`:764-775`), sprzątanie WM_CLOSE + `Stop-Process` pid z `appLaunch` (`:878-905`). Kopiować funkcje (komentarz źródła), pliku nie zmieniać.
- `tools/check-netflix-dpad/helpers.ps1` i `page-expressions.ps1` -- dot-source jak `tools/check-osk-netflix.ps1:319-324` (czytają zmienne wywołującego: `$native`, `$CdpPort`, `$profileDir`, `$sourceProfile`, `$ExcludedProfileDirs`, `$CardsSeconds`, `$GateClicks`, `$TileSelector`, `$inputConfig`, `Stop-NotApplicable`, `Problem`; listę wziąć z `check-osk-netflix.ps1` przed `:319`). Do użycia: `Copy-Profile` (`:44`), `Remove-TestProfile` (`:36`), `Get-ProfileProcesses` (`:32`), `Start-Run` (`:52`), `Wait-Browse` (`:193`), `Stop-IfBlocked` (`:223`, ekran `limit` i logowania → `Stop-NotApplicable`), `Open-Address` (`:472`), `Wait-PageScreen` (`:487`), `Get-WatchProbe` (`:557`, `readyState`, `paused`), `Test-TimeGrows` (`:564`), `Get-KeyCode` (`:530`), `Invoke-PageEvaluate` (`:109`), `$PlayerSeekTemplate` (`page-expressions.ps1:481`). `Stop-NotApplicable` w tej kontroli rzuca wyjątek, który przełącza na stand-in, a nie kończy skryptu.
- `tools/check-netflix-dpad/steps-14-watch-keys.ps1:262-285` -- wzór dojścia do grającego `/watch`: `progress-card` → `jbv` → `Open-Address`, `Wait-PageScreen 'watch'`, czekanie `readyState ≥ 3 && !paused` 30 s. `Restore-WatchPosition` (`:125`) i `tools/check-netflix-playback.ps1:514` (`Restore-Position`: pauza, seek do pozycji startowej, tolerancja 5 s, porażka „position on the account needs checking”) -- wzór przywrócenia pozycji; skopiować z komentarzem źródła (oba skrypty mają kod na górnym poziomie, więc nie dot-source).
- `tools/check-browserhost-action.ps1:61,103,330-345` -- wzór kopii instalacji (`publish` → `%TEMP%`) z dołożonym sterownikiem próbnym `page\drivers\<service>\manifest.json` i kafelka web; `tools/samples/page/drivers/browserhost-sample/manifest.json` -- wzór manifestu (`startUrl` musi być bezwzględnym `https`, `src/MediaStation.Core/Config/DriverManifest.cs:101`).
- `tools/fixtures/harness-audio.html` (65 linii) -- ton 440 Hz WebAudio, gain 0.05, start po 1,5 s także w ukrytym oknie, restart `AudioContext` co 2 s. Kontrola wyciąga jego `<script>` i wykonuje go przez CDP (`Runtime.evaluate`) na stronie stand-ina.
- `tools/sdl-app-standin/Program.cs` (303 linie) -- tryb `stream` (okno `SDL_app`), `quit`, tryby ze zmiennej `SDL_APP_STANDIN_MODE` (`:31`), dziennik `standin-events.jsonl`. Dochodzi zmienna `SDL_APP_STANDIN_TONE`. MoonlightHost przekazuje dziecku środowisko bez `MEDIASTATION_*`, więc `SDL_APP_STANDIN_*` dochodzi (tak działa `SDL_APP_STANDIN_MODE` w `check-moonlight-host.ps1`).
- `spike/win/AudioMute.cs` (216 linii, C# 5) -- wzór czytnika: interfejsy COM `IMMDeviceEnumerator`, `IAudioSessionManager2`, `IAudioSessionEnumerator`, `IAudioSessionControl2.GetProcessId`, `ISimpleAudioVolume.GetMute`, `IChannelAudioVolume` (`Muted = max level == 0`, `:181-194`), wątek MTA (`:103-121`). Przenieść do `tools/audio-probe`, bez kodu `SetMute`.
- `tools/hook-probe/hook-probe.csproj`, `tools/sdl-app-standin/sdl-app-standin.csproj` -- wzór samodzielnego projektu `net10.0-windows` poza `slnx`, `TreatWarningsAsErrors`.
- AudioRouter (tylko do czytania): wpisy `audioRuleApplied {rootPid, muted, sessions}` (`src/MediaStation.App/Platform/Audio/AudioRouterEngine.cs:108`, tylko przy komendzie), `audioSessionMuted {rootPid, pid}` (`:376`, nowa sesja w wyciszonym drzewie), `audioChannelFallback` (`:345`), `audioSessionOverridden` (`:366`); skan co 1 s i przy `OnSessionCreated`, ponowienie 400 ms × 5 dla `pid` spoza migawki (`AudioSweepSchedule.cs:14-20`); drzewo = najbliższy korzeń w łańcuchu `ppid` do 64 poziomów (`ProcessTreeMatcher.cs:33-86`). `rootPid` Netflixa = proces `msedge.exe` bez `--type=` (`appWindowAttached`), sesja żyje w potomku `--type=utility`; `rootPid` Moonlighta = proces klienta.
- `src/MediaStation.Core/Orchestrator/Orchestrator.Leave.cs:22-50`, `Orchestrator.Home.cs:224-231` -- web: `SendPagePause` + termin, `mute`/`minimize` po wyniku; moonlight: `Mute` → `Minimize` → `ShowShell` od razu. Fokus shella: start → pierwszy kafelek Video (`web/shell/src/focus.ts:70-85`), po Home zostaje na kafelku, z którego wyszło (brak `focusRequest`), więc strzałka w prawo/lewo zmienia kafelek.
- `tools/check-checks-module.ps1:279-285` (`$foregroundChecks`), `:392` (`$psModulePathScripts`), `:410` (`$preconditionScripts`) -- dopisać nową kontrolę; `Wait-ForegroundLock` w formie `$r = Wait-ForegroundLock; if ($r) { exit 2 }` (`:163-226`). Nazwy modułu (`Note`, `Wait-For`, `Send-Key`, `Get-RunEntries`, ...) tylko z modułu.
- `%LOCALAPPDATA%\MediaStation\config\apps.json` (prawdziwy: `netflix` 9224, `chrome-test` 9223, `moonlight-pc` host `alder` app `Desktop`), `cdpPort` w zakresie 9220-9239 i unikalny (`ConfigValidation.cs:40-41,281-300`); zajęte przez kontrole 9235-9239 i 9224, więc 9230 i 9231 są wolne. `settings.json` nie ma `moonlightExe` ani `pauseConfirmMs` (domyślne 500 ms).
- `_bmad-output/initiative-mediastation-mvp/deferred-work.md` -- ostatni wpis DW-315 (`:3271`), wolne od DW-316. Otwarte wpisy audio z właścicielem tej epiki: DW-193, DW-194, DW-195, DW-215 (poza zakresem; E2E zapisuje, jeśli `audioSessionFailed`/`audioSweepFailed` wystąpi).

## Tasks & Acceptance

**Execution:**
- [ ] `tools/audio-probe/audio-probe.csproj`, `Program.cs` (nowe) -- konsolowy `Exe` `net10.0-windows`, `TreatWarningsAsErrors`, poza `slnx`. Polecenia, wynik JSON na stdout, kod 0/1:
  - `sessions [--roots <pid,pid,...>]` -- `{ "defaultRenderDevice": bool, "sessions": [ { pid, root, state, muteFlag, channels: [..], muted, method } ] }` z każdego aktywnego urządzenia odtwarzania; `root` = najbliższy z podanych korzeni w łańcuchu rodziców (migawka Toolhelp32, do 64 poziomów) albo `null`; `muted` = `muteFlag` albo wszystkie kanały 0; `method` `simple`/`channel`. Odczyt na wątku MTA, bez zapisu stanu sesji.
  - `tone [--seconds N]` -- sinus 440 Hz (jak `harness-audio.html`), 16-bit PCM w pamięci, w pętli przez `waveOut` albo `PlaySound(SND_MEMORY|SND_ASYNC|SND_LOOP)`, bez okna; koniec po N s (domyślnie 10) albo przy zabiciu.
  - `spawn-tone --parent <pid> [--seconds N]` -- `CreateProcessW` samego siebie z `tone` i `PROC_THREAD_ATTRIBUTE_PARENT_PROCESS` = proces `<pid>` (`CREATE_NO_WINDOW`), wynik `{ "pid": <dziecko> }`; błąd `OpenProcess`/`CreateProcess` daje `{ "error": "<win32 code and message>" }` i kod 1.
- [ ] `tools/sdl-app-standin/Program.cs` -- w trybie `stream`, gdy `SDL_APP_STANDIN_TONE` wskazuje istniejący `audio-probe.exe`, start `audio-probe tone --seconds 3600` jako dziecka (zwykły rodzic = stand-in) w obiekcie zadania z `JOB_OBJECT_LIMIT_KILL_ON_JOB_CLOSE`; zdarzenie `tone {pid}` w `standin-events.jsonl`; przy `WM_CLOSE` dziecko kończy się z zadaniem. Bez zmiennej zachowanie bez zmian (10.5, 10.7 korzystają z niego dalej).
- [ ] `tools/samples/page/drivers/audio-tone-sample/manifest.json` (nowy) -- jak `browserhost-sample`, `service` `audio-tone-sample`, `startUrl` `https://example.com/`, `matches` `https://example.com/*`.
- [ ] `tools/check-audio-tiles.ps1` (nowy) -- kontrola:
  - `param`: `-Cycles` (domyślnie 3, 2-20; cykl = Home nad Netflixem, OK na kafelku Moonlighta, Home nad Moonlightem, OK na kafelku Netflixa, więc 4 przełączenia na cykl, plus 2 starty), `-MoonlightHost` (domyślnie z pierwszego wpisu `moonlight` prawdziwego `apps.json`), `-MoonlightApp`, `-SunshinePort 47989`, `-MoonlightStandIn`, `-NetflixStandIn`, `-MediaStation` (publish Release), `-LogsDir`, `-ShotsDir`, `-LockWaitMinutes 240`, `-SelfTest`; `$ExcludedSteps = @()` (znany czerwony krok z nazwą i DW, reguła AGENTS.md; dziś pusta).
  - Warunki wstępne (exit 2 z `VERDICT could not run: <powód>`): `Wait-ForegroundLock`, MediaStation albo Moonlight już działa, brak publish, budowa `audio-probe` i stand-ina do `<ShotsDir>` nieudana, `defaultRenderDevice:false`.
  - Strona Moonlighta: prawdziwy klient, gdy `Test-TcpPort` hosta odpowiada i nie ma `-MoonlightStandIn` (klient z `Get-MoonlightClientPath`); inaczej stand-in z `SDL_APP_STANDIN_TONE` i czasowym `moonlightExe` w `settings.json`. Strona Netflixa: kafelek `netflix-audio-check` z przygotowaniem z Always; każdy powód z macierzy kończy ten przebieg (pozycja przywrócona, sprzątanie z Always) i zaczyna przebieg z kafelkiem `audio-tone-check` (service `audio-tone-sample`, `edge`, `cdpPort` 9231, własny pusty profil, ton z `harness-audio.html` przez CDP po `appWindowAttached`), w kopii instalacji z dołożonym sterownikiem próbnym.
  - `apps.json` kontroli: dwa kafelki w kategorii `video`, web pierwszy, `moonlight-audio-check` drugi. Start: OK na pierwszym kafelku (fokus startowy), przygotowanie Netflixa albo tonu, potem cykle; zmiana kafelka strzałką w prawo/lewo przy shellu na wierzchu (`Send-ShellTileKey`), a każdy `appLaunch`/`appStateChanged` innej aplikacji niż oczekiwana to porażka. Po powrocie na Netflixa OK pilota i czekanie na grające wideo (≤ 10 s, `Test-TimeGrows`).
  - Po każdym przełączeniu (starty też) asercje z macierzy: nowe wpisy `audioRuleApplied` od znacznika, odczyt `audio-probe sessions --roots <netflixRoot>,<moonlightRoot>` co 200 ms do zgodności albo terminu 3 s, zgodność z ostatnim `audioRuleApplied` każdego drzewa, potem nowa sesja w tle (każda aplikacja w tle) i na pierwszym planie (jeśli jest aplikacja) przez `spawn-tone`, czasy pojawienia się i wyciszenia, sprawdzenie `audioSessionMuted` w logu, zabicie procesów tonu po `pid`. Wiersz na przełączenie: `switch N <from>-><to>: rule=ok mixer fg=<k unmuted>/<k> bg=<k muted>/<k> newBg=<ms> newFg=<ms>`.
  - Koniec przebiegu: liczba przełączeń ≥ 8 (inaczej porażka); każda prawdziwa strona miała ≥ 1 własną sesję (nie procesu tonu) w co najmniej jednym przełączeniu, inaczej `info: <strona> own audio sessions not applicable: <powód>` (np. log klienta `Failed to open audio device`); `Get-UnexpectedLogProblems` z dozwolonymi `appIconMissing` i ostrzeżeniami dozwolonymi w `check-netflix-playback.ps1` dla kafelka Netflixa; pozycja Netflixa przywrócona; `CloseMainWindow`, odczyt miksera po zamknięciu (wiersz macierzy), sprzątanie.
  - Werdykt: `VERDICT PASS` exit 0 (obie strony prawdziwe, zero problemów); `VERDICT FAIL (n problems)` exit 1 (każdy problem, także w przebiegu przerwanym na stand-in); `VERDICT not applicable: <powody>; stand-in assertions passed` exit 2 (strona na stand-inie, zero problemów); `VERDICT could not run: <powód>` exit 2. Liczby (przełączenia, sesje, czasy nowych sesji: min/max) w `<ShotsDir>\audio-tiles.jsonl`.
  - `-SelfTest` (bez aplikacji, exit 0/1): funkcje czyste werdyktu przełączenia (reguła, mikser, zgodność, nowa sesja w tle i na pierwszym planie, liczba przełączeń, odczyt po zamknięciu, powód n/a strony, `Get-UnexpectedLogProblems`) na spreparowanych wpisach i odczytach, z przypadkiem pass i fail dla każdej, w tym: sesja `Expired` pominięta, wyciszenie tylko kanałami, sesja spoza drzew pominięta, wyciszenie nowej sesji po 2,5 s (fail), brak `audioSessionMuted` (fail), sesja tła niewyciszona na Home (fail), 7 przełączeń (fail).
  - `.DESCRIPTION`: kroki, tryby stand-in, gałęzie n/a, kody wyjścia, zasada konta Netflix.
- [ ] `tools/check-checks-module.ps1` -- `check-audio-tiles.ps1` na listach `$foregroundChecks`, `$preconditionScripts` i (gdy woła `Set-ChecksPSModulePath`) `$psModulePathScripts`.

**Acceptance Criteria:**
- Given gałąź na UM760, when `dotnet build tools/audio-probe/audio-probe.csproj -c Release` i `dotnet build tools/sdl-app-standin/sdl-app-standin.csproj -c Release`, then oba 0 ostrzeżeń i 0 błędów.
- Given zbudowany `audio-probe.exe` i działające urządzenie odtwarzania, when `audio-probe spawn-tone --parent <pid powłoki PowerShell> --seconds 5`, potem `audio-probe sessions --roots <ten pid>`, then wynik ma `defaultRenderDevice:true` i sesję procesu tonu z `root` = ten pid i `muted:false`, a `Get-CimInstance Win32_Process` pokazuje `ParentProcessId` dziecka = ten pid.
- Given UM760, `profiles\netflix` z grającą sesją i host strumienia odpowiada, when `tools/check-audio-tiles.ps1` (domyślnie 3 cykle), then exit 0 i `VERDICT PASS`: ≥ 8 przełączeń, po każdym dokładnie drzewo pierwszego planu ma niewyciszone sesje (na Home żadne), `audioRuleApplied` zgadza się z mikserem, każda nowa sesja w tle wyciszona w ≤ 2 s z `audioSessionMuted` w logu, każda nowa sesja na pierwszym planie niewyciszona, a po zamknięciu MediaStation żadna sesja obu drzew nie jest wyciszona; pozycja Netflixa przywrócona w 5 s, `apps.json` bajt w bajt jak przed przebiegiem.
- Given host strumienia nieosiągalny albo brak grającej sesji Netflixa (albo `-MoonlightStandIn -NetflixStandIn`), when ta sama kontrola, then exit 2 z `VERDICT not applicable: <powód>; stand-in assertions passed` i tymi samymi asercjami na stand-inie z tonem; `settings.json` i `apps.json` bajt w bajt jak przed przebiegiem. Wada reguły na stand-inie daje exit 1.
- Given brak domyślnego urządzenia odtwarzania albo zajęta blokada, when kontrola startuje, then exit 2 z `VERDICT could not run: <powód>`, bez startu MediaStation.

## Implementation Notes

Dev 10.11, 2026-11-25, UM760 (MEDIASTATION, F7BSI, EliteMini Series). Bez przebiegu na żywo: etap E2E robi go sam (polecenie briefu).

**Pliki.**
- [tools/audio-probe/audio-probe.csproj](../../../../../tools/audio-probe/audio-probe.csproj), [Program.cs](../../../../../tools/audio-probe/Program.cs) (nowe): `sessions [--roots]`, `tone [--seconds]`, `spawn-tone --parent`. Odczyt przez COM na wątku MTA, `muted` = flaga albo wszystkie kanały 0 (kanały czytane zawsze, flaga tylko gdy sesja odpowiada na `ISimpleAudioVolume`; sesja bez kanałów nie jest wyciszona). Ton przez `PlaySound(SND_MEMORY|SND_ASYNC|SND_LOOP)`.
- [tools/sdl-app-standin/Program.cs](../../../../../tools/sdl-app-standin/Program.cs): `SDL_APP_STANDIN_TONE` w trybie `stream` startuje `audio-probe tone --seconds 3600` jako dziecko w obiekcie zadania `KILL_ON_JOB_CLOSE`, zdarzenie `tone {pid}` (albo `toneFailed {reason}`). Bez zmiennej bez zmian.
- [tools/samples/page/drivers/audio-tone-sample/manifest.json](../../../../../tools/samples/page/drivers/audio-tone-sample/manifest.json) (nowy).
- [tools/check-audio-tiles.ps1](../../../../../tools/check-audio-tiles.ps1) (nowy), [tools/check-checks-module.ps1](../../../../../tools/check-checks-module.ps1) (kontrola na trzech listach).

**Decyzje przy implementacji (auto), 2026-11-25.**
- (Uchylone w niezależnym przeglądzie 2026-11-25, patrz `

### Attempt 3

Maszyna: **UM760** (`MEDIASTATION`, płyta `F7BSI`, model `EliteMini Series`). HEAD `0ac87f8a1c809bc5080eca6a97fee2e5f2583049` (po niezależnym przeglądzie). Czas 2026-11-25 04:33-04:40 (czas lokalny; dziennik kontroli w UTC, 03:33-03:37).

| Scenariusz | Polecenie | Wynik | Dowód |
|---|---|---|---|
| publish | `dotnet publish src/MediaStation.App -c Release -r win-x64 --self-contained true` | pass | exit 0 |
| Sonda hosta | TcpClient `alder:47989`, 2 s, 04:33:05 | odpowiada | druga sonda (~10 min później) pominięta: przebieg 1 poszedł z prawdziwym klientem |
| Przebieg 1 (prawdziwy Netflix na kopii profilu, 9230, + prawdziwy Moonlight) | `check-audio-tiles.ps1` | **pass**, exit 0, `VERDICT PASS` | `%LOCALAPPDATA%\MediaStation\logs\audio-tiles-20261125-033320\` (`run.log`, `audio-tiles.jsonl`); 13 przełączeń, wszystkie `rule=ok`, `fg=k/k` niewyciszone, tło `bg=k/k` wyciszone; po zamknięciu MediaStation 2 sesje, 0 wyciszonych; pozycja Netflixa przywrócona (-0,29 s, w 5 s); bez wierszy `info: ... not applicable`; `apps.json` AB69FD619521 i `settings.json` AA2BF71F1FB1 przed i po |
| Nowe sesje (rekordy `newSession` z przeglądu) | z przebiegu 1 | pass | 26 tonów pod drzewami tła i pierwszego planu; każdy ton tła `expectMuted:true`, `logged:true` (jest `audioSessionMuted {rootPid, pid}` produktu), `firstSeenMuted:true` przy pierwszym odczycie po ok. 240-300 ms od startu procesu (`appearMs`=`settledMs`); każdy ton pierwszego planu `expectMuted:false`, `logged:false`. Kontrola podaje newBg min 0 max 1 ms, newFg min 0 max 1 ms od pojawienia się w mikserze (wymagane ≤ 2 s). Wyciszenie produktu jest dowiedzione wpisem logu, nie pamięcią Windows (każdy ton ma własny exe) |
| Przebieg 2 (stand-iny) | `check-audio-tiles.ps1 -NetflixStandIn -MoonlightStandIn` | pass, exit 2, `VERDICT not applicable: stand-ins requested; stand-in assertions passed` | `...\audio-tiles-20261125-033541\`; 13 przełączeń, newBg/newFg min 0 max 0, po zamknięciu 2 sesje 0 wyciszonych; skróty plików jak wyżej |
| AC 5 | `check-audio-tiles.ps1` przy działającym MediaStation | pass | exit 2 `VERDICT could not run: MediaStation or Moonlight is already running; close it and retry.`, bez nowego procesu MediaStation (1 przed, 1 po; proces testowy zabity po teście) |
| `dotnet test` | wszystkie | pass | exit 0 (podsumowanie liczb nie przechwycone; dev i przegląd: 4197 testów, 0 niepowodzeń, 1 pominięty) |
| `check-checks-module`, `check-run-entries` | Windows PowerShell 5.1 i pwsh | pass | 4 x exit 0 |
| `check-audio-tiles.ps1 -SelfTest` | 5.1 i pwsh | pass | 2 x exit 0 |

Po przebiegach: brak procesów MediaStation, Moonlight, tonów i audio-probe; `apps.json` i `settings.json` bez zmian.

Gałęzie bez przebiegu na żywo (jawnie): słyszalność przy prawdziwych aplikacjach (odbiór na UM760, Done when 4); prawdziwa nowa sesja po zmianie odcinka Netflixa (zastąpiona procesem tonu, Design Notes); brak urządzenia audio (urządzenie jest); gałąź stand-inu z powodu n/a (host odpowiadał, Netflix grał) nie wystąpiła w przebiegu 1; drugie sondowanie hosta pominięte, bo pierwsze odpowiedziało; zamknięcie prawdziwego klienta przez „Zamknij” (DW-309) nieużywane.

E2E verdict: pass
## Independent review`: każdy ton ma teraz własny exe, a `audioSessionMuted` jest wymagane zawsze.) `audioSessionMuted` dla nowej sesji w tle jest wymagane, chyba że sesja po raz pierwszy była widziana już wyciszona (pamięć wyciszenia Windows albo wyciszenie przed pierwszym odczytem); produkt loguje je tylko, gdy sam zmienia stan (`AudioRouterEngine.cs:372`), więc samo wymaganie dałoby fałszywą porażkę.
- Przebieg 1 przerwany powodem n/a Netflixa zostawia swoje problemy, a przebieg z kafelkiem `audio-tone-check` liczy przełączenia od zera (≥ 8 w tym przebiegu).
- Wznowienie po powrocie (OK na wstrzymanym `/watch`) jest po ocenie przełączenia, nie w nim; brak postępu w 10 s to problem (chyba że strona pokazuje `limit`/logowanie).
- Tylko `Wait-GateOrBrowse`, `Wait-Browse`, `Wait-PageScreen`, `Stop-IfBlocked`, `Invoke-ProbeCommand`, `Copy-Profile`, `Remove-TestProfile`, `Start-Run` z `check-netflix-dpad/helpers.ps1`; przejście na `/watch` przez `Page.navigate` bez rejestratora (`Open-Address` czyta rejestrator i `Assert-PageSilent`, których ta kontrola nie potrzebuje), stan wideo własnym wyrażeniem (`paused`, `currentTime`, `readyState`).

**Weryfikacja na UM760 (dev, bez aplikacji i bez konta).**
- `dotnet build` 0 ostrzeżeń, 0 błędów; `dotnet test`: 4197 testów, 0 niepowodzeń, 1 pominięty (`Dw301_burst_measurement_opt_in`, opt-in); test Notepada przeszedł, DW-301 nie wystąpił.
- `dotnet build tools/audio-probe/audio-probe.csproj -c Release` i `tools/sdl-app-standin/sdl-app-standin.csproj -c Release`: po 0 ostrzeżeń, 0 błędów.
- AC 2: `audio-probe spawn-tone --parent $PID --seconds 6` dał `{"pid":15304}`; `Win32_Process` pokazał `ParentProcessId` = pid powłoki (16484); `audio-probe sessions --roots 16484` dał `defaultRenderDevice:true` i sesję `pid 15304 root 16484 state active muted:false method channel` (build 26300: `muteFlag` null, kanały `[1,1]`). `spawn-tone --parent 99999999` dał `{"error":"OpenProcess(99999999) failed: 87 ..."}` i kod 1.
- `check-audio-tiles.ps1 -SelfTest`: 56 przypadków, exit 0 w Windows PowerShell 5.1 i w pwsh 7.7.
- `check-checks-module.ps1` i `check-run-entries.ps1`: exit 0 w obu edycjach.

**Audyt macierzy.** Wiersze zapisane w funkcjach czystych i pokryte przypadkami `-SelfTest`, które przeszły: przełączenie na aplikację, Home, nowa sesja w tle i na pierwszym planie, zamknięcie MediaStation. Wiersze, których dowodem jest tylko przebieg na żywo (E2E): start procesu tonu odmówiony (kod narzędzia sprawdzony ręcznie wyżej, mapowanie na problem w skrypcie), host nieosiągalny, brak grającej sesji Netflixa, Netflix nie wznawia się po OK, brak urządzenia audio, blokada albo działający MediaStation.

### Dev 10.11 #2 (po E2E próba 1: fail), 2026-11-25, UM760 (MEDIASTATION, F7BSI, EliteMini Series)

**Przyczyna: wada czytnika, nie produktu.** `tools/audio-probe` miał w `ISimpleAudioVolume` IID `87CE5498-68D6-44E5-9215-6F187E86F7F2` (skopiowany ze `spike/win/AudioMute.cs`); poprawny to `87CE5498-68D6-44E5-9215-6DA47EF883D8`. Sesja nie odpowiadała na `QueryInterface` (`E_NOINTERFACE`, sprawdzone `Marshal.QueryInterface` na surowym wskaźniku), więc sonda zwracała `muteFlag` null i kanały `[1,1]` (czyli `muted:false`) dla każdej sesji, także tej, którą produkt wyciszył flagą. Zdanie ze spike'a i z planu „build 26300 nie odpowiada na `ISimpleAudioVolume`” było fałszywe. Dowody, rozstrzygnięcie przez dowód (auto):
- Ten sam proces tonu, kod produktu (`CoreAudioSessionBackend` wywołany refleksją na wątku MTA): `TryGetMute` false, `TrySetMute(true)` true, `TryGetMute` true; ten sam moment sonda ze starym IID: `muteFlag:null, muted:false`; sonda z poprawnym IID: `muteFlag:true, muted:true, method:simple`.
- Log E2E: 0 × `audioChannelFallback`, więc produkt wyciszał flagą przez cały przebieg; log i reguła zgadzały się (`rule=ok`), nie zgadzał się tylko odczyt.
- Produkt (`src/`) bez zmian: wady w ścieżce wyciszania nie ma, więc nie ma testu regresji produktu do dopisania.

**Zmiany.**
- [tools/audio-probe/Program.cs](../../../../../tools/audio-probe/Program.cs): poprawny IID z komentarzem o przyczynie; opisy „build 26300 bez flagi” poprawione; nowe polecenie `selftest` (uruchamia własne dziecko z tonem, wycisza jego sesję flagą, jak produkt, sprawdza, że `sessions` czyta wyciszoną, potem niewyciszoną; sesja bez `ISimpleAudioVolume` to porażka z nazwą, żeby zły IID nie schował się za odczytem kanałów).
- [tools/check-audio-tiles.ps1](../../../../../tools/check-audio-tiles.ps1): po sprawdzeniu urządzenia i przed startem MediaStation `audio-probe selftest`; porażka to `VERDICT could not run: the mixer reader does not follow a write: ...` (exit 2); komentarze o buildzie 26300 poprawione. To jest powtarzalna kontrola z `## E2E checks` (regresja czytnika).
- [deferred-work.md](../../../deferred-work.md): DW-316 (błędny IID w spike'u i powtórzony wniosek o buildzie 26300).

**Weryfikacja (UM760).** `dotnet build tools/audio-probe` i `tools/sdl-app-standin` (Release): po 0 ostrzeżeń, 0 błędów. `audio-probe selftest` z poprawnym IID: exit 0 (`set mute=True by flag: read muteFlag=True ... muted=True`, potem `False`); ta sama kompilacja ze starym IID: exit 1 z komunikatem o braku `ISimpleAudioVolume`. `check-audio-tiles.ps1 -SelfTest`, `check-checks-module.ps1`, `check-run-entries.ps1`: exit 0 w Windows PowerShell 5.1 i pwsh. Zapis produktu odczytany poprawioną sondą: zgodny. Przebieg na żywo `check-audio-tiles.ps1` należy do etapu E2E (nie uruchamiany tu).

## Plan Change Log

## Review Triage Log

### 2026-11-25 — Review pass
- verdicts: 33 findings — high 0, medium 4, low 29, false 0, maybe-false 0
- findings:
  - `[low]` `[reject]` Blind 1: powody „own audio sessions not applicable” nie wpływają na werdykt — to jest zapisane w planie (macierz i zadanie: wiersz `info:`), a asercje nowych sesji i tak biegną na procesach tonu pod każdym drzewem; zmiana semantyki werdyktu to edycja planu.
  - `[low]` `[reject]` Blind 2: sesja bez obu interfejsów wygląda na niewyciszoną — na buildzie 26300 sesje odpowiadają na `IChannelAudioVolume` (zmierzone, AC 2); skutek to głośna fałszywa porażka, nie cicha, i nieprawdopodobna.
  - `[medium]` `[patch]` Blind 3 + Edge 2: jedna znikająca sesja kończy cały odczyt błędem — `tools/audio-probe/Program.cs`: odczyt każdej sesji w `try/catch (COMException)`, sesja pomijana.
  - `[low]` `[patch]` Blind 4: nieaktualne komentarze „five scripts” w `tools/check-checks-module.ps1` — komentarze poprawione.
  - `[low]` `[patch]` Blind 5 + Edge 1: `StartTone` stand-ina może go przewrócić albo zostawić dziecko poza zadaniem — `try/catch` wokół (zdarzenie `toneFailed`), sprawdzenie `CreateJobObjectW`, zabicie dziecka, gdy przypisanie do zadania zawiedzie; sprawdzone na żywo: dziecko ginie z procesem stand-ina.
  - `[low]` `[reject]` Blind 6: słaby pomiar czasu nowej sesji (opóźnienie startu procesów, pierwszy odczyt już wyciszony) — próg 2 s i pomiar od pojawienia się są decyzją planu (Design Notes); dopisane tylko dwa wzmocnienia (patrz Edge 4 i 5).
  - `[low]` `[patch]` Blind 7: stan przebiegu 1 przecieka do drugiego (`ownSeen`, `launchedApps`) — zerowane na początku każdego przebiegu; statystyki czasów zostają łączne (opisane w podsumowaniu).
  - `[low]` `[reject]` Blind 8: strumień po stronie hosta po zamknięciu klienta — Zamknij przez `quit` (6, 13; DW-309) wyłączone z tego wpisu w planie („Never”).
  - `[low]` `[reject]` Blind 9: narzędzie C# bez testu — kontrola buduje je w każdym przebiegu, a polecenia sprawdzone ręcznie (AC 2); test projektu to więcej, niż wymaga plan.
  - `[low]` `[reject]` Blind 10: `--seconds abc` wraca do domyślnych — narzędzie wewnętrzne, nikt tak go nie woła.
  - `[medium]` `[patch]` Blind 11 + Edge 7: strona z tonem bez sieci kończyła się problemem, a przebieg tonu n/a podawał „stand-in assertions passed” bez asercji — brak sesji w 15 s to teraz `Stop-NotApplicable`, a przebieg tonu n/a kończy się `VERDICT could not run` (exit 2); `SDL_APP_STANDIN_TONE` czyszczone na początku każdego przebiegu.
  - `[low]` `[patch]` Edge 3: pusty wynik sondy dawał miks bez sesji i pustą zgodność — `Get-Mixer` rzuca przy pustym wyniku (puste drzewo bez sesji pozostaje dozwolone: wstrzymany Netflix; sesje nowych tonów są sprawdzane po `pid`).
  - `[low]` `[patch]` Edge 4: nowa sesja na pierwszym planie sprawdzana tylko do pierwszego odczytu zgodnego — po zgodności kolejny odczyt po 1,5 s (przejście skanu), wyciszenie w tym czasie to porażka.
  - `[low]` `[patch]` Edge 5: wpis `audioSessionMuted` może trafić do logu chwilę po wyciszeniu — czekanie do 1,5 s na wpis, zanim brak będzie porażką.
  - `[medium]` `[patch]` Edge 6: powrót przez OK mógłby uruchomić aplikację od nowa (nowy `rootPid`) bez śladu — drugi `appLaunch` tej samej aplikacji w przebiegu to problem.
  - `[low]` `[patch]` Edge 9: `AllowedApps` zawsze zawiera obie aplikacje, więc ponowny `appLaunch` drugiej nie byłby zgłoszony — ta sama przyczyna i ta sama poprawka co Edge 6 (reguła „drugi `appLaunch` tej samej aplikacji”).
  - `[low]` `[patch]` Edge 8 (wymuszone zamknięcie): MediaStation zabity po 8 s nie odcisza drzew — problem z nazwą wpisów miksera do sprawdzenia (Windows pamięta wyciszenie aplikacji).
  - `[low]` `[patch]` Edge 10 + Edge 11 (twierdzenie): wznowienie po OK sprawdzało tylko `paused=false` — dochodzi `Test-VideoTimeGrows` (5 s).
  - `[low]` `[reject]` Edge 12: `ownSeen` liczy też lingering ton — wpływa tylko na wiersz `info:`, nie na werdykt.
  - `[medium]` `[patch]` VG 1 + Intent 1: brak zapisu tone stand-ina w kontroli — `Get-StandInToneProblems` (zdarzenia `tone`/`toneFailed` z `standin-events.jsonl`, 4 przypadki w `-SelfTest`); werdykt przy braku sesji własnych zostaje informacją (plan).
  - `[low]` `[patch]` VG 2 (inne): sformułowanie „the stand-in has no session of its own” — poprawione na „the stand-in's tone child was not seen in the mixer”.
  - `[low]` `[reject]` VG 3 (inne): `-SelfTest` nie jest uruchamiany przez `check-checks-module.ps1` — tak jak inne kontrole.
  - `[low]` `[reject]` Intent 2: progi 3 s i 2 s luźniejsze niż „ok. 1 s” — decyzja planu (Design Notes), zmierzone czasy idą do dowodów.
  - `[low]` `[reject]` Intent 3: Home bez drzewa niewyciszonego — AD-5 i macierz planu.
  - `[low]` `[reject]` Intent 4: ścieżka pauzy nie jest asercją (`pauseResolved`) — zamiar mówi „używa jej tak, jak ją daje produkt”; plan nie każe jej pilnować, a reguła mute i tak czeka na jej wynik.
  - `[low]` `[reject]` Intent 5: exit 2 dla przebiegu ze stand-inem — decyzja planu (Design Notes, „Exit 2 dla zielonego przebiegu na stand-inie”).
  - `[low]` `[reject]` Intent 6: strona z tonem zależy od sieci i używa przykładowego sterownika — decyzja planu (Design Notes), skutek braku sieci opisany przy Blind 11.
  - `[low]` `[reject]` Intent 7 (brak zapisanego przebiegu na żywo): to etap E2E, wyłączony z tego etapu briefem; ryzyko zapisane w Auto Run Result.
  - `[low]` `[reject]` Blind 11 (część): fałszywy element `#status` i regex `<script>` wiążą kontrolę z wnętrzem fixture'a — plan każe wykonać skrypt fixture'a przez CDP; zmiana fixture'a wymagałaby zmiany kontroli i tak.
  - `[low]` `[reject]` Blind 6 (część): brak sprawdzenia, że tło zostaje wyciszone po pierwszym odczycie — kolejny przełączenie i odczyt miksera sprawdzają stan tła ponownie.
  - `[low]` `[reject]` Edge 4 (część, kolejność z logiem): załatwione Edge 5.
  - `[low]` `[reject]` VG 2 (część): `Get-OwnSessionReason` dla stand-ina — zob. VG 2 (inne).
  - `[low]` `[reject]` Intent 1 (część „sesje własne”): zob. Blind 1.

### 2026-11-25 — Review pass (Dev #2; diff of this run only, `git diff HEAD`, because the pass above reviewed the earlier diff (auto))
- verdicts: 30 findings — high 0, medium 3, low 27, false 0, maybe-false 0
- findings:
  - `[low]` `[patch]` Blind 1: `$selfTest` koliduje z przełącznikiem `-SelfTest` (zmienne PowerShella nie rozróżniają wielkości liter) — blok wyniesiony do funkcji `Get-ProbeReaderProblem`, bez zmiennej o tej nazwie (fix applied).
  - `[low]` `[patch]` Blind 2: dziecko z tonem żyło 8 s, a czekania sumują się do 8 s i więcej — `tone --seconds 20` (fix applied).
  - `[low]` `[patch]` Blind 3: dziecko dziedziczy stdout i mogłoby wmieszać się w JSON — wyjście i błędy przekierowane (fix applied).
  - `[low]` `[reject]` Blind 4: skrypt nie czyta kodu wyjścia selftestu — błąd narzędzia to JSON `{error}` z powodem, a puste wyjście daje „unreadable output”; kod wyjścia nic by nie zmienił w werdykcie.
  - `[low]` `[patch]` Blind 5 (null po `WaitFor`) + Edge 3: `ReadChild(...)!` mógł rzucić NRE — jawny `Fail` „vanished from the mixer” (fix applied).
  - `[low]` `[reject]` Blind 5 (reszta): `throw error` gubi ślad stosu, brak zwalniania COM, `ParentMap` co 150 ms — narzędzie jednorazowe, kilka sekund życia, bez kosztu w użyciu.
  - `[low]` `[reject]` Blind 6: `OnMta` powiela przejście po urządzeniach z `sessions` — prawda, ale ujednolicenie to refaktor odczytu, który już działa; koszt większy niż zysk.
  - `[low]` `[defer]` Blind 7: ten sam błędny IID zostaje w `spike/win/AudioMute.cs` i powtórzone zdanie w notatkach — wada sprzed zmiany, zapisana jako DW-316.
  - `[low]` `[reject]` Blind 8: brak testu offline GUID — gwarancją jest `selftest` w każdym przebiegu kontroli (zły IID kończy go błędem, sprawdzone na kopii); test porównujący GUID z CsWin32 wymagałby projektu testowego dla narzędzia poza `slnx`.
  - `[low]` `[reject]` Blind 8 (część): bramka po decyzji o stand-inie — jest przed startem MediaStation, a czytnik jest potrzebny w obu trybach.
  - `[medium]` `[patch]` Edge 1: ton startuje wyciszony, gdy poprzedni przebieg zostawił wyciszenie (Windows pamięta je per aplikacja, a każdy ton to ten sam exe) — selftest zaczyna od odciszenia dziecka i czeka na potwierdzenie odczytem (fix applied).
  - `[medium]` `[patch]` Edge 2: porażka po `mute=true` zostawiała dziecko zabite wyciszone, a wyciszenie przechodzi na następne tony — `finally` odcisza sesję przed `Kill` (fix applied).
  - `[low]` `[patch]` Edge 4 + VG other 1: `SetMute` rzucający `COMException` opisany jako „brak interfejsu” — komunikat mówi „nie odpowiada na `ISimpleAudioVolume` albo wywołanie zawiodło” (fix applied).
  - `[low]` `[reject]` Edge 5: `Kill` rzucający inny wyjątek — filtr w `finally` poszerzony (`COMException`, `Win32Exception`) przy poprawce Edge 2; nic więcej.
  - `[low]` `[reject]` Edge 6: `ProcessPath` = `dotnet.exe` — narzędzie jest wołane tylko jako zbudowany `audio-probe.exe`.
  - `[low]` `[reject]` Edge 7: urządzenie znikające w trakcie przejścia — ta sama luka ma `sessions`; porażka selftestu jest widoczna i powtarzalna.
  - `[low]` `[reject]` Edge 8: selftest bez limitu czasu w skrypcie — ta sama klasa co każde wywołanie `sessions` (stojąca usługa audio zatrzymałaby kontrolę wszędzie).
  - `[low]` `[reject]` Edge claim 1: plan mówi „bez zapisu stanu sesji” — selftest zapisuje stan własnego dziecka (nagłówek pliku to mówi); poprawka to edycja planu.
  - `[low]` `[reject]` Edge claim 2: plan powtarza „build 26300 bez flagi” — poprawka to edycja planu; sprostowanie jest w Implementation Notes i DW-316.
  - `[medium]` `[patch]` VG 1: bramka selftestu bez testu — funkcja czysta `Get-ProbeReaderProblem` i pięć przypadków w `-SelfTest` (pass, błąd narzędzia, puste, nie JSON, `ok` nie `true`); `-SelfTest` exit 0 w 5.1 i pwsh (fix applied).
  - `[low]` `[defer]` VG other 2: `spike/win/AudioMute.cs:66` i `spike/win/audio-mute.ps1:16` — jak Blind 7 (DW-316).
  - `[low]` `[reject]` Intent 1: brak dowodu e2e w diffie — przebieg na żywo to etap E2E (brief).
  - `[low]` `[reject]` Intent 2: selftest pisze i czyta tą samą definicją interfejsu, nie zapisem produktu — zgodność zapisu produktu z odczytem sprawdzona ręcznie (`TrySetMute` produktu → poprawiona sonda `muteFlag:true`), a każdy przebieg kontroli porównuje log produktu z odczytem; kodowanie tego w selftest wymagałoby kodu produktu w narzędziu.
  - `[low]` `[reject]` Intent 3: zakres selftestu węższy niż przebieg (jedna sesja, bez rodzica, raz) — selftest sprawdza czytnik, asercje przełączeń sprawdzają produkt.
  - `[low]` `[reject]` Intent 4: `muted` nadal „flaga albo kanały 0” — to odczyt zapasu produktu (AD-5); selftest wymusza flagę, więc zapas nie ukryje błędu IID.
  - `[low]` `[reject]` Intent 5: trzeci wynik „could not run” obok PASS i „n/a” — zgodne z macierzą planu (wiersze „Brak urządzenia audio”, „Blokada…”).
  - `[low]` `[reject]` Intent 6: `selftest` poza listą poleceń zamiaru i zapis w narzędziu — decyzja dev (auto) uzasadniona wadą E2E; poprawka to edycja planu.
  - `[low]` `[reject]` Intent 7: `spike` i notatki z błędnym zdaniem — DW-316.
  - `[low]` `[reject]` Blind (powtórzony wpis o regresji GUID): zob. Blind 8.
  - `[low]` `[reject]` Edge (powtórzona ścieżka null): zob. Edge 3.
  - `[low]` `[reject]` Intent 8 (opis czytnika vs rzeczywistość): rozbieżność opisana wyżej, bez nowej treści.

## Design Notes

- **Kopia profilu zamiast prawdziwego kafelka (2026-11-25 (auto), Plan 10.11).** Brief mówi o „`cdpPort` kafelka `netflix` z `apps.json`” i „tak, jak robią to istniejące kontrole”; żadna istniejąca kontrola nie uruchamia prawdziwego kafelka ani `profiles\netflix` (poza odczytem preflightu): każda kopiuje profil i ma własny kafelek z własnym portem. Wybrana jest ta zasada, bo jest bezpieczniejsza dla konta (prawdziwy profil nietknięty), a akcje konta są te same co w `check-netflix-dpad` krok 14 i `check-netflix-playback` (odcinek z `progress-card`, przywrócenie pozycji). Ticket lead może to cofnąć.
- **Nowa sesja w tle przez proces tonu z wybranym rodzicem (2026-11-25 (auto)).** Zmiana odcinka na prawdziwym koncie to nowa akcja konta, a zapauzowany Netflix w tle nie tworzy sesji. Proces tonu z `PROC_THREAD_ATTRIBUTE_PARENT_PROCESS` = `rootPid` jest dla AudioRoutera i miksera zwykłym potomkiem drzewa (ta sama reguła `ppid` co w `ProcessTreeMatcher`), więc sprawdza ścieżkę `OnSessionCreated` → skan → wyciszenie w każdym trybie (prawdziwe aplikacje i stand-iny). Prawdziwa nowa sesja po zmianie odcinka zostaje w odbiorze; E2E zapisuje ją jako gałąź bez przebiegu.
- **Próg 2 s dla „ok. 1 s” (2026-11-25 (auto)).** Skan przy `OnSessionCreated`, ponowienie 400 ms dla `pid` spoza migawki i okres 1 s dają typowo < 1,5 s (epic-windows-audio, story 2: 1,4 s z restartem usługi audio Edge). Próg liczony od pojawienia się sesji w mikserze; zmierzone min/max idą do dowodów, więc E2E podaje rzeczywistą wartość.
- **Nowa sesja na pierwszym planie „niewyciszona w ≤ 2 s”, nie „od razu” (2026-11-25 (auto)).** Windows pamięta wyciszenie aplikacji (AD-5), a procesy tonu to ten sam `audio-probe.exe`, więc nowy może wystartować wyciszony po poprzednim w tle; reguła stanu docelowego odcisza go w następnym skanie (`audioSessionOverridden`). Wymóg „bez `audioSessionMuted` dla tego `pid`” pilnuje, że produkt go nie wyciszył.
- **Ton stand-inów z `tools/fixtures/` (2026-11-25 (auto)).** Stand-in Netflixa wykonuje skrypt `harness-audio.html` przez CDP na stronie `https://example.com/` (sterownik próbny, bo `startUrl` musi być `https`; ten sam wzór i ta sama zależność od sieci co `check-browserhost-action.ps1`). Stand-in Moonlighta gra ten sam ton 440 Hz z `audio-probe tone`, bez pliku binarnego w repozytorium. W tle stand-in Netflixa gra dalej (WebAudio nie zna `pause`), więc wyciszenie w tle jest tu sprawdzone na grającym dźwięku.
- **Exit 2 dla zielonego przebiegu na stand-inie (2026-11-25 (auto)).** `verify` mówi „kończy się »nie dotyczy«”, a porażka asercji na stand-inie to wada reguły, więc exit 1; kod wyjścia dalej bramkuje regresje.
- **`--mute-on-focus-loss`.** Klient Moonlight sam ścisza się bez fokusu, wewnątrz aplikacji; to nie zmienia odczytu flagi ani kanałów sesji w mikserze, a asercja miksera dotyczy reguły MediaStation. Gdyby klient zmieniał głośność sesji sam, E2E zobaczy różnicę między `audioRuleApplied` a mikserem i zapisze ją.

## Verification

**Commands:**
- `dotnet build` -- expected: 0 błędów, 0 ostrzeżeń.
- `dotnet test` -- expected: wszystkie przechodzą. Gdy pada tylko `ForegroundTextSinkNotepadTests.A_burst_of_keys_queued_without_waiting_reaches_a_real_notepad_in_order`, powtórzyć go 3 razy i zapisać „intermittent, DW-301”; nie blokuje. Każdy inny padający test blokuje (nazwa i 3 powtórki w planie).
- `dotnet build tools/audio-probe/audio-probe.csproj -c Release` i `dotnet build tools/sdl-app-standin/sdl-app-standin.csproj -c Release` -- expected: każdy 0 ostrzeżeń, 0 błędów.
- Narzędzie (bez aplikacji): `audio-probe sessions` (exit 0, JSON z `defaultRenderDevice`), `audio-probe spawn-tone --parent $PID --seconds 5`, potem `audio-probe sessions --roots $PID` -- expected: jak w AC 2.
- `powershell -NoProfile -ExecutionPolicy Bypass -File tools/check-audio-tiles.ps1 -SelfTest` i `pwsh -NoProfile -File tools/check-audio-tiles.ps1 -SelfTest` -- expected: exit 0.
- `powershell -NoProfile -ExecutionPolicy Bypass -File tools/check-checks-module.ps1` i `tools/check-run-entries.ps1`, potem `pwsh -NoProfile -File` z tymi samymi dwoma -- expected: każdy exit 0 (kontrola scalenia z `_bmad/custom/fp-orchestrator.toml`, bo gałąź zmienia `tools/*.ps1`).

**E2E (fp-e2e stage):**
- Identyfikacja maszyny poleceniem z AGENTS.md, zapis w `## E2E checks`.
- `dotnet publish src/MediaStation.App -c Release -r win-x64 --self-contained true`, exit 0.
- Sonda hosta: `Test-NetConnection alder -Port 47989` (albo `TcpClient` 2 s) na początku etapu i drugi raz ok. 10 minut później, obie z godziną. Gdy którakolwiek odpowie, przebieg 1 idzie z prawdziwym klientem; gdy obie zawiodą, przebieg 1 dostaje `-MoonlightStandIn`, z obiema sondami w planie.
- Przebieg 1: `powershell -NoProfile -ExecutionPolicy Bypass -File tools/check-audio-tiles.ps1` (z `-MoonlightStandIn` tylko według sondy) -- expected: exit 0 `VERDICT PASS` (AC 3), albo exit 2 `VERDICT not applicable: <powód>; stand-in assertions passed` (AC 4), gdy strona Netflixa albo Moonlighta poszła na stand-in z powodem z macierzy. Zapisać wiersze `switch N`, liczbę przełączeń, min/max czasu wyciszenia nowej sesji w tle, wiersze `info: ... not applicable` i skróty `apps.json`/`settings.json` przed i po. Ekran `limit` Netflixa to n/a, nie porażka (AGENTS.md).
- Przebieg 2: `powershell -NoProfile -ExecutionPolicy Bypass -File tools/check-audio-tiles.ps1 -NetflixStandIn -MoonlightStandIn` -- expected: exit 2 `VERDICT not applicable: stand-ins requested; stand-in assertions passed` (AC 4; oba drzewa grają ton, więc wyciszenie w tle jest sprawdzone na grającym dźwięku), te same liczby.
- AC 5: kontrola przy zajętej blokadzie albo z działającym MediaStation -- expected: exit 2 `VERDICT could not run`, bez nowego procesu MediaStation.
- Gałęzie bez przebiegu na żywo, zapisane jawnie w `## E2E checks`: słyszalność przy prawdziwych aplikacjach (odbiór na UM760, Done when 4); prawdziwa nowa sesja po zmianie odcinka Netflixa (zastąpiona procesem tonu, Design Notes); strona, która poszła na stand-in, z powodem; brak urządzenia audio (gdy urządzenie jest). Zamknij prawdziwego klienta nie jest używane (DW-309 poza zakresem; gdyby sprzątanie trwało ok. 30 s, to nie porażka audio).

## Auto Run Result

### Plan 10.11, 2026-11-25, UM760 (MEDIASTATION, F7BSI, EliteMini Series)

Status: ready-for-dev (HALT po planowaniu, zgodnie z wywołaniem `10.11 full. Halt after planning.`).

**Plan.** Nowe narzędzie `tools/audio-probe` (odczyt sesji miksera z drzewem, ton 440 Hz, ton pod wybranym rodzicem), ton w `sdl-app-standin` (`SDL_APP_STANDIN_TONE`), sterownik próbny `audio-tone-sample`, nowa kontrola `tools/check-audio-tiles.ps1` (≥ 8 przełączeń Netflix ↔ Moonlight i Home, log `audioRuleApplied` porównany z mikserem, nowa sesja w tle wyciszona w ≤ 2 s, odciszenie po zamknięciu MediaStation, stand-iny z tonem i werdykt n/a) i wpis na listach `check-checks-module.ps1`. Kod produktu bez zmian w planie.

**Decyzje (auto), 2026-11-25.** Kopia `profiles\netflix` i własny kafelek (9230) zamiast prawdziwego kafelka `netflix` (9224), jak każda istniejąca kontrola Netflixa; nowa sesja w tle = proces tonu z `PROC_THREAD_ATTRIBUTE_PARENT_PROCESS`, nie zmiana odcinka; próg 2 s dla „ok. 1 s”; nowa sesja na pierwszym planie odciszona w ≤ 2 s (pamięć wyciszenia Windows); ton stand-inów z `harness-audio.html` (Netflix, przez CDP na `https://example.com/`) i ten sam 440 Hz z `audio-probe` (Moonlight); zielony przebieg na stand-inie to exit 2. Szczegóły w Design Notes. `risk` zostaje `medium` (z wpisu; zmiana tylko w `tools/`).

**Weryfikacja.** Brak poleceń budowy w tym etapie (tylko plan). Fakty maszyny przy planowaniu: domyślne urządzenie odtwarzania jest (`S_OK`), `alder:47989` odpowiadał o 03:03:19; E2E sonduje host sam.

### Dev 10.11 (bmad-build-auto, full), 2026-11-25, UM760 (MEDIASTATION, F7BSI, EliteMini Series)

Status: built.

**Zmiana.** Narzędzie `tools/audio-probe` (mikser: sesje z drzewem procesów, ton 440 Hz, ton pod wskazanym rodzicem), ton w `tools/sdl-app-standin` (`SDL_APP_STANDIN_TONE`, dziecko w zadaniu `KILL_ON_JOB_CLOSE`), sterownik próbny `audio-tone-sample`, kontrola `tools/check-audio-tiles.ps1` (≥ 8 przełączeń Netflix ↔ Moonlight i Home, log `audioRuleApplied` porównany z mikserem, nowa sesja w tle wyciszona w ≤ 2 s od pojawienia się, odciszenie po zamknięciu MediaStation, stand-iny z tonem i werdykt n/a, `-SelfTest`), wpis na trzech listach `tools/check-checks-module.ps1`. Kod produktu bez zmian.

**Pliki.** `tools/audio-probe/audio-probe.csproj`, `tools/audio-probe/Program.cs`, `tools/sdl-app-standin/Program.cs`, `tools/samples/page/drivers/audio-tone-sample/manifest.json`, `tools/check-audio-tiles.ps1`, `tools/check-checks-module.ps1`, plik planu.

**Przegląd (thorough, 4 soczewki).** 33 ustalenia (high 0, medium 4, low 29): 14 poprawionych (medium 4: znikająca sesja w odczycie miksera, ton-strona bez sieci i werdykt n/a bez asercji, drugi `appLaunch` tej samej aplikacji (z Edge 9), zapis zdarzenia `tone` stand-ina; low 10), 0 odroczonych, 19 odrzuconych z uzasadnieniem w `## Review Triage Log` (opisane przez plan, poza zakresem zamiaru albo bez kosztu w codziennym użyciu).

**Weryfikacja po poprawkach.** `dotnet build tools/audio-probe` i `tools/sdl-app-standin` (Release): po 0 ostrzeżeń, 0 błędów. `check-audio-tiles.ps1 -SelfTest` exit 0 w Windows PowerShell 5.1 i pwsh 7.7 (bez aplikacji i konta). `check-checks-module.ps1` i `check-run-entries.ps1` exit 0 w obu edycjach. `dotnet test` przed poprawkami: 4197, 0 niepowodzeń, 1 pominięty (opt-in); poprawki dotykają tylko `tools/`, poza `slnx`. Ręcznie: stand-in z `SDL_APP_STANDIN_TONE` dał zdarzenie `tone`, sesję `root` = pid stand-ina, a po zabiciu stand-ina proces tonu zginął.

**Ryzyko resztkowe (powód `followup_review_recommended: true`).** Ścieżka na żywo `check-audio-tiles.ps1` (start MediaStation, klawisze, Netflix i Moonlight, zapis i odczyt miksera, sprzątanie) nie była uruchomiona w tym etapie (brief: przebieg na żywo należy do etapu E2E); sprawdzone są funkcje czyste, narzędzia i składnia w dwóch edycjach PowerShella. Słyszalność przy prawdziwych aplikacjach na UM760 jest w odbiorze (Done when 4).

### Dev 10.11 #2 (bmad-build-auto, full, po E2E próba 1: fail), 2026-11-25, UM760 (MEDIASTATION, F7BSI, EliteMini Series)

Status: built.

**Zmiana.** Przyczyną 61 „problemów” był błędny IID `ISimpleAudioVolume` w `tools/audio-probe` (skopiowany ze `spike/win/AudioMute.cs`): sesja nie odpowiadała na `QueryInterface`, więc sonda czytała każdą sesję jako niewyciszoną, także tę, którą produkt wyciszył flagą. Produkt (`src/`) jest poprawny: ten sam proces tonu, `CoreAudioSessionBackend.TrySetMute(true)` → `TryGetMute` true → poprawiona sonda `muteFlag:true, muted:true`. Poprawiono IID, dodano `audio-probe selftest` (wycisza własne dziecko flagą jak produkt i sprawdza odczyt) i bramkę w `check-audio-tiles.ps1` przed startem MediaStation (`VERDICT could not run: the mixer reader does not follow a write`, exit 2) z funkcją czystą `Get-ProbeReaderProblem` i pięcioma przypadkami `-SelfTest`. To jest powtarzalna kontrola regresyjna dla porażki z `## E2E checks`. DW-316: ten sam błąd i fałszywy wniosek o buildzie 26300 w spike'u.

**Pliki.** `tools/audio-probe/Program.cs` (IID, `selftest`), `tools/check-audio-tiles.ps1` (bramka, funkcja czysta, przypadki, komentarze), `_bmad-output/initiative-mediastation-mvp/deferred-work.md` (DW-316), plik planu. Bez zmian w `src/`; testu regresji produktu nie ma, bo wady produktu nie ma.

**Przegląd (thorough, 4 soczewki, diff tego przebiegu).** 30 ustaleń (high 0, medium 3, low 27): 8 poprawionych (medium 3: odciszenie dziecka przed testem i w `finally`, test bramki; low 5), 2 odroczone (DW-316), 20 odrzuconych z uzasadnieniem w `## Review Triage Log`.

**Weryfikacja po poprawkach.** `dotnet build tools/audio-probe` i `tools/sdl-app-standin` (Release): po 0 ostrzeżeń, 0 błędów. `audio-probe selftest`: exit 0 z poprawnym IID, exit 1 ze starym IID (kopia), bez procesów tonu po przebiegu. `check-audio-tiles.ps1 -SelfTest` (z nowymi przypadkami), `check-checks-module.ps1`, `check-run-entries.ps1`: exit 0 w Windows PowerShell 5.1 i pwsh. `dotnet test` nie powtarzany: zmiany tylko w `tools/` poza `slnx` (przed E2E: 4197 testów, 0 niepowodzeń). Zgodność zapisu produktu z odczytem poprawionej sondy sprawdzona ręcznie.

**Ryzyko resztkowe (powód `followup_review_recommended: true`, 3 poprawki medium).** Bramka selftestu i cała ścieżka na żywo `check-audio-tiles.ps1` po poprawce IID nie były uruchomione (przebieg na żywo należy do etapu E2E). Oczekiwanie E2E: zero problemów „tło niewyciszone”, bo odczyt ma teraz `muteFlag`. Słyszalność przy prawdziwych aplikacjach na UM760 jest w odbiorze (Done when 4).

## E2E checks

Maszyna: **UM760** (`MEDIASTATION`, płyta `F7BSI`, model `EliteMini Series`). HEAD `719c78bbc3c3d6f9da3f745ddd70285c26f1c7cd`. Czas 2026-11-25 03:52-04:05 (czas lokalny).

| Scenariusz | Polecenie | Wynik | Dowód |
|---|---|---|---|
| publish | `dotnet publish src/MediaStation.App -c Release -r win-x64 --self-contained true` | pass | exit 0 |
| Sonda hosta 1 | TcpClient `alder:47989`, 2 s, 03:52:11 | odpowiada | druga sonda (~10 min później) pominięta: przebieg 1 poszedł już z prawdziwym klientem |
| Przebieg 1 (prawdziwy Netflix na kopii profilu + prawdziwy Moonlight, 9230) | `check-audio-tiles.ps1` | **fail**, exit 1, `VERDICT FAIL (61 problems)` | `%LOCALAPPDATA%\MediaStation\logs\audio-tiles-20261125-025228\` (`run.log`, `audio-tiles.jsonl`); 13 przełączeń, pozycja Netflixa przywrócona (-0,29 s), po zamknięciu 2 sesje, 0 wyciszonych (ok), `apps.json` i `settings.json` bajt w bajt (skróty AB69FD619521 / AA2BF71F1FB1 przed i po) |
| Przebieg 2 (stand-iny) | `check-audio-tiles.ps1 -NetflixStandIn -MoonlightStandIn` | **fail**, exit 1, `VERDICT FAIL (60 problems)` (tu kontrola nie dała exit 2 z n/a, bo asercje padły) | `...\audio-tiles-20261125-025648\` |
| AC 5 | z działającym MediaStation | pass | exit 2 `VERDICT could not run: MediaStation or Moonlight is already running; close it and retry.`, bez nowego procesu |
| `dotnet test` | wszystkie | pass | 4197 testów, 0 niepowodzeń, 4196 powodzeniem, 1 pominięty (opt-in); DW-301 nie wystąpił |
| `check-checks-module`, `check-run-entries` | Windows PowerShell 5.1 i pwsh | pass | 4 × exit 0 |

**Fail: tło niewyciszone w mikserze, mimo że log mówi „wyciszone”.**
- Oczekiwane: po Home i po przełączeniu na drugą aplikację sesje drzewa w tle (i nowy ton pod jego `rootPid`) mają `muted:true` w `audio-probe sessions`, w ≤ 2 s od pojawienia się, zgodnie z ostatnim `audioRuleApplied`.
- Zaobserwowane (przebieg 1, `run.log`): `switch 2 netflix-audio-check->home: mixer session pid 6924 of rootPid 9872 is unmuted, expected muted`; `... is muted:False, the log's last rule says muted:True`; `new session (background): not muted within 2000 ms of appearing (appeared after 190 ms)`. Log MediaStation w tym czasie ma `audioSessionMuted {rootPid 9872, pid 6924}` 02:52:57.316 i `audioRuleApplied {9872, muted:true, sessions:1}`; dla tonu `audioSessionMuted {9872, 19288}` 02:53:00.747. Moonlight: `audioSessionMuted {18748, 18748}` 02:53:32.401, a odczyt 02:53:35 mówi niewyciszona. Pierwszy plan (sesje niewyciszone) i odciszenie po zamknięciu przechodzą; wiersze `rule=ok` we wszystkich przełączeniach (log zgodny z regułą), nie zgadza się tylko odczyt miksera. `audioSessionFailed`/`audioSweepFailed`/`audioChannelFallback`: 0.
- Ten sam wzór na stand-inach (przebieg 2, 60 problemów): to nie zależy od Netflixa ani Moonlighta, tylko od odczytu/zapisu wyciszenia na tej maszynie.
- Prawdopodobna przyczyna (zgadywanie): rozbieżność między tym, co produkt zapisuje (`TrySetMute`, bo `TryGetMute` odpowiada, albo `SetAllVolumes`), a tym, co czyta `tools/audio-probe` (build 26300: `muteFlag` null, kanały `[1,1]`; `muted` z flagi albo kanałów 0) — albo produkt wycisza przez flagę `ISimpleAudioVolume`, której sonda nie czyta, albo sesja jest wyciszana flagą w innym kontekście niż odczyt kanałów. Do rozstrzygnięcia przez dev: odczyt `GetMute` w sondzie przy sesji, która odpowiada na `ISimpleAudioVolume`, i porównanie z `CoreAudioSessionBackend.TryGetMute`. Gdyby to była wada produktu (mute nie działa), poprawka z testem regresji.

Gałęzie bez przebiegu na żywo (jawnie): słyszalność przy prawdziwych aplikacjach (odbiór na UM760, Done when 4); prawdziwa nowa sesja po zmianie odcinka Netflixa (zastąpiona procesem tonu, Design Notes); brak urządzenia audio (urządzenie jest, `defaultRenderDevice:true`); gałąź „Netflix/Moonlight na stand-inie z powodu n/a” nie wystąpiła w przebiegu 1 (obie strony prawdziwe); zamknięcie prawdziwego klienta przez „Zamknij” (DW-309) nieużywane.

E2E verdict: fail

### Attempt 2

Maszyna: **UM760** (`MEDIASTATION`, płyta `F7BSI`, model `EliteMini Series`). HEAD `50bf9d5aad0c767f0bd08386c729d0ee5e42252e`. Czas 2026-11-25 04:15-04:20 (czas lokalny; dziennik kontroli w UTC, 03:15-03:19).

| Scenariusz | Polecenie | Wynik | Dowód |
|---|---|---|---|
| publish | `dotnet publish src/MediaStation.App -c Release -r win-x64 --self-contained true` | pass | exit 0 |
| Sonda hosta | TcpClient `alder:47989`, 2 s, 04:15:25 | odpowiada | druga sonda (~10 min później) pominięta: przebieg 1 poszedł z prawdziwym klientem |
| Bramka czytnika | `audio-probe selftest` (pierwszy krok kontroli) | pass | `set mute=True by flag: read muteFlag=True ... muted=True`, potem `False` |
| Przebieg 1 (prawdziwy Netflix na kopii profilu, 9230, + prawdziwy Moonlight) | `check-audio-tiles.ps1` | **pass**, exit 0, `VERDICT PASS` | `%LOCALAPPDATA%\MediaStation\logs\audio-tiles-20261125-031544\` (`run.log`, `audio-tiles.jsonl`); 13 przełączeń, wszystkie `rule=ok`, tło `bg=k/k` wyciszone, pierwszy plan `fg=k/k` niewyciszony; nowe sesje w tle (17 pomiarów) i na pierwszym planie (7) w 0-1 ms od pojawienia się (min 0, max 0 / max 1), bez wiersza `info: ... not applicable` (`netflixReason`, `moonlightReason` puste); pozycja Netflixa przywrócona (-0,25 s, w 5 s); po zamknięciu MediaStation 2 sesje, 0 wyciszonych; `apps.json` AB69FD619521 i `settings.json` AA2BF71F1FB1 przed i po |
| Przebieg 2 (stand-iny) | `check-audio-tiles.ps1 -NetflixStandIn -MoonlightStandIn` | pass, exit 2, `VERDICT not applicable: stand-ins requested; stand-in assertions passed` | `...\audio-tiles-20261125-031739\`; 13 przełączeń, newBg min 0 max 0, po zamknięciu 2 sesje 0 wyciszonych; skróty plików jak wyżej |
| `dotnet test` | wszystkie | pass | 4197 testów, 0 niepowodzeń, 4196 powodzeń, 1 pominięty (opt-in) |
| `check-checks-module`, `check-run-entries` | Windows PowerShell 5.1 i pwsh | pass | 4 x exit 0 |
| `check-audio-tiles.ps1 -SelfTest` | 5.1 i pwsh | pass | 2 x exit 0 |
| AC 5 (zajęta blokada / działający MediaStation) | nie powtórzone w próbie 2 | pass (z próby 1) | próba 1: exit 2 `VERDICT could not run: MediaStation or Moonlight is already running; close it and retry.`; zmiana w próbie 2 dotyczy tylko bramki czytnika i IID, nie tej ścieżki |

Uwaga: czasy wyciszenia nowej sesji to 0 ms, bo sesja jest przy pierwszym odczycie już w stanie docelowym (wyciszenie Windows per aplikacja albo reguła zdążyła przed odczytem); wymagany próg 2 s dotrzymany. Poprawka IID z dev #2 usunęła przyczynę porażki z próby 1 (odczyt `muteFlag`).

Gałęzie bez przebiegu na żywo (jawnie): słyszalność przy prawdziwych aplikacjach (odbiór na UM760, Done when 4); prawdziwa nowa sesja po zmianie odcinka Netflixa (zastąpiona procesem tonu, Design Notes); brak urządzenia audio (urządzenie jest); gałąź stand-inu z powodu n/a (host odpowiadał, Netflix grał) nie wystąpiła w przebiegu 1; drugie sondowanie hosta pominięte, bo pierwsze odpowiedziało; zamknięcie prawdziwego klienta przez „Zamknij” (DW-309) nieużywane.

E2E verdict: pass

## Independent review

Review 10.11 (`bmad-review`, pełny przegląd: soczewki adversarial, edge-case-hunter, verification-gap; structure/prose nie dotyczą diffu kodu), 2026-11-25, **UM760** (`MEDIASTATION`, płyta `F7BSI`, model `EliteMini Series`). Diff gałęzi `ticket/10.11-audio-przez-kafelki-po-przelaczeniu-netflix` od `e19989f` do `dfb3b26`; `claims` = ten plan (tylko dla edge-case), `also_consider` = ryzyko z `## Auto Run Result`. Własna sekcja przeglądu planu nie była brana jako dowód.

**Główne ustalenie (wszystkie trzy soczewki, potwierdzone dowodem).** Asercja „nowa sesja w tle wyciszona przez produkt” była w praktyce pusta. Windows pamięta wyciszenie per ścieżka exe, a każdy ton był tym samym `audio-probe.exe`; ton zabity wyciszony zostawiał wyciszenie następnemu, a wyjątek „sesja po raz pierwszy widziana wyciszona” zwalniał z wymogu `audioSessionMuted`. Dowody:
- Log produktu z E2E próba 2 (`mediastation-2026-11-25.jsonl`, 03:15:44-03:17:30 UTC): 12 × `audioSessionMuted`, z czego 6 to własne sesje Netflixa (pid 19332) i Moonlighta (15316); dla procesów tonu tylko 6 wpisów na 17 pomiarów tła. 11 tonów wystartowało wyciszonych bez udziału produktu i przeszło przez wyjątek (stąd 17 × 0 ms).
- Eksperyment na UM760 bez MediaStation (`audio-probe` z tej gałęzi): ton A świeży `muted:false` → `set-mute true`, zabity → ton B tego samego exe `muted:true` przy pierwszym odczycie; kopia `tone-1.exe` `muted:false`; ton zabity po `set-mute false` → następny `muted:false`.
- Produkt nie ma tu wady: wpisy, które są, mają poprawne `rootPid` i pojawiają się przy pierwszym odczycie; ryzyko dotyczyło tylko zdolności kontroli do wykrycia regresji.

**Triaż.** A = adversarial, E = edge-case-hunter, V = verification-gap.
- `[patch]` A1, A3, A5, E1, E2, E10, E11 (twierdzenie AC 3), V1, V2, V3: każdy ton z własnej kopii `tone-<n>.exe` (kopia ładuje `audio-probe.dll` z tego samego folderu); wyjątek „first seen muted” usunięty, `audioSessionMuted` wymagane zawsze dla tła (czekanie do 1,5 s); ton odciszany (`set-mute false`) przed zabiciem; rekord `newSession` na każdy ton w `audio-tiles.jsonl` (`rootPid`, `pid`, `appearMs`, `settledMs`, `firstSeenMuted`, `logged`, `inTree`, `relapsed`). `-SelfTest`: przypadek „first seen muted” odwrócony na porażkę, dodany przypadek pass z logiem.
- `[patch]` A2: ton stand-ina Moonlighta z osobnej kopii `standin-tone.exe`.
- `[patch]` A6: ponowny odczyt po 1,5 s także dla tła (wcześniej tylko pierwszy plan); ponowne odciszenie to problem `no longer muted one sweep after it was` (przypadek `-SelfTest`).
- `[patch]` A7: `audioSessionMuted` musi mieć `rootPid` drzewa, pod którym ton wystartował.
- `[patch]` E3: sesja tonu widziana pod innym korzeniem to problem (`-InTree`, przypadek `-SelfTest`). E4: `spawn-tone` bez `pid` (puste wyjście, `pid` ≤ 0) to problem, a nie dopasowanie do sesji systemowej `pid 0`.
- `[patch]` E5 + E12 (twierdzenie): `apps.json`/`settings.json` przywracane przed `Remove-TestProfile`, które może rzucić; błąd usuwania profilu to problem, a nie przerwanie skryptu.
- `[patch]` E7 + E14 (twierdzenie): gdy MediaStation zostawi drzewo wyciszone (zabity, awaria), kontrola odcisza te sesje (`audio-probe set-mute`, tylko sesje drzew kontroli) przed zamknięciem klientów; problem zostaje. E8: MediaStation zakończony przed `finally` to problem z kodem wyjścia.
- `[patch]` A14: decyzja (auto) o wyjątku w `## Implementation Notes` oznaczona jako uchylona.
- `[defer]` A9 → DW-317 (brak progu czasu klawisz → `audioRuleApplied`, czekanie 15 s). A11 + E9 → DW-318 (odczyt po zamknięciu nie ocenia drzewa bez sesji, więc zapamiętane wyciszenie `msedge.exe`/`Moonlight.exe` nie jest dowiedzione).
- `[reject]` A4: kolejność tonów w przełączeniu z kluczy tablicy nie ma znaczenia, odkąd każdy ton ma własny exe. A8: próg 2 s od pojawienia się i rozdzielczość odczytu to decyzja planu (Design Notes, „Próg 2 s”); rzeczywiste czasy są teraz w rekordach `newSession`. A10: brak własnej sesji strony daje wiersz `info:` z decyzji planu (pierwszy przegląd, Blind 1); w próbie 2 obie strony miały własne sesje (`fg=1/1`, `bg=k/k`). A12: zgodność z logiem powtarza część asercji miksera, ale nie daje fałszywego przejścia; usunięcie to zmiana planu bez zysku. A13: selftest ma teraz exe niewspółdzielony z tonami i odcisza dziecko w `finally`. E6: pozostałe wyjątki w `finally` (poza usuwaniem profilu) są w `try`; reszta to ta sama klasa co w `check-moonlight-return.ps1`. E13 (twierdzenie: dozwolone ostrzeżenia): lista jest dziś ta sama co w `check-netflix-playback.ps1` (`appIconMissing`); wspólne źródło to zmiana modułu, którego plan zabrania.

**Zmiany.** `tools/audio-probe/Program.cs`: polecenie `set-mute --pid N --mute true|false` (flaga `ISimpleAudioVolume` sesji procesu N, exit 1 bez sesji). `tools/check-audio-tiles.ps1`: jak w triażu; `.DESCRIPTION` zaktualizowany. Bez zmian w `src/` i `web/`. Zmieniony `tools/check-*` (`check-audio-tiles.ps1`), więc E2E trzeba powtórzyć na końcowym HEAD; oczekiwanie: każdy ton tła z wpisem `audioSessionMuted {rootPid, pid}` i `firstSeenMuted` zwykle `false` (rzeczywiste czasy wyciszenia zamiast 0 ms). Przy odciszeniu tonu tła tuż przed zabiciem produkt może zdążyć zapisać `audioSessionOverridden` (poziom info); to nie jest problem kontroli.

**Weryfikacja (UM760, bez przebiegu na żywo i bez konta).**
- `dotnet build tools/audio-probe/audio-probe.csproj -c Release`, `dotnet build tools/sdl-app-standin/sdl-app-standin.csproj -c Release`: po 0 ostrzeżeń, 0 błędów.
- `audio-probe selftest`: exit 0 (`set mute=True by flag ... muted=True`, potem `False`). AC 2 na kopii `tone-review.exe`: `spawn-tone --parent $PID` → `ParentProcessId` = pid powłoki, `sessions --roots $PID` → `root` = ten pid, `muted:false`, `method:simple`; `set-mute true` → odczyt `True`, `set-mute false` → `False`; `set-mute --pid 99999999` i bez `--mute`: `{error}`, exit 1.
- `check-audio-tiles.ps1 -SelfTest`: 65 przypadków, 0 porażek, exit 0 w Windows PowerShell 5.1 i w pwsh.
- `workflow.merge_checks`: `dotnet test` 4197 testów, 0 niepowodzeń, 1 pominięty (opt-in), DW-301 nie wystąpił; `check-checks-module.ps1` i `check-run-entries.ps1` exit 0 w 5.1 i pwsh. Pozostałe pozycje nie dotyczą (brak zmian w `web/`, `tools/check-netflix-dpad*`, `check-netflix-pause.ps1`, `check-home-s10.ps1`).
- `verify` wpisu 11 w części bez przebiegu na żywo: jak wyżej; przebieg `check-audio-tiles.ps1` na żywo należy do powtórzonego E2E (brief).
