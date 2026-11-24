---
title: 'Kafelek Moonlighta bez klienta albo bez osiągalnego hosta: czytelny stan zamiast warn i unexpected'
type: 'bugfix'
ticket: '4'
created: '2026-11-24'
status: 'ready-for-dev'
baseline_revision: ''
route: 'full'
route_source: 'pinned'
risk: 'medium'
review: ''
review_source: ''
lenses_ran: []
review_loop_iteration: 0
followup_review_recommended: false
context: []
warnings: [oversized]
deferred: []
---

Maszyna planu: **UM760** (`MEDIASTATION`, płyta `F7BSI`, model `EliteMini Series`), sprawdzone poleceniem z AGENTS.md 2026-11-24. Na niej: `C:\Program Files\Moonlight Game Streaming\Moonlight.exe` 6.2.0.0; host strumienia to `alder` (odpowiada na 47989); prawdziwy `settings.json` bez `moonlightExe`, `startingTimeout` 30, `stoppingTimeout` 45.

<intent-contract>

## Intent

**Problem:** Kafelek `moonlight` z hostem, który nie ma czego uruchomić, daje dziś dwa `warn` na próbę: brak klienta to `moonlightStartFailed {clientNotFound}` i `commandFailed {errorCode: unexpected}` (kod awarii, DW-36), a nieosiągalny host to `moonlightStartFailed {windowTimeout}` i `commandFailed {windowNotFound}` (E2E 10.3). Czekanie hosta na okno (stałe 20 s) nie zależy od `startingTimeout`, więc przy krótszym terminie `Starting` kafelek wpada w `Failed` z `TimerElapsed`, bez powodu i bez `warn`. Zawieszone „Zamykanie” po Zamknij (DW-266, 45 s) dawał `MissingHostPort`, którego Moonlight już nie używa (10.3), a dziś nic tego nie pilnuje testem.

**Approach:** Rozstrzygnięcie AD-10 (decyzja 2026-11-24 (auto), w Notes epiki): bez nowego stanu, `Failed` z jednym `warn` po `CommandFailed` hosta z własnym kodem i wyjście przez AppMenu. Nowy `ErrorCode.ClientNotFound`. Wpis hosta `moonlightStartFailed` przechodzi na `info` z tą samą diagnostyką, więc jedynym `warn` próby jest `commandFailed` pętli. Czekanie na okno kończy się przed terminem `Starting`. Do tego testy przez pętlę i rozszerzenie `tools/check-moonlight-host.ps1` (M2: czas i Zamknij, nowe M3: brak klienta).

## Boundaries & Constraints

**Always:**
- Host raportuje fakty (AD-4): bez wyjątku przez port, bez znajomości stanu aplikacji. O `Failed` decyduje Orchestrator, a jego kod się nie zmienia.
- Jeden `warn` na przypadek to wpis pętli `commandFailed {cmdId, errorCode}`. Wpis hosta `moonlightStartFailed` zostaje z tymi samymi polami (`cmdId`, `appId`, `reason`, `path` / `failedStage` / `moonlightLogHints` / `windows` / `error`), ale na `Info`, dla każdego `reason`.
- Czekanie na okno: `MoonlightCli.WindowTimeout(int startingTimeoutSeconds)` = `Clamp(startingTimeoutSeconds − 2, 1, 20)` s. `CompositionRoot` liczy je z `config.Settings.StartingTimeout`, a host dostaje `TimeSpan` w konstruktorze. Margines 2 s pokrywa diagnostykę i `KillTree` przed terminem `Starting`.
- Kontrola kopiuje `settings.json` (jak `apps.json`) i przywraca go w `finally`. Zapisuje `moonlightExe` tylko w M3, a pozostałe pola zostawia bez zmian.
- Nowy kod i komentarze po angielsku; plan i Notes po polsku.

**Never:**
- Bez nowego stanu i bez `Unavailable` dla hosta, który jest (UX i AD-10). Bez zmian w `Orchestrator*.cs`, `MissingHostPort`, `NativeAppHost`, `tileView.ts` ani w poziomie `commandFailed` w `OrchestratorLoop`, czyli bez wyjątku poziomu dla jednego kodu (AD-10 odrzucił to przy `HostMissing`).
- Bez budowy DW-175 (`appStateChanged` do `failed` na `warn`): to epic-deploy-resilience.
- Bez nowego AD i bez edycji `architecture-mediastation.md`.
- Bez `quit` z limitem (wpis 6), adopcji (7) i Home (5).

## I/O & Edge-Case Matrix

| Scenario | Input / State | Expected Output / Behavior | Error Handling |
|----------|--------------|---------------------------|----------------|
| Brak klienta | `moonlightExe` = nieistniejąca ścieżka bezwzględna (albo brak pola i brak domyślnej instalacji), `LaunchApp` | bez procesu i `appLaunch`; `info moonlightStartFailed {reason: clientNotFound, path}`, `CommandFailed(ClientNotFound)`; pętla: `warn commandFailed {errorCode: clientNotFound}`, `appStateChanged starting>failed {cause: CommandFailed}` w tym samym kroku po odpowiedzi | dokładnie 1 `warn` w próbie |
| Nieosiągalny host | proces startuje, brak `SDL_app` | po `WindowTimeout(startingTimeout)` (domyślnie 20 s): kill drzewa, `info moonlightStartFailed {windowTimeout / exitedBeforeWindow, diagnostyka}`, `CommandFailed(WindowNotFound)`; `starting>failed {cause: CommandFailed}` przed terminem `Starting` | 1 `warn` (`commandFailed {windowNotFound}`) |
| Krótki termin | `startingTimeout` 10, brak okna | czekanie 8 s, `Failed` z `CommandFailed`; `TimerElapsed` startu anulowany, bez skutku | 1 `warn` |
| Termin ≤ 3 s | `startingTimeout` 1–3 | czekanie 1 s (dolna granica); przy 1–2 s może wygrać termin `Starting`, a spóźniony `CommandFailed` daje sam `warn` | — |
| Zamknij z `Failed` | po każdym z powyższych: `CloseApp` | `StopApp` → host bez sesji: `info processExited {cause: stop}`, `ProcessExited`, `CommandCompleted` → `stopping>notRunning` bez przesuwania zegara do `stoppingTimeout`; termin `Stopping` anulowany | 0 nowych `warn` |
| Uruchom ponownie z `Failed` | brak klienta, `RestartApp` | `failed>stopping>starting>failed`, znowu 1 `warn` `clientNotFound` | — |
| Inne powody | `unknownApp`, `processStartFailed` | `info moonlightStartFailed`, `CommandFailed(Unexpected)` (bez zmiany kodu) | 1 `warn` |
| Wyjątek seamu | rzuca np. nazwy środowiska | `error moonlightCommandFailed`, `CommandFailed(Unexpected)` (bez zmiany) | — |

</intent-contract>

## Code Map

- `src/MediaStation.Core/Contracts/Messages.cs:201-229` -- `enum ErrorCode`: dopisać na końcu `ClientNotFound` (XML doc PL jak sąsiednie). Schematy idą z enumu przy buildzie (`web/contracts` nie jest w repo), `web/src` nie używa `errorCode`.
- `src/MediaStation.App/Hosts/Moonlight/MoonlightHost.cs:34,58-100,470-480,561-579` -- stała `WindowTimeout` → pole z konstruktora; `FailWith`: `_log.Warn` → `_log.Info`, mapowanie `clientNotFound` → `ClientNotFound`, okno → `WindowNotFound`, reszta → `Unexpected`. `Fail` (`moonlightCommandFailed`, error) bez zmian. Zaktualizować komentarz klasy.
- `src/MediaStation.App/Hosts/Moonlight/MoonlightCli.cs` -- czyste helpery; tu `WindowTimeout(int)`.
- `src/MediaStation.App/CompositionRoot.cs:471-501` -- `CreateMoonlightHost`: przekazać `MoonlightCli.WindowTimeout(config.Settings.StartingTimeout)`.
- `src/MediaStation.App/Orchestrator/OrchestratorLoop.cs:151-174,283-293` -- tylko do odczytu: `appStateChanged` (`info`, `cause` = typ wiadomości) i `warn commandFailed {cmdId, errorCode}`.
- `src/MediaStation.Core/Orchestrator/Orchestrator.Failures.cs` (`OnCommandFailed`, `EnterFailed` anuluje termin startu), `Orchestrator.Stop.cs` (`OnStop` z `Failed`, `OnStopped` anuluje termin `Stopping`), `Orchestrator.Timers.cs` -- tylko do odczytu: zachowanie potrzebne już jest.
- `tests/MediaStation.Core.Tests/MoonlightHostTests.cs:576-610` -- `Rig` (`FakeProcess`, `FakeWindows`, `RecordingLog`, `FakeTimeProvider`); poprawić asercje `Warn` → `Info` i kod `clientNotFound`, dodać parametr czasu okna.
- `tests/MediaStation.Core.Tests/OrchestratorLoopTests.cs:998-1058` (`Missing_host_start_failure_returns_to_the_queue_as_failed`) -- wzór pętli z `CommandRouter`, `TimerScheduler` na `FakeTimeProvider` i `RecordingLog`.
- `tests/MediaStation.Core.Tests/CoreMessageContractTests.cs:1231-1241` -- przypięta lista kodów schematu `command-failed`.
- `tools/check-moonlight-host.ps1` -- `Get-FailureProblems` (wymaga dziś `warn`), `Get-UnexpectedLogProblems -AllowedCommandErrors`, `Write-Apps`, `Send-ShellKey`/`Send-MenuKey`, backup `apps.json` (`$hadApps`, `.restore-bak`, `finally`), M2 (linie 471-497), `-SelfTest` (161-216). AppMenu z `Failed` otwiera zwykłe OK z fokusem na „Uruchom ponownie”, więc Zamknij to Down i OK.
- `tools/MediaStation.Checks.psm1:639` -- `Get-MoonlightClientPath` (bez zmian; M3 go nie potrzebuje).

## Tasks & Acceptance

**Execution:**
- [ ] `src/MediaStation.Core/Contracts/Messages.cs` -- `ErrorCode.ClientNotFound` („plik klienta aplikacji natywnej, np. `Moonlight.exe`, nie istnieje”) -- czytelny kod zamiast `unexpected` (DW-36).
- [ ] `src/MediaStation.App/Hosts/Moonlight/MoonlightCli.cs` -- `internal static TimeSpan WindowTimeout(int startingTimeoutSeconds)` według Always -- czekanie kończy się w terminie startu.
- [ ] `src/MediaStation.App/Hosts/Moonlight/MoonlightHost.cs` -- parametr `TimeSpan windowTimeout` (walidacja > 0) zamiast stałej, `FailWith` na `Info` z mapą kodów z macierzy, komentarz klasy -- jeden `warn` na próbę.
- [ ] `src/MediaStation.App/CompositionRoot.cs` -- przekazanie `WindowTimeout(config.Settings.StartingTimeout)` -- podłączenie.
- [ ] `tests/MediaStation.Core.Tests/MoonlightCliTests.cs` -- `WindowTimeout`: 30→20, 22→20, 10→8, 3→1, 1→1, 600→20.
- [ ] `tests/MediaStation.Core.Tests/MoonlightHostTests.cs` -- istniejące testy niepowodzeń: `moonlightStartFailed` na `Info`, kod `ClientNotFound` dla `clientNotFound`, `WindowNotFound` / `Unexpected` jak w macierzy; nowy test: host z `windowTimeout` 8 s nie odpowiada przed 8 s, a po 8 s daje `CommandFailed(WindowNotFound)`; brak `Warn` w logu hosta dla każdego `reason`.
- [ ] `tests/MediaStation.Core.Tests/MoonlightFailedStartLoopTests.cs` (nowy) -- pętla jak w `Missing_host_start_failure_returns_to_the_queue_as_failed`, ale z prawdziwym `MoonlightHost` na fake'ach rigu (rig albo jego fake'i wydzielić jako `internal`, jeśli trzeba). Przypadki z macierzy: brak klienta, brak okna przy `startingTimeout` 30 i 10, Zamknij z `Failed` (oba), Uruchom ponownie przy braku klienta. Asercje na log i snapshoty: dokładnie jeden wpis `Warn`+ na próbę (`commandFailed` z kodem), `starting>failed` z `cause: CommandFailed` przy czasie zegara < `startingTimeout`, Zamknij → `notRunning` bez przesunięcia zegara, bez nowego `Warn` -- powierzchnia z verify (log i stan kafelka).
- [ ] `tests/MediaStation.Core.Tests/CoreMessageContractTests.cs` -- lista kodów `command-failed` z `clientNotFound`; serializacja `CommandFailed(…, ClientNotFound)` → `"errorCode":"clientNotFound"`.
- [ ] `tools/check-moonlight-host.ps1` -- nagłówek (10.4, M3, `settings.json` kopiowany i przywracany). Verdykty: `Get-FailureProblems` przyjmuje `-Reasons` i `-ErrorCode`, bez wymogu poziomu `moonlightStartFailed`; nowe `Get-SingleWarnProblems` (dokładnie jeden `warn`/`error` poza `appIconMissing`, a jest to `commandFailed` z oczekiwanym `errorCode`); `Get-FailTimingProblems` (od `starting` do `failed` w ts logu < limit, `cause` = `CommandFailed`); `Get-CloseFromFailedProblems` (`failed>stopping>notRunning`, bez `warn` po Zamknij). M2: limit = `startingTimeout` z prawdziwego `settings.json` (domyślnie 30), potem OK na kafelku `Failed`, Down, OK (Zamknij) → `notRunning` w 10 s. M3 (biegnie zawsze, nie potrzebuje hosta): `settings.json` = prawdziwy z `moonlightExe` = `<evidenceDir>\no-such-client\Moonlight.exe`, kafelek z hostem i aplikacją M1, OK → `failed` w 5 s, `reason: clientNotFound` z tą ścieżką, `moonlightHostEnabled.clientExe` = `null`, bez `appLaunch` i procesu Moonlight, zrzut `m3-failed.png`, Zamknij jak w M2. `-SelfTest`: nowe przypadki każdej funkcji (dobry przebieg, dwa `warn`, zły kod, `TimerElapsed`, za późno, Zamknij z `warn`, brak `notRunning`). PASS wymienia M3 -- powtarzalny E2E wpisu.

**Acceptance Criteria:**
- Given zbudowana aplikacja i `dotnet test`, when biegną testy pętli z prawdziwym `MoonlightHost`, then każdy przypadek macierzy ma w logu dokładnie jeden wpis `warn` (`commandFailed` z `clientNotFound` albo `windowNotFound`), `starting>failed` z `cause: CommandFailed` przed `startingTimeout`, a Zamknij z `Failed` daje `notRunning` bez dojścia do `stoppingTimeout`.
- Given UM760 bez MediaStation i Moonlighta, when `tools/check-moonlight-host.ps1` wykonuje M3 (`moonlightExe` na nieistniejący plik), then OK na kafelku daje `failed` w 5 s z jednym `warn` `commandFailed {errorCode: clientNotFound}`, kafelek pokazuje stan Failed z DESIGN („Nie odpowiada”, „Coś się zacięło. Wciśnij OK”) na `m3-failed.png`, Zamknij z AppMenu daje `notRunning` w 10 s, a `settings.json` po przebiegu jest bajt w bajt taki jak przed nim.
- Given ten przebieg, when kontrola wykonuje M2 (host `mediastation-no-such-host.invalid`), then `starting>failed` z `cause: CommandFailed` przychodzi przed `startingTimeout` od `starting`, z jednym `warn` `commandFailed {errorCode: windowNotFound}`, bez procesu Moonlight, a Zamknij z AppMenu daje `notRunning` w 10 s bez nowego `warn`.
- Given ten przebieg z odpowiadającym `alder`, when kontrola wykonuje M1, then M1 przechodzi jak w 10.3 (regresja).

## Implementation Notes

## Plan Change Log

## Review Triage Log

## Design Notes

- **Który `warn` zostaje (2026-11-24 (auto)).** Pętla loguje `commandFailed` jako `warn` dla każdego kodu. AD-10 odrzucił wyjątek poziomu dla jednego kodu, a AD-14 liczy `commandFailed` jako własny `warn` przyczyny. Dlatego na `info` schodzi wpis hosta, który niesie diagnostykę, a `warn` daje pętla. Kod błędu odróżnia przewidziany brak klienta od awarii (DW-36), bez nowego pola `appId` w `commandFailed`, bo `cmdId` wiąże go z `moonlightStartFailed`.
- **Nowy kod, a nie istniejący.** `WindowNotFound` dotyczy okna komendy, a `Unexpected` znaczy awarię. `ClientNotFound` jest małą zmianą kontraktu w Core (schemat z enumu), bez nowego AD, jak `CdpUnavailable` i `AudioUnavailable`.
- **„Zamknij kończy w `stoppingTimeout`, a nie po 45 s” (verify).** `stoppingTimeout` to 45 s, więc rozumiemy to tak: Zamknij kończy się potwierdzeniem hosta, długo przed terminem `Stopping`. Na żywo verify mówi „w kilka sekund”, a kontrola daje na to 10 s. Zachowanie daje już host bez sesji (10.3), a ten wpis dokłada test i kontrolę.
- **Po DW-175** (epic-deploy-resilience) każde wejście w `Failed` dostanie drugi `warn` (`appStateChanged` do `failed`). Wtedy `Get-SingleWarnProblems` i nowe testy pętli trzeba poprawić, a AD-14 każe tamtej budowie przejrzeć kontrole.
- **Poza zakresem:** `NativeAppHost` przy braku `exe` nadal daje `nativeStartFailed` na `warn` i `Unexpected` (Never). To kandydat do osobnego wpisu.

## Verification

**Commands:**
- `dotnet build` -- expected: 0 błędów, 0 ostrzeżeń.
- `dotnet test` -- expected: wszystkie przechodzą. Wyjątek: gdy pada tylko `ForegroundTextSinkNotepadTests.A_burst_of_keys_queued_without_waiting_reaches_a_real_notepad_in_order`, powtórzyć go 3 razy i zapisać „intermittent, DW-301”; nie blokuje. Każdy inny padający test blokuje (nazwa i 3 powtórki).
- `powershell -NoProfile -ExecutionPolicy Bypass -File tools/check-moonlight-host.ps1 -SelfTest` i `pwsh -NoProfile -File tools/check-moonlight-host.ps1 -SelfTest` -- expected: exit 0.
- `powershell -NoProfile -ExecutionPolicy Bypass -File tools/check-checks-module.ps1` i `tools/check-run-entries.ps1`, potem `pwsh -NoProfile -File` z tymi samymi dwoma -- expected: każdy exit 0 (merge check `tools/*.ps1`).

**E2E (fp-e2e stage):**
- `dotnet publish src/MediaStation.App -c Release -r win-x64 --self-contained true`, potem `powershell -NoProfile -ExecutionPolicy Bypass -File tools/check-moonlight-host.ps1` na UM760 -- expected: exit 0 z M1, M2 i M3 (AC 2–4); zrzuty `m2-failed.png` i `m3-failed.png` obejrzane (stan Failed z DESIGN). Gdy `alder` nie odpowiada, M1 jest not applicable z powodem, a M2 i M3 dają werdykt. Exit 2 to could-not-run, nie porażka. Po przebiegu `settings.json` i `apps.json` mają takie same sumy SHA-256 jak przed nim.
- Gałęzie, które na żywo nie wystąpią, zapisać jawnie: `exitedBeforeWindow` (UM760 daje `windowTimeout`), krótki `startingTimeout` i dolna granica 1 s (tylko testy jednostkowe), Uruchom ponownie z `Failed` (test pętli). Prawdziwy pilot i TV są w odbiorze epiki na UM760.

## Auto Run Result

Status: ready-for-dev (2026-11-24, UM760: MEDIASTATION, F7BSI, EliteMini Series; etap planu, „Halt after planning”).

Plan gotowy do budowy (route `full`, pinned; risk `medium` jak w drzewie). Decyzje (auto) planu do listy odbioru epiki: nowy `ErrorCode.ClientNotFound`; jedynym `warn` próby jest `commandFailed` pętli, a `moonlightStartFailed` hosta schodzi na `info`; czekanie na okno = `startingTimeout` − 2 s, w granicach 1–20 s; Zamknij z `Failed` „w kilka sekund” zamiast dosłownego „w `stoppingTimeout`”; `check-moonlight-host.ps1` dostaje M3 (brak klienta, `settings.json` kopiowany i przywracany) oraz czas i Zamknij w M2. Rozstrzygnięcie AD-10 dopisane w Notes epiki jako `(auto)`. `followup_review_recommended` zostaje `false` (ustawia go tylko Finalize kroku 4).
