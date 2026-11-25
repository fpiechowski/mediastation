---
title: 'Dziennik wyciszeń audio-muted.json: sprzątanie zapamiętanego wyciszenia po awarii i odciszenie przy nieobsłużonym wyjątku (DW-318)'
type: 'feature'
ticket: 3
created: '2026-11-25'
status: 'built'
baseline_revision: '1e6dc17a9b35605811c49cde13ed280d7a29281d'
route: 'full'
route_source: 'pinned'
risk: 'medium'
review: 'thorough'
review_source: 'pinned'
lenses_ran: [blind-hunter, edge-case-hunter, verification-gap, intent-alignment]
review_loop_iteration: 0
followup_review_recommended: false
context:
  - '{project-root}/_bmad-output/initiative-mediastation-mvp/architecture-mediastation/architecture-mediastation.md'
warnings: [oversized]
deferred:
  - summary: >-
      Dziennik traci wpis procesu, gdy jego sesja znika z miksera, choć proces żyje (DW-321).
    evidence: |-
      Pidy dziennika liczą się z `_assigned` (`MutedPids`), a `Apply` usuwa z niego sesję, której nie ma już w wyliczeniu. Gdy sesja wyciszonego procesu zniknie, a proces żyje i Windows zapamiętał wyciszenie jego exe, awaria nie zostawia wpisu i następny start nie ma czego sprzątać. Do rozstrzygnięcia: czy sesja Edge'a albo Moonlighta znika z miksera, gdy aplikacja w tle przestaje grać, i czy Windows zapisuje wtedy wyciszenie per exe w chwili znikania sesji.
    location: >-
      src/MediaStation.App/Platform/Audio/AudioRouterEngine.cs (MutedPids, Apply)
    severity: medium (unverified)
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
- Given to samo, when `check-audio-tiles.ps1 -NetflixStandIn -MoonlightStandIn` biegnie na żywo, then werdykt jak przed zmianą: exit 2 z `VERDICT not applicable: stand-ins requested; stand-in assertions passed` (skrypt tak kończy każdy bieg ze stand-inami z założenia, zob. Plan Change Log 2026-11-25 (auto)), bez żadnego `problem`, a w `run.log` przed `CloseMainWindow` jest dla każdego drzewa sesja albo wiersz `info: close not applicable for <tree>: no session`. Config i log biegu leżą w izolowanym data roocie, a `config\` użytkownika ma ten sam hash.
- Given działająca MediaStation spoza katalogu kontroli albo zajęty mutex, when kontrola startuje w którymkolwiek trybie, then `VERDICT could not run: <powód>` (exit 2), zanim cokolwiek zostanie zbudowane albo zatrzymane.

## Implementation Notes

Etap dev (`bmad-build-auto`, route `full`), 2026-11-25, ran on UM760 (MEDIASTATION, F7BSI, EliteMini Series; komenda z AGENTS.md powtórzona na starcie etapu). Plan wykonany w sesji dev, bez podagenta implementacji.

Decyzje etapu dev (2026-11-25 (auto)):
- Timer końca okna adopcji ma stałe `timerId = -1` i `cmdId = 0` (`StaleMuteCleanupPolicy.TimerId`), a nie kolejne numery Orchestratora. Numery `cmdId` i `timerId` rosną od 1 i są wpisane na sztywno w kilkuset asercjach istniejących testów: nowy timer na starcie przesunąłby każdy z nich. Zmieniły się tylko testy, które liczą komendy startu (`OrchestratorStartupTests` 2, `OrchestratorLoopTests` 2, `CoreMessageContractTests` 3 wiersze listy). Komenda `ClearStaleAudioMutes` dostaje zwykły `NextCmdId()`.
- `ProcessIdentity` i `IProcessIdentitySource` leżą w osobnym pliku (`ProcessIdentity.cs`), żeby `Win32ProcessIdentityTests` w App.Tests nie ciągnął silnika.
- `LastChanceUnmuteTests` i `DebugCrashTests` są w Core.Tests (nie w App.Tests, jak mówiło zadanie): `LastChanceUnmute` i `DebugCrashSchedule` nie mają Win32, a Core.Tests linkuje już silnik, z którego bierze `Src`. W App.Tests są `DataPathsTests` i `Win32ProcessIdentityTests` (CsWin32 w jego `NativeMethods.txt`).
- Z przeglądu: `UnmuteAllHandoff` (nowy plik, bez Win32) trzyma przekazanie żądania „odcisz wszystko” między umierającym procesem a wątkiem `audio-router`; port tylko go woła. Dzięki temu jest testowalne (`UnmuteAllHandoffTests`) i zamknięcie wątku zwalnia czekającego oraz odpowiada `false` na każde późniejsze żądanie.
- Z przeglądu: sprzątanie łapie wyjątek pojedynczego wpisu (sesja zniknęła między wyliczeniem a wywołaniem): wpis idzie jako `audioStaleMuteUnrecoverable`, a reszta dostaje swoją kolej i `CompleteCleanup`.
- Z przeglądu: `DebugCrash.Parse` odrzuca wartość, która zaokrągla się do zerowego czasu (`dispatcher:1e-9`).
- Cały nowy tekst w kodzie jest po angielsku (`languages.toml`), także doc nowej komendy w `AppCommands.cs` (plan mówił „po polsku jak sąsiedzi”; plik języków wygrywa).
- `check-audio-tiles.ps1`: parametr `-MediaStation` zniknął, bo kontrola sama pakuje (`package.ps1`) i instaluje (`install.ps1 -DataRoot`); przebieg trwa o minuty dłużej. Start `MediaStation.exe` w przebiegach awarii idzie funkcją `Start-CrashRun` (bez `browserHostEnabled`, bo nie ma kafelka `web`). `-CrashRecovery` nie szuka Netflixa ani Moonlighta. Na żywo ten etap niczego nie uruchamiał (rola E2E).

Pliki (Code Map → zmiana): `AudioMuteJournal.cs`, `AudioMuteJournalFile.cs`, `ProcessIdentity.cs`, `LastChanceUnmute.cs`, `UnmuteAllHandoff.cs` (Platform/Audio); `Win32ProcessIdentity.cs` + `NativeMethods.txt` (Platform/System); `DebugCrashSchedule.cs` (Diagnostics); `DebugCrash.cs` (Core/Diagnostics); `StaleMuteCleanupPolicy.cs`, `Orchestrator.Startup.cs`, `Orchestrator.Timers.cs`, `Orchestrator.cs` (Core/Orchestrator); `AppCommands.cs`, `MessageTypes.cs` (komenda); `AudioRouterEngine.cs`, `Win32AudioRouterPort.cs`, `DataPaths.cs`, `CompositionRoot.cs`; `tools/check-audio-tiles.ps1`; testy w `tests/MediaStation.Core.Tests` (dziennik, silnik, polityka, okno adopcji, `DebugCrash`, ostatnia szansa, uchwyt, kontrakty, źródło `CompositionRoot`) i `tests/MediaStation.App.Tests`.

## Plan Change Log

### 2026-11-25 (auto), dev #2 po E2E z werdyktem fail (ran on UM760: MEDIASTATION, F7BSI, EliteMini Series)
- Czwarte AC i punkt E2E o stand-inach nie mówią już „VERDICT PASS”: `check-audio-tiles.ps1 -NetflixStandIn -MoonlightStandIn` kończy się z założenia exit 2 i `VERDICT not applicable: stand-ins requested; stand-in assertions passed` (to samo, co przed zmianą ticketu: stand-in nie dowodzi prawdziwego Netfliksa i Moonlighta). „Pass” tego biegu to ten tekst z exit 2 i zero `problem`. Zmiana dotyczy tylko wording; kontrakt intencji bez zmian.
- Przyczyna werdyktu fail E2E #1: tony przebiegów K, D i T były kopią samego `audio-probe.exe` (apphost) w `tones\`, bez `audio-probe.dll`, `.runtimeconfig.json` i `.deps.json`, więc `spawn-tone` nie startował. Poprawka: `Copy-ProbeCompanions` kopiuje do `tones\` resztę plików buildu sondy (bez własnego exe i `.pdb`), a self-test ma trzy przypadki tego kopiowania.

## Review Triage Log

### 2026-11-25 — Review pass
- verdicts: 31 findings — high 0, medium 2, low 20, false 8, maybe-false 1
- findings:
  - `[low]` `[reject]` `UnmuteAll` zgłasza sukces, gdy `TrySetMute(false)` zwróciło `false` (`Unassign` zawsze zdejmuje wpis) — `TryGetMute` zwróciło wartość, więc interfejs jest; porażka bez wyjątku jest nieosiągalna w praktyce, a wyjątek zostawia sesję w rejestrze; poprawka to nowa gałąź i test.
  - `[low]` `[reject]` dziennik pisany po wyciszeniu, nie przed (okno ms przy twardym zabiciu) — to zaakceptowane ryzyko AD-5 (twarde zabicie razem z aplikacją), zapis przed wyciszeniem to nowy protokół poza planem.
  - `[false]` `[reject]` pole `exe` zapisane, a nieużyte do naprawy — intencja mówi wprost „bez próby naprawy” dla martwego procesu; `exe` idzie do `audioStaleMuteUnrecoverable {exe}`, które kontrola K sprawdza.
  - `[low]` `[reject]` sprzątanie bez ponowienia przy `AudioUnavailable` — wymaga awarii MediaStation i jednocześnie braku usługi audio 10 s po starcie; wpisy zostają w pliku dla następnej instancji; plan: „raz na proces”; ponowienie to nowy stan i test.
  - `[low]` `[reject]` pid bez tożsamości jest pytany o `OpenProcess` przy każdym skanie i nie ma o tym wpisu — koszt to jedno wywołanie na pid na sekundę, a plan każe go pominąć „bez wyjątku”.
  - `[low]` `[reject]` budżet 500 ms „liczony dwa razy” — wywołanie na wątku tła czeka najwyżej `Budget`, więc zewnętrzne `Join` obejmuje całość; wynik `timedOut` przy ~500 ms jest zgodny z „bez gwarancji”.
  - `[low]` `[patch]` komentarze po polsku w nowych plikach (`DebugCrash`, `DebugCrashSchedule`, `StaleMuteCleanupPolicy`, doc `ClearStaleAudioMutes`) wbrew `languages.toml` — przetłumaczone na angielski.
  - `[low]` `[reject]` bufor 64 KB na wywołanie `Win32ProcessIdentity.TryGet` — jedno wywołanie na nowo wyciszony pid, więc koszt jest pomijalny.
  - `[false]` `[reject]` brak pliku schematu `clear-stale-audio-mutes` w diffie — schematy są generowane (`web/contracts/schema/` w `.gitignore`), `npm run contracts` je tworzy, a `typecheck` i `npm test` przeszły; `timerId = -1` przyjmuje `TimerScheduler` (klucz `long`).
  - `[false]` `[reject]` usunięcie `-MediaStation` łamie wywołujących — poza testem składni żaden skrypt, dokument ani plan nie wywołuje kontroli z tym parametrem (grep), a usunięcie jest w planie (Design Notes „Izolacja”).
  - `[false]` `[reject]` niepewność, czy `Get-PreflightReason` i reszta helperów istnieją — są w `MediaStation.Checks.psm1` i używa ich `check-supervise.ps1`; `check-checks-module.ps1` przeszedł w obu edycjach.
  - `[low]` `[patch]` `Wait-ToneState` miał nieużywaną zmienną lokalną `$last` obok `$script:last` — zmienna przeniesiona do zakresu skryptu i wyzerowana na wejściu (twierdzenie o „starej wartości” jest nieprawdziwe: warunek biegnie co najmniej raz).
  - `[medium]` `[patch]` wyjątek jednej sesji w `ClearStaleMutes` przerywa sprzątanie po `TakeStale`, więc kolejne wpisy ginęłyby z dziennika — pętla ma `try/catch` na wpis (wpis → `audioStaleMuteUnrecoverable`, reszta idzie dalej); test `A_session_that_throws_during_the_cleanup_is_reported_and_the_next_entry_still_gets_its_turn`.
  - `[low]` `[reject]` nieudana migawka procesów daje pustą mapę rodziców i chwilowe odciszenie drzewa z regułą — następny skan wymusza regułę z powrotem (`audioSessionOverridden`); wymaga porażki `CreateToolhelp32Snapshot` w jednej chwili po awarii; poprawka to nowa gałąź.
  - `[low]` `[reject]` `cleared` liczy wpis także przy braku sesji albo `TryUnmute` = `false` — plan (a): żywy proces spoza reguły jest „odciszony”, a `sessions` w logu mówi, ile ich było; proces bez sesji nie ma czego odciszać.
  - `[low]` `[reject]` `_staleMuteCleared = true` przed wynikiem (to samo źródło co wiersz o braku ponowienia przy `AudioUnavailable`) — ta sama odpowiedź.
  - `[maybe-false]` `[defer]` pid wypada z dziennika, gdy sesja znika z miksera przy żywym procesie — gdyby Windows zapisywał wyciszenie per exe w chwili znikania sesji, awaria nie zostawiłaby wpisu; do rozstrzygnięcia na żywo (DW-321), if-true `medium`.
  - `[false]` `[reject]` `log.Error` przed `_lastChanceUnmute?.Run()` może zablokować odciszenie — `FileLogSink.Append` dopisuje synchronicznie i połyka `IOException`, `UnauthorizedAccessException` i `SecurityException`; kolejność „po wpisie” jest w planie.
  - `[low]` `[patch]` wyścig w `UnmuteAllBeforeExit`: wątek kończy się między `_dead` a zapisem żądania, więc wołający czeka cały budżet — `UnmuteAllHandoff.Ask` sprawdza `_closed` po zapisie, a `Close` ustawia flagę przed zwolnieniem żądania; testy `Closing_releases_a_caller_that_waits_...` i `A_request_after_the_close_...`.
  - `[low]` `[patch]` `DebugCrash.Parse` przyjmuje `dispatcher:1e-9` jako dodatni czas, który zaokrągla się do zera (awaria od razu) — `delay > Zero` w parserze i wiersz `dispatcher:1e-9` w teście.
  - `[low]` `[reject]` `$CrashDelaySeconds = 30` może nie wystarczyć przy wolnym starcie — wartość jest z planu, każda nieudana asercja wstępna daje nazwany problem (`Get-CrashPreconditionProblems`), nie ciche przejście.
  - `[low]` `[reject]` ponowne pytanie o tożsamość pid bez negatywnego cache (ten sam korzeń co wiersz o pidzie bez tożsamości) — ta sama odpowiedź.
  - `[low]` `[patch]` DW-318 nie ma `status: done` ani linii `Update` — to zadanie planu: wpis zamknięty w `deferred-work.md` (z numerem commitu).
  - `[false]` `[reject]` `UnmuteAll` usuwa reguły do końca życia procesu — tak ma być: jest wołane tylko przy `IsTerminating` albo `DispatcherUnhandledException` bez `Handled = true`, czyli tuż przed końcem procesu.
  - `[medium]` `[patch]` przekazanie żądania portu do wątku `audio-router` (`UnmuteAllBeforeExit`) nie ma testu wykonywanego — wydzielone do `UnmuteAllHandoff` (bez Win32) z `UnmuteAllHandoffTests` (odpowiedź, `false` przy niepełnym odciszeniu i wyjątku, limit czasu, zamknięcie zwalnia czekającego, żądanie po zamknięciu, drugie żądanie, `Serve` bez żądania); pętla portu woła `Serve(engine.UnmuteAll)`.
  - `[low]` `[reject]` obsługa wyjątków w `CompositionRoot` pilnowana tylko testem tekstu źródła — wzorzec repo (DW-60); zachowanie sprawdzają przebiegi D i T na żywo; wydzielenie typu to refaktor poza zakresem.
  - `[low]` `[reject]` sprzątanie bez ponowienia przy `AudioUnavailable` (z „Other findings” soczewki luk) — ta sama odpowiedź co wyżej.
  - `[low]` `[reject]` sprzątanie porównuje tylko czas startu, nie `exe` — pid i czas startu co do tika to tożsamość z AD-15; zgodny czas startu przy innej ścieżce jest nieosiągalny.
  - `[false]` `[reject]` w diffie brak wiersza self-testu „wyciszona sesja po zamknięciu → problem” — wiersz istnieje bez zmian w pliku (`close fail: a muted session`), więc nie leży w diffie.
  - `[low]` `[reject]` testy jednostkowe ćwiczą szwy czyste, a powierzchnia z intencji (handlery, wątek, mikser) tylko przebiegi na żywo — przebiegi K, D i T to etap E2E planu; wiersze o porcie i handlerach wyżej.
  - `[false]` `[reject]` powierzchnia ponad intencję (komenda, timer `-1`, przepisanie skryptu, `-MediaStation`) — każdy element jest w planie (Always, Design Notes „Izolacja”) i w wpisie ticketu.

### 2026-11-25 — Review pass (follow-up, dev #2)
Zakres: delta etapu dev #2 (`git diff` pliku `tools/check-audio-tiles.ps1`, 4,5 kB, trzy soczewki kodu: blind-hunter, edge-case-hunter, verification-gap; intent-alignment pominięta, bo delta nie zmienia intencji, a pierwszy przegląd objął cały diff od `baseline_revision`). Decyzja 2026-11-25 (auto): pełny diff 4477 testów i wielu plików był już przeglądany w tym planie, a ten etap zmienia tylko skrypt kontroli.
- verdicts: 13 findings (blind 6, edge-case 7, luk 0) — high 0, medium 0, low 13, false 0, maybe-false 0; zgrupowane w 8 wierszy wg wspólnej przyczyny, w nawiasie który raport wchodzi do wiersza
- findings:
  - `[low]` `[patch]` filtr `Copy-ProbeCompanions` kopiuje inne `.exe` z katalogu sondy (np. `tone-N.exe`, `standin-tone.exe` z biegów bez `-CrashRecovery`), choć komentarz mówi „bez własnego exe” — filtr to teraz `Extension -notin .exe, .pdb`, a self-test ma przypadek z `tone-9.exe` (łączy blind „brittle filter”, edge „stray exe copies” i edge „claim”).
  - `[low]` `[reject]` pliki docelowe nie są odświeżane, stary `audio-probe.dll` zostaje obok nowego apphosta — `tones\` leży w `$tmp` tego biegu (unikatowy, kasowany w `finally`), więc żaden plik nie pochodzi z wcześniejszego buildu (blind „stale companions”, „cleanup”).
  - `[low]` `[reject]` self-test nie startuje apphosta ani nie testuje reguły „istniejące zostają” — start apphosta jest powtórzony ręcznie w tym etapie (kopia bez plików daje błąd z E2E, z plikami `sessions` zwraca JSON), a reguła „istniejące zostają” to dokumentacja kolejnych wywołań w tym samym biegu (blind „self-test”, edge „self-test never pre-seeds”).
  - `[low]` `[reject]` podkatalogi (`runtimes\`, zasoby satelitarne) są pomijane — `audio-probe.csproj` nie ma pakietów i nie jest self-contained, więc wyjście buildu jest płaskie (potwierdzone przez soczewkę luk i listing `audio-probe.deps.json`, `.dll`, `.exe`, `.pdb`, `.runtimeconfig.json`).
  - `[low]` `[reject]` brak sprawdzenia, czy źródło istnieje albo zawiera `audio-probe.dll` — brak dll daje dokładnie ten sam nazwany błąd `could not start the tone ... no pid in the output of spawn-tone` z `Start-Tone`, a katalog sondy powstaje w tym samym biegu przed użyciem (blind „source checks”, edge „source missing”, edge „no check in Start-Tone”).
  - `[low]` `[reject]` wyścig `Test-Path` + `Copy-Item` przy równoległych tonach — tony startują po kolei w jednym wątku skryptu (blind „race”).
  - `[low]` `[reject]` częściowy plik po nieudanym `Copy-Item` nie jest naprawiany (porównanie długości) — wymaga przerwanej kopii na dysku lokalnym; skrypt i tak kończy się błędem nazwanym przy starcie tonu (edge „truncated”).
  - `[low]` `[reject]` helper nie sprawdza istnienia `$Destination` — jedyny wywołujący tworzy go linię wyżej (blind „destination checks”).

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
- `powershell -NoProfile -ExecutionPolicy Bypass -File tools/check-audio-tiles.ps1 -NetflixStandIn -MoonlightStandIn`: exit 2 z `VERDICT not applicable: stand-ins requested; stand-in assertions passed` (to jest „pass” tego biegu, zob. Plan Change Log) i wiersze pokrycia zamknięcia (czwarte AC).
- Best-effort, poza werdyktem ticketu: `tools/check-audio-tiles.ps1` z prawdziwym Netflixem (kopia profilu, kafelek 9230, bez kroków poza dzisiejszymi) i po nim sprawdzenie, że w mikserze żaden `msedge.exe` nie jest wyciszony. Prawdziwy Moonlight po awarii: not applicable (brak hosta w sondach E2E 10.5), do zbiorczego odbioru na UM760.
- `tools/check-supervise.ps1` (bez `-Netflix`): `VERDICT PASS` jako regresja ścieżki restartu z nowym AudioRouterem.

**Manual checks (if no CLI):**
- Po E2E w mikserze Windows nie ma wyciszonej sesji `msedge.exe` ani `Moonlight.exe`, a w `%LOCALAPPDATA%\MediaStation` nie ma `audio-muted.json` z wpisami procesów kontroli.

## Auto Run Result

Etap dev #2 (`bmad-build-auto`, route `full`, przegląd `thorough` na delcie), 2026-11-25, ran on UM760 (MEDIASTATION, F7BSI, EliteMini Series; komenda z AGENTS.md powtórzona na starcie etapu). Status: `built`. Po E2E #1 z werdyktem fail (HEAD 3b5b710): przyczyna to kopia samego apphosta `audio-probe.exe` w `tones\` bez `audio-probe.dll`, `.runtimeconfig.json` i `.deps.json`. Odtworzone ręcznie (kopia bez plików: `The application to execute does not exist: '...udio-probe.dll'`; z plikami: `sessions` zwraca JSON). Poprawka w `tools/check-audio-tiles.ps1`: `Copy-ProbeCompanions -Source -Destination` (czysta funkcja przed self-testem) kopiuje pliki buildu sondy poza `.exe` i `.pdb` do `tones\`, a `Start-Tone` ją woła; self-test ma cztery przypadki tej funkcji (razem 119). Ponowny odczyt logiki K, D i T względem planu (Design Notes „Przebieg -CrashRecovery”) i statyczna kontrola AST (każda wołana funkcja istnieje w skrypcie, module albo helperach dpad) nie ujawniły innych defektów; reszty nie da się sprawdzić bez przebiegu na żywo (rola E2E).
- Decyzja (auto) 2026-11-25: słowo „VERDICT PASS” w czwartym AC i w punkcie E2E o stand-inach zastąpiono tym, co skrypt zwraca z założenia (exit 2, `VERDICT not applicable: stand-ins requested; stand-in assertions passed`, zero `problem`); zob. Plan Change Log.
- Przegląd delty: 13 ustaleń (wszystkie low; 8 wierszy po zgrupowaniu: 1 patch obejmujący 3 zgłoszenia, 7 wierszy odrzuconych z powodem obejmujących 10 zgłoszeń). Patch: filtr bez innych `.exe` plus przypadek self-testu. `followup_review_recommended: false` (follow-up pass bez załatanego `high`). Ryzyko pozostałe jak w pierwszym przebiegu: ścieżka ostatniej szansy przez `UnmuteAllHandoff` i sprzątanie wpisu rzucającego nie miały przebiegu na żywo; powtórzy je E2E na końcowym HEAD (K, D, T), dodatkowo gałęzie nie zachodzące na żywo jak w sekcji Design Notes.
- Weryfikacja (ran on UM760): `tools/check-audio-tiles.ps1 -SelfTest`, `check-checks-module.ps1`, `check-run-entries.ps1` exit 0 w Windows PowerShell 5.1 i pwsh 7; `check-supervise.ps1 -SelfTest` i `check-install.ps1 -SelfTest` exit 0 w obu edycjach (przed łatką filtra, moduł niezmieniony). `src/` i testy .NET bez zmian od dev #1 (HEAD 3b5b710: 4477 testów, 0 błędów), więc `dotnet test` i `web/` nie były powtarzane. Przebiegi na żywo nie były uruchamiane (rola E2E).

Etap dev (`bmad-build-auto`, route `full`, przegląd `thorough`), 2026-11-25, ran on UM760 (MEDIASTATION, F7BSI, EliteMini Series). Status: `built`.

- Zmiana: dziennik `audio-muted.json` (AudioMuteJournal, zapis atomowy, trzy pola, zapis tylko przy zmianie zbioru wyciszonych pidów), komenda `ClearStaleAudioMutes` wysyłana przez Orchestrator po końcu okna adopcji (10 s, ponawianie co 1 s przy adopcji i opuszczeniu, najpóźniej 60 s), sprzątanie w silniku (`audioStaleMuteCleared`, `...KeptByRule`, `...Unrecoverable`, `...Cleanup`), ostatnia szansa 500 ms (`LastChanceUnmute`, `UnmuteAllHandoff`, `Win32AudioRouterPort.UnmuteAllBeforeExit`, oba handlery w `CompositionRoot`), przełącznik `MEDIASTATION_DEBUG_CRASH`, ścieżka `DataPaths.AudioMuteJournal`, tożsamość procesu przez CsWin32. `tools/check-audio-tiles.ps1`: izolowana instalacja (package + install z `-DataRoot`), wiersz `close not applicable`, przebieg `-CrashRecovery` (K, D, T) i self-test (115 przypadków).
- Przegląd: 31 ustaleń (medium 2, low 20, false 8, maybe-false 1). Patche: 6 (medium 2: wyjątek wpisu w sprzątaniu, przekazanie żądania portu; low 4: komentarze po angielsku, zmienna `$last`, zerowe opóźnienie `DebugCrash`, DW-318). Odroczone: 1 (DW-321, `maybe-false`, if-true medium, niezweryfikowane). Odrzucone: wszystkie pozostałe z powodem w `## Review Triage Log`.
- `followup_review_recommended: true`: dwa wpisy `medium` zostały załatane. Niezweryfikowane ryzyko: ścieżka ostatniej szansy przez nowe `UnmuteAllHandoff` w pętli portu oraz obsługa wyjątku pojedynczego wpisu sprzątania przeszły testy jednostkowe, ale nie przebiegi na żywo D, T i K.
- Weryfikacja (ran on UM760): `dotnet test MediaStation.slnx` 4477 testów, 0 błędów, 1 pominięty (DW-301, opt-in), po patchach; w `web/` `npm run contracts`, `npm run typecheck` (exit 0) i `npm test` (2015 zaliczonych); `tools/check-audio-tiles.ps1 -SelfTest` exit 0 w Windows PowerShell 5.1 i pwsh 7 (115 przypadków); `tools/check-checks-module.ps1`, `tools/check-run-entries.ps1`, `tools/check-supervise.ps1 -SelfTest`, `tools/check-install.ps1 -SelfTest` exit 0 w obu edycjach.
- Reszta ryzyk: przebiegi na żywo (`-CrashRecovery`, `-NetflixStandIn -MoonlightStandIn`, `check-supervise.ps1`) nie były uruchamiane w tym etapie (rola E2E). Gałęzie, których na żywo nie ma: pid użyty ponownie, dziennik nieczytelny, przerwany i nieudany zapis, sesje z samym `IChannelAudioVolume`, ponawianie okna adopcji i sufit 60 s, `timedOut` i `failed` ostatniej szansy, proces bez dostępu do `OpenProcess`.

Etap plan (`bmad-build-auto`, route `full`, „Halt after planning”), 2026-11-25, ran on UM760 (`MEDIASTATION`, `F7BSI`, `EliteMini Series`). Status: `ready-for-dev`. Bazowa rewizja `1e6dc17a9b35605811c49cde13ed280d7a29281d` (master po 11.1 i 11.2). Ticket rozwiązany przez `tickets.py find _bmad-output/initiative-mediastation-mvp 11.3`, bo worktree nie ma aktywnej inicjatywy w `config.user.toml`. Render skilla po `[WinError 5]` przez `tools/render-skill-retry.py` (AGENTS.md). Decyzje `(auto)` są w Design Notes. Nie przydzielono nowych numerów DW.

## E2E checks

### Attempt 1 (HEAD 3b5b710, werdykt fail, zastąpiony przez Attempt 2)

Etap E2E (`fp-e2e`), 2026-11-25, ran on UM760 (MEDIASTATION, F7BSI, EliteMini Series; komenda z AGENTS.md), HEAD `3b5b71061694d20a9340b7dbfdf5cd731a0cd839`, start 11:20 czasu lokalnego. Przed biegiem: brak procesu MediaStation i zadań `MediaStation-Check-*`. Dowody w `%LOCALAPPDATA%\MediaStation\logs\<katalog>` (`run.log`, `audio-tiles.jsonl`, `check-data-logs`).

| Scenariusz | Komenda | Wynik | Dowód |
|---|---|---|---|
| Przebiegi K, D, T (trzecie AC) | `powershell -NoProfile -ExecutionPolicy Bypass -File tools/check-audio-tiles.ps1 -CrashRecovery` | **fail** (exit 1, `VERDICT FAIL (1 problems)`) | `audio-tiles-20261125-102049` |
| Stand-iny Netflix i Moonlight, pokrycie zamknięcia (czwarte AC) | `... check-audio-tiles.ps1 -NetflixStandIn -MoonlightStandIn` | pass (exit 2, `VERDICT not applicable: stand-ins requested; stand-in assertions passed`, tak z założenia skryptu, linia 64 opisu) | `audio-tiles-20261125-102228` |
| Regresja restartu z nowym AudioRouterem | `... check-supervise.ps1` (bez `-Netflix`) | pass (exit 0, `VERDICT PASS`, kroki 1-9, krok 8 netflix not applicable: not requested) | `supervise-evidence-20261125102447` |

#### Awaria: `-CrashRecovery` (przebieg K, pierwszy krok), attempt 1
- Oczekiwano: start M1, ton A pod korzeniem RA z kopii `tones\tone-a.exe`, dalej asercje K, potem D i T.
- Zaobserwowano: `The application to execute does not exist: '...\tones\audio-probe.dll'.`, potem `PROBLEM: run aborted: could not start the tone tone-a under 7440: no pid in the output of spawn-tone`, `VERDICT FAIL (1 problems)`. Przebiegi K (dalsze kroki), D i T nie zostały wykonane na żywo, więc dziennik, sprzątanie i ostatnia szansa nie mają dowodu z żywego procesu.
- Prawdopodobna przyczyna (zgadnięcie): defekt skryptu testowego, a nie produktu. `tonesDir\tone-a.exe` to kopia samego apphosta `audio-probe.exe` (linie ~1010-1018 skryptu), który szuka `audio-probe.dll` obok siebie, a kopia go nie ma. Do naprawy w `tools/check-audio-tiles.ps1` (kopiować też `audio-probe.dll` i pliki `.runtimeconfig.json`/`.deps.json` albo publikować samodzielnie), dev ostrzegał, że gałąź na żywo nigdy nie była uruchomiona.
- Po biegu: brak procesów, zadania `MediaStation-Check-*` i katalogu `ms-check-audio-*` (skrypt posprzątał).

#### Notatki (attempt 1)
- Pierwszy bieg stand-inów (`audio-tiles-20261125-102135`) dał FAIL (`audio-probe.exe` nie istnieje), bo ten sam bieg skasowałem sam: przy przerwaniu sesji usunąłem jego katalog `ms-check-audio-*` w trakcie działania. To nie jest wynik kontroli; wynik w tabeli pochodzi z czystego biegu `...102228`.
- Gałęzie, które na żywo nie zaszły: wszystko po pierwszym kroku K (dziennik 3 wpisy, `audioStaleMuteCleanup`, `Cleared`/`KeptByRule`/`Unrecoverable`, `lastChanceUnmute` w D i T), czyli także te z listy planu „nie zachodzą na żywo” (pid użyty ponownie, dziennik nieczytelny, `timedOut`, `failed`). W biegu stand-inów oba drzewa miały sesję przed `CloseMainWindow`, więc wiersz `close not applicable ... no session` na żywo nie wystąpił (pokryty self-testem). Po zamknięciu 2 sesje, 0 wyciszonych.
- Najlepszy wysiłek z prawdziwym Netflixem i Moonlightem: nie uruchomiono (pierwszy krok `-CrashRecovery` nie przechodzi), do zbiorczego odbioru na UM760.

Attempt 1 verdict: fail (zastąpiony).

### Attempt 2

Etap E2E (`fp-e2e`, próba 2), 2026-11-25, ran on UM760 (MEDIASTATION, F7BSI, EliteMini Series; komenda z AGENTS.md), HEAD `bc0361de339f093d5dbcb02c1b76c170f2f739c8` (po dev #2), start 11:33 czasu lokalnego (logi mają czas UTC 10:33-10:39). Przed biegami: brak procesu MediaStation, zadań `MediaStation-Check-*` i katalogów `ms-check-*`. Po biegach: brak procesów MediaStation, `audio-probe` i tonów, brak zadań `MediaStation-Check-*`, brak `%LOCALAPPDATA%\MediaStation\audio-muted.json` użytkownika, drzewo robocze czyste. Dowody w `%LOCALAPPDATA%\MediaStation\logs\<katalog>`.

| Scenariusz | Komenda | Wynik | Dowód |
|---|---|---|---|
| Przebiegi K, D, T (trzecie AC) | `powershell -NoProfile -ExecutionPolicy Bypass -File tools/check-audio-tiles.ps1 -CrashRecovery` | **pass** (exit 0, `VERDICT PASS`) | `audio-tiles-20261125-103332` (`run.log`, `audio-tiles.jsonl`, `journal-*.json`, `check-data-logs`) |
| Stand-iny Netflix i Moonlight, pokrycie zamknięcia (czwarte AC) | `... check-audio-tiles.ps1 -NetflixStandIn -MoonlightStandIn` | **pass** (exit 2, `VERDICT not applicable: stand-ins requested; stand-in assertions passed`, wynik z założenia skryptu, przyjęty w Plan Change Log; zero `problem`) | `audio-tiles-20261125-103548` |
| Regresja restartu z nowym AudioRouterem | `... check-supervise.ps1` (bez `-Netflix`) | **pass** (exit 0, `VERDICT PASS`, kroki 1-7 i 9 pass, krok 8 netflix not applicable: not requested) | `supervise-evidence-20261125103758` |

Asercje żywe z logu aplikacji (`check-data-logs`, `audio-tiles.jsonl`):
- K po twardym zabiciu i starcie M2: `audioStaleMuteKeptByRule {pid: 14828 (ton A), rootPid: 11504}`, `audioStaleMuteUnrecoverable {exe: ...\tones\tone-c.exe}` (warn), `audioStaleMuteCleared {pid: 18524 (ton B), sessions: 1}`, `audioStaleMuteCleanup {entries: 3, cleared: 1, kept: 1, unrecoverable: 1}`; po zamknięciu M2 dziennik `[]` (`journal-K-after-close.json`). Wcześniejszy start M1 bez dziennika: `audioStaleMuteCleanup {entries: 0}`.
- D (`MEDIASTATION_DEBUG_CRASH=dispatcher:30`): `debugCrashScheduled {mode: dispatcher, delayMs: 30000}`, `dispatcherUnhandledException` (`DebugCrashException`), `lastChanceUnmute {outcome: completed, elapsedMs: 11}`; ton A odciszony, dziennik bez tonu A (`journal-D-after-crash.json`).
- T (`thread:30`): `debugCrashScheduled {mode: thread}`, `unhandledException {isTerminating: true}`, `lastChanceUnmute {outcome: completed, elapsedMs: 11}`; dziennik bez tonu (`journal-T-after-crash.json`). Kody wyjścia, mikser i hash `config\` ocenia skrypt (werdykt PASS), więc izolacja (config, log użytkownika, zadania, procesy) przeszła.
- Stand-iny: przed `CloseMainWindow` oba drzewa miały po 1 sesji, po zamknięciu 2 sesje, 0 wyciszonych.
- Po biegach dziennik użytkownika `%LOCALAPPDATA%\MediaStation\audio-muted.json` nie powstał.

Gałęzie, które na żywo nie zaszły (pokryte testami jednostkowymi): wiersz `info: close not applicable for <tree>: no session` (w biegu stand-inów oba drzewa miały sesję; pokryty self-testem), pid użyty ponownie z innym `startTime`, dziennik nieczytelny, przerwany i nieudany zapis, sesje z samym `IChannelAudioVolume`, ponawianie timera przy `AdoptionPending` i sufit 60 s, `lastChanceUnmute` `timedOut` i `failed`, proces bez dostępu do `OpenProcess`, wpis sprzątania rzucający wyjątek (`audioStaleMuteUnrecoverable` z wyjątku), przekazanie żądania w pętli portu poza przypadkiem `completed`.

Nie uruchomiono (do zbiorczego odbioru na UM760): best-effort z prawdziwym Netflixem (kopia profilu, kafelek 9230) i sprawdzenie mixera po nim, oraz prawdziwy Moonlight po awarii (not applicable: brak hosta w sondach E2E 10.5). W przebiegach wyciszano tylko tony z kopii exe pod własną nazwą (`tone-*.exe`), więc żaden prawdziwy `msedge.exe` ani `Moonlight.exe` nie został wyciszony.

E2E verdict: pass
