---
title: 'Story 7.32: Adopcja pyta stronę i przeładowuje dokument bez PageRuntime'
type: 'feature'
ticket: '32'
created: '2026-11-06'
status: done
baseline_revision: 'c6c9ad118763c98d5df4bb059ebfa66ed3a9bf63'
route: 'full'
route_source: 'auto'
risk: 'high'
review: 'thorough'
review_source: 'pinned'
lenses_ran: [blind-hunter, edge-case-hunter, verification-gap, intent-alignment]
review_loop_iteration: 0
followup_review_recommended: false
context: []
warnings: [oversized]
deferred:
  - summary: >-
      A Renew or CDP drop while the adoption question is still pending on a document without PageRuntime leaves that document unreloaded: the answer is logged `{noChannel, ready}` and the reconnect sees the same `loaderId` as the adoption reference and reports ready.
    evidence: |-
      `AdoptionProbe_answer_on_a_renewed_channel_is_no_channel_without_a_reload_and_the_reconnect_reports_ready` holds `EvaluateNull`, renews before the answer and asserts no reload on either channel and one `PageSessionReady`. The reconnect's `loaderId` comparison (`CheckDocument`) cannot tell that the adoption reference itself is a document without PageRuntime; that limit predates story 7.32, which only narrows it to the window between adoption and the page's answer (normally ~1-2 ms, longer on a busy page thread). A fix needs new session state (an unanswered adoption question carried to the next channel, asked again before `PageSessionReady`), which neither the ticket nor AD-10 specify. Found by blind-hunter and edge-case-hunter, story 7.32 review.
    location: >-
      src/MediaStation.App/Hosts/Browser/BrowserHost.Probe.cs (ProbeAdoptedDocumentAsync), BrowserHost.Reconnect.cs (TryReconnectOnceAsync)
    severity: low
---

<intent-contract>

## Intent

**Problem:** Adopcja (`AdoptCdpAsync`) zapisuje `loaderId` i od razu wysyła `PageSessionReady`, więc dokument, który załadował się w przerwie MediaStation (restart po awarii, po AD-17 aktualizacja), zostaje bez PageRuntime: pilot nie działa, a kafelek wygląda zdrowo (DW-72, AD-10 „Adopcja”).

**Approach:** Po instalacji bindingu i skryptu oraz odczycie `loaderId` host pyta stronę istniejącym `DeliverAsync` kopertą `{v:1,type:"probe",id,payload:null}`; wynik z listy AD-7 daje `PageSessionReady`, `noRuntime` daje jeden `Page.reload` przez `ReloadReplacedDocumentAsync` z `trigger: adoption` (gotowość dopiero z `hello`, brak `hello` → `CdpLost`), a każdy inny wynik daje `PageSessionReady` bez reloadu. Pytanie biegnie poza zadaniem sondy i wstrzymuje tylko `PageSessionReady`.

## Boundaries & Constraints

**Always:**
- Tylko BrowserHost (`BrowserHost.Probe.cs`, `BrowserHost.Session.cs`, `BrowserHost.PageMessages.cs`, `BrowserHost.Transport.cs`), stała `type` w `PageProtocol` i testy; jedyny literał `"Runtime.evaluate"` zostaje w `BrowserHost.Transport.cs` (test-strażnik `Runtime_evaluate_literal_is_in_exactly_one_app_source_file_exactly_once` bez zmian), a `"Page.reload"` tylko w `BrowserHost.Document.cs`.
- `id` koperty z losowym prefiksem procesu (`_messagePrefix`), jak inne koperty (AD-7).
- Najwyżej jeden reload na adopcję. Spóźniony `noRuntime` przeładowuje tylko, gdy od `MarkInstalled` na kanale adopcji nie było `Page.frameNavigated` głównej ramki ani przyjętego `hello`.
- Wynik pytania liczy się tylko dla kanału adopcji: gdy w chwili wysłania albo odpowiedzi kanał sesji jest inny albo sesja jest zamykana, nie ma reloadu.
- Start (OK na kafelku, `TryReuseAdopted`), `SendAction`/`SendBack`/`SendPause`, reconnect i Stop nie czekają na pytanie; `AwaitProbeAsync` czeka na sondę, a nie na pytanie.
- Jeden wpis w logu na wynik pytania: `adoptionProbed {appId, result, action}`, `action` ∈ `ready` | `reload` | `lateNull`; `Info` dla wyników z listy AD-7 i `noRuntime`, `Warn` dla `exception`, `unexpected`, `sendFailed`, `noChannel`. Treść strony nie trafia do logu.

**Never:**
- Zmiany w `web/page`, w Orchestratorze (`src/MediaStation.Core/Orchestrator`, `src/MediaStation.App/Orchestrator`) i w istniejących testach Orchestratora.
- Nowa metoda CDP, `Runtime.enable`, porównanie URL-i, własny termin pytania w hoście, ponawianie pytania.
- Reload na błąd CDP, `exceptionDetails`, `unexpected`, `sendFailed`, `noChannel`, `noSession`.
- Używanie konta Netflixa w żywej kontroli (tylko profil `browserhost-check`).

## I/O & Edge-Case Matrix

| Scenario | Input / State | Expected Output / Behavior | Error Handling |
|----------|--------------|---------------------------|----------------|
| Zdrowy dokument | `evaluate` → `unhandled` (albo inny z listy AD-7) | `adoptionProbed {unhandled, ready}`, jeden `PageSessionReady` dopiero po odpowiedzi, bez `Page.reload` | — |
| Dokument bez PageRuntime | `evaluate` → `value: null` | `adoptionProbed {noRuntime, reload}`, jeden `Page.reload`, `pageReloaded {trigger: adoption}`; `PageSessionReady` dopiero z `hello`, dokładnie jeden | — |
| `null`, brak `hello` | jak wyżej, strona milczy | `cdpLost {reason: helloTimeout, trigger: adoption}` i jeden `CdpLost` po `cdpReconnectTimeout` od reloadu, bez `PageSessionReady` | błąd `Page.reload` czeka do tego samego terminu (istniejące zachowanie) |
| Spóźniony `null` | `Page.frameNavigated` głównej ramki albo przyjęte `hello` przed odpowiedzią `null` | `adoptionProbed {noRuntime, lateNull}`, bez reloadu, `PageSessionReady` | — |
| Brak dowodu | `exceptionDetails`, wartość spoza listy, błąd CDP (`sendFailed`), brak kanału | `adoptionProbed {<result>, ready}` (`Warn`), `PageSessionReady`, bez reloadu | — |
| Czekające pytanie | odpowiedź `evaluate` wstrzymana | `SendAction` daje `pageActionDelivered`, Start daje `AppWindowAttached` + `CommandCompleted`, Stop kończy sesję; po Stopie bez `PageSessionReady` i bez `CdpLost` | odpowiedź po Stopie nie ma skutku |

</intent-contract>

## Code Map

Ran on UM760 (`MEDIASTATION`, board `F7BSI`, `EliteMini Series`), 2026-11-06.

- `src/MediaStation.App/Hosts/Browser/BrowserHost.Probe.cs:181-278` -- `AdoptCdpAsync`: po `MarkReady`/`WatchCdp` zamiast `ReportSessionReady(session)` (linia 277) uruchomić pytanie fire-and-forget (`_ = ProbeAdoptedDocumentAsync(session, cdp)`, zadanie bez wyjątków, jak `DeliverActionAsync`). `ProbeCoreAsync` i `_probes` bez zmian, więc `AwaitProbeAsync`/`TryReuseAdopted` nie czekają na pytanie. Zaktualizować `<summary>` (dziś „Sukces daje też PageSessionReady”) i komentarz „adopcja nigdy nie przeładowuje” (linia 263).
- `src/MediaStation.App/Hosts/Browser/BrowserHost.Transport.cs:117-149` -- `DeliverAsync(appId, envelope)`: reużyć. Dodać opcjonalny parametr kanału (np. `CdpSession? only = null`): gdy podany i `session.Channel` to inny obiekt, wynik `noChannel`. `ReadDeliverResult` (linie 268-296) już mapuje `null` → `noRuntime`, `exceptionDetails` → `exception`, resztę → `unexpected`; `DeliverResults` to lista AD-7. Nowy infiks `id` nie jest potrzebny: `{_messagePrefix}-{Interlocked.Increment(ref _messageSeq)}` jak `action`.
- `src/MediaStation.App/Hosts/Browser/BrowserHost.Document.cs:46` -- `ReloadReplacedDocumentAsync(session, cdp, "adoption")`: reużyć bez zmian (uzbraja `ExpectHello` przed reloadem, loguje `pageReloaded {trigger}`, `cdpLost {reason, trigger}`).
- `src/MediaStation.App/Hosts/Browser/BrowserHost.Session.cs` -- `Session`: dodać pod `_gate` dowód dokumentu ze skryptem na bieżącym kanale (zerowany w `TryAttach`, ustawiany w `NoteNavigated` przy `_scriptInstalled` na bieżącym kanale, niezależnie od pustego `loaderId`, oraz nową metodą wołaną po przyjętym `hello`), z odczytem dla danego kanału, i flagę „reload adopcji już był” (najwyżej jeden).
- `src/MediaStation.App/Hosts/Browser/BrowserHost.PageMessages.cs:183` -- po przyjętym `hello` (obok `session.PageAnswered()`) zaznaczyć dowód; `RejectPageVersion` (linia 303) go nie zaznacza (to nie jest przyjęte `hello`). `OnCdpEvent` (linie 17-39) filtruje już bieżący kanał.
- `src/MediaStation.App/Hosts/Browser/BrowserHost.Reconnect.cs:177` -- `ReportSessionReady`: reużyć (milczy bez kanału).
- `src/MediaStation.Core/Contracts/PageMessages.cs:10-62` -- `PageProtocol`: dodać `ProbeType = "probe"` z `<summary>` (koperta host → page bez handlera i bez odpowiedzi, AD-7, AD-10). Bez rekordu i bez eksportu schematu (payload `null`, jak `back`).
- `tests/MediaStation.Core.Tests/BrowserHostTests.Support.cs:453-582` -- `FakeTransport`: `EvaluateResult` (domyślnie `handled`), `FailMethod`, `HoldMethod`/`ReleaseHeld`. Brakuje wstrzymania tylko jednej (pierwszej) odpowiedzi `Runtime.evaluate` i wyników kolejnych `evaluate` na różne wartości; dodać to w Support. `Harness.Time` (`FakeTimeProvider`) do terminu 30 s, `PostedWithSessionReady`, `WaitLog`, `Eventually`, `AddOrphan`.
- `tests/MediaStation.Core.Tests/BrowserHostTests.Probe.cs` -- testy adopcji; `ReconnectSetup` (`BrowserHostTests.cs:117`) to sekwencja metod adopcji, po zmianie dochodzi `Runtime.evaluate`. Testy BrowserHost, które porównują pełną sekwencję metod albo liczą metody po adopcji (np. `Methods().Length == 5` w `Probe_adopts_...`), dostosować do dodatkowego `Runtime.evaluate` i zapisać listę w Implementation Notes. `BrowserHostTests.Pause.cs:401` (`[OrphanAttached, PageSessionReady]`) ma przejść bez zmian.
- `tests/MediaStation.Core.Tests/BrowserHostTests.DocumentReload.cs` -- wzorce testów reloadu po reconnekcie (termin, `hello`, `cdpLost {reason: helloTimeout}`); wzorować na nich nowe testy.
- `tools/check-browserhost-adopt.ps1` -- żywa kontrola adopcji (kroki 1-6, profil `browserhost-check`, `-Service` domyślnie `netflix`, wywoływana też z `check-browserhost-e2e.ps1` z `browserhost-sample`). Krótki klient CDP do wzorowania: `tools/check-browserhost-reload.ps1:263-316` (`Get-PageWebSocket`, `Open-PageSocket`, `Invoke-PageEvaluate`, `Get-DocumentIdentity`) i `Wait-ForegroundLock`/`Stop-CouldNotRun` (linie 105, 142-157). Strzałka jako klawisz rozszerzony: `tools/check-browserhost-action.ps1:119`.
- Nie zmieniać: `web/page/**` (PageRuntime już odpowiada `unhandled` na `type` bez handlera), Orchestratora i jego testów, `BrowserHost.Reconnect.cs` poza ewentualnym komentarzem.

## Tasks & Acceptance

**Execution:**
- [x] `src/MediaStation.Core/Contracts/PageMessages.cs` -- dodać `PageProtocol.ProbeType` -- typ koperty pytania (AD-7 „Koperta `type: probe`”).
- [x] `src/MediaStation.App/Hosts/Browser/BrowserHost.Session.cs` -- dowód dokumentu ze skryptem od `MarkInstalled` na bieżącym kanale (nawigacja głównej ramki, przyjęte `hello`) i flaga jednego reloadu adopcji -- reguła spóźnionego `null`.
- [x] `src/MediaStation.App/Hosts/Browser/BrowserHost.PageMessages.cs` -- zaznaczyć dowód przy przyjętym `hello` -- jw.
- [x] `src/MediaStation.App/Hosts/Browser/BrowserHost.Transport.cs` -- opcjonalny kanał w `DeliverAsync` -- wynik tylko dla kanału adopcji, bez drugiego literału `Runtime.evaluate`.
- [x] `src/MediaStation.App/Hosts/Browser/BrowserHost.Probe.cs` -- pytanie po adopcji według I/O Matrix, wpis `adoptionProbed`, reload przez `ReloadReplacedDocumentAsync(..., "adoption")`; zaktualizować dokumentację XML -- sedno wpisu.
- [x] `tests/MediaStation.Core.Tests/BrowserHostTests.Support.cs` -- w `FakeTransport` wstrzymanie tylko pierwszej odpowiedzi `Runtime.evaluate` i kolejka wyników `evaluate` -- testy czekającego pytania i spóźnionego `null`.
- [x] `tests/MediaStation.Core.Tests/BrowserHostTests.Probe.cs` (albo nowy `BrowserHostTests.AdoptionProbe.cs`) -- testy wszystkich wierszy I/O Matrix plus: kształt koperty (`v:1`, `type:"probe"`, `id` z prefiksem, `payload:null`), `evaluate` dopiero po `Page.getFrameTree`, wartość spoza listy i `noChannel` bez reloadu, `PageSessionReady` nie przed odpowiedzią; dostosować istniejące testy sekwencji metod adopcji -- `verify` wpisu.
- [x] `tools/check-browserhost-adopt.ps1` -- (a) krok 3 (przebieg kontrolny bez nawigacji): `adoptionProbed {result: unhandled, action: ready}` i brak `pageReloaded`; (b) nowy krok po kroku 5: Home, zabicie MediaStation, osobny krótki klient CDP przeładowuje główną ramkę (`location.reload()` przez własne `Runtime.evaluate` narzędzia) i czeka na nowy dokument (inny `performance.timeOrigin`), start MediaStation, a log tego przebiegu ma `probeExisting {adopted}`, `adoptionProbed {result: noRuntime, action: reload}`, `pageReloaded {trigger: adoption}`, po nim `pageHello`, `pageSessionReady` i `pauseResolved` z `cmdId`, bez `cdpLost`; potem OK na kafelku (okno Edge na pierwszym planie) i strzałka w prawo dają nowy `pageActionDelivered`; zrzut ekranu i rekordy w `measurements.jsonl`; `Assert-Levels` także dla tego przebiegu; (c) `Wait-ForegroundLock` i kod 2 („could not run”) przy blokadzie pomiaru albo braku przeglądarki/portu; zaktualizować `.DESCRIPTION` -- żywy dowód z `verify`.
- [x] `_bmad-output/initiative-mediastation-mvp/architecture-mediastation/architecture-mediastation.md` -- punkt „Do zbudowania wpisu z DW-72” (AD-10) zastąpić krótkim „Zbudowane (story 7.32)” z nazwą wpisu `adoptionProbed` i dowodem z tej kontroli -- tekst nie może opisywać już nieistniejącego braku.
- [x] `_bmad-output/initiative-mediastation-mvp/deferred-work.md` -- DW-72: `status: closed` i `resolution:` z commitem/testami i wynikiem żywej kontroli -- ticket zamyka DW-72.

**Acceptance Criteria:**
- Given adoptowana przeglądarka z dokumentem bez PageRuntime, when MediaStation startuje, then log ma jeden `pageReloaded {trigger: adoption}`, po nim `pageHello` i dokładnie jeden `PageSessionReady`, a Orchestrator wysyła `pause` (`pauseResolved` z `cmdId`).
- Given zdrowy adoptowany dokument, when MediaStation startuje, then nie ma `Page.reload`, a `PageSessionReady` idzie raz, po odpowiedzi strony.
- Given istniejące testy Orchestratora, when `dotnet test MediaStation.slnx -c Release`, then przechodzą bez zmian w ich plikach, a test-strażnik literału `Runtime.evaluate` przechodzi.
- Given UM760 z Edge i wolną blokadą pomiaru, when `tools/check-browserhost-adopt.ps1`, then kod wyjścia 0, a dowody leżą w `logs\browserhost-adopt-evidence-<ts>`.

## Implementation Notes

Ran on UM760 (`MEDIASTATION`, board `F7BSI`, `EliteMini Series`), 2026-11-06.

- `ProbeAdoptedDocumentAsync` (`BrowserHost.Probe.cs`) startuje fire-and-forget po `MarkReady`/`WatchCdp`; `ProbeCoreAsync` i `_probes` bez zmian. Kanał inny niż kanał adopcji albo zamykany w chwili odpowiedzi (też `noChannel` z `DeliverAsync(..., only: cdp)` przy wysłaniu) daje wpis `adoptionProbed {result: noChannel, action: ready}` (`Warn`), bez reloadu i bez `PageSessionReady` z tej ścieżki, zgodnie ze szkicem z Design Notes (gotowość daje reconnect, po Stopie nic). `action` zostaje z listy `ready | reload | lateNull`, więc stan „kanał podmieniony” opisuje `result: noChannel`, a nie osobna wartość `action`. `noSession` też ma `Warn` i `ready`.
- `Session`: `_scriptDocumentSeen` (zerowany w `TryAttach`, ustawiany w `NoteNavigated` po `MarkInstalled` także bez `loaderId` i w nowym `NoteHello(cdp)`), oraz `DecideAdoptionNull(cdp)` (po przeglądzie): jedna decyzja pod jednym `_gate` sesji: inny kanał albo zamykana sesja → `NotCurrent` (`{noChannel, ready}`), dokument ze skryptem albo reload już był → `LateNull`, inaczej zajmuje jedyny reload → `Reload`. Dzięki temu nawigacja, `hello`, Stop ani Renew nie wejdą między sprawdzenia. `OnBindingCalled` dostaje `cdp`, żeby `hello` zaznaczało dowód tylko na kanale, z którego przyszło; `RejectPageVersion` go nie zaznacza.
- `FakeTransport` (Support): `EvaluateResults` (kolejka wyników kolejnych `evaluate`; wpis zaczynający się od `"error"` to błąd CDP) i `HoldFirstEvaluate`/`ReleaseFirstEvaluate` (wstrzymuje tylko pierwszą odpowiedź `Runtime.evaluate`). Helper `Adopt` czeka po `probeExisting` także na `adoptionProbed`, gdy był `cdpConnected`. Nowa stała `AdoptSetup = [.. ReconnectSetup, "Runtime.evaluate"]`.
- Dostosowane istniejące testy (dodatkowe `Runtime.evaluate` pytania po adopcji; poza nimi bez zmian): `Probe_adopts_the_live_root_without_a_launch_and_installs_only_binding_page_enable_and_script` (czeka na `adoptionProbed`, `AdoptSetup`, 6 metod i binding na indeksie 5), `Start_during_the_probe_waits_for_it_and_reuses_the_adopted_session_without_a_launch` (`AdoptSetup`), `Renew_reconnects_the_adopted_session_to_its_endpoint_on_the_reconnect_schedule` (`AdoptSetup` dla kanału adopcji), `Document_adoption_saves_the_reference_without_a_reload_and_a_later_reconnect_compares` i `Document_unread_frame_tree_on_adoption_warns_and_leaves_a_ready_session` (`AdoptSetup`), `Adoption_on_the_orchestrator_pauses_after_the_ready_session_and_hides_after_the_answer` (dwa `evaluate`: pytanie, potem `pause`). `Successful_adoption_reports_a_ready_session_after_the_window` (`BrowserHostTests.Pause.cs`) przechodzi bez zmian. Testy i pliki Orchestratora bez zmian.
- Nowy plik `tests/MediaStation.Core.Tests/BrowserHostTests.AdoptionProbe.cs` (24 przypadki, prefiks `AdoptionProbe_`). Mutacje sprawdzone ręcznie i wykryte: bez `ScriptDocumentSeen` (3 testy spóźnionego `null`), bez `NoteHello` (1), bez gałęzi `IsCurrent` po odpowiedzi (Renew i Stop), nawigacja bez `loaderId` nie jako dowód (1).
- DW-72: rejestr używa `status: done <data>` (54 wpisy, żadnego `closed`), więc wpis ma `status: done 2026-11-06` i `resolution:`.
- Żywa kontrola: krok 6 przeładowuje dokument `setTimeout(()=>location.reload(),0)` przez własne `Runtime.evaluate` narzędzia i zapisuje `documentHasRuntime` (pusta koperta przez `__msDeliver`: `null` to brak PageRuntime). `pauseResolved` z `cmdId` jest w tym przebiegu `staleAnswer`: termin `pauseConfirmMs` od adopcji minął przed `hello` (`sessionPending`, bez `cmdId`), a `pause` po `PageSessionReady` i tak poszło (AD-10 „Krok `pause` adopcji”).

**Evidence (UM760):**
- `dotnet build MediaStation.slnx -c Release`: 0 ostrzeżeń, 0 błędów.
- `dotnet test MediaStation.slnx -c Release --no-build`: 2711/2711, w tym `Runtime_evaluate_literal_is_in_exactly_one_app_source_file_exactly_once`; `"Page.reload"` tylko w `BrowserHost.Document.cs`.
- `git diff --stat c6c9ad1 -- src/MediaStation.Core/Orchestrator src/MediaStation.App/Orchestrator web/page tests/MediaStation.Core.Tests/Orchestrator*`: pusto.
- `dotnet publish src/MediaStation.App -c Release -r win-x64 --self-contained`: sukces.
- `tools/check-browserhost-adopt.ps1`: kod 0 (PASS), `%LOCALAPPDATA%\MediaStation\logs\browserhost-adopt-evidence-20261106-034701`. Krok 3: `adoptionProbed {unhandled, ready}`, bez `pageReloaded`. Krok 6: `timeOrigin` 1793936837582.4 → 1793936843130.8, `documentHasRuntime: false`; `probeExisting {adopted, rootPid: 10040}`, `adoptionProbed {noRuntime, reload}`, `pageReloaded {trigger: adoption}`, `pageHello`, `pageSessionReady`, `pauseResolved {cmdId: 20, outcome: staleAnswer}`, bez `cdpLost`; OK daje Edge na pierwszym planie, a strzałka w prawo `pageActionDelivered {key: right}`. `Assert-Levels` czyste w obu przebiegach adopcji.
- Manual check: `after-adoption.png` i `after-adoption-reload.png` pokazują ekran główny MediaStation na wierzchu, kafelek „W tle · wstrzymane”; okno Edge `iconic: true, visible: true` w `measurements.jsonl`.

- Po poprawkach z przeglądu (jedna decyzja `DecideAdoptionNull` pod zamkiem sesji, kotwica kroku 6 na `adoptionProbed`): ponowny publish i `tools/check-browserhost-adopt.ps1` kod 0, `%LOCALAPPDATA%\MediaStation\logs\browserhost-adopt-evidence-20261106-040038` (ran on UM760). Krok 3 `{unhandled, ready}`, `pageReloadedInAdoptingRun: 0`; krok 6 `documentHasRuntime: false`, `{noRuntime, reload}`, jeden `pageReloaded {trigger: adoption}`, `pageHello`, `pageSessionReady`, `pauseResolved {cmdId: 20, staleAnswer}` po `sessionPending`, bez `cdpLost`, `pageActionDelivered {key: right}`. Architektura i DW-72 wskazują ten przebieg.

## Plan Change Log

## Review Triage Log

### 2026-11-06 — Review pass
- verdicts: 32 findings — high 0, medium 0, low 20, false 12, maybe-false 0
- findings:
  - `[low]` `[defer]` (blind-hunter) Renew during the pending question on a `null` document: `noChannel`, reconnect sees the same `loaderId`, document stays without PageRuntime — real but limited to the ms window before the answer; the reconnect compare's blindness to a stale adoption reference predates this change; fix needs new carried-over state → deferred (frontmatter `deferred`).
  - `[false]` `[reject]` (blind-hunter) DW-72 closed so `/watch` in `Background` drops out of acceptance — the epic file's Notes (Decision A3, 2026-11-05) already list that UM760 acceptance step (kill MediaStation on `/watch`, Home/Back in the gap, restart, D-pad works, episode paused).
  - `[false]` `[reject]` (blind-hunter) Exception in `ProbeAdoptedDocumentAsync` leaves the session stuck — `DeliverAsync` maps `CdpException`/`OperationCanceledException` (and `CdpSession.SendAsync` wraps socket/dispose errors in `CdpException`), `ReloadReplacedDocumentAsync` catches everything; no throwing path reaches the catch.
  - `[low]` `[reject]` (blind-hunter) Real result overwritten by `noChannel` in the log when the channel is no longer current — debug detail on a rare race; the plan's contract names `noChannel` for this case.
  - `[low]` `[reject]` (blind-hunter) `action: ready` logged although no ready is posted on the `noChannel` path — rare path; the intent contract fixes `action` to `ready|reload|lateNull`.
  - `[false]` `[reject]` (blind-hunter) Spec says `noChannel` → `PageSessionReady`, code never posts it — observably equivalent: without a channel `ReportSessionReady` is silent, a replaced channel's reconnect posts its own ready, after Stop nothing is due (Design Notes).
  - `[low]` `[patch]` (blind-hunter) Reload decision not atomic (three separate `_gate` takes) — patched: one `Session.DecideAdoptionNull(cdp)` decides channel, script-document evidence and the single reload under one lock.
  - `[low]` `[patch]` (blind-hunter) `_adoptionReloaded` failure branch mislabelled as `lateNull` — same root cause; the single decision now returns `NotCurrent` for a stopping/replaced session, so the label follows the reason.
  - `[false]` `[reject]` (blind-hunter) Two `PageSessionReady` on hello + late `null` untested with the Orchestrator — AD-10: "Powtórny `pause` na pauzie niczego nie zmienia"; the second ready only repeats a harmless pause.
  - `[low]` `[reject]` (blind-hunter) Stop during the question logs `Warn`, which `Assert-Levels` would fail — needs a Stop within the ms answer window; changing the level adds a branch.
  - `[low]` `[reject]` (blind-hunter) Send-time branch of `DeliverAsync(..., only)` untested — removing it only sends one harmless probe on the new channel and the answer path still logs `noChannel`; unreachable in practice (reconnect waits ≥250 ms).
  - `[low]` `[reject]` (blind-hunter) `SendBack`/`SendPause` not tested during the pending question — same non-blocking `DeliverAsync` as the tested `SendAction`; after adoption the tile is `Background`, so the Orchestrator sends `pause` only after `PageSessionReady`.
  - `[low]` `[patch]` (blind-hunter) Architecture evidence hides that `pauseResolved` was `staleAnswer` — patched: the AD-10 „Zbudowane” bullet now says `staleAnswer` after a `sessionPending` deadline. The check accepting any outcome is what the ticket asks for (retro A9).
  - `[low]` `[reject]` (blind-hunter) Step 3 of the live check does not assert the count/order of `pageSessionReady` — the ticket's control run asks only for `unhandled` and no `pageReloaded`; order is proven by `AdoptionProbe_healthy_document_is_ready_only_after_the_answer_without_a_reload`.
  - `[low]` `[reject]` (blind-hunter) Unconditional `PSModulePath` override breaks under `pwsh -File` — the script is documented and invoked (also by e2e) as `powershell -File`; same pattern as `check-browserhost-reload.ps1`.
  - `[low]` `[reject]` (blind-hunter) `Wait-ForegroundLock` waits 240 min on a malformed lock, no pid reuse — matches AGENTS.md ("the checks' `Wait-ForegroundLock` know only the first two cases"); the merged lock handling belongs to ticket 7.30; the measurement task is unregistered.
  - `[low]` `[reject]` (blind-hunter) Absence asserted after short real-time delays — at worst a false pass on a slow agent, never a false fail; positive assertions after barriers carry the matrix rows.
  - `[low]` `[defer]` (edge-case-hunter) Adoption channel closes or renews before the answer (`sendFailed`/`noChannel`), reconnect reports ready on the stale document — same root cause as the first row; deferred with it.
  - `[false]` `[reject]` (edge-case-hunter) `sendFailed` before the watcher detaches posts `PageSessionReady` on a dying channel — the ticket mandates "`sendFailed` … daje `PageSessionReady`"; the dropped pause is answered by the reconnect's own ready.
  - `[low]` `[patch]` (edge-case-hunter) hello or navigation between `ScriptDocumentSeen` and `TryTakeAdoptionReload` reloads a healthy document — patched with the single-lock decision.
  - `[low]` `[patch]` (edge-case-hunter) Stop between `IsCurrent` and `TryTakeAdoptionReload` logs `{noRuntime, lateNull}` — patched with the single-lock decision (`NotCurrent`).
  - `[low]` `[patch]` (edge-case-hunter) Live check false-FAILs when the reloaded document's `hello` is logged before `pageReloaded` (ReloadReplacedDocumentAsync arms the hello wait before the reload for that reason) — patched: step 6 anchors the hello/ready/pause search and the "ready before reload" count on `adoptionProbed {noRuntime, reload}`.
  - `[low]` `[reject]` (edge-case-hunter) Non-numeric `pid` in `foreground.lock` throws outside `try` (exit 1) — the only writer is the project's own runner, which writes a numeric pid; the runner is unregistered.
  - `[low]` `[patch]` (edge-case-hunter) Renew between the channel check and the reload sends `Page.reload` on the replaced channel — patched with the single-lock decision.
  - `[low]` `[reject]` (verification-gap, other) `check-browserhost-e2e.ps1` kills the adopt phase at 15 min and counts exit 2 as fail while the lock is held — the pause measurement is not scheduled since 2026-11-05 (AGENTS.md); a common lock/verdict module is ticket 7.30's job.
  - `[false]` `[reject]` (intent-alignment) `noChannel` posts no `PageSessionReady` (R2a) — observably equivalent, see the blind-hunter row above.
  - `[false]` `[reject]` (intent-alignment) A `PageSessionReady` from an accepted `hello` can precede the answer (R3b) — AD-10 sends readiness "po każdym przyjętym `hello`"; the ticket's "dopiero po odpowiedzi" applies to the probe result's own readiness.
  - `[false]` `[reject]` (intent-alignment) Core contract file touched although "Tylko BrowserHost" (R4a) — the ticket excludes page and Orchestrator code; a `type` constant in `PageProtocol` is neither and changes no behaviour outside BrowserHost.
  - `[false]` `[reject]` (intent-alignment) An Orchestrator-driven BrowserHost test was edited (R5b) — the ticket names "testy adopcji w Orchestratorze"; Orchestrator test files are unchanged, and the edit only skips the new probe `evaluate` before reading the `pause` id.
  - `[false]` `[reject]` (intent-alignment) Live check proves only that `pauseResolved` exists (R6) — the ticket asks for exactly that and leaves `/watch` in `Background` to UM760 acceptance (retro A9).
  - `[false]` `[reject]` (intent-alignment) Live-check scope beyond the ticket (exit 2 for more preconditions, `PSModulePath`, extra assertion) — no harm named; exit 2 for missing prerequisites follows AGENTS.md's could-not-run rule.
  - `[false]` `[reject]` (intent-alignment) Home not tested at BrowserHost level (R7b) — Home is Orchestrator-only (`ShowShell`, mute, minimize) and never calls BrowserHost's probe path.

## Design Notes

Dlaczego pytanie poza zadaniem sondy: Start po sondzie czeka na `_probes[appId]` (`AwaitProbeAsync`), a OK na kafelku tuż po restarcie nie może czekać na wątek strony (AD-10: „akcje, Home, reconnect i Stop na nie nie czekają”; host nie ma własnego terminu pytania). Sesja jest więc `Ready` i ma kanał przed wysłaniem pytania, jak dziś.

Kształt rozstrzygnięcia (szkic, nie kod do skopiowania):

```
result = await DeliverAsync(appId, () => InboundEnvelope<object?>(ProbeType, $"{prefix}-{seq}", null), only: cdp)
if (!session.IsCurrent(cdp)) -> log, bez reloadu i bez gotowości (rozstrzyga reconnect/Stop)
if (result == "noRuntime" && !session.ScriptDocumentSeen(cdp) && session.TryTakeAdoptionReload())
    log {noRuntime, reload}; await ReloadReplacedDocumentAsync(session, cdp, "adoption")
else
    log {result, noRuntime ? lateNull : ready}; ReportSessionReady(session)
```

Gotowość po odpowiedzi przy kanale już podmienionym niczego nie dodaje, bo reconnect wysyła własne `PageSessionReady`; przy samym `noChannel` z `DeliverAsync` w chwili wysłania obowiązuje wiersz „Brak dowodu” (`ReportSessionReady` i tak milczy bez kanału).

## Verification

**Commands:**
- `dotnet build MediaStation.slnx -c Release` -- expected: 0 warnings as errors, sukces.
- `dotnet test MediaStation.slnx -c Release --no-build` -- expected: wszystkie testy zielone, w tym nowe testy pytania adopcji i `Runtime_evaluate_literal_is_in_exactly_one_app_source_file_exactly_once`.
- `git diff --stat c6c9ad118763c98d5df4bb059ebfa66ed3a9bf63 -- src/MediaStation.Core/Orchestrator src/MediaStation.App/Orchestrator web/page tests/MediaStation.Core.Tests/Orchestrator*` -- expected: pusto.
- `dotnet publish src/MediaStation.App -c Release -r win-x64 --self-contained` -- expected: sukces (przed żywą kontrolą).
- `powershell -NoProfile -ExecutionPolicy Bypass -File tools/check-browserhost-adopt.ps1` -- expected: kod 0 (PASS); kod 2 tylko z nazwanym powodem (blokada pomiaru, brak przeglądarki) i wtedy dowodem są testy jednostkowe.

**Manual checks (if no CLI):**
- Zrzuty `after-adoption.png` i zrzut po adopcji z reloadem w folderze dowodów: na wierzchu ekran główny MediaStation, okno Edge zminimalizowane.

## Auto Run Result

Status: built (ran on UM760: `MEDIASTATION`, board `F7BSI`, `EliteMini Series`).

**Summary.** After an adoption, BrowserHost now asks the page with a `probe` envelope through the existing `DeliverAsync`, only on the adoption channel and outside the probe task. Start, actions, reconnect and Stop do not wait for the answer. The outcomes:
- A result from the AD-7 list gives `PageSessionReady` after the answer.
- `noRuntime` gives one `Page.reload` through `ReloadReplacedDocumentAsync(..., "adoption")`. Readiness then comes with `hello`; no `hello` by `cdpReconnectTimeout` gives `CdpLost`.
- A late `null` after a main-frame navigation or an accepted `hello` gives readiness without a reload.
- A result that proves nothing gives readiness without a reload.

Each answer logs one `adoptionProbed {appId, result, action}`. Closes DW-72.

**Files changed**
- `src/MediaStation.Core/Contracts/PageMessages.cs`: `PageProtocol.ProbeType`.
- `src/MediaStation.App/Hosts/Browser/BrowserHost.Probe.cs`: `ProbeAdoptedDocumentAsync` and `LogAdoptionProbed`; adoption no longer reports ready before the answer.
- `src/MediaStation.App/Hosts/Browser/BrowserHost.Session.cs`: tracks evidence of a page with the runtime per channel (navigation, `hello`). `DecideAdoptionNull` decides under one lock, with at most one reload per adoption.
- `src/MediaStation.App/Hosts/Browser/BrowserHost.PageMessages.cs`: an accepted `hello` marks that evidence on its channel.
- `src/MediaStation.App/Hosts/Browser/BrowserHost.Transport.cs`: optional `only` channel in `DeliverAsync`. The guard still finds a single `Runtime.evaluate` literal.
- `tests/MediaStation.Core.Tests/BrowserHostTests.AdoptionProbe.cs` (new, 24 cases).
- `BrowserHostTests.Support.cs`: an `evaluate` result queue, and holding back only the first `evaluate`.
- `BrowserHostTests.cs`, `.Probe.cs`, `.Pause.cs`, `.Renew.cs`, `.DocumentReload.cs`: account for the extra probe `evaluate` (`AdoptSetup`).
- `tools/check-browserhost-adopt.ps1`: step 3 is the control run (`unhandled`, no `pageReloaded`). New step 6 reloads the page with the tool's own CDP connection, then checks the adoption reload, `hello`, ready, pause and the arrow key. Adds the lock wait and exit 2 for could-not-run.
- `architecture-mediastation.md` AD-10: "Zbudowane (story 7.32)".
- `deferred-work.md`: DW-72 `done 2026-11-06` with a resolution.

**Review** (thorough; blind-hunter, edge-case-hunter, verification-gap, intent-alignment): 32 findings, high 0, medium 0, low 20, false 12.
- **Patched, all low (6 rows, 3 entries):**
  - The reload decision now runs under one `Session` lock.
  - Step 6 of the live check is anchored on `adoptionProbed`.
  - The AD-10 evidence now names `staleAnswer`.
- **Deferred, low (1 entry, 2 rows):** a Renew or CDP drop while the question is pending on a page without the runtime leaves that page unreloaded.
- **Rejected:** 12 `false` rows and 12 low rows, each with its reason in the Review Triage Log.

**Follow-up review recommended:** false. Patched entries by verdict: high 0, medium 0, low 3.

**Verification** (after the patches):
- `dotnet build MediaStation.slnx -c Release`: 0 warnings, 0 errors.
- `dotnet test MediaStation.slnx -c Release --no-build`: 2711/2711 passed. This includes the 24 `AdoptionProbe_*` cases, which cover every I/O Matrix row, and the `Runtime.evaluate` literal guard.
- `git diff --stat` against the baseline for the Orchestrator code, `web/page` and the Orchestrator tests is empty.
- `dotnet publish ... --self-contained` succeeded.
- `tools/check-browserhost-adopt.ps1` exited 0 on UM760. Evidence: `browserhost-adopt-evidence-20261106-040038`.
- Screenshot `after-adoption-reload.png`: MediaStation's home screen is on top with the tile showing "W tle · wstrzymane", and Edge is minimized (`iconic: true, visible: true`).

**Residual risks**
- `/watch` in `Background` and a late `null` on real Netflix were not measured; they are in the epic's UM760 acceptance (Notes, A3).
- In the live run, `pauseConfirmMs` ran out before the reload's `hello` (`sessionPending`, then `staleAnswer`), so mute and minimize happened at the deadline (AD-10).
- The deferred Renew-during-question race.
