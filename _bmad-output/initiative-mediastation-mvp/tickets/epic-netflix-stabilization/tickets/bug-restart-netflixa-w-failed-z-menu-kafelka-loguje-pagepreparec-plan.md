---
title: 'Zamknięcie i restart z Failed bez ostrzeżeń o niedostarczonym prepareClose (AD-14)'
type: 'bugfix'
ticket: '7'
created: '2026-11-10'
status: 'built'
baseline_revision: 'f7cef6e763fbc7f353a1505476746f3b4d1b6279'
route: 'full'
route_source: 'auto'
risk: 'medium'
review: 'thorough'
review_source: 'pinned'
lenses_ran: ['blind-hunter', 'edge-case-hunter', 'verification-gap', 'intent-alignment']
review_loop_iteration: 0
followup_review_recommended: false
context: []
warnings: ['oversized']
deferred:
  - summary: >-
      A sudden exit of a live app's process (ProcessExited in Foreground or Background) logs no warn at all; after 12.7 the restart's dropped prepareClose no longer stands in for it (DW-175).
    evidence: |-
      S42 log 2026-11-08 21:50:38Z: info cdpClosed, info processExited, info appStateChanged foreground>failed (ProcessExited); live P7 of check-browserhost-restart (20261110-075829) passed with no warn. Pre-existing: the crash entry itself was always info.
    location: >-
      src/MediaStation.App/Orchestrator/OrchestratorLoop.cs (appStateChanged), BrowserHost processExited entry
    severity: low
---

<intent-contract>

## Intent

**Problem:** Zamknięcie albo restart aplikacji `web` z `Failed` wysyła `prepareClose` (AD-14), które bez sesji strony nie ma dokąd trafić; host loguje `warn pagePrepareCloseDropped {noSession}`, a Orchestrator `warn closeResolved {dropped, noSession}`, choć ta ścieżka jest oczekiwana i stop idzie zwykle (odbiór epiki 7, S42, 2026-11-08 21:51:01Z: Edge zakończył się, `failed` przez `ProcessExited`, „Uruchom ponownie”). Po 12.3 ta sama ścieżka zostaje po braku `hello`/błędzie nawigacji adopcji, wtedy z `noChannel` (sesja zostaje, kanał odpięty).

**Approach:** Orchestrator zna stan w chwili decyzji, więc `SendPagePrepareClose` dostaje pole `AppFailed` (zamknięcie zaczęte z `Failed`), a `CloseResolved` niesie to samo; host i pętla Orchestratora logują nieudane dostarczenie (`dropped`) z `Failed` na `info`, z tym samym `reason`. Z `Background` wszystko jak dziś (`warn`); `timeout` zostaje `warn` zawsze.

## Boundaries & Constraints

**Always:** nazwy wpisów, pola `appId`, `cmdId`, `outcome`, `reason` bez zmian (tylko poziom); decyzja o poziomie wyłącznie z `AppFailed` z komendy (host nie patrzy na stan kafelka, AD-10/AD-14); `AppFailed` liczone przed przejściem w `Stopping` w `OnStop`; komenda z `Background` i ze smoke (`SmokeFlow`) ma `AppFailed = false`; kod, komentarze i log po angielsku; schemat kontraktu (AD-16) eksportuje nowe pole.

**Never:** pomijanie `prepareClose` w `Failed` (AD-14 je wysyła, bo strona po `PageVersionRejected` może żyć); zmiana wpisów `pageBackDropped`, `pagePauseDropped`, `pauseResolved`, `cdpLost`; zmiana terminu 3 s i kolejności komend `OnStop`; `info` dla `timeout` albo dla `dropped {cdpLost}` z czekania (zdrowa aplikacja, sesja znika w trakcie); zmiany w `web/`; prawdziwe konto Netflix.

## I/O & Edge-Case Matrix

| Scenario | Input / State | Expected Output / Behavior | Error Handling |
|----------|--------------|---------------------------|----------------|
| S42: proces padł | `Failed` po `ProcessExited`, „Uruchom ponownie” | `info pagePrepareCloseDropped {noSession}`, `info closeResolved {dropped, noSession}`, stop i nowy start | — |
| Brak `hello` po nawigacji adopcji (12.3) | `Failed` po `CdpLost {helloTimeout}`, kanał odpięty, „Zamknij” | `info pagePrepareCloseDropped {noChannel}`, `info closeResolved {dropped, noChannel}`, `notRunning` | — |
| Strona z obcą wersją | `Failed` po `PageVersionRejected`, strona żyje | `info … {version}` w obu wpisach | — |
| Zdrowa bez sesji | `Background`, brak sesji albo kanału | `warn pagePrepareCloseDropped`, `warn closeResolved {dropped}` jak dziś | — |
| Zdrowa, sesja znika w czekaniu | `Stopping` z `Background`, `CdpLost` | `warn closeResolved {dropped, cdpLost}` jak dziś | — |
| Termin | z `Background` albo `Failed`, brak odpowiedzi 3 s | `warn closeResolved {timeout}` | — |

</intent-contract>

## Code Map

- `src/MediaStation.Core/Contracts/AppCommands.cs:58` -- `SendPagePrepareClose(long CmdId, string AppId)` → dodać `bool AppFailed = false` (opis w `<summary>`: zamknięcie z `Failed`, nieudane dostarczenie jest oczekiwane).
- `src/MediaStation.Core/Orchestrator/Orchestrator.Stop.cs:23-64` -- `OnStop`: zapamiętać `app.State == Failed` przed `app.State = Stopping` (l. 51) i podać do `BeginClose`.
- `src/MediaStation.Core/Orchestrator/Orchestrator.Close.cs` -- `BeginClose(app, stop, appFailed)`: `PendingClose` dostaje `AppFailed`, komenda też; `ReleaseClose`/`OnPrepareCloseDeadline` przekazują je do `CloseResolved`; `ResolveClose` dla `staleAnswer` bez czekania → `false`.
- `src/MediaStation.Core/Orchestrator/Orchestrator.cs:100` -- `CloseResolved(..., string? Reason)` → dodać `bool AppFailed = false`; `CloseOutcome.Dropped` doc bez zmian.
- `src/MediaStation.App/Orchestrator/OrchestratorLoop.cs:202-224` -- `LogCloseResolved`: `Timeout` albo (`Dropped` i nie `AppFailed`) → `Warn`, reszta `Info`; poprawić `<summary>`.
- `src/MediaStation.App/Hosts/Browser/BrowserHost.Transport.cs:240-267` -- `DeliverPrepareCloseAsync`: przy wyniku ≠ `handled` poziom `Info`, gdy `command.AppFailed`, inaczej `Warn`; Event `PagePrepareCloseDropped` bez zmian. Poprawić `<summary>` `SendPrepareClose` (l. 90-93).
- `src/MediaStation.Core/Smoke/SmokeFlow.cs:652`, `MissingHostPort.cs`, `DevHarnessHostPort.cs` -- bez zmian (domyślne `false`, milczą).
- Testy: `tests/MediaStation.Core.Tests/BrowserHostTests.Transport.cs:680-745` (wzór `WaitPrepareCloseDropped`, `DropReason`, `SendPrepareCloseCommand`), `BrowserHostTests.Restart.cs` (`J4Pump`, `FailLive`, J4 z `cdpLost`/`pageVersionRejected`, ścieżka `ProcessExited` w `J4_restarted_process_that_dies_*`), `BrowserHostTests.ForeignDocument.cs` (brak `hello` → `CdpLost`), `OrchestratorCloseTests.cs` (`PrepareOf`, l. 160-170, 355-365), `OrchestratorLoopTests.cs:708-800` (poziom `closeResolved`), `CoreMessageContractTests.cs:693, 1045` (pola schematu `cmdId,appId` → `cmdId,appId,appFailed`).
- `tools/check-browserhost-restart.ps1` -- żywa kontrola J4 (profil `browserhost-check`, port 9237, bez konta Netflix); lista dozwolonych `warn` (l. 448-451) dziś przepuszcza `pagePrepareCloseDropped`/`closeResolved {version}`.
- `_bmad-output/.../architecture-mediastation.md` -- AD-14 „Ślad” (l. ~539) i AD-7 (l. ~260): poziom z `Failed`.

## Tasks & Acceptance

**Execution:**
- [x] `AppCommands.cs`, `Orchestrator.cs`, `Orchestrator.Stop.cs`, `Orchestrator.Close.cs` -- pole `AppFailed` w komendzie, `PendingClose` i `CloseResolved` -- kryterium 1, 2.
- [x] `OrchestratorLoop.cs`, `BrowserHost.Transport.cs` -- poziom wpisów według `AppFailed` -- kryterium 1, 2.
- [x] Testy (najpierw czerwone na kodzie bazowym): `OrchestratorCloseTests` (restart/zamknięcie z `Failed` → komenda i `CloseResolved` z `AppFailed: true`; z `Background` → `false`; termin z `Failed` → `Timeout`), `OrchestratorLoopTests` (`closeResolved {dropped}` z `AppFailed` → `info`, bez → `warn`, `timeout` z `AppFailed` → `warn`), `BrowserHostTests.Transport` (`noSession`/`noChannel`/wynik strony z `AppFailed` → `info`, bez → `warn`, Event bez zmian), `BrowserHostTests.Restart` (J4 z `ProcessExited`, `cdpLost`, `pageVersionRejected` i brak `hello` po nawigacji adopcji: wpis hosta `pagePrepareCloseDropped` na `info`), `CoreMessageContractTests` (pole schematu) -- kryterium 3.
- [x] `tools/check-browserhost-restart.ps1` -- usunąć `pagePrepareCloseDropped`/`closeResolved` z dozwolonych `warn`; P3 i P2/P5 wymagają `info closeResolved {dropped}`; nowy P7 po P6: zabicie drzewa R4 (`Stop-Process` korzenia) → `background>failed` (`ProcessExited`), OK, OK („Uruchom ponownie”) → `info pagePrepareCloseDropped {noSession}`, `info closeResolved {dropped, noSession}`, `failed>stopping>starting>foreground`, root R5, zrzut; `.DESCRIPTION` -- kryterium 1, 3.
- [x] `architecture-mediastation.md` (AD-14 „Ślad”, AD-7 host), `.memlog.md` -- reguła poziomu z `Failed`.

**Acceptance Criteria:**
- Given kafelek `web` w `Failed` bez sesji strony (proces padł albo brak `hello` po nawigacji adopcji), when „Uruchom ponownie” albo „Zamknij” z menu, then log ma `closeResolved {outcome: dropped, reason: noSession|noChannel}` i `pagePrepareCloseDropped` na `info`, a proces kończy się zwykłym stopem (żywy P7 i testy).
- Given kafelek w `Background` z sesją, która nie odpowiada albo znika, when zamknięcie mija termin albo dostarczenie zawodzi, then `closeResolved` i `pagePrepareCloseDropped` są `warn` jak dziś.
- Given zestaw testów, when biegnie, then test reprodukcji pada na `f7cef6e` i przechodzi po poprawce, a każdy powiązany przypadek z macierzy ma test.

## Implementation Notes

- `OnStop` czyta `app.State == Failed` przed `app.State = Stopping`; `BeginClose(app, stop, appFailed)` wkłada pole do komendy i `PendingClose`, a `ReleaseClose` (też `cdpLost` w czekaniu z `OnLiveFailure`) i `OnPrepareCloseDeadline` przekazują je do `CloseResolved`. `staleAnswer` zostaje z `false` (domyślne).
- `LogCloseResolved`: `Timeout` albo (`Dropped` i nie `AppFailed`) → `Warn`, reszta `Info`. `DeliverPrepareCloseAsync`: `Info`, gdy `command.AppFailed`, inaczej `Warn`; Event bez zmian.
- `J4Pump` (`BrowserHostTests.Support.cs`) dostał `RealPrepareClose` (opcja, domyślnie wyłączona) i listę `Prepares`: z nią `prepareClose` idzie do prawdziwego hosta, więc test widzi wpis hosta i zwolnienie stopu przez jego Event. Istniejące testy J4 bez zmian.
- Trzy istniejące testy porównujące całe komendy z `Failed` (`OrchestratorFailureTests` ×2, `OrchestratorTimerTests` ×1) i `Close_from_failed_goes_the_same_way…` dostały `AppFailed: true` — to zamierzona zmiana zachowania.
- Żywa kontrola: CdpLost po terminie reconnectu i brak `hello` po nawigacji adopcji dają w hoście `noChannel` (sesja zostaje, kanał odpięty), `ProcessExited` daje `noSession` — zgodnie z macierzą.
- Korekta po review (2026-11-10 (auto)): uzasadnienie „awaria ma już własny `warn`” (Design Notes) nie jest prawdziwe dla `ProcessExited`: `processExited` i `appStateChanged … failed` są `info`. Komentarze i AD-14 mówią teraz „własny wpis”; brak `warn` przy nagłym końcu procesu to stan sprzed 12.7, odłożony jako DW-175.
- Po review: `tools/check-browserhost-reload.ps1` (krok 3, J4 po `cdpLost {helloTimeout}`) wymaga `info` dla `closeResolved {dropped, noChannel}` i `pagePrepareCloseDropped {noChannel}` zamiast tolerować `warn`; P5 kontroli restartu przypina `reason: version`.

## Plan Change Log

- 2026-11-10 (auto): pole w schemacie jest wymagane (`[property: JsonRequired]` na `AppFailed`), a w C# zostaje domyślne `false`. Powód: eksporter schematu traktuje parametr z wartością domyślną jako opcjonalny (`required` zostałoby `cmdId,appId`), a plan wymaga `cmdId,appId,appFailed`; koperta i tak zawsze niesie pole (`DefaultIgnoreCondition.Never`), więc wymagane pole zgadza się z kablem i z resztą kontraktów. Skutek: odczyt `sendPagePrepareClose` bez `appFailed` to `JsonException` (nowy test); w repo nikt poza C# nie wysyła tej komendy, a typ TS dostaje `appFailed: boolean`.

## Review Triage Log

### 2026-11-10 — Review pass
- verdicts: 27 findings — high 0, medium 1, low 20, false 6, maybe-false 0
- findings:
  - `[low]` `[patch]` blind-hunter: AD-14 „Termin `prepareClose`” nadal podaje `SendPagePrepareClose(cmdId, appId)` — poprawione na `(cmdId, appId, appFailed)` z odczytem przed `Stopping`.
  - `[low]` `[reject]` blind-hunter: lista powodów w AD-14 niepełna, brak testu `sendFailed` z `appFailed: true` — AD-14 mówi „każdy `reason`” (przykłady to nie lista zamknięta); `sendFailed` idzie tą samą gałęzią co `version`/`noRuntime` z `true`, pokrytą teorią; dopisanie wiersza nic nie zmienia w pokryciu kodu.
  - `[low]` `[patch]` blind-hunter: uzasadnienie „awaria ma już własny `warn`” fałszywe dla `ProcessExited` — komentarze w `BrowserHost.Transport.cs`, `OrchestratorLoop.cs` i AD-14 mówią „własny wpis”; brak `warn` przy nagłym końcu procesu (stan sprzed 12.7) odłożony jako DW-175 (`deferred`).
  - `[low]` `[patch]` blind-hunter: brak testu `cdpLost` w czekaniu zamknięcia z `Failed` (AD-14: `info`) — dodany wiersz `("cdpLost", "Info", "cdpLost", true)` w `OrchestratorLoopTests`; „Never” planu dotyczy zdrowej aplikacji (nawias), więc bez sprzeczności.
  - `[low]` `[patch]` blind-hunter: komentarze `BeginClose`/`CloseResolved` obiecują flagę w każdym `CloseResolved`, a `staleAnswer` ma `false` — zawężone do `ready`, `dropped`, `timeout`, z notą o `staleAnswer`.
  - `[low]` `[reject]` blind-hunter: wiersz `("cdpLost", "version", true)` w `OrchestratorCloseTests` jest stanem nieosiągalnym — Orchestrator nie patrzy na `reason`, więc wiersz testuje tę samą ścieżkę; realny `version` z `PageVersionRejected` pokrywa `J4_close_or_restart_from_failed_…` i żywe P2/P3/P5.
  - `[low]` `[reject]` blind-hunter: niesymetryczne pokrycie zamknięcia i restartu — `appFailed` liczy `OnStop` wspólnie dla obu intencji; obie są w `OrchestratorCloseTests` i J4 (`processExited`, `cdpLost`), restart z `version` w żywym P2/P5, restart z `noChannel` w żywym J4 kontroli reloadu.
  - `[low]` `[patch]` blind-hunter: P5 kontroli restartu bez `-Reason` — dodane `-Reason 'version'` i opis w `.DESCRIPTION`.
  - `[low]` `[patch]` blind-hunter: nowe komentarze w testach po polsku — przetłumaczone (nagłówek w `BrowserHostTests.Restart.cs`, dwa `<summary>` w `OrchestratorCloseTests.cs`).
  - `[low]` `[reject]` blind-hunter: odstępstwo kryterium 3 (testy nie kompilują się na `f7cef6e`, mutacja zamiast tego) nie w Plan Change Log — poprawka to edycja planu; dowód mutacji jest w Evidence.
  - `[false]` `[reject]` blind-hunter: pusty Review Triage Log — review trwało w chwili lektury; ten wpis to jego log.
  - `[low]` `[reject]` blind-hunter: `JsonRequired` łamie kontrakt bez notki w AD-16 — w `src/` nie ma odczytu kopert `Command` (jedyny `DeserializeEnvelope<Command>` to testy), komendę wysyła tylko C#; decyzja w Plan Change Log i `.memlog.md`.
  - `[low]` `[reject]` blind-hunter: `FeedUntil` nie sprawdza celu, `Posted[failedAt]` zakłada kolejność — każdy wołający sprawdza stan po `FeedUntil`; błąd byłby głośny (assert albo timeout), testy zielone w trzech pełnych przebiegach.
  - `[low]` `[patch]` edge-case-hunter: nagła śmierć procesu nie zostawia żadnego `warn` — ta sama przyczyna co trzeci wiersz blind-hunter (uzasadnienie poprawione, DW-175).
  - `[low]` `[reject]` edge-case-hunter: `FeedUntil` może zawisnąć przy innej kolejności faktów albo `Fed == 0` — jak wiersz blind-hunter wyżej: kolejność faktów w podróbce hosta jest stała, porażka byłaby głośna.
  - `[low]` `[patch]` edge-case-hunter: brak testu `cdpLost` z `Failed` — ten sam wiersz testu co wyżej.
  - `[low]` `[patch]` verification-gap: `cdpLost` w czekaniu zamknięcia z `Failed` bez testu poziomu — dodany wiersz `OrchestratorLoopTests` (jak wyżej).
  - `[medium]` `[patch]` verification-gap: `check-browserhost-reload.ps1` dalej tolerował `warn` dla `noChannel` po J4 — usunięty wyjątek `$noChannelClose` (i nieużywane `$step3From`), J4 wymaga `info` obu wpisów, `.DESCRIPTION` poprawiony; żywy przebieg PASS (`browserhost-reload-evidence-20261110-081340`).
  - `[false]` `[reject]` intent-alignment: odczyt B („stan `Failed`”) zamiast A/C („`noSession`”/„brak sesji”) — R4 epiki wybiera: restart w `Failed` z menu ma wpis „na poziomie, który nie udaje awarii”; decyzja `(auto)` w Design Notes, AD-14.
  - `[low]` `[reject]` intent-alignment: `sendFailed`/`error`/`exception` z `Failed` na `info` bez testu z `true` — jak drugi wiersz blind-hunter.
  - `[false]` `[reject]` intent-alignment: „brak sesji z innego oczekiwanego powodu” poza `Failed` niezaadresowany — opis wpisu każe `noSession` przy zdrowej aplikacji zostawić ostrzeżeniem, a zamknąć można tylko z `Background` albo `Failed` (`OnStop`).
  - `[low]` `[reject]` intent-alignment: zakres szerszy niż dwa poziomy (pole kontraktu, ryzyko `medium`) — pole jest jedynym nośnikiem stanu do hosta (AD-10), zmiana addytywna, typy TS wygenerowane i `typecheck` zielony.
  - `[false]` `[reject]` intent-alignment: S42 przepisane na `ProcessExited` wbrew plikowi odbioru — log `mediastation-2026-11-08.jsonl` 21:50:38Z: `cdpClosed`, `processExited {exitCode: 0}`, `appStateChanged foreground>failed (ProcessExited)` przed restartem o 21:51:01Z.
  - `[low]` `[reject]` intent-alignment: ścieżka adopcji bez żywego pokrycia, `pageNavigateFailed` bez testu, poziom `closeResolved` tylko w teście pętli — `pageNavigateFailed` kończy się tym samym `CdpLost` i odpiętym kanałem; żywy J4 kontroli reloadu (brak `hello` → `Failed` → restart) wymaga teraz `info` obu wpisów, a żywe P7 i J4 czytają `closeResolved` z logu pętli.
  - `[false]` `[reject]` intent-alignment: „z menu” tylko jako komunikat w testach — żywe P2, P3, P7 i J4 reloadu wysyłają prawdziwe klawisze menu.
  - `[false]` `[reject]` intent-alignment: kryterium 2 bez przypadku `Foreground` — `OnStop` ignoruje zamknięcie z `Foreground` („stan … nie pozwala na zatrzymanie”), więc ścieżka nie istnieje.
  - `[low]` `[reject]` intent-alignment: test nie pada na `f7cef6e`, bo się nie kompiluje — jak wiersz kryterium 3 blind-hunter.

## Design Notes

- Decyzja (2026-11-10 (auto)): `info` dla każdego `dropped` z `Failed`, nie tylko `noSession`. Powód: R4 („restart aplikacji w `Failed` z menu kafelka ma wpis z nazwanym powodem na poziomie, który nie udaje awarii”); awaria ma już własny `warn` (`cdpLost`, `pageMessageRejected`, `processExited`), a AD-14 mówi, że proces i tak ginie. `noChannel` to ten sam brak sesji strony po `CdpLost` (sesja zostaje, kanał odpięty), a `version` to strona, przez którą kafelek jest w `Failed`. `timeout` zostaje `warn`: strona przyjęła i nie odpowiedziała.
- Decyzja (2026-11-10 (auto)): sygnał w komendzie, nie w hoście. Host nie zna stanu kafelka (AD-10), a `noSession` przy zdrowej aplikacji ma zostać ostrzeżeniem, więc poziom może ustalić tylko Orchestrator; pole z wartością domyślną nie zmienia innych nadawców (`SmokeFlow`).

## Verification

Maszyna (2026-11-10): `MEDIASTATION`, `F7BSI`, `EliteMini Series` → ran on UM760. Przed przebiegiem: MediaStation nie działa, porty 9224 i 9237 bez nasłuchu (brak osieroconego kiosku Edge profilu `netflix`), `foreground.lock` brak.

**Commands:**
- `dotnet test` -- expected: wszystkie zielone (merge check 1); mutacja przywracająca `Warn` bez warunku → nowe testy czerwone.
- `powershell -NoProfile -ExecutionPolicy Bypass -File tools/check-checks-module.ps1`, `... tools/check-run-entries.ps1`, to samo w `pwsh -NoProfile -File` -- expected: exit 0 (merge check 4, zmiana `tools/*.ps1`).
- `dotnet publish src/MediaStation.App -c Release -r win-x64 --self-contained`, potem `powershell -NoProfile -ExecutionPolicy Bypass -File tools/check-browserhost-restart.ps1` -- expected: exit 0, dowody w `logs\browserhost-restart-evidence-<ts>`, bez `warn` poza `appIconMissing` i `pageMessageRejected {version}`.
- `powershell -NoProfile -ExecutionPolicy Bypass -File tools/check-browserhost-e2e.ps1 -Phases restart` -- expected: faza `restart` pass (zestaw uruchamia tę samą kontrolę z `browserhost-sample`; P7 nie może zepsuć macierzy wymagań), werdykt `partial` tylko z powodu jednej fazy.
- `cd web; npm ci; npm run contracts; npm run typecheck` -- expected: exit 0 (nowe pole w schemacie komendy).

**Evidence (2026-11-10, ran on UM760: `MEDIASTATION`, `F7BSI`, `EliteMini Series`; Edge 157.0.4341.42):**
- `dotnet test` (cała solucja): 2906/2906 pass, 0 ostrzeżeń kompilacji.
- Mutacja (oba `if` przywrócone do `Warn` bez warunku, w hoście i w pętli): 13 nowych przypadków czerwonych — `OrchestratorLoopTests.Close_resolved_…(dropped, Info, noSession|noChannel|version, fromFailed: True)`, `BrowserHostTests.Prepare_close_without_a_session…(appFailed: True)`, `…cdp_outage…(True)`, `…result_other_than_handled…(version|noRuntime, True)`, `J4_close_or_restart_from_failed_logs_the_dropped_prepare_close_as_info` ×5 (processExited ×2, cdpLost ×2, pageVersionRejected), `ForeignDocument_without_hello_close_from_the_menu_logs_the_dropped_prepare_close_as_info`; po przywróceniu kodu zielone. Na `f7cef6e` nowe testy nie kompilują się (brak `AppFailed`), więc za reprodukcję służy ta mutacja (poziomy jak na bazie przy nowym polu).
- `tools/check-checks-module.ps1` i `tools/check-run-entries.ps1`: exit 0 w `powershell` 5.1 i w `pwsh`.
- `dotnet publish src/MediaStation.App -c Release -r win-x64 --self-contained`, potem `tools/check-browserhost-restart.ps1`: exit 0, PASS, dowody `%LOCALAPPDATA%\MediaStation\logs\browserhost-restart-evidence-20261110-075829`. P2, P3, P5: `info pagePrepareCloseDropped {version}` i `info closeResolved {dropped, version}`; P7: `Stop-Process` R4 12268 → `background>failed:ProcessExited`, „Uruchom ponownie” → `info pagePrepareCloseDropped {noSession}`, `info closeResolved {dropped, noSession}`, `failed>stopping:RestartApp, stopping>starting:CommandCompleted, starting>foreground`, R5 13904, jeden korzeń, Edge na wierzchu. Brak `warn` poza dozwolonymi (`appIconMissing`, `pageMessageRejected {version}`).
- `tools/check-browserhost-e2e.ps1 -Phases restart`: faza `restart` exit 0 pass (P7 z `noSession` także na `browserhost-sample`), `R-restart` pass, `isolation ok`; werdykt `PARTIAL: 1 phase(s), 1 pass / 0 fail / 10 skipped` (exit 1) wyłącznie z powodu wybrania jednej fazy. Dowody `logs\browserhost-e2e-20261110-075919`.
- `web`: `npm ci`, `npm run contracts`, `npm run typecheck` exit 0; `web/contracts/generated/send-page-prepare-close.ts` ma `appFailed: boolean`.
- Prawdziwe konto Netflix nie było używane (profil `browserhost-check`, port 9237).

**Evidence after review patches (2026-11-10, ran on UM760: `MEDIASTATION`, `F7BSI`, `EliteMini Series`; przed przebiegami MediaStation nie działał, porty 9224 i 9237 bez nasłuchu, brak osieroconego kiosku `netflix`):**
- `dotnet test`: 2907/2907 zielone (nowy wiersz `cdpLost` z `Failed` w `OrchestratorLoopTests`).
- `check-checks-module.ps1` i `check-run-entries.ps1`: exit 0 w `powershell` 5.1 i w `pwsh`.
- Publish Release, potem `tools/check-browserhost-restart.ps1`: PASS, exit 0, `logs\browserhost-restart-evidence-20261110-081249`; P7: `background>failed:ProcessExited`, „Uruchom ponownie” → `info pagePrepareCloseDropped {noSession}`, `info closeResolved {dropped, noSession}`, `failed>stopping>starting>foreground`, jeden korzeń.
- `tools/check-browserhost-reload.ps1`: VERDICT PASS, exit 0, `logs\browserhost-reload-evidence-20261110-081340`; krok 3: `cdpLost {helloTimeout}` 30,001 s po `pageReloaded`, `failed`, J4 „Uruchom ponownie” z wymaganym `info` dla `closeResolved {dropped, noChannel}` i `pagePrepareCloseDropped {noChannel}` (ścieżka `Failed` bez sesji po braku `hello`, jak po nawigacji adopcji z 12.3).
- `tools/check-browserhost-e2e.ps1 -Phases restart`: faza `restart` pass, `R-restart` pass, `isolation ok`; `PARTIAL` (exit 1) tylko z wyboru jednej fazy. `logs\browserhost-e2e-20261110-081441`.
- `web` (`npm ci`, `npm run contracts`, `npm run typecheck`): exit 0 w przebiegu implementacji; poprawki po review nie zmieniły kontraktu.
- Zrzut `p7-foreground.png` z pierwszego przebiegu jest ciemny (zrobiony przed pierwszym malowaniem strony); o P7 rozstrzygają wpisy logu i drzewo procesu na pierwszym planie.
- Konto Netflix nie było używane (profil `browserhost-check`, port 9237).

## Auto Run Result

- **Status:** built (ran on UM760: `MEDIASTATION`, `F7BSI`, `EliteMini Series`).
- **Zmiana:** zamknięcie albo restart `web` zaczęte z `Failed` niesie `appFailed` w `SendPagePrepareClose` i w `CloseResolved` (liczone w `OnStop` przed `Stopping`); host loguje `pagePrepareCloseDropped`, a pętla `closeResolved {dropped}` na `info` z tym samym `reason` (`noSession` po `ProcessExited`, `noChannel` po `CdpLost`, `version` po `PageVersionRejected`, `cdpLost` w czekaniu). Z `Background` bez zmian (`warn`), `timeout` zawsze `warn`, nazwy i pola wpisów bez zmian.
- **Pliki:**
  - `src/MediaStation.Core/Contracts/AppCommands.cs` — pole `AppFailed` (wymagane w schemacie, domyślne `false` w C#).
  - `src/MediaStation.Core/Orchestrator/Orchestrator.cs`, `Orchestrator.Stop.cs`, `Orchestrator.Close.cs` — `appFailed` w `OnStop`, `PendingClose`, `CloseResolved`.
  - `src/MediaStation.App/Orchestrator/OrchestratorLoop.cs` — poziom `closeResolved`.
  - `src/MediaStation.App/Hosts/Browser/BrowserHost.Transport.cs` — poziom `pagePrepareCloseDropped` z komendy.
  - `tests/MediaStation.Core.Tests/` (`OrchestratorCloseTests`, `OrchestratorLoopTests`, `BrowserHostTests.Transport/Restart/ForeignDocument/Support`, `CoreMessageContractTests`, `OrchestratorFailureTests`, `OrchestratorTimerTests`) — testy poziomów, ścieżek do `Failed` i kontraktu.
  - `tools/check-browserhost-restart.ps1` — P2/P3/P5 wymagają `info`, nowe P7 (śmierć procesu, S42); `tools/check-browserhost-reload.ps1` — J4 wymaga `info` dla `noChannel`.
  - `architecture-mediastation.md` (AD-7 host, AD-14 „Termin `prepareClose`” i „Ślad”), `.memlog.md`, `deferred-work.md` (DW-175).
- **Review (thorough, 4 soczewki, 27 uwag):** patch 7 wpisów (medium 1: tolerancja `warn` w kontroli reloadu; low 6: uzasadnienie dla `ProcessExited`, sygnatura w AD-14, komentarze `staleAnswer`, test `cdpLost` z `Failed`, `-Reason` w P5, komentarze po angielsku); defer 1 (brak `warn` przy nagłym końcu procesu, stan sprzed 12.7, DW-175, low); odrzucone 19 z powodami w Review Triage Log (6 false, 13 low).
- **Follow-up review:** `false` — patched: high 0, medium 1, low 6.
- **Weryfikacja:** patrz Evidence (dotnet test 2907/2907, samotesty w obu powłokach, żywe kontrole restartu i reloadu PASS, faza e2e `restart` pass, web typecheck).
- **Ryzyka resztkowe:** odczyt szeroki (każdy `dropped` z `Failed` na `info`, nie tylko `noSession`) to decyzja `(auto)` do ewentualnego odwrócenia; nagły koniec procesu nie ma żadnego `warn` (DW-175); P7 zabija tylko korzeń Edge (na tej maszynie reszta drzewa znikła, bez `profileInUse`); żywa ścieżka adopcji obcego dokumentu bez `hello` na profilu `netflix` należy do odbioru epiki na UM760 (pokrywa ją test jednostkowy i ta sama ścieżka `noChannel` w kontroli reloadu).
