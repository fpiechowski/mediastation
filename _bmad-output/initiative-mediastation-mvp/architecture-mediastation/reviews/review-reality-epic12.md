---
title: 'Review: update spine MediaStation MVP 2026-11-11 (reality check po epic-netflix-stabilization)'
target: ../architecture-mediastation.md
decision-log: ../.memlog.md
inputs:
  - git diff --word-diff=plain spine'u (niezacommitowany, `updated: 2026-11-11`)
  - ../../tickets/epic-netflix-stabilization/epic-netflix-stabilization-um760-acceptance.md (J5, S29c, S29d, S31b, S42, D1)
  - ../../tickets/epic-netflix-stabilization/tickets/story-pilotem-dochodze-na-odtwarzaczu-netflixa-do-napisow-i-jezyka-plan.md (12.9)
  - ../../tickets/epic-netflix-stabilization/tickets/bug-panel-dzwieku-i-napisow-ktorego-netflix-nie-zamkna-wraca-z-r-plan.md (12.14)
  - ../../deferred-work.md (DW-175, DW-176, DW-188–DW-192, DW-207, DW-216)
  - '%LOCALAPPDATA%\MediaStation\logs\mediastation-2026-11-11.jsonl (tylko odczyt, okno S29d 13:03:28–13:03:32Z)'
date: 2026-11-11
machine: 'UM760 (host MEDIASTATION, board F7BSI, model EliteMini Series)'
lenses: [reality-check]
scope: 'AD-6 (panel, onPause, inset, kursor), AD-7 (panel, onPause, poziomy Dropped, Back „Kierunek” DW-192), AD-10 (odsyłacze), AD-13 (hotfix, smoke 12.10), AD-14 („Okno adopcji”, „Wejście w Failed”, „Ślad”), Consistency Conventions („Zmiana AD w budowie”)'
---

# Review: update spine'u 2026-11-11 (reality check epiki 12)

Maszyna: review powstał na **UM760** (`MEDIASTATION` / `F7BSI` / `EliteMini Series`). Spine nie był edytowany. Nie uruchamiano aplikacji, Edge, `tools/check-*` ani niczego na koncie Netflix; jedyny odczyt poza repo to log MediaStation z 2026-11-11 (okno wiersza S29d).

Soczewka: każde twierdzenie zmienionego tekstu o kodzie, kontraktach, logach, kontrolach i pomiarach ma się zgadzać z repo i dowodami dziś. Update nie wprowadza nowej biblioteki ani wersji, więc sieć nie była potrzebna.

## Werdykt

**Accept with fixes.** Opis kodu 12.9, 12.12 i 12.14 jest w większości wierny: sygnatury czterech komend z `adoptionPending`, `PageDropReasons.AdoptionPending`, poziomy hosta i pętli, miejsca ustawiania i zdejmowania flagi, `panel` w `PageActionTarget`, `onPause`, wariant `inset` i kursor bez zdarzeń niezaufanych zgadzają się z kodem co do linii. Przed przekazaniem dalej trzeba jednak poprawić jedną rzecz wysokiej wagi. Kierunek DW-192 (AD-7 „Kierunek”, AD-14 „Luki → Back”) zakłada, że Back w oknie adopcji kończy się nieudanym dostarczeniem. Jedyny żywy przypadek (S29d) pokazuje coś innego: Back został **dostarczony po terminie**, a nie odrzucony. Wybrany Event go nie obejmie, a uzasadnienie „`backTimeout` zostaje `warn`, bo strona przyjęła i nie odpowiedziała” jest dla S29d nieprawdziwe. Do tego cztery poprawki średniej wagi: zdania w czasie teraźniejszym o `warn` przy wejściu w `Failed`, niepełna lista przyczyn bez `warn`, `focus()` odtwarzacza sprzeczny z „Fokus DOM pola” i nieprawdziwe „host odrzuca pola” w AD-13.

Liczby: 55 sprawdzonych twierdzeń; 40 potwierdzonych, 10 częściowo błędnych, 4 błędne, 1 nieweryfikowalne (za mocne).

## Tabela twierdzeń

Linie spine'u według pliku po zmianie. Statusy: **potwierdzone**, **częściowo** (rdzeń prawdziwy, fragment błędny albo niepełny), **błędne**, **nieweryfikowalne**.

| # | Miejsce w spine | Twierdzenie | Status | Dowód |
| --- | --- | --- | --- | --- |
| 1 | AD-6, l. 159 | `focus.set(el \| null, rows?, ring?)`, `ring` = `outset` domyślnie albo `inset` | potwierdzone | `web/page/runtime/focus.ts:17,56,125` |
| 2 | AD-6 l. 159, AD-7 l. 197 | lista `PageActionTarget` z `panel` przed `other`, w tej kolejności | potwierdzone | `src/MediaStation.Core/Contracts/PageMessages.cs:456-499` |
| 3 | AD-6 l. 159 | `panel`: otwarcie panelu albo klik jego pozycji | potwierdzone | `PageMessages.cs:494`; `web/page/drivers/netflix/driver.ts:655,661,680-682` |
| 4 | AD-6 l. 159 | nowa wartość listy wymaga wydania Core (nieznany `target` jest odrzucany) | potwierdzone | `PageMessages.cs:238-253` (ścisły enum → `payload`); `BrowserHost.PageMessages.cs:178,312-317` (`warn pageMessageRejected`) |
| 5 | AD-6 l. 159, AD-7 l. 210 | `onPause(api)` po `pause`, przed zatrzymaniem wideo | potwierdzone | `web/page/runtime/runtime.ts:167-174`; `web/page/runtime/driver.ts:51-52` |
| 6 | AD-6 l. 159 | wyjątek `onPause` tylko w konsoli strony jako `[MediaStation] onPause: <name>`, `pauseResult` zawsze | potwierdzone | `runtime.ts:170-173`; host nie czyta konsoli (`CdpSession.cs:40`, brak `consoleAPICalled` w `src/MediaStation.App`) |
| 7 | AD-6 l. 171 | zdarzenie `isTrusted: false` nie pokazuje kursora | potwierdzone | `web/page/runtime/idle-cursor.ts:29-48` (`wake` i `moved`) |
| 8 | AD-6 l. 173 | `inset` według tokenu `focus-ring-injected-inset`; ten sam element w innym wariancie przemalowany | potwierdzone | `focus.ts:13-19,127-133`; `ux-mediastation/DESIGN.md:147-154`; test zgodności `focus.test.ts:44-49` |
| 9 | AD-6 l. 173 | wariantu `inset` używa driver na pozycjach panelu | potwierdzone | `driver.ts:544-546` (`focus.set(item, undefined, 'inset')`) |
| 10 | AD-6 l. 177 | Back na `watch` z otwartym panelem zamyka panel i daje `true` bez `history.back()` | częściowo | `driver.ts:1077-1090`: przy nakładce panel się zamyka, a Back idzie dalej do `history.back()` (W6); wyjątek nie jest w tekście |
| 11 | AD-6 l. 178 | `up` nic nie robi, `down` otwiera panel; do 12.9 `down` też nic | potwierdzone | `driver.ts:702-716,942-943`; poprzedni tekst w diffie |
| 12 | AD-6 l. 179 | dół otwiera panel także przy widocznym przycisku, góra nic | potwierdzone | `driver.ts:908-918` (`panelAction` przed `syncPrompt`) |
| 13 | AD-6 l. 180 | „Do odtwarzacza driver mówi wyłącznie niezaufanymi zdarzeniami DOM”: `click()` przycisku, przy schowanych kontrolkach `pointermove`+`mousemove`, klik w tiku, `click()` pozycji, zdarzenia opuszczenia przy Back | częściowo | zdarzenia i kolejność zgodne: `driver.ts:73,86-87,564-577,624-661,681,590-598,745-751`. Ale driver woła też `focus({ preventScroll: true })` na `[data-uia="player"]` (`driver.ts:583,596`, z 12.9: `9718fc7`, `d4daa0f`) i przewija `ul.scrollTop` (`driver.ts:547-552`), a poza panelem `watch` dalej idzie zaufanymi klawiszami (`driver.ts:942-945`) |
| 14 | AD-6 l. 180 | bez nowego zaufanego klawisza i bez metody CDP | potwierdzone | `git show --stat 9718fc7` (bez plików `BrowserHost.*`); `BrowserHost.TrustedKeys.cs` ostatnio w `19086a8` (7.13) |
| 15 | AD-6 l. 180 | „handlery Netflixa nie czytają `isTrusted` (pomiar 12.9)” | nieweryfikowalne | plan 12.9 l. 156: „płytki odczyt: nie widać funkcji, które wołają”. Zmierzone było działanie niezaufanych zdarzeń (plan 12.9 l. 147-154), nie brak odczytu `isTrusted` |
| 16 | AD-6 l. 180 | odbiór J5 potwierdził wybór napisów niezaufanym kliknięciem | potwierdzone | acceptance, wyniki J5.2 i J5.3 (Polish → Polish (CC), DW-181 potwierdzone) |
| 17 | AD-6 l. 180 | `actionResult` `panel` przy otwarciu i OK na pozycji, `ring` albo `none` przy ruchu, „oba potwierdzone na żywo w J5” | częściowo | `panel` na żywo w J5.1, J5.2, J5.5, J5.10, `ring` w J5.2; `none` nie ma w żadnym wierszu J5 (tylko Vitest, `watch-panel.test.ts`) |
| 18 | AD-6 l. 180 | pierwszeństwo: nakładka, panel, przycisk pominięcia, oglądanie (W6) | częściowo | nakładka > panel (`driver.ts:705-708,740-743`) i panel > przycisk (`driver.ts:908-910,459-462`) zgodne; przycisk jest jednak przed nakładką (`driver.ts:914-921`, tik `driver.ts:1062`), więc łańcuch nie jest przechodni |
| 19 | AD-6 l. 180 | `onPause` zamyka panel (W8) | potwierdzone | `driver.ts:1110-1116` (`giveUpOpening`, `closePanel`, `dropPanelRing`) |
| 20 | AD-6 l. 180 | panel zamknięty przez driver, a pozostawiony w DOM, nie jest otwarty; jedna powtórka zdarzeń opuszczenia na widocznej stronie; potem klawisze i Back jak poza panelem; wraca tylko `down` [12.14] | potwierdzone | `driver.ts:488-505,723-735,639-648`; plan 12.14 l. 35, AC1-AC5 |
| 21 | AD-7 l. 197 | `pageActionDropped` na `warn`, w oknie adopcji „brak strony” na `info` z `reason: adoptionPending` | potwierdzone | `src/MediaStation.App/Hosts/Browser/BrowserHost.Transport.cs:354-366` |
| 22 | AD-7 l. 210 | `onPause` przed zatrzymaniem wideo, wyjątek nie zatrzymuje odpowiedzi | potwierdzone | jak 5 i 6 |
| 23 | AD-7 l. 244 | `SendPageBack(cmdId, appId, adoptionPending)` | potwierdzone | `src/MediaStation.Core/Contracts/AppCommands.cs:52`; `Orchestrator.Home.cs:74` |
| 24 | AD-7 l. 246 | `pageBackDropped` na `warn`, w oknie adopcji `info` z `reason: adoptionPending`, bez Eventu | potwierdzone | `BrowserHost.Transport.cs:206-234` |
| 25 | AD-7 l. 246; AD-14 l. 548 | Kierunek DW-192: Event `PageBackDropped` przy nieudanym dostarczeniu; „`backTimeout` zostaje `warn`, bo strona przyjęła i nie odpowiedziała”; „Do tej budowy Back w oknie adopcji daje `warn backTimeout`” (czyli budowa to usunie) | **błędne** | log S29d (`mediastation-2026-11-11.jsonl`): `action back` 13:03:30.875Z, `warn backTimeout` 13:03:31.391Z, `pageNavigated {adoption}` 13:03:31.762Z, **`pageBackDelivered` 13:03:31.790Z**, `pageHello` 13:03:31.824Z, `backResolved {staleAnswer}` 13:03:31.830Z; żadnego `pageBackDropped`. W chwili terminu host nie miał jeszcze wyniku dostarczenia (`evaluate` czekał na nawigację adopcji, jak w AD-7 „Kiedy działa”), więc ani „strona przyjęła”, ani „nieudane dostarczenie” |
| 26 | AD-7 l. 246 | `warn backTimeout` dozwolony w R4 epic-netflix-stabilization | potwierdzone | acceptance: wiersz S29d (R4), kryterium l. 165, D1; DW-192 Update (Sofia) |
| 27 | AD-7 l. 261 | `pagePrepareCloseDropped` na `info` przy `appFailed` (każdy powód) albo `adoptionPending` przy „brak strony”, z `reason: adoptionPending` w Evencie | potwierdzone | `BrowserHost.Transport.cs:276-314` |
| 28 | AD-10 l. 370 | „Każde wejście w `Failed` ma w logu `warn`” (czas teraźniejszy) | **błędne** (dziś) | `src/MediaStation.App/Orchestrator/OrchestratorLoop.cs:168` (`appStateChanged` zawsze `Info`); log S31b: `{"level":"info",…"appStateChanged",…"to":"failed","cause":"ProcessExited"}`; timeouty `Starting`/`Stopping` bez wpisu (`Orchestrator.Timers.cs:48-65`) |
| 29 | AD-10 l. 403 | do `PageSessionReady` komenda, która nie zastała strony, daje `info` z `reason: adoptionPending` | potwierdzone (luka DW-191 nazwana osobno) | `Orchestrator.Attach.cs:120`; `Orchestrator.Leave.cs:156`; `BrowserHost.Transport.cs:351-352` |
| 30 | AD-13 l. 484 | „komunikaty, pola i wartości zamkniętych list … muszą być znane Core, bo inaczej host je odrzuca (`pageMessageRejected` na `warn`)” | częściowo | nieznany `type` → `Rejected("type")` (`PageMessages.cs:134-137`), nieznana wartość enum → `payload` (`PageMessages.cs:240`): odrzucone. Nowe **pole** jest ignorowane po cichu: `ContractJson.cs:22-23` („Dodatkowe pola koperty i payloadu nadal są ignorowane”), `ContractJson.cs:41-53` bez `UnmappedMemberHandling.Disallow` |
| 31 | AD-13 l. 506 | przebieg `unexpectedScreen`/`errorScreen` nie wysłał OK na ostatnim ekranie | potwierdzone | `src/MediaStation.Core/Smoke/SmokeFlow.cs:450-451,462-465,498-499` |
| 32 | AD-13 l. 506 | problem podaje cele OK wizyty przed `lastScreen`, a bez `lastScreen` w logu żadnych | częściowo | `tools/check-smoke.ps1:269-304,410-418`; brak celów (i brak tego wpisu) także bez wizyty przed `lastScreen` (`$k -eq 0`, l. 295) i bez żadnego `pageScreen` (l. 302) |
| 33 | AD-14 l. 533 | `SendPagePause(cmdId, appId, adoptionPending)`; `pagePauseDropped` `warn`/`info`; Event z tym samym powodem | potwierdzone | `AppCommands.cs:62`; `BrowserHost.Transport.cs:240-270` |
| 34 | AD-14 l. 535 | `pauseResolved {dropped, reason: adoptionPending}` na `info` | potwierdzone | `OrchestratorLoop.cs:196-204` |
| 35 | AD-14 l. 537 | `SendPagePrepareClose(cmdId, appId, appFailed, adoptionPending)`, oba ze stanu przed `Stopping`, `appFailed` wygrywa | potwierdzone | `Orchestrator.Stop.cs:51-61`; `Orchestrator.Close.cs:25-27` |
| 36 | AD-14 l. 540 | poprawka: `processExited` jest `info` | potwierdzone | `BrowserHost.Stop.cs:41-45` |
| 37 | AD-14 l. 540 | „awaria ma już własny wpis: `appStateChanged` do `failed` na `warn`” | **błędne** (dziś) | jak 28; S31b w odbiorze przeszedł właśnie dlatego, że ten wpis jest `info` |
| 38 | AD-14 l. 540 | drugi wyjątek: `closeResolved {dropped, reason: adoptionPending}` na `info` | potwierdzone | `OrchestratorLoop.cs:227` |
| 39 | AD-14 l. 542 | flaga Orchestratora; `OnAdopt` dla `web`; zdejmują ją `PageSessionReady` w każdym stanie (`hello`, pytanie adopcji, reconnect), decyzja o stopie, `EnterFailed` | potwierdzone | `Orchestrator.cs:369`; `Orchestrator.Attach.cs:120`; `Orchestrator.Leave.cs:148-157`; `Orchestrator.Stop.cs:53-55`; `Orchestrator.Failures.cs:115`; źródła `PageSessionReady`: `BrowserHost.Reconnect.cs:151,200-208`, `BrowserHost.PageMessages.cs:196`, `BrowserHost.Probe.cs:333,349` |
| 40 | AD-14 l. 543 | cztery komendy z wymaganym polem bez wartości domyślnej; nadawcy jawni; `false` w pauzie po gotowości i w `SmokeFlow` | potwierdzone | `AppCommands.cs:42,52,62,75-79`; `Orchestrator.Home.cs:33,74`; `Orchestrator.Leave.cs:29,164`; `Orchestrator.Close.cs:27`; `SmokeFlow.cs:573,652,719`; `CoreMessageContractTests.cs:674-682,1108-1114` |
| 41 | AD-14 l. 544 | zbiór „brak strony” (`noSession`, `noChannel`, `noRuntime`, `sendFailed`), stała w Core, Eventy z tym powodem, reszta `warn`, poziom z komendy | potwierdzone | `BrowserHost.Transport.cs:19-26,218-227,252-263,296-307,351-366`; `AppCommands.cs:81-91` |
| 42 | AD-14 l. 545 | pętla rozpoznaje po `reason`; `PauseResolved`/`CloseResolved` bez osobnego pola | potwierdzone | `OrchestratorLoop.cs:196,227`; `Orchestrator.cs:81,105` |
| 43 | AD-14 l. 546 | brak `hello` dalej daje `CdpLost`, `warn cdpLost`, `Failed`, a `Failed` zdejmuje flagę | potwierdzone | `BrowserHost.Document.cs:173-180`; `BrowserHost.Reconnect.cs:173-180`; `Orchestrator.Failures.cs:80-95,115` |
| 44 | AD-14 l. 549 | DW-190: `cdpConnectTimeout`, `cdpReconnectTimeout`, `windowResultTimeout` (DW-49) | potwierdzone | `src/MediaStation.Core/Config/Settings.cs`, `Orchestrator.Foreground.cs` (nazwy istnieją) |
| 45 | AD-14 l. 550 | DW-191: start przejmujący sesję adopcji to `startReusedAdopted` | potwierdzone | `BrowserHost.Probe.cs:50` |
| 46 | AD-14 l. 551 | DW-216: dziś wpis pod flagą gubi prawdziwy wynik; `closeResolved {dropped, cdpLost}` w oknie `warn`; `noSession` zostaje, „bo śmierć procesu ma własny `warn`” | częściowo | stan dziś zgodny: `BrowserHost.Transport.cs:221,255,299,359`; `Orchestrator.Failures.cs:87-90`; `OrchestratorLoop.cs:227-230`. „Śmierć procesu ma własny `warn`” będzie prawdą dopiero po budowie DW-175 (dziś `info`, jak 28) |
| 47 | AD-14 l. 552 | `ProcessExited` w `Starting`/`Foreground`/`Background` daje `Failed` | potwierdzone | `Orchestrator.Failures.cs:69-71` |
| 48 | AD-14 l. 552 | do budowy wpis jest `info`, nagła śmierć procesu nie ma `warn` | potwierdzone | `OrchestratorLoop.cs:168`; `BrowserHost.Stop.cs:41`; S31b |
| 49 | AD-14 l. 552 | przyczyny z własnym `warn`: `cdpLost`, `commandFailed`, `pageMessageRejected`; jedynym `warn` bez nich jest śmierć procesu | częściowo | zgodne: `BrowserHost.Document.cs:173`, `BrowserHost.Reconnect.cs:173`, `OrchestratorLoop.cs:250`, `BrowserHost.PageMessages.cs:326`. Brakuje `cdpUnavailable` (własny `warn` `CdpLost` z sondy adopcji, `BrowserHost.Probe.cs:421-422`) i timeoutów `Starting`/`Stopping` (`cause: TimerElapsed`, `Orchestrator.Timers.cs:48-65`), które dziś też nie mają żadnego `warn` |
| 50 | AD-14 l. 552 | `processExited` hosta zostaje `info` z `exitCode` | potwierdzone | `BrowserHost.Stop.cs:41-45` |
| 51 | AD-14 l. 552 | np. `tools/check-browserhost-restart.ps1`, krok P7, celowo wywołuje `Failed` | potwierdzone (uwaga) | P7: l. 30-33, 492-503. `Failed` dają też P1, P2 i P4 (`PageVersionRejected`, l. 15-23, 297-308, 404), a lista dozwolonych `warn` (l. 35, 531-533) zna tylko `appIconMissing` i `pageMessageRejected {version}` |
| 52 | AD-14 l. 552 | wyjście z `Failed` przez AppMenu nie daje `warn` | częściowo | `closeResolved {timeout}` z `Failed` zostaje `warn` (`OrchestratorLoop.cs:228`; sam spine l. 540: „`timeout` zostaje `warn` zawsze”) |
| 53 | Conventions l. 639 | poprawka AD „w tym samym commicie co kod … jak w 12.3 i 12.7”, wpis `event` w `.memlog.md` | częściowo | 12.7: `86934c4` (kod + spine) zgodne; 12.3: spine w `ea48081` (docs), kod w `06309e1`, czyli osobny commit w gałęzi ticketu; wpisy `event`: `.memlog.md:237-238` zgodne |
| 54 | Conventions l. 637-641 | retro A5/L2, F4.2 | potwierdzone | `epic-netflix-stabilization-retrospective.md:94,256,302` |
| 55 | AD-6 l. 168 (tekst niezmieniony, ale unieważniony przez opisany kod 12.9) | „Jedyne `focus()` w produkcie to OK na polu z ringiem” | **błędne** od 12.9 | `driver.ts:583,596` (`focus({ preventScroll: true })` odtwarzacza po zamknięciu panelu); plan 12.9 l. 286 (łatka edge 3) |

## Findings

### Critical

Brak.

### High

**H1. Kierunek DW-192 nie obejmuje jedynego żywego przypadku (AD-7 l. 246, AD-14 l. 548).**
Spine wybiera Event `PageBackDropped` przy nieudanym dostarczeniu `back` i pisze, że „`backTimeout` zostaje `warn`, bo strona przyjęła i nie odpowiedziała”, a „do tej budowy Back w oknie adopcji daje `warn backTimeout`”. Czytelnik wnioskuje, że po epic-deploy-resilience to ostrzeżenie zniknie. Log S29d mówi co innego. Back z 13:03:30.875Z nie został odrzucony: `pageBackDelivered` przyszedł o 13:03:31.790Z, 399 ms **po** `warn backTimeout` (13:03:31.391Z), gdy `evaluate` doczekał końca nawigacji adopcji (`pageNavigated` 13:03:31.762Z). W chwili terminu host nie miał więc wyniku dostarczenia: strona nie „przyjęła”, a dostarczenie nie było „nieudane”. Event przy nieudanym dostarczeniu nie wystąpiłby w S29d, więc wyjątek R4 zostanie także po budowie. Odrzucona alternatywa („`PendingBack` z flagą”) została odrzucona argumentem, który do S29d nie pasuje. Własny tekst AD-7 („Kiedy działa”: `evaluate` czeka przez większość nawigacji) przewiduje, że Back w oknie adopcji zwykle trafi w czekające dostarczenie, a nie w odrzucenie. Tytuł DW-192 („host loguje niedostarczone `back` na `info`”) też nie zgadza się z S29d.
*Fix:* przepisać „Kierunek” i „Luki → Back” na podstawie S29d, wybierając jedną z dwóch dróg. (a) Zostawić Event dla prawdziwego odrzucenia (np. `noRuntime` przed nawigacją) i dopisać wprost, że Back wysłany w trakcie nawigacji adopcji jest dostarczany po terminie (S29d), więc `warn backTimeout` w tym oknie zostaje także po budowie, a R4 zachowuje wyjątek. (b) Rozszerzyć regułę: termin Back przy fladze `AdoptionPending`, **która wciąż stoi w chwili terminu** (brak `PageSessionReady`), daje `backResolved {outcome: timeout, reason: adoptionPending}` na `info`. Zarzut „info dla strony, która przyjęła i nie odpowiedziała” tu nie działa, bo żywa strona zdjęłaby flagę `PageSessionReady`. Event przy odrzuceniu może zostać obok. Poprawić też tytuł albo opis DW-192 (dowód: wiersze logu S29d powyżej).

### Medium

**M1. Czas teraźniejszy o `warn` przy wejściu w `Failed` (AD-10 l. 370, AD-14 l. 540, l. 551).**
„Każde wejście w `Failed` ma w logu `warn`” (AD-10), „awaria ma już własny wpis: `appStateChanged` do `failed` na `warn`” („Ślad” `closeResolved`) i „śmierć procesu ma własny `warn`” (DW-216) opisują regułę, która czeka na budowę. Dziś `appStateChanged` jest zawsze `info` (`OrchestratorLoop.cs:168`), a S31b odbioru przeszedł z `--forbid-level warn` właśnie dlatego. Plan odbioru albo budowa czytająca samo AD-10 założy zły stan.
*Fix:* w trzech miejscach „będzie mieć `warn` (DW-175, do zbudowania w epic-deploy-resilience; dziś `info`)”, jak już mówi koniec punktu „Wejście w `Failed`”.

**M2. Niepełna lista przyczyn bez własnego `warn` (AD-14 l. 552).**
Punkt mówi, że jedynym przypadkiem bez własnego `warn` jest nagła śmierć procesu. Timeout `Starting` i timeout `Stopping` (`Orchestrator.Timers.cs:48-65`, `cause: TimerElapsed`) też prowadzą w `Failed` bez żadnego wpisu `warn`. `CdpLost` z sondy adopcji ma własny `warn` pod nazwą `cdpUnavailable` (`BrowserHost.Probe.cs:421`), a nie `cdpLost`.
*Fix:* dopisać „timeout `Starting` albo `Stopping` też nie ma dziś `warn`” i dodać `cdpUnavailable` do listy przyczyn z własnym `warn`. Zdanie „Do tej budowy … nagła śmierć procesu nie ma żadnego `warn`” rozszerzyć o timeouty.

**M3. `focus()` odtwarzacza przeczy „Fokus DOM pola”, a „wyłącznie zdarzenia” jest za szerokie (AD-6 l. 168, l. 180).**
Od 12.9 driver woła `focus({ preventScroll: true })` na `[data-uia="player"]` przy zamknięciu panelu (`driver.ts:583,596`; łatka edge 3 przeglądu 12.9: inaczej zaufany `Space` trafiał w panel), więc „Jedyne `focus()` w produkcie to OK na polu z ringiem” jest nieprawdą. Punkt panelu mówi, że „do odtwarzacza driver mówi wyłącznie niezaufanymi zdarzeniami DOM”, a driver dodatkowo daje odtwarzaczowi fokus DOM i przewija `ul.scrollTop` listy panelu (`driver.ts:547-552`). Poza panelem `watch` dalej używa zaufanych klawiszy.
*Fix:* w „Fokus DOM pola”: „Jedyne `focus()` poza odtwarzaczem…, a odtwarzacz dostaje `focus({preventScroll: true})` po zamknięciu panelu (reguła panelu)”. W punkcie panelu: „Z panelem driver mówi wyłącznie niezaufanymi zdarzeniami DOM …; po zamknięciu oddaje fokus DOM odtwarzaczowi bez przewijania (pomiar 12.9: Netflix zostawia go na `body`), a ring w liście przewija tylko jej `ul`”.

**M4. AD-13 „Hotfix”: host nie odrzuca nowych pól (l. 484).**
Nieznany typ komunikatu i nieznana wartość zamkniętej listy dają `pageMessageRejected` na `warn`, ale dodatkowe pole koperty albo payloadu ścisły odczyt pomija po cichu (`ContractJson.cs:22-23,41-53`). Reguła „hotfix nie zmienia kontraktów” jest słuszna, tyle że uzasadnienie jest dla pól nieprawdziwe, a skutek gorszy, niż mówi tekst, bo pole po prostu nie dociera.
*Fix:* „nowy typ komunikatu albo wartość zamkniętej listy host odrzuca (`pageMessageRejected` na `warn`), a nowe pole pomija bez śladu (`ContractJson.ReadOptions`), więc żadne z nich nie dochodzi do Core”.

### Low

- **L1 (l. 180).** „oba potwierdzone na żywo w J5” stoi po „`ring` albo `none`”. Na żywo są `panel` i `ring` (J5.1, J5.2, J5.5, J5.10), `none` tylko w Vitest. *Fix:* „(`panel` i `ring` na żywo w J5.1–J5.2; `none` w testach)”.
- **L2 (l. 180).** „handlery Netflixa nie czytają `isTrusted` (pomiar 12.9)” to wniosek z płytkiego odczytu (plan 12.9 l. 156). *Fix:* „bo sonda 12.9 otworzyła i zamknęła panel samymi niezaufanymi zdarzeniami, a odbiór J5.2 potwierdził wybór pozycji”.
- **L3 (l. 180).** Łańcuch W6 „nakładka > panel > przycisk” w kodzie nie jest przechodni: przy jednoczesnej nakładce i przycisku OK klika przycisk (`driver.ts:914-921,1062`). *Fix:* „nakładka przed panelem, panel przed przyciskiem pominięcia; przycisk przed nakładką jak w 7.14”, albo DW dla UX, jeśli W6 ma obowiązywać w całości.
- **L4 (l. 177).** Reguła Back bez wyjątku nakładki: panel i nakładka naraz dają zamknięcie panelu i `history.back()` (`driver.ts:1080-1089`). *Fix:* dopisać „a przy nakładce zamyka panel i wychodzi jak bez niego (W6)”.
- **L5 (l. 506).** Smoke nie podaje celów także wtedy, gdy przed `lastScreen` nie było wizyty albo w logu nie ma żadnego `pageScreen` (`check-smoke.ps1:295,302`). *Fix:* „a bez `lastScreen` w logu albo bez wizyty przed nim żadnych”.
- **L6 (l. 552).** „Wyjście z `Failed` przez AppMenu nie daje `warn`” nie uwzględnia `closeResolved {timeout}`, które zostaje `warn` (l. 540). *Fix:* „nie daje `warn` z wejścia w `Failed` ani z odrzuconego `prepareClose`”.
- **L7 (l. 552).** W `check-browserhost-restart.ps1` `Failed` dają P1, P2, P4 i P7, a lista dozwolonych `warn` jest w l. 35 i 531-533. *Fix:* „(kroki P1, P2, P4 i P7; lista dozwolonych `warn` w l. 531-533)”.
- **L8 (l. 639).** „w tym samym commicie co kod … jak w 12.3 i 12.7” pasuje tylko do 12.7 (`86934c4`); 12.3 zmieniło spine osobnym commitem docs (`ea48081`) w gałęzi ticketu. *Fix:* „jak w 12.7 (12.3: osobny commit docs w gałęzi ticketu)” albo wymóg „w gałęzi ticketu, najlepiej w commicie kodu”.
- **L9 (poza spine).** Komentarze `BrowserHost.Transport.cs:290-291` i `OrchestratorLoop.cs:210-211` dalej wymieniają `processExited` jako własny wpis awarii, a spine to właśnie poprawił. *Fix:* dopisać do DW-217 (dryf komentarzy po 12.12).

## Co potwierdzono bez zastrzeżeń

Okno adopcji jako opis kodu 12.12 (stan, komendy, host, pętla, granica), kontrakt `onPause` w runtime, wariant `inset` z testem zgodności DESIGN, kursor bez zdarzeń niezaufanych, poziomy `pagePrepareCloseDropped` (`appFailed`, `adoptionPending`), poprawka „Śladu” co do `processExited` = `info`, smoke 12.10 (`-PreviousVisit`) i stan dziś opisany w „Lukach” DW-190, DW-191 i DW-216. Wybór napisów niezaufanym klikiem i cele `panel`/`ring` są potwierdzone na żywo w J5 (HEAD `56c6511`, UM760).
