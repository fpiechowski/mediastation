---
title: 'Orchestrator otwiera i zamyka OSK: ShowOsk, HideOsk, tryb osk i bramka Keyboard'
type: 'feature'
ticket: '3'
created: '2026-11-13'
status: 'built'
baseline_revision: '33a04c26b2378a63b2c96b8c266bbbddad25b1ad'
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
      Do wpisu 8.4 OSK otwarta z textFocus na adapter tylko-log połyka strzałki, OK i Back bez panelu, a Core nie dostaje uchwytu okna OSK po jego utworzeniu.
    evidence: |-
      Zamierzony stan przejściowy wpisu; Back nie zamyka OSK bez OskCloseRequested od panelu; oskHwnd czytany tylko przy kolejnym komunikacie. DW-226.
    location: >-
      src/MediaStation.Core/Orchestrator/Orchestrator.TextFocus.cs; Orchestrator.ManagedWindows.cs; src/MediaStation.App/Platform/Window/LogOskPort.cs
    severity: medium
  - summary: >-
      textFocus{active:false} przy otwartej OSK zostawia ją otwartą; AD-9 i EXPERIENCE nie rozstrzygają.
    evidence: |-
      Back z panelu zamknie OSK, więc to nie pułapka; do rozstrzygnięcia z UX przy 8.8 albo 8.9. DW-227.
    location: >-
      src/MediaStation.Core/Orchestrator/Orchestrator.TextFocus.cs
    severity: medium (unverified)
---

<intent-contract>

## Intent

**Problem:** Orchestrator ignoruje `Keyboard`, a fakt `textFocus` tylko zapamiętuje; nie ma rekordów `ShowOsk`/`HideOsk`, portu OSK ani trybu `osk` w Core, więc epic-osk (wpis 8.4 i dalej) nie ma na czym zbudować okna.

**Approach:** Core bez okna: rekordy kontraktu ze schematem i typami TS, port `IOskPort` z adapterem tylko-log, bramka `Keyboard` wg tabeli AD-8, otwarcie z `textFocus{active:true}` aplikacji `web` (DW-109), przekazanie Actions trybu `osk` wyłącznie do portu OSK, zamknięcie przez `Keyboard`, Home i Event `OskCloseRequested`. Pokazanie i schowanie zmieniają routing (`SetInputRouting` `osk` i powrót do trybu sprzed OSK) oraz `SetManagedWindows` z `oskHwnd`, gdy okno jest znane.

## Boundaries & Constraints

**Always:** Rekordy w Core ze schematem i typami TS (AD-16); nowe komendy fire-and-forget (bez `CommandCompleted`); `showId` rośnie z każdym pokazaniem (od 1); rekordy, logi i port bez pola na tekst (AD-9); pokazanie i schowanie nie zmienia `transitionId`, snapshotu ani stanu aplikacji; `Keyboard` obsługiwane tylko w fazie `press`; nowe komentarze po angielsku; reguła „Zmiana AD w budowie”: nowe rekordy dopisuję do list AD-7/AD-14/AD-16 w tej gałęzi ze znacznikiem `[ticket 8.3]` i `(auto)` oraz wpisem `event` w `.memlog.md`.

**Never:** okno, `Window.Show`/`Hide`/`Topmost`, WPF, `SendPageOsk`, `TextSink`, ograniczenie kursora (`clipHwnd` zostaje `null`, wpis 8.6), wysyłka `osk{active}` do strony (wpis 8.4, ponowna po `PageSessionReady` wpis 8.8), `PointerPolicy` poza `Allowed` w trybie `osk`; zmiana zachowania InputHub; `git add -A`.

## I/O & Edge-Case Matrix

| Scenariusz | Wejście / stan | Wynik | Obsługa błędu |
|------------|---------------|-------|---------------|
| Keyboard, `app` + `web` z `textFocus` | Action `Keyboard` `press`, `_textFocusApp` = aktywna aplikacja | `ShowOsk{web(appId), showId}`, `SetInputRouting` `osk` (`appType` aplikacji, `Allowed`); ślad `opened/keyboard` | — |
| Keyboard, `app` + `web` bez `textFocus` | j.w. bez faktu | brak komend; ślad `ignored/noTextFocus` | — |
| Keyboard, `app` + `moonlight`/`native` | `Foreground` z `Hwnd` | `ShowOsk{foreground(hwnd)}` + routing `osk` | `Hwnd` nieznany: brak komend, ślad `ignored/noWindow` |
| Keyboard, `shell` | `Keyboard` w trybie `shell` | brak komend i Actions; ślad `ignored/shellNoTextFocus` | — |
| Keyboard w `osk` | OSK otwarta | `HideOsk{showId}` + routing sprzed OSK; ślad `closed/keyboard` | — |
| `textFocus{true}` aplikacji `web` | `Foreground`, tryb `app`, OSK zamknięta | jak Keyboard z `textFocus`, bez Action; wynik niesie też `TextFocus` | OSK już otwarta albo aplikacja nie `Foreground`: bez `ShowOsk` |
| Actions w `osk` | strzałki `press`/`repeat`, Ok `press`/`long`, Back `press` | jedna `SendOskAction{showId, action}` na Action; brak `SendPageAction`, `SendPageBack`, Actions dla Shell | inne fazy i `Keyboard` `repeat`/`long`: brak komend |
| Home w `osk` | OSK otwarta nad aplikacją `Foreground` | `HideOsk` pierwsze, potem zwykłe Home (aplikacja → `Background`, routing `shell`, `ShowShell`), Home też do Shell; bez drugiego routingu sprzed OSK | — |
| `OskCloseRequested{showId, key}` | `showId` = bieżący | jak zamknięcie `Keyboard` (ślad `closed/back` albo `closed/done`) | `showId` inny albo OSK zamknięta: brak komend, ślad `ignored/staleShowId` |
| Wyjście z aplikacji przy otwartej OSK | `CdpLost`, `ProcessExited`, przełączenie z zewnątrz na shell, Home | `HideOsk` jako pierwsza komenda kroku, bez routingu sprzed OSK (tryb ustalił już `Route`); ślad `closed/exit` | — |
| Okno OSK znane | `IForegroundLookup.OskHwnd` ≠ 0 | `SetManagedWindows.OskHwnd` = ten uchwyt od pokazania do schowania, potem `null` | `0`: zawsze `null` |

</intent-contract>

## Code Map

- `src/MediaStation.Core/Contracts/OskCommands.cs` (nowy) -- `OskTargetKind{Web,Foreground}`, `OskTarget(Kind, AppId?, Hwnd?)` z fabrykami `Web`/`Foreground`, `ShowOsk(CmdId, Target, ShowId)`, `HideOsk(CmdId, ShowId)`, `SendOskAction(CmdId, ShowId, Action)`, `OskCloseKey{Back,Done}`, Event `OskCloseRequested(ShowId, Key)`.
- `src/MediaStation.Core/Contracts/MessageTypes.cs` -- dopisać 4 rekordy do `All` (schematy eksportuje `ContractJson.ExportSchemas()`; `OskTarget` wchodzi jako zagnieżdżony).
- `src/MediaStation.Core/Ports/Ports.cs` -- `IOskPort` (`Show`, `Hide`, `Deliver`; fire-and-forget, nie rzuca, bez Eventów).
- `src/MediaStation.Core/Orchestrator/Orchestrator.Osk.cs` (nowy, partial) -- stan OSK (`_osk`: `ShowId`, `Target`, `AppId`, tryb sprzed OSK), `OnKeyboard`, otwarcie z `textFocus`, `OnOskAction`, `CloseOsk`, `OnOskCloseRequested`, siatka bezpieczeństwa wyjść.
- `src/MediaStation.Core/Orchestrator/Orchestrator.cs` -- `Handle`: `OskCloseRequested` w `switch`, siatka po `ApplyForegroundPolicy` (przed nią dla kolejności komend nie trzeba, bo `HideOsk` wstawiamy na początek wyniku); `OrchestratorResult.Osk` (`OskTrace(Kind, ShowId?, AppId?, Reason)`); `Route` zostaje jedynym źródłem `SetInputRouting`.
- `src/MediaStation.Core/Orchestrator/Orchestrator.Home.cs` -- `OnAction`: gałąź `osk` i `Keyboard` przed obecnymi; Home w `osk` = `CloseOsk` bez routingu + `OnHome`, Action Home zawsze do Shell.
- `src/MediaStation.Core/Orchestrator/Orchestrator.TextFocus.cs` -- `OnPageTextFocus`: `active:true` aktywnej aplikacji `web` w trybie `app` otwiera OSK; `HasTextFocus` zostaje.
- `src/MediaStation.Core/Orchestrator/Orchestrator.ManagedWindows.cs` -- `WithManagedWindows`: `OskHwnd` w komendzie (tylko gdy OSK otwarta i `OskHwnd` ≠ 0), porównanie zbioru obejmuje `OskHwnd`.
- `src/MediaStation.Core/Orchestrator/ForegroundOwnerResolver.cs` -- `IForegroundLookup.OskHwnd` jako domyślna składowa interfejsu (`=> 0`), żeby istniejące atrapy się kompilowały; `Win32ForegroundLookup` bez zmian.
- `src/MediaStation.App/Orchestrator/CommandRouter.cs` -- nowy parametr `IOskPort`; `ShowOsk`/`HideOsk`/`SendOskAction` → port; konstruktor wołają `CompositionRoot.cs` (ok. l. 310), `CommandRouterTests.cs` (3×), `OrchestratorLoopTests.cs` (5×).
- `src/MediaStation.App/Platform/Window/LogOskPort.cs` (nowy, wzór `LogWindowManagerPort.cs`) -- adapter tylko-log: wpis `oskCommand {type, cmdId, showId, targetKind, appId?, hwnd?, kind?, phase?}`; nigdy tekstu.
- `src/MediaStation.App/Orchestrator/OrchestratorLoop.cs` -- loguje `result.Osk` (`oskOpened`, `oskClosed`, `oskIgnored`, `info`).
- `src/MediaStation.App/CompositionRoot.cs` -- `new LogOskPort(log)` do routera.
- Testy: `tests/MediaStation.Core.Tests/OrchestratorOskTests.cs` (nowy), `OrchestratorActionTests.cs` l. 37 i 177 (`Keyboard` w `shell` i `app`+`web` bez `textFocus` zostają zielone), `OrchestratorTextFocusTests.cs` (`textFocus{true}` ma teraz komendy: poprawić `AssertNothingButTheEntry` i oczekiwania Home/powrót), `OrchestratorTestSupport.AssertManaged` (zostaje `OskHwnd` null), `CoreMessageContractTests.cs` (obieg koperty 4 rekordów), `MessageTypesTests.cs`, `CommandRouterTests.cs`, `OrchestratorLoopTests.cs`, nowy `LogOskPortTests.cs`.
- Architektura (`_bmad-output/initiative-mediastation-mvp/architecture-mediastation/architecture-mediastation.md`, AD-7/AD-8 l. 332/AD-9/AD-14/AD-16) i `.memlog.md` obok; `deferred-work.md` (DW-17, DW-109: `Update`).
- Nie ruszać: `InputHub*`, `InputPolicy*`, `web/` poza regeneracją typów, WindowManager, `BannedSymbols.txt`.

## Tasks & Acceptance

**Execution:**
- [x] `src/MediaStation.Core/Contracts/OskCommands.cs`, `MessageTypes.cs` -- rekordy i rejestr -- AD-16
- [x] `src/MediaStation.Core/Ports/Ports.cs` -- `IOskPort` -- AD-4, AD-9
- [x] `src/MediaStation.Core/Orchestrator/*` (Osk, Home, TextFocus, ManagedWindows, ForegroundOwnerResolver, Orchestrator) -- bramka, tryb, siatka wyjść -- AD-8, AD-9
- [x] `src/MediaStation.App/*` (CommandRouter, LogOskPort, OrchestratorLoop, CompositionRoot) -- port i log -- AD-9
- [x] `tests/MediaStation.Core.Tests/*` -- wiersz macierzy = co najmniej jeden test; plus każdy wiersz tabeli AD-8 dla `Keyboard` i brak tekstu (test refleksji: żaden z 4 rekordów ani `OskTarget` nie ma własności `string` poza `AppId`; wpisy `LogOskPort` bez treści) -- Verify wpisu
- [x] architektura, `.memlog.md`, `deferred-work.md` -- spis nowych rekordów i decyzji niżej; odsyłacz do 8.4 (adapter log → okno) -- reguła „Zmiana AD w budowie”

**Acceptance Criteria:**
- Given aplikacja `web` w `Foreground` z `textFocus`, when przychodzi `Keyboard`, then jest `ShowOsk` z `showId` i routing `osk`, a Back/Home/`Keyboard` zamykają OSK wg tabeli AD-8.
- Given OSK otwarta, when przychodzą strzałki, Ok albo Back, then każda trafia tylko do `IOskPort` (`SendOskAction`), a Shell i strona nic nie dostają.
- Given `dotnet test` i `npm run contracts` + `typecheck` + `test` w `web/`, when przebiegi kończą się, then są zielone, a schematy `show-osk`, `hide-osk`, `send-osk-action`, `osk-close-requested` powstają.

## Implementation Notes

Zbudowano 2026-11-13, ran on UM760 (MEDIASTATION / F7BSI / EliteMini Series).

- Rekordy: `OskCommands.cs` (`OskTarget`, `ShowOsk`, `HideOsk`, `SendOskAction`, `OskCloseKey`, `OskCloseRequested`), rejestr `MessageTypes`, port `IOskPort`, adapter `LogOskPort`, router, pętla (`oskOpened`/`oskClosed`/`oskIgnored`), `CompositionRoot`.
- Orchestrator: `Orchestrator.Osk.cs` (stan, `OnKeyboardInApp`, `OpenOsk`, `OnOskAction`, `CloseOsk`, `OnOskCloseRequested`, siatka wyjść `CloseOskAfterExit`), gałęzie w `OnAction` i `OnPageTextFocus`, `OskHwnd` w `WithManagedWindows` (`_publishedOskHwnd`).
- Siatka wyjść działa przed `WithManagedWindows` (żeby krok wyjścia wycofał `oskHwnd`), a `HideOsk` wstawia na początek listy po `leaveCommands`; jego `cmdId` jest nadawany po komendach kroku, więc kolejność listy nie jest rosnąca po `cmdId` (nic na to nie patrzy: komendy są fire-and-forget bez korelacji).
- Home w `osk`: `HideOsk` (powód `exit`) i zwykłe Home; Action `home` idzie do Shell jak zawsze.
- Testy: `OrchestratorOskTests` (wiersze macierzy i tabeli AD-8 dla `Keyboard`, wyjścia, `oskHwnd`), `LogOskPortTests`, test pętli, `CommandRouterTests`, `CoreMessageContractTests` (koperty, schematy, brak pola tekstowego); poprawione `OrchestratorTextFocusTests` (`textFocus{true}` ma teraz komendy, `WithFocus` zamyka OSK).
- Weryfikacja: `dotnet test` 3085/3085 zielone; `npm run contracts`, `typecheck`, `test` w `web/` zielone (51 plików, 1958 testów), typy `show-osk`, `hide-osk`, `send-osk-action`, `osk-close-requested` powstały. Żywe kontrole `tools/check-*` nie dotyczą (brak okna).
- Architektura (AD-4, AD-8, AD-9, AD-16) i `.memlog.md` poprawione ze znacznikiem `[ticket 8.3]` i `(auto)`; DW-17 i DW-109 dostały `Update`.

## Plan Change Log

## Review Triage Log

### 2026-11-13 — Review pass
- verdicts: 24 findings — high 0, medium 5, low 15, false 2, maybe-false 2
- findings:
  - `[medium]` `[defer]` (blind-hunter) Pułapka wejścia: `textFocus` otwiera OSK na adapter tylko-log, `osk` połyka strzałki, OK i Back bez panelu — zamierzony stan przejściowy wpisu (intencja: „Core bez okna”, adapter tylko-log do 8.4); wyjście przez `Keyboard` albo Home — DW-226
  - `[low]` `[patch]` (blind-hunter) Nieaktualne zdania AD-9 („Co zostaje dla epic-osk”, wyzwalacz `moonlight`/`native` „zawsze”) — poprawione w AD-9 (`[ticket 8.3]`, `(auto)`)
  - `[low]` `[patch]` (blind-hunter) Ponowne otwarcie po świadomym zamknięciu bez testu — dodany `Text_focus_reported_again_after_a_deliberate_close_opens_a_new_show` (DW-109: każde `textFocus{true}` otwiera)
  - `[maybe-false]` `[defer]` (blind-hunter) `textFocus{false}` przy otwartej OSK zostawia ją otwartą: AD-9 i EXPERIENCE tego nie rozstrzygają (sprawdziłem EXPERIENCE), Back z panelu ją zamknie, więc nie pułapka; rozstrzygnąć z UX przy 8.8/8.9 — DW-227
  - `[medium]` `[defer]` (blind-hunter) `oskHwnd` publikowany dopiero przy następnym kroku po powstaniu okna, a `Win32ForegroundLookup` daje 0 — należy do wpisu 8.4 (okno), test 8.3 pokazuje opóźnienie — DW-226
  - `[low]` `[reject]` (blind-hunter) `oskCommand` na `info` przy każdym `repeat` i `oskIgnored/shellNoTextFocus` — adapter tylko-log jest placeholderem do 8.4, `LogActionSink` loguje każdą Action tak samo; fix to dodatkowa gałąź bez realnej szkody
  - `[low]` `[reject]` (blind-hunter) `OskTarget` dopuszcza stany niepoprawne — rekord tworzą tylko fabryki Core, komenda jest wychodząca; prywatny konstruktor złamałby deserializację w testach kontraktu
  - `[low]` `[patch]` (blind-hunter) Nowe komentarze po polsku (`IOskPort`, pętla, dopiski w `Messages.cs`, `Orchestrator.Home.cs`, `ManagedWindows.cs`, `TextFocus.cs`) — przetłumaczone na angielski (`languages.toml`)
  - `[low]` `[reject]` (blind-hunter) Osłabione testy `textFocus` (usunięty wiersz `foreground`+`true`, `WithFocus` zamyka OSK) — wiersz pokrywa nowy test otwarcia, a sprzężenie z `showId` jest jawne w testach
  - `[low]` `[patch]` (blind-hunter) `Lookup_without_an_osk_window_member…` używał `Started()` bez lookupu — przepisany na `ShellOnlyLookup` bez składowej `OskHwnd`
  - `[low]` `[reject]` (blind-hunter) Nieprzetestowane krawędzie: `Keyboard` w `app` bez aplikacji `Foreground` (brak śladu), w `Starting` — żaden z tych stanów nie otwiera OSK, wynik pusty jak dotąd; Back w toku to osobny wiersz niżej
  - `[false]` `[reject]` (blind-hunter) `ShowOsk.target` ma stary `hwnd` po ponownym `AppWindowAttached` — `OnAppWindowAttached` ignoruje fakt poza `NotRunning`, `Failed` i `Starting`, więc przy `Foreground` zmiana uchwytu nie występuje (notatka w DW-227)
  - `[maybe-false]` `[defer]` (edge-case-hunter) `textFocus{false}` przy otwartej OSK — ten sam wiersz co wyżej — DW-227
  - `[medium]` `[defer]` (edge-case-hunter) `oskHwnd` bez wyzwalacza po utworzeniu okna — ten sam wiersz co wyżej — DW-226
  - `[low]` `[reject]` (edge-case-hunter) `OskCloseRequested` z `Key` spoza `Back`/`Done` loguje `done` — ścisły odczyt JSON odrzuca nieznany enum, a kod Core nie tworzy takiej wartości
  - `[medium]` `[defer]` (edge-case-hunter) Back nie zamyka OSK do 8.4, bo `LogOskPort` nie wysyła `OskCloseRequested` — ten sam wiersz co pierwszy — DW-226
  - `[low]` `[reject]` (edge-case-hunter) Home: `leaveCommands` innej aplikacji idą przed `HideOsk` — dotyczy wyciszenia i minimalizacji innej, już opuszczonej aplikacji, bez wpływu na OSK; kolejność względem komend okiennych rozwija 8.8
  - `[medium]` `[patch]` (verification-gap) Otwarcie OSK przy oczekującym Back anuluje termin Back, a późna odpowiedź nic nie zmienia — bez testu; dodany `Opening_the_keyboard_abandons_a_pending_back_and_its_late_answer_changes_nothing`
  - `[low]` `[reject]` (verification-gap) Nazwy i komentarz testów `Web_foreground_sends_nothing_for_other_actions`, `Action_other_than_home_is_ignored` mówią „Keyboard ignorowany” — dalej prawda (zero komend), trace pinuje `OrchestratorOskTests`
  - `[false]` `[reject]` (verification-gap) Możliwy flake w teście pętli: czeka na 3 wpisy `oskCommand` i oczekuje dokładnie 3 (`ShowOsk`, `SendOskAction`, `HideOsk`), a `oskClosed` jest logowany przed ich dispatchem
  - `[low]` `[reject]` (intent-alignment) `oskHwnd` w produkcji zawsze `null` (`Win32ForegroundLookup` = 0) — opisowe; wpis 8.4 (DW-226)
  - `[low]` `[reject]` (intent-alignment) Brak kolejki FIFO w Core — kolejność daje lista komend i jeden dispatch; kolejkę przy oknie buduje 8.4 (port)
  - `[low]` `[reject]` (intent-alignment) Tryb sprzed OSK wyprowadzany ze stanu aplikacji, nie zapamiętany — równoważne, bo OSK otwiera się tylko z `app` nad aplikacją `Foreground`
  - `[low]` `[reject]` (intent-alignment) „Typy TS” nie są asercją w diffie — są generowane; `npm run contracts` (4 pliki), `typecheck` i `test` w `web/` zielone

## Design Notes

Decyzje (auto), 2026-11-13, ran on UM760 (MEDIASTATION / F7BSI / EliteMini Series):

1. `ShowOsk`, `HideOsk`, `SendOskAction` to zwykłe `Command` (nie `WindowCommand`) do `IOskPort`, fire-and-forget: komenda okienna zablokowałaby ocenę foreground do `CommandCompleted` (AD-15), a adapter tylko-log nie jest wykonawcą. Okno w 8.4 pokaże i schowa WindowManager wołany przez ten port, więc AD-9 („wykonuje WindowManager”) zostaje.
2. `HideOsk` niesie `showId` (AD ma samo `HideOsk`): port odrzuca schowanie nieaktualnego pokazania.
3. `OskCloseRequested{showId,key}` z zgodnym `showId` = `HideOsk` i powrót do trybu sprzed OSK; inny `showId` = wpis `oskIgnored`.
4. Kolejność komend: pokazanie `[ShowOsk, SetInputRouting osk]`, schowanie `[HideOsk, SetInputRouting sprzed OSK]`, potem `SetManagedWindows` z `WithManagedWindows`. `clipHwnd` zostaje `null` do 8.6.
5. Routing `osk`: `appType` aplikacji docelowej, `PointerPolicy.Allowed` (kursor widoczny, bo panel obsługuje wskaźnik, AD-8). Powrót: `Route(App, typ, pointer)` aplikacji, jeśli nadal `Foreground`, inaczej `Route(Shell, null, Blocked)`.
6. Siatka wyjść: jeśli `_osk` otwarta, a po kroku tryb ≠ `osk` albo aplikacja docelowa nie jest `Foreground`, krok dostaje na początek `HideOsk`, a `_osk` zerowane. To tylko strukturalna gwarancja braku „wiszącej” OSK; kolejność względem komend okiennych i przypadki zamknięcia rozwija wpis 8.8.
7. `oskHwnd`: Core nie zna uchwytu okna (jak shella), więc czyta go z `IForegroundLookup.OskHwnd`; publikowany tylko od pokazania do schowania.

## Verification

**Commands:**
- `dotnet test` (korzeń repo) -- expected: 0 failed, nowe testy `OrchestratorOskTests`, `LogOskPortTests` i obieg kontraktów wykonane
- `cd web && npm ci && npm run contracts && npm run typecheck && npm test` (`npm ci` tylko gdy zmienił się lockfile) -- expected: kod 0, w `web/contracts/generated` pojawiają się typy 4 rekordów
- `git diff --stat master -- src web` -- expected: brak zmian w `InputHub*`, `InputPolicy*`, `BannedSymbols.txt`

**Manual checks (if no CLI):**
- Ticket nie potrzebuje żywej maszyny (brak okna): żywe kontrole `tools/check-*` nie dotyczą; powód zapisany w handoffie.

## Auto Run Result

Status: built. Maszyna: UM760 (MEDIASTATION / F7BSI / EliteMini Series), 2026-11-13.

**Zmiana.** Core bez okna: rekordy `ShowOsk{target, showId}`, `HideOsk{showId}`, `SendOskAction{showId, action}`, `OskTarget` i Event `OskCloseRequested{showId, key}` (schematy i typy TS), port `IOskPort` z adapterem tylko-log `LogOskPort`, bramka `Keyboard` wg tabeli AD-8, otwarcie z `textFocus{active:true}` aplikacji `web`, Actions trybu `osk` tylko do portu, zamknięcie przez `Keyboard`, Home i `OskCloseRequested`, siatka wyjść, `oskHwnd` w `SetManagedWindows`.

**Pliki.**
- `src/MediaStation.Core/Contracts/OskCommands.cs` (nowy), `MessageTypes.cs`, `Messages.cs` — rekordy i rejestr.
- `src/MediaStation.Core/Ports/Ports.cs` — `IOskPort`.
- `src/MediaStation.Core/Orchestrator/Orchestrator.Osk.cs` (nowy), `Orchestrator.cs`, `Orchestrator.Home.cs`, `Orchestrator.TextFocus.cs`, `Orchestrator.ManagedWindows.cs`, `ForegroundOwnerResolver.cs` — bramka, tryb, siatka wyjść, `OskHwnd`.
- `src/MediaStation.App/Orchestrator/CommandRouter.cs`, `OrchestratorLoop.cs`, `Platform/Window/LogOskPort.cs` (nowy), `CompositionRoot.cs` — port, log, wiązanie.
- `tests/MediaStation.Core.Tests/OrchestratorOskTests.cs`, `LogOskPortTests.cs` (nowe), `CommandRouterTests.cs`, `CoreMessageContractTests.cs`, `OrchestratorLoopTests.cs`, `OrchestratorTextFocusTests.cs`, `MediaStation.Core.Tests.csproj`.
- Architektura (AD-4, AD-8, AD-9, AD-16) i `.memlog.md`, `deferred-work.md` (DW-17 i DW-109 `Update`, nowe DW-226 i DW-227).

**Przegląd (thorough, 1 przebieg, 24 wiersze).** Patche: 5 (AD-9 nieaktualne zdania, polskie komentarze, test ponownego otwarcia, test Back w toku, test `Lookup_without…`), po poprawkach `dotnet test` 3087/3087. Odroczone: DW-226 (pułapka `osk` na adapterze tylko-log do 8.4; `oskHwnd` bez wyzwalacza po utworzeniu okna), DW-227 (`textFocus{false}` przy otwartej OSK). Odrzucone z powodami w Review Triage Log: 15 niskich i 2 fałszywe (flake w teście pętli, zmiana uchwytu przy `Foreground`).

**Patched count:** high 0, medium 1 (test Back w toku), low 4. Follow-up review: `false`.

**Weryfikacja.** `dotnet test` 3087/3087 (po patchach; wcześniej 3085/3085); w `web/`: `npm run contracts` (powstały `show-osk`, `hide-osk`, `send-osk-action`, `osk-close-requested`), `typecheck`, `test` 51 plików / 1958 testów, wszystko zielone. `npm ci` niepotrzebne: lockfile bez zmian. Brak zmian w `InputHub*`, `InputPolicy*`, `BannedSymbols.txt`. Żywe kontrole `tools/check-*` nie dotyczą: ticket nie ma okna ani zmian w `web/page`.

**Ryzyka resztkowe.** Do scalenia 8.4 na master `osk` po `textFocus` połyka D-pad, OK i Back bez panelu (wyjście: `Keyboard` albo Home), więc żywych kontroli Netflixa z tego master nie uruchamiać (DW-226). Okno OSK, `SendPageOsk` i `osk{active}` przy pokazaniu i schowaniu zostają wpisowi 8.4, ponowne `osk{active:true}` po `PageSessionReady` wpisowi 8.8, `clipHwnd` wpisowi 8.6, a rozstrzygnięcie `textFocus{false}` wpisom 8.8 albo 8.9.
