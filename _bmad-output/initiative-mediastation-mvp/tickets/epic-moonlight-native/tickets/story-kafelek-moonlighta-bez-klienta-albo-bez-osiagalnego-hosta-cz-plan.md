---
title: 'Kafelek Moonlighta bez klienta albo bez osiągalnego hosta: czytelny stan zamiast warn i unexpected'
type: 'bugfix'
ticket: '4'
created: '2026-11-24'
status: 'built'
baseline_revision: 'baba5714875b71034b48fd38720001adb060ecec'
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
- [x] `src/MediaStation.Core/Contracts/Messages.cs` -- `ErrorCode.ClientNotFound` („plik klienta aplikacji natywnej, np. `Moonlight.exe`, nie istnieje”) -- czytelny kod zamiast `unexpected` (DW-36).
- [x] `src/MediaStation.App/Hosts/Moonlight/MoonlightCli.cs` -- `internal static TimeSpan WindowTimeout(int startingTimeoutSeconds)` według Always -- czekanie kończy się w terminie startu.
- [x] `src/MediaStation.App/Hosts/Moonlight/MoonlightHost.cs` -- parametr `TimeSpan windowTimeout` (walidacja > 0) zamiast stałej, `FailWith` na `Info` z mapą kodów z macierzy, komentarz klasy -- jeden `warn` na próbę.
- [x] `src/MediaStation.App/CompositionRoot.cs` -- przekazanie `WindowTimeout(config.Settings.StartingTimeout)` -- podłączenie.
- [x] `tests/MediaStation.Core.Tests/MoonlightCliTests.cs` -- `WindowTimeout`: 30→20, 22→20, 10→8, 3→1, 1→1, 600→20.
- [x] `tests/MediaStation.Core.Tests/MoonlightHostTests.cs` -- istniejące testy niepowodzeń: `moonlightStartFailed` na `Info`, kod `ClientNotFound` dla `clientNotFound`, `WindowNotFound` / `Unexpected` jak w macierzy; nowy test: host z `windowTimeout` 8 s nie odpowiada przed 8 s, a po 8 s daje `CommandFailed(WindowNotFound)`; brak `Warn` w logu hosta dla każdego `reason`.
- [x] `tests/MediaStation.Core.Tests/MoonlightFailedStartLoopTests.cs` (nowy) -- pętla jak w `Missing_host_start_failure_returns_to_the_queue_as_failed`, ale z prawdziwym `MoonlightHost` na fake'ach rigu (rig albo jego fake'i wydzielić jako `internal`, jeśli trzeba). Przypadki z macierzy: brak klienta, brak okna przy `startingTimeout` 30 i 10, Zamknij z `Failed` (oba), Uruchom ponownie przy braku klienta. Asercje na log i snapshoty: dokładnie jeden wpis `Warn`+ na próbę (`commandFailed` z kodem), `starting>failed` z `cause: CommandFailed` przy czasie zegara < `startingTimeout`, Zamknij → `notRunning` bez przesunięcia zegara, bez nowego `Warn` -- powierzchnia z verify (log i stan kafelka).
- [x] `tests/MediaStation.Core.Tests/CoreMessageContractTests.cs` -- lista kodów `command-failed` z `clientNotFound`; serializacja `CommandFailed(…, ClientNotFound)` → `"errorCode":"clientNotFound"`.
- [x] `tools/check-moonlight-host.ps1` -- nagłówek (10.4, M3, `settings.json` kopiowany i przywracany). Verdykty: `Get-FailureProblems` przyjmuje `-Reasons` i `-ErrorCode`, bez wymogu poziomu `moonlightStartFailed`; nowe `Get-SingleWarnProblems` (dokładnie jeden `warn`/`error` poza `appIconMissing`, a jest to `commandFailed` z oczekiwanym `errorCode`); `Get-FailTimingProblems` (od `starting` do `failed` w ts logu < limit, `cause` = `CommandFailed`); `Get-CloseFromFailedProblems` (`failed>stopping>notRunning`, bez `warn` po Zamknij). M2: limit = `startingTimeout` z prawdziwego `settings.json` (domyślnie 30), potem OK na kafelku `Failed`, Down, OK (Zamknij) → `notRunning` w 10 s. M3 (biegnie zawsze, nie potrzebuje hosta): `settings.json` = prawdziwy z `moonlightExe` = `<evidenceDir>\no-such-client\Moonlight.exe`, kafelek z hostem i aplikacją M1, OK → `failed` w 5 s, `reason: clientNotFound` z tą ścieżką, `moonlightHostEnabled.clientExe` = `null`, bez `appLaunch` i procesu Moonlight, zrzut `m3-failed.png`, Zamknij jak w M2. `-SelfTest`: nowe przypadki każdej funkcji (dobry przebieg, dwa `warn`, zły kod, `TimerElapsed`, za późno, Zamknij z `warn`, brak `notRunning`). PASS wymienia M3 -- powtarzalny E2E wpisu.

**Acceptance Criteria:**
- Given zbudowana aplikacja i `dotnet test`, when biegną testy pętli z prawdziwym `MoonlightHost`, then każdy przypadek macierzy ma w logu dokładnie jeden wpis `warn` (`commandFailed` z `clientNotFound` albo `windowNotFound`), `starting>failed` z `cause: CommandFailed` przed `startingTimeout`, a Zamknij z `Failed` daje `notRunning` bez dojścia do `stoppingTimeout`.
- Given UM760 bez MediaStation i Moonlighta, when `tools/check-moonlight-host.ps1` wykonuje M3 (`moonlightExe` na nieistniejący plik), then OK na kafelku daje `failed` w 5 s z jednym `warn` `commandFailed {errorCode: clientNotFound}`, kafelek pokazuje stan Failed z DESIGN („Nie odpowiada”, „Coś się zacięło. Wciśnij OK”) na `m3-failed.png`, Zamknij z AppMenu daje `notRunning` w 10 s, a `settings.json` po przebiegu jest bajt w bajt taki jak przed nim.
- Given ten przebieg, when kontrola wykonuje M2 (host `mediastation-no-such-host.invalid`), then `starting>failed` z `cause: CommandFailed` przychodzi przed `startingTimeout` od `starting`, z jednym `warn` `commandFailed {errorCode: windowNotFound}`, bez procesu Moonlight, a Zamknij z AppMenu daje `notRunning` w 10 s bez nowego `warn`.
- Given ten przebieg z odpowiadającym `alder`, when kontrola wykonuje M1, then M1 przechodzi jak w 10.3 (regresja).

## Implementation Notes

Zbudowano na UM760 (`MEDIASTATION`, `F7BSI`, `EliteMini Series`), 2026-11-24, baseline `baba5714875b71034b48fd38720001adb060ecec`.

- `ErrorCode.ClientNotFound` na końcu enumu (`Messages.cs`). `MoonlightCli.WindowTimeout(int)` = `Clamp(startingTimeout − 2, 1, 20)` s. `MoonlightHost` bierze `TimeSpan windowTimeout` w konstruktorze (walidacja > 0), `FailWith` loguje `moonlightStartFailed` na `Info` i mapuje `clientNotFound` → `ClientNotFound`, `windowTimeout` / `exitedBeforeWindow` → `WindowNotFound`, reszta → `Unexpected`. `CompositionRoot` liczy okno z `config.Settings.StartingTimeout`.
- Testy: `MoonlightHostTests` (Info zamiast Warn, kod `ClientNotFound`, nowe: okno 8 s i teoria „żaden powód nie daje `Warn` hosta”); `Rig`, `FakeProcess` i `FakeWindows` są teraz `internal` (z parametrem `windowTimeout` i hakiem `Forward`), żeby użył ich `MoonlightFailedStartLoopTests` (prawdziwy `MoonlightHost` pod prawdziwym `OrchestratorLoop` i `CommandRouter` na fake'owym zegarze: brak klienta, brak okna przy `startingTimeout` 30 i 10, Zamknij z `Failed` bez przesunięcia zegara, Uruchom ponownie); `MoonlightCliTests` (`WindowTimeout`); `CoreMessageContractTests` (lista kodów, serializacja `clientNotFound`).
- `tools/check-moonlight-host.ps1`: `Get-FailureProblems -Reasons` (poziom `moonlightStartFailed` nie ma znaczenia), `Get-SingleWarnProblems`, `Get-FailTimingProblems`, `Get-CloseFromFailedProblems`, `Get-NoClientProblems` plus `Get-EntryTime`; M2 ma limit `startingTimeout` z prawdziwego `settings.json` i Zamknij z `Failed`; nowe M3 (`settings.json` kopiowany, `moonlightExe` na nieistniejący plik, przywracany w `finally` razem ze sprzątaniem po przerwanym przebiegu). Komunikaty o czasie używają kultury bieżącej (`45,0`), więc asercja self-testu sprawdza prefiks „Zamknij took 45”.
- Weryfikacja na UM760: `dotnet build MediaStation.slnx` 0 błędów, 0 ostrzeżeń; `dotnet test MediaStation.slnx` 4042 testów, 0 niepowodzeń (test Notatnika DW-301 przeszedł); `check-moonlight-host.ps1 -SelfTest` exit 0 w `powershell` i `pwsh`; `check-checks-module.ps1` i `check-run-entries.ps1` exit 0 w obu. E2E (żywe M1–M3, publish Release) zostaje dla etapu `fp-e2e`.
- Audyt macierzy: każdy wiersz ma test, który się wykonał (brak klienta, nieosiągalny host 30 s i 10 s, termin ≤ 3 s przez `WindowTimeout` 3→1 i 1→1, Zamknij z `Failed` w obu, Uruchom ponownie, inne powody, wyjątek seamu).

## Plan Change Log

## Review Triage Log

### 2026-11-24 — Review pass
- verdicts: 28 findings — high 0, medium 2, low 10, false 14, maybe-false 2
- findings:
  - Blind Hunter (12):
    - `[low]` `[reject]` Zacisk `WindowTimeout` daje 1 s dla `startingTimeout` 1–2, więc porażka może przyjść po terminie — to wiersz „Termin ≤ 3 s” macierzy planu (spóźniony `CommandFailed` daje sam `warn`); poprawka (przeliczanie lub walidacja `startingTimeout`) dodałaby gałąź, a termin < 3 s jest nierealny w użyciu.
    - `[maybe-false]` `[reject]` Margines 2 s nie jest sprawdzony na prawdziwym zabiciu drzewa — ścieżka porażki woła `KillTree` bez czekania na wyjście (5 s czekania jest tylko w `StopSessionAsync`), a M2 na żywo mierzy `starting>failed` względem `startingTimeout`; gdyby zachodziło, byłoby `low` (`TimerElapsed` i `Failed` bez `warn` po spóźnieniu, wykryte przez kontrolę).
    - `[false]` `[reject]` Ścieżka wyjątku (`Fail`) może dać dwa `warn` — zmiana nie dotyczy `Fail`, a macierz wprost zostawia wyjątek seamu jako `error moonlightCommandFailed` plus `CommandFailed(Unexpected)` „bez zmiany”.
    - `[low]` `[patch]` Przypadek `processStartFailed` w teorii bez ustawienia — dopisany komentarz, że start bez przygotowanego procesu zwraca null.
    - `[false]` `[reject]` Zejście na `Info` ukrywa diagnostykę, jeśli log ma wyższy próg — w `src` nie ma progu poziomu (zapisuje wszystko), a `moonlightHostEnabled` i `appLaunch` są `Info` i kontrola na nich polega.
    - `[low]` `[patch]` M3 „nie potrzebuje hosta”, a używa `$MoonlightHost` — kafelek M3 dostał `$MissingHost` (klient jest sprawdzany przed połączeniem), nagłówek mówi „bez osiągalnego hosta”; wymóg nazwy hosta i klienta dla M1/M2 zostaje.
    - `[low]` `[patch]` Odtworzenie `settings.json.restore-bak` po przerwanym M3 następowało za M1 — przeniesione przed `$hadSettings`, więc przebieg startuje od prawdziwego pliku.
    - `[false]` `[reject]` `Write-SettingsWithClient` przepisuje JSON użytkownika — plik przywraca kopia bajt w bajt, a zapis dotyczy tylko M3; błąd odczytu kończy M3 jako problem przebiegu.
    - `[low]` `[patch]` Komentarz `ErrorCode.ClientNotFound` po polsku wbrew AGENTS.md — przepisany po angielsku (łącznie z E8).
    - `[false]` `[reject]` Brak mapowania `clientNotFound` w web/UI — `web/src` nie używa `errorCode` (plan, Code Map), a stan `Failed` kafelka jest ten sam dla każdego kodu.
    - `[false]` `[reject]` Nawigacja AppMenu w `Close-FailedTile` na sztywno — zła pozycja nie daje fałszywego PASS: bez `stopping>notRunning` w 10 s kontrola zgłasza problem (`Get-CloseFromFailedProblems`); nawigację sprawdza E2E.
    - `[false]` `[reject]` `StateTrail` może rzucić na wadliwym wpisie — pomocnik testu czyta wpisy `appStateChanged`, które pętla zawsze pisze z `to`; błąd byłby głośny, nie ukryty.
  - Edge Case Hunter (8):
    - `[medium]` `[patch]` Zegar fake w `AdvanceUntil` pętli (krok 100 ms i 2 ms snu) może wyprzedzić wątek odpytywania hosta pod obciążeniem, a termin `Starting` 10 s wygrałby (`TimerElapsed`) — flaky test; krok snu 5 ms i komentarz.
    - `[low]` `[patch]` `stoppedDuringStart` bez asercji poziomu `Info` — dopisana asercja w teście `Stop_during_the_window_wait...`.
    - `[low]` `[reject]` Czekanie na okno zaczyna się po zatrzymaniu poprzedniej sesji tej samej aplikacji — Orchestrator zawsze przechodzi przez `Stopping` (host nie ma wtedy sesji); to obrona przed wyścigiem, a poprawka (odejmowanie czasu) dodałaby stan.
    - `[low]` `[patch]` Przerwany M3 bez oryginalnego `settings.json` zostawia wygenerowany plik — część o kolejności odtwarzania poprawiona (jak wyżej); wykrywanie wygenerowanego pliku po ścieżce odrzucone jako zbędna złożoność, bo `finally` go usuwa.
    - `[low]` `[patch]` Zalegająca kopia ustawień psuła wybór M1 — ta sama poprawka kolejności co wyżej.
    - `[false]` `[reject]` Odczyt/zapis JSON ustawień (nieczytelny, daty) — jak wiersz Blind Hunter 8.
    - `[maybe-false]` `[reject]` Margines 2 s nie obejmuje startu procesu i diagnostyki — jak wiersz Blind Hunter 2; M2 na żywo to zmierzy, a skutek byłby `low`.
    - `[low]` `[patch]` Opis `ClientNotFound` sugeruje klienta natywnego, a emituje go tylko `MoonlightHost` — opis przepisany („today only Moonlight.exe, from MoonlightHost”); `NativeAppHost` poza zakresem (Never).
  - Verification Gap (1 + 1):
    - `[medium]` `[patch]` Okablowanie `CompositionRoot` → `WindowTimeout(config.Settings.StartingTimeout)` nie ma testu, który padłby przy stałej albo innym ustawieniu — dopisana asercja w `CompositionRootStartupOrderTests` obok `moonlightExe`.
    - `[false]` `[reject]` Asercja `elapsed < startingTimeout` liczy od `Rig.Started` — pętla startuje na tym samym zegarze bez przesunięcia, więc czasy są równe (lens sam to zapisał jako niewadę).
  - Intent Alignment (6, opisowe):
    - `[false]` `[reject]` Brak zmian w web/linii stanu kafelka — Never planu zakazuje zmian w `tileView.ts`; stan `Failed` z DESIGN już istnieje, a `m3-failed.png` ogląda E2E.
    - `[false]` `[reject]` Ścieżka klienta w `settings.json`, nie `apps.json` — rozstrzygnięte w briefie (`moonlightExe`), kontrola sama wskazuje nieistniejący plik.
    - `[false]` `[reject]` Jedyny `warn` to `commandFailed` pętli, nie osobny `warn` wejścia w `Failed` — decyzja planu `(auto)` zapisana w Notes epiki; testy liczą wszystkie `warn`.
    - `[false]` `[reject]` Zapisu `(auto)` w Notes epiki nie ma w diffie — wpis jest od `baba571` (przed baseline).
    - `[false]` `[reject]` Weryfikacja na żywo poza diffem — należy do etapu `fp-e2e` (Append Steps), a verify części jednostkowej spełniają testy pętli.
    - `[false]` `[reject]` „Po terminie startu” a mechanizm okna `startingTimeout − 2 s` — host kończy przed terminem `Starting`, tak jak opisuje plan; test asercją czasu < `startingTimeout`.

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

Status: built (2026-11-24, UM760: MEDIASTATION, F7BSI, EliteMini Series; etap dev, review `thorough`).

**Zmiana.** Kafelek `moonlight` bez klienta albo bez osiągalnego hosta kończy w `Failed` z jednym `warn` (`commandFailed` pętli z kodem `clientNotFound` albo `windowNotFound`), a Zamknij z `Failed` wraca do `NotRunning` po potwierdzeniu hosta, bez dojścia do `stoppingTimeout`. Wpis hosta `moonlightStartFailed` schodzi na `info` (zachowuje diagnostykę), czekanie hosta na okno `SDL_app` to `startingTimeout − 2 s` w granicach 1–20 s, więc porażka przychodzi przed terminem `Starting`.

**Pliki.**
- `src/MediaStation.Core/Contracts/Messages.cs` -- `ErrorCode.ClientNotFound`.
- `src/MediaStation.App/Hosts/Moonlight/MoonlightCli.cs` -- `WindowTimeout(int)`.
- `src/MediaStation.App/Hosts/Moonlight/MoonlightHost.cs` -- `windowTimeout` w konstruktorze, `moonlightStartFailed` na `Info`, mapa kodów.
- `src/MediaStation.App/CompositionRoot.cs` -- okno z `config.Settings.StartingTimeout`.
- `tests/MediaStation.Core.Tests/MoonlightFailedStartLoopTests.cs` (nowy), `MoonlightHostTests.cs`, `MoonlightCliTests.cs`, `CoreMessageContractTests.cs`, `CompositionRootStartupOrderTests.cs` -- testy pętli z prawdziwym hostem, poziomy i kody, `WindowTimeout`, kontrakt, pin okablowania.
- `tools/check-moonlight-host.ps1` -- verdykty czasu, pojedynczego `warn` i Zamknij z `Failed`; M2 rozszerzone, nowe M3 (brak klienta, `settings.json` kopiowany i przywracany).

**Review (4 soczewki, 28 wpisów).** Patche (8 wpisów): 2 `medium` (pin okablowania `WindowTimeout(config.Settings.StartingTimeout)`; krok zegara fake w pętli testów, żeby termin `Starting` nie wyprzedził wątku hosta) i 6 `low` (komentarz przypadku `processStartFailed`, M3 z hostem `$MissingHost` i dokładniejszy nagłówek, odtworzenie kopii `settings.json` przed `$hadSettings`, angielski opis `ClientNotFound`, asercja `Info` dla `stoppedDuringStart`, ta sama kolejność odtwarzania w drugim wpisie krawędziowym). Odroczone: 0 (`deferred: []`). Odrzucone z powodem: zacisk 1 s dla `startingTimeout` ≤ 2 (wiersz macierzy), margines 2 s i start procesu przed oknem (mierzy to M2 na żywo; skutek `low`), poprzednia sesja przed oknem (Orchestrator przechodzi przez `Stopping`), a także 14 `false`: wyjątek seamu bez zmiany, próg poziomu logu (brak), przepisanie JSON ustawień, mapowanie w web (`web/src` nie używa `errorCode`), nawigacja AppMenu bez fałszywego PASS, pomocnik `StateTrail`, asercja `elapsed` na tym samym zegarze i sześć opisowych rozbieżności zamiaru (Never planu, brief, decyzja `(auto)` w Notes od `baba571`, E2E w osobnym etapie). Pełne wiersze w `## Review Triage Log`.

**Zalecenie przeglądu niezależnego: `followup_review_recommended: true`.** Zapatchowane: 0 `high`, 2 `medium`. Niezweryfikowane ryzyko: margines 2 s między końcem czekania hosta (diagnostyka, `KillTree`, start procesu) a terminem `Starting` sprawdzają tylko testy na fake'owym zegarze i procesie; prawdziwy czas daje dopiero M2 na żywo (E2E). Patch kroku zegara w teście pętli (`Thread.Sleep(5)`) zmniejsza, ale nie wyklucza flaky na mocno obciążonej maszynie.

**Weryfikacja na UM760** (po patchach): `dotnet build MediaStation.slnx` 0 błędów, 0 ostrzeżeń; `dotnet test MediaStation.slnx` 4042 testy, 0 niepowodzeń (w tym `ForegroundTextSinkNotepadTests...`, DW-301 nie wystąpił); `check-moonlight-host.ps1 -SelfTest` exit 0 w `powershell` i `pwsh`; `check-checks-module.ps1` i `check-run-entries.ps1` exit 0 w obu; parser PowerShell bez błędów. Nie uruchamiano aplikacji ani żywych kontroli (etap `fp-e2e`).

**Ryzyka rezydualne.** Żywe M1–M3 i zrzuty `m2-failed.png`, `m3-failed.png` czekają na E2E; nawigacja AppMenu z `Failed` (OK, Down, OK) jest sprawdzona dopiero tam. `NativeAppHost` przy braku `exe` nadal daje `warn` i `Unexpected` (poza zakresem). Po DW-175 trzeba poprawić `Get-SingleWarnProblems` i testy pętli (drugi `warn` przy wejściu w `Failed`).

## E2E checks

### Attempt 1

Maszyna: **UM760** (`MEDIASTATION`, `F7BSI`, `EliteMini Series`), HEAD `c04dd1eebf5c53848919831edd059a2afd7d9841`, 2026-11-24 13:18-13:21 (czas lokalny). Build: `dotnet publish src/MediaStation.App -c Release -r win-x64 --self-contained true` exit 0. Tryb monitora bez zmian (AMD Radeon 760M 3840x2160@60).

| Scenariusz | Polecenie / działanie | Wynik | Dowód |
|---|---|---|---|
| M1 regresja (odpowiadający host) | `powershell -NoProfile -ExecutionPolicy Bypass -File tools/check-moonlight-host.ps1` | not-applicable | host `alder:47989` nie odpowiada na UM760 (kontrola zapisała `M1 not applicable`); weryfikacja zakłada ten wariant (M2 i M3 dają werdykt) |
| M2 nieosiągalny host (AC 3) | ta sama kontrola, kafelek `mediastation-no-such-host.invalid` | pass | log: `moonlightStartFailed` `info` `reason: windowTimeout`, jedyny `warn` = `commandFailed {cmdId 4, errorCode windowNotFound}`; `starting>failed` `cause: CommandFailed` 20,1 s po `starting` (12:19:09.379 do 12:19:29.518), przy `startingTimeout` 30; proces Moonlight nieobecny, MediaStation żywe |
| M2 Zamknij z Failed | OK, Down, OK w AppMenu | pass | `failed>stopping` (`CloseApp`) i `stopping>notRunning` (`ProcessExited`) w 9 ms, bez nowego `warn` |
| M3 brak klienta (AC 2) | kafelek z hostem, `moonlightExe` = nieistniejący plik | pass | `moonlightStartFailed` `info` `reason: clientNotFound` z tą ścieżką; jedyny `warn` = `commandFailed {errorCode: clientNotFound}`; `starting>failed` `CommandFailed` po 9 ms; bez `appLaunch` i procesu Moonlight |
| M3 Zamknij z Failed | OK, Down, OK | pass | `failed>stopping>notRunning` w 4 ms, bez `warn` |
| Zrzuty | `m2-failed.png`, `m3-failed.png` (obejrzane) | pass | kafelek „Moonlight host check”, plakietka „Nie odpowiada”, podpis „Coś się zacięło. Wciśnij OK” (stan Failed z DESIGN) |
| `settings.json` / `apps.json` po przebiegu | SHA-256 przed i po | pass | `settings.json` AA2BF71F...1256 i `apps.json` AB69FD61...A69D, bez zmian (plik `moonlightExe` przywrócony) |

Kontrola: exit 0, `PASS (M1 not applicable: ...)`, `problems: []`. Dowody: `C:\Users\Użytkownik\AppData\Local\MediaStation\logs\moonlight-host-evidence-20261124-121902` (`m2-failed.png`, `m3-failed.png`, `measurements.jsonl`) oraz `%LOCALAPPDATA%\MediaStation\logs\mediastation-2026-11-24.jsonl`. Uwaga poza zmianą: w logu z 11:52 (wcześniejszy przebieg innej sesji, nie ten) jest `dispatcherUnhandledException` WebView2 po zamknięciu; w tym przebiegu go nie ma.

Gałęzie, które na żywo nie wystąpiły: `exitedBeforeWindow` (UM760 daje `windowTimeout`); krótki `startingTimeout` i dolna granica 1 s (tylko testy jednostkowe); Uruchom ponownie z `Failed` (test pętli); M1 z odpowiadającym hostem (`alder` nie odpowiada); prawdziwy pilot i TV zostają dla odbioru epiki.

E2E verdict: pass

### Attempt 2

Powtórka po niezależnym przeglądzie (zmiany w `MoonlightHost.cs` i `tools/check-moonlight-host.ps1`). Maszyna: **UM760** (`MEDIASTATION`, `F7BSI`, `EliteMini Series`), HEAD `e4c34d7c97229dd61470af80e1d956847d59b1c1`, 2026-11-24 13:30-13:32 (czas lokalny). Build: `dotnet publish src/MediaStation.App -c Release -r win-x64 --self-contained true` exit 0; log `start` w obu procesach: `version` `1.0.0+e4c34d7c97229dd61470af80e1d956847d59b1c1`. Tryb monitora bez zmian (AMD Radeon 760M 3840x2160@60).

| Scenariusz | Polecenie / działanie | Wynik | Dowód |
|---|---|---|---|
| M1 regresja (odpowiadający host) | `powershell -NoProfile -ExecutionPolicy Bypass -File tools/check-moonlight-host.ps1` | not-applicable | host `alder:47989` nie odpowiada na UM760 (`M1 not applicable`); M2 i M3 dają werdykt |
| M2 nieosiągalny host (AC 3) | ta sama kontrola, kafelek `mediastation-no-such-host.invalid` | pass | log: `moonlightStartFailed` `info` `reason: windowTimeout`, jedyny `warn` = `commandFailed {cmdId 4, errorCode windowNotFound}`; `starting>failed` `cause: CommandFailed` 20,1 s po `starting` (12:30:52.659Z do 12:31:12.801Z), przy `startingTimeout` 30; proces Moonlight nieobecny, MediaStation żywe |
| M2 Zamknij z Failed | OK, Down, OK w AppMenu | pass | `failed>stopping` (`CloseApp`) i `stopping>notRunning` (`ProcessExited`) w 3 ms, bez nowego `warn` |
| M3 brak klienta (AC 2) | kafelek z hostem, `moonlightExe` = nieistniejący plik | pass | `moonlightStartFailed` `info` `reason: clientNotFound` z tą ścieżką; jedyny `warn` = `commandFailed {errorCode: clientNotFound}`; `starting>failed` `CommandFailed` po 9 ms; bez `appLaunch` i procesu Moonlight |
| M3 Zamknij z Failed | OK, Down, OK | pass | `failed>stopping>notRunning` w 3 ms, bez `warn` |
| Zrzuty | `m2-failed.png`, `m3-failed.png` (obejrzane) | pass | kafelek „Moonlight host check”, plakietka „Nie odpowiada”, podpis „Coś się zacięło. Wciśnij OK” (stan Failed z DESIGN) |
| `settings.json` / `apps.json` po przebiegu | SHA-256 przed i po (`%LOCALAPPDATA%\MediaStation\config`), brak `.restore-bak` | pass | `settings.json` AA2BF71F1FB1859E949B10E464B60EFE624CC9B4A62D70D5A66F282FB2531256 i `apps.json` AB69FD619521E628681AFCA61E4BDBFDDCCC388027D674A50754C7C0CC56A69D, bez zmian |

Kontrola: exit 0, `PASS (M1 not applicable: ...)`, `problems: []`. Dowody: `C:\Users\Użytkownik\AppData\Local\MediaStation\logs\moonlight-host-evidence-20261124-123046` (`m2-failed.png`, `m3-failed.png`, `measurements.jsonl`) oraz `%LOCALAPPDATA%\MediaStation\logs\mediastation-2026-11-24.jsonl`. Po przebiegu brak procesów MediaStation i Moonlight.

Gałęzie, które na żywo nie wystąpiły: `exitedBeforeWindow` (UM760 daje `windowTimeout`); krótki `startingTimeout`, dolna granica 1 s i margines 2 s na żywo (przy `startingTimeout` 30 zapas ok. 10 s; DW-304, tylko testy jednostkowe); ostatnie `FindWindow` przed porzuceniem sesji i liczenie od `StartApp` (testy jednostkowe, brak okna na żywo); Uruchom ponownie z `Failed` (test pętli); M1 z odpowiadającym hostem (`alder` nie odpowiada); prawdziwy pilot i TV zostają dla odbioru epiki.

E2E verdict: pass

## Independent review

Maszyna: **UM760** (`MEDIASTATION`, `F7BSI`, `EliteMini Series`), 2026-11-24, sesja „Review 10.4”. `bmad-review` (pełny, bez wskazanych soczewek) na diffie `master...ticket/10.4-kafelek-moonlighta-bez-klienta-albo-bez` przy HEAD `db4470c`, klasa `code`; soczewki: adversarial (13), edge-case-hunter (9, w tym 3 o twierdzeniach planu, `claims` = ten plan), verification-gap (2). also_consider: margines 2 s między czekaniem hosta na okno a terminem `Starting`. Decyzje triażu `(auto)`.

**Triaż** (A = adversarial, E = edge-case-hunter, V = verification-gap; nakładanie się soczewek zaznaczone):

| # | Wpis | Decyzja | Uzasadnienie / zmiana |
|---|---|---|---|
| A1, E2 | Zegar czekania na okno startuje w `WaitForWindow`, a termin `Starting` przy wejściu w `Starting`; dyspozycja wątku, zatrzymanie poprzedniej sesji (do 10 s) i `Process.Start` są poza budżetem | patch | `MoonlightHost.Start` bierze znacznik czasu przy przyjściu `StartApp` i `WaitForWindow` liczy od niego; test `The_window_timeout_counts_from_the_start_command_and_not_from_the_process_start` (start procesu zajmuje 3 s fake'owego czasu, porażka nadal w [8 s, 9 s)) |
| A3, E1, E3 | Okno, które pojawi się w ostatnim uśpieniu pętli (albo gdy budżet zużył się przed czekaniem), jest zabijane jako `windowTimeout` | patch | Jedno ostatnie `FindWindow` przed porzuceniem sesji (bez zmiany wspólnego `WindowWait`); test `A_window_present_when_the_wait_runs_out_is_attached_and_not_killed` |
| A2, E4 | Diagnostyka po czekaniu (skan `%TEMP%`, cały log klienta) i `KillTree` bez limitu w marginesie 2 s | defer | DW-305 (limit/ogon logu, `diagnosticsMs`); na UM760 przy 30 s bez skutku |
| V1, A7, E7 | Margines 2 s nigdy nie sprawdzony na żywo (M2 przy `startingTimeout` 30 ma zapas 10 s), brak dolnej granicy w `Get-FailTimingProblems`; twierdzenie triażu deva „M2 to zmierzy” nie zachodzi | defer | DW-304 (wariant M2 z `startingTimeout` 10, `-MinSeconds`); brief zabrania żywych kontroli w tej sesji |
| A10 | Brak testu pętli dla przegranego wyścigu (`startingTimeout` 1–2) | defer | DW-304 (ta sama luka: zachowanie przy terminie ≤ 3 s jest wierszem macierzy, ale bez testu pętli) |
| A9 | Żaden test nie zużywa czasu przed czekaniem | patch | Hak `Rig.StartDelay` i test z wiersza A1 |
| E8 | Dokumentacja `WindowTimeout` obiecuje porażkę przed terminem bez zastrzeżeń | patch | XML doc: liczone od `StartApp`, margines tylko na pracę po czekaniu i niezmierzony, przy 1–2 s może wygrać `TimerElapsed` |
| A8 | `AdvanceUntil` w teście pętli może przesunąć zegar fake za termin `Starting`, zanim wątek hosta zdąży (flaky `TimerElapsed`) | patch | `AdvanceUntil(done, limit)`: zegar nie dochodzi do `startingTimeout − 200 ms`, dalej płynie tylko czas rzeczywisty |
| E6 | Nieudany test zostawia wątek hosta w opóźnieniu na zegarze fake | patch | `Fixture.Dispose` przesuwa zegar o minutę przed zwolnieniem pętli |
| V2 | Przypadki self-testu „in M2” nadal z dawnym `-Allowed moonlightStartFailed`; brak przypadków: `warn` hosta odrzucony w M2, `windowNotFound` odrzucony w M3 | patch | Trzy przypadki poprawione/dopisane w `tools/check-moonlight-host.ps1 -SelfTest` |
| E5 | `Get-NoClientProblems` przechodzi bez `moonlightHostEnabled` (liczność ≠ 1 milczy) | patch | Problem `moonlightHostEnabled xN, expected 1` i przypadek self-testu |
| E9 | Nagłówek „M3 runs always” — kontrola i tak kończy exit 2 bez zainstalowanego klienta | patch | Opis M3 poprawiony; samo M3 symuluje brak klienta konfiguracją, a M1/M2 wymagają klienta, więc exit 2 zostaje (reject części „uruchamiaj M3 bez klienta”) |
| A12 | Opis `ErrorCode.ClientNotFound` „an expected reason, not a failure”, a pętla daje `warn` i `Failed` | patch | Opis: problem konfiguracji zgłoszony przez host, odróżniony od `Unexpected`, kafelek i tak w `Failed` z `warn` pętli |
| A4 | Przy `startingTimeout` ≤ 22 okno w ostatnich 2 s przed terminem kończy start porażką, a wcześniej by się dołączyło | reject | Zamierzone (Always planu, AD-10): porażka ma przyjść przed terminem z przyczyną; ostatnie `FindWindow` (A3) zmniejsza okno strat do pracy po czekaniu |
| A5 | Górny zacisk 20 s: `startingTimeout` > 22 nie wydłuża czekania | reject | Zacisk przypięty w Always planu (20 s to wartość z 10.3); wydłużenie czekania to zmiana produktu poza zakresem |
| A6 | `KillTree` klienta w trakcie handshake zostawia aplikację na hoście strumienia | reject | Zabicie na ścieżce timeoutu jest z 10.3; `quit` hosta to wpis 6 epiki (Never planu) |
| A11 | Twarde przerwanie kontroli zostawia zły `settings.json` | reject | Ten sam mechanizm kopii co `apps.json` od 10.3; następny przebieg najpierw odtwarza `.restore-bak` (patch triażu deva) |
| A13 | Pin okablowania w `CompositionRootStartupOrderTests` to dopasowanie tekstu | reject | Test zachowania wymagałby wystawienia wnętrza hosta; arytmetykę pilnuje `MoonlightCliTests`, a czas z prawdziwego okablowania — DW-304 (dolna granica w M2) |

Podsumowanie (24 wpisy w 18 wierszach): 10 wierszy patch, 3 defer (DW-304 w dwóch wierszach, DW-305), 5 reject (oraz część E9). Zmiany w `src/` (`MoonlightHost.cs`, `MoonlightCli.cs` doc, `Messages.cs` doc) i w `tools/check-moonlight-host.ps1` (self-test, `Get-NoClientProblems`, opis), więc E2E trzeba powtórzyć.

**Weryfikacja na UM760 po patchach:**
- `dotnet build MediaStation.slnx`: 0 błędów, 0 ostrzeżeń.
- `dotnet test --filter Moonlight` (Core.Tests): 137/137.
- `dotnet test MediaStation.slnx`: 4044 testy, 0 niepowodzeń (4042 + 2 nowe; test Notatnika DW-301 przeszedł).
- `tools/check-moonlight-host.ps1 -SelfTest`: exit 0 w `powershell` 5.1 i `pwsh`.
- `tools/check-checks-module.ps1`, `tools/check-run-entries.ps1`: exit 0 w `powershell` 5.1 i `pwsh`.
- Bez żywych kontroli i bez uruchamiania aplikacji (brief).
