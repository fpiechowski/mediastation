---
title: 'Dziennik wyciszeń audio-muted.json: sprzątanie zapamiętanego wyciszenia po awarii i odciszenie przy nieobsłużonym wyjątku (DW-318)'
type: 'feature'
ticket: 3
created: '2026-11-25'
status: 'ready-for-dev'
baseline_revision: '1e6dc17a9b35605811c49cde13ed280d7a29281d'
route: 'full'
route_source: 'pinned'
risk: 'medium'
review: ''
review_source: ''
lenses_ran: []
review_loop_iteration: 0
followup_review_recommended: false
context:
  - '{project-root}/_bmad-output/initiative-mediastation-mvp/architecture-mediastation/architecture-mediastation.md'
warnings: [oversized]
deferred: []
---

<intent-contract>

## Intent

**Problem:** Windows pamięta wyciszenie sesji audio per ścieżka exe, więc awaria MediaStation (zabicie, nieobsłużony wyjątek) zostawia wyciszone `msedge.exe` albo `Moonlight.exe` także poza MediaStation (AD-5, DW-318). Do tego `tools/check-audio-tiles.ps1` przy zamknięciu ocenia tylko istniejące sesje, a dziś pisze w `config\` użytkownika.

**Approach:** AudioRouter prowadzi dziennik `audio-muted.json` w data root (trzy pola na proces, zapis atomowy przy zmianie zbioru wyciszonych procesów). Orchestrator po końcu okna adopcji wysyła nową komendę `ClearStaleAudioMutes`, która odcisza żywe procesy z dziennika spoza drzew z regułą i czyści dziennik. Handlery nieobsłużonego wyjątku dają AudioRouterowi 500 ms na odciszenie drzew z regułą. Przełącznik testowy w zmiennej środowiskowej wywołuje awarię. `check-audio-tiles.ps1` przechodzi na izolowaną instalację i dostaje wiersz `close not applicable` oraz przebieg awarii (`-CrashRecovery`).

## Boundaries & Constraints

**Always:**
- Maszyna: ran on UM760 (`MEDIASTATION`, `F7BSI`, `EliteMini Series`), zidentyfikowana 2026-11-25 w etapie plan. Każdy etap identyfikuje ją ponownie komendą z AGENTS.md i zapisuje w planie.
- Dziennik: plik `<data root>\audio-muted.json` (`DataPaths`, AD-17). Treść to tablica JSON obiektów o dokładnie trzech polach: `pid` (liczba), `startTime` (czas utworzenia procesu, UTC, ISO 8601 `"O"`, z `GetProcessTimes`) i `exe` (pełna ścieżka z `QueryFullProcessImageName`). Nic więcej, także bez opakowania i `schemaVersion` (AD-13). Pusty dziennik to `[]`. Zapis: `audio-muted.json.tmp` z `Flush(true)`, potem `File.Move(tmp, path, overwrite: true)`. Czytelnik nie czyta `.tmp`.
- „Proces wyciszony przez AudioRouter” = pid z co najmniej jedną sesją przypisaną (`_assigned`) do reguły o wartości `muted: true`. Liczy się to, czy AudioRouter sam wywołał `TrySetMute(true)` albo wyzerował kanały, czy zastał sesję wyciszoną: wtedy wyciszenie trzyma reguła (AD-5 „reguła to stan docelowy”).
- Zapis dziennika idzie tylko wtedy, gdy zmienia się zbiór pidów (dodanie albo usunięcie). Skan bez zmiany zbioru niczego nie zapisuje. Identyfikację procesu (start, exe) pobiera się raz, przy dodaniu pidu. Proces, którego nie da się zidentyfikować (umarł, brak dostępu), nie trafia do dziennika.
- Wpisy poprzedniej instancji (stare) zostają w pliku, dopóki ich nie obsłuży sprzątanie: każdy zapis to stare ∪ własne bez duplikatów (pid + `startTime`). Przy zwykłym zamknięciu (`Dispose` silnika) własne wpisy znikają, a stare zostają, jeśli sprzątanie jeszcze nie biegło.
- Sprzątanie (`ClearStaleAudioMutes`, raz na proces): dla każdego starego wpisu: (a) proces żyje (ten sam pid i `startTime` co do tika) i nie ma reguły w swoim drzewie (`AudioRule.Governing` = null), więc każda jego sesja dostaje `TrySetMute(false)`, a kanały wyzerowane wracają na 1.0; wpis `audioStaleMuteCleared {pid, sessions}` (info); (b) proces żyje w drzewie z regułą: bez zmiany, wpis `audioStaleMuteKeptByRule {pid, rootPid}` (info); (c) proces nie żyje albo pid ma inny `startTime`: jeden wpis `audioStaleMuteUnrecoverable {exe}` (warn), bez próby naprawy. Na końcu wpis `audioStaleMuteCleanup {entries, cleared, kept, unrecoverable}` (info, także przy 0), potem dziennik z samymi własnymi wpisami. Sesji spoza dziennika sprzątanie nie dotyka. Zmiany idą z GUID-em kontekstu AudioRoutera.
- Koniec okna adopcji (AD-14) przy starcie: Orchestrator przy pierwszym `OrchestratorStarted` planuje timer na 10 s. Gdy timer upłynie, a któraś aplikacja ma `AdoptionPending` albo czeka opuszczenie (`_leaves`), Orchestrator planuje go ponownie co 1 s. Komenda `ClearStaleAudioMutes` idzie najpóźniej 60 s od startu, także przy czekaniu. Stałe są w czystej klasie `StaleMuteCleanupPolicy` w Core. Komenda idzie dokładnie raz na proces, a drugi `OrchestratorStarted` nie planuje nowego timera.
- Ostatnia szansa: `LastChanceUnmute.Budget = 500 ms` (stała z testem). Odciszenie biegnie na osobnym wątku tła, a wywołujący czeka najwyżej `Budget` i wraca. Działa raz na proces (guard `Interlocked`). Wołają je `DispatcherUnhandledException` (zawsze) i `AppDomain.UnhandledException` (tylko przy `IsTerminating`), po wpisie wyjątku. Wpis to `lastChanceUnmute {outcome: completed|timedOut|failed, elapsedMs}`. Odciszenie samo trafia do kolejki wątku `audio-router` jako wewnętrzne żądanie „odcisz wszystko” (usunięcie wszystkich reguł, skan, aktualizacja dziennika, bez zwalniania backendu). Silnika nie dotyka żaden inny wątek. Bez AudioRoutera (smoke, calibrate, supervise) nic się nie dzieje.
- Przełącznik testowy: zmienna `MEDIASTATION_DEBUG_CRASH` z wartością `dispatcher:<s>` albo `thread:<s>`, gdzie `<s>` to sekundy, liczba dodatnia, invariant. Wartość czyta czysty `DebugCrash.Parse` w Core: zła wartość daje `null` i jest ignorowana. Zmienną czyta tylko tryb główny, raz, po `StartRun`, jak `MEDIASTATION_DEBUG_HANG_UI`. Wpis `debugCrashScheduled {mode, delayMs}` (warn). Po czasie wyjątek `DebugCrashException`: w `dispatcher` przez `Dispatcher.BeginInvoke`, w `thread` na nowym wątku tła. Bez zmiennej nic nie jest planowane. Task Scheduler i supervisor jej nie ustawiają.
- Bezpieczeństwo maszyny (kontrola i każdy etap): nigdy nie instalować do `%LOCALAPPDATA%\Programs\MediaStation`. Zadania tylko własne `MediaStation-Check-<unikat>`. Zabijać tylko procesy spod katalogu kontroli (`Stop-ProcessesUnder`). Nie pisać w `config\`, `profiles\` ani `data\` użytkownika: hash `config\` przed i po, profil Netflixa tylko czytany przez `Copy-NetflixProfile`. Wycisza się tylko ton z kopii exe pod własną nazwą. Prawdziwe `msedge.exe` i `Moonlight.exe` nigdy nie zostają wyciszone.
- Kod, komentarze i wyjście skryptów po angielsku, plan po polsku. Skrypty działają w Windows PowerShell 5.1 i pwsh 7.

**Never:** zmiana magazynu Windows z zapamiętanym wyciszeniem; odciszanie sesji spoza dziennika; zapis dziennika w każdym skanie; pola dziennika poza trzema; ochrona przed twardym zabiciem razem z aplikacją (zaakceptowane ryzyko AD-5); `Handled = true` w `DispatcherUnhandledException`; przełącznik osiągalny bez zmiennej środowiskowej; DW-190/DW-191 (termin i pole `adopted` adopcji); DW-317 (próg czasu reguły w `check-audio-tiles`); odtwarzanie na Netfliksie poza tym, co dziś robi przebieg Netflixa w `check-audio-tiles.ps1`.

## I/O & Edge-Case Matrix

| Scenario | Input / State | Expected Output / Behavior | Error Handling |
|----------|--------------|---------------------------|----------------|
| Wyciszenie | `MuteProcessTree(R)`, w drzewie sesje pidów 11, 12 | dziennik `[{11…},{12…}]`, jeden zapis | — |
| Skan bez zmiany | 5 skanów okresowych, ten sam zbiór | 0 zapisów | — |
| Nowa sesja w wyciszonym drzewie | skan widzi pid 13 | jeden zapis z 13 | — |
| Odciszenie / koniec reguły | `UnmuteProcessTree`, `ForgetProcessTree`, śmierć korzenia, `Dispose` | wpis znika, zapis | — |
| Identyfikacja niemożliwa | `TryGet(pid)` = null | pid poza dziennikiem, bez wyjątku | — |
| Przerwany zapis | wyjątek po pliku `.tmp`, przed `Move` | stary `audio-muted.json` bez zmian | wpis `audioMuteJournalWriteFailed` (warn) raz do następnego udanego zapisu |
| Dziennik nieczytelny | zły JSON, nie-tablica, obiekt bez pola albo z polem więcej, plik zablokowany | stare = puste, następny zapis nadpisuje | `audioMuteJournalUnreadable {reason}` (warn) |
| Brak dziennika | plik nie istnieje | stare = puste, `audioStaleMuteCleanup {entries: 0}` | — |
| Sprzątanie: żywy spoza reguły | wpis pid 21, ten sam start, brak reguły | sesje 21 odciszone, `audioStaleMuteCleared {pid: 21}` | — |
| Sprzątanie: żywy w drzewie z regułą | pid 22 pod adoptowanym korzeniem | bez zmiany, `audioStaleMuteKeptByRule` | — |
| Sprzątanie: martwy / pid ponownie użyty | brak procesu albo inny `startTime` | jeden `audioStaleMuteUnrecoverable {exe}` (warn), żadnego `TrySetMute` | — |
| Sesja obca | wyciszona sesja pidu spoza dziennika | nietknięta | — |
| Okno adopcji | start; `AdoptionPending` albo `_leaves` przy 10 s | ponowienie co 1 s, komenda po zejściu flag; najpóźniej 60 s | późny `TimerElapsed` starego id ignorowany |
| Ostatnia szansa | odciszenie kończy się w 20 ms / wisi 10 s / rzuca | `completed` / `timedOut` w ≤ 500 ms (+ tolerancja testu) / `failed`; nigdy wyjątek; drugie wywołanie no-op | — |
| `DebugCrash.Parse` | `dispatcher:5`, `thread:0.5`, `""`, `null`, `crash:5`, `dispatcher`, `dispatcher:0`, `dispatcher:-1`, `dispatcher:abc`, `thread:NaN`, `dispatcher:1e12` | dwa pierwsze dają tryb i czas, reszta `null` | — |

</intent-contract>

## Code Map

- `src/MediaStation.App/Platform/Audio/AudioRouterEngine.cs`: silnik (wątek `audio-router`, `Src = "audio"`). `Execute` (:71) ma `default` → `ErrorCode.Unexpected`, więc nowa komenda potrzebuje `case`. `Sweep` (:151) → `Apply` (:220): `PruneDead`, `Governing`, `Enforce` (:298, `TrySetMute` :332, kanały :336/:354) i `Unassign` (:390). `Dispose` (:205) usuwa reguły, skanuje i zwalnia backend. `Assigned(Root, Value, Levels)` (:489) nie ma pidu: trzeba go dodać albo liczyć zbiór z sesji w `Apply`.
- `src/MediaStation.App/Platform/Audio/Win32AudioRouterPort.cs`: kolejka (`Execute` :68), `Run` (:164) tworzy silnik na wątku MTA, `Dispose` (:98) z `Join` 5 s. Tu dochodzi ścieżka dziennika w konstruktorze i `UnmuteAllBeforeExit(TimeSpan)` (żądanie w kolejce i czekanie na zdarzenie).
- `src/MediaStation.App/Platform/Audio/{AudioRule,IAudioSessionBackend,AudioChangeContext}.cs`: `IAudioSession` ma tylko `Pid`. `AudioRule.Governing(pid, parents)`.
- `tests/MediaStation.Core.Tests/AudioRouterEngineTests.cs`: `FakeBackend` (:970), `FakeSession` (:1002), `Create()` (:949), wzór `Dispose_unmutes_assigned_sessions_but_not_foreign_ones` (:881). Core.Tests linkuje pliki audio App (`MediaStation.Core.Tests.csproj:53-59`) i pozwala w nich na `System.IO` (analizator nie biegnie).
- `src/MediaStation.Core/Contracts/AppCommands.cs:124-136` (`AudioCommand`, `ForgetProcessTree`), `MessageTypes.cs:40-42`. `tests/MediaStation.Core.Tests/CoreMessageContractTests.cs:1324` ma listę schematów `InlineData` (np. `forget-process-tree.schema.json`, `cmdId,rootPid`). `CommandRouter.cs:139` przekazuje każdy `AudioCommand` do portu.
- `src/MediaStation.Core/Orchestrator/Orchestrator.Startup.cs:19` (`OnOrchestratorStarted`), `Orchestrator.Timers.cs:21` (`OnTimerElapsed`, wzór `_settleTimerId`), `Orchestrator.Attach.cs:113` (`OnAdopt`: `AdoptionPending` dla `web`, `BeginLeave` → `_leaves`), `Orchestrator.Leave.cs:15` (`_leaves`), `Orchestrator.cs:406` (`AdoptionPending`). Wyciszenie adopcji `web` idzie dopiero po `pause`, stąd warunek `_leaves`.
- `src/MediaStation.App/CompositionRoot.cs`: `AttachLifecycleLogging` (:555-588, wzór `PointerInput.ReleaseOnCrash` :562, `DispatcherExceptionLog`), port audio (:388), `TeardownSequence` (:414), przełącznik `DebugHangUi` (:138). Testy czytające tekst pliku: `CompositionRootStartupOrderTests`, `SuperviseModeSourceTests`, `OskWindowSourceTests:582`.
- `src/MediaStation.Core/Diagnostics/DebugHangUi.cs` i `src/MediaStation.App/Diagnostics/UiHang.cs`: wzór parsera i harmonogramu przełącznika.
- `src/MediaStation.App/DataPaths.cs` i `tests/MediaStation.App.Tests/DataPathsTests.cs`: ścieżki data rootu.
- `src/MediaStation.App/Platform/System/NativeMethods.txt`: CsWin32, dziś bez `OpenProcess`, `GetProcessTimes` i `QueryFullProcessImageName`. `ProcessImagePaths` (WMI) jest za wolny na pid.
- `src/MediaStation.Core/BannedSymbols.txt`: Core bez `File`, `Path`, `Process`, `Stopwatch` i `TimeProvider.System`.
- `tools/check-audio-tiles.ps1` (1013 linii): parametry (67-81), kopia publish do `%TEMP%\mediastation-audio-check-<ts>\app` (582, 782-793), zapis `config\apps.json` i `settings.json` użytkownika z `.restore-bak` (826-833, 976-978, 998-999), budowa `audio-probe` i `sdl-app-standin` (506-521), `Get-Mixer` (523), `Test-NewSession` (648, kopia `tone-<n>.exe`, `spawn-tone --parent`), `Invoke-Switch` (695), `Get-CloseProblems` (236), zamknięcie w `finally` (937-985, wstawka przed `CloseMainWindow` :946), self-test (286-400), `$allowedWarnings` (85), `$vks` (550). `Start-Run` jest w `tools/check-netflix-dpad/helpers.ps1:52` i wymaga `browserHostEnabled`.
- `tools/check-supervise.ps1`: wzór izolacji: nazwy (546-559), preflight (718-732), `package.ps1` i `install.ps1 -DataRoot -TaskName` (754-787), `finally` (1019-1049). `tools/MediaStation.Checks.psm1`: `Write-CheckConfig` (905, kafelek `{type:'native', id, category, title, icon, exe, args}`), `Get-InstallJsonProblems` (917), `Get-UserLogStartProblems` (937), `Copy-NetflixProfile` (957), `Get-ProcessesUnder`/`Stop-ProcessesUnder` (788/813), `Get-PreflightReason` (743), `Get-FolderHash` (755), `Invoke-ToolScript` (776). `tools/check-checks-module.ps1:72` (`$moved`): żaden skrypt nie definiuje nazwy z modułu.
- `tools/audio-probe` (`tone`, `spawn-tone --parent --seconds`, `sessions --roots`, `set-mute`) i `tools/sdl-app-standin` (okno `SDL_app`, `args: []`): narzędzia kontroli.
- `_bmad-output/initiative-mediastation-mvp/deferred-work.md:3308`: DW-318. Wolne numery od DW-321.

## Tasks & Acceptance

**Execution:**
- [ ] `src/MediaStation.App/Platform/Audio/AudioMuteJournal.cs` (nowy): `AudioMuteJournalEntry(int Pid, DateTimeOffset StartTime, string Exe)`, `ProcessIdentity(DateTimeOffset StartTime, string Exe)`, `IProcessIdentitySource.TryGet(int pid)` i `IAudioMuteJournalStore` (`Read()` → wpisy | brak | nieczytelny(reason); `Write(entries)`). Czysta serializacja i parse (dokładnie trzy pola, odrzucenie innych). Klasa `AudioMuteJournal` ze starymi wpisami z `Read` przy konstrukcji, `Update(IReadOnlyCollection<int> mutedPids)` (zapis tylko przy zmianie zbioru) i `TakeStale()`/`CompleteCleanup()`. Wpisy `audioMuteJournalUnreadable` i `audioMuteJournalWriteFailed`. Uzasadnienie: logika dziennika testowalna bez Win32.
- [ ] `src/MediaStation.App/Platform/Audio/AudioMuteJournalFile.cs` (nowy): `IAudioMuteJournalStore` na pliku, zapis atomowy wg Always, ze szwem testowym między `.tmp` a `Move` (np. `Action? beforeReplace`). Uzasadnienie: test przerwanego zapisu.
- [ ] `src/MediaStation.App/Platform/System/Win32ProcessIdentity.cs` (nowy) i `NativeMethods.txt`: `OpenProcess(PROCESS_QUERY_LIMITED_INFORMATION)`, `GetProcessTimes` (creation FILETIME → UTC), `QueryFullProcessImageNameW` i `CloseHandle`. Błąd daje `null`. Uzasadnienie: tożsamość pid + start (AD-15) bez WMI.
- [ ] `src/MediaStation.Core/Contracts/AppCommands.cs` i `MessageTypes.cs`: `ClearStaleAudioMutes(long CmdId) : AudioCommand` z doc-komentarzem po polsku jak sąsiedzi, zarejestrowany w `MessageTypes`. Uzasadnienie: decyzja o momencie należy do Orchestratora (AD-3, AD-14).
- [ ] `src/MediaStation.Core/Orchestrator/StaleMuteCleanupPolicy.cs` (nowy) oraz `Orchestrator.Startup.cs`, `Orchestrator.Timers.cs` i pole w `Orchestrator.cs`: stałe `FirstCheck` 10 s, `Recheck` 1 s, `Latest` 60 s, decyzja `ShouldClear(elapsed, anyAdoptionPending, anyLeavePending)`; timer przy pierwszym `OrchestratorStarted`, obsługa w `OnTimerElapsed` wg Always. Uzasadnienie: koniec okna adopcji przy starcie.
- [ ] `src/MediaStation.App/Platform/Audio/AudioRouterEngine.cs`: konstruktor przyjmuje opcjonalne `AudioMuteJournal` i `IProcessIdentitySource` (bez nich bez dziennika, więc dzisiejsze testy zostają). Po każdym `Sweep` idzie `journal.Update(pidy z sesjami przypisanymi do muted: true)`. `case ClearStaleAudioMutes` robi sprzątanie wg Always. `UnmuteAll()` to `Dispose` bez `DropBackend`. Uzasadnienie: jedno miejsce wyciszeń (AD-15).
- [ ] `src/MediaStation.App/Platform/Audio/Win32AudioRouterPort.cs`: konstruktor `(log, post, journalPath)`; w `Run` powstają `AudioMuteJournalFile`, `Win32ProcessIdentity` i dziennik, wszystko na wątku `audio-router`. `UnmuteAllBeforeExit(TimeSpan timeout)` wstawia żądanie do kolejki, budzi wątek i czeka na zdarzenie najwyżej `timeout`, a przy zatrzymanym albo martwym wątku zwraca `false` od razu. Uzasadnienie: silnik jest jednowątkowy.
- [ ] `src/MediaStation.App/Platform/Audio/LastChanceUnmute.cs` (nowy): `Budget` 500 ms, `Run(Func<bool> unmuteAll, ILog log)` z wątkiem tła, czekaniem do `Budget`, guardem raz na proces i wpisem `lastChanceUnmute`; `Stopwatch` jest dozwolony, bo to App. Uzasadnienie: AD-5, ostatnia szansa.
- [ ] `src/MediaStation.Core/Diagnostics/DebugCrash.cs` (nowy) i `src/MediaStation.App/Diagnostics/DebugCrashSchedule.cs` (nowy): parser wg matrycy i harmonogram wg Always (`System.Threading.Timer`, jeden raz). Uzasadnienie: wyzwalacz przebiegu na żywo, poza normalnym użyciem.
- [ ] `src/MediaStation.App/DataPaths.cs`: `AudioMuteJournal` = `<root>\audio-muted.json`. Uzasadnienie: AD-17 (data root).
- [ ] `src/MediaStation.App/CompositionRoot.cs`: port audio dostaje `Paths.AudioMuteJournal`. Po jego utworzeniu powstaje statyczny haczyk ostatniej szansy (`() => audioRouter.UnmuteAllBeforeExit(LastChanceUnmute.Budget)`), który oba handlery w `AttachLifecycleLogging` wołają po swoim wpisie (AppDomain tylko przy `IsTerminating`). Po `StartRun` idzie `DebugCrash.Parse(Environment.GetEnvironmentVariable(DebugCrash.EnvVarName))`, a przy wyniku `DebugCrashSchedule.Schedule(...)`. Uzasadnienie: jedno miejsce startu.
- [ ] `tests/MediaStation.Core.Tests/`: `AudioMuteJournalTests.cs` (wiersze matrycy dziennika: trzy pola, parse odrzuca pole więcej i mniej, zapis tylko przy zmianie, stare ∪ własne, przerwany zapis zostawia stary plik na prawdziwym katalogu tymczasowym), `AudioRouterEngineTests.cs` (dziennik po `Mute`, `Unmute`, `Forget`, śmierci korzenia i `Dispose`; 5 skanów bez zmiany i 0 zapisów; sprzątanie w gałęziach a, b i c z matrycy; sesja obca nietknięta; `UnmuteAll`), `StaleMuteCleanupPolicyTests.cs` i `OrchestratorTimerTests.cs` albo nowy `OrchestratorStaleMuteTests.cs` (10 s, ponowienie przy `AdoptionPending` i `_leaves`, 60 s, jeden raz, drugi `OrchestratorStarted`), `DebugCrashTests.cs` (matryca), `CoreMessageContractTests.cs` (wiersz `clear-stale-audio-mutes.schema.json`, `cmdId`, i round-trip jak `ForgetProcessTree` :500), `CompositionRootStartupOrderTests.cs` (zmienna `MEDIASTATION_DEBUG_CRASH` czytana po `StartRun`; oba handlery wołają haczyk ostatniej szansy). Nowe pliki App trzeba zlinkować w `MediaStation.Core.Tests.csproj`.
- [ ] `tests/MediaStation.App.Tests/`: `LastChanceUnmuteTests.cs` (szybkie `completed`; wiszące 10 s `timedOut` w < 750 ms i na wątku tła; rzucające `failed` bez wyjątku; drugie wywołanie no-op), `DataPathsTests.cs` (`AudioMuteJournal`), `Win32ProcessIdentityTests.cs` (bieżący proces: `startTime` = `Process.StartTime` co do ms, `exe` = `Environment.ProcessPath`; pid nieistniejący daje `null`). Linki w csproj, a nazwy CsWin32 także w `NativeMethods.txt` projektu testów.
- [ ] `tools/check-audio-tiles.ps1`: według Design Notes „Izolacja”, „Zamknięcie” i „Przebieg -CrashRecovery”; help (kroki, kody wyjścia, gałęzie, które na żywo nie zachodzą) i self-test. Helpery z `tools/MediaStation.Checks.psm1` bierze z modułu. Lokalna kopia `Copy-Profile` i każda lokalna funkcja o nazwie z `$moved` (`tools/check-checks-module.ps1:72`) znikają. Nowe funkcje (np. odczyt dziennika, ocena K, D i T) zostają w skrypcie, bo jest ich jedynym użytkownikiem, więc modułu i `$moved` się nie zmienia. Uzasadnienie: reguła single-source.
- [ ] `_bmad-output/initiative-mediastation-mvp/deferred-work.md`: DW-318 `status: done` z linią `Update 2026-11-25 (auto)` (ticket 11.3, maszyna, commit), po polsku. Uzasadnienie: ticket zamyka wpis.

**Acceptance Criteria:**
- Given czyste drzewo na bieżącej maszynie, when `dotnet test MediaStation.slnx`, then 0 błędów, a wśród zielonych są testy z Tasks: dziennik atomowy, trzy pola, zapis przy zmianie i nie przy skanie, gałęzie sprzątania a, b i c, sesja obca, okno adopcji, ostatnia szansa w budżecie przy wiszącym odciszeniu, `DebugCrash.Parse`.
- Given `check-audio-tiles.ps1 -SelfTest` w Windows PowerShell 5.1 i pwsh 7, when biegnie bez aplikacji, then każdy przypadek PASS i exit 0, w tym: drzewo bez sesji daje wiersz `info: close not applicable for <tree>: no session`, wyciszona sesja po zamknięciu daje problem, a mutacje oceny przebiegów K, D i T z Design Notes (po jednej) dają problem. `check-checks-module.ps1` i `check-run-entries.ps1` kończą się 0 w obu edycjach.
- Given brak działającej MediaStation i wolny mutex, when `check-audio-tiles.ps1 -CrashRecovery` biegnie na żywo, then `VERDICT PASS` (exit 0) z asercjami przebiegów K, D i T z Design Notes, a po biegu hash `config\` użytkownika jest ten sam, w logu użytkownika nie ma wpisu `start` pidów kontroli, nie ma zadania `MediaStation-Check-*`, procesu pod katalogiem kontroli ani `Programs\MediaStation`.
- Given to samo, when `check-audio-tiles.ps1 -NetflixStandIn -MoonlightStandIn` biegnie na żywo, then `VERDICT PASS` jak przed zmianą, a w `run.log` przed `CloseMainWindow` jest dla każdego drzewa sesja albo wiersz `info: close not applicable for <tree>: no session`. Config i log biegu leżą w izolowanym data roocie, a `config\` użytkownika ma ten sam hash.
- Given działająca MediaStation spoza katalogu kontroli albo zajęty mutex, when kontrola startuje w którymkolwiek trybie, then `VERDICT could not run: <powód>` (exit 2), zanim cokolwiek zostanie zbudowane albo zatrzymane.

## Implementation Notes

## Plan Change Log

## Review Triage Log

## Design Notes

Decyzje planu (2026-11-25 (auto), etap plan, ran on UM760: MEDIASTATION, F7BSI, EliteMini Series):
- „Sam wyciszył” to sesja przypisana do reguły `muted: true`, także zastana wyciszona. Inaczej adopcja po awarii (sesja wyciszona przez poprzednią instancję, `Enforce` bez `TrySetMute`) nie trafiłaby do dziennika, a druga awaria zostawiłaby ją wyciszoną.
- „Zapis przy zmianie reguły” to zapis przy zmianie zbioru wyciszonych pidów. Nowy proces w wyciszonym drzewie wycisza okresowy skan, więc bez zapisu w tym miejscu dziennik by go pominął. Okresowy skan bez zmiany nie pisze (test).
- Koniec okna adopcji przy starcie to timer Orchestratora 10 s z ponawianiem do zejścia `AdoptionPending` i `_leaves`, najpóźniej 60 s. Sondy `ProbeExisting` milczą, gdy nic nie znajdą, a adopcja `web` wycisza dopiero po `pause`, więc samo `AdoptionPending` nie wystarcza. Adopcja spóźniona ponad timer może chwilowo odciszyć zapauzowaną przeglądarkę, zanim jej reguła wróci. To akceptowane (wideo stoi).
- Do wpisów z AD-5 dochodzą `audioStaleMuteKeptByRule`, `audioStaleMuteCleanup` (podsumowanie, także przy 0), `lastChanceUnmute`, `debugCrashScheduled`, `audioMuteJournalUnreadable`, `audioMuteJournalWriteFailed` oraz pole `sessions` w `audioStaleMuteCleared`. Bez nich kontrola nie odróżni gałęzi, a AD-13 ogranicza pola dziennika, nie logu. `audioStaleMuteUnrecoverable` ma poziom `warn` (wyciszenie zostaje w Windows).
- Plik dziennika to sama tablica, bez `schemaVersion` („niczym więcej”, AD-13).
- `check-audio-tiles.ps1` przechodzi w całości na izolowaną instalację. Etap E2E nie może pisać w `config\` użytkownika (reguła bezpieczeństwa), a bez tego wiersz `close not applicable` nie miałby przebiegu na żywo. „Zapewnienie sesji” przed zamknięciem nie uruchamia obcego tonu w drzewie: ton o innej ścieżce exe nie dowodzi niczego o zapamiętanym wyciszeniu `msedge.exe` i `Moonlight.exe`. Drzewo bez sesji dostaje wiersz `info`, a ścieżkę awarii sprawdza `-CrashRecovery`.
- Przebiegi awarii startują `MediaStation.exe` z katalogu wersji wprost (`Start-Process`), nie przez zadanie: zmienna przełącznika dochodzi tylko tak, a ścieżka startu po restarcie supervisora jest ta sama.
- AD-5 i architektura nie są zmieniane przez ten ticket. Słowo „zbudowane” w AD-5 dopisuje zamykający epikę.

Izolacja (`check-audio-tiles.ps1`, oba tryby). `$tmp` = `%LOCALAPPDATA%\Temp\ms-check-audio-<yyyyMMddHHmmss>-<pid>`, zadanie `MediaStation-Check-<ten sam sufiks>`, wersja `0.0.0-check.<ts>`. Kroki:
- `package.ps1` → `install.ps1 -Package -InstallRoot $tmp\install -DataRoot $tmp\data -TaskName …` i `Get-InstallJsonProblems`. Zadanie nigdy nie jest uruchamiane, a w `finally` idzie `Unregister-ScheduledTask`.
- Manifest `audio-tone-sample` trafia do `<versionDir>\page\drivers\audio-tone-sample`. Start z `<versionDir>\MediaStation.exe` (`Start-Run`).
- `Write-CheckConfig -DataRoot $tmp\data` z kafelkami przebiegu, potem `settings.json`: wartości z pliku użytkownika (tylko odczyt) z nadpisanym `moonlightExe` stand-inu.
- Profil Netflixa: `Copy-NetflixProfile` do `$tmp\data\profiles\netflix-audio-check`. Log aplikacji to `$tmp\data\logs` (`Set-CheckContext -LogsDir`), a kopia trafia do dowodów.
- Znika zapis `config\` użytkownika i `.restore-bak`. Zamiast tego idą `Get-FolderHash` `config\` przed i po, `Get-UserLogStartProblems`, `Stop-ProcessesUnder $tmp` i usunięcie `$tmp`.
- Parametr `-MediaStation` (ścieżka publish) znika. `-LogsDir` to odtąd tylko miejsce dowodów (domyślnie `…\MediaStation\logs`, katalog `audio-tiles-<ts>`).
- Preflight jak `check-supervise`: lock, mutex, `Get-PreflightReason`, porty 9230 i 9231 wolne.

Zamknięcie (przebiegi istniejące, przed `CloseMainWindow` :946): odczyt `Get-Mixer -Roots`. Czysta funkcja `Get-CloseCoverageLines -Sessions -Trees` (nazwa → root) zwraca dla drzewa bez sesji w stanie innym niż `expired` wiersz `info: close not applicable for <tree>: no session`, który trafia do `Note`. Ocena po zamknięciu (`Get-CloseProblems`) zostaje.

Przebieg `-CrashRecovery` (tylko on; bez Netflixa i Moonlighta). Narzędzia: `sdl-app-standin` w `$tmp\standin-a` i `$tmp\standin-b`, tony `tone-a.exe`, `tone-b.exe` i `tone-c.exe` (kopie `audio-probe.exe` w `$tmp\tones`, `spawn-tone --parent <root> --seconds 900`). Kafelki native `audio-crash-a` i `audio-crash-b` (`exe` = stand-in, `args` `[]`, `video`). Jeśli bez kafelka `web` nie pada `browserHostEnabled`, start idzie własną funkcją z tymi samymi czekaniami bez tego wpisu.
- **K (twarde zabicie):**
  1. Config A i B, start M1. OK na A, `appWindowAttached` (rootPid RA), ton A pod RA. Przejście na B (A wyciszone), ton B i ton C pod RB. Home (B wyciszone).
  2. Asercje: mikser A, B i C wyciszone; dziennik to dokładnie 3 wpisy `{pid, startTime, exe}` tonów, każdy z trzema polami, `exe` równe ścieżce tonu, `startTime` równe `StartTime` procesu co do 1 ms, brak `.tmp`. `LastWriteTimeUtc` dziennika bez zmiany przez 5 s bezczynności.
  3. Config tylko A. `Stop-Process -Force` M1, `Stop-Process -Force` ton C, mikser: A i B dalej wyciszone (warunek scenariusza). Start M2.
  4. Asercje do 75 s: `appWindowAttached` A z `adopted: true`; `audioStaleMuteCleanup {entries: 3, cleared: 1, kept: 1, unrecoverable: 1}`; `audioStaleMuteCleared {pid: ton B}` dokładnie raz; `audioStaleMuteKeptByRule {pid: ton A}`; `audioStaleMuteUnrecoverable {exe: ścieżka tonu C}` dokładnie raz. Mikser do 3 s: B odciszony, A wyciszony. Dziennik: tylko ton A.
  5. `CloseMainWindow` M2 daje exit 0, mikser A odciszony, dziennik `[]`.
- **D (wyjątek Dispatchera):**
  1. `MEDIASTATION_DEBUG_CRASH=dispatcher:30` tylko na czas `Start-Process` M3 (potem usunięta). Config A, ton A żyje. Gdy stand-in A nie przeżył zamknięcia M2, D uruchamia go OK na kafelku, dodaje ton pod nowy korzeń i wraca Home.
  2. Warunek: adopcja A daje `audioRuleApplied {rootPid: RA, muted: true}` i mikser A wyciszony przed awarią, inaczej problem.
  3. Koniec M3 do 60 s z kodem `-532462766`. Asercje: `debugCrashScheduled`, `dispatcherUnhandledException`, `lastChanceUnmute {outcome: completed}` z `elapsedMs` ≤ 500; mikser A odciszony; w dzienniku brak tonu A.
- **T (wyjątek wątku):** jak D z `thread:30`, z wpisem `unhandledException {isTerminating: true}` zamiast `dispatcherUnhandledException`.
- Ostrzeżenia: `$allowedWarnings` plus w K `audioStaleMuteUnrecoverable`, a w D i T `debugCrashScheduled` i błąd wyjątku. Każdy inny `warn` albo `error` to problem.
- W `finally`: `Stop-ProcessesUnder $tmp` (stand-iny, tony), przedtem `set-mute --mute false` dla każdej wyciszonej sesji tonów, potem zadanie, `$tmp` i asercje izolacji.
- Self-test: czyste funkcje oceny K, D i T na sztucznych wpisach i odczytach miksera z mutacjami po jednym problemie. Mutacje: brak `audioStaleMuteCleared`, `cleared` tonu A, drugi `Unrecoverable`, dziennik z czwartym polem, `elapsedMs` 501, `outcome: timedOut`, mikser B wyciszony po sprzątaniu, zły kod wyjścia.

Gałęzie, które na żywo nie zachodzą (tylko testy): pid ponownie użyty z innym `startTime`, dziennik nieczytelny, przerwany i nieudany zapis, sesje z zapasem `IChannelAudioVolume`, ponawianie timera przy `AdoptionPending` i sufit 60 s (bez adopcji `web` w `-CrashRecovery`), `timedOut` i `failed` ostatniej szansy, proces bez dostępu do `OpenProcess`.

## Verification

**Commands:**
- `dotnet test MediaStation.slnx`: 0 błędów (dziś 4358 zaliczonych i 1 pominięty opt-in DW-301; liczba rośnie o nowe testy).
- W `web/`: `npm run contracts`, potem `npm run typecheck` i `npm test`, każde exit 0, bo nowa komenda zmienia wygenerowane kontrakty.
- `powershell -NoProfile -ExecutionPolicy Bypass -File tools/check-audio-tiles.ps1 -SelfTest` i `pwsh -NoProfile -File tools/check-audio-tiles.ps1 -SelfTest`: exit 0.
- `tools/check-checks-module.ps1` i `tools/check-run-entries.ps1` w Windows PowerShell 5.1 i pwsh 7: exit 0 (merge checks).
- `tools/check-supervise.ps1 -SelfTest` i `tools/check-install.ps1 -SelfTest` w obu edycjach: exit 0, gdy zmienił się moduł.

**E2E (fp-e2e stage):**
- `powershell -NoProfile -ExecutionPolicy Bypass -File tools/check-audio-tiles.ps1 -CrashRecovery`: `VERDICT PASS` z asercjami K, D i T (trzecie AC). Dowody to `audio-tiles.jsonl`, `run.log`, kopia logów `$tmp\data\logs` i odczyty dziennika.
- `powershell -NoProfile -ExecutionPolicy Bypass -File tools/check-audio-tiles.ps1 -NetflixStandIn -MoonlightStandIn`: `VERDICT PASS` i wiersze pokrycia zamknięcia (czwarte AC).
- Best-effort, poza werdyktem ticketu: `tools/check-audio-tiles.ps1` z prawdziwym Netflixem (kopia profilu, kafelek 9230, bez kroków poza dzisiejszymi) i po nim sprawdzenie, że w mikserze żaden `msedge.exe` nie jest wyciszony. Prawdziwy Moonlight po awarii: not applicable (brak hosta w sondach E2E 10.5), do zbiorczego odbioru na UM760.
- `tools/check-supervise.ps1` (bez `-Netflix`): `VERDICT PASS` jako regresja ścieżki restartu z nowym AudioRouterem.

**Manual checks (if no CLI):**
- Po E2E w mikserze Windows nie ma wyciszonej sesji `msedge.exe` ani `Moonlight.exe`, a w `%LOCALAPPDATA%\MediaStation` nie ma `audio-muted.json` z wpisami procesów kontroli.

## Auto Run Result

Etap plan (`bmad-build-auto`, route `full`, „Halt after planning”), 2026-11-25, ran on UM760 (`MEDIASTATION`, `F7BSI`, `EliteMini Series`). Status: `ready-for-dev`. Bazowa rewizja `1e6dc17a9b35605811c49cde13ed280d7a29281d` (master po 11.1 i 11.2). Ticket rozwiązany przez `tickets.py find _bmad-output/initiative-mediastation-mvp 11.3`, bo worktree nie ma aktywnej inicjatywy w `config.user.toml`. Render skilla po `[WinError 5]` przez `tools/render-skill-retry.py` (AGENTS.md). Decyzje `(auto)` są w Design Notes. Nie przydzielono nowych numerów DW.
