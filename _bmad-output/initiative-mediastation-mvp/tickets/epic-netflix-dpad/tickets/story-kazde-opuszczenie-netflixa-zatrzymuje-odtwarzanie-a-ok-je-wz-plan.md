---
title: 'Każde opuszczenie Netflixa zatrzymuje odtwarzanie, a OK je wznawia'
type: 'feature'
ticket: '17'
created: '2026-11-01'
status: done
baseline_revision: '49cf19d6e33df9f5dc4f13244eb9bd1d6b499d17'
route: 'full'
route_source: 'auto'
risk: 'high'
review: 'thorough'
review_source: 'pinned'
lenses_ran: ['blind-hunter','edge-case-hunter','verification-gap','intent-alignment']
review_loop_iteration: 0
followup_review_recommended: false
context: ['{project-root}/AGENTS.md']
warnings: ['oversized']
deferred:
  - summary: >-
      Odbiór epiki na UM760 ma sprawdzić na żywo ścieżki pauzy, których ten przebieg nie objął na Netfliksie, a plan odbioru sam ich nie znajdzie.
    evidence: |-
      DW-67, DW-69 i DW-74 mają `status: done`, a obowiązek stoi tylko w ich `resolution` i w Verification tego planu, a `fp-acceptance` czyta z ledgera wyłącznie otwarte wpisy.
      Żywy przebieg `tools/check-netflix-pause.ps1` obejmuje Home, zawieszoną stronę, cichy reload po syntetycznym wybudzeniu i Home w ładowaniu po `location.assign`.
      Do sprawdzenia: prawdziwe uśpienie z odcinkiem w `Foreground` i w `Background`; fizyczny Alt+Tab z grającego odcinka; adopcja grającej przeglądarki po zabiciu MediaStation; wyjście Back po terminie na zawieszonym `/watch`; zerwane gniazdo CDP na Netfliksie (`check-browserhost-cdp-reset.ps1` wymaga podniesienia uprawnień); Home w odliczaniu następnego odcinka; Home tuż po OK na karcie, także tuż przed zatwierdzeniem nowego dokumentu.
      Na TV i ze słuchu: czy dźwięk przebija się w chwili między startem wideo a trzymaniem (2 próbki co 0,5 s widziały grające wideo).
    location: >-
      tools/check-netflix-pause.ps1; web/page/runtime/pause.ts; _bmad-output/initiative-mediastation-mvp/tickets/epic-netflix-dpad/epic-netflix-dpad.md
    severity: low
---

<intent-contract>

## Intent

**Problem:** Opuszczenie aplikacji `web` tylko wycisza i minimalizuje okno, więc odcinek gra dalej w ukryciu, a strona nie ma handlera `pause` ani `resume`. Po wybudzeniu z podmienionym dokumentem cichy reload wznawia odcinek w `Background` (DW-67, DW-69), a `pause` w czasie ładowania `/watch` nie zatrzymuje wideo, które pojawi się później (DW-74).

**Approach:** Każde opuszczenie `web` wysyła `SendPagePause`, a `mute` i `minimize` czekają na pierwszy wynik albo `TimerElapsed` po `pauseConfirmMs`. Shell i routing idą od razu, więc strona nigdy nie opóźnia Home. Host zgłasza gotowość sesji Eventem `PageSessionReady`, a każda aplikacja w `Background` dostaje wtedy `pause`; tak działają adopcja, wybudzenie i reload po przerwie CDP. OK na zapauzowanym `/watch` robi `video.play()`.

## Boundaries & Constraints

**Always:** `Ran on UM760` z identyfikacją maszyny w Verification. Orchestrator nie czeka w handlerze i nie woła I/O (AD-14). Komunikaty strony to rekordy Core ze schematem i typami TS (AD-16), z polami zawsze obecnymi. Treść strony i błędy CDP nie trafiają do logu; tytuł też nie. Żywa kontrola czeka na `foreground.lock`, a `limit` w czasie pomiaru daje nie dotyczy z powodem. Na koncie Netflixa zapisz pozycję startową i ją przywróć, nie stój na przycisku końca odcinka dłużej niż ok. 4 s, a kontrola pracuje na kafelku 1 (`netflix-live-probes-account-safety`).

**Never:** Nowa metoda CDP, `Runtime.enable`, `SW_HIDE`. Orchestrator nie wysyła `resume`. Autowznowienie w produkcie. Pytanie stroną przy adopcji i reload na `null` (DW-72 zostaje otwarty). Zmiana reguły „`LaunchApp` tylko, gdy inna aplikacja nie jest aktywna” (AD-8). `pause` w `Starting`, przy kompensacji spóźnionego okna i przy `EnterFailed`: tam nie ma odtwarzania z tej decyzji albo CDP jest już stracone. Polityka `page-error` (wpis 18). Dotykanie `profiles\netflix`.

## I/O & Edge-Case Matrix

| Scenario | Input / State | Expected Output / Behavior | Error Handling |
|----------|--------------|---------------------------|----------------|
| Home z `web` | `Foreground`, Action `home` | Od razu `SendPagePause`, termin, `ShowShell`, routing `shell`, snapshot `Background`; po `pauseResult{paused:true}` `CancelTimer`, `mute`, `minimize` | Brak |
| Home bez `hwnd` | `web`, `Hwnd` nieznany | Po wyniku tylko `mute` (DW-42) | Brak |
| Aplikacja nie-`web` | Moonlight, native, każda ścieżka | Kolejność bez zmian, bez `pause` i terminu | Brak |
| Back wyjście | `handled:false` i termin Back | Ta sama sekwencja co Home; Shell dostaje Action `home` | Termin Back nie jest anulowany, gdy sam wywołał wyjście |
| Przełączenie z zewnątrz na shell | `web` w `Foreground`, ustalony shell | Od razu `pause`, termin, routing; bez `ShowShell`; po wyniku `mute`, `minimize` | Brak |
| Przełączenie z zewnątrz na app | `web` A w `Foreground`, ustalone B w `Background` | Od razu `pause` A, termin, `unmute` B, routing B; po wyniku `mute` A, `minimize` A | Brak |
| Start innej aplikacji | A po Home, wynik jeszcze nie przyszedł, `LaunchApp` B | Najpierw reszta opuszczenia A, potem `StartApp` B w tym samym kroku, bez drugiego `pause` | Bez wyniku A: to samo |
| `LaunchApp` przy `Foreground` | A w `Foreground`, `LaunchApp` B | `intentIgnored`, bez `pause`, bo A nie jest opuszczana (AD-8) | Wpis `intentIgnored` |
| `paused:false` | wynik strony | Kolejny krok | `pauseResolved {outcome: notPaused}`, Warn |
| Przerwa CDP | `noChannel`, `noSession`, `sendFailed`, `noRuntime` albo inny wynik poza `handled` | `PagePauseDropped`, kolejny krok od razu | `pagePauseDropped` i `pauseResolved {outcome: dropped}`, Warn |
| Zawieszona strona | brak wyniku przez `pauseConfirmMs` | `TimerElapsed`: kolejny krok | `pauseResolved {outcome: timeout}`, Warn |
| Spóźniony wynik | wynik po terminie albo dokończeniu | Bez komend | `pauseResolved {outcome: staleAnswer}` |
| Nowa decyzja w czekaniu | Home, `LaunchApp`, `CloseApp`, `RestartApp`, wybudzenie, `CdpLost`, `PageVersionRejected` | Najpierw reszta opuszczenia i `CancelTimer`, potem komendy decyzji | Brak |
| Wyjście procesu w czekaniu | `ProcessExited` | Reszta opuszczenia przepada, `CancelTimer`, `EnterFailed` | Brak |
| Ocena foreground w czekaniu | `ForegroundChanged` albo ustalenie | Ocena zablokowana jak przy komendzie okiennej; po końcu świeży `ReportForeground`. Okno aplikacji nie wraca jako „przełączenie” | Brak |
| Wybudzenie, `Foreground` | `SystemResumed` | Od razu termin, `ShowShell`, routing, `RenewSession`; `PageSessionReady` daje `pause`; wynik albo termin daje `mute`, `minimize` | Termin przed gotowością: `outcome: sessionPending`, Info; późny `PageSessionReady` i tak daje `pause` |
| Wybudzenie, `Background` | `web` w tle | `RenewSession`, a po `PageSessionReady` `pause` bez terminu | Wynik: `staleAnswer` |
| Podmieniony dokument | reconnect z innym `loaderId` | `PageSessionReady` dopiero po `hello` nowego dokumentu; bez `hello` brak Eventu i `CdpLost` jak dotąd | Brak |
| Reconnect bez podmiany | `cdpReconnected`, dowolny wyzwalacz | `PageSessionReady`; `Background` dostaje `pause`, `Foreground` nic | Brak |
| Adopcja `web` | `AppWindowAttached` w `NotRunning` | Od razu termin i `ShowShell` (gdy inna nie jest aktywna); po `PageSessionReady` `pause`; wynik albo termin daje `mute`, `minimize` | `CdpLost`: reszta i `Failed` |
| `pause` na stronie, wideo gra | `<video>` odtwarza | `video.pause()`, `pauseResult{paused:true, position}` z `id` | Wyjątek: `error`, bez odpowiedzi |
| `pause` bez `<video>` poza `/watch` | np. `/browse` | `paused:true, position:null`, bez trzymania | Brak |
| `pause` w ładowaniu `/watch` | brak `<video>` albo `readyState < 2` | Odpowiedź od razu; wideo, które zacznie grać w ciągu 30 s, zostaje zatrzymane | Koniec trzymania: OK, `resume`, `pagehide`, 30 s |
| OK na zapauzowanym `/watch` | `video.paused`, nie `ended`, bez przycisku pominięcia | `video.play()`, bez `trustedKey`; odrzucona obietnica nie wychodzi na stronę | Brak |
| OK na grającym `/watch` | `!video.paused` | `trustedKey Space`, jak dotąd | Brak |
| OK z przyciskiem pominięcia | prompt widoczny, także na pauzie | Klik przycisku, jak dotąd | Brak |
| `resume` na stronie | komunikat `resume` | `video.play()`, koniec trzymania, bez odpowiedzi | Bez `<video>`: nic |
| Zły `pauseResult` | zły `id`, kształt, `position` ujemne lub nieskończone | `pageMessageRejected {reason}`, bez Eventu | Brak |
| `pauseConfirmMs` | poza 100–2000 | Błąd configu; domyślnie 500 | Komunikat walidacji jak przy `foregroundSettleMs` |

</intent-contract>

## Code Map

- `src/MediaStation.Core/Orchestrator/Orchestrator.Home.cs:194` -- `LeaveForeground`, wspólne dla Home i Back; `:130` `CloseAbandonedBack`.
- `src/MediaStation.Core/Orchestrator/Orchestrator.Foreground.cs:45,:121,:231` -- `IsHardBlocked`, warunek `ReportForeground`, `Decide`.
- `src/MediaStation.Core/Orchestrator/Orchestrator.Startup.cs:59`, `Orchestrator.Attach.cs:112`, `Orchestrator.Timers.cs:21`, `Orchestrator.Failures.cs:36,:76` -- wybudzenie, adopcja, timery, awarie.
- `src/MediaStation.Core/Orchestrator/Orchestrator.cs:127,:16` -- `Handle` i `OrchestratorResult`; wzór `BackResolved` i `PendingBack`.
- `src/MediaStation.Core/Contracts/AppCommands.cs:44`, `Messages.cs:103`, `MessageTypes.cs`, `PageMessages.cs:30,:176,:317,:372`, `ContractJson.cs:121` -- wzór `SendPageBack`, `PageBackAnswered`, `PageBackResult`.
- `src/MediaStation.Core/Ports/Ports.cs:49`, `src/MediaStation.App/Hosts/MissingHostPort.cs:88`, `Hosts/DevHarness/DevHarnessHostPort.cs:146`, `src/MediaStation.App/Orchestrator/CommandRouter.cs:103` -- port i routing.
- `src/MediaStation.App/Hosts/Browser/BrowserHost.Transport.cs:49,:138` -- `SendBack`, `DeliverBackAsync`, `DeliverAsync`.
- `src/MediaStation.App/Hosts/Browser/BrowserHost.PageMessages.cs:118,:173` -- `OnBackResult`.
- `src/MediaStation.App/Hosts/Browser/BrowserHost.Reconnect.cs:104-127`, `BrowserHost.Document.cs:84`, `BrowserHost.Probe.cs:275` -- miejsca `PageSessionReady`.
- `src/MediaStation.App/Orchestrator/OrchestratorLoop.cs` -- wpisy `backResolved`, `backTimeout`; wzór dla `pauseResolved`.
- `src/MediaStation.Core/Config/Settings.cs:26`, `ConfigValidation.cs:534-554` -- wzór `foregroundSettleMs`.
- `web/page/runtime/runtime.ts:105-124`, `driver.ts`, `playback.ts:4` -- handlery, API drivera, zdanie „produkt nie woła `play()`” do poprawy.
- `web/page/drivers/netflix/driver.ts:6,:356-368,:53` -- gałąź `watch` i komentarz o `pause`.
- `web/package.json` -- `npm run contracts` generuje `web/contracts/generated` (ignorowane).
- `tests/MediaStation.Core.Tests/OrchestratorTestSupport.cs`, `OrchestratorBackTests.cs`, `OrchestratorHomeTests.cs`, `OrchestratorForegroundTests.cs`, `OrchestratorLifecycleTests.cs`, `OrchestratorAttachTests.cs`, `BrowserHostTests.Transport.cs`, `BrowserHostTests.Reconnect.cs`, `BrowserHostTests.DocumentReload.cs`, `BrowserHostTests.Probe.cs`, `CommandRouterTests.cs`, `CoreMessageContractTests.cs`, `MissingHostPortTests.cs`, `DevHarnessHostPortTests.cs` -- testy do rozszerzenia.
- `web/page/drivers/netflix/watch-keys.test.ts:114-171` -- happy-dom daje `video.paused === true`, więc przypadki OK → `Space` muszą ustawić grające wideo.
- `tools/check-netflix-dpad.ps1:106-115,:1378-1384` -- krok wznowienia oczekuje `Space`; po tej zmianie OK na pauzie nie daje `trustedKey`.
- `tools/check-netflix-playback.ps1`, `tools/check-netflix-dpad.ps1` -- wzór żywej kontroli na kopii profilu.
- `_bmad-output/initiative-mediastation-mvp/deferred-work.md` -- DW-67, DW-69, DW-74; wzór zamknięcia: DW-60.

## Tasks & Acceptance

**Execution:**
- [x] `src/MediaStation.Core/Contracts/{AppCommands,Messages,MessageTypes,PageMessages,ContractJson}.cs` -- dodać `SendPagePause(CmdId, AppId)`, Eventy `PagePauseAnswered(AppId, CmdId, Paused, Position)`, `PagePauseDropped(AppId, CmdId, Reason)`, `PageSessionReady(AppId)` oraz rekord `PagePauseResult(bool Paused, double? Position)` z odczytem `pauseResult` -- Kontrakt AD-7 i AD-16.
- [x] `src/MediaStation.Core/Config/{Settings,ConfigValidation}.cs` -- `PauseConfirmMs` 500, zakres 100–2000; uzupełnić przykładowe i dokumentowane `settings.json`, jeśli wymieniają `foregroundSettleMs` -- AD-14.
- [x] `src/MediaStation.Core/Orchestrator/Orchestrator*.cs` (nowy `Orchestrator.Leave.cs`) -- `PendingLeave` per aplikacja, gałęzie na ścieżkach z macierzy, `PauseResolved(AppId, CmdId, PauseOutcome, Reason)` w `OrchestratorResult`, dokończenie przed nową decyzją, blokada oceny foreground w `IsHardBlocked` i warunku `ReportForeground` -- Rdzeń zmiany.
- [x] `src/MediaStation.Core/Ports/Ports.cs`, `src/MediaStation.App/Orchestrator/CommandRouter.cs`, `MissingHostPort.cs`, `DevHarnessHostPort.cs` -- `SendPause`; `MissingHostPort` i harness logują jak przy `SendBack` -- Trasa komendy.
- [x] `src/MediaStation.App/Orchestrator/OrchestratorLoop.cs` -- wpis `pauseResolved {appId, cmdId, outcome, reason?}`: Warn dla `notPaused`, `dropped`, `timeout`; Info dla pozostałych -- Ślad AD-14.
- [x] `src/MediaStation.App/Hosts/Browser/BrowserHost.{Transport,PageMessages,Reconnect,Document,Probe}.cs` -- `SendPause` z `id` `{prefiks}-p{cmdId}`; `pagePauseDelivered`, `pagePauseDropped {reason}` z Eventem, `pagePauseResult {appId, cmdId, paused, position}`; `PageSessionReady` po reconnekcie bez podmiany, po `hello` z reloadu przy bieżącym kanale i po udanej adopcji CDP -- Bez PageAnswered, jak `backResult`.
- [x] `web/page/runtime/pause.ts` (nowy), `runtime.ts`, `driver.ts`, `playback.ts` -- handlery `pause` i `resume`, trzymanie w ładowaniu przez opcjonalne `ServiceDriver.holdsPause?(context)`, zwolnienie przed `driver.onAction` dla `ok`; poprawić zdanie w `playback.ts` -- Logika serwisu zostaje w driverze.
- [x] `web/page/drivers/netflix/driver.ts` -- `holdsPause` na `/watch`; OK na zapauzowanym wideo robi `video.play()` z obsługą odrzucenia; komentarz nagłówka -- AD-5.
- [x] `tests/MediaStation.Core.Tests/*`, `web/page/runtime/pause.test.ts` (nowy), `web/page/runtime/runtime.test.ts`, `web/page/drivers/netflix/watch-keys.test.ts`, `playback.test.ts` -- po co najmniej jednym teście na każdy wiersz macierzy, także kolejność komend na każdej ścieżce; dostosować istniejące testy `web` bez osłabiania ich asercji -- Pokrycie macierzy.
- [x] `tools/check-netflix-dpad.ps1` -- OK wznawiające nie oczekuje `Space`, reszta kroku bez zmian -- Zgodność z AD-5.
- [x] `tools/check-netflix-pause.ps1` (nowy) -- żywa kontrola z Design Notes, kody 0/1/2, `-SelfTest` dla czystej oceny kroku -- Dowód z `verify`.
- [x] `tools/check-browserhost-*.ps1` -- poprawić tylko oczekiwania złamane przez nową kolejność, każdą zmianę uzasadnić w Implementation Notes -- Regresja żywych kontroli.
- [x] `_bmad-output/initiative-mediastation-mvp/architecture-mediastation/architecture-mediastation.md` -- AD-5: shell i routing nie czekają. AD-7: `pauseResult` z `id` `{prefiks}-p{cmdId}`, trzymanie. AD-10: gotowość sesji, adopcja bez pytania stroną, zawężony wyjątek `Background`. AD-14: `sessionPending` i `PageSessionReady` -- Spine zgodny z kodem.
- [x] `_bmad-output/initiative-mediastation-mvp/deferred-work.md` -- DW-67, DW-69, DW-74: `status: done 2026-11-01` i `resolution:` z dowodem, tylko jeśli żywy przebieg je potwierdził; inaczej wpis zostaje otwarty z brakującym dowodem. DW-72 zostaje -- Ledger.

**Acceptance Criteria:**
- Given zbudowana aplikacja i odcinek grający w Netfliksie na bieżącej maszynie, when Home, then shell jest na wierzchu, `video.paused` jest prawdziwe, a `pauseResolved {outcome: paused}` poprzedza wykonanie `mute` i `minimize` w logu.
- Given ten stan, when powrót z kafelka, then przez 5 s `video.paused` jest prawdziwe, a pozycja stoi; when OK, then `video.paused` jest fałszywe, pozycja rośnie, a `trustedKeyDispatched` się nie zmienia.
- Given zerwane CDP albo zawieszona strona, when Home, then shell wraca bez czekania na stronę, a `mute` i `minimize` wykonują się najpóźniej po `pauseConfirmMs`.
- Given przebiegi powyżej, when aplikacja się kończy, then wyjście 0 i brak błędów oraz ostrzeżeń poza oczekiwanymi i wymienionymi w dowodach.

## Implementation Notes

Sondy planowania (ran on UM760: `MEDIASTATION`, `F7BSI`, `EliteMini Series`, 2026-11-01): `MediaStation-PauseMeasure` w stanie `Ready`.

Ustalenia z budowy (ran on UM760, 2026-11-01):

- **Wideo rusza na chwilę, zanim trzymanie je zatrzyma.** Po reloadzie w `Background` i po Home w ładowaniu `/watch` 2 próbki co 0,5 s widziały `paused: false`, potem wideo stało. W obu przypadkach drzewo jest wyciszone (po reloadzie regułą, a przy Home zaraz po wyniku), a Design Notes przewidują dławienie timera do ok. 1 s.
- **Nawigacja na `/watch` w `hidden` startuje wideo.** To otwarte pytanie z DW-74: `<video>` powstało i ruszyło w ukrytym oknie, 24 z ok. 30 próbek ma wideo.
- **Zamiana dokumentu trafia w okno za pierwszym razem.** `location.reload()` wysłany tuż przed syntetycznym wybudzeniem dał `cdpDocumentReplaced` w pierwszej próbie we wszystkich 3 przebiegach na Netfliksie, więc `-SwapAttempts` nie było potrzebne.
- **`cdpPort` kontroli to 9235,** bo walidacja configu dopuszcza 9220–9239. Windows PowerShell rzuca „Niezgodne typy argumentów” przy `@($lista)` dla `List[object]`, więc próbki idą przez `.ToArray()`.

Zmiany w `tools/check-browserhost-*.ps1` i powody:

- `tools/check-browserhost-reconnect.ps1`: dozwolone `pagePauseDropped` i `pauseResolved`, z asercją dokładnie jednej pary `noChannel` i `dropped`. Home przed limitem wysyła teraz `pause` przy zerwanym CDP, a to ostrzeżenie jest wymagane przez macierz (wiersz „Przerwa CDP”). Po limicie kafelek jest `failed`, więc drugiej pary nie ma. Bez tej zmiany faza `reconnect` e2e oblewała.
- Pozostałe `tools/check-browserhost-*.ps1` bez zmian: `action`, `tracer`, `errors`, `adopt`, `restart` i `reload` przechodzą na nowej kolejności. `cdp-reset` wymaga podniesienia uprawnień i nie był uruchamiany.

## Plan Change Log

Odchylenia od planu i uzupełnienia, każde poza zakresem wymienionym w Tasks:

- `tools/check-netflix-pause.ps1` ma trzy kroki ponad Design Notes: zawieszona strona (kryterium 3 i wiersz „Zawieszona strona”), cichy reload w `Background` (DW-67, DW-69) i Home w ładowaniu `/watch` (DW-74). Ledger pozwala zamknąć te wpisy tylko po żywym przebiegu, a Design Notes go nie obejmowały. Brak trafienia w okno reloadu albo wideo gotowe przed klawiszem nie oblewa przebiegu, tylko mówi o braku dowodu w werdykcie i `summary`.
- `tools/check-netflix-dpad.ps1` poza krokiem wznowienia: `pauseResolved` jest dozwolone tylko jako jeden `timeout` w całym przebiegu (krok 13f, wyjście Back przy zajętej stronie wysyła tam `pause`), a `Assert-PromptEnd` oczekuje `keydown` +1 zamiast +2, bo wznowienie nie daje już klawisza.
- Wpis logu `pageSessionReady {appId}` w hoście. Plan wymienia tylko Event, a kolejność z wiersza „Podmieniony dokument” trzeba zobaczyć w logu, co robi żywa kontrola.
- `PagePauseDropped` bez czekającego opuszczenia to `staleAnswer` z zachowanym `reason`, bez komend. Macierz mówi o spóźnionym wyniku, a o spóźnionym odrzuceniu nie; wpis `pagePauseDropped` hosta i tak zostaje jako Warn.
- `PageSessionReady` w czasie czekania z już wysłanym `pause` przejmuje korelację, bo wcześniejsze `pause` mogło trafić w dokument sprzed przerwy.
- `CdpLost` i `PageVersionRejected` kończą czekanie tylko swojej aplikacji, a Home, `LaunchApp`, `CloseApp`, `RestartApp` i wybudzenie wszystkich, w kolejności `apps.json`. Macierz nie rozróżnia, a mapa `appId` z Design Notes ma sens dopiero przy dwóch adopcjach.
- `Harness.Posted` w `BrowserHostTests.Support.cs` pomija `PageSessionReady`, a nowe testy czytają `PostedWithSessionReady` i `SessionReadyCount`. Asercje liczby faktów w ok. 50 starszych testach zostają bez zmian i dalej łapią każdy inny nowy fakt.
- `.memlog.md` spine dostał cztery wpisy, jak przy 7.15.

Poprawki z przeglądu, także odchylenia od macierzy:

- `PageSessionReady` po każdym przyjętym `hello`, a nie tylko z reloadu, bo `hello` zwykłej nawigacji w `Background` inaczej zostawiało nowy dokument bez `pause`. `ReloadReplacedDocumentAsync` nie zgłasza już osobno, więc `RejectPageVersion` wrócił do pierwotnej kolejności, a `Session.VersionRejected` zniknęło: koperta z innym `v` nie przechodzi przez przyjęte `hello`.
- Wiersze macierzy „`pause` w ładowaniu” i Design Notes „Trzymanie”: `pause` w usłudze z `holdsPause` uzbraja trzymanie zawsze, `holdsPause` jest czytane przy każdym sprawdzeniu, na adresie odtwarzania bez wideo trzymanie czeka dalej, a 30 s liczy się od pierwszego wideo. Poza tym adresem niczego nie zatrzymuje i kończy się 30 s po `pause`. `pause` i sprawdzenie działają na każdym `<video>`.
- Odrzucone `video.play()` na OK daje `trustedKey Space`, a nie sam brak błędu na stronie.
- `Moonlight_keeps_the_old_order...` nie woła już `PageSessionReady`: reguła `Background` bez strażnika typu dałaby tam `SendPagePause`, a host wysyła ten Event tylko dla `web`.

Wyniki w Verification i dowody `netflix-pause-evidence-20261101-062654` są sprzed tych poprawek.

Poprawki z przeglądu uzupełniającego (ran on UM760, 2026-11-01):

- Design Notes „Stan” mówią, że `mute`, `minimize`, `ActivateWindow`, `unmute` dają właściwy stan końcowy. To było fałszywe na prawdziwym oknie: `ShowWindowAsync` tylko wysyła minimalizację do wątku okna, więc `IsIconic` czytało `false`, Restore odpadało, a minimalizacja lądowała po aktywacji. Kolejność komend z macierzy zostaje, a `WindowCommandExecutor` czeka z aktywacją na wysłaną minimalizację, najwyżej 10 × 50 ms, tylko przy tym samym oknie.
- `tools/check-netflix-pause.ps1`, poza Design Notes: domyślne `-ReloadWatchSeconds` 45 zamiast 15, żeby ostatnie 5 s wypadało po końcu trzymania; dwa kolejne OK po wznowieniu (krok 5); krok 8b, powrót w czekaniu zawieszonej strony. `Get-LogProblems` dostał `-Keys` i `-ExtraTimeouts`, bo krok 5 daje teraz jeden oczekiwany `trustedKeyDispatched`. Przebieg trwa o ok. 1 min dłużej.
- `Test-OkResumes` wydzielone z `Test-Standing`, bo krok 8b nie wraca z shella.
- AD-14 dostało punkty o kontrakcie `pause` i o powrocie w czekaniu, AD-10 uściślenie dowodu, a `.memlog.md` jeden wpis.

Po przeglądzie, weryfikacja koordynatora: `tools/check-netflix-pause.ps1`, krok 8, czyta pierwszy `pauseResolved` inny niż `staleAnswer`. Po zmianie `hello` nowy dokument może przejąć czekanie od `pause` z Home, więc odpowiedź na tamtą komendę jest `staleAnswer`, a opuszczenie domyka następna (przebieg `netflix-pause-evidence-20261101-071414`: komenda 57 `staleAnswer`, komenda 63 `paused`, ta sama milisekunda). Kod produktu zachował się poprawnie, a oczekiwanie narzędzia było zbyt ścisłe.

## Review Triage Log

### 2026-11-01 — Review pass
- verdicts: 39 findings — high 0, medium 10, low 27, false 2, maybe-false 0
- findings:
  - `[medium]` `[patch]` Blind: `hello` zwykłej nawigacji nie daje `PageSessionReady`, więc nowy dokument gra w `Background` — `PageSessionReady` po każdym przyjętym `hello`, bez osobnego zgłoszenia w `ReloadReplacedDocumentAsync`; nowy test i mutant (4 testy oblewają).
  - `[medium]` `[patch]` Blind: warunek trzymania pomija gotowe wideo, które odtwarzacz uruchomi później — trzymanie uzbrajane przy każdym `pause` w usłudze z `holdsPause`.
  - `[low]` `[patch]` Blind: tylko pierwsze `<video>` jest sprawdzane — `pause` i `enforce` działają na wszystkich, `paused` prawdziwe tylko, gdy stoją wszystkie.
  - `[medium]` `[patch]` Blind: wyjście w odliczaniu następnego odcinka nie jest obsłużone, a notatka projektu mówi, że odliczanie przeżywa `video.pause()` — ta sama zmiana trzymania, test następnego wideo po `pause` grającego; żywy przebieg przeszedł do pozycji `deferred`.
  - `[low]` `[patch]` Blind: trzymanie nie sprawdza warunku ponownie i zatrzymuje podglądy `/browse` po wyjściu z `/watch` — `enforce` czyta `holdsPause` przy każdym sprawdzeniu. Podpunkt o myszy i klawiaturze zostaje jako ryzyko: najwyżej 30 s, a pilot ma OK.
  - `[low]` `[reject]` Blind: `staleAnswer` ukrywa porażkę pauzy w `Background` bez czekania — hostowe `pagePauseResult` i Warn `pagePauseDropped` zostają w logu, a osobny wynik to nowy stan na rzadki przypadek.
  - `[low]` `[reject]` Blind: opuszczenie zakończone nową decyzją nie ma `pauseResolved` — wymaga nowego wyniku i wielu wpisów w kroku, a sama decyzja jest w logu; czekanie trwa zwykle milisekundy.
  - `[low]` `[patch]` Blind: powód przejęcia korelacji jest fałszywy, bo handler odpowiada synchronicznie (`bridge.ts:126-129`) — komentarz, nazwa testu i AD-14 podają prawdziwy powód, zachowanie bez zmian.
  - `[low]` `[patch]` Blind: OK przy odrzuconym `video.play()` nic nie robi i nie zostawia śladu — odrzucenie wysyła `trustedKey Space`, test to sprawdza.
  - `[medium]` `[patch]` Blind: 30 s liczone od `pause` wygasa przed wolnym startem odtwarzacza po wybudzeniu — na adresie odtwarzania bez wideo trzymanie czeka, a 30 s liczy się od pierwszego wideo; nowy test.
  - `[low]` `[defer]` Blind: DW-67 i DW-69 są zamknięte bez prawdziwego uśpienia, a obowiązek odbioru łatwo zgubić — pozycja w `deferred`, którą ledger otworzy dla `fp-acceptance`.
  - `[low]` `[patch]` Blind: test Moonlighta nie wykrywa `SendPagePause` — asercja na każdym kroku Home, Launch i wybudzenia. Strażnik typu w `OnPageSessionReady` odrzucony: host wysyła ten Event tylko dla `web`, a krok z Eventem dla Moonlighta usunięty z testu. Reszta wyściółki testowej bez nazwanej szkody zostaje.
  - `[low]` `[patch]` Blind: przypadkowa zmiana komentarza w `watch-prompts.test.ts` — przywrócona.
  - `[medium]` `[patch]` Edge: gotowe wideo bez trzymania — ta sama poprawka co wiersz Blind o warunku trzymania.
  - `[medium]` `[patch]` Edge: `hello` poza czekaniem na reload bez `pause` — ta sama poprawka co pierwszy wiersz Blind.
  - `[medium]` `[patch]` Edge: `pause` na `/browse`, a potem trasa na `/watch` w jednym dokumencie — trzymanie uzbrojone poza adresem niczego nie zatrzymuje, ale obejmuje taką trasę przez 30 s; nowy test. Sygnał z `pageScreen` w hoście niepotrzebny.
  - `[medium]` `[patch]` Edge: odtwarzacz po ponad 30 s — ta sama poprawka co wiersz Blind o 30 s.
  - `[low]` `[patch]` Edge: podglądy `/browse` po wyjściu z `/watch` — ta sama poprawka co wiersz Blind o ponownym sprawdzeniu.
  - `[low]` `[patch]` Edge: odrzucone `video.play()` — ta sama poprawka co wiersz Blind o OK.
  - `[low]` `[patch]` Edge: kilka `<video>` — ta sama poprawka co wiersz Blind o pierwszym `<video>`.
  - `[low]` `[reject]` Edge: brak `pauseResolved` po nowej decyzji — ten sam wniosek co wiersz Blind.
  - `[low]` `[defer]` Edge (claim): Home tuż przed zatwierdzeniem nowego dokumentu jest bez żywego dowodu — zachowanie pokrywa test `hello`, żywy przypadek w pozycji `deferred`.
  - `[medium]` `[patch]` Verification: brak testu `PageSessionReady` po `pageReloadFailed` i `hello` — `WaitSessionReady(1)` i `SessionReadyCount == 1` w `Document_hello_that_comes_despite_the_reload_error_is_no_failure`.
  - `[medium]` `[patch]` Verification: adopcja z nieczytelnym drzewem ramek nie sprawdza gotowości, bo `Posted` filtruje Event — trzy przypadki sprawdzają `PostedWithSessionReady`, a po pierwszym odnowieniu liczba to 2.
  - `[low]` `[patch]` Verification (Other): trzymanie zatrzymuje podglądy po wyjściu z `/watch` — ta sama poprawka co wiersz Blind o ponownym sprawdzeniu.
  - `[low]` `[reject]` Intent: na wybudzeniu i adopcji termin może wypuścić `mute` przed `pause` — wymaga tego AD-5 i AD-10 (nie dłużej niż termin), a późny `PageSessionReady` i tak daje `pause`; odczyt A1 blokowałby dźwięk i okno na czas reconnectu.
  - `[low]` `[defer]` Intent: wybudzenie z `Foreground` na Netfliksie bez żywego przebiegu — pozycja w `deferred`.
  - `[low]` `[defer]` Intent: adopcja grającej przeglądarki bez odczytu `video.paused` — pozycja w `deferred`.
  - `[low]` `[defer]` Intent: przełączenie z zewnątrz bez żywej kontroli pauzy — pozycja w `deferred`.
  - `[false]` `[reject]` Intent: start innej aplikacji nie zawiera `pause` w kroku `LaunchApp` — AD-8 odrzuca `LaunchApp` przy aplikacji w `Foreground`, więc opuszczenie zaczyna się wcześniej; test przypina dokończenie i brak drugiego `pause`.
  - `[low]` `[defer]` Intent: wyjście Back po terminie na `/watch` bez żywego odczytu — pozycja w `deferred`.
  - `[low]` `[defer]` Intent: zerwane CDP na Netfliksie bez żywego przebiegu, bo skrypt wymaga podniesienia uprawnień — pozycja w `deferred`.
  - `[low]` `[reject]` Intent: test kolejności sprawdza komendy, a nie skutki — żywy Home ma kolejność w logu (`pauseResolved` przed `mute` i `minimize`), a pozostałe ścieżki używają tego samego `BeginLeave`.
  - `[low]` `[reject]` Intent: OK wznawia tylko po ok. 5 s pauzy, a S8 mówi o 30 min — wielogodzinną pauzę mierzy osobno wpis 24 (R12).
  - `[false]` `[reject]` Intent: przycisk pominięcia wygrywa z `play()` — R5 i wpis 14 każą OK kliknąć widoczny przycisk także na pauzie.
  - `[low]` `[reject]` Intent: OK w czasie trzymania przed odtwarzaczem tylko zwalnia trzymanie, a wideo rusza samo — użytkownik nacisnął OK, więc start jest zgodny z regułą „wznawia tylko OK”.
  - `[low]` `[reject]` Intent: `EXPERIENCE.md` mówi „OK pauza” — to nadal prawda dla grającego wideo, a zapauzowane wznawia OK według tej samej tabeli.
  - `[low]` `[reject]` Intent: `Harness.Posted` filtruje `PageSessionReady` — zapisane w Plan Change Log, a testy gotowości czytają pełną listę; ok. 50 starszych asercji nadal łapie każdy inny fakt.
  - `[low]` `[reject]` Intent: `check-netflix-dpad.ps1` kończy się kodem 1 — porównanie z `baseline_revision` daje te same 8 problemów, zob. Verification.

### 2026-11-01 — Review pass
- verdicts: 43 findings — high 0, medium 7, low 32, false 4, maybe-false 0
- findings:
  - `[low]` `[patch]` Blind: wyjątek `video.pause()` w `pause` nie uzbraja trzymania, a AD-7 mówi, że każde `pause` uzbraja — `arm` przed `stopAll`, test sprawdza ponowienie; mutant oblewa. Osobne `try` na każde wideo odrzucone: `pause()` według HTML nie rzuca, a sprawdzenie i tak ponawia.
  - `[medium]` `[patch]` Blind: każde odrzucenie `play()` daje `Space`, także `AbortError`, więc drugie OK w buforowaniu cofa pauzę użytkownika, a Home wysyła klawisz do strony w `Background` — `AbortError` nie daje klawisza, nowy test, mutant oblewa.
  - `[low]` `[reject]` Blind: opuszczenie zakończone nową decyzją nie ma `pauseResolved` — carried: wymaga nowego wyniku i wielu wpisów w kroku, a sama decyzja jest w logu.
  - `[low]` `[reject]` Blind: odpowiedź na późne `pause` po gotowości sesji to tylko `staleAnswer` — carried: hostowe `pagePauseResult` i Warn `pagePauseDropped` zostają w logu.
  - `[low]` `[reject]` Blind: trzymanie przeżywa powrót do `Foreground`, więc mysz i surowa spacja nie wznawiają — carried: najwyżej 30 s od pierwszego wideo, pilot ma OK, a komunikat o aktywacji to nowy kontrakt.
  - `[low]` `[reject]` Blind: 30 s liczy się od pierwszego wideo, a nie od bieżącego, więc następny odcinek po ponad 30 s nie jest trzymany — odliczanie trwa 5-10 s, a śledzenie elementu to nowy stan na rzadki przypadek.
  - `[low]` `[patch]` Blind: żywa kontrola nie widzi wideo po końcu trzymania — domyślne `-ReloadWatchSeconds` 45, a przebieg 081315 ma w krokach 7 i 8 po 10 próbek na pauzie przy stałym `t` w ostatnich 5 s; AD-10 mówi też o syntetycznym wybudzeniu.
  - `[low]` `[reject]` Blind: `pause` działa na każdym `<video>`, a OK i `resume` na pierwszym — kilka `<video>` na `/watch` nie zostało zaobserwowane, a reguła wyboru to nowa logika.
  - `[low]` `[reject]` Blind: przy wybudzeniu i adopcji `mute` czeka na `pause`, którego jeszcze nie wysłano — wiersze macierzy „Wybudzenie, `Foreground`” i „Adopcja `web`” każą dokładnie tak; dźwięk najwyżej przez `pauseConfirmMs`.
  - `[low]` `[patch]` Blind: spine nie nazywa `SendPagePause`, `PagePauseAnswered` ani `PagePauseDropped` i nie mówi o różnicy względem Back — punkt „Kontrakt” w AD-14.
  - `[false]` `[reject]` Blind: gałąź wybudzenia nie używa `HideCommands` — wydaje te same komendy w tej samej kolejności, bo `hwnd` jest tam znany, więc nic się nie rozjeżdża.
  - `[low]` `[reject]` Blind: wyściółka testów `OrchestratorLeaveTests` (nieużyty parametr, `Theory` z jednym wierszem) — carried: bez nazwanej szkody.
  - `[low]` `[patch]` Blind: tytuł `poza /watch: ... bez trzymania` w `watch-keys.test.ts` jest nieaktualny — tytuł poprawiony.
  - `[low]` `[reject]` Blind: Home w czekaniu daje dwa `MinimizeWindow` jednego okna — `SW_SHOWMINNOACTIVE` jest idempotentne, a odfiltrowanie to dodatkowa logika bez skutku dla użytkownika.
  - `[medium]` `[patch]` Edge: `play()` przerwane przez `pause()` daje `Space` — ta sama poprawka co wiersz Blind o `AbortError`.
  - `[low]` `[reject]` Edge: dwa `<video>` i OK na pierwszym — ten sam wniosek co wiersz Blind.
  - `[low]` `[reject]` Edge: OK na wideo z `readyState < 2` albo pod nakładką robi `play()` zamiast `Space` — macierz wyznacza warunek `video.paused`, nie `ended`, bez przycisku, a oczekujące `play()` rusza po danych.
  - `[low]` `[patch]` Edge: wyjątek `video.pause()` przed `arm` — ta sama poprawka co wiersz Blind o wyjątku.
  - `[low]` `[reject]` Edge: `<video>` obecne, a odtwarzacz rusza po ponad 30 s — w przebiegu 071615 pierwsza próbka z wideo ma już `readyState` 4, a warunek gotowości to dodatkowa gałąź; zostaje jako ryzyko.
  - `[low]` `[reject]` Edge: surowa spacja i mysz w trzymaniu — carried, ten sam wniosek co wiersz Blind.
  - `[low]` `[reject]` Edge (claim): po przejęciu korelacji odpowiedź na wcześniejsze `pause` niczego nie wypuszcza — zapisane w Plan Change Log i AD-14, a czekanie ogranicza `pauseConfirmMs`.
  - `[medium]` `[patch]` Verification: powrót tej samej aplikacji w czekaniu jest sprawdzony tylko jako kolejność komend — test sekwencji w `WindowCommandExecutorTests` z opóźnioną minimalizacją i krok 8b żywej kontroli.
  - `[low]` `[patch]` Verification: `holdsPause` nie ma tabeli adresów — `describe('holdsPause')` w `driver.test.ts` z wierszami `passesRawKeys`; mutant `location.pathname` oblewa 2 testy.
  - `[low]` `[patch]` Verification: warunek adresu pierwszego znacznika czasu nie jest przypięty — test podglądu przy `pause` i trasy na `/watch`; mutant oblewa.
  - `[low]` `[patch]` Verification: nazwy i komentarze testów C# mówią o minimalizacji w kroku adopcji i wybudzenia — komentarze i nazwa poprawione, a test drugiej adopcji domyka termin i sprawdza `MinimizeWindow` Netflixa.
  - `[low]` `[patch]` Verification: tytuł testu `playback.test.ts` mówi, że produkt nie steruje odtwarzaniem — mówi teraz o obserwatorze `playback`.
  - `[medium]` `[patch]` Verification (Other): `Activate` nie uwzględnia wysłanej minimalizacji, więc okno zostaje schowane przy kafelku w `Foreground` — zmierzone: 20 na 20 prób na oknie testowym, a bez poprawki krok 8b daje `iconic: true` (`netflix-pause-evidence-20261101-080946`); `WaitForPostedMinimize`, 3 testy oblewają mutanta.
  - `[low]` `[patch]` Verification (Other): opis `OnAdopt` mówi, że adopcja nie rusza timerów — opis poprawiony.
  - `[medium]` `[patch]` Intent: `pause` poza `/watch` uzbraja trzymanie mimo „bez trzymania” w macierzy — carried: odchylenie zapisane w Plan Change Log.
  - `[medium]` `[patch]` Intent: trzymanie w ładowaniu jest szersze niż wiersz macierzy — carried: odchylenie zapisane w Plan Change Log.
  - `[medium]` `[patch]` Intent: `PageSessionReady` po każdym `hello`, także zwykłej nawigacji — carried: odchylenie zapisane w Plan Change Log.
  - `[low]` `[reject]` Intent: `hello` w czekaniu zmienia odpowiedź na `pause` z Home w `staleAnswer` — ten sam wniosek co wiersz Edge o przejęciu korelacji.
  - `[low]` `[patch]` Intent: odrzucone `play()` daje `trustedKey` mimo „bez `trustedKey`” — carried: odchylenie zapisane w Plan Change Log; ten przebieg zawęził je o `AbortError`.
  - `[low]` `[reject]` Intent: Home w `Starting` daje kompensację, a pierwsze `hello` potem `pause` — zakaz dotyczy kroku kompensacji, a reguła `Background` z AD-10 daje najwyżej nieszkodliwe `pause` na stronie startowej, więc strażnik byłby dodatkową gałęzią.
  - `[low]` `[defer]` Intent: Back po terminie, przełączenie z zewnątrz, wybudzenie, adopcja, przerwa CDP, odliczanie i cisza nie mają żywego odczytu `video.paused` — carried: pozycja `deferred` poprzedniego przebiegu, bez ponownego odroczenia.
  - `[false]` `[reject]` Intent: OK na grającym po opuszczeniu nie ma żywego dowodu, więc `Space` mógłby rozjechać się ze stanem odtwarzacza — zmierzone w kroku 5: `Space` zatrzymuje wideo jednym klawiszem, a następne OK je wznawia bez klawisza, także w przebiegu 081315.
  - `[low]` `[reject]` Intent: pomocnicze `Background`, `HomeConfirmed`, `ConfirmPause` i `Harness.Posted` ukrywają czekanie w starszych testach — carried dla `Harness.Posted`; czekanie ma własne testy w `OrchestratorLeaveTests`.
  - `[false]` `[reject]` Intent: `fakeVideo.pause` przełącza `paused` synchronicznie, bez odtwarzacza — `HTMLMediaElement.pause()` też ustawia `paused` synchronicznie.
  - `[low]` `[reject]` Intent: ocena żywa jest łagodna, bo liczy ostatnie 5 s, a brak trafienia w okno nie oblewa — zapisane w Plan Change Log, a werdykt i `summary` mówią o braku dowodu.
  - `[low]` `[reject]` Intent: `foreground.lock` jest sprawdzany tylko przed przebiegiem — tak robią pozostałe `tools/check-*`, a kolizja w trakcie oblewa przebieg głośno.
  - `[false]` `[reject]` Intent: „Ran on UM760” nie ma w diffie — stoi w Verification tego planu, którego ten przegląd celowo nie włączył do diffu.
  - `[low]` `[defer]` Intent: DW-67, DW-69 i DW-74 zamknięte na syntetycznym albo skryptowym dowodzie — carried: pozycja `deferred` poprzedniego przebiegu, bez ponownego odroczenia.
  - `[low]` `[reject]` Intent: mutanty 1, 2 i 4 nie były powtórzone po poprawkach — powtórzone w tym przebiegu i oblewają, zob. Verification.

## Design Notes

**Dlaczego shell nie czeka.** AD-14 każe czekać tylko `mute` i `minimize`, a spec mówi, że Home działa przy zerwanym CDP. Przy zawieszonej stronie Back ma już 500 ms terminu, więc kolejne 500 ms na shell byłoby widoczne. `minimize` używa `SW_SHOWMINNOACTIVE`, więc po `ShowShell` nie kradnie okna.

**Stan.** `PendingLeave { AppId, long? PauseCmdId, long TimerId, IReadOnlyList<Command> Tail }` w mapie `appId`. Komendy reszty powstają przy decyzji, a wychodzą później. `State` i `_mode` zmieniają się od razu, więc reszta logiki widzi nową decyzję. Dokończenie na początku `Handle` dla komunikatów z macierzy: tail i `CancelTimer` idą przed komendami decyzji, więc powrót tej samej aplikacji daje `mute`, `minimize`, `ActivateWindow`, `unmute`, czyli właściwy stan końcowy.

**`PageSessionReady`.** Reguła jest jedna: `Background` dostaje `pause`, inne stany nic. Dzięki temu wybudzenie nie musi rozróżniać wyników `RenewSession` (także `reconnecting`, gdy socket padł przy uśpieniu), a przerwa CDP w czasie Home domyka się po reconnekcie. Powtórny `pause` na pauzie niczego nie zmienia.

**Trzymanie.** `hello` nowego dokumentu przychodzi przed `<video>`, więc bez trzymania `pause` z DW-69 nic by nie dał. Sprawdzenie co 250 ms i zdarzenia `play`, `playing` w capture na `document`; timer ukrytego okna bywa dławiony do ok. 1 s, a dźwięk wycina reguła audio. Czas liczy `Date.now()`.

**`tools/check-netflix-pause.ps1`.** Windows PowerShell, kopia profilu i odczyt strony jak w `check-netflix-playback.ps1`, `Wait-ForegroundLock`, kafelek 1. Kroki: odcinek gra; Home; `paused` prawdziwe, `pauseResolved`; powrót z kafelka, 5 s bez zmiany `t`; OK, `paused` fałszywe, `t` rośnie, bez nowego `trustedKeyDispatched`; przywrócenie pozycji. Bez sesji, przy `limit` albo zajętej blokadzie: kod 2 z powodem. Dowody w `logs\netflix-pause-evidence-<ts>`, ze zrzutami shella i zapauzowanego odtwarzacza.

## Verification

Przed pierwszym uruchomieniem: `powershell -NoProfile -Command "$env:COMPUTERNAME; (Get-CimInstance Win32_BaseBoard).Product; (Get-CimInstance Win32_ComputerSystem).Model"`; wynik w planie.

**Commands:**
- `cd web; npm ci; npm run contracts:generate` -- expected: exit 0; przed nim eksport schematów, gdy zmieniły się kontrakty.
- `dotnet build MediaStation.slnx -c Release` -- expected: exit 0, 0 ostrzeżeń.
- `dotnet test MediaStation.slnx -c Release` -- expected: exit 0; istniejące skipy bez zmian.
- `cd web; npm run typecheck; npm test; npm run build:page` -- expected: exit 0.
- `powershell -NoProfile -ExecutionPolicy Bypass -File tools/check-netflix-pause.ps1 -SelfTest` -- expected: exit 0.
- `dotnet publish src/MediaStation.App -c Release -r win-x64 --self-contained` -- expected: exit 0.
- `powershell -NoProfile -ExecutionPolicy Bypass -File tools/check-netflix-pause.ps1` -- expected: exit 0; kod 2 tylko z zapisanym powodem „nie dotyczy”.
- `powershell -NoProfile -ExecutionPolicy Bypass -File tools/check-browserhost-action.ps1` -- expected: exit 0.
- `powershell -NoProfile -ExecutionPolicy Bypass -File tools/check-browserhost-e2e.ps1` -- expected: exit 0, regresja adopcji i startu.

**Manual checks (if no CLI):**
- Mutanty: (1) `mute` przed wynikiem pauzy wywraca test kolejności; (2) `IsHardBlocked` bez `PendingLeave` wywraca test oceny w czekaniu; (3) `PageSessionReady` przed `hello` wywraca test reloadu; (4) OK na pauzie przez `Space` wywraca test strony i żywy przebieg. Każdy plik przywrócony, wyniki w planie.
- Zrzuty z dowodów obejrzane; ścieżki w planie. Prawdziwe uśpienie, Alt+Tab i TV: nie dotyczy tutaj, bo przebieg jest bez nadzoru; należą do odbioru epiki na UM760.

**Wyniki (ran on UM760: `MEDIASTATION`, `F7BSI`, `EliteMini Series`, 2026-11-01, świeża publikacja z końcowego kodu produktu).** `foreground.lock` nie istniał przed żywymi kontrolami, a `MediaStation-PauseMeasure` było w stanie `Ready`. Ścieżki dowodów względem `%LOCALAPPDATA%\MediaStation\logs`.

| Polecenie | Wynik |
|---|---|
| `cd web; npm ci; npm run contracts:generate` | kod 0 |
| `dotnet build MediaStation.slnx -c Release` | kod 0, 0 ostrzeżeń, 0 błędów |
| `dotnet test MediaStation.slnx -c Release` | kod 0; 2256 przechodzi, 0 pominiętych |
| `cd web; npm run typecheck; npm test; npm run build:page` | kod 0; 32 pliki, 1233 testy |
| `tools/check-netflix-pause.ps1 -SelfTest` | kod 0, 38 przypadków |
| `dotnet publish src/MediaStation.App -c Release -r win-x64 --self-contained` | kod 0 |
| `tools/check-netflix-pause.ps1` | kod 0, PASS, `netflix-pause-evidence-20261101-062654`, kafelek 1 |
| `tools/check-browserhost-action.ps1` | kod 0, PASS, `browserhost-action-evidence-20261101-062830` |
| `tools/check-browserhost-e2e.ps1` | kod 0, 5 faz, 11 pass, 0 fail, 0 skipped, `browserhost-e2e-20261101-062853` |
| `tools/check-browserhost-reload.ps1` (poza listą planu, bo zmienił się wybudzony pierwszy plan) | kod 0, PASS, `browserhost-reload-evidence-20261101-063201` |
| `tools/check-netflix-dpad.ps1` (poza listą planu, bo zmienił się krok wznowienia) | kod 1, 8 problemów, `netflix-dpad-evidence-20261101-063307`; szczegóły niżej |

**Kryteria na `netflix-pause-evidence-20261101-062654`:**

- Kryterium 1, Home: shell na wierzchu, `video.paused` prawdziwe, `pauseResolved {outcome: paused}` na pozycji 7 wpisów po Home, wykonane `mute` (`audioRuleApplied {muted: true}`) na 9, `minimize` (`windowCommand`) na 11.
- Kryterium 2, powrót: 10 próbek przez 5,1 s, `paused` prawdziwe, `t` stoi na 49,605405. OK: `paused` fałszywe, `t` z 49,61 na 50,15, `trustedKeyDispatched` +0, `pageActionDelivered` +1. To samo po reloadzie i po Home w ładowaniu.
- Kryterium 3, zawieszona strona (wątek zajęty 2 s): `ShowShell` 44 ms, foreground>background 1 ms, `minimize` 513 ms, `mute` 525 ms po Home, `pauseResolved {outcome: timeout}`, po zwolnieniu wątku `staleAnswer` i `paused` prawdziwe. Zerwane CDP: faza `reconnect` z `browserhost-e2e-20261101-062853`, shell po 89 ms, jedno `pagePauseDropped {reason: noChannel}` i `pauseResolved {outcome: dropped}`, a reszta od razu po tym wyniku.
- Kryterium 4: wyjście 0. Ostrzeżenia: `appIconMissing` (ikona kafelka kontroli) i jeden `pauseResolved {outcome: timeout}` z kroku zawieszonej strony. Błędów 0.
- Konto: pozycja wróciła z dokładnością 4 s (tolerancja 5 s, seek ląduje na klatce kluczowej), przycisk końca odcinka nie wystąpił, `problems` puste, skan dowodów bez tytułów i id.

**DW-67, DW-69, DW-74 potwierdzone na żywo, zamknięte w `deferred-work.md`.** Krok 7 po syntetycznym wybudzeniu: kolejność `pageReloaded`, `pageHello`, `pageSessionReady`, `pauseResolved {outcome: staleAnswer}` na pozycjach 6, 7, 8, 11, przez ostatnie 5 s nic nie gra. Krok 8: Home na nowym dokumencie przed grywalnym `<video>`, `pauseResolved {outcome: paused}`, przez ostatnie 5 s nic nie gra. DW-72 zostaje otwarty.

**`check-netflix-dpad.ps1`: kod 1, ale bez regresji.** Porównanie `summary.problems` według DW-96: skrypt i bundle z `baseline_revision` (`49cf19d`, publikacja poza repo) dają identyczną listę 8 problemów w `netflix-dpad-evidence-20261101-064350`. Wszystkie dotyczą karuzeli rzędu 0 i powrotu ringu na kartę w krokach 5-7 (rodzina DW-95), a ten wpis nie zmienia silnika fokusu. To inny zestaw niż znane 5 problemów z 7.14, ale ten sam na `baseline_revision`, więc zależy od stanu konta, a nie od tego wpisu. Kroki 13 i 14 na kodzie wpisu nie mają problemów: wznowienie przez `video.play()` bez klawisza i jeden `pauseResolved {outcome: timeout}` po zajętej stronie. `-EpisodePrompts` nie był uruchamiany, więc zmieniony `Assert-PromptEnd` nie ma żywego przebiegu.

**Mutanty (każdy plik przywrócony, potem pełny build i testy jak wyżej).**

| Mutant | Testy | Żywy przebieg |
|---|---|---|
| (1) `mute` i `minimize` wypuszczone od razu w `BeginLeave` | 45 testów Core oblewa, m.in. `OrchestratorForegroundTests`, `OrchestratorLeaveTests`, `OrchestratorLifecycleTests` | nie dotyczy (plan wymaga testu) |
| (2) `IsHardBlocked` bez `_leaves` | oblewa `Observation_while_a_leave_waits_is_not_evaluated_and_is_reported_after_it_ends` | nie dotyczy |
| (3) `PageSessionReady` przed `hello` | oblewa 5 testów `Document_*`, m.in. `Document_replaced_reports_a_ready_session_only_after_the_hello_of_the_new_document` | nie dotyczy |
| (4) OK na pauzie przez `Space` | oblewa 3 testy `watch-keys` i 1 `bundle.dom` | kod 1, `netflix-pause-evidence-20261101-062245`: 3 razy `resume: trustedKeyDispatched +1` |

**Obejrzane.** `shell.png` i `reload.png`: shell z kafelkiem kontroli. `paused-player.png`: odtwarzacz na stojącej klatce z planszą kategorii wiekowej. Zrzuty mają lewą górną ćwiartkę ekranu przy skali 200% (DW-76). O pauzie decydują `video.paused` i `t`, a nie zrzut.

**Nie dotyczy tutaj, należy do odbioru epiki na UM760:** prawdziwe uśpienie (tu syntetyczne wybudzenie), fizyczny Alt+Tab (tu tylko testy i `check-browserhost-action`), TV i słuch: czy dźwięk nie przebija się w chwili między startem wideo a trzymaniem.

**Weryfikacja końcowa koordynatora, po poprawkach z przeglądu (ran on UM760: `MEDIASTATION`, `F7BSI`, `EliteMini Series`, 2026-11-01, świeża publikacja z końcowego kodu produktu).** `foreground.lock` nie istniał, `MediaStation-PauseMeasure` w stanie `Ready`. Ścieżki względem `%LOCALAPPDATA%\MediaStation\logs`.

| Polecenie | Wynik |
|---|---|
| `dotnet build MediaStation.slnx -c Release` | kod 0, 0 ostrzeżeń, 0 błędów |
| `dotnet test MediaStation.slnx -c Release --no-build` | kod 0; 2257 przechodzi, 0 pominiętych; powtórzone po cofnięciu mutanta |
| `cd web; npm run typecheck; npm test; npm run build:page` | kod 0; 32 pliki, 1240 testów |
| `tools/check-netflix-pause.ps1 -SelfTest` | kod 0, 38 przypadków |
| `dotnet publish src/MediaStation.App -c Release -r win-x64 --self-contained` | kod 0 |
| `tools/check-netflix-pause.ps1` | pierwszy przebieg kod 1 (`netflix-pause-evidence-20261101-071414`, opis w Plan Change Log); po poprawce narzędzia kod 0, PASS, `netflix-pause-evidence-20261101-071615`, `problems` puste |
| `tools/check-browserhost-action.ps1` | kod 0, PASS, `browserhost-action-evidence-20261101-071752` |
| `tools/check-browserhost-e2e.ps1` | kod 0, 5 faz, 11 pass, 0 fail, 0 skipped, `browserhost-e2e-20261101-071815` |
| `tools/check-browserhost-reload.ps1` (poza listą planu) | kod 0, PASS, `browserhost-reload-evidence-20261101-072126` |
| `tools/check-netflix-dpad.ps1` (poza listą planu) | kod 1, `netflix-dpad-evidence-20261101-072538`: te same 8 problemów co na `baseline_revision` i dziewiąty, `login: no pageScreen error within 25 s` |

**Dziewiąty problem `check-netflix-dpad`.** Końcowy krok logowania: po wyczyszczeniu cookies kopii profilu log ma `pageHello`, `pageSessionReady`, `pageScreen {name: profiles}`, a nie ekran logowania. Aplikacja była wtedy w `Foreground`, więc żadne `pause` nie poszło, a przebiegi 063307 i 064350 tego kroku nie oblały. Wniosek: stan strony Netflixa po wyczyszczeniu cookies, nie ta zmiana. Jedna próbka; krok nie był powtarzany, żeby nie obciążać konta. Kroki 13 i 14 bez problemów.

**Mutant po poprawkach.** Bez `ReportSessionReady` po `hello`: oblewają 4 testy `BrowserHostTests`, m.in. `Hello_of_an_ordinary_navigation_reports_a_ready_session_each_time`; plik przywrócony. Mutantów z tabeli wyżej nie powtarzano; (3) dotyczy teraz tego samego miejsca co ten mutant.

**Obejrzane.** `netflix-pause-evidence-20261101-071615\paused-player.png`: odtwarzacz na stojącej klatce z planszą kategorii wiekowej. `shell.png`: shell z kafelkiem kontroli i kropką tła na zakładce Video. Przebieg końcowy: krok 8 ma 24 próbki z wideo w ukrytym oknie, z tego 2 grające, a ostatnie 5 s stoi.

Audyt macierzy: każdy wiersz ma test w `OrchestratorLeaveTests`, `OrchestratorForegroundTests`, `BrowserHostTests.Pause`, `BrowserHostTests.DocumentReload`, `CoreMessageContractTests`, `ConfigValidationTests`, `pause.test.ts`, `runtime.test.ts`, `watch-keys.test.ts` albo `watch-prompts.test.ts`, a wszystkie przeszły w powyższym przebiegu.

**Weryfikacja po przeglądzie uzupełniającym (ran on UM760: `MEDIASTATION`, `F7BSI`, `EliteMini Series`, 2026-11-01, świeża publikacja z końcowego kodu).** `foreground.lock` nie istniał, `MediaStation-PauseMeasure` w stanie `Ready`. Ścieżki względem `%LOCALAPPDATA%\MediaStation\logs`.

| Polecenie | Wynik |
|---|---|
| `cd web; npm ci; npm run contracts:generate` | kod 0 |
| `dotnet build MediaStation.slnx -c Release` | kod 0, 0 ostrzeżeń, 0 błędów |
| `dotnet test MediaStation.slnx -c Release --no-build` | kod 0; 2260 przechodzi, 0 pominiętych |
| `cd web; npm run typecheck; npm test; npm run build:page` | kod 0; 32 pliki, 1254 testy |
| `tools/check-netflix-pause.ps1 -SelfTest` | kod 0, 53 przypadki |
| `dotnet publish src/MediaStation.App -c Release -r win-x64 --self-contained` | kod 0 |
| `tools/check-netflix-pause.ps1` | kod 0, PASS, `netflix-pause-evidence-20261101-081315`, kafelek 1, `problems` puste |
| `tools/check-browserhost-action.ps1` | kod 0, PASS, `browserhost-action-evidence-20261101-081601` |
| `tools/check-browserhost-e2e.ps1` | kod 0, 5 faz, 11 pass, 0 fail, 0 skipped, `browserhost-e2e-20261101-081625` |
| `tools/check-browserhost-reload.ps1` (poza listą planu) | kod 0, PASS, `browserhost-reload-evidence-20261101-081935` |

`tools/check-netflix-dpad.ps1` nie był powtarzany: jest spoza listy planu, powtórka obciąża prawdziwe konto, a ten przebieg zmienia w produkcie tylko gałąź `AbortError` w driverze, kolejność `arm` i aktywację tuż po minimalizacji tego samego okna. Regresja jest więc mało prawdopodobna, ale tym narzędziem niesprawdzona.

**Przebieg 081315.**

- Krok 5, kolejne OK: `Space` zatrzymał wideo (`trustedKeyDispatched` +1), a następne OK je wznowiło (`t` z 111,18 na 111,75, klawiszy +0).
- Kroki 7 i 8, po końcu trzymania: 45 s próbek, pierwsze wideo po 2,1 s i 2,8 s, a 2 próbki grające w każdym kroku, potem w ostatnich 5 s po 10 próbek na pauzie przy stałym `t`.
- Krok 8b, powrót w czekaniu: `minimize` na pozycji 10, `activate` na 15, `iconic` fałszywe, okno na wierzchu, brak drugiego `foreground>background`, `timeouts` 0. Po zwolnieniu wątku wideo stoi, a OK je wznawia bez klawisza.
- Log: 2 ostrzeżenia, `appIconMissing` i jeden `pauseResolved {outcome: timeout}` z kroku 6. Błędów 0, wyjście 0.
- Konto: pozycja wróciła z dokładnością 0 s, przycisk końca odcinka nie wystąpił.

**Mutanty tego przebiegu (każdy plik przywrócony, potem pełny build i testy jak wyżej).**

| Mutant | Testy | Żywy przebieg |
|---|---|---|
| (1) `mute` i `minimize` wypuszczone od razu w `BeginLeave` | oblewa 57 testów Orchestratora | nie dotyczy |
| (2) `IsHardBlocked` bez `_leaves` | oblewa 1 test | nie dotyczy |
| (4) OK na pauzie przez `Space` | oblewają 4 testy `watch-keys` | nie powtarzany; kod 1 w `netflix-pause-evidence-20261101-062245` |
| (5) `Activate` bez czekania na minimalizację | oblewają 3 testy `WindowCommandExecutorTests` | kod 1, `netflix-pause-evidence-20261101-080946`: `the window is minimized` |
| (6) `AbortError` też daje `Space` | oblewa 1 test `watch-keys` | nie dotyczy |
| (7) `arm` po `stopAll` | oblewa 1 test `pause` | nie dotyczy |
| (8) pierwszy znacznik czasu bez warunku adresu | oblewa 1 test `pause` | nie dotyczy |
| (9) `holdsPause` na surowym `location.pathname` | oblewają 2 testy `driver` | nie dotyczy |

Mutant (3) nie był powtarzany, bo ten przebieg nie zmienia `BrowserHost`; `hello` pokrywa mutant z sekcji „Mutant po poprawkach” wyżej.

**Pomiar wyścigu minimalizacji (ran on UM760).** Skrypt poza repo, okno WinForms innego procesu, 20 rund `ShowWindowAsync(SW_SHOWMINNOACTIVE)`, zaraz `IsIconic` i `SetForegroundWindow`: `IsIconic` prawdziwe od razu 0 razy, okno zminimalizowane na końcu 20 razy, minimalizacja ląduje średnio po 2,87 ms, najpóźniej po 13,62 ms. Wykonawca czeka najwyżej 10 × 50 ms.

**Obejrzane w `netflix-pause-evidence-20261101-081315`.** `return-in-wait.png`: odtwarzacz na wierzchu ze strzałką powrotu. `paused-player.png`: odtwarzacz z planszą kategorii wiekowej. `shell.png`: shell z kafelkiem kontroli i kropką tła na zakładce Video. Zrzuty mają lewą górną ćwiartkę ekranu przy skali 200% (DW-76).

**Nie dotyczy tutaj, należy do odbioru epiki na UM760:** prawdziwe uśpienie, fizyczny Alt+Tab, TV i słuch (DW-103).

## Auto Run Result

Status: built

**Podsumowanie.** Przegląd uzupełniający wpisu, który już działał, znalazł jedną realną usterkę produktu i jedną w odpowiedzi na odrzucone `play()`. Powrót na kafelek w czasie czekania na stronę zostawiał okno zminimalizowane przy kafelku w `Foreground`, bo minimalizacja jest asynchroniczna; `WindowCommandExecutor` czeka teraz na nią przed aktywacją. Przerwane `play()` nie wysyła już `Space`, który cofał pauzę użytkownika. `pause` uzbraja trzymanie także wtedy, gdy `video.pause()` rzuci. Żywa kontrola sprawdza teraz trzy nowe rzeczy: kolejne OK po wznowieniu, powrót w czekaniu i wideo po końcu 30 s trzymania.

**Zmienione pliki w tym przebiegu.**
- `src/MediaStation.App/Platform/Window/WindowCommandExecutor.cs` -- `WaitForPostedMinimize`: aktywacja czeka na wysłaną minimalizację tego samego okna.
- `web/page/drivers/netflix/driver.ts` -- `AbortError` z `play()` nie daje `Space`.
- `web/page/runtime/pause.ts` -- `arm` przed `stopAll`.
- `src/MediaStation.Core/Orchestrator/Orchestrator.{Leave,Attach}.cs` -- komentarze zgodne z zachowaniem.
- `tests/MediaStation.Core.Tests/WindowCommandExecutorTests.cs` -- sekwencja minimalizacji i aktywacji, limit czekania, inne okno.
- `tests/MediaStation.Core.Tests/Orchestrator{Attach,Startup}Tests.cs` -- nazwy i komentarze; druga adopcja sprawdza `MinimizeWindow` Netflixa.
- `web/page/drivers/netflix/{driver,watch-keys,playback}.test.ts`, `web/page/runtime/pause.test.ts` -- tabela adresów `holdsPause`, `AbortError`, wyjątek przy `pause`, warunek adresu, tytuły.
- `tools/check-netflix-pause.ps1` -- kolejne OK, krok 8b, `-ReloadWatchSeconds` 45, 53 przypadki `-SelfTest`.
- `architecture-mediastation.md`, `.memlog.md` -- AD-10, AD-14, jeden wpis.
- `deferred-work.md` -- bez zmian z tej sesji; zatwierdzony wpis DW-103, który orkiestrator dopisał przed przeglądem.

**Przegląd.** 43 uwagi z czterech soczewek: 14 wierszy poprawionych (11 pozycji po grupowaniu), 23 odrzucone, 4 `carried` jako poprawione w poprzednim przebiegu i 2 `carried` jako już odroczone. Bez `intent_gap` i `bad_plan`. Nowych pozycji `deferred` brak.

Odrzucone, z powodem z Review Triage Log:
- Brak `pauseResolved` po nowej decyzji: carried, sama decyzja jest w logu.
- Późne `pause` tylko jako `staleAnswer`: carried, wpisy hosta zostają w logu.
- Mysz i surowa spacja w trzymaniu, dwa wiersze: carried, najwyżej 30 s, a pilot ma OK.
- Zegar 30 s od pierwszego wideo: odliczanie trwa 5-10 s, a śledzenie elementu to nowy stan.
- `pause` na każdym wideo, a OK na pierwszym, dwa wiersze: kilka `<video>` nie zostało zaobserwowane.
- `mute` czeka na niewysłane `pause`: tak każe macierz.
- Gałąź wybudzenia bez `HideCommands` (`false`): te same komendy.
- Wyściółka testów: carried, bez nazwanej szkody.
- Dwa `MinimizeWindow` przy Home w czekaniu: operacja idempotentna.
- OK na wideo z `readyState < 2`: warunek wyznacza macierz.
- `<video>` obecne, a start po ponad 30 s: pierwsza próbka ma już `readyState` 4.
- Przejęcie korelacji, dwa wiersze: zapisane, a czekanie ogranicza termin.
- `pause` po `hello` po kompensacji: nieszkodliwe, zakaz dotyczy kroku kompensacji.
- OK na grającym po opuszczeniu (`false`): zmierzone, działa.
- Pomocnicze testów ukrywają czekanie: czekanie ma własne testy.
- `fakeVideo.pause` synchroniczne (`false`): prawdziwe `pause()` też.
- Łagodna ocena żywa: zapisana, a werdykt mówi o braku dowodu.
- `foreground.lock` tylko przed przebiegiem: jak w pozostałych narzędziach.
- „Ran on UM760” poza diffem (`false`): stoi w Verification.
- Mutanty niepowtórzone: powtórzone teraz.

**Rekomendacja kolejnego przeglądu: nie.** To przegląd uzupełniający, a żadna poprawiona pozycja nie jest wysoka. Poprawione pozycje po grupowaniu: 0 wysokich, 2 średnie, 9 niskich.

**Weryfikacja.** Tabela „Weryfikacja po przeglądzie uzupełniającym” wyżej: wszystkie polecenia z planu mają kod 0.

**Ryzyka.**
- Czekanie na minimalizację blokuje wątek WindowManagera najwyżej na 500 ms, ale tylko przy aktywacji tuż po minimalizacji tego samego okna, a pomiar dał najwyżej 14 ms.
- Dwa czekające opuszczenia i powrót do pierwszego w tej samej partii nie czekają, bo wykonawca pamięta jedno okno. Wymaga dwóch adopcji i OK w ciągu 500 ms.
- Wideo w ukrytym oknie rusza na chwilę, zanim trzymanie je zatrzyma (2 próbki co 0,5 s). Dźwięk w tej chwili nie był mierzony.
- `<video>`, które istnieje, a odtwarzacz uruchomi je ponad 30 s później, oraz następny odcinek po ponad 30 s nie są trzymane.
- Przez 30 s od pierwszego wideo mysz i surowa spacja nie wznowią odtwarzania; wznawia OK.
- DW-103 otwarty: prawdziwe uśpienie, Alt+Tab, adopcja grającej przeglądarki, Back po terminie, zerwane CDP, odliczanie, Home tuż po OK na karcie, dźwięk na TV.
- DW-72 otwarty. `check-browserhost-cdp-reset.ps1` wymaga podniesienia uprawnień i nie był uruchamiany, a `-EpisodePrompts` i `check-netflix-dpad.ps1` nie były powtarzane w tym przebiegu.

