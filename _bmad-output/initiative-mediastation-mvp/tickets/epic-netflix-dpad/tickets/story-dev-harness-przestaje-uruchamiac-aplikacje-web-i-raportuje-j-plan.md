---
title: 'Dev harness przestaje uruchamiać aplikacje `web` i raportuje jedno wyjście na proces'
type: 'refactor'
ticket: '5'
created: '2026-10-31'
status: done
baseline_revision: 'b0b0b207224c1b4350e777971cd8e4591456035c'
route: 'full'
route_source: 'auto'
risk: 'medium'
review: 'thorough'
review_source: 'pinned'
lenses_ran: ['blind-hunter','edge-case-hunter','verification-gap','intent-alignment']
review_loop_iteration: 0
followup_review_recommended: false
context: []
warnings: ['oversized']
deferred:
  - summary: >-
      Przebieg S10 `tools/check-home-s10.ps1` z `-InjectHome` nie może przejść na celu `edge`, a skrypt o tym nie uprzedza.
    evidence: |-
      `-InjectHome -Targets edge` daje `shell hung: 0/4` i `edge press N: no action`, a `shell on top: 4/4`, także na `b041c5d` sprzed tej story (`0/1`). W logu jest `foregroundGate {managed:false}`: bramka AD-8 (`4ac49cf`, story 3.16) nie zamienia klawisza z klawiatury nad obcym oknem w `action home`, a `-InjectHome` to `VK_HOME` przez `SendInput`. `InputPolicy` wyjmuje spod bramki tylko Home z urządzenia `remote`, więc prawdziwego przypadku „fokus ukradło inne okno” ze Success signal nie da się tu sprawdzić bez pilota. Domyślne `-Targets` zawierają też `moonlight` i `desktop` nad obcymi oknami; tych przebiegów S10 nie uruchamiano. Do decyzji: przepisać te cele na urządzenie `remote` albo je usunąć; do czasu decyzji następny czytelnik uzna tę porażkę za regresję. Home z pilota nad obcym oknem sprawdza odbiór epiki na UM760.
    location: >-
      tools/check-home-s10.ps1 (Targets, Measure-Press)
    severity: medium
  - summary: >-
      Zrzuty `Save-Evidence` w `check-browserhost-*` łapią przy skalowaniu 200% tylko lewą górną ćwiartkę ekranu.
    evidence: |-
      UM760 ma 3840x2160 przy skali 200%, a proces skryptu widzi 1920x1080: `re-entry-3.png` pokazuje przyciętą stronę, choć Win32 zgłasza okno `0,0,1920,1080` pokrywające monitor. Plik z pierwszego przebiegu tracera (`browserhost-tracer-evidence-20261029-152754`) ma ten sam rozmiar, więc nie jest to skutek tej story. Werdykty opierają się na geometrii z Win32, nie na zrzucie, ale zrzut nie dowodzi, że prawa i dolna część ekranu są poprawne.
    location: >-
      tools/check-browserhost-tracer.ps1 (Save-Evidence)
    severity: low
---

<intent-contract>

## Intent

**Problem:** Przy `MEDIASTATION_DEV_HARNESS=1` kafelek `web` idzie przez dev harness, więc strona nie ma PageRuntime i D-pad nie miałby dokąd pójść. `Stop` w `DevHarnessHostPort` zawsze wysyła `ProcessExited`, także po raporcie watchera, więc restart może dostać drugi fakt i wejść w `Failed` (DW-58, wynik jak w DW-3).

**Approach:** Wybór hosta staje się czystą funkcją, a `web` zawsze dostaje `BrowserHost`. Harness zostaje wyłącznie dla `moonlight`, a jego gałąź `web` znika z kodu i testów. `Stop` przejmuje regułę jednego wyjścia z `BrowserHost`. Skrypty używające harnessu dla `web` przechodzą na BrowserHost albo znikają z zapisanym powodem.

## Boundaries & Constraints

**Always:** Zmienna włącza harness tylko dokładnie dla `1` (`IsEnabled` bez zmian). Bez zmiennej `moonlight` dostaje `MissingHostPort`, jak dziś. Harness nigdy sam nie wynosi okna (AD-14, AD-15). Żaden wyjątek nie przechodzi przez granicę portu (AD-4). Dla każdego procesu sesji harness zgłasza najwyżej jedno `ProcessExited`, a decyzja i wysłanie zapadają pod `_gate`. Żywe kontrole czekają na zwolnienie `%LOCALAPPDATA%\MediaStation\pause-measure\foreground.lock`, a skrypty przywracają `apps.json` w `finally`.

**Never:** Bez zmian w `src/MediaStation.Core` i w `web/`. Bez zmian zachowania `BrowserHost`, poza ewentualnym wyniesieniem wspólnego typu, jeśli wymaga tego build. Bez `MEDIASTATION_HARNESS_URL` i bez profilu przeglądarki w harnessie. Nie zastępuje `moonlight` natywnym hostem (epic-moonlight-native). Cel `edge` w przebiegu S10 (bez `-Restore`) zostaje: otwiera zwykłe okno Edge i nie używa harnessu.

## I/O & Edge-Case Matrix

| Scenariusz | Stan | Oczekiwane | Obsługa błędów |
|---|---|---|---|
| `web`, zmienna `1` | `HostSelection.For(Web, "1")` | `Browser`; w logu `browserHostEnabled`, bez `devHarnessEnabled` typu `Web` | brak |
| `moonlight`, zmienna `1` | `For(Moonlight, "1")` | `DevHarness`; `devHarnessEnabled{type:Moonlight}` | brak |
| `moonlight`, bez zmiennej lub inna wartość | `For(Moonlight, null / "0" / "true")` | `Missing` | brak |
| `native`, zmienna `1` | `For(Native, "1")` | `Missing` | brak |
| Watcher zgłosił wyjście, potem `Stop` | proces sam się zakończył | jedno `ProcessExited` (watcher), `Stop` wysyła samo `CommandCompleted`, wpis `exitAlreadyReported` | brak |
| `Stop` żywej sesji | proces żyje, kończy się w `Stop` | jedno `ProcessExited` (ze `Stop`), watcher milczy, potem `CommandCompleted` | brak |
| `Stop` bez sesji i bez raportu | nic nie działa | `ProcessExited` i `CommandCompleted`, jak dziś i jak w `BrowserHost` | brak |
| Raport, nowy start, `Stop` | flaga z poprzedniego procesu | flaga skasowana przy nowej sesji, `Stop` nowego procesu wysyła jedno `ProcessExited` | brak |
| Adopcja przez `Probe`, wyjście, `Stop` | sesja adoptowana | ta sama reguła: jedno `ProcessExited` | `OpenProcess` zwraca `null`: pomija kandydata |
| Wyścig watchera ze `Stop` | proces kończy się w czasie `StopSession` | dokładnie jedno `ProcessExited`, przed `CommandCompleted` | brak |

</intent-contract>

## Code Map

- `src/MediaStation.App/CompositionRoot.cs:239-245, 353-420` -- `hosts`, `CreateWebHost` (dziś czyta zmienną), `CreateHarnessHost` (filtruje po typie). Dostawca `ProcessCommandLines.HarnessApps` służy też `BrowserHost` i zostaje.
- `src/MediaStation.App/Hosts/DevHarness/DevHarnessHostPort.cs` -- `StopCore:126`, `WatchExit:418`, `StopSession:734`, gałęzie `web` w `ProbeCore`, `StartCore`, `TryAdoptRunningProfile`, `LaunchWebHandoff`, `LogStage`, `WaitForWindow`.
- `src/MediaStation.App/Hosts/DevHarness/HarnessBrowser.cs`, `HarnessLaunch.cs` -- do usunięcia; `EnvVarName` i `IsEnabled` przechodzą do `HostSelection`. `HarnessWait.cs` i `HarnessMoonlight.cs` zostają.
- `src/MediaStation.App/Hosts/Browser/BrowserHost.Stop.cs` -- wzorzec reguły: `_exitsReported`, flaga sesji, `exitAlreadyReported`. `BrowserHost.Launch.cs:61` i `BrowserHost.Probe.cs:125` kasują flagę przy nowej sesji.
- `src/MediaStation.App/Hosts/Browser/BrowserHost.cs:14-37` -- `IBrowserProcess`, do użycia w seamie harnessu; `BrowserProcess.cs` ma `ProcessBrowserProcess` i `BrowserPlatform.OpenProcess` (niepodlinkowane do testów, więc tylko w `CompositionRoot`).
- `tests/MediaStation.Core.Tests/MediaStation.Core.Tests.csproj:73-76` -- linki plików App; projekt testów to `net10.0`.
- `tests/MediaStation.Core.Tests/DevHarnessTests.cs`, `BrowserProfileMatchTests.cs:40,65` -- używają `HarnessBrowser` i `HarnessLaunch`. `SafeDiagnosticUrl`, `ExecutableCandidates` i `ResolveExecutable` mają testy tylko przez te wrappery, więc przenieść je na `BrowserLaunch`, nie kasować.
- `tools/check-home-s10.ps1` -- `Invoke-RestoreTarget:1258-1441` ustawia zmienną; opis `.NOTES:54-62`; komentarz `:495` wskazuje `check-web-start`.
- `tools/check-browserhost-tracer.ps1:200` -- kafelek z zaszytym `category = 'video'`.
- `tools/check-moonlight-return.ps1:78,212-300` -- zostaje na harnessie; dodać asercję `devHarnessEnabled`.
- `tools/check-browserhost-{adopt,errors,reconnect,reload,restart,tracer}.ps1`, `tools/check-netflix-preflight.ps1:9` -- martwe wzmianki o `MEDIASTATION_HARNESS_URL`.
- Nie zmieniać: `check-browserhost-e2e.ps1` (wiersz `devHarnessEnabled` to dane asercji), historycznych dokumentów w `_bmad-output`, plików ticketów.

## Tasks & Acceptance

**Execution:**
- [x] `src/MediaStation.App/Hosts/HostSelection.cs` -- nowy `internal enum HostChoice { Browser, DevHarness, Missing }` i `static HostSelection` z `DevHarnessEnvVar`, `IsEnabled(string?)` (ta sama reguła) i `For(AppType, string? harnessValue)` -- czysta decyzja testowana bez WPF.
- [x] `src/MediaStation.App/CompositionRoot.cs` -- buduje `hosts` z `HostSelection.For` dla każdej wartości `AppType`; `CreateWebHost` bez czytania zmiennej; `CreateHarnessHost` tylko dla `moonlight` -- test ma pilnować kodu, który naprawdę wybiera host.
- [x] `src/MediaStation.App/Hosts/DevHarness/DevHarnessHostPort.cs` -- usuwa gałąź `web`; `IReadOnlyDictionary<string, MoonlightApp>`; seamy `Func<ProcessStartInfo, IBrowserProcess?> startProcess`, `Func<int, IBrowserProcess?> openProcess`, `Func<string?> moonlightExe` zamiast `Process` i `File.Exists`; reguła jednego wyjścia z tabeli; bez `profilesDir` -- DW-58 i test na porcie.
- [x] `src/MediaStation.App/Hosts/DevHarness/HarnessBrowser.cs`, `HarnessLaunch.cs` -- usunąć -- wycofanie gałęzi `web`.
- [x] `tests/MediaStation.Core.Tests/MediaStation.Core.Tests.csproj` -- zdjąć linki usuniętych plików, dodać `HostSelection.cs` i `DevHarnessHostPort.cs`.
- [x] `tests/MediaStation.Core.Tests/HostSelectionTests.cs` -- wiersze wyboru hosta z tabeli, w tym `Harness_is_enabled_only_by_one`.
- [x] `tests/MediaStation.Core.Tests/DevHarnessHostPortTests.cs` -- wiersze `Stop` z tabeli przez `IAppHostPort` z fałszywym procesem, oknem i `ILog`; asercja kolejności `ProcessExited` przed `CommandCompleted` i ich liczby po ustaniu pracy w tle.
- [x] `tests/MediaStation.Core.Tests/DevHarnessTests.cs`, `BrowserProfileMatchTests.cs` -- usuwa testy gałęzi `web` i wrapperów; przenosi unikalne przypadki na `BrowserLaunch`; testy Moonlighta używają `HarnessMoonlight` bezpośrednio.
- [x] `tools/check-home-s10.ps1` -- `-Restore` dalej ustawia zmienną dla każdego celu, bo `web` ma wtedy iść przez BrowserHost; nowa czysta `Get-RestoreHostProblems -Target -AppId -Entries` (`web`: `browserHostEnabled`, `appLaunch.src=browser`, `cdpConnected`, brak `devHarnessEnabled{type:Web}`; `moonlight`: jedno `devHarnessEnabled{type:Moonlight}`, `appLaunch.src=host`), wywołana po naciśnięciach i pokryta w `-SelfTest`; opis i komentarz `:495` zaktualizowane.
- [x] `tools/check-browserhost-tracer.ps1` -- parametr `-Category` (`video` domyślnie, `audio`, `game`) w generowanym kafelku -- zachowuje żywy dowód DW-48 po `check-web-start`.
- [x] `tools/check-web-start.ps1` -- usunąć -- bada przekazanie i adopcję harnessu (`adopted=true`, `MEDIASTATION_HARNESS_URL`), których już nie ma; start i Home ma `check-browserhost-tracer`, adopcję `check-browserhost-adopt`, Home i powrót przez kafelek `check-home-s10 -Restore`, a `-Category game` `check-browserhost-tracer -Category game`.
- [x] `tools/check-moonlight-return.ps1` -- asercja: dokładnie jedno `devHarnessEnabled`, `type=Moonlight`.
- [x] `tools/check-browserhost-{adopt,errors,reconnect,reload,restart,tracer}.ps1`, `tools/check-netflix-preflight.ps1` -- usunąć wzmianki o `MEDIASTATION_HARNESS_URL`.
- [x] `_bmad-output/initiative-mediastation-mvp/deferred-work.md` -- DW-58: `status: done 2026-10-31` i `resolution` z dowodami, jak DW-56 przy story 7.3.

**Acceptance Criteria:**
- Given opublikowana aplikacja z `MEDIASTATION_DEV_HARNESS=1` i jednym kafelkiem `web`, when OK na kafelku, then przeglądarka startuje z `--remote-debugging-port`, a log tego przebiegu ma `browserHostEnabled`, `appLaunch` ze `src=browser` i `cdpConnected`, a nie ma `devHarnessEnabled{type:Web}`.
- Given ten przebieg na Edge, when Home `-Presses` razy, a po każdym powrocie przez kafelek ponownie Home, then OS pokazuje shell na pierwszym planie, a okno Edge jest zminimalizowane i widoczne, bez nowego okna przeglądarki.
- Given cel `chrome` w `-Restore`, when przebieg się kończy, then przechodzi tak samo jak `edge` albo plan zapisuje powód, dla którego cel znika.
- Given `MEDIASTATION_DEV_HARNESS=1`, kafelek `moonlight` i osiągalny Sunshine, when `tools/check-moonlight-return.ps1`, then przechodzi z jednym `devHarnessEnabled{type:Moonlight}`, a przy niedostępnym hoście plan ma nie dotyczy z powodem.
- Given drzewo po zmianie, when szukam `tools/check-web-start.ps1` i `MEDIASTATION_HARNESS_URL` w `src` i `tools`, then ich nie ma, a powód usunięcia skryptu jest w Implementation Notes.
- Given kafelek tylko w kategorii `game`, when `tools/check-browserhost-tracer.ps1 -Category game`, then OK startuje aplikację.

## Implementation Notes

Maszyna: UM760 (`MEDIASTATION`, `F7BSI`, `EliteMini Series`), odczyt poleceniem z `AGENTS.md` 2026-10-31. Przed każdą żywą kontrolą `foreground.lock` nie istniał. Po przebiegach: `apps.json` niezmieniony (czas zapisu 2026-10-28), brak `apps.json.restore-bak`, żaden MediaStation ani Moonlight nie działa, okno Edge otwarte przez S10 zamknięte.

**Niespełnione polecenie z Verification.** `tools/check-home-s10.ps1 -InjectHome -Targets edge` kończy się kodem 1: `shell hung: 0/4`, `shell on top: 4/4`, powód `edge press N: no action`. To nie skutek tej zmiany. Ten sam przebieg na wcześniejszym buildzie (`b041c5d`, publikacja z głównego checkoutu, przodek baseline, `-Presses 1 -SkipShellTopPass`) daje `0/1` i ten sam powód. W logu obu buildów jest `foregroundGate {managed:false}` dla zwykłego okna Edge: bramka AD-8 (`4ac49cf`, story 3.16) celowo nie zamienia klawisza nad obcym oknem w `action home`. Cel `edge` przebiegu S10 oczekuje więc zachowania sprzed bramki. Plan każe ten cel zostawić, więc nie zmieniałem ani skryptu, ani produktu. Do decyzji: usunąć albo przepisać cel `edge` w S10 (także domyślne `moonlight` i `desktop` mierzą obce okna; tych nie uruchamiałem w S10). Przebieg trwa około 11 minut, bo każdy odczyt logu to około 25 s, więc szedł w tle; pierwsza próba padła na limicie narzędzia przy `shell-top #4`, bez pozostałości.

**Powód usunięcia `tools/check-web-start.ps1`.** Skrypt badał przekazanie żądania i adopcję w harnessie (`adopted=true`, `MEDIASTATION_HARNESS_URL`), a tej ścieżki już nie ma. Pokrycie: start i Home ma `check-browserhost-tracer`, adopcję `check-browserhost-adopt`, Home i powrót przez kafelek `check-home-s10 -Restore`, kafelek tylko `game` (DW-48) `check-browserhost-tracer -Category game`.

**Decyzje.** Stop wysyła `ProcessExited` pod `_gate`, razem z odczytem flagi, zgodnie z regułą „decyzja i wysłanie pod `_gate`”. `StartCore` i `StopSession` są asynchroniczne, bo `IBrowserProcess` ma tylko `WaitForExitAsync`. Po zabiciu drzewa harness nie czeka na korzeń, jak dotychczas; czekanie 5 s z BrowserHosta nie było w zakresie. Oczekiwanie w `StopSessionAsync` połyka także `InvalidOperationException` i `Win32Exception`, więc `KillTree` zawsze się wykonuje. `BrowserLaunch.cs` dostał tylko dwa komentarze, które wymieniały dev harness. Przy `MEDIASTATION_DEV_HARNESS=1` kafelek `web` ma w logu także `devHarnessEnabled{type:Moonlight, apps:0}`, bo host `moonlight` powstaje niezależnie od konfiguracji; `Get-RestoreHostProblems` to dopuszcza i pilnuje braku typu `Web`. Drugi start tej samej aplikacji ustawia `Stopping` i `StopRequested` poprzedniej sesji w tej samej sekcji, w której ją zdejmuje, więc wyjście starego procesu nie wysyła `ProcessExited` w trakcie nowego `Starting`. Mapa `HostChoice` na fabryki hostów jest w `HostSelection.BuildHosts`, żeby test sięgał kodu, który naprawdę wybiera host.

**Mutacje** (`DevHarnessHostPortTests`, kod przywrócony po każdej):

| Mutacja | Oblane testy |
|---|---|
| Stop zawsze wysyła `ProcessExited` (`if (false)`) | 5 z 16 |
| Start nie kasuje starego raportu | 1 z 16 |
| Adopcja nie kasuje starego raportu | 1 z 16 |
| Watcher ignoruje `Stopping` | 3 z 16 |
| Stop nie czyta flagi sesji (wyścig) | `A_process_exiting_during_stop_gives_exactly_one_exit_before_command_completed` |

**Poprawki po przeglądzie (UM760, 2026-10-31).** Doszły testy portu: drugi start nad żywą sesją, Stop w czekaniu na okno, wyjście procesu przed oknem, `startProcess` zwraca `null`, rzucające oczekiwanie w Stopie, oraz asercje `HarnessMoonlight.Apply`. `Get-RestoreHostProblems` wymaga dla `web` także `pageHello` kafelka. `check-browserhost-tracer.ps1` ma 3 cykle powrotu (`re-entry`, geometria równa `after-start`, `coversMonitor`, potem Home) i kategorię w rekordzie `runtime` oraz w wierszu PASS. Uruchomione po tych zmianach: `DevHarnessHostPortTests` i `HostSelectionTests` 40/40, `check-home-s10.ps1 -SelfTest` kod 0, `check-browserhost-tracer.ps1 -AppId restore-game -Category game` kod 0 (dowody `%LOCALAPPDATA%\MediaStation\logs\browserhost-tracer-evidence-20261031-095708`, na publikacji sprzed tych poprawek, ścieżka `web` bez zmian). Tabela niżej pochodzi z przebiegu sprzed poprawek; pełną weryfikację powtarza sesja nadrzędna.

**Komendy (UM760, 2026-10-31).**

| Polecenie | Wynik |
|---|---|
| `dotnet build MediaStation.slnx -c Release` | 0 ostrzeżeń, 0 błędów |
| `dotnet test MediaStation.slnx -c Release --no-build` | 1734 przechodzi, 0 pominiętych |
| `npm test` w `web/` | 182 przechodzi, bez zmian |
| `dotnet publish src/MediaStation.App -c Release -r win-x64 --self-contained` | kod 0 |
| `check-home-s10.ps1 -SelfTest` | kod 0 |
| `check-home-s10.ps1 -Restore -InjectHome -Targets edge` | kod 0, `edge: 4/4`, kontrola hosta bez uwag |
| `check-home-s10.ps1 -Restore -InjectHome -Targets chrome` | kod 0, `chrome: 4/4`, cel zostaje |
| `check-home-s10.ps1 -InjectHome -Targets edge` | **kod 1**, patrz wyżej |
| `check-moonlight-return.ps1 -MoonlightHost alder` | kod 0, 4/4 cykle, `devHarnessEnabled=Moonlight`, jedno połączenie RTSP |
| `check-browserhost-tracer.ps1 -AppId restore-game -Category game` | kod 0 |
| `git diff --stat b0b0b20 -- web src/MediaStation.Core` | pusto |
| poza planem: `check-home-s10.ps1 -Restore -InjectHome -Targets moonlight,desktop -MoonlightHost alder` | kod 0, `moonlight: 4/4`, `desktop: 4/4` |

Wyszukiwanie `tools/check-web-start.ps1` i `MEDIASTATION_HARNESS_URL` w `src` i `tools` (bez `bin` i `obj`): brak trafień. Testy `Restore` po ostatniej publikacji nie były powtarzane; od przebiegów zmieniły się tylko komentarze w `BrowserLaunch.cs`.

Zrzuty: `%LOCALAPPDATA%\MediaStation\logs\browserhost-tracer-evidence-20261031-090913`, `%LOCALAPPDATA%\MediaStation\logs\moonlight-return-20261031-090803`. Log S10: `%LOCALAPPDATA%\MediaStation\logs\check-home-s10-*.log` z 2026-10-31. TV nie dotyczy tego wpisu, sprawdza go odbiór epiki.

**Weryfikacja końcowa sesji nadrzędnej, po poprawkach z przeglądu (UM760, 2026-10-31, świeża publikacja).** Ta tabela zastępuje wcześniejszą. Przed żywymi kontrolami `foreground.lock` nie istniał.

| Polecenie | Wynik |
|---|---|
| `dotnet build MediaStation.slnx -c Release` | 0 ostrzeżeń, 0 błędów |
| `dotnet test MediaStation.slnx -c Release --no-build` | 1743 przechodzi, 0 pominiętych |
| `npm test` w `web/` | 182 przechodzi |
| `dotnet publish src/MediaStation.App -c Release -r win-x64 --self-contained` | kod 0 |
| `check-home-s10.ps1 -SelfTest` | kod 0 |
| `check-home-s10.ps1 -Restore -InjectHome -MoonlightHost alder` | kod 0; `edge`, `chrome`, `moonlight`, `desktop` po 4/4; kontrola hosta (z `pageHello`) bez uwag; log `check-home-s10-20261031-100010.log` |
| `check-moonlight-return.ps1 -MoonlightHost alder` | kod 0, 4/4 cykle, `devHarnessEnabled=Moonlight`, jedno połączenie RTSP; `moonlight-return-20261031-101709` |
| `check-browserhost-tracer.ps1 -AppId restore-game -Category game` | kod 0, 3 cykle `re-entry` z geometrią równą `after-start`, `Category: game`; `browserhost-tracer-evidence-20261031-102311` |
| `check-browserhost-e2e.ps1` (tracer, reconnect, errors, adopt, restart) | kod 0, 5 faz, 11 pass / 0 fail, izolacja ok; `browserhost-e2e-20261031-101816` |
| `check-browserhost-e2e.ps1 -SelfTest` | kod 0 |
| `check-browserhost-reload.ps1` | kod 0, PASS; `browserhost-reload-evidence-20261031-102121` |
| `check-netflix-preflight.ps1 -SelfTest` | kod 0; zmienił się tylko komentarz, żywy przebieg wymaga potwierdzenia dźwięku przez operatora, więc nie dotyczy |
| `check-home-s10.ps1 -InjectHome -Targets edge` | nie dotyczy tej story, powód w Verification i `deferred`; kod 1 także przed zmianą |
| `git diff --stat b0b0b20 -- web src/MediaStation.Core` | pusto |
| wyszukiwanie `check-web-start` i `MEDIASTATION_HARNESS_URL` w `src` i `tools` | brak trafień |

Wszystkie ścieżki dowodów leżą w `%LOCALAPPDATA%\MediaStation\logs\`. Pierwszy przebieg tracera `game` padł po 0 s na `Get-FileHash`, bo launcher sesji przekazał Windows PowerShell `PSModulePath` z pwsh; to wada launchera, po ustawieniu czystej zmiennej przeszedł bez zmian w skrypcie. Sprzątanie: `apps.json` niezmieniony (czas zapisu 2026-10-28), brak `apps.json.restore-bak`, brak działających MediaStation, Moonlight i przeglądarek z profilami testowymi. `profiles\restore-*` zostają na dysku, jak po wcześniejszych przebiegach `-Restore`.

**Żywa próba DW-58 na prawdziwym procesie (jednorazowa, skrypt poza repo).** Harness, kafelek `moonlight` na `alder`, zabicie drzewa Moonlighta, potem AppMenu i „Uruchom ponownie”. Wynik: kod 0, `processExited=1`, `exitAlreadyReported=1`, `appWindowAttached=2` (`rootPid` 15892, potem 12680), stany `foreground>failed` (ProcessExited), `failed>stopping` (RestartApp), `stopping>starting` (CommandCompleted), `starting>foreground`, czyli restart nie wpada w `Failed`. Ostrzeżenia w logu: tylko `appIconMissing` i `devHarnessEnabled`.

**Uzupełnienie powodu usunięcia `tools/check-web-start.ps1`.** Skrypt porównywał też geometrię przy powrotach. Przechodzi to do `check-browserhost-tracer` (`re-entry`: prostokąt okna i monitora, `coversMonitor`, który obejmuje też pasek zadań). Nie przechodzi częstotliwość z `EnumDisplaySettings`: na UM760 i tak była niedostępna (DW-59), więc zostaje przy odbiorze epiki.

**Uzupełnienie do „Niespełnione polecenie”.** Ten przebieg nie jest wymaganiem ticketu: dowodem Home nad Edge jest `-Restore`, a powód „nie dotyczy” jest w Verification. Powód jest węższy, niż mówi wcześniejszy akapit: bramka dotyczy klawiatury i `-InjectHome`, a Home z urządzenia `remote` jest spod niej wyjęty.

## Plan Change Log

## Review Triage Log

### 2026-10-31 — Review pass
- verdicts: 30 findings — high 0, medium 15, low 14, false 1, maybe-false 0
- findings:
  - `[low]` `[patch]` Blind: drugi start zdejmuje poprzednią sesję przed ustawieniem `Stopping`, więc wyjście starego procesu mogło dać `ProcessExited` w nowym `Starting` — sprzed zmiany i wąskie, ale to skutek z DW-58, a poprawka jest bezpośrednia: flagi ustawiane w tej samej sekcji `_gate`.
  - `[low]` `[reject]` Blind: Verification wskazuje `deferred`, a lista jest pusta — poprawka to edycja planu tej budowy; sam problem S10 ma wpis `deferred` z wierszy niżej.
  - `[medium]` `[defer]` Blind: domyślny przebieg S10 ma udokumentowaną porażkę, a skrypt nie uprzedza — sprawdzone w logu (`foregroundGate {managed:false}`), także przed zmianą; wpis w `deferred`.
  - `[low]` `[reject]` Blind: zmiana polecenia z Verification bez wpisu w Change Log i niezgodność z notatkami — poprawka to edycja planu; notatki dostały uzupełnienie, a Change Log służy pętli `bad_plan`.
  - `[medium]` `[patch]` Blind: usunięcie `check-web-start.ps1` gubi asercje geometrii przy powrotach — grep potwierdza brak takiej asercji gdzie indziej; tracer dostał 3 cykle `re-entry`, a powód usunięcia uzupełniony.
  - `[low]` `[reject]` Blind: wyjątek przy zamykaniu poprzedniej sesji zostawia pustą sesję — wymaga `AggregateException` z `Kill` przy drugim starcie nad żywą sesją, zachowanie sprzed zmiany; mało prawdopodobne, a poprawka to dodatkowa obsługa błędów.
  - `[low]` `[patch]` Blind: ścieżka błędu w Stopie bez testu i bez dalszego ciągu — ta sama przyczyna co zawężony `catch`; poszerzony `catch` i test `ThrowOnTimedWait`.
  - `[medium]` `[patch]` Blind: test portu pomija przepisane gałęzie Start — dodane testy drugiego startu, Stopu w czekaniu, wyjścia przed oknem i `null` ze startu.
  - `[low]` `[reject]` Blind: test wyścigu zależy od czasu, a brak nadmiarowego faktu sprawdzają stałe pauzy — mutacja `Stop nie czyta flagi` go oblewa; deterministyczny przeplot wymagałby dodatkowego seamu w kodzie produkcyjnym.
  - `[low]` `[reject]` Blind: przykład `-Category game` zostawia `profiles\restore-game` — jak `profiles\restore-*` z `-Restore`, tylko na maszynie deweloperskiej; sprzątanie to dodatkowa logika w skrypcie.
  - `[low]` `[patch]` Blind: wynik tracera nie mówi, jaka kategoria szła — kategoria dopisana do rekordu `runtime` i wiersza PASS.
  - `[low]` `[reject]` Blind: uchwytów procesu z `IBrowserProcess` nie da się zwolnić — stary harness też ich nie zwalniał, to host deweloperski z kilkoma uchwytami; poprawka zmienia interfejs współdzielony z BrowserHost.
  - `[low]` `[patch]` Edge: drugi start, `previous` bez `Stopping` w sekcji zdjęcia — ten sam defekt co pierwszy wiersz; ta sama poprawka.
  - `[low]` `[reject]` Edge: rzut z `StopSessionAsync(previous)` zostawia sesję bez procesu — ten sam przypadek co wiersz Blind o pustej sesji; ten sam powód.
  - `[low]` `[patch]` Edge: `WaitForExitAsync` z innym wyjątkiem omija `KillTree` — usunięty przez tę zmianę guard potwierdzony w diffie; `catch` przywrócony dla `InvalidOperationException` i `Win32Exception`.
  - `[medium]` `[patch]` Edge: po usunięciu skryptu regresje geometrii przy powrocie przechodzą niezauważone — ten sam defekt co wiersz Blind; ta sama poprawka, sprawdzona żywo.
  - `[medium]` `[defer]` Edge: `check-home-s10 -InjectHome -Targets edge` zostaje czerwony bez właściciela — wpis w `deferred`, który trafia do ledgera przez pętlę.
  - `[medium]` `[patch]` Verification: drugi Start nad żywą sesją nie idzie przez port — test `A_second_start...` z zamknięciem pierwszego procesu i jednym wyjściem drugiego.
  - `[medium]` `[patch]` Verification: Stop w trakcie Startu bez testu portu — test z `stoppedDuringStart`.
  - `[medium]` `[patch]` Verification: wyjście procesu przed oknem bez testu portu — test z `windowTimeout`, `exited:true` i późniejszym Stopem.
  - `[low]` `[patch]` Verification: kontrakt katalogu roboczego i środowiska Moonlighta nie ma asercji na porcie — asercje `WorkingDirectory` i braku `MEDIASTATION_*` w teście startu.
  - `[medium]` `[patch]` Verification: mapa hostów w `CompositionRoot` poza testami — mapa w `HostSelection.BuildHosts`, testy wszystkich typów i niewołanych fabryk.
  - `[low]` `[patch]` Verification (inne): `StopSessionAsync` łapie tylko `OperationCanceledException` — ten sam defekt co wiersz Edge; ta sama poprawka.
  - `[medium]` `[defer]` Verification (inne): decyzja o celu S10 nie ma wpisu mimo odwołania w planie — ten sam wpis w `deferred`.
  - `[medium]` `[defer]` Intent: zwykły cel S10 `edge` wychodzi na kod 1, a powód „oczekuje zachowania sprzed bramki” jest za szeroki — `InputPolicy` wyjmuje spod bramki Home z `remote`; wpis w `deferred` i uzupełnienie notatek mają węższy powód, a przypadek z pilotem idzie do odbioru epiki.
  - `[medium]` `[patch]` Intent: PageRuntime przy ustawionej zmiennej wynika z routingu, nie z obserwacji — `Get-RestoreHostProblems` wymaga `pageHello` kafelka; `-Restore` przeszedł z tym warunkiem na trzech celach `web`.
  - `[medium]` `[patch]` Intent: `dotnet test` nie sięga mapy wyboru hosta — ten sam defekt co wiersz Verification; ta sama poprawka.
  - `[medium]` `[patch]` Intent: tylko 3 z 9 zmienionych skryptów mają wynik przebiegu — uruchomione `check-browserhost-e2e.ps1` (adopt, errors, reconnect, restart, tracer), `check-browserhost-reload.ps1` i `check-netflix-preflight.ps1 -SelfTest`; wyniki w tabeli końcowej.
  - `[medium]` `[patch]` Intent: reguła jednego wyjścia sprawdzona tylko na fałszywym procesie i bez Orchestratora — żywa próba na prawdziwym Moonlighcie przez Orchestrator: jedno `ProcessExited`, `exitAlreadyReported`, restart do `foreground`.
  - `[false]` `[reject]` Intent: zakres szerszy niż brzmienie ticketu (seamy, async `Stop`) — audytor sam uznaje to za zgodne z intencją, a bez seamów nie ma testu `Stop` na porcie, którego wymaga ticket, więc złego skutku nie ma.

## Design Notes

**Reguła wyjścia (wzór `BrowserHost.Stop.cs`).** Watcher pod `_gate`: jeśli `session.Stopping`, kończy. Inaczej ustawia `session.ExitReported`, a gdy sesja jest bieżąca, zdejmuje ją i dodaje `appId` do `_exitsReported`; loguje i wysyła `ProcessExited`. `Stop` pod `_gate` zdejmuje sesję i flagę z `_exitsReported`, potem `StopSession`, który ustawia `Stopping` pod `_gate`, i pod `_gate` czyta `session.ExitReported`. `ProcessExited` wysyła tylko bez raportu. Nowa sesja (start, adopcja) kasuje flagę aplikacji, żeby stary raport nie uciszył kolejnego procesu.

**Dlaczego `IBrowserProcess`.** Interfejs ma dokładnie potrzebne operacje, jest już podlinkowany do testów, a `ProcessBrowserProcess` obsługuje zakończony proces. Drugi taki sam interfejs tylko dla harnessu, który i tak zniknie w epic-moonlight-native, byłby duplikatem.

**Dlaczego przebieg `-Restore` ustawia zmienną także dla `web`.** Dzięki temu ten sam przebieg dowodzi Home nad Edge i wyboru hosta na zewnętrznej powierzchni. Ścieżka `web` jest wtedy taka sama jak bez zmiennej, bo `HostSelection` jej nie czyta.

## Verification

Ran on UM760 (`MEDIASTATION`, board `F7BSI`, model `EliteMini Series`), zidentyfikowane 2026-10-31. Sunshine `alder:47989` osiągalny, Moonlight w `C:\Program Files\Moonlight Game Streaming\Moonlight.exe`, Chrome zainstalowany. Wszystkie wyniki trafiają do Implementation Notes.

**Commands:**
- `dotnet build MediaStation.slnx -c Release` -- 0 ostrzeżeń, 0 błędów.
- `dotnet test MediaStation.slnx -c Release --no-build` -- wszystko przechodzi, 0 pominiętych.
- `npm test` w `web/` -- bez zmian liczby przechodzących testów.
- `dotnet publish src/MediaStation.App -c Release -r win-x64 --self-contained` -- kod 0.
- `powershell -NoProfile -ExecutionPolicy Bypass -File tools/check-home-s10.ps1 -SelfTest` -- kod 0.
- `... tools/check-home-s10.ps1 -Restore -InjectHome -Targets edge` -- kod 0, `edge: 4/4`.
- `... tools/check-home-s10.ps1 -Restore -InjectHome -Targets chrome` -- kod 0 albo powód w planie.
- `... tools/check-home-s10.ps1 -InjectHome -Targets edge` (przebieg S10, zwykłe okno Edge) -- nie dotyczy tej story: pierwotne „kod 0” w tym planie było błędne, bo bramka AD-8 (`4ac49cf`, story 3.16) celowo nie zamienia klawisza nad obcym oknem w `action home` (`foregroundGate {managed:false}` w logu), także na `b041c5d` sprzed zmiany. Dowodem Home nad Edge jest cel `edge` w `-Restore`; decyzja o tym celu S10 jest w `deferred`.
- `MEDIASTATION_HARNESS_MOONLIGHT` ustawione, `... tools/check-moonlight-return.ps1 -MoonlightHost alder` -- kod 0 albo nie dotyczy z powodem.
- `... tools/check-browserhost-tracer.ps1 -AppId restore-game -Category game` -- kod 0.
- Przed każdą żywą kontrolą: brak `foreground.lock` albo martwy `pid` w pliku.
- `git diff --stat <baseline_revision> -- web src/MediaStation.Core` -- pusto.

**Manual checks (if no CLI):**
- Ścieżki zrzutów z `check-browserhost-tracer` i `check-moonlight-return` zapisane w Implementation Notes; TV nie dotyczy tego wpisu, sprawdza go odbiór epiki.

## Auto Run Result

Status: built. Maszyna: UM760 (`MEDIASTATION`, `F7BSI`, `EliteMini Series`).

**Co zmieniono.** Kafelek `web` zawsze idzie przez BrowserHost, także z `MEDIASTATION_DEV_HARNESS=1`; harness obsługuje tylko `moonlight`. `Stop` po raporcie watchera loguje `exitAlreadyReported` i wysyła samo `CommandCompleted` (DW-58). Przebieg `-Restore` w `check-home-s10.ps1` dowodzi Home nad Edge i Chrome przez BrowserHost, a `check-web-start.ps1` zniknął z zapisanym powodem.

**Pliki.**
- `src/MediaStation.App/Hosts/HostSelection.cs` -- nowa czysta decyzja i mapa hostów.
- `src/MediaStation.App/CompositionRoot.cs` -- buduje hosty przez `HostSelection.BuildHosts`.
- `src/MediaStation.App/Hosts/DevHarness/DevHarnessHostPort.cs` -- bez gałęzi `web`, seamy procesu, reguła jednego wyjścia.
- `src/MediaStation.App/Hosts/DevHarness/HarnessBrowser.cs`, `HarnessLaunch.cs` -- usunięte.
- `src/MediaStation.App/Hosts/Browser/BrowserLaunch.cs` -- tylko dwa komentarze.
- `tests/MediaStation.Core.Tests/HostSelectionTests.cs`, `DevHarnessHostPortTests.cs` -- nowe testy wyboru hosta i portu.
- `tests/MediaStation.Core.Tests/DevHarnessTests.cs`, `BrowserProfileMatchTests.cs`, `MediaStation.Core.Tests.csproj` -- bez testów `web`, przypadki przeniesione na `BrowserLaunch`, nowe linki.
- `tools/check-home-s10.ps1` -- `Get-RestoreHostProblems` z `pageHello`, opis i `-SelfTest`.
- `tools/check-browserhost-tracer.ps1` -- `-Category` i 3 cykle `re-entry`.
- `tools/check-moonlight-return.ps1` -- asercja jednego `devHarnessEnabled{type:Moonlight}`.
- `tools/check-browserhost-{adopt,errors,reconnect,reload,restart}.ps1`, `tools/check-netflix-preflight.ps1` -- bez `MEDIASTATION_HARNESS_URL`.
- `tools/check-web-start.ps1` -- usunięty.
- `_bmad-output/initiative-mediastation-mvp/deferred-work.md` -- DW-58 zamknięty.

**Przegląd.** 30 ustaleń: 18 wierszy `patch` (po grupowaniu 6 wpisów `medium` i 4 `low`), 4 wiersze `defer` (jeden wpis o S10) i 8 odrzuconych. Odrzucone, z powodami w Triage Log: wskazanie pustego `deferred`, brak wpisu w Change Log, pusta sesja po wyjątku (2 wiersze), czasowy test wyścigu, pozostający profil testowy, uchwyty procesu, zakres szerszy niż brzmienie ticketu (`false`); dwa pierwsze to edycje planu. Do `deferred` trafiły: cel S10 z `-InjectHome` (`medium`) i przycięte zrzuty przy skali 200% (`low`, znalezione przy ocenie zrzutu, nie przez soczewkę).

**Zalecenie kolejnego przeglądu: `false`.** Poprawiono 6 wpisów `medium` i 4 `low`, 0 `high`, ale nie umiem wskazać konkretnego niesprawdzonego ryzyka: poprawki skryptów i ścieżki `web` przeszły żywo na końcowej publikacji, a kod portu ma testy i żywą próbę restartu.

**Weryfikacja.** Tabela końcowa w Implementation Notes: build 0/0, 1743 testy .NET, 182 testy `web`, `-Restore` 4 cele po 4/4, `check-moonlight-return` 4/4, tracer `game`, e2e 11/11, `reload`, próba DW-58 na prawdziwym Moonlighcie. Audyt macierzy: każdy wiersz I/O ma test, który przeszedł (`HostSelectionTests` i `DevHarnessHostPortTests`).

**Ryzyka, które zostają.**
- Home z fizycznego pilota nad obcym oknem nie ma tu dowodu, bo przebieg nie ma pilota. Sprawdza to odbiór epiki na UM760.
- Domyślny przebieg S10 z `-InjectHome` jest czerwony na celu `edge`, także przed tą story; decyzja o tym celu jest w `deferred`.
- Drugi start nad żywą sesją ma tylko test na fałszywym procesie, bo Orchestrator nie wysyła go w zwykłym cyklu.
- Test wyścigu watchera ze `Stop` to 100 powtórzeń, nie wymuszony przeplot.
