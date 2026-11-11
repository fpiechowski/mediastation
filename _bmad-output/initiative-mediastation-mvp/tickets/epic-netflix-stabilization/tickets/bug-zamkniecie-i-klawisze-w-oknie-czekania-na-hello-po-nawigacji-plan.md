---
title: 'Zamknięcie, restart i klawisze w oknie czekania na hello po adopcji bez ostrzeżeń (AD-14, R4)'
type: 'bugfix'
ticket: '12'
created: '2026-11-10'
status: done
baseline_revision: '985c2cc42c2f51e7d3f9e50f9a665ef985eab778'
route: 'full'
route_source: 'auto'
risk: 'high'
review: 'thorough'
review_source: 'pinned'
lenses_ran: ['blind-hunter', 'edge-case-hunter', 'verification-gap', 'intent-alignment']
review_loop_iteration: 0
followup_review_recommended: false
context: []
warnings: ['oversized']
deferred:
  - summary: >-
      Home and Back while the adoption waits for hello still log warn pagePauseDropped, warn pauseResolved {dropped} and warn pageBackDropped, because SendPagePause and SendPageBack carry no adoptionPending (DW-189).
    evidence: |-
      Pre-existing, outside the ticket's named entries: Home from Foreground goes through BeginLeave(sendPause: true), so SendPagePause reaches a document without PageRuntime (noRuntime) and DeliverPauseAsync logs warn; Back gives SendPageBack and warn pageBackDropped the same way. On Netflix the window lasts as long as the start page loads, so S29-S31 can show these warnings (R4).
    location: >-
      src/MediaStation.Core/Orchestrator/Orchestrator.Leave.cs (BeginLeave), src/MediaStation.App/Hosts/Browser/BrowserHost.Transport.cs (DeliverPauseAsync, DeliverBackAsync)
    severity: medium
  - summary: >-
      `AppState.AdoptionPending` nie ma limitu czasu: adopcja, która kończy się błędem programu bez `PageSessionReady` i bez `CdpLost`, zostawia flagę do stopu. (DW-190)
    evidence: |-
      Wpis rejestru `deferred-work.md` DW-190 z tej budowy; dopisany do frontmattera przy zamknięciu epiki (retro A4, R2-P1, DW-218), Sofia 2026-11-11 (auto).
    location: >-
      src/MediaStation.Core/Orchestrator/Orchestrator.Attach.cs (`OnAdopt`); src/MediaStation.App/Hosts/Browser/BrowserHost.Probe.cs (`ProbeAdoptedDocumentAsync`, `browserCommandFailed`, `browserProbeFailed` po `AppWindowAttached`); BrowserHost.Document.cs (`SendAndAwaitHelloAsync`, `cdpReconnectFailed`)
    severity: low
  - summary: >-
      OK na kafelku `web` w trakcie `ProbeExisting` po restarcie MediaStation daje start, który przejmuje adoptowaną sesję bez `OnAdopt`, więc okno czekania na stronę zostaje bez `adoptionPending`. (DW-191)
    evidence: |-
      Wpis rejestru `deferred-work.md` DW-191 z tej budowy; dopisany do frontmattera przy zamknięciu epiki (retro A4, R2-P1, DW-218), Sofia 2026-11-11 (auto).
    location: >-
      src/MediaStation.Core/Orchestrator/Orchestrator.Attach.cs (`AppWindowAttached` w `Starting`, `OnAdopt`); src/MediaStation.App/Hosts/Browser/BrowserHost.Launch.cs (`TryReuseAdopted`); BrowserHost.Probe.cs
    severity: low
  - summary: >-
      Back w oknie czekania na `hello` po adopcji dalej daje `warn backTimeout`: host loguje niedostarczone `back` na `info` (DW-189), ale bez Eventu Orchestrator czeka na termin 500 ms. (DW-192)
    evidence: |-
      Wpis rejestru `deferred-work.md` DW-192 z tej budowy; dopisany do frontmattera przy zamknięciu epiki (retro A4, R2-P1, DW-218), Sofia 2026-11-11 (auto).
    location: >-
      src/MediaStation.Core/Orchestrator/Orchestrator.Home.cs (`OnBackPress`, `PendingBack`, termin `BackPolicy.PageAnswerTimeout`); src/MediaStation.App/Orchestrator/OrchestratorLoop.cs (`backTimeout`)
    severity: medium
---

<intent-contract>

## Intent

**Problem:** Po adopcji kiosku na dokumencie spoza aplikacji host robi jedną `Page.navigate` na `startUrl` i czeka na `hello` do `cdpReconnectTimeout` (AD-10, 12.3). W tym oknie kafelek jest `Background` (albo `Foreground` po OK), a nie `Failed`, więc zamknięcie/restart z menu daje `warn pagePrepareCloseDropped` i `warn closeResolved {dropped}`, a klawisz `warn pageActionDropped {noRuntime}` (retro F2.3), choć ścieżka jest oczekiwana; łamie to R4 w S29–S31.

**Approach:** Orchestrator wie, że aplikacja `web` jest adoptowana i od adopcji nie przyszło `PageSessionReady` (flaga `AdoptionPending` w `AppState`); niesie to w komendach `SendPagePrepareClose` i `SendPageAction` polem `adoptionPending`, jak `appFailed` z 12.7. Host przy tej fladze loguje wynik „brak strony” (`noSession`, `noChannel`, `noRuntime`, `sendFailed`) na `info` z powodem `adoptionPending` (także w Evencie `PagePrepareCloseDropped`), a pętla loguje `closeResolved {dropped, reason: adoptionPending}` na `info`.

## Boundaries & Constraints

**Always:** nazwy wpisów i ich pola bez zmian (`appId`, `cmdId`, `key`, `outcome`, `reason`); zmienia się tylko poziom i wartość `reason` (`adoptionPending`). Host bierze decyzję wyłącznie z komendy, nigdy ze stanu kafelka ani z `Session.ForeignManifest` (AD-10, AD-14). Flaga: ustawiana w `OnAdopt` tylko dla `web`; zerowana w `OnPageSessionReady` (każdy stan), w `OnStop` (po odczycie, przed `Stopping`) i w `EnterFailed`. `appFailed` ma pierwszeństwo: z `Failed` komenda ma `adoptionPending: false`, a poziomy i powody są jak po 12.7. Inne wyniki (`version`, `error`, `exception`, `unexpected`, `unhandled`, `invalid`, `duplicate`) przy fladze zostają `warn` z dzisiejszym powodem. Oba nowe/istniejące pola bool w obu komendach są wymagane w schemacie (`[property: JsonRequired]`) i BEZ domyślnej wartości w C# (domyka F2.19): każdy nadawca podaje je jawnie, `SmokeFlow` `false`. Schemat (AD-16) eksportuje `adoptionPending`; kod, komentarze, log i nazwy testów po angielsku.

**Never:** zmiana reguły AD-10 (jedna `Page.navigate`, brak `hello` → `CdpLost` → `Failed`), wpisów `adoptionProbed`, `pageNavigated`, `pageNavigateFailed`, `cdpLost`; zmiana `pageBackDropped`, `pagePauseDropped`, `pauseResolved`; `info` dla `closeResolved {timeout}` (zawsze `warn`) i dla `dropped {cdpLost}` z czekania przy fladze (awaria `hello` ma swój `warn cdpLost`); sygnał poza oknem adopcji (zwykły start przed `hello`, reconnect zdrowej aplikacji — bez zmian); edycja AD-14/AD-7 w architekturze (zmiana reguły → wpis rejestru dla Winstona); prawdziwe konto Netflix; operacje zasilania i ekranu.

## I/O & Edge-Case Matrix

| Scenario | Input / State | Expected Output / Behavior | Error Handling |
|----------|--------------|---------------------------|----------------|
| Zamknięcie w oknie | adopcja obcego dokumentu, po `Page.navigate`, przed `hello`, `Background`; „Zamknij” | `info pagePrepareCloseDropped {reason: adoptionPending}`, Event z `adoptionPending`, `info closeResolved {dropped, adoptionPending}`, stop → `NotRunning` | — |
| Restart w oknie | jak wyżej, „Uruchom ponownie” | te same wpisy na `info`, `stopping>starting>foreground` | — |
| Klawisz w oknie | jak wyżej, OK na kafelku (`Foreground`), strzałka; strona bez runtime | `info pageActionDropped {key, reason: adoptionPending}` | — |
| Okno, inny wynik | flaga, wynik `version`/`error`/`exception` | `warn` z dzisiejszym `reason` | — |
| Po `hello` | `PageSessionReady` po adopcji, potem brak runtime/kanału | `warn` jak dziś (flaga zdjęta) | — |
| Zdrowa aplikacja | start bez adopcji albo adopcja po `PageSessionReady`; drop/brak runtime | `warn` jak dziś; `closeResolved {timeout}` zawsze `warn` | — |
| Po `Failed` | okno minęło bez `hello`, `Failed`, restart/zamknięcie | jak 12.7: `appFailed: true`, `adoptionPending: false`, `info … {noChannel}` | — |
| Smoke | `SmokeFlow` wysyła prepareClose i OK | `false`/`false`, poziomy jak dziś | — |

</intent-contract>

## Code Map

- `src/MediaStation.Core/Contracts/AppCommands.cs:38,62` -- `SendPageAction(long CmdId, string AppId, PageActionKey Key, [property: JsonRequired] bool AdoptionPending)`; `SendPagePrepareClose(long CmdId, string AppId, [property: JsonRequired] bool AppFailed, [property: JsonRequired] bool AdoptionPending)` bez domyślnych; poprawić `<summary>` (zdanie o domyślnej wartości dla `SmokeFlow` usunąć). Stała powodu `adoptionPending` w Core (np. `public static class PageDropReasons { public const string AdoptionPending = "adoptionPending"; }` w `Contracts`), używana przez host i pętlę.
- `src/MediaStation.Core/Orchestrator/Orchestrator.cs:305-360` -- `AppState`: `public bool AdoptionPending { get; set; }` z `<summary>`.
- `Orchestrator.Attach.cs:113` (`OnAdopt`) -- `app.AdoptionPending = app.Type == AppType.Web`.
- `Orchestrator.Leave.cs:146` (`OnPageSessionReady`) -- zerować flagę znanej aplikacji przed sprawdzeniem stanu.
- `Orchestrator.Stop.cs:51-58` -- `var adoptionPending = !appFailed && app.AdoptionPending; app.AdoptionPending = false;` przed `Stopping`; `BeginClose(app, stop, appFailed, adoptionPending)`.
- `Orchestrator.Close.cs:23-28` -- komenda z oboma polami; `PendingClose`/`CloseResolved` bez nowego pola (poziom pętli z `reason`).
- `Orchestrator.Failures.cs:109` (`EnterFailed`) -- `app.AdoptionPending = false`.
- `Orchestrator.Home.cs:33` -- `new SendPageAction(NextCmdId(), app.AppId, key, app.AdoptionPending)`.
- `src/MediaStation.Core/Smoke/SmokeFlow.cs:652,719` -- jawne `false`.
- `src/MediaStation.App/Hosts/Browser/BrowserHost.Transport.cs:163-183,246-280,313-318` -- `DeliverActionAsync`/`DropAction` i `DeliverPrepareCloseAsync`: przy `AppFailed` jak dziś; inaczej przy `AdoptionPending` i wyniku z {`noSession`,`noChannel`,`noRuntime`,`sendFailed`} → `Info`, `reason = adoptionPending` (w logu i w Evencie); reszta `Warn` z wynikiem. Poprawić `<summary>` `SendAction`/`SendPrepareClose`. `BrowserHost.cs:71-73` opis.
- `src/MediaStation.App/Orchestrator/OrchestratorLoop.cs:202-229` -- `LogCloseResolved`: `Dropped` na `Info`, gdy `AppFailed` albo `Reason == adoptionPending`; `<summary>`.
- `MissingHostPort.cs`, `DevHarnessHostPort.cs`, `SmokeRunner.cs:104`, `CommandRouter.cs:96` -- tylko kompilacja (bez zmian logiki).
- Testy: `tests/MediaStation.Core.Tests/BrowserHostTests.ForeignDocument.cs` (`AdoptForeign`, `J4Pump` z `RealPrepareClose`, `WaitPrepareCloseDropped`, `FeedUntil`, l. 197-272 wzór; `HoldMethod`/`ReleaseHeld` trzymają `Page.navigate` w oknie), `BrowserHostTests.Support.cs` (`J4Pump`, `FakeTransport`: znaleźć sterowanie wynikiem `Runtime.evaluate` → `null` dla `noRuntime`), `BrowserHostTests.Transport.cs:680-745` (`DropReason`, `SendPrepareCloseCommand`), `OrchestratorCloseTests.cs` (`PrepareOf`), `OrchestratorLoopTests.cs:708-800` (poziom `closeResolved`), `OrchestratorActionTests.cs`/`OrchestratorHomeTests.cs` (klawisz do strony), `CoreMessageContractTests.cs:615,693,1045` (pola wymagane), plus każde miejsce konstrukcji z grepu `new SendPagePrepareClose(`/`new SendPageAction(` (CommandRouter, MissingHostPort, DevHarnessHostPort, OrchestratorFailure/Stop/Timer, SmokeFlowTests).
- `web/contracts/generated/` -- regenerowane przez `npm run contracts` (nie w repo); sprawdzić grepem, czy `web/` konstruuje te typy.
- `tools/` -- grep `pageActionDropped|pagePrepareCloseDropped|closeResolved`: kontrola, która wymaga konkretnego `reason` w scenariuszu okna adopcji, dostaje zgodną zmianę; inaczej bez zmian.
- `_bmad-output/initiative-mediastation-mvp/deferred-work.md` -- DW-188 (owner: architecture, Winston przy zamknięciu epiki): AD-14 „Ślad” i AD-7 (host `action`, `prepareClose`) nazywają `adoptionPending`, nowy wyjątek poziomu i pole komendy.

## Tasks & Acceptance

**Execution:**
- [x] Testy reprodukcji NAJPIERW, na niezmienionym `src/`, tak żeby kompilowały się bez nowych pól: (a) host+Orchestrator przez `J4Pump` (`RealPrepareClose = true`): adopcja `edge://newtab/`, `Page.navigate` trzymane, `CloseApp` i osobno `RestartApp` → `pagePrepareCloseDropped` `Info` z `reason: adoptionPending`, stop jak dziś; (b) to samo, `LaunchApp` → `Foreground`, Action OK/strzałka przez Orchestrator do hosta, evaluate `null` → `pageActionDropped` `Info` `adoptionPending`; (c) `OrchestratorLoopTests`: `CloseResolved(..., Dropped, "adoptionPending")` → `Info`. Uruchomić filtrem, zapisać nazwy i czerwony wynik w Evidence -- kryterium 5.
- [x] `AppCommands.cs`, stała powodu, `Orchestrator*.cs`, `SmokeFlow.cs` -- flaga i pola komend -- kryterium 1–4.
- [x] `BrowserHost.Transport.cs`, `OrchestratorLoop.cs` -- poziom i powód -- kryterium 1–3.
- [x] Testy jednostkowe macierzy: Orchestrator (adopcja `web` → komendy z `AdoptionPending: true`; po `PageSessionReady` `false`; start bez adopcji `false`; z `Failed` `AppFailed: true, AdoptionPending: false`; adopcja nie-`web` bez pól), host (każdy z czterech wyników „brak strony” przy fladze → `Info`/`adoptionPending`, inne wyniki → `Warn`; bez flagi → `Warn` jak dziś; `AppFailed` jak 12.7), pętla (`timeout` z powodem/flagą zawsze `Warn`; `dropped {cdpLost}` bez `AppFailed` `Warn`), kontrakt (`cmdId,appId,key,adoptionPending`; `cmdId,appId,appFailed,adoptionPending`; brak pola → `JsonException`); istniejące testy porównujące komendy dostają jawne pola -- kryterium 3–5.
- [x] `deferred-work.md` -- DW-188 dla Winstona (AD-14/AD-7) -- decyzja Orchestratora z briefu.

**Acceptance Criteria:**
- Given adopcja dokumentu spoza aplikacji po `Page.navigate`, przed `hello` i przed `Failed`, when zamknięcie albo restart z menu kafelka, then `pagePrepareCloseDropped` i `closeResolved {dropped}` są `info` z `reason: adoptionPending`, a aplikacja zamyka się albo restartuje jak dziś.
- Given ten sam stan, when przychodzi klawisz, then `pageActionDropped` jest `info` z `reason: adoptionPending`.
- Given aplikacja z gotową sesją strony, która przestała odpowiadać, when zamknięcie nie dociera albo klawisz trafia bez runtime, then wpisy są `warn` jak dziś, a `closeResolved {timeout}` zawsze `warn`.
- Given okno minęło bez `hello` i kafelek jest `Failed`, when restart z menu, then zachowanie i poziomy jak po 12.7.
- Given zestaw testów, when biegnie, then testy reprodukcji padają na bazie i przechodzą po poprawce, `dotnet test` zielony, a `tools/check-browserhost-adopt.ps1` i `tools/check-browserhost-restart.ps1` kończą się kodem 0 na bieżącej maszynie.

## Implementation Notes

- Maszyna: `MEDIASTATION`, `F7BSI`, `EliteMini Series` → ran on UM760 (sprawdzone 2026-11-10 przed implementacją).
- Kontrakt: `SendPageAction(CmdId, AppId, Key, [JsonRequired] AdoptionPending)` i `SendPagePrepareClose(CmdId, AppId, [JsonRequired] AppFailed, [JsonRequired] AdoptionPending)` bez wartości domyślnych (F2.19); stała `PageDropReasons.AdoptionPending = "adoptionPending"` w `src/MediaStation.Core/Contracts/AppCommands.cs`, używana przez host i pętlę.
- Orchestrator: `AppState.AdoptionPending`; `OnAdopt` ustawia `app.Type == AppType.Web`; `OnPageSessionReady` zeruje dla znanej aplikacji przed sprawdzeniem stanu; `OnStop` liczy `!appFailed && app.AdoptionPending` i zeruje przed `Stopping`; `EnterFailed` zeruje. `PendingClose`/`CloseResolved` bez nowego pola.
- Host (`BrowserHost.Transport.cs`): zbiór `PageNotReachedResults` (`noSession`, `noChannel`, `noRuntime`, `sendFailed`) i `ExpectedWhileAdoptionPending`; `prepareClose`: `AppFailed` jak 12.7, inaczej przy fladze i wyniku „brak strony” `info` z `reason: adoptionPending` w wpisie i w Evencie, reszta `warn` z wynikiem; `DropAction` analogicznie.
- Pętla (`OrchestratorLoop.LogCloseResolved`): `dropped` na `info`, gdy `AppFailed` albo `Reason == PageDropReasons.AdoptionPending`; `timeout` zawsze `warn`.
- `SmokeFlow`: jawne `false`/`false`. `MissingHostPort`, `DevHarnessHostPort`, `SmokeRunner`, `CommandRouter` bez zmian (kompilują się).
- `J4Pump` (testy): wysyła też `SendPageAction` do prawdziwego hosta (`Actions`) i zbiera `CloseResolved` kroków (`Closes`).
- `web/`: żaden plik spoza `contracts/generated/` nie konstruuje tych typów; `tools/`: żadna kontrola nie sprawdza okna adopcji z konkretnym `reason` (`check-browserhost-restart.ps1` sprawdza tylko zamknięcia z `Failed`), więc bez zmian w `tools/`.
- Decyzja (2026-11-10 (auto)): przy `AppFailed` i `AdoptionPending` jednocześnie (Orchestrator tak nie wysyła) host stosuje regułę 12.7 (`AppFailed` wygrywa); pokrywa to test hosta.
- DW-188 dopisany (owner: architecture, Winston przy zamknięciu epiki).

## Plan Change Log

- 2026-11-11 (auto), decyzja Build leada (`description` wpisu 12, `723c405`), wykonana w niezależnym przeglądzie: zakres obejmuje DW-189. `SendPagePause` i `SendPageBack` dostają wymagane `adoptionPending` (z `AppState.AdoptionPending`, bez wartości domyślnej), host (`DeliverPauseAsync`, `DeliverBackAsync`) i pętla (`pauseResolved`) logują wyniki „brak strony” przy fladze na `info` z `reason: adoptionPending`; zdrowa aplikacja, `notPaused`, `timeout` i `backTimeout` zostają `warn`. Granica „Never” (bez zmiany `pageBackDropped`, `pagePauseDropped`, `pauseResolved`) przestaje obowiązywać dla tych trzech wpisów w oknie adopcji. DW-189 zamknięty, DW-188 dostał `Update`; `architecture-mediastation.md` bez zmian (Winston, DW-188).

## Review Triage Log

### 2026-11-10 — Review pass
- verdicts: 20 findings — high 0, medium 1, low 12, false 7, maybe-false 0
- findings:
  - `[medium]` `[defer]` blind-hunter: Home i Back w oknie dalej dają `warn pagePauseDropped`/`pauseResolved`/`pageBackDropped` — prawdziwe, ale sprzed zmiany i poza wpisami, które ticket nazywa; `deferred` i DW-189 (Sofia, S29–S31).
  - `[false]` `[reject]` blind-hunter: flaga przy każdej adopcji `web` łamie granicę „zwykła adopcja grającego `/watch` bez zmian” — granica dotyczy zachowania (pauza po adopcji, R2), które się nie zmienia (testy pauzy zielone); zmienia się tylko poziom dropu przed `PageSessionReady`, a prawdziwa awaria w tym oknie ma własny `warn` (`cdpUnavailable`, `cdpLost`); decyzja w Design Notes.
  - `[false]` `[reject]` blind-hunter: pętla bierze poziom z `reason`, test pętli to „niemożliwa kombinacja” — `adoptionPending` powstaje tylko w hoście i tylko przy fladze komendy (`ExpectedWhileAdoptionPending`), więc w działającej aplikacji nie ma złego wyniku; wiersz testu sprawdza czystą funkcję `LogCloseResolved`, a całą drogę pokrywa test `J4Pump` (`pump.Closes`).
  - `[false]` `[reject]` blind-hunter: `noSession` w zbiorze może ukryć awarię — host zdejmuje sesję tylko przy Stopie i wyjściu procesu (`BrowserHost.Stop.cs:37,68`, `Launch.cs:243`); wyjście ma `processExited` i `failed`, a zamknięcie zaraz po nim jest `info` już po 12.7 (DW-175), więc wyścig nie odbiera żadnego `warn`, którego reguła 12.7 by nie odebrała.
  - `[low]` `[reject]` blind-hunter: dowód czerwieni nie pasuje do testu w commicie (`a.AdoptionPending`), `6b291b9` a `985c2cc` — sprawdzone niezależnie: w osobnym worktree na `985c2cc` z nowymi testami bez tej jednej asercji 4 testy padają (`Expected: Info, Actual: Warn`); `git diff 6b291b9 985c2cc -- src tests tools web` jest pusty; poprawka byłaby edycją planu (zapis w Evidence po przeglądzie).
  - `[low]` `[patch]` blind-hunter: test zamknięcia/restartu sprawdza brak `warn` przed `AssertQuiet` — asercja powtórzona po `await pump.AssertQuiet()`.
  - `[low]` `[patch]` blind-hunter: brak testu adopcja → OK → Home → Zamknij przed `PageSessionReady` — nowy `Launch_and_home_after_adoption_before_the_session_is_ready_keep_adoption_pending_for_the_close`.
  - `[low]` `[patch]` blind-hunter: teoria `prepareClose` bez wierszy bez flagi dla `noSession`/`noChannel`/`sendFailed` i bez `appFailed` z wynikiem „brak strony” — dodane wiersze (`warn` z własnym powodem; `noChannel` z `appFailed: true` → `info` z własnym powodem).
  - `[low]` `[reject]` blind-hunter: utrata diagnostyki (`noRuntime` vs `sendFailed`) bez wpisu rejestru — świadoma decyzja `(auto)` w Design Notes, wymieniona w handoffie do ewentualnego odwrócenia; dodatkowy wpis `debug` to nowa powierzchnia logu.
  - `[false]` `[reject]` blind-hunter: `deferred: []` i `context: []` mimo DW-188 — `deferred` to odłożone uwagi przeglądu, nie zapis decyzji budowy (DW-188 to decyzja Orchestratora); `context` jest opcjonalne, a plan nie wymagał architektury do implementacji.
  - `[low]` `[patch]` blind-hunter: DW-188 nie mówi o zasięgu flagi i rozpoznaniu po `reason` — dopisane zdanie (każda adopcja `web` do `PageSessionReady`, także pytanie adopcji i reload DW-56; pętla po `reason == adoptionPending`).
  - `[low]` `[reject]` blind-hunter: zduplikowane literały wyników, `PageDropReasons` w `AppCommands.cs` — styl całego hosta (wyniki to literały w `DeliverAsync`/`ReadDeliverResult`); nowy wynik „brak strony” dodany później zostałby `warn`, czyli bezpiecznym domyślnym poziomem; refaktor poza zakresem.
  - `[low]` `[reject]` blind-hunter: `h.Posted[1]` zależy od kolejności faktów — ten sam wzorzec co test 12.7 w tym pliku (l. 267); zmiana kolejności dałaby głośną porażkę, nie fałszywą zieleń.
  - `[low]` `[reject]` edge-case-hunter: adopcja kończy się wyjątkiem (`browserCommandFailed`, `cdpReconnectFailed`) bez `PageSessionReady` i `CdpLost`, flaga zostaje — ścieżka tylko przy błędzie programu, który sam ma wpis `error`; sesja i tak nie dostaje wtedy `pause`; poprawka wymaga nowego terminu w Orchestratorze.
  - `[low]` `[reject]` edge-case-hunter: przez to samo „gotowa sesja, która przestała odpowiadać” po adopcji może dać `info` (kryterium 3) — ta sama przyczyna i ten sam powód odrzucenia co wyżej; „gotowa sesja” w kryterium 3 to sesja po `PageSessionReady`, którą test klawiszy (`…_and_after_hello_as_warn`) pokazuje jako `warn`.
  - `[false]` `[reject]` intent-alignment: zasięg R-A zamiast R-B (zwykła adopcja przed `hello` też `info`) — jak drugi wiersz blind-hunter: Orchestrator nie zna wyniku pytania adopcji, a host nie może brać poziomu z sesji (Notes Sofii); zachowanie zwykłej adopcji bez zmian.
  - `[low]` `[reject]` intent-alignment: `reason` zastąpiony (R-C), nie zachowany (R-D) — Boundaries ticketu „zmienia się tylko poziom i powód” i Expected „z powodem mówiącym, że adopcja czeka na stronę” wybierają R-C; decyzja `(auto)` w Design Notes i handoffie.
  - `[low]` `[reject]` intent-alignment: kryterium 1 dowiedzione w dwóch kawałkach (host+Orchestrator, potem pętla), żywe kontrole nie trafiają w okno — poziom `closeResolved` to czysta funkcja `CloseResolved` testowana wprost, a rekord z drogi okna sprawdza `J4Pump`; okno na lokalnym `startUrl` trwa ms, S29–S31 na profilu `netflix` należy do odbioru (Design Notes).
  - `[false]` `[reject]` intent-alignment: baza `985c2cc` zamiast `6b291b9` — `git diff 6b291b9 985c2cc -- src tests tools web` pusty (tylko commity docs).
  - `[false]` `[reject]` intent-alignment: odcinek między `hello` w hoście a `PageSessionReady` w Orchestratorze z flagą `true` — po `hello` strona ma PageRuntime, więc dostarczenie daje `handled`, a nie drop; flaga niczego wtedy nie zmienia.

## Design Notes

- Decyzja (2026-11-10 (auto)): sygnał to „adopcja bez `PageSessionReady`”, nie „dokument obcy”. Orchestrator nie zna wyniku pytania adopcji (AD-10), a host nie może brać poziomu z sesji (decyzja Sofii, AD-14). Okno zwykłej adopcji (CDP i pytanie, reload po `noRuntime`, DW-56) to ta sama sytuacja: strona jeszcze nie odpowiedziała po adopcji, więc też `info`.
- Decyzja (2026-11-10 (auto)): `reason` przy fladze to `adoptionPending` (ticket: „z powodem mówiącym, że adopcja czeka na stronę”, Boundaries: „zmienia się tylko poziom i powód”), tylko dla wyników „brak strony”; wynik od żywej strony (`version`, `error`…) zostaje `warn` z własnym powodem, bo flaga go nie tłumaczy. Koszt: w oknie log nie mówi, czy to był `noRuntime`, czy `sendFailed`.
- Decyzja (2026-11-10 (auto)): pętla rozpoznaje przypadek po `reason`, nie po nowym polu `CloseResolved`: wartość powstaje tylko przy fladze komendy, a `dropped {cdpLost}` z czekania przy fladze zostaje `warn`.
- Decyzja (2026-11-10 (auto)): bez domyślnych wartości pól bool obu komend (F2.19): nowa ścieżka nie wróci po cichu do `warn`.
- Okno na żywo trwa ms przy lokalnym `startUrl` kontroli, więc żywe kontrole są tu bramką regresji; ścieżkę okna dowodzą testy hosta z prawdziwym Orchestratorem. Okno na profilu `netflix` należy do odbioru (S29–S31).

## Verification

**Commands:**
- `dotnet test` -- expected: wszystko zielone; testy reprodukcji czerwone na bazie (Evidence).
- `cd web; npm ci; npm run contracts; npm run typecheck; npm test` -- expected: exit 0; `send-page-action.ts` i `send-page-prepare-close.ts` mają `adoptionPending: boolean`.
- Przy zmianie `tools/*.ps1`: `check-checks-module.ps1` i `check-run-entries.ps1` w `powershell` 5.1 i `pwsh` -- expected: exit 0.
- Przed przebiegami: MediaStation nie działa, porty 9224 i 9237 bez nasłuchu (osierocony kiosk zapisać), brak `foreground.lock`. `dotnet publish src/MediaStation.App -c Release -r win-x64 --self-contained`, potem `powershell -NoProfile -ExecutionPolicy Bypass -File tools/check-browserhost-adopt.ps1` i `... tools/check-browserhost-restart.ps1`, każdy raz -- expected: exit 0, ścieżki dowodów w Evidence.

**Evidence (2026-11-10, ran on UM760):**
- Testy reprodukcji na niezmienionym `src/` (filtr `ForeignDocument_close_or_restart_while_waiting_for_hello|ForeignDocument_key_while_waiting_for_hello|Close_resolved_is_logged_before_the_stop_with_its_level`): 4 czerwone, wszystkie `Expected: Info, Actual: Warn` -- `BrowserHostTests.ForeignDocument_close_or_restart_while_waiting_for_hello_logs_the_dropped_prepare_close_as_info(restart: False)` i `(restart: True)`, `BrowserHostTests.ForeignDocument_key_while_waiting_for_hello_logs_the_dropped_action_as_info_and_after_hello_as_warn`, `OrchestratorLoopTests.Close_resolved_is_logged_before_the_stop_with_its_level(how: "dropped", level: "Info", reason: "adoptionPending", fromFailed: False)`. Po poprawce zielone.
- `dotnet test MediaStation.slnx`: 2960 testów, 0 niepowodzeń. Nowe i dotknięte testy (98) puszczone jeszcze 3 razy z rzędu: 0 niepowodzeń.
- Nowe testy macierzy: `OrchestratorAdoptionPendingTests` (adopcja `web` → `AdoptionPending: true` w zamknięciu, restarcie i klawiszach; `PageSessionReady` w `Background` i w `Foreground` zdejmuje flagę; start bez adopcji `false`; `Failed` po adopcji (`cdpLost`, `processExited`) → `AppFailed: true, AdoptionPending: false`; stop zdejmuje flagę dla następnej instancji; adopcja `plex` i Moonlighta bez komend strony), `BrowserHostTests.Action_drop_with_adoption_pending_is_info_only_when_the_page_was_not_reached` i `Prepare_close_drop_with_adoption_pending_is_info_only_when_the_page_was_not_reached` (cztery wyniki „brak strony” → `info`/`adoptionPending`, `version`/`error`/`exception`/`unexpected`/`unhandled`/`invalid`/`duplicate` → `warn` z własnym powodem, bez flagi `warn`, `AppFailed` jak 12.7), wiersze `adoptionPending`/`noRuntime` w `Close_resolved_is_logged_before_the_stop_with_its_level`, kontrakt (`cmdId,appId,key,adoptionPending`; `cmdId,appId,appFailed,adoptionPending`; brak pola → `JsonException`).
- `web/`: `npm ci`, `npm run contracts`, `npm run typecheck` (exit 0), `npm test` (exit 0); `send-page-action.ts` i `send-page-prepare-close.ts` mają `adoptionPending: boolean`.
- Przed przebiegami: MediaStation nie działał, porty 9224 i 9237 bez nasłuchu (bez osieroconego kiosku), brak `foreground.lock`. `dotnet publish src/MediaStation.App -c Release -r win-x64 --self-contained`: exit 0.
- `tools/check-browserhost-adopt.ps1`: exit 0, PASS, `%LOCALAPPDATA%\MediaStation\logs\browserhost-adopt-evidence-20261110-193120` (faza 7: `adoptionProbed {foreign, navigate}`, `pageNavigated`, `pageHello` w kilka ms -- okno na żywo trwa ms, jak przewidują Design Notes).
- `tools/check-browserhost-restart.ps1`: exit 0, PASS, `%LOCALAPPDATA%\MediaStation\logs\browserhost-restart-evidence-20261110-193209` (P2/P3/P5 `info {version}`, P7 `info {noSession}` jak po 12.7).
- `tools/*.ps1` bez zmian, więc `check-checks-module.ps1` i `check-run-entries.ps1` nie dotyczą.

**Manual checks (if no CLI):**
- Maszyna: `MEDIASTATION`, `F7BSI`, `EliteMini Series` → ran on UM760 (sprawdzone 2026-11-10 przed planem).

**Evidence after review (2026-11-10, ran on UM760: `MEDIASTATION`, `F7BSI`, `EliteMini Series`):**
- Niezależne sprawdzenie czerwieni (sesja budowy, nie subagent): osobny worktree na `985c2cc`, skopiowane nowe `BrowserHostTests.ForeignDocument.cs`, `BrowserHostTests.Support.cs`, `OrchestratorLoopTests.cs` bez jedynej asercji na nowym polu (`Assert.All(pump.Actions, a => Assert.True(a.AdoptionPending))`): 4 porażki `Expected: Info, Actual: Warn` (zamknięcie, restart, klawisze, wiersz pętli). `git diff 6b291b9 985c2cc -- src tests tools web` pusty, więc to ten sam kod co `6b291b9` z kryterium 5.
- `dotnet test MediaStation.slnx` przed poprawkami z przeglądu: 2960/2960; po poprawkach: 2965/2965, 0 niepowodzeń.
- Poprawki z przeglądu zmieniły tylko testy i `deferred-work.md` (DW-188, nowy DW-189), więc `web/` i żywe kontrole adopcji i restartu (PASS, exit 0, dowody `browserhost-adopt-evidence-20261110-193120`, `browserhost-restart-evidence-20261110-193209`) nie były powtarzane (brief: każda raz).

## Auto Run Result

- **Status:** built (ran on UM760: `MEDIASTATION`, `F7BSI`, `EliteMini Series`).
- **Zmiana:** Orchestrator trzyma `AppState.AdoptionPending` (adopcja `web` bez `PageSessionReady`; ustawiane w `OnAdopt`, zdejmowane w `OnPageSessionReady`, `OnStop`, `EnterFailed`) i niesie je polem `adoptionPending` w `SendPageAction` i `SendPagePrepareClose` (`appFailed` ma pierwszeństwo). Host przy fladze loguje wyniki „brak strony” (`noSession`, `noChannel`, `noRuntime`, `sendFailed`) jako `info` z `reason: adoptionPending` (`pageActionDropped`, `pagePrepareCloseDropped` i Event), inne wyniki `warn` jak dziś; pętla loguje `closeResolved {dropped, adoptionPending}` na `info`, `timeout` i `dropped {cdpLost}` zostają `warn`. Oba pola bool obu komend wymagane i bez domyślnych w C# (F2.19 domknięte).
- **Pliki:**
  - `src/MediaStation.Core/Contracts/AppCommands.cs` — pola `AdoptionPending` (i `AppFailed` bez domyślnej), stała `PageDropReasons.AdoptionPending`.
  - `src/MediaStation.Core/Orchestrator/Orchestrator.cs`, `.Attach.cs`, `.Leave.cs`, `.Stop.cs`, `.Close.cs`, `.Failures.cs`, `.Home.cs` — flaga i jej przekazanie do komend.
  - `src/MediaStation.Core/Smoke/SmokeFlow.cs` — jawne `false`.
  - `src/MediaStation.App/Hosts/Browser/BrowserHost.Transport.cs`, `BrowserHost.cs` — poziom i powód dropu z komendy.
  - `src/MediaStation.App/Orchestrator/OrchestratorLoop.cs` — poziom `closeResolved`.
  - `tests/MediaStation.Core.Tests/` — nowy `OrchestratorAdoptionPendingTests.cs`; testy okna w `BrowserHostTests.ForeignDocument.cs` (`J4Pump` z klawiszami i `CloseResolved` w `.Support.cs`); teorie hosta w `.Transport.cs`; wiersze pętli; kontrakt; jawne pola w istniejących konstrukcjach.
  - `_bmad-output/initiative-mediastation-mvp/deferred-work.md` — DW-188 (Winston: AD-14/AD-7), DW-189 (Home i Back w oknie).
- **Review (thorough, 4 soczewki, 20 uwag):** patch 4 (low: asercja po `AssertQuiet`, test adopcja → OK → Home → Zamknij, wiersze teorii `prepareClose`, opis DW-188); defer 1 (medium: Home/Back w oknie, stan sprzed zmiany, DW-189); odrzucone 15 z powodami w Review Triage Log (7 false, 8 low).
- **Follow-up review:** `false` — patched: high 0, medium 0, low 4. (Build lead i tak puszcza niezależny przegląd w osobnej sesji.)
- **Weryfikacja:** testy reprodukcji czerwone na `985c2cc` (= `6b291b9` w kodzie), `dotnet test` 2965/2965, `web` (`npm ci`, `contracts`, `typecheck`, `test`) exit 0, `check-browserhost-adopt.ps1` i `check-browserhost-restart.ps1` PASS, exit 0; `tools/*.ps1` bez zmian (samotesty modułu nie dotyczą).
- **Ryzyka resztkowe:** okno na żywo trwa ms przy lokalnym `startUrl`, więc ścieżkę okna dowodzą tylko testy (S29–S31 na profilu `netflix` w odbiorze); Home i Back w oknie dalej `warn` (DW-189); w oknie log nie mówi, który wynik „brak strony” wystąpił (decyzja `(auto)`); zasięg flagi obejmuje każdą adopcję `web` do `PageSessionReady` (decyzja `(auto)`); flaga zostaje po błędzie programu w pytaniu adopcji (wpis `error`, odrzucone).

## Independent review

Sesja „Review 12.12” (sessionId nieznany), 2026-11-11, ran on UM760: `MEDIASTATION`, `F7BSI`, `EliteMini Series` (sprawdzone przed przeglądem). Delegował Build lead epic-netflix-stabilization; przegląd obowiązkowy dla risk high (lekcja A6). `bmad-review`, pełny przegląd diffu `985c2cc..70dd1f2` (klasa: diff, kod), soczewki adversarial, edge-case-hunter (z planem i commitem jako `claims`), verification-gap; każda w osobnym subagencie, bez wglądu w sekcje przeglądu planu. Uwagi: adversarial 12, edge-case-hunter 7, verification-gap 0.

### Triage

- `[patch]` edge-case-hunter 5, adversarial 8: Home i Back w oknie dalej `warn` (DW-189), a test „ścieżki użytkownika” udaje odpowiedź `pause` — zakres Build leada: `adoptionPending` w `SendPagePause` i `SendPageBack`, host i `pauseResolved` na `info`; nowy test J4Pump `ForeignDocument_back_and_home_while_waiting_for_hello_…` z prawdziwym hostem (`J4Pump.RealPauseAndBack`).
- `[patch]` adversarial 7: komentarz w `OnPageSessionReady` („The page answered”) mylący — host zgłasza gotową sesję także po odpowiedzi na pytanie adopcji i po reconnekcie do tego samego dokumentu; komentarz poprawiony, zapis dla AD-14 w `Update` DW-188. Zachowanie bez zmian: wcześniejsze zdjęcie flagi daje `warn`, czyli bezpieczny kierunek.
- `[patch]` adversarial 11: `CloseResolved.AppFailed` z wartością domyślną (F2.19 tylko w połowie) — domyślna usunięta, `staleAnswer` podaje `AppFailed: false` jawnie.
- `[patch]` adversarial 12: test „brak pola → `JsonException`” przechodzi też bez `[JsonRequired]` (wymagalność daje brak wartości domyślnej i `RespectRequiredConstructorParameters`) — nowy test refleksji `Page_command_flags_have_no_default_value` (pięć pól bool czterech komend strony bez wartości domyślnej); atrybut zostaje dla schematu.
- `[patch]` adversarial 10 (część): brak testu całej drogi dla reloadu DW-56 — nowy J4Pump `AppDocument_close_while_the_dw56_reload_waits_for_hello_…`. Reszta (reconnect, Renew w oknie): `[reject]`, bo poziom zależy tylko od flagi komendy i wyniku, a każdy wynik (`noChannel` przy reconnekcie) pokrywają teorie hosta; Orchestrator nie rozróżnia wyzwalacza.
- `[defer]` edge-case-hunter 1, adversarial 2: flaga bez limitu czasu po błędzie programu w adopcji → DW-190 (low). Budowa to odrzuciła; przegląd odkłada, bo skutek trwa całą instancję.
- `[defer]` adversarial 3: OK na kafelku w trakcie `ProbeExisting` → start przejmuje adoptowaną sesję bez `OnAdopt`, flaga `false` (tylko brak obniżenia, bez fałszywego `info`) → DW-191 (low); poprawka wymaga nowego sygnału hosta.
- `[defer]` (obserwacja przeglądu przy DW-189): Back w oknie daje po 500 ms `warn backTimeout`, bo niedostarczone `back` nie ma Eventu → DW-192 (medium, S29–S31); brief zostawia `timeout` na `warn`.
- `[reject]` adversarial 1: zamknięcie przed terminem strony, która nigdy nie powie `hello`, nie zostawia `warn` — Intent ticketu nazywa zamknięcie w oknie oczekiwaną ścieżką; bez odczekania terminu (AD-10, `cdpLost`) nie da się odróżnić strony ładującej się od zawieszonej, a nowy wpis przy porzuceniu czekania to nowa powierzchnia logu poza zakresem.
- `[reject]` adversarial 4, edge-case-hunter 3 i 6: `reason: adoptionPending` zastępuje wynik dostarczenia — Boundaries ticketu („zmienia się tylko poziom i wartość `reason` (`adoptionPending`)”, „nazwy wpisów i ich pola bez zmian”) wybierają zastąpienie i zabraniają nowego pola; decyzja `(auto)` w Design Notes do ewentualnego odwrócenia przez Build leada.
- `[reject]` adversarial 5, edge-case-hunter 4: pętla bierze poziom z `reason`, nie z pola `CloseResolved` — wartość tworzy tylko `BrowserHost` i tylko z flagi tej komendy, a Orchestrator łączy Event z komendą po `cmdId` (`ResolveClose`, `ResolveWaiting`); `DevHarnessHostPort` i `MissingHostPort` jej nie wysyłają. Nowe pole w `CloseResolved` i `PauseResolved` dublowałoby tę samą decyzję.
- `[reject]` adversarial 6: późny `sendFailed` zawieszonej strony po `warn closeResolved {timeout}` dostaje w oknie `adoptionPending` — awaria ma swój `warn timeout`; późny wpis to `staleAnswer` na `info` i tak. Krok 10 `check-netflix-pause.ps1` dotyczy zwykłego startu (flaga `false`), więc liczenie się nie zmienia.
- `[reject]` adversarial 9: wyścig `OnStop` z zakolejkowanym `PageSessionReady` i jednoczesnym zerwaniem kanału — trzy zdarzenia w ms; host bierze poziom wyłącznie z komendy (decyzja Sofii, AD-14), a stan sesji w hoście jako warunek byłby odejściem od niej.
- `[reject]` edge-case-hunter 2 i 7: wyjście procesu w oknie, klawisz lub zamknięcie przed `ProcessExited` daje `noSession` na `info` — host zapisuje sesję adopcji przed wysłaniem `AppWindowAttached` (`BrowserHost.Probe.cs:124,137`), więc istnieje, zanim Orchestrator ustawi flagę, więc `noSession` z flagą to wyścig do obsługi `ProcessExited` (ms); awarię pokazują `processExited` i `appStateChanged` do `failed`, a nie przypadkowy wpis dropu (poza oknem awaria bez klawisza też go nie ma). Teza z triage budowy, że 12.7 już obejmował ten wyścig, była nieścisła (12.7 dotyczy tylko `prepareClose` z `appFailed`); powód odrzucenia jest inny, wynik ten sam.
- verification-gap: `[]`; punkty (a)–(e) sprawdzone, parzystość C# ↔ TS po `npm run contracts` potwierdzona.

### Weryfikacja (2026-11-11, ran on UM760)

- Czerwone na `985c2cc`: osobny worktree `git worktree add --detach … 985c2cc`, skopiowane nowe `BrowserHostTests.Support.cs`, `BrowserHostTests.ForeignDocument.cs`, `OrchestratorLoopTests.cs` bez jedynej asercji na nowym polu (`Assert.All(pump.Actions, a => Assert.True(a.AdoptionPending))`): 7 z 24 czerwonych, wszystkie `Expected: Info, Actual: Warn` — zamknięcie i restart w oknie (2), klawisze w oknie, Back i Home w oknie (nowy, DW-189), zamknięcie w oknie reloadu DW-56 (nowy), wiersze pętli `closeResolved {dropped, adoptionPending}` i `pauseResolved {dropped, adoptionPending}` (nowy). Worktree usunięty.
- Teorie hosta pauzy i Back (nie kompilują się na bazie, bo komendy nie mają pola): mutacja — obie nowe gałęzie `ExpectedWhileAdoptionPending` w `DeliverPauseAsync`/`DeliverBackAsync` zamienione na `false`: 9 czerwonych (cztery wiersze „brak strony” z flagą w każdej teorii i test J4Pump), reszta zielona; po przywróceniu (i odświeżeniu daty pliku, bo `Copy-Item` przywrócił starą i build przyrostowy zostawił zmutowany dll) 27/27 zielonych.
- `dotnet test MediaStation.slnx`: 3003/3003, 0 niepowodzeń.
- `web/` (lockfile bez zmian, `node_modules` z budowy): `npm run contracts` exit 0, `npm run typecheck` exit 0, `npm test` 1941/1941 (51 plików); `send-page-back.ts` i `send-page-pause.ts` mają `adoptionPending: boolean`. Poza `contracts/` nic w `web/` nie używa tych komend.
- `tools/*.ps1` i pliki kontroli D-pada bez zmian: merge_checks 3 i 4 nie dotyczą. `check-browserhost-reconnect.ps1` (jedno `pagePauseDropped {noChannel}`) dotyczy zwykłego startu, gdzie flaga jest `false`.
- Przed przebiegami: MediaStation nie działał, porty 9224 i 9237 bez nasłuchu, bez osieroconego kiosku Edge, brak `foreground.lock`. `dotnet publish src/MediaStation.App -c Release -r win-x64 --self-contained`: exit 0.
- `tools/check-browserhost-adopt.ps1`: exit 0, PASS, `%LOCALAPPDATA%\MediaStation\logs\browserhost-adopt-evidence-20261110-232726` (adopcja obcego dokumentu: `adoptionProbed {foreign, navigate}`, `pageNavigated`, `pageHello`, `pageSessionReady` w ms).
- `tools/check-browserhost-restart.ps1`: exit 0, PASS, `%LOCALAPPDATA%\MediaStation\logs\browserhost-restart-evidence-20261110-232816` (P7: `closeResolved` i `pagePrepareCloseDropped` `info {noSession}` jak po 12.7). Po przebiegach MediaStation nie działa, porty wolne. Konto Netflix nieużywane, bez operacji zasilania i ekranu.
