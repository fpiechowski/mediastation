---
title: 'Odporność shella pod --supervise: ShellOutbox po zablokowanej nawigacji, padnięcie WebView2 z Reload i kodem awarii, luki mostu shella i warn przy awarii procesu aplikacji'
type: 'bugfix'
ticket: 4
created: '2026-11-25'
status: 'in-progress'
baseline_revision: 'c459a973c1d52ab06868bfa9f78fb88f6acf3820'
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
      A same-document main-frame navigation (a hash or history change) raises NavigationStarting and clears the ready state with no new page load to send ready again.
    evidence: |-
      Pre-existing: the old `Attach` marked every NavigationStarting, and the 11.4 bridge keeps marking every allowed main-frame navigation. The shell page uses no hash or history navigation today, so it does not occur; it would need a check of `IsSameDocument`-style arguments of NavigationStarting.
    location: >-
      src/MediaStation.App/Shell/ShellBridge.cs:OnNavigationStarting
    severity: low (unverified)
---

<intent-contract>

## Intent

**Problem:** Shell MediaStation pod `--supervise` ma cztery luki z rejestru: zablokowana nawigacja głównej ramki zostawia `ShellOutbox` bez `ready`, więc każda Action przepada do restartu (DW-114); padnięcie procesu WebView2 shella tylko loguje i zostawia puste okno, bez `Reload` i bez kodu, po którym supervisor uruchomiłby dziecko od nowa (DW-115); most nie łapie wyjątku wysyłki, loguje `snapshotPublished` bez widoku, nie loguje `ready`, a nieudane załadowanie dokumentu shella tylko loguje (DW-116); nagła śmierć procesu żywej aplikacji nie daje żadnego `warn` (DW-175, reguła AD-14 „Wejście w `Failed`”).

**Approach:** Most shella dostaje port widoku bez typów WebView2 i sam decyduje o nawigacji (oznacza nawigację tylko dla przepuszczonej głównej ramki), z obsługą wyjątku wysyłki i wpisem `ready`; czysta polityka `ShellRecovery` (zegar `TimeProvider`) mówi, czy padnięcie WebView2 to `Reload`, nic, czy wyjście z nowym kodem `ShellProcessFailed` (11), który supervisor restartuje; pętla loguje `appStateChanged` z `to: failed` na `warn`; kontrole i plany odbioru dopuszczają ten wpis tylko z `to: failed`, a `tools/check-supervise.ps1` dostaje biegi z zabiciem renderera i procesu przeglądarki WebView2 dziecka, z zabiciem stand-inu i z nieudanym załadowaniem shella.

## Boundaries & Constraints

**Always:**
- Maszyna: ran on UM760 (`MEDIASTATION`, `F7BSI`, `EliteMini Series`), zidentyfikowana 2026-11-25 w etapie plan; każdy etap identyfikuje ją ponownie komendą z AGENTS.md i zapisuje w planie.
- Kontrakty bez zmian (AD-16): żaden rekord w Core (`ShellSnapshot`, Intents, `Action`, protokół strony), żaden typ w `web/`, koperta i lista typów Shell → Core bez zmian. Zmieniają się tylko poziomy i wpisy logu, obsługa błędów i jeden kod wyjścia.
- `ExitCode.ShellProcessFailed = 11` na końcu enumu; znaczenia 0–10 bez zmian; `SupervisorBackoff.ShouldRestart(11)` = `true` (bez zmiany listy kodów zamierzonych).
- Polityka `ShellRecovery` (czysta, `TimeProvider`, `RepeatWindow` = 60 s, stała jak `SupervisorBackoff.StableAfter`): rodzaj padnięcia z nazwy `CoreWebView2ProcessFailedKind`: `BrowserProcessExited` → wyjście (`reason: browserProcessExited`); `RenderProcessExited` i `RenderProcessUnresponsive` → `Reload`, a drugie takie padnięcie w ≤ 60 s od poprzedniego → wyjście (`reason: repeatedFailure`); każdy inny rodzaj (GPU, utility, ramka, sandbox, nieznany) → bez akcji (WebView2 sam je wznawia, a shell nie ma ramek). Wyjątek z `Reload()` → wyjście (`reason: reloadFailed`). Nieudane załadowanie dokumentu shella (nie `OperationCanceled`): przed pierwszym udanym → ścieżka startu (`ShellStartFailure.Report`, kod 5, okno tylko bez supervisora); po nim → wyjście (`reason: loadFailed`).
- Wpisy shella: `webViewProcessFailed {kind, reason, exitCode, processDescription, action: reload|exit|none}` na `warn` (dziś `error`); wyjście: `shellFailed {reason, exitCode: 11}` na `error`, potem `Application.Current.Shutdown(11)` (lifecycle loguje `stop {exitCode: 11}`); bez okna dialogowego w obu trybach. `navigationFailed` zostaje `error`.
- Most: `NavigationStarting` i `FrameNavigationStarting` mają jeden handler na zdarzenie, który pyta most; most loguje `navigationBlocked` (`warn`, jak dziś) i woła `MarkNavigated` tylko dla przepuszczonej nawigacji głównej ramki. `ready` z UI daje `shellReady {rev}` (`info`, `rev` odesłanego snapshotu). `snapshotPublished` tylko po udanej wysyłce. Wyjątek wysyłki (`COMException`, `InvalidOperationException`) daje `shellSendFailed {type: snapshot|action|ready, rev?, kind?, error}` na `warn`, a reszta opróżnionej kolejki idzie dalej. Brak widoku (przed `Attach`): bez wysyłki i bez `snapshotPublished`, snapshot wraca na `ready`.
- Pętla (AD-14, „Wejście w `Failed`”): `appStateChanged` z `to: failed` na `warn` przy każdej przyczynie, każde inne `appStateChanged` `info`; `processExited` hostów zostaje `info`. Kontrola i plan odbioru dopuszczają `appStateChanged` tylko z `data.to` = `failed`, nigdy po samej nazwie.
- Bezpieczeństwo maszyny (kontrola i każdy etap): jak w 11.2 (`check-supervise.ps1`: izolowany data root `<tmp>\data`, własne zadanie `MediaStation-Check-*`, procesy tylko pod `<tmp>` i ich potomkowie, hash `config\` użytkownika, brak `Programs\MediaStation`). `msedgewebview2.exe` do zabicia to potomek dziecka kontroli znaleziony po `ParentProcessId` z jednej migawki `Win32_Process` (i `CreationDate` nie wcześniejszym niż start dziecka), nigdy po samej nazwie. Stand-in do zabicia to proces z exe pod `<tmp>\standin`.
- Kod, komentarze, wyjście skryptów po angielsku; plan po polsku. Skrypty w Windows PowerShell 5.1 i pwsh 7.

**Never:** odtworzenie kontrolki WebView2 w tym samym procesie (wyjście z kodem 11 i restart supervisora zamiast tego); okno dialogowe przy padnięciu w trakcie pracy; zmiana `ShellStartFailed` (5) albo jego okna bez supervisora; `warn` dla `processExited` w hoście; wyłączenie `AllowExternalDrop` albo inna zmiana polityki nawigacji; zmiana architektury (`architecture-mediastation.md`), także zdań „do zbudowania”/„dziś `info`” w AD-10 i AD-14 (to robi zamykający epikę, AGENTS.md „Sessions”); zmiany zachowania kontroli poza listami dozwolonych `warn` i licznikami ostrzeżeń (poza `check-supervise.ps1`); prawdziwy Moonlight; odtwarzanie na Netfliksie.

## I/O & Edge-Case Matrix

| Scenario | Input / State | Expected Output / Behavior | Error Handling |
|----------|--------------|---------------------------|----------------|
| Zablokowana nawigacja | most po `ready`; główna ramka do `https://example.com/` | `navigationBlocked` (warn), anulowana; następna Action dostarczona (nie `notReady`) | — |
| Ramka zablokowana / przepuszczona | `isMainFrame: false`, obcy / własny origin | anulowana z wpisem / przepuszczona; w obu stan `ready` bez zmian | — |
| Nawigacja przepuszczona | główna ramka do URI shella (reload) | Actions `notReady` do kolejnego `ready`; po `ready` `shellReady {rev}` i dostawa | — |
| Wysyłka rzuca | widok rzuca `COMException` przy snapshocie, potem Action | `shellSendFailed {type: snapshot}` (warn), bez `snapshotPublished`; Action wysłana | wyjątek nie wychodzi z `Flush` |
| Bez widoku | publikacja przed `Attach` | brak `snapshotPublished`; `ready` po `Attach` odsyła najnowszy snapshot | — |
| Renderer pada | `RenderProcessExited` (albo `Unresponsive`), poprzednie padnięcie > 60 s temu albo brak | `webViewProcessFailed {action: reload}` (warn), `Reload()` | `Reload` rzuca → `shellFailed {reloadFailed}`, kod 11 |
| Renderer pada znowu | drugie padnięcie renderera ≤ 60 s od poprzedniego (59,999 s; 60 s już nie) | `action: exit`, `shellFailed {repeatedFailure}`, kod 11 | — |
| Przeglądarka WebView2 pada | `BrowserProcessExited` | `action: exit`, `shellFailed {browserProcessExited}`, kod 11 | — |
| Inny proces pada | `GpuProcessExited`, `UtilityProcessExited`, `FrameRenderProcessExited`, nieznany | `action: none`, bez `Reload`, nie liczy się do okna 60 s | — |
| Dokument się nie ładuje | `NavigationCompleted` bez sukcesu, nie `OperationCanceled`; przed pierwszym sukcesem / po nim | `navigationFailed` (error), potem `webView2StartFailed` + kod 5 (okno tylko bez supervisora) / `shellFailed {loadFailed}` + kod 11 | — |
| Kod 11 pod supervisorem | dziecko kończy się 11 | `supervisorChildExited {exitCode: 11}` (warn), restart z backoffem | — |
| Śmierć procesu aplikacji | `ProcessExited` w `Foreground`, `Background`, `Starting` | dokładnie jeden wpis `warn`+: `appStateChanged {to: failed, cause: ProcessExited}` | — |
| Inne przejścia | każde `appStateChanged` bez `to: failed` (także wyjście z `Failed`, `Stopping` → `NotRunning`) | `info` jak dziś | — |

</intent-contract>

## Code Map

- `src/MediaStation.App/Shell/ShellBridge.cs` -- dziś jedyna klasa z `CoreWebView2` (`Attach(CoreWebView2)`, l. 47-52 subskrybuje `NavigationStarting` → `MarkNavigated` bez patrzenia na `Cancel`: DW-114), `Dispatcher` w konstruktorze, `Flush` l. 106-140 (wysyłka bez try, `snapshotPublished` także przy `_webView == null`), `OnWebMessageReceived` l. 77-103 (`Ready` bez wpisu; `e.WebMessageAsJson` rzuca `ArgumentException`). Tu: port widoku, metody wejścia bez typów WebView2, wpisy z Always.
- `src/MediaStation.App/Shell/ShellWindow.xaml.cs` -- `OnLoaded` l. 35-79 (subskrypcje l. 60-66: dwa handlery nawigacji z `IsBlocked`, `ProcessFailed`, `NavigationCompleted`), `IsBlocked` l. 81-94 (`navigationBlocked`, przenosi się do mostu), `OnNavigationCompleted` l. 96-109, `OnProcessFailed` l. 111-120 (tylko `error webViewProcessFailed`), konstruktor `(bridge, userDataDir, iconsDir, log, supervised)`.
- `src/MediaStation.App/Shell/ShellOutbox.cs` -- `MarkReady`, `MarkNavigated`, `Drain` (snapshot przed Actions, `notReady`/`stale`); bez zmian zachowania. `ShellNavigationPolicy.cs` (`IsAllowed`, `ShouldLogFailure`) bez zmian, używany przez most. `ShellOrigin.cs` (internal static, `#if SHELL_DEV_SERVER`), `ShellMessageGate.cs`.
- `src/MediaStation.App/Shell/ShellStartFailure.cs` -- `Report(log, error, supervised, showDialog, shutdown)`: `webView2StartFailed` + kod 5; ponowne użycie dla nieudanego pierwszego załadowania (wyjątek opisujący `webErrorStatus`).
- `src/MediaStation.App/CompositionRoot.cs:280-282` -- `new ShellBridge(snapshot, log, app.Dispatcher, …)` i `new ShellWindow(bridge, WebView2UserDataDir, IconsDir, log, supervised)` (przypięte w `tests/MediaStation.Core.Tests/CompositionRootStartupOrderTests.cs:227`); `time` jest w `StartRun`; `app.Exit` → `TeardownSequence` bez hostów (przeglądarki i stand-in żyją po wyjściu 11, jak po zabiciu w 11.2); `AttachStopLogging` daje `stop {exitCode}`.
- `src/MediaStation.Core/Cli/ExitCode.cs` -- słownik kodów (do 10); `src/MediaStation.Core/Supervise/SupervisorBackoff.cs:28-29` `ShouldRestart` (lista kodów zamierzonych; nowy kod restartuje bez zmiany). Testy: `tests/MediaStation.Core.Tests/ExitCodeTests.cs:20`, `SupervisorBackoffTests.cs:98-125` (`InlineData`, `Every_exit_code_has_a_restart_decision`).
- `src/MediaStation.App/Orchestrator/OrchestratorLoop.cs:152-176` -- `LogStateChanges` (`_log.Info` l. 168); komentarze „until DW-175 makes it warn” l. 211 i `src/MediaStation.App/Hosts/Browser/BrowserHost.Transport.cs:351-353` do poprawienia (czas teraźniejszy).
- Przejście w `Failed` po `ProcessExited`: `src/MediaStation.Core/Orchestrator/Orchestrator.Failures.cs:36-70` (`Starting`/`Foreground`/`Background` → `EnterFailed`); adopcja daje `Background` (`Orchestrator.Attach.cs:12-35`). Host natywny loguje `info processExited` (`NativeAppHost.cs:213`, 453).
- Testy, które dziś przypinają `info` dla każdego `appStateChanged` albo jeden `warn`: `tests/MediaStation.Core.Tests/OrchestratorLoopTests.cs:471-476` (przejście `Foreground → Failed` z `PageVersionRejected`), `MoonlightFailedStartLoopTests.cs:36, 51, 78, 89, 104` (`SingleWarning`, `WarningsAndErrors`), `MoonlightQuitLoopTests.cs:46`; dev uruchamia całą solucję i poprawia każdy, który pada z tego powodu (z uzasadnieniem AD-14).
- `tests/MediaStation.Core.Tests/MediaStation.Core.Tests.csproj:101-108` -- linkuje `ShellMessageGate`, `ShellNavigationPolicy`, `ShellOutbox`, `ActionAge` (net10.0, bez WPF i WebView2); tu dochodzą linki `ShellBridge.cs`, `ShellOrigin.cs`, `IShellView.cs`, `ShellRecovery.cs`. `RecordingLog.cs`, `FakeTimeProvider` (pakiet `Microsoft.Extensions.TimeProvider.Testing` 10.11.0 jest w Core.Tests, l. 13).
- `tools/check-supervise.ps1` (1060 l.) -- kroki 0-9 z 11.2; listy `$allowedK`, `$allowedW`, `$allowedU` l. 743-745; `Get-LevelProblems` l. 342-351 (tylko nazwy); `Get-FailureSequenceProblems -ExitCode` (wielokrotnego użytku dla kodu 11); `Get-ShellFailureRunProblems` l. 286-320 (wzór dla biegu L); `Split-SupervisorRuns`, `Get-ChildEntries`, `Get-SEntries`, `Wait-Sampled`, `Stop-AllOfCheck`, `Close-ShellWindow`; selftest `Invoke-SelfTest` l. 387+ na `tools/fixtures/check-supervise.fixture.jsonl` (biegi K, W, U, N).
- `tools/MediaStation.Checks.psm1` -- `Get-ProcessesUnder -Folder` (exe pod katalogiem albo `--user-data-dir` pod nim, plus potomkowie), `Stop-ProcessesUnder`; reguła single-source w `tools/check-checks-module.ps1` (`$moved` l. 72: funkcji z modułu nie definiuje żaden inny `tools/*.ps1`); nowe funkcje oceny biegów R, A, L zostają w `check-supervise.ps1`, a `Test-FailedStateEntry` (używana przez kilka kontroli) idzie do modułu.
- Kontrole, których scenariusz kończy się `Failed` i które filtrują `warn`/`error` (przegląd 2026-11-25; moduł nie ma wspólnego filtra, każda kontrola ma własny):
  - `tools/check-moonlight-host.ps1` -- `Get-SingleWarnProblems` l. 196-204 (dokładnie jeden `warn`+ poza `appIconMissing`, ma być `commandFailed` z `errorCode`), wołane l. 1518 (M2 `windowNotFound`) i 1549 (M3 `clientNotFound`), obie fazy `starting → failed` (`CommandFailed`); `Get-UnexpectedLogProblems` l. 259-262 (`-Allowed` nazwy, `-AllowedCommandErrors`) wołane na całym biegu l. 1527 i 1557 z `@('appIconMissing')`. Selftest buduje wpisy `Failed` na `info`: `$toFailed` l. 571, `T` l. 595-607, przypadki jednego `warn` l. 589-594. Bez zmian: `Get-CloseFromFailedProblems` l. 228-241 (liczy od znacznika po wejściu w `Failed`), M1, M4-M12.
  - `tools/check-browserhost-restart.ps1:529-534` -- pętla całego biegu dopuszcza `appIconMissing` i `pageMessageRejected {reason: version}`; `Failed` w P1, P2, P4 (`PageVersionRejected`) i P7 (`ProcessExited` w tle). Bez `-SelfTest`.
  - `tools/check-browserhost-reload.ps1` -- `$allowed` l. 88, `'cdpLost'` dodawane l. 402 przed krokiem 3 (`Failed` przez `cdpLost {helloTimeout}`), `Assert-Levels` l. 270-277, wywołanie l. 473. Bez `-SelfTest`.
  - `tools/check-browserhost-reconnect.ps1` -- `$allowedWarnings` l. 81, ocena l. 262-263, help l. 19-20; krok 4 kończy się `Failed`. Bez `-SelfTest`.
  - `tools/check-browserhost-errors.ps1` -- `$baseAllowed` l. 88, `Assert-Levels` l. 211-217; C i D (l. 325: `browserStartFailed, commandFailed`) i E (l. 448: `cdpUnavailable, commandFailed`) kończą start w `Failed`; A, A2, B (l. 290) bez `Failed`. Bez `-SelfTest`.
  - `tools/check-browserhost-e2e.ps1` -- bez własnego liczenia poziomów; uruchamia `-reconnect`, `-errors`, `-restart` jako procesy potomne; `tools/fixtures/check-browserhost-e2e.fixture.jsonl` l. 23 to jedyna linia `"to":"failed"` w fixture'ach (`level: info`), selftest wiersza R-restart nie patrzy na poziom.
  - Bez zmian (filtrują poziomy, ale bez `Failed` w scenariuszu): `check-netflix-dpad.ps1`, `check-browserhost-action/-adopt/-tracer.ps1`, `check-native-tracer.ps1`, `check-moonlight-return.ps1`, `check-audio-tiles.ps1`, `check-netflix-pause/-playback/-screens.ps1`, `check-foreground-report.ps1`, `check-smoke.ps1`, `check-osk-netflix*.ps1`.
- Plany odbioru z listą dozwolonych `warn`, którą nowy wpis by złamał; wszystkie `status: executed`, epiki zamknięte: `tickets/epic-browserhost/epic-browserhost-um760-acceptance.md` (`FORBID`/`FLOST` l. 63; S35 l. 114, S41 l. 120, S46 l. 125), `tickets/epic-home-screen/epic-home-screen-um760-acceptance.md` (S5 l. 58, S15/S16 l. 68-69), `tickets/epic-netflix-stabilization/epic-netflix-stabilization-um760-acceptance.md` (S31b l. 107, S42 l. 108), `tickets/epic-netflix-dpad/epic-netflix-dpad-um760-acceptance.md` (S42 l. 134). Otwarty `epic-osk-um760-acceptance-3.md` (`in-progress`) nie wchodzi w `Failed` (C49 to `unavailable`). Planu odbioru epic-moonlight-native jeszcze nie ma (zbiorczy odbiór po inicjatywie).
- Stan UM760 przy planie: brak procesu `MediaStation`, brak zadania `*MediaStation*`, brak `%LOCALAPPDATA%\Programs\MediaStation`; wolne numery DW od DW-322.

## Tasks & Acceptance

**Execution:**
- [ ] `src/MediaStation.Core/Cli/ExitCode.cs` -- `ShellProcessFailed = 11` (opis: WebView2 shella padł w trakcie pracy i `Reload` go nie przywrócił, albo padła przeglądarka WebView2; wpis `shellFailed`; supervisor restartuje) -- jeden słownik, DW-115.
- [ ] `src/MediaStation.App/Shell/IShellView.cs` (nowy) i `CoreWebView2ShellView.cs` (nowy) -- port `void PostWebMessageAsJson(string json)`; adapter nad `CoreWebView2` (jedyna klasa mostu z typem WebView2); doc-komentarz `ShellBridge` poprawiony -- test mostu bez WebView2.
- [ ] `src/MediaStation.App/Shell/ShellBridge.cs` -- konstruktor bierze `Action<global::System.Action> scheduleOnUi` zamiast `Dispatcher`; `Attach(IShellView)`; `bool OnNavigationStarting(string? uri, bool isMainFrame)` (zwraca `Cancel`, wpis `navigationBlocked`, `MarkNavigated` tylko dla przepuszczonej głównej ramki); `OnWebMessage(Func<string> readJson, string? source)` (dzisiejsza logika, `ArgumentException` → `bridgeMessageRejected`); `Ready` → `shellReady {rev}`; `Flush` i `Send` wg Always (`shellSendFailed`, `snapshotPublished` tylko po wysyłce) -- DW-114, DW-116.
- [ ] `src/MediaStation.App/Shell/ShellRecovery.cs` (nowy) -- czysta polityka z Always: `ShellRecovery(TimeProvider)`, `static ShellFailureKind Classify(string kindName)` (`Browser`, `Renderer`, `Other`), `ShellRecoveryAction OnProcessFailed(ShellFailureKind)` (`Reload` | `Exit(reason)` | `None`), `OnReloadFailed()`, `OnLoadFailed()` (`StartFailed` przed `MarkLoaded()`, potem `Exit(loadFailed)`), `MarkLoaded()`; stałe nazw powodów -- decyzje testowalne bez WebView2, DW-115, DW-116.
- [ ] `src/MediaStation.App/Shell/ShellWindow.xaml.cs` -- konstruktor dostaje `ShellRecovery`; jeden handler na `NavigationStarting`/`FrameNavigationStarting` (`args.Cancel = _bridge.OnNavigationStarting(args.Uri, isMainFrame)`), `IsBlocked` usunięty; `WebMessageReceived` przez `_bridge.OnWebMessage(() => e.WebMessageAsJson, e.Source)`; `OnProcessFailed`: `Classify(e.ProcessFailedKind.ToString())`, wpis `webViewProcessFailed` (warn, z `action`), potem `core.Reload()` w try (wyjątek → `OnReloadFailed`) albo wyjście; `OnNavigationCompleted`: sukces → `MarkLoaded()`, porażka wg Always; wyjście = `shellFailed` (error) + `Application.Current.Shutdown((int)ExitCode.ShellProcessFailed)` -- DW-115, DW-116.
- [ ] `src/MediaStation.App/CompositionRoot.cs` -- `new ShellBridge(snapshot, log, work => app.Dispatcher.BeginInvoke(work), …)`, `new ShellWindow(bridge, new ShellRecovery(time), WebView2UserDataDir, IconsDir, log, supervised)` -- jedno miejsce startu.
- [ ] `src/MediaStation.App/Orchestrator/OrchestratorLoop.cs` i `src/MediaStation.App/Hosts/Browser/BrowserHost.Transport.cs` -- `LogStateChanges`: `to == AppLifecycleState.Failed` → `_log.Warn`, inaczej `_log.Info` (te same pola); doc-komentarz klasy i komentarze l. 211 i 351-353 w czasie teraźniejszym -- DW-175, AD-14.
- [ ] `tests/MediaStation.Core.Tests/MediaStation.Core.Tests.csproj` i testy -- linki z Code Map; `ShellBridgeTests.cs` (fake `IShellView` z listą wysłanych i opcjonalnym wyjątkiem, `scheduleOnUi` synchroniczne albo kolejka: każdy wiersz macierzy dla mostu, w tym „zablokowana nawigacja → Action dostarczona” i „przepuszczona → `notReady` do `ready`”, wyjątek przy snapshocie nie przerywa Action, brak `snapshotPublished` bez widoku, `shellReady` z `rev`); `ShellRecoveryTests.cs` (`FakeTimeProvider`: wszystkie wiersze polityki, granica 59,999 s / 60 s, `Other` nie liczy się do okna, `Classify` dla każdej nazwy `CoreWebView2ProcessFailedKind` z dokumentacji i nieznanej); `ExitCodeTests.cs` (`("ShellProcessFailed", 11)`); `SupervisorBackoffTests.cs` (`[InlineData(11, true)]`); `OrchestratorLoopTests.cs` (`ProcessExited` w `Foreground` i w `Background` po adopcji, i w `Starting`: dokładnie jeden wpis `warn`+, `appStateChanged {to: failed, cause: ProcessExited}`; przejścia bez `to: failed` `info`; poprawka asercji l. 471-476); poprawki testów z Code Map; `CompositionRootStartupOrderTests.cs` (nowe wywołanie `ShellWindow`); nowy test źródła `ShellWindow.xaml.cs`: dokładnie jedno `NavigationStarting +=` i jedno `FrameNavigationStarting +=`, oba przez `_bridge.OnNavigationStarting`, brak `MarkNavigated` poza mostem -- macierz w testach.
- [ ] `tools/MediaStation.Checks.psm1` i `tools/check-checks-module.ps1` -- nowa `Test-FailedStateEntry -Entry` (`msg -ceq 'appStateChanged'`, `level -ceq 'warn'`, `data.to -ceq 'failed'`), w eksporcie i w `$moved` -- jedno miejsce reguły „dopuszczony tylko z `to: failed`” (AD-14).
- [ ] `tools/check-moonlight-host.ps1` -- M2 i M3: `Get-SingleWarnProblems` wymaga dokładnie dwóch wpisów `warn`+ poza `appIconMissing`: `commandFailed` z oczekiwanym `errorCode` i jednego `Test-FailedStateEntry` z `cause: CommandFailed` (nazwa funkcji i komunikaty zgodne z nową regułą); `Get-UnexpectedLogProblems` przepuszcza wpisy `Test-FailedStateEntry`; selftest: `$toFailed` i `T` na `warn`, przypadki jednego `warn` na nowy kształt plus negatywne (sam `commandFailed`; `appStateChanged` na `warn` z `to: background`; dwa `appStateChanged` do `failed`); help -- uwaga epiki dla wpisu 4.
- [ ] `tools/check-browserhost-restart.ps1`, `check-browserhost-reload.ps1`, `check-browserhost-reconnect.ps1`, `check-browserhost-errors.ps1` -- w filtrze dozwolonych `warn` (miejsca z Code Map) dopuścić wpis `Test-FailedStateEntry`; w `-errors` tylko dla scenariuszy C, D, E, w `-reload` od kroku 3 (jak `cdpLost`), w `-restart` i `-reconnect` na całym biegu; help, który wymienia dozwolone `warn`, zaktualizowany; nic więcej w tych plikach -- DW-175.
- [ ] `tools/fixtures/check-browserhost-e2e.fixture.jsonl` -- l. 23 `"level":"warn"` (fixture zgodny z logiem po zmianie); `check-browserhost-e2e.ps1 -SelfTest` dalej exit 0.
- [ ] Cztery plany odbioru z Code Map -- przy definicji listy dozwolonych `warn` (albo przy wierszach S…) jedna linia `Uwaga 2026-11-25 (auto), ticket 11.4 (DW-175): przy ponownym przebiegu dozwolony też appStateChanged z to: failed na warn (AD-14, „Wejście w Failed”), w wierszach …`; wyniki i werdykty wykonanych przebiegów bez zmian -- historia zostaje, lista na przyszłość poprawna.
- [ ] `tools/check-supervise.ps1` -- wg Design Notes „Nowe biegi check-supervise”: biegi R (WebView2), A (proces aplikacji), L (dokument shella), listy dozwolonych `warn` z filtrem pola, `-SelfTest` z przypadkami; help (kroki, gałęzie bez przebiegu na żywo), werdykt -- verify ticketu.
- [ ] `tools/fixtures/check-supervise.fixture.jsonl` -- biegi R, A i L zapisane jak poprawny przebieg (pola z wpisów z Always) -- selftest.
- [ ] `_bmad-output/initiative-mediastation-mvp/deferred-work.md` -- DW-114, DW-115, DW-116, DW-175: linia `Update 2026-11-25 (auto), Dev 11.4, ran on <maszyna>` (co zbudowano, commit, testy; kontrole na żywo w E2E); `status` zostaje `open` (na `done` przestawia Ticket lead po werdykcie E2E `pass`, jak `3b5b710` w 11.3); nowy wpis tylko od DW-322 -- rejestr jak w 11.3.

**Acceptance Criteria:**
- Given czyste drzewo na bieżącej maszynie, when `dotnet test MediaStation.slnx`, then 0 błędów, a wśród zielonych są testy z Tasks (most z fake widokiem, `ShellRecovery`, kod 11 i jego restart, `appStateChanged` do `failed` na `warn` w `Foreground`, `Background` i `Starting`, `info` dla reszty).
- Given `-SelfTest` kontroli `check-supervise.ps1`, `check-moonlight-host.ps1`, `check-browserhost-e2e.ps1` i `check-install.ps1` w Windows PowerShell 5.1 i pwsh 7, when biegną bez aplikacji, then każdy przypadek PASS i exit 0 (w tym nowe przypadki biegów R, A, L i dwóch wpisów `warn` M2/M3), a `check-checks-module.ps1` i `check-run-entries.ps1` kończą się 0 w obu edycjach.
- Given cztery kontrole `check-browserhost-*` bez `-SelfTest`, when parser PowerShell czyta każdą (`[System.Management.Automation.Language.Parser]::ParseFile`), then 0 błędów składni, a jedyna zmiana w nich to dopuszczenie `Test-FailedStateEntry` w ich filtrze (diff).
- Given brak działającej MediaStation i wolny mutex na bieżącej maszynie, when `check-supervise.ps1 -Netflix` biegnie na żywo, then `VERDICT PASS` (exit 0) z krokami 0-9 i nowymi biegami: R — po zabiciu rendererów WebView2 dziecka `webViewProcessFailed {kind: RenderProcessExited, action: reload}` na `warn`, potem `shellReady` tego samego dziecka i brak `supervisorChildExited`; drugie zabicie w 60 s daje `action: exit`, `shellFailed {repeatedFailure}`, `stop {exitCode: 11}`, `supervisorChildExited {exitCode: 11}` i ekran główny nowego dziecka (`snapshotPublished`); zabicie procesu przeglądarki WebView2 daje `BrowserProcessExited`, `shellFailed {browserProcessExited}`, kod 11 i ekran główny następnego dziecka; A — zabicie stand-inu w `Foreground` i po adopcji w `Background` daje w każdym przypadku `info processExited` i dokładnie jeden nowy wpis `warn`/`error`: `appStateChanged {to: failed, cause: ProcessExited}`, bez restartu dziecka; L — brak `index.html` w katalogu wersji kontroli daje `navigationFailed`, `webView2StartFailed` i kod 5 bez okna dialogowego, a po przywróceniu pliku ekran główny; wszystkie dotychczasowe kroki jak w 11.2.
- Given działająca MediaStation spoza katalogu kontroli albo zajęty mutex, when `check-supervise.ps1` startuje, then `VERDICT could not run: <powód>` (exit 2) i nic nie zostaje zatrzymane.

## Implementation Notes

Etap dev, `bmad-build-auto` route `full`, 2026-11-25 (auto), ran on UM760 (MEDIASTATION, F7BSI, EliteMini Series; komenda z AGENTS.md). Baseline `c459a973c1d52ab06868bfa9f78fb88f6acf3820`.

Zmieniono (kod):
- `src/MediaStation.Core/Cli/ExitCode.cs` -- `ShellProcessFailed = 11` na końcu; `SupervisorBackoff.ShouldRestart(11)` = `true` bez zmiany listy zamierzonych kodów.
- `src/MediaStation.App/Shell/IShellView.cs`, `CoreWebView2ShellView.cs` (nowe) -- port widoku i adapter nad `CoreWebView2`.
- `src/MediaStation.App/Shell/ShellBridge.cs` -- bez `Dispatcher` i bez typów WebView2 (`scheduleOnUi`, `Attach(IShellView)`); `OnNavigationStarting(uri, isMainFrame)` zwraca `Cancel` i woła `MarkNavigated` tylko dla przepuszczonej głównej ramki; `OnWebMessage(readJson, source)`; `shellReady {rev}`; `TrySend` łapie `COMException` i `InvalidOperationException` (`shellSendFailed`), `snapshotPublished` tylko po udanej wysyłce, brak widoku = brak wysyłki.
- `src/MediaStation.App/Shell/ShellRecovery.cs` (nowe) -- czysta polityka (`Classify`, `OnProcessFailed`, `OnReloadFailed`, `OnLoadFailed`, `MarkLoaded`, okno 60 s).
- `src/MediaStation.App/Shell/ShellWindow.xaml.cs` -- jeden handler na `NavigationStarting`/`FrameNavigationStarting` przez most, `WebMessageReceived` przez most, `OnProcessFailed` (`warn` z `action`, `Reload()` w try, wyjście), `OnNavigationCompleted` (start-failure przed pierwszym sukcesem, `shellFailed {loadFailed}` po nim), `ExitAfterFailure` (`shellFailed` error + `Shutdown(11)`, raz dzięki `_exiting`).
- `src/MediaStation.App/CompositionRoot.cs` -- `work => app.Dispatcher.BeginInvoke(work)` i `new ShellRecovery(time)`.
- `src/MediaStation.App/Orchestrator/OrchestratorLoop.cs`, `Hosts/Browser/BrowserHost.Transport.cs` -- `appStateChanged` z `to: failed` na `warn`, reszta `info`; komentarze w czasie teraźniejszym.

Decyzje dev (2026-11-25 (auto)):
- `ShellNavigationPolicy.IsLoaded(isSuccess, httpStatusCode)` (nowe, poza planem): nawigacja zakończona „sukcesem” z HTTP >= 400 (brakujący plik pod wirtualnym hostem może dać 404 z `IsSuccess = true`) liczy się jako nieudane załadowanie dokumentu shella; bez tego bieg L mógłby nie wywołać `navigationFailed`. Czysta funkcja z testem; nie zmienia kontraktów.
- Powody `webViewProcessFailed.kind` i `.reason` logowane jako `ToString()` enumu (nazwa, nie liczba), bo kontrola szuka `RenderProcessExited`.
- Nieudany `Reload()` loguje dodatkowo `shellReloadFailed` (warn) przed `shellFailed {reloadFailed}`; wpis jest na liście dozwolonych `warn` tylko dla przypadku, który na żywo nie zachodzi (kontrola go nie wymaga).
- Testy mostu przez `scheduleOnUi` synchroniczne; `ShellOrigin.cs` linkowany do Core.Tests bez `SHELL_DEV_SERVER`, więc origin to `https://shell.mediastation.example/index.html`.

Zmieniono (testy): `ShellBridgeTests`, `ShellRecoveryTests` (nowe), `ExitCodeTests`, `SupervisorBackoffTests`, `OrchestratorLoopTests` (`ProcessExited` w `Starting`, `Foreground`, `Background` daje jeden `warn`; przejścia bez `to: failed` `info`; poprawka asercji `Restart_from_failed...`), `MoonlightFailedStartLoopTests` (dwa `warn`: `commandFailed` i `appStateChanged` do `failed`), `CompositionRootStartupOrderTests` (nowe wywołanie `ShellWindow`, jeden handler nawigacji na zdarzenie), `ShellNavigationPolicyTests` (`IsLoaded`), `MediaStation.Core.Tests.csproj` (linki).

Zmieniono (kontrole): `tools/MediaStation.Checks.psm1` (`Test-FailedStateEntry`, eksport) i `check-checks-module.ps1` (`$moved`, przypadek); `check-moonlight-host.ps1` (`Get-FailedStartWarnProblems` zamiast `Get-SingleWarnProblems`, `-AllowFailedState`, selftest); `check-browserhost-restart/-reload/-reconnect/-errors.ps1` (tylko filtr dozwolonych `warn`); fixture `check-browserhost-e2e.fixture.jsonl` l. 23 na `warn`; `check-supervise.ps1` (kroki 7 R, 8 A, 9 L, 10 ostrzeżenia, 11 Netflix, 12 sprzątanie; `Get-WebView2Tree` po parentage, `Get-WebViewFailureRunProblems`, `Get-ProcessDeathProblems`, `Get-ProcessDeathRunProblems`, `Get-FailedStateCountProblems`, `-DocumentMissing`, `-AllowFailedState`; selftest 112 przypadków) i `fixtures/check-supervise.fixture.jsonl` (biegi R, A, L). Cztery plany odbioru dostały jedną linię uwagi przed `## Scenariusze`.

Zdarzenia: pierwsze uruchomienie `dotnet test` miało 4 testy czerwone z powodu `info` -> `warn` dla `Failed` (`MoonlightFailedStartLoopTests`, `OrchestratorLoopTests`); poprawione zgodnie z AD-14 (zmiana oczekiwana przez plan). Na żywo kodu nie uruchamiano (etap E2E osobno): bieg R, A i L oraz zachowanie 404 pod wirtualnym hostem czekają na E2E.

## Plan Change Log

## Review Triage Log

### 2026-11-25 — Review pass
- verdicts: 27 findings — high 0, medium 1, low 22, false 4, maybe-false 0 (patched 5 rows: 1 medium, 4 low; deferred 1; rejected 21)
- findings:
  - `[low]` `[patch]` blind: `shellReady` logged although the send failed — live run R uses `shellReady` as proof the shell came back; patched: logged only when `TrySend` returns true, test asserts no `shellReady` after a failed ready send (also edge-case #3 and the verification-gap "other finding", same root cause).
  - `[low]` `[reject]` blind: a failed send is lost, no retry or re-queue — the spec asks only that the rest of the drained queue goes on and that `snapshotPublished` is not logged; a retry adds state and a new policy (a re-queue of a snapshot the page may have half-received); the next publication or `ready` repairs the UI.
  - `[low]` `[reject]` blind: a renderer that dies every 61 s or more is reloaded forever — the 60 s window is the intent's "powtarzanie w oknie czasowym" and the value of `SupervisorBackoff.StableAfter`; a slower loop is a different decision (a cumulative cap) that the plan did not take and that would add a counter and a threshold.
  - `[medium]` `[patch]` blind and edge-case #1: `_exiting` is set only by failure paths, so a `ProcessFailed` or failed navigation reported while the window closes on purpose could log `shellFailed` and call `Shutdown(11)`, turning exit 0 into a restart under the supervisor; patched: `Closing += (_, _) => _exiting = true` (source test pins it).
  - `[low]` `[reject]` blind: a cancelled first navigation leaves a blank shell — `OperationCanceled` is not a failure by `ShouldLogFailure` since 11.x; a never-loaded watchdog is a new feature, the supervisor's start path has none either.
  - `[low]` `[patch]` blind and verification-gap #1: the `ShellWindow` glue (navigation completed, start-failure and exit branches) had no unit test and the source test was thin; patched: the decision moved to the pure `ShellRecovery.OnNavigationCompleted(isSuccess, httpStatus, canceled)` with theory tests (loaded, cancelled, 400/404, after the first success), `ShellWindow` only carries it out; the source test now also pins `WebMessageReceived`, `Classify(e.ProcessFailedKind.ToString())`, `OnNavigationCompleted` and the `Closing` guard.
  - `[low]` `[reject]` blind: `Classify` by enum name string — the names are those of the documented `CoreWebView2ProcessFailedKind` and the plan fixed the mapping by name; `Core.Tests` has no WebView2 package and `App.Tests` does not reference the WinExe, so an enum-driven test would need a new project reference; live run R covers `RenderProcessExited` and `BrowserProcessExited` by name. The level and field change of `webViewProcessFailed` is in Implementation Notes.
  - `[low]` `[patch]` blind: stale "step 8" references in `check-supervise.ps1` after the renumbering; patched to step 11 (comments only).
  - `[low]` `[reject]` blind: acceptance-plan updates are prose and partial — the plan decided (Design Notes) that executed plans get a dated note only and the batch acceptance plan allows the entry by itself; the row lists come from the plan's review of the plans.
  - `[low]` `[reject]` blind: `Test-FailedStateEntry` in `-restart` and `-reconnect` admits any count — the ticket asks for the allowed-`warn` lists only ("nic więcej w tych plikach"); exact counts live in M2/M3 and run A, where the count is known.
  - `[low]` `[reject]` blind: `OrchestratorLoop` tests cover only `ProcessExited` plus the generic sequence — the code path is cause-independent (`app.State == Failed`), `CommandFailed` is covered by the Moonlight tests and `PageVersionRejected` by the changed assertion in `OrchestratorLoopTests`.
  - `[false]` `[reject]` blind: run L fixture and fixed sleeps are weak evidence — the fixture is synthetic by design (it scores a log, not WebView2); the 404 hypothesis is why `IsLoaded` handles both outcomes; the sleeps are the plan's 2 s and 6 s (5 s window + 1 s) and a late R2 only fails the check on a slow machine, not the product.
  - `[low]` `[reject]` blind: exit code 11 undocumented and a persistent fault restarts forever — the supervisor's backoff is entry 2's decision and its ceiling is 30 s; the enum summary documents the code; a give-up rule is out of the intent.
  - `[false]` `[reject]` blind: Polish and English comments mixed, "Wejście"/"Wejscie" — the Polish class summary is existing text edited in place (AGENTS.md: language of an existing text is not rewritten); PowerShell files are ASCII-only on purpose (Windows PowerShell 5.1 reads them as ANSI).
  - `[low]` `[reject]` edge: serialization or other exception types escape `Flush` — a serializer failure is a programming error, the old code did not catch it either, and the spec names the two send exceptions.
  - `[low]` `[defer]` edge: a same-document navigation clears `ready` with no new load — pre-existing (the old `Attach` marked every `NavigationStarting`); recorded under `deferred`.
  - `[false]` `[reject]` edge: an appId that first appears in `Failed` leaves no warn — `LogStateChanges` only remembers the first sighting by design (cold start, tests pin it), and a tile cannot start in `Failed`.
  - `[low]` `[reject]` edge: R2 may land after 60 s on a slow machine — fails the check, not the product; the waits are bounded (30 s + 30 s) and the common case is under 10 s.
  - `[false]` `[reject]` edge: A1 may miss `adopted` on a plain launch — the K fixture, taken from a real run, has `"adopted":false` on a launch.
  - `[low]` `[reject]` edge: no `deferred-work.md` hunk — the register lines are written after the code commit, with its SHA (as `3b5b710` in 11.3).
  - `[low]` `[reject]` edge: `IsLoaded` makes an HTTP error on a later `Reload` an exit 11 — that is the intended `loadFailed` branch of the spec.
  - `[low]` `[patch]` verification-gap #2: the `IsLoaded` boundary at 400 was not pinned; patched with rows 400 and 403.
  - `[low]` `[reject]` intent-alignment (descriptive): reading B (policy-level decisions on seams) and not A (behaviour at the real WebView2 surface) is what the diff implements for DW-114 and DW-115; the live half of `verify` is code in run R/A/L and its E2E run is the next stage — the ticket's own `verify` names the fake WebView, so the divergence is the plan's decision.
  - `[low]` `[reject]` intent-alignment (descriptive): "`jeden warn processExited`" of `verify` is implemented as the one `warn appStateChanged` to `failed` with `processExited` kept `info`; the plan's Design Notes took this reading from the description and AD-14.
  - `[low]` `[reject]` intent-alignment (descriptive): DW-175 as every entry into `Failed` (two warns for a failed start) — that is the AD-14 rule, the description names it, and the checks and plans were updated for it.
  - `[low]` `[reject]` intent-alignment (descriptive): run L and `IsLoaded` go beyond the four items — DW-116 asks that a failed shell load not only log; run L is its live evidence.
  - `[low]` `[reject]` intent-alignment (descriptive): DW-114 has no live coverage — the plan says so (its trigger cannot be made live) and the unit tests drive the bridge with the fake view.

## Design Notes

Decyzje planu (2026-11-25 (auto), etap plan, ran on UM760):
- „Jeden `warn processExited`” z `verify` czytam według opisu ticketu i AD-14: jedynym `warn` nagłej śmierci procesu jest `appStateChanged {to: failed, cause: ProcessExited}`, a `processExited` hosta zostaje `info` (AD-14 odrzuca `warn` w hoście, bo host nie zna stanu, AD-4). Kontrola sprawdza oba wpisy: `info processExited` i dokładnie jeden `warn`.
- Padnięcie przeglądarki WebView2 (`BrowserProcessExited`) to wyjście bez `Reload`: martwego `CoreWebView2` nie da się przeładować, a odtworzenie kontrolki w procesie to więcej niż zakres „konfiguracja, błędy i logowanie”; restart supervisora z adopcją daje ekran główny w ~1 s backoffu.
- Kod `ShellProcessFailed = 11`: pierwszy wolny na końcu `ExitCode` (wpis 8 dokłada kody smoke, wpis 11 kod „zastosuj wersję” po nim). Supervisor restartuje go bez zmiany `ShouldRestart` (lista mówi, czego nie restartować).
- Nieudane pierwsze załadowanie dokumentu shella idzie ścieżką startu (kod 5, `webView2StartFailed`, okno tylko bez supervisora), bo opis kodu 5 to dokładnie ten przypadek („pliki shella nie wystartowały”); nieudane późniejsze (po `Reload`) to kod 11. Bez okna dialogowego przy padnięciu w trakcie pracy także bez supervisora: modalne okno nad pustym shellem blokuje, a powód jest w logu.
- Rodzaje padnięć „inne” (GPU, utility, ramka) bez akcji: WebView2 wznawia je sam, a CSP shella ma `frame-src 'none'`; wpis `warn` z `action: none` zostaje dla diagnostyki.
- Okno powtórzenia 60 s jak `SupervisorBackoff.StableAfter`: renderer, który pada co < 60 s, jest awarią trwałą i idzie do supervisora (backoff), zamiast przeładowań w kółko.
- Most bez `Dispatcher` i `CoreWebView2` (port `IShellView`, `scheduleOnUi`), żeby `verify` („fake WebView”) testował podłączenie nawigacji, a nie sam `ShellOutbox` (luka DW-114: test sprawdzał tylko `MarkNavigated`). Decyzja o nawigacji (`navigationBlocked`) przechodzi do mostu, bo to on zna stan `ready`; `ShellWindow` tylko przepisuje `Cancel`.
- Plany odbioru zamkniętych epik dostają tylko datowaną uwagę przy liście dozwolonych `warn`; wykonanych przebiegów nie przepisuję (to historia). Zbiorczy plan odbioru po inicjatywie pisze się później i sam dopuszcza `appStateChanged` z `to: failed` (AD-14: „kontrola pisana później robi to sama”) — do przekazania w handoffie.
- Live: kontrole `check-browserhost-*` i `check-moonlight-host.ps1` robią kopię i przepisują `config\apps.json` użytkownika, więc w tej budowie na UM760 nie biegną na żywo (brief: nie pisać `config\` użytkownika); ich zmiana jest sprawdzona selftestem (`-moonlight-host`, `-e2e`), parserem i diffem, a przebieg na żywo idzie do zbiorczego odbioru.

### Nowe biegi `check-supervise.ps1`

Kroki 0-6 bez zmian; nowe biegi po I, przed ostrzeżeniami: 7 R, 8 A, 9 L, 10 ostrzeżenia, 11 Netflix (dawny 8), 12 sprzątanie (dawny 9). Przed R `Write-CheckConfig` z kafelkiem `supervise-check-native` jak w kroku 2 (bieg I go nie zmienia). Każdy bieg: `Start-TestTask`, `Find-SupervisorPair`, `snapshotPublished` C1 do 60 s, na końcu `Close-ShellWindow` ostatniego dziecka → `superviseChildExited {exitCode: 0}`, `LastTaskResult` 0, `Stop-AllOfCheck`. Procesy WebView2 dziecka C z jednej migawki `Win32_Process`: przeglądarka B = `msedgewebview2.exe` z `ParentProcessId` = C, bez `--type=` w `CommandLine`, `CreationDate` ≥ start C; renderery = `msedgewebview2.exe` z `ParentProcessId` = B i `--type=renderer` w `CommandLine`. Brak B albo rendererów → problem biegu (bez zgadywania po nazwie).
- **7. Bieg R (WebView2).** R1: zabić wszystkie renderery B dziecka C1 (`Stop-Process -Force`; liczba rendererów w dowodach); C1 do 30 s: `webViewProcessFailed {kind: RenderProcessExited, action: reload}` na `warn`, potem `shellReady`; C1 żyje, S bez nowego `supervisorChildExited`. R2 (2 s po `shellReady`, < 60 s od R1): zabić nowe renderery C1; C1: `webViewProcessFailed {action: exit}`, `shellFailed {reason: repeatedFailure, exitCode: 11}` (error), `stop {exitCode: 11}`; S `supervisorChildExited {pid: C1, exitCode: 11, attempt: 1}`; C2 `snapshotPublished`. R3: `taskkill /T /F /PID <B dziecka C2>`; C2: `webViewProcessFailed {kind: BrowserProcessExited, action: exit}`, `shellFailed {reason: browserProcessExited}`, `stop {exitCode: 11}`; S `supervisorChildExited {exitCode: 11, attempt: 2}`; C3 `snapshotPublished` (ekran główny); zamknięcie C3.
- **8. Bieg A (proces aplikacji).** A1: OK na kafelku (`Send-ShellTileKey`) → `appWindowAttached {adopted: false}` stand-inu P1 (`Foreground`); znacznik; `Stop-Process -Id P1 -Force` (exe pod `<tmp>\standin`); C1 do 15 s: `info processExited {appId}` i `appStateChanged {from: foreground, to: failed, cause: ProcessExited}` na `warn`; od znacznika do 5 s po tym wpisie dokładnie jeden wpis `warn`/`error` w całym logu biegu. A2: kontrola sama startuje stand-in P2 (`Start-Process`, okno `SDL_app` do 15 s), zabija C1 (`Stop-Process -Force`); S `supervisorChildExited`; C2 `snapshotPublished` i `appWindowAttached {adopted: true, rootPid: P2}` (`Background`); znacznik; `Stop-Process -Id P2 -Force`; C2: `info processExited` i dokładnie jeden `warn` `appStateChanged {from: background, to: failed, cause: ProcessExited}`; po zabiciu stand-inu żadnego `supervisorChildExited` (łącznie jeden, z zabicia C1).
- **9. Bieg L (dokument shella).** `<versionDir>\shell\index.html` → `index.html.check-off` (kopia kontroli; przywracana też w `finally`); każde padnięte dziecko: `navigationFailed` (error), `webView2StartFailed {supervised: true}` (error), `stop {exitCode: 5}` do 15 s od startu, bez okna `#32770` jego pid (próbkowanie jak W); plik przywrócony zaraz po drugim `supervisorChildExited`; następne dziecko `snapshotPublished`. Ocena jak `Get-ShellFailureRunProblems` z wymaganym `navigationFailed` przed `webView2StartFailed` (parametr albo osobna funkcja).
- **10. Ostrzeżenia.** Listy jak dziś plus: R `webViewProcessFailed`, `shellFailed`, `shellSendFailed` (dozwolony, niewymagany), `supervisorChildExited`, `mutexAbandoned`, `appIconMissing`; A `supervisorChildExited`, `mutexAbandoned`, `appIconMissing` i `Test-FailedStateEntry` (wymagane dokładnie 2); L jak W plus `navigationFailed`. `Get-LevelProblems` dostaje przełącznik/predykat dla `Test-FailedStateEntry`; `appStateChanged` na `warn` bez `to: failed` to problem w każdym biegu.
- **`-SelfTest`.** Fixture z biegami R, A, L (poprawny przebieg) i mutacje po jednym problemie: R — `action: exit` przy pierwszym padnięciu renderera, brak `shellReady` po reloadzie, restart po R1, `stop` z kodem innym niż 11, brak `snapshotPublished` po restarcie, `attempt` nierosnący; A — brak `warn` po zabiciu, dwa `warn` po jednym zabiciu, `processExited` na `warn`, `appStateChanged` na `warn` z `to: background`, restart dziecka po zabiciu stand-inu; L — brak `navigationFailed`, kod 11 zamiast 5, `snapshotPublished` padniętego dziecka; `Test-FailedStateEntry` na sztucznych wpisach (`to: failed` warn → true; `info`, `to: background`, inna nazwa → false).
- Help: kroki 0-12, gałęzie bez przebiegu na żywo (niżej), `.SYNOPSIS` z ticketem 11.4; werdykt PASS wymienia nowe biegi.

Gałęzie, które na żywo nie zachodzą (tylko testy): zablokowana nawigacja głównej ramki (DW-114; wyzwalacz to upuszczenie pliku albo DevTools, obu nie da się wywołać bez myszy i bez zmiany produktu), `RenderProcessUnresponsive`, wyjątek z `Reload()`, nieudane załadowanie po udanym (`loadFailed`), `shellSendFailed`, rodzaje „inne”, `ProcessExited` w `Starting`, dawne gałęzie 11.2 (kody 2 i 6, `0xE0434352`, wyjątek startu dziecka, sufit 30 s i zerowanie, `install.json` nieczytelny).

## Verification

**Commands:**
- `powershell -NoProfile -Command "$env:COMPUTERNAME; (Get-CimInstance Win32_BaseBoard).Product; (Get-CimInstance Win32_ComputerSystem).Model"` -- expected: maszyna zapisana w Implementation Notes.
- `dotnet test MediaStation.slnx` (z katalogu repo) -- expected: 0 błędów; nowe testy (`ShellBridgeTests`, `ShellRecoveryTests`, wiersze `ExitCode` 11, `ProcessExited` → jeden `warn`) wśród przechodzących.
- `powershell -NoProfile -ExecutionPolicy Bypass -File tools/check-supervise.ps1 -SelfTest` i `pwsh -NoProfile -File tools/check-supervise.ps1 -SelfTest`; to samo dla `tools/check-moonlight-host.ps1 -SelfTest`, `tools/check-browserhost-e2e.ps1 -SelfTest`, `tools/check-install.ps1 -SelfTest` -- expected: exit 0 w każdym.
- `powershell -NoProfile -ExecutionPolicy Bypass -File tools/check-checks-module.ps1`, `powershell -NoProfile -ExecutionPolicy Bypass -File tools/check-run-entries.ps1`, `pwsh -NoProfile -File tools/check-checks-module.ps1`, `pwsh -NoProfile -File tools/check-run-entries.ps1` -- expected: exit 0 w każdym (merge check `tools/*.ps1`).
- Dla `tools/check-browserhost-restart.ps1`, `-reload`, `-reconnect`, `-errors`: `pwsh -NoProfile -Command "$e=$null; [void][System.Management.Automation.Language.Parser]::ParseFile((Resolve-Path '<plik>'), [ref]$null, [ref]$e); exit $e.Count"` i to samo w `powershell` -- expected: exit 0.
- `git diff --stat c459a973c1d52ab06868bfa9f78fb88f6acf3820 -- web/ src/MediaStation.Core/Contracts` -- expected: puste (bez zmian kontraktów i `web/`, AD-16).

**E2E (fp-e2e stage):**
- `powershell -NoProfile -ExecutionPolicy Bypass -File tools/check-supervise.ps1 -Netflix` na bieżącej maszynie -- expected: `VERDICT PASS`, exit 0, kroki 0-12 w `steps.jsonl`: biegi R (renderer → `Reload` i `shellReady`; drugi w 60 s → kod 11 i restart; przeglądarka WebView2 → kod 11 i restart; ekran główny po każdym restarcie), A (`Foreground` i `Background` → `info processExited` i dokładnie jeden `warn appStateChanged … failed`, bez restartu), L (kod 5 bez okna, potem ekran główny) oraz kroki z 11.2; krok 11 (Netflix) `pass` albo `notApplicable` z powodem; po biegu brak zadania `MediaStation-Check-*`, procesu pod `$tmp`, hash `config\` bez zmian, `Programs\MediaStation` jak przed biegiem. Ścieżka na żywo do przećwiczenia: zabicie `msedgewebview2.exe` (renderer i przeglądarka) potomka dziecka pod supervisorem i zabicie stand-inu w `Foreground` i `Background`.
- `powershell -NoProfile -ExecutionPolicy Bypass -File tools/check-install.ps1` na bieżącej maszynie (regresja modułu) -- expected: `VERDICT PASS`, exit 0; exit 2 z powodem, gdy działa inna MediaStation (wtedy not applicable z tym powodem).
- Not applicable w budowie (do zbiorczego odbioru użytkownika na UM760): przebiegi na żywo `check-moonlight-host.ps1` (M2, M3), `check-browserhost-restart.ps1`, `-reload`, `-reconnect`, `-errors`, `-e2e`, bo przepisują `config\apps.json` użytkownika (kopia i przywrócenie); prawdziwy Moonlight po padnięciu shella.

**Manual checks (if no CLI):**
- Po E2E: zadanie `MediaStation` (jeśli istnieje) nieruszone; w `%LOCALAPPDATA%\MediaStation\profiles` nie przybyło katalogu; w logu użytkownika brak wpisu `start` z pid kontroli.

## Auto Run Result

Status: ready-for-dev (etap plan, `bmad-build-auto`, route `full`, pinned; halt po planowaniu). Ran on UM760 (MEDIASTATION, F7BSI, EliteMini Series), 2026-11-25, baseline `c459a973c1d52ab06868bfa9f78fb88f6acf3820`, gałąź `ticket/11.4-odpornosc-shella-pod-supervise-shelloutbox-po`. Kodu nie zmieniono. `risk: medium` (z ticketu; przegląd kodu nie podniósł). Decyzje planu (auto) są w Design Notes; przegląd kontroli i planów odbioru zrobił jeden subagent Explore (wynik w Code Map).

### Etap dev (`bmad-build-auto`, 2026-11-25 (auto), ran on UM760)

Status: built. Baseline `c459a973c1d52ab06868bfa9f78fb88f6acf3820`, commit kodu `c9cbb6d74f19e5de93a02bdc60c0de44806219e8` na gałęzi `ticket/11.4-odpornosc-shella-pod-supervise-shelloutbox-po`; wpisy rejestru i plan w osobnym commicie dokumentów.

Zmiana: `ExitCode.ShellProcessFailed = 11`; `ShellBridge` za portem `IShellView` (bez WebView2 i Dispatchera) z decyzją o nawigacji, obsługą wyjątku wysyłki, `shellReady` i `snapshotPublished` tylko po wysyłce; czysta polityka `ShellRecovery` (Reload, powtórzenie w 60 s, wyjście, start-failure); `ShellWindow` wykonuje decyzje (`webViewProcessFailed` na `warn`, `shellFailed`, `Shutdown(11)`, strażnik `Closing`); `appStateChanged` z `to: failed` na `warn` w pętli (DW-175); `Test-FailedStateEntry` i listy dozwolonych `warn` kontroli i czterech planów odbioru; w `check-supervise.ps1` biegi R, A, L i krok 10 z regułą po polu. Pliki: patrz Implementation Notes.

Review (thorough, cztery soczewki: blind-hunter, edge-case-hunter, verification-gap, intent-alignment): 27 wierszy w Review Triage Log; patche: 5 wierszy (1 medium: strażnik zamknięcia `_exiting`; 4 low: `shellReady` tylko po udanej wysyłce, `ShellRecovery.OnNavigationCompleted` z testami, granica `IsLoaded` 400/403, numery kroków w komentarzach); odroczone: 1 (`deferred` we frontmatterze: nawigacja w tym samym dokumencie); odrzucone: 21, każde z powodem w logu (m.in. brak ponawiania nieudanej wysyłki, brak limitu wolnej pętli renderera, `Classify` po nazwie enuma, niepełne liczby w `-restart` i `-reconnect`).

Follow-up review recommended: `followup_review_recommended: false`: spośród spatchowanych jest jeden `medium` i zero `high`, więc próg (`high` albo dwa `medium`) nie jest osiągnięty. Spatchowane: high 0, medium 1, low 4.

Weryfikacja (ran on UM760, po patchach, z katalogu repo):
- `dotnet test MediaStation.slnx`: 4529 testów, 0 czerwonych, 1 pominięty (jak przed zmianą); nowe: `ShellBridgeTests`, `ShellRecoveryTests`, wiersze `ExitCode` 11 i `ShouldRestart(11)`, `ProcessExited` w `Starting`/`Foreground`/`Background` daje jeden `warn`, `Transitions_that_do_not_enter_failed_stay_info`, `IsLoaded`, test źródła `ShellWindow`.
- `-SelfTest` w Windows PowerShell 5.1 i pwsh 7, każdy exit 0: `check-supervise.ps1` (112 przypadków, w tym nowe R, A, L i drzewo WebView2), `check-moonlight-host.ps1`, `check-browserhost-e2e.ps1` (25 mutacji), `check-install.ps1` (44).
- `check-checks-module.ps1` i `check-run-entries.ps1` w obu edycjach: exit 0.
- Parser PowerShell na `check-browserhost-restart/-reload/-reconnect/-errors.ps1` w obu edycjach: 0 błędów; ich diff to tylko filtr dozwolonych `warn` (i uwaga w help).
- `git diff --stat c459a97 -- web/ src/MediaStation.Core/Contracts`: puste (AD-16).
- Merge checks z `_bmad/custom/fp-orchestrator.toml`: `dotnet test` i kontrole `tools/` powyżej; zmiany w `web/` brak, więc kroki npm nie dotyczą; `check-netflix-dpad`, `check-netflix-pause`, `check-home-s10` niezmienione, więc nie dotyczą.
- Nie uruchamiano na żywo (etap E2E): `check-supervise.ps1 -Netflix` (biegi R, A, L), `check-install.ps1`.

Ryzyka resztkowe: (1) zachowanie `NavigationCompleted` dla brakującego `index.html` pod wirtualnym hostem (404 z `IsSuccess = true` albo `IsSuccess = false`) ustali dopiero bieg L; kod obsługuje oba; (2) czy `Shutdown(11)` kończy proces, gdy WebView2 już padł (R3), pokaże bieg R; (3) odrzucone niskie znaleziska powyżej; (4) nazwy rodzajów `CoreWebView2ProcessFailedKind` sprawdza tylko bieg na żywo.

Dla zbiorczego odbioru: plan odbioru po inicjatywie (nie istnieje jeszcze) musi sam dopuszczać `appStateChanged` z `data.to` = `failed` na `warn` (AD-14); przebiegi na żywo `check-moonlight-host.ps1` (M2, M3) i `check-browserhost-*` (przepisują `config\apps.json` użytkownika) idą do odbioru użytkownika.

## E2E checks

Maszyna: UM760 (MEDIASTATION, F7BSI, EliteMini Series). HEAD `b9c33219a51bfc8c62a4362d4fe2d1aec24f0ca6`, 2026-11-25 ok. 12:40-12:56 (czas lokalny z logów kontroli). Przed biegiem: brak procesu `MediaStation`, brak zadania `*MediaStation*`, brak `%LOCALAPPDATA%\Programs\MediaStation`. Po biegach kontroli: brak procesu i zadania (krok 12 cleanup `pass` w obu kontrolach). Hash `config\apps.json` użytkownika przed: `AB69FD61...6A69D`; po biegu nie sprawdzono osobno (kontrola sama go nie zapisuje).

| Scenariusz | Polecenie | Wynik | Dowód |
|---|---|---|---|
| Biegi R, A, L i kroki 11.2 (K, W) oraz Netflix | `powershell -NoProfile -ExecutionPolicy Bypass -File tools/check-supervise.ps1 -Netflix` | fail (exit 1, `VERDICT FAIL (23 problems)`, 13 min 23 s) | `%TEMP%\e2e-11.4-supervise.txt`; folder `%LOCALAPPDATA%\MediaStation\logs\supervise-evidence-20261125124026` |
| Regresja modułu instalacji | `powershell -NoProfile -ExecutionPolicy Bypass -File tools/check-install.ps1` | fail (exit 1, `VERDICT FAIL (1 problems)`: krok 6, bieg C) | `%TEMP%\e2e-11.4-install.txt`; folder `%LOCALAPPDATA%\MediaStation\logs\install-evidence-20261125125418`; kroki 1-5 i 7 `pass` |
| Przebiegi na żywo `check-moonlight-host` (M2, M3), `check-browserhost-*`, prawdziwy Moonlight | -- | not-applicable | przepisują `config\apps.json` użytkownika (plan, Design Notes); do zbiorczego odbioru |

### Fail: check-supervise.ps1 -Netflix

Oczekiwane: `VERDICT PASS`, exit 0, kroki 0-12, biegi R, A, L z wpisami z kryteriów.
Zaobserwowane (cytat z wyjścia kontroli):
- krok 3 (bieg K, 11.2): `PROBLEM: no snapshotPublished of the first child within 60 s`
- krok 4 (W): `no child showed the home screen within 120 s of the start`
- krok 7 (R): `no snapshotPublished of the first child within 60 s`, takie samo dla drugiego i trzeciego dziecka; `supervisorChildExited #2 attempt 1, expected 2`; `restartInMs 1000 does not rise above 1000`
- krok 8 (A): `no snapshotPublished of the first child within 60 s`; `A2: the second stand-in showed no SDL_app window within 15 s`; `the supervisor did not end within 60 s of the last child closing`; `0 superviseChildExited entries, expected 1`
- krok 9 (L): `no child showed the home screen within 120 s of the start`
- krok 10: `run A: 1 warn appStateChanged entries to failed in the run, expected 2`
- krok 11 (Netflix): `no snapshotPublished of the first child within 60 s`
- krok 12 cleanup: `pass`.

Wspólny objaw: dziecko nie loguje `snapshotPublished` (ekran główny) w żadnym biegu, także w biegu K z 11.2. Przez to żadne z nowych oczekiwań 11.4 (R1-R3, A1-A2, L) nie zostało ocenione na żywo: nie wiadomo, czy `Reload`, kod 11 i `warn` dla `failed` działają.

### Fail: check-install.ps1

Oczekiwane: `VERDICT PASS`. Zaobserwowane: kroki 1-5 `pass` (w tym bieg A, ekran główny: `pass`), krok 6 (bieg C, supervisor zabity): `PROBLEM: no snapshotPublished of the child within 60 s`.

### Przypuszczenie przyczyny (domysł, nie ustalone)

Dowodu w logach dziecka nie czytano (odczyt folderu dowodów został w tej sesji odrzucony przez użytkownika). Możliwe: (1) regresja w `ShellBridge` z 11.4: `snapshotPublished` jest teraz logowany tylko po udanej wysyłce, a brak widoku (przed `Attach`) lub nieudane `TrySend` nie loguje go, więc dziecko może nie logować `snapshotPublished`, mimo że ekran się rysuje; check-install bieg A przeszedł, ale tam być może `snapshotPublished` pada przy innym czasie `ready`; (2) stan maszyny (okno, sesja). Rozróżni to bieg `check-supervise.ps1` (krok K) na master `c459a97` i odczyt logu dziecka z folderu dowodów. Kod i kontrole nie zostały zmienione w tym etapie.

Gałęzie, które na żywo nie wystąpiły: wszystkie nowe (R, A, L) nie zostały oceniane z powodu powyższego; gałęzie z listy planu "tylko testy" (DW-114, `RenderProcessUnresponsive`, wyjątek z `Reload()`, `loadFailed`, `shellSendFailed`, rodzaje inne, `ProcessExited` w `Starting`) bez zmian: tylko testy jednostkowe.

E2E verdict: fail