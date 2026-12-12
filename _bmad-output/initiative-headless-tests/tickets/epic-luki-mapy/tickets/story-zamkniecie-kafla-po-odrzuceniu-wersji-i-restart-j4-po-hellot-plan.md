---
title: 'Zamknięcie kafla po odrzuceniu wersji i restart J4 po helloTimeout (bez Edge)'
type: feature
ticket: '3'
created: '2026-12-12'
status: built
baseline_revision: '8b9af8045889998c2468d991265cf90b6c5d963a'
route: full
route_source: pinned
risk: medium
review: thorough
review_source: pinned
lenses_ran: [blind-hunter, edge-case-hunter, verification-gap, intent-alignment]
review_loop_iteration: 0
followup_review_recommended: false
context: []
warnings: []
deferred: []
---

<intent-contract>

## Intent

**Problem:** Dwie pozycje mapy pokrycia mają status `gap`: `check-browserhost-restart#P3` (po nieudanym restarcie na odrzuconej wersji strony „Zamknij” daje `failed>stopping>notRunning`, `pagePrepareCloseDropped` i `closeResolved {dropped, version}` na `info`) i `check-browserhost-reload#3` (reload bez `hello` daje `cdpLost {reason: helloTimeout}`, a restart J4 idzie przez prawdziwe `prepareClose`: `pagePrepareCloseDropped` i `closeResolved {dropped, noChannel}` na `info`, potem nowy korzeń i `pageHello`). Dziś teoria `J4_close_or_restart_from_failed_logs_the_dropped_prepare_close_as_info` nie ma przypadku `CloseApp` po `pageVersionRejected`, a `Document_reload_without_hello_fails_the_tile_and_j4_restores_the_app` biegnie z udawanym `PageCloseReady` (bez `RealPrepareClose`), więc ścieżka `noChannel` po `helloTimeout` nie ma testu.

**Approach:** Dwa nowe testy `[Fact]` w `BrowserHostTests` na prawdziwym `BrowserHost` i prawdziwym Orchestratorze (`J4Pump` z `RealPrepareClose = true`) i na `FakeTransport`: (a) w `BrowserHostTests.Restart.cs`, (b) w `BrowserHostTests.DocumentReload.cs`. Dwie pozycje mapy dostają `covered` z nazwą testu i `reason`, który nazywa część żywą. Kod produktu bez zmian.

## Boundaries & Constraints

**Always:**
- Zmieniane pliki: `tests/MediaStation.Core.Tests/BrowserHostTests.Restart.cs`, `tests/MediaStation.Core.Tests/BrowserHostTests.DocumentReload.cs`, `tools/coverage-map.json`, ten plan; przy odroczeniu `medium`/`high` także `_bmad-output/initiative-mediastation-mvp/deferred-work.md` (nagłówek `### DW-NEW-5.3-<k>: <title>`, k od 1).
- Testy bez pulpitu, bez Edge, bez okna, bez gniazda; bez cechy `Desktop`. Transport: `FakeTransport` (decyzja niżej).
- Czekanie tylko przez istniejących pomocników na `TestWait` (`Eventually`, `h.WaitLog`, `h.WaitPosted`, `WaitPrepareCloseDropped`, `pump.Feed`, `FeedUntil`, `StepToAttempt`); czas hosta tylko przez `h.Time`. Żadnych nowych limitów zegara ściany.
- Każdy test kończy się `await pump.AssertQuiet()`.
- Mapa: ASCII bez BOM, CRLF, wcięcie 2 spacje, kolejność pól `id`, `status`, `tests`, `reason`; pozycja `covered` bez `owner` i `run` (`tools/coverage-map.schema.md`). Pliki `.cs` zostają UTF-8 bez BOM, CRLF (sprawdzić `git diff --stat`: zmienione tylko dodane linie).

**Never:**
- Nie commitować zmian w `src/`, `tools/check-*.ps1`, `tools/run-gates.ps1`, `tools/test-coverage-map.ps1`, w architekturze; nic dla DW-410. Mutacje z Tasks są tylko w kopii roboczej i wracają przed commitem.
- Nie zmieniać nazw ani treści istniejących testów i pomocników (`J4Pump`, `FailLive`, `FeedUntil`, `ReconnectAndReload`, `NavigateAndSettle`, `WaitPrepareCloseDropped`, `DropReason`); nie dopisywać `InlineData` do istniejących teorii (inwentarz bramki ma jedną nazwę na teorię, więc nowy przypadek nie dałby nowej nazwy).
- Nie uruchamiać żywych checków, aplikacji, Edge ani testów `Category=Desktop`.

## I/O & Edge-Case Matrix

| Scenario | Input / State | Expected Output / Behavior | Error Handling |
|----------|--------------|---------------------------|----------------|
| (a) P3: zamknięcie po nieudanym restarcie na odrzuconej wersji | `Launch`; `FailLive(..., "pageVersionRejected")`; `EvaluateResult` transportu = `version`; `RestartApp` do `Foreground`; drugi `FailLive(..., "pageVersionRejected")`; `EvaluateResult` nowego transportu = `version`; `CloseApp` | drugi `SendPagePrepareClose` z `AppFailed: true`; wpis `pagePrepareCloseDropped` `info`, `reason: version`; fakt `PagePrepareCloseDropped(AppId, cmdId, "version")` zaraz po `PageVersionRejected`; ostatni `pump.Closes` = `CloseResolved(AppId, cmdId, Dropped, "version", AppFailed: true)`; stany `Starting, Foreground, Failed, Stopping, Starting, Foreground, Failed, Stopping, NotRunning`; oba procesy zakończone, `Processes[1].KillCalls` 1; `Starts.Count` 2, brak `StartApp` po `CloseApp`; brak `pagePrepareCloseDropped` innego niż `info` | komunikat asercji xUnit |
| (b) reload#3: restart J4 po `helloTimeout` | `Launch`; `NavigateAndSettle(first, "L1")`; reconnect na `next` (`FrameLoaderId = "L2"`) z reloadem; brak `hello`; zegar do `reloadAt + 30 s`; `RestartApp` | `CdpLost` i wpis `cdpLost` `warn`, `reason: helloTimeout`; `next.Disposed`; `SendPagePrepareClose` z `AppFailed: true`; wpis `pagePrepareCloseDropped` `info`, `reason: noChannel`, fakt `PagePrepareCloseDropped(AppId, cmdId, "noChannel")` zaraz po `CdpLost`; `Single(pump.Closes)` = `CloseResolved(AppId, cmdId, Dropped, "noChannel", AppFailed: true)`; brak `Runtime.evaluate` na `next`; stany `Starting, Foreground, Failed, Stopping, Starting, Foreground`; stary proces zabity (`KillCalls` 1), nowy żyje, `Starts.Count` 2; `hello` na nowym transporcie daje jeden `pageHello` z `webdriver: false` | komunikat asercji xUnit |
| Mutacja M1 (stara logika sprzed 12.7) | w kopii roboczej `BrowserHost.Transport.cs:345` `info: command.AppFailed` → `info: false` | (a) i (b) czerwone na poziomie wpisu (`Warn` zamiast `Info`) | po przywróceniu oba zielone |
| Mutacja M2 | w kopii roboczej `BrowserHost.Transport.cs:186` `return "noChannel";` → `return "noSession";` | (b) czerwony na `reason` (`noSession` zamiast `noChannel`) | po przywróceniu zielony |

</intent-contract>

## Code Map

Maszyna planu: ALDER (host `ALDER`, płyta `B760 Pro RS/D4`), baza `8b9af8045889998c2468d991265cf90b6c5d963a`.

- `tests/MediaStation.Core.Tests/BrowserHostTests.Restart.cs` -- miejsce testu (a). Wzory: `J4_close_after_a_failed_restart_kills_the_tree_and_launches_nothing` (`:248-277`, sekwencja restart → drugi `Failed` → `CloseApp`, udawane `prepareClose`) i `J4_close_or_restart_from_failed_logs_the_dropped_prepare_close_as_info` (`:419-461`, `RealPrepareClose`, `EvaluateResult = {"result":{"type":"string","value":"version"}}` po `FailLive`, `WaitPrepareCloseDropped`, `FeedUntil`, `h.Posted[failedAt]`). Pomocniki: `FeedUntil` (`:467-479`), `FailLive` (`:485-509`; asercja `h.Posted[posted]` i stanu `Failed`).
- `tests/MediaStation.Core.Tests/BrowserHostTests.DocumentReload.cs` -- miejsce testu (b); nazwa zaczyna się od `Document_` (konwencja pliku, `:8-12`). Wzór: `Document_reload_without_hello_fails_the_tile_and_j4_restores_the_app` (`:823-859`). Pomocniki: `NavigateAndSettle` (`:27-32`), `ReconnectAndReload` (`:69-74`), `Reloads` (`:76`); `AssertLostExactlyAtTheDeadline` (`:88-109`) jest dla `h.Posted` bez pompy, więc (b) przesuwa zegar jak wzór (`:844`) i karmi pompę.
- `tests/MediaStation.Core.Tests/BrowserHostTests.Support.cs` -- `J4Pump` (`:268-409`): `RealPrepareClose`, `Prepares`, `Closes` (`CloseResolved` każdego kroku), `States`, `Fed`, `Feed`, `Launch`, `AssertQuiet`. `Harness.Posted` (`:216`) pomija `PageHelloAccepted` i `PageSessionReady`, więc `hello` w (b) nie zmienia `Fed`.
- `tests/MediaStation.Core.Tests/BrowserHostTests.Transport.cs` -- `DropReason` (`:53`), `WaitPrepareCloseDropped` (`:647-651`).
- `tests/MediaStation.Core.Tests/BrowserHostTests.cs` -- `HelloV2` (`:55`), `HelloPayload` (`:122`), `FreshTransports` (`:150-156`), `StartSetup` (`:45`).
- `src/MediaStation.App/Hosts/Browser/BrowserHost.Transport.cs` -- tylko do odczytu (poza mutacjami). `DeliverAsync` (`:171-187`: brak sesji `noSession`, brak kanału `noChannel`); `DeliverPrepareCloseAsync` (`:327-353`, poziom `info` z `command.AppFailed`, `:345`).
- `src/MediaStation.App/Orchestrator/OrchestratorLoop.cs:226-249` -- tylko do odczytu. Poziom wpisu `closeResolved` liczy pętla z `CloseResolved.AppFailed`; `J4Pump` nie biegnie przez pętlę, więc testy sprawdzają rekord `CloseResolved`, a poziom (`dropped` z `version` i `noChannel` z `Failed` → `Info`) sprawdza już `OrchestratorLoopTests.Close_resolved_is_logged_before_the_stop_with_its_level` (`tests/MediaStation.Core.Tests/OrchestratorLoopTests.cs:907-975`).
- `tools/check-browserhost-restart.ps1:21-22`, `:507-524` (krok P3) i `tools/check-browserhost-reload.ps1:29-34` (krok 3) -- tylko do odczytu; źródło treści `reason`.
- `tools/coverage-map.json` -- pozycje `check-browserhost-restart#P3` (`:181-187`) i `check-browserhost-reload#3` (`:300-306`): `gap`, `owner`, `run`. Wzór pozycji `covered`: `check-browserhost-cdp-reset#4` (`:117-124`). Dziś `covered=27 live-only=252 gap=6`; po zmianie `covered=29 live-only=252 gap=4`.
- `tools/test-coverage-map.ps1` (`-MapPath`, `-InventoryDir`) i `tools/run-gates.ps1` (inwentarz `<LogDir>\inventory\dotnet.jsonl`, nazwa `className.name`; teoria ma jedną nazwę) -- tylko do odczytu.

## Tasks & Acceptance

**Execution:**
- [x] `tests/MediaStation.Core.Tests/BrowserHostTests.Restart.cs` -- dodać `[Fact] J4_close_after_a_failed_restart_on_a_rejected_version_drops_prepare_close_with_reason_version_as_info` (wiersz (a) macierzy): `J4Pump(h) { RealPrepareClose = true }`, `EvaluateResult` = `version` na transporcie po każdym `FailLive`; restart przez `FeedUntil(h, pump, Foreground)`, zamknięcie przez `failedAt = pump.Fed`, `CloseApp`, `WaitPrepareCloseDropped`, `FeedUntil(h, pump, NotRunning)`; asercje z macierzy; komentarz `<summary>` po angielsku (krok P3, AD-14) -- zamyka `restart#P3`.
- [x] `tests/MediaStation.Core.Tests/BrowserHostTests.DocumentReload.cs` -- dodać w sekcji „Failed i J4” `[Fact] Document_reload_without_hello_then_j4_restart_drops_prepare_close_with_no_channel_as_info` (wiersz (b) macierzy): kroki wzoru `:826-847` z `RealPrepareClose = true` i bez `background`; po `pump.Feed(3)` asercje `CdpLost`, `cdpLost` (`warn`, `helloTimeout`), `Eventually(() => next.Disposed)`; potem `failedAt = pump.Fed`, `RestartApp`, `WaitPrepareCloseDropped`, `FeedUntil(h, pump, Foreground)`; `transports.Last().PushBinding("__msBridge", HelloPayload)` i `h.WaitLog("pageHello")`; asercje z macierzy; `next.Dispose()` na końcu jak wzór -- zamyka `reload#3`.
- [x] `tools/coverage-map.json` -- dwie pozycje: `status` `covered`, `tests` z jedną nazwą `dotnet:MediaStation.Core.Tests.BrowserHostTests.<metoda>`, nowy `reason` (Design Notes), bez `owner` i `run`.
- [x] Mutacje M1 i M2 (macierz) w kopii roboczej: po każdej bieg filtra z AC 1, wynik (komenda, kod, czerwony test, komunikat asercji, ścieżka logu) w `## Verification`; potem `git restore -- src/MediaStation.App/Hosts/Browser/BrowserHost.Transport.cs` i `git diff --stat -- src` pusty.
- [x] `## Verification` tego planu -- zapis każdej komendy: komenda, kod wyjścia, commit, ścieżka logu, nazwy czerwonych testów.

**Acceptance Criteria:**
- Given gałąź z nowymi testami, when biegnie `dotnet test --project tests/MediaStation.Core.Tests --filter "(FullyQualifiedName~BrowserHostTests.J4_close_after_a_failed_restart_on_a_rejected_version|FullyQualifiedName~BrowserHostTests.Document_reload_without_hello_then_j4_restart)&Category!=Desktop"`, then kod 0, 2 passed, 0 skipped.
- Given mutacja M1 w kopii roboczej, when biegnie ten sam filtr, then kod różny od 0 i oba testy czerwone na poziomie wpisu `pagePrepareCloseDropped`; given mutacja M2, then test (b) czerwony na `reason`; po przywróceniu kod 0.
- Given gałąź, when `pwsh -NoProfile -File tools/run-gates.ps1 -Ref 5.3` biegnie w tle (limit ≥ 45 min), then `GATE PASS`, kod 0, krok `coverage-map` ma `MAP covered=29 live-only=252 gap=4` i `MAPTEST PASS`, a `dotnet.jsonl` ma rekord `PASS` dla obu nowych nazw.
- Given kopia mapy w `%TEMP%`, w której nazwa testu (a) jest zmieniona na `dotnet:MediaStation.Core.Tests.BrowserHostTests.No_such_test`, when `tools/test-coverage-map.ps1 -MapPath <kopia> -InventoryDir <LogDir bramki>\inventory`, then kod 1 i linia `FAIL check-browserhost-restart#P3: ... is not in the inventory`.
- Given gałąź, when `git diff --stat 8b9af8045889998c2468d991265cf90b6c5d963a -- src tools/check-*.ps1 tools/run-gates.ps1 tools/test-coverage-map.ps1`, then wynik pusty.

## Implementation Notes

Dev, 2026-12-12, ALDER (`B760 Pro RS/D4`). Baza `8b9af8045889998c2468d991265cf90b6c5d963a`; commit implementacji `85ad7832528eb11c6ac7f50e645dfcd5495d4d5a`.

- `BrowserHostTests.Restart.cs`: test (a) `J4_close_after_a_failed_restart_on_a_rejected_version_drops_prepare_close_with_reason_version_as_info`, wstawiony przed pomocnikiem `FeedUntil`. Droga checku P3: `FailLive` → `RestartApp` → drugi `FailLive` → `CloseApp`, oba `prepareClose` do prawdziwego hosta (`RealPrepareClose`). Powód `version` bierze host z odpowiedzi `Runtime.evaluate` fałszywej strony (`EvaluateResult`), więc ustawienie odpowiedzi nie jest martwe.
- `BrowserHostTests.DocumentReload.cs`: test (b) `Document_reload_without_hello_then_j4_restart_drops_prepare_close_with_no_channel_as_info`, wstawiony po teście `Document_reload_without_hello_fails_the_tile_and_j4_restores_the_app`. Bez wariantu `background`; po `cdpLost` kanał jest zdjęty, więc host zwraca `noChannel` bez `Runtime.evaluate`.
- Oba pliki dostały aliasy `using CloseOutcome = ...` i `using CloseResolved = ...` (jak w `ForeignDocument.cs` i `Support.cs`), bo `Orchestrator` nie jest w ich przestrzeniach nazw.
- `tools/coverage-map.json`: `check-browserhost-restart#P3` i `check-browserhost-reload#3` na `covered`, `tests` z jedną nazwą, `reason` z Design Notes, bez `owner` i `run`. Liczba według `status`: `covered=29 gap=4 live-only=252`.
- Pierwszy bieg obu testów był zielony (bez poprawek). Mutacje M1 i M2 czerwone zgodnie z macierzą; `src` przywrócony (`git diff --stat -- src` pusty).
- CRLF: oba pliki `.cs` i mapa mają same CRLF, bez BOM; `git diff --stat` pokazuje tylko dodane linie.
- Skrypty pomocnicze (wstawienie testów, mutacje, mapa) leżą w `%TEMP%\mediastation-briefs\5.3-*.ps1`, poza repozytorium.

## Plan Change Log

## Review Triage Log

### 2026-12-12 — Review pass
- lenses: blind-hunter, edge-case-hunter, verification-gap, intent-alignment (review `thorough`, pinned). Diff: `git diff 8b9af8045889998c2468d991265cf90b6c5d963a HEAD -- . ':(exclude)_bmad-output'` (commit `85ad7832`), plik `%TEMP%\mediastation-briefs\5.3-dev-diff.patch`.
- verdicts: 8 findings — high 0, medium 0, low 3, false 5, maybe-false 0
- findings:
  - `[false]` `[reject]` Blind 1: test (a) ustawia `EvaluateResult`, ale nie dowodzi, że poszło `Runtime.evaluate` — `DeliverAsync` (`BrowserHost.Transport.cs:187-197`) bierze powód `version` wyłącznie z odpowiedzi tego wywołania; bez niego powód byłby inny (`sendFailed` albo `handled`), więc asercja `version` dowodzi drogi.
  - `[low]` `[reject]` Blind 2: pierwszy `WaitPrepareCloseDropped` (restart) nie sprawdza powodu ani poziomu — ten przypadek pokrywa istniejąca teoria `J4_close_or_restart_from_failed_logs_the_dropped_prepare_close_as_info` (`pageVersionRejected`, restart); dodanie asercji powielałoby ją, a luka nie zagraża nikomu w codziennej pracy.
  - `[low]` `[reject]` Blind 3: test (a) nie sprawdza `h.Process.KillCalls`, test (b) tak — macierz wiersza (a) wymaga `HasExited` obu procesów i `KillCalls` 1 dla `Processes[1]`, co test sprawdza; kill pierwszego procesu pokrywa `J4_close_after_a_failed_restart_kills_the_tree_and_launches_nothing`.
  - `[low]` `[reject]` Blind 4: `h.Posted[failedAt]` po indeksie — ten sam wzór ma istniejąca teoria (`h.Posted[failedAt]`), a dodatkowy fakt między awarią a `prepareClose` złamałby też stany i `FeedUntil`; test padłby głośno, nie po cichu.
  - `[false]` `[reject]` Blind 5: pozycje mapy tracą `owner` i `run` — schemat (`tools/coverage-map.schema.md`) każe `covered` bez `owner` i `run`; wzór `check-browserhost-cdp-reset#4` jest taki sam, a część żywą nazywa `reason` (decyzja planu, 2026-12-12 (auto)). Sąsiednie P4/P5 są `live-only`, bo nie mają części bez pulpitu.
  - `[false]` `[reject]` Blind 6: `reason` twierdzi więcej niż diff — `OrchestratorLoopTests.Close_resolved_is_logged_before_the_stop_with_its_level` istnieje (`OrchestratorLoopTests.cs:907-975`, potwierdził lens verification-gap), a asercje `starting>foreground`, `pageHello` i `webdriver false` są w teście (b); jedna nazwa na pozycję to wymóg planu i inwentarza bramki.
  - `[false]` `[reject]` Intent 1: wąska część żywa (brak procesu profilu prawdziwego Edge) zapisana tylko w `reason`, nie jako `live-only` — ticket mówi „jeśli pozycja ją obejmuje; reszta jest `covered`”; plan wybrał `covered` z `reason` (Design Notes, 2026-12-12 (auto)), schemat to dopuszcza, a pozycja `live-only` straciłaby część bez pulpitu.
  - `[false]` `[reject]` Intent 5: diff nie pokazuje „czerwony na starej logice” — dowód jest w planie (`## Verification`, mutacje M1 i M2, logi `5.3-dev-test-M1.log` i `5.3-dev-test-M2.log`), nie w diffie; wymóg dotyczy procesu, nie treści diffu.
- Lenses `edge-case-hunter` i `verification-gap`: bez znalezisk. `intent-alignment` jest opisowy; jego pozostałe punkty (test (b) szerszy niż ticket, wersja wstrzyknięta, fałszywy transport zamiast loopback, aliasy `using`) opisują wybory planu, a nie błędy, więc bez wiersza.
- routing: brak `patch`, brak `defer`, brak `intent_gap` i `bad_plan`; `deferred: []`, `followup_review_recommended: false`.

## Design Notes

Decyzja (2026-12-12 (auto), plan 5.3): transport fałszywy, nie loopback z 5.1. Obie luki dotyczą ścieżki zamknięcia hosta i Orchestratora (`prepareClose` z `Failed`, powody `version` i `noChannel`), a nie bajtów na gnieździe; prawdziwy transport sprawdza już 5.1. Ticket pozwala na oba.

Decyzja (2026-12-12 (auto), plan 5.3): obie pozycje dostają `covered` z `reason`, który nazywa część żywą (brak procesu profilu prawdziwego Edge, klawisze AppMenu, prawdziwy dokument), jak w 5.1; schemat na to pozwala, a pozycja `live-only` nie jest potrzebna, bo krok ma część bez pulpitu.

Decyzja (2026-12-12 (auto), plan 5.3): test (a) idzie drogą checku (P2, potem P3: restart, drugi `Failed`, `CloseApp`), a nie samym `CloseApp` po pierwszym `Failed`, bo tak wygląda krok P3; oba `prepareClose` idą do prawdziwego hosta. Test (b) bez wariantu `background` (check ma kafel na pierwszym planie).

Nowe `reason` w mapie (angielski, ASCII):
- `check-browserhost-restart#P3`: `the test closes the tile from Failed after a failed restart on a rejected page version (real BrowserHost and Orchestrator, a fake transport whose page answers version): CloseApp gives failed>stopping>notRunning, pagePrepareCloseDropped on info with reason version, CloseResolved dropped with reason version from Failed, the tree killed and no new start (the info level of closeResolved is in OrchestratorLoopTests); the real AppMenu keys and no browser process of a real Edge profile left stay in the live check (AD-18)`.
- `check-browserhost-reload#3`: `the test lets the reload of a replaced document go without hello (cdpLost with reason helloTimeout at the deadline from the reload), then restarts the Failed tile through J4 with the real prepareClose: pagePrepareCloseDropped on info with reason noChannel, CloseResolved dropped with reason noChannel from Failed, starting>foreground and a new pageHello with webdriver false (the info level of closeResolved is in OrchestratorLoopTests); a real document commit in the outage window, the silent page and the AppMenu keys of a real Edge stay in the live check (AD-18)`.

## Verification

Każdy pełny bieg testów: całe wyjście do `C:\Users\fpiec\AppData\Local\Temp\mediastation-briefs\5.3-dev-test-<k>.log` (albo ścieżki z briefu Deva); w planie ścieżka, kod wyjścia, commit i nazwa każdego czerwonego testu.

**Commands:**
- `dotnet build MediaStation.slnx` -- expected: kod 0, bez nowych ostrzeżeń w zmienionych plikach.
- `dotnet test --project tests/MediaStation.Core.Tests --filter "(FullyQualifiedName~BrowserHostTests.J4_close_after_a_failed_restart_on_a_rejected_version|FullyQualifiedName~BrowserHostTests.Document_reload_without_hello_then_j4_restart)&Category!=Desktop"` -- expected: kod 0, 2 passed, 0 skipped.
- Mutacje M1 i M2 (Tasks) z tym samym filtrem -- expected: M1 kod różny od 0, oba czerwone; M2 kod różny od 0, (b) czerwony; po przywróceniu kod 0 i `git diff --stat -- src` pusty.
- `dotnet test --project tests/MediaStation.Core.Tests --filter "FullyQualifiedName~BrowserHostTests&Category!=Desktop"` -- expected: kod 0 (cała rodzina; nowe testy nie psują starych).
- `pwsh -NoProfile -File tools/run-gates.ps1 -Ref 5.3` w tle, limit ≥ 45 min (około 20-27 min) -- expected: `GATE PASS`, kod 0; `MAP covered=29 live-only=252 gap=4`, `MAPTEST PASS`. Krok `dotnet-test` bramki biegnie `dotnet test --filter "Category!=Desktop"`, więc osobny pełny bieg nie jest potrzebny. `FAIL gate-mutex` = could-not-run, nie czerwień.
- `Select-String` na `<LogDir>\inventory\dotnet.jsonl` dla dwóch nowych nazw -- expected: 2 rekordy `PASS`.
- Przypadek ujemny mapy (AC 4) na inwentarzu tej bramki -- expected: kod 1, `FAIL check-browserhost-restart#P3: ... is not in the inventory`.
- `git diff --stat 8b9af8045889998c2468d991265cf90b6c5d963a -- src tools/check-*.ps1 tools/run-gates.ps1 tools/test-coverage-map.ps1` -- expected: pusto.

**Record dev (ALDER `B760 Pro RS/D4`, 2026-12-12; maszynę potwierdza brief: ALDER):**
- `git merge-base --is-ancestor 8b9af8045889998c2468d991265cf90b6c5d963a HEAD`: kod 0.
- `dotnet build MediaStation.slnx` (na zmianach bez commitu, potem na `85ad7832`): kod 0; ostrzeżenia tylko w istniejących plikach `MediaStation.App.Tests` (xUnit2031, xUnit1031, xUnit1051, CA1416), żadnego w zmienionych plikach. Log: `%TEMP%\mediastation-briefs\5.3-dev-build-1.log`.
- `dotnet test --project tests/MediaStation.Core.Tests --filter "(FullyQualifiedName~BrowserHostTests.J4_close_after_a_failed_restart_on_a_rejected_version|FullyQualifiedName~BrowserHostTests.Document_reload_without_hello_then_j4_restart)&Category!=Desktop"` (bieg 1, na zmianach przed commitem `85ad7832`): kod 0, 2 passed, 0 skipped. Log: `%TEMP%\mediastation-briefs\5.3-dev-test-1.log`.
- Mutacja M1 (`info: command.AppFailed)` → `info: false)` w `BrowserHost.Transport.cs`), ten sam filtr: kod 2; czerwone oba testy: `Document_reload_without_hello_then_j4_restart_drops_prepare_close_with_no_channel_as_info` i `J4_close_after_a_failed_restart_on_a_rejected_version_drops_prepare_close_with_reason_version_as_info`, komunikat `Assert.Equal() Failure: Values differ, Expected: Info, Actual: Warn`. Log: `%TEMP%\mediastation-briefs\5.3-dev-test-M1.log`. Po `git restore` `git diff --stat -- src` pusty.
- Mutacja M2 (`return "noChannel";` → `return "noSession";` w `DeliverAsync`), ten sam filtr: kod 2; czerwony tylko `Document_reload_without_hello_then_j4_restart_drops_prepare_close_with_no_channel_as_info`, komunikat `Strings differ, Expected: "noChannel", Actual: "noSession"`. Log: `%TEMP%\mediastation-briefs\5.3-dev-test-M2.log`. Po `git restore` `git diff --stat -- src` pusty.
- `dotnet test --project tests/MediaStation.Core.Tests --filter "FullyQualifiedName~BrowserHostTests&Category!=Desktop"` (bieg 2, na zmianach przed commitem `85ad7832`): kod 0, total 988, succeeded 988, failed 0, skipped 0. Log: `%TEMP%\mediastation-briefs\5.3-dev-test-2.log`. Czerwonych testów: brak.
- `git diff --stat 8b9af8045889998c2468d991265cf90b6c5d963a -- src tools/check-*.ps1 tools/run-gates.ps1 tools/test-coverage-map.ps1`: pusto (na `85ad7832`).
- Mapa po zmianie (liczba według `status`): `covered=29 gap=4 live-only=252`; `ConvertFrom-Json` czyta plik, brak znaków spoza ASCII.
- Przegląd (krok 4, `thorough`): 8 znalezisk, 0 patchy, 0 odroczeń (patrz `## Review Triage Log`).
- Bramka `pwsh -NoProfile -File tools/run-gates.ps1 -Ref 5.3` (w tle, bez `__COMPAT_LAYER`, limit powyżej 45 min; na commicie `7322f1b6`, drzewo czyste): ostatnia linia `GATE PASS`. Linie: `DOTNET passed=6402 failed=0 skipped=0 desktopExcluded=110`; `RUNNER dotnet passed=3799 failed=0 skipped=0`, `RUNNER vitest passed=2476`, `RUNNER vitest-edge passed=111`, `RUNNER node passed=131`, `RUNNER selftest passed=5120`, `RUNNER check passed=1442 failed=0 skipped=16` (wszystkie `failed=0`); `CHECKS runs=14 failed=0`; `MAP covered=29 live-only=252 gap=4`; `MAPTEST PASS` (`<LogDir>\coverage-map.log`). Logi: stdout `%TEMP%\mediastation-briefs\5.3-dev-gate.log`, `<LogDir>` = `%TEMP%\mediastation-briefs\5.3-gate`.
- `<LogDir>\inventory\dotnet.jsonl`: po jednym rekordzie `PASS` (`rows` 1) dla `BrowserHostTests.J4_close_after_a_failed_restart_on_a_rejected_version_drops_prepare_close_with_reason_version_as_info` i `BrowserHostTests.Document_reload_without_hello_then_j4_restart_drops_prepare_close_with_no_channel_as_info`.
- Przypadek ujemny mapy (AC 4): kopia mapy w `%TEMP%\mediastation-briefs\5.3-map-negative.json` z nazwą testu (a) zmienioną na `BrowserHostTests.No_such_test`, `tools/test-coverage-map.ps1 -MapPath <kopia> -InventoryDir <LogDir>\inventory`: kod 1, linia `FAIL check-browserhost-restart#P3: the test "dotnet:MediaStation.Core.Tests.BrowserHostTests.No_such_test" is not in the inventory`, `MAPTEST FAIL: 1 problems`.
- `git diff --stat 8b9af8045889998c2468d991265cf90b6c5d963a -- src tools/check-*.ps1 tools/run-gates.ps1 tools/test-coverage-map.ps1` po bramce: pusto.
- Test z bramki (`dotnet-test`, `Category!=Desktop`) zastępuje osobny pełny bieg; pełnych biegów `dotnet test` dev miał dwa (cel: `5.3-dev-test-1.log`, rodzina `BrowserHostTests`: `5.3-dev-test-2.log`), oba bez czerwonych testów.

**Live (not-applicable: live checks off):**
- `tools/check-browserhost-restart.ps1` krok P3 (klawisze AppMenu „Zamknij”, brak procesu profilu prawdziwego Edge) i `tools/check-browserhost-reload.ps1` krok 3 (prawdziwy dokument podmieniony w przerwie, cicha strona, restart z AppMenu): `not-applicable`, powód `live checks off`; etap weryfikacji też jest wyłączony (`Verification stage: off`), więc żadna sesja ich nie uruchamia.

**Record (plan, ALDER B760 Pro RS/D4, 2026-12-12, baza `8b9af8045889998c2468d991265cf90b6c5d963a`):**
- Maszyna: `ALDER`, płyta `B760 Pro RS/D4`, model `B760 Pro RS/D4`.
- `git merge-base --is-ancestor 8b9af8045889998c2468d991265cf90b6c5d963a HEAD`: kod 0.
- `tools/coverage-map.json` na bazie (`ConvertFrom-Json`, liczba według `status`): `covered=27 gap=6 live-only=252`; luki: `check-browserhost-restart#P3`, `-restart#P7`, `-errors#A`, `-reload#3`, `check-install#6`, `check-moonlight-host#M3`.
- Pełnych biegów testów w planie nie było.

## Auto Run Result

Etap dev (2026-12-12, ALDER `B760 Pro RS/D4`, route `full`, review `thorough`). Status: `built`. Ten blok zastępuje blok etapu planu (`ready-for-dev`).

**Zmiana:** dwa nowe testy `[Fact]` w `BrowserHostTests` na prawdziwym `BrowserHost` i prawdziwym Orchestratorze (`J4Pump` z `RealPrepareClose = true`) na `FakeTransport`; dwie pozycje mapy pokrycia przeszły z `gap` na `covered`. Kod produktu bez zmian.

**Pliki:**
- `tests/MediaStation.Core.Tests/BrowserHostTests.Restart.cs` -- test (a) zamknięcia po nieudanym restarcie na odrzuconej wersji (`reason: version`, `info`) + aliasy `using`.
- `tests/MediaStation.Core.Tests/BrowserHostTests.DocumentReload.cs` -- test (b) restartu J4 po `helloTimeout` (`reason: noChannel`, `info`, nowy `pageHello`) + aliasy `using`.
- `tools/coverage-map.json` -- `check-browserhost-restart#P3` i `check-browserhost-reload#3`: `covered`, jedna nazwa testu, `reason` z częścią żywą (AD-18); `covered=29 live-only=252 gap=4`.
- Ten plan.

**Commity:** `85ad7832528eb11c6ac7f50e645dfcd5495d4d5a` (testy i mapa), `7322f1b6d4b787c8a1e0016ca731fa4e70bdfdfc` (plan: triage i rekord), commit końcowy planu (status `built`) zamyka etap.

**Przegląd (`thorough`, 4 lensy):** 8 znalezisk: high 0, medium 0, low 3, false 5. Patche: 0. Odroczone: 0 (`deferred: []`, brak wpisu w `deferred-work.md`). Odrzucone: wszystkie 8, z powodami w `## Review Triage Log`.

**Zalecenie ponownego przeglądu:** `false` (patchy 0: high 0, medium 0).

**Weryfikacja:** budowa kod 0; dwa nowe testy zielone (2 passed); M1 czerwone oba, M2 czerwony (b), po przywróceniu `src` czysty; rodzina `BrowserHostTests` 988 passed; bramka `GATE PASS`, `MAP covered=29 live-only=252 gap=4`, `MAPTEST PASS`, oba testy `PASS` w `dotnet.jsonl`; przypadek ujemny mapy kod 1. Pozycje żywe (`check-browserhost-restart` P3, `check-browserhost-reload` krok 3): `not-applicable`, `live checks off`.

**Ryzyka resztkowe:** brak procesu profilu prawdziwego Edge, klawisze AppMenu i prawdziwy dokument w przerwie zostają w żywych checkach (AD-18); poziom `info` wpisu `closeResolved` pokrywa `OrchestratorLoopTests`, nie nowe testy. Fałszywy transport nie sprawdza bajtów na gnieździe (to 5.1).

**Open:** brak.
