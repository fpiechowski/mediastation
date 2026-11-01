---
title: 'Strona zgłasza `textFocus` i przyjmuje `osk{active}`'
type: 'feature'
ticket: '20'
created: '2026-11-01'
status: done
baseline_revision: '046b94308c9763c61f9a09e85a1ad680537a8e67'
route: 'full'
route_source: 'auto'
risk: 'medium'
review: 'thorough'
review_source: 'pinned'
lenses_ran: ['blind-hunter','edge-case-hunter','verification-gap','intent-alignment']
review_loop_iteration: 0
followup_review_recommended: false
context: ['{project-root}/AGENTS.md']
warnings: ['oversized']
deferred:
  - summary: >-
      Epic-osk ma rozstrzygnąć automatyczną klawiaturę na świeżym `/search?q=` bez OK, bo autofokus Netflixa po pierwszym `screen` daje prawdziwe `textFocus {active:true}`.
    evidence: |-
      Pole naprawdę ma wtedy fokus, a AD-6 zostawia je do pierwszej strzałki. EXPERIENCE podaje jako wyzwalacz OK na polu, a kryterium 1 epic-osk otwiera OSK na `textFocus`.
      Ta kolejność jest pokryta tylko testami; próbki na żywo miały autofokus przed pierwszym `screen`, bez faktu.
    location: >-
      web/page/runtime/text-focus.ts; _bmad-output/initiative-mediastation-mvp/tickets/epic-osk/epic-osk.md
    severity: medium
  - summary: >-
      Epic-osk ma zmierzyć fokus okna: pole z fokusem, Home, powrót oraz przełączenie z zewnątrz, bo `focusin` w czasie ustalania foreground jest ignorowany i nie wraca.
    evidence: |-
      `focusout` przy utracie fokusu przez okno i `focusin` przy powrocie to założenie z zachowania Chromium, niezmierzone w tym wpisie.
      Przy Alt+Tab aplikacja jest jeszcze w `Background`, więc `true` dostaje `ignored`, a strona go nie powtórzy, bo `sent` już jest `true`. Wtedy `HasTextFocus` to `false` przy polu z fokusem, a OK nic nie robi do wyjścia strzałką.
      Dziś pole z fokusem bez otwartej OSK jest rzadkie, bo zamknięcie OSK robi `blur`.
    location: >-
      src/MediaStation.Core/Orchestrator/Orchestrator.TextFocus.cs; web/page/runtime/text-focus.ts
    severity: low
  - summary: >-
      Odbiór J3 ma sprawdzić zamknięcie OSK zaraz po ostatniej literze, bo ring na starej karcie znika razem z nią, a bez kart wraca na pole.
    evidence: |-
      `onOskClosed` bierze karty z tej chwili, a podmiana kart nie zmienia pary `name` + `root`, więc `onScreen` nie stawia ringu od nowa. Krok 11g2 zamyka nad wynikami już stojącymi, bez wpisywania tuż przed. Następny klawisz stawia ring.
    location: >-
      web/page/drivers/netflix/driver.ts
    severity: low
  - summary: >-
      Epic-osk ma dodać Command `SendPageOsk` i wysłać `osk{active:true}` jeszcze raz po `PageSessionReady`, gdy OSK jest otwarta.
    evidence: |-
      Host nie ma dziś wysyłki `osk`, a dowód na żywo dostarcza go własnym `Runtime.evaluate` kontroli. Nowy dokument przy otwartej OSK startuje bez zawieszenia ringu. Zapisane w AD-9, „Co zostaje dla epic-osk”.
    location: >-
      _bmad-output/initiative-mediastation-mvp/architecture-mediastation/architecture-mediastation.md
    severity: low
  - summary: >-
      Krok logowania `tools/check-netflix-dpad.ps1` raz przerwał przebieg, bo po wyczyszczeniu ciasteczek Netflix pokazał bramkę profili zamiast logowania.
    evidence: |-
      Przebieg `netflix-dpad-evidence-20261101-115628`: `pageHello` bez `screen`, po 8 s nowy dokument i `pageScreen profiles`, więc `run aborted: login: no pageScreen error within 25 s`. Następny przebieg `120708` na tym samym kodzie przeszedł ten krok. Przyczyna po stronie Netflixa jest wnioskiem z logu, a nie pomiarem.
    location: >-
      tools/check-netflix-dpad.ps1
    severity: low
---

<intent-contract>

## Intent

**Problem:** epic-osk czeka na `textFocus` i obsługę `osk` w PageRuntime (R13), a w `src` i `web` nie ma żadnego z tych komunikatów. Bez nich OSK nie ma wyzwalacza, bramka `Keyboard` z DW-17 nie ma stanu, a pole przy otwartej OSK miałoby dwa fokusy.

**Approach:** PageRuntime śledzi `focusin` i `focusout` pól tekstowych i wysyła sam fakt `{active}`, host loguje go i przekazuje Eventem, a Orchestrator pamięta go tylko dla aplikacji w `Foreground`. `osk{active:true}` zawiesza ring i nadaje polu styl `input-active`, a `osk{active:false}` przywraca styl i prosi driver o przejście na wyniki.

## Boundaries & Constraints

**Always:** `Ran on UM760` z identyfikacją maszyny w Verification. `textFocus` ma w payloadzie wyłącznie `active`, a wartość pola nie trafia do komunikatu, logu ani Eventu. Rekordy `PageTextFocus` i `PageOsk` z wyeksportowanym schematem i typem TS (AD-16). Selektory i „wyniki” w driverze, a pole tekstowe, styl i zawieszenie ringu w runtime (AD-6). Listener capture na `window`, wartości `input-active` z DESIGN.md pilnowane testem, układ strony bez zmian, jak ring. Fokus DOM zostaje w polu przez cały czas otwartej OSK. Żywa kontrola czeka na `foreground.lock`, na kafelku 1, bez odtwarzania (`netflix-live-probes-account-safety`).

**Never:** Okno OSK, `ShowOsk`, `HideOsk`, Command `SendPageOsk`, bramka `Keyboard`, zmiana trybu `osk` (epic-osk, DW-17). Nowa metoda CDP, `Runtime.enable`, nowy global na `window`, nowy węzeł DOM. Czytanie `value` pola w produkcie. `el.focus()` poza dzisiejszym OK na polu. Zmiana snapshotu, stanu kafelka albo komend Orchestratora z powodu `textFocus`. Dotykanie `profiles\netflix`.

## I/O & Edge-Case Matrix

| Scenario | Input / State | Expected Output / Behavior | Error Handling |
|----------|--------------|---------------------------|----------------|
| Pole dostaje fokus | fixture `search`, ring na polu, OK | Po `hello` jeden `textFocus {active:true}`, `id: null`, klucze payloadu to tylko `active` | Brak |
| Pole traci fokus | strzałka z pola | Jeden `textFocus {active:false}` | Brak |
| Wpisany tekst | `value` pola ustawione, `focusin`, `focusout` | Żaden komunikat ani wpis logu hosta nie zawiera tej wartości | Brak |
| Pole na pole | `focusout` z `relatedTarget` będącym polem, potem `focusin` | Bez `false` i bez drugiego `true` | Brak |
| Nie pole tekstowe | `checkbox`, `button`, `select`, `readOnly`, link | Nic nie idzie | Brak |
| Inne pole tekstowe | `search`, `password`, `email`, `textarea`, `isContentEditable` | Liczy się jak pole | Brak |
| Autofokus przed `screen` | `focusin` przed pierwszym `screen`, `/search?q=` | `onScreen` robi `blur`, więc nie idzie żaden `textFocus` | Brak |
| Autofokus po `screen` | `focusin` po pierwszym `screen` | `true`, a pierwsza strzałka daje `false` | Znane, patrz Design Notes |
| Fokus przed `screen`, inny ekran | `focusin` przed pierwszym `screen` równym `browse` | `true` zaraz po `onScreen` tego `screen` | Brak |
| Bez rozpoznania | logowanie, `focusin` przed terminem 10 s | `true` po fallbacku `error` | Brak |
| Usługa bez drivera | `focusin` | `true` od razu po `hello` | Brak |
| Bfcache | `pagehide`, `pageshow` z `persisted`, pole dalej ma fokus | `hello`, potem `true` jeszcze raz | `pagehide` nic nie wysyła |
| `osk` otwarta, ring na polu | `osk{active:true}` | Ring zdjęty, pole ma `caret-color`, linię 2 px i `outline: none`, `activeElement` to dalej pole, wynik `handled`, bez nowego `textFocus` | Brak |
| Ring przy otwartej OSK | `onScreen`, `onTick`, `focus.set`, `focus.move` | Żaden element nie dostaje ringu, a `current()` to `null` | Brak |
| `osk` bez pola | `osk{active:true}`, brak pola z fokusem | Bez stylu, ring zawieszony | Brak |
| Nowe pole przy otwartej OSK | `focusin` innego pola | Styl przechodzi na nie, stare pole wraca do stylu sprzed OSK | Brak |
| Zamknięcie z wynikami | `osk{active:false}`, karty w `gallery` | Styl przywrócony co do wartości i priorytetu, `blur`, `textFocus {active:false}`, ring na pierwszej widocznej karcie | Brak |
| Zamknięcie bez wyników | jak wyżej, bez kart | Ring według zwykłych rzędów, czyli z kotwicą na polu z powrotem na pole, a OK daje `focusin` i `true` | Brak |
| Zamknięcie na `limit`, `error` | ekran zmienił się przy otwartej OSK | Ring na głównej akcji, nie na wynikach | Brak |
| Zamknięcie z modalem | `osk{active:false}`, otwarty modal | Rzędy modalu, nic spod modalu | Brak |
| Usługa bez drivera, zamknięcie | `osk{active:false}` | Styl przywrócony, fokus pola bez zmian | Brak |
| Powtórzenie | `osk{true}` dwa razy; `osk{false}` bez `true` | Drugi komunikat nic nie zmienia, a driver nie dostaje wywołania | Brak |
| Zgubione `osk{false}` | `action` przy otwartej OSK | Styl zdjęty, ring działa, klawisz obsłużony jak zwykle, bez przejścia na wyniki | AD-8: `action` nie idzie w `osk`, więc OSK już nie ma |
| Zły `osk` | `payload` bez `active`, nie `bool`, `null` | Wynik `error`, stan bez zmian | Jak `action` |
| Wyjątek drivera | `onOskClosed` rzuca | Wynik `error`, styl przywrócony, ring działa | Jak `action` |
| Aplikacja aktywna | `Foreground`, `PageTextFocusReported` | `HasTextFocus` równe `active`; bez komend i snapshotu; `TextFocus {ignored:false}` | Brak |
| Aplikacja nieaktywna | `NotRunning`, `Starting`, `Background`, `Stopping`, `Failed`, inna aplikacja w `Foreground`, nieznany `appId` | `HasTextFocus` bez zmian; bez komend i snapshotu; `TextFocus {ignored:true}` | Brak |
| Wyjście z `Foreground` | Home, Back na `root`, przełączenie z zewnątrz, wybudzenie, `CdpLost`, `ProcessExited`, `PageVersionRejected` | `HasTextFocus` to `false`, także po powrocie, dopóki strona nie zgłosi `true` | Brak |
| Nowa sesja | `PageSessionReady` tej aplikacji | `HasTextFocus` to `false`, bo nawigacja nie daje `focusout`, a po reconnekcie fakt mógł zginąć | Bezpieczny kierunek: bez fokusu OSK się nie otwiera |
| Zły `textFocus` | `id` różne od `null` | `pageMessageRejected {reason: id}`, bez Eventu | Brak |
| Zły payload | brak `active`, `null`, zły typ | `pageMessageRejected {reason: payload}`, bez Eventu | Brak |
| Dodatkowe pole | `{active:true, text:'x'}` | `ContractJson.ReadOptions` nie zna `UnmappedMemberHandling`, więc pole przechodzi odczyt i przepada: Event i log mają tylko `active`, a wartości `x` nie ma w logu | Brak |

</intent-contract>

## Code Map

- `web/page/runtime/raw-keys.ts:13` -- `isTextField` zostaje bez zmian: tam `select` ma przepuszczać klawisze, a tu nie jest polem. Nowa funkcja w `text-focus.ts`: `isContentEditable === true`, `textarea` bez `readOnly`, `input` bez `readOnly` z `type` w `text`, `search`, `email`, `url`, `tel`, `password`, `number`.
- `web/page/runtime/text-focus.ts` (nowy) -- `watchTextFocus(win, send, hold)`. Stan z samych zdarzeń: `focused`, `sent`, `open`. `flush` wysyła, gdy `open && focused !== sent`. Metody: `ready()`, `pageHidden()` (`sent = false`, bez wysyłki), `flush()`, `osk(active, onClosed)`, `isOskOpen()`. Stałe `INPUT_ACTIVE_CARET` i `INPUT_ACTIVE_UNDERLINE` (`inset 0 -2px 0 #C4C7CC`, bo `border-bottom` zmienia układ). Cel stylu to `win.document.activeElement`, jeśli jest polem.
- `web/page/runtime/focus.ts:61` -- `save` i przywracanie z `release` do funkcji modułu (`saveInline`, `restoreInline`), używanych też przez `text-focus.ts`. `createFocusEngine` zwraca `FocusEngine & { suspend(on: boolean): void }`: `true` zdejmuje ring, `set` nic nie robi, a `current()` daje `null`. `DriverApi.focus` zostaje typu `FocusEngine`.
- `web/page/runtime/screen.ts:33,:47` -- szósty parametr `watchScreens`: `after: () => void`, wołany po `driver.onScreen`, także gdy rzucił, bo `send` idzie przed `onScreen`, a `blur` z autofokusu musi być przed decyzją o `true`.
- `web/page/runtime/runtime.ts:119,:167` -- `hold = driver !== undefined`; `after` to `textFocus.ready()`. `action`: przy otwartej OSK najpierw `textFocus.osk(false)` bez `onOskClosed`. Handler `osk`, wzór walidacji z `action`: zły payload rzuca. `pageshow`: `hello`, `resend`, `flush`. Listener `pagehide`: `pageHidden`. `PageWindow.document` już jest. Nagłówek pliku.
- `web/page/runtime/driver.ts:29` -- opcjonalne `onOskClosed?(api: DriverApi): void`.
- `web/page/drivers/netflix/driver.ts:318` -- `onOskClosed`. Kolejność: `soleTargets` daje `ringTarget` i koniec; pole z `activeElement` dostaje `blur()`; `clicked = null`; przy modalu `focus.move(modalRows(modal), 'up')`; inaczej pierwsza karta `${GALLERY} ${CARD}` z `focus.isInView` przez `focus.set`; bez niej `focus.move(pageRows(document, null), 'up')`. Komentarz nagłówka: „Wpisywanie należy do kolejnych wpisów” do uściślenia.
- `web/page/drivers/netflix/fixtures/search.html:17,:33` -- pole i `gallery`; bez zmian fixture'u.
- `web/page/drivers/netflix/focus-header.test.ts` -- wzorzec `startOn`, `layout`, `openField`, `results()`, `field()`; `:737` autofokus, `:753` `browse` → `search`. `web/page/runtime/focus.test.ts:33` -- wzór testu zgodności z DESIGN.md (`?raw`). `web/page/runtime/bundle.dom.test.ts:142` -- `focusin` na zbudowanym bundlu.
- `src/MediaStation.Core/Contracts/PageMessages.cs:45,:107,:162,:430` -- `TextFocusType`, `OskType`; gałąź `isTextFocus` obok `isPlayback`; `ReadTextFocus` jak `ReadTrustedKey`; rekordy `PageTextFocus(bool Active)`, `PageOsk(bool Active)`; pole `TextFocus` w `PageMessageResult`; doc-komentarz `Parse`.
- `src/MediaStation.Core/Contracts/ContractJson.cs:121` (i `:113`) -- `typeof(PageTextFocus)`, `typeof(PageOsk)`. `Messages.cs:147`, `MessageTypes.cs:54` -- Event `PageTextFocusReported(string AppId, bool Active)`. `tests/MediaStation.Core.Tests/CoreMessageContractTests.cs:724,:980-982` -- przypadki schematu i kopert.
- `web/contracts/generated` nie jest śledzone: najpierw `npm run contracts:export` i `contracts:generate`.
- `src/MediaStation.App/Hosts/Browser/BrowserHost.PageMessages.cs:112` -- gałąź `parsed.TextFocus`: Info `pageTextFocus {appId, active}`, `_post`, bez `PageAnswered`, jak `screen`. `BrowserHost.cs:76` -- opis story.
- `src/MediaStation.Core/Orchestrator/Orchestrator.cs:203,:217,:22-46` -- nowy plik `Orchestrator.TextFocus.cs`: pole `_textFocusApp` (`string?`, wystarczy jedno, bo `Foreground` ma najwyżej jedna aplikacja), `OnPageTextFocus`, `internal bool HasTextFocus(string appId)` (`InternalsVisibleTo` testów jest; czytać będzie epic-osk), rekord `TextFocusHandled(AppId, Active, Ignored)` i `OrchestratorResult.TextFocus`. Czyszczenie w jednym miejscu: na końcu `Handle`, gdy aplikacja z `_textFocusApp` nie jest już w `Foreground`, obok `CloseAbandonedBack`.
- `src/MediaStation.Core/Orchestrator/Orchestrator.Leave.cs:139` -- `OnPageSessionReady`: czyszczenie przed dzisiejszą bramką `Background`, która zostaje.
- `src/MediaStation.App/Hosts/Browser/BrowserHost.Reconnect.cs:177` -- `ReportSessionReady` jest synchroniczne i idzie też z reconnectu i adopcji; `hello` poprzedza pierwszy `textFocus` dokumentu w tej samej kolejce.
- `src/MediaStation.App/Orchestrator/OrchestratorLoop.cs:267` -- wpis `pageTextFocusHandled {appId, active, ignored}`, Info.
- `tests/MediaStation.Core.Tests/OrchestratorPlaybackTests.cs:14-40` -- wzór `In(state)`, `LifecycleStates`. `BrowserHostTests.Playback.cs:190` -- wzór hosta i uwaga na indeksy `Posted`. `OrchestratorLoopTests.cs:307` -- wzór wpisu pętli. `OrchestratorTestSupport`: `Started`, `Foreground`, `Background`.
- `tools/check-netflix-dpad.ps1:77,:1912-` -- po kroku 11g: nowy krok 11g2, opis w nagłówku. `Invoke-PageEvaluate:499`, `Get-State`/`$StateExpression:708`, `Get-RunEntries`, `Assert-Ring`, `Assert-Focusin`, `Save-Evidence`. Wyrażenie dostarczenia: AD-7, `:190`.
- `_bmad-output/initiative-mediastation-mvp/architecture-mediastation/architecture-mediastation.md:157,:167,:210,:214,:259,:337` i `.memlog.md` -- AD-6, AD-7, AD-9.

## Tasks & Acceptance

**Execution:**
- [x] `src/MediaStation.Core/Contracts/*` -- typy, rekordy, Event, schematy, `Parse` -- Kontrakt przed logiką (AD-16).
- [x] `src/MediaStation.Core/Orchestrator/Orchestrator.TextFocus.cs` (nowy), `Orchestrator.cs`, `Orchestrator.Leave.cs` -- pamięć, ignorowanie, czyszczenie -- R13.
- [x] `src/MediaStation.App/Hosts/Browser/BrowserHost.PageMessages.cs`, `BrowserHost.cs`, `src/MediaStation.App/Orchestrator/OrchestratorLoop.cs` -- wpisy i Event -- Bez wartości pola.
- [x] `web/page/runtime/text-focus.ts` (nowy), `focus.ts`, `screen.ts`, `driver.ts`, `runtime.ts` -- fakt, styl, zawieszenie ringu -- Runtime nie zna selektorów.
- [x] `web/page/drivers/netflix/driver.ts` -- `onOskClosed` -- „Wyniki” to wiedza drivera.
- [x] `web/page/runtime/text-focus.test.ts` (nowy), `focus.test.ts`, `screen.test.ts`, `runtime.test.ts`, `bundle.dom.test.ts`, `web/page/drivers/netflix/text-focus.test.ts` (nowy, fixture `search`) -- każdy wiersz macierzy strony, zgodność z DESIGN.md -- `verify`.
- [x] `tests/MediaStation.Core.Tests/OrchestratorTextFocusTests.cs` (nowy), `BrowserHostTests.TextFocus.cs` (nowy), `CoreMessageContractTests.cs`, `OrchestratorLoopTests.cs` -- każdy wiersz macierzy strony C# -- `verify`.
- [x] `tools/check-netflix-dpad.ps1` -- krok 11g2 z Design Notes -- Żywy dowód.
- [x] `architecture-mediastation.md`, `.memlog.md` -- AD-6: `onOskClosed`, `suspend`, zdanie o autofokusie; AD-7: akapit `textFocus` i `osk [story 7.20]`; AD-9: co zostaje dla epic-osk -- Spine zgodny z kodem.

**Acceptance Criteria:**
- Given żywy Netflix w kontroli, when OK wchodzi w pole, a strzałka z niego wychodzi, then log ma `pageTextFocus {active:true}`, potem `{active:false}`, każdy z parą `pageTextFocusHandled {ignored:false}`, a wpisy mają tylko `appId` i `active`.
- Given pole z fokusem na `/search` z wynikami, when kontrola dostarczy `osk{active:true}`, then wynik to `handled`, żaden element nie ma ringu, `activeElement` to dalej pole, obliczone style pola to `caret-color` i linia z tokenu, a zrzut pokazuje linię bez białego ringu.
- Given ten sam stan, when kontrola dostarczy `osk{active:false}`, then wynik to `handled`, pole nie ma fokusu, ring stoi na pierwszej karcie `gallery`, a log ma `pageTextFocus {active:false}`.
- Given aplikacja poza `Foreground`, when strona zgłosi `textFocus {active:true}`, then Orchestrator go nie pamięta, a wpis pętli ma `ignored:true`.

## Implementation Notes

Sondy planowania (ran on UM760: `MEDIASTATION`, `F7BSI`, `EliteMini Series`, 2026-11-01): `MediaStation-PauseMeasure` w stanie `Ready`, `foreground.lock` nie istnieje. W `src` i `web/page` nie ma `textFocus` ani obsługi `osk`.

**Dowody, ran on UM760** (`MEDIASTATION`, `F7BSI`, `EliteMini Series`, 2026-11-01; `foreground.lock` nie istniał):

| Polecenie | Wynik |
| --- | --- |
| `npm ci`, `contracts:export`, `contracts:generate` | kod 0, są `page-text-focus.ts`, `page-osk.ts`, `page-text-focus-reported.ts` |
| `npm run typecheck`, `npm test`, `npm run build:page` | 38 plików, 1477 testów, wszystkie przechodzą |
| `dotnet build MediaStation.slnx -c Release` | 0 ostrzeżeń, 0 błędów |
| `dotnet test MediaStation.slnx -c Release` | 2388 z 2388, 0 pominiętych |
| `dotnet publish src/MediaStation.App -c Release -r win-x64 --self-contained` | kod 0 |
| `tools/check-netflix-dpad.ps1` | **kod 1, nie 0**, `netflix-dpad-evidence-20261101-112758`, `summary.watchKeysRan` `true`. 8 problemów, porównane według DW-96 |
| `tools/check-browserhost-action.ps1` | PASS, `browserhost-action-evidence-20261101-113837` |

**Kod 1 kontroli.** Problemy to `right-settled`, `left-1`, `left-4`, `left-7`, `held arrow` i trzy `modal-closed`, czyli kroki 5-7. Ta sama lista jest w przebiegach `063307`, `064350` i `084819` sprzed tej zmiany, więc to nie jest skutek tego wpisu, ale przebieg całości nie jest zaliczony. Jeden przebieg, bez powtórki, bo każdy rusza pozycję na prawdziwym koncie. Krok 11g2 i reszta kroków są bez problemów.

**Krok 11g2.** `pageTextFocus` x5 `[true, false, true, false, true]`, potem x6 z `false`, `pageTextFocusHandled` w parach, `ignored` 0, klucze tylko `appId` i `active`. `osk{true}`: `handled`, 0 ringów, fokus w polu, `caret-color` `rgb(255, 255, 255)`, `box-shadow` `rgb(196, 199, 204) 0px -2px 0px 0px inset`, `outline-style` `none`, bez nowego faktu. `osk{false}`: `handled`, ring na linii 0, kolumnie 0 `gallery`, bez fokusu w polu, jeden nowy `false`, `focusin` bez zmian.

**Zrzuty obejrzane:** `%LOCALAPPDATA%\MediaStation\logs\netflix-dpad-evidence-20261101-112758\osk-input-active.png` (linia pod polem, bez białego ringu) i `osk-closed-results.png` (biały ring na pierwszym wyniku, bez linii).

**Mutanty, każdy plik przywrócony:** (1) `value` w `textFocus`: 3 testy; (2) bez wstrzymania: 6, w tym autofokus; (3) bez `suspend`: 13; (4) bez `blur` w `onOskClosed`: 4, w tym zamknięcie z wynikami; (5) bez bramki `Foreground`: 8; (6) bez czyszczenia w `Handle`: 9.

**Autofokus na żywo, jedna próbka:** świeży `/search` dał `focusin` 1, brak fokusu po 3 s i brak `pageTextFocus`, więc tam autofokus był przed pierwszym `screen`. Odwrotnej kolejności na żywo nie było, obejmują ją tylko testy.

**Fokus okna: nie zmierzone.** W tym przebiegu pole nie miało fokusu przy utracie go przez okno, więc Home nie dał faktu `ignored`. Wniosek z Design Notes zostaje wynikiem z dokumentacji i idzie do epic-osk.

**Odtwarzanie w kontroli.** Plan każe uruchomić całą kontrolę i mówi „bez odtwarzania”. Nowy krok 11g2 niczego nie odtwarza, ale kroki 13d i 14 istniejącej kontroli otwierają tytuł z `progress-card` na kafelku 1, więc pozycja na koncie mogła się przesunąć o kilka do kilkunastu sekund (krok 14 kończy się w 10 s od swojego startu, a krok 13d gra ok. 3 s), jak w każdym wcześniejszym przebiegu. Pozycji nie sprawdzałem. Kroku 15 nie było (bez `-EpisodePrompts`).

**Odstępstwa od Code Map:**
- `osk(active, changed)` zamiast `onClosed`: wywołanie zwrotne działa w obie strony, bo `suspend(true)` musi być przed zapisem stylu, inaczej ring trafiłby do stylu „sprzed OSK”.
- `move` przy zawieszeniu też nic nie robi, choć Code Map wymienia tylko `set` i `current()`: inaczej niewidoczny ruch zmieniałby kotwice, a więc to, dokąd ring wróci.
- `outline-style: none` zamiast skrótu `outline`, żeby przywrócenie nie kasowało cudzego `outline-color`. Obliczony wynik to `outline: none` z macierzy.
- Blur w `onOskClosed` to istniejące `releaseField`, czyli tylko pole Netflixa (`FIELD`), a nie każde pole z `activeElement`. Inne pole tekstowe na stronie członka zostałoby z fokusem; w pomiarach go nie ma.

**Znane przy otwartej OSK:** `onScreen` na `limit` albo `error` zdejmuje fokus z pola przez `ringTarget`, więc idzie `false`. To wbrew dosłownemu „fokus zostaje w polu przez cały czas otwartej OSK”, ale pole jest wtedy za ekranem błędu, a driver z założenia nie wie o OSK. Opisane w AD-6.

## Plan Change Log

## Review Triage Log

### 2026-11-01 — Review pass
- verdicts: 41 findings — high 0, medium 3, low 34, false 3, maybe-false 1
- findings:
  - `[low]` `[reject]` Blind: zgubione `true` nie wraca przy przełączeniu z zewnątrz i po reconnekcie — potwierdzone w kodzie, ale wymaga pola z fokusem bez otwartej OSK, a resynchronizacja to nowy mechanizm; pomiar i decyzja w `deferred`.
  - `[low]` `[reject]` Blind: `focused` zostaje `true`, gdy pole w trakcie fokusu dostanie `readOnly` — potwierdzone, ale Netflix tego nie robi, a poprawka to śledzenie elementu.
  - `[low]` `[patch]` Blind: styl zostaje na polu, które straciło fokus przy otwartej OSK — `focusout` na nie-pole robi teraz `unstyle()`, a następny `focusin` przywraca styl.
  - `[low]` `[patch]` Blind: dokument z bfcache wraca z OSK i zawieszonym ringiem — `pagehide` woła teraz `dropOsk`.
  - `[low]` `[patch]` Blind: `back` nie kończy zgubionej OSK, więc `onBack` działa z zawieszonym silnikiem — `dropOsk` na początku handlera.
  - `[false]` `[reject]` Blind: `action` w locie po `osk{true}` — `OnAction` decyduje według `_mode` Orchestratora w chwili obsługi, na jednej pętli (`Orchestrator.Home.cs`), a nie według lokalnej kopii InputHub, więc po przełączeniu trybu `SendPageAction` nie powstaje.
  - `[low]` `[patch]` Blind: AD-9 nie mówi o ponownym wysłaniu `osk` na nowym dokumencie — zdanie dopisane w „Co zostaje dla epic-osk”.
  - `[low]` `[reject]` Blind: krok 11h nie liczy `pageTextFocus` — kolejność autofokusu nie jest wymuszona, więc asercja zera oblewałaby poprawne `true`; wstrzymanie pilnuje test i mutant.
  - `[low]` `[reject]` Blind: fokus okna bez kroku, który go mierzy — prawda, ale poprawka to edycja planu albo pełny nowy krok; pomiar w `deferred`.
  - `[medium]` `[defer]` Blind: pozycje dla epic-osk nie trafiają do śledzonego miejsca — workflow zabrania pisać do plików ticketów, więc są w `deferred` tego planu.
  - `[low]` `[reject]` Blind: sprzeczność „bez odtwarzania” z pełną kontrolą, kod 1 i pusty Plan Change Log — poprawka to edycja planu; sprzeczność i skutek są w Verification i Ryzykach.
  - `[low]` `[reject]` Blind: ring na starych kartach po szybkim zamknięciu — potwierdzone, następny klawisz stawia ring, a ponowne stawianie to nowy stan; sprawdzenie w `deferred`.
  - `[low]` `[reject]` Blind: pola w shadow DOM — tak, ale pole Netflixa jest w zwykłym DOM, a usług bez drivera dziś nie ma.
  - `[low]` `[patch]` Blind: wiersz „inna aplikacja w `Foreground`” nie jest testowany naprawdę — nowy `App_in_background_is_ignored_while_another_app_is_in_foreground`.
  - `[low]` `[reject]` Blind: gałąź bez drivera bez żywego dowodu — pokrywają ją testy jsdom, a `verify` żywego dowodu tu nie wymaga.
  - `[low]` `[reject]` Edge: `readOnly` po fokusie — ten sam wniosek co wiersz Blind.
  - `[maybe-false]` `[reject]` Edge: pole usunięte bez `focusout` zostawia `true` — rozstrzygnęłaby sonda usuwająca pole z fokusem w Edge; nawet jeśli prawda, to tylko `low`, a nowy dokument i tak kasuje pamięć.
  - `[low]` `[patch]` Edge: styl po utracie fokusu przy otwartej OSK — ta sama poprawka co wiersz Blind.
  - `[low]` `[patch]` Edge: bfcache z otwartą OSK — ta sama poprawka co wiersz Blind.
  - `[low]` `[patch]` Edge: zgubione `osk{false}` i `back` — ta sama poprawka co wiersz Blind.
  - `[low]` `[reject]` Edge: shadow DOM — ten sam wniosek co wiersz Blind.
  - `[low]` `[reject]` Edge: `blur` tylko pola `FIELD`, a nie e-maila na logowaniu — na logowaniu jedynym celem jest `continue-button`, więc `blur` odebrałby jedyną drogę powrotu do pola; odstępstwo jest w Implementation Notes.
  - `[low]` `[reject]` Edge: `limit` i `error` bez głównej akcji dają kartę spod błędu — ta sama zasada co istniejąca reguła klawisza (AD-6), a ekran błędu zwykle nie ma `gallery`.
  - `[low]` `[reject]` Edge: `true` ignorowane w czasie ustalania foreground — ten sam wniosek co pierwszy wiersz Blind.
  - `[false]` `[reject]` Edge: fałszywy Problem w sprawdzeniu całego przebiegu — przed 11g2 pole dostaje fokus tylko w krokach c, d i g w jednym dokumencie, a kolejne dokumenty są po tym sprawdzeniu; trzy przebiegi dały `[True, False, True, False, True]` i `ignored` 0.
  - `[low]` `[patch]` Edge: `onTick` przy otwartej OSK bez testu — nowy przypadek na `watch-skip-intro.html`, z kontrolą, że bez OSK tik rysuje ring.
  - `[low]` `[patch]` Verification (gap): zgubione `osk{false}` w usłudze bez drivera — nowy przypadek; przeniesienie wywołania pod `driver === undefined` oblewa go.
  - `[medium]` `[patch]` Verification (gap): kolejność `PageSessionReady` przed `PageTextFocusReported` niepilnowana — nowy `Session_ready_of_the_new_document_comes_before_its_text_focus`.
  - `[low]` `[reject]` Intent: `osk` tylko przez zastępniki — `epic-osk.md` przypisuje wysyłkę tamtej epice; pozycja w `deferred`.
  - `[low]` `[reject]` Intent: `HasTextFocus` czytają tylko testy — to stan dla bramki z DW-17, a ślad produkcyjny daje `pageTextFocusHandled`.
  - `[low]` `[reject]` Intent: gałąź `ignored` bez żywego wystąpienia — `verify` wymaga tu `dotnet test`.
  - `[low]` `[reject]` Intent: „pierwszy wynik po wpisaniu” bez wpisywania tuż przed zamknięciem — ten sam wniosek co wiersz o starych kartach.
  - `[low]` `[reject]` Intent: test bundla zamyka na `browse` — ten sam kod daje wyniki w teście na fixture `search` i na żywo przez zbudowany bundle w kroku 11g2.
  - `[false]` `[reject]` Intent: log nie sprawdza braku tekstu przy odrzuceniu — `Data.Count` równe 2 z `appId` i `reason` wyklucza treść, a `Extra_field_reaches_neither_the_event_nor_the_log` szuka wartości wprost.
  - `[low]` `[reject]` Intent: linia to cień, a nie `2px solid` — decyzja planu, bo `border-bottom` zmienia układ; zrzut pokazuje linię.
  - `[medium]` `[defer]` Intent: autofokus po pierwszym `screen` otwiera klawiaturę bez OK — decyzja epic-osk, w `deferred`.
  - `[low]` `[reject]` Intent: `limit` i `error` zdejmują fokus przy otwartej OSK — pole jest wtedy za błędem, a zachowanie jest w AD-6.
  - `[low]` `[reject]` Intent: `action` jako zgubione zamknięcie — wynika z macierzy planu i AD-8.
  - `[low]` `[reject]` Intent: styl także bez drivera — AD-9 mówi o polu docelowym aplikacji webowej, a innych usług dziś nie ma.
  - `[low]` `[reject]` Intent: `true` do 10 s później na logowaniu — wiersz macierzy i Design Notes, tylko dla pola klikniętego przed terminem.
  - `[low]` `[reject]` Intent: fokus okna niezmierzony — ten sam wniosek co wiersz Blind; pomiar w `deferred`.

Poprawki po przeglądzie: 7 pozycji po grupowaniu (1 średnia, 6 niskich). Mutanty poprawek, każdy plik przywrócony: bez `unstyle` w `focusout`, bez `dropOsk` w `back`, bez `dropOsk` w `pagehide`, `dropOsk` pod sprawdzeniem drivera i bez sprawdzenia zawieszenia w `set`: każdy oblewa właściwy nowy test. Dodatkowo poprawiony `runtime.test.ts` „driver dostaje przy zamknięciu to samo API”, który przechodził z powodu wyjątku w fałszywym oknie, a nie sprawdzał wyniku dostarczenia.

## Design Notes

**Co dostaje epic-osk.** Page: `textFocus` i handler `osk`. Core: `PageOsk`, `HasTextFocus`. Bez Commandu `SendPageOsk`, portu i wysyłki, bo nie ma jeszcze kto go wysłać (`ShowOsk`, `HideOsk`), a nieużywana ścieżka hosta byłaby martwym kodem. Dlatego żywa kontrola dostarcza `osk` własnym `Runtime.evaluate`, jak sonda z AD-7.

**Dlaczego wstrzymanie do pierwszego `screen`.** AD-6 mówi, że kolejność autofokusu Netflixa na świeżym `/search?q=` nie jest wymuszona i `textFocus` ma znieść obie. `true` przed `blur` z pierwszego `onScreen` otworzyłby w epic-osk klawiaturę na ułamek sekundy. Stąd `after`, wołane po `onScreen`. Ceną jest do 10 s opóźnienia na logowaniu, które nie ma rozpoznanego ekranu, tylko dla pola kliknięcia przed terminem.

**Autofokus po pierwszym `screen`.** Daje prawdziwe `true`, bo pole naprawdę ma fokus, a AD-6 zostawia je do pierwszej strzałki. W epic-osk oznacza to automatyczną klawiaturę na świeżym `/search?q=` bez OK; to decyzja tamtej epiki i wiersz do handoffu.

**Fokus okna.** Chromium daje `focusout` przy utracie fokusu przez okno, a `focusin` przy powrocie, więc Home daje `false` z aplikacji już nieaktywnej (ignorowane, a pamięć czyści wyjście z `Foreground`), a powrót `true`. To wynik z dokumentacji zachowania, a nie pomiar; sprawdza go wpis `pageTextFocusHandled` w kroku 11g2, jeśli wystąpi, a wniosek idzie do Implementation Notes.

**Dlaczego `suspend` w silniku, a nie warunek w driverze.** Ring może postawić `onScreen`, `onTick` i każdy przyszły driver. Jedno miejsce w silniku daje regułę „strona nie rysuje własnego fokusu” bez wiedzy drivera o OSK.

**Dlaczego `blur` przy zamknięciu.** Inaczej pole zostaje z fokusem, `textFocus` z `true`, a OK na nim nic nie robi, bo gałąź OK woła `focus()` tylko bez fokusu. Po `blur` OK daje `focusin` i otwiera OSK ponownie.

**Pierwsza karta przez `set`, a nie `move`.** `move` bierze najnowszą kotwicę rzędu, więc po ponownym wyszukiwaniu z tą samą pierwszą kartą trafiłby w stare `x`. EXPERIENCE J3 mówi o pierwszym wyniku. Wyniki mogą jeszcze nie stać, gdy OSK się zamyka: wtedy ring wraca na pole, a strzałka w dół prowadzi do wyników.

**Krok 11g2 kontroli, po OK na polu z kroku g, na `/search` z wynikami:**

- `pageTextFocus`: ostatni wpis ma `active: true`, klucze `data` to dokładnie `appId` i `active`, a `pageTextFocusHandled` ma `ignored: false`.
- Dostarczenie `osk{active:true}` wyrażeniem z AD-7, z `id` z prefiksem kontroli. Wynik `handled`. Po 1 s: `Get-State` bez ringu, `activeIsField`, obliczone `caret-color` i `box-shadow` z tokenu. Zrzut `osk-input-active.png`, obejrzany.
- Dostarczenie `osk{active:false}`. Wynik `handled`. Ring na pierwszej karcie `gallery`, `activeIsField` to `false`, nowy `pageTextFocus {active:false}`. Zrzut `osk-closed-results.png`.
- Licznik `focusin` bez zmian od `osk{active:true}`. Krok `h` działa dalej bez zmian, bo nawiguje sam.

## Verification

Przed pierwszym uruchomieniem: `powershell -NoProfile -Command "$env:COMPUTERNAME; (Get-CimInstance Win32_BaseBoard).Product; (Get-CimInstance Win32_ComputerSystem).Model"`; wynik w planie.

Ran on UM760: `MEDIASTATION`, `F7BSI`, `EliteMini Series`. Wyniki w Implementation Notes.

**Commands:**
- `cd web; npm ci; npm run contracts:export; npm run contracts:generate` -- expected: exit 0.
- `cd web; npm run typecheck; npm test; npm run build:page` -- expected: exit 0.
- `dotnet build MediaStation.slnx -c Release` -- expected: exit 0, 0 ostrzeżeń.
- `dotnet test MediaStation.slnx -c Release` -- expected: exit 0; skipy bez zmian.
- `dotnet publish src/MediaStation.App -c Release -r win-x64 --self-contained` -- expected: exit 0.
- `powershell -NoProfile -ExecutionPolicy Bypass -File tools/check-netflix-dpad.ps1` -- expected: exit 0; kod 2 tylko z zapisanym powodem „nie dotyczy”.
- `powershell -NoProfile -ExecutionPolicy Bypass -File tools/check-browserhost-action.ps1` -- expected: exit 0, usługa bez drivera działa jak dotąd.

**Manual checks (if no CLI):**
- Mutanty: (1) `textFocus` z `value` pola oblewa test; (2) bez wstrzymania do pierwszego `screen` oblewa test autofokusu; (3) bez `suspend` oblewa test ringu przy OSK; (4) bez `blur` w `onOskClosed` oblewa test zamknięcia; (5) bez bramki `Foreground` oblewa `dotnet test`; (6) bez czyszczenia w `Handle` oblewa test wyjścia. Każdy plik przywrócony, wyniki w planie.
- Zrzuty `osk-input-active.png` i `osk-closed-results.png` obejrzane; ścieżki w planie. Okno OSK, pilot i TV: nie dotyczy tutaj, należą do epic-osk i odbioru na UM760.

**Wyniki po poprawkach przeglądu (ran on UM760: `MEDIASTATION`, `F7BSI`, `EliteMini Series`, 2026-11-01, Edge 156.0.4314.58, końcowy kod produktu).** `foreground.lock` nie istniał przed żadną żywą kontrolą, a `MediaStation-PauseMeasure` było w stanie `Ready`.

| Polecenie | Wynik |
|---|---|
| `npm run contracts:export`, `contracts:generate` | kod 0 |
| `npm run typecheck`, `npm test`, `npm run build:page` | kod 0; 38 plików, 1482 testy |
| `dotnet build MediaStation.slnx -c Release` | kod 0, 0 ostrzeżeń, 0 błędów |
| `dotnet test MediaStation.slnx -c Release` | kod 0; 2390 przechodzi, 0 pominiętych |
| `dotnet publish src/MediaStation.App -c Release -r win-x64 --self-contained` | kod 0 |
| `tools/check-netflix-dpad.ps1` | **kod 1, nie 0**, `netflix-dpad-evidence-20261101-120708`, 8 problemów. Wcześniejszy przebieg `115628`: 9 problemów, ten sam zestaw plus przerwanie na kroku logowania (`deferred`) |
| `tools/check-browserhost-action.ps1` | kod 0, PASS, `browserhost-action-evidence-20261101-121653` |

**Porównanie według DW-96.** Lista problemów po usunięciu liczb jest identyczna w `063307`, `064350`, `084819` (sprzed tej zmiany) oraz `112758` i `120708`: `right-settled`, `left-1`, `left-4`, `left-7`, `held arrow` i trzy `modal-closed`, czyli kroki 5-7. Przebieg całości nie jest zaliczony, ale ten wpis go nie pogorszył.

**Krok 11g2 w `115628` i `120708`.** `pageTextFocus` x5 `[True, False, True, False, True]`, po `osk{false}` x6 z `False`, `handled` w parach, `ignored` 0. `osk{true}`: `handled`, 0 ringów, fokus w polu, `caret-color` `rgb(255, 255, 255)`, `box-shadow` `rgb(196, 199, 204) 0px -2px 0px 0px inset`, `outline-style` `none`. `osk{false}`: `handled`, ring na linii 0, kolumnie 0 `gallery`, bez fokusu w polu.

**Zrzuty obejrzane:** `%LOCALAPPDATA%\MediaStation\logs\netflix-dpad-evidence-20261101-120708\osk-input-active.png` (linia pod polem, bez białego ringu) i `osk-closed-results.png` (biały ring na pierwszym wyniku, bez linii).

**Macierz.** Każdy wiersz ma test, który przeszedł w powyższych przebiegach `npm test` i `dotnet test`; `onTick` dostał go dopiero w przeglądzie. Wiersze „Wyjście z `Foreground`” idą przez teorię `Every_exit_from_foreground_forgets_the_fact` i `External_switch_forgets_the_fact_in_the_step_that_leaves_foreground`.

**Odtwarzanie.** Trzy pełne przebiegi kontroli na kafelku 1 (`112758`, `115628`, `120708`), bez `-EpisodePrompts`. Kroki 13d i 14 otwierają tytuł z `progress-card`, a krok 14 wraca w 10 s od startu (w `115628`: 7,08 s), więc pozycja na koncie mogła się przesunąć o tyle przy każdym przebiegu. Pozycji na koncie nie porównywano.

Nie dotyczy tutaj: okno OSK, `SendPageOsk`, pilot i TV należą do epic-osk i do odbioru epiki na UM760.

## Auto Run Result

Status: built

**Podsumowanie.** Strona zgłasza `textFocus {active}` z `focusin` i `focusout` pola tekstowego, bez jego treści, a usługa z driverem wstrzymuje fakt do końca pierwszego `onScreen`. Orchestrator pamięta fakt tylko dla aplikacji w `Foreground` i kasuje go przy wyjściu z tego stanu oraz przy `PageSessionReady`. `osk{active:true}` zawiesza ring i nadaje polu `input-active`, a `osk{active:false}` przywraca styl, zdejmuje fokus z pola i stawia ring na pierwszym wyniku. Okna OSK, Commandu `SendPageOsk` i bramki `Keyboard` nie ma: należą do epic-osk.

**Zmienione pliki.**
- `web/page/runtime/text-focus.ts` (nowy) -- fakt, styl, stan OSK.
- `web/page/runtime/{runtime,focus,screen,driver}.ts` -- handler `osk`, `dropOsk`, `suspend`, `after`, `onOskClosed`.
- `web/page/drivers/netflix/driver.ts` -- `onOskClosed`.
- `src/MediaStation.Core/Orchestrator/Orchestrator.TextFocus.cs` (nowy), `Orchestrator.cs`, `Orchestrator.Leave.cs` -- pamięć, ignorowanie, czyszczenie.
- `src/MediaStation.Core/Contracts/{PageMessages,Messages,MessageTypes,ContractJson}.cs` -- `PageTextFocus`, `PageOsk`, `PageTextFocusReported`, odczyt.
- `src/MediaStation.App/Hosts/Browser/BrowserHost{,.PageMessages}.cs`, `Orchestrator/OrchestratorLoop.cs` -- wpisy `pageTextFocus` i `pageTextFocusHandled`, Event.
- `tests/MediaStation.Core.Tests/{OrchestratorTextFocusTests,BrowserHostTests.TextFocus}.cs` (nowe), `CoreMessageContractTests.cs`, `OrchestratorLoopTests.cs`; `web/page/runtime/text-focus.test.ts`, `web/page/drivers/netflix/text-focus.test.ts` (nowe), `runtime`, `focus`, `screen`, `bundle.dom` -- testy.
- `tools/check-netflix-dpad.ps1` -- krok 11g2.
- `architecture-mediastation.md`, `.memlog.md` -- AD-6, AD-7, AD-9.

**Przegląd.** 41 uwag z czterech soczewek. Poprawione: 7 pozycji po grupowaniu (11 wierszy). Odroczone: 1 pozycja (2 wiersze), rozpisana w `deferred`. Odrzucone: 28 wierszy, każdy z powodem w Review Triage Log:
- Zgubione `true` przy przełączeniu z zewnątrz, 2 wiersze: rzadkie, a resynchronizacja to nowy mechanizm.
- `readOnly` po fokusie, 2 wiersze: Netflix tego nie robi, a poprawka to śledzenie elementu.
- `action` w locie: fałszywe, decyduje `_mode` Orchestratora.
- Krok 11h bez licznika: asercja oblewałaby poprawne `true`.
- Fokus okna bez kroku pomiaru, 2 wiersze: poprawka to plan albo nowy krok; pomiar w `deferred`.
- Sprzeczność „bez odtwarzania”, kod 1, pusty Plan Change Log: poprawka to edycja planu.
- Ring na starych kartach, 2 wiersze: następny klawisz go stawia; sprawdzenie w `deferred`.
- Shadow DOM, 2 wiersze: pole Netflixa jest w zwykłym DOM.
- Bez drivera bez żywego dowodu: pokrywają testy, a `verify` tego nie wymaga.
- Pole usunięte bez `focusout`: nierozstrzygnięte, najwyżej `low`.
- `blur` tylko `FIELD`: inaczej logowanie nie ma drogi powrotu do pola.
- `limit` i `error` bez głównej akcji: ta sama zasada co klawisz.
- Fałszywy Problem w sprawdzeniu przebiegu: fałszywe, nieosiągalne w tej kolejności kroków.
- `osk` przez zastępniki i `HasTextFocus` czytane tylko przez testy, 2 wiersze: wysyłka i bramka to epic-osk.
- `ignored` bez żywego wystąpienia: `verify` wymaga `dotnet test`.
- Test bundla na `browse`: wyniki dają fixture i krok 11g2.
- Brak tekstu w logu odrzucenia: fałszywe, `Data.Count` i osobny test.
- Linia jako cień: decyzja planu.
- `limit` i `error` zdejmują fokus przy OSK: pole jest za błędem.
- `action` jako zgubione zamknięcie: z macierzy i AD-8.
- Styl bez drivera: AD-9, a innych usług dziś nie ma.
- `true` później na logowaniu: wiersz macierzy.

**Rekomendacja kolejnego przeglądu: nie.** Poprawione pozycje po grupowaniu: 0 wysokich, 1 średnia, 6 niskich.

**Weryfikacja.** Ran on UM760. `npm test` 1482, `dotnet test` 2390, build 0 ostrzeżeń, publish kod 0, wszystko na końcowym drzewie. `tools/check-browserhost-action.ps1` PASS. Krok 11g2 `tools/check-netflix-dpad.ps1` bez problemów w dwóch przebiegach na końcowym kodzie, ale **cały skrypt kończy się kodem 1**, a nie oczekiwanym 0: 8 problemów z kroków 5-7, ta sama lista co przed tą zmianą (DW-96).

**Ryzyka.**
- Kontrola D-pada nie przechodzi w całości, a dopóki kroki 5-7 oblewają, jej kod wyjścia nie pokazuje nowych awarii (DW-96).
- Plan mówi „bez odtwarzania”, a wymagana pełna kontrola otwiera tytuł w krokach 13d i 14. Trzy przebiegi mogły przesunąć pozycję na koncie o kilka sekund każdy; nie sprawdzono jej.
- Host nie wysyła jeszcze `osk`, więc połączenie Orchestrator → strona powstanie dopiero w epic-osk.
- Fokus okna i autofokus po pierwszym `screen` nie były widziane na żywo; oba są w `deferred`.
- Krok logowania kontroli raz się przerwał, bo Netflix pokazał bramkę po wyczyszczeniu ciasteczek, więc w tym przebiegu kolejne kroki nie poszły (`deferred`).
